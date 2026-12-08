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
	public string Why { get; set; } = "";
}

public class BountyData
{
	public List<BountyEntry> Active { get; set; } = new List<BountyEntry>();
	public List<BountyDebt> Owed { get; set; } = new List<BountyDebt>();
}

public class Bounty : RustPlugin
{
	const string Accent = "#ff5a4d";

	public override string Description => "Put a price on a player's head: whoever kills them collects it. /bounty";

	BountyConfig _config;
	BountyData _data;
	/// <summary>SteamID → RealTime of their last bounty.</summary>
	Dictionary<string, float> _placedAt = new Dictionary<string, float>();
	/// <summary>Told once that their inventory is full.</summary>
	List<string> _told = new List<string>();

	public override string TileNote( RustPlayer player ) => _data.Active.Count > 0 ? $"{_data.Active.Count} open" : "";

	public override void OnLoaded()
	{
		_config = LoadConfig<BountyConfig>();
		_data = LoadData<BountyData>();
		AddCommand( "bounty", OnCommand, "The prices on players' heads", false, "[new | <player>]" );
		AddTile( new PluginTile { Label = "Bounties", Command = "/bounty", Icon = "paid", Category = "Money", Description = "The prices on players' heads" } );
		AddPlayerAction( "Put a bounty", "/bounty {id}", "my_location" );
		foreach ( var p in Players ) Plaque( p );
		Every( 30f, Tick );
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
		if ( item != "" ) return $"{amount:#,0} x {item}";
		var money = CallPlugin( "Economy", "format", amount.ToString() );
		return money != null ? money : $"${amount:#,0}";
	}

	// ------------------------------------------------------------------ what is owed

	void Owe( string to, string item, long amount, string why ) => _data.Owed.Add( new BountyDebt { To = to, Item = item, Amount = amount, Why = why } );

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
					Toast( p, debt.Why, $"Make room for {Amount( debt.Item, debt.Amount )}", "inventory_2", "" );
					continue;
				}
				_told.Remove( p.SteamId );
			}
			debt.Amount -= paid;
			if ( debt.Amount <= 0 ) _data.Owed.RemoveAt( i );
			SaveData( _data );
			if ( p != null ) Toast( p, debt.Why, $"+{Amount( debt.Item, paid )}", "payments", "plugin_cash" );
		}
	}

	void Toast( RustPlayer p, string title, string text, string icon, string sound )
	{
		Notify( p, new PluginNotice { Title = title, Text = text, Icon = icon, Color = Accent, Seconds = 7f, Sound = sound } );
	}

	/// <summary>Every 30 s: the refunds of the expired ones, then the payments waiting.</summary>
	void Tick()
	{
		for ( var i = _data.Active.Count - 1; i >= 0; i-- )
		{
			var b = _data.Active[i];
			if ( Now() < b.Ends ) continue;
			_data.Active.RemoveAt( i );
			Owe( b.By, b.Item, b.Amount, $"Bounty on {b.TargetName} refunded" );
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
		var text = "";
		foreach ( var item in sums.Keys ) text += (text == "" ? "" : " + ") + Amount( item, sums[item] );
		return text;
	}

	/// <summary>The BOUNTY plaque above the target's health.</summary>
	void Plaque( RustPlayer p )
	{
		if ( p == null ) return;
		if ( On( p.SteamId ).Count > 0 ) SetStatus( p, "bounty", "BOUNTY", Accent, "my_location" );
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
			Toast( killer, "No bounty", "Not for the target's own team", "group", "" );
			return;
		}
		var won = new List<BountyEntry>();
		foreach ( var b in list ) if ( b.By != killer.SteamId && !b.Mates.Contains( killer.SteamId ) ) won.Add( b );
		if ( won.Count == 0 ) return;
		foreach ( var b in won )
		{
			_data.Active.Remove( b );
			Owe( killer.SteamId, b.Item, b.Amount, $"Bounty on {b.TargetName}" );
		}
		SaveData( _data );
		Plaque( player );
		NotifyAll( new PluginNotice { Title = "Bounty collected", Text = $"<b>{killer.DisplayName}</b> got {Reward( won )} for {player.DisplayName}", Icon = "payments", Color = "#ffd200", Seconds = 7f } );
		Settle();
	}

	/// <summary>/bounty place SteamID money|item amount 0|1, sent by the form: everything is checked again.</summary>
	void Place( RustPlayer p, string[] args )
	{
		var target = args.Length == 5 ? Online( args[1] ) : null;
		if ( target == null ) { Reply( p, "That player is not online any more." ); return; }
		if ( target == p ) { Reply( p, "Not on your own head." ); return; }
		if ( p.IsDead || Playing( p ) != "" ) { Notify( p, "Not now" ); return; }
		var mine = 0;
		foreach ( var b in _data.Active ) if ( b.By == p.SteamId ) mine++;
		if ( mine >= _config.MaxPerPlayer ) { Notify( p, $"You already have {mine} running" ); return; }
		if ( _placedAt.ContainsKey( p.SteamId ) && RealTime.Now - _placedAt[p.SteamId] < _config.WaitSeconds ) { Notify( p, $"The next one in {(int)MathF.Ceiling( _config.WaitSeconds - (RealTime.Now - _placedAt[p.SteamId]) )} s" ); return; }
		long amount = 0;
		if ( !long.TryParse( args[3], out amount ) || amount <= 0 ) { Notify( p, "Type a whole amount" ); return; }

		var item = "";
		if ( args[2] == "money" )
		{
			if ( amount < _config.MinMoney || amount > _config.MaxMoney ) { Notify( p, $"From {Amount( "", _config.MinMoney )} to {Amount( "", _config.MaxMoney )}" ); return; }
			if ( CallPlugin( "Economy", "take", p.SteamId, amount.ToString() ) != "ok" ) { Notify( p, $"You do not have {Amount( "", amount )}" ); return; }
		}
		else
		{
			BountyItem allowed = null;
			foreach ( var i in Stakes( p ) ) if ( i.Item == args[2] ) allowed = i;
			if ( allowed == null ) { Notify( p, "Pick an item you carry enough of" ); return; }
			if ( amount < allowed.Min || amount > CountItem( p, allowed.Item ) ) { Notify( p, $"From {allowed.Min} to {CountItem( p, allowed.Item )} x {allowed.Item}" ); return; }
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
			if ( other == target ) Toast( target, "There is a price on your head", $"{total} to whoever kills you", "my_location", "plugin_alarm" );
			else Toast( other, $"Wanted: {target.DisplayName}", $"{total}, placed by {(entry.Anonymous ? "someone" : p.DisplayName)}", "my_location", "" );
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
			if ( target == null ) Reply( cmd.Player, "Nobody online by that name." );
			else if ( target == cmd.Player ) Reply( cmd.Player, "Not on your own head." );
			else Form( cmd.Player, target );
		}
	}

	PluginMenu Window( string tab )
	{
		var menu = new PluginMenu { Title = "Bounties", Icon = "my_location", Color = Accent, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = "Wanted", Icon = "my_location", Command = "/bounty", Selected = tab == "" } );
		menu.Tabs.Add( new PluginMenuButton { Label = "Place a bounty", Icon = "add", Command = "/bounty new", Selected = tab == "new" } );
		return menu;
	}

	string TimeLeft( long ends )
	{
		var minutes = Math.Max( 1, (ends - Now()) / 60 );
		return minutes >= 60 ? $"{minutes / 60} h {minutes % 60} min left" : $"{minutes} min left";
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
			var by = new List<string>();
			foreach ( var b in list )
			{
				var name = b.By == p.SteamId ? "you" : b.Anonymous ? "someone" : b.ByName;
				if ( !by.Contains( name ) ) by.Add( name );
			}
			var online = Online( first.Target ) != null;
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = first.Target == p.SteamId ? $"{first.TargetName} (you)" : first.TargetName,
				Description = $"{(online ? "Online" : "Offline")}, {TimeLeft( first.Ends )}, by {string.Join( ", ", by )}",
				Note = Reward( list ), Icon = "person", Color = online ? Accent : "#777777", Selected = first.Target == p.SteamId,
				Command = first.Target == p.SteamId || !online ? "" : $"/bounty {first.Target}",
				Tooltip = first.Target == p.SteamId || !online ? "" : "Raise it",
			} );
		}
		menu.Text = seen.Count == 0 ? "Nobody is wanted." : "Kill them while they are online to collect the reward.";
		menu.Footer = $"Refunded after {_config.Hours:0.#} h if nobody collects.";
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
		menu.Text = menu.Buttons.Count == 0 ? "Nobody else is online." : "Whose head?";
		ShowMenu( p, menu );
	}

	void Form( RustPlayer p, RustPlayer target )
	{
		var menu = new PluginMenu { Title = $"Bounty on {target.DisplayName}", Icon = "my_location", Color = Accent, KeepOpen = true };
		var stake = "money";
		var balance = CallPlugin( "Economy", "balance", p.SteamId );
		long have = 0;
		if ( balance != null && long.TryParse( balance, out have ) )
		{
			menu.Stats.Add( new PluginMenuStat { Label = "Your balance", Value = Amount( "", have ), Icon = "payments" } );
			menu.Fields.Add( new PluginMenuField { Id = "amount", Label = "Reward", Type = "number", Value = _config.MinMoney.ToString(), Hint = $"At least {Amount( "", _config.MinMoney )}" } );
		}
		else
		{
			stake = "{item}";
			var items = Stakes( p );
			if ( items.Count == 0 )
			{
				menu.Text = "You carry nothing to stake. It takes one of these:";
				foreach ( var i in _config.Items ) menu.Buttons.Add( new PluginMenuButton { Label = $"{i.Min} x {i.Item}", Item = i.Item } );
				ShowMenu( p, menu );
				return;
			}
			var field = new PluginMenuField { Id = "item", Label = "Reward", Type = "item", Hint = "The smallest amount depends on the item", Value = items[0].Item };
			foreach ( var i in items ) field.Options.Add( i.Item );
			menu.Fields.Add( field );
			menu.Fields.Add( new PluginMenuField { Id = "amount", Label = "How many", Type = "number", Value = items[0].Min.ToString() } );
		}
		menu.Fields.Add( new PluginMenuField { Id = "anon", Label = "Anonymous", Hint = "Nobody sees your name", Type = "toggle", Value = "0" } );
		menu.Buttons.Add( new PluginMenuButton { Label = "Place the bounty", Icon = "check", Color = Accent, Command = $"/bounty place {target.SteamId} {stake} " + "{amount} {anon}" } );
		menu.Footer = $"Paid now, refunded after {_config.Hours:0.#} h if nobody collects.";
		ShowMenu( p, menu );
	}
}
