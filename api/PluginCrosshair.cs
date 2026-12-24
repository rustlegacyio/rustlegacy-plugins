namespace RustLegacy;

/// <summary>A crosshair of a plugin, on an item (<see cref="PluginItem.Crosshair"/>) or on a player (<c>RustPlugin.SetCrosshair</c>): the
/// held item's comes first. It takes the place of the player's own, whatever their options. Drawn by Hud.razor on their machine.</summary>
public sealed class PluginCrosshair
{
	/// <summary>"dot", "cross", "circle", or "none": no crosshair at all.</summary>
	public string Shape { get; set; } = "dot";
	/// <summary>An image instead (<see cref="RichChat.SafeImagePath"/>), in its own colors.</summary>
	public string Image { get; set; } = "";
	public string Color { get; set; } = "#ffffff";
	/// <summary>Pixels of a 1080-pixel-high screen, 2 to 1080; 0: 4 for a dot, 18 for a cross, 14 for a circle, 32 for an image.</summary>
	public float Size { get; set; }
	/// <summary>Of the lines of a cross and a circle, 1 to 20.</summary>
	public float Thickness { get; set; } = 2f;
	/// <summary>Empty middle of a cross, across; 0: its lines meet.</summary>
	public float Gap { get; set; } = 6f;
	/// <summary>Shown while aiming too: the game's hides then.</summary>
	public bool Aiming { get; set; }

	/// <summary>The inline styles of the boxes that draw it, around the middle of the screen. <paramref name="color"/> and
	/// <paramref name="image"/> (null: none) have been checked by the caller.</summary>
	public List<string> Boxes( string color, string image )
	{
		static float Within( float v, float min, float max, float other ) => float.IsFinite( v ) && v > 0f ? Math.Clamp( v, min, max ) : other;
		static string Box( float x, float y, float w, float h, string look )
			=> FormattableString.Invariant( $"position: absolute; left: 50%; top: 50%; width: {w:0.##}px; height: {h:0.##}px; margin-left: {x:0.##}px; margin-top: {y:0.##}px; pointer-events: none; {look}" );
		var shape = Shape?.Trim().ToLowerInvariant();
		if ( shape == "none" ) return new();
		if ( image is not null )
		{
			var side = Within( Size, 2f, 1080f, 32f );
			return new() { Box( -side / 2f, -side / 2f, side, side, $"background-image: url( {image} ); background-size: contain; background-position: center; background-repeat: no-repeat;" ) };
		}
		var thick = Within( Thickness, 1f, 20f, 2f );
		if ( shape == "circle" )
		{
			var size = Within( Size, 2f, 1080f, 14f );
			return new() { Box( -size / 2f, -size / 2f, size, size, FormattableString.Invariant( $"border: {thick:0.##}px solid {color}; border-radius: {size / 2f:0.##}px;" ) ) };
		}
		if ( shape == "cross" )
		{
			var size = Within( Size, 2f, 1080f, 18f );
			var gap = Math.Min( Within( Gap, 0f, 1080f, 0f ), size - 1f );
			var arm = (size - gap) / 2f;
			var look = $"background-color: {color};";
			return new() { Box( -size / 2f, -thick / 2f, arm, thick, look ), Box( gap / 2f, -thick / 2f, arm, thick, look ),
				Box( -thick / 2f, -size / 2f, thick, arm, look ), Box( -thick / 2f, gap / 2f, thick, arm, look ) };
		}
		var dot = Within( Size, 2f, 1080f, 4f );
		return new() { Box( -dot / 2f, -dot / 2f, dot, dot, $"background-color: {color};" ) };
	}
}
