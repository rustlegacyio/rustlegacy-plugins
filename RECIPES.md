# Plugin recipes

Five plugins built step by step, each a complete file to copy. The [plugin guide](GUIDE.md) explains every hook and helper they use, and
how to [try one on your own computer](GUIDE.md#3-test-on-your-own-computer).

- [A new weapon](#a-new-weapon-variant-and-skin): an M4 with its own numbers, color and animated skin.
- [A shop](#a-shop): players earn coins by playing and spend them in a window.
- [A crate to break](#a-crate-to-break): a crate that breaks in three steps and leaves loot.
- [Perks to drag](#perks-to-drag): three perks, two at a time, chosen by dragging cards.
- [A hardcore server](#a-hardcore-server): half the resources, no bag on death, no Explosive Charges.

## A new weapon (variant and skin)

A **Marksman M4**: an M4 that hits harder and spreads less, with a smaller clip, its own color and an animated skin.
Admins give it with `/marksman`.

1. Create `plugins/MarksmanM4.cs` with a class of the same name.
2. In `OnLoaded`, start from the game's M4 (`ItemDatabase.Find`) and change its numbers in `Stats`.
3. Give it a `Tint`, so players tell it from a plain M4 at a glance.
4. Add the skin: `Texture` for the first person view, `WorldTexture` for the model the others see. The example below uses
   the guide's liquid metal frames; for your own picture, paint over the M4's two textures from the
   [skins folder](https://github.com/rustlegacyio/rustlegacy-plugins/tree/main/skins) and put their addresses instead.
5. Register an admin command that gives it.

```csharp
using RustLegacy;

public class MarksmanM4 : RustPlugin
{
	public override string Description => "The Marksman M4: harder hits, tighter spread, an animated skin. Admins: /marksman";

	public override void OnLoaded()
	{
		var m4 = ItemDatabase.Find( "M4" );
		var dir = "https://raw.githubusercontent.com/rustlegacyio/rustlegacy-plugins/main/skins/examples/liquid_metal/";
		var frames = "";
		foreach ( var n in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 8, 7, 6, 5, 4, 3, 2 } ) frames += dir + "0" + n + ".jpg ";

		var marksman = new PluginItem
		{
			Id = "marksmanm4_rifle", Base = "M4", Title = "Marksman M4", Description = "Hits harder, spreads less, holds 20.",
			Tint = "#c8ccd4", Texture = frames, WorldTexture = frames, TextureFps = 6,
		};
		marksman.Stats["Damage"] = m4.Damage * 1.2f;
		marksman.Stats["DamageMin"] = m4.DamageMin * 1.2f;
		marksman.Stats["Spread"] = m4.Spread * 0.6f;
		marksman.Stats["ClipSize"] = 20;
		DefineItem( marksman );

		AddCommand( "marksman", OnMarksman, "Give yourself or a player a Marksman M4", true, "[player]" );
	}

	void OnMarksman( ChatCommand cmd )
	{
		var target = cmd.Args.Length > 0 ? FindPlayer( cmd.Args[0] ) : cmd.Player;
		if ( target == null ) { Reply( cmd.Player, "No such player." ); return; }
		Give( target, "Marksman M4" );
		Reply( cmd.Player, $"Marksman M4 given to {target.DisplayName}." );
	}
}
```

The item keeps everything else of the M4: its ammo, its sounds, its crafting. If the plugin is removed, the rifles in
the world turn back into plain M4s, and come back when it returns.

## A shop

A **coin shop**: players earn coins by playing (every minute online, every kill) and spend them on items in a window.
The coins show on the HUD and are kept across restarts.

1. Put the prices in a config class, so the server owner can change them in `plugins/config/CoinShop.json`.
2. Keep each player's coins in a data class, saved in `plugins/data/CoinShop.json`.
3. Pay coins with a timer (`Every`) and in `OnPlayerDeath`, for the killer.
4. Add a `/shop` command and a button in the inventory screen that runs it. Each item of the window runs `/shop <number>`.
5. On a click, check the coins again (they may have changed since the window opened), take them and give the item.

```csharp
using RustLegacy;

public class CoinShopOffer
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
	public int Price { get; set; }
}

public class CoinShopConfig
{
	public int CoinsPerMinute { get; set; } = 2;
	public int CoinsPerKill { get; set; } = 10;
	public List<CoinShopOffer> Offers { get; set; } = new List<CoinShopOffer>
	{
		new CoinShopOffer { Item = "Bandage", Amount = 5, Price = 10 },
		new CoinShopOffer { Item = "Small Medkit", Amount = 2, Price = 25 },
		new CoinShopOffer { Item = "Hatchet", Amount = 1, Price = 30 },
		new CoinShopOffer { Item = "Revolver", Amount = 1, Price = 120 },
		new CoinShopOffer { Item = "9mm Ammo", Amount = 30, Price = 50 },
	};
}

public class CoinShopData
{
	/// <summary>SteamID → coins.</summary>
	public Dictionary<string, int> Coins { get; set; } = new Dictionary<string, int>();
}

public class CoinShop : RustPlugin
{
	public override string Description => "Coins earned by playing and by kills, spent in a shop. /shop or the Shop button";

	CoinShopConfig _config;
	CoinShopData _data;

	public override void OnLoaded()
	{
		_config = LoadConfig<CoinShopConfig>();
		_data = LoadData<CoinShopData>();
		AddCommand( "shop", OnShop, "Spend your coins", false, "[item number]" );
		foreach ( var p in Players ) Welcome( p );
		Every( 60f, () => { foreach ( var p in Players ) if ( !p.IsDead ) Add( p, _config.CoinsPerMinute ); SaveData( _data ); } );
	}

	public override void OnUnloaded() => SaveData( _data );

	public override void OnPlayerConnected( RustPlayer player ) => Welcome( player );

	void Welcome( RustPlayer player )
	{
		SetButton( player, "shop", "Shop", "/shop" );
		Hud( player );
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
	{
		var killer = info.Attacker != null ? info.Attacker.Components.GetInAncestorsOrSelf<RustPlayer>() : null;
		if ( killer != null && killer != player ) Add( killer, _config.CoinsPerKill );
	}

	int Coins( RustPlayer player ) => _data.Coins.ContainsKey( player.SteamId ) ? _data.Coins[player.SteamId] : 0;

	void Add( RustPlayer player, int amount )
	{
		_data.Coins[player.SteamId] = Coins( player ) + amount;
		Hud( player );
	}

	void Hud( RustPlayer player ) => SetHudText( player, "coins", $"<b>{Coins( player )}</b> coins" );

	void OnShop( ChatCommand cmd )
	{
		int pick = 0;
		if ( cmd.Args.Length > 0 && int.TryParse( cmd.Args[0], out pick ) && pick >= 1 && pick <= _config.Offers.Count )
			Buy( cmd.Player, _config.Offers[pick - 1] );
		ShowMenu( cmd.Player, Window( cmd.Player ) );
	}

	void Buy( RustPlayer player, CoinShopOffer offer )
	{
		if ( Coins( player ) < offer.Price ) { player.Notify( $"You need {offer.Price} coins." ); return; }
		Add( player, -offer.Price );
		Give( player, offer.Item, offer.Amount );
		player.Notify( $"Bought {offer.Amount} {offer.Item}" );
	}

	PluginMenu Window( RustPlayer player )
	{
		var menu = new PluginMenu { Title = "Shop", Text = $"You have <b>{Coins( player )}</b> coins.", KeepOpen = true };
		for ( var i = 0; i < _config.Offers.Count; i++ )
		{
			var o = _config.Offers[i];
			var label = o.Amount > 1 ? $"{o.Amount} × {o.Item}" : o.Item;
			menu.Buttons.Add( new PluginMenuButton { Label = $"{label} · {o.Price} coins", Item = o.Item, Command = $"/shop {i + 1}" } );
		}
		return menu;
	}
}
```

### A shop you walk up to

[RoadsideShop.cs](https://github.com/rustlegacyio/rustlegacy-plugins/blob/main/examples/RoadsideShop.cs) sells without a window: a
counter with its price above it, and a car nobody can drive until it is paid.

1. `SpawnProp` places the counter, `SetPropUse( prop, "Buy" )` gives it the **E** key, `SetPropSign` writes the price over it.
2. `OnPropUse` gets the press: `TakeItem` takes the price (`false`: not enough, nothing is taken), then `Give` hands over the item.
   `Give` returns what did not fit: put it in a `SpawnLootBag`.
3. `DefineVehicle` gives the car its own name, the only thing a saved car is known by after a restart.
4. The plugin keeps the owner's SteamID in its data, and `CanEnterVehicle` returns `false` to anyone else at the wheel.

## A crate to break

[BreakableCrate.cs](https://github.com/rustlegacyio/rustlegacy-plugins/blob/main/examples/BreakableCrate.cs): a large crate, then a
small one, then a pallet, then a bag of loot.

1. `SetPropHealth( prop, 100f )` makes a solid prop breakable.
2. `OnPropDamaged` runs at each hit. When `PropHealth( prop )` is 0, the game removes the prop right after.
3. A prop keeps its model for life: spawn the next stage at the same place, in that hook.
4. After the last stage, `SpawnLootBag` and `Give( bag, item, amount )` drop the loot, and `After` brings the crate back.

## Perks to drag

A **perk board**: three perks, two at a time, chosen by dragging cards from one box to another. `/perks` opens it.

1. Keep the perks each player carries in a data class, saved in `plugins/data/PerkBoard.json`.
2. Show a window with two `Boxes`: the perks they do not have, and the active ones, with `Max = 2`.
3. In `OnMenuDrop`, note the new place of the card, save, apply the perks and show the window again.
4. Apply them: `SetMovement` for the speed, `OnGather` for the ore and the wood.

```csharp
using RustLegacy;

public class PerkBoardData
{
	/// <summary>SteamID → the perks they carry.</summary>
	public Dictionary<string, List<string>> Perks { get; set; } = new Dictionary<string, List<string>>();
}

public class PerkBoard : RustPlugin
{
	public override string Description => "Three perks, two at a time, dragged from one box to another. /perks";

	PerkBoardData _data;

	public override void OnLoaded()
	{
		_data = LoadData<PerkBoardData>();
		AddCommand( "perks", OnPerks, "Choose your perks" );
		AddTile( new PluginTile { Label = "Perks", Command = "/perks", Icon = "stars", Category = "Play", Description = "Choose two perks" } );
		foreach ( var p in Players ) Apply( p );
	}

	public override void OnPlayerConnected( RustPlayer player ) => Apply( player );

	List<string> PerksOf( RustPlayer player )
	{
		if ( !_data.Perks.ContainsKey( player.SteamId ) ) _data.Perks[player.SteamId] = new List<string>();
		return _data.Perks[player.SteamId];
	}

	void Apply( RustPlayer player ) => SetMovement( player, PerksOf( player ).Contains( "runner" ) ? 1.1f : 1f );

	void OnPerks( ChatCommand cmd ) => ShowMenu( cmd.Player, Window( cmd.Player ) );

	PluginMenu Window( RustPlayer player )
	{
		var mine = PerksOf( player );
		var cards = new List<PluginMenuCard>
		{
			new PluginMenuCard { Id = "runner", Label = "Runner", Icon = "directions_run", Tooltip = "You run 10% faster" },
			new PluginMenuCard { Id = "miner", Label = "Miner", Icon = "Pick Axe", Tooltip = "Twice the ore" },
			new PluginMenuCard { Id = "woodcutter", Label = "Woodcutter", Icon = "Hatchet", Tooltip = "Twice the wood" },
		};
		var free = new PluginMenuBox { Id = "free", Title = "Perks" };
		var active = new PluginMenuBox { Id = "active", Title = "Active", Max = 2 };
		foreach ( var card in cards )
		{
			if ( mine.Contains( card.Id ) ) active.Cards.Add( card );
			else free.Cards.Add( card );
		}
		var menu = new PluginMenu { Title = "Perks", Text = "Drag the perks you want to <b>Active</b>." };
		menu.Boxes.Add( free );
		menu.Boxes.Add( active );
		return menu;
	}

	public override void OnMenuDrop( RustPlayer player, string card, string from, string to )
	{
		var mine = PerksOf( player );
		if ( to == "active" ) mine.Add( card );
		else mine.Remove( card );
		SaveData( _data );
		Apply( player );
		ShowMenu( player, Window( player ) );
	}

	public override int? OnGather( RustPlayer player, ItemDefinition item, int amount )
	{
		var perk = item.Title == "Wood" ? "woodcutter" : item.Title.EndsWith( " Ore" ) ? "miner" : "";
		return PerksOf( player ).Contains( perk ) ? amount * 2 : amount;
	}
}
```

`OnMenuDrop` has nothing to verify here: the server already checked that the card was in the box it left, and that the other
one was not full. A perk that costs something would be paid, or refused, in it. When a card is worth an item or money, check your own
data again in `OnMenuDrop`: the window may be an old one, from before another player took the same thing.

## A hardcore server

Rules that make every life count:

| Rule | Hook |
| --- | --- |
| Half the resources from every node, tree and carcass | `OnGather` |
| No bag on death: the inventory is lost | `CanDropDeathBag` |
| Players can always hurt each other, even with `rl_pvp 0` | `CanTakeDamage` |
| No crafting of Explosive Charges | `CanCraft` |

1. Return half the amount from `OnGather`. A hit often gives a single resource, so keep each player's odd half and
   give it on their next hit: halving 1 would otherwise give 0 or, rounded up, 1.
2. Return `false` from `CanDropDeathBag`.
3. In `CanTakeDamage`, return `true` when the attacker is a player. Return `null` otherwise: animals and falls follow the
   game's rules.
4. In `CanCraft`, refuse the items of a list and tell the player why.

```csharp
using RustLegacy;

public class Hardcore : RustPlugin
{
	public override string Description => "Hardcore: half gathering, inventory lost on death, PvP always on, no explosives crafting.";

	/// <summary>Each player's half resource left over, given with their next hit (SteamID → 0 or 1).</summary>
	Dictionary<string, int> _carry = new Dictionary<string, int>();

	public override int? OnGather( RustPlayer player, ItemDefinition item, int amount )
	{
		var total = amount + (_carry.ContainsKey( player.SteamId ) ? _carry[player.SteamId] : 0);
		_carry[player.SteamId] = total % 2;
		return total / 2;
	}

	public override bool? CanDropDeathBag( RustPlayer player ) => false;

	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		var attacker = info.Attacker != null ? info.Attacker.Components.GetInAncestorsOrSelf<RustPlayer>() : null;
		return attacker != null && attacker != victim ? true : null;
	}

	public override bool? CanCraft( RustPlayer player, ItemDefinition item, int amount )
	{
		if ( item.Title != "Explosive Charge" ) return null;
		player.Notify( "No explosives crafting on this server." );
		return false;
	}
}
```

Write the rules where players see them before they join: in the server's name or description, and in a welcome
window ([ServerInfo.cs](https://rustlegacy.io/plugins/ServerInfo.cs)).
