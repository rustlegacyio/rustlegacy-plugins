// Levels: experience for gathering, crafting, hunting, zombies, AI survivors and player kills. 100 x your level XP to go up; a death
// costs a quarter of the XP of the level under way, never a level. Each level gives a skill point, spent in /skills.
//   /skills (or /level)        your level and your skills: one click spends a point. Tabs: Top players, How to earn
//   /skills xp <player> <n>    admins: give experience
// Every skill has 5 ranks: Lumberjack, Miner, Hunter, Runner, Tough skin, Medic and Scavenger. Points can be taken back for free
// once a day. A thin bar above the belt shows the XP you earn for a few seconds; the level is a tag in the chat.
// Kills and deaths in a mini-game (Arena, Duel...) do not count, and the same victim counts every 30 minutes.
// Install: copy this file into the server's data folder, plugins/Levels.cs. Settings: plugins/config/Levels.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class LevelsFind
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
}

public class LevelsConfig
{
	/// <summary>XP to leave level N: N times this.</summary>
	public int XpPerLevel { get; set; } = 100;
	public int MaxLevel { get; set; } = 100;
	/// <summary>Share of the XP of the level under way that a death takes, 0 to 1.</summary>
	public float DeathLoss { get; set; } = 0.25f;
	/// <summary>XP for 100 resources gathered (wood, ore, meat...).</summary>
	public float GatherXpPer100 { get; set; } = 10f;
	/// <summary>XP for a minute of crafting, counted on the recipe's own time: a fast-craft server or a workbench gives neither more nor less.</summary>
	public float CraftXpPerMinute { get; set; } = 10f;
	public float SmallAnimalXp { get; set; } = 5f;
	/// <summary>Wolves, bears and mutants.</summary>
	public float PredatorXp { get; set; } = 25f;
	public float ZombieXp { get; set; } = 20f;
	public float SurvivorXp { get; set; } = 40f;
	public float PlayerXp { get; set; } = 60f;
	/// <summary>Minutes before the same victim gives XP to the same killer again.</summary>
	public float SameVictimMinutes { get; set; } = 30f;
	/// <summary>The XP bar: "gain" (a few seconds when XP comes in), "always" or "off".</summary>
	public string XpBar { get; set; } = "gain";
	/// <summary>"Lv 12" before the names in the chat.</summary>
	public bool ChatTag { get; set; } = true;
	/// <summary>What Scavenger may find in a crate.</summary>
	public List<LevelsFind> Finds { get; set; } = new List<LevelsFind>
	{
		F( "Cloth", 10 ), F( "Metal Fragments", 25 ), F( "Gunpowder", 10 ), F( "9mm Ammo", 12 ), F( "Shotgun Shells", 6 ),
		F( "Low Quality Metal", 2 ), F( "Small Medkit", 1 ), F( "Can of Beans", 1 ),
	};

	static LevelsFind F( string item, int amount ) => new LevelsFind { Item = item, Amount = amount };
}

public class LevelsPlayer
{
	public string Name { get; set; } = "";
	public int Level { get; set; } = 1;
	/// <summary>XP in the level under way.</summary>
	public float Xp { get; set; }
	/// <summary>Skill id → rank.</summary>
	public Dictionary<string, int> Skills { get; set; } = new Dictionary<string, int>();
	/// <summary>UTC day of the last free reset.</summary>
	public long ResetDay { get; set; }
}

public class LevelsData
{
	/// <summary>SteamID → progress.</summary>
	public Dictionary<string, LevelsPlayer> Players { get; set; } = new Dictionary<string, LevelsPlayer>();
}

public class LevelsSkill
{
	public string Id { get; set; } = "";
	public string Title { get; set; } = "";
	public string Icon { get; set; } = "";
	public int PerRank { get; set; }
}

/// <summary>What a player's XP bar shows: gains add up while it is on screen.</summary>
public class LevelsGain
{
	public float Sum { get; set; }
	public bool Fresh { get; set; }
	public float Until { get; set; }
}

public class Levels : RustPlugin
{
	const string Accent = "#ccff00";
	const int MaxRank = 5;

	public override string Description => /*lang*/ "Levels earned by gathering, crafting, hunting and fighting, and skill points to spend. /skills";

	LevelsConfig _config;
	LevelsData _data;
	bool _dirty;
	/// <summary>Tough skin's smaller hit is on its way through CanTakeDamage: it passes.</summary>
	bool _softened;
	readonly List<LevelsSkill> _skills = new List<LevelsSkill>();
	readonly Dictionary<string, LevelsGain> _gains = new Dictionary<string, LevelsGain>();
	/// <summary>"SteamID skill" → part of a unit a gathering bonus still owes.</summary>
	readonly Dictionary<string, float> _carry = new Dictionary<string, float>();
	/// <summary>"killer victim" → RealTime of the last kill that counted.</summary>
	readonly Dictionary<string, float> _kills = new Dictionary<string, float>();
	/// <summary>"SteamID crate" → the crate, once searched.</summary>
	readonly Dictionary<string, GameObject> _crates = new Dictionary<string, GameObject>();
	/// <summary>SteamID → the speed Runner last set.</summary>
	readonly Dictionary<string, float> _speed = new Dictionary<string, float>();

	public override string TileNote( RustPlayer player ) => Points( Of( player ) ) > 0 ? Lang.Msg( "{0} to spend", Points( Of( player ) ) ) : Lang.Msg( "Level {0}", Of( player ).Level );

	public override void OnLoaded()
	{
		_config = LoadConfig<LevelsConfig>();
		_config.XpPerLevel = Math.Max( 1, _config.XpPerLevel );
		_config.MaxLevel = Math.Max( 2, _config.MaxLevel );
		_data = LoadData<LevelsData>();
		AddSkill( "lumberjack", /*lang*/ "Lumberjack", "forest", 10 );
		AddSkill( "miner", /*lang*/ "Miner", "terrain", 10 );
		AddSkill( "hunter", /*lang*/ "Hunter", "pets", 10 );
		AddSkill( "runner", /*lang*/ "Runner", "directions_run", 3 );
		AddSkill( "skin", /*lang*/ "Tough skin", "shield", 3 );
		AddSkill( "medic", /*lang*/ "Medic", "healing", 2 );
		AddSkill( "scavenger", /*lang*/ "Scavenger", "inventory_2", 4 );
		AddCommand( "skills", OnSkills, /*lang*/ "Your level and skills", false, "[top | earn]" );
		AddCommand( "level", OnSkills, /*lang*/ "Your level and skills" );
		AddTile( new PluginTile { Label = /*lang*/ "Skills", Command = "/skills", Icon = "trending_up", Category = "Money", Description = /*lang*/ "Your level and skills" } );
		foreach ( var p in Players ) Welcome( p );
		Every( 1f, ShowBars );
		Every( 5f, RunAll );
		Every( 30f, Save );
		Every( 600f, Forget );
	}

	void AddSkill( string id, string title, string icon, int perRank ) =>
		_skills.Add( new LevelsSkill { Id = id, Title = title, Icon = icon, PerRank = perRank } );

	/// <summary>What a skill gives at this rank.</summary>
	string Gives( LevelsSkill skill, int rank )
	{
		var n = rank * skill.PerRank;
		if ( skill.Id == "lumberjack" ) return Lang.Msg( "+{0}% wood", n );
		if ( skill.Id == "miner" ) return Lang.Msg( "+{0}% ore and stones", n );
		if ( skill.Id == "hunter" ) return Lang.Msg( "+{0}% from carcasses", n );
		if ( skill.Id == "runner" ) return Lang.Msg( "+{0}% speed", n );
		if ( skill.Id == "skin" ) return Lang.Msg( "-{0}% damage from animals and zombies", n );
		if ( skill.Id == "medic" ) return Lang.Msg( "+{0} health from a bandage or a medkit", n );
		return Lang.Msg( "{0}% chance of an extra find in a crate", n );
	}

	public override void OnUnloaded() => Save();

	void Save()
	{
		if ( !_dirty ) return;
		_dirty = false;
		SaveData( _data );
	}

	public override void OnPlayerConnected( RustPlayer player ) => Welcome( player );
	public override void OnPlayerRespawned( RustPlayer player ) => Run( player );
	public override void OnPlayerDisconnected( RustPlayer player )
	{
		_gains.Remove( player.SteamId );
		_speed.Remove( player.SteamId );
	}

	void Welcome( RustPlayer p )
	{
		Of( p ).Name = p.DisplayName;
		Tag( p );
		Run( p );
		if ( _config.XpBar == "always" ) Bar( p, 0f );
	}

	LevelsPlayer Of( RustPlayer p )
	{
		if ( !_data.Players.ContainsKey( p.SteamId ) ) _data.Players[p.SteamId] = new LevelsPlayer { Name = p.DisplayName };
		return _data.Players[p.SteamId];
	}

	int Rank( LevelsPlayer d, string skill ) => d.Skills.ContainsKey( skill ) ? d.Skills[skill] : 0;

	int Points( LevelsPlayer d )
	{
		var points = d.Level - 1;
		var room = 0;
		foreach ( var skill in _skills )
		{
			points -= Rank( d, skill.Id );
			room += MaxRank - Rank( d, skill.Id );
		}
		return Math.Clamp( points, 0, room );   // no more points than ranks left to buy
	}

	float Needed( LevelsPlayer d ) => d.Level * (float)_config.XpPerLevel;

	void Tag( RustPlayer p )
	{
		if ( _config.ChatTag ) SetChatTag( p, $"Lv {Of( p ).Level}", Accent );
	}

	// ------------------------------------------------------------------ experience

	void AddXp( RustPlayer p, float amount )
	{
		var d = Of( p );
		if ( amount <= 0f || d.Level >= _config.MaxLevel ) return;
		d.Xp += amount;
		_dirty = true;
		var before = d.Level;
		while ( d.Level < _config.MaxLevel && d.Xp >= Needed( d ) )
		{
			d.Xp -= Needed( d );
			d.Level++;
		}
		if ( d.Level >= _config.MaxLevel ) d.Xp = 0f;
		if ( !_gains.ContainsKey( p.SteamId ) ) _gains[p.SteamId] = new LevelsGain();
		var gain = _gains[p.SteamId];
		gain.Sum += amount;
		gain.Fresh = true;
		if ( d.Level == before ) return;
		Tag( p );
		var points = Points( d );
		Notify( p, new PluginNotice { Id = "level", Title = Lang.Msg( "Level {0}", d.Level ), Text = points == 0 ? "" : points == 1 ? Lang.Msg( "{0} skill point to spend", points ) : Lang.Msg( "{0} skill points to spend", points ), Accept = points == 0 ? "" : "/skills", AcceptText = /*lang*/ "Skills", RefuseText = /*lang*/ "Not now",
			Icon = "military_tech", Color = Accent, Seconds = 7, Sound = "plugin_level" } );
	}

	/// <summary>Once a second: one update for everything earned since, and the bars that were up long enough go away.</summary>
	void ShowBars()
	{
		if ( _gains.Count == 0 ) return;
		foreach ( var p in Players )
		{
			if ( !_gains.ContainsKey( p.SteamId ) ) continue;
			var gain = _gains[p.SteamId];
			if ( gain.Fresh )
			{
				gain.Fresh = false;
				gain.Until = RealTime.Now + 4f;
				if ( _config.XpBar != "off" ) Bar( p, gain.Sum );
			}
			else if ( RealTime.Now > gain.Until )
			{
				_gains.Remove( p.SteamId );
				if ( _config.XpBar == "always" ) Bar( p, 0f );
				else RemoveHud( p, "xp" );
			}
		}
	}

	void Bar( RustPlayer p, float gained )
	{
		var d = Of( p );
		SetHud( p, "xp", new PluginHudBlock
		{
			X = 50, Y = 88, Look = "pill", Color = Accent, Bar = d.Level >= _config.MaxLevel ? 1f : d.Xp / Needed( d ),
			Text = gained >= 1f ? Lang.Msg( "<color={0}>Lv {1}</color>   +{2} XP", Accent, d.Level, $"{(int)gained:#,0}" ) : Lang.Msg( "<color={0}>Lv {1}</color>", Accent, d.Level ),
			TextCss = "font-size: 15px", BarCss = "width: 170px; height: 3px; border-width: 0px",
		} );
	}

	public override int? OnGather( RustPlayer player, ItemDefinition item, int amount )
	{
		if ( amount <= 0 || Playing( player ) != "" ) return null;
		AddXp( player, amount * _config.GatherXpPer100 / 100f );
		var title = item.Title;
		var skill = "hunter";
		if ( title == "Wood" ) skill = "lumberjack";
		else if ( title == "Metal Ore" || title == "Sulfur Ore" || title == "Stones" ) skill = "miner";
		var rank = Rank( Of( player ), skill );
		if ( rank == 0 ) return null;
		// a hit gives a few units at a time: the parts of a unit add up
		var key = $"{player.SteamId} {skill}";
		var bonus = amount * rank * 0.1f + (_carry.ContainsKey( key ) ? _carry[key] : 0f);
		var whole = (int)bonus;
		_carry[key] = bonus - whole;
		return amount + whole;
	}

	public override void OnCrafted( RustPlayer player, ItemDefinition item, int count )
	{
		if ( Playing( player ) != "" ) return;
		var recipe = RecipeOf( item.DisplayTitle );
		if ( recipe != null ) AddXp( player, recipe.Duration * count / Math.Max( 1, recipe.Amount ) / 60f * _config.CraftXpPerMinute );
	}

	public override void OnAnimalKilled( string kind, string species, Vector3 position, RustPlayer killer, RustLegacy.DamageInfo info )
	{
		if ( killer == null || Playing( killer ) != "" ) return;
		if ( kind == "zombie" ) AddXp( killer, _config.ZombieXp );
		else if ( kind == "mutant" || species == "Wolf" || species == "Bear" ) AddXp( killer, _config.PredatorXp );
		else AddXp( killer, _config.SmallAnimalXp );
	}

	public override void OnBotKilled( HostileBot bot, RustPlayer killer, RustLegacy.DamageInfo info )
	{
		// a plugin's NPCs come back at will: no XP
		if ( killer != null && !bot.IsPluginNpc && Playing( killer ) == "" ) AddXp( killer, _config.SurvivorXp );
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		if ( Playing( player ) != "" ) return;
		var d = Of( player );
		var lost = d.Xp * Math.Clamp( _config.DeathLoss, 0f, 1f );
		d.Xp -= lost;
		if ( _config.XpBar == "always" ) Bar( player, 0f );
		_dirty = true;
		if ( lost >= 1f ) Reply( player, Lang.Msg( "This death cost you <color=#ff7a6b>{0} XP</color>.", $"{(int)lost:#,0}" ) );

		var killer = info.Attacker != null ? info.Attacker.Components.GetInAncestorsOrSelf<RustPlayer>() : null;
		if ( killer == null || killer == player || player.LifeSeconds < 120f || Playing( killer ) != "" ) return;   // a fresh spawn is no prize
		if ( TeamOf( killer.SteamId ).Contains( player.SteamId ) || CallPlugin( "Clans", "same", killer.SteamId, player.SteamId ) == "yes" ) return;
		var key = $"{killer.SteamId} {player.SteamId}";
		if ( _kills.ContainsKey( key ) && RealTime.Now - _kills[key] < _config.SameVictimMinutes * 60f ) return;
		_kills[key] = RealTime.Now;
		AddXp( killer, _config.PlayerXp );
	}

	/// <summary>Kills too old to matter and crates that are gone.</summary>
	void Forget()
	{
		foreach ( var key in new List<string>( _kills.Keys ) ) if ( RealTime.Now - _kills[key] > _config.SameVictimMinutes * 60f ) _kills.Remove( key );
		foreach ( var key in new List<string>( _crates.Keys ) ) if ( !_crates[key].IsValid() ) _crates.Remove( key );
	}

	// ------------------------------------------------------------------ what the skills do

	/// <summary>Every 5 s: another plugin may have put a speed back to 1, or a mini-game ended.</summary>
	void RunAll()
	{
		foreach ( var p in Players ) Run( p );
	}

	/// <summary>Runner changes the game's own speed or ours, never one another plugin set; jump and gravity stay as they are.</summary>
	void Run( RustPlayer p )
	{
		var rank = Rank( Of( p ), "runner" );
		var last = _speed.ContainsKey( p.SteamId ) ? _speed[p.SteamId] : 1f;
		if ( rank == 0 && last == 1f ) return;
		var now = p.PluginMovement;
		if ( Math.Abs( now.x - 1f ) > 0.001f && Math.Abs( now.x - last ) > 0.001f ) return;
		var speed = Playing( p ) != "" ? 1f : 1f + rank * 0.03f;
		_speed[p.SteamId] = speed;
		if ( Math.Abs( now.x - speed ) > 0.001f ) SetMovement( p, speed, now.y, now.z );
	}

	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		if ( _softened || info.Attacker == null || Playing( victim ) != "" ) return null;
		var rank = Rank( Of( victim ), "skin" );
		if ( rank == 0 || info.Attacker.Components.GetInAncestorsOrSelf<Animal>() == null ) return null;
		// a hook cannot change a hit: this one is refused and a smaller one lands in its place
		_softened = true;
		victim.TakeDamage( new RustLegacy.DamageInfo( info.Amount * (1f - rank * 0.03f), info.Type, info.Attacker, info.Position ) );
		_softened = false;
		return false;
	}

	public override void OnItemUsed( RustPlayer player, ItemDefinition item )
	{
		if ( item.Title != "Bandage" && item.Title != "Small Medkit" && item.Title != "Large Medkit" ) return;
		var rank = Rank( Of( player ), "medic" );
		if ( rank > 0 && !player.IsDead && Playing( player ) == "" ) player.Health = Math.Min( player.MaxHealth, player.Health + rank * 2f );
	}

	public override bool? CanLoot( RustPlayer player, GameObject container )
	{
		var rank = Rank( Of( player ), "scavenger" );
		// a crate of the world, not a bag nor someone's box
		if ( rank == 0 || _config.Finds.Count == 0 || !container.Tags.Has( "lootable" ) || container.Components.Get<LootSack>() != null ) return null;
		var key = $"{player.SteamId} {container.Id}";
		if ( _crates.ContainsKey( key ) ) return null;
		_crates[key] = container;
		if ( Game.Random.Float( 0f, 100f ) >= rank * 4f ) return null;
		var find = _config.Finds[Game.Random.Int( 0, _config.Finds.Count - 1 )];
		var found = find.Amount - Give( player, find.Item, find.Amount );
		if ( found > 0 )
			Notify( player, new PluginNotice { Title = /*lang*/ "Scavenger", Text = Lang.Msg( "You also found {0} x {1}", found, Lang.Name( find.Item ) ), Icon = find.Item, Color = Accent, Seconds = 4 } );
		return null;
	}

	// ------------------------------------------------------------------ window

	void OnSkills( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "top" ) Top( p );
		else if ( what == "earn" ) Earn( p );
		else if ( what == "up" ) Up( p, cmd.Arg( 1 ) );
		else if ( what == "reset" ) ResetSkills( p );
		else if ( what == "xp" && IsAdmin( p ) )
		{
			var target = cmd.Args.Length > 1 ? FindPlayer( cmd.Args[1] ) : null;
			int amount = 0;
			int.TryParse( cmd.Arg( 2 ), out amount );
			if ( target == null || amount < 1 || amount > 1000000 ) { Reply( p, "/skills xp <player> <1 to 1000000>" ); return; }
			AddXp( target, amount );
			Reply( p, Lang.Msg( "{0} is level <b>{1}</b>.", target.DisplayName, Of( target ).Level ) );
		}
		else Skills( p );
	}

	PluginMenu Window( RustPlayer p, string tab )
	{
		var d = Of( p );
		var menu = new PluginMenu { Title = /*lang*/ "Skills", Icon = "trending_up", Color = Accent, Wide = true, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Skills", Icon = "bolt", Command = "/skills", Selected = tab == "skills" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Top players", Icon = "leaderboard", Command = "/skills top", Selected = tab == "top" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "How to earn", Icon = "school", Command = "/skills earn", Selected = tab == "earn" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Level", Value = d.Level.ToString(), Icon = "military_tech" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "XP to the next level", Value = d.Level >= _config.MaxLevel ? /*lang*/ "Max" : $"{(int)d.Xp:#,0} / {(int)Needed( d ):#,0}", Icon = "trending_up" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Skill points", Value = Points( d ).ToString(), Icon = "bolt", Color = Points( d ) > 0 ? "#ccff00" : "" } );
		return menu;
	}

	// TimeSpan is not available in the script engine: 10,000,000 ticks per second.
	long Now() => DateTime.UtcNow.Ticks / 10_000_000;

	void Skills( RustPlayer p )
	{
		var d = Of( p );
		var points = Points( d );
		var spent = false;
		var menu = Window( p, "skills" );
		foreach ( var skill in _skills )
		{
			var rank = Rank( d, skill.Id );
			if ( rank > 0 ) spent = true;
			var now = Gives( skill, rank );
			var next = Gives( skill, rank + 1 );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = Lang.Msg( "<b>{0}</b>", Lang.Phrase( skill.Title ) ),
				Description = rank == 0 ? Lang.Msg( "Next: {0}", next ) : rank >= MaxRank ? now : Lang.Msg( "{0}   <color=#8a8a8a>next: {1}</color>", now, next ),
				Note = $"{rank} / {MaxRank}",
				Icon = skill.Icon,
				Bar = (float)rank / MaxRank,
				Command = rank >= MaxRank || points == 0 ? "" : $"/skills up {skill.Id}",   // no point: a list to read
				Tooltip = rank >= MaxRank ? /*lang*/ "Highest rank" : points == 0 ? /*lang*/ "No points left: level up" : /*lang*/ "Spend 1 point",
			} );
		}
		if ( spent )
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Take back all my points", Icon = "restart_alt", Color = "#ff7a6b", Group = /*lang*/ "Start over", Command = "/skills reset",
				Wait = d.ResetDay == Now() / 86400 ? 86400 - Now() % 86400 : 0, Tooltip = /*lang*/ "Free, once a day" } );
		var full = true;
		foreach ( var skill in _skills ) if ( Rank( d, skill.Id ) < MaxRank ) full = false;
		menu.Footer = full ? /*lang*/ "Every skill is at its highest rank." : points > 0 ? /*lang*/ "Click a skill to spend a point." : /*lang*/ "Each level gives a point.";
		ShowMenu( p, menu );
	}

	void Up( RustPlayer p, string id )
	{
		var d = Of( p );
		foreach ( var skill in _skills )
		{
			if ( skill.Id != id || Points( d ) <= 0 || Rank( d, id ) >= MaxRank ) continue;
			d.Skills[id] = Rank( d, id ) + 1;
			_dirty = true;
			Run( p );
			Notify( p, new PluginNotice { Id = "up", Title = skill.Title, Text = Gives( skill, d.Skills[id] ), Icon = skill.Icon, Color = Accent, Seconds = 3, Sound = "plugin_coin" } );
		}
		Skills( p );
	}

	void ResetSkills( RustPlayer p )
	{
		var d = Of( p );
		if ( d.ResetDay != Now() / 86400 && d.Skills.Count > 0 )
		{
			d.Skills.Clear();
			d.ResetDay = Now() / 86400;
			_dirty = true;
			Run( p );
		}
		Skills( p );
	}

	long Score( string id ) => _data.Players[id].Level * 1_000_000L + (long)_data.Players[id].Xp;

	void Top( RustPlayer p )
	{
		var menu = Window( p, "top" );
		var top = new List<string>( _data.Players.Keys );
		for ( var i = 0; i < top.Count && i < 10; i++ )
		{
			var best = i;
			for ( var j = i + 1; j < top.Count; j++ ) if ( Score( top[j] ) > Score( top[best] ) ) best = j;
			var id = top[best];
			top[best] = top[i];
			top[i] = id;
			var d = _data.Players[id];
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = $"<b>#{i + 1}</b>  {d.Name}", Description = Lang.Msg( "{0} XP in this level", $"{(int)d.Xp:#,0}" ), Note = Lang.Msg( "Level {0}", d.Level ), Selected = id == p.SteamId,
				Bar = d.Level >= _config.MaxLevel ? 1f : d.Xp / Needed( d ), Color = i == 0 ? "#ffd700" : i == 1 ? "#c0c0c0" : i == 2 ? "#cd7f32" : "",
			} );
		}
		ShowMenu( p, menu );
	}

	void Earn( RustPlayer p )
	{
		var menu = Window( p, "earn" );
		Line( menu, /*lang*/ "Gathering", /*lang*/ "Wood, ore, stones, carcasses", "forest", _config.GatherXpPer100, "100" );
		Line( menu, /*lang*/ "Crafting", /*lang*/ "Long recipes are worth more", "construction", _config.CraftXpPerMinute, "minute" );
		Line( menu, /*lang*/ "Small game", /*lang*/ "Chickens, rabbits, boars, stags", "pets", _config.SmallAnimalXp, "" );
		Line( menu, /*lang*/ "Predators", /*lang*/ "Wolves, bears, mutants", "pets", _config.PredatorXp, "" );
		Line( menu, /*lang*/ "Zombies", /*lang*/ "All kinds", "coronavirus", _config.ZombieXp, "" );
		Line( menu, /*lang*/ "AI survivors", /*lang*/ "The ones who roam the island", "smart_toy", _config.SurvivorXp, "" );
		Line( menu, /*lang*/ "Players", Lang.Msg( "The same one again after {0} min", $"{_config.SameVictimMinutes:0}" ), "my_location", _config.PlayerXp, "" );
		menu.Footer = Lang.Msg( "A death costs {0}% of the XP earned in your current level, never a level.", $"{_config.DeathLoss * 100f:0}" );
		ShowMenu( p, menu );
	}

	/// <summary><paramref name="per"/>: "100" units, a "minute", or "" for each.</summary>
	void Line( PluginMenu menu, string label, string text, string icon, float xp, string per )
	{
		var n = $"{xp:0.#}";
		if ( xp > 0f ) menu.Buttons.Add( new PluginMenuButton { Label = Lang.Msg( "<b>{0}</b>", Lang.Phrase( label ) ), Description = text, Icon = icon,
			Note = per == "100" ? Lang.Msg( "+{0} XP per 100", n ) : per == "minute" ? Lang.Msg( "+{0} XP per minute", n ) : Lang.Msg( "+{0} XP", n ) } );
	}
}
