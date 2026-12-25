// AK47: Rust's AK-47, taken from Facepunch's Rust models on the s&box cloud, with its own animations (aiming included),
// arms, icon and sounds. It fires the M4's ammo, hits harder and kicks harder, and is crafted with the M4's recipe, known
// by everyone. It stays in inventories, boxes and the world save; if this plugin is removed it turns back into an M4.
// Admins: /ak47 gives one. For everyone: set AdminOnly to false in plugins/config/AK47.json. Other plugins can give it too:
// Give( player, "AK-47" ).
// Install, either way (the same plugin):
// - it comes with the game: tick it in host lobby > game settings > Plugins, or copy this file into the server's data
//   folder, plugins/AK47.cs;
// - or subscribe to the Workshop addon "Rust AK-47 for Legacy", which carries this same file. On a server that has both,
//   the game's copy runs and the addon's stays off.
// Its id stays legendary_ak47: it was part of the Legendary plugin, and the AK-47s already saved come back with it.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class AK47Config
{
	/// <summary>Only admins (and the host of a lobby) may give themselves one with /ak47; false: everyone.</summary>
	public bool AdminOnly { get; set; } = true;
}

public class AK47 : RustPlugin
{
	public override void OnLoaded()
	{
		var config = LoadConfig<AK47Config>();
		// values are read from the M4, so they follow the game's balance
		var m4 = ItemDatabase.Find( "M4" );
		if ( m4 == null ) { Log.Warning( "[AK47] no M4 in this version of the game: AK-47 not defined" ); return; }

		// a weapon with its own model: the M4's ammo and rules, Rust's AK-47 view model and world model from the cloud (pinned to
		// their revision in plugins/packages.json), its own animations (aiming included), icon, sounds, damage and recoil
		var ak = new PluginItem { Id = "legendary_ak47", Base = "M4", Title = "AK-47", Description = /*lang*/ "Hits harder than the M4, kicks harder too.",
			Icon = "https://cdn.sbox.game/org/rust/w_ak47/thumb/5778661eda70940b277d1b98e50415b9dce6f8a78d3aa911abf51c802e160717-rgba.png",
			ViewModel = "rust.v_ak47", ViewOffset = "-6,-7,-149", ViewAngles = "0,3,0", Sight = "AK47_ROOT_Bone 8,-3.07,145.5",
			Muzzle = "AK47_ROOT_Bone 72,-3.07,139.9",
			WorldModel = "rust.w_ak47", WorldOffset = "-0.9,3,0", WorldAngles = "0,100,-90", WorldScale = 0.42f };
		ak.Sequences["deploy"] = "v_ak47u@deploy";
		ak.Sequences["idle"] = "v_ak47u@idle";
		ak.Sequences["fire"] = "v_ak47u@fire_1";
		ak.Sequences["reload"] = "v_ak47u@reload";
		ak.Sequences["aim"] = "v_ak47u@idle_ADS";
		ak.Sequences["aimfire"] = "v_ak47u@fire_ADS";
		ak.Sounds["fire"] = "rust.extragunshota";
		ak.Sounds["reload"] = "drakefruit.rifle_reload";
		ak.Stats["Damage"] = m4.Damage * 1.2f;
		ak.Stats["DamageMin"] = m4.DamageMin * 1.2f;
		ak.Stats["RecoilPitchMin"] = m4.RecoilPitchMin * 1.6f;
		ak.Stats["RecoilPitchMax"] = m4.RecoilPitchMax * 1.6f;
		ak.Stats["RecoilYawMax"] = m4.RecoilYawMax * 1.5f;
		ak.Stats["Range"] = 160 * 39.37f;   // bullets fly 160 m (inches in the game: 39.37 per meter)
		ak.Stats["ProjectileSpeed"] = 375 * 39.37f;   // at 375 m/s, current Rust's 5.56 ammo (wiki.facepunch.com)
		ak.Stats["FireRate"] = 60f / 450;   // 450 rounds a minute as in current Rust, the M4 fires 480
		ak.Stats["ClipSize"] = 30;
		ak.Stats["ReloadTime"] = 4.4f;   // seconds, as in current Rust (wiki.rustclash.com); the hotbar slot fills meanwhile and its reload animation is played to last as long
		ak.Stats["DeployTime"] = 1f;   // seconds before it fires once taken in hand (current Rust: 1 s), its deploy animation too
		ak.Stats["WearRate"] = 0.5f;   // wears half as fast as the game's weapons; LosesCondition / Repairable 0 or 1 work too
		DefineItem( ak );
		// the AK-47 is also crafted: the M4's recipe (ingredients, workbench), known by everyone since no blueprint drops for it
		var akRecipe = RecipeOf( "M4" );
		if ( akRecipe != null )
		{
			akRecipe.Result = "legendary_ak47";
			akRecipe.KnownByDefault = true;
			DefineRecipe( akRecipe );
		}

		AddCommand( "ak47", OnCommand, "AK-47", config.AdminOnly );
		AddTile( new PluginTile { Label = "AK-47", Command = "/ak47", Icon = "my_location", Category = "World", AdminOnly = config.AdminOnly } );
	}

	void OnCommand( ChatCommand cmd )
	{
		Reply( cmd.Player, Give( cmd.Player, "AK-47", 1 ) == 0 ? /*lang*/ "Given: <color=#ffd200><b>AK-47</b></color>" : /*lang*/ "Your inventory is full." );
	}
}
