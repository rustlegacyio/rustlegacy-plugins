// MountCamp: example of content from another installed game (s&box mounts, mount:// paths), here Counter-Strike: Source.
// Players who have the game installed see its crates and barrel. The others see no camp, and the crate they place or open
// looks like the game's Wood Storage Box: nothing is downloaded and nothing breaks for them.
// Admins: /mountcamp puts the camp in front of them and gives a crate to place, /mountcamp clear removes the camps.
// Guide: https://docs.rustlegacy.io/plugins/mounts/
// Install: copy this file into the server's data folder, plugins/MountCamp.cs. It does not come with the game.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class MountCampData
{
	public List<Vector3> Camps { get; set; } = new List<Vector3>();
}

public class MountCamp : RustPlugin
{
	// mount://<game>/<the file's path in the game>.<s&box's extension>
	const string Css = "mount://css/models/";

	public override string Description => "Example: crates and a barrel from Counter-Strike: Source, for players who have it. /mountcamp (admins)";

	MountCampData _data;
	readonly List<GameObject> _props = new List<GameObject>();

	public override void OnLoaded()
	{
		_data = LoadData<MountCampData>();
		// a real storage box for everyone: its slots, health and collision are the Wood Storage Box's, only its look is the mount's
		DefineItem( new PluginItem { Id = "mountcamp_crate", Base = "Wood Storage Box", Title = "CS:S Crate", Model = Css + "props_junk/wood_crate001a.mdl.vmdl" } );
		AddCommand( "mountcamp", OnCommand, "Place or clear the Counter-Strike: Source camps (admins)", true, "clear" );
		foreach ( var camp in _data.Camps ) Build( camp );
	}

	// props are not saved with the world: their place is in our data
	public override void OnUnloaded() => Clear();

	void OnCommand( ChatCommand cmd )
	{
		if ( cmd.Arg( 0 ) == "clear" )
		{
			Clear();
			_data.Camps.Clear();
			SaveData( _data );
			Reply( cmd.Player, "Camps removed." );
			return;
		}
		var camp = cmd.Player.WorldPosition + cmd.Player.WorldRotation.Forward * 200f;
		_data.Camps.Add( camp );
		SaveData( _data );
		Build( camp );
		Give( cmd.Player, "mountcamp_crate", 1 );
		Reply( cmd.Player, "Camp placed. You see nothing? Counter-Strike: Source must be installed on your PC." );
	}

	void Build( Vector3 camp )
	{
		Place( "props/de_nuke/crate_small.mdl.vmdl", camp + new Vector3( 40f, 50f, 0f ), 20f );
		Place( "props_c17/woodbarrel001.mdl.vmdl", camp + new Vector3( 0f, -10f, 0f ), 0f );
		Place( "props_junk/wood_pallet001a.mdl.vmdl", camp + new Vector3( 20f, -70f, 0f ), 35f );
	}

	// solid: false, as a mount:// prop never has a collision (players without the game would bump into nothing)
	void Place( string model, Vector3 at, float yaw )
	{
		var ground = Scene.Trace.Ray( at + Vector3.Up * 200f, at - Vector3.Up * 400f ).WithoutTags( "player" ).Run();
		_props.Add( SpawnProp( Css + model, ground.Hit ? ground.HitPosition : at, yaw, false ) );
	}

	void Clear()
	{
		foreach ( var prop in _props ) RemoveProp( prop );
		_props.Clear();
	}
}
