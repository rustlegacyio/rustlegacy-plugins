namespace RustLegacy;

/// <summary>
/// Loads the server plugins (<see cref="RustPlugin"/>): each <c>plugins/*.cs</c> of the data folder
/// (<c>data/redfive/rustlegacy/plugins</c> of a dedicated server, the same folder under the s&amp;box install for a lobby) goes through
/// s&amp;box's script engine under the name <c>plugins/Name.server.csx</c>: ".server" keeps it on the host, clients receive
/// neither the code nor its compile errors (which would disconnect them). Host only; no plugin as long as the folder is empty.
/// Lobby started by host lobby: only the plugins ticked for its save run (game settings > Plugins, none by default),
/// taken from the folder if it has that file, else from the <see cref="BundledPlugins"/> that come with the game. Dedicated server and game
/// started directly in the editor: the names of <see cref="EnabledFile"/>, taken the same way; without that file, all
/// the files of the folder, as before (servers that already have plugins lose nothing).
/// Workshop addons: the engine compiles their <c>.server.csx</c> when it mounts them, before the scene; each RustPlugin class that
/// comes from one is a plugin named after it, chosen by the same rules (<see cref="PluginSources"/>), and a file of the folder
/// or a bundled plugin of the same name goes before it.
/// The folder is read again every 2 s. New code (a file added or changed that compiles) restarts ALL the plugins: the engine puts all the
/// scripts in a single assembly, and publishing one of them kills the lambdas (commands, timers, events) of all the others ("closure is no
/// longer current", measured: docs/moteur-sbox.md). What publishes nothing only touches one plugin (<see cref="ScanSome"/>): file removed, plugin
/// turned off or on again, file that does not compile, <c>rl_plugins_reload Name</c>. A plugin's errors are logged without stopping the game.
/// </summary>
public sealed partial class PluginHost : GameObjectSystem
{
	public const string Folder = "plugins";

	sealed record Command( RustPlugin Owner, string Name, Action<ChatCommand> Handler, string Help, bool AdminOnly, string Args );

	sealed class Timer
	{
		public RustPlugin Owner;
		public RealTimeUntil Due;
		public float Interval;
		public Action Action;
	}

	// static: a single server per process, and the hooks are called from components that do not have the system's scene
	/// <summary>Published source of each file (kept even on failure: an error is only compiled again once the file has changed).</summary>
	static readonly Dictionary<string, string> _sources = new( StringComparer.OrdinalIgnoreCase );
	/// <summary>Running plugins, by name; a file that did not compile is not there.</summary>
	static readonly Dictionary<string, RustPlugin> _running = new( StringComparer.OrdinalIgnoreCase );
	/// <summary>Files whose last version did not compile: the engine keeps the old one, which is not restarted.</summary>
	static readonly HashSet<string> _failed = new( StringComparer.OrdinalIgnoreCase );
	/// <summary>Source the engine holds under each name: the last one that compiled, and that of plugins stopped alone, which sleeps there.</summary>
	static readonly Dictionary<string, string> _published = new( StringComparer.OrdinalIgnoreCase );
	/// <summary>Plugins to restart alone at the next pass (<c>rl_plugins_reload Name</c>).</summary>
	static readonly HashSet<string> _again = new( StringComparer.OrdinalIgnoreCase );
	/// <summary>Addon plugins chosen on the last pass: name of the class, path of its script.</summary>
	static Dictionary<string, string> _addons = new( StringComparer.OrdinalIgnoreCase );
	// SkipHotload: their handlers are the scripts' own, the hotloader cannot carry them over (a warning for each); the plugins start
	// again after a hotload and add theirs back
	[Sandbox.SkipHotload]
	static readonly List<Command> _commands = new();
	[Sandbox.SkipHotload]
	static readonly List<Timer> _timers = new();
	/// <summary>True again after each hotload: every plugin starts over.</summary>
	[Sandbox.SkipHotload]
	static bool _newCode = true;
	// weak: a hotload keeps the previous copy of this class alive with its statics, and a strong one would keep a stopped game's
	// whole scene in memory (engine warning "still referenced 30 s after it was destroyed")
	static WeakReference<Scene> _sceneRef;
	internal static Scene CurrentScene => _scene;
	static Scene _scene { get => _sceneRef is not null && _sceneRef.TryGetTarget( out var s ) ? s : null; set => _sceneRef = value is null ? null : new( value ); }
	/// <summary>Plugins ticked for the lobby's save, or those of <see cref="EnabledFile"/>; null: the whole folder (see the class).</summary>
	static HashSet<string> _chosen;
	static bool _lobby;
	/// <summary>Last text read from <see cref="EnabledFile"/> (null: no file), to parse only a change.</summary>
	static string _enabledText;
	const string ReadError = "\0";
	static bool _reloadAll;
	static bool _syncPlayers;
	/// <summary>An admin has just changed the list (<see cref="SetPlugin"/>): a pass without waiting for the 2 s.</summary>
	static bool _scanNow;
	/// <summary>The plugins of this scene have started once; until then whoever is ready waits in <see cref="_ready"/> (the player who hosts
	/// can be in the world before them).</summary>
	static bool _scanned;
	static readonly List<RustPlayer> _ready = new();
	static string _adminOnlySeen;
	static string _publishedPlugins, _publishedModified;
	/// <summary>The engine refuses our scripts in this game (see <see cref="Scan"/>); reset with the scene.</summary>
	static bool _hostLocked;
	TimeSince _sinceScan = 10f;
	TimeSince _sinceBench = 10f;

	/// <summary>Lobby data key, lobbies only: names of the running plugins, comma separated, for the server browser.</summary>
	public const string LobbyKey = "p";

	/// <summary>Lobby data key, lobbies only: the names among them that the host changed (<see cref="ModifiedNames"/>).</summary>
	public const string ModifiedKey = "pm";

	public PluginHost( Scene scene ) : base( scene )
	{
		Listen( Stage.FinishUpdate, 0, Tick, "RustLegacy.PluginHost" );
	}

	// a script we did not remove ourselves (file of a local addon deleted in the editor) leaves its plugin null on
	// reload, until the next pass, which restarts everything
	public static IEnumerable<RustPlugin> All => _running.Values.Where( p => p is not null );
	/// <summary>This very copy still runs: neither stopped nor started again since. A web request that ends after its script was replaced
	/// holds an empty copy, without even a name.</summary>
	internal static bool Runs( RustPlugin plugin ) => plugin?.Name is { } name && _running.TryGetValue( name, out var now ) && now == plugin;
	/// <summary>Names of the running plugins (their file names without .cs), for <see cref="DirectorySender"/>.</summary>
	public static IEnumerable<string> RunningNames => _running.Keys;

	void Tick()
	{
		if ( Scene.IsEditor || !Networking.IsHost ) return;
		if ( _settingsSaved is { } saved && saved ) ForgetRestored();
		// the main menu: no plugin runs there. Scene.Load keeps the Scene and its systems (no Dispose), so this is also what ends
		// a hosted game: the next one reads the plugins ticked for its own save
		if ( !Scene.GetAllComponents<RustGameManager>().Any() )
		{
			if ( _scene == Scene ) { UnloadAll(); _scene = null; }
			return;
		}
		if ( _scene != Scene )
		{
			UnloadAll();
			_scene = Scene;
			_scanned = false;
			// everything was just unloaded: the first pass takes the full path, which also clears what the plugins of the host before
			// left on the players (a lobby whose host changed), even with no plugin here
			_reloadAll = true;
			_lobby = !Application.IsDedicatedServer && ServerSession.LobbyRequested;
			_chosen = _lobby ? WorldSave.ReadPlugins( ServerSession.LobbySlot ) : null;
			_enabledText = null;
			_publishedPlugins = _publishedModified = null;   // a new lobby knows nothing yet
		}
		TellMoves();
		TellLooks();
		RunTimers();
		// the list of admin-only plugins changed: restart, they put their buttons and menus back according to the new list
		if ( _adminOnlySeen != AdminOnlyPlugins ) { _reloadAll |= _adminOnlySeen is not null; _adminOnlySeen = AdminOnlyPlugins; }
		if ( _syncPlayers ) SyncPlayers();
		if ( _wiped is { } wiped && Time.Now != wiped.At )
		{
			_wiped = null;
			Each( "OnWipe", p => p.OnWipe( wiped.Full ) );
		}
		if ( _sinceBench > 0.5f )
		{
			_sinceBench = 0;
			var stock = AddsCraftStock;
			foreach ( var player in Scene.GetAllComponents<RustPlayer>() )
				if ( player.Crafting is { } crafting )
				{
					crafting.PluginStock = stock;
					crafting.PluginBench = FirstOrNull( "HasWorkbench", Rooms.Of( player.GameObject ) ?? 0, p => p.HasWorkbench( player ) ) switch { true => 1, false => -1, null => 0 };
				}
		}
		if ( _scanned && _ready.Count > 0 )
		{
			var ready = _ready.Where( p => p.IsValid() ).ToList();
			_ready.Clear();
			foreach ( var player in ready ) Each( "OnPlayerReady", p => p.OnPlayerReady( player ) );
		}
		if ( _sinceScan < 2f && !_scanNow ) return;
		_sinceScan = 0;
		_scanNow = false;
		Scan();
		_scanned = true;
		SyncPlayers();   // also catches players who joined since
		// a dedicated server tells them to the directory (DirectorySender): nothing more fits in its Steam tags (127 bytes, RustGameManager)
		if ( Application.IsDedicatedServer ) return;
		var names = string.Join( ",", _running.Keys.OrderBy( n => n ) );
		if ( names != _publishedPlugins && Networking.IsActive ) Networking.SetData( LobbyKey, _publishedPlugins = names );
		var modified = string.Join( ",", ModifiedNames.OrderBy( n => n ) );
		if ( modified != _publishedModified && Networking.IsActive ) Networking.SetData( ModifiedKey, _publishedModified = modified );
	}

	/// <summary>Writes in each player the commands they can run (chat suggestions), if they changed.</summary>
	static void SyncPlayers()
	{
		_syncPlayers = false;
		if ( _scene is null ) return;
		var cars = VehicleCatalog.All.Select( VehicleTile.ToSync ).ToList();   // the admin menu's tiles
		var plugins = All.OrderBy( p => p.Name, StringComparer.OrdinalIgnoreCase ).Select( Card ).ToList();
		var packages = PluginContent.Mounted.Order( StringComparer.OrdinalIgnoreCase ).ToList();
		var recipes = PluginRecipes.Json.ToList();
		var themes = _themes.Select( t => t.Json ).ToList();
		var choices = _hostLocked ? new List<string>() : ChoiceRows( _chosen ).Select( c => c.ToSync() ).ToList();
		var items = ItemVariants.Json.ToList();
		// the command lines only depend on the language and on being an admin: made once for each pair, not for each player
		var linesOf = new Dictionary<(string Language, bool Admin), List<string>>();
		foreach ( var player in _scene.GetAllComponents<RustPlayer>() )
		{
			// the folder's file names only go to whoever may change them (no connection: offline play, the host)
			var mine = player.Network.Owner is { } owner ? AdminMenu.IsCallerTrustedAdmin( owner ) : !Networking.IsActive;
			var shown = mine ? choices : new List<string>();
			if ( !shown.SequenceEqual( player.PluginChoices ) ) player.SendPluginChoices( shown );
			if ( !plugins.SequenceEqual( player.ServerPlugins ) )
			{
				player.ServerPlugins.Clear();
				foreach ( var line in plugins ) player.ServerPlugins.Add( line );
			}
			var reader = (Lang.Of( player ), IsAdmin( player ));
			if ( !linesOf.TryGetValue( reader, out var lines ) )
			{
				lines = _commands.Where( c => (!c.AdminOnly || IsAdmin( player )) && CanUse( c.Owner, player ) ).Select( c => WhisperCommand.ToSync( c.Name, c.Args, c.Owner.Translated( player, c.Help ) ) ).ToList();
				if ( lines.Count > 0 ) lines.Add( WhisperCommand.ToSync( PluginTiles.Command, "", /*lang*/ "Everything this server's plugins offer" ) );
				if ( GamesOf( player ).Count > 0 )
				{
					lines.Add( WhisperCommand.ToSync( PluginGames.Command, "", /*lang*/ "The mini-games: join, watch or create one" ) );
					lines.Add( WhisperCommand.ToSync( PluginGames.CancelCommand, "", /*lang*/ "Out of the game that is about to start" ) );
				}
				linesOf[reader] = lines;
			}
			if ( !lines.SequenceEqual( player.PluginCommands ) ) player.SendPluginCommands( lines.ToList() );
			Write( player.PluginThemes, themes );
			SyncTiles( player );
			player.SendChannels();
			player.SendEmojis();
			if ( !cars.SequenceEqual( player.Vehicles ) )
			{
				player.Vehicles.Clear();
				foreach ( var car in cars ) player.Vehicles.Add( car );
			}
			if ( !packages.SequenceEqual( player.PluginPackages ) )
			{
				player.PluginPackages.Clear();
				foreach ( var line in packages ) player.PluginPackages.Add( line );
			}
			if ( !recipes.SequenceEqual( player.PluginRecipes ) )
			{
				player.PluginRecipes.Clear();
				foreach ( var line in recipes ) player.PluginRecipes.Add( line );
			}
			player.PluginStackSizes = PluginStacks.Line;
			if ( items.SequenceEqual( player.PluginItems ) ) continue;
			player.PluginItems.Clear();
			foreach ( var json in items ) player.PluginItems.Add( json );
		}
	}

	/// <summary>Themes of the running plugins (<see cref="RustPlugin.AddTheme"/>), sent to every player.</summary>
	static readonly List<(RustPlugin Owner, string Name, string Json)> _themes = new();
	internal static IEnumerable<string> ThemeNames => _themes.Select( t => t.Name );

	internal static void AddTheme( RustPlugin owner, PluginTheme theme )
	{
		var json = theme is null ? "" : Json.Serialize( theme );
		var refused = PluginThemeSheet.Build( theme, RichChat.SafeImagePath ) == "" ? "a name of a-z, 0-9 and - is needed, not modern, legacy or rust"
			: json.Length > PluginThemeSheet.MaxJson ? "too long"
			: _themes.Any( t => t.Name == theme.Name && t.Owner != owner ) ? "another plugin has this name"
			: _themes.Count( t => t.Name != theme.Name ) >= PluginThemeSheet.MaxThemes ? $"{PluginThemeSheet.MaxThemes} themes at most" : null;
		if ( refused is not null ) { Log.Warning( $"[{owner.Name}] AddTheme '{theme?.Name}': {refused}" ); return; }
		_themes.RemoveAll( t => t.Name == theme.Name );
		_themes.Add( (owner, theme.Name, json) );
		// now, not at the next pass: its first window may follow in the same call
		foreach ( var player in _scene?.GetAllComponents<RustPlayer>() ?? Enumerable.Empty<RustPlayer>() ) Write( player.PluginThemes, _themes.Select( t => t.Json ).ToList() );
	}

	/// <summary>Line of the plugin list in the Escape menu: badge from the source (exact copy of rustlegacy.io/plugins,
	/// modified, or its own) and the description the plugin gives, else the catalogue's.</summary>
	/// <summary>The plugin's own text: its getter may throw, e.g. once its script is unloaded ("not registered with an active host").</summary>
	static string About( RustPlugin plugin )
	{
		try { return plugin.Description; }
		catch ( Exception e ) { Failed( plugin, "Description", e ); return null; }
	}

	static string Card( RustPlugin plugin )
	{
		var name = plugin.Name;
		var kind = BadgeOf( name, _sources.GetValueOrDefault( name ) );
		var about = RichChat.Strip( About( plugin ) ?? "" ).Replace( '\t', ' ' ).Replace( '\n', ' ' ).Replace( '\r', ' ' ).Trim();
		if ( about.Length > ServerPlugin.MaxAbout ) about = about[..ServerPlugin.MaxAbout];
		if ( about.Length == 0 ) about = PluginCatalog.Describe( name ) ?? "";
		return new ServerPlugin( name, kind, about ).ToSync();
	}

	/// <summary>Badge of a plugin from its source: the copy that comes with the game, changed, or the server's own. Kept per name:
	/// asked every 2 s for every plugin.</summary>
	static string BadgeOf( string name, string source )
	{
		if ( !PluginCatalog.IsListed( name ) ) return ServerPlugin.Custom;
		if ( _badges.TryGetValue( name, out var seen ) && seen.Source == source ) return seen.Badge;
		var same = source is not null && BundledPlugins.Sources.TryGetValue( name, out var bundled ) && bundled.Replace( "\r", "" ) == source.Replace( "\r", "" );
		_badges[name] = (source, same ? ServerPlugin.Listed : ServerPlugin.Modified);
		return _badges[name].Badge;
	}
	static readonly Dictionary<string, (string Source, string Badge)> _badges = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>Badge of a file of the plugins folder, running or not; a file that does not run is read again after 10 s.</summary>
	static string FileBadge( string name )
	{
		if ( !PluginCatalog.IsListed( name ) ) return ServerPlugin.Custom;
		if ( _sources.TryGetValue( name, out var running ) ) return BadgeOf( name, running );
		if ( _fileBadges.TryGetValue( name, out var seen ) && seen.Read < 10f ) return seen.Badge;
		string source = null;
		try { source = FileSystem.Data.ReadAllText( $"{Folder}/{name}.cs" ); }
		catch ( Exception e ) { Log.Warning( $"[Plugins] {name}.cs: {e.Message}" ); }
		_fileBadges[name] = (0f, BadgeOf( name, source ));
		return _fileBadges[name].Badge;
	}
	static readonly Dictionary<string, (RealTimeSince Read, string Badge)> _fileBadges = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>Running plugins of rustlegacy.io/plugins that this server changed, for the server browser.</summary>
	public static IEnumerable<string> ModifiedNames => _running.Keys.Where( n => BadgeOf( n, _sources.GetValueOrDefault( n ) ) == ServerPlugin.Modified );

	public override void Dispose()
	{
		if ( _scene == Scene ) { UnloadAll(); _scene = null; }
		base.Dispose();
	}

	/// <summary>Compares the folder with the sources of the last pass; new code reloads everything, the rest a single plugin (see the class).</summary>
	static void Scan()
	{
		if ( _hostLocked ) return;
		if ( !_lobby ) ReadEnabled();
		var folder = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var name in FolderNames() )
		{
			if ( _chosen is not null && !_chosen.Contains( name ) ) continue;
			try { folder[name] = FileSystem.Data.ReadAllText( $"{Folder}/{name}.cs" ); }
			catch ( Exception e )
			{
				Log.Warning( $"[Plugins] {name}.cs: {e.Message}" );
				// held by another program (an upload, an editor): what runs keeps running, it is not a file taken away
				if ( _sources.TryGetValue( name, out var last ) ) folder[name] = last;
			}
		}
		var addonTypes = AddonTypes();
		var picked = PluginSources.Pick( folder.Keys, BundledPlugins.Sources.Keys.Where( n => IsOpenHere( n ) ), addonTypes.Keys, _chosen );
		AddOwn( picked );
		var files = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		var addons = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var (name, origin) in picked )
		{
			if ( origin == PluginSources.Origin.Addon ) addons[name] = addonTypes[name];
			else files[name] = origin == PluginSources.Origin.Folder ? folder[name] : BundledPlugins.Sources[name];
		}
		var plan = PluginSources.Compare( files, _sources, _published, _again.Where( n => (files.ContainsKey( n ) || addons.ContainsKey( n )) && !_failed.Contains( n ) ).ToList() );
		_again.Clear();
		if ( !_reloadAll && !_newCode && addons.Count == _addons.Count && addons.All( a => _addons.TryGetValue( a.Key, out var old ) && old == a.Value ) )
		{
			if ( plan.Nothing ) return;
			if ( _running.Count > 0 && ScanSome( plan, files ) ) return;   // nobody to spare: no need to look for errors first
		}
		_reloadAll = _newCode = false;

		StopAll();
		var dropped = new HashSet<string>( StringComparer.OrdinalIgnoreCase );   // addon plugins gone with a script that was removed
		try
		{
			// same name as one of our plugins: the engine refuses a second class of the same name ("declared in both"), and the addon,
			// compiled before the scene, would make our copy fail; its script goes out.
			// shortcut: the addon loses its plugin (and all that script declares) until the next start, even if our copy goes;
			// to look at again if a host wants the addon after removing their file
			foreach ( var (name, file) in addonTypes )
			{
				if ( !picked.TryGetValue( name, out var origin ) || origin == PluginSources.Origin.Addon ) continue;
				Log.Warning( origin == PluginSources.Origin.Folder ? $"[Plugins] {name}: the plugins folder's copy runs, not the addon's"
					: $"[Plugins] {name}: the bundled copy runs, not the addon's" );
				Game.Scripting.RemoveFile( file );
				// the other plugins of the same script go out with it
				foreach ( var (other, otherFile) in addons )
					if ( otherFile == file && dropped.Add( other ) )
						Log.Warning( $"[Plugins] {other}: off too, its addon script {file} is the one {name} came from" );
			}
			var gone = _sources.Keys.Union( _published.Keys, StringComparer.OrdinalIgnoreCase ).Where( n => !files.ContainsKey( n ) ).ToList();
			var together = LoadTogether( files, gone.Count );
			foreach ( var name in gone )
			{
				if ( together.Count == 0 ) Game.Scripting.RemoveFile( ScriptName( name ) );
				_published.Remove( name );
				_failed.Remove( name );
				if ( _sources.Remove( name ) ) Log.Info( $"[Plugins] {name} removed" );
			}
			if ( together.Count > 0 )
				foreach ( var (name, source) in files )
				{
					if ( together.Contains( name ) ) _sources[name] = _published[name] = source;
					else _sources.Remove( name );   // left out: tried alone just below, which says what is wrong with it
				}
			foreach ( var (name, source) in files )
			{
				if ( _sources.TryGetValue( name, out var old ) && old == source ) continue;
				_sources[name] = source;
				var result = Game.Scripting.LoadFile( ScriptName( name ), source );
				foreach ( var d in result.Diagnostics ) Log.Warning( $"[Plugins] {d}" );
				// a source identical to the one already published (new game) comes back Success without Published: nothing to publish again
				if ( result.Success || result.Published ) { _failed.Remove( name ); _published[name] = source; }
				else _failed.Add( name );
			}
		}
		catch ( InvalidOperationException e )
		{
			// client turned host (host migration): the engine decides when the network starts who publishes scripts, and refuses it
			// its own ("Script sources are controlled by the host"); no more tries before the next scene
			Log.Warning( $"[Plugins] not loaded in this game: {e.Message}" );
			_hostLocked = true;
			_sources.Clear();
			_published.Clear();
			_failed.Clear();
			_addons = new( StringComparer.OrdinalIgnoreCase );
			return;
		}
		// compared on the next pass: what the TypeLibrary shows after these publications, otherwise everything would restart every 2 s
		_addons = PluginSources.Settled( addons, AddonTypes() );
		foreach ( var name in files.Keys.Where( n => !_failed.Contains( n ) ).OrderBy( n => n ) ) Start( name, ScriptName( name ) );
		foreach ( var (name, file) in addons.Where( a => !dropped.Contains( a.Key ) ).OrderBy( a => a.Key ) ) Start( name, file );
		foreach ( var player in _scene?.GetAllComponents<RustPlayer>() ?? Enumerable.Empty<RustPlayer>() ) player.CapVitals();
		InventoriesChanged( _scene?.GetAllComponents<PlayerInventory>().ToList() ?? new(), record: true );   // what they hold now is not "added"
		foreach ( var name in _failed ) Log.Warning( $"[Plugins] {name} not loaded: fix the errors above, the file is read again when it changes" );
	}

	/// <summary>Every script in one publication, which also takes out those turned off (<paramref name="gone"/> of them): one by one, the engine
	/// publishes the whole set again for each (60 plugins froze the host 145 s, 3 turned off 19 s). One with an error refuses them all: it is left out.
	/// Returns the names that are in. Empty, and nothing changed: one by one then. That is when the engine does not say which one is wrong, and when an
	/// addon has scripts, which the set would take out.</summary>
	static HashSet<string> LoadTogether( Dictionary<string, string> files, int gone )
	{
		if ( gone + files.Count( f => !_sources.TryGetValue( f.Key, out var old ) || old != f.Value ) < 2 ) return new();
		if ( FileSystem.Mounted.FindFile( "/", "*.csx*", true ).Any() ) return new();
		if ( files.Count == 0 )
		{
			// all turned off: one publication takes them all out, and removing each one after it publishes nothing
			Game.Scripting.LoadFiles( new Dictionary<string, string>() );
			return new();
		}
		var loaded = PluginSources.Together( files.Keys, names =>
		{
			// one left out keeps the copy the engine has of it: taking a script out is what costs the most (23 others published again: 3.7 s with one taken out, 0.05 s without)
			var set = names.ToDictionary( ScriptName, n => files[n] );
			foreach ( var name in files.Keys.Where( n => !names.Contains( n ) && _published.ContainsKey( n ) ) ) set[ScriptName( name )] = _published[name];
			var result = Game.Scripting.LoadFiles( set );
			if ( !result.Success && !result.Published )
				// the refusal is the last line; those before it are old errors of files that loaded
				return (false, result.RequiresReload ? null : names.FirstOrDefault( n => ScriptName( n ) == result.Diagnostics.LastOrDefault()?.FilePath ));
			foreach ( var d in result.Diagnostics ) Log.Warning( $"[Plugins] {d}" );
			return (true, null);
		} );
		if ( loaded.Count > 0 ) _failed.Clear();
		return loaded;
	}

	static string ScriptName( string name ) => $"{Folder}/{name}.server.csx";

	/// <summary>Plugins that run on a dedicated server or a game started in the editor: one name per line (a folder file or a
	/// bundled plugin). No file: every file of the folder.</summary>
	public const string EnabledFile = Folder + "/enabled.txt";

	/// <summary>Reads <see cref="EnabledFile"/> again with the folder. Unreadable: the previous list stays, or no plugin
	/// (going back to the whole folder would give Give or Creative to everyone on a server that wanted them off).</summary>
	static void ReadEnabled()
	{
		string text;
		try { text = FileSystem.Data.FileExists( EnabledFile ) ? FileSystem.Data.ReadAllText( EnabledFile ) : null; }
		catch ( Exception e )
		{
			if ( _enabledText != ReadError ) Log.Warning( $"[Plugins] {EnabledFile} unreadable, plugins unchanged: {e.Message}" );
			_enabledText = ReadError;
			_chosen ??= new( StringComparer.OrdinalIgnoreCase );
			return;
		}
		if ( text == _enabledText ) return;
		_enabledText = text;
		_chosen = PluginCatalog.EnabledList( text ) is { } names ? PluginCatalog.Today( names, FolderNames() ) : null;
		if ( _chosen is null ) return;
		var known = FolderNames().Concat( BundledPlugins.Sources.Keys ).Concat( AddonTypes().Keys ).ToHashSet( StringComparer.OrdinalIgnoreCase );
		foreach ( var name in _chosen.Where( n => !known.Contains( n ) ) )
			Log.Warning( $"[Plugins] {EnabledFile}: no plugin named {name}" );
	}

	/// <summary>Names of the .cs files of the data folder's plugins folder.</summary>
	public static IEnumerable<string> FolderNames() => FileSystem.Data.DirectoryExists( Folder )
		? FileSystem.Data.FindFile( Folder, "*.cs" ).Select( System.IO.Path.GetFileNameWithoutExtension )
		: Enumerable.Empty<string>();

	/// <summary>A plugin of the game that may run here (<see cref="PluginCatalog"/>).</summary>
	public static bool IsOpenHere( string name ) => PluginCatalog.IsEditorOnly( name ) ? ServerConfig.EditorFeatures : ServerConfig.DevFeatures || !PluginCatalog.IsUnreleased( name );

	/// <summary>Plugins a lobby save can tick: the bundled ones, then the other files of the folder, then the addons' plugins.</summary>
	public static IEnumerable<string> Choices() => PluginCatalog.Known.Select( k => k.Name ).Where( n => IsOpenHere( n ) )
		.Concat( FolderNames().Order( StringComparer.OrdinalIgnoreCase ) )
		.Concat( AddonNames().Order( StringComparer.OrdinalIgnoreCase ) ).Distinct( StringComparer.OrdinalIgnoreCase );

	/// <summary>Rows of a Plugins tab: every choice, where it comes from, and whether it runs with <paramref name="chosen"/>
	/// (null: no enabled.txt, every folder file and addon plugin).</summary>
	public static List<PluginChoice> ChoiceRows( IReadOnlySet<string> chosen )
	{
		var files = FolderNames().ToHashSet( StringComparer.OrdinalIgnoreCase );
		var addons = AddonNames().ToHashSet( StringComparer.OrdinalIgnoreCase );
		var on = PluginSources.Pick( files, BundledPlugins.Sources.Keys, addons, chosen );
		// a file of the data folder runs instead of the bundled plugin of the same name
		return Choices().Select( n => new PluginChoice( n, files.Contains( n ) ? PluginChoice.File
			: !PluginCatalog.IsListed( n ) && addons.Contains( n ) ? PluginChoice.Addon : PluginChoice.Bundled, on.ContainsKey( n ),
			files.Contains( n ) ? FileBadge( n ) : PluginCatalog.IsListed( n ) ? ServerPlugin.Listed : ServerPlugin.Custom ) ).ToList();
	}

	/// <summary>Host: turns a plugin on or off in the running game (Admin > SERVER > Plugins). A lobby writes its save's list,
	/// a dedicated server or a game started in the editor its <see cref="EnabledFile"/> (created with what runs if there was
	/// none). The next pass restarts every plugin, as for a file change. Returns why it could not, or null.</summary>
	public static string SetPlugin( string name, bool on )
	{
		if ( _hostLocked || _scene is null ) return /*lang*/ "Plugins do not run in this game";
		var known = Choices().FirstOrDefault( c => c.Equals( name, StringComparison.OrdinalIgnoreCase ) );
		if ( known is null ) return Lang.Msg( "No plugin named {0}", name );
		if ( !_lobby )
		{
			ReadEnabled();
			if ( _enabledText == ReadError ) return Lang.Msg( "{0} is unreadable: fix it on the server", EnabledFile );
		}
		var names = PluginSources.Toggle( _chosen, FolderNames(), AddonNames(), known, on );
		if ( _lobby ) WorldSave.WritePlugins( ServerSession.LobbySlot, names );
		else
		{
			// the host's own notes (# lines) stay on top
			var notes = (_enabledText ?? "").Split( '\n' ).Select( l => l.TrimEnd( '\r' ) ).Where( l => l.TrimStart().StartsWith( '#' ) );
			var text = string.Join( "\n", notes.Concat( names.Order( StringComparer.OrdinalIgnoreCase ) ) ) + "\n";
			FileSystem.Data.CreateDirectory( Folder );
			FileSystem.Data.WriteAllText( EnabledFile, text );
			_enabledText = text;
		}
		_chosen = names;
		_scanNow = _syncPlayers = true;
		return null;
	}

	/// <summary>Plugins of the Workshop addons loaded in this game: the names of their RustPlugin classes.</summary>
	public static IEnumerable<string> AddonNames() => AddonTypes().Keys;

	/// <summary>RustPlugin classes of the <c>.server.csx</c> of mounted addons, by class name, with the path of the script (that of
	/// the file in the addon). Any script under <c>plugins/</c> is ours (<see cref="ScriptName"/>), even an old one still published.</summary>
	static Dictionary<string, string> AddonTypes()
	{
		var found = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var t in TypeLibrary.GetTypes<RustPlugin>() )
			if ( !t.IsAbstract && t.SourceFile is { } file && file.EndsWith( ".server.csx", StringComparison.OrdinalIgnoreCase )
				&& !file.StartsWith( Folder + "/", StringComparison.OrdinalIgnoreCase ) )
				found.TryAdd( t.Name, file );
		return found;
	}

	/// <summary>Creates the plugin <paramref name="name"/> from the class of that name declared in the script <paramref name="file"/>.</summary>
	static void Start( string name, string file )
	{
		// among plugins only: a name like "Welcome" exists elsewhere in the TypeLibrary; the one of this script first
		var types = TypeLibrary.GetTypes<RustPlugin>().Where( t => !t.IsAbstract && string.Equals( t.Name, name, StringComparison.OrdinalIgnoreCase ) ).ToList();
		var type = types.FirstOrDefault( t => string.Equals( t.SourceFile, file, StringComparison.OrdinalIgnoreCase ) ) ?? types.FirstOrDefault();
		if ( type is null )
		{
			Log.Warning( $"[Plugins] {name}.cs must declare 'public class {name} : RustPlugin'" );
			return;
		}
		RustPlugin plugin;
		try { plugin = type.Create<RustPlugin>(); }
		catch ( Exception e ) { Log.Warning( $"[Plugins] {name}: {e.Message}" ); return; }
		plugin.Name = name;
		plugin.Scene = _scene;
		plugin.HearsMoves = Wrote( type, nameof( RustPlugin.OnPlayerMove ) );
		plugin.AddsCraftStock = Wrote( type, nameof( RustPlugin.CraftFrom ) );
		TakeOldFiles( name );
		_running[name] = plugin;
		var whole = false;
		_changing = true;
		Call( plugin, "OnLoaded", p => { p.OnLoaded(); whole = true; } );
		_changing = false;
		plugin.LoadFailed = !whole;
		Log.Info( $"[Plugins] {name} {(plugin.LoadFailed ? "started with an error" : "loaded")}" );
	}

	/// <summary>The plugin has this hook, not only the empty one of <see cref="RustPlugin"/>.</summary>
	static bool Wrote( TypeDescription type, string hook ) => type.GetMethod( hook ) is { } own && own.DeclaringType?.TargetType != typeof( RustPlugin );

	/// <summary>The plugin that runs under this name, or under the one it has now: a server's settings and its own plugins may still say the old one.</summary>
	internal static string NowCalled( string name ) =>
		name is not null && !_running.ContainsKey( name ) && PluginCatalog.Renamed.TryGetValue( name, out var now ) ? now : name;

	/// <summary>Settings and data written under the plugin's old name, copied once to the new one (<see cref="PluginCatalog.Renamed"/>); the old files stay.</summary>
	static void TakeOldFiles( string name )
	{
		if ( PluginCatalog.Renamed.FirstOrDefault( r => r.Value.Equals( name, StringComparison.OrdinalIgnoreCase ) ).Key is not { } old ) return;
		foreach ( var folder in new[] { "config", "data" } )
		{
			var (from, to) = ($"{Folder}/{folder}/{old}.json", $"{Folder}/{folder}/{name}.json");
			try
			{
				if ( !FileSystem.Data.FileExists( from ) || FileSystem.Data.FileExists( to ) ) continue;
				FileSystem.Data.WriteAllText( to, FileSystem.Data.ReadAllText( from ) );
				Log.Info( $"[Plugins] {old} is now {name}: {to} copied from {from}" );
			}
			catch ( Exception e ) { Log.Warning( $"[Plugins] {from} not copied to {to}: {e.Message}" ); }
		}
	}

	/// <summary>Unloads the running plugins (OnUnloaded, commands and timers removed), without touching the published files.</summary>
	static void StopAll( bool players = true )
	{
		PluginRoom.SceneEnds = !players;
		// a box left open: its plugin hears the last change before it stops
		foreach ( var box in _scene?.GetAllComponents<PluginBox>().ToList() ?? new() ) box.Close();
		_changing = true;
		foreach ( var plugin in All.ToList() ) Call( plugin, "OnUnloaded", p => p.OnUnloaded() );
		_changing = false;
		ApLink.Stop();
		if ( players && _scene.IsValid() )
		{
			PluginRoom.CloseAll();
			Rooms.In( _scene )?.CloseAll();
		}
		PluginRoom.Forget();
		PluginChannel.Forget();
		_running.Clear();
		_commands.Clear();
		_timers.Clear();
		_themes.Clear();
		// a flight is the staff's too: only the ones the plugins gave end here, and the waits they put on an item
		foreach ( var (key, held) in _held.Where( h => h.Key.State == Flight || h.Key.State.StartsWith( Wait ) ).ToList() )
			if ( key.Player.IsValid() ) held.Undo();
		_held.Clear();   // everything is reset below
		PluginEmojis.Forget();
		ClearTiles();
		ClearGames();
		PluginVehicles.UnloadAll();   // restarted plugins define theirs again; cars in the world keep their definition
		MetabolismRules.Current.Reset();   // restarted plugins set their multipliers again in OnLoaded
		PluginRecipes.Clear();   // and their recipes: those of a removed plugin become the game's again
		PluginStacks.Clear();
		HostileBot.PluginKits.Clear();
		RestoreSettings();
		_syncPlayers = true;
		if ( !players ) return;   // end of the scene: its players go with it
		// buttons and menus of the stopped plugins: restarted plugins put theirs back in OnLoaded
		foreach ( var player in _scene?.GetAllComponents<RustPlayer>() ?? Enumerable.Empty<RustPlayer>() )
		{
			if ( !player.IsValid() ) continue;
			player.PluginButtons.Clear();
			player.PluginPauseButtons.Clear();
			player.PluginOwnKeys.Clear();
			player.ClearPluginData();
			if ( player.Crafting is { } crafting ) (crafting.PluginBench, crafting.PluginStock) = (0, false);
			player.ForgetLooks();
			player.PluginHud.Clear();
			player.PluginMarkers.Clear();
			player.PluginBlocks.Clear();
			player.PluginStyles.Clear();
			player.PluginMapIcons.Clear();
			player.PluginGlows.Clear();
			player.PluginStatus.Clear();
			player.EndCreature();   // before the speed and the maximum it gives back are reset
			player.PluginMovement = Vector3.One;
			player.Disguised = player.PluginThirdPerson = false;
			player.PluginCompass = 0;
			player.PluginMap = player.PluginCross = "";
			player.ClosePluginNotice( null );
			player.ClosePluginMenu();
			player.ForgetBoxes();
			player.IsFrozen = player.LookFrozen = player.FreeJumps = false;
			player.Ghost = false;
			player.StartPlacing( null, null );
			player.PluginGame = "";
			player.ChatTags.Clear();
			player.ChatTag = null;
			player.PluginSkins.Clear();
			player.WeaponWaitsLine = "";
			player.Practice = player.PluginSanta = false;
			player.PluginOutfit = -1;
			player.PluginWorn = null;
			player.ResetMaxVitals();   // the plugins started again raise theirs before Scan caps the vitals
		}
		foreach ( var lit in _scene?.GetAllComponents<DeployableObject>().Where( o => o.LightBy is not null ).ToList() ?? new() ) { lit.LightColor = ""; lit.LightBy = null; }
		// objects placed by plugins: they place them again in OnLoaded if they still want them
		foreach ( var prop in _scene?.GetAllComponents<PluginProp>().ToList() ?? new() ) prop.GameObject.Destroy();
		// the bots that stay show their body again: the model that stood in for it just went
		foreach ( var bot in _scene?.GetAllComponents<HostileBot>().Where( b => b.Disguised ).ToList() ?? new() ) bot.Disguised = false;
		foreach ( var zone in _scene?.GetAllComponents<PluginZone>().ToList() ?? new() ) zone.GameObject.Destroy();
		foreach ( var mob in _scene?.GetAllComponents<Animal>().Where( a => !string.IsNullOrEmpty( a.CustomSpecies ) ).ToList() ?? new() ) mob.GameObject.Destroy();
		PluginMobs.ClearLooks( _scene );
		foreach ( var bot in _scene?.GetAllComponents<HostileBot>().Where( b => b.IsPluginNpc && b.Squad is null ).ToList() ?? new() ) bot.GameObject.Destroy();
	}

	/// <summary>End of the scene: plugins stopped, sources forgotten so that the next host reads everything again. The scripts stay
	/// published (inert: only files that are there start): removing them while the scene stops triggers a reload
	/// that changes its systems as they stop ("Collection was modified" in Scene.ShutdownSystems), and a client has no right to.</summary>
	static void UnloadAll()
	{
		StopAll( players: false );
		ItemVariants.Clear();
		Permissions.Forget();
		_sources.Clear();
		_published.Clear();
		_again.Clear();
		_failed.Clear();
		_addons = new( StringComparer.OrdinalIgnoreCase );
		_hostLocked = false;
	}

	/// <summary>Calls a hook and isolates its errors: a broken plugin breaks neither the game nor the other plugins.</summary>
	internal static void Call( RustPlugin plugin, string hook, Action<RustPlugin> call )
	{
		try { call( plugin ); }
		catch ( Exception e ) { Failed( plugin, hook, e ); }
	}

	static void Failed( RustPlugin plugin, string hook, Exception e )
	{
		// shortcut: recognizes by its text a script lambda broken by a hot reload of the game's code, which does not set
		// _newCode again (editor only, a published server never reloads); to replace with an event if s&box gives games one
		if ( e.Message.Contains( "upgrade delegate" ) || e.Message.Contains( "closure is no longer current" ) ) { _reloadAll = true; return; }   // restarted in 2 s: nothing to fix, no alert
		// a hook failing every 0.1 s (a timer, OnGather) wrote 864,000 lines a day: one a minute per plugin and hook, with the count
		if ( _failures.Allow( $"{plugin.Name}.{hook}", RealTime.Now, out var hidden ) )
			Log.Warning( $"[Plugins] {plugin.Name}.{hook}: {e.Message}{LogThrottle.More( hidden )}" );
	}

	static readonly LogThrottle _failures = new( 60 );

	/// <summary>Who hears what happens to the world in a room: its plugin, and those that ask for all (<see cref="RustPlugin.HearsRooms"/>);
	/// everyone on the island (0).</summary>
	static List<RustPlugin> Hearing( int room, List<RustPlugin> among = null ) =>
		room == 0 ? among ?? All.ToList() : (among ?? All).Where( p => PluginRoom.PluginOf( room ) == p || HearsEveryRoom( p ) ).ToList();

	/// <summary>The plugin's own getter: it may throw, and it is read before the hook's errors are isolated.</summary>
	static bool HearsEveryRoom( RustPlugin plugin )
	{
		try { return plugin.HearsRooms; }
		catch ( Exception e ) { Failed( plugin, "HearsRooms", e ); return false; }
	}

	static void Each( string hook, int room, Action<RustPlugin> call )
	{
		foreach ( var plugin in Hearing( room ) ) Call( plugin, hook, call );
	}

	static void Each( string hook, Action<RustPlugin> call )
	{
		foreach ( var plugin in All.ToList() ) Call( plugin, hook, call );
	}

	// ------------------------------------------------------------------ hooks called by the game (host)

	/// <summary>A plugin is in OnLoaded or OnUnloaded: a save it asks for there (<see cref="PluginRoom.Save"/>) is not told, or it could write
	/// data it has not read yet over its file.</summary>
	static bool _changing;
	/// <summary>The plugins are hearing of a save: <see cref="WorldSave"/> ignores the ones they ask for meanwhile.</summary>
	internal static bool TellingSave { get; private set; }
	/// <summary>From here a plugin's <see cref="RustPlugin.OnWorldSave"/> is named in the console: everyone's game waits for it, each minute.</summary>
	const int SlowSaveMs = 50;

	/// <summary>Host: the world was just saved (<see cref="WorldSave.Save()"/>).</summary>
	internal static void WorldSaved()
	{
		if ( _changing || TellingSave ) return;
		TellingSave = true;
		try
		{
			foreach ( var plugin in All.ToList() )
			{
				var watch = System.Diagnostics.Stopwatch.StartNew();
				Call( plugin, "OnWorldSave", p => p.OnWorldSave() );
				if ( watch.ElapsedMilliseconds >= SlowSaveMs && _failures.Allow( $"{plugin.Name}.OnWorldSave slow", RealTime.Now, out var hidden ) )
					Log.Warning( $"[Plugins] {plugin.Name}.OnWorldSave held the game {watch.ElapsedMilliseconds} ms{LogThrottle.More( hidden )}" );
			}
		}
		finally { TellingSave = false; }   // left on, the world would never be saved again
	}

	public static void PlayerConnected( RustPlayer player )
	{
		Permissions.Seen( player.SteamId, player.DisplayName );
		Write( player.PluginThemes, _themes.Select( t => t.Json ).ToList() );   // before a welcome window that uses one
		Each( "OnPlayerConnected", p => p.OnPlayerConnected( player ) );
	}

	/// <summary>Their loading screen just went (<see cref="RustPlayer.RequestReady"/>).</summary>
	internal static void PlayerReady( RustPlayer player ) => _ready.Add( player );

	static PluginConnection Asking( Connection connection ) => new() { SteamId = connection.SteamId.ToString(), Name = PlayerNames.Of( connection ),
		IsAdmin = AdminMenu.IsOwnerAdmin( connection ) || AdminMenu.IsServerAdmin( connection ) };

	/// <summary>The server is full and someone goes in line: a plugin puts them before the others (<see cref="ServerQueue"/>).</summary>
	public static bool GoesFirstInQueue( Connection connection )
	{
		var c = Asking( connection );
		foreach ( var plugin in All.ToList() )
		{
			try { if ( plugin.GoesFirstInQueue( c ) ) return true; }
			catch ( Exception e ) { Failed( plugin, "GoesFirstInQueue", e ); }
		}
		return false;
	}

	/// <summary>Someone asks to join: the first plugin that answers a text refuses them with it (reserved slots, whitelist).</summary>
	public static string CanConnect( Connection connection )
	{
		var c = Asking( connection );
		foreach ( var plugin in All.ToList() )
		{
			try { if ( plugin.CanConnect( c ) is { Length: > 0 } refusal ) return Lang.Plain( refusal ); }   // the engine shows it, before the game runs there
			catch ( Exception e ) { Failed( plugin, "CanConnect", e ); }
		}
		return null;
	}
	public static void PlayerDisconnected( RustPlayer player )
	{
		Each( "OnPlayerDisconnected", p => p.OnPlayerDisconnected( player ) );
		foreach ( var key in _held.Keys.Where( k => k.Player == player ).ToList() ) _held.Remove( key );
	}
	public static bool? CanTakeDamage( RustPlayer victim, DamageInfo info ) => FirstOrNull( "CanTakeDamage", Rooms.Of( victim.GameObject ) ?? 0, p => p.CanTakeDamage( victim, info ) )
		?? ((info.Attacker.IsValid() ? info.Attacker.Root != victim.GameObject.Root : info.BlastOfAnother( victim.SteamId ))
			&& InZone( Rooms.Of( victim.GameObject ) ?? 0, z => z.NoDamage && (z.Contains( victim.WorldPosition ) || info.Attacker.IsValid() && z.Contains( info.Attacker.WorldPosition )) ) ? false : null);
	/// <summary>A rule of the plugins' zones (<see cref="PluginZone.NoDamage"/>...), after their hooks.</summary>
	internal static bool NoDamageAt( GameObject go ) => InZone( Rooms.Of( go ) ?? 0, z => z.NoDamage && z.Contains( go.WorldPosition ) );
	static bool InZone( int room, Func<PluginZone, bool> rule ) => _scene.IsValid() && _scene.GetAllComponents<PluginZone>().Any( z => rule( z ) && !Rooms.Apart( room, z.GameObject ) );
	public static void PlayerDeath( RustPlayer player, DamageInfo info ) => Each( "OnPlayerDeath", Rooms.Of( player.GameObject ) ?? 0, p => p.OnPlayerDeath( player, info ) );
	public static bool CanDropDeathBag( RustPlayer player ) => FirstOrNull( "CanDropDeathBag", Rooms.Of( player.GameObject ) ?? 0, p => p.CanDropDeathBag( player ) ) ?? true;
	public static Vector3? PlayerRespawn( RustPlayer player ) => FirstOrNull( "OnPlayerRespawn", Rooms.Of( player.GameObject ) ?? 0, p => p.OnPlayerRespawn( player ) );
	public static void PlayerRespawned( RustPlayer player ) => Each( "OnPlayerRespawned", Rooms.Of( player.GameObject ) ?? 0, p => p.OnPlayerRespawned( player ) );
	internal static bool CanWatch( RustPlugin plugin, RustPlayer watcher, RustPlayer target )
	{
		var can = false;
		Call( plugin, "CanWatch", p => can = p.CanWatch( watcher, target ) );
		return can;
	}
	/// <summary>A zone's own plugin only: its ids mean nothing to the others.</summary>
	internal static void ZoneCrossed( string plugin, RustPlayer player, PluginZone zone, bool entered )
	{
		if ( plugin is null || !_running.TryGetValue( plugin, out var owner ) || owner is null ) return;
		if ( entered ) Call( owner, "OnZoneEnter", p => p.OnZoneEnter( player, zone ) );
		else Call( owner, "OnZoneExit", p => p.OnZoneExit( player, zone ) );
	}
	static bool _hearMoves;
	static readonly List<PlayerMove> _moves = new();

	/// <summary>Host, once a frame: each position received since the last one (<see cref="RustPlayer.ListenToMoves"/>), to the plugins that have the
	/// hook. Without any, nothing is listened to.</summary>
	void TellMoves()
	{
		var hears = _running.Values.Any( p => p is { HearsMoves: true } );
		if ( !hears && !_hearMoves ) return;
		_hearMoves = hears;
		var listeners = All.Where( p => p.HearsMoves ).ToList();   // once a frame, not a copy of every plugin for each player who moves
		foreach ( var player in Scene.GetAllComponents<RustPlayer>().ToList() )
		{
			if ( !player.IsValid() ) continue;   // a plugin just kicked them
			player.ListenToMoves( hears );
			if ( !hears ) continue;
			_moves.Clear();
			player.TakeMoves( _moves );
			if ( _moves.Count == 0 ) continue;
			var plugins = Hearing( Rooms.Of( player.GameObject ) ?? 0, listeners );
			foreach ( var move in _moves )
				foreach ( var plugin in plugins )
				{
					if ( !player.IsValid() ) continue;
					try { plugin.OnPlayerMove( player, move ); }
					catch ( Exception e ) { Failed( plugin, "OnPlayerMove", e ); }
				}
		}
	}

	public static void Airdrop( SupplyCrate crate ) => Each( "OnAirdrop", Rooms.Scoped, p => p.OnAirdrop( crate ) );
	public static bool? CanSpawnAnimal( AnimalSpecies species, Vector3 position ) =>
		FirstOrNull( "CanSpawnAnimal", Rooms.Scoped, p => p.CanSpawnAnimal( species.Kind, species.Name, position ) ) ?? (InZone( Rooms.Scoped, z => z.NoMobs && z.Contains( position ) ) ? false : null);

	/// <summary>Host: the chat line that goes out after every plugin's <see cref="RustPlugin.OnPlayerChat"/>, "" when one blocks it.</summary>
	public static string PlayerChat( RustPlayer player, string message ) => Filter( "OnPlayerChat", message, ( p, text ) => p.OnPlayerChat( player, text ) );
	/// <summary>The same for a line of a channel (<see cref="RustPlugin.OnChannelChat"/>).</summary>
	internal static string ChannelChat( RustPlayer player, string channel, string message ) => Filter( "OnChannelChat", message, ( p, text ) => p.OnChannelChat( player, channel, text ) );

	/// <summary>Host: what a player who comes back reads (<see cref="RustPlugin.OnWakeUpMessage"/>), "" for nothing.</summary>
	internal static string WakeUpMessage( RustPlayer player, long secondsAway ) =>
		Filter( "OnWakeUpMessage", RustPlayer.WakeUpText( secondsAway ), ( p, text ) => p.OnWakeUpMessage( player, secondsAway, text ) );

	static string Filter( string hook, string message, Func<RustPlugin, string, string> ask )
	{
		foreach ( var plugin in All.ToList() )
		{
			if ( string.IsNullOrEmpty( message ) ) break;
			try { message = ask( plugin, message ) ?? message; }
			catch ( Exception e ) { Failed( plugin, hook, e ); }
		}
		return message ?? "";
	}
	public static bool? CanUseDoor( RustPlayer player, GameObject door ) => FirstOrNull( "CanUseDoor", Rooms.Of( player.GameObject ) ?? 0, p => p.CanUseDoor( player, door ) );
	public static bool CanBuild( RustPlayer player, ItemDefinition item, Vector3 position ) =>
		FirstOrNull( "CanBuild", Rooms.Of( player.GameObject ) ?? 0, p => p.CanBuild( player, item, position ) ) ?? (!InZone( Rooms.Of( player.GameObject ) ?? 0, z => z.NoBuild && z.Contains( position ) ) || IsAdmin( player ));
	public static void Built( RustPlayer player, GameObject placed ) => Each( "OnBuilt", Rooms.Of( player.GameObject ) ?? 0, p => p.OnBuilt( player, placed ) );
	public static bool CanDamageBuilding( GameObject target, DamageInfo info ) =>
		FirstOrNull( "CanDamageBuilding", Rooms.Of( target ) ?? 0, p => p.CanDamageBuilding( target, info ) ) ?? !NoDamageAt( target );
	public static bool CanCraft( RustPlayer player, ItemDefinition item, int amount ) =>
		FirstOrNull( "CanCraft", Rooms.Of( player?.GameObject ) ?? 0, p => p.CanCraft( player, item, amount ) ) ?? true;
	public static void Crafted( RustPlayer player, ItemDefinition item, int count ) => Each( "OnCrafted", Rooms.Of( player.GameObject ) ?? 0, p => p.OnCrafted( player, item, count ) );
	/// <summary>Host: what a player gathers after every plugin's <see cref="RustPlugin.OnGather"/>.</summary>
	public static int Gather( RustPlayer player, ItemDefinition item, int amount )
	{
		foreach ( var plugin in Hearing( Rooms.Of( player.GameObject ) ?? 0 ) )
		{
			try { amount = Math.Max( 0, plugin.OnGather( player, item, amount ) ?? amount ); }
			catch ( Exception e ) { Failed( plugin, "OnGather", e ); }
		}
		return amount;
	}
	/// <summary>Host: a loot table's roll after every plugin's <see cref="RustPlugin.OnLootSpawned"/>; untouched without plugins.</summary>
	public static List<(ItemDefinition Item, int Amount)> LootSpawned( LootTable table, Vector3 position, List<(ItemDefinition Item, int Amount)> rolled )
	{
		if ( _running.Count == 0 || table is null ) return rolled;
		var drops = rolled.Select( r => new LootDrop { Item = r.Item.DisplayTitle, Amount = r.Amount } ).ToList();
		Each( "OnLootSpawned", Rooms.Scoped, p => p.OnLootSpawned( table.ResourceName, position, drops ) );
		var result = new List<(ItemDefinition, int)>();
		foreach ( var d in drops )
		{
			var def = string.IsNullOrWhiteSpace( d?.Item ) ? null : ItemVariants.Find( d.Item ) ?? ItemDatabase.Find( d.Item.Trim() );
			if ( def is null ) { Log.Warning( $"[Plugins] loot: no item called '{d?.Item}'" ); continue; }
			if ( d.Amount > 0 ) result.Add( (def, d.Amount) );
		}
		return result;
	}
	public static bool CanChangeWeather( string next ) => FirstOrNull( "CanChangeWeather", 0, p => p.CanChangeWeather( next ) ) ?? true;
	public static bool CanResearch( RustPlayer player, ItemDefinition item ) =>
		FirstOrNull( "CanResearch", Rooms.Of( player?.GameObject ) ?? 0, p => p.CanResearch( player, item ) ) ?? true;
	public static bool CanUseItem( RustPlayer player, ItemDefinition item ) =>
		FirstOrNull( "CanUseItem", Rooms.Of( player.GameObject ) ?? 0, p => p.CanUseItem( player, item ) ) ?? true;
	public static void ItemUsed( RustPlayer player, ItemDefinition item ) => Each( "OnItemUsed", Rooms.Of( player.GameObject ) ?? 0, p => p.OnItemUsed( player, item ) );

	static readonly Dictionary<ItemContainer, Dictionary<(int, int), int>> _inventoryCounts = new();

	/// <summary>See <see cref="SceneCaches"/>.</summary>
	internal static void Forget() => SceneCaches.Clean( _inventoryCounts );

	/// <summary>Host: calls <see cref="RustPlugin.OnItemAdded"/> for what entered a living player's inventory since it was last
	/// pushed (<see cref="ContainerSync"/>). The first look at an inventory only records it: a connection, a restored inventory
	/// or plugins starting add nothing.</summary>
	internal static void InventoriesChanged( IEnumerable<ItemContainer> dirty, bool record = false )
	{
		if ( Networking.IsActive && !Networking.IsHost ) return;
		if ( _running.Count == 0 ) { _inventoryCounts.Clear(); return; }
		foreach ( var c in dirty )
		{
			if ( c is not PlayerInventory || !c.IsValid() || c.Components.Get<RustPlayer>() is not { } player ) continue;
			var now = Counts( c );
			var seen = _inventoryCounts.TryGetValue( c, out var before );
			_inventoryCounts[c] = now;
			if ( !seen || record || player.IsDead ) continue;
			foreach ( var ((id, variant), added) in InventoryDiff.Added( before, now ).ToList() )
			{
				var def = variant != 0 ? ItemVariants.Get( variant ) : ItemDatabase.Get( id );
				if ( def is not null ) Each( "OnItemAdded", Rooms.Of( player.GameObject ) ?? 0, p => p.OnItemAdded( player, def, added ) );
			}
		}
		Forget();
	}

	internal static Dictionary<(int, int), int> Counts( ItemContainer c ) => InventoryDiff.Counts( c.Slots.Select( s => (s.ItemId, s.Variant, s.Amount) ) );

	/// <summary>Host: what a placed container holds before a player's request, for <see cref="ItemsStored"/>; null, nothing counted, without plugins or
	/// for any other container (bags, crates, sleepers, a plugin's own box).</summary>
	internal static Dictionary<(int, int), int> PlacedCounts( ItemContainer c ) =>
		_running.Count > 0 && c.IsValid() && c.Components.Get<DeployableObject>().IsValid() ? Counts( c ) : null;

	/// <summary>Host: calls <see cref="RustPlugin.OnItemStored"/>, once per item, for what this player's request put in the container.</summary>
	internal static void ItemsStored( RustPlayer player, ItemContainer c, Dictionary<(int, int), int> before )
	{
		if ( before is null || !player.IsValid() ) return;
		foreach ( var ((id, variant), added) in InventoryDiff.Added( before, Counts( c ) ).ToList() )
		{
			var def = variant != 0 ? ItemVariants.Get( variant ) : ItemDatabase.Get( id );
			if ( def is not null && c.IsValid() ) Each( "OnItemStored", Rooms.Of( c.GameObject ) ?? 0, p => p.OnItemStored( player, c, def, added ) );
		}
	}

	/// <summary>Host: calls <see cref="RustPlugin.OnContainerChanged"/> for the placed containers changed during the frame (<see cref="ContainerSync"/>),
	/// whoever did it. No snapshot: the hook says which one, the plugin reads it.</summary>
	internal static void ContainersChanged( IEnumerable<ItemContainer> dirty )
	{
		if ( _running.Count == 0 || (Networking.IsActive && !Networking.IsHost) ) return;
		foreach ( var c in dirty )
			if ( c.IsValid() && c.Revision != c.Told && c.Components.Get<DeployableObject>().IsValid() )
				Each( "OnContainerChanged", Rooms.Of( c.GameObject ) ?? 0, p => p.OnContainerChanged( c ) );
	}

	public static void BotUse( RustPlayer player, HostileBot bot ) => Each( "OnBotUse", Rooms.Of( player.GameObject ) ?? 0, p => p.OnBotUse( player, bot ) );
	public static void DeployableUse( RustPlayer player, GameObject deployable ) => Each( "OnDeployableUse", Rooms.Of( player.GameObject ) ?? 0, p => p.OnDeployableUse( player, deployable ) );
	public static bool CanEnterVehicle( RustPlayer player, Vehicle vehicle ) =>
		FirstOrNull( "CanEnterVehicle", Rooms.Of( player.GameObject ) ?? 0, p => p.CanEnterVehicle( player, vehicle ) ) ?? true;
	public static bool CanExitVehicle( RustPlayer player, Vehicle vehicle ) =>
		FirstOrNull( "CanExitVehicle", Rooms.Of( player.GameObject ) ?? 0, p => p.CanExitVehicle( player, vehicle ) ) ?? true;
	public static void VehicleEnter( RustPlayer player, Vehicle vehicle ) => Each( "OnVehicleEnter", Rooms.Of( player.GameObject ) ?? 0, p => p.OnVehicleEnter( player, vehicle ) );
	public static void VehicleExit( RustPlayer player, Vehicle vehicle ) => Each( "OnVehicleExit", Rooms.Of( player.GameObject ) ?? 0, p => p.OnVehicleExit( player, vehicle ) );
	public static bool CanDamageVehicle( Vehicle vehicle, DamageInfo info ) =>
		FirstOrNull( "CanDamageVehicle", Rooms.Of( vehicle.GameObject ) ?? 0, p => p.CanDamageVehicle( vehicle, info ) ) ?? !NoDamageAt( vehicle.GameObject );
	static RustPlayer KillerOf( DamageInfo info ) => info.Attacker?.Components.GetInAncestorsOrSelf<RustPlayer>();
	internal static void AnimalDamaged( Animal animal, DamageInfo info ) =>
		Each( "OnAnimalDamaged", Rooms.Of( animal.GameObject ) ?? 0, p => p.OnAnimalDamaged( animal, KillerOf( info ), info ) );
	internal static void AnimalKilled( GameObject animal, AnimalSpecies species, Vector3 position, DamageInfo info ) =>
		Each( "OnAnimalKilled", Rooms.Of( animal ) ?? 0, p => p.OnAnimalKilled( species.Kind, species.Name, position, KillerOf( info ), info ) );
	internal static void BotKilled( HostileBot bot, DamageInfo info ) => Each( "OnBotKilled", Rooms.Of( bot.GameObject ) ?? 0, p => p.OnBotKilled( bot, KillerOf( info ), info ) );
	public static bool CanLoot( RustPlayer player, GameObject container ) => FirstOrNull( "CanLoot", Rooms.Of( player.GameObject ) ?? 0, p => p.CanLoot( player, container ) ) ?? true;
	public static bool CanDropItem( RustPlayer player, ItemDefinition item ) => FirstOrNull( "CanDropItem", Rooms.Of( player.GameObject ) ?? 0, p => p.CanDropItem( player, item ) ) ?? true;
	public static bool CanBotTarget( HostileBot bot, RustPlayer player ) => !player.Ghost && (FirstOrNull( "CanBotTarget", Rooms.Of( bot.GameObject ) ?? 0, p => p.CanBotTarget( bot, player ) ) ?? true);
	public static bool CanDamageBot( HostileBot bot, DamageInfo info ) => FirstOrNull( "CanDamageBot", Rooms.Of( bot.GameObject ) ?? 0, p => p.CanDamageBot( bot, info ) ) ?? true;
	public static void LootBagSpawned( LootSack bag ) => Each( "OnLootBagSpawned", Rooms.Of( bag.GameObject ) ?? 0, p => p.OnLootBagSpawned( bag ) );
	public static void VehicleSpawned( Vehicle vehicle ) => Each( "OnVehicleSpawned", Rooms.Of( vehicle.GameObject ) ?? 0, p => p.OnVehicleSpawned( vehicle ) );
	public static void VehicleDestroyed( Vehicle vehicle, DamageInfo info ) => Each( "OnVehicleDestroyed", Rooms.Of( vehicle.GameObject ) ?? 0, p => p.OnVehicleDestroyed( vehicle, info ) );

	internal static void BuildingDestroyed( GameObject target, DamageInfo info ) => Each( "OnBuildingDestroyed", Rooms.Of( target ) ?? 0, p => p.OnBuildingDestroyed( target, KillerOf( info ), info ) );
	internal static void Attacked( RustPlayer player, ItemDefinition item ) => Each( "OnAttack", Rooms.Of( player.GameObject ) ?? 0, p => p.OnAttack( player, item ) );
	internal static bool CanReload( RustPlayer player, ItemDefinition item ) => FirstOrNull( "CanReload", Rooms.Of( player.GameObject ) ?? 0, p => p.CanReload( player, item ) ) ?? true;
	internal static void Reloading( RustPlayer player, ItemDefinition item ) => Each( "OnReload", Rooms.Of( player.GameObject ) ?? 0, p => p.OnReload( player, item ) );
	internal static void DoorUsed( RustPlayer player, GameObject door, bool open, bool mapDoor = false ) => Each( "OnDoorUsed", Rooms.Of( player.GameObject ) ?? 0, p => p.OnDoorUsed( player, door, open, mapDoor ) );
	internal static bool CanHoldItem( RustPlayer player, ItemDefinition item ) => FirstOrNull( "CanHoldItem", Rooms.Of( player.GameObject ) ?? 0, p => p.CanHoldItem( player, item ) ) ?? true;
	/// <summary>The world was just wiped (<see cref="WorldSave.Wipe"/>).</summary>
	internal static void Wiped( bool full ) => _wiped = (full, Time.Now);
	// told on the next frame: what the wipe destroys is still there until the end of this one
	static (bool Full, float At)? _wiped;
	/// <summary>A message of an addon's script, for the plugin it names only, if this player may use it.</summary>
	internal static void ClientMessage( RustPlayer player, string plugin, string key, string value ) => Owner( plugin, "OnClientMessage", p =>
	{
		// no chat line for a watcher: a script may send several messages a second by itself
		if ( CanUse( p, player ) && !ClosedToWatcher( player, p ) ) p.OnClientMessage( player, key, value );
	} );
	/// <summary>The hooks of a prop or a box, for the plugin that made it only.</summary>
	internal static void Owner( string plugin, string hook, Action<RustPlugin> call )
	{
		if ( plugin is not null && _running.TryGetValue( plugin, out var owner ) && owner is not null ) Call( owner, hook, call );
	}
	internal static void PropDamaged( PluginProp prop, DamageInfo info ) => Owner( prop.Plugin, "OnPropDamaged", p => p.OnPropDamaged( prop.GameObject, KillerOf( info ), info ) );

	static int _callDepth;
	/// <summary>One plugin asking another: two that answer each other by asking again stop at 8.</summary>
	internal static object CallPluginWith( string name, string method, object[] args )
	{
		name = NowCalled( name );
		if ( name is null || !_running.TryGetValue( name, out var plugin ) || plugin is null || _callDepth >= 8 ) return null;
		_callDepth++;
		try { return plugin.OnPluginCall( method ?? "", args ?? Array.Empty<object>() ); }
		catch ( Exception e ) { Failed( plugin, "OnPluginCall", e ); return null; }
		finally { _callDepth--; }
	}
	// Copied, not cast: string[] as object[] would throw if the callee stored a non-string in it.
	internal static string CallPlugin( string name, string method, string[] args ) => CallText( CallPluginWith( name, method, args?.Cast<object>().ToArray() ) );
	internal static T CallPlugin<T>( string name, string method, object[] args ) => CallAs<T>( CallPluginWith( name, method, args ) );

	// shortcut: RustPlayer is the one game type turned into an id; other components fall to ToString, add them here if a plugin needs one.
	internal static string CallText( object value ) => value is RustPlayer p ? p.SteamId : PluginCallValue.Text( value );
	internal static string[] CallTexts( object[] args ) => args is null ? Array.Empty<string>() : args.Select( CallText ).ToArray();
	internal static T CallAs<T>( object value ) => PluginCallValue.As<T>( value, CallText );

	/// <summary>Why a plugin refuses this command, null: nobody does. <paramref name="but"/>: those not asked, the games they are about to leave.</summary>
	static string CommandRefusal( RustPlayer player, string command, string[] args, List<RustPlugin> but = null )
	{
		foreach ( var plugin in All.Where( p => but?.Contains( p ) != true ).ToList() )
		{
			try { if ( plugin.CanRunCommand( player, command, args ) is { Length: > 0 } refusal ) return refusal; }
			catch ( Exception e ) { Failed( plugin, "CanRunCommand", e ); }
		}
		return null;
	}

	static T? FirstOrNull<T>( string hook, int room, Func<RustPlugin, T?> ask ) where T : struct
	{
		foreach ( var plugin in Hearing( room ) )
		{
			try { if ( ask( plugin ) is { } answer ) return answer; }
			catch ( Exception e ) { Failed( plugin, hook, e ); }
		}
		return null;
	}

	// ------------------------------------------------------------------ commandes de chat

	internal static void SyncSoon() => _syncPlayers = true;

	internal static void AddCommand( RustPlugin owner, string name, Action<ChatCommand> handler, string help, bool adminOnly, string args )
	{
		_commands.RemoveAll( c => c.Owner == owner && c.Name.Equals( name, StringComparison.OrdinalIgnoreCase ) );
		_commands.Add( new Command( owner, name, handler, help ?? "", adminOnly, args ?? "" ) );
		_syncPlayers = true;
	}

	/// <summary>The host of a lobby or an admin of the server (<see cref="RustPlayer.IsServerAdmin"/> leaves the host aside).</summary>
	internal static bool IsAdmin( RustPlayer player ) => player.IsValid()
		&& (player.IsServerAdmin || player.Network.Owner?.IsHost == true || Permissions.InGroup( player.SteamId, Permissions.AdminGroup ));

	/// <summary>A connected admin has every permission; anyone else as <see cref="Permissions"/> says.</summary>
	internal static bool HasPermission( string steamId, string perm ) =>
		Permissions.Has( steamId, perm, _scene?.GetAllComponents<RustPlayer>().FirstOrDefault( p => p.SteamId == steamId ) is { } p && IsAdmin( p ) );

	/// <summary>Plugins the server owner keeps for admins, whatever their own config says: their commands, buttons, menus,
	/// HUD texts and markers only go to admins. Their hooks still run (NoMobs acts for everyone).</summary>
	[ConVar( "rl_plugins_admin_only", ConVarFlags.Saved, Help = "Server plugins only admins can use, comma separated (e.g. Give,Creative)" )]
	public static string AdminOnlyPlugins { get; internal set; } = "";   // internal: a plugin could write it itself otherwise

	internal static bool Restricted( RustPlugin plugin ) => plugin is not null
		&& AdminOnlyPlugins.Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
			.Any( n => n.Equals( plugin.Name, StringComparison.OrdinalIgnoreCase ) || PluginCatalog.Renamed.TryGetValue( n, out var now ) && now == plugin.Name );

	/// <summary>Can this player see and use this plugin (<see cref="AdminOnlyPlugins"/>)?</summary>
	internal static bool CanUse( RustPlugin plugin, RustPlayer player ) => !Restricted( plugin ) || IsAdmin( player );

	/// <summary>Commands this player can run, for /help.</summary>
	public static IEnumerable<string> HelpLines( RustPlayer player ) => _commands
		.Where( c => (!c.AdminOnly || IsAdmin( player )) && CanUse( c.Owner, player ) )
		.Select( c => $"/{c.Name}{(c.Args.Length > 0 ? $" {c.Args}" : "")}{(c.Help.Length > 0 ? $" - {c.Owner.Translated( player, c.Help )}" : "")} ({c.Owner.Name})" );

	/// <summary>Someone who only watches may use nothing but the plugin of the room they are in.</summary>
	static bool ClosedToWatcher( RustPlayer player, RustPlugin owner ) => player.HeardByWatchersOnly && PluginRoom.At( player.GameObject )?.Plugin != owner;

	/// <summary><see cref="ClosedToWatcher"/>, and the player is told so.</summary>
	static bool OnlyWatches( RustPlayer player, RustPlugin owner )
	{
		// a clan chat would tell the living, /sethome would mark a base they float over
		if ( !ClosedToWatcher( player, owner ) ) return false;
		player.PluginSay( player.RoomGuest ? Lang.Msg( "Not while you're watching: press E to stop." ) : Lang.Msg( "Not while you're watching." ) );
		return true;
	}

	/// <summary>Host: a card moved in a window of <paramref name="plugin"/> (<see cref="RustPlayer.RequestPluginDrop"/>), by someone who may run its commands.</summary>
	internal static void MenuDrop( RustPlayer player, string plugin, string card, string from, string to )
	{
		if ( !_running.TryGetValue( plugin, out var owner ) || owner is null || !CanUse( owner, player ) || OnlyWatches( player, owner ) ) return;
		ActivityLog.Write( "COMMAND", player, $"[{plugin}] {card}: {from} > {to}" );
		Call( owner, "OnMenuDrop", p => p.OnMenuDrop( player, card, from, to ) );
	}

	/// <summary>"/arena join" typed by <paramref name="player"/>: true if a plugin has this command.</summary>
	public static bool TryRunCommand( RustPlayer player, string text )
	{
		var words = PluginForm.Words( text );
		if ( words.Length == 0 ) return false;
		// someone still in a game now kept for admins, or watching one, must be able to leave it
		bool HasGames() => GamesOf( player ).Count > 0 || player.RoomGuest || _games.Any( g => MatchesOf( g.Owner, player ).Any( m => m.Inside ) );
		if ( words[0].Equals( PluginGames.Command, StringComparison.OrdinalIgnoreCase ) && HasGames() ) { OnGamesCommand( player, words[1..] ); return true; }
		// two plugins may share a name: the one this player is offered (HelpLines) goes first, one they may not use only gives the refusal
		Command Find( string name ) => _commands.Where( c => c.Name.Equals( name, StringComparison.OrdinalIgnoreCase ) )
			.OrderByDescending( c => (!c.AdminOnly || IsAdmin( player )) && CanUse( c.Owner, player ) ).FirstOrDefault();
		if ( words[0].Equals( PluginGames.CancelCommand, StringComparison.OrdinalIgnoreCase ) && Find( words[0] ) is null && HasGames() ) { OnGamesCommand( player, new[] { PluginGames.CancelCommand } ); return true; }
		var command = Find( words[0] ) ?? (PluginCatalog.OtherCommands.TryGetValue( words[0], out var other ) ? Find( other ) : null);
		if ( command is null )
		{
			if ( !words[0].Equals( PluginTiles.Command, StringComparison.OrdinalIgnoreCase ) || !player.HasPluginMenu ) return false;
			OnTilesCommand( player, words.Length > 1 ? words[1] : "" );
			return true;
		}
		if ( (command.AdminOnly || Restricted( command.Owner )) && !IsAdmin( player ) ) { player.ChatSystem( Lang.Msg( "/{0} is for admins", command.Name ) ); return true; }
		if ( OnlyWatches( player, command.Owner ) ) return true;
		if ( CommandRefusal( player, command.Name.ToLowerInvariant(), words[1..] ) is { } refusal ) { player.PluginSay( refusal ); return true; }
		try { command.Handler( new ChatCommand { Player = player, Name = command.Name, Args = words[1..] } ); }
		catch ( Exception e ) { Failed( command.Owner, "/" + command.Name, e ); }
		return true;
	}

	// ------------------------------------------------------------------ minuteries

	internal static void AddTimer( RustPlugin owner, float delay, float interval, Action action ) =>
		_timers.Add( new Timer { Owner = owner, Due = delay, Interval = interval, Action = action } );

	static void RunTimers()
	{
		foreach ( var timer in _timers.Where( t => t.Due ).ToList() )
		{
			if ( timer.Interval > 0f ) timer.Due = timer.Interval;
			else _timers.Remove( timer );
			Call( timer.Owner, "timer", _ => timer.Action() );
		}
	}

	// ------------------------------------------------------------------ settings set by plugins

	const string SettingsBackupFile = Folder + "/data/settings-backup.json";

	/// <summary>Writes a setting for a plugin, after noting its previous value on disk (<see cref="PluginSettings"/>).</summary>
	internal static void SetSetting( GameSettingsCatalog.Setting setting, float value )
	{
		var text = GameSettingsCatalog.Format( setting, value );
		var backups = ReadJson<Dictionary<string, PluginSettings.Backup>>( SettingsBackupFile ) ?? new();
		// not held to the slider: this is what the server gets back when the plugin stops
		var current = GameSettingsCatalog.ParseLive( setting, ConsoleSystem.GetValue( setting.ConVar, null ) );
		// the value as the ConVar will read it back, to recognize it when stopping
		PluginSettings.Record( backups, setting.ConVar, current, GameSettingsCatalog.Parse( setting, text ) );
		WriteJson( SettingsBackupFile, backups );
		ConsoleSystem.SetValue( setting.ConVar, text );
	}

	/// <summary>The current settings, with the original value of those a plugin holds: what a lobby save records.</summary>
	public static Dictionary<string, float> SettingsWithoutPlugins() =>
		PluginSettings.WithoutPlugins( ReadJson<Dictionary<string, PluginSettings.Backup>>( SettingsBackupFile ) ?? new(), ServerConfig.Current(), fresh: !_settingsRead );

	/// <summary>The backup was read since the game started.</summary>
	static bool _settingsRead;
	/// <summary>When the saved ConVars are surely in their file (the engine writes it every 60 s): the settings put back are forgotten.</summary>
	static RealTimeUntil? _settingsSaved;

	/// <summary>Puts back the settings set by plugins (when plugins stop, and in a new game after a sudden stop), except those
	/// the server owner has changed since.</summary>
	/// <param name="only">This setting alone (its plugin stops alone); null: all.</param>
	internal static void RestoreSettings( string only = null )
	{
		var backups = ReadJson<Dictionary<string, PluginSettings.Backup>>( SettingsBackupFile );
		var fresh = !_settingsRead;
		_settingsRead = true;
		if ( backups is null || backups.Count == 0 || (!fresh && backups.Values.All( b => b.Restored )) ) return;
		var current = ServerConfig.Current();
		var mine = only is null ? backups : backups.Where( b => b.Key == only ).ToDictionary( b => b.Key, b => b.Value );
		foreach ( var (conVar, origin) in PluginSettings.Restore( mine, current, fresh ) )
		{
			var setting = GameSettingsCatalog.Settings.First( s => s.ConVar == conVar );
			ConsoleSystem.SetValue( conVar, GameSettingsCatalog.FormatLive( setting, origin ) );
			Log.Info( $"[Plugins] {conVar} back to {GameSettingsCatalog.FormatLive( setting, origin )}" );
		}
		foreach ( var b in mine.Values ) b.Restored = true;
		WriteJson( SettingsBackupFile, backups );
		_settingsSaved = 120f;
	}

	/// <summary>The settings put back two minutes ago no longer need their backup; those a plugin holds keep it.</summary>
	static void ForgetRestored()
	{
		_settingsSaved = null;
		var held = (ReadJson<Dictionary<string, PluginSettings.Backup>>( SettingsBackupFile ) ?? new()).Where( kv => !kv.Value.Restored ).ToDictionary( kv => kv.Key, kv => kv.Value );
		if ( held.Count > 0 ) WriteJson( SettingsBackupFile, held );
		else ForgetSettings();
	}

	/// <summary>Every setting was just set by the host (a lobby's save): what a plugin held before, in another game, no longer counts.</summary>
	internal static void ForgetSettings()
	{
		foreach ( var file in new[] { SettingsBackupFile, SettingsBackupFile + ".new" } )
			if ( FileSystem.Data.FileExists( file ) ) FileSystem.Data.DeleteFile( file );
	}

	// ------------------------------------------------------------------ fichiers

	/// <summary>Default when there is no file, or when it and its <c>.new</c> copy are unreadable (kept as <c>.unreadable</c>, an
	/// error logged: <see cref="WorldSave.ReadCopy{T}"/>).</summary>
	internal static T ReadJson<T>( string path ) => WorldSave.ReadCopy( path, out T value ) ? value : default;

	/// <summary>One of a plugin's own files; null: a name that is not one (a path, what a player typed).</summary>
	internal static string DataFile( string plugin, string name ) => name is { Length: > 0 and <= 64 } && PluginForm.Clean( name ) == name ? $"{Folder}/data/{plugin}/{name}.json" : null;

	internal static List<string> DataFiles( string plugin )
	{
		var folder = $"{Folder}/data/{plugin}";
		if ( !FileSystem.Data.DirectoryExists( folder ) ) return new();
		var names = FileSystem.Data.FindFile( folder, "*.json" ).Where( f => f.EndsWith( ".json", StringComparison.OrdinalIgnoreCase ) ).Select( f => f[..^5] ).Order().ToList();
		foreach ( var name in names.Where( n => DataFile( plugin, n ) is null ) ) Log.Warning( $"[Plugins] {folder}/{name}.json skipped: letters, digits, spaces and . , ' _ - only in its name, 64 at most" );
		return names.Where( n => DataFile( plugin, n ) is not null ).ToList();
	}

	/// <summary>Through a whole <c>.new</c> copy, like the world: a server killed during the write leaves one complete file.</summary>
	internal static void WriteJson<T>( string path, T value )
	{
		if ( value is null ) { Log.Warning( $"[Plugins] {path}: nothing to save, the file stays as it is" ); return; }   // written, it would empty the file
		FileSystem.Data.CreateDirectory( System.IO.Path.GetDirectoryName( path ).Replace( '\\', '/' ) );
		WorldSave.WriteWorld( path, Json.Serialize( value ) );
	}

	// ------------------------------------------------------------------ console

	[ConCmd( "rl_plugins", ConVarFlags.Server, Help = "List the server plugins (data folder: plugins/*.cs)" )]
	public static void CmdList( Connection caller )
	{
		if ( !Networking.IsHost || !(caller is null || caller.IsHost || AdminMenu.IsServerAdmin( caller )) ) return;
		if ( _sources.Count == 0 && _addons.Count == 0 )
		{
			Log.Info( _lobby ? "[Plugins] none: tick them in host lobby > game settings > Plugins"
				: _chosen is null ? $"[Plugins] none: put .cs files in {FileSystem.Data.GetFullPath( Folder )}"
				: $"[Plugins] none: write their names in {FileSystem.Data.GetFullPath( EnabledFile )}, one per line" );
			return;
		}
		foreach ( var name in _sources.Keys )
			Log.Info( $"[Plugins] {name}: {(_running.TryGetValue( name, out var p ) ? Restricted( p ) ? "running, admins only" : "running" : "not loaded, see the warnings when it was read")}" );
		foreach ( var (name, file) in _addons )
			Log.Info( $"[Plugins] {name}: {(_running.TryGetValue( name, out var p ) ? Restricted( p ) ? "running, admins only" : "running" : "not loaded, see the warnings")} (Workshop addon, {file})" );
	}

	[ConCmd( "rl_plugins_reload", ConVarFlags.Server, Help = "Restart every server plugin, or only the one you name: the others go on (new code in a file restarts them all by itself)" )]
	public static void CmdReload( Connection caller, string name = "" )
	{
		if ( !Networking.IsHost || !(caller is null || caller.IsHost || AdminMenu.IsServerAdmin( caller )) ) return;
		if ( AdminRights.IsGuestDeveloper( caller ) ) return;
		if ( string.IsNullOrWhiteSpace( name ) ) { _reloadAll = true; return; }   // the next pass (2 s)
		name = name.Trim();
		if ( name.EndsWith( ".cs", StringComparison.OrdinalIgnoreCase ) ) name = name[..^3];
		var known = _sources.Keys.Concat( _addons.Keys ).FirstOrDefault( n => n.Equals( NowCalled( name ), StringComparison.OrdinalIgnoreCase ) );
		if ( known is null ) { Log.Warning( $"[Plugins] no plugin named {name} on this server, nothing restarted: rl_plugins lists them" ); return; }
		if ( _failed.Contains( known ) ) { Log.Warning( $"[Plugins] {known} does not compile, nothing restarted: fix its file, it is read again by itself" ); return; }
		_again.Add( known );
		_scanNow = true;
	}

	[ConCmd( "rl_plugins_update_packages", ConVarFlags.Server, Help = "Forget the locked revision of a plugin cloud package (or of all of them, without a name): the next server start takes the latest one" )]
	public static void CmdUpdatePackages( Connection caller, string ident = "" )
	{
		if ( !Networking.IsHost || !(caller is null || caller.IsHost || AdminMenu.IsServerAdmin( caller )) ) return;
		if ( AdminRights.IsGuestDeveloper( caller ) ) return;
		var removed = PluginContent.Unlock( ident );
		Log.Info( $"[Plugins] {removed} package revision(s) forgotten in {PluginContent.LockFile}: restart the server to take the latest" );
	}

	/// <summary>Groups and permissions from the server console (also admins in their console): see <see cref="Permissions"/>.</summary>
	[ConCmd( "rl_perm", ConVarFlags.Server, Help = "rl_perm list | show <player|group> | group <name> [parent] | delete <group> | add <player> <group> | remove <player> <group> | grant <group|player> <perm> | revoke <group|player> <perm>" )]
	public static void CmdPerm( Connection caller, string action = "", string a = "", string b = "" )
	{
		if ( !Networking.IsHost || !AdminMenu.IsOwnerAdmin( caller ) ) return;
		// a SteamID (someone offline too), or the one connected player with that whole name: when several match, the
		// SteamID (DASH-10: a copied name must not get the permissions)
		string Who( string s )
		{
			if ( Permissions.IsSteamId( s ) ) return s;
			var online = _scene?.GetAllComponents<RustPlayer>().Select( p => (p.DisplayName, p.SteamId) ).ToList() ?? new();
			var index = WhisperCommand.Pick( online, s, prefix: false );
			if ( index == -2 ) Log.Info( $"[Perm] several players match {s}: use their SteamID" );
			return index >= 0 ? online[index].SteamId : null;
		}
		switch ( action )
		{
			case "list":
				foreach ( var g in Permissions.GroupNames )
				{
					var group = Permissions.Group( g );
					Log.Info( $"[Perm] group {g}{(group.Parent.Length > 0 ? $" (inherits {group.Parent})" : "")}: {string.Join( ", ", group.Perms )}" );
				}
				Log.Info( $"[Perm] declared by plugins: {string.Join( ", ", Permissions.Registered )}" );
				return;
			case "show" when Permissions.Group( a ) is { } shown:
				Log.Info( $"[Perm] {a}: {string.Join( ", ", shown.Perms )}" );
				return;
			case "show" when Who( a ) is { } id:
				var user = Permissions.User( id );
				Log.Info( $"[Perm] {user?.Name} ({id}): groups {string.Join( ", ", Permissions.GroupsOf( id ) )}; own permissions {string.Join( ", ", user?.Perms ?? new() )}" );
				return;
			case "group":
				Log.Info( Permissions.CreateGroup( a, b ) ? $"[Perm] group {a} created" : $"[Perm] group {a} exists already" );
				return;
			case "delete":
				Log.Info( Permissions.DeleteGroup( a ) ? $"[Perm] group {a} deleted" : $"[Perm] no group {a} (default and admin cannot be deleted)" );
				_syncPlayers = true;
				return;
			case "add" when Who( a ) is { } id:
				Log.Info( Permissions.AddToGroup( id, b, _scene?.GetAllComponents<RustPlayer>().FirstOrDefault( p => p.SteamId == id ) is { } who ? who.RealName ?? who.DisplayName : "" )
					? $"[Perm] {Permissions.User( id )?.Name} ({id}) added to {b}" : $"[Perm] no group {b}, or already in it" );
				_syncPlayers = true;   // admin-only commands may show up
				return;
			case "remove" when Who( a ) is { } id:
				Log.Info( Permissions.RemoveFromGroup( id, b ) ? $"[Perm] {id} removed from {b}" : $"[Perm] {id} is not in {b}" );
				_syncPlayers = true;
				return;
			case "grant" or "revoke":
				var target = Permissions.Group( a ) is not null ? a : Who( a ) ?? a;
				var done = action == "grant" ? Permissions.Grant( target, b ) : Permissions.Revoke( target, b );
				Log.Info( done ? $"[Perm] {action} {b} for {target}" : $"[Perm] nothing changed (unknown group or player, or already so)" );
				return;
			default:
				Log.Info( "[Perm] rl_perm list | show <player|group> | group <name> [parent] | delete <group> | add <player> <group> | remove <player> <group> | grant <group|player> <perm> | revoke <group|player> <perm>" );
				return;
		}
	}
}
