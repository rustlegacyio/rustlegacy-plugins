// Groups: admins manage the server's groups in game, with a menu or chat commands, instead of the server console
// (rl_perm). /group opens a menu: every player online and, for each group, a button that puts them in it or takes them out.
//   /group add <player> <group>     /group remove <player> <group>     /group create <name> [parent]
//   /group grant <group> <perm>     /group revoke <group> <perm>       /group info <player|group>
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
		AddCommand( "group", OnGroup, "Manage groups and permissions", true, "[add | remove | create | grant | revoke | info]" );
	}

	/// <summary>A player online by name (start of it) or a SteamID, online or not.</summary>
	string Who( string s )
	{
		var p = FindPlayer( s );
		if ( p != null ) return p.SteamId;
		return s.Length == 17 ? s : null;
	}

	void OnGroup( ChatCommand cmd )
	{
		var me = cmd.Player;
		var action = cmd.Arg( 0 );
		var a = cmd.Args.Length > 1 ? cmd.Args[1] : "";
		var b = cmd.Args.Length > 2 ? cmd.Args[2].ToLowerInvariant() : "";
		if ( action == "" ) { Menu( me ); return; }
		if ( action == "create" ) { Reply( me, CreateGroup( a.ToLowerInvariant(), b ) ? $"Group <b>{a}</b> created." : $"<b>{a}</b> exists already." ); return; }
		if ( action == "grant" || action == "revoke" )
		{
			var done = action == "grant" ? GrantPermission( a.ToLowerInvariant(), b ) : RevokePermission( a.ToLowerInvariant(), b );
			Reply( me, done ? $"{action}: <b>{b}</b> for <b>{a}</b>." : "Nothing changed (unknown group, or already so)." );
			return;
		}
		if ( action == "info" )
		{
			var id = Who( a );
			Reply( me, id != null ? $"{a}: groups <b>{string.Join( ", ", GroupsOf( id ) )}</b>" : $"Groups: {string.Join( ", ", AllGroups )}" );
			return;
		}
		var who = Who( a );
		if ( who == null ) { Reply( me, $"Nobody called <b>{a}</b> online." ); return; }
		var name = FindPlayer( who ) != null ? FindPlayer( who ).DisplayName : a;
		if ( action == "add" ) Reply( me, AddToGroup( who, b ) ? $"<b>{name}</b> is now in <b>{b}</b>." : $"No group <b>{b}</b>, or already in it." );
		else if ( action == "remove" ) Reply( me, RemoveFromGroup( who, b ) ? $"<b>{name}</b> left <b>{b}</b>." : $"<b>{name}</b> is not in <b>{b}</b>." );
		else { Menu( me ); return; }
		if ( cmd.Args.Length > 3 && cmd.Args[3] == "menu" ) Menu( me );   // a click in the menu: show it again, updated
	}

	/// <summary>One section per group (default aside): a button per player online, highlighted when they are in it.</summary>
	void Menu( RustPlayer me )
	{
		var menu = new PluginMenu { Title = "Groups", Text = "Click a player to put them in the group, or take them out. Shared by every plugin: Kits, Home, ReservedSlots...", KeepOpen = true };
		foreach ( var group in AllGroups )
		{
			if ( group == "default" ) continue;
			foreach ( var p in Players )
			{
				var inGroup = GroupsOf( p.SteamId ).Contains( group );
				menu.Buttons.Add( new PluginMenuButton
				{
					Group = group, Label = p.DisplayName, Selected = inGroup,
					Command = $"/group {(inGroup ? "remove" : "add")} {p.SteamId} {group} menu",
				} );
			}
		}
		ShowMenu( me, menu );
	}
}
