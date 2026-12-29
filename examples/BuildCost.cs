// BuildCost: what a base cost to build. Look at a building and type /buildcost for the whole building, or mark an area:
// /buildcost 1 and /buildcost 2 where you look, at two opposite corners, and everything in between is counted, from the
// ground up to 30 m. /buildcost radius 20 counts around you, /buildcost mine everything you placed. What was counted
// glows for a few seconds, and the chat lists the pieces and objects, what they are made of, and the raw resources.
// Players count only what they or their team placed (OnlyOwn); admins count everything.
// It shows PlacedIn, PlacedNear, BuildingOf, PlacedBy, PlacedItem, RecipeOf, SetGlow and SetMarker.
// Install: copy this file into the server's data folder, plugins/BuildCost.cs. It does not come with the game.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class BuildCostConfig
{
	/// <summary>Only admins may use /buildcost.</summary>
	public bool AdminOnly { get; set; } = false;
	/// <summary>Players count only what they or their team placed; the rest is left out, and said so. Admins count everything.</summary>
	public bool OnlyOwn { get; set; } = true;
	/// <summary>How far a marked area reaches above its highest corner, in meters (and 3 m below its lowest).</summary>
	public float HeightMeters { get; set; } = 30f;
	/// <summary>The largest /buildcost radius, in meters.</summary>
	public float MaxRadius { get; set; } = 60f;
	/// <summary>Seconds what was counted glows, and the corners stay marked. 0: no glow.</summary>
	public float GlowSeconds { get; set; } = 15f;
	/// <summary>At most this many pieces and objects glow at once, the nearest first.</summary>
	public int GlowMax { get; set; } = 150;
}

public class BuildCost : RustPlugin
{
	public override string Description => "What your base cost to build: look at it, or mark an area. /buildcost";

	BuildCostConfig _config;
	/// <summary>SteamID → first corner of the area they mark.</summary>
	readonly Dictionary<string, Vector3> _first = new Dictionary<string, Vector3>();
	/// <summary>SteamID → second corner.</summary>
	readonly Dictionary<string, Vector3> _second = new Dictionary<string, Vector3>();
	/// <summary>SteamID → how many glows they have now.</summary>
	readonly Dictionary<string, int> _glows = new Dictionary<string, int>();
	/// <summary>SteamID → number of their last count: an older timer leaves a newer glow alone.</summary>
	readonly Dictionary<string, int> _shown = new Dictionary<string, int>();
	/// <summary>Item → the raw resources in one of it, for the count under way (a plugin may change recipes between two).</summary>
	readonly Dictionary<string, Dictionary<string, float>> _raw = new Dictionary<string, Dictionary<string, float>>();

	public override void OnLoaded()
	{
		_config = LoadConfig<BuildCostConfig>();
		AddCommand( "buildcost", OnBuildCost, "What a base cost to build: look at it, or mark an area", _config.AdminOnly, "1 | 2 | radius <m> | mine | clear" );
	}

	public override void OnPlayerDisconnected( RustPlayer player )
	{
		_first.Remove( player.SteamId );
		_second.Remove( player.SteamId );
		_glows.Remove( player.SteamId );
		_shown.Remove( player.SteamId );
	}

	void OnBuildCost( ChatCommand cmd )
	{
		var player = cmd.Player;
		var arg = cmd.Arg( 0 );
		if ( arg == "1" || arg == "2" ) { Mark( player, arg == "1" ); return; }
		if ( arg == "clear" ) { Clear( player ); Reply( player, "Selection cleared." ); return; }
		if ( arg == "mine" ) { Count( player, PlacedBy( player.SteamId ), "Everything you placed" ); return; }
		if ( arg == "radius" || arg == "r" )
		{
			float meters = 20f;
			// a failed TryParse writes 0, and "nan" parses: back to the default
			if ( cmd.Args.Length > 1 && (!float.TryParse( cmd.Args[1], out meters ) || !(meters > 0f)) ) meters = 20f;
			meters = MathF.Max( 1f, MathF.Min( meters, _config.MaxRadius ) );
			Count( player, PlacedNear( player.WorldPosition, meters ), $"Within {meters:0} m of you" );
			return;
		}

		var target = Aimed( player, 10f );
		var building = target != null ? BuildingOf( target ) : new List<GameObject>();
		if ( building.Count > 0 ) { Count( player, building, "This building" ); return; }
		Help( player );
	}

	void Help( RustPlayer player )
	{
		Reply( player, new PluginChat()
			.Text( "Look at a building and type /buildcost, or mark an area at two opposite corners: " )
			.Button( "Corner 1", "/buildcost 1", "looks_one", "Where you look" )
			.Text( " " )
			.Button( "Corner 2", "/buildcost 2", "looks_two", "Where you look" )
			.Text( " " )
			.Button( "Around me", "/buildcost radius 20", "radar", "Within 20 m" )
			.Text( " " )
			.Button( "All mine", "/buildcost mine", "home", "Everything you placed" ) );
	}

	// ------------------------------------------------------------------ the area

	void Mark( RustPlayer player, bool first )
	{
		var aim = Aim( player, 100f );
		var point = aim != null ? aim.Point : player.WorldPosition;
		if ( first ) _first[player.SteamId] = point;
		else _second[player.SteamId] = point;
		ShowCorners( player );

		if ( !_first.ContainsKey( player.SteamId ) || !_second.ContainsKey( player.SteamId ) )
		{
			Reply( player, new PluginChat().Text( $"Corner {(first ? 1 : 2)} marked. Now the opposite one: " )
				.Button( first ? "Corner 2" : "Corner 1", first ? "/buildcost 2" : "/buildcost 1", first ? "looks_two" : "looks_one" ) );
			return;
		}

		var a = _first[player.SteamId];
		var b = _second[player.SteamId];
		// the corners are usually on the ground: the area goes from just under the lower one to the roof
		var low = new Vector3( a.x, a.y, MathF.Min( a.z, b.z ) - 3f * 39.37f );
		var high = new Vector3( b.x, b.y, MathF.Max( a.z, b.z ) + _config.HeightMeters * 39.37f );
		var width = MathF.Abs( a.x - b.x ) / 39.37f;
		var length = MathF.Abs( a.y - b.y ) / 39.37f;
		Count( player, PlacedIn( low, high ), $"The area of {width:0} × {length:0} m" );
	}

	void ShowCorners( RustPlayer player )
	{
		if ( _first.ContainsKey( player.SteamId ) ) SetMarker( player, "c1", _first[player.SteamId], "Corner 1", "crop_free", "#7fd34e" );
		if ( _second.ContainsKey( player.SteamId ) ) SetMarker( player, "c2", _second[player.SteamId], "Corner 2", "crop_free", "#7fd34e" );
	}

	/// <summary>Markers and glow go; the corners are kept, so moving one counts again with the other.</summary>
	void Hide( RustPlayer player )
	{
		// a corner alone still waits for the opposite one: its marker stays
		if ( _first.ContainsKey( player.SteamId ) == _second.ContainsKey( player.SteamId ) )
		{
			RemoveMarker( player, "c1" );
			RemoveMarker( player, "c2" );
		}
		Unglow( player );
	}

	void Clear( RustPlayer player )
	{
		_first.Remove( player.SteamId );
		_second.Remove( player.SteamId );
		Hide( player );
	}

	// ------------------------------------------------------------------ the count

	void Count( RustPlayer player, List<GameObject> placed, string what )
	{
		var mine = new HashSet<string>();
		mine.Add( player.SteamId );
		foreach ( var mate in TeamOf( player.SteamId ) ) mine.Add( mate );
		var everything = !_config.OnlyOwn || IsAdmin( player );

		var items = new Dictionary<string, int>();
		var counted = new List<GameObject>();
		int pieces = 0, objects = 0, others = 0;
		foreach ( var p in placed )
		{
			var item = PlacedItem( p );
			if ( item == null ) continue;
			if ( !everything && !mine.Contains( OwnerOf( p ) ) ) { others++; continue; }
			counted.Add( p );
			if ( p.Components.Get<StructurePiece>() != null ) pieces++;
			else objects++;
			var name = item.DisplayTitle;
			items[name] = (items.ContainsKey( name ) ? items[name] : 0) + 1;
		}

		var leftOut = others > 0 ? $" ({others} of other players left out)" : "";
		if ( counted.Count == 0 )
		{
			Reply( player, $"{what}: nothing of yours to count{leftOut}." );
			Glow( player, counted );   // nothing to light, but its timer takes the corner markers away
			return;
		}

		// what each piece is crafted from, then all the way down to what is gathered
		_raw.Clear();
		var made = new Dictionary<string, float>();
		var raw = new Dictionary<string, float>();
		foreach ( var name in new List<string>( items.Keys ) )
		{
			var recipe = RecipeOf( name );
			if ( recipe != null && recipe.Amount > 0 )
				foreach ( var part in new List<string>( recipe.Ingredients.Keys ) )
					Add( made, part, recipe.Ingredients[part] * items[name] / (float)recipe.Amount );
			var inOne = RawIn( name, 0 );
			foreach ( var res in new List<string>( inOne.Keys ) ) Add( raw, res, inOne[res] * items[name] );
		}

		Reply( player, new PluginChat().Text( what + ": ", "#ffcc00", true )
			.Text( $"{pieces} building pieces, {objects} objects{leftOut}." ) );
		Reply( player, Line( "Built: ", items ) );
		if ( made.Count > 0 && !Same( made, raw ) ) Reply( player, Line( "Crafted from: ", Rounded( made ) ) );
		Reply( player, Line( "Raw cost: ", Rounded( raw ) ) );
		Glow( player, counted );
	}

	/// <summary>The resources gathered to make one of this item, by the recipes of this server; an item without a recipe is itself.</summary>
	Dictionary<string, float> RawIn( string item, int depth )
	{
		if ( _raw.ContainsKey( item ) ) return _raw[item];
		var result = new Dictionary<string, float>();
		var recipe = depth > 8 ? null : RecipeOf( item );   // 8: a plugin's recipe that goes round in a circle
		if ( recipe == null || recipe.Amount <= 0 || recipe.Ingredients.Count == 0 ) result[item] = 1f;
		else
			foreach ( var part in new List<string>( recipe.Ingredients.Keys ) )
			{
				var each = recipe.Ingredients[part] / (float)recipe.Amount;
				var below = RawIn( part, depth + 1 );
				foreach ( var res in new List<string>( below.Keys ) ) Add( result, res, below[res] * each );
			}
		_raw[item] = result;
		return result;
	}

	void Add( Dictionary<string, float> to, string item, float amount ) => to[item] = (to.ContainsKey( item ) ? to[item] : 0f) + amount;

	/// <summary>Amounts rounded up: 2.5 Low Quality Metal still takes 3.</summary>
	Dictionary<string, int> Rounded( Dictionary<string, float> amounts )
	{
		var result = new Dictionary<string, int>();
		foreach ( var item in new List<string>( amounts.Keys ) ) result[item] = (int)MathF.Ceiling( amounts[item] - 0.001f );
		return result;
	}

	/// <summary>The pieces are made straight from raw resources: one line is enough.</summary>
	bool Same( Dictionary<string, float> a, Dictionary<string, float> b )
	{
		if ( a.Count != b.Count ) return false;
		foreach ( var item in new List<string>( a.Keys ) ) if ( !b.ContainsKey( item ) ) return false;
		return true;
	}

	/// <summary>A chat line of item pictures, the largest amounts first.</summary>
	PluginChat Line( string title, Dictionary<string, int> items )
	{
		var line = new PluginChat().Text( title, "#cfcfcf", true );
		var order = new List<string>( items.Keys );
		var sorted = order.OrderByDescending( k => items[k] ).ToList();
		foreach ( var item in sorted ) line.Item( item, items[item] ).Text( "  " );
		return line;
	}

	// ------------------------------------------------------------------ the glow

	void Glow( RustPlayer player, List<GameObject> counted )
	{
		Unglow( player );
		if ( _config.GlowSeconds <= 0f ) { Hide( player ); return; }
		var from = player.WorldPosition;
		var nearest = counted.OrderBy( g => g.WorldPosition.Distance( from ) ).Take( Math.Max( 0, _config.GlowMax ) ).ToList();
		var glow = new PluginGlow { Color = "#7fd34e", ThroughWalls = true, Opacity = 0.8f, Meters = 120f };
		for ( var i = 0; i < nearest.Count; i++ ) SetGlow( player, $"g{i}", nearest[i], glow );
		_glows[player.SteamId] = nearest.Count;

		var id = player.SteamId;
		var number = (_shown.ContainsKey( id ) ? _shown[id] : 0) + 1;
		_shown[id] = number;
		After( _config.GlowSeconds, () =>
		{
			if ( !_shown.ContainsKey( id ) || _shown[id] != number ) return;   // counted again since
			var p = FindPlayer( id );
			if ( p != null ) Hide( p );
		} );
	}

	void Unglow( RustPlayer player )
	{
		var count = _glows.ContainsKey( player.SteamId ) ? _glows[player.SteamId] : 0;
		for ( var i = 0; i < count; i++ ) RemoveGlow( player, $"g{i}" );
		_glows.Remove( player.SteamId );
	}
}
