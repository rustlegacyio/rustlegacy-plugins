// Jail (admins): /jail here puts the jail where you stand, /jail opens a window to jail a player (minutes, reason) and to
// release one. Typed: /jail Bob 30 toxic chat, /jail release Bob.
// A prisoner keeps their inventory, takes and does no damage, holds, places, loots and drops nothing, and runs no plugin
// command but the allowed ones. If they die anyway they come back in the jail with their things. Only time online counts;
// leaving the server does not end it. Then they go back where they were. While they are offline they sleep where they were
// taken from, not in the jail.
// Install: copy this file into the server's data folder, plugins/Jail.cs. Settings: plugins/config/Jail.json.
// Script engine rules: write RustLegacy.DamageInfo, test objects with != null, no static fields that change, callbacks with
// one parameter at most.
using RustLegacy;

public class JailConfig
{
	/// <summary>Meters from the middle of the jail to its wall.</summary>
	public float Radius { get; set; } = 5f;
	public string WallColor { get; set; } = "#ff9a3c";
	public int MaxMinutes { get; set; } = 1440;
	/// <summary>Plugin commands a prisoner may still run, without the /. The game's own (whispers, /report) always work.</summary>
	public List<string> AllowedCommands { get; set; } = new List<string> { "info", "help", "rules", "wipe" };
}

public class JailTerm
{
	public string Name { get; set; } = "";
	/// <summary>Seconds left, counted online only. 0: free, sent back as soon as they are there and alive.</summary>
	public float Seconds { get; set; }
	public string Reason { get; set; } = "";
	public string By { get; set; } = "";
	/// <summary>Where they were taken from.</summary>
	public Vector3 Return { get; set; }
	/// <summary>The wipe they were jailed in: after another one their things and their place are gone.</summary>
	public long Wipe { get; set; }
	/// <summary>They died in jail: what they carried, given back when they respawn. Null otherwise.</summary>
	public List<WorldSave.SlotData> Inventory { get; set; }
}

public class JailData
{
	public bool Placed { get; set; }
	public Vector3 Spot { get; set; }
	/// <summary>SteamID → their sentence.</summary>
	public Dictionary<string, JailTerm> Prisoners { get; set; } = new Dictionary<string, JailTerm>();
}

public class Jail : RustPlugin
{
	const string Accent = "#ff9a3c";
	const string Red = "#ff5a4d";
	const string Green = "#9be15d";

	JailConfig _config;
	JailData _data;
	bool _dirty;
	float _lastTick;
	/// <summary>SteamID → text of their plaque.</summary>
	readonly Dictionary<string, string> _plaque = new Dictionary<string, string>();
	/// <summary>SteamID → RealTime until which nothing hurts them: they may have been taken in the air.</summary>
	readonly Dictionary<string, float> _safeUntil = new Dictionary<string, float>();

	public override string Description => "Admins send a player to jail for some minutes. /jail";

	public override void OnLoaded()
	{
		_config = LoadConfig<JailConfig>();
		_data = LoadData<JailData>();
		AddCommand( "jail", OnCommand, "Jail a player (prisoners: your time left)", false, "" );
		AddTile( new PluginTile { Label = "Jail", Command = "/jail", Icon = "lock", AdminOnly = true } );
		AddPlayerAction( "Jail", "/jail pick {id}", "lock", true );
		if ( _data.Placed ) PlaceWall();
		_lastTick = RealTime.Now;
		// a reload: who respawned while the plugin was away gets their things now
		foreach ( var p in Players ) if ( !p.IsDead ) GiveBack( p );
		Every( 1f, Tick );
		Every( 30f, Save );
	}

	/// <summary>Without the plugin nothing holds nor protects them: back where they were. After a reload the first tick takes
	/// them again.</summary>
	public override void OnUnloaded()
	{
		foreach ( var p in Players ) if ( InJail( p ) && !p.IsDead ) p.Teleport( WayBack( p ) );
		SaveData( _data );
	}

	void Save()
	{
		if ( !_dirty ) return;
		_dirty = false;
		SaveData( _data );
	}

	long Wipe()
	{
		var save = Scene.GetAllComponents<WorldSave>().FirstOrDefault();
		return save != null ? save.LastWipe : 0;
	}

	/// <summary>Where they were taken from; after a wipe, a spawn point.</summary>
	Vector3 WayBack( RustPlayer p )
	{
		var term = _data.Prisoners[p.SteamId];
		return term.Wipe == Wipe() ? term.Return : RustGameManager.FindSpawnPosition( Scene );
	}

	bool InJail( RustPlayer p ) => p != null && _data.Prisoners.ContainsKey( p.SteamId );

	bool IsPrisoner( GameObject attacker )
	{
		if ( _data.Prisoners.Count == 0 || attacker == null || !attacker.IsValid() ) return false;
		return InJail( attacker.Components.GetInAncestorsOrSelf<RustPlayer>() );
	}

	string Span( float seconds )
	{
		var s = (int)seconds;
		if ( s >= 3600 ) return $"{s / 3600} h {s % 3600 / 60:00}";
		return s >= 60 ? $"{(s + 59) / 60} min" : $"{s / 10 * 10 + 10} s";
	}

	/// <summary>No tags in the windows and the chat.</summary>
	string Plain( string text )
	{
		var clean = (text ?? "").Replace( "<", "" ).Replace( ">", "" ).Trim();
		return clean.Length > 64 ? clean.Substring( 0, 64 ) : clean;
	}

	// ------------------------------------------------------------------ the place

	void PlaceWall()
	{
		var zone = AddZone( "jail", _data.Spot, Math.Max( 2f, _config.Radius ), 20f );
		zone.Wall = _config.WallColor;
		zone.WallStyle = "grid";
		zone.Solid = "both";   // prisoners stay in, nobody walks in to them
		zone.NoRadiation = true;
	}

	/// <summary>Anyone else who is inside (an admin, a bystander when the jail was placed) may walk out.</summary>
	public override void OnZoneEnter( RustPlayer player, PluginZone zone )
	{
		if ( !InJail( player ) ) zone.Allow( player, true );
	}
	public override void OnZoneExit( RustPlayer player, PluginZone zone ) => zone.Allow( player, false );

	void LockUp( RustPlayer p )
	{
		var zone = FindZone( "jail" );
		if ( zone != null ) zone.Allow( p, false );
		if ( p.IsFlying ) SetFly( p, false );
		p.Teleport( _data.Spot + Vector3.Up * 10f );
	}

	// ------------------------------------------------------------------ sentences

	void Tick()
	{
		var elapsed = RealTime.Now - _lastTick;
		_lastTick = RealTime.Now;
		if ( _data.Prisoners.Count == 0 ) return;
		var zone = FindZone( "jail" );
		foreach ( var p in Players.ToList() )
		{
			if ( !InJail( p ) ) continue;
			var term = _data.Prisoners[p.SteamId];
			term.Seconds = Math.Max( 0f, term.Seconds - elapsed );
			_dirty = true;
			if ( p.IsDead ) continue;   // they respawn in the jail first
			if ( term.Seconds <= 0f ) { Free( p ); continue; }
			if ( zone != null && !zone.Contains( p.WorldPosition ) ) LockUp( p );   // just connected, the jail moved, or they found a way out
			var text = $"JAIL {Span( term.Seconds )}";
			if ( _plaque.ContainsKey( p.SteamId ) && _plaque[p.SteamId] == text ) continue;
			_plaque[p.SteamId] = text;
			SetStatus( p, "jail", text, Accent, "lock" );
		}
	}

	void Free( RustPlayer p )
	{
		var back = WayBack( p );
		GiveBack( p );
		_data.Prisoners.Remove( p.SteamId );
		SaveData( _data );
		_plaque.Remove( p.SteamId );
		RemoveStatus( p, "jail" );
		_safeUntil[p.SteamId] = RealTime.Now + 10f;
		p.Teleport( back );
		// taken from inside the jail's own wall: they may walk out
		var zone = FindZone( "jail" );
		if ( zone != null && zone.Contains( back ) ) zone.Allow( p, true );
		Notify( p, new PluginNotice { Id = "jail", Title = "You are free", Icon = "lock_open", Color = Green, Seconds = 6, Sound = "plugin_unlock" } );
	}

	/// <summary>Gives back what they carried when they died in jail, once.</summary>
	void GiveBack( RustPlayer p )
	{
		if ( !InJail( p ) || _data.Prisoners[p.SteamId].Inventory == null ) return;
		if ( _data.Prisoners[p.SteamId].Wipe == Wipe() ) RestoreInventory( p, _data.Prisoners[p.SteamId].Inventory );
		_data.Prisoners[p.SteamId].Inventory = null;
		SaveData( _data );
	}

	void Sentence( RustPlayer admin, RustPlayer p, int minutes, string reason )
	{
		if ( p != admin && IsAdmin( p ) && !AdminMenu.IsOwnerConnection( admin.Network.Owner ) ) { Reply( admin, "Admins are out of reach." ); return; }
		var term = InJail( p ) ? _data.Prisoners[p.SteamId] : new JailTerm { Return = p.WorldPosition, Wipe = Wipe() };   // a second sentence keeps the way back
		term.Name = Plain( p.DisplayName );
		term.Seconds = minutes * 60f;
		term.Reason = reason == "" ? "No reason given" : reason;
		term.By = Plain( admin.DisplayName );
		_data.Prisoners[p.SteamId] = term;
		SaveData( _data );
		Puts( $"{term.Name} ({p.SteamId}) jailed {minutes} min by {term.By}: {term.Reason}" );
		CloseBox( p );
		if ( !p.IsDead ) LockUp( p );
		Notify( p, new PluginNotice { Id = "jail", Title = $"Jailed for {minutes} min", Text = $"{term.Reason}. Only time online counts.", Icon = "lock", Color = Red, Seconds = 12, Sound = "plugin_slam" } );
		Broadcast( $"<b>{term.Name}</b> is in jail for {minutes} min: {term.Reason}" );
	}

	public override void OnPlayerConnected( RustPlayer player )
	{
		_plaque.Remove( player.SteamId );
		if ( !InJail( player ) || player.IsDead || _data.Prisoners[player.SteamId].Inventory == null ) return;
		// alive with things put aside: the world went back to before their death (a crash), they carry them already
		_data.Prisoners[player.SteamId].Inventory = null;
		SaveData( _data );
	}

	/// <summary>Their body sleeps where they were taken from: in the jail anyone could shoot it through the wall.</summary>
	public override void OnPlayerDisconnected( RustPlayer player )
	{
		if ( !InJail( player ) ) return;
		if ( !player.IsDead ) player.Teleport( WayBack( player ) );   // where their sleeper lies
		SaveData( _data );
	}

	// ------------------------------------------------------------------ death in jail

	/// <summary>Nothing hurts them, but they can still kill themself: their things wait for them.</summary>
	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		if ( !InJail( player ) ) return;
		_data.Prisoners[player.SteamId].Inventory = SaveInventory( player );
		SaveData( _data );
	}
	public override bool? CanDropDeathBag( RustPlayer player ) => InJail( player ) ? false : null;
	public override Vector3? OnPlayerRespawn( RustPlayer player )
	{
		if ( !InJail( player ) ) return null;
		return _data.Spot + Vector3.Up * 10f;
	}
	public override void OnPlayerRespawned( RustPlayer player ) => GiveBack( player );

	// ------------------------------------------------------------------ what a prisoner cannot do

	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		if ( InJail( victim ) || IsPrisoner( info.Attacker ) ) return false;
		if ( _safeUntil.ContainsKey( victim.SteamId ) && RealTime.Now < _safeUntil[victim.SteamId] && info.Attacker == null ) return false;   // the fall, not a fight
		return null;
	}
	public override bool? CanDamageBuilding( GameObject target, RustLegacy.DamageInfo info ) => IsPrisoner( info.Attacker ) ? false : null;
	public override bool? CanDamageBot( HostileBot bot, RustLegacy.DamageInfo info ) => IsPrisoner( info.Attacker ) ? false : null;
	public override bool? CanDamageVehicle( Vehicle vehicle, RustLegacy.DamageInfo info ) => IsPrisoner( info.Attacker ) ? false : null;
	public override bool? CanBotTarget( HostileBot bot, RustPlayer player ) => InJail( player ) ? false : null;
	public override bool? CanHoldItem( RustPlayer player, ItemDefinition item ) => InJail( player ) ? false : null;
	public override bool? CanLoot( RustPlayer player, GameObject container ) => InJail( player ) ? false : null;
	public override bool? CanDropItem( RustPlayer player, ItemDefinition item ) => InJail( player ) ? false : null;
	public override bool? CanUseDoor( RustPlayer player, GameObject door ) => InJail( player ) ? false : null;
	public override bool? CanEnterVehicle( RustPlayer player, Vehicle vehicle ) => InJail( player ) ? false : null;
	/// <summary>The tool they held when they were jailed stays in hand: it gathers nothing.</summary>
	public override int? OnGather( RustPlayer player, ItemDefinition item, int amount ) => InJail( player ) ? 0 : null;

	/// <summary>Prisoners build nothing, and nobody but an admin builds on the jail.</summary>
	public override bool? CanBuild( RustPlayer player, ItemDefinition item, Vector3 position )
	{
		if ( InJail( player ) ) return false;
		if ( !_data.Placed || IsAdmin( player ) || Meters( position, _data.Spot ) > _config.Radius + 5f ) return null;
		Reply( player, "No building next to the jail." );
		return false;
	}

	public override string CanRunCommand( RustPlayer player, string command, string[] args )
	{
		if ( !InJail( player ) || command == "jail" || _config.AllowedCommands.Contains( command ) ) return null;
		return $"<color={Accent}>Jail</color>: no /{command} for {Span( _data.Prisoners[player.SteamId].Seconds )}.";
	}

	/// <summary>"jailed", SteamID: "yes", for a plugin that moves players.</summary>
	public override string OnPluginCall( string method, string[] args ) => method == "jailed" && args.Length > 0 && _data.Prisoners.ContainsKey( args[0] ) ? "yes" : null;

	// ------------------------------------------------------------------ /jail

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( !IsAdmin( p ) )
		{
			if ( InJail( p ) ) Reply( p, $"{Span( _data.Prisoners[p.SteamId].Seconds )} left: {_data.Prisoners[p.SteamId].Reason}" );
			else Reply( p, "Admins only." );
			return;
		}
		var what = cmd.Arg( 0 );
		if ( what == "" ) NewMenu( p, null );
		else if ( what == "here" ) PlaceHere( p );
		else if ( what == "list" ) ListMenu( p );
		else if ( what == "pick" ) NewMenu( p, cmd.Arg( 1 ) != "" ? FindPlayer( cmd.Args[1] ) : null );
		else if ( what == "release" ) Release( p, string.Join( " ", cmd.Args ).Substring( 7 ).Trim() );
		else JailPlayer( cmd );
	}

	void PlaceHere( RustPlayer p )
	{
		if ( InJail( p ) ) { Reply( p, "You are in jail: release yourself first." ); return; }
		_data.Spot = p.WorldPosition;
		_data.Placed = true;
		SaveData( _data );
		// a new zone rather than a moved one: whoever stands here now may walk out. A moment later: the old one is gone by then
		RemoveZone( "jail" );
		After( 0.2f, PlaceWall );
		Reply( p, $"The jail is here ({MapCell( _data.Spot )}), {_config.Radius:0} m around you. You can walk out. <b>/jail</b> to fill it." );
	}

	/// <summary>/jail Bob 30 toxic chat, also what the window's button sends.</summary>
	void JailPlayer( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( !_data.Placed ) { Reply( p, "No jail yet: stand where it should be and type <b>/jail here</b>." ); return; }
		var target = FindPlayer( cmd.Args[0] );
		if ( target == null ) { Reply( p, $"No player called {Plain( cmd.Args[0] )} online." ); return; }
		if ( Playing( target ) != "" ) { Reply( p, $"{Plain( target.DisplayName )} is in a mini-game ({Playing( target )}): wait for its end." ); return; }
		if ( RoomOf( target ) != null ) { Reply( p, $"{Plain( target.DisplayName )} is in {RoomOf( target ).Title}: wait for their return." ); return; }
		var minutes = 0;
		if ( !int.TryParse( cmd.Arg( 1 ), out minutes ) || minutes < 1 || minutes > _config.MaxMinutes ) { Reply( p, $"/jail player minutes reason, 1 to {_config.MaxMinutes} minutes" ); return; }
		var reason = "";
		for ( var i = 2; i < cmd.Args.Length; i++ ) reason += (i > 2 ? " " : "") + cmd.Args[i];
		Sentence( p, target, minutes, Plain( reason ) );
		ListMenu( p );
	}

	void Release( RustPlayer p, string who )
	{
		var id = "";
		foreach ( var key in _data.Prisoners.Keys )
			if ( who != "" && (key == who || string.Equals( _data.Prisoners[key].Name, who, StringComparison.OrdinalIgnoreCase )) ) id = key;
		if ( id == "" ) { Reply( p, "No such prisoner." ); ListMenu( p ); return; }
		var name = _data.Prisoners[id].Name;
		_data.Prisoners[id].Seconds = 0f;   // offline or dead: sent back when they are there
		SaveData( _data );
		foreach ( var other in Players.ToList() ) if ( other.SteamId == id && !other.IsDead ) Free( other );
		Reply( p, $"<b>{name}</b> is free." );
		ListMenu( p );
	}

	PluginMenu Window( string tab )
	{
		var held = 0;
		foreach ( var key in _data.Prisoners.Keys ) if ( _data.Prisoners[key].Seconds > 0f ) held++;
		var menu = new PluginMenu { Title = "Jail", Icon = "lock", Color = Accent, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = "Jail a player", Icon = "gavel", Command = "/jail", Selected = tab == "new" } );
		menu.Tabs.Add( new PluginMenuButton { Label = $"Prisoners ({held})", Icon = "group", Command = "/jail list", Selected = tab == "list" } );
		menu.Footer = _data.Placed ? $"The jail is in {MapCell( _data.Spot )}. /jail here moves it where you stand." : "No jail yet: stand where it should be and type /jail here.";
		return menu;
	}

	/// <summary>Minutes and reason, the player, then the button that names them: nobody is jailed by a slip of the mouse.</summary>
	void NewMenu( RustPlayer p, RustPlayer picked )
	{
		var menu = Window( "new" );
		if ( !_data.Placed )
		{
			menu.Buttons.Add( new PluginMenuButton { Label = "Put the jail here", Description = $"{_config.Radius:0} m around where you stand", Icon = "my_location", Command = "/jail here" } );
			menu.KeepOpen = false;
			ShowMenu( p, menu );
			return;
		}
		menu.Search = true;
		menu.Fields.Add( new PluginMenuField { Id = "minutes", Label = "Minutes", Hint = "Online time", Type = "slider", Min = 5, Max = Math.Max( 5, Math.Min( 240, _config.MaxMinutes ) ), Step = 5, Value = "15" } );
		menu.Fields.Add( new PluginMenuField { Id = "reason", Label = "Reason", Placeholder = "Toxic chat" } );
		if ( picked != null ) menu.Buttons.Add( new PluginMenuButton { Label = $"Jail <b>{Plain( picked.DisplayName )}</b>", Icon = "lock", Color = Red, Group = "Ready", Command = "/jail " + picked.SteamId + " {minutes} {reason}" } );
		foreach ( var other in Players )
			menu.Buttons.Add( new PluginMenuButton { Label = Plain( other.DisplayName ), Icon = InJail( other ) ? "lock" : "person", Group = "Player", Command = $"/jail pick {other.SteamId}", Selected = other == picked } );
		ShowMenu( p, menu );
	}

	void ListMenu( RustPlayer p )
	{
		var menu = Window( "list" );
		var online = new List<string>();
		foreach ( var other in Players ) online.Add( other.SteamId );
		foreach ( var id in _data.Prisoners.Keys )
		{
			var term = _data.Prisoners[id];
			if ( term.Seconds <= 0f ) continue;
			var away = online.Contains( id ) ? "" : "  <color=#888888>offline</color>";
			menu.Buttons.Add( new PluginMenuButton { Label = $"<b>{term.Name}</b>{away}", Description = $"{term.Reason}, by {term.By}", Icon = "person", Note = $"{Span( term.Seconds )} left" } );
			menu.Buttons.Add( new PluginMenuButton { Label = $"Release {term.Name}", Icon = "lock_open", Color = Green, Command = $"/jail release {id}" } );
		}
		if ( menu.Buttons.Count == 0 ) menu.Text = "Nobody is in jail.";
		ShowMenu( p, menu );
	}
}
