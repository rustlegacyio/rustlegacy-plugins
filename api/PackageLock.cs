namespace RustLegacy;

/// <summary>
/// Lock of the cloud packages of plugins (<see cref="PluginContent"/>): "org.ident" is mounted at the revision the host noted
/// in plugins/packages.json, "org.ident#123" at the one written. Without the engine: tested by tools/tests/PluginContentTests.
/// </summary>
public static class PackageLock
{
	/// <summary>"org.ident" or "org.ident#123", and not the path of an asset or a mount://.</summary>
	public static bool IsPackage( string asset )
	{
		if ( string.IsNullOrEmpty( asset ) || asset.Contains( '/' ) ) return false;
		var hash = asset.IndexOf( '#' );
		var ident = hash < 0 ? asset : asset[..hash];
		return ident.Count( c => c == '.' ) == 1 && (hash < 0 || long.TryParse( asset[(hash + 1)..], out _ ));
	}

	/// <summary>Ident in lower case and the revision written (null without "#").</summary>
	public static (string Ident, long? Revision) Split( string asset )
	{
		var hash = asset.IndexOf( '#' );
		if ( hash < 0 ) return (asset.ToLowerInvariant(), null);
		return (asset[..hash].ToLowerInvariant(), long.TryParse( asset[(hash + 1)..], out var rev ) ? rev : null);
	}

	/// <summary>Versioned ident to mount: the revision written, else the lock's, else null (the host has not noted it yet).</summary>
	public static string Resolve( string asset, IReadOnlyDictionary<string, long> locked )
	{
		var (ident, revision) = Split( asset );
		if ( revision is not null ) return $"{ident}#{revision}";
		return locked.TryGetValue( ident, out var rev ) ? $"{ident}#{rev}" : null;
	}

	/// <summary>Package types without code: the others (library, addon, game...) would have their code compiled on every client.</summary>
	public static bool IsContentType( string typeName ) => typeName?.ToLowerInvariant() is "model" or "material" or "sound" or "vsnd";   // vsnd: a bare sound file
}
