namespace RustLegacy;

/// <summary>One position update of a player (<see cref="RustPlugin.OnPlayerMove"/>). Promised to plugin authors, as <see cref="RustPlugin"/> is.</summary>
public readonly record struct PlayerMove
{
	/// <summary>The feet at the update before, and at this one (world units, inches).</summary>
	public Vector3 From { get; init; }
	public Vector3 To { get; init; }
	/// <summary>Seconds on the server since the update before, 0 when both came in the same server frame.</summary>
	public float Seconds { get; init; }
	/// <summary>The server sent them there: a teleport, a respawn, the way out of a vehicle.</summary>
	public bool Teleported { get; init; }
}

/// <summary>Host: turns the positions received for a player into <see cref="PlayerMove"/>s. Off the engine: tools/tests/PlayerMoveTests.</summary>
internal sealed class PlayerMoves
{
	/// <summary>Updates kept in one frame; past it the last one replaces the one before, so the end of the way is always right.</summary>
	internal const int MostPerFrame = 32;
	/// <summary>Arrived: this close to where the server sent them (8 m, they may have walked on before the update came).</summary>
	const float Near = 8f * 39.37f;

	readonly List<Vector3> _received = new();
	Vector3 _last, _sentTo;
	double _lastAt;
	bool _sent;

	/// <summary>From here on, with nothing received yet.</summary>
	public void Start( Vector3 at, double now )
	{
		_received.Clear();
		(_last, _lastAt, _sent) = (at, now, false);
	}

	/// <summary>The network wrote their position. No plugin runs here: the engine is still reading its messages.</summary>
	public void Receive( Vector3 at )
	{
		if ( (_received.Count > 0 ? _received[^1] : _last).Equals( at ) ) return;   // they only turned
		if ( _received.Count < MostPerFrame ) _received.Add( at );
		else _received[^1] = at;
	}

	/// <summary>The server sent them to <paramref name="to"/>: their own machine moves them there a round trip later.</summary>
	public void Send( Vector3 to ) => (_sentTo, _sent) = (to, true);

	/// <summary>Adds what came in since the last frame to <paramref name="moves"/>. <paramref name="skip"/>: followed, but nobody is told.</summary>
	public void Take( double now, bool skip, List<PlayerMove> moves )
	{
		foreach ( var to in _received )
		{
			var there = _sent && Arrives( _last, to );
			if ( there ) _sent = false;
			if ( !skip ) moves.Add( new PlayerMove { From = _last, To = to, Seconds = (float)(now - _lastAt), Teleported = there } );
			(_last, _lastAt) = (to, now);
		}
		_received.Clear();
	}

	/// <summary>Near the spot, and most of the way there in this one update: a step of a short way is still a step.</summary>
	bool Arrives( Vector3 from, Vector3 to )
	{
		var left = to.Distance( _sentTo );
		return left <= Near && left * 2f <= from.Distance( _sentTo );
	}
}
