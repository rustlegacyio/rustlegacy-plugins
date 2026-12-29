// Casino: slots, a wheel, blackjack and coin flips between players, for the game's money.
//   /casino                    the window: Slots, Wheel, Blackjack, Coin flip
// Bets are Economy's money or, without Economy, an item (Dollar by default).
// GAME MONEY ONLY. Never link it to real money: no buying the money bet here, no selling what is won. That is gambling, against
// Steam's and s&box's rules, and against the law in many countries.
// Honest odds: the strips on screen hold exactly the symbols the server draws from, each as likely as the next.
//   Slots      20 symbols a strip, 8000 draws: 93.9 % of the bets come back, 31 % of the spins pay (the sum is above SlotCounts)
//   Wheel      40 segments: 95 % comes back, 14 of them pay (above WheelSteps)
//   Blackjack  one fresh deck a hand, dealer stands on 17, blackjack pays 3:2
//   Coin flip  50 / 50 between two players, the house takes nothing
// A stake is written in plugins/data/Casino.json before it is taken. Whoever leaves is paid all the same (a blackjack hand then stands);
// a hand cut by a restart of the plugins is refunded.
// Install: copy this file into the server's data folder, plugins/Casino.cs. Settings: plugins/config/Casino.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class CasinoConfig
{
	/// <summary>Smallest and largest bet, with Economy.</summary>
	public int MinBet { get; set; } = 10;
	public int MaxBet { get; set; } = 500;
	/// <summary>What players bet on a server without Economy, and how many.</summary>
	public string BetItem { get; set; } = "Dollar";
	public int MinItems { get; set; } = 2;
	public int MaxItems { get; set; } = 50;
	/// <summary>Everyone hears of a win of this many times the bet or more; 0: never.</summary>
	public int AnnounceTimes { get; set; } = 100;
}

/// <summary>A bet in play.</summary>
public class CasinoStake
{
	public long Amount { get; set; }
	/// <summary>Economy's money; false: the bet item.</summary>
	public bool Money { get; set; }
	/// <summary>What comes back, drawn before the strip runs; -1: a blackjack hand still being played.</summary>
	public long Payout { get; set; } = -1;
}

public class CasinoPlayer
{
	public CasinoStake Stake { get; set; }
	/// <summary>Won or lost since the first bet.</summary>
	public long NetMoney { get; set; }
	public long NetItems { get; set; }
	/// <summary>Paid as soon as possible: Economy was off, or the inventory full.</summary>
	public long OwedMoney { get; set; }
	public long OwedItems { get; set; }
}

public class CasinoData
{
	public Dictionary<string, CasinoPlayer> Players { get; set; } = new Dictionary<string, CasinoPlayer>();
}

/// <summary>A blackjack hand. Cards are 0 to 51: card % 13 is the rank (0: ace), card / 13 the suit.</summary>
public class CasinoHand
{
	public List<int> Deck = new List<int>();
	public List<int> Mine = new List<int>();
	public List<int> Dealer = new List<int>();
	public bool Over;
	public string Result = "";
}

public class CasinoOffer
{
	public string From = "";
	public long Amount;
	public bool Money;
	public float Until;
}

public class Casino : RustPlugin
{
	const float SlotSeconds = 3.5f;
	const float WheelSeconds = 5f;
	const float FlipSeconds = 4f;
	const float OfferSeconds = 30f;
	const string Gold = "#ffcc00";
	const string Green = "#9be15d";
	const string Red = "#ff5a4d";

	// Three of a kind pays SlotPays times the bet, exactly two SlotSymbols[0] give it back.
	// 3 x 7 x 7 x 13 x 1 + 343 x 3 + 125 x 10 + 64 x 30 + 8 x 100 + 1 x 200 + 1 x 400 = 7510 for 20 x 20 x 20 = 8000 bets: 93.9 %
	readonly string[] SlotSymbols = new string[] { "Wood", "Sulfur", "Low Quality Metal", "P250", "M4", "Explosive Charge" };
	readonly int[] SlotCounts = new int[] { 7, 5, 4, 2, 1, 1 };
	readonly int[] SlotPays = new int[] { 3, 10, 30, 100, 200, 400 };
	readonly string[] SlotColors = new string[] { "#9aa0a6", "#6fbf4a", "#4b9fff", "#b06bff", "#ff8a2a", "#ffcc00" };

	// Tenths of the bet. 6 x 1.5 + 4 x 2 + 2 x 3 + 5 + 10 = 38 for 40 bets: 95 %
	readonly int[] WheelSteps = new int[] { 0, 15, 20, 30, 50, 100 };
	readonly int[] WheelCounts = new int[] { 26, 6, 4, 2, 1, 1 };
	readonly string[] WheelColors = new string[] { "#55595e", "#6fbf4a", "#4b9fff", "#b06bff", "#ff8a2a", "#ffcc00" };

	public override string Description => /*lang*/ "Slots, a wheel, blackjack and coin flips for the game's money, with honest odds. /casino";

	CasinoConfig _config;
	CasinoData _data;
	readonly Dictionary<string, CasinoHand> _hands = new Dictionary<string, CasinoHand>();
	/// <summary>SteamID → won or lost since they joined, and their last bet.</summary>
	readonly Dictionary<string, long> _session = new Dictionary<string, long>();
	readonly Dictionary<string, long> _lastBet = new Dictionary<string, long>();
	/// <summary>SteamID → RealTime when their strip stops: no new game before.</summary>
	readonly Dictionary<string, float> _spinning = new Dictionary<string, float>();
	/// <summary>SteamID challenged → the coin flip waiting for their answer.</summary>
	readonly Dictionary<string, CasinoOffer> _offers = new Dictionary<string, CasinoOffer>();
	/// <summary>The same from a player they ignore: they never see it, it ends as one left unanswered, and it stops no challenge of someone else.</summary>
	readonly Dictionary<string, CasinoOffer> _unseen = new Dictionary<string, CasinoOffer>();
	/// <summary>Windows name a player by their place in this list: a SteamID never goes to another player.</summary>
	readonly List<string> _seats = new List<string>();

	public override string TileNote( RustPlayer player ) => OfferTo( player.SteamId ) != null ? /*lang*/ "Challenge" : "";

	public override void OnLoaded()
	{
		_config = LoadConfig<CasinoConfig>();
		_config.MinBet = Math.Max( 1, _config.MinBet );
		_config.MaxBet = Math.Max( _config.MinBet, _config.MaxBet );
		_config.MinItems = Math.Max( 1, _config.MinItems );
		_config.MaxItems = Math.Max( _config.MinItems, _config.MaxItems );
		_data = LoadData<CasinoData>();
		// bets left by a restart or a crash: the prize if it was drawn, the bet back otherwise
		var found = false;
		foreach ( var id in new List<string>( _data.Players.Keys ) )
		{
			var his = _data.Players[id];
			if ( his.Stake == null ) continue;
			var back = his.Stake.Payout >= 0 ? his.Stake.Payout : his.Stake.Amount;
			Count( id, his.Stake.Money, back - his.Stake.Amount );
			if ( his.Stake.Money ) his.OwedMoney += back; else his.OwedItems += back;
			his.Stake = null;
			found = true;
		}
		if ( found ) SaveData( _data );
		AddCommand( "casino", OnCasino, /*lang*/ "Slots, wheel, blackjack and coin flips", false, "[slots | wheel | blackjack | flip]" );
		AddTile( new PluginTile { Label = /*lang*/ "Casino", Command = "/casino", Icon = "casino", Category = "Money", Description = /*lang*/ "Slots, wheel, blackjack, coin flips" } );
		After( 5f, PayOwedMoney );   // Economy may start after this plugin
	}

	public override void OnPlayerConnected( RustPlayer player )
	{
		_session.Remove( player.SteamId );
		if ( _data.Players.ContainsKey( player.SteamId ) && _data.Players[player.SteamId].OwedItems > 0 ) Reply( player, /*lang*/ "The casino owes you a prize: <color=#ffcc00>/casino</color>" );
	}

	/// <summary>Their bet ends now: the drawn prize is paid, a blackjack hand stands (leaving must not save a losing one).</summary>
	public override void OnPlayerDisconnected( RustPlayer player )
	{
		var id = player.SteamId;
		_offers.Remove( id );
		_unseen.Remove( id );
		if ( !_data.Players.ContainsKey( id ) || _data.Players[id].Stake == null ) return;
		if ( _data.Players[id].Stake.Payout < 0 && _hands.ContainsKey( id ) ) Stand( player, _hands[id] );
		else Finish( player, id, _data.Players[id].Stake );
		_hands.Remove( id );
	}

	// ------------------------------------------------------------------ bets

	CasinoPlayer Of( string id )
	{
		if ( !_data.Players.ContainsKey( id ) ) _data.Players[id] = new CasinoPlayer();
		return _data.Players[id];
	}

	bool Rich() => HasPlugin( "Economy" );
	long Least() => Rich() ? _config.MinBet : _config.MinItems + _config.MinItems % 2;
	long Most() => Rich() ? _config.MaxBet : Math.Max( Least(), _config.MaxItems - _config.MaxItems % 2 );

	string Sum( long amount, bool money )
	{
		if ( !money ) return Lang.Msg( "{0} {1}", $"{amount:#,0}", Lang.Name( _config.BetItem ) );
		var text = CallPlugin( "Economy", "format", amount.ToString() );
		return text != null ? text : $"{amount:#,0}";
	}

	string Signed( long amount, bool money ) => amount < 0 ? Lang.Msg( "-{0}", Sum( -amount, money ) ) : amount > 0 ? Lang.Msg( "+{0}", Sum( amount, money ) ) : Sum( 0, money );

	long Purse( RustPlayer p )
	{
		if ( !Rich() ) return CountItem( p, _config.BetItem );
		long have = 0;
		long.TryParse( CallPlugin( "Economy", "balance", p.SteamId ), out have );
		return have;
	}

	/// <summary>The bet a player sent, or -1 with the reason told.</summary>
	long ReadBet( RustPlayer p, string typed )
	{
		long bet = 0;
		if ( !long.TryParse( typed, out bet ) || bet < Least() || bet > Most() ) { Notify( p, Lang.Msg( "Bet {0} to {1}", Sum( Least(), Rich() ), Sum( Most(), Rich() ) ) ); return -1; }
		// half a Dollar does not exist: an odd bet would lose the half of x1.5 and x2.5
		if ( !Rich() && bet % 2 != 0 ) { Notify( p, /*lang*/ "Bet an even number" ); return -1; }
		_lastBet[p.SteamId] = bet;
		if ( !Ready( p ) ) return -1;
		if ( Purse( p ) < bet ) { Notify( p, Lang.Msg( "You need {0}", Sum( bet, Rich() ) ) ); return -1; }
		return bet;
	}

	/// <summary>Alive, with no other bet running.</summary>
	bool Ready( RustPlayer p )
	{
		if ( p.IsDead ) { Reply( p, /*lang*/ "Respawn first." ); return false; }
		if ( Of( p.SteamId ).Stake == null ) return true;
		Notify( p, _hands.ContainsKey( p.SteamId ) ? /*lang*/ "Finish your blackjack hand first" : /*lang*/ "One game at a time" );
		return false;
	}

	bool Take( RustPlayer p, long amount, bool money ) => money
		? CallPlugin( "Economy", "take", p.SteamId, amount.ToString() ) == "ok" : TakeItem( p, _config.BetItem, (int)amount );

	/// <summary>Writes the bet and what it will pay, then takes it; null when they cannot pay.</summary>
	CasinoStake Place( RustPlayer p, long bet, long payout )
	{
		var mine = Of( p.SteamId );
		var stake = new CasinoStake { Amount = bet, Money = Rich(), Payout = payout };
		mine.Stake = stake;
		SaveData( _data );
		if ( Take( p, bet, stake.Money ) ) return stake;
		mine.Stake = null;
		SaveData( _data );
		Notify( p, Lang.Msg( "You need {0}", Sum( bet, Rich() ) ) );
		return null;
	}

	void Count( string id, bool money, long net )
	{
		if ( money ) Of( id ).NetMoney += net; else Of( id ).NetItems += net;
		_session[id] = (_session.ContainsKey( id ) ? _session[id] : 0) + net;
	}

	/// <summary>Pays a finished bet, once; the player may be gone (money) or have no room (items: owed).</summary>
	void Finish( RustPlayer p, string id, CasinoStake stake )
	{
		var mine = Of( id );
		if ( mine.Stake != stake ) return;   // already paid: they left while the strip ran
		if ( stake.Payout < 0 ) stake.Payout = stake.Amount;   // never played to its end: the bet back
		mine.Stake = null;
		Count( id, stake.Money, stake.Payout - stake.Amount );
		if ( stake.Money ) mine.OwedMoney += stake.Payout; else mine.OwedItems += stake.Payout;
		PayOwed( p, id );
		SaveData( _data );
		if ( p == null || !p.IsValid ) return;
		if ( stake.Payout > stake.Amount )
			Notify( p, new PluginNotice { Id = "result", Title = Signed( stake.Payout - stake.Amount, stake.Money ), Text = /*lang*/ "You win", Icon = "casino", Color = Gold, Sound = stake.Payout >= stake.Amount * 5 ? "plugin_win" : "plugin_coins" } );
		if ( _config.AnnounceTimes > 0 && stake.Payout >= stake.Amount * _config.AnnounceTimes )
			Broadcast( Lang.Msg( "<b>{0}</b> won <color={1}>{2}</color> at the casino.", p.DisplayName, Gold, Sum( stake.Payout, stake.Money ) ) );
		if ( mine.OwedItems > 0 ) Notify( p, Lang.Msg( "{0} is waiting in /casino", Sum( mine.OwedItems, false ) ) );
	}

	/// <summary>Gives what the casino owes; the caller saves.</summary>
	void PayOwed( RustPlayer p, string id )
	{
		var mine = Of( id );
		if ( mine.OwedMoney > 0 && CallPlugin( "Economy", "give", id, mine.OwedMoney.ToString() ) == "ok" ) mine.OwedMoney = 0;
		if ( mine.OwedItems > 0 && p != null && p.IsValid && !p.IsDead && Playing( p ) == "" ) mine.OwedItems = Give( p, _config.BetItem, (int)Math.Min( mine.OwedItems, 100000 ) ) + Math.Max( 0, mine.OwedItems - 100000 );
	}

	void PayOwedMoney()
	{
		var paid = false;
		foreach ( var id in new List<string>( _data.Players.Keys ) )
			if ( _data.Players[id].OwedMoney > 0 ) { PayOwed( null, id ); paid = true; }
		if ( paid ) SaveData( _data );
	}

	// ------------------------------------------------------------------ commands and window

	void OnCasino( ChatCommand cmd )
	{
		var p = cmd.Player;
		var mine = Of( p.SteamId );
		if ( mine.OwedItems > 0 || mine.OwedMoney > 0 ) { PayOwed( p, p.SteamId ); SaveData( _data ); }
		var tab = cmd.Arg( 0 );
		var what = cmd.Arg( 1 );
		if ( tab == "wheel" ) { if ( what == "" ) Wheel( p ); else SpinWheel( p, what ); }
		else if ( tab == "blackjack" ) { if ( what == "" ) Blackjack( p ); else PlayBlackjack( p, what, cmd.Arg( 2 ) ); }
		else if ( tab == "flip" ) { if ( what == "" ) Flip( p ); else PlayFlip( p, what, cmd.Arg( 2 ) ); }
		else if ( tab == "slots" && what != "" ) SpinSlots( p, what );
		else Slots( p );
	}

	PluginMenu Window( RustPlayer p, string tab, string text, bool slider )
	{
		var mine = Of( p.SteamId );
		var net = Rich() ? mine.NetMoney : mine.NetItems;
		var session = _session.ContainsKey( p.SteamId ) ? _session[p.SteamId] : 0;
		var menu = new PluginMenu { Title = /*lang*/ "Casino", Icon = "casino", Color = Gold, Wide = true, KeepOpen = true, Text = text };
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Slots", Icon = "view_column", Command = "/casino slots", Selected = tab == "slots" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Lucky wheel", Icon = "track_changes", Command = "/casino wheel", Selected = tab == "wheel" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Blackjack", Icon = "style", Command = "/casino blackjack", Selected = tab == "blackjack" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Coin flip", Icon = "toll", Command = "/casino flip", Selected = tab == "flip" } );
		menu.Stats.Add( new PluginMenuStat { Label = Rich() ? /*lang*/ "Balance" : /*lang*/ "You carry", Value = Sum( Purse( p ), Rich() ), Icon = "payments" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "This session", Value = Signed( session, Rich() ), Color = session < 0 ? Red : Green, Icon = "timer" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "All time", Value = Signed( net, Rich() ), Color = net < 0 ? Red : Green, Icon = "history" } );
		if ( slider )
		{
			var bet = _lastBet.ContainsKey( p.SteamId ) ? Math.Clamp( _lastBet[p.SteamId], Least(), Most() ) : Least();
			menu.Fields.Add( new PluginMenuField { Id = "bet", Label = Rich() ? /*lang*/ "Bet" : Lang.Msg( "Bet ({0})", Lang.Name( _config.BetItem ) ), Type = "slider", Min = Least(), Max = Most(), Step = Rich() ? Math.Max( 1, _config.MinBet ) : 2, Value = bet.ToString() } );
		}
		menu.Footer = Rich() ? /*lang*/ "Game money only, never real money." : Lang.Msg( "Bets are in {0}. Never real money.", Lang.Name( _config.BetItem ) );
		return menu;
	}

	// ------------------------------------------------------------------ slots and wheel

	/// <summary>The place in a list of counts of a random symbol, each as likely as the next.</summary>
	int Draw( int[] counts )
	{
		var total = 0;
		foreach ( var c in counts ) total += c;
		var roll = Game.Random.Int( 0, total - 1 );
		var i = 0;
		while ( roll >= counts[i] ) { roll -= counts[i]; i++; }
		return i;
	}

	/// <summary>Where a symbol first sits on a strip made of these counts.</summary>
	int FirstOf( int[] counts, int symbol )
	{
		var at = 0;
		for ( var i = 0; i < symbol; i++ ) at += counts[i];
		return at;
	}

	float SpinLeft( RustPlayer p ) => _spinning.ContainsKey( p.SteamId ) ? Math.Max( 0f, _spinning[p.SteamId] - RealTime.Now ) : 0f;

	PluginReel SlotsReel()
	{
		var reel = new PluginReel { Title = /*lang*/ "Slots", Color = Gold, Seconds = SlotSeconds };
		for ( var i = 0; i < SlotSymbols.Length; i++ )
			for ( var n = 0; n < SlotCounts[i]; n++ ) reel.Items.Add( new PluginReelItem { Icon = SlotSymbols[i], Color = SlotColors[i] } );
		return reel;
	}

	PluginReel WheelReel()
	{
		var reel = new PluginReel { Title = /*lang*/ "Lucky wheel", Color = Gold, Seconds = WheelSeconds };
		for ( var i = 0; i < WheelSteps.Length; i++ )
			for ( var n = 0; n < WheelCounts[i]; n++ ) reel.Items.Add( new PluginReelItem { Icon = i == 0 ? "close" : "star", Label = Times( i ), Color = WheelColors[i] } );
		return reel;
	}

	/// <summary>The machine at rest is in its window; a spin runs there. <paramref name="refresh"/>: only for who still looks at it.</summary>
	void Slots( RustPlayer p, bool refresh = false )
	{
		var menu = Window( p, "slots", "", true );
		menu.Refresh = refresh;
		menu.Reel = SlotsReel();
		for ( var i = 0; i < 3; i++ ) menu.Reel.Stops.Add( FirstOf( SlotCounts, SlotCounts.Length - 1 ) );
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Spin", Icon = "play_arrow", Command = "/casino slots {bet}", Color = Gold, Wait = SpinLeft( p ) } );
		for ( var i = SlotPays.Length - 1; i >= 0; i-- )
			menu.Buttons.Add( new PluginMenuButton { Label = Lang.Msg( "3 {0}", Lang.Name( SlotSymbols[i] ) ), Note = $"x{SlotPays[i]}", Item = SlotSymbols[i], Group = /*lang*/ "Payouts: 93.9% of all bets come back", Color = SlotColors[i], Tooltip = Lang.Msg( "{0} of the 20 symbols on each reel", SlotCounts[i] ) } );
		menu.Buttons.Add( new PluginMenuButton { Label = Lang.Msg( "2 {0}", Lang.Name( SlotSymbols[0] ) ), Note = "x1", Item = SlotSymbols[0], Group = /*lang*/ "Payouts: 93.9% of all bets come back", Color = SlotColors[0], Tooltip = /*lang*/ "Your bet back" } );
		ShowMenu( p, menu );
	}

	void SpinSlots( RustPlayer p, string typed )
	{
		var bet = ReadBet( p, typed );
		if ( bet < 0 ) return;
		var reel = SlotsReel();
		var first = Draw( SlotCounts );
		var second = Draw( SlotCounts );
		var third = Draw( SlotCounts );
		reel.Stops.Add( FirstOf( SlotCounts, first ) );
		reel.Stops.Add( FirstOf( SlotCounts, second ) );
		reel.Stops.Add( FirstOf( SlotCounts, third ) );
		var cheap = (first == 0 ? 1 : 0) + (second == 0 ? 1 : 0) + (third == 0 ? 1 : 0);
		var payout = first == second && second == third ? bet * SlotPays[first] : cheap == 2 ? bet : 0;
		Run( p, reel, bet, payout, "slots" );
	}

	void Wheel( RustPlayer p, bool refresh = false )
	{
		var menu = Window( p, "wheel", /*lang*/ "40 segments, each as likely as the next. 95% of all bets come back to the players.", true );
		menu.Refresh = refresh;
		menu.Reel = WheelReel();
		menu.Reel.Stops.Add( FirstOf( WheelCounts, WheelCounts.Length - 1 ) );
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Spin", Icon = "play_arrow", Command = "/casino wheel {bet}", Color = Gold, Wait = SpinLeft( p ) } );
		for ( var i = WheelSteps.Length - 1; i >= 0; i-- )
			menu.Buttons.Add( new PluginMenuButton { Label = Times( i ), Note = $"{WheelCounts[i] * 2.5f:0.#} %", Icon = "circle", Group = /*lang*/ "Segments", Color = WheelColors[i], Tooltip = Lang.Msg( "{0} of the 40 segments", WheelCounts[i] ) } );
		ShowMenu( p, menu );
	}

	string Times( int step ) => $"x{WheelSteps[step] / 10f:0.#}";

	void SpinWheel( RustPlayer p, string typed )
	{
		var bet = ReadBet( p, typed );
		if ( bet < 0 ) return;
		var reel = WheelReel();
		var step = Draw( WheelCounts );
		reel.Stops.Add( FirstOf( WheelCounts, step ) );
		Run( p, reel, bet, bet * WheelSteps[step] / 10, "wheel" );
	}

	/// <summary>Takes the bet, plays the strip, then pays.</summary>
	void Run( RustPlayer p, PluginReel reel, long bet, long payout, string tab )
	{
		var stake = Place( p, bet, payout );
		if ( stake == null ) return;
		reel.Result = payout > bet ? Lang.Msg( "<color={0}>{1}</color>", Gold, Signed( payout - bet, stake.Money ) ) : payout > 0 ? /*lang*/ "Your bet back" : /*lang*/ "Nothing this time";
		PlaySound( p, "plugin_chips" );
		ShowReel( p, reel );
		var id = p.SteamId;
		_spinning[id] = RealTime.Now + reel.Seconds;
		if ( tab == "slots" ) Slots( p, true ); else Wheel( p, true );
		After( reel.Seconds, () =>
		{
			if ( Of( id ).Stake != stake ) return;
			_spinning.Remove( id );
			Finish( p, id, stake );
			if ( p == null || !p.IsValid || p.IsDead ) return;
			if ( tab == "slots" ) Slots( p, true ); else Wheel( p, true );
		} );
	}

	// ------------------------------------------------------------------ blackjack

	int Value( List<int> cards )
	{
		var total = 0;
		var aces = 0;
		foreach ( var c in cards )
		{
			var rank = c % 13;
			total += rank == 0 ? 11 : Math.Min( 10, rank + 1 );
			if ( rank == 0 ) aces++;
		}
		while ( total > 21 && aces > 0 ) { total -= 10; aces--; }
		return total;
	}

	string Card( int card )
	{
		var ranks = new string[] { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };
		var suits = new string[] { "♠", "♥", "♦", "♣" };
		var suit = card / 13;
		return $"<color={(suit == 1 || suit == 2 ? Red : "#ffffff")}>{ranks[card % 13]}{suits[suit]}</color>";
	}

	string Cards( List<int> cards, bool hideSecond )
	{
		var text = "";
		for ( var i = 0; i < cards.Count; i++ ) text += (i > 0 ? "   " : "") + (hideSecond && i == 1 ? "<color=#777777>?</color>" : Card( cards[i] ));
		return $"<size=36><b>{text}</b></size>";
	}

	void Deal( CasinoHand hand, List<int> to )
	{
		var i = Game.Random.Int( 0, hand.Deck.Count - 1 );
		to.Add( hand.Deck[i] );
		hand.Deck.RemoveAt( i );
	}

	void Blackjack( RustPlayer p )
	{
		var id = p.SteamId;
		var hand = _hands.ContainsKey( id ) ? _hands[id] : null;
		if ( hand == null )
		{
			var start = Window( p, "blackjack", /*lang*/ "Closest to 21 wins. The dealer stands on 17, a blackjack pays 3 to 2.", true );
			start.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Deal", Icon = "style", Command = "/casino blackjack deal {bet}", Color = Gold } );
			ShowMenu( p, start );
			return;
		}
		var shown = new List<int>();
		shown.Add( hand.Dealer[0] );
		var dealer = hand.Over ? Value( hand.Dealer ) : Value( shown );
		var text = Lang.Msg( "Dealer  <b>{0}</b>\n{1}\n\nYou  <b>{2}</b>\n{3}", dealer, Cards( hand.Dealer, !hand.Over ), Value( hand.Mine ), Cards( hand.Mine, false ) );
		if ( hand.Over ) text = Lang.Msg( "{0}\n\n{1}", text, hand.Result );
		var menu = Window( p, "blackjack", text, hand.Over );
		if ( hand.Over )
		{
			_hands.Remove( id );
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Deal again", Icon = "style", Command = "/casino blackjack deal {bet}", Color = Gold } );
		}
		else
		{
			var bet = Of( id ).Stake.Amount;
			var money = Of( id ).Stake.Money;
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Hit", Icon = "add", Command = "/casino blackjack hit", Color = Green } );
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Stay", Icon = "pan_tool", Command = "/casino blackjack stand" } );
			if ( hand.Mine.Count == 2 && money == Rich() )
				menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Double", Note = Sum( bet, money ), Icon = "looks_two", Command = "/casino blackjack double", Color = Gold, Disabled = Purse( p ) < bet, Tooltip = /*lang*/ "Twice the bet, one last card" } );
			menu.Footer = Lang.Msg( "Bet: <b>{0}</b>. If you leave the server, you stand.", Sum( bet, money ) );
		}
		ShowMenu( p, menu );
	}

	void PlayBlackjack( RustPlayer p, string what, string typed )
	{
		var id = p.SteamId;
		if ( what == "deal" )
		{
			var bet = ReadBet( p, typed );
			if ( bet < 0 || Place( p, bet, -1 ) == null ) return;
			var fresh = new CasinoHand();
			for ( var c = 0; c < 52; c++ ) fresh.Deck.Add( c );
			Deal( fresh, fresh.Mine );
			Deal( fresh, fresh.Dealer );
			Deal( fresh, fresh.Mine );
			Deal( fresh, fresh.Dealer );
			_hands[id] = fresh;
			PlaySound( p, "plugin_cards" );
			if ( Value( fresh.Mine ) == 21 || Value( fresh.Dealer ) == 21 ) EndHand( p, fresh );
			Blackjack( p );
			return;
		}
		var hand = _hands.ContainsKey( id ) ? _hands[id] : null;
		var stake = Of( id ).Stake;
		if ( hand == null || hand.Over || stake == null ) { Blackjack( p ); return; }
		if ( what == "hit" || what == "double" ) PlaySound( p, "plugin_cards" );
		if ( what == "hit" )
		{
			Deal( hand, hand.Mine );
			if ( Value( hand.Mine ) > 21 ) EndHand( p, hand );
			else if ( Value( hand.Mine ) == 21 ) Stand( p, hand );
		}
		else if ( what == "stand" ) Stand( p, hand );
		else if ( what == "double" && hand.Mine.Count == 2 && stake.Money == Rich() )
		{
			var more = stake.Amount;
			if ( p.IsDead || Purse( p ) < more ) { Notify( p, Lang.Msg( "You need {0}", Sum( more, stake.Money ) ) ); return; }
			stake.Amount += more;
			SaveData( _data );
			if ( !Take( p, more, stake.Money ) ) { stake.Amount -= more; SaveData( _data ); return; }
			Deal( hand, hand.Mine );
			if ( Value( hand.Mine ) > 21 ) EndHand( p, hand ); else Stand( p, hand );
		}
		Blackjack( p );
	}

	/// <summary>The dealer draws to 17, then the hands are compared.</summary>
	void Stand( RustPlayer p, CasinoHand hand )
	{
		while ( Value( hand.Dealer ) < 17 ) Deal( hand, hand.Dealer );
		EndHand( p, hand );
	}

	void EndHand( RustPlayer p, CasinoHand hand )
	{
		var stake = Of( p.SteamId ).Stake;
		var mine = Value( hand.Mine );
		var dealer = Value( hand.Dealer );
		// both only when dealt: the dealer looks at his two cards before the player plays
		var natural = mine == 21 && hand.Mine.Count == 2;
		var dealerNatural = dealer == 21 && hand.Dealer.Count == 2;
		hand.Over = true;
		stake.Payout = 0;
		if ( mine > 21 ) hand.Result = Lang.Msg( "<color={0}>Bust</color>", Red );
		else if ( natural && !dealerNatural ) { stake.Payout = stake.Amount * 5 / 2; hand.Result = Lang.Msg( "<color={0}>Blackjack</color>", Gold ); }
		else if ( dealerNatural && !natural ) hand.Result = Lang.Msg( "<color={0}>Dealer's blackjack</color>", Red );
		else if ( dealer > 21 || mine > dealer ) { stake.Payout = stake.Amount * 2; hand.Result = Lang.Msg( "<color={0}>You win</color>", Green ); }
		else if ( mine == dealer ) { stake.Payout = stake.Amount; hand.Result = /*lang*/ "Push: your bet back"; }
		else hand.Result = Lang.Msg( "<color={0}>Dealer wins</color>", Red );
		hand.Result = Lang.Msg( "<size=22><b>{0}</b>  {1}</size>", Lang.Phrase( hand.Result ), Signed( stake.Payout - stake.Amount, stake.Money ) );
		Finish( p, p.SteamId, stake );
	}

	// ------------------------------------------------------------------ coin flip

	int SeatOf( string id )
	{
		if ( !_seats.Contains( id ) ) _seats.Add( id );
		return _seats.IndexOf( id );
	}

	/// <summary>The challenge this player can answer.</summary>
	CasinoOffer OfferTo( string id ) => In( _offers, id );

	CasinoOffer In( Dictionary<string, CasinoOffer> table, string id )
	{
		if ( !table.ContainsKey( id ) ) return null;
		if ( table[id].Until > RealTime.Now && table[id].Money == Rich() ) return table[id];
		table.Remove( id );
		return null;
	}

	void Flip( RustPlayer p, bool refresh = false )
	{
		var menu = Window( p, "flip", /*lang*/ "Both players put up the same stake, the winner takes it all. Pick a bet, then a player.", true );
		menu.Refresh = refresh;
		var offer = OfferTo( p.SteamId );
		var from = offer != null ? FindPlayer( offer.From ) : null;
		if ( from != null )
		{
			menu.Buttons.Add( new PluginMenuButton { Label = Lang.Msg( "Flip against {0}", from.DisplayName ), Description = /*lang*/ "Accept the challenge", Note = Sum( offer.Amount, offer.Money ), Icon = "check", Group = /*lang*/ "Challenge", Color = Green, Command = $"/casino flip accept {offer.Amount}" } );
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Refuse", Icon = "close", Group = /*lang*/ "Challenge", Color = Red, Command = "/casino flip refuse" } );
		}
		var alone = true;
		foreach ( var other in Players )
		{
			if ( other == p ) continue;
			alone = false;
			menu.Buttons.Add( new PluginMenuButton { Label = other.DisplayName, Icon = "person", Group = /*lang*/ "Challenge a player", Command = $"/casino flip {SeatOf( other.SteamId )} {{bet}}" } );
		}
		if ( alone ) menu.Text = /*lang*/ "Nobody else is online.";
		ShowMenu( p, menu );
	}

	void PlayFlip( RustPlayer p, string what, string typed )
	{
		if ( what == "refuse" )
		{
			var refused = OfferTo( p.SteamId );
			var asker = refused != null ? FindPlayer( refused.From ) : null;
			if ( asker != null ) Notify( asker, Lang.Msg( "{0} refused your coin flip", p.DisplayName ) );
			_offers.Remove( p.SteamId );
			if ( typed != "quiet" ) Flip( p );   // refused from the notice: no window
			return;
		}
		if ( what == "accept" ) { Accept( p, typed ); return; }
		var seat = -1;
		if ( !int.TryParse( what, out seat ) || seat < 0 || seat >= _seats.Count ) { Flip( p ); return; }
		var target = FindPlayer( _seats[seat] );
		if ( target == null || target == p ) { Flip( p ); return; }
		var bet = ReadBet( p, typed );
		if ( bet < 0 ) return;
		// one challenge out at a time, and nobody's window taken over by a second one
		foreach ( var table in new Dictionary<string, CasinoOffer>[] { _offers, _unseen } )
			foreach ( var id in new List<string>( table.Keys ) )
				if ( In( table, id ) != null && table[id].From == p.SteamId ) { Notify( p, /*lang*/ "Your last challenge is still open" ); return; }
		var ignored = IsIgnoring( target, p );
		if ( OfferTo( target.SteamId ) != null || (ignored && In( _unseen, target.SteamId ) != null) ) { Notify( p, Lang.Msg( "{0} already has a challenge", target.DisplayName ) ); return; }
		(ignored ? _unseen : _offers)[target.SteamId] = new CasinoOffer { From = p.SteamId, Amount = bet, Money = Rich(), Until = RealTime.Now + OfferSeconds };
		if ( !ignored ) Notify( target, new PluginNotice { Id = "offer", Title = Lang.Msg( "Coin flip: {0}", Sum( bet, Rich() ) ), Text = Lang.Msg( "{0} challenges you", p.DisplayName ), Icon = "toll", Color = Gold, Seconds = OfferSeconds, Accept = $"/casino flip accept {bet}", Refuse = "/casino flip refuse quiet", Sound = "plugin_coin" } );
		Notify( p, Lang.Msg( "Challenge sent to {0}", target.DisplayName ) );
	}

	void Accept( RustPlayer p, string typed )
	{
		var offer = OfferTo( p.SteamId );
		var from = offer != null ? FindPlayer( offer.From ) : null;
		// the amount they saw on the button, not one sent since
		if ( from == null || offer.Amount.ToString() != typed ) { Notify( p, /*lang*/ "That challenge is over" ); Flip( p ); return; }
		if ( !Ready( p ) ) return;
		if ( Purse( p ) < offer.Amount ) { Notify( p, Lang.Msg( "You need {0}", Sum( offer.Amount, offer.Money ) ) ); return; }
		_offers.Remove( p.SteamId );
		if ( from.IsDead || Of( from.SteamId ).Stake != null || Purse( from ) < offer.Amount ) { Notify( p, Lang.Msg( "{0} cannot play now", from.DisplayName ) ); return; }

		var heads = Game.Random.Int( 0, 1 ) == 0;   // heads: the challenger
		var his = Place( from, offer.Amount, offer.Amount );   // his bet back until both have paid
		if ( his == null ) { Notify( p, Lang.Msg( "{0} cannot play now", from.DisplayName ) ); return; }
		var mine = Place( p, offer.Amount, heads ? 0 : offer.Amount * 2 );
		if ( mine == null ) { Finish( from, from.SteamId, his ); return; }
		his.Payout = heads ? offer.Amount * 2 : 0;
		SaveData( _data );

		var reel = new PluginReel { Title = /*lang*/ "Coin flip", Color = Gold, Seconds = FlipSeconds };
		reel.Items.Add( new PluginReelItem { Icon = "toll", Label = from.DisplayName, Color = Gold } );
		reel.Items.Add( new PluginReelItem { Icon = "toll", Label = p.DisplayName, Color = "#4b9fff" } );
		reel.Stops.Add( heads ? 0 : 1 );
		reel.Result = Lang.Msg( "<color={0}>{1}</color> takes {2}", Gold, heads ? from.DisplayName : p.DisplayName, Sum( offer.Amount * 2, offer.Money ) );
		ShowReel( from, reel );
		ShowReel( p, reel );
		var fromId = from.SteamId;
		var id = p.SteamId;
		After( FlipSeconds, () =>
		{
			Finish( from, fromId, his );
			Finish( p, id, mine );
			if ( p != null && p.IsValid && !p.IsDead ) Flip( p, true );
			if ( from != null && from.IsValid && !from.IsDead ) Flip( from, true );
			var loser = heads ? p : from;
			var winner = heads ? from : p;
			if ( loser == null || !loser.IsValid || winner == null || !winner.IsValid ) return;
			Notify( loser, new PluginNotice { Id = "result", Title = Lang.Msg( "-{0}", Sum( offer.Amount, offer.Money ) ), Text = Lang.Msg( "{0} takes it", winner.DisplayName ), Icon = "toll", Color = Red, Seconds = 12,
				Accept = $"/casino flip {SeatOf( winner.SteamId )} {offer.Amount}", AcceptText = /*lang*/ "Rematch", RefuseText = /*lang*/ "Enough" } );
		} );
	}
}
