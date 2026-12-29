namespace RustLegacy;

/// <summary>A group of players (<see cref="Permissions"/>): its permissions and the group it inherits from.</summary>
public sealed class PermissionGroup
{
	public string Parent { get; set; } = "";
	public List<string> Perms { get; set; } = new();
}

/// <summary>One player in <see cref="Permissions"/>: their groups, their own permissions, their last known name.</summary>
public sealed class PermissionUser
{
	public string Name { get; set; } = "";
	public List<string> Groups { get; set; } = new();
	public List<string> Perms { get; set; } = new();
}

public sealed class PermissionBook
{
	public Dictionary<string, PermissionGroup> Groups { get; set; } = new( StringComparer.OrdinalIgnoreCase );
	public Dictionary<string, PermissionUser> Users { get; set; } = new();
}

/// <summary>
/// Groups and permissions shared by every server plugin, like Oxide's: a plugin asks "may this player use kits.vip?",
/// the server owner decides who may, with groups. Kept in <c>plugins/permissions.json</c> of the data folder, managed with
/// <c>rl_perm</c> (server console) or by plugins (Groups.cs gives admins chat commands and a menu).
/// Built in: everyone is in "default"; admins (lobby host, admin claim, Admin > Players, or the "admin" group) have every
/// permission. A permission ending in ".*" grants all those under it ("kits.*"), "*" grants all.
/// </summary>
public static class Permissions
{
	public const string FileName = "plugins/permissions.json";
	public const string DefaultGroup = "default", AdminGroup = "admin";

	static PermissionBook _book;
	static readonly SortedSet<string> _registered = new( StringComparer.OrdinalIgnoreCase );

	static PermissionBook Book
	{
		get
		{
			if ( _book is not null ) return _book;
			// unreadable with its copy: kept as .unreadable and reported (WorldSave.ReadCopy), then empty
			if ( !WorldSave.ReadCopy( FileName, out _book ) ) Log.Warning( $"[Permissions] {FileName} unreadable, starting empty" );
			_book ??= new PermissionBook();
			_book.Groups = new Dictionary<string, PermissionGroup>( _book.Groups ?? new(), StringComparer.OrdinalIgnoreCase );
			_book.Users ??= new();
			foreach ( var name in new[] { DefaultGroup, AdminGroup } ) _book.Groups.TryAdd( name, new PermissionGroup() );
			return _book;
		}
	}

	static void Save()
	{
		FileSystem.Data.CreateDirectory( "plugins" );
		WorldSave.WriteWorld( FileName, Json.Serialize( Book ) );
	}

	/// <summary>Permissions plugins declared (for <c>rl_perm list</c> and menus).</summary>
	public static IEnumerable<string> Registered => _registered;
	public static void Register( string perm ) { if ( !string.IsNullOrWhiteSpace( perm ) ) _registered.Add( perm.Trim() ); }

	public static IEnumerable<string> GroupNames => Book.Groups.Keys.OrderBy( g => g );
	public static PermissionGroup Group( string name ) => Book.Groups.GetValueOrDefault( name ?? "" );
	public static PermissionUser User( string steamId ) => Book.Users.GetValueOrDefault( steamId ?? "" );

	/// <summary>Groups of a player, "default" included, without their parents.</summary>
	public static IEnumerable<string> GroupsOf( string steamId ) =>
		new[] { DefaultGroup }.Concat( User( steamId )?.Groups ?? new() ).Distinct( StringComparer.OrdinalIgnoreCase );

	public static bool InGroup( string steamId, string group )
	{
		if ( string.Equals( group, DefaultGroup, StringComparison.OrdinalIgnoreCase ) ) return true;
		return GroupsOf( steamId ).Any( g => Inherits( g, group ) );   // a "vip" whose parent is "supporter" is in both
	}

	/// <summary>Is this group <paramref name="group"/>, or below it?</summary>
	public static bool Inherits( string name, string group )
	{
		for ( var depth = 0; !string.IsNullOrEmpty( name ) && depth < 16; name = Group( name )?.Parent, depth++ )
			if ( string.Equals( name, group, StringComparison.OrdinalIgnoreCase ) ) return true;
		return false;
	}

	/// <summary>Does this player have <paramref name="perm"/>? <paramref name="isAdmin"/>: has every permission.</summary>
	public static bool Has( string steamId, string perm, bool isAdmin )
	{
		if ( isAdmin || InGroup( steamId, AdminGroup ) ) return true;
		if ( Matches( User( steamId )?.Perms, perm ) ) return true;
		foreach ( var g in GroupsOf( steamId ) )
			for ( var (cur, depth) = (g, 0); !string.IsNullOrEmpty( cur ) && depth < 16; cur = Group( cur )?.Parent, depth++ )
				if ( Matches( Group( cur )?.Perms, perm ) ) return true;
		return false;
	}

	static bool Matches( List<string> perms, string perm )
	{
		if ( perms is null || string.IsNullOrEmpty( perm ) ) return false;
		foreach ( var p in perms )
		{
			if ( p == "*" || string.Equals( p, perm, StringComparison.OrdinalIgnoreCase ) ) return true;
			if ( p.EndsWith( ".*" ) && perm.StartsWith( p[..^1], StringComparison.OrdinalIgnoreCase ) ) return true;
		}
		return false;
	}

	// ------------------------------------------------------------------ changes (saved at once)

	/// <summary>Creates a group if it does not exist; returns false if it existed.</summary>
	public static bool CreateGroup( string name, string parent = "" )
	{
		name = name?.Trim().ToLowerInvariant();   // before the test: "vip " would replace "vip" by an empty group
		if ( string.IsNullOrEmpty( name ) || Book.Groups.ContainsKey( name ) ) return false;
		Book.Groups[name] = new PermissionGroup { Parent = parent ?? "" };
		Save();
		return true;
	}

	/// <summary>Deletes a group and takes its members out ("default" and "admin" stay).</summary>
	public static bool DeleteGroup( string name )
	{
		if ( name is null || name.Equals( DefaultGroup, StringComparison.OrdinalIgnoreCase ) || name.Equals( AdminGroup, StringComparison.OrdinalIgnoreCase ) ) return false;
		if ( Group( name ) is not { } gone ) return false;
		Book.Groups.Remove( name );
		// the groups below move up to its parent: a later group of the same name must not get them back
		foreach ( var child in Book.Groups.Values )
			if ( string.Equals( child.Parent, name, StringComparison.OrdinalIgnoreCase ) ) child.Parent = gone.Parent ?? "";
		foreach ( var user in Book.Users.Values ) user.Groups.RemoveAll( g => g.Equals( name, StringComparison.OrdinalIgnoreCase ) );
		Save();
		return true;
	}

	public static bool AddToGroup( string steamId, string group, string name = "" )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) || Group( group ) is null ) return false;
		var user = Book.Users.GetValueOrDefault( steamId ) ?? (Book.Users[steamId] = new PermissionUser());
		if ( !string.IsNullOrEmpty( name ) ) user.Name = name;
		if ( user.Groups.Contains( group, StringComparer.OrdinalIgnoreCase ) ) return false;
		user.Groups.Add( group.ToLowerInvariant() );
		Save();
		return true;
	}

	public static bool RemoveFromGroup( string steamId, string group )
	{
		if ( User( steamId ) is not { } user || user.Groups.RemoveAll( g => string.Equals( g, group, StringComparison.OrdinalIgnoreCase ) ) == 0 ) return false;
		Save();
		return true;
	}

	/// <summary>Grants a permission to a group (<paramref name="target"/> is a group name) or to a player (a SteamID).</summary>
	public static bool Grant( string target, string perm )
	{
		if ( string.IsNullOrWhiteSpace( perm ) || PermsOf( target, create: true ) is not { } perms ) return false;
		if ( perms.Contains( perm, StringComparer.OrdinalIgnoreCase ) ) return false;
		perms.Add( perm.Trim() );
		Save();
		return true;
	}

	public static bool Revoke( string target, string perm )
	{
		if ( PermsOf( target, create: false ) is not { } perms || perms.RemoveAll( p => string.Equals( p, perm, StringComparison.OrdinalIgnoreCase ) ) == 0 ) return false;
		Save();
		return true;
	}

	static List<string> PermsOf( string target, bool create )
	{
		if ( Group( target ) is { } group ) return group.Perms;
		if ( !IsSteamId( target ) ) return null;
		if ( User( target ) is { } user ) return user.Perms;
		return create ? (Book.Users[target] = new PermissionUser()).Perms : null;
	}

	public static bool IsSteamId( string s ) => s is { Length: 17 } && s.All( char.IsDigit );

	/// <summary>Remembers the name of a known player (rl_perm shows names next to SteamIDs).</summary>
	public static void Seen( string steamId, string name )
	{
		if ( User( steamId ) is { } user && user.Name != name ) { user.Name = name; Save(); }
	}

	/// <summary>End of a hosted game: read the file again next time (an owner may have edited it).</summary>
	public static void Forget() => _book = null;
}
