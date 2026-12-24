namespace RustLegacy;

/// <summary>
/// Metabolism multipliers for the whole server, set by plugins (<see cref="RustPlugin.Metabolism"/>) and read by
/// the host's metabolism (RustPlayer.Metabolism.cs). Back to their Legacy value when the plugins restart: a plugin
/// sets them in OnLoaded; two plugins on the same value, the last one wins.
/// </summary>
public sealed class MetabolismRules
{
	public static MetabolismRules Current { get; } = new();

	/// <summary>Calories burned at rest and by activity.</summary>
	public float HungerRate { get => _values[0]; set => Set( 0, value ); }
	/// <summary>Extra calories burned by the cold.</summary>
	public float ColdRate { get => _values[1]; set => Set( 1, value ); }
	/// <summary>Radiation damage above the threshold (not its decay).</summary>
	public float RadiationRate { get => _values[2]; set => Set( 2, value ); }
	/// <summary>Health regeneration, and its cost in calories with it.</summary>
	public float RegenRate { get => _values[3]; set => Set( 3, value ); }
	public float StarvingDamage { get => _values[4]; set => Set( 4, value ); }
	public float BleedDamage { get => _values[5]; set => Set( 5, value ); }
	public float PoisonDamage { get => _values[6]; set => Set( 6, value ); }
	/// <summary>Not a Legacy rule (there, cold only burns calories): health lost per minute in full cold
	/// (temperature -1), in proportion to the cold, with rl_metabolism on. 0: none.</summary>
	public float ColdDamagePerMinute { get => _values[7]; set => Set( 7, value ); }

	static float Default( int i ) => i == 7 ? 0f : 1f;   // the last one is not a multiplier
	readonly float[] _values = Enumerable.Range( 0, 8 ).Select( Default ).ToArray();
	/// <summary>The plugin that set each value last.</summary>
	readonly string[] _setBy = new string[8];
	string _plugin;

	void Set( int i, float value ) => (_values[i], _setBy[i]) = (value, _plugin);

	/// <summary>The same rules, for this plugin: what is set next is its own.
	/// shortcut: a plugin that keeps the object and sets it later may be taken for another one; give each plugin its own object if that happens.</summary>
	internal MetabolismRules For( string plugin ) { _plugin = plugin; return this; }

	/// <summary>Legacy's values again: those this plugin set last, or all of them.</summary>
	public void Reset( string plugin = null )
	{
		for ( var i = 0; i < _values.Length; i++ )
			if ( plugin is null || _setBy[i] == plugin ) (_values[i], _setBy[i]) = (Default( i ), null);
	}
}
