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

	public override string Description => "Clans with a chat tag, shared doors, allies, levels that give more resources, and wars. /clan";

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
		foreach ( var c in _data.Clans.Values ) if ( Invited( c, player.SteamId ) ) return "Invitation";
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
		AddCommand( "clan", OnClan, "Your clan: members, invites, allies, war" );
		AddCommand( "c", OnClanChat, "Talk to your clan", false, "<message>" );
		AddTile( new PluginTile { Label = "Clan", Command = "/clan", Icon = "group", Category = "Bases and friends", Description = "Members, invites, allies, war" } );
		AddPlayerAction( "Invite to clan", "/clan invite {id}", "group_add" );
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
	string Title( int role ) => role == 2 ? "Owner" : role == 1 ? "Officer" : "Member";
	string Colored( ClansClan clan ) => $"<color={clan.Color}>[{clan.Tag}]</color> {clan.Name}";

	List<RustPlayer> Online( ClansClan clan )
	{
		var list = new List<RustPlayer>();
		foreach ( var p in Players ) if ( clan.Members.ContainsKey( p.SteamId ) ) list.Add( p );
		return list;
	}

	void Tell( ClansClan clan, string text )
	{
		foreach ( var p in Online( clan ) ) Reply( p, $"<color={clan.Color}>[{clan.Tag}]</color> {text}" );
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
		if ( _kills.ContainsKey( key ) && RealTime.Now - _kills[key] < 1800f ) return;
		_kills[key] = RealTime.Now;
		if ( mine != null ) mine.Members[killer.SteamId].Kills++;
		if ( theirs != null ) theirs.Members[player.SteamId].Deaths++;
		_dirty = true;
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
		if ( clan == null ) { Reply( p, "You have no clan: /clan" ); return; }
		if ( text == "" ) { Reply( p, "/c <message>" ); return; }
		if ( _said.ContainsKey( p.SteamId ) && RealTime.Now - _said[p.SteamId] < 1f ) return;
		_said[p.SteamId] = RealTime.Now;
		if ( text.Length > 128 ) text = text.Substring( 0, 128 );
		text = FilterChat( p, text );
		if ( text == "" ) return;   // muted: they were told
		Tell( clan, $"<b>{p.DisplayName}</b>: {text}" );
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

	string Bonus( int level ) => $"+{level * _config.GatherBonus:0.#} % resources gathered";

	void Earn( ClansClan clan, float xp )
	{
		var before = Level( clan );
		clan.Xp += xp;
		_dirty = true;
		var level = Level( clan );
		if ( level <= before ) return;
		foreach ( var p in Online( clan ) ) Notify( p, new PluginNotice { Title = $"Clan level {level}", Text = Bonus( level ), Icon = "trending_up", Color = clan.Color, Seconds = 8, Sound = "plugin_level" } );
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
		if ( seconds >= 86400 ) return $"{seconds / 86400} d {seconds % 86400 / 3600} h";
		if ( seconds >= 3600 ) return $"{seconds / 3600} h {seconds % 3600 / 60:00} min";
		return $"{Math.Max( 1, seconds / 60 )} min";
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
		if ( _config.WarDays <= 0f ) return "There are no clan wars on this server.";
		if ( other == null || other == clan ) return "No such clan.";
		if ( Allied( clan, other ) ) return $"{other.Name} is your ally: end the alliance first.";
		if ( WarOf( clan ) != null ) return "You are already at war.";
		if ( WarOf( other ) != null ) return $"{other.Name} is already at war.";
		if ( clan.PeaceUntil > Now() ) return $"Your clan is at peace for {Span( clan.PeaceUntil - Now() )}.";
		if ( other.PeaceUntil > Now() ) return $"{other.Name} is at peace for {Span( other.PeaceUntil - Now() )}.";
		return "";
	}

	void Declare( RustPlayer p, ClansClan clan, ClansClan other, bool sure )
	{
		var wrong = NoWar( clan, other );
		if ( wrong != "" ) { Notify( p, wrong ); War( p, clan ); return; }
		var length = Span( (long)(_config.WarDays * 86400f) );
		if ( !sure ) { Confirm( p, clan, $"War on {other.Name}?", $"It lasts {length}, and nobody can stop it before. The clan with the most kills wins.", "Declare war", $"war {other.Tag}" ); return; }
		var war = new ClansWar { Ends = Now() + (long)(_config.WarDays * 86400f) };
		war.Kills[clan.Tag] = 0;
		war.Kills[other.Tag] = 0;
		_data.Wars.Add( war );
		Save();
		Announce( war, "War", $"{Colored( clan )} declares war on {Colored( other )}: {length}, the most kills win.", "plugin_horn" );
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
		var text = $"{NameOf( won )} wins the war against {NameOf( lost )}, {war.Kills[won]} to {war.Kills[lost]}.";
		if ( !_data.Clans.ContainsKey( lost ) ) text = $"{NameOf( won )} wins the war: {NameOf( lost )} is no more.";
		else if ( war.Kills[won] == war.Kills[lost] ) text = $"The war between {NameOf( won )} and {NameOf( lost )} ends in a draw, {war.Kills[won]} to {war.Kills[lost]}.";
		foreach ( var tag in tags )
		{
			if ( !_data.Clans.ContainsKey( tag ) ) continue;
			_data.Clans[tag].LastWar = text;
			_data.Clans[tag].PeaceUntil = NextWar();
		}
		Save();
		Announce( war, "End of the war", text, "plugin_gong" );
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
			else Start( p, what == "invite" ? "You have no clan yet: create it, then invite them." : "", what == "new" );
			return;
		}
		// rights and state are checked again here: a button may be old, and anything can be typed
		var officer = RoleOf( clan, id ) >= 1;
		var owner = RoleOf( clan, id ) == 2;
		if ( what == "invites" ) Invites( p, clan );
		else if ( what == "allies" ) Diplomacy( p, clan );
		else if ( what == "invite" && officer ) Invite( p, clan, arg );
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
			if ( cmd.Arg( 2 ) != "yes" ) { Confirm( p, clan, $"Remove {name}?", "They will need a new invitation to come back.", "Remove", $"kick {arg}" ); return; }
			Remove( clan, arg );
			Tell( clan, $"{name} was removed from the clan." );
			var gone = FindPlayer( arg );
			if ( gone != null ) Reply( gone, $"You were removed from {Colored( clan )}." );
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
			if ( cmd.Arg( 2 ) != "yes" ) { Confirm( p, clan, "Hand over the clan?", $"{clan.Members[arg].Name} becomes the owner, you an officer. Only they can give it back.", "Hand over", $"give {arg}" ); return; }
			clan.Members[id].Role = 1;
			clan.Members[arg].Role = 2;
			Save();
			Tell( clan, $"{clan.Members[arg].Name} now owns the clan." );
			Members( p, clan );
		}
		else if ( what == "leave" )
		{
			if ( arg != "yes" ) { Confirm( p, clan, "Leave the clan?", clan.Members.Count == 1 ? "You are the last member: the clan ends, its level is lost." : owner ? "You own it: the next in rank takes over." : "You will need a new invitation to come back.", "Leave", "leave" ); return; }
			Remove( clan, id );
			Tell( clan, $"{p.DisplayName} left the clan." );
			Start( p, "" );
		}
		else if ( what == "disband" && owner )
		{
			if ( arg != "yes" ) { Confirm( p, clan, "Disband the clan?", "Everyone leaves, the level is lost and the tag is free again. A war under way is lost. This cannot be undone.", "Disband", "disband" ); return; }
			Tell( clan, "The clan was disbanded." );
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
			if ( arg == "fire" ) Tell( clan, clan.FriendlyFire ? "Friendly fire is <color=#ff5a4d>on</color>: members can hurt each other." : "Friendly fire is off." );
			Members( p, clan );
		}
		else
		{
			if ( !officer && (what == "invite" || what == "cancel" || what == "ally" || what == "kick" || what == "set") ) Notify( p, "Only the officers of your clan can do that." );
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
		if ( name.Length < 3 || name.Length > 24 ) wrong = "The name takes 3 to 24 letters.";
		if ( tag.Length < 2 || tag.Length > 5 ) wrong = "The tag takes 2 to 5 letters.";
		foreach ( var c in tag ) if ( c < 'A' || c > 'Z' ) wrong = "The tag takes letters from A to Z only.";
		if ( wrong == "" && _data.Clans.ContainsKey( tag ) ) wrong = $"The tag {tag} is taken.";
		foreach ( var banned in _config.BannedTags ) if ( string.Equals( banned, tag, StringComparison.OrdinalIgnoreCase ) ) wrong = "This tag is not allowed.";
		foreach ( var other in _data.Clans.Keys ) if ( string.Equals( _data.Clans[other].Name, name, StringComparison.OrdinalIgnoreCase ) ) wrong = "This name is taken.";
		if ( wrong != "" ) { Start( p, wrong ); return; }
		// at peace at first: or a clan made again and again could declare war on everyone
		var clan = new ClansClan { Tag = tag, Name = name, Color = _colors.ContainsKey( color ) ? _colors[color] : Green, PeaceUntil = NextWar() };
		_data.Clans[tag] = clan;
		Join( p, clan, 2 );
		Notify( p, new PluginNotice { Title = name, Text = "Your clan is ready: invite your friends", Icon = "groups", Color = clan.Color, Seconds = 5, Sound = "plugin_win" } );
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
		if ( clan == null || !clan.Invites.Contains( p.SteamId ) ) { Start( p, "This invitation is gone." ); return; }
		if ( clan.Members.Count >= _config.MaxMembers ) { Start( p, "This clan is full." ); return; }
		Join( p, clan, 0 );
		Tell( clan, $"{p.DisplayName} joined the clan." );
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
		if ( target == null ) wrong = "No such player online.";
		else if ( _clanOf.ContainsKey( id ) ) wrong = "They already have a clan.";
		else if ( clan.Members.Count >= _config.MaxMembers ) wrong = "Your clan is full.";
		else if ( clan.Invites.Count >= 20 ) wrong = "Too many invitations waiting: cancel some.";
		else if ( _asked.ContainsKey( id ) && RealTime.Now - _asked[id] < 60f ) wrong = "They were just invited: wait a minute.";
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
		else Notify( target, new PluginNotice { Title = clan.Name, Text = $"{p.DisplayName} invites you", Icon = "group_add", Color = clan.Color, Seconds = 15, Accept = $"/clan accept {clan.Tag}", AcceptText = "Join", RefuseText = "Not now", Sound = "plugin_coin" } );
		Invites( p, clan );
	}

	/// <summary>One button for the four cases: break the alliance, accept their offer, take back ours, or make one.</summary>
	void Ally( RustPlayer p, ClansClan clan, ClansClan other, bool sure )
	{
		if ( other == null || other == clan ) { Diplomacy( p, clan ); return; }
		if ( clan.Allies.Contains( other.Tag ) )
		{
			if ( !sure ) { Confirm( p, clan, "End the alliance?", $"{other.Name} and your clan can hurt each other again.", "End it", $"ally {other.Tag}" ); return; }
			clan.Allies.Remove( other.Tag );
			other.Allies.Remove( clan.Tag );
			Tell( clan, $"The alliance with {Colored( other )} is over." );
			Tell( other, $"The alliance with {Colored( clan )} is over." );
		}
		else if ( clan.Offers.Contains( other.Tag ) ) clan.Offers.Remove( other.Tag );
		else if ( WarOf( clan ) != null && WarOf( clan ) == WarOf( other ) ) Notify( p, "You are at war with them" );
		else if ( clan.Allies.Count >= _config.MaxAllies ) Notify( p, $"You already have {Plural( clan.Allies.Count, "ally", "allies" )}" );
		else if ( other.Allies.Count >= _config.MaxAllies ) Notify( p, $"They already have {Plural( other.Allies.Count, "ally", "allies" )}" );
		else if ( other.Offers.Contains( clan.Tag ) )
		{
			other.Offers.Remove( clan.Tag );
			clan.Allies.Add( other.Tag );
			other.Allies.Add( clan.Tag );
			Tell( clan, $"You are now allied with {Colored( other )}." );
			Tell( other, $"You are now allied with {Colored( clan )}." );
		}
		else
		{
			clan.Offers.Add( other.Tag );
			var key = $"{clan.Tag} {other.Tag}";
			if ( !_asked.ContainsKey( key ) || RealTime.Now - _asked[key] > 300f ) Tell( other, $"{Colored( clan )} offers an alliance: /clan" );
			_asked[key] = RealTime.Now;
		}
		Save();
		Diplomacy( p, clan );
	}

	// ------------------------------------------------------------------ windows

	static string Plural( int n, string one, string many ) => n == 1 ? $"1 {one}" : $"{n:#,0} {many}";
	static string People( int n ) => Plural( n, "member", "members" );
	static string Killed( int n ) => Plural( n, "kill", "kills" );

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
		var menu = new PluginMenu { Title = clan == null ? "Clans" : $"{clan.Name}  [{clan.Tag}]", Icon = "groups", Color = clan == null ? Green : clan.Color, Wide = true, KeepOpen = true };
		if ( clan == null ) AddTab( menu, "Join or create", "group_add", "/clan", tab == "start" );
		else
		{
			AddTab( menu, "Members", "group", "/clan", tab == "members" );
			AddTab( menu, "Invites", "person_add", "/clan invites", tab == "invites" );
			AddTab( menu, "Diplomacy", "handshake", "/clan allies", tab == "allies" );
			if ( _config.WarDays > 0f ) AddTab( menu, "War", "military_tech", "/clan war", tab == "war" );
			menu.Stats.Add( new PluginMenuStat { Label = "Online", Value = $"{Online( clan ).Count} / {clan.Members.Count}", Icon = "group" } );
			menu.Stats.Add( new PluginMenuStat { Label = "Kills", Value = $"{Kills( clan ):#,0}", Icon = "my_location" } );
			menu.Stats.Add( new PluginMenuStat { Label = "Deaths", Value = $"{Deaths( clan ):#,0}", Icon = "heart_broken" } );
			if ( _config.MaxLevel > 0 ) menu.Stats.Add( new PluginMenuStat { Label = "Level", Value = $"{Level( clan )} / {_config.MaxLevel}", Icon = "trending_up" } );
			var war = WarOf( clan );
			if ( war != null ) menu.Stats.Add( new PluginMenuStat { Label = $"War on {Enemy( war, clan )}", Value = $"{war.Kills[clan.Tag]} - {war.Kills[Enemy( war, clan )]}", Icon = "military_tech", Color = Red } );
		}
		AddTab( menu, "Top clans", "leaderboard", "/clan top", tab == "top" );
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
			var group = $"{clan.Name} invites you";
			menu.Buttons.Add( new PluginMenuButton { Group = group, Label = "Accept", Description = $"{People( clan.Members.Count )}, {Killed( Kills( clan ) )}", Icon = "check", Color = Green, Command = $"/clan accept {tag}" } );
			menu.Buttons.Add( new PluginMenuButton { Group = group, Label = "Decline", Icon = "close", Color = Red, Command = $"/clan decline {tag}" } );
		}
		var invited = menu.Buttons.Count > 0;
		menu.Text = wrong != "" ? $"<color={Red}>{wrong}</color>" : menu.Buttons.Count > 0 ? "Answer an invitation, or create your own clan." : "Create your clan, or ask a friend to invite you.";
		// an invitation first: the form waits behind its button
		if ( invited && !form && wrong == "" )
		{
			menu.Buttons.Add( new PluginMenuButton { Group = "New clan", Label = "Create your own clan", Icon = "add", Command = "/clan new" } );
			ShowMenu( p, menu );
			return;
		}
		var colors = new PluginMenuField { Id = "color", Label = "Color", Type = "choice", Value = "Green" };
		foreach ( var color in _colors.Keys ) colors.Options.Add( color );
		menu.Fields.Add( new PluginMenuField { Id = "name", Label = "Name", Placeholder = "Night Shift" } );
		menu.Fields.Add( new PluginMenuField { Id = "tag", Label = "Tag", Placeholder = "NITE", Hint = "2 to 5 letters, shown in the chat" } );
		menu.Fields.Add( colors );
		menu.Buttons.Add( new PluginMenuButton { Group = "New clan", Label = "Create the clan", Icon = "add", Command = "/clan create {name} {tag} {color}" } );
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
					Group = "Members", Label = $"<b>{m.Name}</b>", Description = $"{Title( rank )}   <color=#8a8a8a>{Killed( m.Kills )}, {Plural( m.Deaths, "death", "deaths" )}</color>", Note = here ? $"<color={Green}>Online</color>" : "Offline",
					Icon = rank == 2 ? "star" : rank == 1 ? "shield" : "person", Selected = id == p.SteamId, Color = here ? Green : "", Command = role > rank ? $"/clan member {id}" : "",
				} );
			}
		if ( _config.MaxLevel > 0 )
		{
			var level = Level( clan );
			var top = level >= _config.MaxLevel;
			menu.Buttons.Add( new PluginMenuButton
			{
				Group = "Level", Label = $"Level {level}", Icon = "trending_up", Note = Bonus( level ), Bar = top ? 1f : (float)((clan.Xp - XpFor( level )) / (XpFor( level + 1 ) - XpFor( level ))),
				Description = top ? "The highest level" : $"{clan.Xp - XpFor( level ):#,0} / {XpFor( level + 1 ) - XpFor( level ):#,0} XP, from what members gather and the players they kill",
			} );
		}
		if ( _config.SharedDoors ) Toggle( menu, "Shared doors", "Members open each other's doors", "door_front", "doors", clan.Doors, role );
		Toggle( menu, "Friendly fire", "Members can hurt each other", "local_fire_department", "fire", clan.FriendlyFire, role );
		if ( _config.MapMarkers ) Toggle( menu, "Members on the map", "Those online, on the minimap and the map", "map", "map", clan.Map, role );
		menu.Buttons.Add( new PluginMenuButton { Group = "Leave", Label = "Leave the clan", Icon = "logout", Color = Red, Command = "/clan leave" } );
		if ( role == 2 ) menu.Buttons.Add( new PluginMenuButton { Group = "Leave", Label = "Disband the clan", Icon = "delete", Color = Red, Command = "/clan disband" } );
		menu.Footer = "/c <color=#ffffff>message</color> talks to your clan.";
		ShowMenu( p, menu );
	}

	void Toggle( PluginMenu menu, string label, string text, string icon, string id, bool on, int role ) => menu.Buttons.Add( new PluginMenuButton
	{
		Group = "Rules", Label = label, Description = text, Icon = icon, Note = on ? $"<color={Green}>On</color>" : "Off", Command = $"/clan set {id}", Disabled = role < 1, Tooltip = role < 1 ? "Officers only" : "",
	} );

	void Member( RustPlayer p, ClansClan clan, string id )
	{
		var m = clan.Members[id];
		var role = RoleOf( clan, p.SteamId );
		if ( role <= m.Role ) { Members( p, clan ); return; }
		var menu = new PluginMenu { Title = m.Name, Icon = "person", Color = clan.Color, KeepOpen = true, Text = $"{Title( m.Role )}, {Killed( m.Kills )}" };
		menu.Buttons.Add( new PluginMenuButton { Label = "Back", Icon = "arrow_back", Command = "/clan" } );
		if ( role == 2 )
		{
			if ( m.Role == 0 ) menu.Buttons.Add( new PluginMenuButton { Label = "Make officer", Description = "Invites, removes members, chooses allies and rules", Icon = "shield", Command = $"/clan promote {id}" } );
			else menu.Buttons.Add( new PluginMenuButton { Label = "Back to member", Icon = "person", Command = $"/clan demote {id}" } );
			menu.Buttons.Add( new PluginMenuButton { Label = "Hand over the clan", Description = "They become the owner, you an officer", Icon = "star", Color = "#ffd700", Command = $"/clan give {id}" } );
		}
		menu.Buttons.Add( new PluginMenuButton { Label = "Remove from the clan", Icon = "person_remove", Color = Red, Command = $"/clan kick {id}" } );
		ShowMenu( p, menu );
	}

	void Confirm( RustPlayer p, ClansClan clan, string title, string text, string yes, string command )
	{
		var menu = new PluginMenu { Title = title, Text = text, Icon = "help", Color = clan.Color, KeepOpen = true };
		menu.Buttons.Add( new PluginMenuButton { Label = "Back", Icon = "arrow_back", Command = "/clan" } );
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
			menu.Buttons.Add( new PluginMenuButton { Group = "Waiting for an answer", Label = guest != null ? guest.DisplayName : "Offline player", Icon = "hourglass_top", Note = "Cancel", Command = $"/clan cancel {id}", Disabled = !officer } );
		}
		foreach ( var other in Players )
			if ( !_clanOf.ContainsKey( other.SteamId ) && !clan.Invites.Contains( other.SteamId ) && !other.HideName )
				menu.Buttons.Add( new PluginMenuButton { Group = "Players without a clan", Label = other.DisplayName, Icon = "person_add", Note = "Invite", Command = $"/clan invite {other.SteamId}", Disabled = !officer } );
		menu.Text = !officer ? "Officers invite players." : menu.Buttons.Count == 0 ? "Everyone online already has a clan." : "";
		menu.Footer = $"{clan.Members.Count} of {_config.MaxMembers} members.";
		ShowMenu( p, menu );
	}

	void Diplomacy( RustPlayer p, ClansClan clan )
	{
		var menu = Window( clan, "allies" );
		var officer = RoleOf( clan, p.SteamId ) >= 1;
		menu.Search = true;
		menu.PageSize = 10;
		AddClans( menu, clan, "Allies", "End", officer );
		AddClans( menu, clan, "They offer an alliance", "Accept", officer );
		AddClans( menu, clan, "Offers sent", "Cancel", officer );
		AddClans( menu, clan, "Other clans", "Offer", officer );
		menu.Text = menu.Buttons.Count == 0 ? "No other clan yet." : "Allied clans cannot hurt each other.";
		menu.Footer = $"{_config.MaxAllies} allies at most. " + (officer ? "" : "Officers choose them.");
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
			menu.Text = $"At war with {NameOf( enemy )}: <b>{war.Kills[clan.Tag]}</b> to <b>{war.Kills[enemy]}</b>, {Span( war.Ends - Now() )} left.";
			menu.Footer = "Killing one of their members is a point, once every 30 minutes for the same player.";
		}
		else
		{
			menu.Search = true;
			menu.PageSize = 10;
			foreach ( var tag in _data.Clans.Keys )
			{
				var other = _data.Clans[tag];
				if ( other != clan ) menu.Buttons.Add( new PluginMenuButton { Group = "Declare war on", Label = Colored( other ), Description = About( other ), Icon = "groups", Color = other.Color, Note = WarOf( other ) != null ? "At war" : Allied( clan, other ) ? "Ally" : "", Command = $"/clan war {tag}", Disabled = !owner } );
			}
			menu.Text = menu.Buttons.Count == 0 ? "No other clan yet." : clan.PeaceUntil > Now() ? $"Your clan is at peace for {Span( clan.PeaceUntil - Now() )}." : $"A war lasts {Span( (long)(_config.WarDays * 86400f) )}, the most kills win. It cannot be refused.";
			menu.Footer = owner ? "" : "The owner declares war.";
		}
		if ( clan.LastWar != "" ) menu.Footer += (menu.Footer == "" ? "" : "  ") + $"Last war: {clan.LastWar}";
		ShowMenu( p, menu );
	}

	string About( ClansClan clan ) => $"{People( clan.Members.Count )}, {Killed( Kills( clan ) )}" + (_config.MaxLevel > 0 ? $", level {Level( clan )}" : "");

	void AddClans( PluginMenu menu, ClansClan clan, string group, string note, bool officer )
	{
		foreach ( var tag in _data.Clans.Keys )
		{
			var other = _data.Clans[tag];
			if ( other == clan ) continue;
			var its = clan.Allies.Contains( tag ) ? "End" : clan.Offers.Contains( tag ) ? "Cancel" : other.Offers.Contains( clan.Tag ) ? "Accept" : "Offer";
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
				Label = $"<b>#{i + 1}</b>  {Colored( clan )}", Description = $"{People( clan.Members.Count )}, {Online( clan ).Count} online" + (_config.MaxLevel > 0 ? $", level {Level( clan )}" : ""), Note = Killed( Kills( clan ) ), Icon = "groups", Selected = clan == mine,
				Color = i == 0 ? "#ffd700" : i == 1 ? "#c0c0c0" : i == 2 ? "#cd7f32" : "",
			} );
		}
		if ( top.Count == 0 ) menu.Text = "No clan yet.";
		ShowMenu( p, menu );
	}
}
