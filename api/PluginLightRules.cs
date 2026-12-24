namespace RustLegacy;

/// <summary>Lights of plugin objects (<see cref="PluginItem.Light"/>, <see cref="RustPlugin.SetLight"/>): their color and reach.
/// This part without the engine: tools/tests/PluginContentTests.</summary>
public static partial class PluginLights
{
	public const float MinMeters = 1f, MaxMeters = 30f;

	/// <summary>"#rgb" or "#rrggbb" and a radius in meters (1 to 30) → color 0-1 and radius in inches; not Ok for no light.</summary>
	public static (bool Ok, float R, float G, float B, float Inches) Parse( string color, float meters )
	{
		var hex = (color ?? "").Trim().TrimStart( '#' );
		if ( hex.Length == 3 ) hex = string.Concat( hex.Select( c => $"{c}{c}" ) );
		if ( hex.Length != 6 || !int.TryParse( hex, System.Globalization.NumberStyles.HexNumber, null, out var rgb ) ) return default;
		var inches = Math.Clamp( meters, MinMeters, MaxMeters ) * 39.37f;
		return (true, ((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, inches);
	}
}
