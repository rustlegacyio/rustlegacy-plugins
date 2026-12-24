// DiscordChat: example of a web request. The public chat of the server is copied to a Discord channel, through a webhook.
// Install:
// 1. In Discord: channel settings > Integrations > Webhooks > New Webhook, then Copy Webhook URL.
// 2. Copy this file into the server's data folder, plugins/DiscordChat.cs. It does not come with the game.
// 3. Paste the address in plugins/config/DiscordChat.json, which the plugin writes the first time it runs. Keep it secret: whoever has it can
//    write in the channel. Never put it in a .cs file that you share.
// 4. In the server console: rl_plugins_http DiscordChat, then rl_plugins_reload DiscordChat.
// Only the public chat goes out: no whispers, no team chat. Tell your players that it does.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class DiscordChatConfig
{
	/// <summary>https://discord.com/api/webhooks/...</summary>
	public string WebhookUrl { get; set; } = "";
}

/// <summary>What Discord reads: the names are the ones of its documentation (Execute Webhook).</summary>
public class DiscordChatPost
{
	public string content { get; set; } = "";
	/// <summary>4: no preview under the links that players write.</summary>
	public int flags { get; set; } = 4;
	public DiscordChatMentions allowed_mentions { get; set; } = new DiscordChatMentions();
}

/// <summary>Nobody: without it, a player who writes @everyone in the game would ping the whole Discord.</summary>
public class DiscordChatMentions
{
	public List<string> parse { get; set; } = new List<string>();
}

public class DiscordChat : RustPlugin
{
	public override string Description => "The public chat of this server is also on its Discord.";

	/// <summary>Discord takes 2000 characters a message.</summary>
	const int MaxText = 1900;
	const int MaxWaiting = 200;

	DiscordChatConfig _config;
	readonly List<string> _lines = new List<string>();
	bool _sending;
	bool _stopped;
	float _notBefore;

	public override void OnLoaded()
	{
		_config = LoadConfig<DiscordChatConfig>();
		if ( _config.WebhookUrl == "" ) { Puts( "Paste your webhook in plugins/config/DiscordChat.json, then run rl_plugins_reload DiscordChat." ); return; }
		// several lines in one message: Discord slows down a webhook that posts too often
		Every( 3f, Send );
	}

	public override string OnPlayerChat( RustPlayer player, string message )
	{
		if ( _config.WebhookUrl != "" && !_stopped && _lines.Count < MaxWaiting ) _lines.Add( "**" + Plain( player.DisplayName ) + "**: " + Plain( message ) );
		return null;   // the line goes out in the game as it is
	}

	/// <summary>A name or a line cannot change the look of the message, nor pass for another player's line.</summary>
	string Plain( string text )
	{
		string plain = text.Replace( "\r", " " ).Replace( "\n", " " ).Replace( "\\", "\\\\" );
		foreach ( string mark in new string[] { "*", "_", "~", "`", "|", ">", "[", "#" } ) plain = plain.Replace( mark, "\\" + mark );
		return plain.Length > 500 ? plain.Substring( 0, 500 ) : plain;
	}

	void Send()
	{
		if ( _sending || _stopped || _lines.Count == 0 || RealTime.Now < _notBefore ) return;
		string text = "";
		int count = 0;
		while ( count < _lines.Count && text.Length + _lines[count].Length < MaxText )
		{
			text += _lines[count] + "\n";
			count++;
		}
		DiscordChatPost post = new DiscordChatPost();
		post.content = text;
		// true: it left, and the answer comes later in OnAnswer. The game does not wait for it
		_sending = HttpPost( _config.WebhookUrl, post, reply => OnAnswer( reply, count ) );
	}

	void OnAnswer( PluginHttpReply reply, int count )
	{
		_sending = false;
		if ( reply.Status == 429 )   // too fast: the same lines again, when Discord says so
		{
			_notBefore = RealTime.Now + MathF.Max( 1f, reply.RetryAfter );
			return;
		}
		if ( reply.Status == 401 || reply.Status == 403 || reply.Status == 404 )   // Discord blocks a server that goes on with a dead webhook
		{
			_stopped = true;
			Puts( "Discord refuses this webhook (" + reply.Status + "): put a new one in the config, then run rl_plugins_reload DiscordChat." );
			return;
		}
		if ( !reply.Ok )   // Discord or the network is down: the lines wait, 200 at most
		{
			_notBefore = RealTime.Now + 30f;
			Puts( "Discord did not take the chat: " + ( reply.Error != "" ? reply.Error : "HTTP " + reply.Status ) );
			return;
		}
		_lines.RemoveRange( 0, count );
	}
}
