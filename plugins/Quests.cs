// Quests: hunts, resources, crafts, crates and fights to finish for items (and money with Economy), two at a time, each one again
// after 3 hours. A daily reward grows over 7 days in a row, up to an Explosive Charge; a missed day starts over.
//   /quests          the quests: click one to take it, click it again once done to get its reward
//   /quests daily    the daily reward
// Quests, rewards and delays are in plugins/config/Quests.json. A quest's Kind is:
//   kill     Target: species or kinds split by commas ("Wolf,Mutant Wolf", "zombie,mutant", "survivor" for the AI survivors)
//   gather   Target: the resource ("Wood", "Sulfur Ore")
//   craft    Target: the items made, split by commas ("9mm Ammo,556 Ammo"); Count is how many of them
//   loot     crates of the world, each one once
//   player   other players; teammates, clan mates, fresh spawns and mini-games (Arena, Duel...) do not count
// Install: copy this file into the server's data folder, plugins/Quests.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class QuestsItem
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
}

public class QuestsQuest
{
	/// <summary>One word, kept in the players' data: do not change it afterwards.</summary>
	public string Id { get; set; } = "";
	public string Title { get; set; } = "";
	public string Text { get; set; } = "";
	/// <summary>A Material icon or an item's name.</summary>
	public string Icon { get; set; } = "assignment";
	/// <summary>kill, gather, craft, loot or player.</summary>
	public string Kind { get; set; } = "kill";
	public string Target { get; set; } = "";
	public int Count { get; set; } = 1;
	/// <summary>Only with Economy.</summary>
	public long Money { get; set; }
	public List<QuestsItem> Reward { get; set; } = new List<QuestsItem>();
}

public class QuestsConfig
{
	public int MaxActive { get; set; } = 2;
	/// <summary>Hours before a finished quest can be taken again.</summary>
	public float AgainHours { get; set; } = 3f;
	/// <summary>Minutes before the same victim counts again for a "player" quest.</summary>
	public float SameVictimMinutes { get; set; } = 30f;
	public List<QuestsQuest> Quests { get; set; } = new List<QuestsQuest>
	{
		Q( "wolves", /*lang*/ "Wolf pack", /*lang*/ "Kill 15 wolves", "pets", "kill", "Wolf,Mutant Wolf", 15, 150, "9mm Ammo", 60, "Large Medkit", 1 ),
		Q( "bears", /*lang*/ "Bear hunt", /*lang*/ "Kill 5 bears", "pets", "kill", "Bear,Mutant Bear", 5, 150, "Shotgun Shells", 30, "Leather", 20 ),
		Q( "monsters", /*lang*/ "Rad town cleaner", /*lang*/ "Kill 10 zombies or mutants", "coronavirus", "kill", "zombie,mutant", 10, 200, "556 Ammo", 50, "Anti-Radiation Pills", 5 ),
		Q( "survivors", /*lang*/ "Trouble on the road", /*lang*/ "Kill 5 AI survivors", "smart_toy", "kill", "survivor", 5, 200, "P250", 1, "9mm Ammo", 40 ),
		Q( "wood", /*lang*/ "Lumber order", /*lang*/ "Gather 2,000 wood", "Wood", "gather", "Wood", 2000, 120, "Low Quality Metal", 15, "", 0 ),
		Q( "metal", /*lang*/ "Metal order", /*lang*/ "Gather 1,000 metal ore", "Metal Ore", "gather", "Metal Ore", 1000, 150, "Low Quality Metal", 25, "", 0 ),
		Q( "sulfur", /*lang*/ "Sulfur order", /*lang*/ "Gather 1,000 sulfur ore", "Sulfur Ore", "gather", "Sulfur Ore", 1000, 200, "Gunpowder", 150, "", 0 ),
		Q( "ammo", /*lang*/ "Ammo order", /*lang*/ "Craft 250 rounds of 9mm or 556", "9mm Ammo", "craft", "9mm Ammo,556 Ammo", 250, 150, "Low Quality Metal", 20, "", 0 ),
		Q( "crates", /*lang*/ "Scavenger", /*lang*/ "Open 15 crates", "inventory_2", "loot", "", 15, 120, "Research Kit 1", 1, "", 0 ),
		Q( "players", /*lang*/ "Gun for hire", /*lang*/ "Kill 3 players", "my_location", "player", "", 3, 300, "556 Ammo", 100, "Kevlar Vest", 1 ),
	};
	/// <summary>Rewards of the days in a row, the first one first.</summary>
	public List<QuestsItem> Daily { get; set; } = new List<QuestsItem>
	{
		D( "Wood", 500 ), D( "Cooked Chicken Breast", 10 ), D( "9mm Ammo", 60 ), D( "Large Medkit", 3 ), D( "Low Quality Metal", 40 ), D( "556 Ammo", 120 ), D( "Explosive Charge", 1 ),
	};

	static QuestsItem D( string item, int amount ) => new QuestsItem { Item = item, Amount = amount };

	static QuestsQuest Q( string id, string title, string text, string icon, string kind, string target, int count, long money, string item, int amount, string item2, int amount2 )
	{
		var quest = new QuestsQuest { Id = id, Title = title, Text = text, Icon = icon, Kind = kind, Target = target, Count = count, Money = money };
		quest.Reward.Add( D( item, amount ) );
		if ( item2 != "" ) quest.Reward.Add( D( item2, amount2 ) );
		return quest;
	}
}

public class QuestsPlayer
{
	/// <summary>Quest id → progress, for the quests under way.</summary>
	public Dictionary<string, int> Active { get; set; } = new Dictionary<string, int>();
	/// <summary>Quest id → seconds (UTC) of the last reward.</summary>
	public Dictionary<string, long> Done { get; set; } = new Dictionary<string, long>();
	public int Finished { get; set; }
	/// <summary>Daily rewards in a row, and the UTC day of the last one.</summary>
	public int Streak { get; set; }
	public long LastDay { get; set; }
}

public class QuestsData
{
	public Dictionary<string, QuestsPlayer> Players { get; set; } = new Dictionary<string, QuestsPlayer>();
}

public class Quests : RustPlugin
{
	const string Gold = "#ffc247";
	const string Green = "#9be15d";

	public override string Description => /*lang*/ "Quests with rewards and a daily gift that grows over 7 days in a row. /quests";

	QuestsConfig _config;
	QuestsData _data;
	bool _dirty;
	/// <summary>"killer victim" → RealTime of the last kill that counted.</summary>
	readonly Dictionary<string, float> _kills = new Dictionary<string, float>();
	/// <summary>"SteamID crate" → the crate, once it counted.</summary>
	readonly Dictionary<string, GameObject> _crates = new Dictionary<string, GameObject>();

	public override string TileNote( RustPlayer player )
	{
		var d = Of( player );
		foreach ( var quest in _config.Quests ) if ( d.Active.ContainsKey( quest.Id ) && d.Active[quest.Id] >= quest.Count ) return /*lang*/ "Reward ready";
		return DailyReady( d ) ? /*lang*/ "Daily reward" : "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<QuestsConfig>();
		_data = LoadData<QuestsData>();
		AddCommand( "quests", OnQuests, /*lang*/ "Quests and the daily reward", false, "[daily]" );
		AddTile( new PluginTile { Label = /*lang*/ "Quests", Command = "/quests", Icon = "assignment", Category = "Money", Description = /*lang*/ "Quests and the daily reward" } );
		Every( 30f, Save );
		Every( 600f, Forget );
	}

	public override void OnUnloaded() => Save();

	void Save()
	{
		if ( !_dirty ) return;
		_dirty = false;
		SaveData( _data );
	}

	/// <summary>Kills too old to matter and crates that are gone.</summary>
	void Forget()
	{
		foreach ( var key in new List<string>( _kills.Keys ) ) if ( RealTime.Now - _kills[key] > _config.SameVictimMinutes * 60f ) _kills.Remove( key );
		foreach ( var key in new List<string>( _crates.Keys ) ) if ( !_crates[key].IsValid() ) _crates.Remove( key );
	}

	// told once the loading screen is gone
	public override void OnPlayerConnected( RustPlayer player ) => After( 12f, () => Remind( player ) );

	void Remind( RustPlayer p )
	{
		if ( !p.IsValid() || !DailyReady( Of( p ) ) ) return;
		Notify( p, new PluginNotice { Title = /*lang*/ "Daily reward", Text = Lang.Msg( "Day {0}: {1}", NextDay( Of( p ) ), Line( _config.Daily[NextDay( Of( p ) ) - 1] ) ), Accept = "/quests gift quiet", AcceptText = /*lang*/ "Take it", RefuseText = /*lang*/ "Not now", Icon = "redeem", Color = Gold, Seconds = 12, Sound = "plugin_coin" } );
	}

	QuestsPlayer Of( RustPlayer p )
	{
		if ( !_data.Players.ContainsKey( p.SteamId ) ) _data.Players[p.SteamId] = new QuestsPlayer();
		return _data.Players[p.SteamId];
	}

	QuestsQuest Find( string id )
	{
		foreach ( var quest in _config.Quests ) if ( string.Equals( quest.Id, id, StringComparison.OrdinalIgnoreCase ) ) return quest;
		return null;
	}

	// TimeSpan is not available in the script engine: 10,000,000 ticks per second.
	long Now() => DateTime.UtcNow.Ticks / 10_000_000;
	long Today() => Now() / 86400;

	/// <summary>Seconds before this quest can be taken again (0: now).</summary>
	long Wait( QuestsPlayer d, QuestsQuest quest ) => d.Done.ContainsKey( quest.Id ) ? Math.Max( 0L, d.Done[quest.Id] + (long)(_config.AgainHours * 3600f) - Now() ) : 0L;

	/// <summary>Quests under way; one the server owner removed does not count.</summary>
	int Taken( QuestsPlayer d )
	{
		var taken = 0;
		foreach ( var quest in _config.Quests ) if ( d.Active.ContainsKey( quest.Id ) ) taken++;
		return taken;
	}

	// ------------------------------------------------------------------ progress

	/// <summary>Adds to the quests under way of this kind whose target is one of these two names. False: it counted for none.</summary>
	bool Advance( RustPlayer p, string kind, string name, string other, int amount )
	{
		var d = Of( p );
		if ( d.Active.Count == 0 || amount <= 0 ) return false;
		var counted = false;
		foreach ( var quest in _config.Quests )
		{
			if ( quest.Kind != kind || !d.Active.ContainsKey( quest.Id ) || !Matches( quest.Target, name, other ) ) continue;
			var before = d.Active[quest.Id];
			if ( before >= quest.Count ) continue;
			var now = Math.Min( quest.Count, before + amount );
			d.Active[quest.Id] = now;
			counted = true;
			_dirty = true;
			if ( now >= quest.Count )
				Notify( p, new PluginNotice { Id = quest.Id, Title = quest.Title, Text = /*lang*/ "Done, a reward is waiting", Accept = $"/quests claim {quest.Id} quiet", AcceptText = /*lang*/ "Take it", RefuseText = /*lang*/ "Later", Icon = "check_circle", Color = Green, Seconds = 15, Sound = "plugin_level" } );
			else if ( quest.Count <= 20 || before * 4L / quest.Count != now * 4L / quest.Count )   // each kill, each quarter of a long one
				Notify( p, new PluginNotice { Id = quest.Id, Title = quest.Title, Text = $"{now:#,0} / {quest.Count:#,0}", Icon = quest.Icon, Color = Gold, Seconds = 4 } );
		}
		return counted;
	}

	bool Matches( string target, string name, string other )
	{
		if ( string.IsNullOrWhiteSpace( target ) ) return true;
		foreach ( var part in target.Split( ',' ) )
		{
			var wanted = part.Trim();
			if ( string.Equals( wanted, name, StringComparison.OrdinalIgnoreCase ) || string.Equals( wanted, other, StringComparison.OrdinalIgnoreCase ) ) return true;
		}
		return false;
	}

	public override void OnAnimalKilled( string kind, string species, Vector3 position, RustPlayer killer, RustLegacy.DamageInfo info )
	{
		if ( killer != null && Playing( killer ) == "" ) Advance( killer, "kill", species, kind, 1 );
	}

	public override void OnBotKilled( HostileBot bot, RustPlayer killer, RustLegacy.DamageInfo info )
	{
		// a plugin's NPCs come back at will: they do not count
		if ( killer != null && !bot.IsPluginNpc && Playing( killer ) == "" ) Advance( killer, "kill", "survivor", "survivor", 1 );
	}

	public override int? OnGather( RustPlayer player, ItemDefinition item, int amount )
	{
		if ( Of( player ).Active.Count == 0 || Playing( player ) != "" ) return null;
		Advance( player, "gather", item.Title, item.DisplayTitle, amount );
		return null;
	}

	public override void OnCrafted( RustPlayer player, ItemDefinition item, int count )
	{
		if ( Playing( player ) == "" ) Advance( player, "craft", item.Title, item.DisplayTitle, count );
	}

	public override bool? CanLoot( RustPlayer player, GameObject container )
	{
		// a crate of the world, not a bag nor someone's box
		if ( Of( player ).Active.Count == 0 || Playing( player ) != "" || !container.Tags.Has( "lootable" ) || container.Components.Get<LootSack>() != null ) return null;
		var key = $"{player.SteamId} {container.Id}";
		if ( _crates.ContainsKey( key ) ) return null;
		if ( Advance( player, "loot", "", "", 1 ) ) _crates[key] = container;
		return null;
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		var killer = info.Attacker != null ? info.Attacker.Components.GetInAncestorsOrSelf<RustPlayer>() : null;
		if ( killer == null || killer == player || player.LifeSeconds < 120f || Playing( player ) != "" || Playing( killer ) != "" ) return;
		if ( TeamOf( killer.SteamId ).Contains( player.SteamId ) || CallPlugin( "Clans", "same", killer.SteamId, player.SteamId ) == "yes" ) return;
		var key = $"{killer.SteamId} {player.SteamId}";
		if ( _kills.ContainsKey( key ) && RealTime.Now - _kills[key] < _config.SameVictimMinutes * 60f ) return;
		if ( Advance( killer, "player", "", "", 1 ) ) _kills[key] = RealTime.Now;
	}

	// ------------------------------------------------------------------ window

	void OnQuests( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		var quest = Find( cmd.Arg( 1 ) );
		if ( what == "daily" ) Daily( p );
		else if ( what == "gift" ) ClaimDaily( p, cmd.Arg( 1 ) == "quiet" );
		else if ( what == "take" && quest != null ) Take( p, quest );
		else if ( what == "claim" && quest != null ) Claim( p, quest, cmd.Arg( 2 ) == "quiet" );
		else if ( what == "stop" && quest != null ) AskDrop( p, quest );
		else if ( what == "drop" && quest != null )
		{
			if ( Of( p ).Active.Remove( quest.Id ) ) _dirty = true;
			ShowQuests( p );
		}
		else ShowQuests( p );
	}

	PluginMenu Window( RustPlayer p, string tab )
	{
		var d = Of( p );
		var menu = new PluginMenu { Title = /*lang*/ "Quests", Icon = "assignment", Color = Gold, Wide = true, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Quests", Icon = "assignment", Command = "/quests", Selected = tab == "quests" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Daily", Icon = "redeem", Command = "/quests daily", Selected = tab == "daily", Tooltip = DailyReady( d ) ? /*lang*/ "A reward is waiting" : "" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Under way", Value = $"{Taken( d )} / {_config.MaxActive}", Icon = "hourglass_top" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Finished", Value = $"{d.Finished:#,0}", Icon = "check_circle" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Days in a row", Value = (d.LastDay >= Today() - 1 ? d.Streak : 0).ToString(), Icon = "local_fire_department" } );
		return menu;
	}

	string Line( QuestsItem r ) => Lang.Msg( "{0} x {1}", $"{r.Amount:#,0}", Lang.Name( r.Item ) );

	string RewardText( QuestsQuest quest )
	{
		var parts = new List<string>();
		foreach ( var r in quest.Reward ) parts.Add( Line( r ) );
		var money = quest.Money > 0 ? CallPlugin( "Economy", "format", quest.Money.ToString() ) : null;
		if ( money != null ) parts.Add( money );
		return parts.Count == 0 ? "" : Lang.List( parts );
	}

	void ShowQuests( RustPlayer p )
	{
		var d = Of( p );
		var menu = Window( p, "quests" );
		foreach ( var quest in _config.Quests )
		{
			if ( !d.Active.ContainsKey( quest.Id ) ) continue;
			var now = d.Active[quest.Id];
			var done = now >= quest.Count;
			var button = Row( quest, /*lang*/ "Under way" );
			button.Note = done ? /*lang*/ "<color=#9be15d>Get the reward</color>" : $"{now:#,0} / {quest.Count:#,0}";
			button.Bar = (float)now / Math.Max( 1, quest.Count );
			button.Color = done ? Green : Gold;
			button.Command = done ? $"/quests claim {quest.Id}" : $"/quests stop {quest.Id}";
			button.Tooltip = done ? "" : /*lang*/ "Click to give it up";
			menu.Buttons.Add( button );
		}
		var full = Taken( d ) >= _config.MaxActive;
		foreach ( var quest in _config.Quests )
		{
			if ( d.Active.ContainsKey( quest.Id ) || Wait( d, quest ) > 0 ) continue;
			var button = Row( quest, /*lang*/ "Available" );
			button.Note = /*lang*/ "Take";
			button.Disabled = full;
			button.Tooltip = full ? Lang.Msg( "{0} quests at a time", _config.MaxActive ) : "";
			menu.Buttons.Add( button );
		}
		foreach ( var quest in _config.Quests )
		{
			if ( d.Active.ContainsKey( quest.Id ) || Wait( d, quest ) == 0 ) continue;
			var button = Row( quest, /*lang*/ "Again later" );
			button.Note = /*lang*/ "Take";
			button.Wait = Wait( d, quest );
			menu.Buttons.Add( button );
		}
		ShowMenu( p, menu );
	}

	PluginMenuButton Row( QuestsQuest quest, string group ) => new PluginMenuButton
	{
		Group = group, Label = Lang.Msg( "<b>{0}</b>", Lang.Phrase( quest.Title ) ), Description = Lang.Msg( "{0}   <color=#8a8a8a>{1}</color>", Lang.Phrase( quest.Text ), RewardText( quest ) ), Icon = quest.Icon, Command = $"/quests take {quest.Id}",
	};

	void Take( RustPlayer p, QuestsQuest quest )
	{
		var d = Of( p );
		if ( !d.Active.ContainsKey( quest.Id ) && Wait( d, quest ) == 0 && Taken( d ) < _config.MaxActive )
		{
			d.Active[quest.Id] = 0;
			_dirty = true;
		}
		ShowQuests( p );
	}

	void AskDrop( RustPlayer p, QuestsQuest quest )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Give up this quest?", Icon = "help", Color = Gold, KeepOpen = true, Text = Lang.Msg( "<b>{0}</b>: your progress is lost.", Lang.Phrase( quest.Title ) ) };
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Keep it", Icon = "arrow_back", Command = "/quests" } );
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Give up", Icon = "close", Color = "#ff5a4d", Command = $"/quests drop {quest.Id}" } );
		ShowMenu( p, menu );
	}

	/// <summary>Can they get items now? Tells them why not.</summary>
	bool CanReceive( RustPlayer p )
	{
		if ( !p.IsDead && Playing( p ) == "" ) return true;
		Notify( p, p.IsDead ? /*lang*/ "Respawn first" : /*lang*/ "Not during a game" );
		return false;
	}

	/// <summary><paramref name="quiet"/>: from the notice, with no window after it.</summary>
	void Claim( RustPlayer p, QuestsQuest quest, bool quiet )
	{
		var d = Of( p );
		if ( !d.Active.ContainsKey( quest.Id ) || d.Active[quest.Id] < quest.Count || !CanReceive( p ) )
		{
			if ( !quiet ) ShowQuests( p );
			return;
		}
		d.Active.Remove( quest.Id );
		d.Done[quest.Id] = Now();
		d.Finished++;
		SaveData( _data );   // written first: a crash never pays twice
		if ( quest.Money > 0 ) CallPlugin( "Economy", "give", p.SteamId, quest.Money.ToString() );
		Deliver( p, quest.Reward );
		Notify( p, new PluginNotice { Id = quest.Id, Title = quest.Title, Text = RewardText( quest ), Icon = "emoji_events", Color = Green, Seconds = quiet ? 10 : 6, Sound = "plugin_win",
			Accept = quiet ? "/quests" : "", AcceptText = /*lang*/ "More quests", RefuseText = /*lang*/ "Not now" } );
		if ( !quiet ) ShowQuests( p );
	}

	/// <summary>Into the inventory; what does not fit falls in a bag at their feet.</summary>
	void Deliver( RustPlayer p, List<QuestsItem> items )
	{
		ItemContainer bag = null;
		foreach ( var r in items )
		{
			if ( ItemImage( r.Item ) == "" ) { Puts( $"no item called '{r.Item}': check the rewards in the settings" ); continue; }
			var left = Give( p, r.Item, r.Amount );
			if ( left <= 0 ) continue;
			if ( bag == null ) bag = RoomOf( p ) != null ? RoomOf( p ).SpawnLootBag( p.WorldPosition, /*lang*/ "Reward", "woodland", 600f, 20 ) : SpawnLootBag( p.WorldPosition, /*lang*/ "Reward", "woodland", 600f, 20 );
			Give( bag, r.Item, left );
		}
		if ( bag != null ) Reply( p, /*lang*/ "Your inventory is full: the rest is in the bag at your feet." );
	}

	// ------------------------------------------------------------------ daily reward

	bool DailyReady( QuestsPlayer d ) => _config.Daily.Count > 0 && d.LastDay != Today();

	/// <summary>The day, from 1, of the next reward: a missed day starts over, and so does the end of the list.</summary>
	int NextDay( QuestsPlayer d ) => d.LastDay < Today() - 1 ? 1 : d.Streak % Math.Max( 1, _config.Daily.Count ) + 1;

	void Daily( RustPlayer p )
	{
		var d = Of( p );
		var menu = Window( p, "daily" );
		menu.Grid = true;
		var ready = DailyReady( d );
		var next = NextDay( d );
		// the last day of the row was received today: the whole row stays lit until tomorrow
		var received = !ready && next == 1 ? _config.Daily.Count : next - 1;
		for ( var day = 1; day <= _config.Daily.Count; day++ )
		{
			var reward = _config.Daily[day - 1];
			var mine = day == next && day > received;
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = Lang.Msg( "<b>Day {0}</b>", day ), Item = reward.Item, Note = day <= received ? /*lang*/ "<color=#9be15d>Received</color>" : Line( reward ),
				Command = "/quests gift", Selected = ready && mine, Disabled = !mine, Wait = !ready && mine ? 86400 - Now() % 86400 : 0,
				Color = day <= received ? Green : mine ? Gold : "", Tooltip = Line( reward ),
			} );
		}
		menu.Text = ready ? Lang.Msg( "Day {0} is ready: click it.", next ) : /*lang*/ "Come back tomorrow for the next one.";
		menu.Footer = /*lang*/ "One a day, from midnight UTC. Miss a day and you start over at day 1.";
		ShowMenu( p, menu );
	}

	void ClaimDaily( RustPlayer p, bool quiet )
	{
		var d = Of( p );
		if ( !DailyReady( d ) || !CanReceive( p ) )
		{
			if ( !quiet ) Daily( p );
			return;
		}
		var day = NextDay( d );
		d.Streak = d.LastDay < Today() - 1 ? 1 : d.Streak + 1;
		d.LastDay = Today();
		SaveData( _data );   // written first: a crash never pays twice
		var reward = _config.Daily[day - 1];
		Deliver( p, new List<QuestsItem> { reward } );
		Notify( p, new PluginNotice { Title = Lang.Msg( "Day {0}: {1}", day, Line( reward ) ), Text = Lang.Msg( "Tomorrow: {0}", Line( _config.Daily[NextDay( d ) - 1] ) ), Icon = reward.Item, Color = Gold, Seconds = 6, Sound = day == _config.Daily.Count ? "plugin_win" : "plugin_coin" } );
		if ( !quiet ) Daily( p );
	}
}
