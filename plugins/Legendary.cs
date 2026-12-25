// Legendary: custom items made from the game's own, each with its own color (icon, name and the model in hand). A Golden M4 that hits harder, a Hunter's Bow, a Survivor's Medkit
// that stacks to 10, a Golden Vest (more bullet protection, gold on the body the others see), a Diamond Hatchet and Binoculars (right click to
// zoom). They keep their base's model and rules (ammo, crafting, durability) and have their own name,
// description, icon and values. They stay in inventories, boxes and the world save; if this plugin is removed they turn
// back into the plain item.
// The AK-47 that was here is now its own plugin, AK47.cs (also a Workshop addon).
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
		var golden = new PluginItem { Id = "legendary_golden_m4", Base = "M4", Title = /*lang*/ "Golden M4", Description = /*lang*/ "25 % more damage, a tighter spread.", Tint = "#ffc83c", Material = "gold" };
		golden.Stats["Damage"] = m4.Damage * 1.25f;
		golden.Stats["DamageMin"] = m4.DamageMin * 1.25f;
		golden.Stats["Spread"] = m4.Spread * 0.7f;
		golden.Tracer = "#ffb020";   // the trail of its bullets, gold too and a little thicker
		golden.TracerSize = 1.5f;
		Define( golden );

		var bow = ItemDatabase.Find( "Hunting Bow" );
		var hunter = new PluginItem { Id = "legendary_hunters_bow", Base = "Hunting Bow", Title = /*lang*/ "Hunter's Bow", Description = /*lang*/ "Hits like a rifle, for those who never miss.", Tint = "#8fd16a",
			// its own crosshair, also with the bow drawn
			Crosshair = new PluginCrosshair { Shape = "circle", Color = "#8fd16a", Size = 20, Aiming = true } };
		hunter.Stats["Damage"] = bow.Damage * 1.6f;
		hunter.Stats["DamageMin"] = bow.DamageMin * 1.6f;
		Define( hunter );

		var medkit = new PluginItem { Id = "legendary_survivor_medkit", Base = "Large Medkit", Title = /*lang*/ "Survivor's Medkit", Description = /*lang*/ "A Large Medkit that stacks to 10.", Tint = "#7fb8ff" };
		medkit.Stats["MaxStack"] = 10;
		Define( medkit );

		// armor: Protection.<damage type> changes its numbers, Material (or Tint + PaintModel) its look on the body (and on the corpse)
		var vest = new PluginItem { Id = "legendary_golden_vest", Base = "Kevlar Vest", Title = /*lang*/ "Golden Vest", Description = /*lang*/ "Stops bullets better than kevlar.", Tint = "#ffc83c", Material = "gold" };
		vest.Stats["Protection.Bullet"] = ItemDatabase.Find( "Kevlar Vest" ).ProtectionFor( RustLegacy.DamageType.Bullet ) * 1.5f;
		Define( vest );

		// any item can zoom: a flare held to the eye
		Define( new PluginItem { Id = "legendary_binoculars", Base = "Flare", Title = /*lang*/ "Binoculars", Description = /*lang*/ "Right click to look far.", Tint = "#3c3c3c", Zoom = 15 } );

		// a tool with a power of its own: see OnGather
		Define( new PluginItem { Id = "legendary_molten_pick", Base = "Pick Axe", Title = /*lang*/ "Molten Pick Axe", Description = /*lang*/ "The ore it mines comes out smelted.", Tint = "#ff7a2a", PaintModel = true } );

		// cut in diamond, so it never wears
		var hatchet = new PluginItem { Id = "legendary_diamond_hatchet", Base = "Hatchet", Title = /*lang*/ "Diamond Hatchet", Description = /*lang*/ "It never wears out.", Tint = "#9fe8ff", Material = "diamond" };
		hatchet.Stats["LosesCondition"] = 0;
		Define( hatchet );

		AddCommand( "legendary", OnCommand, /*lang*/ "Legendary items", true, "[item name]" );
		AddTile( new PluginTile { Label = /*lang*/ "Legendary", Command = "/legendary", Icon = "star", AdminOnly = true, Description = /*lang*/ "Legendary items" } );
	}

	/// <summary>The Molten Pick Axe: sulfur and metal instead of their ore. The smelted item is given in its place; what finds no room stays ore.</summary>
	public override int? OnGather( RustPlayer player, ItemDefinition item, int amount )
	{
		if ( item.Title != "Sulfur Ore" && item.Title != "Metal Ore" || !IsItem( player.Inventory.ActiveStack, "legendary_molten_pick" ) ) return null;
		var left = Give( player, item.Title == "Sulfur Ore" ? "Sulfur" : "Metal Fragments", amount );
		if ( left < amount ) Notify( player, new PluginNotice { Style = "gain", Text = Lang.Msg( "{0} x {1}", amount - left, Lang.Name( item.Title == "Sulfur Ore" ? "Sulfur" : "Metal Fragments" ) ) } );
		return left;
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
			Reply( p, Give( p, name, 1 ) == 0 ? Lang.Msg( "Given: <color=#ffd200><b>{0}</b></color>", Lang.Name( name ) ) : /*lang*/ "Not given: no such item, or your inventory is full." );
			return;
		}
		var menu = new PluginMenu { Title = /*lang*/ "Legendary items", Icon = "star", Color = "#ffd200", Text = /*lang*/ "Custom items of this server. Click to get one.", Grid = true, KeepOpen = true };
		foreach ( var name in _names ) menu.Buttons.Add( new PluginMenuButton { Label = name, Command = $"/legendary {name}", Item = name } );
		ShowMenu( p, menu );
	}
}
