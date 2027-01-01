using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RustLegacy;

/// <summary>What a plugin shows and a theme dresses. Theme: a theme's name; "": the plugin's own (<c>RustPlugin.Theme</c>), else the
/// server's (rl_plugin_theme).</summary>
public interface IThemed
{
	string Theme { get; set; }
}

/// <summary>A look for everything plugins show: windows, notices, HUD blocks, markers, reels and signs (<c>RustPlugin.AddTheme</c>). It
/// starts from one of the game's three themes; every value left empty keeps that one's. Colors are "#rrggbb" or "#rrggbbaa".</summary>
public sealed class PluginTheme
{
	/// <summary>a-z, 0-9 and -, 24 characters at most.</summary>
	public string Name { get; set; } = "";
	/// <summary>"modern", "legacy" or "rust".</summary>
	public string Base { get; set; } = "modern";
	/// <summary>The window, a notice, a card, a sign.</summary>
	public string Window { get; set; } = "";
	/// <summary>Behind the title and the tabs.</summary>
	public string Header { get; set; } = "";
	/// <summary>A line of a form, a figure, a line to read.</summary>
	public string Cell { get; set; } = "";
	/// <summary>A tile of a grid (a shop).</summary>
	public string Tile { get; set; } = "";
	/// <summary>Where one types, the rail of a slider, a switch that is off.</summary>
	public string Input { get; set; } = "";
	public string Button { get; set; } = "";
	/// <summary>The main button at the bottom of a window (Save): the lime one, or every one without a color when none is lime.</summary>
	public string Action { get; set; } = "";
	/// <summary>A button under the mouse.</summary>
	public string Hover { get; set; } = "";
	/// <summary>Behind what is chosen (a tab, a choice, a button); "" on modern and legacy: an edge of the accent instead.</summary>
	public string Selected { get; set; } = "";
	public string Border { get; set; } = "";
	public string Text { get; set; } = "";
	/// <summary>The small lines: hints, descriptions, the footer.</summary>
	public string Muted { get; set; } = "";
	/// <summary>In place of the default lime (#ccff00) of what plugins show; another color a plugin chose stays.</summary>
	public string Accent { get; set; } = "";
	/// <summary>"sans", "pixel", or the name of a font: one of a Workshop addon (fonts/*.ttf), or of Windows for those who have it.</summary>
	public string Font { get; set; } = "";
	/// <summary>Titles, tabs and buttons; "": <see cref="Font"/> when it is set.</summary>
	public string TitleFont { get; set; } = "";
	/// <summary>Of what is behind the window, 0 to 20 px; -1: the base's.</summary>
	public float Blur { get; set; } = -1f;
	/// <summary>0 to 6 px; -1: the base's.</summary>
	public float BorderWidth { get; set; } = -1f;
	/// <summary>Round corners, 0 to 24 px; -1: the base's.</summary>
	public float Radius { get; set; } = -1f;
	/// <summary>The line of the accent on top of a window, a card and a reel, 0 to 8 px; -1: the base's.</summary>
	public float Line { get; set; } = -1f;
	/// <summary>Pictures, by part (<see cref="PluginThemeSheet.Parts"/>), 12 at most.</summary>
	public Dictionary<string, PluginThemeImage> Images { get; set; } = new();
	/// <summary>More CSS, by part: colors, edges, fonts, shadows and padding (<see cref="PluginCss.Paint"/>).</summary>
	public Dictionary<string, string> Css { get; set; } = new();
}

/// <summary>A picture behind a part of a theme.</summary>
public sealed class PluginThemeImage
{
	/// <summary>A picture of the game or of a Workshop addon ("ui/my_addon/frame.png"), or an https address, as <c>PluginMenu.Image</c>.</summary>
	public string Image { get; set; } = "";
	/// <summary>"cover" (fills the part), "tile" (repeated) or "frame" (cut in nine: its corners and edges keep their size).</summary>
	public string Mode { get; set; } = "cover";
	/// <summary>1 to 512. Tile: its side on a 1080p screen; frame: its edge, in pixels of the picture.</summary>
	public float Size { get; set; } = 64f;
	/// <summary>"#rrggbb" the picture is multiplied by; "": none.</summary>
	public string Tint { get; set; } = "";
}

/// <summary>
/// The style sheet of a theme, laid over the game's .scss by each player's machine (<see cref="ThemeLook"/>). A server's theme is
/// text from outside: nothing of it reaches the sheet unchecked. No engine types: tested by tools/tests/PluginContentTests.
/// </summary>
public static class PluginThemeSheet
{
	public const int MaxThemes = 16, MaxJson = 12000, MaxImages = 12;

	static readonly Dictionary<string, string> Selectors = new()
	{
		["window"] = "&.window",
		["heading"] = "&.window .heading",
		["title"] = "&.window .title",
		["tabs"] = "&.window .tabs",
		["tab"] = "&.window .tab",
		["tab.on"] = "&.window .tab.on",
		["text"] = "&.window .text",
		["stat"] = "&.window .stat",
		["field"] = "&.window .field",
		["choice"] = "&.window .field .choice",
		["choice.on"] = "&.window .field .choice.on",
		["search"] = "&.window .search",
		["button"] = "&.window .button",
		["button.off"] = "&.window .button.off",
		["tile"] = "&.window .buttons.grid .button",
		["footer"] = "&.window .footer",
		["notice"] = "&.notice.toast, &.notice.banner, &.notice.kill",
		["block"] = "&.block.dressed",
		["marker"] = "&.marker",
		["reel"] = "&.reel",
		["sign"] = "&.sign.board",
		["sign.name"] = "&.sign .name",
		["sign.note"] = "&.sign .note",
	};
	public static readonly string[] Parts = Selectors.Keys.ToArray();

	static readonly PluginTheme Modern = new()
	{
		Name = "modern", Window = "#222121", Header = "#181717", Cell = "#1b1b1b", Tile = "#3a3939", Input = "#161616", Button = "#2e2d2d", Action = "#2e2d2d", Hover = "#464545",
		Border = "#000000", Text = "#ffffff", Muted = "#a8a8a8", Accent = "#ccff00", Blur = 0f, BorderWidth = 2f, Radius = 0f, Line = 4f,
	};
	// DESIGN.md: the inventory and the admin menu
	static readonly PluginTheme Legacy = new()
	{
		Name = "legacy", Base = "legacy", Window = "#2f2d2d", Header = "#2e2e2e", Cell = "#1c1c1c", Tile = "#383838", Input = "#141414", Button = "#2b2b2b", Action = "#2b2b2b", Hover = "#464646",
		Border = "#000000", Text = "#ffffff", Muted = "#b4b4b4", Accent = "#ccff00", Font = "sans", TitleFont = "pixel", Blur = 0f, BorderWidth = 2f, Radius = 0f, Line = 0f,
		Css = new() { ["heading"] = "padding: 4px 8px 4px 14px", ["title"] = "font-size: 22px; text-stroke: 3px black", ["tabs"] = "background-color: #1c1c1c" },
	};
	static readonly PluginTheme Rust = new()
	{
		Name = "rust", Base = "rust", Window = "#1c1b19eb", Header = "#00000066", Cell = "#ffffff0a", Tile = "#ffffff14", Input = "#00000066", Button = "#ffffff14", Action = "#566a34", Hover = "#ffffff2b",
		Selected = "#1d6699", Border = "#000000", Text = "#e8e0d8", Muted = "#bdb5ad", Accent = "#f4806c", Font = "sans", TitleFont = "sans", Blur = 8f, BorderWidth = 0f, Radius = 0f, Line = 0f,
		Images = new() { ["window"] = new() { Image = "ui/rust/tile.png", Mode = "tile", Size = 512f } },   // the grain: tools/rust_ui_assets.py
		Css = new()
		{
			["title"] = "font-size: 28px; font-weight: 700; text-transform: uppercase", ["tab"] = "text-transform: uppercase; font-weight: 700",
			["notice"] = "border-left: 4px solid #cd412b", ["block"] = "border-left: 4px solid #cd412b",
		},
	};

	static readonly Regex NameRule = new( @"^[a-z0-9-]{1,24}\z" );
	static readonly Regex ColorRule = new( @"^#[0-9a-fA-F]{6}([0-9a-fA-F]{2})?\z" );
	static readonly Regex FontRule = new( @"^[A-Za-z0-9 -]{1,40}\z" );
	/// <summary>In a sheet, braces and comments would leave url( ... ), which an inline style does not mind.</summary>
	static readonly Regex ImageRule = new( @"^[A-Za-z0-9_./:?&=%~+-]{1,400}\z" );

	/// <summary>One of the game's three themes; null for another name.</summary>
	public static PluginTheme BuiltIn( string name ) => name switch { "modern" => Modern, "legacy" => Legacy, "rust" => Rust, _ => null };

	public static bool IsBuiltIn( PluginTheme theme ) => theme is not null && ReferenceEquals( BuiltIn( theme.Name ), theme );

	/// <summary>The theme with its base's value in place of every empty or refused one; its own pictures and CSS come after the base's.</summary>
	public static PluginTheme Resolve( PluginTheme theme )
	{
		if ( IsBuiltIn( theme ) ) return theme;
		var b = BuiltIn( theme.Base ) ?? Modern;
		var font = Font( theme.Font, b.Font );
		return new PluginTheme
		{
			Name = theme.Name, Base = b.Name,
			Window = Color( theme.Window, b.Window ), Header = Color( theme.Header, b.Header ), Cell = Color( theme.Cell, b.Cell ), Tile = Color( theme.Tile, b.Tile ),
			Input = Color( theme.Input, b.Input ), Button = Color( theme.Button, b.Button ), Action = Color( theme.Action, Color( theme.Button, b.Action ) ), Hover = Color( theme.Hover, b.Hover ),
			Selected = Color( theme.Selected, b.Selected ), Border = Color( theme.Border, b.Border ), Text = Color( theme.Text, b.Text ), Muted = Color( theme.Muted, b.Muted ), Accent = Color( theme.Accent, b.Accent ),
			Font = font, TitleFont = Font( theme.TitleFont, font != b.Font ? font : b.TitleFont ),
			Blur = Within( theme.Blur, 20f, b.Blur ), BorderWidth = Within( theme.BorderWidth, 6f, b.BorderWidth ), Radius = Within( theme.Radius, 24f, b.Radius ), Line = Within( theme.Line, 8f, b.Line ),
			Images = b.Images.Concat( theme.Images ?? new() ).GroupBy( i => i.Key ).ToDictionary( i => i.Key, i => i.Last().Value ),
			Css = Parts.Select( p => (Part: p, Css: $"{PluginCss.Paint( b.Css.GetValueOrDefault( p ) )} {PluginCss.Paint( theme.Css?.GetValueOrDefault( p ) )}".Trim()) ).Where( p => p.Css != "" ).ToDictionary( p => p.Part, p => p.Css ),
		};
	}

	static string Color( string color, string other ) => color is not null && ColorRule.IsMatch( color ) ? color : other;
	static string Font( string font, string other ) => font is not null && FontRule.IsMatch( font ) && font.Trim() != "" ? font : other;
	static float Within( float v, float max, float other ) => float.IsFinite( v ) && v >= 0f ? MathF.Min( v, max ) : other;
	static string Num( float v ) => v.ToString( "0.##", CultureInfo.InvariantCulture );

	static string FontCss( string font ) => font switch
	{
		"" => "",
		"sans" => "font-family: \"RustLegacy Sans\"; font-smooth: always;",
		"pixel" => "font-family: \"RustLegacy Pixel\"; font-smooth: never; font-weight: 400;",
		_ => $"font-family: \"{font}\"; font-smooth: always;",
	};

	/// <summary>The sheet of a theme, for what carries the class "t-name"; "" for the game's modern (the .scss is its look) and for a bad
	/// or taken name. <paramref name="image"/>: RichChat.SafeImagePath.</summary>
	public static string Build( PluginTheme theme, Func<string, string> image )
	{
		if ( !Named( theme ) || ReferenceEquals( theme, Modern ) ) return "";
		var t = Resolve( theme );
		var edge = $"{Num( t.BorderWidth )}px solid {t.Border}";
		var box = $"border: {edge}; border-radius: {Num( t.Radius )}px;";
		var title = FontCss( t.TitleFont );
		var css = new StringBuilder();
		void Rule( string selectors, string declarations, string under = "" ) => Append( css, t, selectors, declarations, under );
		// a window or a plain button: what is chosen has a fill, or the edge the panel writes itself
		var chosen = t.Selected == "" ? "" : $"background-color: {t.Selected}; color: {t.Text};";

		Rule( "&.window", $"background-color: {t.Window}; {box} color: {t.Text}; {FontCss( t.Font )}{(t.Blur > 0f ? $" backdrop-filter: blur( {Num( t.Blur )}px );" : "")}" );
		Rule( "&.window .heading", $"background-color: {t.Header}; border-bottom: {edge};" );
		Rule( "&.window .title", title );
		Rule( "&.window .tabs", $"background-color: {t.Header}; border-bottom: {edge};" );
		Rule( "&.window.large .column", $"border-bottom: 0px; border-right: {edge};" );
		Rule( "&.window .tab", title );
		Rule( "&.window .tab label", $"color: {t.Muted};" );
		Rule( "&.window .tab:hover, &.window .tab:focus", $"background-color: {t.Hover};" );
		Rule( "&.window .tab.on", $"background-color: {(t.Selected != "" ? t.Selected : t.Window)};" );
		Rule( "&.window .tab.on label", $"color: {t.Text};" );
		Rule( "&.window .preview", $"border-left: {edge};" );
		Rule( "&.window .text", $"color: {t.Text};" );
		Rule( "&.window .footer, &.window .hint, &.window .description, &.window .stat .name", $"color: {t.Muted};" );
		Rule( "&.window .stat, &.window .field, &.window .menubox", $"background-color: {t.Cell}; {box}" );
		Rule( "&.window .menubox.aim", $"border-color: {t.Accent};{(t.BorderWidth > 0f ? "" : $" background-color: {t.Hover};")}" );
		Rule( "&.window .search, &.window .field .switch, &.window .field .rail", $"background-color: {t.Input}; {box}" );
		Rule( "&.window .search:focus", $"border-color: {t.Accent};{(t.BorderWidth > 0f ? "" : $" background-color: {t.Hover};")}" );
		Rule( "&.window .search .placeholder", $"color: {t.Muted};" );
		Rule( "&.window .field .knob", $"background-color: {t.Text};" );
		const string Buttons = "&.window .button{0}, &.window .tool{0}, &.window .field .choice{0}, &.window .field .item{0}, &.window .field .cell{0}, &.window button.gp-nav{0}";
		Rule( Buttons.Replace( "{0}", "" ), $"background-color: {t.Button}; {box} {title}" );
		Rule( "&.window .button .description, &.window .field .cell, &.window .field .choice.pictured", FontCss( t.Font ) );   // under 16 px: too small for a pixel font
		Rule( "&.window .button .side", $"background-color: {t.Input}; {box}" );
		Rule( "&.window .buttons.grid .button", $"background-color: {t.Tile};" );
		if ( t.Action != t.Button )
		{
			Rule( "&.window .buttons.bottom .button.main", $"background-color: {t.Action};" );
			Rule( "&.window .buttons.bottom .button.main:hover, &.window .buttons.bottom .button.main:focus", "filter: brightness( 1.25 );" );
		}
		// without edges, the color a plugin gave a button (a rarity, a danger) is a line under it
		if ( t.BorderWidth < 1f ) Rule( "&.window .button.tinted", "border-bottom: 3px solid black;" );
		if ( chosen != "" ) Rule( "&.window .button.on, &.window .buttons.grid .button.on, &.window .field .choice.on", chosen );
		Rule( "&.window .button.off, &.window .buttons.grid .button.off, &.window .button.off:hover, &.window .buttons.grid .button.off:hover", $"background-color: {t.Cell};" );
		Rule( "&.window .button.info, &.window .buttons.grid .button.info, &.window .button.info:hover, &.window .buttons.grid .button.info:hover", $"background-color: {t.Cell};" );

		Rule( "&.notice", $"{FontCss( t.Font )} color: {t.Text};" );
		Rule( "&.notice .title, &.notice .answers", title );
		Rule( "&.notice.toast, &.notice.banner, &.notice.kill", $"background-color: {t.Window};" );
		Rule( "&.notice.toast", $"border-width: {Num( t.BorderWidth )}px; border-radius: {Num( t.Radius )}px;" );
		Rule( "&.notice .key", $"background-color: {t.Input}; border-color: {t.Muted};" );
		Rule( "&.notice .key.yes", $"border-color: {t.Accent}; color: {t.Accent};" );
		Rule( "&.block", $"{FontCss( t.Font )} color: {t.Text};" );
		Rule( "&.block.dressed", $"background-color: {t.Window}; {box}" );
		Rule( "&.marker", $"background-color: {t.Window}; border: 1px solid {t.Accent}; border-radius: {Num( t.Radius )}px; color: {t.Text}; {FontCss( t.Font )}" );
		Rule( "&.reel", $"background-color: {t.Window}; {box} color: {t.Text}; {FontCss( t.Font )}" );
		Rule( "&.reel .reel-title", title );
		Rule( "&.reel .reel-box, &.window .reel-box", $"background-color: {t.Cell}; border: {edge};" );
		Rule( "&.reel .reel-item, &.window .reel-item", $"background-color: {t.Tile};" );
		Rule( "&.sign", FontCss( t.Font ) );
		Rule( "&.sign .name", $"{title} color: {t.Text};" );
		Rule( "&.sign .note", $"color: {t.Muted};" );
		Rule( "&.sign.board", $"background-color: {t.Window}; border: {Num( t.BorderWidth * 1.5f )}px solid {t.Border}; border-radius: {Num( t.Radius )}px; border-bottom: 6px solid {t.Accent};" );

		var pictures = 0;
		foreach ( var part in Parts )
		{
			if ( t.Images.GetValueOrDefault( part ) is { } picture && pictures < MaxImages && ImageCss( picture, image ) is { Length: > 0 } drawn ) { pictures++; Rule( Selectors[part], drawn ); }
			if ( t.Css.GetValueOrDefault( part ) is { Length: > 0 } own ) Rule( Selectors[part], own.TrimEnd( ';' ) + ";" );
		}
		Rule( "&.notice.banner", "border-left: 0px; border-right: 0px; border-radius: 0px;" );   // it crosses the screen: no sides
		// after the parts' own CSS: what is under the mouse always shows it
		Rule( string.Join( ", ", new[] { ":hover", ":focus" }.Select( state => Buttons.Replace( "{0}", state ) ) )
			+ ", &.window .buttons.grid .button:hover, &.window .buttons.grid .button:focus, &.window .button .side:hover, &.window .button .side:focus", $"background-color: {t.Hover};" );

		// the player made the window transparent: its parts only shade it
		Rule( "&.window .heading, &.window .tabs, &.window .stat, &.window .field, &.window .menubox, &.window .search, &.window .button.info, &.window .buttons.grid .button.info", "background-color: rgba( 0, 0, 0, 0.35 );", ".glass " );
		return css.ToString();
	}

	/// <summary>The sheet of the admin menu (class "admin t-name") in a theme: its colors, edges and fonts, and the window's picture;
	/// "" for the game's modern (AdminMenu.razor.scss is its look) and for a bad or taken name.</summary>
	public static string BuildAdmin( PluginTheme theme, Func<string, string> image )
	{
		if ( !Named( theme ) || ReferenceEquals( theme, Modern ) ) return "";
		var t = Resolve( theme );
		var css = new StringBuilder();
		// "a b, c": under the admin menu's window
		void Rule( string selectors, string declarations ) => Append( css, t, string.Join( ", ", selectors.Split( ", " ).Select( s => $"&.admin {s}" ) ), declarations );
		var edge = $"{Num( t.BorderWidth )}px solid {t.Border}";
		var box = $"border: {edge}; border-radius: {Num( t.Radius )}px;";
		const string Danger = "#ff7a66", DangerBack = "#551919";
		var lit = t.Selected == "" ? t.Accent : t.Text;   // the text of what is chosen
		var chosen = t.Selected == "" ? $"border-color: {t.Accent};" : $"background-color: {t.Selected};";

		Append( css, t, "&.admin", $"background-color: {t.Window}; {box} color: {t.Text};{(t.Line > 0f ? $" border-top: {Num( t.Line )}px solid {t.Accent};" : "")}{(t.Blur > 0f ? $" backdrop-filter: blur( {Num( t.Blur )}px );" : "")}" );
		if ( t.Images.GetValueOrDefault( "window" ) is { } picture && ImageCss( picture, image ) is { Length: > 0 } drawn ) Append( css, t, "&.admin", drawn );
		// the .scss has the sans font everywhere: the pixel one is for titles and buttons, the small lines keep the sans one
		const string Small = ".note, .sec-note, .empty, .field, .tile-note, .lr-sub, .lr-text, .line label, .sheet-meta, .sheet-quote, .dialog-quote, .item-name, textentry, GameSettingsPanel, .detail-meta, .toggle-note, .said, .kbd, .count, .status-text, .search-text, .table-row label, .fact label, .tag, .hint, .why label, .proof-url";
		var title = FontCss( t.TitleFont == "" ? "sans" : t.TitleFont );
		if ( t.TitleFont != "sans" || t.Font is not ("" or "sans") )
		{
			Append( css, t, "&.admin", title );
			Rule( "button, label", title );
			Rule( Small, FontCss( t.Font is "" or "pixel" ? "sans" : t.Font ) );
		}
		// letters drawn on a grid: a bold one is smeared; and the old menu wrote its titles in capitals
		if ( t.TitleFont == "pixel" ) Rule( ".page-title, .rail-btn label, .subtab label, .btn label, .tile-name, .toggle-text, .head, .sec-title, .group label", "text-transform: uppercase;" );
		if ( t.TitleFont == "pixel" ) Rule( ".btn.nat label, .who-link label, .head.named", "text-transform: none;" );   // a name keeps its letters
		if ( t.TitleFont == "pixel" ) Rule( ".who-acts .btn", "padding: 0px 7px;" );   // wider letters, one line to hold them
		if ( t.TitleFont == "pixel" ) Rule( ".who-acts .btn label, .act-row .btn label", "font-size: 14px;" );

		Rule( ".admin-header", $"background-color: {t.Header}; border-bottom: {edge};" );
		Rule( ".admin-rail", $"background-color: {t.Header}; border-right: {edge};" );
		Rule( ".youbar", $"background-color: {t.Header}; border-top: {edge};" );
		Rule( ".admin-content", "background-color: transparent;" );
		Rule( ".palette, .dialog, .places, .pop, .admin-ctx", $"background-color: {t.Window[..7]}; {box}" );   // over a page: never see-through
		Rule( ".dialog-head", $"background-color: {t.Header}; border-bottom: {edge};" );
		Rule( ".sec, .section-title, .dialog-quote", $"background-color: {t.Cell};" );
		Rule( ".list, .sheet, .card, .ask-mode, .decision, .chip.search, .chip.click, .spawnbar, .admin-map", $"background-color: {t.Cell}; {box}" );
		Rule( ".sheet.who", "background-image: none;" );
		Rule( ".yours, .scene, .recipient", $"background-color: {t.Cell}; {box}" );
		Rule( ".recipient.other, .giving", $"border: 1px solid {t.Accent};" );   // whoever gets the items is seen in every theme
		Rule( ".giving.lost", "border-color: #ffb400;" );
		Rule( ".list.bare", "background-color: transparent; border: 0px;" );   // a card frames it
		Rule( ".split, .who-acts, .record-title", $"border-top: 1px solid {t.Border};" );
		Rule( ".card-top, .placed, .table-row", $"border-bottom: 1px solid {t.Border};" );
		Rule( ".rule", $"background-color: {t.Border};" );
		Rule( ".avatar .avatar-letter, .avatar .avatar-pic, .rail-icon, .kbd, .tag, .btn", $"border-radius: {Num( t.Radius )}px;" );
		Rule( ".avatar .avatar-state", $"border-color: {t.Cell[..7]};" );
		Rule( ".tag", $"background-color: {t.Input}; color: {t.Muted};" );
		Rule( ".tag.god, .tag.lit", $"color: {t.Accent};" );
		Rule( ".tag.alive, .tag.good", "background-color: #2c4a1e; color: #b8f08a;" );   // the states keep their color in every theme
		Rule( ".tag.dead, .tag.reported, .tag.bad", "background-color: #4a1a14; color: #ffaa9b;" );
		Rule( ".tag.admin, .tag.mid, .why label, .why i, .scope.all label, .scope.all i, .giving.lost i", "color: #ffb400;" );
		Rule( ".meter", $"background-color: {t.Input}; border-color: {t.Border};" );
		Rule( ".now", $"background-color: {t.Cell}; border-color: {t.Accent}; border-radius: {Num( t.Radius )}px;" );
		Rule( ".sec-line", $"background-color: {t.Muted}; opacity: 0.4;" );
		Rule( ".subtabs", $"border-color: {t.Border};" );
		Rule( ".field, textentry, .toggle .toggle-box, .portrait, GameSettingsPanel .setting .number, .pl-search, .pl-sorts, .segs", $"background-color: {t.Input}; color: {t.Text};" );
		Rule( ".field, textentry, .setting .number, .pl-search", box );
		Rule( ".pl-search .pl-entry", "background-color: transparent; border: 0px;" );
		const string Buttons = ".btn{0}, .toggle{0}, .list-row{0}, .spot{0}, .subtab{0}, .rail-btn{0}, .hit{0}, button{0}, .level{0}, .pl-switch{0}, .setting .switch{0}, .resetall{0}, .copy{0}, .cat{0}, .kit{0}";
		Rule( Buttons.Replace( "{0}", "" ), $"background-color: {t.Button}; {box}" );
		Rule( ".segs", $"border-radius: {Num( t.Radius )}px;" );
		Rule( ".segs .btn, .filters .btn, .btn.ghost, .shows .toggle", "background-color: transparent; border: 0px;" );   // joined in one frame, or words alone
		Rule( ".setting .choices", "background-color: transparent; padding: 0px;" );
		Rule( ".cell, .admin-bin, .mini", $"border-radius: {Num( t.Radius )}px;" );
		Rule( ".rail-btn", "border-right: 0px;" );
		Rule( ".segmented button, .pl-sorts button, .pl-filters button", "border: 0px;" );   // joined in one frame, or chips
		Rule( ".tile, .item, .loot", $"background-color: {t.Tile}; {box}" );

		Rule( ".title, .chip label, .rail-btn label, .sec-title, .big, .status-text, .subtab label, .btn label, .tile-name, .toggle .toggle-text, .lr-name, .lr-side, .l-who, .l-text, .pager label, .sheet-name, .who-name, .steam-id, .sheet-quote, .head, .strong, .table-row .name, .row-hp .lr-side, .pop label, .admin-menu-entry, .sheet-meta.bright, .lr-text, .vital-name, .vital-text, .dialog-title, .dialog-quote, .section-title, .spot label, .item-name, .hit-text, button, .setting .name, .setting .switch, .levels-title, .level, .mode-name, .resetall, .pl-name, .pl-switch, .copy, .ask-title, .cat label, .clock, .loot label, .who-link label, .recipient label, .giving label, .g-name, .g-text, .proof-url", $"color: {t.Text};" );
		Rule( ".group label, .fact label, .table-row .sub, .table-row .c-text, .table-row.names label, .chip.search label, .only-you label, .live label, .ctx-title, .kbd, .youbar .you, .vitals .vk, .sec-note, .note, .empty, .status-line.old .status-text, .tile-note, .lr-sub, .l-time, .sheet-meta, .spot .spot-badge, .hit-kind, .hit-group, .toggle-note, .lr-goal, .detail-meta, .btn .count, .subtab .count, .placeholder, .heading, .mode-label, .mode-about, .setting-icon, .setting .help, .share, .unit, .custom, .told, .ask-line, .pl-label, .pl-about, .pl-origin, .pl-heading, .bar-label, .scope label, .g-time, .who-link.gone label", $"color: {t.Muted};" );
		Rule( ".page-title, .now-goal, .btn.primary label, .btn.primary i, .btn.tint label, .btn.tint i, .l-kind.k-admin, .status-line.tip .status-icon, button.primary, .reset i", $"color: {t.Accent};" );
		Rule( ".changed-count, .setting .default, .tab-changed", $"color: {t.Accent};" );
		Rule( ".setting.changed", $"border-left-color: {t.Accent};" );
		Rule( ".spot.rad .spot-badge", "color: #dcc83c;" );
		Rule( ".pl-filters button.pl-listed", "color: #ccff00;" );   // each wears its badge's color
		Rule( ".pl-filters button.pl-modified", "color: #ffc450;" );
		Rule( ".pl-filters button.pl-new", "color: #ff8269;" );

		Rule( Buttons.Replace( "{0}", ":hover" ) + ", .chip.click:hover, .tile:hover, .item:hover, .hit.first", $"background-color: {t.Hover};" );
		Rule( ".scene:hover, .recipient:hover, .who-link:hover", $"background-color: {t.Hover};" );
		Rule( ".list-row.static:hover", $"background-color: {t.Button};" );
		Rule( ".field:focus, textentry:focus", $"border-color: {t.Accent};{(t.BorderWidth > 0f ? "" : $" background-color: {t.Hover};")}" );
		Rule( ".chip.on, .btn.on, .tile.on, .toggle.on, .list-row.current, .cat.current, .spot.goal.on, .subtab.current, .rail-btn.current", chosen );
		Rule( ".chip.on label, .btn.on label, .tile.on .tile-name, .toggle.on .toggle-text, .toggle.on i, .btn.on i, .chip.on i, .list-row.current .lr-name, .cat.current label, .spot.goal.on label, .subtab.current label, .rail-btn.current label", $"color: {lit};" );
		// the accent and the small lines are too pale on a lit background
		Rule( ".btn.primary:hover label, .btn.primary:hover i, button.primary:hover, .tile:hover .tile-note, .list-row:hover .lr-sub, .spot:hover .spot-badge, .hit:hover .hit-kind, .hit.first .hit-kind", $"color: {t.Text};" );
		if ( t.Selected != "" ) Rule( ".tile.on .tile-note, .list-row.current .lr-sub, .list-row.current .lr-side, .spot.goal.on .spot-badge", $"color: {t.Text};" );
		if ( t.Action != t.Button )
		{
			Rule( ".btn.primary, button.primary, .btn.primary:hover, button.primary:hover", $"background-color: {t.Action}; color: {t.Text};" );   // not the color of a danger, which an accent may be
			Rule( ".btn.primary label, .btn.primary i", $"color: {t.Text};" );
			Rule( ".btn.primary:hover, button.primary:hover", "filter: brightness( 1.25 );" );
		}
		Rule( ".rail-btn.current", $"border-left: 3px solid {t.Accent};" );
		Rule( ".rail-btn.current .rail-icon", $"background-color: {t.Accent};" );
		Rule( ".rail-btn.current .rail-icon i", $"color: {t.Window[..7]};" );
		Rule( ".toggle .toggle-knob", $"background-color: {t.Muted};" );
		Rule( ".toggle.on .toggle-box", $"background-color: {t.Accent};" );
		Rule( ".toggle.on .toggle-knob", $"background-color: {t.Window[..7]};" );
		if ( t.Name == "legacy" )
		{
			// the square box and its lime mark, no switch
			Rule( ".toggle .toggle-box", $"width: 20px; border-radius: 0px; border: {edge};" );
			Rule( ".toggle.on .toggle-box", $"background-color: {t.Input}; border-color: {t.Accent};" );
			Rule( ".toggle .toggle-knob", "display: none;" );
			Rule( ".toggle .toggle-check", $"display: flex; width: 10px; height: 10px; background-color: {t.Accent};" );
		}
		Rule( ".goal-fill", $"background-color: {t.Accent}; opacity: 0.2;" );
		// Server: what is on, as on the other pages
		Rule( ".setting .switch.on, .level.on, .pl-switch.on, .tabs button.on, .segmented button.on, .pl-sorts button.on", $"background-color: {(t.Selected == "" ? t.Hover : t.Selected)}; color: {lit};" );
		Rule( ".segmented button.on .mode-name, .tabs button.on i, .setting .switch.on label, .level.on label, .pl-switch.on label, .tabs button.on label, .pl-sorts button.on label", $"color: {lit};" );
		Rule( ".segmented button.on .mode-about", $"color: {t.Text};" );
		Rule( ".slider > .inner > .track > .track-active", $"background-color: {t.Accent};" );
		Rule( ".ask-mode button.on, .resetall", $"background-color: #3a1512; color: {Danger};" );   // both undo what was set
		Rule( ".pl-filters button.on", $"background-color: {t.Text}; color: {t.Window[..7]};" );

		Rule( ".l-kind.k-join", "color: #9be8a5;" );   // an accent may be the red of a report
		Rule( ".btn.primary.locked label, .btn.primary.locked i", $"color: {t.Muted};" );
		Rule( ".btn.danger", "background-color: #3a1512;" );   // its red words need a dark ground
		Rule( ".btn.danger label, .btn.danger i, .chip.alert i, .mark-reported, .tile.danger .tile-name, button.danger, .status-line.error .status-icon, .status-line.error .status-text, .spot.hot .spot-badge", $"color: {Danger};" );
		Rule( ".chip.alert, .btn.armed, .btn.danger.solid, .dialog.red .dialog-head, .tile.armed, .btn.danger:hover, .tile.danger:hover, button.danger:hover, .resetall.confirm", $"background-color: {DangerBack}; border-color: {Danger};" );
		Rule( ".chip.alert label, .btn.armed label, .btn.danger.solid label, .dialog.red .dialog-head label, .tile.armed .tile-name, .tile.armed .tile-note, .btn.danger:hover label, .btn.danger:hover i, .btn.armed i, .btn.danger.solid i, .chip.alert:hover i, .tile.danger:hover .tile-name, button.danger:hover, .resetall.confirm, .rail-btn .rail-badge", "color: #ffffff;" );
		Rule( "button.disabled", $"background-color: {t.Cell}; color: {t.Muted};" );
		return css.ToString();
	}

	static bool Named( PluginTheme theme ) => theme?.Name is not null && NameRule.IsMatch( theme.Name ) && (BuiltIn( theme.Name ) is null || IsBuiltIn( theme ));

	/// <summary>One rule per selector: the engine weighs a list by its first selector that matches, a tile would count as a plain button.
	/// None inside another: the engine skips the whole outer block when it can't read one value.</summary>
	static void Append( StringBuilder css, PluginTheme t, string selectors, string declarations, string under = "" )
	{
		// the class six times: heavier than any selector of the .scss, so a theme's rules only count against each other
		var scope = string.Concat( Enumerable.Repeat( $".t-{t.Name}", 6 ) );
		foreach ( var selector in selectors.Split( ", " ) ) css.Append( under ).Append( selector.Replace( "&", scope ) ).Append( " { " ).Append( declarations ).Append( " }\n" );
	}

	static string ImageCss( PluginThemeImage picture, Func<string, string> image )
	{
		if ( string.IsNullOrWhiteSpace( picture.Image ) || image( picture.Image ) is not { } path || !ImageRule.IsMatch( path ) || path.Contains( "/*" ) || path.LastIndexOf( "//" ) > 6 || (!path.StartsWith( "https://" ) && path.Contains( "//" )) ) return "";
		var size = Num( float.IsFinite( picture.Size ) ? Math.Clamp( picture.Size, 1f, 512f ) : 64f );
		var tint = Color( picture.Tint, "" );
		if ( picture.Mode == "frame" ) return $"border-image: url( {path} ) {size} fill stretch;{(tint == "" ? "" : $" border-image-tint: {tint};")}";
		return $"background-image: url( {path} );{(tint == "" ? "" : $" background-tint: {tint};")}"
			+ (picture.Mode == "tile" ? $" background-size: {size}px {size}px; background-repeat: repeat;" : " background-size: cover; background-position: center; background-repeat: no-repeat;");
	}
}
