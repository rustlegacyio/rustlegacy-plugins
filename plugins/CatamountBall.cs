// CatamountBall: football in cars, Red against Blue, 1 against 1 to 4 against 4. /ball opens the Games window: join a match, watch one, or create
// yours. You are at the wheel at once. Alone, the goal challenge: as many goals as you can in 90 seconds, from your first touch of the ball, your
// best score is kept. The match starts 20 seconds after there is someone on each side.
// 3, 2, 1, GO, then push the ball into the other goal. First to 5 goals, or the best score after 5 minutes; a draw goes on until the next goal.
// The last one who touched the ball scores. After a goal everyone goes back to their side. A car on its roof or stuck for 3 seconds is put
// back on its wheels, a ball that leaves the pitch comes back to the centre. The foot of the walls is sloped: the ball rolls back to the field.
// Nobody is hurt, no car takes damage or needs fuel, and nobody gets out of their car.
// The pitch floats in the sky above the island, the same on every map. Several matches run at once: each has its own room (PluginRoom),
// that the island and the other matches never see, hear or touch.
// Your own inventory and health are put aside while you play and given back at the end, when you leave, when you disconnect and after a
// crash; you come back where you were.
// Admins: /ball stop ends the match they are in or watch, else all of them.
// Install: copy this file into the server's data folder, plugins/CatamountBall.cs. Settings: plugins/config/CatamountBall.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class CatamountBallConfig
{
	/// <summary>Matches at the same time.</summary>
	public int MaxMatches { get; set; } = 4;
	/// <summary>Players choose the settings of a match they create; false: only admins.</summary>
	public bool PlayersCreate { get; set; } = true;
	public int GoalsToWin { get; set; } = 5;
	public int MatchMinutes { get; set; } = 5;
	/// <summary>Players on each side at most, 1 to 4.</summary>
	public int TeamSize { get; set; } = 4;
	/// <summary>Practice left once there is a player on each side; 5 at most when the match is full.</summary>
	public float StartSeconds { get; set; } = 20f;
	/// <summary>After a draw the next goal wins; none in that time: it stays a draw.</summary>
	public float GoldenMinutes { get; set; } = 3f;
}

public class CatamountBallData
{
	/// <summary>SteamID → goals, own goals left out; matches won.</summary>
	public Dictionary<string, int> Goals { get; set; } = new Dictionary<string, int>();
	public Dictionary<string, int> Wins { get; set; } = new Dictionary<string, int>();
	/// <summary>SteamID → most goals in one goal challenge.</summary>
	public Dictionary<string, int> Challenge { get; set; } = new Dictionary<string, int>();
	public Dictionary<string, string> Names { get; set; } = new Dictionary<string, string>();
}

/// <summary>A cube of the pitch, in meters from its centre (z 0: the ground).</summary>
public class CatamountBallBlock
{
	public Vector3 At { get; set; }
	public float Side { get; set; }
	public float Yaw { get; set; }
	public float Pitch { get; set; }
	public string Color { get; set; } = "";
}

public class CatamountBallPlayer
{
	public RustPlayer P { get; set; }
	public string Team { get; set; } = "";
	public int Goals { get; set; }
	public Vehicle Car { get; set; }
	/// <summary>Where their car was last on the pitch, in meters from its centre.</summary>
	public Vector3 At { get; set; }
	/// <summary>RealTime of their last new car.</summary>
	public float PlacedAt { get; set; }
	/// <summary>RealTime when their car was last on its wheels and free to move.</summary>
	public float FineAt { get; set; }
}

public class CatamountBallMatch
{
	public string Id { get; set; } = "";
	public PluginRoom Room { get; set; }
	/// <summary>"practice", "kickoff" (the countdown), "play", "goal" (the pause after it) or "over".</summary>
	public string State { get; set; } = "practice";
	/// <summary>On invitation: no ranking, nothing said to the others.</summary>
	public bool Private { get; set; }
	public int GoalsToWin { get; set; }
	public int TeamSize { get; set; }
	/// <summary>Seconds of play left while the clock is stopped.</summary>
	public float Left { get; set; }
	/// <summary>A draw at the end of the time: the next goal wins.</summary>
	public bool Golden { get; set; }
	/// <summary>RealTime of the end of the practice (0: no opponent yet), of the time or of the pause.</summary>
	public float Until { get; set; }
	/// <summary>Seconds before GO.</summary>
	public int Count { get; set; }
	public Dictionary<string, CatamountBallPlayer> In { get; set; } = new Dictionary<string, CatamountBallPlayer>();
	public PluginTeam Red { get; set; }
	public PluginTeam Blue { get; set; }
	public PluginZone RedGoal { get; set; }
	public PluginZone BlueGoal { get; set; }
	/// <summary>The middle of the ground, in the world.</summary>
	public Vector3 Centre { get; set; }
	public GameObject Ball { get; set; }
	/// <summary>The ball's velocity at the last look, in meters per second.</summary>
	public Vector3 Speed { get; set; }
	/// <summary>Who touched the ball last; they may have left since.</summary>
	public string LastId { get; set; } = "";
	public string LastName { get; set; } = "";
	public string LastTeam { get; set; } = "";
	/// <summary>Practice: the last good hit, car then ball, in km/h.</summary>
	public int HitCar { get; set; }
	public int HitBall { get; set; }
	/// <summary>Practice: RealTime when the ball goes back to the centre after a goal, and when it was put in a corner; 0: no.</summary>
	public float BackAt { get; set; }
	public float CornerAt { get; set; }
	/// <summary>Goal challenge, alone in practice: RealTime of its end (0: it waits for the first touch), and the goals so far.</summary>
	public float RunEnds { get; set; }
	public int RunGoals { get; set; }
	/// <summary>The ball was put in a corner: no challenge with it, until it is back in the middle.</summary>
	public bool Loose { get; set; }
	/// <summary>What its creator chose, for the next one.</summary>
	public Dictionary<string, string> Options { get; set; }
	/// <summary>The match this one follows ("" : none): its players find each other here.</summary>
	public string Follows { get; set; } = "";
}

public class CatamountBall : RustPlugin
{
	const string Accent = "#ccff00";
	/// <summary>Followed by the team.</summary>
	const string CarName = "Ball Catamount";
	const string BallModel = "models/plugins/ball.vmdl";
	/// <summary>In meters, as modelled.</summary>
	const float BallRadius = 1f;
	/// <summary>A white cube of the engine, 1.27 m: it takes any color and size.</summary>
	const string CubeModel = "models/dev/box.vmdl";
	const float CubeSide = 1.27f;
	/// <summary>Slope at the foot of the walls: the nose of the Catamount scrapes from 11°.</summary>
	const float SlopeDegrees = 10f;
	/// <summary>Seconds on its roof or stuck before a car is put back.</summary>
	const float StuckSeconds = 3f;
	/// <summary>Places at the kick-off, in meters from the centre: the first to the ball, two on the wings, the keeper.</summary>
	static readonly float[] StartX = new float[] { 24f, 29f, 29f, 34f };
	static readonly float[] StartY = new float[] { 0f, 10f, -10f, 0f };
	const float ChallengeSeconds = 90f;
	/// <summary>Where the next ball of a challenge waits, in meters: the same ones in the same order, so that scores compare.</summary>
	static readonly float[] NextX = new float[] { 0f, 6f, 6f, 12f, 0f, 0f };
	static readonly float[] NextY = new float[] { 0f, 10f, -10f, 0f, 15f, -15f };

	public override string Description => "Football in cars, Red against Blue, 1v1 to 4v4; alone, a goal challenge against the clock. /ball";

	CatamountBallConfig _config;
	CatamountBallData _data;
	readonly List<CatamountBallMatch> _matches = new List<CatamountBallMatch>();
	int _lastId;
	/// <summary>SteamID → the card that player sees: sent again only when it changes.</summary>
	readonly Dictionary<string, string> _shown = new Dictionary<string, string>();
	/// <summary>RealTime of the last call for players.</summary>
	float _saidAt = -1000f;
	int _ticks;
	/// <summary>SteamID → the last public match they played to its end.</summary>
	readonly Dictionary<string, CatamountBallMatch> _played = new Dictionary<string, CatamountBallMatch>();

	public override string TileNote( RustPlayer player )
	{
		var playing = 0;
		foreach ( var m in _matches ) playing += m.In.Count;
		return playing > 0 ? $"{playing} playing" : "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<CatamountBallConfig>();
		_config.TeamSize = Math.Clamp( _config.TeamSize, 1, StartX.Length );
		_data = LoadData<CatamountBallData>();
		foreach ( var team in new string[] { "Red", "Blue" } )
		{
			DefineVehicle( new PluginVehicle { Name = $"{CarName} {team}", Base = "Catamount", Skin = "none", Paint = team == "Red" ? "catamount_body=#a01810" : "catamount_body=#1840a0", NoSeats = true, NoStorages = true } );
			WorldVehicles( new PluginWorldVehicle { Vehicle = $"{CarName} {team}", Count = 0 } );   // none along the roads
		}
		AddCommand( "ball", OnCommand, "Football in cars", false, "join | leave | corner | top" );
		AddTile( new PluginTile { Label = "Catamount Ball", Command = "/ball", Icon = "sports_soccer", Category = "Play", Description = "Football in cars" } );
		List();
		Every( 0.1f, Tick );   // the fastest ball stays in a goal for that long
	}

	string ColorOf( string team ) => team == "Red" ? "#ff5040" : "#40a0ff";
	string Other( string team ) => team == "Red" ? "Blue" : "Red";
	PluginTeam SideOf( CatamountBallMatch m, string team ) => team == "Red" ? m.Red : m.Blue;
	string ScoreOf( CatamountBallMatch m ) => $"{m.Red.Score} : {m.Blue.Score}";
	string Short( string name ) => (name.Length > 16 ? name.Substring( 0, 16 ) : name).Replace( "|", " " );
	int Count( Dictionary<string, int> table, string id ) => table.ContainsKey( id ) ? table[id] : 0;

	/// <summary>The match this player plays in, null: none. Out of the room by something else, they already have their own things.</summary>
	CatamountBallMatch MatchOf( RustPlayer p )
	{
		if ( p == null ) return null;
		foreach ( var m in _matches ) if ( m.In.ContainsKey( p.SteamId ) && m.Room.Has( p ) ) return m;
		return null;
	}

	/// <summary>The match whose room this player is in, to play or to watch.</summary>
	CatamountBallMatch SeenBy( RustPlayer p )
	{
		var room = RoomOf( p );
		if ( room == null ) return null;
		foreach ( var m in _matches ) if ( m.Room == room ) return m;
		return null;
	}

	List<RustPlayer> Audience( CatamountBallMatch m )
	{
		var all = m.Room.Players;
		foreach ( var p in m.Room.Watchers ) if ( !all.Contains( p ) ) all.Add( p );
		return all;
	}

	int SizeOf( CatamountBallMatch m, string team )
	{
		var n = 0;
		foreach ( var f in m.In.Values ) if ( f.Team == team ) n++;
		return n;
	}

	void Tell( CatamountBallMatch m, string title, string text, string color, float seconds, string sound )
	{
		foreach ( var p in Audience( m ) )
			Notify( p, new PluginNotice { Id = "ball", Style = "banner", Place = "top", Title = title, Text = text, Icon = "sports_soccer", Color = color, Seconds = seconds, Sound = sound } );
	}

	// ------------------------------------------------------------------ the Games window

	void List()
	{
		var fields = new List<PluginMenuField>();
		fields.Add( new PluginMenuField { Id = "size", Label = "Players on each side", Type = "slider", Min = 1f, Max = StartX.Length, Value = _config.TeamSize.ToString() } );
		fields.Add( new PluginMenuField { Id = "goals", Label = "Goals to win", Type = "slider", Min = 1f, Max = Math.Max( 10f, _config.GoalsToWin ), Value = _config.GoalsToWin.ToString() } );
		fields.Add( new PluginMenuField { Id = "minutes", Label = "Minutes", Type = "slider", Min = 1f, Max = Math.Max( 20f, _config.MatchMinutes ), Value = _config.MatchMinutes.ToString() } );
		fields.AddRange( SkyFields() );
		ListGame( new PluginGameInfo
		{
			Title = "Catamount Ball", Command = "ball", Icon = "sports_soccer", Color = Accent, Description = "Push the ball into the other goal with your car. You lose nothing, and come back where you were.",
			PlayersCreate = _config.PlayersCreate, MaxMatches = _config.MaxMatches, Fields = fields, MinPlayers = 2, MaxPlayers = _config.TeamSize * 2,
			Pages = new List<PluginTile>
			{
				new PluginTile { Label = "Best players", Icon = "emoji_events", Command = "/ball top" },
				new PluginTile { Label = "Ball in a corner", Icon = "turn_slight_left", Command = "/ball corner", Description = "In practice: try a shot from there, the clock stopped" },
				new PluginTile { Label = "Stop", Icon = "stop", Command = "/ball stop", Description = "The match you are in or watch, else all of them", AdminOnly = true },
			},
		} );
	}

	public override List<PluginMatch> Matches( RustPlayer player )
	{
		var list = new List<PluginMatch>();
		foreach ( var m in _matches )
			list.Add( new PluginMatch { Id = m.Id, Mode = $"First to {m.GoalsToWin}", State = m.State == "practice" ? "practice" : ScoreOf( m ) + (m.Golden ? ", golden goal" : ""),
				Players = m.In.Count, MaxPlayers = m.TeamSize * 2, Closed = m.State == "over", Private = m.Private, Inside = MatchOf( player ) == m, Room = m.Room } );
		return list;
	}

	public override void OnMatchJoin( RustPlayer player, PluginMatch match )
	{
		foreach ( var m in _matches ) if ( m.Id == match.Id ) { Join( player, m ); return; }
	}

	public override void OnMatchCreate( RustPlayer player, Dictionary<string, string> options, bool isPrivate )
	{
		var why = Refusal( player );   // before a pitch is built for nobody
		if ( why != "" ) { Reply( player, why ); return; }
		_lastId++;
		var m = new CatamountBallMatch { Id = _lastId.ToString(), Private = isPrivate, Options = options, GoalsToWin = _config.GoalsToWin, TeamSize = _config.TeamSize, Left = _config.MatchMinutes * 60f };
		string size = options["size"];   // typed words: the script engine wants them for an out argument
		string goals = options["goals"];
		string minutes = options["minutes"];
		int n;
		if ( int.TryParse( size, out n ) ) m.TeamSize = n;
		if ( int.TryParse( goals, out n ) ) m.GoalsToWin = n;
		if ( int.TryParse( minutes, out n ) ) m.Left = n * 60f;
		m.Room = CreateRoom( $"Catamount Ball {m.Id}" );
		if ( m.Room == null ) { Reply( player, "Too many games are running, try again later." ); return; }
		m.Room.SetSky( options );
		_matches.Add( m );
		Build( m );
		Join( player, m );
		if ( m.In.Count == 0 ) Close( m );
		else if ( !m.Private ) Invite( player, m, $"<b>{player.DisplayName}</b> opens a <color={Accent}>Catamount Ball</color> match, football in cars." );
	}

	public override void OnMatchLeave( RustPlayer player )
	{
		var m = MatchOf( player );
		if ( m == null ) { Reply( player, "You are not playing." ); return; }
		Leave( m, player );
		Reply( player, "Back with your things." );
		CheckTeams( m );
	}

	// ------------------------------------------------------------------ commands

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "join" ) PlayGame( p );
		else if ( what == "leave" ) OnMatchLeave( p );
		else if ( what == "again" ) Again( p );
		else if ( what == "corner" ) CornerCommand( p );
		else if ( what == "top" ) Top( p );
		else if ( what == "stop" && IsAdmin( p ) ) StopCommand( p );
		else ShowGames( p );
	}

	void StopCommand( RustPlayer p )
	{
		var own = SeenBy( p );
		var stopped = false;
		foreach ( var m in _matches.ToList() )
		{
			if ( (own != null && own != m) || m.State == "over" ) continue;
			End( m, "", "An admin stopped the match" );
			stopped = true;
		}
		if ( !stopped ) Reply( p, "No match now." );
	}

	/// <summary>Practice: the ball, stopped against the wall of a corner. It rolls down by itself, and the chat says how long it took.</summary>
	void CornerCommand( RustPlayer p )
	{
		var m = MatchOf( p );
		if ( m == null || m.State != "practice" ) { Reply( p, "Only in practice." ); return; }
		CloseMenu( p );
		PutBall( m, new Vector3( 36.28f, 22.28f, 1.56f ) );
		m.CornerAt = RealTime.Now;
		m.RunEnds = 0f;
		m.Loose = true;
	}

	/// <summary>The same match once more: who says yes first opens it, the others join them.</summary>
	void Again( RustPlayer p )
	{
		if ( !_played.ContainsKey( p.SteamId ) || MatchOf( p ) != null ) { ShowGames( p ); return; }
		var last = _played[p.SteamId];
		foreach ( var m in _matches ) if ( m.Follows == last.Id && m.State != "over" && m.In.Count < m.TeamSize * 2 ) { Join( p, m ); return; }
		if ( _matches.Count >= _config.MaxMatches ) { Reply( p, "Too many matches are running, try again later." ); return; }
		OnMatchCreate( p, last.Options, false );
		var next = MatchOf( p );
		if ( next != null ) next.Follows = last.Id;
	}

	void Top( RustPlayer p )
	{
		var menu = new PluginMenu { Title = "Best scorers", Icon = "emoji_events", Color = Accent, Text = _data.Goals.Count + _data.Challenge.Count == 0 ? "No goal yet." : "" };
		Rank( menu, p, _data.Goals, 10, "Goals in matches", true );
		Rank( menu, p, _data.Challenge, 5, $"Goal challenge: alone, {ChallengeSeconds:0} seconds", false );
		menu.Buttons.Add( new PluginMenuButton { Label = "Back", Icon = "arrow_back", Command = "/ball" } );
		ShowMenu( p, menu );
	}

	void Rank( PluginMenu menu, RustPlayer p, Dictionary<string, int> table, int most, string group, bool wins )
	{
		// plain loops: the script engine does not infer LINQ lambdas over KeyValuePair
		var left = new List<string>( table.Keys );
		for ( var rank = 1; rank <= most && left.Count > 0; rank++ )
		{
			var best = First( table, left );
			left.Remove( best );
			menu.Buttons.Add( new PluginMenuButton { Group = group, Label = $"{rank}. {(_data.Names.ContainsKey( best ) ? _data.Names[best] : "Unknown")}", Description = wins ? $"Matches won: {Count( _data.Wins, best )}" : "",
				Note = table[best].ToString(), Icon = rank == 1 ? "emoji_events" : "sports_soccer", Color = rank == 1 ? "#ffd200" : "", Selected = best == p.SteamId } );
		}
	}

	/// <summary>Who has the most among these SteamIDs, one at least.</summary>
	string First( Dictionary<string, int> table, List<string> ids )
	{
		var best = ids[0];
		foreach ( var id in ids ) if ( table[id] > table[best] ) best = id;
		return best;
	}

	// ------------------------------------------------------------------ the pitch

	Vector3 InWorld( CatamountBallMatch m, Vector3 at ) => m.Centre + at * 39.37f;
	Vector3 OnPitch( CatamountBallMatch m, Vector3 world ) => (world - m.Centre) / 39.37f;

	/// <summary>The pitch, all cubes: one face of each shows, the rest is hidden behind it. 84 m by 56 between the walls, 10 m high, corners cut by
	/// 10 m, goals 15 m wide, 5 high and 5 deep: Red's past x -42, Blue's past x 42. The slopes start 4 m before the walls.</summary>
	public List<CatamountBallBlock> Blocks()
	{
		var list = new List<CatamountBallBlock>();
		// the ground in squares: the speed shows. Nearly black: the sun of the game multiplies a flat color by 3, which made lighter greens white
		for ( var i = 0; i < 6; i++ )
			for ( var j = 0; j < 3; j++ )
				list.Add( Cube( (i - 2.5f) * 16.4f, (j - 1f) * 16.4f, 0f, 16.4f, 0f, (i + j) % 2 == 0 ? "#1b300e" : "#0b1906" ) );
		foreach ( var side in new float[] { -1f, 1f } )
		{
			for ( var i = -1; i <= 1; i++ )
			{
				list.Add( Cube( i * 21.333f, side * 38.667f, 10f, 21.333f, 0f, i < 0 ? "#b05a50" : i > 0 ? "#5078b0" : "#a8a8a8" ) );
				list.Add( Slope( i * 21.333f, side * 24f, side * 90f, 21.333f ) );
			}
		}
		foreach ( var end in new float[] { -1f, 1f } )
		{
			var wall = end < 0f ? "#b05a50" : "#5078b0";
			var goal = ColorOf( end < 0f ? "Red" : "Blue" );
			list.Add( Cube( end * 54.5f, 0f, 5f, 15f, 0f, goal ) );   // its back
			for ( var i = -1; i <= 1; i++ ) list.Add( Cube( end * 44.5f, i * 5f, 10f, 5f, 0f, goal ) );   // above it
			foreach ( var side in new float[] { -1f, 1f } )
			{
				list.Add( Cube( end * 47.25f, side * 12.75f, 10f, 10.5f, 0f, wall ) );
				list.Add( Slope( end * 38f, side * 12.75f, end > 0f ? 0f : 180f, 10.5f ) );
				list.Add( Cube( end * 42f, side * 28f, 10f, 14.142f, 45f, wall ) );
				list.Add( Slope( end * 34.172f, side * 20.172f, side * (90f - end * 45f), 14.142f ) );
			}
		}
		return list;
	}

	CatamountBallBlock Cube( float x, float y, float top, float side, float yaw, string color )
	{
		return new CatamountBallBlock { At = new Vector3( x, y, top - side * 0.5f ), Side = side, Yaw = yaw, Color = color };
	}

	/// <summary>A cube whose top climbs toward <paramref name="yaw"/>, from a line on the ground with its middle at x, y.</summary>
	CatamountBallBlock Slope( float x, float y, float yaw, float side )
	{
		var turn = Rotation.From( -SlopeDegrees, yaw, 0f );   // as SpawnProp turns it
		return new CatamountBallBlock { At = new Vector3( x, y, 0f ) + turn.Forward * (side * 0.5f) - turn.Up * (side * 0.5f), Side = side, Yaw = yaw, Pitch = -SlopeDegrees, Color = "#122410" };
	}

	/// <summary>Over or through the walls, in meters from the centre.</summary>
	public bool Outside( Vector3 at )
	{
		var x = Math.Abs( at.x );
		var y = Math.Abs( at.y );
		return y > 28.5f || x > 48f || x + y > 62f || (x > 42.5f && at.z > 6f) || at.z < -1f;
	}

	void Build( CatamountBallMatch m )
	{
		// the ground, the trees and the buildings of the map are in every room: above the highest of them, the cubes go 21 m down
		var highest = 0f;
		for ( var x = -60; x <= 60; x += 15 )
		{
			for ( var y = -60; y <= 60; y += 15 )
			{
				var from = new Vector3( x, y, 0f ) * 39.37f;
				var hit = RoomTrace.RunIn( Scene.Trace.Ray( from + Vector3.Up * 60000f, from + Vector3.Down * 20000f ).WithoutTags( "player", "trigger", "animal", "ragdoll" ), m.Room.Id );
				if ( hit.Hit ) highest = Math.Max( highest, hit.EndPosition.z );
			}
		}
		m.Centre = Vector3.Up * (highest + 45f * 39.37f);
		foreach ( var b in Blocks() ) SetPropLook( m.Room.SpawnProp( CubeModel, InWorld( m, b.At ), b.Yaw, true, b.Pitch ), b.Color, b.Side / CubeSide );
		m.RedGoal = GoalZone( m, "red", -45f, "Red" );
		m.BlueGoal = GoalZone( m, "blue", 45f, "Blue" );
		var field = m.Room.AddBoxZone( "field", InWorld( m, Vector3.Up * 10f ), 110f, 75f, 25f );
		field.NoRadiation = true;
		m.Room.WatchFly = field;
		m.Room.Cameras.Add( new WatchCamera( InWorld( m, new Vector3( 0f, -36f, 24f ) ), 35f, 90f ) );
		m.Room.Cameras.Add( new WatchCamera( InWorld( m, new Vector3( -52f, 0f, 16f ) ), 18f, 0f ) );
		m.Room.Cameras.Add( new WatchCamera( InWorld( m, new Vector3( 52f, 0f, 16f ) ), 18f, 180f ) );
		m.Red = m.Room.AddTeam( "Red", ColorOf( "Red" ) );
		m.Blue = m.Room.AddTeam( "Blue", ColorOf( "Blue" ) );
		m.Ball = m.Room.SpawnBall( BallModel, InWorld( m, Vector3.Up * BallRadius ) );
	}

	/// <summary>From 1 m behind the line: the whole ball is in.</summary>
	PluginZone GoalZone( CatamountBallMatch m, string id, float x, string team )
	{
		var zone = m.Room.AddBoxZone( id, InWorld( m, new Vector3( x, 0f, 2.5f ) ), 4f, 15f, 2.6f );
		zone.Wall = ColorOf( team );
		zone.WallStyle = "grid";
		zone.WallDistance = 40f;
		return zone;
	}

	// ------------------------------------------------------------------ the ball

	void PutBall( CatamountBallMatch m, Vector3 at )
	{
		SetBall( m.Ball, InWorld( m, at ) );
		m.Speed = Vector3.Zero;
		m.LastId = "";
		m.LastName = "";
		m.LastTeam = "";
		m.BackAt = 0f;
		m.CornerAt = 0f;
		m.Loose = false;
	}

	/// <summary>Ten times a second, on the server, which moves the ball.</summary>
	void WatchBall( CatamountBallMatch m )
	{
		var at = OnPitch( m, m.Ball.WorldPosition );
		var speed = BallVelocity( m.Ball );
		Touch( m, speed );
		m.Speed = speed;
		if ( Outside( at ) ) { PutBall( m, Vector3.Up * 4f ); return; }
		if ( m.State == "practice" ) { Practice( m, at ); return; }
		if ( m.State != "play" ) return;
		if ( m.RedGoal.Contains( m.Ball.WorldPosition ) ) Goal( m, "Blue" );
		else if ( m.BlueGoal.Contains( m.Ball.WorldPosition ) ) Goal( m, "Red" );
	}

	/// <summary>The ball does not say who pushed it: it was the nearest car, if it is against the ball, or near enough to have been when the ball's
	/// speed jumped. shortcut: a ball that comes off a wall beside a car counts as touched by it, until the game tells plugins what hit a ball.</summary>
	void Touch( CatamountBallMatch m, Vector3 speed )
	{
		var jump = (speed - m.Speed + Vector3.Up * 0.98f).Length;   // 0.98: what gravity took since the last look
		CatamountBallPlayer by = null;
		var nearest = 0f;
		foreach ( var f in m.In.Values )
		{
			if ( f.Car == null || !f.Car.IsValid() || f.P.DrivingVehicle != f.Car ) continue;
			var gap = Gap( f.Car, m.Ball.WorldPosition );
			var reach = jump > 1.5f ? 0.5f + (speed.Length + f.Car.SpeedKmh / 3.6f) * 0.1f : 0.2f;
			if ( gap > reach || (by != null && gap >= nearest) ) continue;
			by = f;
			nearest = gap;
		}
		if ( by == null ) return;
		m.LastId = by.P.SteamId;
		m.LastName = by.P.DisplayName;
		m.LastTeam = by.Team;
		if ( jump < 4f ) return;
		m.HitCar = (int)(by.Car.SpeedKmh + 0.5f);
		m.HitBall = (int)(speed.Length * 3.6f + 0.5f);
	}

	/// <summary>Meters between the ball and the body of a Catamount: 2.3 m wide, 5.4 long, from 0.2 to 1.5 high.</summary>
	float Gap( Vehicle car, Vector3 ball )
	{
		var way = (ball - car.WorldPosition) / 39.37f;
		var turn = car.WorldRotation;
		var x = way.Dot( turn.Forward );
		var y = way.Dot( turn.Left );
		var z = way.Dot( turn.Up );
		return new Vector3( x - Math.Clamp( x, -2.64f, 2.77f ), y - Math.Clamp( y, -1.15f, 1.15f ), z - Math.Clamp( z, 0.2f, 1.55f ) ).Length - BallRadius;
	}

	void Practice( CatamountBallMatch m, Vector3 at )
	{
		if ( m.CornerAt > 0f && at.x + at.y < 54.3f )   // off the slope
		{
			foreach ( var f in m.In.Values ) Reply( f.P, $"The ball rolled out of the corner in {RealTime.Now - m.CornerAt:0.0} s." );
			m.CornerAt = 0f;
		}
		var running = m.RunEnds > 0f;
		if ( m.BackAt > 0f )
		{
			var next = running ? m.RunGoals % NextX.Length : 0;
			if ( RealTime.Now >= m.BackAt ) PutBall( m, new Vector3( NextX[next], NextY[next], BallRadius ) );
			return;
		}
		if ( !running && !m.Loose && m.In.Count == 1 && m.LastId != "" )
		{
			m.RunGoals = 0;
			m.RunEnds = RealTime.Now + ChallengeSeconds;
			running = true;
			Tell( m, "GO", $"As many goals as you can in {ChallengeSeconds:0} seconds", "#5be16b", 2f, "plugin_whistle" );
		}
		var red = m.RedGoal.Contains( m.Ball.WorldPosition );
		if ( !red && !m.BlueGoal.Contains( m.Ball.WorldPosition ) ) return;
		m.BackAt = RealTime.Now + (running ? 1f : 2f);
		if ( !running ) { Tell( m, "Goal", m.LastName, Accent, 2f, "plugin_cheer" ); return; }
		var own = SizeOf( m, red ? "Red" : "Blue" ) > 0;
		if ( !own ) m.RunGoals++;
		Tell( m, own ? "Your own goal" : m.RunGoals == 1 ? "1 goal" : $"{m.RunGoals} goals", own ? "It does not count" : "", own ? "#ff9030" : Accent, 1.5f, own ? "plugin_lose" : "plugin_cheer" );
	}

	/// <summary>Once a second while a challenge runs.</summary>
	void WatchRun( CatamountBallMatch m )
	{
		var left = m.RunEnds - RealTime.Now;
		if ( left > 9f && left <= 10f ) Tell( m, "10 seconds", "", "#ffd200", 1.5f, "plugin_alarm" );
		if ( left > 0f ) return;
		m.RunEnds = 0f;
		m.BackAt = RealTime.Now + 4f;   // time to read; then the next touch starts another one
		foreach ( var f in m.In.Values )
		{
			var id = f.P.SteamId;
			var before = Count( _data.Challenge, id );
			var better = m.RunGoals > before;
			if ( better )
			{
				_data.Challenge[id] = m.RunGoals;
				SaveData( _data );
			}
			Tell( m, m.RunGoals == 1 ? "Time! 1 goal" : $"Time! {m.RunGoals} goals", better ? "Your new best. Hit the ball to beat it" : $"Your best: {before}. Hit the ball to try again", better ? "#ffd200" : Accent, 4f, better ? "plugin_win" : "plugin_level" );
		}
	}

	void Goal( CatamountBallMatch m, string team )
	{
		SideOf( m, team ).Score++;
		var own = m.LastTeam == Other( team );
		if ( m.LastId != "" && !own )
		{
			if ( m.In.ContainsKey( m.LastId ) ) m.In[m.LastId].Goals++;
			if ( !m.Private )
			{
				_data.Goals[m.LastId] = Count( _data.Goals, m.LastId ) + 1;
				SaveData( _data );
			}
		}
		var text = m.LastId == "" ? "" : own ? $"Own goal by {m.LastName}" : $"Scored by {m.LastName}";
		if ( m.Golden || SideOf( m, team ).Score >= m.GoalsToWin ) { End( m, team, text ); return; }
		m.Left = Math.Max( 1f, m.Until - RealTime.Now );
		m.State = "goal";
		m.Until = RealTime.Now + 4f;
		Tell( m, $"Goal for {team}, {ScoreOf( m )}", text, ColorOf( team ), 4f, "plugin_cheer" );
	}

	// ------------------------------------------------------------------ the cars

	/// <summary>The countdown holds the cars with empty tanks. Where no car needs fuel, the wheel is refused until GO instead.</summary>
	bool NeedsGo() => GetSetting( "rl_vehicle_fuel" ) < 0.5f;

	/// <summary>Red is on the side of x below 0.</summary>
	Vector3 Start( string team, int place )
	{
		return new Vector3( StartX[place % StartX.Length], StartY[place % StartY.Length], 0f ) * (team == "Red" ? -1f : 1f);
	}

	/// <summary>On the flat ground, the nearest spot to this one without a car or the ball.</summary>
	Vector3 Free( CatamountBallMatch m, Vector3 near )
	{
		var ball = OnPitch( m, m.Ball.WorldPosition ).WithZ( 0f );
		var at = near;
		for ( var i = 0; i < 17; i++ )
		{
			at = i == 0 ? near : near + Rotation.FromYaw( i * 45f ).Forward * (i < 9 ? 7f : 14f);
			at = new Vector3( Math.Clamp( at.x, -34f, 34f ), Math.Clamp( at.y, -19f, 19f ), 0f );
			var taken = at.Distance( ball ) < 5f;
			foreach ( var f in m.In.Values )
				if ( f.Car != null && f.Car.IsValid() && at.Distance( OnPitch( m, f.Car.WorldPosition ).WithZ( 0f ) ) < 6f ) taken = true;
			if ( !taken ) break;
		}
		return at;
	}

	/// <summary>A new car near where the last one was, facing the ball, and its driver by the door. The driver's machine moves the car: the server
	/// can only make another one.</summary>
	void Place( CatamountBallMatch m, CatamountBallPlayer f )
	{
		f.PlacedAt = RealTime.Now;
		f.FineAt = RealTime.Now;
		RemoveCar( f );
		f.At = Free( m, f.At );
		var yaw = Rotation.LookAt( (OnPitch( m, m.Ball.WorldPosition ) - f.At).WithZ( 0f ) ).Yaw();
		f.Car = m.Room.SpawnVehicle( $"{CarName} {f.Team}", InWorld( m, f.At ) + Vector3.Up * 40f, yaw, 0 );
		if ( f.Car != null && m.State != "kickoff" ) f.Car.FreeFuel = true;
		f.P.Teleport( InWorld( m, f.At ) + Rotation.FromYaw( yaw ).Left * 90f + Vector3.Up * 10f );
		LookAt( f.P, InWorld( m, f.At ) + Vector3.Up * 40f );
	}

	void RemoveCar( CatamountBallPlayer f )
	{
		var car = f.Car;
		f.Car = null;
		if ( car != null ) RemoveVehicle( car );
	}

	/// <summary>Ten times a second: at the wheel, on the pitch and on its wheels, else in a new one.</summary>
	void WatchCar( CatamountBallMatch m, CatamountBallPlayer f )
	{
		var now = RealTime.Now;
		if ( f.P.DrivingVehicle == null || f.Car == null || !f.Car.IsValid() )
		{
			if ( m.State == "kickoff" && NeedsGo() ) return;
			if ( now - f.PlacedAt > 5f ) Place( m, f );   // they fell or died: not near their car
			else if ( now - f.PlacedAt > 0.6f && _ticks % 3 == 0 ) SeatPlayer( f.P, f.Car );
			f.FineAt = now;
			return;
		}
		var at = OnPitch( m, f.Car.WorldPosition );
		if ( Math.Abs( at.x ) > 50f || Math.Abs( at.y ) > 30f || at.z < -2f || at.z > 14f ) { Place( m, f ); return; }
		f.At = at;
		var stuck = f.Car.Tipped || (Math.Abs( f.Car.Throttle ) > 0.5f && f.Car.SpeedKmh < 4f);
		if ( !stuck || m.State == "kickoff" ) f.FineAt = now;
		else if ( now - f.FineAt >= StuckSeconds ) Place( m, f );
	}

	// ------------------------------------------------------------------ the match

	/// <summary>Ten times a second: the cars and the ball. Every second: the clock, the cards.</summary>
	void Tick()
	{
		_ticks++;
		foreach ( var m in _matches.ToList() )
		{
			foreach ( var f in new List<CatamountBallPlayer>( m.In.Values ) )
			{
				if ( m.Room.Has( f.P ) ) continue;
				TakeOut( m, f.P );   // taken out of the room by something else
				CheckTeams( m );
			}
			if ( !_matches.Contains( m ) ) continue;
			foreach ( var f in m.In.Values ) if ( !f.P.IsDead ) WatchCar( m, f );
			WatchBall( m );
			if ( _ticks % 10 == 0 ) Second( m );
		}
		if ( _ticks % 10 != 0 ) return;
		// who stopped watching
		foreach ( var p in Players )
		{
			if ( !_shown.ContainsKey( p.SteamId ) || SeenBy( p ) != null ) continue;
			RemoveHud( p, "card" );
			_shown.Remove( p.SteamId );
		}
	}

	void Second( CatamountBallMatch m )
	{
		foreach ( var f in m.In.Values ) if ( f.P.IsDead ) Respawn( f.P );
		if ( m.RunEnds > 0f ) WatchRun( m );
		if ( m.State == "kickoff" ) CountDown( m );
		else if ( m.State == "practice" && m.Until > 0f && RealTime.Now >= m.Until ) KickOff( m );
		else if ( m.State == "goal" && RealTime.Now >= m.Until ) KickOff( m );
		else if ( m.State == "play" && RealTime.Now >= m.Until ) TimeUp( m );
		if ( m.State == "over" ) return;
		foreach ( var p in Audience( m ) ) ShowCard( m, p );
	}

	/// <summary>Everyone in a new car on their side, the ball in the middle; the engines start at GO.</summary>
	void KickOff( CatamountBallMatch m )
	{
		m.State = "kickoff";
		m.Count = 5;   // two seconds to be at the wheel, then 3, 2, 1
		PutBall( m, Vector3.Up * BallRadius );
		var red = 0;
		var blue = 0;
		foreach ( var f in m.In.Values )
		{
			RemoveCar( f );   // all of them first: the places are free
			f.At = Start( f.Team, f.Team == "Red" ? red : blue );
			if ( f.Team == "Red" ) red++;
			else blue++;
		}
		foreach ( var f in m.In.Values ) Place( m, f );
	}

	/// <summary>Once a second.</summary>
	void CountDown( CatamountBallMatch m )
	{
		m.Count--;
		if ( m.Count > 3 ) return;
		var go = m.Count == 0;
		Tell( m, go ? "GO" : m.Count.ToString(), m.Golden ? "Golden goal: the next one wins" : "", go ? "#5be16b" : "#ffd200", go ? 2f : 1.5f, go ? "plugin_whistle" : "plugin_coin" );
		if ( !go ) return;
		m.State = "play";
		m.Until = RealTime.Now + m.Left;
		foreach ( var f in m.In.Values )
		{
			f.FineAt = RealTime.Now;
			f.PlacedAt = RealTime.Now - 1f;   // who is not at the wheel yet takes this car, not a new one
			if ( f.Car != null && f.Car.IsValid() ) f.Car.FreeFuel = true;
		}
	}

	void TimeUp( CatamountBallMatch m )
	{
		if ( m.Red.Score != m.Blue.Score ) { End( m, m.Red.Score > m.Blue.Score ? "Red" : "Blue", "" ); return; }
		if ( m.Golden ) { End( m, "", "Draw" ); return; }
		m.Golden = true;
		m.Left = Math.Max( 10f, _config.GoldenMinutes * 60f );
		KickOff( m );
	}

	/// <summary>After anyone comes or goes: the match starts with someone on each side, and ends without.</summary>
	void CheckTeams( CatamountBallMatch m )
	{
		if ( m.In.Count == 0 ) { Close( m ); return; }
		if ( m.State == "over" ) return;
		var red = SizeOf( m, "Red" );
		var blue = SizeOf( m, "Blue" );
		if ( m.State != "practice" )
		{
			if ( red == 0 || blue == 0 ) End( m, red > 0 ? "Red" : "Blue", "The other side left" );
			return;
		}
		if ( m.In.Count == 1 )
		{
			m.Until = 0f;
			PutBall( m, Vector3.Up * BallRadius );   // a challenge starts from the middle
			return;
		}
		m.RunEnds = 0f;   // the match comes first
		if ( red == 0 || blue == 0 )
		{
			// their opponents left: one of those who stay changes side
			CatamountBallPlayer mover = null;
			foreach ( var f in m.In.Values ) mover = f;
			mover.Team = Other( mover.Team );
			SideOf( m, mover.Team ).Add( mover.P );
			ShowGoal( m, mover );
			Place( m, mover );
		}
		var wait = m.In.Count >= m.TeamSize * 2 ? Math.Min( 5f, _config.StartSeconds ) : _config.StartSeconds;
		if ( m.Until > 0f && m.Until <= RealTime.Now + wait ) return;
		m.Until = RealTime.Now + wait;
		Tell( m, "Red against Blue", "Kick-off in {time}", Accent, Math.Max( 1f, wait ), "plugin_start" );
	}

	/// <param name="winner">"": nobody, and <paramref name="text"/> says why.</param>
	void End( CatamountBallMatch m, string winner, string text )
	{
		m.State = "over";
		var won = winner != "";
		var title = won ? $"{winner} wins {ScoreOf( m )}" : text;
		foreach ( var p in Audience( m ) )
		{
			ShowCard( m, p );   // the last goal
			Notify( p, new PluginNotice { Id = "ball", Style = "banner", Place = "top", Title = title, Text = (won && text != "" ? text + ", back" : "Back") + " home in {time}", Icon = "emoji_events",
				Color = won ? ColorOf( winner ) : Accent, Seconds = 8f, Sound = m.In.ContainsKey( p.SteamId ) && m.In[p.SteamId].Team == winner ? "plugin_win" : "plugin_lose" } );
		}
		if ( won && !m.Private )
		{
			Broadcast( $"Catamount Ball: <color={ColorOf( winner )}><b>{winner}</b></color> wins {ScoreOf( m )}." );
			foreach ( var f in m.In.Values ) if ( f.Team == winner ) _data.Wins[f.P.SteamId] = Count( _data.Wins, f.P.SteamId ) + 1;
			SaveData( _data );
		}
		var scores = new Dictionary<string, int>();
		foreach ( var f in m.In.Values ) scores[f.P.SteamId] = f.Team == winner ? 1 : 0;
		MatchOver( m.Id, scores );
		After( 8f, () => { if ( _matches.Contains( m ) ) Finish( m, won || m.Golden ); } );
	}

	/// <param name="again">They are asked for another one: not after an admin's stop, nor in a private match (an evening of Party has its own order).</param>
	void Finish( CatamountBallMatch m, bool again )
	{
		foreach ( var f in new List<CatamountBallPlayer>( m.In.Values ) )
		{
			Leave( m, f.P );
			if ( !again || m.Private ) continue;
			_played[f.P.SteamId] = m;
			Notify( f.P, new PluginNotice { Id = "again", Title = "Catamount Ball", Text = "Play again?", Icon = "sports_soccer", Color = Accent, Seconds = 15f, Accept = "/ball again", AcceptText = "Again", RefuseText = "No" } );
		}
		Close( m );
	}

	/// <summary>The goal they shoot in, named on their screen.</summary>
	void ShowGoal( CatamountBallMatch m, CatamountBallPlayer f )
	{
		var goal = Other( f.Team );
		SetMarker( f.P, "goal", InWorld( m, new Vector3( goal == "Red" ? -44f : 44f, 0f, 7f ) ), "Score here", "sports_soccer", ColorOf( goal ) );
	}

	/// <summary>The pitch, the ball and the cars go with the room; who was watching goes back where they were.</summary>
	void Close( CatamountBallMatch m )
	{
		_matches.Remove( m );
		m.State = "over";
		m.Room.Close();
	}

	void ShowCard( CatamountBallMatch m, RustPlayer p )
	{
		CatamountBallPlayer f = null;   // null: they watch
		if ( m.In.ContainsKey( p.SteamId ) ) f = m.In[p.SteamId];
		var practice = m.State == "practice";
		var clock = m.State == "play" || (practice && m.Until > 0f);   // it runs
		var rows = new List<string> { "Player|Goals" };
		foreach ( var team in new string[] { "Red", "Blue" } )
		{
			foreach ( var x in m.In.Values )
			{
				if ( x.Team != team ) continue;
				var name = Short( x.P.DisplayName );
				if ( x == f ) name = $"<b>{name}</b>";
				rows.Add( $"<color={ColorOf( team )}>{name}</color>|{x.Goals}" );
			}
		}
		var alone = practice && m.In.Count == 1;
		if ( alone )
		{
			var runner = "";
			foreach ( var id in m.In.Keys ) runner = id;
			rows = new List<string> { "Goals|" + m.RunGoals, "Best|" + Count( _data.Challenge, runner ) };
			if ( _data.Challenge.Count > 0 )
			{
				var first = First( _data.Challenge, new List<string>( _data.Challenge.Keys ) );
				rows.Add( $"{Short( _data.Names.ContainsKey( first ) ? _data.Names[first] : "Unknown" )}|{_data.Challenge[first]}" );
			}
			if ( m.RunEnds == 0f ) rows.Add( $"Hit the ball to start|{ChallengeSeconds:0} s" );
		}
		if ( practice && m.HitBall > 0 )
		{
			rows.Add( $"Last hit: car|{m.HitCar} km/h" );
			rows.Add( $"Ball after it|{m.HitBall} km/h" );
		}
		var left = (int)m.Left;
		var ends = alone ? m.RunEnds : m.Until;
		if ( alone ) clock = m.RunEnds > 0f;
		var text = alone ? "<b>Goal challenge</b>" : practice ? "<b>Practice</b>" : $"<size=22><b><color={ColorOf( "Red" )}>{m.Red.Score}</color> : <color={ColorOf( "Blue" )}>{m.Blue.Score}</color></b></size>";
		if ( clock ) text += "   {time}";
		else if ( !practice && m.State != "over" ) text += $"   {left / 60}:{left % 60:00}";
		if ( m.Golden ) text += "  Golden goal";
		var card = m.Id + m.State + ends + text + string.Join( "\n", rows );
		if ( _shown.ContainsKey( p.SteamId ) && _shown[p.SteamId] == card ) return;
		_shown[p.SteamId] = card;
		SetHud( p, "card", new PluginHudBlock { X = 100, Y = 50, Look = "card", Color = f == null ? Accent : ColorOf( f.Team ), Text = text, Header = !alone, Rows = rows, Countdown = clock ? Math.Max( 1f, ends - RealTime.Now ) : 0f } );
	}

	// ------------------------------------------------------------------ in and out

	/// <summary>Calls for players, once a minute at most: joining and leaving in a loop must not fill the chat.</summary>
	void Invite( RustPlayer by, CatamountBallMatch m, string text )
	{
		if ( RealTime.Now - _saidAt < 60f ) return;
		_saidAt = RealTime.Now;
		Broadcast( $"{text} <b>/ball join</b> to play." );
		foreach ( var p in Players )
			if ( p != by && !p.IsDead && Playing( p ) == "" && RoomOf( p ) == null ) Notify( p, new PluginNotice { Id = "invite", Title = "Catamount Ball", Text = text, Icon = "sports_soccer", Color = Accent, Seconds = 12f, Accept = $"/games join ball {m.Id}", AcceptText = "Join", RefuseText = "Not now" } );
	}

	/// <summary>Why this player cannot come in now; "" when they can.</summary>
	string Refusal( RustPlayer p )
	{
		var why = CannotPlay( p );
		if ( why != "" ) return why;
		var blocked = CallPlugin( "RaidBlock", "blocked", p.SteamId );
		return blocked == null || blocked == "" || blocked == "0" ? "" : "Not during a raid.";
	}

	void Join( RustPlayer p, CatamountBallMatch m )
	{
		var why = Refusal( p );
		if ( why != "" ) { Reply( p, why ); return; }
		if ( !m.Room.Add( p, aside: true ) ) { Reply( p, "You cannot play now." ); return; }   // the game keeps their things and gives them back
		CloseMenu( p );
		_data.Names[p.SteamId] = p.DisplayName;
		SaveData( _data );
		var team = SizeOf( m, "Red" ) <= SizeOf( m, "Blue" ) ? "Red" : "Blue";
		var f = new CatamountBallPlayer { P = p, Team = team, At = Start( team, SizeOf( m, team ) ) };
		m.In[p.SteamId] = f;
		SideOf( m, team ).Add( p );
		SetFrozen( p, true );   // nobody walks on the pitch, not even between two cars
		SetMinimap( p, new PluginMinimap { Meters = 130f, Ground = false, Background = "#24401f", North = false, Cell = false, Vehicles = true, Monuments = false, Beds = false } );
		SetMapIcon( p, "ball", m.Ball, new PluginMapIcon { Icon = "sports_soccer", Color = "#ffffff", Size = 22f, OnMap = false } );
		ShowGoal( m, f );
		Place( m, f );
		if ( m.In.Count == 1 )
		{
			Notify( p, new PluginNotice { Id = "ball", Style = "banner", Place = "top", Title = "Goal challenge", Text = $"Push the ball into the blue goal: {ChallengeSeconds:0} seconds from your first touch", Icon = "sports_soccer", Color = Accent, Seconds = 7f, Sound = "plugin_start" } );
			Reply( p, "You are alone for now: the match starts when someone joins you." );
		}
		CheckTeams( m );
	}

	/// <summary>No more part of the match: their car and HUD go.</summary>
	void TakeOut( CatamountBallMatch m, RustPlayer p )
	{
		var f = m.In[p.SteamId];
		m.In.Remove( p.SteamId );
		RemoveCar( f );   // they get out first: the room then puts them back on foot
		SetFrozen( p, false );
		RemoveHud( p, "card" );
		_shown.Remove( p.SteamId );
		RemoveMapIcon( p, "ball" );
		RemoveMarker( p, "goal" );
		RemoveMinimap( p );
	}

	/// <summary>Out of the room, which puts them back where they were, with their own things.</summary>
	void Leave( CatamountBallMatch m, RustPlayer p )
	{
		TakeOut( m, p );   // first: the room respawns the dead, who must not get the hooks of a player here
		m.Room.Remove( p );
	}

	// ------------------------------------------------------------------ hooks

	public override void OnPlayerDisconnected( RustPlayer player )
	{
		foreach ( var m in _matches.ToList() )
		{
			if ( !m.In.ContainsKey( player.SteamId ) ) continue;
			Leave( m, player );
			CheckTeams( m );
		}
	}

	/// <summary>No /home or /tpa out of the game.</summary>
	public override string CanRunCommand( RustPlayer player, string command, string[] args ) =>
		MatchOf( player ) != null && command != "ball" && !IsAdmin( player ) ? "Leave the game first: /ball leave" : null;

	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info ) => MatchOf( victim ) != null ? false : null;

	public override void OnPlayerRespawned( RustPlayer player )
	{
		if ( MatchOf( player ) != null ) player.Inventory.Clear();
	}

	public override bool? CanDamageVehicle( Vehicle vehicle, RustLegacy.DamageInfo info ) => vehicle.Name.StartsWith( CarName ) ? false : null;

	/// <summary>Their own car only, and nobody else takes it.</summary>
	public override bool? CanEnterVehicle( RustPlayer player, Vehicle vehicle )
	{
		var m = MatchOf( player );
		if ( m == null ) return vehicle.Name.StartsWith( CarName ) ? false : null;
		return m.In[player.SteamId].Car == vehicle && (m.State != "kickoff" || !NeedsGo());
	}

	public override bool? CanExitVehicle( RustPlayer player, Vehicle vehicle )
	{
		if ( MatchOf( player ) == null ) return null;
		Reply( player, "/ball leave ends your match." );
		return false;
	}

	// players own nothing here
	public override bool? CanDropDeathBag( RustPlayer player ) => MatchOf( player ) != null ? false : null;
	public override bool? CanCraft( RustPlayer player, ItemDefinition item, int amount ) => MatchOf( player ) != null ? false : null;
}
