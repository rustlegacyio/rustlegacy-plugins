namespace RustLegacy;

/// <summary>What a plugin's human NPC does when nobody fights it.</summary>
public enum BotBehavior { Roam, Guard, Passive, Fighter }

/// <summary>The body a plugin's human NPC wears.</summary>
public enum BotBody { Survivor, Soldier, Pilot }

/// <summary>Reads the text values of a <see cref="PluginBot"/> (pure: tested in PluginContentTests).</summary>
public static class PluginBotRules
{
	/// <summary>"" and "roam": Roam, "guard", "passive", "fighter", case ignored; unknown: null (the definition is refused).</summary>
	public static BotBehavior? ParseBehavior( string s ) =>
		string.IsNullOrWhiteSpace( s ) ? BotBehavior.Roam
		: Enum.TryParse<BotBehavior>( s.Trim(), true, out var b ) && Enum.IsDefined( b ) ? b : null;

	/// <summary>"" and "survivor": Survivor, "soldier", "pilot", case ignored; unknown: null.</summary>
	public static BotBody? ParseBody( string s ) =>
		string.IsNullOrWhiteSpace( s ) ? BotBody.Survivor
		: Enum.TryParse<BotBody>( s.Trim(), true, out var b ) && Enum.IsDefined( b ) ? b : null;

	/// <summary>Zero or less (or NaN): 100; otherwise 1 to 10000.</summary>
	public static float ClampHealth( float h ) => !(h > 0f) ? 100f : Math.Clamp( h, 1f, 10000f );

	/// <summary>A guard fights players within 30 m of its post (inches), and is leashed to it as far.</summary>
	public const float GuardRange = 30f * 39.37f;

	/// <summary>Whether an NPC may pick a player <paramref name="inchesFromHome"/> from its spawn point: a roamer anyone, a guard
	/// those near its post, a passive one only the player who hit it (<paramref name="attackedUs"/>, which a guard answers anywhere).</summary>
	public static bool MayTarget( BotBehavior b, float inchesFromHome, bool attackedUs ) => b switch
	{
		BotBehavior.Guard => attackedUs || inchesFromHome <= GuardRange,
		BotBehavior.Passive => attackedUs,
		_ => true,
	};

	/// <summary>Whether a fighter takes on something <paramref name="inchesFromHome"/> from the centre of its area: in its range, and
	/// for another fighter (<paramref name="foeTeam"/>, null for a player) not of its own team; an empty team fights everyone.</summary>
	public static bool MayFight( float inchesFromHome, float rangeMeters, string team, string foeTeam ) =>
		inchesFromHome <= rangeMeters * 39.37f && (foeTeam is null || string.IsNullOrEmpty( team ) || !team.Equals( foeTeam, StringComparison.OrdinalIgnoreCase ));

	/// <summary>Whether a smoke hides a target: the line of sight passes <paramref name="fromCenter"/> inches from its middle, at its closest. Not one
	/// <paramref name="away"/> inches away or less than 2.5 m: at arm's length, smoke or not.</summary>
	public static bool SmokeHides( float fromCenter, float radiusMeters, float away ) => away > 2.5f * 39.37f && fromCenter < radiusMeters * 0.85f * 39.37f;

	/// <summary>Whether an NPC of the same plugin answers a player who hurt one <paramref name="inchesFromHurt"/> away, as if hit
	/// itself: a guard or a passive one within <see cref="GuardRange"/>, but not an invulnerable passive one (a trader).</summary>
	public static bool BacksUp( BotBehavior b, bool invulnerable, float inchesFromHurt ) =>
		b is BotBehavior.Guard or BotBehavior.Passive && !(invulnerable && b == BotBehavior.Passive) && inchesFromHurt <= GuardRange;
}
