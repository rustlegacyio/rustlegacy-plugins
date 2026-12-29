namespace RustLegacy;

/// <summary>
/// The server's own chat emojis, <c>:name:</c> (<see cref="RustPlugin.AddEmoji"/>), as many as it wants. Every player gets the list of their names; a
/// picture that is a file of the server goes through the host to who needs it, the first time one shows on their screen, and stays there until they
/// leave. One on the web or of the game is loaded by their own machine, like the other pictures of the plugins.
/// </summary>
public static class PluginEmojis
{
	/// <summary>One picture. A batch is what one request brings at most: 4 requests a second (<see cref="RustPlayer.RequestEmojis"/>).</summary>
	const int MaxBytes = 64 * 1024, MaxBatch = 128 * 1024, MaxNames = 32;
	const int MaxSide = 256;
	static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

	// ------------------------------------------------------------------ host

	sealed record Entry( RustPlugin Owner, string Source, string File, long Size );
	static readonly Dictionary<string, Entry> _all = new();
	/// <summary>Said once: a plugin may read its folder again every few seconds.</summary>
	static readonly HashSet<string> _refused = new();
	static string _lines;

	/// <summary>"name\tsource" lines, source = an address, or "#" and the checksum of a file of the server.</summary>
	internal static string Lines => _lines ??= string.Join( '\n', _all.OrderBy( e => e.Key, StringComparer.Ordinal ).Select( e => $"{e.Key}\t{e.Value.Source}" ) );

	internal static void Forget()
	{
		_all.Clear();
		_refused.Clear();
		_lines = null;
	}

	/// <summary>One plugin stops.</summary>
	internal static void Forget( RustPlugin owner )
	{
		foreach ( var name in _all.Where( e => e.Value.Owner == owner ).Select( e => e.Key ).ToList() ) _all.Remove( name );
		_refused.Clear();
		Changed();
	}

	static bool IsPicture( string file ) => Extensions.Any( x => file.EndsWith( x, StringComparison.OrdinalIgnoreCase ) );

	internal static bool Add( RustPlugin owner, string name, string image )
	{
		var id = EmojiText.Name( name );
		image = (image ?? "").Trim().Replace( '\\', '/' );
		var file = $"{PluginHost.Folder}/{image}";
		long size = 0;
		string source = null, refused = null;
		if ( id is null ) refused = "its name needs letters, digits, - or _, 32 at most";
		else if ( _all.GetValueOrDefault( id ) is { } known && known.Owner != owner ) refused = "another plugin has this name";
		else if ( !image.Contains( ".." ) && !image.Contains( ':' ) && IsPicture( image ) && FileSystem.Data.FileExists( file ) )
		{
			size = FileSystem.Data.FileSize( file );
			// shortcut: a picture replaced by another of exactly the same size is only seen when the plugin restarts, read its date if hosts notice
			if ( _all.GetValueOrDefault( id ) is { } same && same.File == file && same.Size == size ) return true;
			if ( size > MaxBytes ) refused = $"{size / 1024} KB, {MaxBytes / 1024} at most";
			else source = $"#{FileSystem.Data.GetCrc( file ):x}";
		}
		else if ( RichChat.SafeImagePath( image ) is { } address ) (source, file) = (address, null);
		else refused = $"no such picture in the plugins folder ({string.Join( ", ", Extensions )}), nor an https one of an allowed site";
		if ( refused is not null )
		{
			if ( _refused.Add( $"{name} {image} {size}" ) ) Log.Warning( $"[{owner.Name}] emoji '{name}' ({image}) skipped: {refused}" );
			return false;
		}
		var entry = new Entry( owner, source, file, size );
		if ( entry == _all.GetValueOrDefault( id ) ) return true;
		_all[id] = entry;
		Changed();
		return true;
	}

	/// <summary>Every picture of a folder of the plugins folder, which is created; one whose file is gone goes too. How many there are.</summary>
	internal static int AddFolder( RustPlugin owner, string folder )
	{
		folder = (folder ?? "").Replace( '\\', '/' ).Trim( '/', ' ' );
		if ( folder.Length == 0 || folder.Contains( ".." ) || folder.Contains( ':' ) ) { Log.Warning( $"[{owner.Name}] AddEmojis: '{folder}' is not a folder of the plugins folder" ); return 0; }
		FileSystem.Data.CreateDirectory( $"{PluginHost.Folder}/{folder}" );
		var files = FileSystem.Data.FindFile( $"{PluginHost.Folder}/{folder}" ).Where( IsPicture ).Order( StringComparer.Ordinal )
			.DistinctBy( f => EmojiText.Name( System.IO.Path.GetFileNameWithoutExtension( f ) ) ).ToList();   // pepe.png and pepe.webp: the first one
		var there = files.Select( f => $"{PluginHost.Folder}/{folder}/{f}" ).ToHashSet();
		foreach ( var (name, e) in _all.ToList() )
			// directly in this folder only: the files of its subfolders are not in the list
			if ( e.Owner == owner && e.File is not null && e.File[..e.File.LastIndexOf( '/' )] == $"{PluginHost.Folder}/{folder}" && !there.Contains( e.File ) ) { _all.Remove( name ); Changed(); }
		return files.Count( f => Add( owner, System.IO.Path.GetFileNameWithoutExtension( f ), $"{folder}/{f}" ) );
	}

	static void Changed()
	{
		_lines = null;
		PluginHost.SyncSoon();
	}

	/// <summary>The pictures a player's machine asks for, by name, as many as fit in a batch: it asks again for the others. Size 0: no such picture.
	/// Three times each at most (<paramref name="given"/>): a modified client could have them sent without end.</summary>
	internal static void Send( RustPlayer player, string names, Dictionary<string, int> given )
	{
		var lines = new List<string>();
		var bytes = new List<byte>();
		foreach ( var name in names.Split( ' ', StringSplitOptions.RemoveEmptyEntries ).Take( MaxNames ) )
		{
			var picture = Array.Empty<byte>();
			var version = $"{name} {_all.GetValueOrDefault( name )?.Source}";   // a picture replaced by another counts from 0 again
			var times = given.GetValueOrDefault( version );
			if ( times >= 3 ) continue;
			if ( _all.GetValueOrDefault( name ) is { File: { } file } )
			{
				try { if ( FileSystem.Data.FileSize( file ) <= MaxBytes ) picture = FileSystem.Data.ReadAllBytes( file ).ToArray(); }
				catch ( Exception e ) { if ( _refused.Add( $"{file} {e.Message}" ) ) Log.Warning( $"[Plugins] emoji {file}: {e.Message}" ); }
			}
			if ( bytes.Count > 0 && bytes.Count + picture.Length > MaxBatch ) break;
			if ( picture.Length > 0 ) given[version] = times + 1;   // an empty answer does not count: the file may come back
			lines.Add( $"{name}\t{picture.Length}" );
			bytes.AddRange( picture );
		}
		if ( lines.Count == 0 ) return;
		player.ReceiveEmojis( string.Join( '\n', lines ), bytes.ToArray() );
	}

	// ------------------------------------------------------------------ each player's machine

	/// <summary>What the host said: name → source.</summary>
	static readonly Dictionary<string, string> _known = new();
	/// <summary>By source; null: not a picture, or too large.</summary>
	static readonly Dictionary<string, Texture> _pictures = new();
	/// <summary>By source: the host could not read it, when to ask again.</summary>
	static readonly Dictionary<string, RealTimeUntil> _missing = new();
	static readonly HashSet<string> _wanted = new();
	static RealTimeUntil _mayAsk;
	/// <summary>Changes with the list and with each picture that comes.</summary>
	public static int Revision { get; private set; }

	public static List<string> Names { get; private set; } = new();
	public static bool Has( string name ) => _known.ContainsKey( name );

	/// <summary>Another server: its emojis are its own.</summary>
	internal static void Leave()
	{
		_pictures.Clear();
		_missing.Clear();
		Learn( "" );
	}

	/// <summary>The host's list (<see cref="Lines"/>).</summary>
	internal static void Learn( string lines )
	{
		_known.Clear();
		_wanted.Clear();
		_mayAsk = 0f;
		foreach ( var line in lines.Split( '\n', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var p = line.Split( '\t' );
			if ( p.Length == 2 && EmojiText.Name( p[0] ) == p[0] && (p[1].StartsWith( '#' ) || RichChat.SafeImagePath( p[1] ) is not null) ) _known[p[0]] = p[1];
		}
		Names = _known.Keys.ToList();
		Revision++;
	}

	/// <summary>An address to load, or the picture the host sent; neither: not here yet, it is asked for (<paramref name="refused"/>: it never comes).</summary>
	public static (string Url, Texture Picture) Look( string name, out bool refused )
	{
		refused = false;
		if ( !_known.TryGetValue( name ?? "", out var source ) ) { refused = true; return default; }
		if ( !source.StartsWith( '#' ) ) return (source, null);
		if ( _pictures.TryGetValue( source, out var picture ) ) { refused = picture is null; return (null, picture); }
		if ( _missing.TryGetValue( source, out var again ) && !again ) { refused = true; return default; }
		_wanted.Add( name );
		return default;
	}

	/// <summary>Each frame: asks for those that were to be drawn, a batch after the other.</summary>
	internal static void Ask( RustPlayer me )
	{
		if ( _wanted.Count == 0 || !_mayAsk ) return;
		_mayAsk = 5f;   // an answer lifts it; none: again
		me.RequestEmojis( string.Join( ' ', _wanted.Take( MaxNames ) ) );
	}

	internal static void Receive( string lines, byte[] bytes )
	{
		var at = 0;
		foreach ( var line in lines.Split( '\n', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var p = line.Split( '\t' );
			if ( p.Length != 2 || !int.TryParse( p[1], out var size ) || size < 0 || size > bytes.Length - at ) break;
			_wanted.Remove( p[0] );
			if ( _known.TryGetValue( p[0], out var source ) )
			{
				if ( size == 0 ) _missing[source] = 30f;
				else _pictures[source] = Read( p[0], bytes[at..(at + size)] );
			}
			at += size;
		}
		_mayAsk = 0.25f;
		Revision++;
	}

	static Texture Read( string name, byte[] bytes )
	{
		try
		{
			using var picture = Bitmap.CreateFromBytes( bytes );
			if ( picture is { IsValid: true } && picture.Width <= MaxSide && picture.Height <= MaxSide ) return picture.ToTexture();
		}
		catch ( Exception e ) { Log.Warning( $"[Plugins] emoji {name}: {e.Message}" ); return null; }
		Log.Warning( $"[Plugins] emoji {name} not shown: not a picture, or over {MaxSide} px" );
		return null;
	}
}
