namespace RustLegacy;

/// <summary>Outline of a plugin zone (<see cref="PluginZone"/>) seen from above, in its own frame: a circle of radius
/// <c>a</c>, or a box of half sizes <c>a</c> × <c>b</c>. No engine types: tools/tests/ZoneTests runs it.</summary>
public static class ZoneRules
{
	public static bool Inside( float x, float y, bool box, float a, float b ) =>
		box ? MathF.Abs( x ) <= a && MathF.Abs( y ) <= b : x * x + y * y <= a * a;

	/// <summary>The nearest point that stays on the <paramref name="inside"/> side, <paramref name="margin"/> from the outline.</summary>
	public static (float X, float Y) Keep( float x, float y, bool inside, bool box, float a, float b, float margin )
	{
		if ( inside )
		{
			a = MathF.Max( 0f, a - margin );
			b = MathF.Max( 0f, b - margin );
			if ( Inside( x, y, box, a, b ) ) return (x, y);
			if ( box ) return (Math.Clamp( x, -a, a ), Math.Clamp( y, -b, b ));
		}
		else
		{
			a += margin;
			b += margin;
			if ( !Inside( x, y, box, a, b ) ) return (x, y);
			// out by the nearest side
			if ( box ) return a - MathF.Abs( x ) < b - MathF.Abs( y ) ? (x < 0f ? -a : a, y) : (x, y < 0f ? -b : b);
		}
		var length = MathF.Sqrt( x * x + y * y );
		return length < 0.001f ? (a, 0f) : (x / length * a, y / length * a);
	}

	/// <summary>Whether a wall (<see cref="PluginZone.Solid"/>: "in", "out", "both") holds a player who is on this side.</summary>
	public static bool Holds( string solid, bool inside ) => solid == "both" || solid == (inside ? "in" : "out");
}
