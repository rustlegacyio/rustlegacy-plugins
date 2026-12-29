// Clans: a name, a tag in the chat and up to 10 members, online or not. Members do not hurt each other and open each other's doors,
// allied clans do not hurt each other; officers can change both, and show members on the map. Mini-games (Arena, Duel...) ignore it.
// Members earn the clan XP by gathering and by killing players: 5 levels, each gives every member 2 % more resources.
// The owner can declare war on another clan, which cannot refuse: 14 days, the most kills win. Both then have 2 days of peace, like
// a new clan. Allied clans cannot be at war.
//   /clan           your clan: members, invites, diplomacy, war, top clans. Without one: create it, or answer an invitation
//   /c <message>    talk to your clan
// The owner names officers, who invite, remove members and choose the allies. Clans, levels and wars stay after a wipe.
// Other plugins ask CallPlugin( "Clans", "same", idA, idB ) ("yes" or "no") and CallPlugin( "Clans", "clan", steamId ) (the tag, or "").
// Install: copy this file into the server's data folder, plugins/Clans.cs. Settings: plugins/config/Clans.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class ClansConfig
{
	public int MaxMembers { get; set; } = 10;
	public int MaxAllies { get; set; } = 2;
	/// <summary>Clans may let their members open each other's doors.</summary>
	public bool SharedDoors { get; set; } = true;
	/// <summary>Clans may show their members on the minimap and the map.</summary>
	public bool MapMarkers { get; set; } = true;
	/// <summary>true: an invitation opens a window, except in a fight or a mini-game. false: always a notice.</summary>
	public bool InvitePopup { get; set; } = false;
	/// <summary>Levels a clan can earn; 0: none.</summary>
	public int MaxLevel { get; set; } = 5;
	/// <summary>XP of the first level. The second takes twice as much more, the third three times...</summary>
	public int XpPerLevel { get; set; } = 500;
	/// <summary>XP for 100 resources a member gathers (wood, ore, meat...).</summary>
	public float GatherXpPer100 { get; set; } = 10f;
	/// <summary>XP for a player a member kills.</summary>
	public float KillXp { get; set; } = 50f;
	/// <summary>Percent more resources gathered by the members, for each level.</summary>
	public float GatherBonus { get; set; } = 2f;
	/// <summary>How long a war lasts; 0: no wars.</summary>
	public float WarDays { get; set; } = 14f;
	/// <summary>Days of peace after a war, for both clans, and for a new clan: no war declared by it nor on it.</summary>
	public float PeaceDays { get; set; } = 2f;
	public List<string> BannedTags { get; set; } = new List<string> { "ADMIN", "MOD", "MODO", "STAFF", "OWNER", "DEV", "VIP", "HOST" };
}

public class ClansMember
{
	public string Name { get; set; } = "";
	/// <summary>2: owner, 1: officer, 0: member.</summary>
	public int Role { get; set; }
	public int Kills { get; set; }
	public int Deaths { get; set; }
}

public class ClansClan
{
	public string Tag { get; set; } = "";
	public string Name { get; set; } = "";
	public string Color { get; set; } = "#9be15d";
	/// <summary>SteamID → member.</summary>
	public Dictionary<string, ClansMember> Members { get; set; } = new Dictionary<string, ClansMember>();
	/// <summary>SteamID of the players invited.</summary>
	public List<string> Invites { get; set; } = new List<string>();
	/// <summary>Those of them who ignore the officer who asked: they are not told, the clan sees them waiting like the others.</summary>
	public List<string> Unseen { get; set; } = new List<string>();
	/// <summary>Tags. An alliance is written in both clans, an offer in the one that made it.</summary>
	public List<string> Allies { get; set; } = new List<string>();
	public List<string> Offers { get; set; } = new List<string>();
	public bool Doors { get; set; } = true;
	public bool FriendlyFire { get; set; }
	public bool Map { get; set; }
	/// <summary>Earned since the clan exists: its level comes from it.</summary>
	public double Xp { get; set; }
	/// <summary>Unix seconds before which the clan is in no new war.</summary>
	public long PeaceUntil { get; set; }
	/// <summary>How its last war ended, for the members who were away.</summary>
	public string LastWar { get; set; } = "";
}

public class ClansWar
{
	/// <summary>Tag → kills, for the clan that declared it and the other.</summary>
	public Dictionary<string, int> Kills { get; set; } = new Dictionary<string, int>();
	/// <summary>Unix seconds.</summary>
	public long Ends { get; set; }
}

// Servers have this file: add to these classes, never rename nor change the type of what is there (tools/tests/ClansTests).
public class ClansData
{
	/// <summary>Tag → clan.</summary>
	public Dictionary<string, ClansClan> Clans { get; set; } = new Dictionary<string, ClansClan>();
	public List<ClansWar> Wars { get; set; } = new List<ClansWar>();
	/// <summary>"TAG SteamID" → unix seconds that player's death last gave the clan its XP and its war point.</summary>
	public Dictionary<string, long> Paid { get; set; } = new Dictionary<string, long>();
}

public class Clans : RustPlugin
{
	const string Green = "#9be15d";
	const string Red = "#ff5a4d";

	public override string Description => /*lang*/ "Clans with a chat tag, shared doors, allies, levels that give more resources, and wars. /clan";

	ClansConfig _config;
	ClansData _data;
	bool _dirty;
	/// <summary>SteamID → tag of their clan, for the hooks.</summary>
	readonly Dictionary<string, string> _clanOf = new Dictionary<string, string>();
	/// <summary>RealTime of the last hit given or taken, invitation received, clan message, and "killer victim" kill.</summary>
	readonly Dictionary<string, float> _fought = new Dictionary<string, float>();
	readonly Dictionary<string, float> _asked = new Dictionary<string, float>();
	readonly Dictionary<string, float> _said = new Dictionary<string, float>();
	readonly Dictionary<string, float> _kills = new Dictionary<string, float>();
	/// <summary>"SteamID item" → part of a unit the gathering bonus still owes.</summary>
	readonly Dictionary<string, float> _carry = new Dictionary<string, float>();
	/// <summary>Name of a color, as in the form → the color.</summary>
	readonly Dictionary<string, string> _colors = new Dictionary<string, string>();

	public override string TileNote( RustPlayer player )
	{
		var clan = ClanOf( player.SteamId );
		if ( clan != null ) return clan.Tag;
		foreach ( var c in _data.Clans.Values ) if ( Invited( c, player.SteamId ) ) return /*lang*/ "Invitation";
		return "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<ClansConfig>();
		_config.XpPerLevel = Math.Max( 1, _config.XpPerLevel );
		_data = LoadData<ClansData>();
		_colors["Green"] = "#9be15d";
		_colors["Blue"] = "#6ec6ff";
		_colors["Red"] = "#ff6b5e";
		_colors["Orange"] = "#ffa94d";
		_colors["Yellow"] = "#ffe066";
		_colors["Purple"] = "#b197fc";
		_colors["Pink"] = "#ff8ac4";
		_colors["White"] = "#f1f3f5";
		foreach ( var tag in _data.Clans.Keys )
			foreach ( var id in _data.Clans[tag].Members.Keys ) _clanOf[id] = tag;
		AddCommand( "clan", OnClan, /*lang*/ "Your clan: members, invites, allies, war" );
		AddCommand( "c", OnClanChat, /*lang*/ "Talk to your clan", false, "<message>" );
		AddTile( new PluginTile { Label = /*lang*/ "Clan", Command = "/clan", Icon = "group", Category = "Bases and friends", Description = /*lang*/ "Members, invites, allies, war" } );
		AddPlayerAction( /*lang*/ "Invite to clan", "/clan invite {id}", "group_add" );
		foreach ( var p in Players ) Tag( p );
		foreach ( var tag in _data.Clans.Keys ) ShowMap( _data.Clans[tag] );
		EndWars();   // one may have ended while the server was off
		Every( 30f, SaveIfDirty );
		Every( 60f, EndWars );
		Every( 1800f, Forget );
	}

	public override void OnUnloaded() => SaveIfDirty();

	void SaveIfDirty()
	{
		if ( _dirty ) Save();
	}

	void Save()
	{
		_dirty = false;
		SaveData( _data );
	}

	void Forget()
	{
		foreach ( var key in new List<string>( _kills.Keys ) ) if ( RealTime.Now - _kills[key] > 1800f ) _kills.Remove( key );
		foreach ( var key in new List<string>( _data.Paid.Keys ) ) if ( Now() - _data.Paid[key] > 1800 ) _data.Paid.Remove( key );
		foreach ( var key in new List<string>( _asked.Keys ) ) if ( RealTime.Now - _asked[key] > 1800f ) _asked.Remove( key );
	}

	public override void OnPlayerConnected( RustPlayer player )
	{
		var clan = ClanOf( player.SteamId );
		if ( clan == null ) return;
		clan.Members[player.SteamId].Name = player.DisplayName;
		_dirty = true;
		Tag( player );
		ShowMap( clan );
	}

	public override void OnPlayerDisconnected( RustPlayer player )
	{
		var clan = ClanOf( player.SteamId );
		if ( clan != null ) foreach ( var mate in Online( clan ) ) RemoveMapIcon( mate, $"m{player.SteamId}" );
	}

	/// <summary>Invited, and told so.</summary>
	bool Invited( ClansClan clan, string id ) => clan.Invites.Contains( id ) && !clan.Unseen.Contains( id );

	bool Uninvite( ClansClan clan, string id )
	{
		clan.Unseen.Remove( id );
		return clan.Invites.Remove( id );
	}

	ClansClan ClanOf( string id ) => id != null && _clanOf.ContainsKey( id ) ? _data.Clans[_clanOf[id]] : null;
	ClansClan Find( string tag ) => _data.Clans.ContainsKey( tag.ToUpperInvariant() ) ? _data.Clans[tag.ToUpperInvariant()] : null;
	bool Same( string a, string b ) => _clanOf.ContainsKey( a ) && _clanOf.ContainsKey( b ) && _clanOf[a] == _clanOf[b];
	bool Allied( ClansClan a, ClansClan b ) => a != null && b != null && a.Allies.Contains( b.Tag ) && b.Allies.Contains( a.Tag );
	int RoleOf( ClansClan clan, string id ) => clan.Members.ContainsKey( id ) ? clan.Members[id].Role : -1;
	string Title( int role ) => role == 2 ? /*lang*/ "Owner" : role == 1 ? /*lang*/ "Officer" : /*lang*/ "Member";
	string Colored( ClansClan clan ) => $"<color={clan.Color}>[{clan.Tag}]</color> {clan.Name}";

	List<RustPlayer> Online( ClansClan clan )
	{
		var list = new List<RustPlayer>();
		foreach ( var p in Players ) if ( clan.Members.ContainsKey( p.SteamId ) ) list.Add( p );
		return list;
	}

	void Tell( ClansClan clan, string text )
	{
		foreach ( var p in Online( clan ) ) Reply( p, Lang.Msg( "<color={0}>[{1}]</color> {2}", clan.Color, clan.Tag, Lang.Phrase( text ) ) );
	}

	void Tag( RustPlayer p )
	{
		var clan = ClanOf( p.SteamId );
		SetChatTag( p, clan == null ? "" : clan.Tag, clan == null ? Green : clan.Color, "", clan == null ? "" : clan.Name );
	}

	public override string OnPluginCall( string method, string[] args )
	{
		if ( method == "same" && args.Length > 1 && args[0] != null && args[1] != null ) return Same( args[0], args[1] ) ? "yes" : "no";
		if ( method == "clan" && args.Length > 0 && args[0] != null ) return _clanOf.ContainsKey( args[0] ) ? _clanOf[args[0]] : "";
		return null;
	}

	// ------------------------------------------------------------------ in the world

	RustPlayer PlayerOf( GameObject go ) => go != null ? go.Components.GetInAncestorsOrSelf<RustPlayer>() : null;

	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		var attacker = PlayerOf( info.Attacker );
		if ( attacker == null || attacker == victim || Playing( victim ) != "" ) return null;
		var mine = ClanOf( attacker.SteamId );
		var theirs = ClanOf( victim.SteamId );
		if ( mine != null && theirs != null && (mine == theirs ? !mine.FriendlyFire : Allied( mine, theirs )) ) return false;
		_fought[attacker.SteamId] = RealTime.Now;
		_fought[victim.SteamId] = RealTime.Now;
		return null;
	}

	public override bool? CanUseDoor( RustPlayer player, GameObject door )
	{
		var clan = _config.SharedDoors ? ClanOf( player.SteamId ) : null;
		if ( clan == null || !clan.Doors || Playing( player ) != "" ) return null;
		var placed = door.Components.Get<DeployableObject>();
		// never a refusal: the door's own code and owner still count
		return placed != null && placed.OwnerSteamId != null && clan.Members.ContainsKey( placed.OwnerSteamId ) ? true : null;
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		var killer = PlayerOf( info.Attacker );
		if ( killer == null || killer == player || player.LifeSeconds < 120f || Playing( player ) != "" || Playing( killer ) != "" ) return;
		var mine = ClanOf( killer.SteamId );
		var theirs = ClanOf( player.SteamId );
		if ( (mine != null && mine == theirs) || Allied( mine, theirs ) || TeamOf( killer.SteamId ).Contains( player.SteamId ) ) return;
		var key = $"{killer.SteamId} {player.SteamId}";
		// only for the two players' own counts: the clan's XP and war point have their own wait below
		if ( !_kills.ContainsKey( key ) || RealTime.Now - _kills[key] >= 1800f )
		{
			_kills[key] = RealTime.Now;
			if ( mine != null ) mine.Members[killer.SteamId].Kills++;
			if ( theirs != null ) theirs.Members[player.SteamId].Deaths++;
			_dirty = true;
		}
		if ( mine == null ) return;
		// for the whole clan, or its members would take turns on the same accomplice
		var paid = $"{mine.Tag} {player.SteamId}";
		if ( _data.Paid.ContainsKey( paid ) && Now() - _data.Paid[paid] < 1800 ) return;
		_data.Paid[paid] = Now();
		Earn( mine, _config.KillXp );
		var war = WarOf( mine );
		if ( war != null && theirs != null && war.Kills.ContainsKey( theirs.Tag ) ) war.Kills[mine.Tag] = war.Kills[mine.Tag] + 1;
	}

	/// <summary>Members online on each other's map. Call HideMap before someone leaves the clan.</summary>
	void ShowMap( ClansClan clan )
	{
		if ( !clan.Map || !_config.MapMarkers ) return;
		var online = Online( clan );
		foreach ( var viewer in online )
			foreach ( var mate in online )
				if ( mate != viewer ) SetMapIcon( viewer, $"m{mate.SteamId}", mate.GameObject, new PluginMapIcon { Icon = "person_pin_circle", Color = clan.Color, Size = 18f, Label = mate.DisplayName } );
	}

	void HideMap( ClansClan clan )
	{
		var online = Online( clan );
		foreach ( var viewer in online )
			foreach ( var mate in online ) RemoveMapIcon( viewer, $"m{mate.SteamId}" );
	}

	void OnClanChat( ChatCommand cmd )
	{
		var p = cmd.Player;
		var clan = ClanOf( p.SteamId );
		var text = string.Join( " ", cmd.Args ).Replace( "<", "" ).Trim();
		if ( clan == null ) { Reply( p, /*lang*/ "You have no clan: /clan" ); return; }
		if ( text == "" ) { Reply( p, "/c <message>" ); return; }
		if ( _said.ContainsKey( p.SteamId ) && RealTime.Now - _said[p.SteamId] < 1f ) return;
		_said[p.SteamId] = RealTime.Now;
		if ( text.Length > 128 ) text = text.Substring( 0, 128 );
		text = FilterChat( p, text );
		if ( text == "" ) return;   // muted: they were told
		Tell( clan, Lang.Msg( "<b>{0}</b>: {1}", p.DisplayName, Lang.Phrase( text ) ) );
	}

	// ------------------------------------------------------------------ levels

	/// <summary>XP a clan needs in all for this level: 1, 3, 6, 10 and 15 times XpPerLevel.</summary>
	double XpFor( int level ) => _config.XpPerLevel / 2.0 * level * (level + 1);

	int Level( ClansClan clan )
	{
		var level = 0;
		while ( level < _config.MaxLevel && clan.Xp >= XpFor( level + 1 ) ) level++;
		return level;
	}

	string Bonus( int level ) => Lang.Msg( "+{0}% resources gathered", (level * _config.GatherBonus).ToString( "0.#" ) );

	void Earn( ClansClan clan, float xp )
	{
		var before = Level( clan );
		clan.Xp += xp;
		_dirty = true;
		var level = Level( clan );
		if ( level <= before ) return;
		foreach ( var p in Online( clan ) ) Notify( p, new PluginNotice { Title = Lang.Msg( "Clan level {0}", level ), Text = Bonus( level ), Icon = "trending_up", Color = clan.Color, Seconds = 8, Sound = "plugin_level" } );
	}

	public override int? OnGather( RustPlayer player, ItemDefinition item, int amount )
	{
		var clan = ClanOf( player.SteamId );
		if ( clan == null || amount <= 0 || Playing( player ) != "" ) return null;
		Earn( clan, amount * _config.GatherXpPer100 / 100f );
		// a hit gives a few units at a time: the parts of a unit add up
		var key = $"{player.SteamId} {item.Title}";
		var bonus = amount * Level( clan ) * _config.GatherBonus / 100f + (_carry.ContainsKey( key ) ? _carry[key] : 0f);
		var whole = (int)bonus;
		_carry[key] = bonus - whole;
		return amount + whole;
	}

	// ------------------------------------------------------------------ wars

	/// <summary>Unix seconds. TimeSpan is not available in the script engine: 10,000,000 ticks per second since year 1.</summary>
	long Now() => DateTime.UtcNow.Ticks / 10_000_000 - 62135596800;

	string Span( long seconds )
	{
		if ( seconds >= 86400 ) return Lang.Msg( "{0} d {1} h", seconds / 86400, seconds % 86400 / 3600 );
		if ( seconds >= 3600 ) return Lang.Msg( "{0} h {1} min", seconds / 3600, (seconds % 3600 / 60).ToString( "00" ) );
		return Lang.Msg( "{0} min", Math.Max( 1, seconds / 60 ) );
	}

	long NextWar() => Now() + (long)(_config.PeaceDays * 86400f);

	ClansWar WarOf( ClansClan clan )
	{
		foreach ( var war in _data.Wars ) if ( war.Kills.ContainsKey( clan.Tag ) ) return war;
		return null;
	}

	string NameOf( string tag ) => _data.Clans.ContainsKey( tag ) ? Colored( _data.Clans[tag] ) : $"[{tag}]";

	/// <summary>Why this clan cannot declare war on the other, "" when it can.</summary>
	string NoWar( ClansClan clan, ClansClan other )
	{
		if ( _config.WarDays <= 0f ) return /*lang*/ "There are no clan wars on this server.";
		if ( other == null || other == clan ) return /*lang*/ "No such clan.";
		if ( Allied( clan, other ) ) return Lang.Msg( "{0} is your ally: end the alliance first.", other.Name );
		if ( WarOf( clan ) != null ) return /*lang*/ "You are already at war.";
		if ( WarOf( other ) != null ) return Lang.Msg( "{0} is already at war.", other.Name );
		if ( clan.PeaceUntil > Now() ) return Lang.Msg( "Your clan is at peace for {0}.", Lang.Phrase( Span( clan.PeaceUntil - Now() ) ) );
		if ( other.PeaceUntil > Now() ) return Lang.Msg( "{0} is at peace for {1}.", other.Name, Lang.Phrase( Span( other.PeaceUntil - Now() ) ) );
		return "";
	}

	void Declare( RustPlayer p, ClansClan clan, ClansClan other, bool sure )
	{
		var wrong = NoWar( clan, other );
		if ( wrong != "" ) { Notify( p, wrong ); War( p, clan ); return; }
		var length = Span( (long)(_config.WarDays * 86400f) );
		if ( !sure ) { Confirm( p, clan, Lang.Msg( "War on {0}?", other.Name ), Lang.Msg( "It lasts {0}, and nobody can stop it early. The clan with the most kills wins.", Lang.Phrase( length ) ), /*lang*/ "Declare war", $"war {other.Tag}" ); return; }
		var war = new ClansWar { Ends = Now() + (long)(_config.WarDays * 86400f) };
		war.Kills[clan.Tag] = 0;
		war.Kills[other.Tag] = 0;
		_data.Wars.Add( war );
		Save();
		Announce( war, /*lang*/ "War", Lang.Msg( "{0} declares war on {1}: {2}, most kills wins.", Colored( clan ), Colored( other ), Lang.Phrase( length ) ), "plugin_horn" );
		War( p, clan );
	}

	/// <summary>A line in the chat for everyone, and a notice for the two clans.</summary>
	void Announce( ClansWar war, string title, string text, string sound )
	{
		Broadcast( text );
		foreach ( var p in Players )
		{
			var clan = ClanOf( p.SteamId );
			if ( clan != null && war.Kills.ContainsKey( clan.Tag ) ) Notify( p, new PluginNotice { Title = title, Text = text, Icon = "military_tech", Color = Red, Seconds = 12, Sound = sound } );
		}
	}

	void EndWars()
	{
		for ( var i = _data.Wars.Count - 1; i >= 0; i-- )
		{
			var over = _data.Wars[i].Ends <= Now();
			// a clan taken out of the file by hand
			foreach ( var tag in _data.Wars[i].Kills.Keys ) if ( !_data.Clans.ContainsKey( tag ) ) over = true;
			if ( over ) Finish( _data.Wars[i] );
		}
	}

	/// <summary>The most kills win; a clan that is gone loses.</summary>
	void Finish( ClansWar war )
	{
		_data.Wars.Remove( war );
		var tags = new List<string>( war.Kills.Keys );
		var won = tags[0];
		var lost = tags[1];
		if ( !_data.Clans.ContainsKey( won ) || (_data.Clans.ContainsKey( lost ) && war.Kills[lost] > war.Kills[won]) ) { won = tags[1]; lost = tags[0]; }
		var text = Lang.Msg( "{0} wins the war against {1}, {2} to {3}.", NameOf( won ), NameOf( lost ), war.Kills[won], war.Kills[lost] );
		if ( !_data.Clans.ContainsKey( lost ) ) text = Lang.Msg( "{0} wins the war: {1} is no more.", NameOf( won ), NameOf( lost ) );
		else if ( war.Kills[won] == war.Kills[lost] ) text = Lang.Msg( "The war between {0} and {1} ends in a draw, {2} to {3}.", NameOf( won ), NameOf( lost ), war.Kills[won], war.Kills[lost] );
		foreach ( var tag in tags )
		{
			if ( !_data.Clans.ContainsKey( tag ) ) continue;
			_data.Clans[tag].LastWar = text;
			_data.Clans[tag].PeaceUntil = NextWar();
		}
		Save();
		Announce( war, /*lang*/ "End of the war", text, "plugin_gong" );
	}

	// ------------------------------------------------------------------ commands

	void OnClan( ChatCommand cmd )
	{
		var p = cmd.Player;
		var id = p.SteamId;
		var clan = ClanOf( id );
		var what = cmd.Arg( 0 );
		var arg = cmd.Arg( 1 );
		if ( what == "top" ) { Top( p ); return; }
		if ( clan == null )
		{
			if ( what == "create" ) Create( p, cmd.Args.Length > 1 ? cmd.Args[1] : "", cmd.Arg( 2 ), cmd.Args.Length > 3 ? cmd.Args[3] : "" );   // Arg is in lower case, the colors are not
			else if ( what == "accept" ) Accept( p, Find( arg ) );
			else if ( what == "decline" )
			{
				var from = Find( arg );
				if ( from != null && Uninvite( from, id ) ) _dirty = true;
				Start( p, "" );
			}
			else Start( p, what == "invite" ? /*lang*/ "You have no clan yet: create it, then invite them." : "", what == "new" );
			return;
		}
		// rights and state are checked again here: a button may be old, and anything can be typed
		var officer = RoleOf( clan, id ) >= 1;
		var owner = RoleOf( clan, id ) == 2;
		if ( what == "invites" ) Invites( p, clan );
		else if ( what == "allies" ) Diplomacy( p, clan );
		else if ( what == "invite" && officer )
		{
			var typed = arg;
			for ( var i = 2; i < cmd.Args.Length; i++ ) typed += " " + cmd.Args[i];   // a name may have spaces
			Invite( p, clan, typed );
		}
		else if ( what == "cancel" && officer )
		{
			if ( Uninvite( clan, arg ) ) _dirty = true;
			Invites( p, clan );
		}
		else if ( what == "war" && arg != "" && owner ) Declare( p, clan, Find( arg ), cmd.Arg( 2 ) == "yes" );
		else if ( what == "war" ) War( p, clan );
		else if ( what == "ally" && officer ) Ally( p, clan, Find( arg ), cmd.Arg( 2 ) == "yes" );
		else if ( what == "member" && clan.Members.ContainsKey( arg ) ) Member( p, clan, arg );
		else if ( what == "kick" && clan.Members.ContainsKey( arg ) && arg != id && officer && RoleOf( clan, arg ) < RoleOf( clan, id ) )
		{
			var name = clan.Members[arg].Name;
			if ( cmd.Arg( 2 ) != "yes" ) { Confirm( p, clan, Lang.Msg( "Remove {0}?", name ), /*lang*/ "They will need a new invitation to come back.", /*lang*/ "Remove", $"kick {arg}" ); return; }
			Remove( clan, arg );
			Tell( clan, Lang.Msg( "{0} was removed from the clan.", name ) );
			var gone = FindPlayer( arg );
			if ( gone != null ) Reply( gone, Lang.Msg( "You were removed from {0}.", Colored( clan ) ) );
			Members( p, clan );
		}
		else if ( (what == "promote" || what == "demote") && owner && arg != id && clan.Members.ContainsKey( arg ) )
		{
			clan.Members[arg].Role = what == "promote" ? 1 : 0;
			Save();
			Members( p, clan );
		}
		else if ( what == "give" && owner && arg != id && clan.Members.ContainsKey( arg ) )
		{
			if ( cmd.Arg( 2 ) != "yes" ) { Confirm( p, clan, /*lang*/ "Hand over the clan?", Lang.Msg( "{0} becomes the owner, you an officer. Only they can give it back.", clan.Members[arg].Name ), /*lang*/ "Hand over", $"give {arg}" ); return; }
			clan.Members[id].Role = 1;
			clan.Members[arg].Role = 2;
			Save();
			Tell( clan, Lang.Msg( "{0} now owns the clan.", clan.Members[arg].Name ) );
			Members( p, clan );
		}
		else if ( what == "leave" )
		{
			if ( arg != "yes" ) { Confirm( p, clan, /*lang*/ "Leave the clan?", clan.Members.Count == 1 ? /*lang*/ "You are the last member: the clan ends, its level is lost." : owner ? /*lang*/ "You own it: the next in rank takes over." : /*lang*/ "You will need a new invitation to come back.", /*lang*/ "Leave", "leave" ); return; }
			Remove( clan, id );
			Tell( clan, Lang.Msg( "{0} left the clan.", p.DisplayName ) );
			Start( p, "" );
		}
		else if ( what == "disband" && owner )
		{
			if ( arg != "yes" ) { Confirm( p, clan, /*lang*/ "Disband the clan?", /*lang*/ "Everyone leaves, the level is lost and the tag is free again. A war under way is lost. This cannot be undone.", /*lang*/ "Disband", "disband" ); return; }
			Tell( clan, /*lang*/ "The clan was disbanded." );
			End( clan );
			Start( p, "" );
		}
		else if ( what == "set" && officer )
		{
			HideMap( clan );
			if ( arg == "doors" ) clan.Doors = !clan.Doors;
			else if ( arg == "fire" ) clan.FriendlyFire = !clan.FriendlyFire;
			else if ( arg == "map" ) clan.Map = !clan.Map;
			_dirty = true;
			ShowMap( clan );
			if ( arg == "fire" ) Tell( clan, clan.FriendlyFire ? /*lang*/ "Friendly fire is <color=#ff5a4d>on</color>: members can hurt each other." : /*lang*/ "Friendly fire is off." );
			Members( p, clan );
		}
		else
		{
			if ( !officer && (what == "invite" || what == "cancel" || what == "ally" || what == "kick" || what == "set") ) Notify( p, /*lang*/ "Only the officers of your clan can do that." );
			Members( p, clan );
		}
	}

	void Create( RustPlayer p, string typed, string tag, string color )
	{
		tag = tag.Trim().ToUpperInvariant();
		var name = "";
		foreach ( var c in typed ) if ( char.IsLetterOrDigit( c ) || c == ' ' || c == '.' || c == '_' || c == '-' ) name += c.ToString();
		name = name.Trim();
		while ( name.Contains( "  " ) ) name = name.Replace( "  ", " " );
		var wrong = "";
		if ( name.Length < 3 || name.Length > 24 ) wrong = /*lang*/ "The name must be 3 to 24 letters long.";
		if ( tag.Length < 2 || tag.Length > 5 ) wrong = /*lang*/ "The tag must be 2 to 5 letters long.";
		foreach ( var c in tag ) if ( c < 'A' || c > 'Z' ) wrong = /*lang*/ "The tag takes letters from A to Z only.";
		if ( wrong == "" && _data.Clans.ContainsKey( tag ) ) wrong = Lang.Msg( "The tag {0} is taken.", tag );
		foreach ( var banned in _config.BannedTags ) if ( string.Equals( banned, tag, StringComparison.OrdinalIgnoreCase ) ) wrong = /*lang*/ "This tag is not allowed.";
		foreach ( var other in _data.Clans.Keys ) if ( string.Equals( _data.Clans[other].Name, name, StringComparison.OrdinalIgnoreCase ) ) wrong = /*lang*/ "This name is taken.";
		if ( wrong != "" ) { Start( p, wrong ); return; }
		// at peace at first: or a clan made again and again could declare war on everyone
		var clan = new ClansClan { Tag = tag, Name = name, Color = _colors.ContainsKey( color ) ? _colors[color] : Green, PeaceUntil = NextWar() };
		_data.Clans[tag] = clan;
		Join( p, clan, 2 );
		Notify( p, new PluginNotice { Title = name, Text = /*lang*/ "Your clan is ready: invite your friends", Icon = "groups", Color = clan.Color, Seconds = 5, Sound = "plugin_win" } );
		Members( p, clan );
	}

	void Join( RustPlayer p, ClansClan clan, int role )
	{
		foreach ( var tag in _data.Clans.Keys ) Uninvite( _data.Clans[tag], p.SteamId );
		clan.Members[p.SteamId] = new ClansMember { Name = p.DisplayName, Role = role };
		_clanOf[p.SteamId] = clan.Tag;
		Save();
		Tag( p );
		ShowMap( clan );
	}

	void Accept( RustPlayer p, ClansClan clan )
	{
		if ( clan == null || !clan.Invites.Contains( p.SteamId ) ) { Start( p, /*lang*/ "This invitation is gone." ); return; }
		if ( clan.Members.Count >= _config.MaxMembers ) { Start( p, /*lang*/ "This clan is full." ); return; }
		Join( p, clan, 0 );
		Tell( clan, Lang.Msg( "{0} joined the clan.", p.DisplayName ) );
		Members( p, clan );
	}

	/// <summary>Takes a member out, online or not. An owner hands over to the first officer, else to the first member; the last one ends the clan.</summary>
	void Remove( ClansClan clan, string id )
	{
		HideMap( clan );
		var owned = RoleOf( clan, id ) == 2;
		clan.Members.Remove( id );
		_clanOf.Remove( id );
		var p = FindPlayer( id );
		if ( p != null ) Tag( p );
		if ( clan.Members.Count == 0 ) { End( clan ); return; }
		if ( owned )
		{
			var next = "";
			foreach ( var other in clan.Members.Keys ) if ( next == "" || clan.Members[other].Role > clan.Members[next].Role ) next = other;
			clan.Members[next].Role = 2;
		}
		Save();
		ShowMap( clan );
	}

	void End( ClansClan clan )
	{
		HideMap( clan );
		var online = Online( clan );
		foreach ( var id in clan.Members.Keys ) _clanOf.Remove( id );
		_data.Clans.Remove( clan.Tag );
		// the next clan to take this tag must not inherit its allies
		foreach ( var tag in _data.Clans.Keys )
		{
			_data.Clans[tag].Allies.Remove( clan.Tag );
			_data.Clans[tag].Offers.Remove( clan.Tag );
		}
		Save();
		foreach ( var p in online ) Tag( p );
		var war = WarOf( clan );
		if ( war != null ) Finish( war );
	}

	void Invite( RustPlayer p, ClansClan clan, string id )
	{
		var target = FindPlayer( id );
		var wrong = "";
		if ( target != null ) id = target.SteamId;   // a name typed in the chat
		if ( target == null ) wrong = /*lang*/ "No such player online.";
		else if ( _clanOf.ContainsKey( id ) ) wrong = /*lang*/ "They already have a clan.";
		else if ( clan.Members.Count >= _config.MaxMembers ) wrong = /*lang*/ "Your clan is full.";
		else if ( clan.Invites.Count >= 20 ) wrong = /*lang*/ "Too many invitations waiting: cancel some.";
		else if ( _asked.ContainsKey( id ) && RealTime.Now - _asked[id] < 60f ) wrong = /*lang*/ "They were just invited: wait a minute.";
		if ( wrong != "" ) { Notify( p, wrong ); Invites( p, clan ); return; }
		var unseen = IsIgnoring( target, p );
		if ( !unseen ) clan.Unseen.Remove( id );
		else if ( !clan.Invites.Contains( id ) ) clan.Unseen.Add( id );   // another officer's invitation stays
		if ( !clan.Invites.Contains( id ) ) clan.Invites.Add( id );
		_asked[id] = RealTime.Now;
		_dirty = true;
		// a window in the middle of a fight would get them killed: a notice then
		var busy = target.IsDead || Playing( target ) != "" || (_fought.ContainsKey( id ) && RealTime.Now - _fought[id] < 30f);
		if ( unseen ) { Invites( p, clan ); return; }   // the same window as below
		if ( _config.InvitePopup && !busy ) Start( target, "" );
		else Notify( target, new PluginNotice { Title = clan.Name, Text = Lang.Msg( "{0} invites you", p.DisplayName ), Icon = "group_add", Color = clan.Color, Seconds = 15, Accept = $"/clan accept {clan.Tag}", AcceptText = /*lang*/ "Join", RefuseText = /*lang*/ "Not now", Sound = "plugin_coin" } );
		Invites( p, clan );
	}

	/// <summary>One button for the four cases: break the alliance, accept their offer, take back ours, or make one.</summary>
	void Ally( RustPlayer p, ClansClan clan, ClansClan other, bool sure )
	{
		if ( other == null || other == clan ) { Diplomacy( p, clan ); return; }
		if ( clan.Allies.Contains( other.Tag ) )
		{
			if ( !sure ) { Confirm( p, clan, /*lang*/ "End the alliance?", Lang.Msg( "{0} and your clan can hurt each other again.", other.Name ), /*lang*/ "End it", $"ally {other.Tag}" ); return; }
			clan.Allies.Remove( other.Tag );
			other.Allies.Remove( clan.Tag );
			Tell( clan, Lang.Msg( "The alliance with {0} is over.", Colored( other ) ) );
			Tell( other, Lang.Msg( "The alliance with {0} is over.", Colored( clan ) ) );
		}
		else if ( clan.Offers.Contains( other.Tag ) ) clan.Offers.Remove( other.Tag );
		else if ( WarOf( clan ) != null && WarOf( clan ) == WarOf( other ) ) Notify( p, /*lang*/ "You are at war with them" );
		else if ( clan.Allies.Count >= _config.MaxAllies ) Notify( p, Lang.Msg( "You already have {0}", Lang.Phrase( Allies( clan.Allies.Count ) ) ) );
		else if ( other.Allies.Count >= _config.MaxAllies ) Notify( p, Lang.Msg( "They already have {0}", Lang.Phrase( Allies( other.Allies.Count ) ) ) );
		else if ( other.Offers.Contains( clan.Tag ) )
		{
			other.Offers.Remove( clan.Tag );
			clan.Allies.Add( other.Tag );
			other.Allies.Add( clan.Tag );
			Tell( clan, Lang.Msg( "You are now allied with {0}.", Colored( other ) ) );
			Tell( other, Lang.Msg( "You are now allied with {0}.", Colored( clan ) ) );
		}
		else
		{
			clan.Offers.Add( other.Tag );
			var key = $"{clan.Tag} {other.Tag}";
			if ( !_asked.ContainsKey( key ) || RealTime.Now - _asked[key] > 300f ) Tell( other, Lang.Msg( "{0} offers an alliance: /clan", Colored( clan ) ) );
			_asked[key] = RealTime.Now;
		}
		Save();
		Diplomacy( p, clan );
	}

	// ------------------------------------------------------------------ windows

	static string People( int n ) => n == 1 ? /*lang*/ "1 member" : Lang.Msg( "{0} members", n.ToString( "#,0" ) );
	static string Killed( int n ) => n == 1 ? /*lang*/ "1 kill" : Lang.Msg( "{0} kills", n.ToString( "#,0" ) );
	static string Died( int n ) => n == 1 ? /*lang*/ "1 death" : Lang.Msg( "{0} deaths", n.ToString( "#,0" ) );
	static string Allies( int n ) => n == 1 ? /*lang*/ "1 ally" : Lang.Msg( "{0} allies", n.ToString( "#,0" ) );

	int Kills( ClansClan clan )
	{
		var kills = 0;
		foreach ( var id in clan.Members.Keys ) kills += clan.Members[id].Kills;
		return kills;
	}

	int Deaths( ClansClan clan )
	{
		var deaths = 0;
		foreach ( var id in clan.Members.Keys ) deaths += clan.Members[id].Deaths;
		return deaths;
	}

	PluginMenu Window( ClansClan clan, string tab )
	{
		var menu = new PluginMenu { Title = clan == null ? /*lang*/ "Clans" : $"{clan.Name}  [{clan.Tag}]", Icon = "groups", Color = clan == null ? Green : clan.Color, Wide = true, KeepOpen = true };
		if ( clan == null ) AddTab( menu, /*lang*/ "Join or create", "group_add", "/clan", tab == "start" );
		else
		{
			AddTab( menu, /*lang*/ "Members", "group", "/clan", tab == "members" );
			AddTab( menu, /*lang*/ "Invites", "person_add", "/clan invites", tab == "invites" );
			AddTab( menu, /*lang*/ "Diplomacy", "handshake", "/clan allies", tab == "allies" );
			if ( _config.WarDays > 0f ) AddTab( menu, /*lang*/ "War", "military_tech", "/clan war", tab == "war" );
			menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Online", Value = $"{Online( clan ).Count} / {clan.Members.Count}", Icon = "group" } );
			menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Kills", Value = $"{Kills( clan ):#,0}", Icon = "my_location" } );
			menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Deaths", Value = $"{Deaths( clan ):#,0}", Icon = "heart_broken" } );
			if ( _config.MaxLevel > 0 ) menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Level", Value = $"{Level( clan )} / {_config.MaxLevel}", Icon = "trending_up" } );
			var war = WarOf( clan );
			if ( war != null ) menu.Stats.Add( new PluginMenuStat { Label = Lang.Msg( "War on {0}", Enemy( war, clan ) ), Value = $"{war.Kills[clan.Tag]} - {war.Kills[Enemy( war, clan )]}", Icon = "military_tech", Color = Red } );
		}
		AddTab( menu, /*lang*/ "Top clans", "leaderboard", "/clan top", tab == "top" );
		return menu;
	}

	void AddTab( PluginMenu menu, string label, string icon, string command, bool selected ) =>
		menu.Tabs.Add( new PluginMenuButton { Label = label, Icon = icon, Command = command, Selected = selected } );

	void Start( RustPlayer p, string wrong, bool form = false )
	{
		var menu = Window( null, "start" );
		foreach ( var tag in _data.Clans.Keys )
		{
			var clan = _data.Clans[tag];
			if ( !Invited( clan, p.SteamId ) ) continue;
			var group = Lang.Msg( "{0} invites you", clan.Name );
			menu.Buttons.Add( new PluginMenuButton { Group = group, Label = /*lang*/ "Accept", Description = Lang.Msg( "{0}, {1}", Lang.Phrase( People( clan.Members.Count ) ), Lang.Phrase( Killed( Kills( clan ) ) ) ), Icon = "check", Color = Green, Command = $"/clan accept {tag}" } );
			menu.Buttons.Add( new PluginMenuButton { Group = group, Label = /*lang*/ "Decline", Icon = "close", Color = Red, Command = $"/clan decline {tag}" } );
		}
		var invited = menu.Buttons.Count > 0;
		menu.Text = wrong != "" ? Lang.Msg( "<color={0}>{1}</color>", Red, Lang.Phrase( wrong ) ) : menu.Buttons.Count > 0 ? /*lang*/ "Answer an invitation, or create your own clan." : /*lang*/ "Create your clan, or ask a friend to invite you.";
		// an invitation first: the form waits behind its button
		if ( invited && !form && wrong == "" )
		{
			menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "New clan", Label = /*lang*/ "Create your own clan", Icon = "add", Command = "/clan new" } );
			ShowMenu( p, menu );
			return;
		}
		var colors = new PluginMenuField { Id = "color", Label = /*lang*/ "Color", Type = "choice", Value = "Green" };
		foreach ( var color in _colors.Keys ) colors.Options.Add( color );
		menu.Fields.Add( new PluginMenuField { Id = "name", Label = /*lang*/ "Name", Placeholder = /*lang*/ "Night Shift" } );
		menu.Fields.Add( new PluginMenuField { Id = "tag", Label = /*lang*/ "Tag", Placeholder = /*lang*/ "NITE", Hint = /*lang*/ "2 to 5 letters, shown in the chat" } );
		menu.Fields.Add( colors );
		menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "New clan", Label = /*lang*/ "Create the clan", Icon = "add", Command = "/clan create {name} {tag} {color}" } );
		ShowMenu( p, menu );
	}

	void Members( RustPlayer p, ClansClan clan )
	{
		var menu = Window( clan, "members" );
		var role = RoleOf( clan, p.SteamId );
		var online = Online( clan );
		for ( var rank = 2; rank >= 0; rank-- )
			foreach ( var id in clan.Members.Keys )
			{
				var m = clan.Members[id];
				if ( m.Role != rank ) continue;
				var here = false;
				foreach ( var other in online ) if ( other.SteamId == id ) here = true;
				menu.Buttons.Add( new PluginMenuButton
				{
					Group = /*lang*/ "Members", Label = $"<b>{m.Name}</b>", Description = Lang.Msg( "{0}   <color=#8a8a8a>{1}, {2}</color>", Lang.Phrase( Title( rank ) ), Lang.Phrase( Killed( m.Kills ) ), Lang.Phrase( Died( m.Deaths ) ) ), Note = here ? Lang.Msg( "<color={0}>Online</color>", Green ) : /*lang*/ "Offline",
					Icon = rank == 2 ? "star" : rank == 1 ? "shield" : "person", Selected = id == p.SteamId, Color = here ? Green : "", Command = role > rank ? $"/clan member {id}" : "",
				} );
			}
		if ( _config.MaxLevel > 0 )
		{
			var level = Level( clan );
			var top = level >= _config.MaxLevel;
			menu.Buttons.Add( new PluginMenuButton
			{
				Group = /*lang*/ "Level", Label = Lang.Msg( "Level {0}", level ), Icon = "trending_up", Note = Bonus( level ), Bar = top ? 1f : (float)((clan.Xp - XpFor( level )) / (XpFor( level + 1 ) - XpFor( level ))),
				Description = top ? /*lang*/ "The highest level" : Lang.Msg( "{0} / {1} XP, from what members gather and the players they kill", (clan.Xp - XpFor( level )).ToString( "#,0" ), (XpFor( level + 1 ) - XpFor( level )).ToString( "#,0" ) ),
			} );
		}
		if ( _config.SharedDoors ) Toggle( menu, /*lang*/ "Shared doors", /*lang*/ "Members open each other's doors", "door_front", "doors", clan.Doors, role );
		Toggle( menu, /*lang*/ "Friendly fire", /*lang*/ "Members can hurt each other", "local_fire_department", "fire", clan.FriendlyFire, role );
		if ( _config.MapMarkers ) Toggle( menu, /*lang*/ "Members on the map", /*lang*/ "Those online, on the minimap and the map", "map", "map", clan.Map, role );
		menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Leave", Label = /*lang*/ "Leave the clan", Icon = "logout", Color = Red, Command = "/clan leave" } );
		if ( role == 2 ) menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Leave", Label = /*lang*/ "Disband the clan", Icon = "delete", Color = Red, Command = "/clan disband" } );
		menu.Footer = /*lang*/ "/c <color=#ffffff>message</color> talks to your clan.";
		ShowMenu( p, menu );
	}

	void Toggle( PluginMenu menu, string label, string text, string icon, string id, bool on, int role ) => menu.Buttons.Add( new PluginMenuButton
	{
		Group = /*lang*/ "Rules", Label = label, Description = text, Icon = icon, Note = on ? Lang.Msg( "<color={0}>On</color>", Green ) : /*lang*/ "Off", Command = $"/clan set {id}", Disabled = role < 1, Tooltip = role < 1 ? /*lang*/ "Officers only" : "",
	} );

	void Member( RustPlayer p, ClansClan clan, string id )
	{
		var m = clan.Members[id];
		var role = RoleOf( clan, p.SteamId );
		if ( role <= m.Role ) { Members( p, clan ); return; }
		var menu = new PluginMenu { Title = m.Name, Icon = "person", Color = clan.Color, KeepOpen = true, Text = Lang.Msg( "{0}, {1}", Lang.Phrase( Title( m.Role ) ), Lang.Phrase( Killed( m.Kills ) ) ) };
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Back", Icon = "arrow_back", Command = "/clan" } );
		if ( role == 2 )
		{
			if ( m.Role == 0 ) menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Make officer", Description = /*lang*/ "Invites, removes members, chooses allies and rules", Icon = "shield", Command = $"/clan promote {id}" } );
			else menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Back to member", Icon = "person", Command = $"/clan demote {id}" } );
			menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Hand over the clan", Description = /*lang*/ "They become the owner, you an officer", Icon = "star", Color = "#ffd700", Command = $"/clan give {id}" } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Remove from the clan", Icon = "person_remove", Color = Red, Command = $"/clan kick {id}" } );
		ShowMenu( p, menu );
	}

	void Confirm( RustPlayer p, ClansClan clan, string title, string text, string yes, string command )
	{
		var menu = new PluginMenu { Title = title, Text = text, Icon = "help", Color = clan.Color, KeepOpen = true };
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Back", Icon = "arrow_back", Command = "/clan" } );
		menu.Buttons.Add( new PluginMenuButton { Label = yes, Icon = "close", Color = Red, Command = $"/clan {command} yes" } );
		ShowMenu( p, menu );
	}

	void Invites( RustPlayer p, ClansClan clan )
	{
		var menu = Window( clan, "invites" );
		var officer = RoleOf( clan, p.SteamId ) >= 1;
		menu.Search = true;
		menu.PageSize = 10;
		foreach ( var id in clan.Invites )
		{
			var guest = FindPlayer( id );
			menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Waiting for an answer", Label = guest != null ? guest.DisplayName : /*lang*/ "Offline player", Icon = "hourglass_top", Note = /*lang*/ "Cancel", Command = $"/clan cancel {id}", Disabled = !officer } );
		}
		foreach ( var other in Players )
			if ( !_clanOf.ContainsKey( other.SteamId ) && !clan.Invites.Contains( other.SteamId ) && !other.HideName )
				menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Players without a clan", Label = other.DisplayName, Icon = "person_add", Note = /*lang*/ "Invite", Command = $"/clan invite {other.SteamId}", Disabled = !officer } );
		menu.Text = !officer ? /*lang*/ "Officers invite players." : menu.Buttons.Count == 0 ? /*lang*/ "Everyone online already has a clan." : "";
		menu.Footer = Lang.Msg( "{0} of {1} members.", clan.Members.Count, _config.MaxMembers );
		ShowMenu( p, menu );
	}

	void Diplomacy( RustPlayer p, ClansClan clan )
	{
		var menu = Window( clan, "allies" );
		var officer = RoleOf( clan, p.SteamId ) >= 1;
		menu.Search = true;
		menu.PageSize = 10;
		AddClans( menu, clan, /*lang*/ "Allies", /*lang*/ "End", officer );
		AddClans( menu, clan, /*lang*/ "They offer an alliance", /*lang*/ "Accept", officer );
		AddClans( menu, clan, /*lang*/ "Offers sent", /*lang*/ "Cancel", officer );
		AddClans( menu, clan, /*lang*/ "Other clans", /*lang*/ "Offer", officer );
		menu.Text = menu.Buttons.Count == 0 ? /*lang*/ "No other clan yet." : /*lang*/ "Allied clans cannot hurt each other.";
		menu.Footer = officer ? Lang.Msg( "{0} allies at most. ", _config.MaxAllies ) : Lang.Msg( "{0} allies at most. Officers choose them.", _config.MaxAllies );
		ShowMenu( p, menu );
	}

	/// <summary>The tag on the other side of this clan's war.</summary>
	string Enemy( ClansWar war, ClansClan clan )
	{
		foreach ( var tag in war.Kills.Keys ) if ( tag != clan.Tag ) return tag;
		return "";
	}

	void War( RustPlayer p, ClansClan clan )
	{
		var menu = Window( clan, "war" );
		var owner = RoleOf( clan, p.SteamId ) == 2;
		var war = WarOf( clan );
		if ( war != null )
		{
			var enemy = Enemy( war, clan );
			menu.Text = Lang.Msg( "At war with {0}: <b>{1}</b> to <b>{2}</b>, {3} left.", NameOf( enemy ), war.Kills[clan.Tag], war.Kills[enemy], Lang.Phrase( Span( war.Ends - Now() ) ) );
			menu.Footer = /*lang*/ "Killing one of their members is worth a point, once every 30 minutes for the same player.";
		}
		else
		{
			menu.Search = true;
			menu.PageSize = 10;
			foreach ( var tag in _data.Clans.Keys )
			{
				var other = _data.Clans[tag];
				if ( other != clan ) menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Declare war on", Label = Colored( other ), Description = About( other ), Icon = "groups", Color = other.Color, Note = WarOf( other ) != null ? /*lang*/ "At war" : Allied( clan, other ) ? /*lang*/ "Ally" : "", Command = $"/clan war {tag}", Disabled = !owner } );
			}
			menu.Text = menu.Buttons.Count == 0 ? /*lang*/ "No other clan yet." : clan.PeaceUntil > Now() ? Lang.Msg( "Your clan is at peace for {0}.", Lang.Phrase( Span( clan.PeaceUntil - Now() ) ) ) : Lang.Msg( "A war lasts {0}, most kills wins. It cannot be refused.", Lang.Phrase( Span( (long)(_config.WarDays * 86400f) ) ) );
			menu.Footer = owner ? "" : /*lang*/ "The owner declares war.";
		}
		if ( clan.LastWar != "" ) menu.Footer = menu.Footer == "" ? Lang.Msg( "Last war: {0}", Lang.Phrase( clan.LastWar ) ) : Lang.Msg( "{0}  Last war: {1}", Lang.Phrase( menu.Footer ), Lang.Phrase( clan.LastWar ) );
		ShowMenu( p, menu );
	}

	string About( ClansClan clan ) => _config.MaxLevel > 0 ? Lang.Msg( "{0}, {1}, level {2}", Lang.Phrase( People( clan.Members.Count ) ), Lang.Phrase( Killed( Kills( clan ) ) ), Level( clan ) ) : Lang.Msg( "{0}, {1}", Lang.Phrase( People( clan.Members.Count ) ), Lang.Phrase( Killed( Kills( clan ) ) ) );

	void AddClans( PluginMenu menu, ClansClan clan, string group, string note, bool officer )
	{
		foreach ( var tag in _data.Clans.Keys )
		{
			var other = _data.Clans[tag];
			if ( other == clan ) continue;
			var its = clan.Allies.Contains( tag ) ? /*lang*/ "End" : clan.Offers.Contains( tag ) ? /*lang*/ "Cancel" : other.Offers.Contains( clan.Tag ) ? /*lang*/ "Accept" : /*lang*/ "Offer";
			if ( its != note ) continue;
			menu.Buttons.Add( new PluginMenuButton { Group = group, Label = Colored( other ), Description = About( other ), Icon = "groups", Color = other.Color, Note = note, Command = $"/clan ally {tag}", Disabled = !officer } );
		}
	}

	void Top( RustPlayer p )
	{
		var mine = ClanOf( p.SteamId );
		var menu = Window( mine, "top" );
		var top = new List<string>( _data.Clans.Keys );
		for ( var i = 0; i < top.Count && i < 10; i++ )
		{
			var best = i;
			for ( var j = i + 1; j < top.Count; j++ ) if ( Kills( _data.Clans[top[j]] ) > Kills( _data.Clans[top[best]] ) ) best = j;
			var tag = top[best];
			top[best] = top[i];
			top[i] = tag;
			var clan = _data.Clans[tag];
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = $"<b>#{i + 1}</b>  {Colored( clan )}", Description = _config.MaxLevel > 0 ? Lang.Msg( "{0}, {1} online, level {2}", Lang.Phrase( People( clan.Members.Count ) ), Online( clan ).Count, Level( clan ) ) : Lang.Msg( "{0}, {1} online", Lang.Phrase( People( clan.Members.Count ) ), Online( clan ).Count ), Note = Killed( Kills( clan ) ), Icon = "groups", Selected = clan == mine,
				Color = i == 0 ? "#ffd700" : i == 1 ? "#c0c0c0" : i == 2 ? "#cd7f32" : "",
			} );
		}
		if ( top.Count == 0 ) menu.Text = /*lang*/ "No clan yet.";
		ShowMenu( p, menu );
	}
}
