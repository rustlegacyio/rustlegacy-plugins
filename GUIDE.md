# Server plugins

A plugin changes how a Rust Legacy server plays: a PvP arena, kits, teleports, events, custom chat commands. It is a
single C# file that the server owner drops in a folder. The server runs it with s&box's built-in script engine: no
build, no tools to install, and no access to the game's source code needed.

Plugins run on the server only. Players need nothing: they join as usual and use the plugins from a menu (P), in the world or through chat commands.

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

Fifty-one plugins come with the game's documentation, also on GitHub with screenshots:
[rustlegacyio/rustlegacy-plugins](https://github.com/rustlegacyio/rustlegacy-plugins). Download one, put it in the `plugins` folder, done. Nobody has to
learn a command.

| Players | |
| --- | --- |
| **P** (or `/plugins`) | The plugin menu: a tile for each thing to do, with what is going on ("3 playing", "Kit ready"). Right-click a tile to pin it at the top |
| **Y** and **U** | Answer an invitation (a duel, a clan, a game that starts, a vote) without opening anything |
| **E** held on a player | What you can do with them: pay, duel, invite to your clan, put a bounty on them |
| **G**, the map | Click a game in progress, a home or a safe zone |
| **E** on a person or an object | What an admin placed with 🆕 [Stations](#stations) |
| The inventory screen | Buttons at its top left for some plugins, with **Server plugin key 1 to 4** (H, J, K and N by default) |

Drag a plugin window by its title to move it: it opens there next time. A double click on the title puts it back in the middle.
The drop button beside **Close** makes the windows more see-through.

Each player can change these keys in the s&box key bindings. The chat commands below all still work.

| | Plugins |
| --- | --- |
| **Mini-games** | [Arena](#arena), 🆕 [Duel](#duel), 🆕 [CaptureTheFlag](#capturetheflag), 🆕 [LastStanding](#laststanding), 🆕 [Horde](#horde), 🆕 [PropHunt](#prophunt), 🆕 [Race](#race), 🆕 [KingOfTheHill](#kingofthehill) |
| **Money and rewards** | [Economy](#economy), 🆕 [Casino](#casino), 🆕 [Cases](#cases), 🆕 [Quests](#quests), 🆕 [Levels](#levels), 🆕 [Bounty](#bounty), 🆕 [ChatGames](#chatgames), [Kits](#kits), 🆕 [Recycler](#recycler), [Outpost](#outpost) |
| **PvP and raids** | 🆕 [KillFeed](#killfeed), 🆕 [Karma](#karma), 🆕 [RaidBlock](#raidblock), 🆕 [WipeBlock](#wipeblock), 🆕 [SafeZones](#safezones) |
| **Bases and community** | 🆕 [Clans](#clans), [Home](#home), 🆕 [Backpack](#backpack), 🆕 [AutoDoors](#autodoors), 🆕 [BaseLights](#baselights), [Teleporter](#teleporter), [Remover](#remover), 🆕 [Votes](#votes) |
| **World, events and items** | [Airdrop](#airdrop), 🆕 [Meteor](#meteor), [AlphaWolf](#alphawolf), [Presents](#presents), [Survival](#survival), [Legendary](#legendary), [AK47](#ak47), [Rally](#rally), [NoMobs](#nomobs), [ClearSky](#clearsky), 🆕 [NoGrass](#nograss) |
| **Running the server** | [ServerInfo](#serverinfo), [Groups](#groups), [Chat](#chat), 🆕 [Jail](#jail), [Give](#give), [Creative](#creative), [ReservedSlots](#reservedslots), 🆕 [WipeTimer](#wipetimer), 🆕 [Stations](#stations) |

### Arena

[Arena.cs](https://rustlegacy.io/plugins/Arena.cs) is a PvP training area, after the Legacy *ArenaMiniGames* plugin.
Players type `/arena join` (or use the **Arena** button, key 3) to fight. They respawn in the arena when they die, lose
nothing, and get their own inventory and position back with `/arena leave`. Fighters only hurt each other: nobody
outside can hit them, the island's bots and animals leave them alone, and nobody can be hurt in the first 3 seconds at a
spawn point. It works on a PvE server too (`rl_pvp 0`). No way in within 30 seconds of a fight, frozen, or with an admin mode on
(fly, god, hidden).

🆕 `/arena` opens the [Games window](#the-games-window): join a game, watch one, or create yours, public or private, with its mode, place
and bots. Several games run at once, even in the same place, each in its own [room](#rooms): survival goes on around them and nobody
outside sees or hears a fight. A private game counts for no ranking.

The fights are in the **Factory Radtown**, without its radiation, behind a red grid wall nobody walks through. An admin can pick
another place for the next games, or add **bots**: they fill the arena up to the number you choose and leave as players come in.

| Mode | Rules |
| --- | --- |
| `ffa` (free for all) | Everyone gets the same kit. The first to 15 kills wins the round |
| `randomkit` | The kit changes at each death (M4, MP5A4, shotgun, bolt action rifle, revolver...). The first to 15 kills wins |
| `gungame` | Each kill gives the next weapon of the list and 🆕 full health, in a flash of stars. Everyone also carries a Pick Axe: a kill with it takes a weapon from the victim. The first to get a kill with the last one (the Pick Axe) wins |
| `teams` | 🆕 Red against Blue, no friendly fire, each in their color. The first team to 30 kills wins |

🆕 A round starts after a 3 second countdown, gun in hand. Ammo is endless, guns do not wear out, the grass is off. A kill gives a medkit, 5 in a
row a Holo sight and 7 a Laser Sight, lost with your life (not in `gungame`). Killed, you come back as a ghost, unarmed, until the countdown ends.

The scores stay on the right of the screen, each kill shows its weapon, and 3, 5 or 10 kills in a row are announced with a
sound. A round also ends after 10 minutes, and the best score wins. Kills against bots count for the round, not for `/arena top`.

Set it up:

1. Copy `Arena.cs` into the `plugins` folder.
2. As an admin (or the host of a lobby), pick the mode, the bots and the place in the Arena settings of the Games window, or with the commands below. Fighters appear anywhere free in the place, away from their enemies.
3. To choose the spawn points yourself, stand on each one and type `/arena addspawn`, then `/arena place off` (no wall). A server that already had spawn points keeps them until an admin picks a place.
4. Kits, kills per round, round length, size of the arena (`Radius`), the bots' aim (`BotAccuracy`, 0 to 1) and names, respawn delay, spawn protection, rewards (`KillItem`, `Streaks`), countdown (`ReadySeconds`) and the gun game's Pick Axe (`GunGameKnife`, empty: none) are in `plugins/config/Arena.json`.

| Command | Who | Does |
| --- | --- | --- |
| `/arena` | everyone | The Games window (also the Arena button): play, watch, create, the best players, and the settings for admins |
| `/arena join` | everyone | Into the fullest public game, or a new one |
| `/arena leave` | fighters | Back where you were, with your own inventory |
| `/arena top` | everyone | The 10 best killers and their rounds won |
| `/arena mode <mode>` | admins | The mode of the next games |
| `/arena bots 6` | admins | Bots join until there are 6 fighters (12 at most). `0`: no bots |
| `/arena place factory` | admins | Where the fights are: `random` (another rad town for each game), `factory`, `big`, `small`, `tanks`, `hangar`, `here` (around you) or `off` (your spawn points) |
| `/arena addspawn`, `/arena clearspawns` | admins | Spawn points |

Fighters who disconnect, or are in the arena when the server stops or the plugin restarts, get their things back.
An arena server that wants a clear sky for its fights adds [ClearSky](#clearsky).

### Creative

[Creative.cs](https://rustlegacy.io/plugins/Creative.cs): everyone can fly. The **Fly** button (key 1) or `/fly` turns
it on and off; flying players are back in the air after a respawn. Nobody flies in a mini-game. `AdminOnly` in `plugins/config/Creative.json` keeps
it to admins.

### Give

[Give.cs](https://rustlegacy.io/plugins/Give.cs): an item menu like the admin menu's. The **Give** button (key 2) or
`/give` opens it: a tab per category, a search box, the amount on top (one, ten, a hundred or a full stack), one click
gives the item. `/give <item> [amount]` gives directly (`/give Wood 500`). Admins only by default: set `AdminOnly` to
`false` in `plugins/config/Give.json` on a creative server.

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

[ServerInfo.cs](https://rustlegacy.io/plugins/ServerInfo.cs): your server's own menu (`/info`, or the **Info** button). The
home page shows your banner, the players online, the player's map square and balance, and a tile for each plugin that
runs: the default list already knows the plugins of this page, and a tile only shows while its plugin is there. Your own
pages (rules, wipes, Discord...) are tabs on the left. New players see it once; the logo can also stay in the top left
corner of the HUD. With `"HelpOpensInfo": true`, `/help` opens it too.

Everything is in `plugins/config/ServerInfo.json`: `Title`, `Color`, `Banner`, `Text`, then `Pages` and `Links`. See
**Images** below for where images can be hosted.

```json
"Pages": [ { "Tab": "Wipes", "Icon": "event", "Lines": [ "Every <b>Friday</b> at 8 pm.", "Blueprints stay." ] } ],
"Links": [ { "Label": "Arena", "Text": "Fight, lose nothing", "Command": "/arena menu", "Plugin": "Arena", "Icon": "my_location" } ]
```

### Presents

[Presents.cs](https://rustlegacy.io/plugins/Presents.cs): Christmas presents scattered on the island; walk onto one
to open it (a few random items and a coin sound). Opened presents come back elsewhere every 10 minutes. The present
and the sound are not in the game: they come from the s&box cloud (see **Models and sounds from the s&box cloud**), and
players download them when they join. Admins: `/presents spawn`, `/presents clear`.

### Legendary

[Legendary.cs](https://rustlegacy.io/plugins/Legendary.cs): custom items made from the game's own, each with its own
color on its icon, a frame of that color in the inventory and its name in that color: a Golden M4 (25 % more damage, a
tighter spread, and a gun painted gold in hand), a green Hunter's Bow, a blue
Survivor's Medkit that stacks to 10, a Golden Vest, Binoculars, and a Molten Pick Axe whose ore comes out smelted. Admins give them with
`/legendary`. They stay in inventories, boxes and the world save; if the plugin is removed, they turn back into the
plain M4, bow and medkit, and become legendary again when it comes back.

### AlphaWolf

[AlphaWolf.cs](https://rustlegacy.io/plugins/AlphaWolf.cs): a custom mob. Every 20 minutes an Alpha Wolf (half again
as big, black, 500 health, more leather and fat when butchered) appears somewhere on the island and everyone is told
the map square. One death out of four (`AirdropChance`) calls a supply drop over its body, for whoever gets there first.
Admins: `/alpha` spawns one in front of them, `/alpha clear` removes it.

### Economy

[Economy.cs](https://rustlegacy.io/plugins/Economy.cs): money for every player. It is earned by playing (25 every 10
minutes online, a bar on the HUD fills up to the next payday), by gathering (4 for every 100 resources) and by killing
other players (30). One window holds it all: your balance, your rank and the next payday on top, then six tabs.

| Command | Who | Does |
| --- | --- | --- |
| `/shop` | everyone | Resources, weapons, ammo, medical items, tools and building items in tiles, greyed when too expensive (also the **Shop** button) |
| `/sell` | everyone | Sell resources back: one lot, or all of them |
| `/pay`, `/pay <player> <amount>` | everyone | Send money to another player. **E** held on a player, then Pay, does the same |
| `/withdraw <amount>`, `/deposit [amount]` | everyone | 🆕 Take money out as **Dollar** bills, or put the bills you carry back (all of them without an amount). Bills can be handed over, stashed, lost and stolen |
| `/balance`, `/richest` | everyone | Your money, the ten richest |
| `/eco settings` | everyone | 🆕 Hide your balance or the payday bar on the HUD, mute the payday sound, for yourself only |
| `/eco give`, `take`, `set <player> <amount>` | admins | 🆕 Change someone's money |

Prices, rewards and the items for sale are in `plugins/config/Economy.json`. Other plugins use this money through
[calls between plugins](#plugins-that-work-together): `CallPlugin( "Economy", "balance", steamId )`, `"take"` (answers
`ok` or `poor`), `"give"` and `"format"`.

🆕 `Dollar` is a game item, for any plugin: `Give( player, "Dollar", 50 )`. Up to 1000 in a slot, never looted nor crafted. Its
icon and the pile in hand show the amount: the exact bills up to 9, a folded wad thicker with every ten, then
one $100 bundle per hundred. `CashItem` in `Economy.json` sets another item, or none (`""`) to keep the money on the balances.

### Kits

[Kits.cs](https://rustlegacy.io/plugins/Kits.cs): kits claimed with `/kit` or the **Kits** button (key 4), each with its
own waiting time and, if wanted, a permission and a price (paid with [Economy](#economy)): `starter` for everyone (every
30 minutes), `vip` for the `vip` group (`kits.vip`, every hour), `admin` for admins (`kits.admin`). Players see the kits
they cannot claim, locked, so they know what VIP brings, and a countdown on the ones they already took. What does not fit
in the inventory lies in a bag at their feet.

Admins make kits in game: carry what the kit should hold, type `/kit new`, fill the form (name, description, minutes,
price, permission). `/kit edit` changes or deletes one. They are saved in `plugins/config/Kits.json`; a kit with the
permission `kits.event` is claimed by whoever gets it (`rl_perm grant event kits.event`).

### ReservedSlots

[ReservedSlots.cs](https://rustlegacy.io/plugins/ReservedSlots.cs): priority access. The last slots of the server (2 by
default) are kept for the players with `reservedslots.use` (the `vip` group, and admins): when only those are left,
anyone else is refused with a message and tries again later. s&box has no waiting line while connecting, so this is
how a priority queue works here: VIPs always find a slot.

### Home

[Home.cs](https://rustlegacy.io/plugins/Home.cs): a perk kept for a group. Players with `home.use` (the `vip` group,
and admins) save up to 3 homes with `/sethome [name]` and go back with `/home [name]`: 10 seconds standing still with a
countdown on screen, once every 15 minutes (admins: at once). Moving or being hurt cancels it. With several homes,
`/home` opens a window to choose one or forget one (`/home forget <name>`); `/home list` always opens it, with a field to
save a home where you stand. A click on a home on the map (G) goes there. A wipe clears the homes, and one that is now
inside someone else's base is refused. With [RaidBlock](#raidblock), no `/home` during a raid. Everyone else
is told it is a VIP perk. The numbers are in `plugins/config/Home.json`.

### Groups

[Groups.cs](https://rustlegacy.io/plugins/Groups.cs): admins manage groups in game. `/group` opens a menu with every
player online under each group (a click puts them in or takes them out); `/group add <player> <group>`,
`/group remove`, `/group create <name> [parent]`, `/group grant <group> <perm>`, `/group revoke`, `/group info`. Only the
server's owner changes the `admin` group.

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
(top speed 35 instead of 28). Admins put one in front of them with `/rally`. The cars stay in the world and the
save; if the plugin is removed, the Rallies already out keep their color and speed.

### Survival

[Survival.cs](https://rustlegacy.io/plugins/Survival.cs): a harder island, and a reward for staying alive. The cold hurts
at night (3 health a minute), hunger comes half again as fast, gathering gives half, and you wake up with half your
health. Every minute alive earns a point and every 60 points is a level, which adds 10 to your maximum health, up to 200:
the health bar grows with it, and a death keeps the level. `/survival` opens yours (`/level` too, without [Levels](#levels)). The numbers are in
`plugins/config/Survival.json`, the points in `plugins/data/Survival.json`. It also adds a drink, the Rad Tonic (made at
a workbench from a Can of Beans and Anti-Radiation Pills, everyone knows the recipe), which clears 300 rads; half the guns
found in crates and airdrops come as a Rad Tonic instead, and the 9mm Pistol costs twice its metal. Remove the file and
the server's gathering, hunger, health, recipes and loot go back to normal.

### Outpost

[Outpost.cs](https://rustlegacy.io/plugins/Outpost.cs): a barter counter. An admin places it with `/outpost set` where
they stand, facing where they look: a trader in a pilot's suit, a soldier 3 m on each side and a lantern 1.5 m in front
that lights the counter at night. A sign over the trader carries what the first offer gives. Press E on the trader (**Trade**) to swap resources for supplies: 100 Wood for a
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

### NoGrass

🆕 [NoGrass.cs](https://rustlegacy.io/plugins/NoGrass.cs): no grass on the island, for anyone, whatever their own graphics
options, so nobody hides in it. Trees and bushes stay. Remove the file and the grass comes back. It is the server setting
`rl_grass`, changed with `SetSetting`.

### KingOfTheHill

🆕 [KingOfTheHill.cs](https://rustlegacy.io/plugins/KingOfTheHill.cs): a hill to hold. Stand on it alone, or with your
teammates only (`rl_team_size`), and your seconds add up; the first to 60 wins the prize. With an enemy on the hill,
nobody scores. Everyone sees the score, a marker to the hill and, up close, its red wall. Weapons, deaths and bags stay
the server's. The prize, the size of the hill and matches that start by themselves (`EveryMinutes`) are in
`plugins/config/KingOfTheHill.json`. It shows the [zones](#zones) of the API.

| Command | Who | Does |
| --- | --- | --- |
| `/koth` | everyone | Where the hill is |
| `/koth here` | admins | The hill is where they stand (saved) |
| `/koth start`, `/koth stop` | admins | Start or end a match |

### Duel

🆕 [Duel.cs](https://rustlegacy.io/plugins/Duel.cs): one against one, with the same kit, behind a red wall nobody walks
through. `/duel` opens the [Games window](#the-games-window): open a duel for whoever takes it, take one, or watch one. `/duel <player>` goes straight to the form: the kit (M4, MP5A4, P250, Shotgun, Bolt Action Rifle, Hunting Bow,
Hatchet or Rock) and, with [Economy](#economy), a stake each puts in. The other player has 30 seconds to answer:
**Y** or **U**, `/duel accept` or `/duel decline`, or the buttons in `/duel`. **E** held on a player challenges them too.

Both are taken to the duel spot with full health, frozen for 5 seconds, then have 90 seconds. Time up: the most health
wins; a draw gives the stakes back. The last hit ends the duel without a death: no bag, no kill for the other plugins.
Both go back where they were with their own inventory, health and hunger, also after a disconnect or a restart.
Leaving during the fight loses it. On open ground, wooden barricades (`Barricades`, 7) give cover. Back home, **Y** asks for a rematch.

Each duel has its own [room](#rooms): the island never sees or touches it, and several run at once on the same spot. The other plugins'
commands are refused during a duel. No duel within 30 seconds of a fight with a player, during a raid block, in another mini-game or in a vehicle. The same two players count for the
ranking once per 30 minutes.

The form also picks the place: a rad town, an open field, or one at random.

Nobody around? Duel a bot: pick it as the opponent in the form. No stake, no ranking.

Admins: stand on the first start point and type `/duel spot`, then again on the second one, 5 to 80 m away. They are
the first choice of the next duels. `/duel clearspots` forgets them. Times, kits and `MaxStake` (0: no stakes) are in `plugins/config/Duel.json`.

### CaptureTheFlag

🆕 [CaptureTheFlag.cs](https://rustlegacy.io/plugins/CaptureTheFlag.cs): two teams, two flags. Take the enemy flag and bring it
to yours, which must be home. Your own inventory, health and position are put aside while you play and given back at the end,
when you leave, when you disconnect and after a crash.

- `/ctf`: the [Games window](#the-games-window), to join a match, watch one or create yours. `/ctf join`, `/ctf leave`, `/ctf top`.
- Several matches run at once, each in its own [room](#rooms), and you go on with your survival until yours starts.
- A match starts by itself 30 seconds after the second player joins. Who joins later goes to the smaller team.
- The creator picks the field: a hill to climb from both sides, a valley, boulders, an open field, pine woods, anywhere on the island, one of
  them at random, or a vote. With a vote, those who wait choose between 3 of them (`/ctf vote`).
- First to 3 captures, or the best score after 10 minutes.
- Blue wears denim, Red wears red. Teammates see each other as on a server team, and do not hurt each other.
- Wooden barricades stand between the bases (`Barricades`, 26), and nobody has grass to hide in.
- Two smoke grenades in the kit: bots do not see through the smoke, unless you shoot at them.
- The dead come back at once as unarmed ghosts, with a countdown to their weapons (`RespawnSeconds`, 5).
- Bots fill the teams up to the number the creator picks (`Bots`, `MaxBots`) and leave as players join. They do not count for the prize.
- The enemy flag has its marker only when you have it in plain sight; the compass always shows it.
- Everyone sees who carries a flag (outline and compass) and where a fallen one lies. A teammate who touches it sends it
  home, otherwise it goes back after 30 seconds.
- Nobody outside the match sees or hurts its players. No joining within 30 seconds of a fight with a
  player, nor while raid blocked (RaidBlock).
- The winners get a prize when 4 players or more took part, once an hour per player (`PrizeMinutes`).

Admins: `/ctf red` and `/ctf blue` put a base where they stand (40 to 300 m apart): the first choice of the next matches. `/ctf random` forgets both, `/ctf start`
(alone too: practice), `/ctf stop` (the match you are in or watch, else all of them).

Settings in `plugins/config/CaptureTheFlag.json`: captures to win, minutes, players, distance between bases, kit, prize.

### LastStanding

🆕 [LastStanding.cs](https://rustlegacy.io/plugins/LastStanding.cs): a small battle royale on the island. A plane flies everyone over
a 350 m circle with a Rock: **Space** to jump, **Space** again for the parachute. Your own inventory, health and position are put
aside while you play and given back however you leave.

- `/br`: the [Games window](#the-games-window), to join a match, watch one or create yours. `/br join`, `/br leave`, `/br top`.
- The match starts 45 seconds after the fourth player joins (the second one for a private match). You go on with your survival until then.
- The creator picks the place: a rad town, the open country, one at random, or a vote of those who wait (`/br vote`).
- Crates of weapons, ammo, armor and medkits lie in the circle, with the loot and the animals of that part of the island. Two
  airdrops fall during the match, marked for everyone. No crafting.
- A thick green gas covers the rest of the island. Its edge closes in 6 steps down to 10 m over 10 minutes, then for good, and it hurts
  more at each step.
- One life: the fallen drop a bag and watch. The last one standing wins, with a prize when 4 players or more started a public match.
- The compass and the minimap show the circles, the airdrops and the nearest crates, the G map the circles. Nobody has grass to hide in.
- Crates are outlined, and marked, in the color of their first item: red for guns, orange for bows and tools, blue for armor, green for medical, yellow for
  the rest.
- Bots jump too, up to the number the creator picks (`Bots`, `MaxBots`): they loot the crates, fight each other and run from the gas. They do not count for the prize.
- Several matches run at once, each in its own [room](#rooms): the rest of the island plays on.

Admins: `/br here` adds a place where they stand, first choice of the next matches, `/br random` picks one each time, `/br start` (alone too:
practice), `/br stop` (the match you are in or watch, else all of them).

Settings in `plugins/config/LastStanding.json`: matches at once, players (2 at least), radius, minutes, steps, gas, crates and their contents, prize.

### Horde

🆕 [Horde.cs](https://rustlegacy.io/plugins/Horde.cs): hold out together against waves of zombies in a walled field. Your own
inventory, health and position are put aside while you play and given back at the end, when you leave, when you disconnect
and after a crash.

- `/horde`: the [Games window](#the-games-window), to join a game, watch one or create yours. Several run at once, each in its own [room](#rooms). `/horde join`, `/horde leave`, `/horde shop`, `/horde top`.
- The creator picks the place: a rad town, an open field, or one at random.
- The first wave comes 25 seconds after the first player. Others join between two waves, 10 players at most.
- Each wave is bigger: runners from wave 3, brutes from wave 4, a giant bear every 5 waves with its health on screen.
  25 alive at once at most, the rest of the wave waits. The last 3 are outlined through walls.
- Kills and cleared waves earn points, spent in the shop during the 30 second break: ammo, medkits, grenades, guns, kevlar.
- Who falls watches the others until the end of the wave and comes back with the first kit. Everyone down: it is over.
- Bots help you, up to the number the creator picks (`Bots`, `MaxBots`).
- Rewards go into your own inventory at the end, by waves cleared (3, 5, 8, 10, 15), once an hour per player.
- The zombies exist only for the players of the game, leave no loot and go at the end.

Admins: `/horde here` adds a field where they stand, first choice of the next games, `/horde random` picks a place each time, `/horde stop`.

Settings in `plugins/config/Horde.json`: radius, players, break and wave length, most alive, kit, shop, rewards.

### PropHunt

🆕 [PropHunt.cs](https://rustlegacy.io/plugins/PropHunt.cs): hide as an object among real ones, or find the players among them.
Your own inventory, health and position are put aside while you play and given back at the end, when you leave, when you
disconnect and after a crash.

- `/prophunt`: the [Games window](#the-games-window), to join a match, watch one or create yours. Several run at once, each in its own [room](#rooms). `/prophunt join`, `/prophunt leave`, `/prophunt change`.
- The match starts 30 seconds after the third player joins: 4 rounds of 3 minutes, one hunter for four players. Who has
  hunted least is next.
- The creator picks the place: a rad town, an open field, one at random, or a vote of those who wait (`/prophunt vote`).
- Small scenes fill it, indoors too: oil drums on a pallet, a workshop, a delivery, a camp. They change every match, and you hide as
  one of the things they are made of.
- The hunters wait far from the field, blind and frozen, for 25 seconds while the others hide as a barrel, a stack of tires, a crate or a furnace.
- Hidden players can change prop 3 times a round (a button in the inventory too), and make a noise every 30 seconds.
- A hidden player hears their heart when a hunter comes within 12 m, twice as fast within 6 m. Nobody else hears it.
- Each shot costs a hunter 3 health, a hit gives 12 back. A hunter at 0 is out of the round.
- Bots hide and hunt too, up to the number the creator picks (`Bots`, `MaxBots`). Everyone sees the grass, whatever their options.
- Between two rounds, whoever was not found is outlined for everyone.
- 1 point for each player found, 2 for each round survived. The scoreboard opens at the end.

Admins: `/prophunt here` adds a 40 m field where they stand, first choice of the next matches (no radiation inside),
`/prophunt random` picks a place each time, `/prophunt start` (alone too: hidden in odd rounds, hunter in even ones),
`/prophunt stop`.

Settings in `plugins/config/PropHunt.json`: players, radius, rounds, times, decoys, changes, noise, heartbeat (`HeartMeters`, 0: none), gun, shot cost, props,
and the `Scenes` (written as for [`room.Dress`](#rooms)).

### Race

🆕 [Race.cs](https://rustlegacy.io/plugins/Race.cs): car races in the Catamount, against others or against the clock. Your own
inventory, health and position are put aside while you race and given back at the end, when you leave, when you disconnect
and after a crash.

- `/race`: the [Games window](#the-games-window), to join a race, watch one or create yours: the circuit (or a random one) and 1 to 5 laps. Several run at once, even on
  the same circuit, each in its own [room](#rooms).
- It starts after 90 seconds, or when who opened it types `/race start`.
- You start at the wheel on the grid, each in a car of their own color, then 3, 2, 1, GO.
- Pass the checkpoints in order. A marker, a sign and a light show them, a card shows places, laps and gaps, and the minimap the other cars.
- `/race reset`, or **Server plugin key 4** (N), puts your car back at the last checkpoint (every 5 seconds at most), `/race leave` ends your race.
- The best lap of each player is kept for each circuit.
- Bots drive the cars left, up to the number the creator picks (`Bots`, `MaxBots`). They keep no record.
- Racers are not hurt and hurt nobody, race cars take no damage, and they are removed at the end.

Admins make the circuits: `/race new <name>`, then `/race point` at the start line and at each checkpoint (25 m apart at
least, 60 at most), then `/race save`. Leave free road behind the start line for the grid. Saving a name again replaces that
circuit and its records. `/race delete <number>`, `/race stop`.

Settings in `plugins/config/Race.json`: racers, lobby and grid seconds, checkpoint size, time left after the first finish.

### Casino

🆕 [Casino.cs](https://rustlegacy.io/plugins/Casino.cs): four games in one window, for the money of [Economy](#economy). Without
Economy the window says so and bets are in Dollars, bills an admin or another plugin gives (a `Casino.json` from before keeps its `BetItem`, Paper).

| Command | Who | Does |
| --- | --- | --- |
| `/casino` | Everyone | The window, on Slots |
| `/casino wheel`, `/casino blackjack`, `/casino flip` | Everyone | Opens that game |

| Game | Rules | Comes back to players |
| --- | --- | --- |
| Slots | Three of a kind pays x3 to x400, exactly two Wood give the bet back | 93.9 % |
| Wheel | 40 segments: x0, x1.5, x2, x3, x5, x10 | 95 % |
| Blackjack | A fresh deck each hand, dealer stands on 17, blackjack pays 3:2, Hit / Stand / Double | Depends on play |
| Coin flip | Two players, same stake, 60 seconds to accept | 100 %, the house takes nothing |

- The strips turn inside the window and hold exactly the symbols the server draws from. Spin waits until they stop.
- A stake is written before it is taken. Whoever leaves is still paid, and their blackjack hand stands; a hand cut by a restart of
  the plugins is refunded.
- The window shows what you won or lost this session and in all.
- `plugins/config/Casino.json`: `MinBet` (10) and `MaxBet` (500), `BetItem`, `MinItems` and `MaxItems` without Economy,
  `AnnounceTimes` (everyone hears of a win of 100 times the bet).

**Game money only.** Never link it to real money: no selling the money bet here, no buying back what is won.

### Cases

🆕 [Cases.cs](https://rustlegacy.io/plugins/Cases.cs): case opening. Each case shows everything inside with its exact odds; a strip
runs in the window, stops on the item, and it is yours.

| Command | Who | Does |
| --- | --- | --- |
| `/case` | Everyone | Your cases, the free one, what is inside each, the prizes waiting for you |
| `/case give <player\|all> <case> <count>` | Admins | Gives 1 to 100 cases to players online; `<case>` is the first word of its name (`supply`, `weapon`, `elite`) |

- One **Supply Case** is free every 12 hours. The Supply, Weapon and Elite cases cost $150, $600 and $2,000 with
  [Economy](#economy), or 12, 40 and 120 Low Quality Metal without it.
- The server draws first and writes the prize in `plugins/data/Cases.json` before it takes the price. Someone who leaves, dies or has
  a full inventory claims it later in `/case`. With 3 prizes waiting, they must be claimed before another opening.
- Everyone hears of a prize with odds of 1 % or less (`AnnouncePercent`).
- `plugins/config/Cases.json` holds the cases: price, color, icon, and 2 to 40 items with their `Weight` (odds = weight / sum of the
  case's weights) and `Rarity` (Common, Uncommon, Rare, Epic, Legendary). A price of 0 takes a case off sale.

**Game money only.** Never sell cases, or the money that buys them, for real money: paid random prizes are gambling, against
Steam's and s&box's rules, and against the law in many countries.

### Quests

🆕 [Quests.cs](https://rustlegacy.io/plugins/Quests.cs): nine quests, two at a time: wolves, bears, zombies, AI survivors, wood,
metal ore, sulfur ore, crates and players. A notice comes halfway and at the end, the reward is taken in the window, and the
quest is back after 3 hours. Rewards are items, plus money with Economy.

The Daily tab gives one reward a day, from midnight UTC, better each day up to an Explosive Charge on day 7. A missed day
starts over at day 1.

What a full inventory cannot hold falls in a bag at the player's feet. Nothing counts, and no reward can be taken, in a
mini-game. Quests, rewards and delays are in `plugins/config/Quests.json`; the top of the file lists the kinds of quests
(`kill`, `gather`, `loot`, `player`).

| Command | Who | Does |
| --- | --- | --- |
| `/quests` | everyone | Take a quest, follow it, get its reward |
| `/quests daily` | everyone | The daily reward |

### Levels

🆕 [Levels.cs](https://rustlegacy.io/plugins/Levels.cs): experience for gathering, animals, zombies, AI survivors and player
kills. Leaving level N takes N x 100 XP. A death costs a quarter of the XP of the level under way, never a level. Each level
gives a skill point.

Seven skills with 5 ranks each: Lumberjack, Miner and Hunter (+10% wood, ore or carcass per rank), Runner (+3% speed), Tough
skin (-3% damage from animals and zombies), Medic (+2 health from a bandage or a medkit) and Scavenger (4% chance of an extra
find in a crate). Points can be taken back for free once a day.

A thin bar above the belt shows the XP for a few seconds (`XpBar`: `gain`, `always` or `off`), and the level is a tag in the
chat (`ChatTag`). Teammates, clan mates, fresh spawns and mini-games give nothing, and the same victim counts every 30 minutes.
XP values and Scavenger's finds are in `plugins/config/Levels.json`.

| Command | Who | Does |
| --- | --- | --- |
| `/skills`, `/level` | everyone | Your level and skills; one click spends a point |
| `/skills top`, `/skills earn` | everyone | The best players; what gives XP |
| `/skills xp <player> <n>` | admins | Give experience |

### Bounty

🆕 [Bounty.cs](https://rustlegacy.io/plugins/Bounty.cs): put a price on a player's head, and whoever kills them collects
it, while the target is online. `/bounty` lists the active bounties with their reward, the time left and who placed them. `/bounty new`, or
`/bounty <player>`, opens the form: the reward, the amount, and a switch to stay anonymous.

With [Economy](#economy) the stake is money (50 to 100,000). Without it, the stake is items you carry, from a list of
ammo, metal, explosives and medkits. It is taken when you place the bounty. Several bounties on one head add up.
Everyone gets a notice, and the target sees a BOUNTY plaque above their health.

Nobody collected after 2 hours: the stake goes back to who placed it. A reward or a refund in items waits for a player
who is offline, dead, in a mini-game or has no room left, also across a restart.

The target's teammates (now, or when the bounty was placed) and clan mates ([Clans](#clans)) cannot collect, nor can
who placed it or an admin who hides. Kills in mini-games do not count. A player can have 3 bounties running, with 60
seconds between two. All of it is in `plugins/config/Bounty.json`: `Hours`, `MinMoney`, `MaxMoney`, `MaxPerPlayer`,
`WaitSeconds` and the `Items` that can be staked.

### ChatGames

🆕 [ChatGames.cs](https://rustlegacy.io/plugins/ChatGames.cs): every 15 minutes, from 5 players online, a question shows on a card
at the right for 45 seconds. The first to write the answer in the chat wins money with Economy, or an item.

Five games: mental arithmetic, an item's name with its letters mixed up, a number from 1 to 100 (the card narrows down as
players guess), a sentence to write first, and a quiz about recipes, read from the server's own.

An item won while dead or in a mini-game is handed over afterwards. Words, sentences, prizes, `EveryMinutes` and `MinPlayers`
are in `plugins/config/ChatGames.json`.

| Command | Who | Does |
| --- | --- | --- |
| `/game` | everyone | Your wins and the best players |
| `/game start [math, scramble, number, type or quiz]` | admins | Start a game now |

### Recycler

🆕 [Recycler.cs](https://rustlegacy.io/plugins/Recycler.cs): machines that take items apart. Admins place them, in a town for instance;
players press **E** on one.

| Command | Who | Does |
| --- | --- | --- |
| **E** on the machine, or `/recycle` beside it (4 m) | Everyone | What you carry and what each item gives back; click to recycle one, or the whole stack. It asks first for a single item (a gun, a tool). Away from a machine, `/recycle` says where the nearest one is |
| `/recycler add` | Admins | Places one on the ground or floor you look at (8 m) |
| `/recycler remove` | Admins | Takes away the nearest one (10 m) |

- It gives back half of the game's recipe, rounded down, and a quarter for an item that is worn (under half its condition) or partly
  used. An M4 gives 15 Low Quality Metal, an MP5A4 10, a P250 6.
- The returns follow the recipes: a plugin that changes a recipe changes what it returns. Items without a recipe, or too cheap to
  give anything back, are not listed. Custom items of plugins are refused.
- Ammo loaded in a weapon is given back. Its mods are lost, and the window says so first.
- What does not fit in the inventory lies in a bag at the player's feet for 10 minutes.
- `plugins/config/Recycler.json`: `Share` (0.5), `WornShare` (0.5), `Refused` (item names), `Reach`, `Model`, `Tint`. The places are
  in `plugins/data/Recycler.json`.

### KillFeed

🆕 [KillFeed.cs](https://rustlegacy.io/plugins/KillFeed.cs) shows every PvP kill at the top right of the screen: the
killer, the weapon as a white shape, the victim, the distance past 30 m and a red HS for a headshot. The line also
marks a long shot (past 100 m), a revenge, a domination (the same victim 3 times in a row) and the end of a streak.

An announcer calls first blood (once per plugin start, with at least 3 players online) and kill streaks: a line and a
sound at 3, 5 and 7 kills without dying, a banner at 10.

`/killfeed` opens your stats (kills, deaths, K/D, best streak, longest shot), the top killers and the longest shots.
`/killfeed on|off` shows or hides the feed for you only, `/killfeed sound` does the same for the announcer's sounds;
both are kept across visits.

Killing a teammate, or the same player again within 5 minutes, shows in the feed but counts for nothing. Kills in
mini-games (Arena, Duel) stay out of it, and an admin who hides their name or body never appears. In
`plugins/config/KillFeed.json`, `ShowBots` adds the AI survivors, `ShowOtherDeaths` the animals, falls and hunger (both
off by default), and `Announcer: false` keeps only the feed.

### Karma

🆕 [Karma.cs](https://rustlegacy.io/plugins/Karma.cs): heroes and bandits. Who you kill changes your karma, and your karma
gives you a rank, shown with its icon before your name in the chat: Saint (300), Hero (100), Good (30), Neutral,
Outlaw (-30), Bandit (-100), Warlord (-300).

| You kill | Karma |
| --- | --- |
| An Outlaw, a Bandit or a Warlord | +20 |
| Someone with no gun, bow or grenade in their belt | -15 |
| A Hero or a Saint | -25 |

Killing who hit you first costs nothing. The same victim counts once per 30 minutes; teammates, clan mates
([Clans](#clans)) and mini-games (Arena, Duel) never count.

`/karma` opens your rank with a bar to the next one and what changes it, the top heroes and the top bandits. Admins:
`/karma set <player> <karma>`. The points, the ranks, their colors and icons are in `plugins/config/Karma.json`. With
`DailyKits` on, a rank with a `Kit` gives it once a day through `/karma claim` (off by default).

### RaidBlock

🆕 [RaidBlock.cs](https://rustlegacy.io/plugins/RaidBlock.cs): no teleporting out of a raid. When an explosive (C4, F1 grenade)
hits someone else's base, everyone within 150 m is raid blocked for 5 minutes, and each piece destroyed starts the 5 minutes
again. Who walks up to the raid later is blocked too, and leaving the server does not clear it. A **RAID BLOCK** plaque shows
the time left, and `/home`, `/kit`, `/shop`, `/trade`... are refused until it ends (`Commands` in the config; `"arena join"`
refuses only that use of a command). So are all the mini-games. The owner, if online, gets one alert per raid with the map square. Blowing up your own
base, your team's or your clan's blocks nobody.

Two more rules, off by default, in `plugins/config/RaidBlock.json`:

- `RaidHoursOn`: outside the raid hours (`RaidDays`, `RaidFromHour`, `RaidToHour`, UTC) explosives do nothing to other people's
  bases. A charge that would do nothing stays in the player's inventory.
- `MaxRaidsPerDay`: raids a player may start each day. A raid counts for their whole team.

| Command | Who | Does |
| --- | --- | --- |
| `/raid` | everyone | Your block, your raids today, the raid hours and when they open |
| `/raid test` | admins | Blocks everyone around you, as if your base was hit here |

Other plugins ask `CallPlugin( "RaidBlock", "blocked", steamId )`: the seconds left, `"0"` when free.

### WipeBlock

🆕 [WipeBlock.cs](https://rustlegacy.io/plugins/WipeBlock.cs): the big weapons wait after a wipe. A locked item cannot be crafted,
held nor placed; found ones can be kept for later. `/wipeblock` shows each item with its countdown, the unlocked ones lit, and
everyone gets a notice when one unlocks.

| Item | Hours after the wipe |
| --- | --- |
| P250 | 2 |
| Shotgun | 4 |
| MP5A4 | 6 |
| F1 Grenade | 12 |
| M4, Bolt Action Rifle | 24 |
| Explosive Charge | 48 |

The list is in `plugins/config/WipeBlock.json`. A plugin's weapon made from a locked one (a golden M4) is locked with it. Admins
are exempt (`AdminsExempt`), and nothing is locked in a mini-game. The hours count from the world's last wipe; in a lobby, from the time its world has been running.
`WipeDate` sets another date (UTC). Without any known date nothing is locked.

| Command | Who | Does |
| --- | --- | --- |
| `/wipeblock` | everyone | What is locked, and for how long |
| `/wipeblock reset` | admins | The hours start again from now |

### SafeZones

🆕 [SafeZones.cs](https://rustlegacy.io/plugins/SafeZones.cs): places where nobody fights: a market, an outpost, the spawn
beach. No damage in or out, no building, no animals. A plaque tells who is safe, a green wall shows the zone up close, and
the map shows it to everyone.

Whoever attacks a player is hostile for 60 seconds (`HostileSeconds`) and safe nowhere: nobody runs into a zone to escape,
nobody shoots from one. The color of the wall and the map icon are in `plugins/config/SafeZones.json`. It shows the zone
rules of the API: `NoDamage`, `NoBuild`, `NoMobs`.

| Command | Who | Does |
| --- | --- | --- |
| `/safezone` | everyone | The safe zones and how far they are |
| `/safezone add <meters> [name]` | admins | A safe zone where they stand |
| `/safezone remove` | admins | Remove the one they stand in |

### Clans

🆕 [Clans.cs](https://rustlegacy.io/plugins/Clans.cs): a name, a colored tag in the chat and up to 10 members, online or not.
Members do not hurt each other and open each other's doors, and allied clans do not hurt each other. Officers can turn on
friendly fire, turn off shared doors and show members on the map (off by default).

The owner names officers, who invite, remove members and choose up to 2 allies. An alliance needs the agreement of both
clans. When the owner leaves, the next in rank takes over. Clans stay after a wipe, and mini-games ignore them.

An invitation is a notice answered with **Y** or **U** (**E** held on a player invites them); with `InvitePopup` it opens a window for a player who is not fighting, dead or in a mini-game. `MaxMembers`,
`MaxAllies`, `SharedDoors`, `MapMarkers` and `BannedTags` are in `plugins/config/Clans.json`.

Other plugins ask `CallPlugin( "Clans", "same", idA, idB )` (`"yes"` or `"no"`) and `CallPlugin( "Clans", "clan", steamId )`
(the tag, or `""`).

| Command | Who | Does |
| --- | --- | --- |
| `/clan` | everyone | Create a clan, answer an invitation, or manage yours |
| `/clan top` | everyone | The clans with the most kills |
| `/c <message>` | members | Talk to your clan |

### Backpack

🆕 [Backpack.cs](https://rustlegacy.io/plugins/Backpack.cs): 12 more slots for everyone, from the **Backpack** button of the
inventory screen or `/backpack`. The `backpack.large` permission gives 24 slots, `backpack.huge` 36. A lost permission never
eats what is already inside.

When its owner dies, awake or asleep, what it holds falls in a second bag with theirs, for 30 minutes (`DropOnDeath`,
`BagMinutes`). It does not open during a raid block (RaidBlock) nor in a mini-game. `BannedItems` lists what cannot go in.
`ShowOnBack` puts a small bag on the back of players who carry something in theirs.

**A wipe of the world empties every backpack** (`ClearOnWipe`, on by default; lobbies keep them). Settings are in
`plugins/config/Backpack.json`, contents in `plugins/data/Backpack.json`, written at each change.

| Command | Who | Does |
| --- | --- | --- |
| `/backpack` | everyone | Open your backpack |

### AutoDoors

🆕 [AutoDoors.cs](https://rustlegacy.io/plugins/AutoDoors.cs): the doors and gates you open close by themselves, 8 seconds later by
default. Each player picks their own delay or turns it off with `/autodoor`, and it is saved. A door closed by hand is left
alone, one opened again starts over, and a door waits while someone stands in its doorway. Players are told about the command
once, the first time they open a door.

In `plugins/config/AutoDoors.json`: `DefaultSeconds` (`0`: off until a player turns it on) and `Hint`.

| Command | Who | Does |
| --- | --- | --- |
| `/autodoor` | everyone | A window with a slider |
| `/autodoor 15` | everyone | Your doors close after 15 seconds (2 to 60) |
| `/autodoor off`, `/autodoor on` | everyone | Turn it off, or back on |

### BaseLights

🆕 [BaseLights.cs](https://rustlegacy.io/plugins/BaseLights.cs): colored lights for bases, on any wall, ceiling, door, box or other
object that you or a teammate placed.

| Command | Who | Does |
| --- | --- | --- |
| `/light`, looking at your base (6 m) | Everyone | Light on or off, color, reach, only at night |
| `/light` elsewhere | Everyone | Your lights, how far they are, Remove |

- Six colors: Warm, Cold, Red, Blue, Green, Purple. Reach from 2 to 10 meters.
- 8 lights per player, one per wall or object.
- A light goes away with what carries it, and comes back after a restart. If its carrier is not found after a start (a host with
  several saves), it is kept for 14 days.
- Lights shine only when a player is around (150 to 300 m). Each player's game shows 64 plugin lights at most.
- `plugins/config/BaseLights.json`: `PerPlayer` (8), `MaxMeters` (10, up to 30), `NightFrom` (18.5) and `NightTo` (6), in hours of
  the game.

It shows `SetLight`, on placed objects and on an invisible prop for building pieces.

### Votes

🆕 [Votes.cs](https://rustlegacy.io/plugins/Votes.cs): `/vote` opens the votes. Players can ask to skip the night, stop the rain or
kick someone, with a reason from a list. Admins ask any question with 2 to 4 answers. A vote lasts 60 seconds: one vote each,
changeable, with the question, the counts and the time left on a card at the right of the screen.

- **Night and rain** pass with more Yes than No, and 5 Yes or half of the players.
- **A kick** needs 6 players online, more Yes than No, at least 5 Yes and half of the players. Admins cannot be kicked, nor can
  someone in a raid ([RaidBlock](#raidblock)). Who is kicked stays out 10 minutes, even if they left before the end.

There are 2 minutes between two votes; a player waits 10 minutes before starting another one (30 for a kick), and the same
question waits 10 minutes. Admins do not wait. Everything is in `plugins/config/Votes.json`, with `AskAtSunset` (off by default)
to start the night vote by itself every evening.

| Command | Who | Does |
| --- | --- | --- |
| `/vote` | everyone | The vote under way, or the window to start one |
| `/vote 1` to `/vote 4` | everyone | Vote |
| `/vote night`, `/vote rain`, `/vote kick` | everyone | Start one |
| `/vote ask`, `/vote cancel` | admins | Ask a question; stop the vote under way |

### Meteor

🆕 [Meteor.cs](https://rustlegacy.io/plugins/Meteor.cs): every 45 to 75 minutes a meteor falls on open ground near a town. Everyone gets
a minute's warning, with the map cell and an icon on the map; within 150 m it also shows on the screen and the compass. For its last
14 seconds it crosses the sky on fire, with a roar heard from far away.

| Command | Who | Does |
| --- | --- | --- |
| `/meteor` | Admins | Sends one now |
| `/meteor here` | Admins | Sends one 25 to 80 m from you |
| `/meteor stop` | Admins | Takes it away |

- The impact kills within 6 m and hurts up to 12 m. For a minute the meteor is too hot to mine, in a
  cloud of smoke: 10 health a second within 6 m, and radiation 12 m around.
- It never stops burning: after that, whoever mines it still loses 2 health a second within 5 m. Bring bandages, or friends.
- Nine pieces break off and land 8 to 30 m around. They hurt whoever is under them (70 health at most) and burn where they lie. After
  30 seconds they are cold: mine them too, 40 Sulfur Ore or Metal Ore in a big one, 10 in a small one.
- It has 1,500 health, written above it. Mine it, shoot it or blow it up: 500 Sulfur Ore, 500 Metal Ore and 60 Low Quality Metal are
  shared by the damage each player does, and paid as it breaks. What does not fit lies in a bag at the end.
- It never lands within 60 m of anything built, and nobody can build within 20 m of it. It is gone after 15 minutes, and its pieces too.
- `plugins/config/Meteor.json`: `MinMinutes` and `MaxMinutes` (`MinMinutes` 0: only with `/meteor`), `MinPlayers`, `WarnSeconds`,
  `FallSeconds`, `StayMinutes`, `Health`, `ImpactDamage`, `Pieces`, `BigPieces`, `PieceOre`, `PieceDamage`, `HotSeconds`, `BurnDamage`,
  `MiningBurn`, `MeteorHotSeconds`, `RadMeters`, `RadsPerSecond`, `FromBuildings`, `Rewards`.

It shows props that move, burn, smoke, glow, sound and take damage (`MoveProp`, `SetPropFire`, `SetPropSmoke`, `SetLight`, `SetPropSound`,
`SetPropHealth`, `OnPropDamaged`).

### Jail

🆕 [Jail.cs](https://rustlegacy.io/plugins/Jail.cs), for admins: stand where the jail should be and type `/jail here` (5 m around
you, behind a wall nobody walks through), then `/jail` to pick a player, the minutes and a reason. A second tab lists the
prisoners with their time left and a Release button.

A prisoner keeps their inventory, takes and does no damage, and cannot hold, place, loot or drop anything, use doors or cars,
nor run plugin commands except the allowed ones. If they die anyway they come back in the jail with their things. A **JAIL**
plaque shows the time left. Only time online counts: the sentence goes on after a disconnect or a server restart. While they are
offline their body sleeps where they were taken from, not in the jail. At the end they go back there.

Nobody but an admin builds next to the jail. The radius, the wall's color, `MaxMinutes` and `AllowedCommands` are in
`plugins/config/Jail.json`.

| Command | Who | Does |
| --- | --- | --- |
| `/jail` | admins | The window. A prisoner sees their time left |
| `/jail here` | admins | Put the jail where you stand, or move it |
| `/jail Bob 30 toxic chat` | admins | Jail Bob for 30 minutes of play |
| `/jail release Bob` | admins | Free him now |

### WipeTimer

🆕 [WipeTimer.cs](https://rustlegacy.io/plugins/WipeTimer.cs): when the next wipe is. `/wipe` shows the last wipe, the next one, the
days between them and how far along this one is. In the last 24 hours a small countdown sits under the compass, and a banner
warns everyone 24 h, 6 h, 1 h, 10 min and 1 min before.

The date is the server's own (`rl_next_wipe`, `rl_wipe_cycle`), with "full wipe" or "map wipe" when the server knows it. In a
lobby, or to announce another date, an admin types `/wipe set`. The plugin only tells: it never wipes anything.

In `plugins/config/WipeTimer.json`: `ShowPill` (`always`, `lastday` or `never`), `WarnMinutes`, `NextWipe` (UTC).

| Command | Who | Does |
| --- | --- | --- |
| `/wipe` | everyone | Last wipe, next wipe |
| `/wipe set 2026-12-15 18:00` | admins | Announce this date (UTC) |
| `/wipe set off` | admins | Back to the server's own date |

### Stations

🆕 [Stations.cs](https://rustlegacy.io/plugins/Stations.cs): puts the other plugins in the world. A merchant opens the shop, a crate
opens the cases, a guard signs players up for the arena: they walk up and press **E**.

Admins look at the ground, type `/station` (or **Stations** in the plugin menu) and click the plugin it opens. **Other command**
takes any command of a plugin, without the `/`: `info rules`. The station appears and its window opens. The **Placed** tab lists
them all; a click opens one again.

It stands in 3D on the right of the window and follows every change; nothing changes in the world until **Save**. Drag it to turn it.

| Tab | What it changes |
| --- | --- |
| **Look** | What stands there, with a picture of each: a person, a box, furniture, decor, or no body at all: **Sign only** or **Floating item** |
| **Body** | A person has a pose (idle, crouch, walk, run; aim and reload for soldiers, work and sleep for survivors), something in hand or nothing, and a survivor's clothes. An object has a size. Also where it faces, and whether it is on the map |
| **Sign** | Its name, a small line under it, its color (**Auto**: amber for money, red for fights, lime for games, white for the rest), a dark **plate** or the **text** alone, **above** the station or on its **front** (people carry it at their legs), the height of the letters, its place in every direction, the opacity of the plate and a halo |
| **Item** | An item that floats over it: the real one, turning or still, or its icon. Its size, its place and its speed |
| **Light** | A halo round the person or the object, seen within 40 m, and a colored light |

**Same style for all** gives the sign, the halo and the light of this station to every other.

**E** runs the command as the player who pressed it, with their rights. When its plugin is off, the station says "Closed for
now". Stations stay after a restart.

The 23 looks are in `plugins/config/Stations.json`. Add your own there, with a model of the game or of a sbox.game package, and
the heading it goes under (`Group`); its picture draws itself. Without a model and with `"Body": "None"`, `Item` is what floats there.
`Colors` holds the colors to choose from.

| Command | Who | Does |
| --- | --- | --- |
| `/station` | admins | Place one where they look, change it, move it or remove it |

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
| `void OnPlayerDisconnected( RustPlayer player )` | A player leaves, before their sleeper and inventory are saved. `player.Teleport( position )` here chooses where their sleeper lies (a plain `WorldPosition` does nothing: their machine is gone) |
| `string OnPlayerChat( RustPlayer player, string message )` | A player writes in the public chat (not commands or whispers). `null`: the line goes out as it is; `""`: it is blocked; another text goes out instead. Each plugin gets the text the previous one returned |
| `string CanRunCommand( RustPlayer player, string command, string[] args )` | 🆕 A player runs a plugin's command, typed or from a button, a menu or a key. Return a text to refuse it with that reason (no `/home` during a raid), `null` to let it run. `command` is in lower case, without the `/` |
| `string OnPluginCall( string method, string[] args )` | 🆕 Another plugin asks yours something, see **Plugins that work together** |

#### Combat, death and respawn

| Hook | When |
| --- | --- |
| `bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )` | A player is about to take damage. `false`: no damage. `true`: damage even with `rl_pvp 0`. `info.Attacker` is the GameObject that hit (null for the environment), `info.Amount`, `info.Weapon`, `info.Bone` |
| `void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )` | A player died. Their inventory is still full. `info` says who killed them, with what and where (`info.Position`) |
| `bool? CanDropDeathBag( RustPlayer player )` | `false`: no bag on death, the inventory is lost |
| `Vector3? OnPlayerRespawn( RustPlayer player )` | A player respawns. Return a position to replace the sleeping bag or the beach |
| `void OnPlayerRespawned( RustPlayer player )` | A player respawned, with the starting Rock, Bandage and Torch |
| `void OnZoneEnter( RustPlayer player, PluginZone zone )`, `void OnZoneExit( RustPlayer player, PluginZone zone )` | 🆕 A living player entered or left a zone of your plugin, on foot, in a vehicle or teleported; a death in the zone is an exit. Not called when they disconnect. See **Zones** |

#### Building, doors and placed objects

| Hook | When |
| --- | --- |
| `bool? CanBuild( RustPlayer player, ItemDefinition item, Vector3 position )` | A player is about to place an object or a building piece, before it leaves their inventory. `item.DisplayTitle` is its name (a custom item's too). `false`: refused (tell them why with `Reply`) |
| `void OnBuilt( RustPlayer player, GameObject placed )` | A player placed an object or a piece. `PlacedItem( placed )` tells what it is, `OwnerOf( placed )` whose |
| `bool? CanDamageBuilding( GameObject target, RustLegacy.DamageInfo info )` | A building piece or a placed object is about to take damage (bullets, melee, explosives). `false`: no damage |
| `void OnBuildingDestroyed( GameObject target, RustPlayer attacker, RustLegacy.DamageInfo info )` | 🆕 A building piece or a placed object is about to fall to damage. It is still whole: `PlacedItem( target )`, `OwnerOf( target )` and its position answer. `attacker` is null when it was not a player. Not called for what falls with it, for decay, nor for `Demolish` |
| `bool? CanUseDoor( RustPlayer player, GameObject door )` | A player opens or closes a placed door. `true`: they may, even locked (clan or friends' doors); `false`: they may not; `null`: owner, code and lock decide |
| `void OnDoorUsed( RustPlayer player, GameObject door, bool open )` | 🆕 A player just opened (`open`) or closed a placed door |
| `void OnAttack( RustPlayer player, ItemDefinition item )` | 🆕 A shot left (bullet, arrow) or a swing was made, hit or not, before its damage. Called for every bullet: keep it short |
| `void OnDeployableUse( RustPlayer player, GameObject deployable )` | A player picked the action of a custom placed object (`UseLabel`, see **Custom items**) |
| `void OnBotUse( RustPlayer player, HostileBot bot )` | A player picked the action of a human NPC (`UseLabel`, see **Human NPCs**) |
| `void OnPropUse( RustPlayer player, GameObject prop )` | 🆕 A player picked the action of a prop of your plugin (`SetPropUse`, see **Props, signs and texts in the world**) |
| `void OnPropDamaged( GameObject prop, RustPlayer attacker, RustLegacy.DamageInfo info )` | 🆕 A prop of your plugin with health (`SetPropHealth`) was hit. `PropHealth( prop )` is what is left; at 0 it goes away right after |

#### Gathering and crafting

| Hook | When |
| --- | --- |
| `int? OnGather( RustPlayer player, ItemDefinition item, int amount )` | A player gathers from ore, a wood pile, a tree or a carcass; `amount` is what fits in their inventory, and a full one does not call it. Return a number to replace `amount`, what the player gets (0: nothing); the ore, tree or carcass loses the same as without it. Each plugin gets the number the previous one returned |
| `bool? CanCraft( RustPlayer player, ItemDefinition item, int amount )` | A player starts a craft, before the resources are taken. `false`: refused |

#### Items

| Hook | When |
| --- | --- |
| `void OnItemAdded( RustPlayer player, ItemDefinition item, int amount )` | Items entered a player's inventory: picked up, taken from a box or a body, crafted, given, or the respawn kit. Not gathering (`OnGather`), not a move within the inventory, not the inventory found again when connecting |
| `bool? CanUseItem( RustPlayer player, ItemDefinition item )` | A player is about to eat, heal (themself or the player in front), study a blueprint or draw blood. `false`: nothing happens and nothing is used up |
| `void OnItemUsed( RustPlayer player, ItemDefinition item )` | After its effect: where a custom item gets an effect of its own. `IsItem( item, "id" )` tells which |
| `bool? CanHoldItem( RustPlayer player, ItemDefinition item )` | 🆕 A player takes an item in hand. `false`: it is put away at once, and the server refuses its shots and blows (no weapons in a town, a bow-only event) |
| `void OnBoxChanged( RustPlayer player, string id, List<WorldSave.SlotData> contents )` | 🆕 The contents of a box opened with `OpenBox` changed: save them here |

#### World

| Hook | When |
| --- | --- |
| `bool? CanSpawnAnimal( string kind, string species, Vector3 position )` | A zombie, mutant or animal is about to appear. `kind`: `zombie`, `mutant` or `animal`; `species`: "Wolf", "Fast Zombie"... `false`: it does not appear, its spawn point tries again later |
| `void OnAirdrop( SupplyCrate crate )` | A plane dropped a crate (it is still falling). `crate.WorldPosition` follows it; `crate.IsValid` turns false when it is gone |
| `void OnLootSpawned( string table, Vector3 position, List<LootDrop> drops )` | A loot table was rolled, before its box is filled: world crates, airdrops, animals' and mobs' bags, bots' stashes. Change `drops` (each a `LootDrop` with `Item` and `Amount`): remove, add, change. See **Recipes, loot and weather** |
| `void OnAnimalKilled( string kind, string species, Vector3 position, RustPlayer killer, DamageInfo info )` | 🆕 An animal, mutant or zombie was killed (stats, bounties). `kind` and `species` as in `CanSpawnAnimal`; a mob of `DefineMob` gives its own name. `killer` is null when it was not a player. In a script, write `RustLegacy.DamageInfo` |
| `void OnBotKilled( HostileBot bot, RustPlayer killer, DamageInfo info )` | 🆕 An AI survivor or an NPC was killed. `killer` is null when it was not a player |
| `void OnLootBagSpawned( LootSack bag )` | 🆕 A loot bag fell, already filled: a dead player's, a sleeper's, a mob's, a dropped item's pouch, yours. See **Loot bags** |
| `bool? CanLoot( RustPlayer player, GameObject container )` | 🆕 A player is about to open a container (box, crate, furnace, bag, trunk, sleeper) or pick up a dropped item. `false`: they cannot |
| `bool? CanDropItem( RustPlayer player, ItemDefinition item )` | 🆕 A player is about to throw an item on the ground. `false`: they keep it |
| `bool? CanBotTarget( HostileBot bot, RustPlayer player )` | 🆕 A bot (the game's or a plugin's) is about to go after this player: seen, heard, or who hit it. `false`: it ignores them |
| `bool? CanDamageBot( HostileBot bot, RustLegacy.DamageInfo info )` | 🆕 A bot is about to lose health. `false`: no damage, and it does not turn round |
| `bool? CanChangeWeather( string next )` | The weather is about to change to `"clear"`, `"rain"` or `"storm"`: a shower drawn by the game, the admin menu, `rl_rain`. `false`: it does not. A plugin's `SetWeather` always goes through |

#### Vehicles

See **Vehicles** below.

| Hook | When |
| --- | --- |
| `bool? CanEnterVehicle( RustPlayer player, Vehicle vehicle )` | A player is about to take a seat: the first free place of the car ("Enter": the wheel first, then the passenger places in order), or another place of the car they sit in (Ctrl and a number key). `player.Seat` already holds the place they take (0: the wheel), so a plugin can let people ride and keep the wheel. `false`: refused, they keep their place and get "You cannot drive this" (the wheel) or "You cannot sit here" |
| `void OnVehicleEnter( RustPlayer player, Vehicle vehicle )` | A player sat down, or moved to another place of the car: `player.Seat` is 0 at the wheel, 1 and up in a passenger place (`player.IsDriving` at the wheel) |
| `bool? CanExitVehicle( RustPlayer player, Vehicle vehicle )` | A seated player pressed the use key to get out. `false`: they stay, with "You cannot get out here" (a helicopter in the air). Death, a teleport, a disconnect, the vehicle removed or blown up always let them out |
| `void OnVehicleExit( RustPlayer player, Vehicle vehicle )` | A player left their seat, driver or passenger: the use key, death, a teleport, the vehicle removed or blown up |
| `bool? CanDamageVehicle( Vehicle vehicle, RustLegacy.DamageInfo info )` | A car is about to lose health: bullets, blows, explosions, and crashes (`info.Type` Generic, `info.Attacker` the driver who rammed). `false`: no damage. It comes before the server's PvP rule: shots at a driver hit the car (unless they come through a broken window: each of the Catamount's four windows has 60 health of its own, a hit on a window takes half from the car, and once a window is broken its riders take the shots that come through it; each of its four lamps breaks on one hit, which the car takes in full, and a broken headlamp no longer lights; an explosion breaks every window and lamp; a repair mends the windows and the lamps), even with `rl_pvp 0`, so on a PvP-off server this is where a plugin protects other people's cars |
| `void OnVehicleSpawned( Vehicle vehicle )` | 🆕 A new car is in the world (road, admin, plugin), its tank filled. Not for the ones read back from the save: they keep their settings |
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
| `AddCommand( "name", cmd => ..., "help", adminOnly, "args" )` | Chat command `/name`. `cmd.Player` typed it, `cmd.Args` holds the words after it, `cmd.Arg( 0 )` the first one in lower case ("" if missing). It shows in `/help` and in the chat's suggestions while typing, with `args` (for example `"join \| leave"`). A name of the game's own (`help`, `w`, `r`, `discord`) replaces that command and its other spellings (`/?`, `/commands`); `/report` always stays the game's |
| `After( seconds, () => ... )`, `Every( seconds, () => ... )` | Run code later, once or repeatedly |
| `Reply( player, text )`, `Broadcast( text )` | Chat line for one player, or everyone, starting with `[Name]`. Rich text: see below |
| `Puts( text )` | Line in the server console |
| `Players`, `FindPlayer( nameOrSteamId )` | Connected players |
| `Give( player, "M4", 1 )`, `GiveKit( player, "kevlar" )` | Items by their name in the admin menu; kits of the admin menu (`starter`, `kevlar`, `builder`, `raider`, `mining`, `research`, `medical`, `resources`). `Give` returns how many did not fit in the inventory (0: all given), so a shop can pay the rest back |
| `SetPlaying( player, true )`, `Playing( player )` | 🆕 A mini-game that puts inventories aside calls it when a player comes in, before `SaveInventory`, and with `false` when they leave. Until then `Give`, `CountItem`, `TakeItem` and `OpenBox` of the other plugins leave them alone (nothing fits, they carry nothing), so no prize is lost and no kit is sold. `Playing` is the name of that plugin, `""` for nobody's: do not count those kills |
| `CountItem( player, "Wood" )`, `TakeItem( player, "Wood", 500 )` | How many of an item a player carries; take some away (`false`, and nothing taken, if they have fewer) |
| `Notify( player, text, icon, seconds )` | A notice in the middle of the screen, like the game's own ("Door is now locked"). `icon`: a character or a [FontAwesome 4](https://fontawesome.com/v4/cheatsheet/) glyph (`"\uf155"` the dollar); `""` picks one from the text. Cards, banners, large texts, colours and sounds: see **Notices, HUD and minimap** |
| `SaveInventory( player )`, `RestoreInventory( player, saved )` | Copy an inventory and put it back. The copy can go in your data file |
| `ClearInventory( steamId )`, `ResetBlueprints( steamId )` | Empty a player's inventory (crafts under way are lost), or take them back to the blueprints everyone knows. Online or offline: when they are away, their save and their sleeper are changed. `false` if that SteamID never played on this world. With `PlacedBy` and `Demolish`, a fresh start for one player (see below) |
| `Respawn( player )` | Respawn a dead player now, without a sleeping bag. Called in `OnPlayerDeath`, they respawn as soon as their bag has dropped: no death screen, no corpse |
| `LookAt( player, target )`, `LookAt( player, point )` | 🆕 Turn a player's view to a `GameObject` (the head of a player or an NPC, the middle of anything else) or a point of the world. After a `Teleport`, it counts from where they arrive. On the island, a `Teleport` out of the sight of players who see them waits 3.5 s, the player standing still, so nobody learns where they went; `LookAt` and `Parachute` wait with it |
| `SetLook( player, yaw, pitch )` | 🆕 Turn a player's view to an angle in degrees; `pitch` is positive downwards, 0 by default |
| `IsAdmin( player )` | The host of a lobby, or an admin of the dedicated server (`admin` claim in `users.json`, or made admin from Admin > Players). Commands with `adminOnly` use it. The server owner can also reserve a whole plugin for admins (`rl_plugins_admin_only`, section 1) |
| `SetButton( player, "id", "label", "/command", key )`, `RemoveButton( player, "id" )` | A button in the player's inventory screen that runs a chat command. `key` 1 to 4 also binds it to **Server plugin key N** (0: no key; a key another plugin already took stays theirs). Same `id` again: the button is updated (its label can show a state, "Fly: ON") |
| `ShowMenu( player, menu )`, `CloseMenu( player )` | A window with buttons, see below |
| `Theme = "legacy"`, `AddTheme( theme )` | 🆕 The look of all your plugin shows, and a look of your own: see **Themes** |
| `AddTile( tile )` | 🆕 A tile in everyone's plugin menu (P), see **The plugin menu, the map and the players** |
| `SetTilePlace( position )` | 🆕 Where your plugin happens: its tile's icon on everyone's map, a click runs its command. `null` removes it |
| `AddPlayerAction( "Duel", "/duel {id}", "sports_kabaddi", adminOnly )` | 🆕 An entry in the menu of **E** held on a player; `{id}` becomes their SteamID |
| `RunCommand( player, "/shop" )` | 🆕 Run a plugin's command as this player, with their rights. `false` when no running plugin has it |
| `Tiles( player )` | 🆕 The tiles this player sees, from every plugin (Stations lists them) |
| `SetFly( player, on )` | Fly like an admin (it stops at death). `player.IsFlying` tells the state |
| `SetFrozen( player, on )` | Freeze a player: they cannot walk or jump, they can still look, shoot and talk (jail, AFK check, an admin's freeze). `player.IsFrozen` tells the state. Released when the plugins restart |
| `SetGhost( player, on )` | 🆕 A pale, see-through body that nothing hurts and bots ignore: the wait before a fight. What they hold is up to you. Over when they change room and when the plugins restart |
| `HoldSlot( player, 1 )` | 🆕 They take slot 1 to 6 of their belt in hand: a kit given with the gun already out. 0: hands empty |
| `FitMod( player, "Holo sight" )` | 🆕 Put an attachment (`Holo sight`, `Laser Sight`, `Silencer`, `Flashlight Mod`) on every gun a player carries: a kill streak |
| `ClearArrows( player )` | 🆕 Take out the arrows stuck in a player, lost: the end of a round. Going in and out of a game that puts their things aside already does it |
| `SetMovement( player, speed, jump, gravity )` | 🆕 Multiply a player's speed, jump height and gravity (each 1 by default, 0.1 to 5): a low-gravity arena, a runner class. The server's movement check follows. Back to 1 when the plugins restart |
| `SetStatus( player, "id", "RAID BLOCK", "#ff5a4d", "gavel" )`, `RemoveStatus( player, "id" )` | 🆕 A plaque above HEALTH and FOOD, with the game's own BLEEDING and COLD: text, color and icon. Same `id` again: replaced |
| `Kick( player, reason )` | 🆕 Kick a player with that reason. `false` for the host and the admins, who stay |
| `OpenBox( player, "id", "Backpack", slots, contents )`, `CloseBox( player )` | 🆕 Open a box of their own to a player, wherever they are, beside their inventory: 1 to 40 slots. See **Backpacks and plugin boxes** |
| `CallAirdrop( position )` | 🆕 Send the airdrop plane, its crates falling near that point (20 m); without a position, somewhere at random like the game's own |
| `SetChatTag( player, "[VIP]", "#ffcc00", "star", "Supporter" )` | A tag before the player's name in the public chat, for everyone (a group, a clan), with an optional icon before it: the name of a [Material icon](https://fonts.google.com/icons) (`"star"`, `"verified"`, `"gavel"`), in the tag's color, or an image address (see **Images**). Admins already have a shield; an icon replaces it. The last value is the icon's tooltip, the tag by default; give one to a tag that is just an icon: `SetChatTag( player, "", "#ffcc00", "star", "VIP" )`. `""` for both removes it. Each plugin has its own tag; the first three show. Removed when the plugins restart: set it again in `OnLoaded` and `OnPlayerConnected` |
| `SetHudText( player, "id", text, corner, image )`, `RemoveHudText( player, "id" )` | Rich text on the player's HUD, in a corner: `topleft`, `top`, `topright` (default) or `right`, with an optional image above it (see **Images**). Same `id` again: replaced. Update it from a timer (`Every`) to show a score or a distance |
| `SetHudBar( player, "id", text, fraction, "#ccff00", corner )` | Like `SetHudText`, with a progress bar under the text: `fraction` from 0 to 1 (a capture, a countdown, a gauge). `RemoveHudText` removes it |
| `SetMarker( player, "id", position, label, icon, color, inSight )`, `RemoveMarker( player, "id" )` | A marker on a point of the world: its label and ground distance float over the point (at the screen's edge when it is out of view), with a flag on the map (G) and on the compass. The label shrinks with the distance, to 65 % at 200 m. `icon` and `color` (optional) replace the flag and its colour. `inSight` (optional, `false`): with `true`, the label only shows on screen while the player really sees the point, in their view with nothing in front of it; the map and the compass still show it. Same `id` again: moved |
| `CreateTeam( players )` | 🆕 Put these players in a new team of the game, led by the first; each leaves their old team. `false`, and nothing changes: teams are off (`rl_team_size`) or there are more players than its limit |
| `AddToTeam( player, mate )` | 🆕 Put a player in the team of `mate` without an invitation. `false`: teams are off or that team is full |
| `TeamOf( steamId )`, `LeaveTeam( steamId )`, `DisbandTeam( steamId )` | 🆕 SteamIDs of a player's team, the leader first (empty: no team); take a player out; end their whole team. They also work for offline players |
| `SetGlow( player, "id", target, glow )`, `RemoveGlow( player, "id" )` | 🆕 A glowing outline round a `GameObject` (a player, a bot, an animal, a car, a bag) that only `player` sees: `new PluginGlow { Color = "#ff3030", ThroughWalls = true }`. `Opacity` (1), `Fill` (color over the body, 0), `Width` (0.25, up to 2), `ThroughWalls` (off), `Meters` (from how far it shows, 0: any distance). It shows only where the target is loaded for that player |
| `Meters( a, b )`, `Compass( from, to )`, `MapCell( position )` | Ground distance in meters; direction on the game's map ("north-east"); map square ("F7") |
| `ItemImage( "M4", white )` | 🆕 The picture of a weapon or tool seen from the side, its whole length, muzzle to the right, for the `Icon` of a notice, a HUD block or a map icon; `white` (optional, `false`): with `true`, a white shape. Another item: its inventory icon. `""` when there is no such item. An icon is square: widen it with `IconCss = "width: 120px"` |
| `FindPlace( "factory" )` | 🆕 A place of the map by the start of its name (Big Rad Town, Factory Radtown, Small Rad Town, Tanks, Hangar), in the middle of its buildings, on the ground; `null` when there is none |
| `PlaceNames` | 🆕 The names of those places |
| `FreeSpot( center, meters )` | 🆕 A random point around `center` where a player can stand: the island's ground under the open sky, nearly flat, out of the water, nothing in the way. `null` when none was found |
| `RegisterPermission( "kits.vip" )` | Declare a permission of your plugin (listed by `rl_perm list`) |
| `HasPermission( steamId, "kits.vip" )` | May this player use it? Admins may use everything |
| `InGroup( steamId, "vip" )`, `GroupsOf( steamId )`, `AllGroups` | Groups of a player, all groups |
| `CreateGroup( "vip", parent )`, `AddToGroup( steamId, "vip" )`, `RemoveFromGroup( ... )` | Manage groups (saved at once) |
| `GrantPermission( groupOrSteamId, perm )`, `RevokePermission( ... )` | Manage permissions |
| `PlayerCount`, `MaxPlayers` | Players connected and slots of the server |
| `LoadConfig<T>()` | Settings from `plugins/config/<Name>.json`, written with `T`'s defaults the first time; a file that does not read (a typo) is left as it is and the defaults are used until it is fixed |
| `SaveConfig( config )` | Write the settings back (an admin changed them in game) |
| `LoadData<T>()`, `SaveData( data )` | Your data in `plugins/data/<Name>.json`, kept across restarts: scores, positions, each player's settings (Airdrop keeps what every player chose to see). `T` is a class of your file with properties `{ get; set; }`; lists and dictionaries work |
| `SaveWorldSoon()` | Write the world save in 2 s instead of at the next autosave (up to 60 s; at most one such save every 10 s): call it after moving items between a player's inventory and your data file (a deposit, a backpack), or a crash in between would copy or lose them |
| `Scene`, `Name` | The server's scene, and the plugin's name |

Building pieces and placed objects (boxes, doors, fires, beds, custom objects) are `GameObject`s; these helpers read and
change them without knowing the game's classes:

| Helper | Does |
| --- | --- |
| `Aimed( player, meters )` | What the player looks at, within `meters` (4 by default): a placed object, a building piece, a player or an animal; null if nothing |
| `Aim( player, meters )` | 🆕 The same within 100 m by default, with where: `aim.Target`, `aim.Kind` (`"player"`, `"bot"`, `"animal"`, `"vehicle"`, `"object"`, `"building"` or `"world"`: ground, rock, tree, prop), `aim.Point` (the point hit), `aim.Normal` (the way its surface faces), `aim.Meters`; null if nothing |
| `OwnerOf( placed )` | SteamID of who placed an object, or of who started a building for one of its pieces; `""` otherwise |
| `PlacedItem( placed )` | The item a placed object or piece is made of (`.DisplayTitle`, `.Title`), a custom item's too; null otherwise |
| `IsItem( placed, "id" )` | Is this placed object or piece your custom item `id`? |
| `PlacedBy( steamId )` | Every object a player placed and every piece of their buildings |
| `Demolish( placed )` | Destroy an object (its contents fall in a bag) or a piece (and what rested on it). Nothing is given back: `Give( player, PlacedItem( placed ).DisplayTitle )` first to refund it |
| `SetDoor( door, open )` | 🆕 Open or close a placed door, whatever its lock. `false` if it is not a door |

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

### Zones

🆕 A zone is a part of the island your plugin watches: an arena, a hill, a safe zone, a checkpoint. Sizes are in meters.

```csharp
var arena = AddZone( "arena", center, 40f );   // round, 40 m around the centre
arena.Wall = "#ff2020";                        // a red wall, seen up close
arena.Solid = "both";                          // nobody walks in or out

public override void OnZoneEnter( RustPlayer player, PluginZone zone )
{
	if ( zone.ZoneId == "arena" ) Reply( player, "Fight!" );
}
```

| Helper | Does |
| --- | --- |
| `AddZone( "id", center, radius, height )` | 🆕 A round zone. `height` counts above and below the centre, 50 by default. Same `id` again: moved |
| `AddBoxZone( "id", center, length, width, height, yaw )` | 🆕 A box, `length` along its `yaw` |
| `FindZone( "id" )`, `RemoveZone( "id" )` | 🆕 Your zone (null if there is none); take it away |

| `PluginZone` | |
| --- | --- |
| `ZoneId` | The id you gave it, for the hooks |
| `Players`, `Contains( position )` | The living players inside now; is a point inside? |
| `Radius`, or `Length` and `Width`; `Height` | Change them at any time: a circle that closes in |
| `Wall` | The color of its wall, `"#ff2020"`; empty (the default): no wall. Its stripes scroll, and it goes from invisible to nearly opaque as you walk up to it |
| `WallStyle` | `"stripes"` (default), or `"grid"`: thin glowing threads with dots where they cross, see-through. Only the part of the wall near the player shows |
| `WallDistance`, `WallSpeed` | Meters from which the wall starts to show (15), meters per second its stripes scroll, or how fast the threads of a grid sway (0.6) |
| `Gas` | The color of a toxic gas all around the zone, `"#7d9c32"`; empty (the default): none. The zone stays clear; in the gas you see about 4 meters. It rises `Height` meters above the centre. It only blinds: your plugin does the harm |
| `MapColor` | 🆕 The color of its outline on the minimap and the G map, `"#rrggbb"`; empty: its wall's or its gas's, on the minimap only |
| `GasDepth` | Meters of gas past the edge; 0 (the default): the whole island. Give it a depth when other players live there; in a [room](#rooms) only its players see it |
| `Shrink( radius, seconds )` | A round zone closes to `radius` meters, evenly, in that time (or opens) |
| `Solid` | `"in"`: who is inside stays in. `"out"`: who is outside stays out. `"both"`. Empty (the default): everyone walks through. Only a `Teleport` or a respawn changes side. A driver who crosses is put back on foot. The wall has no top, and bullets go through it. Admins who fly cross it |
| `NoRadiation` | `true`: no radiation reaches the players inside (a fight in a rad town) |
| `NoDamage` | `true`: nobody in it is hurt by a player, a bot or an animal, nor hurts anybody, sleeping players included, and what is built or parked in it takes no damage. Falls, hunger and cold still hurt. A plugin's `CanTakeDamage` or `CanDamageBuilding` that answers goes first |
| `NoBuild`, `NoMobs` | `true`: only admins build in it; no animal, zombie or mutant appears in it |
| `Allow( player, true )` | Let one player walk through the solid wall, or not any more (`false`) |

A gas that closes in from 100 to 10 meters in 3 minutes, and hurts who stays in it:

```csharp
var safe = AddZone( "safe", center, 100f );
safe.Gas = "#7d9c32";
safe.Shrink( 10f, 180f );
Every( 1f, () =>
{
	foreach ( var p in Players )
		if ( !p.IsDead && !safe.Contains( p.WorldPosition ) )
			p.TakeDamage( new RustLegacy.DamageInfo( 5f, RustLegacy.DamageType.Generic ) );
} );
```

Zones go away when the plugins restart and are not saved: add them in `OnLoaded`. The hooks `OnZoneEnter` and `OnZoneExit`
only get your own zones. [KingOfTheHill.cs](https://rustlegacy.io/plugins/KingOfTheHill.cs) is an example.

### Rooms

🆕 A room is a part of the game that only its players see. A match in a room takes place on the real map, and survival goes on
in the same spot: neither side sees, hears, hits or bumps into the other. Open as many as you need (999 at most), even
all in the same place. A plugin without rooms changes nothing: everyone is on the island.

```csharp
// /fight: two players, one gun each, nothing lost
void Fight( RustPlayer a, RustPlayer b, Vector3 place )
{
	var room = CreateRoom( "Fight" );
	if ( room == null ) return;
	var wall = room.AddZone( "wall", place, 30f );
	wall.Wall = "#ff2020";
	wall.Solid = "in";
	foreach ( var p in new List<RustPlayer> { a, b } )
	{
		if ( !room.Add( p, aside: true ) ) continue;   // the game keeps what they had
		var spot = room.FreeSpot( place, 25f );
		p.Teleport( spot == null ? place : spot.Value );
		Give( p, "P250" );
		Give( p, "9mm Ammo", 40 );
	}
	After( 120f, () => room.Close() );   // both are back where they were, with their things
}
```

[Arena](#arena), [Duel](#duel), [CaptureTheFlag](#capturetheflag), [LastStanding](#laststanding), [Horde](#horde),
[PropHunt](#prophunt) and [Race](#race) all work this way: their code is the best example.

#### Open, enter, leave

| | |
| --- | --- |
| `CreateRoom( "Title" )` | 🆕 A new room, closed when the plugins restart. `null` when 999 are open |
| `RoomOf( player )`, `RoomOf( thing )` | 🆕 The room of a player or an object, another plugin's too; `null` on the island. |
| `room.Add( player, aside: true )` | The player comes in, where they stand: `Teleport` them next. `false`, and nothing changes: dead, in a vehicle, in another plugin's room... |
| `room.Remove( player )` | Back on the island, where they were |
| `room.Close()` | Everyone goes back, and all that was born in the room is gone |
| `room.Players`, `room.Has( player )`, `room.IsOpen`, `room.Id`, `room.Title` | Who plays in it (the dead and the fallen too, not those who came to watch) |
| `room.Broadcast( text )`, `room.NotifyAll( notice )` | A chat line or a notice for everyone in it |

🆕 **`aside: true`** is for a game with its own gear. What the player carries, their health and their hunger are put aside, and they
come in with empty hands and full health. They get everything back however they leave: end of the game, death,
disconnection, plugin removed, server crash. Nothing they carried in the room comes out with them. No need for `SetPlaying`,
`SaveInventory` or `RestoreInventory`. Their maximum health and calories are Legacy's meanwhile (100 and 3000): what
`SetMaxHealth` gives them waits for the end. They research nothing and learn no blueprint there. Without `aside` they keep
their inventory on both sides.

#### What is in a room

🆕 The helpers that make things exist on the room too, with the same arguments: `SpawnProp`, `SpawnText`, `SpawnSign`, `SpawnBot`, `SpawnMob`,
`SpawnVehicle`, `SpawnLootBag`, `AddZone`, `AddBoxZone`, `FindZone`, `RemoveZone`, `FreeSpot`, `PlaySound`. What comes from someone or
something of a room stays in it: a bag, a corpse, an arrow, a grenade, a dropped item.

The terrain, the trees and the buildings of the map are there for everyone. The players' bases, their cars and the island's animals are not.

Your hooks about the world (damage, deaths, building, gathering, loot, vehicles) are called for the island and for your own rooms,
not for another plugin's. `public override bool HearsRooms => true;` hears them all (a log, an anticheat).

| | |
| --- | --- |
| `room.SetHour( 12f, true )`, `room.SetWeather( "storm" )`, `room.ResetSky()` | The room's own time and weather (`"clear"`, `"rain"`, `"storm"`); without them, the island's |
| `room.SetSky( options )`, `SkyFields()` | 🆕 Let the creator pick: add `SkyFields()` to your game's `Fields` (time of day, frozen or not), then `SetSky` with the `options` you receive. `SetSky( null )`: the day, frozen |
| `PlaceField( places, value, vote )`, `PickPlace( options["place"], places )` | 🆕 Let the creator pick the place: a field with `Random`, your `places` (a `List<string>`) and, if `vote`, `Vote`; `value`: the first choice. `PickPlace` gives the place picked, or one at random |
| `new PlaceVote( places )`, `ShowVote( player, vote, "/mygame vote" )` | 🆕 3 of the places to vote for while a match waits. A click runs `/mygame vote 2`: pass the number to `vote.Cast( player.SteamId, number )`. `vote.Winner( steamIds )`: the place with the most votes of those players, a random one if tied |
| `room.Dress( center, meters, scenes, props )` | 🆕 Fills a place with small scenes of objects, their back to the walls, outdoors and in the buildings, up to that many objects (200). One scene: `"pallet 1.2 0; barrelred 0.8 0.4 30 0.19"`, for each object its model, meters from the wall, meters along it, degrees, and height on the one before it. Returns the props |
| `room.SetGrass( false )` | 🆕 No grass for anyone in the room, whatever their own options; `true`: everyone sees it; `null`: their option |
| `room.NoWear = true` | 🆕 Nothing its players carry wears out |
| `room.EndlessAmmo = true` | 🆕 Reloading and shooting arrows take nothing from the inventory. A player still needs at least one round of the right kind |
| `room.Building = true` | Players build and place things in it, with the island's rules. Otherwise only explosives can be placed |
| `room.SpawnBase( "SOLO 2x1", position, yaw, metal, owner )` | A ready-made base of the admin menu (`SOLO 2x1`, `DUO 2x2`, `CLAN 3x3`) |

#### Watch a game

| | |
| --- | --- |
| `room.Watch( player )` | They watch: no body, no action. Click: next player, right click: through their eyes, wheel: distance. A fallen player does it 2 seconds after their death; someone from the island comes in to watch and leaves with **E** |
| `room.Unwatch( player )` | A fallen player plays again; someone from the island goes back |
| `room.Watchers` | Who watches |
| `room.WatchFly = zone` | They may also fly freely inside this zone |
| `room.Cameras.Add( new WatchCamera( position, pitch, yaw ) )` | Fixed views, after the players |
| `bool CanWatch( RustPlayer watcher, RustPlayer target )` | 🆕 Hook. `false`: this watcher cannot look at this player (a fallen player who should only follow their own team) |

🆕 Watchers only talk to each other, by voice and in the chat.

#### Teams and chat tabs

```csharp
var red = room.AddTeam( "Red", "#e04a3f" );
red.Add( player );           // red name, teammates on the map, no friendly fire
red.Score++;                 // yours: the game does not touch it
red.Channel.Say( "Defend!" );
```

🆕 It replaces the player's own team while they are in the room. `red.Members`, `red.Has( player )`, `red.Remove( player )`, `room.TeamOf( player )`,
`room.Teams`; `AddTeam( name, color, true )` lets teammates hurt each other. 🆕 `red.Add( bot )` takes an NPC of the room in too: its teammates
see it like a player of the team (`Members` only lists the players).

A room has its **Room** tab in the chat (`room.Channel`). `CreateChannel( "Staff", "#ffaa00" )` opens a tab of your own, outside rooms too, that only its
members read: `Add( player )`, `Remove( player )`, `Members`, `Say( text )`, `Close()`. Hook `string OnChannelChat( RustPlayer player, string channel, string message )`:
like `OnPlayerChat`, for a line of one of these tabs. Never copy it to the public chat.

#### Loot, airdrops, planes and parachutes

| | |
| --- | --- |
| `room.Populate( center, meters )` | The room lives like the island in this circle: the crates and barrels of its buildings, its animals, zombies, ores and wood piles appear and come back. Call it each time the room opens. Every animal costs the server: 350 m for a match, not the whole island |
| `room.CallAirdrop( near )` | A supply plane for this room, on the ground in about 2 minutes. A Supply Signal thrown in the room does the same |
| `SpawnPlane( over, meters, yaw, speed )` | 🆕 A plane for passengers. It comes from 300 m away and crosses this circle 300 m up, at `speed` meters per second (40). `room.SpawnPlane` for a room |
| `Board( player, plane )` | 🆕 The player flies in it. **Space** jumps once over the circle; at its end they jump by themselves |
| `Parachute( player )` | 🆕 They fall from where they are: `Teleport` them up in the air first. Free fall, then **Space** opens the parachute, or it opens 90 m above the ground. They steer, can be shot, and land unhurt |
| `Parachute( bot, plane.Exit, landing )` | 🆕 An NPC jumps from there and lands on that spot of the ground (150 m away at most, `room.FreeSpot`). It does nothing else until then (`bot.Parachuting`), but can be shot |
| `player.Parachuting`, `player.Aboard` | Still in the air; still in the plane |

#### Saved rooms, and a second island

🆕 `OpenSavedRoom( "name", "Title" )` opens a room that comes back as it was: bases, boxes and what is in them, cars, felled trees, time. Open it
in `OnLoaded`. Its bags, bots and props are not saved. `room.Save()` saves now, otherwise it goes with the world save, and a wipe erases it.
`DeleteSavedRoom( "name" )` erases it yourself.

- **`keep: true`**: it stays after a wipe. Survival items left in its boxes stay too, so players can carry things over a
  wipe: keep it for rooms entered with `aside`.
- **`lives: true`**: a second island. Each player has another life there, with its own inventory, health, place and sleeping
  bags. `Add` takes them to it, `Remove` brings them back to the first one. Who disconnects there sleeps in both, and comes back
  there. Blueprints are shared, and so is what plugins keep per player (Economy's money): Home, Backpack, Recycler and Outpost
  refuse in a room, do the same with a command that gives or stores items. `Add` refuses to go straight between it and another room: `Remove` first.

[SecondIsland.cs](https://github.com/rustlegacyio/rustlegacy-plugins/blob/main/examples/SecondIsland.cs) is a complete example, reached by
parachute.

### The Games window

🆕 `/games` lists the mini-games of the server: play, join a match, watch one, create yours, public or on invitation. Yours takes four steps:

```csharp
public override void OnLoaded()
{
	AddCommand( "tag", cmd => ShowGames( cmd.Player ), "Tag" );
	ListGame( new PluginGameInfo { Title = "Tag", Command = "tag", Icon = "directions_run", Description = "Do not get caught." } );
}

public override List<PluginMatch> Matches( RustPlayer player )
{
	var list = new List<PluginMatch>();
	foreach ( var g in _games )   // your own list
		list.Add( new PluginMatch { Id = g.Id, State = "playing", Players = g.Room.Players.Count, MaxPlayers = 10, Inside = g.Room.Has( player ), Room = g.Room } );
	return list;
}

public override void OnMatchCreate( RustPlayer player, Dictionary<string, string> options, bool isPrivate ) { /* open a room, then bring them in */ }
public override void OnMatchJoin( RustPlayer player, PluginMatch match ) { /* bring them into match.Id */ }
public override void OnMatchLeave( RustPlayer player ) { /* take them out */ }
```

| | |
| --- | --- |
| `ListGame( game )` | 🆕 Puts your game in the window. `Fields`: what the creator picks (like a menu's fields), received in `options`. `Pages`: more buttons (ranking, settings). `PlayersCreate = false`: only admins create. `MaxMatches`: 8. `QuickPlay = false`: no Play button |
| `ShowGames( player )` | 🆕 Opens the window on your game |
| `PlayGame( player )` | 🆕 Into the fullest public match, or a new one |
| `CannotPlay( player )` | 🆕 Why they cannot come in now (dead, in a vehicle, in another game, in a fight less than 30 seconds ago, raid blocked), `""` when they can. Ask it before you bring someone in |
| `PluginMatch` | `Id` (one word, never used twice), `Mode`, `Place`, `State`, `Players`, `MaxPlayers`, `Closed`, `Private`, `Inside`, `Ask` (a question before joining: a stake), `Room` (for the Watch button) |
| `void OnMatchWatch( RustPlayer player, PluginMatch match )` | 🆕 Hook. Someone wants to watch; by default they do |

A private match should give no prize and no ranking: friends could farm them.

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
| `Wide` | 🆕 A large window with the tabs down its left side: a server's main menu, a shop |
| `Icon`, `Color` | An icon beside the title, and the color of the window: the line under its title, the lit tab, notes, bars |
| `Stats` | Figures in a row at the top: `new PluginMenuStat { Label = "Kills", Value = "128", Icon = "my_location", Color = "#9be15d" }` |
| `Fields` | 🆕 A form, see **Forms** |
| `Tabs` | `PluginMenuButton`s in a row of tabs under the title, the `Selected` one lit. A tab runs its command like a button: answer it with the window of that tab |
| `SubTabs` | 🆕 A second row of tabs, above the page. In a `Wide` window `Tabs` are the left column and `SubTabs` the row along the top: sections on the left, the parts of the open one on top. Same buttons as `Tabs`: send both lists each time, with the `Selected` one lit in each |
| `Buttons` | `PluginMenuButton`s, small buttons side by side (see below) |
| `Grid` | The buttons become tiles, a big icon above the label and the note: a shop |
| `Search` | A search box that filters the buttons by label or group (long lists) |
| `Input` | A text field with this placeholder (`"Amount"`). What the player types replaces `{input}` in the command of the button they click: `"/pay 7656... {input}"`. Only letters, digits, spaces and `. , ' _ -` go through, and a button with `{input}` does nothing while the field is empty. Check it in your command like anything a player types |
| `PageSize` | 🆕 Buttons per page, with arrows under them; 0 (default): the list scrolls |
| `Footer` | A line at the bottom of the window (rich text): a balance, a hint |
| `Preview` | 🆕 A `PluginPreview`: a 3D view on the right of the window, which the player drags to turn (see **3D preview**) |
| `Changed` | 🆕 A command run each time the player changes a field, with the same `{Id}` as the buttons: answer it with `UpdatePreview` |
| `Opacity` | 🆕 How solid the window is, 0.4 to 1 (default). A player who chose their own with the drop button keeps it |
| `KeepOpen` | The window stays open after a click (Give uses it to give several items). Send the menu again to refresh it |
| `Refresh` | 🆕 `true`: only updates this window if the player still has it open, so a timer never opens it over something else |
| `Reel` | 🆕 A `PluginReel` at the top of the window. A `ShowReel` with the same `Title` then runs inside the window (see **Cases and slot machines**) |

| `PluginMenuButton` | |
| --- | --- |
| `Label`, `Command` | Text (rich text) and the chat command a click runs. Without a command it is a line to read, drawn flat: a rank, a reward, a rule |
| `Item`, `Image` or `Icon` | Its icon: an item's (`"M4"`), an image address (see **Images**), or a [Material icon](https://fonts.google.com/icons?icon.set=Material+Icons) (`"home"`) |
| `Group` | Heading: consecutive buttons with the same group sit under it |
| `Description` | A smaller second line under the label; the button then takes the whole row |
| `Note` | Text on the right (in tiles: under the label), in the plugin colour: a price, a delay |
| `Tooltip` | Shown when the mouse is over it |
| `Disabled` | Greyed out, a click does nothing: too expensive, locked. Its note stays readable to say why |
| `Color` | A coloured edge (`"#ffd700"`): a rarity, a team, a danger |
| `Selected` | Highlighted: the current choice |
| `Bottom` | 🆕 Stays in a row at the bottom of the window while the rest scrolls: **Save** under a long form. Only its icon and label show |
| `Bar` | 🆕 A progress bar at the bottom of the button, filled from 0 to 1: a quest, an experience level |
| `Wait` | 🆕 Seconds before it can be clicked: the button counts them down by itself and lights up at 0 (a kit, a daily reward). Check the time in your command all the same |

[Economy.cs](https://rustlegacy.io/plugins/Economy.cs) uses all of them: tabs, a grid with prices and greyed tiles, a
search, a sell list with descriptions and coloured edges, figures, a form, notices with sounds and a HUD bar.

#### Forms

🆕 `Fields` puts a form in a window. Each field has an `Id`; `{Id}` in a button's command becomes what the player set, always as
**one** word of `cmd.Args`, spaces included and even when it was left empty (`""`).

```csharp
var menu = new PluginMenu { Title = "New kit", Icon = "edit" };
menu.Fields.Add( new PluginMenuField { Id = "name", Label = "Name", Placeholder = "VIP kit" } );
menu.Fields.Add( new PluginMenuField { Id = "item", Label = "Item", Type = "item", Value = "M4" } );
menu.Fields.Add( new PluginMenuField { Id = "wait", Label = "Minutes", Type = "slider", Min = 0, Max = 120, Step = 5, Value = "30" } );
menu.Buttons.Add( new PluginMenuButton { Label = "Save", Icon = "check", Command = "/kitsave {name} {item} {wait}" } );
ShowMenu( player, menu );   // /kitsave: cmd.Args[0] is the name, cmd.Args[1] the item, cmd.Args[2] "30"
```

| `PluginMenuField` | |
| --- | --- |
| `Id`, `Label`, `Hint` | Its name in the commands; the text beside it; a smaller line under that |
| `Type` | `text` (default), `number`, `toggle` (`"1"` or `"0"`), `choice` (buttons, one of `Options`), `slider`, `item` (a grid of icons with a search: the items of `Options`, or every item of the game) |
| `Value` | What it starts with |
| `Options` | The choices of `choice` and `item` |
| `Pictures` | Of a `choice`, a `PluginPreview` (see 3D preview) for each option: a small picture of it left of the name, in columns |
| `Groups` | Of a `choice`, a heading for each option; options in a row with the same one share it |
| `Min`, `Max`, `Step` | The slider's ends (0 and 100) and its step (1) |
| `Placeholder` | Grey text of an empty `text` or `number` field. On an `item` field, what an empty one says (`"None"`): the player can then clear it |

Only letters, digits, spaces and `. , ' _ -` go through, 64 characters at most. A player can send anything by typing the command
themself: check every value.

#### 3D preview

🆕 `Preview` shows a model or a person on the right of the window, the same at night. With `Changed`, it follows the form:

```csharp
menu.Preview = new PluginPreview { Body = "Survivor", Wears = new List<string> { "Kevlar Vest" }, Sign = new PluginSign { Text = "Guide", Person = true } };
menu.Changed = "/guide try {name}";   // sent shortly after the last change
ShowMenu( player, menu );
// in /guide try: shows the new name, saves nothing
UpdatePreview( player, new PluginPreview { Body = "Survivor", Sign = new PluginSign { Text = cmd.Args[1], Person = true } } );
```

| `PluginPreview` | |
| --- | --- |
| `Model` | A model of the game, of a sbox.game package or `mount://`, as in `SpawnProp`. Empty: a person |
| `Scale` | Size of the model, 1 by default |
| `Body`, `Wears` | `Survivor`, `Soldier` or `Pilot`, and the armor a survivor wears. `None`: nobody, only the sign and the item |
| `Pose`, `Holds` | As for a `PluginBot` |
| `Sign` | The `PluginSign` it carries, or `null` |
| `Item` | The `PluginFloat` over it, or `null` |
| `Light` | Color of a light on it (`"#ff3030"`); empty: none |

[Stations.cs](https://rustlegacy.io/plugins/Stations.cs) uses it, and [Cases.cs](https://rustlegacy.io/plugins/Cases.cs) turns the best prize of a case.

#### Back and forward

🆕 When a click opens another menu (another `Title` or tab), arrows appear beside Close to go back and forward. They show the old
window as it was and run no command: check prices and rights in your commands, as always.

Buttons, menus, HUD texts, glows and markers are removed when the plugins restart: set them again in `OnLoaded` (for the players already there)
and `OnPlayerConnected`.

#### The plugin menu, the map and the players

🆕 Three ways to reach a plugin without typing, all set once in `OnLoaded`:

```csharp
public override void OnLoaded()
{
	AddCommand( "race", OnRace, "Join the race" );
	AddCommand( "gift", OnGift, "Give a flower to a player", false, "<player>" );
	AddTile( new PluginTile { Label = "Race", Command = "/race", Icon = "flag", Category = "Play", Description = "Join the next race" } );
	AddPlayerAction( "Give a flower", "/gift {id}", "local_florist" );
}

// asked every 5 seconds while the menu is open: keep it short
public override string TileNote( RustPlayer player ) => _racers.Count > 0 ? $"{_racers.Count} racing" : "";

void Start( Vector3 line ) => SetTilePlace( line );   // on everyone's map; SetTilePlace( null ) when it ends
```

| `PluginTile` | |
| --- | --- |
| `Label`, `Icon`, `Description` | Its name, its icon and its tooltip |
| `Command` | The chat command a click runs: it should open a window |
| `Category` | Its heading: `Play`, `Money`, `Fights and raids`, `Bases and friends`, `World`, `Server`, or your own |
| `AdminOnly` | Only admins see it, under Admin |

A plugin without a tile still gets one, which lists its commands. A command that a tile, an icon or a player action runs is
checked like a typed one: verify everything in it (`FindPlayer` takes the SteamID of `{id}`).

### Notices, HUD and minimap

🆕 Everything here is set for one player at a time, and goes away when the plugins restart: set it again in `OnLoaded` (for the
players already there) and `OnPlayerConnected`.

An icon is always one of these: a [Material icon](https://fonts.google.com/icons?icon.set=Material+Icons) (`"flag"`), a
FontAwesome 4 glyph (`""`), an item's name (`"M4"`) or an image address (see **Images**).

| Helper | Does |
| --- | --- |
| `Notify( player, notice )`, `NotifyAll( notice )` | 🆕 Show a `PluginNotice` to a player, or to everyone |
| `CloseNotice( player, "id" )` | 🆕 Remove the notice of that `Id` before its end |
| `SetHud( player, "id", block )`, `RemoveHud( player, "id" )` | 🆕 A `PluginHudBlock` anywhere on the screen. Same `id` again: replaced |
| `SetHudStyle( player, "part", css )` | 🆕 Restyle a part of the game's own HUD; `""` gives it back its look |
| `SetHudWord( player, "word", text )` | 🆕 Change a word of the HUD: `health`, `food` or `rads`; `""` gives it back |
| `SetMinimap( player, map )`, `RemoveMinimap( player )` | 🆕 Give the player a `PluginMinimap`. One per player: call it again to change it |
| `SetMapIcon( player, "id", position, icon )`, `RemoveMapIcon( player, "id" )` | 🆕 A `PluginMapIcon` on the player's minimap and map (G) |
| `SetCompass( player, true )` | 🆕 Show (`true`) or hide (`false`) this player's compass; `null`: as the server (`rl_compass`). It shows the markers of `SetMarker` and the icons with `OnCompass` |
| `ShowReel( player, reel )` | 🆕 A draw played on the player's screen: a case that opens, a slot machine. See **Cases and slot machines** |
| `SetMapIcon( player, "id", target, icon )` | 🆕 The same on a `GameObject` (a player, a bot, a car): it follows it by itself, no timer needed |

```csharp
// a round starts: a band for everyone, a countdown at the top, a minimap with the enemies close by
void StartRound( RustPlayer flagCarrier )
{
	NotifyAll( new PluginNotice { Style = "banner", Place = "top", Title = "ROUND 2", Text = "Starts in {time}", Icon = "flag", Color = "#ff3b30", Seconds = 10 } );
	foreach ( var p in Players )
	{
		SetHud( p, "clock", new PluginHudBlock { X = 50, Y = 5, Text = "<b>{time}</b>", Icon = "timer", Row = true, Bar = 1, Countdown = 300, TextCss = "font-size: 28px" } );
		SetMinimap( p, new PluginMinimap { Meters = 200, Enemies = true, EnemyMeters = 50 } );
		SetMapIcon( p, "flag", flagCarrier.GameObject, new PluginMapIcon { Icon = "flag", Color = "#ffcc00", Label = "Flag" } );
	}
}
```

| `PluginNotice` | |
| --- | --- |
| `Title`, `Text` | Rich text; `{time}` is the time left |
| `Style` | `toast` (a card, the default), `banner` (a band across the screen), `big` (large text without a background), `kill` (title, icon and text in one line: a kill feed), or the game's own: `popup` ("Door is now locked") and `gain` ("3 x Wood") |
| `Place` | `topleft`, `top`, `topright` (default), `left`, `center`, `right`, `bottomleft`, `bottom`, `bottomright`. Notices of one place stack. Not for `popup` and `gain` |
| `Icon`, `Color` | Its icon, and the colour of its edge, icon, title and bar |
| `Seconds` | 1 to 60, 5 by default |
| `Animation` | `slide` (default), `fade`, `pop` or `none` |
| `Progress` | A bar that empties with the time left |
| `Accept`, `Refuse` | A question answered with a key, toasts only: the commands **Y** and **U** run (`"/duel accept"`). Without `Refuse`, U only closes it. Several questions: the oldest has the keys. Set `Seconds` to the time they have |
| `AcceptText`, `RefuseText` | The words beside the keys: `Accept` and `Refuse` by default, `Join`... |
| `Sound` | Played to this player: a game sound by its name (`"plugin_coin"`), a package or a path, as in `PlaySound` |
| `Id` | The same `Id` again replaces the notice on screen |
| `Css`, `TitleCss`, `TextCss`, `IconCss` | Your own style (see below) |

A kill feed, with the weapon as a white shape (`ItemImage`):

```csharp
public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info )
{
	var killer = info.Attacker.IsValid() ? info.Attacker.GetComponent<RustPlayer>() : null;
	if ( killer == null || killer == player ) return;
	var icon = ItemImage( info.Weapon, true );
	NotifyAll( new PluginNotice { Style = "kill", Title = killer.DisplayName, Icon = icon == "" ? "close" : icon, Text = player.DisplayName, Color = "#ff9a3c", Seconds = 6 } );
}
```

| `PluginHudBlock` | |
| --- | --- |
| `X`, `Y` | Where, in % of the screen: 0 is against the left or top edge, 50 the middle, 100 the right or bottom edge. Blocks at the same place, even of other plugins, stand under each other: `50, 9` is where the official plugins put a countdown, `100, 38` a scoreboard |
| `Text`, `Icon`, `IconSize`, `Color` | Rich text (`{time}` is the countdown), the icon and its size, the colour of the icon and the bar |
| `Row` | The icon beside the text instead of above it |
| `Look` | A ready-made look: `"card"` (a dark panel with a colored edge: a scoreboard, an objective) or `"pill"` (a small rounded label); `""` (default): the text alone |
| `Rows`, `Header` | A table under the text: one string per line, its cells split by `\|` (`"Charles\|12\|3"`). `Header = true`: the first line is the title line |
| `Bar` | A bar under the text, filled from 0 to 1; -1 (default): none |
| `Countdown` | Seconds. The player's game counts them by itself and empties the bar; the block goes away at the end |
| `Css`, `TextCss`, `IconCss`, `BarCss` | Your own style |

A live scoreboard:

```csharp
SetHud( player, "board", new PluginHudBlock { X = 100, Y = 35, Look = "card", Text = "<b>ARENA</b>  {time}", Countdown = 300,
	Header = true, Rows = new List<string> { "Player|K|D", "<color=#ccff00>Alice</color>|12|3", "Bob|9|5" } } );
```

| `PluginMinimap` | |
| --- | --- |
| `Corner`, `Size`, `Meters` | `topleft`, `topright` (default), `bottomleft` or `bottomright`; its side in pixels, 80 to 600; the meters of ground it shows, 40 to 5600 (the zoom) |
| `Round`, `Turn` | Round or square; turns with the player, or north always up |
| `Opacity`, `BorderColor`, `BorderWidth`, `Css` | Its frame |
| `Ground`, `GroundTint`, `Background` | The picture of the island and its tint. `Ground = false`: the `Background` colour alone, a radar |
| `North`, `Cell` | The N on the edge, the map square under it |
| `MyColor`, `Teammates`, `TeammateColor` | The player's arrow; their teammates (no colour: each one's team colour) |
| `Enemies`, `EnemyColor`, `EnemyMeters` | The other players, off by default; only those within that many meters (0: all those on the minimap). A hidden admin never shows |
| `Names` | Names beside the players and bots |
| `Bots`, `Animals`, `Sleepers`, `Vehicles`, `Airdrops`, `LootBags` | 🆕 Off by default |
| `Beds`, `Monuments`, `MyMarker`, `Markers`, `Zones` | On by default: the player's beds, the places of the island, the marker they put on their map, the markers of `SetMarker`, the zones with a wall or gas |

| `PluginMapIcon` | |
| --- | --- |
| `Icon`, `Color`, `Size`, `Label` | Its look; `Size` is 6 to 96 pixels |
| `Edge` | Out of the minimap, it waits on its edge (default) |
| `Turn` | Turns with what it follows |
| `OnMap` | Also on the map (G) (default) |
| `Command` | A chat command a click on it runs, on the map: `"/home base"` |
| `OnCompass` | Also on the compass, with its distance (off by default, see `SetCompass`) |

The parts of the HUD for `SetHudStyle`:

| Part | |
| --- | --- |
| `status` | The gauges, bottom right: `status.body` (background), `status.title`, `status.value`, `status.bar`, `status.health`, `status.food` |
| `vehicle`, `plaques`, `plaques.item` | The vehicle's gauges; the status plaques (bleeding, comfort...) and each of them |
| `belt` | The belt: `belt.slot` (every slot), `belt.active` (the one in hand) |
| `crosshair`, `hitmarker` | |
| `notice` | The game's popups: `notice.background`, `notice.icon`, `notice.tag`, `notice.text` |
| `gain` | "3 x Wood": `gain.icon`, `gain.text` |
| `compass`, `chat`, `chat.line`, `marker` | `chat` does not apply while the player types; `marker` is the label of `SetMarker` |
| `ribbon`, `admin` | The green rustlegacy.io ribbon, top right; the icons of the admin modes that are on (god mode, night vision...) beside it |
| `use`, `build` | The dots and texts of the E key; the help shown with a building part in hand |
| `names`, `damage`, `voice`, `tutorial` | The players' and bots' names and the teammates' arrows; the marks pointing to who hurt you; who is talking; the tutorial box |

`"display: none"` hides a part, whatever the player's own options say; `""` brings it back. A screen without the game's HUD for an
event, or for filming:

```csharp
public override void OnPlayerConnected( RustPlayer player ) => HideHud( player );
public override void OnLoaded()
{
	foreach ( var p in Players ) HideHud( p );   // those already there
}

void HideHud( RustPlayer player )
{
	foreach ( var part in new[] { "ribbon", "admin", "status", "belt", "crosshair", "names" } ) SetHudStyle( player, part, "display: none" );
}
```

```csharp
// a purple server: gauges, belt, no compass
SetHudStyle( player, "status.body", "background-color: rgba( 60, 10, 90, 0.8 ); border-radius: 12px" );
SetHudStyle( player, "status.health", "background-color: #b14aff" );
SetHudStyle( player, "belt.active", "border: 3px solid #d9a7ff" );
SetHudStyle( player, "compass", "display: none" );
SetHudWord( player, "health", "LIFE" );
```

Styles are CSS declarations split by `;`, 1000 characters at most: place and size, margins and padding, flex, opacity,
`transform`, colours, gradients, borders, shadows, fonts and text. Anything else is left out, `url( ... )` included: use `Icon`
for a picture. The death screen and the menus cannot be restyled.

#### Cases and slot machines

🆕 `ShowReel` plays a draw on one player's screen: a strip of items that slows down and stops on the winner, or up to 5 columns that
stop one after the other. **Your plugin draws the result first**, the reel only shows it; give the prize when it stops.

```csharp
var reel = new PluginReel { Title = "Weapon case", Seconds = 5f, Result = "You won <color=#ffcc00>M4</color>" };
foreach ( var name in new string[] { "M4", "P250", "Wood", "Bandage" } )
	reel.Items.Add( new PluginReelItem { Icon = name, Label = name, Color = name == "M4" ? "#ffcc00" : "#4b9fff" } );
reel.Stops.Add( 0 );   // where it stops: the first item. Three stops: a slot machine
ShowReel( player, reel );
After( reel.Seconds, () => Give( player, "M4", 1 ) );
```

`Items` holds 2 to 40 of them, `Seconds` goes from 1 to 15, `Color` is the color of the window. If the player may leave during
the draw, write down what they won before showing it.

To run the draw inside your own window, put a reel with the same `Title` and `Items` in the menu's `Reel`, then call `ShowReel`. If the
player closes the window, the draw goes on in the middle of the screen.

### Themes

🆕 A theme is the look of everything plugins show: windows, notices, HUD blocks, markers, reels and signs. The game has three:

| Theme | Looks like |
| --- | --- |
| `modern` | What plugins have always looked like (default) |
| `legacy` | The inventory and the admin menu: grey plates, black edges, pixel titles |
| `rust` | New Rust's menus: see-through, blurred, no edges, blue for what is chosen |

![The shop in modern, legacy and rust](https://raw.githubusercontent.com/rustlegacyio/rustlegacy-plugins/main/.github/assets/themes.jpg)

Four people can choose, and the first one who did wins:

1. **The player**, in the list of the palette button of any plugin window: `modern`, `legacy`, `rust`, or the server's choice. Kept on their PC.
2. **One element**: the `Theme` of a `PluginMenu`, `PluginNotice`, `PluginHudBlock`, `PluginReel` or `PluginSign`.
3. **The plugin**: `Theme = "legacy";` in `OnLoaded`, for everything it shows, its HUD texts and markers included.
4. **The server owner**: `rl_plugin_theme`, or **Plugin theme** on top of the **Plugins** tab of the game settings.

Leave `Theme` empty unless your plugin needs a look of its own: the owner's choice then applies to it too.

The admin menu follows the player's choice, then the owner's. It keeps its `legacy` look when the player chose nothing and the server is on
`modern`, the default. From a theme of yours, it takes the colors, edges, fonts and `window` picture, not the `Css`.

#### Make a theme

🆕 `AddTheme` adds a theme that every plugin of the server, and `rl_plugin_theme`, can name. It starts from one of the three (`Base`) and changes
only what you set:

```csharp
public class IceTheme : RustPlugin
{
	public override void OnLoaded()
	{
		AddTheme( new PluginTheme { Name = "ice", Base = "legacy", Accent = "#66ccff", Window = "#1d2730" } );
		Theme = "ice";
	}
}
```

When its plugin stops, what used the theme goes back to `modern`. A server holds 16 of them, 12,000 characters each.

| Property | Is |
| --- | --- |
| `Name` | a-z, 0-9 and `-`, 24 characters at most; not `modern`, `legacy` or `rust` |
| `Base` | `modern` (default), `legacy` or `rust` |
| `Window`, `Header` | Behind a window, a notice, a card or a sign; behind the title and the tabs |
| `Cell`, `Tile`, `Input` | A line of a form or a figure; a tile of a grid; where one types, a slider's rail |
| `Button`, `Action`, `Hover` | A button, the main one at the bottom (Save), a button under the mouse |
| `Selected` | Behind what is chosen; empty on `modern` and `legacy`, which put an edge of the accent around it |
| `Border`, `Text`, `Muted` | Edges, text, small lines (hints, descriptions, footer) |
| `Accent` | Replaces the default lime (`#ccff00`). Another color your plugin gave (a rarity, a danger) stays |
| `Font`, `TitleFont` | `sans`, `pixel`, or a font's name. `TitleFont`: titles, tabs and buttons |
| `Blur`, `BorderWidth`, `Radius`, `Line` | Blur behind the window (0 to 20), width of the edges (0 to 6), round corners (0 to 24), accent line on top (0 to 8), in pixels |
| `Images`, `Css` | A picture or more CSS for a part, see below |

Colors are `#rrggbb`, or `#rrggbbaa` to see through. A value the game cannot read is ignored: the base's stays. Keep your text easy to read
on its background, at noon and at night if the window is see-through. Banners, kill lines and markers, see-through in `modern`, take your
`Window` color, even on that base: give it as `#rrggbbaa` to keep seeing through them.

#### Pictures, fonts and parts

```csharp
var theme = new PluginTheme { Name = "wood", Base = "legacy", Font = "My Font" };
theme.Images["window"] = new PluginThemeImage { Image = "ui/my_addon/frame.png", Mode = "frame", Size = 16 };
theme.Images["heading"] = new PluginThemeImage { Image = "https://i.imgur.com/abcdefg.png", Mode = "tile", Size = 128, Tint = "#88aacc" };
theme.Css["title"] = "letter-spacing: 3px; text-shadow: 2px 2px 0px black";
AddTheme( theme );
```

🆕 `Mode` is `cover` (fills the part), `tile` (repeated; `Size` is its side) or `frame` (cut in nine, so its corners and edges keep their size;
`Size` is the edge, in pixels of the picture). 12 pictures at most, from the game, a Workshop addon or an image host (see **Images**).

A font comes from a [Workshop addon](#plugins-in-a-workshop-addon): put the `.ttf` in its `Assets/fonts`, add `fonts/*.ttf` to its
**Resources**, and give the name of the font, not of the file. Check that its license lets you share it. Without the addon or the picture, the
window stays readable on its colors, in a default font.

The parts of `Images` and `Css`: `window`, `heading`, `title`, `tabs`, `tab`, `tab.on`, `text`, `stat`, `field`, `choice`, `choice.on`, `search`,
`button`, `button.off`, `tile`, `footer`, `notice`, `block`, `marker`, `reel`, `sign`, `sign.name` and `sign.note`. Their CSS is limited to colors,
edges, fonts, shadows and padding, with sizes in pixels under 100: a theme cannot hide or move a button. The `Css` you give a notice or a HUD block still wins over the theme.

### Backpacks and plugin boxes

🆕 `OpenBox` shows a player a box that exists nowhere on the island: a backpack, a bank, a mailbox. The game does not save it:
`OnBoxChanged` gives you its contents each time they change, and you give them back the next time.

```csharp
public class PackData { public Dictionary<string, List<WorldSave.SlotData>> Packs { get; set; } = new Dictionary<string, List<WorldSave.SlotData>>(); }

void OnPack( ChatCommand cmd )
{
	CloseBox( cmd.Player );   // a box already open: its last change is saved before you read your data
	var id = cmd.Player.SteamId;
	OpenBox( cmd.Player, "pack", "Backpack", 12, _data.Packs.ContainsKey( id ) ? _data.Packs[id] : null );
}

public override void OnBoxChanged( RustPlayer player, string id, List<WorldSave.SlotData> contents )
{
	_data.Packs[player.SteamId] = contents;
	SaveData( _data );
}
```

It closes when the player closes their inventory, dies or leaves. Only that player sees it, and nobody can loot it.

### Loot bags

🆕 `OnLootBagSpawned( bag )` gets every bag that falls, already filled: change its look there. `SpawnLootBag` drops one of yours.

| | |
| --- | --- |
| `SpawnLootBag( position, title, skin, seconds, slots, model )` | 🆕 Put a bag on the ground and get its contents back, to fill with `Give`. It goes away after `seconds` (300 by default) or once emptied. `slots`: 12 by default |
| `Give( contents, "Wood", 500 )` | Put an item in a bag; returns what did not fit |
| `bag.Skin` | `"urban"` (a dead player's), `"green"` (a mutant's), `"forest"`, `"desert"`, `"woodland"`, a colour that dyes the urban camo (`"#d4af37"`), or the address of an image painted on [loot_bag.png](https://github.com/rustlegacyio/rustlegacy-plugins/blob/main/skins/loot_bag.png). Several addresses split by spaces: an animation. `""`: the game's |
| `bag.BagModel` | Another model: a package of the s&box cloud or a path |
| `bag.IsDropBag` | The small pouch of an item a player dropped: only a colour or an image, on [loot_pouch.png](https://github.com/rustlegacyio/rustlegacy-plugins/blob/main/skins/loot_pouch.png) |
| `bag.OwnerSteamId` | Whose death, or sleeper, left it; `""` for the others |

```csharp
// golden camo bags for the VIPs, desert camo for everyone else
public override void OnLootBagSpawned( LootSack bag )
{
	if ( bag.OwnerSteamId != "" ) bag.Skin = InGroup( bag.OwnerSteamId, "vip" ) ? "#d4af37" : "desert";
}

// a reward chest on a point
void DropReward( Vector3 position )
{
	var contents = SpawnLootBag( position, "Reward", "woodland", 600f );
	Give( contents, "M4" );
	Give( contents, "556 Ammo", 100 );
}
```

### Images

Menus (`Image` of a menu or a button), HUD texts (`image`), icons of notices, HUD blocks and maps (`Icon`) and chat tags (`SetChatTag`'s icon) can show a picture from the web: an `https://` address on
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
| `Dye` | 🆕 Armor: the color its cloth is dyed in, `"#rrggbb"`, whatever the base's own color; its folds stay. On the body and the first-person sleeve, not its icon. `Dye = "#252e3a"` on a Leather Vest: a blue hoodie |
| `Texture` | A skin: an image address (see **Images**) that replaces its model's texture in first person. Several addresses separated by spaces make an animated skin. See **Skins** below. Wins over `PaintModel` |
| `WorldTexture` | The same for the model the other players see in its hand, which has its own texture. Empty: the others see the base's |
| `TextureFps` | Frames per second of an animated skin, 8 by default |
| `Stats` | Values changed, by name: `Damage`, `DamageMin`, `Spread`, `FireRate`, `ClipSize`, `MaxStack`, `ReloadTime`, `Range`, `MaxUses`, `MaxHealth`... any number of the item's definition (weapons: see **Weapon numbers** below). `SmokeRadius` (meters) turns a thrown item into a smoke grenade: a cloud for 20 seconds that bots do not see through |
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
itself, an M4's magazine included (the two tall panels at the bottom right of `m4.png`: leave them as they are to keep it
plain, or animate them their own way in each frame). The arms, the hands, and small separate parts (a flare's cap, a pipe
shotgun's shell) keep their texture.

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
| `Behavior` | `"roam"` (empty too), `"guard"`, `"passive"` or `"fighter"` (below). Any other value: the NPC is not defined |
| `UseLabel` | The action in the use menu (E) when a player looks at it (`"Trade"`); choosing it calls `OnBotUse( player, bot )` (within reach, while it lives). Empty: none |
| `HideName` | 🆕 No name above its head: a sign says who it is |
| `Pose`, `Holds` | 🆕 For an NPC that stands there, `"passive"`: `crouch`, `walk`, `run` (on the spot), `aim` or `reload` (soldiers and pilots), `work` or `sleep` (survivors), and the item in its hand. Nobody can search a sleeping one |
| `Invulnerable` | Loses no health. A guard or a roamer still fights back when hit; a passive one does not react |
| `HoldFire` | Fights without ever firing: it aims, strafes and takes cover like the others. It still needs a gun in its kit (no ammo needed: its clip stays full, so it never flees for lack of ammo) |
| `Accuracy` | 🆕 How well it aims, 0 to 1. Negative (the default): the server's bot accuracy and its weapon decide |
| `Range` | `"fighter"`: meters around its `Home` where it hunts (50) |
| `Team` | 🆕 `"fighter"`: it leaves the fighters of the same team alone. Empty: it fights them all |

| Helper | |
| --- | --- |
| `SpawnBot( name, position, yaw )` | Places the NPC on the ground below `position`, facing `yaw`, with its kit only (a gun's clip is full). Its home is that spot. Null, and a warning, for an unknown name |
| `RemoveBot( bot )` | Removes it without a bag or a body |
| `SeatPlayer( player, car )` | 🆕 Puts a player at the wheel of the stopped, empty car next to them, as if they got in (`CanEnterVehicle` still decides). `false`: not yet, a new car first settles on its wheels: try again a second later |
| `DriveBot( bot, car )` | 🆕 Puts an NPC at the wheel of an empty car; a `null` car takes it out. `car.DriveTo( point, next, pace )` sends it there, slowing for the turn to `next` (`pace`: share of the top speed, 1), `car.StopDriving()` stops it. No fuel burnt. Remove the NPC with its car |
| `EquipBot( bot, kit )` | 🆕 Replaces all it carries with a new kit (`Dictionary<string, int>`) |

![A Soldier and a Pilot](https://raw.githubusercontent.com/rustlegacyio/rustlegacy-plugins/main/.github/assets/npc_bodies.jpg)

`"Soldier"` and `"Pilot"` are the soldier of the December 2013 alpha, in its desert camo or in the pilot's black. They
have their own animations (aim, fire and reload with the gun they hold) and fall as a ragdoll. Armor in their kit
protects them but is not drawn on them. A Survivor wears its armor like a player.

| `Behavior` | What it does |
| --- | --- |
| `"roam"` | Wanders and fights any player it sees, and goes to check gunshots, like a survivor |
| `"guard"` | Stands on its home spot, facing its `yaw`. Fights a player who comes within 30 m of that spot, or who hits it; follows a fight 30 m from home at most, then walks back to its post |
| `"passive"` | Stands on its home spot like a guard and only fights back against whoever hits it; follows a fight 30 m from home at most, then walks back. Without a gun, it runs away |
| `"fighter"` | For arenas: hunts the players and the other fighters within `Range` of its home and never leaves it, never runs away, spares nobody. Set `bot.Home` to the centre of your arena after `SpawnBot`; `CanBotTarget` tells it which players to leave alone |

🆕 Your game can lead a `"fighter"`: `bot.GoTo = position` sends it somewhere (it still shoots who it sees on the way; `null`: it hunts again),
`bot.Rush = true` makes it go there without stopping to fight (a flag carrier), `bot.ShootAt( point )` fires one shot at a point
(`false` while it cannot: call it again), `bot.Field = zone` keeps it inside a zone, and `HuntsMobs = true` in its `PluginBot` makes it fight zombies and animals.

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
| `SpawnVehicle( name, position, yaw, fuel )` | Place a car, yours or `"Catamount"`, facing `yaw` (degrees, 0 = +X), with `fuel` items in its tank (full without it). Returns its `Vehicle`, null for an unknown name (with a warning in the console) |
| `Vehicles` | 🆕 Every car in the world, the game's and the plugins' |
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
| `MapIcon` | 🆕 Its icon on the admin map and the minimap: a Material icon (`local_shipping`) or an image like `Icon`. Empty: the base's, else its kind's (car, motorbike, helicopter, boat) |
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
| `Seats` | Passenger places, up to 8: `new VehicleSeat { Position = ..., Exit = ... }`. "Enter" seats a player in the first free place (the wheel first), Ctrl and a number key switch places (Ctrl+1 is the wheel), once a second at most. Getting in needs the car under 5 km/h (and a `"Rotor"` vehicle on the ground) and a sound leg; getting out above 15 km/h hurts like a fall (bleeding above 25, injured leg above 35, death at 80 km/h). The Catamount has 3, so a car made from it has them unless it gives its own, or `NoSeats = true` for none. A place can be `Armed = true`: its rider holds and fires their own items (the number keys draw them). Their shots, and their view in first person, start from `Eyes` (default 25.7 in above `Position`), looking up to 110° left and right of the vehicle's front, 80° up and 60° down. `Exposed = true`: bullets, blows, arrows and blasts hit the rider, as on an open seat, instead of the vehicle (any other place hands them to the vehicle) |
| `Colliders` | Its collision, for a model that has none (most `rust.*` cloud vehicles): up to 16 `new VehicleCollider { Shape = "box", Center = ..., Size = ... }` or `{ Shape = "capsule", A = ..., B = ..., Radius = ... }`. A vehicle with colliders is not fitted to its model's box: give its points too. It has none of the Catamount's windows, and blows up into its own body, collided by these shapes, without loose wheels |
| `Storages` | Boxes opened from outside, up to 4: `new VehicleStorage { Name = "Trunk", Slots = 6, Open = ..., Accepts = ... }` (1 to 36 slots, `Accepts`: item titles it takes, empty for anything). A circle sits at `Open` (put it on the body's surface, slightly out): aimed at, E gives "Open Trunk", with a sound heard around; hidden while the vehicle moves (over 5 km/h) or flies, like "Enter". Saved with the world, dropped in a bag when it blows up. The Catamount has a 12-slot "Trunk" (`NoStorages = true`: no box at all) |
| `FuelSlots`, `FuelItem`, `FuelIdle`, `FuelFull` | Fuel: its tank's slots (0: the base's, -1: no tank; a slot takes 50 at most), the item it burns (empty: `"Low Grade Fuel"`), items per second with the engine on at idle and at full throttle. Its tank opens with "Open Fuel" at its circle, `FuelOpen` (the cap; empty: `Exit`); empty, the engine does not pull. The HUD shows a FUEL gauge. The Catamount has a 1-slot Low Grade Fuel tank (1/300 per second idling, 1/30 at full throttle), so a car made from it burns fuel too. The server's `rl_vehicle_fuel 0` turns fuel off for every vehicle. `FuelSlots = -1`: no tank, even on the Catamount |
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

The trunk and the fuel of one car, any car, the game's Catamounts included:

| On a `Vehicle` | Does |
| --- | --- |
| `FreeFuel = true` | It never burns fuel: no gauge, the tank is closed, what it holds stays |
| `SetFuel( amount )`, `AddFuel( amount )` | 🆕 Exactly that much in its tank, or that much more, up to a full one (`FuelCapacity`) |
| `Storages[0].Locked = true`, `FuelTank.Locked = true` | Nobody can open that box, its items stay inside (`FuelTank` is null on a vehicle without a tank) |
| `Storages[0].Resize( slots )`, `FuelTank.Resize( slots )` | Another number of slots, 1 to 36 for a box, 1 to 6 for a tank. `false`, and nothing changes, when its items do not fit |

They are saved with the car and stay when the plugin goes. Every new car with endless fuel and no trunk:

```csharp
public override void OnVehicleSpawned( Vehicle vehicle )
{
	vehicle.FreeFuel = true;
	foreach ( var box in vehicle.Storages ) box.Locked = true;
}
```

For the cars already out, run the same lines on `Vehicles` from a command.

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
| `SetLight( placed, "#66ccff", meters )` | Lights a placed object or a prop of your plugin for everyone (1 to 30 m), as bright as a fire; `""` puts it out (a custom item gets back its own `Light`). Not saved |
| `SpawnProp( asset, position, yaw, solid )` | Place an object: `asset` is a model package, a model path of the game or a `mount://` path (below). It appears on every player's screen as soon as the model is loaded, with a collision if `solid`. It is removed when the plugins restart and is not saved with the world: keep its positions in your data. Returns its `GameObject` |
| `RemoveProp( prop )` | Remove an object this plugin placed |
| `PlaySound( asset, position, meters )` | Play a sound for every player: a sound of the game by its name (below), a sound package, a `.sound` path of the game or a `mount://` `.wav.vsnd` (below). `meters` (optional, 40): how far a sound of the game is heard, up to 4,000 |
| `PlaySound( player, asset )` | Play it to one player only: cards in their window, a refusal |
| `Sparkle( player.GameObject )` | 🆕 The Uber tools' stars around a player or a bot for half a second, for everyone in the same room: a level gained |

#### Props, signs and texts in the world

🆕 These work on the props of `SpawnProp` that your own plugin placed:

| Helper | Does |
| --- | --- |
| `SpawnText( position, text, "#ffffff", size, meters )` | 🆕 A text in the world that always faces the reader: a leaderboard, a price, a warning. `size` is the height of a line in centimeters (20), `meters` from how far it shows (30). `\n` starts a new line. Returns its `GameObject`: `SetPropText` changes it, `RemoveProp` removes it |
| `SetPropText( prop, text, color, size, height, meters )` | 🆕 A text over a prop, `height` meters above its foot (1.5); `""` removes it |
| `SetPropSign( prop, sign )`, `SpawnSign( position, sign, yaw )` | 🆕 A `PluginSign` on a prop, or alone at a point: an icon and a name on a dark plate. `null` removes it. See below |
| `SetPropItem( prop, item )` | 🆕 A `PluginFloat`: an item that floats over a prop, or alone over a `SpawnSign`. `null` removes it. See below |
| `SetPropUse( prop, "Open" )` | 🆕 An action on the E key, for a solid prop or an item that floats alone: your plugin gets `OnPropUse`. `""`: none |
| `SetPropLook( prop, "#ff8800", scale )` | 🆕 Its tint and its size (0.05 to 20) |
| `SetPropHealth( prop, 200 )`, `PropHealth( prop )` | 🆕 Let bullets, blows and explosions damage a solid prop (`OnPropDamaged`); at 0 it goes away. 0 makes it unbreakable again |
| `MoveProp( prop, position, yaw, seconds, spin )` | 🆕 Move it smoothly for everyone: a gate, a lift, a falling meteor. `spin` (optional): it tumbles by that many degrees a second on the way |
| `SetPropFire( prop, meters, clings )` | 🆕 Set it on fire for everyone: flames that wide (0.3 to 20), smoke, sparks and their sound, and a trail behind it while it moves. 0 puts it out. It burns nobody: that is up to your plugin. Add `SetLight` for its glow. `clings` (optional, `true`), for a solid prop on the ground: small fires all over it and on the ground around, embers and burnt ground |
| `SetPropSmoke( prop, meters )` | 🆕 Real volumetric smoke that hangs around it, that wide (2 to 60): the sun and its `SetLight` shine through. 0: it clears in ten seconds |
| `SetPropSound( prop, "plugin_machine_loop", meters )` | 🆕 A sound that follows it and repeats, heard up to `meters` away (5 to 4,000); `""` stops it |
| `AttachProp( prop, player, "back", offset )` | 🆕 Hang it on a player for everyone to see: `"back"`, `"head"` or `"hand"`, with an `offset` in centimeters (forward, left, up). `null` in place of the player drops it where it is: do it in `OnPlayerDeath` |
| `SetDisguise( player, "models/legacy/barrelred/barrelred.vmdl", scale, color )` | 🆕 A model in place of the player's body, for everyone: a barrel, a crate, anything `SpawnProp` takes. They see themselves in third person, have no name over them, and the model only turns while they walk. Shots still hit the body hidden inside, so pick a model about their size. `""` gives the body back; so do a death and a plugin restart |
| `SetThirdPerson( player, true )` | 🆕 Keep a player in third person (the view key does nothing), `false` gives them back to the server's rule |

```csharp
// a crate that costs a Supply Signal to open
var crate = SpawnProp( "models/legacy/lootsack/lootsack.vmdl", position );
SetPropUse( crate, "Open" );
SetPropSign( crate, new PluginSign { Text = "Mystery bag", Note = "1 Supply Signal", Icon = "redeem", Color = "#ffcc00" } );
```

| `PluginSign` | |
| --- | --- |
| `Text`, `Note` | The name, and a smaller line under it |
| `Icon`, `Color` | Its icon, and the color of the icon and of the line under the plate |
| `Style` | `plate` (default), or `text`: outlined letters in that color, without a plate |
| `Place` | `above` (default): just over the model, turned to each player. `front`: fixed on its front; `Yaw` turns it to another side |
| `Raise`, `Right`, `Forward` | Meters higher, to its right and out from its front; negative for the other way |
| `Opacity`, `Glow` | Of the dark plate (1), and of a halo in its color (0), from 0 to 1 |
| `Person` | `SpawnSign` at the feet of an NPC: `true` puts it over their head, or in front of their legs |
| `Size`, `Meters` | Height of the letters in centimeters (15), and from how far it shows (25) |

```csharp
SetPropItem( crate, new PluginFloat { Item = "Supply Signal", Size = 40f } );
```

| `PluginFloat` | |
| --- | --- |
| `Item` | Admin menu name or custom item id |
| `Style` | `turn` (default): the real item, turning. `still`: the real item, facing the front. `icon`: its icon, facing each player. Wood, ammo, clothes and other items without a 3D model always show their icon |
| `Size` | Its longest side in centimeters (50) |
| `Raise`, `Right`, `Forward` | Meters, as for a sign |
| `Speed` | Degrees a second (60) |

Game sounds made for plugins, which need no download:

| Sounds | For |
| --- | --- |
| `plugin_win`, `plugin_lose`, `plugin_level`, `plugin_streak_1` to `plugin_streak_3`, `plugin_cheer` | A win, a loss, a new level, a kill streak, a crowd that claps |
| `plugin_start`, `plugin_alarm`, `plugin_siren`, `plugin_horn`, `plugin_whistle`, `plugin_bell`, `plugin_gong` | A game that starts, a warning: a civil defense siren, a foghorn, a referee's whistle, a ring bell, a gong |
| `plugin_coin`, `plugin_coins`, `plugin_cash`, `plugin_chips`, `plugin_cards`, `plugin_dice` | Money and games: a cash register, casino chips, cards, shaken dice |
| `plugin_confirm`, `plugin_error`, `plugin_paper`, `plugin_bag`, `plugin_box` | Windows and items: accepted, refused, paper, a bag, a wooden box |
| `plugin_lock`, `plugin_unlock`, `plugin_slam`, `plugin_hammer`, `plugin_glass` | A key, a lock, a metal door that slams, a hammer, glass |
| `plugin_teleport`, `plugin_heart` | A rush of air, one heartbeat (repeat it faster and faster) |
| `plugin_click`, `plugin_switch`, `plugin_tick`, `plugin_open`, `plugin_close`, `plugin_question`, `plugin_drop`, `plugin_pluck`, `plugin_glitch`, `plugin_page`, `plugin_book` | More for windows |
| `plugin_smoke`, `plugin_steam`, `plugin_police`, `plugin_handbell`, `plugin_firework`, `plugin_cannon`, `plugin_bang` | A smoke grenade, a steam whistle, a police siren, a small bell, fireworks, cannons, bangs |
| `plugin_jingle_steel`, `plugin_jingle_sax`, `plugin_jingle_retro`, `plugin_jingle_hit`, `plugin_jingle_pizza` | Music, a second or two |
| `plugin_shuffle`, `plugin_chip_stack`, `plugin_keys`, `plugin_latch`, `plugin_knife`, `plugin_slice`, `plugin_chop`, `plugin_leather`, `plugin_pot`, `plugin_dishes` | Cards, keys, blades, leather, dishes |
| `plugin_metal_hit`, `plugin_metal_fall`, `plugin_metal_sheet`, `plugin_wood_hit`, `plugin_wood_break`, `plugin_wood_crack`, `plugin_wood_fall`, `plugin_creak`, `plugin_door_open`, `plugin_door_close` | Metal, wood and wooden doors |
| `plugin_splash`, `plugin_plop`, `plugin_spring`, `plugin_toilet`, `plugin_laser`, `plugin_zap`, `plugin_power_up`, `plugin_power_down`, `plugin_warp` | Water, comic and science fiction |
| `meteor_entry`, `meteor_impact`, `meteor_thud` | A shock wave and its thunder, a huge impact, a rock that lands. Give them hundreds of `meters` |
| `plugin_machine_loop`, `blaze_loop`, `meteor_fall_loop`, `meteor_whistle_loop` | A machine, a big fire, the roar of a Moon rocket, a rock that flies by. They never end: only for `SetPropSound` |

Most are public domain recordings, free to use anywhere. Others: `explosion`, `chat_ping`, `hitmarker`, `timer`, `door_open`, `door_close`,
`rock_break`, `tree_crack`, `wood_death`, `craft`, `loot_open`, `wolf_chase`, `bear_chase`, `zombie_alert`.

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

🆕 The server only sends the path. Each player's s&box then looks for the file in the games installed on that PC.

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

🆕 Their console says it once: `[Plugins] mount 'css' missing: mount://css/... not shown`.

#### Find a path

1. Install the game on Steam, then start the s&box editor.
2. In the **Asset Browser**, turn the game on in the list of mounts and look for the model.
3. Copy its path. It is made of the mount's name, the file's path in its game, then s&box's own extension:
   `mount://css/models/props_c17/woodbarrel001.mdl.vmdl`. Never stop at `.mdl`.

🆕 A wrong path shows nothing, with one line in the console: `... is not in mount 'css': not shown`.

#### What works

🆕 Tried in game with Counter-Strike: Source and s&box 26.12.01:

| | |
| --- | --- |
| Props, placed custom items | Work, with their textures and shadows |
| Collision | A `mount://` prop never has one, even with `solid = true`: players without the game would bump into nothing. A placed custom item keeps its base item's collision |
| Vehicle bodies | Only a look: the car keeps the Catamount's size, wheels and seat. Source cars lie along another axis, so the wheels stick out of their sides |
| Weapons in hand | Show, without animations: leave `Sequences` out. The `v_` models of Counter-Strike: Source are left-handed, as that game mirrors them on screen |
| Sounds (`PlaySound`, an item's `Sounds`, `EngineSound`) | **Silent for now**: s&box fails to load them (`Exception when loading 'mount://css/sound/...'`), a bug of its Source mount. Use a sound of the game or a package. Once fixed, the path is `mount://css/sound/x.wav.vsnd`; a `.sound` event from a mount does not play |

#### Mount names

🆕 The name is the part after `mount://`. With s&box 26.12:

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

### Plugins that work together

🆕 A plugin asks another one by its name, with texts. It stays independent of it: without that plugin, the answer is `null`.

| Helper | Does |
| --- | --- |
| `HasPlugin( "Economy" )` | 🆕 Is that plugin running? |
| `CallPlugin( "Economy", "take", player.SteamId, "50" )` | 🆕 Call its `OnPluginCall( method, args )`: its answer, or `null` when it does not run or does not know the method |

```csharp
// in your plugin: a paid teleport, free on a server without Economy
if ( HasPlugin( "Economy" ) && CallPlugin( "Economy", "take", player.SteamId, "50" ) != "ok" ) { Reply( player, "You need $50." ); return; }

// in the plugin that answers
public override string OnPluginCall( string method, string[] args ) => method == "points" ? PointsOf( args[0] ).ToString() : null;
```

[Economy](#economy) answers `balance`, `take`, `give` and `format`.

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
- In the default value of a config property (`= new List<Page> { new Page { Title = "..." } }`), the inner class must not set a property that the config class also has (here `Title`): "A field initializer cannot reference this". Give it another name.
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
