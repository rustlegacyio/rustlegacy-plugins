// Bounty: put a price on a player's head. Whoever kills them collects it; nobody did after 2 hours: the stake goes back to who
// placed it. Several bounties on one head add up. The stake is money with Economy.cs, items of the list below without it.
//   /bounty                    the active bounties
//   /bounty new                place one: pick a player, then the reward
//   /bounty <player>           the same, for that player
// The target's teammates and clan mates cannot collect (also those who were teammates when it was placed), nor who placed it,
// nor an admin who hides. Kills in mini-games (arena, duel) do not count. A reward or a refund waits for an offline or dead player,
// and for room in a full inventory.
// Settings: plugins/config/Bounty.json; bounties and what is owed: plugins/data/Bounty.json.
// Install: copy this file into the server's data folder, plugins/Bounty.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class BountyItem
{
	public string Item { get; set; } = "";
	/// <summary>The smallest stake.</summary>
	public int Min { get; set; } = 1;
}

public class BountyConfig
{
	/// <summary>Hours before an unclaimed bounty is refunded.</summary>
	public float Hours { get; set; } = 2f;
	/// <summary>Smallest and largest stake in money (with Economy.cs).</summary>
	public long MinMoney { get; set; } = 50;
	public long MaxMoney { get; set; } = 100000;
	/// <summary>Bounties one player can have running, and seconds between two.</summary>
	public int MaxPerPlayer { get; set; } = 3;
	public float WaitSeconds { get; set; } = 60f;
	/// <summary>What can be staked on a server without Economy.cs. Only items that stack: a gun would come back new.</summary>
	public List<BountyItem> Items { get; set; } = new List<BountyItem>
	{
		I( "556 Ammo", 50 ), I( "9mm Ammo", 50 ), I( "Shotgun Shells", 25 ), I( "Low Quality Metal", 25 ), I( "Metal Fragments", 100 ), I( "Gunpowder", 50 ),
		I( "Sulfur", 100 ), I( "Explosives", 5 ), I( "Explosive Charge", 1 ), I( "F1 Grenade", 2 ), I( "Large Medkit", 2 ), I( "Leather", 50 ),
	};

	static BountyItem I( string item, int min ) => new BountyItem { Item = item, Min = min };
}

public class BountyEntry
{
	public string Target { get; set; } = "";
	public string TargetName { get; set; } = "";
	public string By { get; set; } = "";
	public string ByName { get; set; } = "";
	public bool Anonymous { get; set; }
	/// <summary>"": money.</summary>
	public string Item { get; set; } = "";
	public long Amount { get; set; }
	/// <summary>Unix seconds.</summary>
	public long Ends { get; set; }
	/// <summary>The target's team when it was placed: leaving it to collect does not work.</summary>
	public List<string> Mates { get; set; } = new List<string>();
}

/// <summary>A reward or a refund not given yet.</summary>
public class BountyDebt
{
	public string To { get; set; } = "";
	public string Item { get; set; } = "";
	public long Amount { get; set; }
	/// <summary>Whose head it was on; "": a file of an older version, which has the whole text in <see cref="Why"/>.</summary>
	public string Head { get; set; } = "";
	/// <summary>Nobody collected it: back to who placed it.</summary>
	public bool Refund { get; set; }
	public string Why { get; set; } = "";
}

public class BountyData
{
	public List<BountyEntry> Active { get; set; } = new List<BountyEntry>();
	public List<BountyDebt> Owed { get; set; } = new List<BountyDebt>();
	/// <summary>The world the items were taken from (WipedAt), -1: a file of an older version, not known.</summary>
	public long Wipe { get; set; } = -1;
}

public class Bounty : RustPlugin
{
	const string Accent = "#ff5a4d";

	public override string Description => /*lang*/ "Put a price on a player's head: whoever kills them collects it. /bounty";

	BountyConfig _config;
	BountyData _data;
	/// <summary>SteamID → RealTime of their last bounty.</summary>
	Dictionary<string, float> _placedAt = new Dictionary<string, float>();
	/// <summary>Told once that their inventory is full.</summary>
	List<string> _told = new List<string>();

	public override string TileNote( RustPlayer player ) => _data.Active.Count > 0 ? Lang.Msg( "{0} open", _data.Active.Count ) : "";

	public override void OnLoaded()
	{
		_config = LoadConfig<BountyConfig>();
		_data = LoadData<BountyData>();
		AddCommand( "bounty", OnCommand, /*lang*/ "The prices on players' heads", false, "[new | <player>]" );
		AddTile( new PluginTile { Label = /*lang*/ "Bounties", Command = "/bounty", Icon = "paid", Category = "Money", Description = /*lang*/ "The prices on players' heads" } );
		AddPlayerAction( /*lang*/ "Put a bounty", "/bounty {id}", "my_location" );
		CheckWipe();
		foreach ( var p in Players ) Plaque( p );
		Every( 30f, Tick );
	}

	public override void OnWipe( bool full ) => CheckWipe();

	/// <summary>Items staked in a world do not go through its wipe; money does, as Economy's balances.</summary>
	void CheckWipe()
	{
		// the lobbies of this machine share one data folder, each with its own world
		if ( ServerSession.LobbyRequested || WipedAt == 0 || WipedAt == _data.Wipe ) return;
		if ( _data.Wipe != -1 )
		{
			for ( var i = _data.Active.Count - 1; i >= 0; i-- ) if ( _data.Active[i].Item != "" ) _data.Active.RemoveAt( i );
			for ( var i = _data.Owed.Count - 1; i >= 0; i-- ) if ( _data.Owed[i].Item != "" ) _data.Owed.RemoveAt( i );
			foreach ( var p in Players ) Plaque( p );
		}
		_data.Wipe = WipedAt;
		SaveData( _data );
	}

	public override void OnPlayerConnected( RustPlayer player ) => Plaque( player );

	// TimeSpan is not available in the script engine: 10,000,000 ticks per second.
	long Now() => DateTime.UtcNow.Ticks / 10_000_000;

	RustPlayer Online( string id )
	{
		foreach ( var p in Players ) if ( p.SteamId == id ) return p;
		return null;
	}

	string Amount( string item, long amount )
	{
		if ( item != "" ) return Lang.Msg( "{0} x {1}", $"{amount:#,0}", Lang.Name( item ) );
		var money = CallPlugin( "Economy", "format", amount.ToString() );
		return money != null ? money : $"${amount:#,0}";
	}

	// ------------------------------------------------------------------ what is owed

	void Owe( string to, string item, long amount, string head, bool refund ) => _data.Owed.Add( new BountyDebt { To = to, Item = item, Amount = amount, Head = head, Refund = refund } );

	string Why( BountyDebt debt ) => debt.Head == "" ? debt.Why : debt.Refund ? Lang.Msg( "Bounty on {0} refunded", debt.Head ) : Lang.Msg( "Bounty on {0}", debt.Head );

	/// <summary>Pays what can be paid now; the rest waits for the next tick. Each payment is saved at once.</summary>
	void Settle()
	{
		for ( var i = _data.Owed.Count - 1; i >= 0; i-- )
		{
			var debt = _data.Owed[i];
			var p = Online( debt.To );
			var paid = debt.Amount;
			if ( debt.Item == "" )
			{
				if ( CallPlugin( "Economy", "give", debt.To, debt.Amount.ToString() ) != "ok" ) continue;
			}
			else
			{
				// a dead player's inventory is emptied when they respawn; nothing fits during a mini-game
				if ( p == null || p.IsDead || Playing( p ) != "" ) continue;
				paid = debt.Amount - Give( p, debt.Item, (int)debt.Amount );
				if ( paid <= 0 )
				{
					if ( _told.Contains( p.SteamId ) ) continue;
					_told.Add( p.SteamId );
					Toast( p, Why( debt ), Lang.Msg( "Make room for {0}", Amount( debt.Item, debt.Amount ) ), "inventory_2", "" );
					continue;
				}
				_told.Remove( p.SteamId );
			}
			debt.Amount -= paid;
			if ( debt.Amount <= 0 ) _data.Owed.RemoveAt( i );
			SaveData( _data );
			if ( p != null ) Toast( p, Why( debt ), Lang.Msg( "+{0}", Amount( debt.Item, paid ) ), "payments", "plugin_cash" );
		}
	}

	void Toast( RustPlayer p, string title, string text, string icon, string sound )
	{
		Notify( p, new PluginNotice { Title = title, Text = text, Icon = icon, Color = Accent, Seconds = 7f, Sound = sound } );
	}

	/// <summary>Every 30 s: the refunds of the expired ones, then the payments waiting.</summary>
	void Tick()
	{
		CheckWipe();
		for ( var i = _data.Active.Count - 1; i >= 0; i-- )
		{
			var b = _data.Active[i];
			if ( Now() < b.Ends ) continue;
			_data.Active.RemoveAt( i );
			Owe( b.By, b.Item, b.Amount, b.TargetName, true );
			SaveData( _data );
			Plaque( Online( b.Target ) );
		}
		Settle();
	}

	// ------------------------------------------------------------------ the bounties

	List<BountyEntry> On( string target )
	{
		var list = new List<BountyEntry>();
		foreach ( var b in _data.Active ) if ( b.Target == target ) list.Add( b );
		return list;
	}

	/// <summary>"$500 + 100 x 556 Ammo": the bounties added up.</summary>
	string Reward( List<BountyEntry> list )
	{
		var sums = new Dictionary<string, long>();
		foreach ( var b in list ) sums[b.Item] = (sums.ContainsKey( b.Item ) ? sums[b.Item] : 0) + b.Amount;
		var parts = new List<string>();
		foreach ( var item in sums.Keys ) parts.Add( Amount( item, sums[item] ) );
		return parts.Count == 0 ? "" : Sum( parts, 0, parts.Count );
	}

	/// <summary>These parts with a + between, one half inside the other: a text eight texts deep is not read.</summary>
	string Sum( List<string> parts, int from, int count ) => count == 1 ? parts[from] : Lang.Msg( "{0} + {1}", Sum( parts, from, count / 2 ), Sum( parts, from + count / 2, count - count / 2 ) );

	/// <summary>The BOUNTY plaque above the target's health.</summary>
	void Plaque( RustPlayer p )
	{
		if ( p == null ) return;
		if ( On( p.SteamId ).Count > 0 ) SetStatus( p, "bounty", /*lang*/ "BOUNTY", Accent, "my_location" );
		else RemoveStatus( p, "bounty" );
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		if ( info.Attacker == null || !info.Attacker.IsValid() ) return;
		var list = On( player.SteamId );
		if ( list.Count == 0 ) return;
		var killer = info.Attacker.Components.GetInAncestorsOrSelf<RustPlayer>();
		if ( killer == null || killer == player || killer.HideBody || killer.HideName || Playing( player ) != "" || Playing( killer ) != "" ) return;
		if ( TeamOf( player.SteamId ).Contains( killer.SteamId ) || CallPlugin( "Clans", "same", killer.SteamId, player.SteamId ) == "yes" )
		{
			Toast( killer, /*lang*/ "No bounty", /*lang*/ "Not for the target's own team", "group", "" );
			return;
		}
		var won = new List<BountyEntry>();
		foreach ( var b in list ) if ( b.By != killer.SteamId && !b.Mates.Contains( killer.SteamId ) ) won.Add( b );
		if ( won.Count == 0 ) return;
		foreach ( var b in won )
		{
			_data.Active.Remove( b );
			Owe( killer.SteamId, b.Item, b.Amount, b.TargetName, false );
		}
		SaveData( _data );
		Plaque( player );
		NotifyAll( new PluginNotice { Title = /*lang*/ "Bounty collected", Text = Lang.Msg( "<b>{0}</b> got {1} for {2}", killer.DisplayName, Reward( won ), player.DisplayName ), Icon = "payments", Color = "#ffd200", Seconds = 7f } );
		Settle();
	}

	/// <summary>/bounty place SteamID money|item amount 0|1, sent by the form: everything is checked again.</summary>
	void Place( RustPlayer p, string[] args )
	{
		var target = args.Length == 5 ? Online( args[1] ) : null;
		if ( target == null ) { Reply( p, /*lang*/ "That player is not online any more." ); return; }
		if ( target == p ) { Reply( p, /*lang*/ "Not on your own head." ); return; }
		if ( p.IsDead || Playing( p ) != "" ) { Notify( p, /*lang*/ "Not now" ); return; }
		var mine = 0;
		foreach ( var b in _data.Active ) if ( b.By == p.SteamId ) mine++;
		if ( mine >= _config.MaxPerPlayer ) { Notify( p, Lang.Msg( "You already have {0} running", mine ) ); return; }
		if ( _placedAt.ContainsKey( p.SteamId ) && RealTime.Now - _placedAt[p.SteamId] < _config.WaitSeconds ) { Notify( p, Lang.Msg( "The next one in {0} s", (int)MathF.Ceiling( _config.WaitSeconds - (RealTime.Now - _placedAt[p.SteamId]) ) ) ); return; }
		long amount = 0;
		if ( !long.TryParse( args[3], out amount ) || amount <= 0 ) { Notify( p, /*lang*/ "Type a whole amount" ); return; }

		var item = "";
		if ( args[2] == "money" )
		{
			if ( amount < _config.MinMoney || amount > _config.MaxMoney ) { Notify( p, Lang.Msg( "From {0} to {1}", Amount( "", _config.MinMoney ), Amount( "", _config.MaxMoney ) ) ); return; }
			if ( CallPlugin( "Economy", "take", p.SteamId, amount.ToString() ) != "ok" ) { Notify( p, Lang.Msg( "You do not have {0}", Amount( "", amount ) ) ); return; }
		}
		else
		{
			BountyItem allowed = null;
			foreach ( var i in Stakes( p ) ) if ( i.Item == args[2] ) allowed = i;
			if ( allowed == null ) { Notify( p, /*lang*/ "Pick an item you carry enough of" ); return; }
			if ( amount < allowed.Min || amount > CountItem( p, allowed.Item ) ) { Notify( p, Lang.Msg( "From {0} to {1} x {2}", allowed.Min, CountItem( p, allowed.Item ), Lang.Name( allowed.Item ) ) ); return; }
			if ( !TakeItem( p, allowed.Item, (int)amount ) ) return;
			item = allowed.Item;
		}
		var entry = new BountyEntry
		{
			Target = target.SteamId, TargetName = target.DisplayName, By = p.SteamId, ByName = p.DisplayName, Anonymous = args[4] == "1",
			Item = item, Amount = amount, Ends = Now() + (long)(Math.Max( 0.1f, _config.Hours ) * 3600f), Mates = TeamOf( target.SteamId ),
		};
		_data.Active.Add( entry );
		SaveData( _data );
		_placedAt[p.SteamId] = RealTime.Now;
		Plaque( target );
		var total = Reward( On( target.SteamId ) );
		foreach ( var other in Players )
		{
			if ( other == target ) Toast( target, /*lang*/ "There is a price on your head", Lang.Msg( "{0} to whoever kills you", total ), "my_location", "plugin_alarm" );
			else Toast( other, Lang.Msg( "Wanted: {0}", target.DisplayName ), entry.Anonymous ? Lang.Msg( "{0}, placed by someone", total ) : Lang.Msg( "{0}, placed by {1}", total, p.DisplayName ), "my_location", "" );
		}
		Wanted( p );
	}

	/// <summary>The items of the settings this player carries enough of.</summary>
	List<BountyItem> Stakes( RustPlayer p )
	{
		var list = new List<BountyItem>();
		foreach ( var i in _config.Items )
		{
			var item = string.IsNullOrEmpty( i.Item ) ? null : ItemDatabase.Find( i.Item );
			if ( item != null && item.MaxStack > 1 && CountItem( p, i.Item ) >= Math.Max( 1, i.Min ) ) list.Add( i );
		}
		return list;
	}

	// ------------------------------------------------------------------ windows

	void OnCommand( ChatCommand cmd )
	{
		var what = cmd.Arg( 0 );
		if ( what == "" ) Wanted( cmd.Player );
		else if ( what == "new" ) Pick( cmd.Player );
		else if ( what == "place" ) Place( cmd.Player, cmd.Args );
		else
		{
			var target = FindPlayer( string.Join( " ", cmd.Args ) );
			if ( target == null ) Reply( cmd.Player, /*lang*/ "Nobody online by that name." );
			else if ( target == cmd.Player ) Reply( cmd.Player, /*lang*/ "Not on your own head." );
			else Form( cmd.Player, target );
		}
	}

	PluginMenu Window( string tab )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Bounties", Icon = "my_location", Color = Accent, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Wanted", Icon = "my_location", Command = "/bounty", Selected = tab == "" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Place a bounty", Icon = "add", Command = "/bounty new", Selected = tab == "new" } );
		return menu;
	}

	string TimeLeft( long ends )
	{
		var minutes = Math.Max( 1, (ends - Now()) / 60 );
		return minutes >= 60 ? Lang.Msg( "{0} h {1} min left", minutes / 60, minutes % 60 ) : Lang.Msg( "{0} min left", minutes );
	}

	void Wanted( RustPlayer p )
	{
		var menu = Window( "" );
		var seen = new List<string>();
		foreach ( var first in _data.Active )
		{
			if ( seen.Contains( first.Target ) ) continue;
			seen.Add( first.Target );
			var list = On( first.Target );
			var names = new List<string>();
			var by = new List<string>();
			foreach ( var b in list )
			{
				var name = b.By == p.SteamId ? /*lang*/ "you" : b.Anonymous ? /*lang*/ "someone" : b.ByName;
				if ( names.Contains( name ) ) continue;
				names.Add( name );
				by.Add( b.By == p.SteamId || b.Anonymous ? Lang.Phrase( name ) : name );
			}
			var online = Online( first.Target ) != null;
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = first.Target == p.SteamId ? Lang.Msg( "{0} (you)", first.TargetName ) : first.TargetName,
				Description = online ? Lang.Msg( "Online, {0}, by {1}", TimeLeft( first.Ends ), Lang.List( by ) ) : Lang.Msg( "Offline, {0}, by {1}", TimeLeft( first.Ends ), Lang.List( by ) ),
				Note = Reward( list ), Icon = "person", Color = online ? Accent : "#777777", Selected = first.Target == p.SteamId,
				Command = first.Target == p.SteamId || !online ? "" : $"/bounty {first.Target}",
				Tooltip = first.Target == p.SteamId || !online ? "" : /*lang*/ "Raise it",
			} );
		}
		menu.Text = seen.Count == 0 ? /*lang*/ "Nobody is wanted." : /*lang*/ "Kill them while they are online to collect the reward.";
		menu.Footer = Lang.Msg( "Refunded after {0} h if nobody collects.", $"{_config.Hours:0.#}" );
		ShowMenu( p, menu );
	}

	void Pick( RustPlayer p )
	{
		var menu = Window( "new" );
		menu.Search = true;
		foreach ( var other in Players )
		{
			if ( other == p ) continue;
			var list = On( other.SteamId );
			menu.Buttons.Add( new PluginMenuButton { Label = other.DisplayName, Note = list.Count > 0 ? Reward( list ) : "", Icon = "person", Command = $"/bounty {other.SteamId}" } );
		}
		menu.Text = menu.Buttons.Count == 0 ? /*lang*/ "Nobody else is online." : /*lang*/ "Whose head?";
		ShowMenu( p, menu );
	}

	void Form( RustPlayer p, RustPlayer target )
	{
		var menu = new PluginMenu { Title = Lang.Msg( "Bounty on {0}", target.DisplayName ), Icon = "my_location", Color = Accent, KeepOpen = true };
		var stake = "money";
		var balance = CallPlugin( "Economy", "balance", p.SteamId );
		long have = 0;
		if ( balance != null && long.TryParse( balance, out have ) )
		{
			menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Your balance", Value = Amount( "", have ), Icon = "payments" } );
			menu.Fields.Add( new PluginMenuField { Id = "amount", Label = /*lang*/ "Reward", Type = "number", Value = _config.MinMoney.ToString(), Hint = Lang.Msg( "At least {0}", Amount( "", _config.MinMoney ) ) } );
		}
		else
		{
			stake = "{item}";
			var items = Stakes( p );
			if ( items.Count == 0 )
			{
				menu.Text = /*lang*/ "You have nothing to offer as a reward. You need one of these:";
				foreach ( var i in _config.Items ) menu.Buttons.Add( new PluginMenuButton { Label = Lang.Msg( "{0} x {1}", i.Min, Lang.Name( i.Item ) ), Item = i.Item } );
				ShowMenu( p, menu );
				return;
			}
			var field = new PluginMenuField { Id = "item", Label = /*lang*/ "Reward", Type = "item", Hint = /*lang*/ "The smallest amount depends on the item", Value = items[0].Item };
			foreach ( var i in items ) field.Options.Add( i.Item );
			menu.Fields.Add( field );
			menu.Fields.Add( new PluginMenuField { Id = "amount", Label = /*lang*/ "How many", Type = "number", Value = items[0].Min.ToString() } );
		}
		menu.Fields.Add( new PluginMenuField { Id = "anon", Label = /*lang*/ "Anonymous", Hint = /*lang*/ "Nobody sees your name", Type = "toggle", Value = "0" } );
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Place the bounty", Icon = "check", Color = Accent, Command = $"/bounty place {target.SteamId} {stake} " + "{amount} {anon}" } );
		menu.Footer = Lang.Msg( "Paid now, refunded after {0} h if nobody collects.", $"{_config.Hours:0.#}" );
		ShowMenu( p, menu );
	}
}
