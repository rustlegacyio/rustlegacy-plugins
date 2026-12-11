// AnimalHunt: half of you are bears and wolves, seen from behind, the others hunt them with a rifle. /animalhunt to play.
// One life a round: who falls watches until the next one, then the two sides swap. The hunters win a round when no beast is left, the beasts
// when no hunter is left or when the time runs out.
// Several matches run at once, even in the same place: each has its own room (PluginRoom), that the island and the other matches
// never see, hear or touch. The game keeps your own inventory, health and position while you play, and gives them back however you leave.
// Admins: /animalhunt stop ends the match they are in or watch, else all of them.
// Install: copy this file into the server's data folder, plugins/AnimalHunt.cs. Settings: plugins/config/AnimalHunt.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class AnimalHuntItem
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
}

public class AnimalHuntBeast
{
	/// <summary>An animal or a zombie of the game: "Wolf", "Bear", "Boar", "Stag", "Mutant Bear", "Fast Zombie"...</summary>
	public string Creature { get; set; } = "Wolf";
	/// <summary>0: its own.</summary>
	public float Health { get; set; } = 0f;
	public float Damage { get; set; } = 0f;
	/// <summary>1: it runs like a person, 2: twice as fast.</summary>
	public float Speed { get; set; } = 1f;
}

public class AnimalHuntConfig
{
	/// <summary>Matches at the same time, with those that wait for players.</summary>
	public int MaxMatches { get; set; } = 8;
	/// <summary>Players choose the place, the rounds and their length of a match they create; false: only admins.</summary>
	public bool PlayersCreate { get; set; } = true;
	/// <summary>The match starts by itself with this many players (2 at least).</summary>
	public int MinPlayers { get; set; } = 2;
	public int MaxPlayers { get; set; } = 20;
	public float LobbySeconds { get; set; } = 30f;
	/// <summary>Meters from the middle of the field to its wall.</summary>
	public float Radius { get; set; } = 60f;
	/// <summary>Even, so that each side hunts as often as the other.</summary>
	public int Rounds { get; set; } = 4;
	public float RoundMinutes { get; set; } = 3f;
	/// <summary>Given out in turn to the players of the beasts' side.</summary>
	public List<AnimalHuntBeast> Beasts { get; set; } = new List<AnimalHuntBeast>
	{
		new AnimalHuntBeast { Creature = "Wolf", Damage = 25f, Speed = 1.2f }, new AnimalHuntBeast { Creature = "Bear", Damage = 40f, Speed = 0.95f },
	};
	/// <summary>What a hunter has, the first one in hand. The ammunition never runs out.</summary>
	public List<AnimalHuntItem> Kit { get; set; } = new List<AnimalHuntItem>
	{
		new AnimalHuntItem { Item = "Bolt Action Rifle" }, new AnimalHuntItem { Item = "Hatchet" }, new AnimalHuntItem { Item = "Small Medkit", Amount = 2 }, new AnimalHuntItem { Item = "556 Ammo", Amount = 60 },
	};
}

public class AnimalHuntPlayer
{
	public RustPlayer P { get; set; }
	/// <summary>0 or 1, for the whole match: side 0 are the beasts of the odd rounds.</summary>
	public int Side { get; set; }
	/// <summary>The beast of this round.</summary>
	public int Beast { get; set; }
	public bool Out { get; set; }
	public int Kills { get; set; }
	public int Outside { get; set; }
}

/// <summary>One match, from its first player to its scoreboard. Never saved.</summary>
public class AnimalHuntMatch
{
	public string Id { get; set; } = "";
	public bool Private { get; set; }
	public string Place { get; set; } = "Random";
	public int Rounds { get; set; }
	public float Length { get; set; }
	/// <summary>SteamIDs of those who joined, until it starts.</summary>
	public List<string> Waiting { get; set; } = new List<string>();
	/// <summary>RealTime of the start, 0: not enough players.</summary>
	public float StartsAt { get; set; }
	/// <summary>Null until it starts.</summary>
	public PluginRoom Room { get; set; }
	public PluginZone Field { get; set; }
	public Vector3 Center { get; set; }
	public PluginTeam Hunters { get; set; }
	public PluginTeam Beasts { get; set; }
	/// <summary>SteamID → who plays.</summary>
	public Dictionary<string, AnimalHuntPlayer> In { get; set; } = new Dictionary<string, AnimalHuntPlayer>();
	/// <summary>Rounds won by side 0 and by side 1.</summary>
	public List<int> Score { get; set; } = new List<int> { 0, 0 };
	/// <summary>"" (waits for players), "play" or "break" (a round is over).</summary>
	public string State { get; set; } = "";
	public int Round { get; set; }
	/// <summary>End of the state (RealTime).</summary>
	public float Until { get; set; }
	/// <summary>The hunters come from this way, the beasts from the other.</summary>
	public float Yaw { get; set; }
}

public class AnimalHunt : RustPlugin
{
	const string Accent = "#ff9a2e";
	const string OpenField = "Open field";

	public override string Description => "Bears and wolves against hunters, then the two sides swap. /animalhunt";

	AnimalHuntConfig _config;
	readonly List<AnimalHuntMatch> _matches = new List<AnimalHuntMatch>();
	int _lastId;
	/// <summary>SteamID → the card that player sees: sent again only when it changes.</summary>
	readonly Dictionary<string, string> _shown = new Dictionary<string, string>();
	/// <summary>RealTime of the last call for players.</summary>
	float _saidAt = -1000f;

	public override string TileNote( RustPlayer player )
	{
		var waiting = 0;
		var playing = 0;
		foreach ( var m in _matches ) { waiting += m.Waiting.Count; playing += m.In.Count; }
		return waiting > 0 ? $"{waiting} waiting" : playing > 0 ? $"{playing} playing" : "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<AnimalHuntConfig>();
		_config.MinPlayers = Math.Max( 2, _config.MinPlayers );
		_config.MaxPlayers = Math.Max( _config.MinPlayers, _config.MaxPlayers );
		_config.Radius = Math.Clamp( _config.Radius, 20f, 150f );
		if ( _config.Beasts.Count == 0 ) _config.Beasts.Add( new AnimalHuntBeast() );
		AddCommand( "animalhunt", OnCommand, "Animal hunt", false, "join | leave" );
		AddTile( new PluginTile { Label = "Animal Hunt", Command = "/animalhunt", Icon = "pets", Category = "Play", Description = "Be a bear or a wolf, or hunt them" } );
		List();
		Every( 1f, Tick );
	}

	/// <summary>The match this player plays in, null: none.</summary>
	AnimalHuntMatch MatchOf( RustPlayer p )
	{
		if ( p != null ) foreach ( var m in _matches ) if ( m.In.ContainsKey( p.SteamId ) ) return m;
		return null;
	}

	/// <summary>The match this player waits for, null: none.</summary>
	AnimalHuntMatch WaitingFor( RustPlayer p )
	{
		foreach ( var m in _matches ) if ( m.Waiting.Contains( p.SteamId ) ) return m;
		return null;
	}

	List<string> Places()
	{
		var list = PlaceNames;
		list.Add( OpenField );
		return list;
	}

	/// <summary>The sides swap every round.</summary>
	bool IsBeast( AnimalHuntMatch m, AnimalHuntPlayer f ) => f.Side == (m.Round + 1) % 2;

	int Left( AnimalHuntMatch m, bool beasts )
	{
		var n = 0;
		foreach ( var f in m.In.Values ) if ( IsBeast( m, f ) == beasts && !f.Out ) n++;
		return n;
	}

	int CountOf( AnimalHuntMatch m, int side )
	{
		var n = 0;
		foreach ( var f in m.In.Values ) if ( f.Side == side ) n++;
		return n;
	}

	/// <summary>Players, and those who came to watch.</summary>
	List<RustPlayer> Audience( AnimalHuntMatch m )
	{
		var list = m.Room.Players;
		foreach ( var p in m.Room.Watchers ) if ( !list.Contains( p ) ) list.Add( p );
		return list;
	}

	// ------------------------------------------------------------------ the Games window

	void List()
	{
		var fields = new List<PluginMenuField>();
		fields.Add( PlaceField( Places(), OpenField ) );
		fields.Add( new PluginMenuField { Id = "rounds", Label = "Rounds", Hint = "The sides swap after each one", Type = "slider", Min = 2f, Max = Math.Max( 10f, (float)_config.Rounds ), Step = 2f, Value = _config.Rounds.ToString() } );
		fields.Add( new PluginMenuField { Id = "minutes", Label = "Minutes a round", Type = "slider", Min = 1f, Max = Math.Max( 10f, _config.RoundMinutes ), Step = 0.5f, Value = _config.RoundMinutes.ToString() } );
		ListGame( new PluginGameInfo
		{
			Title = "Animal Hunt", Command = "animalhunt", Icon = "pets", Color = Accent, Description = $"Bears and wolves against hunters, then you swap. It starts by itself with {_config.MinPlayers} players. You lose nothing.",
			PlayersCreate = _config.PlayersCreate, MaxMatches = _config.MaxMatches, Fields = fields, MinPlayers = _config.MinPlayers, MaxPlayers = _config.MaxPlayers,
		} );
	}

	public override List<PluginMatch> Matches( RustPlayer player )
	{
		var list = new List<PluginMatch>();
		foreach ( var m in _matches )
		{
			var waits = m.State == "";
			list.Add( new PluginMatch { Id = m.Id, Place = m.Place, State = waits ? $"waiting {m.Waiting.Count} / {_config.MinPlayers}" : $"round {m.Round} / {m.Rounds}, {m.Score[0]} : {m.Score[1]}",
				Players = waits ? m.Waiting.Count : m.In.Count, MaxPlayers = _config.MaxPlayers, Closed = !waits, Private = m.Private,
				Inside = m.Waiting.Contains( player.SteamId ) || m.In.ContainsKey( player.SteamId ), Room = m.Room } );
		}
		return list;
	}

	public override void OnMatchCreate( RustPlayer player, Dictionary<string, string> options, bool isPrivate )
	{
		var why = Refusal( player );
		if ( why != "" ) { Reply( player, why ); return; }
		_lastId++;
		var m = new AnimalHuntMatch { Id = _lastId.ToString(), Private = isPrivate, Place = options["place"], Rounds = _config.Rounds, Length = _config.RoundMinutes };
		string typedRounds = options["rounds"];   // a typed word: the script engine wants it for an out argument
		int rounds;
		if ( int.TryParse( typedRounds, out rounds ) ) m.Rounds = rounds;
		string typedMinutes = options["minutes"];
		float minutes;
		if ( float.TryParse( typedMinutes, out minutes ) ) m.Length = minutes;
		_matches.Add( m );
		m.Waiting.Add( player.SteamId );
		Lobby( m );
		if ( !isPrivate ) Invite( player, m );
	}

	public override void OnMatchJoin( RustPlayer player, PluginMatch match )
	{
		var why = Refusal( player );
		if ( why != "" ) { Reply( player, why ); return; }
		foreach ( var m in _matches )
		{
			if ( m.Id != match.Id ) continue;
			m.Waiting.Add( player.SteamId );
			Lobby( m );
			return;
		}
	}

	public override void OnMatchLeave( RustPlayer player )
	{
		var waits = WaitingFor( player );
		var m = MatchOf( player );
		if ( waits != null )
		{
			Unregister( player, waits );
			if ( waits.Waiting.Count == 0 ) Close( waits );
			else Lobby( waits );
			Reply( player, "You left the match." );
		}
		else if ( m != null )
		{
			TakeOut( player, m );
			Reply( player, "Back with your things." );
			Check( m );
		}
		else Reply( player, "You are not playing." );
	}

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "join" ) PlayGame( p );
		else if ( what == "leave" ) OnMatchLeave( p );
		else if ( what == "stop" && IsAdmin( p ) ) Stop( p );
		else ShowGames( p );
	}

	void Stop( RustPlayer p )
	{
		var room = RoomOf( p );
		var here = room != null && _matches.Any( x => x.Room == room );
		var stopped = 0;
		foreach ( var m in _matches.ToList() )
		{
			if ( m.State == "" || (here && m.Room != room) ) continue;
			Finish( m );
			stopped++;
		}
		Reply( p, stopped == 0 ? "No match is running." : stopped == 1 ? "Match stopped." : $"{stopped} matches stopped." );
	}

	// ------------------------------------------------------------------ before the start

	void Unregister( RustPlayer p, AnimalHuntMatch m )
	{
		m.Waiting.Remove( p.SteamId );
		RemoveHud( p, "lobby" );
	}

	/// <summary>Who waits changed: the countdown, and what they see of it.</summary>
	void Lobby( AnimalHuntMatch m )
	{
		var enough = m.Waiting.Count >= _config.MinPlayers;
		if ( !enough ) m.StartsAt = 0f;
		else if ( m.StartsAt == 0f ) m.StartsAt = RealTime.Now + _config.LobbySeconds;
		foreach ( var p in Players )
		{
			if ( !m.Waiting.Contains( p.SteamId ) ) continue;
			SetHud( p, "lobby", new PluginHudBlock { X = 50, Y = 9, Look = "pill", Icon = "pets", IconSize = 20, Row = true, Color = Accent,
				Text = enough ? $"Animal Hunt in <b>{{time}}</b>, {m.Waiting.Count} players" : $"Animal Hunt: {m.Waiting.Count} / {_config.MinPlayers} players",
				Countdown = enough ? Math.Max( 1f, m.StartsAt - RealTime.Now ) : 0f } );
		}
	}

	/// <summary>Calls for players, once a minute at most: joining and leaving in a loop must not fill the chat.</summary>
	void Invite( RustPlayer by, AnimalHuntMatch m )
	{
		if ( RealTime.Now - _saidAt < 60f ) return;
		_saidAt = RealTime.Now;
		var text = $"<b>{by.DisplayName}</b> wants to play <color={Accent}>Animal Hunt</color>.";
		Broadcast( $"{text} <b>/animalhunt join</b> to play." );
		foreach ( var p in Players )
			if ( p != by && !p.IsDead && Playing( p ) == "" && RoomOf( p ) == null ) Notify( p, new PluginNotice { Id = "invite", Title = "Animal Hunt", Text = text, Icon = "pets", Color = Accent, Seconds = 12f, Accept = $"/games join animalhunt {m.Id}", AcceptText = "Join", RefuseText = "Not now" } );
	}

	/// <summary>Why this player cannot come in now; "" when they can.</summary>
	string Refusal( RustPlayer p )
	{
		var why = CannotPlay( p );
		if ( why != "" ) return why;
		var blocked = CallPlugin( "RaidBlock", "blocked", p.SteamId );
		return blocked == null || blocked == "" || blocked == "0" ? "" : "Not during a raid.";
	}

	// ------------------------------------------------------------------ the match

	void Start( AnimalHuntMatch m )
	{
		m.StartsAt = 0f;
		var ready = new List<RustPlayer>();
		foreach ( var p in Players.ToList() )
		{
			if ( !m.Waiting.Contains( p.SteamId ) ) continue;
			var why = Refusal( p );
			if ( why == "" ) { ready.Add( p ); continue; }
			Unregister( p, m );
			Reply( p, $"You are out of the Animal Hunt match. {why}" );
		}
		if ( ready.Count < _config.MinPlayers )
		{
			foreach ( var p in ready ) Reply( p, "Not enough players any more." );
			if ( ready.Count == 0 ) Close( m );
			else Lobby( m );   // they still wait
			return;
		}
		foreach ( var p in ready ) Unregister( p, m );
		m.Room = CreateRoom( $"Animal Hunt {m.Id}" );
		if ( m.Room == null || !PickField( m ) )
		{
			foreach ( var p in ready ) Reply( p, "No open field was found, try again." );
			Close( m );
			return;
		}
		m.Room.SetSky( null );
		m.Room.SetGrass( true );   // the beasts hide in it: the same for everyone
		m.Room.NoWear = true;
		m.Room.EndlessAmmo = true;
		m.Hunters = m.Room.AddTeam( "Hunters", "#4da6ff" );
		m.Beasts = m.Room.AddTeam( "Beasts", Accent );
		m.Field = m.Room.AddZone( "field", m.Center, _config.Radius, 150f );
		m.Field.Wall = Accent;
		m.Field.WallStyle = "grid";
		m.Field.WallDistance = 20f;
		m.Field.Solid = "both";
		m.Field.NoRadiation = true;
		m.Room.WatchFly = m.Field;
		while ( ready.Count > 0 )
		{
			var p = ready[Game.Random.Int( 0, ready.Count - 1 )];
			ready.Remove( p );
			if ( !m.Room.Add( p, aside: true ) ) { Reply( p, "You cannot play now." ); continue; }   // the game keeps their things and gives them back
			CloseMenu( p );
			m.In[p.SteamId] = new AnimalHuntPlayer { P = p, Side = m.In.Count % 2 };
		}
		StartRound( m );
		Check( m );
	}

	bool PickField( AnimalHuntMatch m )
	{
		m.Place = PickPlace( m.Place, Places() );
		var town = FindPlace( m.Place );
		if ( town != null ) { m.Center = town.Value; return true; }
		for ( var i = 0; i < 30; i++ )
		{
			var spot = m.Room.FreeSpot( RustGameManager.FindSpawnPosition( Scene ), 250f );
			if ( spot == null ) continue;
			m.Center = spot.Value;
			return true;
		}
		return false;
	}

	void StartRound( AnimalHuntMatch m )
	{
		m.Round++;
		m.State = "play";
		m.Until = RealTime.Now + m.Length * 60f;
		m.Yaw = Game.Random.Float( 0f, 360f );
		var beasts = 0;
		foreach ( var f in new List<AnimalHuntPlayer>( m.In.Values ) )
		{
			f.Out = false;
			// in turn, and another one the next time they are a beast
			if ( IsBeast( m, f ) ) { f.Beast = (beasts + (m.Round - 1) / 2) % _config.Beasts.Count; beasts++; }
			if ( f.P.IsDead ) Respawn( f.P );   // OnPlayerRespawned gives the role
			else
			{
				m.Room.Unwatch( f.P );
				SetRole( m, f );
				f.P.Teleport( Spot( m, f ) );
			}
			var beast = _config.Beasts[f.Beast].Creature.ToLower();
			Notify( f.P, new PluginNotice { Id = "hunt", Style = "banner", Place = "top", Title = IsBeast( m, f ) ? $"You are a {beast}" : "You are a hunter", Text = IsBeast( m, f ) ? "Left click to bite. Kill the hunters, or outlast them" : "Kill every beast before the time runs out", Icon = IsBeast( m, f ) ? "pets" : "my_location", Color = Accent, Seconds = 7f, Sound = "plugin_start" } );
		}
	}

	/// <summary>The two sides start across the field from each other.</summary>
	Vector3 Spot( AnimalHuntMatch m, AnimalHuntPlayer f )
	{
		var way = Rotation.FromYaw( m.Yaw + (IsBeast( m, f ) ? 180f : 0f) ).Forward;
		var spot = m.Room.FreeSpot( m.Center + way * _config.Radius * 0.7f * 39.37f, _config.Radius * 0.2f );
		if ( spot == null ) spot = m.Room.FreeSpot( m.Center, _config.Radius * 0.8f );
		return (spot == null ? m.Center : spot.Value) + Vector3.Up * 10f;
	}

	void SetRole( AnimalHuntMatch m, AnimalHuntPlayer f )
	{
		var p = f.P;
		p.Inventory.Clear();
		SetBody( p, "" );
		p.Health = p.MaxHealth;
		p.Bleeding = 0f;
		if ( IsBeast( m, f ) )
		{
			m.Beasts.Add( p );
			var beast = _config.Beasts[f.Beast];
			SetBody( p, beast.Creature, beast.Health, beast.Damage, speed: beast.Speed );
			return;
		}
		m.Hunters.Add( p );
		foreach ( var item in _config.Kit )
		{
			var gun = ItemDatabase.Find( item.Item );
			if ( gun != null && gun.IsFirearm && !gun.IsBow && gun.ClipSize > 0 ) p.Inventory.Give( gun, 1, gun.ClipSize );
			else Give( p, item.Item, item.Amount );
		}
		HoldSlot( p, 1 );
	}

	// ------------------------------------------------------------------ the clock

	void Tick()
	{
		foreach ( var m in _matches.ToList() )
		{
			if ( m.State != "" ) Play( m );
			else if ( m.StartsAt > 0f && RealTime.Now >= m.StartsAt ) Start( m );
		}
		foreach ( var p in Players.ToList() )
		{
			// who stopped watching
			if ( !_shown.ContainsKey( p.SteamId ) ) continue;
			var room = RoomOf( p );
			if ( room != null && _matches.Any( x => x.Room == room ) ) continue;
			RemoveHud( p, "card" );
			_shown.Remove( p.SteamId );
		}
	}

	/// <summary>Every second of a match that started.</summary>
	void Play( AnimalHuntMatch m )
	{
		if ( RealTime.Now >= m.Until )
		{
			if ( m.State == "play" ) EndRound( m, true );
			else if ( m.Round >= m.Rounds ) { Finish( m ); return; }
			else StartRound( m );
		}
		foreach ( var f in new List<AnimalHuntPlayer>( m.In.Values ) )
		{
			if ( !m.Room.Has( f.P ) ) { OnMatchLeave( f.P ); return; }   // something else took them out of the room
			// another plugin's teleport, asked for before the start: back to the match (3 s: a teleport takes a moment to show here)
			f.Outside = f.Out || f.P.IsDead || m.Field.Contains( f.P.WorldPosition ) ? 0 : f.Outside + 1;
			if ( f.Outside >= 3 ) { f.Outside = 0; f.P.Teleport( Spot( m, f ) ); }
		}
		foreach ( var p in Audience( m ) ) ShowCard( m, p );
	}

	void ShowCard( AnimalHuntMatch m, RustPlayer p )
	{
		var rows = new List<string> { $"Hunters|{Left( m, false )}", $"Beasts|<color={Accent}>{Left( m, true )}</color>" };
		if ( m.In.ContainsKey( p.SteamId ) )
		{
			var f = m.In[p.SteamId];
			rows.Add( $"Rounds won|{m.Score[f.Side]} : {m.Score[1 - f.Side]}" );
			rows.Add( $"My kills|{f.Kills}" );
		}
		else rows.Add( $"Rounds won|{m.Score[0]} : {m.Score[1]}" );
		var title = (m.State == "play" ? $"<b>Round {m.Round} / {m.Rounds}</b>" : m.Round < m.Rounds ? "<b>Next round</b>" : "<b>It is over</b>") + "  {time}";
		var key = $"{m.Id} {m.Round} {title} {string.Join( ";", rows )}";
		if ( _shown.ContainsKey( p.SteamId ) && _shown[p.SteamId] == key ) return;
		_shown[p.SteamId] = key;
		SetHud( p, "card", new PluginHudBlock { X = 100, Y = 50, Look = "card", Color = Accent, Text = title, Rows = rows, Countdown = Math.Max( 1f, m.Until - RealTime.Now ) } );
	}

	/// <summary>Someone fell or left: a side with nobody left has lost the round, a side without players ends the match.</summary>
	void Check( AnimalHuntMatch m )
	{
		if ( m.In.Count == 0 ) { Close( m ); return; }
		if ( CountOf( m, 0 ) == 0 || CountOf( m, 1 ) == 0 ) { Finish( m ); return; }
		if ( m.State != "play" ) return;
		if ( Left( m, true ) == 0 ) EndRound( m, false );
		else if ( Left( m, false ) == 0 ) EndRound( m, true );
	}

	void EndRound( AnimalHuntMatch m, bool beastsWin )
	{
		m.State = "break";
		m.Until = RealTime.Now + 6f;
		var winner = beastsWin ? (m.Round + 1) % 2 : m.Round % 2;
		m.Score[winner] = m.Score[winner] + 1;
		foreach ( var p in Audience( m ) )
		{
			var won = !m.In.ContainsKey( p.SteamId ) || m.In[p.SteamId].Side == winner;
			Notify( p, new PluginNotice { Id = "hunt", Style = "banner", Place = "top", Title = beastsWin ? "The beasts win the round" : "The hunters win the round", Text = !beastsWin ? "No beast is left" : Left( m, false ) == 0 ? "No hunter is left" : "They held out until the end",
				Icon = beastsWin ? "pets" : "my_location", Color = Accent, Seconds = 5f, Sound = won ? "plugin_win" : "plugin_lose" } );
		}
	}

	/// <summary>Everyone home, then the scoreboard.</summary>
	void Finish( AnimalHuntMatch m )
	{
		var left = new List<AnimalHuntPlayer>( m.In.Values );
		var all = new List<AnimalHuntPlayer>( left );
		var buttons = new List<PluginMenuButton>();
		for ( var rank = 1; rank <= 10 && left.Count > 0; rank++ )
		{
			var best = left[0];
			foreach ( var f in left ) if ( f.Kills > best.Kills ) best = f;
			left.Remove( best );
			buttons.Add( new PluginMenuButton { Label = $"{rank}. {best.P.DisplayName}", Description = best.Kills == 1 ? "1 kill" : $"{best.Kills} kills", Icon = rank == 1 ? "emoji_events" : "military_tech", Color = rank == 1 ? "#ffd200" : "" } );
		}
		var scores = new Dictionary<string, int>();
		foreach ( var f in all ) scores[f.P.SteamId] = m.Score[f.Side];
		MatchOver( m.Id, scores );
		foreach ( var f in all )
		{
			var mine = m.Score[f.Side];
			var theirs = m.Score[1 - f.Side];
			TakeOut( f.P, m );
			ShowMenu( f.P, new PluginMenu { Title = "Animal Hunt", Icon = "emoji_events", Color = Accent, Text = $"{(mine > theirs ? "Your side wins" : mine < theirs ? "Your side loses" : "A draw")}, {mine} : {theirs}.", Buttons = buttons } );
		}
		Close( m );
	}

	/// <summary>The wall goes with the room; who was watching goes back where they were.</summary>
	void Close( AnimalHuntMatch m )
	{
		_matches.Remove( m );
		if ( m.Room != null ) m.Room.Close();
	}

	/// <summary>Themselves again and out of the room, which puts them back where they were, with their things.</summary>
	void TakeOut( RustPlayer p, AnimalHuntMatch m )
	{
		m.In.Remove( p.SteamId );
		_shown.Remove( p.SteamId );
		SetBody( p, "" );
		RemoveHud( p, "card" );
		CloseNotice( p, "hunt" );
		m.Room.Remove( p );
	}

	// ------------------------------------------------------------------ hooks

	/// <summary>No /home or /tpa out of the game.</summary>
	public override string CanRunCommand( RustPlayer player, string command, string[] args ) =>
		MatchOf( player ) != null && command != "animalhunt" && !IsAdmin( player ) ? "Leave the game first: /animalhunt leave" : null;

	public override void OnPlayerDisconnected( RustPlayer player )
	{
		_shown.Remove( player.SteamId );
		if ( WaitingFor( player ) != null || MatchOf( player ) != null ) OnMatchLeave( player );
	}

	/// <summary>The player of this match behind an attack, null: nobody of it.</summary>
	AnimalHuntPlayer HunterOf( AnimalHuntMatch m, GameObject attacker )
	{
		if ( attacker == null || !attacker.IsValid() ) return null;
		var player = attacker.Components.GetInAncestorsOrSelf<RustPlayer>();
		return player != null && MatchOf( player ) == m ? m.In[player.SteamId] : null;
	}

	/// <summary>The two sides hurt each other, during a round. Falls and hunger still hurt.</summary>
	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		var m = MatchOf( victim );
		if ( m == null ) return null;
		if ( m.State != "play" ) return false;
		var by = HunterOf( m, info.Attacker );
		if ( by == null || by.P == victim ) return null;
		return by.Side != m.In[victim.SteamId].Side;
	}

	/// <summary>Out until the next round: the game makes them a watcher 2 seconds later.</summary>
	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		var m = MatchOf( player );
		if ( m == null || m.In[player.SteamId].Out ) return;
		var f = m.In[player.SteamId];
		f.Out = true;
		m.Room.Watch( player );
		var by = HunterOf( m, info.Attacker );
		var killed = by != null && by != f;
		if ( killed ) by.Kills++;
		foreach ( var p in Audience( m ) )
			Notify( p, new PluginNotice { Title = p == player ? "You are out" : killed ? $"{by.P.DisplayName} killed {player.DisplayName}" : $"{player.DisplayName} is out", Text = p == player ? "Watch the others until the next round" : "", Icon = IsBeast( m, f ) ? "pets" : "my_location", Color = Accent, Seconds = 5f } );
		After( 0f, () => { if ( _matches.Contains( m ) ) Check( m ); } );
	}

	public override Vector3? OnPlayerRespawn( RustPlayer player )
	{
		var m = MatchOf( player );
		return m == null ? null : Spot( m, m.In[player.SteamId] );
	}

	/// <summary>A new round, or a wipe of the island: who is out goes on watching.</summary>
	public override void OnPlayerRespawned( RustPlayer player )
	{
		var m = MatchOf( player );
		if ( m == null ) return;
		if ( !m.In[player.SteamId].Out ) { SetRole( m, m.In[player.SteamId] ); return; }
		player.Inventory.Clear();
		m.Room.Watch( player );
	}

	// the rifle stays in the match
	public override bool? CanDropDeathBag( RustPlayer player ) => MatchOf( player ) != null ? false : null;
	public override bool? CanDropItem( RustPlayer player, ItemDefinition item ) => MatchOf( player ) != null ? false : null;
	public override bool? CanCraft( RustPlayer player, ItemDefinition item, int amount ) => MatchOf( player ) != null ? false : null;
}
