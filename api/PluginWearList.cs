using System.Text.Json;

namespace RustLegacy;

/// <summary>A model a server plugin hangs on a player's body (<see cref="RustPlugin.AttachModel"/>).</summary>
public sealed class PluginWearPiece
{
	/// <summary>Handle the plugin got back, unique on this player.</summary>
	public int Id { get; set; }
	/// <summary>Plugin that put it on: only that one takes it off.</summary>
	public string Plugin { get; set; } = "";
	public string Model { get; set; } = "";
	public string Material { get; set; } = "";
	/// <summary>"#rrggbb", empty: none.</summary>
	public string Tint { get; set; } = "";
	/// <summary>Empty: merged on the body's bones (hair, clothes). A bone name: stuck to that bone as it is (a hat, a mask).</summary>
	public string Bone { get; set; } = "";
	public bool KeepOnDeath { get; set; }
}

/// <summary>
/// The list of <see cref="PluginWearPiece"/> a player wears, as the JSON the host syncs (<see cref="RustPlayer.PluginWorn"/>), and the checks on what a
/// plugin passes. Without the engine: tested by tools/tests/PluginContentTests.
/// </summary>
public static class PluginWearList
{
	/// <summary>Models a player can wear at once, all plugins together: each is drawn by every client.</summary>
	public const int Max = 8;

	public static List<PluginWearPiece> Parse( string json )
	{
		if ( string.IsNullOrEmpty( json ) ) return new();
		try { return JsonSerializer.Deserialize<List<PluginWearPiece>>( json ) ?? new(); }
		catch ( JsonException ) { return new(); }
	}

	/// <summary>null for an empty list: nothing synced, nothing built.</summary>
	public static string Write( List<PluginWearPiece> list ) => list is { Count: > 0 } ? JsonSerializer.Serialize( list ) : null;

	/// <summary>The list with <paramref name="piece"/> added under a new <paramref name="id"/>; unchanged and 0 when it is full.</summary>
	public static string Add( string json, PluginWearPiece piece, out int id )
	{
		var list = Parse( json );
		if ( list.Count >= Max ) { id = 0; return json; }
		id = piece.Id = list.Count == 0 ? 1 : list.Max( p => p.Id ) + 1;
		list.Add( piece );
		return Write( list );
	}

	public static string Remove( string json, Func<PluginWearPiece, bool> which )
	{
		var list = Parse( json );
		return list.RemoveAll( p => which( p ) ) == 0 ? json : Write( list );
	}

	/// <summary>A path of the game or an addon ("models/x.vmdl"), a package of sbox.game ("org.ident", "org.ident#12") or "mount://game/x.vmdl";
	/// never a file outside the mounted content.</summary>
	public static bool IsAsset( string path, string extension )
	{
		if ( string.IsNullOrWhiteSpace( path ) ) return false;
		path = path.Trim();
		if ( path.Length > 200 || path.Contains( ".." ) || path.Contains( '\\' ) ) return false;
		if ( PackageLock.IsPackage( path ) ) return true;
		var rest = PluginMounts.IsMount( path ) ? path["mount://".Length..] : path;
		return !rest.Contains( ':' ) && !rest.StartsWith( '/' ) && path.EndsWith( extension, StringComparison.OrdinalIgnoreCase );
	}

	/// <summary>Empty (merged on the body), or a bone name.</summary>
	public static bool IsBone( string name ) => string.IsNullOrEmpty( name )
		|| name.Length <= 64 && name.All( c => char.IsAsciiLetterOrDigit( c ) || c is '_' or '-' or '.' );

	/// <summary>"#rgb" or "#rrggbb", or empty.</summary>
	public static bool IsTint( string tint ) => string.IsNullOrEmpty( tint )
		|| tint.Length is 4 or 7 && tint[0] == '#' && tint.Skip( 1 ).All( char.IsAsciiHexDigit );
}
