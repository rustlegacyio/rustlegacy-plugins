namespace RustLegacy;

// What the hooks of RustPlugin tell. Promised to plugin authors, as RustPlugin is.

/// <summary>A shot the server accepted (<see cref="RustPlugin.OnShot"/>): one pull of the trigger, whatever the pellets.</summary>
public readonly record struct PlayerShot
{
	/// <summary>Its number, given by the server: never twice the same until it restarts, never 0. The hits (<see cref="RustPlugin.OnShotHit"/>) and
	/// <see cref="DamageInfo.Shot"/> carry it.</summary>
	public int Id { get; init; }
	public ItemDefinition Weapon { get; init; }
	/// <summary>The shooter's eye, and where they aimed (length 1): before the spread of the pellets and the fall of an arrow.</summary>
	public Vector3 Origin { get; init; }
	public Vector3 Direction { get; init; }
	/// <summary><c>Time.Now</c> on the server when it was accepted.</summary>
	public float Time { get; init; }
}

/// <summary>Where a player looks, as it reached the server (<see cref="RustPlugin.OnPlayerLook"/>).</summary>
public readonly record struct PlayerLook
{
	/// <summary>Pitch (positive downwards) and yaw, in degrees.</summary>
	public Angles Eyes { get; init; }
	/// <summary><c>Time.Now</c> on the server when it came in.</summary>
	public float Time { get; init; }
}

/// <summary>Where an object or a building piece is about to be placed (<see cref="RustPlugin.CanPlace"/>): what the server worked out and checked, after
/// the snapping.</summary>
public sealed class BuildSpot
{
	public ItemDefinition Item { get; init; }
	/// <summary>The position and rotation the placed thing will have.</summary>
	public Vector3 Position { get; init; }
	public Rotation Rotation { get; init; }
	/// <summary>The building it joins (<see cref="StructureMaster"/>); null for a first foundation, or an object that is not on a building.</summary>
	public GameObject Building { get; init; }
	/// <summary>What an object is fixed to or stands on, where the game attaches it: a door's doorway, a charge's wall, a box's ceiling. Null otherwise.</summary>
	public GameObject Support { get; init; }
	/// <summary>A building piece on the building's grid, at <see cref="X"/>, <see cref="Level"/>, <see cref="Y"/>: two steps from one foundation to the next,
	/// the odd ones between them, for the walls and the pillars. False: an object, or a piece off the grid.</summary>
	public bool OnGrid { get; init; }
	public int X { get; init; }
	public int Level { get; init; }
	public int Y { get; init; }
}

/// <summary>Items the game just made and tried to store (<see cref="RustPlugin.OnItemsMade"/>).</summary>
public sealed class ItemOutput
{
	/// <summary>What made them: "craft", "fire" (camp fire, furnace), "gather" (ore, wood pile), "tree", "combine" (one item dropped on another), "blood" (the kit).</summary>
	public string How { get; init; }
	/// <summary>The fire, the ore or the tree; the player for the rest.</summary>
	public GameObject Source { get; init; }
	/// <summary>Whose doing it is; null for a fire.</summary>
	public RustPlayer Player { get; init; }
	/// <summary>Where they go: the player's inventory, or the fire's own slots.</summary>
	public ItemContainer Into { get; init; }
	/// <summary>All that was made, with its item and its amount.</summary>
	public ItemStack Stack { get; init; }
	/// <summary>How many went in, and how many found no room.</summary>
	public int Stored { get; init; }
	public int Left => Stack.Amount - Stored;
	/// <summary>A plugin already took charge of what is left.</summary>
	public bool Handled { get; internal set; }
}
