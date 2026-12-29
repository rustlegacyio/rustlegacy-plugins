// ChatGames: every 15 minutes, from 3 players online, a small game to win in the chat. The question and the prize show on a card at the
// right for 45 seconds; the first to write the answer wins money (with Economy) or an item. Five games:
//   math      mental arithmetic
//   scramble  an item's name with its letters mixed up
//   number    a number from 1 to 100; the card narrows down as players guess
//   type      a sentence to write, first come first served
//   quiz      the game's recipes, as they are on this server (another plugin may have changed them)
//   /game                 the best players
//   /game start [kind]    admins: start one now
// Words, sentences, prizes and delays are in plugins/config/ChatGames.json.
// Install: copy this file into the server's data folder, plugins/ChatGames.cs.
// Script engine rules: test objects with != null, no static fields that change, callbacks with one parameter at most.
using RustLegacy;

public class ChatGamesPrize
{
	public string Item { get; set; } = "";
	public int Amount { get; set; } = 1;
}

public class ChatGamesConfig
{
	/// <summary>0: only with /game start.</summary>
	public float EveryMinutes { get; set; } = 15f;
	public int MinPlayers { get; set; } = 3;
	public int Seconds { get; set; } = 45;
	/// <summary>The prize with Economy; 0: an item of Prizes, as without it.</summary>
	public long Money { get; set; } = 100;
	/// <summary>One of them, at random.</summary>
	public List<ChatGamesPrize> Prizes { get; set; } = new List<ChatGamesPrize>
	{
		P( "9mm Ammo", 40 ), P( "Large Medkit", 2 ), P( "Low Quality Metal", 10 ), P( "Shotgun Shells", 20 ), P( "Gunpowder", 50 ), P( "Cooked Chicken Breast", 10 ),
	};
	/// <summary>The games drawn: math, scramble, number, type, quiz.</summary>
	public List<string> Games { get; set; } = new List<string> { "math", "scramble", "number", "type", "quiz" };
	/// <summary>Names to unscramble.</summary>
	public List<string> Words { get; set; } = new List<string>
	{
		"Furnace", "Workbench", "Hatchet", "Revolver", "Shotgun", "Gunpowder", "Charcoal", "Leather", "Bandage", "Explosives", "Silencer", "Flashlight Mod",
		"Hunting Bow", "Kevlar Vest", "Sleeping Bag", "Supply Signal", "Metal Door", "Wood Planks", "Animal Fat", "Repair Bench", "Spike Wall", "Camp Fire",
	};
	public List<string> Sentences { get; set; } = new List<string>
	{
		"Never open the door at night", "That rock has seen better days", "Who took my sleeping bag", "Friendly until the first shot", "The bear was here first",
		"One more furnace and I sleep", "Trust nobody with a hatchet", "I only came for the wood",
	};
	/// <summary>Items the quiz asks about.</summary>
	public List<string> QuizItems { get; set; } = new List<string>
	{
		"Hunting Bow", "Revolver", "Pipe Shotgun", "Bolt Action Rifle", "Hatchet", "Pick Axe", "Furnace", "Workbench", "Repair Bench", "Bed", "Gunpowder",
		"Low Grade Fuel", "Explosive Charge", "F1 Grenade", "M4", "MP5A4", "P250", "Sleeping Bag", "Metal Door", "Large Medkit",
	};

	static ChatGamesPrize P( string item, int amount ) => new ChatGamesPrize { Item = item, Amount = amount };
}

public class ChatGamesData
{
	/// <summary>SteamID → games won.</summary>
	public Dictionary<string, int> Wins { get; set; } = new Dictionary<string, int>();
	public Dictionary<string, string> Names { get; set; } = new Dictionary<string, string>();
	/// <summary>SteamID → items won while dead or in a mini-game, handed over afterwards.</summary>
	public Dictionary<string, List<ChatGamesPrize>> Owed { get; set; } = new Dictionary<string, List<ChatGamesPrize>>();
}

public class ChatGames : RustPlugin
{
	const string Accent = "#ccff00";

	public override string Description => /*lang*/ "Small games to win in the chat: math, scrambled words, a hidden number, a quiz. /game";

	ChatGamesConfig _config;
	ChatGamesData _data;
	/// <summary>The game under way; "" when there is none.</summary>
	string _game = "";
	string _title = "";
	string _question = "";
	string _answer = "";
	/// <summary>Its first letter, once half of the time has gone by and only for a word to find.</summary>
	string _hint = "";
	/// <summary>The item to win without Economy, drawn with the question: everyone knows what they play for.</summary>
	ChatGamesPrize _prize;
	float _endsAt;
	/// <summary>RealTime of the next game that starts by itself.</summary>
	float _nextAt;
	/// <summary>number: what is still possible. The card is sent again when it changed, once a second at most.</summary>
	int _low;
	int _high;
	bool _narrowed;

	public override string TileNote( RustPlayer player ) => _game != "" ? /*lang*/ "On now" : "";

	public override void OnLoaded()
	{
		_config = LoadConfig<ChatGamesConfig>();
		_config.Seconds = Math.Clamp( _config.Seconds, 10, 300 );
		_data = LoadData<ChatGamesData>();
		AddCommand( "game", OnGame, /*lang*/ "Chat games: the best players" );
		AddTile( new PluginTile { Label = /*lang*/ "Chat games", Command = "/game", Icon = "forum", Category = "Play", Description = /*lang*/ "The best players" } );
		Every( 1f, Tick );
		Every( 10f, PayOwed );
		if ( _config.EveryMinutes <= 0f ) return;
		_nextAt = RealTime.Now + EverySeconds();
		Every( EverySeconds(), StartAlone );
	}

	public override void OnPlayerConnected( RustPlayer player )
	{
		if ( _game != "" ) Card( player );
	}

	void OnGame( ChatCommand cmd )
	{
		var p = cmd.Player;
		if ( cmd.Arg( 0 ) != "start" ) { Board( p ); return; }
		if ( !IsAdmin( p ) ) { Reply( p, /*lang*/ "/game start is for admins." ); return; }
		if ( _game != "" ) { Reply( p, /*lang*/ "A game is already under way." ); return; }
		var kind = cmd.Arg( 1 );
		Start( kind == "math" || kind == "scramble" || kind == "number" || kind == "type" || kind == "quiz" ? kind : "" );
		CloseMenu( p );
	}

	float EverySeconds() => Math.Max( 1f, _config.EveryMinutes ) * 60f;

	void StartAlone()
	{
		_nextAt = RealTime.Now + EverySeconds();
		if ( _game == "" && PlayerCount >= _config.MinPlayers ) Start( "" );
	}

	// ------------------------------------------------------------------ questions

	string Pick( List<string> list ) => list.Count == 0 ? "" : list[Game.Random.Int( 0, list.Count - 1 )];

	/// <summary>Starts a game of this kind ("": drawn). One that cannot be made (an empty list, no recipe) becomes math.</summary>
	void Start( string kind )
	{
		if ( kind == "" ) kind = Pick( _config.Games );
		_question = "";
		_hint = "";
		_prize = _config.Prizes.Count > 0 ? _config.Prizes[Game.Random.Int( 0, _config.Prizes.Count - 1 )] : null;
		if ( kind == "scramble" ) Scramble();
		else if ( kind == "number" ) Number();
		else if ( kind == "type" ) Sentence();
		else if ( kind == "quiz" ) Quiz();
		if ( _question == "" ) { kind = "math"; Sums(); }
		_game = kind;
		_endsAt = RealTime.Now + _config.Seconds;
		// a sentence to type is on the card only: in the chat it could be copied
		Broadcast( Lang.Msg( "<color={0}>{1}</color>  {2}", Accent, Lang.Phrase( _title ), kind == "type" ? Lang.Msg( "It is on your screen." ) : _question ) );
		foreach ( var p in Players ) Card( p );
	}

	void Sums()
	{
		_title = /*lang*/ "Quick math";
		var a = Game.Random.Int( 3, 12 );
		var b = Game.Random.Int( 3, 12 );
		var c = Game.Random.Int( 2, 40 );
		var plus = Game.Random.Int( 0, 1 ) == 0 || c >= a * b;
		_question = $"{a} x {b} {(plus ? "+" : "-")} {c} = ?";
		_answer = (plus ? a * b + c : a * b - c).ToString();
	}

	void Scramble()
	{
		_title = "Unscramble this item";   // not translated, nor its letters: the answer to write is the English name
		_answer = Pick( _config.Words );
		// each word keeps its place
		var mixed = "";
		foreach ( var word in _answer.Split( ' ' ) ) mixed += (mixed == "" ? "" : " ") + Mix( word.ToUpperInvariant() );
		_question = mixed;
	}

	string Mix( string word )
	{
		for ( var go = 0; go < 10; go++ )
		{
			var left = word;
			var mixed = "";
			while ( left.Length > 0 )
			{
				var i = Game.Random.Int( 0, left.Length - 1 );
				mixed += left.Substring( i, 1 );
				left = left.Remove( i, 1 );
			}
			if ( mixed != word ) return mixed;
		}
		return word;
	}

	void Number()
	{
		_title = /*lang*/ "Guess the number";
		_low = 1;
		_high = 100;
		_narrowed = false;
		_answer = Game.Random.Int( 1, 100 ).ToString();
		_question = Lang.Msg( "Between {0} and {1}", _low, _high );
	}

	void Sentence()
	{
		_title = /*lang*/ "First to write it";
		_answer = Pick( _config.Sentences );
		_question = _answer;
	}

	/// <summary>Asked from the recipe as it is now. Two ingredients or more: what do they make? One: how many does it take?</summary>
	void Quiz()
	{
		var item = Pick( _config.QuizItems );
		var recipe = item == "" ? null : RecipeOf( item );
		if ( recipe == null || recipe.Ingredients.Count == 0 ) return;
		var names = new List<string>( recipe.Ingredients.Keys );
		if ( names.Count > 1 )
		{
			_title = "What do they make?";   // not translated, nor the ingredients: the answer to write is the English name
			_answer = item;
			foreach ( var name in names ) _question += (_question == "" ? "" : " + ") + $"{recipe.Ingredients[name]} {name}";
			return;
		}
		_title = /*lang*/ "Recipe quiz";
		_answer = recipe.Ingredients[names[0]].ToString();
		_question = Lang.Msg( "How many {0} to craft {1}?", Lang.Name( names[0] ), Lang.Name( item ) );
	}

	// ------------------------------------------------------------------ the game

	bool Paid() => _config.Money > 0 && HasPlugin( "Economy" );

	string PrizeText() => Paid() ? CallPlugin( "Economy", "format", _config.Money.ToString() ) : _prize != null ? Lang.Msg( "{0} x {1}", _prize.Amount, Lang.Name( _prize.Item ) ) : "";

	/// <summary>The question, the prize and the time left, at the right of the screen.</summary>
	void Card( RustPlayer p )
	{
		var prize = PrizeText();
		SetHud( p, "card", new PluginHudBlock
		{
			X = 100, Y = 38, Look = "card", Color = Accent, Bar = (_endsAt - RealTime.Now) / _config.Seconds, Countdown = Math.Max( 1f, _endsAt - RealTime.Now ),
			Text = Lang.Msg( "<color={0}><size=15>{1}</size></color>\n<b><size=22>{2}</size></b>{3}\n<size=14>{4}   {time}</size>", Accent, Lang.Phrase( _title ), _question,
				_hint == "" ? "" : Lang.Msg( "\n<size=16>{0}</size>", _hint ), prize == "" ? Lang.Msg( "Answer in the chat" ) : Lang.Msg( "Answer in the chat to win <b>{0}</b>", prize ) ),
			Css = "max-width: 420px", TextCss = "text-align: center", BarCss = "height: 4px; border-width: 0px",
		} );
	}

	void Tick()
	{
		if ( _game == "" ) return;
		if ( RealTime.Now >= _endsAt )
		{
			Broadcast( _game == "type" ? /*lang*/ "Nobody wrote it in time." : Lang.Msg( "Time is up. The answer was <b>{0}</b>.", _answer ) );
			Stop();
		}
		else if ( _game == "number" && _narrowed )
		{
			_narrowed = false;
			_question = Lang.Msg( "Between {0} and {1}", _low, _high );
			foreach ( var p in Players ) Card( p );
		}
		else if ( _hint == "" && _endsAt - RealTime.Now < _config.Seconds / 2f && (_game == "scramble" || _title == "What do they make?") )
		{
			_hint = Lang.Msg( "It starts with {0}", _answer.Substring( 0, 1 ).ToUpperInvariant() );
			foreach ( var p in Players ) Card( p );
		}
	}

	void Stop()
	{
		_game = "";
		foreach ( var p in Players ) RemoveHud( p, "card" );
	}

	/// <summary>Letters and digits only, in lower case: "hand cannon." is HandCannon.</summary>
	string Plain( string text )
	{
		var plain = "";
		foreach ( var c in text.ToLowerInvariant() ) if ( char.IsLetterOrDigit( c ) ) plain += c.ToString();
		return plain;
	}

	public override string OnPlayerChat( RustPlayer player, string message )
	{
		if ( _game == "" || RealTime.Now >= _endsAt ) return null;
		var said = Plain( message );
		if ( said == Plain( _answer ) )
		{
			Stop();
			// kept now: another game may start before the delay ends
			var answer = _answer;
			var item = _prize;
			var prize = PrizeText();
			After( 0.3f, () => Won( player, answer, item, prize ) );   // their line shows first
			return null;
		}
		int guess = 0;
		if ( _game != "number" || !int.TryParse( said, out guess ) || guess < _low || guess > _high ) return null;
		if ( guess < int.Parse( _answer ) ) _low = guess + 1;
		else _high = guess - 1;
		_narrowed = true;
		return null;
	}

	void Won( RustPlayer p, string answer, ChatGamesPrize item, string prize )
	{
		if ( !p.IsValid() ) return;
		var id = p.SteamId;
		_data.Wins[id] = Wins( id ) + 1;
		_data.Names[id] = p.DisplayName;
		if ( Paid() ) CallPlugin( "Economy", "give", id, _config.Money.ToString() );
		else if ( item != null )
		{
			if ( !_data.Owed.ContainsKey( id ) ) _data.Owed[id] = new List<ChatGamesPrize>();
			_data.Owed[id].Add( item );
		}
		SaveData( _data );
		foreach ( var other in Players )
			Notify( other, new PluginNotice { Title = Lang.Msg( "{0} wins", p.DisplayName ), Text = prize == "" ? Lang.Msg( "<b>{0}</b>", answer ) : Lang.Msg( "<b>{0}</b>   {1}", answer, prize ), Icon = "emoji_events", Color = Accent, Seconds = 6, Sound = other == p ? "plugin_win" : "" } );
		PayOwed();
	}

	/// <summary>Items won: at once, or once the winner is alive and out of a mini-game (they would be lost there).</summary>
	void PayOwed()
	{
		if ( _data.Owed.Count == 0 ) return;
		foreach ( var p in Players )
		{
			if ( !_data.Owed.ContainsKey( p.SteamId ) || p.IsDead || Playing( p ) != "" ) continue;
			var owed = _data.Owed[p.SteamId];
			_data.Owed.Remove( p.SteamId );
			SaveData( _data );   // written first: a crash never pays twice
			foreach ( var won in owed )
			{
				if ( ItemImage( won.Item ) == "" ) { Puts( $"no item called '{won.Item}': check the prizes in the settings" ); continue; }
				var left = Give( p, won.Item, won.Amount );
				if ( left <= 0 ) continue;
				Give( RoomOf( p ) != null ? RoomOf( p ).SpawnLootBag( p.WorldPosition, /*lang*/ "Prize", "woodland", 600f, 20 ) : SpawnLootBag( p.WorldPosition, /*lang*/ "Prize", "woodland", 600f, 20 ), won.Item, left );
				Reply( p, /*lang*/ "Your inventory is full: the rest is in the bag at your feet." );
			}
		}
	}

	// ------------------------------------------------------------------ window

	int Wins( string id ) => _data.Wins.ContainsKey( id ) ? _data.Wins[id] : 0;

	void Board( RustPlayer p )
	{
		var mine = Wins( p.SteamId );
		var rank = 1;
		foreach ( var id in _data.Wins.Keys ) if ( _data.Wins[id] > mine ) rank++;
		var menu = new PluginMenu { Title = /*lang*/ "Chat games", Icon = "forum", Color = Accent };
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Your wins", Value = $"{mine:#,0}", Icon = "emoji_events" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Your rank", Value = mine == 0 ? "-" : $"#{rank}", Icon = "leaderboard" } );
		menu.Stats.Add( new PluginMenuStat { Label = /*lang*/ "Prize", Value = Paid() ? PrizeText() : /*lang*/ "Items", Icon = "redeem" } );
		var top = new List<string>( _data.Wins.Keys );
		for ( var i = 0; i < top.Count && i < 10; i++ )
		{
			var best = i;
			for ( var j = i + 1; j < top.Count; j++ ) if ( _data.Wins[top[j]] > _data.Wins[top[best]] ) best = j;
			var id = top[best];
			top[best] = top[i];
			top[i] = id;
			menu.Buttons.Add( new PluginMenuButton
			{
				Group = /*lang*/ "Best players", Label = Lang.Msg( "<b>#{0}</b>  {1}", i + 1, _data.Names.ContainsKey( id ) ? _data.Names[id] : Lang.Msg( "Someone" ) ), Note = _data.Wins[id] == 1 ? /*lang*/ "1 win" : Lang.Msg( "<b>{0} wins</b>", $"{_data.Wins[id]:#,0}" ),   // bold already: "{0} wins" is the other text, a player who wins
				Selected = id == p.SteamId, Color = i == 0 ? "#ffd700" : i == 1 ? "#c0c0c0" : i == 2 ? "#cd7f32" : "",
			} );
		}
		if ( _game != "" ) menu.Text = Lang.Msg( "On now: <b>{0}</b>. Close this window and answer in the chat.", Lang.Phrase( _title ) );
		else if ( top.Count == 0 ) menu.Text = /*lang*/ "Nobody has won yet.";
		if ( IsAdmin( p ) )
		{
			StartButton( menu, /*lang*/ "Math", "calculate", "math" );
			StartButton( menu, /*lang*/ "Scramble", "shuffle", "scramble" );
			StartButton( menu, /*lang*/ "Number", "tag", "number" );
			StartButton( menu, /*lang*/ "Sentence", "keyboard", "type" );
			StartButton( menu, /*lang*/ "Quiz", "quiz", "quiz" );
		}
		if ( _config.EveryMinutes > 0f )
			menu.Footer = PlayerCount >= _config.MinPlayers ? Lang.Msg( "The next game in {0} min. The first right answer in the chat wins.", (int)Math.Max( 1f, MathF.Ceiling( (_nextAt - RealTime.Now) / 60f ) ) ) : Lang.Msg( "A game every {0} min, with at least {1} players online.", $"{_config.EveryMinutes:0}", _config.MinPlayers );
		ShowMenu( p, menu );
	}

	void StartButton( PluginMenu menu, string label, string icon, string kind ) =>
		menu.Buttons.Add( new PluginMenuButton { Group = /*lang*/ "Start one now (admins)", Label = label, Icon = icon, Command = $"/game start {kind}", Disabled = _game != "" } );
}
