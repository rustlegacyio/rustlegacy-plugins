namespace RustLegacy;

/// <summary>
/// The plugin menu (P, or /plugins), built by the host for each player: the plugins' tiles with their live notes, and for a plugin
/// without any a tile that lists its commands, so every plugin is in it. Also what E held on a player offers.
/// </summary>
public sealed partial class PluginHost
{
	static readonly List<(RustPlugin Owner, PluginTile Tile)> _tiles = new();
	static readonly List<(RustPlugin Owner, string Line, bool AdminOnly)> _playerActions = new();
	/// <summary>What P opens instead of the tiles.</summary>
	static (RustPlugin Owner, string Command) _home;

	internal static void SetHome( RustPlugin owner, string command )
	{
		if ( !string.IsNullOrWhiteSpace( command ) ) _home = (owner, command.Trim());
		else if ( _home.Owner == owner ) _home = default;
	}

	/// <summary>False: no plugin has put a window there, or not for them.</summary>
	internal static bool OpenHome( RustPlayer player )
	{
		if ( _home.Owner is not { } owner || !CanUse( owner, player ) || !TryRunCommand( player, _home.Command ) ) return false;
		ActivityLog.Write( "COMMAND", player, _home.Command );
		return true;
	}

	internal static void AddTile( RustPlugin owner, PluginTile tile )
	{
		if ( tile is null || string.IsNullOrWhiteSpace( tile.Label ) || string.IsNullOrWhiteSpace( tile.Command ) ) return;
		tile.Plugin = owner.Name;
		_tiles.RemoveAll( t => t.Owner == owner && t.Tile.Label == tile.Label );
		_tiles.Add( (owner, tile) );
		_syncPlayers = true;
	}

	internal static void SetTilePlace( RustPlugin owner, Vector3? position )
	{
		var tile = _tiles.FirstOrDefault( t => t.Owner == owner ).Tile;
		if ( tile is null || tile.Place == position ) return;
		tile.Place = position;
		_syncPlayers = true;
	}

	internal static void AddPlayerAction( RustPlugin owner, string label, string command, string icon, bool adminOnly )
	{
		var line = new PluginPlayerAction( label, command, icon ).ToSync();
		_playerActions.RemoveAll( a => a.Owner == owner && PluginPlayerAction.Parse( a.Line ).Label == label );
		_playerActions.Add( (owner, line, adminOnly) );
		_syncPlayers = true;
	}

	static void ClearTiles()
	{
		_tiles.Clear();
		_playerActions.Clear();
		_home = default;
	}

	internal static List<PluginTile> TilesOf( RustPlayer player ) => _tiles
		.Where( t => CanUse( t.Owner, player ) && (!t.Tile.AdminOnly || IsAdmin( player ) || (t.Tile.Permission != "" && HasPermission( player.SteamId, t.Tile.Permission ))) ).Select( t => t.Tile ).ToList();

	static IEnumerable<Command> CommandsOf( RustPlayer player ) => _commands.Where( c => (!c.AdminOnly || IsAdmin( player )) && CanUse( c.Owner, player ) );

	/// <summary>What <see cref="SyncPlayers"/> writes for this menu: whether there is one, the places on the map, the actions on a player.</summary>
	static void SyncTiles( RustPlayer player )
	{
		player.HasPluginMenu = CommandsOf( player ).Any();
		Write( player.PluginActions, _playerActions.Where( a => CanUse( a.Owner, player ) && (!a.AdminOnly || IsAdmin( player )) ).Select( a => a.Line ).ToList() );
		Write( player.PluginPlaces, TilesOf( player ).Where( t => t.Place is not null ).Select( t => "tile." + PluginTiles.Key( t ) + "\t" + Json.Serialize( new PluginMapIcon
		{
			Icon = t.Icon, Label = _tiles.First( o => o.Tile == t ).Owner.Translated( player, t.Label ), Size = 22f, Edge = false, Command = t.Command, At = FormattableString.Invariant( $"{t.Place.Value.x:0},{t.Place.Value.y:0}" ),
		} ) ).ToList() );
	}

	static void Write( NetList<string> list, List<string> lines )
	{
		if ( lines.SequenceEqual( list ) ) return;
		list.Clear();
		foreach ( var line in lines ) list.Add( line );
	}

	/// <summary>Sends the menu to this player; <paramref name="refresh"/>: only its notes, if it is still on their screen.</summary>
	internal static void ShowTiles( RustPlayer player, string pins, bool refresh )
	{
		var tiles = TilesOf( player );
		var notes = new Dictionary<string, string>();
		foreach ( var (owner, tile) in _tiles.Where( t => tiles.Contains( t.Tile ) ).DistinctBy( t => t.Owner ).ToList() )
		{
			try { notes[PluginTiles.Key( tile )] = owner.TileNote( player ) ?? ""; }
			catch ( Exception e ) { Failed( owner, "TileNote", e ); }
		}
		// Only the tiles this player sees count: a plugin whose tiles are all for admins still lists its public commands.
		foreach ( var owner in CommandsOf( player ).Select( c => c.Owner ).Distinct().Where( o => _tiles.All( t => t.Owner != o || !tiles.Contains( t.Tile ) ) ).ToList() )
			tiles.Add( new PluginTile { Label = owner.Name, Plugin = owner.Name, Command = $"/{PluginTiles.Command} {owner.Name}", Description = owner.Translated( player, About( owner ) ),
				AdminOnly = CommandsOf( player ).Where( c => c.Owner == owner ).All( c => c.AdminOnly ) } );

		var menu = new PluginMenu { Title = PluginTiles.Title, Icon = "apps", Wide = true, Rows = true, Refresh = refresh, Search = tiles.Count > 12, Footer = /*lang*/ "Right click to pin what you use most." };
		if ( tiles.Count == 0 ) { menu.Text = /*lang*/ "This server's plugins have nothing to open."; menu.Footer = ""; }
		foreach ( var (heading, tile) in PluginTiles.Sort( tiles, pins ) )
		{
			var owner = _tiles.FirstOrDefault( t => t.Tile == tile ).Owner;
			string Read( string text ) => owner?.Translated( player, text ) ?? text;
			menu.Buttons.Add( new PluginMenuButton { Group = heading, Label = Read( tile.Label ), Icon = tile.Icon, Command = tile.Command, Description = Read( tile.Description ), Pin = PluginTiles.Key( tile ), Note = notes.GetValueOrDefault( PluginTiles.Key( tile ), "" ) } );
		}
		if ( tiles.Count > 6 )
			foreach ( var heading in menu.Buttons.Select( b => b.Group ).Distinct() ) menu.Filters.Add( new PluginTag { Text = heading, Icon = PluginTiles.IconOf( heading ) } );
		player.ShowPluginMenu( Json.Serialize( menu ) );
	}

	/// <summary>"/plugins", or "/plugins Name": that plugin's commands, a click runs those that need no word after them.</summary>
	static void OnTilesCommand( RustPlayer player, string name )
	{
		var commands = CommandsOf( player ).Where( c => c.Owner.Name.Equals( name, StringComparison.OrdinalIgnoreCase ) ).ToList();
		if ( commands.Count == 0 ) { player.OpenPluginMenu(); return; }
		var menu = new PluginMenu { Title = commands[0].Owner.Name, Icon = "extension", Text = RichChat.Strip( commands[0].Owner.Translated( player, About( commands[0].Owner ) ) ?? "" ) };
		foreach ( var c in commands )
			menu.Buttons.Add( new PluginMenuButton { Label = $"/{c.Name} {RichChat.Strip( c.Args )}".TrimEnd(), Description = c.Owner.Translated( player, c.Help ), Icon = "chevron_right", Command = PluginTiles.RunsAlone( c.Args ) ? $"/{c.Name}" : "" } );
		player.ShowPluginMenu( Json.Serialize( menu ) );
	}
}
