// Backpack: 12 more slots for everyone, opened with /backpack or the "Backpack" button of the inventory screen. Give the
// backpack.large permission for 24 slots, backpack.huge for 36 (Groups.cs, or the server's permissions).
// When its owner dies, what it holds falls next to their bag (DropOnDeath), also when they are killed in their sleep. It does not
// open during a raid block (RaidBlock.cs) nor in a mini-game (Arena, Duel...). A wipe of the world empties every backpack.
//   /backpack    open it
// Settings: plugins/config/Backpack.json. Contents: plugins/data/Backpack.json, written at each change.
// Install: copy this file into the server's data folder, plugins/Backpack.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class BackpackConfig
{
	public int Slots { get; set; } = 12;
	/// <summary>With the backpack.large permission. 40 at most.</summary>
	public int LargeSlots { get; set; } = 24;
	/// <summary>With the backpack.huge permission. 40 at most.</summary>
	public int HugeSlots { get; set; } = 36;
	/// <summary>false: kept through death.</summary>
	public bool DropOnDeath { get; set; } = true;
	/// <summary>How long a fallen backpack stays on the ground.</summary>
	public float BagMinutes { get; set; } = 30f;
	/// <summary>Items that do not go in: "Explosive Charge".</summary>
	public List<string> BannedItems { get; set; } = new List<string>();
	/// <summary>A wipe of the world empties the backpacks. Dedicated servers and solo games; lobbies keep them.</summary>
	public bool ClearOnWipe { get; set; } = true;
	/// <summary>A small bag on the back of the players who carry something in theirs.</summary>
	public bool ShowOnBack { get; set; } = false;
}

public class BackpackData
{
	/// <summary>SteamID → contents; nobody with an empty backpack.</summary>
	public Dictionary<string, List<WorldSave.SlotData>> Packs { get; set; } = new Dictionary<string, List<WorldSave.SlotData>>();
	/// <summary>The world these things come from (WorldSave.LastWipe); -1: not known yet.</summary>
	public long Wipe { get; set; } = -1;
}

public class Backpack : RustPlugin
{
	const string Brown = "#d9a566";

	public override string Description => /*lang*/ "12 to 36 more slots, dropped next to your bag when you die. /backpack";

	BackpackConfig _config;
	BackpackData _data;
	int _count;
	/// <summary>SteamID → the box now open. A box closed earlier can no longer write anything.</summary>
	readonly Dictionary<string, string> _open = new Dictionary<string, string>();
	/// <summary>SteamID → the bag on their back.</summary>
	readonly Dictionary<string, GameObject> _props = new Dictionary<string, GameObject>();

	public override void OnLoaded()
	{
		_config = LoadConfig<BackpackConfig>();
		_data = LoadData<BackpackData>();
		RegisterPermission( "backpack.large" );
		RegisterPermission( "backpack.huge" );
		AddCommand( "backpack", OnBackpack, /*lang*/ "Open your backpack" );
		AddTile( new PluginTile { Label = /*lang*/ "Backpack", Command = "/backpack", Icon = "backpack", Category = "Bases and friends" } );
		foreach ( var p in Players ) Welcome( p );
		Every( 5f, CheckWipe );
	}

	public override void OnPlayerConnected( RustPlayer player ) => Welcome( player );
	public override void OnPlayerRespawned( RustPlayer player ) => Dress( player );

	void Welcome( RustPlayer p )
	{
		SetButton( p, "open", /*lang*/ "Backpack", "/backpack" );
		Dress( p );
	}

	public override void OnPlayerDisconnected( RustPlayer player )
	{
		Close( player );
		Undress( player.SteamId );
	}

	/// <summary>Closes their backpack: its last change is in _data when this returns, and nothing can change it afterwards.</summary>
	void Close( RustPlayer p )
	{
		if ( !_open.ContainsKey( p.SteamId ) ) return;
		CloseBox( p );
		_open.Remove( p.SteamId );
	}

	// ------------------------------------------------------------------ open and save

	int SlotsOf( string id )
	{
		var slots = _config.Slots;
		if ( HasPermission( id, "backpack.large" ) ) slots = Math.Max( slots, _config.LargeSlots );
		if ( HasPermission( id, "backpack.huge" ) ) slots = Math.Max( slots, _config.HugeSlots );
		// a lost permission never eats what is in the last slots
		if ( _data.Packs.ContainsKey( id ) ) foreach ( var s in _data.Packs[id] ) slots = Math.Max( slots, s.Slot + 1 );
		return Math.Clamp( slots, 1, 40 );
	}

	void OnBackpack( ChatCommand cmd )
	{
		var p = cmd.Player;
		var id = p.SteamId;
		Close( p );
		CheckWipe();
		if ( p.IsDead ) return;
		if ( Playing( p ) != "" ) { Notify( p, /*lang*/ "No backpack during a game" ); return; }
		if ( RoomOf( p ) != null ) { Notify( p, /*lang*/ "Your backpack is on the main island" ); return; }   // a second island is another life
		int blocked = 0;
		int.TryParse( CallPlugin( "RaidBlock", "blocked", id ) ?? "0", out blocked );
		if ( blocked > 0 )
		{
			Notify( p, new PluginNotice { Id = "blocked", Title = /*lang*/ "Backpack", Text = Lang.Msg( "Raid block: {0} left", $"{blocked / 60}:{blocked % 60:00}" ), Icon = "lock", Color = "#ff7a6b", Seconds = 4 } );
			return;
		}
		_count++;
		_open[id] = $"{id}#{_count}";
		if ( !OpenBox( p, _open[id], /*lang*/ "Backpack", SlotsOf( id ), _data.Packs.ContainsKey( id ) ? _data.Packs[id] : null ) ) _open.Remove( id );
		else PlaySound( p, "plugin_bag" );
	}

	public override void OnBoxChanged( RustPlayer player, string id, List<WorldSave.SlotData> contents )
	{
		// the owner is read from the box: the player may be leaving
		var owner = id.Split( '#' )[0];
		if ( !_open.ContainsKey( owner ) || _open[owner] != id ) return;
		var kept = new List<WorldSave.SlotData>();
		var refused = new List<WorldSave.SlotData>();
		foreach ( var s in contents )
		{
			if ( Banned( s ) && player.IsValid() ) refused.Add( s );
			else kept.Add( s );
		}
		if ( kept.Count > 0 ) _data.Packs[owner] = kept;
		else _data.Packs.Remove( owner );
		SaveData( _data );
		SaveWorldSoon();   // the inventory too, or a crash within the minute keeps the item on both sides
		if ( !player.IsValid() ) return;
		if ( refused.Count > 0 )
		{
			// out of the data, then out of the box (it closes), then back in their hands
			Close( player );
			foreach ( var s in refused ) GiveBack( player, s );
			Notify( player, new PluginNotice { Id = "banned", Title = /*lang*/ "Backpack", Text = Lang.Msg( "{0} can't go in the backpack", Lang.Name( refused[0].ToStack().Definition.DisplayTitle ) ), Icon = "block", Color = "#ff7a6b", Seconds = 4 } );
		}
		Dress( player );
	}

	bool Banned( WorldSave.SlotData s )
	{
		var item = s.ToStack().Definition;
		if ( item == null ) return false;
		foreach ( var name in _config.BannedItems )
			if ( string.Equals( name, item.Title, StringComparison.OrdinalIgnoreCase ) || string.Equals( name, item.DisplayTitle, StringComparison.OrdinalIgnoreCase ) ) return true;
		return false;
	}

	/// <summary>The very same item (ammo, wear, mods) to the inventory; what does not fit falls at their feet.</summary>
	void GiveBack( RustPlayer p, WorldSave.SlotData s )
	{
		var stack = s.ToStack();
		var left = p.Inventory.Give( stack.Definition, stack.Amount, stack );
		if ( left <= 0 ) return;
		var bag = SpawnLootBag( p.WorldPosition, /*lang*/ "Backpack", "", 600f, 1 );
		bag.SetSlot( 0, stack.WithAmount( left ) );
	}

	// ------------------------------------------------------------------ death and wipe

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		Close( player );
		Undress( player.SteamId );
		// with nothing on them no bag falls, so OnLootBagSpawned will not come: hiding everything in the backpack would save it
		if ( Playing( player ) == "" && RoomOf( player ) == null && player.Inventory.IsEmpty ) Drop( player.SteamId, player.WorldPosition );
	}

	/// <summary>The bag of a dead player or sleeper: their backpack falls with it. No bag (a mini-game, a plugin that keeps inventories): it stays.</summary>
	public override void OnLootBagSpawned( LootSack bag )
	{
		// a second island is another life; the bag's room, not the player's: their sleeper may die on the other island
		if ( RoomOf( bag.GameObject ) != null ) return;
		// a mini-game that drops the kits of its dead: their own backpack is not part of it
		foreach ( var p in Players ) if ( p.SteamId == bag.OwnerSteamId && Playing( p ) != "" ) return;
		if ( !string.IsNullOrEmpty( bag.OwnerSteamId ) ) Drop( bag.OwnerSteamId, bag.WorldPosition );
	}

	void Drop( string id, Vector3 position )
	{
		if ( !_config.DropOnDeath || !_data.Packs.ContainsKey( id ) ) return;
		foreach ( var p in Players ) if ( p.SteamId == id ) Close( p );
		if ( !_data.Packs.ContainsKey( id ) ) return;
		var things = _data.Packs[id];
		// gone from the data and the disk before the bag exists: never twice
		_data.Packs.Remove( id );
		SaveData( _data );
		// beside their own bag, not inside it; less than the half width of a body (16 units), or it could fall behind the wall they stood against
		var bag = SpawnLootBag( position + new Vector3( 15f, 0f, 10f ), /*lang*/ "Backpack", "woodland", Math.Max( 1f, _config.BagMinutes ) * 60f, Math.Max( 1, things.Count ) );
		if ( bag == null )
		{
			_data.Packs[id] = things;
			SaveData( _data );
			return;
		}
		for ( var i = 0; i < things.Count; i++ ) bag.SetSlot( i, things[i].ToStack() );
	}

	/// <summary>Another world than the one these things come from: they go with it.</summary>
	void CheckWipe()
	{
		// the lobbies of this machine share one data folder, each with its own world
		if ( !_config.ClearOnWipe || ServerSession.LobbyRequested ) return;
		foreach ( var save in Scene.GetAllComponents<WorldSave>() )
		{
			if ( !save.IsLoaded || save.LastWipe == _data.Wipe ) return;
			if ( _data.Wipe != -1 )
			{
				foreach ( var p in Players )
				{
					Close( p );
					Undress( p.SteamId );
				}
				_data.Packs.Clear();
				Puts( "new world: backpacks emptied" );
			}
			_data.Wipe = save.LastWipe;
			SaveData( _data );
			return;
		}
	}

	// ------------------------------------------------------------------ on their back

	void Dress( RustPlayer p )
	{
		if ( !_config.ShowOnBack ) return;
		if ( p.IsDead || !_data.Packs.ContainsKey( p.SteamId ) ) { Undress( p.SteamId ); return; }
		if ( _props.ContainsKey( p.SteamId ) && _props[p.SteamId].IsValid() ) return;
		var prop = SpawnProp( "models/legacy/lootsack/lootsack.vmdl", p.WorldPosition, 0f, false );
		SetPropLook( prop, "#ffffff", 0.6f );
		AttachProp( prop, p, "back" );
		_props[p.SteamId] = prop;
	}

	void Undress( string id )
	{
		if ( !_props.ContainsKey( id ) ) return;
		RemoveProp( _props[id] );
		_props.Remove( id );
	}
}
