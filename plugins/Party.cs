// Party: an evening of mini-games. /party opens the Games window: open a party, or join one. Everyone votes among the mini-games of this server that
// fit how many you are, and the party plays the winner together, in a private match. Then come the points: one for each player of the party you finished
// ahead of, so a team that wins scores as many as the other has players, and twice that in the last round. Then the final ranking, and Y
// starts another evening with the same players.
// The party holds nothing of its players: between two games they are on the island with their own things, and each game puts those aside and gives them
// back itself. Who leaves the server leaves the party, which goes on with the others.
//   /party          your party: the vote or the scores; the Games window without one
//   /party join     the fullest public party, or a new one
//   /party start    who opened it: the first vote without waiting
//   /party leave
// It plays the games that give MinPlayers and MaxPlayers to ListGame and call MatchOver at the end: see "The Games window" in the guide.
// Install: copy this file into the server's data folder, plugins/Party.cs. Settings: plugins/config/Party.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class PartyConfig
{
	/// <summary>Parties at the same time.</summary>
	public int MaxMatches { get; set; } = 4;
	/// <summary>Players open parties; false: only admins.</summary>
	public bool PlayersCreate { get; set; } = true;
	public int MaxPlayers { get; set; } = 12;
	/// <summary>Rounds of an evening; who opens it can pick another number.</summary>
	public int Rounds { get; set; } = 5;
	/// <summary>Before the first vote, from the second player on.</summary>
	public int LobbySeconds { get; set; } = 60;
	public int VoteSeconds { get; set; } = 20;
	/// <summary>Between a round and the next vote.</summary>
	public int BreakSeconds { get; set; } = 8;
	/// <summary>A round longer than this stops without points: everyone is taken out of the game.</summary>
	public float RoundMinutes { get; set; } = 25f;
}

public class PartyGuest
{
	public RustPlayer P { get; set; }
	public int Points { get; set; }
	/// <summary>Command of the game they vote for, "": none yet.</summary>
	public string Vote { get; set; } = "";
}

public class PartyEvening
{
	public string Id { get; set; } = "";
	public bool Private { get; set; }
	public int Rounds { get; set; }
	/// <summary>Rounds played.</summary>
	public int Round { get; set; }
	/// <summary>In order of arrival: the first may start it.</summary>
	public List<PartyGuest> In { get; set; } = new List<PartyGuest>();
	/// <summary>Another party of the same players: the SteamIDs of those who may say yes to it.</summary>
	public List<string> Guests { get; set; } = new List<string>();
	/// <summary>"wait" (for players), "vote", "play" or "break" (the scores).</summary>
	public string State { get; set; } = "wait";
	/// <summary>End of the state (RealTime); 0: not before someone comes.</summary>
	public float Until { get; set; }
	/// <summary>Why the next vote waits.</summary>
	public string Note { get; set; } = "";
	public List<PluginGameInfo> Choices { get; set; } = new List<PluginGameInfo>();
	/// <summary>Commands of the games that did not start: not offered again.</summary>
	public List<string> Broken { get; set; } = new List<string>();
	/// <summary>The game of the round, and its match.</summary>
	public PluginGameInfo Current { get; set; }
	public string Match { get; set; } = "";
	/// <summary>The game took them in: before, they wait in its lobby.</summary>
	public bool Started { get; set; }
	/// <summary>SteamIDs of who came into that match.</summary>
	public List<string> Played { get; set; } = new List<string>();
	/// <summary>How many of the party are in a game, this one or another: the card goes away for them.</summary>
	public int Busy { get; set; }
	/// <summary>What the game said at its end, null until then.</summary>
	public Dictionary<string, int> Scores { get; set; }
}

public class Party : RustPlugin
{
	const string Accent = "#ff6ec7";
	const string Gold = "#ffd200";

	public override string Description => /*lang*/ "An evening of mini-games: vote, play together, score points. /party";

	PartyConfig _config;
	readonly List<PartyEvening> _evenings = new List<PartyEvening>();
	/// <summary>Id → an evening proposed to the players of one that just ended, not open before the first yes.</summary>
	readonly Dictionary<string, PartyEvening> _again = new Dictionary<string, PartyEvening>();
	const float AgainSeconds = 25f;
	int _lastId;
	/// <summary>Seconds a game has to start: too few may be left in its lobby. The longest lobby of the games is 90.</summary>
	const float StartSeconds = 180f;
	/// <summary>RealTime of the last call for players.</summary>
	float _saidAt = -1000f;

	public override string TileNote( RustPlayer player )
	{
		var count = 0;
		foreach ( var e in _evenings ) count += e.In.Count;
		return count > 0 ? Lang.Msg( "{0} in a party", count ) : "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<PartyConfig>();
		_config.MaxPlayers = Math.Max( 2, _config.MaxPlayers );
		_config.Rounds = Math.Clamp( _config.Rounds, 1, 10 );
		AddCommand( "party", OnCommand, /*lang*/ "An evening of mini-games", false, "join | start | leave" );
		AddTile( new PluginTile { Label = /*lang*/ "Party", Command = "/party", Icon = "celebration", Category = "Play", Description = /*lang*/ "An evening of mini-games, with friends" } );
		ListGame( new PluginGameInfo
		{
			Title = /*lang*/ "Party", Command = "party", Icon = "celebration", Color = Accent, Description = /*lang*/ "An evening of mini-games: vote for each round, play it together, score a point for each player you beat, two in the last round. You lose nothing.",
			PlayersCreate = _config.PlayersCreate, MaxMatches = _config.MaxMatches,
			Fields = new List<PluginMenuField> { new PluginMenuField { Id = "rounds", Label = /*lang*/ "Rounds", Type = "slider", Min = 1f, Max = 10f, Value = _config.Rounds.ToString() } },
		} );
		Every( 1f, Tick );
	}

	PartyEvening EveningOf( RustPlayer p )
	{
		foreach ( var e in _evenings ) if ( GuestOf( e, p ) != null ) return e;
		return null;
	}

	PartyGuest GuestOf( PartyEvening e, RustPlayer p )
	{
		foreach ( var g in e.In ) if ( g.P == p ) return g;
		return null;
	}

	/// <summary>They are in the match of the round, or wait for its start.</summary>
	bool InRound( PartyEvening e, RustPlayer p )
	{
		var match = MatchIn( e.Current.Command, p );
		return match != null && match.Id == e.Match;
	}

	bool Busy( PartyEvening e, RustPlayer p ) => Playing( p ) != "" || (e.State == "play" && InRound( e, p ));

	string Short( string name ) => (name.Length > 16 ? name.Substring( 0, 16 ) : name).Replace( "|", " " );
	/// <summary>The round under way or voted for is the last one: its points count double, so nobody has won before it.</summary>
	bool LastRound( PartyEvening e ) => e.Rounds > 1 && e.Round == e.Rounds - 1;
	string Points( int points ) => points == 1 ? /*lang*/ "1 point" : Lang.Msg( "{0} points", points );

	// ------------------------------------------------------------------ the Games window

	public override List<PluginMatch> Matches( RustPlayer player )
	{
		var list = new List<PluginMatch>();
		foreach ( var e in _evenings )
			list.Add( new PluginMatch { Id = e.Id, Mode = e.Rounds == 1 ? /*lang*/ "1 round" : Lang.Msg( "{0} rounds", e.Rounds ), State = e.State == "wait" ? /*lang*/ "waiting for players" : e.State == "play" ? Lang.Msg( "round {0}, {1}", e.Round + 1, Lang.Phrase( e.Current.Title ) ) : Lang.Msg( "{0} played", e.Round ),
				Players = e.In.Count, MaxPlayers = _config.MaxPlayers, Private = e.Private, Inside = GuestOf( e, player ) != null } );
		return list;
	}

	public override void OnMatchCreate( RustPlayer player, Dictionary<string, string> options, bool isPrivate )
	{
		_lastId++;
		var e = new PartyEvening { Id = _lastId.ToString(), Private = isPrivate, Rounds = _config.Rounds };
		string picked = options["rounds"];
		int rounds = 0;
		if ( int.TryParse( picked, out rounds ) ) e.Rounds = rounds;
		_evenings.Add( e );
		Join( player, e );
		ScoreMenu( e, player, false );   // alone there, they would wait without knowing how to start
		if ( !isPrivate ) Invite( player, e );
	}

	public override void OnMatchJoin( RustPlayer player, PluginMatch match )
	{
		foreach ( var e in _evenings ) if ( e.Id == match.Id ) { Join( player, e ); return; }
	}

	public override void OnMatchLeave( RustPlayer player )
	{
		var e = EveningOf( player );
		if ( e == null ) { Reply( player, /*lang*/ "You are not in a party." ); return; }
		Leave( e, player );
		Reply( player, /*lang*/ "You left the party." );
	}

	public override void OnPlayerDisconnected( RustPlayer player )
	{
		var e = EveningOf( player );
		if ( e != null ) Leave( e, player );
	}

	/// <summary>Calls for players, once a minute at most.</summary>
	void Invite( RustPlayer by, PartyEvening e )
	{
		if ( RealTime.Now - _saidAt < 60f ) return;
		_saidAt = RealTime.Now;
		var text = Lang.Msg( "<b>{0}</b> opens a <color={1}>party</color>: {2} mini-games in a row.", by.DisplayName, Accent, e.Rounds );
		Broadcast( Lang.Msg( "{0} <b>/party join</b> to come.", Lang.Phrase( text ) ) );
		foreach ( var p in Players )
			if ( p != by && !p.IsDead && Playing( p ) == "" && RoomOf( p ) == null ) Notify( p, new PluginNotice { Id = "invite", Title = /*lang*/ "Party", Text = text, Icon = "celebration", Color = Accent, Seconds = 12f, Accept = $"/games join party {e.Id}", AcceptText = /*lang*/ "Join", RefuseText = /*lang*/ "Not now" } );
	}

	void Join( RustPlayer p, PartyEvening e )
	{
		if ( EveningOf( p ) != null ) return;
		e.In.Add( new PartyGuest { P = p } );
		Changed( e );
		if ( e.State == "vote" ) VoteMenu( e, p, false );
		else Reply( p, e.State == "wait" ? /*lang*/ "You are in the party. Go on with what you were doing: the vote comes to you." : /*lang*/ "You are in the party, from the next vote on." );
	}

	/// <summary>Out of the party, not out of the game they play: it gives them their things back itself.</summary>
	void Leave( PartyEvening e, RustPlayer p )
	{
		e.In.Remove( GuestOf( e, p ) );
		RemoveHud( p, "card" );
		if ( e.In.Count == 0 ) _evenings.Remove( e );
		else Changed( e );
	}

	/// <summary>Yes to another party with the same players: the first one opens it.</summary>
	void Again( RustPlayer p, string id )
	{
		if ( EveningOf( p ) != null ) { Reply( p, /*lang*/ "You are already in a party." ); return; }   // or it would open with nobody in it
		if ( !_again.ContainsKey( id ) || !_again[id].Guests.Contains( p.SteamId ) ) { Reply( p, /*lang*/ "Too late for that one. <b>/party</b> opens a new party." ); return; }
		var e = _again[id];
		var open = _evenings.Contains( e );
		if ( open ? e.In.Count >= _config.MaxPlayers : _evenings.Count >= _config.MaxMatches ) { Reply( p, open ? /*lang*/ "That party is full." : /*lang*/ "Too many parties are running." ); return; }
		if ( !open ) _evenings.Add( e );
		Join( p, e );
	}

	/// <summary>Someone came or left: from 2 players on, the first vote is on its way.</summary>
	void Changed( PartyEvening e )
	{
		e.Note = "";   // it spoke of who was there before: Next writes it again if it still holds
		if ( e.State == "wait" && e.In.Count < 2 ) e.Until = 0f;
		else if ( e.State == "wait" && e.Until == 0f ) e.Until = RealTime.Now + (e.Guests.Count > 0 ? AgainSeconds : _config.LobbySeconds);
		if ( e.State == "wait" && e.Guests.Count > 0 && e.In.Count >= e.Guests.Count ) e.Until = RealTime.Now + 5f;   // everyone came back
		Show( e );
		foreach ( var g in e.In ) ScoreMenu( e, g.P, true );
	}

	// ------------------------------------------------------------------ commands

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var e = EveningOf( p );
		var what = cmd.Arg( 0 );
		if ( what == "leave" ) OnMatchLeave( p );
		else if ( what == "again" ) Again( p, cmd.Arg( 1 ) );
		else if ( e == null && what == "join" ) PlayGame( p );
		else if ( e == null ) ShowGames( p );
		else if ( what == "vote" ) Ballot( e, p, cmd.Arg( 1 ) );
		else if ( what == "start" && e.State == "wait" )
		{
			if ( e.In[0].P != p ) { Reply( p, Lang.Msg( "{0} opened this party, and starts it.", e.In[0].P.DisplayName ) ); return; }
			if ( e.In.Count == 1 && Refusal( p ) != "" ) { Reply( p, Refusal( p ) ); return; }
			Next( e );
			if ( e.State == "wait" ) ScoreMenu( e, p, false );   // it says why
		}
		else if ( e.State == "vote" ) VoteMenu( e, p, false );
		else ScoreMenu( e, p, false );
	}

	void Ballot( PartyEvening e, RustPlayer p, string command )
	{
		if ( e.State != "vote" ) { Reply( p, /*lang*/ "No vote now." ); return; }
		foreach ( var game in e.Choices ) if ( game.Command == command ) GuestOf( e, p ).Vote = command;
		var missing = 0;
		foreach ( var g in e.In )
		{
			if ( g.Vote == "" && Refusal( g.P ) == "" ) missing++;
			VoteMenu( e, g.P, true );
		}
		if ( missing == 0 ) e.Until = Math.Min( e.Until, RealTime.Now + 2f );
	}

	// ------------------------------------------------------------------ the evening

	void Tick()
	{
		foreach ( var e in new List<PartyEvening>( _evenings ) )
		{
			var busy = 0;
			foreach ( var g in e.In ) if ( Busy( e, g.P ) ) busy++;
			if ( busy != e.Busy ) { e.Busy = busy; Show( e ); }
			if ( e.State == "play" ) Watch( e );
			else if ( e.Until == 0f || RealTime.Now < e.Until ) continue;
			else if ( e.State == "vote" ) Begin( e );
			else Next( e );
		}
	}

	/// <summary>Why this player could not be brought into a game now; "" when they could.</summary>
	string Refusal( RustPlayer p )
	{
		var why = CannotPlay( p );
		if ( why != "" ) return why;
		var blocked = CallPlugin( "RaidBlock", "blocked", p.SteamId );
		return blocked == null || blocked == "" || blocked == "0" ? "" : /*lang*/ "Not during a raid.";
	}

	List<RustPlayer> Ready( PartyEvening e )
	{
		var ready = new List<RustPlayer>();
		foreach ( var g in e.In ) if ( Refusal( g.P ) == "" ) ready.Add( g.P );
		return ready;
	}

	/// <summary>The games that all of these may play, and that take this many; not the one just played when there are enough others.</summary>
	List<PluginGameInfo> Fit( PartyEvening e, List<RustPlayer> ready )
	{
		var fit = new List<PluginGameInfo>();
		if ( ready.Count == 0 ) return fit;
		foreach ( var game in OtherGames( ready[0] ) )
		{
			if ( game.MinPlayers <= 0 || ready.Count < game.MinPlayers || ready.Count > game.MaxPlayers || e.Broken.Contains( game.Command ) ) continue;
			var all = true;
			foreach ( var p in ready ) if ( !OtherGames( p ).Contains( game ) ) all = false;
			if ( all ) fit.Add( game );
		}
		if ( fit.Count > 2 ) fit.Remove( e.Current );
		return fit;
	}

	/// <summary>The next vote, or the final ranking after the last round. Without a game for those who can play now: later.</summary>
	void Next( PartyEvening e )
	{
		if ( e.Round >= e.Rounds ) { End( e, "" ); return; }
		var ready = Ready( e );
		e.Choices = Fit( e, ready );
		e.Note = "";
		if ( e.Choices.Count == 0 )
		{
			var none = e.In.Count == 1 ? /*lang*/ "No mini-game of this server is played alone" : Lang.Msg( "No mini-game of this server fits {0} players", e.In.Count );
			if ( e.State != "wait" && ready.Count == e.In.Count ) { End( e, none ); return; }
			var busy = new List<string>();
			foreach ( var g in e.In ) if ( !ready.Contains( g.P ) ) busy.Add( Short( g.P.DisplayName ) );
			e.Note = busy.Count > 0 ? Lang.Msg( "Waiting for {0}", string.Join( ", ", busy ) ) : none;
			e.Until = e.State == "wait" && e.In.Count < 2 ? 0f : RealTime.Now + 10f;
			Show( e );
			return;
		}
		e.State = "vote";
		var one = e.Choices.Count == 1;   // nothing to choose: no window, no wait
		e.Until = RealTime.Now + (one ? 3f : _config.VoteSeconds);
		foreach ( var g in e.In )
		{
			g.Vote = "";
			if ( !one && ready.Contains( g.P ) ) VoteMenu( e, g.P, false );   // no window in the face of who fights
		}
		Show( e );
	}

	int Votes( PartyEvening e, string command )
	{
		var votes = 0;
		foreach ( var g in e.In ) if ( g.Vote == command ) votes++;
		return votes;
	}

	/// <summary>The vote is over: the party plays the winner, one of the first at random when they are level.</summary>
	void Begin( PartyEvening e )
	{
		foreach ( var g in e.In ) CloseMenu( g.P );   // first: the game may open its own window
		e.State = "break";
		var players = Ready( e );
		var best = new List<PluginGameInfo>();
		var most = 0;
		foreach ( var game in Fit( e, players ) )
		{
			var votes = Votes( e, game.Command );
			if ( votes > most ) best.Clear();
			most = Math.Max( most, votes );
			if ( votes == most ) best.Add( game );
		}
		if ( best.Count == 0 ) { Next( e ); return; }   // fewer of them can play than when the vote began
		e.Current = best[Game.Random.Int( 0, best.Count - 1 )];
		// the others too: the game tells each one why not, and lets them join as long as it is open
		foreach ( var g in e.In ) if ( !players.Contains( g.P ) ) players.Add( g.P );
		e.Scores = null;
		e.Played.Clear();
		e.Match = PlayTogether( e.Current.Command, players );
		if ( e.Match == "" )
		{
			e.Broken.Add( e.Current.Command );
			foreach ( var g in e.In ) Reply( g.P, Lang.Msg( "{0} could not start here: vote for another one.", Lang.Phrase( e.Current.Title ) ) );
			Next( e );
			return;
		}
		e.State = "play";
		e.Started = false;
		e.Until = RealTime.Now + StartSeconds;
		// its lobby waits 90 seconds for others, and the party is all there
		if ( e.Current.Command == "race" ) foreach ( var p in players ) if ( InRound( e, p ) ) { RunCommand( p, "/race start" ); break; }
		foreach ( var g in e.In )
		{
			var notice = new PluginNotice { Id = "party", Title = LastRound( e ) ? Lang.Msg( "Last round: {0}", Lang.Phrase( e.Current.Title ) ) : Lang.Msg( "Round {0} of {1}: {2}", e.Round + 1, e.Rounds, Lang.Phrase( e.Current.Title ) ), Text = LastRound( e ) ? /*lang*/ "Points count double" : e.Choices.Count == 1 ? /*lang*/ "The only game here for this many players" : most == 0 ? /*lang*/ "Nobody voted: drawn at random" : most == 1 ? /*lang*/ "1 vote" : Lang.Msg( "{0} votes", most ), Icon = e.Current.Icon, Color = Accent, Seconds = 6f, Sound = "plugin_gong" };
			if ( !InRound( e, g.P ) )
			{
				notice.Text = /*lang*/ "You could not come in. It may still be open:";
				notice.Seconds = 30f;
				notice.Accept = $"/games join {e.Current.Command} {e.Match}";
				notice.AcceptText = /*lang*/ "Join";
				notice.RefuseText = /*lang*/ "Skip it";
			}
			Notify( g.P, notice );
		}
		Show( e );
		Watch( e );
	}

	/// <summary>During a round: until everyone is out of the match. Some games never end by themselves (the arena starts over): they are taken out.</summary>
	void Watch( PartyEvening e )
	{
		var inside = new List<RustPlayer>();
		foreach ( var g in e.In ) if ( InRound( e, g.P ) ) inside.Add( g.P );
		foreach ( var p in inside ) if ( !e.Played.Contains( p.SteamId ) ) e.Played.Add( p.SteamId );
		if ( inside.Count == 0 ) { Score( e ); return; }
		foreach ( var p in inside )
		{
			if ( e.Started || Playing( p ) == "" ) continue;
			e.Started = true;
			e.Until = RealTime.Now + _config.RoundMinutes * 60f;
		}
		if ( RealTime.Now < e.Until ) return;
		foreach ( var p in inside ) RunCommand( p, $"/games leave {e.Current.Command}" );
	}

	public override void OnMatchOver( string game, string id, Dictionary<string, int> scores )
	{
		foreach ( var e in _evenings )
		{
			if ( e.State != "play" || e.Current.Command != game || e.Match != id || e.Scores != null ) continue;
			e.Scores = scores;
			e.Until = RealTime.Now + 9f;   // the games take their players home after 7 or 8, with their own last words
		}
	}

	/// <summary>How many of the party they finished ahead of. Who left before the end is behind everyone.</summary>
	int Beaten( PartyEvening e, string id )
	{
		if ( e.Scores == null || !e.Scores.ContainsKey( id ) ) return 0;
		var beaten = 0;
		foreach ( var other in e.Played ) if ( other != id && (!e.Scores.ContainsKey( other ) || e.Scores[other] < e.Scores[id]) ) beaten++;
		return beaten;
	}

	/// <summary>Everyone is back from the round.</summary>
	void Score( PartyEvening e )
	{
		var twice = LastRound( e );
		e.Round++;
		e.State = "break";
		e.Until = RealTime.Now + _config.BreakSeconds;
		foreach ( var g in e.In )
		{
			var points = Beaten( e, g.P.SteamId ) * (twice ? 2 : 1);
			g.Points += points;
			// the game shows its own scoreboard now: no window over it
			Notify( g.P, new PluginNotice { Id = "party", Title = Lang.Msg( "Round {0} of {1}", e.Round, e.Rounds ), Text = e.Scores == null ? Lang.Msg( "{0} ended without a winner: no points", Lang.Phrase( e.Current.Title ) ) : e.Played.Count < 2 ? /*lang*/ "No points: there was nobody to beat" : points == 0 ? /*lang*/ "No points this time" : twice ? Lang.Msg( "You score {0}, double for the last round", Lang.Phrase( Points( points ) ) ) : Lang.Msg( "You score {0}", Lang.Phrase( Points( points ) ) ),
				Icon = "celebration", Color = points > 0 ? Gold : Accent, Seconds = 8f, Sound = points > 0 ? "plugin_coin" : "" } );
		}
		Show( e );
	}

	/// <summary><paramref name="why"/>: what ends it before its last round.</summary>
	void End( PartyEvening e, string why )
	{
		_evenings.Remove( e );
		var ranked = Ranked( e );
		var top = ranked[0].Points;
		var winners = new List<string>();
		foreach ( var g in ranked ) if ( top > 0 && g.Points == top ) winners.Add( g.P.DisplayName );
		PartyEvening next = null;
		if ( why == "" && _config.PlayersCreate )
		{
			_lastId++;
			next = new PartyEvening { Id = _lastId.ToString(), Private = e.Private, Rounds = e.Rounds };
			foreach ( var g in e.In ) next.Guests.Add( g.P.SteamId );
			var id = next.Id;
			_again[id] = next;
			After( AgainSeconds, () => _again.Remove( id ) );
		}
		foreach ( var g in e.In )
		{
			Notify( g.P, new PluginNotice { Id = "party", Style = "banner", Place = "top", Title = winners.Count == 0 ? /*lang*/ "The party is over" : winners.Count > 1 ? /*lang*/ "The party ends in a draw" : Lang.Msg( "{0} wins the party", winners[0] ), Text = winners.Count > 1 ? string.Join( ", ", winners ) : winners.Count == 1 && why == "" ? Points( top ) : why,
				Icon = "emoji_events", Color = Gold, Seconds = 8f, Sound = g.Points == top && top > 0 ? "plugin_win" : "plugin_lose" } );
			// on the HUD, not in a window: an open window keeps every tool and weapon from working
			if ( Busy( e, g.P ) ) RemoveHud( g.P, "card" );
			else SetHud( g.P, "card", new PluginHudBlock { X = 100, Y = 50, Look = "card", Color = Gold, Text = /*lang*/ "<b>Party</b>  Final ranking", Rows = Rows( e, g.P ), Countdown = AgainSeconds } );
			if ( next != null ) Notify( g.P, new PluginNotice { Id = "again", Title = /*lang*/ "Another party?", Text = e.Rounds == 1 ? /*lang*/ "1 round" : Lang.Msg( "{0} rounds", e.Rounds ), Icon = "replay", Color = Accent, Seconds = AgainSeconds, Accept = $"/party again {next.Id}", AcceptText = /*lang*/ "Play again", RefuseText = /*lang*/ "Enough" } );
		}
	}

	// ------------------------------------------------------------------ windows and card

	/// <summary>The most points first, in order of arrival when they are level.</summary>
	List<PartyGuest> Ranked( PartyEvening e )
	{
		var left = new List<PartyGuest>( e.In );
		var ranked = new List<PartyGuest>();
		while ( left.Count > 0 )
		{
			var best = left[0];
			foreach ( var g in left ) if ( g.Points > best.Points ) best = g;
			left.Remove( best );
			ranked.Add( best );
		}
		return ranked;
	}

	/// <summary>Their place: the same for those who are level.</summary>
	int PlaceOf( PartyEvening e, PartyGuest guest )
	{
		var place = 1;
		foreach ( var g in e.In ) if ( g.Points > guest.Points ) place++;
		return place;
	}

	void AddRanks( PluginMenu menu, PartyEvening e, RustPlayer p )
	{
		foreach ( var g in Ranked( e ) )
		{
			var place = PlaceOf( e, g );
			menu.Buttons.Add( new PluginMenuButton { Label = $"{place}. {g.P.DisplayName}", Note = Points( g.Points ), Icon = place == 1 && g.Points > 0 ? "emoji_events" : "person", Color = place == 1 && g.Points > 0 ? Gold : "", Selected = g.P == p } );
		}
	}

	void VoteMenu( PartyEvening e, RustPlayer p, bool refresh )
	{
		var menu = new PluginMenu { Title = LastRound( e ) ? /*lang*/ "Last round, points count double: your vote" : Lang.Msg( "Round {0} of {1}: your vote", e.Round + 1, e.Rounds ), Icon = "how_to_vote", Color = Accent, Wide = true, Grid = true, KeepOpen = true, Refresh = refresh,
			Footer = Lang.Msg( "{0} seconds left, less once everyone has voted.", (int)Math.Max( 1f, e.Until - RealTime.Now ) ) };
		foreach ( var g in Ranked( e ) ) menu.Text += (menu.Text == "" ? "" : "   ") + PlaceOf( e, g ) + ". " + Short( g.P.DisplayName ) + $" <b>{g.Points}</b>";
		foreach ( var game in e.Choices )
		{
			var votes = Votes( e, game.Command );
			menu.Buttons.Add( new PluginMenuButton { Label = Lang.Msg( "<b>{0}</b>", Lang.Phrase( game.Title ) ), Icon = game.Icon, Color = game.Color, Tooltip = game.Description, Note = votes == 0 ? "" : votes == 1 ? /*lang*/ "1 vote" : Lang.Msg( "{0} votes", votes ),
				Bar = votes / (float)e.In.Count, Selected = GuestOf( e, p ).Vote == game.Command, Command = $"/party vote {game.Command}" } );
		}
		ShowMenu( p, menu );
	}

	/// <summary><paramref name="refresh"/>: only for who still looks at it.</summary>
	void ScoreMenu( PartyEvening e, RustPlayer p, bool refresh )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Party", Icon = "celebration", Color = Accent, Text = Plain( e ), Refresh = refresh };
		AddRanks( menu, e, p );
		if ( e.State == "wait" && e.In[0].P == p )
		{
			var alone = e.In.Count == 1 && e.Note == "";
			var fits = !alone || Fit( e, new List<RustPlayer> { p } ).Count > 0;
			if ( alone ) menu.Text = fits ? Lang.Msg( "{0} Invite others, or start now and play alone.", Lang.Phrase( menu.Text ) ) : Lang.Msg( "{0} Invite others: no mini-game here is played alone.", Lang.Phrase( menu.Text ) );
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Start now", Icon = "play_arrow", Color = Accent, Bottom = true, Command = "/party start", Disabled = !fits } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Invite", Icon = "person_add", Bottom = true, Command = $"/games invite party {e.Id}" } );
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Leave", Icon = "logout", Bottom = true, Command = "/party leave" } );
		ShowMenu( p, menu );
	}

	/// <summary>Where the evening is, in a few words.</summary>
	string Plain( PartyEvening e )
	{
		if ( e.State == "play" ) return Lang.Msg( "Round {0} of {1}: {2}.", e.Round + 1, e.Rounds, Lang.Phrase( e.Current.Title ) );
		if ( e.Note != "" ) return Lang.Msg( "{0}.", Lang.Phrase( e.Note ) );
		return e.State == "wait" ? Lang.Msg( "{0} rounds. Waiting for players.", e.Rounds ) : Lang.Msg( "{0} of {1} rounds played.", e.Round, e.Rounds );
	}

	/// <summary>The ranking for a card: the first 8 and the player's own line, in the party's color.</summary>
	List<string> Rows( PartyEvening e, RustPlayer p )
	{
		var rows = new List<string>();
		foreach ( var g in Ranked( e ) )
		{
			var name = $"{PlaceOf( e, g )}. {Short( g.P.DisplayName )}";
			if ( rows.Count < 8 || g.P == p ) rows.Add( $"{(g.P == p ? Lang.Msg( "<color={0}>{1}</color>", Accent, name ) : name)}|<b>{g.Points.ToString()}</b>" );
		}
		return rows;
	}

	/// <summary>The scores on the right of the screen, until a game puts its own card there.</summary>
	void Show( PartyEvening e )
	{
		var text = e.Note != "" ? e.Note : e.State == "play" ? Lang.Msg( "{0}, {1} playing", Lang.Phrase( e.Current.Title ), e.Busy ) : e.State == "vote" ? /*lang*/ "Vote: <b>{time}</b>" : e.State == "wait" ? e.Until == 0f ? /*lang*/ "Waiting for players" : /*lang*/ "First vote in <b>{time}</b>" : e.Round >= e.Rounds ? /*lang*/ "Final ranking in <b>{time}</b>" : /*lang*/ "Next vote in <b>{time}</b>";
		var round = Math.Min( e.Rounds, e.State == "break" ? e.Round : e.Round + 1 );
		foreach ( var g in e.In )
		{
			if ( Busy( e, g.P ) ) { RemoveHud( g.P, "card" ); continue; }
			SetHud( g.P, "card", new PluginHudBlock { X = 100, Y = 50, Look = "card", Color = Accent, Text = Lang.Msg( "<b>Party</b>  {0} / {1}\n{2}", round, e.Rounds, Lang.Phrase( text ) ), Rows = Rows( e, g.P ), Countdown = e.State == "play" || e.Until == 0f ? 0f : Math.Max( 1f, e.Until - RealTime.Now ) } );
		}
	}
}
