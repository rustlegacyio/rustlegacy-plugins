// Legendary: custom items made from the game's own, each with its own color (icon, name and the model in hand). A Golden M4 that hits harder, a Hunter's Bow, a Survivor's Medkit
// that stacks to 10, a Golden Vest (more bullet protection, gold on the body the others see), Binoculars (right click to
// zoom) and an AK-47 with its own model, animations and arms, taken from Facepunch's Rust models on the s&box cloud. They keep their base's model and rules (ammo, crafting, durability) and have their own name,
// description, icon and values. They stay in inventories, boxes and the world save; if this plugin is removed they turn
// back into the plain item.
// The AK-47 is also crafted like the M4, a recipe everyone knows.
// Admins: /legendary opens a menu to give them. Other plugins can give them too: Give( player, "Golden M4" ).
// Install: copy this file into the server's data folder, plugins/Legendary.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class Legendary : RustPlugin
{
	readonly List<string> _names = new List<string>();

	public override void OnLoaded()
	{
		// values are read from the base item, so they follow the game's balance
		var m4 = ItemDatabase.Find( "M4" );
		var golden = new PluginItem { Id = "legendary_golden_m4", Base = "M4", Title = "Golden M4", Description = "25 % more damage, a tighter spread. Only one on the island.", Tint = "#ffc83c", PaintModel = true };
		golden.Stats["Damage"] = m4.Damage * 1.25f;
		golden.Stats["DamageMin"] = m4.DamageMin * 1.25f;
		golden.Stats["Spread"] = m4.Spread * 0.7f;
		Define( golden );

		var bow = ItemDatabase.Find( "Hunting Bow" );
		var hunter = new PluginItem { Id = "legendary_hunters_bow", Base = "Hunting Bow", Title = "Hunter's Bow", Description = "Hits like a rifle, for those who never miss.", Tint = "#8fd16a" };
		hunter.Stats["Damage"] = bow.Damage * 1.6f;
		hunter.Stats["DamageMin"] = bow.DamageMin * 1.6f;
		Define( hunter );

		var medkit = new PluginItem { Id = "legendary_survivor_medkit", Base = "Large Medkit", Title = "Survivor's Medkit", Description = "A Large Medkit that stacks to 10.", Tint = "#7fb8ff" };
		medkit.Stats["MaxStack"] = 10;
		Define( medkit );

		// armor: Protection.<damage type> changes its numbers, Tint + PaintModel its look on the body (and on the corpse)
		var vest = new PluginItem { Id = "legendary_golden_vest", Base = "Kevlar Vest", Title = "Golden Vest", Description = "Stops bullets better than kevlar.", Tint = "#ffc83c", PaintModel = true };
		vest.Stats["Protection.Bullet"] = ItemDatabase.Find( "Kevlar Vest" ).ProtectionFor( RustLegacy.DamageType.Bullet ) * 1.5f;
		Define( vest );

		// any item can zoom: a flare held to the eye
		Define( new PluginItem { Id = "legendary_binoculars", Base = "Flare", Title = "Binoculars", Description = "Right click to look far.", Tint = "#3c3c3c", Zoom = 15 } );

		// a weapon with its own model: the M4's ammo and rules, Rust's AK-47 view model and world model from the cloud (pinned to
		// their revision in plugins/packages.json), its own animations (aiming included), icon, sounds, damage and recoil
		var ak = new PluginItem { Id = "legendary_ak47", Base = "M4", Title = "AK-47", Description = "Hits harder than the M4, kicks harder too.",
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
		Define( ak );
		// the AK-47 is also crafted: the M4's recipe (ingredients, workbench), known by everyone since no blueprint drops for it
		var akRecipe = RecipeOf( "M4" );
		if ( akRecipe != null )
		{
			akRecipe.Result = "legendary_ak47";
			akRecipe.KnownByDefault = true;
			DefineRecipe( akRecipe );
		}

		AddCommand( "legendary", OnCommand, "Legendary items", true, "[item name]" );
	}

	void Define( PluginItem item )
	{
		DefineItem( item );
		_names.Add( item.Title );
	}

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Args.Length > 0 )
		{
			var name = string.Join( " ", cmd.Args );
			Give( p, name, 1 );
			Reply( p, $"Given: <color=#ffd200><b>{name}</b></color>" );
			return;
		}
		var menu = new PluginMenu { Title = "Legendary items", Text = "Custom items of this server. Click to get one.", KeepOpen = true };
		foreach ( var name in _names ) menu.Buttons.Add( new PluginMenuButton { Label = name, Command = $"/legendary {name}", Item = name } );
		ShowMenu( p, menu );
	}
}
