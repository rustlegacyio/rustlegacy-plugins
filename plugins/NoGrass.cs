// NoGrass: no grass on the island, for anyone, whatever their own graphics options (for an arena: nobody hides in it). Trees
// and bushes stay. Remove NoGrass.cs and the grass comes back by itself.
// It shows SetSetting: a server setting changed while the plugin runs (here rl_grass, also in game settings > Rules).
// Install: copy this file into the server's data folder, plugins/NoGrass.cs.
using RustLegacy;

public class NoGrass : RustPlugin
{
	public override void OnLoaded() => SetSetting( "rl_grass", 0 );
}
