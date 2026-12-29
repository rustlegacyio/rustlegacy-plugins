// Duel: one against one, with the same kit, behind a red wall nobody walks through. Challenge a player, pick the kit and, with
// Economy.cs, a stake; or open a duel in the Games window, for whoever takes it. Both are taken to the duel spot with full health;
// 5 seconds frozen, then 90 seconds to win. Time up: the most health wins, or a draw gives the stakes back. The last hit ends the
// duel without a death: no bag, nothing lost. The game keeps their own inventory, health and hunger meanwhile, and both go back
// where they were with them, also after a disconnect or a restart of the server.
// Several duels run at once, even on the same spot: each has its own room (PluginRoom), that the island and the other duels never
// see, hear or touch. Anyone can watch one from the Games window.
// Alone? Create a duel against a bot: same kit, no stake, no ranking.
//   /duel                      the Games window: open a duel, take one, watch one; or the challenge you have to answer
//   /duel <player>             challenge that player
//   /duel accept, /duel decline, /duel leave, /duel challenge (the players, your wins), /duel top
//   /duel spot                 admins: stand on the first start point, type it, then again on the second one
//   /duel clearspots           admins: forget the spots. Without any, the place is the one picked in the Games window, or a random one
// A duel created as private is for a player you pick, and counts for no ranking. Nobody leaves a fight through a duel.
// Settings and kits: plugins/config/Duel.json.
// Install: copy this file into the server's data folder, plugins/Duel.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class DuelItem
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
}

public class DuelKit
{
	/// <summary>Letters, digits and spaces.</summary>
	public string Name { get; set; } = "";
	/// <summary>No medkits: healing left over would follow them home.</summary>
	public List<DuelItem> Items { get; set; } = new List<DuelItem>();
}

public class DuelConfig
{
	/// <summary>Duels at the same time, with the open ones that wait for an opponent.</summary>
	public int MaxMatches { get; set; } = 8;
	/// <summary>Players open duels in the Games window; false: only admins. Everyone challenges a player by name.</summary>
	public bool PlayersCreate { get; set; } = true;
	public float CountdownSeconds { get; set; } = 5f;
	public float FightSeconds { get; set; } = 90f;
	/// <summary>Seconds to answer a challenge.</summary>
	public float AnswerSeconds { get; set; } = 30f;
	/// <summary>No longer used: the game refuses every mini-game for 30 seconds after a fight.</summary>
	public float CombatSeconds { get; set; } = 60f;
	/// <summary>Meters between the two start points. An admin's spot keeps its own.</summary>
	public float Distance { get; set; } = 40f;
	/// <summary>Meters from the middle to the wall; more when the two start points are far apart.</summary>
	public float Radius { get; set; } = 25f;
	public string WallColor { get; set; } = "#ff2020";
	/// <summary>Wooden barricades between the two; 0: none. An admin's spot gets none. Three more always stand in front of each start point.</summary>
	public int Cover { get; set; } = 18;
	/// <summary>Largest stake each, with Economy.cs; 0: no stakes.</summary>
	public long MaxStake { get; set; } = 5000;
	/// <summary>Players can create a duel against a bot.</summary>
	public bool Bots { get; set; } = true;
	/// <summary>0 (poor) to 1 (deadly).</summary>
	public float BotAccuracy { get; set; } = 0.5f;
	/// <summary>The same two players again within this many minutes: it does not count for the ranking.</summary>
	public float SamePairMinutes { get; set; } = 30f;
	public List<DuelKit> Kits { get; set; } = new List<DuelKit>
	{
		K( "M4", "556 Ammo", 100, "Kevlar" ), K( "MP5A4", "9mm Ammo", 120, "Kevlar" ), K( "P250", "9mm Ammo", 60, "Leather" ), K( "Shotgun", "Shotgun Shells", 32, "Kevlar" ),
		K( "Bolt Action Rifle", "556 Ammo", 30, "Leather" ), K( "Hunting Bow", "Arrow", 30, "Cloth" ), K( "Hatchet", "", 0, "" ), K( "Rock", "", 0, "" ),
	};

	static DuelKit K( string weapon, string ammo, int rounds, string armor )
	{
		var kit = new DuelKit { Name = weapon };
		kit.Items.Add( new DuelItem { Item = weapon } );
		if ( ammo != "" ) kit.Items.Add( new DuelItem { Item = ammo, Amount = rounds } );
		if ( armor != "" ) foreach ( var part in new string[] { "Helmet", "Vest", "Pants", "Boots" } ) kit.Items.Add( new DuelItem { Item = $"{armor} {part}" } );
		return kit;
	}
}

public class DuelSpot
{
	public Vector3 A { get; set; }
	public Vector3 B { get; set; }
	/// <summary>Not an admin's spot: barricades for cover.</summary>
	public bool Bare { get; set; }
}

/// <summary>What a duelist had, kept here before the game did it (PluginRoom.Add, aside).</summary>
public class DuelOld
{
	public List<WorldSave.SlotData> Inventory { get; set; } = new List<WorldSave.SlotData>();
	public long Wipe { get; set; }
}

/// <summary>A duel under way. On disk for its stakes; its room is in Duel._rooms.</summary>
public class DuelMatch
{
	public string Id { get; set; } = "";
	public string A { get; set; } = "";
	public string B { get; set; } = "";
	public string NameA { get; set; } = "";
	public string NameB { get; set; } = "";
	/// <summary>Paid by each; 0 once it is owed to someone.</summary>
	public long Stake { get; set; }
	/// <summary>Kit and stake, as the list shows them.</summary>
	public string Terms { get; set; } = "";
	public string Kit { get; set; } = "";
	/// <summary>Paid by each at the start: a rematch asks the same.</summary>
	public long Asked { get; set; }
	/// <summary>Fought to the end: a rematch is offered.</summary>
	public bool Again { get; set; }
	/// <summary>Not told to the others, counts for no ranking.</summary>
	public bool Private { get; set; }
	/// <summary>ready (frozen), fight, over.</summary>
	public string Phase { get; set; } = "ready";
}

/// <summary>A challenge to a player, or an open duel (To is empty). Nothing is paid before the duel starts.</summary>
public class DuelChallenge
{
	/// <summary>The same for the duel it becomes.</summary>
	public string Id { get; set; } = "";
	public string From { get; set; } = "";
	public string FromName { get; set; } = "";
	public string To { get; set; } = "";
	public string ToName { get; set; } = "";
	public string Kit { get; set; } = "";
	public long Stake { get; set; }
	public bool Private { get; set; }
	/// <summary>RealTime. Not for an open duel.</summary>
	public float Ends { get; set; }
}

public class DuelData
{
	public List<DuelSpot> Spots { get; set; } = new List<DuelSpot>();
	/// <summary>SteamID → what an older version of this plugin still owes them.</summary>
	public Dictionary<string, DuelOld> Fighters { get; set; } = new Dictionary<string, DuelOld>();
	public List<DuelMatch> Matches { get; set; } = new List<DuelMatch>();
	/// <summary>SteamID → money to give them as soon as Economy runs.</summary>
	public Dictionary<string, long> Owed { get; set; } = new Dictionary<string, long>();
	public Dictionary<string, int> Wins { get; set; } = new Dictionary<string, int>();
	public Dictionary<string, int> Losses { get; set; } = new Dictionary<string, int>();
	public Dictionary<string, string> Names { get; set; } = new Dictionary<string, string>();
}

public class Duel : RustPlugin
{
	const string Accent = "#ff3b30";
	/// <summary>Units per meter.</summary>
	const float M = 39.37f;
	/// <summary>In a match, instead of the second player's SteamID.</summary>
	const string Bot = "bot";
	const string BotName = "Bones";
	const string APlayer = /*lang*/ "A player";
	const string ABot = /*lang*/ "A bot";
	const string ServerSpots = /*lang*/ "Server spots";
	const string OpenField = /*lang*/ "Open field";

	public override string Description => /*lang*/ "One against one with the same kit, for honor or a stake. You lose nothing. /duel";

	DuelConfig _config;
	DuelData _data;
	/// <summary>Challenged SteamID → the challenge.</summary>
	Dictionary<string, DuelChallenge> _challenges = new Dictionary<string, DuelChallenge>();
	/// <summary>The same from a player they ignore: they never see it, it ends as one left unanswered, and it stops no challenge of someone else.</summary>
	Dictionary<string, DuelChallenge> _unseen = new Dictionary<string, DuelChallenge>();
	/// <summary>Duels that wait for an opponent.</summary>
	List<DuelChallenge> _open = new List<DuelChallenge>();
	/// <summary>Match id → its room.</summary>
	Dictionary<string, PluginRoom> _rooms = new Dictionary<string, PluginRoom>();
	/// <summary>Match id → the bot someone fights there.</summary>
	Dictionary<string, HostileBot> _bots = new Dictionary<string, HostileBot>();
	int _lastId;
	/// <summary>RealTime of the last open duel told to everyone.</summary>
	float _saidAt = -1000f;
	/// <summary>RealTime until which a challenger waits: "SteamID" for anyone, "from to" for who declined.</summary>
	Dictionary<string, float> _waits = new Dictionary<string, float>();
	/// <summary>"a b" → RealTime of their last duel that counted.</summary>
	Dictionary<string, float> _rated = new Dictionary<string, float>();
	/// <summary>The first start point of a new spot.</summary>
	Vector3? _first;

	public override string TileNote( RustPlayer player ) => ChallengeTo( player ) != null ? /*lang*/ "Challenge" : _open.Count > 0 ? Lang.Msg( "{0} open", _open.Count ) : "";

	public override void OnLoaded()
	{
		_config = LoadConfig<DuelConfig>();
		_data = LoadData<DuelData>();
		AddCommand( "duel", OnCommand, /*lang*/ "Challenge a player, one against one", false, "[player | accept | decline | leave | top]" );
		AddTile( new PluginTile { Label = /*lang*/ "Duel", Command = "/duel", Icon = "military_tech", Category = "Play", Description = /*lang*/ "One against one" } );
		AddPlayerAction( /*lang*/ "Duel", "/duel {id}", "military_tech" );
		// duels cut by a restart: stakes back
		foreach ( var match in _data.Matches ) Refund( match );
		_data.Matches.Clear();
		SaveData( _data );
		foreach ( var p in Players.ToList() ) GiveOld( p );
		List();
		After( 2f, List );   // with the stake: Economy starts after this plugin
		Every( 30f, Settle );
		Every( 1f, Tick );
	}

	/// <summary>Fights, or is dead or frozen in the room of a duel.</summary>
	bool InDuel( RustPlayer p )
	{
		var match = MatchOf( p );
		return match != null && _rooms[match.Id].Has( p );
	}

	int Count( Dictionary<string, int> table, string id ) => table.ContainsKey( id ) ? table[id] : 0;
	bool Before( Dictionary<string, float> table, string key ) => table.ContainsKey( key ) && RealTime.Now < table[key];

	RustPlayer Online( string id )
	{
		foreach ( var p in Players ) if ( p.SteamId == id ) return p;
		return null;
	}

	/// <summary>Their duel, until it is closed: 3 seconds after its end.</summary>
	DuelMatch MatchOf( RustPlayer p )
	{
		if ( p != null ) foreach ( var m in _data.Matches ) if ( m.A == p.SteamId || m.B == p.SteamId ) return m;
		return null;
	}

	/// <summary>The duel of this bot, null: not one of ours.</summary>
	DuelMatch MatchOf( HostileBot bot )
	{
		foreach ( var m in _data.Matches ) if ( m.B == Bot && _bots.ContainsKey( m.Id ) && _bots[m.Id] == bot ) return m;
		return null;
	}

	/// <summary>The duel of who did this, player or bot.</summary>
	DuelMatch MatchOf( GameObject attacker )
	{
		if ( attacker == null || !attacker.IsValid() ) return null;
		var bot = attacker.Components.GetInAncestorsOrSelf<HostileBot>();
		return bot != null ? MatchOf( bot ) : MatchOf( PlayerOf( attacker ) );
	}

	/// <summary>This side of the duel is still there.</summary>
	bool Present( DuelMatch match, string id ) => id == Bot ? _bots.ContainsKey( match.Id ) && _bots[match.Id].IsValid() : InDuel( Online( id ) );

	RustPlayer PlayerOf( GameObject attacker )
	{
		if ( attacker == null || !attacker.IsValid() ) return null;
		return attacker.Components.GetInAncestorsOrSelf<RustPlayer>();
	}

	// ------------------------------------------------------------------ money

	string Money( long amount )
	{
		var text = CallPlugin( "Economy", "format", amount.ToString() );
		return text != null ? text : $"${amount:#,0}";
	}

	void Owe( string id, long amount ) => _data.Owed[id] = (_data.Owed.ContainsKey( id ) ? _data.Owed[id] : 0) + amount;

	void Refund( DuelMatch match )
	{
		if ( match.Stake <= 0 ) return;
		Owe( match.A, match.Stake );
		Owe( match.B, match.Stake );
		match.Stake = 0;
	}

	void Settle()
	{
		foreach ( var id in new List<string>( _data.Owed.Keys ) )
		{
			if ( InDuel( Online( id ) ) ) continue;   // once they are home
			var amount = _data.Owed[id];
			if ( CallPlugin( "Economy", "give", id, amount.ToString() ) != "ok" ) continue;
			_data.Owed.Remove( id );
			SaveData( _data );
			Toast( Online( id ), /*lang*/ "Duel stake", $"+{Money( amount )}", "payments", "plugin_coin" );
		}
	}

	void Toast( RustPlayer p, string title, string text, string icon, string sound )
	{
		if ( p != null ) Notify( p, new PluginNotice { Title = title, Text = text, Icon = icon, Color = Accent, Seconds = 6f, Sound = sound } );
	}

	/// <summary>Checked for the one who offers the duel; both are checked again when it starts.</summary>
	bool CanPay( RustPlayer p, long stake )
	{
		if ( stake == 0 ) return true;
		var balance = CallPlugin( "Economy", "balance", p.SteamId );
		long have = 0;
		return balance != null && long.TryParse( balance, out have ) && have >= stake;
	}

	// ------------------------------------------------------------------ the Games window

	/// <summary>SteamID → the place and the time of day they picked for their duels (PlaceField, SkyFields).</summary>
	readonly Dictionary<string, Dictionary<string, string>> _skies = new Dictionary<string, Dictionary<string, string>>();

	PluginMenuField KitField()
	{
		var field = new PluginMenuField { Id = "kit", Label = /*lang*/ "Kit", Type = "choice" };
		foreach ( var kit in _config.Kits ) field.Options.Add( kit.Name );
		if ( field.Options.Count > 0 ) field.Value = field.Options[0];
		return field;
	}

	void List()
	{
		var fields = new List<PluginMenuField> { KitField() };
		if ( _config.MaxStake > 0 && CallPlugin( "Economy", "format", "0" ) != null )
			fields.Add( new PluginMenuField { Id = "stake", Label = /*lang*/ "Stake each", Hint = Lang.Msg( "{0} at most", Money( _config.MaxStake ) ), Type = "number", Value = "0", Max = (float)_config.MaxStake } );
		if ( _config.Bots ) fields.Add( new PluginMenuField { Id = "against", Label = /*lang*/ "Against", Hint = /*lang*/ "A bot: at once, no stake", Type = "choice", Value = APlayer, Options = new List<string> { APlayer, ABot } } );
		fields.Add( PlaceField( Places(), ServerSpots ) );
		fields.AddRange( SkyFields() );
		ListGame( new PluginGameInfo
		{
			Title = /*lang*/ "Duel", Command = "duel", Icon = "military_tech", Color = Accent, Description = /*lang*/ "One against one, same kit, full health. You come back where you were, with your things.",
			PlayersCreate = _config.PlayersCreate, MaxMatches = _config.MaxMatches, QuickPlay = false, Fields = fields,
			Pages = new List<PluginTile>
			{
				new PluginTile { Label = _config.Bots ? /*lang*/ "Challenge a player or a bot" : /*lang*/ "Challenge a player", Icon = "person", Command = "/duel challenge" },
				new PluginTile { Label = /*lang*/ "Top duelists", Icon = "emoji_events", Command = "/duel top" },
			},
		} );
	}

	public override List<PluginMatch> Matches( RustPlayer player )
	{
		var list = new List<PluginMatch>();
		foreach ( var c in _open )
			list.Add( new PluginMatch { Id = c.Id, Mode = Terms( c.Kit, c.Stake ), State = Lang.Msg( "{0} waits for an opponent", c.FromName ), Players = 1, MaxPlayers = 2, Inside = c.From == player.SteamId,
				Ask = Lang.Msg( "Duel against {0}: {1}. It starts at once.", c.FromName, Lang.Phrase( Terms( c.Kit, c.Stake ) ) ) } );
		foreach ( var m in _data.Matches )
			list.Add( new PluginMatch { Id = m.Id, Mode = m.Terms, State = Lang.Msg( "{0} against {1}", m.NameA, m.NameB ), Players = 2, MaxPlayers = 2, Closed = true, Private = m.Private, Inside = MatchOf( player ) == m, Room = _rooms[m.Id] } );
		return list;
	}

	/// <summary>An open duel; a private one: they pick who they challenge.</summary>
	public override void OnMatchCreate( RustPlayer player, Dictionary<string, string> options, bool isPrivate )
	{
		_skies[player.SteamId] = options;
		var kit = KitOf( options["kit"] );
		if ( kit == null ) { Reply( player, /*lang*/ "This server has no duel kit." ); return; }
		long stake = 0;
		if ( options.ContainsKey( "stake" ) )
		{
			string typed = options["stake"];   // a typed word: the script engine wants it for an out argument
			if ( !long.TryParse( typed, out stake ) || stake < 0 || stake > _config.MaxStake ) { Reply( player, Lang.Msg( "A stake goes from 0 to {0}.", Money( _config.MaxStake ) ) ); return; }
		}
		if ( options.ContainsKey( "against" ) && options["against"] == ABot ) { AgainstBot( player, kit, isPrivate ); return; }
		if ( isPrivate ) { PickOpponent( player, kit.Name, stake ); return; }
		var refusal = Refusal( player );
		if ( refusal != "" ) { Reply( player, refusal ); return; }
		if ( !CanPay( player, stake ) ) { Reply( player, Lang.Msg( "You do not have {0}.", Money( stake ) ) ); return; }
		var terms = Terms( kit.Name, stake );
		_open.Add( new DuelChallenge { Id = NewId(), From = player.SteamId, FromName = player.DisplayName, Kit = kit.Name, Stake = stake } );
		SetHud( player, "open", new PluginHudBlock { X = 50, Y = 14, Look = "pill", Row = true, Icon = "military_tech", IconSize = 20, Color = Accent, Text = Lang.Msg( "Open duel: {0}", Lang.Phrase( terms ) ) } );
		if ( RealTime.Now - _saidAt < 60f ) return;   // opening and closing in a loop must not fill the chat
		_saidAt = RealTime.Now;
		Broadcast( Lang.Msg( "<b>{0}</b> waits for a duel: {1}. <b>/duel</b> to take it.", player.DisplayName, Lang.Phrase( terms ) ) );
	}

	void AgainstBot( RustPlayer p, DuelKit kit, bool isPrivate )
	{
		var refusal = Refusal( p );
		if ( refusal != "" ) { Reply( p, refusal ); return; }
		var room = CreateRoom( $"Duel {NewId()}" );
		var spot = room == null ? null : PlaceIn( room, p );
		if ( spot != null ) { Start( p, null, kit, new DuelChallenge { Id = _lastId.ToString(), Kit = kit.Name, Private = isPrivate }, room, spot ); return; }
		Reply( p, /*lang*/ "No free place for a duel, try again." );
		if ( room != null ) room.Close();
	}

	public override void OnMatchJoin( RustPlayer player, PluginMatch match )
	{
		foreach ( var c in _open.ToList() ) if ( c.Id == match.Id ) Begin( c, Online( c.From ), player );
	}

	/// <summary>Out of a duel: as a disconnect, the fight is lost.</summary>
	public override void OnMatchLeave( RustPlayer player )
	{
		if ( CancelOpen( player ) ) Reply( player, /*lang*/ "Your open duel is cancelled." );
		else if ( MatchOf( player ) != null ) Forfeit( player );
		else Reply( player, /*lang*/ "You are not in a duel." );
	}

	/// <summary>False: they had none.</summary>
	bool CancelOpen( RustPlayer p )
	{
		RemoveHud( p, "open" );
		foreach ( var c in _open.ToList() ) if ( c.From == p.SteamId ) { _open.Remove( c ); return true; }
		return false;
	}

	string NewId()
	{
		_lastId++;
		return _lastId.ToString();
	}

	// ------------------------------------------------------------------ challenges

	/// <summary>Why this player cannot duel now, "" when they can.</summary>
	string Refusal( RustPlayer p )
	{
		if ( MatchOf( p ) != null ) return /*lang*/ "You are in a duel.";
		var why = CannotPlay( p );
		if ( why != "" ) return why;
		var raid = CallPlugin( "RaidBlock", "blocked", p.SteamId );
		return raid != null && raid != "0" ? /*lang*/ "Not during a raid." : "";
	}

	bool Full() => _data.Matches.Count + _open.Count >= _config.MaxMatches;

	DuelKit KitOf( string name )
	{
		foreach ( var kit in _config.Kits ) if ( string.Equals( kit.Name, name, StringComparison.OrdinalIgnoreCase ) ) return kit;
		return null;
	}

	/// <summary>The challenge this player can answer.</summary>
	DuelChallenge ChallengeTo( RustPlayer p ) => In( _challenges, p );

	DuelChallenge In( Dictionary<string, DuelChallenge> table, RustPlayer p )
	{
		if ( !table.ContainsKey( p.SteamId ) ) return null;
		if ( RealTime.Now < table[p.SteamId].Ends ) return table[p.SteamId];
		table.Remove( p.SteamId );
		return null;
	}

	/// <summary>/duel send SteamID kit stake [private], sent by the windows: everything is checked again, here and when they accept.</summary>
	void Send( RustPlayer p, string[] args )
	{
		var target = args.Length >= 3 ? Online( args[1] ) : null;
		if ( target == null || target == p ) { Reply( p, /*lang*/ "That player is not online any more." ); return; }
		var kit = KitOf( args[2] );
		if ( kit == null ) { Reply( p, /*lang*/ "No such kit." ); return; }
		long stake = 0;
		if ( args.Length > 3 && args[3] != "" && !long.TryParse( args[3], out stake ) ) { Reply( p, /*lang*/ "Type a whole amount, or 0." ); return; }
		if ( stake < 0 || stake > _config.MaxStake ) { Reply( p, Lang.Msg( "A stake goes from 0 to {0}.", Money( _config.MaxStake ) ) ); return; }
		foreach ( var asked in new DuelChallenge[] { ChallengeTo( p ), In( _unseen, p ) } )   // both asked for the same duel
			if ( asked != null && asked.From == target.SteamId && asked.Kit == kit.Name && asked.Stake == stake ) { Answer( p, true, asked.Id ); return; }
		var refusal = Refusal( p );
		if ( refusal != "" ) { Reply( p, refusal ); return; }
		if ( Full() ) { Reply( p, /*lang*/ "Too many duels are on, try again in a minute." ); return; }
		if ( Before( _waits, $"{p.SteamId} {target.SteamId}" ) ) { Reply( p, Lang.Msg( "{0} declined, give them a few minutes.", target.DisplayName ) ); return; }
		if ( Before( _waits, p.SteamId ) ) { Reply( p, /*lang*/ "Wait a little before the next challenge." ); return; }
		var ignored = IsIgnoring( target, p );
		if ( Refusal( target ) != "" || ChallengeTo( target ) != null || (ignored && In( _unseen, target ) != null) ) { Reply( p, Lang.Msg( "{0} cannot duel right now.", target.DisplayName ) ); return; }
		if ( !CanPay( p, stake ) ) { Reply( p, Lang.Msg( "You do not have {0}.", Money( stake ) ) ); return; }

		_waits[p.SteamId] = RealTime.Now + _config.AnswerSeconds + 10f;
		var challenge = new DuelChallenge
		{
			Id = NewId(), From = p.SteamId, FromName = p.DisplayName, To = target.SteamId, ToName = target.DisplayName, Kit = kit.Name, Stake = stake, Private = args.Length > 4 && args[4] == "private", Ends = RealTime.Now + _config.AnswerSeconds,
		};
		var table = ignored ? _unseen : _challenges;
		table[target.SteamId] = challenge;
		After( _config.AnswerSeconds, () =>
		{
			if ( !table.ContainsKey( challenge.To ) || table[challenge.To] != challenge ) return;
			table.Remove( challenge.To );
			Toast( Online( challenge.From ), /*lang*/ "No answer", Lang.Msg( "{0} did not answer", challenge.ToName ), "timer", "" );
		} );
		// a toast, not the window: it would take the mouse of someone who is busy
		if ( !ignored ) Notify( target, new PluginNotice { Id = "challenge", Title = Lang.Msg( "{0} challenges you", p.DisplayName ), Accept = $"/duel accept {challenge.Id}", Refuse = $"/duel decline {challenge.Id}", Text = Lang.Msg( "{0}, {time}", Lang.Phrase( Terms( kit.Name, stake ) ) ), Icon = "military_tech",
			Color = Accent, Seconds = _config.AnswerSeconds, Progress = true, Sound = "plugin_alarm" } );
		Toast( p, /*lang*/ "Challenge sent", Lang.Msg( "{0}, {1}", target.DisplayName, Lang.Phrase( Terms( kit.Name, stake ) ) ), "send", "" );
		CloseMenu( p );
	}

	string Terms( string kit, long stake ) => stake > 0 ? Lang.Msg( "{0}, {1} each", Lang.Phrase( kit ), Money( stake ) ) : Lang.Msg( "{0}, no stake", Lang.Phrase( kit ) );

	/// <summary><paramref name="id"/>: the challenge of the button clicked, "" when typed. An old window must not accept the stake of a new one.</summary>
	void Answer( RustPlayer p, bool accept, string id )
	{
		var c = ChallengeTo( p );
		var unseen = In( _unseen, p );
		if ( unseen != null && unseen.Id == id ) c = unseen;   // they asked for the same duel
		if ( c != null && id != "" && id != c.Id ) { Menu( p ); return; }
		CloseMenu( p );
		if ( c == null ) { Reply( p, /*lang*/ "No challenge to answer." ); return; }
		var from = Online( c.From );
		if ( !accept || from == null )
		{
			Forget( p, c );
			if ( from == null ) { Reply( p, Lang.Msg( "{0} left.", c.FromName ) ); return; }
			if ( _waits.Count > 2000 ) _waits.Clear();
			_waits[$"{c.From} {c.To}"] = RealTime.Now + 300f;
			Toast( from, /*lang*/ "Challenge declined", p.DisplayName, "close", "" );
			return;
		}
		if ( Full() ) { Reply( p, /*lang*/ "Too many duels are on, try again in a minute." ); return; }
		if ( Begin( c, from, p ) ) Forget( p, c );
	}

	/// <summary>Both are checked again, then pay, then go. False: nothing changed, but an open duel whose owner cannot play or pay is off.</summary>
	bool Begin( DuelChallenge c, RustPlayer from, RustPlayer p )
	{
		var refusal = Refusal( p );
		if ( refusal != "" ) { Reply( p, refusal ); return false; }
		refusal = Refusal( from );
		if ( refusal != "" )
		{
			Reply( p, Lang.Msg( "{0} cannot duel right now.", from.DisplayName ) );
			if ( c.To == "" && CancelOpen( from ) ) Reply( from, Lang.Msg( "{0} took your open duel, but it is cancelled. {1}", p.DisplayName, Lang.Phrase( refusal ) ) );
			return false;
		}
		var kit = KitOf( c.Kit );
		if ( kit == null ) { Reply( p, /*lang*/ "No such kit." ); return false; }
		var room = CreateRoom( $"Duel {c.Id}" );
		if ( room == null ) { Reply( p, /*lang*/ "No free place for a duel, try again." ); return false; }
		var spot = PlaceIn( room, from );
		if ( spot == null ) Reply( p, /*lang*/ "No free place for a duel, try again." );
		if ( spot == null || !Pay( c, from, p ) ) { room.Close(); return false; }
		return Start( from, p, kit, c, room, spot );
	}

	/// <summary>The stake of both, or of neither.</summary>
	bool Pay( DuelChallenge c, RustPlayer from, RustPlayer p )
	{
		if ( c.Stake <= 0 ) return true;
		var stake = c.Stake.ToString();
		if ( CallPlugin( "Economy", "take", p.SteamId, stake ) != "ok" ) { Reply( p, Lang.Msg( "You do not have {0}.", Money( c.Stake ) ) ); return false; }
		if ( CallPlugin( "Economy", "take", from.SteamId, stake ) == "ok" ) return true;
		Owe( p.SteamId, c.Stake );
		SaveData( _data );
		Settle();
		Reply( p, Lang.Msg( "{0} cannot pay the stake any more.", from.DisplayName ) );
		if ( c.To == "" && CancelOpen( from ) ) Reply( from, Lang.Msg( "Your open duel is cancelled: you do not have {0}.", Money( c.Stake ) ) );
		return false;
	}

	void Forget( RustPlayer p, DuelChallenge c )
	{
		if ( In( _unseen, p ) == c ) { _unseen.Remove( p.SteamId ); return; }
		_challenges.Remove( p.SteamId );
		CloseNotice( p, "challenge" );
	}

	// ------------------------------------------------------------------ the place

	List<string> Places()
	{
		var list = PlaceNames;
		list.Add( OpenField );
		if ( _data.Spots.Count > 0 ) list.Insert( 0, ServerSpots );
		return list;
	}

	/// <summary>One of the admins' spots, or two start points level enough in the place this player picked; null when none was found.</summary>
	DuelSpot PlaceIn( PluginRoom room, RustPlayer by )
	{
		var picked = _skies.ContainsKey( by.SteamId ) ? _skies[by.SteamId]["place"] : _data.Spots.Count > 0 ? ServerSpots : "Random";
		var place = PickPlace( picked, Places() );
		if ( place == ServerSpots ) return _data.Spots[Game.Random.Int( 0, _data.Spots.Count - 1 )];
		var town = FindPlace( place );
		for ( var i = 0; i < 40; i++ )
		{
			var middle = town != null ? room.FreeSpot( town.Value, 25f ) : room.FreeSpot( RustGameManager.FindSpawnPosition( Scene ), 250f );
			if ( middle == null ) continue;
			var half = Rotation.FromYaw( Game.Random.Float( 0f, 360f ) ).Forward * Math.Clamp( _config.Distance, 15f, 80f ) * 0.5f * M;
			var a = room.FreeSpot( middle.Value + half, 4f );
			var b = room.FreeSpot( middle.Value - half, 4f );
			if ( a == null || b == null || Math.Abs( a.Value.z - b.Value.z ) > 4f * M ) continue;
			return new DuelSpot { A = a.Value, B = b.Value, Bare = true };
		}
		return null;
	}

	void AddSpot( RustPlayer p )
	{
		if ( RoomOf( p ) != null ) { Reply( p, /*lang*/ "Leave the game first, then type it where the duels should be." ); return; }
		if ( _first == null )
		{
			_first = p.WorldPosition;
			Reply( p, /*lang*/ "First start point here. Now stand on the second one and type /duel spot again." );
			return;
		}
		var apart = Meters( _first.Value, p.WorldPosition );
		if ( apart < 5 || apart > 80 )
		{
			_first = null;
			Reply( p, Lang.Msg( "The two points are {0} m apart, but they must be 5 to 80 m apart. Start again with the first one.", apart ) );
			return;
		}
		_data.Spots.Add( new DuelSpot { A = _first.Value, B = p.WorldPosition } );
		_first = null;
		SaveData( _data );
		List();
		Reply( p, Lang.Msg( "Duel spot {0} saved, {1} m between the fighters.", _data.Spots.Count, apart ) );
	}

	// ------------------------------------------------------------------ the duel

	/// <summary>The stakes are paid; <paramref name="b"/> null: against a bot. False: one of them could not come in, everything is given back.</summary>
	bool Start( RustPlayer a, RustPlayer b, DuelKit kit, DuelChallenge c, PluginRoom room, DuelSpot spot )
	{
		var match = new DuelMatch { Id = c.Id, A = a.SteamId, B = b == null ? Bot : b.SteamId, NameA = a.DisplayName, NameB = b == null ? BotName : b.DisplayName, Stake = c.Stake, Terms = Terms( c.Kit, c.Stake ), Kit = c.Kit, Asked = c.Stake, Private = c.Private };
		_rooms[match.Id] = room;
		room.SetGrass( false );
		room.NoWear = true;
		room.EndlessAmmo = true;
		room.SetSky( _skies.ContainsKey( a.SteamId ) ? _skies[a.SteamId] : null );
		_data.Matches.Add( match );
		_data.Names[a.SteamId] = a.DisplayName;
		if ( b != null ) _data.Names[b.SteamId] = b.DisplayName;
		SaveData( _data );   // a restart gives the stakes back
		CancelOpen( a );
		if ( b != null ) CancelOpen( b );
		if ( !room.Add( a, aside: true ) || (b == null ? !PutBot( match, room, kit, spot ) : !room.Add( b, aside: true )) )   // the game keeps their things and gives them back
		{
			match.Phase = "over";
			Refund( match );
			Finish( match );
			Reply( a, /*lang*/ "The duel could not start." );
			if ( b != null ) Reply( b, /*lang*/ "The duel could not start." );
			return false;
		}
		After( _config.CountdownSeconds, () => Go( match ) );
		if ( _config.FightSeconds > 20f ) After( _config.CountdownSeconds + _config.FightSeconds - 10f, () => LastSeconds( match ) );
		After( _config.CountdownSeconds + _config.FightSeconds, () => TimeUp( match ) );

		var zone = room.AddZone( "wall", (spot.A + spot.B) * 0.5f, Math.Max( _config.Radius, Meters( spot.A, spot.B ) * 0.5f + 8f ), 60f );
		zone.Wall = _config.WallColor;
		zone.WallDistance = 30f;
		zone.Solid = "both";
		zone.NoRadiation = true;
		room.WatchFly = zone;
		if ( b == null ) _bots[match.Id].Field = zone;   // the wall only stops players
		Shield( room, spot.A, spot.B );
		Shield( room, spot.B, spot.A );
		if ( spot.Bare ) Barricade( room, spot );
		Enter( a, kit, spot.A, spot.B, match.NameB );
		if ( b != null ) Enter( b, kit, spot.B, spot.A, a.DisplayName );
		return true;
	}

	/// <summary>Three barricades side by side (2.9 m each), 3 m in front of a start point: nobody is shot where they arrive.</summary>
	void Shield( PluginRoom room, Vector3 at, Vector3 enemy )
	{
		var way = (enemy - at).WithZ( 0f ).Normal;
		var side = way.Cross( Vector3.Up );
		for ( var i = -1; i <= 1; i++ ) Fence( room, at + way * 3f * M + side * i * 3f * M, way.EulerAngles.yaw + 90f );
	}

	/// <summary>Cover across the field, each turned its own way: 7 m from a start point, 4 m from each other.</summary>
	void Barricade( PluginRoom room, DuelSpot spot )
	{
		var put = new List<Vector3> { spot.A, spot.B };
		for ( var i = 0; i < _config.Cover * 6 && put.Count < _config.Cover + 2; i++ )
		{
			var at = room.FreeSpot( (spot.A + spot.B) * 0.5f, Meters( spot.A, spot.B ) * 0.5f );
			if ( at == null ) continue;
			var free = true;
			for ( var n = 0; n < put.Count; n++ ) if ( Meters( at.Value, put[n] ) < (n < 2 ? 7 : 4) ) free = false;
			if ( !free ) continue;
			put.Add( at.Value );
			Fence( room, at.Value, Game.Random.Float( 0f, 360f ) );
		}
	}

	void Fence( PluginRoom room, Vector3 at, float yaw )
	{
		var ground = RoomTrace.RunIn( Scene.Trace.Ray( at + Vector3.Up * 80f, at + Vector3.Down * 400f ).WithoutTags( "player", "trigger", "animal", "ragdoll" ), room.Id );
		room.SpawnProp( "models/legacy/barricade_fence_deployable/barricade_fence_deployable.vmdl", ground.Hit ? ground.EndPosition : at, yaw, true );
	}

	/// <summary>It stands on its start point until the fight.</summary>
	bool PutBot( DuelMatch match, PluginRoom room, DuelKit kit, DuelSpot spot )
	{
		var items = new Dictionary<string, int>();
		foreach ( var item in kit.Items ) items[item.Item] = item.Amount;
		DefineBot( new PluginBot { Name = BotName, Behavior = "fighter", Kit = items, Range = Math.Max( _config.Radius, Meters( spot.A, spot.B ) * 0.5f + 8f ) - 1f, Accuracy = _config.BotAccuracy } );
		var bot = room.SpawnBot( BotName, spot.B, Rotation.LookAt( spot.A - spot.B ).Yaw() );
		if ( bot == null ) return false;
		bot.Home = (spot.A + spot.B) * 0.5f;
		bot.GoTo = spot.B;
		_bots[match.Id] = bot;
		return true;
	}

	void Enter( RustPlayer p, DuelKit kit, Vector3 at, Vector3 enemy, string enemyName )
	{
		CloseMenu( p );
		foreach ( var item in kit.Items )
		{
			// a gun comes loaded
			var gun = ItemDatabase.Find( item.Item );
			if ( gun != null && gun.IsFirearm && !gun.IsBow && gun.ClipSize > 0 ) p.Inventory.Give( gun, 1, gun.ClipSize );
			else Give( p, item.Item, item.Amount );
		}
		HoldSlot( p, 1 );
		SetFrozen( p, true, look: true );
		p.Teleport( at + Vector3.Up * 10f );
		LookAt( p, enemy + Vector3.Up * 60f );
		Notify( p, new PluginNotice { Id = "duel", Style = "big", Place = "top", Title = Lang.Msg( "Duel against {0}", enemyName ), Text = "{time}", Color = Accent, Seconds = _config.CountdownSeconds, Animation = "pop" } );
	}

	void Heal( RustPlayer p )
	{
		p.Health = p.MaxHealth;
		p.Bleeding = 0f;
		p.Poison = 0f;
		p.Radiation = 0f;
		p.LegInjury = 0f;
	}

	long LastWipe()
	{
		foreach ( var save in Scene.GetAllComponents<WorldSave>() ) return save.LastWipe;
		return 0;
	}

	void Go( DuelMatch match )
	{
		if ( match.Phase != "ready" ) return;
		match.Phase = "fight";
		if ( match.B == Bot && Present( match, Bot ) ) _bots[match.Id].GoTo = null;
		foreach ( var id in new string[] { match.A, match.B } )
		{
			var p = Online( id );
			if ( p == null ) continue;
			Heal( p );
			SetFrozen( p, false );
			SetHud( p, "clock", new PluginHudBlock { X = 50, Y = 9, Look = "pill", Row = true, Icon = "timer", IconSize = 20, Color = Accent, Countdown = _config.FightSeconds,
				Text = $"<b>{(id == match.A ? match.NameB : match.NameA)}</b>  " + "{time}" } );
			Notify( p, new PluginNotice { Id = "duel", Style = "big", Place = "top", Title = /*lang*/ "Fight", Color = Accent, Seconds = 1.5f, Animation = "pop", Sound = "plugin_bell" } );
		}
	}

	/// <summary>Something else took a duelist out of the room (a wipe, an admin): a draw.</summary>
	void Tick()
	{
		foreach ( var match in _data.Matches.ToList() )
			if ( match.Phase != "over" && (!Present( match, match.A ) || !Present( match, match.B )) ) Over( match, "", /*lang*/ "The duel was interrupted" );
	}

	/// <summary>Who is behind has to come out of their cover: the rule of the time up is told while it can still change something.</summary>
	void LastSeconds( DuelMatch match )
	{
		if ( match.Phase != "fight" ) return;
		foreach ( var id in new string[] { match.A, match.B } )
			if ( Online( id ) != null ) Notify( Online( id ), new PluginNotice { Id = "late", Style = "banner", Place = "top", Title = /*lang*/ "10 seconds left", Text = /*lang*/ "Then the most health wins", Icon = "timer", Color = Accent, Seconds = 4f, Sound = "plugin_alarm" } );
	}

	void TimeUp( DuelMatch match )
	{
		var a = Online( match.A );
		if ( match.Phase != "fight" || a == null || !Present( match, match.B ) ) return;
		var healthA = (int)(a.Health / a.MaxHealth * 100f);
		var b = Online( match.B );
		var healthB = match.B == Bot ? (int)(_bots[match.Id].Health / _bots[match.Id].MaxHealth * 100f) : (int)(b.Health / b.MaxHealth * 100f);
		Over( match, healthA == healthB ? "" : healthA > healthB ? match.A : match.B, healthA == healthB ? /*lang*/ "Time up, same health" : Lang.Msg( "Time up: {0} had more health", healthA > healthB ? match.NameA : match.NameB ) );
		match.Again = true;   // a draw too
	}

	/// <summary>The result, written down at once; "" is a draw. They go home 3 seconds later: this also runs inside damage and death
	/// hooks.</summary>
	void Over( DuelMatch match, string winner, string why = "" )
	{
		if ( match.Phase == "over" ) return;
		match.Phase = "over";
		var pot = match.Stake * 2;
		if ( winner == "" ) Refund( match );
		else if ( match.Stake > 0 ) { Owe( winner, pot ); match.Stake = 0; }
		var loser = winner == match.A ? match.B : match.A;
		var winnerName = winner == match.A ? match.NameA : match.NameB;
		var loserName = winner == match.A ? match.NameB : match.NameA;
		var pair = string.CompareOrdinal( match.A, match.B ) < 0 ? $"{match.A} {match.B}" : $"{match.B} {match.A}";
		if ( winner != "" && match.B != Bot && !match.Private && !Before( _rated, pair ) )
		{
			_rated[pair] = RealTime.Now + _config.SamePairMinutes * 60f;
			_data.Wins[winner] = Count( _data.Wins, winner ) + 1;
			_data.Losses[loser] = Count( _data.Losses, loser ) + 1;
		}
		SaveData( _data );
		match.Again = winner != "";
		if ( winner != "" && match.B != Bot ) MatchOver( match.Id, new Dictionary<string, int> { [winner] = 1, [loser] = 0 } );
		var health = "";
		if ( winner == Bot && Present( match, Bot ) ) health = Lang.Msg( " with {0} health left", (int)Math.Ceiling( _bots[match.Id].Health ) );
		else if ( Online( winner ) != null ) health = Lang.Msg( " with {0} health left", (int)Math.Ceiling( Online( winner ).Health ) );
		foreach ( var id in new string[] { match.A, match.B } )
		{
			var p = Online( id );
			if ( p == null ) continue;
			RemoveHud( p, "clock" );
			if ( InDuel( p ) ) SetFrozen( p, true );
			var title = winner == "" ? /*lang*/ "Draw" : id == winner ? /*lang*/ "Victory" : /*lang*/ "Defeat";
			Notify( p, new PluginNotice { Id = "duel", Style = "big", Place = "top", Title = title, Text = why != "" ? why : winner == "" ? /*lang*/ "The other one left" : Lang.Msg( "{0} wins{1}", winnerName, Lang.Phrase( health ) ), Color = id == winner ? "#9be15d" : winner == "" ? "#ffd200" : Accent,
				Seconds = 3f, Animation = "pop", Sound = id == winner ? "plugin_win" : "plugin_lose" } );
		}
		if ( winner != "" && match.B != Bot && !match.Private ) Broadcast( pot > 0 ? Lang.Msg( "<b>{0}</b> beat {1} in a duel and takes <color=#ffd200>{2}</color>.", winnerName, loserName, Money( pot ) ) : Lang.Msg( "<b>{0}</b> beat {1} in a duel.", winnerName, loserName ) );
		After( 3f, () => Finish( match ) );
	}

	void Finish( DuelMatch match )
	{
		foreach ( var id in new string[] { match.A, match.B } )
		{
			var p = Online( id );
			if ( p != null && (InDuel( p ) || Playing( p ) == "") ) Home( p, match );   // not who already plays something else
		}
		_data.Matches.Remove( match );
		SaveData( _data );
		_rooms[match.Id].Close();   // who was watching goes back where they were
		_rooms.Remove( match.Id );
		_bots.Remove( match.Id );   // it went with the room
		Settle();
		if ( match.Again ) Rematch( match );
	}

	/// <summary>The same terms again: at once against the bot, a challenge to a player. The refusal of the first one is over.</summary>
	void Rematch( DuelMatch match )
	{
		var a = Online( match.A );
		var b = Online( match.B );
		if ( a == null || (b == null && match.B != Bot) ) return;
		_waits.Remove( match.A );
		_waits.Remove( match.B );
		var word = PluginForm.ToWord( match.Kit );
		var end = $"{word} {match.Asked}{(match.Private ? " private" : "")}";
		Offer( a, match, match.B == Bot ? $"/duel bot {end}" : $"/duel send {match.B} {end}" );
		if ( b != null ) Offer( b, match, $"/duel send {match.A} {end}" );
	}

	void Offer( RustPlayer p, DuelMatch match, string command )
	{
		if ( Refusal( p ) == "" ) Notify( p, new PluginNotice { Id = "rematch", Title = Lang.Msg( "Rematch against {0}?", p.SteamId == match.A ? match.NameB : match.NameA ), Text = match.Terms, Icon = "military_tech", Color = Accent, Seconds = 12f, Accept = command, AcceptText = /*lang*/ "Rematch", RefuseText = /*lang*/ "No" } );
	}

	/// <summary>Out of the room, which puts them back where they were, with their things.</summary>
	void Home( RustPlayer p, DuelMatch match )
	{
		SetFrozen( p, false );
		RemoveHud( p, "clock" );
		_rooms[match.Id].Remove( p );
	}

	/// <summary>They left the server from a duel of an older version, which kept their things.</summary>
	void GiveOld( RustPlayer p )
	{
		if ( !_data.Fighters.ContainsKey( p.SteamId ) ) return;
		var old = _data.Fighters[p.SteamId];
		_data.Fighters.Remove( p.SteamId );
		SaveData( _data );
		if ( old.Wipe != 0 && old.Wipe != LastWipe() ) return;
		if ( p.IsDead ) Respawn( p );
		RestoreInventory( p, old.Inventory );
		Reply( p, /*lang*/ "Your things from before the duel are back." );
	}

	// ------------------------------------------------------------------ hooks

	public override void OnPlayerConnected( RustPlayer player ) => GiveOld( player );

	/// <summary>Leaving during the fight loses it; during the countdown it is a draw.</summary>
	public override void OnPlayerDisconnected( RustPlayer player )
	{
		_challenges.Remove( player.SteamId );
		_unseen.Remove( player.SteamId );
		CancelOpen( player );
		if ( InDuel( player ) ) Forfeit( player );
	}

	void Forfeit( RustPlayer p )
	{
		var match = MatchOf( p );
		if ( match != null ) Over( match, match.Phase == "ready" ? "" : match.A == p.SteamId ? match.B : match.A );
	}

	/// <summary>Duelists only hurt each other, and only during the fight. The hit that would kill ends the duel instead: no death,
	/// so no bag, and no kill for the other plugins to pay. It works with rl_pvp 0 too.</summary>
	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		if ( !InDuel( victim ) ) return null;
		var match = MatchOf( victim );
		if ( match.Phase != "fight" ) return false;
		// an admin who visits the room; a fall or hunger has no attacker
		if ( info.Attacker != null && MatchOf( info.Attacker ) != match ) return false;
		if ( Protection.Apply( info.Amount, victim.Inventory.ArmorProtection( info.Type ) ) < victim.Health ) return true;
		Over( match, match.A == victim.SteamId ? match.B : match.A );
		return false;
	}

	public override bool? CanBotTarget( HostileBot bot, RustPlayer player )
	{
		var match = MatchOf( bot );
		return match == null ? null : match.Phase == "fight" && MatchOf( player ) == match;
	}

	public override bool? CanDamageBot( HostileBot bot, RustLegacy.DamageInfo info )
	{
		var match = MatchOf( bot );
		return match == null ? null : match.Phase == "fight" && MatchOf( info.Attacker ) == match;
	}

	public override void OnBotKilled( HostileBot bot, RustPlayer killer, RustLegacy.DamageInfo info )
	{
		var match = MatchOf( bot );
		if ( match == null ) return;
		bot.Inventory.Clear();   // no bag
		Over( match, match.A );
	}

	/// <summary>The kill command or an admin: the only deaths left in a duel. They respawn at home, with their things.</summary>
	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		if ( !InDuel( player ) ) return;
		Forfeit( player );
		Respawn( player );
	}

	public override void OnPlayerRespawned( RustPlayer player )
	{
		if ( InDuel( player ) ) Home( player, MatchOf( player ) );
	}

	/// <summary>No teleport, shop or kit of another plugin with the duel's things in hand.</summary>
	public override string CanRunCommand( RustPlayer player, string command, string[] args ) => InDuel( player ) && command != "duel" ? /*lang*/ "Not during a duel." : null;

	// the kit stays in the duel
	public override bool? CanDropDeathBag( RustPlayer player ) => InDuel( player ) ? false : null;
	public override bool? CanDropItem( RustPlayer player, ItemDefinition item ) => InDuel( player ) ? false : null;
	public override bool? CanCraft( RustPlayer player, ItemDefinition item, int amount ) => InDuel( player ) ? false : null;

	// ------------------------------------------------------------------ windows

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "challenge" || (what == "" && ChallengeTo( p ) != null) ) Menu( p );
		else if ( what == "" ) ShowGames( p );
		else if ( what == "leave" ) OnMatchLeave( p );
		else if ( what == "top" ) Top( p );
		else if ( what == "send" ) Send( p, cmd.Args );
		else if ( what == "bot" )
		{
			var kit = KitOf( cmd.Arg( 1 ) );
			if ( kit == null || !_config.Bots || (!_config.PlayersCreate && !IsAdmin( p )) ) Reply( p, /*lang*/ "Not here." );
			else if ( Full() ) Reply( p, /*lang*/ "Too many duels are on, try again in a minute." );
			else AgainstBot( p, kit, cmd.Arg( 3 ) == "private" );
		}
		else if ( what == "accept" ) Answer( p, true, cmd.Arg( 1 ) );
		else if ( what == "decline" ) Answer( p, false, cmd.Arg( 1 ) );
		else if ( what == "spot" && IsAdmin( p ) ) AddSpot( p );
		else if ( what == "clearspots" && IsAdmin( p ) )
		{
			_data.Spots.Clear();
			List();
			SaveData( _data );
			Reply( p, /*lang*/ "Duel spots removed: each duel now picks a place on the island." );
		}
		else
		{
			var target = FindPlayer( string.Join( " ", cmd.Args ) );
			if ( target == null || target == p ) Reply( p, /*lang*/ "Nobody else online by that name." );
			else Form( p, target );
		}
	}

	PluginMenu Window( string tab )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Duel", Icon = "military_tech", Color = Accent, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Challenge", Icon = "military_tech", Command = "/duel challenge", Selected = tab == "" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Top duelists", Icon = "emoji_events", Command = "/duel top", Selected = tab == "top" } );
		return menu;
	}

	string Won( int wins ) => wins == 1 ? /*lang*/ "1 win" : Lang.Msg( "Wins: {0}", wins );
	string Ratio( int wins, int losses ) => wins + losses == 0 ? "-" : $"{100 * wins / (wins + losses)}%";

	void Menu( RustPlayer p )
	{
		var menu = Window( "" );
		var wins = Count( _data.Wins, p.SteamId );
		var losses = Count( _data.Losses, p.SteamId );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Wins", Value = $"{wins}", Icon = "emoji_events", Color = "#9be15d" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Losses", Value = $"{losses}", Icon = "close", Color = "#b0b0b0" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Win rate", Value = Ratio( wins, losses ), Icon = "leaderboard" } );
		var c = ChallengeTo( p );
		if ( c != null )
		{
			menu.Buttons.Add( new PluginMenuButton { Group = Lang.Msg( "{0} challenges you", c.FromName ), Label = /*lang*/ "Accept", Description = Terms( c.Kit, c.Stake ), Item = c.Kit, Icon = "check", Color = "#9be15d", Command = $"/duel accept {c.Id}" } );
			menu.Buttons.Add( new PluginMenuButton { Group = Lang.Msg( "{0} challenges you", c.FromName ), Label = /*lang*/ "Decline", Description = /*lang*/ "They cannot ask again for 5 minutes", Icon = "close", Color = "#b0b0b0", Command = $"/duel decline {c.Id}" } );
		}
		foreach ( var mine in _challenges.Values.Concat( _unseen.Values ) )
			if ( mine.From == p.SteamId && RealTime.Now < mine.Ends )
				menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Your challenge", Label = mine.ToName, Description = Terms( mine.Kit, mine.Stake ), Icon = "timer", Note = /*lang*/ "Waiting for their answer" } );
		var players = 0;
		foreach ( var other in Players )
		{
			if ( other == p ) continue;
			players++;
			menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Challenge a player", Label = other.DisplayName, Note = Won( Count( _data.Wins, other.SteamId ) ), Icon = "person", Command = $"/duel {other.SteamId}" } );
		}
		menu.Search = players > 12;
		if ( _config.Bots && (_config.PlayersCreate || IsAdmin( p )) )
			foreach ( var kit in _config.Kits ) menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Fight a bot", Label = kit.Name, Description = /*lang*/ "At once, no stake, no ranking", Item = kit.Name, Icon = "smart_toy", Command = $"/duel bot {PluginForm.ToWord( kit.Name )}" } );
		menu.Text = players == 0 ? /*lang*/ "Nobody else is online." : /*lang*/ "Same kit, full health, nothing to lose.";
		if ( IsAdmin( p ) ) menu.Footer = _data.Spots.Count == 1 ? /*lang*/ "Admin: 1 duel spot. /duel spot on each start point, /duel clearspots" : Lang.Msg( "Admin: {0} duel spots. /duel spot on each start point, /duel clearspots", _data.Spots.Count );
		ShowMenu( p, menu );
	}

	/// <summary>A private duel: the kit and the stake are chosen, not the opponent.</summary>
	void PickOpponent( RustPlayer p, string kit, long stake )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Private duel", Icon = "military_tech", Color = Accent, KeepOpen = true };
		foreach ( var other in Players )
			if ( other != p ) menu.Buttons.Add( new PluginMenuButton { Label = other.DisplayName, Icon = "person", Command = $"/duel send {other.SteamId} {PluginForm.ToWord( kit )} {stake} private" } );
		menu.Search = menu.Buttons.Count > 12;
		menu.Text = menu.Buttons.Count == 0 ? /*lang*/ "Nobody else is online." : Lang.Msg( "{0}. It does not count for the ranking.", Lang.Phrase( Terms( kit, stake ) ) );
		ShowMenu( p, menu );
	}

	void Form( RustPlayer p, RustPlayer target )
	{
		var menu = new PluginMenu { Title = Lang.Msg( "Challenge {0}", target.DisplayName ), Icon = "military_tech", Color = Accent, KeepOpen = true };
		var field = KitField();
		if ( field.Options.Count == 0 ) { Reply( p, /*lang*/ "This server has no duel kit." ); return; }
		menu.Fields.Add( field );
		var stake = "0";
		var balance = CallPlugin( "Economy", "balance", p.SteamId );
		long have = 0;
		if ( _config.MaxStake > 0 && balance != null && long.TryParse( balance, out have ) )
		{
			stake = "{stake}";
			menu.Fields.Add( new PluginMenuField { Id = "stake", Label = /*lang*/ "Stake each", Hint = Lang.Msg( "You have {0}, {1} at most", Money( have ), Money( _config.MaxStake ) ), Type = "number", Value = "0" } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Send the challenge", Icon = "send", Color = Accent, Command = $"/duel send {target.SteamId} " + "{kit} " + stake } );
		menu.Footer = Lang.Msg( "{0} seconds, then the most health wins. You come back here with your things.", _config.FightSeconds.ToString( "0" ) );
		ShowMenu( p, menu );
	}

	void Top( RustPlayer p )
	{
		var top = new List<string>();
		foreach ( var id in new List<string>( _data.Wins.Keys ) )
		{
			var at = top.Count;
			while ( at > 0 && _data.Wins[id] > _data.Wins[top[at - 1]] ) at--;
			if ( at >= 10 ) continue;
			top.Insert( at, id );
			if ( top.Count > 10 ) top.RemoveAt( 10 );
		}
		var menu = Window( "top" );
		if ( top.Count == 0 ) menu.Text = /*lang*/ "No duel won yet.";
		for ( var i = 0; i < top.Count; i++ )
		{
			var wins = _data.Wins[top[i]];
			var losses = Count( _data.Losses, top[i] );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = Lang.Msg( "{0}.  {1}", i + 1, _data.Names.ContainsKey( top[i] ) ? _data.Names[top[i]] : Lang.Msg( "Unknown" ) ), Description = Lang.Msg( "{0} lost, {1} won", losses, Ratio( wins, losses ) ), Note = Won( wins ),
				Selected = top[i] == p.SteamId, Color = i == 0 ? "#ffd700" : i == 1 ? "#c0c0c0" : i == 2 ? "#cd7f32" : "",
			} );
		}
		ShowMenu( p, menu );
	}
}
