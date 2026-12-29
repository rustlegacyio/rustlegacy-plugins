namespace RustLegacy;

/// <summary>
/// A zone of a server plugin (<see cref="RustPlugin.AddZone"/>, <see cref="RustPlugin.AddBoxZone"/>): a cylinder or a box,
/// sizes in meters. The host tells its plugin who enters and leaves (OnZoneEnter, OnZoneExit). Its wall (<see cref="Wall"/>) is
/// drawn by every machine, its pixels fading in as the camera comes near.
/// A solid wall (<see cref="Solid"/>) is no collider: a shell this big would stop the game's traces (bullets, building, bots'
/// sight). The owner's machine holds its own player on their side; the host brings back who crossed anyway (a vehicle, a
/// modified client). Only a teleport or a respawn changes side. Removed when the plugins restart, never saved.
/// </summary>
public sealed class PluginZone : Component, IRoomed
{
	protected override void OnAwake() => Rooms.Track( this );

	const float M = 39.37f;
	/// <summary>The body's half width and a little: where the owner's machine holds them.</summary>
	const float BodyMargin = 20f;
	/// <summary>How far past the wall the host brings a player back: beyond what lag and the owner's own hold leave.</summary>
	const float HostMargin = 1.5f * M;

	/// <summary>The id its plugin gave it.</summary>
	[Sync( SyncFlags.FromHost )] public string ZoneId { get; set; } = "";
	[Sync( SyncFlags.FromHost )] public bool Box { get; set; }
	/// <summary>Cylinder: meters. Can change at any time (a closing circle).</summary>
	[Sync( SyncFlags.FromHost )] public float Radius { get; set; } = 10f;
	/// <summary>Box: meters along its yaw.</summary>
	[Sync( SyncFlags.FromHost )] public float Length { get; set; } = 20f;
	/// <summary>Box: meters across its yaw.</summary>
	[Sync( SyncFlags.FromHost )] public float Width { get; set; } = 20f;
	/// <summary>Meters above and below its centre (the island is not flat).</summary>
	[Sync( SyncFlags.FromHost )] public float Height { get; set; } = 50f;
	/// <summary>Color of its wall, "#rrggbb", or "#rrggbbaa" for a fainter one; empty: none drawn.</summary>
	[Sync( SyncFlags.FromHost )] public string Wall { get; set; } = "";
	/// <summary>Meters from which the wall starts to show.</summary>
	[Sync( SyncFlags.FromHost )] public float WallDistance { get; set; } = 15f;
	/// <summary>"stripes", or "grid": thin glowing threads, see-through.</summary>
	[Sync( SyncFlags.FromHost )] public string WallStyle { get; set; } = "stripes";
	/// <summary>Meters per second its stripes scroll; how fast the threads of a grid sway.</summary>
	[Sync( SyncFlags.FromHost )] public float WallSpeed { get; set; } = 0.6f;
	/// <summary>Color of the toxic gas outside the zone, "#rrggbb", up to <see cref="Height"/>: about 4 m of sight in it; empty: none.</summary>
	[Sync( SyncFlags.FromHost )] public string Gas { get; set; } = "";
	/// <summary>Meters of gas past the outline; 0: the whole island.</summary>
	[Sync( SyncFlags.FromHost )] public float GasDepth { get; set; }
	internal bool HasGas => Color.TryParse( Gas ?? "", out _ );
	/// <summary>Color of its outline on the minimaps and the G map, "#rrggbb"; empty: its wall's, else its gas's, else none, and nothing on the G map.
	/// Alone, it only draws a circle there.</summary>
	[Sync( SyncFlags.FromHost )] public string MapColor { get; set; } = "";
	/// <summary>No radiation reaches the players inside (a fight in a rad town).</summary>
	[Sync( SyncFlags.FromHost )] public bool NoRadiation { get; set; }
	/// <summary>Nobody is cold inside, whatever the hour and the weather (<see cref="RustPlayer.Temperature"/>).</summary>
	[Sync( SyncFlags.FromHost )] public bool NoCold { get; set; }
	/// <summary>Host: nobody in it is hurt by someone else (player, bot, animal), nor hurts anybody; what is built in it takes no damage. A
	/// plugin's CanTakeDamage or CanDamageBuilding that answers goes first.</summary>
	public bool NoDamage { get; set; }
	/// <summary>Host: only admins build or place things in it.</summary>
	public bool NoBuild { get; set; }
	/// <summary>Host: no animal, zombie or mutant appears in it.</summary>
	public bool NoMobs { get; set; }
	/// <summary>"in": who is inside stays in; "out": who is outside stays out; "both"; empty: everyone walks through.</summary>
	[Sync( SyncFlags.FromHost )] public string Solid { get; set; } = "";
	/// <summary>SteamIDs the solid wall lets through (<see cref="Allow"/>).</summary>
	[Sync( SyncFlags.FromHost )] public NetList<string> Passes { get; set; } = new();
	/// <summary>Host: the plugin it belongs to.</summary>
	public string Plugin { get; set; }

	float A => MathF.Max( 0.1f, Box ? Length * 0.5f : Radius ) * M;
	float B => MathF.Max( 0.1f, Box ? Width * 0.5f : Radius ) * M;

	/// <summary>Whether a point of the world is in the zone, its height included.</summary>
	public bool Contains( Vector3 position ) => MathF.Abs( position.z - WorldPosition.z ) <= Height * M && Within( position );

	/// <summary>Host: the living players in the zone now.</summary>
	public List<RustPlayer> Players => Scene.GetAllComponents<RustPlayer>().Where( p => !p.IsDead && Contains( p.WorldPosition ) && Counts( p ) ).ToList();

	/// <summary>In its room, to play: its wall, its hooks and its list leave out who only watches, and a hidden admin (a plugin's count or
	/// "entered" line gave away who they followed, 21/12).</summary>
	bool Counts( RustPlayer player ) => !player.Watching && !player.RoomGuest && !player.HideBody && !Rooms.Apart( GameObject, player.GameObject );

	/// <summary>The nearest point in it, for a watcher's free flight (<see cref="PluginRoom.WatchFly"/>).</summary>
	internal Vector3 KeepIn( Vector3 position )
	{
		var kept = Keep( position, true, BodyMargin );
		return kept.WithZ( Math.Clamp( kept.z, WorldPosition.z - Height * M, WorldPosition.z + Height * M ) );
	}

	/// <summary>Host: lets a player walk through the solid wall, or not any more.</summary>
	public void Allow( RustPlayer player, bool allowed = true )
	{
		if ( !player.IsValid() || Passes.Contains( player.SteamId ) == allowed ) return;
		if ( allowed ) Passes.Add( player.SteamId ); else Passes.Remove( player.SteamId );
	}

	float _shrinkTo, _shrinkSpeed;

	/// <summary>Host: a round zone closes (or opens) to <paramref name="radius"/> meters, evenly, in that many seconds.</summary>
	public void Shrink( float radius, float seconds )
	{
		_shrinkTo = MathF.Max( 0f, radius );
		_shrinkSpeed = MathF.Abs( Radius - _shrinkTo ) / MathF.Max( 0.01f, seconds );
	}

	Vector3 Local( Vector3 position ) => (position - WorldPosition) * Rotation.FromYaw( -WorldRotation.Yaw() );

	/// <summary>Inside its outline seen from above: the solid wall has no top.</summary>
	bool Within( Vector3 position )
	{
		var at = Local( position );
		return ZoneRules.Inside( at.x, at.y, Box, A, B );
	}

	Vector3 Keep( Vector3 position, bool inside, float margin )
	{
		var at = Local( position );
		var (x, y) = ZoneRules.Keep( at.x, at.y, inside, Box, A, B, margin );
		return x == at.x && y == at.y ? position : WorldPosition + new Vector3( x, y, at.z ) * Rotation.FromYaw( WorldRotation.Yaw() );
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost && HostPace.Due && _shrinkSpeed > 0f )
		{
			Radius = Radius.Approach( _shrinkTo, _shrinkSpeed * HostPace.Delta );
			if ( Radius == _shrinkTo ) _shrinkSpeed = 0f;
		}
		HoldLocalPlayer();
		if ( !Networking.IsHost || _sinceWatch < 0.1f ) return;
		_sinceWatch = 0;
		WatchPlayers();
	}

	// ------------------------------------------------------------------ the owner's machine

	bool _localKnown, _localInside;
	Vector3 _localLast;

	void HoldLocalPlayer()
	{
		var player = RustPlayer.Local;
		if ( string.IsNullOrEmpty( Solid ) || !player.IsValid() || !Counts( player ) || player.IsDead || player.IsFlying || player.Seated || player.Parachuting
			|| player.DrivingVehicle.IsValid() || Passes.Contains( player.SteamId ) ) { _localKnown = false; return; }
		var position = player.WorldPosition;
		// a first look or a jump no legs make in one step: a teleport, the new side is theirs
		// (they are held a margin away from the wall: landing clear of it on the other side takes at least two)
		if ( !_localKnown || position.Distance( _localLast ) > 2f * BodyMargin ) _localInside = Within( position );
		else if ( !ZoneRules.Holds( Solid, _localInside ) ) _localInside = Within( position );
		else
		{
			var kept = Keep( position, _localInside, BodyMargin );
			if ( kept != position )
			{
				var back = (kept - position).WithZ( 0f ).Normal;
				player.WorldPosition = position = kept;
				if ( player.Controller?.Body is { } body && body.IsValid() )
				{
					var into = body.Velocity.Dot( back );
					if ( into < 0f ) body.Velocity -= back * into;
				}
			}
		}
		_localKnown = true;
		_localLast = position;
	}

	// ------------------------------------------------------------------ host

	sealed class Seen
	{
		/// <summary>In the zone, for the plugin's hooks.</summary>
		public bool In;
		/// <summary>Side of the outline they belong to, and where they last were on it.</summary>
		public bool Side;
		public Vector3 Last;
		public int Moves = -1;
		/// <summary>After a teleport, until their machine has moved them: any side is theirs.</summary>
		public TimeUntil Settled;
		/// <summary>Brought back by this zone: the same wait, on the side they belong to.</summary>
		public TimeUntil Returned;
	}
	readonly Dictionary<RustPlayer, Seen> _seen = new();
	TimeSince _sinceWatch;

	void WatchPlayers()
	{
		foreach ( var gone in _seen.Keys.Where( p => !p.IsValid() ).ToList() ) _seen.Remove( gone );
		foreach ( var player in Scene.GetAllComponents<RustPlayer>().ToList() )
		{
			if ( !IsValid || GameObject.IsDestroyed ) return;   // a hook removed the zone: Destroy is deferred, IsValid stays true until the next frame
			if ( !_seen.TryGetValue( player, out var seen ) ) _seen[player] = seen = new Seen();
			var position = player.WorldPosition;
			var here = Counts( player );
			if ( here ) HoldSide( player, seen, position );
			else seen.Moves = -1;   // any side is theirs when they are back
			var inZone = here && !player.IsDead && Contains( position );
			if ( inZone == seen.In ) continue;
			seen.In = inZone;
			PluginHost.ZoneCrossed( Plugin, player, this, inZone );
		}
	}

	void HoldSide( RustPlayer player, Seen seen, Vector3 position )
	{
		if ( seen.Moves != player.HostMoves )
		{
			seen.Moves = player.HostMoves;
			seen.Settled = 2f;
			seen.Returned = 0f;
		}
		if ( !seen.Returned ) return;
		var free = !seen.Settled || player.IsDead || player.IsFlying || player.Parachuting || Passes.Contains( player.SteamId ) || !ZoneRules.Holds( Solid, seen.Side );
		if ( free || Within( position ) == seen.Side )
		{
			seen.Side = Within( position );
			seen.Last = position;
			return;
		}
		if ( Keep( position, seen.Side, 0f ).Distance( position ) < HostMargin ) return;
		player.Teleport( seen.Last );
		// a moving wall went past that spot too: like any teleport, the side they end up on is theirs, or they would be sent back there for ever
		if ( Within( seen.Last ) != seen.Side ) return;
		seen.Moves = player.HostMoves;
		seen.Returned = 2f;
	}

	// ------------------------------------------------------------------ the wall

	static Model _cylinder, _box;
	static Material _material;
	GameObject _wall;
	ModelRenderer _renderer;

	protected override void OnPreRender()
	{
		if ( HasGas && Scene.Camera is { } camera && camera.IsValid() && !camera.Components.Get<ZoneGas>().IsValid() ) camera.Components.Create<ZoneGas>();
		if ( !Color.TryParse( Wall ?? "", out var color ) )
		{
			if ( _wall.IsValid() ) _wall.Destroy();
			return;
		}
		if ( !_wall.IsValid() )
		{
			_wall = new GameObject( GameObject, true, "wall" );
			_wall.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
			_renderer = _wall.AddComponent<ModelRenderer>();
			_renderer.RenderType = ModelRenderer.ShadowRenderType.Off;
		}
		_renderer.Model = Box ? _box ??= Shell( true ) : _cylinder ??= Shell( false );
		_wall.LocalScale = new Vector3( A, B, MathF.Max( 0.1f, Height ) * M );
		if ( _renderer.SceneObject is not { } drawn ) return;
		drawn.Attributes.Set( "WallColor", new Vector4( color.r, color.g, color.b, color.a ) );
		drawn.Attributes.Set( "WallDistance", MathF.Max( 1f, WallDistance ) * M );
		drawn.Attributes.Set( "WallSpeed", WallSpeed );
		drawn.Attributes.Set( "WallGrid", WallStyle == "grid" ? 1f : 0f );
		// meters round the outline: u runs 0 to 1 along it
		drawn.Attributes.Set( "WallLength", Box ? 2f * (Length + Width) : 2f * MathF.PI * Radius );
	}

	/// <summary>An open shell of radius (or half size) 1 and half height 1, scaled to the zone.</summary>
	static Model Shell( bool box )
	{
		_material ??= Material.Load( "materials/zone/zone_wall.vmat" );   // made in code, the engine filed it with the opaque: the sky covered it
		var corners = new List<Vector2>();
		if ( box ) corners.AddRange( new Vector2[] { new( 1, 1 ), new( -1, 1 ), new( -1, -1 ), new( 1, -1 ), new( 1, 1 ) } );
		else for ( var i = 0; i <= 128; i++ ) corners.Add( new Vector2( MathF.Cos( i * MathF.PI / 64f ), MathF.Sin( i * MathF.PI / 64f ) ) );
		var vertices = new List<Vertex>();
		var indices = new List<int>();
		for ( var i = 0; i < corners.Count; i++ )
		{
			var u = i / (float)(corners.Count - 1);
			foreach ( var z in new[] { -1f, 1f } )
				vertices.Add( new Vertex( new Vector3( corners[i].x, corners[i].y, z ), new Vector3( corners[i].x, corners[i].y, 0f ).Normal, Vector3.Up, new Vector4( u, z, 0f, 0f ) ) );
			if ( i == 0 ) continue;
			var v = i * 2;
			indices.AddRange( new[] { v - 2, v, v - 1, v - 1, v, v + 1 } );
		}
		var mesh = new Mesh( _material );
		mesh.CreateVertexBuffer( vertices.Count, vertices );
		mesh.CreateIndexBuffer( indices.Count, indices );
		mesh.Bounds = BBox.FromPositionAndSize( Vector3.Zero, 2f );
		return Model.Builder.AddMesh( mesh ).Create();
	}
}
