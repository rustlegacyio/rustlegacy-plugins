// BaseLights: colored lights for bases. Look at something you or a teammate built (a wall, a ceiling, a box, a door) and type /light: on or
// off, color, reach, only at night. Up to 8 lights each; /light elsewhere lists yours.
// A light goes with what carries it, and comes back after a restart (plugins/data/BaseLights.json).
// It shows SetLight, on placed objects and on an invisible prop for building pieces.
// Install: copy this file into the server's data folder, plugins/BaseLights.cs. Settings: plugins/config/BaseLights.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class BaseLightsConfig
{
	/// <summary>Lights a player can have at once.</summary>
	public int PerPlayer { get; set; } = 8;
	/// <summary>The longest reach, in meters (30 at most).</summary>
	public float MaxMeters { get; set; } = 10f;
	/// <summary>"Only at night" lights are on from NightFrom to NightTo, hours of the game.</summary>
	public float NightFrom { get; set; } = 18.5f;
	public float NightTo { get; set; } = 6f;
}

public class BaseLight
{
	public int Id { get; set; }
	/// <summary>SteamID of who put it.</summary>
	public string By { get; set; } = "";
	/// <summary>What carries it: its owner, its item and its place find it again after a restart.</summary>
	public string Owner { get; set; } = "";
	public string Item { get; set; } = "";
	public Vector3 At { get; set; }
	/// <summary>On a building piece, where the light hangs.</summary>
	public bool OnPiece { get; set; }
	public Vector3 Lamp { get; set; }
	public bool On { get; set; } = true;
	public string Color { get; set; } = "Warm";
	public float Meters { get; set; } = 6f;
	public bool NightOnly { get; set; }
	/// <summary>UTC seconds when what carries it was last found.</summary>
	public long Seen { get; set; }
}

public class BaseLightsData
{
	public int LastId { get; set; }
	public List<BaseLight> Lights { get; set; } = new List<BaseLight>();
}

/// <summary>What a player was looking at when their window opened.</summary>
public class BaseLightsTarget
{
	public GameObject Object;
	public bool OnPiece;
	public Vector3 Lamp;
}

public class BaseLights : RustPlugin
{
	const float Meter = 39.37f;
	/// <summary>A light whose carrier is not in this world (a host with several saves) is kept this long.</summary>
	const long KeepSeconds = 14 * 24 * 3600;
	/// <summary>A light shines while a player is in its 150 m square or the next ones: a player's game shows 64 plugin lights at most.</summary>
	const float Square = 150f * 39.37f;

	public override string Description => /*lang*/ "Colored lights for your base: look at something you built and type /light.";

	BaseLightsConfig _config;
	BaseLightsData _data;
	bool _dirty;
	/// <summary>Light id → what carries it, the invisible prop of a piece's light, what it shows now.</summary>
	readonly Dictionary<int, GameObject> _carriers = new Dictionary<int, GameObject>();
	readonly Dictionary<int, GameObject> _lamps = new Dictionary<int, GameObject>();
	readonly Dictionary<int, string> _shown = new Dictionary<int, string>();
	readonly Dictionary<string, BaseLightsTarget> _targets = new Dictionary<string, BaseLightsTarget>();
	/// <summary>Owners whose objects are still to be searched after a start, one at a time.</summary>
	readonly List<string> _toFind = new List<string>();

	public override void OnLoaded()
	{
		_config = LoadConfig<BaseLightsConfig>();
		_config.MaxMeters = Math.Clamp( _config.MaxMeters, 2f, 30f );
		_data = LoadData<BaseLightsData>();
		foreach ( var l in _data.Lights ) if ( !_toFind.Contains( l.Owner ) ) _toFind.Add( l.Owner );
		AddCommand( "light", OnLight, /*lang*/ "Light the wall or object you look at, list your lights" );
		AddTile( new PluginTile { Label = /*lang*/ "Base lights", Command = "/light", Icon = "lightbulb", Category = "Bases and friends", Description = /*lang*/ "Light the wall or object you look at" } );
		After( 5f, () => Every( 0.5f, FindNext ) );   // the world's buildings first
		Every( 3f, Refresh );
		Every( 30f, Save );
	}

	public override void OnUnloaded()
	{
		Save();
		// the props go with the plugins; the objects of the world stay, so their lights are put out here
		foreach ( var l in _data.Lights ) Show( l, "" );
	}

	public override void OnPlayerDisconnected( RustPlayer player ) => _targets.Remove( player.SteamId );

	void Save()
	{
		if ( !_dirty ) return;
		_dirty = false;
		SaveData( _data );
	}

	// ------------------------------------------------------------------ lights in the world

	long Now() => DateTime.UtcNow.Ticks / 10_000_000;

	/// <summary>After a start: finds again what carries the lights of one owner.</summary>
	void FindNext()
	{
		if ( _toFind.Count == 0 ) return;
		var owner = _toFind[0];
		_toFind.RemoveAt( 0 );
		var placed = PlacedBy( owner );
		for ( var i = _data.Lights.Count - 1; i >= 0; i-- )
		{
			var l = _data.Lights[i];
			if ( l.Owner != owner || _carriers.ContainsKey( l.Id ) ) continue;
			foreach ( var go in placed )
			{
				if ( go.WorldPosition.Distance( l.At ) > 4f || ItemOf( go ) != l.Item ) continue;
				_carriers[l.Id] = go;
				l.Seen = Now();
				_dirty = true;
				break;
			}
			if ( Now() - l.Seen > KeepSeconds ) Forget( l );
		}
	}

	string ItemOf( GameObject go )
	{
		var item = PlacedItem( go );
		return item != null ? item.DisplayTitle : "";
	}

	int SquareOf( Vector3 at, int x, int y ) => ((int)MathF.Floor( at.x / Square ) + x + 100) * 1000 + (int)MathF.Floor( at.y / Square ) + y + 100;

	bool IsNight() => _config.NightFrom > _config.NightTo ? Hour >= _config.NightFrom || Hour < _config.NightTo : Hour >= _config.NightFrom && Hour < _config.NightTo;

	void Refresh()
	{
		if ( _data.Lights.Count == 0 ) return;
		var near = new HashSet<int>();
		foreach ( var p in Players )
			for ( var x = -1; x <= 1; x++ )
				for ( var y = -1; y <= 1; y++ ) near.Add( SquareOf( p.WorldPosition, x, y ) );
		var night = IsNight();
		for ( var i = _data.Lights.Count - 1; i >= 0; i-- )
		{
			var l = _data.Lights[i];
			if ( !_carriers.ContainsKey( l.Id ) ) continue;   // not found, or not searched yet
			if ( !_carriers[l.Id].IsValid ) { Forget( l ); continue; }
			Show( l, l.On && (night || !l.NightOnly) && near.Contains( SquareOf( l.At, 0, 0 ) ) ? ColorOf( l.Color ) : "" );
		}
	}

	/// <summary>Lights it in this color, or puts it out; sends nothing when nothing changed.</summary>
	void Show( BaseLight l, string color )
	{
		var want = color == "" ? "" : $"{color} {l.Meters}";
		if ( (_shown.ContainsKey( l.Id ) ? _shown[l.Id] : "") == want ) return;
		_shown[l.Id] = want;
		if ( !l.OnPiece )
		{
			if ( _carriers.ContainsKey( l.Id ) && _carriers[l.Id].IsValid ) SetLight( _carriers[l.Id], color, l.Meters );
			return;
		}
		var lamp = _lamps.ContainsKey( l.Id ) ? _lamps[l.Id] : null;
		if ( color == "" )
		{
			if ( lamp != null ) RemoveProp( lamp );
			_lamps.Remove( l.Id );
			return;
		}
		if ( lamp == null || !lamp.IsValid ) lamp = SpawnProp( "", l.Lamp, 0f, false );
		_lamps[l.Id] = lamp;
		SetLight( lamp, color, l.Meters );
	}

	void Forget( BaseLight l )
	{
		Show( l, "" );
		_carriers.Remove( l.Id );
		_shown.Remove( l.Id );
		_data.Lights.Remove( l );
		_dirty = true;
	}

	string ColorOf( string name )
	{
		if ( name == "Cold" ) return "#cfe4ff";
		if ( name == "Red" ) return "#ff3020";
		if ( name == "Blue" ) return "#3070ff";
		if ( name == "Green" ) return "#40ff60";
		if ( name == "Purple" ) return "#a040ff";
		return "#ffb060";
	}

	// ------------------------------------------------------------------ command and window

	/// <summary>Theirs, or a teammate's.</summary>
	bool MayLight( RustPlayer p, string owner ) => owner != "" && (owner == p.SteamId || TeamOf( p.SteamId ).Contains( owner ));

	BaseLight On( GameObject go )
	{
		foreach ( var l in _data.Lights ) if ( _carriers.ContainsKey( l.Id ) && _carriers[l.Id] == go ) return l;
		return null;
	}

	int CountOf( string steamId )
	{
		var n = 0;
		foreach ( var l in _data.Lights ) if ( l.By == steamId && _carriers.ContainsKey( l.Id ) ) n++;
		return n;
	}

	void OnLight( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( p.IsDead ) return;
		if ( _toFind.Count > 0 ) { Reply( p, /*lang*/ "The lights are coming back on, try again in a moment." ); return; }
		if ( cmd.Arg( 0 ) == "set" ) { Set( p, cmd ); return; }
		if ( cmd.Arg( 0 ) == "remove" ) { Remove( p, cmd.Arg( 1 ) ); return; }
		_targets.Remove( p.SteamId );
		var aim = Aim( p, 6f );
		if ( aim != null && (aim.Kind == "object" || aim.Kind == "building") )
		{
			if ( !MayLight( p, OwnerOf( aim.Target ) ) ) Reply( p, /*lang*/ "This is not yours or your team's." );
			// a prop's light shines 24 units above it: this puts it 60 cm off the surface
			else _targets[p.SteamId] = new BaseLightsTarget { Object = aim.Target, OnPiece = aim.Kind == "building", Lamp = aim.Point + aim.Normal * 24f - Vector3.Up * 24f };
		}
		Window( p );
	}

	/// <summary>The object of their window, still there, close and theirs; null otherwise.</summary>
	BaseLightsTarget TargetOf( RustPlayer p )
	{
		if ( !_targets.ContainsKey( p.SteamId ) ) return null;
		var t = _targets[p.SteamId];
		return t.Object.IsValid && t.Object.WorldPosition.Distance( p.WorldPosition ) < 15f * Meter && MayLight( p, OwnerOf( t.Object ) ) ? t : null;
	}

	void Set( RustPlayer p, ChatCommand cmd )
	{
		var target = TargetOf( p );
		var meters = 0f;
		if ( target == null || cmd.Args.Length < 5 || !float.TryParse( cmd.Args[3], out meters ) ) { Reply( p, /*lang*/ "Look at something you built and type /light." ); return; }
		var light = On( target.Object );
		if ( light == null )
		{
			if ( CountOf( p.SteamId ) >= _config.PerPlayer ) { Notify( p, Lang.Msg( "You already have {0} lights", _config.PerPlayer ) ); return; }
			_data.LastId++;
			light = new BaseLight
			{
				Id = _data.LastId, By = p.SteamId, Owner = OwnerOf( target.Object ), Item = ItemOf( target.Object ), At = target.Object.WorldPosition,
				OnPiece = target.OnPiece, Lamp = target.Lamp, Seen = Now(),
			};
			_data.Lights.Add( light );
			_carriers[light.Id] = target.Object;
		}
		light.On = cmd.Args[1] == "1";
		light.Color = "Warm";
		foreach ( var name in Colors() ) if ( name == cmd.Args[2] ) light.Color = name;
		light.Meters = meters >= 2f ? Math.Min( meters, _config.MaxMeters ) : 2f;   // not a number: 2
		light.NightOnly = cmd.Args[4] == "1";
		_dirty = true;
		Refresh();
		Window( p );
	}

	List<string> Colors() => new List<string> { /*lang*/ "Warm", /*lang*/ "Cold", /*lang*/ "Red", /*lang*/ "Blue", /*lang*/ "Green", /*lang*/ "Purple" };

	void Remove( RustPlayer p, string typed )
	{
		var id = 0;
		int.TryParse( typed, out id );
		for ( var i = _data.Lights.Count - 1; i >= 0; i-- )
		{
			var l = _data.Lights[i];
			if ( l.Id == id && (l.By == p.SteamId || MayLight( p, l.Owner )) ) Forget( l );
		}
		Window( p );
	}

	void Window( RustPlayer p )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Base lights", Icon = "lightbulb", Color = "#ffb060", KeepOpen = true };
		var target = TargetOf( p );
		if ( target != null )
		{
			var light = On( target.Object );
			var seen = light != null ? light : new BaseLight();
			menu.Color = ColorOf( seen.Color );
			menu.Text = Lang.Msg( "<b>{0}</b>", Lang.Name( ItemOf( target.Object ) ) );
			menu.Fields.Add( new PluginMenuField { Id = "on", Label = /*lang*/ "Light", Type = "toggle", Value = seen.On ? "1" : "0" } );
			menu.Fields.Add( new PluginMenuField { Id = "color", Label = /*lang*/ "Color", Type = "choice", Options = Colors(), Value = seen.Color } );
			menu.Fields.Add( new PluginMenuField { Id = "meters", Label = /*lang*/ "Reach (m)", Type = "slider", Min = 2, Max = _config.MaxMeters, Step = 1, Value = $"{Math.Min( seen.Meters, _config.MaxMeters ):0}" } );
			menu.Fields.Add( new PluginMenuField { Id = "night", Label = /*lang*/ "Only at night", Type = "toggle", Value = seen.NightOnly ? "1" : "0" } );
			menu.Buttons.Add( new PluginMenuButton { Label = light != null ? /*lang*/ "Apply" : /*lang*/ "Place the light", Icon = "check", Command = "/light set {on} {color} {meters} {night}" } );
			if ( light != null ) menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Remove", Icon = "delete", Color = "#ff5a4d", Command = $"/light remove {light.Id}" } );
		}
		else menu.Text = /*lang*/ "Look at a wall, a ceiling or an object of your base and type <b>/light</b>.";
		foreach ( var l in _data.Lights )
		{
			if ( l.By != p.SteamId || !_carriers.ContainsKey( l.Id ) ) continue;
			var color = Lang.Phrase( l.Color );
			var reach = $"{l.Meters:0}";
			var away = $"{Meters( p.WorldPosition, l.At ):#,0}";
			var way = Lang.Phrase( Compass( p.WorldPosition, l.At ) );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = l.Item, Description = l.NightOnly ? (l.On ? Lang.Msg( "{0}, {1} m, at night. {2} m {3}", color, reach, away, way ) : Lang.Msg( "{0}, {1} m, at night, off. {2} m {3}", color, reach, away, way ))
					: l.On ? Lang.Msg( "{0}, {1} m. {2} m {3}", color, reach, away, way ) : Lang.Msg( "{0}, {1} m, off. {2} m {3}", color, reach, away, way ),
				Note = /*lang*/ "Remove", Icon = "lightbulb", Color = ColorOf( l.Color ), Group = /*lang*/ "Your lights", Command = $"/light remove {l.Id}",
			} );
		}
		menu.Footer = Lang.Msg( "{0} / {1} lights", CountOf( p.SteamId ), _config.PerPlayer );
		ShowMenu( p, menu );
	}
}
