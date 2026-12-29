namespace RustLegacy;

/// <summary>
/// A player a plugin turned into a zombie or an animal (<see cref="RustPlugin.SetBody"/>). The host keeps their own health, maximum and
/// speed aside, gives them the species' and decides the blows; every machine draws the creature in place of the human body, with its
/// hitboxes: a shooter's client finds the hit on them, the host checks it on its own.
/// shortcut: they still walk and take blows in a person's capsule, whatever the size of the animal; a hull per species if one gets stuck or is
/// too easy to hit.
/// </summary>
public sealed partial class RustPlayer
{
	/// <summary>Name of their <see cref="AnimalSpecies"/>, "" in their own body.</summary>
	[Sync( SyncFlags.FromHost )] public string CreatureName { get; private set; } = "";
	[Sync( SyncFlags.FromHost )] public bool CreatureHands { get; private set; }
	/// <summary>One-shot clip (attack, hit) and its counter used to replay it, as on an <see cref="Animal"/>.</summary>
	[Sync( SyncFlags.FromHost )] public string CreatureAction { get; private set; } = "";
	[Sync( SyncFlags.FromHost )] public int CreatureActions { get; private set; }

	AnimalSpecies _creature;
	/// <summary>The species they are, null in their own body. Still theirs on the death screen.</summary>
	public AnimalSpecies Creature
	{
		get
		{
			if ( (_creature?.Name ?? "") != (CreatureName ?? "") ) _creature = AnimalSpecies.Find( CreatureName );
			return _creature;
		}
	}
	/// <summary>A creature that holds, loots, crafts, builds and drives nothing. The host refuses it (<see cref="RpcGuard.CalledByOwner"/>,
	/// the doors and the cars), their machine only hides it.</summary>
	public bool NoHands => Creature is not null && !CreatureHands;
	/// <summary>Something else stands in their place, a plugin's model or a creature: no name over them, third person.</summary>
	public bool StandsIn => Disguised || Creature is not null;

	/// <summary>Host: what they get back, set while they are a creature.</summary>
	(float Health, float MaxHealth, Vector3 Movement)? _ownLife;
	float _biteMin, _biteMax;
	float _nextBite;
	bool _bitePending;
	TimeUntil _biteAt, _nextCry, _nextPain;

	/// <summary>Host: their own health, for the save: a crash must not leave them a chicken's.</summary>
	internal float OwnHealth => !IsDead && _ownLife is { } own ? own.Health : Health;

	/// <summary>Host: <see cref="RustPlugin.SetMovement"/>. On a creature it waits for their own body, or a bonus that ends meanwhile would come back.</summary>
	internal void SetOwnMovement( Vector3 movement )
	{
		if ( _ownLife is { } own ) _ownLife = own with { Movement = movement };
		else PluginMovement = movement;
	}

	/// <summary>Host: a creature from now on, in full health. <paramref name="health"/>, <paramref name="damage"/>, <paramref name="speed"/> 0: the species' own.</summary>
	internal void SetCreature( AnimalSpecies species, float health, float damage, bool hands, float speed )
	{
		if ( !Networking.IsHost || IsDead || NoBody || RoomGuest || LeavingSpot is not null ) return;
		if ( DrivingVehicle.IsValid() ) DrivingVehicle.Eject( this );
		if ( !hands && GetComponent<PlayerLooting>() is { } looting ) looting.Target = null;   // they could not close it
		_ownLife ??= (Health, MaxHealth, PluginMovement);
		SetMaxVitals( health > 0f ? health : species.Health, MaxCalories );
		Health = MaxHealth;
		Bleeding = 0f;   // no bandage for an animal
		// their sprint is the species' run; a walk stays half of it
		PluginMovement = _ownLife.Value.Movement.WithX( Math.Clamp( speed > 0f ? speed : species.RunSpeed / (2f * LegacyWalkSpeed), 0.1f, 5f ) );
		(_biteMin, _biteMax) = damage > 0f ? (damage, damage) : (species.AttackDamage, MathF.Max( species.AttackDamage, species.AttackDamageMax ));
		_bitePending = false;
		_nextCry = Game.Random.Float( 3f, 8f );
		(CreatureName, CreatureHands) = (species.Name, hands);
	}

	/// <summary>Host: their own body, health and speed again; a dead one keeps none of the health.</summary>
	internal void EndCreature()
	{
		if ( !Networking.IsHost || Creature is null ) return;
		CreatureName = "";
		_bitePending = false;
		if ( _ownLife is not { } own ) return;   // transformed by a host that left
		_ownLife = null;
		PluginMovement = own.Movement;
		SetMaxVitals( own.MaxHealth, MaxCalories );
		if ( !IsDead ) Health = MathF.Min( own.Health, MaxHealth );
	}

	/// <summary>Host, every fixed update.</summary>
	void TickCreature()
	{
		if ( IsDead || Creature is not { } species ) return;
		if ( _bitePending && _biteAt )
		{
			_bitePending = false;
			if ( !MovementSuspect ) LandBite( species );   // it may have changed since the click
		}
		if ( !_nextCry ) return;
		_nextCry = Game.Random.Float( 8f, 14f );
		if ( !Ghost ) Cry( species.IdleSound, species.IsZombie ? 0.8f : 0.4f, species.IsZombie ? 1f : 0.25f, species.IsZombie ? 10f : 8f );
	}

	/// <summary>Levels of <see cref="Animal"/>'s own cries.</summary>
	void Cry( string key, float volume, float minMeters, float maxMeters, float pitch = 1f )
	{
		if ( string.IsNullOrEmpty( key ) ) return;
		using ( Rooms.Heard( GameObject, WorldPosition, maxMeters * 39.37f ) ) SoundBank.PlayLegacyAll( key, WorldPosition + Vector3.Up * 30f, volume, minMeters, maxMeters, SoundCategory.Animals, pitch, GameObject.Id );
	}

	void PlayCreature( string clip )
	{
		if ( string.IsNullOrEmpty( clip ) ) return;
		CreatureAction = clip;
		CreatureActions++;
	}

	/// <summary>Host, from <see cref="TakeDamage"/>: no armor nor wound on a creature, its cry instead.</summary>
	void CreatureHurt( AnimalSpecies species, float amount )
	{
		if ( Health <= 0f ) { Cry( species.DeathSound, 1f, species.IsZombie ? 1f : 2.25f, species.IsZombie ? 10f : 20f ); return; }
		if ( amount < 1f || !_nextPain ) return;
		_nextPain = 0.7f;
		if ( !_bitePending ) PlayCreature( species.Hit );
		Cry( species.IsZombie ? "zombie_pain" : species.FleeSound, 0.9f, 1.25f, 10f );
	}

	TimeUntil _nextBiteAsk;

	/// <summary>Owner: the attack button, with nothing in hand.</summary>
	internal void AskBite()
	{
		if ( !Input.Down( "attack1" ) || UiOpen || ClickClosedUi || !_nextBiteAsk || Inventory?.ActiveItem is not null ) return;
		_nextBiteAsk = 0.2f;   // the host holds the species' pace
		RequestBite();
	}

	/// <summary>The client only asks: who is hit, from where and for how much is the host's, on the positions it has.</summary>
	[Rpc.Host]
	public void RequestBite()
	{
		if ( !this.CalledByOwner() || IsDead || Ghost || Lying || Creature is not { } species || _biteMax <= 0f ) return;
		if ( _bitePending || MovementSuspect || Inventory?.ActiveItem is not null ) return;   // refused like any other blow
		if ( !WeaponRules.Cadence( ref _nextBite, Time.Now, species.AttackRate > 0f ? species.AttackRate : 1.5f, slack: 0f ) ) return;
		PlayCreature( species.AltAttack is { } other && Game.Random.Int( 0, 1 ) == 0 ? other : species.Attack );
		Cry( species.AttackSound, 1f, species.IsZombie ? 1f : 0f, species.IsZombie ? 20f : 10f );
		_biteAt = species.AttackHitDelay > 0f ? species.AttackHitDelay : Animal.StrikeDelay;
		_bitePending = true;
	}

	/// <summary>Host: hurts the nearest living thing in front of them that is neither a teammate nor one of their kind.</summary>
	void LandBite( AnimalSpecies species )
	{
		var reach = species.AttackRange > 0f ? species.AttackRange : AnimalSpecies.Wolf.AttackRange;
		var from = WorldPosition + Vector3.Up * 32f;
		var yaw = Controller.IsValid() ? Controller.EyeAngles.yaw : WorldRotation.Yaw();
		GameObject bitten = null;
		Vector3 point = default;
		foreach ( var p in Rooms.All<RustPlayer>( Scene, GameObject ) ) if ( p != this && !p.Ghost ) Consider( p );
		foreach ( var b in Rooms.All<HostileBot>( Scene, GameObject ) ) Consider( b );
		foreach ( var a in Rooms.All<Animal>( Scene, GameObject ) ) if ( !a.Akin( this ) ) Consider( a );
		if ( !bitten.IsValid() ) return;

		if ( species.IsZombie ) Cry( species.ImpactSound, 1f, 1f, 8f, 1.5f );
		using ( Rooms.Heard( GameObject, point, SoundBank.ImpactRange ) ) Impacts.Broadcast( point, Rotation.FromYaw( yaw ).Backward, null, true, Impacts.Kind.Melee, null );
		Protection.Damage( bitten, new DamageInfo( Game.Random.Float( _biteMin, _biteMax ), DamageType.Melee, GameObject, point ) );
		Hitmarker( point, true );

		void Consider( Component c )
		{
			if ( !BotFoe.Alive( c ) || c.WorldPosition.Distance( from ) > reach + 120f || PluginRoom.Friends( GameObject, c.GameObject ) ) return;
			var at = c.GameObject.GetBounds().ClosestPoint( from );
			var away = at.Distance( from );
			var to = c.WorldPosition - WorldPosition;
			if ( away > reach || !WildlifeRules.InFront( yaw, to.x, to.y ) || !Sees( c, from, at ) ) return;
			reach = away;
			(bitten, point) = (c.GameObject, at);
		}
	}

	bool Sees( Component target, Vector3 from, Vector3 at )
	{
		var trace = Scene.Trace.Ray( from, at ).IgnoreGameObjectHierarchy( GameObject ).IgnoreGameObjectHierarchy( target.GameObject )
			.WithoutTags( "player", "animal", "zombie", "hostilebot", "trigger", "lootable", "ragdoll" );
		if ( target is RustPlayer { DrivingVehicle: { } car } && car.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( car.GameObject );
		return !trace.RunIn( GameObject ).Hit;
	}
}

public sealed partial class PlayerBody
{
	SkinnedModelRenderer _creature;
	AnimalSpecies _creatureShown;
	string _creatureClip;
	int _creatureActions;
	bool _creatureBusy;

	/// <summary>Every machine, right after <see cref="UpdateCorpse"/>, which still needs the creature of a player who just died: builds it, removes
	/// it and keeps the human renderer and hitboxes off meanwhile, as on the death screen.</summary>
	void UpdateCreature( SkinnedModelRenderer r )
	{
		var alive = !Player.IsDead && !_wasDead;
		if ( !ReferenceEquals( Player.Creature, _creatureShown ) )
		{
			_creatureShown = Player.Creature;
			if ( _creature.IsValid() ) _creature.GameObject.Destroy();
			_creature = _creatureShown is null ? null : BuildCreature( _creatureShown );
			if ( _ghost ) r.MaterialOverride = null;
			_ghost = false;
			_creatureClip = null;
			_creatureBusy = false;
			_creatureActions = Player.CreatureActions;
			if ( _creature is null && alive )
			{
				ShowHuman( r, true );
				_playing = null;
				_armorRevision = -1;
			}
		}
		if ( !_creature.IsValid() ) return;
		if ( r.Enabled ) ShowHuman( r, false );
		if ( _creature.GameObject.Enabled != alive ) _creature.GameObject.Enabled = alive;
	}

	static void ShowHuman( SkinnedModelRenderer r, bool on )
	{
		r.Enabled = on;
		if ( r.Components.Get<ModelHitboxes>( FindMode.EverythingInSelf ) is { } hitboxes ) hitboxes.Enabled = on;
	}

	SkinnedModelRenderer BuildCreature( AnimalSpecies species )
	{
		var go = new GameObject( true, species.Name );
		go.NetworkMode = NetworkMode.Never;
		go.SetParent( GameObject, false );
		var c = go.AddComponent<SkinnedModelRenderer>();
		c.Model = Model.Load( species.Model );
		c.UseAnimGraph = false;
		c.CreateBoneObjects = false;
		c.Tint = species.Tint ?? Color.White;
		if ( species.Material is { } material ) c.MaterialOverride = Material.Load( material );
		if ( species.Hitbox is { } box )
		{
			// Legacy's animals have one box and no body parts, so no headshot. Off until it is set: the engine builds the
			// shape as it turns on, and never again (a ball of 10 units at the feet: hunters could hardly hit a wolf)
			var hitbox = go.AddComponent<ManualHitbox>( false );
			hitbox.Target = GameObject;
			hitbox.Shape = ManualHitbox.HitboxShape.Box;
			hitbox.CenterA = box.Center;
			hitbox.CenterB = box.Size;
			hitbox.Enabled = true;
		}
		else BodyParts.AddHitboxes( c, GameObject );
		return c;
	}

	/// <summary>The living creature, on every machine (the host needs its pose for the hitboxes).</summary>
	void AnimateCreature( AnimalSpecies species )
	{
		if ( !IsProxy ) Player.AskBite();
		if ( _held.IsValid() ) _held.Enabled = false;
		var c = _creature;
		c.RenderType = WatchedFirstPerson ? ModelRenderer.ShadowRenderType.ShadowsOnly : ModelRenderer.ShadowRenderType.On;
		if ( c.SceneObject.IsValid() ) c.SceneObject.RenderingEnabled = SeenFromOutside && !Unseen;
		if ( Player.Knock is { } knock )
		{
			if ( Player.KnockedDown && knock.Pose( c ) ) { _creatureClip = null; return; }
			knock.Rise( c );
		}
		UpdateGhost( c );
		if ( !Application.IsDedicatedServer ) UpdateFootsteps();

		// it goes where it walks, and faces what it bites
		var flat = Motion.Velocity.WithZ( 0f );
		var yaw = _creatureBusy || flat.Length < 20f ? Controller.EyeAngles.yaw : flat.EulerAngles.yaw;
		c.WorldRotation = Rotation.Slerp( c.WorldRotation, Rotation.FromYaw( yaw ), MathF.Min( 1f, Time.Delta * 10f ) );

		if ( !c.SceneModel.IsValid() ) return;   // created this frame
		if ( Player.CreatureActions != _creatureActions )
		{
			_creatureActions = Player.CreatureActions;
			_creatureBusy = true;
			_creatureClip = Player.CreatureAction;
			c.Sequence.Name = _creatureClip;
			c.Sequence.Looping = false;
			c.Sequence.Time = 0f;
			c.PlaybackRate = 1f;
			return;
		}
		if ( _creatureBusy && !c.Sequence.IsFinished ) return;
		_creatureBusy = false;
		var (gait, rate) = WildlifeRules.Gait( flat.Length, species.WalkSpeed, species.RunSpeed, species.WalkClipSpeed, species.RunClipSpeed );
		var clip = gait == 0 ? species.Idle : gait == 1 ? species.Walk : species.Run;
		if ( clip != _creatureClip )
		{
			_creatureClip = clip;
			c.Sequence.Name = clip;
			c.Sequence.Looping = true;
			c.Sequence.Time = 0f;
		}
		c.PlaybackRate = rate;
	}
}
