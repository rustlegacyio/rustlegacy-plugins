// WipeBlock: the big weapons wait after a wipe. Each item of the list is locked for some hours: it cannot be crafted, held nor
// placed until then, so the first evening is fought with bows and pistols. Found ones can be kept for later. /wipeblock shows
// each item with its countdown, and everyone is told when one unlocks.
// The hours count from the world's last wipe (a lobby: the time its world has been running). An admin restarts them with
// /wipeblock reset; WipeDate in the config sets the date by hand.
// Install: copy this file into the server's data folder, plugins/WipeBlock.cs. Settings: plugins/config/WipeBlock.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class WipeBlockItem
{
	public string Item { get; set; } = "";
	/// <summary>Hours after the wipe.</summary>
	public float Hours { get; set; } = 1f;
}

public class WipeBlockConfig
{
	/// <summary>Item names as in the admin menu. A plugin's weapon made from one (a golden M4) is locked with it.</summary>
	public List<WipeBlockItem> Items { get; set; } = new List<WipeBlockItem>
	{
		new WipeBlockItem { Item = "P250", Hours = 2f }, new WipeBlockItem { Item = "Shotgun", Hours = 4f },
		new WipeBlockItem { Item = "MP5A4", Hours = 6f }, new WipeBlockItem { Item = "F1 Grenade", Hours = 12f },
		new WipeBlockItem { Item = "M4", Hours = 24f }, new WipeBlockItem { Item = "Bolt Action Rifle", Hours = 24f },
		new WipeBlockItem { Item = "Explosive Charge", Hours = 48f },
	};
	/// <summary>Admins use everything at once.</summary>
	public bool AdminsExempt { get; set; } = true;
	/// <summary>Date of the wipe, UTC ("2026-12-15 18:00"); empty: the world's own.</summary>
	public string WipeDate { get; set; } = "";
}

public class WipeBlockData
{
	/// <summary>Age of the world at the last /wipeblock reset, in seconds: a lobby's world does not age while it is off.</summary>
	public long ResetAge { get; set; }
	/// <summary>The wipe that reset belongs to; the next one forgets it.</summary>
	public long ResetWipe { get; set; }
}

public class WipeBlock : RustPlugin
{
	const string Accent = "#ff9a3c";
	const string Open = "#9be15d";

	WipeBlockConfig _config;
	WipeBlockData _data;
	/// <summary>Items locked at the last look, to tell when one unlocks.</summary>
	List<string> _locked = new List<string>();

	public override string Description => /*lang*/ "The big weapons unlock some hours after the wipe. /wipeblock shows when";

	public override void OnLoaded()
	{
		_config = LoadConfig<WipeBlockConfig>();
		_data = LoadData<WipeBlockData>();
		AddCommand( "wipeblock", OnCommand, /*lang*/ "Which weapons are still locked after the wipe", false, "" );
		AddTile( new PluginTile { Label = /*lang*/ "Locked weapons", Command = "/wipeblock", Icon = "lock_clock", Category = "Fights and raids", Description = /*lang*/ "Weapons still locked after the wipe" } );
		_locked = LockedNow();
		Every( 10f, Tick );
	}

	/// <summary>Unix seconds. TimeSpan is not available in the script engine: 10,000,000 ticks per second since year 1.</summary>
	long Now() => DateTime.UtcNow.Ticks / 10_000_000 - 62135596800;

	/// <summary>Unix seconds the hours count from; 0 when unknown: nothing is locked then.</summary>
	long Wiped()
	{
		var date = WipeSchedule.ParseUnix( _config.WipeDate );
		var save = Scene.GetAllComponents<WorldSave>().FirstOrDefault();
		if ( date <= 0 ) date = save != null ? save.WipedAt : 0;
		// a reset counts until the next wipe
		if ( save == null || _data.ResetAge <= 0 || _data.ResetWipe != save.LastWipe ) return date;
		return Math.Max( date, save.WipedAt + _data.ResetAge );
	}

	long Left( WipeBlockItem entry, long wiped ) => wiped <= 0 ? 0 : Math.Max( 0, wiped + (long)(entry.Hours * 3600f) - Now() );

	string Span( long seconds )
	{
		if ( seconds >= 86400 ) return Lang.Msg( "{0} d {1} h", seconds / 86400, seconds % 86400 / 3600 );
		if ( seconds >= 3600 ) return Lang.Msg( "{0} h {1} min", seconds / 3600, $"{seconds % 3600 / 60:00}" );
		return seconds >= 60 ? Lang.Msg( "{0} min", seconds / 60 ) : Lang.Msg( "{0} s", seconds );
	}

	List<string> LockedNow()
	{
		var wiped = Wiped();
		var list = new List<string>();
		foreach ( var entry in _config.Items ) if ( Left( entry, wiped ) > 0 ) list.Add( entry.Item );
		return list;
	}

	void Tick()
	{
		var now = LockedNow();
		var names = new List<string>();
		var first = "";
		foreach ( var item in _locked )
		{
			if ( now.Contains( item ) ) continue;
			if ( first == "" ) first = item;
			names.Add( Lang.Name( item ) );
		}
		_locked = now;
		if ( names.Count > 0 ) NotifyAll( new PluginNotice { Title = /*lang*/ "Unlocked", Text = Lang.List( names ), Icon = first, Color = Open, Seconds = 8, Sound = "plugin_unlock" } );
	}

	/// <summary>Seconds this player still waits for this item, 0 when they may use it.</summary>
	long LockedFor( RustPlayer player, ItemDefinition item )
	{
		if ( _locked.Count == 0 || item == null || (_config.AdminsExempt && IsAdmin( player )) || Playing( player ) != "" ) return 0;   // a mini-game hands out its own weapons
		// a plugin's weapon follows its own line when it has one, else the line of the item it is made from
		long left = 0;
		foreach ( var entry in _config.Items )
		{
			if ( entry.Item == item.DisplayTitle ) return Left( entry, Wiped() );
			if ( entry.Item == item.Title ) left = Left( entry, Wiped() );
		}
		return left;
	}

	bool? Refuse( RustPlayer player, ItemDefinition item )
	{
		var left = LockedFor( player, item );
		if ( left <= 0 ) return null;
		// the same id: scrolling the belt does not pile them up
		Notify( player, new PluginNotice { Id = "locked", Title = Lang.Msg( "{0} is locked", Lang.Name( item.DisplayTitle ) ), Text = Lang.Msg( "Unlocks in {0}", Span( left ) ), Icon = item.Title, Color = Accent, Seconds = 3 } );
		return false;
	}

	public override bool? CanCraft( RustPlayer player, ItemDefinition item, int amount ) => Refuse( player, item );
	public override bool? CanHoldItem( RustPlayer player, ItemDefinition item ) => Refuse( player, item );
	public override bool? CanBuild( RustPlayer player, ItemDefinition item, Vector3 position ) => Refuse( player, item );

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Arg( 0 ) == "reset" )
		{
			if ( !IsAdmin( p ) ) { Reply( p, /*lang*/ "Admins only." ); return; }
			var save = Scene.GetAllComponents<WorldSave>().FirstOrDefault();
			if ( save == null ) return;
			_data.ResetAge = Now() - save.WipedAt;
			_data.ResetWipe = save.LastWipe;
			SaveData( _data );
			_locked = LockedNow();
			Reply( p, /*lang*/ "The hours start again from now." );
		}
		Menu( p );
	}

	void Menu( RustPlayer p )
	{
		var wiped = Wiped();
		var locked = 0;
		long soonest = 0;
		var menu = new PluginMenu { Title = /*lang*/ "Wipe block", Icon = "lock_clock", Color = Accent, Grid = true };
		foreach ( var entry in _config.Items )
		{
			var left = Left( entry, wiped );
			var tile = new PluginMenuButton { Label = entry.Item, Item = entry.Item, Tooltip = Lang.Msg( "{0} h after the wipe", $"{entry.Hours:0.#}" ) };
			if ( left > 0 )
			{
				locked++;
				if ( soonest == 0 || left < soonest ) soonest = left;
				tile.Wait = left;
				tile.Bar = 1f - left / (entry.Hours * 3600f);
			}
			else
			{
				tile.Note = Lang.Msg( "<color={0}>Unlocked</color>", Open );
			}
			menu.Buttons.Add( tile );
		}
		menu.Text = locked == 0 ? /*lang*/ "Everything is unlocked." : /*lang*/ "Locked items cannot be crafted, held or placed. Keep the ones you find.";
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Unlocked", Value = $"{_config.Items.Count - locked} / {_config.Items.Count}", Icon = "lock_open", Color = Open } );
		if ( locked > 0 ) menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Next one", Value = Span( soonest ), Icon = "timer" } );
		if ( wiped > 0 ) menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Since the wipe", Value = Span( Math.Max( 0, Now() - wiped ) ), Icon = "history" } );
		if ( IsAdmin( p ) ) menu.Footer = _config.AdminsExempt ? /*lang*/ "Admins are exempt. /wipeblock reset starts the hours again." : /*lang*/ "/wipeblock reset starts the hours again.";
		ShowMenu( p, menu );
	}
}
