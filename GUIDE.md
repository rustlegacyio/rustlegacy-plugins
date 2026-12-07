# Server plugins

A plugin changes how a Rust Legacy server plays: a PvP arena, kits, teleports, events, custom chat commands. It is a
single C# file that the server owner drops in a folder. The server runs it with s&box's built-in script engine: no
build, no tools to install, and no access to the game's source code needed.

Plugins run on the server only. Players need nothing: they join as usual and use the plugin through chat commands.

**Plugin or addon?** The same code can ship two ways:

| | Plugin | Workshop addon |
| --- | --- | --- |
| What it is | One `.cs` file | An s&box Workshop item, made in the s&box editor (it comes with s&box) |
| What it holds | Code only | A plugin (a `.server.csx` file) and its own files: models, materials, textures, sounds, images |
| Content it can use | The game's own models and sounds, public models and sounds of [sbox.game](https://sbox.game), installed games (`mount://`) | The same, plus its own files |
| How a server gets it | The owner drops the file in the `plugins` folder | Subscribed on the Workshop (a lobby) or listed in `config/workshop.json` (a dedicated server) |
| What players download | Nothing but the sbox.game packages it uses | The whole addon, before joining |
| What you need | A text editor | The s&box editor. Neither needs the game's source code |

Start with a plugin: it is one file, it reloads in 2 seconds while you play, and most plugins never need more. Move it
into an addon when it needs a file that is not on sbox.game, such as your own model, a repainted texture or your own
sounds. Another option is to publish that model or sound on sbox.game yourself; then a plain plugin can use it.
See [Plugins in a Workshop addon](#plugins-in-a-workshop-addon).

## 1. Install a plugin

**Lobby hosted from the main menu**: the plugins of rustlegacy.io/plugins come with the game. In **host game**, open the
**Plugins** tab of the game settings and turn on the ones you want: each save has its own list, none by default. To run
your own plugin, or your edited copy of one, put its `.cs` file in `data/redfive/rustlegacy/plugins/` inside the s&box
install (Steam: `steamapps/common/sbox`): it shows in the same tab (a file named like a bundled plugin replaces it), turn
it on there too.

**Dedicated server**: put the `.cs` file in `data/redfive/rustlegacy/plugins/` inside the server folder (next to
`rustlegacy_world.json`). Every file of the folder runs, unless the folder has an `enabled.txt` file: then only the
plugins it names run, one name per line (`#` starts a comment, an empty file runs none). It can also name a plugin of
rustlegacy.io/plugins with no file in the folder, which runs the copy that comes with the game. A game started in the
s&box editor reads the same file.

Create the folder if it does not exist. The server reads it every 2 seconds: a new or changed file starts within
2 seconds, a deleted file stops, and so does a name added to or removed from `enabled.txt`. No restart needed.

In game, an admin can do the same from **Admin > SERVER > Plugins**: each plugin of the folder, of the game and of the
addons, with an On/Off switch. On a lobby it changes the save's list, on a dedicated server it writes `enabled.txt`
(created with the plugins that run if there was none: a new file in the folder then waits to be turned on). Every plugin
restarts at each switch, as for a file change.

- A plugin's settings are in `plugins/config/<Name>.json`, written the first time it runs. Edit the file, then save the plugin file again (or run `rl_plugins_reload`) to apply them.
- Its saved data (scores, positions...) is in `plugins/data/<Name>.json`.
- `rl_plugins` in the server console lists the plugins and whether they run. Errors in a plugin show in the server console with the file, line and column; the game keeps running.
- `rl_plugins_reload` restarts every plugin.

When any plugin file changes, **all** plugins restart (each one's `OnUnloaded`, then `OnLoaded`). Plugins should keep
what matters in their data file, as Arena does.

### Admins and admin-only plugins

Admins are the host of a lobby, the accounts with the `admin` claim in `config/users.json` (dedicated server, see the
hosting guide) and the players made admin from **Admin > Players**. Plugins check it with `IsAdmin( player )`, and
their admin commands answer "is for admins" to everyone else.

To keep a whole plugin for admins, whatever its own settings say, list it in `rl_plugins_admin_only` (server console or
command line, kept from one start to the next):

```
rl_plugins_admin_only Give,Creative
```

Players who are not admins then do not see its commands, buttons, menus, HUD texts or markers, and its commands refuse
them. The plugin still runs for everyone (NoMobs keeps blocking mobs). `rl_plugins` shows "admins only" next to it.

### Groups and permissions

Plugins share groups and permissions, like on Oxide: a plugin asks "may this player use `kits.vip`?", and the server
owner decides who may, by putting players in groups and granting permissions to groups. Everyone is in `default`;
admins (and members of the `admin` group) have every permission. A permission ending in `.*` grants all those under
it (`kits.*`), `*` grants everything. It is all kept in `plugins/permissions.json`.

From the server console (or an admin's console):

| Command | Does |
| --- | --- |
| `rl_perm list` | Groups, their permissions, and the permissions the plugins declared |
| `rl_perm show <player\|group>` | A player's groups, or a group's permissions |
| `rl_perm group <name> [parent]` | Create a group, optionally inheriting another (`rl_perm group supporter`, `rl_perm group vip supporter`) |
| `rl_perm delete <group>` | Delete a group |
| `rl_perm add <player> <group>`, `rl_perm remove <player> <group>` | Put a player in a group or take them out: a name of someone online, or a SteamID |
| `rl_perm grant <group\|player> <perm>`, `rl_perm revoke ...` | Give or take back a permission |

With [Groups.cs](https://rustlegacy.io/plugins/Groups.cs), admins do the same in game (`/group`, with a menu).

Only install plugins you trust. A plugin can do anything an admin can: give items, teleport, kill, kick. It cannot
read or write files outside the game's data folder, reach the internet or touch the players' computers (the script
engine blocks it).

## 2. Ready-made plugins

Seventeen plugins come with the game's documentation, also on GitHub with screenshots:
[rustlegacyio/rustlegacy-plugins](https://github.com/rustlegacyio/rustlegacy-plugins). Download one, put it in the `plugins` folder, done. Their buttons sit
at the top left of the inventory screen; the keys are **Server plugin key 1 to 4** (H, J, K and N by default), which
each player can change in the s&box key bindings.

### Arena

[Arena.cs](https://rustlegacy.io/plugins/Arena.cs) is a PvP training area, after the Legacy *ArenaMiniGames* plugin.
Players type `/arena join` (or use the **Arena** button, key 3) to fight. They respawn in the arena when they die, lose
nothing, and get their own inventory and position back with `/arena leave`. Fighters only hurt each other: nobody
outside can hit them, bots and animals leave them alone, and nobody can be hurt in the first 3 seconds at a spawn point.
It works on a PvE server too (`rl_pvp 0`).

| Mode | Rules |
| --- | --- |
| `ffa` (free for all) | Everyone gets the same kit. The first to 15 kills wins the round |
| `randomkit` | The kit changes at each death (M4, MP5A4, shotgun, bolt action rifle, revolver...). The first to 15 kills wins |
| `gungame` | Each kill gives the next weapon of the list. The first to get a kill with the last one (the rock) wins |

Set it up:

1. Copy `Arena.cs` into the `plugins` folder.
2. As an admin (or the host of a lobby), stand where a fighter should appear and type `/arena addspawn`. Repeat for each spawn point (a few, spread around the area you picked). `/arena clearspawns` removes them all.
3. Pick the mode with `/arena mode ffa`, `randomkit` or `gungame`, or from the Arena button's menu.
4. Kits, kills per round, respawn delay and spawn protection are in `plugins/config/Arena.json`.

| Command | Who | Does |
| --- | --- | --- |
| `/arena menu` | everyone | The Arena menu (also the Arena button): join, leave, best players, and the mode and spawn points for admins |
| `/arena join` | everyone | Save your inventory and position, get the kit, go to a spawn point |
| `/arena leave` | fighters | Back where you were, with your own inventory |
| `/arena top` | everyone | The 5 best killers and their rounds won |
| `/arena mode <mode>` | admins | Change the mode; a new round starts |
| `/arena addspawn`, `/arena clearspawns` | admins | Spawn points |

Fighters who disconnect, or are in the arena when the server stops or the plugin restarts, get their things back.
An arena server that wants a clear sky for its fights adds [ClearSky](#clearsky).

### Creative

[Creative.cs](https://rustlegacy.io/plugins/Creative.cs): everyone can fly. The **Fly** button (key 1) or `/fly` turns
it on and off; flying players are back in the air after a respawn. `AdminOnly` in `plugins/config/Creative.json` keeps
it to admins.

### Give

[Give.cs](https://rustlegacy.io/plugins/Give.cs): an item menu like the admin menu's. The **Give** button (key 2) or
`/give` opens it: items by category, a search box, one click gives a full stack. `/give <item> [amount]` gives directly
(`/give Wood 500`). Admins only by default: set `AdminOnly` to `false` in `plugins/config/Give.json` on a creative
server.

### Airdrop

[Airdrop.cs](https://rustlegacy.io/plugins/Airdrop.cs) shows where the supply drops are. When a plane drops a crate,
every player gets a chat line with its distance, direction and map square; a marker follows each crate on screen and
on the map (G), and the top right corner of the HUD shows the nearest one. `/airdrop` lists the crates. Each player
chooses what they see, kept across visits: `/airdrop settings` opens a menu of switches, `/airdrop chat|hud|marker on|off`
changes one part, `/airdrop off` and `/airdrop on` all of them. A part switched off in `plugins/config/Airdrop.json` is
off for everyone. In Legacy players found drops by watching the plane and the smoke:
this plugin makes that race shorter, so it is up to each server.

### NoMobs

[NoMobs.cs](https://rustlegacy.io/plugins/NoMobs.cs): no zombies and no mutants (and, if you want, no wildlife or only
some species, in `BlockedSpecies`: `"Wolf"`, `"Bear"`...). Those already on the island are removed when it starts; their
spawn points stay idle while it runs. Remove the file and they come back by themselves within `rl_mob_respawn` (5
minutes by default). Admins: `/mobs` shows what is blocked, `/mobs zombie|mutant|animal on|off` changes it. The AI
survivors are not mobs: `rl_bots 0` turns them off.

### ClearSky

[ClearSky.cs](https://rustlegacy.io/plugins/ClearSky.cs): no rain and no storm, a clear sky all the time. The weather is
the same for the whole island, so it is for the whole server: a shower never starts, and the admin menu's RAIN / STORM
and `rl_rain` are refused too. Remove the file and the showers come back by themselves. It is the example of
`CanChangeWeather` and `SetWeather`.

### ServerInfo

[ServerInfo.cs](https://rustlegacy.io/plugins/ServerInfo.cs): your server's welcome window, with your logo as a banner,
your rules and buttons to the other plugins (`/info`, or the **Info** button). New players see it once; the logo can
also stay in the top left corner of the HUD. Put your image addresses in `plugins/config/ServerInfo.json` (see
**Images** below for where they can be hosted).

### Presents

[Presents.cs](https://rustlegacy.io/plugins/Presents.cs): Christmas presents scattered on the island; walk onto one
to open it (a few random items and a coin sound). Opened presents come back elsewhere every 10 minutes. The present
and the sound are not in the game: they come from the s&box cloud (see **Models and sounds from the s&box cloud**), and
players download them when they join. Admins: `/presents spawn`, `/presents clear`.

### Legendary

[Legendary.cs](https://rustlegacy.io/plugins/Legendary.cs): custom items made from the game's own, each with its own
color on its icon, a frame of that color in the inventory and its name in that color: a Golden M4 (25 % more damage, a
tighter spread, and a gun painted gold in hand), a green Hunter's Bow and a blue Survivor's Medkit that stacks to 10. Admins give them with
`/legendary`. They stay in inventories, boxes and the world save; if the plugin is removed, they turn back into the
plain M4, bow and medkit, and become legendary again when it comes back.

### AlphaWolf

[AlphaWolf.cs](https://rustlegacy.io/plugins/AlphaWolf.cs): a custom mob. Every 20 minutes an Alpha Wolf (half again
as big, black, 500 health, more leather and fat when butchered) appears somewhere on the island and everyone is told
the map square. Admins: `/alpha` spawns one in front of them, `/alpha clear` removes it.

### Economy

[Economy.cs](https://rustlegacy.io/plugins/Economy.cs): money for every player. It is earned by playing (25 every 10
minutes online, a bar on the HUD fills up to the next payday), by gathering (4 for every 100 resources) and by killing
other players (30). `/shop` (or the **Shop** button of the inventory screen) sells resources, weapons, ammo, medical items, tools and
building items in tiles, greyed when too expensive; `/sell` buys resources back; `/pay` sends money to another player
(a menu with an amount to type, or `/pay <player> <amount>`); `/richest` lists the ten richest. Admins: `/eco give`,
`take` and `set <player> <amount>`. Prices, rewards and the items for sale are in `plugins/config/Economy.json`.

### Kits

[Kits.cs](https://rustlegacy.io/plugins/Kits.cs): kits claimed with `/kit` or the **Kits** button (key 4), each with its
own waiting time and, if wanted, a permission: `starter` for everyone (every 30 minutes), `vip` for the `vip` group
(`kits.vip`, every hour), `admin` for admins (`kits.admin`). Players see the kits they cannot claim, locked, so they
know what VIP brings. Add kits in `plugins/config/Kits.json`; a kit with `"Permission": "kits.event"` is claimed by
whoever gets that permission (`rl_perm grant event kits.event`).

### ReservedSlots

[ReservedSlots.cs](https://rustlegacy.io/plugins/ReservedSlots.cs): priority access. The last slots of the server (2 by
default) are kept for the players with `reservedslots.use` (the `vip` group, and admins): when only those are left,
anyone else is refused with a message and tries again later. s&box has no waiting line while connecting, so this is
how a priority queue works here: VIPs always find a slot.

### Home

[Home.cs](https://rustlegacy.io/plugins/Home.cs): a perk kept for a group. Players with `home.use` (the `vip` group,
and admins) save a home with `/sethome` and go back with `/home` (10 seconds standing still, once every 15 minutes;
admins at once). Everyone else is told it is a VIP perk.

### Groups

[Groups.cs](https://rustlegacy.io/plugins/Groups.cs): admins manage groups in game. `/group` opens a menu with every
player online under each group (a click puts them in or takes them out); `/group add <player> <group>`,
`/group remove`, `/group create <name> [parent]`, `/group grant <group> <perm>`, `/group revoke`, `/group info`.

### Chat

[Chat.cs](https://rustlegacy.io/plugins/Chat.cs): a tag before the name of admins (`[Admin]`) and of the `vip` group
(`[VIP]`, with a star) in the public chat, a word filter (the words of `BannedWords` in `plugins/config/Chat.json` become stars)
and a mute: admins type `/mute <player> [minutes]` (60 by default) and `/unmute <player>`. Add a tag for any group in
the settings, with an icon: a Material icon name or an image address (`Icon`), and its tooltip (`Tooltip`).

### Remover

[Remover.cs](https://rustlegacy.io/plugins/Remover.cs): players take down a piece of their own building or an object
they placed by looking at it and typing `/remove` (or the **Remove** button, key 3), and get it back. Refused for
5 minutes after an explosion hit one of their buildings, so nobody pulls a door out mid raid. Admins remove anything, and
`/owner` tells whose a piece or an object is.

### Teleporter

[Teleporter.cs](https://rustlegacy.io/plugins/Teleporter.cs): a new object made by a plugin, the Teleport Pad. Admins
give two with `/teleporter [player]`; a player places them, and using one (E, **Teleport**) takes them to the other,
once every 30 seconds. Two pads per player. The pad is a Small Stash with a metal plate from the s&box cloud as its
model: the short file is a starting point for your own objects.

### Rally

[Rally.cs](https://rustlegacy.io/plugins/Rally.cs): a custom car, the Rally: an orange Catamount with a stronger engine
(top speed 50 instead of 40). Admins put one in front of them with `/rally`. The cars stay in the world and the
save; if the plugin is removed, the Rallies already out keep their color and speed.

### Survival

[Survival.cs](https://rustlegacy.io/plugins/Survival.cs): a harder island, and a reward for staying alive. The cold hurts
at night (3 health a minute), hunger comes half again as fast, gathering gives half, and you wake up with half your
health. Every minute alive earns a point and every 60 points is a level, which adds 10 to your maximum health, up to 200:
the health bar grows with it, and a death keeps the level. `/level` shows yours. The numbers are in
`plugins/config/Survival.json`, the points in `plugins/data/Survival.json`. It also adds a drink, the Rad Tonic (made at
a workbench from a Can of Beans and Anti-Radiation Pills, everyone knows the recipe), which clears 300 rads; half the guns
found in crates and airdrops come as a Rad Tonic instead, and the 9mm Pistol costs twice its metal. Remove the file and
the server's gathering, hunger, health, recipes and loot go back to normal.

### Outpost

[Outpost.cs](https://rustlegacy.io/plugins/Outpost.cs): a barter counter. An admin places it with `/outpost set` where
they stand, facing where they look: a trader in a pilot's suit, a soldier 3 m on each side and a lantern 1.5 m in front
that lights the counter at night. Press E on the trader (**Trade**) to swap resources for supplies: 100 Wood for a
Bandage, 50 Metal Fragments for 30 556 Ammo, 20 Leather for a Small Medkit, one click per trade, greyed when you cannot
pay (nothing is taken if your inventory is full). The trader cannot be hurt; the guards (kevlar, M4) both shoot whoever
hits one of them, then walk back to their post; killed, they drop their bag and come back when the plugins restart.
`/outpost remove` takes it all away. The position and the offers are in `plugins/config/Outpost.json`. It shows human
NPCs (`DefineBot` with the Soldier and Pilot bodies, `OnBotUse`) and a prop from the s&box cloud (`facepunch.lantern`)
lit with `SetLight`.

### AK47

[AK47.cs](https://rustlegacy.io/plugins/AK47.cs): Rust's AK-47, with the view model, world model, animations and sounds
of Facepunch's Rust packages on the s&box cloud. It fires the M4's ammo, hits 20 % harder and kicks harder, and is
crafted with the M4's recipe, known by everyone. Admins give one with `/ak47` (everyone with `AdminOnly: false` in
`plugins/config/AK47.json`). The same file is also the Workshop addon
**Rust AK-47 for Legacy** (see [Plugins in a Workshop addon](#plugins-in-a-workshop-addon)): the two ways to ship a
plugin, side by side. It used to be part of Legendary and keeps its item id, so the AK-47s already saved come back with
it; without it they are M4s.

Kits, ReservedSlots and Home each give their permission to the `vip` group the first time they run; after that the
server owner decides (`rl_perm revoke vip home.use` sticks).

## 3. Test on your own computer

You do not need a dedicated server to try a plugin, or to write one:

1. Put the plugin in the s&box install's `data/redfive/rustlegacy/plugins/` folder.
2. Start Rust Legacy, pick **host game** in the main menu, turn the plugin on in the **Plugins** tab of the game settings and start. Your lobby runs the plugin; its messages and errors are in the s&box console.
3. Edit and save the file while you play: it restarts within 2 seconds.

To test a dedicated server before opening it to players, start `sbox-server` on your own computer as in the hosting
guide and join it with `connect <id>` (the id comes from `status` in the server console).

## 4. Write a plugin

A plugin is one file, `<Name>.cs`, that declares `public class <Name> : RustPlugin`. The class name must match the file
name. It overrides the hooks it needs and calls the helpers of `RustPlugin`.

```csharp
using RustLegacy;

public class Welcome : RustPlugin
{
	public override void OnLoaded()
	{
		AddCommand( "online", cmd => Reply( cmd.Player, $"{Players.Count()} players online" ), "How many players are online" );
	}

	public override void OnPlayerConnected( RustPlayer player )
	{
		Broadcast( $"{player.DisplayName} washed up on the beach." );
	}
}
```

Give it a `Description`, one sentence: players read it in the **plugins** panel of their pause menu (Escape), next to a
badge telling a plugin of rustlegacy.io/plugins from one made for your server. Plain text, 200 characters at most.
Without one, a plugin of the site keeps the site's line and yours shows only its name.

```csharp
	public override string Description => "Says how many players are online. /online";
```

### Hooks

They run on the server. Override only the ones you need. A hook that returns `bool?` answers "may this happen?":
`false` refuses, `true` allows, `null` lets the game's rules decide. For those, the first plugin (in file name order)
that returns something other than `null` decides.

#### Plugin and players

| Hook | When |
| --- | --- |
| `void OnLoaded()` | The plugin starts (server start, or a plugin file changed) |
| `void OnUnloaded()` | The plugin stops. Its commands and timers are removed for you |
| `string CanConnect( PluginConnection c )` | Someone asks to join, before they appear: return a text to refuse them with it (reserved slots, whitelist, bad names), `null` to let them in. `c.SteamId`, `c.Name`, `c.IsAdmin` |
| `void OnPlayerConnected( RustPlayer player )` | A player appears on the server |
| `void OnPlayerDisconnected( RustPlayer player )` | A player leaves, before their sleeper and inventory are saved |
| `string OnPlayerChat( RustPlayer player, string message )` | A player writes in the public chat (not commands or whispers). `null`: the line goes out as it is; `""`: it is blocked; another text goes out instead. Each plugin gets the text the previous one returned |

#### Combat, death and respawn

| Hook | When |
| --- | --- |
| `bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )` | A player is about to take damage. `false`: no damage. `true`: damage even with `rl_pvp 0`. `info.Attacker` is the GameObject that hit (null for the environment), `info.Amount`, `info.Weapon`, `info.Bone` |
| `void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )` | A player died. Their inventory is still full. `info` says who killed them, with what and where (`info.Position`) |
| `bool? CanDropDeathBag( RustPlayer player )` | `false`: no bag on death, the inventory is lost |
| `Vector3? OnPlayerRespawn( RustPlayer player )` | A player respawns. Return a position to replace the sleeping bag or the beach |
| `void OnPlayerRespawned( RustPlayer player )` | A player respawned, with the starting Rock, Bandage and Torch |

#### Building, doors and placed objects

| Hook | When |
| --- | --- |
| `bool? CanBuild( RustPlayer player, ItemDefinition item, Vector3 position )` | A player is about to place an object or a building piece, before it leaves their inventory. `item.DisplayTitle` is its name (a custom item's too). `false`: refused (tell them why with `Reply`) |
| `void OnBuilt( RustPlayer player, GameObject placed )` | A player placed an object or a piece. `PlacedItem( placed )` tells what it is, `OwnerOf( placed )` whose |
| `bool? CanDamageBuilding( GameObject target, RustLegacy.DamageInfo info )` | A building piece or a placed object is about to take damage (bullets, melee, explosives). `false`: no damage |
| `bool? CanUseDoor( RustPlayer player, GameObject door )` | A player opens or closes a placed door. `true`: they may, even locked (clan or friends' doors); `false`: they may not; `null`: owner, code and lock decide |
| `void OnDeployableUse( RustPlayer player, GameObject deployable )` | A player picked the action of a custom placed object (`UseLabel`, see **Custom items**) |
| `void OnBotUse( RustPlayer player, HostileBot bot )` | A player picked the action of a human NPC (`UseLabel`, see **Human NPCs**) |

#### Gathering and crafting

| Hook | When |
| --- | --- |
| `int? OnGather( RustPlayer player, ItemDefinition item, int amount )` | A player gathers from ore, a wood pile, a tree or a carcass. Return a number to replace `amount`, what the player gets (0: nothing); the ore, tree or carcass loses the same as without it. Each plugin gets the number the previous one returned |
| `bool? CanCraft( RustPlayer player, ItemDefinition item, int amount )` | A player starts a craft, before the resources are taken. `false`: refused |

#### Items

| Hook | When |
| --- | --- |
| `void OnItemAdded( RustPlayer player, ItemDefinition item, int amount )` | Items entered a player's inventory: picked up, taken from a box or a body, crafted, given, or the respawn kit. Not gathering (`OnGather`), not a move within the inventory, not the inventory found again when connecting |
| `bool? CanUseItem( RustPlayer player, ItemDefinition item )` | A player is about to eat, heal (themself or the player in front), study a blueprint or draw blood. `false`: nothing happens and nothing is used up |
| `void OnItemUsed( RustPlayer player, ItemDefinition item )` | After its effect: where a custom item gets an effect of its own. `IsItem( item, "id" )` tells which |

#### World

| Hook | When |
| --- | --- |
| `bool? CanSpawnAnimal( string kind, string species, Vector3 position )` | A zombie, mutant or animal is about to appear. `kind`: `zombie`, `mutant` or `animal`; `species`: "Wolf", "Fast Zombie"... `false`: it does not appear, its spawn point tries again later |
| `void OnAirdrop( SupplyCrate crate )` | A plane dropped a crate (it is still falling). `crate.WorldPosition` follows it; `crate.IsValid` turns false when it is gone |
| `void OnLootSpawned( string table, Vector3 position, List<LootDrop> drops )` | A loot table was rolled, before its box is filled: world crates, airdrops, animals' and mobs' bags, bots' stashes. Change `drops` (each a `LootDrop` with `Item` and `Amount`): remove, add, change. See **Recipes, loot and weather** |
| `bool? CanChangeWeather( string next )` | The weather is about to change to `"clear"`, `"rain"` or `"storm"`: a shower drawn by the game, the admin menu, `rl_rain`. `false`: it does not. A plugin's `SetWeather` always goes through |

#### Vehicles

See **Vehicles** below.

| Hook | When |
| --- | --- |
| `bool? CanEnterVehicle( RustPlayer player, Vehicle vehicle )` | A player is about to take a seat: the first free place of the car ("Enter": the wheel first, then the passenger places in order), or another place of the car they sit in (belt keys). `player.Seat` already holds the place they take (0: the wheel), so a plugin can let people ride and keep the wheel. `false`: refused, they keep their place and get "You cannot drive this" (the wheel) or "You cannot sit here" |
| `void OnVehicleEnter( RustPlayer player, Vehicle vehicle )` | A player sat down, or moved to another place of the car: `player.Seat` is 0 at the wheel, 1 and up in a passenger place (`player.IsDriving` at the wheel) |
| `bool? CanExitVehicle( RustPlayer player, Vehicle vehicle )` | A seated player pressed the use key to get out. `false`: they stay, with "You cannot get out here" (a helicopter in the air). Death, a teleport, a disconnect, the vehicle removed or blown up always let them out |
| `void OnVehicleExit( RustPlayer player, Vehicle vehicle )` | A player left their seat, driver or passenger: the use key, death, a teleport, the vehicle removed or blown up |
| `bool? CanDamageVehicle( Vehicle vehicle, RustLegacy.DamageInfo info )` | A car is about to lose health: bullets, blows, explosions, and crashes (`info.Type` Generic, `info.Attacker` the driver who rammed). `false`: no damage. It comes before the server's PvP rule: shots at a driver hit the car (unless they come through a broken window: each of the Catamount's four windows has 60 health of its own, a hit on a window takes half from the car, and once a window is broken its riders take the shots that come through it; each of its four lamps breaks on one hit, which the car takes in full, and a broken headlamp no longer lights; an explosion breaks every window and lamp; a repair mends the windows and the lamps), even with `rl_pvp 0`, so on a PvP-off server this is where a plugin protects other people's cars |
| `void OnVehicleDestroyed( Vehicle vehicle, RustLegacy.DamageInfo info )` | A car blew up: its driver is already out, the wreck takes its place. `info.Attacker` destroyed it |

A few of them at work:

```csharp
// VIPs gather twice as much
public override int? OnGather( RustPlayer player, ItemDefinition item, int amount ) =>
	HasPermission( player.SteamId, "gather.double" ) ? amount * 2 : null;

// a word filter
public override string OnPlayerChat( RustPlayer player, string message ) => message.Replace( "noob", "n***" );

// clan members open each other's doors (SameClan: your own method, over your plugin's data)
public override bool? CanUseDoor( RustPlayer player, GameObject door ) =>
	SameClan( player.SteamId, OwnerOf( door ) ) ? true : null;

// no building within 100 m of the map's centre
public override bool? CanBuild( RustPlayer player, ItemDefinition item, Vector3 position )
{
	if ( Meters( position, Vector3.Zero ) > 100 ) return null;
	Reply( player, "No building here." );
	return false;
}
```

### Helpers

| Helper | Does |
| --- | --- |
| `AddCommand( "name", cmd => ..., "help", adminOnly, "args" )` | Chat command `/name`. `cmd.Player` typed it, `cmd.Args` holds the words after it, `cmd.Arg( 0 )` the first one in lower case ("" if missing). It shows in `/help` and in the chat's suggestions while typing, with `args` (for example `"join \| leave"`) |
| `After( seconds, () => ... )`, `Every( seconds, () => ... )` | Run code later, once or repeatedly |
| `Reply( player, text )`, `Broadcast( text )` | Chat line for one player, or everyone, starting with `[Name]`. Rich text: see below |
| `Puts( text )` | Line in the server console |
| `Players`, `FindPlayer( nameOrSteamId )` | Connected players |
| `Give( player, "M4", 1 )`, `GiveKit( player, "kevlar" )` | Items by their name in the admin menu; kits of the admin menu (`starter`, `kevlar`, `builder`, `raider`, `mining`, `research`, `medical`, `resources`). `Give` returns how many did not fit in the inventory (0: all given), so a shop can pay the rest back |
| `CountItem( player, "Wood" )`, `TakeItem( player, "Wood", 500 )` | How many of an item a player carries; take some away (`false`, and nothing taken, if they have fewer) |
| `Notify( player, text, icon, seconds )` | A notice in the middle of the screen, like the game's own ("Door is now locked"). `icon`: a character or a [FontAwesome 4](https://fontawesome.com/v4/cheatsheet/) glyph (`"\uf155"` the dollar); `""` picks one from the text |
| `SaveInventory( player )`, `RestoreInventory( player, saved )` | Copy an inventory and put it back. The copy can go in your data file |
| `ClearInventory( steamId )`, `ResetBlueprints( steamId )` | Empty a player's inventory (crafts under way are lost), or take them back to the blueprints everyone knows. Online or offline: when they are away, their save and their sleeper are changed. `false` if that SteamID never played on this world. With `PlacedBy` and `Demolish`, a fresh start for one player (see below) |
| `Respawn( player )` | Respawn a dead player now, without a sleeping bag |
| `IsAdmin( player )` | The host of a lobby, or an admin of the dedicated server (`admin` claim in `users.json`, or made admin from Admin > Players). Commands with `adminOnly` use it. The server owner can also reserve a whole plugin for admins (`rl_plugins_admin_only`, section 1) |
| `SetButton( player, "id", "label", "/command", key )`, `RemoveButton( player, "id" )` | A button in the player's inventory screen that runs a chat command. `key` 1 to 4 also binds it to **Server plugin key N** (0: no key). Same `id` again: the button is updated (its label can show a state, "Fly: ON") |
| `ShowMenu( player, menu )`, `CloseMenu( player )` | A window with buttons, see below |
| `SetFly( player, on )` | Fly like an admin (it stops at death). `player.IsFlying` tells the state |
| `SetFrozen( player, on )` | Freeze a player: they cannot walk or jump, they can still look, shoot and talk (jail, AFK check, an admin's freeze). `player.IsFrozen` tells the state. Released when the plugins restart |
| `SetChatTag( player, "[VIP]", "#ffcc00", "star", "Supporter" )` | A tag before the player's name in the public chat, for everyone (a group, a clan), with an optional icon before it: the name of a [Material icon](https://fonts.google.com/icons) (`"star"`, `"verified"`, `"gavel"`), in the tag's color, or an image address (see **Images**). Admins already have a shield; an icon replaces it. The last value is the icon's tooltip, the tag by default; give one to a tag that is just an icon: `SetChatTag( player, "", "#ffcc00", "star", "VIP" )`. `""` for both removes it. Removed when the plugins restart: set it again in `OnLoaded` and `OnPlayerConnected` |
| `SetHudText( player, "id", text, corner, image )`, `RemoveHudText( player, "id" )` | Rich text on the player's HUD, in a corner: `topleft`, `top`, `topright` (default) or `right`, with an optional image above it (see **Images**). Same `id` again: replaced. Update it from a timer (`Every`) to show a score or a distance |
| `SetHudBar( player, "id", text, fraction, "#ccff00", corner )` | Like `SetHudText`, with a progress bar under the text: `fraction` from 0 to 1 (a capture, a countdown, a gauge). `RemoveHudText` removes it |
| `SetMarker( player, "id", position, label )`, `RemoveMarker( player, "id" )` | A marker on a point of the world: its label and ground distance float over the point (at the screen's edge when it is out of view), with a flag on the map (G). Same `id` again: moved |
| `Meters( a, b )`, `Compass( from, to )`, `MapCell( position )` | Ground distance in meters; direction on the game's map ("north-east"); map square ("F7") |
| `RegisterPermission( "kits.vip" )` | Declare a permission of your plugin (listed by `rl_perm list`) |
| `HasPermission( steamId, "kits.vip" )` | May this player use it? Admins may use everything |
| `InGroup( steamId, "vip" )`, `GroupsOf( steamId )`, `AllGroups` | Groups of a player, all groups |
| `CreateGroup( "vip", parent )`, `AddToGroup( steamId, "vip" )`, `RemoveFromGroup( ... )` | Manage groups (saved at once) |
| `GrantPermission( groupOrSteamId, perm )`, `RevokePermission( ... )` | Manage permissions |
| `PlayerCount`, `MaxPlayers` | Players connected and slots of the server |
| `LoadConfig<T>()` | Settings from `plugins/config/<Name>.json`, written with `T`'s defaults the first time |
| `SaveConfig( config )` | Write the settings back (an admin changed them in game) |
| `LoadData<T>()`, `SaveData( data )` | Your data in `plugins/data/<Name>.json`, kept across restarts: scores, positions, each player's settings (Airdrop keeps what every player chose to see). `T` is a class of your file with properties `{ get; set; }`; lists and dictionaries work |
| `Scene`, `Name` | The server's scene, and the plugin's name |

Building pieces and placed objects (boxes, doors, fires, beds, custom objects) are `GameObject`s; these helpers read and
change them without knowing the game's classes:

| Helper | Does |
| --- | --- |
| `Aimed( player, meters )` | What the player looks at, within `meters` (4 by default): a placed object, a building piece, a player or an animal; null if nothing |
| `OwnerOf( placed )` | SteamID of who placed an object, or of who started a building for one of its pieces; `""` otherwise |
| `PlacedItem( placed )` | The item a placed object or piece is made of (`.DisplayTitle`, `.Title`), a custom item's too; null otherwise |
| `IsItem( placed, "id" )` | Is this placed object or piece your custom item `id`? |
| `PlacedBy( steamId )` | Every object a player placed and every piece of their buildings |
| `Demolish( placed )` | Destroy an object (its contents fall in a bag) or a piece (and what rested on it). Nothing is given back: `Give( player, PlacedItem( placed ).DisplayTitle )` first to refund it |

```csharp
// /owner: an admin looks at a wall and learns whose it is
void OnOwner( ChatCommand cmd )
{
	var target = Aimed( cmd.Player, 10f );
	var owner = target != null ? OwnerOf( target ) : "";
	Reply( cmd.Player, owner == "" ? "Nobody's." : $"{PlacedItem( target )?.DisplayTitle} of {owner}" );
}
```

```csharp
// a fresh start for one player, online or offline: after so many hours played, or a whole clan at once
void WipePlayer( string steamId )
{
	foreach ( var placed in PlacedBy( steamId ).ToList() ) Demolish( placed );   // box contents fall in bags
	ClearInventory( steamId );
	ResetBlueprints( steamId );
}
```

### Rich text

`Reply`, `Broadcast` and menu texts accept the rich text tags Oxide authors know from Unity: `<b>bold</b>`,
`<i>italic</i>`, `<u>underline</u>`, `<s>strike</s>`, `<color=#ff8800>colour</color>` (or a colour name:
`<color=orange>`), `<size=20>size</size>` (8 to 40). Any other tag is shown as typed, so a player's name cannot inject
anything. `[Name]` is added in front of every line in the plugin's colour.

### Buttons, keys and menus

Players never run plugin code: a button, a key or a menu entry runs one of the plugin's chat commands, with the same
rights as typing it. So a plugin only has to write its commands, then point buttons at them.

```csharp
public override void OnPlayerConnected( RustPlayer player )
{
	SetButton( player, "shop", "Shop", "/shop", 4 );   // inventory screen + Server plugin key 4
}

void OnShop( ChatCommand cmd )
{
	var menu = new PluginMenu { Title = "Shop", Text = "Pick a <b>kit</b>." };
	menu.Buttons.Add( new PluginMenuButton { Label = "Starter", Command = "/shop starter", Item = "Stone Hatchet", Group = "Kits" } );
	menu.Buttons.Add( new PluginMenuButton { Label = "Kevlar", Command = "/shop kevlar", Item = "Kevlar Vest", Group = "Kits" } );
	ShowMenu( cmd.Player, menu );
}
```

| `PluginMenu` | |
| --- | --- |
| `Title`, `Text`, `Image` | Window title; text under it (rich text); a banner image above the text |
| `Tabs` | `PluginMenuButton`s in a row of tabs under the title, the `Selected` one lit. A tab runs its command like a button: answer it with the window of that tab |
| `Buttons` | `PluginMenuButton`s, small buttons side by side (see below) |
| `Grid` | The buttons become tiles, a big icon above the label and the note: a shop |
| `Search` | A search box that filters the buttons by label or group (long lists) |
| `Input` | A text field with this placeholder (`"Amount"`). What the player types replaces `{input}` in the command of the button they click: `"/pay 7656... {input}"`. Only letters, digits, spaces and `. _ -` go through, and a button with `{input}` does nothing while the field is empty. Check it in your command like anything a player types |
| `Footer` | A line at the bottom of the window (rich text): a balance, a hint |
| `KeepOpen` | The window stays open after a click (Give uses it to give several items). Send the menu again to refresh it |

| `PluginMenuButton` | |
| --- | --- |
| `Label`, `Command` | Text (rich text) and the chat command a click runs |
| `Item` or `Image` | Icon: an item's (`"M4"`), or an image address (see **Images**) |
| `Group` | Heading: consecutive buttons with the same group sit under it |
| `Description` | A smaller second line under the label; the button then takes the whole row |
| `Note` | Text on the right (in tiles: under the label), in the plugin colour: a price, a delay |
| `Tooltip` | Shown when the mouse is over it |
| `Disabled` | Greyed out, a click does nothing: too expensive, locked. Its tooltip can say why |
| `Color` | A coloured edge on the left (`"#ffd700"`): a rarity, a rank, a danger |
| `Selected` | Highlighted: the current choice |

[Economy.cs](https://rustlegacy.io/plugins/Economy.cs) uses all of them: tabs, a grid with prices and greyed tiles, a
search, a sell list with descriptions and coloured edges, an amount field, a footer, notices and a HUD bar.

Buttons, menus, HUD texts and markers are removed when the plugins restart: set them again in `OnLoaded` (for the players already there)
and `OnPlayerConnected`.

### Images

Menus (`Image` of a menu or a button), HUD texts (`image`) and chat tags (`SetChatTag`'s icon) can show a picture from the web: an `https://` address on
one of these image hosts, which every player's game accepts: `i.imgur.com`, `cdn.discordapp.com`,
`media.discordapp.net`, `raw.githubusercontent.com`, `avatars.githubusercontent.com`,
`user-images.githubusercontent.com` and `rustlegacy.io`. Any other address is ignored. The list is fixed in the game:
connections go through Steam's relay so a server never learns its players' IP addresses, and an image on the server
owner's own website would give them away. Upload a logo to Imgur or a Discord channel and copy the image's address.

### Custom items

A plugin can make new items out of the game's own with `DefineItem`, in `OnLoaded`:

```csharp
var m4 = ItemDatabase.Find( "M4" );
var golden = new PluginItem { Id = "legendary_golden_m4", Base = "M4", Title = "Golden M4", Description = "Hits harder." };
golden.Stats["Damage"] = m4.Damage * 1.25f;
DefineItem( golden );
Give( player, "Golden M4" );
```

| `PluginItem` | |
| --- | --- |
| `Id` | Unique and stable: it is what the world save keeps. Prefix it with your plugin's name |
| `Base` | The game item it is made from. It keeps that item's model, sounds and rules: ammo, crafting, durability, building |
| `Title`, `Description` | What players see: in the inventory, the admin menu and the messages ("Your AK-47 broke!", "1 x AK-47") |
| `Icon` | An image address (see **Images**; the thumbnail of a package on sbox.game works too) or another item's name to borrow its icon; empty: the base's |
| `Tint` | Its color, `"#rrggbb"`: on its icon, as a frame around it in the inventory, on its name, and on its model in hand. Give every custom item one, so players can tell it from its base at a glance |
| `PaintModel` | `true`: its model in hand is painted all in `Tint` (a golden gun) instead of only tinted, since a tint barely shows on a dark weapon |
| `Texture` | A skin: an image address (see **Images**) that replaces its model's texture in first person. Several addresses separated by spaces make an animated skin. See **Skins** below. Wins over `PaintModel` |
| `WorldTexture` | The same for the model the other players see in its hand, which has its own texture. Empty: the others see the base's |
| `TextureFps` | Frames per second of an animated skin, 8 by default |
| `Stats` | Values changed, by name: `Damage`, `DamageMin`, `Spread`, `FireRate`, `ClipSize`, `MaxStack`, `ReloadTime`, `Range`, `MaxUses`, `MaxHealth`... any number of the item's definition (weapons: see **Weapon numbers** below) |
| `Model` | Objects you place only: its model once placed, a model package of the s&box cloud (see **Models and sounds from the s&box cloud**) or a model path of the game; empty: the base's. Not for doors and window bars, whose frame fits the base's model. Its collision is the model's bounding box. While placing, the ghost and the room checks are the base's: pick a base about the model's size |
| `UseLabel` | Objects you place only: an action in the use menu (E), `"Open shop"`. Choosing it calls `OnDeployableUse` |
| `Light`, `LightRadius` | Objects you place only: once placed it lights the place around it, `"#ffb347"` (a lantern), within `LightRadius` meters (6 by default, 1 to 30). Every player sees it, also after the world is loaded again |
| `Zoom` | Right click zooms to that field of view in degrees, whatever the base (binoculars from a flare: `Zoom = 15`; the right click then zooms instead of throwing the flare). The item hides while zoomed in |
| `ViewModel`, `WorldModel`, `Sequences`, `Sight`, `Muzzle`, `ViewOffset`, `ViewAngles`, `Sounds` | A weapon or tool with its own model: see **Your own weapon model** below |

`Give( player, "Golden M4" )` gives it by its title or its id, and `IsItem( stack, "legendary_golden_m4" )` tells if a
stack is one. A custom item never stacks with its base, but it counts as its base wherever the game counts items: a
custom ammo is fired like the plain ammo, a custom wood burns and builds like wood. If its plugin is removed, the item
stays where it is as its base, and comes back when the plugin does.

**New objects and building pieces.** A custom item made from something you place stays itself once placed, and in the
world save: its tint shows on it, its `Stats` apply (a `MaxHealth` of 5000 makes a sturdier wall), `PlacedItem` and
`IsItem` recognise it. A placed object can also get its own `Model` and an action (`UseLabel`), which makes a new
object out of a box, a stash or a furnace: it keeps its base's rules (storage, fuel, health, protection against
raids), and your plugin adds the behaviour:

```csharp
DefineItem( new PluginItem { Id = "shop_terminal", Base = "Wood Storage Box", Title = "Shop", Tint = "#ffcc00",
	Model = "facepunch.present_box", UseLabel = "Open shop" } );

public override void OnDeployableUse( RustPlayer player, GameObject deployable )
{
	if ( IsItem( deployable, "shop_terminal" ) ) ShowMenu( player, ShopMenu() );
}
```

Building pieces (walls, foundations...) keep the base's shape, since the building grid fits it: a custom piece changes
its tint, its name and its values, not its model. Plugins cannot add a new weapon behaviour.

**Armor numbers and looks.** `Stats` also takes armor numbers, one per damage type: `Protection.Bullet`, `Protection.Melee`,
`Protection.Explosion`, `Protection.Radiation`, `Protection.Cold`, `Protection.Generic`. Worn, a custom armor wears its
`Tint`: tinted, or painted all over with `PaintModel`, or a skin with `Texture`, on the piece the others see on the body
and on the corpse; the skin of the body and the other pieces keep theirs. The textures to paint over are in
[skins](https://github.com/rustlegacyio/rustlegacy-plugins/tree/main/skins#worn-armor).

```csharp
var vest = new PluginItem { Id = "myplugin_golden_vest", Base = "Kevlar Vest", Title = "Golden Vest", Tint = "#ffc83c", PaintModel = true };
vest.Stats["Protection.Bullet"] = 45;
DefineItem( vest );
```

**Weapon numbers.** The `Stats` a gun reads, the base's value kept for any left out. Distances are in inches, the game's
unit: 39.37 per meter.

| `Stats` | |
| --- | --- |
| `Damage`, `DamageMin` | Damage of a hit, drawn between the two |
| `Range` | How far its bullets fly, in inches (the M4: 140 m, `140 * 39.37f`) |
| `ProjectileSpeed` | Bullet speed in inches per second (the M4: 300 m/s); `ProjectileDrop` makes them dip, in degrees per second (arrows) |
| `FireRate` | Seconds between two shots (the M4: 0.125); `Automatic` 1 or 0 |
| `ClipSize` | Rounds in the magazine |
| `ReloadTime` | Seconds to reload: the hotbar slot fills meanwhile |
| `DeployTime` | Seconds after taking it in hand before it can fire or aim (switching weapons): the hotbar slot fills meanwhile |
| `RecoilPitchMin`, `RecoilPitchMax`, `RecoilYawMin`, `RecoilYawMax` | Kick of a shot, in degrees, drawn between min and max; `AimRecoilSubtract`, `CrouchRecoilSubtract` take a share off while aiming or crouching |
| `Spread`, `Pellets` | Shotgun pellets and their spread in degrees |
| `LosesCondition` | 1: it wears with use, 0: never (any item: weapons, tools, armor) |
| `WearRate` | How fast it wears, times the game's wear: 0.5 lasts twice as long, 2 half as long |
| `Repairable` | 1: the repair bench fixes it, 0: it can't be repaired |

**Your own weapon model.** A weapon keeps its base's rules (ammo, damage, fire rate, recoil: change them with `Stats`), but
it can show any model in hand, with its own animations, arms and sounds:

| `PluginItem` | |
| --- | --- |
| `ViewModel` | The model in first person, arms included: a model package of the s&box cloud (pinned like any package), a model path of the game or of a Workshop addon, or a `mount://` path. Nothing shows in hand until it is loaded |
| `WorldModel` | The model the others see in its hand |
| `Sequences` | Its animations by role, `deploy`, `idle`, `fire`, `reload`, and `aim` / `aimfire` played while aiming (right click) → the model's own animation names. `deploy` and `reload` are played to last the weapon's `DeployTime` and `ReloadTime` (give them the animations' own lengths to keep their speed: 2.07 s and 5.8 s on the AK-47). A role left out moves the model the game's own way |
| `ViewOffset`, `ViewAngles` | Where the model sits in front of the eye when not aiming, `"x,y,z"` in inches (forward, left, up) and `"pitch,yaw,roll"`. Running turns it down and inward on its own |
| `WorldOffset`, `WorldAngles`, `WorldScale` | The held model on the hand the others see: offset, turn and scale. A model of another game is often bigger and lies along another axis than Legacy's (Rust's AK-47: `WorldOffset = "-0.9,3,0"`, `WorldAngles = "0,100,-90"`, `WorldScale = 0.42f`). On the hand, Legacy's guns point along +y with their top towards -x, the pistol grip at the hand: `"0,90,-90"` turns a model whose barrel is +x and top +z (most Source models) that way, then the offset (x: down, y: forward, in inches) puts its grip in the right hand and its handguard on the left, and the middle angle tilts the barrel up |
| `Sight` | `"bone x,y,z"`: where the eye goes when aiming, a point in the model's own coordinates (as it is modeled, the weapon along +x), behind the rear sight on the line to the front sight; the point then follows that bone's animation. Aiming brings it on the eye, centered and straight |
| `Muzzle` | `"bone x,y,z"` the same way: where the shots leave (flash, tracers); without it they leave a little below the eye |
| `Sounds` | By role, `fire`, `reload`, `deploy`, `dryfire` → a sound package (a `.sound` or a bare sound file), a `.sound` path or a sound of the game |

```csharp
// Rust's AK-47 from Facepunch's models on sbox.game, the M4's ammo, harder damage and recoil (plugins/AK47.cs has it all)
var m4 = ItemDatabase.Find( "M4" );
var ak = new PluginItem { Id = "myplugin_ak47", Base = "M4", Title = "AK-47",
	Icon = "https://cdn.sbox.game/org/rust/w_ak47/thumb/5778661eda70940b277d1b98e50415b9dce6f8a78d3aa911abf51c802e160717-rgba.png",
	ViewModel = "rust.v_ak47", ViewOffset = "-6,-7,-149", ViewAngles = "0,3,0", Sight = "AK47_ROOT_Bone 8,-3.07,145.5",
	Muzzle = "AK47_ROOT_Bone 72,-3.07,139.9", WorldModel = "rust.w_ak47", WorldOffset = "-0.9,3,0", WorldAngles = "0,100,-90", WorldScale = 0.42f };
ak.Sequences["deploy"] = "v_ak47u@deploy";
ak.Sequences["idle"] = "v_ak47u@idle";
ak.Sequences["fire"] = "v_ak47u@fire_1";
ak.Sequences["reload"] = "v_ak47u@reload";
ak.Sequences["aim"] = "v_ak47u@idle_ADS";
ak.Sequences["aimfire"] = "v_ak47u@fire_ADS";
ak.Sounds["fire"] = "rust.extragunshota";
ak.Sounds["reload"] = "drakefruit.rifle_reload";
ak.Stats["Damage"] = m4.Damage * 1.2f;
ak.Stats["RecoilPitchMax"] = m4.RecoilPitchMax * 1.6f;
ak.Stats["Range"] = 160 * 39.37f;
ak.Stats["ProjectileSpeed"] = 375 * 39.37f;
ak.Stats["FireRate"] = 60f / 450;
ak.Stats["ClipSize"] = 30;
ak.Stats["ReloadTime"] = 4.4f;
ak.Stats["WearRate"] = 0.5f;
ak.Stats["DeployTime"] = 1f;
DefineItem( ak );
```

To place a model from another game, set `ViewOffset` to minus the point of the model where the eye should be, then move
it until the weapon rests at the right of the screen: Rust's view models are made for an eye about 140 inches above
their origin, Legacy's for an eye at their origin. For `Sight`, take the bone that carries the weapon
(`Model.Load( path ).Bones` in the s&box console) and read the sights' height in the model: `Model.Load( path ).GetVertices()`
gives its points (on the AK-47, the front sight's tip is at x 69, y -3.07, z 145.5: the eye goes on that height, 61 inches
behind it, at 8,-3.07,145.5). Its
animation names are in `Model.Load( path ).AnimationNames`. What stays the base's: the body's pose in third person, the bullets and their
damage, unless `Stats` changes them (**Weapon numbers** above).
What a model of another game can't do here: wear the game's arms (it shows its own), take the base's mods (silencer,
sights), shrink with the view model's field of view, or stay out of walls. Custom items show in the admin menu's items,
under their own name and color.

**Skins.** A weapon or a tool in hand can wear your own picture. Each model wraps its texture by a fixed layout, so a
skin is a repaint of the base's texture, not any picture: the
[skins folder](https://github.com/rustlegacyio/rustlegacy-plugins/tree/main/skins) has the texture of every item you can
hold, two per item, first person (`Texture`) and the model the others see (`WorldTexture`).

1. Download the two textures of your base item and paint over them, keeping their size and where things are.
2. Upload both to Imgur or GitHub (see **Images**). Avoid Discord for skins: its image links expire.
3. Put the addresses in your item:

```csharp
DefineItem( new PluginItem { Id = "myplugin_neon_m4", Base = "M4", Title = "Neon M4", Tint = "#ff40ff",
	Texture = "https://i.imgur.com/AbCd123.png", WorldTexture = "https://i.imgur.com/EfGh456.png" } );
```

An **animated skin** lists its frames, in order, separated by spaces, and `TextureFps` sets its speed. It plays in a
loop, the same on every model. A frame can come back in the list: it is downloaded once.

A GIF does not work as a skin by itself (it stays on its first frame on a weapon): split it into frames first
(ezgif.com's *Split* tool does it), keep 16 at most, and upload them as PNG or JPG. A long GIF does not fit in 16
frames: keep a short stretch of it and play it back and forth, there is no jump at the loop. A pattern that has no
shape of its own (liquid, fire, lightning, a galaxy) looks good without following the model's layout, and the same
frames then fit both models. This liquid metal M4 is 9 frames out of the first 1.3 seconds of a GIF, 512 × 512, played
1 → 9 → 2:

```csharp
var dir = "https://raw.githubusercontent.com/rustlegacyio/rustlegacy-plugins/main/skins/examples/liquid_metal/";
var frames = "";
foreach ( var n in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 8, 7, 6, 5, 4, 3, 2 } ) frames += dir + "0" + n + ".jpg ";
DefineItem( new PluginItem { Id = "myplugin_liquid_m4", Base = "M4", Title = "Liquid Metal M4", Tint = "#c8ccd4",
	Texture = frames, WorldTexture = frames, TextureFps = 6 } );
```

Limits, checked by every player's game: one image is 4096 pixels on a side and 8 megapixels at most (the biggest
template, the Bolt Action Rifle's, is 4096 × 2048). An animation has 16 frames at most and 4
megapixels in all (16 frames of 512 × 512, or 4 of 1024 × 1024), since every player keeps all of them in memory: a frame
smaller than the template works, it is only less sharp. Players download the images the first time they see the item
and see the plain item until then. If an image fails to load or breaks a limit, the item keeps its base's look and the
game's console says why (on your own game: test with **3. Test on your own computer**). The skin covers the weapon
itself: the arms, the hands, and small separate parts (a flare's cap, a pipe shotgun's shell, an M4's magazine) keep their texture.

### Custom mobs

`DefineMob` makes a mob out of a game species, and `SpawnMob` places it (or a game species: `SpawnMob( "Wolf", at )`):

```csharp
var alpha = new PluginMob { Name = "Alpha Wolf", Base = "Wolf", Health = 500, Damage = 35, Scale = 1.5f, Aggressive = "yes", Tint = "#5a5a5a" };
alpha.Loot.Add( new PluginMobLoot { Item = "Leather", Min = 15, Max = 20 } );
DefineMob( alpha );
var animal = SpawnMob( "Alpha Wolf", position );
```

| `PluginMob` | |
| --- | --- |
| `Name`, `Base` | Its name, and the game species it is made from: Chicken, Rabbit, Boar, Stag, Wolf, Bear, Mutant Wolf, Mutant Bear, Zombie, Fast Zombie, Slow Zombie |
| `Health`, `Damage` | 0: the base's |
| `Speed`, `Scale` | Multipliers, 1 = the base's |
| `Aggressive` | `"yes"` hunts players, `"no"` flees, empty: as its base |
| `Tint` | A colour on its skin, `"#rrggbb"` |
| `Loot` | What butchering it gives (`PluginMobLoot`: `Item`, `Min`, `Max`); empty: the base's |

It keeps its base's model and animations: the models of the s&box cloud have none of the Legacy animations, so a mob
cannot use one. Custom mobs are removed when the plugins restart (spawn them again in `OnLoaded` if you want them to
stay); game species spawned with `SpawnMob` stay like any animal.

### Human NPCs

`DefineBot` describes a human NPC, in `OnLoaded`; `SpawnBot` places one, `RemoveBot` takes it away:

```csharp
DefineBot( new PluginBot
{
	Name = "Gate Guard", Behavior = "guard", Health = 300,
	Kit = new() { ["Kevlar Helmet"] = 1, ["Kevlar Vest"] = 1, ["M4"] = 1, ["556 Ammo"] = 120 },
} );
var guard = SpawnBot( "Gate Guard", position, yaw: 90f );
```

| `PluginBot` | |
| --- | --- |
| `Name` | Shown above its head, on its bag ("Gate Guard's bag") and in death messages |
| `Base` | Its body: `"Survivor"` (empty too), `"Soldier"` or `"Pilot"` (below). Any other value: the NPC is not defined |
| `Kit` | Item (admin menu name or custom item id) → amount. It wears the best armor of each slot and holds the best gun it has ammo for; nothing else is added |
| `Health` | 0: 100; otherwise 1 to 10000. It heals back to it out of combat |
| `Behavior` | `"roam"` (empty too), `"guard"` or `"passive"` (below). Any other value: the NPC is not defined |
| `UseLabel` | The action in the use menu (E) when a player looks at it (`"Trade"`); choosing it calls `OnBotUse( player, bot )` (within reach, while it lives). Empty: none |
| `Invulnerable` | Loses no health. A guard or a roamer still fights back when hit; a passive one does not react |
| `HoldFire` | Fights without ever firing: it aims, strafes and takes cover like the others. It still needs a gun in its kit (no ammo needed: its clip stays full, so it never flees for lack of ammo) |

| Helper | |
| --- | --- |
| `SpawnBot( name, position, yaw )` | Places the NPC on the ground below `position`, facing `yaw`, with its kit only (a gun's clip is full). Its home is that spot. Null, and a warning, for an unknown name |
| `RemoveBot( bot )` | Removes it without a bag or a body |

![A Soldier and a Pilot](https://raw.githubusercontent.com/rustlegacyio/rustlegacy-plugins/main/.github/assets/npc_bodies.jpg)

`"Soldier"` and `"Pilot"` are the soldier of the December 2013 alpha, in its desert camo or in the pilot's black. They
have their own animations (aim, fire and reload with the gun they hold) and fall as a ragdoll. Armor in their kit
protects them but is not drawn on them. A Survivor wears its armor like a player.

| `Behavior` | What it does |
| --- | --- |
| `"roam"` | Wanders and fights any player it sees, and goes to check gunshots, like a survivor |
| `"guard"` | Stands on its home spot, facing its `yaw`. Fights a player who comes within 30 m of that spot, or who hits it; follows a fight 30 m from home at most, then walks back to its post |
| `"passive"` | Stands on its home spot like a guard and only fights back against whoever hits it; follows a fight 30 m from home at most, then walks back. Without a gun, it runs away |

NPCs of the same plugin back each other up: when a player hurts one, every guard or passive NPC of that plugin within
30 m of it fights that player as if hit too (an invulnerable passive one, like a trader, stays out of it). A guard or
a roamer without a gun runs from the players it would fight.

Survivors, wolves and bears leave NPCs alone, and NPCs never start a fight with them; either side fights back when hit.
NPCs do not talk: no taunts or whispers.

Killed, it drops its bag and body like a player. NPCs are not saved and are removed when the plugins restart: spawn
them again in `OnLoaded`. `rl_bot_clear` and the admin's removal of all hostile bots remove them too; they come back
when the plugins restart (the Outpost's also with `/outpost set`). They fight like the game's survivors. A custom weapon in an NPC's hands looks and shoots like
its base item (the NPC reads the base item's id).

### Vehicles

`DefineVehicle` makes a vehicle out of the game's Catamount (or another plugin's vehicle), in `OnLoaded`; `SpawnVehicle`
places one. Every vehicle a plugin defines is also parked along the road like the game's road cars: 3 by default (none in
Vanilla), the host sets how many in game settings > Vehicles (`rl_plugin_vehicles`). `WorldVehicles` changes how:

```csharp
DefineVehicle( new PluginVehicle { Name = "Rally", Base = "Catamount", TopSpeed = 35f, Tint = "#8a1408" } );
var car = SpawnVehicle( "Rally", position, yaw );
```

| Helper | Does |
| --- | --- |
| `DefineVehicle( vehicle )` | Add a car to the game: the console command `vehicle.spawn Rally` places it too |
| `SpawnVehicle( name, position, yaw )` | Place a car, yours or `"Catamount"`, facing `yaw` (degrees, 0 = +X). Returns its `Vehicle`, null for an unknown name (with a warning in the console) |
| `RemoveVehicle( vehicle )` | Remove a car, any car, without a wreck. Everyone in it gets out first |
| `WorldVehicles( spawn )` | How your vehicle is kept in the world (`PluginWorldVehicle`, below) instead of the default (3 along the road, damaged, a little fuel, back after `rl_vehicle_respawn`): placed at the start, a lost one back after its delay. `Count` is only a default: the host's count in game settings > Vehicles wins, 0 included. A new call for the same `Vehicle` replaces its entry, `Count = 0` keeps none unless the host sets a count. When the plugin stops, the ones already out stay and no more come. Without an entry, none in Vanilla; with one, Vanilla does not stop them: decide with `IsVanilla`. A vehicle whose `Category` is "Boat" is only placed by its entry |
| `IsVanilla` | `true` when the server plays the Vanilla mode, `false` in Enhanced |

| `PluginVehicle` | |
| --- | --- |
| `Name`, `Base` | Its name (64 characters at most), and the car it is made from: `"Catamount"` (also when empty), or a car of a plugin that loaded before this one (plugins load in file name order). Any other base: a warning in the console and the car is not defined |
| `Model` | Its body: a model package of the s&box cloud (see **Models and sounds from the s&box cloud**) or a model path of the game; empty: the base's. Until the package is downloaded, the car shows the Catamount's body. Its collision is the model's bounding box, and the Catamount's wheels, seat and lights are moved in proportion to it. Pick a model facing +X, about the size of a car: each side of that box is kept between a quarter and four times the Catamount's. A model that does not load leaves the Catamount's body, with a warning in the console |
| `Tint` | A colour on its body, `"#rrggbb"`. The Catamount's black body is repainted all in it (its stripes go); it shows brighter than its code (the Rally's `#8a1408` is orange). Over a `Skin` it is multiplied onto the skin instead. Its lights, plate, door handles and exhausts keep their own look |
| `Paint` | A plain colour or a material per material of its body, for a cloud model shipped without textures (it shows all grey): `"part3=#5b6338;part4=materials/my_addon/body.vmat"`, each material by its file name without `.vmat`, any case. A colour keeps the material's other textures and its shine; a `.vmat` path (a material of the plugin's addon, listed in its `Resources`) replaces it, its textures laid on the model's own UVs (the Rust Minicopter addon). A name its model does not have is ignored |
| `Skin` | A skin of the game for the Catamount's body: `"rust"` or `"flames"`, any case. Empty: the base's. A name the game does not know: no skin, the black paint (not the base's skin). A cloud `Model` keeps its own look. The car still goes grey as it is damaged, and its wreck looks like every other |
| `Icon` | Its picture on its tiles in the admin menu (World tab, VEHICLES): an image address (see **Images**) or a picture among the files of the plugin's addon (`ui/my_addon/icon.png`, 64×64, listed in its `Resources`). Empty: the base's; a car made from the Catamount without one shows a `?` |
| `Health` | 0: the base's (Catamount 800) |
| `TopSpeed` | The engine's top speed setting, m/s (Catamount 28: about 88 km/h reached on the flat), 1 to 150. On its wheels a vehicle never goes past 95 % of it, downhill included (Catamount 96 km/h) |
| `Mass` | kg (Catamount 1500), 100 to 20000 |
| `Acceleration` | The engine's pull at every speed, its top speed unchanged (Catamount 3.5), 0.1 to 10. The pull grows with the square of `TopSpeed`: a vehicle much slower than the Catamount barely climbs (give it fewer `Gears`, or more pull) |
| `Gears` | 1 to 8, 0: the base's (Catamount 5). Fewer gears launch harder for the same top speed: one gear pulls three times a five-speed's first gear (the Motorbike: 1 gear, `Acceleration` 3) |
| `Boost`, `BoostFuel` | While the driver holds Shift with the throttle forward: the engine's pull times `Boost`, 1 (none) to 3 (Catamount 1.5), fading out between 85 % of `TopSpeed` and `TopSpeed`: it launches harder and tops out about 8 % faster, whatever the vehicle (Catamount 88 to 95 km/h), and the fuel burnt at full throttle times `BoostFuel`, 1 to 10 (Catamount 2). Flames and smoke come out of its `Exhausts`. 0: the base's |
| `MaxTurn`, `MinTurn` | Steering angle in degrees at low and at top speed (Catamount 15 and 10), 1 to 60 |
| `EngineSound` | A sound name of the game (Catamount `"car_engine"`) or an addon's `.sound`, its pitch following the speed; several separated by `;` (idle first, top revs last) are layers crossfaded by the speed (the Rust motorbike's); an unknown name or `"none"` is silent |
| `StartSound`, `SkidSound`, `ImpactSound` | Sounds of the game played when the driver gets in (Catamount `"car_start"`; a rotor: when its engine starts), while it slides sideways on its drive wheels (`"car_skid"`) and on a crash (`"car_impact"`, also quieter on a knock that does no damage); `"none"`: silent. Empty: the base's |
| `StopSound` | Played once as the engine stops (the driver gets out; a rotor: its engine off). Empty: none |
| `EngineLoops` | More loops while the engine runs, `"key=volume;key=volume"` (the minicopter's engine and rattle under its rotor): a rotor's grow as it spins up. Empty: none |
| `RepairItem`, `RepairAmount` | The item that repairs it (players hold E next to it), by its title (Catamount `"Metal Fragments"`), and how many of it repair it from 0 to full (Catamount 50), 1 to 10000. A game item only: a plugin's custom item (`DefineItem`) is not found. A title that is no item: it cannot be repaired |
| `Category` | Its family in the admin menu, where tiles are grouped by family (`"Bike"`, `"Helicopter"`, `"Boat"`...); empty: `"Car"` |
| `Driver`, `Exit`, `Eyes`, `CenterOfMass` | Points of the model, `new VehiclePoint( forward, left, up )` in inches: where the driver's pelvis sits, where they get out (on one side: the same point on the other side when it is blocked, then the roof, behind, in front; players walk through each other, so places may share one; never through a wall or a base's window, and nowhere checked fits: "No room to get out"), their eyes, the centre of mass. Empty: the base's, moved with a cloud body |
| `Seats` | Passenger places, up to 8: `new VehicleSeat { Position = ..., Exit = ... }`. "Enter" seats a player in the first free place (the wheel first), the number keys switch places (1 is the wheel), once a second at most. Getting in needs the car under 5 km/h (and a `"Rotor"` vehicle on the ground) and a sound leg; getting out above 15 km/h hurts like a fall (bleeding above 25, injured leg above 35, death at 80 km/h). The Catamount has 3, so a car made from it has them unless it gives its own, or `NoSeats = true` for none. A place can be `Armed = true`: its rider holds and fires their own items (number keys draw them, so they get out to change places), seen in first person from `Eyes` (default 25.7 in above `Position`), looking up to 110° left and right of the vehicle's front, 80° up and 60° down. `Exposed = true`: bullets, blows, arrows and blasts hit the rider, as on an open seat, instead of the vehicle (any other place hands them to the vehicle) |
| `Colliders` | Its collision, for a model that has none (most `rust.*` cloud vehicles): up to 16 `new VehicleCollider { Shape = "box", Center = ..., Size = ... }` or `{ Shape = "capsule", A = ..., B = ..., Radius = ... }`. A vehicle with colliders is not fitted to its model's box: give its points too. It has none of the Catamount's windows, and blows up into its own body, collided by these shapes, without loose wheels |
| `Storages` | Boxes opened from outside, up to 4: `new VehicleStorage { Name = "Trunk", Slots = 6, Open = ..., Accepts = ... }` (1 to 36 slots, `Accepts`: item titles it takes, empty for anything). A circle sits at `Open` (put it on the body's surface, slightly out): aimed at, E gives "Open Trunk", with a sound heard around; hidden while the vehicle moves (over 5 km/h) or flies, like "Enter". Saved with the world, dropped in a bag when it blows up. The Catamount has a 12-slot "Trunk" (`NoStorages = true`: no box at all) |
| `FuelSlots`, `FuelItem`, `FuelIdle`, `FuelFull` | Fuel: its tank's slots (0: the base's, -1: no tank), the item it burns (empty: `"Low Grade Fuel"`), items per second with the engine on at idle and at full throttle. Its tank opens with "Open Fuel" at its circle, `FuelOpen` (the cap; empty: `Exit`); empty, the engine does not pull. The HUD shows a FUEL gauge. The Catamount has a 1-slot Low Grade Fuel tank (1/60 per second idling, 1/6 at full throttle), so a car made from it burns fuel too. The server's `rl_vehicle_fuel 0` turns fuel off for every vehicle. `FuelSlots = -1`: no tank, even on the Catamount |
| `FuelOpen` | Where its fuel cap is, like `Open` of a box (empty: the base's, else `Exit`) |
| `Enter` | Where its "Enter" circle sits, a point of the model like `Driver` (empty: the base's, else the middle of the vehicle) |
| `Movement` | How it moves: empty, on its wheels like the Catamount; `"Bike"`, two wheels in line, kept upright and leaned into turns (the more it steers and the faster, up to 72° in theory); `"Rotor"`, flies on a rotor with the minicopter of Rust's forces (scaled to its `Mass`): forward and back raise and lower the throttle (crouch: down), left and right turn it, the mouse tips its nose and rolls it (free look, Alt, turns the camera instead); it starts 5 s after the pilot's first throttle up, rises to 175 m above the ground, and keeps running 1 s after the pilot gets out, then falls. On the ground, engine running, crouch held: forward and back roll it on its wheels and left and right steer the front one (Rust's taxi mode, up to 8 m/s). Without a `Category` its family is `"Helicopter"` |
| `Wheels`, `WheelRadius`, `SuspensionRange`, `SpringFront`, `SpringRear`, `SuspensionDamper` | Its wheels, up to 8: `new VehicleWheel { Position = ..., Steer = true, Drive = true, Front = true }` (the point is the wheel's centre), their radius and suspension travel in metres, the springs (N/m, per wheel) and damper. Empty: the base's, springs and damper scaled to the `Mass` |
| `Parts` | Bones of its model that move, up to 16: `new VehiclePart { Bone = "Wheel_Front", Kind = "wheel" }` rolls with the speed, `Kind = "steer"` turns with the steering, `Kind = "rotor"` spins with the engine (10 turns a second at full speed), `Kind = "stick"` tilts up to 15° as the vehicle pitches and rolls (a flight stick); `Axis` the axis it turns about through the bone, in the model's frame like the points (default (0, 1, 0) for a wheel, (0, 0, 1) for a steer or a rotor; tilt it along the fork for a raked handlebar). A steer takes the bones under it along (fork, front wheel). With any, the model's wheels are shown and the Catamount's are not |
| `DriverPose` | `"sit"` (a car seat, default) or `"ride"` (astride, hands forward, for a bike) |
| `Limbs` | Where the driver puts their hands and feet: `new VehicleLimbs { LeftHand = ..., RightHand = ..., LeftHandBone = "SteeringColumn", RightHandBone = "SteeringColumn", Grip = new VehiclePoint( 0f, -1f, 0f ), LeftFoot = ..., RightFoot = ..., LeftFootBone = ..., RightFootBone = ..., Lean = 25f, WheelTurn = 45f }`, points of the model like `Driver`: for a hand, the middle of what it holds (the fist closes round it), for a foot the ankle. A point with a bone follows that bone as it moves (a handlebar that steers, a `"stick"`, a pedal made a `"steer"` part). `Grip`: the way the left hand's grip runs toward its thumb, the right hand's mirrored: `(0, -1, 0)` across like handlebar grips, empty upright (a stick, a steering wheel's rim at 9 and 3). `Lean`: the torso forward in degrees (-30 to 60, 0: the pose's). `WheelTurn`: the hands turn by that many degrees around their midpoint at full lock, like on a steering wheel (a car seat's driver: 45 by default). An empty point keeps the pose's hand or foot; a seated passenger with no hands of their own rests their fists on their thighs. A passenger place takes its own: `new VehicleSeat { ..., Limbs = ... }` (an armed place: its feet only) |
| `Headlights` | Its headlights, up to 8 points, lit while someone drives (F switches them); not given: the base's (the Catamount's two); an empty list (`new List<VehiclePoint>()`): none |
| `Exhausts` | Its exhaust pipes, up to 4 points, where the boost's flames come out; empty: the base's (the Catamount's four, the tips of its twin pipes under the rear bumper), moved with a cloud body. The Motorbike has one, at its muffler |
| `Engine` | Where it smokes once below half health and sparks when nearly destroyed, like the Catamount's bonnet; empty: the base's, else 28 in behind and 14 in above its headlights, none without headlights (give it to a vehicle without lamps). A cloud body also wears to the Catamount's dusty, burnt grey as it loses health, and so does its wreck: its opaque materials are drawn with the game's Legacy shader |
| `CameraBack`, `CameraUp` | The chase camera, metres behind and above its centre (Catamount 6 and 2.5), 1 to 20 and 0.01 to 10 (0 keeps the base's) |
| `DriverExposed` | The driver takes their own bullets, blows, arrows and blasts, like an `Exposed` place (a car's driver hands them to the car) |
| `Protection` | The hull's protection, 6 values in this order: generic, bullet, melee, explosion, radiation, cold, each 0 to 200: the damage is multiplied by 1 − value / 200 (190: a twentieth, 200: none). Arrows count as melee. Crashes ignore it. Empty: the base's (Catamount 40, 50, 25, 0, 200, 200) |

| `PluginWorldVehicle` | |
| --- | --- |
| `Vehicle` | The vehicle's name (yours, another plugin's, or `"Catamount"`) |
| `Count` | How many to keep, 0 to 50, when the host has not set a count |
| `Place` | `"road"` (beside the road, like the road cars) or `"open"` (anywhere on flat open terrain, away from players, buildings and other vehicles) |
| `RespawnMinutes` | A lost one (blown up, drowned, removed) comes back after this many minutes, 1 to 240 (default 30) |
| `MinHealth`, `MaxHealth` | Share of its health it starts with, drawn between the two (default 0.2 to 0.6) |
| `MinFuel`, `MaxFuel` | Fuel items put in its tank, drawn between the two |

0 or empty keeps the base's value, and a value out of range is brought back in range: a car stays drivable whatever the
numbers. On a `Vehicle`: `Name`, `Health`, `MaxHealth`, `Driver` (a `RustPlayer`, null when empty), `Occupants` (the
driver then the passengers), `WorldPosition`, `Fuel` (items in its tank, -1 without fuel), `Storages` and `FuelTank` (its
boxes, item containers), `Eject( player )` (one gets out), `EjectAll()` (everyone does).

A two-seat buggy with a trunk and fuel, kept at three in the open:

```csharp
DefineVehicle( new PluginVehicle
{
	Name = "Buggy", Category = "Buggy", TopSpeed = 50f,
	Seats = new() { new VehicleSeat { Position = new( -3f, -18.5f, 23.5f ), Exit = new( 0f, -46.5f, 4f ) } },
	Storages = new() { new VehicleStorage { Name = "Trunk", Slots = 6, Open = new( -110f, 0f, 30f ) } },
	FuelSlots = 1, FuelIdle = 0.01f, FuelFull = 0.05f,
} );
WorldVehicles( new PluginWorldVehicle { Vehicle = "Buggy", Count = 3, Place = "open", MinFuel = 5, MaxFuel = 20 } );
```

Cars stay when the plugins restart and are saved with the world. Each car carries its whole definition: if the plugin is
removed, the cars already out keep their model, color and speed, and only new ones can no longer be spawned.

### Recipes, loot and weather

**Recipes.** `DefineRecipe( new PluginRecipe { ... } )` in `OnLoaded` adds a recipe or replaces one:

| `PluginRecipe` | |
| --- | --- |
| `Result` | What it makes: a game item ("M4") or one of your custom items by its id. A game item that already has a recipe gets yours instead, and the players who knew it still do |
| `Amount` | How many one craft makes (1) |
| `Ingredients` | Item name → amount (`recipe.Ingredients["Wood"] = 50;`). A custom item as an ingredient takes only that custom item; a game item takes any of its stacks |
| `Duration` | Seconds (0: the replaced recipe's, or 1) |
| `Workbench` | Only near a workbench |
| `KnownByDefault` | Every player knows it, without a blueprint |

`RecipeOf( "9mm Pistol" )` gives the recipe as it is now, to change and define again (Survival doubles every ingredient),
`RemoveRecipe( "Pipe Shotgun" )` stops an item from being crafted, `Teach( player, "M4" )` teaches a recipe as a blueprint
would. When the plugins restart their recipes are forgotten and the game's come back: define yours in `OnLoaded`. Players
see them in their crafting window at once.

**Loot.** `OnLootSpawned` gets the table's name, the box's position and what was drawn, which you change. The tables you
meet are the game's own: `junkspawnlist`, `ammospawnlist`, `medicalspawnlist`, `weaponspawnlist`... (crates and barrels
of the world), `airdrop` (supply drops), `ailootlist` (zombies and mutants), `blueprintspawnlist` (bots' stashes);
`Puts( table )` in the hook shows them as they come. An item name the game does not know is skipped with a warning.

```csharp
public override void OnLootSpawned( string table, Vector3 position, List<LootDrop> drops )
{
	if ( table == "airdrop" ) drops.Add( new LootDrop { Item = "golden_m4", Amount = 1 } );   // a custom item
}
```

**Weather and time.** `Weather` is `"clear"`, `"rain"` or `"storm"` for the whole island, `SetWeather( "storm", true )`
changes it (`true`: at once, without the 2 minute fade). `Hour` is Legacy's time of day (0 to 24), `SetHour( 21.5f )`
changes it. `CanChangeWeather` keeps a weather: ClearSky refuses everything but `"clear"`.

### Player rules and server settings

A player's vitals can be read and changed: `player.Health`, `player.Calories`, `player.Radiation`, `player.Bleeding`
(health lost every 8 s), `player.Poison`, `player.Temperature` (1 warm by a fire, -1 in the cold of the night, 0 by
day). Survival wakes players up with half their health:

```csharp
public override void OnPlayerRespawned( RustPlayer player ) => player.Health = player.MaxHealth * 0.5f;
```

**Maximum health and calories, per player.** `SetMaxHealth( player, 200 )` and `SetMaxCalories( player, 5000 )` change
one player's maximums (Legacy: 100 and 3000), read back with `player.MaxHealth` and `player.MaxCalories`. Their health
bar follows, and the health above a lowered maximum comes down to it. Only the server sets them, so levels, classes or
VIP perks are safe from cheaters. They are not saved and go back to 100 and 3000 when the plugins restart: keep your
players' levels in your data and set the maximums again in `OnLoaded` (for the players online) and
`OnPlayerConnected`. Survival does exactly that.

**Metabolism, for the whole server.** `Metabolism` holds multipliers of the game's metabolism, 1 by default (Legacy):

| Value | Multiplies |
| --- | --- |
| `Metabolism.HungerRate` | Calories burned standing, walking and running |
| `Metabolism.ColdRate` | Calories burned in the cold |
| `Metabolism.RadiationRate` | Damage of radiation above 500 rads (not how fast it goes down) |
| `Metabolism.RegenRate` | Health regeneration, and the calories it costs |
| `Metabolism.StarvingDamage`, `Metabolism.BleedDamage`, `Metabolism.PoisonDamage` | Damage of hunger, bleeding and poison |
| `Metabolism.ColdDamagePerMinute` | Not a multiplier, 0 by default: health lost a minute in the cold of the night. In Legacy the cold only burns calories |

They go back to their defaults when the plugins restart: set them in `OnLoaded`. If two plugins set the same value, the
last one wins.

**Server settings.** `SetSetting( "rl_gather_rate", 0.5f )` changes a server setting as the host would in the console,
and `GetSetting( "rl_pvp" )` reads one (1 or 0 for on and off). Every setting of the game settings can be changed
(gathering, crafting, day and night, loot, mobs, bots, cars, decay, PvP...) except the admin menu ones, which are
refused with a warning. When the plugins stop (plugin removed, file changed, server stopped, even a crash), the
setting goes back to the value it had before, unless the host typed another value in the meantime: the host's value
stays.

### Models and sounds from the s&box cloud

Every public model and sound on [sbox.game](https://sbox.game) can be used by a plugin through its package name
(`facepunch.present_box`, `igrotronika.coin1`...). The server mounts it and the players download it when they join,
as s&box does for maps. Packages only bring content: models, materials, sounds, never code. A package of any other type
(a library, an addon, a game) is refused with a warning in the server console: its code would run on every player's PC.

| Helper | Does |
| --- | --- |
| `UsePackage( "org.package" )` | Mount a package on the server now (call it in `OnLoaded`), so players get it while they join |
| `SetLight( placed, "#66ccff", meters )` | Lights a placed object or a prop of your plugin for everyone (1 to 30 m); `""` puts it out (a custom item gets back its own `Light`). Not saved |
| `SpawnProp( asset, position, yaw, solid )` | Place an object: `asset` is a model package, a model path of the game or a `mount://` path (below). It appears on every player's screen as soon as the model is loaded, with a collision if `solid`. It is removed when the plugins restart and is not saved with the world: keep its positions in your data. Returns its `GameObject` |
| `RemoveProp( prop )` | Remove an object this plugin placed |
| `PlaySound( asset, position )` | Play a sound for every player: a sound package, a `.sound` path of the game or a `mount://` `.wav.vsnd` (below) |

Find packages on sbox.game (models and sounds), or with the `Package.FindAsync` search of s&box. Mind their size:
every player downloads them.

**A package never changes behind your back.** The first time a plugin uses a package, the server writes the revision it
got in `plugins/packages.json` (`{ "facepunch.present_box": 441990 }`) and keeps using that one, even when the author
publishes a new version. Players always get the server's revision. To pin a revision yourself, write it after a `#`:
`UsePackage( "facepunch.present_box#285737" )`. To move to the latest version, run
`rl_plugins_update_packages facepunch.present_box` (or without a name, for all of them) in the server console, then
restart the server.

**A package can still disappear** if its author deletes it: the server console then says which one is gone, and the
object is not shown. To keep a package for good, ask its author if you may publish a copy in your own sbox.game
organisation, and use your copy's name.

On a player (`RustPlayer`): `DisplayName`, `SteamId`, `Health`, `IsDead`, `WorldPosition`,
`Teleport( position )` (a driver gets out of his car first), `Notify( text )` (popup), `Inventory` (`Clear()`, `Give(...)`, `Count(...)`), `Heal( amount )`.

`StreamerMode` is true when the player turned on the streamer mode: their `DisplayName` is then an anonymous name, the same
on your server every session. Never show their `SteamId` to other players, and don't tell another player whether
`FindPlayer( steamId )` found them: someone who knows a streamer's SteamID would learn they are on your server.

These names, the hooks and the helpers are the plugin API. The rest of the game is reachable too (every public
class), but it can change from one update to the next without notice: plugins that stay on the API keep working.

### Models from installed games (mount://)

s&box can read the files of other games installed on a PC: Half-Life 2, Counter-Strike: Source, Garry's Mod, Left 4 Dead,
Quake, Doom... It calls them **mounts**. A plugin can show their models in Rust Legacy with a `mount://` path, with nothing
to publish and nothing to download.

![A crate, a barrel and a pallet of Counter-Strike: Source in Rust Legacy](https://raw.githubusercontent.com/rustlegacyio/rustlegacy-plugins/main/.github/assets/mounts.jpg)

```csharp
SpawnProp( "mount://css/models/props_c17/woodbarrel001.mdl.vmdl", position, solid: false );
```

[MountCamp.cs](https://github.com/rustlegacyio/rustlegacy-plugins/blob/main/examples/MountCamp.cs) is a complete example: a
small camp and a storage crate made of Counter-Strike: Source models.

#### How it works

The server only sends the path. Each player's s&box then looks for the file in the games installed on that PC.

| Who | Needs |
| --- | --- |
| A player who should see the model | The game **installed** on their PC. Owning it on Steam is not enough. s&box mounts it by itself when it starts, unless the player turned it off in the s&box mount settings |
| A player without the game | Nothing: they can still join and play, they see the fallback below |
| The server | Nothing: no game to install, no setting to change. Its console says `mount 'css' missing`, which is normal |
| You, to find the paths | The game installed, and the s&box editor |

The files themselves can't be copied into a plugin, an addon or the game: they belong to their game, and s&box does not
allow publishing mounted files. Keep mounts for decoration, and never hide something players need behind one.

#### What players without the game see

| Used for | Without the game |
| --- | --- |
| `SpawnProp` | No prop |
| `Model` of a custom item, once placed | The base item's model |
| `Model` of a vehicle | The Catamount's body |
| `ViewModel`, `WorldModel` of a weapon | Nothing in hand: avoid it on a public server |

Their console says it once: `[Plugins] mount 'css' missing: mount://css/... not shown`.

#### Find a path

1. Install the game on Steam, then start the s&box editor.
2. In the **Asset Browser**, turn the game on in the list of mounts and look for the model.
3. Copy its path. It is made of the mount's name, the file's path in its game, then s&box's own extension:
   `mount://css/models/props_c17/woodbarrel001.mdl.vmdl`. Never stop at `.mdl`.

A wrong path shows nothing, with one line in the console: `... is not in mount 'css': not shown`.

#### What works

Tried in game with Counter-Strike: Source and s&box 26.12.01:

| | |
| --- | --- |
| Props, placed custom items | Work, with their textures and shadows |
| Collision | A `mount://` prop never has one, even with `solid = true`: players without the game would bump into nothing. A placed custom item keeps its base item's collision |
| Vehicle bodies | Only a look: the car keeps the Catamount's size, wheels and seat. Source cars lie along another axis, so the wheels stick out of their sides |
| Weapons in hand | Show, without animations: leave `Sequences` out. The `v_` models of Counter-Strike: Source are left-handed, as that game mirrors them on screen |
| Sounds (`PlaySound`, an item's `Sounds`, `EngineSound`) | **Silent for now**: s&box fails to load them (`Exception when loading 'mount://css/sound/...'`), a bug of its Source mount. Use a sound of the game or a package. Once fixed, the path is `mount://css/sound/x.wav.vsnd`; a `.sound` event from a mount does not play |

#### Mount names

The name is the part after `mount://`. With s&box 26.12:

- **Source**: `hl2`, `ep1`, `ep2`, `lostcoast`, `hls`, `hl2dm`, `hldms`, `css`, `dods`, `tf2`, `gmod`, `portal`, `portal2`,
  `l4d`, `l4d2`, `csgo`, `dota`, `alienswarm`, `bms`, `r2`, `jbep3`, `bgt`
- **GoldSrc**: `hl1`, `opfor`, `bshift`, `cstrike`, `czero`, `ricochet`, `tfc`, `dmc`, `dod`, `svencoop`, `cof`, `csnz`
- **Others**: `quake`, `quake3`, `rtcw`, `wolfet`, `doom`, `ns2`, `overgrowth`, `ss_hd_tfe`, `ss_hd_tse`

Rust is not one of them. Facepunch keeps the list, and how complete each game is, in
[sbox-mounts](https://github.com/Facepunch/sbox-mounts).

### Plugins in a Workshop addon

A plugin that needs its own models and sounds can come in an s&box Workshop addon: one item holds the plugin and its
files, and every player downloads it before joining, as for a map.

You only need the s&box editor (it comes with s&box). Rust Legacy's source code is not needed: the addon's plugin
is compiled by the server when the addon loads, like a plugin of the folder. Write and test the code as a plain plugin
first (a `.cs` file in the `plugins` folder reloads while you play), then move it into the addon.

1. **Create an addon project** in the s&box editor. Its `.sbproj` must say it is made for Rust Legacy:
   `"ParentPackage": "redfive.rustlegacy"` in its `Metadata`. s&box only loads addons made for the game being hosted.
   Put your files in its `Assets` folder: the editor turns models (`.fbx`, `.obj`) into `.vmdl` files, images into
   textures for your `.vmat` materials, and sounds (`.wav`, `.mp3`) into `.sound` files. Check them in its asset browser.
   The editor publishes only the files that a scene or another asset uses. Files that only your plugin loads by their
   path (a model, a sound, a material, an icon) must be listed in **Project Settings > Resources**, by folder or
   extension (`sounds/my_addon/*.sound`). Otherwise they work in your editor but are missing for everyone else.
   [Rust Minicopter for Legacy](https://steamcommunity.com/sharedfiles/filedetails/?id=3851464106) is an example:
   it ships its own textures, materials, sounds and admin menu icon.
2. **Write the plugin in a `.server.csx` file** in the addon's `Assets` folder, anywhere but a `plugins/` folder
   (`Assets/scripts/Racing.server.csx`).
   The plugin is named after its class: `public class Racing : RustPlugin`. Like a plugin of the folder, a `.server.csx`
   runs on the server only. Its source is not secret, though: it is a file of a public Workshop item that every player
   downloads, so anyone can read it. Keep secrets (webhook URLs, API keys) out of it: put them in a data file of the
   server (`plugins/config/Racing.json`, from `LoadConfig`). The addon's files are mounted on every PC, so its models go
   wherever a model path of the game does (`models/akm/v_akm.vmdl`), and its sounds as a `.sound` file
   (`sounds/akm/fire.sound`): a bare `.vsnd` path of an addon does not play.
3. **Publish it** to the Workshop from the editor. To try it before anyone sees it, publish it as **Unlisted**, subscribe
   to it, host a lobby, then make it **Public** (on its Workshop page, or the next time you publish).
4. **Turn it on.** Lobby: subscribe to the addon on the Workshop. When you host, s&box loads the subscribed addons made
   for Rust Legacy (except the ones you turned off in s&box), and their plugins show at the end of the **Plugins** tab of
   the game settings: tick them like the others. A subscribed addon loads into every lobby you host even with its plugin
   unticked, so the players who join download it anyway (and its shared `.csx` run on their PCs): turn it off in s&box
   to keep it out of a lobby. Dedicated server: list the addon's Workshop ID in `config/workshop.json`
   in the server folder, a JSON array of items or collections (`[ 3312345678 ]`), or start the server with
   `+host_workshop_collection <collection ID>`. The server installs them at each start. Then the plugin runs like a file
   of the folder: with no `enabled.txt` it runs, with one it runs if its name is there.

- **A file of the folder or a plugin that comes with the game wins over an addon plugin of the same name**, and the server
  console says so: `[Plugins] Racing: the plugins folder's copy runs, not the addon's`. The addon's script stays off
  until the server restarts.
- `rl_plugins` shows where each addon plugin comes from: `Racing: running (Workshop addon, scripts/racing.server.csx)`.
- Addon plugins stop and start again with the others (`rl_plugins_reload`, a changed file).
- Example addon: [**Woodland M4**](https://steamcommunity.com/sharedfiles/filedetails/?id=3850168555) (Workshop item
  3850168555), Legacy's M4 repainted in woodland camouflage; its plugin gives it with `/woodland` (admins).
- Example of a plugin shipped both ways: [**Rust AK-47 for Legacy**](https://steamcommunity.com/sharedfiles/filedetails/?id=3851217847)
  (Workshop item 3851217847, `addons/rust-ak47/`) is the same file as
  [AK47](#ak47), which comes with the game. It needs no file of its own: its models and sounds are cloud packages.
- **Tried so far:** that addon published, downloaded and mounted by the engine's Workshop path on a host, its plugin
  loading and its weapon firing, `enabled.txt`, a restart without duplicates, and a test client showing the addon's model
  and playing its sound. **Not tried yet:** another player's s&box (another Steam account) downloading the addon, the host
  lobby's Plugins tab listing an addon plugin, and `config/workshop.json` on a dedicated server.

**What an addon can touch.** Its `.server.csx` files are plugins: they run on the server, with the same API and the
same script engine rules. Its other `.csx` files (shared scripts) also run on every player's PC, but only through
s&box's script engine, which allows the APIs of its whitelist: no files of the PC, no programs, no free network access.
Its models, materials, sounds and textures go to every player. What remains possible is what any server can already
do: heavy downloads, loud sounds, garish images, and everything an admin can do in game on his own server.

**Its risks**, for the server owner:

- **An update by its author blocks new players until the server restarts.** The Workshop only serves the latest version,
  and s&box refuses a player whose version of the addon differs from the server's.
- **A shared `.csx` that does not compile on a player's PC disconnects him.** For an addon made for Rust Legacy, any
  change to the game's public classes can break it: only the `RustPlugin` API is promised. Keep the code in `.server.csx`
  files.
- **There is no pinned revision** (unlike `plugins/packages.json` for cloud packages), **and the author can delete his item.**
- None of this touches a server that turns on no addon. The official servers load none.

### Coming from Oxide

Most Rust Legacy plugins were written for Oxide. Porting one is mostly renaming: a `NetUser` becomes a `RustPlayer`, a
hook or a library call becomes the line below.

| Oxide (Rust Legacy) | Here |
| --- | --- |
| `Init()`, `Loaded()`, `OnServerInitialized()` | `OnLoaded()` (the server is already running) |
| `Unload()` | `OnUnloaded()` (commands and timers go away by themselves) |
| `LoadDefaultConfig()`, `Config["key"]` | `LoadConfig<T>()`: a class with default values, written to `plugins/config/<Name>.json` |
| `Interface.GetMod().DataFileSystem` | `LoadData<T>()`, `SaveData( data )` |
| `[ChatCommand( "name" )]`, `cmd.AddChatCommand` | `AddCommand( "name", cmd => ..., "help" )` |
| `CanClientLogin`, `OnUserApprove` | `CanConnect( c )`: return the refusal text |
| `OnPlayerConnected( NetUser )`, `OnPlayerDisconnected` | `OnPlayerConnected( player )`, `OnPlayerDisconnected( player )` |
| `OnPlayerSpawn` | `OnPlayerRespawn` (choose where), `OnPlayerRespawned` (after) |
| `OnPlayerChat( NetUser, string )` | `OnPlayerChat( player, message )`: return `""` to block, a text to replace |
| `OnHurt`, `OnKilled` | `CanTakeDamage` and `OnPlayerDeath` for players, `CanDamageBuilding` for buildings and objects |
| `OnStructureBuilt`, `OnItemDeployed` | `OnBuilt( player, placed )`, and `CanBuild` before it |
| `OnDoorToggle` | `CanUseDoor( player, door )` |
| `OnItemCraft` | `CanCraft( player, item, amount )` |
| `OnAirdrop( Vector3 )` | `OnAirdrop( crate )`: `crate.WorldPosition` |
| (no Oxide hook) | `OnGather`, `CanSpawnAnimal`, `CanDropDeathBag`, `OnDeployableUse`, the vehicle hooks (Legacy had no cars) |
| `rust.SendChatMessage`, `SendReply` | `Reply( player, text )` |
| `rust.BroadcastChat` | `Broadcast( text )` |
| `rust.Notice`, `rust.InventoryNotice` | `player.Notify( text )` |
| `rust.FindPlayer`, `rust.UserIDFromPlayer` | `FindPlayer( nameOrSteamId )`, `player.SteamId` |
| `timer.Once`, `timer.Repeat`, `NextFrame` | `After( seconds, ... )`, `Every( seconds, ... )`, `After( 0, ... )` |
| `permission.RegisterPermission`, `UserHasPermission`, groups | `RegisterPermission`, `HasPermission`, `CreateGroup`, `AddToGroup`... (section 1) |
| `webrequest.EnqueueGet` | Not available: plugins cannot reach the internet |
| `OnStructureDecay`, `OnRunCommand`, `OnResearchItem`, `OnItemAdded`, loot tables | Not yet. Decay has its server settings (`rl_decay`, `rl_decay_rate`), loot its scale (`rl_loot_scale_min`) |

### Script engine rules

The script engine runs most of C#, with a few differences. The error messages tell you what to change; these are the
ones you will meet first:

- Write `RustLegacy.DamageInfo`, not `DamageInfo`: s&box has a type with the same name, and the hook would not match ("No approved virtual base method matches").
- Test objects with `x != null`. `x.IsValid()` fails when `x` is null.
- No `static` fields or properties that change, and no `static` computed properties (`static long Now => ...`): keep state in fields of your plugin class and write a method (`long Now() => ...`).
- Callbacks take one parameter at most (`Action`, `Action<T>`, `Func<T>`, `Func<T, TResult>`): that is why commands receive one `cmd`.
- LINQ lambdas sometimes need a plain loop instead ("Cannot infer an unambiguous compatible delegate signature"), for instance over a `Dictionary`.
- No `switch` expressions, `lock` or `goto`. Use `if` / `else`.
- `List.RemoveAll( x => ... )` takes a `Predicate`, which the script engine does not pass: remove in a backwards `for` loop.
- Helper classes in your file are shared by every plugin: give them your plugin's name as a prefix (`ArenaConfig`, not `Config`).
- Async: only named `async Task` methods, resumed each tick; `Task.Delay` is not available. Use `After` instead.
- `TimeSpan` is not available: for seconds, divide `DateTime.UtcNow.Ticks` by `10_000_000` (or use `RealTime.Now` within a run).
- `out var` sometimes fails ("needs value arguments whose types are known"): declare the variable first (`int n = 0; int.TryParse( s, out n )`).

Facepunch's documentation of the script engine: <https://sbox.game/dev/doc/code/scripting/>.

[Arena.cs](https://rustlegacy.io/plugins/Arena.cs) is a complete example: chat commands, a menu and a button, config,
saved data, inventories, damage rules, deaths and respawns. [Creative.cs](https://rustlegacy.io/plugins/Creative.cs) and
[Give.cs](https://rustlegacy.io/plugins/Give.cs) are short ones, [Airdrop.cs](https://rustlegacy.io/plugins/Airdrop.cs) shows HUD texts, markers and per-player settings, [NoMobs.cs](https://rustlegacy.io/plugins/NoMobs.cs) blocks spawns and [ServerInfo.cs](https://rustlegacy.io/plugins/ServerInfo.cs) shows images [Presents.cs](https://rustlegacy.io/plugins/Presents.cs) uses models and sounds from the cloud, [Legendary.cs](https://rustlegacy.io/plugins/Legendary.cs) defines custom items and [AlphaWolf.cs](https://rustlegacy.io/plugins/AlphaWolf.cs) a custom mob. [Chat.cs](https://rustlegacy.io/plugins/Chat.cs) uses `OnPlayerChat` and chat tags, [Remover.cs](https://rustlegacy.io/plugins/Remover.cs) the building helpers and `CanDamageBuilding`, [Teleporter.cs](https://rustlegacy.io/plugins/Teleporter.cs) makes a new object (`Model`, `UseLabel`, `OnDeployableUse`, `CanBuild`), [Rally.cs](https://rustlegacy.io/plugins/Rally.cs) a custom car (`DefineVehicle`, `SpawnVehicle`), [Survival.cs](https://rustlegacy.io/plugins/Survival.cs) the player rules, recipes, loot and item hooks, [ClearSky.cs](https://rustlegacy.io/plugins/ClearSky.cs) the weather.

## 5. Share a plugin

The server browser shows the plugins of a server: on its line, and in a window opened from the selected server's panel,
which describes those of [rustlegacy-plugins](https://github.com/rustlegacyio/rustlegacy-plugins). Its search box finds
servers by plugin name. A dedicated server sends their names to the rustlegacy.io server directory (`rl_directory_enabled`,
in the hosting guide), which also lists them on <https://rustlegacy.io/servers>; with the directory off, the browser only
shows how many plugins it runs. For now, share the `.cs` file directly (GitHub, Discord). Tell server owners which version of Rust Legacy you tested it
with.

The ready-made plugins and this guide are on GitHub, under the MIT license:
[rustlegacyio/rustlegacy-plugins](https://github.com/rustlegacyio/rustlegacy-plugins). Bug reports and pull requests
are welcome there.

A plugin list is planned, so players and server owners can find them in one place. What it will need from authors:

- One public file per plugin, or a GitHub repository with the `.cs` file at its root.
- A header comment: what it does, its commands, its settings.
- A version and the Rust Legacy version it was tested with.

Two places are considered: a page on this site fed by a list of GitHub repositories (a plugin is added by pull request),
and s&box addon packages on sbox.game (a plugin can already come in one: see **Plugins in a Workshop addon** above, with
what has been tried). The choice will be announced here.
