namespace RustLegacy;

/// <summary>An outline a plugin draws round something for one player (<c>RustPlugin.SetGlow</c>).</summary>
public sealed class PluginGlow
{
	/// <summary>"#rrggbb".</summary>
	public string Color { get; set; } = "#ccff00";
	/// <summary>Of the outline, 0 to 1.</summary>
	public float Opacity { get; set; } = 1f;
	/// <summary>Opacity of the color over the body itself, 0 to 1.</summary>
	public float Fill { get; set; }
	/// <summary>Thickness of the outline, 0 to 2.</summary>
	public float Width { get; set; } = 0.25f;
	/// <summary>Also seen behind walls and hills.</summary>
	public bool ThroughWalls { get; set; }
	/// <summary>Meters within which it shows; 0: at any distance.</summary>
	public float Meters { get; set; }

	/// <summary>Written by the host: id of the networked object.</summary>
	public string Target { get; set; } = "";
}

/// <summary>
/// Draws the outlines the plugins gave the local player (<see cref="RustPlayer.PluginGlows"/>), and in red what keeps a piece from
/// being removed while its menu is open (<see cref="PlayerInteract.Blocking"/>), with the engine's
/// HighlightOutline, on this machine only: the component goes on the target here and is never networked. The camera's
/// Highlight pass exists only while there is something to outline.
/// </summary>
public sealed class PluginGlowView : Component
{
	readonly Dictionary<string, HighlightOutline> _shown = new();
	readonly Dictionary<GameObject, HighlightOutline> _blocking = new();
	static readonly PluginGlow BlockingGlow = new() { Color = "#ff3c28", Fill = 0.15f, ThroughWalls = true };
	Highlight _pass;

	protected override void OnUpdate()
	{
		if ( Application.IsDedicatedServer ) return;
		var player = RustPlayer.Local;
		// no plugin outlines anything for this player, the usual case: no list built every frame
		var blocking = RustPlayer.HideUi ? null : PlayerInteract.Blocking;
		if ( _shown.Count == 0 && _blocking.Count == 0 && blocking is null && (!player.IsValid() || player.PluginGlows.Count == 0) ) return;
		foreach ( var old in _blocking.Keys.Where( go => !go.IsValid() || blocking?.Contains( go ) != true ).ToList() )
			if ( _blocking.Remove( old, out var outline ) && outline.IsValid() ) outline.Destroy();
		foreach ( var go in blocking ?? Array.Empty<GameObject>() )
			if ( go.IsValid() && !_blocking.ContainsKey( go ) ) _blocking[go] = Outline( go, BlockingGlow );
		var lines = player.IsValid() && !RustPlayer.HideUi ? player.PluginGlows.ToList() : new List<string>();
		var kept = lines.ToHashSet();
		foreach ( var old in _shown.Keys.Where( k => !kept.Contains( k ) ).ToList() ) Drop( old );
		foreach ( var line in lines )
		{
			var glow = HudLook.Read<PluginGlow>( line );
			var target = glow is not null && Guid.TryParse( glow.Target, out var id ) ? Scene.Directory.FindByGuid( id ) : null;
			var body = target.IsValid() ? target.Components.Get<RustPlayer>() : null;
			// a dead or hidden player has no body to outline; a hidden admin never shows
			if ( !target.IsValid() || Rooms.Hidden( target ) || body is not null && (body.IsDead || body.HideBody)
				|| glow.Meters > 0f && target.WorldPosition.Distance( player.WorldPosition ) > glow.Meters * 39.37f ) { Drop( line ); continue; }
			target = StandIn( target, body );
			if ( _shown.TryGetValue( line, out var known ) && known.IsValid() && known.GameObject == target ) continue;
			Drop( line );
			_shown[line] = Outline( target, glow );
		}
		if ( _shown.Count + _blocking.Count > 0 && !_pass.IsValid() && Scene.Camera.IsValid() ) _pass = Scene.Camera.Components.Create<Highlight>();
		else if ( _shown.Count + _blocking.Count == 0 && _pass.IsValid() ) _pass.Destroy();
	}

	/// <summary>The model that stands in for a disguised player or bot (<c>RustPlugin.SetDisguise</c>): an object of its own, and their body is not drawn.</summary>
	GameObject StandIn( GameObject target, RustPlayer body )
	{
		if ( !(body is not null ? body.Disguised : target.Components.Get<HostileBot>() is { Disguised: true }) ) return target;
		var id = target.Id.ToString();
		return Scene.GetAllComponents<PluginProp>().FirstOrDefault( p => p.HoldPoint == "body" && p.Holder == id )?.GameObject ?? target;
	}

	internal static HighlightOutline Outline( GameObject target, PluginGlow glow )
	{
		var color = Color.Parse( HudLook.Hex( glow.Color ) ) ?? Color.White;
		var edge = color.WithAlpha( Share( glow.Opacity, 1f ) );
		var fill = color.WithAlpha( Share( glow.Fill, 0f ) );
		var outline = target.AddComponent<HighlightOutline>( false );
		outline.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
		outline.Color = edge;
		outline.InsideColor = fill;
		outline.ObscuredColor = glow.ThroughWalls ? edge : Color.Transparent;
		outline.InsideObscuredColor = glow.ThroughWalls ? fill : Color.Transparent;
		outline.Width = float.IsFinite( glow.Width ) ? Math.Clamp( glow.Width, 0f, 2f ) : 0.25f;
		outline.Enabled = true;
		return outline;
	}

	static float Share( float value, float other ) => float.IsFinite( value ) ? Math.Clamp( value, 0f, 1f ) : other;

	void Drop( string line )
	{
		if ( _shown.Remove( line, out var outline ) && outline.IsValid() ) outline.Destroy();
	}

	protected override void OnDisabled()
	{
		foreach ( var line in _shown.Keys.ToList() ) Drop( line );
		foreach ( var outline in _blocking.Values ) if ( outline.IsValid() ) outline.Destroy();
		_blocking.Clear();
		if ( _pass.IsValid() ) _pass.Destroy();
	}
}
