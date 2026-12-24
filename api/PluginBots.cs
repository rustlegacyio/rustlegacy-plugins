namespace RustLegacy;

/// <summary>
/// A human NPC a server plugin defines (<see cref="RustPlugin.DefineBot"/>) and spawns (<see cref="RustPlugin.SpawnBot"/>):
/// an armed survivor body (<see cref="HostileBot"/>) with its own name, kit and health.
/// </summary>
public sealed class PluginBot
{
	/// <summary>Unique name, shown above its head, on its bag and in death messages.</summary>
	public string Name { get; set; } = "";
	/// <summary>Body: "Survivor" (empty too), "Soldier" or "Pilot".</summary>
	public string Base { get; set; } = "";
	/// <summary>Item (admin menu name or custom item id) → amount. It wears the best armor of each slot and holds the best gun it has ammo for.</summary>
	public Dictionary<string, int> Kit { get; set; } = new();
	/// <summary>0: 100; otherwise 1 to 10000.</summary>
	public float Health { get; set; }
	/// <summary>"roam" (empty too), "guard", "passive" or "fighter".</summary>
	public string Behavior { get; set; } = "";
	/// <summary>Fighter: meters around its Home (where it spawned, until the plugin moves it) where it hunts and stays.</summary>
	public float Range { get; set; } = 50f;
	/// <summary>Fighter: it leaves the fighters of the same team alone; empty: it fights them all. Players: the CanBotTarget hook.</summary>
	public string Team { get; set; } = "";
	/// <summary>0 (poor) to 1 (deadly); negative: the server's bot accuracy and its weapon's own.</summary>
	public float Accuracy { get; set; } = -1f;
	/// <summary>Action shown when a player presses E on it ("Trade"); empty: none.</summary>
	public string UseLabel { get; set; } = "";
	public bool Invulnerable { get; set; }
	/// <summary>What its body does while it stands still: "" (its usual stance), "crouch", "work" (swings the tool it holds), "walk", "run",
	/// "sleep" (a survivor; nobody can search it), "aim" or "reload" (a soldier or a pilot). A body without that clip keeps its stance.</summary>
	public string Pose { get; set; } = "";
	/// <summary>An item in its hand for show, whatever its kit: no ammo needed, it never uses it.</summary>
	public string Holds { get; set; } = "";
	/// <summary>No name above its head (a sign says who it is).</summary>
	public bool HideName { get; set; }
	/// <summary>Lights neither torch nor flashlight at night (a mannequin).</summary>
	public bool NoTorch { get; set; }
	/// <summary>Fights (aims, strafes, takes cover) without ever firing; it still needs a gun in its kit.</summary>
	public bool HoldFire { get; set; }
	/// <summary>Fighter: shoots the hostile mobs of its place, which turn on it too, and neither players nor other fighters (an ally of Horde).</summary>
	public bool HuntsMobs { get; set; }
}

/// <summary>Human NPCs of server plugins, by name (host). Spawned ones are not saved and go when the plugins restart.</summary>
public static class PluginBots
{
	static readonly Dictionary<string, PluginBot> _byName = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>Registers a definition (replacing one of the same name); false (and a warning) without a name or with an unknown body or behavior.</summary>
	public static bool Define( PluginBot bot )
	{
		if ( bot is null || string.IsNullOrWhiteSpace( bot.Name ) ) return false;
		if ( PluginBotRules.ParseBody( bot.Base ) is null ) { Log.Warning( $"[Plugins] bot {bot.Name}: no body called '{bot.Base}' (Survivor, Soldier or Pilot)" ); return false; }
		if ( PluginBotRules.ParseBehavior( bot.Behavior ) is null ) { Log.Warning( $"[Plugins] bot {bot.Name}: no behavior called '{bot.Behavior}' (roam, guard, passive or fighter)" ); return false; }
		_byName[bot.Name] = bot;
		return true;
	}

	/// <summary>A definition by name (case ignored), null when none.</summary>
	public static PluginBot Find( string name ) => _byName.GetValueOrDefault( name ?? "" );
}
