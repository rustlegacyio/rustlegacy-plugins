// BreakableCrate: example of a prop that breaks in stages. Shots and blows turn a large crate into a small one, then into a pallet,
// then into a bag of loot. It comes back later.
// Admins: look at the ground and type /breakablecrate to place one, as many as you like. /breakablecrate clear removes them all.
// Install: copy this file into the server's data folder, plugins/BreakableCrate.cs. It does not come with the game.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class BreakableCrateConfig
{
	/// <summary>Of each stage.</summary>
	public float Health { get; set; } = 100f;
	public float BackMinutes { get; set; } = 10f;
	public Dictionary<string, int> Loot { get; set; } = new Dictionary<string, int>
	{
		["Cloth"] = 10, ["Low Quality Metal"] = 5, ["Small Medkit"] = 1,
	};
}

public class BreakableCratePlace
{
	public Vector3 Position { get; set; }
	public float Yaw { get; set; }
}

public class BreakableCrateData
{
	public List<BreakableCratePlace> Places { get; set; } = new List<BreakableCratePlace>();
}

/// <summary>A crate in the world: where it stands, how broken it is, and the prop that shows it.</summary>
public class BreakableCrateBox
{
	public BreakableCratePlace Place;
	public int Stage;
	public GameObject Prop;
}

public class BreakableCrate : RustPlugin
{
	// from whole to broken
	static readonly string[] Models = new string[] { "woodboxlarge", "woodbox", "pallet" };

	public override string Description => "Example: a crate that breaks in stages and drops loot. /breakablecrate (admins)";

	BreakableCrateConfig _config;
	BreakableCrateData _data;
	readonly List<BreakableCrateBox> _boxes = new List<BreakableCrateBox>();

	public override void OnLoaded()
	{
		_config = LoadConfig<BreakableCrateConfig>();
		_data = LoadData<BreakableCrateData>();
		AddCommand( "breakablecrate", OnCommand, "Place a crate to break where you look, or clear them all", true, "clear" );
		foreach ( var place in _data.Places ) Add( place );
	}

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Arg( 0 ) == "clear" )
		{
			foreach ( var box in _boxes ) RemoveProp( box.Prop );
			_boxes.Clear();
			_data.Places.Clear();
			SaveData( _data );
			Reply( p, "Crates removed." );
			return;
		}
		var aim = Aim( p, 8f );
		if ( aim == null || (aim.Kind != "world" && aim.Kind != "building") || aim.Normal.z < 0.7f ) { Reply( p, "Look at the ground or a floor, within 8 m." ); return; }
		var place = new BreakableCratePlace { Position = aim.Point, Yaw = p.Controller.EyeAngles.yaw };
		_data.Places.Add( place );
		SaveData( _data );
		Add( place );
		Reply( p, "Crate placed. Break it!" );
	}

	void Add( BreakableCratePlace place )
	{
		var box = new BreakableCrateBox { Place = place };
		_boxes.Add( box );
		Show( box );
	}

	/// <summary>A prop keeps its model for life: each stage is a new prop, at the same place.</summary>
	void Show( BreakableCrateBox box )
	{
		var model = Models[box.Stage];
		box.Prop = SpawnProp( $"models/legacy/{model}/{model}.vmdl", box.Place.Position, box.Place.Yaw );
		SetPropLook( box.Prop, "#ffffff", model == "pallet" ? 0.6f : 1f );   // twice as wide as the small crate
		SetPropHealth( box.Prop, _config.Health );
	}

	// runs on the host at each hit, the health already lowered; at 0 the game removes the prop right after this
	public override void OnPropDamaged( GameObject prop, RustPlayer attacker, RustLegacy.DamageInfo info )
	{
		if ( PropHealth( prop ) > 0f ) return;
		foreach ( var box in _boxes )
		{
			if ( box.Prop != prop ) continue;
			PlaySound( "plugin_wood_break", box.Place.Position );
			box.Stage++;
			if ( box.Stage < Models.Length ) Show( box );
			else Open( box );
			return;
		}
	}

	void Open( BreakableCrateBox box )
	{
		box.Prop = null;
		var bag = SpawnLootBag( box.Place.Position + Vector3.Up * 20f, "Broken crate" );
		foreach ( var item in new List<string>( _config.Loot.Keys ) ) Give( bag, item, _config.Loot[item] );
		After( _config.BackMinutes * 60f, () =>
		{
			if ( !_boxes.Contains( box ) ) return;   // cleared in the meantime
			box.Stage = 0;
			Show( box );
		} );
	}
}
