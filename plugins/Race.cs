// Race: car races in the Catamount. /race opens the Games window: join a race, watch one, or create yours (circuit, 1 to 5 laps). It starts
// after 90 seconds, or when who opened it types /race start, alone against the clock or with others; you go on with your survival meanwhile.
// Each racer sits in a car of their own color on the grid; the engines start at GO. Pass the checkpoints in order (marker on the next
// one); /race reset puts the car back at the last one. Who has finished watches the others. Best laps are kept per circuit.
// Bots can fill the grid: they drive every checkpoint like the others, and set no record.
// Several races run at once, even on the same circuit: each has its own room (PluginRoom), that the island and the other races never see,
// hear or touch. Nobody is hurt and no race car takes damage; the cars go with the room.
// Your own inventory and health are put aside while you race and given back at the end, when you leave, when you disconnect and after a
// crash; you come back where you were.
// Admins make the circuits: /race new <name>, then drive and /race point at each checkpoint (the first is the start line, the
// grid is behind it), then /race save. /race delete <number>. /race stop ends the race they are in or watch, else all of them.
// Install: copy this file into the server's data folder, plugins/Race.cs. Settings: plugins/config/Race.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class RaceConfig
{
	/// <summary>Races at the same time, those that wait for their start too.</summary>
	public int MaxMatches { get; set; } = 8;
	/// <summary>Players choose the circuit and the laps of a race they create; false: only admins.</summary>
	public bool PlayersCreate { get; set; } = true;
	public int MaxRacers { get; set; } = 12;
	/// <summary>Bots fill a race up to this many racers; who creates one can change it. 0: no bots.</summary>
	public int Bots { get; set; } = 0;
	/// <summary>Bots in all the races together.</summary>
	public int MaxBots { get; set; } = 16;
	/// <summary>The race starts by itself after this many seconds in the lobby.</summary>
	public float LobbySeconds { get; set; } = 90f;
	/// <summary>Seconds to get in the car before the countdown.</summary>
	public float GridSeconds { get; set; } = 12f;
	/// <summary>How far from a checkpoint a car still passes it.</summary>
	public float GateMeters { get; set; } = 12f;
	/// <summary>Seconds left to the others once the first has finished.</summary>
	public float LastSeconds { get; set; } = 60f;
	public float MaxMinutes { get; set; } = 20f;
}

/// <summary>What a player had, kept here before the game did it (PluginRoom.Add, aside).</summary>
public class RaceKept
{
	public List<WorldSave.SlotData> Inventory { get; set; } = new List<WorldSave.SlotData>();
	public long Wipe { get; set; }
	/// <summary>Already given back, when that version stopped, to this body (its object's id).</summary>
	public string Given { get; set; } = "";
}

public class RaceCircuit
{
	public string Name { get; set; } = "";
	/// <summary>The checkpoints in order, the start line first.</summary>
	public List<Vector3> Points { get; set; } = new List<Vector3>();
	/// <summary>SteamID → best lap in seconds.</summary>
	public Dictionary<string, float> Best { get; set; } = new Dictionary<string, float>();
}

public class RaceData
{
	public List<RaceCircuit> Circuits { get; set; } = new List<RaceCircuit>();
	/// <summary>SteamID → what an older version of this plugin still owes them.</summary>
	public Dictionary<string, RaceKept> Kept { get; set; } = new Dictionary<string, RaceKept>();
	public Dictionary<string, string> Names { get; set; } = new Dictionary<string, string>();
}

/// <summary>A player or a bot of the race.</summary>
public class RacePlayer
{
	/// <summary>Null for a bot.</summary>
	public RustPlayer P { get; set; }
	/// <summary>A bot's name, "" for a player.</summary>
	public string Bot { get; set; } = "";
	public HostileBot Body { get; set; }
	/// <summary>Share of the top speed the bot dares.</summary>
	public float Pace { get; set; } = 1f;
	/// <summary>Where the bot's car was when it last got on, and the RealTime of it: stuck, it goes back to its last checkpoint.</summary>
	public Vector3 MovedFrom { get; set; }
	public float MovedAt { get; set; }
	public Vehicle Car { get; set; }
	/// <summary>Place on the grid, from 0.</summary>
	public int Slot { get; set; }
	/// <summary>When each checkpoint was passed, in seconds since GO; the first entry is the start.</summary>
	public List<float> Passed { get; set; } = new List<float>();
	public Vector3 Last { get; set; }
	public float LastAt { get; set; }
	/// <summary>The last position was of them at the wheel: the way from it counts.</summary>
	public bool Drove { get; set; }
	public float BestLap { get; set; }
	public bool Done { get; set; }
	/// <summary>RealTime of the last reset.</summary>
	public float ResetAt { get; set; } = -100f;
}

public class RaceMatch
{
	public string Id { get; set; } = "";
	/// <summary>Null until the race starts.</summary>
	public PluginRoom Room { get; set; }
	/// <summary>"lobby", "grid", "race" or "over".</summary>
	public string State { get; set; } = "lobby";
	/// <summary>On invitation: no record, nothing said to the others.</summary>
	public bool Private { get; set; }
	public RaceCircuit Circuit { get; set; }
	public int Laps { get; set; } = 3;
	/// <summary>SteamIDs of who waits for the start; the first one may start the race.</summary>
	public List<string> Queue { get; set; } = new List<string>();
	public Dictionary<string, RacePlayer> In { get; set; } = new Dictionary<string, RacePlayer>();
	/// <summary>The time of day picked for it (SkyFields), null: the day.</summary>
	public Dictionary<string, string> Sky { get; set; }
	/// <summary>Bots come until there are this many racers.</summary>
	public int Fill { get; set; }
	public List<RacePlayer> Bots { get; set; } = new List<RacePlayer>();
	/// <summary>End of the lobby, of the grid or of the race (RealTime).</summary>
	public float Until { get; set; }
	/// <summary>RealTime of GO; a double: a lap time needs hundredths, also after a week of uptime.</summary>
	public double GoAt { get; set; }
	public int Count { get; set; } = 4;
	public bool Finished { get; set; }
	/// <summary>Racers who finished, those who left since too.</summary>
	public int Places { get; set; }
}

public class Race : RustPlugin
{
	const string Accent = "#ccff00";
	/// <summary>Followed by a number from 1: one color each.</summary>
	const string CarName = "Race Catamount";
	static readonly string[] Paints = new string[] { "#a01810", "#1840a0", "#c89610", "#187830", "#c8c8c8", "#6a2090", "#d05a10", "#1890a0" };
	/// <summary>The same on the scoreboard, light enough to read.</summary>
	static readonly string[] Inks = new string[] { "#ff5a50", "#6a9cff", "#ffd23c", "#50dc70", "#ffffff", "#c878ff", "#ff9040", "#40dcf0" };
	const int MostPoints = 60;

	public override string Description => "Car races on the server's circuits: checkpoints, laps and records, alone or together. /race";

	RaceConfig _config;
	RaceData _data;
	readonly List<RaceMatch> _matches = new List<RaceMatch>();
	int _lastId;
	/// <summary>SteamID → the card that player sees: sent again only when it changes.</summary>
	readonly Dictionary<string, string> _shown = new Dictionary<string, string>();
	/// <summary>RealTime of the last call for players.</summary>
	float _saidAt = -1000f;
	/// <summary>The circuit an admin is making, and who.</summary>
	RaceCircuit _draft;
	string _draftBy = "";
	int _ticks;
	readonly List<string> _names = new List<string> { "Bones", "Rusty", "Viper", "Gravel", "Moose", "Ghost", "Dagger", "Tank", "Pixel", "Scrap", "Wolf", "Nails" };

	public override string TileNote( RustPlayer player )
	{
		var racing = 0;
		var waiting = 0;
		foreach ( var m in _matches )
		{
			racing += m.In.Count;
			waiting += m.Queue.Count;
		}
		return waiting > 0 ? $"{waiting} waiting" : racing > 0 ? $"{racing} racing" : "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<RaceConfig>();
		_config.GateMeters = Math.Clamp( _config.GateMeters, 4f, 12f );   // checkpoints are 25 m apart at least
		_config.MaxRacers = Math.Clamp( _config.MaxRacers, 1, 30 );
		_data = LoadData<RaceData>();
		for ( var i = 0; i < Paints.Length; i++ )
		{
			DefineVehicle( new PluginVehicle { Name = $"{CarName} {i + 1}", Base = "Catamount", Skin = "none", Paint = $"catamount_body={Paints[i]}", NoSeats = true, NoStorages = true } );
			WorldVehicles( new PluginWorldVehicle { Vehicle = $"{CarName} {i + 1}", Count = 0 } );   // none along the roads
		}
		AddCommand( "race", OnCommand, "Car races", false, "join | leave | reset" );
		AddTile( new PluginTile { Label = "Race", Command = "/race", Icon = "sports_score", Category = "Play", Description = "Car races" } );
		List();
		foreach ( var p in Players.ToList() ) GiveOld( p );
		Sweep();
		Every( 0.2f, Tick );   // a car covers 6 m in that time: a second would miss a checkpoint
		After( 30f, Sweep );
	}

	/// <summary>Race cars on the island: an older version of this plugin made them there, and a crash left them in the world's save.</summary>
	void Sweep()
	{
		foreach ( var car in Vehicles.ToList() ) if ( car.Name.StartsWith( CarName ) && RoomOf( car.GameObject ) == null ) RemoveVehicle( car );
	}

	/// <summary>The race this player drives in, null: none. Out of the room by something else, they already have their own things: not emptied again.</summary>
	RaceMatch MatchOf( RustPlayer p )
	{
		if ( p == null ) return null;
		foreach ( var m in _matches ) if ( m.In.ContainsKey( p.SteamId ) && m.Room.Has( p ) ) return m;
		return null;
	}

	/// <summary>The race this player waits for.</summary>
	RaceMatch QueueOf( string id )
	{
		foreach ( var m in _matches ) if ( m.Queue.Contains( id ) ) return m;
		return null;
	}

	/// <summary>The race whose room this player is in, to drive or to watch.</summary>
	RaceMatch SeenBy( RustPlayer p )
	{
		var room = RoomOf( p );
		if ( room == null ) return null;
		foreach ( var m in _matches ) if ( m.Room == room ) return m;
		return null;
	}

	string NameOf( RacePlayer f ) => f.P != null ? f.P.DisplayName : f.Bot;
	/// <summary>Players and bots.</summary>
	List<RacePlayer> All( RaceMatch m )
	{
		var list = new List<RacePlayer>( m.In.Values );
		list.AddRange( m.Bots );
		return list;
	}
	string NameOf( string id ) => _data.Names.ContainsKey( id ) ? _data.Names[id] : "Unknown";
	string Short( string name ) => (name.Length > 16 ? name.Substring( 0, 16 ) : name).Replace( "|", " " );
	float Clock( RaceMatch m ) => (float)(RealTime.NowDouble - m.GoAt);
	/// <summary>Checkpoints from GO to the finish, the start included.</summary>
	int Total( RaceMatch m ) => m.Circuit.Points.Count * m.Laps + 1;
	Vector3 Gate( RaceMatch m, int passed ) => m.Circuit.Points[passed % m.Circuit.Points.Count];
	string LapsOf( RaceMatch m ) => m.Laps == 1 ? "1 lap" : $"{m.Laps} laps";
	/// <summary>With its number: the window only sends letters and digits, two names could look the same.</summary>
	const string AnyCircuit = "Random circuit";
	string LabelOf( int index ) => $"{index + 1}. {_data.Circuits[index].Name}";

	string Lap( float seconds )
	{
		var hundredths = (int)(seconds * 100f);
		return $"{hundredths / 6000}:{hundredths / 100 % 60:00}.{hundredths % 100:00}";
	}

	/// <summary>SteamIDs of a circuit's records, the fastest first.</summary>
	List<string> Fastest( RaceCircuit circuit, int count )
	{
		var ranked = new List<string>();
		var left = new List<string>( circuit.Best.Keys );
		while ( ranked.Count < count && left.Count > 0 )
		{
			var best = left[0];
			foreach ( var id in left ) if ( circuit.Best[id] < circuit.Best[best] ) best = id;
			left.Remove( best );
			ranked.Add( best );
		}
		return ranked;
	}

	// ------------------------------------------------------------------ the Games window

	/// <summary>The races in the Games window, with the circuits of now.</summary>
	void List()
	{
		var fields = new List<PluginMenuField>();
		if ( _data.Circuits.Count > 0 )
		{
			var circuit = new PluginMenuField { Id = "circuit", Label = "Circuit", Type = "choice", Value = LabelOf( 0 ) };
			for ( var i = 0; i < _data.Circuits.Count; i++ ) circuit.Options.Add( LabelOf( i ) );
			if ( _data.Circuits.Count > 1 ) circuit.Options.Add( AnyCircuit );
			fields.Add( circuit );
		}
		fields.Add( new PluginMenuField { Id = "laps", Label = "Laps", Type = "slider", Min = 1f, Max = 5f, Value = "3" } );
		fields.Add( new PluginMenuField { Id = "bots", Label = "Bots", Hint = "They come until there are this many racers", Type = "slider", Min = 0, Max = Math.Min( _names.Count, _config.MaxRacers ), Value = _config.Bots.ToString() } );
		fields.AddRange( SkyFields() );
		ListGame( new PluginGameInfo
		{
			Title = "Race", Command = "race", Icon = "sports_score", Color = Accent, Description = "Your car waits on the grid. You lose nothing, and come back where you were.",
			PlayersCreate = _config.PlayersCreate, MaxMatches = _config.MaxMatches, Fields = fields,
			Pages = new List<PluginTile>
			{
				new PluginTile { Label = "Start now", Icon = "play_arrow", Command = "/race start", Description = "For who opened the race, alone or with others" },
				new PluginTile { Label = "Reset my car", Icon = "restart_alt", Command = "/race reset", Description = "Back at the last checkpoint" },
				new PluginTile { Label = "Best laps", Icon = "timer", Command = "/race circuits" },
				new PluginTile { Label = "Stop", Icon = "stop", Command = "/race stop", Description = "The race you are in or watch, else all of them", AdminOnly = true },
			},
		} );
	}

	public override List<PluginMatch> Matches( RustPlayer player )
	{
		var list = new List<PluginMatch>();
		foreach ( var m in _matches )
		{
			var waits = m.State == "lobby";
			list.Add( new PluginMatch { Id = m.Id, Mode = LapsOf( m ), Place = m.Circuit.Name, State = waits ? "waiting" : "racing" + (m.Bots.Count == 0 ? "" : m.Bots.Count == 1 ? ", 1 bot" : $", {m.Bots.Count} bots"), Players = waits ? m.Queue.Count : m.In.Count, MaxPlayers = _config.MaxRacers,
				Closed = !waits, Private = m.Private, Inside = MatchOf( player ) == m || m.Queue.Contains( player.SteamId ), Room = m.Room } );
		}
		return list;
	}

	public override void OnMatchJoin( RustPlayer player, PluginMatch match )
	{
		foreach ( var m in _matches ) if ( m.Id == match.Id ) { Join( player, m ); return; }
	}

	public override void OnMatchCreate( RustPlayer player, Dictionary<string, string> options, bool isPrivate )
	{
		if ( _data.Circuits.Count == 0 ) { Reply( player, "No circuit yet: an admin makes one with /race new <name>." ); return; }
		_lastId++;
		var m = new RaceMatch { Id = _lastId.ToString(), Private = isPrivate, Circuit = _data.Circuits[0], Until = RealTime.Now + _config.LobbySeconds, Sky = options, Fill = _config.Bots };
		for ( var i = 0; i < _data.Circuits.Count; i++ ) if ( LabelOf( i ) == options["circuit"] ) m.Circuit = _data.Circuits[i];
		if ( options["circuit"] == AnyCircuit ) m.Circuit = _data.Circuits[Game.Random.Int( 0, _data.Circuits.Count - 1 )];
		string laps = options["laps"];   // a typed word: the script engine wants it for an out argument
		int n;
		if ( int.TryParse( laps, out n ) ) m.Laps = n;
		string fill = options["bots"];
		if ( int.TryParse( fill, out n ) ) m.Fill = n;
		if ( m.Fill > 1 && Players.Count() == 1 ) m.Until = RealTime.Now + 5f;   // only bots to wait for
		_matches.Add( m );
		Join( player, m );
		if ( m.Queue.Count == 0 ) _matches.Remove( m );
	}

	public override void OnMatchLeave( RustPlayer player )
	{
		var m = MatchOf( player );
		if ( m != null )
		{
			Leave( m, player );
			Reply( player, "Back with your things." );
			CheckDone( m );
		}
		else if ( LeaveQueue( player.SteamId ) )
		{
			Lobby();
			Reply( player, "You left the lobby." );
		}
		else Reply( player, "You are not racing." );
	}

	// ------------------------------------------------------------------ commands

	/// <summary>The circuit of a number typed or clicked (from 1); null when there is none.</summary>
	RaceCircuit CircuitOf( string number )
	{
		int n = 0;
		if ( !int.TryParse( number, out n ) || n < 1 || n > _data.Circuits.Count ) return null;
		return _data.Circuits[n - 1];
	}

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "join" ) PlayGame( p );
		else if ( what == "leave" ) OnMatchLeave( p );
		else if ( what == "reset" ) ResetCommand( p );
		else if ( what == "start" ) StartCommand( p );
		else if ( what == "circuits" ) CircuitsMenu( p );
		else if ( what == "circuit" && CircuitOf( cmd.Arg( 1 ) ) != null ) CircuitMenu( p, CircuitOf( cmd.Arg( 1 ) ) );
		else if ( what == "" || !IsAdmin( p ) ) ShowGames( p );
		else if ( what == "new" ) NewCircuit( p, cmd.Args );
		else if ( what == "point" ) AddPoint( p );
		else if ( what == "save" ) SaveCircuit( p );
		else if ( what == "delete" )
		{
			var circuit = CircuitOf( cmd.Arg( 1 ) );
			if ( circuit == null ) { Reply( p, "Which one? /race delete <number>, as in /race circuits." ); return; }
			_data.Circuits.Remove( circuit );
			SaveData( _data );
			List();
			Reply( p, $"{circuit.Name} is deleted, with its records." );
		}
		else if ( what == "stop" ) StopCommand( p );
		else ShowGames( p );
	}

	void StopCommand( RustPlayer p )
	{
		var own = SeenBy( p );
		if ( own == null ) own = QueueOf( p.SteamId );
		var stopped = false;
		foreach ( var m in _matches.ToList() )
		{
			if ( (own != null && own != m) || m.State == "over" ) continue;
			if ( m.State == "lobby" ) _matches.Remove( m );
			else End( m );
			stopped = true;
		}
		if ( stopped ) Lobby();
		else Reply( p, "No race now." );
	}

	void CircuitsMenu( RustPlayer p )
	{
		var menu = new PluginMenu { Title = "Best laps", Icon = "timer", Color = Accent, Text = _data.Circuits.Count == 0 ? "No circuit yet: an admin makes one with /race new <name>." : "" };
		for ( var i = 0; i < _data.Circuits.Count; i++ )
		{
			var circuit = _data.Circuits[i];
			var first = Fastest( circuit, 1 );
			menu.Buttons.Add( new PluginMenuButton { Label = LabelOf( i ), Description = first.Count == 0 ? "No lap yet" : $"Record by {NameOf( first[0] )}", Icon = "sports_score",
				Note = first.Count == 0 ? "" : Lap( circuit.Best[first[0]] ), Command = $"/race circuit {i + 1}" } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = "Back", Icon = "arrow_back", Command = "/race" } );
		ShowMenu( p, menu );
	}

	void CircuitMenu( RustPlayer p, RaceCircuit circuit )
	{
		var meters = 0;
		for ( var i = 0; i < circuit.Points.Count; i++ ) meters += Meters( circuit.Points[i], circuit.Points[(i + 1) % circuit.Points.Count] );
		var menu = new PluginMenu { Title = circuit.Name, Icon = "sports_score", Color = Accent, Text = $"Starts in {MapCell( circuit.Points[0] )}." };
		menu.Stats.Add( new PluginMenuStat { Label = "Lap", Value = $"{meters:#,0} m", Icon = "route", Color = Accent } );
		menu.Stats.Add( new PluginMenuStat { Label = "Checkpoints", Value = circuit.Points.Count.ToString(), Icon = "flag", Color = Accent } );
		menu.Stats.Add( new PluginMenuStat { Label = "My best", Value = circuit.Best.ContainsKey( p.SteamId ) ? Lap( circuit.Best[p.SteamId] ) : "-", Icon = "timer", Color = "#ffd200" } );
		var rank = 0;
		foreach ( var id in Fastest( circuit, 8 ) )
		{
			rank++;
			menu.Buttons.Add( new PluginMenuButton { Group = "Best laps", Label = $"{rank}. {NameOf( id )}", Note = Lap( circuit.Best[id] ), Icon = rank == 1 ? "emoji_events" : "timer", Color = rank == 1 ? "#ffd200" : "",
				Selected = id == p.SteamId } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = "Back", Icon = "arrow_back", Command = "/race circuits" } );
		ShowMenu( p, menu );
	}

	// ------------------------------------------------------------------ circuits (admins)

	void NewCircuit( RustPlayer p, string[] args )
	{
		var name = "";
		for ( var i = 1; i < args.Length; i++ ) name += (i > 1 ? " " : "") + args[i];
		name = name.Replace( "<", "" ).Replace( ">", "" ).Trim();
		if ( name.Length > 24 ) name = name.Substring( 0, 24 );
		if ( name == "" ) { Reply( p, "Give it a name: /race new <name>" ); return; }
		ClearDraft();
		_draft = new RaceCircuit { Name = name };
		_draftBy = p.SteamId;
		Reply( p, $"<color={Accent}>{name}</color>: go to the start line, facing the race, and type /race point." );
	}

	void AddPoint( RustPlayer p )
	{
		if ( _draft == null || _draftBy != p.SteamId ) { Reply( p, "Start with /race new <name>." ); return; }
		var count = _draft.Points.Count;
		if ( count >= MostPoints ) { Reply( p, $"{MostPoints} checkpoints is the most. /race save" ); return; }
		if ( count > 0 && Meters( _draft.Points[count - 1], p.WorldPosition ) < 25 ) { Reply( p, "Too close to the last one: 25 m at least." ); return; }
		_draft.Points.Add( p.WorldPosition );
		SetMarker( p, $"draft{count}", p.WorldPosition + Vector3.Up * 60f, count == 0 ? "Start" : $"{count}", "flag", Accent );
		Reply( p, count == 0 ? "Start line set. Drive, and /race point at each checkpoint." : $"Checkpoint {count} set. /race save to finish: the lap closes at the start line." );
	}

	void SaveCircuit( RustPlayer p )
	{
		if ( _draft == null || _draftBy != p.SteamId ) { Reply( p, "Start with /race new <name>." ); return; }
		var count = _draft.Points.Count;
		// a last checkpoint on the start line: the lap closes there by itself
		if ( count > 1 && Meters( _draft.Points[0], _draft.Points[count - 1] ) < 25 )
		{
			count--;
			_draft.Points.RemoveAt( count );
			RemoveMarker( p, $"draft{count}" );
		}
		if ( count < 2 ) { Reply( p, "Two checkpoints at least." ); return; }
		for ( var i = _data.Circuits.Count - 1; i >= 0; i-- )
		{
			if ( _data.Circuits[i].Name != _draft.Name ) continue;
			_data.Circuits.RemoveAt( i );   // a new track: its old records mean nothing
		}
		_data.Circuits.Add( _draft );
		SaveData( _data );
		List();
		Reply( p, $"<color={Accent}>{_draft.Name}</color> is ready. /race to try it." );
		ClearDraft();
	}

	void ClearDraft()
	{
		foreach ( var p in Players )
			if ( p.SteamId == _draftBy && _draft != null )
				for ( var i = 0; i < _draft.Points.Count; i++ ) RemoveMarker( p, $"draft{i}" );
		_draft = null;
		_draftBy = "";
	}

	// ------------------------------------------------------------------ lobby

	void Join( RustPlayer p, RaceMatch m )
	{
		var why = Refusal( p );
		if ( why != "" ) { Reply( p, why ); return; }
		m.Queue.Add( p.SteamId );
		_data.Names[p.SteamId] = p.DisplayName;
		Reply( p, "Go on with what you were doing: the race takes you when it starts." + (m.Queue.Count == 1 ? " <b>/race start</b> starts it now." : "") );
		if ( m.Queue.Count == 1 && !m.Private ) Invite( p, m, $"<b>{p.DisplayName}</b> opens a <color={Accent}>race</color> on {m.Circuit.Name}." );
		Lobby();
	}

	void Lobby()
	{
		foreach ( var p in Players )
		{
			var m = QueueOf( p.SteamId );
			if ( m == null ) { RemoveHud( p, "lobby" ); continue; }
			SetHud( p, "lobby", new PluginHudBlock { X = 50, Y = 9, Look = "pill", Icon = "sports_score", IconSize = 20, Row = true, Color = Accent,
				Text = $"{m.Circuit.Name} in " + "<b>{time}</b>, " + (m.Queue.Count == 1 ? "1 racer" : $"{m.Queue.Count} racers"), Countdown = Math.Max( 1f, m.Until - RealTime.Now ) } );
		}
	}

	/// <summary>Out of the lobby; the last one takes the race with them.</summary>
	bool LeaveQueue( string id )
	{
		var m = QueueOf( id );
		if ( m == null ) return false;
		m.Queue.Remove( id );
		if ( m.Queue.Count == 0 ) _matches.Remove( m );
		return true;
	}

	void StartCommand( RustPlayer p )
	{
		var m = QueueOf( p.SteamId );
		if ( m == null ) { Reply( p, "Join a race that waits first: /race" ); return; }
		if ( m.Queue[0] != p.SteamId && !IsAdmin( p ) ) { Reply( p, $"{NameOf( m.Queue[0] )} starts the race." ); return; }
		CloseMenu( p );
		StartRace( m );
	}

	// ------------------------------------------------------------------ the race

	void StartRace( RaceMatch m )
	{
		var ready = new List<RustPlayer>();
		foreach ( var p in Players )
		{
			if ( !m.Queue.Contains( p.SteamId ) ) continue;
			var why = Refusal( p );
			if ( why == "" ) ready.Add( p );
			else Reply( p, $"The race starts without you. {why}" );
		}
		m.Queue.Clear();
		Lobby();
		if ( ready.Count > 0 ) m.Room = CreateRoom( $"Race {m.Id}: {m.Circuit.Name}" );
		if ( m.Room == null ) { _matches.Remove( m ); return; }
		m.Room.SetSky( m.Sky );
		m.State = "grid";
		m.Until = RealTime.Now + _config.GridSeconds;
		// no wall: a circuit may cross a rad town
		var reach = 0f;
		foreach ( var point in m.Circuit.Points ) reach = Math.Max( reach, Meters( point, m.Circuit.Points[0] ) );
		m.Room.AddZone( "track", m.Circuit.Points[0], reach + 300f, 1000f ).NoRadiation = true;
		for ( var i = 0; i < m.Circuit.Points.Count; i++ )
			SetLight( m.Room.SpawnText( m.Circuit.Points[i] + Vector3.Up * 130f, i == 0 ? "START" : i.ToString(), Accent, 90f, 150f ), Accent, 15f );
		// from above the track, towards the grid
		var ahead = (m.Circuit.Points[1] - m.Circuit.Points[0]).WithZ( 0f ).Normal;
		m.Room.Cameras.Add( new WatchCamera( m.Circuit.Points[0] + ahead * 500f + Vector3.Up * 300f, 20f, Rotation.LookAt( ahead * -1f ).Yaw() ) );
		foreach ( var p in ready )
		{
			if ( !PutAside( m, p ) ) continue;
			var f = new RacePlayer { P = p, Slot = m.In.Count };
			f.Passed.Add( 0f );
			m.In[p.SteamId] = f;
			Place( m, f );
			ShowNext( m, f );
			SetButton( p, "reset", "Back to the last checkpoint", "/race reset", 4 );
			SetMinimap( p, new PluginMinimap { Meters = 400f, Vehicles = true, Monuments = false, Beds = false } );
			Notify( p, new PluginNotice { Id = "race", Style = "banner", Place = "top", Title = m.Circuit.Name, Text = LapsOf( m ) + ". Stuck: plugin key 4 (N) or /race reset", Icon = "sports_score", Color = Accent, Seconds = _config.GridSeconds - 1f, Sound = "plugin_start" } );
		}
		CheckDone( m );
		if ( m.In.Count > 0 ) AddBots( m );
	}

	/// <summary>Behind the players on the grid.</summary>
	void AddBots( RaceMatch m )
	{
		var left = _config.MaxBots;
		foreach ( var other in _matches ) left -= other.Bots.Count;
		var wanted = Math.Min( left, Math.Min( _names.Count, Math.Min( m.Fill, _config.MaxRacers ) - m.In.Count ) );
		for ( var i = 0; i < wanted; i++ )
		{
			var f = new RacePlayer { Bot = _names[i], Slot = m.In.Count + i, Pace = Game.Random.Float( 0.7f, 1f ) };
			f.Passed.Add( 0f );
			m.Bots.Add( f );
			Place( m, f );
		}
	}

	/// <summary>Five times a second: to its next checkpoint. Stuck for 8 seconds, or without its car: back at the last one.</summary>
	void Drive( RaceMatch m, RacePlayer f )
	{
		if ( f.Car == null || !f.Car.IsValid() || f.Body == null || !f.Body.IsValid() )
		{
			if ( RealTime.Now - f.ResetAt > 5f ) Place( m, f );
			return;
		}
		if ( Meters( f.Car.WorldPosition, f.MovedFrom ) > 5 )
		{
			f.MovedFrom = f.Car.WorldPosition;
			f.MovedAt = RealTime.Now;
		}
		else if ( RealTime.Now - Math.Max( f.MovedAt, f.ResetAt ) > 8f ) { Place( m, f ); return; }
		f.Car.DriveTo( Gate( m, f.Passed.Count ), Gate( m, f.Passed.Count + 1 ), f.Pace );
	}

	/// <summary>A bot's car goes with its driver.</summary>
	void RemoveBotCar( RacePlayer f )
	{
		if ( f.Body != null ) RemoveBot( f.Body );
		if ( f.Car != null ) RemoveVehicle( f.Car );
		f.Body = null;
		f.Car = null;
	}

	/// <summary>The grid holds the cars with empty tanks. Where no car needs fuel, the wheel is refused until GO instead.</summary>
	bool NeedsGo() => GetSetting( "rl_vehicle_fuel" ) < 0.5f;

	/// <summary>A new car on the grid or at their last checkpoint, and the racer by its door. The driver's machine moves the car: the
	/// server can only make another one.</summary>
	void Place( RaceMatch m, RacePlayer f )
	{
		f.ResetAt = RealTime.Now;
		f.Drove = false;
		if ( f.P == null ) RemoveBotCar( f );
		var old = f.Car;
		f.Car = null;
		if ( old != null ) RemoveVehicle( old );
		var passed = f.Passed.Count;
		var from = Gate( m, passed - 1 );
		var way = (Gate( m, passed ) - from).WithZ( 0f ).Normal;
		var yaw = Rotation.LookAt( way ).Yaw();
		var left = Rotation.FromYaw( yaw ).Left;
		var at = from;
		if ( passed == 1 ) at = from - way * (6f + f.Slot / 2 * 9f) * 39.37f + left * (f.Slot % 2 == 0 ? 3f : -3f) * 39.37f;
		at = Ground( m, at );
		f.Car = m.Room.SpawnVehicle( $"{CarName} {f.Slot % Paints.Length + 1}", at + Vector3.Up * 40f, yaw, 0 );
		if ( f.Car != null && m.State == "race" ) f.Car.FreeFuel = true;
		if ( f.P == null )
		{
			if ( f.Car == null ) return;
			DefineBot( new PluginBot { Name = f.Bot, Behavior = "passive", Invulnerable = true } );   // each time: another game may use the name
			f.Body = m.Room.SpawnBot( f.Bot, at + Vector3.Up * 40f, yaw );
			if ( f.Body != null ) DriveBot( f.Body, f.Car );
			return;
		}
		f.P.Teleport( Ground( m, at + left * 90f ) + Vector3.Up * 10f );
		LookAt( f.P, at + Vector3.Up * 40f );
	}

	/// <summary>The ground under a point, for this room: what was built or parked on the island is not there.</summary>
	Vector3 Ground( RaceMatch m, Vector3 at )
	{
		var hit = RoomTrace.RunIn( Scene.Trace.Ray( at + Vector3.Up * 200f, at + Vector3.Down * 2000f ).WithoutTags( "player", "trigger", "animal", "ragdoll" ), m.Room.Id );
		return hit.Hit ? hit.EndPosition : at;
	}

	void ResetCommand( RustPlayer p )
	{
		var m = MatchOf( p );
		if ( m == null || m.State != "race" || m.In[p.SteamId].Done ) { Reply( p, "Only during a race." ); return; }
		var f = m.In[p.SteamId];
		if ( p.IsDead ) return;
		if ( RealTime.Now - f.ResetAt < 5f ) { Reply( p, "Wait a moment." ); return; }
		Place( m, f );
	}

	/// <summary>Five times a second: the cars. Every second: the lobbies, the clock, the cards.</summary>
	void Tick()
	{
		_ticks++;
		foreach ( var m in _matches.ToList() )
		{
			foreach ( var f in new List<RacePlayer>( m.In.Values ) )
			{
				if ( m.Room.Has( f.P ) ) continue;
				TakeOut( m, f.P );   // taken out of the room by something else
				CheckDone( m );
			}
			foreach ( var f in m.Bots ) if ( m.State == "race" && !f.Done ) Drive( m, f );
			foreach ( var f in All( m ) ) if ( m.State == "race" && !f.Done ) Follow( m, f );
			if ( _ticks % 5 == 0 ) Second( m );
		}
		if ( _ticks % 5 != 0 ) return;
		// who stopped watching
		foreach ( var p in Players )
		{
			if ( !_shown.ContainsKey( p.SteamId ) || SeenBy( p ) != null ) continue;
			RemoveHud( p, "card" );
			_shown.Remove( p.SteamId );
		}
	}

	void Second( RaceMatch m )
	{
		if ( m.State == "over" ) return;
		if ( m.State == "lobby" ) { if ( RealTime.Now >= m.Until ) StartRace( m ); return; }
		if ( m.State == "grid" && RealTime.Now >= m.Until ) CountDown( m );
		if ( m.State == "race" && RealTime.Now >= m.Until ) { End( m ); return; }
		foreach ( var f in new List<RacePlayer>( m.In.Values ) )
		{
			if ( f.P.IsDead ) Respawn( f.P );
			else if ( !f.Done && f.P.DrivingVehicle == null && RealTime.Now - f.ResetAt > 1f && (m.State == "race" || !NeedsGo()) && SeatPlayer( f.P, f.Car ) ) continue;
			else if ( !f.Done && RealTime.Now - f.ResetAt > 5f && (f.Car == null || !f.Car.IsValid() || Meters( f.Car.WorldPosition, f.P.WorldPosition ) > 15) ) Place( m, f );
		}
		if ( m.State == "race" ) ShowCards( m );
	}

	/// <summary>3, 2, 1, GO, one a second.</summary>
	void CountDown( RaceMatch m )
	{
		m.Count--;
		foreach ( var f in m.In.Values )
		{
			Notify( f.P, new PluginNotice { Id = "race", Style = "banner", Place = "top", Title = m.Count > 0 ? m.Count.ToString() : "GO", Icon = "sports_score", Color = m.Count > 0 ? "#ffd200" : "#5be16b", Seconds = m.Count > 0 ? 1.5f : 2f, Sound = m.Count > 0 ? "plugin_coin" : "plugin_whistle" } );
			if ( m.Count == 0 && f.Car != null && f.Car.IsValid() ) f.Car.FreeFuel = true;
		}
		if ( m.Count > 0 ) return;
		m.GoAt = RealTime.NowDouble;
		m.Until = RealTime.Now + _config.MaxMinutes * 60f;
		m.State = "race";
	}

	/// <summary>The way since the last look against the next checkpoint: only that one counts, only at the wheel of their own car.</summary>
	void Follow( RaceMatch m, RacePlayer f )
	{
		var drives = f.Car != null && f.Car.IsValid() && (f.P == null || f.Car.Driver == f.P);
		var now = Clock( m );
		var at = drives ? f.Car.WorldPosition.WithZ( 0f ) : Vector3.Zero;
		var from = f.Last;
		var since = f.LastAt;
		var moved = drives && f.Drove;
		f.Drove = drives;
		f.Last = at;
		f.LastAt = now;
		if ( !moved ) return;
		var gate = Gate( m, f.Passed.Count ).WithZ( 0f );
		var way = at - from;
		var share = way.LengthSquared < 0.01f ? 1f : Math.Clamp( (gate - from).Dot( way ) / way.LengthSquared, 0f, 1f );
		if ( (from + way * share).Distance( gate ) > _config.GateMeters * 39.37f ) return;
		Pass( m, f, since + (now - since) * share );
	}

	void Pass( RaceMatch m, RacePlayer f, float time )
	{
		f.Passed.Add( time );
		var gates = m.Circuit.Points.Count;
		var lapDone = (f.Passed.Count - 1) % gates == 0;
		if ( f.P == null )
		{
			if ( f.Passed.Count == Total( m ) ) BotDone( m, f );
			return;
		}
		if ( lapDone ) LapDone( m, f, time - f.Passed[f.Passed.Count - 1 - gates] );
		if ( f.Passed.Count < Total( m ) )
		{
			ShowNext( m, f );
			if ( !lapDone ) m.Room.PlaySound( "plugin_coin", f.P.WorldPosition );
			return;
		}
		f.Done = true;
		RemoveMarker( f.P, "next" );
		m.Places++;
		var place = m.Places;
		Notify( f.P, new PluginNotice { Id = "race", Style = "banner", Place = "top", Title = m.In.Count + m.Bots.Count == 1 ? "Finished" : $"Finished, place {place}", Text = $"{Lap( time )}, best lap {Lap( f.BestLap )}", Icon = "emoji_events", Color = place == 1 ? "#ffd200" : Accent, Seconds = 7f, Sound = place == 1 && m.In.Count > 1 ? "plugin_cheer" : "plugin_win" } );
		if ( !m.Finished )
		{
			FirstDone( m, f );
			if ( m.In.Count > 1 && !m.Private ) Broadcast( $"<color=#ffd200><b>{f.P.DisplayName}</b></color> wins the race on {m.Circuit.Name} in {Lap( time )}." );
		}
		CheckDone( m );
		if ( m.State == "race" ) After( 4f, () => { if ( m.State == "race" && MatchOf( f.P ) == m ) WatchOthers( m, f ); } );
	}

	/// <summary>The others have a minute left.</summary>
	void FirstDone( RaceMatch m, RacePlayer f )
	{
		m.Finished = true;
		m.Until = Math.Min( m.Until, RealTime.Now + _config.LastSeconds );
		foreach ( var other in m.In.Values )
			if ( !other.Done ) Notify( other.P, new PluginNotice { Id = "end", Title = $"{NameOf( f )} finished", Text = "The race ends in {time}", Icon = "sports_score", Color = Accent, Seconds = Math.Max( 1f, m.Until - RealTime.Now ), Progress = true } );
	}

	/// <summary>It brakes, then leaves the track.</summary>
	void BotDone( RaceMatch m, RacePlayer f )
	{
		f.Done = true;
		m.Places++;
		if ( f.Car != null ) f.Car.StopDriving();
		if ( !m.Finished ) FirstDone( m, f );
		After( 4f, () => { if ( m.State == "race" ) RemoveBotCar( f ); } );
	}

	/// <summary>Finished before the others: they watch them, and their car is no obstacle.</summary>
	void WatchOthers( RaceMatch m, RacePlayer f )
	{
		m.Room.Watch( f.P );
		var car = f.Car;
		f.Car = null;
		if ( car != null ) RemoveVehicle( car );
	}

	void LapDone( RaceMatch m, RacePlayer f, float lap )
	{
		if ( f.BestLap == 0f || lap < f.BestLap ) f.BestLap = lap;
		var id = f.P.SteamId;
		var first = Fastest( m.Circuit, 1 );
		// a private race is between friends
		var record = !m.Private && (first.Count == 0 || lap < m.Circuit.Best[first[0]]);
		var own = !m.Private && (!m.Circuit.Best.ContainsKey( id ) || lap < m.Circuit.Best[id]);
		if ( own )
		{
			m.Circuit.Best[id] = lap;
			SaveData( _data );
		}
		Notify( f.P, new PluginNotice { Id = "lap", Title = Lap( lap ), Text = record ? "Circuit record" : own ? "Your best lap" : "", Icon = "timer", Color = record ? "#ffd200" : Accent, Seconds = 5f, Sound = record ? "plugin_streak_2" : "plugin_level" } );
		if ( record && first.Count > 0 ) Broadcast( $"<b>{f.P.DisplayName}</b> sets the lap record of {m.Circuit.Name}: <color={Accent}>{Lap( lap )}</color>." );
	}

	void ShowNext( RaceMatch m, RacePlayer f )
	{
		var number = f.Passed.Count % m.Circuit.Points.Count;
		var label = number > 0 ? $"Checkpoint {number}" : f.Passed.Count + 1 == Total( m ) ? "Finish" : "Start line";
		SetMarker( f.P, "next", Gate( m, f.Passed.Count ) + Vector3.Up * 80f, label, "sports_score", Accent );
	}

	/// <summary>Who passed more checkpoints is ahead; at the same one, who passed it first. The gap is taken there.</summary>
	void ShowCards( RaceMatch m )
	{
		var left = All( m );
		if ( left.Count == 0 ) return;
		var rows = new List<string>();
		RacePlayer leader = null;
		while ( left.Count > 0 )
		{
			var best = left[0];
			foreach ( var f in left )
			{
				var n = f.Passed.Count;
				if ( n > best.Passed.Count || (n == best.Passed.Count && f.Passed[n - 1] < best.Passed[n - 1]) ) best = f;
			}
			left.Remove( best );
			if ( leader == null ) leader = best;
			var last = best.Passed.Count - 1;
			var tenths = (int)((best.Passed[last] - leader.Passed[last]) * 10f);
			var gap = best.Done ? Lap( best.Passed[last] ) : best == leader ? "-" : $"+{tenths / 10}.{tenths % 10}";
			rows.Add( $"<color={Inks[best.Slot % Inks.Length]}>{rows.Count + 1}.</color> {Short( NameOf( best ) )}|{Math.Min( m.Laps, last / m.Circuit.Points.Count + 1 )}/{m.Laps}|{gap}" );
		}
		var audience = m.Room.Players;
		foreach ( var p in m.Room.Watchers ) if ( !audience.Contains( p ) ) audience.Add( p );
		foreach ( var p in audience )
		{
			RacePlayer f = null;   // null: they came to watch
			if ( m.In.ContainsKey( p.SteamId ) ) f = m.In[p.SteamId];
			var text = f != null && f.BestLap > 0f ? $"<b>{m.Circuit.Name}</b>  best {Lap( f.BestLap )}" : $"<b>{m.Circuit.Name}</b>";
			var shown = new List<string> { "Racer|Lap|Gap" };
			foreach ( var row in rows ) shown.Add( f != null && row.Contains( $"</color> {Short( p.DisplayName )}|" ) ? row.Replace( "</color> ", $"</color> <color={Accent}>" ).Replace( "|", $"</color>|<color={Accent}>" ) + "</color>" : row );
			var card = m.Id + text + string.Join( "\n", shown );
			if ( _shown.ContainsKey( p.SteamId ) && _shown[p.SteamId] == card ) continue;
			_shown[p.SteamId] = card;
			SetHud( p, "card", new PluginHudBlock { X = 100, Y = 50, Look = "card", Color = Accent, Text = text, Header = true, Rows = shown } );
		}
	}

	void CheckDone( RaceMatch m )
	{
		if ( m.In.Count == 0 ) { Close( m ); return; }
		if ( m.State != "race" ) return;
		foreach ( var f in m.In.Values ) if ( !f.Done ) return;
		End( m );
	}

	void End( RaceMatch m )
	{
		if ( m.State == "race" ) ShowCards( m );
		m.State = "over";
		foreach ( var f in m.Bots ) if ( f.Car != null && f.Car.IsValid() ) f.Car.StopDriving();
		foreach ( var f in m.In.Values )
			if ( !f.Done ) Notify( f.P, new PluginNotice { Id = "race", Style = "banner", Place = "top", Title = "The race is over", Text = "Back home in {time}", Icon = "sports_score", Color = Accent, Seconds = 7f, Sound = "plugin_lose" } );
		After( 7f, () => { if ( _matches.Contains( m ) ) Finish( m ); } );
	}

	void Finish( RaceMatch m )
	{
		foreach ( var f in new List<RacePlayer>( m.In.Values ) ) Leave( m, f.P );
		Close( m );
	}

	/// <summary>The cars and the checkpoints go with the room; who was watching goes back where they were.</summary>
	void Close( RaceMatch m )
	{
		_matches.Remove( m );
		m.State = "over";
		m.Room.Close();
	}

	/// <summary>No more part of the race: their car and HUD go.</summary>
	void TakeOut( RaceMatch m, RustPlayer p )
	{
		var car = m.In[p.SteamId].Car;
		m.In.Remove( p.SteamId );
		if ( car != null ) RemoveVehicle( car );   // they get out first: the room then puts them back on foot
		RemoveHud( p, "card" );
		_shown.Remove( p.SteamId );
		RemoveMarker( p, "next" );
		RemoveButton( p, "reset" );
		RemoveMinimap( p );
	}

	// ------------------------------------------------------------------ in and out

	/// <summary>Calls for players, once a minute at most: joining and leaving in a loop must not fill the chat.</summary>
	void Invite( RustPlayer by, RaceMatch m, string text )
	{
		if ( RealTime.Now - _saidAt < 60f ) return;
		_saidAt = RealTime.Now;
		Broadcast( $"{text} <b>/race join</b> to play." );
		foreach ( var p in Players )
			if ( p != by && !p.IsDead && Playing( p ) == "" && RoomOf( p ) == null ) Notify( p, new PluginNotice { Id = "invite", Title = "Race", Text = text, Icon = "sports_score", Color = Accent, Seconds = 12f, Accept = $"/games join race {m.Id}", AcceptText = "Join", RefuseText = "Not now" } );
	}

	/// <summary>Why this player cannot come in now; "" when they can.</summary>
	string Refusal( RustPlayer p )
	{
		var why = CannotPlay( p );
		if ( why != "" ) return why;
		var blocked = CallPlugin( "RaidBlock", "blocked", p.SteamId );
		return blocked == null || blocked == "" || blocked == "0" ? "" : "Not during a raid.";
	}

	/// <summary>Into the room. False: they stay out.</summary>
	bool PutAside( RaceMatch m, RustPlayer p )
	{
		if ( !m.Room.Add( p, aside: true ) ) { Reply( p, "You cannot play now." ); return false; }   // the game keeps their things and gives them back
		CloseMenu( p );
		_data.Names[p.SteamId] = p.DisplayName;
		SaveData( _data );
		return true;
	}

	/// <summary>Out of the room, which puts them back where they were, with their own things.</summary>
	void Leave( RaceMatch m, RustPlayer p )
	{
		TakeOut( m, p );   // first: the room respawns the dead, who must not get the hooks of a player here
		m.Room.Remove( p );
	}

	long LastWipe()
	{
		foreach ( var save in Scene.GetAllComponents<WorldSave>() ) return save.LastWipe;
		return 0;
	}

	/// <summary>They left the server from a game of an older version, which kept their things.</summary>
	void GiveOld( RustPlayer p )
	{
		if ( !_data.Kept.ContainsKey( p.SteamId ) ) return;
		var old = _data.Kept[p.SteamId];
		_data.Kept.Remove( p.SteamId );
		SaveData( _data );
		if ( (old.Wipe != 0 && old.Wipe != LastWipe()) || old.Given == p.GameObject.Id.ToString() ) return;
		if ( p.IsDead ) Respawn( p );
		RestoreInventory( p, old.Inventory );
		Reply( p, "Your things from before the game are back." );
	}

	// ------------------------------------------------------------------ hooks

	public override void OnPlayerConnected( RustPlayer player ) => GiveOld( player );

	public override void OnPlayerDisconnected( RustPlayer player )
	{
		if ( LeaveQueue( player.SteamId ) ) After( 0f, Lobby );
		foreach ( var m in _matches.ToList() )
		{
			if ( !m.In.ContainsKey( player.SteamId ) ) continue;
			Leave( m, player );
			CheckDone( m );
		}
	}

	/// <summary>No /home or /tpa out of the game.</summary>
	public override string CanRunCommand( RustPlayer player, string command, string[] args ) =>
		MatchOf( player ) != null && command != "race" && !IsAdmin( player ) ? "Leave the game first: /race leave" : null;

	/// <summary>Racers are not hurt.</summary>
	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info ) => MatchOf( victim ) != null ? false : null;

	public override void OnPlayerRespawned( RustPlayer player )
	{
		var m = MatchOf( player );
		if ( m == null ) return;
		player.Inventory.Clear();
		m.In[player.SteamId].Drove = false;
	}

	public override bool? CanDamageVehicle( Vehicle vehicle, RustLegacy.DamageInfo info ) => vehicle.Name.StartsWith( CarName ) ? false : null;

	/// <summary>Their own car only, and nobody else takes it.</summary>
	public override bool? CanEnterVehicle( RustPlayer player, Vehicle vehicle )
	{
		var m = MatchOf( player );
		if ( m == null ) return vehicle.Name.StartsWith( CarName ) ? false : null;
		return m.In[player.SteamId].Car == vehicle && (m.State == "race" || (m.State == "grid" && !NeedsGo()));
	}

	public override bool? CanExitVehicle( RustPlayer player, Vehicle vehicle )
	{
		var m = MatchOf( player );
		if ( m == null || m.In[player.SteamId].Done || m.State == "over" ) return null;
		Reply( player, "/race reset puts your car back, /race leave ends your race." );
		return false;
	}

	// racers own nothing
	public override bool? CanDropDeathBag( RustPlayer player ) => MatchOf( player ) != null ? false : null;
	public override bool? CanCraft( RustPlayer player, ItemDefinition item, int amount ) => MatchOf( player ) != null ? false : null;
}
