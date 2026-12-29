namespace RustLegacy;

/// <summary>
/// Server settings a plugin changes (<see cref="RustPlugin.SetSetting"/>): those of the game settings catalogue, except the
/// admin menu. These ConVars are kept from one game to the next: the host keeps the original value on disk and puts it
/// back when the plugins stop, or at the next start after a sudden stop. Without the engine: tools/tests/GameSettingsTests.
/// </summary>
public static class PluginSettings
{
	public sealed class Backup
	{
		public float Origin { get; set; }
		public float PluginValue { get; set; }
		/// <summary>What a plugin had set before that: the saved ConVar may still say it when the host crashes.</summary>
		public float? Earlier { get; set; }
		/// <summary>All the recent ones, the last at the end: a plugin can change a setting several times before the ConVars are written.</summary>
		public List<float> Past { get; set; }
		/// <summary>Put back in memory. The engine writes the saved ConVars once a minute: until then the file still has the plugin's
		/// value, and a crash would make it the host's own, so the entry is kept for a while (<see cref="PluginHost"/>).</summary>
		public bool Restored { get; set; }
	}

	/// <summary>The setting if a plugin can change it, else null (admin menu, hidden settings, unknown name).</summary>
	public static GameSettingsCatalog.Setting Allowed( string conVar ) =>
		GameSettingsCatalog.Settings.FirstOrDefault( s => s.ConVar == conVar && s.Category != GameSettingsCatalog.Cheats );

	/// <summary>Notes a change. The origin is the value before the first plugin, or what the host typed since.</summary>
	public static void Record( Dictionary<string, Backup> backups, string conVar, float current, float pluginValue )
	{
		backups.TryGetValue( conVar, out var b );
		var held = b is { Restored: false } && b.PluginValue == current;
		var past = b is null ? null : (b.Past ?? new()).Where( v => v != b.PluginValue ).Append( b.PluginValue ).TakeLast( 64 ).ToList();
		backups[conVar] = new Backup { Origin = held ? b.Origin : current, PluginValue = pluginValue, Earlier = b?.PluginValue, Past = past };
	}

	/// <summary>Values to put back: the original of each setting that is still what the plugin set. A setting changed since
	/// by the server owner keeps its value. <paramref name="fresh"/>: the first look since the game started, when the ConVars come from their
	/// file and may be a minute behind.</summary>
	public static Dictionary<string, float> Restore( IReadOnlyDictionary<string, Backup> backups, IReadOnlyDictionary<string, float> current, bool fresh = false ) =>
		backups.Where( kv => current.TryGetValue( kv.Key, out var now ) && (now == kv.Value.PluginValue && !kv.Value.Restored
			|| fresh && (now == kv.Value.PluginValue || now == kv.Value.Earlier || kv.Value.Past?.Contains( now ) == true)) )
			.ToDictionary( kv => kv.Key, kv => kv.Value.Origin );

	/// <summary>The settings as the server owner wanted them: those a plugin still holds take their original back. This is what
	/// a lobby save records, otherwise the plugin's value would stay in it after its removal.</summary>
	public static Dictionary<string, float> WithoutPlugins( IReadOnlyDictionary<string, Backup> backups, IReadOnlyDictionary<string, float> current, bool fresh = false )
	{
		var values = current.ToDictionary( kv => kv.Key, kv => kv.Value );
		foreach ( var (conVar, origin) in Restore( backups, current, fresh ) ) values[conVar] = origin;
		return values;
	}
}
