using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 053: triggers that return, recover or exile cards, that choose one of several modes, and that keep creatures from blocking or being blocked.</summary>
public sealed class Parcel053Tests : CardPlay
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
        // (A comma parts the list: "Loran; Disciple of History".)
        name = name.Replace("; ", ", ");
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

    /// <summary>What an item says, as it is: "Foe grave", "Foe 3/3", "Foe x2" (+1/+1 counters), "Foe +Flying", "Foe +FirstStrike", "Foe tapped", "Foe theirs", "life 23", "their hand 2", "Saga lore=2", "Foe damage=1", "Hat on:Foe", "Curse on:P1", "lands 2" (untapped ones).</summary>
    static string AsItIs(Game game, string item)
    {
        var at = item.LastIndexOf(' ');
        var (name, what) = (item[..at], item[(at + 1)..].Replace('_', ' '));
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
            _ when what.StartsWith("on:") => $"on:{(it.AttachedToPlayer is { } player ? "P" + player.Value : it.AttachedTo is { } bearer ? Short(game, bearer) : "nothing")}",
            "bottom" => it.Zone == Zone.Library && game.State.Player(it.Owner).Library[^1] == id ? "bottom" : "elsewhere",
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


    /// <summary>The opponent casts a card at <paramref name="aim"/> with just this mana in the pool, which may be more than it costs.</summary>
    static ObjectId Theirs(Game game, string name, string mana, string aim = "", bool settle = true)
    {
        Tell(game, aim, who: P1);
        var card = Put(game, name, P1, Zone.Hand);
        Assert.True(MayPlay(game, card, mana, P1), $"{name} can't be cast by them");
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == card), P1);
        if (settle)
            Settle(game);
        return card;
    }

    static void Gives(Game game, string name, PlayerId to) => game.Emit(new ControlChanged(Id(game, name), to));

    static void Kill(Game game, string name) => Dies(game, Id(game, name));

    static void Goes(Game game, string name, Zone zone)
    {
        game.MoveToZone(Id(game, name), zone);
        Settle(game);
    }

    /// <summary>The card cast for its mana, and ready to attack, on this board.</summary>
    static Game Ready(string card, string mana, string board, string aims = "", string later = "", string no = null, string says = "")
    {
        var game = Open(aims, no: no, says: says);
        Lay(game, board);
        Buy(game, card, mana);
        Lay(game, later);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static bool NothingAsked(Game game) => Of(game).Log.Count == 0 && Of(game, P1).Log.Count == 0;

    /// <summary>Everything untaps, and my next turn is in its main phase.</summary>
    static void MyNext(Game game)
    {
        Next(game, P1);
        foreach (var tapped in game.State.Battlefield.Where(x => x.Tapped).ToList())
            game.Emit(new Untapped(tapped.Id));
        Next(game, P0);
    }

    [Theory]
    [InlineData("vanishing")]
    [InlineData("bounced")]
    public void Deadwood_Treefolk_returns_another_creature_card_as_it_comes_and_as_it_goes(string how)
    {
        var game = Played("Deadwood Treefolk", "{5}{G}", "grave Mine 2/2, grave Old 1/1, grave Shock, their grave Foe 2/2", "Mine hand, Old grave, Deadwood time=3", "Mine of Mine|Old");
        if (how == "bounced")
        {
            Tell(game, "Old of Old");
            Goes(game, "Deadwood", Zone.Hand);
            Shows(game, "Old hand, Shock grave, Foe grave");
            return;
        }
        foreach (var left in new[] { 2, 1 })
        {
            Next(game, P1);
            Next(game, P0, Step.Upkeep);
            Shows(game, $"Deadwood field, Deadwood time={left}, Old grave");
        }
        Next(game, P1);
        Tell(game, "Old of Old");
        Next(game, P0, Step.Upkeep);
        Shows(game, "Deadwood grave, Old hand, Shock grave, Foe grave");
    }

    [Theory]
    [InlineData(null, "Swamp field, Swamp tapped, Island field, Island tapped, Shock grave, Mountain grave, library 40")]
    [InlineData("mill", "Swamp library, Island library, Shock library, library 43")]
    public void World_Shaper_mills_and_its_death_returns_all_my_lands(string no, string after)
    {
        var game = Ready("World Shaper", "{3}{G}", "top Swamp, top Shock, top Island, their grave Mountain", no: no);
        Fights(game, "World");
        Shows(game, "their life 17, library " + (no is null ? 40 : 43));
        Kill(game, "World");
        Shows(game, after);
    }

    [Fact]
    public void Demigod_of_Revenge_brings_its_namesakes_back_even_if_it_is_countered()
    {
        var game = Ready("Demigod of Revenge", "{B}{R}{B}{R}{R}", "grave Demigod of Revenge, grave Mine 2/2, their grave Demigod of Revenge");
        Assert.Equal((2, 0), (On(game, "Demigod of Revenge"), On(game, "Demigod of Revenge", P1)));
        Shows(game, "Mine grave");
        Assert.True(Has(game, Id(game, "Demigod"), "Flying") && Has(game, Id(game, "Demigod"), "Haste"));
        Assert.Single(game.State.Player(P1).Graveyard);
        var other = Ready("Mind Stone", "{2}", "grave Demigod of Revenge");
        var spell = Buy(other, "Demigod of Revenge", "{B}{R}{B}{R}{R}", settle: false);
        other.CheckStateAndTriggers();
        Theirs(other, "Counterspell", "{U}{U}", "Demigod of Revenge", settle: false);
        ResolveTop(other);
        Assert.Equal(Zone.Graveyard, In(other, spell));
        Settle(other);
        Assert.Equal(2, On(other, "Demigod of Revenge"));
    }

    [Theory]
    [InlineData("grave Mine 2/2, grave Zed 2/2 Zombie, their grave Foe 2/2 Zombie", "Zed hand, Mine grave, Foe grave, hand 1")]
    [InlineData("grave Mine 2/2, grave Zed 2/2 Zombie, grave Zob 2/2 Zombie", "Mine grave, hand 1")]
    [InlineData("grave Mine 2/2", "Mine grave, hand 0")]
    public void Ghoulraiser_returns_a_zombie_card_at_random(string board, string after) =>
        Assert.True(NothingAsked(Played("Ghoulraiser", "{1}{B}{B}", board, after)));

    [Theory]
    [InlineData("grave Mine 3/3, grave Shock, their grave Foe 2/2", "Mine of Mine", "Mine field, Mine tapped, their life 15, Foe grave")]
    [InlineData("grave Shock, their grave Foe 2/2", "", "their life 18")]
    public void Yore_Tiller_Nephilim_brings_a_creature_back_attacking(string board, string aims, string after) =>
        Fought("Yore-Tiller Nephilim", "{W}{U}{B}{R}", board, "Yore-Tiller", "", after, aims);

    [Fact]
    public void Undergrowth_Recon_returns_a_land_tapped_in_my_upkeep()
    {
        var game = Begun(Step.Upkeep, "Undergrowth Recon", "{1}{G}{G}", "grave Swamp, grave Island, grave Mine 2/2, their grave Plains", "Swamp field, Swamp tapped, Swamp mine, Mine grave", "Swamp of Island|Swamp");
        Next(game, P1, Step.Upkeep);
        Shows(game, "Island grave");
    }

    [Theory]
    [InlineData("Mine of Golgari Thug|Mine", "Mine top, Golgari grave")]
    [InlineData("Golgari Thug", "Mine grave, Golgari top")]
    public void Golgari_Thug_puts_a_creature_card_on_top_as_it_dies(string aims, string after)
    {
        var game = Ready("Golgari Thug", "{1}{B}", "grave Mine 2/2, grave Shock, their grave Foe 2/2");
        Tell(game, aims);
        Kill(game, "Golgari Thug");
        Shows(game, after);
    }

    [Theory]
    [InlineData(null, "Golgari Thug hand, hand 2, library 35, grave 5")]
    [InlineData("", "Golgari Thug grave, hand 2, library 38, grave 2")]
    public void Golgari_Thug_is_dredged_for_four(string no, string after)
    {
        var game = Open(no: no);
        Lay(game, "grave Golgari Thug");
        Buy(game, "Divination", "{2}{U}");
        Shows(game, after);
    }

    [Fact]
    public void Layla_Hassan_recovers_historic_cards_as_she_enters_and_as_assassins_hit()
    {
        var game = Ready("Layla Hassan", "{3}{W}", "grave Sol Ring, grave Mind Stone, grave History of Benalia, grave Tetsuko Umezawa; Fugitive, grave Mine 2/2, grave Honor of the Pure",
            "Mind Stone of History of Benalia|Mind Stone|Sol Ring|Tetsuko Umezawa", "Ann 1/1 Assassin, Bob 1/1 Assassin, Cub 2/2");
        Shows(game, "Mind Stone hand, Layla +FirstStrike");
        Tell(game, "History of Benalia");
        Fights(game, "Ann|Bob");
        Shows(game, "History hand, hand 2, their life 18");
        Tell(game);
        Fights(game, "Cub");
        Shows(game, "hand 2, their life 16");
        game.Emit(new Untapped(Id(game, "Layla")));
        Tell(game, "Tetsuko Umezawa");
        Fights(game, "Layla");
        Shows(game, "Tetsuko hand, Sol Ring grave, Mine grave, Honor grave, hand 3");
    }

    [Fact]
    public void Exhumer_Thrull_recovers_a_creature_and_again_when_the_one_it_haunts_dies()
    {
        var game = Ready("Exhumer Thrull", "{5}{B}", "grave Mine 2/2, grave Old 1/1, grave Shock", "Mine of Mine|Old", "Pal 2/2, their Foe 2/2");
        Shows(game, "Mine hand, Old grave");
        Tell(game, "Pal of Foe|Pal");
        Kill(game, "Exhumer");
        Shows(game, "Exhumer exile, Old grave");
        Kill(game, "Foe");
        Shows(game, "Old grave");
        Tell(game, "Pal of Old|Pal");
        Kill(game, "Pal");
        Shows(game, "Pal hand, Old grave, Shock grave");
    }

    [Fact]
    public void Evolution_Witness_recovers_a_permanent_card_as_it_gets_counters()
    {
        var game = Ready("Evolution Witness", "{2}{G}", "grave Swamp, grave Mine 2/2, grave Sol Ring, grave Shock");
        Tell(game, "Swamp of Mine|Sol Ring|Swamp");
        Pay(game, Id(game, "Evolution"), "{1}{G}", "adapt");
        Shows(game, "Evolution 4/3, Evolution x2, Swamp hand, hand 1");
        Tell(game);
        Pay(game, Id(game, "Evolution"), "{1}{G}", "adapt");
        Shows(game, "Evolution x2, hand 1");
        Count(game, Id(game, "Evolution"), "-1/-1", 1);
        Shows(game, "hand 1");
        Tell(game, "Mine of Mine|Sol Ring");
        Count(game, Id(game, "Evolution"), "+1/+1", 1);
        Shows(game, "Mine hand, hand 2");
    }

    [Theory]
    [InlineData(null, "their life 11, Wall damage=0, Third damage=0, Guard damage=4, Serra grave")]
    [InlineData("", "their life 18, Wall damage=3, Third damage=4, Guard damage=4, Serra grave")]
    public void Ruxa_lets_creatures_without_abilities_hit_past_their_blockers(string no, string after)
    {
        var game = Ready("Ruxa, Patient Professor", "{2}{G}{G}", "Pal 2/2, grave Mine 2/2, grave Serra Angel, grave Swamp", "Mine of Mine", "Big 3/3, with Reach Ape 2/2, their Wall 0/9, their Guard 0/9, their Third 0/9");
        Shows(game, "Mine hand, Pal 3/3, Big 4/4, Ape 2/2, Ruxa 4/4, Wall 0/9");
        Lay(game, "grave Cub 1/1");
        Tell(game, "Cub of Cub", no: no);
        Fights(game, "Pal|Big|Ruxa|Ape", "Wall>Pal Third>Big Guard>Ruxa");
        Assert.Equal(Zone.Hand, In(game, Id(game, "Cub")));
        Shows(game, after);
    }

    [Fact]
    public void Elder_Owyn_Lyons_guards_artifacts_and_recovers_them()
    {
        var game = Ready("Elder Owyn Lyons", "{2}{W}{U}", "Rock is Artifact, their Foe 2/2, grave Sol Ring, grave Mind Stone, grave Mine 2/2", "Sol Ring of Mind Stone|Sol Ring");
        Shows(game, "Sol Ring hand, Mind Stone grave");
        Theirs(game, "Shatter", "{1}{R}", "Rock");
        Shows(game, "Rock field");
        Theirs(game, "Shatter", "{2}{R}", "Rock");
        Shows(game, "Rock grave");
        Tell(game, "Mind Stone of Mind Stone|Rock");
        Tell(game, who: P1);
        Kill(game, "Elder Owyn");
        Shows(game, "Mind Stone hand, Rock grave, Mine grave, Elder grave");
    }

    [Fact]
    public void Loran_recovers_artifacts_as_legendary_creatures_enter()
    {
        var game = Ready("Loran, Disciple of History", "{3}{W}", "grave Sol Ring, grave Mind Stone, grave Bonesplitter, grave Mine 2/2", "Sol Ring of Bonesplitter|Mind Stone|Sol Ring");
        Shows(game, "Sol Ring hand");
        Buy(game, "Llanowar Elves", "{G}");
        Lay(game, "their Elder Owyn Lyons, Honden of Seeing Winds");
        Shows(game, "hand 1");
        Tell(game, "Bonesplitter");
        Buy(game, "Kari Zev, Skyship Raider", "{1}{R}");
        Shows(game, "Bonesplitter hand, Mind Stone grave, Mine grave, hand 2");
    }

    [Theory]
    [InlineData("Boneyard Lurker", "{2}{B}{G}", "{2}{G}{G}", "Swamp", "Mine|Sol Ring|Swamp", "4/4")]
    [InlineData("Boneyard Lurker", "{2}{B}{G}", "{2}{B}{G}", "Mine", "Mine|Sol Ring|Swamp", "4/4")]
    [InlineData("Lore Drakkis", "{1}{U}{R}", "{U}{R}", "Shock", "Divination|Shock", "2/3")]
    public void Boneyard_Lurker_and_Lore_Drakkis_recover_a_card_as_they_mutate(string card, string mana, string mutate, string back, string offered, string size)
    {
        var game = Ready(card, mana, "grave Swamp, grave Mine 2/2, grave Sol Ring, grave Shock, grave Divination, their grave Island", later: "Pal 1/1, Guy 1/1 Human");
        Shows(game, $"{card} {size}, hand 0");
        Kill(game, card);
        game.MoveToZone(Id(game, card), Zone.Exile);
        Tell(game, $"Pal of Pal;{back} of {offered}");
        Spend(game, Put(game, card, P0, Zone.Hand), mutate, other: true);
        Assert.Equal(size, PT(game, game.State.Battlefield.Single(x => x.Card.Name == card).Id));
        Shows(game, $"{back} hand, hand 1, Island grave");
        Assert.Equal((0, 1), (On(game, "Pal"), On(game, "Guy")));
    }

    [Fact]
    public void Angel_of_Flight_Alabaster_recovers_a_spirit_in_my_upkeep()
    {
        var game = Begun(Step.Upkeep, "Angel of Flight Alabaster", "{4}{W}", "grave Ghost 1/1 Spirit, grave Spook 1/1 Spirit, grave Mine 2/2, their grave Foe 1/1 Spirit", "Ghost hand, Angel +Flying, hand 1", "Ghost of Ghost|Spook");
        Next(game, P1, Step.Upkeep);
        Shows(game, "hand 1, Spook grave, Mine grave");
    }

    [Theory]
    [InlineData("grave Swamp, grave Island, grave Mine 2/2, their grave Plains", "Swamp of Island|Swamp", "Swamp field, Swamp untapped, Swamp mine, Island grave, their life 17")]
    [InlineData("grave Mine 2/2, their grave Plains", "", "their life 17, Plains grave")]
    public void Erinis_returns_a_land_as_she_attacks(string board, string aims, string after) =>
        Fought("Erinis, Gloom Stalker", "{2}{G}", board, "Erinis", "", after + ", Erinis +Deathtouch", aims);

    [Fact]
    public void Archpriest_of_Shadows_lends_its_touch_and_its_prayer_for_a_turn()
    {
        var game = Ready("Archpriest of Shadows", "{3}{B}{B}", "Pal 2/2, grave Mine 2/2, grave Old 1/1, grave Swamp, their grave Foe 2/2", "Pal of Archpriest of Shadows|Pal");
        Shows(game, "Pal 3/3, Pal +Deathtouch, Archpriest 4/4");
        Tell(game, "Mine of Mine|Old");
        Fights(game, "Pal");
        Shows(game, "Mine field, Mine untapped, their life 17, Old grave");
        MyNext(game);
        Shows(game, "Pal -Deathtouch, Pal 3/3");
        Fights(game, "Pal");
        Shows(game, "Old grave, their life 14");
        Tell(game, "Old of Old");
        Fights(game, "Archpriest");
        Shows(game, "Old field, their life 10, Foe grave");
    }

    [Fact]
    public void Archpriest_of_Shadows_may_keep_the_counter()
    {
        var game = Ready("Archpriest of Shadows", "{3}{B}{B}", "", "Archpriest of Shadows");
        Shows(game, "Archpriest 5/5, Archpriest +Deathtouch");
    }

    [Fact]
    public void Sheoldred_returns_mine_and_has_them_sacrifice_theirs()
    {
        var game = Begun(Step.Upkeep, "Sheoldred, Whispering One", "{5}{B}{B}", "grave Mine 2/2, grave Old 1/1, grave Swamp, their Foe 2/2, their Other 3/3, their Swamp, their grave Dead 2/2", "Mine field, Mine mine, Old grave, Foe field, Other field", "Mine of Mine|Old");
        Assert.Equal("", Blocking(game, "Sheoldred", "Foe>Sheoldred"));
        game.Emit(new CombatEnded());
        Tell(game);
        Tell(game, "Other of Foe|Other", who: P1);
        Next(game, P1, Step.Upkeep);
        Shows(game, "Foe field, Other grave, Mine field, Old grave, Sheoldred field");
    }

    [Theory]
    [InlineData("grave Bonesplitter, grave Sol Ring, their grave Konda's Banner", "Bonesplitter of Bonesplitter", "Bonesplitter on:Magnetic, Magnetic 6/4")]
    [InlineData("grave Konda's Banner", "Konda's Banner of Konda's Banner", "Konda's Banner field, Konda's Banner on:nothing, Magnetic 4/4")]
    [InlineData("grave Sol Ring", "", "Sol Ring grave, Magnetic 4/4")]
    public void Magnetic_Snuffler_fetches_an_equipment_and_grows_by_sacrificed_artifacts(string board, string aims, string after)
    {
        var game = Played("Magnetic Snuffler", "{5}", board, after, aims);
        Lay(game, "Mind Stone, Wayfarer's Bauble");
        Use(game, Id(game, "Mind Stone"), "draw");
        Shows(game, "Mind Stone grave, Magnetic x1");
        Kill(game, "Wayfarer's Bauble");
        Shows(game, "Magnetic x1");
    }

    [Fact]
    public void Imperial_Recovery_Unit_recovers_a_cheap_creature_or_vehicle()
    {
        var game = Ready("Imperial Recovery Unit", "{2}{W}", "Pal 2/2, grave Mine 2/2, grave Big 3/3 {2}{G}, grave Smuggler's Copter, grave Aethersphere Harvester, grave Sol Ring");
        Assert.Equal("White Artifact Vehicle", Looks(game, Id(game, "Imperial")));
        Pay(game, Id(game, "Imperial"), "", "crew");
        Shows(game, "Pal tapped, Imperial 3/4");
        Tell(game, "Smuggler's Copter of Mine|Smuggler's Copter");
        Fights(game, "Imperial");
        Shows(game, "Smuggler's Copter hand, Mine grave, their life 17");
    }

    [Fact]
    public void Hero_of_the_Dunes_returns_something_cheap_and_strengthens_the_cheap()
    {
        var game = Played("Hero of the Dunes", "{3}{W}{B}", "Pal 2/2, Big 5/5 {4}{G}, Rock is Artifact, grave Mine 3/3 {2}{G}, grave Huge 4/4 {3}{G}, grave Sol Ring, grave Swamp, grave Honor of the Pure, their Foe 2/2, their grave Dead 1/1",
            "Mine 4/3, Mine mine, Pal 3/2, Big 5/5, Hero 3/2, Foe 2/2, Sol Ring grave", "Mine of Mine|Sol Ring");
        Kill(game, "Hero");
        Shows(game, "Mine 3/3, Pal 2/2");
    }

    [Theory]
    [InlineData("{2}{W}{B}", "Mine of Mine|Ornithopter|Sol Ring", "Mine field, Big grave, Swamp grave")]
    [InlineData("{3}{W}{B}", "Big of Big|Mine|Ornithopter|Sol Ring", "Big field, Mine grave, Swamp grave")]
    [InlineData("{W}{B}", "Ornithopter of Ornithopter", "Ornithopter field, Mine grave")]
    public void Dune_Drifter_returns_something_worth_x(string mana, string aims, string after)
    {
        var game = Played("Dune Drifter", mana, "grave Mine 2/2, grave Big 3/3 {2}{G}, grave Sol Ring, grave Ornithopter, grave Swamp, their grave Foe 1/1", after, aims);
        Lay(game, "Pal 2/2");
        Tell(game, "Pal");
        Pay(game, Id(game, "Dune"), "", "crew");
        Shows(game, "Dune 3/3, Pal tapped");
    }

    [Fact]
    public void Dune_Drifter_put_down_uncast_has_x_0()
    {
        var game = Open("Ornithopter of Ornithopter");
        Lay(game, "grave Mine 2/2, grave Ornithopter, Dune Drifter");
        Shows(game, "Ornithopter field, Mine grave");
    }

    [Fact]
    public void Hunting_Drake_puts_a_red_or_green_creature_on_its_owners_library()
    {
        var game = Ready("Hunting Drake", "{4}{U}", "Pal 2/2 white, their Foe 3/3 red, their Gob 2/2 green, their Ink 2/2 black", "Foe of Foe|Gob");
        Shows(game, "Foe top, Foe theirs, Gob field, Hunting +Flying, their library 41");
        Played("Hunting Drake", "{4}{U}", "their Ink 2/2 black, Mine 2/2", "Mine top, library 41", "Mine of Mine");
    }

    [Fact]
    public void Fire_Nation_Salvagers_loot_the_graveyard_of_whom_a_countered_creature_hits()
    {
        var game = Ready("Fire Nation Salvagers", "{3}{B}{B}", "Pal 2/2, Two 1/1, Smuggler's Copter, their Foe 1/1, their grave Dead 3/3, their grave Aethersphere Harvester, their grave Sol Ring, grave Mine 2/2", "Pal of Fire Nation Salvagers|Pal|Smuggler's Copter|Two");
        Shows(game, "Pal x1, Fire +Menace");
        Fights(game, "Two");
        Shows(game, "Dead grave, their life 19");
        Count(game, Id(game, "Fire"), "+1/+1", 1);
        Tell(game, "Dead of Aethersphere Harvester|Dead");
        Fights(game, "Pal|Fire");
        Shows(game, "Dead field, Dead mine, Aethersphere grave, Mine grave, their life 12");
    }

    [Theory]
    [InlineData("Pal;Shock of Divination|Shock", null, "Pal grave, Shock hand, Divination grave, hand 1")]
    [InlineData("Repository Skaab;Shock", null, "Repository grave, Shock hand, Pal field")]
    [InlineData("", "", "Pal field, Repository field, Shock grave, hand 0")]
    public void Repository_Skaab_recovers_a_spell_for_a_creature(string aims, string no, string after) =>
        Played("Repository Skaab", "{3}{U}", "Pal 1/1, grave Shock, grave Divination, grave Mine 2/2, their grave Opt", after, aims, no);

    [Fact]
    public void Kirri_strengthens_plants_and_recovers_one_after_combat()
    {
        var game = Ready("Kirri, Talented Sprout", "{1}{R}{G}{W}", "Ivy 1/1 Plant, Oak 1/1 Plant-Treefolk, Elm 1/1 Treefolk, Pal 1/1, their Foe 1/1 Plant, grave Sprout 1/1 Plant, grave Tree 1/1 Treefolk, grave Swamp, grave Mine 2/2, grave Shock");
        Shows(game, "Ivy 3/1, Oak 3/1, Elm 3/1, Pal 1/1, Foe 1/1, Kirri 0/3");
        Begin(game, Step.Main1);
        Shows(game, "hand 0");
        Tell(game, "Swamp of Sprout|Swamp|Tree");
        Begin(game, Step.Main2);
        Shows(game, "Swamp hand, hand 1");
        Next(game, P1, Step.Main2);
        Shows(game, "hand 1, Tree grave, Sprout grave");
    }

    [Theory]
    [InlineData("their Foe 1/1", "", "Honden of Seeing Winds", "Honden field, Honden mine, Sol Ring grave, their life 18, Harnessed untapped")]
    [InlineData("their Foe 1/1", "Foe>Harnessed", "", "Honden grave, Sol Ring grave, Foe grave, their life 20")]
    public void Harnessed_Snubhorn_returns_an_artifact_or_enchantment_as_it_hits(string board, string blocks, string aims, string after) =>
        Fought("Harnessed Snubhorn", "{3}{W}", board + ", grave Honden of Seeing Winds, grave Sol Ring, grave Mine 2/2, their grave Mind Stone", "Harnessed", blocks, after, aims);

    [Fact]
    public void Rescue_Skiff_rescues_a_creature_or_enchantment_and_flies_at_ten()
    {
        var game = Ready("Rescue Skiff", "{5}{W}", "their Foe 2/2, their Other 2/2, grave Mine 2/2, grave Pacifism, grave Sol Ring, their grave Dead 1/1", "Pacifism of Mine|Pacifism;Foe of Foe|Other", "Titan 10/10, Nine 9/9");
        Shows(game, "Pacifism field, Pacifism on:Foe, Mine grave");
        Tell(game, "Nine");
        Pay(game, Id(game, "Rescue"), "", "station");
        Shows(game, "Nine tapped, Rescue charge=9");
        Assert.Equal("White Artifact Spacecraft", Looks(game, Id(game, "Rescue")));
        Pay(game, Id(game, "Rescue"), "", "station");
        Shows(game, "Titan tapped, Rescue charge=19, Rescue +Flying");
        Assert.Equal("5/6 White Artifact Creature Spacecraft", Looks(game, Id(game, "Rescue")));
        Played("Rescue Skiff", "{5}{W}", "grave Mine 2/2, grave Pacifism", "Mine field, Pacifism grave", "Mine of Mine|Pacifism");
    }

    [Fact]
    public void Helvault_keeps_creatures_until_it_is_broken()
    {
        var game = Ready("Helvault", "{3}", "Mine 2/2, Loan 3/3, their Foe 2/2, their Rock is Artifact, exiled Lost 1/1");
        var it = Id(game, "Helvault");
        var loan = Put(game, Creature("Lent", 3, 3), P1);
        game.Emit(new ControlChanged(loan, P0));
        Tell(game, "Mine of Lent|Loan|Mine");
        Pay(game, it, "{1}{T}", "creature you control");
        Shows(game, "Mine exile");
        game.Emit(new Untapped(it));
        Tell(game, "Lent of Lent|Loan");
        Pay(game, it, "{1}{T}", "creature you control");
        game.Emit(new Untapped(it));
        Tell(game, "Foe of Foe");
        Pay(game, it, "{7}{T}", "creature you don't control");
        Shows(game, "Mine exile, Lent exile, Foe exile, Loan field");
        Kill(game, "Helvault");
        Shows(game, "Mine field, Mine mine, Lent field, Lent theirs, Foe field, Foe theirs, Lost exile, Helvault grave");
    }

    [Fact]
    public void Helvault_that_goes_elsewhere_returns_nothing()
    {
        var game = Ready("Helvault", "{3}", "Mine 2/2");
        Pay(game, Id(game, "Helvault"), "{1}{T}", "creature you control");
        Goes(game, "Helvault", Zone.Hand);
        Shows(game, "Mine exile, Helvault hand");
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Hand)]
    public void Realm_Razer_takes_all_lands_while_it_is_there(Zone to)
    {
        var game = Ready("Realm Razer", "{3}{R}{G}{W}", "Forest, Swamp, their Plains, their Island, Sol Ring, exiled Mountain");
        Shows(game, "Forest exile, Swamp exile, Plains exile, Island exile, Sol Ring field");
        Goes(game, "Realm Razer", to);
        Shows(game, "Forest field, Forest tapped, Swamp field, Plains field, Plains theirs, Plains tapped, Island field, Mountain exile");
    }

    [Fact]
    public void Realm_Razer_gone_before_it_razes_takes_the_lands_forever()
    {
        var game = Open();
        Lay(game, "Swamp, their Island");
        var it = Buy(game, "Realm Razer", "{3}{R}{G}{W}", settle: false);
        ResolveTop(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Shows(game, "Swamp exile, Island exile, Realm Razer grave");
    }

    [Theory]
    [InlineData("Abe of Abe|Ben|Cal;Ben of Ben", "Abe exile, Ben exile, Cal grave", "Abe grave, Ben grave")]
    [InlineData("Cal", "Cal exile, Abe grave, Ben grave", "Cal grave")]
    [InlineData("-", "Cal grave, Abe grave, Ben grave", "Cal grave, Abe grave")]
    public void Gravegouger_keeps_two_cards_of_one_graveyard(string aims, string taken, string back)
    {
        var game = Ready("Gravegouger", "{2}{B}", "their grave Abe 1/1, their grave Ben 1/1, grave Cal 1/1", aims);
        Shows(game, taken);
        Goes(game, "Gravegouger", Zone.Hand);
        Shows(game, back);
        Assert.Equal((1, 2), (game.State.Player(P0).Graveyard.Count, game.State.Player(P1).Graveyard.Count));
    }


    [Fact]
    public void Twilight_Shepherd_recovers_what_died_this_turn_and_persists()
    {
        var game = Open();
        Lay(game, "Early 2/2");
        Kill(game, "Early");
        Next(game, P1);
        Next(game, P0);
        Lay(game, "Mine 2/2, Rock is Artifact, Swamp, grave Old 1/1, their Foe 2/2, hand Thrown 1/1");
        foreach (var name in new[] { "Mine", "Rock", "Swamp", "Foe", "Thrown" })
            Kill(game, name);
        Buy(game, "Twilight Shepherd", "{3}{W}{W}{W}");
        Shows(game, "Mine hand, Rock hand, Swamp hand, Old grave, Early grave, Thrown grave, Foe grave, Twilight 5/5, Twilight +Flying, Twilight +Vigilance");
        Lay(game, "Late 2/2");
        Kill(game, "Late");
        Kill(game, "Twilight");
        Shows(game, "Twilight 4/4, Late hand, Old grave");
        Kill(game, "Twilight");
        Shows(game, "Twilight grave");
    }

    [Fact]
    public void Landscaper_Colos_buries_a_card_of_theirs_and_cycles_for_a_land()
    {
        var game = Ready("Landscaper Colos", "{5}{W}", "their grave Abe 1/1, their grave Shock, grave Mine 1/1", "Abe of Abe|Shock");
        Shows(game, "Abe bottom, Abe theirs, Shock grave, their library 41");
        Lay(game, "hand Landscaper Colos, library Island, library Command Tower");
        var held = game.P0().Hand.Single();
        Tell(game, "Island");
        Pay(game, held, "{1}{W}");
        Shows(game, "Island hand, Command library, hand 1");
        Assert.Equal(Zone.Graveyard, In(game, held));
    }

    [Theory]
    [InlineData("Foe of Foe|Mine", "Foe bottom, Foe theirs, Mine grave, Hoarding grave")]
    [InlineData("Mine of Foe|Mine", "Mine bottom, Foe grave, Hoarding grave")]
    [InlineData("-", "Foe grave, Mine grave, Hoarding grave")]
    public void Hoarding_Recluse_buries_one_other_card_as_it_dies(string aims, string after)
    {
        var game = Ready("Hoarding Recluse", "{3}{G}", "their grave Foe 1/1, grave Mine 1/1", "");
        Shows(game, "Hoarding +Reach, Hoarding +Deathtouch");
        Tell(game, aims);
        Kill(game, "Hoarding");
        Shows(game, after);
    }

    [Theory]
    [InlineData("Foe of Foe|Mine", "Foe bottom, Mine grave, their library 41")]
    [InlineData("Mine of Foe|Mine", "Mine bottom, Foe grave, library 41")]
    public void Vessel_of_Endless_Rest_buries_a_card_and_taps_for_any_color(string aims, string after)
    {
        var game = Ready("Vessel of Endless Rest", "{3}", "their grave Foe 1/1, grave Mine 1/1", aims);
        Shows(game, after);
        Assert.Equal("BGRUW", TapsFor(game, Id(game, "Vessel")));
    }

    [Fact]
    public void Timeless_Witness_recovers_any_card_and_again_as_it_is_eternalized()
    {
        var game = Ready("Timeless Witness", "{2}{G}{G}", "grave Shock, grave Swamp, their grave Opt", "Shock of Shock|Swamp");
        Shows(game, "Shock hand, Swamp grave");
        Kill(game, "Timeless");
        var it = Id(game, "Timeless");
        OnlyAsASorcery(game, it, "{5}{G}{G}");
        Tell(game, "Swamp of Swamp");
        Pay(game, it, "{5}{G}{G}");
        Shows(game, "Swamp hand, Opt grave, hand 2");
        Assert.Equal(("1 x 4/4 Black Creature Human Shaman Zombie", Zone.Exile), (Made(game), In(game, it)));
    }

    /// <summary>Casts a card of mine face down for {3}.</summary>
    static ObjectId Hidden_(Game game, string name)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Spend(game, card, "{3}", other: true);
        Assert.Equal("2/2 Colorless Creature", Looks(game, card));
        return card;
    }

    static bool MayTurn(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
    }

    static void Turns(Game game, ObjectId card, string mana)
    {
        Assert.True(MayTurn(game, card, mana), "can't be turned up for " + mana);
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == card), P0);
        Settle(game);
    }

    /// <summary>What the opponent's attack with these looks like once declared.</summary>
    static string TheyAttack(Game game, string with)
    {
        game.Emit(new SummoningSicknessCleared(P1));
        Until(game, Step.DeclareAttackers, with);
        return Attacking(game);
    }

    [Fact]
    public void Ares_must_attack_and_sends_attackers_that_die_home()
    {
        var game = Ready("Ares, God of War", "{1}{B}{R}", "Pal 2/2, Stay 2/2, their Wall 0/5, their Foe 5/5, their Lent 1/1");
        Until(game, Step.DeclareAttackers, "");
        Assert.Equal("Ares, God of War", Attacking(game));
        game.Emit(new CombatEnded());
        MyNext(game);
        Gives(game, "Lent", P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Until(game, Step.DeclareAttackers, "Ares|Pal|Lent");
        foreach (var name in new[] { "Pal", "Stay", "Lent", "Wall" })
            Kill(game, name);
        Shows(game, "Pal hand, Stay grave, Lent hand, hand 1, their hand 1, Wall grave");
        Kill(game, "Ares");
        Shows(game, "Ares hand, hand 2");
    }

    [Fact]
    public void Yomiji_sends_legendary_permanents_home_and_not_itself()
    {
        var game = Ready("Yomiji, Who Bars the Way", "{5}{W}{W}", "Honden of Seeing Winds, Mine 2/2, their Elder Owyn Lyons, their Tetsuko Umezawa; Fugitive, Ares; God of War");
        foreach (var name in new[] { "Honden", "Mine", "Tetsuko" })
            Kill(game, name);
        Shows(game, "Honden hand, Mine grave, Tetsuko hand, their hand 1, hand 1");
        Goes(game, "Ares", Zone.Exile);
        Shows(game, "Ares exile");
        Buy(game, "Day of Judgment", "{2}{W}{W}");
        Shows(game, "Yomiji grave, Elder hand, hand 1, their hand 2");
    }

    [Theory]
    [InlineData("Rock is Artifact", "5/5 Colorless Artifact Creature", "hand 1, their hand 0")]
    [InlineData("their Rock is Artifact", "5/5 Colorless Artifact Creature", "hand 0, their hand 1")]
    [InlineData("Rock is Artifact-Enchantment", "5/5 Colorless Artifact Creature Enchantment", "hand 1, their hand 0")]
    public void Tezzerets_Touch_wakes_an_artifact_and_returns_it_as_it_breaks(string board, string looks, string after)
    {
        var game = Ready("Tezzeret's Touch", "{1}{U}{B}", board + ", Mine 2/2", "");
        Shows(game, "Tezzeret's on:Rock");
        Assert.Equal(looks, Looks(game, Id(game, "Rock")));
        Kill(game, "Rock");
        Shows(game, "Rock hand, Tezzeret's grave, " + after);
    }

    [Fact]
    public void Mortuary_puts_my_dead_creatures_on_top()
    {
        var game = Ready("Mortuary", "{3}{B}", "Mine 2/2, Rock is Artifact, Lost 1/1, their Foe 2/2, hand Held 1/1");
        Gives(game, "Lost", P1);
        foreach (var name in new[] { "Rock", "Foe", "Held" })
            Kill(game, name);
        Shows(game, "Rock grave, Foe grave, Held grave, library 40");
        Kill(game, "Mine");
        Shows(game, "Mine top, library 41");
        Kill(game, "Lost");
        Shows(game, "Lost top, library 42, their library 40");
    }

    [Fact]
    public void Graceful_Reprieve_returns_the_creature_once_to_its_owner()
    {
        var game = Ready("Graceful Reprieve", "{1}{W}", "their Foe 2/2, their Other 2/2", "Foe");
        Shows(game, "Foe field");
        Kill(game, "Other");
        Kill(game, "Foe");
        Shows(game, "Foe field, Foe theirs, Other grave");
        Kill(game, "Foe");
        Shows(game, "Foe grave");
    }

    [Theory]
    [InlineData("Mine 2/2", true, "Mine grave")]
    [InlineData("token Mine 2/2", false, "tokens 0")]
    public void Graceful_Reprieve_ends_with_the_turn_and_saves_no_token(string board, bool later, string after)
    {
        var game = Ready("Graceful Reprieve", "{1}{W}", board, "Mine");
        if (later)
            Next(game, P1);
        Kill(game, "Mine");
        Shows(game, after);
    }

    [Fact]
    public void Abduction_takes_an_untapped_creature_until_it_dies()
    {
        var game = Ready("Abduction", "{2}{U}{U}", "their tapped Foe 3/3, Mine 2/2", "Foe of Foe|Mine");
        Shows(game, "Foe mine, Foe untapped, Abduction on:Foe");
        Kill(game, "Foe");
        Shows(game, "Foe field, Foe theirs, Abduction grave");
    }

    [Theory]
    [InlineData("Mine", Zone.Graveyard, "Mine field, Mine mine")]
    [InlineData("Mine", Zone.Exile, "Mine field, Mine mine")]
    [InlineData("Mine", Zone.Hand, "Mine hand")]
    [InlineData("Jace", Zone.Graveyard, "Jace field")]
    [InlineData("Lent", Zone.Exile, "Lent field, Lent mine")]
    public void Kayas_Ghostform_returns_my_creature_or_planeswalker(string what, Zone to, string after)
    {
        var game = Open();
        Lay(game, "Mine 2/2, Jace Beleren, Rock is Artifact, their Lent 2/2, their Foe 2/2");
        Gives(game, "Lent", P0);
        Tell(game, (what == "Jace" ? "Jace Beleren" : what) + " of Jace Beleren|Lent|Mine");
        Buy(game, "Kaya's Ghostform", "{B}");
        Goes(game, what, to);
        Shows(game, after + ", Kaya's grave");
    }

    [Fact]
    public void Kayas_Ghostform_returns_what_died_together_with_it()
    {
        var game = Ready("Kaya's Ghostform", "{B}", "Mine 2/2", "Mine");
        Buy(game, "Merciless Eviction", "{4}{W}{B}");
        Shows(game, "Mine field");
    }

    [Fact]
    public void Athreos_marks_creatures_and_takes_them_as_they_die_or_are_exiled()
    {
        var game = Ready("Athreos, Shroud-Veiled", "{4}{W}{B}", "Mine 2/2, their Foe 2/2, their Other 3/3");
        Assert.Equal("White Black Enchantment", Looks(game, Id(game, "Athreos")));
        Shows(game, "Athreos +Indestructible");
        Tell(game, "Foe of Foe|Mine|Other");
        Begin(game, Step.End);
        Shows(game, "Foe coin=1");
        Tell(game);
        Next(game, P1, Step.End);
        Shows(game, "Foe coin=1, Other coin=0, Mine coin=0");
        Kill(game, "Mine");
        Kill(game, "Foe");
        Shows(game, "Foe field, Foe mine, Foe coin=0, Mine grave");
        Next(game, P0);
        Tell(game, "Other of Foe|Other");
        Begin(game, Step.End);
        Goes(game, "Other", Zone.Exile);
        Shows(game, "Other field, Other mine");
        Lay(game, "Deep 1/1 {B}{B}{W}{W}");
        Assert.Equal("White Black Enchantment", Looks(game, Id(game, "Athreos")));
        Lay(game, "Last 1/1 {W}");
        Assert.Equal("4/7 White Black Creature Enchantment God", Looks(game, Id(game, "Athreos")));
    }

    [Fact]
    public void Soul_Collector_takes_what_it_wounded_this_turn()
    {
        var game = Ready("Soul Collector", "{3}{B}{B}", "their Foe 2/2, their Big 9/9, their Other 2/2");
        Shows(game, "Soul +Flying");
        var it = Id(game, "Soul");
        Hit(game, it, Id(game, "Foe"), 2);
        Kill(game, "Other");
        Shows(game, "Foe field, Foe mine, Other grave");
        Hit(game, it, Id(game, "Big"), 2);
        Next(game, P1);
        Kill(game, "Big");
        Shows(game, "Big grave");
    }

    [Theory]
    [InlineData(true, "Foe field, Foe mine")]
    [InlineData(false, "Foe grave")]
    public void Soul_Collector_is_turned_up_for_its_morph_cost(bool up, string after)
    {
        var game = Open();
        Lay(game, "their Foe 4/4");
        var it = Hidden_(game, "Soul Collector");
        Hit(game, it, Id(game, "Foe"), 2);
        if (up)
        {
            Assert.False(MayTurn(game, it, "{2}{B}{B}"));
            Turns(game, it, "{B}{B}{B}");
            Assert.Equal("3/4 Black Creature Vampire", Looks(game, it));
        }
        Kill(game, "Foe");
        Shows(game, after);
    }

    [Theory]
    [InlineData("their Foe 2/2", "Foe field, Foe mine, Foe 3/3, Foe x1, Unholy grave")]
    [InlineData("their token Foe 2/2", "their tokens 0, tokens 0, Unholy grave")]
    public void Unholy_Indenture_takes_the_dead_creature_with_a_counter(string board, string after)
    {
        var game = Ready("Unholy Indenture", "{2}{B}", board + ", Mine 2/2", "Foe of Foe|Mine");
        Shows(game, "Foe theirs, Foe 2/2");
        Kill(game, "Foe");
        Shows(game, after);
    }

    [Fact]
    public void Fungal_Fortitude_comes_in_their_turn_and_returns_the_creature_tapped()
    {
        var game = Open("Foe of Foe|Mine");
        Lay(game, "their Foe 2/2, Mine 2/2");
        Next(game, P1);
        Buy(game, "Fungal Fortitude", "{1}{B}");
        Shows(game, "Foe 4/2");
        Kill(game, "Foe");
        Shows(game, "Foe field, Foe tapped, Foe theirs, Foe 2/2, Fungal grave");
    }

    [Theory]
    [InlineData("Foe>Elven", "Foe top, Rex field, their life 20, Elven damage=0")]
    [InlineData("Foe>Elven Rex>Elven", "Foe library, Rex library, their library 42, their life 20, Elven damage=0")]
    [InlineData("", "Foe field, Rex field, their life 18")]
    public void Elven_Warhounds_chase_their_blockers_off(string blocks, string after) =>
        Fought("Elven Warhounds", "{3}{G}", "their Foe 5/5, their Rex 5/5", "Elven", blocks, after);

    [Fact]
    public void Cowardice_sends_every_targeted_creature_home()
    {
        var game = Ready("Cowardice", "{3}{U}{U}", "their Foe 5/5, Mine 2/2, Prodigal Sorcerer, their Other 1/1");
        Tell(game, "Foe");
        Buy(game, "Shock", "{R}");
        Shows(game, "Foe hand, their hand 1, Mine field");
        Theirs(game, "Giant Growth", "{G}", "Mine");
        Shows(game, "Mine hand, hand 1");
        Tell(game, "Other");
        Pay(game, Id(game, "Prodigal"), "{T}");
        Shows(game, "Other hand, their hand 2, Prodigal field");
        Tell(game, "P1");
        Buy(game, "Shock", "{R}");
        Shows(game, "their life 18, Prodigal field");
    }

    [Fact]
    public void Dissipation_Field_sends_home_whatever_permanent_hurts_me()
    {
        var game = Ready("Dissipation Field", "{2}{U}{U}", "their Foe 5/5, their Prodigal Sorcerer, Mine 2/2, Mana Crypt");
        Hit(game, Id(game, "Mine"), P1, 2);
        Hit(game, Id(game, "Foe"), Id(game, "Mine"), 1);
        Theirs(game, "Shock", "{R}", "P0");
        Shows(game, "Mine field, Foe field, life 18, their hand 0");
        Next(game, P1);
        game.Emit(new SummoningSicknessCleared(P1));
        Tell(game, "P0", who: P1);
        Pay(game, Id(game, "Prodigal"), "{T}", by: P1);
        Shows(game, "Prodigal hand, life 17, their hand 1");
        Fights(game, "Foe");
        Shows(game, "Foe hand, life 12, their hand 2");
        Hit(game, Id(game, "Mana Crypt"), P0, 3);
        Shows(game, "Mana Crypt hand, life 9, hand 1");
    }

    [Fact]
    public void Storm_Cauldron_sends_lands_home_that_are_tapped_for_mana()
    {
        var game = Ready("Storm Cauldron", "{5}", "Swamp, their Mountain, their tapped Plains, Island, Sol Ring, their Foe 2/2, Icy Manipulator");
        game.Emit(new PoolEmptied(P0));
        var ritual = Put(game, "Dark Ritual", P0, Zone.Hand);
        Spend(game, ritual, "");
        Shows(game, "Swamp hand, Island field, Sol Ring field, Dark grave");
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Tell(game, "P0", who: P1);
        Spend(game, shock, "", P1);
        Shows(game, "Mountain hand, their hand 1, life 18");
        game.Emit(new Tapped(Id(game, "Sol Ring")));
        game.Emit(new Tapped(Id(game, "Island")));
        game.Emit(new Untapped(Id(game, "Plains")));
        Tell(game, "Plains");
        Pay(game, Id(game, "Icy"), "{1}{T}");
        Shows(game, "Plains tapped, Plains field, Island field");
    }

    [Fact]
    public void Storm_Cauldron_lets_each_player_play_two_lands()
    {
        var game = Ready("Storm Cauldron", "{5}", "3 hand Swamp, 3 their hand Island");
        foreach (var player in new[] { P0, P1 })
        {
            if (player == P1)
                Next(game, P1);
            foreach (var may in new[] { true, true, false })
            {
                var land = game.State.Player(player).Hand.First();
                Assert.Equal(may, MayPlay(game, land, "", player));
                if (may)
                    Spend(game, land, "", player);
            }
        }
    }

    /// <summary>My library is just these cards.</summary>
    static void Shelf(Game game, string cards)
    {
        foreach (var card in game.P0().Library.ToList())
            game.MoveToZone(card, Zone.Exile);
        Lay(game, string.Join(", ", cards.Split(", ").Select(x => "library " + x)));
    }

    [Fact]
    public void Random_Encounter_borrows_the_creatures_it_mills_for_a_turn()
    {
        var game = Open();
        Shelf(game, "Abe 2/2, Ben 3/3, Shock, Swamp");
        var before = game.Log.OfType<LibraryShuffled>().Count();
        var it = Buy(game, "Random Encounter", "{4}{R}{R}");
        Assert.Equal(before + 1, game.Log.OfType<LibraryShuffled>().Count());
        Shows(game, "Abe field, Abe +Haste, Ben field, Ben +Haste, Shock grave, Swamp grave");
        Kill(game, "Ben");
        Begin(game, Step.End);
        Shows(game, "Abe hand, Ben grave, hand 1");
        MyNext(game);
        Shelf(game, "Cal 2/2, Opt, Island, Mountain, Divination");
        Assert.False(MayPlay(game, it, "{5}{R}{R}"));
        Spend(game, it, "{6}{R}{R}");
        Shows(game, "Random exile, library 1");
    }

    [Fact]
    public void Quagnoth_comes_back_when_an_opponent_makes_me_discard_it()
    {
        var game = Open();
        Lay(game, "hand Quagnoth, hand Shock, hand Swamp");
        Next(game, P1);
        Tell(game, "Quagnoth|Shock");
        Theirs(game, "Mind Rot", "{2}{B}", "P0");
        Shows(game, "Quagnoth hand, Shock grave, hand 2");
        Next(game, P0);
        Tell(game, "Quagnoth|Swamp");
        Buy(game, "Faithless Looting", "{R}");
        Shows(game, "Quagnoth grave, Swamp grave, hand 2");
    }

    [Fact]
    public void Quagnoth_is_cast_past_answers_and_can_not_be_targeted()
    {
        var game = Open();
        Lay(game, "their hand Counterspell, their hand Shock, Prodigal Sorcerer");
        var it = Buy(game, "Quagnoth", "{5}{G}", settle: false);
        Assert.False(MayPlay(game, Id(game, "Counterspell"), "{U}{U}", P1));
        Settle(game);
        Assert.Equal("4/5", PT(game, it));
        Tell(game, "P0 of P0|P1|Prodigal Sorcerer", who: P1);
        Spend(game, Id(game, "Shock"), "{R}", P1);
        Shows(game, "life 18");
    }

    [Fact]
    public void Changing_Loyalty_is_replicated_and_takes_each_creature_that_dies()
    {
        var game = Open("Foe;Other");
        Lay(game, "their Foe 2/2, their Other 3/3, Mine 2/2");
        Next(game, P1);
        Buy(game, "Changing Loyalty", "{3}{B}");
        Shows(game, "Foe theirs, Other theirs, tokens 1");
        Kill(game, "Foe");
        Shows(game, "Foe field, Foe mine");
        Kill(game, "Other");
        Shows(game, "Other field, Other mine, tokens 0, Changing grave");
        Kill(game, "Mine");
        Shows(game, "Mine grave");
    }

    [Fact]
    public void Skin_Invasion_bursts_from_the_last_creature_there_is()
    {
        var game = Ready("Skin Invasion // Skin Shedder", "{R}", "their Foe 2/2", "Foe");
        Kill(game, "Foe");
        Assert.Equal(1, On(game, "Skin Shedder"));
    }

    [Theory]
    [InlineData("Foe grave", Zone.Graveyard)]
    [InlineData("Foe exile", Zone.Exile)]
    public void Skin_Invasion_drives_a_creature_on_and_bursts_from_it(string after, Zone to)
    {
        var game = Ready("Skin Invasion // Skin Shedder", "{R}", "their Foe 2/2, their Calm 2/2", "Foe of Calm|Foe");
        Next(game, P1);
        Assert.Equal("Foe", TheyAttack(game, ""));
        game.Emit(new CombatEnded());
        Goes(game, "Foe", to);
        Shows(game, after);
        if (to == Zone.Graveyard)
            Assert.Equal(("3/4 Red Creature Horror Insect", 1), (Looks(game, game.State.Battlefield.Single(x => x.Card.Name == "Skin Shedder").Id), On(game, "Skin Shedder")));
        else
            Shows(game, "Skin grave");
    }

    [Fact]
    public void Harvest_Hand_leaves_a_scythe_behind()
    {
        var game = Ready("Harvest Hand // Scrounged Scythe", "{3}", "Bear 2/2, Guy 2/2 Human");
        Assert.Equal("2/2 Colorless Artifact Creature Scarecrow", Looks(game, Id(game, "Harvest")));
        Kill(game, "Harvest");
        var it = game.State.Battlefield.Single(x => x.Card.Name == "Scrounged Scythe").Id;
        Assert.Equal("Colorless Artifact Equipment", Looks(game, it));
        Tell(game, "Bear");
        Pay(game, it, "{2}", "equip");
        Shows(game, "Bear 3/3, Bear -Menace, Guy 2/2");
        Tell(game, "Guy");
        Pay(game, it, "{2}", "equip");
        Shows(game, "Bear 2/2, Guy 3/3, Guy +Menace");
    }

    [Fact]
    public void Harvest_Hand_that_was_borrowed_comes_back_to_whom_it_died_under()
    {
        var game = Ready("Harvest Hand // Scrounged Scythe", "{3}", "");
        Gives(game, "Harvest", P1);
        Kill(game, "Harvest");
        Assert.Equal((0, 1), (On(game, "Scrounged Scythe"), On(game, "Scrounged Scythe", P1)));
    }

    [Fact]
    public void Radiant_Grace_becomes_a_curse_on_the_opponent()
    {
        var game = Ready("Radiant Grace // Radiant Restraints", "{W}", "Mine 2/2, their Foe 2/2", "Mine of Foe|Mine");
        Shows(game, "Mine 3/2, Mine +Vigilance, Foe -Vigilance");
        Tell(game);
        Kill(game, "Mine");
        Assert.Equal((1, P1), (On(game, "Radiant Restraints"), game.State.Battlefield.Single(x => x.Card.Name == "Radiant Restraints").AttachedToPlayer));
        Buy(game, "Llanowar Elves", "{G}");
        Next(game, P1);
        Cast(game, "Mind Stone", P1);
        Cast(game, "Serra Angel", P1);
        Shows(game, "Serra tapped, Llanowar untapped, Mind untapped, Foe untapped");
    }

    [Fact]
    public void Accursed_Witch_is_cheaper_to_kill_and_curses_whoever_did()
    {
        var game = Ready("Accursed Witch // Infectious Curse", "{3}{B}", "Mine 2/2, their hand Lightning Strike, hand Lightning Strike, their Foe 9/9");
        var mine = game.P0().Hand.Single();
        Assert.False(MayPlay(game, mine, "{R}"));
        var theirs = game.State.Player(P1).Hand.Single();
        Tell(game, "Accursed Witch", who: P1);
        Assert.False(MayPlay(game, theirs, "{1}", P1));
        Spend(game, theirs, "{R}", P1);

        var curse = game.State.Battlefield.Single(x => x.Card.Name == "Infectious Curse");
        Assert.Equal((P0, P1), (curse.Controller, curse.AttachedToPlayer));
        Tell(game, "P1");
        Spend(game, mine, "{R}");
        Shows(game, "their life 17, life 20");
        Next(game, P1, Step.Upkeep);
        Shows(game, "their life 16, life 21");
        Next(game, P0, Step.Upkeep);
        Shows(game, "their life 16, life 21");
        Begin(game, Step.Main1);
        Lay(game, "hand Lightning Strike");
        Tell(game, "Foe");
        Spend(game, game.P0().Hand.Single(), "{1}{R}");
        Shows(game, "Foe damage=3");
    }

    [Fact]
    public void Accursed_Witch_lowers_no_spell_aimed_elsewhere()
    {
        var game = Ready("Accursed Witch // Infectious Curse", "{3}{B}", "Mine 2/2, their hand Lightning Strike");
        Tell(game, "Accursed Witch of Accursed Witch", who: P1);
        Spend(game, game.State.Player(P1).Hand.Single(), "{R}", P1);
        Shows(game, "Mine damage=0");
    }

    [Fact]
    public void The_Balrog_leaves_when_their_legend_falls()
    {
        var game = Ready("The Balrog, Flame of Udûn", "{3}{B}{R}", "Kari Zev; Skyship Raider, their Foe 2/2, their Honden of Seeing Winds, their Elder Owyn Lyons");
        Shows(game, "The Balrog 7/7, The Balrog +Trample");
        foreach (var name in new[] { "Kari Zev", "Foe", "Honden" })
            Kill(game, name);
        Shows(game, "The Balrog field");
        Kill(game, "Elder");
        Shows(game, "The Balrog bottom, library 41");
    }

    [Fact]
    public void Jackalope_Herd_runs_home_from_my_spells()
    {
        var game = Ready("Jackalope Herd", "{3}{G}", "");
        Shows(game, "Jackalope field, Jackalope 4/5");
        Theirs(game, "Shock", "{R}", "P0");
        Shows(game, "Jackalope field, life 18");
        Buy(game, "Mind Stone", "{2}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Shows(game, "Jackalope hand");
    }

    [Theory]
    [InlineData("Mirozel", "Mirozel hand, Mirozel damage=0, Mine field")]
    [InlineData("Mine", "Mirozel field, Mine grave")]
    public void Mirozel_flees_from_being_a_target(string aim, string after)
    {
        var game = Ready("Mirozel", "{3}{U}", "Mine 2/2");
        Shows(game, "Mirozel +Flying");
        Theirs(game, "Shock", "{R}", aim);
        Shows(game, after);
    }

    [Theory]
    [InlineData("Foe>Saprazzan", "Saprazzan hand, their life 20, Foe damage=0")]
    [InlineData("", "Saprazzan field, their life 19")]
    public void Saprazzan_Raider_goes_home_when_it_is_blocked(string blocks, string after) =>
        Fought("Saprazzan Raider", "{2}{U}", "their Foe 2/2", "Saprazzan", blocks, after);

    [Theory]
    [InlineData("Zephyr>Foe", "Zephyr hand, life 20")]
    [InlineData("", "Zephyr field, life 15")]
    public void Zephyr_Spirit_goes_home_when_it_blocks(string blocks, string after)
    {
        var game = Ready("Zephyr Spirit", "{5}{U}", "their Foe 5/5");
        Next(game, P1);
        game.Emit(new SummoningSicknessCleared(P1));
        Fights(game, "Foe", blocks);
        Shows(game, after);
    }

    [Theory]
    [InlineData("", "Leyline hand, their life 15")]
    [InlineData("Foe>Leyline", "Leyline hand, Foe grave")]
    [InlineData("Rex>Leyline", "Leyline grave, Rex damage=5")]
    public void Leyline_Phantom_goes_home_after_it_fought_if_it_lives(string blocks, string after) =>
        Fought("Leyline Phantom", "{4}{U}", "their Foe 2/2, their Rex 6/6", "Leyline", blocks, after);

    [Fact]
    public void Leyline_Phantom_stays_after_other_damage()
    {
        var game = Ready("Leyline Phantom", "{4}{U}", "");
        Hit(game, Id(game, "Leyline"), P1, 5, combat: false);
        Shows(game, "Leyline field, their life 15");
    }

    [Theory]
    [InlineData(false, "hand 1")]
    [InlineData(true, "hand 1, their hand 0")]
    public void Endless_Cockroaches_return_to_their_owner(bool lent, string after)
    {
        var game = Ready("Endless Cockroaches", "{1}{B}{B}", "Mine 1/1");
        Kill(game, "Mine");
        if (lent)
            Gives(game, "Endless", P1);
        Kill(game, "Endless");
        Shows(game, "Endless hand, Mine grave, " + after);
    }

    [Theory]
    [InlineData("Rock is Artifact", "Timid field")]
    [InlineData("Mine 1/1", "Timid hand")]
    [InlineData("their Foe 1/1", "Timid hand")]
    public void Timid_Drake_flees_from_another_creature(string enters, string after)
    {
        var game = Ready("Timid Drake", "{2}{U}", "");
        Shows(game, "Timid field, Timid +Flying");
        Lay(game, enters);
        Shows(game, after);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Fleeting_Aven_goes_home_when_anyone_cycles(int who)
    {
        var game = Ready("Fleeting Aven", "{1}{U}{U}", "");
        var player = new PlayerId(who);
        Shows(game, "Fleeting +Flying");
        Kill(game, Short(game, Put(game, Creature("Thrown"), player, Zone.Hand)));
        Shows(game, "Fleeting field");
        Pay(game, Put(game, "Quakefoot Cyclops", player, Zone.Hand), "{1}{R}", by: player);
        Shows(game, "Fleeting hand");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Pangosaur_goes_home_when_anyone_plays_a_land(int who)
    {
        var game = Ready("Pangosaur", "{2}{G}{G}", "");
        Lay(game, "Swamp, their Island");
        Shows(game, "Pangosaur field, Pangosaur 6/6");
        var player = new PlayerId(who);
        if (who == 1)
            Next(game, P1);
        Spend(game, Put(game, "Plains", player, Zone.Hand), "", player);
        Shows(game, "Pangosaur hand");
    }

    [Fact]
    public void Michelangelo_grows_with_my_lands_and_returns_to_my_hand()
    {
        var game = Played("Michelangelo, On the Scene", "{4}{G}{G}", "3 tapped Swamp, 2 their Island", "Michelangelo x3, Michelangelo 5/5, Michelangelo +Trample");
        Goes(game, "Michelangelo", Zone.Exile);
        Shows(game, "Michelangelo exile");
        var other = Ready("Michelangelo, On the Scene", "{4}{G}{G}", "Swamp");
        Kill(other, "Michelangelo");
        Shows(other, "Michelangelo hand");
    }

    [Theory]
    [InlineData(false, "Hellcat mine")]
    [InlineData(true, "Hellcat mine")]
    public void Hellcat_rises_once_without_her_other_abilities(bool lent, string after)
    {
        var game = Ready("Hellcat, Undying Vigilante", "{G}{G}", "");
        Shows(game, "Hellcat 2/2, Hellcat +Haste");
        if (lent)
            Gives(game, "Hellcat", P1);
        Kill(game, "Hellcat");
        Shows(game, "Hellcat field, Hellcat 3/3, Hellcat x1, Hellcat +Haste, " + after);
        Next(game, P1);
        Next(game, P0);
        Shows(game, "Hellcat +Haste");
        Kill(game, "Hellcat");
        Shows(game, "Hellcat grave");
    }

    [Fact]
    public void Mark_of_Eviction_sends_creature_and_auras_home_in_my_upkeep()
    {
        var game = Ready("Mark of Eviction", "{U}", "their Foe 2/2, their Other 2/2", "Foe of Foe|Other");
        Tell(game, "Foe");
        Buy(game, "Pacifism", "{1}{W}");
        Next(game, P1);
        Theirs(game, "Rancor", "{G}", "Foe");
        Theirs(game, "Holy Strength", "{W}", "Other");
        Next(game, P1, Step.Upkeep);
        Shows(game, "Foe field");
        Next(game, P0, Step.Upkeep);
        Shows(game, "Foe hand, Mark hand, Pacifism hand, Rancor hand, Other field, Holy on:Other, hand 2, their hand 2");
    }

    /// <summary>Casts a card another way ("suspend", "with dash") for exactly this mana.</summary>
    static void As(Game game, ObjectId card, string how, string mana)
    {
        List<CastSpell> Ways(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return [.. game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card && Game.AlternativeName(x.Alternative) == how)];
        }
        foreach (var less in TooLittle(mana))
            Assert.Empty(Ways(less));
        game.Take(Assert.Single(Ways(mana)), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    /// <summary>Which of these blocks an attack of the active player allows; then the attack is over.</summary>
    static string Stops(Game game, string attackers, string blocks)
    {
        foreach (var tapped in game.State.Battlefield.Where(x => x.Tapped && x.Card.Types.Contains("Creature")).ToList())
            game.Emit(new Untapped(tapped.Id));
        game.Emit(new SummoningSicknessCleared(game.State.ActivePlayer));
        var made = Blocking(game, attackers, blocks);
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, game.State.ActivePlayer));
        return made;
    }

    [Theory]
    [InlineData("untap", "", "Azorius untapped, Foe untapped")]
    [InlineData("tap target", "Foe of Foe|Rock", "Azorius tapped, Foe tapped, Rock untapped")]
    public void Tiller_Engine_answers_lands_that_enter_tapped(string says, string aims, string after)
    {
        var game = Ready("Tiller Engine", "{2}", "Mine 2/2, their Foe 2/2, their Rock is Artifact, their Plains");
        Spend(game, Put(game, "Swamp", P0, Zone.Hand), "");
        Lay(game, "their Selesnya Guildgate");
        Assert.True(NothingAsked(game));
        Tell(game, aims, says);
        Lay(game, "Azorius Guildgate");
        Shows(game, after);
    }

    [Theory]
    [InlineData("get +1/+1", "Mine 3/3, Orzhov 2/2, Foe 2/2, Runt field")]
    [InlineData("get -1/-1", "Mine 2/2, Orzhov 1/1, Foe 1/1, Runt grave")]
    public void Orzhov_Pontiff_blesses_or_curses(string says, string after)
    {
        var game = Ready("Orzhov Pontiff", "{1}{W}{B}", "Mine 2/2, their Foe 2/2, their Runt 1/1", says: says);
        Shows(game, after);
        Next(game, P1);
        Shows(game, "Mine 2/2, Foe 2/2");
    }

    [Theory]
    [InlineData("get +1/+1", "Mine 3/3, Other 3/3")]
    [InlineData("get -1/-1", "Mine 2/2, Other 2/2")]
    public void Orzhov_Pontiff_haunts_and_chooses_again(string says, string after)
    {
        var game = Ready("Orzhov Pontiff", "{1}{W}{B}", "Mine 2/2, their Foe 2/2, their Other 3/3", says: "get -1/-1");
        Next(game, P1);
        Tell(game, "Foe of Foe|Mine|Other");
        Kill(game, "Orzhov");
        Shows(game, "Orzhov exile");
        Tell(game, says: says);
        Kill(game, "Foe");
        Shows(game, after);
    }

    [Theory]
    [InlineData(false, "beast", "tokens 1, life 20, hand 0")]
    [InlineData(false, "gain 3", "tokens 0, life 23, hand 0")]
    [InlineData(false, "draw", "tokens 0, life 20, hand 1")]
    [InlineData(true, "beast", "tokens 1, life 20, hand 0")]
    [InlineData(true, "gain 3", "tokens 0, life 23, hand 0")]
    public void Elder_Gargaroth_chooses_a_gift_as_it_attacks_or_blocks(bool blocks, string says, string after)
    {
        var game = Ready("Elder Gargaroth", "{3}{G}{G}", "their Foe 2/1");
        Shows(game, "Elder +Reach, Elder +Vigilance, Elder +Trample");
        if (blocks)
            Next(game, P1);
        game.Emit(new SummoningSicknessCleared(P1));
        Tell(game, says: says);
        Fights(game, blocks ? "Foe" : "Elder", blocks ? "Elder>Foe" : "Foe>Elder");
        Shows(game, after + (blocks ? ", Foe grave, their life 20" : ", Elder untapped, their life 15"));
        if (says == "beast")
            Assert.Equal("1 x 3/3 Green Creature Beast", Made(game));
    }

    [Theory]
    [InlineData("untap this", "Kitsune untapped, Foe grave, Sky grave")]
    [InlineData("first strike", "Kitsune tapped, Foe grave, Sky field")]
    public void Kitsune_Ace_hastens_a_vehicle_or_stands_up_again(string says, string after)
    {
        var game = Ready("Kitsune Ace", "{1}{W}", "Sky Skiff, Mine 2/2, their Foe 3/2, their with Flying Kite 3/2");
        Tell(game, "Kitsune Ace");
        Use(game, Id(game, "Sky"), "crew");
        Shows(game, "Kitsune tapped, Mine untapped");
        Tell(game, says: says);
        Fights(game, "Sky|Mine", "Kite>Sky");
        Shows(game, after.Replace("Foe", "Kite"));
        Next(game, P1);
        Shows(game, "Sky -FirstStrike");
    }

    [Theory]
    [InlineData("sort inventory", "Bolt", "hand 1, Mine x0, Bolt grave, Swamp tapped")]
    [InlineData("pick a perk", "", "hand 1, Mine x1, Swamp tapped")]
    [InlineData("check map", "Swamp|Island of Forest|Island|Swamp", "hand 1, Mine x0, Swamp untapped, Island untapped, Forest tapped")]
    public void Pip_Boy_helps_the_attacker_that_wears_it(string says, string aims, string after)
    {
        var game = Ready("Pip-Boy 3000", "{1}", "Mine 2/2, Other 2/2, hand Bolt is Artifact, tapped Swamp, tapped Island, tapped Forest");
        Tell(game, "Mine");
        Pay(game, Id(game, "Pip-Boy"), "{2}", "equip");
        Tell(game);
        Fights(game, "Other");
        Shows(game, "Pip-Boy on:Mine, hand 1, their life 18");
        Tell(game, aims, says);
        Fights(game, "Mine");
        Shows(game, after);
    }

    [Theory]
    [InlineData("1 damage", "P1 of P0|P1", "their life 19, life 20")]
    [InlineData("1 damage", "Jace Beleren", "Jace loyalty=2")]
    [InlineData("gains 1", "P0 of P0|P1", "life 21, their life 20")]
    public void Relic_Bind_answers_each_tap_of_their_artifact(string says, string aims, string after)
    {
        var game = Ready("Relic Bind", "{2}{U}", "Pebble is Artifact, their Rock is Artifact, their Disk is Artifact" + (aims[0] == 'J' ? ", their Jace Beleren" : ""), "Rock of Disk|Rock");
        game.Emit(new Tapped(Id(game, "Disk")));
        Settle(game);
        Shows(game, "Relic on:Rock, life 20, their life 20");
        Tell(game, aims, says);
        game.Emit(new Tapped(Id(game, "Rock")));
        Settle(game);
        Shows(game, after);
    }

    [Theory]
    [InlineData("loses 1", "", "life 19, their life 17")]
    [InlineData("gains 1", "", "life 21, their life 19")]
    [InlineData("gains 1", "Foe>Putrid", "life 21, their life 21")]
    public void Putrid_Warrior_moves_both_life_totals_as_it_hits(string says, string blocks, string after) =>
        Fought("Putrid Warrior", "{W}{B}", "their Foe 1/1", "Putrid", blocks, after, says: says);

    [Theory]
    [InlineData("two +1/+1", "Foe of Ayula|Foe|Mine", "Foe x2, Mine x0, Ayula x0")]
    [InlineData("two +1/+1", "Ayula", "Ayula 4/4, Mine x0")]
    [InlineData("fight", "Mine of Ayula|Mine;Cat of Cat|Foe", "Mine damage=1, Cat damage=3, Ayula damage=0")]
    public void Ayula_grows_bears_or_has_them_fight(string says, string aims, string after)
    {
        var game = Ready("Ayula, Queen Among Bears", "{1}{G}", "their Foe 2/2, their Cat 1/9 Cat, Dog 4/4 Dog");
        Lay(game, "Elk 2/2 Elk, their Bruin 2/2");
        Assert.True(NothingAsked(game));
        Kill(game, "Bruin");
        Tell(game, aims, says);
        Lay(game, "Mine 3/3");
        Shows(game, after);
    }

    [Theory]
    [InlineData("you draw", "", "hand 1, life 19, their life 20")]
    [InlineData("2 damage", "P1", "hand 0, life 22, their life 18")]
    [InlineData("2 damage", "Foe", "hand 0, life 22, Foe damage=2")]
    public void Dread_Presence_feeds_on_swamps(string says, string aims, string after)
    {
        var game = Ready("Dread Presence", "{3}{B}", "their Foe 3/3");
        Lay(game, "Island, their Swamp");
        Assert.True(NothingAsked(game));
        Tell(game, aims, says);
        Spend(game, Put(game, "Swamp", P0, Zone.Hand), "");
        Shows(game, after);
    }

    [Theory]
    [InlineData("soldier", "Mine 1/1, Foe 2/2, Black 4/4, tokens 2")]
    [InlineData("get +1/+1", "Mine 2/2, Foe 2/2, Black 5/5, tokens 1")]
    public void Black_Panther_welcomes_other_heroes(string says, string after)
    {
        var game = Ready("Black Panther, Vanguard", "{2}{G}{W}", "their Foe 2/2");
        Lay(game, "token Fake 1/1 Hero, Pal 1/1, their Rival 1/1 Hero");
        Assert.True(NothingAsked(game));
        Tell(game, says: says);
        Lay(game, "Mine 1/1 Hero");
        Shows(game, after);
        if (says == "soldier")
            Assert.Contains("1 x 1/1 White Creature Soldier", Made(game));
    }

    [Theory]
    [InlineData("royal", "Mine 3/3, Mine -Trample")]
    [InlineData("sorcerer", "Mine 3/3, Mine -Trample")]
    [InlineData("monster", "Mine 3/3, Mine +Trample")]
    public void Gylwain_casts_each_nontoken_creature_in_a_role(string says, string after)
    {
        var game = Ready("Gylwain, Casting Director", "{1}{G}{W}", "", says: "monster");
        Shows(game, "Gylwain 3/4, Gylwain +Trample, tokens 1");
        Tell(game);
        Lay(game, "token Fake 1/1, their Foe 2/2");
        Assert.Single(Of(game).Log);
        Kill(game, "Fake");
        Tell(game, says: says);
        Lay(game, "Mine 2/2");
        Shows(game, after + ", tokens 2, Gylwain 3/4");
        var role = Tokens(game).Single(x => x.AttachedTo == Id(game, "Mine"));
        Assert.Contains(says, role.Card.Name.ToLowerInvariant());
        Tell(game);
        if (says == "royal")
        {
            Theirs(game, "Lightning Strike", "{1}{R}", "Mine");
            Shows(game, "Mine field, Mine damage=0");
            Theirs(game, "Shock", "{R}{R}", "Mine");
            Shows(game, "Mine damage=2");
            return;
        }
        Theirs(game, "Shock", "{R}", "Mine");
        Shows(game, "Mine damage=2");
        Tell(game);
        var asked = Of(game).Log.Count;
        Fights(game, "Mine");
        Assert.Equal(says == "sorcerer" ? 1 : 0, Of(game).Log.Count - asked);
    }

    [Theory]
    [InlineData("remove two", "Deadwood", "Deadwood time=1, Veiling time=4")]
    [InlineData("put two", "Deadwood", "Deadwood time=5, Veiling time=4")]
    [InlineData("remove two", "Veiling Oddity", "Deadwood time=3, Veiling time=2")]
    [InlineData("put two", "Veiling Oddity", "Deadwood time=3, Veiling time=6")]
    public void Timebender_moves_time_as_it_is_turned_up(string says, string aim, string after)
    {
        var game = Open();
        Lay(game, "Deadwood Treefolk, exiled Mine 2/2, their Foe 2/2");
        As(game, Put(game, "Veiling Oddity", P0, Zone.Hand), "suspend", "{1}{U}");
        Shows(game, "Veiling exile, Veiling time=4");
        var it = Hidden_(game, "Timebender");
        Tell(game, aim == "Deadwood" ? "Deadwood Treefolk" : aim, says);
        Turns(game, it, "{U}");
        Shows(game, after + ", Timebender 1/1");
    }

    [Fact]
    public void Timebender_cast_face_up_moves_nothing_and_offers_only_what_has_time()
    {
        var game = Ready("Timebender", "{U}", "Deadwood Treefolk, Mine 2/2");
        Assert.True(NothingAsked(game));
        Shows(game, "Deadwood time=3");
        var it = Hidden_(game, "Timebender");
        Tell(game, "Deadwood Treefolk of Deadwood Treefolk", "put two");
        Turns(game, it, "{U}");
        Shows(game, "Deadwood time=5");
    }

    [Theory]
    [InlineData("food", "", Zone.Graveyard, "tokens 1")]
    [InlineData("+1/+1", "Mine of Mine", Zone.Hand, "Mine x1, tokens 0")]
    [InlineData("scry", "", Zone.Exile, "tokens 0, library 40")]
    public void Momo_leaves_a_parting_gift(string says, string aims, Zone to, string after)
    {
        var game = Ready("Momo, Playful Pet", "{W}", "Mine 2/2, their Foe 2/2");
        Shows(game, "Momo +Flying, Momo +Vigilance, Momo 1/1");
        Tell(game, aims, says);
        var asked = Of(game).Log.Count;
        Goes(game, "Momo", to);
        Shows(game, after);
        if (says == "food")
        {
            Hit(game, Id(game, "Foe"), P0, 5);
            Assert.Equal("1 x Colorless Artifact Food", Made(game));
            Pay(game, Tokens(game)[0].Id, "{2}{T}");
            Shows(game, "life 18, tokens 0");
        }
        if (says == "scry")
            Assert.Contains(Of(game).Log.Skip(asked), x => x.Contains("bottom", StringComparison.OrdinalIgnoreCase) || x.Contains("scry", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("sell", "life 19, hand 0", "1 x Colorless Artifact Treasure")]
    [InlineData("buy", "life 18, hand 1", "")]
    [InlineData("hire", "life 17, hand 0", "1 x 3/2 Colorless Creature")]
    [InlineData("sell;buy", "life 14, hand 1", "1 x 3/2 Colorless Creature")]
    public void Black_Market_Connections_deals_at_its_price(string says, string after, string made)
    {
        var game = Ready("Black Market Connections", "{2}{B}", "Lord 1/1 Goblin");
        Next(game, P1);
        Shows(game, "life 20");
        Next(game, P0, Step.Upkeep);
        Shows(game, "life 20");
        Tell(game, says: says, no: says.Contains(';') ? null : "another mode");
        Begin(game, Step.Main1);
        Shows(game, after);
        Assert.Contains(made, Made(game));
        if (says != "sell" && says != "buy")
            Assert.True(Has(game, Tokens(game).Single(x => x.Card.Types.Contains("Creature")).Id, "Changeling"));
        Begin(game, Step.Main2);
        Shows(game, after);
    }

    [Theory]
    [InlineData("gains flying", "Mine of Foe|Graviton|Mine", "Mine +Flying, Foe untapped")]
    [InlineData("tap target", "Foe of Foe|Graviton|Mine", "Foe tapped, Mine -Flying")]
    public void Graviton_acts_on_my_second_card(string says, string aims, string after)
    {
        var game = Ready("Graviton, Fundamental Force", "{2}{U}", "Mine 2/2, their Foe 2/2");
        Cast(game, "Opt", P0);
        Assert.DoesNotContain(Of(game).Log, x => x.Contains("mode"));
        Tell(game, aims, says);
        Buy(game, "Divination", "{2}{U}");
        Shows(game, after + ", hand 3");
        Next(game, P1);
        Shows(game, "Mine -Flying");
    }

    [Theory]
    [InlineData("beast", "1 x 3/3 Green Creature Beast")]
    [InlineData("bird", "1 x 2/2 Blue Creature Bird")]
    public void Radagast_answers_great_spells_and_guards_his_beasts(string says, string made)
    {
        var game = Ready("Radagast, Wizard of Wilds", "{2}{G}{U}", "Cow 2/2 Beast, Crow 2/2 Bird, Elk 2/2 Elk, their Foe 2/2 Beast");
        Buy(game, "Divination", "{2}{U}");
        Assert.Equal("", Made(game));
        Tell(game, says: says);
        Buy(game, "Serra Angel", "{3}{W}{W}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(made, Made(game));
        Shows(game, "Serra stack");
        Settle(game);
        if (says == "bird")
            Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Theory]
    [InlineData("Radagast", false)]
    [InlineData("Cow", false)]
    [InlineData("Crow", false)]
    [InlineData("Elk", true)]
    public void Radagast_wards_himself_beasts_and_birds(string target, bool hit)
    {
        var game = Ready("Radagast, Wizard of Wilds", "{2}{G}{U}", "Cow 2/9 Beast, Crow 2/9 Bird, Elk 2/9 Elk");
        Theirs(game, "Shock", "{R}", target);
        Shows(game, $"{target} damage={(hit ? 2 : 0)}");
        Theirs(game, "Shock", "{1}{R}", target);
        Shows(game, $"{target} damage={(hit ? 4 : 2)}");
    }

    [Fact]
    public void Tevals_Judgment_gives_each_thing_once_a_turn_as_cards_leave_my_graveyard()
    {
        var game = Ready("Teval's Judgment", "{2}{B}", "grave Abe 1/1, grave Ben 1/1, grave Cal 1/1, grave Dan 1/1, grave Eve 1/1, their grave Foe 1/1");
        Goes(game, "Foe", Zone.Exile);
        Assert.True(NothingAsked(game));
        Tell(game, says: "zombie");
        Goes(game, "Abe", Zone.Exile);
        Assert.Equal("1 x 2/2 Black Creature Druid Zombie", Made(game));
        Tell(game, says: "draw");
        Goes(game, "Ben", Zone.Hand);
        Shows(game, "hand 2, tokens 1");
        Tell(game);
        Goes(game, "Cal", Zone.Exile);
        Shows(game, "hand 2, tokens 2");
        Tell(game);
        Goes(game, "Dan", Zone.Exile);
        Shows(game, "hand 2, tokens 2, life 20");
        Next(game, P1);
        Tell(game, says: "zombie");
        Goes(game, "Eve", Zone.Exile);
        Shows(game, "tokens 3");
    }

    [Fact]
    public void Tevals_Judgment_counts_cards_that_leave_together_once()
    {
        var game = Ready("Teval's Judgment", "{2}{B}", "grave Abe 1/1, grave Ben 1/1, grave Cal 1/1");
        Tell(game, says: "zombie");
        Buy(game, "Morningtide", "{1}{W}");
        Shows(game, "tokens 1, hand 0, Abe exile, Cal exile");
    }

    [Fact]
    public void Monument_to_Endurance_gives_each_thing_once_a_turn_for_discards()
    {
        var game = Ready("Monument to Endurance", "{3}", "");
        Lay(game, "Zombie Infestation, hand Abe 1/1, hand Ben 1/1");
        Tell(game, says: "draw;3 life");
        Use(game, Id(game, "Zombie Infestation"));
        Shows(game, "hand 1, their life 17, tokens 1");
        Lay(game, "hand Cal 1/1");
        Tell(game);
        Use(game, Id(game, "Zombie Infestation"));
        Shows(game, "hand 0, their life 17, tokens 3");
        Next(game, P1);
        Lay(game, "hand Dan 1/1, hand Eve 1/1");
        Tell(game, says: "3 life;treasure");
        Use(game, Id(game, "Zombie Infestation"));
        Shows(game, "hand 0, their life 14, tokens 5");
    }

    [Fact]
    public void The_Vision_uses_each_power_once_a_turn()
    {
        var game = Ready("The Vision", "{4}", "");
        Shows(game, "The Vision +Flying, The Vision +Vigilance, The Vision 2/5");
        Buy(game, "Llanowar Elves", "{G}");
        Assert.True(NothingAsked(game));
        foreach (var (says, after) in new[] { ("solar beam", "The Vision +DoubleStrike, The Vision -Indestructible, hand 0"), ("technopathy", "The Vision -Indestructible, hand 1"), ("", "The Vision +Indestructible, hand 1"), ("", "hand 1") })
        {
            Tell(game, says: says);
            Buy(game, "Mind Stone", "{2}");
            Shows(game, after);
        }
        Next(game, P1);
        Shows(game, "The Vision -Indestructible, The Vision -DoubleStrike");
        Cast(game, "Mind Stone", P1);
        Shows(game, "hand 1");
    }

    [Fact]
    public void Sparas_Adjudicators_hold_a_creature_until_my_next_turn()
    {
        var game = Ready("Spara's Adjudicators", "{2}{G}{W}{U}", "Mine 2/2, their Foe 2/2, their Other 2/2", "Foe of Foe|Other");
        Assert.Equal("Other>Spara's", Stops(game, "Mine|Spara's", "Foe>Mine Other>Spara's"));
        Next(game, P1);
        Assert.Equal("Other", TheyAttack(game, "Foe|Other"));
        game.Emit(new CombatEnded());
        Next(game, P0);
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
    }

    [Fact]
    public void Sparas_Adjudicators_lend_a_land_their_colors_until_they_are_cast_from_exile()
    {
        var game = Open("Swamp of Island|Plains|Swamp");
        Lay(game, "Swamp, Island, their Plains");
        var it = Put(game, "Spara's Adjudicators", P0, Zone.Hand);
        foreach (var land in new[] { "Swamp", "Island" })
            game.Emit(new Tapped(Id(game, land)));
        Pay(game, it, "{2}");
        Shows(game, "Spara's exile");
        Assert.Equal(("BGUW", "U"), (TapsFor(game, Id(game, "Swamp")), TapsFor(game, Id(game, "Island"))));
        MyNext(game);
        Assert.Equal("BGUW", TapsFor(game, Id(game, "Swamp")));
        Spend(game, it, "{2}{G}{W}{U}");
        Shows(game, "Spara's field");
        Assert.Equal("B", TapsFor(game, Id(game, "Swamp")));
    }

    [Theory]
    [InlineData("Thrown", "Mine of Evie Frye|Mine", "")]
    [InlineData("Shock", "", "Foe>Mine")]
    public void Evie_Frye_slips_someone_past_for_a_discarded_creature(string thrown, string aims, string blocked)
    {
        var game = Ready("Evie Frye", "{1}{U}", "Mine 2/2, their Foe 2/2, hand Thrown 1/1, hand Shock");
        Tell(game, aims == "" ? thrown : thrown + ";" + aims);
        Pay(game, Id(game, "Evie"), "{1}{T}");
        Shows(game, thrown + " grave, hand 2");
        Assert.Equal(blocked, Stops(game, "Mine", "Foe>Mine"));
    }

    [Theory]
    [InlineData("P0", "hand 1, their hand 0")]
    [InlineData("P1", "hand 0, their hand 1")]
    public void Evie_Frye_has_a_player_find_Jacob(string who, string after)
    {
        var game = Open(who);
        Lay(game, "library Jacob Frye, their library Jacob Frye");
        Tell(game, who);
        Buy(game, "Evie Frye", "{1}{U}");
        Shows(game, after);
        Assert.Equal("Jacob Frye", game.State.Object(game.State.Player(who == "P0" ? P0 : P1).Hand.Single()).Card.Name);
    }

    [Fact]
    public void Bria_gives_prowess_and_slips_one_past_for_each_spell()
    {
        var game = Ready("Bria, Riptide Rogue", "{2}{U}{R}", "Mine 2/2, their Foe 2/2, their Other 2/2");
        Buy(game, "Llanowar Elves", "{G}");
        Shows(game, "Bria 3/3, Mine 2/2");
        Tell(game, "Mine of Bria|Llanowar Elves|Mine");
        Buy(game, "Mind Stone", "{2}");
        Shows(game, "Bria 4/4, Mine 3/3, Llanowar 2/2, Foe 2/2");
        Assert.Equal("Other>Bria", Stops(game, "Mine|Bria", "Foe>Mine Other>Bria"));
        Next(game, P1);
        Shows(game, "Bria 3/3, Mine 2/2");
        Next(game, P0);
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
    }

    [Fact]
    public void Veiling_Oddity_hides_everybody_as_its_suspense_ends()
    {
        var game = Open();
        Lay(game, "Mine 2/2, their Foe 2/2");
        As(game, Put(game, "Veiling Oddity", P0, Zone.Hand), "suspend", "{1}{U}");
        foreach (var left in new[] { 3, 2, 1 })
        {
            Next(game, P1);
            Next(game, P0, Step.Upkeep);
            Shows(game, $"Veiling exile, Veiling time={left}");
        }
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
        Next(game, P1);
        Next(game, P0, Step.Upkeep);
        Shows(game, "Veiling field, Veiling 2/3, Veiling +Haste");
        Lay(game, "Late 2/2");
        Assert.Equal("", Stops(game, "Mine|Late|Veiling", "Foe>Mine"));
        Assert.Equal("", Stops(game, "Mine|Late|Veiling", "Foe>Late"));
        Next(game, P1);
        Assert.Equal("Late>Foe", Stops(game, "Foe", "Late>Foe"));
    }

    [Fact]
    public void Neurok_Invisimancer_hides_itself_always_and_another_for_a_turn()
    {
        var game = Ready("Neurok Invisimancer", "{1}{U}{U}", "Mine 2/2, their Foe 2/2, their Other 2/2", "Mine of Foe|Mine|Neurok Invisimancer|Other");
        Assert.Equal("", Stops(game, "Mine|Neurok", "Foe>Mine Other>Neurok"));
        MyNext(game);
        Assert.Equal("Foe>Mine", Stops(game, "Mine|Neurok", "Foe>Mine Other>Neurok"));
    }

    [Fact]
    public void Private_Eye_leads_detectives_past_blockers_on_the_second_card()
    {
        var game = Ready("Private Eye", "{1}{W}{U}", "Mine 2/2 Detective, Pal 2/2, their Foe 2/2, their Sleuth 2/2 Detective");
        Shows(game, "Mine 3/3, Pal 2/2, Private 3/3, Sleuth 2/2");
        Cast(game, "Opt", P0);
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
        Tell(game, "Mine of Mine|Private Eye|Sleuth");
        Buy(game, "Divination", "{2}{U}");
        Shows(game, "hand 3");
        Assert.Equal("Sleuth>Private", Stops(game, "Mine|Private", "Foe>Mine Sleuth>Private"));
    }

    [Theory]
    [InlineData("Mine of Mine|Pal", "Other>Mistford")]
    [InlineData("Pal", "Foe>Mine Other>Mistford")]
    public void Mistford_River_Turtle_ferries_another_attacker(string aims, string blocks)
    {
        var game = Ready("Mistford River Turtle", "{3}{U}", "Mine 2/2, Pal 2/2, Guy 2/2 Human, Home 2/2, their Foe 2/2, their Other 2/2");
        Tell(game, aims);
        Assert.Equal(blocks, Stops(game, "Mine|Pal|Guy|Mistford", "Foe>Mine Other>Mistford"));
        Shows(game, "Mine field");
    }

    [Fact]
    public void Spider_Man_swings_someone_small_past_blockers()
    {
        var game = Ready("Spider-Man, Hometown Hero", "{4}{R}", "Mine 2/2, Big 3/3, their Foe 2/2, their Huge 4/4", "Mine of Foe|Mine");
        Shows(game, "Spider-Man +Reach");
        Assert.Equal("Huge>Spider-Man", Stops(game, "Mine|Spider-Man", "Foe>Mine Huge>Spider-Man"));
        MyNext(game);
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
    }

    [Fact]
    public void Sash_and_Waistcoat_hide_face_down_attackers_and_anyone_may_manifest()
    {
        var game = Ready("Sash and Waistcoat, Unmen", "{1}{U}", "their Foe 2/2, their Other 2/2, top Mine 3/3, their top Yours 3/3");
        var it = Id(game, "Sash");
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}");
        var mine = game.State.Battlefield.Single(x => x.FaceDown);
        Assert.Equal(("2/2 Colorless Creature", P0), (Looks(game, mine.Id), mine.Controller));
        game.Emit(new SummoningSicknessCleared(P0));
        Until(game, Step.DeclareBlockers, "Sash", "Other>Sash");
        Assert.True(game.State.Object(Id(game, "Other")).Blocks(it));
        game.Emit(new CombatEnded());
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [mine.Id], (Id(game, "Foe"), mine.Id));
        Assert.Equal((true, false), (game.State.Object(mine.Id).Attacking, game.State.Object(Id(game, "Foe")).Blocks(mine.Id)));
        game.Emit(new CombatEnded());
        Assert.False(Offered(game, it, "{3}", by: P1));
        Next(game, P1);
        Pay(game, it, "{3}", by: P1);
        Assert.Equal(P1, game.State.Battlefield.Single(x => x.FaceDown && x.Id != mine.Id).Controller);
    }

    [Fact]
    public void Gateway_Sneak_slips_through_gates_and_learns()
    {
        var game = Ready("Gateway Sneak", "{2}{U}", "their Foe 2/2");
        Lay(game, "Island, their Selesnya Guildgate");
        Assert.Equal("Foe>Gateway", Stops(game, "Gateway", "Foe>Gateway"));
        Spend(game, Put(game, "Azorius Guildgate", P0, Zone.Hand), "");
        game.Emit(new Untapped(Id(game, "Gateway")));
        Fights(game, "Gateway", "Foe>Gateway");
        Shows(game, "their life 19, hand 1");
        MyNext(game);
        Assert.Equal("Foe>Gateway", Stops(game, "Gateway", "Foe>Gateway"));
    }

    [Fact]
    public void Quakefoot_Cyclops_holds_two_back_or_one_when_cycled()
    {
        var game = Ready("Quakefoot Cyclops", "{4}{R}", "Mine 2/2, Pal 2/2, Cub 2/2, their Foe 2/2, their Other 2/2, their Third 2/2", "Foe|Other");
        Assert.Equal("Third>Cub", Stops(game, "Mine|Pal|Cub", "Foe>Mine Other>Pal Third>Cub"));
        MyNext(game);
        Tell(game, "Third");
        Pay(game, Put(game, "Quakefoot Cyclops", P0, Zone.Hand), "{1}{R}");
        Shows(game, "hand 1");
        Assert.Equal("Foe>Mine Other>Pal", Stops(game, "Mine|Pal|Cub", "Foe>Mine Other>Pal Third>Cub"));
        Played("Quakefoot Cyclops", "{4}{R}", "their Foe 2/2", "Foe field", "-");
    }

    [Theory]
    [InlineData("counter", "Clamor 2/2, Clamor x1, Clamor -Haste")]
    [InlineData("haste", "Clamor 1/1, Clamor x0, Clamor +Haste")]
    public void Clamor_Shaman_riots_and_holds_a_blocker_back(string says, string after)
    {
        var game = Ready("Clamor Shaman", "{2}{R}", "Mine 2/2, their Foe 2/2, their Other 2/2", says: says);
        Shows(game, after);
        Tell(game, "Foe of Foe|Other");
        Assert.Equal("Other>Clamor", Stops(game, "Mine|Clamor", "Foe>Mine Other>Clamor"));
        Tell(game);
        Assert.Equal("", Stops(game, "Mine", "Foe>Mine"));
        MyNext(game);
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
    }

    [Fact]
    public void War_Squeak_urges_one_on_and_holds_one_back()
    {
        var game = Ready("War Squeak", "{R}", "Mine 2/2, Pal 2/2, their Foe 2/2, their Other 2/2", "Mine of Foe|Mine|Other|Pal;Foe of Foe|Other");
        Shows(game, "Mine 3/3, Mine +Haste, Pal 2/2");
        Assert.Equal("Other>Pal", Stops(game, "Mine|Pal", "Foe>Mine Other>Pal"));
        MyNext(game);
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
    }

    [Theory]
    [InlineData("Smelt-Ward Minotaur", "{2}{R}", "Divination", "{2}{U}", "Mind Stone", "{2}", false)]
    [InlineData("Goblin Battle Jester", "{3}{R}", "Kari Zev, Skyship Raider", "{1}{R}", "Divination", "{2}{U}", true)]
    [InlineData("Kami of Fire's Roar", "{3}{R}", "Glacial Ray", "{1}{R}", "Divination", "{2}{U}", true)]
    [InlineData("Kami of Fire's Roar", "{3}{R}", "Kami of Ancient Law", "{1}{W}", "Mind Stone", "{2}", true)]
    public void Smelt_Ward_Minotaur_Goblin_Battle_Jester_and_Kami_of_Fires_Roar_hold_a_blocker_back_for_a_spell(string card, string mana, string spell, string cost, string other, string otherCost, bool anyone)
    {
        var game = Ready(card, mana, "Mine 2/2, Pal 2/2, their Foe 2/9, their Other 2/2");
        Buy(game, other, otherCost);
        Assert.True(NothingAsked(game));
        Theirs(game, "Shock", "{R}", "P0");
        Assert.True(Of(game).Log.Count == 0);
        var (me, offered) = (card.Split(',')[0], new List<string> { "Foe", "Other" });
        if (anyone)
            offered.AddRange(["Mine", "Pal", me]);
        var aim = "Foe of " + string.Join("|", offered.Order(StringComparer.Ordinal));
        Tell(game, spell == "Glacial Ray" ? "P1;" + aim : aim);
        Buy(game, spell, cost, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        Settle(game);
        Assert.Equal("Other>Pal", Stops(game, "Mine|Pal", "Foe>Mine Other>Pal"));
        MyNext(game);
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
    }

    [Theory]
    [InlineData("", "Foe of Foe", "Other>Pal Big>Goma")]
    [InlineData("Ally 1/1 Warrior, their Rival 1/1 Warrior", "Other of Foe|Other|Rival", "Foe>Mine Big>Goma")]
    public void Goma_Fada_Vanguard_holds_back_what_is_no_stronger_than_its_warriors_are_many(string more, string aims, string blocks)
    {
        var game = Ready("Goma Fada Vanguard", "{1}{R}", "Mine 2/2, Pal 2/2, their Foe 1/2, their Other 2/2, their Big 3/3");
        Lay(game, more);
        Tell(game, aims);
        Assert.Equal(blocks, Stops(game, "Mine|Pal|Goma", "Foe>Mine Other>Pal Big>Goma"));
    }

    [Fact]
    public void Stoneshock_Giant_shakes_the_earth_once_it_is_monstrous()
    {
        var game = Ready("Stoneshock Giant", "{3}{R}{R}", "Mine 2/2, Pal 2/2, their Foe 2/2, their with Flying Kite 2/2");
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
        Pay(game, Id(game, "Stoneshock"), "{6}{R}{R}");
        Shows(game, "Stoneshock x3, Stoneshock 8/7");
        Lay(game, "their Late 2/2");
        Assert.Equal("Kite>Pal", Stops(game, "Mine|Pal|Stoneshock", "Foe>Mine Kite>Pal Late>Stoneshock"));
        MyNext(game);
        Pay(game, Id(game, "Stoneshock"), "{6}{R}{R}");
        Shows(game, "Stoneshock x3");
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
    }

    [Theory]
    [InlineData("Mine 3/3, Home 1/1", "Foe of Foe|Home|La'An Noonien-Singh|Mine|Other", "Other>La'An")]
    [InlineData("Mine 3/3, their Huge 9/9", "", "Foe>Mine Other>La'An")]
    public void LaAn_holds_a_blocker_back_when_eight_power_attacks(string board, string aims, string blocks)
    {
        var game = Ready("La'An Noonien-Singh, Security", "{2}{R}{R}", board + ", their Foe 2/2, their Other 2/2");
        Tell(game, aims);
        Assert.Equal(blocks, Stops(game, "Mine|La'An", "Foe>Mine Other>La'An"));
        Shows(game, "Mine field");
    }

    [Fact]
    public void Blood_Hypnotist_holds_one_back_each_turn_for_spent_blood()
    {
        var game = Ready("Blood Hypnotist", "{2}{R}", "Mine 2/2, Pal 2/2, their Foe 2/2, their Other 2/2, Mind Stone, 3 hand Swamp");
        foreach (var _ in new int[3])
            Lay(game, "Voldaren Epicure");
        Assert.Equal("3 x Colorless Artifact Blood", Made(game));
        Use(game, Id(game, "Mind Stone"), "sacrifice");
        Assert.DoesNotContain(Of(game).Log, x => x.Contains("target"));
        void Bleeds() => Pay(game, Tokens(game)[0].Id, "{1}{T}");
        Tell(game, "Swamp;Foe");
        Bleeds();
        Shows(game, "tokens 2");
        Tell(game, "Swamp");
        Bleeds();
        Shows(game, "tokens 1");
        Assert.Equal("Other>Pal", Stops(game, "Mine|Pal", "Foe>Mine Other>Pal"));
        Next(game, P1);
        var (it, foe) = (game.State.Battlefield.Single(x => x.Card.Name == "Blood Hypnotist").Id, Id(game, "Foe"));
        game.Emit(new SummoningSicknessCleared(P1));
        game.Emit(new Untapped(Id(game, "Mine")));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [foe], (it, foe), (Id(game, "Mine"), foe));
        Assert.Equal((false, true), (game.State.Object(it).Blocks(foe), game.State.Object(Id(game, "Mine")).Blocks(foe)));
        game.Emit(new CombatEnded());
        MyNext(game);
        Tell(game, "Swamp;Other");
        Bleeds();
        Assert.Equal("Foe>Mine", Stops(game, "Mine|Pal", "Foe>Mine Other>Pal"));
    }

    [Fact]
    public void Goblin_Heelcutter_cuts_a_blocker_down_each_attack()
    {
        var game = Ready("Goblin Heelcutter", "{3}{R}", "Mine 2/2, their Foe 2/2, their Other 2/2");
        Tell(game, "Foe of Foe|Goblin Heelcutter|Mine|Other");
        Assert.Equal("Other>Goblin", Stops(game, "Mine|Goblin", "Foe>Mine Other>Goblin"));
        Begin(game, Step.End);
        Shows(game, "Goblin field, Goblin -Haste");
    }

    [Fact]
    public void Goblin_Heelcutter_dashes_in_and_out()
    {
        var game = Open();
        Lay(game, "Mine 2/2, their Foe 2/2");
        var it = Put(game, "Goblin Heelcutter", P0, Zone.Hand);
        As(game, it, "with dash", "{2}{R}");
        Shows(game, "Goblin field, Goblin +Haste");
        Tell(game, "Foe");
        Fights(game, "Goblin", "Foe>Goblin");
        Shows(game, "their life 17");
        Begin(game, Step.End);
        Shows(game, "Goblin hand");
    }

    [Fact]
    public void Cartouche_of_Zeal_holds_a_blocker_back()
    {
        var game = Ready("Cartouche of Zeal", "{R}", "Mine 2/2, Pal 2/2, their Foe 2/2, their Other 2/2", "Mine of Mine|Pal;Foe of Foe|Mine|Other|Pal");
        Shows(game, "Mine 3/3, Mine +Haste, Cartouche on:Mine");
        Assert.Equal("Other>Pal", Stops(game, "Mine|Pal", "Foe>Mine Other>Pal"));
        MyNext(game);
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
    }

    [Fact]
    public void Horde_Ambusher_hurts_me_as_it_blocks()
    {
        var game = Ready("Horde Ambusher", "{1}{R}", "their Foe 1/1");
        Next(game, P1);
        game.Emit(new SummoningSicknessCleared(P1));
        Fights(game, "Foe", "Horde>Foe");
        Shows(game, "life 19, Foe grave, Horde field");
    }

    [Fact]
    public void Horde_Ambusher_shows_a_red_card_and_holds_a_blocker_back()
    {
        var game = Open();
        Lay(game, "Mine 2/2, Pal 2/2, their Foe 2/2, their Other 2/2, hand Divination");
        var it = Hidden_(game, "Horde Ambusher");
        Assert.False(MayTurn(game, it, "{R}{R}{R}{R}"));
        Lay(game, "hand Shock");
        Tell(game, "Foe");
        Turns(game, it, "");
        Shows(game, "Horde 2/2, Shock hand, hand 2");
        Assert.Equal("Horde Ambusher", game.State.Object(it).Card.Name);
        Assert.Equal("Other>Pal", Stops(game, "Mine|Pal", "Foe>Mine Other>Pal"));
    }

    [Fact]
    public void Hero_of_Oxid_Ridge_cows_the_weak_as_it_attacks()
    {
        var game = Ready("Hero of Oxid Ridge", "{2}{R}{R}", "Mine 2/2, Pal 2/2, their Weak 1/5, their Foe 2/2, their Grown 1/5");
        Shows(game, "Hero +Haste, Hero 4/2");
        Assert.Equal("Weak>Mine", Stops(game, "Mine", "Weak>Mine"));
        MyNext(game);
        Until(game, Step.DeclareAttackers, "Hero|Mine|Pal");
        Shows(game, "Hero 4/2, Mine 3/2, Pal 3/2");
        Lay(game, "their Late 1/1");
        Count(game, Id(game, "Grown"), "+1/+1", 1);
        Combat(game, Step.DeclareBlockers, Ids(game, "Hero|Mine|Pal"), Blocks(game, "Weak>Mine Foe>Hero Grown>Pal Late>Pal"));
        Assert.Equal("Foe|Grown", string.Join("|", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name).Order()));
    }

    [Fact]
    public void Earthshaker_Khenra_holds_the_weaker_back_and_again_from_the_grave()
    {
        var game = Ready("Earthshaker Khenra", "{1}{R}", "Mine 2/2, their Foe 2/2, their Other 2/2, their Big 4/4, their Huge 5/5", "Foe of Earthshaker Khenra|Foe|Mine|Other");
        Shows(game, "Earthshaker +Haste");
        Assert.Equal("Other>Earthshaker", Stops(game, "Mine|Earthshaker", "Foe>Mine Other>Earthshaker"));
        Kill(game, "Earthshaker");
        MyNext(game);
        var it = Id(game, "Earthshaker");
        OnlyAsASorcery(game, it, "{4}{R}{R}");
        Tell(game, "Big of Big|Earthshaker Khenra|Foe|Mine|Other");
        Pay(game, it, "{4}{R}{R}");
        Assert.Equal(("1 x 4/4 Black Creature Jackal Warrior Zombie", Zone.Exile), (Made(game), In(game, it)));
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine Big>Mine"));
    }

    [Fact]
    public void Earthshaker_Khenra_that_has_shrunk_holds_nobody_stronger_back()
    {
        var game = Open("Foe");
        Lay(game, "Mine 2/2, their Foe 2/2");
        var it = Buy(game, "Earthshaker Khenra", "{1}{R}", settle: false);
        ResolveTop(game);
        game.Emit(new CountersChanged(it, "+1/+1", 1));
        game.Emit(new CountersChanged(Id(game, "Foe"), "+1/+1", 2));
        Settle(game);
        Assert.Equal("Foe>Mine", Stops(game, "Mine", "Foe>Mine"));
    }

    [Fact]
    public void Seismic_Elemental_grounds_all_without_flying()
    {
        var game = Ready("Seismic Elemental", "{3}{R}{R}", "Mine 2/2, Pal 2/2, their Foe 2/2, their with Flying Kite 2/2");
        Lay(game, "their Late 2/2");
        Assert.Equal("Kite>Pal", Stops(game, "Mine|Pal|Seismic", "Foe>Mine Kite>Pal Late>Seismic"));
        Next(game, P1);
        Assert.Equal("Mine>Foe", Stops(game, "Foe", "Mine>Foe"));
    }

    [Theory]
    [InlineData(0, null, "Witch-Maw x2, Witch-Maw 3/3")]
    [InlineData(0, "", "Witch-Maw x0, Witch-Maw 1/1")]
    [InlineData(1, null, "Witch-Maw x0")]
    public void Witch_Maw_Nephilim_grows_by_my_spells(int who, string no, string after)
    {
        var game = Ready("Witch-Maw Nephilim", "{G}{W}{U}{B}", "");
        Tell(game, who == 0 ? "P1" : "", no: no);
        Tell(game, who == 0 ? "" : "P0", who: P1);
        Cast(game, "Shock", new PlayerId(who));
        Shows(game, after);
    }

    [Theory]
    [InlineData(8, "Witch-Maw -Trample, Witch-Maw 9/9, their life 20")]
    [InlineData(9, "Witch-Maw +Trample, Witch-Maw 10/10, their life 11")]
    public void Witch_Maw_Nephilim_tramples_at_ten_power(int counters, string after)
    {
        var game = Ready("Witch-Maw Nephilim", "{G}{W}{U}{B}", "their Foe 1/1");
        Count(game, Id(game, "Witch-Maw"), "+1/+1", counters);
        Fights(game, "Witch-Maw", "Foe>Witch-Maw");
        Shows(game, after);
        Next(game, P1);
        Shows(game, "Witch-Maw -Trample");
    }

    [Theory]
    [InlineData("Foe of Big|Foe|Nimbus Champion", null, "Foe hand, Big field")]
    [InlineData("Big", null, "Foe field, Big field")]
    [InlineData("Foe", "", "Foe field, Big field")]
    public void Nimbus_Champion_sweeps_off_what_is_no_stronger_than_its_warriors_are_many(string aims, string no, string after)
    {
        var game = Ready("Nimbus Champion", "{5}{U}", "their Foe 1/1, their Big 2/2 Warrior");
        Shows(game, "Nimbus +Flying");
        Tell(game, aims, no: no);
        Until(game, Step.DeclareAttackers, "Nimbus");
        Shows(game, after);
        game.Emit(new CombatEnded());
        if (aims != "Big")
            return;
        MyNext(game);
        Lay(game, "Ally 1/1 Warrior");
        Tell(game, "Big");
        Until(game, Step.DeclareAttackers, "Nimbus");
        Shows(game, "Big hand, Foe field");
    }

    [Theory]
    [InlineData("their Foe 3/3", "Foe of Foe", "Foe 1/1")]
    [InlineData("their Foe 3/3, their Other 1/1", "Foe of Foe|Other", "Foe 3/3, Other 1/1")]
    [InlineData("their Foe 3/3, their Rock is Artifact", "Foe of Foe", "Foe 1/1")]
    public void Skulking_Killer_strikes_a_lone_creature(string board, string aims, string after)
    {
        var game = Played("Skulking Killer", "{3}{B}", "Mine 2/2, " + board, after, aims);
        Next(game, P1);
        Shows(game, "Foe 3/3");
    }

    [Theory]
    [InlineData("", false, "life 19, their life 17")]
    [InlineData("Imp 1/1 Demon, ", false, "life 20, their life 17")]
    [InlineData("their Imp 1/1 Demon, ", false, "life 19, their life 17")]
    [InlineData("", true, "life 19, their life 20")]
    [InlineData("Imp 1/1 Demon, ", true, "life 20, their life 20")]
    public void Takenuma_Bleeder_bleeds_its_master_without_a_demon(string board, bool blocks, string after)
    {
        var game = Ready("Takenuma Bleeder", "{2}{B}", board + "their Foe 1/1");
        if (blocks)
            Next(game, P1);
        game.Emit(new SummoningSicknessCleared(P1));
        Fights(game, blocks ? "Foe" : "Takenuma", blocks ? "Takenuma>Foe" : "");
        Shows(game, after);
    }

    [Theory]
    [InlineData("", "life 17", "life 14")]
    [InlineData("Imp 1/1 Demon", "life 20", "life 20")]
    [InlineData("their Imp 1/1 Demon", "life 17", "life 14")]
    public void Raving_Oni_Slave_costs_three_life_each_way_without_a_demon(string board, string there, string gone)
    {
        var game = Ready("Raving Oni-Slave", "{1}{B}", board);
        Shows(game, there);
        Goes(game, "Raving", board == "" ? Zone.Hand : Zone.Graveyard);
        Shows(game, gone);
    }

    [Theory]
    [InlineData("", "life 18")]
    [InlineData("Brute 2/2 Ogre", "life 20")]
    [InlineData("their Brute 2/2 Ogre", "life 18")]
    public void Scourge_of_Numai_costs_two_life_a_turn_without_an_ogre(string board, string after)
    {
        var game = Begun(Step.Upkeep, "Scourge of Numai", "{3}{B}", board, after);
        Next(game, P1, Step.Upkeep);
        Shows(game, after);
    }

    [Theory]
    [InlineData("Mine 1/1", "Mine of Mine|Painwracker Oni", "Mine grave, Painwracker field")]
    [InlineData("their Brute 2/2 Ogre", "", "Painwracker grave, Brute field")]
    [InlineData("Brute 2/2 Ogre", "", "Painwracker field, Brute field")]
    public void Painwracker_Oni_eats_a_creature_a_turn_without_an_ogre(string board, string aims, string after)
    {
        var game = Ready("Painwracker Oni", "{3}{B}{B}", board);
        Shows(game, "Painwracker +Fear");
        Next(game, P1, Step.Upkeep);
        Shows(game, "Painwracker field");
        Next(game, P0);
        Tell(game, aims);
        Begin(game, Step.Upkeep);
        Shows(game, after);
    }

    [Fact]
    public void Kaya_Spirits_Justice_triggers_once_for_all_that_is_exiled_together()
    {
        var game = Open();
        Lay(game, "Kaya; Spirits' Justice, Mine 2/2, Llanowar Elves, grave Dead 1/1, token Rhino 4/4 {4}{G}, their Foe 2/2");
        Buy(game, "Shadows' Verdict", "{3}{B}{B}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(1, game.State.Stack.Count(x => x.Kind == StackKind.Triggered));
        Tell(game, "Dead of Dead|Llanowar Elves|Mine");
        Settle(game);
        Shows(game, "Rhino 1/1, Rhino +Flying");
    }

    [Fact]
    public void Inspired_Skypainter_is_prepared_as_it_enters_and_once_for_tokens_that_hit_together()
    {
        var game = Ready("Inspired Skypainter // Maestro's Gift", "{U}{R}", "", later: "token Fake 1/1, token Sham 1/1");
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, Ids(game, "Fake|Sham"));
        game.Emit(new StepBegan(Step.CombatDamage, P0));
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
    }

    [Theory]
    [InlineData("Spellwild Ouphe", "Lightning Strike", "{R}")]
    [InlineData("Elderwood Scion", "Lightning Strike", "{R}")]
    [InlineData("Strong Back", "Pacifism", "{W}")]
    public void Spellwild_Ouphe_Elderwood_Scion_and_Strong_Back_make_what_is_aimed_there_cheaper_whatever_else_is_about(string card, string spell, string mana)
    {
        var game = Open(card == "Strong Back" ? "Pal" : "");
        Lay(game, "their Foe 2/9, Mine 2/9, Pal 2/9");
        var held = Put(game, spell, P0, Zone.Hand);
        Assert.False(MayPlay(game, held, mana));
        if (card == "Strong Back")
            Buy(game, card, "{2}{G}");
        else
            Lay(game, card);
        Lay(game, "their Late 2/2");
        var aim = card == "Strong Back" ? "Pal" : card;
        Tell(game, $"{aim} of {aim}");
        Assert.False(MayPlay(game, held, ""));
        Spend(game, held, mana);
        Shows(game, spell == "Pacifism" ? "Pacifism on:Pal" : "Foe damage=0, Mine damage=0");
    }
}
