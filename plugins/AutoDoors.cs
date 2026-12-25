// AutoDoors: the doors you open close by themselves, 8 seconds later by default. Each player picks their own delay, or turns
// it off, with /autodoor (a small window) or /autodoor 15, /autodoor off. A door closed by hand is left alone, one opened
// again starts over, and a door waits while someone stands in its doorway.
// Install: copy this file into the server's data folder, plugins/AutoDoors.cs. Settings: plugins/config/AutoDoors.json.
// Also the example of a translated plugin (docs: "Translate your plugin"): T( player, "text" ) and the lists of OnLoaded.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class AutoDoorsConfig
{
	/// <summary>Seconds before a door closes, for players who never changed it. 0: off until they turn it on.</summary>
	public int DefaultSeconds { get; set; } = 8;
	/// <summary>Tell each player once, the first time a door will close behind them.</summary>
	public bool Hint { get; set; } = true;
}

public class AutoDoorsData
{
	/// <summary>SteamID → seconds they chose; 0: off.</summary>
	public Dictionary<string, int> Seconds { get; set; } = new Dictionary<string, int>();
	/// <summary>SteamIDs of the players who got the hint.</summary>
	public List<string> Told { get; set; } = new List<string>();
}

public class AutoDoorsOpen
{
	public GameObject Door;
	public float CloseAt;
}

public class AutoDoors : RustPlugin
{
	const int Shortest = 2;
	const int Longest = 60;
	const string Accent = "#ccff00";

	AutoDoorsConfig _config;
	AutoDoorsData _data;
	bool _dirty;
	/// <summary>Door id → when it closes. One entry per door, however often players spam it.</summary>
	readonly Dictionary<string, AutoDoorsOpen> _open = new Dictionary<string, AutoDoorsOpen>();

	public override string Description => "Doors close by themselves behind you. Pick your delay with /autodoor";

	public override void OnLoaded()
	{
		_config = LoadConfig<AutoDoorsConfig>();
		_data = LoadData<AutoDoorsData>();
		AddCommand( "autodoor", OnCommand, "Doors that close by themselves behind you", false, "2-60 | on | off" );
		AddTile( new PluginTile { Label = "Auto doors", Command = "/autodoor", Icon = "door_front", Category = "Bases and friends", Description = "Doors that close behind you" } );
		AddTranslations( "fr", new Dictionary<string, string> {
			["Auto doors"] = "Portes automatiques",
			["Doors that close behind you"] = "Des portes qui se ferment derrière toi",
			["Doors that close by themselves behind you"] = "Des portes qui se ferment toutes seules derrière toi",
			["Your doors close by themselves after {0} s. {1} changes it."] = "Tes portes se ferment toutes seules après {0} s. {1} pour changer.",
			["{0} to {1}, or {2}"] = "{0} à {1}, ou {2}",
			["Off: your doors stay open"] = "Désactivé : tes portes restent ouvertes",
			["Your doors close after {0} s"] = "Tes portes se ferment après {0} s",
			["Doors you open close by themselves."] = "Les portes que tu ouvres se ferment toutes seules.",
			["Your doors"] = "Tes portes",
			["Stay open"] = "Restent ouvertes",
			["Close after"] = "Fermer après",
			["Seconds"] = "Secondes",
			["Save"] = "Enregistrer",
			["Turn off"] = "Désactiver",
		} );
		AddTranslations( "de", new Dictionary<string, string> {
			["Auto doors"] = "Automatische Türen",
			["Doors that close behind you"] = "Türen, die sich hinter dir schließen",
			["Doors that close by themselves behind you"] = "Türen, die sich hinter dir von selbst schließen",
			["Your doors close by themselves after {0} s. {1} changes it."] = "Deine Türen schließen sich nach {0} s von selbst. Ändern mit {1}.",
			["{0} to {1}, or {2}"] = "{0} bis {1} oder {2}",
			["Off: your doors stay open"] = "Aus: Deine Türen bleiben offen",
			["Your doors close after {0} s"] = "Deine Türen schließen sich nach {0} s",
			["Doors you open close by themselves."] = "Türen, die du öffnest, schließen sich von selbst.",
			["Your doors"] = "Deine Türen",
			["Stay open"] = "Bleiben offen",
			["Close after"] = "Schließen nach",
			["Seconds"] = "Sekunden",
			["Save"] = "Speichern",
			["Turn off"] = "Ausschalten",
		} );
		AddTranslations( "es", new Dictionary<string, string> {
			["Auto doors"] = "Puertas automáticas",
			["Doors that close behind you"] = "Puertas que se cierran detrás de ti",
			["Doors that close by themselves behind you"] = "Puertas que se cierran solas detrás de ti",
			["Your doors close by themselves after {0} s. {1} changes it."] = "Tus puertas se cierran solas a los {0} s. Cámbialo con {1}.",
			["{0} to {1}, or {2}"] = "{0} a {1}, o {2}",
			["Off: your doors stay open"] = "Desactivado: tus puertas se quedan abiertas",
			["Your doors close after {0} s"] = "Tus puertas se cierran a los {0} s",
			["Doors you open close by themselves."] = "Las puertas que abres se cierran solas.",
			["Your doors"] = "Tus puertas",
			["Stay open"] = "Se quedan abiertas",
			["Close after"] = "Cerrar tras",
			["Seconds"] = "Segundos",
			["Save"] = "Guardar",
			["Turn off"] = "Desactivar",
		} );
		AddTranslations( "it", new Dictionary<string, string> {
			["Auto doors"] = "Porte automatiche",
			["Doors that close behind you"] = "Porte che si chiudono alle tue spalle",
			["Doors that close by themselves behind you"] = "Porte che si chiudono da sole alle tue spalle",
			["Your doors close by themselves after {0} s. {1} changes it."] = "Le tue porte si chiudono da sole dopo {0} s. Per cambiare usa {1}.",
			["{0} to {1}, or {2}"] = "da {0} a {1}, oppure {2}",
			["Off: your doors stay open"] = "Disattivato: le tue porte restano aperte",
			["Your doors close after {0} s"] = "Le tue porte si chiudono dopo {0} s",
			["Doors you open close by themselves."] = "Le porte che apri si chiudono da sole.",
			["Your doors"] = "Le tue porte",
			["Stay open"] = "Restano aperte",
			["Close after"] = "Chiudi dopo",
			["Seconds"] = "Secondi",
			["Save"] = "Salva",
			["Turn off"] = "Disattiva",
		} );
		AddTranslations( "pt", new Dictionary<string, string> {
			["Auto doors"] = "Portas automáticas",
			["Doors that close behind you"] = "Portas que se fecham atrás de você",
			["Doors that close by themselves behind you"] = "Portas que se fecham sozinhas atrás de você",
			["Your doors close by themselves after {0} s. {1} changes it."] = "Suas portas se fecham sozinhas após {0} s. Mude com {1}.",
			["{0} to {1}, or {2}"] = "{0} a {1}, ou {2}",
			["Off: your doors stay open"] = "Desligado: suas portas ficam abertas",
			["Your doors close after {0} s"] = "Suas portas se fecham após {0} s",
			["Doors you open close by themselves."] = "As portas que você abre se fecham sozinhas.",
			["Your doors"] = "Suas portas",
			["Stay open"] = "Ficam abertas",
			["Close after"] = "Fechar após",
			["Seconds"] = "Segundos",
			["Save"] = "Salvar",
			["Turn off"] = "Desligar",
		} );
		AddTranslations( "ru", new Dictionary<string, string> {
			["Auto doors"] = "Автодвери",
			["Doors that close behind you"] = "Двери закрываются за тобой",
			["Doors that close by themselves behind you"] = "Двери сами закрываются за тобой",
			["Your doors close by themselves after {0} s. {1} changes it."] = "Твои двери сами закрываются через {0} с. Изменить: {1}.",
			["{0} to {1}, or {2}"] = "{0} (до {1}) или {2}",
			["Off: your doors stay open"] = "Выключено: двери остаются открытыми",
			["Your doors close after {0} s"] = "Твои двери закрываются через {0} с",
			["Doors you open close by themselves."] = "Двери, которые ты открываешь, закрываются сами.",
			["Your doors"] = "Твои двери",
			["Stay open"] = "Остаются открытыми",
			["Close after"] = "Закрывать через",
			["Seconds"] = "Секунды",
			["Save"] = "Сохранить",
			["Turn off"] = "Выключить",
		} );
		AddTranslations( "pl", new Dictionary<string, string> {
			["Auto doors"] = "Automatyczne drzwi",
			["Doors that close behind you"] = "Drzwi zamykają się za tobą",
			["Doors that close by themselves behind you"] = "Drzwi same zamykają się za tobą",
			["Your doors close by themselves after {0} s. {1} changes it."] = "Twoje drzwi same zamykają się po {0} s. Zmiana: {1}.",
			["{0} to {1}, or {2}"] = "{0} do {1} albo {2}",
			["Off: your doors stay open"] = "Wyłączone: twoje drzwi zostają otwarte",
			["Your doors close after {0} s"] = "Twoje drzwi zamykają się po {0} s",
			["Doors you open close by themselves."] = "Drzwi, które otwierasz, same się zamykają.",
			["Your doors"] = "Twoje drzwi",
			["Stay open"] = "Zostają otwarte",
			["Close after"] = "Zamknij po",
			["Seconds"] = "Sekundy",
			["Save"] = "Zapisz",
			["Turn off"] = "Wyłącz",
		} );
		AddTranslations( "tr", new Dictionary<string, string> {
			["Auto doors"] = "Otomatik kapılar",
			["Doors that close behind you"] = "Arkandan kapanan kapılar",
			["Doors that close by themselves behind you"] = "Arkandan kendiliğinden kapanan kapılar",
			["Your doors close by themselves after {0} s. {1} changes it."] = "Kapıların {0} sn sonra kendiliğinden kapanır. Değiştirmek için: {1}.",
			["{0} to {1}, or {2}"] = "{0} - {1} arası ya da {2}",
			["Off: your doors stay open"] = "Kapalı: kapıların açık kalır",
			["Your doors close after {0} s"] = "Kapıların {0} sn sonra kapanır",
			["Doors you open close by themselves."] = "Açtığın kapılar kendiliğinden kapanır.",
			["Your doors"] = "Kapıların",
			["Stay open"] = "Açık kalsın",
			["Close after"] = "Kapanma süresi",
			["Seconds"] = "Saniye",
			["Save"] = "Kaydet",
			["Turn off"] = "Kapat",
		} );
		AddTranslations( "uk", new Dictionary<string, string> {
			["Auto doors"] = "Автодвері",
			["Doors that close behind you"] = "Двері зачиняються за тобою",
			["Doors that close by themselves behind you"] = "Двері самі зачиняються за тобою",
			["Your doors close by themselves after {0} s. {1} changes it."] = "Твої двері самі зачиняються через {0} с. Змінити: {1}.",
			["{0} to {1}, or {2}"] = "{0} (до {1}) або {2}",
			["Off: your doors stay open"] = "Вимкнено: твої двері лишаються відчиненими",
			["Your doors close after {0} s"] = "Твої двері зачиняються через {0} с",
			["Doors you open close by themselves."] = "Двері, які ти відчиняєш, зачиняються самі.",
			["Your doors"] = "Твої двері",
			["Stay open"] = "Лишаються відчиненими",
			["Close after"] = "Зачиняти через",
			["Seconds"] = "Секунди",
			["Save"] = "Зберегти",
			["Turn off"] = "Вимкнути",
		} );
		Every( 1f, CloseDue );
		Every( 30f, Save );
	}

	public override void OnUnloaded() => Save();

	void Save()
	{
		if ( !_dirty ) return;
		_dirty = false;
		SaveData( _data );
	}

	int Clamp( int seconds ) => Math.Max( Shortest, Math.Min( Longest, seconds ) );
	/// <summary>0: off.</summary>
	int SecondsOf( string steamId )
	{
		var seconds = _data.Seconds.ContainsKey( steamId ) ? _data.Seconds[steamId] : _config.DefaultSeconds;
		return seconds <= 0 ? 0 : Clamp( seconds );
	}

	public override void OnDoorUsed( RustPlayer player, GameObject door, bool open )
	{
		var key = door.Id.ToString();
		var seconds = SecondsOf( player.SteamId );
		// closed by hand, or opened by someone who wants it to stay open
		if ( !open || seconds == 0 ) { _open.Remove( key ); return; }
		_open[key] = new AutoDoorsOpen { Door = door, CloseAt = RealTime.Now + seconds };
		if ( !_config.Hint || _data.Told.Contains( player.SteamId ) ) return;
		_data.Told.Add( player.SteamId );
		_dirty = true;
		Reply( player, T( player, "Your doors close by themselves after {0} s. {1} changes it.", seconds, $"<color={Accent}>/autodoor</color>" ) );
	}

	void CloseDue()
	{
		if ( _open.Count == 0 ) return;
		foreach ( var key in new List<string>( _open.Keys ) )
		{
			var entry = _open[key];
			var gone = entry.Door == null || !entry.Door.IsValid();
			if ( !gone && (RealTime.Now < entry.CloseAt || InDoorway( entry.Door )) ) continue;   // someone in the way: asked again in a second
			_open.Remove( key );
			if ( !gone ) SetDoor( entry.Door, false );   // nothing if it is closed already
		}
	}

	/// <summary>A living player under the frame. A door's origin is its hinge, its leaf runs along its x axis when closed.</summary>
	bool InDoorway( GameObject door )
	{
		var item = PlacedItem( door );
		var width = item != null && item.Title == "Wood Gate" ? 160f : 50f;
		foreach ( var p in Players )
		{
			if ( p.IsDead || p.WorldPosition.Distance( door.WorldPosition ) > width + 60f ) continue;
			var at = door.WorldTransform.PointToLocal( p.WorldPosition );
			if ( at.x > -10f && at.x < width + 10f && Math.Abs( at.y ) < 24f && Math.Abs( at.z ) < 80f ) return true;
		}
		return false;
	}

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		var what = cmd.Arg( 0 );
		if ( what == "" ) { Menu( p ); return; }
		var seconds = 0;
		if ( what == "on" ) seconds = _config.DefaultSeconds > 0 ? Clamp( _config.DefaultSeconds ) : 8;
		else if ( what != "off" )
		{
			if ( !int.TryParse( what, out seconds ) || seconds < Shortest || seconds > Longest ) { Reply( p, T( p, "{0} to {1}, or {2}", $"/autodoor {Shortest}", Longest, "/autodoor off" ) ); return; }
		}
		_data.Seconds[p.SteamId] = seconds;
		if ( !_data.Told.Contains( p.SteamId ) ) _data.Told.Add( p.SteamId );   // they know the command
		_dirty = true;
		Notify( p, new PluginNotice { Id = "set", Title = T( p, "Auto doors" ),
			Text = seconds == 0 ? T( p, "Off: your doors stay open" ) : T( p, "Your doors close after {0} s", seconds ),
			Icon = seconds == 0 ? "door_front" : "timer", Color = Accent, Seconds = 4 } );
	}

	void Menu( RustPlayer p )
	{
		var seconds = SecondsOf( p.SteamId );
		var menu = new PluginMenu { Title = T( p, "Auto doors" ), Icon = "door_front", Color = Accent, Text = T( p, "Doors you open close by themselves." ) };
		menu.Stats.Add( new PluginMenuStat { Label = T( p, "Your doors" ), Value = seconds == 0 ? T( p, "Stay open" ) : $"{seconds} s", Icon = "timer" } );
		menu.Fields.Add( new PluginMenuField { Id = "seconds", Label = T( p, "Close after" ), Hint = T( p, "Seconds" ), Type = "slider", Min = Shortest, Max = Longest, Value = (seconds == 0 ? 8 : seconds).ToString() } );
		menu.Buttons.Add( new PluginMenuButton { Label = T( p, "Save" ), Icon = "check", Command = "/autodoor {seconds}" } );
		if ( seconds > 0 ) menu.Buttons.Add( new PluginMenuButton { Label = T( p, "Turn off" ), Icon = "close", Command = "/autodoor off" } );
		ShowMenu( p, menu );
	}
}
