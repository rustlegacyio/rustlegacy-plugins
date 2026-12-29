// Meteor: every 45 to 75 minutes a meteor falls on open ground. Everyone gets a minute's warning and an icon on the map, then sees it
// cross the sky on fire, with a roar heard from far away. It kills whoever is under it. Pieces break off and rain around it: they hurt,
// burn where they land, and hold ore to mine once they are cold. The meteor itself is too hot to mine for a minute, with radiation around
// it, and it never stops burning: whoever mines it pays with their health. Mine it, shoot it or blow it up: sulfur ore, metal ore and low quality metal go to whoever hurts it, as it breaks.
// Everything is gone after 15 minutes. It never lands within 60 m of a building.
// Admins: /meteor sends one now, /meteor here close to them, /meteor stop takes it away.
// It shows props that move, burn, glow, smoke, sound and take damage (MoveProp, SetPropFire, SetPropSmoke, SetLight, SetPropSound, SetPropHealth, OnPropDamaged).
// Install: copy this file into the server's data folder, plugins/Meteor.cs. Settings: plugins/config/Meteor.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class MeteorReward
{
	public string Item { get; set; } = "";
	/// <summary>What the whole meteor holds, shared by the damage each player does.</summary>
	public int Amount { get; set; } = 1;
}

public class MeteorConfig
{
	/// <summary>Minutes between two meteors, drawn between these; MinMinutes 0: only with /meteor.</summary>
	public float MinMinutes { get; set; } = 45f;
	public float MaxMinutes { get; set; } = 75f;
	/// <summary>Players online for one to fall by itself.</summary>
	public int MinPlayers { get; set; } = 1;
	public float WarnSeconds { get; set; } = 60f;
	/// <summary>Seconds it takes to cross the sky.</summary>
	public float FallSeconds { get; set; } = 14f;
	/// <summary>Minutes it stays on the ground, and its pieces.</summary>
	public float StayMinutes { get; set; } = 15f;
	/// <summary>A pick axe does 60 a blow.</summary>
	public float Health { get; set; } = 1500f;
	/// <summary>Health lost under the impact, less and less up to 12 m away. 200 kills within 6 m.</summary>
	public float ImpactDamage { get; set; } = 200f;
	/// <summary>Pieces that break off and land 8 to 30 m around (0 to 16), and how many of them are big.</summary>
	public int Pieces { get; set; } = 9;
	public int BigPieces { get; set; } = 4;
	/// <summary>Ore in a big piece, sulfur or metal; a small one holds a quarter of it.</summary>
	public int PieceOre { get; set; } = 40;
	/// <summary>Health lost under a piece; none 4 m away.</summary>
	public float PieceDamage { get; set; } = 70f;
	/// <summary>Seconds a piece burns before it can be mined.</summary>
	public float HotSeconds { get; set; } = 30f;
	/// <summary>Health lost each second within 6 m of the meteor while it is too hot, or 2 m of a burning piece.</summary>
	public float BurnDamage { get; set; } = 10f;
	/// <summary>Health lost each second within 5 m of the meteor after that: the price of mining it.</summary>
	public float MiningBurn { get; set; } = 2f;
	/// <summary>Seconds the meteor is too hot to mine, with radiation around it: how far in meters, and the rads a second there (500 rads start to kill).</summary>
	public float MeteorHotSeconds { get; set; } = 60f;
	public float RadMeters { get; set; } = 12f;
	public float RadsPerSecond { get; set; } = 20f;
	/// <summary>How far from any building or placed object it lands, in meters.</summary>
	public float FromBuildings { get; set; } = 60f;
	public List<MeteorReward> Rewards { get; set; } = new List<MeteorReward>
	{
		new MeteorReward { Item = "Sulfur Ore", Amount = 500 }, new MeteorReward { Item = "Metal Ore", Amount = 500 },
		new MeteorReward { Item = "Low Quality Metal", Amount = 60 },
	};
}

/// <summary>What one player did to the meteor, and what they got for it.</summary>
public class MeteorShare
{
	public RustPlayer Player;
	public string Name = "";
	public float Damage;
	public float Paid;
	public List<int> Given = new List<int>();
}

/// <summary>A piece that broke off.</summary>
public class MeteorPiece
{
	public GameObject Rock;
	public Vector3 Spot;
	public bool Big;
	/// <summary>The ore it holds, how much of it was given, and its health once it is cold.</summary>
	public string Ore = "";
	public int Amount;
	public int Given;
	public float Health;
	/// <summary>RealTime when it is cold; 0: still in the air.</summary>
	public float ColdAt;
	public bool Cold;
}

public class Meteor : RustPlugin
{
	const float Meter = 39.37f;
	const float ImpactMeters = 12f;
	const float PieceMeters = 4f;
	const float BurnMeters = 6f;
	/// <summary>Seconds before the impact when the pieces break off.</summary>
	const float BreakSeconds = 3.5f;
	const string Model = "models/legacy/meteor/meteor.vmdl";   // 2 m wide
	const float Scale = 2.2f;
	const string Orange = "#ff8a2a";

	public override string Description => /*lang*/ "A meteor crosses the sky on fire and breaks up: mine it and its pieces before the others.";

	MeteorConfig _config;
	float _next;
	/// <summary>"" (none), "warning", "falling" or "ground".</summary>
	string _state = "";
	/// <summary>RealTime when the state ends, and when it can be mined (0: it can).</summary>
	float _until;
	float _hotUntil;
	Vector3 _spot;
	GameObject _rock;
	float _health;
	/// <summary>Another one for each meteor: the timers of one that was stopped do nothing to the next.</summary>
	int _round;
	readonly List<MeteorPiece> _pieces = new List<MeteorPiece>();
	readonly Dictionary<string, MeteorShare> _shares = new Dictionary<string, MeteorShare>();

	public override void OnLoaded()
	{
		_config = LoadConfig<MeteorConfig>();
		_config.Health = Math.Max( 1f, _config.Health );
		_config.FallSeconds = Math.Clamp( _config.FallSeconds, 4f, 60f );
		_config.WarnSeconds = Math.Max( _config.FallSeconds + 1f, _config.WarnSeconds );
		_config.Pieces = Math.Clamp( _config.Pieces, 0, 16 );
		_config.FromBuildings = Math.Clamp( _config.FromBuildings, 0f, 200f );
		Plan();
		AddCommand( "meteor", OnCommand, /*lang*/ "Send a meteor", true, "[here | stop]" );
		AddTile( new PluginTile { Label = /*lang*/ "Meteor", Command = "/meteor", Icon = "local_fire_department", AdminOnly = true, Description = /*lang*/ "Send a meteor now" } );
		Every( 1f, Tick );
	}

	void Plan() => _next = RealTime.Now + Game.Random.Float( _config.MinMinutes, Math.Max( _config.MinMinutes, _config.MaxMinutes ) ) * 60f;

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Arg( 0 ) == "stop" ) { Settle(); Stop(); ClearPieces(); Reply( p, /*lang*/ "No meteor now." ); return; }
		if ( _state != "" ) { Reply( p, Lang.Msg( "There is already one in {0}. /meteor stop takes it away.", MapCell( _spot ) ) ); return; }
		var spot = cmd.Arg( 0 ) == "here" ? FindSpot( p.WorldPosition, 80f, 25 ) : FindSpot();
		if ( spot == null ) { Reply( p, Lang.Msg( "No open ground {0} m away from every building was found. Try again.", $"{_config.FromBuildings:0}" ) ); return; }
		Warn( spot.Value );
		Reply( p, Lang.Msg( "It lands {0} m {1} of you, in {2}.", $"{Meters( p.WorldPosition, _spot ):#,0}", Lang.Phrase( Compass( p.WorldPosition, _spot ) ), MapCell( _spot ) ) );
	}

	// ------------------------------------------------------------------ where

	/// <summary>Open ground around one of the towns, where players go, but not in it.</summary>
	Vector3? FindSpot()
	{
		var towns = new List<string>();
		foreach ( var name in new string[] { "Big Rad Town", "Factory", "Small Rad Town", "Tanks", "Hangar" } ) if ( FindPlace( name ) != null ) towns.Add( name );
		if ( towns.Count == 0 ) towns.AddRange( PlaceNames );   // a generated island draws its own
		for ( var i = 0; i < 4 && towns.Count > 0; i++ )
		{
			var town = FindPlace( towns[Game.Random.Int( 0, towns.Count - 1 )] );
			if ( town == null ) continue;
			var spot = FindSpot( town.Value, 900f, 200 );
			if ( spot != null ) return spot;
		}
		return null;
	}

	Vector3? FindSpot( Vector3 center, float meters, int notWithin )
	{
		for ( var i = 0; i < 10; i++ )
		{
			var spot = FreeSpot( center, meters );
			if ( spot != null && Meters( spot.Value, center ) >= notWithin && !Built( spot.Value ) ) return spot;
		}
		return null;
	}

	/// <summary>Is something built or placed that close?</summary>
	bool Built( Vector3 at )
	{
		foreach ( var hit in Scene.FindInPhysics( new Sphere( at, _config.FromBuildings * Meter ) ) )
		{
			// the collider may sit on a child of the wall or the box
			var go = hit;
			while ( go != null )
			{
				if ( PlacedItem( go ) != null ) return true;
				go = go.Parent;
			}
		}
		return false;
	}

	/// <summary>Nobody walls it in.</summary>
	public override bool? CanBuild( RustPlayer player, ItemDefinition item, Vector3 position )
	{
		if ( _state == "" || Meters( position, _spot ) > 20 ) return null;
		Reply( player, /*lang*/ "Too close to the meteor." );
		return false;
	}

	// ------------------------------------------------------------------ the event

	void Warn( Vector3 spot )
	{
		Plan();
		_spot = spot;
		_state = "warning";
		_until = RealTime.Now + _config.WarnSeconds;
		_shares.Clear();
		_round++;
		var round = _round;
		After( _config.WarnSeconds - _config.FallSeconds - 0.3f, () => { if ( _round == round && _state == "warning" ) Fall(); } );
		foreach ( var p in Players )
			if ( Playing( p ) == "" ) Notify( p, new PluginNotice { Style = "banner", Place = "top", Title = /*lang*/ "Meteor", Text = Lang.Msg( "It lands in {0} in {1} seconds", MapCell( spot ), $"{_config.WarnSeconds:0}" ), Icon = "local_fire_department", Color = Orange, Seconds = 8, Sound = "plugin_siren" } );
		foreach ( var p in Players )
			if ( Playing( p ) == "" ) SetHud( p, "fall", new PluginHudBlock { X = 50, Y = 9, Look = "pill", Row = true, Icon = "local_fire_department", IconSize = 20, Color = Orange, Text = Lang.Msg( "Meteor in {0}  <b>{time}</b>", MapCell( spot ) ), Countdown = _config.WarnSeconds } );
		Point();
	}

	void Tick()
	{
		var now = RealTime.Now;
		CoolPieces();
		if ( _state == "" )
		{
			if ( _config.MinMinutes <= 0f || now < _next ) return;
			var spot = PlayerCount >= _config.MinPlayers ? FindSpot() : null;
			if ( spot != null ) Warn( spot.Value );
			else _next = now + 60f;
			return;
		}
		Point();
		if ( _state == "ground" )
		{
			if ( _rock == null || !_rock.IsValid || now >= _until ) { Settle(); Stop(); return; }
			if ( _hotUntil <= 0f ) Burn( _spot, 5f, _config.MiningBurn );
			else if ( now < _hotUntil ) { Irradiate(); Burn( _spot, BurnMeters, _config.BurnDamage ); ShowHealth(); }
			else CoolDown();
		}
	}

	/// <summary>An icon on everyone's map; within 150 m, a marker on the screen and the compass instead, until it is right there.</summary>
	void Point()
	{
		foreach ( var p in Players )
		{
			if ( Playing( p ) != "" )   // in a game: their screen is its own
			{
				RemoveHud( p, "fall" );
				RemoveMarker( p, "meteor" );
				RemoveMapIcon( p, "meteor" );
				continue;
			}
			var meters = Meters( p.WorldPosition, _spot );
			if ( meters <= 150 && (meters > 15 || _state != "ground") )
			{
				RemoveMapIcon( p, "meteor" );
				SetMarker( p, "meteor", _spot + Vector3.Up * 5f * Meter, Title(), "local_fire_department", Orange );
			}
			else
			{
				RemoveMarker( p, "meteor" );
				SetMapIcon( p, "meteor", _spot, new PluginMapIcon { Icon = "local_fire_department", Color = Orange, Size = 24, Label = Title() } );
			}
		}
	}

	/// <summary>Worth the walk now, or still to wait for.</summary>
	string Title() => _state != "ground" ? /*lang*/ "Meteor" : _hotUntil > 0f ? /*lang*/ "Meteor, too hot" : /*lang*/ "Meteor, ready to mine";

	void Fall()
	{
		_state = "falling";
		// about 60 m a second, from high over the island
		var far = _config.FallSeconds * 37f * Meter;
		var from = _spot + Rotation.FromYaw( Game.Random.Float( 0f, 360f ) ).Forward * far + Vector3.Up * far * 1.25f;
		var rock = SpawnProp( Model, from, Game.Random.Float( 0f, 360f ) );
		_rock = rock;
		SetPropLook( rock, "#ffffff", Scale );
		SetPropFire( rock, 14f );
		SetLight( rock, Orange, 30f );
		PlaySound( "meteor_entry", from, 3000f );
		SetPropSound( rock, "meteor_fall_loop", 1200f );
		// a moment for every game to have it; it stops a quarter in the ground
		After( 0.3f, () => { if ( _rock == rock ) MoveProp( rock, _spot + Vector3.Up * 1.1f * Meter, 0f, _config.FallSeconds, 140f ); } );
		After( 0.3f + _config.FallSeconds - BreakSeconds, () => { if ( _rock == rock && _state == "falling" ) BreakUp(); } );
		After( 0.3f + _config.FallSeconds, () => { if ( _rock == rock && _state == "falling" ) Land(); } );
	}

	// ------------------------------------------------------------------ the pieces

	void BreakUp()
	{
		for ( var i = 0; i < _config.Pieces; i++ )
		{
			var spot = PieceSpot();
			if ( spot == null ) continue;
			var big = i < _config.BigPieces;
			var size = big ? Game.Random.Float( 0.45f, 0.55f ) : Game.Random.Float( 0.2f, 0.3f );
			var piece = new MeteorPiece { Spot = spot.Value, Big = big, Ore = i % 2 == 0 ? "Sulfur Ore" : "Metal Ore" };
			piece.Amount = big ? _config.PieceOre : _config.PieceOre / 4;
			piece.Health = big ? 600f : 150f;   // ten blows of a pick axe, or three
			piece.Rock = SpawnProp( Model, _rock.WorldPosition, Game.Random.Float( 0f, 360f ) );
			_pieces.Add( piece );
			SetPropLook( piece.Rock, "#ffffff", size );
			SetPropFire( piece.Rock, size * 4f );
			SetPropSound( piece.Rock, "meteor_whistle_loop", 120f );
			// they land one after the other, from just before the meteor to two seconds after it
			var seconds = BreakSeconds - 0.5f + Game.Random.Float( 0f, 2.2f );
			After( 0.2f, () => MoveProp( piece.Rock, piece.Spot + Vector3.Up * size * 0.5f * Meter, 0f, seconds, 360f ) );
			After( 0.2f + seconds, () => { if ( _pieces.Contains( piece ) ) PieceLands( piece ); } );
		}
	}

	/// <summary>Free ground 8 to 30 m from the meteor, 4 m from the other pieces.</summary>
	Vector3? PieceSpot()
	{
		for ( var i = 0; i < 12; i++ )
		{
			var spot = FreeSpot( _spot, 30f );
			if ( spot == null || Meters( spot.Value, _spot ) < 8 ) continue;
			var free = true;
			foreach ( var other in _pieces ) if ( Meters( spot.Value, other.Spot ) < 4 ) free = false;
			if ( free ) return spot;
		}
		return null;
	}

	void PieceLands( MeteorPiece piece )
	{
		piece.ColdAt = RealTime.Now + Math.Max( 1f, _config.HotSeconds ) * (piece.Big ? 1f : 0.6f);
		if ( piece.Big ) SetLight( piece.Rock, Orange, 5f );
		SetPropFire( piece.Rock, piece.Big ? 1.3f : 0.7f );
		if ( piece.Big ) SetPropSmoke( piece.Rock, 8f );
		SetPropHealth( piece.Rock, 1000000f );   // never broken: OnPropDamaged tells who hits it that it is too hot
		SetPropSound( piece.Rock, "" );
		PlaySound( "meteor_thud", piece.Spot, 250f );
		Crack( piece.Spot );
		Hurt( piece.Spot, PieceMeters, _config.PieceDamage, 1.2f );
	}

	/// <summary>The sound and the splinters of a deposit that breaks.</summary>
	void Crack( Vector3 at ) => RustLegacy.ResourceNode.BroadcastStageEffect( RustLegacy.ResourceType.Rock1, at, Rotation.Identity );

	/// <summary>Every second: the pieces burn who stands by them, then go out and can be mined.</summary>
	void CoolPieces()
	{
		for ( var i = _pieces.Count - 1; i >= 0; i-- )
		{
			var piece = _pieces[i];
			if ( piece.ColdAt <= 0f ) continue;
			var left = piece.ColdAt - RealTime.Now;
			if ( left > 0f )
			{
				if ( piece.Big ) SetPropText( piece.Rock, Lang.Msg( "TOO HOT\n{0} s", $"{Math.Ceiling( left ):0}" ), "#ffb060", 12f, 1.1f, 12f );
				Burn( piece.Spot, 2f, _config.BurnDamage );
			}
			else if ( !piece.Cold )
			{
				piece.Cold = true;
				SetPropText( piece.Rock, "" );
				SetPropFire( piece.Rock, 0f );
				SetPropSmoke( piece.Rock, 0f );
				SetLight( piece.Rock, "" );
				SetPropHealth( piece.Rock, piece.Health );
			}
			else if ( left < -Math.Max( 1f, _config.StayMinutes ) * 60f )
			{
				RemoveProp( piece.Rock );
				_pieces.RemoveAt( i );
			}
		}
	}

	void Burn( Vector3 at, float meters, float damage )
	{
		foreach ( var p in Players )
			if ( !p.IsDead && !p.IsFlying && RoomOf( p ) == null && p.WorldPosition.Distance( at ) < meters * Meter ) p.TakeDamage( new RustLegacy.DamageInfo( damage, RustLegacy.DamageType.Generic ) );
	}

	/// <summary>Its ore goes to whoever hits it, as it breaks. What does not fit stays in it, for the next blow or the last one's bag.</summary>
	void MinePiece( MeteorPiece piece, RustPlayer attacker )
	{
		var health = PropHealth( piece.Rock );
		var due = (int)(piece.Amount * (1f - health / piece.Health) + 0.001f) - piece.Given;
		if ( attacker != null && due > 0 )
		{
			var got = due - Give( attacker, piece.Ore, due );
			piece.Given += got;
			due -= got;
			if ( got > 0 ) Notify( attacker, new PluginNotice { Style = "gain", Text = Lang.Msg( "{0} x {1}", got, Lang.Name( piece.Ore ) ) } );
		}
		if ( health > 0f ) return;
		if ( due > 0 ) Give( SpawnLootBag( piece.Spot + Vector3.Up * 20f, /*lang*/ "Meteor", Orange, 600f, 4 ), piece.Ore, due );
		_pieces.Remove( piece );
		Crack( piece.Spot );
	}

	void ClearPieces()
	{
		foreach ( var piece in _pieces ) RemoveProp( piece.Rock );
		_pieces.Clear();
	}

	/// <summary>A rock lands: damage around it, and nobody stays stuck under it.</summary>
	void Hurt( Vector3 at, float around, float damage, float under )
	{
		foreach ( var p in Players )
		{
			if ( p.IsDead || RoomOf( p ) != null ) continue;   // in a mini-game's room: not here
			var meters = p.WorldPosition.Distance( at ) / Meter;
			if ( meters >= around ) continue;
			p.TakeDamage( new RustLegacy.DamageInfo( damage * (1f - meters / around), RustLegacy.DamageType.Explosion ) );
			var free = FreeSpot( at, 12f );
			if ( !p.IsDead && meters < under && free != null ) p.Teleport( free.Value );
		}
	}

	// ------------------------------------------------------------------ the impact

	void Land()
	{
		_state = "ground";
		_until = RealTime.Now + Math.Max( 1f, _config.StayMinutes ) * 60f;
		_hotUntil = RealTime.Now + Math.Max( 1f, _config.MeteorHotSeconds );
		_health = _config.Health;
		SetPropHealth( _rock, _health );
		SetPropFire( _rock, 5f, true );
		SetPropSmoke( _rock, 26f );
		SetLight( _rock, Orange, 24f );
		SetPropSound( _rock, "" );
		PlaySound( "meteor_impact", _spot, 2500f );
		ShowHealth();
		// the game's own blast, for its look and sound only (no damage): one in the middle, then four around
		Blast( _spot );
		for ( var i = 0; i < 4; i++ )
		{
			var at = _spot + Rotation.FromYaw( i * 90f + 45f ).Forward * 4f * Meter;
			After( 0.1f + i * 0.08f, () => Blast( at ) );
		}
		Hurt( _spot, ImpactMeters, _config.ImpactDamage, 3.5f );
	}

	void Blast( Vector3 at ) => RustLegacy.Protection.Explode( Scene, at + Vector3.Up * 20f, 6f * Meter, 0f, null, Rotation.Identity );

	void Irradiate()
	{
		foreach ( var p in Players )
			if ( !p.IsDead && !p.IsFlying && RoomOf( p ) == null && p.WorldPosition.Distance( _spot ) < _config.RadMeters * Meter ) p.Radiation += _config.RadsPerSecond;
	}

	/// <summary>It can be mined: the smoke clears, the flames stay.</summary>
	void CoolDown()
	{
		_hotUntil = 0f;
		SetPropSmoke( _rock, 0f );
		SetLight( _rock, Orange, 18f );
		ShowHealth();
		foreach ( var p in Players )
			if ( RoomOf( p ) == null && Meters( p.WorldPosition, _spot ) <= 150 ) Notify( p, new PluginNotice { Title = /*lang*/ "The meteor can be mined", Text = /*lang*/ "It still burns anyone who stands near it", Icon = "local_fire_department", Color = Orange, Seconds = 6, Sound = "plugin_start" } );
	}

	void ShowHealth() => SetPropText( _rock, _hotUntil > 0f ? Lang.Msg( "TOO HOT\n{0} s", $"{Math.Ceiling( Math.Max( 0f, _hotUntil - RealTime.Now ) ):0}" ) : Lang.Msg( "Still burning\n{0} / {1}", $"{Math.Max( 0f, _health ):#,0}", $"{_config.Health:#,0}" ), "#ffb060", 24f, 3.2f, 40f );

	// ------------------------------------------------------------------ rewards

	public override void OnPropDamaged( GameObject prop, RustPlayer attacker, RustLegacy.DamageInfo info )
	{
		foreach ( var piece in _pieces )
		{
			if ( piece.Rock != prop ) continue;
			if ( piece.Cold ) MinePiece( piece, attacker );
			else if ( attacker != null ) TooHot( attacker );
			return;
		}
		if ( prop != _rock || _state != "ground" ) return;
		if ( _hotUntil > 0f )
		{
			SetPropHealth( prop, _health );
			if ( attacker != null ) TooHot( attacker );
			return;
		}
		var dealt = _health - PropHealth( prop );   // no more than what was left
		_health = PropHealth( prop );
		if ( attacker != null && dealt > 0f )
		{
			if ( !_shares.ContainsKey( attacker.SteamId ) ) _shares[attacker.SteamId] = new MeteorShare();
			var share = _shares[attacker.SteamId];
			share.Player = attacker;
			share.Name = attacker.DisplayName;
			share.Damage += dealt;
			// not at every bullet
			if ( share.Damage - share.Paid >= 50f ) Pay( share );
		}
		if ( _health <= 0f ) Broken();
		else ShowHealth();
	}

	void TooHot( RustPlayer p ) => Notify( p, new PluginNotice { Id = "hot", Text = /*lang*/ "Too hot to mine", Icon = "local_fire_department", Color = Orange, Seconds = 2 } );

	/// <summary>Gives a player what their damage is worth and they do not have yet. What does not fit stays due.</summary>
	void Pay( MeteorShare share )
	{
		share.Paid = share.Damage;
		if ( share.Player == null || !share.Player.IsValid || share.Player.IsDead ) return;
		for ( var i = 0; i < _config.Rewards.Count; i++ )
		{
			var due = Due( share, i );
			if ( due <= 0 ) continue;
			var got = due - Give( share.Player, _config.Rewards[i].Item, due );
			share.Given[i] += got;
			if ( got > 0 ) Notify( share.Player, new PluginNotice { Style = "gain", Text = Lang.Msg( "{0} x {1}", got, Lang.Name( _config.Rewards[i].Item ) ) } );
		}
	}

	int Due( MeteorShare share, int reward )
	{
		while ( share.Given.Count <= reward ) share.Given.Add( 0 );
		return (int)(_config.Rewards[reward].Amount * Math.Min( 1f, share.Damage / _config.Health ) + 0.001f) - share.Given[reward];
	}

	void Broken()
	{
		var best = Settle();
		PlaySound( "rock_break", _spot );
		if ( best != null ) Broadcast( Lang.Msg( "The meteor is broken. <color={0}>{1}</color> got the most of it.", Orange, best.Name ) );
		Stop();
	}

	/// <summary>Pays what is still due; what does not fit lies in a bag. Returns who did the most damage.</summary>
	MeteorShare Settle()
	{
		ItemContainer bag = null;
		MeteorShare best = null;
		foreach ( var id in new List<string>( _shares.Keys ) )
		{
			var share = _shares[id];
			if ( best == null || share.Damage > best.Damage ) best = share;
			Pay( share );
			for ( var i = 0; i < _config.Rewards.Count; i++ )
			{
				var due = Due( share, i );
				if ( due <= 0 ) continue;
				if ( bag == null ) bag = SpawnLootBag( _spot + Vector3.Up * 20f, /*lang*/ "Meteor", Orange, 600f, 24 );
				Give( bag, _config.Rewards[i].Item, due );
			}
		}
		return best;
	}

	void Stop()
	{
		_state = "";
		_hotUntil = 0f;
		if ( _rock != null ) RemoveProp( _rock );
		_rock = null;
		_shares.Clear();
		foreach ( var p in Players )
		{
			RemoveHud( p, "fall" );
			RemoveMapIcon( p, "meteor" );
			RemoveMarker( p, "meteor" );
		}
	}
}
