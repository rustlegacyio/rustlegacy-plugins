// Home: a perk for a group. Players with the permission home.use (the vip group, and admins) save homes with /sethome
// [name] and go back with /home: 10 seconds standing still, then a teleport, once every 15 minutes (admins: at once, no
// wait). Moving or being hurt cancels it. With several homes, /home opens a window to choose, or to forget one. Everyone else
// is told the command is a VIP perk. Grant it to another group with rl_perm grant <group> home.use.
// With RaidBlock.cs, no /home during a raid.
// Install: copy this file into the server's data folder, plugins/Home.cs. Settings: plugins/config/Home.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class HomeConfig
{
	public float WarmupSeconds { get; set; } = 10f;
	public float CooldownMinutes { get; set; } = 15f;
	/// <summary>Homes each player can save.</summary>
	public int MaxHomes { get; set; } = 3;
}

public class HomeData
{
	/// <summary>SteamID (the home called "home") or "SteamID name" → its place. In a lobby, the world comes first: "wipe/SteamID".</summary>
	public Dictionary<string, Vector3> Homes { get; set; } = new Dictionary<string, Vector3>();
	/// <summary>The world's last wipe these homes belong to; -1: not known yet.</summary>
	public long Wipe { get; set; } = -1;
	/// <summary>The vip group got home.use once: the server owner can take it back, it is not given again.</summary>
	public bool DefaultsGranted { get; set; }
}

public class Home : RustPlugin
{
	const string Accent = "#ccff00";

	public override string Description => /*lang*/ "Save homes and teleport back to them, a perk for VIP players. /sethome, /home";

	HomeConfig _config;
	HomeData _data;
	/// <summary>SteamID → RealTime of the last teleport.</summary>
	readonly Dictionary<string, float> _lastUse = new Dictionary<string, float>();
	/// <summary>SteamID → number of their teleport under way; gone once cancelled.</summary>
	readonly Dictionary<string, int> _leaving = new Dictionary<string, int>();
	int _count;
	/// <summary>Last wipe of the lobby's world, part of its keys; 0: a dedicated server, or not known yet.</summary>
	long _world;

	public override void OnLoaded()
	{
		_config = LoadConfig<HomeConfig>();
		_data = LoadData<HomeData>();
		RegisterPermission( "home.use" );
		if ( !_data.DefaultsGranted )
		{
			CreateGroup( "vip" );
			GrantPermission( "vip", "home.use" );
			_data.DefaultsGranted = true;
			SaveData( _data );
		}
		Every( 10f, CheckWipe );
		foreach ( var p in Players ) ShowMap( p );
		AddCommand( "sethome", OnSetHome, /*lang*/ "Save a home here (VIP)", false, "[name]" );
		AddCommand( "home", OnHome, /*lang*/ "Go back to a home (VIP)", false, "[name]" );
		AddTile( new PluginTile { Label = /*lang*/ "Homes", Command = "/home list", Icon = "home", Category = "Bases and friends", Description = /*lang*/ "Go back home, save a place" } );
	}

	public override void OnPlayerConnected( RustPlayer player ) => ShowMap( player );

	/// <summary>Their homes on their own map: a click goes there.</summary>
	void ShowMap( RustPlayer p )
	{
		foreach ( var name in HomesOf( p ) ) SetMapIcon( p, name, _data.Homes[Key( p, name )], new PluginMapIcon { Icon = "home", Color = Accent, Label = name, Edge = false, Command = $"/home {name}" } );
	}

	/// <summary>Another world than the one they were saved in: the homes go with it.</summary>
	void CheckWipe()
	{
		foreach ( var save in Scene.GetAllComponents<WorldSave>() )
		{
			if ( !save.IsLoaded ) return;
			if ( ServerSession.LobbyRequested )
			{
				// the lobbies of this machine share one data folder, each with its own world: nothing is erased, each has its own keys
				if ( save.LastWipe == _world ) return;
				foreach ( var p in Players ) foreach ( var name in HomesOf( p ) ) RemoveMapIcon( p, name );
				KeepOldHomes( save.LastWipe );
				_world = save.LastWipe;
				foreach ( var p in Players ) ShowMap( p );
				return;
			}
			if ( save.LastWipe == _data.Wipe ) return;
			if ( _data.Wipe != -1 )
			{
				foreach ( var p in Players ) foreach ( var name in HomesOf( p ) ) RemoveMapIcon( p, name );
				_data.Homes.Clear();
			}
			_data.Wipe = save.LastWipe;
			SaveData( _data );
			return;
		}
	}

	/// <summary>A lobby's homes saved before the world was part of their keys (3.7.3): they go under the world they were saved in, the one open
	/// now when it was not written down.</summary>
	void KeepOldHomes( long open )
	{
		var old = new List<string>();
		foreach ( var key in _data.Homes.Keys ) if ( !key.Split( ' ' )[0].Contains( "/" ) ) old.Add( key );
		if ( old.Count == 0 ) return;
		var world = _data.Wipe == -1 ? open : _data.Wipe;
		foreach ( var key in old )
		{
			if ( !_data.Homes.ContainsKey( $"{world}/{key}" ) ) _data.Homes[$"{world}/{key}"] = _data.Homes[key];
			_data.Homes.Remove( key );
		}
		SaveData( _data );
	}

	bool Allowed( RustPlayer p )
	{
		CheckWipe();
		// a place of a second island is someone's closed base on this one
		if ( RoomOf( p ) != null ) { Reply( p, /*lang*/ "Homes are on the main island." ); return false; }
		if ( HasPermission( p.SteamId, "home.use" ) ) return true;
		Reply( p, /*lang*/ "Homes are a <color=#ffd200><b>VIP</b></color> perk on this server." );
		return false;
	}

	string Owner( RustPlayer p ) => _world == 0 ? p.SteamId : $"{_world}/{p.SteamId}";

	string Key( RustPlayer p, string name ) => name == "" || name == "home" ? Owner( p ) : $"{Owner( p )} {name}";

	/// <summary>Names of this player's homes.</summary>
	List<string> HomesOf( RustPlayer p )
	{
		var names = new List<string>();
		var owner = Owner( p );
		foreach ( var key in _data.Homes.Keys )
			if ( key == owner ) names.Add( "home" );
			else if ( key.StartsWith( owner + " " ) ) names.Add( key.Substring( owner.Length + 1 ) );
		names.Sort();
		return names;
	}

	/// <summary>The words from this one on: a name may have spaces, typed or in the field of the window.</summary>
	static string Words( ChatCommand cmd, int from )
	{
		var name = "";
		for ( var i = from; i < cmd.Args.Length; i++ ) name += (name == "" ? "" : " ") + cmd.Arg( i );
		return name.Trim();
	}

	void OnSetHome( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( !Allowed( p ) || p.IsDead ) return;
		var name = Words( cmd, 0 );
		var mine = HomesOf( p );
		if ( name == "" )
		{
			name = "home";
			// a name left blank in the window comes as an empty word: a new home, never over the one they have
			for ( var i = 2; cmd.Args.Length > 0 && mine.Contains( name ); i++ ) name = $"home {i}";
		}
		if ( name.Length > 16 ) { Reply( p, /*lang*/ "16 letters at most." ); return; }
		if ( $"{name} ".StartsWith( "forget " ) || $"{name} ".StartsWith( "list " ) ) { Reply( p, /*lang*/ "Pick another name: <b>/home</b> already uses this word." ); return; }
		if ( !mine.Contains( name ) && mine.Count >= Math.Max( 1, _config.MaxHomes ) ) { Reply( p, Lang.Msg( "No room for another home. <b>/home forget {0}</b> frees a place.", mine[0] ) ); return; }
		_data.Homes[Key( p, name )] = p.WorldPosition;
		SaveData( _data );
		ShowMap( p );
		Notify( p, new PluginNotice { Title = /*lang*/ "Home saved", Text = Lang.Msg( "{0}, map {1}", name, MapCell( p.WorldPosition ) ), Icon = "home", Color = Accent } );
	}

	/// <summary>Seconds before this player's next teleport (0: now).</summary>
	float Wait( RustPlayer p )
	{
		if ( IsAdmin( p ) || !_lastUse.ContainsKey( p.SteamId ) ) return 0f;
		return Math.Max( 0f, _config.CooldownMinutes * 60f - (RealTime.Now - _lastUse[p.SteamId]) );
	}

	void OnHome( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( !Allowed( p ) || p.IsDead ) return;
		var mine = HomesOf( p );
		if ( cmd.Arg( 0 ) == "list" ) { Menu( p ); return; }
		if ( mine.Count == 0 ) { Reply( p, /*lang*/ "No home yet: <b>/sethome</b> where you want it." ); return; }
		if ( cmd.Arg( 0 ) == "forget" )
		{
			var old = Words( cmd, 1 );
			if ( !mine.Contains( old ) ) { Reply( p, /*lang*/ "/home forget <name>" ); return; }
			_data.Homes.Remove( Key( p, old ) );
			RemoveMapIcon( p, old );
			SaveData( _data );
			Reply( p, Lang.Msg( "Home <b>{0}</b> forgotten.", old ) );
			if ( HomesOf( p ).Count > 0 ) Menu( p );
			else CloseMenu( p );
			return;
		}
		if ( cmd.Args.Length == 0 && mine.Count > 1 ) { Menu( p ); return; }
		var name = cmd.Args.Length == 0 ? mine[0] : Words( cmd, 0 );
		if ( !mine.Contains( name ) ) { Reply( p, Lang.Msg( "You have no home called <b>{0}</b>.", name ) ); return; }
		if ( Wait( p ) > 0f ) { Reply( p, Lang.Msg( "/home again in {0} min.", (int)(Wait( p ) / 60f) + 1 ) ); return; }
		var home = _data.Homes[Key( p, name )];
		if ( IsAdmin( p ) ) { p.Teleport( home ); return; }
		var from = p.WorldPosition;
		_count++;
		var number = _count;
		_leaving[p.SteamId] = number;
		Notify( p, new PluginNotice { Id = "home", Title = Lang.Msg( "Going to {0}", name ), Text = /*lang*/ "Don't move: {time}", Icon = "home", Color = Accent, Seconds = _config.WarmupSeconds, Progress = true, Place = "top" } );
		After( _config.WarmupSeconds, () => Arrive( p, from, home, number ) );
		After( 0.5f, () => Watch( p, from, number ) );
	}

	void Menu( RustPlayer p )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Homes", Icon = "home", Color = Accent, Text = Lang.Msg( "{0} of {1} saved.", HomesOf( p ).Count, Math.Max( 1, _config.MaxHomes ) ) };
		var names = HomesOf( p );
		if ( names.Count < Math.Max( 1, _config.MaxHomes ) )
		{
			menu.Fields.Add( new PluginMenuField { Id = "name", Label = /*lang*/ "Name", Hint = /*lang*/ "16 letters at most", Value = names.Contains( "home" ) ? "" : "home" } );
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Save a home here", Icon = "add_location", Color = Accent, Command = "/sethome {name}" } );
		}
		foreach ( var name in names )
		{
			var at = _data.Homes[Key( p, name )];
			menu.Buttons.Add( new PluginMenuButton { Label = name, Description = Lang.Msg( "Map {0}, {1} m {2}", MapCell( at ), $"{Meters( p.WorldPosition, at ):#,0}", Lang.Phrase( Compass( p.WorldPosition, at ) ) ), Icon = "home", Command = $"/home {name}", Wait = Wait( p ), Color = Accent } );
		}
		foreach ( var name in names ) menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Forget", Label = name, Icon = "delete", Command = $"/home forget {name}" } );
		ShowMenu( p, menu );
	}

	void Cancel( RustPlayer p, string why )
	{
		if ( !_leaving.Remove( p.SteamId ) ) return;
		Notify( p, new PluginNotice { Id = "home", Title = /*lang*/ "Teleport cancelled", Text = why, Icon = "close", Color = "#ff5a4d", Place = "top", Seconds = 3f } );
	}

	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		if ( info.Attacker == null || !_leaving.ContainsKey( victim.SteamId ) ) return null;
		// a moment later: a safe zone or a server without PvP may refuse this hit
		var before = victim.Health;
		After( 0f, () => { if ( victim.IsValid() && victim.Health < before ) Cancel( victim, /*lang*/ "You were hurt" ); } );
		return null;   // only watching
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info ) => _leaving.Remove( player.SteamId );
	public override void OnPlayerDisconnected( RustPlayer player ) => _leaving.Remove( player.SteamId );

	/// <summary>During the whole wait: moving away cancels at once, even for who would be back in time.</summary>
	void Watch( RustPlayer p, Vector3 from, int number )
	{
		if ( p == null || !p.IsValid || !_leaving.ContainsKey( p.SteamId ) || _leaving[p.SteamId] != number ) return;
		if ( p.WorldPosition.Distance( from ) > 50f ) { Cancel( p, RoomOf( p ) != null ? /*lang*/ "You left the island" : /*lang*/ "You moved" ); return; }
		After( 0.5f, () => Watch( p, from, number ) );
	}

	void Arrive( RustPlayer p, Vector3 from, Vector3 home, int number )
	{
		if ( p != null && p.IsValid && RoomOf( p ) != null ) { Cancel( p, /*lang*/ "You left the island" ); return; }
		if ( p == null || !p.IsValid || p.IsDead || !_leaving.ContainsKey( p.SteamId ) || _leaving[p.SteamId] != number ) return;
		if ( p.WorldPosition.Distance( from ) > 50f ) { Cancel( p, /*lang*/ "You moved" ); return; }
		// a raid that started meanwhile (RaidBlock.cs)
		var blocked = CallPlugin( "RaidBlock", "blocked", p.SteamId );
		if ( blocked != null && blocked != "0" ) { Cancel( p, /*lang*/ "A raid is under way" ); return; }
		_leaving.Remove( p.SteamId );
		_lastUse[p.SteamId] = RealTime.Now;
		PlaySound( "plugin_teleport", from );
		p.Teleport( home );
		PlaySound( "plugin_teleport", home );
	}
}
