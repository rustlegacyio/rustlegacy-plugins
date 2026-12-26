namespace RustLegacy;

/// <summary>A recipe a server plugin defines (<see cref="RustPlugin.DefineRecipe"/>), sent to every player as JSON.</summary>
public sealed class PluginRecipe
{
	/// <summary>What it makes: a game item by its name ("M4") or a custom item by its id. A game item that already has a recipe
	/// gets this one instead.</summary>
	public string Result { get; set; } = "";
	public int Amount { get; set; } = 1;
	/// <summary>Item name (or custom item id) → amount.</summary>
	public Dictionary<string, int> Ingredients { get; set; } = new();
	/// <summary>Seconds; 0: the replaced recipe's, or 1.</summary>
	public float Duration { get; set; }
	public bool Workbench { get; set; }
	/// <summary>Every player knows it, without a blueprint.</summary>
	public bool KnownByDefault { get; set; }
}

/// <summary>
/// Recipes of the server's plugins, over the game's (<see cref="ItemDatabase.Blueprints"/> asks here): a replaced game recipe
/// keeps its BlueprintId, so the players who knew it still do; a new one gets a stable id from its result. The .rlbp
/// resources are never changed. Cleared when the plugins restart (they define theirs again in OnLoaded); clients rebuild
/// theirs from <see cref="RustPlayer.PluginRecipes"/>.
/// </summary>
public static class PluginRecipes
{
	const string RemovePrefix = "remove:";
	static readonly Dictionary<int, BlueprintDefinition> _byId = new();
	static readonly HashSet<int> _removed = new();
	static readonly Dictionary<string, string> _lines = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>Changes with every definition or removal: the crafting window redraws.</summary>
	public static int Revision { get; private set; }

	/// <summary>What the host sends to players: a recipe as JSON, or "remove:Item".</summary>
	public static IEnumerable<string> Json => _lines.Values;

	/// <summary>Stable id of a new recipe: a hash of "recipe:" and its result, like the game's own ids.</summary>
	public static int IdOf( string result ) => ItemVariants.IdOf( "recipe:" + result );

	/// <summary>The recipe of a custom item (<see cref="ItemStack.Variant"/>), what its blueprint teaches (<see cref="PluginItem.Teaches"/>).</summary>
	public static int IdOfVariant( int variant ) => IdOf( $"variant:{variant}" );

	/// <summary>The item a recipe is about, whatever name the plugin used for it (id or shown name of a custom item).</summary>
	static string KeyOf( ItemDefinition def ) => def.VariantId != 0 ? $"variant:{def.VariantId}" : def.Title;

	static ItemDefinition Find( string name ) => string.IsNullOrWhiteSpace( name ) ? null : ItemVariants.Find( name ) ?? ItemDatabase.Find( name.Trim() );

	/// <summary>The game's own recipe for this item (not for a custom item, which has none).</summary>
	static BlueprintDefinition GameRecipe( ItemDefinition def ) => def is null || def.VariantId != 0 ? null : ItemDatabase.GameBlueprints.FirstOrDefault( b => b.Result == def );

	/// <summary>The game itself gives everyone this recipe, whatever a plugin made of it: a plugin that takes starting recipes back from the
	/// players (Archipelago) leaves the bots theirs.</summary>
	public static bool GameKnows( int blueprintId ) => ItemDatabase.GameBlueprints.Any( b => b.BlueprintId == blueprintId && b.KnownByDefault );

	/// <summary>A plugin wrote the recipe of this item.</summary>
	public static bool Defines( ItemDefinition def ) => def is not null && _byId.Values.Any( b => b.Result == def );

	/// <summary>False: a wrong name, said in the console; nothing changed.</summary>
	public static bool Define( PluginRecipe r )
	{
		if ( r is null ) return false;
		var result = Find( r.Result );
		if ( result is null ) { Log.Warning( $"[Plugins] recipe {r.Result}: no item called '{r.Result}'" ); return false; }
		var ingredients = new List<Ingredient>();
		foreach ( var (name, amount) in r.Ingredients ?? new() )
		{
			var def = Find( name );
			if ( def is null ) { Log.Warning( $"[Plugins] recipe {r.Result}: no item called '{name}'" ); return false; }
			ingredients.Add( new Ingredient { Item = def, Amount = Math.Max( 1, amount ) } );
		}
		var game = GameRecipe( result );
		var key = KeyOf( result );
		var id = game?.BlueprintId ?? IdOf( key );
		_byId[id] = new BlueprintDefinition
		{
			BlueprintId = id,
			Title = game?.Title ?? result.DisplayTitle,
			Result = result,
			ResultAmount = Math.Max( 1, r.Amount ),
			Duration = r.Duration > 0f ? r.Duration : game?.Duration ?? 1f,
			RequireWorkbench = r.Workbench,
			KnownByDefault = r.KnownByDefault,
			Ingredients = ingredients,
		};
		_removed.Remove( id );
		_lines.Remove( RemovePrefix + key );
		_lines[key] = Sandbox.Json.Serialize( r );
		Revision++;
		return true;
	}

	/// <summary>The item can no longer be crafted (its game recipe, or a plugin's).</summary>
	public static void Remove( string result )
	{
		var def = Find( result );
		if ( def is null ) { Log.Warning( $"[Plugins] recipe {result}: no item called '{result}'" ); return; }
		var key = KeyOf( def );
		var id = GameRecipe( def )?.BlueprintId ?? IdOf( key );
		_byId.Remove( id );
		_removed.Add( id );
		_lines.Remove( key );
		_lines[RemovePrefix + key] = RemovePrefix + result;
		Revision++;
	}

	/// <summary>The plugin that defined or removed this one stops alone: the game's recipe is back, a custom item's is gone.</summary>
	public static void Forget( ItemDefinition result )
	{
		var key = KeyOf( result );
		var id = GameRecipe( result )?.BlueprintId ?? IdOf( key );
		_byId.Remove( id );
		_removed.Remove( id );
		_lines.Remove( key );
		_lines.Remove( RemovePrefix + key );
		Revision++;
	}

	public static void Clear()
	{
		if ( _byId.Count == 0 && _removed.Count == 0 ) return;
		_byId.Clear();
		_removed.Clear();
		_lines.Clear();
		Revision++;
	}

	/// <summary>Client: the host's recipes, all again (items they name may have arrived since).</summary>
	public static void LoadJson( IEnumerable<string> lines )
	{
		Clear();
		foreach ( var line in lines )
		{
			if ( line.StartsWith( RemovePrefix ) ) { Remove( line[RemovePrefix.Length..] ); continue; }
			try { Define( Sandbox.Json.Deserialize<PluginRecipe>( line ) ); }
			catch ( Exception e ) { Log.Warning( $"[Plugins] bad recipe definition: {e.Message}" ); }
		}
		Revision++;
	}

	/// <summary>The game's recipes with the plugins' replacements and removals, then the plugins' new ones.</summary>
	public static IEnumerable<BlueprintDefinition> Apply( IEnumerable<BlueprintDefinition> game )
	{
		if ( _byId.Count == 0 && _removed.Count == 0 )
		{
			foreach ( var bp in game ) yield return bp;
			yield break;
		}
		var seen = new HashSet<int>();
		foreach ( var bp in game )
		{
			seen.Add( bp.BlueprintId );
			if ( _removed.Contains( bp.BlueprintId ) ) continue;
			yield return _byId.GetValueOrDefault( bp.BlueprintId ) ?? bp;
		}
		foreach ( var (id, bp) in _byId )
			if ( !seen.Contains( id ) ) yield return bp;
	}

	public static BlueprintDefinition Get( int id, BlueprintDefinition game ) =>
		_removed.Contains( id ) ? null : _byId.GetValueOrDefault( id ) ?? game;

	/// <summary>A recipe as a plugin writes it, to copy and change (<see cref="RustPlugin.RecipeOf"/>).</summary>
	public static PluginRecipe Describe( BlueprintDefinition bp ) => bp is null ? null : new PluginRecipe
	{
		Result = bp.Result?.DisplayTitle ?? "",
		Amount = bp.ResultAmount,
		Ingredients = bp.Ingredients.Where( i => i.Item is not null ).GroupBy( i => i.Item.DisplayTitle ).ToDictionary( g => g.Key, g => g.Sum( i => i.Amount ) ),
		Duration = bp.Duration,
		Workbench = bp.RequireWorkbench,
		KnownByDefault = bp.KnownByDefault,
	};
}
