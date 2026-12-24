namespace RustLegacy;

/// <summary>
/// The plugins of the repository's <c>plugins/</c> folder (rustlegacy.io/plugins), with a line on each: the plugins window
/// of the server browser, the list of the host menu. Pure logic, tested in tools/tests/QuickFixTests;
/// tools/tests/test_plugin_catalog.py checks that the list follows the plugins/ folder.
/// </summary>
public static class PluginCatalog
{
	public static readonly (string Name, string About)[] Known =
	{
		("Airdrop", "Where the supply drops land: chat, a marker on screen and on the map. /airdrop"),
		("AlphaWolf", "Every 20 minutes a big dark wolf with 500 health appears, its map square told to everyone."),
		("Arena", "PvP training area: free for all, random kits, gun game, Team Deathmatch, 2v2 Gunfight or Plunder, with bots if you want, nothing lost. /arena join"),
		("Chat", "Tags and icons before the names of admins and VIPs, a word filter and a mute."),
		("Creative", "Everyone can fly, and stays in the air after a respawn. /fly"),
		("Give", "An item menu: categories, search, one click for a full stack. /give"),
		("Groups", "Groups and permissions managed in game, from a menu of the players online. /group"),
		("Home", "VIPs save a home and teleport back to it, once every 15 minutes. /sethome /home"),
		("Kits", "Starter, VIP and admin kits, each with its own cooldown. /kit"),
		("Legendary", "Custom items with their own colors: a Golden M4, a Hunter's Bow, a Survivor's Medkit."),
		("NoMobs", "No zombies and no mutants, and optionally no wildlife."),
		("Presents", "Christmas presents scattered on the island: walk onto one to open it."),
		("Rally", "A custom car: an orange Catamount with a stronger engine."),
		("Remover", "Take down a piece of your building or an object you placed and get it back. /remove"),
		("ReservedSlots", "The last slots of the server are kept for VIPs and admins."),
		("ServerInfo", "A welcome window with the server's banner, rules and buttons. /info"),
		("Teleporter", "Place two Teleport Pads, use one to reach the other."),
		("ClearSky", "No rain and no storm: a clear sky all the time."),
		("Economy", "Money earned by playing, gathering and kills, a shop to buy and sell, payments between players. /eco"),
		("Survival", "Cold that hurts, faster hunger, half the gathering, and more health for every hour alive. /level"),
		("Outpost", "A barter counter: a trader swaps resources for ammo and medicine, two soldiers guard him."),
		("AK47", "Rust's AK-47 from the s&box cloud: harder hits than the M4, crafted like it. /ak47"),
		("Arsenal", "Three more guns: a Semi-Auto Rifle, a Thompson, and the M249 of the rare crates."),
		("NoGrass", "No grass on the island, for anyone: nobody hides in it."),
		("KingOfTheHill", "Hold the hill alone or with your team, 60 seconds win the prize. /koth"),
		("Duel", "One against one with the same kit, for honor or a stake. You lose nothing. /duel"),
		("CaptureTheFlag", "Red against Blue: steal the enemy flag and bring it home. Your own things wait for you. /ctf"),
		("BattleRoyale", "Jump from the plane, find crates, beware of the zombies and the gas, one winner. /br"),
		("Horde", "Survive rounds of zombies together: guns on the walls, a mystery box, bonuses, a boss every five. /horde"),
		("PropHunt", "Hide as a barrel or a crate while the hunters look for you, then swap. /prophunt"),
		("Race", "Car races on the server's circuits: checkpoints, laps and records, alone or together. /race"),
		("Casino", "Slots, a wheel, blackjack and coin flips between players, for game money, with the odds shown."),
		("Cases", "Open cases with the exact odds of everything inside. One is free every 12 hours."),
		("Quests", "Quests for items and money, and a daily reward that grows over 7 days in a row. /quests"),
		("Levels", "Earn levels by gathering, hunting and fighting, then spend skill points on seven skills. /skills"),
		("Bounty", "Put a price on a player's head: whoever kills them collects it. /bounty"),
		("ChatGames", "Small games to win in the chat: math, mixed up words, a hidden number, a recipe quiz. /game"),
		("Recycler", "A machine that takes your items apart and gives back half of what they cost to craft, or Paper for a weapon."),
		("KillFeed", "Every PvP kill on screen with its weapon and distance, kill streaks and your stats. /killfeed"),
		("Karma", "Heroes and bandits: who you kill gives you a rank, from Saint to Warlord, shown in the chat. /karma"),
		("RaidBlock", "No teleport, kits or shop near a raid for 5 minutes, and an alert for the base's owner."),
		("WipeBlock", "The big weapons unlock some hours after the wipe: first bows and pistols, M4 and C4 later."),
		("SafeZones", "Places where nobody fights, builds or meets animals; attackers are safe nowhere. /safezone"),
		("Clans", "Clans with a chat tag, shared doors, allies, clan chat, levels that give more resources, and wars. /clan"),
		("Backpack", "12 to 36 more slots in a backpack that falls with your bag when you die. /backpack"),
		("AutoDoors", "Doors close by themselves behind you, after the delay you choose."),
		("BaseLights", "Colored lights for your base: look at a wall or an object you built and type /light."),
		("Votes", "Players vote to skip the night, stop the rain or kick someone; admins ask their own questions."),
		("Meteor", "A burning meteor falls now and then: stay clear of the impact, then mine it and its pieces before the others."),
		("Jail", "Admins send a player to jail for some minutes; they keep their things and go back where they were."),
		("WipeTimer", "Counts down to the next wipe under the compass and warns everyone before it."),
		("Stations", "People and objects that open the other plugins: admins place them, players walk up and press E."),
		("FloorIsLava", "The Floor is Lava: it rises over the island and kills. Climb, find crates on the way, the last one alive wins. /lava"),
		("AutoSplitter", "Wood and ore put in a furnace spread over its slots. Each player turns it on or off. /autosplitter"),
		("Skinner", "Skins for the weapon in your hand: gold, camo, frost, lava or a picture, seen in 3D before you put one on. /skin"),
		("Infection", "One player is a zombie, and whoever it kills becomes one too. Hold out until the end. /infection"),
		("AnimalHunt", "Hide among real animals and bite, or hunt the players among them, then swap. /animalhunt"),
		("RaidTraining", "Learn to raid: eight short raids from a shack to a clan base, three stars each for the time, the sulfur and the loot. /raidtraining"),
		("TTT", "Trouble in Terrorist Town: a hidden traitor among you, weapons to find, bodies that talk. Bots fill the match. /ttt"),
		("Murder", "One of you hides a hatchet, another has the only gun. Find 5 clues to get one, or stay alive. Bots fill the match. /murder"),
		("Dungeon", "A portal opens on the island: three waves and a boss in a place of your own, your things are safe. /dungeon"),
		("Spray", "Tags on walls, floors and rocks, among the pictures the server owner lists. /spray"),
		("CatamountLeague", "Football in cars, Red against Blue, 1v1 to 4v4, with and against bots. /ball"),
		("MapMaker", "Admins build arenas, flag maps and race tracks in the game and save them for the mini-games."),
		("Party", "An evening of mini-games: vote for each round, play it together, score a point for each player you beat. /party"),
		("Build", "One world where everybody builds together, with endless pieces, flying. Erased every Monday. /build"),
		("Parkour", "Jump courses against the clock, drawn in game by an admin. /parkour"),
		("Archipelago", "A multiworld randomizer: your recipes are in other games, and what you buy here sends them their items. /ap"),
		("OfflineRaid", "Bases take no damage while their owners are offline. Leaving does not stop a raid. /offline"),
		("Headlamp", "A helmet with a lamp, both hands free. Everyone can craft it; F switches it."),
	};

	/// <summary>Not released: offered in the editor only (<see cref="ServerConfig.DevFeatures"/>, <see cref="PluginHost.Choices"/>).</summary>
	public static bool IsUnreleased( string name ) => string.Equals( name, "Arsenal", StringComparison.OrdinalIgnoreCase );

	/// <summary>Plugins that changed name, old to new (12/12/2026, after 2.15.1): servers keep what they ticked, their settings and their rankings
	/// (<see cref="Today"/>, <c>PluginHost.TakeOldFiles</c>).</summary>
	public static readonly IReadOnlyDictionary<string, string> Renamed = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase )
	{
		["LastStanding"] = "BattleRoyale", ["CatamountBall"] = "CatamountLeague", ["Traitor"] = "TTT", ["RisingTide"] = "FloorIsLava",
	};
	/// <summary>Other names of commands, for who knows the game by them or typed the old one.</summary>
	public static readonly IReadOnlyDictionary<string, string> OtherCommands = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase )
	{
		["traitor"] = "ttt", ["tide"] = "lava", ["league"] = "ball",
	};

	/// <summary>The plugins picked by a host, under their names of today. <paramref name="own"/>: files of the host's folder; one that still has the old
	/// name is their copy, it stays.</summary>
	public static HashSet<string> Today( IEnumerable<string> names, IEnumerable<string> own )
	{
		var files = own.ToHashSet( StringComparer.OrdinalIgnoreCase );
		return names.Select( n => !files.Contains( n ) && Renamed.TryGetValue( n, out var now ) ? now : n ).ToHashSet( StringComparer.OrdinalIgnoreCase );
	}

	/// <summary>NEW badge: plugins that came with this version of the game (written by tools/plugin_news.py, never by hand).</summary>
	public const string NewNames = "";

	public static bool IsNew( string name ) => NewNames.Split( ',' ).Contains( name, StringComparer.OrdinalIgnoreCase );

	/// <summary>Line of the plugins window for a rustlegacy.io/plugins plugin, null for another.</summary>
	public static string Describe( string name )
	{
		var i = IndexOf( name );
		return i >= 0 ? Known[i].About : null;
	}

	/// <summary>A rustlegacy.io/plugins plugin, from its name alone (the browser only receives names: a file of the
	/// server with the same name passes for it).</summary>
	public static bool IsListed( string name ) => IndexOf( name ) >= 0;

	/// <summary>Tooltips of the badges in the plugin list.</summary>
	public const string ListedTip = /*lang*/ "Listed on rustlegacy.io/plugins: its code and commands are on the site";
	public const string NewTip = /*lang*/ "New in this version of the game";
	public const string CustomTip = /*lang*/ "Made for this server: not one of rustlegacy.io/plugins";
	public const string ModifiedTip = /*lang*/ "Named like a rustlegacy.io/plugins plugin, but not the copy that comes with this version of the game: changed by this server, or another version";

	static int IndexOf( string name ) => Array.FindIndex( Known, k => k.Name.Equals( name, StringComparison.OrdinalIgnoreCase ) );

	/// <summary>
	/// Reads the <see cref="PluginHost.LobbyKey"/> key back: names separated by commas (lobby) or a number alone (dedicated server,
	/// whose Steam tags have no room for names).
	/// </summary>
	/// <summary>
	/// Reads plugins/enabled.txt (<see cref="PluginHost.EnabledFile"/>): one name per line or separated by commas,
	/// "#" comments out the end of the line, ".cs" accepted. Null text (no file): null, the whole folder runs.
	/// </summary>
	public static HashSet<string> EnabledList( string text )
	{
		if ( text is null ) return null;
		var names = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var line in text.Split( '\n' ) )
			foreach ( var name in line.Split( '#' )[0].Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) )
				names.Add( name.EndsWith( ".cs", StringComparison.OrdinalIgnoreCase ) ? name[..^3] : name );
		return names;
	}

	public static (string[] Names, int Custom) FromLobby( string text )
	{
		if ( string.IsNullOrWhiteSpace( text ) ) return (Array.Empty<string>(), 0);
		if ( int.TryParse( text, out var count ) ) return (Array.Empty<string>(), Math.Max( 0, count ));
		return (text.Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ), 0);
	}
}
