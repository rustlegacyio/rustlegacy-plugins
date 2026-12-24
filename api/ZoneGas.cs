using Sandbox.Rendering;

namespace RustLegacy;

/// <summary>The toxic gas around a plugin zone (<see cref="PluginZone.Gas"/>), drawn over the scene and under the HUD. The engine's
/// volumetric fog only has volumes that add fog: none can leave a circle clear. Added to the game camera by the first zone with gas.
/// shortcut: one zone's gas at a time, the nearest; a second pass per zone if two must show together.</summary>
[Title( "Zone Gas" ), Category( "Post Processing" ), Icon( "cloud" )]
public sealed class ZoneGas : BasePostProcess<ZoneGas>
{
	const float M = 39.37f;
	static Material _material;
	readonly CommandList _command = new( "Zone Gas" );
	/// <summary>There is gas in the player's room.</summary>
	internal bool Shown { get; private set; }

	protected override void OnDisabled() => Scene?.RenderAttributes.Set( "GasSky", Vector4.Zero );

	public override void Render()
	{
		var eye = Camera.WorldPosition;
		if ( Scene.GetAllComponents<PluginZone>().Where( z => z.HasGas && !Rooms.Hidden( z.GameObject ) ).MinBy( z => z.WorldPosition.Distance( eye ) ) is not { } zone )
		{
			Shown = false;
			Scene.RenderAttributes.Set( "GasSky", Vector4.Zero );
			return;
		}
		Shown = true;
		Color.TryParse( zone.Gas, out var color );
		// lit by hand, as dark as the night but never clear
		var light = MathF.Max( 0.05f, MathF.Pow( TimeOfDay.Instance?.LerpValue ?? 1f, 0.75f ) );
		_material ??= Material.FromShader( "shaders/zone_gas.shader" );
		var forward = Rotation.FromYaw( zone.WorldRotation.Yaw() ).Forward;
		var lit = TimeOfDay.Linear( color, light );
		var c = _command;
		c.Reset();
		c.Attributes.Set( "GasColor", new Vector4( lit.r, lit.g, lit.b, 1f ) );
		// the line on the ground: the same hue at its brightest, at night too
		var edge = TimeOfDay.Linear( color, MathF.Max( 0.5f, light ) );
		var peak = MathF.Max( 0.01f, MathF.Max( edge.r, MathF.Max( edge.g, edge.b ) ) );
		c.Attributes.Set( "GasEdge", new Vector4( edge.r / peak, edge.g / peak, edge.b / peak, 1f ) * MathF.Max( 0.5f, light ) );
		c.Attributes.Set( "GasCentre", zone.WorldPosition );
		c.Attributes.Set( "GasAxis", new Vector2( forward.x, forward.y ) );
		c.Attributes.Set( "GasShape", zone.Box ? new Vector4( zone.Length * 0.5f, zone.Width * 0.5f, 1f, zone.GasDepth ) : new Vector4( zone.Radius, zone.Radius, 0f, zone.GasDepth ) );
		c.Attributes.Set( "GasTop", zone.Height );
		c.Attributes.GrabDepthTexture( "GasSceneDepth" );
		c.Attributes.SetValue( "D_GAS_MSAA", RenderValue.MsaaCombo );
		c.Blit( _material );
		// from inside the gas, the sky it hides, in its color (tod_sky): up to the slope where it hides it all around
		var far = (zone.Box ? new Vector2( zone.Length, zone.Width ).Length * 0.5f : zone.Radius) + (eye - zone.WorldPosition).WithZ( 0f ).Length / M + 12f;
		var slope = zone.GasDepth > 0f || zone.Contains( eye ) ? 0f : MathF.Max( 0f, (zone.Height - (eye.z - zone.WorldPosition.z) / M) / far );
		Scene.RenderAttributes.Set( "GasSky", new Vector4( lit.r, lit.g, lit.b, slope ) );
		// while the scene's depth is there, under what is in hand
		InsertCommandList( c, Stage.AfterTransparent, 40, "ZoneGas" );
	}
}
