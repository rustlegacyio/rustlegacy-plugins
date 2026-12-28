// NoPillars. Needs Rust Legacy 3.2 (AimBuilding, PlaceBuilding).
using System;
using System.Collections.Generic;
using RustLegacy;
using Sandbox;

public class NoPillars : RustPlugin
{
	public override string Description => "Place walls and ceilings without pillars: hold one, aim and press Z.";

	public override void OnLoaded()
	{
		AddTranslations( "pt", new Dictionary<string, string>
		{
			[Description] = "Coloque paredes e tetos sem pilares: segure um, mire e aperte Z.",
			["Place without pillars"] = "Colocar sem pilares",
			["Hold a wall, a doorway, a window or a ceiling."] = "Segure uma parede, uma porta, uma janela ou um teto.",
			["A wall needs a floor beside it, a ceiling needs a wall under its edge."] = "Uma parede precisa de um piso ao lado, um teto precisa de uma parede sob a borda.",
			["This building is not yours."] = "Esta construção não é sua.",
			["Different material from the building"] = "Material diferente da construção"
		} );
		AddCommand( "nopillars", Place, "Place without pillars" );
		foreach ( var player in Players ) OnPlayerConnected( player );
	}

	public override void OnPlayerConnected( RustPlayer player ) =>
		SetKey( player, "place", T( player, "Place without pillars" ), "Z", "/nopillars" );

	public override void OnUnloaded()
	{
		foreach ( var player in Players ) RemoveKey( player, "place" );
	}

	public override string OnPluginCall( string method, string[] args ) => method == "wall-support" ? "1" : null;

	void Place( ChatCommand command )
	{
		var player = command.Player;
		if ( player == null || player.IsDead || player.Seated || player.Inventory == null || Playing( player ) != "" ) return;
		var item = player.Inventory.ActiveStack.Definition;
		if ( item == null || (item.StructureType != StructureType.Ceiling && !IsWall( item.StructureType )) )
		{
			Notify( player, T( player, "Hold a wall, a doorway, a window or a ceiling." ) );
			return;
		}
		var aim = AimBuilding( player, item.Title );
		if ( aim == null ) return;
		var refusal = aim.Valid ? null : aim.NeedsSupport ? Refusal( player, item, aim ) : aim.Reason;
		if ( refusal != null )
		{
			Notify( player, T( player, refusal ) );
			return;
		}
		if ( !player.Inventory.TakeFromSlot( player.Inventory.ActiveSlotIndex, 1 ) ) return;
		if ( PlaceBuilding( player, item.Title, aim.Position, aim.Yaw, aim.Building ) == null ) Give( player, item.Title, 1 );
	}

	string Refusal( RustPlayer player, ItemDefinition item, PluginPlacement aim )
	{
		var master = aim.Building.Components.Get<StructureMaster>();
		if ( !MayUseBuilding( player, OwnerOf( aim.Building ) ) ) return "This building is not yours.";
		// NeedsSupport also covers a piece of another material, which this plugin does not offer
		if ( master.HasMaterial && master.Material != item.StructureMaterial ) return "Different material from the building";
		return Supported( master, item, aim.Position ) ? null : "A wall needs a floor beside it, a ceiling needs a wall under its edge.";
	}

	bool MayUseBuilding( RustPlayer player, string owner ) => owner == player.SteamId
		|| (!string.IsNullOrEmpty( owner ) && ServerConfig.TeamsOn && TeamOf( owner ).Contains( player.SteamId ));

	bool Supported( StructureMaster master, ItemDefinition item, Vector3 position )
	{
		var local = master.WorldToLocal( position );
		int x = (int)MathF.Round( local.x / BuildGrid.Half );
		int y = (int)MathF.Round( local.y / BuildGrid.Half );
		int level = (int)MathF.Round( local.z / BuildGrid.Level );
		if ( level < 1 ) return false;
		if ( item.StructureType == StructureType.Ceiling )
			return IsWall( master.Get( x - 1, level, y )?.Type ) || IsWall( master.Get( x + 1, level, y )?.Type )
				|| IsWall( master.Get( x, level, y - 1 )?.Type ) || IsWall( master.Get( x, level, y + 1 )?.Type );
		int dx = x % 2 != 0 ? 1 : 0;
		int dy = y % 2 != 0 ? 1 : 0;
		return IsFloor( master.Get( x - dx, level - 1, y - dy )?.Type ) || IsFloor( master.Get( x + dx, level - 1, y + dy )?.Type );
	}

	bool IsWall( StructureType? type ) => type == StructureType.Wall || type == StructureType.Doorway || type == StructureType.WindowWall;
	bool IsFloor( StructureType? type ) => type == StructureType.Foundation || type == StructureType.Ceiling;
}
