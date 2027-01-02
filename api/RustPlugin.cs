namespace RustLegacy;

/// <summary>
/// Base of a server plugin: a <c>plugins/Name.cs</c> file of the data folder, compiled by s&amp;box's script engine
/// (<see cref="Game.Scripting"/>) and run by the host alone (<see cref="PluginHost"/>). The class has the name of the
/// file and derives from this one; it overrides the hooks it needs. Guide: docs/plugins.md.
/// Everything public here is the API promised to plugin authors: do not rename without going through the guide.
/// </summary>
public abstract class RustPlugin
{
	/// <summary>File name without extension (= class name).</summary>
	public string Name { get; internal set; }
	/// <summary>The server's scene.</summary>
	public Scene Scene { get; internal set; }
	/// <summary>What the plugin does, in one sentence: the plugin list of the Escape menu shows it to players (200 characters,
	/// plain text). Empty: the rustlegacy.io/plugins line for a plugin of the site, nothing otherwise.</summary>
	public virtual string Description => "";
	/// <summary>Theme of everything this plugin shows: "modern", "legacy", "rust" or a theme added by <see cref="AddTheme"/>; "": the
	/// server's (rl_plugin_theme). Set it in OnLoaded. An element can have its own (<see cref="PluginMenu.Theme"/>...); a player
	/// who chose their own has it everywhere.</summary>
	protected string Theme { get; set; } = "";
	/// <summary>Adds a theme (<see cref="PluginTheme"/>: colors, images, fonts, borders, CSS per part); same name: replaced. All the
	/// server's plugins can use it, and the host can choose it for everyone.</summary>
	protected void AddTheme( PluginTheme theme ) => PluginHost.AddTheme( this, theme );

	/// <summary><paramref name="sent"/> in JSON, its parts without a theme in the plugin's; the object, which the plugin may send again, stays as it is.</summary>
	string Dressed( object sent, params IThemed[] parts )
	{
		var plain = parts.Where( p => p is not null && string.IsNullOrEmpty( p.Theme ) ).ToList();
		foreach ( var p in plain ) p.Theme = Theme ?? "";
		try { return Json.Serialize( sent ); }
		finally { foreach ( var p in plain ) p.Theme = ""; }
	}

	// ------------------------------------------------------------------ crochets (hôte)

	/// <summary>The plugin has just been loaded (server start or file changed).</summary>
	public virtual void OnLoaded() { }
	/// <summary>The plugin is about to be unloaded (file changed or deleted, shutdown): its commands and timers go by themselves.</summary>
	public virtual void OnUnloaded() { }
	/// <summary>A player has just appeared on the server.</summary>
	public virtual void OnPlayerConnected( RustPlayer player ) { }
	/// <summary>Their loading screen has just gone: they see the world, a welcome window opens here. Once per connection, after
	/// <see cref="OnPlayerConnected"/>.</summary>
	public virtual void OnPlayerReady( RustPlayer player ) { }
	/// <summary>Someone asks to join (before they appear): a text refuses them with that reason (reserved slots, white
	/// list...), null lets them in.</summary>
	public virtual string CanConnect( PluginConnection connection ) => null;
	/// <summary>The server is full and someone goes in its queue: <c>true</c> puts them before the others, right after the staff.</summary>
	public virtual bool GoesFirstInQueue( PluginConnection connection ) => false;
	/// <summary>A player leaves: called before their sleeper and their inventory are saved.</summary>
	public virtual void OnPlayerDisconnected( RustPlayer player ) { }
	/// <summary>A player is about to take damage. <c>true</c>: they take it even with rl_pvp 0; <c>false</c>: they do not take
	/// it; <c>null</c>: the server's rule decides. The first plugin that answers wins.</summary>
	public virtual bool? CanTakeDamage( RustPlayer victim, DamageInfo info ) => null;
	/// <summary>A player has just lost health, their armor counted: <paramref name="lost"/> is what they really lost. Right before <see cref="OnPlayerDeath"/> when
	/// <paramref name="lethal"/>. Hunger, cold and falls come here too (<c>info.Type</c>), a few hundredths at a time for some: keep it cheap.</summary>
	public virtual void OnDamaged( RustPlayer victim, DamageInfo info, float lost, bool lethal ) { }
	/// <summary>The same for a bot or a plugin's NPC, before <see cref="OnBotKilled"/>.</summary>
	public virtual void OnBotDamaged( HostileBot bot, DamageInfo info, float lost, bool lethal ) { }
	/// <summary>A player has just died (their inventory is still full).</summary>
	public virtual void OnPlayerDeath( RustPlayer player, DamageInfo info ) { }
	/// <summary><c>false</c>: no bag on death, the inventory is lost.</summary>
	public virtual bool? CanDropDeathBag( RustPlayer player ) => null;
	/// <summary>A player respawns: a position replaces that of the sleeping bag or the beach.</summary>
	public virtual Vector3? OnPlayerRespawn( RustPlayer player ) => null;
	/// <summary>A player has just respawned, with their starting gear (Rock, Bandage, Torch).</summary>
	public virtual void OnPlayerRespawned( RustPlayer player ) { }
	/// <summary>A living player enters a zone of this plugin (<see cref="AddZone"/>), on foot, by car or teleported.</summary>
	public virtual void OnZoneEnter( RustPlayer player, PluginZone zone ) { }
	/// <summary>A player leaves a zone of this plugin, or dies in it. Not when they disconnect (<see cref="OnPlayerDisconnected"/>).</summary>
	public virtual void OnZoneExit( RustPlayer player, PluginZone zone ) { }
	/// <summary>A position update of a player on foot just came in, up to 30 a second each while they move, so keep it cheap. Not asked for and not
	/// paid for by a server none of whose plugins has it. It cannot refuse the move: <c>player.Teleport( move.From )</c> takes them back.</summary>
	public virtual void OnPlayerMove( RustPlayer player, PlayerMove move ) { }
	/// <summary>This plugin wrote its own <see cref="OnPlayerMove"/>.</summary>
	internal bool HearsMoves { get; set; }
	/// <summary>The server is about to send a player somewhere else: an admin's teleport, the map's, a plugin's, a room's door... Nothing left yet. It cannot refuse,
	/// but a <c>Teleport</c> asked for here replaces this one, and calls no hook.</summary>
	public virtual void OnTeleport( RustPlayer player, Vector3 from, Vector3 to ) { }
	/// <summary>A new view of a player this plugin watches (<see cref="WatchLook"/>), even when they turn without moving. It comes from their own game: a
	/// modified one may send what it likes.</summary>
	public virtual void OnPlayerLook( RustPlayer player, PlayerLook look ) { }
	/// <summary>A supply crate has just been dropped by the plane (it is still falling). <c>crate.WorldPosition</c> follows it;
	/// <c>crate.IsValid</c> turns false when it disappears.</summary>
	public virtual void OnAirdrop( SupplyCrate crate ) { }
	/// <summary>A zombie, a mutant or an animal is about to appear (<paramref name="kind"/>: zombie, mutant or animal;
	/// <paramref name="species"/>: "Wolf", "Fast Zombie"...). <c>false</c>: it does not appear, its spawn point tries again later.</summary>
	public virtual bool? CanSpawnAnimal( string kind, string species, Vector3 position ) => null;

	/// <summary>A player writes in the public chat (not commands nor private messages). null: the message goes out as it is;
	/// "": it is blocked; another text goes out in its place. Each plugin receives the text of the previous one.</summary>
	public virtual string OnPlayerChat( RustPlayer player, string message ) => null;
	/// <summary>Like <see cref="OnPlayerChat"/>, for a line of a chat tab not everyone reads (<paramref name="channel"/>: "Team",
	/// "Room", "Watchers" or the name given to <see cref="CreateChannel"/>): do not copy it in public.</summary>
	public virtual string OnChannelChat( RustPlayer player, string channel, string message ) => null;
	/// <summary>A player comes back to their sleeping body: "You've woken up from 5 minutes of unconsciousness." is about to show. null: it does;
	/// "": nothing is said; another text shows instead. <paramref name="secondsAway"/>: how long they were gone.</summary>
	public virtual string OnWakeUpMessage( RustPlayer player, long secondsAway, string message ) => null;
	/// <summary>A player opens or closes a placed door. <c>true</c>: they can, even if locked; <c>false</c>: they cannot;
	/// <c>null</c>: the game's rule (owner, code, lock).</summary>
	public virtual bool? CanUseDoor( RustPlayer player, GameObject door ) => null;
	/// <summary>A player is about to place an object or a building piece (<paramref name="item"/>: its item, custom ones included), before
	/// the item leaves their inventory. <c>false</c>: refused.</summary>
	public virtual bool? CanBuild( RustPlayer player, ItemDefinition item, Vector3 position ) => null;
	/// <summary>The same once the server has worked out and checked the exact place, after the snapping, and still before the item leaves the inventory
	/// (<see cref="BuildSpot"/>). <c>false</c>: refused. The green ghost on the player's screen does not know it: tell them why.</summary>
	public virtual bool? CanPlace( RustPlayer player, BuildSpot spot ) => null;
	/// <summary>A player has just placed <paramref name="placed"/>: an object (<see cref="DeployableObject"/>) or a building
	/// piece (<see cref="StructurePiece"/>).</summary>
	public virtual void OnBuilt( RustPlayer player, GameObject placed ) { }
	/// <summary>A building piece or a placed object is about to take damage. <c>false</c>: no damage.</summary>
	public virtual bool? CanDamageBuilding( GameObject target, DamageInfo info ) => null;
	/// <summary>A player starts a craft, before its resources are taken. <c>false</c>: refused.</summary>
	public virtual bool? CanCraft( RustPlayer player, ItemDefinition item, int amount ) => null;
	/// <summary>Containers a player crafts from besides their inventory: the chests around them. Asked every second while their crafting window is open, when a craft
	/// starts, and when it ends if it is paid then. The inventory is emptied first. The game does not check who owns them: the plugin does.</summary>
	public virtual List<ItemContainer> CraftFrom( RustPlayer player ) => null;
	/// <summary>This plugin wrote its own <see cref="CraftFrom"/>.</summary>
	internal bool AddsCraftStock { get; set; }
	/// <summary>A player repairs a building piece or a placed object: the price of <paramref name="amount"/> units of repair, in <paramref name="item"/>. The game's is
	/// <paramref name="amount"/> itself; 0: free; <c>null</c>: the game's. Someone who has less repairs for what they have.</summary>
	public virtual int? RepairCost( RustPlayer player, GameObject placed, ItemDefinition item, int amount ) => null;
	/// <summary>A craft just gave its items: <paramref name="count"/> is how many <paramref name="item"/> came at once. An order of 5 crafts of 4 arrows calls it 5 times
	/// with 4; an instant craft, or a server with Legacy's crafting, once with 20. A cancelled or failed craft calls nothing.</summary>
	public virtual void OnCrafted( RustPlayer player, ItemDefinition item, int count ) { }
	/// <summary>Is this player at a workbench? <c>true</c> or <c>false</c> decides for the recipes that need one, the ×3 speed, the crafting window and the HUD;
	/// <c>null</c>: the game's own rule. Asked twice a second for every player, so keep it cheap.</summary>
	public virtual bool? HasWorkbench( RustPlayer player ) => null;
	/// <summary>The world was just wiped: buildings, objects and inventories are gone. <paramref name="full"/>: the blueprints too. Clear here what belongs to the old
	/// world; a plugin that may be off at that moment also compares <see cref="WipedAt"/> with the one it saved.</summary>
	public virtual void OnWipe( bool full ) { }
	/// <summary>The world was just saved: write your own data now (<see cref="SaveData"/>), it then matches the world's. Every minute, and before the server
	/// restarts for an update or the host leaves. The game waits for it: keep it short. A save asked for here is ignored.</summary>
	public virtual void OnWorldSave() { }
	/// <summary>A message of this plugin's script on the player's PC (<see cref="PluginLink.Send"/>). It comes from a machine that may be modified: check
	/// everything, as for a chat command. 1,024 characters at most, about 20 a second. Not called for a player who is watching another plugin's game.</summary>
	public virtual void OnClientMessage( RustPlayer player, string key, string value ) { }
	/// <summary>A player gathers (ore, wood, tree, carcass): a number replaces <paramref name="amount"/> (0: nothing).
	/// Each plugin receives the number of the previous one.</summary>
	public virtual int? OnGather( RustPlayer player, ItemDefinition item, int amount ) => null;
	/// <summary>A loot table has just been drawn, before it fills its container (crate, supply drop, animal bag, bot's
	/// chest): <paramref name="table"/> is the file's name ("junkspawnlist", "airdrop"...). Remove, add (custom items
	/// included), change the amounts of <paramref name="drops"/>; each plugin receives the list of the previous one.</summary>
	public virtual void OnLootSpawned( string table, Vector3 position, List<LootDrop> drops ) { }
	/// <summary>The weather is about to change: <paramref name="next"/> is "clear", "rain" or "storm". <c>false</c>: it does not
	/// change (a shower drawn at random, RAIN / STORM of the admin menu, rl_rain); a plugin's <see cref="SetWeather"/> always goes through.</summary>
	public virtual bool? CanChangeWeather( string next ) => null;
	/// <summary>An item has just entered this player's inventory: picked up, taken from a container, crafted, given, or
	/// the gear they wake up with (not gathering, which has <see cref="OnGather"/>, nor a move inside their inventory, nor
	/// the inventory they find again when connecting).</summary>
	public virtual void OnItemAdded( RustPlayer player, ItemDefinition item, int amount ) { }
	/// <summary>A player just put items in a placed container: box, stash, furnace, campfire... (not a bag, a vehicle's trunk nor a box of
	/// <see cref="OpenBox"/>). Once per item, after the whole move; what a plugin moves calls nothing.</summary>
	public virtual void OnItemStored( RustPlayer player, ItemContainer container, ItemDefinition item, int amount ) { }
	/// <summary>A player just moved items between their inventory and a container, whatever it is (box, bag, sleeper, trunk... not a box of <see cref="OpenBox"/>).
	/// Once per stack, with what really went through: part of a stack, each stack of a Take All, both ways of a swap. Told after the whole move.</summary>
	public virtual void OnItemMoved( RustPlayer player, ItemContainer from, ItemContainer to, ItemStack stack ) { }
	/// <summary>The game just made items and stored what it could (<see cref="ItemOutput"/>): crafts, fires, ore, wood, combined items, blood. Called even when all of it
	/// fits, or nothing. <c>true</c>: this plugin takes charge of what is left (<see cref="ItemOutput.Left"/>), and the game forgets it; otherwise the game does as usual:
	/// on the ground, back in the ore, or lost. <see cref="OnGather"/> comes after.</summary>
	public virtual bool OnItemsMade( ItemOutput output ) => false;
	/// <summary>The contents of a placed container changed: a player, the fire that burns in it, a bot or a plugin. Once per container and frame,
	/// not when the world loads. What plugins change from inside this hook does not call it again.</summary>
	public virtual void OnContainerChanged( ItemContainer container ) { }
	/// <summary>A player is about to use an item: eat, heal, read a blueprint, draw blood. <c>false</c>: nothing
	/// happens and nothing is used up.</summary>
	public virtual bool? CanUseItem( RustPlayer player, ItemDefinition item ) => null;
	/// <summary>A player studies an item with a research kit. <c>false</c>: the recipe is not learned and the kit is not used.</summary>
	public virtual bool? CanResearch( RustPlayer player, ItemDefinition item ) => null;
	/// <summary>A player has just used an item (after its effect): this is where a custom item gets its own effect.</summary>
	public virtual void OnItemUsed( RustPlayer player, ItemDefinition item ) { }
	/// <summary>A player chose the action of a placed custom item (<see cref="PluginItem.UseLabel"/>).</summary>
	public virtual void OnDeployableUse( RustPlayer player, GameObject deployable ) { }
	/// <summary>A player chose the action of an NPC (<see cref="PluginBot.UseLabel"/>).</summary>
	public virtual void OnBotUse( RustPlayer player, HostileBot bot ) { }

	/// <summary>A player is about to take the wheel of a free car. <c>false</c>: refused (they get "You cannot drive this").</summary>
	public virtual bool? CanEnterVehicle( RustPlayer player, Vehicle vehicle ) => null;
	/// <summary>A player has just taken the wheel.</summary>
	public virtual void OnVehicleEnter( RustPlayer player, Vehicle vehicle ) { }
	/// <summary>An occupant wants to get out with the Use key; <c>false</c>: they stay seated (death, destruction, teleport always take them out).</summary>
	public virtual bool? CanExitVehicle( RustPlayer player, Vehicle vehicle ) => null;
	/// <summary>The driver has just got out (key, death, teleport, car removed or destroyed).</summary>
	public virtual void OnVehicleExit( RustPlayer player, Vehicle vehicle ) { }
	/// <summary>A car is about to lose health (bullet, hit, explosion, crash). <c>false</c>: no damage. Goes before rl_pvp:
	/// on a server without PvP, this is where a plugin protects other people's cars.</summary>
	public virtual bool? CanDamageVehicle( Vehicle vehicle, DamageInfo info ) => null;
	/// <summary>A new car is in the world (road, admin, plugin), its tank full; not those read back from the save,
	/// which keep their settings. This is where a plugin sets the trunk and the fuel of every car.</summary>
	public virtual void OnVehicleSpawned( Vehicle vehicle ) { }
	/// <summary>A bag has just appeared on the ground, filled: death of a player or a bot, mutant, broken chest, or the pouch of a
	/// dropped item (<see cref="LootSack.IsDropBag"/>). This is where a plugin gives it a skin (<see cref="LootSack.Skin"/>).</summary>
	public virtual void OnLootBagSpawned( LootSack bag ) { }
	/// <summary>A player is about to open a container (chest, crate, furnace, bag, car trunk, sleeper) or pick up a pouch
	/// or a placed object (Pick Up on a chest, furnace, workbench...).
	/// <c>false</c>: nothing opens.</summary>
	public virtual bool? CanLoot( RustPlayer player, GameObject container ) => null;
	/// <summary>A player has just opened a container (not a box of <see cref="OpenBox"/>).</summary>
	public virtual void OnLootOpened( RustPlayer player, GameObject container ) { }
	/// <summary>It has just closed, whatever the reason: the player, the distance, their death, their departure, or the container is gone (then
	/// <paramref name="container"/> may no longer be valid).</summary>
	public virtual void OnLootClosed( RustPlayer player, GameObject container ) { }
	/// <summary>A player is about to drop an item on the ground. <c>false</c>: they keep it.</summary>
	public virtual bool? CanDropItem( RustPlayer player, ItemDefinition item ) => null;
	/// <summary>A bot is about to go after this player (seen, heard, or who hit it). <c>false</c>: it ignores them.</summary>
	public virtual bool? CanBotTarget( HostileBot bot, RustPlayer player ) => null;
	/// <summary>A bot is about to lose health. <c>false</c>: no damage, and it does not turn on them.</summary>
	public virtual bool? CanDamageBot( HostileBot bot, DamageInfo info ) => null;
	/// <summary>An animal, a mutant or a zombie was hit, before it loses the health: called for every bullet, pellet and blow, the deadly one too
	/// (<see cref="OnAnimalKilled"/> follows). <paramref name="attacker"/>: null when it is not a player.</summary>
	public virtual void OnAnimalDamaged( Animal animal, RustPlayer attacker, DamageInfo info ) { }
	/// <summary>An animal, a mutant or a zombie has just died (statistics, bounties). <paramref name="kind"/> and <paramref name="species"/>
	/// as in <see cref="CanSpawnAnimal"/> (the name of a plugin's mob); <paramref name="killer"/>: null if it is not a player.</summary>
	public virtual void OnAnimalKilled( string kind, string species, Vector3 position, RustPlayer killer, DamageInfo info ) { }
	/// <summary>A bot or a plugin's NPC dies; its bag has not dropped yet. <paramref name="killer"/>: null if it is not a player.</summary>
	public virtual void OnBotKilled( HostileBot bot, RustPlayer killer, DamageInfo info ) { }
	/// <summary>A car has just exploded (its driver is already out); the wreck takes its place.</summary>
	public virtual void OnVehicleDestroyed( Vehicle vehicle, DamageInfo info ) { }
	/// <summary>A player runs a plugin's command (chat, button, menu, key): a text refuses it with that reason (no
	/// /home in the middle of a raid), null lets it through. <paramref name="command"/>: in lower case, without the /.</summary>
	public virtual string CanRunCommand( RustPlayer player, string command, string[] args ) => null;
	/// <summary>A building piece or a placed object is about to fall to the hits: it is still whole (OwnerOf, PlacedItem and its
	/// position answer). Not what collapses with it, nor decay, nor Demolish.</summary>
	public virtual void OnBuildingDestroyed( GameObject target, RustPlayer attacker, DamageInfo info ) { }
	/// <summary>A player has just opened (<paramref name="open"/>) or closed a placed door.</summary>
	public virtual void OnDoorUsed( RustPlayer player, GameObject door, bool open ) { }
	/// <summary>The same, and for the doors of the map too: <paramref name="mapDoor"/>. A plugin only has one of the two to write.</summary>
	public virtual void OnDoorUsed( RustPlayer player, GameObject door, bool open, bool mapDoor )
	{
		if ( !mapDoor ) OnDoorUsed( player, door, open );
	}
	/// <summary>A shot was fired (bullet, arrow) or a hit was given, landed or not, with this item; before the damage. Called for every bullet: keep it short.</summary>
	public virtual void OnAttack( RustPlayer player, ItemDefinition item ) { }
	/// <summary>The server accepted a shot: bullet, pellets (one shot), arrow or rocket (<see cref="PlayerShot"/>). After <see cref="OnAttack"/>. Keep it short.</summary>
	public virtual void OnShot( RustPlayer player, PlayerShot shot ) { }
	/// <summary>That shot hit <paramref name="target"/>: something that can be hurt for a bullet or a pellet (once each), anything for an arrow or a rocket. The server
	/// checked it, no damage is done yet and some may refuse it (<see cref="OnDamaged"/> says what was lost).
	/// <paramref name="point"/>: where, in the world; <paramref name="bone"/>: as in <see cref="DamageInfo.Bone"/>, null without one. A rocket's blast
	/// then hurts those around without this hook, with <see cref="DamageInfo.Shot"/>.</summary>
	public virtual void OnShotHit( RustPlayer player, PlayerShot shot, GameObject target, Vector3 point, string bone ) { }
	/// <summary>A player throws a grenade, a flare or a signal: the server checked it, the item is still theirs. <c>false</c>: they keep it. Their hand makes the gesture
	/// all the same.</summary>
	public virtual bool? CanThrow( RustPlayer player, ItemDefinition item, Vector3 origin, Vector3 direction ) => null;
	/// <summary>A player wants to reload this weapon (not the bow). <c>false</c>: nothing leaves the bag, and their gesture stops at once.</summary>
	public virtual bool? CanReload( RustPlayer player, ItemDefinition item ) => null;
	/// <summary>An accepted reload starts. Bullet by bullet (Shotgun, Bolt Action Rifle), the bullets go in afterwards, one at a time.</summary>
	public virtual void OnReload( RustPlayer player, ItemDefinition item ) { }
	/// <summary>A player takes an item in hand. <c>false</c>: it is put away at once, and the host refuses their shots and hits.</summary>
	public virtual bool? CanHoldItem( RustPlayer player, ItemDefinition item ) => null;
	/// <summary>A player chose the action of a prop of this plugin (<see cref="SetPropUse"/>).</summary>
	public virtual void OnPropUse( RustPlayer player, GameObject prop ) { }
	/// <summary>A prop of this plugin that has health (<see cref="SetPropHealth"/>) has just been hit; <paramref name="attacker"/>: null
	/// if it is not a player. At 0 (<see cref="PropHealth"/>), it disappears right after.</summary>
	public virtual void OnPropDamaged( GameObject prop, RustPlayer attacker, DamageInfo info ) { }
	/// <summary>The player clicked with what <see cref="StartPlacing"/> gave them: where the model stood on their screen, as <see cref="SpawnProp"/> takes it.
	/// Nothing is placed by itself: the plugin does it, or refuses.</summary>
	public virtual void OnPlaced( RustPlayer player, Vector3 position, float yaw, float pitch, float roll ) { }
	/// <summary>Another key while placing: "remove" (right click, at what they look at), "undo" or "menu".</summary>
	public virtual void OnPlacingKey( RustPlayer player, string key ) { }
	/// <summary>The contents of a chest opened by this plugin (<see cref="OpenBox"/>) changed: this is where to save them.</summary>
	public virtual void OnBoxChanged( RustPlayer player, string id, List<WorldSave.SlotData> contents ) { }
	/// <summary>The player dragged a card from one box to another in a window of this plugin (<see cref="PluginMenu.Boxes"/>). The host checked that
	/// the window showed that card there and that the other box takes it. Answer with <see cref="ShowMenu"/> and the new state; without an answer, the
	/// card goes back to its place.</summary>
	public virtual void OnMenuDrop( RustPlayer player, string card, string from, string to ) { }
	/// <summary>What this plugin's tile says in the plugin menu (<see cref="AddTile"/>), in a few words: "Kit ready",
	/// "3 playing"; "": nothing. Asked every 5 seconds while the menu is open: keep it short. Several tiles: the first one carries it.</summary>
	public virtual string TileNote( RustPlayer player ) => "";
	/// <summary>Another plugin calls this one (<see cref="CallPlugin"/>): the answer, or null if <paramref name="method"/> is not known.</summary>
	public virtual string OnPluginCall( string method, string[] args ) => null;
	/// <summary>Same call, with the values as they are (<see cref="CallPlugin{T}"/>): a player, a Vector3, a number, without going through text.
	/// By default, answers with the text version above (a player becomes their SteamId in it): a plugin only has one of the two to write.
	/// Text calls arrive here too.</summary>
	public virtual object OnPluginCall( string method, object[] args ) => OnPluginCall( method, PluginHost.CallTexts( args ) );

	// ------------------------------------------------------------------ outils

	/// <summary>Chat command <c>/name</c>. <paramref name="handler"/> receives the player and the words that follow
	/// (<see cref="ChatCommand"/>: a single parameter, scripts cannot pass an Action with two).
	/// <paramref name="args"/> shows in the chat suggestions and /help, for example "join | leave".</summary>
	protected void AddCommand( string name, Action<ChatCommand> handler, string help = "", bool adminOnly = false, string args = "" ) =>
		PluginHost.AddCommand( this, name.TrimStart( '/' ), handler, help, adminOnly, args );

	/// <summary>Runs <paramref name="action"/> once in <paramref name="seconds"/> seconds.</summary>
	protected void After( float seconds, Action action ) => PluginHost.AddTimer( this, seconds, 0f, action );
	/// <summary>Runs <paramref name="action"/> every <paramref name="seconds"/> seconds.</summary>
	protected void Every( float seconds, Action action ) => PluginHost.AddTimer( this, seconds, MathF.Max( 0.1f, seconds ), action );

	// created on first use: the script host builds plugins without running this class's field initializers (reports of 18/12: null here)
	Dictionary<string, Dictionary<string, string>> _translations;

	/// <summary>This plugin's texts in another language, "fr", "de", "es", "it", "pl", "pt", "ru", "tr" or "uk": the English text, then its translation. In
	/// OnLoaded. The labels and descriptions of its tiles and commands are then shown translated by themselves.</summary>
	protected void AddTranslations( string language, Dictionary<string, string> texts ) => (_translations ??= new( StringComparer.OrdinalIgnoreCase ))[language ?? ""] = texts ?? new();
	/// <summary><paramref name="english"/> in the language this player reads, {0}, {1}... replaced by <paramref name="values"/>; in English
	/// when <see cref="AddTranslations"/> has nothing for it.</summary>
	protected string T( RustPlayer player, string english, params object[] values ) => Lang.Fill( Translated( player, english ), values );
	/// <summary>The language this player's game is in: "en", "fr", "de", "es", "it", "pl", "pt", "ru", "tr" or "uk".</summary>
	protected string LanguageOf( RustPlayer player ) => Lang.Of( player );

	internal string Translated( RustPlayer player, string english ) =>
		english is not null && _translations is { Count: > 0 } && _translations.GetValueOrDefault( Lang.Of( player ) )?.GetValueOrDefault( english ) is { } found ? found : english;

	/// <summary>What others may read of a text this player writes through a command of yours ("/c hello"): "" when an admin muted them (they are
	/// told) or a plugin blocks it, as for a line of the chat tab <paramref name="channel"/>.</summary>
	protected string FilterChat( RustPlayer player, string text, string channel = "" )
	{
		if ( !player.IsValid() || string.IsNullOrWhiteSpace( text ) ) return "";
		if ( AdminMutes.Of( player.SteamId, voice: false ) is { } mute ) { player.ChatSystem( AdminMutes.Notice( mute, voice: false ) ); return ""; }
		return PluginHost.ChannelChat( player, channel == "" ? Name : channel, text ).Trim();
	}

	/// <summary>Chat line for this player alone, after [Name]. Rich text: &lt;b&gt;, &lt;i&gt;, &lt;u&gt;, &lt;s&gt;,
	/// &lt;color=#ff8800&gt; or &lt;color=orange&gt;, &lt;size=20&gt; (<see cref="RichChat"/>).</summary>
	protected void Reply( RustPlayer player, string text )
	{
		if ( player.IsValid() ) player.PluginSay( text, Name );
	}
	/// <summary>Chat line for everyone (rich text as in <see cref="Reply"/>).</summary>
	protected void Broadcast( string text )
	{
		foreach ( var p in Players ) Reply( p, text );
	}
	/// <summary>Chat line made of parts: text, link, small button, icon (<see cref="PluginChat"/>); a click, with the chat open, runs a chat
	/// command with the player's rights. Also after [Name].</summary>
	protected void Reply( RustPlayer player, PluginChat line )
	{
		if ( player.IsValid() && line is not null ) player.PluginSayParts( Json.Serialize( line.Bounded( RustPlayer.MaxPluginCommand ) ), Name );
	}
	protected void Broadcast( PluginChat line )
	{
		foreach ( var p in Players ) Reply( p, line );
	}

	/// <summary>An emoji of the server: <c>:name:</c> in the chat becomes <paramref name="image"/>, a file of the plugins folder ("emojis/pepe.png";
	/// png, jpg, webp or still gif, 64 KB and 256 pixels at most), an https image of an allowed site or an image of the game. Set it in OnLoaded, no
	/// limit on how many: each image is only sent when it is first shown. false: refused, the console says why.</summary>
	protected bool AddEmoji( string name, string image ) => PluginEmojis.Add( this, name, image );
	/// <summary>All the images of a folder inside the plugins folder, each under its file's name; called again, it follows what changed there. Returns how
	/// many.</summary>
	protected int AddEmojis( string folder ) => PluginEmojis.AddFolder( this, folder );

	/// <summary>Notice in the middle of this player's screen, like the game's ("Door is now locked").
	/// <paramref name="icon"/>: a character or a FontAwesome glyph ("\uf155" the dollar); "": chosen from the text.</summary>
	protected void Notify( RustPlayer player, string text, string icon = "", float seconds = 4f )
	{
		if ( player.IsValid() && PluginHost.CanUse( this, player ) )
			player.PluginNotify( Math.Clamp( seconds, 1f, 15f ), icon ?? "", RichChat.Strip( text ?? "" ) );
	}

	/// <summary>Styled notice (<see cref="PluginNotice"/>: card, banner, big text or the game's own; color, icon,
	/// place, animation, time bar, sound, CSS).</summary>
	protected void Notify( RustPlayer player, PluginNotice notice )
	{
		if ( !player.IsValid() || notice is null || !PluginHost.CanUse( this, player ) ) return;
		var id = notice.Id;
		if ( !string.IsNullOrEmpty( id ) ) notice.Id = $"{Name}.{id}";
		player.ShowPluginNotice( Dressed( notice, notice ) );
		notice.Id = id;   // the plugin may send the same object to several players
		if ( string.IsNullOrWhiteSpace( notice.Sound ) ) return;
		if ( !SoundBank.Has( notice.Sound ) ) PluginContent.Path( notice.Sound );
		player.PluginSoundHere( notice.Sound );
	}
	/// <summary>The same for every player.</summary>
	protected void NotifyAll( PluginNotice notice )
	{
		foreach ( var p in Players ) Notify( p, notice );
	}
	/// <summary>Removes a notice still on screen (<see cref="PluginNotice.Id"/>).</summary>
	protected void CloseNotice( RustPlayer player, string id )
	{
		if ( player.IsValid() && !string.IsNullOrEmpty( id ) ) player.ClosePluginNotice( $"{Name}.{id}" );
	}

	/// <summary>Plays a draw on this player's screen (<see cref="PluginReel"/>: case opening, slot machine), animated by their machine. The plugin
	/// chooses the result before and gives it after (<c>After( reel.Seconds, ... )</c>).</summary>
	protected void ShowReel( RustPlayer player, PluginReel reel )
	{
		if ( player.IsValid() && reel is not null && PluginHost.CanUse( this, player ) ) player.ShowPluginReel( Dressed( reel, reel ) );
	}

	/// <summary>Free block on this player's HUD (<see cref="PluginHudBlock"/>: anywhere on screen, icon, bar,
	/// countdown, CSS). Same <paramref name="id"/>: replaced.</summary>
	protected void SetHud( RustPlayer player, string id, PluginHudBlock block )
	{
		if ( !player.IsValid() || block is null ) return;
		if ( !PluginHost.CanUse( this, player ) ) { RemoveHud( player, id ); return; }
		block.Stamp = block.Countdown > 0f || block.Animation == "shake" ? Time.Now : 0f;
		Set( player.PluginBlocks, $"{Name}.{id}", $"{Name}.{id}\t{Dressed( block, block )}" );
	}
	protected void RemoveHud( RustPlayer player, string id )
	{
		if ( player.IsValid() ) Remove( player.PluginBlocks, $"{Name}.{id}" );
	}

	/// <summary>Changes the look of a part of the game's HUD for this player (<see cref="HudLook.Parts"/>: "status", "belt.slot",
	/// "notice.text"...) with CSS ("color: #ff8800; font-size: 22px"; "display: none" hides it). "": the game's.</summary>
	protected void SetHudStyle( RustPlayer player, string part, string css )
	{
		if ( !player.IsValid() ) return;
		if ( !HudLook.Parts.Contains( part ) ) { Log.Warning( $"[{Name}] SetHudStyle: no part '{part}' ({string.Join( ", ", HudLook.Parts )})" ); return; }
		if ( !string.IsNullOrWhiteSpace( css ) && PluginCss.Safe( css ) == "" ) Log.Warning( $"[{Name}] SetHudStyle {part}: nothing usable in '{css}'" );
		SetLook( player, part, css );
	}
	/// <summary>Changes a word of the HUD (<see cref="HudLook.Words"/>: "health", "food", "rads"). "": the game's.</summary>
	protected void SetHudWord( RustPlayer player, string word, string text )
	{
		if ( !player.IsValid() ) return;
		if ( !HudLook.Words.Contains( word ) ) { Log.Warning( $"[{Name}] SetHudWord: no word '{word}' ({string.Join( ", ", HudLook.Words )})" ); return; }
		SetLook( player, $"={word}", text );
	}
	void SetLook( RustPlayer player, string part, string value )
	{
		var id = $"{Name}.{part}";
		if ( string.IsNullOrWhiteSpace( value ) || !PluginHost.CanUse( this, player ) ) Remove( player.PluginStyles, id );
		else Set( player.PluginStyles, id, $"{id}\t{part}\t{value.Replace( '\t', ' ' ).Replace( '\n', ' ' ).Replace( '\r', ' ' )}" );
	}

	/// <summary>Gives this player a minimap (<see cref="PluginMinimap"/>: corner, size, zoom, shape, colors and what it
	/// shows); calling it again changes it. Only one per player: the last one asked for.</summary>
	protected void SetMinimap( RustPlayer player, PluginMinimap map )
	{
		if ( !player.IsValid() || map is null || !PluginHost.CanUse( this, player ) ) return;
		if ( map.Corner is not ("topleft" or "topright" or "bottomleft" or "bottomright") ) map.Corner = "topright";
		player.PluginMap = $"{Name}\t{Json.Serialize( map )}";
	}
	protected void RemoveMinimap( RustPlayer player )
	{
		if ( player.IsValid() && player.PluginMap?.StartsWith( $"{Name}\t" ) == true ) player.PluginMap = "";
	}
	/// <summary>Icon on this player's minimap and map (G), at a point. Same <paramref name="id"/>: replaced.</summary>
	protected void SetMapIcon( RustPlayer player, string id, Vector3 position, PluginMapIcon icon )
	{
		if ( icon is null ) return;
		icon.Follows = "";
		icon.At = FormattableString.Invariant( $"{position.x:0},{position.y:0}" );
		SetIcon( player, id, icon );
	}
	/// <summary>The same, following a networked object (a player: <c>target.GameObject</c>, a car, a bot): each machine
	/// moves it itself, nothing goes over the network.</summary>
	protected void SetMapIcon( RustPlayer player, string id, GameObject target, PluginMapIcon icon )
	{
		if ( icon is null || !target.IsValid() ) return;
		icon.Follows = target.Id.ToString();
		icon.At = "";
		SetIcon( player, id, icon );
	}
	void SetIcon( RustPlayer player, string id, PluginMapIcon icon )
	{
		if ( !player.IsValid() ) return;
		if ( PluginHost.CanUse( this, player ) ) Set( player.PluginMapIcons, $"{Name}.{id}", $"{Name}.{id}\t{Json.Serialize( icon )}" );
		else RemoveMapIcon( player, id );
	}
	protected void RemoveMapIcon( RustPlayer player, string id )
	{
		if ( player.IsValid() ) Remove( player.PluginMapIcons, $"{Name}.{id}" );
	}

	/// <summary>Shows (<c>true</c>) or hides (<c>false</c>) this player's compass; <c>null</c>: the server's setting (rl_compass).</summary>
	protected void SetCompass( RustPlayer player, bool? shown )
	{
		if ( !player.IsValid() ) return;
		player.PluginCompass = shown == null ? 0 : shown == true ? 1 : 2;
		PluginHost.Hold( this, player, "compass", () => player.PluginCompass = 0 );
	}

	/// <summary>Gives this player a crosshair (<see cref="PluginCrosshair"/>: a shape or an image), whatever their options; call it again to change it. The
	/// held item's own (<see cref="PluginItem.Crosshair"/>) comes before it.</summary>
	protected void SetCrosshair( RustPlayer player, PluginCrosshair crosshair )
	{
		if ( player.IsValid() && crosshair is not null && PluginHost.CanUse( this, player ) ) player.PluginCross = $"{Name}\t{Json.Serialize( crosshair )}";
	}
	/// <summary>Gives them back their own.</summary>
	protected void RemoveCrosshair( RustPlayer player )
	{
		if ( player.IsValid() && player.PluginCross?.StartsWith( $"{Name}\t" ) == true ) player.PluginCross = "";
	}

	/// <summary>Glowing outline around a networked object (player, bot, animal, car, bag), seen by this player alone, through
	/// walls or not (<see cref="PluginGlow"/>). Same <paramref name="id"/>: replaced.</summary>
	protected void SetGlow( RustPlayer player, string id, GameObject target, PluginGlow glow )
	{
		if ( !player.IsValid() || !target.IsValid() || glow is null ) return;
		glow.Target = target.Id.ToString();
		if ( PluginHost.CanUse( this, player ) ) Set( player.PluginGlows, $"{Name}.{id}", $"{Name}.{id}\t{Json.Serialize( glow )}" );
		else RemoveGlow( player, id );
	}
	protected void RemoveGlow( RustPlayer player, string id )
	{
		if ( player.IsValid() ) Remove( player.PluginGlows, $"{Name}.{id}" );
	}

	// ------------------------------------------------------------------ salons (PluginRoom)

	/// <summary>Opens a room (<see cref="PluginRoom"/>): a match that exists only for its players, anywhere, even in the same place as
	/// another. Closed when the plugins restart. Null if there are already 999.</summary>
	protected PluginRoom CreateRoom( string title = "" ) => PluginRoom.Create( this, title );
	/// <summary>A room that is kept: opened again as it was (buildings, placed objects and their contents, doors and codes, cars, cut trees,
	/// sky), empty the first time, or the one of that name if it is already open. Players, bags, bots and props are not saved. It goes into the
	/// world's save and a wipe erases it; <paramref name="keep"/>: it stays after a wipe and serves all the lobby's saves
	/// (<c>plugins/data/rooms/</c>), survival items left there too.
	/// <para><paramref name="lives"/>: a second island, where everyone has another life. <see cref="PluginRoom.Add"/> puts aside what they have on the island and resumes their life
	/// there where they left it (place, inventory, health), or starts it at random with the starting kit; <see cref="PluginRoom.Remove"/> does the reverse. They
	/// die, respawn and sleep there as on the island. If they disconnect inside, they have a sleeper in both and come back inside.
	/// Blueprints are shared.</para>
	/// <para>Only a-z, 0-9 and - tell two names apart (capitals do not count): a second name that differs by nothing else is refused, null, and the console says why.</para></summary>
	protected PluginRoom OpenSavedRoom( string name, string title = "", bool keep = false, bool lives = false ) => PluginRoom.OpenSaved( this, name, title, keep, lives );
	/// <summary>Closes the saved room of that name and erases its save.</summary>
	protected void DeleteSavedRoom( string name ) => PluginRoom.DeleteSaved( this, name );
	/// <summary>The room of a player or an object, even another plugin's; null on the island.</summary>
	protected PluginRoom RoomOf( RustPlayer player ) => player.IsValid() ? PluginRoom.At( player.GameObject ) : null;
	protected PluginRoom RoomOf( GameObject thing ) => PluginRoom.At( thing );
	/// <summary>The open room with this <see cref="PluginRoom.Id"/>, another plugin's too; null: none.</summary>
	protected PluginRoom FindRoom( int id ) => PluginRoom.Find( id );
	/// <summary>What happens to the world in a room (damage, deaths, building, gathering, loot, cars) is only announced to the room's plugin.
	/// <c>true</c>: this one hears it too (a log, for example), <see cref="RoomOf(RustPlayer)"/> tells where it comes from.</summary>
	public virtual bool HearsRooms => false;
	/// <summary><c>false</c>: this spectator of a room of the plugin (<see cref="PluginRoom.Watch"/>) cannot watch this player (in teams, an
	/// eliminated player only follows their own). Asked several times per second.</summary>
	public virtual bool CanWatch( RustPlayer watcher, RustPlayer target ) => true;

	/// <summary>A chat tab only its members read (<see cref="PluginChannel"/>), color "#rrggbb"; the same one if this plugin already opened it.
	/// Closed when the plugins restart. A room and a match team already have their own.</summary>
	protected PluginChannel CreateChannel( string name, string color = "#ffffff" ) => PluginChannel.Create( this, name, color );

	// ------------------------------------------------------------------ mini-games (Games window, PluginGameInfo)

	/// <summary>Puts this mini-game in the Games window (/games); call it in OnLoaded, and again to change its choices.</summary>
	protected void ListGame( PluginGameInfo game ) => PluginHost.ListGame( this, game );
	/// <summary>Two fields to add to <see cref="PluginGameInfo.Fields"/>: the match's time of day ("Dawn", "Day", "Sunset", "Night", "Same as the
	/// island") and whether it is frozen. <c>room.SetSky( options )</c> applies them to its room.</summary>
	protected List<PluginMenuField> SkyFields( string time = "Day" ) => PluginGames.SkyFields( time );
	/// <summary>The "place" field to add to <see cref="PluginGameInfo.Fields"/>: "Random", then these places, then "Vote" if <paramref name="vote"/>.
	/// <paramref name="value"/>: the first choice, "Random" otherwise.</summary>
	protected PluginMenuField PlaceField( List<string> places, string value = "", bool vote = false ) => PluginGames.PlaceField( places, value, vote );
	/// <summary>The chosen place, or one of these places at random for "Random" or a choice that no longer exists.</summary>
	protected string PickPlace( string picked, List<string> places ) => PluginGames.PickPlace( picked, places );
	/// <summary>Shows a player the vote for the place of their match: a click sends "<paramref name="command"/> 2", to pass to <see cref="PlaceVote.Cast"/>.</summary>
	protected void ShowVote( RustPlayer player, PlaceVote vote, string command, string color = "#ccff00" )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Where do you want to play?", Icon = "how_to_vote", Color = color };
		for ( var i = 0; i < vote.Choices.Count; i++ )
			menu.Buttons.Add( new PluginMenuButton { Label = vote.Choices[i], Icon = "place", Note = vote.Count( i ) == 1 ? Lang.Msg( "{0} vote", 1 ) : Lang.Msg( "{0} votes", vote.Count( i ) ), Selected = vote.Of( player.SteamId ) == i, Command = $"{command} {i + 1}" } );
		ShowMenu( player, menu );
	}
	/// <summary>Opens the Games window on this mini-game: the answer to its command alone ("/arena").</summary>
	protected void ShowGames( RustPlayer player ) => PluginHost.ShowGames( this, player );
	/// <summary>Puts this player in the fullest public match (<see cref="OnMatchJoin"/>), else in a new one with the server's
	/// settings (<see cref="OnMatchCreate"/>): "/arena join".</summary>
	protected void PlayGame( RustPlayer player ) => PluginHost.PlayGame( this, player );
	/// <summary>The card of who opened a private match that waits for its friends (<see cref="PluginMatch.MayStart"/>): how many are there, and Y starts it:
	/// this plugin's <see cref="OnPluginCall"/> gets "start" and the match's Id. <paramref name="here"/> 0 takes it off their screen.</summary>
	protected void StartCard( RustPlayer player, int here, float seconds = 180f )
	{
		if ( player.IsValid() ) PluginHost.StartCard( this, player, here, seconds );
	}
	/// <summary>Why this player cannot enter a match now (dead, in a car, flying, frozen, in another mini-game, a fight
	/// less than 30 seconds ago), "" if they can. A spectator of a room of this plugin can.</summary>
	protected string CannotPlay( RustPlayer player )
	{
		if ( !player.IsValid() ) return /*lang*/ "You cannot play now.";
		if ( player.IsDead ) return /*lang*/ "Respawn first.";
		if ( player.Seated || player.DrivingVehicle.IsValid() ) return /*lang*/ "Get out of the vehicle first.";
		// with a value, so in English: a plugin glues the answer into its own text, where a Lang.Msg could not be read
		if ( Playing( player ) != "" ) return $"Leave {Playing( player )} first.";
		if ( RoomOf( player ) is { } room && room.Plugin != this ) return player.Watching ? /*lang*/ "Stop watching first." : /*lang*/ "Leave the game you are in first.";
		if ( PluginHost.GameRefusal( this, player ) is { } refusal ) return refusal;   // jailed, or in a raid, since they queued
		if ( player.IsFrozen ) return /*lang*/ "You cannot play now.";
		if ( player.Watching ) return "";
		if ( player.IsFlying || player.GodMode || player.HideBody ) return /*lang*/ "Stop flying and turn off your admin modes first.";
		return player.SinceFight < 30f ? /*lang*/ "Not within 30 seconds of a fight." : "";
	}
	/// <summary>The matches in progress, as this player sees them (<see cref="PluginMatch.Inside"/>). Asked every 5 seconds while the
	/// window is open.</summary>
	public virtual List<PluginMatch> Matches( RustPlayer player ) => null;
	/// <summary>This player creates a match and enters it. <paramref name="options"/>: the value of each field of <see cref="PluginGameInfo.Fields"/>,
	/// already checked. A private match should give neither prize nor ranking.</summary>
	public virtual void OnMatchCreate( RustPlayer player, Dictionary<string, string> options, bool isPrivate ) { }
	/// <summary>This player enters this match; room left, invitation and confirmation are checked, not <see cref="CannotPlay"/>.</summary>
	public virtual void OnMatchJoin( RustPlayer player, PluginMatch match ) { }
	/// <summary>This player leaves the match they are in (<see cref="PluginMatch.Inside"/>).</summary>
	public virtual void OnMatchLeave( RustPlayer player ) { }
	/// <summary>This player wants to watch this match: by default they enter its room, if they could play (<see cref="CannotPlay"/>).</summary>
	public virtual void OnMatchWatch( RustPlayer player, PluginMatch match )
	{
		var why = CannotPlay( player );
		if ( why == "" && !match.Room.Watch( player ) ) why = /*lang*/ "You cannot watch now.";
		if ( why != "" ) Reply( player, why );
	}

	/// <summary>To call as a match ends, its players still in it: each SteamID's score, higher is better, the same for a whole team. Every plugin hears it
	/// (<see cref="OnMatchOver"/>).</summary>
	protected void MatchOver( string id, Dictionary<string, int> scores ) => PluginHost.MatchOver( this, id, scores );
	/// <summary>A match of <paramref name="game"/> (its <see cref="PluginGameInfo.Command"/>) ended. Its players are still in it: move nobody from here.</summary>
	public virtual void OnMatchOver( string game, string id, Dictionary<string, int> scores ) { }

	// ------------------------------------------------------------------ Archipelago (ApLink)

	/// <summary>The room let this slot in, again after each lost connection. Every item follows in <see cref="OnApItems"/>.</summary>
	public virtual void OnApConnected( ApRoom room ) { }
	/// <summary>The room said no (slot, password, version), or the address is not one: there is no new try.</summary>
	public virtual void OnApRefused( string reason ) { }
	/// <summary>Items for this slot, from the <paramref name="index"/>th. The server sends the whole list again (index 0) at each
	/// connection: count what was already given, and save that count.</summary>
	public virtual void OnApItems( int index, List<ApItem> items ) { }
	/// <summary>Checks the server has now: ours it confirms, or another client's of the same slot.</summary>
	public virtual void OnApChecked( List<long> locations ) { }
	/// <summary>A line of the room about this slot, or something someone said: in color, ready for <see cref="Broadcast"/>.</summary>
	public virtual void OnApMessage( string text ) { }
	/// <summary>The connection dropped, or the first try got no answer. The game keeps trying, 60 s apart at most.</summary>
	public virtual void OnApDisconnected() { }

	/// <summary>Plays a slot of an Archipelago room ("archipelago.gg:12345"), on the host. One plugin at a time; it ends with the plugin.
	/// A plugin not called Archipelago must be named in rl_plugins_http by the server owner, else <see cref="OnApRefused"/>.</summary>
	protected void ApConnect( string address, string slot, string password ) => ApLink.Open( this, address, slot, password );
	protected void ApDisconnect() => ApLink.Close( this );
	protected bool ApOnline => ApLink.Online( this );
	/// <summary>What the Archipelago world decided for this slot, read into a class of the plugin; null before <see cref="OnApConnected"/>.</summary>
	protected T ApSlotData<T>() where T : class => ApLink.SlotData( this ) is { } data ? Json.Deserialize<T>( data.ToJsonString() ) : null;
	/// <summary>Sends checks. Nothing while offline: keep them until <see cref="OnApChecked"/> names them. <paramref name="by"/>: the player who did
	/// them, named instead of the slot in this world's own lines (<see cref="OnApMessage"/>).</summary>
	protected void ApCheck( List<long> locations, string by = "" ) { if ( locations is { Count: > 0 } ) ApLink.Check( this, locations, by ); }
	/// <summary>This slot reached its goal. Nothing while offline: say it again at each connection.</summary>
	protected void ApGoal() => ApLink.Post( this, ApProtocol.Goal() );
	/// <summary>Says something in the room; a line starting with ! is a command of the server (!hint, !missing).</summary>
	protected void ApSay( string text ) { if ( !string.IsNullOrWhiteSpace( text ) ) ApLink.Post( this, ApProtocol.Say( text.Trim().Truncate( 300 ) ) ); }
	/// <summary>The other mini-games of the Games window this player may use.</summary>
	protected List<PluginGameInfo> OtherGames( RustPlayer player ) => PluginHost.OtherGames( this, player );
	/// <summary>Brings these players together in a new private match of a mini-game, with the server's settings: its <see cref="PluginMatch.Id"/>, "" when
	/// nobody could come in. Each one the game refuses is told why, and may still join as long as it is open.</summary>
	protected string PlayTogether( string game, List<RustPlayer> players ) => PluginHost.PlayTogether( game, players );
	/// <summary>The match of a mini-game this player is in, or waits for; null: none.</summary>
	protected PluginMatch MatchIn( string game, RustPlayer player ) => PluginHost.MatchIn( game, player );
	/// <summary>Every match of a mini-game as this player would see it in the Games window, private ones too; empty: none, or no such game.</summary>
	protected List<PluginMatch> MatchesOf( string game, RustPlayer player ) => PluginHost.MatchesOf( game, player );

	/// <summary>The helpers that <see cref="PluginRoom"/> has too. Not "protected internal": the script engine then refuses them to the plugins
	/// (Meteor, Recycler and SafeZones no longer loaded, 07/12); not "public": the docs list the protected ones.</summary>
	internal static class ForRoom
	{
		internal static string CannotPlay( RustPlugin on, RustPlayer player ) => on.CannotPlay( player );   // asked by PluginHost
		internal static void Reply( RustPlugin on, RustPlayer player, string text ) => on.Reply( player, text );
		internal static void Notify( RustPlugin on, RustPlayer player, PluginNotice notice ) => on.Notify( player, notice );
		internal static ItemContainer SpawnLootBag( RustPlugin on, Vector3 position, string title, string skin, float seconds, int slots, string model ) => on.SpawnLootBag( position, title, skin, seconds, slots, model );
		internal static GameObject SpawnProp( RustPlugin on, string asset, Vector3 position, float yaw, bool solid, float pitch, float roll ) => on.SpawnProp( asset, position, yaw, solid, pitch, roll );
		internal static GameObject SpawnBall( RustPlugin on, string asset, Vector3 position, float kg, float bounce ) => on.SpawnBall( asset, position, kg, bounce );
		internal static GameObject SpawnPoster( RustPlugin on, PluginPoster picture, Vector3 position, Vector3 normal, GameObject target, RustPlayer by, int max ) => on.SpawnPoster( picture, position, normal, target, by, max );
		internal static GameObject SpawnText( RustPlugin on, Vector3 position, string text, string color, float size, float meters ) => on.SpawnText( position, text, color, size, meters );
		internal static GameObject SpawnSign( RustPlugin on, Vector3 position, PluginSign sign, float yaw ) => on.SpawnSign( position, sign, yaw );
		internal static GameObject SpawnBoard( RustPlugin on, Vector3 position, float yaw, PluginBoard board ) => on.SpawnBoard( position, yaw, board );
		internal static PluginZone AddZone( RustPlugin on, string id, Vector3 center, float radius, float height ) => on.AddZone( id, center, radius, height );
		internal static PluginZone AddBoxZone( RustPlugin on, string id, Vector3 center, float length, float width, float height, float yaw ) => on.AddBoxZone( id, center, length, width, height, yaw );
		internal static PluginZone FindZone( RustPlugin on, string id ) => on.FindZone( id );
		internal static void PlaySound( RustPlugin on, string asset, Vector3 position, float meters ) => on.PlaySound( asset, position, meters );
		internal static void PlayEffect( RustPlugin on, PluginEffect effect, Vector3 position, Vector3 direction, float meters ) => on.PlayEffect( effect, position, direction, meters );
		internal static Animal SpawnMob( RustPlugin on, string name, Vector3 position ) => on.SpawnMob( name, position );
		internal static GameObject SpawnResource( RustPlugin on, string name, Vector3 position ) => on.SpawnResource( name, position );
		internal static HostileBot SpawnBot( RustPlugin on, string name, Vector3 position, float yaw ) => on.SpawnBot( name, position, yaw );
		internal static Vector3? FreeSpot( RustPlugin on, Vector3 center, float meters ) => on.FreeSpot( center, meters );
		internal static void CallAirdrop( RustPlugin on, Vector3 near ) => on.CallAirdrop( near );
		internal static SupplyPlane SpawnPlane( RustPlugin on, Vector3 over, float meters, float yaw, float speed ) => on.SpawnPlane( over, meters, yaw, speed );
		internal static Vehicle SpawnVehicle( RustPlugin on, string name, Vector3 position, float yaw, int fuel ) => on.SpawnVehicle( name, position, yaw, fuel );
	}

	// ------------------------------------------------------------------ the game's teams (TeamBook)

	TeamBook Teams => Scene?.GetAllComponents<WorldSave>().FirstOrDefault()?.Teams;
	void ShowTeams() => Scene.GetAllComponents<WorldSave>().FirstOrDefault()?.RefreshTeams();

	/// <summary>SteamIDs of the members of a player's team, online or not, the leader first; empty if they have none.</summary>
	protected List<string> TeamOf( string steamId ) => Teams?.Of( steamId )?.Members.Select( m => m.SteamId ).ToList() ?? new List<string>();

	/// <summary>Puts these players in a new team, led by the first; each leaves their own. <c>false</c>, nothing
	/// changes: teams off (rl_team_size) or more players than the limit.</summary>
	protected bool CreateTeam( IEnumerable<RustPlayer> players )
	{
		var list = players?.Where( p => p.IsValid() && !string.IsNullOrEmpty( p.SteamId ) ).Distinct().ToList() ?? new();
		if ( Teams is not { } book || list.Count == 0 || list.Count > TeamBook.MaxSize( ServerConfig.TeamSize ) ) return false;
		foreach ( var p in list ) book.Leave( p.SteamId );
		book.Create( list[0].SteamId, list[0].DisplayName, ServerConfig.TeamSize );
		foreach ( var p in list.Skip( 1 ) ) book.Join( p.SteamId, p.DisplayName, list[0].SteamId, list[0].DisplayName, ServerConfig.TeamSize );
		ShowTeams();
		return true;
	}
	/// <summary>Puts a player in <paramref name="mate"/>'s team (created if they have none), without an invitation; they leave their own.
	/// <c>false</c>, nothing changes: teams off or team full.</summary>
	protected bool AddToTeam( RustPlayer player, RustPlayer mate )
	{
		if ( !player.IsValid() || !mate.IsValid() || Teams is not { } book
			|| !book.Join( player.SteamId, player.DisplayName, mate.SteamId, mate.DisplayName, ServerConfig.TeamSize ) ) return false;
		ShowTeams();
		return true;
	}
	/// <summary>The same by SteamID, for players who are offline, one or both.</summary>
	protected bool AddToTeam( string steamId, string mateSteamId )
	{
		steamId = steamId?.Trim() ?? "";
		mateSteamId = mateSteamId?.Trim() ?? "";
		if ( !Permissions.IsSteamId( steamId ) || !Permissions.IsSteamId( mateSteamId ) || Teams is not { } book
			|| !book.Join( steamId, TeamName( steamId ), mateSteamId, TeamName( mateSteamId ), ServerConfig.TeamSize ) ) return false;
		ShowTeams();
		return true;
		// their SteamID when nobody knows their name: it is put right when they come back
		string TeamName( string id ) => Scene.GetAllComponents<RustPlayer>().FirstOrDefault( p => p.SteamId == id )?.DisplayName
			?? book.Of( id )?.Members.FirstOrDefault( m => m.SteamId == id )?.Name ?? id;
	}
	/// <summary>Takes a player out of their team, online or not; the next one leads if it was the leader.</summary>
	protected void LeaveTeam( string steamId )
	{
		if ( Teams is not { } book ) return;
		book.Leave( steamId );
		ShowTeams();
	}
	/// <summary>Disbands a player's team.</summary>
	protected void DisbandTeam( string steamId )
	{
		if ( Teams is not { } book || book.Of( steamId )?.LeaderId is not { } leader ) return;
		book.Disband( leader );
		ShowTeams();
	}

	/// <summary>Puts a loot bag on the ground and returns its contents to fill (<see cref="Give(ItemContainer,string,int)"/>); it disappears
	/// once emptied or after <paramref name="seconds"/>. <paramref name="skin"/>: <see cref="LootSack.Skin"/>; <paramref name="model"/>:
	/// <see cref="LootSack.BagModel"/>.</summary>
	protected ItemContainer SpawnLootBag( Vector3 position, string title = "Loot Sack", string skin = "", float seconds = 300f, int slots = 12, string model = "" )
	{
		if ( Scene is null || !Networking.IsHost ) return null;
		using var scope = Scene.Push();
		var bag = LootSack.Spawn( Scene, position, title, seconds, Math.Clamp( slots, 1, 40 ) );
		var sack = bag.GetComponent<LootSack>();
		sack.Skin = skin ?? "";
		sack.BagModel = model ?? "";
		sack.FromPlugin = true;
		return bag;
	}

	/// <summary>Opens a menu for this player (replaces the one that is open). Each button runs its chat command.</summary>
	protected void ShowMenu( RustPlayer player, PluginMenu menu )
	{
		if ( !player.IsValid() || menu is null || !PluginHost.CanUse( this, player ) ) return;
		player.RememberBoxes( Name, menu );
		player.ShownMenu = menu;
		if ( !menu.Refresh ) PluginHost.Hold( this, player, "menu", player.ClosePluginMenu );
		CheckModels( menu.Preview );
		foreach ( var field in menu.Fields ?? new() )
			foreach ( var picture in field?.Pictures ?? new() ) CheckModels( picture );
		player.ShowPluginMenu( Dressed( menu, menu, menu.Preview?.Sign ) );
	}
	/// <summary>Host: says which <see cref="PluginPreview.Models"/> will not be shown, and mounts the packages of the others, which players
	/// get from the host's list.</summary>
	void CheckModels( PluginPreview preview )
	{
		if ( preview?.Models is not { Count: > 0 } models ) return;
		foreach ( var m in models )
		{
			if ( PluginWearList.Problem( m?.Model, m?.Material, m?.Tint, m?.Bone ) is { } problem ) { Log.Warning( $"[{Name}] Preview: {problem}" ); continue; }
			PluginContent.Path( m.Model.Trim() );
			PluginContent.Path( m.Material?.Trim() );
		}
		if ( models.Count > PluginWearList.Max ) Log.Warning( $"[{Name}] Preview: {models.Count} models on one person, {PluginWearList.Max} at most" );
	}
	/// <summary>Changes the 3D preview of the open window, without sending it again (<see cref="PluginMenu.Changed"/>).</summary>
	protected void UpdatePreview( RustPlayer player, PluginPreview preview )
	{
		if ( !player.IsValid() || preview is null || !PluginHost.CanUse( this, player ) ) return;
		CheckModels( preview );
		player.ShowPluginPreview( Dressed( preview, preview.Sign ) );
	}
	protected void CloseMenu( RustPlayer player )
	{
		if ( !player.IsValid() ) return;
		player.ForgetBoxes();
		PluginHost.Release( player, "menu" );
		player.ClosePluginMenu();
	}

	/// <summary>Tile in the plugin menu (P key, /plugins) of everyone who can use it; set it in OnLoaded, same label:
	/// replaced. A plugin without a tile is there anyway, with the list of its commands.</summary>
	protected void AddTile( PluginTile tile ) => PluginHost.AddTile( this, tile );
	/// <summary>What P opens for everyone who may use this plugin, "/lobby": the server's own window instead of the list of its plugins, which stays at
	/// /plugins. The last plugin to set it wins; "" gives the list back.</summary>
	protected void SetHome( string command ) => PluginHost.SetHome( this, command );
	/// <summary>Where this plugin takes place (the arena, the hill): the icon of its first tile on everyone's map (G), a click runs its
	/// command; null removes it.</summary>
	protected void SetTilePlace( Vector3? position ) => PluginHost.SetTilePlace( this, position );
	/// <summary>The tiles this player sees, all plugins together.</summary>
	protected List<PluginTile> Tiles( RustPlayer player ) => PluginHost.TilesOf( player );
	/// <summary>Action on another player, in the menu of E held in front of them: it runs <paramref name="command"/>, where {id} becomes
	/// their SteamID ("/duel {id}"). Set it in OnLoaded; the command must check everything, as if it were typed.</summary>
	protected void AddPlayerAction( string label, string command, string icon = "person", bool adminOnly = false ) => PluginHost.AddPlayerAction( this, label, command, icon, adminOnly );
	/// <summary>Runs a plugin command in this player's name, with their own rights; false if no running plugin has it.</summary>
	protected bool RunCommand( RustPlayer player, string command ) => player.IsValid() && PluginHost.TryRunCommand( player, command );

	/// <summary>Button in this player's inventory screen (same <paramref name="id"/>: replaced). A click runs
	/// <paramref name="command"/>; <paramref name="key"/> 1 to 4 also binds it to the "Server plugin key N" key (H, J, K, N
	/// by default, can be changed in the s&amp;box keys), unless another plugin already took it. The mini-game the player is in wins its key back
	/// while its button is there.</summary>
	protected void SetButton( RustPlayer player, string id, string label, string command, int key = 0 )
	{
		if ( !player.IsValid() ) return;
		if ( !PluginHost.CanUse( this, player ) ) { RemoveButton( player, id ); return; }
		var game = PluginRoom.At( player.GameObject )?.Plugin.Name ?? player.PluginGame;
		(key, var last) = PluginButtonRules.Take( player.PluginButtons.Select( PluginButton.Parse ).Select( b => (b.Id, b.Key) ).ToList(), Name, id, key, game );
		if ( last ) RemoveButton( player, id );
		Set( player.PluginButtons, $"{Name}.{id}", new PluginButton( $"{Name}.{id}", label, command, Math.Clamp( key, 0, RustPlayer.PluginKeyCount ) ).ToSync() );
	}
	protected void RemoveButton( RustPlayer player, string id )
	{
		if ( player.IsValid() ) Remove( player.PluginButtons, $"{Name}.{id}" );
	}

	/// <summary>A key of its own for this player, which runs <paramref name="command"/> (same <paramref name="id"/>: replaced): no need for one of the four
	/// "Server plugin key N". <paramref name="key"/> is the default ("M"); one that the game or another plugin uses stays unset. The player changes it
	/// in Options > input, under <paramref name="title"/>, and keeps that choice.</summary>
	protected void SetKey( RustPlayer player, string id, string title, string key, string command )
	{
		if ( !player.IsValid() ) return;
		if ( !PluginHost.CanUse( this, player ) ) { RemoveKey( player, id ); return; }
		Set( player.PluginOwnKeys, $"{Name}.{id}", new PluginKeyBind( $"{Name}.{id}", title, key, command ).ToSync() );
	}
	protected void RemoveKey( RustPlayer player, string id )
	{
		if ( player.IsValid() ) Remove( player.PluginOwnKeys, $"{Name}.{id}" );
	}

	/// <summary>A value for this plugin's script on the player's PC, in a Workshop addon: it reads the last one of each key with <see cref="PluginLink.Get"/>.
	/// Sent to that player only, when it changes, and again when they join; null forgets it. 16,384 characters at most.</summary>
	protected void SendToClient( RustPlayer player, string key, string value )
	{
		if ( !player.IsValid() || string.IsNullOrEmpty( key ) ) return;
		if ( value is { Length: > RustPlayer.MaxPluginData } ) { Log.Warning( $"[{Name}] SendToClient: '{key}' is {value.Length} characters, {RustPlayer.MaxPluginData} at most" ); return; }
		player.SendPluginData( $"{Name}.{key}", PluginHost.CanUse( this, player ) ? value : null );
	}

	/// <summary>When this world was last wiped or created, in Unix seconds: saved beside a plugin's data, it tells that the data is another world's. 0 while the world loads.</summary>
	protected long WipedAt => Scene?.Get<WorldSave>() is { IsLoaded: true } save ? save.LastWipe : 0;

	/// <summary>A button at the top of this player's pause menu (Esc), over "resume": a click closes the menu and runs
	/// <paramref name="command"/> (same <paramref name="id"/>: replaced). Three are shown at most.</summary>
	protected void SetPauseButton( RustPlayer player, string id, string label, string command )
	{
		if ( !player.IsValid() ) return;
		if ( !PluginHost.CanUse( this, player ) ) { RemovePauseButton( player, id ); return; }
		Set( player.PluginPauseButtons, $"{Name}.{id}", new PluginButton( $"{Name}.{id}", label, command, 0 ).ToSync() );
	}
	protected void RemovePauseButton( RustPlayer player, string id )
	{
		if ( player.IsValid() ) Remove( player.PluginPauseButtons, $"{Name}.{id}" );
	}

	/// <summary>Rich text on this player's HUD, in a corner: topleft, top, topright or right (same id: replaced).
	/// <paramref name="image"/>: an https image above the text, from one of the sites of <see cref="RichChat.ImageHosts"/>.
	/// The other corners already have the chat (bottom left) and the gauges (bottom right).</summary>
	protected void SetHudText( RustPlayer player, string id, string text, string corner = "topright", string image = "" )
	{
		if ( !player.IsValid() ) return;
		if ( !PluginHost.CanUse( this, player ) ) { RemoveHudText( player, id ); return; }
		if ( !PluginHudText.Corners.Contains( corner ) ) corner = "topright";
		Set( player.PluginHud, $"{Name}.{id}", new PluginHudText( $"{Name}.{id}", corner, text, image, Theme: Theme ).ToSync() );
	}
	/// <summary>Like <see cref="SetHudText"/>, with a progress bar under the text: <paramref name="fraction"/> from 0 to 1
	/// (a capture, a delay, a gauge), <paramref name="color"/> as "#rrggbb". Same id: replaced; RemoveHudText removes it.</summary>
	protected void SetHudBar( RustPlayer player, string id, string text, float fraction, string color = "#ccff00", string corner = "topright" )
	{
		if ( !player.IsValid() ) return;
		if ( !PluginHost.CanUse( this, player ) ) { RemoveHudText( player, id ); return; }
		if ( !PluginHudText.Corners.Contains( corner ) ) corner = "topright";
		var c = Color.TryParse( color ?? "", out var parsed ) ? parsed.Hex : "#ccff00";
		// to the nearest hundredth: every write goes over the network
		Set( player.PluginHud, $"{Name}.{id}", new PluginHudText( $"{Name}.{id}", corner, text, "", MathF.Round( Math.Clamp( fraction, 0f, 1f ), 2 ), c, Theme ).ToSync() );
	}
	protected void RemoveHudText( RustPlayer player, string id )
	{
		if ( player.IsValid() ) Remove( player.PluginHud, $"{Name}.{id}" );
	}

	/// <summary>Marker on a point of the world for this player: its label and the distance show over the point (at the edge
	/// of the screen if it is out of view), and a flag, or <paramref name="icon"/>, on the map (G). Same id: moved.
	/// <paramref name="inSight"/>: on screen, only when the player really sees the point (in their view, nothing in front); the
	/// maps and the compass always show it.</summary>
	protected void SetMarker( RustPlayer player, string id, Vector3 position, string label, string icon = "", string color = "", bool inSight = false )
	{
		if ( !player.IsValid() ) return;
		if ( !PluginHost.CanUse( this, player ) ) { RemoveMarker( player, id ); return; }
		Set( player.PluginMarkers, $"{Name}.{id}", new PluginMarker( $"{Name}.{id}", position, label, icon, color, inSight, Theme ).ToSync() );
	}
	protected void RemoveMarker( RustPlayer player, string id )
	{
		if ( player.IsValid() ) Remove( player.PluginMarkers, $"{Name}.{id}" );
	}

	/// <summary>"id	..." entries of a player's synced lists: writes only what changes (every write goes over the network).</summary>
	static void Set( IList<string> list, string id, string line )
	{
		var index = IndexOf( list, id );
		if ( index < 0 ) list.Add( line );
		else if ( list[index] != line ) list[index] = line;
	}
	static void Remove( IList<string> list, string id )
	{
		var index = IndexOf( list, id );
		if ( index >= 0 ) list.RemoveAt( index );
	}
	static int IndexOf( IList<string> list, string id )
	{
		var prefix = id + "\t";
		for ( var i = 0; i < list.Count; i++ ) if ( list[i].StartsWith( prefix, StringComparison.Ordinal ) ) return i;
		return -1;
	}

	/// <summary>Direction of <paramref name="to"/> seen from <paramref name="from"/> on the game's map (G): "north",
	/// "north-east"... The top of the map (north) is world -X, its right (east) +Y (<see cref="MapProjection"/>). In a text: Lang.Phrase.</summary>
	protected static string Compass( Vector3 from, Vector3 to )
	{
		var north = from.x - to.x;
		var east = to.y - from.y;
		var deg = (MathF.Atan2( east, north ) * 180f / MathF.PI + 360f) % 360f;   // clockwise from north
		string[] names = { /*lang*/ "north", /*lang*/ "north-east", /*lang*/ "east", /*lang*/ "south-east", /*lang*/ "south", /*lang*/ "south-west", /*lang*/ "west", /*lang*/ "north-west" };
		return names[(int)MathF.Round( deg / 45f ) % 8];
	}
	/// <summary>Square of the game's map (G), for example "F7".</summary>
	protected static string MapCell( Vector3 position ) => MapProjection.CellName( position.x, position.y );
	/// <summary>Distance on the ground in meters between two points (without the height: a crate falling from 300 m above the
	/// player is at 0 m).</summary>
	protected static int Meters( Vector3 a, Vector3 b ) => (int)(a.WithZ( 0f ).Distance( b.WithZ( 0f ) ) / 39.37f);

	/// <summary>Mounts an s&amp;box cloud package (model, sound...: "facepunch.present_box") on the server; players
	/// download it when they join. Call it in OnLoaded so that it is ready when needed. Content only, never code.</summary>
	protected void UsePackage( string package ) => PluginContent.Path( package );

	/// <summary>Places an object: <paramref name="asset"/> is a cloud package (its main model), the path of a model of the
	/// game or a mount:// (a game installed on the player's machine: no collision, nothing for those who do not have it). It appears for each
	/// player as soon as the model is loaded, with a collision if <paramref name="solid"/>: the model's, else a box around it. It
	/// disappears when the plugins restart and is not saved: keep its positions in your data. <paramref name="pitch"/> and
	/// <paramref name="roll"/> tilt it, in degrees: a pitch of -15 raises by 15° the side it faces (a ramp).</summary>
	protected GameObject SpawnProp( string asset, Vector3 position, float yaw = 0f, bool solid = true, float pitch = 0f, float roll = 0f ) =>
		PlaceProp( asset, position, Rotation.From( pitch, yaw, roll ), solid );
	/// <param name="first">What every machine must know from the start.</param>
	GameObject PlaceProp( string asset, Vector3 position, Rotation rotation, bool solid, Action<PluginProp> first = null )
	{
		if ( Scene is null || !Networking.IsHost ) return null;
		using var scope = Scene.Push();
		var go = new GameObject( false, $"{Name} prop" );
		go.WorldPosition = position;
		go.WorldRotation = rotation;
		go.Tags.Add( "pluginprop" );
		var prop = go.AddComponent<PluginProp>();
		prop.Asset = asset;
		prop.Solid = solid;
		prop.Plugin = Name;
		first?.Invoke( prop );
		go.Enabled = true;
		go.NetworkSpawn();
		prop.ShowModel();   // solid now, not at the next frame: what looks for the ground in the same call must find it
		return go;
	}
	/// <summary>A ball that players, cars, shots, hits and explosions push, simulated by the host: the model
	/// <paramref name="asset"/>, its origin at the center, rolls and bounces like a sphere of its size. <paramref name="kg"/>: from 1 to 200 (one point of damage
	/// pushes 1 kg at 1 m/s); <paramref name="bounce"/>: from 0 to 1. Where it is: its <c>WorldPosition</c>, how fast: <see cref="BallVelocity"/>;
	/// <see cref="SetBall"/> moves it, RemoveProp removes it. If it falls off the map, it comes back to its last place.</summary>
	protected GameObject SpawnBall( string asset, Vector3 position, float kg = 20f, float bounce = 0.6f ) => PlaceProp( asset, position, Rotation.Identity, true, p =>
	{
		p.Ball = PluginBallRules.Mass( kg );
		p.Bounce = float.IsFinite( bounce ) ? Math.Clamp( bounce, 0f, 1f ) : 0.6f;
		var body = p.AddComponent<Rigidbody>();
		body.MotionEnabled = false;   // until its model is there
		body.MassOverride = p.Ball;
		body.LinearDamping = 0.2f;
		body.AngularDamping = 0.4f;
		var gravity = Scene.PhysicsWorld.Gravity.Length;
		if ( gravity > 0f ) body.GravityScale = 9.81f.MeterToInch() / gravity;
	} );
	/// <summary>Puts a plugin's ball at this point, still or thrown: <paramref name="velocity"/> in meters per second.</summary>
	protected void SetBall( GameObject ball, Vector3 position, Vector3 velocity = default )
	{
		if ( Mine( ball ) is { Ball: > 0f } p ) p.PlaceBall( position, velocity * 1f.MeterToInch() );
	}
	/// <summary>Velocity of a plugin's ball, in meters per second on each axis (<c>.Length</c>: its speed).</summary>
	protected Vector3 BallVelocity( GameObject ball ) => Mine( ball ) is { Ball: > 0f } p ? p.BallVelocity * 1f.InchToMeter() : default;
	/// <summary>Puts an image (<see cref="PluginPoster"/>) on a wall, the ground or an object, as if painted on it: <paramref name="position"/> and
	/// <paramref name="normal"/>, the way the surface faces, come from <see cref="Aim"/>, like <paramref name="on"/>: it follows it and goes with it.
	/// <paramref name="by"/>: who puts it, kept by the host (<see cref="PosterAuthor"/>, <see cref="RemovePosters"/>); it is in their room and, on the ground, the
	/// right way up for them. <paramref name="max"/>: how many they can have, the oldest goes (0: no limit). RemoveProp removes it.</summary>
	protected GameObject SpawnPoster( PluginPoster picture, Vector3 position, Vector3 normal, GameObject on = null, RustPlayer by = null, int max = 0 )
	{
		if ( picture is null || Scene is null || !Networking.IsHost || !position.IsFinite || !normal.IsFinite || normal.IsNearlyZero() ) return null;
		picture.Bounded();   // a NaN does not go in JSON
		if ( RichChat.SafeImagePath( picture.Image ) is null ) { Log.Warning( $"[{Name}] SpawnPoster: '{picture.Image}' is neither an https picture of an allowed site nor a .png or .jpg of the game" ); return null; }
		var away = normal.Normal;
		// a decal looks into the surface, the top of the picture along its up: away from who looks down at the ground
		var top = MathF.Abs( away.z ) < 0.9f ? Vector3.Up : Rotation.FromYaw( by.IsValid() && by.Controller.IsValid() ? by.Controller.EyeAngles.yaw : 0f ).Forward;
		var facing = Rotation.LookAt( -away, top ) * Rotation.FromRoll( picture.Turn );
		var author = by.IsValid() ? by.SteamId ?? "" : "";
		using var birth = Rooms.BornIn( by.IsValid() ? Rooms.Of( by.GameObject ) ?? 0 : Rooms.Scoped );
		var go = PlaceProp( "", position + away, facing, false, p =>
		{
			var poster = p.AddComponent<PosterProp>();
			poster.Picture = Json.Serialize( picture );
			poster.Width = picture.Width;
			poster.Lasts = picture.Seconds;
			poster.Author = author;
			poster.Stick( on );
		} );
		if ( max > 0 && author != "" ) foreach ( var old in PostersOf( author ).OrderBy( p => (float)p.Age ).Skip( max ).ToList() ) old.GameObject.Destroy();
		return go;
	}
	IEnumerable<PosterProp> PostersOf( string steamId ) => Scene?.GetAllComponents<PosterProp>().Where( p => p.Author == steamId && !p.GameObject.IsDestroyed && p.GetComponent<PluginProp>()?.Plugin == Name ) ?? Enumerable.Empty<PosterProp>();
	/// <summary>The image of this plugin this player is looking at, null if none.</summary>
	protected GameObject AimedPoster( RustPlayer player, float meters = 10f )
	{
		if ( Aim( player, meters ) is not { } aim ) return null;
		return Rooms.All<PosterProp>( Scene, player.GameObject ).Where( p => !p.GameObject.IsDestroyed && p.GetComponent<PluginProp>()?.Plugin == Name )
			.Select( p => (Poster: p, Far: p.WorldPosition.Distance( aim.Point ).InchToMeter()) ).Where( p => p.Far < p.Poster.Width * 0.75f ).OrderBy( p => p.Far ).FirstOrDefault().Poster?.GameObject;
	}
	/// <summary>The SteamID of who put this image, "" if nobody; show it to admins only.</summary>
	protected string PosterAuthor( GameObject picture ) => picture.IsValid() ? picture.Components.Get<PosterProp>()?.Author ?? "" : "";
	/// <summary>Removes all the images a player put with this plugin, online or gone (moderation); returns how many.</summary>
	protected int RemovePosters( string steamId )
	{
		var his = string.IsNullOrEmpty( steamId ) ? new() : PostersOf( steamId ).ToList();
		foreach ( var p in his ) p.GameObject.Destroy();
		return his.Count;
	}
	/// <summary>A text in the world, turned towards each player (a ranking, a price, a sign), seen up to <paramref name="meters"/> m;
	/// <paramref name="size"/>: height of a line in centimeters. RemoveProp removes it, <see cref="SetPropText"/> changes it.</summary>
	protected GameObject SpawnText( Vector3 position, string text, string color = "#ffffff", float size = 20f, float meters = 30f )
	{
		var go = SpawnProp( "", position, 0f, false );
		SetPropText( go, text, color, size, 0f, meters );
		return go;
	}
	/// <summary>Writes a text above a plugin's prop, <paramref name="height"/> meters from its foot; "" removes it.</summary>
	protected void SetPropText( GameObject prop, string text, string color = "#ffffff", float size = 20f, float height = 1.5f, float meters = 30f )
	{
		if ( Mine( prop ) is not { } p ) return;
		p.Text = RichChat.Strip( text ?? "" );
		p.TextLook = FormattableString.Invariant( $"{HudLook.Hex( color, "#ffffff" )} {Math.Clamp( size, 4f, 200f ):0.#} {height:0.##} {Math.Clamp( meters, 2f, 200f ):0.#}" );
	}
	/// <summary>A sign on a plugin's prop: just above its model, or fixed on its front; null removes it.</summary>
	protected void SetPropSign( GameObject prop, PluginSign sign )
	{
		if ( Mine( prop ) is not { } p ) return;
		if ( sign is null || string.IsNullOrWhiteSpace( sign.Text ) ) { p.Sign = ""; return; }
		static float Within( float v, float min, float max, float other ) => float.IsFinite( v ) ? Math.Clamp( v, min, max ) : other;
		p.Sign = Json.Serialize( new PluginSign { Text = RichChat.Strip( sign.Text ), Note = RichChat.Strip( sign.Note ?? "" ), Icon = sign.Icon ?? "", IconSize = Within( sign.IconSize, 0.5f, 4f, 1f ), Color = HudLook.Hex( sign.Color ), Style = sign.Style, Place = sign.Place,
			Yaw = Within( sign.Yaw, -3600f, 3600f, 0f ), Raise = Within( sign.Raise, -50f, 50f, 0f ), Right = Within( sign.Right, -50f, 50f, 0f ), Forward = Within( sign.Forward, -50f, 50f, 0f ),
			Opacity = Within( sign.Opacity, 0f, 1f, 1f ), Glow = Within( sign.Glow, 0f, 1f, 0f ), Size = Within( sign.Size, 4f, 200f, 15f ), Person = sign.Person, Theme = string.IsNullOrEmpty( sign.Theme ) ? Theme : sign.Theme, Meters = Within( sign.Meters, 2f, 200f, 25f ) } );
	}
	/// <summary>A sign alone, its bottom at this point; RemoveProp removes it, <see cref="SetPropSign"/> changes it.</summary>
	protected GameObject SpawnSign( Vector3 position, PluginSign sign, float yaw = 0f )
	{
		var go = SpawnProp( "", position, yaw, false );
		SetPropSign( go, sign );
		return go;
	}
	/// <summary>A board in the world, the middle of its bottom edge at this point, read by whoever it faces (<paramref name="yaw"/>): a ranking, the
	/// matches under way. RemoveProp takes it away, <see cref="SetBoard"/> changes it.</summary>
	protected GameObject SpawnBoard( Vector3 position, float yaw, PluginBoard board )
	{
		var go = SpawnProp( "", position, yaw, false );
		SetBoard( go, board );
		return go;
	}
	/// <summary>Writes a board again, or puts one on the prop of a plugin, at its foot; null takes it away. Nothing is sent while it stays the same.</summary>
	protected void SetBoard( GameObject prop, PluginBoard board )
	{
		if ( Mine( prop ) is not { } p ) return;
		if ( board is null ) { p.Board = ""; return; }
		static float Within( float v, float min, float max, float other ) => float.IsFinite( v ) ? Math.Clamp( v, min, max ) : other;
		p.Board = Json.Serialize( new PluginBoard { Title = RichChat.Strip( board.Title ?? "" ), Icon = board.Icon ?? "", Color = HudLook.Hex( board.Color, "#ccff00" ),
			Width = Within( board.Width, 1f, 16f, 4f ), Height = Within( board.Height, 0.5f, 9f, 2.25f ), Size = Within( board.Size, 4f, 60f, 14f ), Meters = Within( board.Meters, 2f, 200f, 60f ),
			Theme = string.IsNullOrEmpty( board.Theme ) ? Theme : board.Theme, Cover = board.Cover ?? "", Text = RichChat.Strip( board.Text ?? "" ),
			Tags = (board.Tags ?? new()).Take( 8 ).Select( t => new PluginTag { Icon = t.Icon ?? "", Text = RichChat.Strip( t.Text ?? "" ), Color = t.Color ?? "" } ).ToList(),
			Columns = (board.Columns ?? new()).Take( 4 ).Select( c => new PluginBoardColumn { Title = RichChat.Strip( c.Title ?? "" ), Icon = c.Icon ?? "", Color = c.Color ?? "", Image = c.Image ?? "", Width = Within( c.Width, 0.1f, 10f, 1f ),
				Icons = (c.Icons ?? new()).Take( 40 ).Select( i => i ?? "" ).ToList(), Colors = (c.Colors ?? new()).Take( 40 ).Select( i => i ?? "" ).ToList(),
				Rows = (c.Rows ?? new()).Take( 40 ).Select( r => RichChat.Strip( r ?? "" ) ).ToList() } ).ToList() } );
	}
	/// <summary>An item of the game that floats above a plugin's prop, or alone at the point of a prop without a model: the real item, still or
	/// turning, or its icon; null removes it.</summary>
	protected void SetPropItem( GameObject prop, PluginFloat item )
	{
		if ( Mine( prop ) is { } p ) p.Float = item is null || string.IsNullOrWhiteSpace( item.Item ) ? "" : Json.Serialize( item );
	}
	/// <summary>Action of a plugin's prop with the E key ("Open"): <see cref="OnPropUse"/>; "": none. It needs a solid model, or a floating item (<see cref="SetPropItem"/>).</summary>
	protected void SetPropUse( GameObject prop, string label )
	{
		if ( Mine( prop ) is { } p ) p.UseLabel = label?.Trim() ?? "";
	}
	/// <summary>Color ("#ff8800", multiplied with the model) and size (1: the model's, from 0.05 to 20) of a plugin's prop.</summary>
	protected void SetPropLook( GameObject prop, string color = "#ffffff", float scale = 1f )
	{
		if ( Mine( prop ) is not { } p ) return;
		p.Tint = HudLook.Hex( color, "#ffffff" );
		p.Size = float.IsFinite( scale ) ? Math.Clamp( scale, 0.05f, 20f ) : 1f;
	}
	/// <summary>A material over the whole model of a plugin's prop, for everyone who sees it: a package of sbox.game or a path ("materials/... .vmat"). "": its own again.</summary>
	protected void SetPropMaterial( GameObject prop, string material )
	{
		if ( Mine( prop ) is { } p ) p.Material = material?.Trim() ?? "";
	}
	/// <summary>A see-through prop, for everyone who sees it: <paramref name="opacity"/> from 0, hardly there, to 1, solid. Under 1 it has the look of the game's placement
	/// ghosts, in the color of <see cref="SetPropLook"/>, without its textures. It still stops people and shots if it was placed solid.</summary>
	protected void SetPropOpacity( GameObject prop, float opacity )
	{
		if ( Mine( prop ) is { } p ) p.Opacity = float.IsFinite( opacity ) ? Math.Clamp( opacity, 0f, 1f ) : 1f;
	}
	/// <summary>Gives health to a plugin's solid prop: shots, hits and explosions damage it (<see cref="OnPropDamaged"/>), at 0 it
	/// disappears. 0: unbreakable again.</summary>
	protected void SetPropHealth( GameObject prop, float health )
	{
		if ( Mine( prop ) is not { } p ) return;
		p.Health = MathF.Max( 0f, health );
		p.Breakable = p.Health > 0f;
	}
	/// <summary>A prop there for one player only: the others do not see its model, walk and shoot through it. Null: there for everyone again.</summary>
	protected void SetPropFor( GameObject prop, RustPlayer player )
	{
		if ( Mine( prop ) is { } p ) p.OnlyFor = player.IsValid() ? player.SteamId : "";
	}
	/// <summary>Health of a plugin's prop, 0 if it has none.</summary>
	protected float PropHealth( GameObject prop ) => prop.IsValid() ? MathF.Max( 0f, prop.Components.Get<PluginProp>()?.Health ?? 0f ) : 0f;
	/// <summary>Moves a plugin's prop smoothly over <paramref name="seconds"/> seconds, for everyone (a meteorite, a door);
	/// <paramref name="spin"/>: it tumbles by that many degrees per second on the way; <paramref name="pitch"/> and <paramref name="roll"/>: tilted on
	/// arrival, as in <see cref="SpawnProp"/>.</summary>
	protected void MoveProp( GameObject prop, Vector3 position, float yaw, float seconds = 1f, float spin = 0f, float pitch = 0f, float roll = 0f )
	{
		if ( Mine( prop ) is { } p ) p.MoveTo( position, Rotation.From( pitch, yaw, roll ), seconds, spin );
	}
	/// <summary>Sets a plugin's prop on fire, for everyone: flames <paramref name="meters"/> meters wide (0.3 to 20), smoke, sparks and noise; while
	/// moving it leaves a trail. 0 puts it out. For the eye only: the plugin decides who gets burned. Its glow: <see cref="SetLight"/>.
	/// <paramref name="clings"/>: a prop on the ground turns burning hot, flames all over its surface and on the ground around, embers and blackened ground.
	/// <paramref name="volume"/>: the noise, from 0 to 1.</summary>
	protected void SetPropFire( GameObject prop, float meters, bool clings = false, float volume = 1f )
	{
		if ( Mine( prop ) is not { } p ) return;
		p.Scorching = clings;
		p.FireVolume = float.IsFinite( volume ) ? Math.Clamp( volume, 0f, 1f ) : 1f;
		p.Fire = meters > 0f && float.IsFinite( meters ) ? Math.Clamp( meters, 0.3f, 20f ) : 0f;
	}
	/// <summary>A cloud of volumetric smoke that hangs around a plugin's prop, for everyone, <paramref name="meters"/> meters wide (2 to 60);
	/// 0: it clears in ten seconds.</summary>
	protected void SetPropSmoke( GameObject prop, float meters )
	{
		if ( Mine( prop ) is { } p ) p.Smoke = meters > 0f && float.IsFinite( meters ) ? Math.Clamp( meters, 2f, 60f ) : 0f;
	}
	/// <summary>A sound that follows a plugin's prop and repeats until it is removed ("" or null), for everyone: full volume at a twentieth of
	/// <paramref name="meters"/>, then it fades up to that distance (5 to 4000 m).</summary>
	protected void SetPropSound( GameObject prop, string sound, float meters = 40f )
	{
		if ( Mine( prop ) is not { } p ) return;
		if ( !string.IsNullOrEmpty( sound ) && !SoundBank.Has( sound ) ) PluginContent.Path( sound );
		p.LoopMeters = float.IsFinite( meters ) ? Math.Clamp( meters, 5f, 4000f ) : 40f;
		p.Loop = sound ?? "";
	}
	/// <summary>Hangs a plugin's prop on a player, seen by everyone: "back", "head" or "hand" (a flag, a hat); a null player
	/// drops it where it is. <paramref name="offset"/>: offset in centimeters (forward, left, up). Drop it in OnPlayerDeath.</summary>
	protected void AttachProp( GameObject prop, RustPlayer player, string where = "back", Vector3 offset = default )
	{
		if ( Mine( prop ) is not { } p ) return;
		if ( !player.IsValid() ) { p.Holder = ""; return; }
		p.HoldPoint = where is "head" or "hand" ? where : "back";
		p.HoldOffset = offset / 2.54f;
		p.Holder = player.GameObject.Id.ToString();
	}
	/// <summary>The same for an NPC (a bot that carries the flag); a null NPC drops the prop where it is. Remove the prop, or drop it, when it dies.</summary>
	protected void AttachProp( GameObject prop, HostileBot bot, string where = "back", Vector3 offset = default )
	{
		if ( Mine( prop ) is not { } p ) return;
		if ( !bot.IsValid() ) { p.Holder = ""; return; }
		p.HoldPoint = where is "head" or "hand" ? where : "back";
		p.HoldOffset = offset / 2.54f;
		p.Holder = bot.GameObject.Id.ToString();
	}
	/// <summary>Hangs a model on this player's body, seen by everyone (hair, beard, clothing, hat): a path "models/x.vmdl", a package
	/// of sbox.game or a mount://. Without <paramref name="bone"/>, it follows all the bones of the body (bone merge: the model must have the player's
	/// skeleton); with it, it stays stuck to that bone. <paramref name="material"/>: a .vmat over the whole model; <paramref name="tint"/>: "#rrggbb".
	/// Hidden in first person like the body. Returns a handle for <see cref="DetachModel"/>, 0 if the path is refused or if the player already wears
	/// <see cref="PluginWearList.Max"/>. Removed when they die (unless <paramref name="keepOnDeath"/>), when they disconnect and when the plugins restart.</summary>
	protected int AttachModel( RustPlayer player, string model, string material = null, string tint = null, string bone = null, bool keepOnDeath = false )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return 0;
		if ( PluginWearList.Problem( model, material, tint, bone ) is { } problem ) { Log.Warning( $"[{Name}] AttachModel: {problem}" ); return 0; }
		// the host mounts a package first: its players get it from the host's list
		PluginContent.Path( model.Trim() );
		if ( !string.IsNullOrWhiteSpace( material ) ) PluginContent.Path( material.Trim() );
		var piece = new PluginWearPiece { Id = player.PluginWornLast + 1, Plugin = Name, Model = model.Trim(), Material = material?.Trim() ?? "", Tint = tint?.Trim() ?? "", Bone = bone?.Trim() ?? "", KeepOnDeath = keepOnDeath };
		player.PluginWorn = PluginWearList.Add( player.PluginWorn, piece, out var id );
		if ( id == 0 ) Log.Warning( $"[{Name}] AttachModel: this player already wears {PluginWearList.Max} models" );
		else player.PluginWornLast = id;
		return id;
	}
	/// <summary>Removes a model hung by this plugin (<see cref="AttachModel"/>).</summary>
	protected void DetachModel( RustPlayer player, int handle )
	{
		if ( Networking.IsHost && player.IsValid() ) player.PluginWorn = PluginWearList.Remove( player.PluginWorn, p => p.Id == handle && p.Plugin == Name );
	}
	/// <summary>Removes all the models this plugin hung on this player; those of other plugins stay.</summary>
	protected void DetachAll( RustPlayer player )
	{
		if ( Networking.IsHost && player.IsValid() ) player.PluginWorn = PluginWearList.Remove( player.PluginWorn, p => p.Plugin == Name );
	}
	/// <summary>A model in place of this player's body, for everyone (a barrel, a crate: as in <see cref="SpawnProp"/>); "": their body
	/// comes back. It shows in third person, without a name above it; shots still hit their body, hidden inside the model:
	/// take one of about their size. Over when they die and when the plugins restart.</summary>
	protected void SetDisguise( RustPlayer player, string asset, float scale = 1f, string color = "#ffffff" )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return;
		var id = player.GameObject.Id.ToString();
		foreach ( var old in player.Scene.GetAllComponents<PluginProp>().Where( p => p.HoldPoint == "body" && p.Holder == id ).ToList() ) old.GameObject.Destroy();
		player.Disguised = false;
		if ( string.IsNullOrWhiteSpace( asset ) || player.IsDead ) return;
		player.EndCreature();
		using var born = Rooms.BornOf( player.GameObject );
		if ( SpawnProp( asset, player.WorldPosition, HudLook.YawOf( player.GameObject ), false ) is not { } go ) return;
		SetPropLook( go, color, scale );
		var prop = go.Components.Get<PluginProp>();
		prop.HoldPoint = "body";
		prop.Holder = id;
		player.Disguised = true;
	}
	/// <summary>A model in place of an NPC's body, as for a player; "": its body comes back. It goes with the NPC.</summary>
	protected void SetDisguise( HostileBot bot, string asset, float scale = 1f, string color = "#ffffff" )
	{
		if ( !Networking.IsHost || !bot.IsValid() ) return;
		var id = bot.GameObject.Id.ToString();
		foreach ( var old in bot.Scene.GetAllComponents<PluginProp>().Where( p => p.HoldPoint == "body" && p.Holder == id ).ToList() ) old.GameObject.Destroy();
		bot.Disguised = false;
		if ( string.IsNullOrWhiteSpace( asset ) ) return;
		using var born = Rooms.BornOf( bot.GameObject );
		if ( SpawnProp( asset, bot.WorldPosition, bot.WorldRotation.Yaw(), false ) is not { } go ) return;
		SetPropLook( go, color, scale );
		var prop = go.Components.Get<PluginProp>();
		prop.HoldPoint = "body";
		prop.Holder = id;
		bot.Disguised = true;
	}
	/// <summary>Keeps this player in third person (the view key does nothing any more), or gives them back to the server's rule. Reset when the
	/// plugins restart.</summary>
	protected void SetThirdPerson( RustPlayer player, bool on )
	{
		if ( !player.IsValid() ) return;
		player.PluginThirdPerson = on;
		PluginHost.Hold( this, player, "third person", () => player.PluginThirdPerson = false );
	}
	/// <summary>Turns this player into a zombie or an animal of the game (<see cref="AnimalSpecies.All"/>: "Fast Zombie", "Wolf"...), "" gives them
	/// their body back, with the health and speed they had. Its model, sounds, hitboxes, health, run and attack (left click, empty hands), in
	/// third person, no name over them. <paramref name="health"/>, <paramref name="damage"/>: 0 for the species' own; a Boar, a Stag, a Chicken or a
	/// Rabbit only attacks with a damage. <paramref name="hands"/>: they may still hold, loot, craft, build and drive. <paramref name="speed"/>: times a
	/// person's, as in <see cref="SetMovement"/>, 0 for the species' run. Over when they die, change room, leave the server and when the plugins
	/// restart.</summary>
	protected void SetBody( RustPlayer player, string species, float health = 0f, float damage = 0f, bool hands = false, float speed = 0f )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return;
		if ( string.IsNullOrWhiteSpace( species ) ) { player.EndCreature(); return; }
		if ( AnimalSpecies.Find( species ) is not { } kind ) { Log.Warning( $"[{Name}] SetBody: no creature called '{species}': {string.Join( ", ", AnimalSpecies.All.Select( s => s.Name ) )}" ); return; }
		SetDisguise( player, "" );
		player.SetCreature( kind, health, damage, hands, speed );
		PluginHost.Hold( this, player, "body", player.EndCreature );
	}
	/// <summary>The creature this player is ("Wolf"), "" in their own body. Still the creature in <see cref="OnPlayerDeath"/>.</summary>
	protected string BodyOf( RustPlayer player ) => player.IsValid() && player.Creature is { } creature ? creature.Name : "";
	PluginProp Mine( GameObject prop ) => Networking.IsHost && prop.IsValid() && prop.Components.Get<PluginProp>() is { } p && p.Plugin == Name ? p : null;

	/// <summary>Lights a placed object or a plugin's prop for everyone ("#ffb347", radius in meters from 1 to 30); "" turns it off (a
	/// custom item takes its own light back, <see cref="PluginItem.Light"/>). Not saved, and over when the plugin stops: set it again in OnLoaded. strength (props only):
	/// 1 is as bright as a fire, up to 20 for a street lamp.</summary>
	protected void SetLight( GameObject placed, string color, float meters = 6f, float strength = 1f )
	{
		if ( !placed.IsValid() || !Networking.IsHost ) return;
		if ( !string.IsNullOrEmpty( color ) && !PluginLights.Parse( color, meters ).Ok ) { Log.Warning( $"[{Name}] SetLight: '{color}' is not a color (#rrggbb)" ); return; }
		if ( placed.Components.Get<DeployableObject>() is { } d ) { d.LightColor = color ?? ""; d.LightRadius = meters; d.LightBy = string.IsNullOrEmpty( color ) ? null : Name; }
		else if ( placed.Components.Get<PluginProp>() is { } p ) { p.LightColor = color ?? ""; p.LightRadius = meters; p.LightStrength = float.IsFinite( strength ) ? Math.Clamp( strength, 0.1f, 20f ) : 1f; }
		else Log.Warning( $"[{Name}] SetLight: only a placed object or a plugin prop can be lit" );
	}
	protected void RemoveProp( GameObject prop )
	{
		if ( prop.IsValid() && prop.Components.Get<PluginProp>() is { } p && p.Plugin == Name ) prop.Destroy();
	}

	/// <summary>Gives a player something to place (<see cref="PluginPlacing"/>): a see-through model follows their view, the wheel turns it, the keys are on their
	/// HUD. Each click calls <see cref="OnPlaced"/>, the other keys <see cref="OnPlacingKey"/>; it stays until the next one or <see cref="StopPlacing"/>. Empty
	/// hands: a weapon would fire at the same click.</summary>
	protected void StartPlacing( RustPlayer player, PluginPlacing tool )
	{
		if ( Networking.IsHost && player.IsValid() && tool is not null ) player.StartPlacing( Name, tool );
	}
	protected void StopPlacing( RustPlayer player )
	{
		if ( Networking.IsHost && player.IsValid() && player.PlacingFor == Name ) player.StartPlacing( null, null );
	}

	/// <summary>Round zone around <paramref name="center"/>, in meters; <paramref name="height"/> counts above and below.
	/// Same <paramref name="id"/>: the zone is moved. Calls <see cref="OnZoneEnter"/> and <see cref="OnZoneExit"/>. Its wall is
	/// set on the zone returned (Wall, Solid...). Removed when the plugins restart, never saved.</summary>
	protected PluginZone AddZone( string id, Vector3 center, float radius, float height = 50f ) =>
		PlaceZone( id, center, 0f, height, z => { z.Box = false; z.Radius = radius; } );
	/// <summary>Like <see cref="AddZone"/>, as a box: <paramref name="length"/> meters along <paramref name="yaw"/>,
	/// <paramref name="width"/> across.</summary>
	protected PluginZone AddBoxZone( string id, Vector3 center, float length, float width, float height = 50f, float yaw = 0f ) =>
		PlaceZone( id, center, yaw, height, z => { z.Box = true; z.Length = length; z.Width = width; } );
	PluginZone PlaceZone( string id, Vector3 center, float yaw, float height, Action<PluginZone> shape )
	{
		if ( Scene is null || !Networking.IsHost ) return null;
		var zone = FindZone( id );
		var fresh = zone is null;
		using var scope = Scene.Push();
		if ( fresh )
		{
			zone = new GameObject( false, $"{Name} zone {id}" ).AddComponent<PluginZone>();
			zone.ZoneId = id;
			zone.Plugin = Name;
		}
		zone.WorldPosition = center;
		zone.WorldRotation = Rotation.FromYaw( yaw );
		zone.Height = height;
		shape( zone );
		if ( !fresh ) return zone;
		zone.GameObject.Enabled = true;
		zone.GameObject.NetworkSpawn();
		return zone;
	}
	/// <summary>The zone <paramref name="id"/> of this plugin, null if it does not exist.</summary>
	protected PluginZone FindZone( string id ) => Scene?.GetAllComponents<PluginZone>().FirstOrDefault( z => z.Plugin == Name && z.ZoneId == id && !z.GameObject.IsDestroyed && (Rooms.Of( z.GameObject ) ?? 0) == Rooms.Scoped );   // Destroy is deferred: AddZone must not reuse a dying zone
	protected void RemoveZone( string id ) => FindZone( id )?.GameObject.Destroy();

	/// <summary>Plays a sound for every player, at a position: a cloud package ("igrotronika.coin1"), the path of a
	/// .sound or a .wav.vsnd of a mount://. The first time a package is used, the sound waits for its download (10 s at most).
	/// <paramref name="meters"/>: how far a game sound is heard (40 m otherwise), for a noise that carries far.</summary>
	protected void PlaySound( string asset, Vector3 position, float meters = 0f )
	{
		if ( !SoundBank.Has( asset ) ) PluginContent.Path( asset );   // mounted and locked on the host too: a dedicated server owns no player, and clients wait for its revision
		foreach ( var p in Players ) if ( !Rooms.Apart( Rooms.Scoped, p.GameObject ) ) p.PluginSound( asset, position, meters );
	}
	/// <summary>The stars of the Uber tools around a player or a bot, half a second, for those in their room (a level gained).</summary>
	protected void Sparkle( GameObject body )
	{
		if ( !body.IsValid() ) return;
		// not to who doesn't get the player (RustPlayer.SendsTo): the body would be unknown there, and the engine warns
		using ( Rooms.Heard( body, c => body.Components.Get<RustPlayer>() is { } p && !p.SendsTo( c ) ) ) LegacyEffects.Sparkle( body );
	}
	/// <summary>Plays particles (<see cref="PluginEffect"/>): an effect of the game, or a new one the plugin describes. Seen by the room's players less
	/// than <paramref name="meters"/> meters away (5 to 1000). <paramref name="direction"/>: where they go, upwards without it.</summary>
	protected void PlayEffect( PluginEffect effect, Vector3 position, Vector3 direction = default, float meters = 100f )
	{
		if ( !CanPlay( effect ) ) return;
		using ( Rooms.Heard( Scene, Rooms.Scoped, Beyond( position, meters ) ) ) PluginEffects.Show( Json.Serialize( effect ), false, null, position, direction );
	}
	/// <summary>The same on a player, a bot, a prop, a car, which they follow; <paramref name="offset"/> in centimeters (forward, left,
	/// up) and <paramref name="direction"/> in its own axes.</summary>
	protected void PlayEffect( PluginEffect effect, GameObject on, Vector3 offset = default, Vector3 direction = default, float meters = 100f )
	{
		if ( !on.IsValid() || !CanPlay( effect ) ) return;
		var far = Beyond( on.WorldPosition, meters );
		var player = on.Components.Get<RustPlayer>();
		// as Sparkle: the body is unknown to who does not get the player
		using ( Rooms.Heard( on, c => far( c ) || player.IsValid() && !player.SendsTo( c ) ) ) PluginEffects.Show( Json.Serialize( effect ), true, on, offset / 2.54f, direction );
	}
	bool CanPlay( PluginEffect effect )
	{
		if ( effect is null || Scene is null || !Networking.IsHost ) return false;
		effect.Bounded();   // a NaN does not go in JSON
		var wrong = effect.Name != ""
			? effect.Name == "Explosion" || LegacyEffects.Exists( effect.Name ) ? "" : $"no effect '{effect.Name}' in the game: Explosion, {string.Join( ", ", LegacyEffects.Names )}"
			: PluginEffect.Images.ContainsKey( effect.Image ) || RichChat.SafeImagePath( effect.Image ) is not null ? ""
			: $"image '{effect.Image}' is neither an https picture of an allowed site, nor a .png or .jpg of the game, nor one of {string.Join( ", ", PluginEffect.Images.Keys )}";
		if ( wrong != "" ) Log.Warning( $"[{Name}] PlayEffect: {wrong}" );
		return wrong == "";
	}
	/// <summary>The connections whose player is too far from there to see it.</summary>
	Predicate<Connection> Beyond( Vector3 position, float meters )
	{
		var reach = (float.IsFinite( meters ) ? Math.Clamp( meters, 5f, 1000f ) : 100f).MeterToInch();
		var near = Players.Where( p => p.WorldPosition.Distance( position ) <= reach ).Select( p => p.Network.OwnerId ).ToHashSet();
		return c => !near.Contains( c.Id );
	}
	/// <summary>Plays a sound for this player alone; it follows them when they move (cards in their window, a refusal).</summary>
	protected void PlaySound( RustPlayer player, string asset )
	{
		if ( !player.IsValid() ) return;
		if ( !SoundBank.Has( asset ) ) PluginContent.Path( asset );
		player.PluginSoundHere( asset );
	}

	/// <summary>Gives or takes away flying (the admin menu's); it stops on death and when the plugins restart.</summary>
	protected void SetFly( RustPlayer player, bool enable )
	{
		if ( !player.IsValid() ) return;
		player.GrantFly( enable );
		if ( enable ) PluginHost.Hold( this, player, PluginHost.Flight, () => { if ( player.FlyGranted ) player.GrantFly( false ); } );
		else PluginHost.Release( player, PluginHost.Flight );
	}
	/// <summary>Freezes or frees a player: they no longer walk nor jump (they still look, shoot and talk). Freed when the
	/// plugins restart. <paramref name="look"/>: they cannot turn their head either (a countdown face to face); their menus still open.</summary>
	protected void SetFrozen( RustPlayer player, bool frozen, bool look = false )
	{
		if ( !player.IsValid() ) return;
		player.IsFrozen = frozen;
		player.LookFrozen = frozen && look;
		PluginHost.Hold( this, player, "frozen", () => player.IsFrozen = player.LookFrozen = false );
	}
	/// <summary>Until it is put back to false, or the plugins restart: this player jumps again as soon as they land, at full speed (a climb,
	/// a parkour), without the game's second of wait.</summary>
	protected void SetFreeJumps( RustPlayer player, bool on )
	{
		if ( !player.IsValid() ) return;
		player.FreeJumps = on;
		PluginHost.Hold( this, player, "free jumps", () => player.FreeJumps = false );
	}
	/// <summary>A shooting range: until it is put back to false, this player's bullets go through people, bots and animals without touching them and only
	/// hit things (<see cref="SetPropHealth"/>, <see cref="OnPropDamaged"/>), with a hit marker; their guns never empty and show ∞, and no prop offers
	/// them its action. Two players at practice neither see nor hear each other. Over when the
	/// plugins restart.</summary>
	protected void SetPractice( RustPlayer player, bool practice )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return;
		player.Practice = practice;
		PluginHost.Hold( this, player, "practice", () => player.Practice = false );
	}
	/// <summary>It is the holidays on this server now: rl_snow 2, or 3 (no snow), from 15 to 31 December (23:00 UTC), or 1 all year (<see cref="DevItems.Christmas"/>).</summary>
	protected bool Holidays => DevItems.Christmas;
	/// <summary>Father Christmas's suit over whatever they wear, for everyone to see. Over when the plugins restart.</summary>
	protected void SetSanta( RustPlayer player, bool santa )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return;
		player.PluginSanta = santa;
		PluginHost.Hold( this, player, "santa", () => player.PluginSanta = false );
	}
	/// <summary>Clothes to look at, over what this player really wears: armor pieces by name, custom ones with their color or metal, for everyone to see
	/// and on their own arms. What protects them does not change. An empty list: bare; null: their own again. Over when the plugins restart.</summary>
	protected void SetOutfit( RustPlayer player, List<string> pieces )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return;
		var armor = (pieces ?? new()).Select( p => ItemVariants.Find( p ) ?? ItemDatabase.Find( p ) ).Where( d => d is { Kind: ItemKind.Armor } ).ToList();
		ItemDefinition Worn( int i ) => armor.FirstOrDefault( d => (int)d.ArmorSlot - 1 == i );
		player.PluginOutfitWorn = string.Join( ',', Enumerable.Range( 0, 4 ).Select( i => Worn( i )?.VariantId ?? 0 ) );
		player.PluginOutfit = pieces is null ? -1 : PlayerBody.OutfitOf( Worn );
		PluginHost.Hold( this, player, "outfit", () => player.PluginOutfit = -1 );
	}
	/// <summary>A ghost, or no longer one: transparent for everyone, nothing hurts them and bots ignore them (waiting to respawn). What they hold
	/// is up to the plugin. Over when they change rooms and when the plugins restart.</summary>
	protected void SetGhost( RustPlayer player, bool ghost )
	{
		if ( !player.IsValid() ) return;
		player.Ghost = ghost;
		PluginHost.Hold( this, player, "ghost", () => player.Ghost = false );
	}

	/// <summary>Tag before this player's name in the public chat, for everyone ("[VIP]", a clan); "" removes it.
	/// <paramref name="color"/>: "#rrggbb". <paramref name="icon"/>: an icon before the tag, the name of a Material icon ("star")
	/// or an https image from one of the <see cref="RichChat.ImageHosts"/>; it replaces the admins' shield.
	/// <paramref name="tooltip"/>: the icon's tooltip ("Moderator"), the tag by default. Tag and icon empty: removed.
	/// Each plugin has its own (3 shown at most, the first icon). Removed when the plugins restart: set it again in
	/// OnLoaded and OnPlayerConnected.</summary>
	protected void SetChatTag( RustPlayer player, string tag, string color = "#ccff00", string icon = "", string tooltip = "" )
	{
		if ( !player.IsValid() ) return;
		tag = RichChat.Strip( tag ?? "" ).Replace( '\t', ' ' ).Replace( '\n', ' ' ).Trim();
		tooltip = RichChat.Strip( tooltip ?? "" ).Replace( '\t', ' ' ).Replace( '\n', ' ' ).Trim();
		icon = RichChat.TagIcon( icon?.Trim() );
		if ( tag.Length == 0 && icon is null ) player.ChatTags.Remove( Name );
		else player.ChatTags[Name] = $"{(tag.Length > 24 ? tag[..24] : tag)}\t{(Color.TryParse( color ?? "", out var c ) ? c.Hex : "#ccff00")}\t{icon}\t{(tooltip.Length > 48 ? tooltip[..48] : tooltip)}";
		player.ShowChatTags();
	}

	// ------------------------------------------------------------------ buildings and placed objects

	/// <summary>What this player aims at, <paramref name="meters"/> meters away at most: the placed object, the building piece, the
	/// player or the animal hit (the object that has its component), else what the ray hits; null if it hits nothing.</summary>
	protected GameObject Aimed( RustPlayer player, float meters = 4f ) => Aim( player, meters )?.Target;

	/// <summary>What this player aims at and where: the object, its kind, the point hit and the way the surface faces
	/// (<see cref="PluginAim"/>); null if they aim at nothing within <paramref name="meters"/> meters.</summary>
	protected PluginAim Aim( RustPlayer player, float meters = 100f )
	{
		if ( !player.IsValid() || player.Controller is not { } pc || Scene is null ) return null;
		var eye = pc.EyePosition;
		var tr = Scene.Trace.Ray( eye, eye + pc.EyeAngles.Forward * meters * 39.37f ).IgnoreGameObjectHierarchy( player.GameObject ).RunIn( player.GameObject );
		if ( !tr.Hit || !tr.GameObject.IsValid() ) return null;
		var hit = tr.GameObject;
		var (target, kind) = hit.Components.GetInAncestorsOrSelf<DeployableObject>() is { } d ? (d.GameObject, "object")
			: hit.Components.GetInAncestorsOrSelf<StructurePiece>() is { } s ? (s.GameObject, "building")
			: hit.Components.GetInAncestorsOrSelf<RustPlayer>() is { } p ? (p.GameObject, "player")
			: hit.Components.GetInAncestorsOrSelf<Animal>() is { } a ? (a.GameObject, "animal")
			: hit.Components.GetInAncestorsOrSelf<HostileBot>() is { } b ? (b.GameObject, "bot")
			: hit.Components.GetInAncestorsOrSelf<Vehicle>() is { } v ? (v.GameObject, "vehicle")
			: (hit, "world");
		return new PluginAim { Target = target, Kind = kind, Point = tr.EndPosition, Normal = tr.Normal, Meters = tr.Distance / 39.37f };
	}

	/// <summary>Asks for this player's view as it comes in (<see cref="OnPlayerLook"/>), <paramref name="perSecond"/> times a second at most, up to 30, and only when it
	/// changed; 0 stops it. Their game sends it on purpose: watch the players you need, not the whole server. To ask again when they come back.</summary>
	protected void WatchLook( RustPlayer player, float perSecond = 20f )
	{
		if ( !player.IsValid() || !float.IsFinite( perSecond ) ) return;
		player.WatchLook( Name, perSecond );
		var state = $"look {Name}";
		if ( perSecond > 0f ) PluginHost.Hold( this, player, state, () => player.WatchLook( Name, 0f ) );
		else PluginHost.Release( player, state );
	}

	/// <summary>Turns a player's look towards a point. After a Teleport: worked out from where they arrive.</summary>
	protected void LookAt( RustPlayer player, Vector3 point )
	{
		if ( player.IsValid() ) player.LookAtPoint( point );
	}
	/// <summary>Turns a player's look towards an object: the head of a player or an NPC, else the object's center.</summary>
	protected void LookAt( RustPlayer player, GameObject target )
	{
		if ( !target.IsValid() ) return;
		var person = target.Components.Get<RustPlayer>() is not null || target.Components.Get<HostileBot>() is not null;
		LookAt( player, person ? target.WorldPosition + Vector3.Up * 60f : target.GetBounds().Center );
	}
	/// <summary>Turns a player's look: <paramref name="yaw"/> in degrees, <paramref name="pitch"/> positive downwards.</summary>
	protected void SetLook( RustPlayer player, float yaw, float pitch = 0f )
	{
		if ( player.IsValid() ) player.SetLook( pitch, yaw );
	}

	/// <summary>SteamID of the owner of a placed object (who placed it) or of a piece (who created the building); "" otherwise.</summary>
	protected string OwnerOf( GameObject placed )
	{
		if ( !placed.IsValid() ) return "";
		if ( placed.Components.Get<DeployableObject>() is { } d ) return d.OwnerSteamId ?? "";
		if ( placed.Components.Get<StructurePiece>() is { } p ) return p.Master?.OwnerSteamId ?? p.PlacedBy ?? "";
		if ( placed.Components.Get<StructureMaster>() is { } m ) return m.OwnerSteamId ?? "";
		return "";
	}

	/// <summary>The item a placed object or a piece is made from (custom ones included: <c>IsItem( placed, "id" )</c>), null otherwise.</summary>
	protected ItemDefinition PlacedItem( GameObject placed ) => !placed.IsValid() ? null
		: placed.Components.Get<DeployableObject>()?.Definition ?? placed.Components.Get<StructurePiece>()?.Definition;

	/// <summary>Is this placed object or piece the custom item <paramref name="id"/>?</summary>
	protected bool IsItem( GameObject placed, string id ) => PlacedItem( placed ) is { VariantId: not 0 } def && def.VariantId == ItemVariants.IdOf( id );

	/// <summary>Placed objects and building pieces of a player (SteamID) on the island, not in rooms: the objects they placed, the pieces of their buildings.</summary>
	protected List<GameObject> PlacedBy( string steamId )
	{
		var list = new List<GameObject>();
		if ( Scene is null || string.IsNullOrEmpty( steamId ) ) return list;
		foreach ( var d in Rooms.All<DeployableObject>( Scene, 0 ) ) if ( d.OwnerSteamId == steamId ) list.Add( d.GameObject );
		foreach ( var p in Rooms.All<StructurePiece>( Scene, 0 ) ) if ( OwnerOf( p.GameObject ) == steamId ) list.Add( p.GameObject );
		return list;
	}

	/// <summary>Placed objects and building pieces on the island, whoever owns them, whose position lies in the box between two opposite
	/// corners: an area a player marked, a plot. Host only.</summary>
	protected List<GameObject> PlacedIn( Vector3 corner, Vector3 opposite )
	{
		var (lo, hi) = (new Vector3( MathF.Min( corner.x, opposite.x ), MathF.Min( corner.y, opposite.y ), MathF.Min( corner.z, opposite.z ) ),
			new Vector3( MathF.Max( corner.x, opposite.x ), MathF.Max( corner.y, opposite.y ), MathF.Max( corner.z, opposite.z ) ));
		return PlacedWhere( at => at.x >= lo.x && at.x <= hi.x && at.y >= lo.y && at.y <= hi.y && at.z >= lo.z && at.z <= hi.z );
	}

	/// <summary>Placed objects and building pieces on the island, whoever owns them, within <paramref name="meters"/> of a point. Host only.</summary>
	protected List<GameObject> PlacedNear( Vector3 center, float meters )
	{
		var reach = meters.MeterToInch();
		return PlacedWhere( at => at.Distance( center ) <= reach );
	}

	/// <summary>A whole building from any of its pieces, or from an object it carries: its pieces, then the objects that stand on them or
	/// hang from them (doors, boxes, furnaces, beds). Empty for anything else. In the building's own room.</summary>
	protected List<GameObject> BuildingOf( GameObject placed )
	{
		var list = new List<GameObject>();
		if ( !placed.IsValid() || Scene is null ) return list;
		var master = placed.Components.Get<StructureMaster>() ?? placed.Components.Get<StructurePiece>()?.Master ?? placed.Components.Get<DeployableObject>()?.Carrier();
		if ( !master.IsValid() ) return list;
		foreach ( var p in master.Pieces ) if ( p.IsValid() ) list.Add( p.GameObject );
		// Near first: Carrier casts a ray, only worth it beside this building
		foreach ( var d in Rooms.All<DeployableObject>( Scene, master.GameObject ) )
			if ( d.IsValid() && master.Near( d.WorldPosition, 4f.MeterToInch() ) && d.Carrier() == master ) list.Add( d.GameObject );
		return list;
	}

	/// <summary>Island objects and pieces whose position passes <paramref name="inside"/>.</summary>
	List<GameObject> PlacedWhere( Func<Vector3, bool> inside )
	{
		var list = new List<GameObject>();
		if ( Scene is null ) return list;
		foreach ( var d in Rooms.All<DeployableObject>( Scene, 0 ) ) if ( d.IsValid() && inside( d.WorldPosition ) ) list.Add( d.GameObject );
		foreach ( var p in Rooms.All<StructurePiece>( Scene, 0 ) ) if ( p.IsValid() && inside( p.WorldPosition ) ) list.Add( p.GameObject );
		return list;
	}

	/// <summary>Where this player would place a building piece (<paramref name="item"/>: "Wood Wall", or the id of a custom one), from their own eyes, on the grid of the
	/// building they look at, as their ghost shows it; null for anything but a building piece. Costs about one frame of that ghost: on a key or
	/// a command, not every frame for everyone.</summary>
	protected PluginPlacement AimBuilding( RustPlayer player, string item ) =>
		Networking.IsHost && player.IsValid() && BuildingItem( item ) is { } def ? player.GetComponent<BuildingPlacer>()?.AimFor( def ) : null;

	/// <summary>Places a real building piece for this player, as one they built: the same damage, protection, decay, repair, doors, raid alerts, save
	/// and wipe. Where the game wants pillars or a foundation it holds without them, and never falls with its neighbours.
	/// <paramref name="near"/>: the building it joins, or any piece of it (<see cref="PluginPlacement.Building"/>); null: a new one. Within 2 units and 2 degrees of the grid
	/// it takes that place, and the game's pieces fit on it; elsewhere it stays exactly there and nothing snaps to it. The ground, other
	/// buildings, no-build zones and CanBuild are still asked: refused, this returns null. Takes no item, see TakeItem.</summary>
	protected GameObject PlaceBuilding( RustPlayer player, string item, Vector3 position, float yaw, GameObject near = null ) =>
		player.IsValid() && BuildingItem( item ) is { } def ? player.GetComponent<BuildingPlacer>()?.PlaceFor( def, position, yaw, near.IsValid() ? near.Components.GetInAncestorsOrSelf<StructureMaster>() : null ) : null;

	/// <summary>Turns a building piece into another of the same type, a wood wall into a metal one: it stays in its place with its owner, its doors and what stands on it,
	/// and keeps its share of health (<see cref="SetPlacedHealth"/>). Takes no item, see TakeItem. <c>false</c>, nothing changes: not a piece, or not the same type.
	/// While a building is of two materials, players add pieces of its first one; the second one's turn comes when every piece has it.</summary>
	protected bool UpgradeBuilding( GameObject piece, string item ) => Networking.IsHost && piece.IsValid() && BuildingItem( item ) is { } def
		&& piece.Components.Get<StructurePiece>() is { } p && p.Master is { } master && master.Upgrade( p, def );

	/// <summary>Sets the health of a building piece or a placed object, from 1 to its maximum (<c>PlacedItem( placed ).MaxHealth</c>): a repair, or wear. See
	/// Demolish to remove it.</summary>
	protected void SetPlacedHealth( GameObject placed, float health )
	{
		if ( !Networking.IsHost || !placed.IsValid() || placed.IsDestroyed || !float.IsFinite( health ) || PlacedItem( placed ) is not { MaxHealth: > 0 } def ) return;
		var value = Math.Clamp( health, 1f, MathF.Max( 1f, def.MaxHealth ) );
		if ( placed.Components.Get<DeployableObject>() is { } d ) d.SetHealth( value );
		else if ( placed.Components.Get<StructurePiece>() is { } p ) p.SetHealth( value );
	}

	static ItemDefinition BuildingItem( string item ) => (ItemVariants.Find( item ) ?? ItemDatabase.Find( item )) is { PlaceModel: not null } def && def.StructureType != StructureType.None ? def : null;

	/// <summary>Destroys a placed object (its contents drop in a bag) or a piece (with what rested on it), giving nothing back.</summary>
	protected void Demolish( GameObject placed )
	{
		if ( !placed.IsValid() ) return;
		if ( placed.Components.Get<DeployableObject>() is { } d ) d.Remove();
		else placed.Components.Get<StructurePiece>()?.Demolish();
	}

	/// <summary>This player's maximum health (100 in Legacy), for example by their level: their health bar follows. Their health
	/// comes down to the cap if it is lowered. Not saved, and back to 100 when the plugins restart: set it again in OnLoaded
	/// (connected players) and OnPlayerConnected. In another plugin's mini-game (<c>aside</c>), it stays at 100: the value waits for their return.</summary>
	protected void SetMaxHealth( RustPlayer player, float value )
	{
		if ( !player.IsValid() ) return;
		player.SetMaxVitals( value, null, Elsewhere( player ) );
		PluginHost.Hold( this, player, "max health", () => player.SetMaxVitals( RustPlayer.DefaultMaxHealth, null, Elsewhere( player ) ) );
	}
	/// <summary>This player's maximum calories (3000 in Legacy), like <see cref="SetMaxHealth"/>.</summary>
	protected void SetMaxCalories( RustPlayer player, float value )
	{
		if ( !player.IsValid() ) return;
		player.SetMaxVitals( null, value, Elsewhere( player ) );
		PluginHost.Hold( this, player, "max calories", () => player.SetMaxVitals( null, RustPlayer.DefaultMaxCalories, Elsewhere( player ) ) );
	}

	/// <summary>Changes a server setting ("rl_gather_rate", 2), like the server owner in the console: those of the game settings,
	/// except the admin menu (false and a warning otherwise). The previous value comes back when the plugins stop, even after
	/// a sudden stop of the server, unless the server owner changed the setting in the meantime.</summary>
	protected bool SetSetting( string conVar, float value )
	{
		if ( !Networking.IsHost ) return false;
		if ( PluginSettings.Allowed( conVar ) is not { } setting )
		{
			Log.Warning( $"[{Name}] setting '{conVar}' can't be changed by a plugin" );
			return false;
		}
		PluginHost.SetSetting( setting, value );
		PluginHost.Hold( this, null, $"setting {setting.ConVar}", () => PluginHost.RestoreSettings( setting.ConVar ) );
		return true;
	}
	/// <summary>Current value of a game settings entry ("rl_pvp": 1 or 0).</summary>
	protected float GetSetting( string conVar ) => GameSettingsCatalog.Settings.FirstOrDefault( s => s.ConVar == conVar ) is { } s
		? GameSettingsCatalog.Parse( s, ConsoleSystem.GetValue( conVar, null ) ) : 0f;

	/// <summary>Weather of the whole island: "clear", "rain" or "storm".</summary>
	protected string Weather => TimeOfDay.Island is { } sky ? RainRules.WeatherName( sky.Raining, sky.Storming ) : "clear";
	/// <summary>Changes the weather for everyone ("clear", "rain", "storm"); <paramref name="instant"/>: without the 2 minutes
	/// of fade, the ground wet or dry at once. It then goes on by the game's draw, unless a plugin holds it
	/// (<see cref="CanChangeWeather"/>).</summary>
	protected void SetWeather( string weather, bool instant = false )
	{
		if ( RainRules.ParseWeather( weather ) is not { } w ) { Log.Warning( $"[{Name}] no weather called '{weather}': clear, rain or storm" ); return; }
		if ( Networking.IsHost ) TimeOfDay.Island?.SetRaining( w.Raining, instant, w.Storming, byPlugin: true );
	}
	/// <summary>Legacy's time of day (0 to 24, 12 noon).</summary>
	protected float Hour => TimeOfDay.Island?.Hour ?? 12f;
	protected void SetHour( float hour )
	{
		if ( Networking.IsHost ) TimeOfDay.Island?.SetHour( hour );
	}

	/// <summary>Metabolism multipliers for the whole server (<see cref="MetabolismRules"/>): hunger, cold, radiation,
	/// regeneration, damage from hunger, bleeding and poison, and <c>ColdDamagePerMinute</c> (cold that hurts, not in
	/// Legacy). Back to 1 (and 0) when the plugins restart: set them in OnLoaded.</summary>
	protected MetabolismRules Metabolism => MetabolismRules.Current.For( Name );

	// ------------------------------------------------------------------ autres plugins

	/// <summary>Is this plugin running on the server?</summary>
	protected bool HasPlugin( string plugin ) => PluginHost.RunningNames.Contains( PluginHost.NowCalled( plugin ), StringComparer.OrdinalIgnoreCase );
	/// <summary>Asks another plugin for something (its <see cref="OnPluginCall"/>): <c>CallPlugin( "Economy", "take", steamId, "50" )</c>.
	/// Null if it is not running or does not know the method.</summary>
	protected string CallPlugin( string plugin, string method, params string[] args ) => PluginHost.CallPlugin( plugin, method, args );
	/// <summary>The same call without text: <c>CallPlugin&lt;int&gt;( "Economy", "balance", player )</c>. The answer in the type asked for
	/// (read from text if the plugin answers in text), default if it is not running, does not know the method or if the answer cannot be read as that type.</summary>
	protected T CallPlugin<T>( string plugin, string method, params object[] args ) => PluginHost.CallPlugin<T>( plugin, method, args );

	// ------------------------------------------------------------------ web

	/// <summary>Reads a web address without making the game wait; <paramref name="done"/> gets the answer, or why there is none. Only for the
	/// plugins the server owner named in rl_plugins_http (<see cref="PluginHttp"/>). False: nothing was sent, the console says why, and
	/// <paramref name="done"/> is not called. Without <paramref name="done"/>, a failure is written in the console.</summary>
	protected bool HttpGet( string url, Action<PluginHttpReply> done = null, Dictionary<string, string> headers = null ) => PluginHttp.Send( this, "GET", url, "", headers, done );
	/// <summary>Sends <paramref name="body"/> as JSON: an object of a class of the plugin, or a text that already is what the server wants
	/// (another type than JSON: the Content-Type header). The rest as in <see cref="HttpGet"/>.</summary>
	protected bool HttpPost<T>( string url, T body, Action<PluginHttpReply> done = null, Dictionary<string, string> headers = null ) =>
		PluginHttp.Send( this, "POST", url, body as string ?? Json.Serialize( body ), headers, done );
	/// <summary>The same with another method: PUT, PATCH, DELETE, HEAD.</summary>
	protected bool HttpSend( string method, string url, string body = "", Action<PluginHttpReply> done = null, Dictionary<string, string> headers = null ) =>
		PluginHttp.Send( this, method, url, body, headers, done );

	/// <summary>Kicks a player with this reason. False for the host and admins.</summary>
	protected bool Kick( RustPlayer player, string reason )
	{
		if ( !Networking.IsHost || !player.IsValid() || IsAdmin( player ) || player.Network.Owner is not { IsHost: false } connection ) return false;
		Log.Info( $"[{Name}] kicked {player.DisplayName} ({player.SteamId}): {reason}" );
		connection.Kick( string.IsNullOrWhiteSpace( reason ) ? "Kicked by the server." : RichChat.Strip( Lang.Plain( reason ) ) );   // the engine's own screen shows it
		return true;
	}

	/// <summary>Sends the supply plane, which drops its crates near this point (20 m); null: at a random place, like the game's own.</summary>
	protected void CallAirdrop( Vector3? near = null )
	{
		if ( Networking.IsHost ) Scene?.GetAllComponents<LootSpawner>().FirstOrDefault()?.SupplyDrop( near );
	}

	/// <summary>A C130 without crates, ramp open, for passengers (<see cref="Board"/>): it comes from 300 m before the circle of
	/// <paramref name="meters"/> around <paramref name="over"/>, crosses it through the middle 300 m up, towards <paramref name="yaw"/>, at
	/// <paramref name="speed"/> m/s, and disappears. Null outside the host.</summary>
	protected SupplyPlane SpawnPlane( Vector3 over, float meters, float yaw = 0f, float speed = 40f ) => Scene is null || !Networking.IsHost ? null
		: SupplyPlane.Launch( Scene, over, yaw, Math.Max( 1f, meters ) * 39.37f + SupplyPlane.Margin, Math.Clamp( speed, 1f, 250f ) * 39.37f );
	/// <summary>The player boards the plane: they see it from outside, without a body, nothing in hand, untouchable. Space: they jump, once above
	/// the circle, then as with <see cref="Parachute"/>; at the end of the circle they jump by themselves. <c>false</c>: dead, in a car, flying, spectator, or
	/// in another room than the plane.</summary>
	protected bool Board( RustPlayer player, SupplyPlane plane ) => player.IsValid() && plane.IsValid() && player.StartFall( plane );
	/// <summary>The player parachutes down from where they are (teleport them first, in the air) or jumps from the plane: free fall at 45 m/s, then the canopy at
	/// 8 m/s, opened with Space or by itself 90 m above the ground. They steer, they can shoot and be hit, and land without damage.
	/// <c>player.Parachuting</c> until the ground.</summary>
	protected bool Parachute( RustPlayer player ) => player.IsValid() && player.StartFall( null );
	/// <summary>An NPC jumps from <paramref name="from"/> (<c>plane.Exit</c>: the plane's ramp) and falls like a player, seen by everyone, to
	/// <paramref name="landing"/>, a point on the ground (<see cref="FreeSpot"/>, 150 m away at most). <c>bot.Parachuting</c> until then: it does nothing
	/// else, but it can be hit.</summary>
	protected bool Parachute( HostileBot bot, Vector3 from, Vector3 landing ) => bot.IsValid() && bot.StartFall( from, landing );

	/// <summary>Removes the arrows stuck in this player, lost (the end of a round). Entering a game that puts their things aside
	/// (<see cref="PluginRoom.Add"/>) and leaving it already do it.</summary>
	protected void ClearArrows( RustPlayer player )
	{
		if ( player.IsValid() && player.GetComponent<PlayerBody>() is { } body ) body.Arrows.Clear();
	}

	/// <summary>Opens or closes a placed door, without looking at its lock. False if it is not a door.</summary>
	protected bool SetDoor( GameObject door, bool open ) => door.IsValid() && door.Components.Get<DoorObject>() is { } d && d.ForceOpen( open );

	/// <summary>Multiplies this player's speed, jump height and gravity (1: the game's; from 0.1 to 5). Back to 1 when the plugins
	/// restart: set it again in OnLoaded and OnPlayerConnected. On a creature (<see cref="SetBody"/>), waits until the player is themselves again.</summary>
	protected void SetMovement( RustPlayer player, float speed = 1f, float jump = 1f, float gravity = 1f )
	{
		if ( !player.IsValid() ) return;
		static float Safe( float v ) => float.IsFinite( v ) ? Math.Clamp( v, 0.1f, 5f ) : 1f;
		player.SetOwnMovement( new Vector3( Safe( speed ), Safe( jump ), Safe( gravity ) ) );
		PluginHost.Hold( this, player, "movement", () => player.SetOwnMovement( Vector3.One ) );
	}

	/// <summary>Plate above HEALTH and FOOD, with COLD and BLEEDING (<paramref name="icon"/>: as in <see cref="PluginNotice.Icon"/>). Same
	/// <paramref name="id"/>: replaced.</summary>
	protected void SetStatus( RustPlayer player, string id, string text, string color = "#ffffff", string icon = "" )
	{
		if ( !player.IsValid() ) return;
		if ( !PluginHost.CanUse( this, player ) ) { RemoveStatus( player, id ); return; }
		static string Clean( string s ) => (s ?? "").Replace( '\t', ' ' );
		Set( player.PluginStatus, $"{Name}.{id}", $"{Name}.{id}\t{Clean( text )}\t{HudLook.Hex( color, "#ffffff" )}\t{Clean( icon )}" );
	}
	protected void RemoveStatus( RustPlayer player, string id )
	{
		if ( player.IsValid() ) Remove( player.PluginStatus, $"{Name}.{id}" );
	}

	/// <summary>Opens for this player a chest of their own, wherever they are (backpack, kit chest): <paramref name="contents"/> is what the plugin
	/// saved in <see cref="OnBoxChanged"/> (null: empty). The game does not save it. Closed when the player closes their
	/// inventory, dies or leaves. The one they had open: close it first (<see cref="CloseBox"/>) before reading your data.</summary>
	protected bool OpenBox( RustPlayer player, string id, string title, int slots, List<WorldSave.SlotData> contents = null )
	{
		if ( !Networking.IsHost || !player.IsValid() || player.IsDead || Elsewhere( player ) ) return false;
		PluginBox.CloseFor( player );
		// what does not fit would be missing from the next OnBoxChanged, and lost once the plugin saves it
		foreach ( var s in contents ?? new() ) slots = Math.Max( slots, s.Slot + 1 );
		return PluginBox.Open( this, player, id, title, Math.Clamp( slots, 1, 40 ), contents );
	}
	/// <summary>Closes the chest open for this player; its last contents are passed to <see cref="OnBoxChanged"/> before this returns.</summary>
	protected void CloseBox( RustPlayer player )
	{
		if ( Networking.IsHost && player.IsValid() ) PluginBox.CloseFor( player );
	}

	/// <summary>Line in the server's console and log.</summary>
	protected void Puts( string text ) => Log.Info( $"[{Name}] {text}" );

	/// <summary>Connected players.</summary>
	protected IEnumerable<RustPlayer> Players => Scene?.GetAllComponents<RustPlayer>() ?? Enumerable.Empty<RustPlayer>();
	/// <summary>A connected player by SteamID or by name (exact first, then the start of the name); null for an empty text.</summary>
	protected RustPlayer FindPlayer( string nameOrId )
	{
		if ( string.IsNullOrWhiteSpace( nameOrId ) ) return null;   // every name starts with nothing
		var list = Players.ToList();
		if ( Permissions.IsSteamId( nameOrId ) ) return list.FirstOrDefault( p => p.SteamId == nameOrId );   // its owner or nobody: never read as a name
		return list.FirstOrDefault( p => p.SteamId == nameOrId )
			?? list.FirstOrDefault( p => string.Equals( p.DisplayName, nameOrId, StringComparison.OrdinalIgnoreCase ) )
			?? list.FirstOrDefault( p => p.DisplayName?.StartsWith( nameOrId, StringComparison.OrdinalIgnoreCase ) == true );
	}
	/// <summary>This player ignores that one (/ignore, or their chat muted from the name menu): do not let a request or a private message of
	/// <paramref name="other"/> reach them. It says nothing about the other way round. False until their machine has sent the list, a second after they
	/// arrive. Never tell <paramref name="other"/>: answer as for a player who does not reply.</summary>
	protected bool IsIgnoring( RustPlayer player, RustPlayer other ) => player.IsValid() && other.IsValid() && player.Ignoring( other.SteamId );
	/// <summary>SteamID of the players this one ignores, the last 256, connected or not; empty until their machine has sent them.</summary>
	protected List<string> IgnoredPlayers( RustPlayer player ) => player.IsValid() ? player.IgnoredIds : new List<string>();

	/// <summary>Admin for plugins: the host of a lobby, or an admin of the dedicated server (admin claim, or named in Admin > Players).
	/// The server owner can also keep a whole plugin for admins (rl_plugins_admin_only), without touching its code.</summary>
	protected bool IsAdmin( RustPlayer player ) => PluginHost.IsAdmin( player );

	// ------------------------------------------------------------------ groups and permissions (Permissions)

	/// <summary>Declares a permission of this plugin ("kits.vip"): rl_perm list and the menus show it.</summary>
	protected void RegisterPermission( string perm ) => Permissions.Register( perm );
	/// <summary>Does this player (SteamID) have this permission? Admins have them all.</summary>
	protected bool HasPermission( string steamId, string perm ) => PluginHost.HasPermission( steamId, perm );
	protected bool InGroup( string steamId, string group ) => Permissions.InGroup( steamId, group );
	/// <summary>Is this group the other one, or below it (its parent, the parent of its parent...)?</summary>
	protected bool GroupInherits( string group, string parent ) => Permissions.Inherits( group, parent );
	protected List<string> GroupsOf( string steamId ) => Permissions.GroupsOf( steamId ).ToList();
	protected List<string> AllGroups => Permissions.GroupNames.ToList();
	/// <summary>Creates a group if it does not exist ("vip"), which may inherit from another; false if it existed.</summary>
	protected bool CreateGroup( string group, string parent = "" ) => Permissions.CreateGroup( group, parent );
	protected bool AddToGroup( string steamId, string group ) => Permissions.AddToGroup( steamId, group, FindPlayer( steamId )?.DisplayName ?? "" );
	protected bool RemoveFromGroup( string steamId, string group ) => Permissions.RemoveFromGroup( steamId, group );
	/// <summary>Gives a permission to a group (its name) or to a player (their SteamID); false if they already had it.</summary>
	protected bool GrantPermission( string groupOrSteamId, string perm ) => Permissions.Grant( groupOrSteamId, perm );
	protected bool RevokePermission( string groupOrSteamId, string perm ) => Permissions.Revoke( groupOrSteamId, perm );

	/// <summary>Connected players and slots of the server, without its queue.</summary>
	protected int PlayerCount => Connection.All.Count( c => c.IsActive && !(Application.IsDedicatedServer && c.IsHost) && !ServerQueue.IsQueued( c ) );
	protected int MaxPlayers => Application.IsDedicatedServer ? ServerQueue.Slots : Networking.MaxPlayers;
	/// <summary>Slots of the queue (rl_queue); 0: no queue, a full server refuses.</summary>
	protected int QueueSize => ServerQueue.Enabled ? ServerConfig.QueueSize : 0;

	/// <summary>Gives an item by its name, as in the admin menu, or a custom item (<see cref="DefineItem"/>) by its
	/// name or id; armor goes in its slot if it is free. Returns what did not fit in the inventory (0: all given).</summary>
	protected int Give( RustPlayer player, string item, int amount = 1 ) => !player.IsValid() || Elsewhere( player ) ? amount
		: AdminKits.GiveItem( player.Inventory, ItemVariants.Find( item ) ?? ItemDatabase.Find( item ), amount );
	/// <summary>Mounts an attachment ("Holo sight", "Red Dot Sight", "Laser Sight", "Silencer", "Flashlight Mod", "2x Scope", "3x Scope" and "4x Scope" (Bolt, M4, MP5A4), "8x Scope" (Bolt, M4)) on
	/// each firearm this player carries that can have one; false: none got it.</summary>
	protected bool FitMod( RustPlayer player, string mod )
	{
		if ( !Networking.IsHost || !player.IsValid() || Elsewhere( player ) || ItemDatabase.Find( mod ) is not { IsWeaponMod: true } def ) return false;
		var inv = player.Inventory;
		var fitted = false;
		for ( var i = 0; i < inv.Slots.Count; i++ )
		{
			var s = inv.Get( i );
			if ( !WeaponMods.Fits( s, def ) || s.UsedModSlots >= (s.Definition?.MaxModSlots ?? 0) ) continue;
			inv.SetSlot( i, s with { Mods = s.Mods | def.ModFlag, ModSlotRoll = Math.Max( s.ModSlotRoll, s.UsedModSlots + 2 ) } );   // one more slot, plus 1
			fitted = true;
		}
		return fitted;
	}
	/// <summary>What this player holds becomes <paramref name="item"/>: a custom item made from the same game item (<see cref="PluginItem.Base"/>), or that game
	/// item, plain. Its wear, rounds, uses, accessories and number stay. False, nothing changed: empty-handed, or another game item.</summary>
	protected bool ChangeHeld( RustPlayer player, string item )
	{
		if ( !Networking.IsHost || !player.IsValid() || player.IsDead || Elsewhere( player ) || (ItemVariants.Find( item ) ?? ItemDatabase.Find( item )) is not { } def ) return false;
		var inv = player.Inventory;
		var held = inv.ActiveStack;
		if ( held.IsEmpty || held.ItemId != def.ItemId ) return false;
		inv.SetSlot( inv.ActiveSlotIndex, held with { Variant = def.VariantId } );
		PluginHost.InventoriesChanged( new[] { inv }, record: true );   // the same item, not one more: no OnItemAdded
		return true;
	}
	/// <summary>The looks this player carries everywhere, mini-games of other plugins included: what they hold of a game item is drawn, for them and for who
	/// sees them, with the color, metal or picture of a custom item made from it (<see cref="PluginItem.Base"/>). The item itself does not change: its name, its
	/// numbers and <see cref="CountItem"/> stay. Replaces the list given before (one for all the plugins: the last one to speak wins); null or empty: none.
	/// Forgotten when they leave or the plugins restart.</summary>
	protected void SetSkins( RustPlayer player, List<string> items )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return;
		var ids = (items ?? new()).Select( ItemVariants.Find ).Where( d => d is not null ).Select( d => d.VariantId ).Distinct().ToList();
		PluginHost.Hold( this, player, "skins", player.PluginSkins.Clear );
		if ( player.PluginSkins.SequenceEqual( ids ) ) return;
		player.PluginSkins.Clear();
		foreach ( var id in ids ) player.PluginSkins.Add( id );
	}
	/// <summary>This item (by its name or id) stays in this player's belt for <paramref name="seconds"/>, 600 at most: put away if it is in
	/// hand, it cannot be taken out, and its icon shows the wait. 0: ready at once, as when the plugins restart.</summary>
	protected void SetItemCooldown( RustPlayer player, string item, float seconds )
	{
		if ( !Networking.IsHost || !player.IsValid() || Elsewhere( player ) || !float.IsFinite( seconds ) || (ItemVariants.Find( item ) ?? ItemDatabase.Find( item )) is not { } def ) return;
		player.HoldBack( def, Math.Clamp( seconds, 0f, 600f ) );
		PluginHost.Hold( this, player, $"{PluginHost.Wait}{def.ItemId} {def.VariantId}", () => player.HoldBack( def, 0f ) );
	}
	/// <summary>How long this player waits with their weapons, times the game's own, 0 to 20: <paramref name="deploy"/>, taking one in hand before it can
	/// fire, aim or be put away; <paramref name="reload"/>, reloading (a bow: how long it stays in hand after an arrow). 0: no wait at all, 0.5: half, 3: three
	/// times as long, 1: the game's. The gauge on their belt, the animations and the server all follow. <paramref name="item"/>: for that item alone (its name or
	/// id), which then wins over what is set for the others; empty: every item, and <c>SetWeaponWaits( player )</c> puts the game's back everywhere. A reload
	/// under way ends as it began. Kept when they die, forgotten when they leave or the plugins restart.</summary>
	protected void SetWeaponWaits( RustPlayer player, float deploy = 1f, float reload = 1f, string item = "" )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return;
		ItemDefinition def = null;
		if ( !string.IsNullOrEmpty( item ) && (def = ItemVariants.Find( item ) ?? ItemDatabase.Find( item )) is null ) { Log.Warning( $"[{Name}] SetWeaponWaits: no item called '{item}'" ); return; }
		player.SetWaits( def, (deploy, reload) );
		PluginHost.Hold( this, player, $"weapon waits {def?.ItemId} {def?.VariantId}", () => player.SetWaits( def, null ) );
	}
	/// <summary>This player takes in hand the slot <paramref name="slot"/> of their belt, 1 to 6; 0: they put away what they hold.</summary>
	protected void HoldSlot( RustPlayer player, int slot = 1 )
	{
		if ( Networking.IsHost && player.IsValid() && !Elsewhere( player ) ) player.Inventory.HoldBelt( Math.Clamp( slot, 0, PlayerInventory.BeltSlots ) - 1 );
	}
	/// <summary>This player enters a mini-game of this plugin, their inventory put aside (or leaves it): until then <see cref="Give"/>,
	/// <see cref="CountItem"/>, <see cref="TakeItem"/>, <see cref="GiveKit"/>, <see cref="RestoreInventory"/> and <see cref="OpenBox"/> of the other plugins leave them alone (nothing fits,
	/// they have nothing), and <see cref="Playing"/> tells them where the player is. Call it before <see cref="SaveInventory"/>. Forgotten when the plugins restart.</summary>
	protected void SetPlaying( RustPlayer player, bool playing )
	{
		if ( !player.IsValid() || (!playing && player.PluginGame != Name) ) return;
		if ( playing ) PluginBox.CloseFor( player );   // another plugin's open box would take the mini-game's items
		player.PluginGame = playing ? Name : "";
	}
	/// <summary>The plugin whose mini-game this player is in (<see cref="SetPlaying"/>), "" if none: their kills do not count elsewhere.</summary>
	protected string Playing( RustPlayer player ) => player.IsValid() ? player.PluginGame : "";
	bool Elsewhere( RustPlayer player ) => player.PluginGame.Length > 0 && player.PluginGame != Name;
	/// <summary>Puts an item in a container (a bag of <see cref="SpawnLootBag"/>); returns what did not fit.</summary>
	protected int Give( ItemContainer container, string item, int amount = 1 ) => !container.IsValid() || (ItemVariants.Find( item ) ?? ItemDatabase.Find( item )) is not { } def
		? amount : AdminKits.GiveItem( container, def, amount );
	/// <summary>Moves items of a slot to another container, or to another slot of the same one: never a copy nor a loss. <paramref name="toSlot"/> -1: on
	/// the same items first, then the free slots; a chosen slot must be free or hold the same item. <paramref name="amount"/> 0: the whole
	/// stack. Returns how many moved: 0 when the target is full, refuses the item, or is a crate of the world (players only take from it).</summary>
	protected int MoveItem( ItemContainer from, int slot, ItemContainer to, int toSlot = -1, int amount = 0 )
	{
		bool Closed( ItemContainer c ) => !c.IsValid() || (c is PlayerInventory && c.Components.Get<RustPlayer>() is { } p && Elsewhere( p ));
		return Closed( from ) || Closed( to ) ? 0 : ItemContainer.Move( from, slot, to, toSlot, amount );
	}
	/// <summary>How many of this item this player has (name of the admin menu, or custom item), in their whole inventory.</summary>
	protected int CountItem( RustPlayer player, string item ) => player.IsValid() && !Elsewhere( player ) && player.Inventory is { } inv
		&& (ItemVariants.Find( item ) ?? ItemDatabase.Find( item )) is { } def ? inv.Slots.Where( s => s.ItemId == def.ItemId && s.Variant == def.VariantId ).Sum( s => s.Amount ) : 0;
	/// <summary>Takes <paramref name="amount"/> of this item from this player's inventory; false (nothing taken) if they do not have enough.</summary>
	protected bool TakeItem( RustPlayer player, string item, int amount )
	{
		if ( !Networking.IsHost || amount <= 0 || CountItem( player, item ) < amount ) return false;
		var def = ItemVariants.Find( item ) ?? ItemDatabase.Find( item );
		var inv = player.Inventory;
		for ( var i = 0; i < inv.Slots.Count && amount > 0; i++ )
		{
			var s = inv.Get( i );
			if ( s.ItemId != def.ItemId || s.Variant != def.VariantId ) continue;
			var take = Math.Min( s.Amount, amount );
			inv.TakeFromSlot( i, take );
			amount -= take;
		}
		return true;
	}

	/// <summary>Creates a custom item from an item of the game (<see cref="PluginItem"/>): its name, its description, its
	/// icon and changed values; it keeps the model and the rules of its base. Call it in OnLoaded. Players
	/// receive it when they join; it stays in inventories and the save, and becomes its base again if the plugin disappears.</summary>
	protected void DefineItem( PluginItem item )
	{
		if ( ItemVariants.Register( item ) is not null ) PluginHost.SyncSoon();
	}
	/// <summary>How many of a game item one slot holds, for everyone, until the plugins restart (then the game's size is back). A stack that is bigger
	/// already stays as it is, nothing can be added to it. Refused for an item with a state of its own (<see cref="PluginStacks.HasState"/>). A
	/// custom item has its own: <c>Stats["MaxStack"]</c>.</summary>
	protected void SetStackSize( string item, int size )
	{
		if ( ItemDatabase.Find( item ) is not { } def ) { Log.Warning( $"[{Name}] SetStackSize: no game item called '{item}'" ); return; }
		if ( PluginStacks.HasState( def ) ) { Log.Warning( $"[{Name}] SetStackSize: {item} cannot stack, each one has its own rounds, uses, wear or accessories" ); return; }
		PluginStacks.Set( def, size );
		PluginHost.Hold( this, null, $"stack {def.ItemId}", () => PluginStacks.Unset( def ) );
		PluginHost.SyncSoon();
	}
	/// <summary>Creates a recipe (<see cref="PluginRecipe"/>): of an item of the game (it replaces its own, players who
	/// knew it keep it) or of a custom item. Call it in OnLoaded: plugin recipes are forgotten
	/// when they restart, the game's come back.</summary>
	protected void DefineRecipe( PluginRecipe recipe )
	{
		PluginRecipes.Define( recipe );
		HoldRecipe( recipe?.Result );
		PluginHost.SyncSoon();
	}
	/// <summary><see cref="DefineRecipe"/> while people craft: the orders of this item made with the recipe before are cancelled, and give back exactly what they took (nothing
	/// for one paid when it ends). The other orders keep their place and their progress. Returns how many orders were cancelled; a wrong recipe changes nothing.</summary>
	protected int ReplaceRecipe( PluginRecipe recipe )
	{
		if ( Scene is null || !Networking.IsHost || recipe is null ) return 0;
		var old = (ItemVariants.Find( recipe.Result ) ?? ItemDatabase.Find( recipe.Result )) is { } def ? ItemDatabase.Blueprints.FirstOrDefault( b => b.Result == def ) : null;
		if ( !PluginRecipes.Define( recipe ) ) return 0;
		HoldRecipe( recipe.Result );
		PluginHost.SyncSoon();
		return Scene.GetAllComponents<RustPlayer>().ToList().Sum( p => p.Crafting?.CancelOrders( old ) ?? 0 );
	}
	/// <summary>This item can no longer be crafted (until the plugins restart).</summary>
	protected void RemoveRecipe( string item )
	{
		PluginRecipes.Remove( item );
		HoldRecipe( item );
		PluginHost.SyncSoon();
	}
	void HoldRecipe( string item )
	{
		if ( (ItemVariants.Find( item ) ?? ItemDatabase.Find( item )) is { } def ) PluginHost.Hold( this, null, $"recipe {def.VariantId} {def.ItemId}", () => PluginRecipes.Forget( def ) );
	}
	/// <summary>An item's current recipe, to copy and change (double its ingredients...); null if it has none.</summary>
	protected PluginRecipe RecipeOf( string item ) => (ItemVariants.Find( item ) ?? ItemDatabase.Find( item )) is { } def
		? PluginRecipes.Describe( ItemDatabase.Blueprints.FirstOrDefault( b => b.Result == def ) ) : null;
	/// <summary>This player learns this item's recipe, as with a blueprint.</summary>
	protected void Teach( RustPlayer player, string item )
	{
		var def = ItemVariants.Find( item ) ?? ItemDatabase.Find( item );
		if ( player.IsValid() && def is not null && ItemDatabase.Blueprints.FirstOrDefault( b => b.Result == def ) is { } bp ) player.Crafting?.Learn( bp );
	}

	/// <summary>Creates a custom mob from a species of the game (<see cref="PluginMob"/>): health, damage, speed, size,
	/// tint, loot, and if wanted its model, its material, its head bone and its animations. Call it in OnLoaded.</summary>
	protected void DefineMob( PluginMob mob ) => PluginMobs.Define( mob );

	/// <summary>Changes the look of a species of the game ("Zombie", "Fast Zombie", "Wolf"...) everywhere, those already there included: only
	/// <see cref="PluginMob.Model"/>, Material, HeadBone and the animation names of <paramref name="look"/> count. Null: its look comes back.
	/// Over when the plugins restart: set it again in OnLoaded.</summary>
	protected void SetMobLook( string species, PluginMob look )
	{
		if ( Scene is null || !Networking.IsHost ) return;
		using var scope = Scene.Push();
		PluginMobs.SetLook( Scene, species, look );
		PluginHost.Hold( this, null, $"look {species}", () => PluginMobs.SetLook( PluginHost.CurrentScene, species, null ) );
	}

	/// <summary>Spawns a mob: a custom mob (<see cref="DefineMob"/>) or a species of the game ("Wolf", "Zombie").
	/// Custom mobs disappear when the plugins restart; the game's stay. Null if the name is unknown.</summary>
	protected Animal SpawnMob( string name, Vector3 position )
	{
		if ( Scene is null || !Networking.IsHost ) return null;
		var json = PluginMobs.JsonOf( name );
		var species = json is not null ? PluginMobs.Resolve( json ) : AnimalSpecies.Find( name );
		if ( species is null ) { Log.Warning( $"[{Name}] no mob called '{name}'" ); return null; }
		using var scope = Scene.Push();
		var mob = AnimalSpawner.Spawn( Scene, species, position, json );
		if ( mob is not null ) mob.SpawnedBy = Name;
		return mob;
	}

	/// <summary>An ore or a wood pile of the game ("Sulfur Ore", "Metal Ore", "Stone Ore", "Wood Pile"), gathered with the same tools and yields as the island's. On any
	/// ground, a prop too; the host keeps none of it: it does not come back, and is not saved. Null if the name is unknown or there is no ground there.</summary>
	protected GameObject SpawnResource( string name, Vector3 position )
	{
		if ( Scene is null || !Networking.IsHost ) return null;
		var kind = ResourceNodes.All.FirstOrDefault( k => string.Equals( k.Name, name, StringComparison.OrdinalIgnoreCase ) );
		if ( kind.Name is null ) { Log.Warning( $"[{Name}] no resource called '{name}': {string.Join( ", ", ResourceNodes.All.Select( k => k.Name ) )}" ); return null; }
		using var scope = Scene.Push();
		var ground = Scene.Trace.Ray( position + Vector3.Up * 40f, position + Vector3.Down * 80f ).WithoutTags( "player", "hostilebot", "animal", "trigger", "ragdoll" ).RunIn( Rooms.Scoped );
		return ground.Hit && !ground.StartedSolid ? ResourceNodes.Spawn( kind, ground.EndPosition, ground.Normal ) : null;
	}

	/// <summary>Creates a human NPC (<see cref="PluginBot"/>): name, body, kit, health, behavior. Call it in OnLoaded.</summary>
	protected void DefineBot( PluginBot bot ) => PluginBots.Define( bot );

	/// <summary>Spawns an NPC (<see cref="DefineBot"/>) on the ground, facing <paramref name="yaw"/>, with its kit only.
	/// It is not saved and disappears when the plugins restart. Null if the name is unknown.</summary>
	protected HostileBot SpawnBot( string name, Vector3 position, float yaw = 0f )
	{
		if ( Scene is null || !Networking.IsHost ) return null;
		var def = PluginBots.Find( name );
		if ( def is null ) { Log.Warning( $"[{Name}] no bot called '{name}'" ); return null; }
		using var scope = Scene.Push();
		var bot = HostileBot.Spawn( Scene, position, new HostileBot.Loadout( def.Name, "", "", 0f, Names: new[] { def.Name } ), yaw );
		if ( bot is null ) return null;
		bot.PluginName = def.Name;
		bot.SpawnedBy = Name;
		bot.Body = PluginBotRules.ParseBody( def.Base ) ?? BotBody.Survivor;
		bot.Behavior = PluginBotRules.ParseBehavior( def.Behavior ) ?? BotBehavior.Roam;
		bot.Invulnerable = def.Invulnerable;
		bot.HoldFire = def.HoldFire;
		bot.HuntsMobs = def.HuntsMobs;
		bot.UseLabel = string.IsNullOrWhiteSpace( def.UseLabel ) ? null : def.UseLabel;
		bot.HideName = def.HideName;
		bot.NoTorch = def.NoTorch;
		bot.Pose = def.Pose ?? "";
		var shown = string.IsNullOrWhiteSpace( def.Holds ) ? null : ItemVariants.Find( def.Holds ) ?? ItemDatabase.Find( def.Holds );
		bot.ShownItemId = shown?.ItemId ?? 0;
		bot.ShownVariantId = shown?.VariantId ?? 0;
		bot.MaxHealth = PluginBotRules.ClampHealth( def.Health );
		bot.Health = bot.MaxHealth;
		bot.Home = bot.WorldPosition;
		bot.HomeYaw = yaw;
		bot.FightRange = MathF.Max( 5f, def.Range );
		bot.Accuracy = def.Accuracy;
		bot.Team = def.Team ?? "";
		EquipBot( bot, def.Kit );   // without Spawn's bandage
		return bot;
	}

	/// <summary>Adds a kit to those the island's own bots are born with (rl_bots), for a custom gun to be met and taken. To call in OnLoaded.
	/// <paramref name="weapon"/>: an item or a custom item's id; <paramref name="armor"/>: "Cloth", "Leather", "Kevlar" or empty;
	/// <paramref name="weight"/>: its chance beside the game's kits (rl_bot_kit_*), lower with few players, like the good guns' there.</summary>
	protected void DefineBotKit( string name, string weapon, string armor = "", float weight = 5f )
	{
		if ( string.IsNullOrWhiteSpace( name ) || (ItemVariants.Find( weapon ) ?? ItemDatabase.Find( weapon ?? "" )) is not { IsFirearm: true } ) { Log.Warning( $"[{Name}] bot kit '{name}': no gun called '{weapon}'" ); return; }
		HostileBot.PluginKits[name] = new( name, armor ?? "", weapon, Math.Clamp( weight, 0f, 1000f ) );
		PluginHost.Hold( this, null, $"bot kit {name}", () => HostileBot.PluginKits.Remove( name ) );
	}

	/// <summary>Replaces all an NPC carries with this kit (item → number): it puts on the best armor and takes the best weapon.</summary>
	protected void EquipBot( HostileBot bot, Dictionary<string, int> kit )
	{
		if ( !bot.IsValid() || !Networking.IsHost ) return;
		bot.Inventory.Clear();
		foreach ( var (item, amount) in kit ?? new() )
		{
			if ( (ItemVariants.Find( item ) ?? ItemDatabase.Find( item )) is not { } it ) { Log.Warning( $"[{Name}] bot {bot.DisplayName}: no item called '{item}'" ); continue; }
			bot.Inventory.Give( it, amount, it.IsFirearm ? Math.Max( 1, it.ClipSize ) : 0 );   // a gun's data is its loaded clip
		}
		bot.RefreshEquipment();
	}

	/// <summary>The image of a weapon or a tool seen from the side, whole, barrel to the right (<paramref name="white"/>: white silhouette,
	/// for a kill feed), for the Icon of a notice, a HUD block or the map. Another item: its inventory icon. "" if the item does not exist.</summary>
	protected static string ItemImage( string item, bool white = false )
	{
		var def = string.IsNullOrWhiteSpace( item ) ? null : ItemVariants.Find( item ) ?? ItemDatabase.Find( item );
		return def?.SideImage( white ) ?? def?.IconPath ?? "";
	}

	/// <summary>The places of the map: "Big Rad Town", "Factory Radtown", "Small Rad Town", "Tanks", "Hangar".</summary>
	protected List<string> PlaceNames => MapPlaces.All.Select( p => p.Name ).ToList();

	/// <summary>A place of the map by its name or its start ("factory", "big rad town", "hangar"): the middle of its buildings, on the ground; null if none.</summary>
	protected Vector3? FindPlace( string name )
	{
		var wanted = (name ?? "").Trim();
		if ( Scene is null || wanted == "" ) return null;
		foreach ( var p in MapPlaces.All )
			if ( p.Name.StartsWith( wanted, StringComparison.OrdinalIgnoreCase ) )
				return OpenGround.Land( Scene, p.MidX, p.MidY );
		return null;
	}

	/// <summary>A random spot where a player can stand, <paramref name="meters"/> meters at most from <paramref name="center"/>:
	/// open-air ground of the island, almost flat, out of the water, nothing in the body. Null if nothing was found.</summary>
	protected Vector3? FreeSpot( Vector3 center, float meters ) => Scene is null ? null : OpenGround.Find( Scene, center, meters, Rooms.Scoped );

	/// <summary>Removes an NPC, without bag nor corpse.</summary>
	protected void RemoveBot( HostileBot bot )
	{
		if ( bot.IsValid() && Networking.IsHost ) bot.GameObject.Destroy();
	}

	/// <summary>Puts an NPC at the wheel of a car that has no driver; a null car takes it out. It drives to <c>car.DriveTo( point,
	/// next, pace )</c> and stops with <c>car.StopDriving()</c>. It burns no fuel. Remove the NPC at the same time as its car.</summary>
	protected void DriveBot( HostileBot bot, Vehicle car )
	{
		if ( !Networking.IsHost || !bot.IsValid() || (car.IsValid() && car.HasDriver) ) return;
		if ( bot.Car.IsValid() ) bot.Car.Pilot = null;
		bot.Car = car.IsValid() ? car : null;
		if ( !car.IsValid() ) return;
		car.Pilot = bot;
		car.Lights = true;
	}

	/// <summary>Puts a player at the wheel of a car, wherever they are in its room: stopped, nobody at the wheel, CanEnterVehicle respected. Works at
	/// once on a car that has just been spawned. False: not possible now (moving, on its side): try again.</summary>
	protected bool SeatPlayer( RustPlayer player, Vehicle car )
	{
		if ( !Networking.IsHost || !player.IsValid() || !car.IsValid() || car.HasDriver || car.Tipped || !VehicleBoarding.CanBoard( car.SpeedKmh ) ) return false;
		car.Board( player, 0, placed: true );
		return player.DrivingVehicle == car;
	}

	/// <summary>Creates a car from a car of the game (<see cref="PluginVehicle"/>): model, tint, health, speed,
	/// mass, steering, sound. Call it in OnLoaded.</summary>
	protected void DefineVehicle( PluginVehicle vehicle ) => PluginVehicles.Define( this, vehicle );

	/// <summary>Spawns a car (<see cref="DefineVehicle"/>, or "Catamount"), facing <paramref name="yaw"/>.
	/// It stays when the plugins restart and is saved with the world, even if the plugin disappears. Null if the
	/// name is unknown. Its tank, if it has one, gets <paramref name="fuel"/> (-1: full).</summary>
	protected Vehicle SpawnVehicle( string name, Vector3 position, float yaw = 0f, int fuel = -1 )
	{
		if ( Scene is null || !Networking.IsHost ) return null;
		var def = VehicleCatalog.Get( name );
		if ( def is null ) { Log.Warning( $"[{Name}] no vehicle called '{name}'" ); return null; }
		var car = Vehicle.Spawn( Scene, def, position, Rotation.FromYaw( yaw ) );
		car?.AddFuel( fuel < 0 ? car.FuelCapacity : fuel );   // full by default, or a car made from the Catamount would not move
		return car;
	}

	/// <summary>Keeps vehicles in the world like the game's cars (<see cref="PluginWorldVehicle"/>: how many, by the
	/// road or on open ground, respawn, starting health and fuel). Replaces the entry of the same vehicle;
	/// <c>Count = 0</c> removes it. Vanilla mode does not block them: up to you with <see cref="IsVanilla"/>. Vehicles
	/// already there stay when the plugin stops. Call it in OnLoaded, after <see cref="DefineVehicle"/>.</summary>
	protected void WorldVehicles( PluginWorldVehicle spawn ) => PluginVehicles.SetWorld( this, spawn );

	/// <summary>The server is in Vanilla mode (otherwise Enhanced or Modded).</summary>
	protected bool IsVanilla => ServerConfig.Vanilla;

	/// <summary>The cars of the world, the game's and the plugins'.</summary>
	protected IEnumerable<Vehicle> Vehicles => Scene?.GetAllComponents<Vehicle>() ?? Enumerable.Empty<Vehicle>();

	/// <summary>Removes a car (its driver gets out first), without a wreck.</summary>
	protected void RemoveVehicle( Vehicle vehicle )
	{
		if ( !vehicle.IsValid() || !Networking.IsHost ) return;
		vehicle.EjectAll();
		vehicle.GameObject.Destroy();
	}

	/// <summary>Is this item (a hook's: OnItemAdded, OnItemUsed, CanCraft...) the custom item <paramref name="id"/>?</summary>
	protected bool IsItem( ItemDefinition item, string id ) => item is { VariantId: not 0 } && item.VariantId == ItemVariants.IdOf( id );
	/// <summary>Is this stack the custom item <paramref name="id"/>?</summary>
	protected bool IsItem( ItemStack stack, string id ) => stack.Variant != 0 && stack.Variant == ItemVariants.IdOf( id );
	/// <summary>Gives a kit of the admin menu: starter, kevlar, builder, raider, mining, research, medical, resources. Nothing is given to a player in
	/// another plugin's mini-game: ask <see cref="Playing"/> before counting it as delivered.</summary>
	protected void GiveKit( RustPlayer player, string kit )
	{
		if ( player.IsValid() && !Elsewhere( player ) ) AdminKits.GiveKit( player.Inventory, kit );
	}
	/// <summary>Copy of the inventory (slots that are not empty), serializable: it can go in <see cref="SaveData{T}"/> to survive
	/// a restart. Give it back with <see cref="RestoreInventory"/>.</summary>
	protected List<WorldSave.SlotData> SaveInventory( RustPlayer player ) => player.Inventory is { } inv
		? Enumerable.Range( 0, inv.Slots.Count ).Where( i => !inv.Get( i ).IsEmpty ).Select( i => WorldSave.SlotData.Of( i, inv.Get( i ) ) ).ToList()
		: new();
	/// <summary>Empties a player's inventory by SteamID, connected or not (save and sleeping body); crafts in
	/// progress are lost. False if this SteamID never played on this world.</summary>
	protected bool ClearInventory( string steamId ) => Scene?.GetAllComponents<WorldSave>().FirstOrDefault()?.ClearInventory( steamId ) ?? false;
	/// <summary>Puts a player back to the blueprints known by default, connected or not. False if this SteamID never played on this world.</summary>
	protected bool ResetBlueprints( string steamId ) => Scene?.GetAllComponents<WorldSave>().FirstOrDefault()?.ResetBlueprints( steamId ) ?? false;
	/// <summary>Empties the inventory then puts the copy back. Not for a dead player: their bag drops after <see cref="OnPlayerDeath"/> and they respawn with the
	/// starting kit. Wait for <see cref="OnPlayerRespawned"/> (or <see cref="OnPlayerDisconnected"/>). Nothing changes for a player in another plugin's
	/// mini-game: ask <see cref="Playing"/> first, and keep the copy until they are out.</summary>
	protected void RestoreInventory( RustPlayer player, List<WorldSave.SlotData> slots )
	{
		var inv = player.Inventory;
		if ( !inv.IsValid() || slots is null || Elsewhere( player ) ) return;
		inv.Clear();
		foreach ( var s in slots.Where( s => s.Slot >= 0 && s.Slot < inv.SlotCount ) ) inv.SetSlot( s.Slot, s.ToStack() );
	}
	/// <summary>Respawns a dead player right away (like the Respawn button, without a sleeping bag). Called in
	/// <see cref="OnPlayerDeath"/>: right after their bag drops, without death screen nor corpse.</summary>
	protected void Respawn( RustPlayer player )
	{
		if ( player.IsValid() && player.IsDead ) player.RespawnNow();
	}

	/// <summary>The plugin's data, read from <c>plugins/data/Name.json</c> (a new object if the file is missing).</summary>
	protected T LoadData<T>() where T : new()
	{
		var data = PluginHost.ReadJson<T>( DataPath ) ?? new T();
		_dataRead = true;
		return data;
	}
	protected void SaveData<T>( T data )
	{
		// OnLoaded stopped on an error before it read the file: what the plugin holds is empty, and would replace everybody's data
		if ( LoadFailed && !_dataRead && FileSystem.Data.FileExists( DataPath ) )
		{
			if ( !_saveRefused ) Log.Warning( $"[{Name}] {DataPath} is not saved: OnLoaded failed before reading it. Fix the plugin, its data is kept" );
			_saveRefused = true;
			return;
		}
		PluginHost.WriteJson( DataPath, data );
	}
	string DataPath => $"{PluginHost.Folder}/data/{Name}.json";
	/// <summary>Host: OnLoaded threw.</summary>
	internal bool LoadFailed;
	bool _dataRead, _saveRefused;
	/// <summary>Names of the <see cref="DataFiles"/> this plugin has read or written since it started.</summary>
	readonly HashSet<string> _filesKnown = new( StringComparer.OrdinalIgnoreCase );
	/// <summary>Files of this plugin, one per thing that a server owner can copy or drop in (<c>plugins/data/Name/*.json</c>): their names, without .json.</summary>
	protected List<string> DataFiles() => PluginHost.DataFiles( Name );
	/// <summary>One of them; null: no such file, or unreadable (the console says why).</summary>
	protected T LoadDataFile<T>( string file )
	{
		if ( PluginHost.DataFile( Name, file ) is not { } path ) return default;
		var data = PluginHost.ReadJson<T>( path );
		_filesKnown.Add( file );
		return data;
	}
	/// <summary><c>false</c>: not a file name (letters, digits, spaces and . , ' _ - only, 64 at most), or OnLoaded failed before reading this file, which is kept.</summary>
	protected bool SaveDataFile<T>( string file, T data )
	{
		if ( PluginHost.DataFile( Name, file ) is not { } path ) return false;
		// as in SaveData: what the plugin holds may be empty
		if ( LoadFailed && !_filesKnown.Contains( file ) && FileSystem.Data.FileExists( path ) )
		{
			if ( !_saveRefused ) Log.Warning( $"[{Name}] {path} is not saved: OnLoaded failed before reading it. Fix the plugin, its data is kept" );
			_saveRefused = true;
			return false;
		}
		PluginHost.WriteJson( path, data );
		_filesKnown.Add( file );
		return true;
	}
	protected void DeleteDataFile( string file )
	{
		if ( PluginHost.DataFile( Name, file ) is not { } path ) return;
		// with the whole copy that WriteJson leaves beside it (WorldSave.WriteWorld)
		foreach ( var f in new[] { path, path + ".new" } ) if ( FileSystem.Data.FileExists( f ) ) FileSystem.Data.DeleteFile( f );
	}
	/// <summary>The plugin's settings in <c>plugins/config/Name.json</c>: written with the default values if missing, for
	/// the server owner to edit. Unreadable (one comma too many): the default values for this time, the server owner's file
	/// is not rewritten.</summary>
	protected T LoadConfig<T>() where T : new()
	{
		var path = $"{PluginHost.Folder}/config/{Name}.json";
		if ( !WorldSave.ReadCopy( path, out T config ) )
		{
			Log.Warning( $"[Plugins] {Name}: {path} unreadable, default settings until it is fixed (the file is not overwritten)" );
			return new T();
		}
		if ( config is not null ) return config;
		var fresh = new T();
		PluginHost.WriteJson( path, fresh );
		return fresh;
	}
	/// <summary>Writes the world in 2 s instead of at the next autosave (up to 60 s), on the host: after items moved between a
	/// player's inventory (held by the world save) and the plugin's file, a crash in between would copy or lose them. At most one
	/// such save every 10 s: Backpack asks at every drag.</summary>
	protected void SaveWorldSoon()
	{
		if ( Scene?.GetAllComponents<WorldSave>().FirstOrDefault() is { IsLoaded: true } save ) save.SaveSoon( 10f );
	}
	/// <summary>Rewrites the settings (an admin changes them in game). Writing the file does not restart the plugins.</summary>
	protected void SaveConfig<T>( T config ) => PluginHost.WriteJson( $"{PluginHost.Folder}/config/{Name}.json", config );
}

/// <summary>What a player aims at (<see cref="RustPlugin.Aim"/>).</summary>
public sealed class PluginAim
{
	public GameObject Target { get; init; }
	/// <summary>player, bot, animal, vehicle, object (placed), building (building piece) or world (ground, rock, tree, prop).</summary>
	public string Kind { get; init; }
	/// <summary>The point hit, and the way its surface faces.</summary>
	public Vector3 Point { get; init; }
	public Vector3 Normal { get; init; }
	public float Meters { get; init; }
}

/// <summary>Where a building piece would go (<see cref="RustPlugin.AimBuilding"/>).</summary>
public sealed class PluginPlacement
{
	/// <summary>The game itself would let the player build here.</summary>
	public bool Valid { get; init; }
	/// <summary>Only a support is missing (pillars, a foundation) or the material differs: <see cref="RustPlugin.PlaceBuilding"/> would place it.</summary>
	public bool NeedsSupport { get; init; }
	/// <summary>Why not, in English, as shown to the player: for a message, not to compare. "" when <see cref="Valid"/>.</summary>
	public string Reason { get; init; }
	public Vector3 Position { get; init; }
	public float Yaw { get; init; }
	/// <summary>The building it would join, null for a new one.</summary>
	public GameObject Building { get; init; }
}

/// <summary>A chat command typed by a player: <c>/arena join</c> gives Name "arena", Args ["join"].</summary>
public sealed class ChatCommand
{
	public RustPlayer Player { get; init; }
	public string Name { get; init; }
	public string[] Args { get; init; }
	/// <summary>The word <paramref name="index"/>, or "" if missing (in lower case).</summary>
	public string Arg( int index ) => index >= 0 && index < Args.Length ? Args[index].ToLowerInvariant() : "";
}

/// <summary>An item of a loot (<see cref="RustPlugin.OnLootSpawned"/>): its name (the admin menu's, or the id of a custom
/// item) and its amount.</summary>
public sealed class LootDrop
{
	public string Item { get; set; }
	public int Amount { get; set; } = 1;
}

/// <summary>Someone who asks to join (<see cref="RustPlugin.CanConnect"/>).</summary>
public sealed class PluginConnection
{
	public string SteamId { get; init; }
	public string Name { get; init; }
	/// <summary>Admin of the server (admin claim of users.json, or named in Admin > Players).</summary>
	public bool IsAdmin { get; init; }
}
