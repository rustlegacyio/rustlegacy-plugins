// Teleporter: a new object, the Teleport Pad. Place two; using one (E, "Teleport") takes you to your other one, once
// every 30 seconds. Two pads per player. Pads are given by admins: /teleporter [player] gives two.
// It shows how a plugin makes a new object out of a game one: the pad is a Small Stash (it keeps its storage, health
// and raid rules) with its own name, colour, a model from the s&box cloud (a metal plate), and an action.
// Install: copy this file into the server's data folder, plugins/Teleporter.cs. Settings: plugins/config/Teleporter.json
// (Model: a model package of sbox.game; empty: the stash's own model, a small bag).
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class TeleporterConfig
{
	public string Model { get; set; } = "thebox.metalplatform";
	public float CooldownSeconds { get; set; } = 30f;
	public int MaxPads { get; set; } = 2;
}

public class Teleporter : RustPlugin
{
	const string PadId = "teleporter_pad";
	TeleporterConfig _config;
	/// <summary>SteamID → RealTime of the last teleport.</summary>
	readonly Dictionary<string, float> _lastUse = new Dictionary<string, float>();

	public override void OnLoaded()
	{
		_config = LoadConfig<TeleporterConfig>();
		if ( _config.Model != "" ) UsePackage( _config.Model );
		DefineItem( new PluginItem
		{
			Id = PadId,
			Base = "Small Stash",
			Title = /*lang*/ "Teleport Pad",
			Description = /*lang*/ "Place two. Use one to reach the other.",
			Tint = "#7a5cff",
			Model = _config.Model,
			UseLabel = /*lang*/ "Teleport",
			Light = "#7a5cff",   // a soft purple glow, so a pad is found at night
			LightRadius = 4,
		} );
		AddCommand( "teleporter", OnGive, /*lang*/ "Give two Teleport Pads", true, "[player]" );
		AddTile( new PluginTile { Label = /*lang*/ "Teleport Pads", Command = "/teleporter", Icon = "swap_vert", AdminOnly = true, Description = /*lang*/ "Two pads for you" } );
	}

	List<GameObject> PadsOf( string steamId )
	{
		var pads = new List<GameObject>();
		foreach ( var placed in PlacedBy( steamId ) ) if ( IsItem( placed, PadId ) ) pads.Add( placed );
		return pads;
	}

	public override bool? CanBuild( RustPlayer player, ItemDefinition item, Vector3 position )
	{
		if ( item.DisplayTitle != "Teleport Pad" || PadsOf( player.SteamId ).Count < _config.MaxPads ) return null;
		Reply( player, Lang.Msg( "You already have {0} pads.", _config.MaxPads ) );
		return false;
	}

	public override void OnDeployableUse( RustPlayer player, GameObject deployable )
	{
		if ( !IsItem( deployable, PadId ) ) return;
		if ( OwnerOf( deployable ) != player.SteamId ) { Reply( player, /*lang*/ "This pad isn't yours." ); return; }
		if ( Playing( player ) != "" ) { Notify( player, /*lang*/ "Not during a game" ); return; }
		var raid = CallPlugin( "RaidBlock", "blocked", player.SteamId );
		if ( raid != null && raid != "0" ) { Reply( player, /*lang*/ "Not during a raid." ); return; }
		GameObject other = null;
		foreach ( var pad in PadsOf( player.SteamId ) ) if ( pad != deployable ) other = pad;
		if ( other == null ) { Reply( player, /*lang*/ "Place your second pad first." ); return; }
		float last = 0f;
		if ( _lastUse.TryGetValue( player.SteamId, out last ) && RealTime.Now - last < _config.CooldownSeconds )
		{
			Reply( player, Lang.Msg( "The pad is charging: {0} s.", (int)(_config.CooldownSeconds - (RealTime.Now - last)) + 1 ) );
			return;
		}
		_lastUse[player.SteamId] = RealTime.Now;
		PlaySound( "plugin_teleport", deployable.WorldPosition );
		player.Teleport( other.WorldPosition + Vector3.Up * 20f );
		PlaySound( "plugin_teleport", other.WorldPosition );
		Notify( player, new PluginNotice { Title = /*lang*/ "Teleported", Text = Lang.Msg( "Your other pad, map {0}", MapCell( other.WorldPosition ) ), Icon = "bolt", Color = "#ccff00", Seconds = 3f } );
	}

	void OnGive( ChatCommand cmd )
	{
		var target = cmd.Args.Length > 0 ? FindPlayer( cmd.Args[0] ) : cmd.Player;
		if ( target == null ) { Reply( cmd.Player, /*lang*/ "No player called that." ); return; }
		Reply( cmd.Player, Give( target, "Teleport Pad", 2 ) == 0 ? Lang.Msg( "Two Teleport Pads given to {0}.", target.DisplayName ) : Lang.Msg( "The inventory of {0} is full.", target.DisplayName ) );
	}
}
