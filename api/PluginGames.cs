using System;
using System.Collections.Generic;
using System.Linq;

namespace RustLegacy;

/// <summary>A mini-game in the Games window (<c>RustPlugin.ListGame</c>): /games shows them all, the plugin's command its own.</summary>
public sealed class PluginGameInfo
{
	public string Title { get; set; } = "";
	/// <summary>The plugin's chat command, "arena": what refuses it (<c>CanRunCommand</c>) also refuses to enter through the window.</summary>
	public string Command { get; set; } = "";
	public string Description { get; set; } = "";
	/// <summary>As in <c>PluginNotice.Icon</c>.</summary>
	public string Icon { get; set; } = "sports_esports";
	public string Color { get; set; } = "#ccff00";
	/// <summary>Its picture on its card in the Games window, 16:9: a file of the game, or https; "": the game's own shot when it has one, else none.</summary>
	public string Cover { get; set; } = "";
	/// <summary>What the player who creates a match chooses (mode, place, stake), with the server's value in <c>Value</c>.</summary>
	public List<PluginMenuField> Fields { get; set; } = new();
	/// <summary>Other pages of the plugin, at the bottom of its tab: ranking, settings (<c>AdminOnly</c>).</summary>
	public List<PluginTile> Pages { get; set; } = new();
	/// <summary>Players choose the settings of their match; <c>false</c>: only admins.</summary>
	public bool PlayersCreate { get; set; } = true;
	/// <summary>Play button: the fullest public match, else a new one with the server's settings.</summary>
	public bool QuickPlay { get; set; } = true;
	/// <summary>Matches at the same time.</summary>
	public int MaxMatches { get; set; } = 8;
	/// <summary>Players a private match needs, with the server's settings. 0: this game never says who won (<c>MatchOver</c>), an evening of Party leaves it out.</summary>
	public int MinPlayers { get; set; }
	/// <summary>The most it takes.</summary>
	public int MaxPlayers { get; set; }
}

/// <summary>A match in progress or waiting for its players (<c>RustPlugin.Matches</c>).</summary>
public sealed class PluginMatch
{
	/// <summary>A single word, never used again while the plugin runs: a counter.</summary>
	public string Id { get; set; } = "";
	public string Mode { get; set; } = "";
	public string Place { get; set; } = "";
	/// <summary>"waiting 3 / 4", "round 2".</summary>
	public string State { get; set; } = "";
	public int Players { get; set; }
	public int MaxPlayers { get; set; }
	/// <summary>Nobody can enter any more (round started).</summary>
	public bool Closed { get; set; }
	/// <summary>By invitation; the game keeps the invitations.</summary>
	public bool Private { get; set; }
	/// <summary>The player it is shown to is in it, or has signed up for it.</summary>
	public bool Inside { get; set; }
	/// <summary>A private match that waits for its friends: this player, who opened it, may start it (<c>OnPluginCall( "start", [id] )</c>).</summary>
	public bool MayStart { get; set; }
	/// <summary>Asked before entering: "Stake: $500"; "": nothing.</summary>
	public string Ask { get; set; } = "";
	/// <summary>Its room, for the Watch button; null: it cannot be watched.</summary>
	[System.Text.Json.Serialization.JsonIgnore] public PluginRoom Room { get; set; }

	public bool Full => MaxPlayers > 0 && Players >= MaxPlayers;
}

/// <summary>Rules of the Games window. Pure logic, tested in tools/tests/RoomTests.</summary>
public static class PluginGames
{
	/// <summary>The games that have a picture in ui/games/shots.</summary>
	static readonly string[] Shots = { "animalhunt", "arena", "ball", "br", "build", "ctf", "duel", "horde", "infection", "lava", "murder", "prophunt", "race", "raidtraining", "ttt" };
	public static string CoverOf( PluginGameInfo game ) => !string.IsNullOrEmpty( game.Cover ) ? game.Cover : Shots.Contains( game.Command ) ? $"ui/games/shots/{game.Command}.jpg" : "";
	public const string Title = /*lang*/ "Games", Command = "games", CancelCommand = "cancel", PrivateField = "private";

	/// <summary>The public match to send someone to: the fullest with a place left; null: start one.</summary>
	public static PluginMatch Pick( IEnumerable<PluginMatch> matches ) => (matches ?? Array.Empty<PluginMatch>())
		.Where( m => !m.Private && !m.Closed && !m.Full && string.IsNullOrEmpty( m.Ask ) ).OrderByDescending( m => m.Players ).FirstOrDefault();

	const string TimeField = "time", FreezeField = "freeze";
	/// <summary>The times of day of a match, and their hour; null: the island's own sky.</summary>
	static readonly (string Name, float? Hour)[] Times = { (/*lang*/ "Dawn", 6.5f), (/*lang*/ "Day", 11f), (/*lang*/ "Sunset", 17.5f), (/*lang*/ "Night", 0f), (/*lang*/ "Same as the island", null) };

	/// <summary><c>RustPlugin.SkyFields</c>.</summary>
	public static List<PluginMenuField> SkyFields( string time ) => new()
	{
		new() { Id = TimeField, Label = /*lang*/ "Time of day", Type = "choice", Value = Times.Any( t => t.Name == time ) ? time : "Day", Options = Times.Select( t => t.Name ).ToList() },
		new() { Id = FreezeField, Label = /*lang*/ "Freeze time", Type = "toggle", Value = "1" },
	};

	/// <summary>What those fields say; without them (a match started by itself): the day, frozen. Null hour: the island's sky.</summary>
	public static (float? Hour, bool Frozen) Sky( Dictionary<string, string> options )
	{
		var time = options?.GetValueOrDefault( TimeField ) ?? "Day";
		return (Times.Any( t => t.Name == time ) ? Times.First( t => t.Name == time ).Hour : 11f, options?.GetValueOrDefault( FreezeField ) != "0");
	}

	public const string RandomPlace = /*lang*/ "Random", VotePlace = /*lang*/ "Vote";

	/// <summary><c>RustPlugin.PlaceField</c>.</summary>
	public static PluginMenuField PlaceField( List<string> places, string value, bool vote )
	{
		var options = (places ?? new()).Prepend( RandomPlace ).Concat( vote && places?.Count > 1 ? new[] { VotePlace } : Array.Empty<string>() ).ToList();
		return new() { Id = "place", Label = /*lang*/ "Place", Type = "choice", Value = options.Contains( value ) ? value : RandomPlace, Options = options };
	}

	/// <summary><c>RustPlugin.PickPlace</c>.</summary>
	public static string PickPlace( string picked, List<string> places ) =>
		places is null || places.Count == 0 ? "" : places.Contains( picked ) ? picked : places[Random.Shared.Next( places.Count )];

	/// <summary>What was picked for a new match, field by field; a missing or wrong word (a typed command): the server's value.</summary>
	public static Dictionary<string, string> Options( List<PluginMenuField> fields, IReadOnlyList<string> words )
	{
		var picked = new Dictionary<string, string>();
		for ( var i = 0; i < (fields?.Count ?? 0); i++ )
		{
			var f = fields[i];
			var word = i < (words?.Count ?? 0) ? words[i] : null;
			picked[f.Id] = word is null ? f.Value : f.Type switch
			{
				// without a list the window offers every item: the name goes to the plugin as it was sent, not checked here
				"item" when word != "" && f.Options is not { Count: > 0 } => word,
				// the window sends letters and digits only: "M4 + P250" comes as "M4  P250"
				"choice" or "item" => f.Options.FirstOrDefault( o => PluginForm.Clean( o ).Equals( word, StringComparison.OrdinalIgnoreCase ) ) ?? f.Value,
				"slider" or "number" => PluginForm.Snap( PluginForm.Number( word, PluginForm.Number( f.Value, f.Min ) ), f ),
				"toggle" => word == "1" ? "1" : "0",
				_ => word,
			};
		}
		return picked;
	}
}

/// <summary>The vote for the place of a match, while it waits for its players (<c>RustPlugin.ShowVote</c>).</summary>
public sealed class PlaceVote
{
	/// <summary>The places offered, drawn at random.</summary>
	public List<string> Choices { get; }
	readonly Dictionary<string, int> _votes = new();

	public PlaceVote( List<string> places, int choices = 3 ) => Choices = places.OrderBy( _ => Random.Shared.Next() ).Take( choices ).ToList();

	/// <summary>This player's choice, "1" for the first; they can change it. Answers its name, "" if the number does not exist.</summary>
	public string Cast( string steamId, string number )
	{
		if ( !int.TryParse( number, out var n ) || n < 1 || n > Choices.Count ) return "";
		_votes[steamId] = n - 1;
		return Choices[n - 1];
	}
	/// <summary>This player's choice, from 0 to 2; -1: has not voted.</summary>
	public int Of( string steamId ) => _votes.TryGetValue( steamId, out var n ) ? n : -1;
	public int Count( int choice ) => _votes.Values.Count( v => v == choice );
	public bool AllVoted( List<string> steamIds ) => steamIds.All( _votes.ContainsKey );
	/// <summary>The place with the most votes among these players; a tie or no vote: at random.</summary>
	public string Winner( List<string> steamIds )
	{
		var votes = Choices.Select( ( _, i ) => steamIds.Count( id => Of( id ) == i ) ).ToList();
		return PluginGames.PickPlace( "", Choices.Where( ( _, i ) => votes[i] == votes.Max() ).ToList() );
	}
}
