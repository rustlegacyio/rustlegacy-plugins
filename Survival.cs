// Survival: a harder island, and a reward for staying alive. The cold hurts at night, hunger comes faster, gathering gives
// half, and you wake up with half your health. Every minute alive earns a point; every hour of points is a level, and each
// level adds 10 to your maximum health, up to 200 (the health bar grows with it). A death keeps your level.
//   /level    your level, points and maximum health
// The Rad Tonic, a drink made at a workbench from a can of beans and anti-radiation pills, clears 300 rads; half the guns
// found in crates come as a Rad Tonic instead, and the 9mm Pistol costs twice its metal.
// It shows the plugin rules of the game: Metabolism (hunger, cold...), SetSetting (server settings, put back when the
// plugin stops), SetMaxHealth (a maximum per player), DefineRecipe and RecipeOf, OnLootSpawned, OnItemAdded and
// OnItemUsed.
// Install: copy this file into the server's data folder, plugins/Survival.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class SurvivalConfig
{
	/// <summary>Health lost a minute in the cold of the night (0: Legacy, where the cold only burns calories).</summary>
	public float ColdDamagePerMinute { get; set; } = 3f;
	/// <summary>Calories burned, 1 = Legacy.</summary>
	public float HungerRate { get; set; } = 1.5f;
	/// <summary>The server's gather rate while the plugin runs (rl_gather_rate), 1 = Legacy.</summary>
	public float GatherRate { get; set; } = 0.5f;
	/// <summary>Share of the maximum health you wake up with.</summary>
	public float SpawnHealthFraction { get; set; } = 0.5f;
	public int PointsPerLevel { get; set; } = 60;
	public float HealthPerLevel { get; set; } = 10f;
	public float MaxHealthCap { get; set; } = 200f;
	/// <summary>Rads a Rad Tonic clears.</summary>
	public float TonicRads { get; set; } = 300f;
	/// <summary>Chance for a gun found in loot to come as a Rad Tonic instead (0 to 1).</summary>
	public float GunToTonicChance { get; set; } = 0.5f;
	/// <summary>The 9mm Pistol's ingredients are multiplied by this.</summary>
	public int PistolCostFactor { get; set; } = 2;
}

public class SurvivalData
{
	/// <summary>Points (minutes alive) by SteamID.</summary>
	public Dictionary<string, int> Points { get; set; } = new();
	/// <summary>Players who were told what the Rad Tonic does.</summary>
	public List<string> TonicTold { get; set; } = new();
}

public class Survival : RustPlugin
{
	public override string Description => "Cold that hurts, faster hunger, half the gathering, and more health for every hour alive.";

	SurvivalConfig _config;
	SurvivalData _data;

	public override void OnLoaded()
	{
		_config = LoadConfig<SurvivalConfig>();
		_data = LoadData<SurvivalData>();
		Metabolism.ColdDamagePerMinute = _config.ColdDamagePerMinute;
		Metabolism.HungerRate = _config.HungerRate;
		SetSetting( "rl_gather_rate", _config.GatherRate );
		foreach ( var p in Players ) ApplyLevel( p );

		DefineItem( new PluginItem { Id = "survival_rad_tonic", Base = "Can of Beans", Title = "Rad Tonic", Tint = "#7cff4a",
			Description = $"A bitter green drink. Clears {_config.TonicRads:0} rads." } );
		var tonic = new PluginRecipe { Result = "survival_rad_tonic", Workbench = true, KnownByDefault = true, Duration = 5f };
		tonic.Ingredients["Can of Beans"] = 1;
		tonic.Ingredients["Anti-Radiation Pills"] = 1;
		DefineRecipe( tonic );
		var pistol = RecipeOf( "9mm Pistol" );
		if ( pistol != null )
		{
			foreach ( var name in pistol.Ingredients.Keys.ToList() ) pistol.Ingredients[name] *= _config.PistolCostFactor;
			DefineRecipe( pistol );
		}
		AddCommand( "level", OnLevel, "Your survival level and maximum health" );
		Every( 60f, Tick );
		Every( 300f, Save );
	}

	public override void OnUnloaded() => Save();
	public override void OnPlayerConnected( RustPlayer player ) => ApplyLevel( player );
	public override void OnPlayerDisconnected( RustPlayer player ) => Save();

	public override void OnPlayerRespawned( RustPlayer player )
	{
		ApplyLevel( player );
		player.Health = player.MaxHealth * _config.SpawnHealthFraction;
	}

	public override void OnItemUsed( RustPlayer player, ItemDefinition item )
	{
		if ( IsItem( item, "survival_rad_tonic" ) ) player.Radiation = MathF.Max( 0f, player.Radiation - _config.TonicRads );
	}

	public override void OnItemAdded( RustPlayer player, ItemDefinition item, int amount )
	{
		if ( !IsItem( item, "survival_rad_tonic" ) || _data.TonicTold.Contains( player.SteamId ) ) return;
		_data.TonicTold.Add( player.SteamId );
		Reply( player, $"A <color=#7cff4a>Rad Tonic</color>: drink it to clear {_config.TonicRads:0} rads." );
	}

	public override void OnLootSpawned( string table, Vector3 position, List<LootDrop> drops )
	{
		foreach ( var drop in drops )
		{
			var def = ItemDatabase.Find( drop.Item );
			if ( def != null && def.IsFirearm && Game.Random.Float( 0f, 1f ) < _config.GunToTonicChance )
			{
				drop.Item = "survival_rad_tonic";
				drop.Amount = 1;
			}
		}
	}

	void Tick()
	{
		foreach ( var p in Players )
		{
			if ( p.IsDead ) continue;
			var before = Level( p );
			_data.Points[p.SteamId] = Points( p ) + 1;
			if ( Level( p ) == before ) continue;
			ApplyLevel( p );
			Notify( p, $"Survival level {Level( p )}: {p.MaxHealth:0} maximum health" );
		}
	}

	int Points( RustPlayer p ) => _data.Points.TryGetValue( p.SteamId, out var n ) ? n : 0;
	int Level( RustPlayer p ) => Points( p ) / Math.Max( 1, _config.PointsPerLevel );

	void ApplyLevel( RustPlayer p ) =>
		SetMaxHealth( p, MathF.Min( _config.MaxHealthCap, RustPlayer.DefaultMaxHealth + Level( p ) * _config.HealthPerLevel ) );

	void OnLevel( ChatCommand cmd )
	{
		var p = cmd.Player;
		var next = (Level( p ) + 1) * _config.PointsPerLevel - Points( p );
		Reply( p, $"Level <b>{Level( p )}</b>, {Points( p )} points, {p.MaxHealth:0} maximum health. Next level in {next} minutes alive." );
	}

	void Save() => SaveData( _data );
}
