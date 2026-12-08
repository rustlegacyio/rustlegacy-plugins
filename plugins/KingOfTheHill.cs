// KingOfTheHill: a hill to hold. Stand on it alone, or with your teammates only, and your seconds add up; the first to
// SecondsToWin gets the prize. With an enemy on the hill, nobody scores. Everyone sees the score, a marker to the hill and,
// up close, its red wall. Nothing else changes: weapons, deaths and bags are the server's.
// Admins: stand where the hill should be and type /koth here, then /koth start (/koth stop ends it). Everyone: /koth.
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
	/// <summary>A match nobody wins ends after this many minutes.</summary>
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

	public override string TileNote( RustPlayer player ) => _running ? "On now" : "";

	public override void OnLoaded()
	{
		_config = LoadConfig<HillConfig>();
		if ( _config.SecondsToWin < 1 ) _config.SecondsToWin = 1;
		_data = LoadData<HillData>();
		AddCommand( "koth", OnCommand, "Where the hill is (admins: here, start, stop)", false, "" );
		AddTile( new PluginTile { Label = "King of the Hill", Command = "/koth", Icon = "landscape", Category = "Play", Description = "Where the hill is" } );
		Every( 1f, Tick );
		if ( _config.EveryMinutes > 0 ) Every( _config.EveryMinutes * 60f, StartAlone );
	}

	void OnCommand( ChatCommand cmd )
	{
		var what = cmd.Arg( 0 );
		if ( what == "" ) { Tell( cmd.Player ); return; }
		if ( !IsAdmin( cmd.Player ) ) { Reply( cmd.Player, "Admins only." ); return; }
		if ( what == "here" )
		{
			_data.Hill = cmd.Player.WorldPosition;
			_data.Placed = true;
			SaveData( _data );
			if ( _running ) PlaceHill();
			Reply( cmd.Player, "The hill is here. Start a match with /koth start." );
		}
		else if ( what == "start" )
		{
			if ( !_data.Placed ) Reply( cmd.Player, "No hill yet: stand where it should be and type /koth here." );
			else if ( _running ) Reply( cmd.Player, "A match is on already." );
			else StartMatch();
		}
		else if ( what == "stop" )
		{
			if ( _running ) Broadcast( "An admin stopped King of the Hill." );
			else Reply( cmd.Player, "No match now." );
			StopMatch();
		}
		else Reply( cmd.Player, "/koth, /koth here, /koth start, /koth stop" );
	}

	void Tell( RustPlayer player )
	{
		if ( !_running ) { Reply( player, "No match now." ); return; }
		Reply( player, $"The hill is {Meters( player.WorldPosition, _data.Hill )} m {Compass( player.WorldPosition, _data.Hill )} of you, in {MapCell( _data.Hill )}. "
			+ $"Hold it {_config.SecondsToWin} seconds to win." );
	}

	void StartAlone()
	{
		if ( !_running && _data.Placed && PlayerCount >= _config.MinPlayers ) StartMatch();
	}

	void StartMatch()
	{
		_held.Clear();
		_running = true;
		_secondsLeft = _config.MatchMinutes * 60;
		PlaceHill();
		NotifyAll( new PluginNotice { Style = "banner", Place = "top", Title = "King of the Hill", Text = $"Hold the hill in {MapCell( _data.Hill )} for {_config.SecondsToWin} seconds", Icon = "flag", Color = "#ff5050", Seconds = 8f, Sound = "plugin_horn" } );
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

		var state = contested ? "<color=#ff5050>Contested</color>" : "Nobody on the hill";
		var won = false;
		var best = 0;
		if ( holders.Count > 0 && !contested )
		{
			foreach ( var p in holders )
			{
				var seconds = Held( p ) + 1;
				_held[p.SteamId] = seconds;
				if ( seconds > best ) best = seconds;
			}
			state = $"{holders[0].DisplayName}{(holders.Count > 1 ? $" +{holders.Count - 1}" : "")} holds it";
			won = best >= _config.SecondsToWin;
		}
		if ( won ) { Won( holders ); return; }
		_secondsLeft--;
		if ( _secondsLeft <= 0 )
		{
			Broadcast( "Time is up, nobody held the hill long enough." );
			StopMatch();
			return;
		}
		var lead = 0;
		var leader = "";
		foreach ( var p in Players ) if ( Held( p ) > lead ) { lead = Held( p ); leader = p.DisplayName; }
		foreach ( var p in Players )
		{
			if ( Playing( p ) != "" ) { RemoveHud( p, "score" ); RemoveMarker( p, "hill" ); continue; }   // in another game
			SetMarker( p, "hill", _data.Hill + Vector3.Up * 80f, "Hill" );
			SetHud( p, "score", new PluginHudBlock { X = 100, Y = 38, Look = "card", Color = "#ff5050", Icon = "flag", IconSize = 26, Row = true, Text = $"<b>King of the Hill</b>  {_secondsLeft / 60}:{_secondsLeft % 60:00}\n{state}",
				Rows = new List<string> { leader == "" ? "Best|-" : $"Best: {leader.Replace( "|", " " )}|{lead} / {_config.SecondsToWin} s", $"You|{Held( p )} s" }, Bar = (float)lead / _config.SecondsToWin } );
		}
	}

	int Held( RustPlayer p ) => _held.ContainsKey( p.SteamId ) ? _held[p.SteamId] : 0;

	void Won( List<RustPlayer> winners )
	{
		var names = "";
		foreach ( var p in winners ) names += (names == "" ? "" : ", ") + p.DisplayName;
		NotifyAll( new PluginNotice { Style = "banner", Place = "top", Title = names, Text = "held the hill and won", Icon = "emoji_events", Color = "#ffd200", Seconds = 8f, Sound = "plugin_cheer" } );
		foreach ( var p in winners )
			foreach ( var prize in _config.Prize )
			{
				var left = Give( p, prize.Item, prize.Amount );
				if ( left < 1 ) continue;
				Give( SpawnLootBag( p.WorldPosition, "Your prize", "", 600f ), prize.Item, left );
				Reply( p, $"Your inventory is full: {left} x {prize.Item} in a bag at your feet." );
			}
		StopMatch();
	}
}
