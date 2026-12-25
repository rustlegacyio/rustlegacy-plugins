// AutoSplitter: the wood and the ore put in a furnace spread evenly over its slots. Each player turns it on or off for
// themselves in a small window (/autosplitter, or its tile in the plugin menu).
// 3 slots per item at most, and never the last 3 free ones: a furnace with no room loses what it makes. When room runs out all
// the same, split stacks go back together. It does not cook faster: a furnace melts one stack of each ore at a time.
// Campfires are left alone (each of their slots has its own use), and so is the furnace of a player who turned it off.
// Install: copy this file into the server's data folder, plugins/AutoSplitter.cs. Settings: plugins/config/AutoSplitter.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class AutoSplitterConfig
{
	/// <summary>For the players who never chose.</summary>
	public bool OnByDefault { get; set; } = true;
	public List<string> Items { get; set; } = new List<string> { "Wood", "Metal Ore", "Sulfur Ore" };
	/// <summary>Most slots one item is spread over.</summary>
	public int SlotsPerItem { get; set; } = 3;
	/// <summary>Free slots it leaves for the metal, the sulfur and the charcoal.</summary>
	public int KeepFree { get; set; } = 3;
}

public class AutoSplitterData
{
	/// <summary>SteamID → what they chose.</summary>
	public Dictionary<string, bool> On { get; set; } = new Dictionary<string, bool>();
}

public class AutoSplitter : RustPlugin
{
	const string Accent = "#ff9a3c";

	AutoSplitterConfig _config;
	AutoSplitterData _data;

	public override string Description => /*lang*/ "Wood and ore put in a furnace spread over its slots. /autosplitter";

	public override string TileNote( RustPlayer player ) => On( player.SteamId ) ? /*lang*/ "On" : /*lang*/ "Off";

	public override void OnLoaded()
	{
		_config = LoadConfig<AutoSplitterConfig>();
		_data = LoadData<AutoSplitterData>();
		AddCommand( "autosplitter", OnCommand, /*lang*/ "Wood and ore spread over the slots of your furnaces", false, "[on | off]" );
		AddTile( new PluginTile { Label = /*lang*/ "Furnace splitter", Command = "/autosplitter", Icon = "call_split", Category = "Bases and friends", Description = /*lang*/ "Wood and ore spread over the slots of a furnace" } );
	}

	bool On( string steamId ) => _data.On.ContainsKey( steamId ) ? _data.On[steamId] : _config.OnByDefault;

	/// <summary>A furnace whose owner did not turn this off.</summary>
	bool Handles( ItemContainer container )
	{
		var fire = container.Components.Get<FireContainer>();
		return fire != null && fire.IsFurnace && On( OwnerOf( container.GameObject ) );
	}

	bool Splits( ItemDefinition item )
	{
		foreach ( var name in _config.Items ) if ( string.Equals( name, item.DisplayTitle, StringComparison.OrdinalIgnoreCase ) ) return true;
		return false;
	}

	// ------------------------------------------------------------------ furnaces

	public override void OnItemStored( RustPlayer player, ItemContainer container, ItemDefinition item, int amount )
	{
		if ( !On( player.SteamId ) || !Splits( item ) || !Handles( container ) ) return;
		var slots = new List<int>();
		var free = new List<int>();
		var total = 0;
		for ( var i = 0; i < container.Slots.Count; i++ )
		{
			var stack = container.Get( i );
			if ( stack.IsEmpty ) free.Add( i );
			if ( stack.ItemId != item.ItemId || stack.Variant != item.VariantId ) continue;
			slots.Add( i );
			total += stack.Amount;
		}
		for ( var i = 0; i < free.Count - _config.KeepFree && slots.Count < _config.SlotsPerItem; i++ ) slots.Add( free[i] );

		// each slot gives what it has too much to those that miss some
		for ( var i = 0; i < slots.Count; i++ )
			for ( var j = 0; j < slots.Count; j++ )
			{
				var extra = container.Get( slots[i] ).Amount - Share( total, slots.Count, i );
				var missing = Share( total, slots.Count, j ) - container.Get( slots[j] ).Amount;
				if ( extra > 0 && missing > 0 ) MoveItem( container, slots[i], container, slots[j], Math.Min( extra, missing ) );
			}
		MakeRoom( container, _config.KeepFree );
	}

	/// <summary>Part of the slot number <paramref name="index"/>: the first ones take what does not divide.</summary>
	int Share( int total, int slots, int index ) => total / slots + (index < total % slots ? 1 : 0);

	/// <summary>The fire just took the last free slot: what it makes next would be lost.</summary>
	public override void OnContainerChanged( ItemContainer container )
	{
		if ( Handles( container ) ) MakeRoom( container, 1 );
	}

	/// <summary>Puts split stacks back together until this many slots are free.</summary>
	void MakeRoom( ItemContainer container, int wanted )
	{
		var free = 0;
		for ( var i = 0; i < container.Slots.Count; i++ ) if ( container.Get( i ).IsEmpty ) free++;
		while ( free < wanted && Join( container ) ) free++;
	}

	/// <summary>Empties a slot onto the other stacks of the same item; false: no item fits in fewer slots.</summary>
	bool Join( ItemContainer container )
	{
		for ( var i = container.Slots.Count - 1; i >= 0; i-- )
		{
			var stack = container.Get( i );
			if ( stack.IsEmpty || stack.Definition == null || !Splits( stack.Definition ) ) continue;
			var room = 0;
			for ( var j = 0; j < container.Slots.Count; j++ )
			{
				var other = container.Get( j );
				if ( j != i && other.ItemId == stack.ItemId && other.Variant == stack.Variant ) room += stack.Definition.MaxStack - other.Amount;
			}
			if ( room >= stack.Amount ) return MoveItem( container, i, container ) > 0;
		}
		return false;
	}

	// ------------------------------------------------------------------ window

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Arg( 0 ) == "on" || cmd.Arg( 0 ) == "off" )
		{
			_data.On[p.SteamId] = cmd.Arg( 0 ) == "on";
			SaveData( _data );
		}
		var on = On( p.SteamId );
		var items = new List<string>();
		foreach ( var name in _config.Items ) items.Add( Lang.Name( name ) );
		var menu = new PluginMenu { Title = /*lang*/ "Furnace splitter", Icon = "call_split", Color = Accent, KeepOpen = true,
			Text = Lang.Msg( "{0}: what you put in a furnace spreads over its slots. Some stay free for what comes out, and it cooks at the same speed.", Lang.List( items ) ) };
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Your furnaces", Value = on ? /*lang*/ "On" : /*lang*/ "Off", Icon = on ? "check_circle" : "cancel", Color = on ? "#9be15d" : "#ff5a4d" } );
		menu.Buttons.Add( new PluginMenuButton { Label = on ? /*lang*/ "Turn off" : /*lang*/ "Turn on", Icon = on ? "close" : "check", Command = on ? "/autosplitter off" : "/autosplitter on" } );
		ShowMenu( p, menu );
	}
}
