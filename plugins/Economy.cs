// Economy: money for every player, earned by playing (a payday every 10 minutes online), by gathering and by killing other
// players, spent in a shop and sent to other players.
//   /eco                       your balance and the menu: Shop, Sell, Pay, Cash, Richest, Settings
//   /eco settings              each player: the balance on the HUD, the payday bar and its sound, on or off
//   /shop                      buy items (or the "Shop" button of the inventory screen)
//   /sell                      sell what you carry back to the shop, at its sell price
//   /pay [player] [amount]     send money; without a player, a menu of the players online with an amount to type
//   /withdraw [amount]         take money out as Dollars: bills to hand over, stash, lose or steal
//   /deposit [amount]          put the Dollars you carry back on your balance, all of them without an amount
//   /balance                   your balance in the chat;   /richest   the ten richest players
//   /eco give|take|set <player> <amount>    admins
// The HUD shows your balance and a bar filling up to the next payday.
// Prices, rewards and the shop's items are in plugins/config/Economy.json; balances in plugins/data/Economy.json.
// Other plugins can use this money: CallPlugin( "Economy", "balance" | "take" | "give", steamId, amount ).
// It also shows most of what a plugin's windows can do: side tabs, figures, tiles, prices, greyed buttons, tooltips, a form.
// Install: copy this file into the server's data folder, plugins/Economy.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class ShopItem
{
	/// <summary>Item name, as in the admin menu.</summary>
	public string Item { get; set; } = "";
	/// <summary>How many one purchase gives.</summary>
	public int Amount { get; set; } = 1;
	/// <summary>Price of one purchase; 0: not sold.</summary>
	public long Price { get; set; }
	/// <summary>What the shop pays for the same amount; 0: it does not buy it.</summary>
	public long SellPrice { get; set; }
	public string Category { get; set; } = "Resources";
}

public class EconomyConfig
{
	/// <summary>Written before every amount.</summary>
	public string Currency { get; set; } = "$";
	/// <summary>The item /withdraw gives, one for each 1 of the balance; empty: the money never leaves the balance.</summary>
	public string CashItem { get; set; } = "Dollar";
	public long StartingBalance { get; set; } = 100;
	/// <summary>Money given every PaydayMinutes to each player online; 0: no payday.</summary>
	public long PaydayAmount { get; set; } = 25;
	public float PaydayMinutes { get; set; } = 10f;
	/// <summary>Money for every 100 resources gathered (wood, ore, meat...).</summary>
	public long GatherPer100 { get; set; } = 4;
	/// <summary>Money for killing another player.</summary>
	public long KillReward { get; set; } = 30;
	public List<ShopItem> Shop { get; set; } = new List<ShopItem>
	{
		S( "Wood", 500, 40, 10, "Resources" ), S( "Stones", 500, 50, 12, "Resources" ), S( "Metal Fragments", 100, 60, 15, "Resources" ),
		S( "Low Quality Metal", 20, 90, 25, "Resources" ), S( "Sulfur", 100, 70, 18, "Resources" ), S( "Cloth", 50, 45, 10, "Resources" ),
		S( "Leather", 30, 45, 10, "Resources" ), S( "Gunpowder", 50, 120, 30, "Resources" ),
		S( "Hunting Bow", 1, 60, 0, "Weapons" ), S( "Pipe Shotgun", 1, 150, 0, "Weapons" ), S( "Revolver", 1, 220, 0, "Weapons" ),
		S( "P250", 1, 350, 0, "Weapons" ), S( "MP5A4", 1, 900, 0, "Weapons" ), S( "M4", 1, 1500, 0, "Weapons" ),
		S( "Arrow", 20, 30, 0, "Ammo" ), S( "Shotgun Shells", 20, 60, 0, "Ammo" ), S( "9mm Ammo", 50, 90, 0, "Ammo" ), S( "556 Ammo", 50, 140, 0, "Ammo" ),
		S( "Bandage", 5, 25, 0, "Medical" ), S( "Small Medkit", 3, 60, 0, "Medical" ), S( "Large Medkit", 2, 110, 0, "Medical" ),
		S( "Anti-Radiation Pills", 5, 50, 0, "Medical" ), S( "Cooked Chicken Breast", 5, 25, 0, "Medical" ),
		S( "Hatchet", 1, 80, 0, "Tools" ), S( "Pick Axe", 1, 120, 0, "Tools" ), S( "Sleeping Bag", 1, 30, 0, "Tools" ),
		S( "Camp Fire", 1, 20, 0, "Tools" ), S( "Furnace", 1, 150, 0, "Tools" ), S( "Wood Storage Box", 1, 40, 0, "Tools" ),
		S( "Wood Planks", 20, 50, 0, "Building" ), S( "Wooden Door", 1, 60, 0, "Building" ), S( "Metal Door", 1, 250, 0, "Building" ),
		S( "Explosive Charge", 1, 2500, 0, "Building" ),
	};

	static ShopItem S( string item, int amount, long price, long sell, string category ) =>
		new ShopItem { Item = item, Amount = amount, Price = price, SellPrice = sell, Category = category };
}

/// <summary>What one player wants to see and hear.</summary>
public class EconomyPrefs
{
	public bool Balance { get; set; } = true;
	public bool Bar { get; set; } = true;
	public bool Sound { get; set; } = true;
}

public class EconomyData
{
	/// <summary>SteamID → settings of the players who changed them.</summary>
	public Dictionary<string, EconomyPrefs> Prefs { get; set; } = new Dictionary<string, EconomyPrefs>();
	/// <summary>SteamID → balance.</summary>
	public Dictionary<string, long> Balances { get; set; } = new Dictionary<string, long>();
	/// <summary>SteamID → last name seen, for the richest list.</summary>
	public Dictionary<string, string> Names { get; set; } = new Dictionary<string, string>();
}

public class Economy : RustPlugin
{
	const long MaxAmount = 1_000_000_000;

	public override string Description => "Money earned by playing, gathering and kills, a shop to buy and sell, payments between players. /eco";

	EconomyConfig _config;
	EconomyData _data;
	bool _dirty;
	float _sincePayday;
	/// <summary>RealTime of the next payday: the windows count down to it.</summary>
	float _nextPayday;
	/// <summary>Resources gathered since the last coin, per SteamID (kept in memory only).</summary>
	Dictionary<string, int> _gathered = new Dictionary<string, int>();

	/// <summary>"killer victim" → when that kill last paid: the same victim pays every 30 minutes.</summary>
	Dictionary<string, float> _kills = new Dictionary<string, float>();

	public override string TileNote( RustPlayer player ) => Money( Balance( player ) );

	public override void OnLoaded()
	{
		_config = LoadConfig<EconomyConfig>();
		_data = LoadData<EconomyData>();
		_nextPayday = RealTime.Now + PaydaySeconds();
		AddCommand( "eco", OnEco, "Your money and the economy menu", false, "[settings | give | take | set]" );
		AddTile( new PluginTile { Label = "Shop", Command = "/shop", Icon = "storefront", Category = "Money", Description = "Buy, sell and pay" } );
		AddPlayerAction( "Pay", "/pay {id}", "payments" );
		AddCommand( "shop", OnShop, "Buy items" );
		AddCommand( "sell", OnSell, "Sell items to the shop" );
		AddCommand( "pay", OnPay, "Send money to a player", false, "<player> <amount>" );
		if ( _config.CashItem != "" && ItemImage( _config.CashItem ) == "" )
		{
			Log.Warning( $"[Economy] no item called '{_config.CashItem}': no cash" );
			_config.CashItem = "";
		}
		if ( _config.CashItem != "" )
		{
			AddCommand( "withdraw", OnWithdraw, "Take money out as cash", false, "<amount>" );
			AddCommand( "deposit", OnDeposit, "Put your cash on your balance", false, "[amount]" );
		}
		AddCommand( "balance", c => Reply( c.Player, $"You have <b>{Money( Balance( c.Player ) )}</b>." ), "Your balance" );
		AddCommand( "richest", c => Richest( c.Player ), "The ten richest players" );
		foreach ( var p in Players ) Welcome( p );
		// payday and the HUD every 10 s, the file at most every 30 s
		Every( 10f, Tick );
		Every( 30f, () => { if ( _dirty ) { _dirty = false; SaveData( _data ); } } );
	}

	public override void OnUnloaded()
	{
		if ( _dirty ) SaveData( _data );
	}

	public override void OnPlayerConnected( RustPlayer player ) => Welcome( player );

	void Welcome( RustPlayer p )
	{
		if ( !_data.Balances.ContainsKey( p.SteamId ) ) { _data.Balances[p.SteamId] = _config.StartingBalance; _dirty = true; }
		_data.Names[p.SteamId] = p.DisplayName;
		SetButton( p, "shop", "Shop", "/shop" );   // keys 1 to 4 are taken by Creative, Give, Remover/Arena and Kits
		Hud( p );
	}

	// ------------------------------------------------------------------ money

	long Balance( RustPlayer p ) => p != null && _data.Balances.ContainsKey( p.SteamId ) ? _data.Balances[p.SteamId] : 0;

	void Add( RustPlayer p, long amount )
	{
		if ( p == null || amount == 0 ) return;
		_data.Balances[p.SteamId] = Math.Clamp( Balance( p ) + amount, 0, MaxAmount );
		_dirty = true;
		Hud( p );
	}

	EconomyPrefs Prefs( RustPlayer p ) => _data.Prefs.ContainsKey( p.SteamId ) ? _data.Prefs[p.SteamId] : new EconomyPrefs();

	float PaydaySeconds() => Math.Max( 0.5f, _config.PaydayMinutes ) * 60f;

	/// <summary>The money of other plugins: "balance", "take" ("ok" or "poor"), "give" and "format". Players offline too.</summary>
	public override string OnPluginCall( string method, string[] args )
	{
		if ( args.Length == 0 ) return null;
		if ( method == "format" )
		{
			long shown = 0;
			return long.TryParse( args[0], out shown ) ? Money( shown ) : null;
		}
		var id = args[0];
		var have = _data.Balances.ContainsKey( id ) ? _data.Balances[id] : _config.StartingBalance;
		if ( method == "balance" ) return have.ToString();
		var amount = args.Length > 1 ? ParseAmount( args[1] ) : -1;
		if ( (method != "take" && method != "give") || amount < 0 ) return null;
		if ( method == "take" && have < amount ) return "poor";
		_data.Balances[id] = Math.Clamp( method == "take" ? have - amount : have + amount, 0, MaxAmount );
		_dirty = false;
		SaveData( _data );   // the other plugin saves its half at once too
		Hud( FindPlayer( id ) );
		return "ok";
	}

	string Money( long amount ) => $"{_config.Currency}{amount:#,0}";

	/// <summary>A number a player typed: 1 to the maximum, or -1.</summary>
	static long ParseAmount( string text )
	{
		long n = 0;
		return long.TryParse( text, out n ) && n > 0 && n <= MaxAmount ? n : -1;
	}

	/// <summary>"/pay Bob the Builder 50": the amount is the last word, the name all those before it.</summary>
	static string NameIn( string[] args, int from )
	{
		var name = "";
		for ( var i = from; i < args.Length - 1; i++ ) name += (name == "" ? "" : " ") + args[i];
		return name;
	}

	void Tick()
	{
		_sincePayday += 10f;
		if ( _config.PaydayAmount > 0 && _sincePayday >= PaydaySeconds() )
		{
			_sincePayday = 0f;
			_nextPayday = RealTime.Now + PaydaySeconds();
			foreach ( var p in Players )
			{
				Add( p, _config.PaydayAmount );
				Notify( p, new PluginNotice { Title = "Payday", Text = $"+{Money( _config.PaydayAmount )}", Icon = "payments", Color = "#ccff00", Sound = Prefs( p ).Sound ? "plugin_coin" : "", Seconds = 4f } );
			}
		}
		foreach ( var p in Players ) Hud( p );
	}

	/// <summary>Balance in the top right corner, with a bar filling up to the next payday; the player can hide either.</summary>
	void Hud( RustPlayer p )
	{
		if ( p == null ) return;
		var prefs = Prefs( p );
		var bar = _config.PaydayAmount > 0 && prefs.Bar;
		var text = prefs.Balance ? $"<b>{Money( Balance( p ) )}</b>" : "";
		if ( !bar && !prefs.Balance ) RemoveHudText( p, "money" );
		else if ( !bar ) SetHudText( p, "money", text );
		else SetHudBar( p, "money", text, _sincePayday / PaydaySeconds(), "#ccff00" );
	}

	public override int? OnGather( RustPlayer player, ItemDefinition item, int amount )
	{
		if ( _config.GatherPer100 <= 0 || amount <= 0 || Playing( player ) != "" ) return null;   // a mini-game's trees cost nothing to fell
		var key = player.SteamId;
		var total = (_gathered.ContainsKey( key ) ? _gathered[key] : 0) + amount;
		if ( total >= 100 )
		{
			Add( player, total / 100 * _config.GatherPer100 );
			total %= 100;
		}
		_gathered[key] = total;
		return null;
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		if ( _config.KillReward <= 0 || info.Attacker == null ) return;
		var killer = info.Attacker.Components.GetInAncestorsOrSelf<RustPlayer>();
		// not a mini-game's kill, a fresh spawn nor a teammate: no money to farm
		if ( killer == null || killer == player || Playing( player ) != "" || player.LifeSeconds < 120f || TeamOf( killer.SteamId ).Contains( player.SteamId ) ) return;
		if ( CallPlugin( "Clans", "same", killer.SteamId, player.SteamId ) == "yes" ) return;
		var key = $"{killer.SteamId} {player.SteamId}";
		if ( _kills.ContainsKey( key ) && RealTime.Now - _kills[key] < 1800f ) return;
		_kills[key] = RealTime.Now;
		Add( killer, _config.KillReward );
		Notify( killer, new PluginNotice { Title = $"+{Money( _config.KillReward )}", Text = $"Killed {player.DisplayName}", Icon = "payments", Color = "#ccff00", Sound = "plugin_coin", Seconds = 4f } );
	}

	// ------------------------------------------------------------------ menus

	/// <summary>The parts of the economy as tabs: every window of the plugin starts with them.</summary>
	List<PluginMenuButton> Tabs( string on )
	{
		var tabs = new List<PluginMenuButton>
		{
			new PluginMenuButton { Label = "Shop", Icon = "storefront", Command = "/shop", Selected = on == "shop" },
			new PluginMenuButton { Label = "Sell", Icon = "sell", Command = "/sell", Selected = on == "sell" },
			new PluginMenuButton { Label = "Pay", Icon = "send", Command = "/pay", Selected = on == "pay" },
		};
		if ( _config.CashItem != "" ) tabs.Add( new PluginMenuButton { Label = "Cash", Icon = "local_atm", Command = "/withdraw", Selected = on == "cash" } );
		tabs.Add( new PluginMenuButton { Label = "Richest", Icon = "emoji_events", Command = "/richest", Selected = on == "richest" } );
		tabs.Add( new PluginMenuButton { Label = "Settings", Icon = "settings", Command = "/eco settings", Selected = on == "settings" } );
		return tabs;
	}

	PluginMenu Window( RustPlayer p, string tab, string text )
	{
		var menu = new PluginMenu { Title = "Economy", Icon = "payments", Color = "#ccff00", Wide = true, Tabs = Tabs( tab ), Text = text, KeepOpen = true };
		menu.Stats.Add( new PluginMenuStat { Label = "Balance", Value = Money( Balance( p ) ), Icon = "account_balance_wallet", Color = "#ccff00" } );
		var rank = 1;
		foreach ( var id in _data.Balances.Keys ) if ( _data.Balances[id] > Balance( p ) ) rank++;
		menu.Stats.Add( new PluginMenuStat { Label = "Rank", Value = $"#{rank}", Icon = "leaderboard" } );
		if ( _config.PaydayAmount > 0 )
			menu.Stats.Add( new PluginMenuStat { Label = $"Payday in {(int)Math.Max( 1f, MathF.Ceiling( (_nextPayday - RealTime.Now) / 60f ) )} min", Value = $"+{Money( _config.PaydayAmount )}", Icon = "schedule" } );
		return menu;
	}

	void OnEco( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length == 0 ) { Shop( p ); return; }
		var part = cmd.Arg( 0 );
		if ( part == "settings" || part == "money" || part == "bar" || part == "sound" )
		{
			if ( part != "settings" && (cmd.Arg( 1 ) == "on" || cmd.Arg( 1 ) == "off") ) Change( p, part, cmd.Arg( 1 ) == "on" );
			Settings( p );
			return;
		}
		if ( !IsAdmin( p ) ) { Reply( p, "/eco give, take and set are for admins." ); return; }
		var target = cmd.Args.Length > 2 ? FindPlayer( NameIn( cmd.Args, 1 ) ) : null;
		// set also takes 0; a missing or wrong amount never touches the balance
		var amount = cmd.Args.Length > 2 ? (cmd.Arg( 0 ) == "set" && cmd.Args[cmd.Args.Length - 1] == "0" ? 0 : ParseAmount( cmd.Args[cmd.Args.Length - 1] )) : -1;
		if ( target == null || amount < 0 ) { Reply( p, "/eco give|take|set <player> <amount>" ); return; }
		if ( cmd.Arg( 0 ) == "give" ) Add( target, amount );
		else if ( cmd.Arg( 0 ) == "take" ) Add( target, -amount );
		else if ( cmd.Arg( 0 ) == "set" ) Add( target, amount - Balance( target ) );
		else { Reply( p, "/eco give|take|set <player> <amount>" ); return; }
		Reply( p, $"{target.DisplayName} now has <b>{Money( Balance( target ) )}</b>." );
	}

	/// <summary>Saved at once, and the HUD follows without waiting for the next tick.</summary>
	void Change( RustPlayer p, string part, bool on )
	{
		var prefs = Prefs( p );
		if ( part == "money" ) prefs.Balance = on;
		else if ( part == "bar" ) prefs.Bar = on;
		else prefs.Sound = on;
		_data.Prefs[p.SteamId] = prefs;
		_dirty = false;
		SaveData( _data );
		Hud( p );
	}

	void Settings( RustPlayer p )
	{
		var prefs = Prefs( p );
		var menu = Window( p, "settings", "Only for you. Saved for your next visits." );
		menu.Buttons.Add( Switch( "Balance", "Your money in the top right corner", "money", prefs.Balance ) );
		if ( _config.PaydayAmount > 0 )
		{
			menu.Buttons.Add( Switch( "Payday bar", "Fills up to the next payday, in the top right corner", "bar", prefs.Bar ) );
			menu.Buttons.Add( Switch( "Payday sound", "The coins when you are paid", "sound", prefs.Sound ) );
		}
		ShowMenu( p, menu );
	}

	static PluginMenuButton Switch( string label, string about, string part, bool on ) =>
		new PluginMenuButton { Label = label, Description = about, Icon = on ? "check_box" : "check_box_outline_blank", Note = on ? "On" : "Off", Command = $"/eco {part} {(on ? "off" : "on")}", Selected = on };

	void OnShop( ChatCommand cmd )
	{
		if ( cmd.Arg( 0 ) == "buy" ) Buy( cmd.Player, cmd.Args.Length > 1 ? cmd.Args[1] : "" );
		else Shop( cmd.Player );
	}

	/// <summary>The shop: a tile per item with its price, under its category; too expensive ones greyed with what is missing.
	/// The search box filters by item or category.</summary>
	void Shop( RustPlayer p )
	{
		var menu = Window( p, "shop", "" );
		menu.Grid = true;
		menu.Search = true;
		var balance = Balance( p );
		// grouped by category, in the order the categories first appear in the settings
		var categories = new List<string>();
		foreach ( var s in _config.Shop ) if ( s.Price > 0 && !categories.Contains( s.Category ) ) categories.Add( s.Category );
		foreach ( var category in categories )
			for ( var i = 0; i < _config.Shop.Count; i++ )
			{
				var s = _config.Shop[i];
				if ( s.Price <= 0 || s.Category != category ) continue;
				var poor = balance < s.Price;
				menu.Buttons.Add( new PluginMenuButton
				{
					Label = s.Amount > 1 ? $"{s.Amount} x {s.Item}" : s.Item,
					Note = Money( s.Price ),
					Item = s.Item,
					Group = category,
					Command = $"/shop buy {i}",
					Disabled = poor,
					Color = poor ? "" : "#ccff00",
					Tooltip = poor ? $"{Money( s.Price - balance )} more needed" : $"Buy {s.Amount} x {s.Item} for {Money( s.Price )}",
				} );
			}
		if ( menu.Buttons.Count == 0 ) menu.Text = "The shop sells nothing yet.";
		ShowMenu( p, menu );
	}

	void Buy( RustPlayer p, string index )
	{
		if ( !int.TryParse( index, out var i ) || i < 0 || i >= _config.Shop.Count || _config.Shop[i].Price <= 0 ) { Reply( p, "No such item in the shop." ); return; }
		var s = _config.Shop[i];
		if ( p.IsDead ) { Reply( p, "Respawn first." ); return; }
		if ( Playing( p ) != "" ) { Notify( p, "Not during a game" ); return; }
		if ( Balance( p ) < s.Price ) { Notify( p, $"Not enough money: {Money( s.Price )}" ); Shop( p ); return; }
		Add( p, -s.Price );
		var left = Give( p, s.Item, s.Amount );
		// a full inventory: what did not fit is paid back
		if ( left > 0 ) Add( p, s.Price * left / s.Amount );
		if ( left >= s.Amount ) Notify( p, "Your inventory is full" );
		else Notify( p, new PluginNotice { Title = $"{s.Amount - left} x {s.Item}", Text = $"Bought for {Money( s.Price - s.Price * left / s.Amount )}", Icon = s.Item, Color = "#ccff00", Sound = "plugin_cash", Seconds = 3f, Id = "shop" } );
		Shop( p );
	}

	void OnSell( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length > 0 && Playing( p ) != "" ) { Notify( p, "Not during a game" ); return; }
		if ( cmd.Args.Length > 0 ) { Sell( p, cmd.Arg( 0 ), cmd.Arg( 1 ) == "all" ); return; }
		var menu = Window( p, "sell", "A click sells one lot, <b>All</b> everything you carry of it." );
		foreach ( var s in _config.Shop )
		{
			if ( s.SellPrice <= 0 ) continue;
			var have = CountItem( p, s.Item );
			var index = _config.Shop.IndexOf( s );
			var lots = have / Math.Max( 1, s.Amount );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = $"{s.Amount} x {s.Item}",
				Description = $"You carry {have}",
				Note = $"+{Money( s.SellPrice )}",
				Item = s.Item,
				Command = $"/sell {index}",
				Disabled = lots == 0,
				Color = lots > 0 ? "#ccff00" : "",
			} );
			if ( lots > 1 )
				menu.Buttons.Add( new PluginMenuButton { Label = $"All {lots * s.Amount}", Note = $"+{Money( s.SellPrice * lots )}", Command = $"/sell {index} all", Item = s.Item } );
		}
		ShowMenu( p, menu );
	}

	void Sell( RustPlayer p, string index, bool all )
	{
		if ( !int.TryParse( index, out var i ) || i < 0 || i >= _config.Shop.Count || _config.Shop[i].SellPrice <= 0 ) { Reply( p, "The shop does not buy that." ); return; }
		var s = _config.Shop[i];
		var amount = Math.Max( 1, s.Amount );
		var lots = all ? CountItem( p, s.Item ) / amount : 1;
		if ( lots <= 0 || !TakeItem( p, s.Item, lots * amount ) ) { Notify( p, $"You need {amount} x {s.Item}" ); return; }
		Add( p, s.SellPrice * lots );
		Notify( p, new PluginNotice { Title = $"+{Money( s.SellPrice * lots )}", Text = $"Sold {lots * amount} x {s.Item}", Icon = s.Item, Color = "#ccff00", Sound = "plugin_cash", Seconds = 3f, Id = "shop" } );
		OnSell( new ChatCommand { Player = p, Name = "sell", Args = new string[0] } );
	}

	void OnPay( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length < 2 )
		{
			// the players online, or the one named, and an amount set once in the form: each button sends "/pay <id> <amount>"
			var only = cmd.Args.Length == 1 ? FindPlayer( cmd.Args[0] ) : null;
			var menu = Window( p, "pay", "" );
			menu.Fields.Add( new PluginMenuField { Id = "amount", Label = "Amount", Hint = "Then click a player", Type = "number", Placeholder = "50" } );
			menu.Search = true;
			foreach ( var other in Players )
				if ( other != p && (only == null || other == only) ) menu.Buttons.Add( new PluginMenuButton { Label = other.DisplayName, Icon = "person", Command = $"/pay {other.SteamId} {{amount}}", Tooltip = $"Send to {other.DisplayName}" } );
			if ( menu.Buttons.Count == 0 ) menu.Text = "Nobody else is online.";
			ShowMenu( p, menu );
			return;
		}
		var name = NameIn( cmd.Args, 0 );
		var target = FindPlayer( name );
		var amount = ParseAmount( cmd.Args[cmd.Args.Length - 1] );
		if ( target == null ) { Reply( p, $"Nobody online called <b>{name}</b>." ); return; }
		if ( target == p ) { Reply( p, "You cannot pay yourself." ); return; }
		if ( amount < 0 ) { Notify( p, "Type a whole amount above 0" ); return; }
		if ( Balance( p ) < amount ) { Notify( p, $"You only have {Money( Balance( p ) )}" ); return; }
		Add( p, -amount );
		Add( target, amount );
		Notify( p, new PluginNotice { Title = $"-{Money( amount )}", Text = $"Sent to {target.DisplayName}", Icon = "send", Color = "#ccff00" } );
		Notify( target, new PluginNotice { Title = $"+{Money( amount )}", Text = $"From {p.DisplayName}", Icon = "payments", Color = "#ccff00", Sound = "plugin_coin" } );
		CloseMenu( p );
	}

	// ------------------------------------------------------------------ cash

	void Cash( RustPlayer p )
	{
		var carried = CountItem( p, _config.CashItem );
		var menu = Window( p, "cash", "Cash can be handed over, stashed, lost and stolen. Your balance cannot." );
		menu.Stats.Add( new PluginMenuStat { Label = "You carry", Value = Money( carried ), Icon = "local_atm" } );
		menu.Fields.Add( new PluginMenuField { Id = "amount", Label = "Amount", Type = "number", Placeholder = "100" } );
		menu.Buttons.Add( new PluginMenuButton { Label = "Withdraw", Icon = "local_atm", Command = "/withdraw {amount}", Color = "#ccff00", Disabled = Balance( p ) <= 0 } );
		menu.Buttons.Add( new PluginMenuButton { Label = "Deposit", Icon = "account_balance_wallet", Command = "/deposit {amount}", Disabled = carried <= 0 } );
		menu.Buttons.Add( new PluginMenuButton { Label = "Deposit all", Icon = "account_balance_wallet", Note = Money( carried ), Command = "/deposit all", Disabled = carried <= 0 } );
		ShowMenu( p, menu );
	}

	bool CanCash( RustPlayer p )
	{
		if ( p.IsDead ) { Reply( p, "Respawn first." ); return false; }
		if ( Playing( p ) != "" ) { Notify( p, "Not during a game" ); return false; }
		return true;
	}

	/// <summary>After a move of cash: the balance saved at once (a crash before the next save would double it or lose it).</summary>
	void Cashed( RustPlayer p, string title, string text )
	{
		_dirty = false;
		SaveData( _data );
		SaveWorldSoon();   // the inventory too, or a crash within the minute keeps the cash on both sides
		Notify( p, new PluginNotice { Title = title, Text = text, Icon = _config.CashItem, Color = "#ccff00", Sound = "plugin_cash", Seconds = 3f, Id = "shop" } );
		Cash( p );
	}

	void OnWithdraw( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length == 0 ) { Cash( p ); return; }
		if ( !CanCash( p ) ) return;
		var amount = ParseAmount( cmd.Arg( 0 ) );
		if ( amount < 0 ) { Notify( p, "Type a whole amount above 0" ); return; }
		if ( Balance( p ) < amount ) { Notify( p, $"You only have {Money( Balance( p ) )}" ); return; }
		Add( p, -amount );
		var left = Give( p, _config.CashItem, (int)amount );
		if ( left > 0 ) Add( p, left );   // what did not fit stays on the balance
		if ( left >= amount ) { Notify( p, "Your inventory is full" ); return; }
		Cashed( p, $"{Money( amount - left )} in cash", left > 0 ? "Your inventory is full" : "Taken from your balance" );
	}

	void OnDeposit( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( !CanCash( p ) ) return;
		var carried = CountItem( p, _config.CashItem );
		var amount = cmd.Args.Length == 0 || cmd.Arg( 0 ) == "all" ? carried : ParseAmount( cmd.Arg( 0 ) );
		if ( carried <= 0 ) { Notify( p, "You carry no cash" ); return; }
		if ( amount < 0 ) { Notify( p, "Type a whole amount above 0" ); return; }
		if ( amount > carried ) { Notify( p, $"You only carry {Money( carried )}" ); return; }
		if ( Balance( p ) + amount > MaxAmount ) { Notify( p, $"A balance stops at {Money( MaxAmount )}" ); return; }
		if ( !TakeItem( p, _config.CashItem, (int)amount ) ) return;
		Add( p, amount );
		Cashed( p, $"+{Money( amount )}", "On your balance" );
	}

	void Richest( RustPlayer p )
	{
		var menu = Window( p, "richest", "" );
		// SteamIDs, the richest first: the script engine has neither KeyValuePair nor a sort with a two-parameter comparison
		var top = new List<string>( _data.Balances.Keys );
		for ( var i = 0; i < top.Count && i < 10; i++ )
		{
			var best = i;
			for ( var j = i + 1; j < top.Count; j++ ) if ( _data.Balances[top[j]] > _data.Balances[top[best]] ) best = j;
			var id = top[best];
			top[best] = top[i];
			top[i] = id;
			var name = _data.Names.ContainsKey( id ) ? _data.Names[id] : id;
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = $"{i + 1}.  {name}",
				Icon = i == 0 ? "emoji_events" : "person",
				Description = id == p.SteamId ? "You" : "\u200b",
				Bar = _data.Balances[top[0]] > 0 ? (float)_data.Balances[id] / _data.Balances[top[0]] : 0f,
				Note = Money( _data.Balances[id] ),
				Selected = id == p.SteamId,
				Color = i == 0 ? "#ffd700" : i == 1 ? "#c0c0c0" : i == 2 ? "#cd7f32" : "",
			} );
		}
		ShowMenu( p, menu );
	}
}
