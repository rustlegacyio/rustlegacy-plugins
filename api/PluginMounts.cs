namespace RustLegacy;

/// <summary>
/// Paths "mount://hl2/models/x.mdl.vmdl": an asset of a game installed on the machine (s&amp;box mounts), resolved by
/// <see cref="PluginContent.Path"/>. Without the engine, like Sandbox.Mounting.MountUtility: tested by tools/tests/PluginContentTests.
/// </summary>
public static class PluginMounts
{
	const string Prefix = "mount://";

	public static bool IsMount( string asset ) => asset is not null && asset.StartsWith( Prefix, StringComparison.Ordinal );

	/// <summary>The mount's ident ("hl2"), null if there is none.</summary>
	public static string MountName( string asset )
	{
		if ( !IsMount( asset ) ) return null;
		var rest = asset[Prefix.Length..];
		var slash = rest.IndexOf( '/' );
		var name = slash < 0 ? rest : rest[..slash];
		return name.Length == 0 ? null : name;
	}
}
