namespace RustLegacy;

/// <summary>
/// An object placed by a plugin (<see cref="RustPlugin.SpawnProp"/>): the host only networks its asset; each machine creates
/// the model and the collision itself (not networked) as soon as the package is mounted there, otherwise a client who came before
/// the end of the download would keep the error model. Removed when its plugin stops; never saved with the world.
/// Also a text in the world (no asset), an action at E, a color, a size, a smooth move and an attachment to a player, all
/// played by each machine from a few synced values.
/// </summary>
public sealed class PluginProp : Component, IRoomed
{
	protected override void OnAwake() => Rooms.Track( this );

	/// <summary>Package ("facepunch.present_box"), path of a model ("models/... .vmdl") or mount://; empty: a text alone.</summary>
	[Sync( SyncFlags.FromHost )] public string Asset { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Solid { get; set; } = true;
	/// <summary>A plugin's light on this prop (<see cref="RustPlugin.SetLight"/>), "#rrggbb"; empty: none.</summary>
	[Sync( SyncFlags.FromHost )] public string LightColor { get; set; }
	[Sync( SyncFlags.FromHost )] public float LightRadius { get; set; }
	[Sync( SyncFlags.FromHost )] public float LightStrength { get; set; } = 1f;
	/// <summary>Width in meters of the fire it burns with (<see cref="RustPlugin.SetPropFire"/>); 0: none.</summary>
	[Sync( SyncFlags.FromHost )] public float Fire { get; set; }
	/// <summary>How loud its fire is, 0 to 1.</summary>
	[Sync( SyncFlags.FromHost )] public float FireVolume { get; set; } = 1f;
	/// <summary>The fire clings to it: flames over its surface and on the ground around, instead of one blaze.</summary>
	[Sync( SyncFlags.FromHost )] public bool Scorching { get; set; }
	/// <summary>Width in meters of the smoke that hangs around it (<see cref="RustPlugin.SetPropSmoke"/>); 0: none.</summary>
	[Sync( SyncFlags.FromHost )] public float Smoke { get; set; }
	/// <summary>Sound that follows it, looped, and how far it is heard (<see cref="RustPlugin.SetPropSound"/>); empty: none.</summary>
	[Sync( SyncFlags.FromHost )] public string Loop { get; set; } = "";
	[Sync( SyncFlags.FromHost )] public float LoopMeters { get; set; } = 40f;
	/// <summary>Its action at E (<see cref="RustPlugin.SetPropUse"/>); empty: none.</summary>
	[Sync( SyncFlags.FromHost )] public string UseLabel { get; set; } = "";
	[Sync( SyncFlags.FromHost )] public string Tint { get; set; } = "#ffffff";
	[Sync( SyncFlags.FromHost )] public float Size { get; set; } = 1f;
	/// <summary>Material over its whole model (<see cref="RustPlugin.SetPropMaterial"/>), a package or a path; empty: the model's own.</summary>
	[Sync( SyncFlags.FromHost )] public string Material { get; set; } = "";
	/// <summary>Under 1, the see-through look of the placement ghosts, in its color (<see cref="RustPlugin.SetPropOpacity"/>).</summary>
	[Sync( SyncFlags.FromHost )] public float Opacity { get; set; } = 1f;
	/// <summary>The text over it, and "#rrggbb lineCm heightMeters seenMeters" (<see cref="RustPlugin.SetPropText"/>).</summary>
	[Sync( SyncFlags.FromHost )] public string Text { get; set; } = "";
	[Sync( SyncFlags.FromHost )] public string TextLook { get; set; } = "";
	/// <summary>Its <see cref="PluginSign"/> in JSON; empty: none.</summary>
	[Sync( SyncFlags.FromHost )] public string Sign { get; set; } = "";
	/// <summary>Its <see cref="PluginBoard"/> in JSON; empty: none.</summary>
	[Sync( SyncFlags.FromHost )] public string Board { get; set; } = "";
	/// <summary>Its <see cref="PluginFloat"/> in JSON; empty: none.</summary>
	[Sync( SyncFlags.FromHost )] public string Float { get; set; } = "";
	/// <summary>The player who carries it (object id), and where.</summary>
	[Sync( SyncFlags.FromHost )] public string Holder { get; set; } = "";
	[Sync( SyncFlags.FromHost )] public string HoldPoint { get; set; } = "back";
	[Sync( SyncFlags.FromHost )] public Vector3 HoldOffset { get; set; }
	/// <summary>Kilograms of a ball (<see cref="RustPlugin.SpawnBall"/>), and how much it bounces, 0 to 1; 0 kg: not a ball.</summary>
	[Sync( SyncFlags.FromHost )] public float Ball { get; set; }
	[Sync( SyncFlags.FromHost )] public float Bounce { get; set; }
	/// <summary>It has health (<see cref="RustPlugin.SetPropHealth"/>), which only the host counts.</summary>
	[Sync( SyncFlags.FromHost )] public bool Breakable { get; set; }
	public float Health { get; set; }
	/// <summary>SteamID of the only player it is there for (<see cref="RustPlugin.SetPropFor"/>); empty: everyone.</summary>
	[Sync( SyncFlags.FromHost )] public string OnlyFor { get; set; } = "";
	bool ForAnother => !string.IsNullOrEmpty( OnlyFor ) && RustPlayer.Local?.SteamId != OnlyFor;
	/// <summary>Its carrier is in another room, where it did not follow, or a hidden admin: it shows again once they are back.</summary>
	bool CarrierAway => !Application.IsDedicatedServer && Guid.TryParse( Holder, out var id ) && Scene.Directory.FindByGuid( id ) is { } go && go.IsValid()
		&& (Rooms.Hidden( go ) || go.GetComponent<RustPlayer>( true ) is { HideBody: true });
	/// <summary>On this machine, this frame: nothing of it is seen or heard.</summary>
	bool _absent;
	/// <summary>Host: its boxes stay, for the action of the only player it is there for, but they stop nobody.</summary>
	bool OpenBoxes => Networking.IsHost && !string.IsNullOrEmpty( OnlyFor );
	/// <summary>Host: the plugin that placed it.</summary>
	public string Plugin { get; set; }

	ModelRenderer _renderer;
	/// <summary>Its model did not load: tried again from time to time only, a failed load is slow and writes warnings.</summary>
	bool _missing;
	/// <summary>Since the last failed load, by asset: one prop tries for all those that share it, or they would all try in the same frame.</summary>
	static readonly Dictionary<string, RealTimeSince> _sinceFailed = new();
	Collider _collider;
	// values, not texts put together: a match or a map has hundreds of props, looked at every frame on every machine
	(string, float, string, float)? _look;
	(string, string, float)? _textSeen;
	TextRenderer _text;
	float _textMeters = 30f;
	/// <summary>On this screen: worn by the one whose eyes it looks through, or by someone nobody sees.</summary>
	bool _wornUnseen;

	(Vector3 From, Rotation Turn, Vector3 To, Rotation ToTurn, float Seconds, float Spin)? _move;
	TimeSince _moving;

	/// <summary>Host: every machine plays the same move (a position networked each tick would stutter).</summary>
	internal void MoveTo( Vector3 position, Rotation rotation, float seconds, float spin )
	{
		if ( Ball > 0f ) return;   // its physics move it
		if ( !float.IsFinite( seconds ) || seconds < 0.05f ) seconds = 0.05f;
		StartMove( WorldPosition, WorldRotation, position, rotation, MathF.Min( seconds, 600f ), float.IsFinite( spin ) ? spin : 0f );
	}

	[Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Reliable )]
	void StartMove( Vector3 from, Rotation turn, Vector3 to, Rotation toTurn, float seconds, float spin )
	{
		_move = (from, turn, to, toTurn, seconds, spin);
		_moving = 0;
	}

	protected override void OnUpdate()
	{
		_absent = ForAnother || CarrierAway;
		if ( !Application.IsDedicatedServer ) { PluginLights.Show( GameObject, _absent ? null : LightColor, LightRadius, LightStrength ); ShowText(); }
		Move();
		ShowModel();
		if ( _renderer.IsValid() && _renderer.SceneObject.IsValid() && _renderer.SceneObject.RenderingEnabled == _absent ) _renderer.SceneObject.RenderingEnabled = !_absent;
		ShowLife();
		ShowFloat();
		TouchSign();
		if ( !Application.IsDedicatedServer ) { ShowSign(); ShowBoard(); }
		if ( Application.IsDedicatedServer ) return;
		if ( _absent || Rooms.Hidden( GameObject ) ) { OnDisabled(); return; }   // not its children: its tags do not reach them
		Burn();
		Hum();
		Haze();
	}

	protected override void OnDisabled()
	{
		PutOut();
		_loop?.Stop( 0.3f );
		_loop = null;
		_haze?.DestroyGameObject();
		_haze = null;
	}

	VolumetricFogVolume _haze;

	/// <summary>Real volumetric smoke, lit by the sun and by the prop's own light; it comes in a second and takes ten to clear.</summary>
	void Haze()
	{
		if ( !_haze.IsValid() )
		{
			if ( Smoke <= 0f ) return;
			var go = new GameObject( true, "PropSmoke" );
			go.NetworkMode = NetworkMode.Never;
			_haze = go.AddComponent<VolumetricFogVolume>();
			_haze.Color = new Color( 0.32f, 0.29f, 0.27f );
			_haze.FalloffExponent = 1.5f;
			_haze.Strength = 0f;
		}
		_haze.WorldPosition = WorldPosition;
		var half = Smoke * 0.5f * 39.37f;
		if ( Smoke > 0f ) _haze.Bounds = new BBox( new Vector3( -half, -half, -half * 0.5f ), new Vector3( half, half, half * 0.9f ) );
		_haze.Strength = _haze.Strength.Approach( Smoke > 0f ? SmokeStrength : 0f, Time.Delta * SmokeStrength * (Smoke > 0f ? 1f : 0.1f) );
		if ( Smoke > 0f || _haze.Strength > 0f ) return;
		_haze.DestroyGameObject();
		_haze = null;
	}

	const float SmokeStrength = 12f;

	SoundHandle _loop;
	(string, float)? _loopKey;

	void Hum()
	{
		var key = (Loop, LoopMeters);
		if ( key != _loopKey )
		{
			_loop?.Stop( 0.3f );
			_loop = null;
			_loopKey = key;
		}
		if ( string.IsNullOrEmpty( Loop ) ) return;
		if ( _loop is null || _loop.IsStopped ) _loop = SoundBank.PlayLegacy( Loop, WorldPosition, 1f, LoopMeters / 20f, LoopMeters, false );
		if ( _loop is not null ) _loop.Position = WorldPosition;
	}

	GameObject _fire;
	float _fireSize;
	bool _clings;
	SoundHandle _fireSound;
	float _fireHeard;

	/// <summary>The fire follows the prop without being its child: it stays upright, and what it left behind outlives the prop.</summary>
	void Burn()
	{
		if ( Fire != _fireSize || Scorching != _clings )
		{
			PutOut();
			_fireSize = Fire;
			_clings = Scorching;
			if ( Fire > 0f ) _fire = Scorching ? FireParticles.CreateScorch( GameObject, Fire ) : FireParticles.CreateBlaze( WorldPosition, Fire );
		}
		if ( !_fire.IsValid() ) return;
		_fire.WorldPosition = WorldPosition;
		if ( FireVolume != _fireHeard )
		{
			// the volume is only read when the sound starts
			_fireSound?.Stop( 0.5f );
			_fireSound = null;
			_fireHeard = FireVolume;
		}
		if ( FireVolume <= 0f ) return;
		if ( _fireSound is null || _fireSound.IsStopped ) _fireSound = SoundBank.PlayLegacy( "blaze_loop", WorldPosition, FireVolume, 1f + Fire * 0.5f, 10f + 8f * Fire, false, Math.Clamp( 1.15f - Fire * 0.04f, 0.7f, 1.1f ) );
		if ( _fireSound is not null ) _fireSound.Position = WorldPosition;
	}

	void PutOut()
	{
		FireParticles.Stop( _fire );
		_fire = null;
		_fireSize = 0f;
		_fireSound?.Stop( 0.5f );
		_fireSound = null;
	}

	Vector3 _stoodAt;

	/// <summary>In place of the player, at their feet. It turns with them only while they move: a barrel that follows the eyes is found at once.</summary>
	void Disguise( GameObject go, RustPlayer player )
	{
		if ( Networking.IsHost && player?.IsDead == true )
		{
			player.Disguised = false;
			GameObject.Destroy();
			return;
		}
		var at = go.WorldPosition;
		if ( at.WithZ( 0f ).Distance( _stoodAt.WithZ( 0f ) ) > 20f * Time.Delta ) WorldRotation = Rotation.FromYaw( HudLook.YawOf( go ) );
		_stoodAt = at;
		WorldPosition = at + WorldRotation * HoldOffset;
		if ( _renderer.IsValid() ) _renderer.Enabled = player is null || (!player.HideBody && !player.IsDead);
		if ( _collider.IsValid() ) _collider.Enabled = false;
	}

	void Move()
	{
		_wornUnseen = false;
		if ( Guid.TryParse( Holder, out var id ) )
		{
			_move = null;
			if ( Scene.Directory.FindByGuid( id ) is not { } go || !go.IsValid() || !go.Components.TryGet<RustPlayer>( out var player ) && !go.Components.TryGet<HostileBot>( out _ ) )
			{
				if ( HoldPoint == "body" && Networking.IsHost ) GameObject.Destroy();   // the disguised player left
				return;
			}
			if ( HoldPoint == "body" ) { Disguise( go, player ); return; }
			var (bone, at) = HoldPoint switch
			{
				"head" => ("RustPlayer_Head1", new Vector3( 0f, 0f, 70f )),
				"hand" => ("RustPlayer_R_Hand", new Vector3( 12f, -10f, 42f )),
				_ => ("RustPlayer_Spine2", new Vector3( -10f, 0f, 48f )),
			};
			var turn = Rotation.FromYaw( HudLook.YawOf( go ) );
			var body = go.Components.GetAll<SkinnedModelRenderer>( FindMode.EnabledInSelfAndDescendants ).FirstOrDefault( r => r.TryGetBoneTransform( bone, out _ ) );
			var point = body.IsValid() && body.TryGetBoneTransform( bone, out var b ) ? b.Position : go.WorldPosition + turn * at;
			if ( HoldPoint == "back" && body.IsValid() ) point += turn.Backward * 7f;
			WorldPosition = point + turn * HoldOffset;
			WorldRotation = turn;
			// nothing in the way of the carrier's own eyes, nor for a hidden admin
			_wornUnseen = player is not null && (player.HideBody || AdminFlyMode.FirstPerson && AdminFlyMode.FollowBody == id || player == RustPlayer.Local && !(Scene.Camera.IsValid() && Scene.Camera.WorldPosition.Distance( go.WorldPosition + Vector3.Up * 64f ) > 40f));
			if ( _renderer.IsValid() ) _renderer.Enabled = !_wornUnseen;
			if ( _collider.IsValid() ) _collider.Enabled = false;
			return;
		}
		// the bullets of the others go through it, on the host's check too. Its renderer stays on, not drawn: the host reads its bounds
		// but a ball keeps its collision on the host, which simulates it: without it, it falls through the ground
		var another = ForAnother && (Ball <= 0f || !Networking.IsHost);
		if ( _collider.IsValid() && _collider.Enabled == another ) _collider.Enabled = !another;
		if ( _renderer.IsValid() && !_renderer.Enabled ) _renderer.Enabled = true;
		if ( _move is not { } m ) return;
		var t = Math.Clamp( _moving / m.Seconds, 0f, 1f );
		WorldPosition = Vector3.Lerp( m.From, m.To, t );
		WorldRotation = Rotation.Slerp( m.Turn, m.ToTurn, t ) * Rotation.FromPitch( m.Spin * m.Seconds * (1f - t) );
		if ( t >= 1f ) _move = null;
	}

	/// <summary>The object of the renderer that carries the ghost's color: a new one starts without it.</summary>
	SceneObject _ghosted;

	internal void ShowModel()
	{
		if ( string.IsNullOrEmpty( Asset ) ) return;
		if ( !_renderer.IsValid() )
		{
			if ( _sinceFailed.TryGetValue( Asset, out var since ) && since < 5f ) return;
			if ( PluginContent.Path( Asset ) is not { } path ) return;
			var model = Model.Load( path );
			if ( model is null || model.IsError )
			{
				if ( !_missing ) Log.Warning( $"[Plugins] model not loaded: {Asset}" );
				_missing = true;
				_sinceFailed[Asset] = 0f;
				return;
			}
			_renderer = AddComponent<ModelRenderer>();
			_renderer.Flags |= ComponentFlags.NotNetworked;
			_renderer.Model = model;
			if ( Solid && Ball <= 0f ) RainExposure.MarkWettable( GameObject );   // a deck, a counter: wet in the rain, white in the snow
			// a mount:// game is only on some PCs: a collision there would differ from machine to machine (and the host may lack it)
			if ( Solid && !PluginMounts.IsMount( Asset ) )
			{
				if ( Ball > 0f )
				{
					var round = AddComponent<SphereCollider>();
					round.Center = model.Bounds.Center;
					round.Radius = _radius = MathF.Max( model.Bounds.Extents.x, MathF.Max( model.Bounds.Extents.y, model.Bounds.Extents.z ) );
					round.Elasticity = Bounce;
					_collider = round;
					// the host's own copy of a car or of a player pushes it. On the other machines it is a wall that nothing moves: a driver goes
					// through it, then sees it leave
					if ( IsProxy ) Tags.Add( CarKnock.Tag );
				}
				// solid as drawn (a ramp is a slope, not a block); a package's model may have no shape of its own: a box around it
				else if ( model.Physics?.Parts.Count > 0 )
				{
					var hull = AddComponent<ModelCollider>();
					hull.Model = model;
					_collider = hull;
				}
				else
				{
					var box = AddComponent<BoxCollider>();
					box.Scale = model.Bounds.Size;
					box.Center = model.Bounds.Center;
					_collider = box;
				}
				_collider.Flags |= ComponentFlags.NotNetworked;
			}
		}
		var look = (Tint, Size, Material, Opacity);
		if ( look == _look && !(Opacity < 1f && _renderer.SceneObject != _ghosted) ) return;
		var color = Color.TryParse( Tint ?? "", out var c ) ? c : Color.White;
		var ghost = Opacity < 1f;
		var over = ghost ? BuildingPlacer.GhostDeployable : null;
		var waits = false;
		if ( !ghost && !string.IsNullOrEmpty( Material ) )
		{
			// asked on a dedicated server too: the clients take the revision of the package that it mounts
			if ( PluginContent.Path( Material ) is not { } path ) (waits, over) = (!PluginContent.IsAbsent( Material ), _renderer.MaterialOverride);
			else if ( !Application.IsDedicatedServer ) over = Sandbox.Material.Load( path );
		}
		_look = waits ? null : look;
		if ( _renderer.MaterialOverride != over ) _renderer.MaterialOverride = over;
		_renderer.RenderType = ghost ? ModelRenderer.ShadowRenderType.Off : ModelRenderer.ShadowRenderType.On;
		_renderer.Tint = ghost ? color.WithAlpha( Opacity ) : color;
		_ghosted = _renderer.SceneObject;
		if ( ghost ) _ghosted?.Attributes.Set( "GhostColor", new Vector4( color.r, color.g, color.b, Opacity ) );
		LocalScale = Size > 0f ? Size : 1f;
	}

	PluginPropLife _life;

	/// <summary>On every machine, not only the host's: a shooter's own machine reports a hit only on what can take one.</summary>
	void ShowLife()
	{
		if ( (Breakable || Ball > 0f) == _life.IsValid() ) return;
		if ( _life.IsValid() ) { _life.Destroy(); return; }
		_life = AddComponent<PluginPropLife>();
		_life.Flags |= ComponentFlags.NotNetworked;
	}

	/// <summary>Host: a shot, a blow or a blast.</summary>
	internal void Hurt( DamageInfo info )
	{
		var amount = Protection.Apply( info.Amount, 0f );   // no armor; drops a NaN or negative amount
		if ( Ball > 0f && Body is { MotionEnabled: true } body )
		{
			var way = info.Line is { } line ? line.To - line.From : BallCenter - info.Position;
			body.Sleeping = false;
			body.Velocity += way.Normal * PluginBallRules.HitSpeed( amount, Ball ).MeterToInch();
		}
		if ( Health <= 0f ) return;
		Health -= amount;
		PluginHost.PropDamaged( this, info );
		if ( Health <= 0f && GameObject.IsValid() ) GameObject.Destroy();
	}

	Rigidbody Body => _body.IsValid() ? _body : _body = GetComponent<Rigidbody>();
	Rigidbody _body;
	/// <summary>Of the model, and of the ball in the world.</summary>
	float _radius;
	float BallRadius => _radius * WorldScale.x;
	Vector3 BallCenter => _collider is SphereCollider round && round.IsValid() ? WorldTransform.PointToWorld( round.Center ) : WorldPosition;
	Vector3 _home, _launch;
	bool _through;

	/// <summary>Host, inches per second.</summary>
	internal Vector3 BallVelocity => Body is { MotionEnabled: true } body ? body.Velocity : _launch;

	/// <summary>Host: puts the ball there, at this velocity (inches per second).</summary>
	internal void PlaceBall( Vector3 position, Vector3 velocity )
	{
		if ( Body is not { } body || !position.IsFinite ) return;
		if ( !velocity.IsFinite ) velocity = default;
		WorldPosition = _home = position;
		// not seen flying there
		Transform.ClearInterpolation();
		Network.ClearInterpolation();
		if ( !body.MotionEnabled ) { _launch = velocity; return; }
		body.Sleeping = false;
		body.Velocity = velocity;
		body.AngularVelocity = default;
	}

	/// <summary>The host simulates the ball, the others follow its position. Walls, cars and walking players push it through the engine; a player
	/// stopped against it on their own machine has no speed left here: the way they want to go pushes it.</summary>
	protected override void OnFixedUpdate()
	{
		if ( Ball <= 0f || Body is not { } body ) return;
		if ( IsProxy )
		{
			var fast = body.Velocity.Length > PluginBallRules.ThroughPlayers.MeterToInch();
			if ( fast != _through ) Tags.Set( RoomTags.Walkthrough, _through = fast );
			return;
		}
		if ( _home == default ) _home = WorldPosition;
		// without its collision yet (a package on its way), it would fall through the ground
		var free = _collider.IsValid() && string.IsNullOrEmpty( Holder );
		if ( free != body.MotionEnabled )
		{
			body.MotionEnabled = free;
			if ( free ) (body.Velocity, _launch) = (_launch, default);
		}
		if ( !free ) return;
		if ( WorldPosition.z < -20000f ) { PlaceBall( _home, default ); return; }   // through a hole or off the map
		var center = BallCenter;
		var reach = BallRadius + 16f + 8f;   // a player's body, and a little before they touch
		foreach ( var player in Rooms.All<RustPlayer>( Scene, GameObject ) )
		{
			if ( !string.IsNullOrEmpty( OnlyFor ) && player.SteamId != OnlyFor ) continue;   // the others walk through it
			var way = center - player.WorldPosition;
			if ( way.z < 0f || way.z > 72f + BallRadius || way.WithZ( 0f ).Length > reach ) continue;
			if ( player.IsDead || player.Seated || player.NoBody || player.Ghost || player.HideBody || !player.Controller.IsValid() ) continue;
			var normal = way.WithZ( 0f ).Normal;
			var push = PluginBallRules.Nudge( Vector3.Dot( body.Velocity, normal ), Vector3.Dot( player.Controller.WishVelocity, normal ) );
			if ( push <= 0f ) continue;
			body.Sleeping = false;
			body.Velocity += normal * push;
		}
		var limit = PluginBallRules.Limit( body.Velocity.Length.InchToMeter() );
		if ( limit < 1f ) body.Velocity *= limit;
	}

	void ShowText()
	{
		var seen = (Text, TextLook, Size);
		if ( seen != _textSeen )
		{
			_textSeen = seen;
			if ( _text.IsValid() ) _text.GameObject.Destroy();
			_text = null;
			var f = (TextLook ?? "").Split( ' ' );
			if ( string.IsNullOrWhiteSpace( Text ) || f.Length < 4 ) return;
			static float Read( string s ) => float.TryParse( s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v ) ? v : 1f;
			_textMeters = Read( f[3] );
			var go = new GameObject( GameObject, true, "Text" );
			go.Flags |= GameObjectFlags.NotNetworked;
			go.LocalPosition = Vector3.Up * Read( f[2] ) * 39.37f / MathF.Max( 0.05f, Size );
			_text = go.AddComponent<TextRenderer>();
			_text.TextScope = new TextRendering.Scope( Text, Color.TryParse( f[0], out var c ) ? c : Color.White, 64f, "RustLegacy Sans", 700 )
			{
				Outline = new TextRendering.Outline { Enabled = true, Color = Color.Black, Size = 8f },
				LineHeight = 1.1f,
			};
			// a line is 64 px tall, drawn Read( f[1] ) centimetres tall
			_text.Scale = Read( f[1] ) / 2.54f / 64f / MathF.Max( 0.05f, Size );
		}
		if ( !_text.IsValid() || !Scene.Camera.IsValid() ) return;
		_text.Enabled = !_absent && !_wornUnseen && !RustPlayer.HiddenByPlayer && Scene.Camera.WorldPosition.Distance( WorldPosition ) < _textMeters * 39.37f;
	}

	PluginFloat _float;
	(string, string, float, string, bool, string, bool)? _floatSeen;
	int _floatVariants;
	GameObject _item;
	Vector3 _itemAt;

	/// <summary>The middle of the floating item and its half height, over the prop's foot, in units; null without one.</summary>
	internal (float Middle, float Half)? FloatSpan => _item.IsValid() ? (_itemAt.z * LocalScale.z, _itemHeight * 0.5f) : null;
	float _itemHeight;

	/// <summary>The item floats over what the prop shows, or 1.1 m above the ground when it shows nothing. Alone with an action at E, a box the
	/// size of the item answers the aim (the host checks it too, dedicated servers included).</summary>
	void ShowFloat()
	{
		var key = (Float, Sign, Size, UseLabel, _renderer.IsValid(), OnlyFor, _absent);
		// a custom item's definition may reach this machine after the prop
		if ( key != _floatSeen || ItemVariants.Revision != _floatVariants )
		{
			(_floatSeen, _floatVariants) = (key, ItemVariants.Revision);
			_signSeen = null;   // it sits over the item
			if ( _item.IsValid() ) _item.Destroy();
			_item = null;
			if ( string.IsNullOrEmpty( Float ) || (!string.IsNullOrEmpty( Asset ) && !_renderer.IsValid()) ) return;
			_float = Json.Deserialize<PluginFloat>( Float );
			_float.Size = float.IsFinite( _float.Size ) ? Math.Clamp( _float.Size, 5f, 500f ) : 50f;
			var def = ItemVariants.Find( _float.Item ) ?? ItemDatabase.Find( _float.Item );
			if ( def is null ) return;
			if ( !string.IsNullOrEmpty( Sign ) ) _sign = Json.Deserialize<PluginSign>( Sign );
			var box = SignBox;
			var size = _float.Size / 2.54f;
			_itemAt = box.Size.z > 0f ? box.Center.WithZ( box.Maxs.z + (1f + size * 0.5f) / LocalScale.z ) : Vector3.Up * 43f / LocalScale.z;
			_itemAt += new Vector3( _float.Forward, -_float.Right, _float.Raise ) * 39.37f / LocalScale.z;
			_item = new GameObject( GameObject, true, "Item" );
			_item.Flags |= GameObjectFlags.NotNetworked;
			_item.LocalPosition = _itemAt;
			_item.WorldScale = 1f;
			if ( string.IsNullOrEmpty( Asset ) && _sign?.Person != true && !string.IsNullOrEmpty( UseLabel ) && (Networking.IsHost || !_absent) )
			{
				var touch = _item.AddComponent<BoxCollider>();
				touch.Scale = MathF.Max( 12f, size * 0.7f );
				touch.IsTrigger = !Solid || OpenBoxes;   // one walks through it
			}
			_itemHeight = Application.IsDedicatedServer || _absent ? size : FloatingItem.Build( _item, def, _float.Style, size );
			// a rifle is long, not tall: down to what it floats over
			if ( box.Size.z > 0f ) _item.LocalPosition = _itemAt -= Vector3.Up * (size - _itemHeight) * 0.5f / LocalScale.z;
		}
		// what is drawn only: the box that answers the aim is on the item itself
		if ( _item.IsValid() ) foreach ( var shown in _item.Children ) shown.Enabled = !_wornUnseen;
		if ( _item.IsValid() && _float.Style == "turn" )
		{
			_item.LocalRotation = Rotation.FromYaw( Time.Now * _float.Speed % 360f );
			_item.LocalPosition = _itemAt + Vector3.Up * MathF.Sin( Time.Now * 1.6f ) * 0.8f;
		}
	}

	GameObject _touch;
	string _touchSeen = "";
	bool _touchOpen;

	/// <summary>A sign with nothing under it and an action at E: a box behind its words answers the aim, on the host too. A model one walks through:
	/// a trigger around it, which stops neither people nor bullets.</summary>
	void TouchSign()
	{
		var through = !Solid && UseLabel != "" && Asset != "" && _renderer.IsValid();
		var key = _absent && !Networking.IsHost ? "" : through ? "through" : Asset == "" && Float == "" && UseLabel != "" ? Sign : "";
		if ( key == _touchSeen && _touchOpen == OpenBoxes ) return;
		_touchSeen = key;
		_touchOpen = OpenBoxes;
		if ( _touch.IsValid() ) _touch.Destroy();
		if ( through )
		{
			_touch = new GameObject( GameObject, true, "Touch" );
			_touch.Flags |= GameObjectFlags.NotNetworked;
			var around = _touch.AddComponent<BoxCollider>();
			around.Center = _renderer.Model.Bounds.Center;
			around.Scale = _renderer.Model.Bounds.Size.ComponentMax( 8f );
			around.IsTrigger = true;
			return;
		}
		if ( string.IsNullOrEmpty( key ) || Json.Deserialize<PluginSign>( key ) is not { Person: false } sign ) return;
		_touch = new GameObject( GameObject, true, "Touch" );
		_touch.Flags |= GameObjectFlags.NotNetworked;
		var tall = sign.Size / 2.54f;
		_touch.LocalPosition = (new Vector3( sign.Forward, -sign.Right, sign.Raise ) * 39.37f + (sign.Place == "front" ? default : Vector3.Up * tall * 0.7f)) / LocalScale.z;
		// the host draws no words: about as wide as they are. Over the point the sign turns to each reader, hence as deep as wide
		var wide = tall * (2f + 0.5f * MathF.Max( (sign.Text ?? "").Length, (sign.Note ?? "").Length * 0.6f ));
		_touch.LocalRotation = Rotation.FromYaw( sign.Yaw );
		var behind = _touch.AddComponent<BoxCollider>();
		behind.IsTrigger = _touchOpen;
		behind.Scale = (sign.Place == "front" ? new Vector3( 3f, wide, tall * 3f ) : new Vector3( wide * 0.6f, wide * 0.6f, tall * 3f )).ComponentMin( 120f ) / LocalScale.z;
	}

	PluginSign _sign;
	(string, string, float, bool, bool)? _signSeen;
	PluginSignPanel _signPanel;

	/// <summary>A preview's own camera (<see cref="PluginPreviewView"/>); null: the player's.</summary>
	internal CameraComponent View { get; set; }
	CameraComponent Eye => View ?? Scene.Camera;

	/// <summary>Where the sign's foot is, in the prop's frame; room under its plate for the halo (90 px of PluginSignPanel.razor.scss).</summary>
	Vector3 _signAt;
	const float HaloRoom = 90f * 2f * 0.05f;

	/// <summary>A world panel's pixel is 0.05 unit and it draws at twice its size: the name is 96 of them tall.</summary>
	float SignScale => _sign.Size / 2.54f / (96f * 0.05f);

	/// <summary>What the sign goes on: the model, or a person standing here.</summary>
	internal BBox SignBox => _renderer.IsValid() ? _renderer.Model.Bounds : _sign?.Person == true ? new BBox( new Vector3( -12f, -12f, 0f ), new Vector3( 12f, 12f, 74f ) ) : default;

	/// <summary>The plate on the screen of a preview, in units: its width, its lowest and highest point over the foot.</summary>
	internal (float Width, float Low, float High)? SignSpan
	{
		get
		{
			if ( !_signPanel.IsValid() || _signPanel.Panel?.Children.FirstOrDefault() is not { } plate ) return null;
			var size = plate.Box.Rect.Size * 0.05f * SignScale;
			var foot = _signAt.z * LocalScale.z;
			return _sign.Place == "front" ? (size.x, foot - size.y * 0.5f, foot + size.y * 0.5f) : (size.x, foot, foot + size.y);
		}
	}

	/// <summary>Just under the sign on its front, or alone, where the use circle goes instead of on the words; null without one.</summary>
	public Vector3? UnderSign => !_signPanel.IsValid() ? null
		: _sign.Place == "front" ? _signPanel.WorldPosition + Vector3.Down * (_sign.Size + 14f) / 2.54f
		: _touch.IsValid() ? WorldTransform.PointToWorld( _signAt ) + Vector3.Down * 4f : null;

	/// <summary>Built once the model is there: the sign sits on its top or its front.</summary>
	void ShowSign()
	{
		var key = (Sign, Float, Size, _renderer.IsValid(), _absent);
		if ( key != _signSeen )
		{
			_signSeen = key;
			if ( _signPanel.IsValid() ) _signPanel.GameObject.Destroy();
			_signPanel = null;
			if ( _absent || string.IsNullOrEmpty( Sign ) || (!string.IsNullOrEmpty( Asset ) && !_renderer.IsValid()) ) return;
			_sign = Json.Deserialize<PluginSign>( Sign );
			var front = _sign.Place == "front";
			var go = new GameObject( GameObject, true, "Sign" );
			go.Flags |= GameObjectFlags.NotNetworked;
			var world = go.AddComponent<WorldPanel>();
			world.PanelSize = new Vector2( 4096f, 1024f );
			world.VerticalAlign = front ? WorldPanel.VAlignment.Center : WorldPanel.VAlignment.Bottom;
			go.WorldScale = SignScale;
			var box = SignBox;
			// a person's thighs: their use circle is at the belt
			var up = _sign.Person ? 0.34f : 0.78f;
			var side = Rotation.FromYaw( _sign.Yaw );
			var outward = side.Forward;
			go.LocalPosition = (front ? box.Center.WithZ( box.Mins.z + box.Size.z * up ) + outward * (MathF.Abs( outward.x ) * box.Extents.x + MathF.Abs( outward.y ) * box.Extents.y + 0.6f)
				: box.Center.WithZ( FloatSpan is { } item && _float.Raise > -0.2f ? (item.Middle + item.Half + 5f) / LocalScale.z : box.Maxs.z + (box.Size.z > 0f ? 5f : 0f) ))
				+ new Vector3( _sign.Forward, -_sign.Right, _sign.Raise ) * 39.37f / LocalScale.z;
			_signAt = go.LocalPosition;
			go.LocalRotation = side;
			_signPanel = go.AddComponent<PluginSignPanel>();
			_signPanel.Sign = _sign;
		}
		if ( !_signPanel.IsValid() || View is not null || !Scene.Camera.IsValid() ) return;
		var meters = Scene.Camera.WorldPosition.Distance( WorldPosition ) / 39.37f;
		var left = 1f - meters / _sign.Meters;
		_signPanel.GameObject.Enabled = left > 0f && !_wornUnseen && !RustPlayer.HideUi;
		// it grows past 5 m, or nobody reads it from across a street: twice its size or 30 cm letters at most
		if ( _sign.Place != "front" ) _signPanel.WorldScale = SignScale * Math.Clamp( meters / 5f, 1f, Math.Clamp( 30f / _sign.Size, 1f, 2f ) );
		_signPanel.Fade( Math.Clamp( left * 5f, 0f, 1f ) );
	}

	string _boardSeen = "";
	PluginBoardPanel _boardPanel;

	/// <summary>Half a centimeter a pixel of the panel's css, at every size: a bigger board holds more, its letters stay as tall and as sharp.</summary>
	void ShowBoard()
	{
		if ( Board != _boardSeen )
		{
			_boardSeen = Board;
			if ( string.IsNullOrEmpty( Board ) ) { if ( _boardPanel.IsValid() ) _boardPanel.GameObject.Destroy(); _boardPanel = null; return; }
			if ( !_boardPanel.IsValid() )
			{
				var go = new GameObject( GameObject, true, "Board" );
				go.Flags |= GameObjectFlags.NotNetworked;
				go.AddComponent<WorldPanel>().VerticalAlign = WorldPanel.VAlignment.Bottom;
				go.WorldScale = 0.5f / 2.54f / (2f * 0.05f);   // as SignScale
				_boardPanel = go.AddComponent<PluginBoardPanel>();
			}
			_boardPanel.Board = Json.Deserialize<PluginBoard>( Board );
			_boardPanel.GetComponent<WorldPanel>( true ).PanelSize = new Vector2( _boardPanel.Board.Width, _boardPanel.Board.Height ) * 200f * 2f;
		}
		if ( !_boardPanel.IsValid() || !Scene.Camera.IsValid() ) return;
		_boardPanel.GameObject.Enabled = !_absent && !_wornUnseen && !RustPlayer.HideUi && !Rooms.Hidden( GameObject ) && Scene.Camera.WorldPosition.Distance( WorldPosition ) < _boardPanel.Board.Meters * 39.37f;
	}

	/// <summary>Parallel to the screen, not turned to the eye: the words stay level at the edges of the view.</summary>
	protected override void OnPreRender() => Face();

	internal void Face()
	{
		if ( !Eye.IsValid() ) return;
		var view = Eye.WorldRotation;
		var facing = Rotation.LookAt( -view.Forward, view.Up );
		if ( _text.IsValid() ) _text.WorldRotation = Rotation.LookAt( view.Forward, view.Up );   // a TextRenderer reads from behind
		if ( !_signPanel.IsValid() || _sign.Place == "front" ) return;
		_signPanel.WorldRotation = facing;
		_signPanel.WorldPosition = WorldTransform.PointToWorld( _signAt ) - view.Up * HaloRoom * _signPanel.WorldScale.z;
	}
}

/// <summary>Makes a prop something a shot, a blow or a blast finds (<see cref="PluginProp.ShowLife"/>). Apart from the prop, so that one that
/// is neither breakable nor a ball stays what it was for them: the decor.</summary>
public sealed class PluginPropLife : Component, IDamageable
{
	public void TakeDamage( DamageInfo info )
	{
		if ( info.FromAnotherRoom( GameObject ) ) return;
		if ( Networking.IsHost ) Components.Get<PluginProp>()?.Hurt( info );
	}
}

/// <summary>A container a plugin opens to one player (<see cref="RustPlugin.OpenBox"/>): a networked object in no place, seen by that
/// player's looting only. The plugin keeps its contents (OnBoxChanged, at every change); it goes away once closed.</summary>
public sealed class PluginBox : ItemContainer
{
	/// <summary>Host.</summary>
	public RustPlayer Viewer { get; private set; }
	string _plugin, _id;
	internal string Plugin => _plugin;
	int _told;
	TimeSince _opened;

	internal static bool Open( RustPlugin plugin, RustPlayer player, string id, string title, int slots, List<WorldSave.SlotData> contents )
	{
		if ( player.GetComponent<PlayerLooting>() is not { } looting ) return false;
		using var scope = player.Scene.Push();
		using var birth = Rooms.BornOf( player.GameObject );
		var go = new GameObject( false, $"{plugin.Name} box" );
		go.WorldPosition = player.WorldPosition;
		var box = go.AddComponent<PluginBox>();
		box.Capacity = slots;
		box.DisplayName = string.IsNullOrWhiteSpace( title ) ? /*lang*/ "Box" : RichChat.Strip( title );
		box.Viewer = player;
		box._plugin = plugin.Name;
		box._id = id ?? "";
		go.Enabled = true;
		go.NetworkSpawn();
		box.EnsureSize();
		foreach ( var s in contents ?? new() ) box.SetSlot( s.Slot, s.ToStack() );
		box._told = box.Revision;
		box._opened = 0;
		looting.OpenPluginBox( go );
		return true;
	}

	/// <summary>Host: the box this player has open, closed: its plugin has been told everything.</summary>
	internal static void CloseFor( RustPlayer player )
	{
		foreach ( var old in player.Scene.GetAllComponents<PluginBox>().Where( b => b.Viewer == player ).ToList() ) old.Close();
	}

	void Tell()
	{
		if ( _told == Revision ) return;
		_told = Revision;
		var contents = Enumerable.Range( 0, Slots.Count ).Where( i => !Get( i ).IsEmpty ).Select( i => WorldSave.SlotData.Of( i, Get( i ) ) ).ToList();
		PluginHost.Owner( _plugin, "OnBoxChanged", p => p.OnBoxChanged( Viewer, _id, contents ) );
	}

	internal void Close()
	{
		Tell();
		GameObject.Destroy();
	}

	protected override void OnUpdate()
	{
		if ( !Networking.IsHost ) return;
		Tell();
		if ( !Viewer.IsValid() || (_opened > 0.5f && Viewer.GetComponent<PlayerLooting>()?.Target != GameObject) ) Close();
	}
}
