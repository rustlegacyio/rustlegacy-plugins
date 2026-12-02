// Survival: a harder island, and a reward for staying alive. The cold hurts at night, hunger comes faster, gathering gives
// half, and you wake up with half your health. Every minute alive earns a point; every hour of points is a level, and each
// level adds 10 to your maximum health, up to 200 (the health bar grows with it). A death keeps your level.
//   /level    your level, points and maximum health
// It shows the plugin rules of the game: Metabolism (hunger, cold...), SetSetting (server settings, put back when the
// plugin stops) and SetMaxHealth (a maximum per player).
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
}

public class SurvivalData
{
	/// <summary>Points (minutes alive) by SteamID.</summary>
	public Dictionary<string, int> Points { get; set; } = new();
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
