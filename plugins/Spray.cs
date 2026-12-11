// Spray: players put a tag on a wall, the ground, a rock or a car, among the pictures the server owner lists.
// The Spray tile of the plugin menu (P), or /spray: pick a picture, it goes where you look. /spray here, its button and its key do it again
// with the last one. Three tags each, an hour at most; one more takes the oldest away.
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

public class SprayData
{
	/// <summary>SteamID → the name of the picture they used last.</summary>
	public Dictionary<string, string> Picked { get; set; } = new Dictionary<string, string>();
}

public class Spray : RustPlugin
{
	const string Accent = "#ff6ec7";

	SprayConfig _config;
	SprayData _data;
	bool _dirty;
	/// <summary>SteamID → RealTime of their last tag.</summary>
	readonly Dictionary<string, float> _last = new Dictionary<string, float>();

	public override string Description => "Put a tag on a wall, among the pictures of the server. /spray";

	public override void OnLoaded()
	{
		_config = LoadConfig<SprayConfig>();
		_config.PerPlayer = Math.Clamp( _config.PerPlayer, 1, 20 );
		_config.Width = Math.Clamp( _config.Width, 0.2f, 10f );
		_config.Reach = Math.Clamp( _config.Reach, 1f, 30f );
		_data = LoadData<SprayData>();
		AddCommand( "spray", OnSpray, "Put a tag on the wall you look at", false, "here | clean" );
		AddTile( new PluginTile { Label = "Spray", Command = "/spray", Icon = "format_paint", Category = "Bases and friends", Description = "Put a tag on the wall you look at" } );
		foreach ( var p in Players ) OnPlayerConnected( p );
		Every( 60f, Save );
	}

	public override void OnUnloaded() => Save();

	public override void OnPlayerConnected( RustPlayer player ) => SetButton( player, "spray", "Spray", "/spray here", _config.Key );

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
		if ( word == "clean" ) { Notify( p, $"Tags removed: {RemovePosters( p.SteamId )}" ); return; }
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
		if ( wait > 0f ) { Notify( p, $"The can is empty: {(int)wait + 1} s" ); return; }
		var aim = Aim( p, _config.Reach );
		if ( aim == null || aim.Kind == "player" || aim.Kind == "bot" || aim.Kind == "animal" ) { Notify( p, "Look at a wall or the ground, closer" ); return; }
		var tag = SpawnPoster( new PluginPoster { Image = image.Image, Color = image.Color, Width = _config.Width, Seconds = _config.Minutes * 60f }, aim.Point, aim.Normal, aim.Target, p, _config.PerPlayer );
		if ( tag == null ) { Reply( p, $"The picture \"{image.Name}\" does not work: tell an admin." ); return; }
		_last[p.SteamId] = RealTime.Now;
		// a tag looks into its wall: backwards is out of it
		PlayEffect( new PluginEffect { Image = "puff", Color = image.Color, Count = 12, Size = 0.25f, Life = 0.6f, Speed = 0.6f, Spread = 60f, Opacity = 0.35f }, tag, Vector3.Zero, new Vector3( -1f, 0f, 0f ), 30f );
		var room = RoomOf( p );
		if ( room != null ) room.PlaySound( "tree_spray", aim.Point, 12f );
		else PlaySound( "tree_spray", aim.Point, 12f );
	}

	// ------------------------------------------------------------------ admins

	void Moderate( RustPlayer p, string word, string steamId )
	{
		if ( !IsAdmin( p ) ) return;
		if ( word == "clear" )
		{
			if ( steamId == "" ) { Reply( p, "Whose tags? /spray clear <player>" ); return; }
			var target = FindPlayer( steamId );
			if ( target != null ) steamId = target.SteamId;
			Reply( p, $"Tags removed: {RemovePosters( steamId )}" );
			return;
		}
		var tag = AimedPoster( p, 30f );
		if ( tag == null ) { Reply( p, "Look at a tag." ); return; }
		RemoveProp( tag );
		Reply( p, "Tag removed." );
	}

	// ------------------------------------------------------------------ window

	void Window( RustPlayer p )
	{
		var menu = new PluginMenu { Title = "Spray", Icon = "format_paint", Color = Accent, Grid = true, Text = "Look at a wall, then pick a picture." };
		var picked = PickedBy( p );
		for ( var i = 0; i < _config.Images.Count; i++ )
		{
			var image = _config.Images[i];
			menu.Buttons.Add( new PluginMenuButton { Label = image.Name, Icon = image.Image, Color = image.Color, Selected = image == picked, Command = $"/spray {i + 1}" } );
		}
		var tag = IsAdmin( p ) ? AimedPoster( p, 30f ) : null;
		if ( tag != null )
		{
			var author = PosterAuthor( tag );
			var online = author != "" ? FindPlayer( author ) : null;
			menu.Text = $"The tag you look at is from <b>{(online != null ? online.DisplayName : author)}</b>.";
			menu.Buttons.Add( new PluginMenuButton { Label = "Remove this tag", Icon = "delete", Color = "#ff5a4d", Command = "/spray remove", Bottom = true } );
			if ( author != "" ) menu.Buttons.Add( new PluginMenuButton { Label = "Remove all their tags", Icon = "delete_sweep", Color = "#ff5a4d", Command = $"/spray clear {author}", Bottom = true } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = "Remove my tags", Icon = "cleaning_services", Command = "/spray clean", Bottom = true } );
		menu.Footer = $"{_config.PerPlayer} tags each{(_config.Minutes > 0f ? $", for {_config.Minutes:0} minutes" : "")}. One more takes your oldest away.";
		ShowMenu( p, menu );
	}
}
