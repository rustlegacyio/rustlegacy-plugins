namespace RustLegacy;

/// <summary>Something of a <see cref="PluginMap"/>: a prop, or a place the mini-games look for.</summary>
public sealed class PluginMapThing
{
	/// <summary>One of <see cref="PluginMap.Types"/>.</summary>
	public string Type { get; set; } = PluginMap.Prop;
	/// <summary>A prop's model, as in SpawnProp.</summary>
	public string Model { get; set; } = "";
	/// <summary>"Red", "Blue", "": anyone's.</summary>
	public string Team { get; set; } = "";
	/// <summary>World units and degrees, as in SpawnProp.</summary>
	public float X { get; set; }
	public float Y { get; set; }
	public float Z { get; set; }
	public float Yaw { get; set; }
	public float Pitch { get; set; }
	public float Roll { get; set; }
	/// <summary>Radius of a zone, in meters.</summary>
	public float Size { get; set; }
}

/// <summary>An arena or a race track (plugins/MapMaker.cs), one file each, that another server may have made: <see cref="Check"/> before any use. No engine types:
/// tested by tools/tests/PluginContentTests.</summary>
public sealed class PluginMap
{
	public const int Version = 1, MaxPlaces = 100, MostProps = 500;
	public const string Prop = "prop";
	/// <summary>Checkpoints are in the order of the list. An edge: the round limit of an arena.</summary>
	public static readonly string[] Types = { Prop, "spawn", "flag", "goal", "checkpoint", "edge" };
	public static readonly string[] Kinds = { "arena", "ctf", "race" };
	static readonly string[] Teams = { "", "Red", "Blue" };
	/// <summary>Beyond the island whatever its size: a typing error, not a place.</summary>
	const float Farthest = 1_000_000f;

	public int Format { get; set; } = Version;
	/// <summary>One of <see cref="Kinds"/>.</summary>
	public string Kind { get; set; } = "arena";
	public List<PluginMapThing> Things { get; set; } = new();

	public int Props => Things.Count( t => t.Type == Prop );

	/// <summary>Takes out what cannot be used and says it, a line each; "!" first: none of it can. <paramref name="models"/>: the only ones a file may name, or a
	/// file from elsewhere would make every player download what it likes.</summary>
	public List<string> Check( ICollection<string> models, int maxProps )
	{
		var said = new List<string>();
		if ( Format != Version ) said.Add( $"!it has format {Format}, this version reads {Version}" );
		if ( !Kinds.Contains( Kind ) ) said.Add( $"!unknown kind '{Kind}'" );
		if ( said.Count > 0 ) { Things = new(); return said; }

		var unknown = new Dictionary<string, int>();
		int broken = 0, props = 0, places = 0, tooMany = 0;
		var kept = new List<PluginMapThing>();
		foreach ( var t in Things ?? new() )
		{
			if ( t is null || !Types.Contains( t.Type ) || !Teams.Contains( t.Team ?? "" ) || !Near( t.X ) || !Near( t.Y ) || !Near( t.Z )
				|| !float.IsFinite( t.Yaw ) || !float.IsFinite( t.Pitch ) || !float.IsFinite( t.Roll ) || !float.IsFinite( t.Size ) ) { broken++; continue; }
			if ( t.Type == Prop && !models.Contains( t.Model ?? "" ) ) { unknown[t.Model ?? ""] = unknown.GetValueOrDefault( t.Model ?? "" ) + 1; continue; }
			if ( t.Type == Prop ? ++props > Math.Clamp( maxProps, 0, MostProps ) : ++places > MaxPlaces ) { tooMany++; continue; }
			t.Team ??= "";
			if ( t.Type != Prop ) t.Model = "";
			t.Yaw %= 360f;
			t.Pitch %= 360f;
			t.Roll %= 360f;
			t.Size = Math.Clamp( t.Size, 0f, 300f );
			kept.Add( t );
		}
		Things = kept;
		foreach ( var (model, count) in unknown ) said.Add( $"{count} x unknown model '{model}' left out" );
		if ( broken > 0 ) said.Add( $"{broken} broken entries left out" );
		if ( tooMany > 0 ) said.Add( $"{tooMany} objects over the limit left out" );
		return said;
	}

	static bool Near( float v ) => float.IsFinite( v ) && MathF.Abs( v ) <= Farthest;

	int Count( string type, string team = null ) => Things.Count( t => t.Type == type && (team is null || t.Team == team) );

	/// <summary>What it still needs before a game can use it, "": nothing.</summary>
	public string Missing() => Kind switch
	{
		"race" => Count( "checkpoint" ) < 2 ? /*lang*/ "2 checkpoints" : "",
		"ctf" => Count( "flag", "Red" ) == 0 ? /*lang*/ "a Red flag base" : Count( "flag", "Blue" ) == 0 ? /*lang*/ "a Blue flag base" : "",
		_ => Count( "spawn" ) < 2 ? /*lang*/ "2 spawn points" : "",
	};

	/// <summary>Its places as another plugin gets them (OnPluginCall answers text), a line each; <see cref="Read"/> turns them back.</summary>
	public string Places() => string.Join( "\n", Things.Where( t => t.Type != Prop )
		.Select( t => FormattableString.Invariant( $"{t.Type}|{t.Team}|{t.X:0.#}|{t.Y:0.#}|{t.Z:0.#}|{t.Yaw:0.#}|{t.Size:0.#}" ) ) );

	public static List<PluginMapThing> Read( string places )
	{
		var read = new List<PluginMapThing>();
		foreach ( var line in (places ?? "").Split( '\n', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var w = line.Split( '|' );
			if ( w.Length != 7 ) continue;
			float At( int i ) => float.TryParse( w[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v ) ? v : 0f;
			read.Add( new PluginMapThing { Type = w[0], Team = w[1], X = At( 2 ), Y = At( 3 ), Z = At( 4 ), Yaw = At( 5 ), Size = At( 6 ) } );
		}
		return read;
	}
}
