// LootAround. Runs on the server only: a button in the inventory opens a window with the dropped items around the player.
using System;
using System.Collections.Generic;
using System.Linq;
using RustLegacy;
using Sandbox;

public class LootAroundConfig
{
	public float RadiusMeters { get; set; } = 3f;
}

public class LootAround : RustPlugin
{
	// Native dropped-item bounds extend less than this from the bag origin.
	const float DropBoundsPadding = 32f;
	readonly HashSet<LootSack> _drops = new HashSet<LootSack>();
	readonly Dictionary<string, Dictionary<int, Selection>> _shown = new Dictionary<string, Dictionary<int, Selection>>();
	float _range;
	int _nextToken;

	class Selection
	{
		public Guid Bag;
		public int Slot;
		public ItemStack Item;
		public int Amount;
	}

	public override string Description => "Pick up nearby dropped items from the inventory.";

	public override void OnLoaded()
	{
		var config = LoadConfig<LootAroundConfig>() ?? new LootAroundConfig();
		_range = Math.Clamp( config.RadiusMeters, 1f, 5f ) * 39.3701f;
		AddTranslations( "pt", new Dictionary<string, string>
		{
			[Description] = "Recolha itens caídos por perto pelo inventário.",
			["Nearby items"] = "Itens por perto",
			["Nothing dropped around you."] = "Nada caído perto de você.",
			["Take"] = "Pegar",
			["Inventory full"] = "Inventário cheio"
		} );
		AddCommand( "lootaround", Run, Description );
		if ( Game.ActiveScene != null )
			foreach ( var bag in Game.ActiveScene.GetAllComponents<LootSack>() ) OnLootBagSpawned( bag );
		foreach ( var player in Players ) OnPlayerConnected( player );
		Every( 5f, () => _drops.RemoveWhere( bag => !bag.IsValid() ) );
	}

	public override void OnPlayerConnected( RustPlayer player ) =>
		SetButton( player, "nearby", T( player, "Nearby items" ), "/lootaround" );

	public override void OnUnloaded()
	{
		foreach ( var player in Players ) RemoveButton( player, "nearby" );
	}

	public override void OnPlayerDisconnected( RustPlayer player ) => _shown.Remove( player.SteamId );

	public override void OnLootBagSpawned( LootSack bag )
	{
		if ( bag.IsDropBag ) _drops.Add( bag );
	}

	bool CanCollect( RustPlayer player ) => player != null && player.IsValid() && !player.IsDead
		&& player.Inventory != null && Playing( player ) == "" && BodyOf( player ) == "";

	void Run( ChatCommand command )
	{
		var player = command.Player;
		if ( !CanCollect( player ) || player.Seated ) return;
		if ( int.TryParse( command.Arg( 0 ), out int token ) ) Take( player, token );
		Show( player );
	}

	void Show( RustPlayer player )
	{
		var eye = player.Controller.EyePosition;
		var selections = new List<Selection>();
		var stacks = new Dictionary<ItemStack, Selection>();
		foreach ( var bag in NearbyBags( player, eye ) )
		{
			var source = ReachableContents( player, bag, eye );
			if ( source == null ) continue;
			for ( int slot = 0; slot < source.SlotCount; slot++ )
			{
				var stack = source.Get( slot );
				if ( stack.IsEmpty || stack.Definition == null ) continue;
				// stackable items of several bags are one line; a gun or an armor piece keeps its own
				var item = stack.WithAmount( 1 );
				bool stackable = player.Inventory.StackLimit( stack.Definition ) > 1;
				if ( !stackable || !stacks.TryGetValue( item, out var selection ) )
				{
					selection = new Selection { Bag = stackable ? Guid.Empty : bag.GameObject.Id, Slot = slot, Item = item };
					selections.Add( selection );
					if ( stackable ) stacks[item] = selection;
				}
				selection.Amount += stack.Amount;
			}
		}

		var menu = new PluginMenu { Title = T( player, "Nearby items" ), Icon = "backpack", KeepOpen = true };
		if ( selections.Count == 0 ) menu.Text = T( player, "Nothing dropped around you." );
		var shown = _shown[player.SteamId] = new Dictionary<int, Selection>();
		foreach ( var selection in selections )
		{
			shown[++_nextToken] = selection;
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = selection.Item.Definition.DisplayTitle,
				Item = selection.Item.Definition.Title,
				Note = selection.Amount > 1 ? $"x{selection.Amount}" : "",
				Tooltip = T( player, "Take" ),
				Command = $"/lootaround {_nextToken}"
			} );
		}
		ShowMenu( player, menu );
	}

	void Take( RustPlayer player, int token )
	{
		if ( !_shown.TryGetValue( player.SteamId, out var shown ) || !shown.Remove( token, out var wanted ) ) return;
		bool found = false;
		bool collected = false;
		var eye = player.Controller.EyePosition;
		foreach ( var bag in NearbyBags( player, eye ).ToArray() )
		{
			if ( wanted.Bag != Guid.Empty && wanted.Bag != bag.GameObject.Id ) continue;
			var source = ReachableContents( player, bag, eye );
			if ( source == null ) continue;
			// as the game's own pickup: what a cheater owes back follows the items
			var owed = CheatRefunds.Look( source );
			int taken = 0;
			for ( int slot = 0; source.IsValid() && slot < source.SlotCount; slot++ )
			{
				if ( wanted.Bag != Guid.Empty && wanted.Slot != slot ) continue;
				var stack = source.Get( slot );
				if ( stack.IsEmpty || stack.Definition == null || !stack.WithAmount( 1 ).Equals( wanted.Item ) ) continue;
				found = true;
				ItemContainer.Transfer( source, slot, player.Inventory, -1, stack.Amount );
				taken += stack.Amount - (source.IsValid() ? source.Get( slot ).Amount : 0);
			}
			if ( taken == 0 ) continue;
			collected = true;
			// who took whose bag, as the game writes it
			if ( bag.ThrownBy is { Length: > 0 } thrower && thrower != player.SteamId )
				ActivityLog.Write( "PICKUP", player, $"Bag of {thrower}: {taken} {wanted.Item.Definition.Title}" );
			CheatRefunds.Moved( player, source, owed );
		}
		if ( found && !collected ) Notify( player, new PluginNotice { Text = T( player, "Inventory full" ), Seconds = 1.5f } );
	}

	IEnumerable<LootSack> NearbyBags( RustPlayer player, Vector3 eye ) => _drops
		.Where( bag => InRange( player, bag, eye, out _ ) )
		.OrderBy( bag => (bag.WorldPosition - eye).LengthSquared );

	bool InRange( RustPlayer player, LootSack bag, Vector3 eye, out Vector3 center )
	{
		center = default;
		if ( !bag.IsValid() || bag.Scene != player.Scene ) return false;
		float broadRange = _range + DropBoundsPadding;
		if ( (bag.WorldPosition - eye).LengthSquared > broadRange * broadRange ) return false;
		var bounds = bag.GameObject.GetBounds();
		center = bounds.Center;
		return (bounds.ClosestPoint( eye ) - eye).LengthSquared <= _range * _range;
	}

	ItemContainer ReachableContents( RustPlayer player, LootSack bag, Vector3 eye )
	{
		if ( !InRange( player, bag, eye, out var point ) ) return null;
		var target = bag.GameObject;
		var contents = target.Components.Get<ItemContainer>();
		if ( contents == null || contents.IsEmpty || Rooms.Apart( player.GameObject, target ) ) return null;
		var hit = player.Scene.Trace.Ray( eye, point ).IgnoreGameObjectHierarchy( player.GameObject )
			.IgnoreGameObjectHierarchy( target ).WithoutTags( "dropbag" ).Run();
		return hit.Hit || hit.StartedSolid || !PluginHost.CanLoot( player, target ) ? null : contents;
	}
}
