// MapMaker: build an arena, a flag map or a race track in the game, save it, and the mini-games use it.
// Open it from the plugin menu (or /mapmaker), where you want to build: you fly there alone, out of sight of everyone, and your own things wait for you.
// Pick an object in the window: it follows your view, click to place it. The keys are written on your screen: the wheel turns it, R makes the wheel tilt,
// lean or raise it, F turns the grid off, right click removes what you look at, X takes back the last action, Q opens the window again.
// Places tells the games what is where: spawn points, flag bases, goals, checkpoints in their order, the edge of the arena.
// Each saved map is one file, plugins/data/MapMaker/<name>.json: copy it to the same folder of another server to share it. A file from elsewhere is checked:
// an object this server does not know is left out, and the window says so.
// Admins, and who has the permission mapmaker.use. More objects to place: MoreObjects in plugins/config/MapMaker.json.
// Other plugins: CallPlugin( "MapMaker", "maps", "arena" | "ctf" | "race" ) lists the maps ready to play, one per line; "load", name, room.Id puts one in
// that room; "places", name only tells its places. The last two answer lines for PluginMap.Read.
// Install: copy this file into the server's data folder, plugins/MapMaker.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class MapMakerObject
{
	public string Name { get; set; } = "";
	/// <summary>Its heading in the window.</summary>
	public string Group { get; set; } = "More";
	/// <summary>A model of the game or an s&box package, as in SpawnProp.</summary>
	public string Model { get; set; } = "";
	/// <summary>"center", "edge" or "corner" for a building piece (PluginPlacing), "" for anything else.</summary>
	public string Piece { get; set; } = "";
}

public class MapMakerConfig
{
	/// <summary>Objects in one map, 500 at most.</summary>
	// shortcut: each object is a networked one, on every machine of the game, as for PluginRoom.Dress (200 at most); one object that holds the list, if big maps cost frames
	public int MaxProps { get; set; } = 200;
	public List<MapMakerObject> MoreObjects { get; set; } = new List<MapMakerObject>();
}

/// <summary>What someone was building, not saved as a map yet.</summary>
public class MapMakerDraft
{
	/// <summary>Someone else saved that map since it was opened.</summary>
	public bool Outdated { get; set; }
	/// <summary>The saved map it changes, "": a new one.</summary>
	public string Name { get; set; } = "";
	public PluginMap Map { get; set; }
	public Vector3 At { get; set; }
}

public class MapMakerData
{
	/// <summary>By SteamID.</summary>
	public Dictionary<string, MapMakerDraft> Drafts { get; set; } = new Dictionary<string, MapMakerDraft>();
}

public class MapMakerStep
{
	public PluginMapThing Thing { get; set; }
	public int Index { get; set; }
	/// <summary>Placed, else removed.</summary>
	public bool Added { get; set; }
	/// <summary>Taken back together with the one before: the second Red flag base took the place of the first.</summary>
	public bool Linked { get; set; }
}

/// <summary>Someone building, in a room of their own.</summary>
public class MapMakerSession
{
	public RustPlayer P { get; set; }
	public string SteamId { get; set; } = "";
	public PluginRoom Room { get; set; }
	public string Name { get; set; } = "";
	public PluginMap Map { get; set; }
	public Vector3 At { get; set; }
	public string Tab { get; set; } = "objects";
	public List<MapMakerStep> Steps { get; set; } = new List<MapMakerStep>();
	public Dictionary<PluginMapThing, GameObject> Shown { get; set; } = new Dictionary<PluginMapThing, GameObject>();
	public Dictionary<PluginMapThing, string> Zones { get; set; } = new Dictionary<PluginMapThing, string>();
	public int LastZone { get; set; }
	/// <summary>In hand: an object, or a place of the games (its type, team and radius).</summary>
	public MapMakerObject Held { get; set; }
	public PluginMapThing Place { get; set; }
	/// <summary>Someone else saved the same map since it was opened: asked before it is replaced.</summary>
	public bool Outdated { get; set; }
	/// <summary>Not saved as a map, and not in the drafts' file yet.</summary>
	public bool Changed { get; set; }
	public bool Unwritten { get; set; }
}

public class MapMaker : RustPlugin
{
	const string Accent = "#ccff00";
	const string Red = "#ff5a50";
	const string MayBuild = "mapmaker.use";
	const float M = 39.37f;
	/// <summary>Race refuses two checkpoints closer than this.</summary>
	const float CheckpointMeters = 25f;

	public override string Description => /*lang*/ "Build arenas and race tracks in the game, save them, and the mini-games use them";

	MapMakerConfig _config;
	MapMakerData _data;
	/// <summary>The files of plugins/data/MapMaker that can be used, and what was wrong with a file, by name.</summary>
	readonly Dictionary<string, PluginMap> _maps = new Dictionary<string, PluginMap>();
	readonly Dictionary<string, string> _wrong = new Dictionary<string, string>();
	readonly List<MapMakerSession> _sessions = new List<MapMakerSession>();

	readonly List<MapMakerObject> _objects = new List<MapMakerObject>();

	public override void OnLoaded()
	{
		_config = LoadConfig<MapMakerConfig>();
		_data = LoadData<MapMakerData>();
		AddObjects();
		foreach ( var more in _config.MoreObjects ) if ( more.Name != "" && more.Model != "" ) _objects.Add( more );
		RegisterPermission( MayBuild );
		AddCommand( "mapmaker", OnCommand, /*lang*/ "Build arenas and race tracks for the mini-games (admins)" );
		AddTile( new PluginTile { Label = /*lang*/ "Map maker", Command = "/mapmaker", Icon = "map", AdminOnly = true, Permission = MayBuild, Description = /*lang*/ "Build arenas and race tracks for the mini-games" } );
		Every( 5f, Tick );
		ReadMaps();
	}

	/// <summary>All of them are in the game's package: the island or an item uses them.</summary>
	void AddObjects()
	{
		O( /*lang*/ "Cover", /*lang*/ "Barrel", "barrelgreen" ); O( /*lang*/ "Cover", /*lang*/ "Red barrel", "barrelred" ); O( /*lang*/ "Cover", /*lang*/ "Rusty barrel", "barrelwhiterust1" ); O( /*lang*/ "Cover", /*lang*/ "Tires", "tirestack1" );
		O( /*lang*/ "Cover", /*lang*/ "Pallet", "pallet" ); O( /*lang*/ "Cover", /*lang*/ "Long pallet", "longpallet" ); O( /*lang*/ "Cover", /*lang*/ "Spool", "spool_a1_01" ); O( /*lang*/ "Cover", /*lang*/ "Wood box", "woodbox" );
		O( /*lang*/ "Cover", /*lang*/ "Large wood box", "woodboxlarge" ); O( /*lang*/ "Cover", /*lang*/ "Barricade", "barricade_fence_deployable" ); O( /*lang*/ "Cover", /*lang*/ "Spike wall", "woodspikewall" );
		O( /*lang*/ "Cover", /*lang*/ "Large spike wall", "largewoodspikewall" );
		O( /*lang*/ "Walls", /*lang*/ "Concrete wall", "concretewall2" ); O( /*lang*/ "Walls", /*lang*/ "Long concrete wall", "concretewall1" ); O( /*lang*/ "Walls", /*lang*/ "Fence", "fence_g1_01" );
		O( /*lang*/ "Walls", /*lang*/ "Container", "containerredclosed" ); O( /*lang*/ "Walls", /*lang*/ "Gateway", "woodgateway" );
		O( /*lang*/ "Buildings", /*lang*/ "Shelter", "wood_shelter" ); O( /*lang*/ "Buildings", /*lang*/ "Bunker", "bunker" ); O( /*lang*/ "Buildings", /*lang*/ "Brick shack", "shackbrick" ); O( /*lang*/ "Buildings", /*lang*/ "Concrete shack", "shackconcrete" );
		O( /*lang*/ "Buildings", /*lang*/ "Guard tower", "guardtower" ); O( /*lang*/ "Buildings", /*lang*/ "Barn", "barn01" ); O( /*lang*/ "Buildings", /*lang*/ "Garage", "shedgarage" ); O( /*lang*/ "Buildings", /*lang*/ "Warehouse", "warehouse1" );
		O( /*lang*/ "Buildings", /*lang*/ "Hangar", "hangar1" ); O( /*lang*/ "Buildings", /*lang*/ "Oil tank", "oiltank1" ); O( /*lang*/ "Buildings", /*lang*/ "Water tank", "watertank2" );
		O( /*lang*/ "Furniture", /*lang*/ "Workbench", "workbench" ); O( /*lang*/ "Furniture", /*lang*/ "Repair bench", "repairbench" ); O( /*lang*/ "Furniture", /*lang*/ "Furnace", "furnace" ); O( /*lang*/ "Furniture", /*lang*/ "Camp fire", "campfire" );
		O( /*lang*/ "Furniture", /*lang*/ "Bed", "singlebed" );
		O( /*lang*/ "Wood", /*lang*/ "Wood foundation", "wood_foundation", "center" ); O( /*lang*/ "Wood", /*lang*/ "Wood wall", "wood_wall", "edge" ); O( /*lang*/ "Wood", /*lang*/ "Wood doorway", "wood_doorway", "edge" );
		O( /*lang*/ "Wood", /*lang*/ "Wood window", "wood_window", "edge" ); O( /*lang*/ "Wood", /*lang*/ "Wood ceiling", "wood_ceiling", "center" ); O( /*lang*/ "Wood", /*lang*/ "Wood pillar", "wood_pillar", "corner" );
		O( /*lang*/ "Wood", /*lang*/ "Wood stairs", "wood_stairs", "center" ); O( /*lang*/ "Wood", /*lang*/ "Wood ramp", "wood_ramp", "center" );
		O( /*lang*/ "Metal", /*lang*/ "Metal foundation", "metal_foundation", "center" ); O( /*lang*/ "Metal", /*lang*/ "Metal wall", "metal_wall", "edge" ); O( /*lang*/ "Metal", /*lang*/ "Metal doorway", "metal_doorway", "edge" );
		O( /*lang*/ "Metal", /*lang*/ "Metal window", "metal_window", "edge" ); O( /*lang*/ "Metal", /*lang*/ "Metal ceiling", "metal_ceiling", "center" ); O( /*lang*/ "Metal", /*lang*/ "Metal pillar", "metal_pillar", "corner" );
		O( /*lang*/ "Metal", /*lang*/ "Metal stairs", "metal_stairs", "center" ); O( /*lang*/ "Metal", /*lang*/ "Metal ramp", "metal_ramp", "center" );
	}

	void O( string group, string name, string model, string piece = "" ) =>
		_objects.Add( new MapMakerObject { Group = group, Name = name, Model = $"models/legacy/{model}/{model}.vmdl", Piece = piece } );

	public override string TileNote( RustPlayer player ) => _sessions.Count > 0 ? Lang.Msg( "{0} building", _sessions.Count ) : "";

	public override void OnUnloaded()
	{
		foreach ( var s in _sessions.ToList() ) End( s );
	}

	void Tick()
	{
		foreach ( var s in _sessions.ToList() )
		{
			if ( s.P == null || !s.Room.Has( s.P ) ) { End( s ); continue; }
			// the right was taken back meanwhile: /mapmaker refuses them, Leave included
			if ( !Allowed( s.P ) ) { End( s ); Reply( s.P, /*lang*/ "Only for admins and players with the mapmaker.use permission." ); continue; }
			s.P.Radiation = 0f;   // an hour of building near a rad town would kill them
			Keep( s );
		}
	}

	bool Allowed( RustPlayer p ) => HasPermission( p.SteamId, MayBuild ) || IsAdmin( p );

	MapMakerSession SessionOf( RustPlayer p )
	{
		foreach ( var s in _sessions ) if ( s.P == p ) return s;
		return null;
	}

	// ------------------------------------------------------------------ the files

	HashSet<string> Models()
	{
		var models = new HashSet<string>();
		foreach ( var o in _objects ) models.Add( o.Model );
		return models;
	}

	/// <summary>The files that came or went since; one that was already read stays as it was read until the plugins restart.</summary>
	void ReadMaps()
	{
		var files = DataFiles();
		var changed = false;
		foreach ( var name in _maps.Keys.ToList() )
			if ( !files.Contains( name ) ) { _maps.Remove( name ); changed = true; }
		foreach ( var name in _wrong.Keys.ToList() ) if ( !files.Contains( name ) ) _wrong.Remove( name );
		foreach ( var name in files )
			if ( !_maps.ContainsKey( name ) && !_wrong.ContainsKey( name ) ) { ReadMap( name ); changed = true; }
		if ( changed ) Tell();
	}

	/// <summary>Reads a file and checks it, whoever wrote it; null: it cannot be used, <see cref="_wrong"/> says why.</summary>
	PluginMap ReadMap( string name )
	{
		_maps.Remove( name );
		_wrong.Remove( name );
		var map = LoadDataFile<PluginMap>( name );
		if ( map == null ) { _wrong[name] = /*lang*/ "this file cannot be read"; return null; }
		foreach ( var line in map.Check( Models(), _config.MaxProps ) )
		{
			Log.Warning( $"[MapMaker] {name}: {line}" );
			_wrong[name] = (_wrong.ContainsKey( name ) ? _wrong[name] + ", " : "") + line.TrimStart( '!' );
			if ( line.StartsWith( "!" ) ) return null;
		}
		_maps[name] = map;
		return map;
	}

	/// <summary>Whatever its capitals: on Windows it is the same file.</summary>
	bool Taken( string name )
	{
		foreach ( var known in DataFiles() ) if ( string.Equals( known, name, StringComparison.OrdinalIgnoreCase ) ) return true;
		return false;
	}

	string About( PluginMap map )
	{
		var missing = map.Missing();
		var places = map.Things.Count - map.Props;
		return Lang.Msg( "{0}, {1}, {2}{3}", Lang.Phrase( KindTitle( map.Kind ) ), map.Props == 1 ? Lang.Msg( "1 object" ) : Lang.Msg( "{0} objects", map.Props ), places == 1 ? Lang.Msg( "1 place" ) : Lang.Msg( "{0} places", places ), missing == "" ? "" : Lang.Msg( ". Still needs {0}", Lang.Phrase( missing ) ) );
	}

	string KindTitle( string kind ) => kind == "ctf" ? /*lang*/ "Flag map" : kind == "race" ? /*lang*/ "Race track" : /*lang*/ "Arena";
	string KindIcon( string kind ) => kind == "ctf" ? "flag" : kind == "race" ? "sports_score" : "stadium";

	void Save( MapMakerSession s, string name, bool replace )
	{
		name = name.Trim();
		if ( name == "" ) { s.Tab = "map"; Window( s ); Reply( s.P, /*lang*/ "Give it a name first." ); return; }
		// a map already there keeps its capitals: with others, the games would go on with the old one
		var files = DataFiles();
		if ( !files.Contains( name ) )
			foreach ( var known in files )
				if ( string.Equals( known, name, StringComparison.OrdinalIgnoreCase ) ) { name = known; break; }
		if ( !replace && (s.Outdated || !string.Equals( name, s.Name, StringComparison.OrdinalIgnoreCase )) && Taken( name ) )
		{
			Ask( s.P, Lang.Msg( "There is already a map called <b>{0}</b>.", name ), /*lang*/ "Replace it", $"/mapmaker replace {name}" );
			return;
		}
		if ( !SaveDataFile( name, s.Map ) ) { Reply( s.P, /*lang*/ "This name cannot be used: only letters, digits and spaces, 64 characters at most." ); return; }
		s.Name = name;
		s.Changed = false;
		s.Outdated = false;
		// whoever still builds on an older copy is asked before they replace this one
		foreach ( var other in _sessions ) if ( other != s && string.Equals( other.Name, name, StringComparison.OrdinalIgnoreCase ) ) other.Outdated = true;
		foreach ( var draft in _data.Drafts.Values ) if ( string.Equals( draft.Name, name, StringComparison.OrdinalIgnoreCase ) ) draft.Outdated = true;
		s.Unwritten = true;
		Keep( s );
		ReadMap( name );   // the games get what is in the file, not what is still being built
		Tell();
		Window( s );
		var missing = s.Map.Missing();
		Reply( s.P, missing == "" ? Lang.Msg( "<color={0}>{1}</color> is saved.", Accent, name ) : Lang.Msg( "<color={0}>{1}</color> is saved. The games will list it once it has {2}.", Accent, name, Lang.Phrase( missing ) ) );
		var trouble = GridTrouble( s );
		TellNear( s );
		if ( trouble != "" ) Reply( s.P, Lang.Msg( "<color={0}>{1}.</color> To move the start line, remove it, then place it again.", Red, Lang.Phrase( trouble ) ) );
	}

	void Duplicate( RustPlayer p, string name )
	{
		var map = ReadMap( name );
		if ( map == null ) { First( p ); return; }
		var number = 2;
		while ( Taken( $"{name} {number}" ) ) number++;
		var copy = $"{name} {number}";
		if ( !SaveDataFile( copy, map ) ) { Reply( p, /*lang*/ "Its name is too long for a copy." ); return; }
		ReadMap( copy );
		Tell();
		Page( p, copy );
	}

	void Delete( RustPlayer p, string name )
	{
		DeleteDataFile( name );
		ReadMaps();
		First( p );
	}

	/// <summary>The games list their places again.</summary>
	void Tell()
	{
		foreach ( var game in new string[] { "Arena", "CaptureTheFlag", "Race" } ) CallPlugin( game, "mapschanged" );
	}

	/// <summary>What the games ask (see the top of this file). Null: no such map, or no such room.</summary>
	public override string OnPluginCall( string method, string[] args )
	{
		if ( args.Length == 0 || args[0] == null ) return null;
		if ( method == "maps" )
		{
			var names = new List<string>();
			foreach ( var name in _maps.Keys ) if ( _maps[name].Kind == args[0] && _maps[name].Missing() == "" ) names.Add( name );
			names.Sort();
			return string.Join( "\n", names );
		}
		if ( !_maps.ContainsKey( args[0] ) ) return null;
		var map = _maps[args[0]];
		if ( method == "places" ) return map.Places();
		if ( method != "load" || args.Length < 2 ) return null;
		int id = 0;
		int.TryParse( args[1], out id );
		var room = FindRoom( id );
		if ( room == null ) return null;
		foreach ( var t in map.Things )
			if ( t.Type == PluginMap.Prop ) room.SpawnProp( t.Model, new Vector3( t.X, t.Y, t.Z ), t.Yaw, true, t.Pitch, t.Roll );
		return map.Places();
	}

	// ------------------------------------------------------------------ in and out

	/// <summary>Opens a map to build on it, where <paramref name="at"/> is; they come back where they were, with their own things.</summary>
	void Open( RustPlayer p, string name, PluginMap map, Vector3 at, bool changed, bool outdated = false )
	{
		var why = CannotPlay( p );
		if ( why != "" ) { Reply( p, why ); return; }
		var room = CreateRoom( "Map maker" );
		if ( room == null ) { Reply( p, /*lang*/ "Too many games are open: try again later." ); return; }
		if ( !room.Add( p, true ) ) { room.Close(); Reply( p, /*lang*/ "Not from here: get out of what you are in first." ); return; }
		room.SetSky( null );
		// not their draft: they chose to discard it, the next Keep takes it out of the file
		var s = new MapMakerSession { P = p, SteamId = p.SteamId, Room = room, Name = name, Map = map, At = at, Changed = changed, Unwritten = !changed, Outdated = outdated };
		_sessions.Add( s );
		foreach ( var thing in map.Things ) Show( s, thing );
		Number( s );
		SetFly( p, true );
		if ( (at - p.WorldPosition).Length > 5f * M ) p.Teleport( at + Vector3.Up * 3f * M );
		Window( s );
		Reply( p, /*lang*/ "You are alone here. Fly with <b>W A S D</b>, <b>Space</b> up, <b>Ctrl</b> down, <b>Shift</b> faster. <b>/mapmaker</b> opens this window again." );
	}

	/// <summary>What is not saved stays in their draft: they go on with it from the first page.</summary>
	void End( MapMakerSession s )
	{
		if ( !_sessions.Remove( s ) ) return;
		Keep( s );
		if ( s.P != null )
		{
			StopPlacing( s.P );
			SetFly( s.P, false );
			CloseMenu( s.P );
		}
		s.Room.Close();
	}

	void Keep( MapMakerSession s )
	{
		if ( !s.Unwritten ) return;
		s.Unwritten = false;
		if ( s.Changed ) _data.Drafts[s.SteamId] = new MapMakerDraft { Name = s.Name, Map = s.Map, At = s.At, Outdated = s.Outdated };
		else _data.Drafts.Remove( s.SteamId );
		SaveData( _data );
	}

	void Touch( MapMakerSession s )
	{
		s.Changed = true;
		s.Unwritten = true;
	}

	public override void OnPlayerDisconnected( RustPlayer player )
	{
		var s = SessionOf( player );
		if ( s != null ) End( s );
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		var s = SessionOf( player );
		if ( s != null ) After( 0f, () => End( s ) );
	}

	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info ) => SessionOf( victim ) != null ? false : null;

	/// <summary>No /home or /tpa out of the room.</summary>
	public override string CanRunCommand( RustPlayer player, string command, string[] args ) =>
		SessionOf( player ) != null && command != "mapmaker" && !IsAdmin( player ) ? /*lang*/ "Leave the map maker first: /mapmaker, then Leave." : null;

	// ------------------------------------------------------------------ placing

	MapMakerObject ObjectOf( string name )
	{
		foreach ( var o in _objects ) if ( string.Equals( PluginForm.Clean( o.Name ), name, StringComparison.OrdinalIgnoreCase ) ) return o;
		return null;
	}

	/// <summary>Height of the map's first building piece: the others line up with its floors.</summary>
	float? FloorOf( PluginMap map )
	{
		foreach ( var t in map.Things )
			foreach ( var o in _objects )
				if ( o.Piece != "" && t.Type == PluginMap.Prop && o.Model == t.Model ) return t.Z;
		return null;
	}

	void Take( MapMakerSession s, MapMakerObject o )
	{
		s.Held = o;
		s.Place = null;
		StartPlacing( s.P, new PluginPlacing
		{
			Model = o.Model, Label = o.Name, Reach = 60f, Piece = o.Piece, Floor = o.Piece != "" ? FloorOf( s.Map ) : null,
			// a foundation stands 50 cm out of the ground: flush with it, the grass hides it
			Sunk = o.Piece != "center" ? 0f : o.Name.EndsWith( "ceiling" ) ? 4f : o.Name.EndsWith( "foundation" ) ? 3.5f : 0f, Over = o.Name.EndsWith( "ceiling" ),
		} );
	}

	/// <summary>The only building piece went, or came back: the one in hand must not keep the old floor.</summary>
	void Refloor( MapMakerSession s, bool had )
	{
		if ( s.Held != null && s.Held.Piece != "" && (FloorOf( s.Map ) != null) != had ) Take( s, s.Held );
	}

	public override void OnPlaced( RustPlayer player, Vector3 position, float yaw, float pitch, float roll )
	{
		var s = SessionOf( player );
		if ( s == null ) return;
		if ( s.Held != null )
		{
			var most = Math.Min( _config.MaxProps, PluginMap.MostProps );
			if ( s.Map.Props >= most ) { Notify( player, Lang.Msg( "{0} objects is the most in a map", most ) ); return; }
			if ( Twice( s, position, yaw, pitch, roll ) ) { Notify( player, /*lang*/ "There is already one exactly there" ); return; }
			var first = s.Held.Piece != "" && FloorOf( s.Map ) == null;
			Add( s, new PluginMapThing { Model = s.Held.Model, X = position.x, Y = position.y, Z = position.z, Yaw = yaw, Pitch = pitch, Roll = roll }, false );
			if ( first ) Take( s, s.Held );
		}
		else if ( s.Place != null ) Settle( s, position, yaw );
	}

	/// <summary>The same object at the same place: nobody would see it, and it would count. A wall or a floor turned around is still the same, not stairs nor a ramp.</summary>
	bool Twice( MapMakerSession s, Vector3 position, float yaw, float pitch, float roll )
	{
		var turned = s.Held.Piece != "" && !s.Held.Name.EndsWith( "stairs" ) && !s.Held.Name.EndsWith( "ramp" );
		foreach ( var t in s.Map.Things )
			if ( t.Type == PluginMap.Prop && t.Model == s.Held.Model && (position - new Vector3( t.X, t.Y, t.Z )).Length < 1f
				&& (turned || (Same( t.Yaw, yaw ) && Same( t.Pitch, pitch ) && Same( t.Roll, roll ))) ) return true;
		return false;
	}

	bool Same( float a, float b ) => Math.Cos( (a - b) * Math.PI / 180.0 ) > 0.9998;   // 1 degree

	/// <summary>A place of the games. One flag base and one goal a team, one edge: the new one takes the place of the old one.</summary>
	void Settle( MapMakerSession s, Vector3 position, float yaw )
	{
		var type = s.Place.Type;
		PluginMapThing old = null;
		foreach ( var t in s.Map.Things )
			if ( t.Type == type && t.Team == s.Place.Team && (type == "flag" || type == "goal" || type == "edge") ) old = t;
		if ( old == null && s.Map.Things.Count - s.Map.Props >= PluginMap.MaxPlaces ) { Notify( s.P, Lang.Msg( "{0} places is the most in a map", PluginMap.MaxPlaces ) ); return; }
		var index = type == "checkpoint" ? NextCheckpoint( s ) : s.Map.Things.Count;
		var order = 1;
		if ( type == "checkpoint" )
		{
			PluginMapThing before = null;
			PluginMapThing after = null;
			for ( var i = 0; i < s.Map.Things.Count; i++ )
			{
				if ( s.Map.Things[i].Type != "checkpoint" ) continue;
				if ( i < index ) { before = s.Map.Things[i]; order++; }
				else if ( after == null ) after = s.Map.Things[i];
			}
			if ( Near( before, position ) || Near( after, position ) )
			{
				Notify( s.P, Near( before, position ) ? Lang.Msg( "Too close to the previous checkpoint: {0} m at least", CheckpointMeters.ToString( "0" ) ) : Lang.Msg( "Too close to the next checkpoint: {0} m at least", CheckpointMeters.ToString( "0" ) ) );
				return;
			}
		}
		if ( old != null ) Drop( s, old );
		Add( s, new PluginMapThing { Type = type, Team = s.Place.Team, Size = s.Place.Size, X = position.x, Y = position.y, Z = position.z, Yaw = yaw }, old != null, type == "checkpoint" ? index : -1 );
		var trouble = type == "checkpoint" && order <= 2 ? GridTrouble( s ) : "";
		if ( trouble != "" ) Notify( s.P, new PluginNotice { Id = "grid", Title = /*lang*/ "Little room for the cars", Text = Lang.Msg( "{0}. To move the start line, remove it, then place it again", Lang.Phrase( trouble ) ), Icon = "sports_score", Color = Red, Seconds = 9f, Sound = "plugin_error" } );
	}

	/// <summary>The rank of the next checkpoint in the map's list. Those just removed: the next ones take their numbers, else a start line could not be
	/// moved without doing the whole track again. Else the end.</summary>
	int NextCheckpoint( MapMakerSession s )
	{
		var placed = 0;
		for ( var i = s.Steps.Count - 1; i >= 0 && s.Steps[i].Thing.Type == "checkpoint"; i-- )
		{
			if ( s.Steps[i].Added ) { placed++; continue; }
			if ( placed > 0 ) { placed--; continue; }   // already replaced
			// where its gap is now, after what was removed and placed since
			var index = s.Steps[i].Index;
			for ( var j = i + 1; j < s.Steps.Count; j++ )
			{
				var step = s.Steps[j];
				if ( step.Added && step.Index <= index ) index++;
				else if ( !step.Added && step.Index < index ) index--;
			}
			return index;
		}
		return s.Map.Things.Count;
	}

	bool Near( PluginMapThing t, Vector3 position ) => t != null && (position - new Vector3( t.X, t.Y, t.Z )).Length < CheckpointMeters * M;

	/// <summary>Warns of the first checkpoint too near the one before it: removing the one between them does that.</summary>
	void TellNear( MapMakerSession s )
	{
		PluginMapThing before = null;
		var order = 0;
		foreach ( var t in s.Map.Things )
		{
			if ( t.Type != "checkpoint" ) continue;
			order++;
			if ( Near( before, new Vector3( t.X, t.Y, t.Z ) ) )
			{
				Notify( s.P, new PluginNotice { Id = "near", Title = TitleOf( t, order ), Text = Lang.Msg( "Too close to the previous checkpoint: {0} m at least", CheckpointMeters.ToString( "0" ) ), Icon = "sports_score", Color = Red, Seconds = 9f, Sound = "plugin_error" } );
				return;
			}
			before = t;
		}
	}

	/// <summary>What is wrong with the start line, "": 6 cars fit behind it, the second checkpoint is not there yet, or Race, which decides, does not run.</summary>
	string GridTrouble( MapMakerSession s )
	{
		var gates = new List<string>();
		foreach ( var t in s.Map.Things ) if ( t.Type == "checkpoint" && gates.Count < 2 ) gates.Add( $"{t.X:0},{t.Y:0},{t.Z:0}" );
		if ( gates.Count < 2 ) return "";
		var fit = CallPlugin( "Race", "grid", s.Room.Id.ToString(), gates[0], gates[1], "6" );
		if ( fit == null || fit == "6" ) return "";
		return Lang.Msg( "{0} The ground there is too steep or under water, or something is in the way", fit == "0" ? Lang.Msg( "No car fits behind the start line: they start ahead of it." ) : fit == "1" ? Lang.Msg( "Only 1 car fits behind the start line: the others start ahead of it." ) : Lang.Msg( "Only {0} cars fit behind the start line: the others start ahead of it.", fit ) );
	}

	void TakePlace( MapMakerSession s, string type, string team, float size )
	{
		s.Held = null;
		s.Place = new PluginMapThing { Type = type, Team = team, Size = type == "spawn" ? 0f : size > 0f ? size : UsualSize( type ) };
		StartPlacing( s.P, new PluginPlacing { Model = MarkerOf( type ), Label = TitleOf( s.Place, 0 ), Color = ColorOf( team ), Reach = 60f, Upright = true } );
	}

	// ------------------------------------------------------------------ the places of the games

	float UsualSize( string type ) => type == "edge" ? 40f : type == "checkpoint" ? 12f : type == "goal" ? 5f : 4f;
	string ColorOf( string team ) => team == "Red" ? "#ff5a50" : team == "Blue" ? "#6a9cff" : Accent;

	/// <summary>What stands there while one builds; the games show their own.</summary>
	string MarkerOf( string type )
	{
		var model = type == "spawn" ? "player" : type == "flag" ? "lootsack" : type == "goal" ? "woodgateway" : type == "checkpoint" ? "tirestack1" : "barrelwhiterust1";
		return $"models/legacy/{model}/{model}.vmdl";
	}

	/// <param name="order">Of a checkpoint, from 1; 0: the next one.</param>
	string TitleOf( PluginMapThing t, int order )
	{
		if ( t.Type == "spawn" ) return t.Team == "" ? /*lang*/ "Spawn point" : Lang.Msg( "{0} spawn point", Lang.Phrase( t.Team ) );
		if ( t.Type == "flag" ) return Lang.Msg( "{0} flag base", Lang.Phrase( t.Team ) );
		if ( t.Type == "goal" ) return Lang.Msg( "{0} goal", Lang.Phrase( t.Team ) );
		if ( t.Type == "edge" ) return Lang.Msg( "Middle of the map, {0} m around", t.Size.ToString( "0" ) );
		return order == 0 ? /*lang*/ "Checkpoint, in the order of the race" : order == 1 ? /*lang*/ "Start line" : Lang.Msg( "Checkpoint {0}", order - 1 );
	}

	public override void OnPlacingKey( RustPlayer player, string key )
	{
		var s = SessionOf( player );
		if ( s == null ) return;
		if ( key == "menu" ) Window( s );
		else if ( key == "undo" ) Undo( s );
		else if ( key == "remove" ) Remove( s );
	}

	/// <param name="index">Its rank in the map's list, -1: the last.</param>
	void Add( MapMakerSession s, PluginMapThing thing, bool linked, int index = -1 )
	{
		if ( index < 0 ) index = s.Map.Things.Count;
		s.Steps.Add( new MapMakerStep { Thing = thing, Index = index, Added = true, Linked = linked } );
		s.Map.Things.Insert( index, thing );
		Show( s, thing );
		Number( s );
		Touch( s );
	}

	void Drop( MapMakerSession s, PluginMapThing thing )
	{
		s.Steps.Add( new MapMakerStep { Thing = thing, Index = s.Map.Things.IndexOf( thing ) } );
		var had = FloorOf( s.Map ) != null;
		s.Map.Things.Remove( thing );
		Refloor( s, had );
		Hide( s, thing );
		Number( s );
		Touch( s );
	}

	void Remove( MapMakerSession s )
	{
		var aim = Aim( s.P, 60f );
		if ( aim == null ) return;
		PluginMapThing found = null;
		foreach ( var t in s.Map.Things ) if ( s.Shown.ContainsKey( t ) && s.Shown[t] == aim.Target ) found = t;
		// a place is easy to miss: the ground at its foot will do
		if ( found == null )
			foreach ( var t in s.Map.Things ) if ( t.Type != PluginMap.Prop && (aim.Point - new Vector3( t.X, t.Y, t.Z )).Length < 1.5f * M ) found = t;
		if ( found != null )
		{
			Drop( s, found );
			if ( found.Type == "checkpoint" ) TellNear( s );
		}
		else Notify( s.P, /*lang*/ "That is not part of this map" );
	}

	void Undo( MapMakerSession s )
	{
		if ( s.Steps.Count == 0 ) { Notify( s.P, /*lang*/ "Nothing to take back" ); return; }
		var had = FloorOf( s.Map ) != null;
		var more = true;
		while ( more && s.Steps.Count > 0 )
		{
			var step = s.Steps[s.Steps.Count - 1];
			s.Steps.RemoveAt( s.Steps.Count - 1 );
			more = step.Linked;
			if ( step.Added )
			{
				s.Map.Things.Remove( step.Thing );
				Hide( s, step.Thing );
				continue;
			}
			s.Map.Things.Insert( Math.Min( step.Index, s.Map.Things.Count ), step.Thing );
			Show( s, step.Thing );
		}
		Refloor( s, had );
		Number( s );
		Touch( s );
	}

	// ------------------------------------------------------------------ in the world

	void Show( MapMakerSession s, PluginMapThing t )
	{
		var at = new Vector3( t.X, t.Y, t.Z );
		if ( t.Type == PluginMap.Prop ) { s.Shown[t] = s.Room.SpawnProp( t.Model, at, t.Yaw, true, t.Pitch, t.Roll ); return; }
		// solid too: that is how it is looked at to remove it
		var marker = s.Room.SpawnProp( MarkerOf( t.Type ), at, t.Yaw );
		marker.Tags.Add( "mapmarker" );   // the games do not have it: Race does not line its cars up around it
		SetPropLook( marker, ColorOf( t.Team ) );
		s.Shown[t] = marker;
		if ( t.Size <= 0f ) return;
		s.LastZone++;
		s.Zones[t] = $"place{s.LastZone}";
		var zone = s.Room.AddZone( s.Zones[t], at, t.Size, 10f );
		if ( zone == null ) return;
		zone.Wall = ColorOf( t.Team );
		zone.WallDistance = 80f;
	}

	void Hide( MapMakerSession s, PluginMapThing t )
	{
		if ( s.Shown.ContainsKey( t ) ) RemoveProp( s.Shown[t] );
		s.Shown.Remove( t );
		if ( s.Zones.ContainsKey( t ) ) s.Room.RemoveZone( s.Zones[t] );
		s.Zones.Remove( t );
	}

	/// <summary>The names over the places: a checkpoint removed or put back changes the number of the next ones.</summary>
	void Number( MapMakerSession s )
	{
		var order = 0;
		foreach ( var t in s.Map.Things )
		{
			if ( t.Type == PluginMap.Prop || !s.Shown.ContainsKey( t ) ) continue;
			if ( t.Type == "checkpoint" ) order++;
			SetPropText( s.Shown[t], TitleOf( t, order ), ColorOf( t.Team ), 25f, t.Type == "goal" ? 9.5f : 2.3f, 100f );
		}
	}

	// ------------------------------------------------------------------ the window

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( !Allowed( p ) ) { Reply( p, /*lang*/ "Only for admins and players with the mapmaker.use permission." ); return; }
		var s = SessionOf( p );
		var what = cmd.Arg( 0 );
		var rest = "";
		for ( var i = 1; i < cmd.Args.Length; i++ ) rest += (i > 1 ? " " : "") + cmd.Args[i];
		if ( s == null ) Outside( p, what, rest );
		else Inside( s, what, rest );
	}

	void Outside( RustPlayer p, string what, string rest )
	{
		ReadMaps();
		var draft = _data.Drafts.ContainsKey( p.SteamId ) ? _data.Drafts[p.SteamId] : null;
		if ( what == "go" && draft != null )
		{
			draft.Map.Check( Models(), _config.MaxProps );   // the settings may have changed since
			Open( p, draft.Name, draft.Map, draft.At, true, draft.Outdated );
		}
		else if ( (what == "new" || what == "edit") && draft != null )
			Ask( p, Lang.Msg( "You have a map that you did not save{0}.", draft.Name == "" ? "" : $": <b>{draft.Name}</b>" ), /*lang*/ "Discard it", $"/mapmaker {what}! {rest}", /*lang*/ "Go on with it", "/mapmaker go" );
		else if ( what == "new" || what == "new!" )
			Open( p, "", new PluginMap { Kind = PluginMap.Kinds.Contains( rest ) ? rest : "arena" }, p.WorldPosition, false );
		else if ( what == "edit" || what == "edit!" )
		{
			var map = ReadMap( rest );
			ReadMap( rest );   // the games keep another copy, as it was saved
			if ( map == null ) { First( p ); return; }
			Open( p, rest, map, map.Things.Count == 0 ? p.WorldPosition : new Vector3( map.Things[0].X, map.Things[0].Y, map.Things[0].Z ), false );
		}
		else if ( !_maps.ContainsKey( rest ) && !_wrong.ContainsKey( rest ) ) First( p );
		else if ( what == "open" ) Page( p, rest );
		else if ( what == "copy" ) Duplicate( p, rest );
		else if ( what == "delete" ) Ask( p, Lang.Msg( "<b>{0}</b> will be gone for good.", rest ), /*lang*/ "Delete it", $"/mapmaker delete! {rest}" );
		else if ( what == "delete!" ) Delete( p, rest );
		else First( p );
	}

	void Inside( MapMakerSession s, string what, string rest )
	{
		if ( what == "tab" ) { s.Tab = rest; Window( s ); }
		else if ( what == "take" )
		{
			// the form's first value is sent too, empty: nothing is picked yet
			var o = ObjectOf( rest );
			if ( o == null ) return;
			Take( s, o );
			CloseMenu( s.P );
		}
		else if ( what == "place" )
		{
			var words = rest.Split( ' ' );
			var size = words.Length > 2 ? PluginForm.Number( words[2], 0f ) : 0f;
			if ( words.Length < 2 || words[0] == PluginMap.Prop || !PluginMap.Types.Contains( words[0] ) ) return;
			TakePlace( s, words[0], words[1] == "Red" || words[1] == "Blue" ? words[1] : "", Math.Clamp( size, 0f, 300f ) );
			CloseMenu( s.P );
		}
		else if ( what == "kind" && PluginMap.Kinds.Contains( rest ) )
		{
			s.Map.Kind = rest;
			Touch( s );
			Window( s );
		}
		else if ( what == "save" ) Save( s, rest, false );
		else if ( what == "replace" ) Save( s, rest, true );
		else if ( what == "leave" )
		{
			var kept = s.Changed;
			var p = s.P;
			End( s );
			Reply( p, kept ? /*lang*/ "Not saved as a map yet: it waits for you in the map maker." : /*lang*/ "Back on the island." );
		}
		else Window( s );
	}

	PluginMenuButton PlaceButton( string group, string label, string type, string team, string icon ) =>
		new PluginMenuButton { Group = group, Label = label, Icon = icon, Color = team == "" ? "" : ColorOf( team ), Command = $"/mapmaker place {type} {(team == "" ? "Any" : team)} {{size}}" };

	PluginMenu Blank() => new PluginMenu { Title = /*lang*/ "Map maker", Icon = "map", Color = Accent };

	void Ask( RustPlayer p, string text, string yes, string command, string other = /*lang*/ "Back", string otherCommand = "/mapmaker" )
	{
		var menu = Blank();
		menu.Text = text;
		menu.Buttons.Add( new PluginMenuButton { Label = other, Icon = "undo", Command = otherCommand } );
		menu.Buttons.Add( new PluginMenuButton { Label = yes, Icon = "delete", Color = "#ff5a50", Command = command } );
		ShowMenu( p, menu );
	}

	/// <summary>The first page: a new map, or a saved one.</summary>
	void First( RustPlayer p )
	{
		var menu = Blank();
		menu.Text = /*lang*/ "Build a place for the mini-games. You build alone, out of sight, where you stand now; your own things wait for you.";
		if ( _data.Drafts.ContainsKey( p.SteamId ) )
		{
			var draft = _data.Drafts[p.SteamId];
			menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Not saved yet", Label = draft.Name == "" ? /*lang*/ "Go on with your map" : Lang.Msg( "Go on with {0}", draft.Name ), Description = About( draft.Map ), Icon = "construction", Color = Accent, Command = "/mapmaker go" } );
		}
		menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "New", Label = /*lang*/ "Arena", Description = /*lang*/ "Fights, rounds and team games", Icon = KindIcon( "arena" ), Command = "/mapmaker new arena" } );
		menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "New", Label = /*lang*/ "Flag map", Description = /*lang*/ "Capture the flag, Red against Blue", Icon = KindIcon( "ctf" ), Command = "/mapmaker new ctf" } );
		menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "New", Label = /*lang*/ "Race track", Description = /*lang*/ "A start line and checkpoints", Icon = KindIcon( "race" ), Command = "/mapmaker new race" } );
		var names = _maps.Keys.ToList();
		foreach ( var name in _wrong.Keys ) if ( !names.Contains( name ) ) names.Add( name );
		names.Sort();
		foreach ( var name in names )
		{
			var map = _maps.ContainsKey( name ) ? _maps[name] : null;
			menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Saved", Label = name, Description = map != null ? About( map ) : Lang.Msg( "Cannot be used: {0}", Lang.Phrase( _wrong[name] ) ), Icon = map != null ? KindIcon( map.Kind ) : "error", Command = $"/mapmaker open {name}" } );
		}
		menu.Search = names.Count > 8;
		ShowMenu( p, menu );
	}

	/// <summary>One saved map.</summary>
	void Page( RustPlayer p, string name )
	{
		var map = _maps.ContainsKey( name ) ? _maps[name] : null;
		var menu = Blank();
		menu.Text = Lang.Msg( "<b>{0}</b>{1}{2}", name, map != null ? Lang.Msg( ": {0}", Lang.Phrase( About( map ) ) ) : "", _wrong.ContainsKey( name ) ? map != null ? Lang.Msg( "\n<color=#ff6a4d>{0}</color>", Lang.Phrase( _wrong[name] ) ) : Lang.Msg( "\n<color=#ff6a4d>Cannot be used: {0}</color>", Lang.Phrase( _wrong[name] ) ) : "" );
		if ( map != null )
		{
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Change it", Icon = "edit", Command = $"/mapmaker edit {name}" } );
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Make a copy", Icon = "content_copy", Command = $"/mapmaker copy {name}" } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Delete", Icon = "delete", Color = "#ff5a50", Command = $"/mapmaker delete {name}" } );
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "All the maps", Icon = "undo", Command = "/mapmaker", Bottom = true } );
		menu.Footer = Lang.Msg( "To share it, copy plugins/data/MapMaker/{0}.json to the same folder of another server.", name );
		ShowMenu( p, menu );
	}

	void Window( MapMakerSession s )
	{
		var menu = Blank();
		menu.Wide = true;
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Objects", Icon = "category", Command = "/mapmaker tab objects", Selected = s.Tab == "objects" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Building", Icon = "foundation", Command = "/mapmaker tab building", Selected = s.Tab == "building" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Places", Icon = "flag", Command = "/mapmaker tab places", Selected = s.Tab == "places" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Map", Icon = "map", Command = "/mapmaker tab map", Selected = s.Tab == "map" } );
		if ( s.Tab == "map" )
		{
			var trouble = GridTrouble( s );
			menu.Text = trouble == "" ? Lang.Msg( "{0}.", Lang.Phrase( About( s.Map ) ) ) : Lang.Msg( "{0}.\n<color={1}>{2}.</color>", Lang.Phrase( About( s.Map ) ), Red, Lang.Phrase( trouble ) );
			menu.Fields.Add( new PluginMenuField { Id = "name", Label = /*lang*/ "Name", Value = s.Name, Placeholder = /*lang*/ "My arena" } );
			foreach ( var kind in PluginMap.Kinds )
				menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Made for", Label = KindTitle( kind ), Icon = KindIcon( kind ), Selected = s.Map.Kind == kind, Command = $"/mapmaker kind {kind}" } );
		}
		if ( s.Tab == "places" )
		{
			menu.Text = /*lang*/ "Where the game happens: click one, then place it on the ground. A spawn point looks where you look.";
			menu.Grid = true;
			menu.Buttons.Add( PlaceButton( /*lang*/ "Spawn points", /*lang*/ "Anyone", "spawn", "", "person_pin_circle" ) );
			menu.Buttons.Add( PlaceButton( /*lang*/ "Spawn points", /*lang*/ "Red team", "spawn", /*lang*/ "Red", "person_pin_circle" ) );
			menu.Buttons.Add( PlaceButton( /*lang*/ "Spawn points", /*lang*/ "Blue team", "spawn", /*lang*/ "Blue", "person_pin_circle" ) );
			menu.Buttons.Add( PlaceButton( /*lang*/ "Capture the flag", /*lang*/ "Red flag base", "flag", /*lang*/ "Red", "flag" ) );
			menu.Buttons.Add( PlaceButton( /*lang*/ "Capture the flag", /*lang*/ "Blue flag base", "flag", /*lang*/ "Blue", "flag" ) );
			menu.Buttons.Add( PlaceButton( /*lang*/ "Race", /*lang*/ "Start line, then each checkpoint", "checkpoint", "", "sports_score" ) );
			menu.Buttons.Add( PlaceButton( /*lang*/ "Arena, capture the flag", /*lang*/ "Middle and edge of the map", "edge", "", "radio_button_unchecked" ) );
			menu.Buttons.Add( PlaceButton( /*lang*/ "Ball games", /*lang*/ "Red goal", "goal", /*lang*/ "Red", "sports_soccer" ) );
			menu.Buttons.Add( PlaceButton( /*lang*/ "Ball games", /*lang*/ "Blue goal", "goal", /*lang*/ "Blue", "sports_soccer" ) );
			menu.Fields.Add( new PluginMenuField { Id = "size", Label = /*lang*/ "Radius in meters", Hint = /*lang*/ "0: the usual one, 40 m for an arena, 12 m for a checkpoint, 5 m for a goal, 4 m for a flag base", Type = "slider", Max = 150f, Value = "0" } );
		}
		if ( s.Tab == "objects" || s.Tab == "building" )
		{
			menu.Text = s.Tab == "objects" ? /*lang*/ "Click an object, then place it as many times as you want." : /*lang*/ "Start with a foundation: the other pieces line up with it.";
			var field = new PluginMenuField { Id = "object", Type = "choice", Pictures = new List<PluginPreview>(), Groups = new List<string>() };
			foreach ( var o in _objects )
			{
				if ( (o.Piece != "") != (s.Tab == "building") ) continue;
				field.Options.Add( PluginForm.Clean( o.Name ) );
				field.Groups.Add( o.Group );
				field.Pictures.Add( new PluginPreview { Model = o.Model } );
			}
			menu.Fields.Add( field );
			menu.Changed = "/mapmaker take {object}";
		}
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Save", Icon = "save", Bottom = true, Command = s.Tab == "map" ? "/mapmaker save {name}" : $"/mapmaker save {s.Name}" } );
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Leave", Icon = "logout", Bottom = true, Command = "/mapmaker leave" } );
		var missing = s.Map.Missing();
		menu.Footer = Lang.Msg( "{0} of {1} objects. {2}{3}.", s.Map.Props, Math.Min( _config.MaxProps, PluginMap.MostProps ), missing == "" ? Lang.Msg( "Ready to play" ) : Lang.Msg( "Still needs {0}", Lang.Phrase( missing ) ), s.Changed ? Lang.Msg( ", not saved" ) : "" );
		ShowMenu( s.P, menu );
	}
}
