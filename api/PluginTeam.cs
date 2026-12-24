namespace RustLegacy;

/// <summary>
/// A team of a room's match (<see cref="PluginRoom.AddTeam"/>), host only. It replaces the player's team on the server as long
/// as they are in it: names in its color, arrows and map between teammates, friendly fire refused. Leaving the room leaves it.
/// </summary>
public sealed class PluginTeam
{
	[SkipHotload]
	internal static int Last;
	internal PluginRoom Room { get; init; }
	internal int Id { get; init; }
	public string Name { get; init; } = "";
	/// <summary>"#rrggbb".</summary>
	public string Color { get; init; } = "#ffffff";
	/// <summary>Teammates hurt each other.</summary>
	public bool FriendlyFire { get; set; }
	/// <summary>For the plugin: the game does not touch it.</summary>
	public int Score { get; set; }

	/// <summary>The Team chat tab of its members.</summary>
	public PluginChannel Channel => _channel ??= new() { Key = RustPlayer.TeamChannel, Name = "Team", Color = Color, Plugin = Room.Plugin, Follows = () => Members };
	PluginChannel _channel;

	public List<RustPlayer> Members => Room.Players.Where( Has ).ToList();
	public bool Has( RustPlayer player ) => player.IsValid() && player.GameTeam == Id;

	/// <summary>A player of the room joins it, and leaves the one they were in.</summary>
	public bool Add( RustPlayer player )
	{
		if ( !Room.Has( player ) ) return false;
		player.SetGameTeam( Id, Color );
		return true;
	}
	/// <summary>A bot of the room joins it: its teammates see it as a player of the team (name, arrow, map, compass) and a "fighter" no longer shoots
	/// the team's other bots. <see cref="Members"/> only counts players.</summary>
	public bool Add( HostileBot bot )
	{
		if ( !bot.IsValid() || Rooms.Of( bot.GameObject ) != Room.Id ) return false;
		(bot.GameTeam, bot.GameTeamColor, bot.Team) = (Id, Color, Name);
		return true;
	}
	/// <summary>The match team these two players or bots have in common, 0: none. On every machine.</summary>
	internal static int Mates( GameObject a, GameObject b )
	{
		static int Team( Component c ) => c switch { RustPlayer p => p.GameTeam, HostileBot bot => bot.GameTeam, _ => 0 };
		var (x, y) = (BotFoe.Of( a ), BotFoe.Of( b ));
		return x != y && Team( x ) == Team( y ) ? Team( x ) : 0;
	}
	public void Remove( RustPlayer player )
	{
		if ( Has( player ) ) player.SetGameTeam( 0, "" );
	}
}

/// <summary>A fixed point of view for those who watch a match (<see cref="PluginRoom.Cameras"/>): where the eyes are, and their angles
/// (<paramref name="Pitch"/> positive downwards).</summary>
public record struct WatchCamera( Vector3 Position, float Pitch, float Yaw );
