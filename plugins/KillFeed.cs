// KillFeed: every PvP kill at the top right of the screen: the killer, the weapon as a white shape, the victim, the distance and
// the headshot. An announcer calls first blood and kill streaks; revenge, domination and long shots are marked on the kill's line.
//   /killfeed                  your stats, the top killers, the longest shots
//   /killfeed on|off           show or hide the feed, for you only (kept across visits)
//   /killfeed sound            the announcer's sounds on or off, for you only
// Kills in mini-games (arena, duel) stay out of it, and so does an admin who hides their name or body. Killing a teammate, or the
// same player again within minutes, shows in the feed but counts for nothing.
// Settings: plugins/config/KillFeed.json; stats: plugins/data/KillFeed.json.
// Install: copy this file into the server's data folder, plugins/KillFeed.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class KillFeedConfig
{
	/// <summary>Seconds a kill stays on screen.</summary>
	public float Seconds { get; set; } = 7f;
	/// <summary>Also show the AI survivors: those players kill, and the players they kill.</summary>
	public bool ShowBots { get; set; } = false;
	/// <summary>Also show the deaths no other player caused: animals, falls, hunger...</summary>
	public bool ShowOtherDeaths { get; set; } = false;
	/// <summary>First blood and kill streaks.</summary>
	public bool Announcer { get; set; } = true;
	/// <summary>Players online for first blood to be called.</summary>
	public int FirstBloodPlayers { get; set; } = 3;
	/// <summary>The distance shows past this many meters.</summary>
	public int DistanceFrom { get; set; } = 30;
	/// <summary>Past this many meters it is a long shot, in gold.</summary>
	public int LongShot { get; set; } = 100;
	/// <summary>Killing the same player again counts for the stats and the streak only after this many minutes.</summary>
	public float SameVictimMinutes { get; set; } = 5f;
}

public class KillFeedStats
{
	public string Name { get; set; } = "";
	public int Kills { get; set; }
	public int Deaths { get; set; }
	public int BestStreak { get; set; }
	/// <summary>Meters, and the weapon it was made with.</summary>
	public int Longest { get; set; }
	public string LongestWeapon { get; set; } = "";
	/// <summary>/killfeed off.</summary>
	public bool Hidden { get; set; }
	public bool Muted { get; set; }
}

public class KillFeedData
{
	/// <summary>SteamID → stats and choices.</summary>
	public Dictionary<string, KillFeedStats> Players { get; set; } = new Dictionary<string, KillFeedStats>();
}

public class KillFeed : RustPlugin
{
	const string Accent = "#ff9a3c";

	public override string Description => "Every PvP kill on screen with its weapon and distance, kill streaks and your stats. /killfeed";

	KillFeedConfig _config;
	KillFeedData _data;
	bool _dirty;
	/// <summary>Called already since the plugin started.</summary>
	bool _firstBlood;
	/// <summary>SteamID → kills since their last death.</summary>
	Dictionary<string, int> _streaks = new Dictionary<string, int>();
	/// <summary>SteamID → who killed them last, until they take revenge.</summary>
	Dictionary<string, string> _lastKiller = new Dictionary<string, string>();
	/// <summary>"killer victim" → kills in a row without one back.</summary>
	Dictionary<string, int> _inARow = new Dictionary<string, int>();
	/// <summary>"killer victim" → RealTime of the last kill that counted.</summary>
	Dictionary<string, float> _countedAt = new Dictionary<string, float>();

	public override void OnLoaded()
	{
		_config = LoadConfig<KillFeedConfig>();
		_data = LoadData<KillFeedData>();
		AddCommand( "killfeed", OnCommand, "Your kills, the best killers, the feed on or off", false, "[on | off | sound | top | shots]" );
		AddTile( new PluginTile { Label = "Kill feed", Command = "/killfeed", Icon = "my_location", Category = "Fights and raids", Description = "Your kills, the best killers" } );
		Every( 30f, Save );
	}

	public override void OnUnloaded() => Save();

	void Save()
	{
		if ( !_dirty ) return;
		_dirty = false;
		SaveData( _data );
	}

	KillFeedStats Stats( RustPlayer p )
	{
		if ( !_data.Players.ContainsKey( p.SteamId ) ) _data.Players[p.SteamId] = new KillFeedStats();
		var stats = _data.Players[p.SteamId];
		stats.Name = p.DisplayName;
		return stats;
	}

	int Count( Dictionary<string, int> table, string key ) => table.ContainsKey( key ) ? table[key] : 0;

	// ------------------------------------------------------------------ kills

	RustPlayer PlayerOf( GameObject attacker )
	{
		if ( attacker == null || !attacker.IsValid() ) return null;
		return attacker.Components.GetInAncestorsOrSelf<RustPlayer>();
	}

	/// <summary>An admin who hides their name or their body: nobody must learn they are there.</summary>
	bool Secret( RustPlayer p ) => p.HideName || p.HideBody;

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		var killer = PlayerOf( info.Attacker );
		if ( Playing( player ) != "" || Playing( killer ) != "" || Secret( player ) ) return;   // a mini-game (arena, duel) keeps its own score
		if ( killer != null && killer != player && Secret( killer ) ) return;
		var streakLost = Count( _streaks, player.SteamId );
		_streaks[player.SteamId] = 0;
		if ( killer == null || killer == player ) { OtherDeath( player, info ); return; }

		var pair = $"{killer.SteamId} {player.SteamId}";
		var mate = killer.IsTeammateOf( player );
		var meters = ShotMeters( player, killer, info );
		var marks = Marks( info, meters );
		if ( !mate )
		{
			if ( _lastKiller.ContainsKey( killer.SteamId ) && _lastKiller[killer.SteamId] == player.SteamId )
			{
				_lastKiller.Remove( killer.SteamId );
				marks += "  <color=#9a9a9a>revenge</color>";
			}
			_lastKiller[player.SteamId] = killer.SteamId;
			if ( _inARow.Count > 2000 ) _inARow.Clear();
			_inARow.Remove( $"{player.SteamId} {killer.SteamId}" );
			_inARow[pair] = Count( _inARow, pair ) + 1;
			if ( _inARow[pair] == 3 ) marks += "  <color=#9a9a9a>domination</color>";
		}
		if ( streakLost >= 5 ) marks += $"  <color=#9a9a9a>ends a streak of {streakLost}</color>";
		Line( killer.DisplayName, KillIcon( info ), player.DisplayName + marks, Accent, "" );

		if ( mate || (_countedAt.ContainsKey( pair ) && RealTime.Now - _countedAt[pair] < _config.SameVictimMinutes * 60f) ) return;
		if ( _countedAt.Count > 2000 ) _countedAt.Clear();
		_countedAt[pair] = RealTime.Now;
		Stats( player ).Deaths++;
		var mine = Stats( killer );
		mine.Kills++;
		var streak = Count( _streaks, killer.SteamId ) + 1;
		_streaks[killer.SteamId] = streak;
		if ( streak > mine.BestStreak ) mine.BestStreak = streak;
		if ( meters > mine.Longest )
		{
			mine.Longest = meters;
			mine.LongestWeapon = info.Weapon;
		}
		_dirty = true;
		if ( _config.Announcer ) Announce( killer, streak );
	}

	public override void OnBotKilled( HostileBot bot, RustPlayer killer, RustLegacy.DamageInfo info )
	{
		// not the NPCs of a plugin (the arena's bots)
		if ( !_config.ShowBots || bot.IsPluginNpc || killer == null || Secret( killer ) ) return;
		Line( killer.DisplayName, KillIcon( info ), $"<color=#b0b0b0>{bot.DisplayName}</color>" + Marks( info, 0 ), Accent, "" );
	}

	/// <summary>An AI survivor, an animal, a fall: only with their settings.</summary>
	void OtherDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		HostileBot bot = null;
		Animal animal = null;
		if ( info.Attacker != null && info.Attacker.IsValid() )
		{
			bot = info.Attacker.Components.GetInAncestorsOrSelf<HostileBot>();
			animal = info.Attacker.Components.GetInAncestorsOrSelf<Animal>();
		}
		if ( bot != null )
		{
			if ( _config.ShowBots && !bot.IsPluginNpc ) Line( bot.DisplayName, KillIcon( info ), player.DisplayName + Marks( info, 0 ), "#b0b0b0", "" );
			return;
		}
		if ( !_config.ShowOtherDeaths ) return;
		var cause = animal != null && animal.Species != null ? animal.Species.Name : "Died";
		Line( cause, animal != null ? "pets" : "close", player.DisplayName, "#b0b0b0", "" );
	}

	/// <summary>Meters of a shot from a gun or a bow; 0 for anything else (a charge can blow up far from its owner).</summary>
	int ShotMeters( RustPlayer victim, RustPlayer killer, RustLegacy.DamageInfo info )
	{
		if ( string.IsNullOrEmpty( info.Weapon ) ) return 0;
		var weapon = ItemDatabase.Find( info.Weapon );
		return weapon != null && weapon.IsFirearm ? Meters( killer.WorldPosition, victim.WorldPosition ) : 0;
	}

	/// <summary>The distance and the headshot, after the victim's name.</summary>
	string Marks( RustLegacy.DamageInfo info, int meters )
	{
		var marks = "";
		if ( meters > _config.LongShot ) marks += $"  <color=#ffd200>{meters} m, long shot</color>";
		else if ( meters > _config.DistanceFrom ) marks += $"  <color=#9a9a9a>{meters} m</color>";
		if ( info.Bone != null && RustLegacy.BodyParts.Classify( info.Bone ) == RustLegacy.BodyPart.Head ) marks += "  <color=#ff5a4d>HS</color>";
		return marks;
	}

	string KillIcon( RustLegacy.DamageInfo info )
	{
		var image = ItemImage( info.Weapon, true );
		if ( image != "" ) return image;
		if ( info.Weapon == "Car" ) return "directions_car";
		// no weapon: a blast, or a wound that bled
		return info.Type == RustLegacy.DamageType.Explosion ? "local_fire_department" : "close";
	}

	/// <summary>One line of the feed.</summary>
	void Line( string title, string icon, string text, string color, string sound )
	{
		Send( new PluginNotice { Style = "kill", Title = title, Icon = icon, Text = text, Color = color, Seconds = _config.Seconds }, sound );
	}

	/// <summary>To everyone who shows the feed; the sound to those who keep it on.</summary>
	void Send( PluginNotice notice, string sound )
	{
		foreach ( var p in Players )
		{
			var known = _data.Players.ContainsKey( p.SteamId );
			if ( known && _data.Players[p.SteamId].Hidden ) continue;
			notice.Sound = known && _data.Players[p.SteamId].Muted ? "" : sound;
			Notify( p, notice );
		}
	}

	void Announce( RustPlayer killer, int streak )
	{
		if ( !_firstBlood && PlayerCount >= _config.FirstBloodPlayers )
		{
			_firstBlood = true;
			Send( new PluginNotice { Id = "call", Style = "banner", Place = "top", Title = "First blood", Text = killer.DisplayName, Icon = "my_location", Color = "#ff5a4d", Seconds = 4f }, "plugin_streak_1" );
		}
		else if ( streak == 3 ) Line( killer.DisplayName, "local_fire_department", "3 in a row", "#ffd200", "plugin_streak_1" );
		else if ( streak == 5 ) Line( killer.DisplayName, "local_fire_department", "5 in a row, rampage", "#ff9a3c", "plugin_streak_2" );
		else if ( streak == 7 ) Line( killer.DisplayName, "local_fire_department", "7 in a row, unstoppable", "#ff5a4d", "plugin_streak_2" );
		else if ( streak == 10 )
			Send( new PluginNotice { Id = "call", Style = "banner", Place = "top", Title = killer.DisplayName, Text = "10 kills without dying", Icon = "military_tech", Color = "#ffd200", Seconds = 6f }, "plugin_streak_3" );
	}

	// ------------------------------------------------------------------ window

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "top" || what == "shots" ) { Best( p, what ); return; }
		var stats = Stats( p );
		if ( what == "on" || what == "off" ) { stats.Hidden = what == "off"; _dirty = true; }
		else if ( what == "sound" ) { stats.Muted = !stats.Muted; _dirty = true; }
		else if ( what != "" ) { Reply( p, "/killfeed, /killfeed on, /killfeed off, /killfeed sound" ); return; }
		Mine( p, stats );
	}

	PluginMenu Window( string tab )
	{
		var menu = new PluginMenu { Title = "Kill feed", Icon = "my_location", Color = Accent, Wide = true, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = "My stats", Icon = "person", Command = "/killfeed", Selected = tab == "" } );
		menu.Tabs.Add( new PluginMenuButton { Label = "Top killers", Icon = "emoji_events", Command = "/killfeed top", Selected = tab == "top" } );
		menu.Tabs.Add( new PluginMenuButton { Label = "Longest shots", Icon = "my_location", Command = "/killfeed shots", Selected = tab == "shots" } );
		return menu;
	}

	string Ratio( KillFeedStats s ) => $"{(float)s.Kills / Math.Max( 1, s.Deaths ):0.00}";

	void Mine( RustPlayer p, KillFeedStats s )
	{
		var menu = Window( "" );
		menu.Stats.Add( new PluginMenuStat { Label = "Kills", Value = $"{s.Kills:#,0}", Icon = "my_location" } );
		menu.Stats.Add( new PluginMenuStat { Label = "Deaths", Value = $"{s.Deaths:#,0}", Icon = "close", Color = "#b0b0b0" } );
		menu.Stats.Add( new PluginMenuStat { Label = "K/D", Value = Ratio( s ), Icon = "leaderboard" } );
		menu.Stats.Add( new PluginMenuStat { Label = "Best streak", Value = $"{s.BestStreak}", Icon = "local_fire_department", Color = "#ffd200" } );
		menu.Buttons.Add( new PluginMenuButton { Group = "Records", Label = "Longest shot", Description = s.Longest > 0 ? s.LongestWeapon : "None yet", Note = s.Longest > 0 ? $"{s.Longest} m" : "", Item = s.LongestWeapon, Icon = "my_location" } );
		menu.Buttons.Add( new PluginMenuButton { Group = "Records", Label = "Current streak", Description = "Kills since your last death", Note = $"{Count( _streaks, p.SteamId )}", Icon = "local_fire_department" } );
		menu.Buttons.Add( new PluginMenuButton { Group = "On your screen", Label = "Kill feed", Note = s.Hidden ? "Off" : "On", Icon = "my_location", Selected = !s.Hidden, Command = s.Hidden ? "/killfeed on" : "/killfeed off" } );
		menu.Buttons.Add( new PluginMenuButton { Group = "On your screen", Label = "Announcer sounds", Note = s.Muted ? "Off" : "On", Icon = "volume_up", Selected = !s.Muted, Command = "/killfeed sound" } );
		menu.Footer = $"PvP only. Teammates do not count, nor the same player twice within {_config.SameVictimMinutes:0.#} min.";
		ShowMenu( p, menu );
	}

	int Score( string id, bool shots ) => shots ? _data.Players[id].Longest : _data.Players[id].Kills;

	/// <summary>The ten best by kills, or by longest shot.</summary>
	void Best( RustPlayer p, string tab )
	{
		var shots = tab == "shots";
		var top = new List<string>();
		foreach ( var id in new List<string>( _data.Players.Keys ) )
		{
			var score = Score( id, shots );
			if ( score <= 0 ) continue;
			var at = top.Count;
			while ( at > 0 && score > Score( top[at - 1], shots ) ) at--;
			if ( at >= 10 ) continue;
			top.Insert( at, id );
			if ( top.Count > 10 ) top.RemoveAt( 10 );
		}
		var menu = Window( tab );
		if ( top.Count == 0 ) menu.Text = "Nobody yet.";
		for ( var i = 0; i < top.Count; i++ )
		{
			var s = _data.Players[top[i]];
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = $"{i + 1}.  {s.Name}",
				Description = shots ? s.LongestWeapon : $"K/D {Ratio( s )}, best streak {s.BestStreak}",
				Note = shots ? $"{s.Longest} m" : $"{s.Kills:#,0} kills",
				Item = shots ? s.LongestWeapon : "",
				Selected = top[i] == p.SteamId,
				Color = i == 0 ? "#ffd700" : i == 1 ? "#c0c0c0" : i == 2 ? "#cd7f32" : "",
			} );
		}
		ShowMenu( p, menu );
	}
}
