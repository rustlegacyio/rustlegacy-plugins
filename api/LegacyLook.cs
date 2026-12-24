namespace RustLegacy;

/// <summary>How a modern cloud model is made to sit beside Legacy's guns (<see cref="VariantPaint.TuneLegacy"/>): its own color texture with less contrast
/// and color, and m4.vmat's matte highlight. Without the engine: tools/tests/PluginContentTests.</summary>
/// <param name="Contrast">1: as painted, 0: one flat tone.</param>
/// <param name="Saturation">1: as painted, 0: grey.</param>
/// <param name="Brightness">Times the texture: the Rust guns' metal is painted lighter than Legacy's (m4_color.png).</param>
/// <param name="Specular">g_vLegacySpecColor, 0.218 on the M4, 0.232 on the MP5A4.</param>
/// <param name="Shininess">g_flLegacyShininess, 0.34 on the M4 (a tight highlight), 0.089 on the MP5A4 (a wide one).</param>
/// <param name="Roughness">0: the full highlight, 1: none.</param>
public readonly record struct LegacyLook( float Contrast, float Saturation, float Brightness, float Specular, float Shininess, float Roughness )
{
	public static readonly LegacyLook Default = new( 0.75f, 0.8f, 0.75f, 0.22f, 0.2f, 0.5f );

	/// <summary>One channel of a pixel: towards the pixel's own grey (<paramref name="light"/>), then towards the texture's mean.</summary>
	public byte Mute( byte channel, float light, float mean )
	{
		var value = light + (channel - light) * Saturation;
		return (byte)Math.Clamp( mean + (value - mean) * Contrast, 0f, 255f );
	}
}
