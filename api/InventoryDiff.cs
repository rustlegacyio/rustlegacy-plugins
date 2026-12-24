namespace RustLegacy;

/// <summary>
/// What entered a player's inventory between two looks (<see cref="RustPlugin.OnItemAdded"/>): item counts by (item, custom
/// item variant), and only what went up. A stack moved or split within the inventory changes nothing. Without the engine:
/// tools/tests/PluginContentTests.
/// </summary>
public static class InventoryDiff
{
	public static Dictionary<(int ItemId, int Variant), int> Counts( IEnumerable<(int ItemId, int Variant, int Amount)> slots )
	{
		var counts = new Dictionary<(int, int), int>();
		foreach ( var (id, variant, amount) in slots )
			if ( id != 0 && amount > 0 ) counts[(id, variant)] = counts.GetValueOrDefault( (id, variant) ) + amount;
		return counts;
	}

	public static IEnumerable<((int ItemId, int Variant) Item, int Added)> Added( IReadOnlyDictionary<(int, int), int> before, IReadOnlyDictionary<(int, int), int> after ) =>
		after.Where( kv => kv.Value > before.GetValueOrDefault( kv.Key ) ).Select( kv => (kv.Key, kv.Value - before.GetValueOrDefault( kv.Key )) );
}
