// SafeZones: places where nobody fights: a market, an outpost, the spawn beach. No damage in or out, no building, no animals.
// Whoever attacks a player is hostile for a minute and safe nowhere: nobody runs into a zone to escape, nobody shoots from one.
// Admins: /safezone add <meters> [name] where they stand, /safezone remove in one. /safezone lists them for everyone.
// It shows the rules of a zone: NoDamage, NoBuild, NoMobs.
// Install: copy this file into the server's data folder, plugins/SafeZones.cs. Settings: plugins/config/SafeZones.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class SafeZonesPlace
{
	public string Name { get; set; } = "";
	public Vector3 Position { get; set; }
	public float Meters { get; set; } = 30f;
}

public class SafeZonesConfig
{
	/// <summary>Seconds an attacker stays hostile; 0: nobody is.</summary>
	public float HostileSeconds { get; set; } = 60f;
	/// <summary>Color of the wall seen up close; empty: none.</summary>
	public string Wall { get; set; } = "#6fdc8c";
	public bool ShowOnMap { get; set; } = true;
	public List<SafeZonesPlace> Places { get; set; } = new List<SafeZonesPlace>();
}

public class SafeZones : RustPlugin
{
	const string Green = "#6fdc8c";
	const string Red = "#ff5a4d";

	public override string Description => /*lang*/ "Places where nobody fights, builds or meets an animal. Attackers are not safe in them. /safezone";

	SafeZonesConfig _config;
	/// <summary>SteamID → RealTime until which they are hostile.</summary>
	readonly Dictionary<string, float> _hostile = new Dictionary<string, float>();

	public override void OnLoaded()
	{
		_config = LoadConfig<SafeZonesConfig>();
		AddCommand( "safezone", OnCommand, /*lang*/ "Where the safe zones are (admins: add, remove)", false, "" );
		AddTile( new PluginTile { Label = /*lang*/ "Safe zones", Command = "/safezone", Icon = "shield", Category = "Fights and raids", Description = /*lang*/ "Where they are" } );
		PutAll();
		Every( 1f, Calm );
	}

	public override void OnPlayerConnected( RustPlayer player ) => ShowMap( player );

	void PutAll()
	{
		for ( var i = 0; i < _config.Places.Count; i++ ) Put( i );
		foreach ( var p in Players ) ShowMap( p );
	}

	void Put( int i )
	{
		var place = _config.Places[i];
		var zone = AddZone( $"safe{i}", place.Position, Math.Clamp( place.Meters, 5f, 300f ) );
		zone.Wall = _config.Wall;
		zone.WallStyle = "grid";
		zone.NoDamage = true;
		zone.NoBuild = true;
		zone.NoMobs = true;
	}

	void ShowMap( RustPlayer p )
	{
		if ( !_config.ShowOnMap ) return;
		for ( var i = 0; i < _config.Places.Count; i++ )
			SetMapIcon( p, $"safe{i}", _config.Places[i].Position, new PluginMapIcon { Icon = "shield", Color = Green, Size = 22, Label = _config.Places[i].Name, Command = "/safezone" } );
	}

	// ------------------------------------------------------------------ hostile players

	bool Hostile( RustPlayer p ) => _hostile.ContainsKey( p.SteamId ) && _hostile[p.SteamId] > RealTime.Now;

	/// <summary>The zone they stand in, -1 for none.</summary>
	int ZoneOf( Vector3 at )
	{
		for ( var i = 0; i < _config.Places.Count; i++ )
		{
			var zone = FindZone( $"safe{i}" );
			if ( zone != null && zone.Contains( at ) ) return i;
		}
		return -1;
	}

	// the zone itself refuses the damage (NoDamage): this only marks the attackers, who can be hit anywhere
	public override bool? CanTakeDamage( RustPlayer victim, RustLegacy.DamageInfo info )
	{
		if ( _config.HostileSeconds <= 0f || !ServerConfig.PvP || info.Amount <= 0f ) return null;
		var attacker = PlayerOf( info.Attacker );
		if ( attacker == null || attacker == victim || Playing( victim ) != "" ) return null;
		var fair = Hostile( victim );   // hitting back, or punishing, is no crime
		// a bleeding tick is not a new attack
		if ( !fair && (info.Type != RustLegacy.DamageType.Generic || !string.IsNullOrEmpty( info.Weapon )) ) Mark( attacker );
		return fair && ZoneOf( victim.WorldPosition ) >= 0 ? true : (bool?)null;
	}

	RustPlayer PlayerOf( GameObject attacker )
	{
		if ( attacker == null || !attacker.IsValid() ) return null;
		return attacker.Components.GetInAncestorsOrSelf<RustPlayer>();
	}

	void Mark( RustPlayer p )
	{
		var fresh = !Hostile( p );
		_hostile[p.SteamId] = RealTime.Now + _config.HostileSeconds;
		if ( fresh && ZoneOf( p.WorldPosition ) >= 0 ) ShowState( p );
	}

	/// <summary>Takes the mark off once its time is over.</summary>
	void Calm()
	{
		foreach ( var id in new List<string>( _hostile.Keys ) )
		{
			if ( _hostile[id] > RealTime.Now ) continue;
			_hostile.Remove( id );
			var p = FindPlayer( id );
			if ( p != null && !p.IsDead && ZoneOf( p.WorldPosition ) >= 0 ) ShowState( p );
		}
	}

	public override void OnPlayerDeath( RustPlayer player, RustLegacy.DamageInfo info ) => _hostile.Remove( player.SteamId );

	// ------------------------------------------------------------------ in and out

	public override void OnZoneEnter( RustPlayer player, PluginZone zone )
	{
		var i = ZoneOf( player.WorldPosition );
		if ( i < 0 ) return;
		ShowState( player );
		Notify( player, Hostile( player )
			? new PluginNotice { Id = "safe", Title = /*lang*/ "Not safe yet", Text = Lang.Msg( "You attacked someone: safe in {0} s", (int)MathF.Ceiling( _hostile[player.SteamId] - RealTime.Now ) ), Icon = "gpp_bad", Color = Red, Seconds = 4f }
			: new PluginNotice { Id = "safe", Title = _config.Places[i].Name, Text = /*lang*/ "Nobody can hurt you here", Icon = "shield", Color = Green, Seconds = 4f } );
	}

	public override void OnZoneExit( RustPlayer player, PluginZone zone )
	{
		if ( player.IsDead || ZoneOf( player.WorldPosition ) < 0 ) RemoveStatus( player, "safe" );
	}

	void ShowState( RustPlayer p )
	{
		if ( Hostile( p ) ) SetStatus( p, "safe", /*lang*/ "HOSTILE", Red, "gpp_bad" );
		else SetStatus( p, "safe", /*lang*/ "SAFE", Green, "shield" );
	}

	// ------------------------------------------------------------------ commands

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( (what == "add" || what == "remove") && !IsAdmin( p ) ) { Reply( p, /*lang*/ "Admins only." ); return; }
		if ( what == "add" )
		{
			float meters = 0f;
			if ( cmd.Args.Length < 2 || !float.TryParse( cmd.Args[1], out meters ) || meters < 5f || meters > 300f ) { Reply( p, /*lang*/ "/safezone add <5 to 300 meters> [name]" ); return; }
			var name = "";
			for ( var i = 2; i < cmd.Args.Length; i++ ) name += (name == "" ? "" : " ") + cmd.Args[i];
			_config.Places.Add( new SafeZonesPlace { Name = name == "" ? /*lang*/ "Safe zone" : name, Position = p.WorldPosition, Meters = meters } );
			SaveConfig( _config );
			Put( _config.Places.Count - 1 );
			foreach ( var other in Players ) ShowMap( other );
			Reply( p, Lang.Msg( "Safe zone of {0} m around you.", $"{meters:0}" ) );
			return;
		}
		if ( what == "remove" )
		{
			var i = ZoneOf( p.WorldPosition );
			if ( i < 0 ) { Reply( p, /*lang*/ "Stand in the zone to remove." ); return; }
			// the zones are numbered by their place in the list: all of them again
			for ( var z = 0; z < _config.Places.Count; z++ )
			{
				RemoveZone( $"safe{z}" );
				foreach ( var other in Players ) { RemoveMapIcon( other, $"safe{z}" ); RemoveStatus( other, "safe" ); }
			}
			_config.Places.RemoveAt( i );
			SaveConfig( _config );
			After( 0.2f, PutAll );   // a moment later: the old ones are gone by then
			Reply( p, /*lang*/ "Safe zone removed." );
			return;
		}
		if ( _config.Places.Count == 0 ) { Reply( p, IsAdmin( p ) ? /*lang*/ "No safe zone on this server. <b>/safezone add 30 Market</b> makes one of 30 meters around you." : /*lang*/ "No safe zone on this server." ); return; }
		foreach ( var place in _config.Places )
			Reply( p, Meters( p.WorldPosition, place.Position ) <= place.Meters ? Lang.Msg( "<color={0}>{1}</color>: <b>{2}</b>, you are in it", Green, Lang.Phrase( place.Name ), MapCell( place.Position ) )
				: Lang.Msg( "<color={0}>{1}</color>: <b>{2}</b>, {3} m {4}", Green, Lang.Phrase( place.Name ), MapCell( place.Position ), $"{Meters( p.WorldPosition, place.Position ):#,0}", Lang.Phrase( Compass( p.WorldPosition, place.Position ) ) ) );
	}
}
