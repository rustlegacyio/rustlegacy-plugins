namespace RustLegacy;

/// <summary>What a plugin gives a player to place (<c>RustPlugin.StartPlacing</c>): a see-through model that follows their view, turned with the wheel.</summary>
public sealed class PluginPlacing
{
	/// <summary>A model of the game or a package, as in SpawnProp.</summary>
	public string Model { get; set; } = "";
	/// <summary>Its name, over the line of keys.</summary>
	public string Label { get; set; } = "";
	public string Color { get; set; } = "#33ff33";
	/// <summary>How far it can be placed, in meters.</summary>
	public float Reach { get; set; } = 40f;
	/// <summary>Meters between two places of the grid, that the player turns off and on.</summary>
	public float Grid { get; set; } = 0.5f;
	/// <summary>A building piece stands on cells of 5 m, floors of 4 m: in their "center" (foundation, ceiling, stairs, ramp), on an "edge" (wall, doorway,
	/// window) or a "corner" (pillar). "": anything else, it rests on what is looked at.</summary>
	public string Piece { get; set; } = "";
	/// <summary>Meters of a building piece under the spot looked at: 4 for a foundation and a ceiling, whose top is aimed at.</summary>
	public float Sunk { get; set; }
	/// <summary>A ceiling: aimed at a floor or at the side of a wall, it goes on top of the walls, not down into that floor.</summary>
	public bool Over { get; set; }
	/// <summary>Height of a floor of the building (world units): with the grid, its pieces stand on this floor or whole floors away. Null: the first piece.</summary>
	public float? Floor { get; set; }
	/// <summary>Someone's place: it looks where the player looks, turns, but neither tilts nor rises.</summary>
	public bool Upright { get; set; }
}

/// <summary>Where the grid puts it. No engine types: tested by tools/tests/PluginContentTests.</summary>
public static class PlacingRules
{
	/// <summary>What the wheel changes, in the order of the key.</summary>
	public const int Turn = 0, Tilt = 1, Lean = 2, Raise = 3, Axes = 4;

	public static float Snap( float value, float step ) => step > 0f ? MathF.Round( value / step ) * step : value;

	/// <summary>One notch of the wheel: degrees, or meters of height.</summary>
	public static float Notch( PluginPlacing tool, int axis, bool grid ) => axis == Raise ? (!grid ? 0.1f : tool.Piece != "" && tool.Floor is not null ? 4f : 0.5f)
		: !grid ? 5f : axis != Turn || tool.Piece == "" ? 15f : tool.Piece == "edge" ? 180f : 90f;

	/// <summary>The floor a ceiling aimed at a piece goes to (<see cref="PluginPlacing.Over"/>), in floors from the first one. <paramref name="aimed"/>: the spot
	/// looked at, less what it is sunk; <paramref name="under"/>: the floor of that piece; <paramref name="top"/>: it is the foundation or the ceiling of the same cell.</summary>
	// 0.1: the top of a wood wall is 15 cm over its floor
	public static int Over( float aimed, int under, bool top ) => top ? under + 1 : Math.Max( under, (int)MathF.Ceiling( aimed - 0.1f ) );

	/// <summary>Where a building piece goes, in half cells: foundations at even numbers, pillars at odd ones, walls on the nearest edge and along it.</summary>
	public static (int X, int Y, float Yaw) Cell( string piece, float x, float y, float yaw )
	{
		int Even( float v ) => (int)MathF.Round( v / 2f ) * 2;
		int Odd( float v ) => (int)MathF.Floor( v / 2f ) * 2 + 1;
		if ( piece == "corner" ) return (Odd( x ), Odd( y ), 0f);
		if ( piece != "edge" ) return (Even( x ), Even( y ), Snap( yaw, 90f ));
		var turned = Snap( yaw, 180f );
		return MathF.Abs( x - Even( x ) ) > MathF.Abs( y - Even( y ) ) ? (Odd( x ), Even( y ), turned + 90f) : (Even( x ), Odd( y ), turned);
	}
}
