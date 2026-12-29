namespace RustLegacy;

/// <summary>
/// s&amp;box cloud content (sbox.game) for plugins: a model or a sound published as a package ("facepunch.present_box")
/// is mounted the first time it is asked for. Mounted by the host, the package enters the engine's ServerPackages table: clients
/// install it when they join, or as soon as it is added. A client also mounts it itself when an object or a sound asks for it.
/// Fixed revision (<see cref="PackageLock"/>): the host notes in plugins/packages.json the revision mounted the first time and
/// keeps it; clients mount the one the host sends them (<see cref="RustPlayer.PluginPackages"/>), never the latest.
/// Content only: a library, addon or game package would have its code compiled on every client, it is refused.
/// </summary>
public static class PluginContent
{
	public const string LockFile = PluginHost.Folder + "/packages.json";

	static readonly Dictionary<string, string> _paths = new( StringComparer.OrdinalIgnoreCase );
	static readonly HashSet<string> _pending = new( StringComparer.OrdinalIgnoreCase );
	static readonly HashSet<string> _mounted = new( StringComparer.OrdinalIgnoreCase );
	static Dictionary<string, long> _locked;

	/// <summary>Host: the versioned idents mounted ("org.ident#123"), sent to players by <see cref="PluginHost"/>.</summary>
	public static IEnumerable<string> Mounted => _mounted;

	/// <summary>"org.ident" or "org.ident#123" (a package) rather than the path of an asset ("models/x.vmdl") or a mount://.</summary>
	public static bool IsPackage( string asset ) => PackageLock.IsPackage( asset );

	static bool IsHost => Networking.IsHost || !Networking.IsActive;

	/// <summary>Path of the asset to load, or null as long as its package is not mounted (the mount then starts in the background).
	/// A client waits until the host has given it the revision.</summary>
	public static string Path( string asset )
	{
		if ( string.IsNullOrWhiteSpace( asset ) ) return null;
		if ( PluginMounts.IsMount( asset ) ) return MountPath( asset );
		if ( !IsPackage( asset ) ) return RenamedModels.Now( asset );
		if ( _paths.TryGetValue( asset, out var path ) ) return path;
		if ( _pending.Contains( asset ) && !(_retry.TryGetValue( asset, out var at ) && RealTime.Now >= at) ) return null;
		string versioned = null;
		if ( !IsHost && (versioned = ClientRevision( asset )) is null ) return null;   // a due retry stays due until the host's list is here
		_retry.Remove( asset );
		_pending.Add( asset );
		Mount( asset, versioned );
		return null;
	}

	// main thread only, like the sets above
	static readonly HashSet<string> _mountAbsent = new( StringComparer.Ordinal );
	static readonly HashSet<string> _mountFound = new( StringComparer.Ordinal );
	static readonly HashSet<string> _mountsTried = new( StringComparer.OrdinalIgnoreCase );
	static readonly HashSet<string> _mountEvents = new( StringComparer.Ordinal );

	/// <summary>A mount:// already asked for (<see cref="Path"/>) that this machine does not have: null until the game is restarted.</summary>
	public static bool IsAbsent( string asset ) => _mountAbsent.Contains( asset );

	/// <summary>Every machine: the path of a mount:// if its game is mounted here and has the file, else null (nothing on
	/// screen). Never a Model.Load on a missing mount: it gives an error model and two warnings at each call.
	/// A game installed but not mounted is only mounted in the editor (which mounts nothing at startup). Elsewhere it counts as
	/// missing: an s&amp;box client mounts at startup every installed game the player has not turned off, and the dedicated server shows nothing.</summary>
	static string MountPath( string asset )
	{
		if ( _mountFound.Contains( asset ) ) return asset;
		if ( _mountAbsent.Contains( asset ) ) return null;
		var name = PluginMounts.MountName( asset );
		var mount = name is null ? null : Sandbox.Mounting.Directory.Get( name );   // full name: System.IO.Directory otherwise
		if ( mount is { IsMounted: true } )
		{
			if ( Sandbox.Mounting.MountUtility.FindLoader( asset ) is not null ) { _mountFound.Add( asset ); return asset; }
			_mountAbsent.Add( asset );
			Log.Warning( $"[Plugins] {asset} is not in mount '{name}': not shown (copy the path from the Asset Browser)" );
			return null;
		}
		if ( mount is { IsInstalled: true } && Application.IsEditor )   // never override a player who switched the game off
		{
			if ( _mountsTried.Add( name ) ) MountGame( name, asset );
			return null;
		}
		_mountAbsent.Add( asset );
		if ( _mountsTried.Add( name ?? "" ) ) Log.Warning( $"[Plugins] mount '{name}' missing: {asset} not shown" );
		return null;
	}

	/// <summary>Path of a sound: from a mount, only a file (.vsnd) plays; a .sound event is refused, said once
	/// (a looping EngineSound asks for it every frame).</summary>
	public static string SoundPath( string asset )
	{
		if ( !IsMountEvent( asset ) ) return Path( asset );
		if ( _mountEvents.Add( asset ) ) Log.Warning( $"[Plugins] mount sound {asset}: only .vsnd files play" );
		return null;
	}

	static bool IsMountEvent( string asset ) => PluginMounts.IsMount( asset ) && !asset.EndsWith( ".vsnd", StringComparison.OrdinalIgnoreCase );

	static async void MountGame( string name, string asset )
	{
		try
		{
			if ( await Sandbox.Mounting.Directory.Mount( name ) is { IsMounted: true } ) return;
		}
		catch ( Exception e ) { Log.Warning( $"[Plugins] mount '{name}': {e.Message}" ); }
		Log.Warning( $"[Plugins] mount '{name}' missing: {asset} not shown" );
	}

	/// <summary>Client: the versioned ident written, or the one the host mounted (null until the host has sent it).</summary>
	static string ClientRevision( string asset )
	{
		var (ident, revision) = PackageLock.Split( asset );
		if ( revision is not null ) return $"{ident}#{revision}";
		var list = RustPlayer.Local?.PluginPackages;
		if ( list is null ) return null;
		foreach ( var line in list ) if ( line.StartsWith( ident + "#", StringComparison.OrdinalIgnoreCase ) ) return line;
		return null;
	}

	/// <summary>Host: the lock on disk, read once.</summary>
	static Dictionary<string, long> Locked => _locked ??= new( PluginHost.ReadJson<Dictionary<string, long>>( LockFile ) ?? new(), StringComparer.OrdinalIgnoreCase );

	/// <summary>A package is downloading on this machine (the loading screen waits for it); one that failed does not count.</summary>
	public static bool Mounting => _mounting > 0;
	static int _mounting;

	/// <summary>When a package sbox.game did not give is asked for again: one failed call left every motorbike a Catamount until the restart.</summary>
	static readonly Dictionary<string, float> _retry = new( StringComparer.OrdinalIgnoreCase );
	const float RetrySeconds = 60f;

	static async void Mount( string asset, string versioned )
	{
		_mounting++;
		try
		{
			var unpinned = false;
			if ( versioned is null )
			{
				versioned = PackageLock.Resolve( asset, Locked );
				unpinned = versioned is null;
			}
			var package = await Package.FetchAsync( versioned ?? asset, false );
			if ( package is null )
			{
				_retry[asset] = RealTime.Now + RetrySeconds;
				Log.Warning( unpinned ? $"[Plugins] no package {asset} on sbox.game"
					: $"[Plugins] package {versioned} is gone from sbox.game: publish a copy in your own org, with its author's consent (docs/plugins.md)" );
				return;
			}
			if ( !PackageLock.IsContentType( package.TypeName ) )
			{
				Log.Warning( $"[Plugins] package {asset} is a {package.TypeName}: only models, materials and sounds can be used" );
				return;
			}
			await package.MountAsync();
			if ( string.IsNullOrEmpty( package.PrimaryAsset ) ) { Log.Warning( $"[Plugins] package {asset} has no primary asset" ); return; }
			if ( IsHost && package.Revision?.VersionId is long rev and not 0 )
			{
				var ident = PackageLock.Split( asset ).Ident;
				_mounted.Add( $"{ident}#{rev}" );
				if ( unpinned )
				{
					Locked[ident] = rev;
					PluginHost.WriteJson( LockFile, Locked );
				}
				PluginHost.SyncSoon();   // players receive the revision
			}
			_paths[asset] = package.PrimaryAsset;
		}
		catch ( Exception e )
		{
			_retry[asset] = RealTime.Now + RetrySeconds;
			Log.Warning( $"[Plugins] package {asset}: {e.Message}" );
		}
		finally { _mounting--; }
	}

	/// <summary>Forgets the locked revision of a package (or of all): the next time the server starts, it takes the
	/// latest and notes it. Not right away: the old one stays mounted during the game, and two revisions of the same model would
	/// clash.</summary>
	public static int Unlock( string ident )
	{
		var removed = string.IsNullOrWhiteSpace( ident ) ? Locked.Count : Locked.Remove( PackageLock.Split( ident.Trim() ).Ident ) ? 1 : 0;
		if ( string.IsNullOrWhiteSpace( ident ) ) Locked.Clear();
		PluginHost.WriteJson( LockFile, Locked );
		return removed;
	}

	/// <summary>Plays a sound (name of a game sound, <see cref="SoundBank"/>, package, path of a .sound or of a .vsnd of a mount://) at a position, or wherever the player goes (null), as soon as it is loaded (10 s at most).</summary>
	public static async void PlaySound( string asset, Vector3? at, float meters = 0f )
	{
		var position = at ?? default;
		if ( SoundBank.Has( asset ) )
		{
			if ( at is null ) SoundBank.Play2D( asset, category: SoundCategory.World );
			else if ( meters > 0f && float.IsFinite( meters ) ) SoundBank.PlayLegacy( asset, position, 1f, meters / 20f, MathF.Min( meters, 4000f ), false );
			else SoundBank.Play( asset, position );
			return;
		}
		if ( IsMountEvent( asset ) ) { SoundPath( asset ); return; }   // never plays: warned once, no 10 s of polling
		for ( var waited = 0f; waited < 10f; waited += 0.1f )
		{
			if ( SoundPath( asset ) is { } path )
			{
				if ( at is null ) { SoundBank.Play2D( asset, category: SoundCategory.World ); return; }
				// Sound.Play( string ) only finds sound events: a mount's .wav.vsnd is a bare file
				if ( PluginMounts.IsMount( path ) ) { if ( Sound.PlayFile( SoundFile.Load( path ) ) is { } h && h.IsValid() ) h.Position = position; }
				else Sound.Play( path, position );
				return;
			}
			await GameTask.DelayRealtimeSeconds( 0.1f );
		}
	}
}
