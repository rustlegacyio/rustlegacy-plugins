namespace RustLegacy;

/// <summary>Numbers of a plugin's ball (<c>RustPlugin.SpawnBall</c>), applied by the host. Without the engine: tools/tests/PluginContentTests.</summary>
public static class PluginBallRules
{
	/// <summary>Meters per second, whatever pushes it.</summary>
	public const float TopSpeed = 60f;
	/// <summary>On the machines that only watch it: faster than this (m/s) it goes through their own player, whom an unstoppable copy would throw.</summary>
	public const float ThroughPlayers = 6f;

	/// <summary>Never <c>Vehicle.LightProp</c> (250): a car would crash into it instead of pushing it.</summary>
	public static float Mass( float kg ) => float.IsFinite( kg ) ? Math.Clamp( kg, 1f, 200f ) : 20f;

	/// <summary>Meters per second a shot, a blow or a blast gives it: a point of damage pushes one kilogram by one meter per second.</summary>
	public static float HitSpeed( float damage, float kg ) => float.IsFinite( damage ) ? Math.Clamp( damage / Mass( kg ), 0f, TopSpeed ) : 0f;

	/// <summary>What to add to the ball's speed away from a player who walks into it at <paramref name="walk"/> (both along the line from the
	/// player to the ball): it leaves a little faster than they come, and nothing holds back one that is already leaving.</summary>
	public static float Nudge( float ball, float walk ) => walk > 0f && float.IsFinite( walk ) ? MathF.Max( 0f, walk * 1.15f - ball ) : 0f;

	/// <summary>Factor that brings a speed back under <see cref="TopSpeed"/>; 0 for one that is not a number.</summary>
	public static float Limit( float speed ) => !float.IsFinite( speed ) ? 0f : speed > TopSpeed ? TopSpeed / speed : 1f;
}
