namespace RustLegacy;

/// <summary>For the shared scripts of a Workshop addon, on the player's PC: values from the server plugin of the same addon, and messages to it
/// (<see cref="RustPlugin.SendToClient"/>, <see cref="RustPlugin.OnClientMessage"/>). Promised to addon authors, as <see cref="RustPlugin"/> is.</summary>
public static class PluginLink
{
	/// <summary>The last value <paramref name="plugin"/> sent under <paramref name="key"/>, null when there is none: that plugin does not run here.</summary>
	public static string Get( string plugin, string key ) => RustPlayer.Local?.PluginData( $"{plugin}.{key}" );

	/// <summary>Calls the plugin's OnClientMessage on the server. Nothing happens if it does not run there.</summary>
	public static void Send( string plugin, string key, string value = "" ) => RustPlayer.Local?.RequestPluginMessage( plugin, key, value );
}
