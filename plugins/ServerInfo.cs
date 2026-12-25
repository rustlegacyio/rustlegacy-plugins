// ServerInfo: the server's own menu. /info (and an "Info" button in the inventory screen) opens a large window: a home page
// with the banner, the mini-games in pictures and buttons to the plugins that run on the server, then your own pages (rules, wipes,
// Discord...) as tabs.
// New players see it once, and the logo can stay in a corner of the HUD.
// Everything is in plugins/config/ServerInfo.json: the texts (rich text), the pages and the buttons. A button with a
// "Plugin" only shows while that plugin runs, so the default list fits any server.
// Images come from a web address (https) on an image host players' games accept: i.imgur.com, cdn.discordapp.com,
// media.discordapp.net, raw.githubusercontent.com, avatars / user-images.githubusercontent.com, rustlegacy.io. Upload your
// logo to Imgur or Discord and paste its address.
// Install: copy this file into the server's data folder, plugins/ServerInfo.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class ServerInfoLink
{
	public string Label { get; set; } = "";
	/// <summary>Shown when the mouse is over it.</summary>
	public string Text { get; set; } = "";
	/// <summary>Chat command the button runs, e.g. "/arena menu".</summary>
	public string Command { get; set; } = "";
	/// <summary>Only shown while this plugin runs; empty: always.</summary>
	public string Plugin { get; set; } = "";
	/// <summary>Icon: an image address, an item name, or a Material icon ("home").</summary>
	public string Image { get; set; } = "";
	public string Item { get; set; } = "";
	public string Icon { get; set; } = "";
}

public class ServerInfoPage
{
	public string Tab { get; set; } = "";
	/// <summary>A Material icon (fonts.google.com/icons).</summary>
	public string Icon { get; set; } = "article";
	/// <summary>Rich text; each line of the list is a line of the page.</summary>
	public List<string> Lines { get; set; } = new List<string>();
}

public class ServerInfoConfig
{
	public string Title { get; set; } = /*lang*/ "Welcome";
	/// <summary>Colour of the window: "#rrggbb".</summary>
	public string Color { get; set; } = "#ccff00";
	public const string OurLogo = "https://rustlegacy.io/logo.png";
	/// <summary>Banner at the top of the home page (https, see the allowed hosts above). The game's logo, square, sits beside the text.</summary>
	public string Banner { get; set; } = OurLogo;
	public string Text { get; set; } = "Good to see you, <b>{player}</b>. Have fun, and be nice in the chat.";
	/// <summary>Logo in the top left corner of the HUD (empty: none).</summary>
	public string HudLogo { get; set; } = "";
	/// <summary>Open the window the first time a player joins.</summary>
	public bool ShowOnFirstJoin { get; set; } = true;
	/// <summary>/help opens the window too, in place of the game's list of commands.</summary>
	public bool HelpOpensInfo { get; set; } = false;
	public List<ServerInfoPage> Pages { get; set; } = new List<ServerInfoPage>
	{
		new ServerInfoPage { Tab = /*lang*/ "Rules", Icon = "gavel", Lines = new List<string>
		{
			/*lang*/ "<b>1.</b>  No cheating, no scripts, no exploits.", /*lang*/ "<b>2.</b>  No racism or hate in the chat.", /*lang*/ "<b>3.</b>  Saw a cheater? <b>/report</b> goes to the admins.",
		} },
	};
	public List<ServerInfoLink> Links { get; set; } = new List<ServerInfoLink>
	{
		L( /*lang*/ "Kits", /*lang*/ "Claim your kit", "/kit", "Kits", "backpack" ), L( /*lang*/ "Shop", /*lang*/ "Buy and sell", "/shop", "Economy", "storefront" ),
		L( /*lang*/ "Daily reward", /*lang*/ "One more each day", "/quests daily", "Quests", "redeem" ), L( /*lang*/ "Quests", /*lang*/ "Work for a prize", "/quests", "Quests", "assignment" ),
		L( /*lang*/ "Skills", /*lang*/ "Your level and perks", "/skills", "Levels", "trending_up" ), L( /*lang*/ "Clan", /*lang*/ "Play together", "/clan", "Clans", "group" ),
		L( /*lang*/ "Arena", /*lang*/ "Fight, lose nothing", "/arena menu", "Arena", "my_location" ), L( /*lang*/ "Duel", /*lang*/ "One against one", "/duel", "Duel", "sports_mma" ),
		L( /*lang*/ "Battle royale", /*lang*/ "Last one standing", "/br", "BattleRoyale", "emoji_events" ), L( /*lang*/ "Horde", /*lang*/ "Hold against zombies", "/horde", "Horde", "coronavirus" ), L( /*lang*/ "Prop hunt", /*lang*/ "Hide as a barrel", "/prophunt", "PropHunt", "inventory_2" ),
		L( /*lang*/ "Capture the flag", /*lang*/ "Red against Blue", "/ctf", "CaptureTheFlag", "flag" ), L( /*lang*/ "Race", /*lang*/ "Best lap wins", "/race", "Race", "sports_score" ),
		L( /*lang*/ "Cases", /*lang*/ "Open one", "/case", "Cases", "inventory_2" ), L( /*lang*/ "Casino", /*lang*/ "Slots, wheel, cards", "/casino", "Casino", "casino" ),
		L( /*lang*/ "Bounties", /*lang*/ "A price on a head", "/bounty", "Bounty", "person_search" ), L( /*lang*/ "Karma", /*lang*/ "Hero or bandit", "/karma", "Karma", "balance" ),
		L( /*lang*/ "Kill stats", /*lang*/ "Top killers", "/killfeed", "KillFeed", "leaderboard" ), L( /*lang*/ "Vote", /*lang*/ "Day, weather, players", "/vote", "Votes", "how_to_vote" ),
		L( /*lang*/ "Locked weapons", /*lang*/ "What opens when", "/wipeblock", "WipeBlock", "lock_clock" ), L( /*lang*/ "Next wipe", /*lang*/ "How long is left", "/wipe", "WipeTimer", "event" ),
		L( /*lang*/ "Survival", /*lang*/ "Level and health", "/survival", "Survival", "favorite" ), L( /*lang*/ "Base lights", /*lang*/ "Light your walls", "/light", "BaseLights", "lightbulb" ),
		L( /*lang*/ "Auto doors", /*lang*/ "They close behind you", "/autodoor", "AutoDoors", "door_front" ), L( /*lang*/ "Chat games", /*lang*/ "Best players", "/game", "ChatGames", "forum" ),
		L( /*lang*/ "Airdrops", /*lang*/ "What you see of them", "/airdrop settings", "Airdrop", "flight" ),
	};

	static ServerInfoLink L( string label, string text, string command, string plugin, string icon ) =>
		new ServerInfoLink { Label = label, Text = text, Command = command, Plugin = plugin, Icon = icon };
}

public class ServerInfoData
{
	/// <summary>SteamIDs of the players who already saw the window.</summary>
	public List<string> Seen { get; set; } = new List<string>();
}

public class ServerInfo : RustPlugin
{
	public override string Description => /*lang*/ "The server's own menu: banner, rules and pages, buttons to every plugin that runs. /info";

	/// <summary>The games shown in pictures, the first ones of the buttons.</summary>
	const int Pictures = 4;

	ServerInfoConfig _config;
	ServerInfoData _data;

	public override void OnLoaded()
	{
		_config = LoadConfig<ServerInfoConfig>();
		_data = LoadData<ServerInfoData>();
		AddCommand( "info", OnInfo, /*lang*/ "About this server", false, "[page]" );
		AddTile( new PluginTile { Label = /*lang*/ "Server info", Command = "/info", Icon = "public", Category = "Server", Description = /*lang*/ "About this server" } );
		if ( _config.HelpOpensInfo ) AddCommand( "help", cmd => Show( cmd.Player, -1 ), /*lang*/ "About this server" );
		foreach ( var p in Players ) Decorate( p );
	}

	public override void OnPlayerConnected( RustPlayer player )
	{
		Decorate( player );
	}

	/// <summary>Their loading screen just went.</summary>
	public override void OnPlayerReady( RustPlayer player )
	{
		if ( !_config.ShowOnFirstJoin || _data.Seen.Contains( player.SteamId ) ) return;
		_data.Seen.Add( player.SteamId );
		SaveData( _data );
		Show( player, -1 );
	}

	void Decorate( RustPlayer p )
	{
		SetButton( p, "info", /*lang*/ "Info", "/info" );
		if ( _config.HudLogo != "" ) SetHudText( p, "logo", "", "topleft", _config.HudLogo );
	}

	void OnInfo( ChatCommand cmd )
	{
		int page = 0;
		Show( cmd.Player, int.TryParse( cmd.Arg( 0 ), out page ) ? page - 1 : -1 );
	}

	/// <summary>The lines as one text, each in the reader's language: together they are no text the languages know. Two by two: a text can hold others
	/// seven deep.</summary>
	static string Together( List<string> lines )
	{
		var parts = new List<string>();
		foreach ( var line in lines ) parts.Add( Lang.Phrase( line ) );
		while ( parts.Count > 1 )
		{
			var next = new List<string>();
			for ( var i = 0; i < parts.Count; i += 2 ) next.Add( i + 1 < parts.Count ? Lang.Msg( "{0}\n{1}", parts[i], parts[i + 1] ) : parts[i] );
			parts = next;
		}
		return parts.Count == 0 ? "" : parts[0];
	}

	/// <summary>The home page (-1) or one of the config's pages.</summary>
	void Show( RustPlayer p, int page )
	{
		if ( p == null || !p.IsValid ) return;
		if ( page >= _config.Pages.Count ) page = -1;
		var menu = new PluginMenu { Title = _config.Title, Icon = "public", Color = _config.Color, Wide = true, Grid = page < 0, KeepOpen = true };
		menu.Tabs.Add( new PluginMenuButton { Label = /*lang*/ "Home", Icon = "home", Command = "/info", Selected = page < 0 } );
		for ( var i = 0; i < _config.Pages.Count; i++ )
			menu.Tabs.Add( new PluginMenuButton { Label = _config.Pages[i].Tab, Icon = _config.Pages[i].Icon, Command = $"/info {i + 1}", Selected = page == i } );
		if ( page >= 0 )
		{
			menu.Text = Together( _config.Pages[page].Lines );
			ShowMenu( p, menu );
			return;
		}
		if ( _config.Banner == ServerInfoConfig.OurLogo ) menu.Logo = _config.Banner;
		else menu.Image = _config.Banner;
		var hello = Lang.Msg( _config.Text.Replace( "{player}", "{0}" ), p.DisplayName );   // in the languages: /*lang*/ "Good to see you, <b>{0}</b>. Have fun, and be nice in the chat."
		var online = Lang.Msg( "{0} / {1} online", PlayerCount, MaxPlayers );
		if ( HasPlugin( "Economy" ) ) online = Lang.Msg( "{0}. Your balance: {1}", online, CallPlugin( "Economy", "format", CallPlugin( "Economy", "balance", p.SteamId ) ) );
		menu.Text = Lang.Msg( "{0}\n{1}", hello, online );

		if ( HasPlugin( "Lobby" ) )
			menu.Buttons.Add( new PluginMenuButton { Big = true, Label = /*lang*/ "Play alone or with others", Description = /*lang*/ "Walk into a portal, or pick a game from the list", Cover = "ui/games/shots/lobby.jpg", Action = /*lang*/ "All games", Command = "/lobby welcome" } );
		var games = OtherGames( p );
		var tiles = new List<PluginMenuButton>();
		var shown = 0;
		foreach ( var link in _config.Links )
		{
			if ( link.Plugin != "" && !HasPlugin( link.Plugin ) ) continue;
			var button = new PluginMenuButton { Label = link.Label, Tooltip = link.Text, Command = link.Command, Image = link.Image, Item = link.Item, Icon = link.Icon };
			var game = shown < Pictures ? GameOf( games, link.Command ) : null;
			if ( game == null ) { tiles.Add( button ); continue; }
			shown++;
			button.Cover = PluginGames.CoverOf( game );
			button.Tooltip = "";
			button.Description = link.Text;
			if ( game.MaxPlayers > 0 ) button.Tags.Add( new PluginTag { Icon = "groups", Text = Lang.Msg( "{0} to {1}", Math.Max( 1, game.MinPlayers ), game.MaxPlayers ) } );
			menu.Buttons.Add( button );
		}
		if ( menu.Buttons.Count > 0 ) menu.Cards = Pictures;
		foreach ( var tile in tiles ) menu.Buttons.Add( tile );
		ShowMenu( p, menu );
	}

	/// <summary>The mini-game a button opens, when it has a picture: "/arena menu" is Arena's. Null: another plugin.</summary>
	static PluginGameInfo GameOf( List<PluginGameInfo> games, string command )
	{
		var word = command.TrimStart( '/' ).Split( ' ' )[0];
		foreach ( var game in games ) if ( game.Command == word && PluginGames.CoverOf( game ) != "" ) return game;
		return null;
	}
}
