// CraftSprint. Runs on the server only: the game clears the sprint key of a player who crafts, so another key turns this on or off.
using System;
using System.Collections.Generic;
using RustLegacy;
using Sandbox;

public class CraftSprintMovement
{
	public Vector3 Original { get; set; }
	public Vector3 Applied { get; set; }
}

public class CraftSprint : RustPlugin
{
	readonly HashSet<string> _on = new HashSet<string>();
	readonly Dictionary<RustPlayer, CraftSprintMovement> _movement = new Dictionary<RustPlayer, CraftSprintMovement>();

	public override string Description => "Sprint while crafting: press the key to turn it on or off, then walk forward.";

	public override void OnLoaded()
	{
		AddTranslations( "pt", new Dictionary<string, string>
		{
			[Description] = "Corra enquanto fabrica: aperte a tecla para ligar ou desligar, depois ande para a frente.",
			["Sprint while crafting"] = "Correr enquanto fabrica",
			["Sprint while crafting: on"] = "Correr enquanto fabrica: ligado",
			["Sprint while crafting: off"] = "Correr enquanto fabrica: desligado"
		} );
		AddCommand( "craftsprint", Toggle, Description );
		foreach ( var player in Players ) OnPlayerConnected( player );
		Every( 0.05f, UpdateMovement );
	}

	public override void OnPlayerConnected( RustPlayer player ) =>
		SetKey( player, "toggle", T( player, "Sprint while crafting" ), "M", "/craftsprint" );

	void Toggle( ChatCommand command )
	{
		var player = command.Player;
		bool on = _on.Add( player.SteamId );
		if ( !on ) _on.Remove( player.SteamId );
		Notify( player, new PluginNotice { Text = T( player, on ? "Sprint while crafting: on" : "Sprint while crafting: off" ), Seconds = 1.5f } );
	}

	public override void OnPlayerDisconnected( RustPlayer player ) => Stop( player );

	public override void OnUnloaded()
	{
		foreach ( var player in Players ) Stop( player );
	}

	bool CanSprint( RustPlayer player, out bool strafing )
	{
		strafing = false;
		if ( !player.IsValid() || !_on.Contains( player.SteamId ) || player.IsDead || player.IsInjured || player.Watching || player.Seated || player.Parachuting
			|| player.Crafting?.IsCrafting != true || Playing( player ) != "" || BodyOf( player ) != "" ) return false;
		var controller = player.Controller;
		if ( !controller.IsValid() || !controller.UseInputControls || controller.IsSwimming || controller.IsDucking
			|| (controller.IsAirborne && !_movement.ContainsKey( player )) || player.Components.Get<PlayerTools>()?.IsAiming == true ) return false;

		var input = player.GameObject.Network.Owner ?? (player == RustPlayer.Local ? Connection.Local : null);
		if ( input == null || input.Down( "Duck" ) || !input.Down( "Forward" ) || input.Down( "Backward" ) ) return false;
		strafing = input.Down( "Left" ) != input.Down( "Right" );
		return !strafing || ServerConfig.SprintStrafe > 0f;
	}

	void UpdateMovement()
	{
		foreach ( var player in Players )
		{
			if ( CanSprint( player, out var strafing ) ) Apply( player, strafing );
			else Stop( player );
		}
	}

	void Apply( RustPlayer player, bool strafing )
	{
		float sprintBonus = strafing ? ServerConfig.SprintStrafe : 1f;
		float factor = (ServerConfig.EasyCrafting ? 1f : 2f) * (1f + sprintBonus);
		var current = player.PluginMovement;
		if ( !_movement.TryGetValue( player, out var movement ) ) _movement[player] = movement = new CraftSprintMovement { Original = current, Applied = current };
		else if ( current != movement.Applied ) movement.Original = current;

		var original = movement.Original;
		var next = new Vector3( Math.Clamp( original.x * factor, 0.1f, 5f ), original.y, original.z );
		if ( next != current ) SetMovement( player, next.x, next.y, next.z );
		movement.Applied = next;
	}

	void Stop( RustPlayer player )
	{
		if ( !_movement.Remove( player, out var movement ) || !player.IsValid() || player.PluginMovement != movement.Applied ) return;
		var original = movement.Original;
		SetMovement( player, original.x, original.y, original.z );
	}
}
