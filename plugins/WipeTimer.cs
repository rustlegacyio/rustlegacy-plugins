// WipeTimer: when the next wipe is. /wipe opens a window with the last wipe, the next one and how far along this one is.
// In the last 24 hours a small countdown sits under the compass (always or never: ShowPill), and everyone is warned 24 h, 6 h,
// 1 h, 10 min and 1 min before. The date is the server's own (rl_next_wipe, rl_wipe_cycle); on a lobby, or to announce
// another one, an admin types /wipe set 2026-12-15 18:00 (UTC). It only tells: this plugin never wipes anything.
// Install: copy this file into the server's data folder, plugins/WipeTimer.cs. Settings: plugins/config/WipeTimer.json.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class WipeTimerConfig
{
	/// <summary>Next wipe, UTC ("2026-12-15 18:00"); empty: the server's own date. /wipe set writes it.</summary>
	public string NextWipe { get; set; } = "";
	/// <summary>The countdown under the compass: always, lastday (the last 24 hours) or never.</summary>
	public string ShowPill { get; set; } = "lastday";
	/// <summary>Everyone is warned this many minutes before the wipe.</summary>
	public List<int> WarnMinutes { get; set; } = new List<int> { 1440, 360, 60, 10, 1 };
}

public class WipeTimer : RustPlugin
{
	const string Accent = "#ffb13c";
	const string Urgent = "#ff5a4d";

	WipeTimerConfig _config;
	/// <summary>What the pill shows now; "": no pill.</summary>
	string _pill = "";
	/// <summary>The date and the seconds left at the last look: a warning goes out when its moment passes between two looks.</summary>
	long _lastNext = -1;
	long _lastLeft;

	public override string Description => "Counts down to the next wipe and warns everyone before it. /wipe";

	public override string TileNote( RustPlayer player ) => Next() > 0 ? "In " + Span( Next() - Now() ) : "";

	public override void OnLoaded()
	{
		_config = LoadConfig<WipeTimerConfig>();
		AddCommand( "wipe", OnCommand, "Last wipe and next wipe", false, "" );
		AddTile( new PluginTile { Label = "Wipe", Command = "/wipe", Icon = "event", Category = "Server", Description = "Last wipe and next wipe" } );
		Tick();
		Every( 5f, Tick );
	}

	public override void OnPlayerConnected( RustPlayer player ) => ShowPill( player );

	/// <summary>Unix seconds. TimeSpan is not available in the script engine: 10,000,000 ticks per second since year 1.</summary>
	long Now() => DateTime.UtcNow.Ticks / 10_000_000 - 62135596800;

	/// <summary>The date of /wipe set, 0 once it has gone by: the server's own counts again.</summary>
	long Own()
	{
		var own = WipeSchedule.ParseUnix( _config.NextWipe );
		return own > Now() ? own : 0;
	}

	/// <summary>Unix seconds of the next wipe, 0 when none is planned (a date gone by is no plan).</summary>
	long Next()
	{
		var next = Own() > 0 ? Own() : ServerConfig.NextWipeUnix;
		return next > Now() ? next : 0;
	}

	/// <summary>Unix seconds of the last wipe, 0 when unknown.</summary>
	long Last()
	{
		var save = Scene.GetAllComponents<WorldSave>().FirstOrDefault();
		return save != null ? save.LastWipe : 0;
	}

	string Span( long seconds )
	{
		if ( seconds >= 86400 ) return $"{seconds / 86400} d {seconds % 86400 / 3600} h";
		if ( seconds >= 3600 ) return $"{seconds / 3600} h {seconds % 3600 / 60:00} min";
		return seconds >= 60 ? $"{seconds / 60} min" : $"{seconds} s";
	}

	/// <summary>"Tue 15 Dec, 18:00 UTC", in English whatever the server's language.</summary>
	string Date( long unix )
	{
		var days = new string[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
		var months = new string[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
		var date = new DateTime( (unix + 62135596800) * 10_000_000 );
		var weekday = (int)((unix / 86400 + 4) % 7);   // 1 January 1970 was a Thursday
		return $"{days[weekday]} {date.Day} {months[date.Month - 1]}, {date.Hour:00}:{date.Minute:00} UTC";
	}

	/// <summary>What goes with the wipe, when the server knows it.</summary>
	string Kind( long next )
	{
		if ( Own() > 0 ) return "";
		var save = Scene.GetAllComponents<WorldSave>().FirstOrDefault();
		var full = WipeSchedule.NextKind( next, ServerConfig.NextWipe, ServerConfig.WipeCycle, save != null ? save.LastWipe : 0 );
		if ( full == null ) return "";
		return full == true ? "Full wipe, blueprints too" : "Map wipe, blueprints stay";
	}

	// ------------------------------------------------------------------ countdown and warnings

	void Tick()
	{
		var next = Next();
		var left = next > 0 ? next - Now() : 0;
		var pill = PillText( next, left );
		if ( pill != _pill )
		{
			_pill = pill;
			foreach ( var p in Players ) ShowPill( p );
		}
		// the same date as before, and a warning's moment in between: after a restart nothing is said twice
		if ( next > 0 && next == _lastNext )
		{
			var due = 0;
			foreach ( var minutes in _config.WarnMinutes )
				if ( _lastLeft > minutes * 60L && left <= minutes * 60L && (due == 0 || minutes < due) ) due = minutes;
			if ( due > 0 ) Warn( next, due );
		}
		_lastNext = next;
		_lastLeft = left;
	}

	/// <summary>In the last hour the players' games count by themselves: the text only holds the date it counts to.</summary>
	string PillText( long next, long left )
	{
		if ( next == 0 || _config.ShowPill == "never" || (_config.ShowPill != "always" && left > 86400) ) return "";
		return left <= 3600 ? $"count {next}" : $"Wipe in <b>{Span( left )}</b>";
	}

	void ShowPill( RustPlayer p )
	{
		if ( _pill == "" ) { RemoveHud( p, "wipe" ); return; }
		var block = new PluginHudBlock { X = 50, Y = 9, Look = "pill", Row = true, Icon = "timer", IconSize = 20, Color = Accent, Text = _pill };
		if ( _pill.StartsWith( "count " ) )
		{
			var left = Next() - Now();
			if ( left <= 0 ) return;
			block.Text = "Wipe in <b>{time}</b>";
			block.Color = Urgent;
			block.Countdown = left;
		}
		SetHud( p, "wipe", block );
	}

	void Warn( long next, int minutes )
	{
		var kind = Kind( next );
		var time = minutes % 60 == 0 ? (minutes == 60 ? "1 hour" : $"{minutes / 60} hours") : minutes == 1 ? "1 minute" : $"{minutes} minutes";
		NotifyAll( new PluginNotice { Id = "warn", Style = "banner", Place = "top", Title = $"Wipe in {time}", Text = kind != "" ? kind : Date( next ),
			Icon = "timer", Color = minutes <= 60 ? Urgent : Accent, Seconds = 8, Sound = minutes <= 10 ? "plugin_siren" : "plugin_start" } );
	}

	// ------------------------------------------------------------------ /wipe

	void OnCommand( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Arg( 0 ) != "set" ) { Menu( p ); return; }
		if ( !IsAdmin( p ) ) { Reply( p, "Admins only." ); return; }
		var text = cmd.Arg( 1 ) + (cmd.Arg( 2 ) != "" ? " " + cmd.Arg( 2 ) : "");
		if ( text != "off" && WipeSchedule.ParseUnix( text ) <= Now() ) { Reply( p, "/wipe set 2026-12-15 18:00 (UTC, to come), or /wipe set off for the server's own date." ); return; }
		_config.NextWipe = text == "off" ? "" : text;
		SaveConfig( _config );
		Tick();
		Menu( p );
	}

	void Menu( RustPlayer p )
	{
		var now = Now();
		var next = Next();
		var last = Last();
		var menu = new PluginMenu { Title = "Wipe", Icon = "event", Color = Accent };
		menu.Stats.Add( new PluginMenuStat { Label = "Last wipe", Value = last > 0 ? $"{Span( Math.Max( 0, now - last ) )} ago" : "Unknown", Icon = "history" } );
		menu.Stats.Add( new PluginMenuStat { Label = "Next wipe", Value = next > 0 ? Span( next - now ) : "Not planned", Icon = "timer", Color = next > 0 && next - now <= 3600 ? Urgent : "" } );
		if ( next > 0 && last > 0 ) menu.Stats.Add( new PluginMenuStat { Label = "Between wipes", Value = (next - last + 43200) / 86400 <= 1 ? "1 day" : $"{(next - last + 43200) / 86400} days", Icon = "date_range" } );
		if ( last > 0 ) menu.Buttons.Add( new PluginMenuButton { Label = Date( last ), Description = "Date of the last wipe", Icon = "history" } );
		if ( next > 0 )
		{
			var kind = Kind( next );
			var row = new PluginMenuButton { Label = Date( next ), Description = "Next wipe" + (kind != "" ? $" · {kind}" : ""), Icon = "event" };
			if ( last > 0 && next > last )
			{
				row.Bar = (float)(now - last) / (next - last);
				row.Note = $"{(int)(row.Bar * 100f)}%";
			}
			menu.Buttons.Add( row );
		}
		if ( IsAdmin( p ) ) menu.Footer = "Admins: /wipe set 2026-12-15 18:00 (UTC), /wipe set off";
		ShowMenu( p, menu );
	}
}
