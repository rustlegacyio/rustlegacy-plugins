// BaseWorkbench. Needs Rust Legacy 3.2 (HasWorkbench).
using System;
using System.Collections.Generic;
using System.Linq;
using RustLegacy;
using Sandbox;

public class BaseWorkbench : RustPlugin
{
	// pieces that decay or are picked up call no event: they are seen at the next rebuild
	const float RefreshSeconds = 10f;
	const float ChangedSeconds = 1f;

	// one per room (0: the island), shared by everyone in it
	readonly Dictionary<int, BaseWorkbenchLayout> _layouts = new Dictionary<int, BaseWorkbenchLayout>();
	bool _changed;

	public override string Description => "Workbenches serve the rooms linked by doors and the open foundations around them.";

	public override void OnLoaded()
	{
		AddTranslations( "pt", new Dictionary<string, string>
		{
			[Description] = "Bancadas atendem cômodos ligados por portas e fundações em áreas abertas."
		} );
		Every( ChangedSeconds, () =>
		{
			if ( !_changed ) return;
			_changed = false;
			_layouts.Clear();
		} );
	}

	public override void OnBuilt( RustPlayer player, GameObject placed ) => _changed = true;
	public override void OnBuildingDestroyed( GameObject target, RustPlayer attacker, RustLegacy.DamageInfo info ) => _changed = true;
	public override void OnWipe( bool full ) => _layouts.Clear();

	public override bool? HasWorkbench( RustPlayer player )
	{
		if ( player.IsDead || Playing( player ) != "" ) return null;
		int room = Rooms.Of( player.GameObject ) ?? 0;
		if ( !_layouts.TryGetValue( room, out var layout ) || layout.Age > RefreshSeconds )
			_layouts[room] = layout = ReadLayout( player.Scene, room );
		return layout.IsServed( player.WorldPosition );
	}

	BaseWorkbenchLayout ReadLayout( Scene scene, int room )
	{
		var layout = new BaseWorkbenchLayout();
		foreach ( var deployable in Rooms.All<DeployableObject>( scene, room ) )
		{
			if ( deployable.Type == DeployableType.Workbench ) layout.AddBench( deployable );
			else if ( deployable.Type == DeployableType.Door ) layout.AddDoor( deployable );
		}
		if ( !layout.HasBenches ) return layout;
		foreach ( var piece in Rooms.All<StructurePiece>( scene, room ) )
			if ( piece.IsValid() && piece.Definition != null )
				layout.AddStructure( piece.Definition, piece.WorldPosition, piece.WorldRotation, piece.GameObject );
		layout.PlaceBenches();
		return layout;
	}
}

sealed class BaseWorkbenchLayout
{
	readonly BaseWorkbenchSpatial _cells = new BaseWorkbenchSpatial( 200f );
	readonly List<DeployableObject> _benches = new List<DeployableObject>();
	readonly HashSet<BaseWorkbenchCell> _benchCells = new HashSet<BaseWorkbenchCell>();
	readonly BaseWorkbenchSpatial _doors = new BaseWorkbenchSpatial();
	readonly Dictionary<BaseWorkbenchCell, bool> _covered = new Dictionary<BaseWorkbenchCell, bool>();
	readonly Dictionary<BaseWorkbenchCell, bool> _enclosed = new Dictionary<BaseWorkbenchCell, bool>();
	readonly double _readAt = RealTime.NowDouble;
	readonly BaseWorkbenchSpatial _roofs = new BaseWorkbenchSpatial();
	readonly BaseWorkbenchSpatial _edges = new BaseWorkbenchSpatial();
	readonly BaseWorkbenchSpatial _walls = new BaseWorkbenchSpatial();

	public double Age => RealTime.NowDouble - _readAt;
	public bool HasBenches => _benches.Count > 0;
	public void AddBench( DeployableObject bench ) => _benches.Add( bench );
	public void AddDoor( DeployableObject door ) => _doors.Add( door.WorldPosition, door );

	public void PlaceBenches()
	{
		foreach ( var bench in _benches )
			if ( FindCell( bench.WorldPosition ) is { } cell ) _benchCells.Add( cell );
	}

	public void AddStructure( ItemDefinition definition, Vector3 anchor, Rotation rotation, GameObject source )
	{
		switch ( definition.StructureType )
		{
			case StructureType.Foundation:
				float trim = definition.Title == "Wood Foundation" ? 4f : 0f;
				AddFloor( anchor + Vector3.Up * (definition.PlaceModel.Bounds.Maxs.z - trim), rotation, false );
				break;
			case StructureType.Ceiling:
				AddFloor( anchor, rotation, true );
				break;
			case StructureType.Wall:
			case StructureType.WindowWall:
			case StructureType.Doorway:
				_walls.Add( anchor, new BaseWorkbenchWall( anchor, rotation.Forward, definition.StructureType == StructureType.Doorway, source ) );
				break;
		}
	}

	public void AddFloor( Vector3 anchor, Rotation rotation, bool roof )
	{
		if ( roof ) _roofs.Add( anchor, new BaseWorkbenchCell( anchor, rotation, false ) );
		var floor = new BaseWorkbenchCell( roof ? anchor + Vector3.Up * BaseWorkbenchGeometry.StoryHeight : anchor, rotation, !roof );
		_cells.Add( floor.Center, floor );
		foreach ( var edge in floor.Edges ) _edges.Add( edge.Center, edge );
	}

	public bool IsServed( Vector3 feet )
	{
		if ( _benches.Count == 0 ) return false;
		var start = FindCell( feet );
		if ( start != null && _benchCells.Count > 0 )
		{
			if ( !_covered.TryGetValue( start, out var covered ) ) _covered[start] = covered = IsCoveredByLayout( start );
			if ( covered ) return true;
		}
		foreach ( var bench in _benches )
			if ( bench.IsValid() && bench.InZone( feet ) && !IsEnclosed( start ) && !IsEnclosed( FindCell( bench.WorldPosition ) ) ) return true;
		return false;
	}

	bool IsCoveredByLayout( BaseWorkbenchCell start )
	{
		var checkedCells = new HashSet<BaseWorkbenchCell>();
		var linkedRooms = new Queue<BaseWorkbenchCell>();
		linkedRooms.Enqueue( start );
		while ( linkedRooms.Count > 0 )
		{
			var first = linkedRooms.Dequeue();
			if ( !checkedCells.Add( first ) ) continue;

			var room = ReadRoom( first, checkedCells );
			if ( !room.Enclosed )
			{
				if ( first == start ) return HasExposedWorkbench( start );
				continue;
			}
			if ( room.Cells.Any( _benchCells.Contains ) ) return true;
			foreach ( var portal in room.Portals ) linkedRooms.Enqueue( portal );
		}
		return false;
	}

	bool IsEnclosed( BaseWorkbenchCell cell )
	{
		if ( cell == null ) return false;
		if ( !_enclosed.TryGetValue( cell, out var enclosed ) )
			_enclosed[cell] = enclosed = ReadRoom( cell, new HashSet<BaseWorkbenchCell> { cell } ).Enclosed;
		return enclosed;
	}

	BaseWorkbenchRoom ReadRoom( BaseWorkbenchCell first, HashSet<BaseWorkbenchCell> visited )
	{
		var result = new BaseWorkbenchRoom();
		var queue = new Queue<BaseWorkbenchCell>();
		queue.Enqueue( first );
		while ( queue.Count > 0 )
		{
			var cell = queue.Dequeue();
			result.Cells.Add( cell );
			result.Enclosed &= HasRoof( cell );
			foreach ( var edge in cell.Edges )
			{
				var neighbor = Neighbor( edge );
				var wall = WallAt( edge );
				if ( wall != null && !wall.Doorway ) continue;
				if ( wall != null && HasDoor( wall ) )
				{
					if ( neighbor != null ) result.Portals.Add( neighbor );
					continue;
				}
				if ( neighbor == null ) result.Enclosed = false;
				else if ( visited.Add( neighbor ) ) queue.Enqueue( neighbor );
			}
		}
		return result;
	}

	bool HasExposedWorkbench( BaseWorkbenchCell start )
	{
		if ( !start.Foundation ) return false;
		var visited = new HashSet<BaseWorkbenchCell> { start };
		var foundations = new Queue<BaseWorkbenchCell>();
		foundations.Enqueue( start );

		while ( foundations.Count > 0 )
		{
			var cell = foundations.Dequeue();
			if ( _benchCells.Contains( cell ) ) return true;
			foreach ( var edge in cell.Edges )
			{
				var neighbor = Neighbor( edge );
				if ( neighbor == null || !neighbor.Foundation ) continue;
				var wall = WallAt( edge );
				if ( wall != null && (!wall.Doorway || HasDoor( wall )) ) continue;
				if ( visited.Add( neighbor ) ) foundations.Enqueue( neighbor );
			}
		}
		return false;
	}

	BaseWorkbenchCell FindCell( Vector3 position )
	{
		BaseWorkbenchCell best = null;
		foreach ( BaseWorkbenchCell cell in _cells.Near( position ) )
		{
			if ( best != null && cell.Center.z < best.Center.z ) continue;
			if ( cell.Contains( position ) ) best = cell;
		}
		return best;
	}

	BaseWorkbenchCell Neighbor( BaseWorkbenchEdge edge )
	{
		foreach ( BaseWorkbenchEdge other in _edges.Near( edge.Center ) )
			if ( edge.Faces( other ) ) return other.Cell;
		return null;
	}

	BaseWorkbenchWall WallAt( BaseWorkbenchEdge edge )
	{
		foreach ( BaseWorkbenchWall wall in _walls.Near( edge.Center ) )
			if ( wall.Fits( edge ) ) return wall;
		return null;
	}

	bool HasRoof( BaseWorkbenchCell cell )
	{
		foreach ( BaseWorkbenchCell roof in _roofs.Near( cell.Center ) )
		{
			if ( !BaseWorkbenchGeometry.Near( cell.Center, roof.Center ) || cell.Edges.Length != roof.Edges.Length ) continue;
			int matches = 0;
			foreach ( var edge in cell.Edges )
			{
				foreach ( var roofEdge in roof.Edges )
				{
					if ( !edge.Matches( roofEdge ) ) continue;
					matches++;
					break;
				}
			}
			if ( matches == cell.Edges.Length ) return true;
		}
		return false;
	}

	bool HasDoor( BaseWorkbenchWall wall )
	{
		foreach ( DeployableObject door in _doors.Near( wall.Position ) )
		{
			if ( !door.IsValid() ) continue;
			if ( door.Socket == wall.Source ) return true;
			if ( door.Socket != null && door.Socket.Parent == wall.Source ) return true;
			if ( door.Socket == null && BaseWorkbenchGeometry.Near( wall.Position, door.WorldPosition ) ) return true;
		}
		return false;
	}
}

sealed class BaseWorkbenchRoom
{
	public bool Enclosed = true;
	public readonly List<BaseWorkbenchCell> Cells = new List<BaseWorkbenchCell>();
	public readonly HashSet<BaseWorkbenchCell> Portals = new HashSet<BaseWorkbenchCell>();
}

sealed class BaseWorkbenchCell
{
	public readonly Vector3 Center;
	public readonly BaseWorkbenchEdge[] Edges;
	public readonly bool Foundation;

	public BaseWorkbenchCell( Vector3 center, Rotation rotation, bool foundation )
	{
		Center = center;
		Foundation = foundation;
		const float half = BaseWorkbenchGeometry.HalfEdge;
		var corners = new[] { new Vector3( -half, -half, 0 ), new Vector3( half, -half, 0 ), new Vector3( half, half, 0 ), new Vector3( -half, half, 0 ) };
		for ( int i = 0; i < corners.Length; i++ ) corners[i] = center + rotation * corners[i];
		Edges = new BaseWorkbenchEdge[corners.Length];
		for ( int i = 0; i < corners.Length; i++ ) Edges[i] = new BaseWorkbenchEdge( this, corners[i], corners[(i + 1) % corners.Length] );
	}

	public bool Contains( Vector3 position )
	{
		float height = position.z - Center.z;
		if ( height < -BaseWorkbenchGeometry.JoinTolerance || height >= BaseWorkbenchGeometry.StoryHeight - 2f ) return false;
		foreach ( var edge in Edges )
		{
			var line = edge.End - edge.Start;
			var offset = position - edge.Start;
			if ( line.x * offset.y - line.y * offset.x < 0f ) return false;
		}
		return true;
	}
}

sealed class BaseWorkbenchEdge
{
	public readonly BaseWorkbenchCell Cell;
	public readonly Vector3 Start;
	public readonly Vector3 End;
	public readonly Vector3 Center;

	public BaseWorkbenchEdge( BaseWorkbenchCell cell, Vector3 start, Vector3 end )
	{
		Cell = cell;
		Start = start;
		End = end;
		Center = (start + end) * 0.5f;
	}

	// Shared floor edges have reversed winding.
	public bool Faces( BaseWorkbenchEdge other ) => BaseWorkbenchGeometry.Near( Start, other.End ) && BaseWorkbenchGeometry.Near( End, other.Start );

	public bool Matches( BaseWorkbenchEdge other ) => Faces( other ) || BaseWorkbenchGeometry.Near( Start, other.Start ) && BaseWorkbenchGeometry.Near( End, other.End );
}

sealed class BaseWorkbenchWall
{
	public readonly Vector3 Position;
	public readonly Vector3 Direction;
	public readonly bool Doorway;
	public readonly GameObject Source;

	public BaseWorkbenchWall( Vector3 position, Vector3 direction, bool doorway, GameObject source )
	{
		Position = position;
		Direction = direction;
		Doorway = doorway;
		Source = source;
	}

	public bool Fits( BaseWorkbenchEdge edge ) => BaseWorkbenchGeometry.Near( Position, edge.Center )
		&& MathF.Abs( Direction.Dot( (edge.End - edge.Start).Normal ) ) > 0.95f;
}


static class BaseWorkbenchGeometry
{
	public const float HalfEdge = 98.425f;
	public const float StoryHeight = 157.48f;
	public const float JoinTolerance = 10f;

	public static bool Near( Vector3 a, Vector3 b ) => (a - b).LengthSquared <= JoinTolerance * JoinTolerance;
}

sealed class BaseWorkbenchSpatial
{
	readonly Dictionary<long, List<object>> _buckets = new Dictionary<long, List<object>>();

	readonly float _size;

	public BaseWorkbenchSpatial( float size = 32f ) => _size = size;

	int Bucket( float at ) => (int)MathF.Floor( at / _size );
	static long Key( int x, int y ) => ((long)x << 32) | (uint)y;

	public void Add( Vector3 position, object entry )
	{
		var key = Key( Bucket( position.x ), Bucket( position.y ) );
		if ( !_buckets.TryGetValue( key, out var entries ) ) _buckets[key] = entries = new List<object>();
		entries.Add( entry );
	}

	public List<object> Near( Vector3 position )
	{
		var nearby = new List<object>();
		int x = Bucket( position.x );
		int y = Bucket( position.y );
		for ( int dx = -1; dx <= 1; dx++ )
		for ( int dy = -1; dy <= 1; dy++ )
			if ( _buckets.TryGetValue( Key( x + dx, y + dy ), out var entries ) )
				nearby.AddRange( entries );
		return nearby;
	}
}
