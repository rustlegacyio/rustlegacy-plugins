using System.Text.RegularExpressions;

namespace RustLegacy;

/// <summary>
/// What a plugin may send over HTTP (<see cref="PluginHttp"/>): which plugins, how much, and what may be written about it in the console.
/// The limits hold for every plugin the server owner did not name in rl_plugins_http_unlimited.
/// No engine here: tested in tools/tests/PluginContentTests.
/// </summary>
public static class PluginHttpRules
{
	/// <summary>Requests of one plugin that still wait for their answer.</summary>
	public const int MaxUnderWay = 8;
	public const int PerMinute = 120;
	/// <summary>Characters.</summary>
	public const int MaxBody = 256 * 1024;
	public const int MaxReply = 1024 * 1024;
	public const int TimeoutSeconds = 15;

	/// <summary>Ends what the console says of a limit: how the server owner lifts it.</summary>
	const string Lift = " (rl_plugins_http_unlimited lifts the limits)";

	static readonly string[] Methods = { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD" };

	/// <summary>One plugin's requests: when each of the last minute left, and how many wait for their answer.</summary>
	public sealed class Budget
	{
		readonly Queue<double> _sent = new();
		public int UnderWay { get; private set; }

		/// <summary>Counts one more request; otherwise why not, and nothing is counted. <paramref name="unlimited"/>: always counted, so
		/// the limits are right again as soon as the plugin leaves the list.</summary>
		public string Take( double now, bool unlimited = false )
		{
			while ( _sent.Count > 0 && now - _sent.Peek() >= 60 ) _sent.Dequeue();
			if ( !unlimited && UnderWay >= MaxUnderWay ) return $"{MaxUnderWay} requests already wait for their answer{Lift}";
			if ( !unlimited && _sent.Count >= PerMinute ) return $"{PerMinute} requests a minute at most{Lift}";
			_sent.Enqueue( now );
			UnderWay++;
			return null;
		}

		public void Done() => UnderWay = Math.Max( 0, UnderWay - 1 );
	}

	/// <summary><paramref name="list"/> (rl_plugins_http, rl_plugins_http_unlimited) names this plugin, or all of them with "*".</summary>
	public static bool Listed( string list, string plugin ) =>
		(list ?? "").Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ).Any( n => n == "*" || n.Equals( plugin, StringComparison.OrdinalIgnoreCase ) );

	/// <summary>Why this request cannot leave, or null. s&amp;box then decides on the address itself (private networks).</summary>
	public static string Wrong( string method, string url, string body, bool unlimited = false )
	{
		if ( !Methods.Contains( method ) ) return $"the method is one of {string.Join( ", ", Methods )}";
		if ( !Uri.TryCreate( url, UriKind.Absolute, out var uri ) || uri.Scheme is not ("http" or "https") ) return "the address starts with https:// or http://";
		return !unlimited && body is { Length: > MaxBody } ? $"the body is over {MaxBody / 1024} KB{Lift}" : null;
	}

	/// <summary>Why an answer of this length is not given to the plugin, or null; no length: not known yet.</summary>
	public static string TooBig( long? length, bool unlimited ) => !unlimited && length > MaxReply ? $"the answer is over {MaxReply / 1024} KB{Lift}" : null;

	/// <summary>All the console may say of an address: a Discord webhook's path is its password, and logs get shared.</summary>
	public static string Host( string url ) => Uri.TryCreate( url, UriKind.Absolute, out var uri ) && uri.Host.Length > 0 ? uri.Host : "?";

	/// <summary>An engine error without the addresses it quotes ("Access to 'https://...' is not allowed"): <paramref name="url"/>, the one asked
	/// for, as given and as the engine writes it (%20 becomes a space), then any other, up to the last quote when there is one.</summary>
	public static string Clean( string error, string url = null )
	{
		var text = error ?? "";
		if ( Uri.TryCreate( url, UriKind.Absolute, out var uri ) )
			foreach ( var form in new[] { url, uri.ToString(), uri.AbsoluteUri, Uri.UnescapeDataString( url ) }.OrderByDescending( f => f.Length ) )
				text = text.Replace( form, Host( url ), StringComparison.OrdinalIgnoreCase );
		return Regex.Replace( text, @"(['""])\w+://.*\1|\S*://\S*", m => Host( m.Value.Trim( '\'', '"', '(', ')', ',', '.' ) ) );
	}

	/// <summary>The type of a Content-Type header, without its "; charset=...": the body always leaves in UTF-8.</summary>
	public static string BodyType( string header ) => (header ?? "").Split( ';' )[0].Trim() is { Length: > 0 } type ? type : "application/json";

	/// <summary>The whole Content-Type to send when the header has more than a type and a charset (the boundary of a multipart body); otherwise null.</summary>
	public static string BodyTypeWithParameters( string header )
	{
		var rest = (header ?? "").Split( ';' ).Skip( 1 )
			.Where( p => p.Trim().Length > 0 && !p.Split( '=' )[0].Trim().Equals( "charset", StringComparison.OrdinalIgnoreCase ) ).ToArray();
		return rest.Length > 0 ? $"{BodyType( header )}; charset=utf-8;{string.Join( ";", rest )}" : null;
	}

	/// <summary>Retry-After in seconds; 0 without one, or when it is a date.</summary>
	public static float Seconds( string retryAfter ) =>
		float.TryParse( retryAfter, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s ) && s > 0 && s < 86400 ? s : 0;
}
