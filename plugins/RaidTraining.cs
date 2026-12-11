// RaidTraining: learn to raid, against the clock. /raidtraining opens the Games window: create a raid, or join one that waits. A ready-made
// metal base stands in front of you (small, medium or large); you and your team get C4 and grenades, and the clock runs until one of you
// takes the loot in its last room. Best times are kept for each base, with the explosives they took, and the fewest explosives too.
// Server plugin key 4 (N), or a button, puts a new base up and starts again.
// Each raid has its own room (PluginRoom): nobody else sees, hears or touches it. A base always comes back at the same place, so that the
// times compare.
// Your own inventory, health and position are put aside while you play and given back at the end, when you leave, when you disconnect and
// after a crash. A death costs time only: back to the start, with the explosives you had left.
// Install: copy this file into the server's data folder, plugins/RaidTraining.cs. Settings: plugins/config/RaidTraining.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class RaidItem
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
}

public class RaidTrainingConfig
{
	/// <summary>Raids at the same time.</summary>
	public int MaxMatches { get; set; } = 6;
	/// <summary>Players in one raid.</summary>
	public int MaxPlayers { get; set; } = 6;
	/// <summary>Players choose the base of a raid they create; false: only admins.</summary>
	public bool PlayersCreate { get; set; } = true;
	/// <summary>Seconds to look at the base before the clock starts.</summary>
	public float ReadySeconds { get; set; } = 20f;
	/// <summary>A raid that takes longer is lost.</summary>
	public float MaxMinutes { get; set; } = 15f;
	/// <summary>What each player gets. The best times of before no longer compare once it changes.</summary>
	public List<RaidItem> Explosives { get; set; } = new List<RaidItem> { new RaidItem { Item = "Explosive Charge", Amount = 20 }, new RaidItem { Item = "F1 Grenade", Amount = 20 } };
}

/// <summary>A base to raid. Cells are 5 m squares, doors are on the half-cell grid (BasePrefabs.All).</summary>
public class RaidBase
{
	public string Label { get; set; } = "";
	/// <summary>Name of the game's ready-made base. Not called Name: the script engine would take it for the plugin's in _bases.</summary>
	public string Prefab { get; set; } = "";
	/// <summary>The cell of its loot room.</summary>
	public int VaultX { get; set; }
	public int VaultY { get; set; }
	/// <summary>Its entrance, on the side of -x.</summary>
	public int DoorX { get; set; }
	public int DoorY { get; set; }
}

/// <summary>Where a base comes up, always the same.</summary>
public class RaidSite
{
	public Vector3 Position { get; set; }
	public float Yaw { get; set; }
	public Vector3 Start { get; set; }
}

/// <summary>The best of one team on one base.</summary>
public class RaidBest
{
	/// <summary>Their SteamIDs, sorted: the same players are the same team.</summary>
	public string Key { get; set; } = "";
	public string Names { get; set; } = "";
	public float Seconds { get; set; }
	public int Explosives { get; set; }
	/// <summary>Their raid with the fewest explosives, maybe another one.</summary>
	public int Fewest { get; set; }
	public float FewestSeconds { get; set; }
}

public class RaidTrainingData
{
	/// <summary>Base name → its place.</summary>
	public Dictionary<string, RaidSite> Sites { get; set; } = new Dictionary<string, RaidSite>();
	/// <summary>Base name → the best of each team.</summary>
	public Dictionary<string, List<RaidBest>> Best { get; set; } = new Dictionary<string, List<RaidBest>>();
}

public class RaidRaider
{
	public RustPlayer P { get; set; }
	/// <summary>Item → how many they got at the start.</summary>
	public Dictionary<string, int> Given { get; set; } = new Dictionary<string, int>();
	/// <summary>What they had when they died, until they are back.</summary>
	public List<WorldSave.SlotData> Kept { get; set; }
}

public class RaidMatch
{
	public string Id { get; set; } = "";
	public PluginRoom Room { get; set; }
	public PluginTeam Side { get; set; }
	public RaidBase Base { get; set; }
	/// <summary>On invitation: no ranking.</summary>
	public bool Private { get; set; }
	public Dictionary<string, RaidRaider> In { get; set; } = new Dictionary<string, RaidRaider>();
	/// <summary>SteamID of who starts the raid, and may start it again before its end.</summary>
	public string Leader { get; set; } = "";
	/// <summary>"ready", "raid" or "over".</summary>
	public string State { get; set; } = "ready";
	/// <summary>End of the state (RealTime).</summary>
	public float Until { get; set; }
	/// <summary>RealTime of the start; a double: a time needs hundredths, also after a week of uptime.</summary>
	public double GoAt { get; set; }
	public Vector3 Start { get; set; }
	public GameObject Built { get; set; }
	public GameObject Loot { get; set; }
	/// <summary>Who raids, those who left since too: a helper who leaves does not make it a record for one.</summary>
	public string Key { get; set; } = "";
	public string Names { get; set; } = "";
	/// <summary>Item → used by those who left.</summary>
	public Dictionary<string, int> Used { get; set; } = new Dictionary<string, int>();
	/// <summary>How the last raid went, for its window.</summary>
	public bool Won { get; set; }
	public string Result { get; set; } = "";
	public string ResultUsed { get; set; } = "";
	public string ResultNote { get; set; } = "";
}

public class RaidTraining : RustPlugin
{
	const string Accent = "#ff8a2a";
	const string Gold = "#ffd200";
	const string C4 = "Explosive Charge";
	/// <summary>Seconds a finished raid waits for another try.</summary>
	const float IdleSeconds = 120f;

	public override string Description => "Raid a ready-made base against the clock, with the explosives given: best times for three bases. /raidtraining";

	RaidTrainingConfig _config;
	RaidTrainingData _data;
	readonly List<RaidMatch> _matches = new List<RaidMatch>();
	int _lastId;
	/// <summary>RealTime of the last call for players.</summary>
	float _saidAt = -1000f;
	/// <summary>SteamID → RealTime of the last base they had built: a whole base and its room each time.</summary>
	readonly Dictionary<string, float> _builtAt = new Dictionary<string, float>();
	/// <summary>SteamIDs of who sees a card.</summary>
	readonly List<string> _shown = new List<string>();
	readonly List<RaidBase> _bases = new List<RaidBase>
	{
		new RaidBase { Label = "Small", Prefab = "SOLO 2x1", VaultX = 1, VaultY = 0, DoorX = -1, DoorY = 0 },
		new RaidBase { Label = "Medium", Prefab = "DUO 2x2", VaultX = 1, VaultY = 1, DoorX = -1, DoorY = 0 },
		new RaidBase { Label = "Large", Prefab = "CLAN 3x3", VaultX = 1, VaultY = 0, DoorX = -1, DoorY = -2 },
	};

	public override string TileNote( RustPlayer player )
	{
		var raiding = 0;
		foreach ( var m in _matches ) raiding += m.In.Count;
		return raiding > 0 ? $"{raiding} raiding" : "";
	}

	public override void OnLoaded()
	{
		_config = LoadConfig<RaidTrainingConfig>();
		_config.MaxPlayers = Math.Clamp( _config.MaxPlayers, 1, 20 );
		_config.MaxMinutes = Math.Clamp( _config.MaxMinutes, 1f, 120f );
		_data = LoadData<RaidTrainingData>();
		AddCommand( "raidtraining", OnCommand, "Raid a base against the clock", false, "join | leave | retry | top" );
		AddTile( new PluginTile { Label = "Raid training", Command = "/raidtraining", Icon = "construction", Category = "Play", Description = "A base, explosives and a clock" } );
		var which = new PluginMenuField { Id = "base", Label = "Base", Type = "choice", Value = _bases[0].Label, Hint = "4 C4 reach the loot of the first two, 6 the large one's" };
		foreach ( var b in _bases ) which.Options.Add( b.Label );
		ListGame( new PluginGameInfo
		{
			Title = "Raid training", Command = "raidtraining", Icon = "construction", Color = Accent, Description = "Blast your way to the loot of a base, alone or as a team: the clock stops when one of you takes it. You lose nothing, and come back where you were.",
			PlayersCreate = _config.PlayersCreate, MaxMatches = _config.MaxMatches, Fields = new List<PluginMenuField> { which },
			Pages = new List<PluginTile>
			{
				new PluginTile { Label = "Best times", Icon = "timer", Command = "/raidtraining top", Description = "And the fewest explosives, for each base" },
				new PluginTile { Label = "Stop", Icon = "stop", Command = "/raidtraining stop", Description = "The raid you are in or watch, else all of them", AdminOnly = true },
			},
		} );
		Every( 1f, Tick );
	}

	/// <summary>The raid this player is in, null: none.</summary>
	RaidMatch MatchOf( RustPlayer p )
	{
		if ( p == null ) return null;
		foreach ( var m in _matches ) if ( m.In.ContainsKey( p.SteamId ) && m.Room.Has( p ) ) return m;
		return null;
	}

	/// <summary>Who sees this raid: its players, and those who came to watch.</summary>
	List<RustPlayer> Audience( RaidMatch m )
	{
		var all = m.Room.Players;
		foreach ( var p in m.Room.Watchers ) if ( !all.Contains( p ) ) all.Add( p );
		return all;
	}

	string Span( float seconds )
	{
		var hundredths = (int)(seconds * 100f);
		return $"{hundredths / 6000}:{hundredths / 100 % 60:00}.{hundredths % 100:00}";
	}

	float Clock( RaidMatch m ) => (float)(RealTime.NowDouble - m.GoAt);
	string Short( string name ) => (name.Length > 16 ? name.Substring( 0, 16 ) : name).Replace( "|", " " );

	// ------------------------------------------------------------------ the Games window

	public override List<PluginMatch> Matches( RustPlayer player )
	{
		var list = new List<PluginMatch>();
		foreach ( var m in _matches )
			list.Add( new PluginMatch { Id = m.Id, Mode = $"{m.Base.Label} base", Place = MapCell( m.Start ), State = m.State == "raid" ? "raiding" : m.State == "ready" ? "about to start" : "between two raids", Players = m.In.Count, MaxPlayers = _config.MaxPlayers,
				Closed = m.State == "raid", Private = m.Private, Inside = MatchOf( player ) == m, Room = m.Room } );
		return list;
	}

	public override void OnMatchCreate( RustPlayer player, Dictionary<string, string> options, bool isPrivate )
	{
		var why = Refusal( player );
		if ( why != "" ) { Reply( player, why ); return; }
		if ( TooSoon( player ) ) return;
		_lastId++;
		var m = new RaidMatch { Id = _lastId.ToString(), Private = isPrivate, Base = _bases[0], Leader = player.SteamId };
		foreach ( var b in _bases ) if ( b.Label == options["base"] ) m.Base = b;
		if ( !Build( m ) ) { Reply( player, "No flat ground was found for the base. Try again." ); return; }
		_matches.Add( m );
		Join( player, m );
		if ( m.In.Count == 0 ) { Close( m ); return; }
		Ready( m );
		Invite( player, m );
	}

	public override void OnMatchJoin( RustPlayer player, PluginMatch match )
	{
		foreach ( var m in _matches ) if ( m.Id == match.Id && m.State != "raid" ) { Join( player, m ); return; }
	}

	public override void OnMatchLeave( RustPlayer player )
	{
		var m = MatchOf( player );
		if ( m == null ) { Reply( player, "You are not raiding." ); return; }
		Leave( m, player );
		Reply( player, "Back with your things." );
	}

	/// <summary>Everyone, once a minute at most; the game asks a leader's team each time.</summary>
	void Invite( RustPlayer by, RaidMatch m )
	{
		if ( m.Private || RealTime.Now - _saidAt < 60f ) return;
		_saidAt = RealTime.Now;
		var text = $"<b>{by.DisplayName}</b> raids a {m.Base.Label.ToLower()} base, for training.";
		foreach ( var p in Players )
			if ( p != by && !p.IsDead && Playing( p ) == "" && RoomOf( p ) == null )
				Notify( p, new PluginNotice { Id = "invite", Title = "Raid training", Text = text, Icon = "construction", Color = Accent, Seconds = Math.Clamp( _config.ReadySeconds - 2f, 5f, 20f ), Accept = $"/games join raidtraining {m.Id}", AcceptText = "Join", RefuseText = "Not now" } );
	}

	// ------------------------------------------------------------------ commands

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "join" ) PlayGame( p );
		else if ( what == "leave" ) OnMatchLeave( p );
		else if ( what == "retry" ) Retry( p, cmd.Arg( 1 ) );
		else if ( what == "top" ) Top( p, cmd.Arg( 1 ) );
		else if ( what == "stop" && IsAdmin( p ) )
		{
			var stopped = 0;
			foreach ( var m in _matches.ToList() )
			{
				if ( RoomOf( p ) != null && RoomOf( p ) != m.Room ) continue;
				m.Room.NotifyAll( new PluginNotice { Id = "raid", Style = "banner", Place = "top", Title = "An admin stopped the raid", Icon = "construction", Color = "#ff5040", Seconds = 5f } );
				Finish( m );
				stopped++;
			}
			Reply( p, stopped == 0 ? "No raid now." : stopped == 1 ? "1 raid stopped." : $"{stopped} raids stopped." );
		}
		else ShowGames( p );
	}

	/// <summary>The base of a number clicked (from 1), null: none.</summary>
	RaidBase BaseOf( string number )
	{
		int n = 0;
		if ( !int.TryParse( number, out n ) || n < 1 || n > _bases.Count ) return null;
		return _bases[n - 1];
	}

	/// <summary>The button of the moment: start now, or a new base, the same or another one. Once the clock runs, only the leader's works.</summary>
	void Retry( RustPlayer p, string number )
	{
		var m = MatchOf( p );
		if ( m == null ) { ShowGames( p ); return; }
		if ( m.State != "over" && m.Leader != p.SteamId ) { Reply( p, $"{m.In[m.Leader].P.DisplayName} opened this raid, and starts it." ); return; }
		if ( m.State == "ready" )
		{
			m.Until = Math.Min( m.Until, RealTime.Now + 3f );
			ShowWait( m );
			return;
		}
		if ( TooSoon( p ) ) return;
		var old = m.Base;
		if ( BaseOf( number ) != null ) m.Base = BaseOf( number );
		if ( Build( m ) ) { Ready( m ); return; }
		m.Base = old;
		Reply( p, "No flat ground was found for the base. Try again." );
	}

	bool TooSoon( RustPlayer p )
	{
		var left = _builtAt.ContainsKey( p.SteamId ) ? _builtAt[p.SteamId] + 15f - RealTime.Now : 0f;
		if ( left > 0f ) { Reply( p, $"The next base can be built in {Math.Ceiling( left )} s." ); return true; }
		_builtAt[p.SteamId] = RealTime.Now;
		return false;
	}

	void Top( RustPlayer p, string number )
	{
		var shown = BaseOf( number );
		if ( shown == null ) shown = MatchOf( p ) != null ? MatchOf( p ).Base : _bases[0];
		var all = _data.Best.ContainsKey( shown.Prefab ) ? _data.Best[shown.Prefab] : new List<RaidBest>();
		var menu = new PluginMenu { Title = "Raid training", Icon = "timer", Color = Accent, Text = all.Count == 0 ? "Nobody has reached the loot of this base yet." : "The best of each team. Private raids do not count." };
		for ( var i = 0; i < _bases.Count; i++ ) menu.Tabs.Add( new PluginMenuButton { Label = _bases[i].Label, Icon = "home", Command = $"/raidtraining top {i + 1}", Selected = _bases[i] == shown } );
		AddRanks( menu, p, all, false );
		AddRanks( menu, p, all, true );
		menu.Buttons.Add( new PluginMenuButton { Label = "Back", Icon = "arrow_back", Bottom = true, Command = "/raidtraining" } );
		ShowMenu( p, menu );
	}

	void AddRanks( PluginMenu menu, RustPlayer p, List<RaidBest> all, bool fewest )
	{
		var rank = 0;
		foreach ( var r in Ranked( all, fewest, 10 ) )
		{
			rank++;
			menu.Buttons.Add( new PluginMenuButton { Group = fewest ? "Fewest explosives" : "Best times", Label = $"{rank}. {r.Names}", Description = fewest ? Span( r.FewestSeconds ) : r.Explosives == 1 ? "1 explosive" : $"{r.Explosives} explosives", Note = fewest ? r.Fewest.ToString() : Span( r.Seconds ),
				Icon = rank == 1 ? "emoji_events" : fewest ? "local_fire_department" : "timer", Color = rank == 1 ? Gold : "", Selected = r.Key.Contains( p.SteamId ) } );
		}
	}

	/// <summary>By time, or by explosives; the other one decides between equals.</summary>
	bool Ahead( RaidBest a, RaidBest b, bool fewest )
	{
		if ( fewest ) return a.Fewest < b.Fewest || (a.Fewest == b.Fewest && a.FewestSeconds < b.FewestSeconds);
		return a.Seconds < b.Seconds || (a.Seconds == b.Seconds && a.Explosives < b.Explosives);
	}

	List<RaidBest> Ranked( List<RaidBest> all, bool fewest, int most )
	{
		var ranked = new List<RaidBest>();
		var left = new List<RaidBest>( all );
		while ( ranked.Count < most && left.Count > 0 )
		{
			var best = left[0];
			foreach ( var r in left ) if ( Ahead( r, best, fewest ) ) best = r;
			left.Remove( best );
			ranked.Add( best );
		}
		return ranked;
	}

	// ------------------------------------------------------------------ the base

	/// <summary>A new room with an untouched base; whoever plays or watches moves there, and the old room goes with all that was blown up in
	/// it. False: nothing changed.</summary>
	bool Build( RaidMatch m )
	{
		RaidSite site = null;
		if ( _data.Sites.ContainsKey( m.Base.Prefab ) ) site = _data.Sites[m.Base.Prefab];
		var known = site != null;
		PluginRoom room = null;
		GameObject built = null;
		for ( var i = 0; i < 30 && built == null; i++ )
		{
			if ( room == null ) room = CreateRoom( $"Raid training {m.Id}" );
			if ( room == null ) return false;
			if ( site == null )
			{
				var ground = room.FreeSpot( RustGameManager.FindSpawnPosition( Scene ), 250f );
				if ( ground == null ) continue;
				site = new RaidSite { Position = ground.Value, Yaw = Game.Random.Int( 0, 3 ) * 90f };
			}
			built = room.SpawnBase( m.Base.Prefab, site.Position, site.Yaw );
			if ( built != null && !known )
			{
				// the base may have turned to its lowest doorstep: 12 m in front of the entrance it has
				var door = built.WorldTransform.PointToWorld( BuildGrid.ToLocal( m.Base.DoorX, 1, m.Base.DoorY ) );
				var start = room.FreeSpot( door + built.WorldRotation.Backward * 12f * 39.37f, 3f );
				if ( start != null ) site.Start = start.Value;
				else
				{
					room.Close();   // its doors and furniture too
					room = null;
					built = null;
				}
			}
			if ( built != null ) continue;
			site = null;   // also when the map changed where it used to stand
			known = false;
		}
		if ( built == null )
		{
			if ( room != null ) room.Close();
			return false;
		}
		if ( !known )
		{
			_data.Sites[m.Base.Prefab] = site;
			SaveData( _data );
		}

		room.SetHour( 11f, true );
		room.SetGrass( false );
		var field = room.AddZone( "field", site.Position, 45f, 150f );
		field.Wall = Accent;
		field.WallStyle = "grid";
		field.WallDistance = 20f;
		field.Solid = "both";
		field.NoRadiation = true;
		room.WatchFly = field;
		m.Side = room.AddTeam( "Raiders", Accent );
		m.Built = built;
		m.Start = site.Start;
		m.Loot = room.SpawnProp( "models/legacy/weaponlootbox/weaponlootbox.vmdl", built.WorldTransform.PointToWorld( Vault( m.Base ) ), built.WorldRotation.Yaw() );
		SetPropUse( m.Loot, "Take the loot" );
		SetLight( m.Loot, Gold, 5f );

		var old = m.Room;
		m.Room = room;
		if ( old == null ) return true;
		var watchers = old.Watchers;
		foreach ( var f in new List<RaidRaider>( m.In.Values ) )
		{
			watchers.Remove( f.P );
			if ( room.Add( f.P, aside: true ) ) m.Side.Add( f.P );
			else TakeOut( m, f.P );   // the old room sends them back as it closes
		}
		foreach ( var p in watchers ) room.Watch( p );
		old.Close();
		return true;
	}

	/// <summary>The floor of the loot room, in its middle: the furniture is along the walls.</summary>
	Vector3 Vault( RaidBase b ) => BuildGrid.ToLocal( 2 * b.VaultX, 1, 2 * b.VaultY );

	/// <summary>Judged by the host: the E key alone reaches through a wall.</summary>
	bool InVault( RaidMatch m, RustPlayer p )
	{
		var away = m.Built.WorldTransform.PointToLocal( p.WorldPosition ) - Vault( m.Base );
		return Math.Abs( away.x ) < BuildGrid.Half && Math.Abs( away.y ) < BuildGrid.Half && away.z > -40f && away.z < BuildGrid.Level * 0.8f;
	}

	// ------------------------------------------------------------------ the raid

	Vector3 Spot( RaidMatch m )
	{
		var spot = m.Room.FreeSpot( m.Start, 3f );
		return (spot == null ? m.Start : spot.Value) + Vector3.Up * 10f;
	}

	/// <summary>Empty hands, in front of the base.</summary>
	void Place( RaidMatch m, RaidRaider f )
	{
		f.Given.Clear();
		f.Kept = null;
		f.P.Inventory.Clear();
		f.P.Health = f.P.MaxHealth;
		f.P.Teleport( Spot( m ) );
		LookAt( f.P, m.Loot.WorldPosition + Vector3.Up * 40f );
		SetMarker( f.P, "loot", m.Loot.WorldPosition + Vector3.Up * 50f, "Loot", "inventory_2", Gold );
	}

	void Ready( RaidMatch m )
	{
		m.State = "ready";
		m.Until = RealTime.Now + (Players.Count() == m.In.Count ? 6f : _config.ReadySeconds);   // 6: nobody else to wait for
		foreach ( var f in m.In.Values )
		{
			CloseMenu( f.P );
			Place( m, f );
		}
		ShowWait( m );
	}

	/// <summary>The countdown, to the raid or to the way home, and the button of the moment.</summary>
	void ShowWait( RaidMatch m )
	{
		var ready = m.State == "ready";
		foreach ( var p in Audience( m ) )
		{
			Show( p, new PluginHudBlock { X = 50, Y = 9, Look = "pill", Icon = "construction", IconSize = 20, Row = true, Color = Accent, Text = ready ? $"{m.Base.Label} base, raid in " + "<b>{time}</b>" : "Back home in <b>{time}</b>", Countdown = Math.Max( 1f, m.Until - RealTime.Now ) } );
			if ( !m.In.ContainsKey( p.SteamId ) ) continue;
			if ( ready && m.Leader != p.SteamId ) RemoveButton( p, "again" );
			else SetButton( p, "again", ready ? "Start now" : "Raid again", "/raidtraining retry", 4 );
		}
	}

	void Show( RustPlayer p, PluginHudBlock block )
	{
		if ( !_shown.Contains( p.SteamId ) ) _shown.Add( p.SteamId );
		SetHud( p, "raid", block );
	}

	void Go( RaidMatch m )
	{
		m.State = "raid";
		m.Used.Clear();
		m.Until = RealTime.Now + _config.MaxMinutes * 60f;
		var ids = new List<string>( m.In.Keys );
		ids.Sort();
		m.Key = string.Join( ",", ids );
		var names = new List<string>();
		foreach ( var f in m.In.Values )
		{
			names.Add( Short( f.P.DisplayName ) );
			Place( m, f );   // whoever walked up to the door starts with the others
			foreach ( var item in _config.Explosives )
			{
				Give( f.P, item.Item, item.Amount );
				f.Given[item.Item] = CountItem( f.P, item.Item );
			}
			HoldSlot( f.P, 1 );
			if ( m.Leader == f.P.SteamId ) SetButton( f.P, "again", "Start again", "/raidtraining retry", 4 );
			else RemoveButton( f.P, "again" );
		}
		m.Names = string.Join( ", ", names );
		m.GoAt = RealTime.NowDouble;
		m.Room.NotifyAll( new PluginNotice { Id = "raid", Style = "banner", Place = "top", Title = "GO", Text = "Blast your way to the loot", Icon = "construction", Color = "#5be16b", Seconds = 3f, Sound = "plugin_whistle" } );
		ShowCards( m );
	}

	/// <summary>Item → how many were used so far: what each one got less what they still carry.</summary>
	Dictionary<string, int> Used( RaidMatch m )
	{
		var used = new Dictionary<string, int>();
		foreach ( var item in m.Used.Keys ) used[item] = m.Used[item];
		foreach ( var f in m.In.Values ) AddUsed( used, f );
		return used;
	}

	void AddUsed( Dictionary<string, int> used, RaidRaider f )
	{
		foreach ( var item in new List<string>( f.Given.Keys ) )
			used[item] = (used.ContainsKey( item ) ? used[item] : 0) + Math.Max( 0, f.Given[item] - CountItem( f.P, item ) );
	}

	int Total( Dictionary<string, int> used )
	{
		var total = 0;
		foreach ( var n in used.Values ) total += n;
		return total;
	}

	/// <summary>"4 x C4, 2 x F1 Grenade".</summary>
	string Listed( Dictionary<string, int> used )
	{
		var text = "";
		foreach ( var item in new List<string>( used.Keys ) )
			if ( used[item] > 0 ) text += (text == "" ? "" : ", ") + $"{used[item]} x {(item == C4 ? "C4" : item)}";
		return text == "" ? "None" : text;
	}

	/// <summary>Sent each second: the HUD only counts down by itself.</summary>
	void ShowCards( RaidMatch m )
	{
		var first = _data.Best.ContainsKey( m.Base.Prefab ) ? Ranked( _data.Best[m.Base.Prefab], false, 1 ) : new List<RaidBest>();
		var seconds = (int)Clock( m );
		var rows = new List<string> { $"Explosives used|{Total( Used( m ) )}", $"Time to beat|{(first.Count == 0 ? "-" : Span( first[0].Seconds ))}" };
		foreach ( var p in Audience( m ) )
			Show( p, new PluginHudBlock { X = 100, Y = 50, Look = "card", Color = Accent, Text = $"<b>{m.Base.Label} base</b>  {seconds / 60}:{seconds % 60:00}", Rows = rows } );
	}

	/// <summary>The loot is taken, or the time is up (nobody).</summary>
	void End( RaidMatch m, RustPlayer winner )
	{
		var time = Clock( m );
		var used = Used( m );
		m.State = "over";
		m.Until = RealTime.Now + IdleSeconds;
		m.Won = winner != null;
		m.Result = Span( time );
		m.ResultUsed = Listed( used );
		m.ResultNote = m.Won ? "A private raid has no ranking." : "The loot was not reached.";
		if ( m.Won && !m.Private ) Rank( m, time, Total( used ) );
		ShowWait( m );
		m.Room.NotifyAll( new PluginNotice { Id = "raid", Style = "banner", Place = "top", Title = m.Won ? $"Loot taken in {m.Result}" : "Time is up", Text = m.Won ? $"{winner.DisplayName} has it" : "", Icon = m.Won ? "emoji_events" : "timer", Color = m.Won ? Gold : "#ff5040", Seconds = 6f, Sound = m.Won ? "plugin_win" : "plugin_lose" } );
		foreach ( var f in m.In.Values )
		{
			RemoveMarker( f.P, "loot" );
			Result( m, f.P );
		}
	}

	void Rank( RaidMatch m, float time, int explosives )
	{
		if ( !_data.Best.ContainsKey( m.Base.Prefab ) ) _data.Best[m.Base.Prefab] = new List<RaidBest>();
		var all = _data.Best[m.Base.Prefab];
		var first = Ranked( all, false, 1 );
		RaidBest own = null;
		foreach ( var r in all ) if ( r.Key == m.Key ) own = r;
		var run = new RaidBest { Key = m.Key, Names = m.Names, Seconds = time, Explosives = explosives, Fewest = explosives, FewestSeconds = time };
		var record = first.Count == 0 || Ahead( run, first[0], false );
		var faster = own == null || Ahead( run, own, false );
		var fewer = own == null || Ahead( run, own, true );
		m.ResultNote = record ? "The best time of this base." : faster ? "Your best time on this base." : fewer ? "Your fewest explosives on this base." : $"Your best time here: {Span( own.Seconds )}.";
		if ( own == null ) all.Add( run );
		else
		{
			own.Names = m.Names;
			if ( faster ) { own.Seconds = time; own.Explosives = explosives; }
			if ( fewer ) { own.Fewest = explosives; own.FewestSeconds = time; }
		}
		if ( faster || fewer ) SaveData( _data );
		if ( record && first.Count > 0 ) Broadcast( $"<color={Gold}><b>{m.Names}</b></color> raided the {m.Base.Label.ToLower()} training base in {Span( time )}: the new best time." );
	}

	void Result( RaidMatch m, RustPlayer p )
	{
		var menu = new PluginMenu { Title = m.Won ? "Loot taken" : "Time is up", Icon = m.Won ? "emoji_events" : "timer", Color = m.Won ? Gold : Accent, Text = m.ResultNote };
		menu.Stats.Add( new PluginMenuStat { Label = "Time", Value = m.Result, Icon = "timer", Color = Gold } );
		menu.Stats.Add( new PluginMenuStat { Label = "Explosives", Value = m.ResultUsed, Icon = "local_fire_department", Color = Accent } );
		for ( var i = 0; i < _bases.Count; i++ )
			menu.Buttons.Add( new PluginMenuButton { Group = "Raid again", Label = $"{_bases[i].Label} base", Icon = _bases[i] == m.Base ? "restart_alt" : "home", Selected = _bases[i] == m.Base, Command = $"/raidtraining retry {i + 1}" } );
		menu.Buttons.Add( new PluginMenuButton { Label = "Best times", Icon = "timer", Bottom = true, Command = "/raidtraining top" } );
		menu.Buttons.Add( new PluginMenuButton { Label = "Leave", Icon = "logout", Bottom = true, Command = "/raidtraining leave" } );
		ShowMenu( p, menu );
	}

	/// <summary>Every second.</summary>
	void Tick()
	{
		foreach ( var m in _matches.ToList() )
		{
			foreach ( var f in new List<RaidRaider>( m.In.Values ) )
				if ( !m.Room.Has( f.P ) ) TakeOut( m, f.P );   // taken out of the room by something else
			if ( m.In.Count == 0 ) { Close( m ); continue; }
			var left = m.Until - RealTime.Now;
			if ( m.State == "raid" )
			{
				if ( left <= 0f ) End( m, null );
				else ShowCards( m );
			}
			else if ( m.State == "over" ) { if ( left <= 0f ) Finish( m ); }
			else if ( left <= 0f ) Go( m );
			else if ( left <= 3f ) m.Room.NotifyAll( new PluginNotice { Id = "raid", Style = "banner", Place = "top", Title = $"{Math.Ceiling( left ):0}", Icon = "construction", Color = Gold, Seconds = 1.5f, Sound = "plugin_coin" } );
		}
		// who stopped watching
		foreach ( var p in Players )
		{
			if ( !_shown.Contains( p.SteamId ) || RoomOf( p ) != null ) continue;
			_shown.Remove( p.SteamId );
			RemoveHud( p, "raid" );
		}
	}

	// ------------------------------------------------------------------ in and out

	/// <summary>Why this player cannot come in now; "" when they can.</summary>
	string Refusal( RustPlayer p )
	{
		var why = CannotPlay( p );
		if ( why != "" ) return why;
		var blocked = CallPlugin( "RaidBlock", "blocked", p.SteamId );
		return blocked == null || blocked == "" || blocked == "0" ? "" : "Not during a raid.";
	}

	void Join( RustPlayer p, RaidMatch m )
	{
		var why = Refusal( p );
		if ( why != "" ) { Reply( p, why ); return; }
		if ( !m.Room.Add( p, aside: true ) ) { Reply( p, "You cannot play now." ); return; }   // the game keeps their things and gives them back
		CloseMenu( p );
		m.In[p.SteamId] = new RaidRaider { P = p };
		m.Side.Add( p );
		Place( m, m.In[p.SteamId] );
		ShowWait( m );
	}

	/// <summary>No more part of the raid: their HUD goes, and the next one leads.</summary>
	void TakeOut( RaidMatch m, RustPlayer p )
	{
		m.In.Remove( p.SteamId );
		_shown.Remove( p.SteamId );
		RemoveHud( p, "raid" );
		RemoveMarker( p, "loot" );
		RemoveButton( p, "again" );
		CloseMenu( p );
		if ( m.Leader != p.SteamId || m.In.Count == 0 ) return;
		foreach ( var id in m.In.Keys ) { m.Leader = id; break; }
		if ( m.State != "raid" ) ShowWait( m );
		else SetButton( m.In[m.Leader].P, "again", "Start again", "/raidtraining retry", 4 );
	}

	/// <summary>Out of the room, which puts them back where they were, with their own things.</summary>
	void Leave( RaidMatch m, RustPlayer p )
	{
		if ( m.State == "raid" ) AddUsed( m.Used, m.In[p.SteamId] );
		TakeOut( m, p );
		m.Room.Remove( p );
		if ( m.In.Count == 0 ) Close( m );
	}

	void Finish( RaidMatch m )
	{
		foreach ( var f in new List<RaidRaider>( m.In.Values ) )
		{
			TakeOut( m, f.P );
			m.Room.Remove( f.P );
		}
		Close( m );
	}

	/// <summary>The base goes with the room; who was watching goes back where they were.</summary>
	void Close( RaidMatch m )
	{
		_matches.Remove( m );
		m.Room.Close();
	}

	// ------------------------------------------------------------------ hooks

	public override void OnPropUse( RustPlayer player, GameObject prop )
	{
		var m = MatchOf( player );
		if ( m == null || prop != m.Loot || m.State != "raid" ) return;
		if ( InVault( m, player ) ) End( m, player );
		else Reply( player, "Get into the loot room first." );
	}

	public override void OnPlayerDisconnected( RustPlayer player )
	{
		var m = MatchOf( player );
		if ( m != null ) Leave( m, player );
	}

	/// <summary>No /home or /tpa out of the game.</summary>
	public override string CanRunCommand( RustPlayer player, string command, string[] args ) =>
		MatchOf( player ) != null && command != "raidtraining" && !IsAdmin( player ) ? "Leave the game first: /raidtraining leave" : null;

	/// <summary>Raiders only hurt themselves, and only while the clock runs.</summary>
	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		var m = MatchOf( victim );
		if ( m == null ) return null;
		if ( m.State != "raid" ) return false;
		if ( info.Attacker == null || !info.Attacker.IsValid() ) return null;
		var attacker = info.Attacker.Components.GetInAncestorsOrSelf<RustPlayer>();
		return attacker == null || attacker == victim ? null : false;
	}

	/// <summary>Back to the start at once, the clock runs on.</summary>
	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		var m = MatchOf( player );
		if ( m == null ) return;
		m.In[player.SteamId].Kept = SaveInventory( player );
		Respawn( player );
		Notify( player, new PluginNotice { Title = "You died", Text = "Back to the start: the clock runs on", Icon = "favorite", Color = "#ff5040", Seconds = 4f } );
	}

	public override Vector3? OnPlayerRespawn( RustPlayer player )
	{
		var m = MatchOf( player );
		if ( m == null ) return null;
		return Spot( m );
	}

	public override void OnPlayerRespawned( RustPlayer player )
	{
		var m = MatchOf( player );
		if ( m == null ) return;
		var f = m.In[player.SteamId];
		if ( f.Kept != null ) RestoreInventory( player, f.Kept );
		else player.Inventory.Clear();
		f.Kept = null;
	}

	/// <summary>No key and no code: only explosives open them.</summary>
	public override bool? CanUseDoor( RustPlayer player, GameObject door )
	{
		if ( MatchOf( player ) == null ) return null;
		Notify( player, "Locked: blow it up" );
		return false;
	}

	// what was given stays in the game, and a box of the base would hide what was not used
	public override bool? CanLoot( RustPlayer player, GameObject container ) => MatchOf( player ) != null ? false : null;
	public override bool? CanDropDeathBag( RustPlayer player ) => MatchOf( player ) != null ? false : null;
	public override bool? CanDropItem( RustPlayer player, ItemDefinition item ) => MatchOf( player ) != null ? false : null;
	public override bool? CanCraft( RustPlayer player, ItemDefinition item, int amount ) => MatchOf( player ) != null ? false : null;
}
