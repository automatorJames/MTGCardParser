using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 032: spells and abilities with modes: charms, commands, confluences, entwine, escalate, and choices made as a permanent enters.</summary>
public sealed class Parcel032Tests : CardPlay
{
    /// <summary>
    /// Chooses the modes with <paramref name="modes"/>' words ("destroy|draw a card", or "entwine"), then for each choice of objects the names in the next part of
    /// <paramref name="aims"/> ("Foe|Mine;Rock"; "-" for none), and for the other options <paramref name="says"/>' ("Swamp;Island"); keeps what each was offered; the rest is <paramref name="rest"/>'s to say.
    /// </summary>
    sealed class Say(string modes, string aims, Do rest, string says) : IDecisionMaker
    {
        readonly List<string> _modes = [.. modes.Split('|', StringSplitOptions.RemoveEmptyEntries)];
        readonly Queue<string> _aims = new(aims.Split(';', StringSplitOptions.RemoveEmptyEntries));
        readonly int _wanted = modes.Split('|').Length;
        readonly Queue<string> _says = new(says.Split(';', StringSplitOptions.RemoveEmptyEntries));
        int _others;

        public Do Rest => rest;
        public List<string> Seen { get; } = [];
        public List<string> Offered { get; } = [];

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name.Split(" // ")[0] : "?";

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case YesNo { Prompt: "Choose another mode?" }:
                    return new DecisionResponse(Yes: ++_others < _wanted);
                case YesNo { Prompt: var asked } when asked.StartsWith("Pay entwine"):
                    return new DecisionResponse(Yes: modes == "entwine");
                case ChooseOne one when one.Prompt.StartsWith("Choose a mode"):
                    Offered.Add(string.Join(" / ", one.Options));
                    var wanted = _modes.FirstOrDefault(m => one.Options.Any(x => x.Contains(m, StringComparison.OrdinalIgnoreCase)));
                    Assert.True(wanted is not null, $"no mode \"{modes}\" among {Offered[^1]}");
                    _modes.Remove(wanted);
                    return DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(wanted, StringComparison.OrdinalIgnoreCase)));
                case ChooseOne one when _says.Count > 0 && one.Options.FindIndex(x => x.Contains(_says.Peek(), StringComparison.OrdinalIgnoreCase)) is >= 0 and var said:
                    _says.Dequeue();
                    return DecisionResponse.Choose(said);
                case ChooseTargets targets:
                    Seen.Add(string.Join("|", targets.Candidates.Select(x => NameOf(state, x)).Order(StringComparer.Ordinal)));
                    if (_aims.Count == 0)
                        return rest.Decide(state, decision);
                    var names = _aims.Dequeue().Split('|');
                    if (names is ["-"])
                        return DecisionResponse.Of(Array.Empty<TargetRef>());
                    var picked = names.Select(n => targets.Candidates.Cast<TargetRef?>().FirstOrDefault(x => NameOf(state, x.Value) == n)).ToList();
                    Assert.True(picked.All(x => x is not null), $"{string.Join("|", names)} not all among {Seen[^1]}");
                    return DecisionResponse.Of(picked.Select(x => x.Value));
                default:
                    return rest.Decide(state, decision);
            }
        }
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Say> _says = [];

    static Say Said(Game game) => _says.TryGetValue(game, out var say) ? say : null;

    static Game Open(string modes = "", string aims = "", Do me = null, Do them = null, string says = "")
    {
        var (say, other) = (new Say(modes, aims, me ?? new Do(), says), them ?? new Do());
        var game = Start(say, other);
        _says.Add(game, say);
        // A fight tells the attackers and blockers to the decision makers it finds here.
        _agents.Remove(game);
        _agents.Add(game, [say.Rest, other]);
        return game;
    }

    /// <summary>"Foe 3/3 Zombie white {3}" (a green 2/2 Bear unless said), "Rock is Artifact {2}", or a card of the corpus.</summary>
    static CardDefinition Card(string name)
    {
        if (Regex.Match(name, @"^(\S+) is ([\w-]+)(?: (\{\S+))?$") is { Success: true } thing)
            return Thing(thing.Groups[1].Value, thing.Groups[3].Success ? thing.Groups[3].Value : "{2}", thing.Groups[2].Value.Split('-'));
        if (Regex.Match(name, @"^(\S+) (\d+)/(\d+)(?: ([A-Z][\w-]+))?(?: (white|blue|black|red|green|gold|colorless))?(?: (\{\S+))?$") is not { Success: true } made)
            return Named(name);
        var cost = made.Groups[6].Success ? made.Groups[6].Value : made.Groups[5].Value switch { "white" => "{1}{W}", "blue" => "{1}{U}", "black" => "{1}{B}", "red" => "{1}{R}", "gold" => "{R}{G}", "colorless" => "{2}", _ => "{1}{G}" };
        return Cards.Vanilla(made.Groups[1].Value, cost, int.Parse(made.Groups[2].Value), int.Parse(made.Groups[3].Value), made.Groups[4].Success ? made.Groups[4].Value.Split('-') : ["Bear"]);
    }

    /// <summary>
    /// Puts down what is listed, in this order: "2 tapped Forest, their Foe 2/2, grave Shock, their hand Forest, exiled Opt, top Shock, grown Runt 1/1" (with a +1/+1
    /// counter), "worn Short Sword" (on the one before), "their casts Shock" (left on the stack).
    /// </summary>
    static ObjectId[] Lay(Game game, string board)
    {
        List<ObjectId> all = [];
        ObjectId host = default;
        foreach (var item in board.Split(", ", StringSplitOptions.RemoveEmptyEntries))
        {
            var (who, zone, times, tapped, grown, worn, casts, top, rest) = (P0, Zone.Battlefield, 1, false, 0, false, false, false, item);
            while (true)
            {
                var word = rest.Split(' ')[0];
                if (int.TryParse(word, out var number)) times = number;
                else if (word == "their") who = P1;
                else if (word == "grave") zone = Zone.Graveyard;
                else if (word == "exiled") zone = Zone.Exile;
                else if (word == "hand") zone = Zone.Hand;
                else if (word == "top") top = true;
                else if (word == "tapped") tapped = true;
                else if (word == "grown") grown++;
                else if (word == "worn") worn = true;
                else if (word == "casts") casts = true;
                else break;
                rest = rest[(word.Length + 1)..];
            }
            for (var i = 0; i < times; i++)
            {
                if (casts) { all.Add(Cast(game, Card(rest), who, settle: false)); continue; }
                if (top) { all.Add(Top(game, Card(rest), who)); continue; }
                var it = Put(game, Card(rest), who, zone);
                if (tapped) game.Emit(new Tapped(it));
                if (grown > 0) game.Emit(new CountersChanged(it, "+1/+1", grown));
                if (worn) game.Emit(new Attached(it, host));
                else host = it;
                all.Add(it);
            }
        }
        if (game.State.Stack.Count == 0) Settle(game);
        return [.. all];
    }

    static ObjectId Id(Game game, string name) => game.State.All.Where(x => x.Card.Name.Split(" // ")[0] == name || x.Card.Name.StartsWith(name + ",") || x.Card.Name.StartsWith(name + " ") || x.OriginalCard?.Name == name).OrderBy(x => x.Card.Name != name).ThenBy(x => x.Zone == Zone.Library).Select(x => (ObjectId?)x.Id).FirstOrDefault() ?? throw new InvalidOperationException($"no {name}");

    /// <summary>What <paramref name="item"/> says, as it is: "Foe grave", "Foe 3/3", "Foe x2" (+1/+1 counters), "Foe +Flying", "Foe tapped", "Foe theirs", "life 23", "their hand 2", "Saga lore=2", "Foe damage=1".</summary>
    static string AsItIs(Game game, string item)
    {
        if (item.StartsWith("aimed"))
            return $"aimed {Said(game).Seen.FirstOrDefault()}".TrimEnd();
        var at = item.LastIndexOf(' ');
        var (name, what) = (item[..at], item[(at + 1)..]);
        var who = name.StartsWith("their ") ? P1 : P0;
        switch (name.Replace("their ", ""))
        {
            case "life": return $"{name} {Life(game, who)}";
            case "hand": return $"{name} {Hand(game, who)}";
            case "library": return $"{name} {Library(game, who)}";
            case "tokens": return $"{name} {Tokens(game, who).Count}";
        }
        var id = Id(game, name);
        var it = game.State.Object(id);
        return name + " " + (what switch
        {
            _ when what.Contains('=') => what.Split('=')[0] is var kind && kind == "damage" ? $"damage={it.Damage}" : $"{kind}={Counters(game, id, kind)}",
            _ when Regex.IsMatch(what, @"^-?\d+/-?\d+$") => PT(game, id),
            _ when Regex.IsMatch(what, @"^x\d+$") => $"x{Counters(game, id)}",
            _ when what[0] is '+' or '-' => (Has(game, id, what[1..]) ? "+" : "-") + what[1..],
            "tapped" or "untapped" => it.Tapped ? "tapped" : "untapped",
            "mine" or "theirs" => it.Controller == P0 ? "mine" : "theirs",
            "top" or "bottom" => game.State.Player(it.Owner).Library is var cards && it.Zone != Zone.Library ? it.Zone.ToString() : cards[0] == id ? "top" : cards[^1] == id ? "bottom" : "within",
            _ => it.Zone switch { Zone.Graveyard => "grave", Zone.Battlefield => "field", var zone => zone.ToString().ToLowerInvariant() },
        });
    }

    static void Shows(Game game, string after)
    {
        var said = after.TrimEnd().Split(", ", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(string.Join(", ", said), string.Join(", ", said.Select(x => AsItIs(game, x))));
    }

    /// <summary>Casts a card from the hand for exactly this mana, all of which it takes.</summary>
    static ObjectId Buy(Game game, string name, string mana, bool settle = true)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        var offered = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && x.Alternative == -1);
        Assert.True(offered is not null, "not castable");
        game.Take(offered, P0);
        Assert.NotEqual(Zone.Hand, In(game, card));
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static Game Played(string card, string mana, string modes, string aims, string board, string after, Do me = null, Do them = null)
    {
        var game = Open(modes, aims, me, them);
        Lay(game, board);
        Buy(game, card, mana);
        Shows(game, after);
        return game;
    }

    static bool Castable(string card, string mana, string board, Do them = null)
    {
        var game = Open(them: them);
        Lay(game, board);
        return Castable(game, Put(game, card, P0, Zone.Hand), mana);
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

    static string Attacking(Game game) => string.Join("|", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));

    /// <summary>Whether a player may cast or play the card, wherever it is, with just this mana.</summary>
    static bool MayPlay(Game game, string card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        var id = Id(game, card);
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == id || x is PlayLand land && land.Card == id);
    }

    /// <summary>Casts or plays a card from where it is with just this mana, all of which it takes.</summary>
    static void PlayFrom(Game game, string card, string mana, PlayerId? by = null, bool settle = true)
    {
        Assert.True(MayPlay(game, card, mana, by), $"{card} can't be played for {mana}");
        var id = Id(game, card);
        game.Take(game.LegalActions(by ?? P0).First(x => x is CastSpell cast && cast.Card == id || x is PlayLand land && land.Card == id), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
    }

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    [Fact]
    public void Nexus_Mentality_moves_every_kind_of_counter()
    {
        var game = Open("move all", "Mine;Other");
        var mine = Lay(game, "grown grown Mine 2/2, Other 2/2, Rock is Artifact, Swamp, their Foe 2/2")[0];
        Count(game, mine, "charge", 3);
        Buy(game, "Nexus Mentality", "{3}{U}");
        Shows(game, "Mine x0, Mine charge=0, Mine 2/2, Other x2, Other charge=3, Other 4/4, Foe x0, hand 0");
        Assert.Equal(["Mine|Other|Rock", "Other|Rock"], Said(game).Seen);
    }

    [Theory]
    [InlineData("Mine", "Mine x0, Mine charge=0, Rock charge=1, hand 5")]
    [InlineData("Rock", "Mine x2, Mine charge=3, Rock charge=0, hand 1")]
    [InlineData("Other", "Mine x2, Mine charge=3, hand 0")]
    public void Nexus_Mentality_removes_counters_for_cards(string aims, string after)
    {
        var game = Open("remove all", aims);
        Lay(game, "Mine 2/2, Other 2/2, Rock is Artifact, their Foe 2/2");
        Count(game, Id(game, "Mine"), "+1/+1", 2); Count(game, Id(game, "Mine"), "charge", 3); Count(game, Id(game, "Rock"), "charge", 1);
        Buy(game, "Nexus Mentality", "{3}{U}");
        Shows(game, after);
        Assert.Equal("Mine|Other|Rock", Said(game).Seen[0]);
    }

    [Fact]
    public void Incite_War_makes_their_creatures_attack_this_turn()
    {
        var game = Open("attack this turn", "P1");
        Lay(game, "Mine 2/2");
        Next(game, P1);
        Lay(game, "their Foe 2/2, their tapped Worn 1/1, their Wall 0/3");
        Buy(game, "Incite War", "{2}{R}");
        Shows(game, "Mine -FirstStrike");
        Lay(game, "their Late 1/1");
        Until(game, Step.DeclareAttackers, "");
        Assert.Equal("Foe|Wall|Late", Attacking(game));
        game.Emit(new CombatEnded());
        Next(game, P0); Next(game, P1);
        Lay(game, "their Last 1/1");
        Until(game, Step.DeclareAttackers, "");
        Assert.Equal("", Attacking(game));
    }

    [Theory]
    [InlineData("gain first strike", "{2}{R}", "", "")]
    [InlineData("entwine", "{2}{R}{2}", "P1", "Foe")]
    public void Incite_War_gives_my_creatures_first_strike_and_entwined_does_both(string modes, string mana, string aims, string attacks)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 2/2");
        Next(game, P1);
        Lay(game, "their Foe 2/2");
        Buy(game, "Incite War", mana);
        Shows(game, "Mine +FirstStrike, Foe -FirstStrike");
        Until(game, Step.DeclareAttackers, "");
        Assert.Equal(attacks, Attacking(game));
        game.Emit(new CombatEnded());
        Next(game, P0);
        Shows(game, "Mine -FirstStrike");
    }

    [Theory]
    [InlineData(true, true, "hand 5, their hand 5, Opt grave, Theirs grave")]
    [InlineData(true, false, "hand 5, their hand 2, Opt grave, Theirs hand")]
    [InlineData(false, true, "hand 1, their hand 5, Opt hand, Theirs grave")]
    public void Will_of_the_Jeskai_lets_each_player_discard_for_five(bool mine, bool theirs, string after) =>
        Played("Will of the Jeskai", "{3}{R}", "discard their hand", "", "hand Opt, their hand Theirs 1/1, their hand Shock", after, new Do(yes: mine), new Do(yes: theirs));

    [Fact]
    public void Will_of_the_Jeskai_gives_spells_in_my_graveyard_flashback()
    {
        var game = Open("gains flashback", "P1");
        Lay(game, "grave Shock, grave Divination, grave Bear 2/2, their grave Opt");
        Buy(game, "Will of the Jeskai", "{3}{R}");
        Assert.False(MayPlay(game, "Shock", "{1}"));
        Assert.False(MayPlay(game, "Bear", "{1}{G}{G}"));
        Assert.False(MayPlay(game, "Opt", "{U}"));
        Assert.False(MayPlay(game, "Will of the Jeskai", "{3}{R}"));
        PlayFrom(game, "Shock", "{R}");
        Shows(game, "Shock exile, their life 18");
        PlayFrom(game, "Divination", "{2}{U}");
        Shows(game, "Divination exile, hand 2");
    }

    [Fact]
    public void Will_of_the_Jeskai_gives_flashback_for_the_turn()
    {
        var game = Played("Will of the Jeskai", "{3}{R}", "gains flashback", "", "grave Shock", "Shock grave");
        Lay(game, "grave Opt");
        Assert.False(MayPlay(game, "Opt", "{U}"));
        Next(game, P1);
        Assert.False(MayPlay(game, "Shock", "{R}"));
    }

    [Theory]
    [InlineData("counter target", "Shock", "life 20, their life 20, Shock grave")]
    [InlineData("you may choose new targets for target spell", "Shock;P1", "life 20, their life 18")]
    [InlineData("copy target", "Shock;P1", "life 18, their life 18")]
    public void Insidious_Will_counters_turns_or_copies_a_spell(string modes, string aims, string after)
    {
        var game = Open(modes, aims, them: new Do("P0"));
        Lay(game, "their casts Shock");
        Buy(game, "Insidious Will", "{2}{U}{U}");
        Shows(game, after);
    }

    [Fact]
    public void Insidious_Will_copies_a_spell_without_targets_but_no_creature_spell()
    {
        var game = Open("copy target", "Divination");
        Next(game, P1);
        Lay(game, "their casts Divination");
        Buy(game, "Insidious Will", "{2}{U}{U}");
        Shows(game, "hand 2, their hand 2");
        game = Open("counter target", "Foe");
        Next(game, P1);
        Lay(game, "their casts Foe 2/2");
        Buy(game, "Insidious Will", "{2}{U}{U}");
        Shows(game, "Foe grave");
        Assert.DoesNotContain("copy", Said(game).Offered[0]);
    }

    [Theory]
    [InlineData("from your hand", "Swamp", "Swamp field, Swamp tapped, Island grave")]
    [InlineData("from your graveyard", "Island", "Swamp hand, Island field, Island tapped")]
    [InlineData("from your hand", "no", "Swamp hand, Island grave")]
    public void Scaretiller_brings_a_land_whenever_it_becomes_tapped(string modes, string aims, string after)
    {
        var game = Open(modes, me: new Do(yes: aims != "no"));
        Lay(game, "hand Swamp, hand Opt, grave Island, their grave Plains, grave Shock");
        var it = Buy(game, "Scaretiller", "{4}");
        Assert.Equal("1/4 Colorless Artifact Creature Scarecrow", Looks(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Until(game, Step.DeclareAttackers, "Scaretiller");
        Shows(game, after);
    }

    [Fact]
    public void Scaretiller_is_triggered_each_time_it_is_tapped_and_only_then()
    {
        var game = Open("from your graveyard|from your graveyard", "Island;Mountain");
        var it = Put(game, "Scaretiller");
        Lay(game, "grave Island, grave Mountain, hand Swamp, Mine 1/1");
        game.Emit(new Tapped(Id(game, "Mine"))); Settle(game);
        Shows(game, "Island grave");
        game.Emit(new Tapped(it)); Settle(game);
        Shows(game, "Island field, Mountain grave");
        game.Emit(new Untapped(it)); Settle(game);
        Shows(game, "Mountain grave");
        game.Emit(new Tapped(it)); Settle(game);
        Shows(game, "Mountain field");
    }

    [Theory]
    [InlineData("from your hand", "Held", "Held field, Dead grave")]
    [InlineData("from your graveyard", "Dead", "Held hand, Dead field")]
    public void Triassic_Egg_hatches_after_two_counters(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "hand Held 7/7, hand Opt, grave Dead 6/6, grave Shock, their grave Theirs 1/1");
        var egg = Buy(game, "Triassic Egg", "{4}");
        Pay(game, egg, "{3}{T}");
        Assert.Equal(1, Counters(game, egg, "hatchling"));
        Assert.False(Offered(game, egg, "", "sacrifice"));
        game.Emit(new Untapped(egg));
        Pay(game, egg, "{3}{T}");
        Assert.True(Tapped(game, egg));
        Pay(game, egg, "", "sacrifice");
        Shows(game, $"{after}, Triassic Egg grave, Shock grave, Theirs grave");
    }

    [Theory]
    [InlineData("lose 1 life|1 damage|land card", "Swamp", "hand 1, life 19, Small grave, Foe damage=1, Mine damage=0, Jace loyalty=2, Swamp field, Swamp tapped, Island grave")]
    [InlineData("land card|land card|1 damage", "Swamp;Island", "hand 0, life 20, Swamp field, Island field, Island tapped, Small grave, Foe damage=1")]
    [InlineData("1 damage|1 damage|1 damage", "", "Foe grave, Mine damage=0, Jace grave, Garruk loyalty=3, their life 20")]
    [InlineData("lose 1 life|lose 1 life|lose 1 life", "", "hand 4, life 17, Small field")]
    public void Riveteers_Confluence_does_three_things(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "hand Swamp, grave Island, grave Shock, Mine 2/2, their Small 1/1, their Foe 3/3, their Jace Beleren, Garruk Wildspeaker");
        Count(game, Id(game, "Jace"), "loyalty", 3 - Loyalty(game, Id(game, "Jace")));
        Count(game, Id(game, "Garruk"), "loyalty", 3 - Loyalty(game, Id(game, "Garruk")));
        Buy(game, "Riveteers Confluence", "{2}{B}{R}{G}");
        Shows(game, after);
        if (modes.StartsWith("land"))
            Assert.Equal(["Island|Swamp"], Said(game).Seen);
    }

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    [Theory]
    [InlineData("finality", "Crow", "Crow field, Crow finality=1, Crane hand, hand 1, Kastral x0")]
    [InlineData("finality", "Crane", "Crow grave, Crane field, Crane finality=1, hand 0")]
    [InlineData("finality", "no", "Crow grave, Crane hand, hand 1")]
    [InlineData("counter on each bird", "", "Kastral x1, Kastral 5/6, Chick x1, Home x1, Mine x0, Foe x0, hand 1")]
    [InlineData("draw a card", "", "hand 2, Kastral x0")]
    public void Kastral_does_one_of_three_once_for_the_birds_that_hit(string modes, string aims, string after)
    {
        var game = Open(modes, aims == "no" ? "" : aims, new Do(yes: aims != "no"));
        Lay(game, "grave Crow 1/1 Bird, grave Dog 1/1 Dog, hand Crane 3/3 Bird, Chick 1/1 Bird, Home 1/1 Bird, Mine 1/1, their Foe 1/1 Bird, their grave Theirs 1/1 Bird");
        var it = Buy(game, "Kastral, the Windcrested", "{3}{W}{U}");
        Assert.Equal(("4/5 White Blue Creature Bird Scout", true), (Looks(game, it), Has(game, it, "Flying")));
        game.Emit(new SummoningSicknessCleared(P0));
        Fights(game, "Mine");
        Assert.Empty(Said(game).Offered);
        Combat(game, Step.Main2, []);
        foreach (var id in Ids(game, "Mine")) game.Emit(new Untapped(id));
        Fights(game, "Kastral|Chick|Mine");
        Assert.Single(Said(game).Offered);
        Shows(game, after);
        if (aims.StartsWith('C'))
            Assert.Equal("Crane|Crow", Said(game).Seen[0]);
        if (aims == "Crow")
        {
            Dies(game, Id(game, "Crow"));
            Shows(game, "Crow exile");
        }
    }

    [Theory]
    [InlineData("sacrifice", "Swamp", true, "Swamp grave, hand 2, Cheap field, life 20", "Cheap|Dear|Foe|Mine|Swamp")]
    [InlineData("sacrifice", "", false, "Swamp field, Mine field, hand 0", "Cheap|Dear|Foe|Mine|Swamp")]
    [InlineData("gain 5 life", "", true, "life 25, hand 0, Mine field", "")]
    [InlineData("destroy target", "Foe", true, "Foe grave, hand 0, Dear field", "Cheap|Foe|Mine")]
    public void Witherbloom_Charm_gives_up_a_permanent_gains_life_or_destroys(string modes, string aims, bool yes, string after, string among)
    {
        var game = Played("Witherbloom Charm", "{B}{G}", modes, aims, "Mine 2/2, Swamp, their Cheap is Artifact {2}, their Dear is Artifact {3}, their Foe 2/2", after, new Do(yes: yes));
        if (modes == "destroy target")
            Assert.Equal(among, Said(game).Seen[0]);
        else if (aims != "")
            Assert.Equal("Mine|Swamp", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("returns a permanent", "Plains", "Plains hand, Lent field, Foe field, their hand 2, hand 0")]
    [InlineData("returns a permanent", "Lent", "Lent hand, Plains field, Foe field, their hand 1, hand 1")]
    [InlineData("discards a card", "Opt", "Opt grave, Plains field, their hand 0, hand 0")]
    public void Blizzard_Specter_has_them_return_a_permanent_or_discard(string modes, string gives, string after)
    {
        var game = Open(modes, them: new Do(gives));
        Lay(game, "Lent 1/1, their Foe 2/2, their Plains, their hand Opt");
        game.Emit(new ControlChanged(Id(game, "Lent"), P1));
        var it = Buy(game, "Blizzard Specter", "{2}{U}{B}");
        Assert.Equal(("2/3 Blue Black Creature Specter", true), (Looks(game, it), Has(game, it, "Flying")));
        Hit(game, it, P1, 1, combat: false);
        Shows(game, "Opt hand, Plains field");
        game.Emit(new SummoningSicknessCleared(P0));
        Fights(game, "Blizzard Specter");
        Shows(game, after);
    }

    [Theory]
    [InlineData("target nonland permanent", "Foe", "bottom", "Foe bottom, their library 41")]
    [InlineData("target nonland permanent", "Foe", "top", "Foe top, their library 41")]
    public void Riverwalk_Technique_lets_the_owner_choose_top_or_bottom(string modes, string aims, string says, string after)
    {
        var game = Open(modes, aims, new Do(yes: says != "top"), new Do(yes: says == "top"));
        Lay(game, "Mine 2/2, Swamp, their Foe 2/2, their Plains");
        game.Emit(new ControlChanged(Id(game, "Foe"), P0));
        Buy(game, "Riverwalk Technique", "{3}{U}");
        Shows(game, $"{after}, aimed Foe|Mine");
    }

    [Theory]
    [InlineData("Divination", "Divination", "Divination grave, their hand 0, Mine field", 1)]
    [InlineData("Foe 2/2", "Mine", "Foe field, Mine library", 0)]
    public void Riverwalk_Technique_counters_a_noncreature_spell(string spell, string aims, string after, int asked)
    {
        var game = Open("counter", aims);
        Next(game, P1);
        Lay(game, "Mine 2/2, their casts " + spell);
        Buy(game, "Riverwalk Technique", "{3}{U}");
        Shows(game, after);
        Assert.Equal(asked, Said(game).Offered.Count);
    }

    [Theory]
    [InlineData("exiles two cards", "P1", "Opt exile, Shock exile, Divination hand, their hand 1, Foe x2")]
    [InlineData("remove all counters", "Foe", "Opt hand, Foe x0, Foe stun=0, Foe 2/2, Mine x1")]
    [InlineData("exiles two cards|remove all counters", "P1;Foe", "Opt exile, Shock exile, Foe x0, Foe stun=0, Mine x1")]
    public void Perfect_Intimidation_takes_two_cards_and_counters(string modes, string aims, string after)
    {
        var game = Open(modes, aims, them: new Do("Opt|Shock"));
        Lay(game, "grown Mine 2/2, their Foe 2/2, their hand Divination, their hand Shock, their hand Opt");
        Count(game, Id(game, "Foe"), "+1/+1", 2); Count(game, Id(game, "Foe"), "stun", 1);
        Buy(game, "Perfect Intimidation", "{3}{B}");
        Shows(game, after);
        Assert.Equal(modes.StartsWith("exiles") ? "P1" : "Foe|Mine", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("a creature", "Small", "Small exile, Foe field, Shrine field, Mine field")]
    [InlineData("an enchantment", "Shrine", "Shrine exile, Spirit field, Foe field")]
    [InlineData("an enchantment", "Spirit", "Spirit exile, Shrine field, Foe field")]
    public void Debt_to_the_Kami_has_them_exile_one_of_their_choice(string modes, string gives, string after)
    {
        var game = Open(modes, "P1", them: new Do(gives));
        Lay(game, "Mine 2/2, their Foe 2/2, their Small 1/1, their Shrine is Enchantment, their Spirit is Enchantment-Creature, their Plains");
        Buy(game, "Debt to the Kami", "{2}{B}");
        Shows(game, $"{after}, Plains field, aimed P1");
    }

    [Theory]
    [InlineData("owner's hand|+1/+1 counters", "Foe;Mine", "Foe hand, Mine x2, Theirs grave")]
    [InlineData("owner's hand|+1/+1 counters", "Jace Beleren;Mine", "Jace hand, Mine 4/4")]
    [InlineData("+1/+1 counters|shuffles up to three", "Mine;P1;Theirs|Shock", "Mine x2, Theirs library, Shock library, Opt grave, Own grave, their library 42")]
    [InlineData("+1/+1 counters|shuffles up to three", "Mine;P0;Own", "Own library, Theirs grave, library 41")]
    public void Quandrix_Command_does_two_of_four(string modes, string aims, string after)
    {
        var game = Played("Quandrix Command", "{1}{G}{U}", modes, aims, "Mine 2/2, their Foe 2/2, their Jace Beleren, their grave Theirs 1/1, their grave Shock, their grave Opt, their grave Divination, grave Own 1/1", after);
        if (aims.Contains(";P"))
            Assert.Equal(aims.Contains("P1") ? "Divination|Opt|Shock|Theirs" : "Own", Said(game).Seen[2]);
    }

    [Theory]
    [InlineData("Rock is Artifact", "Rock")]
    [InlineData("Shrine is Enchantment", "Shrine")]
    public void Quandrix_Command_counters_an_artifact_or_enchantment_spell(string spell, string name)
    {
        var game = Open("counter target|+1/+1 counters", name + ";Mine");
        Next(game, P1);
        Lay(game, "Mine 2/2, their casts " + spell);
        Buy(game, "Quandrix Command", "{1}{G}{U}");
        Shows(game, $"{name} grave, Mine x2");
        game = Open("owner's hand|+1/+1 counters", "Mine;Mine");
        Next(game, P1);
        Lay(game, "Mine 2/2, their casts Divination");
        Buy(game, "Quandrix Command", "{1}{G}{U}");
        Assert.DoesNotContain("counter target", Said(game).Offered[0]);
    }

    [Theory]
    [InlineData("{5}{U}{U}", "shuffles their hand", "hand 0, their hand 0, library 42, their library 42, Opt library, Own library, Theirs library")]
    [InlineData("{5}{U}{U}", "draws seven", "hand 8, their hand 8, library 33, their library 33, Own grave")]
    [InlineData("{5}{U}{U}{2}", "entwine", "hand 7, their hand 7, library 35, their library 35")]
    public void Temporal_Cascade_shuffles_away_and_draws_seven(string mana, string modes, string after) =>
        Played("Temporal Cascade", mana, modes, "", "hand Opt, grave Own 1/1, their hand Shock, their grave Theirs 1/1", after + ", Temporal Cascade grave");

    [Fact]
    public void You_Look_Upon_the_Tarrasque_prevents_the_combat_damage_to_my_side()
    {
        var game = Open("prevent all combat damage");
        Lay(game, "Mine 2/2");
        Next(game, P1);
        Lay(game, "their Foe 3/3, their Free 4/4");
        Buy(game, "You Look Upon the Tarrasque", "{4}{G}");
        Fights(game, "Foe|Free", "Mine>Foe");
        Shows(game, "life 20, Mine field, Mine damage=0, Foe damage=2");
        Hit(game, Id(game, "Foe"), P0, 1, combat: false);
        Shows(game, "life 19");
        Next(game, P0); Next(game, P1);
        game.Emit(new Untapped(Id(game, "Free")));
        Fights(game, "Free");
        Shows(game, "life 15");
    }

    [Fact]
    public void You_Look_Upon_the_Tarrasque_draws_every_block()
    {
        var game = Open("gets +5/+5", "Mine");
        Lay(game, "Mine 2/2, Other 2/2, their Foe 3/3, their Small 1/1, their tapped Worn 2/2");
        Buy(game, "You Look Upon the Tarrasque", "{4}{G}");
        Shows(game, "Mine 7/7, Mine +Indestructible, Other 2/2, aimed Foe|Mine|Other|Small|Worn");
        Until(game, Step.DeclareBlockers, "Mine|Other");
        Assert.Equal("Foe|Small", string.Join("|", game.State.Battlefield.Where(x => x.Blocks(Id(game, "Mine"))).Select(x => x.Card.Name)));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine 2/2, Mine -Indestructible");
    }

    [Theory]
    [InlineData("destroy target", "Karplusan Forest", "Karplusan Forest grave, Plains field, tokens 0, aimed Karplusan Forest")]
    [InlineData("saproling", "", "tokens 3, Plains field")]
    public void Riths_Charm_destroys_a_land_or_makes_saprolings(string modes, string aims, string after)
    {
        var game = Played("Rith's Charm", "{R}{G}{W}", modes, aims, "Swamp, their Plains, their Karplusan Forest", after);
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Green Creature Saproling", Looks(game, x.Id)));
    }

    [Fact]
    public void Riths_Charm_prevents_all_damage_of_one_source_this_turn()
    {
        var game = Open("prevent all damage", "Foe");
        Lay(game, "Mine 5/5, their Foe 2/2, their Other 2/2");
        Buy(game, "Rith's Charm", "{R}{G}{W}");
        var (foe, other, mine) = (Id(game, "Foe"), Id(game, "Other"), Id(game, "Mine"));
        Hit(game, foe, P0, 2); Hit(game, foe, mine, 2); Hit(game, foe, P1, 2, combat: false);
        Shows(game, "life 20, Mine damage=0, their life 20");
        Hit(game, other, P0, 2); Hit(game, mine, foe, 1);
        Shows(game, "life 18, Foe damage=1");
        Next(game, P1);
        Hit(game, foe, P0, 2);
        Shows(game, "life 16");
    }

    [Fact]
    public void Akromas_Will_sends_my_creatures_flying()
    {
        var game = Played("Akroma's Will", "{3}{W}", "gain flying", "", "Mine 2/2, their Foe 2/2", "Mine +Flying, Mine +Vigilance, Mine +DoubleStrike, Mine -Lifelink, Foe -Flying");
        Fights(game, "Mine");
        Shows(game, "their life 16, Mine untapped");
        Next(game, P1);
        Shows(game, "Mine -Flying");
    }

    [Fact]
    public void Akromas_Will_shields_my_creatures_from_every_color()
    {
        var game = Open("lifelink", them: new Do("Mine|P1"));
        Lay(game, "Mine 2/2, their Foe 2/2 Bear red, their Golem 3/3 Golem colorless, their Gold 1/1 Bear gold");
        Buy(game, "Akroma's Will", "{3}{W}");
        Shows(game, "Mine +Lifelink, Mine +Indestructible, Mine -Flying, Foe -Lifelink");
        var mine = Id(game, "Mine");
        Hit(game, Id(game, "Foe"), mine, 1); Hit(game, Id(game, "Gold"), mine, 1);
        Shows(game, "Mine damage=0");
        Cast(game, "Shock", P1);
        Shows(game, "Mine damage=0, their life 18");
        Until(game, Step.DeclareBlockers, "Mine", "Foe>Mine");
        Assert.False(game.State.Object(Id(game, "Foe")).Blocks(mine));
        Combat(game, Step.DeclareBlockers, Ids(game, "Mine"), Blocks(game, "Golem>Mine"));
        Assert.True(game.State.Object(Id(game, "Golem")).Blocks(mine));
        Combat(game, Step.CombatDamage, Ids(game, "Mine"));
        Shows(game, "Mine field, Mine damage=3, life 22");
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine -Lifelink, Mine -Indestructible");
        Hit(game, Id(game, "Foe"), mine, 1);
        Shows(game, "Mine damage=1");
    }

    [Theory]
    [InlineData("{2}{R}", "trample", "P0", "Mine +Trample, Foe -Trample, Foe field, Small field")]
    [InlineData("{2}{R}", "2 damage", "Foe", "Foe damage=2, Small damage=0, Mine -Trample")]
    [InlineData("{2}{R}", "1 damage", "P1", "Foe damage=1, Small grave, Mine damage=0")]
    [InlineData("{2}{R}{1}", "trample|1 damage", "P1;P1", "Mine -Trample, Foe +Trample, Foe damage=1, Small grave")]
    [InlineData("{2}{R}{1}{1}", "trample|2 damage|1 damage", "P0;Foe;P1", "Mine +Trample, Foe grave, Small grave, Mine field")]
    public void Savage_Alliance_escalates(string mana, string modes, string aims, string after)
    {
        var game = Played("Savage Alliance", mana, modes, aims, "Mine 2/2, their Foe 3/3, their Small 1/1", after);
        if (modes == "1 damage")
            Assert.Equal("P1", Said(game).Seen[0]);
        Next(game, P1);
        Shows(game, "Mine -Trample");
    }

    [Theory]
    [InlineData("untap target", "Swamp", "Swamp untapped, Bird +Flying")]
    [InlineData("non-aura", "Shrine", "Shrine grave, Bird +Flying")]
    [InlineData("loses flying", "Bird", "Bird -Flying, Shrine field, Swamp tapped")]
    public void Emerald_Charm_untaps_destroys_or_grounds(string modes, string aims, string after)
    {
        var game = Played("Emerald Charm", "{G}", modes, aims, "tapped Swamp, their Bird 2/2, worn Flight, their Shrine is Enchantment", after);
        if (modes == "non-aura")
            Assert.Equal("Shrine", Said(game).Seen[0]);
        Next(game, P1);
        Shows(game, "Bird +Flying");
    }

    [Theory]
    [InlineData("monk", "", "tokens 2, Big field")]
    [InlineData("+2/+2", "Mine|Other", "Mine 4/4, Other 4/4, Third 2/2")]
    [InlineData("+2/+2", "Mine", "Mine 4/4, Other 2/2, Third 2/2")]
    [InlineData("destroy target", "Big", "Big grave, aimed Big")]
    public void Rally_the_Monastery_costs_two_less_after_another_spell(string modes, string aims, string after)
    {
        const string Board = "Mine 2/2, Other 2/2, Third 2/2, their Big 4/4, their Foe 3/3";
        Assert.False(Castable("Rally the Monastery", "{1}{W}", Board));
        Played("Rally the Monastery", "{3}{W}", modes, aims, Board, after);
        var game = Open(modes, aims);
        Lay(game, Board);
        Cast(game, "Opt", P1);
        Assert.False(Castable(game, Put(game, "Rally the Monastery", P0, Zone.Hand), "{1}{W}"));
        Cast(game, "Divination");
        Buy(game, "Rally the Monastery", "{1}{W}");
        Shows(game, after);
        if (modes == "+2/+2")
            Assert.Equal("Mine|Other|Third", Said(game).Seen[0]);
        Assert.All(Tokens(game), x => Assert.Equal(("1/1 White Creature Monk", true), (Looks(game, x.Id), Has(game, x.Id, "Prowess"))));
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Fact]
    public void Seize_Opportunity_exiles_two_cards_to_play_until_my_next_turn_ends()
    {
        var game = Open("exile the top two");
        Lay(game, "top Third 1/1, top Swamp, top Shock");
        Buy(game, "Seize Opportunity", "{2}{R}");
        Shows(game, "Shock exile, Swamp exile, Third top");
        PlayFrom(game, "Swamp", "");
        Shows(game, "Swamp field");
        Next(game, P1); Next(game, P0);
        Assert.True(MayPlay(game, "Shock", "{R}"));
        Assert.False(MayPlay(game, "Shock", "{1}"));
        Next(game, P1);
        Assert.False(MayPlay(game, "Shock", "{R}"));
    }

    [Theory]
    [InlineData("Mine|Foe", "Mine 4/3, Foe 4/3, Other 2/2")]
    [InlineData("Mine", "Mine 4/3, Foe 2/2")]
    [InlineData("-", "Mine 2/2, Foe 2/2")]
    public void Seize_Opportunity_lifts_up_to_two(string aims, string after)
    {
        var game = Played("Seize Opportunity", "{2}{R}", "up to two target", aims, "Mine 2/2, Other 2/2, their Foe 2/2", after);
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Theory]
    [InlineData("lore counter on each", "History of Benalia", "History lore=2, tokens 2, Chong 3/3")]
    [InlineData("lore counter on each", "-", "History lore=1, tokens 1")]
    [InlineData("+1/+0", "", "History lore=1, Chong 4/3, Mine 3/2, Foe 2/2, tokens 1")]
    public void Chong_and_Lily_tell_sagas_or_lift_by_their_lore(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "History of Benalia, Mine 2/2, Shrine is Enchantment, their Foe 2/2");
        var it = Buy(game, "Chong and Lily, Nomads", "{3}{R}");
        Assert.Equal("3/3 Red Creature Ally Bard Human", Looks(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Until(game, Step.DeclareAttackers, "Mine");
        Assert.Empty(Said(game).Offered);
        game.Emit(new CombatEnded());
        Until(game, Step.DeclareAttackers, "Chong");
        Shows(game, after);
        if (aims != "")
            Assert.Equal("History of Benalia", Said(game).Seen[0]);
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Chong 3/3");
    }

    [Fact]
    public void Chong_and_Lily_count_lore_over_all_my_sagas_and_trigger_once_for_two_bards()
    {
        var game = Open("+1/+0");
        Lay(game, "History of Benalia, The Binding of the Titans, their History of Benalia");
        var it = Put(game, "Chong and Lily, Nomads");
        Lay(game, "Bard 1/1 Bard");
        Count(game, Id(game, "The Binding of the Titans"), "lore", 1);
        Until(game, Step.DeclareAttackers, "Chong|Bard");
        Assert.Single(Said(game).Offered);
        Assert.Equal(("6/3", "4/1"), (PT(game, it), PT(game, Id(game, "Bard"))));
    }

    [Theory]
    [InlineData("rabbit", "tokens 1, Mine 2/2, their life 17, Home 2/2")]
    [InlineData("get +1/+1", "tokens 0, Mine 3/3, Home 2/2, Warren 4/4, their life 17")]
    public void Warren_Warleader_brings_a_rabbit_or_lifts_the_attackers(string modes, string after)
    {
        var game = Open(modes, me: new Do(no: "offspring"));
        Lay(game, "Mine 2/2, Home 2/2");
        var it = Buy(game, "Warren Warleader", "{2}{W}{W}");
        Assert.Equal("4/4 White Creature Knight Rabbit", Looks(game, it));
        Until(game, Step.CombatDamage, "Mine");
        Assert.Single(Said(game).Offered);
        Shows(game, after);
        Assert.All(Tokens(game), x => Assert.Equal(("1/1 White Creature Rabbit", true, true), (Looks(game, x.Id), x.Tapped, x.Attacking)));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Fact]
    public void Warren_Warleader_has_offspring()
    {
        var game = Open();
        Buy(game, "Warren Warleader", "{2}{W}{W}{2}");
        Assert.Equal("1/1 White Creature Knight Rabbit", Made(game));
        Assert.Equal("Warren Warleader", Tokens(game)[0].Card.Name);
    }

    [Theory]
    [InlineData("destroy target aura", "Flight", "Flight grave, Bird -Flying", "Flight")]
    [InlineData("+2/+2", "Soldier", "Soldier 3/3, Bird 2/2, Flight field", "Enemy|Soldier")]
    [InlineData("vigilance", "", "Soldier +Vigilance, Bird +Vigilance, Enemy -Vigilance", "")]
    public void Piety_Charm_does_one_of_three(string modes, string aims, string after, string among)
    {
        var game = Played("Piety Charm", "{W}", modes, aims, "Bird 2/2, worn Flight, Soldier 1/1 Human-Soldier, their Enemy 1/1 Soldier, their Plains, worn Wild Growth, their Shrine is Enchantment", $"{after}, aimed {among}");
        Next(game, P1);
        Shows(game, "Soldier 1/1, Soldier -Vigilance");
    }

    [Theory]
    [InlineData("mutant", "P1", "tokens 0, their tokens 1, Mine x0")]
    [InlineData("each other creature", "P0", "Mine x1, Other x1, Foe x0, Splinter x0, tokens 0")]
    [InlineData("each other creature", "P1", "Mine x0, Foe x1, Splinter x0")]
    [InlineData("mutant|each other creature", "P0;P1", "tokens 1, Foe x1, Mine x0")]
    [InlineData("mutant|each other creature", "P1;P0", "their tokens 1, Foe x0, Mine x1, Splinter x0")]
    public void Splinter_and_Leo_give_each_player_something_else(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 2/2, Other 1/1, their Foe 2/2");
        var it = Buy(game, "Splinter & Leo, Father & Son", "{2}{W}");
        Shows(game, after);
        Assert.Equal("2/2 White Creature Mutant Ninja Rat Turtle", Looks(game, it));
        Assert.All(Tokens(game).Concat(Tokens(game, P1)), x => Assert.Equal("2/2 Red Creature Mutant", Looks(game, x.Id)));
        if (modes.Contains('|'))
            Assert.Equal(["P0|P1", aims.Split(';')[1]], Said(game).Seen);
    }

    [Theory]
    [InlineData("power 4", "Big", "Big grave, Shrine field, Mine x0, Mine untapped, Other untapped", 0)]
    [InlineData("target enchantment", "Shrine", "Shrine grave, Big field", 0)]
    [InlineData("counter on each", "P1", "Mine x0, Big x1, Foe x1", 0)]
    [InlineData("power 4|counter on each", "Big;P0", "Big grave, Mine x1, Other x1, Foe x0", 1)]
    [InlineData("power 4|target enchantment|counter on each", "Big;Shrine;P0", "Big grave, Shrine grave, Mine x1, Mine tapped, Other tapped", 2)]
    public void Collective_Effort_escalates_by_tapping_creatures(string modes, string aims, string after, int tapped)
    {
        var game = Open(modes, aims, new Do("Mine|Other"));
        Lay(game, "Mine 2/2, Other 1/1, their Big 4/4, their Foe 3/3, their Shrine is Enchantment");
        Buy(game, "Collective Effort", "{1}{W}{W}");
        Shows(game, after);
        Assert.Equal(tapped, Ids(game, "Mine|Other").Count(x => Tapped(game, x)));
    }

    [Theory]
    [InlineData("wall", "", "tokens 1, Hero x0")]
    [InlineData("each other hero", "", "Hero x1, Doctor x0, Mine x0, Enemy x0")]
    [InlineData("target enchantment", "Shrine", "Shrine grave, Hero x0")]
    public void Doctor_Spectrum_enters_with_one_of_three(string modes, string aims, string after)
    {
        var game = Played("Doctor Spectrum", "{3}{W}{W}", modes, aims, "Hero 2/2 Human-Hero, Mine 2/2, their Enemy 2/2 Hero, their Shrine is Enchantment", after);
        var it = Id(game, "Doctor Spectrum");
        Assert.Equal(("3/3 White Creature Hero Human", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.All(Tokens(game), x => Assert.Equal(("0/4 Colorless Creature Wall", true), (Looks(game, x.Id), Has(game, x.Id, "Defender"))));
    }

    [Theory]
    [InlineData("another target", "Foe;Mine", "Foe x1, Mine x1, Galadriel x0, tokens 0")]
    [InlineData("food|treasure", "", "tokens 2, Foe x0")]
    public void Galadriel_gives_as_she_enters_and_as_she_attacks(string modes, string aims, string after)
    {
        var game = Open(modes.Contains('|') ? modes : modes + "|" + modes, aims);
        Lay(game, "Mine 2/2, their Foe 2/2");
        var it = Buy(game, "Galadriel, Gift-Giver", "{3}{G}{G}");
        Assert.Equal("4/4 Green Creature Elf Noble", Looks(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Until(game, Step.DeclareAttackers, "Galadriel");
        Shows(game, after);
        if (aims != "")
            Assert.Equal("Foe|Mine", Said(game).Seen[0]);
        else
            Assert.Equal("Food Treasure", string.Join(" ", Tokens(game).Select(x => x.Card.Name).Order()));
    }

    [Theory]
    [InlineData("untap target land", "Swamp", "Swamp untapped, Mine x0")]
    [InlineData("can't block", "Foe", "Swamp tapped, Mine x0")]
    [InlineData("+1/+1 counter", "", "Mine x1, Mine 3/3, Other x0")]
    public void Lost_Jitte_charges_and_does_one_of_three(string modes, string aims, string after)
    {
        var game = Open(modes, "Mine" + (aims == "" ? "" : ";" + aims));
        Lay(game, "tapped Swamp, Mine 2/2, Other 2/2, their Foe 2/2");
        var jitte = Buy(game, "Lost Jitte", "{1}");
        Assert.False(Offered(game, jitte, "", "counter"));
        Pay(game, jitte, "{1}", "equip");
        Hit(game, Id(game, "Other"), P1, 1); Hit(game, Id(game, "Mine"), P1, 1, combat: false);
        Assert.Equal(0, Counters(game, jitte, "charge"));
        Fights(game, "Mine");
        Assert.Equal(1, Counters(game, jitte, "charge"));
        Combat(game, Step.Main2, []);
        Pay(game, jitte, "", "remove a charge counter");
        Assert.Equal(0, Counters(game, jitte, "charge"));
        Shows(game, after);
        Until(game, Step.DeclareBlockers, "Other", "Foe>Other");
        Assert.Equal(aims != "Foe", game.State.Object(Id(game, "Foe")).Blocks(Id(game, "Other")));
    }

    [Theory]
    [InlineData("+1/+1 counter", "Golem", "Golem x1, Rock charge=0, Mine x0", "Golem|Theirs")]
    [InlineData("charge counter", "Rock", "Rock charge=1, Golem x0", "Energy Chamber|Relic|Rock")]
    public void Energy_Chamber_feeds_an_artifact_each_upkeep(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        Lay(game, "Golem is Artifact-Creature, Rock is Artifact, Mine 2/2, their Theirs is Artifact-Creature, their Relic is Artifact");
        Buy(game, "Energy Chamber", "{2}");
        Next(game, P1, Step.Upkeep);
        Assert.Empty(Said(game).Offered);
        Next(game, P0, Step.Upkeep);
        Shows(game, $"{after}, aimed {among}");
    }

    [Theory]
    [InlineData("artifact or enchantment|gains 5 life", "Relic;P0", "Relic grave, life 25, tokens 0, Mine shield=0")]
    [InlineData("rhino|shield counter", "Mine", "tokens 1, Mine shield=1, Other shield=0, life 20")]
    public void Titan_of_Industry_does_two_of_four(string modes, string aims, string after)
    {
        var game = Played("Titan of Industry", "{4}{G}{G}{G}", modes, aims, "Mine 2/2, Other 2/2, their Relic is Artifact, their Foe 2/2", after);
        var it = Id(game, "Titan of Industry");
        Assert.Equal(("7/7 Green Creature Elemental", true, true), (Looks(game, it), Has(game, it, "Reach"), Has(game, it, "Trample")));
        if (aims != "Mine")
            return;
        Assert.Equal(("4/4 Green Creature Rhino Warrior", "Mine|Other|Rhino Warrior|Titan of Industry"), (Made(game), Said(game).Seen[0]));
        Hit(game, it, Id(game, "Mine"), 5);
        Shows(game, "Mine field, Mine shield=0, Mine damage=0");
        Hit(game, it, Id(game, "Mine"), 5);
        Shows(game, "Mine grave");
    }

    [Theory]
    [InlineData(2, "remove x", "Ticking", "Ticking time=1, Rift Bolt time=3", "Foe|Mine|Rift Bolt|Ticking")]
    [InlineData(4, "remove x", "Ticking", "Ticking time=0, Ticking field", "Foe|Mine|Rift Bolt|Ticking")]
    [InlineData(1, "remove x", "Rift Bolt", "Rift Bolt time=2, Rift Bolt exile, Ticking time=3", "Foe|Mine|Rift Bolt|Ticking")]
    [InlineData(2, "put x", "Ticking", "Ticking time=5", "Rift Bolt|Ticking")]
    [InlineData(1, "put x", "Rift Bolt", "Rift Bolt time=4", "Rift Bolt|Ticking")]
    public void Timecrafting_takes_or_adds_x_time_counters(int x, string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        Lay(game, "Ticking is Artifact, Mine 2/2, exiled Rift Bolt, exiled Opt, their Foe 2/2");
        Count(game, Id(game, "Ticking"), "time", 3); Count(game, Id(game, "Rift Bolt"), "time", 3);
        Buy(game, "Timecrafting", $"{{R}}{{{x}}}");
        Shows(game, $"{after}, aimed {among}");
    }

    [Fact]
    public void Timecrafting_that_takes_the_last_counter_has_the_card_cast()
    {
        var game = Open("remove x", "Rift Bolt;P1");
        Lay(game, "exiled Rift Bolt");
        Count(game, Id(game, "Rift Bolt"), "time", 2);
        Buy(game, "Timecrafting", "{R}{2}");
        Shows(game, "Rift Bolt grave, their life 17");
    }

    [Theory]
    [InlineData("fights", "Mine;Foe", "Mine damage=2, Foe grave, History lore=1, tokens 1")]
    [InlineData("remove a lore", "History of Benalia", "History lore=0, tokens 1, Foe field")]
    [InlineData("put a lore", "History of Benalia", "History lore=2, tokens 2, Foe field")]
    [InlineData("fights|remove a lore|put a lore", "Mine;Foe;History of Benalia;History of Benalia", "Foe grave, History lore=1, tokens 2")]
    public void Clash_of_the_Eikons_fights_and_turns_sagas_back_or_on(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 3/3, their Foe 2/2, their The Binding of the Titans, Shrine is Enchantment, History of Benalia");
        Buy(game, "Clash of the Eikons", "{G}");
        Shows(game, after);
        if (!modes.StartsWith("fights"))
            Assert.Equal("History of Benalia", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("-2/-2", "Mine 1/1, Foe grave, Jace loyalty=3, Garruk Wildspeaker loyalty=2")]
    [InlineData("loyalty counters", "Mine 3/3, Foe field, Jace loyalty=1, Garruk Wildspeaker grave")]
    public void Pestilent_Haze_shrinks_creatures_or_planeswalkers(string modes, string after)
    {
        var game = Open(modes);
        Lay(game, "Mine 3/3, their Foe 2/2, Jace Beleren, their Garruk Wildspeaker");
        Count(game, Id(game, "Garruk Wildspeaker"), "loyalty", 2 - Loyalty(game, Id(game, "Garruk Wildspeaker")));
        Buy(game, "Pestilent Haze", "{1}{B}{B}");
        Shows(game, after);
        Next(game, P1);
        Shows(game, "Mine 3/3");
    }

    [Fact]
    public void Survivors_Med_Kit_gives_each_of_its_three_once()
    {
        var game = Open("draw a card|food|rad counters", "P1");
        game.Emit(new PlayerCountersChanged(P0, "rad", 2)); game.Emit(new PlayerCountersChanged(P1, "rad", 3));
        var kit = Buy(game, "Survivor's Med Kit", "{1}");
        Pay(game, kit, "{1}{T}");
        Shows(game, "hand 1, tokens 0");
        game.Emit(new Untapped(kit));
        Pay(game, kit, "{1}{T}");
        Assert.Equal(("Food", 1), (Assert.Single(Tokens(game)).Card.Name, Hand(game)));
        Assert.DoesNotContain("draw a card", Said(game).Offered[1]);
        game.Emit(new Untapped(kit));
        Pay(game, kit, "{1}{T}");
        Assert.Equal((2, 0, Zone.Graveyard, 1), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad"), In(game, kit), Hand(game)));
        Assert.Equal(2, Said(game).Offered.Count);
    }

    [Theory]
    [InlineData(3, "return target", "Jace Beleren", "Jace field, Jace mine, Jace loyalty=3, Karn Liberated grave", "Jace Beleren")]
    [InlineData(2, "remove twice x", "Garruk Wildspeaker", "Garruk loyalty=3, Chandra Nalaar loyalty=6, Jace grave", "Garruk Wildspeaker")]
    [InlineData(4, "remove twice x", "Garruk Wildspeaker", "Garruk grave", "Garruk Wildspeaker")]
    public void Confront_the_Past_returns_a_planeswalker_or_takes_twice_x(int x, string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        Lay(game, "grave Jace Beleren, Chandra Nalaar, their Garruk Wildspeaker, their grave Jace Beleren");
        Put(game, "Karn Liberated", P0, Zone.Graveyard);
        Count(game, Id(game, "Garruk Wildspeaker"), "loyalty", 7 - Loyalty(game, Id(game, "Garruk Wildspeaker")));
        Buy(game, "Confront the Past", $"{{B}}{{{x}}}");
        Shows(game, $"{after}, aimed {among}");
    }

    [Theory]
    [InlineData("-1/-1", "", "Mine 1/1, Weak grave, Rock hand")]
    [InlineData("reveals their hand", "P1;Rock", "Rock grave, Foe hand, Opt hand, Weak field, their hand 3")]
    [InlineData("reveals their hand", "P1;Foe", "Foe grave, Rock hand, their hand 3")]
    [InlineData("reveals their hand", "P0", "Held grave, hand 0, Rock hand")]
    public void Poison_the_Waters_shrinks_or_takes_an_artifact_or_creature_card(string modes, string aims, string after)
    {
        var game = Played("Poison the Waters", "{1}{B}", modes, aims, "Mine 2/2, hand Held 1/1, their Weak 1/1, their hand Opt, their hand Rock is Artifact, their hand Foe 3/3, their hand Plains", after);
        if (aims.StartsWith("P1"))
            Assert.Equal("Foe|Rock", Said(game).Seen[1]);
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Theory]
    [InlineData("discards two", "hand 1, their hand 1, Opt hand, Plains hand, life 20, Mine field")]
    [InlineData("loses 4 life", "life 16, their life 16, hand 3, their hand 3")]
    [InlineData("sacrifices two", "Mine grave, Other grave, Kept field, Foe grave, their hand 3, Small field, Weak grave")]
    [InlineData("discards two|loses 4 life|sacrifices two", "hand 1, their hand 1, life 16, their life 16, Kept field, Small field, Foe grave")]
    public void Rankles_Prank_has_each_player_give_things_up(string modes, string after)
    {
        var game = Open(modes, me: new Do("Shock|Divination|Mine|Other"), them: new Do("Shock|Divination|Foe|Weak"));
        Lay(game, "hand Shock, hand Opt, hand Divination, their hand Shock, their hand Plains, their hand Divination, Kept 9/9, Mine 2/2, Other 2/2, their Small 1/1, their Foe 2/2, their Weak 1/1");
        Buy(game, "Rankle's Prank", "{2}{B}{B}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("Dear", "Dear grave, Five field, Strong field")]
    [InlineData("Five", "Dear field, Five grave, Strong field")]
    public void Riveteers_Charm_has_them_sacrifice_the_dearest(string gives, string after)
    {
        var game = Open("greatest mana value", "P1", them: new Do(gives));
        Lay(game, "Mine 2/2 Bear green {6}{G}, their Dear 1/1 Bear green {4}{G}, their Five 1/1 Bear green {3}{G}{G}, their Strong 7/7, their Rock is Artifact {9}");
        Buy(game, "Riveteers Charm", "{B}{R}{G}");
        Shows(game, $"{after}, Mine field, Rock field, aimed P1");
    }

    [Fact]
    public void Riveteers_Charm_takes_a_planeswalker_when_it_is_the_dearest()
    {
        var game = Open("greatest mana value", "P1", them: new Do("Foe"));
        Lay(game, "their Foe 7/7, their Jace Beleren");
        Buy(game, "Riveteers Charm", "{B}{R}{G}");
        Shows(game, "Foe field, Jace grave");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Riveteers_Charm_exiles_three_to_play_until_my_next_end_step(bool mine)
    {
        var game = Open("exile the top three");
        Lay(game, "top Fourth 1/1, top Shock, top Swamp, top Opt");
        if (!mine) Next(game, P1);
        Buy(game, "Riveteers Charm", "{B}{R}{G}");
        Shows(game, "Shock exile, Swamp exile, Opt exile, Fourth top");
        Assert.True(MayPlay(game, "Shock", "{R}"));
        Assert.False(MayPlay(game, "Shock", "{1}"));
        Assert.Equal(mine, MayPlay(game, "Swamp", ""));
        if (!mine)
        {
            Begin(game, Step.End, P1);
            Assert.True(MayPlay(game, "Shock", "{R}"));
            Next(game, P0);
        }
        PlayFrom(game, "Swamp", "");
        Shows(game, "Swamp field");
        Begin(game, Step.End);
        Assert.False(MayPlay(game, "Shock", "{R}"));
    }

    [Fact]
    public void Riveteers_Charm_exiles_a_graveyard() =>
        Played("Riveteers Charm", "{B}{R}{G}", "target player's graveyard", "P1", "grave Opt, their grave Shock, their grave Foe 1/1", "Opt grave, Shock exile, Foe exile, aimed P0|P1");

    [Theory]
    [InlineData("nontoken", "Foe", "Foe grave, Other field, Jace field, their tokens 2, Mine field")]
    [InlineData("creature token", "", "Foe field, Other field, their tokens 1, Jace field, tokens 2")]
    [InlineData("planeswalker", "", "Foe field, their tokens 2, Jace grave, Garruk field")]
    public void Sheoldreds_Edict_names_a_nontoken_a_token_or_a_planeswalker(string modes, string gives, string after)
    {
        var game = Open(modes, them: new Do(gives));
        Lay(game, "Mine 2/2, Garruk Wildspeaker, their Foe 2/2, their Other 3/3, their Jace Beleren, their casts Raise the Alarm");
        Settle(game);
        Cast(game, "Raise the Alarm");
        Buy(game, "Sheoldred's Edict", "{1}{B}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("creature token", "tokens 1, their tokens 1, Gaius field, Mine field, Foe field")]
    [InlineData("nontoken", "tokens 2, their tokens 2, Gaius field, Mine grave, Foe grave, Shrine field")]
    [InlineData("enchantment", "tokens 2, Mine field, Shrine grave, Temple grave")]
    public void Gaius_van_Baelsar_costs_each_player_something(string modes, string after)
    {
        var game = Open(modes, me: new Do("Mine"));
        Lay(game, "Mine 2/2, Shrine is Enchantment, their Foe 2/2, their Temple is Enchantment, casts Raise the Alarm");
        Settle(game);
        Cast(game, "Raise the Alarm", P1);
        var it = Buy(game, "Gaius van Baelsar", "{2}{B}{B}");
        Shows(game, after);
        Assert.Equal("3/2 Black Creature Human Soldier", Looks(game, it));
    }

    [Theory]
    [InlineData("an artifact", "Rock", "Rock grave, Relic field, Shrine field")]
    [InlineData("an enchantment", "", "Rock field, Shrine grave")]
    [InlineData("with flying", "Storm Crow", "Storm Crow grave, Wind Drake field, Foe field, Serra Angel field")]
    public void Pick_Your_Poison_has_them_sacrifice(string modes, string gives, string after)
    {
        var game = Open(modes, them: new Do("Foe|" + gives));
        Lay(game, "their Rock is Artifact, their Relic is Artifact, their Shrine is Enchantment, their Foe 1/1, their Wind Drake, their Storm Crow, Mine 1/1, Serra Angel");
        Buy(game, "Pick Your Poison", "{G}");
        Shows(game, after);
    }

    [Fact]
    public void Three_Bowls_of_Porridge_serves_each_bowl_once()
    {
        var game = Open("2 damage|tap target|sacrifice this", "Foe;Foe");
        Lay(game, "their Foe 3/3");
        var bowls = Buy(game, "Three Bowls of Porridge", "{2}");
        Assert.Equal("Colorless Artifact Food", Looks(game, bowls));
        Pay(game, bowls, "{2}{T}");
        Shows(game, "Foe damage=2, Foe untapped, Three Bowls of Porridge field");
        game.Emit(new Untapped(bowls));
        Pay(game, bowls, "{2}{T}");
        Shows(game, "Foe damage=2, Foe tapped, life 20");
        game.Emit(new Untapped(bowls));
        Pay(game, bowls, "{2}{T}");
        Shows(game, "Three Bowls of Porridge grave, life 23");
        Assert.Equal(2, Said(game).Offered.Count);
    }

    [Theory]
    [InlineData("search your library", "Swamp", "Swamp field, Swamp tapped, Leaf library, hand 0, library 43")]
    [InlineData("search your library", "Leaf", "Leaf hand, Swamp library, library 43")]
    [InlineData("+1/+1 counter", "Mine;Foe", "Mine x1, Mine damage=0, Foe damage=3, Leaf library")]
    [InlineData("exile target", "Relic", "Relic exile, Mine x0")]
    public void Archdruids_Charm_finds_bites_or_exiles(string modes, string aims, string after)
    {
        var game = Played("Archdruid's Charm", "{G}{G}{G}", modes, aims, "top Swamp, top Leaf 1/1, top Opt, top Rock is Artifact, Mine 2/2, their Foe 5/5, their Relic is Artifact", after);
        if (modes.StartsWith("search"))
            Assert.Equal("Forest|Leaf|Swamp", string.Join("|", Said(game).Seen[0].Split('|').Distinct()));
    }

    [Theory]
    [InlineData("Mine", "Foe damage=0")]
    [InlineData("Foe", "Mine x1")]
    public void Archdruids_Charm_bites_only_with_both_there(string gone, string after)
    {
        var game = Open("+1/+1 counter", "Mine;Foe");
        Lay(game, "Mine 2/2, their Foe 5/5");
        Buy(game, "Archdruid's Charm", "{G}{G}{G}", settle: false);
        Dies(game, Id(game, gone));
        Shows(game, after);
    }

    [Fact]
    public void Cosmium_Confluence_finds_a_cave_and_wakes_it_twice()
    {
        var game = Open("search your library|three +1/+1|three +1/+1", "Captivating Cave");
        Lay(game, "top Captivating Cave, top Swamp");
        Buy(game, "Cosmium Confluence", "{4}{G}");
        var cave = Id(game, "Captivating Cave");
        Shows(game, "Captivating Cave field, Captivating Cave tapped, Captivating Cave x6, Captivating Cave +Haste, Swamp library");
        Assert.Equal("6/6 Colorless Creature Land Cave Elemental", Looks(game, cave));
        Next(game, P1); Next(game, P0);
        Assert.Equal("6/6 Colorless Creature Land Cave Elemental", Looks(game, cave));
        Assert.Equal("Captivating Cave", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("destroy target|destroy target|destroy target", "Shrine;Temple;Omen", "Shrine grave, Temple grave, Omen grave, Captivating Cave x0")]
    [InlineData("three +1/+1|destroy target|destroy target", "Shrine;Temple;Hidden Courtyard", "Shrine grave, Temple grave, Hidden Courtyard x3, Captivating Cave x0, Omen field, Hidden Cataract x0")]
    public void Cosmium_Confluence_destroys_enchantments(string modes, string aims, string after) =>
        Played("Cosmium Confluence", "{4}{G}", modes, aims, "Captivating Cave, Hidden Courtyard, their Hidden Cataract, their Shrine is Enchantment, their Temple is Enchantment, their Omen is Enchantment", after);

    [Theory]
    [InlineData("graveyard|bear", "P1", "Opt exile, Shock exile, Own grave, life 22, tokens 2, Mine x0", "P0|P1")]
    [InlineData("search your library|counters on each", "Swamp|Hidden Courtyard", "Swamp field, Swamp tapped, Hidden Courtyard tapped, Mine x2, Foe x0, tokens 0", "")]
    [InlineData("search your library|counters on each", "Swamp", "Swamp field, Hidden Courtyard library, Mine x2", "")]
    [InlineData("bear|counters on each", "", "tokens 2, Mine x2, Foe x0, library 43, life 20", "")]
    public void Titanias_Command_does_two_of_four(string modes, string aims, string after, string among)
    {
        var game = Played("Titania's Command", "{4}{G}{G}", modes, aims, "top Swamp, top Hidden Courtyard, top Leaf 1/1, grave Own 1/1, their grave Opt, their grave Shock, Mine 2/2, their Foe 2/2", after);
        if (among != "") Shows(game, $"aimed {among}");
        Assert.All(Tokens(game), x => Assert.Equal(modes.StartsWith("bear") ? "4/4 Green Creature Bear" : "2/2 Green Creature Bear", Looks(game, x.Id)));
        if (modes.StartsWith("search"))
            Assert.DoesNotContain("Leaf", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("{3}{G}", "destroy target", "Plains", "Plains grave, Hidden Courtyard library, library 41")]
    [InlineData("{3}{G}", "search your library", "Hidden Courtyard", "Hidden Courtyard field, Plains field, library 40")]
    [InlineData("{3}{G}{1}{G}", "entwine", "Plains;Hidden Courtyard", "Plains grave, Hidden Courtyard field, library 40")]
    public void Reap_and_Sow_destroys_and_finds_a_land(string mana, string modes, string aims, string after) =>
        Played("Reap and Sow", mana, modes, aims, "their Plains, top Hidden Courtyard, their Foe 1/1", after);

    [Fact]
    public void Reap_and_Sow_puts_the_land_down_untapped() =>
        Played("Reap and Sow", "{3}{G}", "search your library", "Swamp", "their Plains, top Swamp", "Swamp field, Swamp untapped, Swamp mine");

    [Theory]
    [InlineData("gains 7 life|noncreature permanent", "P1;Relic", "their life 27, life 20, Relic top, Opt grave, Leaf library")]
    [InlineData("noncreature permanent|shuffles", "Relic;P1", "Relic library, Opt library, Foe library, their library 43, Own grave")]
    [InlineData("gains 7 life|search your library", "P0;Leaf", "life 27, Leaf hand, hand 1, Relic field")]
    [InlineData("shuffles|search your library", "P0;Own", "Own hand, Opt grave, library 41")]
    public void Primal_Command_does_two_of_four(string modes, string aims, string after)
    {
        var game = Played("Primal Command", "{3}{G}{G}", modes, aims, "top Leaf 1/1, grave Own 1/1, their grave Opt, their grave Foe 1/1, their Relic is Artifact, Mine 2/2", after);
        if (modes.Contains("noncreature"))
            Assert.Contains("Relic", Said(game).Seen);
        if (modes.Contains("search"))
            Assert.DoesNotContain("Forest", Said(game).Seen[^1]);
    }

    [Theory]
    [InlineData("{2}{G}", "search your library", "Swamp|Island", "Swamp hand, Island hand, hand 2, library 41")]
    [InlineData("{2}{G}", "search your library", "Swamp", "Swamp hand, Island library, hand 1")]
    [InlineData("{2}{G}{2}{G}", "entwine", "Swamp|Island", "Swamp hand, Island hand, hand 2")]
    public void Journey_of_Discovery_finds_two_basic_lands(string mana, string modes, string aims, string after)
    {
        var game = Played("Journey of Discovery", mana, modes, aims, "top Swamp, top Island, top Hidden Courtyard", after);
        Assert.DoesNotContain("Hidden Courtyard", Said(game).Seen[0]);
        Assert.Equal(modes == "entwine" ? 3 : 1, LandsToPlay(game));
    }

    [Fact]
    public void Journey_of_Discovery_lets_me_play_two_more_lands_this_turn()
    {
        var game = Played("Journey of Discovery", "{2}{G}", "additional lands", "", "", "hand 0, library 40");
        Assert.Equal(3, LandsToPlay(game));
        Next(game, P1); Next(game, P0);
        Assert.Equal(1, LandsToPlay(game));
    }

    /// <summary>How many lands the player may play one after the other.</summary>
    static int LandsToPlay(Game game)
    {
        for (var played = 0; ; played++)
        {
            var land = Put(game, "Mountain", P0, Zone.Hand);
            game.Emit(new PriorityGiven(P0));
            if (game.LegalActions(P0).OfType<PlayLand>().FirstOrDefault(x => x.Card == land) is not { } play)
                return played;
            game.Take(play, P0);
        }
    }

    [Theory]
    [InlineData(2, "search your library", "Swamp|Hidden Courtyard", "Swamp hand, Hidden Courtyard hand, hand 2, library 41")]
    [InlineData(3, "search your library", "Swamp", "Swamp hand, hand 1, Serra Angel damage=0")]
    [InlineData(1, "deals twice", "", "Serra Angel damage=2, Foe damage=0, Storm Crow grave, life 20, their life 20")]
    [InlineData(2, "deals twice", "", "Serra Angel grave, Foe damage=0")]
    public void Nyleas_Intervention_finds_x_lands_or_shoots_the_sky(int x, string modes, string aims, string after) =>
        Played("Nylea's Intervention", $"{{G}}{{G}}{{{x}}}", modes, aims, "top Swamp, top Hidden Courtyard, top Leaf 1/1, Storm Crow, their Serra Angel, their Foe 3/3", after);

    [Theory]
    [InlineData("+1/+1 counter", "", "Ainok Guide 2/2, Swamp library")]
    [InlineData("search your library", "Swamp", "Ainok Guide 1/1, Swamp top, hand 0, library 42")]
    public void Ainok_Guide_grows_or_puts_a_basic_land_on_top(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "top Hidden Courtyard");
        Put(game, Cards.Basic("Swamp"), P0, Zone.Library);
        Buy(game, "Ainok Guide", "{1}{G}");
        Shows(game, after);
        if (aims != "")
            Assert.DoesNotContain("Hidden Courtyard", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("Two|Four", "Two hand, Four hand, Three field, Plains field, their hand 1, hand 1")]
    [InlineData("-", "Two field, Four field, hand 0")]
    public void Kairi_dies_to_return_permanents_worth_six(string aims, string after)
    {
        var game = Open("return any number", aims);
        Lay(game, "Two 2/2 Bear blue {1}{U}, Three is Artifact {3}, their Four 4/4 Bear green {3}{G}, their Plains");
        var it = Buy(game, "Kairi, the Swirling Sky", "{4}{U}{U}");
        Assert.Equal(("6/6 Blue Creature Dragon Spirit", true), (Looks(game, it), Has(game, it, "Flying")));
        Dies(game, it);
        Shows(game, $"{after}, aimed Four|Three|Two");
    }

    [Fact]
    public void Kairi_returns_no_more_than_six_worth()
    {
        var game = Open("return any number", "Three|Four");
        Lay(game, "Three is Artifact {3}, their Four 4/4 Bear green {3}{G}, their Seven 7/7 Bear green {6}{G}");
        Dies(game, Put(game, "Kairi, the Swirling Sky"));
        Assert.Equal(1, new[] { "Three", "Four" }.Count(x => In(game, Id(game, x)) == Zone.Hand));
        Assert.DoesNotContain("Seven", Said(game).Seen[0]);
    }

    [Fact]
    public void Kairi_mills_six_and_returns_two_spells()
    {
        var game = Open("mill six", "Shock|Opt");
        Lay(game, "grave Opt, grave Divination, top Shock, top Leaf 1/1");
        Dies(game, Put(game, "Kairi, the Swirling Sky"));
        Shows(game, "Shock hand, Opt hand, Divination grave, Leaf grave, library 36, hand 2");
        Assert.Equal("Divination|Opt|Shock", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("{0}", false)]
    [InlineData("{2}", false)]
    [InlineData("{3}", true)]
    public void Kairi_has_ward_three(string mana, bool hit)
    {
        var game = Open(them: new Do("Kairi, the Swirling Sky"));
        var it = Put(game, "Kairi, the Swirling Sky");
        Put(game, "Shock", P1, Zone.Hand);
        Pool(game, "{R}" + mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(), P1);
        Settle(game);
        Assert.Equal(hit ? 2 : 0, game.State.Object(it).Damage);
    }

    [Theory]
    [InlineData("{2}{U}", "target opponent's library", "P1", "Three;Five;One;Two", "One Two Three Four Five Six", "Three Five One Two Four Six")]
    [InlineData("{2}{U}", "top five cards of your library", "", "Three;Five;One;Two", "Three Five One Two Four Six", "One Two Three Four Five Six")]
    [InlineData("{2}{U}{U}", "entwine", "P1", "Three;Five;One;Two;Five;Four;Three;Two", "Five Four Three Two One Six", "Three Five One Two Four Six")]
    public void Second_Sight_orders_five_cards(string mana, string modes, string aims, string order, string mine, string theirs)
    {
        var game = Open(modes, aims, says: order);
        const string Board = "top Six 6/6, top Five 5/5, top Four 4/4, top Three 3/3, top Two 2/2, top One 1/1";
        Lay(game, Board + ", " + Board.Replace("top", "their top"));
        Buy(game, "Second Sight", mana);
        string Top(PlayerState player) => string.Join(" ", player.Library.Take(6).Select(x => game.State.Object(x).Card.Name));
        Assert.Equal((mine, theirs), (Top(game.P0()), Top(game.P1())));
    }

    [Theory]
    [InlineData("mills three|destroy target", "P0;Rock;Swamp", "Swamp hand, Island grave, Rock grave, library 39")]
    [InlineData("mills three|loses 2 life", "P1;P1;Island", "Island hand, Plains grave, library 42, their library 37, their life 18, life 22")]
    [InlineData("gets -3/-1|loses 2 life", "Foe;P1", "Foe 1/3, their life 18, life 22, Rock field")]
    public void Witherbloom_Command_does_two_of_four(string modes, string aims, string after)
    {
        var game = Played("Witherbloom Command", "{B}{G}", modes, aims, "top Swamp, top Opt, grave Island, grave Shock, Mine 1/1, their Foe 4/4, their Rock is Artifact {2}, their Relic is Artifact {3}, their grave Plains", after);
        if (modes.Contains("destroy"))
            Assert.Equal("Rock", Said(game).Seen[1]);
        Next(game, P1);
        Shows(game, "Foe 4/4");
    }

    [Theory]
    [InlineData("+3/-3|exile target|scion", "Foe;Lent", "Foe grave, Lent field, Lent theirs, Lent tapped, tokens 1")]
    [InlineData("+3/-3|+3/-3|scion", "Big;Big", "Big 11/3, tokens 1")]
    [InlineData("exile target|exile target|scion", "Lent;Rock", "Lent theirs, Lent tapped, Rock mine, Rock tapped, Rock charge=0")]
    [InlineData("scion|scion|scion", "", "tokens 3, Lent mine, Rock charge=1")]
    public void Eldrazi_Confluence_does_three_things(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Rock is Artifact, their Foe 2/2, their Big 5/9, their Lent 3/3");
        game.Emit(new ControlChanged(Id(game, "Lent"), P0));
        Count(game, Id(game, "Rock"), "charge", 1);
        Assert.False(Castable(game, Put(game, "Eldrazi Confluence", P0, Zone.Hand), "{1}{U}{U}{U}"));
        Buy(game, "Eldrazi Confluence", "{4}");
        Shows(game, after);
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Colorless Creature Eldrazi Scion", Looks(game, x.Id)));
        if (Tokens(game).Count < 3) return;
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        var held = Put(game, "Sol Ring", P0, Zone.Hand);
        Assert.Contains(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == held);
        PlayFrom(game, "Sol Ring", "");
        Shows(game, "tokens 2");
    }

    [Theory]
    [InlineData("tap target", "Foe", "Foe tapped, Ojutai Exemplars x1, Ojutai Exemplars untapped, Ojutai Exemplars -Lifelink")]
    [InlineData("gains first strike", "", "Foe untapped, Ojutai Exemplars x1, Ojutai Exemplars +FirstStrike, Ojutai Exemplars +Lifelink")]
    [InlineData("exile this creature", "", "Foe untapped, Ojutai Exemplars x0, Ojutai Exemplars tapped, Ojutai Exemplars theirs")]
    public void Ojutai_Exemplars_answers_noncreature_spells(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        var it = Buy(game, "Ojutai Exemplars", "{2}{W}{W}");
        Lay(game, "their Foe 2/2");
        Assert.Equal("4/4 White Creature Human Monk", Looks(game, it));
        Count(game, it, "+1/+1", 1);
        Cast(game, Creature("Mine"));
        Cast(game, "Opt", P1);
        Assert.Empty(Said(game).Offered);
        Cast(game, "Opt");
        Shows(game, after.Replace("theirs", "mine"));
        Next(game, P1);
        Shows(game, "Ojutai Exemplars -Lifelink, Ojutai Exemplars -FirstStrike");
    }

    [Fact]
    public void Ojutai_Exemplars_goes_back_to_its_owner()
    {
        var game = Open("exile this creature");
        var it = Put(game, "Ojutai Exemplars", P1);
        game.Emit(new ControlChanged(it, P0));
        Cast(game, "Opt");
        Shows(game, "Ojutai Exemplars theirs, Ojutai Exemplars tapped");
    }

    [Fact]
    public void Ojutai_Exemplars_stays_where_it_went_before_its_ability_resolved()
    {
        var game = Open("exile this creature");
        var it = Put(game, "Ojutai Exemplars");
        Cast(game, "Opt", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        Dies(game, it);
        Shows(game, "Ojutai Exemplars grave");
    }

    [Theory]
    [InlineData("two +1/+1 counters", "P1", "Foe x2, Foe 4/4, Big x0, Mine x0, Leaf grave, Theirs grave")]
    [InlineData("two +1/+1 counters", "P0", "Mine x2, Foe x0, Mikey x0")]
    [InlineData("graveyard to their hand", "P1", "Theirs hand, Plains grave, Mine x0, their hand 1, Leaf grave")]
    [InlineData("two +1/+1 counters|graveyard to their hand", "P0;P1", "Mine x2, Theirs hand, Leaf grave, Foe x0")]
    [InlineData("two +1/+1 counters|graveyard to their hand", "P1;P0", "Foe x2, Leaf hand, Theirs grave, Mine x0")]
    public void Mikey_and_Mona_sit_each_player_differently(string modes, string aims, string after)
    {
        var game = Open(modes, aims, new Do("Mine|Leaf"), new Do("Foe|Theirs"));
        Lay(game, "Mine 2/2, Other 2/2, their Big 5/5, their Foe 2/2, grave Leaf 1/1, grave Island, grave Shock, their grave Plains, their grave Theirs 1/1, their grave Opt");
        var it = Buy(game, "Mikey & Mona, Mutant Sitters", "{2}{G}");
        Assert.Equal("2/2 Green Creature Lizard Mutant Ninja Turtle", Looks(game, it));
        Shows(game, after);
    }

    [Theory]
    [InlineData("owner's hand", "Foe", "Foe hand, their hand 1, Mine 2/2", "Foe|Mine|Rock", false)]
    [InlineData("gets +1/+0", "Mine", "Mine 3/2, Foe field", "Foe|Mine", true)]
    public void You_Come_to_a_River_returns_or_crosses(string modes, string aims, string after, string among, bool crosses)
    {
        var game = Played("You Come to a River", "{1}{U}", modes, aims, "Mine 2/2, Swamp, their Foe 2/2, their Rock is Artifact", $"{after}, aimed {among}");
        Lay(game, "their Late 2/2");
        Until(game, Step.DeclareBlockers, "Mine", "Late>Mine");
        Assert.Equal(!crosses, game.State.Object(Id(game, "Late")).Blocks(Id(game, "Mine")));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Theory]
    [InlineData("discard a card", "Opt", "Opt grave, Shock hand, hand 2, Theirs grave, library 39")]
    [InlineData("exile up to one", "Theirs", "Theirs exile, Opt hand, hand 2, library 40")]
    [InlineData("exile up to one", "Own", "Own exile, Theirs grave")]
    [InlineData("exile up to one", "-", "Own grave, Theirs grave")]
    public void Territorial_Kavu_attacks_to_swap_or_exile_a_card(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Forest, Forest, Island, Hidden Courtyard, hand Opt, hand Shock, grave Own 1/1, their grave Theirs 1/1, their Swamp");
        var it = Buy(game, "Territorial Kavu", "{R}{G}");
        Assert.Equal("2/2 Red Green Creature Kavu", Looks(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Until(game, Step.DeclareAttackers, "Territorial Kavu");
        Shows(game, after);
        Lay(game, "Plains");
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Territorial_Kavu_draws_nothing_with_nothing_to_discard()
    {
        var game = Open("discard a card");
        Lay(game, "Forest, Island, Territorial Kavu, grave Own 1/1");
        Until(game, Step.DeclareAttackers, "Territorial Kavu");
        Shows(game, "hand 0, library 40");
    }

    [Theory]
    [InlineData("put a +1/+1", "", "Mister Hyde x1, Mister Hyde 3/3, hand 0")]
    [InlineData("remove a counter", "Mine", "Mine stun=0, hand 1, Mister Hyde x0, Foe x1, Rock charge=1")]
    public void Mister_Hyde_grows_or_trades_a_counter_for_a_card(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 2/2, Other 2/2, their grown Foe 2/2, Rock is Artifact");
        Count(game, Id(game, "Mine"), "stun", 1); Count(game, Id(game, "Rock"), "charge", 1);
        var it = Buy(game, "Mister Hyde, Monster Within", "{2}{G}");
        Assert.Equal("2/2 Green Creature Human Villain", Looks(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Empty(Said(game).Offered);
        Next(game, P0, Step.Upkeep);
        Shows(game, after);
    }

    [Fact]
    public void Mister_Hyde_draws_nothing_without_a_counter()
    {
        var game = Open("remove a counter");
        Lay(game, "Mine 2/2, their grown Foe 2/2");
        Put(game, "Mister Hyde, Monster Within");
        Next(game, P0, Step.Upkeep);
        Shows(game, "hand 0, Foe x1");
    }

    [Theory]
    [InlineData("destroy up to one", "Relic", "Relic grave, Rock field, Gearbane x0")]
    [InlineData("destroy up to one", "-", "Relic field, Rock field, Gearbane x0")]
    [InlineData("sacrifice an artifact", "", "Rock grave, Relic field, Gearbane x2, Gearbane 4/4")]
    public void Gearbane_Orangutan_breaks_their_artifact_or_mine(string modes, string aims, string after)
    {
        var game = Played("Gearbane Orangutan", "{2}{R}", modes, aims, "Rock is Artifact, their Relic is Artifact, Mine 2/2", after);
        Assert.Equal(("Red Creature Ape", true), (Looks(game, Id(game, "Gearbane Orangutan"))[4..], Has(game, Id(game, "Gearbane"), "Reach")));
    }

    [Fact]
    public void Gearbane_Orangutan_grows_for_an_artifact_only() =>
        Played("Gearbane Orangutan", "{2}{R}", "sacrifice an artifact", "", "Mine 2/2, their Relic is Artifact", "Gearbane x0, Relic field, Mine field");

    [Theory]
    [InlineData("rat creature token", true, "tokens 1, Mine field, hand 0, Mine -Menace")]
    [InlineData("sacrifice another", true, "tokens 0, Mine grave, hand 1, library 41, Lord Skitter's Butcher field")]
    [InlineData("sacrifice another", false, "tokens 0, Mine field, hand 0, library 42")]
    [InlineData("menace", true, "Mine +Menace, Lord Skitter's Butcher +Menace, Foe -Menace, tokens 0")]
    public void Lord_Skitters_Butcher_makes_eats_or_frightens(string modes, bool yes, string after)
    {
        var game = Played("Lord Skitter's Butcher", "{2}{B}", modes, "", "Mine 2/2, their Foe 2/2, top Shock, top Opt", after, new Do(yes: yes));
        Assert.Equal("2/3 Black Creature Peasant Rat", Looks(game, Id(game, "Lord Skitter's Butcher")));
        Assert.Equal(modes.StartsWith("sac") && yes ? 1 : 0, game.Log.OfType<Scryed>().Sum(x => x.Top.Count + x.Bottom.Count) / 2);
        if (modes.StartsWith("rat"))
        {
            var rat = Tokens(game)[0].Id;
            Assert.Equal("1/1 Black Creature Rat", Looks(game, rat));
            Next(game, P1);
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
                Combat(game, step, Ids(game, "Foe"), (rat, Id(game, "Foe")), (Id(game, "Mine"), Id(game, "Foe")));
            Assert.Equal((false, true), (game.State.Object(rat).Blocks(Id(game, "Foe")), game.State.Object(Id(game, "Mine")).Blocks(Id(game, "Foe"))));
        }
    }

    [Theory]
    [InlineData("target artifact", "Relic", "Relic grave, Shrine field, tokens 0", 0)]
    [InlineData("target enchantment", "Shrine", "Shrine grave, Relic field, tokens 0", 0)]
    [InlineData("treasure", "", "tokens 1, Relic field", 1)]
    public void You_Find_a_Cursed_Idol_and_go_into_a_dungeon(string modes, string aims, string after, int room)
    {
        var game = Played("You Find a Cursed Idol", "{1}{G}", modes, aims, "their Relic is Artifact, their Shrine is Enchantment", after);
        Assert.Equal(room, game.P0().DungeonRoom);
        Assert.Equal(room, Tokens(game).Count(x => x.Card.Name == "Treasure"));
    }

    [Theory]
    [InlineData("3 damage", "Foe", "Foe grave, hand 3")]
    [InlineData("3 damage", "Jace Beleren", "Jace grave, hand 3")]
    [InlineData("discard up to two", "Opt|Shock", "Opt grave, Shock grave, Swamp hand, hand 3, library 38")]
    [InlineData("discard up to two", "Opt", "Opt grave, Shock hand, hand 3, library 39")]
    [InlineData("discard up to two", "-", "Opt hand, Shock hand, hand 3, library 40")]
    public void Cathartic_Pyre_burns_or_trades_cards(string modes, string aims, string after) =>
        Played("Cathartic Pyre", "{1}{R}", modes, aims, "hand Opt, hand Shock, hand Swamp, their Foe 3/3, their Jace Beleren", after);

    [Theory]
    [InlineData("colorless nonland", "Rock grave, Golem grave, Gold hand, Opt hand, Plains hand, Held hand")]
    [InlineData("multicolored", "Gold grave, Rock hand, Golem hand, Opt hand, Plains hand, Held hand")]
    public void Shatter_Assumptions_takes_all_colorless_or_all_gold_cards(string modes, string after) =>
        Played("Shatter Assumptions", "{1}{B}{B}", modes, "P1", "their hand Rock is Artifact, their hand Golem 3/3 Golem colorless, their hand Gold 1/1 Bear gold, their hand Opt, their hand Plains, hand Held 1/1 Bear gold", after + ", aimed P1");

    [Theory]
    [InlineData("{1}{R}{R}", "target player discards", "P1", "Opt grave, Swamp grave, their hand 2, their library 38, Shock hand, hand 1")]
    [InlineData("{1}{R}{R}", "target player discards", "P0", "Shock grave, hand 1, Opt hand, library 39")]
    [InlineData("{1}{R}{R}", "4 damage", "Foe", "Foe damage=4, their life 20")]
    [InlineData("{1}{R}{R}", "3 damage", "P1", "their life 17, Foe damage=0")]
    [InlineData("{1}{R}{R}", "3 damage", "Jace Beleren", "their life 20, Jace grave")]
    [InlineData("{1}{R}{R}{2}", "target player discards|4 damage|3 damage", "P1;Foe;P1", "their hand 2, Opt grave, Foe damage=4, their life 17")]
    public void Collective_Defiance_escalates(string mana, string modes, string aims, string after) =>
        Played("Collective Defiance", mana, modes, aims, "hand Shock, their hand Opt, their hand Swamp, their Foe 5/5, their Jace Beleren", after);

    [Theory]
    [InlineData("target opponent's hand", "Opt grave, Shock grave, hand 3, library 37, their hand 3")]
    [InlineData("discarded this way", "Opt grave, Shock grave, hand 2, library 38, their hand 3")]
    public void Borrowed_Knowledge_draws_as_many_as_they_hold_or_i_discarded(string modes, string after) =>
        Played("Borrowed Knowledge", "{2}{R}{W}", modes, modes.StartsWith("target") ? "P1" : "", "hand Opt, hand Shock, their hand Plains, their hand Plains, their hand Plains", after);

    [Fact]
    public void Borrowed_Knowledge_with_an_empty_hand_still_draws_what_they_hold() =>
        Played("Borrowed Knowledge", "{2}{R}{W}", "target opponent's hand", "P1", "their hand Plains, their hand Plains", "hand 2, their hand 2");

    [Theory]
    [InlineData("discards a card", "Opt grave, hand 0, Shock grave, their hand 0, life 20, their life 17, Foe field")]
    [InlineData("loses 1 life and draws", "life 19, their life 16, hand 2, their hand 2, Mine field")]
    [InlineData("sacrifices a creature", "Mine grave, Foe grave, Kept field, Opt hand, life 20, their life 17")]
    [InlineData("discards a card|loses 1 life and draws|sacrifices a creature", "Opt grave, hand 1, their hand 1, life 19, their life 16, Mine grave, Foe grave")]
    [InlineData("Choose no mode", "hand 1, their hand 1, life 20, their life 17, Mine field")]
    public void Rankle_Master_of_Pranks_does_any_number(string modes, string after)
    {
        var game = Open(modes, me: new Do("Mine"), them: new Do("Foe"));
        Lay(game, "Mine 2/2, hand Opt, their Foe 2/2, their Kept 5/5, their hand Shock");
        var it = Buy(game, "Rankle, Master of Pranks", "{2}{B}{B}");
        Assert.Equal(("3/3 Black Creature Faerie Rogue", true, true), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Haste")));
        Fights(game, "Rankle");
        Shows(game, after);
    }

    [Fact]
    public void VGer_looks_at_their_hand_and_draws()
    {
        var game = Open("target opponent's hand", "P1");
        Lay(game, "their hand Opt, their hand Plains, their Foe 2/2");
        var it = Buy(game, "V'Ger, the Intruder", "{6}{U}");
        Assert.Equal(("5/7 Blue Artifact Creature Construct", true), (Looks(game, it), Has(game, it, "Flying")));
        Shows(game, "hand 1, their hand 2, Foe 2/2, aimed P1");
        Assert.Equal(2, game.Log.OfType<Revealed>().Where(x => x.To == P0).SelectMany(x => x.Objects).Distinct().Count());
    }

    [Fact]
    public void VGer_weakens_their_creatures_until_my_next_turn()
    {
        var game = Open("get -1/-0|get -1/-0");
        Lay(game, "their Foe 2/2, Mine 2/2");
        var it = Put(game, "V'Ger, the Intruder");
        Settle(game);
        Shows(game, "Foe 1/2, Mine 2/2");
        Until(game, Step.DeclareAttackers, "V'Ger");
        Shows(game, "Foe 0/2");
        Lay(game, "their Late 2/2");
        Next(game, P1);
        Shows(game, "Foe 0/2, Late 2/2");
        Next(game, P0);
        Shows(game, "Foe 2/2, hand 0");
    }

    [Theory]
    [InlineData("counter target", "Shock", true, "{R}", "life 20, Shock grave, their life 20")]
    [InlineData("counter target", "Shock", true, "{R}{2}", "life 18, Shock grave")]
    [InlineData("counter target", "Shock", false, "{R}{2}", "life 20, Shock grave")]
    [InlineData("-2/-2", "Foe", true, "{R}", "Foe 1/1, life 18")]
    [InlineData("mill three", "", true, "{R}", "One grave, Two grave, Three grave, Four hand, hand 1, life 18")]
    public void Theorix_Charm_counters_shrinks_or_mills(string modes, string aims, bool pays, string mana, string after)
    {
        var game = Open(modes, aims, them: new Do("P0", yes: pays));
        Lay(game, "top Four 4/4, top Three 3/3, top Two 2/2, top One 1/1, their Foe 3/3, their hand Shock");
        PlayFrom(game, "Shock", "{R}", P1, settle: false);
        Pool(game, mana.Replace("{R}", ""), P1);
        Buy(game, "Theorix Charm", "{U}{B}");
        Shows(game, after);
        Next(game, P1);
        Shows(game, "Foe 3/3");
    }

    [Theory]
    [InlineData("spirit|sacrifice a permanent", "", "Spirit", "tokens 0, hand 2, Mine field")]
    [InlineData("spirit|sacrifice a permanent", "", "Swamp", "tokens 1, hand 2, Swamp grave")]
    [InlineData("spirit|get +1/+0", "", "", "tokens 1, Mine 3/2, Mine +Indestructible, Mine +Haste, Foe 2/2")]
    [InlineData("3 damage|sacrifice a permanent", "Foe;P0", "Mine", "Foe grave, life 23, Mine grave, hand 2")]
    [InlineData("3 damage|sacrifice a permanent", "P1;P1", "Mine", "their life 20, hand 2")]
    public void Lorehold_Command_does_two_of_four(string modes, string aims, string gives, string after)
    {
        var game = Open(modes, aims, new Do(gives));
        Lay(game, "Mine 2/2, Swamp, their Foe 2/2");
        Buy(game, "Lorehold Command", "{3}{R}{W}");
        Shows(game, after);
        Assert.All(Tokens(game), x => Assert.Equal((modes.EndsWith("+1/+0") ? "4/2" : "3/2") + " White Red Creature Spirit", Looks(game, x.Id)));
        Next(game, P1);
        Shows(game, "Foe 2/2");
    }

    [Theory]
    [InlineData("sacrifices a creature", "Small|Two", "Two grave, One field, Small field, Mine field, tokens 0, Dead grave")]
    [InlineData("sacrifices a creature", "Small|One", "Two field, One grave, Small field")]
    [InlineData("exile all opponents", "", "tokens 4, Dead exile, Dull exile, Shock exile, Own grave, One field")]
    public void Szats_Will_takes_the_strongest_or_the_graveyard(string modes, string gives, string after)
    {
        var game = Open(modes, them: new Do(gives));
        Lay(game, "Mine 9/9, their One 5/1, their Two 5/5, their Small 1/1, their grave Dead 4/1, their grave Dull 2/7, their grave Shock, grave Own 6/6");
        Buy(game, "Szat's Will", "{4}{B}");
        Shows(game, after);
        Assert.Single(Said(game).Offered);
        Assert.All(Tokens(game), x => Assert.Equal("0/1 Black Creature Thrull", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData("top Third 1/1, top Swamp, top Island", true, "Island hand, Swamp hand, Mine x0, Third top")]
    [InlineData("top Third 1/1, top Leaf 1/1, top Island", true, "Island hand, Mine x1, Leaf grave")]
    [InlineData("top Third 1/1, top Leaf 1/1", false, "Leaf top, Mine x2, hand 0")]
    [InlineData("top Third 1/1, top Leaf 1/1", true, "Leaf grave, Third grave, Mine x2")]
    public void Over_the_Edge_explores_twice(string board, bool buries, string after)
    {
        var game = Open("explores", "Mine", new Do(yes: buries));
        Lay(game, board + ", Mine 2/2, their Foe 2/2");
        Buy(game, "Over the Edge", "{1}{G}");
        Shows(game, after + ", aimed Mine");
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Shrine")]
    public void Over_the_Edge_destroys_an_artifact_or_enchantment(string aims) =>
        Played("Over the Edge", "{1}{G}", "destroy target", aims, "their Relic is Artifact, their Shrine is Enchantment, their Foe 2/2, Mine 1/1", aims + " grave, Mine x0, aimed Relic|Shrine");

    [Theory]
    [InlineData("target opponents", "P1", "Two", "Two grave, One field, Small field, their life 17, life 20, Mine field")]
    [InlineData("target opponents", "P1", "Small", "Two field, One grave, Small field, their life 17")]
    [InlineData("target opponents", "-", "Two", "Two field, their life 20")]
    [InlineData("return target", "Dead", "", "Dead field, Dead mine, Theirs grave, their life 20")]
    public void Will_of_the_Abzan_takes_the_strongest_or_returns_one(string modes, string aims, string gives, string after) =>
        Played("Will of the Abzan", "{3}{B}", modes, aims, "Mine 9/9, their One 5/1, their Two 5/5, their Small 1/1, grave Dead 4/4, grave Shock, their grave Theirs 1/1", after, them: new Do(gives));

    [Theory]
    [InlineData("copy of target|haste", "Gob;P0", "tokens 1, Gob 2/2, Mine 3/3, Mine +Haste, Foe 2/2, Foe -Haste")]
    [InlineData("artifact or creature|mills five", "Relic;P1", "Relic grave, Boggart hand, Theirs library, their library 41, Shock grave, Old grave, their hand 1")]
    [InlineData("artifact or creature|mills five", "Foe;P0", "Foe grave, Tarfire hand, Own hand, Swamp grave, library 40, hand 2")]
    public void Grubs_Command_does_two_of_four(string modes, string aims, string after)
    {
        var game = Played("Grub's Command", "{3}{B}{R}", modes, aims,
            "top Opt, top Shock, top Swamp, top Tarfire, top Own 1/1 Goblin, their top Theirs 1/1 Goblin, their top Plains, their top Opt, their top Shock, their top Foe2 2/2, their top Boggart 1/1 Goblin, their grave Old 1/1 Goblin, Gob 1/1 Goblin, Mine 2/2, their Foe 2/2, their Relic is Artifact", after);
        Assert.All(Tokens(game), x => Assert.Equal(("Gob", "2/2"), (x.Card.Name, PT(game, x.Id))));
        Next(game, P1);
        Shows(game, "Mine 2/2, Mine -Haste");
    }

    [Theory]
    [InlineData(true, "Swamp", "Swamp field, Swamp tapped, Island grave, Leaf grave, library 41")]
    [InlineData(true, "Island", "Island field, Island tapped, Swamp grave")]
    [InlineData(false, "", "Swamp grave, Island grave, Leaf grave, library 41")]
    public void Wreck_and_Rebuild_mills_five_and_rebuilds_a_land(bool yes, string aims, string after)
    {
        var game = Open("mill five", aims, new Do(yes: yes));
        Lay(game, "top Opt, top Shock, top Leaf 1/1, top Swamp, grave Island, their grave Plains, top Foe 1/1, top Foe 1/1");
        Buy(game, "Wreck and Rebuild", "{1}{R}{G}");
        Shows(game, after);
    }

    [Fact]
    public void Wreck_and_Rebuild_destroys_twice_with_flashback()
    {
        var game = Open("destroy target|destroy target", "Relic;Shrine");
        Lay(game, "their Relic is Artifact, their Shrine is Enchantment");
        Buy(game, "Wreck and Rebuild", "{1}{R}{G}");
        Shows(game, "Relic grave, Wreck and Rebuild grave");
        Assert.False(MayPlay(game, "Wreck and Rebuild", "{2}{R}{G}"));
        PlayFrom(game, "Wreck and Rebuild", "{3}{R}{G}");
        Shows(game, "Shrine grave, Wreck and Rebuild exile");
    }

    [Theory]
    [InlineData("+4/+0", "Mine", "Mine 6/2, Mine +Trample, Foe 2/2")]
    [InlineData("two target creatures", "Mine|Foe", "Mine 4/2, Mine +Trample, Foe 4/2, Foe +Trample, Other 2/2, Other -Trample")]
    public void Invigorated_Rampage_lifts_one_or_two(string modes, string aims, string after)
    {
        var game = Played("Invigorated Rampage", "{1}{R}", modes, aims, "Mine 2/2, Other 2/2, their Foe 2/2", after);
        Next(game, P1);
        Shows(game, "Mine 2/2, Mine -Trample");
    }

    [Fact]
    public void Invigorated_Rampage_needs_two_targets_and_still_lifts_the_one_left()
    {
        var game = Open("two target creatures", "Mine|Foe");
        Lay(game, "Mine 2/2, their Foe 2/2");
        Buy(game, "Invigorated Rampage", "{1}{R}", settle: false);
        Dies(game, Id(game, "Foe"));
        Shows(game, "Mine 4/2, Mine +Trample");
        game = Played("Invigorated Rampage", "{1}{R}", "two target creatures", "Mine", "Mine 2/2", "Mine 6/2");
        Assert.Empty(Said(game).Offered);
    }

    [Fact]
    public void Heroes_Hangout_exiles_two_and_lets_me_play_one()
    {
        var game = Open("exile the top two", "Shock");
        Lay(game, "top Third 1/1, top Opt, top Shock");
        Buy(game, "Heroes' Hangout", "{R}");
        Shows(game, "Shock exile, Opt exile, Third top");
        Assert.False(MayPlay(game, "Opt", "{U}"));
        Next(game, P1); Next(game, P0);
        Assert.True(MayPlay(game, "Shock", "{R}"));
        Next(game, P1);
        Assert.False(MayPlay(game, "Shock", "{R}"));
    }

    [Theory]
    [InlineData("Mine|Foe", "Mine 3/2, Mine +FirstStrike, Foe 3/2, Foe +FirstStrike, Other 2/2")]
    [InlineData("Mine", "Mine 3/2, Mine +FirstStrike, Foe 2/2, Foe -FirstStrike")]
    public void Heroes_Hangout_lifts_one_or_two(string aims, string after)
    {
        var game = Played("Heroes' Hangout", "{R}", "one or two", aims, "Mine 2/2, Other 2/2, their Foe 2/2", after);
        Next(game, P1);
        Shows(game, "Mine 2/2, Mine -FirstStrike");
        Assert.False(Castable("Heroes' Hangout", "{1}", "Mine 2/2"));
    }

    [Theory]
    [InlineData("get +1/+1", "", "Mine 4/4, Mine +Trample, Foe 2/2, hand 0, life 20")]
    [InlineData("draw a card", "", "hand 1, Mine 3/3, life 20")]
    [InlineData("gain 3 life", "", "life 23, hand 0")]
    public void Glorious_Sunrise_rises_each_combat_of_mine(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 3/3, their Foe 2/2");
        Buy(game, "Glorious Sunrise", "{3}{G}{G}");
        Next(game, P1);
        Begin(game, Step.BeginCombat, P1);
        Assert.Empty(Said(game).Offered);
        Next(game, P0);
        Begin(game, Step.BeginCombat);
        Shows(game, after);
        Next(game, P1);
        Shows(game, "Mine 3/3, Mine -Trample");
    }

    [Fact]
    public void Glorious_Sunrise_draws_nothing_without_a_creature_of_power_three()
    {
        var game = Open("draw a card");
        Lay(game, "Mine 2/5, their Foe 3/3");
        Put(game, "Glorious Sunrise");
        Begin(game, Step.BeginCombat);
        Shows(game, "hand 0");
        Assert.Single(Said(game).Offered);
    }

    [Fact]
    public void Glorious_Sunrise_makes_a_land_tap_for_three_green()
    {
        var game = Open("target land", "Swamp");
        Lay(game, "Swamp, their Plains");
        Put(game, "Glorious Sunrise");
        Assert.Equal("B", TapsFor(game, Id(game, "Swamp")));
        Begin(game, Step.BeginCombat);
        Assert.Equal("Plains|Swamp", Said(game).Seen[0]);
        Assert.Equal("BG", TapsFor(game, Id(game, "Swamp")));
        Begin(game, Step.Main2);
        Lay(game, "hand Leaf 3/3 Bear green {G}{G}{G}");
        PlayFrom(game, "Leaf", "");
        Shows(game, "Leaf field, Swamp tapped");
        Next(game, P1);
        Assert.Equal("B", TapsFor(game, Id(game, "Swamp")));
    }

    [Theory]
    [InlineData("target human", "Human", "Human 3/3, Human +Indestructible, Bear 2/2, Bear -Indestructible", "Human")]
    [InlineData("non-human", "Bear", "Bear 3/3, Bear +Indestructible, Human 2/2", "Bear")]
    [InlineData("target human|non-human", "Human;Bear", "Human 3/3, Bear 3/3, Bear +Indestructible", "Human")]
    public void Fight_as_One_lifts_a_human_and_another(string modes, string aims, string after, string among)
    {
        var game = Played("Fight as One", "{W}", modes, aims, "Human 2/2 Human-Knight, Bear 2/2, their Foe 2/2 Human, their Wolf 2/2 Wolf", $"{after}, aimed {among}");
        Next(game, P1);
        Shows(game, "Human 2/2, Bear 2/2, Bear -Indestructible, Human -Indestructible");
    }

    [Theory]
    [InlineData("nonattacking", "Home", "Home +Reach, Home +Deathtouch, Home untapped, Home 2/2, Mine -Deathtouch", "Foe|Home")]
    [InlineData("target attacking", "Mine", "Mine 4/4, Mine +Trample, Home tapped, Home -Reach", "Mine|Other")]
    public void Ruthless_Instincts_helps_who_attacks_or_who_does_not(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 2/2, Other 2/2, tapped Home 2/2, their Foe 2/2");
        Until(game, Step.DeclareAttackers, "Mine|Other");
        Buy(game, "Ruthless Instincts", "{2}{G}");
        Shows(game, $"{after}, aimed {among}");
        game.Emit(new CombatEnded());
        Next(game, P1);
        Shows(game, "Mine 2/2, Mine -Trample, Home -Reach");
    }

    [Fact]
    public void Frostcliff_Siege_of_the_Jeskai_draws_once_for_all_that_hit()
    {
        var game = Open(says: "Jeskai");
        Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2");
        Buy(game, "Frostcliff Siege", "{1}{U}{R}");
        Shows(game, "Mine 2/2, Mine -Trample");
        Fights(game, "Mine|Other");
        Shows(game, "hand 1, their life 16");
        Hit(game, Id(game, "Mine"), P1, 1, combat: false);
        Shows(game, "hand 1");
        Next(game, P1);
        Hit(game, Id(game, "Foe"), P0, 1);
        Shows(game, "hand 1");
    }

    [Fact]
    public void Frostcliff_Siege_of_the_Temur_lifts_and_hastens()
    {
        var game = Open(says: "Temur");
        Lay(game, "Mine 2/2, their Foe 2/2");
        Buy(game, "Frostcliff Siege", "{1}{U}{R}");
        Lay(game, "Late 1/1");
        Shows(game, "Mine 3/2, Mine +Trample, Mine +Haste, Late 2/1, Foe 2/2, Foe -Haste");
        Fights(game, "Mine");
        Shows(game, "hand 0, their life 17");
    }

    [Theory]
    [InlineData("stun counter", "Foe", "Foe tapped, Foe stun=1, Foe damage=0", "Foe|Mine")]
    [InlineData("3 damage", "Mine", "Mine grave, Foe untapped", "Mine")]
    public void Set_Phasers_to_stun_or_kill(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 3/3, their Foe 3/3");
        Until(game, Step.DeclareAttackers, "Mine");
        Buy(game, "Set Phasers to . . .", "{W}");
        Shows(game, $"{after}, aimed {among}");
        game.Emit(new CombatEnded());
        if (aims != "Foe")
            return;
        Untaps(game, P1);
        Shows(game, "Foe tapped, Foe stun=0");
        Untaps(game, P0); Untaps(game, P1);
        Shows(game, "Foe untapped");
    }

    /// <summary>The next turn, this player's, through its untap step.</summary>
    static void Untaps(Game game, PlayerId whose)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        Combat(game, Step.Untap, []);
    }

    [Theory]
    [InlineData("counter target", "Shock", "{2}", "life 20, hand 0")]
    [InlineData("counter target", "Shock", "{3}", "life 18, hand 0")]
    [InlineData("tap up to one", "Foe", "", "Foe tapped, Foe stun=1, hand 1")]
    [InlineData("tap up to one", "-", "", "Foe untapped, hand 1")]
    public void Consider_the_Prime_Directive_interferes_or_observes(string modes, string aims, string theirs, string after)
    {
        var game = Open(modes, aims, them: new Do("P0"));
        Lay(game, "their Foe 2/2, their hand Shock");
        PlayFrom(game, "Shock", "{R}", P1, settle: false);
        Pool(game, theirs, P1);
        Buy(game, "Consider the Prime Directive", "{2}{U}");
        Shows(game, after);
    }

    [Fact]
    public void Consider_the_Prime_Directive_draws_nothing_with_its_target_gone()
    {
        var game = Open("tap up to one", "Foe");
        Lay(game, "their Foe 2/2");
        Buy(game, "Consider the Prime Directive", "{2}{U}", settle: false);
        Dies(game, Id(game, "Foe"));
        Shows(game, "hand 0");
    }

    [Theory]
    [InlineData("{1}{U}", "gets -6/-0", "Foe", "Foe -4/5")]
    [InlineData("{1}{U}", "switch", "Foe", "Foe 5/2")]
    [InlineData("{1}{U}{B}", "entwine", "Foe;Foe", "Mine untapped")]
    public void Twisted_Reflection_switches_power_and_toughness(string mana, string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "their Foe 2/5, Mine 1/3");
        Buy(game, "Twisted Reflection", mana, settle: false);
        ResolveTop(game);
        Shows(game, $"Mine 1/3, {after}");
        if (modes == "switch")
        {
            game.Emit(new TemporaryEffectAdded(new TemporaryEffect(Id(game, "Foe"), 2, 0, [], game.State.Turn)));
            Shows(game, "Foe 5/4");
        }
        Settle(game);
        Shows(game, modes == "entwine" ? "Foe grave" : "Foe field");
        if (modes == "entwine") return;
        Next(game, P1);
        Shows(game, "Foe 2/5");
    }

    [Theory]
    [InlineData("counter target", "Shock", "life 20, Foe untapped")]
    [InlineData("one or two", "Foe|Other", "Foe tapped, Other tapped, Third untapped, life 18")]
    [InlineData("one or two", "Foe", "Foe tapped, Other untapped, life 18")]
    [InlineData("counter target|one or two", "Shock;Foe", "Foe tapped, Other untapped, life 20")]
    public void Amazing_Acrobatics_counters_and_taps(string modes, string aims, string after)
    {
        var game = Open(modes, aims, them: new Do("P0"));
        Lay(game, "their Foe 2/2, their Other 2/2, their Third 2/2, their casts Shock");
        Buy(game, "Amazing Acrobatics", "{1}{U}{U}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("tap all spirits", "Ghost tapped, Spook tapped, Bear untapped, Foe untapped, Shrine untapped")]
    [InlineData("non-spirit", "Ghost untapped, Spook untapped, Bear tapped, Foe tapped, Shrine untapped, Swamp untapped")]
    public void Aether_Shockwave_taps_spirits_or_the_others(string modes, string after) =>
        Played("Aether Shockwave", "{3}{W}", modes, "", "Ghost 1/1 Spirit, Bear 2/2, their Spook 1/1 Human-Spirit, their Foe 2/2, Shrine is Enchantment, Swamp", after);

    [Theory]
    [InlineData("+1/+1 counter", "Rock", "Rock x1, tokens 1", "Incubator|Mine|Rock|Seedpod Caretaker")]
    [InlineData("transform", "Incubator", "Rock x0, tokens 1", "")]
    public void Seedpod_Caretaker_grows_or_hatches(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        Cast(game, "Eyes of Gitaxias");
        Lay(game, "Rock is Artifact, Mine 2/2, their Foe 2/2, their Relic is Artifact");
        Next(game, P1);
        Cast(game, "Eyes of Gitaxias", P1);
        Next(game, P0);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal("Colorless Artifact Incubator", Looks(game, token));
        Assert.Equal("2/2 White Creature Cleric Phyrexian", Looks(game, Buy(game, "Seedpod Caretaker", "{2}{W}")));
        Shows(game, after);
        if (among != "") Assert.Equal(among, Said(game).Seen[0]);
        Assert.Equal(aims == "Rock" ? "Colorless Artifact Incubator" : "3/3 Colorless Artifact Creature Phyrexian", Looks(game, token));
        Assert.Equal("Colorless Artifact Incubator", Looks(game, Assert.Single(Tokens(game, P1)).Id));
    }

    [Theory]
    [InlineData("Foe 2/2", "{2}", "Foe grave, Mine field", 1)]
    [InlineData("Foe 2/2", "{3}", "Foe field, Mine field", 1)]
    [InlineData("Hall of Triumph", "{2}", "Hall grave, Mine field", 1)]
    [InlineData("Divination", "{2}", "Divination grave, their hand 2, Mine -3/5", 0)]
    public void Icy_Reception_counters_a_creature_or_legendary_spell_unless_they_pay(string spell, string theirs, string after, int asked)
    {
        var game = Open("counter target", asked == 1 ? spell.Split(" 2/2")[0] : "Mine", them: new Do(says: "blue"));
        Next(game, P1);
        Lay(game, "Mine 2/5, their casts " + spell);
        Pool(game, theirs, P1);
        Buy(game, "Icy Reception", "{1}{U}");
        Shows(game, after);
        Assert.Equal(asked, Said(game).Offered.Count);
    }

    [Theory]
    [InlineData(2, "tap x", "Foe|Swamp", "Foe tapped, Swamp tapped, Rock untapped, Worn tapped, Dull tapped")]
    [InlineData(2, "untap x", "Worn|Dull", "Worn untapped, Dull untapped, Last tapped, Foe untapped")]
    [InlineData(1, "untap x", "Foe", "Foe untapped, Worn tapped, Dull tapped")]
    public void Reality_Spasm_taps_or_untaps_x_permanents(int x, string modes, string aims, string after)
    {
        var game = Played("Reality Spasm", $"{{U}}{{U}}{{{x}}}", modes, aims, "Swamp, Rock is Artifact, tapped Worn 1/1, tapped Dull 1/1, tapped Last 1/1, their Foe 2/2", after, new Do(number: x));
        Assert.Equal("Dull|Foe|Last|Rock|Swamp|Worn", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("Tap target", "Foe", "Foe tapped, Worn tapped")]
    [InlineData("Untap target", "Worn", "Worn untapped, Foe untapped")]
    public void Giant_Sized_Flying_Ant_comes_at_any_time_to_tap_or_untap(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "tapped Worn 1/1, Swamp, their Foe 2/2, their Plains");
        Next(game, P1);
        var it = Buy(game, "Giant-Sized Flying Ant", "{3}{U}");
        Shows(game, after + ", aimed Foe|Giant-Sized Flying Ant|Worn");
        Assert.Equal(("3/2 Blue Creature Insect", true), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("3/3", "3/3", false, false)]
    [InlineData("2/2", "2/2", true, false)]
    [InlineData("1/6", "1/6", false, true)]
    public void Primal_Plasma_is_one_of_three_creatures(string says, string now, bool flies, bool defends)
    {
        var game = Open(says: says);
        Lay(game, "hand Primal Plasma");
        Assert.Equal("0/0", PT(game, Id(game, "Primal Plasma")));
        var it = Buy(game, "Primal Plasma", "{3}{U}");
        Assert.Equal((now + " Blue Creature Elemental Shapeshifter", flies, defends), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Defender")));
        Next(game, P1);
        Assert.Equal(now, PT(game, it));
        game.MoveToZone(it, Zone.Hand, P0);
        Assert.Equal(("0/0", false, false), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Defender")));
    }

    [Fact]
    public void Primal_Plasma_copied_has_the_abilities_chosen_for_it_and_a_size_of_its_own()
    {
        var game = Open(says: "2/2", them: new Do("Primal Plasma", says: "3/3"));
        Buy(game, "Primal Plasma", "{3}{U}");
        Next(game, P1);
        var copy = Cast(game, "Clone", P1);
        Assert.Equal(("3/3 Blue Creature Elemental Shapeshifter", true), (Looks(game, copy), Has(game, copy, "Flying")));
    }

    [Theory]
    [InlineData("Manor Gate", "Blue", "GU", "Green")]
    [InlineData("Manor Gate", "Red", "GR", "Green")]
    [InlineData("Cliffgate", "White", "RW", "Red")]
    [InlineData("Cliffgate", "Green", "GR", "Red")]
    public void Manor_Gate_and_Cliffgate_tap_for_their_own_color_or_the_chosen(string card, string says, string taps, string never)
    {
        var asked = new Colored(new Do(says: says));
        var game = Start(asked);
        var it = PlayLand(game, card);
        Assert.True(Tapped(game, it));
        Assert.Equal(taps, TapsFor(game, it));
        Assert.Equal("Colorless Land Gate", Looks(game, it));
        Assert.Equal(new[] { "Black", "Blue", "Green", "Red", "White" }.Except([never]), asked.Options.Order());
    }

    /// <summary>Answers as another does, and keeps the options of the last choice among several.</summary>
    sealed class Colored(IDecisionMaker by) : IDecisionMaker
    {
        public List<string> Options { get; private set; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne one)
                Options = [.. one.Options];
            return by.Decide(state, decision);
        }
    }

    [Fact]
    public void Goblin_Diplomats_sends_every_creature_to_attack_also_one_that_comes_later()
    {
        var game = Open();
        var goblins = Put(game, "Goblin Diplomats");
        Lay(game, "Mine 2/2, their Foe 2/2");
        Next(game, P1);
        Pay(game, goblins, "{T}");
        Lay(game, "their Late 1/1");
        Until(game, Step.DeclareAttackers, "");
        Assert.Equal("Foe|Late", Attacking(game));
        game.Emit(new CombatEnded());
        Next(game, P0);
        Until(game, Step.DeclareAttackers, "");
        Assert.Equal("", Attacking(game));
    }

    [Fact]
    public void Predatory_Rampage_has_a_creature_that_comes_later_block_too()
    {
        var game = Open();
        Lay(game, "Mine 2/2, their Foe 2/2");
        Buy(game, "Predatory Rampage", "{3}{G}{G}");
        Lay(game, "their Late 1/1, their tapped Worn 1/1");
        Until(game, Step.DeclareBlockers, "Mine");
        Assert.Equal("Foe|Late", string.Join("|", game.State.Battlefield.Where(x => x.Blocks(Id(game, "Mine"))).Select(x => x.Card.Name)));
        game.Emit(new CombatEnded());
        Next(game, P1); Next(game, P0);
        Until(game, Step.DeclareBlockers, "Mine");
        Assert.DoesNotContain(game.State.Battlefield, x => x.Blocks(Id(game, "Mine")));
    }

    [Theory]
    [InlineData(false, "Flickering Spirit field, Flickering Spirit x0")]
    [InlineData(true, "Flickering Spirit grave")]
    public void Flickering_Spirit_returns_unless_it_has_died_since(bool dies, string after)
    {
        var game = Open();
        var it = Put(game, "Flickering Spirit");
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{3}{W}", settle: false);
        if (dies) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Shows(game, after);
    }

    [Fact]
    public void Kamahls_Will_wakes_lands_that_keep_their_land_types()
    {
        var game = Open("target lands", "Swamp|Hidden Courtyard", new Do(few: true));
        Lay(game, "Swamp, Hidden Courtyard, Plains, Mine 2/2");
        Cast(game, "Kamahl's Will");
        Assert.Equal(("1/1 Colorless Creature Land Elemental Swamp", "1/1 Colorless Creature Land Cave Elemental"), (Looks(game, Id(game, "Swamp")), Looks(game, Id(game, "Hidden Courtyard"))));
        Assert.Equal("B", TapsFor(game, Id(game, "Swamp")));
        Shows(game, "Swamp +Haste, Swamp +Vigilance, Swamp +Indestructible");
        Assert.Equal("Colorless Land Plains", Looks(game, Id(game, "Plains")));
        Next(game, P1);
        Assert.Equal("Colorless Land Swamp", Looks(game, Id(game, "Swamp")));
    }

    [Fact]
    public void Primal_Clay_copied_is_what_it_became_as_well()
    {
        var game = Open(says: "1/6", them: new Do("Primal Clay", says: "2/2"));
        Put(game, "Primal Clay");
        Assert.Equal("1/6 Colorless Artifact Creature Shapeshifter Wall", Looks(game, Id(game, "Primal Clay")));
        Next(game, P1);
        var copy = Cast(game, "Clone", P1);
        Assert.Equal(("2/2 Colorless Artifact Creature Shapeshifter Wall", true, true), (Looks(game, copy), Has(game, copy, "Defender"), Has(game, copy, "Flying")));
    }
}
