namespace RustLegacy;

/// <summary>An armor number of a custom item (<see cref="PluginItem.Stats"/>): "Protection.Bullet" is the index of a damage type in
/// <see cref="ItemDefinition.Protection"/>. Without the engine: tools/tests/PluginContentTests.</summary>
public static class ProtectionKey
{
	const string Prefix = "Protection.";

	public static bool IsProtection( string key ) => key?.StartsWith( Prefix, StringComparison.OrdinalIgnoreCase ) == true;

	/// <summary>Index of the damage type named after "Protection." among <paramref name="damageTypes"/> (the enum's names), -1 if none.</summary>
	public static int Index( string key, string[] damageTypes ) => !IsProtection( key ) ? -1
		: Array.FindIndex( damageTypes, n => string.Equals( n, key[Prefix.Length..], StringComparison.OrdinalIgnoreCase ) );
}
