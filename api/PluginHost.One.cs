namespace RustLegacy;

/// <summary>
/// One plugin stopped or started while the others go on: their timers, commands, HUD and memory are not touched. Only possible without
/// publishing a script (see <see cref="PluginHost"/>): <c>rl_plugins_reload Name</c>, a plugin turned off or on again, a file that does
/// not compile. What is given to a player under the plugin's name goes by that name; a state that only one plugin can hold (a frozen player, a
/// setting) is written down by <see cref="Hold"/>.
/// </summary>
public sealed partial class PluginHost
{
	/// <summary>Who holds each shared state now, and how to give it back. The key is the player, null for the whole server, and the state.</summary>
	[Sandbox.SkipHotload]
	static readonly Dictionary<(RustPlayer Player, string State), (string Plugin, Action Undo)> _held = new();

	/// <summary>This plugin just set a state that has one value for everybody: <paramref name="undo"/> runs when it stops alone. When all the
	/// plugins stop, <see cref="StopAll"/> resets everything without it.
	/// shortcut: the last plugin to speak holds it, and the game's own value comes back, not what another plugin had set before; keep a stack of values when
	/// two plugins really share a state.</summary>
	internal static void Hold( RustPlugin plugin, RustPlayer player, string state, Action undo )
	{
		// a new entry: those of the players who left go, or they would stay in memory until the plugins stop
		if ( !_held.ContainsKey( (player, state) ) )
			foreach ( var gone in _held.Keys.Where( k => k.Player is not null && !k.Player.IsValid() ).ToList() ) _held.Remove( gone );
		_held[(player, state)] = (plugin.Name, undo);
	}

	/// <summary>The state of <see cref="RustPlugin.SetFly"/>.</summary>
	internal const string Flight = "fly";
	/// <summary>Before the item, that of <see cref="RustPlugin.SetItemCooldown"/>.</summary>
	internal const string Wait = "wait ";

	internal static void Release( RustPlayer player, string state ) => _held.Remove( (player, state) );

	/// <summary>Restarts what <paramref name="plan"/> says without publishing a script. False: that is not possible, every plugin must restart.</summary>
	static bool ScanSome( PluginSources.Plan plan, Dictionary<string, string> files )
	{
		if ( !PluginSources.Alone( plan, files, _published, HasErrors, out var why ) )
		{
			Log.Info( $"[Plugins] {why}: new code, every plugin restarts (s&box replaces all the scripts at once)" );
			return false;
		}
		RustPlayer.PluginRestarts = true;
		try
		{
			foreach ( var name in plan.Stop ) StopOne( name );
			foreach ( var name in plan.Load )
			{
				var result = Game.Scripting.LoadFile( ScriptName( name ), files[name] );
				_sources[name] = files[name];
				if ( result.Success || result.Published )   // no error after all: the others' callbacks are dead
				{
					_published[name] = files[name];
					_failed.Remove( name );
					return false;
				}
				foreach ( var d in result.Diagnostics ) Log.Warning( $"[Plugins] {d}" );
				_failed.Add( name );
				Log.Warning( $"[Plugins] {name} not loaded, the other plugins go on: fix the errors above, the file is read again when it changes" );
			}
			foreach ( var name in plan.Stop.Where( n => !files.ContainsKey( n ) && !_addons.ContainsKey( n ) ) )
			{
				// its script stays in the engine, asleep: taking it out would be a publication
				_sources.Remove( name );
				_failed.Remove( name );
				Log.Info( $"[Plugins] {name} removed" );
			}
			foreach ( var name in plan.Start )
			{
				if ( files.TryGetValue( name, out var source ) ) _sources[name] = source;
				_failed.Remove( name );
				Start( name, _addons.GetValueOrDefault( name ) ?? ScriptName( name ) );
			}
		}
		catch ( InvalidOperationException ) { return false; }   // scripts refused in this game: the whole pass says so
		finally { RustPlayer.PluginRestarts = false; }
		foreach ( var player in _scene?.GetAllComponents<RustPlayer>() ?? Enumerable.Empty<RustPlayer>() ) player.CapVitals();
		_syncPlayers = true;
		return true;
	}

	/// <summary>The engine finds errors in this source, without publishing anything. In doubt (it throws on some plugins that compile), no: they all restart.</summary>
	static bool HasErrors( string source )
	{
		try { return Game.Scripting.Analyze( source ).Diagnostics.Any( d => d.Severity == Script.DiagnosticSeverity.Error ); }
		catch ( Exception ) { return false; }
	}

	/// <summary>What <see cref="StopAll"/> does, for one plugin.</summary>
	static void StopOne( string name )
	{
		if ( !_running.TryGetValue( name, out var plugin ) ) return;
		if ( plugin is null || !_scene.IsValid() ) { _running.Remove( name ); return; }
		name = plugin.Name;
		var players = _scene.GetAllComponents<RustPlayer>().Where( p => p.IsValid() ).ToList();
		foreach ( var box in _scene.GetAllComponents<PluginBox>().Where( b => b.Plugin == name ).ToList() ) box.Close();   // it hears the last change
		_changing = true;
		Call( plugin, "OnUnloaded", p => p.OnUnloaded() );
		_changing = false;
		ApLink.Close( plugin );
		PluginRoom.CloseAll( plugin );   // the players are back before their states are
		PluginChannel.Forget( plugin );
		_running.Remove( name );
		_commands.RemoveAll( c => c.Owner == plugin );
		_timers.RemoveAll( t => t.Owner == plugin );
		_themes.RemoveAll( t => t.Owner == plugin );
		_tiles.RemoveAll( t => t.Owner == plugin );
		if ( _home.Owner == plugin ) _home = default;
		_playerActions.RemoveAll( a => a.Owner == plugin );
		_games.RemoveAll( g => g.Owner == plugin );
		foreach ( var match in _invited.Keys.Where( k => k.StartsWith( name + " " ) ).ToList() ) _invited.Remove( match );
		PluginEmojis.Forget( plugin );
		PluginVehicles.Unload( name );
		MetabolismRules.Current.Reset( name );
		foreach ( var (key, held) in _held.Where( h => h.Value.Plugin == name ).ToList() )
		{
			_held.Remove( key );
			if ( key.Player is null || key.Player.IsValid() ) Call( plugin, key.State, _ => held.Undo() );
		}
		foreach ( var player in players ) player.ForgetPlugin( name );
		foreach ( var prop in _scene.GetAllComponents<PluginProp>().Where( p => p.Plugin == name ).ToList() )
		{
			if ( prop.HoldPoint == "body" )   // a disguise: whoever is in it shows their body again
			{
				if ( players.FirstOrDefault( p => p.GameObject.Id.ToString() == prop.Holder ) is { } player ) player.Disguised = false;
				else if ( _scene.GetAllComponents<HostileBot>().FirstOrDefault( b => b.GameObject.Id.ToString() == prop.Holder ) is { } bot ) bot.Disguised = false;
			}
			prop.GameObject.Destroy();
		}
		foreach ( var lit in _scene.GetAllComponents<DeployableObject>().Where( o => o.LightBy == name ).ToList() ) { lit.LightColor = ""; lit.LightBy = null; }
		foreach ( var zone in _scene.GetAllComponents<PluginZone>().Where( z => z.Plugin == name ).ToList() ) zone.GameObject.Destroy();
		foreach ( var mob in _scene.GetAllComponents<Animal>().Where( a => a.SpawnedBy == name && !string.IsNullOrEmpty( a.CustomSpecies ) ).ToList() ) mob.GameObject.Destroy();
		foreach ( var bot in _scene.GetAllComponents<HostileBot>().Where( b => b.SpawnedBy == name && b.Squad is null ).ToList() ) bot.GameObject.Destroy();
		Log.Info( $"[Plugins] {name} stopped" );
	}
}
