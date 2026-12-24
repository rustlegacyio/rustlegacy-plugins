namespace RustLegacy;

/// <summary>
/// A vehicle a server plugin defines (<see cref="RustPlugin.DefineVehicle"/>): a vehicle of the catalog (the game's "Catamount"
/// or another plugin's) with other values. Zero or empty: the base's value. Out of range values are brought back in range
/// (TopSpeed 1 to 150...). Points are inches in the model's frame (forward, left, up).
/// </summary>
public sealed class PluginVehicle
{
	/// <summary>Unique name ("Rally"); "Catamount" is the game's and cannot be replaced.</summary>
	public string Name { get; set; } = "";
	/// <summary>Vehicle it is made from; empty: "Catamount".</summary>
	public string Base { get; set; } = "";
	/// <summary>Body: a model package of the s&amp;box cloud ("org.ident") or a model path of the game; empty: the base's.</summary>
	public string Model { get; set; } = "";
	/// <summary>Color multiplied onto the body, "#rrggbb".</summary>
	public string Tint { get; set; } = "";
	/// <summary>A plain colour per material of the body, "material=#rrggbb;..." with the material's file name without .vmat
	/// ("part3=#5b6338;part4=#2d2d2b"): for a cloud model shipped without textures. Its other textures stay.</summary>
	public string Paint { get; set; } = "";
	/// <summary>A skin of the game for the Catamount's body ("rust", "flames"); empty: the base's; unknown: none (the black paint).</summary>
	public string Skin { get; set; } = "";
	/// <summary>Its picture in the admin menu: an image address (see Images in docs/plugins.md) or an image file of its addon; empty: the base's, a "?" for the Catamount's.</summary>
	public string Icon { get; set; } = "";
	/// <summary>Its icon on the admin map and the minimap: a Material icon ("local_shipping") or an image like <see cref="Icon"/>;
	/// empty: the base's, else its kind's (car, motorbike, helicopter, boat).</summary>
	public string MapIcon { get; set; } = "";
	public float Health { get; set; }
	/// <summary>The engine's top speed setting, m/s (Catamount 40).</summary>
	public float TopSpeed { get; set; }
	/// <summary>kg (Catamount 1500).</summary>
	public float Mass { get; set; }
	/// <summary>The engine's pull at every speed, with the same top speed (Catamount 1, 0.1 to 10): a slow vehicle's pull is weak.</summary>
	public float Acceleration { get; set; }
	/// <summary>Gears, 1 to 8 (the base's when 0; Catamount 5): fewer launch harder, the top speed stays.</summary>
	public int Gears { get; set; }
	/// <summary>Pull while the driver holds Shift with the throttle forward, 1 (none) to 3; 0: the base's (Catamount 1.5).</summary>
	public float Boost { get; set; }
	/// <summary>Fuel burnt at full throttle while boosting, times FuelFull, 1 to 10; 0: the base's (Catamount 3).</summary>
	public float BoostFuel { get; set; }
	/// <summary>Space makes it jump this fast (m/s), it turns in the air and its boost pushes there too; 0: the base's (none). The handbrake moves to Ctrl.</summary>
	public float Jump { get; set; }
	/// <summary>Gravity in the air, 1 to 5; 0: the base's (Catamount 1.75).</summary>
	public float AirGravityScale { get; set; }
	/// <summary>Steering angle of the front wheels, degrees, at rest and at top speed (Catamount 15 and 10).</summary>
	public int MaxTurn { get; set; }
	public int MinTurn { get; set; }
	/// <summary>A sound name of the game (Catamount: "car_engine").</summary>
	public string EngineSound { get; set; } = "";
	/// <summary>Played when the driver gets in (Catamount "car_start"), while it slides sideways ("car_skid"), on a crash
	/// ("car_impact"); "none" for silence.</summary>
	public string StartSound { get; set; } = "";
	public string SkidSound { get; set; } = "";
	public string ImpactSound { get; set; } = "";
	/// <summary>Played once as the engine stops (a .sound of the addon, like the others). Empty: none.</summary>
	public string StopSound { get; set; } = "";
	/// <summary>More loops while the engine runs, "key=volume;key=volume" (a rotor's: they follow its spin-up). Empty: none.</summary>
	public string EngineLoops { get; set; } = "";
	/// <summary>Item title that repairs it, held E from outside (Catamount: "Metal Fragments").</summary>
	public string RepairItem { get; set; } = "";
	/// <summary>How many of <see cref="RepairItem"/> repair it from 0 to full (Catamount 50).</summary>
	public int RepairAmount { get; set; }
	/// <summary>Its family in the admin menu ("Bike", "Helicopter", "Boat"...); empty: "Car".</summary>
	public string Category { get; set; } = "";
	/// <summary>Where the driver's pelvis sits, where they get out, where their eyes are, the centre of mass. A vehicle with
	/// <see cref="Colliders"/> is not fitted to its model: give these.</summary>
	public VehiclePoint Driver { get; set; }
	public VehiclePoint Exit { get; set; }
	/// <summary>Where its fuel tank opens from outside (the cap); not given: the base's, else <see cref="Exit"/>.</summary>
	public VehiclePoint FuelOpen { get; set; }
	/// <summary>The driver's hands and feet (bars, pegs, a stick, pedals), each maybe following a bone; null: the pose's.</summary>
	public VehicleLimbs Limbs { get; set; }
	/// <summary>Where the "Enter" circle sits; not given: the base's, else the middle of the vehicle.</summary>
	public VehiclePoint Enter { get; set; }
	public VehiclePoint Eyes { get; set; }
	public VehiclePoint CenterOfMass { get; set; }
	/// <summary>Passenger places (up to 8), each with its exit point; null: the base's.</summary>
	public List<VehicleSeat> Seats { get; set; }
	/// <summary>Collision shapes ("box" Center/Size, "capsule" A/B/Radius, up to 16), for a model that has none; null: the base's.</summary>
	public List<VehicleCollider> Colliders { get; set; }
	/// <summary>Boxes opened from outside near their Open point (up to 4, 1 to 36 slots, Accepts: item titles, empty for anything).</summary>
	public List<VehicleStorage> Storages { get; set; }
	/// <summary>Fuel: the item it burns (empty: "Low Grade Fuel"), its tank's slots (0: the base's, -1: no tank), items per second at idle and
	/// at full throttle.</summary>
	public string FuelItem { get; set; } = "";
	public int FuelSlots { get; set; }
	public float FuelIdle { get; set; }
	public float FuelFull { get; set; }
	/// <summary>None of the base's passenger places, or of its boxes (a Catamount has 3 places and a trunk).</summary>
	public bool NoSeats { get; set; }
	public bool NoStorages { get; set; }
	/// <summary>How it moves: "" wheels like the Catamount, "Bike" two wheels kept up and leaned into turns, "Rotor" flies on a
	/// rotor (the minicopter of Rust's numbers).</summary>
	public string Movement { get; set; } = "";
	/// <summary>Wheels (up to 8; null: the base's), their radius (m) and suspension: travel (m), springs and damper (not given:
	/// the base's scaled to the mass).</summary>
	public List<VehicleWheel> Wheels { get; set; }
	public float WheelRadius { get; set; }
	public float SuspensionRange { get; set; }
	public float SpringFront { get; set; }
	public float SpringRear { get; set; }
	public float SuspensionDamper { get; set; }
	/// <summary>Bones of the model that roll ("wheel"), steer ("steer") or spin with the engine ("rotor"); with any, the model's own wheels are shown.</summary>
	public List<VehiclePart> Parts { get; set; }
	/// <summary>The driver's pose: "sit" (default) or "ride" (astride).</summary>
	public string DriverPose { get; set; } = "";
	/// <summary>Headlights (up to 8 points, lit with the driver's F); null: the base's (the Catamount's two); empty: none.</summary>
	public List<VehiclePoint> Headlights { get; set; }
	/// <summary>Exhaust pipes (up to 4 points), where the boost's flames come out; null: the base's, moved with a cloud body.</summary>
	public List<VehiclePoint> Exhausts { get; set; }
	/// <summary>Where it smokes and sparks once damaged (its engine); not given: the base's, else the bonnet behind its headlights.</summary>
	public VehiclePoint Engine { get; set; }
	/// <summary>Chase camera: metres behind and above the centre (Catamount 6 and 2.5).</summary>
	public float CameraBack { get; set; }
	public float CameraUp { get; set; }
	/// <summary>The driver takes their own hits (bullets, blows, arrows, blasts) instead of the vehicle, as on an open seat;
	/// a passenger's place says it with <see cref="VehicleSeat.Exposed"/>.</summary>
	public bool DriverExposed { get; set; }
	/// <summary>Protection of the hull, 6 values in DamageType order (Generic, Bullet, Melee, Explosion, Radiation, Cold), 0 to
	/// 200: the damage is multiplied by 1 - value / 200 (190: a twentieth, 200: none). Arrows are Melee. null: the base's.</summary>
	public float[] Protection { get; set; }
}

/// <summary>
/// Host: plugin vehicles in <see cref="VehicleCatalog"/>. A car already in the world carries its whole definition
/// (<see cref="Vehicle.DefinitionJson"/>, saved with the world): removing the plugin only stops new ones.
/// </summary>
internal static class PluginVehicles
{
	static readonly Dictionary<string, string> _owners = new( StringComparer.OrdinalIgnoreCase );

	public static bool Define( RustPlugin owner, PluginVehicle v )
	{
		if ( v is null || string.IsNullOrWhiteSpace( v.Name ) ) return false;
		if ( _owners.TryGetValue( v.Name, out var other ) && other != owner?.Name )
		{
			Log.Warning( $"[Plugins] vehicle {v.Name}: already defined by {other}" );
			return false;
		}
		var baseName = string.IsNullOrWhiteSpace( v.Base ) ? "Catamount" : v.Base;
		var b = VehicleCatalog.Get( baseName );
		if ( b is null ) { Log.Warning( $"[Plugins] vehicle {v.Name}: no vehicle called '{baseName}'" ); return false; }
		// over the base, never registered partial: a bare definition clamps to its minimums (Mass 100, TopSpeed 1)
		var def = b.Over( new VehicleDefinition
		{
			Name = v.Name, Base = baseName, BodyModel = v.Model, Tint = v.Tint, Paint = v.Paint, Skin = v.Skin, Icon = v.Icon, MapIcon = v.MapIcon, Health = v.Health, TopSpeed = v.TopSpeed,
			Mass = v.Mass, Acceleration = v.Acceleration, Gears = v.Gears, Boost = v.Boost, BoostFuel = v.BoostFuel, Jump = v.Jump, AirGravityScale = v.AirGravityScale, MaxTurn = v.MaxTurn, MinTurn = v.MinTurn, EngineSound = v.EngineSound, StartSound = v.StartSound, SkidSound = v.SkidSound, ImpactSound = v.ImpactSound, StopSound = v.StopSound, EngineLoops = v.EngineLoops,
			RepairItem = v.RepairItem, RepairAmount = v.RepairAmount,
			Category = v.Category, Driver = v.Driver, Exit = v.Exit, FuelOpen = v.FuelOpen, Enter = v.Enter, Limbs = v.Limbs, Eyes = v.Eyes, CenterOfMass = v.CenterOfMass,
			Seats = v.Seats, Colliders = v.Colliders, Storages = v.Storages,
			FuelItem = v.FuelItem, FuelSlots = v.FuelSlots, FuelIdle = v.FuelIdle, FuelFull = v.FuelFull,
			NoSeats = v.NoSeats, NoStorages = v.NoStorages, Movement = v.Movement, Wheels = v.Wheels, WheelRadius = v.WheelRadius,
			SuspensionRange = v.SuspensionRange, SpringFront = v.SpringFront, SpringRear = v.SpringRear, SuspensionDamper = v.SuspensionDamper,
			Parts = v.Parts, DriverPose = v.DriverPose, CameraBack = v.CameraBack, CameraUp = v.CameraUp, Headlights = v.Headlights, Exhausts = v.Exhausts, Engine = v.Engine,
			DriverExposed = v.DriverExposed, Protection = v.Protection,
		} );
		if ( !VehicleCatalog.Register( def ) ) { Log.Warning( $"[Plugins] vehicle {v.Name}: refused, the game has its own" ); return false; }
		_owners[def.Name] = owner?.Name ?? "";
		ServerConfig.RememberPluginVehicle( def.Name );   // its row in game settings > Vehicles
		PluginHost.SyncSoon();   // the admin menus list it
		PluginContent.Path( def.BodyModel );   // mounted now, so players get the package while they join
		return true;
	}

	static readonly Dictionary<string, PluginWorldVehicle> _world = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>The vehicles plugins define now: each is kept along the road (<see cref="VehicleSpawner"/>).</summary>
	public static IReadOnlyCollection<string> Defined => _owners.Keys;

	/// <summary>The plugins' own entries (<see cref="VehicleSpawner"/>), one per vehicle name: how, where and, unless the host
	/// set a count, how many.</summary>
	public static IReadOnlyCollection<PluginWorldVehicle> World => _world.Values;

	/// <summary>Replaces the entry of the same vehicle; a count of 0 keeps none unless the host sets a count.</summary>
	public static void SetWorld( RustPlugin owner, PluginWorldVehicle spawn )
	{
		if ( spawn is null || string.IsNullOrWhiteSpace( spawn.Vehicle ) ) return;
		if ( VehicleCatalog.Get( spawn.Vehicle ) is null ) Log.Warning( $"[{owner?.Name}] world vehicles: no vehicle called '{spawn.Vehicle}' yet" );
		var vehicle = spawn.Vehicle;
		// a copy: the plugin may keep changing its object
		_world[spawn.Vehicle] = new PluginWorldVehicle
		{
			Vehicle = spawn.Vehicle, Count = spawn.Count, Place = spawn.Place, RespawnMinutes = spawn.RespawnMinutes,
			MinHealth = spawn.MinHealth, MaxHealth = spawn.MaxHealth, MinFuel = spawn.MinFuel, MaxFuel = spawn.MaxFuel,
		};
		if ( owner is not null ) PluginHost.Hold( owner, null, $"world {spawn.Vehicle.ToLowerInvariant()}", () => _world.Remove( vehicle ) );
	}

	/// <summary>One plugin stops.</summary>
	public static void Unload( string plugin )
	{
		foreach ( var name in _owners.Where( o => o.Value == plugin ).Select( o => o.Key ).ToList() )
		{
			VehicleCatalog.Unregister( name );
			_owners.Remove( name );
		}
	}

	/// <summary>Every plugin stops: their definitions leave the catalog and their world entries end, the vehicles in the world stay.</summary>
	public static void UnloadAll()
	{
		foreach ( var name in _owners.Keys ) VehicleCatalog.Unregister( name );
		_owners.Clear();
		_world.Clear();
	}
}
