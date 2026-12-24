namespace RustLegacy;

/// <summary>The animations a plugin gives its weapon's own model (<see cref="PluginItem.Sequences"/>). Without the engine: tools/tests/PluginContentTests.</summary>
public static class PluginSequences
{
	/// <summary>The name to play for <paramref name="wanted"/>: as written when the model has it, whatever the case (a cooked model keeps two
	/// spellings, v_ak47u@idle_ads and @idle_ADS, and the one the engine lists may not be the one it plays); else the model's own name with _ for -,
	/// which its compiler replaces; null when it has no such animation. A model that lists none: as written.</summary>
	public static string Resolve( IReadOnlyCollection<string> names, string wanted )
	{
		bool Has( string name ) => names.Contains( name, StringComparer.OrdinalIgnoreCase );
		var cooked = wanted.Replace( '-', '_' );
		return names.Count == 0 || Has( wanted ) ? wanted : Has( cooked ) ? cooked : null;
	}

	/// <summary>The shot's animation: the first, then the others in turn (a long burst does not repeat one gesture).</summary>
	public static string InTurn( string first, IReadOnlyList<string> others, int shot )
		=> others is { Count: > 0 } && shot % (others.Count + 1) is > 0 and var i ? others[i - 1] : first;
}
