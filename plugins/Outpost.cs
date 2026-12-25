// Outpost: a barter counter. A trader in a pilot's suit swaps resources for ammo and medicine (E on him, "Trade"), two
// soldiers stand guard on each side and a lantern lights the counter at night. Both guards shoot whoever hits one of
// them, then walk back to their post; they can be killed and drop their bag. The trader cannot be hurt.
// Admins: /outpost set places the counter where they stand, facing where they look; /outpost remove takes it away.
// It shows human NPCs (DefineBot: a soldier and a pilot, SpawnBot, OnBotUse) and a lit prop from the s&box cloud
// (facepunch.lantern, SpawnProp and SetLight).
// Install: copy this file into the server's data folder, plugins/Outpost.cs. Settings: plugins/config/Outpost.json
// (the counter's position, and the offers: what the trader gives for what).
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class OutpostOffer
{
	/// <summary>What the trader gives (item name, as in the admin menu), and how many.</summary>
	public string Give { get; set; } = "";
	public int GiveAmount { get; set; } = 1;
	/// <summary>What the player pays with, and how many.</summary>
	public string Take { get; set; } = "";
	public int TakeAmount { get; set; } = 1;
}

public class OutpostConfig
{
	/// <summary>Where the counter stands; empty: nowhere yet (/outpost set).</summary>
	public Vector3? Position { get; set; }
	public float Yaw { get; set; }
	public List<OutpostOffer> Offers { get; set; } = new List<OutpostOffer>
	{
		new OutpostOffer { Give = "Bandage", GiveAmount = 1, Take = "Wood", TakeAmount = 100 },
		new OutpostOffer { Give = "556 Ammo", GiveAmount = 30, Take = "Metal Fragments", TakeAmount = 50 },
		new OutpostOffer { Give = "Small Medkit", GiveAmount = 1, Take = "Leather", TakeAmount = 20 },
	};
}

public class Outpost : RustPlugin
{
	const string Lantern = "facepunch.lantern";
	const float Meter = 39.37f;

	public override string Description => /*lang*/ "A barter counter: a trader swaps resources for ammo and medicine, two soldiers guard him. /outpost set (admins)";

	OutpostConfig _config;
	HostileBot _trader;
	readonly List<HostileBot> _guards = new List<HostileBot>();
	GameObject _lantern;
	/// <summary>Over the trader: a name, and what the first offer gives.</summary>
	GameObject _sign;

	public override void OnLoaded()
	{
		_config = LoadConfig<OutpostConfig>();
		// a name the game does not know would only show "inventory full" at the counter
		foreach ( var o in _config.Offers )
			foreach ( var item in new[] { o.Give, o.Take } )
				if ( ItemVariants.Find( item ) == null && ItemDatabase.Find( item ?? "" ) == null )
					Log.Warning( $"[Outpost] offer {o.Give} for {o.Take}: no item called '{item}'" );
		UsePackage( Lantern );   // mounted now: players download it while they join
		DefineBot( new PluginBot { Name = "Outpost Trader", Base = "Pilot", Behavior = "passive", Invulnerable = true, HideName = true, UseLabel = /*lang*/ "Trade" } );
		DefineBot( new PluginBot
		{
			Name = "Outpost Guard", Base = "Soldier", Behavior = "passive",   // "guard" would shoot every customer within 30 m
			Kit = new Dictionary<string, int>
			{
				["Kevlar Helmet"] = 1, ["Kevlar Vest"] = 1, ["Kevlar Pants"] = 1, ["Kevlar Boots"] = 1, ["M4"] = 1, ["556 Ammo"] = 120,
			},
		} );
		AddCommand( "outpost", OnOutpost, /*lang*/ "Place or remove the barter counter (admins)", true, "set | remove" );
		AddCommand( "barter", OnTrade, /*lang*/ "Trade with the Outpost trader", false, "<offer>" );
		AddTile( new PluginTile { Label = /*lang*/ "Outpost", Command = "/barter", Icon = "handshake", Category = "Money", Description = /*lang*/ "Where the trader is" } );
		if ( _config.Position != null ) Spawn();
	}

	// the NPCs go with the plugins (StopAll), the lantern is ours to remove
	public override void OnUnloaded() => RemoveProp( _lantern );

	public override void OnBotUse( RustPlayer player, HostileBot bot )
	{
		if ( bot == _trader ) Menu( player );
	}

	void OnOutpost( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Arg( 0 ) == "set" )
		{
			_config.Position = p.WorldPosition;
			_config.Yaw = p.Controller.EyeAngles.yaw;
			SaveConfig( _config );
			Spawn();
			Reply( p, Lang.Msg( "Outpost placed here (map {0}).", MapCell( p.WorldPosition ) ) );
		}
		else if ( cmd.Arg( 0 ) == "remove" )
		{
			Despawn();
			_config.Position = null;
			SaveConfig( _config );
			Reply( p, /*lang*/ "Outpost removed." );
		}
		else Reply( p, "/outpost set | remove" );
	}

	/// <summary>The trader on the spot, a guard 3 m on each side and the lantern 1.5 m in front, all facing Yaw.</summary>
	void Spawn()
	{
		Despawn();
		var at = _config.Position.Value;
		var turn = Rotation.FromYaw( _config.Yaw );
		_trader = SpawnBot( "Outpost Trader", at, _config.Yaw );
		_sign = SpawnSign( at, new PluginSign { Text = /*lang*/ "Trader", Icon = "storefront", Color = "#ffcc00", Person = true }, _config.Yaw );
		if ( _config.Offers.Count > 0 ) SetPropItem( _sign, new PluginFloat { Item = _config.Offers[0].Give, Size = 35f } );
		_guards.Add( SpawnBot( "Outpost Guard", at + turn.Right * 3f * Meter, _config.Yaw ) );
		_guards.Add( SpawnBot( "Outpost Guard", at - turn.Right * 3f * Meter, _config.Yaw ) );
		var front = at + turn.Forward * 1.5f * Meter;
		var ground = Scene.Trace.Ray( front + Vector3.Up * 100f, front + Vector3.Down * 500f ).WithoutTags( "player", "trigger" ).Run();
		_lantern = SpawnProp( Lantern, ground.Hit ? ground.EndPosition : front, _config.Yaw );
		SetLight( _lantern, "#ffb35c", 8f );
	}

	void Despawn()
	{
		RemoveBot( _trader );
		foreach ( var g in _guards ) RemoveBot( g );
		_guards.Clear();
		RemoveProp( _lantern );
		RemoveProp( _sign );
		_sign = null;
		_trader = null;
		_lantern = null;
	}

	bool AtCounter( RustPlayer p ) => _trader != null && _trader.IsValid && !p.IsDead && RoomOf( p ) == null && p.WorldPosition.Distance( _trader.WorldPosition ) <= 4f * Meter;

	/// <summary>One button per offer: the item given with its icon, the price on the right, greyed when the player cannot pay.</summary>
	void Menu( RustPlayer p )
	{
		var menu = new PluginMenu { Title = /*lang*/ "Outpost", Icon = "storefront", Color = "#ffb35c", Text = /*lang*/ "Resources for supplies. One click, one trade.", KeepOpen = true };
		for ( var i = 0; i < _config.Offers.Count; i++ )
		{
			var o = _config.Offers[i];
			var have = CountItem( p, o.Take );
			menu.Buttons.Add( new PluginMenuButton
			{
				Label = o.GiveAmount > 1 ? Lang.Msg( "{0} x {1}", o.GiveAmount, Lang.Name( o.Give ) ) : o.Give,
				Item = o.Give,
				Note = Lang.Msg( "{0} x {1}", o.TakeAmount, Lang.Name( o.Take ) ),
				Description = Lang.Msg( "You carry {0} {1}", have, Lang.Name( o.Take ) ),
				Command = $"/barter {i}",
				Disabled = have < o.TakeAmount,
				Color = have < o.TakeAmount ? "" : "#ffb35c",
				Tooltip = have < o.TakeAmount ? Lang.Msg( "{0} more {1} needed", o.TakeAmount - have, Lang.Name( o.Take ) ) : Lang.Msg( "Give {0} x {1} for {2} x {3}", o.TakeAmount, Lang.Name( o.Take ), o.GiveAmount, Lang.Name( o.Give ) ),
			} );
		}
		ShowMenu( p, menu );
	}

	/// <summary>For who is not at the counter: the tile opens this too.</summary>
	string Where( RustPlayer p )
	{
		if ( _trader == null || !_trader.IsValid ) return IsAdmin( p ) ? /*lang*/ "There is no trader on the island yet. <b>/outpost set</b> puts one where you stand." : /*lang*/ "There is no trader on the island yet.";
		var at = _trader.WorldPosition;
		return Lang.Msg( "The trader is {0} m {1}, map {2}: walk up to him and press E.", $"{Meters( p.WorldPosition, at ):#,0}", Lang.Phrase( Compass( p.WorldPosition, at ) ), MapCell( at ) );
	}

	void OnTrade( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( !AtCounter( p ) ) { Reply( p, Where( p ) ); return; }
		if ( cmd.Args.Length == 0 ) { Menu( p ); return; }
		if ( !int.TryParse( cmd.Arg( 0 ), out var i ) || i < 0 || i >= _config.Offers.Count ) { Reply( p, /*lang*/ "The trader has no such offer." ); return; }
		var o = _config.Offers[i];
		if ( o.GiveAmount <= 0 || !TakeItem( p, o.Take, o.TakeAmount ) ) { Notify( p, Lang.Msg( "Not enough {0}: {1} needed", Lang.Name( o.Take ), o.TakeAmount ) ); Menu( p ); return; }
		var left = Give( p, o.Give, o.GiveAmount );
		if ( left > 0 )
		{
			// it did not all fit: nothing is traded
			TakeItem( p, o.Give, o.GiveAmount - left );
			Give( p, o.Take, o.TakeAmount );
			Notify( p, /*lang*/ "Your inventory is full" );
		}
		else Notify( p, Lang.Msg( "Traded {0} x {1} for {2} x {3}", o.TakeAmount, Lang.Name( o.Take ), o.GiveAmount, Lang.Name( o.Give ) ), "" );
		Menu( p );
	}
}
