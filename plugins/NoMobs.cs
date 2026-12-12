// NoMobs: no zombies and no mutants on the island (and, if you want, no wildlife or only some species). Those already
// there are removed when the plugin starts; their spawn points stay idle while it runs. Remove NoMobs.cs and they come
// back by themselves (rl_mob_respawn, 5 minutes by default).
// Admins: /mobs opens a window with the three kinds, a click changes one; /mobs zombie|mutant|animal on|off changes it (kept in plugins/config/NoMobs.json).
// The AI survivors (bots) are not mobs: turn them off with the server setting rl_bots 0.
// Install: copy this file into the server's data folder, plugins/NoMobs.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class NoMobsConfig
{
	public bool Zombies { get; set; } = false;
	public bool Mutants { get; set; } = false;
	/// <summary>Wildlife: chickens, rabbits, boars, stags, wolves, bears.</summary>
	public bool Animals { get; set; } = true;
	/// <summary>Species blocked even when their kind is allowed, e.g. "Wolf", "Bear", "Fast Zombie".</summary>
	public List<string> BlockedSpecies { get; set; } = new List<string>();
}

public class NoMobs : RustPlugin
{
	NoMobsConfig _config;

	public override void OnLoaded()
	{
		_config = LoadConfig<NoMobsConfig>();
		AddCommand( "mobs", OnMobs, "Which mobs spawn", true, "[zombie | mutant | animal] [on | off]" );
		AddTile( new PluginTile { Label = "Mobs", Command = "/mobs", Icon = "pest_control", AdminOnly = true, Description = "Which mobs spawn" } );
		var removed = RemoveBlocked();
		if ( removed > 0 ) Puts( $"removed {removed} mobs" );
	}

	bool Allowed( string kind, string species )
	{
		if ( _config.BlockedSpecies.Contains( species ) ) return false;
		if ( kind == "zombie" ) return _config.Zombies;
		if ( kind == "mutant" ) return _config.Mutants;
		return _config.Animals;
	}

	public override bool? CanSpawnAnimal( string kind, string species, Vector3 position ) => Allowed( kind, species ) ? null : false;

	/// <summary>Removes the blocked mobs already on the island; returns how many.</summary>
	int RemoveBlocked()
	{
		var removed = 0;
		foreach ( var a in Scene.GetAllComponents<Animal>().ToList() )
		{
			if ( a == null || a.Species == null || Allowed( a.Species.Kind, a.Species.Name ) ) continue;
			a.GameObject.Destroy();
			removed++;
		}
		return removed;
	}

	void OnMobs( ChatCommand cmd )
	{
		var p = cmd.Player;
		var kind = cmd.Arg( 0 );
		var state = cmd.Arg( 1 );
		if ( (kind == "zombie" || kind == "mutant" || kind == "animal") && (state == "on" || state == "off") )
		{
			if ( kind == "zombie" ) _config.Zombies = state == "on";
			if ( kind == "mutant" ) _config.Mutants = state == "on";
			if ( kind == "animal" ) _config.Animals = state == "on";
			SaveConfig( _config );
			var removed = RemoveBlocked();
			Reply( p, state == "on" ? $"<b>{kind}s</b> spawn again (at their next respawn)." : $"<b>{kind}s</b> blocked, {removed} removed." );
		}
		var menu = new PluginMenu { Title = "Mobs", Icon = "pest_control", Text = "Which mobs spawn. Those of a kind you turn off leave the island at once.", KeepOpen = true };
		menu.Buttons.Add( Switch( "Zombies", "zombie", _config.Zombies ) );
		menu.Buttons.Add( Switch( "Mutants", "mutant", _config.Mutants ) );
		menu.Buttons.Add( Switch( "Wildlife", "animal", _config.Animals ) );
		if ( _config.BlockedSpecies.Count > 0 ) menu.Footer = $"Blocked whatever their kind: {string.Join( ", ", _config.BlockedSpecies )} (plugins/config/NoMobs.json).";
		ShowMenu( p, menu );
	}

	static PluginMenuButton Switch( string label, string kind, bool on ) =>
		new PluginMenuButton { Label = label, Icon = on ? "check_box" : "check_box_outline_blank", Note = on ? "On" : "Off", Command = $"/mobs {kind} {(on ? "off" : "on")}", Selected = on };
}
