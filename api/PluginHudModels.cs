namespace RustLegacy;

/// <summary>A notification of a plugin (<c>RustPlugin.Notify</c>), sent to the player as JSON. Every Css field goes through
/// <see cref="PluginCss.Safe"/> on the player's machine.</summary>
public sealed class PluginNotice : IThemed
{
	public static readonly string[] Places = { "topleft", "top", "topright", "left", "center", "right", "bottomleft", "bottom", "bottomright" };
	public static readonly string[] Styles = { "toast", "banner", "big", "kill" };

	/// <summary>Optional name: the same id again replaces the one on screen, <c>CloseNotice</c> removes it.</summary>
	public string Id { get; set; } = "";
	/// <summary>Rich text (<see cref="RichChat"/>); {time} is the time left.</summary>
	public string Title { get; set; } = "";
	public string Text { get; set; } = "";
	/// <summary>"toast" (a card), "banner" (a band across the screen), "big" (large text, no background), "kill" (title, icon and text
	/// in one line: a kill feed), or the game's own:
	/// "popup" ("Door is now locked") and "gain" ("3 x Wood").</summary>
	public string Style { get; set; } = "toast";
	/// <summary>One of <see cref="Places"/>; several notices of one place stack. Not for popup and gain.</summary>
	public string Place { get; set; } = "topright";
	/// <summary>A Material icon ("flag"), a FontAwesome glyph, an item's name, or an image (<see cref="RichChat.SafeImagePath"/>).</summary>
	public string Icon { get; set; } = "";
	/// <summary>Accent: its edge, its icon, its title and its bar, "#rrggbb".</summary>
	public string Color { get; set; } = "#ccff00";
	/// <summary>1 to 180.</summary>
	public float Seconds { get; set; } = 5f;
	/// <summary>How it comes and goes: "slide", "fade", "pop" or "none".</summary>
	public string Animation { get; set; } = "slide";
	/// <summary>A bar that empties with the time left.</summary>
	public bool Progress { get; set; }
	/// <summary>A question the player answers with one key, without opening anything: the command Y runs ("/duel accept"). Toasts only. One
	/// question at a time has the keys, the oldest; both keys take it off the screen. Set <see cref="Seconds"/> to the time they have.</summary>
	public string Accept { get; set; } = "";
	/// <summary>The command U runs; "": it only closes the notice.</summary>
	public string Refuse { get; set; } = "";
	public string AcceptText { get; set; } = /*lang*/ "Accept";
	public string RefuseText { get; set; } = /*lang*/ "Refuse";
	/// <summary>As <see cref="IThemed"/>.</summary>
	public string Theme { get; set; } = "";
	/// <summary>Played to this player only: a package or a .sound path.</summary>
	public string Sound { get; set; } = "";
	public string Css { get; set; } = "";
	public string TitleCss { get; set; } = "";
	public string TextCss { get; set; } = "";
	public string IconCss { get; set; } = "";
}

/// <summary>A block a plugin draws on the HUD (<c>RustPlugin.SetHud</c>): placed anywhere, styled, with a countdown the
/// player's machine runs alone.</summary>
public sealed class PluginHudBlock : IThemed
{
	/// <summary>The point of the screen it sits on, in % of its width and height: the block is centred on it at 50, inside the
	/// left or top edge at 0, inside the right or bottom edge at 100.</summary>
	public float X { get; set; } = 50f;
	public float Y { get; set; } = 20f;
	/// <summary>Rich text (<see cref="RichChat"/>); {time} is the countdown, "1:05"; {key:menu} the player's key for the plugin menu, and {key:shop} the one they have
	/// for the "shop" of <c>SetKey</c>.</summary>
	public string Text { get; set; } = "";
	/// <summary>As <see cref="PluginNotice.Icon"/>.</summary>
	public string Icon { get; set; } = "";
	public float IconSize { get; set; } = 32f;
	/// <summary>Color of the icon and the bar, "#rrggbb".</summary>
	public string Color { get; set; } = "#ccff00";
	/// <summary>0 to 1: a bar under the text; -1: none.</summary>
	public float Bar { get; set; } = -1f;
	/// <summary>Seconds of the countdown, 0: none. It empties the <see cref="Bar"/> if there is one, and the block goes away at
	/// the end.</summary>
	public float Countdown { get; set; }
	/// <summary>Icon beside the text instead of above it.</summary>
	public bool Row { get; set; }
	/// <summary>"card" (a dark panel with an edge of <see cref="Color"/>) or "pill" (a small dark band); "": no background.</summary>
	public string Look { get; set; } = "";
	/// <summary>A table under the text (a scoreboard, a list of goals): one line each, its cells split by "|", rich text.</summary>
	public List<string> Rows { get; set; } = new();
	/// <summary>The first line of <see cref="Rows"/> is a heading.</summary>
	public bool Header { get; set; }
	/// <summary>"fade" or "slide" (from the nearest edge): how it comes on screen, not again when the same id is set with another text;
	/// "pulse": beats as long as it is there; "shake": shakes each time it is set; "": a card or a pill slides, anything else fades; "none": none.</summary>
	public string Animation { get; set; } = "";
	/// <summary>As <see cref="IThemed"/>.</summary>
	public string Theme { get; set; } = "";
	public string Css { get; set; } = "";
	public string TextCss { get; set; } = "";
	public string IconCss { get; set; } = "";
	public string BarCss { get; set; } = "";
	/// <summary>A picture under the text with the player on it, where they are now; null: none.</summary>
	public PluginHudTrack Track { get; set; }
	/// <summary>It blinds the player (a hunter while the others hide): it stays under the pause menu and when they hide their HUD.</summary>
	public bool Blind { get; set; }
	/// <summary>Written by the host: the same countdown set again starts over, the same shake plays again.</summary>
	public float Stamp { get; set; }
}

/// <summary>A course seen from the side, on a <see cref="PluginHudBlock"/>: each player's machine moves their dot by itself, the host sends
/// nothing while they climb.</summary>
public sealed class PluginHudTrack
{
	/// <summary>Pictures of the same frame one over another, the first at the back (<see cref="RichChat.SafeImagePath"/>). One taken out of the
	/// list shows what is under it at once: nothing new to load.</summary>
	public List<string> Images { get; set; } = new();
	/// <summary>Pixels of a 1080p screen, 20 to 1000.</summary>
	public float Width { get; set; } = 200f;
	public float Height { get; set; } = 480f;
	/// <summary>The points of the world at its bottom left and top right corners: the side it is seen from.</summary>
	public Vector3 From { get; set; }
	public Vector3 To { get; set; }
	/// <summary>Rich text beside the dot, {height} the meters over the bottom of the picture; "": none.</summary>
	public string Label { get; set; } = "";
}

/// <summary>A draw played on the player's screen (<c>RustPlugin.ShowReel</c>): the items run past and stop on the one the plugin chose. One
/// <see cref="Stops"/>: a horizontal strip (case opening); several: as many columns (slot machine).</summary>
public sealed class PluginReel : IThemed
{
	public string Title { get; set; } = "";
	public string Color { get; set; } = "#ccff00";
	/// <summary>2 to 40 of them.</summary>
	public List<PluginReelItem> Items { get; set; } = new();
	/// <summary>The item each strip stops on (its place in <see cref="Items"/>), 1 to 5.</summary>
	public List<int> Stops { get; set; } = new();
	/// <summary>1 to 15; the result stays 3 more seconds.</summary>
	public float Seconds { get; set; } = 5f;
	/// <summary>Shown under the strip once it stopped (rich text).</summary>
	public string Result { get; set; } = "";
	/// <summary>As <see cref="IThemed"/>; in a window, the window's.</summary>
	public string Theme { get; set; } = "";
}

public sealed class PluginReelItem
{
	/// <summary>As <see cref="PluginNotice.Icon"/>.</summary>
	public string Icon { get; set; } = "";
	public string Label { get; set; } = "";
	/// <summary>Its rarity: the edge under it.</summary>
	public string Color { get; set; } = "#8a8a8a";
}

/// <summary>A player's minimap (<c>RustPlugin.SetMinimap</c>).</summary>
public sealed class PluginMinimap
{
	/// <summary>"topleft", "topright", "bottomleft" or "bottomright"; <see cref="Css"/> moves it from there.</summary>
	public string Corner { get; set; } = "topright";
	/// <summary>Side in pixels of a 1080p screen, 80 to 600.</summary>
	public float Size { get; set; } = 220f;
	/// <summary>Meters of ground from one edge to the other, 40 to 5600: the zoom.</summary>
	public float Meters { get; set; } = 300f;
	public bool Round { get; set; } = true;
	/// <summary>Turns with the player, who always looks up; false: north stays up.</summary>
	public bool Turn { get; set; } = true;
	/// <summary>0.1 to 1.</summary>
	public float Opacity { get; set; } = 1f;
	public string BorderColor { get; set; } = "#000000";
	public float BorderWidth { get; set; } = 3f;
	/// <summary>The island's picture; false: <see cref="Background"/> alone, a radar.</summary>
	public bool Ground { get; set; } = true;
	public string GroundTint { get; set; } = "#ffffff";
	public string Background { get; set; } = "#16221a";
	public bool North { get; set; } = true;
	/// <summary>The map cell under it ("F7").</summary>
	public bool Cell { get; set; } = true;

	/// <summary>The player's arrow.</summary>
	public string MyColor { get; set; } = "#ffffff";
	public bool Teammates { get; set; } = true;
	/// <summary>Empty: each one's team color.</summary>
	public string TeammateColor { get; set; } = "";
	/// <summary>The living players who are not teammates (a hidden admin never shows).</summary>
	public bool Enemies { get; set; }
	public string EnemyColor { get; set; } = "#ff3b30";
	/// <summary>Meters within which enemies show; 0: anywhere on the minimap.</summary>
	public float EnemyMeters { get; set; }
	/// <summary>Names beside players and bots.</summary>
	public bool Names { get; set; }
	public bool Sleepers { get; set; }
	public bool Bots { get; set; }
	public bool Animals { get; set; }
	public bool Vehicles { get; set; }
	public bool Airdrops { get; set; }
	public bool LootBags { get; set; }
	/// <summary>The player's sleeping bags and beds.</summary>
	public bool Beds { get; set; } = true;
	public bool Monuments { get; set; } = true;
	/// <summary>The marker the player put on their map.</summary>
	public bool MyMarker { get; set; } = true;
	/// <summary>The plugins' markers (<c>SetMarker</c>).</summary>
	public bool Markers { get; set; } = true;
	/// <summary>Outlines of the plugin zones that have a wall or gas.</summary>
	public bool Zones { get; set; } = true;
	public string Css { get; set; } = "";
}

/// <summary>An icon a plugin puts on a player's minimap and map (<c>RustPlugin.SetMapIcon</c>).</summary>
public sealed class PluginMapIcon
{
	/// <summary>As <see cref="PluginNotice.Icon"/>.</summary>
	public string Icon { get; set; } = "location_on";
	public string Color { get; set; } = "#ccff00";
	/// <summary>6 to 96 pixels.</summary>
	public float Size { get; set; } = 20f;
	public string Label { get; set; } = "";
	/// <summary>Out of the minimap, it waits on its edge.</summary>
	public bool Edge { get; set; } = true;
	/// <summary>Turns with what it follows.</summary>
	public bool Turn { get; set; }
	/// <summary>Also on the island map (G).</summary>
	public bool OnMap { get; set; } = true;
	/// <summary>A chat command a click on it runs, on the island map ("/home base"); "": none.</summary>
	public string Command { get; set; } = "";
	/// <summary>Also on the compass, with its distance (shown with rl_compass or <c>SetCompass</c>).</summary>
	public bool OnCompass { get; set; }

	/// <summary>Written by the host: the networked object it follows (its id), or the point "x,y".</summary>
	public string Follows { get; set; } = "";
	public string At { get; set; } = "";

	/// <summary>Each machine: where it is now; false while what it follows is not there.</summary>
	internal bool TryPlace( Scene scene, out Vector3 position, out float yaw )
	{
		position = default;
		yaw = 0f;
		if ( Guid.TryParse( Follows, out var id ) )
		{
			// inactive: no longer sent to this player, its place is only the last one received
			if ( scene.Directory.FindByGuid( id ) is not { } go || !go.IsValid() || !go.Active || Rooms.Hidden( go ) ) return false;
			var player = go.Components.Get<RustPlayer>();
			if ( player is not null && (player.IsDead || player.HideBody) ) return false;   // a hidden admin stops being sent
			position = go.WorldPosition;
			yaw = HudLook.YawOf( go );
			return true;
		}
		if ( PluginVectors.Parse( $"{At},0" ) is not { } v ) return false;
		position = new Vector3( v.X, v.Y, 0f );
		return true;
	}
}

/// <summary>What the plugins of the server changed on this player's HUD (<see cref="RustPlayer.PluginStyles"/>), read once per
/// change, and the helpers of the panels that draw what plugins send.</summary>
public static class HudLook
{
	/// <summary>Parts of the HUD a plugin may restyle. Never the death screen: a player must always be able to respawn.</summary>
	public static readonly string[] Parts =
	{
		"status", "status.body", "status.title", "status.value", "status.bar", "status.health", "status.food",
		"vehicle", "plaques", "plaques.item", "belt", "belt.slot", "belt.active", "crosshair", "hitmarker",
		"notice", "notice.background", "notice.icon", "notice.tag", "notice.text", "gain", "gain.icon", "gain.text",
		"compass", "chat", "chat.line", "chat.name", "chat.text", "chat.icon", "marker",
		"ribbon", "admin", "use", "build", "damage", "names", "voice", "tutorial",
	};
	/// <summary>Words of the HUD a plugin may change.</summary>
	public static readonly string[] Words = { "health", "food", "rads" };

	static readonly Dictionary<string, string> _css = new();
	static readonly Dictionary<string, string> _words = new();
	static string _seen = "";

	/// <summary>Changes with the styles: part of the panels' BuildHash.</summary>
	public static int Revision { get; private set; }

	/// <summary>CSS to append to a part's inline style, already filtered.</summary>
	public static string Css( string part ) => _css.GetValueOrDefault( part, "" );
	/// <summary>The @key of the panel holding a part and its sub-parts. s&box adds a new inline style to the old one instead of
	/// replacing it: a style that changes needs a new panel.</summary>
	public static string Key( string part ) => part + string.Concat( Parts.Where( p => p == part || p.StartsWith( part + "." ) ).Select( Css ) );
	/// <summary>Inline style of a screen-wide layer around a part made of several panels, or of one that has its own root.</summary>
	public static string Layer( string part ) => $"position: absolute; left: 0px; top: 0px; width: 100%; height: 100%; pointer-events: none; {Css( part )}";
	public static bool Hidden( string part ) => Css( part ).Contains( "display: none" );
	public static string Word( string id, string game ) => _words.GetValueOrDefault( id, game );

	/// <summary>Each frame, from PluginHudPanel: lines "id\tpart\tcss" and "id\t=word\ttext".</summary>
	internal static void Update( RustPlayer player )
	{
		var all = player is null || player.PluginStyles.Count == 0 ? "" : string.Join( "\n", player.PluginStyles );
		if ( all == _seen ) return;
		_seen = all;
		_css.Clear();
		_words.Clear();
		Revision++;
		foreach ( var line in all.Split( '\n', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var f = line.Split( '\t' );
			if ( f.Length < 3 ) continue;
			if ( f[1].StartsWith( '=' ) ) _words[f[1][1..]] = f[2];
			else _css[f[1]] = $"{_css.GetValueOrDefault( f[1], "" )} {PluginCss.Safe( f[2] )}";   // two plugins on one part: the last one wins
		}
	}

	/// <summary>A color of the server, checked, or <paramref name="other"/>.</summary>
	public static string Hex( string color, string other = "#ccff00" ) => Color.TryParse( color ?? "", out var c ) ? c.Hex : other;
	/// <summary>CSS number: invariant culture (a French client would write "6,25").</summary>
	/// <summary>The style that puts an element at <paramref name="x"/>, <paramref name="y"/> (0 to 100) of the screen: centred on the point at 50, inside the edges at 0 and 100.</summary>
	public static string At( float x, float y ) => $"position: absolute; left: {Num( x )}%; top: {Num( y )}%; transform: translate( -{Num( x )}%, -{Num( y )}% );";
	public static string Num( float v ) => (float.IsFinite( v ) ? v : 0f).ToString( "0.##", System.Globalization.CultureInfo.InvariantCulture );
	public static string Clock( float seconds ) => $"{(int)MathF.Ceiling( seconds ) / 60}:{(int)MathF.Ceiling( seconds ) % 60:00}";
	/// <summary>Where an object faces: a player's look or the vehicle they ride (<see cref="RustPlayer.HeadingYaw"/>), anything else's own yaw.</summary>
	internal static float YawOf( GameObject go ) => go.Components.Get<RustPlayer>() is { } p ? p.HeadingYaw : go.WorldRotation.Yaw();

	static readonly Dictionary<string, object> _parsed = new();

	/// <summary>The JSON after the tab of a synced "id\tjson" line, parsed once (panels read them every frame); null when unreadable.</summary>
	internal static T Read<T>( string line ) where T : class
	{
		if ( string.IsNullOrEmpty( line ) ) return null;
		if ( _parsed.TryGetValue( line, out var known ) ) return known as T;
		if ( _parsed.Count > 500 ) _parsed.Clear();
		T value = null;
		try { value = Json.Deserialize<T>( line[(line.IndexOf( '\t' ) + 1)..] ); }
		catch ( Exception e ) { Log.Warning( $"[Plugins] unreadable HUD entry: {e.Message}" ); }
		_parsed[line] = value;
		return value;
	}
}
