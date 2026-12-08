// AutoDoors: the doors you open close by themselves, 8 seconds later by default. Each player picks their own delay, or turns
// it off, with /autodoor (a small window) or /autodoor 15, /autodoor off. A door closed by hand is left alone, one opened
// again starts over, and a door waits while someone stands in its doorway.
// Install: copy this file into the server's data folder, plugins/AutoDoors.cs. Settings: plugins/config/AutoDoors.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class AutoDoorsConfig
{
	/// <summary>Seconds before a door closes, for players who never changed it. 0: off until they turn it on.</summary>
	public int DefaultSeconds { get; set; } = 8;
	/// <summary>Tell each player once, the first time a door will close behind them.</summary>
	public bool Hint { get; set; } = true;
}

public class AutoDoorsData
{
	/// <summary>SteamID → seconds they chose; 0: off.</summary>
	public Dictionary<string, int> Seconds { get; set; } = new Dictionary<string, int>();
	/// <summary>SteamIDs of the players who got the hint.</summary>
	public List<string> Told { get; set; } = new List<string>();
}

public class AutoDoorsOpen
{
	public GameObject Door;
	public float CloseAt;
}

public class AutoDoors : RustPlugin
{
	const int Shortest = 2;
	const int Longest = 60;
	const string Accent = "#ccff00";

	AutoDoorsConfig _config;
	AutoDoorsData _data;
	bool _dirty;
	/// <summary>Door id → when it closes. One entry per door, however often players spam it.</summary>
	readonly Dictionary<string, AutoDoorsOpen> _open = new Dictionary<string, AutoDoorsOpen>();

	public override string Description => "Doors close by themselves behind you. Pick your delay with /autodoor";

	public override void OnLoaded()
	{
		_config = LoadConfig<AutoDoorsConfig>();
		_data = LoadData<AutoDoorsData>();
		AddCommand( "autodoor", OnCommand, "Doors that close by themselves behind you", false, "2-60 | on | off" );
		AddTile( new PluginTile { Label = "Auto doors", Command = "/autodoor", Icon = "door_front", Category = "Bases and friends", Description = "Doors that close behind you" } );
		Every( 1f, CloseDue );
		Every( 30f, Save );
	}

	public override void OnUnloaded() => Save();

	void Save()
	{
		if ( !_dirty ) return;
		_dirty = false;
		SaveData( _data );
	}

	int Clamp( int seconds ) => Math.Max( Shortest, Math.Min( Longest, seconds ) );
	/// <summary>0: off.</summary>
	int SecondsOf( string steamId )
	{
		var seconds = _data.Seconds.ContainsKey( steamId ) ? _data.Seconds[steamId] : _config.DefaultSeconds;
		return seconds <= 0 ? 0 : Clamp( seconds );
	}

	public override void OnDoorUsed( RustPlayer player, GameObject door, bool open )
	{
		var key = door.Id.ToString();
		var seconds = SecondsOf( player.SteamId );
		// closed by hand, or opened by someone who wants it to stay open
		if ( !open || seconds == 0 ) { _open.Remove( key ); return; }
		_open[key] = new AutoDoorsOpen { Door = door, CloseAt = RealTime.Now + seconds };
		if ( !_config.Hint || _data.Told.Contains( player.SteamId ) ) return;
		_data.Told.Add( player.SteamId );
		_dirty = true;
		Reply( player, $"Your doors close by themselves after {seconds} s. <color={Accent}>/autodoor</color> changes it." );
	}

	void CloseDue()
	{
		if ( _open.Count == 0 ) return;
		foreach ( var key in new List<string>( _open.Keys ) )
		{
			var entry = _open[key];
			var gone = entry.Door == null || !entry.Door.IsValid();
			if ( !gone && (RealTime.Now < entry.CloseAt || InDoorway( entry.Door )) ) continue;   // someone in the way: asked again in a second
			_open.Remove( key );
			if ( !gone ) SetDoor( entry.Door, false );   // nothing if it is closed already
		}
	}

	/// <summary>A living player under the frame. A door's origin is its hinge, its leaf runs along its x axis when closed.</summary>
	bool InDoorway( GameObject door )
	{
		var item = PlacedItem( door );
		var width = item != null && item.Title == "Wood Gate" ? 160f : 50f;
		foreach ( var p in Players )
		{
			if ( p.IsDead || p.WorldPosition.Distance( door.WorldPosition ) > width + 60f ) continue;
			var at = door.WorldTransform.PointToLocal( p.WorldPosition );
			if ( at.x > -10f && at.x < width + 10f && Math.Abs( at.y ) < 24f && Math.Abs( at.z ) < 80f ) return true;
		}
		return false;
	}

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "" ) { Menu( p ); return; }
		var seconds = 0;
		if ( what == "on" ) seconds = _config.DefaultSeconds > 0 ? Clamp( _config.DefaultSeconds ) : 8;
		else if ( what != "off" )
		{
			if ( !int.TryParse( what, out seconds ) || seconds < Shortest || seconds > Longest ) { Reply( p, $"/autodoor {Shortest} to {Longest}, or /autodoor off" ); return; }
		}
		_data.Seconds[p.SteamId] = seconds;
		if ( !_data.Told.Contains( p.SteamId ) ) _data.Told.Add( p.SteamId );   // they know the command
		_dirty = true;
		Notify( p, new PluginNotice { Id = "set", Title = "Auto doors", Text = seconds == 0 ? "Off: your doors stay open" : $"Your doors close after {seconds} s",
			Icon = seconds == 0 ? "door_front" : "timer", Color = Accent, Seconds = 4 } );
	}

	void Menu( RustPlayer p )
	{
		var seconds = SecondsOf( p.SteamId );
		var menu = new PluginMenu { Title = "Auto doors", Icon = "door_front", Color = Accent, Text = "Doors you open close by themselves." };
		menu.Stats.Add( new PluginMenuStat { Label = "Your doors", Value = seconds == 0 ? "Stay open" : $"{seconds} s", Icon = "timer" } );
		menu.Fields.Add( new PluginMenuField { Id = "seconds", Label = "Close after", Hint = "Seconds", Type = "slider", Min = Shortest, Max = Longest, Value = (seconds == 0 ? 8 : seconds).ToString() } );
		menu.Buttons.Add( new PluginMenuButton { Label = "Save", Icon = "check", Command = "/autodoor {seconds}" } );
		if ( seconds > 0 ) menu.Buttons.Add( new PluginMenuButton { Label = "Turn off", Icon = "close", Command = "/autodoor off" } );
		ShowMenu( p, menu );
	}
}
