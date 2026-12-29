using Sandbox.UI;

namespace RustLegacy;

/// <summary>A key of a server plugin for one player (<see cref="RustPlugin.SetKey"/>): its default key and the chat command it runs.</summary>
public sealed record PluginKeyBind( string Id, string Title, string Key, string Command )
{
	public string ToSync() => string.Join( '\t', Clean( Id ), Clean( Title ), Clean( Key ), Clean( Command ) );
	public static PluginKeyBind Parse( string line )
	{
		var p = (line ?? "").Split( '\t' );
		return new( p[0], p.ElementAtOrDefault( 1 ) ?? "", p.ElementAtOrDefault( 2 ) ?? "", p.ElementAtOrDefault( 3 ) ?? "" );
	}
	static string Clean( string s ) => (s ?? "").Replace( '\t', ' ' );
}

/// <summary>
/// The keys of the server's plugins and of its addons' scripts on this PC. s&amp;box only knows the actions of the game's own Input.config, so these
/// are read from the keyboard, and the player changes them in Options > input, where the choice is kept for every server (<see cref="GameSettings"/>).
/// Public for the shared scripts of an addon: <see cref="Add"/>, <see cref="Pressed"/>, <see cref="Down"/>, <see cref="KeyOf"/>.
/// </summary>
public static class PluginKeys
{
	/// <summary>The keys the addons' scripts declared.</summary>
	static readonly Dictionary<string, PluginKeyBind> _added = new();
	static Dictionary<string, string> _keys = new();
	static RealTimeSince _sinceRead = 10f;
	static string _capturing;

	/// <summary>Changes with the list, a key or a capture: the options are built again.</summary>
	public static int Revision { get; private set; }

	/// <summary>An addon's script declares a key: <paramref name="id"/> is unique ("DropItemKey.drop"), <paramref name="key"/> its default
	/// ("M"), "" for none. Same id: replaced. A default that the game or another plugin uses stays unset until the player chooses one.</summary>
	public static void Add( string id, string title, string key = "" )
	{
		if ( string.IsNullOrWhiteSpace( id ) ) return;
		_added[id] = new( id, title ?? id, key ?? "", "" );
		Read();
	}

	/// <summary>The key was just pressed: never while the player types or has the pause menu open.</summary>
	public static bool Pressed( string id ) => Free && KeyOf( id ) is { Length: > 0 } key && Input.Keyboard.Pressed( key );
	public static bool Down( string id ) => Free && KeyOf( id ) is { Length: > 0 } key && Input.Keyboard.Down( key );

	/// <summary>The player's key, or the default when it is free; "" for none. Its name is its place on a QWERTY keyboard: show it with Input.Keyboard.GetGlyph.</summary>
	public static string KeyOf( string id )
	{
		if ( _sinceRead > 1f ) Read();
		return _keys.GetValueOrDefault( id ?? "" ) ?? "";
	}

	/// <summary>"{key:menu}" and "{key:id}" in a plugin's text, as this player set them; "?": they have none for it yet.</summary>
	internal static string Fill( string text ) => Fill( text, "" );

	/// <summary>The same for a text of <paramref name="owner"/> ("Plugin.id"): two plugins may use the same short id, its own key comes first.</summary>
	internal static string Fill( string text, string owner )
	{
		if ( text?.Contains( "{key:" ) != true ) return text;
		text = text.Replace( "{key:menu}", PluginNoticePanel.KeyName( "PluginMenu" ) ?? "?" );
		var plugin = owner[..(owner.IndexOf( '.' ) + 1)];
		foreach ( var bind in All.OrderByDescending( k => k.Id.StartsWith( plugin ) ) ) text = text.Replace( $"{{key:{bind.Id[(bind.Id.IndexOf( '.' ) + 1)..]}}}", KeyOf( bind.Id ) is { Length: > 0 } key ? key : "?" );
		return text;
	}

	static bool Free => !ChatBox.IsTyping && !PauseMenu.IsPaused && InputFocus.Current is not TextEntry && _capturing is null;

	internal static IEnumerable<PluginKeyBind> All => (RustPlayer.Local?.PluginOwnKeys.Select( PluginKeyBind.Parse ) ?? [])
		.Concat( _added.Values ).DistinctBy( k => k.Id );

	/// <summary>A new game starts (<see cref="RustGameManager"/>): the last one's addons are gone, the scripts of this one declare theirs after.</summary>
	internal static void Forget()
	{
		_added.Clear();
		Read();
	}

	static void Read()
	{
		_sinceRead = 0;
		var keys = new Dictionary<string, string>();
		var binds = All.ToList();
		// the player's own choices first: a default never takes a key they gave to another
		foreach ( var bind in binds )
			if ( GameSettings.PluginKeyChoice( bind.Id ) is { } chosen ) keys[bind.Id] = chosen;
		foreach ( var bind in binds )
			if ( !keys.ContainsKey( bind.Id ) ) keys[bind.Id] = Taken( bind.Key ) || keys.ContainsValue( bind.Key.ToUpperInvariant() ) ? "" : bind.Key.ToUpperInvariant();
		if ( keys.Count == _keys.Count && keys.All( k => _keys.GetValueOrDefault( k.Key ) == k.Value ) ) return;
		_keys = keys;
		Revision++;
	}

	static bool Taken( string key ) => string.IsNullOrWhiteSpace( key ) || key.Length > 20 || Input.Keyboard.GetBoundActions( [key] ).Count > 0;

	// ------------------------------------------------------------------ Options > input

	internal static string Label( string id ) => _capturing == id ? Lang.T( "Press a key..." ) : KeyOf( id ) == "" ? Lang.T( "None" ) : Lang.T( "Change Key" );

	/// <summary>Its picture, as printed on this player's keyboard: the names are places on a QWERTY one ("Q" is the A of an AZERTY). Null for none.</summary>
	internal static Texture Glyph( string id ) => _capturing != id && KeyOf( id ) is { Length: > 0 } key ? Input.Keyboard.GetGlyph( key, InputGlyphSize.Small ) : null;

	/// <summary>Waits for the player's next key and gives it to <paramref name="id"/>; a second click gives up.</summary>
	internal static void Capture( string id )
	{
		var again = _capturing == id;
		StopCapture();
		if ( again ) return;
		_capturing = id;
		Revision++;
		Input.Keyboard.Capture( keys => Captured( id, keys ) );
	}

	internal static void StopCapture()
	{
		if ( _capturing is null ) return;
		_capturing = null;
		Revision++;
		Input.Keyboard.CancelCapture();
	}

	static void Captured( string id, IReadOnlyList<string> keys )
	{
		if ( _capturing != id ) return;
		_capturing = null;
		Revision++;
		// one key alone: a combination would also press the game's action under its letter
		if ( keys is not { Count: 1 } || keys[0].ToUpperInvariant() is not { Length: > 0 } key || key is "ESCAPE" or "ESC" || key.StartsWith( "MOUSE" ) ) return;
		if ( Input.Keyboard.GetBoundActions( keys ) is { Count: > 0 } used )
		{
			Toast( Lang.T( "Key already used: {0}", used[0].Title ?? used[0].Name ) );
			return;
		}
		if ( All.FirstOrDefault( k => k.Id != id && KeyOf( k.Id ) == key ) is { } other )
		{
			Toast( Lang.T( "Key already used: {0}", other.Title ) );
			return;
		}
		Choose( id, key );
	}

	static void Toast( string text ) => RustPlayer.Local?.Notify( text );

	/// <summary>null: back to the plugin's default.</summary>
	internal static void Choose( string id, string key )
	{
		GameSettings.SetPluginKeyChoice( id, key );
		Read();
		Revision++;
	}
}
