// Remover: take down a piece of your own building or an object you placed, and get it back, after Legacy's RemoverTool.
// Look at it and type /remove (or press Server plugin key 3). Not while your base is raided: removing is refused for
// 5 minutes after an explosion hit one of your buildings, so a door cannot be pulled out mid raid.
// A foundation or a wall takes down what rests on it, and only the piece removed is given back.
// Admins remove anything, and /owner tells whose a piece or object is (after Legacy's Prod).
// Install: copy this file into the server's data folder, plugins/Remover.cs. Settings: plugins/config/Remover.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class RemoverConfig
{
	/// <summary>The removed piece or object goes back into the player's inventory.</summary>
	public bool Refund { get; set; } = true;
	/// <summary>Minutes without removing after an explosion hit one of the player's buildings.</summary>
	public float RaidLockMinutes { get; set; } = 5f;
	/// <summary>Reach of /remove, in meters (/owner, for admins, always reaches 30 m).</summary>
	public float Reach { get; set; } = 5f;
}

public class Remover : RustPlugin
{
	RemoverConfig _config;
	/// <summary>SteamID → RealTime of the last explosion on one of their buildings.</summary>
	readonly Dictionary<string, float> _lastHit = new Dictionary<string, float>();

	public override void OnLoaded()
	{
		_config = LoadConfig<RemoverConfig>();
		AddCommand( "remove", OnRemove, /*lang*/ "Remove the piece or object you look at (yours)" );
		AddCommand( "owner", OnOwner, /*lang*/ "See who owns the piece or object you look at", true );
		foreach ( var p in Players ) OnPlayerConnected( p );
	}

	public override void OnPlayerConnected( RustPlayer player ) => SetButton( player, "remove", /*lang*/ "Remove", "/remove", 3 );

	public override bool? CanDamageBuilding( GameObject target, RustLegacy.DamageInfo info )
	{
		// explosions only: a rock on a wall does nothing, and would let anyone block its owner's /remove
		if ( info.Type == RustLegacy.DamageType.Explosion && OwnerOf( target ) != "" && IsBase( target ) ) After( 0f, () => Hit( target ) );
		return null;   // only watching: the game's rules decide the damage
	}

	public override void OnBuildingDestroyed( GameObject target, RustPlayer attacker, RustLegacy.DamageInfo info )
	{
		if ( info.Type == RustLegacy.DamageType.Explosion && OwnerOf( target ) != "" && IsBase( target ) ) _lastHit[OwnerOf( target )] = RealTime.Now;
	}

	/// <summary>Another plugin may have refused the damage (a safe zone): only what was really hurt counts.</summary>
	void Hit( GameObject target )
	{
		if ( !target.IsValid() ) return;
		var piece = target.Components.Get<RustLegacy.StructurePiece>();
		var hurtAt = piece != null ? piece.HurtAt : target.Components.Get<RustLegacy.DeployableObject>().HurtAt;
		if ( DateTime.UtcNow.Ticks / 10_000_000 - 62135596800 - hurtAt <= 2 ) _lastHit[OwnerOf( target )] = RealTime.Now;
	}

	/// <summary>A piece, what stands on one, a box or a shelter and its door; a campfire alone in the wild is no base (as in RaidBlock.cs).</summary>
	bool IsBase( GameObject target )
	{
		var placed = target.Components.Get<RustLegacy.DeployableObject>();
		if ( placed == null || placed.Type == RustLegacy.DeployableType.Storage || placed.IsShelter || placed.Carrier() != null ) return true;
		var frame = placed.Socket != null && placed.Socket.IsValid() ? placed.Socket.Components.Get<RustLegacy.DeployableObject>() : null;
		return frame != null && frame.IsShelter;
	}

	/// <summary>Seconds since an explosion hurt the building this belongs to: _lastHit only knows who owns what was hit, not who lives with them.</summary>
	static float SinceRaid( GameObject target )
	{
		var placed = target.Components.Get<RustLegacy.DeployableObject>();
		var piece = target.Components.Get<RustLegacy.StructurePiece>();
		var building = placed != null ? placed.Carrier() : piece != null ? piece.Master : null;
		return building == null ? float.MaxValue : DateTime.UtcNow.Ticks / 10_000_000 - 62135596800 - building.RaidedAt;
	}

	void OnRemove( ChatCommand cmd )
	{
		var p = cmd.Player;
		var target = Aimed( p, _config.Reach );
		var item = target != null ? PlacedItem( target ) : null;
		if ( item == null ) { Reply( p, /*lang*/ "Look at a piece of your building or an object you placed." ); return; }
		var admin = IsAdmin( p );
		if ( !admin && OwnerOf( target ) != p.SteamId ) { Reply( p, /*lang*/ "This isn't yours." ); return; }
		float hit = 0f;
		var left = _lastHit.TryGetValue( p.SteamId, out hit ) ? _config.RaidLockMinutes * 60f - (RealTime.Now - hit) : 0f;
		left = Math.Max( left, _config.RaidLockMinutes * 60f - SinceRaid( target ) );
		if ( !admin && left > 0f )
		{
			Reply( p, Lang.Msg( "Your base is being raided: removing is back in {0} min.", (int)(left / 60f) + 1 ) );
			return;
		}
		if ( item.DeployableType == DeployableType.Explosive ) { Reply( p, /*lang*/ "Too late for that one." ); return; }
		if ( _config.Refund && Give( p, item.DisplayTitle, 1 ) > 0 ) { Notify( p, /*lang*/ "Your inventory is full" ); return; }
		Demolish( target );
		Notify( p, new PluginNotice { Id = "remove", Title = item.DisplayTitle, Text = _config.Refund ? /*lang*/ "Removed and given back" : /*lang*/ "Removed", Icon = item.DisplayTitle, Color = "#ff9a3c", Seconds = 3f } );
	}

	void OnOwner( ChatCommand cmd )
	{
		var target = Aimed( cmd.Player, 30f );
		var item = target != null ? PlacedItem( target ) : null;
		if ( item == null ) { Reply( cmd.Player, /*lang*/ "Look at a piece or a placed object." ); return; }
		var owner = OwnerOf( target );
		var online = owner != "" ? FindPlayer( owner ) : null;
		Reply( cmd.Player, owner == "" ? Lang.Msg( "{0}: nobody's.", Lang.Name( item.DisplayTitle ) ) : Lang.Msg( "{0} of {1}, {2} pieces and objects.", Lang.Name( item.DisplayTitle ), $"{(online != null ? online.DisplayName + " " : "")}({owner})", PlacedBy( owner ).Count ) );
	}
}
