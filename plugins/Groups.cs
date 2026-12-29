// Groups: admins manage the server's groups in game, with a menu or chat commands, instead of the server console
// (rl_perm). /group opens a menu: every player online and, for each group, a button that puts them in it or takes them out.
//   /group add <player> <group>     /group remove <player> <group>     /group create <name> [parent]
//   /group grant <group> <perm>     /group revoke <group> <perm>       /group info [player] (without one: the names of all groups)
// Groups and permissions are shared by every plugin (Kits, Home, ReservedSlots...) and kept in plugins/permissions.json.
// Members of the "admin" group are admins for every plugin: give it only to people you trust.
// Install: copy this file into the server's data folder, plugins/Groups.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class Groups : RustPlugin
{
	public override void OnLoaded()
	{
		CreateGroup( "vip" );
		AddCommand( "group", OnGroup, /*lang*/ "Manage groups and permissions", true, "[add | remove | create | grant | revoke | info]" );
		AddTile( new PluginTile { Label = /*lang*/ "Groups", Command = "/group", Icon = "group", AdminOnly = true, Description = /*lang*/ "Groups and permissions" } );
	}

	/// <summary>A player online by their whole name or a SteamID, online or not.</summary>
	string Who( string s )
	{
		if ( s == "" ) return null;
		if ( s.Length == 17 && s.All( c => char.IsDigit( c ) ) ) return s;
		// anyone can copy a name: two that match, and nobody gets the rights
		var found = new List<string>();
		foreach ( var p in Players ) if ( p.DisplayName.Equals( s, StringComparison.OrdinalIgnoreCase ) ) found.Add( p.SteamId );
		return found.Count == 1 ? found[0] : null;
	}

	/// <summary>Only the server's owner makes admins, as in Admin > Players and rl_perm.</summary>
	bool IsOwner( RustPlayer p ) => AdminMenu.IsOwnerConnection( p.Network.Owner );

	void OnGroup( ChatCommand cmd )
	{
		var me = cmd.Player;
		var action = cmd.Arg( 0 );
		var a = cmd.Args.Length > 1 ? cmd.Args[1] : "";
		var b = cmd.Args.Length > 2 ? cmd.Args[2].ToLowerInvariant() : "";
		if ( action == "" ) { Menu( me ); return; }
		if ( (action == "create" || action == "add" || action == "remove" || action == "grant" || action == "revoke") && (GroupInherits( b, "admin" ) || a.ToLowerInvariant() == "admin" || ((action == "grant" || action == "revoke") && GroupInherits( a.ToLowerInvariant(), "admin" ))) && !IsOwner( me ) ) { Reply( me, /*lang*/ "Only the server owner changes the admin group." ); return; }
		if ( action == "create" ) { Reply( me, CreateGroup( a.ToLowerInvariant(), b ) ? Lang.Msg( "Group <b>{0}</b> created.", a ) : Lang.Msg( "<b>{0}</b> exists already.", a ) ); return; }
		if ( action == "grant" || action == "revoke" )
		{
			var done = action == "grant" ? GrantPermission( a.ToLowerInvariant(), b ) : RevokePermission( a.ToLowerInvariant(), b );
			Reply( me, done ? Lang.Msg( "{0}: <b>{1}</b> for <b>{2}</b>.", Lang.Phrase( action ), b, a ) : /*lang*/ "Nothing changed (unknown group, or already set)." );
			return;
		}
		if ( action == "info" )
		{
			var id = Who( a );
			Reply( me, id != null ? Lang.Msg( "{0}: groups <b>{1}</b>", NameOf( id ), string.Join( ", ", GroupsOf( id ) ) ) : Lang.Msg( "Groups: {0}", string.Join( ", ", AllGroups ) ) );
			return;
		}
		var who = Who( a );
		if ( who == null ) { Reply( me, Lang.Msg( "No player online called <b>{0}</b>, or several: use the SteamID.", a ) ); return; }
		var name = NameOf( who );
		if ( action == "add" ) Reply( me, AddToGroup( who, b ) ? Lang.Msg( "<b>{0}</b> is now in <b>{1}</b>.", name, b ) : Lang.Msg( "No group <b>{0}</b>, or already in it.", b ) );
		else if ( action == "remove" ) Reply( me, RemoveFromGroup( who, b ) ? Lang.Msg( "<b>{0}</b> left <b>{1}</b>.", name, b ) : Lang.Msg( "<b>{0}</b> is not in <b>{1}</b>.", name, b ) );
		else { Menu( me ); return; }
		if ( cmd.Args.Length > 3 && cmd.Args[3] == "menu" ) Menu( me );   // a click in the menu: show it again, updated
	}

	string NameOf( string id ) => FindPlayer( id ) != null ? FindPlayer( id ).DisplayName : id;

	/// <summary>One section per group (default aside): a button per player online, highlighted when they are in it.</summary>
	void Menu( RustPlayer me )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Groups", Icon = "group", Color = "#ffd200", Text = /*lang*/ "Click a player to put them in a group, or take them out. Every plugin uses these groups.", Search = true, KeepOpen = true };
		foreach ( var group in AllGroups )
		{
			if ( group == "default" || (GroupInherits( group, "admin" ) && !IsOwner( me )) ) continue;
			foreach ( var p in Players )
			{
				var inGroup = GroupsOf( p.SteamId ).Contains( group );
				menu.Buttons.Add( new PluginMenuButton
				{
					Group = group, Label = p.DisplayName, Tooltip = p.SteamId, Selected = inGroup, Icon = inGroup ? "check" : "person",
					Command = $"/group {(inGroup ? "remove" : "add")} {p.SteamId} {group} menu",
				} );
			}
		}
		ShowMenu( me, menu );
	}
}
