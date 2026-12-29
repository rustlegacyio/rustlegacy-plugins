namespace RustLegacy;

/// <summary>The picture of a plugin in the world (<see cref="RustPlugin.SpawnPoster"/>), on a <see cref="PluginProp"/> without a model: a decal that each
/// machine draws on what is there, once its player is near enough. It follows what it is on, and goes with it.</summary>
public sealed class PosterProp : Component
{
	/// <summary>Its <see cref="PluginPoster"/> in JSON.</summary>
	[Sync( SyncFlags.FromHost )] public string Picture { get; set; } = "";
	/// <summary>What it is on (object id), and where in that object's axes; empty: the ground, a rock, a house of the map.</summary>
	[Sync( SyncFlags.FromHost )] public string On { get; set; } = "";
	[Sync( SyncFlags.FromHost )] public Vector3 At { get; set; }
	[Sync( SyncFlags.FromHost )] public Rotation Facing { get; set; } = Rotation.Identity;

	/// <summary>Host only, never sent: the SteamID of who put it there, for moderation.</summary>
	internal string Author { get; set; } = "";
	internal float Width { get; set; } = 1f;
	internal TimeSince Age { get; private set; }
	/// <summary>Host: seconds it stays; 0: until the plugins restart.</summary>
	internal float Lasts { get; set; }

	PluginPoster _look;
	string _seen = "";
	bool _asked;
	RealTimeSince _sinceFailed = 100f;
	Decal _decal;

	protected override void OnAwake() => Age = 0;

	/// <summary>Host, before it is sent.</summary>
	internal void Stick( GameObject on )
	{
		// a thing of the map is not on the network: it does not move
		if ( !on.IsValid() || (!on.Network.Active && on.GetComponent<DeployableObject>() is not { Told: true }) ) return;
		On = on.Id.ToString();
		// without its scale: a decal has its own size
		At = on.WorldRotation.Inverse * (WorldPosition - on.WorldPosition);
		Facing = on.WorldRotation.Inverse * WorldRotation;
	}

	protected override void OnUpdate()
	{
		// shortcut: on a door it stays with the frame, so it shows while the door is closed; to follow the leaf if someone asks
		if ( Guid.TryParse( On, out var id ) )
		{
			var on = Scene.Directory.FindByGuid( id );
			if ( on.IsValid() ) (WorldPosition, WorldRotation) = (on.WorldPosition + on.WorldRotation * At, on.WorldRotation * Facing);
			else if ( Networking.IsHost ) { GameObject.Destroy(); return; }
		}
		if ( Networking.IsHost && Lasts > 0f && Age > Lasts ) { GameObject.Destroy(); return; }
		if ( !Application.IsDedicatedServer ) Show();
	}

	void Show()
	{
		if ( Picture != _seen )
		{
			_seen = Picture;
			_asked = false;
			_sinceFailed = 100f;
			_decal?.Destroy();
			_decal = null;
			try { _look = Json.Deserialize<PluginPoster>( Picture )?.Bounded(); }
			catch ( Exception ) { _look = null; }
		}
		if ( _look is null || !Scene.Camera.IsValid() ) return;
		var near = !Rooms.Hidden( GameObject ) && Scene.Camera.WorldPosition.Distance( WorldPosition ) < _look.Meters.MeterToInch();
		// a picture that did not come: PluginPictures only downloads it again after 60 s
		if ( near && !_asked && _sinceFailed > 61f )
		{
			_asked = true;
			Draw( _seen, _look );
		}
		if ( _decal.IsValid() && _decal.Enabled != near ) _decal.Enabled = near;
	}

	async void Draw( string picture, PluginPoster look )
	{
		var texture = await PluginPictures.Load( look.Image );
		if ( !this.IsValid() || picture != _seen ) return;
		if ( texture is null )
		{
			_sinceFailed = 0;
			_asked = false;
			return;
		}
		var (width, height) = look.SizeFor( texture.Width, texture.Height );
		_decal = AddComponent<Decal>();
		_decal.Flags |= ComponentFlags.NotNetworked;
		_decal.Decals = new List<DecalDefinition> { new() { ColorTexture = texture, Width = width.MeterToInch(), Height = height.MeterToInch() } };
		// a big one crosses the planks and pillars of a wall; 20 at least (half goes each way): the planks of a wood wall stand up
		// to 9 in behind the collider the spot was traced on. The far face of a thin door stays clean: the decal skips faces turned away
		// a placed object's box is far from its planks: 18 in on a Wood Barricade, where the picture stayed in the air (21/12)
		var placed = Guid.TryParse( On, out var id ) && Scene.Directory.FindByGuid( id )?.GetComponent<DeployableObject>() is not null;
		_decal.Depth = placed ? 60f : Math.Clamp( MathF.Max( width, height ).MeterToInch() * 0.15f, 20f, 40f );
		_decal.Rotation = 0f;   // the component's default spins it at random
		_decal.ColorTint = (Color.TryParse( look.Color ?? "", out var color ) ? color : Color.White).WithAlpha( look.Opacity );
	}
}
