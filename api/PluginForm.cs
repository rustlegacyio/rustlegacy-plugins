using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RustLegacy;

/// <summary>A field of a plugin menu's form (<c>PluginMenu.Fields</c>). Its value replaces <c>{Id}</c> in the command of the button clicked, as
/// one word whatever was typed: the plugin reads it in <c>ChatCommand.Args</c> and checks it, like anything a player types.</summary>
public sealed class PluginMenuField
{
	public string Id { get; set; } = "";
	public string Label { get; set; } = "";
	/// <summary>"text", "number", "toggle" ("1" or "0"), "choice" (one of <see cref="Options"/>), "slider" (<see cref="Min"/> to
	/// <see cref="Max"/>), "item" (an item picked by its icon, among <see cref="Options"/> or all of them), "free" (a text with other
	/// signs than <see cref="PluginForm.Clean"/> lets through: an address) or "secret" (the same, left out of the log: a password).</summary>
	public string Type { get; set; } = "text";
	public string Value { get; set; } = "";
	public List<string> Options { get; set; } = new();
	/// <summary>Of a "choice", one for each option: a small 3D picture left of its name. The options then line up in columns.</summary>
	public List<PluginPreview> Pictures { get; set; }
	/// <summary>Of a "choice", one for each option: options in a row with the same one sit under it, as a heading.</summary>
	public List<string> Groups { get; set; }
	public float Min { get; set; }
	public float Max { get => _max ?? 100f; set => _max = value; }
	float? _max;
	/// <summary>The plugin set <see cref="Max"/> itself: a "number" without one has no upper end.</summary>
	internal bool HasMax => _max is not null;
	/// <summary>Step of a slider; 0: 1.</summary>
	public float Step { get; set; }
	/// <summary>Small line under the label (rich text).</summary>
	public string Hint { get; set; } = "";
	/// <summary>Grey text of an empty text or number field.</summary>
	public string Placeholder { get; set; } = "";
}

/// <summary>A figure at the top of a plugin menu (<c>PluginMenu.Stats</c>): "128" over "Kills".</summary>
public sealed class PluginMenuStat
{
	public string Label { get; set; } = "";
	public string Value { get; set; } = "";
	/// <summary>As <c>PluginNotice.Icon</c>.</summary>
	public string Icon { get; set; } = "";
	public string Color { get; set; } = "";
}

/// <summary>A box of a plugin menu (<c>PluginMenu.Boxes</c>): the player drags its cards to another box, the plugin hears of it
/// (<c>OnMenuDrop</c>) and shows the window again as it now is.</summary>
public sealed class PluginMenuBox
{
	public string Id { get; set; } = "";
	/// <summary>Rich text.</summary>
	public string Title { get; set; } = "";
	/// <summary>Of its title; "": the window's.</summary>
	public string Color { get; set; } = "";
	public List<PluginMenuCard> Cards { get; set; } = new();
	/// <summary>It takes nothing more from this many cards on; 0: no limit.</summary>
	public int Max { get; set; }
	/// <summary>Nothing can be dropped in it; its cards can still leave.</summary>
	public bool Locked { get; set; }

	/// <summary>This card may go from one box to the other. The player's machine asks it to light the boxes; the host asks it again of the window
	/// it showed them, so that a modified game cannot move what is not there.</summary>
	public static bool CanDrop( List<PluginMenuBox> boxes, string card, string from, string to )
	{
		var source = boxes?.FirstOrDefault( b => b?.Id == from );
		var target = boxes?.FirstOrDefault( b => b?.Id == to );
		return source is not null && target is not null && source != target && !target.Locked && (target.Max <= 0 || (target.Cards?.Count ?? 0) < target.Max)
			&& source.Cards?.Any( c => c is not null && c.Id == card && !c.Fixed ) == true;
	}
}

public sealed class PluginMenuCard
{
	public string Id { get; set; } = "";
	/// <summary>Rich text.</summary>
	public string Label { get; set; } = "";
	/// <summary>As <c>PluginNotice.Icon</c>: an item's name, a Material icon, an image.</summary>
	public string Icon { get; set; } = "";
	/// <summary>A colored edge, as a button's.</summary>
	public string Color { get; set; } = "";
	/// <summary>Right of the label: an amount, a price (rich text).</summary>
	public string Note { get; set; } = "";
	public string Tooltip { get; set; } = "";
	/// <summary>It stays where it is.</summary>
	public bool Fixed { get; set; }
}

/// <summary>What a menu's fields send: one word each, so that a space typed in one never shifts the next. No engine types: tested by
/// tools/tests/PluginContentTests.</summary>
public static class PluginForm
{
	/// <summary>Stands for a space inside a word of a command; alone, an empty value.</summary>
	const char Space = '\u00a0';
	/// <summary>First character of a word that came from a "secret" field; it shows nothing.</summary>
	const char Secret = '\u2060';

	/// <summary>Letters, digits, spaces and . , ' _ - only: nothing that could look like a second command or a tag.</summary>
	public static string Clean( string typed ) => new string( (typed ?? "").Where( c => char.IsLetterOrDigit( c ) || c is ' ' or '.' or ',' or '\'' or '_' or '-' ).ToArray() ).Trim();

	/// <summary>Player's machine: the value as one word of the command.</summary>
	public static string ToWord( string value, string type = "text" )
	{
		// no tag, and no brace that another field would fill
		var clean = type is "free" or "secret" ? new string( (value ?? "").Where( c => !char.IsControl( c ) && c is not ('<' or '>' or '{' or '}' or Secret) ).ToArray() ).Trim() : Clean( value );
		if ( clean.Length > 64 ) clean = clean[..64];
		var word = clean.Length == 0 ? Space.ToString() : clean.Replace( ' ', Space );
		return type == "secret" ? Secret + word : word;
	}

	/// <summary>Host: a command as the activity log keeps it, without what a player typed in a "secret" field. <paramref name="asked"/>: the window
	/// they had before the command has such a field; without one, a modified client put the mark there to hide its words.</summary>
	public static string ForLog( string command, bool asked = true ) => WithoutPassword( command.IndexOf( Secret ) < 0 ? command
		: !asked ? command.Replace( Secret.ToString(), "" )
		: string.Join( ' ', command.Split( ' ' ).Select( w => w.StartsWith( Secret ) ? "***" : w ) ) );

	/// <summary>Archipelago's "/ap connect address slot password" typed in the chat, where no field marks the password.</summary>
	static string WithoutPassword( string command )
	{
		var words = command.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
		return words.Length > 4 && words[0].TrimStart( '/' ).Equals( "ap", StringComparison.OrdinalIgnoreCase ) && words[1].Equals( "connect", StringComparison.OrdinalIgnoreCase )
			? $"{string.Join( ' ', words.Take( 4 ) )} ***" : command;
	}

	/// <summary>Host: the word back to what the player set.</summary>
	public static string FromWord( string word ) => word.IndexOf( Space ) < 0 && word.IndexOf( Secret ) < 0 ? word : word.TrimStart( Secret ).Replace( Space, ' ' ).Trim();

	/// <summary>Host: the words of a command. No plain Trim: it would take an empty last field, a lone <see cref="Space"/>, with it.</summary>
	public static string[] Words( string command )
	{
		var words = (command ?? "").Trim( ' ', '\t', '\r', '\n' ).TrimStart( '/' ).Split( ' ', StringSplitOptions.RemoveEmptyEntries );
		for ( var i = 1; i < words.Length; i++ ) words[i] = FromWord( words[i] );
		return words;
	}

	public static float Number( string value, float other ) => float.TryParse( value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v ) && float.IsFinite( v ) ? v : other;
	public static float StepOf( PluginMenuField f ) => f.Step > 0f ? f.Step : 1f;

	/// <summary>Player's machine: what a "number" keeps of what is typed. Digits, a sign when <see cref="PluginMenuField.Min"/> is below 0, a point
	/// when its step has one; never over <see cref="PluginMenuField.Max"/>, unless that is the 100 nobody chose.</summary>
	public static string Typed( string typed, PluginMenuField f )
	{
		var kept = "";
		foreach ( var c in typed ?? "" )
			if ( char.IsAsciiDigit( c ) || c == '-' && kept == "" && f.Min < 0f || c == '.' && StepOf( f ) % 1f != 0f && !kept.Contains( '.' ) ) kept += c;
		if ( kept.Length > 12 ) kept = kept[..12];
		return f.Max != 100f && Number( kept, 0f ) > f.Max ? f.Max.ToString( "0.###", CultureInfo.InvariantCulture ) : kept;
	}

	/// <summary>The nearest step of a slider, inside its ends.</summary>
	public static string Snap( float value, PluginMenuField f )
	{
		var step = StepOf( f );
		var v = f.Min + MathF.Round( (value - f.Min) / step ) * step;
		var max = f.Type == "number" && !f.HasMax ? float.MaxValue : f.Max;
		return Math.Clamp( v, f.Min, MathF.Max( f.Min, max ) ).ToString( "0.###", CultureInfo.InvariantCulture );
	}
}
