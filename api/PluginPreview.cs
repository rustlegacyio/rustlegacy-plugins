namespace RustLegacy;

/// <summary>A sign a plugin puts on a prop or in the world (<c>RustPlugin.SetPropSign</c>, <c>SpawnSign</c>).</summary>
public sealed class PluginSign : IThemed
{
	public string Text { get; set; } = "";
	/// <summary>A smaller line under it.</summary>
	public string Note { get; set; } = "";
	/// <summary>As <see cref="PluginNotice.Icon"/>; "": none.</summary>
	public string Icon { get; set; } = "";
	/// <summary>Of that icon, next to the letters: 1 as tall as they are, up to 4.</summary>
	public float IconSize { get; set; } = 1f;
	/// <summary>Its icon and the line under the plate; of the text itself without a plate.</summary>
	public string Color { get; set; } = "#ccff00";
	/// <summary>"plate" (dark, like the game's windows) or "text" (outlined letters alone).</summary>
	public string Style { get; set; } = "plate";
	/// <summary>"above": over the model, turned to each reader; "front": fixed on its front.</summary>
	public string Place { get; set; } = "above";
	/// <summary>Front: degrees from the prop's own yaw to the side that carries it.</summary>
	public float Yaw { get; set; }
	/// <summary>Meters higher (or lower) than its usual place, to its own right, and out from its front.</summary>
	public float Raise { get; set; }
	public float Right { get; set; }
	public float Forward { get; set; }
	/// <summary>Of the plate behind the words, 0 to 1.</summary>
	public float Opacity { get; set; } = 1f;
	/// <summary>A halo of its <see cref="Color"/> around it, 0 to 1.</summary>
	public float Glow { get; set; }
	/// <summary>Without a model: the point is the feet of a person (an NPC), the sign goes over their head or in front of them.</summary>
	public bool Person { get; set; }
	/// <summary>Height of a line in centimeters, 4 to 200.</summary>
	public float Size { get; set; } = 15f;
	/// <summary>How far it is seen, 2 to 200.</summary>
	public float Meters { get; set; } = 25f;
	/// <summary>As <see cref="IThemed"/>.</summary>
	public string Theme { get; set; } = "";
}

/// <summary>A board a plugin puts in the world (<c>RustPlugin.SpawnBoard</c>): a title, then one to four columns of lines side by side. It faces
/// one way and is the same for everybody.</summary>
public sealed class PluginBoard : IThemed
{
	public string Title { get; set; } = "";
	/// <summary>As <see cref="PluginNotice.Icon"/>; "": none.</summary>
	public string Icon { get; set; } = "";
	/// <summary>Its icon, its line under the title and the headings.</summary>
	public string Color { get; set; } = "#ccff00";
	/// <summary>Meters, 1 to 16 and 0.5 to 9: what does not fit is cut.</summary>
	public float Width { get; set; } = 4f;
	public float Height { get; set; } = 2.25f;
	/// <summary>Height of a line in centimeters, 4 to 60; the title is twice as tall.</summary>
	public float Size { get; set; } = 14f;
	/// <summary>How far it is seen, 2 to 200.</summary>
	public float Meters { get; set; } = 60f;
	/// <summary>As <see cref="IThemed"/>.</summary>
	public string Theme { get; set; } = "";
	/// <summary>A poster: a picture over the whole board (a file of the game, or https), the rest at its foot.</summary>
	public string Cover { get; set; } = "";
	/// <summary>A sentence under the title, on as many lines as it takes.</summary>
	public string Text { get; set; } = "";
	/// <summary>Small facts under it, each with its icon.</summary>
	public List<PluginTag> Tags { get; set; } = new();
	public List<PluginBoardColumn> Columns { get; set; } = new();
}

/// <summary>An icon and a few words: "groups" and "1 to 8". On a card, a board, or as a filter of a window.</summary>
public sealed class PluginTag
{
	/// <summary>As <see cref="PluginNotice.Icon"/>.</summary>
	public string Icon { get; set; } = "";
	public string Text { get; set; } = "";
	/// <summary>Of the icon; "": the color of what it is on.</summary>
	public string Color { get; set; } = "";
}

/// <summary>A column of a <see cref="PluginBoard"/>.</summary>
public sealed class PluginBoardColumn
{
	public string Title { get; set; } = "";
	/// <summary>Before its title.</summary>
	public string Icon { get; set; } = "";
	/// <summary>One for each line, before it; fewer: the others have none.</summary>
	public List<string> Icons { get; set; } = new();
	/// <summary>Of those icons, "#rrggbb", one for each line; fewer: the others take the board's. Without an icon: a bar of that color, a legend.</summary>
	public List<string> Colors { get; set; } = new();
	/// <summary>Of what its lines say; "": the usual one.</summary>
	public string Color { get; set; } = "";
	/// <summary>A picture over the whole column, in its proportions (as <see cref="PluginBoard.Cover"/>); "": none.</summary>
	public string Image { get; set; } = "";
	/// <summary>Its share of the board's width, 0.1 to 10: 2 is twice as wide as 1.</summary>
	public float Width { get; set; } = 1f;
	/// <summary>Lines of cells, "Race | 4 players", as <see cref="PluginHudBlock.Rows"/>: the first cell on the left, the others on the right.</summary>
	public List<string> Rows { get; set; } = new();
}

/// <summary>An item that floats over a prop, or alone at its point (<c>RustPlugin.SetPropItem</c>).</summary>
public sealed class PluginFloat
{
	/// <summary>Admin menu name or custom item id.</summary>
	public string Item { get; set; } = "";
	/// <summary>"turn" (the real item, turning), "still" (facing the front) or "icon" (its inventory icon, facing each player). An item
	/// without a model of its own (wood, ammo, clothes) always shows its icon.</summary>
	public string Style { get; set; } = "turn";
	/// <summary>Its longest side in centimeters, 5 to 500.</summary>
	public float Size { get; set; } = 50f;
	/// <summary>Meters higher (or lower) than its usual place, to the prop's right, and out from its front.</summary>
	public float Raise { get; set; }
	public float Right { get; set; }
	public float Forward { get; set; }
	/// <summary>Degrees a second, for "turn".</summary>
	public float Speed { get; set; } = 60f;
}

/// <summary>A model on the person of a <see cref="PluginPreview"/> (<see cref="PluginPreview.Models"/>), with the values of
/// <c>RustPlugin.AttachModel</c>.</summary>
public sealed class PluginPreviewModel
{
	/// <summary>A .vmdl of the game or an addon, a package or mount://.</summary>
	public string Model { get; set; } = "";
	/// <summary>A .vmat over the whole model; "": its own.</summary>
	public string Material { get; set; } = "";
	/// <summary>"#rrggbb", "": none.</summary>
	public string Tint { get; set; } = "";
	/// <summary>"": it follows every bone of the body. A bone name: stuck to that bone as it is.</summary>
	public string Bone { get; set; } = "";
}

/// <summary>The 3D view on the right of a plugin's window (<see cref="PluginMenu.Preview"/>): a model or a person, with a sign or without.</summary>
public sealed class PluginPreview
{
	/// <summary>A model of the game, a package or mount://, as in SpawnProp; "": a person.</summary>
	public string Model { get; set; } = "";
	/// <summary>"Survivor", "Soldier" or "Pilot", as <see cref="PluginBot.Base"/>; "None": nobody, only the sign and the item.</summary>
	public string Body { get; set; } = "";
	/// <summary>A survivor's armor, by item name.</summary>
	public List<string> Wears { get; set; } = new();
	/// <summary>Size of the model, 1: its own.</summary>
	public float Scale { get; set; } = 1f;
	/// <summary>As <see cref="PluginBot.Pose"/> and <see cref="PluginBot.Holds"/>.</summary>
	public string Pose { get; set; } = "";
	public string Holds { get; set; } = "";
	/// <summary>Through the eyes of whoever holds <see cref="Holds"/>: that item alone, as the player sees it in first person, at rest. An item
	/// with nothing to show there (wood, ammo) is seen from outside, as is every small picture (<see cref="PluginMenuField.Pictures"/>).</summary>
	public bool FirstPerson { get; set; }
	/// <summary>On the person's body, as <c>RustPlugin.AttachModel</c> puts them on a player: hair, a beard, a hat. Eight at most.</summary>
	public List<PluginPreviewModel> Models { get; set; } = new();
	public PluginSign Sign { get; set; }
	public PluginFloat Item { get; set; }
	/// <summary>"#rrggbb" of a light on it, "": none.</summary>
	public string Light { get; set; } = "";
}
