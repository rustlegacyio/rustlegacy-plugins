// Kits: kits players claim with /kit (or the "Kits" button of the inventory screen, Server plugin key 4), each with its
// own waiting time and, with Economy.cs, its own price. A kit can be kept for a group through a permission: "starter" for
// everyone, "vip" for the vip group (permission kits.vip), "admin" for admins only (kits.admin). Players see the kits they
// cannot claim, locked.
// Admins make kits in game: carry what the kit should hold, /kit new, fill the form. /kit edit changes or deletes one.
// Who is VIP: rl_perm add <player> vip in the server console, or /group with Groups.cs. Kits are in plugins/config/Kits.json;
// a kit for another group: give it a permission ("kits.something") and grant that to the group (rl_perm grant).
// Install: copy this file into the server's data folder, plugins/Kits.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class KitItem
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
}

public class KitDef
{
	public string Name { get; set; } = "";
	public string Description { get; set; } = "";
	/// <summary>Permission needed to claim it; empty: everyone.</summary>
	public string Permission { get; set; } = "";
	/// <summary>Minutes before the same player can claim it again; 0: no wait.</summary>
	public float CooldownMinutes { get; set; } = 30f;
	/// <summary>Paid with Economy's money; closed on a server without Economy, never free.</summary>
	public int Price { get; set; }
	/// <summary>Item whose icon the kit shows.</summary>
	public string Icon { get; set; } = "";
	public List<KitItem> Items { get; set; } = new List<KitItem>();
}

public class KitsConfig
{
	public List<KitDef> Kits { get; set; } = new List<KitDef>
	{
		new KitDef { Name = "starter", Description = /*lang*/ "Stone tools, a bow and food to get going", CooldownMinutes = 30f, Icon = "Stone Hatchet",
			Items = new List<KitItem> { I( "Stone Hatchet", 1 ), I( "Hunting Bow", 1 ), I( "Arrow", 20 ), I( "Cooked Chicken Breast", 5 ), I( "Bandage", 3 ) } },
		new KitDef { Name = "vip", Description = /*lang*/ "Kevlar, an MP5 and medkits, for VIP players", Permission = "kits.vip", CooldownMinutes = 60f, Icon = "Kevlar Vest",
			Items = new List<KitItem> { I( "Kevlar Helmet", 1 ), I( "Kevlar Vest", 1 ), I( "Kevlar Pants", 1 ), I( "Kevlar Boots", 1 ), I( "MP5A4", 1 ), I( "9mm Ammo", 120 ), I( "Large Medkit", 3 ) } },
		new KitDef { Name = "admin", Description = /*lang*/ "Everything to build and fight, for admins", Permission = "kits.admin", CooldownMinutes = 0f, Icon = "M4",
			Items = new List<KitItem> { I( "M4", 1 ), I( "556 Ammo", 250 ), I( "Explosive Charge", 5 ), I( "Wood", 1000 ), I( "Metal Fragments", 500 ) } },
	};

	static KitItem I( string item, int amount ) => new KitItem { Item = item, Amount = amount };
}

public class KitsData
{
	/// <summary>"SteamID kit" → unix seconds of the last claim.</summary>
	public Dictionary<string, long> LastClaim { get; set; } = new Dictionary<string, long>();
	/// <summary>The vip group got kits.vip once: the server owner can take it back, it is not given again.</summary>
	public bool DefaultsGranted { get; set; }
}

public class Kits : RustPlugin
{
	const string Accent = "#ff9a3c";

	public override string Description => /*lang*/ "Kits with waiting times, prices and VIP rights; admins make them in game. /kit";

	KitsConfig _config;
	KitsData _data;

	public override string TileNote( RustPlayer player )
	{
		var ready = 0;
		foreach ( var kit in _config.Kits ) if ( kit.Price <= 0 && Allowed( player, kit ) && Wait( player, kit ) <= 0 ) ready++;
		return ready > 0 ? Lang.Msg( "{0} ready", ready ) : "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<KitsConfig>();
		_data = LoadData<KitsData>();
		RegisterPermission( "kits.vip" );
		RegisterPermission( "kits.admin" );
		// a name is one word of /kit, as in Save: a space written in the config file would cut it
		foreach ( var kit in _config.Kits ) kit.Name = kit.Name.Trim().Replace( ' ', '_' );
		foreach ( var kit in _config.Kits ) if ( kit.Permission != "" ) RegisterPermission( kit.Permission );
		// the vip group gets its kit the first time only: the server owner may change it afterwards
		if ( !_data.DefaultsGranted )
		{
			CreateGroup( "vip" );
			GrantPermission( "vip", "kits.vip" );
			_data.DefaultsGranted = true;
			SaveData( _data );
		}
		AddCommand( "kit", OnKit, /*lang*/ "Kits", false, "[name]" );
		AddTile( new PluginTile { Label = /*lang*/ "Kits", Command = "/kit", Icon = "backpack", Category = "Money" } );
		foreach ( var p in Players ) SetButton( p, "kits", /*lang*/ "Kits", "/kit", 4 );
	}

	public override void OnPlayerConnected( RustPlayer player ) => SetButton( player, "kits", /*lang*/ "Kits", "/kit", 4 );

	// TimeSpan is not available in the script engine: 10,000,000 ticks per second.
	long Now() => DateTime.UtcNow.Ticks / 10_000_000;

	bool Allowed( RustPlayer p, KitDef kit ) => kit.Permission == "" || HasPermission( p.SteamId, kit.Permission );

	KitDef Find( string name )
	{
		foreach ( var k in _config.Kits ) if ( string.Equals( k.Name, name, StringComparison.OrdinalIgnoreCase ) ) return k;
		return null;
	}

	/// <summary>Seconds before this player can claim this kit again (0: now).</summary>
	long Wait( RustPlayer p, KitDef kit )
	{
		var key = $"{p.SteamId} {kit.Name}";
		if ( kit.CooldownMinutes <= 0f || !_data.LastClaim.ContainsKey( key ) ) return 0;
		return Math.Max( 0, _data.LastClaim[key] + (long)(kit.CooldownMinutes * 60f) - Now() );
	}

	static string Time( long seconds ) => seconds >= 3600 ? Lang.Msg( "{0} h {1} min", seconds / 3600, seconds % 3600 / 60 ) : seconds >= 60 ? Lang.Msg( "{0} min", seconds / 60 ) : Lang.Msg( "{0} s", seconds );

	string Price( KitDef kit ) => kit.Price > 0 ? CallPlugin( "Economy", "format", kit.Price.ToString() ) ?? "" : "";

	/// <summary>A paid kit with nobody to take the money.</summary>
	bool Closed( KitDef kit ) => kit.Price > 0 && !HasPlugin( "Economy" );

	// ------------------------------------------------------------------ players

	void OnKit( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length == 0 ) { Menu( p ); return; }
		if ( IsAdmin( p ) && (cmd.Arg( 0 ) == "new" || cmd.Arg( 0 ) == "edit" || cmd.Arg( 0 ) == "save" || cmd.Arg( 0 ) == "ask" || cmd.Arg( 0 ) == "delete") ) { Admin( cmd ); return; }
		var kit = Find( cmd.Args[0] );
		if ( kit == null ) { Reply( p, Lang.Msg( "No kit called <b>{0}</b>. /kit shows them.", cmd.Arg( 0 ) ) ); return; }
		if ( !Allowed( p, kit ) ) { Reply( p, Refused( kit ) ); return; }
		if ( p.IsDead ) { Reply( p, /*lang*/ "Respawn first." ); return; }
		if ( Playing( p ) != "" ) { Notify( p, /*lang*/ "Not during a game" ); return; }
		var wait = Wait( p, kit );
		if ( wait > 0 ) { Reply( p, Lang.Msg( "<b>{0}</b> again in {1}.", Lang.Phrase( kit.Name ), Time( wait ) ) ); return; }
		if ( kit.Price > 0 )
		{
			// null when Economy is not running: never a free paid kit
			var paid = CallPlugin( "Economy", "take", p.SteamId, kit.Price.ToString() );
			if ( paid != "ok" ) { Notify( p, paid == null ? /*lang*/ "Economy is not running: paid kits are closed" : Lang.Msg( "You need {0}", Price( kit ) ) ); return; }
		}
		_data.LastClaim[$"{p.SteamId} {kit.Name}"] = Now();
		SaveData( _data );
		ItemContainer bag = null;
		foreach ( var item in kit.Items )
		{
			var left = Give( p, item.Item, item.Amount );
			if ( left <= 0 || ItemImage( item.Item ) == "" ) continue;
			if ( bag == null ) bag = RoomOf( p ) != null ? RoomOf( p ).SpawnLootBag( p.WorldPosition + Vector3.Up * 20f, Lang.Msg( "Kit {0}", Lang.Phrase( kit.Name ) ), "", 600f, 40 ) : SpawnLootBag( p.WorldPosition + Vector3.Up * 20f, Lang.Msg( "Kit {0}", Lang.Phrase( kit.Name ) ), "", 600f, 40 );
			Give( bag, item.Item, left );
		}
		Notify( p, new PluginNotice { Title = Lang.Msg( "Kit {0}", Lang.Phrase( kit.Name ) ), Text = bag != null ? /*lang*/ "Your inventory is full: the rest is in a bag at your feet" : Contents( kit ), Icon = kit.Icon, Color = Accent, Sound = "loot_open" } );
		CloseMenu( p );
	}

	/// <summary>Who a kept kit is for, in the players' words.</summary>
	static string Locked( KitDef kit ) => kit.Permission == "kits.vip" ? /*lang*/ "VIP only" : kit.Permission == "kits.admin" ? /*lang*/ "Admins only" : /*lang*/ "Not for your group";

	/// <summary>The answer to who claims a kit kept for others.</summary>
	static string Refused( KitDef kit ) => kit.Permission == "kits.vip" ? Lang.Msg( "The <b>{0}</b> kit: VIP only.", Lang.Phrase( kit.Name ) )
		: kit.Permission == "kits.admin" ? Lang.Msg( "The <b>{0}</b> kit: admins only.", Lang.Phrase( kit.Name ) ) : Lang.Msg( "The <b>{0}</b> kit: not for your group.", Lang.Phrase( kit.Name ) );

	static string Often( KitDef kit ) => kit.CooldownMinutes > 0f ? Lang.Msg( "Every {0}", Time( (long)(kit.CooldownMinutes * 60f) ) ) : Lang.Msg( "As often as you like" );

	static string Contents( KitDef kit )
	{
		var parts = new List<string>();
		foreach ( var i in kit.Items ) parts.Add( i.Amount > 1 ? Lang.Msg( "{0} x {1}", i.Amount, Lang.Name( i.Item ) ) : Lang.Name( i.Item ) );
		if ( parts.Count > 6 ) return Lang.Msg( "{0} and {1} more", Lang.List( parts.GetRange( 0, 6 ) ), parts.Count - 6 );
		return Lang.List( parts );
	}

	/// <summary>Every kit with what it holds: ready ones lit, waiting ones counting down, locked ones greyed.</summary>
	void Menu( RustPlayer p )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Kits", Icon = "backpack", Color = Accent };
		foreach ( var kit in _config.Kits )
		{
			var allowed = Allowed( p, kit ) && !Closed( kit );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = Lang.Msg( "<b>{0}</b>", Lang.Phrase( kit.Name ) ),
				Description = Contents( kit ),
				Command = $"/kit {kit.Name}",
				Item = kit.Icon,
				Disabled = !allowed,
				Wait = allowed ? Wait( p, kit ) : 0f,
				Note = allowed ? (kit.Price > 0 ? Price( kit ) : /*lang*/ "Claim") : Allowed( p, kit ) ? /*lang*/ "Closed, needs Economy" : Locked( kit ),
				Tooltip = kit.Description != "" ? Lang.Msg( "{0}. {1}", Lang.Phrase( kit.Description ), Often( kit ) ) : Often( kit ),
				Color = allowed ? Accent : "",
			} );
		}
		if ( menu.Buttons.Count == 0 ) menu.Text = /*lang*/ "No kits on this server yet.";
		if ( IsAdmin( p ) )
		{
			menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Admin", Label = /*lang*/ "New kit", Icon = "add", Command = "/kit new", Tooltip = /*lang*/ "Made of what you carry" } );
			menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Admin", Label = /*lang*/ "Edit kits", Icon = "edit", Command = "/kit edit" } );
		}
		ShowMenu( p, menu );
	}

	// ------------------------------------------------------------------ admins

	void Admin( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		var kit = cmd.Args.Length > 1 ? Find( cmd.Args[1] ) : null;
		if ( what == "new" ) { Form( p, null ); return; }
		if ( what == "edit" && kit != null ) { Form( p, kit ); return; }
		if ( what == "ask" && kit != null )
		{
			var ask = new PluginMenu { Title = /*lang*/ "Delete this kit?", Icon = "help", Color = Accent, KeepOpen = true, Text = Lang.Msg( "{0}: {1}", Lang.Msg( "<b>{0}</b>", Lang.Phrase( kit.Name ) ), Contents( kit ) ) };
			ask.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Keep it", Icon = "arrow_back", Command = $"/kit edit {kit.Name}" } );
			ask.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Delete", Icon = "delete", Color = "#ff5a4d", Command = $"/kit delete {kit.Name}" } );
			ShowMenu( p, ask );
			return;
		}
		if ( what == "delete" && kit != null )
		{
			_config.Kits.Remove( kit );
			SaveConfig( _config );
			Reply( p, Lang.Msg( "Kit <b>{0}</b> deleted.", Lang.Phrase( kit.Name ) ) );
		}
		if ( what == "save" ) { Save( cmd ); return; }
		var menu = new PluginMenu { Title = /*lang*/ "Edit kits", Icon = "edit", Color = Accent, Text = /*lang*/ "Pick a kit." };
		foreach ( var k in _config.Kits ) menu.Buttons.Add( new PluginMenuButton { Label = k.Name, Item = k.Icon, Description = Contents( k ), Command = $"/kit edit {k.Name}" } );
		ShowMenu( p, menu );
	}

	/// <summary>The wait as the form shows it, rounded up: half a minute must not read as no wait.</summary>
	static int WholeMinutes( KitDef kit ) => (int)kit.CooldownMinutes < kit.CooldownMinutes ? (int)kit.CooldownMinutes + 1 : (int)kit.CooldownMinutes;

	/// <summary>The form of a kit; a new one, or one whose "Replace its items" is on, takes what the admin carries.</summary>
	void Form( RustPlayer p, KitDef kit )
	{
		var fresh = kit == null;
		if ( fresh ) kit = new KitDef();
		var who = new List<string> { /*lang*/ "Everyone", /*lang*/ "VIP", /*lang*/ "Admins" };
		var now = kit.Permission == "" ? "Everyone" : kit.Permission == "kits.vip" ? "VIP" : kit.Permission == "kits.admin" ? "Admins" : kit.Permission;
		if ( !who.Contains( now ) ) who.Add( now );
		var menu = new PluginMenu { Title = fresh ? /*lang*/ "New kit" : Lang.Msg( "Kit {0}", Lang.Phrase( kit.Name ) ), Icon = "edit", Color = Accent, Text = fresh ? /*lang*/ "The kit will hold what you carry now, armor included." : Contents( kit ) };
		if ( fresh ) menu.Fields.Add( new PluginMenuField { Id = "name", Label = /*lang*/ "Name", Hint = /*lang*/ "One word: players type /kit name", Placeholder = /*lang*/ "builder" } );
		menu.Fields.Add( new PluginMenuField { Id = "about", Label = /*lang*/ "Description", Value = kit.Description, Placeholder = /*lang*/ "Wood and tools to build" } );
		menu.Fields.Add( new PluginMenuField { Id = "who", Label = /*lang*/ "For", Type = "choice", Options = who, Value = now } );
		menu.Fields.Add( new PluginMenuField { Id = "wait", Label = /*lang*/ "Minutes between two claims", Type = "number", Value = WholeMinutes( kit ).ToString() } );
		// without Economy, only a kit that already has a price shows it: 0 opens it to everyone again
		var priced = HasPlugin( "Economy" ) || kit.Price > 0;
		if ( priced ) menu.Fields.Add( new PluginMenuField { Id = "price", Label = /*lang*/ "Price", Hint = Closed( kit ) ? /*lang*/ "Closed without Economy. 0: free" : /*lang*/ "0: free", Type = "number", Value = kit.Price.ToString() } );
		menu.Fields.Add( new PluginMenuField { Id = "icon", Label = /*lang*/ "Icon", Type = "item", Value = kit.Icon } );
		if ( !fresh ) menu.Fields.Add( new PluginMenuField { Id = "items", Label = /*lang*/ "Replace its items", Hint = /*lang*/ "By what you carry now", Type = "toggle", Value = "0" } );
		menu.Buttons.Add( new PluginMenuButton
		{
			Label = /*lang*/ "Save", Icon = "check", Color = Accent, Bottom = true,
			Command = $"/kit save {(fresh ? "{name}" : kit.Name)} {{about}} {{who}} {{wait}} {(priced ? "{price}" : "0")} {{icon}} {(fresh ? "new" : "{items}")}",
		} );
		if ( !fresh ) menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Delete this kit", Icon = "delete", Bottom = true, Color = "#ff5a4d", Command = $"/kit ask {kit.Name}" } );
		ShowMenu( p, menu );
	}

	/// <summary>/kit save name description who minutes price icon new|1|0</summary>
	void Save( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length < 8 ) { Reply( p, /*lang*/ "Use the form: /kit new or /kit edit." ); return; }
		var name = cmd.Args[1].Trim().ToLowerInvariant().Replace( ' ', '_' );
		var fresh = cmd.Args[7] == "new";
		if ( name == "" || name == "new" || name == "edit" || name == "save" || name == "ask" || name == "delete" ) { Notify( p, /*lang*/ "Give the kit a name" ); return; }
		var kit = Find( name );
		if ( fresh && kit != null ) { Notify( p, Lang.Msg( "There is already a kit {0}", name ) ); return; }
		if ( !fresh && kit == null ) { Notify( p, Lang.Msg( "Kit {0} no longer exists", name ) ); return; }
		// refused before anything changes: read as 0, a mistyped number would open the kit to everyone
		int minutes = 0;
		int price = 0;
		if ( !int.TryParse( cmd.Args[4], out minutes ) ) { Notify( p, Lang.Msg( "{0}: {1}", Lang.Phrase( /*lang*/ "Minutes between two claims" ), "0, 1, 2 ... 100000" ) ); return; }
		if ( !int.TryParse( cmd.Args[5], out price ) ) { Notify( p, Lang.Msg( "{0}: {1}", Lang.Phrase( /*lang*/ "Price" ), "0, 1, 2 ... 1000000000" ) ); return; }
		if ( fresh ) kit = new KitDef { Name = name };
		if ( fresh || cmd.Args[7] == "1" )
		{
			var items = Carried( p );
			if ( items.Count == 0 ) { Notify( p, /*lang*/ "You carry nothing: take what the kit should hold" ); return; }
			kit.Items = items;
		}
		kit.Description = cmd.Args[2];
		if ( cmd.Args[3] == "Everyone" ) kit.Permission = "";
		else if ( cmd.Args[3] == "VIP" ) kit.Permission = "kits.vip";
		else if ( cmd.Args[3] == "Admins" ) kit.Permission = "kits.admin";
		// left as shown: keep the exact wait of the config file, which may be a fraction
		if ( minutes != WholeMinutes( kit ) ) kit.CooldownMinutes = Math.Clamp( minutes, 0, 100000 );
		kit.Price = Math.Clamp( price, 0, 1000000000 );
		kit.Icon = cmd.Args[6] != "" ? cmd.Args[6] : kit.Items.Count > 0 ? kit.Items[0].Item : "";
		if ( fresh ) _config.Kits.Add( kit );
		SaveConfig( _config );
		Reply( p, Lang.Msg( "Kit <b>{0}</b> saved.", Lang.Phrase( kit.Name ) ) );
		Menu( p );
	}

	/// <summary>What a player carries, one line per item.</summary>
	List<KitItem> Carried( RustPlayer p )
	{
		var items = new List<KitItem>();
		for ( var i = 0; i < p.Inventory.Slots.Count; i++ )
		{
			var stack = p.Inventory.Get( i );
			if ( stack.IsEmpty ) continue;
			KitItem same = null;
			foreach ( var k in items ) if ( k.Item == stack.Definition.DisplayTitle ) same = k;
			if ( same != null ) same.Amount += stack.Amount;
			else items.Add( new KitItem { Item = stack.Definition.DisplayTitle, Amount = stack.Amount } );
		}
		return items;
	}
}
