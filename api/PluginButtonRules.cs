namespace RustLegacy;

/// <summary>Who has a "Server plugin key N" (<see cref="RustPlugin.SetButton"/>) when two plugins want it: the first to ask, except that the
/// mini-game the player is in takes it while its button is there (Kits held N for everyone, and "Back to the last checkpoint" had no key in a race).
/// No engine type: tools/tests/PluginContentTests.</summary>
public static class PluginButtonRules
{
	/// <summary>The key a button gets, and whether it goes back to the end of the list: the last button with a key is the one that runs.</summary>
	/// <param name="buttons">What the player has, in order; an id is "Plugin.id".</param>
	/// <param name="game">The plugin whose mini-game or room the player is in; empty: none.</param>
	public static (int Key, bool Last) Take( IReadOnlyList<(string Id, int Key)> buttons, string plugin, string id, int key, string game )
	{
		if ( key <= 0 ) return (0, false);
		var own = $"{plugin}.{id}";
		var (mine, others, fromGame) = (-1, -1, true);
		for ( var i = 0; i < buttons.Count; i++ )
		{
			if ( buttons[i].Id == own ) mine = i;
			else if ( buttons[i].Key == key ) (others, fromGame) = (i, fromGame && Of( buttons[i].Id, game ));
		}
		if ( others < 0 ) return (key, false);
		if ( plugin == game ) return (key, mine >= 0 && mine < others);
		// a button set again during a game keeps the key it had: the game's own goes away with it
		return (fromGame && mine >= 0 && mine < others && buttons[mine].Key == key ? key : 0, false);
	}

	/// <summary>The button that runs when the key is pressed; -1: none.</summary>
	public static int Holder( IReadOnlyList<int> keys, int key )
	{
		for ( var i = keys.Count - 1; i >= 0; i-- )
			if ( key > 0 && keys[i] == key ) return i;
		return -1;
	}

	static bool Of( string id, string plugin ) => !string.IsNullOrEmpty( plugin ) && id.StartsWith( plugin + ".", StringComparison.Ordinal );
}
