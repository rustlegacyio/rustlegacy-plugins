namespace RustLegacy;

/// <summary>
/// A chat channel, host only: a tab only its members see (<see cref="RustPlugin.CreateChannel"/>). Those of a room and of a
/// team (<see cref="PluginRoom.Channel"/>, <see cref="PluginTeam.Channel"/>) follow their players: Add and Remove do nothing there. In Vanilla the
/// chat has no tabs: only <see cref="Say"/> gets there.
/// </summary>
public sealed class PluginChannel
{
	[SkipHotload]
	static readonly List<PluginChannel> Open = new();
	[SkipHotload]
	static int _last;

	internal static PluginChannel Create( RustPlugin plugin, string name, string color )
	{
		name = Clean( name );
		if ( Open.FirstOrDefault( c => c.Plugin == plugin && c.Name == name ) is { } open ) return open;
		var channel = new PluginChannel { Key = $"c{++_last}", Plugin = plugin, Name = name, Color = HudLook.Hex( color ) };
		Open.Add( channel );
		return channel;
	}

	static string Clean( string name )
	{
		name = RichChat.Strip( name ?? "" ).Replace( '\t', ' ' ).Replace( '\n', ' ' ).Trim();
		return name.Length == 0 ? /*lang*/ "Channel" : name.Length > 16 ? name[..16] : name;
	}

	internal static void Forget() => Open.Clear();
	internal static void Forget( RustPlugin plugin ) => Open.RemoveAll( c => c.Plugin == plugin );
	internal static PluginChannel Find( string key ) => Open.FirstOrDefault( c => c.Key == key );
	internal static List<PluginChannel> Of( RustPlayer player ) => Open.Where( c => c.Has( player ) ).ToList();

	public string Key { get; internal init; }
	internal RustPlugin Plugin { get; init; }
	/// <summary>The tab's name, 16 characters at most.</summary>
	public string Name { get; internal init; } = "";
	/// <summary>"#rrggbb".</summary>
	public string Color { get; init; } = "#ffffff";

	/// <summary>The players of a room or of a team; null: those added, by SteamID so that a reconnection changes nothing.</summary>
	internal Func<List<RustPlayer>> Follows { get; init; }
	readonly HashSet<string> _added = new();

	/// <summary>Its members online.</summary>
	public List<RustPlayer> Members => Follows?.Invoke() ?? Plugin.Scene?.GetAllComponents<RustPlayer>().Where( Has ).ToList() ?? new();
	public bool Has( RustPlayer player ) => player.IsValid() && (Follows?.Invoke().Contains( player ) ?? _added.Contains( player.SteamId ?? "" ));

	/// <summary>The player sees the tab and writes in it. They stay a member if they reconnect, until the plugins restart.</summary>
	public void Add( RustPlayer player )
	{
		if ( Follows is null && player.IsValid() && !string.IsNullOrEmpty( player.SteamId ) && _added.Add( player.SteamId ) ) PluginHost.SyncSoon();
	}
	public void Remove( RustPlayer player )
	{
		if ( player.IsValid() ) Remove( player.SteamId );
	}
	public void Remove( string steamId )
	{
		if ( Follows is null && _added.Remove( steamId ?? "" ) ) PluginHost.SyncSoon();
	}
	/// <summary>A line from the plugin in this tab, rich text as in Reply.</summary>
	public void Say( string text )
	{
		foreach ( var p in Members ) p.PluginChannelSay( Key, Name, Color, text );
	}
	/// <summary>Closes the tab; that of a room or a team closes with them.</summary>
	public void Close()
	{
		if ( Open.Remove( this ) ) PluginHost.SyncSoon();
	}
}
