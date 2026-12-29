// Karma: heroes and bandits. Killing a bandit raises your karma; killing someone unarmed, or a hero, lowers it. Seven ranks, from
// Saint to Warlord, shown before your name in the chat. Killing who hit you first costs nothing. The same victim counts once per
// 30 minutes; teammates, clan mates and mini-games (arena, duel) never count.
//   /karma                     your rank and what changes it, the top heroes, the top bandits
//   /karma claim               your rank's daily kit, when the server turned them on
//   /karma set <player> <n>    admins
// Points, ranks and daily kits (DailyKits, off by default) are in plugins/config/Karma.json; karma in plugins/data/Karma.json.
// Install: copy this file into the server's data folder, plugins/Karma.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class KarmaItem
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
}

public class KarmaRank
{
	public string Name { get; set; } = "";
	/// <summary>Karma that gives the rank: this much or more above 0, this much or less below 0. 0: where everyone starts.</summary>
	public int From { get; set; }
	public string Color { get; set; } = "#c8c8c8";
	/// <summary>A Material icon.</summary>
	public string Icon { get; set; } = "person";
	/// <summary>Given once a day with /karma claim, when DailyKits is on.</summary>
	public List<KarmaItem> Kit { get; set; } = new List<KarmaItem>();
}

public class KarmaConfig
{
	/// <summary>Killing a player with a rank below Neutral.</summary>
	public int KillBandit { get; set; } = 20;
	/// <summary>Killing a player without a weapon in their belt.</summary>
	public int KillUnarmed { get; set; } = -15;
	/// <summary>Killing a hero.</summary>
	public int KillHero { get; set; } = -25;
	/// <summary>Karma from which a player is a hero.</summary>
	public int HeroFrom { get; set; } = 100;
	/// <summary>Karma never goes past this much, up or down.</summary>
	public int Limit { get; set; } = 500;
	/// <summary>The same victim changes your karma once in this many minutes.</summary>
	public float SameVictimMinutes { get; set; } = 30f;
	/// <summary>The ranks with a Kit can claim it once a day.</summary>
	public bool DailyKits { get; set; } = false;
	public List<KarmaRank> Ranks { get; set; } = new List<KarmaRank>
	{
		R( /*lang*/ "Saint", 300, "#ffe27a", "star", "Large Medkit", 3 ), R( /*lang*/ "Hero", 100, "#6fc3ff", "shield", "Large Medkit", 1 ), R( /*lang*/ "Good", 30, "#9be15d", "favorite", "Bandage", 5 ),
		R( /*lang*/ "Neutral", 0, "#c8c8c8", "person", "", 0 ),
		R( /*lang*/ "Outlaw", -30, "#ffb347", "warning", "", 0 ), R( /*lang*/ "Bandit", -100, "#ff7a3c", "gavel", "9mm Ammo", 30 ), R( /*lang*/ "Warlord", -300, "#ff4040", "local_fire_department", "556 Ammo", 50 ),
	};

	static KarmaRank R( string name, int from, string color, string icon, string item, int amount )
	{
		var rank = new KarmaRank { Name = name, From = from, Color = color, Icon = icon };
		if ( item != "" ) rank.Kit.Add( new KarmaItem { Item = item, Amount = amount } );
		return rank;
	}
}

public class KarmaData
{
	/// <summary>SteamID → karma.</summary>
	public Dictionary<string, int> Points { get; set; } = new Dictionary<string, int>();
	public Dictionary<string, string> Names { get; set; } = new Dictionary<string, string>();
	/// <summary>"killer victim" → unix seconds of the last kill that counted.</summary>
	public Dictionary<string, long> Counted { get; set; } = new Dictionary<string, long>();
	/// <summary>SteamID → unix seconds of the last daily kit.</summary>
	public Dictionary<string, long> Claimed { get; set; } = new Dictionary<string, long>();
}

public class Karma : RustPlugin
{
	const long Day = 86400;
	/// <summary>Seconds after their last hit during which who started the fight can be killed freely.</summary>
	const float FightSeconds = 60f;

	public override string Description => /*lang*/ "Heroes and bandits: who you kill gives you a rank, from Saint to Warlord, shown in the chat. /karma";

	KarmaConfig _config;
	KarmaData _data;
	bool _dirty;
	/// <summary>"attacker victim" → RealTime of their last hit, kept only for the one who hit first.</summary>
	Dictionary<string, float> _started = new Dictionary<string, float>();

	public override void OnLoaded()
	{
		_config = LoadConfig<KarmaConfig>();
		_data = LoadData<KarmaData>();
		AddCommand( "karma", OnCommand, /*lang*/ "Your karma, the heroes and the bandits", false, "[heroes | bandits]" );
		AddTile( new PluginTile { Label = /*lang*/ "Karma", Command = "/karma", Icon = "balance", Category = "Fights and raids", Description = /*lang*/ "Heroes and bandits" } );
		foreach ( var p in Players ) Tag( p );
		Every( 30f, Save );
	}

	public override void OnUnloaded() => Save();
	public override void OnPlayerConnected( RustPlayer player ) => Tag( player );

	// TimeSpan is not available in the script engine: 10,000,000 ticks per second.
	long Now() => DateTime.UtcNow.Ticks / 10_000_000;

	void Save()
	{
		if ( !_dirty ) return;
		_dirty = false;
		foreach ( var pair in new List<string>( _data.Counted.Keys ) ) if ( !Recent( pair ) ) _data.Counted.Remove( pair );
		SaveData( _data );
	}

	bool Recent( string pair ) => _data.Counted.ContainsKey( pair ) && Now() - _data.Counted[pair] < (long)(_config.SameVictimMinutes * 60f);

	// ------------------------------------------------------------------ ranks

	int Of( string id ) => _data.Points.ContainsKey( id ) ? _data.Points[id] : 0;

	/// <summary>The furthest rank this karma reaches, on its side of 0.</summary>
	KarmaRank RankOf( int karma )
	{
		var best = new KarmaRank { Name = /*lang*/ "Neutral" };
		foreach ( var rank in _config.Ranks )
		{
			var reached = rank.From == 0 || (rank.From > 0 ? karma >= rank.From : karma <= rank.From);
			if ( reached && Math.Abs( rank.From ) >= Math.Abs( best.From ) ) best = rank;
		}
		return best;
	}

	/// <summary>The next rank on the same side of 0; null at either end.</summary>
	KarmaRank NextOf( int karma )
	{
		KarmaRank next = null;
		foreach ( var rank in _config.Ranks )
		{
			if ( karma >= 0 ? rank.From <= karma : rank.From >= karma ) continue;
			if ( next == null || Math.Abs( rank.From ) < Math.Abs( next.From ) ) next = rank;
		}
		return next;
	}

	void Tag( RustPlayer p )
	{
		var rank = RankOf( Of( p.SteamId ) );
		if ( rank.From == 0 ) SetChatTag( p, "" );
		else SetChatTag( p, $"[{rank.Name}]", rank.Color, rank.Icon, Lang.Msg( "Karma {0}", Of( p.SteamId ) ) );
	}

	void Change( RustPlayer p, int points, string why )
	{
		var before = Of( p.SteamId );
		var after = Math.Clamp( before + points, -_config.Limit, _config.Limit );
		if ( after == before ) return;
		_data.Points[p.SteamId] = after;
		_data.Names[p.SteamId] = p.DisplayName;
		_dirty = true;
		Tag( p );
		var rank = RankOf( after );
		var moved = rank.Name != RankOf( before ).Name;
		Notify( p, new PluginNotice
		{
			Id = "karma", Icon = rank.Icon, Color = rank.Color, Seconds = moved ? 7f : 4f,
			Title = moved ? Lang.Msg( "You are now {0}", Lang.Phrase( rank.Name ) ) : Lang.Msg( "Karma {0}", Signed( after - before ) ),
			Text = moved ? Lang.Msg( "{0}, karma {1}", Lang.Phrase( why ), Signed( after ) ) : why,
			Sound = !moved ? "" : after > before ? "plugin_level" : "plugin_lose",
		} );
	}

	// ------------------------------------------------------------------ kills

	RustPlayer PlayerOf( GameObject attacker )
	{
		if ( attacker == null || !attacker.IsValid() ) return null;
		return attacker.Components.GetInAncestorsOrSelf<RustPlayer>();
	}

	/// <summary>Did this attacker open the fight against this victim?</summary>
	bool Started( string attacker, string victim )
	{
		var pair = $"{attacker} {victim}";
		return _started.ContainsKey( pair ) && RealTime.Now - _started[pair] < FightSeconds;
	}

	/// <summary>Only remembers who hit first; it never decides.</summary>
	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		var attacker = PlayerOf( info.Attacker );
		if ( attacker == null || attacker == victim || Playing( victim ) != "" || Started( victim.SteamId, attacker.SteamId ) ) return null;
		if ( info.Type == RustLegacy.DamageType.Generic && string.IsNullOrEmpty( info.Weapon ) ) return null;   // bleeding from a fight that is over
		if ( _started.Count > 2000 ) _started.Clear();
		_started[$"{attacker.SteamId} {victim.SteamId}"] = RealTime.Now;
		return null;
	}

	/// <summary>No gun, bow or grenade in the belt.</summary>
	bool Unarmed( RustPlayer p )
	{
		var inventory = p.Inventory;
		if ( inventory == null ) return false;
		for ( var i = 0; i < PlayerInventory.BeltSlots; i++ )
		{
			var item = inventory.Get( PlayerInventory.BeltStart + i ).Definition;
			if ( item != null && (item.IsFirearm || item.IsThrowable) ) return false;
		}
		return true;
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		var killer = PlayerOf( info.Attacker );
		if ( killer == null || killer == player || killer.IsTeammateOf( player ) || Playing( player ) != "" || Playing( killer ) != "" ) return;
		if ( CallPlugin( "Clans", "same", killer.SteamId, player.SteamId ) == "yes" ) return;
		var karma = Of( player.SteamId );
		var rank = RankOf( karma );
		var points = 0;
		var why = Lang.Msg( "You killed {0} ({1})", player.DisplayName, Lang.Phrase( rank.Name ) );
		if ( rank.From < 0 ) points = _config.KillBandit;
		else if ( Started( player.SteamId, killer.SteamId ) ) return;   // self-defense
		else if ( karma >= _config.HeroFrom ) points = _config.KillHero;
		else if ( Unarmed( player ) ) { points = _config.KillUnarmed; why = /*lang*/ "You killed someone unarmed"; }
		var pair = $"{killer.SteamId} {player.SteamId}";
		if ( points == 0 || Recent( pair ) ) return;
		_data.Counted[pair] = Now();
		_dirty = true;
		Change( killer, points, why );
	}

	// ------------------------------------------------------------------ window

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "heroes" || what == "bandits" ) Top( p, what );
		else if ( what == "claim" ) Claim( p );
		else if ( what == "set" && IsAdmin( p ) ) Set( cmd );
		else Mine( p );
	}

	void Set( ChatCommand cmd )
	{
		var target = cmd.Args.Length == 3 ? FindPlayer( cmd.Args[1] ) : null;
		int karma = 0;
		if ( target == null || !int.TryParse( cmd.Args[2], out karma ) ) { Reply( cmd.Player, "/karma set <player> <karma>" ); return; }
		Change( target, Math.Clamp( karma, -_config.Limit, _config.Limit ) - Of( target.SteamId ), /*lang*/ "Set by an admin" );
		Reply( cmd.Player, Lang.Msg( "{0} now has <b>{1}</b> karma.", target.DisplayName, Of( target.SteamId ) ) );
	}

	PluginMenu Window( RustPlayer p, string tab )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Karma", Icon = "favorite", Color = RankOf( Of( p.SteamId ) ).Color, Wide = true, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "My karma", Icon = "person", Command = "/karma", Selected = tab == "" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Heroes", Icon = "shield", Command = "/karma heroes", Selected = tab == "heroes" } );
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Bandits", Icon = "local_fire_department", Command = "/karma bandits", Selected = tab == "bandits" } );
		return menu;
	}

	string Signed( int n ) => n > 0 ? $"+{n}" : $"{n}";

	void Mine( RustPlayer p )
	{
		var karma = Of( p.SteamId );
		var rank = RankOf( karma );
		var next = NextOf( karma );
		var menu = Window( p, "" );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Rank", Value = rank.Name, Icon = rank.Icon, Color = rank.Color } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Karma", Value = Signed( karma ), Icon = "leaderboard", Color = rank.Color } );
		if ( next != null )
			menu.Buttons.Add( new PluginMenuButton
			{
				Group = /*lang*/ "Next rank", Label = next.Name, Description = Lang.Msg( "{0} karma away", Math.Abs( next.From - karma ) ), Note = $"{karma} / {next.From}",
				Icon = next.Icon, Color = next.Color, Bar = (float)(karma - rank.From) / (next.From - rank.From),
			} );
		if ( _config.DailyKits && rank.Kit.Count > 0 )
			menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Daily kit", Label = Lang.Msg( "{0} kit", Lang.Phrase( rank.Name ) ), Description = KitText( rank ), Item = rank.Kit[0].Item, Command = "/karma claim", Wait = KitWait( p ), Note = /*lang*/ "Claim" } );
		Rule( menu, /*lang*/ "Kill a bandit", /*lang*/ "Any rank below Neutral", _config.KillBandit, "gavel", "#9be15d" );
		Rule( menu, /*lang*/ "Kill someone unarmed", /*lang*/ "No gun, bow or grenade in their belt", _config.KillUnarmed, "person", "#ffb347" );
		Rule( menu, /*lang*/ "Kill a hero", Lang.Msg( "Karma {0} and up", _config.HeroFrom ), _config.KillHero, "shield", "#ff4040" );
		menu.Footer = Lang.Msg( "Killing someone who hit you first costs no karma. The same victim counts once per {0} min.", $"{_config.SameVictimMinutes:0.#}" );
		ShowMenu( p, menu );
	}

	void Rule( PluginMenu menu, string label, string description, int points, string icon, string color )
	{
		if ( points != 0 ) menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "What changes it", Label = label, Description = description, Note = Signed( points ), Icon = icon, Color = color } );
	}

	/// <summary>The ten best, or the ten worst.</summary>
	void Top( RustPlayer p, string tab )
	{
		var side = tab == "heroes" ? 1 : -1;
		var top = new List<string>();
		foreach ( var id in new List<string>( _data.Points.Keys ) )
		{
			var score = Of( id ) * side;
			if ( score <= 0 || RankOf( Of( id ) ).From == 0 ) continue;   // still Neutral
			var at = top.Count;
			while ( at > 0 && score > Of( top[at - 1] ) * side ) at--;
			if ( at >= 10 ) continue;
			top.Insert( at, id );
			if ( top.Count > 10 ) top.RemoveAt( 10 );
		}
		var menu = Window( p, tab );
		if ( top.Count == 0 ) menu.Text = side > 0 ? /*lang*/ "No hero yet." : /*lang*/ "No bandit yet.";
		for ( var i = 0; i < top.Count; i++ )
		{
			var rank = RankOf( Of( top[i] ) );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = Lang.Msg( "{0}.  {1}", i + 1, _data.Names.ContainsKey( top[i] ) ? _data.Names[top[i]] : Lang.Msg( "Unknown" ) ), Description = rank.Name,
				Note = Signed( Of( top[i] ) ), Icon = rank.Icon, Color = rank.Color, Selected = top[i] == p.SteamId,
			} );
		}
		ShowMenu( p, menu );
	}

	// ------------------------------------------------------------------ daily kits

	string KitText( KarmaRank rank )
	{
		var parts = new List<string>();
		foreach ( var item in rank.Kit ) parts.Add( Lang.Msg( "{0} x {1}", item.Amount, Lang.Name( item.Item ) ) );
		return Lang.List( parts );
	}

	/// <summary>Seconds before the next daily kit.</summary>
	float KitWait( RustPlayer p )
	{
		if ( !_data.Claimed.ContainsKey( p.SteamId ) ) return 0f;
		return Math.Max( 0f, (float)(_data.Claimed[p.SteamId] + Day - Now()) );
	}

	void Claim( RustPlayer p )
	{
		var rank = RankOf( Of( p.SteamId ) );
		if ( !_config.DailyKits || rank.Kit.Count == 0 ) { Reply( p, /*lang*/ "Your rank has no daily kit." ); return; }
		if ( KitWait( p ) > 0f ) { Reply( p, /*lang*/ "You already had your kit today." ); return; }
		if ( p.IsDead || Playing( p ) != "" ) { Reply( p, /*lang*/ "Not now." ); return; }
		_data.Claimed[p.SteamId] = Now();
		_dirty = true;
		Save();
		ItemContainer bag = null;
		foreach ( var item in rank.Kit )
		{
			var left = Give( p, item.Item, item.Amount );
			if ( left <= 0 || ItemImage( item.Item ) == "" ) continue;
			if ( bag == null ) bag = RoomOf( p ) != null ? RoomOf( p ).SpawnLootBag( p.WorldPosition + Vector3.Up * 20f, Lang.Msg( "{0} kit", Lang.Phrase( rank.Name ) ), "", 600f, 40 ) : SpawnLootBag( p.WorldPosition + Vector3.Up * 20f, Lang.Msg( "{0} kit", Lang.Phrase( rank.Name ) ), "", 600f, 40 );
			Give( bag, item.Item, left );
		}
		Notify( p, new PluginNotice { Title = Lang.Msg( "{0} kit", Lang.Phrase( rank.Name ) ), Text = bag != null ? /*lang*/ "Your inventory is full: the rest is in a bag at your feet" : KitText( rank ), Icon = rank.Icon, Color = rank.Color, Sound = "plugin_coin" } );
		Mine( p );
	}
}
