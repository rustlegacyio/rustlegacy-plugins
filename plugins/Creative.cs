// Creative: everyone can fly. A "Fly" button in the inventory screen and a key (Server plugin key 1, H by default) turn it
// on and off; /fly does the same. Pair it with Give.cs (item menu) for a creative / build server.
// Install: copy this file into the server's data folder, plugins/Creative.cs. Settings: plugins/config/Creative.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class CreativeConfig
{
	/// <summary>Only admins (and the host of a lobby) may fly.</summary>
	public bool AdminOnly { get; set; } = false;
	/// <summary>Players are back in the air after a respawn if they were flying when they died.</summary>
	public bool KeepFlyingAfterDeath { get; set; } = true;
}

public class CreativeData
{
	/// <summary>SteamIDs of those in the air when the plugin stopped: they fly again when it is back, and not without it.</summary>
	public List<string> Flying { get; set; } = new List<string>();
}

public class Creative : RustPlugin
{
	CreativeConfig _config;
	CreativeData _data;
	/// <summary>SteamIDs of those who turned Fly on: the game turns it off when they die.</summary>
	readonly HashSet<string> _wasFlying = new HashSet<string>();

	public override string TileNote( RustPlayer player ) => player.IsFlying ? /*lang*/ "On" : /*lang*/ "Off";

	public override void OnLoaded()
	{
		_config = LoadConfig<CreativeConfig>();
		_data = LoadData<CreativeData>();
		AddCommand( "fly", OnFly, /*lang*/ "Fly on or off", _config.AdminOnly );
		AddTile( new PluginTile { Label = /*lang*/ "Fly", Command = "/fly", Icon = "flight", Category = "World", AdminOnly = _config.AdminOnly, Description = /*lang*/ "Fly on or off" } );
		foreach ( var p in Players ) OnPlayerConnected( p );
	}

	public override void OnUnloaded()
	{
		foreach ( var p in Players )
		{
			if ( !p.FlyGranted ) continue;
			if ( !_data.Flying.Contains( p.SteamId ) ) _data.Flying.Add( p.SteamId );
			SetFly( p, false );
		}
		SaveData( _data );
	}

	public override void OnPlayerConnected( RustPlayer player )
	{
		if ( _data.Flying.Remove( player.SteamId ) )
		{
			SaveData( _data );
			if ( Allowed( player ) && !player.IsDead ) SetFly( player, true );
		}
		if ( player.FlyGranted ) _wasFlying.Add( player.SteamId );
		ShowButton( player );
	}

	bool Allowed( RustPlayer p ) => !_config.AdminOnly || IsAdmin( p );

	void ShowButton( RustPlayer p )
	{
		if ( !Allowed( p ) ) return;
		SetButton( p, "fly", p.IsFlying ? /*lang*/ "<b>Fly: ON</b>" : /*lang*/ "Fly: OFF", "/fly", 1 );
	}

	void OnFly( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( p.IsDead ) { Reply( p, /*lang*/ "Respawn first." ); return; }
		if ( Playing( p ) != "" ) { Notify( p, /*lang*/ "Not during a game" ); return; }
		SetFly( p, !p.IsFlying );
		if ( p.IsFlying ) _wasFlying.Add( p.SteamId );
		else _wasFlying.Remove( p.SteamId );
		Reply( p, p.IsFlying ? /*lang*/ "Flying: <b>W A S D</b> to move, <b>Space</b> up, <b>Ctrl</b> down, <b>Shift</b> faster." : /*lang*/ "Back on your feet." );
		ShowButton( p );
	}

	public override void OnPlayerRespawned( RustPlayer player )
	{
		if ( _config.KeepFlyingAfterDeath && _wasFlying.Contains( player.SteamId ) && Playing( player ) == "" && Allowed( player ) ) SetFly( player, true );
		ShowButton( player );
	}
}
