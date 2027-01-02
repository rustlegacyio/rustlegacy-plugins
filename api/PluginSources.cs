namespace RustLegacy;

/// <summary>
/// Which plugins run, and where each comes from: a file of the data folder, a plugin that comes with the game
/// (<c>BundledPlugins</c>), or a <see cref="RustPlugin"/> class of a Workshop addon's <c>.server.csx</c>, named
/// after its class. Pure logic, tested in tools/tests/PluginContentTests.
/// </summary>
public static class PluginSources
{
	public enum Origin { Folder, Bundled, Addon }

	/// <param name="chosen">Names ticked for a lobby's save, or those of enabled.txt; null (no enabled.txt): all the
	/// files of the folder and all the addons' plugins, never a bundled plugin.</param>
	/// <returns>The plugins to start. A name found in several places runs from the first: folder, bundled, addon.</returns>
	public static Dictionary<string, Origin> Pick( IEnumerable<string> folder, IEnumerable<string> bundled, IEnumerable<string> addons, IReadOnlySet<string> chosen )
	{
		var picked = new Dictionary<string, Origin>( StringComparer.OrdinalIgnoreCase );
		void Add( IEnumerable<string> names, Origin origin, bool onlyChosen )
		{
			foreach ( var name in names )
				if ( chosen is null ? !onlyChosen : chosen.Contains( name ) ) picked.TryAdd( name, origin );
		}
		Add( folder, Origin.Folder, false );
		Add( bundled, Origin.Bundled, true );
		Add( addons, Origin.Addon, false );
		return picked;
	}

	/// <summary>List chosen after a click in Admin > SERVER > Plugins: the previous one (null, no enabled.txt: what then
	/// runs, the whole folder and all the addons), plus or minus this name.</summary>
	public static HashSet<string> Toggle( IReadOnlySet<string> chosen, IEnumerable<string> folder, IEnumerable<string> addons, string name, bool on )
	{
		var names = new HashSet<string>( chosen ?? folder.Concat( addons ), StringComparer.OrdinalIgnoreCase );
		if ( on ) names.Add( name );
		else names.Remove( name );
		return names;
	}

	/// <summary>What a pass has to do, by plugin name: <paramref name="Stop"/> these, <paramref name="Load"/> new code for these, then
	/// <paramref name="Start"/> these, whose code is already in the engine.</summary>
	public sealed record Plan( List<string> Stop, List<string> Load, List<string> Start )
	{
		public bool Nothing => Stop.Count + Load.Count + Start.Count == 0;
	}

	/// <summary>Compares the files of this pass with those of the last one. The engine puts all the scripts in one assembly: publishing one kills the
	/// callbacks (commands, timers) of all the others (measured, docs/moteur-sbox.md), so what needs no new code is told apart.</summary>
	/// <param name="files">Name → source now.</param>
	/// <param name="seen">Name → source at the last pass, those that do not compile included.</param>
	/// <param name="published">Name → source the engine holds, those of stopped plugins included.</param>
	/// <param name="again">Plugins to restart as they are (rl_plugins_reload Name).</param>
	public static Plan Compare( IReadOnlyDictionary<string, string> files, IReadOnlyDictionary<string, string> seen, IReadOnlyDictionary<string, string> published, IEnumerable<string> again )
	{
		static bool Same( IReadOnlyDictionary<string, string> known, KeyValuePair<string, string> file ) => known.TryGetValue( file.Key, out var source ) && source == file.Value;
		var changed = files.Where( f => !Same( seen, f ) ).ToList();
		var gone = seen.Keys.Where( n => !files.ContainsKey( n ) ).ToList();
		var restart = again.Where( n => !changed.Any( c => c.Key.Equals( n, StringComparison.OrdinalIgnoreCase ) ) && !gone.Contains( n, StringComparer.OrdinalIgnoreCase ) ).ToList();
		return new( gone.Concat( changed.Select( c => c.Key ).Where( seen.ContainsKey ) ).Concat( restart ).ToList(),
			changed.Where( c => !Same( published, c ) ).Select( c => c.Key ).ToList(),
			changed.Where( c => Same( published, c ) ).Select( c => c.Key ).Concat( restart ).ToList() );
	}

	/// <summary>Whether <paramref name="plan"/> may touch its own plugins only: all the code to load has errors, which the engine refuses without
	/// publishing. <paramref name="why"/>: the plugin whose new code restarts them all.</summary>
	public static bool Alone( Plan plan, IReadOnlyDictionary<string, string> files, IReadOnlyDictionary<string, string> published, Func<string, bool> hasErrors, out string why )
	{
		why = null;
		if ( plan.Load.Count == 0 ) return true;
		// with a stopped plugin's script still in the engine, a class that moved to another file would be refused as declared twice
		why = published.Keys.Any( n => !files.ContainsKey( n ) ) ? plan.Load[0] : plan.Load.FirstOrDefault( n => !hasErrors( files[n] ) );
		return why is null;
	}

	/// <summary>Loads as many of <paramref name="names"/> as it can in one go: the engine refuses them all for one that does not compile, and names only
	/// that one, so it is left out and the others are tried again.</summary>
	/// <param name="load">Tries these names together: whether they are in, and if not the one to leave out, null when nobody knows.</param>
	/// <returns>The names that are in; empty when it gave up, and nothing was loaded.</returns>
	public static HashSet<string> Together( IEnumerable<string> names, Func<IReadOnlySet<string>, (bool Loaded, string Broken)> load )
	{
		const int tries = 6;
		var left = new HashSet<string>( names, StringComparer.OrdinalIgnoreCase );
		for ( var i = 0; i < tries && left.Count > 0; i++ )
		{
			var (loaded, broken) = load( left );
			if ( loaded ) return left;
			if ( broken is null || !left.Remove( broken ) ) break;
		}
		return new( StringComparer.OrdinalIgnoreCase );
	}

	/// <summary>Chosen addon plugins (name → script) the TypeLibrary still shows after the publications of a pass
	/// (<paramref name="now"/>): a script removed for a duplicate takes its classes with it. This is the state the next pass
	/// will find; comparing it with anything else would restart everything at each pass.</summary>
	public static Dictionary<string, string> Settled( IReadOnlyDictionary<string, string> chosen, IReadOnlyDictionary<string, string> now ) =>
		chosen.Where( a => now.TryGetValue( a.Key, out var file ) && file == a.Value )
			.ToDictionary( a => a.Key, a => a.Value, StringComparer.OrdinalIgnoreCase );
}
