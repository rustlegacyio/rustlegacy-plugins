using System.Text.RegularExpressions;

namespace RustLegacy;

/// <summary>
/// A chat line of a plugin made of pieces: text, links, buttons and icons (<see cref="RustPlugin.Reply( RustPlayer, PluginChat )"/>). A click runs one of
/// the plugins' chat commands, as if the player had typed it. Pieces rather than tags in a text: a player's name or message put in a
/// line is always plain text, it can never become a button. Engine-free: tools/tests/WhisperTests.
/// </summary>
public sealed class PluginChat
{
	public const int MaxParts = 40;
	/// <summary>Characters of a whole line.</summary>
	public const int MaxText = 600;
	/// <summary>Characters of a piece's <see cref="PluginChatPart.Css"/>: a longer one is dropped whole.</summary>
	public const int MaxCss = 200;

	public List<PluginChatPart> Parts { get; set; } = new();

	/// <summary>Plain text: no tags, but <c>:emojis:</c> work.</summary>
	public PluginChat Text( string text, string color = "", bool bold = false ) => Add( new() { Text = text, Color = color, Bold = bold } );
	/// <summary>Underlined text that runs a chat command ("/vote day").</summary>
	public PluginChat Link( string text, string command, string tooltip = "", string color = "" ) => Add( new() { Text = text, Command = command, Tooltip = tooltip, Color = color } );
	/// <summary>A small button that runs a chat command; <paramref name="icon"/> as in <see cref="Icon"/>.</summary>
	public PluginChat Button( string label, string command, string icon = "", string tooltip = "", string color = "" ) => Add( new() { Text = label, Command = command, Icon = icon, Tooltip = tooltip, Color = color, Button = true } );
	/// <summary>A Material icon ("star"), an item's ("M4"), or an image (<see cref="RichChat.SafeImagePath"/>).</summary>
	public PluginChat Icon( string icon, string color = "", string tooltip = "" ) => Add( new() { Icon = icon, Color = color, Tooltip = tooltip } );
	/// <summary>An item's picture by its name ("M4", as in the admin menu), its name as tooltip, then " x2" when <paramref name="amount"/> is above 0.</summary>
	public PluginChat Item( string item, int amount = 0, string tooltip = "" )
	{
		Icon( item, "", tooltip is { Length: > 0 } ? tooltip : item );
		if ( amount <= 0 ) return this;
		var picture = Parts[^1];
		Text( $" x{amount}" );
		_amountOf = (Parts[^1], picture);
		return this;
	}
	/// <summary>The amount <see cref="Item"/> put after its picture, and that picture: <see cref="Style"/> goes on the picture.</summary>
	(PluginChatPart Amount, PluginChatPart Picture) _amountOf;
	/// <summary>CSS on the last piece, or on the picture of an <see cref="Item"/> just before ("background-color: #332200; border-radius: 4px; padding: 0 4px"), filtered on each player's machine as a
	/// theme's (<see cref="PluginCss.Paint"/>): colors, edges, fonts, a little padding; nothing that moves, hides or loads a file.</summary>
	public PluginChat Style( string css )
	{
		if ( Parts.Count == 0 ) return this;
		var last = Parts[^1];
		(last == _amountOf.Amount ? _amountOf.Picture : last).Css = css ?? "";
		return this;
	}
	/// <summary>What follows goes on the line below, in the same chat line.</summary>
	public PluginChat NewLine() => Add( new() { Break = true } );

	PluginChat Add( PluginChatPart part )
	{
		Parts.Add( part );
		return this;
	}

	/// <summary>The pieces as they may be shown, checked by the host before it sends them and by each player's machine: one line, bounded. A command
	/// that is empty or longer than <paramref name="maxCommand"/> leaves its text, not clickable.</summary>
	public List<PluginChatPart> Bounded( int maxCommand )
	{
		var kept = new List<PluginChatPart>();
		var left = MaxText;
		foreach ( var p in Parts ?? new() )
		{
			if ( kept.Count == MaxParts || left <= 0 ) break;
			if ( p is null ) continue;
			var text = OneLine( p.Text, left );
			left -= text.Length;
			var command = (p.Command ?? "").Trim();
			if ( command.Length > maxCommand || command.Any( char.IsControl ) ) command = "";
			if ( text.Length == 0 && string.IsNullOrWhiteSpace( p.Icon ) && !p.Break ) continue;
			kept.Add( new() { Text = text, Command = command, Icon = p.Icon ?? "", Color = p.Color ?? "", Tooltip = OneLine( p.Tooltip, 200 ), Bold = p.Bold, Button = p.Button, Break = p.Break,
				Css = CssLength( p.Css ) <= MaxCss ? PluginCss.Paint( p.Css ) : "" } );
		}
		return kept;
	}

	/// <summary>The bounded pieces as the chat lays them out, one after the other: a text word by word, so that the line can wrap anywhere.</summary>
	public static List<ChatPiece> Layout( IEnumerable<PluginChatPart> parts, Func<string, bool> known, Func<string, string> rest )
	{
		var pieces = new List<ChatPiece>();
		foreach ( var p in parts )
		{
			if ( p.Break ) { pieces.Add( new( "", null, false, p ) ); continue; }
			if ( p.Command.Length > 0 ) { pieces.Add( new( p.Text, null, false, p ) ); continue; }
			if ( p.Icon.Length > 0 ) pieces.Add( new( "", null, p.Text.Length > 0, p ) );
			if ( p.Text.StartsWith( ' ' ) && pieces.Count > 0 ) pieces[^1] = pieces[^1] with { Space = true };
			// a styled text stays whole: its background and edges go around it, not around each word; only a server's emoji, a picture, cuts it
			if ( p.Css.Length > 0 )
			{
				var first = pieces.Count;
				foreach ( var w in EmojiText.Split( p.Text.Trim(), known, rest ) )
				{
					if ( pieces.Count > first && w.Emoji is null && pieces[^1].Emoji is null ) pieces[^1] = pieces[^1] with { Text = $"{pieces[^1].Text} {w.Text}", Space = w.Space };
					else pieces.Add( w with { Part = p } );
				}
				if ( pieces.Count > first && p.Text.EndsWith( ' ' ) ) pieces[^1] = pieces[^1] with { Space = true };
				continue;
			}
			pieces.AddRange( EmojiText.Split( p.Text, known, rest ).Select( w => w with { Part = p } ) );
		}
		return pieces;
	}

	/// <summary>Without the spaces and the last ";" that <see cref="PluginCss.Paint"/> adds: what the host accepted must pass again on each player's machine.</summary>
	static int CssLength( string css ) => (css ?? "").Replace( ": ", ":" ).Replace( "; ", ";" ).TrimEnd( ';' ).Length;

	static string OneLine( string text, int max )
	{
		text = (text ?? "").Replace( "\r", "" ).Replace( '\n', ' ' ).Replace( '\t', ' ' );
		return text.Length > max ? text[..max] : text;
	}
}

/// <summary>One piece of a <see cref="PluginChat"/>.</summary>
public sealed class PluginChatPart
{
	public string Text { get; set; } = "";
	public string Command { get; set; } = "";
	public string Icon { get; set; } = "";
	public string Color { get; set; } = "";
	public string Tooltip { get; set; } = "";
	public bool Bold { get; set; }
	public bool Button { get; set; }
	/// <summary>Inline CSS of the piece (<see cref="PluginChat.Style"/>), filtered by <see cref="PluginCss.Paint"/>.</summary>
	public string Css { get; set; } = "";
	/// <summary>Nothing to show: what follows goes on the line below (<see cref="PluginChat.NewLine"/>).</summary>
	public bool Break { get; set; }
}

/// <summary>One panel of a chat line: a word, an emoji of the server by its name, an item by its title (<see cref="Item"/>: its picture and name), or, when
/// <see cref="Part"/> has a command, a link or a button. <see cref="Space"/>: a space follows it. A player's own words never have a <see cref="Part"/>.</summary>
public readonly record struct ChatPiece( string Text, string Emoji, bool Space, PluginChatPart Part = null, string Item = null );

/// <summary>The server's own emojis in a text, <c>:name:</c> (<see cref="RustPlugin.AddEmoji"/>). Engine-free: tools/tests/WhisperTests.</summary>
public static class EmojiText
{
	static readonly Regex Code = new( ":([a-zA-Z0-9_-]{1,32}):" );

	/// <summary>From a file or a plugin: lower case, what cannot be typed between two ":" as "_"; null when nothing is left.</summary>
	public static string Name( string name )
	{
		name = Regex.Replace( (name ?? "").Trim().Trim( ':' ).ToLowerInvariant(), "[^a-z0-9_-]+", "_" ).Trim( '_' );
		return name.Length is 0 or > 32 ? null : name;
	}

	public static bool Any( string text, Func<string, bool> known ) => Code.Matches( text ?? "" ).Any( m => known( m.Groups[1].Value.ToLowerInvariant() ) );

	/// <summary>The words and the server's emojis of a text, to lay out one after the other; <paramref name="rest"/> is what the game's own codes do to the rest.</summary>
	public static List<ChatPiece> Split( string text, Func<string, bool> known, Func<string, string> rest )
	{
		text ??= "";
		var pieces = new List<ChatPiece>();
		var at = 0;
		void Words( string plain )
		{
			if ( plain.Length == 0 ) return;
			var words = rest( plain ).Split( ' ' );
			for ( var i = 0; i < words.Length; i++ )
			{
				var space = i < words.Length - 1;
				if ( words[i].Length > 0 ) pieces.Add( new( words[i], null, space ) );
				else if ( space && pieces.Count > 0 ) pieces[^1] = pieces[^1] with { Space = true };   // after an emoji, or several in a row
			}
		}
		for ( var m = Code.Match( text ); m.Success; )
		{
			var name = m.Groups[1].Value.ToLowerInvariant();
			// "a:b:pepe:": the last ":" of what is not an emoji may open the next one
			if ( !known( name ) ) { m = Code.Match( text, m.Index + m.Length - 1 ); continue; }
			Words( text[at..m.Index] );
			pieces.Add( new( null, name, false ) );
			at = m.Index + m.Length;
			m = Code.Match( text, at );
		}
		Words( text[at..] );
		return pieces;
	}

	/// <summary>Each <c>:name:</c> that <paramref name="emoji"/> knows (lower case) replaced by what it gives; the others left as typed.</summary>
	public static string Replace( string text, Func<string, string> emoji )
	{
		if ( string.IsNullOrEmpty( text ) || !text.Contains( ':' ) ) return text;
		var sb = new System.Text.StringBuilder();
		var at = 0;
		for ( var m = Code.Match( text ); m.Success; )
		{
			if ( emoji( m.Groups[1].Value.ToLowerInvariant() ) is not { } found ) { m = Code.Match( text, m.Index + m.Length - 1 ); continue; }
			sb.Append( text, at, m.Index - at ).Append( found );
			at = m.Index + m.Length;
			m = Code.Match( text, at );
		}
		return sb.Append( text, at, text.Length - at ).ToString();
	}

	/// <summary>"nice :pe": the name that is exactly what follows the last ":" (at the start or after a space or an emoji), then those starting with it,
	/// then those that only contain it, each with the text it fills; within each, <paramref name="group"/> first (lowest), then by name.</summary>
	public static IEnumerable<(string Name, string Fill)> Suggest( string text, IEnumerable<string> names, Func<string, int> group = null )
	{
		text ??= "";
		var at = text.LastIndexOf( ':' );
		if ( at < 0 || (at > 0 && text[at - 1] is not (' ' or ':')) ) return Enumerable.Empty<(string, string)>();
		var partial = text[(at + 1)..];
		if ( partial.Length == 0 || !Regex.IsMatch( partial, "^[a-zA-Z0-9_-]+$" ) ) return Enumerable.Empty<(string, string)>();
		return names.Where( n => n.Contains( partial, StringComparison.OrdinalIgnoreCase ) )
			.OrderBy( n => n.Equals( partial, StringComparison.OrdinalIgnoreCase ) ? 0 : n.StartsWith( partial, StringComparison.OrdinalIgnoreCase ) ? 1 : 2 )
			.ThenBy( n => group?.Invoke( n ) ?? 0 ).ThenBy( n => n, StringComparer.Ordinal )
			.Select( n => (n, $"{text[..at]}:{n}: ") );
	}
}
