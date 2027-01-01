using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 087: "you may …; when you do, …" for a payment, a sacrifice, a discard or an exile, copies of spells just cast, and what several creatures gain for a turn.</summary>
public sealed class Parcel087Tests : CardPlay
{
    /// <summary>
    /// Answers each choice of objects with the next part of the aims ("Foe;Mine|Other;-", "-" for none, "Foe of Foe|Mine" when just these must be offered), options
    /// with the next of the words said, numbers with the next number (else the most), and yes but to what has <see cref="No"/> in it. Keeps what was asked.
    /// </summary>
    sealed class Say : IDecisionMaker
    {
        public readonly Queue<string> Aims = new(), Says = new();
        public readonly Queue<int> Numbers = new();
        public readonly List<string> Log = [], Faults = [];
        public readonly Do Rest = new();
        public string No;

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name.Split(" // ")[0].Split(',')[0] : "?";

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case YesNo asked:
                    var yes = No is null || !No.Split('|').Any(x => asked.Prompt.Contains(x, StringComparison.OrdinalIgnoreCase));
                    Log.Add($"{asked.Prompt} -> {yes}");
                    return new DecisionResponse(Yes: yes);
                case ChooseNumber n:
                    var number = Numbers.Count > 0 ? Numbers.Dequeue() : n.Max;
                    Log.Add($"{n.Prompt} {n.Min}..{n.Max} -> {number}");
                    if (number < n.Min || number > n.Max)
                        Faults.Add($"{number} not in {n.Min}..{n.Max}");
                    return new DecisionResponse(Number: number);
                case ChooseOne one:
                    var at = Says.Count > 0 ? one.Options.FindIndex(x => x.Contains(Says.Peek(), StringComparison.OrdinalIgnoreCase)) : 0;
                    Log.Add($"{one.Prompt} [{string.Join(" / ", one.Options.Take(12))}] -> {at}");
                    if (Says.Count > 0 && at >= 0)
                        Says.Dequeue();
                    return DecisionResponse.Choose(Math.Max(0, at));
                case ChooseTargets targets:
                    var offered = string.Join("|", targets.Candidates.Select(x => NameOf(state, x)).Order(StringComparer.Ordinal));
                    Log.Add($"{targets.Prompt} {targets.Min}..{targets.Max} of {offered} -> {(Aims.Count > 0 ? Aims.Peek() : "?")}");
                    if (Aims.Count == 0)
                        return Rest.Decide(state, decision);
                    // (A card with "of" in its name is no list of what must be offered.)
                    var aim = Aims.Peek().Split('|').All(n => targets.Candidates.Any(x => NameOf(state, x) == n)) ? [Aims.Dequeue()] : Aims.Dequeue().Split(" of ", 2);
                    if (aim.Length > 1 && aim[1] != offered)
                        Faults.Add($"offered {offered}, not {aim[1]}");
                    if (aim[0] == "-")
                        return DecisionResponse.Of(Array.Empty<TargetRef>());
                    List<TargetRef> picked = [];
                    foreach (var name in aim[0].Split('|'))
                    {
                        var found = targets.Candidates.Where(x => NameOf(state, x) == name && !picked.Contains(x)).Take(1).ToList();
                        if (found.Count == 0)
                            Faults.Add($"no {name} among {offered}");
                        picked.AddRange(found);
                    }
                    if (picked.Count >= targets.Min && picked.Count <= targets.Max)
                        return DecisionResponse.Of(picked);
                    Faults.Add($"{picked.Count} chosen of {targets.Min}..{targets.Max}");
                    return Rest.Decide(state, decision);
                default:
                    return Rest.Decide(state, decision);
            }
        }

        public string Told() => string.Join("\n", Log);
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Say[]> _says = [];

    static Say Of(Game game, PlayerId? who = null) => _says.TryGetValue(game, out var says) ? says[(who ?? P0).Value] : throw new InvalidOperationException();

    static Game Open(string aims = "", string says = "", string no = null, params int[] numbers)
    {
        Say[] both = [new(), new()];
        var game = Start(both[0], both[1]);
        _says.Add(game, both);
        // A fight tells the attackers and blockers to the decision makers it finds here.
        _agents.Remove(game);
        _agents.Add(game, [both[0].Rest, both[1].Rest]);
        Tell(game, aims, says, no, numbers);
        return game;
    }

    /// <summary>What a player answers from now on.</summary>
    static void Tell(Game game, string aims = "", string says = "", string no = null, int[] numbers = null, PlayerId? who = null)
    {
        var say = Of(game, who);
        say.Aims.Clear(); say.Says.Clear(); say.Numbers.Clear();
        foreach (var aim in aims.Split(';', StringSplitOptions.RemoveEmptyEntries)) say.Aims.Enqueue(aim);
        foreach (var word in says.Split(';', StringSplitOptions.RemoveEmptyEntries)) say.Says.Enqueue(word);
        foreach (var number in numbers ?? []) say.Numbers.Enqueue(number);
        say.No = no;
    }

    /// <summary>"Foe 3/3 Zombie white {3}" (a green 2/2 Bear unless said), "Rock is Artifact {2}", "Snack is Artifact:Food", or a card of the corpus.</summary>
    static CardDefinition Card(string name)
    {
        if (Regex.Match(name, @"^(\S+) is ([\w-]+)(?::([\w-]+))?(?: (\{\S+))?$") is { Success: true } thing)
            return Thing(thing.Groups[1].Value, thing.Groups[4].Success ? thing.Groups[4].Value : "{2}", thing.Groups[2].Value.Split('-')) with { Subtypes = [.. thing.Groups[3].Value.Split('-', StringSplitOptions.RemoveEmptyEntries)] };
        if (Regex.Match(name, @"^(\S+) (\d+)/(\d+)(?: ([A-Z][\w-]+))?(?: (white|blue|black|red|green))?(?: (\{\S+))?$") is not { Success: true } made)
            return Named(name);
        var cost = made.Groups[6].Success ? made.Groups[6].Value : made.Groups[5].Value switch { "white" => "{1}{W}", "blue" => "{1}{U}", "black" => "{1}{B}", "red" => "{1}{R}", _ => "{1}{G}" };
        return Cards.Vanilla(made.Groups[1].Value, cost, int.Parse(made.Groups[2].Value), int.Parse(made.Groups[3].Value), made.Groups[4].Success ? made.Groups[4].Value.Split('-') : ["Bear"]);
    }

    /// <summary>
    /// Puts down what is listed: "2 tapped Forest, their Foe 2/2, grave Shock, their hand Forest, library Shock, token Mine 2/2, with Flying Mine 2/2, grown Mine 2/2" (a
    /// +1/+1 counter); "top Shock, top Forest" leaves Shock on top.
    /// </summary>
    static ObjectId[] Lay(Game game, string board)
    {
        List<ObjectId> all = [];
        List<(CardDefinition Card, PlayerId Who)> tops = [];
        foreach (var item in board.Split(", ", StringSplitOptions.RemoveEmptyEntries))
        {
            var (who, zone, times, tapped, grown, top, token, rest) = (P0, Zone.Battlefield, 1, false, 0, false, false, item);
            List<string> keywords = [];
            while (true)
            {
                var word = rest.Split(' ')[0];
                if (int.TryParse(word, out var number)) times = number;
                else if (word == "their") who = P1;
                else if (word == "grave") zone = Zone.Graveyard;
                else if (word == "exiled") zone = Zone.Exile;
                else if (word == "hand") zone = Zone.Hand;
                else if (word == "library") zone = Zone.Library;
                else if (word == "top") top = true;
                else if (word == "token") token = true;
                else if (word == "tapped") tapped = true;
                else if (word == "grown") grown++;
                else if (word == "with") { rest = rest[5..]; keywords.Add(rest.Split(' ')[0]); word = keywords[^1]; }
                else break;
                rest = rest[(word.Length + 1)..];
            }
            var card = Card(rest);
            if (token) card = card with { IsToken = true };
            if (keywords.Count > 0) card = card with { Keywords = [.. card.Keywords, .. keywords] };
            for (var i = 0; i < times; i++)
            {
                if (top) { tops.Add((card, who)); continue; }
                var it = Put(game, card, who, zone);
                if (tapped) game.Emit(new Tapped(it));
                if (grown > 0) game.Emit(new CountersChanged(it, "+1/+1", grown));
                all.Add(it);
            }
        }
        foreach (var (card, who) in Enumerable.Reverse(tops))
            all.Add(Top(game, card, who));
        if (game.State.Stack.Count == 0) Settle(game);
        return [.. all];
    }

    static ObjectId Id(Game game, string name) => game.State.All.Where(x => x.Card.Name.Split(" // ")[0] == name || x.Card.Name.StartsWith(name + ",") || x.Card.Name.StartsWith(name + " ") || x.OriginalCard?.Name == name).OrderBy(x => x.Card.Name != name).ThenBy(x => x.Zone == Zone.Library).Select(x => (ObjectId?)x.Id).FirstOrDefault() ?? throw new InvalidOperationException($"no {name}");

    static int Energy(Game game) => game.P0().Energy;

    /// <summary>What an item says, as it is: "Foe grave", "Foe 3/3", "Foe x2" (+1/+1 counters), "Foe +Flying", "Foe tapped", "Foe theirs", "life 23", "their hand 2", "Saga lore=2", "Foe damage=1", "lands 2" (untapped ones).</summary>
    static string AsItIs(Game game, string item)
    {
        var at = item.LastIndexOf(' ');
        var (name, what) = (item[..at], item[(at + 1)..]);
        var who = name.StartsWith("their ") ? P1 : P0;
        switch (name.Replace("their ", ""))
        {
            case "life": return $"{name} {Life(game, who)}";
            case "hand": return $"{name} {Hand(game, who)}";
            case "library": return $"{name} {Library(game, who)}";
            case "grave": return $"{name} {game.State.Player(who).Graveyard.Count}";
            case "tokens": return $"{name} {Tokens(game, who).Count}";
            case "energy": return $"{name} {Energy(game)}";
            case "lands": return $"{name} {game.State.Battlefield.Count(x => x.Controller == who && !x.Tapped && x.Card.Types.Contains("Land"))}";
        }
        var id = Id(game, name);
        var it = game.State.Object(id);
        return name + " " + (what switch
        {
            _ when what.Contains('=') => what.Split('=')[0] is var kind && kind == "damage" ? $"damage={it.Damage}" : $"{kind}={Counters(game, id, kind)}",
            _ when Regex.IsMatch(what, @"^-?\d+/-?\d+$") => it.Zone == Zone.Battlefield ? PT(game, id) : it.Zone.ToString(),
            _ when Regex.IsMatch(what, @"^x\d+$") => $"x{Counters(game, id)}",
            _ when what[0] is '+' or '-' => (Has(game, id, what[1..]) ? "+" : "-") + what[1..],
            "tapped" or "untapped" => it.Tapped ? "tapped" : "untapped",
            "mine" or "theirs" => it.Controller == P0 ? "mine" : "theirs",
            "top" => it.Zone == Zone.Library && game.State.Player(it.Owner).Library[0] == id ? "top" : "elsewhere",
            _ => it.Zone switch { Zone.Graveyard => "grave", Zone.Battlefield => "field", var zone => zone.ToString().ToLowerInvariant() },
        });
    }

    /// <summary>The board is as said, and all that was to be chosen has been asked.</summary>
    static void Shows(Game game, string after)
    {
        var said = after.TrimEnd().Split(", ", StringSplitOptions.RemoveEmptyEntries);
        var (wanted, found) = (string.Join(", ", said), string.Join(", ", said.Select(x => AsItIs(game, x))));
        var left = string.Join(";", new[] { P0, P1 }.SelectMany(x => Of(game, x).Faults.Concat(Of(game, x).Aims).Concat(Of(game, x).Says)));
        Assert.True(wanted == found && left == "", $"\nExpected: {wanted}\nActual:   {found}\n  Expected asked: {left}\n{Regex.Replace(Of(game).Told() + "\nTHEIRS " + Of(game, P1).Told(), "(?m)^", "Expected > ")}");
    }

    /// <summary>Casts a card from the hand for exactly this mana, all of which it takes.</summary>
    static ObjectId Buy(Game game, string name, string mana, bool settle = true)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Spend(game, card, mana, settle: settle);
        return card;
    }

    /// <summary>Casts or plays a card from where it is for exactly this mana.</summary>
    static void Spend(Game game, ObjectId card, string mana, PlayerId? by = null, bool settle = true, bool other = false)
    {
        var who = by ?? P0;
        Assert.True(MayPlay(game, card, mana, who), $"{game.State.Object(card).Card.Name} can't be played for {mana}");
        var ways = game.LegalActions(who).Where(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card).ToList();
        game.Take(other ? ways.First(x => x is CastSpell { Alternative: not -1 }) : ways[0], who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle)
            Settle(game);
    }

    static bool MayPlay(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static ObjectId[] Ids(Game game, string names) => [.. names.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => Id(game, x))];

    static (ObjectId, ObjectId)[] Blocks(Game game, string blocks) => [.. blocks.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => (Id(game, x.Split('>')[0]), Id(game, x.Split('>')[1])))];

    /// <summary>A whole combat of the active player: "Mine|Other" attack, "Foe>Mine" blocks.</summary>
    static void Fights(Game game, string attackers, string blocks = "") => Fight(game, Ids(game, attackers), Blocks(game, blocks));

    /// <summary>A combat up to where <paramref name="last"/> has been done.</summary>
    static void Until(Game game, Step last, string attackers, string blocks = "")
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage }.TakeWhile(x => x <= last))
            Combat(game, step, Ids(game, attackers), Blocks(game, blocks));
    }

    static string Blocking(Game game, string attackers, string blocks)
    {
        Until(game, Step.DeclareBlockers, attackers, blocks);
        return string.Join(" ", Blocks(game, blocks).Where(x => game.State.Object(x.Item1).Blocks(x.Item2)).Select(x => $"{Short(game, x.Item1)}>{Short(game, x.Item2)}"));
    }

    static string Short(Game game, ObjectId id) => game.State.Object(id).Card.Name.Split(',')[0].Split(' ')[0];

    static string Attacking(Game game) => string.Join("|", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));

    /// <summary>Begins my next turn up to its first main phase, as the game does: a Saga gets its lore counter.</summary>
    static void MyMain(Game game)
    {
        Next(game, P0, Step.Upkeep);
        Combat(game, Step.Main1, []);
    }

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).GroupBy(x => x).Select(x => $"{x.Count()} x {x.Key}").Order());

    /// <summary>The card cast on this board, and what comes of it.</summary>
    static Game Played(string card, string mana, string board, string after, string aims = "", string no = null, string says = "", params int[] numbers)
    {
        var game = Open(aims, says, no, numbers);
        Lay(game, board);
        Buy(game, card, mana);
        Shows(game, after);
        return game;
    }

    /// <summary>The card cast, then a step of my turn begun on this board.</summary>
    static Game Begun(Step step, string card, string mana, string board, string after, string aims = "", string no = null, string says = "", params int[] numbers)
    {
        var game = Open();
        Buy(game, card, mana);
        Lay(game, board);
        Tell(game, aims, says, no, numbers);
        Begin(game, step);
        Shows(game, after);
        return game;
    }

    /// <summary>The card cast, then a whole combat on this board.</summary>
    static Game Fought(string card, string mana, string board, string attackers, string blocks, string after, string aims = "", string no = null, string says = "", params int[] numbers)
    {
        var game = Open();
        Buy(game, card, mana);
        Lay(game, board);
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, says, no, numbers);
        Fights(game, attackers, blocks);
        Shows(game, after);
        return game;
    }

    static int PoolOf(Game game, Color color) => game.P0().Pool.Of(color);

    [Theory]
    [InlineData("", "", "", null, "their life 13, grave 7, History field, Swamp field, Shock grave, Early grave")]
    [InlineData("their Wall 0/3, ", "Wall>Eivor", "", "", "their life 16, grave 6, History grave, Swamp grave, Shock grave, Early grave")]
    public void Eivor_mills_for_the_damage_and_keeps_a_saga_and_a_land_of_it(string wall, string blocks, string aims, string no, string after)
    {
        var game = Open();
        Lay(game, wall + "grave The Eldest Reborn, grave Early is Enchantment, top History of Benalia, top Swamp, top 5 Shock");
        Buy(game, "Eivor, Wolf-Kissed", "{3}{R}{G}{W}");
        game.Emit(new SummoningSicknessCleared(P1));
        Tell(game, aims, no: no);
        Fights(game, "Eivor", blocks);
        Shows(game, after + ", The Eldest Reborn grave");
    }

    [Theory]
    [InlineData(null, null, "Mine hand, Theirs hand", 2)]
    [InlineData(null, "", "Mine hand, Theirs library", 1)]
    [InlineData("", null, "Mine library, Theirs hand", 1)]
    public void Noble_Benefactor_lets_each_player_search_and_only_who_did_shuffles(string mine, string theirs, string after, int shuffles)
    {
        var game = Open();
        var it = Buy(game, "Noble Benefactor", "{2}{U}");
        Lay(game, "library Mine 1/1, their library Theirs 1/1");
        Tell(game, mine is null ? "Mine" : "", no: mine);
        Tell(game, theirs is null ? "Theirs" : "", no: theirs, who: P1);
        var before = game.Log.OfType<LibraryShuffled>().Count();
        Dies(game, it);
        Shows(game, after);
        var shuffled = game.Log.OfType<LibraryShuffled>().Skip(before).Select(x => x.Player).ToList();
        Assert.Equal(shuffles, shuffled.Distinct().Count());
        Assert.Equal((mine is null, theirs is null), (shuffled.Contains(P0), shuffled.Contains(P1)));
    }

    [Fact]
    public void Cosmic_Crucible_copies_one_noncreature_spell_a_turn_that_I_choose()
    {
        var game = Open();
        Buy(game, "Cosmic Crucible", "{4}{G}{U}");
        Lay(game, "their Foe 3/3");
        Tell(game, no: "copy");
        Buy(game, "Llanowar Elves", "{G}");
        Tell(game, "P1", no: "copy");
        Buy(game, "Shock", "{R}");
        Shows(game, "their life 18");
        Tell(game, "P1;Foe");
        Buy(game, "Shock", "{R}");
        Shows(game, "their life 16, Foe damage=2");
        Tell(game, "P1");
        Buy(game, "Shock", "{R}");
        Shows(game, "their life 14, Foe damage=2");
        Next(game, P1);
        Tell(game, "P0", who: P1);
        Cast(game, "Shock", P1);
        Shows(game, "life 18");
        Next(game, P0);
        Tell(game);
        Buy(game, "Sol Ring", "{1}");
        Assert.Equal("1 x Colorless Artifact", Made(game));
    }

    [Fact]
    public void Cosmic_Crucible_makes_four_mana_as_my_first_main_phase_begins()
    {
        var game = Open();
        Buy(game, "Cosmic Crucible", "{4}{G}{U}");
        Next(game, P1);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        Next(game, P0, Step.Upkeep);
        Tell(game, says: "Red;Red;White;Blue");
        Begin(game, Step.Main1);
        Assert.Equal(4, game.State.Player(P0).Pool.Total);
        Assert.Equal((2, 1, 1), (PoolOf(game, Color.Red), PoolOf(game, Color.White), PoolOf(game, Color.Blue)));
    }

    [Fact]
    public void Chancellor_of_Tales_copies_an_adventure_and_not_the_creature_or_another_spell()
    {
        var game = Open();
        var it = Buy(game, "Chancellor of Tales", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        Lay(game, "their Foe 3/3");
        Tell(game, "P1");
        Buy(game, "Shock", "{R}");
        Shows(game, "their life 18");
        var giant = Put(game, "Bonecrusher Giant // Stomp", P0, Zone.Hand);
        Tell(game, "P1;Foe");
        Spend(game, giant, "{1}{R}", other: true);
        Shows(game, "their life 16, Foe damage=2, Bonecrusher exile");
        Tell(game);
        Spend(game, giant, "{2}{R}");
        Shows(game, "Bonecrusher field, tokens 0");
        Tell(game, no: "copy");
        Spend(game, Put(game, "Flaxen Intruder // Welcome Home", P0, Zone.Hand), "{5}{G}{G}", other: true);
        Shows(game, "tokens 3");
        Tell(game);
        Spend(game, Put(game, "Flaxen Intruder // Welcome Home", P0, Zone.Hand), "{5}{G}{G}", other: true);
        Shows(game, "tokens 9");
    }

    [Fact]
    public void Swarm_Intelligence_copies_my_instants_and_sorceries()
    {
        var game = Open();
        Buy(game, "Swarm Intelligence", "{6}{U}");
        Lay(game, "their Foe 3/3");
        Tell(game, "P1;Foe");
        Buy(game, "Shock", "{R}");
        Shows(game, "their life 18, Foe damage=2");
        Tell(game, "P1", no: "copy");
        Buy(game, "Shock", "{R}");
        Shows(game, "their life 16");
        Tell(game);
        Buy(game, "Divination", "{2}{U}");
        Shows(game, "hand 4");
        Buy(game, "Sol Ring", "{1}");
        Shows(game, "tokens 0");
        Tell(game, "P0", who: P1);
        Cast(game, "Shock", P1);
        Shows(game, "life 18");
    }

    [Theory]
    [InlineData("Speedball", "Foe", "Speedball 4/4, Speedball damage=0, Foe damage=2")]
    [InlineData("Speedball", "Speedball", "Speedball 4/4, Speedball damage=2, Foe damage=0")]
    [InlineData("P0", "", "Speedball 2/2, life 18, Foe damage=0")]
    public void Speedball_grows_and_turns_their_spell_elsewhere(string theirs, string mine, string after)
    {
        var game = Open();
        Buy(game, "Speedball, New Warrior", "{2}{U}");
        Lay(game, "their Foe 3/3");
        Tell(game, mine);
        Tell(game, theirs, who: P1);
        Cast(game, "Shock", P1);
        Shows(game, after);
        Next(game, P1);
        Shows(game, "Speedball 2/2");
    }

    [Fact]
    public void Speedball_grows_by_my_own_spell_too()
    {
        var game = Open();
        Buy(game, "Speedball, New Warrior", "{2}{R}");
        Tell(game, "Speedball", no: "new targets");
        Buy(game, "Giant Growth", "{G}");
        Shows(game, "Speedball 7/7");
    }

    [Theory]
    [InlineData("grown Mine 2/2, Other 1/1, their Foe 5/5", "Mine of Mine|Other", null, "Mine hand, Other field, First x3, First 6/6")]
    [InlineData("grown Mine 2/2, Other 1/1", "", "", "Mine field, Other field, First x0")]
    [InlineData("their Foe 5/5", "", null, "First field, First x0, Foe field")]
    public void First_Responder_sends_another_home_and_grows_by_its_power(string board, string aims, string no, string after)
    {
        var game = Begun(Step.End, "First Responder", "{3}{G}", board, after, aims, no);
        Assert.True(Has(game, Id(game, "First"), "Vigilance"));
    }

    [Fact]
    public void First_Responder_sends_a_borrowed_creature_to_its_owner()
    {
        var game = Open();
        Buy(game, "First Responder", "{3}{G}");
        var foe = Lay(game, "their Foe 5/5")[0];
        game.Emit(new ControlChanged(foe, P0));
        Begin(game, Step.End);
        Shows(game, "their hand 1, hand 0, First x5");
    }

    [Theory]
    [InlineData("Forest, Swamp, their Plains", "Swamp of Forest|Swamp", null, "Swamp hand, Forest field, life 20, their life 18")]
    [InlineData("Forest, Swamp", "", "", "Swamp field, Forest field, their life 20")]
    [InlineData("Mine 2/2, their Plains", "", null, "Plains field, their life 20")]
    public void Pyroclastic_Hellion_burns_them_when_a_land_goes_home(string board, string aims, string no, string after) =>
        Played("Pyroclastic Hellion", "{4}{R}", board, after, aims, no);

    [Theory]
    [InlineData("Island;Foe of Foe|Sutina", null, "Island hand, Foe x1, Sutina x0")]
    [InlineData("", "", "Island field, Foe x0, Sutina x0")]
    public void Sutina_fetches_a_land_and_returns_one_for_a_counter(string aims, string no, string after)
    {
        var game = Open("Island");
        Lay(game, "library Island, library Command Tower");
        Buy(game, "Sutina, Speaker of the Tajuru", "{2}{G}");
        Shows(game, "Island field, Island tapped, Command library");
        Lay(game, "Swamp, their Foe 3/3");
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, no: no);
        Until(game, Step.DeclareAttackers, "Sutina");
        Shows(game, after);
    }

    [Theory]
    [InlineData("top Swamp, top Shock, top Honden of Seeing Winds, top Opt", null, "Swamp library, Shock library, Honden field, Opt library, library 43")]
    [InlineData("top Swamp, top Shock, top Honden of Seeing Winds, top Opt", "", "Swamp library, Shock library, Honden library, Opt library, library 44")]
    [InlineData("top Swamp, top Shock", null, "Swamp library, Shock library, library 42")]
    public void Hei_Bai_digs_for_a_shrine(string board, string no, string after)
    {
        var game = Open(no: no);
        Lay(game, board);
        var before = game.Log.OfType<LibraryShuffled>().Count();
        Buy(game, "Hei Bai, Forest Guardian", "{3}{G}");
        Shows(game, after);
        Assert.Equal(before + 1, game.Log.OfType<LibraryShuffled>().Count());
    }

    [Fact]
    public void Hei_Bai_makes_a_spirit_for_each_legendary_enchantment()
    {
        var game = Open();
        var it = Buy(game, "Hei Bai, Forest Guardian", "{3}{G}");
        Lay(game, "Honden of Seeing Winds, Honden of Cleansing Fire, Plain is Enchantment, their Honden of Night's Reach, their Foe 2/2, their Ghost 2/2 Spirit");
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, it, "{W}{U}{B}{R}{G}{T}");
        Assert.Equal("2 x 1/1 Colorless Creature Spirit", Made(game));
        var spirit = Tokens(game)[0].Id;
        game.Emit(new SummoningSicknessCleared(P0));
        foreach (var (name, blocks) in new[] { ("Foe", false), ("Ghost", true) })
        {
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
                Combat(game, step, [spirit], (Id(game, name), spirit));
            Assert.Equal(blocks, game.State.Object(Id(game, name)).Blocks(spirit));
            game.Emit(new CombatEnded());
            game.Emit(new Untapped(spirit));
        }
        Next(game, P1);
        game.Emit(new SummoningSicknessCleared(P1));
        foreach (var (name, blocks) in new[] { ("Foe", false), ("Ghost", true) })
        {
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
                Combat(game, step, [Id(game, name)], (spirit, Id(game, name)));
            Assert.Equal(blocks, game.State.Object(spirit).Blocks(Id(game, name)));
            game.Emit(new CombatEnded());
        }
    }

    [Fact]
    public void Admiral_Brass_brings_a_pirate_back_as_a_hasty_4_4_until_it_dies_again()
    {
        var game = Open();
        Lay(game, "top Salt 1/1 Pirate, top Swamp, top Shock, top Opt");
        Buy(game, "Admiral Brass, Unsinkable", "{2}{U}{B}{R}");
        Shows(game, "grave 4, Salt grave");
        Lay(game, "grave Dead 5/5, their grave Theirs 1/1 Pirate");
        Tell(game, no: "");
        Begin(game, Step.BeginCombat);
        Shows(game, "Salt grave");
        Tell(game);
        Begin(game, Step.BeginCombat);
        Shows(game, "Salt 4/4, Salt +Haste, Salt finality=1, Dead grave, Theirs grave");
        Next(game, P1);
        Begin(game, Step.BeginCombat, P1);
        Shows(game, "Salt 4/4, Salt -Haste");
        Dies(game, Id(game, "Salt"));
        Shows(game, "Salt exile");
    }

    [Theory]
    [InlineData("Rock is Artifact, hand Shock, hand Forest, their Foe 3/3", "artifact", "Foe", null, "Rock grave, Shock hand, Foe damage=2")]
    [InlineData("Rock is Artifact, hand Shock, hand Forest, their Foe 3/3", "discard", "P1", null, "Rock field, Shock grave, Forest hand, their life 18")]
    [InlineData("hand Shock, hand Forest", "", "P1", null, "Shock grave, Forest hand, their life 18")]
    [InlineData("Rock is Artifact", "", "P1", null, "Rock grave, their life 18")]
    [InlineData("hand Forest, Mine 1/1", "", "", null, "Forest hand, Mine field, their life 20")]
    [InlineData("Rock is Artifact, hand Shock", "", "", "", "Rock field, Shock hand, their life 20")]
    public void Bullseye_enters_with_a_shot_for_an_artifact_or_a_card(string board, string says, string aims, string no, string after) =>
        Played("Bullseye, Death Dealer", "{2}{B}", board, after, aims, no, says);

    [Theory]
    [InlineData("Rock is Artifact", "Rock grave, their life 18")]
    [InlineData("hand Shock, hand Forest", "Shock grave, Forest hand, their life 18")]
    public void Bullseye_shoots_again_for_an_artifact_or_a_card(string board, string after)
    {
        var game = Open();
        var it = Buy(game, "Bullseye, Death Dealer", "{2}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Lay(game, "hand Forest, Mine 1/1");
        Assert.False(Offered(game, it, "{3}"));
        Lay(game, board);
        Tell(game, "P1");
        Pay(game, it, "{3}{T}");
        Shows(game, after);
    }

    [Theory]
    [InlineData(null, "Foe of Elektra|Foe", "life 18, Foe damage=4")]
    [InlineData("", "", "life 20, Foe damage=0")]
    public void Elektra_hurts_me_to_hurt_a_creature(string no, string aims, string after) =>
        Played("Elektra, Femme Fatale", "{3}{R}", "their Foe 5/5", after, aims, no);

    [Theory]
    [InlineData("hand Shock, hand Dead 1/1", "Foe of Foe|Jace Beleren", null, "their life 18, Shock hand, Dead grave, Foe grave, Jace field")]
    [InlineData("hand Shock, hand Dead 1/1", "Jace Beleren of Foe|Jace Beleren", null, "their life 18, Dead grave, Foe field, Jace grave")]
    [InlineData("hand Shock, hand Dead 1/1", "", "", "their life 18, Dead hand, Foe field, Jace field")]
    [InlineData("hand Shock", "", null, "their life 18, Shock hand, Foe field")]
    public void Dokuchi_Silencer_sneaks_in_and_kills_for_a_creature_card(string board, string aims, string no, string after)
    {
        var game = Open();
        Lay(game, "Mine 1/1, their tapped Foe 5/5, their Jace Beleren");
        var it = Put(game, "Dokuchi Silencer", P0, Zone.Hand);
        Lay(game, board);
        Until(game, Step.DeclareBlockers, "Mine");
        Pay(game, it, "{1}{B}");
        Shows(game, "Mine hand, Dokuchi field, Dokuchi tapped");
        game.MoveToZone(Id(game, "Mine"), Zone.Library);
        Tell(game, aims, no: no);
        Combat(game, Step.CombatDamage, []);
        Shows(game, after);
    }

    [Fact]
    public void Dokuchi_Silencer_is_cast_as_well() => Played("Dokuchi Silencer", "{1}{B}", "", "Dokuchi 2/1");

    [Fact]
    public void Shriek_keeps_a_creature_from_blocking_for_a_card_and_stings_for_their_dead()
    {
        var game = Open();
        Buy(game, "Shriek, Treblemaker", "{2}{R}");
        Lay(game, "hand Opt, Mine 1/1, their Foe 2/2, their Ox 2/2");
        Tell(game, no: "");
        Begin(game, Step.Main1);
        Shows(game, "Opt hand");
        Tell(game, "Foe of Foe|Mine|Ox|Shriek");
        Begin(game, Step.Main1);
        Shows(game, "Opt grave");
        Assert.Equal("Ox>Shriek", Blocking(game, "Shriek|Mine", "Foe>Mine Ox>Shriek"));
        game.Emit(new CombatEnded());
        Dies(game, Id(game, "Mine"));
        Shows(game, "life 20, their life 20");
        Dies(game, Id(game, "Foe"));
        Shows(game, "life 20, their life 19");
    }

    [Theory]
    [InlineData("hand Forest", "P1", null, "Forest grave, their life 18")]
    [InlineData("hand Forest", "", "", "Forest hand, their life 20")]
    [InlineData("", "", null, "their life 20, Tether +Reach")]
    public void Tether_Technician_shoots_for_a_card(string board, string aims, string no, string after) =>
        Played("Tether Technician", "{4}{R}", board, after, aims, no);

    [Theory]
    [InlineData("hand Ornithopter", "Foe of Foe", null, "Ornithopter grave, Foe 2/2")]
    [InlineData("hand Shock", "Foe of Foe", null, "Shock grave, Foe 3/3")]
    [InlineData("hand Ornithopter", "", "", "Ornithopter hand, Foe 5/5")]
    public void Armix_shrinks_a_defender_by_my_artifacts_here_and_buried(string board, string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Armix, Filigree Thrasher", "{2}{B}");
        Lay(game, "Rock is Artifact, Mine 1/1, their Gear is Artifact, their Foe 5/5, grave Opt");
        Lay(game, board);
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, no: no);
        Until(game, Step.DeclareAttackers, "Armix");
        Shows(game, after);
        Next(game, P1);
        Shows(game, "Foe 5/5");
    }

    [Theory]
    [InlineData("Forest|Forest of Forest|Forest|Swamp", null, "Nantuko x2, Nantuko 4/4, hand 4, Swamp hand, Shock hand")]
    [InlineData("-", null, "Nantuko x0, hand 4, grave 0")]
    public void Nantuko_Cultivator_trades_lands_for_counters_and_cards(string aims, string no, string after) =>
        Played("Nantuko Cultivator", "{3}{G}", "hand 2 Forest, hand Swamp, hand Shock", after, aims, no);

    [Theory]
    [InlineData("Forest|Forest of Forest|Forest|Swamp;Dead|Rock of Dead|Rock", null, "Dead hand, Rock hand, Swamp hand, Shock grave, hand 4")]
    [InlineData("Swamp;Rock of Dead|Rock", null, "Dead grave, Rock hand, Swamp grave")]
    [InlineData("Forest|Forest;-", null, "Dead grave, Rock grave, hand 2")]
    [InlineData("", "", "Dead grave, Rock grave, hand 4")]
    public void Loamcrafter_Faun_returns_as_many_as_the_lands_discarded(string aims, string no, string after) =>
        Played("Loamcrafter Faun", "{2}{G}", "hand 2 Forest, hand Swamp, hand Opt, grave Dead 1/1, grave Rock is Artifact, grave Shock, grave Mountain", after, aims, no);

    [Theory]
    [InlineData("grave 5 Shock, grave Dead 7/7, their grave Theirs 1/1", "Shock|Shock|Shock|Shock|Shock;Dead", null, "Dead field, grave 0, Shock exile")]
    [InlineData("grave 4 Shock, grave Opt, grave Dead 7/7, grave Late 1/1", "Shock|Shock|Shock|Shock|Dead;Late", null, "Dead exile, Late field, Opt grave")]
    [InlineData("grave 3 Shock, grave Dead 7/7", "", null, "Dead grave, grave 4")]
    [InlineData("grave 5 Shock, grave Dead 7/7", "", "", "Dead grave, grave 6")]
    public void Kroxa_and_Kunoros_raise_the_dead_for_five_cards(string board, string aims, string no, string after)
    {
        var game = Played("Kroxa and Kunoros", "{3}{R}{W}{B}", board, after, aims, no);
        foreach (var keyword in new[] { "Vigilance", "Menace", "Lifelink" })
            Assert.True(Has(game, Id(game, "Kroxa"), keyword));
    }

    [Fact]
    public void Kroxa_and_Kunoros_do_so_as_they_attack() =>
        Fought("Kroxa and Kunoros", "{3}{R}{W}{B}", "grave 5 Shock, grave Dead 7/7", "Kroxa", "", "Dead field, grave 0, their life 14, life 26", "Shock|Shock|Shock|Shock|Shock;Dead");

    [Theory]
    [InlineData("grave 2 Shock, grave Dead 7/7", "Shock|Shock;Dead", null, "Dead field, grave 0")]
    [InlineData("grave Dead 7/7", "", null, "Dead grave")]
    [InlineData("grave 2 Shock, grave Dead 7/7", "", "", "Dead grave, grave 3")]
    public void Young_Necromancer_raises_one_for_two_cards(string board, string aims, string no, string after) =>
        Played("Young Necromancer", "{4}{B}", board, after, aims, no);

    [Theory]
    [InlineData("Dead|Dead of Dead|Dead|Late", null, "Dead exile, Late grave, Mine 1/1, Foe grave, Big 3/3, Specter 3/3")]
    [InlineData("", "", "Mine 3/3, Foe 2/2, Big 5/5")]
    public void Specter_of_Mortality_withers_every_other_creature_by_the_cards_exiled(string aims, string no, string after)
    {
        var game = Played("Specter of Mortality", "{3}{B}{B}", "grave 2 Dead 1/1, grave Late 1/1, grave Shock, Mine 3/3, their Foe 2/2, their Big 5/5", after, aims, no);
        Assert.True(Has(game, Id(game, "Specter"), "Flying"));
        Next(game, P1);
        Shows(game, "Mine 3/3, Big 5/5");
    }

    [Theory]
    [InlineData("grave Dead 1/1 Bear, grave Shock, their grave Theirs 1/1", null, "Dead exile, Mine x1, Elf x0, War x0, Foe x0, Resplendent x0")]
    [InlineData("grave Dead 1/1 Warrior-Elf", null, "Dead exile, Mine x0, Elf x1, War x1, Resplendent x0")]
    [InlineData("grave Dead 1/1 Bear", "", "Dead grave, Mine x0")]
    public void Resplendent_Marshal_strengthens_the_exiled_cards_kin(string board, string no, string after)
    {
        var game = Played("Resplendent Marshal", "{1}{W}{W}", "Mine 1/1 Bear, Elf 1/1 Elf, War 1/1 Warrior, their Foe 1/1 Bear, " + board, after, no: no);
        Assert.True(Has(game, Id(game, "Resplendent"), "Flying"));
    }

    [Fact]
    public void Resplendent_Marshal_does_so_as_it_dies_with_another_card_than_itself()
    {
        var game = Open();
        var it = Buy(game, "Resplendent Marshal", "{1}{W}{W}");
        Lay(game, "War 1/1 Warrior, Mine 1/1");
        Dies(game, it);
        Shows(game, "Resplendent grave, War x0");
        it = Buy(game, "Resplendent Marshal", "{1}{W}{W}", settle: false);
        Tell(game, no: "");
        Settle(game);
        Lay(game, "grave Dead 1/1 Bear");
        Tell(game, "Dead of Dead|Resplendent Marshal");
        Dies(game, it);
        Shows(game, "Dead exile, Mine x1, War x0, grave 2");
    }

    [Theory]
    [InlineData("grave Dead 1/1, grave Shock, grave Opt, grave Rock is Artifact", "Opt of Opt|Shock", null, "Dead exile, Opt hand, Shock grave")]
    [InlineData("grave Dead 1/1, grave Shock", "", "", "Dead grave, Shock grave")]
    [InlineData("grave Shock, grave Opt", "", null, "Shock grave, Opt grave, hand 0")]
    public void Kishla_Trawlers_fish_up_a_spell_for_a_creature_card(string board, string aims, string no, string after) =>
        Played("Kishla Trawlers", "{2}{U}", board, after, aims, no);

    [Theory]
    [InlineData(1, "Cheap of Cheap|Dead", null, "Cheap field, Sandbender exile")]
    [InlineData(1, "", "", "Cheap grave, Sandbender grave")]
    [InlineData(0, "", null, "Cheap field, Dead grave, Sandbender exile")]
    public void Sandbender_Scavengers_grow_by_what_I_sacrifice_and_trade_places_by_their_power(int given, string aims, string no, string after)
    {
        var game = Open();
        var it = Buy(game, "Sandbender Scavengers", "{W}{B}");
        var seer = Put(game, "Viscera Seer");
        Lay(game, "grave Cheap 1/1 {G}, grave Big 3/3 {2}{G}, their grave Theirs 1/1 {G}");
        Put(game, Card("Dead 1/1 {1}{G}"), P0, given == 0 ? Zone.Graveyard : Zone.Battlefield);
        if (given == 1)
        {
            Tell(game, "Dead");
            Use(game, seer);
        }
        Shows(game, $"Sandbender x{given}, Dead grave");
        Tell(game, aims, no: no);
        Dies(game, it);
        Shows(game, after + ", Big grave");
    }

    [Theory]
    [InlineData(null, "Dead of Dead|Late", "Paramecia exile, Dead top, Late grave")]
    [InlineData("", "", "Paramecia grave, Dead grave")]
    public void Paramecia_Coloniex_mills_and_leaves_a_creature_card_on_top(string no, string aims, string after)
    {
        var game = Open();
        Lay(game, "top Dead 1/1, top Shock, top Late 1/1, top Opt");
        var it = Buy(game, "Paramecia Coloniex", "{1}{B}");
        Shows(game, "grave 3, Dead grave, Opt library");
        Tell(game, aims, no: no);
        Dies(game, it);
        Shows(game, after);
    }

    [Theory]
    [InlineData(null, "Dead of Dead|Late", "Doombot exile, Dead hand, Late grave, grave 3")]
    [InlineData("", "", "Doombot grave, Dead grave, grave 5")]
    public void Doombot_Harbinger_mills_and_returns_a_creature_card(string no, string aims, string after)
    {
        var game = Open(no: no);
        Lay(game, no is null ? "top Dead 1/1, top Shock, top Late 1/1, top Opt, top Swamp" : "grave Dead 1/1, grave Late 1/1, grave Shock, grave Opt");
        var it = Buy(game, "Doombot Harbinger", "{2}{B}");
        Assert.True(Has(game, it, "Flying"));
        Shows(game, "grave 4");
        Tell(game, aims, no: no);
        Dies(game, it);
        Shows(game, after);
    }

    [Theory]
    [InlineData("Mine 2/2, their Foe 2/2", "Mine of Mine|Warren Torchmaster;Mine", null, "Mine -1/-1=1, Mine 1/1, Mine +Haste, Warren -Haste")]
    [InlineData("Mine 2/2, their Foe 2/2", "Warren Torchmaster;Foe of Foe|Mine|Warren Torchmaster", null, "Warren 1/1, Foe 2/2, Foe +Haste")]
    [InlineData("Mine 2/2", "", "", "Mine 2/2, Warren 2/2, Mine -Haste, Warren -Haste")]
    public void Warren_Torchmaster_blights_for_haste(string board, string aims, string no, string after)
    {
        var game = Begun(Step.BeginCombat, "Warren Torchmaster", "{1}{R}", board, after, aims, no);
        Next(game, P1);
        Shows(game, "Mine -Haste, Warren -Haste");
    }

    [Theory]
    [InlineData("grave Divination", "Mine of Mine|Sample Collector", null, "Divination exile, Mine x1, Sample x0")]
    [InlineData("grave Divination", "", "", "Divination grave, Mine x0, Sample x0")]
    [InlineData("grave Shock, grave Dead 1/1 {G}, grave Forest", "", null, "Shock grave, Dead grave, Mine x0, Sample x0")]
    public void Sample_Collector_collects_evidence_for_a_counter(string board, string aims, string no, string after) =>
        Fought("Sample Collector", "{2}{G}", "Mine 2/2, their Foe 2/2, " + board, "Sample", "", after, aims, no);

    [Theory]
    [InlineData(null, 3, "their life 14, Foe grave, Big damage=3, Jace grave, Mine damage=0, Divination exile")]
    [InlineData(null, 2, "their life 14, Foe grave, Big damage=2, Jace loyalty=1, Mine damage=0, Divination exile")]
    [InlineData("", 0, "their life 14, Foe field, Big damage=0, Jace loyalty=3, Divination grave")]
    public void Incinerator_of_the_Guilty_burns_all_of_theirs_for_evidence(string no, int x, string after)
    {
        var game = Fought("Incinerator of the Guilty", "{4}{R}{R}", "Mine 2/2, their Foe 2/2, their Big 5/5, their Jace Beleren, grave Divination", "Incinerator", "", after, no: no, numbers: x == 0 ? [] : [x]);
        foreach (var keyword in new[] { "Flying", "Trample" })
            Assert.True(Has(game, Id(game, "Incinerator"), keyword));
    }

    [Theory]
    [InlineData("grave 3 Shock, grave Rock is Artifact", "Shock|Shock|Shock;Rock", null, "Shock exile, Rock hand, grave 0")]
    [InlineData("grave Shock, grave Rock is Artifact, grave Dead 1/1, Snack is Artifact:Food", "Dead of Dead|Rock|Snack", null, "Snack grave, Dead hand, Shock grave")]
    [InlineData("grave Shock, grave Rock is Artifact", "", null, "Shock grave, Rock grave")]
    [InlineData("grave 3 Shock, grave Rock is Artifact", "", "", "Shock grave, Rock grave, grave 4")]
    public void Curious_Forager_forages_for_a_permanent_card(string board, string aims, string no, string after) =>
        Played("Curious Forager", "{2}{G}", board, after, aims, no);

    [Theory]
    [InlineData("Snack is Artifact:Food", "Foe of Foe", null, "Snack grave, Foe tapped, Mine untapped")]
    [InlineData("2 Forest, Plains", "Foe of Foe", null, "lands 0, Foe tapped")]
    [InlineData("3 Forest", "", null, "lands 3, Foe untapped")]
    [InlineData("2 Forest, Plains, Snack is Artifact:Food", "", "", "lands 3, Snack field, Foe untapped")]
    public void Nimble_Hobbit_taps_a_creature_for_a_food_or_mana(string board, string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Nimble Hobbit", "{1}{W}");
        Lay(game, "Mine 1/1, their Foe 3/3, " + board);
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, no: no);
        Until(game, Step.DeclareAttackers, "Nimble");
        Shows(game, after);
    }

    [Theory]
    [InlineData("their Foe 2/2, their Ox 5/5 {4}{G}", "Foe", null, "Foe grave, Ox field, energy 2")]
    [InlineData("their Ox 5/5 {4}{G}", "", null, "Ox field, energy 4")]
    [InlineData("their Foe 2/2", "", "", "Foe field, energy 4")]
    public void Behemoth_of_Vault_0_takes_something_with_it_for_its_mana_value_in_energy(string board, string aims, string no, string after)
    {
        var game = Open();
        var it = Buy(game, "Behemoth of Vault 0", "{6}");
        Assert.True(Has(game, it, "Trample"));
        Shows(game, "energy 4");
        Lay(game, "their Plains, " + board);
        Tell(game, aims, no: no);
        Dies(game, it);
        Shows(game, after + ", Plains field");
    }

    [Theory]
    [InlineData("Foe of Ambulatory Edifice|Foe|Ox", null, "life 18, Foe grave, Ox 2/2")]
    [InlineData("Ox", null, "life 18, Foe field, Ox 1/1")]
    [InlineData("", "", "life 20, Foe field, Ox 2/2")]
    public void Ambulatory_Edifice_weakens_a_creature_for_two_life(string aims, string no, string after)
    {
        var game = Played("Ambulatory Edifice", "{2}{B}", "their Foe 1/1, their Ox 2/2", after, aims, no);
        Next(game, P1);
        Shows(game, "Ox 2/2");
    }

    [Theory]
    [InlineData("Ronin", "", "Ronin 4/3, lands 0, their life 16")]
    [InlineData("War", "", "War 4/3, lands 0, their life 16")]
    [InlineData("Ronin|War", "", "Ronin 2/2, War 2/2, lands 1, their life 16")]
    [InlineData("Ox", "", "Ox 2/2, lands 1, their life 18")]
    [InlineData("Ronin", "pay", "Ronin 2/2, lands 1, their life 18")]
    public void Ancestral_Katana_goes_to_the_samurai_or_warrior_that_attacks_alone(string attackers, string no, string after)
    {
        var game = Open();
        Buy(game, "Ancestral Katana", "{1}{W}");
        Lay(game, "Forest, Ronin 2/2 Samurai, War 2/2 Warrior, Ox 2/2");
        Tell(game, no: no == "" ? null : no);
        Fights(game, attackers);
        Shows(game, after);
    }

    [Fact]
    public void Ancestral_Katana_is_put_on_by_hand()
    {
        var game = Open();
        var it = Buy(game, "Ancestral Katana", "{1}{W}");
        Lay(game, "Ox 2/2");
        Pay(game, it, "{3}", "equip");
        Shows(game, "Ox 4/3");
    }

    [Fact]
    public void The_Rise_of_Sozin_sweeps_then_strips_a_name_then_is_the_Fire_Lord()
    {
        var game = Open();
        Lay(game, "Mine 2/2, their Foe 2/2, their Rock is Artifact");
        Buy(game, "The Rise of Sozin // Fire Lord Sozin", "{4}{B}{B}");
        Shows(game, "Mine grave, Foe grave, Rock field");
        Lay(game, "their grave Shock, their hand Shock, their hand Opt, their library 3 Shock, grave Shock");
        Next(game, P1);
        Tell(game, says: "Shock");
        var (library, hand) = (Library(game, P1), Hand(game, P1));
        MyMain(game);
        Assert.Equal(4, game.State.All.Count(x => x.Owner == P1 && x.Zone == Zone.Exile && x.Card.Name == "Shock"));
        Assert.Equal((library - 2, hand - 1), (Library(game, P1), Hand(game, P1)));
        Assert.Contains(P1, game.Log.OfType<LibraryShuffled>().TakeLast(1).Select(x => x.Player));
        Next(game, P1);
        MyMain(game);
        var lord = Id(game, "Fire Lord Sozin");
        Assert.Equal("5/5 Black Creature Human Noble", Looks(game, lord));
        Assert.True(Has(game, lord, "Menace"));
        game.Emit(new SummoningSicknessCleared(P0));
        Lay(game, "2 Forest, their grave Dead 1/1 {1}{G}, their grave Late 1/1 {2}{G}, their grave Big 6/6 {5}{G}, grave Own 1/1 {G}");
        Tell(game, "Dead|Late", numbers: [5]);
        Fights(game, "Fire Lord Sozin");
        Shows(game, "their life 15, Dead field, Dead mine, Late field, Late mine, Big grave, Own grave, lands 0");
    }

    [Theory]
    [InlineData("2 Forest", "Dead of Dead", null, "Dead field, Dead tapped, Big grave, lands 0, their life 17")]
    [InlineData("2 Forest", "", "pay", "Dead grave, lands 2")]
    [InlineData("Forest", "", null, "Dead grave, lands 1")]
    public void Terra_mills_and_flies_and_raises_a_small_creature(string board, string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Terra, Herald of Hope", "{R}{W}{B}");
        Lay(game, "top Dead 3/5, top Big 4/1, top Opt, their Foe 2/2, " + board);
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, no: no);
        Fights(game, "Terra", "Foe>Terra");
        Shows(game, after + ", Terra +Flying, Opt library");
        Next(game, P1);
        Shows(game, "Terra -Flying");
    }

    [Theory]
    [InlineData("3 Forest, Swamp", "Dead of Dead|Late", null, "Dead field, Dead tapped, Dead finality=1, lands 0, their life 13")]
    [InlineData("3 Forest, Swamp", "", "", "Dead grave, lands 4, their life 17")]
    [InlineData("4 Forest", "", null, "Dead grave, lands 4, their life 17")]
    public void Grim_Reaper_raises_an_attacker(string board, string aims, string no, string after)
    {
        var game = Fought("Grim Reaper, Lethal Legionnaire", "{3}{B}", "grave Dead 4/4, grave Late 1/1, " + board, "Grim", "", after, aims, no);
        if (aims == "")
            return;
        Dies(game, Id(game, "Dead"));
        Shows(game, "Dead exile");
    }

    [Theory]
    [InlineData("Swamp", "Edgar's Awakening;Dead", null, "Dead hand, lands 0")]
    [InlineData("Swamp", "Edgar's Awakening", "pay", "Dead grave, lands 1")]
    [InlineData("Forest", "Edgar's Awakening", null, "Dead grave, lands 1")]
    public void Edgars_Awakening_discarded_returns_a_creature_card_to_my_hand(string board, string aims, string no, string after)
    {
        var game = Open();
        Lay(game, "Wild Mongrel, hand Edgar's Awakening, hand Opt, grave Dead 2/2, grave Late 1/1, " + board);
        Tell(game, aims, no: no);
        game.Take(Abilities(game, Id(game, "Wild Mongrel"))[0], P0);
        Settle(game);
        Shows(game, after + ", Edgar's Awakening grave, Late grave");
    }

    [Fact]
    public void Edgars_Awakening_raises_a_creature() => Played("Edgar's Awakening", "{3}{B}{B}", "Swamp, grave Dead 2/2, grave Late 1/1", "Dead field, Late grave, lands 1", "Dead of Dead|Late");

    [Theory]
    [InlineData("create", "Foe", "1 x 4/4 White Blue Creature Elemental", "Mine x0, lands 0")]
    [InlineData("counter", "Foe", "", "Mine x1, Hylda x1, Foe x0, lands 0")]
    [InlineData("scry", "Foe", "", "hand 1, Mine x0, lands 0")]
    [InlineData("", "Tired", "", "hand 0, lands 1")]
    [InlineData("", "Mine", "", "hand 0, lands 1")]
    [InlineData("-", "Foe", "", "Foe tapped, hand 0, lands 1")]
    public void Hylda_is_paid_for_each_of_their_creatures_I_tap(string mode, string tapped, string made, string after)
    {
        var game = Open();
        Buy(game, "Hylda of the Icy Crown", "{2}{W}{U}");
        Lay(game, "Mine 1/1, their Foe 2/2, their tapped Tired 2/2");
        var icy = Put(game, "Icy Manipulator");
        Tell(game, tapped, mode.Trim('-'), mode == "-" ? "" : null);
        Pool(game, "{1}");
        game.Take(Abilities(game, icy)[0], P0);
        Lay(game, "Forest");
        Settle(game);
        Shows(game, after);
        Assert.Equal(made, Made(game));
        Assert.Equal(mode == "scry" ? 1 : 0, game.Log.OfType<Scryed>().Count(x => !x.Surveil));
    }

    [Theory]
    [InlineData("vigilance", null, "Voltstorm +Vigilance, Voltstorm +Lifelink, Mine 2/2, energy 1")]
    [InlineData("+1/+1", null, "Voltstorm -Vigilance, Voltstorm -Lifelink, Voltstorm 4/4, Mine 3/3, Foe 2/2, energy 1")]
    [InlineData("", "", "Voltstorm -Vigilance, Mine 2/2, energy 3")]
    public void Voltstorm_Angel_turns_energy_into_one_of_two_boons(string says, string no, string after)
    {
        var game = Begun(Step.BeginCombat, "Voltstorm Angel", "{3}{W}{W}", "Mine 2/2, their Foe 2/2", after + ", Voltstorm +Flying", no: no, says: says);
        Next(game, P1);
        Shows(game, "Voltstorm -Lifelink, Mine 2/2");
        Next(game, P0);
        Tell(game);
        Begin(game, Step.BeginCombat);
        Shows(game, "energy 1");
    }

    [Theory]
    [InlineData("Speed of Fast|Quick|Speed", null, "Quick>Speed", "lands 0")]
    [InlineData("", "", "Foe>Speed", "lands 1")]
    public void Speed_outruns_all_but_the_hasty_for_a_noncreature_spell(string aims, string no, string blocked, string after)
    {
        var game = Open();
        Buy(game, "Speed, Young Avenger", "{1}{R}");
        Assert.True(Has(game, Id(game, "Speed"), "Haste"));
        Lay(game, "Forest, Mine 1/1, with Haste Fast 1/1, their Foe 2/2, their with Haste Quick 2/2");
        Buy(game, "Ornithopter", "");
        Shows(game, "lands 1");
        Assert.Equal("", Made(game));
        Tell(game, aims, no: no);
        Buy(game, "Opt", "{U}");
        Shows(game, after);
        Assert.Equal(blocked, Blocking(game, "Speed", blocked == "Foe>Speed" ? blocked : "Foe>Speed Quick>Speed"));
    }

    [Theory]
    [InlineData("Island", "Mine of Mine", null, "Foe>Passenger", "lands 0")]
    [InlineData("Island", "", "", "Foe>Passenger Ox>Mine", "lands 1")]
    [InlineData("Forest", "", null, "Foe>Passenger Ox>Mine", "lands 1")]
    public void Passenger_Ferry_carries_another_attacker_past_the_blockers(string board, string aims, string no, string blocked, string after)
    {
        var game = Open();
        var it = Buy(game, "Passenger Ferry", "{3}");
        Lay(game, "Mine 1/1, Crew 2/2, their Foe 2/2, their Ox 2/2, " + board);
        Tell(game, "Crew");
        Use(game, it, "crew");
        Shows(game, "Crew tapped, Passenger 4/3");
        Pool(game, "");
        Tell(game, aims, no: no);
        Assert.Equal(blocked, Blocking(game, "Passenger|Mine", "Foe>Passenger Ox>Mine"));
        Shows(game, after);
    }

    [Theory]
    [InlineData("Ty Lee, Artful Acrobat", "{2}{R}", "Forest", "Ty Lee")]
    [InlineData("Labyrinth Adversary", "{3}{R}", "Forest, Mountain", "Labyrinth")]
    [InlineData("Labyrinth Adversary", "{3}{R}", "Forest, Mountain", "Mine")]
    public void An_attack_paid_for_keeps_a_creature_from_blocking(string card, string mana, string lands, string attacker)
    {
        foreach (var pays in new[] { true, false })
        {
            var game = Open();
            var it = Buy(game, card, mana);
            Lay(game, "Mine 1/1, their Foe 2/2, their Ox 2/2, " + lands);
            game.Emit(new SummoningSicknessCleared(P0));
            Tell(game, pays ? "Foe" : "", no: pays ? null : "");
            Until(game, Step.DeclareAttackers, attacker);
            Shows(game, pays ? "lands 0" : $"lands {lands.Split(',').Length}");
            Combat(game, Step.DeclareBlockers, [], (Id(game, "Foe"), Id(game, attacker)));
            Assert.Equal(!pays, game.State.Object(Id(game, "Foe")).Blocks(Id(game, attacker)));
            game.Emit(new CombatEnded());
            if (card.StartsWith("Ty"))
            {
                Tell(game, "P1");
                Buy(game, "Shock", "{R}");
                Shows(game, "Ty Lee 4/3");
            }
            else
                Assert.True(Has(game, it, "Trample"));
        }
    }

    [Theory]
    [InlineData("Forest, token Mine 3/3, Other 1/1, their token Foe 5/5", "Mine of Mine", null, "tokens 2, lands 0", "2 x 3/3 Green Creature Bear")]
    [InlineData("Forest, token Mine 3/3", "", "", "tokens 1, lands 1", "1 x 3/3 Green Creature Bear")]
    [InlineData("Forest, token Dutiful Replicator, token Mine 3/3", "Mine of Mine", null, "lands 0", "1 x 3/2 Colorless Artifact Creature AssemblyWorker, 2 x 3/3 Green Creature Bear")]
    public void Dutiful_Replicator_copies_a_token_of_another_name(string board, string aims, string no, string after, string made)
    {
        var game = Open(no: "");
        Lay(game, board);
        Tell(game, aims, no: no);
        Buy(game, "Dutiful Replicator", "{3}");
        Shows(game, after);
        Assert.Equal(made, Made(game));
    }

    [Fact]
    public void Merry_Bards_make_a_young_hero_who_grows_as_it_attacks()
    {
        var game = Open("Mine of Merry Bards|Mine|Tall");
        Lay(game, "Forest, Mine 2/2, Tall 1/4, their Foe 1/1");
        Buy(game, "Merry Bards", "{2}{R}");
        Shows(game, "lands 0, tokens 1");
        Assert.Equal(Id(game, "Mine"), game.State.Object(Tokens(game)[0].Id).AttachedTo);
        Tell(game);
        Fights(game, "Mine|Tall");
        Shows(game, "Mine x1, Tall x0");
        game.Emit(new Untapped(Id(game, "Mine")));
        Count(game, Id(game, "Mine"), "+1/+1", 1);
        Fights(game, "Mine");
        Shows(game, "Mine x2");
        Played("Merry Bards", "{2}{R}", "Forest, Mine 2/2", "lands 1, tokens 0", no: "");
    }

    [Fact]
    public void Spellbook_Vendor_makes_a_sorcerer_each_combat()
    {
        var game = Begun(Step.BeginCombat, "Spellbook Vendor", "{1}{W}", "2 Forest, Mine 2/2, their Foe 1/1", "Mine 3/3, lands 1, tokens 1, Spellbook +Vigilance", "Mine of Mine|Spellbook Vendor");
        var before = game.Log.OfType<Scryed>().Count();
        Tell(game, no: "");
        Until(game, Step.DeclareAttackers, "Spellbook");
        Assert.Equal(before, game.Log.OfType<Scryed>().Count());
        game.Emit(new CombatEnded());
        Until(game, Step.DeclareAttackers, "Mine");
        Assert.Equal(before + 1, game.Log.OfType<Scryed>().Count());
        game.Emit(new CombatEnded());
        Tell(game, "Mine");
        Begin(game, Step.BeginCombat);
        Shows(game, "tokens 1, Mine 3/3, lands 0");
    }

    [Theory]
    [InlineData("2 Forest", "Itzquinth;Foe", null, "Foe damage=2, lands 0")]
    [InlineData("2 Forest, Rex 5/5 Dinosaur", "Rex of Itzquinth|Rex;Itzquinth", null, "Itzquinth grave, Foe damage=0, lands 0")]
    [InlineData("2 Forest", "", "", "Foe damage=0, lands 2, Itzquinth +Haste")]
    public void Itzquinth_has_a_dinosaur_bite_for_two(string board, string aims, string no, string after) =>
        Played("Itzquinth, Firstborn of Gishath", "{R}{G}", "their Foe 1/6, " + board, after, aims, no);

    [Fact]
    public void Halana_has_each_newcomer_shoot_for_two()
    {
        var game = Open();
        Lay(game, "4 Forest, their Foe 1/9");
        Buy(game, "Halana, Kessig Ranger", "{3}{G}");
        Shows(game, "lands 4, Halana +Reach, Foe damage=0");
        Tell(game, "Foe of Foe|Halana|Late");
        Lay(game, "Late 4/4");
        Shows(game, "Foe damage=4, lands 2");
        Tell(game);
        Lay(game, "their Ox 3/3");
        Shows(game, "Foe damage=4, lands 2");
        Tell(game, no: "");
        Lay(game, "Last 2/2");
        Shows(game, "Foe damage=4, lands 2");
    }

    [Theory]
    [InlineData(1, "P1", null, "their life 17, energy 0")]
    [InlineData(0, "Foe of Foe|P0|P1", null, "Foe damage=2, energy 0")]
    [InlineData(0, "", "", "their life 20, energy 3")]
    public void Cyclops_Superconductor_dies_with_a_bolt_of_its_power(int grown, string aims, string no, string after)
    {
        var game = Open();
        var it = Buy(game, "Cyclops Superconductor", "{1}{U}{R}");
        Lay(game, "their Foe 2/5");
        if (grown > 0) Buy(game, "Divination", "{2}{U}");
        Shows(game, $"Cyclops {2 + grown}/{2 + grown}, energy 3");
        Tell(game, aims, no: no);
        Dies(game, it);
        Shows(game, after);
    }

    [Theory]
    [InlineData("2 Forest, Mountain", "P1", null, "their life 17, lands 0, Sparktongue +Flying")]
    [InlineData("2 Forest, Mountain", "", "", "their life 20, lands 3")]
    [InlineData("3 Forest", "", null, "their life 20, lands 3")]
    public void Sparktongue_Dragon_spits_three_for_three(string board, string aims, string no, string after) =>
        Played("Sparktongue Dragon", "{3}{R}{R}", board, after, aims, no);

    [Theory]
    [InlineData(null, "Rock grave, Foe grave, Aura grave, Jace field, Forest field, lands 0, tokens 0")]
    [InlineData("", "Rock field, Foe field, Aura field, lands 1, tokens 2")]
    public void Nevinyrral_counts_the_dead_and_his_disk_goes_with_him(string no, string after)
    {
        var game = Open();
        foreach (var id in Lay(game, "Mine 1/1, their Ox 1/1, Chair is Artifact"))
            Dies(game, id);
        var it = Buy(game, "Nevinyrral, Urborg Tyrant", "{3}{W}{U}{B}");
        Assert.Equal("2 x 2/2 Black Creature Zombie", Made(game));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
        Lay(game, "Forest, Rock is Artifact, their Foe 3/3, their Aura is Enchantment, their Jace Beleren");
        Tell(game, no: no);
        Dies(game, it);
        Shows(game, after);
    }

    [Fact]
    public void Nevinyrral_is_safe_from_their_enchantments_but_not_from_their_instants()
    {
        var game = Open();
        Lay(game, "their Foe 3/3");
        Buy(game, "Nevinyrral, Urborg Tyrant", "{3}{W}{U}{B}");
        Tell(game, "Foe of Foe", who: P1);
        Next(game, P1);
        Cast(game, "Pacifism", P1);
        Tell(game, "Nevinyrral of Foe|Nevinyrral", who: P1);
        Cast(game, "Murder", P1);
        Shows(game, "Nevinyrral grave");
    }

    [Theory]
    [InlineData("5 Forest", "Numa|Foe of Foe|Numa|Runt", 2, null, "Numa x1, Foe x1, Runt x0, lands 1")]
    [InlineData("5 Forest", "Runt", 2, null, "Numa x0, Foe x0, Runt x2, lands 1")]
    [InlineData("5 Forest", "Runt", 1, null, "Numa x0, Runt x1, lands 3")]
    [InlineData("5 Forest", "", 0, "", "Numa x0, Runt x0, lands 5")]
    public void Numa_distributes_x_counters_among_elves_for_twice_x(string board, string aims, int x, string no, string after) =>
        Begun(Step.BeginCombat, "Numa, Joraga Chieftain", "{2}{G}", "Runt 1/1 Elf, Ox 3/3, their Foe 1/1 Elf, " + board, after + ", Ox x0", aims, no, numbers: x == 0 ? [] : [x]);

    [Fact]
    public void Slinza_fights_for_each_big_newcomer_and_grows_other_beasts()
    {
        var game = Open("Foe of Foe");
        Lay(game, "2 Mountain, their Foe 1/9");
        Buy(game, "Slinza, the Spiked Stampede", "{4}{G}");
        Shows(game, "Foe damage=5, Slinza damage=1, Slinza x0, lands 0");
        Lay(game, "6 Forest, Small 2/2 Beast, Ox 3/3, their Calf 2/2 Beast");
        Shows(game, "Small x1, Small 3/3, Ox x0, Calf x0, lands 6");
        Tell(game, "Calf");
        Lay(game, "Large 3/3 Beast");
        Shows(game, "Large 4/4, Calf grave, lands 4");
        Tell(game, "Giant");
        Count(game, Id(game, "Slinza"), "+1/+1", 5);
        Lay(game, "their Giant 4/4 Giant");
        Shows(game, "Giant grave, lands 2");
        Tell(game, no: "");
        Lay(game, "Last 4/4");
        Shows(game, "lands 2");
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name is "Forest" or "Mountain"))
            game.Emit(new Tapped(land.Id));
        var craw = Put(game, Creature("Craw", 1, 1, "Beast", "{4}{G}"), P0, Zone.Hand);
        Assert.False(MayPlay(game, craw, "{1}{G}"));
        Spend(game, craw, "{2}{G}");
        Assert.False(MayPlay(game, Put(game, Creature("Cow", 1, 1, "Ox", "{4}{G}"), P0, Zone.Hand), "{3}{G}"));
    }

    [Theory]
    [InlineData("Go-Shintai of Boundless Vigor", "{1}{G}", "Trample", "Shrine of GoShintai|Shrine", "Shrine x3, lands 0")]
    [InlineData("Go-Shintai of Ancient Wars", "{2}{R}", "FirstStrike", "P1 of Jace Beleren|P0|P1", "their life 17, lands 0")]
    [InlineData("Go-Shintai of Hidden Cruelty", "{3}{B}", "Deathtouch", "Foe of Foe|Ghost|GoShintai", "Foe grave, Big field, lands 0")]
    [InlineData("Go-Shintai of Lost Wisdom", "{1}{U}", "Flying", "P1 of P0|P1", "their grave 3, grave 0, lands 0")]
    public void A_go_shintai_counts_my_shrines_at_my_end_step(string card, string mana, string keyword, string aims, string after)
    {
        foreach (var no in new[] { null, "" })
        {
            var game = Open();
            var it = Buy(game, card, mana);
            Assert.True(Has(game, it, keyword));
            Lay(game, "Forest, Shrine is Enchantment:Shrine, Ghost is Creature:Shrine, Plain is Enchantment, their Altar is Enchantment:Shrine, their Foe 3/3, their Big 4/4, their Jace Beleren");
            Tell(game, no is null ? aims.Replace("GoShintai", card).Replace("Shrine of " + card + "|Shrine", "Shrine of Altar|Ghost|" + card + "|Shrine") : "", no: no);
            Begin(game, Step.End);
            Shows(game, no is null ? after : "lands 1, Shrine x0, their life 20, Foe field, their grave 0");
            Next(game, P1);
            Begin(game, Step.End, P1);
            Shows(game, no is null ? "lands 0" : "lands 1");
        }
    }

    [Theory]
    [InlineData("Plains", "Foe of Foe|Hurska Sweet-Tooth", null, "Foe 10/10, lands 0")]
    [InlineData("Forest", "Foe", null, "Foe 10/10, lands 0")]
    [InlineData("Island", "", null, "Foe 3/3, lands 1")]
    [InlineData("Plains", "", "", "Foe 3/3, lands 1")]
    public void Hurska_Sweet_Tooth_shares_the_life_I_gain(string board, string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Hurska Sweet-Tooth", "{2}{G}");
        Lay(game, "their Foe 3/3, " + board);
        Tell(game, aims, no: no);
        Buy(game, "Angel's Mercy", "{2}{W}{W}");
        Shows(game, "life 27, " + after);
        Next(game, P1);
        Shows(game, "Foe 3/3");
    }

    [Fact]
    public void Hurska_Sweet_Tooth_finds_a_food_as_she_attacks()
    {
        var game = Fought("Hurska Sweet-Tooth", "{2}{G}", "", "Hurska", "", "tokens 1");
        Assert.Equal("1 x Colorless Artifact Food", Made(game));
        Use(game, Tokens(game)[0].Id);
        Shows(game, "life 23, tokens 0");
    }

    [Theory]
    [InlineData("Forest, Swamp", "Dead of Dead", null, "Dead field, Big grave, lands 0")]
    [InlineData("Forest, Plains", "Dead", null, "Dead field, lands 0")]
    [InlineData("2 Forest", "", null, "Dead grave, lands 2")]
    [InlineData("Forest, Swamp", "", "", "Dead grave, lands 2")]
    public void Rodolf_raises_a_creature_by_the_life_gained_this_turn(string board, string aims, string no, string after)
    {
        var game = Open();
        var it = Buy(game, "Rodolf Duskbringer", "{5}{B}");
        foreach (var keyword in new[] { "Flying", "Deathtouch", "Lifelink" })
            Assert.True(Has(game, it, keyword));
        Lay(game, "grave Dead 1/1 {6}{G}, grave Big 1/1 {7}{G}, " + board);
        Shows(game, "Rodolf -Indestructible");
        Buy(game, "Angel's Mercy", "{2}{W}{W}");
        Shows(game, "Rodolf +Indestructible");
        game.Emit(new LifeChanged(P0, -5, "test"));
        Tell(game, aims, no: no);
        Begin(game, Step.End);
        Shows(game, after);
        Next(game, P1);
        Shows(game, "Rodolf -Indestructible");
    }

    [Theory]
    [InlineData(2, "Foe of Foe|Mine", null, "Tester x1, Foe x2, lands 1")]
    [InlineData(3, "Mine", null, "Tester x0, Mine x3, lands 0")]
    [InlineData(0, "", "", "Tester x3, Mine x0, lands 3")]
    public void Tester_of_the_Tangential_grows_by_spells_and_hands_it_on(int x, string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Tester of the Tangential", "{1}{U}");
        Lay(game, "Mine 1/1, their Foe 1/1");
        Buy(game, "Sol Ring", "{1}");
        Shows(game, "Tester x0");
        Buy(game, "Divination", "{2}{U}");
        Shows(game, "Tester x1, Tester 2/2");
        Buy(game, "Divination", "{2}{U}");
        Buy(game, "Divination", "{2}{U}");
        Shows(game, "Tester x2");
        Count(game, Id(game, "Tester"), "+1/+1", 1);
        game.MoveToZone(Id(game, "Sol Ring"), Zone.Exile);
        Lay(game, "3 Forest");
        Tell(game, aims, no: no, numbers: [x]);
        Begin(game, Step.BeginCombat);
        Shows(game, after);
    }

    [Theory]
    [InlineData("Foe of Foe|Tired|Tolarian Kraken", "", null, "Foe tapped, Tired tapped, lands 0")]
    [InlineData("Tired", "", null, "Foe untapped, Tired untapped, lands 0")]
    [InlineData("", "", "", "Foe untapped, Tired tapped, lands 1")]
    public void Tolarian_Kraken_taps_or_untaps_a_creature_for_each_card_drawn(string aims, string says, string no, string after)
    {
        var game = Open();
        Buy(game, "Tolarian Kraken", "{4}{U}{U}");
        Lay(game, "Forest, their Foe 2/2, their tapped Tired 2/2");
        Tell(game, aims, aims == "Tired" ? "untap" : says, no);
        game.Draw(P0, 1);
        Settle(game);
        Shows(game, after);
        game.Draw(P1, 1);
        Settle(game);
        Shows(game, after);
    }

    [Theory]
    [InlineData("Mine of Mine|Riddle Gate Gargoyle", null, "Mine +Lifelink, energy 1, life 21")]
    [InlineData("", "", "Mine -Lifelink, energy 3, life 20")]
    public void Riddle_Gate_Gargoyle_gives_lifelink_for_energy_whoever_attacks(string aims, string no, string after)
    {
        var game = Fought("Riddle Gate Gargoyle", "{W}{U}", "Mine 1/1, their Foe 1/1", "Mine", "", after + ", Riddle +Flying", aims, no);
        Next(game, P1);
        Shows(game, "Mine -Lifelink");
    }

    [Theory]
    [InlineData("Shock of Opt|Shock", null, "energy 2")]
    [InlineData("", "", "energy 4")]
    public void Filigree_Racer_gives_a_spell_in_my_graveyard_jump_start(string aims, string no, string after)
    {
        var game = Open();
        var it = Buy(game, "Filigree Racer", "{3}{R}");
        Lay(game, "Crew 1/1, grave Shock, grave Opt, grave Dead 1/1, hand Forest");
        Use(game, it, "crew");
        Shows(game, "energy 4, Filigree 5/5, Crew tapped");
        Tell(game, aims, no: no);
        Until(game, Step.DeclareAttackers, "Filigree");
        Shows(game, after);
        Assert.Equal(no is null, MayPlay(game, Id(game, "Shock"), "{R}"));
        Assert.False(MayPlay(game, Id(game, "Opt"), "{U}"));
        if (no is not null)
            return;
        Tell(game, "P1");
        Spend(game, Id(game, "Shock"), "{R}");
        Shows(game, "their life 18, Shock exile, hand 0, Forest grave");
    }

    [Fact]
    public void Filigree_Racer_gives_it_for_the_turn_only_and_asks_for_a_card()
    {
        var game = Open();
        var it = Buy(game, "Filigree Racer", "{3}{R}");
        Lay(game, "Crew 1/1, grave Shock");
        Use(game, it, "crew");
        Until(game, Step.DeclareAttackers, "Filigree");
        Shows(game, "energy 2");
        Assert.False(MayPlay(game, Id(game, "Shock"), "{R}"));
        Lay(game, "hand Forest");
        Assert.True(MayPlay(game, Id(game, "Shock"), "{R}"));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.False(MayPlay(game, Id(game, "Shock"), "{R}"));
    }

    [Theory]
    [InlineData("Mine of Matt Murdock|Mine", null, true, "Mine x1, lands 0")]
    [InlineData("", "", false, "Mine x0, lands 1")]
    public void Matt_Murdock_guards_whoever_has_a_counter(string aims, string no, bool warded, string after)
    {
        var game = Begun(Step.BeginCombat, "Matt Murdock, Justice Seeker", "{1}{W}", "Forest, Mine 1/9, their Ox 1/1", after, aims, no);
        Next(game, P1);
        Tell(game, "Mine", no: "", who: P1);
        Cast(game, "Shock", P1);
        Shows(game, $"Mine damage={(warded ? 0 : 2)}");
        Tell(game, "Mine", who: P1);
        Cast(game, "Shock", P1);
        Shows(game, $"Mine damage={(warded ? 2 : 4)}");
    }

    [Theory]
    [InlineData("Foe of Ant-Man|Foe|Mine", null, "Foe x1, lands 0, tokens 1")]
    [InlineData("", "", "Foe x0, lands 1, tokens 0")]
    public void Ant_Man_pays_for_a_counter_and_calls_one_insect_a_turn(string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Ant-Man, Colony Commander", "{1}{G}{U}");
        Lay(game, "Forest, Mine 1/1, their Foe 1/1");
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, no: no);
        Until(game, Step.DeclareAttackers, "Ant-Man");
        Shows(game, after);
        game.Emit(new CombatEnded());
        if (no is not null)
            return;
        Assert.Equal("1 x 1/1 Green Creature Insect", Made(game));
        Tell(game, "Mine");
        Buy(game, "Battlegrowth", "{G}");
        Shows(game, "Mine x1, tokens 1");
        Next(game, P1);
        Tell(game, "Foe", who: P1);
        Cast(game, "Battlegrowth", P1);
        Shows(game, "Foe x2, tokens 1");
        Tell(game, "Mine");
        Buy(game, "Battlegrowth", "{G}");
        Shows(game, "Mine x2, tokens 2");
    }

    [Theory]
    [InlineData(null, "Mine x1, Foe x0, lands 3")]
    [InlineData("", "Mine x0, Foe x0, lands 6")]
    public void Anointer_of_Valor_strengthens_any_attacker(string no, string after)
    {
        var game = Open();
        Buy(game, "Anointer of Valor", "{5}{W}");
        Lay(game, "6 Forest, Mine 1/1, their Foe 1/1");
        Tell(game, no: no);
        Until(game, Step.DeclareAttackers, "Mine");
        Shows(game, after + ", Anointer x0, Anointer +Flying");
        game.Emit(new CombatEnded());
        Next(game, P1);
        Until(game, Step.DeclareAttackers, "Foe");
        Shows(game, no is null ? "Mine x1, Foe x1, lands 0" : "Mine x0, Foe x0, lands 6");
    }

    [Fact]
    public void Jugan_Defends_the_Temple_and_rises_as_a_star_that_feeds_newcomers()
    {
        var game = Open();
        Buy(game, "Jugan Defends the Temple // Remnant of the Rising Star", "{2}{G}");
        Assert.Equal("1 x 1/1 Green Creature Human Monk", Made(game));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("G", TapsFor(game, Tokens(game)[0].Id));
        Lay(game, "Mine 1/1, Other 1/1, their Foe 1/1");
        Next(game, P1);
        Tell(game, "Mine|Foe");
        MyMain(game);
        Shows(game, "Mine x1, Foe x1, Other x0");
        Next(game, P1);
        MyMain(game);
        var star = Id(game, "Remnant of the Rising Star");
        Assert.Equal("2/2 Green Creature Enchantment Dragon Spirit", Looks(game, star));
        Shows(game, "Remnant +Flying, Remnant -Trample");
        Lay(game, "5 Forest");
        Tell(game, numbers: [2]);
        Lay(game, "Late 1/1");
        Shows(game, "Late x2, lands 3");
        Tell(game, numbers: [0, 0, 0]);
        Lay(game, "their Ox 1/1, Last 1/1, grown One 1/1, grown Two 1/1");
        Shows(game, "Last x0, lands 3, Remnant 2/2, Remnant -Trample");
        Count(game, Id(game, "Last"), "charge", 1);
        Shows(game, "Remnant 7/7, Remnant +Trample");
    }

    [Theory]
    [InlineData("Forest, Plains", null, "Mine x0, lands 0")]
    [InlineData("Forest, Plains", "", "Mine x1, lands 2")]
    public void Quantum_Entanglement_flickers_as_it_enters_and_at_my_end_step(string board, string no, string after)
    {
        var game = Open();
        var mine = Lay(game, "grown Mine 1/1, " + board)[0];
        Next(game, P1);
        var it = Put(game, "Quantum Entanglement", P0, Zone.Hand);
        Tell(game, no is null ? "Mine of Mine" : "", no: no);
        Spend(game, it, "{1}{W}");
        Shows(game, after);
        Begin(game, Step.End, P1);
        Next(game, P0);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")))
            game.Emit(new Untapped(land.Id));
        Count(game, mine, "+1/+1", 1);
        Tell(game);
        Begin(game, Step.End);
        Shows(game, "Mine x0, Mine field, lands 0");
    }

    [Theory]
    [InlineData("Rock of Mine|Rock", null, "Rock charge=0, Rock untapped, lands 0")]
    [InlineData("", "", "Rock charge=2, Rock tapped, lands 1")]
    public void Escape_Protocol_flickers_an_artifact_or_creature_when_I_cycle(string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Escape Protocol", "{1}{U}");
        Lay(game, "Mine 1/1, tapped Rock is Artifact, Plain is Enchantment, their Foe 1/1, hand Forgotten Cave");
        Count(game, Id(game, "Rock"), "charge", 2);
        Tell(game, aims, no: no);
        Pool(game, "{R}");
        game.Take(Abilities(game, Id(game, "Forgotten Cave"))[0], P0);
        Lay(game, "Forest");
        Settle(game);
        Shows(game, after + ", hand 1, Forgotten Cave grave");
    }

    [Theory]
    [InlineData("Shock", "{R}", "1 x 0/3 Colorless Creature Wall")]
    [InlineData("Llanowar Elves", "{G}", "")]
    public void Invisible_Woman_walls_up_after_a_noncreature_spell(string spell, string mana, string made)
    {
        var game = Open();
        Buy(game, "Invisible Woman", "{2}{W}");
        Buy(game, spell, mana);
        Tell(game, no: "");
        Begin(game, Step.BeginCombat);
        Assert.Equal(made, Made(game));
        if (made != "")
            Assert.True(Has(game, Tokens(game)[0].Id, "Defender") && Has(game, Tokens(game)[0].Id, "Reach"));
    }

    [Theory]
    [InlineData("Mountain, Forest, Plains, Island", "Mine of Foe|Invisible Woman|Mine|Other", null, "Mine 4/1, lands 0", "")]
    [InlineData("Mountain, Forest, Plains, Island", "", "", "Mine 1/1, lands 4", "Foe>Mine")]
    [InlineData("4 Forest", "", null, "Mine 1/1, lands 4", "Foe>Mine")]
    public void Invisible_Woman_hides_an_attacker(string board, string aims, string no, string after, string blocked)
    {
        var game = Open();
        Buy(game, "Invisible Woman", "{2}{W}");
        Lay(game, "Mine 1/1, Other 1/1, their Foe 1/1, " + board);
        Tell(game, aims, no: no);
        Assert.Equal(blocked, Blocking(game, "Mine", "Foe>Mine"));
        Shows(game, after);
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine 1/1");
    }

    [Theory]
    [InlineData("2 Forest", "Foe of Foe|Savai Thundermane", null, "Foe damage=2, life 22, lands 0")]
    [InlineData("2 Forest", "", "", "Foe damage=0, life 20, lands 2")]
    public void Savai_Thundermane_strikes_when_I_cycle(string board, string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Savai Thundermane", "{R}{W}");
        Lay(game, "their Foe 3/3, hand Forgotten Cave");
        Tell(game, aims, no: no);
        Pool(game, "{R}");
        game.Take(Abilities(game, Id(game, "Forgotten Cave"))[0], P0);
        Lay(game, board);
        Settle(game);
        Shows(game, after);
    }

    [Theory]
    [InlineData("Forest, Island", "Mine of Mine", null, "Mine x1, Mine +Flying, Skyrider x0, lands 0")]
    [InlineData("Forest, Island", "", "", "Mine x0, Mine -Flying, lands 2")]
    [InlineData("2 Forest", "", null, "Mine x0, lands 2")]
    public void Skyrider_Patrol_lifts_another_creature(string board, string aims, string no, string after)
    {
        var game = Begun(Step.BeginCombat, "Skyrider Patrol", "{2}{G}{U}", "Mine 1/1, their Foe 1/1, " + board, after + ", Skyrider +Flying", aims, no);
        Next(game, P1);
        Shows(game, "Mine -Flying");
    }

    [Theory]
    [InlineData("3 Forest", "Foe of Foe|Mine|Spined Tyrranax", null, "Foe x1, Foe +Trample, Mine -Trample, lands 0")]
    [InlineData("3 Forest", "", "", "Foe x0, lands 3")]
    public void Spined_Tyrranax_toughens_a_creature(string board, string aims, string no, string after)
    {
        var game = Begun(Step.BeginCombat, "Spined Tyrranax", "{4}{G}", "Mine 1/1, their Foe 1/1, " + board, after, aims, no);
        Next(game, P1);
        Shows(game, "Foe -Trample");
    }

    [Theory]
    [InlineData("2 Forest, their Foe 1/1, their tapped Tired 1/1", "Foe of Foe|Tired", null, "Foe tapped, Foe stun=1, Tired stun=0, lands 0")]
    [InlineData("2 Forest, their tapped Tired 1/1", "Tired", null, "Tired stun=1, lands 0")]
    [InlineData("2 Forest, their Foe 1/1", "", "", "Foe untapped, Foe stun=0, lands 2")]
    public void Snaremaster_Sprite_stuns_a_creature(string board, string aims, string no, string after) =>
        Played("Snaremaster Sprite", "{U}", board, after + ", Snaremaster +Flying", aims, no);

    [Theory]
    [InlineData("2 Swamp, 4 Forest", 2, "Tainted x2, tokens 4, lands 0")]
    [InlineData("2 Swamp, 4 Forest", 1, "Tainted x1, tokens 2, lands 3")]
    [InlineData("2 Swamp, 4 Forest", 0, "Tainted x0, tokens 0, lands 6")]
    public void Tainted_Adversary_calls_twice_as_many_as_it_is_paid_for(string board, int times, string after)
    {
        var game = Open("", "", times == 0 ? "" : $"{times} times");
        Lay(game, board);
        var it = Buy(game, "Tainted Adversary", "{1}{B}");
        Shows(game, after + ", Tainted +Deathtouch");
        if (times == 0)
            return;
        Assert.Equal($"{2 * times} x 2/2 Black Creature Zombie", Made(game));
        var zombie = Tokens(game)[0].Id;
        Next(game, P1);
        var foe = Lay(game, "their Foe 1/1")[0];
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [foe], (zombie, foe));
        Assert.False(game.State.Object(zombie).Blocks(foe));
        game.Emit(new CombatEnded());
        Next(game, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [zombie]);
        Shows(game, $"their life 18, tokens {2 * times - 1}");
    }

    [Fact]
    public void Doom_Reigns_Supreme_counts_villains_and_then_robs_the_opponent()
    {
        var game = Open();
        Buy(game, "Doom Reigns Supreme", "{1}{B}");
        Lay(game, "Rogue 1/1 Villain, Saint 1/1 Hero, their Crook 1/1 Villain");
        Shows(game, "Doom plan=1, life 21, their life 19");
        Lay(game, "3 Rogue 1/1 Villain");
        Shows(game, "Doom plan=4, life 24, their life 16, Doom field");
        Lay(game, "their top Divination, their top Foe 3/3, their top Shock, their top Plains, their top Opt, their top Ox 1/1");
        Tell(game, "P1;Divination|Foe of Divination|Foe|Opt|Shock");
        Lay(game, "Last 1/1 Villain");
        Shows(game, "Doom grave, life 25, their life 15, hand 2, Foe field, Foe mine, Shock exile, Opt exile, Ox library");
        Assert.Equal(P1, game.State.Object(Id(game, "Divination")).Owner);
        Assert.Equal(Zone.Graveyard, In(game, Id(game, "Divination")));
    }

    [Theory]
    [InlineData("their hand Divination, their hand Foe 3/3, their hand Plains", "", null, "hand 2, their hand 2, Divination grave")]
    [InlineData("their hand Divination, their hand Shock, their hand Foe 3/3", "Shock;P1", null, "their life 18, hand 0, their hand 2, Shock grave, Divination hand")]
    [InlineData("their hand Divination", "", "", "hand 0, their hand 1, Divination hand")]
    [InlineData("their hand Foe 3/3, hand Shock", "", null, "hand 1, their hand 1, Foe hand")]
    public void Mindclaw_Shaman_casts_a_spell_out_of_their_hand(string board, string aims, string no, string after) =>
        Played("Mindclaw Shaman", "{4}{R}", board, after, ("P1;" + aims).TrimEnd(';'), no);

    [Theory]
    [InlineData(null, "Swamp exile, hand 2, Divination grave, Opt hand")]
    [InlineData("", "Swamp exile, hand 0, Divination exile, Opt library")]
    public void Wandas_Vision_lets_me_cast_what_my_second_spell_finds(string no, string after)
    {
        var game = Open();
        Buy(game, "Wanda's Vision", "{3}{R}{R}");
        Next(game, P1);
        Next(game, P0);
        Lay(game, "top Swamp, top Divination, top Opt");
        Buy(game, "Sol Ring", "{1}");
        Shows(game, "Swamp library");
        Tell(game, no: no);
        Buy(game, "Llanowar Elves", "{G}");
        Shows(game, after + ", Llanowar field");
        var exiled = game.State.All.Count(x => x.Zone == Zone.Exile);
        Tell(game);
        Buy(game, "Llanowar Elves", "{G}");
        Assert.Equal(exiled, game.State.All.Count(x => x.Zone == Zone.Exile));
    }

    [Fact]
    public void Dragons_Smile_takes_cards_and_casts_one_a_turn_for_nothing()
    {
        var game = Open();
        var it = Buy(game, "Dragon's Smile", "{5}{R}{R}");
        Lay(game, "Crew 3/3, their top Divination, their top Plains, their top Foe 5/5 {5}{G}, their top Ox 4/4 {5}{G}, their top Opt");
        Use(game, it, "crew");
        Shows(game, "Dragon's 4/5, Dragon's +Flying, Crew tapped");
        Fights(game, "Dragon's Smile");
        Shows(game, "their life 16, Divination exile, Plains exile, Foe exile, Ox exile, Opt library");
        Begin(game, Step.Main2);
        Assert.True(MayPlay(game, Id(game, "Divination"), "{2}{U}"));
        Assert.True(MayPlay(game, Id(game, "Foe"), ""));
        Assert.True(MayPlay(game, Id(game, "Ox"), ""));
        Assert.False(MayPlay(game, Put(game, Card("Mine 1/1"), P0, Zone.Hand), ""));
        Spend(game, Id(game, "Foe"), "");
        Shows(game, "Foe field, Foe mine");
        Assert.False(MayPlay(game, Id(game, "Ox"), ""));
        Assert.True(MayPlay(game, Id(game, "Ox"), "{5}{G}"));
        var plains = game.State.All.First(x => x.Card.Name == "Plains" && x.Zone == Zone.Exile).Id;
        Spend(game, plains, "");
        Assert.Equal(P0, game.State.Object(plains).Controller);
        Next(game, P1);
        Assert.False(MayPlay(game, Id(game, "Ox"), "{5}{G}"));
        Next(game, P0);
        Assert.False(MayPlay(game, Id(game, "Ox"), "{5}{G}"));
        Lay(game, "exiled Late 2/2");
        Assert.False(MayPlay(game, Id(game, "Late"), ""));
    }

    [Fact]
    public void Fiend_of_the_Shadows_has_them_exile_a_card_that_I_may_play_ever_after()
    {
        var game = Open();
        var it = Buy(game, "Fiend of the Shadows", "{3}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Lay(game, "their hand Divination, their hand Shock");
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, "Divination of Divination|Shock", who: P1);
        Fights(game, "Fiend");
        Shows(game, "their life 17, Divination exile, Shock hand");
        Dies(game, it);
        Next(game, P1);
        Assert.False(MayPlay(game, Id(game, "Divination"), "{2}{U}", P1));
        Assert.False(MayPlay(game, Id(game, "Divination"), "{2}{U}"));
        Next(game, P0);
        Assert.False(MayPlay(game, Id(game, "Divination"), "{2}"));
        Spend(game, Id(game, "Divination"), "{2}{U}");
        Shows(game, "hand 2, Divination grave, their grave 1");
    }

    [Fact]
    public void Fiend_of_the_Shadows_eats_a_human_to_regenerate()
    {
        var game = Open();
        var it = Buy(game, "Fiend of the Shadows", "{3}{B}{B}");
        Lay(game, "Ox 1/1");
        Assert.False(Offered(game, it));
        Lay(game, "Man 1/1 Human");
        Pay(game, it);
        Shows(game, "Man grave, Ox field");
        Tell(game, "Fiend of the Shadows", who: P1);
        Cast(game, "Lightning Bolt", P1);
        Shows(game, "Fiend field, Fiend tapped");
        Tell(game, "Fiend of the Shadows", who: P1);
        Cast(game, "Lightning Bolt", P1);
        Shows(game, "Fiend grave");
    }

    [Theory]
    [InlineData(null, "Talus +Lifelink, Friend +Lifelink, Ox -Lifelink, Talus x1")]
    [InlineData("counter", "Talus +Lifelink, Friend +Lifelink, Ox -Lifelink, Talus x0")]
    [InlineData("lifelink", "Talus -Lifelink, Friend -Lifelink, Ox -Lifelink, Talus x1")]
    public void Talus_Paladin_offers_lifelink_and_a_counter_each_by_itself(string no, string after)
    {
        var game = Played("Talus Paladin", "{3}{W}", "Friend 1/1 Ally, Ox 1/1", after, no: no);
        Next(game, P1);
        Shows(game, "Friend -Lifelink, Talus -Lifelink");
        Tell(game);
        Lay(game, "their Spy 1/1 Ally");
        Shows(game, "Friend -Lifelink");
        Lay(game, "Late 1/1 Ally");
        Shows(game, $"Late +Lifelink, Friend +Lifelink, Talus x{(no == "counter" ? 1 : 2)}");
    }

    [Theory]
    [InlineData("Leatherhead, Swamp Stalker", "{2}{G}{G}", "hexproof", "Hexproof", "grave", 15)]
    [InlineData("Kappa Tech-Wrecker", "{1}{G}", "deathtouch", "Deathtouch", "exile", 19)]
    public void A_counter_it_came_with_is_spent_on_an_artifact_or_enchantment(string card, string mana, string counter, string keyword, string goes, int life)
    {
        foreach (var no in new[] { null, "" })
        {
            var game = Open();
            var it = Buy(game, card, mana);
            Assert.Equal((1, true), (Counters(game, it, counter), Has(game, it, keyword)));
            Lay(game, "Own is Artifact, their Rock is Artifact, their Charm is Enchantment, their Foe 1/1");
            game.Emit(new SummoningSicknessCleared(P0));
            Tell(game, no is null ? "Charm of Charm|Rock" : "", no: no);
            Fights(game, card.Split(',')[0]);
            Shows(game, $"their life {life}, Rock field, Charm {(no is null ? goes : "field")}");
            Assert.Equal((no is null ? 0 : 1, no is not null), (Counters(game, it, counter), Has(game, it, keyword)));
            if (no is not null)
                continue;
            Tell(game);
            game.Emit(new Untapped(it));
            Fights(game, card.Split(',')[0]);
            Shows(game, "Rock field");
        }
    }

    [Fact]
    public void Leatherhead_spends_any_counter_and_Kappa_only_deathtouch()
    {
        foreach (var (card, mana, after) in new[] { ("Leatherhead, Swamp Stalker", "{2}{G}{G}", "Rock grave"), ("Kappa Tech-Wrecker", "{1}{G}", "Rock field") })
        {
            var game = Open();
            var it = Buy(game, card, mana);
            Count(game, it, card[0] == 'L' ? "hexproof" : "deathtouch", -1);
            Count(game, it, "charge", 1);
            Lay(game, "their Rock is Artifact");
            game.Emit(new SummoningSicknessCleared(P0));
            Fights(game, card.Split(',')[0]);
            Shows(game, after);
            Assert.Equal(card[0] == 'L', Has(game, it, "Trample"));
        }
    }

    [Fact]
    public void Kappa_Tech_Wrecker_comes_by_ninjutsu_with_its_counter()
    {
        var game = Open();
        Lay(game, "Mine 1/1, their Rock is Artifact");
        var it = Put(game, "Kappa Tech-Wrecker", P0, Zone.Hand);
        Until(game, Step.DeclareBlockers, "Mine");
        Pay(game, it, "{1}{G}");
        Shows(game, "Mine hand, Kappa tapped, Kappa deathtouch=1");
        Combat(game, Step.CombatDamage, []);
        Shows(game, "their life 19, Rock exile");
    }

    [Fact]
    public void Forgehammer_Centurion_gathers_oil_from_the_fallen_and_spends_two()
    {
        var game = Open();
        Buy(game, "Forgehammer Centurion", "{2}{R}");
        foreach (var id in Lay(game, "Mine 1/1, their Ox 1/1, Charm is Enchantment"))
            Dies(game, id);
        Shows(game, "Forgehammer oil=1");
        Lay(game, "their Foe 2/2, Rock is Artifact");
        game.Emit(new SummoningSicknessCleared(P0));
        Until(game, Step.DeclareAttackers, "Forgehammer");
        Shows(game, "Forgehammer oil=1");
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(Id(game, "Forgehammer")));
        Dies(game, Id(game, "Rock"));
        Dies(game, Put(game, Bear, P0));
        Shows(game, "Forgehammer oil=3");
        Tell(game, no: "");
        Assert.Equal("Foe>Forgehammer", Blocking(game, "Forgehammer", "Foe>Forgehammer"));
        Shows(game, "Forgehammer oil=3");
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(Id(game, "Forgehammer")));
        Tell(game, "Foe of Foe|Forgehammer Centurion");
        Assert.Equal("", Blocking(game, "Forgehammer", "Foe>Forgehammer"));
        Shows(game, "Forgehammer oil=1");
    }

    [Theory]
    [InlineData("flying", "Flying")]
    [InlineData("vigilance", "Vigilance")]
    [InlineData("deathtouch", "Deathtouch")]
    [InlineData("lifelink", "Lifelink")]
    public void Atraxas_Skitterfang_spends_oil_for_a_keyword_of_my_choice(string says, string keyword)
    {
        var game = Begun(Step.BeginCombat, "Atraxa's Skitterfang", "{3}", "Mine 1/1, their Foe 1/1", "Atraxa's oil=2", "Mine of Atraxa's Skitterfang|Mine", null, says);
        foreach (var each in new[] { "Flying", "Vigilance", "Deathtouch", "Lifelink" })
            Assert.Equal(each == keyword, Has(game, Id(game, "Mine"), each));
        Tell(game, no: "");
        Begin(game, Step.BeginCombat);
        Shows(game, "Atraxa's oil=2");
        Next(game, P1);
        Assert.False(Has(game, Id(game, "Mine"), keyword));
        Count(game, Id(game, "Atraxa's"), "oil", -2);
        Next(game, P0);
        Tell(game);
        Begin(game, Step.BeginCombat);
        Assert.False(Has(game, Id(game, "Mine"), keyword) || Has(game, Id(game, "Atraxa's"), "Flying"));
    }

    [Theory]
    [InlineData(null, "Relic", "Gear grave, Relic hand, Shock grave, Opt grave, Late library")]
    [InlineData("", "", "Gear library, Relic library, Shock library, grave 0")]
    public void Glint_Raker_is_as_strong_as_my_dearest_artifact_and_looks_for_another(string no, string aims, string after)
    {
        var game = Open();
        Buy(game, "Glint Raker", "{3}{U}");
        Shows(game, "Glint 1/3, Glint +Flying");
        Lay(game, "Rock is Artifact {3}, Pebble is Artifact {1}, their Boulder is Artifact {7}");
        Shows(game, "Glint 4/3");
        Lay(game, "top Gear is Artifact, top Shock, top Relic is Artifact, top Opt, top Late is Artifact");
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, no: no);
        Fights(game, "Glint");
        Shows(game, "their life 16, " + after);
    }

    [Theory]
    [InlineData("Treasure|Treasure;Mine|Foe of Foe|Mine|Other|Swashbuckler Extraordinaire", null, "Mine +DoubleStrike, Foe +DoubleStrike, Other -DoubleStrike, tokens 1")]
    [InlineData("Treasure;Mine", null, "Mine +DoubleStrike, Other -DoubleStrike, tokens 2")]
    [InlineData("", "", "Mine -DoubleStrike, tokens 3")]
    public void Swashbuckler_Extraordinaire_spends_treasures_on_double_strike(string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Swashbuckler Extraordinaire", "{2}{R}");
        Assert.Equal("1 x Colorless Artifact Treasure", Made(game));
        Lay(game, "2 token Treasure is Artifact:Treasure, Mine 1/1, Other 1/1, their Foe 1/1");
        Tell(game, aims, no: no);
        Until(game, Step.DeclareAttackers, "Mine|Other");
        Shows(game, after);
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine -DoubleStrike");
    }

    [Theory]
    [InlineData(2, "Snack|Snack;Mine|Other of Mine|Other", null, "Mine 4/4, Mine +Trample, Mine +Indestructible, Other 4/4, Home 1/1, tokens 1")]
    [InlineData(1, "Snack;Mine", null, "Mine 4/4, Other 1/1, tokens 2")]
    [InlineData(0, "", "", "Mine 1/1, Other 1/1, tokens 3")]
    public void Campsite_Cuisine_feeds_attackers(int x, string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Campsite Cuisine", "{1}{G}");
        Assert.Equal("1 x Colorless Artifact Food", Made(game));
        Lay(game, "2 token Snack is Artifact:Food, Mine 1/1, Other 1/1, Home 1/1, their Foe 1/1");
        Tell(game, aims, no: no, numbers: [x]);
        Until(game, Step.DeclareAttackers, "Mine|Other");
        Shows(game, after);
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine 1/1, Mine -Trample, Mine -Indestructible");
    }

    [Fact]
    public void Campsite_Cuisine_cooks_for_my_legends()
    {
        var game = Open();
        Buy(game, "Campsite Cuisine", "{1}{G}");
        Lay(game, "Mine 1/1, their Hurska Sweet-Tooth, Honden of Seeing Winds");
        Shows(game, "tokens 1");
        Lay(game, "Hurska Sweet-Tooth");
        Shows(game, "tokens 2");
    }

    [Theory]
    [InlineData("soldier;damage", null, "their life 17, Mine grave, hand 0, life 20, tokens 3")]
    [InlineData("soldier;draw", null, "their life 20, Mine grave, hand 1, life 19, tokens 3")]
    [InlineData("draw;damage", null, "their life 19, Mine grave, hand 1, life 19, tokens 1")]
    [InlineData("", "", "their life 20, Mine field, hand 0, life 20, tokens 1")]
    public void Caesar_gives_a_creature_for_two_of_three_orders(string says, string no, string after)
    {
        var game = Open();
        Buy(game, "Caesar, Legion's Emperor", "{1}{R}{W}{B}");
        Lay(game, "Mine 1/1, token Runt 1/1, token Rock is Artifact, Other 1/1, their token Foe 1/1");
        Dies(game, Id(game, "Rock"));
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, no is null ? "Mine of Mine|Other|Runt" : "", says, no);
        Until(game, Step.DeclareAttackers, "Other");
        Shows(game, after);
        foreach (var soldier in Tokens(game).Where(x => x.Card.Name != "Runt"))
        {
            Assert.Equal("1/1 White Red Creature Human Soldier", Looks(game, soldier.Id).Replace("Creature Soldier", "Creature Human Soldier"));
            Assert.True(soldier.Tapped && soldier.Attacking && Has(game, soldier.Id, "Haste"));
        }
    }

    [Theory]
    [InlineData("Mine", "Foe of Foe|Heart-Piercer Manticore|Other|P0|P1", null, "Mine grave, Foe damage=3")]
    [InlineData("Other", "P1", null, "Other grave, their life 19, Mine field")]
    [InlineData("", "", "", "Mine field, Other field, their life 20")]
    public void Heart_Piercer_Manticore_throws_another_creature(string thrown, string aim, string no, string after) =>
        Played("Heart-Piercer Manticore", "{2}{R}{R}", "grown Mine 2/2, Other 1/1, their Foe 5/5", after, thrown == "" ? "" : $"{thrown} of Mine|Other;{aim}", no);

    [Fact]
    public void Heart_Piercer_Manticore_is_embalmed_and_throws_again()
    {
        var game = Open("P1");
        var it = Put(game, "Heart-Piercer Manticore", P0, Zone.Graveyard);
        Lay(game, "Mine 2/2");
        Pay(game, it, "{5}{R}", "embalm");
        Shows(game, "Heart-Piercer exile, Mine grave, their life 18, tokens 1");
        Assert.Equal("1 x 4/3 White Creature Manticore Zombie", Made(game));
    }

    [Theory]
    [InlineData("Terror Ballista", "{7}", true)]
    [InlineData("Cavalier of Night", "{2}{B}{B}{B}", false)]
    [InlineData("Killmonger, Scourge of Wakanda", "{2}{B}{G}", false)]
    public void Another_creature_given_up_destroys_one_of_theirs(string card, string mana, bool attacks)
    {
        var nonland = card.StartsWith("Killmonger");
        foreach (var no in new[] { null, "" })
        {
            var aims = no is null ? "Mine of Mine|Other;" + (nonland ? "Rock of Foe|Ox|Rock" : "Foe of Foe|Ox") : "";
            var game = Open(aims, no: no);
            Lay(game, "Mine 1/1, Other 1/1, their Foe 5/5, their Ox 1/1, their Rock is Artifact, their Plains");
            if (attacks) Tell(game);
            Buy(game, card, mana);
            if (attacks)
            {
                Shows(game, "Mine field");
                game.Emit(new SummoningSicknessCleared(P0));
                Tell(game, aims, no: no);
                Until(game, Step.DeclareAttackers, card);
            }
            Shows(game, no is null ? $"Mine grave, Other field, Ox field, Foe {(nonland ? "field" : "grave")}, Rock {(nonland ? "grave" : "field")}" : "Mine field, Foe field, Rock field");
        }
    }

    [Fact]
    public void Terror_Ballista_is_unearthed_for_a_turn()
    {
        var game = Open();
        var it = Put(game, "Terror Ballista", P0, Zone.Graveyard);
        Pay(game, it, "{3}{B}{B}", "unearth");
        Shows(game, "Terror field, Terror +Haste, Terror +Menace");
        Begin(game, Step.End);
        Shows(game, "Terror exile");
    }

    [Fact]
    public void Cavalier_of_Night_raises_a_cheap_creature_as_it_dies()
    {
        var game = Open();
        var it = Buy(game, "Cavalier of Night", "{2}{B}{B}{B}");
        Assert.True(Has(game, it, "Lifelink"));
        Lay(game, "grave Dead 1/1 {2}{G}, grave Late 1/1 {G}, grave Big 1/1 {3}{G}, grave Rock is Artifact, their grave Theirs 1/1");
        Tell(game, "Dead of Dead|Late");
        Dies(game, it);
        Shows(game, "Dead field, Late grave, Big grave");
    }

    [Fact]
    public void Killmonger_grows_by_two_creature_cards_in_my_graveyard()
    {
        var game = Open();
        Buy(game, "Killmonger, Scourge of Wakanda", "{2}{B}{G}");
        Lay(game, "grave Dead 1/1, grave Shock, their grave Theirs 1/1");
        Shows(game, "Killmonger 3/3");
        Lay(game, "grave Dead 1/1");
        Shows(game, "Killmonger 5/4");
        Lay(game, "grave Dead 1/1");
        Shows(game, "Killmonger 5/4");
    }

    [Theory]
    [InlineData("Mine of Mine|Other|Rock;Other|Foe of Foe|Glorifier of Suffering|Other", null, "Mine grave, Other x1, Foe x1, Glorifier x0")]
    [InlineData("Rock;Glorifier of Suffering", null, "Rock grave, Mine field, Glorifier x1, Other x0")]
    [InlineData("Rock;-", null, "Rock grave, Glorifier x0, Other x0")]
    [InlineData("", "", "Rock field, Mine field, Other x0")]
    public void Glorifier_of_Suffering_gives_one_for_two_counters(string aims, string no, string after) =>
        Played("Glorifier of Suffering", "{2}{W}", "Mine 1/1, Other 1/1, Rock is Artifact, Charm is Enchantment, their Foe 1/1", after, aims, no);

    [Theory]
    [InlineData("Rock is Artifact, Mine 1/1", "P1", null, "Rock grave, their life 17")]
    [InlineData("Rock is Artifact", "", "", "Rock field, their life 20")]
    [InlineData("Mine 1/1, their Gear is Artifact", "", null, "Mine field, Gear field, their life 20")]
    public void Cornered_Crook_shoots_for_an_artifact(string board, string aims, string no, string after) =>
        Played("Cornered Crook", "{4}{R}", board, after, aims, no);

    [Theory]
    [InlineData("Mine 1/1, their Jace Beleren, their Foe 1/1", "Mine;P1 of Jace Beleren|P1", null, "Mine grave, their life 18, Jace loyalty=3")]
    [InlineData("their Jace Beleren", "Jace Beleren", null, "Fireblade grave, their life 20, Jace loyalty=1")]
    [InlineData("Mine 1/1", "", "", "Mine field, Fireblade field, their life 20")]
    public void Fireblade_Artist_burns_them_for_a_creature_in_my_upkeep(string board, string aims, string no, string after)
    {
        var game = Begun(Step.Upkeep, "Fireblade Artist", "{B}{R}", board, after, aims, no);
        if (no is not null)
            Assert.True(Has(game, Id(game, "Fireblade"), "Haste"));
    }

    [Theory]
    [InlineData("Mine 1/1, Car is Artifact:Vehicle, Rock is Artifact", "Car of Car|Gastal Blockbuster|Mine;Gear", null, "Car grave, Gear grave, Other field")]
    [InlineData("Mine 1/1", "Mine;Other of Gear|Other", null, "Mine grave, Gear field, Other grave")]
    [InlineData("Mine 1/1", "", "", "Mine field, Gear field, Other field")]
    public void Gastal_Blockbuster_breaks_an_artifact_for_a_creature_or_vehicle(string board, string aims, string no, string after) =>
        Played("Gastal Blockbuster", "{2}{R}", "their Gear is Artifact, their Other is Artifact, their Foe 1/1, " + board, after, aims, no);

    [Theory]
    [InlineData("token Runt 1/1, Mine 1/1", "Foe of Foe|Ox", null, "tokens 0, Foe exile, Mine field")]
    [InlineData("token Runt 1/1", "", "", "tokens 1, Foe field")]
    [InlineData("Mine 1/1", "", null, "Mine field, Foe field")]
    public void Shire_Shirriff_jails_a_creature_for_a_token(string board, string aims, string no, string after)
    {
        var game = Played("Shire Shirriff", "{1}{W}", "their Foe 1/1, their Ox 1/1, " + board, after + ", Shire +Vigilance", aims, no);
        Dies(game, Id(game, "Shire"));
        Shows(game, "Foe field, Foe theirs");
    }

    [Theory]
    [InlineData("Shock of Opt|Shock", null, "tokens 0")]
    [InlineData("", "", "tokens 1")]
    public void The_Fugitive_Doctor_gives_flashback_for_a_clue(string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "The Fugitive Doctor", "{3}{R}{G}");
        Assert.Equal("1 x Colorless Artifact Clue", Made(game));
        Lay(game, "grave Shock, grave Opt, grave Dead 1/1");
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, no: no);
        Until(game, Step.DeclareAttackers, "The Fugitive Doctor");
        Shows(game, after);
        Assert.False(MayPlay(game, Id(game, "Shock"), "{R}"));
        Assert.Equal(no is null, MayPlay(game, Id(game, "Shock"), "{2}{R}{G}"));
        Assert.False(MayPlay(game, Id(game, "Opt"), "{2}{R}{G}{U}"));
        if (no is not null)
            return;
        Tell(game, "P1");
        Spend(game, Id(game, "Shock"), "{2}{R}{G}");
        Shows(game, "Shock exile, their life 18");
    }

    [Theory]
    [InlineData("Mine 1/1, grave Dead 1/1, grave Shock", "Mine", null, "Mine grave, Ox grave, Foe field, Winter 2/3")]
    [InlineData("Jace Beleren, Mine 1/1", "Jace Beleren of Jace Beleren|Mine|Winter", null, "Jace grave, Ox grave, Winter 1/3")]
    [InlineData("Mine 1/1, grave Dead 1/1, their grave Theirs 1/1", "", "", "Mine field, Ox field, Foe field, Winter 1/3")]
    public void Winter_has_them_give_up_a_creature_for_one_of_mine_and_counts_the_dead(string board, string aims, string no, string after)
    {
        var game = Open(aims, no: no);
        Lay(game, "their Foe 1/1, their Ox 1/1, " + board);
        Tell(game, no is null ? "Ox of Foe|Ox" : "", who: P1);
        Buy(game, "Winter, Tormented Loner", "{2}{B}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("Shock", "P1 of P0|P1", null, "Mine grave, their hand 1, Opt hand")]
    [InlineData("Divination", "P1", null, "Mine grave, their hand 3")]
    [InlineData("", "", "", "Mine field, their hand 3")]
    public void Cabal_Therapist_takes_a_name_from_a_hand(string named, string aims, string no, string after)
    {
        var game = Open();
        Buy(game, "Cabal Therapist", "{B}");
        Lay(game, "grave Shock, grave Divination, Mine 1/1, their hand 2 Shock, their hand Opt");
        Tell(game, no is null ? "Mine of Cabal Therapist|Mine;" + aims : "", named, no);
        Begin(game, Step.Main1);
        Shows(game, after + ", Cabal +Menace");
    }

    [Theory]
    [InlineData("Mine of Mine|Unscrupulous Contractor;P0 of P0|P1", null, "Mine grave, hand 2, life 18")]
    [InlineData("Mine;P1", null, "Mine grave, hand 0, their hand 2, their life 18")]
    [InlineData("", "", "Mine field, hand 0, their hand 0")]
    public void Unscrupulous_Contractor_sells_a_creature_for_two_cards(string aims, string no, string after) =>
        Played("Unscrupulous Contractor", "{2}{B}", "Mine 1/1", after, aims, no);

    [Fact]
    public void Unscrupulous_Contractor_is_plotted_for_a_later_turn()
    {
        var game = Open();
        var it = Put(game, "Unscrupulous Contractor", P0, Zone.Hand);
        Spend(game, it, "{2}{B}", other: true);
        Shows(game, "Unscrupulous exile");
        Assert.False(MayPlay(game, it, ""));
        Next(game, P1);
        Next(game, P0);
        Tell(game, no: "");
        Spend(game, it, "");
        Shows(game, "Unscrupulous field");
    }

    [Theory]
    [InlineData("Rock is Artifact, Mine 1/1", "Rock of Rock|Selfcraft Mechan;Mine of Foe|Mine|Selfcraft Mechan", null, "Rock grave, Mine x1, hand 1")]
    [InlineData("Mine 1/1", "Foe", null, "Selfcraft grave, Foe x1, Mine x0, hand 1")]
    [InlineData("Rock is Artifact, Mine 1/1", "", "", "Rock field, Mine x0, hand 0")]
    public void Selfcraft_Mechan_turns_an_artifact_into_a_counter_and_a_card(string board, string aims, string no, string after) =>
        Played("Selfcraft Mechan", "{3}{U}", "their Foe 1/1, " + board, after, aims, no);

    [Theory]
    [InlineData("Charm of Charm|Felothar|Mine", null, "Charm grave, Mine x1, Felothar x1, Foe x0")]
    [InlineData("", "", "Charm field, Mine x0, Felothar x0")]
    public void Felothar_strengthens_all_for_a_permanent_as_she_enters_and_attacks(string aims, string no, string after)
    {
        var game = Played("Felothar, Dawn of the Abzan", "{W}{B}{G}", "Forest, Mine 1/1, Charm is Enchantment, their Foe 1/1", after + ", Felothar +Trample, Forest field", aims, no);
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, "Mine");
        Until(game, Step.DeclareAttackers, "Felothar");
        Shows(game, $"Mine grave, Felothar x{(no is null ? 2 : 1)}");
    }

    [Theory]
    [InlineData("Gob", "draw", null, "Gob grave, hand 1, tokens 0")]
    [InlineData("Gob", "treasure", null, "Gob grave, hand 0, tokens 1")]
    [InlineData("Gorbag", "draw", null, "Gorbag grave, hand 1")]
    [InlineData("Ox", "", null, "Ox field, hand 0, tokens 0")]
    [InlineData("Gob", "", "", "Gob field, hand 0, tokens 0")]
    public void Gorbag_rewards_goblins_and_orcs_given_up_after_a_hit(string attacker, string says, string no, string after) =>
        Fought("Gorbag of Minas Morgul", "{1}{B}", "Gob 1/1 Goblin, Ox 1/1", attacker, "", after, "", no, says);

    [Theory]
    [InlineData("Dead of Dead|Late", null, "their life 16, Dead field, The Falcon grave")]
    [InlineData("", "", "their life 16, Dead grave, The Falcon field")]
    public void The_Falcon_is_given_up_for_a_creature_and_flies_again(string aims, string no, string after)
    {
        var game = Open();
        var it = Buy(game, "The Falcon, Airship Restored", "{2}{B}");
        Lay(game, "Crew 2/2, grave Dead 5/5, grave Late 1/1, grave Shock");
        Use(game, it, "crew");
        Shows(game, "The Falcon 4/3, The Falcon +Flying");
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, no: no);
        Fights(game, "The Falcon");
        Shows(game, after);
        if (no is not null)
            return;
        Pay(game, it, "{4}{B}");
        Shows(game, "The Falcon field, The Falcon tapped");
    }

    [Theory]
    [InlineData("Charm of Charm|Own|Rock", null, "their life 19, Flaxen grave, Charm grave, Rock field")]
    [InlineData("", "", "their life 19, Flaxen field, Charm field, Rock field")]
    public void Flaxen_Intruder_breaks_something_after_a_hit(string aims, string no, string after) =>
        Fought("Flaxen Intruder // Welcome Home", "{G}", "Own is Artifact, their Charm is Enchantment, their Rock is Artifact, their Foe 1/1", "Flaxen", "", after, aims, no);

    [Fact]
    public void Flaxen_Intruder_is_welcomed_home_first()
    {
        var game = Open();
        var it = Put(game, "Flaxen Intruder // Welcome Home", P0, Zone.Hand);
        Spend(game, it, "{5}{G}{G}", other: true);
        Assert.Equal("3 x 2/2 Green Creature Bear", Made(game));
        Shows(game, "Flaxen exile");
        Spend(game, it, "{G}");
        Shows(game, "Flaxen field, Flaxen 1/2");
    }

    [Theory]
    [InlineData("Foe of Bringer of the Red Dawn|Foe|Mine", null, "Foe untapped, Foe mine, Foe +Haste")]
    [InlineData("Mine", null, "Mine untapped, Mine +Haste, Foe theirs, Foe tapped")]
    [InlineData("Foe", "", "Foe tapped, Foe theirs, Mine -Haste")]
    public void Bringer_of_the_Red_Dawn_borrows_a_creature_each_upkeep(string aims, string no, string after)
    {
        var game = Begun(Step.Upkeep, "Bringer of the Red Dawn", "{7}{R}{R}", "tapped Mine 1/1, their tapped Foe 5/5", after + ", Bringer +Trample", aims, no);
        Next(game, P1);
        Shows(game, "Foe theirs, Foe -Haste, Mine -Haste");
    }

    [Fact]
    public void Bringer_of_the_Red_Dawn_comes_for_five_colors()
    {
        var game = Open();
        var it = Put(game, "Bringer of the Red Dawn", P0, Zone.Hand);
        Assert.False(MayPlay(game, it, "{W}{U}{B}{R}{1}"));
        Spend(game, it, "{W}{U}{B}{R}{G}");
        Shows(game, "Bringer field");
    }

    [Theory]
    [InlineData("Mine|Other of Mine|Other", null, "Mine tapped, Other tapped, Ledev 4/4")]
    [InlineData("Mine", null, "Mine tapped, Other untapped, Ledev 3/3")]
    [InlineData("", "", "Mine untapped, Ledev 2/2")]
    public void Ledev_Champion_grows_by_those_who_stay_and_tap(string aims, string no, string after)
    {
        var game = Open();
        var it = Buy(game, "Ledev Champion", "{1}{G}{W}");
        game.Emit(new SummoningSicknessCleared(P0));
        Lay(game, "Mine 1/1, Other 1/1, tapped Tired 1/1, their Foe 1/1");
        Tell(game, aims, no: no);
        Until(game, Step.DeclareAttackers, "Ledev");
        Shows(game, after);
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Ledev 2/2");
        Pay(game, it, "{3}{G}{W}");
        Assert.Equal("1 x 1/1 White Creature Soldier", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Lifelink"));
    }

    [Theory]
    [InlineData("Fish 1/1 Merfolk", "Dead of Dead|Late", null, "Fish tapped, Dead field, Late grave")]
    [InlineData("Fish 1/1 Merfolk", "", "", "Fish untapped, Dead grave")]
    [InlineData("tapped Fish 1/1 Merfolk, Ox 1/1", "", null, "Ox untapped, Dead grave")]
    public void Meanders_Guide_raises_a_cheap_creature_for_a_tapped_merfolk(string board, string aims, string no, string after) =>
        Fought("Meanders Guide", "{2}{W}", "grave Dead 1/1 {2}{G}, grave Late 1/1 {G}, grave Big 1/1 {3}{G}, " + board, "Meanders", "", after + ", Big grave", aims, no);

    [Theory]
    [InlineData("Foe of Foe|Mine", null, "The Fire Nation Drill tapped, Foe grave, Big field")]
    [InlineData("", "", "The Fire Nation Drill untapped, Foe field")]
    public void The_Fire_Nation_Drill_bores_through_a_creature(string aims, string no, string after) =>
        Played("The Fire Nation Drill", "{2}{B}{B}", "Mine 1/1, their Foe 4/9, their Big 5/5", after, aims, no);

    [Fact]
    public void The_Fire_Nation_Drill_strips_their_wards_for_the_turn()
    {
        var game = Open(no: "");
        var it = Buy(game, "The Fire Nation Drill", "{2}{B}{B}");
        Lay(game, "Crew 2/2, their with Hexproof with Indestructible Foe 1/1, with Indestructible Mine 1/1");
        Pay(game, it, "{1}", "hexproof");
        Shows(game, "Foe -Hexproof, Foe -Indestructible, Mine +Indestructible");
        Lay(game, "their with Hexproof Late 1/1");
        Shows(game, "Late +Hexproof");
        Next(game, P1);
        Shows(game, "Foe +Hexproof, Foe +Indestructible");
        Use(game, it, "crew");
        Shows(game, "The Fire Nation Drill 6/3, The Fire Nation Drill +Trample");
    }

    [Fact]
    public void Trepanation_Blade_bores_for_land()
    {
        var game = Open();
        var it = Buy(game, "Trepanation Blade", "{3}");
        Lay(game, "Mine 2/2, their top Shock, their top Opt, their top Plains, their top Ox 1/1");
        Pay(game, it, "{2}", "equip");
        Until(game, Step.DeclareAttackers, "Mine");
        Shows(game, "Mine 5/2, Shock grave, Opt grave, their grave 3, Ox library");
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Fact]
    public void Consuming_Aberration_feeds_on_their_library()
    {
        var game = Open();
        Lay(game, "their grave Shock, grave 3 Opt");
        var it = Buy(game, "Consuming Aberration", "{3}{U}{B}");
        Shows(game, "Consuming 1/1");
        Lay(game, "their top Divination, their top Plains, their top Ox 1/1");
        Tell(game, "P0", who: P1);
        Cast(game, "Shock", P1);
        Shows(game, "their grave 2");
        Buy(game, "Sol Ring", "{1}");
        Shows(game, "their grave 4, Divination grave, Ox library, Consuming 4/4");
        game.MoveToZone(it, Zone.Hand);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Fire_Nation_Turret_arms_a_creature_and_loads_fifty_charges()
    {
        var game = Open();
        var it = Buy(game, "Fire Nation Turret", "{2}{R}");
        Lay(game, "Mine 1/1, their Foe 1/1");
        Tell(game, "Mine of Foe|Mine");
        Until(game, Step.DeclareAttackers, "Mine");
        Shows(game, "Mine 3/1");
        Assert.Equal(2, PoolOf(game, Color.Red));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine 1/1");
        Next(game, P0);
        Tell(game, "-");
        Begin(game, Step.BeginCombat);
        Shows(game, "Mine 1/1, Foe 1/1");
        Begin(game, Step.Main2);
        Pay(game, it, "{R}", "put a charge");
        Count(game, it, "charge", 48);
        Assert.False(Offered(game, it, "", "fifty"));
        Count(game, it, "charge", 1);
        Tell(game, "P1");
        Pay(game, it, "", "fifty");
        Shows(game, "their life -30, Fire charge=0");
    }

    [Fact]
    public void Quickbeam_strengthens_two_creatures_for_each_treefolk()
    {
        var game = Open("Mine|Foe of Foe|Mine|Quickbeam");
        Lay(game, "Mine 1/1, their Foe 1/1");
        Buy(game, "Quickbeam, Upstart Ent", "{4}{G}{G}");
        Shows(game, "Mine 3/3, Mine +Trample, Foe 3/3, Quickbeam 5/6");
        Tell(game, "Quickbeam");
        Lay(game, "Oak 1/1 Treefolk");
        Shows(game, "Quickbeam 7/8, Mine 3/3, Oak 1/1");
        Tell(game);
        Lay(game, "Ox 1/1, their Elm 1/1 Treefolk");
        Next(game, P1);
        Shows(game, "Mine 1/1, Mine -Trample, Quickbeam 5/6");
    }

    [Fact]
    public void Syr_Vondam_lends_an_edge_as_he_enters_and_attacks()
    {
        var game = Open();
        Lay(game, "Mine 1/1, their Foe 1/1");
        var it = Buy(game, "Syr Vondam, the Lucent", "{2}{W}{B}{B}");
        Assert.True(Has(game, it, "Deathtouch") && Has(game, it, "Lifelink"));
        Shows(game, "Mine 2/1, Mine +Deathtouch, Foe 1/1, Foe -Deathtouch, Syr 4/4");
        Next(game, P1);
        Shows(game, "Mine 1/1, Mine -Deathtouch");
        Next(game, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Until(game, Step.DeclareAttackers, "Syr");
        Shows(game, "Mine 2/1, Mine +Deathtouch, Syr 4/4");
    }

    [Fact]
    public void Salvation_Colossus_shields_the_others_whoever_attacks()
    {
        var game = Open();
        var it = Buy(game, "Salvation Colossus", "{6}{W}{W}");
        foreach (var keyword in new[] { "Flying", "Vigilance", "Trample" })
            Assert.True(Has(game, it, keyword));
        Lay(game, "Mine 1/1, Other 1/1, their Foe 1/1");
        Until(game, Step.DeclareAttackers, "Mine");
        Shows(game, "Mine 3/3, Mine +Indestructible, Other 3/3, Foe 1/1, Salvation 9/9, Salvation -Indestructible");
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine 1/1, Mine -Indestructible");
    }

    [Fact]
    public void Salvation_Colossus_is_unearthed_for_eight_energy()
    {
        var game = Open();
        var it = Put(game, "Salvation Colossus", P0, Zone.Graveyard);
        game.Emit(new EnergyChanged(P0, 7));
        Assert.False(Offered(game, it));
        game.Emit(new EnergyChanged(P0, 2));
        Pay(game, it, "", "unearth");
        Shows(game, "energy 1, Salvation field, Salvation +Haste");
        Begin(game, Step.End);
        Shows(game, "Salvation exile");
    }

    [Theory]
    [InlineData("Kami", "{1}{G}", true)]
    [InlineData("Glacial Ray", "{1}{R}", true)]
    [InlineData("Llanowar Elves", "{G}", false)]
    public void Kodama_of_the_South_Tree_rallies_the_others_for_spirits_and_arcane(string spell, string mana, bool rallies)
    {
        var game = Open();
        Buy(game, "Kodama of the South Tree", "{2}{G}{G}");
        Lay(game, "Mine 1/1, their Foe 1/3");
        Tell(game, spell == "Glacial Ray" ? "P1" : "");
        Spend(game, Put(game, spell == "Kami" ? Creature("Kami", 1, 1, "Spirit") : Named(spell), P0, Zone.Hand), mana);
        Shows(game, rallies ? "Mine 2/2, Mine +Trample, Foe 1/3, Kodama 4/4" : "Mine 1/1, Mine -Trample, Kodama 4/4");
        Next(game, P1);
        Shows(game, "Mine 1/1, Mine -Trample");
    }

    [Fact]
    public void Burning_Yard_Trainer_drills_another_knight()
    {
        var game = Open("Sir of Dame|Sir");
        Lay(game, "Sir 1/1 Knight, Dame 1/1 Knight, Mine 1/1, their Foe 1/1 Knight");
        var it = Buy(game, "Burning-Yard Trainer", "{4}{R}");
        Assert.True(Has(game, it, "Trample") && Has(game, it, "Haste"));
        Shows(game, "Sir 3/3, Sir +Trample, Sir +Haste, Dame 1/1, Burning-Yard 3/3");
        Next(game, P1);
        Shows(game, "Sir 1/1, Sir -Trample, Sir -Haste");
    }

    [Fact]
    public void Living_Lightning_charges_another_creature_each_combat()
    {
        var game = Begun(Step.BeginCombat, "Living Lightning, Charged Up", "{4}{R}", "Mine 1/1, Other 1/1, their Foe 1/1", "Mine 2/1, Mine +Haste, Other 1/1, Living 3/3, Living +Flying, Living +Haste", "Mine of Mine|Other");
        Next(game, P1);
        Begin(game, Step.BeginCombat, P1);
        Shows(game, "Mine 1/1, Mine -Haste");
    }

    [Fact]
    public void Brambleguard_Veteran_rallies_raccoons_at_the_fourth_mana_of_a_turn()
    {
        var game = Open();
        Buy(game, "Brambleguard Veteran", "{1}{G}{G}");
        Lay(game, "Coon 1/1 Raccoon, Ox 1/1, their Foe 1/1 Raccoon");
        Shows(game, "Coon 1/1");
        Buy(game, "Sol Ring", "{1}");
        Shows(game, "Coon 2/2, Coon +Vigilance, Brambleguard 4/5, Ox 1/1, Foe 1/1");
        Buy(game, "Divination", "{2}{U}");
        Buy(game, "Divination", "{2}{U}");
        Shows(game, "Coon 2/2");
        Next(game, P1);
        Shows(game, "Coon 1/1, Coon -Vigilance");
        Next(game, P0);
        Buy(game, "Divination", "{2}{U}");
        Shows(game, "Coon 1/1");
        Buy(game, "Divination", "{2}{U}");
        Shows(game, "Coon 2/2, Ox 1/1");
    }

    [Theory]
    [InlineData(3, "Myr|Myr|Myr of Myr|Myr|Myr|Myr", "their life 10")]
    [InlineData(4, "", "their life 8")]
    [InlineData(0, "", "their life 16")]
    public void Myr_Battlesphere_taps_as_many_myr_as_I_choose(int x, string aims, string after)
    {
        var game = Open();
        var it = Buy(game, "Myr Battlesphere", "{7}");
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, aims, numbers: [x]);
        Fight(game, [it], []);
        Shows(game, after);
        Assert.Equal(x, game.State.Battlefield.Count(o => o.Card.Name == "Myr" && o.Tapped));
    }

    [Theory]
    [InlineData(2, "Foe of Foe|Nightshade Assassin;Dark|Dusk of Dark|Dusk|Night", "Foe 2/2, hand 4")]
    [InlineData(3, "Foe of Foe|Nightshade Assassin", "Foe 1/1, hand 4")]
    [InlineData(0, "Foe of Foe|Nightshade Assassin", "Foe 4/4, hand 4")]
    public void Nightshade_Assassin_reveals_as_many_black_cards_as_I_choose(int x, string aims, string after) =>
        Played("Nightshade Assassin", "{2}{B}{B}", "their Foe 4/4, hand Dark 1/1 {B}, hand Dusk 1/1 {B}, hand Night 1/1 {B}, hand Shock", after, aims, numbers: [x]);

    [Fact]
    public void Pact_Weapon_lends_its_bearer_the_drawn_cards_mana_value()
    {
        var game = Open();
        var it = Buy(game, "Pact Weapon", "{3}{B}");
        Lay(game, "Mine 2/2, hand Shock, top Divination");
        Pay(game, it, "", "equip");
        Until(game, Step.DeclareAttackers, "Mine");
        Shows(game, "Mine 5/5, life 17, Divination hand, Shock grave");
    }
}
