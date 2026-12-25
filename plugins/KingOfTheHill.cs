// KingOfTheHill: a hill to hold. Stand on it alone, or with your teammates only, and your seconds add up; the first to
// SecondsToWin gets the prize, or whoever held it the longest when the time is up. With an enemy on the hill, nobody scores. Everyone
// sees the score, a marker to the hill and, up close, its red wall. Nothing else changes: weapons, deaths and bags are the server's.
// Admins: stand where the hill should be, type /koth and press Start here; or /koth here, /koth start, /koth stop. Everyone: /koth.
// It shows the zones of the plugin API: AddZone, its wall, the players inside.
// Install: copy this file into the server's data folder, plugins/KingOfTheHill.cs. Settings: plugins/config/KingOfTheHill.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class HillPrize
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
}

public class HillConfig
{
	/// <summary>Meters from the middle of the hill to its wall.</summary>
	public float Radius { get; set; } = 12f;
	/// <summary>Seconds to hold the hill, in one or several goes.</summary>
	public int SecondsToWin { get; set; } = 60;
	/// <summary>After this many minutes, whoever held it the longest wins.</summary>
	public int MatchMinutes { get; set; } = 15;
	/// <summary>A match starts by itself every this many minutes; 0: only with /koth start.</summary>
	public int EveryMinutes { get; set; } = 0;
	/// <summary>Players online for a match to start by itself.</summary>
	public int MinPlayers { get; set; } = 2;
	public string WallColor { get; set; } = "#ff2020";
	/// <summary>Given to each winner. Item names as in the admin menu.</summary>
	public List<HillPrize> Prize { get; set; } = new List<HillPrize>
	{
		new HillPrize { Item = "556 Ammo", Amount = 100 }, new HillPrize { Item = "Large Medkit", Amount = 3 },
	};
}

public class HillData
{
	public bool Placed { get; set; }
	public Vector3 Hill { get; set; }
}

public class KingOfTheHill : RustPlugin
{
	HillConfig _config;
	HillData _data;
	bool _running;
	int _secondsLeft;
	/// <summary>SteamID → seconds held in this match.</summary>
	Dictionary<string, int> _held = new Dictionary<string, int>();
	/// <summary>SteamID of who holds it now, for how many seconds in a row, and the last one announced.</summary>
	string _holder = "";
	int _row;
	string _announced = "";

	public override string TileNote( RustPlayer player ) => _running ? /*lang*/ "On now" : "";

	public override void OnLoaded()
	{
		_config = LoadConfig<HillConfig>();
		if ( _config.SecondsToWin < 1 ) _config.SecondsToWin = 1;
		_data = LoadData<HillData>();
		AddCommand( "koth", OnCommand, /*lang*/ "Where the hill is (admins: here, start, stop)", false, "" );
		AddTile( new PluginTile { Label = /*lang*/ "King of the Hill", Command = "/koth", Icon = "landscape", Category = "Play", Description = /*lang*/ "Where the hill is" } );
		Every( 1f, Tick );
		if ( _config.EveryMinutes > 0 ) Every( _config.EveryMinutes * 60f, StartAlone );
	}

	void OnCommand( ChatCommand cmd )
	{
		var what = cmd.Arg( 0 );
		if ( what == "" ) { if ( IsAdmin( cmd.Player ) ) Menu( cmd.Player ); else Reply( cmd.Player, Where( cmd.Player ) ); return; }
		if ( !IsAdmin( cmd.Player ) ) { Reply( cmd.Player, /*lang*/ "Admins only." ); return; }
		if ( what == "here" )
		{
			Move( cmd.Player );
			Reply( cmd.Player, _running ? /*lang*/ "The hill is here now." : /*lang*/ "The hill is here. Start a match with /koth start." );
		}
		else if ( what == "start" )
		{
			if ( _running ) { Reply( cmd.Player, /*lang*/ "A match is on already." ); return; }
			if ( !_data.Placed || cmd.Arg( 1 ) == "here" ) Move( cmd.Player );
			StartMatch();
		}
		else if ( what == "stop" )
		{
			if ( _running ) Broadcast( /*lang*/ "An admin stopped King of the Hill." );
			else Reply( cmd.Player, /*lang*/ "No match now." );
			StopMatch();
		}
		else Reply( cmd.Player, "/koth, /koth here, /koth start, /koth stop" );
	}

	/// <summary>The hill is where this admin stands.</summary>
	void Move( RustPlayer admin )
	{
		_data.Hill = admin.WorldPosition;
		_data.Placed = true;
		SaveData( _data );
		if ( _running ) PlaceHill();
	}

	void Menu( RustPlayer admin )
	{
		var menu = new PluginMenu { Title = /*lang*/ "King of the Hill", Icon = "flag", Color = "#ff5050", Text = Where( admin ) };
		if ( _running )
		{
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Move the hill here", Command = "/koth here", Icon = "place" } );
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Stop the match", Command = "/koth stop", Icon = "stop" } );
		}
		else
		{
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Start here", Description = /*lang*/ "The hill is where you stand", Command = "/koth start here", Icon = "place" } );
			if ( _data.Placed ) menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Start on the last hill", Description = Lang.Msg( "In <b>{0}</b>", MapCell( _data.Hill ) ), Command = "/koth start", Icon = "flag" } );
		}
		ShowMenu( admin, menu );
	}

	string Where( RustPlayer player )
	{
		if ( !_running ) return /*lang*/ "No match now.";
		return Lang.Msg( "The hill is {0}, in {1}. Hold it {2} seconds to win.", Side( player.WorldPosition, _data.Hill ), MapCell( _data.Hill ), _config.SecondsToWin );
	}

	/// <summary>"84 m north-east of you": one text for each side, the words around it change with the language.</summary>
	string Side( Vector3 from, Vector3 to )
	{
		var far = Lang.Msg( "{0} m", Meters( from, to ) );
		var side = Compass( from, to );
		return side == "north" ? Lang.Msg( "{0} north of you", far )
			: side == "north-east" ? Lang.Msg( "{0} north-east of you", far )
			: side == "east" ? Lang.Msg( "{0} east of you", far )
			: side == "south-east" ? Lang.Msg( "{0} south-east of you", far )
			: side == "south" ? Lang.Msg( "{0} south of you", far )
			: side == "south-west" ? Lang.Msg( "{0} south-west of you", far )
			: side == "west" ? Lang.Msg( "{0} west of you", far )
			: Lang.Msg( "{0} north-west of you", far );
	}

	void StartAlone()
	{
		if ( !_running && _data.Placed && PlayerCount >= _config.MinPlayers ) StartMatch();
	}

	void StartMatch()
	{
		_held.Clear();
		_holder = "";
		_row = 0;
		_announced = "";
		_running = true;
		_secondsLeft = _config.MatchMinutes * 60;
		PlaceHill();
		foreach ( var p in Players )
			if ( Playing( p ) == "" ) Notify( p, new PluginNotice { Style = "banner", Place = "top", Title = /*lang*/ "King of the Hill", Text = Lang.Msg( "Hold the hill in {0} for {1} seconds", MapCell( _data.Hill ), _config.SecondsToWin ), Icon = "flag", Color = "#ff5050", Seconds = 8f, Sound = "plugin_horn" } );
	}

	/// <summary>To everyone who is not in another game.</summary>
	void Announce( string title, string text, string icon, string sound )
	{
		foreach ( var p in Players )
			if ( Playing( p ) == "" ) Notify( p, new PluginNotice { Id = "hill", Title = title, Text = text, Icon = icon, Color = "#ff5050", Seconds = 5f, Sound = sound } );
	}

	void PlaceHill()
	{
		var zone = AddZone( "hill", _data.Hill, _config.Radius, 20f );
		zone.Wall = _config.WallColor;
		zone.WallDistance = 40f;
		SetTilePlace( _data.Hill );
	}

	void StopMatch()
	{
		_running = false;
		RemoveZone( "hill" );
		SetTilePlace( null );
		foreach ( var p in Players )
		{
			RemoveHud( p, "score" );
			RemoveMarker( p, "hill" );
		}
	}

	void Tick()
	{
		if ( !_running ) return;
		var zone = FindZone( "hill" );
		if ( zone == null ) return;
		var holders = new List<RustPlayer>();
		foreach ( var p in zone.Players ) if ( !p.IsFlying && Playing( p ) == "" ) holders.Add( p );
		// one player, or players who are all teammates of the first
		var contested = false;
		foreach ( var p in holders ) if ( p != holders[0] && !holders[0].IsTeammateOf( p ) ) contested = true;

		var state = contested ? /*lang*/ "<color=#ff5050>Contested</color>" : /*lang*/ "Nobody on the hill";
		var won = false;
		var best = 0;
		var first = "";
		if ( holders.Count > 0 && !contested )
		{
			foreach ( var p in holders )
			{
				var seconds = Held( p ) + 1;
				_held[p.SteamId] = seconds;
				if ( seconds <= best ) continue;
				best = seconds;
				first = p.DisplayName;
			}
			state = holders.Count > 1 ? Lang.Msg( "{0} +{1} holds it", holders[0].DisplayName, holders.Count - 1 ) : Lang.Msg( "{0} holds it", holders[0].DisplayName );
			won = best >= _config.SecondsToWin;
			_row = holders[0].SteamId == _holder ? _row + 1 : 1;
			_holder = holders[0].SteamId;
			if ( !won && _config.SecondsToWin >= 20 && best == _config.SecondsToWin - 10 ) Announce( Lang.Msg( "{0} wins in 10 seconds", first ), /*lang*/ "Get on the hill to stop it", "warning", "plugin_alarm" );
			// 3 seconds in a row, and not the same one twice: two who jump in and out do not fill the screens
			else if ( _row == 3 && _holder != _announced )
			{
				_announced = _holder;
				Announce( Lang.Msg( "{0} took the hill", holders[0].DisplayName ), Lang.Msg( "In {0}, {1} / {2} s", MapCell( _data.Hill ), best, _config.SecondsToWin ), "flag", "plugin_whistle" );
			}
		}
		else _row = 0;
		if ( won ) { Won( holders, /*lang*/ "held the hill and won" ); return; }
		var lead = 0;
		var leader = "";
		foreach ( var p in Players ) if ( Held( p ) > lead ) { lead = Held( p ); leader = p.DisplayName; }
		_secondsLeft--;
		if ( _secondsLeft <= 0 )
		{
			var longest = new List<RustPlayer>();
			foreach ( var p in Players ) if ( lead > 0 && Held( p ) == lead ) longest.Add( p );
			if ( longest.Count > 0 ) { Won( longest, Lang.Msg( "held the hill the longest, {0} s", lead ) ); return; }
			Broadcast( /*lang*/ "Time is up, nobody held the hill." );
			StopMatch();
			return;
		}
		foreach ( var p in Players )
		{
			if ( Playing( p ) != "" ) { RemoveHud( p, "score" ); RemoveMarker( p, "hill" ); continue; }   // in another game
			SetMarker( p, "hill", _data.Hill + Vector3.Up * 80f, /*lang*/ "Hill" );
			SetHud( p, "score", new PluginHudBlock { X = 100, Y = 38, Look = "card", Color = "#ff5050", Icon = "flag", IconSize = 26, Row = true, Text = Lang.Msg( "<b>{0}</b>  {1}\n{2}", Lang.Msg( "King of the Hill" ), $"{_secondsLeft / 60}:{_secondsLeft % 60:00}", Lang.Phrase( state ) ),
				Rows = new List<string> { leader == "" ? $"{Lang.Msg( "Best" )}|-" : $"{Lang.Msg( "Best: {0}", leader.Replace( "|", " " ).Trim() )}|{Lang.Msg( "{0} / {1} s", lead, _config.SecondsToWin )}", $"{Lang.Msg( "You" )}|{Lang.Msg( "{0} s", Held( p ) )}" }, Bar = (float)lead / _config.SecondsToWin } );
		}
	}

	int Held( RustPlayer p ) => _held.ContainsKey( p.SteamId ) ? _held[p.SteamId] : 0;

	void Won( List<RustPlayer> winners, string how )
	{
		var names = "";
		foreach ( var p in winners ) names += (names == "" ? "" : ", ") + p.DisplayName;
		foreach ( var p in Players )
			if ( Playing( p ) == "" || winners.Contains( p ) ) Notify( p, new PluginNotice { Style = "banner", Place = "top", Title = names, Text = how, Icon = "emoji_events", Color = "#ffd200", Seconds = 8f, Sound = "plugin_cheer" } );
		foreach ( var p in winners )
		{
			// the time can run out while they are dead or in another game: their prize waits on the hill
			var away = p.IsDead || Playing( p ) != "";
			foreach ( var prize in _config.Prize )
			{
				var left = away ? prize.Amount : Give( p, prize.Item, prize.Amount );
				if ( left < 1 ) continue;
				Give( SpawnLootBag( away ? _data.Hill : p.WorldPosition, /*lang*/ "Your prize", "", 600f ), prize.Item, left );
				Reply( p, away ? Lang.Msg( "Your prize is on the hill: {0} x {1}.", left, Lang.Name( prize.Item ) ) : Lang.Msg( "Your inventory is full: {0} x {1} in a bag at your feet.", left, Lang.Name( prize.Item ) ) );
			}
		}
		StopMatch();
	}
}
