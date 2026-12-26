namespace RustLegacy;

/// <summary>Host: one plugin's pace for one player's looks. Off the engine: tools/tests/PluginContentTests.</summary>
internal sealed class LookPace
{
	/// <summary>Most samples a second a player's game is asked for.</summary>
	internal const float Most = 30f;

	double _next = double.MinValue;

	public float PerSecond { get; init; }

	/// <summary>A sample is due now. A late one does not push the next ones back; after a rest, no burst to catch up.</summary>
	public bool Due( double now )
	{
		if ( now < _next - 0.002 ) return false;
		var every = 1.0 / Math.Max( 0.01f, PerSecond );
		_next = Math.Max( _next, now - every ) + every;
		return true;
	}
}
