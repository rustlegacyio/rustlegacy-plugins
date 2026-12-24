namespace RustLegacy;

/// <summary>Particles a plugin plays (<see cref="RustPlugin.PlayEffect"/>): an effect of the game, or a new one it describes. Sent as JSON; each
/// machine bounds it again before it draws. Without an engine type, for tools/tests/PluginContentTests.</summary>
public sealed class PluginEffect
{
	/// <summary>Particles alive at once in one effect, and the square meters of picture they may cover: a few big puffs cost as much as many small ones.</summary>
	public const int MaxCount = 200;
	public const float MaxArea = 400f;

	/// <summary>The game's own pictures a new effect can use, and whether they only exist as light (their background is black).</summary>
	public static readonly Dictionary<string, (string Sprite, bool Light)> Images = new()
	{
		["dot"] = ("default-particle_blend", false), ["puff"] = ("vehicle_tyre_smoke", false), ["smoke"] = ("smoke_crisp_blend", false),
		["ring"] = ("rain_ripple", false), ["leaf"] = ("leaf_fall", false), ["chip"] = ("fleck", false),
		["star"] = ("star02_add", true), ["fire"] = ("fire4", true), ["flame"] = ("flame_1", true),
	};

	/// <summary>An effect of the game: "Blood", "Ore_Death", "Explosion"... Empty: a new one, described from <see cref="Image"/> on.</summary>
	public string Name { get; set; } = "";
	/// <summary>"#rrggbb"; empty: the game's own color, white for a new effect.</summary>
	public string Color { get; set; } = "";
	/// <summary>Times bigger, 0.1 to 3.</summary>
	public float Scale { get; set; } = 1f;
	/// <summary>How long it keeps going, up to 60; 0: all at once (one of the game's that never ends by itself: 5 seconds).</summary>
	public float Seconds { get; set; }

	/// <summary>One of <see cref="Images"/>, an https picture (RichChat.ImageHosts) or a file of the game or of an addon.</summary>
	public string Image { get; set; } = "dot";
	/// <summary>Particles at once, or per second with <see cref="Seconds"/>.</summary>
	public int Count { get; set; } = 20;
	/// <summary>Meters.</summary>
	public float Size { get; set; } = 0.2f;
	/// <summary>Seconds each particle lives.</summary>
	public float Life { get; set; } = 1f;
	/// <summary>Meters per second.</summary>
	public float Speed { get; set; } = 2f;
	/// <summary>Degrees around the direction: 0 a straight jet, 180 every way.</summary>
	public float Spread { get; set; } = 180f;
	/// <summary>1: falls like everything else, 0: floats, below 0: rises.</summary>
	public float Gravity { get; set; }
	/// <summary>Meters around the point where they appear.</summary>
	public float Radius { get; set; }
	/// <summary>0 to 1.</summary>
	public float Opacity { get; set; } = 1f;
	/// <summary>Light instead of matter: bright at night too.</summary>
	public bool Glow { get; set; }
	/// <summary>On a player or an object: they stay behind it instead of moving with it.</summary>
	public bool Trail { get; set; }

	/// <summary>Brings every value into its range, and returns it: what came from a plugin, or from the network.</summary>
	internal PluginEffect Bounded()
	{
		static float In( float value, float min, float max ) => float.IsFinite( value ) ? Math.Clamp( value, min, max ) : min;
		(Name, Color, Image) = (Name?.Trim() ?? "", Color?.Trim() ?? "", Image?.Trim() ?? "");
		(Scale, Seconds) = (In( Scale, 0.1f, 3f ), In( Seconds, 0f, 60f ));
		(Size, Life, Speed) = (In( Size, 0.01f, 5f ), In( Life, 0.1f, 10f ), In( Speed, 0f, 50f ));
		(Spread, Gravity, Radius, Opacity) = (In( Spread, 0f, 180f ), In( Gravity, -5f, 5f ), In( Radius, 0f, 20f ), In( Opacity, 0f, 1f ));
		Count = Math.Clamp( Count, 1, MaxCount );
		return this;
	}

	/// <summary>Of a bounded one: how many particles may be alive at once.</summary>
	internal int Alive
	{
		get
		{
			var wide = Size * Scale;
			var wanted = Seconds > 0f ? Count * MathF.Min( Life, Seconds ) : Count;
			return (int)Math.Clamp( MathF.Min( MathF.Ceiling( wanted ), MaxArea / (wide * wide) ), 1f, MaxCount );
		}
	}

	/// <summary>The color as the particles are drawn (linear light), twice as bright for light: Legacy's additive shader doubles it.</summary>
	internal static (float R, float G, float B)? Linear( string color, bool light )
	{
		if ( PluginLights.Parse( color, 1f ) is not { Ok: true } c ) return null;
		float At( float v ) => MathF.Pow( light ? 2f * v : v, 2.2f );
		return (At( c.R ), At( c.G ), At( c.B ));
	}
}
