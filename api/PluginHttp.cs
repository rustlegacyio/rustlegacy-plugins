using System.Text;
using System.Threading;

namespace RustLegacy;

/// <summary>What a web server answered to a plugin (<see cref="RustPlugin.HttpGet"/>, <see cref="RustPlugin.HttpPost"/>).</summary>
public sealed class PluginHttpReply
{
	/// <summary>The HTTP status (200, 404, 429...); 0: no answer, <see cref="Error"/> says why.</summary>
	public int Status { get; internal set; }
	/// <summary>The server accepted it (200 to 299).</summary>
	public bool Ok => Status is >= 200 and < 300 && Error == "";
	/// <summary>The body, as text.</summary>
	public string Text { get; internal set; } = "";
	/// <summary>Why there is no answer (no connection, refused address, too slow, too big); "" when there is one.</summary>
	public string Error { get; internal set; } = "";
	/// <summary>Seconds the server asks to wait before the next request (Retry-After, with a 429); 0: it asks nothing.</summary>
	public float RetryAfter { get; internal set; }

	/// <summary><see cref="Text"/> read as JSON into a class of the plugin; default when it is not that.</summary>
	public T Read<T>()
	{
		try { return string.IsNullOrWhiteSpace( Text ) ? default : Json.Deserialize<T>( Text ); }
		catch ( Exception ) { return default; }
	}
}

/// <summary>
/// HTTP for the plugins the server owner names in rl_plugins_http, none by default: a plugin that came with an addon or was updated
/// does not start talking to the internet by itself. Host only. Asynchronous, the game never waits for an answer; s&amp;box resolves and
/// refuses private addresses, redirects included (engine: Http.cs).
/// The console names the host, never the whole address: the path of a webhook is its password.
/// </summary>
internal static class PluginHttp
{
	[ConVar( "rl_plugins_http", ConVarFlags.Saved, Help = "Server plugins that may send web requests, comma separated (e.g. DiscordChat), or * for all; empty: none" )]
	public static string Allowed { get; internal set; } = "";   // internal: a plugin could write it itself otherwise

	/// <summary>Lifts the limits of <see cref="PluginHttpRules"/> only: <see cref="Allowed"/> still decides who goes online. What s&amp;box holds
	/// remains: 128 MB for a compressed answer, 2 hours.</summary>
	[ConVar( "rl_plugins_http_unlimited", ConVarFlags.Saved, Help = "Server plugins of rl_plugins_http whose web requests have no limit of number, size or time, comma separated, or * for all; empty: none" )]
	public static string Unlimited { get; internal set; } = "";   // internal: same reason

	static readonly Dictionary<string, PluginHttpRules.Budget> _budgets = new( StringComparer.OrdinalIgnoreCase );
	static readonly LogThrottle _warnings = new( 60 );

	/// <summary>False: nothing left, the console says why, and <paramref name="done"/> will not be called.</summary>
	internal static bool Send( RustPlugin plugin, string method, string url, string body, Dictionary<string, string> headers, Action<PluginHttpReply> done )
	{
		if ( !Networking.IsHost ) return false;
		method = (method ?? "").Trim().ToUpperInvariant();
		if ( !_budgets.TryGetValue( plugin.Name, out var budget ) ) _budgets[plugin.Name] = budget = new();
		var unlimited = PluginHttpRules.Listed( Unlimited, plugin.Name );
		var refused = !PluginHttpRules.Listed( Allowed, plugin.Name ) ? $"web requests are off for this plugin. To allow them, add its name: rl_plugins_http {plugin.Name}"
			: PluginHttpRules.Wrong( method, url, body, unlimited )
			?? headers?.Keys.Where( h => !Http.IsHeaderAllowed( h ) ).Select( h => $"s&box does not let a game set the header '{h}'" ).FirstOrDefault()
			?? budget.Take( RealTime.Now, unlimited );
		if ( refused is not null ) { Warn( plugin, $"not sent to {PluginHttpRules.Host( url )}: {refused}" ); return false; }
		Run( plugin, budget, unlimited, method, url, body, headers, done );
		return true;
	}

	static async void Run( RustPlugin plugin, PluginHttpRules.Budget budget, bool unlimited, string method, string url, string body, Dictionary<string, string> headers, Action<PluginHttpReply> done )
	{
		var reply = new PluginHttpReply();
		try
		{
			using var limit = new CancellationTokenSource( unlimited ? -1 : PluginHttpRules.TimeoutSeconds * 1000 );
			var header = headers?.FirstOrDefault( h => h.Key.Equals( "Content-Type", StringComparison.OrdinalIgnoreCase ) ).Value;
			using var content = string.IsNullOrEmpty( body ) ? null : new System.Net.Http.StringContent( body, Encoding.UTF8, PluginHttpRules.BodyType( header ) );
			// StringContent takes a type without parameters, and a multipart body cannot be read without its boundary
			if ( content is not null && PluginHttpRules.BodyTypeWithParameters( header ) is { } whole )
			{
				content.Headers.Remove( "Content-Type" );
				content.Headers.Add( "Content-Type", whole );
			}
			var others = headers?.Where( h => !h.Key.Equals( "Content-Type", StringComparison.OrdinalIgnoreCase ) ).ToDictionary( h => h.Key, h => h.Value );
			// shortcut: the whole answer is in memory before its size is known; read it as a stream when s&box gives the status with one
			using var response = await Http.RequestAsync( url, method, content, others, cancellationToken: limit.Token );
			reply.Status = (int)response.StatusCode;
			if ( response.Headers.TryGetValues( "Retry-After", out var wait ) ) reply.RetryAfter = PluginHttpRules.Seconds( wait.FirstOrDefault() );
			// before making the text, on the game's thread. A HEAD answer gives the length of a body it does not send
			reply.Error = method == "HEAD" ? "" : PluginHttpRules.TooBig( response.Content.Headers.ContentLength, unlimited ) ?? "";
			if ( reply.Error == "" )
			{
				var text = await response.Content.ReadAsStringAsync();
				reply.Error = PluginHttpRules.TooBig( text.Length, unlimited ) ?? "";
				if ( reply.Error == "" ) reply.Text = text;
			}
		}
		catch ( OperationCanceledException ) { reply.Error = unlimited ? "no answer in time" : $"no answer in {PluginHttpRules.TimeoutSeconds} s"; }
		catch ( Exception e ) { reply.Error = PluginHttpRules.Clean( (e.InnerException ?? e).Message, url ); }
		finally { budget.Done(); }

		// stopped or restarted meanwhile: its callback belongs to a script that is gone
		if ( !PluginHost.Runs( plugin ) ) return;
		if ( done is not null ) PluginHost.Call( plugin, "web answer", _ => done( reply ) );
		else if ( !reply.Ok ) Warn( plugin, $"{method} {PluginHttpRules.Host( url )}: {(reply.Error != "" ? reply.Error : $"HTTP {reply.Status}")}" );
	}

	static void Warn( RustPlugin plugin, string text )
	{
		if ( _warnings.Allow( $"{plugin.Name} {text}", RealTime.Now, out var hidden ) ) Log.Warning( $"[Plugins] {plugin.Name}: {text}{LogThrottle.More( hidden )}" );
	}
}
