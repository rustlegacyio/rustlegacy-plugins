namespace RustLegacy;

/// <summary>A line of the plugin list (<see cref="PluginList"/>: host lobby, Admin > SERVER, server browser). Badge: listed, modified
/// or custom (<see cref="ServerPlugin"/>); Origin: where it comes from when that says something; On: null without a switch.</summary>
public sealed record PluginRow( string Name, string Badge, string About, string Origin = "", bool? On = null );

/// <summary>Sorting, filters and search of the plugin list. Pure logic, tested in tools/tests/QuickFixTests.</summary>
public static class PluginRows
{
	public const string Others = /*lang*/ "Other plugins";

	/// <summary>The plugins by subject, as in plugins/README.md (tools/tests/test_plugin_catalog.py checks it); icon: Material Icons.</summary>
	public static readonly (string Title, string Icon, string Names)[] Categories =
	{
		(/*lang*/ "Mini-games", "sports_esports", "Arena,Duel,CaptureTheFlag,BattleRoyale,Horde,PropHunt,Race,KingOfTheHill,FloorIsLava,Infection,AnimalHunt,RaidTraining,TTT,Murder,CatamountLeague,Party,Parkour,Build"),
		(/*lang*/ "Money and rewards", "paid", "Economy,Casino,Cases,Quests,Levels,Bounty,ChatGames,Kits,Recycler,Outpost"),
		(/*lang*/ "PvP and raids", "gps_fixed", "KillFeed,Karma,RaidBlock,WipeBlock,SafeZones,OfflineRaid"),
		(/*lang*/ "Bases and community", "home", "Clans,Home,Backpack,AutoDoors,BaseLights,Teleporter,Remover,Votes,AutoSplitter,Spray"),
		(/*lang*/ "World, events and items", "public", "Airdrop,Meteor,AlphaWolf,Presents,Survival,Legendary,AK47,Rally,NoMobs,ClearSky,NoGrass,Skinner,Dungeon,Archipelago,Headlamp"),
		(/*lang*/ "Running the server", "build", "ServerInfo,Groups,Chat,Jail,Give,Creative,ReservedSlots,WipeTimer,Stations,MapMaker"),
	};

	static int CategoryOf( string name ) => Array.FindIndex( Categories, c => c.Names.Split( ',' ).Contains( name, StringComparer.OrdinalIgnoreCase ) );

	public static string Icon( string name ) => CategoryOf( name ) is >= 0 and var i ? Categories[i].Icon : "extension";

	/// <summary>The sorts: key and label. "on" only where the plugins have a switch.</summary>
	public static readonly (string Key, string Label)[] Sorts = { ("category", /*lang*/ "Category"), ("name", /*lang*/ "Name"), ("badge", /*lang*/ "Badge"), ("new", /*lang*/ "New first"), ("on", /*lang*/ "On first") };

	/// <summary>The filters: key and label; one that keeps nothing is not shown.</summary>
	public static readonly (string Key, string Label)[] Filters = { ("all", /*lang*/ "All"), ("on", /*lang*/ "On"), ("new", /*lang*/ "New"), ("listed", "rustlegacy.io"), ("modified", /*lang*/ "Modified"), ("custom", /*lang*/ "Custom") };

	/// <summary>NEW: a rustlegacy.io plugin of this version, not one of the server's own that has the same name.</summary>
	public static bool IsNew( PluginRow row ) => row.Badge != "custom" && PluginCatalog.IsNew( row.Name );

	/// <summary>The NEW badge, until the mouse goes over the card (seen: names, comma separated). The New filter and sort keep the
	/// plugins already seen: a card must not move under the mouse.</summary>
	public static bool Unseen( PluginRow row, string seen ) => IsNew( row ) && !(seen ?? "").Split( ',' ).Contains( row.Name, StringComparer.OrdinalIgnoreCase );

	/// <summary>The seen names with this one; those no longer new are dropped.</summary>
	public static string See( string name, string seen ) => string.Join( ",", $"{seen},{name}".Split( ',' ).Where( PluginCatalog.IsNew ).Distinct( StringComparer.OrdinalIgnoreCase ) );

	public static bool Keeps( string filter, PluginRow row ) => filter switch
	{
		"on" => row.On == true,
		"new" => IsNew( row ),
		"listed" or "modified" or "custom" => row.Badge == filter,
		_ => true,
	};

	/// <summary>Every word typed is in the name, the description or the category, in English or as shown.</summary>
	public static bool Matches( string search, PluginRow row )
	{
		var category = CategoryOf( row.Name ) is >= 0 and var i ? Categories[i].Title : Others;
		var text = $"{row.Name} {row.About} {category} {Lang.T( category )}";
		return (search ?? "").Split( ' ', StringSplitOptions.RemoveEmptyEntries ).All( w => text.Contains( w, StringComparison.OrdinalIgnoreCase ) );
	}

	/// <summary>The rows under their headings (empty heading: none), by name under each.</summary>
	public static List<(string Title, List<PluginRow> Rows)> Groups( IEnumerable<PluginRow> rows, string sort )
	{
		(int Rank, string Title) Group( PluginRow row ) => sort switch
		{
			"name" => (0, ""),
			"badge" => row.Badge == "listed" ? (0, "rustlegacy.io") : row.Badge == "modified" ? (1, /*lang*/ "Modified") : (2, /*lang*/ "Custom"),
			"new" => IsNew( row ) ? (0, /*lang*/ "New") : (1, /*lang*/ "Already there"),
			"on" => row.On == true ? (0, /*lang*/ "On") : (1, /*lang*/ "Off"),
			_ => CategoryOf( row.Name ) is >= 0 and var i && row.Badge != "custom" ? (i, Categories[i].Title) : (Categories.Length, Others),
		};
		return rows.GroupBy( Group ).OrderBy( g => g.Key.Rank )
			.Select( g => (g.Key.Title, g.OrderBy( r => r.Name, StringComparer.OrdinalIgnoreCase ).ToList()) ).ToList();
	}
}
