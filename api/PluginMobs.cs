namespace RustLegacy;

/// <summary>One kind of item a custom mob drops when butchered (Legacy ResourceTarget yields).</summary>
public sealed class PluginMobLoot
{
	public string Item { get; set; } = "";
	public int Min { get; set; } = 1;
	public int Max { get; set; } = 1;
}

/// <summary>
/// A custom mob a server plugin defines (<see cref="RustPlugin.DefineMob"/>): a game species ("Wolf", "Zombie"...) with
/// other values. It keeps its base's model and animations unless it names its own (<see cref="Model"/>, <see cref="Idle"/>...):
/// the cloud's models have none of the Legacy animation names. Zero or empty: the base's value.
/// </summary>
public sealed class PluginMob
{
	/// <summary>Unique name, shown when it kills someone ("Alpha Wolf").</summary>
	public string Name { get; set; } = "";
	/// <summary>Game species it is made from: Chicken, Rabbit, Boar, Stag, Wolf, Bear, Mutant Wolf, Mutant Bear, Zombie, Fast Zombie, Slow Zombie.</summary>
	public string Base { get; set; } = "";
	public float Health { get; set; }
	/// <summary>Damage of one bite or hit.</summary>
	public float Damage { get; set; }
	/// <summary>Walk and run speed multiplier (1 = the base's).</summary>
	public float Speed { get; set; } = 1f;
	/// <summary>Size multiplier (1 = the base's); a large mob is also easier to hit.</summary>
	public float Scale { get; set; } = 1f;
	/// <summary>"yes": it hunts players; "no": it flees; empty: as its base.</summary>
	public string Aggressive { get; set; } = "";
	/// <summary>It is always after the nearest player of its room, however far, and never gives up or flees (a wave of zombies). Held back for 6 s, it
	/// digs itself in and comes out nearer, where there is a way to them.</summary>
	public bool Relentless { get; set; }
	/// <summary>It comes out of the ground where it appears (about 2 s, in a spray of earth); it can be shot meanwhile.</summary>
	public bool Rises { get; set; }
	/// <summary>Over 0: damage of the lump of flesh it throws at a player it sees but cannot get to.</summary>
	public float ThrowDamage { get; set; }
	/// <summary>Meters it throws from.</summary>
	public float ThrowRange { get; set; } = 25f;
	/// <summary>With <see cref="ThrowDamage"/>: it throws at any player in range, one it can get to as well.</summary>
	public bool Spits { get; set; }
	/// <summary>Over 0: it blows up when it reaches someone or dies; the damage in the middle of the blast, less further out.</summary>
	public float BlastDamage { get; set; }
	/// <summary>Meters.</summary>
	public float BlastRadius { get; set; } = 4f;
	/// <summary>A zombie only: it hits without stopping, its legs still running at who it hunts.</summary>
	public bool HitsRunning { get; set; }
	/// <summary>Over 0: it leaps at a target in sight up to that many meters away, and lands where they stood.</summary>
	public float LeapRange { get; set; }
	/// <summary>Color multiplied onto its skin, "#rrggbb"; empty: none.</summary>
	public string Tint { get; set; } = "";
	/// <summary>What butchering it gives; empty: its base's.</summary>
	public List<PluginMobLoot> Loot { get; set; } = new();

	/// <summary>Its own model: "models/x.vmdl", a package of sbox.game ("org.ident") or "mount://..."; empty: its base's. Its box is then the model's bounds.</summary>
	public string Model { get; set; } = "";
	/// <summary>Material over its whole model ("materials/x.vmat" or a package); empty: the model's own (the base's for a mutant).</summary>
	public string Material { get; set; } = "";
	/// <summary>Bone of its model that counts as the head for a headshot (the model needs hitboxes); empty: the base's ("Head" for a zombie, none for an animal).</summary>
	public string HeadBone { get; set; } = "";
	/// <summary>Sequence names of its model for standing, walking, running, attacking, dying and flinching; empty: the base's
	/// (only right on the base's own model). Played as they are, at their own speed.</summary>
	public string Idle { get; set; } = "";
	public string Walk { get; set; } = "";
	public string Run { get; set; } = "";
	public string Attack { get; set; } = "";
	public string Death { get; set; } = "";
	public string Hit { get; set; } = "";
}

/// <summary>
/// Custom species of server plugins. The host puts a mob's definition on the animal itself (<see cref="Animal.CustomSpecies"/>),
/// so a client builds the species the first time it sees the animal, whatever the order things arrive in.
/// </summary>
public static class PluginMobs
{
	static readonly Dictionary<string, AnimalSpecies> _byJson = new();
	static readonly Dictionary<string, string> _jsonByName = new( StringComparer.OrdinalIgnoreCase );
	static readonly Dictionary<(AnimalSpecies, string), AnimalSpecies> _dressed = new();
	static readonly Dictionary<string, string> _lookByName = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>Host: the look a plugin gave a game species (<see cref="RustPlugin.SetMobLook"/>) as JSON, null for none.</summary>
	public static string LookOf( string species ) => _lookByName.GetValueOrDefault( species ?? "" );

	/// <summary>Host: a new look (model, material, head bone, animations of <paramref name="look"/>) for every animal of a game species,
	/// those already out included; null takes it off. False when there is no such species.</summary>
	public static bool SetLook( Scene scene, string species, PluginMob look )
	{
		if ( AnimalSpecies.Find( species ) is null ) { Log.Warning( $"[Plugins] mob look: no game species called '{species}'" ); return false; }
		string json = null;
		if ( look is not null ) { look.Model = Asset( look.Model, ".vmdl" ); look.Material = Asset( look.Material, ".vmat" ); json = Sandbox.Json.Serialize( look ); }
		if ( json is null ) _lookByName.Remove( species ); else _lookByName[species] = json;
		foreach ( var a in scene?.GetAllComponents<Animal>() ?? Enumerable.Empty<Animal>() )
			if ( string.IsNullOrEmpty( a.CustomSpecies ) && a.SpeciesName == species && a.Look != json )
			{
				a.Look = json;
				a.SpeciesChanged();
				if ( !a.IsDead ) a.Sequence = a.Species.Idle;   // the old clip name is not in the new model
			}
		return true;
	}

	/// <summary>Host: the model of the game species a mob is made from (its own while its package mounts).</summary>
	public static string BaseModel( AnimalSpecies species, string custom )
	{
		if ( string.IsNullOrEmpty( custom ) ) return species.Model;
		try { return AnimalSpecies.Find( Sandbox.Json.Deserialize<PluginMob>( custom )?.Base )?.Model ?? species.Model; }
		catch ( Exception ) { return species.Model; }
	}

	/// <summary>Host: every look taken off (the plugins restart); the animals out get their own back.</summary>
	public static void ClearLooks( Scene scene )
	{
		if ( _lookByName.Count == 0 ) return;
		_lookByName.Clear();
		foreach ( var a in scene?.GetAllComponents<Animal>() ?? Enumerable.Empty<Animal>() )
		{
			if ( a.Look is null ) continue;
			a.Look = null;
			a.SpeciesChanged();
			if ( !a.IsDead ) a.Sequence = a.Species.Idle;
		}
	}

	/// <summary>A plugin's asset path kept if it can be one (<see cref="PluginWearList.IsAsset"/>), "" otherwise (with a warning).</summary>
	static string Asset( string path, string extension )
	{
		if ( string.IsNullOrWhiteSpace( path ) ) return "";
		if ( PluginWearList.IsAsset( path, extension ) ) return path.Trim();
		Log.Warning( $"[Plugins] mob: '{path}' is no {extension} path nor package, ignored" );
		return "";
	}

	/// <summary><paramref name="species"/> with the look of <paramref name="look"/> (a <see cref="PluginMob"/> as JSON) on it, cached;
	/// itself when the look is empty or unreadable. Each machine: the JSON is what the host synced.</summary>
	public static AnimalSpecies Dressed( AnimalSpecies species, string look )
	{
		if ( species is null || string.IsNullOrEmpty( look ) ) return species;
		if ( _dressed.TryGetValue( (species, look), out var known ) ) return known;
		PluginMob mob;
		try { mob = Sandbox.Json.Deserialize<PluginMob>( look ); }
		catch ( Exception e ) { Log.Warning( $"[Plugins] bad mob look: {e.Message}" ); mob = null; }
		return _dressed[(species, look)] = mob is null ? species : Dress( species, mob );
	}

	/// <summary>The look fields of <paramref name="mob"/> on <paramref name="b"/>; each empty one keeps the base's.</summary>
	static AnimalSpecies Dress( AnimalSpecies b, PluginMob mob )
	{
		static string Or( string value, string fallback ) => string.IsNullOrWhiteSpace( value ) ? fallback : value.Trim();
		var model = Or( mob.Model, null );
		return b with
		{
			Model = model ?? b.Model,
			// the Legacy box fits the Legacy model only; the clip speeds were measured on its clips
			Hitbox = model is null ? b.Hitbox : null,
			Material = Or( mob.Material, b.Material ),
			HeadBone = Or( mob.HeadBone, b.HeadBone ),
			Fierce = b.Fierce && model is null,   // the blow is laid over the zombie's own bones
			Idle = Or( mob.Idle, b.Idle ),
			Walk = Or( mob.Walk, b.Walk ),
			Run = Or( mob.Run, b.Run ),
			Attack = Or( mob.Attack, b.Attack ),
			AltAttack = string.IsNullOrWhiteSpace( mob.Attack ) ? b.AltAttack : null,
			Death = Or( mob.Death, b.Death ),
			Hit = Or( mob.Hit, b.Hit ),
			WalkClipSpeed = string.IsNullOrWhiteSpace( mob.Walk ) && model is null ? b.WalkClipSpeed : 0f,
			RunClipSpeed = string.IsNullOrWhiteSpace( mob.Run ) && model is null ? b.RunClipSpeed : 0f,
		};
	}

	/// <summary>Host: the definition of a custom mob by name, null for a game species.</summary>
	public static string JsonOf( string name ) => _jsonByName.GetValueOrDefault( name ?? "" );

	/// <summary>Host: registers a definition; false (and a warning) when its base species does not exist.</summary>
	public static bool Define( PluginMob mob )
	{
		if ( mob is null || string.IsNullOrWhiteSpace( mob.Name ) ) return false;
		mob.Model = Asset( mob.Model, ".vmdl" );
		mob.Material = Asset( mob.Material, ".vmat" );
		var json = Sandbox.Json.Serialize( mob );
		if ( Resolve( json ) is null ) { Log.Warning( $"[Plugins] mob {mob.Name}: no game species called '{mob.Base}'" ); return false; }
		_jsonByName[mob.Name] = json;
		return true;
	}

	/// <summary>The species a definition describes (cached), null when its base species does not exist.</summary>
	public static AnimalSpecies Resolve( string json )
	{
		if ( string.IsNullOrEmpty( json ) ) return null;
		if ( _byJson.TryGetValue( json, out var known ) ) return known;
		PluginMob mob;
		try { mob = Sandbox.Json.Deserialize<PluginMob>( json ); }
		catch ( Exception e ) { Log.Warning( $"[Plugins] bad mob definition: {e.Message}" ); return null; }
		var b = AnimalSpecies.Find( mob?.Base );
		if ( b is null ) return null;
		var speed = mob.Speed > 0f ? mob.Speed : 1f;
		var species = Dress( b, mob ) with
		{
			Name = mob.Name,
			Health = mob.Health > 0f ? mob.Health : b.Health,
			AttackDamage = mob.Damage > 0f ? mob.Damage : b.AttackDamage,
			AttackDamageMax = mob.Damage > 0f ? mob.Damage : b.AttackDamageMax,
			WalkSpeed = b.WalkSpeed * speed,
			RunSpeed = b.RunSpeed * speed,
			Aggressive = mob.Aggressive == "yes" || (mob.Aggressive != "no" && b.Aggressive),
			Relentless = mob.Relentless,
			Rises = mob.Rises,
			ThrowDamage = mob.ThrowDamage,
			ThrowMeters = Math.Clamp( mob.ThrowRange, 0f, 60f ),
			Spits = mob.Spits,
			BlastDamage = mob.BlastDamage,
			HitsRunning = mob.HitsRunning && b.IsZombie,
			Fierce = false,   // a plugin says it itself
			LeapMeters = Math.Clamp( mob.LeapRange, 0f, 12f ),
			BlastMeters = Math.Clamp( mob.BlastRadius, 0f, 20f ),
			Tint = Color.TryParse( mob.Tint, out var tint ) ? tint : b.Tint,
			Yields = mob.Loot is { Count: > 0 } ? mob.Loot.Select( l => (l.Item, l.Min, Math.Max( l.Min, l.Max )) ).ToArray() : b.Yields,
		};
		_byJson[json] = species;
		return species;
	}

	/// <summary>Size multiplier of a definition (1 for a game species).</summary>
	public static float ScaleOf( string json ) =>
		string.IsNullOrEmpty( json ) ? 1f : Math.Clamp( Sandbox.Json.Deserialize<PluginMob>( json )?.Scale is > 0f and var s ? s : 1f, 0.2f, 5f );
}
