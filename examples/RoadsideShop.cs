// RoadsideShop: example of a shop you walk up to, without a window: a counter that sells with E, its price on a sign, and one car for sale.
// Nobody gets into the car until it is paid, at the red barrel next to it. Then only its owner drives it; the others get in once the owner is at the wheel.
// Admins: look at the ground and type /roadsideshop. Again: the shop moves there. /roadsideshop remove takes it away.
// Install: copy this file into the server's data folder, plugins/RoadsideShop.cs. It does not come with the game.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class RoadsideShopConfig
{
	/// <summary>What people pay with: any item, by its name.</summary>
	public string Money { get; set; } = "Metal Fragments";
	public string Item { get; set; } = "Small Medkit";
	public int Amount { get; set; } = 2;
	public int Price { get; set; } = 50;
	public int CarPrice { get; set; } = 1000;
	/// <summary>Fuel in its tank once it is paid; empty before, or people would take it.</summary>
	public int CarFuel { get; set; } = 20;
}

public class RoadsideShopData
{
	public bool Placed { get; set; }
	public Vector3 Position { get; set; }
	public float Yaw { get; set; }
	/// <summary>SteamID of who bought the car; "": it is for sale.</summary>
	public string Owner { get; set; } = "";
}

public class RoadsideShop : RustPlugin
{
	const float Meter = 39.37f;
	// shortcut: one car, as a saved car only keeps its name to know it by. To sell several, define one name for each
	const string Car = "Shop car";

	public override string Description => "Example: a shop you walk up to, and a car to buy. /roadsideshop (admins)";

	RoadsideShopConfig _config;
	RoadsideShopData _data;
	GameObject _counter;
	GameObject _barrel;

	public override void OnLoaded()
	{
		_config = LoadConfig<RoadsideShopConfig>();
		_data = LoadData<RoadsideShopData>();
		DefineVehicle( new PluginVehicle { Name = Car, Base = "Catamount", Tint = "#1840a0" } );
		WorldVehicles( new PluginWorldVehicle { Vehicle = Car, Count = 0 } );   // none along the roads
		AddCommand( "roadsideshop", OnCommand, "Place the roadside shop where you look, or remove it", true, "remove" );
		Build();
		// not at once: the world's saved cars may come back after the plugins start. A minute later, a lost car is replaced too
		Every( 60f, Stock );
	}

	// ------------------------------------------------------------------ the place

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var aim = Aim( p, 8f );
		var remove = cmd.Arg( 0 ) == "remove";
		if ( !remove && (aim == null || aim.Kind != "world" || aim.Normal.z < 0.7f) ) { Reply( p, "Look at the ground, within 8 m." ); return; }
		RemoveProp( _counter );
		RemoveProp( _barrel );
		var car = FindCar();
		if ( car != null && _data.Owner == "" ) RemoveVehicle( car );   // a sold one stays with its owner
		_data.Placed = !remove;
		if ( !remove )
		{
			_data.Position = aim.Point;
			_data.Yaw = p.Controller.EyeAngles.yaw;
		}
		SaveData( _data );
		Build();
		Stock();
		Reply( p, remove ? "Shop removed." : "Shop placed." );
	}

	/// <summary>Props are not saved with the world: they are built again from our data at each start.</summary>
	void Build()
	{
		if ( !_data.Placed ) return;
		_counter = SpawnProp( "models/legacy/workbench/workbench.vmdl", _data.Position, _data.Yaw - 90f );   // this model faces its side
		SetPropUse( _counter, "Buy" );
		SetPropSign( _counter, new PluginSign { Text = $"{_config.Amount} x {_config.Item}", Note = $"{_config.Price:#,0} x {_config.Money}", Icon = "storefront" } );
		_barrel = SpawnProp( "models/legacy/barrelred/barrelred.vmdl", Ground( 2.5f ), _data.Yaw );
		CarSign();
	}

	void CarSign()
	{
		var sold = _data.Owner != "";
		SetPropUse( _barrel, sold ? "" : "Buy the car" );
		SetPropSign( _barrel, new PluginSign { Text = sold ? "Car sold" : "Car for sale", Note = sold ? "" : $"{_config.CarPrice:#,0} x {_config.Money}", Icon = "directions_car" } );
	}

	/// <summary>The ground so many meters to the right of the counter, seen by who buys.</summary>
	Vector3 Ground( float meters )
	{
		var at = _data.Position + Rotation.FromYaw( _data.Yaw ).Right * meters * Meter;
		var ground = Scene.Trace.Ray( at + Vector3.Up * 2f * Meter, at + Vector3.Down * 5f * Meter ).WithoutTags( "player", "trigger" ).Run();
		return ground.Hit ? ground.HitPosition : at;
	}

	// ------------------------------------------------------------------ selling

	public override void OnPropUse( RustPlayer player, GameObject prop )
	{
		if ( prop == _counter ) SellItem( player );
		else if ( prop == _barrel ) SellCar( player );
	}

	/// <summary>False: they carry too little, nothing is taken.</summary>
	bool Pay( RustPlayer player, int price )
	{
		if ( TakeItem( player, _config.Money, price ) ) return true;
		Notify( player, $"You need {price:#,0} x {_config.Money}" );
		return false;
	}

	void SellItem( RustPlayer player )
	{
		if ( !Pay( player, _config.Price ) ) return;
		var left = Give( player, _config.Item, _config.Amount );   // what did not fit
		if ( left > 0 ) Give( SpawnLootBag( player.WorldPosition + Vector3.Up * 20f, "Your purchase" ), _config.Item, left );
		Notify( player, $"Bought {_config.Amount} x {_config.Item}" );
	}

	void SellCar( RustPlayer player )
	{
		var car = FindCar();
		if ( car == null || _data.Owner != "" ) { Notify( player, "No car for sale yet" ); return; }
		if ( !Pay( player, _config.CarPrice ) ) return;
		_data.Owner = player.SteamId;
		SaveData( _data );
		SaveWorldSoon();   // the money is in the world's save, the owner in ours: a crash must not keep one without the other
		car.SetFuel( _config.CarFuel );
		CarSign();
		Notify( player, "The car is yours" );
	}

	// ------------------------------------------------------------------ the car

	Vehicle FindCar()
	{
		foreach ( var car in Vehicles ) if ( car.Name == Car ) return car;
		return null;
	}

	/// <summary>No car left (blown up, wiped, never placed): a new one is for sale.</summary>
	void Stock()
	{
		if ( !_data.Placed || FindCar() != null ) return;
		SpawnVehicle( Car, Ground( 4.5f ) + Vector3.Up * Meter, _data.Yaw + 180f, 0 );
		_data.Owner = "";
		SaveData( _data );
		CarSign();
	}

	// null: the game decides, as if this plugin was not there
	public override bool? CanEnterVehicle( RustPlayer player, Vehicle vehicle )
	{
		if ( vehicle.Name != Car || player.SteamId == _data.Owner ) return null;
		if ( _data.Owner != "" && player.Seat > 0 ) return null;   // a passenger place: the game offers the wheel first, seat 0, while nobody drives
		Reply( player, _data.Owner == "" ? $"This car is for sale: {_config.CarPrice:#,0} x {_config.Money}, at the red barrel." : "This car has an owner: get in once they are at the wheel." );
		return false;
	}

	public override bool? CanDamageVehicle( Vehicle vehicle, RustLegacy.DamageInfo info )
	{
		if ( vehicle.Name == Car && _data.Owner == "" ) return false;
		return null;
	}
}
