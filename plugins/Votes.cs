// Votes: /vote opens the votes. Players can ask to skip the night, stop the rain or kick someone (a reason from the list);
// admins ask any question with 2 to 4 answers. A vote lasts 60 seconds, less once everyone online has voted: one vote each, changeable, with the question, the
// counts and the time left on a card at the right of the screen.
// Night and rain pass with more Yes than No and 5 Yes, or half of the players on a small server. A kick needs more: 5 Yes AND
// half of the players online, so that one clan cannot throw people out of a full server. Admins cannot be kicked, nor can
// someone in a raid (RaidBlock.cs). Who is kicked stays out 10 minutes, even if they left before the end of the vote.
// Install: copy this file into the server's data folder, plugins/Votes.cs. Settings: plugins/config/Votes.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class VotesConfig
{
	public int Seconds { get; set; } = 60;
	/// <summary>Yes votes that are always enough for the night and the rain; half of the players is enough too.</summary>
	public int EnoughVotes { get; set; } = 5;
	public bool NightVote { get; set; } = true;
	public bool RainVote { get; set; } = true;
	public bool KickVote { get; set; } = true;
	/// <summary>Start the night vote by itself at sunset.</summary>
	public bool AskAtSunset { get; set; } = false;
	/// <summary>Hour the day starts at when the night is skipped (6 to 17).</summary>
	public float MorningHour { get; set; } = 7f;
	/// <summary>A kick needs this many Yes, and this share of the players online.</summary>
	public int KickVotes { get; set; } = 5;
	public int KickPercent { get; set; } = 50;
	/// <summary>Players online for a kick vote to start.</summary>
	public int KickMinPlayers { get; set; } = 6;
	public int KickedMinutes { get; set; } = 10;
	/// <summary>Letters, digits and spaces only.</summary>
	public List<string> KickReasons { get; set; } = new List<string> { "Cheating", "Toxic chat", "Griefing", "Spam" };
	/// <summary>Minutes between two votes, whoever asks.</summary>
	public float BreakMinutes { get; set; } = 2f;
	/// <summary>Minutes before the same player can start another vote, then another kick vote.</summary>
	public float CooldownMinutes { get; set; } = 10f;
	public float KickCooldownMinutes { get; set; } = 30f;
	/// <summary>Minutes before the same question (or a kick of the same player) can be asked again, by anyone.</summary>
	public float SameVoteMinutes { get; set; } = 10f;
}

public class VotesPoll
{
	/// <summary>ask, night, rain or kick.</summary>
	public string Kind = "";
	public string Question = "";
	public string Icon = "how_to_vote";
	public List<string> Answers = new List<string>();
	/// <summary>SteamID → index of their answer.</summary>
	public Dictionary<string, int> Ballots = new Dictionary<string, int>();
	public float Ends;
	public string TargetId = "";
	public string TargetName = "";
	public string Reason = "";
}

public class Votes : RustPlugin
{
	const string Accent = "#ccff00";
	const string Green = "#9be15d";
	const string Red = "#ff5a4d";

	VotesConfig _config;
	/// <summary>The vote under way, or null.</summary>
	VotesPoll _poll;
	/// <summary>The cards must be sent again.</summary>
	bool _changed;
	bool _wasNight;
	/// <summary>A player's SteamID, a question... → RealTime it may start again.</summary>
	readonly Dictionary<string, float> _wait = new Dictionary<string, float>();
	/// <summary>SteamID → RealTime they may come back.</summary>
	readonly Dictionary<string, float> _kicked = new Dictionary<string, float>();

	public override string Description => "Vote to skip the night, stop the rain or kick a player. /vote";

	public override string TileNote( RustPlayer player ) => _poll != null ? "Vote now" : "";

	public override void OnLoaded()
	{
		_config = LoadConfig<VotesConfig>();
		_config.Seconds = Math.Max( 15, Math.Min( 300, _config.Seconds ) );
		_config.MorningHour = Math.Max( 6f, Math.Min( 17f, _config.MorningHour ) );
		_wasNight = IsNight();
		AddCommand( "vote", OnCommand, "Vote, or start a vote", false, "1-4 | night | rain | kick" );
		AddTile( new PluginTile { Label = "Votes", Command = "/vote", Icon = "how_to_vote", Category = "Bases and friends", Description = "Skip the night, stop the rain, kick" } );
		Every( 2f, Tick );
	}

	public override void OnPlayerConnected( RustPlayer player )
	{
		if ( _poll != null ) Card( player, Counts(), Needed() );
	}

	public override void OnPlayerDisconnected( RustPlayer player ) => _changed = true;   // their vote goes with them

	public override string CanConnect( PluginConnection c )
	{
		if ( c.IsAdmin || !_kicked.ContainsKey( c.SteamId ) ) return null;
		var left = _kicked[c.SteamId] - RealTime.Now;
		if ( left > 0f ) return $"Kicked by a vote. Come back in {(int)(left / 60f) + 1} min.";
		_kicked.Remove( c.SteamId );
		return null;
	}

	/// <summary>The sun is down from 18:00 to 6:00 on the island.</summary>
	bool IsNight() => Hour >= 18f || Hour < 6f;

	// ------------------------------------------------------------------ the vote under way

	/// <summary>Votes for each answer, of the players still there.</summary>
	List<int> Counts()
	{
		var counts = new List<int>();
		foreach ( var answer in _poll.Answers ) counts.Add( 0 );
		foreach ( var p in Players ) if ( _poll.Ballots.ContainsKey( p.SteamId ) ) counts[_poll.Ballots[p.SteamId]]++;
		return counts;
	}

	int Share( int percent ) => (PlayerCount * percent + 99) / 100;
	int KickNeeded() => Math.Max( _config.KickVotes, Share( _config.KickPercent ) );
	/// <summary>Yes votes needed; 0 for an admin's question, which decides nothing.</summary>
	int Needed()
	{
		if ( _poll.Kind == "ask" ) return 0;
		return _poll.Kind == "kick" ? KickNeeded() : Math.Max( 1, Math.Min( _config.EnoughVotes, Share( 50 ) ) );
	}

	void Start( VotesPoll poll, RustPlayer by )
	{
		if ( poll.Answers.Count == 0 )
		{
			poll.Answers.Add( "Yes" );
			poll.Answers.Add( "No" );
			if ( by != null ) poll.Ballots[by.SteamId] = 0;   // who asks wants it
		}
		poll.Ends = RealTime.Now + _config.Seconds;
		_poll = poll;
		Hurry();
		Cards();
		var asked = by != null ? $"Asked by {Plain( by.DisplayName, 32 )}" : "";
		foreach ( var p in Players )
		{
			var notice = new PluginNotice { Id = "vote", Title = poll.Question, Icon = poll.Icon, Color = Accent, Seconds = 6, Sound = "plugin_gong" };
			if ( poll.Ballots.ContainsKey( p.SteamId ) ) notice.Text = "You voted " + poll.Answers[poll.Ballots[p.SteamId]];
			else if ( poll.Answers.Count == 2 )
			{
				notice.Text = asked;
				notice.Seconds = 15;
				notice.Accept = "/vote 1";
				notice.AcceptText = poll.Answers[0];
				notice.Refuse = "/vote 2";
				notice.RefuseText = poll.Answers[1];
			}
			else notice.Text = "<b>/vote</b> to answer";
			Notify( p, notice );
		}
	}

	/// <summary>Everyone online has voted: 3 seconds to change their mind. Alone on the server, the night is skipped at once.</summary>
	void Hurry()
	{
		foreach ( var p in Players ) if ( !_poll.Ballots.ContainsKey( p.SteamId ) ) return;
		_poll.Ends = Math.Min( _poll.Ends, RealTime.Now + 3f );
	}

	void Cards()
	{
		_changed = false;
		var counts = Counts();
		var needed = Needed();
		foreach ( var p in Players ) Card( p, counts, needed );
	}

	void Card( RustPlayer p, List<int> counts, int needed )
	{
		var mine = _poll.Ballots.ContainsKey( p.SteamId ) ? _poll.Ballots[p.SteamId] : -1;
		var rows = new List<string>();
		for ( var i = 0; i < _poll.Answers.Count; i++ )
		{
			var row = $"/vote {i + 1}  {_poll.Answers[i]}";
			rows.Add( (mine == i ? $"<color={Accent}><b>{row}</b></color>" : row) + $"|<b>{counts[i]}</b>" );
		}
		if ( needed > 0 ) rows.Add( $"<color=#aaaaaa>Yes needed</color>|<color=#aaaaaa>{needed}</color>" );
		SetHud( p, "vote", new PluginHudBlock { X = 100, Y = 38, Look = "card", Row = true, Icon = _poll.Icon, IconSize = 22, Color = Accent,
			Text = "<b>" + _poll.Question + "</b>  {time}", Rows = rows, Countdown = Math.Max( 1f, _poll.Ends - RealTime.Now ) } );
	}

	void Tick()
	{
		var night = IsNight();
		if ( night && !_wasNight && _config.AskAtSunset && _config.NightVote && _poll == null && PlayerCount > 0 ) Start( NightPoll(), null );
		_wasNight = night;
		if ( _poll == null ) return;
		if ( RealTime.Now >= _poll.Ends ) Finish();
		else if ( _changed ) Cards();
	}

	void Finish()
	{
		var poll = _poll;
		var counts = Counts();
		var needed = Needed();
		var result = "";
		var passed = true;
		if ( poll.Kind == "ask" )
		{
			for ( var i = 0; i < poll.Answers.Count; i++ ) result += (i > 0 ? ", " : "") + $"{poll.Answers[i]} <b>{counts[i]}</b>";
		}
		else
		{
			passed = counts[0] > counts[1] && counts[0] >= needed;
			result = $"{(passed ? "Passed" : "Refused")}: <b>{counts[0]}</b> Yes, <b>{counts[1]}</b> No";
			if ( !passed && counts[0] > counts[1] ) result += $", {needed} Yes needed";
		}
		Stop();
		if ( passed )
		{
			var off = Apply( poll );
			if ( off != "" ) { Broadcast( $"{poll.Question} {off}" ); return; }
		}
		NotifyAll( new PluginNotice { Id = "vote", Title = poll.Question, Text = result, Icon = poll.Icon, Color = passed ? Green : Red, Seconds = 8, Sound = passed ? "plugin_win" : "plugin_lose" } );
		Broadcast( $"{poll.Question} {result}" );
	}

	void Stop()
	{
		_poll = null;
		_wait["any"] = RealTime.Now + _config.BreakMinutes * 60f;
		foreach ( var p in Players ) RemoveHud( p, "vote" );
	}

	/// <summary>Does what was voted; "" when done, else why not.</summary>
	string Apply( VotesPoll poll )
	{
		if ( poll.Kind == "night" )
		{
			if ( !IsNight() ) return "No need any more.";   // the sun rose meanwhile: never back in time
			SetHour( _config.MorningHour );
		}
		else if ( poll.Kind == "rain" )
		{
			if ( Weather == "clear" ) return "No need any more.";
			SetWeather( "clear" );
		}
		else if ( poll.Kind == "kick" )
		{
			// the raid may have started during the vote: kicking the defender would win it
			var raid = CallPlugin( "RaidBlock", "blocked", poll.TargetId );
			if ( raid != null && raid != "0" ) return "Not kicked: a raid is going on around them.";
			RustPlayer target = null;
			foreach ( var p in Players ) if ( p.SteamId == poll.TargetId ) target = p;
			if ( target != null && !Kick( target, $"Kicked by a vote: {poll.Reason}. Come back in {_config.KickedMinutes} min." ) ) return "Not kicked: they are an admin.";   // made an admin meanwhile
			_kicked[poll.TargetId] = RealTime.Now + _config.KickedMinutes * 60f;
			Puts( $"{poll.TargetName} ({poll.TargetId}) kicked by a vote: {poll.Reason}" );
		}
		return "";
	}

	// ------------------------------------------------------------------ /vote

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 ) == "day" ? "night" : cmd.Arg( 0 );
		var number = 0;
		if ( int.TryParse( what, out number ) ) Ballot( p, number - 1 );
		else if ( what == "cancel" && IsAdmin( p ) )
		{
			if ( _poll == null ) return;
			Broadcast( $"{_poll.Question} Cancelled." );
			Stop();
			CloseMenu( p );
		}
		else if ( _poll != null ) PollMenu( p );   // one at a time
		else if ( what == "ask" && IsAdmin( p ) ) AskQuestion( cmd );
		else if ( what == "night" || what == "rain" || what == "kick" )
		{
			var closed = Closed( what );
			if ( closed != "" ) Reply( p, closed + "." );
			else if ( what == "kick" ) AskKick( cmd );
			else if ( !Ready( p, what, what ) ) return;
			else Start( what == "night" ? NightPoll() : new VotesPoll { Kind = "rain", Question = "Stop the rain?", Icon = "umbrella" }, p );
		}
		else Menu( p );
	}

	VotesPoll NightPoll() => new VotesPoll { Kind = "night", Question = "Skip the night?", Icon = "wb_sunny" };

	void Ballot( RustPlayer p, int answer )
	{
		if ( _poll == null ) { Reply( p, "No vote now. <b>/vote</b> starts one." ); return; }
		if ( answer < 0 || answer >= _poll.Answers.Count ) { Reply( p, $"/vote 1 to {_poll.Answers.Count}" ); return; }
		if ( !_poll.Ballots.ContainsKey( p.SteamId ) || _poll.Ballots[p.SteamId] != answer )
		{
			_poll.Ballots[p.SteamId] = answer;
			_changed = true;
			Hurry();
			Reply( p, $"You voted <b>{_poll.Answers[answer]}</b>." );
		}
		PollMenu( p, true );   // typed in the chat: no window in their face
	}

	/// <summary>Why this vote cannot start now, "" when it can (waits aside).</summary>
	string Closed( string kind )
	{
		if ( kind == "night" ) return !_config.NightVote ? "Off on this server" : IsNight() ? "" : "It is day";
		if ( kind == "rain" ) return !_config.RainVote ? "Off on this server" : Weather != "clear" ? "" : "The sky is clear";
		if ( !_config.KickVote ) return "Off on this server";
		return PlayerCount >= _config.KickMinPlayers ? "" : $"{_config.KickMinPlayers} players online needed";
	}

	/// <summary>Seconds before this can start again, 0: now.</summary>
	float Wait( string key ) => _wait.ContainsKey( key ) ? Math.Max( 0f, _wait[key] - RealTime.Now ) : 0f;

	/// <summary>The longest of this player's waits for this vote; <paramref name="same"/> is the question, whoever asks it.</summary>
	float WaitFor( RustPlayer p, string kind, string same )
	{
		if ( IsAdmin( p ) ) return 0f;
		var wait = Math.Max( Wait( "any" ), Math.Max( Wait( p.SteamId ), Wait( same ) ) );
		return kind == "kick" ? Math.Max( wait, Wait( "kicks by " + p.SteamId ) ) : wait;
	}

	/// <summary>Checks the waits of this vote, and starts them again.</summary>
	bool Ready( RustPlayer p, string kind, string same )
	{
		var wait = WaitFor( p, kind, same );
		if ( wait > 0f ) { Reply( p, $"You can ask that in {(int)(wait / 60f) + 1} min." ); return false; }
		_wait[p.SteamId] = RealTime.Now + _config.CooldownMinutes * 60f;
		if ( kind == "kick" ) _wait["kicks by " + p.SteamId] = RealTime.Now + _config.KickCooldownMinutes * 60f;
		_wait[same] = RealTime.Now + _config.SameVoteMinutes * 60f;
		return true;
	}

	/// <summary>/vote kick, /vote kick Bob, /vote kick Bob cheating.</summary>
	void AskKick( ChatCommand cmd )
	{
		var p = cmd.Player;
		var target = cmd.Arg( 1 ) != "" ? FindPlayer( cmd.Args[1] ) : null;
		if ( cmd.Arg( 1 ) != "" && target == null ) Reply( p, "No such player." );
		var typed = "";
		for ( var i = 2; i < cmd.Args.Length; i++ ) typed += (i > 2 ? " " : "") + cmd.Args[i];
		var reason = "";
		foreach ( var r in _config.KickReasons ) if ( string.Equals( r, typed, StringComparison.OrdinalIgnoreCase ) ) reason = r;
		if ( target == null || reason == "" ) { KickMenu( p, target ); return; }
		if ( target == p ) { Reply( p, "Not yourself." ); return; }
		if ( IsAdmin( target ) ) { Reply( p, "Admins cannot be kicked." ); return; }
		var raid = CallPlugin( "RaidBlock", "blocked", target.SteamId );
		if ( raid != null && raid != "0" ) { Reply( p, "Not now: there is a raid around that player." ); return; }
		if ( !Ready( p, "kick", "kick " + target.SteamId ) ) return;
		var name = Plain( target.DisplayName, 24 );
		Start( new VotesPoll { Kind = "kick", Question = $"Kick {name}? ({reason})", Icon = "gavel", TargetId = target.SteamId, TargetName = name, Reason = reason }, p );
	}

	/// <summary>/vote ask: the form; its button sends the question and the four answers, the last two maybe empty.</summary>
	void AskQuestion( ChatCommand cmd )
	{
		var question = cmd.Args.Length > 1 ? Plain( cmd.Args[1], 48 ) : "";
		var poll = new VotesPoll { Kind = "ask" };
		for ( var i = 2; i < cmd.Args.Length && i < 6; i++ )
		{
			var answer = Plain( cmd.Args[i], 24 );
			if ( answer != "" ) poll.Answers.Add( answer );
		}
		if ( question == "" || poll.Answers.Count < 2 )
		{
			if ( cmd.Args.Length > 1 ) Reply( cmd.Player, "A question and at least two answers." );
			QuestionMenu( cmd.Player );
			return;
		}
		poll.Question = question.EndsWith( "?" ) ? question : question + "?";   // a form lets no ? through
		Start( poll, cmd.Player );
	}

	/// <summary>No tags, and no column mark of the card's table.</summary>
	string Plain( string text, int longest )
	{
		var clean = (text ?? "").Replace( "<", "" ).Replace( ">", "" ).Replace( "|", "" ).Trim();
		return clean.Length > longest ? clean.Substring( 0, longest ) : clean;
	}

	// ------------------------------------------------------------------ windows

	void Menu( RustPlayer p )
	{
		var menu = new PluginMenu { Title = "Votes", Icon = "how_to_vote", Color = Accent, Text = $"A vote lasts {_config.Seconds} seconds, less once everyone has voted." };
		if ( _config.NightVote ) menu.Buttons.Add( Choice( p, "night", "Skip the night", "The sun comes up at once", "wb_sunny" ) );
		if ( _config.RainVote ) menu.Buttons.Add( Choice( p, "rain", "Stop the rain", "The sky clears in two minutes", "umbrella" ) );
		if ( _config.KickVote ) menu.Buttons.Add( Choice( p, "kick", "Kick a player", $"Out for {_config.KickedMinutes} minutes", "gavel" ) );
		if ( IsAdmin( p ) ) menu.Buttons.Add( new PluginMenuButton { Label = "Ask a question", Description = "Your own, with 2 to 4 answers", Icon = "edit", Command = "/vote ask", Note = "Admin" } );
		ShowMenu( p, menu );
	}

	PluginMenuButton Choice( RustPlayer p, string kind, string label, string description, string icon )
	{
		var closed = Closed( kind );
		return new PluginMenuButton { Label = label, Description = description, Icon = icon, Command = $"/vote {kind}", Disabled = closed != "", Note = closed,
			Wait = closed == "" ? WaitFor( p, kind, kind ) : 0f };
	}

	/// <summary>The vote under way, sent again at each click of this player. The card on the HUD follows every vote by itself.</summary>
	/// <summary><paramref name="refresh"/>: only for who already looks at it.</summary>
	void PollMenu( RustPlayer p, bool refresh = false )
	{
		var counts = Counts();
		var total = 0;
		foreach ( var count in counts ) total += count;
		var menu = new PluginMenu { Title = "Vote", Icon = _poll.Icon, Color = Accent, Text = $"<b>{_poll.Question}</b>", KeepOpen = true, Refresh = refresh };
		menu.Stats.Add( new PluginMenuStat { Label = "Time left", Value = $"{(int)Math.Max( 0f, _poll.Ends - RealTime.Now )} s", Icon = "timer" } );
		menu.Stats.Add( new PluginMenuStat { Label = "Votes", Value = $"{total} / {PlayerCount}", Icon = "group" } );
		if ( Needed() > 0 ) menu.Stats.Add( new PluginMenuStat { Label = "Yes needed", Value = Needed().ToString(), Icon = "flag" } );
		for ( var i = 0; i < _poll.Answers.Count; i++ )
		{
			var mine = _poll.Ballots.ContainsKey( p.SteamId ) && _poll.Ballots[p.SteamId] == i;
			var share = total > 0 ? (float)counts[i] / total : 0f;
			menu.Buttons.Add( new PluginMenuButton { Label = _poll.Answers[i], Description = mine ? "Your vote" : "Click to vote", Command = $"/vote {i + 1}", Selected = mine,
				Bar = share, Note = $"{counts[i]} · {(int)(share * 100f + 0.5f)}%" } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = "Refresh", Icon = "refresh", Command = "/vote" } );
		if ( IsAdmin( p ) ) menu.Buttons.Add( new PluginMenuButton { Label = "Cancel the vote", Icon = "close", Command = "/vote cancel" } );
		ShowMenu( p, menu );
	}

	/// <summary>The reason, the player, then the button that names them.</summary>
	void KickMenu( RustPlayer p, RustPlayer picked )
	{
		var menu = new PluginMenu { Title = "Kick vote", Icon = "gavel", Color = Red, KeepOpen = true, Search = true, Text = $"Needs {KickNeeded()} Yes. Out for {_config.KickedMinutes} minutes." };
		menu.Fields.Add( new PluginMenuField { Id = "reason", Label = "Reason", Type = "choice", Options = _config.KickReasons, Value = _config.KickReasons.Count > 0 ? _config.KickReasons[0] : "" } );
		if ( picked != null && picked != p && !IsAdmin( picked ) )
			menu.Buttons.Add( new PluginMenuButton { Label = $"Start the vote against <b>{Plain( picked.DisplayName, 32 )}</b>", Icon = "how_to_vote", Color = Red, Group = "Ready",
				Command = "/vote kick " + picked.SteamId + " {reason}" } );
		foreach ( var other in Players )
		{
			if ( other == p || IsAdmin( other ) ) continue;
			menu.Buttons.Add( new PluginMenuButton { Label = Plain( other.DisplayName, 32 ), Icon = "person", Group = "Player", Command = $"/vote kick {other.SteamId}", Selected = other == picked } );
		}
		ShowMenu( p, menu );
	}

	void QuestionMenu( RustPlayer p )
	{
		var menu = new PluginMenu { Title = "New question", Icon = "edit", Color = Accent };
		menu.Fields.Add( new PluginMenuField { Id = "question", Label = "Question", Hint = "48 letters, the ? is added", Placeholder = "Wipe on Friday" } );
		for ( var i = 1; i <= 4; i++ )
			menu.Fields.Add( new PluginMenuField { Id = $"a{i}", Label = $"Answer {i}", Hint = i > 2 ? "Optional" : "", Value = i == 1 ? "Yes" : i == 2 ? "No" : "" } );
		menu.Buttons.Add( new PluginMenuButton { Label = "Start the vote", Icon = "how_to_vote", Command = "/vote ask {question} {a1} {a2} {a3} {a4}" } );
		ShowMenu( p, menu );
	}
}
