#:package Microsoft.CodeAnalysis.CSharp@5.0.0
// What can be checked without the game, whose code is private.
//   dotnet run --file .github/check.cs -- plugins/MyPlugin.cs      files or folders
//   dotnet run --file .github/check.cs -- --changed <file>         a pull request: its paths, separated by \0 (git diff -z)
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var errors = 0;
string[] files;
if ( args is ["--changed", var list] )
{
	files = File.ReadAllText( list ).Split( '\0', StringSplitOptions.RemoveEmptyEntries );
	foreach ( var path in files )
		if ( path.StartsWith( "addons/" ) ) Error( path, 1, "This repository can't hold addons: publish it on the Workshop (GUIDE.md, Plugins in a Workshop addon)." );
		else if ( !Regex.IsMatch( path, @"^(plugins|examples)/[A-Z][A-Za-z0-9]*\.cs\z|^api/[A-Z][A-Za-z0-9]*(\.[A-Z][A-Za-z0-9]*)?\.cs\z|^api/README\.md\z|^skins/|^\.github/assets/screenshots/[A-Za-z0-9]+\.jpg\z|^(README|GUIDE|RECIPES)\.md\z" ) )
			Error( path, 1, "Not expected here: a plugin is one file, plugins/<Name>.cs, and the plugin API is in api/ (.github/CONTRIBUTING.md)." );
}
else files = [.. args.SelectMany( a => Directory.Exists( a ) ? Directory.GetFiles( a, "*.cs" ) : [a] )];

var scripts = files.Where( f => f.EndsWith( ".cs" ) && Path.GetFileName( f ) != "check.cs" ).ToArray();
foreach ( var path in scripts ) Check( path );
Console.WriteLine( $"{scripts.Length} files, {errors} errors" );
return errors == 0 && (scripts.Length > 0 || args is ["--changed", _]) ? 0 : 1;

void Check( string path )
{
	var tree = CSharpSyntaxTree.ParseText( File.ReadAllText( path ), new CSharpParseOptions( LanguageVersion.CSharp14 ) );
	var root = tree.GetRoot();
	foreach ( var d in tree.GetDiagnostics().Where( d => d.Severity == DiagnosticSeverity.Error ) ) At( d.Location, d.GetMessage() );

	// the plugin API is the game's own code: no plugin class there, and it may use what a script may not
	if ( Path.GetFileName( Path.GetDirectoryName( Path.GetFullPath( path ) ) ) == "api" ) return;

	var name = Path.GetFileNameWithoutExtension( path );
	if ( !root.DescendantNodes().OfType<ClassDeclarationSyntax>().Any( c => c.Identifier.Text == name && c.BaseList?.Types.FirstOrDefault()?.ToString() == "RustPlugin" ) )
		Error( path, 1, $"No \"public class {name} : RustPlugin\": the class has the name of the file." );

	foreach ( var node in root.DescendantNodes() )
	{
		if ( node is GotoStatementSyntax or UnsafeStatementSyntax ) At( node.GetLocation(), "The script engine refuses goto and unsafe." );
		// the longest name only: System.IO.File, not System.IO again inside it
		else if ( node is QualifiedNameSyntax or MemberAccessExpressionSyntax && node.Parent is not (QualifiedNameSyntax or MemberAccessExpressionSyntax)
			&& Regex.IsMatch( node.ToString(), @"^(global::)?System\.(IO|Net|Reflection|Diagnostics|Runtime)\b" ) )
			At( node.GetLocation(), $"The script engine refuses {node}: use the plugin API (GUIDE.md)." );
	}

	// the text, not the nodes: a comment or code under #if is published too
	var lines = File.ReadAllLines( path );
	for ( var i = 0; i < lines.Length; i++ )
		if ( Regex.IsMatch( lines[i], @"discord(app)?\.com/api/(v\d+/)?webhooks/\d", RegexOptions.IgnoreCase ) )
			Error( path, i + 1, "A webhook URL is a secret: read it from the plugin's config, and delete this one in Discord." );

	void At( Location where, string text ) => Error( path, where.GetLineSpan().StartLinePosition.Line + 1, text );
}

void Error( string path, int line, string text )
{
	errors++;
	Console.WriteLine( Environment.GetEnvironmentVariable( "GITHUB_ACTIONS" ) == "true"
		? $"::error file={Escape( path ).Replace( ",", "%2C" ).Replace( ":", "%3A" )},line={line}::{Escape( text )}" : $"{path}:{line}: {text}" );
}

static string Escape( string text ) => text.Replace( "%", "%25" ).Replace( "\r", "%0D" ).Replace( "\n", "%0A" );
