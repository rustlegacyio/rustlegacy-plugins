namespace RustLegacy;

/// <summary>Draws the particles a plugin plays (<see cref="RustPlugin.PlayEffect"/>) on each player's machine, a bounded number at once.</summary>
public static class PluginEffects
{
	/// <summary>On one machine, all plugins together; past it the oldest ones go.</summary>
	const int MaxEffects = 32, MaxParticles = 1500;

	/// <summary>Weak: a static must not keep a stopped game's scene in memory.</summary>
	static readonly Queue<(WeakReference<GameObject> Root, int Particles, RealTimeSince Age)> _live = new();

	/// <param name="at">In the world, or from <paramref name="on"/> in its own axes when <paramref name="attached"/>: one this machine does not know
	/// must not show at the center of the map.</param>
	[Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Reliable )]
	internal static void Show( string json, bool attached, GameObject on, Vector3 at, Vector3 way )
	{
		if ( Application.IsDedicatedServer || Game.ActiveScene is null || attached && !on.IsValid() ) return;
		PluginEffect effect;
		try { effect = Json.Deserialize<PluginEffect>( json )?.Bounded(); }
		catch ( Exception ) { return; }
		if ( effect is not null && at.IsFinite && way.IsFinite ) Draw( effect, attached ? on : null, at, way );
	}

	static async void Draw( PluginEffect effect, GameObject on, Vector3 at, Vector3 way )
	{
		var attached = on is not null;
		Sprite picture = null;
		if ( effect.Name == "" && !PluginEffect.Images.ContainsKey( effect.Image ) )
		{
			if ( await PluginPictures.Load( effect.Image ) is not { } texture ) return;
			picture = Sprite.FromTexture( texture );
			if ( Game.ActiveScene is null || attached && !on.IsValid() ) return;   // gone during the download
		}
		var turn = way.IsNearlyZero() ? Upright( effect.Name ) : LegacyEffects.Look( way.Normal );
		if ( attached ) (at, turn) = (on.WorldTransform.PointToWorld( at ), on.WorldRotation * turn);

		if ( effect.Name == "Explosion" )
		{
			Keep( ExplosionParticles.Create( at, way.IsNearlyZero() ? turn : Rotation.LookAt( way ) * Rotation.FromPitch( 90f ) ), 225 );
			CameraShake.Add( at, effect.Scale );
			return;
		}
		var systems = effect.Name != "" ? LegacyEffects.Changed( effect ) : new[] { LegacyEffects.Described( effect, picture, attached ) };
		if ( systems is null ) return;
		Keep( LegacyEffects.Spawn( systems, "Plugin effect", at, turn, on ), systems.Sum( s => s.Max ) );
	}

	/// <summary>The way an effect faces when the plugin gives none: an impact and a new one go up, a death or a smoke stands as the game plays it.</summary>
	static Rotation Upright( string name ) =>
		name == "" || name == "Blood" || name.Contains( "Impact" ) && name != "SupplyImpactSmoke" ? LegacyEffects.Look( Vector3.Up ) : Rotation.Identity;

	static void Keep( GameObject root, int particles )
	{
		if ( !root.IsValid() ) return;
		_live.Enqueue( (new( root ), particles, 0) );
		var alive = _live.Where( e => e.Root.TryGetTarget( out var go ) && go.IsValid() ).ToList();
		_live.Clear();
		foreach ( var e in alive ) _live.Enqueue( e );
		var total = alive.Sum( e => e.Particles );
		while ( _live.Count > 1 && (_live.Count > MaxEffects || total > MaxParticles) )
		{
			var old = _live.Dequeue();
			total -= old.Particles;
			if ( old.Root.TryGetTarget( out var go ) && go.IsValid() ) go.Destroy();
		}
	}

	/// <summary>This machine's player changed room: what was playing around them is not there. Less what came with the change (the host's table can
	/// come after its effects).</summary>
	internal static void Clear()
	{
		foreach ( var e in _live )
			if ( e.Age > 1f && e.Root.TryGetTarget( out var go ) && go.IsValid() ) go.Destroy();
	}
}
