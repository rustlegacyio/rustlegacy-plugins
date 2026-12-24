namespace RustLegacy;

/// <summary>A picture on a wall, the ground or an object (<see cref="RustPlugin.SpawnPoster"/>): a tag, a poster, a logo. Sent as JSON; each machine
/// checks its address and bounds it again before it draws. Without an engine type, for tools/tests/PluginContentTests.</summary>
public sealed class PluginPoster
{
	/// <summary>An https picture (RichChat.ImageHosts), or a file of the game or of an addon ("ui/side/m4_white.png").</summary>
	public string Image { get; set; } = "";
	/// <summary>Meters; a height of 0 keeps the proportions of the picture.</summary>
	public float Width { get; set; } = 1f;
	public float Height { get; set; }
	/// <summary>Degrees, clockwise.</summary>
	public float Turn { get; set; }
	/// <summary>Multiplied to the picture: a white one takes this color.</summary>
	public string Color { get; set; } = "#ffffff";
	/// <summary>0 to 1.</summary>
	public float Opacity { get; set; } = 1f;
	/// <summary>From how far it shows.</summary>
	public float Meters { get; set; } = 60f;
	/// <summary>0: until the plugins restart.</summary>
	public float Seconds { get; set; }

	/// <summary>Brings every value into its range, and returns it.</summary>
	internal PluginPoster Bounded()
	{
		static float In( float value, float min, float max, float other ) => float.IsFinite( value ) ? Math.Clamp( value, min, max ) : other;
		Image = Image?.Trim() ?? "";
		(Width, Height) = (In( Width, 0.05f, 30f, 1f ), Height > 0f ? In( Height, 0.05f, 30f, 0f ) : 0f);
		(Turn, Opacity) = (In( Turn, -3600f, 3600f, 0f ), In( Opacity, 0f, 1f, 1f ));
		(Meters, Seconds) = (In( Meters, 2f, 400f, 60f ), In( Seconds, 0f, 1e7f, 0f ));
		return this;
	}

	/// <summary>Of a bounded one, in meters, for a picture of these pixels: a very tall one stays as tall as the limit.</summary>
	internal (float Width, float Height) SizeFor( int width, int height ) => (Width, Height > 0f ? Height : Math.Clamp( Width * height / Math.Max( 1, width ), 0.05f, 30f ));
}
