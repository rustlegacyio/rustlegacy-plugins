namespace RustLegacy;

public static partial class PluginLights
{
	const string ChildName = "PluginLight";
	/// <summary>Plugin lights lit at once on this machine: past it, new ones stay off. shortcut: first come, not the nearest to
	/// the camera; sort by distance if a server ever needs more.</summary>
	public const int MaxLit = 64;
	static readonly List<GameObject> _lit = new();

	/// <summary>See <see cref="SceneCaches"/>.</summary>
	internal static void Forget() => _lit.RemoveAll( l => !l.IsValid() );

	/// <summary>A loop, not a lambda: capturing the owner made <see cref="Show"/> allocate on each call, 5 a second for every object of the map.</summary>
	static bool Lit( GameObject owner )
	{
		foreach ( var l in _lit )
			if ( l.IsValid() && l.Parent == owner ) return true;
		return false;
	}

	/// <summary>Each machine (never the network): lights <paramref name="owner"/> with a point light, changes it, or puts it
	/// out when <paramref name="color"/> is no light. Cheap when nothing changed: callers ask several times a second.</summary>
	public static void Show( GameObject owner, string color, float meters, float strength = 1f )
	{
		if ( !owner.IsValid() ) return;
		var (ok, r, g, b, inches) = Parse( color, meters );
		ok = ok && !Rooms.Hidden( owner );   // another room's light would take a place of MaxLit for nothing
		// most objects have no light: no search through their children several times a second
		if ( !ok && !Lit( owner ) ) return;
		var light = owner.Children.FirstOrDefault( c => c.Name == ChildName );
		if ( !ok )
		{
			if ( light.IsValid() ) light.Destroy();
			return;
		}
		if ( !light.IsValid() )
		{
			Forget();
			if ( _lit.Count >= MaxLit ) return;
			light = new GameObject( owner, true, ChildName );
			light.Flags |= GameObjectFlags.NotNetworked;
			light.LocalPosition = Vector3.Up * 24f;
			var created = light.AddComponent<PointLight>();
			created.Shadows = false;
			_lit.Add( light );
		}
		var point = light.Components.Get<PointLight>();
		if ( !point.IsValid() ) return;   // a closing room destroys them: its light can go a moment before the object
		var c = new Color( r, g, b ) * 4f * strength;   // as bright as a fire (FireParticles): at 1, a lit wall was hardly seen at night
		if ( point.LightColor != c ) point.LightColor = c;
		if ( point.Radius != inches ) point.Radius = inches;
		var falloff = strength >= 10f ? 0.1f : 1f;   // a floodlight lights a whole pitch, not only what is under it
		if ( point.Attenuation != falloff ) point.Attenuation = falloff;
	}
}
