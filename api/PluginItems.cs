namespace RustLegacy;

/// <summary>A custom item a server plugin defines (<see cref="RustPlugin.DefineItem"/>), sent to every player as JSON.</summary>
public sealed class PluginItem
{
	/// <summary>Unique and stable id ("golden_m4"): it is what world saves keep. Prefix it with your plugin's name.</summary>
	public string Id { get; set; } = "";
	/// <summary>The game item it is made from ("M4"): its model, its rules, its sounds. Plugins cannot add new kinds of item.</summary>
	public string Base { get; set; } = "";
	/// <summary>The name players see. When a game item has the same name, only <see cref="Id"/> finds this one.</summary>
	public string Title { get; set; } = "";
	public string Description { get; set; } = "";
	/// <summary>An https image (<see cref="RichChat.ImageHosts"/>), a picture of the game or of an addon ("ui/my_addon/gun.png") or a game item's name
	/// whose icon to borrow; empty: the base's.</summary>
	public string Icon { get; set; } = "";
	/// <summary>Its color, "#rrggbb": tints its icon and frames it, colors its name and tints its model in hand. Empty: none.</summary>
	public string Tint { get; set; } = "";
	/// <summary>Paint its model in hand all in <see cref="Tint"/> (a golden gun), instead of only tinting it: a tint barely shows
	/// on a dark model.</summary>
	public bool PaintModel { get; set; }
	/// <summary>What its model is made of, in hand and worn: "gold", "diamond", "rust", "molten"... (<see cref="VariantPaint.Materials"/>),
	/// whatever its <see cref="Tint"/>; or "legacy": a cloud model's own textures, drawn like the game's guns (<see cref="LegacyLook"/>). Wins over <see cref="PaintModel"/> and <see cref="Dye"/>. Empty: the base's.</summary>
	public string Material { get; set; } = "";
	/// <summary>Armor: the color its cloth is dyed in, "#rrggbb", whatever the base's own (a tint turns a red hoodie black, never blue); its folds
	/// stay. On the body and the first-person sleeve, not its icon nor its name. Empty: none.</summary>
	public string Dye { get; set; } = "";
	/// <summary>For a blueprint (Base "M4 Blueprint"): the item whose plugin recipe it teaches, a custom item by its id. Empty: the base's.</summary>
	public string Teaches { get; set; } = "";
	/// <summary>An https image (<see cref="RichChat.ImageHosts"/>) that replaces the color texture of its model in first person: a
	/// repaint of the base's own texture, whose layout it must follow. Several addresses separated by spaces: the frames of an
	/// animation (<see cref="TextureFps"/>). Wins over <see cref="PaintModel"/>. Empty: none.</summary>
	public string Texture { get; set; } = "";
	/// <summary>The same for the model the others see in its hand, which has its own texture and layout.</summary>
	public string WorldTexture { get; set; } = "";
	/// <summary>Frames per second of an animated <see cref="Texture"/> and <see cref="WorldTexture"/>.</summary>
	public float TextureFps { get; set; } = 8f;
	/// <summary>The trail of its shots, seen by everyone: "#rrggbb" colors it, "none" hides it. Empty: the game's.</summary>
	public string Tracer { get; set; } = "";
	/// <summary>Its thickness and its length, times the game's: 0.1 to 10, and 0.1 to 4.</summary>
	public float TracerSize { get; set; } = 1f;
	public float TracerLength { get; set; } = 1f;
	/// <summary>The crosshair while it is in hand, whatever the player's options; null: the player's own.</summary>
	public PluginCrosshair Crosshair { get; set; }
	/// <summary>Values changed from the base, by property name: "Damage", "MaxStack", "ClipSize", "FireRate", "Spread"...</summary>
	public Dictionary<string, float> Stats { get; set; } = new();
	/// <summary>A deployable's or a building piece's model once placed: a model package of the s&amp;box cloud or a model path of the game; empty: the
	/// base's. Not doors or window bars, whose frame fits the base model. A deployable's collision is the model's bounding box, a piece's
	/// is the model's own shape (a box when it has none).</summary>
	public string Model { get; set; } = "";
	/// <summary>A deployable's action in the use menu (E), "Open shop": it calls the plugins' OnDeployableUse. Empty: none.</summary>
	public string UseLabel { get; set; } = "";
	/// <summary>A deployable's light once placed, "#rrggbb" (a lantern), or the lamp of a helmet, which the flashlight key switches
	/// (<see cref="WeaponModEffects"/>): every machine lights it. Empty: none.</summary>
	public string Light { get; set; } = "";
	/// <summary>Reach of a placed light in meters, 1 to 30.</summary>
	public float LightRadius { get; set; } = 6f;
	/// <summary>Right click zooms to this field of view in degrees (binoculars), whatever the base; the item hides while zoomed
	/// in. 0: the base's own aiming.</summary>
	public float Zoom { get; set; }

	/// <summary>The game item it shoots instead of the base's ("Shotgun Shells" on an M4 with "Pellets"). Empty: the base's.</summary>
	public string Ammo { get; set; } = "";
	/// <summary>Always silenced, like a gun with the game's silencer: its "fire" sound carries less far, bots hear it less, no flash.</summary>
	public bool Silenced { get; set; }
	/// <summary>A weapon's own model in first person (with its arms: the Legacy ones are part of each view model): a model package
	/// of the s&amp;box cloud, a model path (the game's or an addon's) or a mount:// path. Empty: the base's. Nothing shows until
	/// it is loaded.</summary>
	public string ViewModel { get; set; } = "";
	/// <summary>The model the others see in its hand. Empty: the base's.</summary>
	public string WorldModel { get; set; } = "";
	/// <summary><see cref="ViewModel"/> and <see cref="WorldModel"/> are built on the base's own skeletons: the base's arms, animations, place in
	/// the hands and barrel aiming are kept. <see cref="Sight"/>, <see cref="Muzzle"/> and <see cref="HeldMuzzle"/> are then points in their bone's own frame.</summary>
	public bool BaseRig { get; set; }
	/// <summary>With <see cref="BaseRig"/>: the barrel tip of <see cref="WorldModel"/>, "x,y,z" in that model, where the others see the flash. Empty: the base's.</summary>
	public string HeldMuzzle { get; set; } = "";
	/// <summary>The view model's animations by role: "deploy", "idle", "fire", "reload", and "aim" / "aimfire" played while aiming
	/// (a model whose own animations bring its sights to the eye, as Rust's do), to the model's own animation names. "fire2" and "fire3":
	/// played in turn with "fire". "dryfire": the trigger pulled on an empty magazine. A missing one: the game's computed motion.</summary>
	public Dictionary<string, string> Sequences { get; set; } = new();
	/// <summary>Where the eye goes when aiming, "bone x,y,z": a point in the view model's own coordinates (as it is modeled, the
	/// weapon pointing along +x), which then follows that bone's animation. Empty: no aiming through the sights.</summary>
	public string Sight { get; set; } = "";
	/// <summary>The muzzle (flash, tracers), "bone x,y,z" like <see cref="Sight"/>.</summary>
	public string Muzzle { get; set; } = "";
	/// <summary>Where the view model sits in front of the camera, "x,y,z" (forward, left, up, in inches), and its turn "pitch,yaw,roll".</summary>
	public string ViewOffset { get; set; } = "";
	public string ViewAngles { get; set; } = "";
	/// <summary>The held model on the hand the others see: "x,y,z" offset, "pitch,yaw,roll" turn and a scale (a model of another
	/// game is often bigger and lies along another axis than Legacy's).</summary>
	public string WorldOffset { get; set; } = "";
	public string WorldAngles { get; set; } = "";
	public float WorldScale { get; set; } = 1f;
	/// <summary>Its sounds by role: "fire", "reload", "deploy", "dryfire" to a sound package, a .sound path or a game sound key.</summary>
	public Dictionary<string, string> Sounds { get; set; } = new();
}

/// <summary>
/// Colors a plugin item's model in hand (<see cref="ItemDefinition.VariantTint"/>): either the renderer's tint, or, with
/// <see cref="ItemDefinition.VariantPaint"/>, a copy of each material with a white color texture and the item's color as
/// legacy_lit's g_flTintColor, plus a matching shine (a black M4 cannot be tinted gold). With a texture of its own
/// (<see cref="PluginItem.Texture"/>), a copy whose color texture is that image, downloaded by each player; with several
/// images, <see cref="SkinAnimator"/> cycles them on that one shared copy. Hands keep their own material.
/// </summary>
public static class VariantPaint
{
	/// <summary>A single image: as big as the biggest template (the Bolt Action Rifle's, 4096 × 2048), a bigger one would only
	/// cost every player memory.</summary>
	public const int MaxSize = 4096;
	public const int MaxPixels = 8 * 1024 * 1024;
	/// <summary>An animation: 16 frames, 4 megapixels in all (16 frames of 512 px, or 4 of 1024), about 16 MB per player.</summary>
	public const int MaxFrames = 16;
	public const int MaxAnimationPixels = 4 * 1024 * 1024;

	/// <summary>How legacy_shine.shader draws a material: the SHINE_* of legacy_shine_patterns.hlsl, same order
	/// (tools/tests/test_skin_materials.py).</summary>
	public enum Pattern { Metal, Gem, Rust, Camo, Carbon, Damascus, Oil, Frost, Molten, NightSky, Radioactive, Blueprint }

	/// <summary>A material of <see cref="PluginItem.Material"/>: its pattern and the colors it draws with, as shown on screen (gamma).
	/// <paramref name="A"/>: what a metal reflects, a gem's body, else the pattern's ground.</summary>
	public readonly record struct Look( Pattern Pattern, Vector3 A, Vector3 B = default, Vector3 C = default );

	/// <summary>The materials of <see cref="PluginItem.Material"/>. legacy_shine.shader draws them, on every machine.</summary>
	public static readonly IReadOnlyDictionary<string, Look> Materials = new Dictionary<string, Look>( StringComparer.OrdinalIgnoreCase )
	{
		["gold"] = new( Pattern.Metal, new Vector3( 1f, 0.76f, 0.30f ) ),
		["silver"] = new( Pattern.Metal, new Vector3( 0.93f, 0.94f, 0.96f ) ),
		["copper"] = new( Pattern.Metal, new Vector3( 0.96f, 0.60f, 0.42f ) ),
		["diamond"] = new( Pattern.Gem, new Vector3( 0.72f, 0.90f, 1f ) ),
		["rust"] = new( Pattern.Rust, Rgb( 0x3a221a ), Rgb( 0x703f25 ), Rgb( 0xa06b3a ) ),
		["forest"] = new( Pattern.Camo, Rgb( 0x465a2e ), Rgb( 0x573f28 ), Rgb( 0x958b60 ) ),
		["desert"] = new( Pattern.Camo, Rgb( 0xa08863 ), Rgb( 0x715539 ), Rgb( 0xb7a681 ) ),
		["snow"] = new( Pattern.Camo, Rgb( 0xc3cace ), Rgb( 0x8e9aa2 ), Rgb( 0xdfe3e5 ) ),
		["carbon"] = new( Pattern.Carbon, Rgb( 0x0c0e11 ), Rgb( 0xa3adb9 ) ),
		["damascus"] = new( Pattern.Damascus, Rgb( 0x63676e ), Rgb( 0xb6bbc2 ) ),
		["oil"] = new( Pattern.Oil, Rgb( 0x17171c ), Rgb( 0xf2e6ff ) ),
		["frost"] = new( Pattern.Frost, Rgb( 0xa3bccd ), Rgb( 0x4b7ca6 ) ),
		["molten"] = new( Pattern.Molten, Rgb( 0x2b2523 ), Rgb( 0xff5a12 ), Rgb( 0xffe27a ) ),
		["nightsky"] = new( Pattern.NightSky, Rgb( 0x080a18 ), Rgb( 0x4b35c4 ), Rgb( 0x1c86b0 ) ),
		["radioactive"] = new( Pattern.Radioactive, Rgb( 0x23281f ), Rgb( 0x5ee61c ), Rgb( 0xd8ff8c ) ),
		["blueprint"] = new( Pattern.Blueprint, Rgb( 0x1c4d94 ), Rgb( 0xdcecff ), Rgb( 0x8cc4ff ) ),
	};

	static Vector3 Rgb( int hex ) => new( (hex >> 16) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f );

	sealed class Animation { public Material Material; public Texture[] Frames; public float Fps; public int Shown; }

	static readonly Dictionary<(string, Color, string), Material> _painted = new();
	static readonly List<Animation> _animations = new();
	/// <summary>Skins whose picture did not come, and when to ask for it again: a cut of a few seconds must not last until the game closes.</summary>
	static readonly Dictionary<Material, RealTimeUntil> _failed = new();
	/// <summary>Pictures ready to go on their material, at the start of the next frame (<see cref="Animate"/>): what follows an await can run while
	/// the engine waits in the middle of a drawing, where it refuses them and the item kept its plain look.</summary>
	static readonly List<Action> _arrived = new();

	/// <summary>Another server: its skins are its own, those of the one before free their pictures.</summary>
	internal static void Leave()
	{
		_painted.Clear();
		_animations.Clear();
		_arrived.Clear();
		_failed.Clear();
		_legacy.Clear();
		ItemVariants.RetryModels();
	}

	/// <summary>Takes every <c>Materials.SetOverride</c> off a reused renderer. The engine's ClearMaterialOverrides and
	/// ClearOverrides leave them, even past a change of model: a golden M4 gilded all that was held after it (spencer, 07/12).</summary>
	internal static void Clear( ModelRenderer renderer )
	{
		// past the model's own count: the one before may have had more
		for ( var i = 0; i < Math.Max( 32, renderer.Materials.Count ); i++ )
			if ( renderer.Materials.GetOverride( i ) is not null ) renderer.Materials.SetOverride( i, null );
	}

	/// <summary>A material of its own with <paramref name="source"/>'s look, to repaint. Not CreateCopy: the engine draws a copy and
	/// its source with the values of either one when both are on screen, so a golden vest gilded the plain vests next to it, or
	/// turned black (07/12, side by side).</summary>
	internal static Material Copy( Material source, string name )
	{
		// shortcut: opaque legacy_lit only, as VehicleCondition.Lit; an alpha-tested or cloud material keeps the engine's copy
		if ( source.Shader?.ResourcePath?.Contains( "legacy_lit", StringComparison.OrdinalIgnoreCase ) != true || source.GetFeature( "F_ALPHA_TEST" ) != 0 )
			return source.CreateCopy( name );
		var copy = Material.Create( name, "shaders/legacy_lit.shader" );
		foreach ( var texture in new[] { "g_tColor", "g_tNormal", "g_tRma" } )
			if ( source.GetTexture( texture ) is { } t ) copy.Set( texture, t );
		// a made material's parameters start at 0, not the shader's defaults
		copy.Set( "g_flTintColor", source.GetColor( "g_flTintColor" ) );
		copy.Set( "g_vLegacySpecColor", (Vector3)source.GetVector4( "g_vLegacySpecColor" ) );
		foreach ( var value in new[] { "g_flLegacyShininess", "g_flLegacyNoContactShadows", "g_flLegacyWearScale", "g_flLegacyNormalRG", "g_flLegacyWettableMaterial" } )
			copy.Set( value, source.GetVector4( value ).x );
		return copy;
	}

	/// <param name="firstPerson">The viewmodel: its hands keep their material, and it takes <see cref="ItemDefinition.VariantTexture"/>.</param>
	public static void Apply( ModelRenderer renderer, ItemDefinition def, bool firstPerson )
	{
		if ( !renderer.IsValid() || renderer.Model is null ) return;
		Clear( renderer );
		var tint = def?.VariantTint;
		var texture = firstPerson ? def?.VariantTexture : def?.VariantWorldTexture;
		var fps = def?.VariantTextureFps ?? 0f;
		var shine = texture is null ? def?.VariantMaterial : null;
		if ( texture is not null || shine is not null ) tint = Color.White;   // the image as drawn, not multiplied by the item's color
		else if ( tint is null || !def.VariantPaint )
		{
			renderer.Tint = tint ?? Color.White;
			return;
		}
		renderer.Tint = Color.White;
		var i = 0;
		Material skin = null;
		foreach ( var mat in renderer.Model.Materials )
		{
			if ( Paintable( mat, firstPerson ) )
			{
				// a skin goes on the model's first own material only, the one tools/skin_templates.py exports (a flare's cap,
				// a pipe shotgun's shell keep theirs), and on the M4's magazine, which shares that texture; the arms get their own
				// from PlayerTools.UpdateArms
				if ( texture is null ) renderer.Materials.SetOverride( i, shine is null ? Painted( mat, tint.Value ) : Made( mat, shine ) );
				else if ( skin is null && !IsArms( mat ) ) renderer.Materials.SetOverride( i, skin = Painted( mat, tint.Value, texture, fps ) );
				else if ( skin is not null && SharesSkin( mat ) ) renderer.Materials.SetOverride( i, skin );
			}
			i++;
		}
	}

	// the hands keep their material whatever the gun is made of: a cloud model's draws its skin color itself (skin.shader), another shader shows them white
	static bool Paintable( Material mat, bool firstPerson ) =>
		mat is not null && !(firstPerson && (mat.ResourcePath.Contains( "hand", StringComparison.OrdinalIgnoreCase ) || IsArms( mat )));

	/// <summary>A material of the item itself, not of the arms that hold it: the first one of a model takes the skin.</summary>
	internal static bool TakesSkin( Material mat, bool firstPerson ) => Paintable( mat, firstPerson ) && !IsArms( mat );

	/// <summary>The M4's magazine wears the gun's own texture, so its skin too.</summary>
	internal static bool SharesSkin( Material mat ) => mat.ResourcePath.Contains( "_shared/materials/m4_magazine", StringComparison.OrdinalIgnoreCase );

	/// <summary>A plugin armor's look for the material of the piece it is worn as (<see cref="PlayerBody.PaintArmor"/>): its skin,
	/// else its Material, else its color painted all over (PaintModel), else the texture tinted by its color; null when it changes nothing.</summary>
	public static Material ForArmor( Material source, ItemDefinition def )
	{
		if ( def.VariantTexture is { } texture ) return Painted( source, Color.White, texture, def.VariantTextureFps );
		if ( def.VariantMaterial is { } shine ) return Made( source, shine );
		if ( def.VariantDye is { } dye ) return Dyed( source, dye );
		if ( def.VariantTint is not { } tint ) return null;
		return def.VariantPaint ? Painted( source, tint ) : Tinted( source, tint );
	}

	/// <summary>The other <see cref="PluginItem.Material"/>, "legacy": not one of <see cref="Materials"/>, it paints nothing.</summary>
	public const string LegacyMaterial = "legacy";

	static Material Made( Material source, string name ) => name == LegacyMaterial ? AsLegacy( source ) : Shiny( source, name );

	static readonly Dictionary<string, (Material Source, Material Made)> _legacy = new();
	static LegacyLook _look = LegacyLook.Default;

	/// <summary>Tries other values of the Legacy look on this machine, at once on every gun that wears it (docs/armes-nouvelles.md).</summary>
	public static void TuneLegacy( LegacyLook look )
	{
		_look = look;
		foreach ( var (source, made) in _legacy.Values ) DressLegacy( source, made );
	}

	/// <summary>A cloud model's material drawn by legacy_lit, the shader of the game's own guns, with its own color and normal textures.
	/// shortcut: its ambient occlusion is left out (legacy_lit reads it from g_tRma, the cloud keeps it in a texture of its own), pack the two
	/// if the creases look flat.</summary>
	static Material AsLegacy( Material source )
	{
		if ( _legacy.TryGetValue( source.ResourcePath, out var known ) ) return known.Made;
		if ( source.Shader?.ResourcePath?.Contains( "legacy_lit", StringComparison.OrdinalIgnoreCase ) == true
			|| source.GetFeature( "F_ALPHA_TEST" ) != 0 || source.GetFeature( "F_TRANSLUCENT" ) != 0 ) return source;
		var made = Material.Create( $"{source.ResourcePath}_legacy", "shaders/legacy_lit.shader" );
		made.Set( "g_tColor", source.GetTexture( "g_tColor" ) ?? Texture.White );
		made.Set( "g_tNormal", source.GetTexture( "g_tNormal" ) ?? FlatNormal );
		made.Set( "g_flLegacyNormalRG", 1f );   // packed the engine's way
		made.Set( "g_flLegacyWearScale", 1f );   // a worn gun loses its shine, like the game's
		_legacy[source.ResourcePath] = (source, made);
		DressLegacy( source, made );
		return made;
	}

	static void DressLegacy( Material source, Material made )
	{
		made.Set( "g_flTintColor", new Color( _look.Brightness, _look.Brightness, _look.Brightness ) );
		made.Set( "g_vLegacySpecColor", Vector3.One * _look.Specular );
		made.Set( "g_flLegacyShininess", _look.Shininess );
		made.Set( "g_tRma", Texture.Create( 1, 1 ).WithData( new byte[] { (byte)(Math.Clamp( _look.Roughness, 0f, 1f ) * 255f), 0, 255, 255 } ).Finish() );
		if ( source.GetTexture( "g_tColor" ) is not { } color ) return;
		// 1024 px: the size of the game's own gun textures (m4_color.png)
		var mip = 0;
		while ( mip < color.Mips - 1 && Math.Max( color.Width, color.Height ) >> mip > 1024 ) mip++;
		_ = RepaintInto( made, color, mip, ( p, light, mean ) => new Color32( _look.Mute( p.r, light, mean ), _look.Mute( p.g, light, mean ), _look.Mute( p.b, light, mean ), 255 ) );
	}

	/// <summary>The piece in one of the <see cref="Materials"/>: its own normal map and, but on a gem, the grooves its texture draws.</summary>
	static Material Shiny( Material source, string name )
	{
		var key = (source.ResourcePath, Color.White, name);
		if ( _painted.TryGetValue( key, out var known ) ) return known;
		var look = Materials[name];
		// shortcut: opaque only; a see-through or glowing part of a cloud model is painted that color, give legacy_shine their
		// features if one ever needs it
		if ( source.GetFeature( "F_ALPHA_TEST" ) != 0 || source.GetFeature( "F_TRANSLUCENT" ) != 0 || source.GetFeature( "F_SELF_ILLUM" ) != 0 )
			return _painted[key] = Painted( source, new Color( look.A.x, look.A.y, look.A.z ) );
		var legacy = source.Shader?.ResourcePath?.Contains( "legacy_lit", StringComparison.OrdinalIgnoreCase ) == true;
		var copy = Material.Create( $"{source.ResourcePath}_{name}", "shaders/legacy_shine.shader" );
		// a texture left unset is the engine's checkerboard, a value left unset 0
		copy.Set( "g_tColor", source.GetTexture( "g_tColor" ) ?? Texture.White );
		copy.Set( "g_tNormal", source.GetTexture( "g_tNormal" ) ?? FlatNormal );
		copy.Set( "g_tRma", (legacy ? source.GetTexture( "g_tRma" ) : null) ?? Texture.White );
		copy.Set( "g_flLegacyNormalRG", legacy ? source.GetVector4( "g_flLegacyNormalRG" ).x : 1f );   // a cloud model's normal is packed the engine's way
		copy.Set( "g_flTintColor", Color.White );
		copy.Set( "g_vShineColor", look.A );
		copy.Set( "g_vShineColor2", look.B );
		copy.Set( "g_vShineColor3", look.C );
		copy.Set( "g_flShinePattern", (float)look.Pattern );
		return _painted[key] = copy;
	}

	static Texture _flatNormal;
	static Texture FlatNormal => _flatNormal ??= Texture.Create( 1, 1 ).WithData( new byte[] { 128, 128, 255, 255 } ).Finish();

	/// <summary>A copy of the material that keeps its texture, multiplied by <paramref name="tint"/> (dyed cloth).</summary>
	internal static Material Tinted( Material source, Color tint )
	{
		var key = (source.ResourcePath, tint, "tint");
		if ( _painted.TryGetValue( key, out var known ) ) return known;
		var copy = Copy( source, $"{source.ResourcePath}_tint_{tint.Hex}" );
		copy.Set( "g_flTintColor", tint );
		return _painted[key] = copy;
	}

	/// <summary>A copy of the material whose texture keeps its light and dark only, <paramref name="color"/> on average (<see cref="PluginItem.Dye"/>).</summary>
	internal static Material Dyed( Material source, Color color )
	{
		var key = (source.ResourcePath + source.Name, color, "dye");
		if ( _painted.TryGetValue( key, out var known ) ) return known;
		if ( source.GetTexture( "g_tColor" ) is not { } cloth ) return source;
		var copy = Copy( source, $"{source.ResourcePath}_dye_{color.Hex}" );
		copy.Set( "g_flTintColor", Color.White );   // the Kevlar vest is a light shirt tinted black
		// mip 1: 512 px is enough for a sleeve
		_ = RepaintInto( copy, cloth, cloth.Mips > 1 ? 1 : 0, ( p, light, mean ) =>
		{
			var lit = light / mean * 255f;
			return new Color32( Byte( color.r * lit ), Byte( color.g * lit ), Byte( color.b * lit ), p.a );
		} );
		return _painted[key] = copy;
	}

	static byte Byte( float value ) => (byte)Math.Clamp( value, 0f, 255f );

	/// <summary>Gives <paramref name="copy"/> the texture <paramref name="cloth"/> repainted pixel by pixel (the pixel, its light, the texture's mean
	/// light): what the texture streaming has loaded so far, then again as the finer mips arrive. GetPixels answers the loaded size, not
	/// Width x Height (an Arena's Kevlar, never drawn before, threw here on 08/12).</summary>
	static async System.Threading.Tasks.Task RepaintInto( Material copy, Texture cloth, int mip, Func<Color32, float, float, Color32> paint )
	{
		if ( Application.IsDedicatedServer ) return;   // no graphics card to read the pixels from, and nobody looks
		static float Light( Color32 c ) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
		var (width, height, done) = (Math.Max( 1, cloth.Width >> mip ), Math.Max( 1, cloth.Height >> mip ), 0);
		string error = null;
		for ( var tries = 0; tries < 20 && done < width * height; tries++ )
		{
			if ( tries > 0 ) await GameTask.DelayRealtime( 500 );
			if ( !cloth.IsValid() ) return;
			cloth.MarkUsed( 2048 );
			Color32[] pixels;
			try { pixels = cloth.GetPixels( mip ); }
			catch ( Exception e ) { error = e.Message; continue; }   // not readable yet: the picture is still on its way
			if ( pixels.Length <= done ) continue;
			done = pixels.Length;
			var small = 0;
			while ( (width >> small) * (height >> small) > done ) small++;
			if ( (width >> small) * (height >> small) != done ) continue;
			var bytes = new byte[done * 4];
			// up to a million pixels: on the main thread the game froze when the item was first shown
			await GameTask.RunInThreadAsync( () =>
			{
				var mean = MathF.Max( 1f, pixels.Average( Light ) );
				for ( var i = 0; i < done; i++ )
				{
					var p = paint( pixels[i], Light( pixels[i] ), mean );
					(bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2], bytes[i * 4 + 3]) = (p.r, p.g, p.b, p.a);
				}
			} );
			_arrived.Add( () => copy.Set( "g_tColor", Texture.Create( width >> small, height >> small ).WithData( bytes ).WithMips().Finish() ) );
		}
		if ( done == 0 && error is not null ) Log.Warning( $"[Plugins] repaint: {error}" );
	}

	/// <summary>The first-person arms (fpsarms) and the sleeves worn over them (arms_fps_*): PlayerTools.UpdateArms dresses them,
	/// a skin or a paint never does.</summary>
	internal static bool IsArms( Material mat ) => mat.ResourcePath.Contains( "fpsarms", StringComparison.OrdinalIgnoreCase )
		|| mat.ResourcePath.Contains( "arms_fps", StringComparison.OrdinalIgnoreCase );

	internal static Material Painted( Material source, Color color, string texture = null, float fps = 0f )
	{
		var key = (source.ResourcePath, color, texture is null ? null : $"{texture}@{fps}");
		if ( _painted.TryGetValue( key, out var known ) )
		{
			if ( texture is not null && _failed.TryGetValue( known, out var again ) && again && _failed.Remove( known ) ) _ = LoadInto( known, texture.Split( ' ' ), fps );
			return known;
		}
		if ( texture is not null )
		{
			// keeps the base's look until the images arrive, then every renderer sharing this copy shows them
			var skin = Copy( source, $"{source.ResourcePath}_skin_{ItemVariants.IdOf( key.Item3 ):x8}" );
			_ = LoadInto( skin, texture.Split( ' ' ), fps );
			return _painted[key] = skin;
		}
		var copy = Copy( source, $"{source.ResourcePath}_paint_{color.Hex}" );
		copy.Set( "g_tColor", Texture.White );
		copy.Set( "g_flTintColor", color );
		copy.Set( "g_vLegacySpecColor", color );
		copy.Set( "g_flLegacyShininess", 0.3f );
		return _painted[key] = copy;
	}

	static async System.Threading.Tasks.Task LoadInto( Material material, string[] urls, float fps )
	{
		if ( Application.IsDedicatedServer ) return;
		var frames = new Texture[urls.Length];
		long pixels = 0;
		for ( var i = 0; i < urls.Length; i++ )
		{
			// a repeated address (an animation played back and forth) is loaded and counted once
			var first = Array.IndexOf( urls, urls[i] );
			if ( first < i ) { frames[i] = frames[first]; continue; }
			try { frames[i] = await Texture.LoadAsync( urls[i], false ); }
			catch ( Exception e ) { Log.Warning( $"[Plugins] item texture {urls[i]}: {e.Message}" ); }
			// a download that failed is a valid picture of 1 x 1, black and transparent
			var size = !PluginPictures.Came( frames[i] ) ? 0L : (long)frames[i].Width * frames[i].Height;
			if ( size == 0 ) _failed[material] = PluginPictures.RetrySeconds;
			if ( size == 0 || frames[i].Width > MaxSize || frames[i].Height > MaxSize || size > MaxPixels )
			{
				Log.Warning( $"[Plugins] item texture not loaded (missing, over {MaxSize} px or 8 megapixels): {urls[i]}" );
				return;
			}
			pixels += size;
			// stops downloading as soon as an animation is over budget
			if ( frames.Length > 1 && pixels > MaxAnimationPixels )
			{
				Log.Warning( $"[Plugins] animated item texture over 4 megapixels in all: {urls[0]}..." );
				return;
			}
		}
		_arrived.Add( () => material.Set( "g_tColor", frames[0] ) );
		if ( frames.Length > 1 && fps > 0f ) _animations.Add( new Animation { Material = material, Frames = frames, Fps = fps } );
	}

	/// <summary>Puts the pictures that arrived on their materials, then shows the current frame of every animated skin (<see cref="SkinAnimator"/>),
	/// the same on every renderer.</summary>
	internal static void Animate()
	{
		if ( _arrived.Count > 0 )
		{
			var arrived = _arrived.ToArray();
			_arrived.Clear();
			foreach ( var put in arrived ) put();
		}
		foreach ( var a in _animations )
		{
			var frame = (int)(RealTime.Now * a.Fps) % a.Frames.Length;
			if ( frame == a.Shown ) continue;
			a.Shown = frame;
			a.Material.Set( "g_tColor", a.Frames[frame] );
		}
	}

	/// <summary>The addresses of a skin (<see cref="PluginItem.Texture"/>) that pass <see cref="RichChat.SafeImageUrl"/>, at most
	/// <see cref="MaxFrames"/>, separated by spaces; null when none does.</summary>
	public static string SafeTexture( string texture )
	{
		var urls = (texture ?? "").Split( ' ', StringSplitOptions.RemoveEmptyEntries ).Select( RichChat.SafeImageUrl ).Where( u => u is not null ).Take( MaxFrames ).ToList();
		return urls.Count == 0 ? null : string.Join( ' ', urls );
	}
}

/// <summary>Steps the animated plugin skins every frame (<see cref="VariantPaint.Animate"/>).</summary>
public sealed class SkinAnimator : GameObjectSystem<SkinAnimator>
{
	public SkinAnimator( Scene scene ) : base( scene ) => Listen( Stage.StartUpdate, 0, VariantPaint.Animate, "RustLegacy.SkinAnimator" );
}

/// <summary>
/// The custom items of server plugins on this machine, by <see cref="ItemStack.Variant"/>. Each is a copy of its base item's
/// definition that keeps the base's Title and ItemId (see <see cref="ItemDefinition.CopyAsVariant"/>), so the game's ~140
/// rules that know items by name keep working; only the shown name, description, icon and the listed values change.
/// Registered on the host by the plugin, on clients from <see cref="RustPlayer.PluginItems"/>. Never cleared while the game
/// runs: an item stays known when its plugin restarts.
/// </summary>
public static class ItemVariants
{
	static readonly Dictionary<int, ItemDefinition> _byId = new();
	static readonly Dictionary<string, ItemDefinition> _byName = new( StringComparer.OrdinalIgnoreCase );
	static readonly Dictionary<string, string> _json = new();

	/// <summary>Changes whenever a definition is added or replaced: panels showing items redraw.</summary>
	public static int Revision { get; private set; }

	/// <summary>The definitions as the host sends them to players.</summary>
	public static IEnumerable<string> Json => _json.Values;

	public static ItemDefinition Get( int variant ) => _byId.GetValueOrDefault( variant );

	/// <summary>Every custom item known on this machine (the admin menu lists them with the game's).</summary>
	public static IEnumerable<ItemDefinition> All => _byId.Values;

	/// <summary>A custom item by its id or its shown name, else null.</summary>
	public static ItemDefinition Find( string idOrTitle ) => string.IsNullOrWhiteSpace( idOrTitle ) ? null : _byName.GetValueOrDefault( idOrTitle.Trim() );

	/// <summary>Stable 32-bit id of a custom item (FNV-1a of its Id): the same on every machine and across restarts, never 0.</summary>
	public static int IdOf( string id )
	{
		var hash = 2166136261u;
		foreach ( var c in (id ?? "").ToLowerInvariant() ) { hash ^= c; hash *= 16777619u; }
		return hash == 0 ? 1 : (int)hash;
	}

	/// <summary>A plugin weapon's own models, animations, sockets and sounds (<see cref="PluginItem.ViewModel"/>...).</summary>
	static void ApplyWeapon( PluginItem item, ItemDefinition def )
	{
		if ( !string.IsNullOrWhiteSpace( item.ViewModel ) )
		{
			def.VariantViewModel = item.ViewModel.Trim();
			def.ViewModel = null;
			def.VanillaViewModel = null;   // the plugin's model in every mode, not the base's Legacy one
			def.VanillaNoViewModel = false;
			def.VariantBaseRig = item.BaseRig;
			def.MaxModSlots = 0;   // the base's silencer and sights fit its own model's shape, not this one's
			PluginContent.Path( def.VariantViewModel );
		}
		if ( def.VariantViewModel is not null && !item.BaseRig )
		{
			// Legacy's barrel aiming swings the base's own model on its pivot: another model sits where ViewOffset / ViewAngles say
			def.BarrelAiming = def.BarrelWhileSprint = def.BarrelWhileZoom = false;
			def.SightBone = def.OpticsBone = def.DotBone = def.MuzzleBone = null;   // the base's bones: Sight / Muzzle give this model's
			def.AimOffset = Vector3.Zero;   // Sight is the eye's own point, not a socket some inches in front of it
		}
		if ( !string.IsNullOrWhiteSpace( item.WorldModel ) )
		{
			def.VariantWorldModel = item.WorldModel.Trim();
			def.VariantBaseRig = item.BaseRig;   // also without a ViewModel: HeldMuzzle needs it
			def.WorldModel = null;
			def.VanillaWorldModel = null;   // same: the plugin's held model in Vanilla too
			def.VanillaNoWorldModel = false;
			PluginContent.Path( def.VariantWorldModel );
		}
		foreach ( var (role, name) in item.Sequences ?? new() )
		{
			switch ( role?.ToLowerInvariant() )
			{
				case "deploy": def.DeploySequence = name; break;
				case "idle": def.IdleSequence = name; break;
				case "fire": def.SwingSequence = name; break;
				case "fire2": case "fire3": (def.VariantFireSequences ??= new()).Add( name ); break;
				case "dryfire": def.VariantDryFireSequence = name; break;
				case "reload": def.ReloadSequence = name; break;
				case "aim": def.VariantAimSequence = name; break;
				case "aimfire": def.VariantAimFireSequence = name; break;
				default: Log.Warning( $"[Plugins] item {item.Id}: no animation role '{role}' (deploy, idle, fire, fire2, fire3, dryfire, reload, aim, aimfire)" ); break;
			}
		}
		if ( PluginVectors.Socket( item.Sight ) is { } sight )
		{
			def.SightBone = def.OpticsBone = sight.Bone;
			def.SightPosition = new Vector3( sight.Offset.X, sight.Offset.Y, sight.Offset.Z );
		}
		if ( PluginVectors.Socket( item.Muzzle ) is { } muzzle )
		{
			def.MuzzleBone = muzzle.Bone;
			def.MuzzlePosition = new Vector3( muzzle.Offset.X, muzzle.Offset.Y, muzzle.Offset.Z );
		}
		if ( def.VariantBaseRig && PluginVectors.Parse( item.HeldMuzzle ) is { } tip ) def.HeldMuzzlePosition = new Vector3( tip.X, tip.Y, tip.Z );
		if ( PluginVectors.Parse( item.ViewOffset ) is { } o ) def.ViewOffset = new Vector3( o.X, o.Y, o.Z );
		if ( PluginVectors.Parse( item.ViewAngles ) is { } a ) def.ViewRotate = new Angles( a.X, a.Y, a.Z );
		var heldOffset = PluginVectors.Parse( item.WorldOffset );
		var heldAngles = PluginVectors.Parse( item.WorldAngles );
		if ( heldOffset is not null || heldAngles is not null || item.WorldScale != 1f )
		{
			var o2 = heldOffset ?? (0f, 0f, 0f);
			var a2 = heldAngles ?? (0f, 0f, 0f);
			def.VariantHeld = new Transform( new Vector3( o2.X, o2.Y, o2.Z ), new Angles( a2.X, a2.Y, a2.Z ).ToRotation(), Math.Clamp( item.WorldScale, 0.05f, 20f ) );
		}
		if ( !string.IsNullOrWhiteSpace( item.Ammo ) )
		{
			if ( ItemDatabase.Find( item.Ammo.Trim() ) is { Kind: ItemKind.Ammo } ammo ) def.AmmoItem = ammo;
			else Log.Warning( $"[Plugins] item {item.Id}: no ammo called '{item.Ammo}'" );
		}
		def.VariantSilenced = item.Silenced;
		foreach ( var (role, sound) in item.Sounds ?? new() )
		{
			switch ( role?.ToLowerInvariant() )
			{
				case "fire": def.FireSound = sound; if ( item.Silenced ) def.FireSoundSilenced = sound; break;
				case "reload": def.ReloadSound = sound; break;
				case "deploy": def.DeploySound = sound; break;
				case "dryfire": def.DryFireSound = sound; break;
				default: Log.Warning( $"[Plugins] item {item.Id}: no sound role '{role}' (fire, reload, deploy, dryfire)" ); continue;
			}
			if ( PluginContent.IsPackage( sound ) || PluginMounts.IsMount( sound ) ) PluginContent.Path( sound );   // mounted now, so the first shot is heard
		}
	}

	static readonly HashSet<string> _badModels = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>Another server may have the model that was missing on the one before.</summary>
	internal static void RetryModels() => _badModels.Clear();

	/// <summary>Each machine: whose look <paramref name="held"/> has in the hands of a player with these skins (<see cref="RustPlugin.SetSkins"/>). A custom
	/// item keeps its own: the marked gun of a mini-game stays what it is.</summary>
	internal static ItemDefinition Seen( ItemDefinition held, IList<int> skins )
	{
		if ( held is null || held.VariantId != 0 || skins is null ) return held;
		for ( var i = 0; i < skins.Count; i++ ) if ( Get( skins[i] ) is { } skin && skin.ItemId == held.ItemId ) return skin;
		return held;   // none, or its definition has not arrived yet
	}

	/// <summary>Each machine: loads a plugin weapon's own models once their package is there (<see cref="ItemDefinition.VariantViewModel"/>).
	/// Until then ViewModel and WorldModel stay null and nothing shows in hand; a model that fails says so once.</summary>
	public static void LoadModels( ItemDefinition def, bool view = true )
	{
		if ( def is null || def.VariantId == 0 ) return;
		if ( view && def.VariantViewModel is { } vm && def.ViewModel is null && LoadModel( vm ) is { } loaded )
		{
			// Sight and Muzzle are written in the model's coordinates: into their bone's frame, the one the game animates
			if ( !def.VariantBaseRig && ToBone( loaded, def.SightBone, def.SightPosition ) is { } sight ) (def.SightPosition, def.SightForward, def.SightUp) = sight;
			if ( !def.VariantBaseRig && ToBone( loaded, def.MuzzleBone, def.MuzzlePosition ) is { } muzzle ) (def.MuzzlePosition, def.MuzzleForward, def.MuzzleUp) = muzzle;
			def.DeploySequence = Sequence( loaded, def.DeploySequence );
			def.IdleSequence = Sequence( loaded, def.IdleSequence );
			def.SwingSequence = Sequence( loaded, def.SwingSequence );
			def.ReloadSequence = Sequence( loaded, def.ReloadSequence );
			def.VariantAimSequence = Sequence( loaded, def.VariantAimSequence );
			def.VariantAimFireSequence = Sequence( loaded, def.VariantAimFireSequence );
			def.VariantDryFireSequence = Sequence( loaded, def.VariantDryFireSequence );
			def.VariantFireSequences = def.VariantFireSequences?.Select( s => Sequence( loaded, s ) ).Where( s => s is not null ).ToList();
			def.ViewModel = loaded;
		}
		if ( def.VariantWorldModel is { } world && def.WorldModel is null ) def.WorldModel = LoadModel( world );
	}

	/// <summary>The model's own name for an animation of this weapon; null (and a warning) when it has none: the renderer takes any name, and the
	/// weapon stood frozen instead of moving the game's own way.</summary>
	static string Sequence( Model model, string name )
	{
		if ( string.IsNullOrEmpty( name ) ) return null;
		if ( PluginSequences.Resolve( model.AnimationNames, name ) is { } found ) return found;
		Log.Warning( $"[Plugins] {model.ResourcePath}: no animation '{name}' ({string.Join( ", ", model.AnimationNames )})" );
		return null;
	}

	/// <summary>A point of the model (its bind pose, weapon along +x, up +z) in <paramref name="bone"/>'s frame, with the model's
	/// forward and up; null (and a warning) when the bone is not in the model.</summary>
	static (Vector3 Position, Vector3 Forward, Vector3 Up)? ToBone( Model model, string bone, Vector3 point )
	{
		if ( string.IsNullOrEmpty( bone ) ) return null;
		if ( model.Bones.GetBone( bone ) is not { } b )
		{
			Log.Warning( $"[Plugins] {model.ResourcePath}: no bone '{bone}' (Sight / Muzzle)" );
			return null;
		}
		var frame = model.GetBoneTransform( b.Index );
		return (frame.PointToLocal( point ), frame.Rotation.Inverse * Vector3.Forward, frame.Rotation.Inverse * Vector3.Up);
	}

	static Model LoadModel( string asset )
	{
		if ( _badModels.Contains( asset ) || PluginContent.Path( asset ) is not { } path ) return null;
		var model = Model.Load( path );
		if ( model is not null && !model.IsError ) return model;
		if ( _badModels.Add( asset ) ) Log.Warning( $"[Plugins] model not loaded: {asset}" );
		return null;
	}

	/// <summary>Builds and registers a custom item; null (and a warning) when its base item does not exist.</summary>
	public static ItemDefinition Register( PluginItem item )
	{
		if ( item is null || string.IsNullOrWhiteSpace( item.Id ) ) return null;
		var json = Sandbox.Json.Serialize( item );
		var id = IdOf( item.Id );
		if ( _json.GetValueOrDefault( item.Id ) == json && _byId.TryGetValue( id, out var known ) ) return known;
		var def = Build( item, id );
		if ( def is null ) return null;
		_byId[id] = def;
		_byName[item.Id] = def;
		// never a game item's name: every "M4" of the loot tables would become the custom one
		// nor another custom item's id or name; its own is refreshed when it is defined again
		if ( !string.IsNullOrWhiteSpace( item.Title ) && (ItemDatabase.Find( item.Title.Trim() ) is not { } same || same.VariantId == id) ) _byName[item.Title] = def;
		_json[item.Id] = json;
		Revision++;
		return def;
	}

	/// <summary>End of a hosted game: the next one starts from its own plugins (a restarted server knows none either).</summary>
	public static void Clear()
	{
		_byId.Clear();
		_byName.Clear();
		_json.Clear();
		RetryModels();
		Revision++;
	}

	/// <summary>Client: a definition received from the host.</summary>
	public static void RegisterJson( string json )
	{
		try { Register( Sandbox.Json.Deserialize<PluginItem>( json ) ); }
		catch ( Exception e ) { Log.Warning( $"[Plugins] bad item definition: {e.Message}" ); }
	}

	internal static ItemDefinition Build( PluginItem item, int id )
	{
		var baseDef = ItemDatabase.Find( item.Base );
		if ( baseDef is null ) { Log.Warning( $"[Plugins] item {item.Id}: no game item called '{item.Base}'" ); return null; }
		var icon = RichChat.SafeImagePath( item.Icon ) ?? (string.IsNullOrWhiteSpace( item.Icon ) ? null : ItemDatabase.Find( item.Icon )?.IconPath);
		// (Color?)null, not null: s&box's Color converts from a string, and "? parsed : null" made a null string into the error
		// color, magenta (every custom item without Tint was framed and tinted pink)
		Color? tint = !string.IsNullOrWhiteSpace( item.Tint ) && Color.TryParse( item.Tint.Trim(), out var parsed ) ? parsed : (Color?)null;
		var def = baseDef.CopyAsVariant( id, item.Title, item.Description, icon, tint, item.PaintModel );
		def.MaxStack = PluginStacks.GameSize( baseDef );   // the same on every machine, whether SetStackSize came before or after
		var placed = baseDef.Kind == ItemKind.Deployable;
		def.VariantModel = placed && baseDef.DeployableType is not (DeployableType.Door or DeployableType.WindowBars) && !string.IsNullOrWhiteSpace( item.Model ) ? item.Model.Trim() : null;
		// a building piece is walked on and shot at: never a model that only some PCs have
		if ( baseDef.StructureType != StructureType.None && !string.IsNullOrWhiteSpace( item.Model ) && !PluginMounts.IsMount( item.Model.Trim() ) ) def.VariantModel = item.Model.Trim();
		def.VariantTexture = VariantPaint.SafeTexture( item.Texture );
		def.VariantWorldTexture = VariantPaint.SafeTexture( item.WorldTexture );
		def.VariantTextureFps = Math.Clamp( item.TextureFps, 0f, 60f );
		def.VariantDye = !string.IsNullOrWhiteSpace( item.Dye ) && Color.TryParse( item.Dye.Trim(), out var dye ) ? dye : (Color?)null;
		var made = item.Material?.Trim().ToLowerInvariant();
		if ( !string.IsNullOrEmpty( made ) && made != VariantPaint.LegacyMaterial && !VariantPaint.Materials.ContainsKey( made ) )
			Log.Warning( $"[Plugins] item {item.Id}: no material '{made}' ({string.Join( ", ", VariantPaint.Materials.Keys )}, {VariantPaint.LegacyMaterial})" );
		else if ( !string.IsNullOrEmpty( made ) ) def.VariantMaterial = made;
		// the id a plugin's recipe gets from what it makes, so the order of DefineItem and DefineRecipe does not matter
		if ( !string.IsNullOrWhiteSpace( item.Teaches ) && baseDef.Kind == ItemKind.Blueprint ) def.TeachesBlueprint = PluginRecipes.IdOfVariant( IdOf( item.Teaches.Trim() ) );
		def.VariantNoTracer = string.Equals( item.Tracer?.Trim(), "none", StringComparison.OrdinalIgnoreCase );
		def.VariantTracer = !def.VariantNoTracer && !string.IsNullOrWhiteSpace( item.Tracer ) && Color.TryParse( item.Tracer.Trim(), out var tracer ) ? tracer : (Color?)null;
		var thick = Math.Clamp( item.TracerSize, 0.1f, 10f );
		def.VariantTracerScale = new Vector3( Math.Clamp( item.TracerLength, 0.1f, 4f ), thick, thick );
		def.VariantCrosshair = item.Crosshair;
		def.VariantUseLabel = placed && !string.IsNullOrWhiteSpace( item.UseLabel ) ? item.UseLabel.Trim() : null;
		def.VariantLight = (placed || baseDef.ArmorSlot == ArmorSlot.Head) && PluginLights.Parse( item.Light, item.LightRadius ).Ok ? item.Light.Trim() : null;
		def.VariantLightRadius = item.LightRadius;
		ApplyWeapon( item, def );
		if ( item.Zoom > 0f )
		{
			def.VariantZoom = Math.Clamp( item.Zoom, 5f, 90f );
			def.CanAim = true;
			def.AimFov = def.VariantZoom;
		}
		var type = TypeLibrary.GetType( typeof( ItemDefinition ) );
		var protectionCopied = false;
		foreach ( var (name, value) in item.Stats ?? new() )
		{
			if ( ProtectionKey.IsProtection( name ) )
			{
				var index = ProtectionKey.Index( name, Enum.GetNames<DamageType>() );
				if ( index < 0 ) { Log.Warning( $"[Plugins] item {item.Id}: no damage type '{name[11..]}'" ); continue; }
				// the base's list is shared by reference (CopyAsVariant): the variant gets its own
				if ( !protectionCopied ) { def.Protection = new List<float>( def.Protection ?? new() ); protectionCopied = true; }
				while ( def.Protection.Count <= index ) def.Protection.Add( 0f );
				def.Protection[index] = value;
				continue;
			}
			var prop = type?.GetProperty( name );
			if ( prop is null || !prop.CanWrite ) { Log.Warning( $"[Plugins] item {item.Id}: no value called '{name}'" ); continue; }
			if ( prop.PropertyType == typeof( float ) ) prop.SetValue( def, value );
			else if ( prop.PropertyType == typeof( int ) ) prop.SetValue( def, (int)MathF.Round( value ) );
			else if ( prop.PropertyType == typeof( bool ) ) prop.SetValue( def, value != 0f );
			else Log.Warning( $"[Plugins] item {item.Id}: '{name}' is not a number" );
		}
		if ( def.VariantViewModel is not null ) def.MaxModSlots = 0;   // Stats can't bring the base's mods back on another model
		return def;
	}
}
