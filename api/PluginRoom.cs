namespace RustLegacy;

/// <summary>
/// A room of a plugin (<see cref="RustPlugin.CreateRoom"/>), host only: its players and what is created there exist only for it, even in the
/// same place as survival or as another room. Only the terrain, the Legacy buildings, the rocks and the water are in all of them. What comes
/// from a player of the room (corpse, bag, arrow, C4) is in it too; <see cref="Close"/> destroys it, nothing goes into the world's
/// save, except for a room of <see cref="RustPlugin.OpenSavedRoom"/>.
/// </summary>
public sealed class PluginRoom
{
	[SkipHotload]
	static readonly Dictionary<int, PluginRoom> Open = new();

	/// <summary>The room an object is in, null on the island or outside any plugin room.</summary>
	internal static PluginRoom At( GameObject go ) => Rooms.Of( go ) is > 0 and { } id ? Open.GetValueOrDefault( id ) : null;

	internal static PluginRoom Find( int id ) => Open.GetValueOrDefault( id ) is { IsOpen: true } room ? room : null;

	internal static RustPlugin PluginOf( int room ) => Open.GetValueOrDefault( room )?.Plugin;

	/// <param name="savedAs">"Plugin/name" (<see cref="OpenSaved"/>), null: never saved.</param>
	internal static PluginRoom Create( RustPlugin plugin, string title, string savedAs = null, bool keep = false, bool lives = false )
	{
		if ( plugin.Scene is null || !Networking.IsHost ) return null;
		var id = Rooms.In( plugin.Scene ).Create();
		if ( id == 0 ) { Log.Warning( $"[{plugin.Name}] CreateRoom: {RoomTags.Max} rooms are open already" ); return null; }
		Rooms.In( plugin.Scene ).SetTitle( id, title ?? "" );
		return Open[id] = new PluginRoom { Id = id, Plugin = plugin, Title = title, SavedAs = savedAs, Keep = keep, Lives = lives };
	}

	internal static void Forget()
	{
		Open.Clear();
		Names.Clear();
		SceneEnds = false;
	}


	/// <summary>Its number, from 1 to 999; a freed number is used again.</summary>
	public int Id { get; private init; }
	internal RustPlugin Plugin { get; private init; }
	/// <summary>Its name, which admins also see in Admin > Players.</summary>
	public string Title
	{
		get => _title;
		set { _title = value ?? ""; if ( IsOpen ) Rooms.In( Plugin.Scene ).SetTitle( Id, _title ); }   // its number may be another room's by now
	}
	string _title = "";
	public bool IsOpen => Open.GetValueOrDefault( Id ) == this && Rooms.In( Plugin.Scene )?.IsOpen( Id ) == true;
	Rooms.Birth Here => Rooms.BornIn( IsOpen ? Id : 0 );

	List<RustPlayer> Everyone => !IsOpen ? new() : Plugin.Scene.GetAllComponents<RustPlayer>().Where( p => Rooms.Of( p.GameObject ) == Id ).ToList();
	/// <summary>Those who play in it: the dead and the eliminated who watch are among them, not those who came to watch nor passing admins.</summary>
	public List<RustPlayer> Players => Everyone.Where( p => !p.RoomGuest ).ToList();
	/// <summary>Il y joue (<see cref="Players"/>).</summary>
	public bool Has( RustPlayer player ) => IsHere( player ) && !player.RoomGuest;
	bool IsHere( RustPlayer player ) => IsOpen && player.IsValid() && Rooms.Of( player.GameObject ) == Id;

	/// <summary>Lets a player in, where they are: call it before teleporting them, this is where <see cref="Remove"/> will bring them back.
	/// <c>false</c>, nothing changes: they are dead, in another plugin's room, in another room when one of the two is a second island, in a car or flying, or the room is closed. A spectator
	/// (<see cref="Watch"/>) starts playing.
	/// <para><paramref name="aside"/>: a mini-game with its own gear. What they carry is put aside (crafts refunded), their health and their
	/// hunger too; they come in empty-handed, in full health, and the mini-game is announced (<see cref="RustPlugin.SetPlaying"/>). They get everything back
	/// on the way out, whatever the way: death, disconnection, plugin removed, server crash. Nothing they carried in the room leaves it.</para></summary>
	public bool Add( RustPlayer player, bool aside = false )
	{
		if ( !Enter( player, guest: false, aside ) ) return false;
		if ( aside && !Lives ) player.PluginGame = Plugin.Name;
		return true;
	}

	bool Enter( RustPlayer player, bool guest, bool aside = false )
	{
		if ( !IsOpen || !player.IsValid() || player.IsDead || player.LeavingSpot is not null || player.Seated || player.DrivingVehicle.IsValid() ) return false;
		if ( player.IsFlying && !player.Watching ) return false;
		if ( At( player.GameObject ) is { } other && other != this && (other.Plugin != Plugin || other.Lives || Lives) ) return false;   // one life aside at a time
		var rejoins = SavedAs is not null && player.RoomToRejoin == SavedAs;
		var life = Lives && !guest && player.Aside is null;
		var again = aside && player.Aside is not null && !Has( player );   // from another match: what they had on the island is aside already
		aside = life || (aside && player.Aside is null);
		if ( aside || again ) player.Crafting.CancelAll( refund: true );   // before they go: what does not fit stays where they were
		player.StopWatching();
		if ( !Has( player ) ) Rooms.Enter( player, Id, guest );
		if ( !IsHere( player ) ) return false;   // a plugin told of their closed box closed the room
		if ( aside ) player.PutAside( life );
		else if ( again ) player.EmptyForGame();
		if ( life ) Live( player, rejoins );
		return true;
	}
	/// <summary>Takes them out: they are on the island again, where they were before <see cref="Add"/> (as near as possible if the spot was blocked). Their
	/// inventory does not change. A dead player will respawn on the island.</summary>
	public void Remove( RustPlayer player )
	{
		if ( IsHere( player ) ) Rooms.Return( player );
	}
	/// <summary>Closes the room: its players leave as with <see cref="Remove"/>, what was created there is destroyed, once saved for a room of
	/// <see cref="RustPlugin.OpenSavedRoom"/>.</summary>
	public void Close()
	{
		_closing = true;
		if ( Lives && !SceneEnds ) foreach ( var player in Players ) Rooms.Return( player );   // their lives are in the save below
		Store();
		if ( IsOpen ) Rooms.In( Plugin.Scene ).Close( Id );
		if ( Open.GetValueOrDefault( Id ) == this ) Open.Remove( Id );
	}

	// ------------------------------------------------------------------ building and saving

	/// <summary>Players build and place objects in it, by the island's rules, even in the map's no-build zones. <c>false</c>: only
	/// charges can be placed. Nothing decays there; its bases count neither for bots, nor in raid alerts, nor in the Hall of Fame.</summary>
	public bool Building { get; set; }

	/// <summary>A ready-made base of the admin menu ("SOLO 2x1", "DUO 2x2", "CLAN 3x3"), in metal or wood, owned by the player
	/// <paramref name="owner"/> (SteamID); null if the ground does not suit, the console says why.</summary>
	public GameObject SpawnBase( string name, Vector3 position, float yaw = 0f, bool metal = true, string owner = "" )
	{
		if ( !IsOpen ) return null;
		if ( BasePrefabs.Find( name ) is not { } prefab ) { Log.Warning( $"[{Plugin.Name}] no base called '{name}': {string.Join( ", ", BasePrefabs.All.Select( b => b.Name ) )}" ); return null; }
		using var _ = Here;
		var said = BasePrefabBuilder.Build( Plugin.Scene, prefab, position, yaw, owner, metal, out var built );
		if ( built is null ) Log.Warning( $"[{Plugin.Name}] {name}: {Lang.Plain( said )}" );
		return built?.GameObject;
	}

	internal string SavedAs { get; private init; }
	bool Keep { get; init; }
	internal bool GoesWithWipe => SavedAs is not null && !Keep;
	/// <summary>The scene is being taken down, its objects go one by one: capturing it would erase the room from its save.</summary>
	internal static bool SceneEnds { get; set; }

	static WorldSave SaveOf( Scene scene ) => scene?.GetAllComponents<WorldSave>().FirstOrDefault();

	/// <summary>By key, the name a plugin uses for it: the keys are in the saves and cannot change, so two names must not share one.</summary>
	[SkipHotload]
	static readonly Dictionary<string, string> Names = new();

	/// <summary>Null, said in the console: the plugin already uses another name with the same key.</summary>
	static string KeyOf( RustPlugin plugin, string name )
	{
		name = (name ?? "").ToLowerInvariant();
		var key = $"{plugin.Name}/{string.Concat( name.Select( c => char.IsAsciiLetterOrDigit( c ) || c == '-' ? c : '_' ) )}";
		if ( Names.TryAdd( key, name ) || Names[key] == name ) return key;
		Log.Warning( $"[{plugin.Name}] saved room '{name}' refused, it would share the save of '{Names[key]}': only a-z, 0-9 and - tell two names apart" );
		return null;
	}

	/// <summary>Everyone has another life there (<see cref="RustPlugin.OpenSavedRoom"/>).</summary>
	public bool Lives { get; private init; }
	/// <summary>By SteamID, those who are not in it now.</summary>
	Dictionary<string, WorldSave.PlayerData> _lives = new();
	bool _closing;

	/// <summary>Someone comes in: their life there goes on, or begins. <paramref name="rejoins"/>: they had not left by themselves.</summary>
	void Live( RustPlayer player, bool rejoins )
	{
		player.WasLivingIn( SavedAs );
		Sleeper.Find( Plugin.Scene, player.SteamId, Id )?.GameObject.Destroy();   // what it has is in their record
		_lives.Remove( player.SteamId, out var life );
		// no body stayed there: else leaving would be a way into a closed base
		if ( life is { IsDead: false, LeftAt: 0 } && !rejoins ) life.Position = OpenGround.Arrival( player, life.Position, Id );
		if ( life is { IsDead: false } ) WorldSave.Resume( player, life );
		else player.StartLife();
		if ( life is { IsDead: true, DeathReason: { } why } ) player.NotifyFor( why, 15f );
	}

	/// <summary>From <see cref="Rooms.Return"/>, before they are out; <paramref name="left"/>: they leave the server, their body sleeps there too.</summary>
	internal void KeepLife( RustPlayer player, bool left )
	{
		if ( !player.LivesInRoom || player.RoomGuest ) return;
		if ( !left ) player.WasLivingIn( _closing ? SavedAs : null );
		if ( player.IsDead || string.IsNullOrEmpty( player.SteamId ) || !WorldSave.IsWhole( player ) ) return;
		var life = _lives[player.SteamId] = WorldSave.CaptureLife( player, asleep: left );   // with the crafts under way
		if ( left ) Sleep( player.SteamId, life );
	}

	void Sleep( string steamId, WorldSave.PlayerData life )
	{
		if ( !ServerConfig.Sleepers || life.IsDead || life.HideBody || life.LeftAt == 0 ) return;   // a hidden admin leaves no body (WorldSave.RememberPlayer)
		using var _ = Here;
		Sleeper.Spawn( Plugin.Scene, steamId, life.Name ?? "Sleeper", life );
	}

	/// <summary>Back in the saved room where they lived, if it is open.</summary>
	internal static void TakeBack( RustPlayer player )
	{
		if ( player.RoomToRejoin is { } key && player is { IsDead: false, Aside: null } ) Open.Values.FirstOrDefault( r => r.SavedAs == key && r.Lives )?.Add( player );
	}

	internal static void WipeLives()
	{
		foreach ( var room in Open.Values.Where( r => r.GoesWithWipe ) ) room._lives.Clear();
	}

	internal static PluginRoom OpenSaved( RustPlugin plugin, string name, string title, bool keep, bool lives )
	{
		if ( KeyOf( plugin, name ) is not { } key ) return null;
		if ( Open.Values.FirstOrDefault( r => r.SavedAs == key && r.IsOpen ) is { } there ) return there;
		if ( Create( plugin, title, key, keep, lives ) is not { } room ) return null;
		room._lives = SaveOf( plugin.Scene )?.SpawnRoom( key, keep, room.Id ) is { } saved ? new( saved ) : new();
		foreach ( var (id, life) in room._lives ) room.Sleep( id, life );
		foreach ( var player in plugin.Scene.GetAllComponents<RustPlayer>().ToList() ) TakeBack( player );
		return room;
	}

	internal static void DeleteSaved( RustPlugin plugin, string name )
	{
		if ( KeyOf( plugin, name ) is not { } key ) return;
		Open.Values.FirstOrDefault( r => r.SavedAs == key )?.Close();
		SaveOf( plugin.Scene )?.DeleteRoom( key );
		Names.Remove( key );
	}

	internal static void StoreAll( WorldSave save = null )
	{
		foreach ( var room in Open.Values ) room.Store( save );
	}

	/// <summary>The plugins stop.</summary>
	/// <param name="of">Those of this plugin alone; null: all.</param>
	internal static void CloseAll( RustPlugin of = null )
	{
		foreach ( var room in Open.Values.Where( r => of is null || r.Plugin == of ).ToList() )
			try { room.Close(); }
			catch ( Exception e ) { DashboardFeed.Error( $"Room {room.Id} close failed: {e.Message}" ); }
		foreach ( var key in Names.Keys.Where( k => of is null || k.StartsWith( $"{of.Name}/" ) ).ToList() ) Names.Remove( key );
	}

	/// <param name="save">The one being written; null: it will be written soon.</param>
	void Store( WorldSave save = null )
	{
		if ( SavedAs is null || SceneEnds || !IsOpen || (save ?? SaveOf( Plugin.Scene )) is not { } to ) return;
		var lives = new Dictionary<string, WorldSave.PlayerData>( _lives );
		// asleep there if the server stops now
		foreach ( var player in Players.Where( p => p.LivesInRoom && !p.IsDead && WorldSave.IsWhole( p ) ) ) lives[player.SteamId] = WorldSave.CaptureLife( player, asleep: true );
		try { to.StoreRoom( SavedAs, Keep, Id, lives ); }
		catch ( Exception e ) { DashboardFeed.Error( $"Room save failed ({SavedAs}): {e.Message}" ); }   // its last one stays, the world is saved
		if ( save is null ) to.SaveSoon();
	}

	/// <summary>Saves this room now, with the world (buildings, placed objects and their contents, cars, cut trees, sky); the world's
	/// save does it too. <c>false</c>: it is a room of <see cref="RustPlugin.CreateRoom"/>, never saved, or it is closed.</summary>
	public bool Save()
	{
		if ( SavedAs is null || !IsOpen ) return false;
		if ( SaveOf( Plugin.Scene ) is { IsLoaded: true } save ) save.SaveInBackground();
		else Store();
		return true;
	}

	// ------------------------------------------------------------------ watching

	/// <summary>Fixed points of view, after the players when cycling.</summary>
	public List<WatchCamera> Cameras { get; } = new();
	/// <summary>The zone where a spectator can also fly freely; null: they do not fly.</summary>
	public PluginZone WatchFly { get; set; }

	/// <summary>Those who watch: from the island, or eliminated (these stay in <see cref="Players"/>).</summary>
	public List<RustPlayer> Watchers => Everyone.Where( p => p.Watching ).ToList();

	/// <summary>A player watches the match: no body, no action nor item in hand, hunger stopped, their inventory does not change. Click: next
	/// player (<see cref="RustPlugin.CanWatch"/> chooses), right click: through their eyes, wheel: distance. Their voice and chat only go to the
	/// other spectators. A player of the room is always in it (a dead one gets there 2 s after dying, revived on the spot, without gear); someone
	/// from the island comes in as with <see cref="Add"/>, without playing, and leaves with E. <c>false</c>: refused, nothing changes.</summary>
	public bool Watch( RustPlayer player )
	{
		if ( IsHere( player ) && player.Watching ) return true;
		if ( !Has( player ) && !Enter( player, guest: true ) ) return false;
		if ( player.DrivingVehicle.IsValid() ) player.DrivingVehicle.Eject( player );
		player.StartWatching();
		return true;
	}
	/// <summary>Stops watching: an eliminated player plays again, where they were when they started to watch (teleport them afterwards); one from the island
	/// goes back there.</summary>
	public void Unwatch( RustPlayer player )
	{
		if ( !IsHere( player ) ) return;
		if ( player.RoomGuest && player.Watching ) Rooms.Return( player );
		else player.StopWatching();
	}

	internal WatchView ViewOf( RustPlayer watcher ) => new()
	{
		Targets = Players.Where( p => p != watcher && !p.IsDead && !p.Watching && PluginHost.CanWatch( Plugin, watcher, p ) ).Select( p => p.GameObject.Id ).OrderBy( id => id ).ToList(),
		Cameras = Cameras.ToList(),
		Fly = WatchFly.IsValid() ? WatchFly.GameObject.Id : default,
		CanLeave = watcher.RoomGuest,
	};

	// ------------------------------------------------------------------ ciel

	TimeOfDay Sky => IsOpen ? TimeOfDay.OfItsOwn( Plugin.Scene, Id ) : null;

	/// <summary>The room's time (0 to 24), frozen or not. From the first call it has its own sky, clear: cold, bots' sight at night and lightning
	/// follow it. Without a call, it has the island's.</summary>
	public void SetHour( float hour, bool frozen = false ) => Sky?.SetHour( hour, frozen );

	/// <summary>What time it is in this room, 0 to 24: the island's without a sky of its own.</summary>
	public float Hour => Rooms.StateOf<TimeOfDay>( Plugin.Scene, Id )?.Hour ?? TimeOfDay.CurrentHour;
	/// <summary>The room's weather: "clear", "rain" or "storm" (nothing without <c>rl_weather</c>). It stays until the next call;
	/// <paramref name="instant"/> at <c>false</c>: with the 2 minutes of fade.</summary>
	public void SetWeather( string weather, bool instant = true )
	{
		if ( RainRules.ParseWeather( weather ) is not { } w ) Log.Warning( $"[{Plugin.Name}] no weather called '{weather}': clear, rain or storm" );
		else if ( ServerConfig.Weather ) Sky?.SetRaining( w.Raining, instant, w.Storming, byPlugin: true );
	}
	/// <summary>The time chosen when the match was created (<c>RustPlugin.SkyFields</c>), frozen or not; without a choice (null): day, frozen.</summary>
	public void SetSky( Dictionary<string, string> options )
	{
		var (hour, frozen) = PluginGames.Sky( options );
		if ( hour is { } h ) SetHour( h, frozen );
		else ResetSky();
	}
	/// <summary>This room's own sea, in meters of the map (the island's is at 0), reached evenly in that many seconds from where it is now: a tide. Its players see
	/// it, and it counts there as the sea does on the island: contact kills (players, animals, NPCs), engines drown, nothing appears under it. Not saved: call it
	/// again after <see cref="RustPlugin.OpenSavedRoom"/>. <paramref name="lava"/>: molten lava instead of water; whoever touches it burns to death.</summary>
	public void SetSea( float meters, float seconds = 0f, bool lava = false )
	{
		if ( IsOpen && float.IsFinite( meters + seconds ) ) Rooms.In( Plugin.Scene ).SetSea( Id, meters * 39.37f, seconds, lava );
	}
	/// <summary>The island's sea again.</summary>
	public void ResetSea()
	{
		if ( IsOpen ) Rooms.In( Plugin.Scene ).SetSea( Id, null );
	}
	/// <summary>The height of the sea here now, in meters.</summary>
	public float SeaLevel => (Waters.SeaLevel( Plugin.Scene, Id ) ?? 0f) / 39.37f;
	/// <summary>Grass on the ground for everyone in the room (<c>true</c>, at least at Legacy's distance) or none (<c>false</c>), whatever
	/// their option and <c>rl_grass</c>; null: their option.</summary>
	public void SetGrass( bool? grass )
	{
		if ( IsOpen ) Rooms.In( Plugin.Scene ).SetGrass( Id, grass );
	}
	/// <summary>This room's own map, in place of the island's, for its players: the map key, the death screen and the minimap. <paramref name="picture"/>: a square picture
	/// from above, of the addon or at an https address (the Images of the guide); its top is the world's -X, its right +Y. <paramref name="center"/>: what is in its middle.
	/// <paramref name="meters"/>: one side of it on the ground. <paramref name="places"/>: names written on it. Not saved: call it again after
	/// <see cref="RustPlugin.OpenSavedRoom"/>.</summary>
	public void SetMap( string picture, Vector3 center, float meters, Dictionary<string, Vector3> places = null )
	{
		if ( RichChat.SafeImagePath( picture ) is null ) { Log.Warning( $"[{Plugin.Name}] SetMap: '{picture}' is not a picture of an addon (small letters, .png or .jpg) nor of an allowed site" ); return; }
		var half = meters * 39.37f / 2f;
		if ( !(half is >= RoomMap.MinHalf and <= RoomMap.MaxHalf && float.IsFinite( center.x + center.y )) ) { Log.Warning( $"[{Plugin.Name}] SetMap: {meters} m, 10 to 20000" ); return; }
		if ( IsOpen ) Rooms.In( Plugin.Scene ).SetMap( Id, new RoomMap { Picture = picture, X = center.x, Y = center.y, Half = half, Places = places ?? new() } );
	}
	/// <summary>The island's map again.</summary>
	public void ResetMap()
	{
		if ( IsOpen ) Rooms.In( Plugin.Scene ).SetMap( Id, null );
	}
	/// <summary>How far voices carry in this room, in meters, 0 to 200, fading evenly; 0: no voice chat, null: the server's
	/// <c>rl_voice_distance</c>. Who watches hears the other watchers wherever they are, unless it is 0.</summary>
	public void SetVoiceDistance( float? meters )
	{
		if ( IsOpen && (meters is not { } m || float.IsFinite( m )) ) Rooms.In( Plugin.Scene ).SetVoice( Id, meters );
	}
	/// <summary>Nothing its players carry wears out.</summary>
	public bool NoWear { get; set; }
	/// <summary>Reloading and shooting an arrow take nothing from the inventory; it must hold at least one of that ammo, and a weapon cannot be
	/// unloaded.</summary>
	public bool EndlessAmmo { get; set; }
	/// <summary>The island's sky again.</summary>
	public void ResetSky()
	{
		if ( IsOpen ) Rooms.StateOf<TimeOfDay>( Plugin.Scene, Id )?.GameObject.Destroy();
	}

	// ------------------------------------------------------------------ teams

	readonly List<PluginTeam> _teams = new();
	public IReadOnlyList<PluginTeam> Teams => _teams;
	/// <summary>A team of this match (<see cref="PluginTeam"/>), color "#rrggbb".</summary>
	public PluginTeam AddTeam( string name, string color, bool friendlyFire = false )
	{
		var team = new PluginTeam { Id = ++PluginTeam.Last, Room = this, Name = name ?? "", Color = HudLook.Hex( color ), FriendlyFire = friendlyFire };
		_teams.Add( team );
		return team;
	}
	public PluginTeam TeamOf( RustPlayer player ) => _teams.FirstOrDefault( t => t.Has( player ) );

	/// <summary>Host: two teammates, players or bots, of a match without friendly fire.</summary>
	internal static bool Friends( GameObject a, GameObject b ) => PluginTeam.Mates( a, b ) is var team and not 0 && At( a )?._teams.FirstOrDefault( t => t.Id == team ) is { FriendlyFire: false };

	// ------------------------------------------------------------------ the plugin's helpers, in this room (same arguments)

	public GameObject SpawnProp( string asset, Vector3 position, float yaw = 0f, bool solid = true, float pitch = 0f, float roll = 0f ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnProp( Plugin, asset, position, yaw, solid, pitch, roll ); }
	public GameObject SpawnBall( string asset, Vector3 position, float kg = 20f, float bounce = 0.6f ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnBall( Plugin, asset, position, kg, bounce ); }
	public GameObject SpawnPoster( PluginPoster picture, Vector3 position, Vector3 normal, GameObject on = null, RustPlayer by = null, int max = 0 ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnPoster( Plugin, picture, position, normal, on, by, max ); }
	public GameObject SpawnText( Vector3 position, string text, string color = "#ffffff", float size = 20f, float meters = 30f ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnText( Plugin, position, text, color, size, meters ); }
	public GameObject SpawnSign( Vector3 position, PluginSign sign, float yaw = 0f ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnSign( Plugin, position, sign, yaw ); }
	public GameObject SpawnBoard( Vector3 position, float yaw, PluginBoard board ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnBoard( Plugin, position, yaw, board ); }
	public HostileBot SpawnBot( string name, Vector3 position, float yaw = 0f ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnBot( Plugin, name, position, yaw ); }
	public Animal SpawnMob( string name, Vector3 position ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnMob( Plugin, name, position ); }
	public GameObject SpawnResource( string name, Vector3 position ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnResource( Plugin, name, position ); }
	public Vehicle SpawnVehicle( string name, Vector3 position, float yaw = 0f, int fuel = -1 ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnVehicle( Plugin, name, position, yaw, fuel ); }
	public ItemContainer SpawnLootBag( Vector3 position, string title = "Loot Sack", string skin = "", float seconds = 300f, int slots = 12, string model = "" ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnLootBag( Plugin, position, title, skin, seconds, slots, model ); }
	/// <summary>A zone of the room: two rooms each have their own "wall".</summary>
	public PluginZone AddZone( string id, Vector3 center, float radius, float height = 50f ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.AddZone( Plugin, id, center, radius, height ); }
	public PluginZone AddBoxZone( string id, Vector3 center, float length, float width, float height = 50f, float yaw = 0f ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.AddBoxZone( Plugin, id, center, length, width, height, yaw ); }
	public PluginZone FindZone( string id ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.FindZone( Plugin, id ); }
	public void RemoveZone( string id ) => FindZone( id )?.GameObject.Destroy();
	/// <summary>A free spot for this room: the island and the other rooms do not count.</summary>
	public Vector3? FreeSpot( Vector3 center, float meters ) { using var _ = Here; return RustPlugin.ForRoom.FreeSpot( Plugin, center, meters ); }
	public void PlaySound( string asset, Vector3 position, float meters = 0f ) { if ( !IsOpen ) return; using var _ = Here; RustPlugin.ForRoom.PlaySound( Plugin, asset, position, meters ); }
	public void PlayEffect( PluginEffect effect, Vector3 position, Vector3 direction = default, float meters = 100f ) { if ( !IsOpen ) return; using var _ = Here; RustPlugin.ForRoom.PlayEffect( Plugin, effect, position, direction, meters ); }
	/// <summary>A supply drop near this point (20 m), for this room: the plane takes 50 s to arrive, the crates 80 s to come down. A Supply Signal thrown in
	/// the room does the same.</summary>
	public void CallAirdrop( Vector3 near ) { if ( !IsOpen ) return; using var _ = Here; RustPlugin.ForRoom.CallAirdrop( Plugin, near ); }
	public SupplyPlane SpawnPlane( Vector3 over, float meters, float yaw = 0f, float speed = 40f ) { if ( !IsOpen ) return null; using var _ = Here; return RustPlugin.ForRoom.SpawnPlane( Plugin, over, meters, yaw, speed ); }
	/// <summary>The room lives like the island in this circle: the crates and barrels of its buildings, its animals, zombies, ores and wood piles appear there and
	/// come back, with the same delays. None of it is saved: call it again each time it opens.</summary>
	public void Populate( Vector3 center, float meters ) { if ( !IsOpen ) return; using var _ = Here; RoomLife.Spawn( Plugin.Scene, center, meters * 39.37f ); }
	/// <summary>Decorates a place with small scenes drawn at random, backs to the walls, outside and in the buildings, up to this number of objects (200 at most); returns them.
	/// A scene: "pallet 1.1 0; barrelred 0.7 0.4 30 0.19", for each object its model, how many meters from the wall, how many along the wall, turned
	/// by how many degrees and how high on the previous one.</summary>
	public List<GameObject> Dress( Vector3 center, float meters, List<string> scenes, int props ) =>
		IsOpen ? RoomDressing.Spawn( this, Plugin.Scene, center, Math.Clamp( meters, 1f, 300f ), scenes, Math.Clamp( props, 0, 200 ) ) : new();
	/// <summary>To the whole room, spectators included.</summary>
	public void Broadcast( string text ) { foreach ( var p in Everyone ) RustPlugin.ForRoom.Reply( Plugin, p, text ); }
	/// <summary>The Room chat tab of those who are in it, spectators included (they do not write in it): <c>Channel.Say</c> writes only there.</summary>
	public PluginChannel Channel => _channel ??= new() { Key = RustPlayer.RoomChannel, Name = "Room", Color = RustPlayer.RoomTabColor, Plugin = Plugin, Follows = () => Everyone };
	PluginChannel _channel;
	public void NotifyAll( PluginNotice notice ) { foreach ( var p in Everyone ) RustPlugin.ForRoom.Notify( Plugin, p, notice ); }
}
