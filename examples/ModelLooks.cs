// ModelLooks: example of models of your own on mobs and players, here with the game's own models so that it works as it is.
// /looks wolf: a small wolf drawn with the bear's model and the bear's animations, at the spot you look at.
// /looks zombies: every zombie of the island gets the mutant bear's skin; again to give them their own back.
// /looks santa: Father Christmas's suit merged on your bones (it follows every move); /looks rock: a rock stuck on your head; /looks off.
// /looks window: a window with a person who wears two models at once (PluginPreview.Models).
// Put your own models in place of these: a package of sbox.game ("org.ident"), a path of your addon or a mount:// path.
// Install: copy this file into the server's data folder, plugins/ModelLooks.cs. It does not come with the game.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class ModelLooks : RustPlugin
{
	public override string Description => "Example: custom models on mobs and players. /looks wolf | zombies | santa | rock | window | off (admins)";

	bool _zombies;

	public override void OnLoaded()
	{
		AddCommand( "looks", OnLooks, "Try custom models on mobs and players", true, "wolf | zombies | santa | rock | window | off" );
		// another model and its own animation names: the base keeps the behaviour, health and sounds
		DefineMob( new PluginMob
		{
			Name = "Bear Cub", Base = "Wolf", Scale = 0.6f, Aggressive = "yes",
			Model = "models/legacy/animal_bear/animal_bear.vmdl",
			Idle = "idle4Legs", Walk = "walk", Run = "run", Attack = "4LegsBiteAttack", Death = "4LegsDeath", Hit = "4LegsGetHit",
		} );
	}

	void OnLooks( ChatCommand cmd )
	{
		var p = cmd.Player;
		switch ( cmd.Arg( 0 ) )
		{
			case "wolf":
				var aim = Aim( p, 30f );
				if ( aim == null ) { Reply( p, "Look at the ground, within 30 m." ); return; }
				SpawnMob( "Bear Cub", aim.Point );
				break;
			case "zombies":
				_zombies = !_zombies;
				// only the look fields count here; null gives the zombies their own model back
				SetMobLook( "Zombie", _zombies ? new PluginMob { Material = "models/legacy/_shared/materials/mutantbear.vmat" } : null );
				Reply( p, _zombies ? "Zombies dressed." : "Zombies as they were." );
				break;
			case "santa":
				// no bone: merged on the player's skeleton, so the model must be made on it
				if ( AttachModel( p, "models/legacy/christmas/santa_suit.vmdl" ) == 0 ) Reply( p, "Refused: see the server console." );
				break;
			case "rock":
				// a bone: stuck to it as it is, a hat or a mask
				AttachModel( p, "models/legacy/held_rock/held_rock.vmdl", tint: "#ff8800", bone: "RustPlayer_Head1" );
				break;
			case "window":
				ShowMenu( p, new PluginMenu
				{
					Title = "Looks",
					Preview = new PluginPreview
					{
						Body = "Survivor", Holds = "M4",
						// the suit has its own head, hands and boots: nothing of the survivor shows through it
						Wears = new List<string> { "Invisible Helmet", "Invisible Vest", "Invisible Pants", "Invisible Boots" },
						Models = new List<PluginPreviewModel>
						{
							new PluginPreviewModel { Model = "models/legacy/christmas/santa_suit.vmdl" },
							new PluginPreviewModel { Model = "models/legacy/held_rock/held_rock.vmdl", Tint = "#ff8800", Bone = "RustPlayer_Head1" },
						},
					},
				} );
				break;
			case "off":
				DetachAll( p );
				break;
			default:
				Reply( p, "Usage: /looks wolf | zombies | santa | rock | window | off" );
				break;
		}
	}
}
