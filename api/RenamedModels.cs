namespace RustLegacy;

/// <summary>
/// Models of the game whose file changed name. A model whose bones change order needs a new one: a game still on the version before
/// keeps the model it has in memory under the old name, and draws the skin a newer server sends it on the wrong bones
/// (docs/moteur-sbox.md, <c>rl_bone_orders</c>). Plugins keep asking for the old name. Pure logic, tested by PluginContentTests.
/// </summary>
public static class RenamedModels
{
	public const string Player = "models/legacy/player/player_v2.vmdl";

	static readonly Dictionary<string, string> Names = new( StringComparer.OrdinalIgnoreCase )
	{
		["models/legacy/player/player.vmdl"] = Player,   // 3.6.0
	};

	/// <summary>The path to load for the one asked: the same, unless the game renamed it.</summary>
	public static string Now( string asset ) => asset is not null && Names.TryGetValue( asset.Replace( '\\', '/' ).Trim(), out var now ) ? now : asset;
}
