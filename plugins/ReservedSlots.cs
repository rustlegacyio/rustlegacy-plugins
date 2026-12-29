// ReservedSlots: priority access to a full server, for the players with the permission reservedslots.use (the vip group).
// On a server with a queue (rl_queue, 10 by default) they go first in line, right after the staff: nobody else is refused, and no slot
// stays empty. Without a queue (rl_queue 0, or a lobby) the last few slots (2 by default) are kept for them: when only those are left,
// anyone else is refused with a message and can try again later.
// Settings: plugins/config/ReservedSlots.json. Who is VIP: rl_perm add <player> vip, or /group with Groups.cs.
// Install: copy this file into the server's data folder, plugins/ReservedSlots.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class ReservedSlotsConfig
{
	/// <summary>Slots kept for players with reservedslots.use, on a server without a queue.</summary>
	public int Reserved { get; set; } = 2;
	public string Message { get; set; } = "The server is full for now: its last slots are reserved for VIP players. Try again in a few minutes.";
}

public class ReservedSlotsData
{
	/// <summary>The vip group got reservedslots.use once: the server owner can take it back, it is not given again.</summary>
	public bool DefaultsGranted { get; set; }
}

public class ReservedSlots : RustPlugin
{
	ReservedSlotsConfig _config;

	public override void OnLoaded()
	{
		_config = LoadConfig<ReservedSlotsConfig>();
		RegisterPermission( "reservedslots.use" );
		var data = LoadData<ReservedSlotsData>();
		if ( !data.DefaultsGranted )
		{
			CreateGroup( "vip" );
			GrantPermission( "vip", "reservedslots.use" );
			data.DefaultsGranted = true;
			SaveData( data );
		}
		AddCommand( "slots", cmd => Reply( cmd.Player, Status() ), /*lang*/ "Free slots, and what VIPs get" );
		AddTile( new PluginTile { Label = /*lang*/ "Slots", Command = "/slots", Icon = "event_seat", Category = "Server", Description = /*lang*/ "Free slots, and what VIPs get" } );
	}

	string Status() => QueueSize > 0 ? Lang.Msg( "{0}/{1} players, VIPs go first in the queue.", PlayerCount, MaxPlayers )
		: Lang.Msg( "{0}/{1} players, {2} slots reserved for VIPs.", PlayerCount, MaxPlayers, _config.Reserved );

	public override bool GoesFirstInQueue( PluginConnection c ) => HasPermission( c.SteamId, "reservedslots.use" );

	public override string CanConnect( PluginConnection c )
	{
		if ( QueueSize > 0 || c.IsAdmin || HasPermission( c.SteamId, "reservedslots.use" ) ) return null;
		// a tiny lobby keeps room for a friend
		if ( MaxPlayers - _config.Reserved <= 1 || PlayerCount < MaxPlayers - _config.Reserved ) return null;
		Puts( $"refused {c.Name} ({c.SteamId}): {Lang.Plain( Status() )}" );
		return _config.Message;
	}
}
