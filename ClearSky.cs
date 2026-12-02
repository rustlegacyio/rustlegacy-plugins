// ClearSky: no rain and no storm, a clear sky all the time (for an arena or a build server). The weather is the same for
// the whole island, so this is for the whole server. A shower never starts, and admin RAIN / STORM in the admin menu and
// rl_rain are refused too. Remove ClearSky.cs and the showers come back by themselves.
// It shows the weather of the plugin API: CanChangeWeather refuses a change, SetWeather sets one.
// Install: copy this file into the server's data folder, plugins/ClearSky.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class ClearSky : RustPlugin
{
	// a shower already falling stops at once: dry ground, no fade, for every player
	public override void OnLoaded() => SetWeather( "clear", true );

	public override bool? CanChangeWeather( string next ) => next == "clear" ? null : false;
}
