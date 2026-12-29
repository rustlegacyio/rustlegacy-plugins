namespace RustLegacy;

/// <summary>
/// Host: the small scenes of <see cref="PluginRoom.Dress"/> (barrels on a pallet, a workshop, a camp), put against the walls of a place, outdoors and in
/// its buildings. A scene is a line of pieces: "pallet 1.1 0; barrelred 0.7 0.4 30 0.19". For each: the model, meters away from the wall, meters along
/// it, the yaw (0: its back to the wall) and how high it sits on the piece before it.
/// </summary>
static class RoomDressing
{
	const float M = 39.37f;
	/// <summary>Meters between two scenes: people walk between them.</summary>
	const float Apart = 5f;

	record struct Piece( string Model, float Out, float Along, float Yaw, float Up );

	static List<Piece> Parse( string scene )
	{
		var pieces = new List<Piece>();
		foreach ( var part in (scene ?? "").Split( ';' ) )
		{
			var words = part.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
			if ( words.Length == 0 ) continue;
			float Number( int i ) => i < words.Length ? words[i].ToFloat() : 0f;
			pieces.Add( new( words[0].Contains( '/' ) ? words[0] : $"models/legacy/{words[0]}/{words[0]}.vmdl", Number( 1 ), Number( 2 ), Number( 3 ), Number( 4 ) ) );
		}
		return pieces;
	}

	public static List<GameObject> Spawn( PluginRoom room, Scene scene, Vector3 center, float meters, List<string> scenes, int props )
	{
		var put = new List<GameObject>();
		var all = (scenes ?? new()).Select( Parse ).Where( s => s.Count > 0 ).ToList();
		var anchors = new List<Vector3>();
		var bag = new List<List<Piece>>();
		for ( var i = 0; i < props * 8 && put.Count < props && all.Count > 0; i++ )
		{
			var at = center + Rotation.FromYaw( Game.Random.Float( 0f, 360f ) ).Forward * MathF.Sqrt( Game.Random.Float( 0f, 1f ) ) * meters * M;
			if ( OpenGround.Land( scene, at.x, at.y ) is not { } land || Floor( land, 2.2f ) is not { } floor || !Waters.IsDry( scene, floor, 20f, room.Id ) || InRock( floor ) ) continue;
			var turn = Rotation.FromYaw( Game.Random.Float( 0f, 360f ) );
			var wall = Wall( floor );
			if ( wall is { } w ) (floor, turn) = (w.Foot, w.Turn);
			if ( anchors.Any( a => a.Distance( floor ) < Apart * M ) ) continue;
			// not in a corridor
			if ( wall is not null && Ray( floor + turn.Forward * 4f + Vector3.Up * 0.8f * M, turn.Forward * 2.8f * M ).Hit ) continue;
			// each scene once before one comes back
			if ( bag.Count == 0 ) bag.AddRange( all.OrderBy( _ => Game.Random.Float( 0f, 1f ) ) );
			var first = put.Count;
			var based = false;
			foreach ( var piece in bag[^1] )
			{
				var spot = floor + turn.Forward * piece.Out * M + turn.Left * piece.Along * M;
				var yaw = turn.Yaw() + piece.Yaw;
				if ( piece.Up > 0f )
				{
					if ( based && Floor( spot, 1f ) is { } under ) put.Add( room.SpawnProp( piece.Model, under + Vector3.Up * piece.Up * M, yaw ) );
					continue;
				}
				var ground = Floor( spot, 1f ) ?? default;
				based = ground != default && Fits( piece.Model, ground, yaw );
				if ( based ) put.Add( room.SpawnProp( piece.Model, ground, yaw ) );
				else if ( put.Count == first ) break;   // not without its first piece
			}
			// even when it did not fit: a scene too big for this place would take all the tries
			bag.RemoveAt( bag.Count - 1 );
			if ( put.Count == first ) continue;
			anchors.Add( floor );
		}
		return put;

		SceneTrace Solid( SceneTrace trace ) => trace.WithoutTags( "player", "hostilebot", "animal", "trigger", "ragdoll", "pluginprop" );
		SceneTraceResult Ray( Vector3 from, Vector3 along ) => Solid( scene.Trace.Ray( from, from + along ) ).RunIn( room.Id );

		// nearly flat, from that many meters above down to one below: a warehouse's floor, or the ground
		Vector3? Floor( Vector3 spot, float from ) =>
			Ray( spot + Vector3.Up * from * M, Vector3.Down * (from + 1f) * M ) is { Hit: true, StartedSolid: false } hit && hit.Normal.z > 0.93f ? hit.HitPosition : null;

		// the rocks are hollow
		bool InRock( Vector3 floor ) => Ray( floor + Vector3.Up * 10f, Vector3.Up * 60f * M ) is { Hit: true } over
			&& (over.GameObject?.GetComponent<ModelRenderer>()?.Model?.ResourcePath ?? "").Contains( "rock", StringComparison.OrdinalIgnoreCase );

		(Vector3 Foot, Rotation Turn)? Wall( Vector3 floor )
		{
			SceneTraceResult? near = null;
			for ( var side = 0; side < 12; side++ )
			{
				var hit = Ray( floor + Vector3.Up * 0.8f * M, Rotation.FromYaw( side * 30f ).Forward * 6f * M );
				if ( hit.Hit && hit.Component is not Terrain && MathF.Abs( hit.Normal.z ) < 0.2f && (near is null || hit.Distance < near.Value.Distance) ) near = hit;
			}
			if ( near is not { } wall ) return null;
			var turn = Rotation.LookAt( wall.Normal.WithZ( 0f ) );
			return Floor( wall.HitPosition + turn.Forward * 0.3f * M, 1f ) is { } foot ? (foot - turn.Forward * 0.3f * M, turn) : null;
		}

		bool Fits( string model, Vector3 foot, float yaw )
		{
			var box = Model.Load( model )?.Bounds ?? default;
			// off the ground: a gentle slope never touches it
			var body = new BBox( new Vector3( box.Mins.x * 0.9f, box.Mins.y * 0.9f, 8f ), new Vector3( box.Maxs.x * 0.9f, box.Maxs.y * 0.9f, MathF.Max( 12f, box.Maxs.z ) ) );
			return Solid( scene.Trace.Box( body, foot, foot ).Rotated( Rotation.FromYaw( yaw ) ) ).RunIn( room.Id ) is { Hit: false, StartedSolid: false };
		}
	}
}
