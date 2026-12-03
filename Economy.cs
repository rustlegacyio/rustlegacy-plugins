// Economy: money for every player, earned by playing (a payday every 10 minutes online), by gathering and by killing other
// players, spent in a shop and sent to other players.
//   /eco                       your balance and the menu: Shop, Sell, Pay, Richest
//   /shop                      buy items (or the "Shop" button of the inventory screen)
//   /sell                      sell what you carry back to the shop, at its sell price
//   /pay [player] [amount]     send money; without a player, a menu of the players online with an amount to type
//   /balance                   your balance in the chat;   /richest   the ten richest players
//   /eco give|take|set <player> <amount>    admins
// The HUD shows your balance and a bar filling up to the next payday.
// Prices, rewards and the shop's items are in plugins/config/Economy.json; balances in plugins/data/Economy.json.
// It also shows most of what a plugin's windows can do: tabs, tiles, prices, greyed buttons, tooltips, a text field.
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

public class EconomyData
{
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
	/// <summary>Resources gathered since the last coin, per SteamID (kept in memory only).</summary>
	Dictionary<string, int> _gathered = new Dictionary<string, int>();

	public override void OnLoaded()
	{
		_config = LoadConfig<EconomyConfig>();
		_data = LoadData<EconomyData>();
		AddCommand( "eco", OnEco, "Your money and the economy menu", false, "[give | take | set]" );
		AddCommand( "shop", OnShop, "Buy items" );
		AddCommand( "sell", OnSell, "Sell items to the shop" );
		AddCommand( "pay", OnPay, "Send money to a player", false, "<player> <amount>" );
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

	string Money( long amount ) => $"{_config.Currency}{amount:#,0}";

	/// <summary>A number a player typed: 1 to the maximum, or -1.</summary>
	static long ParseAmount( string text ) => long.TryParse( text, out var n ) && n > 0 && n <= MaxAmount ? n : -1;

	void Tick()
	{
		var minutes = Math.Max( 0.5f, _config.PaydayMinutes );
		_sincePayday += 10f;
		if ( _config.PaydayAmount > 0 && _sincePayday >= minutes * 60f )
		{
			_sincePayday = 0f;
			foreach ( var p in Players )
			{
				if ( p.IsDead ) continue;
				Add( p, _config.PaydayAmount );
				Notify( p, $"Payday: +{Money( _config.PaydayAmount )}", "" );
			}
		}
		foreach ( var p in Players ) Hud( p );
	}

	/// <summary>Balance in the top right corner, with a bar filling up to the next payday.</summary>
	void Hud( RustPlayer p )
	{
		var text = $"<b>{Money( Balance( p ) )}</b>";
		if ( _config.PaydayAmount <= 0 ) { SetHudText( p, "money", text ); return; }
		var minutes = Math.Max( 0.5f, _config.PaydayMinutes );
		SetHudBar( p, "money", text, _sincePayday / (minutes * 60f), "#ccff00" );
	}

	public override int? OnGather( RustPlayer player, ItemDefinition item, int amount )
	{
		if ( _config.GatherPer100 <= 0 || amount <= 0 ) return null;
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
		if ( killer == null || killer == player ) return;
		Add( killer, _config.KillReward );
		Notify( killer, $"Killed {player.DisplayName}: +{Money( _config.KillReward )}", "" );
	}

	// ------------------------------------------------------------------ menus

	/// <summary>The four parts of the economy as tabs: every window of the plugin starts with them.</summary>
	List<PluginMenuButton> Tabs( string on ) => new List<PluginMenuButton>
	{
		new PluginMenuButton { Label = "Shop", Command = "/shop", Selected = on == "shop" },
		new PluginMenuButton { Label = "Sell", Command = "/sell", Selected = on == "sell" },
		new PluginMenuButton { Label = "Pay", Command = "/pay", Selected = on == "pay" },
		new PluginMenuButton { Label = "Richest", Command = "/richest", Selected = on == "richest" },
	};

	PluginMenu Window( RustPlayer p, string tab, string text ) => new PluginMenu
	{
		Title = "Economy",
		Tabs = Tabs( tab ),
		Text = text,
		KeepOpen = true,
		Footer = $"Balance: <b><color=#ccff00>{Money( Balance( p ) )}</color></b>"
			+ (_config.PaydayAmount > 0 ? $"   ·   +{Money( _config.PaydayAmount )} every {_config.PaydayMinutes:0.#} min online" : ""),
	};

	void OnEco( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length == 0 ) { Shop( p ); return; }
		if ( !IsAdmin( p ) ) { Reply( p, "/eco give, take and set are for admins." ); return; }
		var target = cmd.Args.Length > 1 ? FindPlayer( cmd.Args[1] ) : null;
		// set also takes 0; a missing or wrong amount never touches the balance
		var amount = cmd.Args.Length > 2 ? (cmd.Arg( 0 ) == "set" && cmd.Args[2] == "0" ? 0 : ParseAmount( cmd.Args[2] )) : -1;
		if ( target == null || amount < 0 ) { Reply( p, "/eco give|take|set <player> <amount>" ); return; }
		if ( cmd.Arg( 0 ) == "give" ) Add( target, amount );
		else if ( cmd.Arg( 0 ) == "take" ) Add( target, -amount );
		else if ( cmd.Arg( 0 ) == "set" ) Add( target, amount - Balance( target ) );
		else { Reply( p, "/eco give|take|set <player> <amount>" ); return; }
		Reply( p, $"{target.DisplayName} now has <b>{Money( Balance( target ) )}</b>." );
	}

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
					Tooltip = poor ? $"{Money( s.Price - balance )} more needed" : $"Buy {s.Amount} {s.Item} for {Money( s.Price )}",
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
		if ( Balance( p ) < s.Price ) { Notify( p, $"Not enough money: {Money( s.Price )}" ); Shop( p ); return; }
		Add( p, -s.Price );
		var left = Give( p, s.Item, s.Amount );
		// a full inventory: what did not fit is paid back
		if ( left > 0 ) Add( p, s.Price * left / s.Amount );
		if ( left >= s.Amount ) Notify( p, "Your inventory is full" );
		else Notify( p, $"Bought {s.Amount - left} {s.Item} for {Money( s.Price - s.Price * left / s.Amount )}", "" );
		Shop( p );
	}

	void OnSell( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length > 0 ) { Sell( p, cmd.Arg( 0 ), cmd.Arg( 1 ) == "all" ); return; }
		var menu = Window( p, "sell", "What the shop buys back. A click sells one lot, <b>All</b> everything you carry of it." );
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
		if ( lots <= 0 || !TakeItem( p, s.Item, lots * amount ) ) { Notify( p, $"You need {amount} {s.Item}" ); return; }
		Add( p, s.SellPrice * lots );
		Notify( p, $"Sold {lots * amount} {s.Item}: +{Money( s.SellPrice * lots )}", "" );
		OnSell( new ChatCommand { Player = p, Name = "sell", Args = new string[0] } );
	}

	void OnPay( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length < 2 )
		{
			// the players online, an amount typed once in the text field: each button sends "/pay <id> <amount>"
			var menu = Window( p, "pay", "Type an amount, then click a player." );
			menu.Input = "Amount";
			menu.Search = true;
			foreach ( var other in Players )
				if ( other != p ) menu.Buttons.Add( new PluginMenuButton { Label = other.DisplayName, Command = $"/pay {other.SteamId} {{input}}", Tooltip = $"Send to {other.DisplayName}" } );
			if ( menu.Buttons.Count == 0 ) menu.Text = "Nobody else is online.";
			ShowMenu( p, menu );
			return;
		}
		var target = FindPlayer( cmd.Args[0] );
		var amount = ParseAmount( cmd.Args[1] );
		if ( target == null ) { Reply( p, $"Nobody online called <b>{cmd.Args[0]}</b>." ); return; }
		if ( target == p ) { Reply( p, "You cannot pay yourself." ); return; }
		if ( amount < 0 ) { Notify( p, "Type a whole amount above 0" ); return; }
		if ( Balance( p ) < amount ) { Notify( p, $"You only have {Money( Balance( p ) )}" ); return; }
		Add( p, -amount );
		Add( target, amount );
		Notify( p, $"Sent {Money( amount )} to {target.DisplayName}", "" );
		Notify( target, $"{p.DisplayName} sent you {Money( amount )}", "" );
		Reply( target, $"<b>{p.DisplayName}</b> sent you <b>{Money( amount )}</b>." );
		CloseMenu( p );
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
				Label = $"#{i + 1}  {name}",
				Note = Money( _data.Balances[id] ),
				Selected = id == p.SteamId,
				Color = i == 0 ? "#ffd700" : i == 1 ? "#c0c0c0" : i == 2 ? "#cd7f32" : "",
			} );
		}
		ShowMenu( p, menu );
	}
}
