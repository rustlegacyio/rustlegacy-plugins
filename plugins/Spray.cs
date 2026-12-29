// Spray: players put a tag on a wall, the ground, a rock or a car, among the pictures the server owner lists.
// The Spray tile of the plugin menu (P), or /spray: pick a picture, it goes where you look. /spray here, its button and its key do it again
// with the last one. Three tags each, an hour at most; one more takes the oldest away. They come back after a plugin reload or a restart.
// Admins: /spray while looking at a tag tells whose it is, and takes it away, or all of that player's.
// Pictures: plugins/config/Spray.json, "Images". An https picture from i.imgur.com, cdn.discordapp.com, raw.githubusercontent.com... (the guide
// has the list), 2048 pixels at most, with a transparent background, or a .png of the game like the ones it starts with.
// Install: copy this file into the server's data folder, plugins/Spray.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class SprayImage
{
	public string Name { get; set; } = "";
	public string Image { get; set; } = "";
	/// <summary>Paint for a white picture; "#ffffff" leaves one as it is.</summary>
	public string Color { get; set; } = "#ffffff";
}

public class SprayConfig
{
	public List<SprayImage> Images { get; set; } = new List<SprayImage>
	{
		new SprayImage { Name = "M4", Image = "ui/side/m4_white.png", Color = "#ff5a4d" },
		new SprayImage { Name = "Grenade", Image = "ui/side/f1_grenade_white.png", Color = "#9be15d" },
		new SprayImage { Name = "C4", Image = "ui/side/explosive_charge_white.png", Color = "#ff9a3c" },
		new SprayImage { Name = "Bow", Image = "ui/side/uber_hunting_bow_white.png", Color = "#66ccff" },
		new SprayImage { Name = "Hatchet", Image = "ui/side/hatchet_white.png", Color = "#ffffff" },
		new SprayImage { Name = "Rock", Image = "ui/side/rock_white.png", Color = "#ffcc00" },
	};
	/// <summary>Meters.</summary>
	public float Width { get; set; } = 1.2f;
	/// <summary>Tags a player can have at once.</summary>
	public int PerPlayer { get; set; } = 3;
	public float CooldownSeconds { get; set; } = 20f;
	/// <summary>How long a tag stays; 0: until the plugins restart.</summary>
	public float Minutes { get; set; } = 60f;
	/// <summary>Meters to the wall.</summary>
	public float Reach { get; set; } = 4f;
	/// <summary>Server plugin key of the button, 1 to 4 (0: none). A key another plugin has stays theirs.</summary>
	public int Key { get; set; } = 1;
}

/// <summary>A tag, as the data file keeps it.</summary>
public class SprayTag
{
	/// <summary>SteamID of its author.</summary>
	public string By { get; set; } = "";
	public string Image { get; set; } = "";
	public string Color { get; set; } = "#ffffff";
	public float Width { get; set; } = 1.2f;
	public Vector3 Spot { get; set; }
	/// <summary>Out of the wall.</summary>
	public Vector3 Normal { get; set; }
	/// <summary>Degrees, on the ground: the top of the picture is away from who sprayed it.</summary>
	public float Turn { get; set; }
	/// <summary>Unix seconds.</summary>
	public long Until { get; set; }
	/// <summary>The world it is in (WorldSave.LastWipe).</summary>
	public long Wipe { get; set; }
}

/// <summary>A tag while the plugin runs.</summary>
public class SprayLive
{
	public SprayTag Tag;
	/// <summary>Null: still to be put back.</summary>
	public GameObject Prop;
}

public class SprayData
{
	/// <summary>SteamID → the name of the picture they used last.</summary>
	public Dictionary<string, string> Picked { get; set; } = new Dictionary<string, string>();
	/// <summary>The tags to put back when the plugins restart.</summary>
	public List<SprayTag> Tags { get; set; } = new List<SprayTag>();
}

public class Spray : RustPlugin
{
	const string Accent = "#ff6ec7";

	SprayConfig _config;
	SprayData _data;
	bool _dirty;
	/// <summary>SteamID → RealTime of their last tag.</summary>
	readonly Dictionary<string, float> _last = new Dictionary<string, float>();
	/// <summary>Every tag, oldest first: those of the file, and those it does not keep (on a car, in a room, or with Minutes at 0).</summary>
	readonly List<SprayLive> _tags = new List<SprayLive>();

	public override string Description => /*lang*/ "Put a tag on a wall, picked from the server's pictures. /spray";

	public override void OnLoaded()
	{
		_config = LoadConfig<SprayConfig>();
		_config.PerPlayer = Math.Clamp( _config.PerPlayer, 1, 20 );
		_config.Width = Math.Clamp( _config.Width, 0.2f, 10f );
		_config.Reach = Math.Clamp( _config.Reach, 1f, 30f );
		_data = LoadData<SprayData>();
		AddCommand( "spray", OnSpray, /*lang*/ "Put a tag on the wall you look at", false, "here | clean" );
		AddTile( new PluginTile { Label = /*lang*/ "Spray", Command = "/spray", Icon = "format_paint", Category = "Bases and friends", Description = /*lang*/ "Put a tag on the wall you look at" } );
		foreach ( var p in Players ) OnPlayerConnected( p );
		foreach ( var tag in _data.Tags ) _tags.Add( new SprayLive { Tag = tag } );
		After( 5f, PutBack );   // when the server starts, the buildings are not there yet
		Every( 60f, Tidy );
	}

	// no Sweep here: when a game ends its walls are already gone, and the tags would be forgotten
	public override void OnUnloaded() => Save();

	public override void OnPlayerConnected( RustPlayer player ) => SetButton( player, "spray", /*lang*/ "Spray", "/spray here", _config.Key );

	/// <summary>Unix seconds. TimeSpan is not available in the script engine: 10,000,000 ticks per second since year 1.</summary>
	long Now() => DateTime.UtcNow.Ticks / 10_000_000 - 62135596800;

	long LastWipe()
	{
		foreach ( var save in Scene.GetAllComponents<WorldSave>() ) return save.LastWipe;
		return 0;
	}

	// ------------------------------------------------------------------ the tags

	void PutBack()
	{
		foreach ( var save in Scene.GetAllComponents<WorldSave>() )
			if ( !save.IsLoaded ) { After( 5f, PutBack ); return; }
		for ( var i = _tags.Count - 1; i >= 0; i-- )
		{
			var live = _tags[i];
			if ( live.Prop != null ) continue;
			live.Prop = Again( live.Tag );
			if ( live.Prop == null ) Take( live );
		}
	}

	/// <summary>A tag of the file on its wall again; null when its time is over, it is from before a wipe, or the wall is gone (a door: open).</summary>
	GameObject Again( SprayTag tag )
	{
		var left = tag.Until - Now();
		if ( left <= 0 || tag.Wipe != LastWipe() ) return null;
		var wall = RoomTrace.RunIn( Scene.Trace.Ray( tag.Spot + tag.Normal * 4f, tag.Spot - tag.Normal * 4f ).WithoutTags( "player", "trigger", "animal", "ragdoll" ), 0 );
		if ( !wall.Hit || wall.GameObject == null ) return null;
		// the same as Aim's Target: what the tag goes away with
		var on = wall.GameObject;
		var placed = on.Components.GetInAncestorsOrSelf<DeployableObject>();
		var piece = on.Components.GetInAncestorsOrSelf<StructurePiece>();
		if ( placed != null ) on = placed.GameObject;
		else if ( piece != null ) on = piece.GameObject;
		return SpawnPoster( new PluginPoster { Image = tag.Image, Color = tag.Color, Width = tag.Width, Turn = tag.Turn, Seconds = left }, tag.Spot, tag.Normal, on );
	}

	/// <summary>Takes a tag away, from the world and from the file.</summary>
	void Take( SprayLive live )
	{
		if ( live.Prop != null && live.Prop.IsValid() ) RemoveProp( live.Prop );
		_tags.Remove( live );
		if ( _data.Tags.Remove( live.Tag ) ) _dirty = true;
	}

	/// <summary>Forgets the tags whose time is over, whose wall is gone or that are from before a wipe.</summary>
	void Sweep()
	{
		var wipe = LastWipe();
		for ( var i = _tags.Count - 1; i >= 0; i-- )
			if ( _tags[i].Prop != null && (!_tags[i].Prop.IsValid() || _tags[i].Tag.Wipe != wipe) ) Take( _tags[i] );
	}

	/// <summary>Takes a player's tags away, all but the newest <paramref name="but"/>; how many went.</summary>
	int TakeAll( string steamId, int but = 0 )
	{
		Sweep();
		var seen = 0;
		var gone = 0;
		for ( var i = _tags.Count - 1; i >= 0; i-- )
		{
			if ( _tags[i].Tag.By != steamId ) continue;
			seen++;
			if ( seen <= but ) continue;
			Take( _tags[i] );
			gone++;
		}
		return gone;
	}

	SprayLive LiveOf( GameObject prop )
	{
		foreach ( var live in _tags ) if ( live.Prop != null && live.Prop == prop ) return live;
		return null;
	}

	void Tidy()
	{
		Sweep();
		Save();
	}

	void Save()
	{
		if ( !_dirty ) return;
		_dirty = false;
		SaveData( _data );
	}

	void OnSpray( ChatCommand cmd )
	{
		var p = cmd.Player;
		var word = cmd.Arg( 0 );
		var number = 0;
		if ( word == "here" ) { Put( p, PickedBy( p ) ); return; }
		if ( word == "clean" ) { Notify( p, Lang.Msg( "Tags removed: {0}", TakeAll( p.SteamId ) ) ); return; }
		if ( word == "remove" || word == "clear" ) { Moderate( p, word, cmd.Arg( 1 ) ); return; }
		if ( int.TryParse( word, out number ) && number >= 1 && number <= _config.Images.Count )
		{
			_data.Picked[p.SteamId] = _config.Images[number - 1].Name;
			_dirty = true;
			Put( p, _config.Images[number - 1] );
			return;
		}
		Window( p );
	}

	/// <summary>The last one they used, else the first of the list; null for an empty list.</summary>
	SprayImage PickedBy( RustPlayer p )
	{
		if ( _config.Images.Count == 0 ) return null;
		if ( _data.Picked.ContainsKey( p.SteamId ) )
			foreach ( var i in _config.Images ) if ( i.Name == _data.Picked[p.SteamId] ) return i;
		return _config.Images[0];
	}

	void Put( RustPlayer p, SprayImage image )
	{
		if ( p.IsDead || p.Watching || image == null ) return;
		var wait = _last.ContainsKey( p.SteamId ) ? _config.CooldownSeconds - (RealTime.Now - _last[p.SteamId]) : 0f;
		if ( wait > 0f ) { Notify( p, Lang.Msg( "The can is empty: {0} s", (int)wait + 1 ) ); return; }
		var aim = Aim( p, _config.Reach );
		if ( aim == null || aim.Kind == "player" || aim.Kind == "bot" || aim.Kind == "animal" ) { Notify( p, /*lang*/ "Look at a wall or the ground, closer" ); return; }
		var tag = SpawnPoster( new PluginPoster { Image = image.Image, Color = image.Color, Width = _config.Width, Seconds = _config.Minutes * 60f }, aim.Point, aim.Normal, aim.Target, p );
		if ( tag == null ) { Reply( p, Lang.Msg( "The picture \"{0}\" does not work: tell an admin.", image.Name ) ); return; }
		_last[p.SteamId] = RealTime.Now;
		var room = RoomOf( p );
		var mine = new SprayTag { By = p.SteamId, Image = image.Image, Color = image.Color, Width = _config.Width, Spot = aim.Point, Normal = aim.Normal, Until = Now() + (long)(_config.Minutes * 60f), Wipe = LastWipe() };
		// on the ground SpawnPoster turns the picture for its author, who may be gone when it is put back
		if ( MathF.Abs( aim.Normal.z ) >= 0.9f ) mine.Turn = (Rotation.LookAt( -aim.Normal, Vector3.Forward ).Inverse * tag.WorldRotation).Angles().roll;
		_tags.Add( new SprayLive { Tag = mine, Prop = tag } );
		if ( room == null && aim.Kind != "vehicle" && _config.Minutes > 0f ) { _data.Tags.Add( mine ); _dirty = true; }
		TakeAll( p.SteamId, _config.PerPlayer );
		// a tag looks into its wall: backwards is out of it
		PlayEffect( new PluginEffect { Image = "puff", Color = image.Color, Count = 12, Size = 0.25f, Life = 0.6f, Speed = 0.6f, Spread = 60f, Opacity = 0.35f }, tag, Vector3.Zero, new Vector3( -1f, 0f, 0f ), 30f );
		if ( room != null ) room.PlaySound( "tree_spray", aim.Point, 12f );
		else PlaySound( "tree_spray", aim.Point, 12f );
	}

	// ------------------------------------------------------------------ admins

	void Moderate( RustPlayer p, string word, string steamId )
	{
		if ( !IsAdmin( p ) ) return;
		if ( word == "clear" )
		{
			if ( steamId == "" ) { Reply( p, /*lang*/ "Whose tags? /spray clear <player>" ); return; }
			var target = FindPlayer( steamId );
			if ( target != null ) steamId = target.SteamId;
			Reply( p, Lang.Msg( "Tags removed: {0}", TakeAll( steamId ) ) );
			return;
		}
		var tag = AimedPoster( p, 30f );
		if ( tag == null ) { Reply( p, /*lang*/ "Look at a tag." ); return; }
		var live = LiveOf( tag );
		if ( live != null ) Take( live );
		else RemoveProp( tag );
		Reply( p, /*lang*/ "Tag removed." );
	}

	// ------------------------------------------------------------------ window

	void Window( RustPlayer p )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Spray", Icon = "format_paint", Color = Accent, Grid = true, Text = /*lang*/ "Look at a wall, then pick a picture." };
		var picked = PickedBy( p );
		for ( var i = 0; i < _config.Images.Count; i++ )
		{
			var image = _config.Images[i];
			menu.Buttons.Add( new PluginMenuButton { Label = image.Name, Icon = image.Image, Color = image.Color, Selected = image == picked, Command = $"/spray {i + 1}" } );
		}
		var tag = IsAdmin( p ) ? AimedPoster( p, 30f ) : null;
		if ( tag != null )
		{
			var live = LiveOf( tag );
			var author = live != null ? live.Tag.By : "";
			var online = author != "" ? FindPlayer( author ) : null;
			menu.Text = Lang.Msg( "The tag you look at is from <b>{0}</b>.", online != null ? online.DisplayName : author );
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Remove this tag", Icon = "delete", Color = "#ff5a4d", Command = "/spray remove", Bottom = true } );
			if ( author != "" ) menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Remove all their tags", Icon = "delete_sweep", Color = "#ff5a4d", Command = $"/spray clear {author}", Bottom = true } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Remove my tags", Icon = "cleaning_services", Command = "/spray clean", Bottom = true } );
		menu.Footer = _config.Minutes > 0f ? Lang.Msg( "{0} tags each, for {1} minutes. One more takes your oldest away.", _config.PerPlayer, _config.Minutes.ToString( "0" ) ) : Lang.Msg( "{0} tags each. One more takes your oldest away.", _config.PerPlayer );
		ShowMenu( p, menu );
	}
}
