namespace RustLegacy;

/// <summary>
/// Stack sizes changed by the mode (<see cref="BarricadeRules"/>), rl_stack_size and the plugins (<c>RustPlugin.SetStackSize</c>, which wins), written over
/// <see cref="ItemDefinition.MaxStack"/> so that every rule follows without asking here. The host decides what a slot takes; the players get the same sizes for what they read. A size
/// only limits what goes in: nothing ever trims a stack that is bigger already.
/// </summary>
public static class PluginStacks
{
	/// <summary>A container adds its slots up in an int.</summary>
	public const int Largest = 1_000_000;

	/// <summary>The items changed, with the game's size to put back.</summary>
	static readonly Dictionary<ItemDefinition, int> _game = new();
	/// <summary>The sizes the plugins set.</summary>
	static readonly Dictionary<ItemDefinition, int> _plugin = new();
	/// <summary>The sizes the server's mode sets instead of the game's; rl_stack_size multiplies them.</summary>
	static readonly Dictionary<ItemDefinition, int> _mode = new();
	static float _scale = 1f;

	/// <summary>The plugins' sizes, as the host sends them to the players: "itemId:size,itemId:size" (rl_stack_size is replicated by itself).</summary>
	public static string Line { get; private set; } = "";

	/// <summary>The game's size, whatever rl_stack_size and the plugins set: a custom item starts from it on every machine.</summary>
	public static int GameSize( ItemDefinition def ) => _game.GetValueOrDefault( def, def.MaxStack );

	/// <summary>An item with a state of its own (rounds, uses, wear, accessories): two of them in one stack would keep only one's.</summary>
	public static bool HasState( ItemDefinition def ) => def.LosesCondition || def.MaxUses > 0 || def.ClipSize > 0 || def.MaxModSlots > 0 || def.ArmorSlot != ArmorSlot.None;

	public static void Set( ItemDefinition def, int size )
	{
		_plugin[def] = Math.Clamp( size, 1, Largest );
		Apply( def );
		Line = string.Join( ',', _plugin.Select( p => $"{p.Key.ItemId}:{p.Value}" ) );
	}

	/// <summary>Every machine: the mode's size for this item, null for the game's.</summary>
	public static void SetMode( ItemDefinition def, int? size )
	{
		if ( size is { } s ) _mode[def] = s;
		else _mode.Remove( def );
		Apply( def );
	}

	/// <summary>Every machine: rl_stack_size times the game's size for what comes in quantities (<see cref="ItemDefinition.IsBulk"/>).</summary>
	public static void Scale( float scale, IEnumerable<ItemDefinition> items )
	{
		if ( scale == _scale || !items.Any() ) return;
		_scale = scale;
		foreach ( var def in items ) Apply( def );
	}

	static void Apply( ItemDefinition def )
	{
		_game.TryAdd( def, def.MaxStack );
		var game = _mode.GetValueOrDefault( def, _game[def] );
		def.MaxStack = _plugin.TryGetValue( def, out var size ) ? size
			: _scale != 1f && def.IsBulk ? Math.Clamp( (int)MathF.Round( game * _scale ), 1, Largest ) : game;
	}

	/// <summary>The plugin that set this one stops alone.</summary>
	public static void Unset( ItemDefinition def )
	{
		if ( !_plugin.Remove( def ) ) return;
		Apply( def );
		Line = string.Join( ',', _plugin.Select( p => $"{p.Key.ItemId}:{p.Value}" ) );
	}

	/// <summary>The plugins stop: rl_stack_size's sizes are back.</summary>
	public static void Clear()
	{
		var changed = _plugin.Keys.ToList();
		_plugin.Clear();
		foreach ( var def in changed ) Apply( def );
		Line = "";
	}

	/// <summary>Client: the host's sizes, each frame.</summary>
	public static void Load( string line )
	{
		line ??= "";
		if ( line == Line ) return;
		Clear();
		foreach ( var part in line.Split( ',', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var f = part.Split( ':' );
			if ( f.Length == 2 && int.TryParse( f[0], out var id ) && int.TryParse( f[1], out var size ) && ItemDatabase.Get( id ) is { } def ) Set( def, size );
		}
		Line = line;   // as received, even with an item unknown here: read once
	}
}
