namespace RustLegacy;

/// <summary>
/// The Games window (/games), one for every mini-game (<c>RustPlugin.ListGame</c>): the matches of all or of one, join, watch, create, invite.
/// Built by the host for each player from what the plugins answer (<c>RustPlugin.Matches</c>); the host keeps who is invited, and proposes the
/// match of a team's leader to their teammates.
/// </summary>
public sealed partial class PluginHost
{
	static readonly List<(RustPlugin Owner, PluginGameInfo Game)> _games = new();
	/// <summary>"Arena 3" → SteamIDs invited to that match.</summary>
	static readonly Dictionary<string, HashSet<string>> _invited = new();

	internal static void ListGame( RustPlugin owner, PluginGameInfo game )
	{
		if ( game is null || string.IsNullOrWhiteSpace( game.Title ) || string.IsNullOrWhiteSpace( game.Command ) ) return;
		game.Command = game.Command.TrimStart( '/' ).ToLowerInvariant();
		var at = _games.FindIndex( g => g.Owner == owner );
		if ( at >= 0 ) _games[at] = (owner, game);
		else _games.Add( (owner, game) );
		_syncPlayers = true;
	}

	static void ClearGames()
	{
		_games.Clear();
		_invited.Clear();
	}

	static List<(RustPlugin Owner, PluginGameInfo Game)> GamesOf( RustPlayer player ) => _games.Where( g => CanUse( g.Owner, player ) ).OrderBy( g => g.Game.Title, StringComparer.OrdinalIgnoreCase ).ToList();

	/// <summary>Why another plugin refuses this player the game of that one ("/arena join"), null: nobody does.</summary>
	internal static string GameRefusal( RustPlugin owner, RustPlayer player ) =>
		_games.FirstOrDefault( g => g.Owner == owner ).Game is { } game ? CommandRefusal( player, game.Command, new[] { "join" } ) : null;

	static List<PluginMatch> MatchesOf( RustPlugin owner, RustPlayer player )
	{
		try { return owner.Matches( player ) ?? new(); }
		catch ( Exception e ) { Failed( owner, "Matches", e ); return new(); }
	}

	static bool Invited( RustPlugin owner, PluginMatch match, RustPlayer player ) => _invited.TryGetValue( $"{owner.Name} {match.Id}", out var list ) && list.Contains( player.SteamId );
	/// <summary>Invited, and <paramref name="from"/> has nothing to add: only a player they ignore invited them so far, someone else still can.</summary>
	static bool Asked( RustPlugin owner, PluginMatch match, RustPlayer player, RustPlayer from ) =>
		Invited( owner, match, player ) && (player.Ignoring( from.SteamId ) || !_invited[$"{owner.Name} {match.Id}"].Contains( Unseen( player ) ));
	static string Unseen( RustPlayer player ) => $"{player.SteamId} unseen";

	/// <summary>False: they already were. Once per match: no way to fill someone's screen. <paramref name="from"/>: who asks them, null for a plugin.</summary>
	static bool AddInvited( RustPlugin owner, PluginMatch match, RustPlayer player, RustPlayer from = null )
	{
		var key = $"{owner.Name} {match.Id}";
		if ( !_invited.TryGetValue( key, out var list ) )
		{
			// the invitations go with their match, not with its score: an arena plays round after round under the same id
			var played = MatchesOf( owner, player ).Select( m => $"{owner.Name} {m.Id}" ).ToHashSet();
			foreach ( var old in _invited.Keys.Where( k => k.StartsWith( owner.Name + " " ) && !played.Contains( k ) ).ToList() ) _invited.Remove( old );
			_invited[key] = list = new();
		}
		if ( from is null || !player.Ignoring( from.SteamId ) ) return list.Remove( Unseen( player ) ) | list.Add( player.SteamId );
		if ( !list.Add( player.SteamId ) ) return false;
		list.Add( Unseen( player ) );
		return true;
	}
	static bool MayEnter( RustPlugin owner, PluginMatch match, RustPlayer player ) => !match.Private || match.Inside || Invited( owner, match, player );
	/// <summary>Why nobody comes in any more; null: they can.</summary>
	static string Shut( PluginMatch match ) => match.Full ? Lang.Msg( "That game is full." ) : match.Closed ? Lang.Msg( "That game has started." ) : null;

	internal static void ShowGames( RustPlugin owner, RustPlayer player ) => GamesPage( player, _games.FirstOrDefault( g => g.Owner == owner ).Game?.Command ?? "", false );

	/// <summary>The fullest public match, or a new one as the server sets them.</summary>
	internal static void PlayGame( RustPlugin owner, RustPlayer player )
	{
		if ( _games.FirstOrDefault( g => g.Owner == owner ).Game is not { } game ) return;
		var matches = MatchesOf( owner, player );
		if ( matches.Any( m => m.Inside ) ) player.PluginSay( Lang.Msg( "You are already in a game." ) );
		else if ( PluginGames.Pick( matches ) is { } match ) JoinMatch( owner, game, match, player );
		else CreateMatch( owner, game, matches, player, PluginGames.Options( game.Fields, null ), false );
	}

	static void CreateMatch( RustPlugin owner, PluginGameInfo game, List<PluginMatch> matches, RustPlayer player, Dictionary<string, string> options, bool isPrivate )
	{
		if ( matches.Count >= Math.Max( 1, game.MaxMatches ) ) { player.PluginSay( Lang.Msg( "Too many games are running: join one, or try again later." ) ); return; }
		// a new game can put hundreds of objects down: not one after the other, created and left
		if ( !player.NextMatch ) { player.PluginSay( Lang.Msg( "Wait {0} seconds", MathF.Ceiling( player.NextMatch.Relative ) ) ); return; }
		Call( owner, "OnMatchCreate", p => p.OnMatchCreate( player, options, isPrivate ) );
		if ( MatchesOf( owner, player ).Any( m => m.Inside ) ) player.NextMatch = 15f;
		ProposeToTeam( owner, game, player );
	}

	static void JoinMatch( RustPlugin owner, PluginGameInfo game, PluginMatch match, RustPlayer player )
	{
		Call( owner, "OnMatchJoin", p => p.OnMatchJoin( player, match ) );
		if ( !match.Private ) ProposeToTeam( owner, game, player );   // someone else's private match: theirs to open
	}

	// ------------------------------------------------------------------ a team goes together

	static TeamData TeamOf( RustPlayer player ) => _scene.GetAllComponents<WorldSave>().FirstOrDefault()?.Teams?.Of( player.SteamId );

	/// <summary>The leader of a game team has just come into a match: a notice to each teammate who could come, nobody moves without saying yes.</summary>
	static void ProposeToTeam( RustPlugin owner, PluginGameInfo game, RustPlayer leader )
	{
		if ( TeamOf( leader ) is not { } team || team.LeaderId != leader.SteamId ) return;
		if ( MatchesOf( owner, leader ).FirstOrDefault( m => m.Inside ) is not { } match || Shut( match ) is not null ) return;
		foreach ( var mate in _scene.GetAllComponents<RustPlayer>().Where( p => p != leader && team.Members.Any( m => m.SteamId == p.SteamId ) ).ToList() )
		{
			var leaves = Leaves( mate, leader );
			if ( !CanUse( owner, mate ) || MatchesOf( owner, mate ).Any( m => m.Inside && m.Id == match.Id ) || CannotCome( owner, game, mate, leaves ) != "" || !AddInvited( owner, match, mate, leader ) ) continue;
			// the name of the plugin's own public call ("invite"): this one takes its place
			Ask( mate, leader, game, $"{owner.Name}.invite", $"team {game.Command} {match.Id}", leaves.Count == 0 ? Lang.Msg( "<b>{0}</b> invites you. {1}", RichChat.Strip( leader.DisplayName ), Lang.Phrase( match.Mode ) )
				: Lang.Msg( "<b>{0}</b> invites you. You leave {1}.", RichChat.Strip( leader.DisplayName ), Lang.List( leaves.Select( g => Lang.Phrase( g.Game.Title ) ) ) ) );
		}
	}

	/// <summary>The games this player leaves to follow their leader: those they are in, but a match both are in (an evening of Party).</summary>
	static List<(RustPlugin Owner, PluginGameInfo Game)> Leaves( RustPlayer player, RustPlayer leader ) => _games.Where( g => MatchesOf( g.Owner, player ).FirstOrDefault( m => m.Inside ) is { } mine
		&& !(leader.IsValid() && MatchesOf( g.Owner, leader ).Any( m => m.Inside && m.Id == mine.Id )) ).ToList();

	/// <summary>Why this player could not come even out of the games they leave, "" when they could.</summary>
	static string CannotCome( RustPlugin owner, PluginGameInfo game, RustPlayer player, List<(RustPlugin Owner, PluginGameInfo Game)> leaves )
	{
		var owners = leaves.Select( g => g.Owner ).ToList();
		if ( CommandRefusal( player, game.Command, new[] { "join" }, owners ) is { } refusal ) return refusal;
		return !player.IsDead && PluginRoom.At( player.GameObject ) is { } room && owners.Contains( room.Plugin ) ? "" : RustPlugin.ForRoom.CannotPlay( owner, player );
	}

	/// <summary>"/games team arena 3", Y on their leader's proposal: out of what they play, into that match. All that could refuse them is asked
	/// first: nobody loses a game for nothing.</summary>
	static void FollowLeader( RustPlayer player, RustPlugin owner, PluginGameInfo game, string id, bool sure )
	{
		var leader = TeamOf( player )?.LeaderId is { } steamId ? _scene.GetAllComponents<RustPlayer>().FirstOrDefault( p => p.SteamId == steamId ) : null;
		var leaves = Leaves( player, leader );
		if ( MatchesOf( owner, player ).FirstOrDefault( m => m.Id == id ) is not { } match ) player.PluginSay( Lang.Msg( "That game is over." ) );
		else if ( !Invited( owner, match, player ) ) player.PluginSay( Lang.Msg( "That game is private: someone in it must invite you." ) );
		else if ( match.Inside ) player.PluginSay( Lang.Msg( "You are already in a game." ) );
		else if ( (Shut( match ) ?? CannotCome( owner, game, player, leaves )) is { Length: > 0 } why ) player.PluginSay( why );
		else if ( match.Ask?.Length > 0 && !sure ) AskPage( player, game, match, "team" );
		else
		{
			foreach ( var left in leaves ) Call( left.Owner, "OnMatchLeave", p => p.OnMatchLeave( player ) );
			if ( Leaves( player, leader ).Count > 0 ) return;   // BattleRoyale keeps them until its winner is paid, and told them
			Call( owner, "OnMatchJoin", p => p.OnMatchJoin( player, match ) );
		}
	}

	// ------------------------------------------------------------------ what a plugin does with the games of others (Party)

	internal static void MatchOver( RustPlugin owner, string id, Dictionary<string, int> scores )
	{
		if ( _games.FirstOrDefault( g => g.Owner == owner ).Game is not { } game || scores is null ) return;
		foreach ( var plugin in All.ToList() ) Call( plugin, "OnMatchOver", p => p.OnMatchOver( game.Command, id, new( scores ) ) );
	}

	internal static List<PluginGameInfo> OtherGames( RustPlugin plugin, RustPlayer player ) => GamesOf( player ).Where( g => g.Owner != plugin ).Select( g => g.Game ).ToList();

	internal static List<PluginMatch> MatchesOf( string command, RustPlayer player ) =>
		_games.FirstOrDefault( g => g.Game.Command == command ).Owner is { } owner ? MatchesOf( owner, player ) : new();

	internal static PluginMatch MatchIn( string command, RustPlayer player ) => MatchesOf( command, player ).FirstOrDefault( m => m.Inside );

	/// <summary>The first who can creates the match, the others join it: their teams are not asked, they said yes to whoever plays them together.</summary>
	internal static string PlayTogether( string command, List<RustPlayer> players )
	{
		var (owner, game) = _games.FirstOrDefault( g => g.Game.Command == command );
		if ( game is null ) return "";
		PluginMatch match = null;
		foreach ( var player in players.Where( p => p.IsValid() && CanUse( owner, p ) && MatchIn( command, p ) is null ) )
		{
			if ( match is not null ) Call( owner, "OnMatchJoin", p => p.OnMatchJoin( player, match ) );
			else if ( MatchesOf( owner, player ).Count < Math.Max( 1, game.MaxMatches ) )
			{
				Call( owner, "OnMatchCreate", p => p.OnMatchCreate( player, PluginGames.Options( game.Fields, null ), true ) );
				match = MatchIn( command, player );
			}
		}
		if ( match is null ) return "";
		foreach ( var player in players ) AddInvited( owner, match, player );
		// object[]: this version hands over to the text one, not the other way round
		Call( owner, "OnPluginCall", p => p.OnPluginCall( "together", new object[] { match.Id } ) );   // all there: the game may shorten its lobby
		return match.Id;
	}

	/// <summary><c>RustPlugin.StartCard</c>.</summary>
	internal static void StartCard( RustPlugin owner, RustPlayer player, int here, float seconds )
	{
		if ( here == 0 || _games.FirstOrDefault( g => g.Owner == owner ).Game is not { } game ) { player.ClosePluginNotice( $"{owner.Name}.start" ); return; }
		player.ShowPluginNotice( Json.Serialize( new PluginNotice { Id = $"{owner.Name}.start", Title = game.Title, Text = Lang.Msg( "Private game: press Y to start, {0} here", here ), Icon = game.Icon, Color = game.Color, Seconds = seconds,
			Accept = $"/{PluginGames.Command} start {game.Command}", AcceptText = /*lang*/ "Start now", RefuseText = /*lang*/ "Not now" } ) );
	}

	/// <summary>"/games", and what its buttons run: "/games join arena 3". Everything is checked again here, as if it was typed.</summary>
	static void OnGamesCommand( RustPlayer player, string[] args )
	{
		string Arg( int i ) => i < args.Length ? args[i] : "";
		var action = Arg( 0 ).ToLowerInvariant();
		// a game now kept for admins can still be left
		(RustPlugin Owner, PluginGameInfo Game) Find( string command ) => (action == "leave" ? _games : GamesOf( player )).FirstOrDefault( g => g.Game.Command.Equals( command, StringComparison.OrdinalIgnoreCase ) );
		if ( action == PluginGames.CancelCommand ) { CancelGames( player ); return; }
		if ( action == "leave" && Arg( 1 ) == "" ) { LeaveGames( player ); return; }
		var (owner, game) = Find( Arg( 1 ) );
		if ( game is null && PluginCatalog.OtherCommands.TryGetValue( Arg( 1 ), out var other ) ) (owner, game) = Find( other );
		if ( action is "poll" or "show" || game is null ) { GamesPage( player, game?.Command ?? "", action == "poll" ); return; }
		if ( action == "team" ) { FollowLeader( player, owner, game, Arg( 2 ), Arg( 3 ) == "ok" ); return; }
		if ( action != "leave" && CommandRefusal( player, game.Command, new[] { "join" } ) is { } refusal ) { player.PluginSay( refusal ); return; }
		var matches = MatchesOf( owner, player );
		if ( action == "leave" )
		{
			if ( matches.Any( m => m.Inside ) ) Call( owner, "OnMatchLeave", p => p.OnMatchLeave( player ) );
			return;
		}
		if ( action == "start" )
		{
			if ( matches.FirstOrDefault( m => m.Inside && m.MayStart ) is { } mine ) Call( owner, "OnPluginCall", p => p.OnPluginCall( "start", new object[] { mine.Id } ) );
			else player.PluginSay( Lang.Msg( "That game has started." ) );
			return;
		}
		if ( action == "play" ) { if ( game.QuickPlay ) PlayGame( owner, player ); return; }
		if ( action is "new" or "create" )
		{
			if ( !game.PlayersCreate && !IsAdmin( player ) ) player.PluginSay( Lang.Msg( "Only admins create games here." ) );
			else if ( matches.Any( m => m.Inside ) ) player.PluginSay( Lang.Msg( "You are already in a game." ) );
			else if ( action == "new" ) NewGamePage( player, game );
			else CreateMatch( owner, game, matches, player, PluginGames.Options( game.Fields, args.Skip( 2 ).ToList() ), Arg( 2 + game.Fields.Count ) == "1" );
			return;
		}
		if ( matches.FirstOrDefault( m => m.Id == Arg( 2 ) ) is not { } match ) { player.PluginSay( Lang.Msg( "That game is over." ) ); return; }
		if ( !MayEnter( owner, match, player ) ) { player.PluginSay( Lang.Msg( "That game is private: someone in it must invite you." ) ); return; }
		if ( action == "watch" && match.Room is not null && !match.Inside ) Call( owner, "OnMatchWatch", p => p.OnMatchWatch( player, match ) );
		else if ( action == "join" )
		{
			if ( matches.Any( m => m.Inside ) ) player.PluginSay( Lang.Msg( "You are already in a game." ) );
			else if ( Shut( match ) is { } shut )
			{
				player.PluginSay( shut );
				GamesPage( player, game.Command, false );   // to watch it, or to play another one
			}
			else if ( match.Ask?.Length > 0 && Arg( 3 ) != "ok" ) AskPage( player, game, match, "join" );
			else
			{
				player.ClosePluginNotice( "games.invite" );
				JoinMatch( owner, game, match, player );
			}
		}
		else if ( action == "invite" && match.Inside ) Invite( player, owner, game, match, Arg( 3 ) );
	}

	/// <summary>"/cancel": out of the game they wait for; one that has started is not left by a slip ("/games leave", the pause menu).</summary>
	static void CancelGames( RustPlayer player )
	{
		var waits = player.PluginGame.Length == 0 && _games.Any( g => MatchesOf( g.Owner, player ).Any( m => m.Inside ) );
		if ( waits ) LeaveGames( player );   // the game says it
		else player.PluginSay( Lang.Msg( "You are not waiting for a game." ) );
	}

	/// <summary>"/games leave": out of whatever they play, wait for or watch.</summary>
	static void LeaveGames( RustPlayer player )
	{
		foreach ( var (owner, _) in _games.ToList() )
			if ( MatchesOf( owner, player ).Any( m => m.Inside ) ) Call( owner, "OnMatchLeave", p => p.OnMatchLeave( player ) );
		if ( player.RoomGuest ) Rooms.Return( player );
	}

	static void Invite( RustPlayer player, RustPlugin owner, PluginGameInfo game, PluginMatch match, string steamId )
	{
		var free = _scene.GetAllComponents<RustPlayer>().Where( p => p != player && p.PluginGame.Length == 0 && !p.HiddenFrom( player ) && CanUse( owner, p ) && !Asked( owner, match, p, player )
			&& !MatchesOf( owner, p ).Any( m => m.Inside && m.Id == match.Id ) ).OrderBy( p => p.DisplayName, StringComparer.OrdinalIgnoreCase ).ToList();
		if ( free.FirstOrDefault( p => p.SteamId == steamId ) is { } guest )
		{
			AddInvited( owner, match, guest, player );
			Ask( guest, player, game, "games.invite", $"join {game.Command} {match.Id}", Lang.Msg( "<b>{0}</b> invites you. {1}", RichChat.Strip( player.DisplayName ), Lang.Phrase( match.Mode ) ) );
			free.Remove( guest );
		}
		var menu = new PluginMenu { Title = Lang.Msg( "Invite: {0}", game.Title ), Icon = "person_add", Color = game.Color, KeepOpen = true, Search = free.Count > 12, Text = free.Count == 0 ? /*lang*/ "Everyone is invited or already playing." : "" };
		foreach ( var p in free ) menu.Buttons.Add( new PluginMenuButton { Label = RichChat.Strip( p.DisplayName ), Icon = "person", Command = $"/{PluginGames.Command} invite {game.Command} {match.Id} {p.SteamId}" } );
		player.ShowPluginMenu( Json.Serialize( menu ) );
	}

	/// <summary>Not to a player who ignores <paramref name="from"/>, whose window shows them invited all the same: nobody learns who ignores them.</summary>
	static void Ask( RustPlayer guest, RustPlayer from, PluginGameInfo game, string id, string accept, string text )
	{
		if ( guest.Ignoring( from.SteamId ) ) return;
		guest.ShowPluginNotice( Json.Serialize( new PluginNotice { Id = id, Title = game.Title, Text = text, Icon = game.Icon, Color = game.Color, Seconds = 20f,
		Accept = $"/{PluginGames.Command} {accept}", AcceptText = /*lang*/ "Join", RefuseText = /*lang*/ "Not now" } ) );
	}

	static void AskPage( RustPlayer player, PluginGameInfo game, PluginMatch match, string action )
	{
		var menu = new PluginMenu { Title = Lang.Msg( "Join: {0}", game.Title ), Icon = game.Icon, Color = game.Color, Text = match.Ask };
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Join", Icon = "check", Color = "#ccff00", Command = $"/{PluginGames.Command} {action} {game.Command} {match.Id} ok" } );
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Cancel", Icon = "close", Command = $"/{PluginGames.Command} show {game.Command}" } );
		player.ShowPluginMenu( Json.Serialize( menu ) );
	}

	static void NewGamePage( RustPlayer player, PluginGameInfo game )
	{
		var menu = new PluginMenu { Title = Lang.Msg( "New game: {0}", game.Title ), Icon = game.Icon, Color = game.Color, Text = game.Description, Fields = game.Fields.ToList() };
		menu.Fields.Add( new PluginMenuField { Id = PluginGames.PrivateField, Label = /*lang*/ "Private", Type = "toggle", Value = "0", Hint = /*lang*/ "Only players you invite. No prize and no ranking." } );
		menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Create", Icon = "add", Color = "#ccff00", Bottom = true, Command = $"/{PluginGames.Command} create {game.Command} {string.Join( " ", menu.Fields.Select( f => $"{{{f.Id}}}" ) )}" } );
		player.ShownMenu = menu;   // the activity log leaves out the "secret" fields of the window it knows
		player.ShowPluginMenu( Json.Serialize( menu ) );
	}

	/// <summary>"2 to 16", and whether bots or the game itself keep who comes alone busy.</summary>
	static List<PluginTag> TagsOf( PluginGameInfo game )
	{
		var tags = new List<PluginTag>();
		if ( game.MaxPlayers > 0 ) tags.Add( new() { Icon = "groups", Text = Lang.Msg( "{0} to {1}", Math.Max( 1, game.MinPlayers ), game.MaxPlayers ) } );
		if ( game.MinPlayers == 1 ) tags.Add( new() { Icon = "person", Text = /*lang*/ "Alone too" } );
		return tags;
	}

	/// <summary>Every game as a card that plays at a click, or one of them with its own page; under it, the matches going on.</summary>
	static void GamesPage( RustPlayer player, string shown, bool refresh )
	{
		var games = GamesOf( player );
		var one = games.FirstOrDefault( g => g.Game.Command == shown ).Game;
		var menu = new PluginMenu { Title = PluginGames.Title, Icon = "sports_esports", Color = one?.Color ?? "#ccff00", Wide = true, Refresh = refresh, Poll = $"/{PluginGames.Command} poll {shown}".TrimEnd(),
			Cards = 4, Text = one?.Description ?? "", Footer = /*lang*/ "Your things and your place are kept while you play." };
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "All", Icon = "apps", Command = $"/{PluginGames.Command}", Selected = one is null } );
		foreach ( var (_, game) in games ) menu.Tabs.Add( new PluginMenuButton { Label = game.Title, Icon = game.Icon, Command = $"/{PluginGames.Command} show {game.Command}", Selected = game == one } );

		if ( one is not null )
		{
			menu.Cover = PluginGames.CoverOf( one );
			if ( menu.Cover != "" ) menu.Text = Lang.Msg( "<b><size=30>{0}</size></b>\n{1}", Lang.Phrase( one.Title ), Lang.Phrase( one.Description ) );
			if ( one.MaxPlayers > 0 ) menu.Stats.Add( new PluginMenuStat { Icon = "groups", Label = /*lang*/ "Players", Value = Lang.Msg( "{0} to {1}", Math.Max( 1, one.MinPlayers ), one.MaxPlayers ) } );
			menu.Stats.Add( new PluginMenuStat { Icon = "person_play", Label = /*lang*/ "Playing now", Value = $"{MatchesOf( games.First( g => g.Game == one ).Owner, player ).Sum( m => m.Players )}" } );
		}

		var inside = false;
		foreach ( var (owner, game) in games.Where( g => one is null || g.Game == one ) )
			foreach ( var match in MatchesOf( owner, player ).OrderByDescending( m => m.Inside ).ThenByDescending( m => m.Players ) )
			{
				inside |= match.Inside;
				if ( match.Inside && match.MayStart ) menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Start now", Icon = "play_arrow", Color = "#ccff00", Bottom = true, Command = $"/{PluginGames.Command} start {game.Command}" } );
				var open = MayEnter( owner, match, player );
				var run = $"{game.Command} {match.Id}";
				var where = Lang.List( new[] { match.Place, match.State }.Where( s => !string.IsNullOrEmpty( s ) ).Select( Lang.Phrase ) );
				var players = $"{match.Players}{(match.MaxPlayers > 0 ? $" / {match.MaxPlayers}" : "")}";
				menu.Buttons.Add( new PluginMenuButton
				{
					Group = /*lang*/ "Games now", Icon = game.Icon, Color = game.Color, Selected = match.Inside,
					Label = string.IsNullOrEmpty( match.Mode ) ? game.Title : one is null ? Lang.Msg( "{0}: {1}", Lang.Phrase( game.Title ), Lang.Phrase( match.Mode ) ) : match.Mode,
					Description = match.Private ? where == "" ? /*lang*/ "private" : Lang.Msg( "{0}, private", where ) : where == "" ? /*lang*/ "Playing" : where,
					Note = match.Inside ? Lang.Msg( "{0}  Invite", players ) : !open ? players : match.Full ? Lang.Msg( "{0}  Full", players ) : match.Closed ? Lang.Msg( "{0}  Started", players ) : Lang.Msg( "{0}  Join", players ),
					Command = match.Inside ? $"/{PluginGames.Command} invite {run}" : $"/{PluginGames.Command} join {run}", Disabled = !match.Inside && (!open || match.Full || match.Closed),
					Side = match.Inside ? /*lang*/ "Leave" : open && match.Room is not null ? /*lang*/ "Watch" : "",
					SideCommand = match.Inside ? $"/{PluginGames.Command} leave {game.Command}" : $"/{PluginGames.Command} watch {run}",
				} );
			}
		if ( one is null )
			foreach ( var (owner, game) in games )
			{
				var playing = MatchesOf( owner, player ).Sum( m => m.Players );
				var cover = PluginGames.CoverOf( game );
				var page = $"/{PluginGames.Command} show {game.Command}";
				menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Play", Label = game.Title, Description = game.Description, Icon = game.Icon, Color = game.Color, Cover = cover, Tags = TagsOf( game ),
					Note = playing > 0 ? Lang.Msg( "{0} playing", playing ) : "", Command = game.QuickPlay && !inside ? $"/{PluginGames.Command} play {game.Command}" : page, Side = game.QuickPlay && !inside ? /*lang*/ "Info" : "", SideCommand = page } );
			}
		if ( menu.Buttons.Count == 0 ) menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Games now", Label = games.Count == 0 ? /*lang*/ "This server has no mini-games." : /*lang*/ "Nobody is playing yet.", Icon = "hourglass_empty" } );
		if ( one is not null )
		{
			if ( one.QuickPlay && !inside ) menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Play", Icon = "play_arrow", Color = "#ccff00", Bottom = true, Tooltip = /*lang*/ "The fullest game, or a new one", Command = $"/{PluginGames.Command} play {one.Command}" } );
			if ( !inside && (one.PlayersCreate || IsAdmin( player )) ) menu.Buttons.Add( new PluginMenuButton { Label = /*lang*/ "Create", Icon = "add", Bottom = true, Command = $"/{PluginGames.Command} new {one.Command}" } );
			foreach ( var page in one.Pages.Where( p => !p.AdminOnly || IsAdmin( player ) ) ) menu.Buttons.Add( new PluginMenuButton { Label = page.Label, Icon = page.Icon, Tooltip = page.Description, Bottom = true, Command = page.Command } );
		}
		player.ShownMenu = menu;
		player.ShowPluginMenu( Json.Serialize( menu ) );
	}
}
