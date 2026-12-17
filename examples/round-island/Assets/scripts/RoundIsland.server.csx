// RoundIsland: an example map for Rust Legacy. A round island made by hand, in its own sea: a beach, a road all the way round, a monument in the middle,
// ores and wood to gather, animals in four corners, crates that fill again, a car.
// Players: /roundisland goes there by parachute, /roundisland again comes back. What they carry goes with them, both ways.
// How it works: one model (Assets/models/round_island/island.vmdl) stands high over the real island, in a room, and the sea of that room is raised to its beach.
// Make your own: change the numbers of make_island.py or put your own ground in its place, then change the places below. They are in meters from the middle.
// Guide: https://docs.rustlegacy.io/plugins/make-a-map/
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class RoundIslandConfig
{
	/// <summary>Before what was gathered, killed or emptied is there again.</summary>
	public float BackMinutes { get; set; } = 10f;
	/// <summary>How high the parachute starts, in meters over the island.</summary>
	public float JumpMeters { get; set; } = 250f;
	public Dictionary<string, int> Crate { get; set; } = new Dictionary<string, int>
	{
		["9mm Ammo"] = 30, ["Small Medkit"] = 2, ["Low Quality Metal"] = 10, ["Cloth"] = 10,
	};
}

/// <summary>Something of the island that comes back: an ore, an animal, a crate.</summary>
public class RoundIslandThing
{
	/// <summary>"resource", "mob" or "crate".</summary>
	public string Kind;
	/// <summary>Its name in the game ("Metal Ore", "Wolf").</summary>
	public string Name;
	public float X, Y;
	public GameObject Now;
	/// <summary>RealTime of its return; 0: it is there.</summary>
	public float BackAt;
}

public class RoundIsland : RustPlugin
{
	const float M = 39.37f;
	const string Ground = "models/round_island/island.vmdl", Map = "models/round_island/map.png";
	// the same numbers as make_island.py
	const float Shore = 150f, Road = 85f;

	public override string Description => "Example: a round island made by hand, with its own sea, road, monument, ores and animals. /roundisland";

	RoundIslandConfig _config;
	PluginRoom _room;
	/// <summary>The middle of the island, at the height of its sea.</summary>
	Vector3 _middle;
	readonly List<RoundIslandThing> _things = new List<RoundIslandThing>();

	public override void OnLoaded()
	{
		_config = LoadConfig<RoundIslandConfig>();
		AddCommand( "roundisland", OnCommand, "Go to the round island, or come back" );
		Build();
		Every( 10f, Return );
	}

	// ------------------------------------------------------------------ the map

	void Build()
	{
		_room = CreateRoom( "Round island" );
		if ( _room == null ) return;
		_middle = Vector3.Up * (Highest() + 45f * M);

		// 1. the ground, then the sea of this room at its beach
		_room.SpawnProp( Ground, _middle );
		_room.SetSea( _middle.z / M );
		// nothing of the real island under it comes up here
		_room.AddZone( "island", _middle, Shore + 60f, 200f ).NoRadiation = true;
		// the map (G), the death screen and the minimap: the picture make_island.py draws, 400 m a side
		_room.SetMap( Map, _middle, 400f, new Dictionary<string, Vector3> { ["The Smokestack"] = _middle } );

		// 2. the monument: walls with four gates, where the paths of the model come in
		for ( var gate = 0; gate < 4; gate++ )
			for ( var i = 0; i < 3; i++ ) Put( "concretewall2", Turn( 25f, gate * 90f + 22f + i * 23f ), gate * 90f + 22f + i * 23f );
		Put( "smokestackbase", new Vector2( 0f, 0f ), 0f );
		Put( "bunker", new Vector2( 13f, 12f ), 45f );
		Put( "containerredclosed", new Vector2( -13f, 11f ), 100f );
		Put( "container_a2_01", new Vector2( -12f, -13f ), 45f );
		Put( "oiltankrusty", new Vector2( 14f, -12f ), 20f );
		foreach ( var at in new Vector2[] { new Vector2( 6f, 9f ), new Vector2( -7f, 8f ), new Vector2( -6f, -8f ), new Vector2( 8f, -7f ) } )
		{
			Put( "barrelred", at, 0f );
			Put( "pallet", at * 1.35f, at.x * 30f );
		}
		foreach ( var angle in new float[] { 45f, 135f, 225f, 315f } )
			SetLight( _room.SpawnProp( "", At( Turn( 11f, angle ) ) + Vector3.Up * 5f * M, 0f, false ), "#ffd9a0", 18f, 6f );

		// 3. what only makes it look good: trees, bushes, rocks. The same at every start, nothing on the road nor on the paths
		var random = new Random( 12 );
		for ( var i = 0; i < 34; i++ ) Put( i % 3 == 0 ? "trees/elm_tree_1" : "trees/spruce_1", Wild( random, 7f ), random.Next( 360 ) );
		for ( var i = 0; i < 22; i++ ) Put( "trees/bush_1c", Wild( random, 4f ), random.Next( 360 ), false );
		for ( var i = 0; i < 6; i++ ) Put( "rocks/5b", Turn( 132f, 20f + i * 60f ), random.Next( 360 ) );

		// 4. what comes back: ores and wood on both sides of the road, a pocket of animals in each quarter, crates in the monument
		foreach ( var name in new string[] { "Sulfur Ore", "Metal Ore", "Stone Ore", "Wood Pile" } )
			for ( var i = 0; i < 5; i++ ) Add( "resource", name, Wild( random, 6f ) );
		Pocket( "Stag", 45f, 4 );
		Pocket( "Boar", 135f, 4 );
		Pocket( "Wolf", 315f, 3 );
		Pocket( "Bear", 210f, 1 );   // the flattest place: a bear stops at slopes over 12 degrees
		Pocket( "Rabbit", 20f, 4 );
		foreach ( var at in new Vector2[] { new Vector2( 0f, 10f ), new Vector2( 0f, -10f ), new Vector2( 17f, 3f ) } ) Add( "crate", "Island crate", at );
		foreach ( var thing in _things ) Show( thing );

		// 5. a car on the road
		_room.SpawnVehicle( "Catamount", At( Turn( Road, 30f ) ) + Vector3.Up * 30f, 120f );
	}

	/// <summary>The highest point of the real island under this one: it is in every room, so the map goes over it.</summary>
	float Highest()
	{
		var highest = 0f;
		for ( var x = -200f; x <= 200f; x += 20f )
			for ( var y = -200f; y <= 200f; y += 20f )
			{
				var from = new Vector3( x * M, y * M, 60000f );
				var hit = Scene.Trace.Ray( from, from.WithZ( -20000f ) ).WithoutTags( "player", "trigger", "animal", "ragdoll" ).Run();
				if ( hit.Hit ) highest = Math.Max( highest, hit.EndPosition.z );
			}
		return highest;
	}

	/// <summary>Meters from the middle, to the left of x.</summary>
	Vector2 Turn( float meters, float degrees ) => new Vector2( MathF.Cos( degrees * MathF.PI / 180f ), MathF.Sin( degrees * MathF.PI / 180f ) ) * meters;

	/// <summary>The ground of the island there, whatever its shape: first the model, then this.</summary>
	Vector3 At( Vector2 meters )
	{
		var over = _middle + new Vector3( meters.x * M, meters.y * M, 60f * M );
		foreach ( var hit in Scene.Trace.Ray( over, over + Vector3.Down * 90f * M ).WithTag( "pluginprop" ).RunAll() )
			if ( hit.GameObject.GetComponent<PluginProp>().Asset == Ground ) return hit.EndPosition;
		return over.WithZ( _middle.z );
	}

	void Put( string model, Vector2 at, float yaw, bool solid = true )
	{
		var file = model.Substring( model.LastIndexOf( '/' ) + 1 );
		_room.SpawnProp( $"models/legacy/{model}/{file}.vmdl", At( at ), yaw, solid );
	}

	/// <summary>A place in the hills, that many meters away from the road, the paths and the monument.</summary>
	Vector2 Wild( Random random, float away )
	{
		while ( true )
		{
			var at = Turn( 32f + (float)random.NextDouble() * 92f, (float)random.NextDouble() * 360f );
			if ( Math.Abs( at.Length - Road ) < 6f + away ) continue;
			if ( at.Length < Road && Math.Min( Math.Abs( at.x ), Math.Abs( at.y ) ) < 2f + away ) continue;
			return at;
		}
	}

	// ------------------------------------------------------------------ what comes back

	void Add( string kind, string name, Vector2 at ) => _things.Add( new RoundIslandThing { Kind = kind, Name = name, X = at.x, Y = at.y } );

	void Pocket( string animal, float degrees, int count )
	{
		for ( var i = 0; i < count; i++ ) Add( "mob", animal, Turn( 112f, degrees ) + Turn( 8f, i * 360f / count ) );
	}

	void Show( RoundIslandThing thing )
	{
		var at = At( new Vector2( thing.X, thing.Y ) );
		thing.BackAt = 0f;
		if ( thing.Kind == "resource" ) thing.Now = _room.SpawnResource( thing.Name, at );
		else if ( thing.Kind == "mob" )
		{
			var animal = _room.SpawnMob( thing.Name, at + Vector3.Up * 4f );
			thing.Now = animal == null ? null : animal.GameObject;
		}
		else
		{
			var crate = _room.SpawnLootBag( at, thing.Name, "", 0f, 12, "models/legacy/woodbox/woodbox.vmdl" );
			foreach ( var item in new List<string>( _config.Crate.Keys ) ) Give( crate, item, _config.Crate[item] );
			thing.Now = crate.GameObject;
		}
	}

	void Return()
	{
		if ( _room == null ) return;
		foreach ( var thing in _things )
		{
			if ( thing.Now != null && thing.Now.IsValid() ) continue;
			if ( thing.BackAt == 0f ) thing.BackAt = RealTime.Now + _config.BackMinutes * 60f;
			else if ( RealTime.Now >= thing.BackAt ) Show( thing );
		}
	}

	// ------------------------------------------------------------------ the players

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( _room == null ) { Reply( p, "The round island is not open." ); return; }
		var why = CannotPlay( p );   // dead, in a vehicle, in a mini-game, or in a fight less than 30 seconds ago
		if ( why != "" ) { Reply( p, why ); return; }
		if ( _room.Has( p ) ) { _room.Remove( p ); return; }
		if ( !_room.Add( p ) ) { Reply( p, "Not now." ); return; }
		// from the sky: their game has the time to load the island before they touch it
		p.Teleport( At( Turn( 60f, 60f ) ) + Vector3.Up * _config.JumpMeters * M );
		Parachute( p );
	}

	// without this, who dies here without a sleeping bag wakes up on the real island's beach: under this sea
	public override Vector3? OnPlayerRespawn( RustPlayer player )
	{
		if ( _room == null || !_room.Has( player ) ) return null;
		return At( Turn( 130f, Game.Random.Float( 0f, 360f ) ) ) + Vector3.Up * 10f;
	}
}
