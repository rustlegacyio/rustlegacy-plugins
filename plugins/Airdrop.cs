// Airdrop: shows where the supply drops are. When a plane drops a crate, every player gets a chat line with its distance
// and direction, a marker follows the crate on screen and on the map (G), and the HUD shows the nearest one.
// Each player picks what they see, kept in plugins/data/Airdrop.json:
//   /airdrop                  the crates on the island and your settings
//   /airdrop settings         a menu to switch each part on or off
//   /airdrop chat|hud|marker on|off    one part;  /airdrop on|off    all of them
// Legacy had none of this: players watched the plane and the smoke. Install it only if you want that race shorter.
// Install: copy this file into the server's data folder, plugins/Airdrop.cs. Server settings: plugins/config/Airdrop.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

/// <summary>What the server allows (a part switched off here is off for everyone).</summary>
public class AirdropConfig
{
	/// <summary>A chat line when a crate is dropped.</summary>
	public bool ChatOnDrop { get; set; } = true;
	/// <summary>A marker on each crate, on screen and on the map.</summary>
	public bool Markers { get; set; } = true;
	/// <summary>The nearest crate in the top right corner of the HUD.</summary>
	public bool HudText { get; set; } = true;
	/// <summary>Seconds between two updates of the markers and the HUD.</summary>
	public float UpdateSeconds { get; set; } = 1f;
}

/// <summary>What one player wants to see.</summary>
public class AirdropPrefs
{
	public bool Chat { get; set; } = true;
	public bool Hud { get; set; } = true;
	public bool Marker { get; set; } = true;
}

public class AirdropData
{
	/// <summary>SteamID → settings of the players who changed them (the others see everything).</summary>
	public Dictionary<string, AirdropPrefs> Players { get; set; } = new Dictionary<string, AirdropPrefs>();
	/// <summary>Older version of this file: SteamIDs who typed /airdrop off. Moved into Players when read.</summary>
	public List<string> Off { get; set; } = new List<string>();
}

public class Airdrop : RustPlugin
{
	const int MaxMarkers = 10;
	AirdropConfig _config;
	AirdropData _data;
	readonly List<SupplyCrate> _crates = new List<SupplyCrate>();

	public override string TileNote( RustPlayer player )
	{
		Prune();
		return _crates.Count > 0 ? $"{_crates.Count} now" : "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<AirdropConfig>();
		_data = LoadData<AirdropData>();
		foreach ( var id in _data.Off ) _data.Players[id] = new AirdropPrefs { Chat = false, Hud = false, Marker = false };
		_data.Off.Clear();
		AddCommand( "airdrop", OnCommand, "Where the airdrops are, and what you see of them", false, "[settings | on | off | chat|hud|marker on|off]" );
		AddTile( new PluginTile { Label = "Airdrops", Command = "/airdrop", Icon = "flight", Category = "World", Description = "Where they are" } );
		foreach ( var crate in Scene.GetAllComponents<SupplyCrate>() ) _crates.Add( crate );   // dropped before a restart of the plugins
		Every( _config.UpdateSeconds, Refresh );
	}

	AirdropPrefs Prefs( RustPlayer p ) => _data.Players.ContainsKey( p.SteamId ) ? _data.Players[p.SteamId] : new AirdropPrefs();

	/// <summary>The player's settings, created on first change and saved at once: they survive restarts and wipes.</summary>
	void Change( RustPlayer p, string part, bool on )
	{
		var prefs = Prefs( p );
		if ( part == "chat" || part == "all" ) prefs.Chat = on;
		if ( part == "hud" || part == "all" ) prefs.Hud = on;
		if ( part == "marker" || part == "all" ) prefs.Marker = on;
		_data.Players[p.SteamId] = prefs;
		SaveData( _data );
		Refresh();
	}

	public override void OnAirdrop( SupplyCrate crate )
	{
		_crates.Add( crate );
		if ( !_config.ChatOnDrop ) return;
		foreach ( var p in Players )
			if ( Prefs( p ).Chat ) Reply( p, $"A supply drop is falling <b>{Meters( p.WorldPosition, crate.WorldPosition )} m {Compass( p.WorldPosition, crate.WorldPosition )}</b> of you (map {MapCell( crate.WorldPosition )})." );
	}

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var a = cmd.Arg( 0 );
		var b = cmd.Arg( 1 );
		if ( a == "on" || a == "off" ) { Change( p, "all", a == "on" ); Reply( p, a == "on" ? "Airdrops shown again." : "Airdrops hidden. <b>/airdrop on</b> to see them again." ); return; }
		if ( (a == "chat" || a == "hud" || a == "marker") && (b == "on" || b == "off") ) { Change( p, a, b == "on" ); Settings( p ); return; }
		if ( a == "settings" ) { Settings( p ); return; }
		Prune();
		if ( _crates.Count == 0 ) Reply( p, "No supply drop on the island right now." );
		foreach ( var crate in _crates )
			Reply( p, $"Supply drop <b>{Meters( p.WorldPosition, crate.WorldPosition )} m {Compass( p.WorldPosition, crate.WorldPosition )}</b> (map {MapCell( crate.WorldPosition )})" );
		var prefs = Prefs( p );
		Reply( p, $"You see: chat {OnOff( prefs.Chat && _config.ChatOnDrop )}, HUD {OnOff( prefs.Hud && _config.HudText )}, markers {OnOff( prefs.Marker && _config.Markers )}. <b>/airdrop settings</b> to change." );
	}

	static string OnOff( bool on ) => on ? "<color=#ccff00>on</color>" : "<color=#ff6a4d>off</color>";

	/// <summary>A menu of three switches; a click flips one and shows the menu again.</summary>
	void Settings( RustPlayer p )
	{
		var prefs = Prefs( p );
		var menu = new PluginMenu { Title = "Airdrop", Icon = "flight", Color = "#ccff00", Text = "What you see when a supply drop falls. Saved for your next visits.", KeepOpen = true };
		menu.Buttons.Add( Switch( "Chat message", "A line when a crate falls", "chat", prefs.Chat, _config.ChatOnDrop ) );
		menu.Buttons.Add( Switch( "Nearest crate", "Its distance in the top right corner", "hud", prefs.Hud, _config.HudText ) );
		menu.Buttons.Add( Switch( "Markers", "On your screen, the map and the compass", "marker", prefs.Marker, _config.Markers ) );
		ShowMenu( p, menu );
	}

	static PluginMenuButton Switch( string label, string about, string part, bool on, bool allowed ) => allowed
		? new PluginMenuButton { Label = label, Description = about, Icon = on ? "check_box" : "check_box_outline_blank", Note = on ? "On" : "Off", Command = $"/airdrop {part} {(on ? "off" : "on")}", Selected = on }
		: new PluginMenuButton { Label = label, Description = "Off on this server", Icon = "block", Disabled = true };

	/// <summary>Crates that despawned or were destroyed leave the list (plain loop: RemoveAll takes a Predicate the script
	/// engine does not pass).</summary>
	void Prune()
	{
		for ( var i = _crates.Count - 1; i >= 0; i-- )
			if ( _crates[i] == null || !_crates[i].IsValid ) _crates.RemoveAt( i );
	}

	void Refresh()
	{
		Prune();
		foreach ( var p in Players )
		{
			var prefs = Prefs( p );
			var markers = _config.Markers && prefs.Marker;
			for ( var i = 0; i < MaxMarkers; i++ )
			{
				if ( i >= _crates.Count || !markers ) RemoveMarker( p, $"crate{i}" );
				else SetMarker( p, $"crate{i}", _crates[i].WorldPosition, "Supply drop" );
			}
			SupplyCrate nearest = null;
			foreach ( var crate in _crates )
				if ( nearest == null || Meters( p.WorldPosition, crate.WorldPosition ) < Meters( p.WorldPosition, nearest.WorldPosition ) ) nearest = crate;
			if ( nearest == null || !_config.HudText || !prefs.Hud ) RemoveHudText( p, "nearest" );
			else SetHudText( p, "nearest", $"<color=#ccff00>Supply drop</color> <b>{Meters( p.WorldPosition, nearest.WorldPosition )} m</b> {Compass( p.WorldPosition, nearest.WorldPosition )} ({MapCell( nearest.WorldPosition )})" );
		}
	}
}
