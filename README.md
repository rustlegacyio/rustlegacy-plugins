<div align="center">

<img src=".github/assets/banner.jpg" alt="Rust Legacy server plugins" width="100%">

<br>

[![License: MIT](https://img.shields.io/badge/license-MIT-d0452c)](LICENSE)
[![Plugins](https://img.shields.io/badge/plugins-21-f2eade?labelColor=1b1b1b)](#-the-plugins)
![C#](https://img.shields.io/badge/C%23-one_file_each-512BD4?logo=dotnet&logoColor=white)
[![Discord](https://img.shields.io/badge/discord-join-5865F2?logo=discord&logoColor=white)](https://discord.gg/4ASt3cURrD)
[![Play on s&box](https://img.shields.io/badge/play-s%26box-f2eade?logo=steam&logoColor=white&labelColor=1b1b1b)](https://sbox.game/redfive/rustlegacy)

**[🌐 Website](https://rustlegacy.io)** · **[🎮 Play](https://sbox.game/redfive/rustlegacy)** · **[💬 Discord](https://discord.gg/4ASt3cURrD)** · **[📖 Plugin guide](GUIDE.md)** · **[🍳 Recipes](RECIPES.md)** · **[📊 Server dashboard](https://github.com/rustlegacyio/rustlegacy-dashboard)**

</div>

Plugins change how a **[Rust Legacy](https://rustlegacy.io)** server plays: a PvP arena, kits, homes, VIP slots,
airdrop markers, custom items, mobs and cars. Each one is **a single C# file**: drop it in the server's `plugins` folder and
it runs within 2 seconds. No build, no SDK, no restart, and players need nothing.

## ⚡ Install a plugin

**Lobby hosted from the main menu**: these plugins come with the game. In **host game**, turn them on in the
**Plugins** tab of the game settings, one list per save.

**Dedicated server**:

1. Download a `.cs` file from this repository.
2. Put it in `data/redfive/rustlegacy/plugins/` in the server folder.

3. Done. Settings appear in `plugins/config/<Name>.json` the first time it runs; `rl_plugins` in the server console
   lists what runs.

Plugin buttons sit at the top left of the inventory screen. Their keys are **Server plugin key 1 to 4** (H, J, K, N by
default). More in the [guide](GUIDE.md#1-install-a-plugin): admins, admin-only plugins, groups and permissions.

---

## 🧩 The plugins

<table>
<tr>
<td width="50%" valign="top">
<a href="Arena.cs"><img src=".github/assets/screenshots/Arena.jpg" alt="Arena"></a>

### ⚔️ [Arena](Arena.cs)
PvP training area, after Legacy's *ArenaMiniGames*. Free for all, random kits or gun game; nothing lost, your own
inventory back when you leave.<br>
<code>/arena join</code> <code>/arena leave</code> <code>/arena top</code>
</td>
<td width="50%" valign="top">
<a href="Kits.cs"><img src=".github/assets/screenshots/Kits.jpg" alt="Kits"></a>

### 🎒 [Kits](Kits.cs)
Starter, VIP and admin kits, each with its own cooldown and permission. Locked kits stay visible, so players see what
VIP brings.<br>
<code>/kit</code> · button, key 4
</td>
</tr>
<tr>
<td valign="top">
<a href="Home.cs"><img src=".github/assets/screenshots/Home.jpg" alt="Home"></a>

### 🏠 [Home](Home.cs)
A VIP perk: save a home, teleport back to it after 10 seconds standing still, once every 15 minutes.<br>
<code>/sethome</code> <code>/home</code>
</td>
<td valign="top">
<a href="Airdrop.cs"><img src=".github/assets/screenshots/Airdrop.jpg" alt="Airdrop"></a>

### 📦 [Airdrop](Airdrop.cs)
Where the supply drops land: distance and map square in chat, a marker on screen and on the map, the nearest one on the
HUD. Each player picks what they see.<br>
<code>/airdrop</code> <code>/airdrop settings</code>
</td>
</tr>
<tr>
<td valign="top">
<a href="Legendary.cs"><img src=".github/assets/screenshots/Legendary.jpg" alt="Legendary"></a>

### ✨ [Legendary](Legendary.cs)
Custom items with their own colors: a Golden M4 (+25 % damage, gold in hand), a Hunter's Bow, a Survivor's Medkit, a
Golden Vest and Binoculars. They survive a plugin removal.<br>
<code>/legendary</code> (admins)
</td>
<td valign="top">
<a href="AlphaWolf.cs"><img src=".github/assets/screenshots/AlphaWolf.jpg" alt="AlphaWolf"></a>

### 🐺 [AlphaWolf](AlphaWolf.cs)
A custom mob: every 20 minutes a big dark wolf with 500 health appears, and everyone is told the map square.<br>
<code>/alpha</code> <code>/alpha clear</code> (admins)
</td>
</tr>
<tr>
<td valign="top">
<a href="Presents.cs"><img src=".github/assets/screenshots/Presents.jpg" alt="Presents"></a>

### 🎁 [Presents](Presents.cs)
Christmas presents scattered on the island: walk onto one to open it. Model and sound come from the s&box cloud.<br>
<code>/presents spawn</code> <code>/presents clear</code> (admins)
</td>
<td valign="top">
<a href="ServerInfo.cs"><img src=".github/assets/screenshots/ServerInfo.jpg" alt="ServerInfo"></a>

### 📋 [ServerInfo](ServerInfo.cs)
Your welcome window: your logo as a banner, your rules, buttons to the other plugins. New players see it once.<br>
<code>/info</code> · Info button
</td>
</tr>
<tr>
<td valign="top">
<a href="Give.cs"><img src=".github/assets/screenshots/Give.jpg" alt="Give"></a>

### 🧰 [Give](Give.cs)
An item menu: categories, search, one click for a full stack. Admins only by default, open it to all on a creative
server.<br>
<code>/give</code> <code>/give Wood 500</code> · key 2
</td>
<td valign="top">
<a href="Creative.cs"><img src=".github/assets/screenshots/Creative.jpg" alt="Creative"></a>

### 🕊️ [Creative](Creative.cs)
Everyone can fly, and stays in the air after a respawn. Can be kept to admins.<br>
<code>/fly</code> · Fly button, key 1
</td>
</tr>
<tr>
<td valign="top">
<a href="Groups.cs"><img src=".github/assets/screenshots/Groups.jpg" alt="Groups"></a>

### 👥 [Groups](Groups.cs)
Manage groups and permissions in game: a menu with every player online under each group, one click to move them.<br>
<code>/group</code> <code>/group grant vip kits.vip</code> (admins)
</td>
<td valign="top">
<a href="ReservedSlots.cs"><img src=".github/assets/screenshots/ReservedSlots.jpg" alt="ReservedSlots"></a>

### 🎟️ [ReservedSlots](ReservedSlots.cs)
The last slots of the server are kept for VIPs and admins: everyone else is refused with a message when only those are
left.<br>
<code>reservedslots.use</code> permission
</td>
</tr>
<tr>
<td valign="top">
<a href="NoMobs.cs"><img src=".github/assets/screenshots/NoMobs.jpg" alt="NoMobs"></a>

### 🚫 [NoMobs](NoMobs.cs)
No zombies and no mutants, and optionally no wildlife or only some species. Remove the file and they come back.<br>
<code>/mobs</code> <code>/mobs zombie off</code> (admins)
</td>
<td valign="top">
<a href="Chat.cs"><img src=".github/assets/screenshots/Chat.jpg" alt="Chat"></a>

### 💬 [Chat](Chat.cs)
Tags before the names of admins and VIPs, a word filter and a mute, after Legacy's *EasyChat* and *BlockedSystem*.<br>
<code>/mute</code> <code>/unmute</code> (admins)
</td>
</tr>
<tr>
<td valign="top">
<a href="Remover.cs"><img src=".github/assets/screenshots/Remover.jpg" alt="Remover"></a>

### 🪚 [Remover](Remover.cs)
Take down a piece of your building or an object you placed and get it back, after Legacy's *RemoverTool*. Not while
your base is being raided.<br>
<code>/remove</code> · button, key 3 · <code>/owner</code> (admins)
</td>
<td valign="top">
<a href="Teleporter.cs"><img src=".github/assets/screenshots/Teleporter.jpg" alt="Teleporter"></a>

### 🌀 [Teleporter](Teleporter.cs)
A new object: place two Teleport Pads, use one to reach the other. Shows how a plugin makes its own object, with a
model from the s&box cloud.<br>
<code>/teleporter</code> (admins give the pads)
</td>
</tr>
<tr>
<td valign="top">
<a href="Rally.cs"><img src=".github/assets/screenshots/Rally.jpg" alt="Rally"></a>

### 🏎️ [Rally](Rally.cs)
A custom car: an orange Catamount with a stronger engine. The cars stay in the world and the save, even if the plugin
is removed.<br>
<code>/rally</code> (admins)
</td>
<td valign="top">
<a href="ClearSky.cs"><img src=".github/assets/screenshots/ClearSky.jpg" alt="ClearSky"></a>

### ☀️ [ClearSky](ClearSky.cs)
No rain and no storm: a clear sky all the time, for an arena or a build server. Remove the file and the showers come
back.
</td>
</tr>
<tr>
<td valign="top">
<a href="Economy.cs"><img src=".github/assets/screenshots/Economy.jpg" alt="Economy"></a>

### 💰 [Economy](Economy.cs)
Money earned by playing, gathering and kills, a shop in tiles, selling back, payments between players and the richest
list. Its windows show everything a plugin menu can do: tabs, tiles, prices, a text field.<br>
<code>/eco</code> <code>/shop</code> <code>/sell</code> <code>/pay</code> · Shop button
</td>
<td valign="top">
<a href="Survival.cs"><img src=".github/assets/screenshots/Survival.jpg" alt="Survival"></a>

### 🥶 [Survival](Survival.cs)
A harder island: the cold hurts at night, hunger comes faster, gathering gives half, and you wake up with half your
health. Every hour alive is a level that adds 10 to your maximum health, up to 200. A Rad Tonic to craft, guns in crates
that turn into it, a pistol that costs twice its metal.<br>
<code>/level</code>
</td>
</tr>
<tr>
<td valign="top">
<a href="Outpost.cs"><img src=".github/assets/screenshots/Outpost.jpg" alt="Outpost"></a>

### 🏕️ [Outpost](Outpost.cs)
A barter counter: a trader in a pilot's suit swaps resources for ammo and medicine, two soldiers guard him and a lantern
lights it at night. Shows human NPCs (a soldier and a pilot), the use action of an NPC and a lit prop from the s&box cloud.<br>
<code>/outpost set</code> <code>/outpost remove</code> (admins) · E on the trader
</td>
<td valign="top">

### ✍️ Your plugin here
Wrote a plugin? Open a pull request or share it on [Discord](https://discord.gg/4ASt3cURrD).
The [guide](GUIDE.md#4-write-a-plugin) shows everything a plugin can do.
</td>
</tr>
<tr>
<td valign="top">
<a href="AK47.cs"><img src=".github/assets/screenshots/AK47.jpg" alt="AK47"></a>

### 🔫 [AK47](AK47.cs)
Rust's AK-47 with its own model, animations and sounds from the s&box cloud: harder hits and kick than the M4, crafted
like it. The same plugin is also a Workshop addon, Rust AK-47 for Legacy.<br>
<code>/ak47</code> (admins)
</td>
<td valign="top">
</td>
</tr>
</table>

Kits, ReservedSlots and Home give their permission to the `vip` group the first time they run. After that, the server
owner decides: `rl_perm add <player> vip`, `rl_perm revoke vip home.use`... (see
[Groups and permissions](GUIDE.md#groups-and-permissions)).

---

## 🎨 Weapon skins

A custom item can wear your own picture on the weapon in hand, still or animated. The **[skins](skins/)** folder has the
texture of every weapon and tool to paint over, and what to do next.

---

## ✍️ Write your own

A plugin is one file, `<Name>.cs`, with a class of the same name that extends `RustPlugin`:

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

Save it in the `plugins` folder while you play: it reloads within 2 seconds. Host a lobby from the main menu to test it
on your own computer. The [📖 plugin guide](GUIDE.md) covers it all:

- 🪝 [Hooks](GUIDE.md#hooks): connections, damage, deaths, respawns, mob spawns, airdrops
- 🧰 [Helpers](GUIDE.md#helpers): chat commands, timers, items and kits, inventories, groups and permissions, config and saved data
- 🖱️ [Buttons, keys and menus](GUIDE.md#buttons-keys-and-menus), [rich text](GUIDE.md#rich-text), [images](GUIDE.md#images)
- 🗡️ [Custom items](GUIDE.md#custom-items), 🐺 [custom mobs](GUIDE.md#custom-mobs) and 🏎️ [vehicles](GUIDE.md#vehicles)
- ☁️ [Models and sounds from the s&box cloud](GUIDE.md#models-and-sounds-from-the-sbox-cloud)
- 📦 [Models from installed games](GUIDE.md#models-from-installed-games-mount) (`mount://`): Counter-Strike: Source, Half-Life 2, Garry's Mod...
- ⚠️ [Script engine rules](GUIDE.md#script-engine-rules): what the sandbox allows

[Arena.cs](Arena.cs) is the complete example (commands, menu, button, config, saved data, inventories, damage rules,
respawns); [Creative.cs](Creative.cs) and [Give.cs](Give.cs) are short ones. [MountCamp](examples/MountCamp.cs) shows
models of another installed game; the files of [examples](examples) do not come with the game.

> [!NOTE]
> Plugins run on the server only, inside s&box's script sandbox: they cannot read files outside the game's data folder,
> reach the Internet or touch players' computers. They can do anything an admin can, so only install plugins you trust.

## 🤝 Contributing

Bug reports, fixes and new plugins are welcome as issues and pull requests. These plugins ship with the game, so the
files here are synced from the game's repository: we port merged pull requests there, and say which Rust Legacy version
a change needs. Say which version you tested with in your PR.

## 📄 License

[MIT](LICENSE): copy, change and run them on your server, free or paid.

<div align="center">
<sub>Made for the Rust Legacy community · <a href="https://rustlegacy.io">rustlegacy.io</a> · <a href="https://discord.gg/4ASt3cURrD">Discord</a><br>Fan-made project, not affiliated with Facepunch Studios.</sub>
</div>
