namespace RustLegacy;

/// <summary>Hooks that follow what the game did, or is about to do, step by step: shots, damage, teleports, looks, placements, items moved and made.</summary>
public sealed partial class PluginHost
{
	static int _shots;

	/// <summary>Host: a shot was just accepted. Numbered whether a plugin listens or not.</summary>
	internal static PlayerShot Shot( RustPlayer player, ItemDefinition weapon, Vector3 origin, Vector3 direction )
	{
		var shot = new PlayerShot { Id = ++_shots, Weapon = weapon, Origin = origin, Direction = direction.Normal, Time = Time.Now };
		Each( "OnShot", Rooms.Of( player.GameObject ) ?? 0, p => p.OnShot( player, shot ) );
		return shot;
	}

	/// <summary>Host: one of its bullets, pellets, its arrow or its rocket landed on this, before any damage.</summary>
	internal static void ShotHit( RustPlayer player, PlayerShot shot, GameObject target, Vector3 point, string bone )
	{
		if ( shot.Id != 0 ) Each( "OnShotHit", Rooms.Of( player.GameObject ) ?? 0, p => { if ( target.IsValid() ) p.OnShotHit( player, shot, target, point, bone ); } );
	}

	internal static void Damaged( RustPlayer victim, DamageInfo info, float lost, bool lethal ) =>
		Each( "OnDamaged", Rooms.Of( victim.GameObject ) ?? 0, p => p.OnDamaged( victim, info, lost, lethal ) );
	internal static void BotDamaged( HostileBot bot, DamageInfo info, float lost, bool lethal ) =>
		Each( "OnBotDamaged", Rooms.Of( bot.GameObject ) ?? 0, p => p.OnBotDamaged( bot, info, lost, lethal ) );

	static bool _tellingTeleport;

	/// <summary>Host: the server is about to send this player there. One that a plugin asks for meanwhile is not told, or two plugins could go on for ever.</summary>
	internal static void Teleporting( RustPlayer player, Vector3 from, Vector3 to )
	{
		if ( _tellingTeleport ) return;
		_tellingTeleport = true;
		try { Each( "OnTeleport", Rooms.Of( player.GameObject ) ?? 0, p => p.OnTeleport( player, from, to ) ); }
		finally { _tellingTeleport = false; }
	}

	internal static bool CanThrow( RustPlayer player, ItemDefinition item, Vector3 origin, Vector3 direction ) =>
		FirstOrNull( "CanThrow", Rooms.Of( player.GameObject ) ?? 0, p => p.CanThrow( player, item, origin, direction ) ) ?? true;

	/// <summary>Host: the last word before the item leaves the inventory, once <see cref="CanBuild"/> said yes.</summary>
	internal static bool CanPlace( RustPlayer player, BuildSpot spot ) =>
		FirstOrNull( "CanPlace", Rooms.Of( player.GameObject ) ?? 0, p => p.CanPlace( player, spot ) ) ?? true;

	internal static void LootOpened( RustPlayer player, GameObject container ) => Each( "OnLootOpened", Rooms.Of( player.GameObject ) ?? 0, p => p.OnLootOpened( player, container ) );
	internal static void LootClosed( RustPlayer player, GameObject container ) => Each( "OnLootClosed", Rooms.Of( player.GameObject ) ?? 0, p => p.OnLootClosed( player, container ) );

	/// <summary>A plugin runs: worth writing down what moves (<see cref="ItemContainer.Watch"/>).</summary>
	internal static bool Any => _running.Count > 0;

	/// <summary>Host: what a player's request really moved, once it is over.</summary>
	internal static void ItemsMoved( RustPlayer player, List<ItemMove> moves )
	{
		if ( moves is null || !player.IsValid() ) return;
		foreach ( var m in moves )
			if ( m.Stack.Amount > 0 && m.From.IsValid() && m.To.IsValid() )
				Each( "OnItemMoved", Rooms.Of( player.GameObject ) ?? 0, p => p.OnItemMoved( player, m.From, m.To, m.Stack ) );
	}

	/// <summary>Host: the game made <paramref name="stack"/> and <paramref name="left"/> of it found no room. Returns what the game still has to deal with: 0
	/// once a plugin took charge of it.</summary>
	internal static int Made( string how, ItemStack stack, int left, ItemContainer into, GameObject source, RustPlayer player )
	{
		if ( _running.Count == 0 || stack.IsEmpty ) return left;
		var output = new ItemOutput { How = how, Stack = stack, Stored = stack.Amount - left, Into = into, Source = source, Player = player };
		Each( "OnItemsMade", Rooms.Of( source.IsValid() ? source : into?.GameObject ) ?? 0, p =>
		{
			if ( p.OnItemsMade( output ) && output.Left > 0 ) output.Handled = true;
		} );
		return output.Handled ? 0 : left;
	}

	/// <summary>Host: what a repair of <paramref name="amount"/> units costs, by the plugins; null: the game's price, one of <paramref name="item"/> each.</summary>
	internal static int? RepairCost( RustPlayer player, GameObject placed, ItemDefinition item, int amount ) => !player.IsValid() || !placed.IsValid() ? null
		: FirstOrNull( "RepairCost", Rooms.Of( player.GameObject ) ?? 0, p => p.RepairCost( player, placed, item, amount ) ) is { } cost ? Math.Max( 0, cost ) : null;

	/// <summary>A running plugin adds containers to the crafts (<see cref="RustPlugin.CraftFrom"/>).</summary>
	internal static bool AddsCraftStock => _running.Values.Any( p => p is { AddsCraftStock: true } );

	/// <summary>Host: the containers this player crafts from besides their inventory: each once, whole, unlocked, in their room, nobody's pockets.</summary>
	internal static List<ItemContainer> CraftStock( RustPlayer player )
	{
		var stock = new List<ItemContainer>();
		if ( !player.IsValid() ) return stock;
		foreach ( var plugin in Hearing( Rooms.Of( player.GameObject ) ?? 0 ) )
		{
			if ( !plugin.AddsCraftStock ) continue;
			Call( plugin, "CraftFrom", p =>
			{
				foreach ( var c in p.CraftFrom( player ) ?? new() )
					if ( c.IsValid() && !c.GameObject.IsDestroyed && c is not PlayerInventory && !c.Sealed && !stock.Contains( c ) && !Rooms.Apart( player.GameObject, c.GameObject ) ) stock.Add( c );
			} );
		}
		return stock;
	}

	/// <summary>Host, once a frame: the looks received, to the plugins that asked for this player's (<see cref="RustPlugin.WatchLook"/>).</summary>
	void TellLooks()
	{
		foreach ( var player in Scene.GetAllComponents<RustPlayer>().Where( p => p.LookWatched ).ToList() )
			if ( player.IsValid() ) player.TellLooks( ( name, look ) => Owner( name, "OnPlayerLook", p => p.OnPlayerLook( player, look ) ) );
	}
}
