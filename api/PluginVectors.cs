namespace RustLegacy;

/// <summary>Positions a plugin writes as text (<see cref="PluginItem.Sight"/>, ViewOffset...): "x,y,z", and a socket "bone x,y,z"
/// (a bone of the model, then where on it). Without the engine: tools/tests/PluginContentTests.</summary>
public static class PluginVectors
{
	public static (float X, float Y, float Z)? Parse( string text )
	{
		var parts = (text ?? "").Split( ',' );
		if ( parts.Length != 3 ) return null;
		var inv = System.Globalization.CultureInfo.InvariantCulture;
		var n = System.Globalization.NumberStyles.Float;
		return float.TryParse( parts[0].Trim(), n, inv, out var x ) && float.TryParse( parts[1].Trim(), n, inv, out var y )
			&& float.TryParse( parts[2].Trim(), n, inv, out var z ) ? (x, y, z) : null;
	}

	/// <summary>"bone" or "bone x,y,z" (the offset may contain spaces after its commas); null when empty or the offset is wrong.</summary>
	public static (string Bone, (float X, float Y, float Z) Offset)? Socket( string text )
	{
		var t = (text ?? "").Trim();
		if ( t.Length == 0 ) return null;
		var space = t.IndexOf( ' ' );
		if ( space < 0 ) return (t, (0f, 0f, 0f));
		return Parse( t[(space + 1)..] ) is { } offset ? (t[..space], offset) : null;
	}
}
