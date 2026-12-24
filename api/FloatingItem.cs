namespace RustLegacy;

/// <summary>What a <see cref="PluginFloat"/> shows, built on each machine: the real item, level and scaled to its size, or its icon.</summary>
public static class FloatingItem
{
	/// <summary>Degrees a held model turns in its own plane to lie level, by name; the others already do.</summary>
	static readonly Dictionary<string, float> Level = new() { ["held_large_medkit"] = 45f, ["held_small_medkit"] = 45f, ["held_dollar"] = 90f };

	/// <summary>Its height once laid level, in units.</summary>
	public static float Build( GameObject parent, ItemDefinition def, string style, float size )
	{
		var model = style == "icon" ? null : ModelOf( def );
		var go = new GameObject( parent, true, "Shown" );
		go.Flags |= GameObjectFlags.NotNetworked;
		if ( model is null )
		{
			if ( Texture.Load( def.IconPath ?? "" ) is not { IsError: false } icon ) return size;
			var sprite = go.AddComponent<SpriteRenderer>();
			sprite.Sprite = Sprite.FromTexture( icon );
			sprite.Size = size;
			sprite.Lighting = false;
			sprite.Color = def.VariantTint is { } tint ? tint : Color.White;
			return size;
		}
		var box = model.Bounds;
		var scale = size / MathF.Max( 1f, MathF.Max( box.Size.x, MathF.Max( box.Size.y, box.Size.z ) ) );
		var turn = model == def.PlaceModel ? Rotation.Identity : Upright( model );
		go.LocalRotation = turn;
		go.LocalScale = scale;
		go.LocalPosition = turn * box.Center * -scale;
		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = model;
		if ( def.StackStages.Count > 0 ) renderer.SetBodyGroup( "stack", def.StackStage( 100 ) );   // a $100 bundle
		VariantPaint.Apply( renderer, def, firstPerson: false );
		return box.Rotate( turn ).Size.z * scale;
	}

	/// <summary>What it looks like placed, in the hand or on a gun; null: nothing but its icon (every building part is held as the same bag).</summary>
	static Model ModelOf( ItemDefinition def )
	{
		if ( def.PlaceModel is { } placed ) return placed;
		ItemVariants.LoadModels( def, view: false );
		return def.WorldModel ?? def.ModModel;
	}

	/// <summary>A held model is in the hand bone's frame: its longest side goes across, its thinnest toward the reader.</summary>
	static Rotation Upright( Model model )
	{
		var s = model.Bounds.Size;
		var across = s.x >= s.y && s.x >= s.z ? Vector3.Forward : s.y >= s.z ? Vector3.Left : Vector3.Up;
		var thin = s.x <= s.y && s.x <= s.z ? Vector3.Forward : s.y <= s.z ? Vector3.Left : Vector3.Up;
		if ( thin == across ) thin = across == Vector3.Up ? Vector3.Forward : Vector3.Up;
		// the rotation that brings (thin, across) to (forward, left)
		var flat = Rotation.LookAt( thin, Vector3.Cross( thin, across ) ).Inverse;
		return Rotation.FromRoll( Level.GetValueOrDefault( System.IO.Path.GetFileNameWithoutExtension( model.Name ) ?? "" ) ) * flat;
	}
}
