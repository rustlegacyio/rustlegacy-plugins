// SecondIsland: example of a second island (a saved room where each player has another life), reached by parachute.
// It is the same map, at the same time, for other people: bases, boxes, animals, ores and airdrops of one island do not exist on the other.
// Players: /island goes there or comes back. What they carry, their health and their place are kept on each side, also when the server restarts.
// Admins: /island here puts its wild part (crates, animals, zombies, ores) around them, /island drop calls an airdrop there.
// Guide: https://docs.rustlegacy.io/plugins/rooms/
// Install: copy this file into the server's data folder, plugins/SecondIsland.cs. It does not come with the game.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class SecondIslandData
{
	public bool Placed { get; set; }
	public Vector3 Center { get; set; }
}

public class SecondIsland : RustPlugin
{
	/// <summary>Radius of its wild part. The whole island would double the server's animals.</summary>
	const float Meters = 500f;

	public override string Description => "Example: a second island with another life for each player, reached by parachute. /island";

	SecondIslandData _data;
	PluginRoom _room;
	bool _arriving;

	public override void OnLoaded()
	{
		_data = LoadData<SecondIslandData>();
		AddCommand( "island", OnCommand, "Go to the second island, or come back" );
		Open();
	}

	// opened again at each start: its bases and the life of each player come back with it, not its animals and crates
	void Open()
	{
		_room = OpenSavedRoom( "island", "Second island", lives: true );
		if ( _room == null ) return;
		_room.Building = true;
		if ( _data.Placed ) _room.Populate( _data.Center, Meters );
	}

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( IsAdmin( p ) && cmd.Arg( 0 ) == "here" )
		{
			_data.Placed = true;
			_data.Center = p.WorldPosition;
			SaveData( _data );
			if ( _room != null ) _room.Close();   // its players are back in as it opens
			Open();
			Reply( p, $"The second island lives {Meters:0} m around you. /island to go there." );
			return;
		}
		if ( _room == null || !_data.Placed ) { Reply( p, "The second island is not open yet." ); return; }
		if ( IsAdmin( p ) && cmd.Arg( 0 ) == "drop" ) { _room.CallAirdrop( _data.Center ); Reply( p, "A plane is on its way there." ); return; }
		var why = CannotPlay( p );   // dead, in a vehicle, in a mini-game, or in a fight less than 30 seconds ago
		if ( why != "" ) { Reply( p, why ); return; }
		if ( _room.Has( p ) ) { _room.Remove( p ); return; }
		var raid = CallPlugin( "RaidBlock", "blocked", p.SteamId );   // null without RaidBlock.cs
		if ( raid != null && raid != "0" ) { Reply( p, "Not during a raid." ); return; }
		_arriving = true;
		_room.Add( p );
		_arriving = false;
	}

	// a first life there, or the one after being killed asleep: from the sky. After a death there, the bag or the beach as usual
	public override Vector3? OnPlayerRespawn( RustPlayer player )
	{
		if ( !_arriving ) return null;
		var spot = _room.FreeSpot( _data.Center, Meters * 0.6f );
		return (spot != null ? spot.Value : _data.Center) + Vector3.Up * 300f * 39.37f;
	}

	public override void OnPlayerRespawned( RustPlayer player )
	{
		if ( _arriving ) Parachute( player );
	}
}
