using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RustLegacy;

/// <summary>
/// The CSS a server plugin may put on the HUD (<c>SetHudStyle</c>, the Css fields of its notices and blocks), filtered by every
/// client: it comes from the server. Known properties only, plain values, no url( ... ) (it would make each player's PC call
/// any address). No engine types: tested by tools/tests/PluginContentTests.
/// </summary>
public static class PluginCss
{
	public const int MaxLength = 1000;

	static readonly HashSet<string> Properties = new( StringComparer.Ordinal )
	{
		"left", "right", "top", "bottom", "width", "height", "min-width", "max-width", "min-height", "max-height", "position",
		"margin", "margin-left", "margin-right", "margin-top", "margin-bottom",
		"padding", "padding-left", "padding-right", "padding-top", "padding-bottom",
		"display", "flex-direction", "flex-grow", "flex-shrink", "align-items", "justify-content", "gap", "overflow",
		"opacity", "transform", "transform-origin", "color", "background-color", "background-image", "background-tint", "image-rendering",
		"border", "border-left", "border-right", "border-top", "border-bottom", "border-color", "border-width", "border-radius", "box-shadow",
		"font-family", "font-size", "font-weight", "font-style", "font-smooth", "text-align", "text-shadow", "text-stroke",
		"text-transform", "letter-spacing", "line-height", "white-space",
	};
	/// <summary>Those that can hide a part or move it away: not for a theme (<see cref="Paint"/>), whose windows must keep their Close button.</summary>
	static readonly HashSet<string> Layout = new( StringComparer.Ordinal )
	{
		"left", "right", "top", "bottom", "width", "height", "min-width", "max-width", "min-height", "max-height", "position",
		"margin", "margin-left", "margin-right", "margin-top", "margin-bottom",
		"display", "flex-direction", "flex-grow", "flex-shrink", "align-items", "justify-content", "overflow",
		"opacity", "transform", "transform-origin", "white-space",
	};
	static readonly Regex Huge = new( @"\d{3,}(\.\d+)?px|\d(em|rem|vh|vw|vmin|vmax)", RegexOptions.IgnoreCase );
	/// <summary>The properties that make a part bigger, where a bare number is pixels too; the colors in their value are no sizes.</summary>
	static readonly Regex Sized = new( @"^(padding|font-size|letter-spacing|line-height|gap|border(?!-radius))" );
	static readonly Regex HugeNumber = new( @"(?<![#\w.])(\d{3,}|[\d.]+e)|%", RegexOptions.IgnoreCase );
	static readonly Regex Brackets = new( @"\([^()]*\)" );
	static readonly HashSet<string> Functions = new( StringComparer.OrdinalIgnoreCase )
		{ "rgb", "rgba", "linear-gradient", "radial-gradient", "translate", "translateX", "translateY", "scale", "rotate", "skew" };
	static readonly Regex Value = new( @"^[A-Za-z0-9 #%.,()\-]{1,160}$" );
	static readonly Regex Call = new( @"([A-Za-z\-]*)\s*\(" );

	/// <summary>The declarations of <paramref name="css"/> that pass, as "name: value; name: value;"; "" when none does.</summary>
	public static string Safe( string css ) => Keep( css, false );
	/// <summary>The same, colours, pictures, edges, fonts and padding only (<see cref="PluginTheme.Css"/>).</summary>
	public static string Paint( string css ) => Keep( css, true );

	static string Keep( string css, bool paint )
	{
		if ( string.IsNullOrWhiteSpace( css ) || css.Length > MaxLength ) return "";
		var kept = "";
		foreach ( var part in css.Split( ';' ) )
		{
			var colon = part.IndexOf( ':' );
			if ( colon < 0 ) continue;
			var name = part[..colon].Trim().ToLowerInvariant();
			var value = part[(colon + 1)..].Trim();
			if ( !Properties.Contains( name ) || !Value.IsMatch( value ) || value.Count( c => c == '(' ) != value.Count( c => c == ')' ) ) continue;
			if ( paint && (Layout.Contains( name ) || Huge.IsMatch( value ) || (Sized.IsMatch( name ) && HugeNumber.IsMatch( Brackets.Replace( value, "" ) ))) ) continue;
			if ( Call.Matches( value ).Any( m => !Functions.Contains( m.Groups[1].Value ) ) ) continue;
			if ( name == "background-image" && value != "none" && !value.Contains( "-gradient", StringComparison.OrdinalIgnoreCase ) ) continue;   // a bare file name
			kept += $"{name}: {value}; ";
		}
		return kept.TrimEnd();
	}
}

/// <summary>Where the player puts an element of the plugins' HUD. No engine types: tested by tools/tests/PluginContentTests.</summary>
public static class HudPlaceRules
{
	/// <summary>The place, 0 to 100 as <see cref="PluginHudBlock.X"/>, of an element <paramref name="size"/> pixels wide whose left edge is at
	/// <paramref name="from"/> on a screen of <paramref name="room"/> pixels: a share of the space left, so that it stays inside any screen.</summary>
	public static float Share( float from, float size, float room ) => room - size < 1f ? 50f : Math.Clamp( from / (room - size) * 100f, 0f, 100f );
}

/// <summary>Where a point goes on a <see cref="PluginHudTrack"/>. No engine types: tested by tools/tests/PluginContentTests.</summary>
public static class HudTrackRules
{
	/// <summary>0 to 1 from the left and from the top, held inside, of a point that far from the bottom left corner; <paramref name="wx"/>,
	/// <paramref name="wy"/>, <paramref name="wz"/>: how far the top right one is.</summary>
	public static (float X, float Y) Place( float dx, float dy, float dz, float wx, float wy, float wz )
	{
		static float Share( float part, float whole ) => float.IsFinite( part / whole ) ? Math.Clamp( part / whole, 0f, 1f ) : 0f;
		return (Share( dx * wx + dy * wy, wx * wx + wy * wy ), 1f - Share( dz, wz ));
	}
}

/// <summary>Where a point goes on a plugin's minimap. No engine types: tested by tools/tests/PluginContentTests.</summary>
public static class MinimapRules
{
	/// <summary>Pixels from the minimap's centre (right, down) of a point <paramref name="dx"/>, <paramref name="dy"/> world inches
	/// from the player; map up = world -X, right = +Y (as MapProjection), turned clockwise by <paramref name="turn"/> degrees.
	/// Out of the frame (<paramref name="half"/> pixels from the centre to its edge): held on it with <paramref name="edge"/>,
	/// else not inside.</summary>
	public static (float X, float Y, bool Inside) Place( float dx, float dy, float pxPerInch, float turn, float half, bool round, bool edge )
	{
		var r = turn * MathF.PI / 180f;
		float right = dy * pxPerInch, down = dx * pxPerInch;
		var x = right * MathF.Cos( r ) - down * MathF.Sin( r );
		var y = right * MathF.Sin( r ) + down * MathF.Cos( r );
		var reach = round ? MathF.Sqrt( x * x + y * y ) : MathF.Max( MathF.Abs( x ), MathF.Abs( y ) );
		if ( !float.IsFinite( reach ) ) return (0f, 0f, false);
		if ( reach <= half ) return (x, y, true);
		return edge ? (x * half / reach, y * half / reach, true) : (x, y, false);
	}
}
