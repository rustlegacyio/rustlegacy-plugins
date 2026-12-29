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
	const string Accent = "#ccff00";

	public override string Description => /*lang*/ "Cold that hurts, faster hunger, half the gathering, and more health for every hour alive.";

	SurvivalConfig _config;
	SurvivalData _data;
	/// <summary>SteamIDs of those who died in a mini-game: it decides their health.</summary>
	readonly HashSet<string> _inGame = new HashSet<string>();

	public override void OnLoaded()
	{
		_config = LoadConfig<SurvivalConfig>();
		_data = LoadData<SurvivalData>();
		Metabolism.ColdDamagePerMinute = _config.ColdDamagePerMinute;
		Metabolism.HungerRate = _config.HungerRate;
		SetSetting( "rl_gather_rate", _config.GatherRate );
		foreach ( var p in Players ) ApplyLevel( p );

		DefineItem( new PluginItem { Id = "survival_rad_tonic", Base = "Can of Beans", Title = /*lang*/ "Rad Tonic", Tint = "#7cff4a",
			Description = _config.TonicRads == 300f ? /*lang*/ "A bitter green drink. Clears 300 rads." : $"A bitter green drink. Clears {_config.TonicRads:0} rads." } );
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
		AddCommand( "survival", OnLevel, /*lang*/ "Your survival level and maximum health" );
		AddTile( new PluginTile { Label = /*lang*/ "Survival", Command = "/survival", Icon = "favorite", Category = "World", Description = /*lang*/ "Your level and maximum health" } );
		AddCommand( "level", OnLevel, /*lang*/ "Your survival level and maximum health" );
		Every( 60f, Tick );
		Every( 300f, Save );
	}

	public override void OnUnloaded() => Save();
	public override void OnPlayerConnected( RustPlayer player ) => ApplyLevel( player );
	public override void OnPlayerDisconnected( RustPlayer player ) => Save();

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		if ( Playing( player ) != "" ) _inGame.Add( player.SteamId );
		else _inGame.Remove( player.SteamId );   // left over when they quit a mini-game before respawning
	}

	public override void OnPlayerRespawned( RustPlayer player )
	{
		ApplyLevel( player );
		if ( !_inGame.Remove( player.SteamId ) ) player.Health = player.MaxHealth * _config.SpawnHealthFraction;
	}

	public override void OnItemUsed( RustPlayer player, ItemDefinition item )
	{
		if ( IsItem( item, "survival_rad_tonic" ) ) player.Radiation = MathF.Max( 0f, player.Radiation - _config.TonicRads );
	}

	public override void OnItemAdded( RustPlayer player, ItemDefinition item, int amount )
	{
		if ( !IsItem( item, "survival_rad_tonic" ) || _data.TonicTold.Contains( player.SteamId ) ) return;
		_data.TonicTold.Add( player.SteamId );
		Reply( player, Lang.Msg( "A <color=#7cff4a>Rad Tonic</color>: drink it to clear {0} rads.", $"{_config.TonicRads:0}" ) );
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
			if ( p.IsDead || Playing( p ) != "" ) continue;
			var before = Level( p );
			_data.Points[p.SteamId] = Points( p ) + 1;
			if ( Level( p ) == before ) continue;
			if ( p.MaxHealth >= _config.MaxHealthCap ) continue;
			ApplyLevel( p );
			Notify( p, new PluginNotice { Title = Lang.Msg( "Survival level {0}", Level( p ) ), Text = Lang.Msg( "{0} maximum health", $"{p.MaxHealth:0}" ), Icon = "favorite", Color = Accent, Sound = "plugin_level" } );
		}
	}

	int Points( RustPlayer p ) => _data.Points.TryGetValue( p.SteamId, out var n ) ? n : 0;
	int Level( RustPlayer p ) => Points( p ) / Math.Max( 1, _config.PointsPerLevel );

	void ApplyLevel( RustPlayer p ) =>
		SetMaxHealth( p, MathF.Min( _config.MaxHealthCap, RustPlayer.DefaultMaxHealth + Level( p ) * _config.HealthPerLevel ) );

	void OnLevel( ChatCommand cmd )
	{
		var p = cmd.Player;
		var full = p.MaxHealth >= _config.MaxHealthCap;
		var next = (Level( p ) + 1) * _config.PointsPerLevel - Points( p );
		var menu = new PluginMenu { Title = /*lang*/ "Survival", Icon = "favorite", Color = Accent, Text = full ? /*lang*/ "You have the most health possible." : Lang.Msg( "Each level adds {0} to your maximum health. You keep it when you die.", $"{_config.HealthPerLevel:0}" ) };
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Level", Value = $"{Level( p )}", Icon = "trending_up", Color = Accent } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Maximum health", Value = $"{p.MaxHealth:0}", Icon = "favorite" } );
		if ( !full ) menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Next level, staying alive", Value = Lang.Msg( "{0} min", next ), Icon = "schedule" } );
		ShowMenu( p, menu );
	}

	void Save() => SaveData( _data );
}
