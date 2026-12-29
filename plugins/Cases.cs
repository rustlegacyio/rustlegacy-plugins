// Cases: case opening. Each case shows everything inside with its exact odds; the strip runs, stops on the item, and it is yours.
//   /case                                  your cases, what is inside, the free one, the prizes still waiting for you
//   /case give <player|all> <case> <count>   admins
// One Supply Case is free every 12 hours. The others are bought with Economy's money or, without Economy, with items.
// GAME MONEY ONLY. Never sell cases, or the money that buys them, for real money: paid random prizes are gambling, against
// Steam's and s&box's rules, and against the law in many countries.
// The server draws first, writes the prize in plugins/data/Cases.json, takes the price, plays the strip, then gives the item. Someone
// who leaves, dies or has a full inventory finds it in /case later.
// Install: copy this file into the server's data folder, plugins/Cases.cs. Settings: plugins/config/Cases.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class CasesItem
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
	/// <summary>Its share of the draw: its odds are Weight / the sum of the case's weights.</summary>
	public int Weight { get; set; } = 1;
	/// <summary>Common, Uncommon, Rare, Epic or Legendary: its color.</summary>
	public string Rarity { get; set; } = "Common";
}

public class CasesCase
{
	public string Name { get; set; } = "";
	/// <summary>The item whose icon shows the case.</summary>
	public string Icon { get; set; } = "Supply Signal";
	public string Color { get; set; } = "#ccff00";
	/// <summary>Price with Economy; 0: not sold.</summary>
	public long Price { get; set; }
	/// <summary>Price without Economy, in PriceItem; 0: not sold.</summary>
	public int ItemPrice { get; set; }
	/// <summary>2 to 40 items.</summary>
	public List<CasesItem> Items { get; set; } = new List<CasesItem>();
}

public class CasesConfig
{
	/// <summary>The case given for free, and every how many hours; 0: none.</summary>
	public string FreeCase { get; set; } = "Supply Case";
	public float FreeHours { get; set; } = 12f;
	/// <summary>What cases cost on a server without Economy.</summary>
	public string PriceItem { get; set; } = "Low Quality Metal";
	/// <summary>Everyone hears of a prize with these odds or less, in %; 0: never.</summary>
	public float AnnouncePercent { get; set; } = 1f;
	/// <summary>How long the strip runs, 1 to 15.</summary>
	public float Seconds { get; set; } = 6f;
	// each rarity is marked once for the translations: the others are the same word
	public List<CasesCase> Cases { get; set; } = new List<CasesCase>
	{
		new CasesCase
		{
			Name = /*lang*/ "Supply Case", Icon = "Wood Storage Box", Color = "#6fbf4a", Price = 150, ItemPrice = 12, Items = new List<CasesItem>
			{
				I( "Wood", 250, 220, /*lang*/ "Common" ), I( "Bandage", 5, 180, "Common" ), I( "Cooked Chicken Breast", 5, 150, "Common" ),
				I( "Cloth", 50, 130, "Common" ), I( "Metal Fragments", 100, 120, /*lang*/ "Uncommon" ), I( "Small Medkit", 3, 90, "Uncommon" ),
				I( "9mm Ammo", 30, 60, "Uncommon" ), I( "Low Quality Metal", 15, 30, /*lang*/ "Rare" ), I( "Revolver", 1, 15, /*lang*/ "Epic" ),
				I( "P250", 1, 5, /*lang*/ "Legendary" ),
			},
		},
		new CasesCase
		{
			Name = /*lang*/ "Weapon Case", Icon = "MP5A4", Color = "#4b9fff", Price = 600, ItemPrice = 40, Items = new List<CasesItem>
			{
				I( "Pipe Shotgun", 1, 250, "Common" ), I( "Shotgun Shells", 20, 200, "Common" ), I( "9mm Ammo", 50, 180, "Common" ),
				I( "Revolver", 1, 140, "Uncommon" ), I( "9mm Pistol", 1, 100, "Uncommon" ), I( "P250", 1, 60, "Rare" ),
				I( "Shotgun", 1, 35, "Rare" ), I( "MP5A4", 1, 20, "Epic" ), I( "Bolt Action Rifle", 1, 10, "Epic" ), I( "M4", 1, 5, "Legendary" ),
			},
		},
		new CasesCase
		{
			Name = /*lang*/ "Elite Case", Icon = "Explosive Charge", Color = "#ffcc00", Price = 2000, ItemPrice = 120, Items = new List<CasesItem>
			{
				I( "556 Ammo", 100, 250, "Uncommon" ), I( "Large Medkit", 5, 200, "Uncommon" ), I( "Kevlar Helmet", 1, 150, "Uncommon" ),
				I( "Kevlar Vest", 1, 130, "Rare" ), I( "MP5A4", 1, 100, "Rare" ), I( "F1 Grenade", 3, 70, "Rare" ), I( "M4", 1, 50, "Epic" ),
				I( "Bolt Action Rifle", 1, 32, "Epic" ), I( "Explosive Charge", 1, 10, "Legendary" ), I( "Supply Signal", 1, 8, "Legendary" ),
			},
		},
	};

	static CasesItem I( string item, int amount, int weight, string rarity ) =>
		new CasesItem { Item = item, Amount = amount, Weight = weight, Rarity = rarity };
}

/// <summary>A prize drawn and not given yet.</summary>
public class CasesWin
{
	public string Item { get; set; } = "";
	public int Amount { get; set; }
}

public class CasesPlayer
{
	/// <summary>Case name → how many they own.</summary>
	public Dictionary<string, int> Owned { get; set; } = new Dictionary<string, int>();
	public List<CasesWin> Wins { get; set; } = new List<CasesWin>();
	/// <summary>When the next free case is ready, in UTC seconds.</summary>
	public long FreeAt { get; set; }
	public int Opened { get; set; }
}

public class CasesData
{
	public Dictionary<string, CasesPlayer> Players { get; set; } = new Dictionary<string, CasesPlayer>();
}

public class Cases : RustPlugin
{
	const int MaxGive = 100;
	const int MaxWaiting = 3;

	public override string Description => /*lang*/ "Cases to open, with the exact odds of everything inside. One is free every 12 hours. /case";

	CasesConfig _config;
	CasesData _data;
	/// <summary>SteamIDs whose strip is running: one opening at a time.</summary>
	readonly HashSet<string> _opening = new HashSet<string>();

	public override string TileNote( RustPlayer player )
	{
		if ( _config.FreeHours <= 0f ) return "";
		return !_data.Players.ContainsKey( player.SteamId ) || _data.Players[player.SteamId].FreeAt <= Now() ? /*lang*/ "Free case" : "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<CasesConfig>();
		_config.Seconds = Math.Clamp( _config.Seconds, 1f, 15f );
		_data = LoadData<CasesData>();
		for ( var i = _config.Cases.Count - 1; i >= 0; i-- ) if ( !Check( _config.Cases[i] ) ) _config.Cases.RemoveAt( i );
		AddCommand( "case", OnCase, /*lang*/ "Open cases, see their odds, get your free one", false, "[give <player|all> <case> <count>]" );
		AddTile( new PluginTile { Label = /*lang*/ "Cases", Command = "/case", Icon = "inventory_2", Category = "Money", Description = /*lang*/ "Open cases, see their odds" } );
		foreach ( var p in Players ) TellWaiting( p );
	}

	public override void OnPlayerConnected( RustPlayer player ) => TellWaiting( player );

	// the prize stays in the data file: they claim it when they come back
	public override void OnPlayerDisconnected( RustPlayer player ) => _opening.Remove( player.SteamId );

	/// <summary>Takes out what the game does not know; false for a case with nothing to draw.</summary>
	bool Check( CasesCase c )
	{
		for ( var i = c.Items.Count - 1; i >= 0; i-- )
		{
			var it = c.Items[i];
			if ( it.Weight > 0 && it.Amount > 0 && i < 40 && (ItemVariants.Find( it.Item ) != null || ItemDatabase.Find( it.Item ) != null) ) continue;
			Puts( $"{c.Name}: '{it.Item}' left out (unknown item, no weight, no amount, or past the 40th)" );
			c.Items.RemoveAt( i );
		}
		if ( c.Items.Count >= 2 ) return true;
		Puts( $"{c.Name}: a case needs at least 2 items" );
		return false;
	}

	// ------------------------------------------------------------------ helpers

	long Now() => DateTime.UtcNow.Ticks / 10_000_000;

	CasesPlayer Of( RustPlayer p )
	{
		if ( !_data.Players.ContainsKey( p.SteamId ) ) _data.Players[p.SteamId] = new CasesPlayer();
		return _data.Players[p.SteamId];
	}

	int OwnedOf( CasesPlayer mine, CasesCase c ) => mine.Owned.ContainsKey( c.Name ) ? mine.Owned[c.Name] : 0;

	/// <summary>Is this case the free one, on this server?</summary>
	bool IsFree( CasesCase c ) => _config.FreeHours > 0f && c.Name == _config.FreeCase;

	string RarityColor( string rarity )
	{
		if ( rarity == "Legendary" ) return "#ffcc00";
		if ( rarity == "Epic" ) return "#b06bff";
		if ( rarity == "Rare" ) return "#4b9fff";
		if ( rarity == "Uncommon" ) return "#6fbf4a";
		return "#9aa0a6";
	}

	float Percent( CasesCase c, CasesItem item )
	{
		var total = 0;
		foreach ( var i in c.Items ) total += i.Weight;
		return 100f * item.Weight / total;
	}

	string Count( string item, int amount ) => amount > 1 ? Lang.Msg( "{0} x {1}", $"{amount:#,0}", Lang.Name( item ) ) : Lang.Name( item );

	string CountCases( CasesCase c, int count ) => count > 1 ? Lang.Msg( "{0} x {1}", count, Lang.Phrase( c.Name ) ) : Lang.Phrase( c.Name );

	bool ForSale( CasesCase c ) => HasPlugin( "Economy" ) ? c.Price > 0 : c.ItemPrice > 0;

	string PriceOf( CasesCase c ) => HasPlugin( "Economy" ) ? CallPlugin( "Economy", "format", c.Price.ToString() ) : Lang.Msg( "{0} {1}", $"{c.ItemPrice:#,0}", Lang.Name( _config.PriceItem ) );

	/// <summary>What they can pay with: money, or the price item.</summary>
	long Purse( RustPlayer p )
	{
		if ( !HasPlugin( "Economy" ) ) return CountItem( p, _config.PriceItem );
		long have = 0;
		long.TryParse( CallPlugin( "Economy", "balance", p.SteamId ), out have );
		return have;
	}

	bool CanPay( RustPlayer p, CasesCase c ) => ForSale( c ) && Purse( p ) >= (HasPlugin( "Economy" ) ? c.Price : c.ItemPrice);

	bool Pay( RustPlayer p, CasesCase c ) => HasPlugin( "Economy" )
		? CallPlugin( "Economy", "take", p.SteamId, c.Price.ToString() ) == "ok" : TakeItem( p, _config.PriceItem, c.ItemPrice );

	void TellWaiting( RustPlayer p )
	{
		if ( _data.Players.ContainsKey( p.SteamId ) && _data.Players[p.SteamId].Wins.Count > 0 ) Reply( p, /*lang*/ "A prize is waiting for you: <color=#ffcc00>/case</color>" );
	}

	// ------------------------------------------------------------------ commands

	void OnCase( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "give" ) { GiveCases( cmd ); return; }
		if ( what == "claim" ) { Claim( p ); return; }
		var index = -1;
		if ( cmd.Args.Length > 1 ) int.TryParse( cmd.Args[1], out index );
		if ( cmd.Args.Length < 2 || index < 0 || index >= _config.Cases.Count ) { Home( p ); return; }
		if ( what == "open" || what == "buy" || what == "free" ) Open( p, index, what );
		else Inside( p, index );
	}

	void GiveCases( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( !IsAdmin( p ) ) { Reply( p, /*lang*/ "Admins only." ); return; }
		CasesCase found = null;
		foreach ( var c in _config.Cases ) if ( found == null && cmd.Arg( 2 ) != "" && c.Name.ToLowerInvariant().StartsWith( cmd.Arg( 2 ) ) ) found = c;
		var count = 1;
		if ( cmd.Args.Length > 3 && !int.TryParse( cmd.Args[3], out count ) ) count = 0;
		var targets = new List<RustPlayer>();
		if ( cmd.Arg( 1 ) == "all" ) targets.AddRange( Players );
		else if ( cmd.Arg( 1 ) != "" && FindPlayer( cmd.Args[1] ) != null ) targets.Add( FindPlayer( cmd.Args[1] ) );
		if ( found == null || targets.Count == 0 || count < 1 || count > MaxGive ) { Reply( p, Lang.Msg( "/case give <player|all> <case> <count>: the first word of the case, 1 to {0}", MaxGive ) ); return; }
		foreach ( var t in targets )
		{
			var his = Of( t );
			his.Owned[found.Name] = OwnedOf( his, found ) + count;
			Notify( t, new PluginNotice { Title = CountCases( found, count ), Text = /*lang*/ "A case for you", Accept = "/case", AcceptText = /*lang*/ "Open", RefuseText = /*lang*/ "Not now", Icon = found.Icon, Color = found.Color, Sound = "plugin_coin" } );
		}
		SaveData( _data );
		Reply( p, Lang.Msg( "{0} for {1}.", CountCases( found, count ), targets.Count == 1 ? targets[0].DisplayName : Lang.Msg( "{0} players", targets.Count ) ) );
	}

	// ------------------------------------------------------------------ opening

	void Open( RustPlayer p, int index, string how )
	{
		var c = _config.Cases[index];
		var mine = Of( p );
		if ( p.IsDead ) { Reply( p, /*lang*/ "Respawn first." ); return; }
		if ( Playing( p ) != "" ) { Notify( p, /*lang*/ "Not during a game" ); return; }
		if ( _opening.Contains( p.SteamId ) ) return;
		// a few prizes may wait for room in the inventory; a pile of them would be a chest nobody can raid
		if ( mine.Wins.Count >= MaxWaiting ) { Notify( p, /*lang*/ "Claim your prizes first" ); Home( p ); return; }
		if ( how == "open" && OwnedOf( mine, c ) < 1 ) { Inside( p, index ); return; }
		if ( how == "free" && (!IsFree( c ) || mine.FreeAt > Now()) ) { Inside( p, index ); return; }
		if ( how == "buy" && !CanPay( p, c ) ) { Notify( p, ForSale( c ) ? Lang.Msg( "You need {0}", PriceOf( c ) ) : /*lang*/ "Not for sale" ); Inside( p, index ); return; }

		// the draw
		var total = 0;
		foreach ( var i in c.Items ) total += i.Weight;
		var roll = Game.Random.Int( 0, total - 1 );
		var stop = 0;
		while ( roll >= c.Items[stop].Weight ) { roll -= c.Items[stop].Weight; stop++; }
		var item = c.Items[stop];

		// written before the price is taken: a crash never eats a paid case
		var win = new CasesWin { Item = item.Item, Amount = item.Amount };
		mine.Wins.Add( win );
		mine.Opened++;
		if ( how == "open" ) mine.Owned[c.Name] = OwnedOf( mine, c ) - 1;
		if ( how == "free" ) mine.FreeAt = Now() + (long)(_config.FreeHours * 3600f);
		SaveData( _data );
		if ( how == "buy" && !Pay( p, c ) )
		{
			mine.Wins.Remove( win );
			mine.Opened--;
			SaveData( _data );
			Notify( p, Lang.Msg( "You need {0}", PriceOf( c ) ) );
			return;
		}

		_opening.Add( p.SteamId );
		PlaySound( p, "plugin_unlock" );
		Inside( p, index );   // the strip runs in this window
		var reel = ReelOf( c, stop );
		reel.Result = Lang.Msg( "<color={0}>{1}</color>", RarityColor( item.Rarity ), Count( item.Item, item.Amount ) );
		ShowReel( p, reel );
		After( _config.Seconds, () => Stopped( p, index, item, win ) );
	}

	PluginReel ReelOf( CasesCase c, int stop )
	{
		var reel = new PluginReel { Title = c.Name, Color = c.Color, Seconds = _config.Seconds };
		foreach ( var i in c.Items ) reel.Items.Add( new PluginReelItem { Icon = i.Item, Label = Count( i.Item, i.Amount ), Color = RarityColor( i.Rarity ) } );
		reel.Stops.Add( stop );
		return reel;
	}

	void Stopped( RustPlayer p, int index, CasesItem item, CasesWin win )
	{
		// gone since: the prize waits in the data file
		if ( p == null || !p.IsValid || !_opening.Remove( p.SteamId ) ) return;
		var c = _config.Cases[index];
		var percent = Percent( c, item );
		var color = RarityColor( item.Rarity );
		var rare = percent <= _config.AnnouncePercent + 0.0001f;
		Notify( p, new PluginNotice
		{
			Title = Count( item.Item, item.Amount ), Text = Lang.Msg( "{0}, {1} %", Lang.Phrase( item.Rarity ), $"{percent:0.##}" ), Icon = item.Item, Color = color,
			Sound = rare || item.Rarity == "Epic" || item.Rarity == "Legendary" ? "plugin_win" : "plugin_coin",
		} );
		if ( rare ) Broadcast( Lang.Msg( "<b>{0}</b> found <color={1}>{2}</color> in the {3} ({4}%).", p.DisplayName, color, Count( item.Item, item.Amount ), Lang.Phrase( c.Name ), $"{percent:0.##}" ) );
		if ( !Deliver( p, win ) ) Notify( p, p.IsDead || Playing( p ) != "" ? /*lang*/ "Your prize waits in /case" : /*lang*/ "Your inventory is full: the rest waits in /case" );
		SaveData( _data );
		if ( !p.IsDead ) Inside( p, index, true, item );
	}

	/// <summary>Gives a prize; what does not fit stays in their list. The caller saves.</summary>
	bool Deliver( RustPlayer p, CasesWin win )
	{
		if ( p.IsDead || Playing( p ) != "" ) return false;   // a mini-game's inventory does not come back
		win.Amount = Give( p, win.Item, win.Amount );
		if ( win.Amount > 0 ) return false;
		Of( p ).Wins.Remove( win );
		return true;
	}

	void Claim( RustPlayer p )
	{
		var mine = Of( p );
		if ( _opening.Contains( p.SteamId ) || mine.Wins.Count == 0 ) return;
		if ( p.IsDead ) { Reply( p, /*lang*/ "Respawn first." ); return; }
		if ( Playing( p ) != "" ) { Notify( p, /*lang*/ "Not during a game" ); return; }
		var all = true;
		for ( var i = mine.Wins.Count - 1; i >= 0; i-- ) if ( !Deliver( p, mine.Wins[i] ) ) all = false;
		SaveData( _data );
		Notify( p, all ? /*lang*/ "Prize received" : /*lang*/ "Make some room in your inventory" );
		Home( p );
	}

	// ------------------------------------------------------------------ windows

	PluginMenu Window( RustPlayer p, int tab )
	{
		var mine = Of( p );
		var owned = 0;
		foreach ( var c in _config.Cases ) owned += OwnedOf( mine, c );
		var menu = new PluginMenu { Title = /*lang*/ "Cases", Icon = "inventory_2", Color = tab < 0 ? "#ffcc00" : _config.Cases[tab].Color, Wide = true, Grid = true, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "All cases", Icon = "apps", Command = "/case", Selected = tab < 0 } );
		for ( var i = 0; i < _config.Cases.Count; i++ )
			menu.Tabs.Add( new PluginMenuButton { Label = _config.Cases[i].Name, Icon = _config.Cases[i].Icon, Command = $"/case see {i}", Selected = tab == i } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Your cases", Value = $"{owned:#,0}", Icon = "inventory_2" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Opened", Value = $"{mine.Opened:#,0}", Icon = "lock_open" } );
		menu.Stats.Add( HasPlugin( "Economy" )
			? new PluginMenuStat { Label = /*lang*/ "Balance", Value = CallPlugin( "Economy", "format", Purse( p ).ToString() ), Icon = "payments" }
			: new PluginMenuStat { Label = _config.PriceItem, Value = $"{Purse( p ):#,0}", Icon = _config.PriceItem } );
		menu.Footer = /*lang*/ "Game money only. Cases are never sold for real money.";
		return menu;
	}

	void Home( RustPlayer p )
	{
		var mine = Of( p );
		var menu = Window( p, -1 );
		if ( mine.Wins.Count > 0 && !_opening.Contains( p.SteamId ) )
			foreach ( var w in mine.Wins )
				menu.Buttons.Add( new PluginMenuButton { Label = Count( w.Item, w.Amount ), Note = /*lang*/ "Claim", Item = w.Item, Group = /*lang*/ "Waiting for you", Color = "#ffcc00", Command = "/case claim" } );
		for ( var i = 0; i < _config.Cases.Count; i++ )
			if ( IsFree( _config.Cases[i] ) ) menu.Buttons.Add( FreeButton( mine, i, /*lang*/ "Free case" ) );
		for ( var i = 0; i < _config.Cases.Count; i++ )
		{
			var c = _config.Cases[i];
			var owned = OwnedOf( mine, c );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = c.Name, Item = c.Icon, Group = /*lang*/ "Cases", Color = c.Color, Command = $"/case see {i}",
				Note = owned > 0 ? Lang.Msg( "You have {0}", owned ) : ForSale( c ) ? PriceOf( c ) : /*lang*/ "Not for sale", Tooltip = /*lang*/ "See what is inside",
			} );
		}
		ShowMenu( p, menu );
	}

	PluginMenuButton FreeButton( CasesPlayer mine, int index, string group ) => new PluginMenuButton
	{
		Label = /*lang*/ "Open for free", Note = /*lang*/ "Ready", Icon = "redeem", Group = group, Color = "#6fbf4a", Command = $"/case free {index}",
		Wait = Math.Max( 0, mine.FreeAt - Now() ), Tooltip = Lang.Msg( "One {0} every {1} h", Lang.Phrase( _config.Cases[index].Name ), $"{_config.FreeHours:0.#}" ),
	};

	/// <summary>One case: the ways to open it, then everything inside, the best first. <paramref name="refresh"/>: only for who still looks at it.</summary>
	void Inside( RustPlayer p, int index, bool refresh = false, CasesItem won = null )
	{
		var c = _config.Cases[index];
		var mine = Of( p );
		var owned = OwnedOf( mine, c );
		var menu = Window( p, index );
		menu.Refresh = refresh;
		menu.Reel = ReelOf( c, 0 );
		// on the right, turning: what they just won, else the best of the case
		var shown = won;
		if ( shown == null ) foreach ( var i in c.Items ) if ( shown == null || i.Weight < shown.Weight ) shown = i;
		menu.Preview = new PluginPreview { Body = "None", Item = new PluginFloat { Item = shown.Item },
			Sign = new PluginSign { Text = Count( shown.Item, shown.Amount ), Note = won != null ? /*lang*/ "You won it" : $"{Percent( c, shown ):0.##} %", Color = RarityColor( shown.Rarity ), Style = "text", Size = 5f } };
		var busy = _opening.Contains( p.SteamId );
		if ( IsFree( c ) ) 
		{
			var free = FreeButton( mine, index, /*lang*/ "Open" );
			free.Disabled = busy;
			menu.Buttons.Add( free );
		}
		if ( owned > 0 ) menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Open yours", Note = Lang.Msg( "{0} left", owned ), Icon = "lock_open", Group = /*lang*/ "Open", Color = c.Color, Command = $"/case open {index}", Disabled = busy } );
		if ( ForSale( c ) )
		{
			var poor = !CanPay( p, c );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = /*lang*/ "Buy and open", Note = PriceOf( c ), Icon = "shopping_cart", Group = /*lang*/ "Open", Color = c.Color, Command = $"/case buy {index}",
				Disabled = poor || busy, Tooltip = poor ? Lang.Msg( "You need {0}", PriceOf( c ) ) : "",
			} );
		}
		var left = new List<CasesItem>( c.Items );
		while ( left.Count > 0 )
		{
			var best = left[0];
			foreach ( var i in left ) if ( i.Weight < best.Weight ) best = i;
			left.Remove( best );
			var color = RarityColor( best.Rarity );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = Count( best.Item, best.Amount ), Note = $"<color={color}>{Percent( c, best ):0.##} %</color>", Item = best.Item,
				Group = /*lang*/ "Inside, with the exact odds", Color = color, Tooltip = best.Rarity,
			} );
		}
		ShowMenu( p, menu );
	}
}
