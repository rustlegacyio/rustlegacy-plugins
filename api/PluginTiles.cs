namespace RustLegacy;

/// <summary>What a plugin puts in the players' plugin menu (P): a tile that runs its chat command (<c>RustPlugin.AddTile</c>).</summary>
public sealed class PluginTile
{
	public string Label { get; set; } = "";
	/// <summary>The chat command a click runs, "/shop": it should open a window.</summary>
	public string Command { get; set; } = "";
	/// <summary>As <see cref="PluginNotice.Icon"/>.</summary>
	public string Icon { get; set; } = "extension";
	/// <summary>Its heading: one of <see cref="PluginTiles.Categories"/>, or your own.</summary>
	public string Category { get; set; } = "";
	/// <summary>Tooltip.</summary>
	public string Description { get; set; } = "";
	public bool AdminOnly { get; set; }
	/// <summary>With <see cref="AdminOnly"/>: who has this permission sees it too.</summary>
	public string Permission { get; set; } = "";
	/// <summary>Written by the game: the plugin it comes from.</summary>
	public string Plugin { get; set; } = "";
	/// <summary>Where it happens (<c>RustPlugin.SetTilePlace</c>): an icon on everyone's map, a click on it runs the command.</summary>
	public Vector3? Place { get; set; }
}

/// <summary>The plugin menu's order, its pins and its windows. Pure logic, tested in tools/tests/QuickFixTests.</summary>
public static class PluginTiles
{
	public const string Title = /*lang*/ "Plugins", Command = "plugins", Pinned = /*lang*/ "Pinned", Other = /*lang*/ "Other", Admin = /*lang*/ "Admin";
	public static readonly string[] Categories = { /*lang*/ "Play", /*lang*/ "Money", /*lang*/ "Fights and raids", /*lang*/ "Bases and friends", /*lang*/ "World", /*lang*/ "Server" };
	static readonly string[] Icons = { "sports_esports", "payments", "shield", "home", "public", "dns" };
	public const int MaxPins = 12;

	/// <summary>Of a heading: a plugin's own has the one of a folder.</summary>
	public static string IconOf( string heading ) => heading == Pinned ? "push_pin" : heading == Admin ? "admin_panel_settings" : heading == Other ? "extension"
		: Array.FindIndex( Categories, c => c.Equals( heading, StringComparison.OrdinalIgnoreCase ) ) is >= 0 and var i ? Icons[i] : "folder";

	/// <summary>A pin as the player's settings keep it.</summary>
	public static string Key( PluginTile tile ) => $"{tile.Plugin}.{tile.Label}".Replace( ',', ' ' );

	/// <summary>The pins with <paramref name="key"/> added, or taken off when it was there.</summary>
	public static string Toggle( string pins, string key )
	{
		var list = Split( pins );
		if ( !list.Remove( key ) && list.Count < MaxPins ) list.Add( key );
		return string.Join( ",", list );
	}
	static List<string> Split( string pins ) => (pins ?? "").Split( ',', StringSplitOptions.RemoveEmptyEntries ).Distinct().Take( MaxPins ).ToList();

	static string HeadingOf( PluginTile tile ) => tile.AdminOnly ? Admin : string.IsNullOrWhiteSpace( tile.Category ) ? Other : tile.Category.Trim();
	static int Rank( string heading )
	{
		var i = Array.FindIndex( Categories, c => c.Equals( heading, StringComparison.OrdinalIgnoreCase ) );
		return i >= 0 ? i : heading == Other ? 98 : heading == Admin ? 99 : 50;
	}

	/// <summary>The tiles under their headings: the player's pins first, in the order they pinned them.</summary>
	public static List<(string Heading, PluginTile Tile)> Sort( IEnumerable<PluginTile> tiles, string pins )
	{
		var order = Split( pins );
		var all = tiles.Select( t => (Pin: order.IndexOf( Key( t ) ), Heading: HeadingOf( t ), Tile: t) ).ToList();
		return all.Where( t => t.Pin >= 0 ).OrderBy( t => t.Pin ).Select( t => (Pinned, t.Tile) )
			.Concat( all.Where( t => t.Pin < 0 ).OrderBy( t => Rank( t.Heading ) ).ThenBy( t => t.Heading, StringComparer.OrdinalIgnoreCase )
				.ThenBy( t => t.Tile.Label, StringComparer.OrdinalIgnoreCase ).Select( t => (t.Heading, t.Tile) ) ).ToList();
	}

	/// <summary>A click may run it alone: no words to add, or all of them optional ("[name]").</summary>
	public static bool RunsAlone( string args )
	{
		var rest = (args ?? "").Trim();
		while ( rest.StartsWith( '[' ) && rest.IndexOf( ']' ) is > 0 and var end ) rest = rest[(end + 1)..].Trim();
		return rest.Length == 0;
	}
}
