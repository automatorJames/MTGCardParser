using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 031: spells and abilities with modes: charms, commands, wills, interventions, inscriptions, sieges, entwine.</summary>
public sealed class Parcel031Tests : CardPlay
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
                    return new DecisionResponse(Yes: modes.StartsWith("entwine"));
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
    /// Puts down what is listed, in this order: "2 tapped Forest, their Foe 2/2, grave Shock, their hand Forest, exiled Opt, top Shock, outside Opt, grown Runt 1/1" (with a +1/+1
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
                else if (word == "outside") zone = Zone.Outside;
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
                var it = new ObjectId(game.State.NextObjectId);
                if (zone == Zone.Outside)
                    game.Emit(new ObjectCreated(new GameObject(it = new ObjectId(5_000_000 + all.Count), Card(rest), who, who, zone)));
                else
                    it = Put(game, Card(rest), who, zone);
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

    static ObjectId Id(Game game, string name) => game.State.All.Concat(game.State.Outside?.Values ?? []).Where(x => x.Card.Name.Split(" // ")[0] == name || x.OriginalCard?.Name == name).OrderBy(x => x.Zone == Zone.Library).Select(x => (ObjectId?)x.Id).FirstOrDefault() ?? throw new InvalidOperationException($"no {name}");

    /// <summary>What <paramref name="item"/> says, as it is: "Foe grave", "Foe 3/3", "Foe x2" (+1/+1 counters), "Foe +Flying", "Foe tapped", "Foe theirs", "life 23", "their hand 2".</summary>
    static string AsItIs(Game game, string item)
    {
        if (item.StartsWith("aimed"))
            return $"aimed {string.Join(";", Said(game).Seen)}".TrimEnd();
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
        }
        var id = Id(game, name);
        var it = game.State.Object(id);
        return name + " " + (what switch
        {
            _ when Regex.IsMatch(what, @"^-?\d+/-?\d+$") => PT(game, id),
            _ when Regex.IsMatch(what, @"^x\d+$") => $"x{Counters(game, id)}",
            _ when Regex.IsMatch(what, @"^d\d+$") => $"d{it.Damage}",
            _ when what.Contains('=') => $"{what.Split('=')[0]}={Counters(game, id, what.Split('=')[0])}",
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
        if (Symbols(mana).Sum(x => int.TryParse(x, out var generic) ? generic : 1) == Named(name).ManaCost.ManaValue && Named(name).ManaCost.X == 0)
        {
            foreach (var less in TooLittle(mana))
                Assert.False(Castable(game, card, less), $"castable for {less}");
            Pool(game, mana);
        }
        game.Take(offered, P0);
        Assert.NotEqual(Zone.Hand, In(game, card));
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static Game Played(string card, string mana, string modes, string aims, string board, string after, Do me = null, Do them = null, string late = "")
    {
        var game = Open(modes, aims, me, them);
        Lay(game, board);
        if (late != "") Put(game, Card(late.Replace("their ", "")), late.StartsWith("their") ? P1 : P0);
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

    static string Token(Game game, PlayerId? of = null) => Looks(game, Assert.Single(Tokens(game, of)).Id);

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    /// <summary>The next turn, this player's, through its untap step.</summary>
    static void Untaps(Game game, PlayerId whose)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        Combat(game, Step.Untap, []);
    }

    static void Controls(Game game, ObjectId id, PlayerId who) => game.Emit(new ControlChanged(id, who));

    [Fact]
    public void Burn_Down_the_House_deals_five_to_each_creature_and_planeswalker()
    {
        var game = Open("5 damage");
        var karn = Lay(game, "Mine 2/2, their Foe 5/5, their Big 6/6, their Jace Beleren, their Rock is Artifact, Karn Liberated")[^1];
        var had = Loyalty(game, karn);
        Buy(game, "Burn Down the House", "{3}{R}{R}");
        Shows(game, $"Mine grave, Foe grave, Big d5, Jace Beleren grave, Rock field, Karn Liberated loyalty={had - 5}, life 20, their life 20");
    }

    [Fact]
    public void Burn_Down_the_House_makes_three_hasty_Devils_that_ping_as_they_die()
    {
        var game = Played("Burn Down the House", "{3}{R}{R}", "create three", "P1;Foe", "Mine 2/2, their Foe 2/1", "tokens 3, Mine -Haste, Foe -Haste, Foe field");
        var devils = Tokens(game).Select(x => x.Id).ToList();
        Assert.All(devils, x => Assert.Equal(("1/1 Red Creature Devil", true), (Looks(game, x), Has(game, x, "Haste"))));
        Dies(game, devils[0]);
        Dies(game, devils[1]);
        Shows(game, "their life 19, Foe grave");
        Next(game, P1);
        Assert.False(Has(game, devils[2], "Haste"));
    }

    [Theory]
    [InlineData("create a 1/1", "", "life 20, hand 0, tokens 1, grave 1, their grave 2")]
    [InlineData("draw a card", "", "life 19, hand 1, tokens 0, grave 1, their grave 2, their life 20")]
    [InlineData("exile target player", "P1", "life 20, hand 0, tokens 0, grave 1, their grave 0, Theirs exile, aimed P0|P1")]
    [InlineData("exile target player", "P0", "grave 0, their grave 2")]
    public void Callous_Bloodmage_makes_a_Pest_draws_or_exiles_a_graveyard(string modes, string aims, string after)
    {
        var game = Played("Callous Bloodmage", "{2}{B}", modes, aims, "grave Mine 1/1, their grave Theirs 1/1, their grave Shock", after);
        if (!modes.StartsWith("create")) return;
        Assert.Equal("1/1 Black Green Creature Pest", Token(game));
        Dies(game, Tokens(game)[0].Id);
        Shows(game, "life 21, their life 20");
    }

    [Theory]
    [InlineData("double strike", "their life 16, hand 1, grave 0, tokens 0, Mine +DoubleStrike")]
    [InlineData("create phobos", "their life 18, hand 1, grave 0, tokens 1, Mine -DoubleStrike")]
    [InlineData("discard two", "their life 18, hand 2, grave 1, tokens 0, Mine -DoubleStrike")]
    public void The_Spear_of_Leonidas_does_one_of_three_as_the_wearer_attacks(string modes, string after)
    {
        var game = Open(modes, "Mine");
        var mine = Lay(game, "Mine 2/2")[0];
        var spear = Buy(game, "The Spear of Leonidas", "{2}{R}");
        Pay(game, spear, "{2}");
        Assert.Equal(mine, game.State.Object(spear).AttachedTo);
        Lay(game, "hand Shock, Other 1/1");
        Fight(game, [mine]);
        Shows(game, after);
        if (modes.StartsWith("create"))
        {
            var phobos = Assert.Single(Tokens(game));
            Assert.Equal(("Phobos", "3/2 Red Creature Horse", true), (phobos.Card.Name, Looks(game, phobos.Id), phobos.Card.Supertypes.Contains("Legendary")));
        }
        Next(game, P1); Next(game, P0);
        Shows(game, "Mine -DoubleStrike");
        Fight(game, [Id(game, "Other")]);
        Assert.Equal(modes.StartsWith("create") ? 1 : 0, Tokens(game).Count);
    }

    [Theory]
    [InlineData("creates x|exile target creature", "P1;Two", "their tokens 2, tokens 0, Two exile, Three field, aimed P0|P1;Mine|Two")]
    [InlineData("exile target creature|creates x", "P1;Two", "their tokens 2, Two exile")]
    [InlineData("scries x|exile up to x", "P0;Dead|Shock;Best", "hand 1, Best library, Good hand, Dead exile, Shock exile, Left grave, aimed P0|P1;Dead|Left|Shock;Best|Good")]
    [InlineData("scries x|exile up to x", "P1;Dead", "their hand 1, hand 0, Dead exile, Shock grave, Left grave")]
    [InlineData("scries x|exile up to x", "P1;-", "their hand 1, Dead grave, Shock grave, Left grave")]
    public void Kozileks_Command_does_two_of_four(string modes, string aims, string after)
    {
        var game = Played("Kozilek's Command", "{4}", modes, aims, "Mine 1/1 Bear green {G}, their Two 2/2 Bear green {1}{G}, their Three 3/3 Bear green {2}{G}, grave Dead 1/1, their grave Shock, their grave Left 1/1, top Under 1/1, top Good 1/1, top Best 1/1", after);
        if (!modes.Contains("creates x")) return;
        var spawn = Tokens(game, P1)[0].Id;
        Assert.Equal("0/1 Colorless Creature Eldrazi Spawn", Looks(game, spawn));
        Pool(game, "", P1);
        Use(game, spawn, by: P1);
        Assert.Equal((21, 1), (game.P1().Pool.Total, Tokens(game, P1).Count));
    }

    [Fact]
    public void Kozileks_Command_wants_colorless_mana()
    {
        Assert.False(Castable("Kozilek's Command", "{R}{R}{R}{1}", "Mine 1/1"));
        Assert.True(Castable("Kozilek's Command", "{2}", "Mine 1/1"));
    }

    [Theory]
    [InlineData("discard a card", "Shock", "hand 1, Shock grave, tokens 0, Mine 2/2")]
    [InlineData("create a treasure", "", "hand 1, Shock hand, tokens 1, Treasure field, Mine 2/2")]
    [InlineData("wicked role", "Mine", "Shock hand, tokens 1, Mine 3/3, aimed Charming Scoundrel|Mine")]
    public void Charming_Scoundrel_loots_makes_a_Treasure_or_a_Wicked_Role(string modes, string aims, string after)
    {
        var game = Played("Charming Scoundrel", "{1}{R}", modes, aims, "Mine 2/2, their Foe 2/2, hand Shock", $"Charming Scoundrel +Haste, {after}");
        if (!modes.StartsWith("wicked")) return;
        var role = Assert.Single(Tokens(game));
        Assert.Equal("Colorless Enchantment Aura Role", Looks(game, role.Id));
        Dies(game, Id(game, "Mine"));
        Shows(game, "their life 19, life 20, tokens 0");
    }

    [Theory]
    [InlineData("jump kick|foot toss", "Rock;Mine;P1", "Rock grave, Mine grave, their life 18, Mine x0")]
    [InlineData("jump kick|dash attack", "Rock;Mine", "Rock grave, Mine 4/4, Mine x2, their life 20, aimed Rock;Mine")]
    [InlineData("dash attack|foot toss", "Mine;Mine;Foe", "Mine grave, Foe grave, Rock field")]
    [InlineData("foot toss|dash attack", "Mine;Mine;Foe", "Mine grave, Foe grave, Rock field")]
    [InlineData("foot toss|dash attack", "Mine;Idle;Mine", "Idle grave, Mine 4/4, Mine d1")]
    public void Special_Move_does_two_of_three_in_the_order_printed(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        var mine = Lay(game, "Mine 2/2, Idle 1/1, their Foe 4/4, their Rock is Artifact")[0];
        Combat(game, Step.DeclareAttackers, [mine]);
        Buy(game, "Special Move", "{2}{R}");
        Shows(game, after);
    }

    [Fact]
    public void Special_Move_can_grow_a_blocker_but_nothing_out_of_combat()
    {
        var game = Open("dash attack|jump kick", "Rock;Mine");
        var (mine, foe) = (Lay(game, "Mine 2/2, their Rock is Artifact")[0], Lay(game, "their Foe 4/4")[0]);
        game.Emit(new TurnBegan(2, P1));
        Combat(game, Step.DeclareAttackers, [foe]);
        Combat(game, Step.DeclareBlockers, [foe], (mine, foe));
        Buy(game, "Special Move", "{2}{R}");
        Shows(game, "Mine x2, aimed Rock;Mine");
        Assert.False(Castable("Special Move", "{2}{R}", "Mine 2/2, their Foe 4/4"));
        Assert.True(Castable("Special Move", "{2}{R}", "Mine 2/2, their Foe 4/4, Rock is Artifact"));
    }

    [Theory]
    [InlineData("discards any number", "P0;Shock|Dud", "hand 3, Shock grave, Dud grave, Keep hand, Foe field")]
    [InlineData("discards any number", "P0;-", "hand 3, Shock hand, Dud hand, Keep hand")]
    [InlineData("deals damage", "Foe", "Foe d1, hand 3, aimed Foe|Jace Beleren|Mine")]
    [InlineData("deals damage", "Jace Beleren", "Jace Beleren loyalty=2")]
    [InlineData("discards any number|deals damage", "P0;Foe;Shock|Dud", "hand 3, Foe grave, Shock grave")]
    [InlineData("deals damage|discards any number", "P0;Foe;Shock|Dud", "hand 3, Foe grave, Shock grave")]
    public void Steal_the_Show_discards_to_draw_then_burns_for_the_spells_buried(string modes, string aims, string after) =>
        Played("Steal the Show", "{2}{R}", modes, aims, "grave Opt, grave Dead 1/1, their grave Opt, hand Shock, hand Dud 1/1, hand Keep 1/1, Mine 1/1, their Foe 2/2, their Jace Beleren", after);

    [Fact]
    public void Steal_the_Show_has_the_other_player_choose_their_own_discards()
    {
        var game = Open("discards any number", "P1", them: new Do("Give"));
        Lay(game, "their hand Give 1/1, their hand Keep 1/1, their hand Give 1/1");
        Buy(game, "Steal the Show", "{2}{R}");
        Shows(game, "their hand 3, their grave 2, Keep hand, hand 0");
    }

    [Theory]
    [InlineData("draws three|sacrifices", true, "their hand 2, their grave 3, their library 37, Rock field, Relic field, their life 20")]
    [InlineData("draws three|sacrifices", false, "their hand 2, their grave 3, their library 37, Rock field, Relic field, their life 20")]
    [InlineData("sacrifices", true, "their hand 2, their grave 1, Rock grave, Relic field, Mox field, their tokens 1")]
    [InlineData("sacrifices", false, "their hand 2, their grave 1, Rock grave, Relic field, Mox field, their tokens 1")]
    [InlineData("deals damage", true, "their hand 2, their life 18, life 20, Rock field")]
    [InlineData("deals damage", false, "their hand 2, their life 18, life 20, Rock field")]
    public void Balor_attacking_or_dying_does_one_thing_to_the_one_opponent(string modes, bool attacks, string after)
    {
        var game = Open(modes, them: new Do("Treasure|Rock"));
        Enter(game, "Prosperous Pirates", P1);
        Dies(game, Tokens(game, P1)[0].Id);
        Dies(game, Id(game, "Prosperous Pirates"));
        game.MoveToZone(Id(game, "Prosperous Pirates"), Zone.Exile);
        Lay(game, "their Relic is Artifact, their Rock is Artifact, Mox is Artifact, their hand Shock, their hand Opt, hand Bolt 1/1");
        var it = Buy(game, "Balor", "{3}{R}{R}");
        Shows(game, "Balor +Flying, Balor 5/5");
        if (attacks) Attack(game, it); else Dies(game, it);
        Shows(game, after);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("exile target creature you control", "Mine", "Mine 2/2, Mine x0, Foe field, Foe d0")]
    [InlineData("deals damage", "Foe", "Mine 6/6, Foe grave, aimed Foe|Giant")]
    [InlineData("exile target creature you control|deals damage", "Mine;Foe", "Mine 2/2, Foe d3")]
    [InlineData("deals damage|exile target creature you control", "Mine;Foe", "Mine 2/2, Foe d3")]
    public void Go_Ninja_Go_blinks_and_then_strikes_for_the_greatest_power(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        var mine = Lay(game, "Mine 2/2, Three 3/1, their Foe 5/5, their Giant 9/9")[0];
        Count(game, mine, "+1/+1", 4);
        Buy(game, "Go Ninja Go", "{R}{W}");
        Shows(game, after);
    }

    [Fact]
    public void Go_Ninja_Go_gives_a_borrowed_creature_back_to_its_owner()
    {
        var game = Open("exile target creature you control|deals damage", "Loan;Foe");
        var loan = Lay(game, "their Loan 4/4, Mine 1/1, their Foe 5/5")[0];
        Controls(game, loan, P0);
        Buy(game, "Go Ninja Go", "{R}{W}");
        Shows(game, "Loan theirs, Loan field, Foe d1");
    }

    [Theory]
    [InlineData("1 damage", "Foe|Mine", "Foe grave, Mine grave, Other field, Rock field, aimed Foe|Mine|Other")]
    [InlineData("1 damage", "Foe", "Foe grave, Mine field, Other field")]
    [InlineData("1 damage", "-", "Foe field, Mine field, Other field")]
    [InlineData("exile target artifact", "Rock", "Rock exile, Foe field")]
    public void Cast_into_the_Fire_burns_up_to_two_or_exiles_an_artifact(string modes, string aims, string after) =>
        Played("Cast into the Fire", "{1}{R}", modes, aims, "Mine 1/1, their Foe 1/1, their Other 1/1, their Rock is Artifact", after);

    [Theory]
    [InlineData("surveil 2", "Best", "Best grave, Good hand, hand 1, Under top")]
    [InlineData("1 damage", "Foe|P1", "Foe grave, their life 19, Mine field, aimed Foe|Jace Beleren|Mine|P0|P1")]
    [InlineData("1 damage", "Jace Beleren", "Jace Beleren loyalty=2, their life 20, Foe field")]
    [InlineData("return target", "Mine", "Mine theirs, Mine hand, their hand 1, aimed Foe|Jace Beleren|Mine")]
    public void Prismari_Charm_surveils_burns_or_bounces(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        var mine = Lay(game, "their Mine 1/1, their Foe 1/1, their Jace Beleren, Forest, top Under 1/1, top Good 1/1, top Best 1/1")[0];
        Controls(game, mine, P0);
        Buy(game, "Prismari Charm", "{U}{R}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("create a token|2 damage", "Flame;P0", "tokens 0, Flame grave, Mine grave, Foe field, aimed Flame;P0|P1")]
    [InlineData("create a token|2 damage", "Flame;P1", "tokens 1, Flame field, Mine field, Foe grave, Big d2")]
    [InlineData("draws two|treasure", "P0;P1", "hand 2, their hand 0, their tokens 2, tokens 0")]
    [InlineData("draws two|2 damage", "P1;P1", "hand 0, their hand 2, Foe grave, Mine field")]
    public void Ashlings_Command_does_two_of_four(string modes, string aims, string after)
    {
        var game = Played("Ashling's Command", "{3}{U}{R}", modes, aims, "Flame 2/2 Elemental red, Mine 2/2, their Foe 2/2, their Big 3/3 Elemental red", after);
        if (after.StartsWith("tokens 1")) Assert.Equal("2/2 Red Creature Elemental", Token(game));
        if (after.Contains("their tokens 2")) Assert.All(Tokens(game, P1), x => Assert.Equal("Treasure", x.Card.Name));
    }

    [Theory]
    [InlineData("artifact", "Rock", "Rock grave, Foe field, Wall of Omens field")]
    [InlineData("defender", "Wall of Omens", "Wall of Omens grave, Foe field, Rock field")]
    [InlineData("1 damage", "", "Foe grave, Big d1, Mine d0, Wall of Omens d1, Rock field")]
    public void Smash_to_Dust_destroys_an_artifact_or_a_defender_or_burns_their_creatures(string modes, string aims, string after) =>
        Played("Smash to Dust", "{1}{R}", modes, aims, "Mine 1/1, their Foe 1/1, their Big 3/3, their Wall of Omens, their Rock is Artifact", after);

    [Fact]
    public void SolKanar_the_Tainted_does_each_thing_once_and_then_changes_sides()
    {
        var game = Open("draw a card|3 damage|lose|exile sol", "Foe");
        Lay(game, "Mine 2/2, their Foe 3/3, their Jace Beleren");
        Buy(game, "Sol'Kanar the Tainted", "{2}{U}{B}{R}");
        Begin(game, Step.End);
        Shows(game, "hand 1, Sol'Kanar the Tainted mine");
        Begin(game, Step.End, P1);
        Shows(game, "hand 1, their hand 0, life 20");
        Next(game, P0, Step.End);
        Shows(game, "hand 1, Foe grave, aimed Foe|Jace Beleren|Mine");
        Next(game, P0, Step.End);
        Shows(game, "life 22, their life 18, Sol'Kanar the Tainted mine");
        Next(game, P0, Step.End);
        Shows(game, "Sol'Kanar the Tainted theirs, Sol'Kanar the Tainted field");
        Assert.Equal([4, 3, 2], Said(game).Offered.Select(x => x.Split(" / ").Length));
        Next(game, P0, Step.End);
        Shows(game, "Sol'Kanar the Tainted theirs, their hand 0");
        Next(game, P1, Step.End);
        Shows(game, "their hand 1, hand 1");
    }

    [Theory]
    [InlineData("non-elemental", "Foe", "Foe grave, aimed Foe|Mine|Tree")]
    [InlineData("non-elemental", "Tree", "Tree d4, Tree field")]
    [InlineData("treefolk", "Tree", "Tree grave, Foe field")]
    public void Consuming_Bonfire_burns_what_is_no_Elemental_or_a_Treefolk(string modes, string aims, string after) =>
        Played("Consuming Bonfire", "{3}{R}{R}", modes, aims, "Mine 1/1, their Foe 4/4, their Tree 7/7 Treefolk, their Flame 4/4 Elemental red", after);

    [Theory]
    [InlineData("without flying", "Mine grave, Foe grave, Big d1, Storm Crow field, life 20")]
    [InlineData("with flying", "Mine field, Foe field, Big d0, Storm Crow d1, Snapping Drake d1")]
    public void Hurly_Burly_strikes_those_on_the_ground_or_in_the_air(string modes, string after) =>
        Played("Hurly-Burly", "{1}{R}", modes, "", "Mine 1/1, their Foe 1/1, their Big 2/2, their Snapping Drake, their Storm Crow", after);

    [Theory]
    [InlineData("with flying", "Air Elemental", "Air Elemental d3, Foe field, aimed Air Elemental|Snapping Drake")]
    [InlineData("without flying", "Foe", "Foe grave, Air Elemental d0, aimed Foe|Mine")]
    [InlineData("with flying|without flying", "Snapping Drake;Foe", "Snapping Drake grave, Foe grave, Mine field")]
    public void Branching_Bolt_strikes_a_flyer_a_walker_or_both(string modes, string aims, string after) =>
        Played("Branching Bolt", "{1}{R}{G}", modes, aims, "Mine 3/3, their Foe 3/3, their Air Elemental, their Snapping Drake", after);

    [Theory]
    [InlineData("each creature", "Mine grave, Foe grave, Big d3, life 20, their life 20")]
    [InlineData("each player", "Mine field, Foe field, Big d0, life 17, their life 17")]
    public void Slagstorm_deals_three_to_creatures_or_players(string modes, string after) =>
        Played("Slagstorm", "{1}{R}{R}", modes, "", "Mine 3/3, their Foe 3/3, their Big 4/4", after);

    [Theory]
    [InlineData("regenerate", "{2}{B}", "Mine field, Foe field, life 20")]
    [InlineData("1 damage", "{2}{B}", "Mine grave, Foe grave, life 19, their life 19")]
    [InlineData("entwine", "{2}{B}{B}", "Mine field, Mine tapped, Foe grave, Big d1, Big untapped, life 19, their life 19")]
    public void Wail_of_the_Nim_shields_mine_strikes_all_or_does_both(string modes, string mana, string after)
    {
        var game = Played("Wail of the Nim", mana, modes, "", "Mine 1/1, their Foe 1/1, Big 2/2", after);
        if (modes != "regenerate") return;
        foreach (var x in new[] { "Mine", "Foe", "Big" }) game.Destroy(Id(game, x));
        Settle(game);
        Shows(game, "Mine field, Mine tapped, Big field, Foe grave");
        game.Destroy(Id(game, "Mine"));
        Shows(game, "Mine grave");
    }

    [Theory]
    [InlineData("deals damage", "Foe", "Foe d4, aimed Foe|Mine|Other")]
    [InlineData("deals damage", "Mine", "Mine grave, Foe d0")]
    [InlineData("destroy target enchantment", "Crusade", "Crusade grave")]
    [InlineData("exile any number", "P1", "grave 2, their grave 0, One exile, Two grave, aimed P0|P1")]
    [InlineData("exile any number", "P0|P1", "grave 1, their grave 0, One exile, Two exile")]
    [InlineData("exile any number", "-", "grave 2, their grave 1")]
    public void Thraben_Charm_strikes_destroys_an_enchantment_or_exiles_graveyards(string modes, string aims, string after) =>
        Played("Thraben Charm", "{1}{W}", modes, aims, "Mine 2/2, Other 1/1, their Foe 5/5, their Crusade is Enchantment, their grave One 1/1, grave Two 1/1", after);

    [Fact]
    public void Purphoross_Intervention_makes_an_Elemental_for_one_turn()
    {
        var game = Played("Purphoros's Intervention", "{4}{R}", "create an x/1", "", "Mine 1/1", "tokens 1");
        var it = Tokens(game)[0].Id;
        Assert.Equal(("4/1 Red Creature Elemental", true, true), (Looks(game, it), Has(game, it, "Trample"), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Shows(game, "tokens 0, Mine field");
    }

    [Theory]
    [InlineData("Foe", "Foe d4, aimed Foe|Jace Beleren|Mine")]
    [InlineData("Jace Beleren", "Jace Beleren grave, Foe d0")]
    public void Purphoross_Intervention_deals_twice_x(string aims, string after) =>
        Played("Purphoros's Intervention", "{2}{R}", "twice x", aims, "Mine 1/1, their Foe 5/5, their Jace Beleren", after);

    [Theory]
    [InlineData("breathe flame|smash relics", "", "Mine grave, Foe grave, Big d2, Snapping Drake d0, Rock field, life 20, their life 20")]
    [InlineData("smash relics", "Rock|Relic", "Rock grave, Relic grave, Crusade field, Foe field, aimed Crusade|Relic|Rock")]
    [InlineData("smash relics", "Crusade", "Rock field, Relic field, Crusade grave")]
    public void Klauths_Will_burns_the_ground_or_smashes_up_to_x_relics_not_both(string modes, string aims, string after) =>
        Played("Klauth's Will", "{2}{R}{R}{G}", modes, aims, "Mine 1/1, their Foe 2/2, their Big 3/3, their Snapping Drake, Rock is Artifact, their Relic is Artifact, their Crusade is Enchantment", after);

    [Theory]
    [InlineData("with flying", "Snapping Drake", "Snapping Drake grave, Foe d0, their life 20, aimed Snapping Drake")]
    [InlineData("without flying", "Foe", "Foe grave, Snapping Drake d0, aimed Foe|Mine")]
    [InlineData("player or planeswalker", "Jace Beleren", "Jace Beleren loyalty=1, aimed Jace Beleren|P0|P1")]
    [InlineData("with flying|without flying|player or planeswalker", "Snapping Drake;Foe;P1", "Snapping Drake grave, Foe grave, their life 18, Mine d0")]
    public void Clan_Defiance_strikes_one_two_or_three_ways(string modes, string aims, string after) =>
        Played("Clan Defiance", "{2}{R}{G}", modes, aims, "Mine 2/2, their Foe 2/2, their Snapping Drake, their Jace Beleren", after);

    [Fact]
    public void Battle_of_Hoover_Dam_as_NCR_returns_a_small_creature_each_end_step_for_once()
    {
        var game = Open("", "Three", new Do(says: "ncr"));
        Buy(game, "Battle of Hoover Dam", "{3}{W}");
        Lay(game, "grave Three 3/3 Bear green {2}{G}, grave Two 2/2, grave Four 4/4 Bear green {3}{G}, grave Rock is Artifact, their grave Theirs 1/1, Mine 1/1, Other 1/1");
        Begin(game, Step.End, P1);
        Shows(game, "Three grave");
        Begin(game, Step.End);
        Shows(game, "Three field, Three finality=1, Two grave, aimed Three|Two");
        Dies(game, Id(game, "Three"));
        Dies(game, Id(game, "Mine"));
        Shows(game, "Three exile, Mine grave, Other x0");
    }

    [Fact]
    public void Battle_of_Hoover_Dam_as_Legion_grows_a_creature_for_each_of_mine_that_dies()
    {
        var game = Open("", "Other", new Do(says: "legion"));
        Buy(game, "Battle of Hoover Dam", "{3}{W}");
        Lay(game, "Mine 1/1, Other 1/1, Third 1/1, their Foe 1/1, grave Two 2/2");
        Dies(game, Id(game, "Mine"));
        Shows(game, "Other x2, aimed Other|Third");
        Dies(game, Id(game, "Foe"));
        Begin(game, Step.End);
        Shows(game, "Other x2, Third x0, Two grave");
    }

    [Theory]
    [InlineData("khans", "Dead hand, Rest grave, hand 1, life 20, their life 20, aimed Dead|Rest")]
    [InlineData("dragons", "Dead grave, Rest grave, hand 0, life 22, their life 18")]
    public void Palace_Siege_returns_a_creature_or_drains_each_of_my_upkeeps(string says, string after)
    {
        var game = Open("", "Dead", new Do(says: says));
        Buy(game, "Palace Siege", "{3}{B}{B}");
        Lay(game, "grave Dead 1/1, grave Rest 1/1, grave Shock, their grave Theirs 1/1");
        Begin(game, Step.Upkeep, P1);
        Shows(game, "Dead grave, life 20, their life 20");
        Begin(game, Step.Upkeep);
        Shows(game, after);
    }

    [Theory]
    [InlineData("abzan", "Mine", "Other x1, Third x1, Give field, Foe x0")]
    [InlineData("mardu", "Mine", "Other x0, Give grave, Foe field")]
    [InlineData("mardu", "Give2", "Other x0, Give field, Foe field")]
    [InlineData("mardu", "", "Other x0, Give field, Foe field")]
    public void Barrensteppe_Siege_grows_mine_or_has_them_sacrifice_when_one_of_mine_died(string says, string dies, string after)
    {
        var game = Open(me: new Do(says: says), them: new Do("Give"));
        Buy(game, "Barrensteppe Siege", "{2}{W}{B}");
        Lay(game, "Mine 1/1, Other 1/1, Third 1/1, their Foe 1/1, their Give 1/1, their Give2 1/1");
        if (dies != "") Dies(game, Id(game, dies));
        Begin(game, Step.End, P1);
        Shows(game, "Other x0, Give field");
        Begin(game, Step.End);
        Shows(game, after);
    }

    [Fact]
    public void Outpost_Siege_as_khans_lets_the_top_card_be_played_that_turn()
    {
        var game = Open(me: new Do(says: "khans"));
        Buy(game, "Outpost Siege", "{3}{R}");
        Lay(game, "Mine 1/1");
        Top(game, "Mind Stone");
        Begin(game, Step.Upkeep, P1);
        Shows(game, "Mind Stone top");
        Begin(game, Step.Upkeep);
        Shows(game, "Mind Stone exile");
        Begin(game, Step.Main1);
        var stone = Id(game, "Mind Stone");
        Assert.Equal((false, true), (Castable(game, stone, "{1}"), Castable(game, stone, "{2}")));
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, stone));
        Dies(game, Id(game, "Mine"));
        Shows(game, "their life 20");
    }

    [Theory]
    [InlineData("Mine", Zone.Graveyard, 19)]
    [InlineData("Mine", Zone.Hand, 19)]
    [InlineData("Mine", Zone.Exile, 19)]
    [InlineData("Foe", Zone.Graveyard, 20)]
    [InlineData("Rock", Zone.Graveyard, 20)]
    public void Outpost_Siege_as_dragons_pings_for_each_creature_of_mine_that_leaves(string who, Zone to, int life)
    {
        var game = Open("", "P1", new Do(says: "dragons"));
        Cast(game, "Outpost Siege");
        Lay(game, "Mine 1/1, Rock is Artifact, their Foe 1/1");
        game.MoveToZone(Id(game, who), to);
        Settle(game);
        Assert.Equal(life, Life(game, P1));
        Begin(game, Step.Upkeep);
        Assert.Equal(40, Library(game));
    }

    [Fact]
    public void Hollowmurk_Siege_as_sultai_draws_once_a_turn_for_counters_on_mine()
    {
        var game = Open(me: new Do(says: "sultai"));
        Buy(game, "Hollowmurk Siege", "{B}{G}");
        Lay(game, "Mine 1/1, their Foe 1/1");
        Count(game, Id(game, "Foe"), "+1/+1", 1);
        Shows(game, "hand 0");
        Count(game, Id(game, "Mine"), "+1/+1", 1);
        Count(game, Id(game, "Mine"), "+1/+1", 1);
        Shows(game, "hand 1");
        Next(game, P1);
        Count(game, Id(game, "Mine"), "charge", 1);
        Shows(game, "hand 2");
    }

    [Fact]
    public void Hollowmurk_Siege_as_abzan_grows_one_attacker_and_gives_it_menace()
    {
        var game = Open("", "Mine", new Do(says: "abzan"));
        Buy(game, "Hollowmurk Siege", "{B}{G}");
        Lay(game, "Mine 1/1, Other 1/1, Idle 1/1");
        Attack(game, Id(game, "Mine"), Id(game, "Other"));
        Shows(game, "Mine x1, Mine +Menace, Other x0, Other -Menace, hand 0, aimed Mine|Other");
        Next(game, P1);
        Shows(game, "Mine x1, Mine -Menace");
    }

    [Theory]
    [InlineData("temur", "P1", "their grave 4, grave 1")]
    [InlineData("temur", "P0", "their grave 0, grave 5")]
    [InlineData("sultai", "", "their grave 0, grave 1")]
    public void Glacierwood_Siege_as_temur_mills_four_for_each_instant_of_mine(string says, string aims, string after)
    {
        var game = Open("", "P1;" + aims, new Do(says: says));
        Buy(game, "Glacierwood Siege", "{1}{G}{U}");
        Cast(game, Bear);
        Shows(game, "grave 0, their grave 0");
        Cast(game, "Revitalize", P1);
        game.MoveToZone(Id(game, "Revitalize"), Zone.Exile);
        Cast(game, "Lava Spike");
        Shows(game, after);
    }

    [Theory]
    [InlineData("sultai", true)]
    [InlineData("temur", false)]
    public void Glacierwood_Siege_as_sultai_lets_lands_be_played_from_my_graveyard(string says, bool offered)
    {
        var game = Open(me: new Do(says: says));
        Cast(game, "Glacierwood Siege");
        Lay(game, "grave Swamp, grave Island, their grave Mountain, grave Dead 1/1");
        Assert.Equal(offered, CanCast(game, Id(game, "Swamp")));
        Assert.False(CanCast(game, Id(game, "Mountain")) || CanCast(game, Id(game, "Dead")));
        if (!offered) return;
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == Id(game, "Swamp")), P0);
        Shows(game, "Swamp field");
        Assert.False(CanCast(game, Id(game, "Island")));
    }

    [Theory]
    [InlineData("khans", 2)]
    [InlineData("dragons", 0)]
    public void Frontier_Siege_as_khans_adds_green_mana_in_both_main_phases(string says, int mana)
    {
        var game = Open(me: new Do(says: says));
        Buy(game, "Frontier Siege", "{3}{G}");
        foreach (var step in new[] { Step.Upkeep, Step.Main1, Step.Main2 })
        {
            Pool(game, "");
            Begin(game, step);
            Assert.Equal(step == Step.Upkeep ? 0 : mana, game.P0().Pool.Of(Color.Green));
        }
        Pool(game, "");
        Begin(game, Step.Main1, P1);
        Assert.Equal(0, game.P0().Pool.Total + game.P1().Pool.Total);
    }

    [Theory]
    [InlineData("dragons", "Air Elemental", true, "Air Elemental d2, Foe grave")]
    [InlineData("dragons", "Air Elemental", false, "Air Elemental d0, Foe d0")]
    [InlineData("dragons", "Hill Giant", true, "Hill Giant d0, Foe d0")]
    [InlineData("khans", "Air Elemental", true, "Air Elemental d0, Foe d0")]
    public void Frontier_Siege_as_dragons_has_a_flyer_fight_as_it_enters(string says, string comes, bool yes, string after)
    {
        var game = Open("", "Foe", new Do(says: says, yes: yes));
        Lay(game, "Mine 1/1, their Foe 2/2, their Other 1/1");
        Cast(game, "Frontier Siege");
        Cast(game, comes == "Hill Giant" ? Creature("Hill Giant", 3, 3) : Named(comes));
        Shows(game, after);
        if (says == "dragons" && comes[0] == 'A') Shows(game, "aimed Foe|Other");
        Enter(game, "Storm Crow", P1);
        Shows(game, "Storm Crow d0");
    }

    [Theory]
    [InlineData("destroy x", "Rock|Crusade", "Rock grave, Crusade grave, Relic field, Foe field, life 20, aimed Crusade|Relic|Rock")]
    [InlineData("gains twice", "P1", "their life 24, life 20, Rock field, aimed P0|P1")]
    [InlineData("gains twice", "P0", "their life 20, life 24")]
    public void Heliods_Intervention_destroys_x_relics_or_gives_twice_x_life(string modes, string aims, string after) =>
        Played("Heliod's Intervention", "{2}{W}{W}", modes, aims, "Rock is Artifact, their Relic is Artifact, their Crusade is Enchantment, their Foe 2/2", after);

    [Fact]
    public void Heliods_Intervention_must_have_x_relics_to_destroy()
    {
        var game = Played("Heliod's Intervention", "{3}{W}{W}", "gains twice", "P0", "Rock is Artifact, their Relic is Artifact", "life 26, Rock field, Relic field");
        Assert.Empty(Said(game).Offered);
    }

    [Theory]
    [InlineData("destroy target enchantment", "Crusade", "Crusade grave, life 16, their life 20, Ghastly Death Tyrant -Deathtouch, aimed Crusade|Trinket")]
    [InlineData("deathtouch", "", "Crusade field, life 20, Ghastly Death Tyrant +Deathtouch, Mine +Deathtouch, Foe -Deathtouch")]
    public void Ghastly_Death_Tyrant_disintegrates_an_enchantment_or_gives_deathtouch(string modes, string aims, string after)
    {
        var game = Played("Ghastly Death Tyrant", "{4}{B}{B}", modes, aims, "Mine 1/1, Own is Enchantment, their Foe 1/1, their Crusade is Enchantment {3}{W}, their Trinket is Enchantment {W}", after);
        Next(game, P1);
        Shows(game, "Mine -Deathtouch, Ghastly Death Tyrant -Deathtouch");
    }

    [Theory]
    [InlineData("-1/-1", "Foe", "Foe 2/2, Hurt 3/3, aimed Foe|Hurt")]
    [InlineData("destroy target creature", "Hurt", "Hurt grave, Foe field, Mine field, aimed Hurt")]
    public void Downwind_Ambusher_shrinks_a_creature_or_destroys_one_dealt_damage(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        var all = Lay(game, "Mine 3/3, their Foe 3/3, their Hurt 3/3");
        Hit(game, all[0], all[2], 1);
        Hit(game, all[1], all[0], 1);
        Begin(game, Step.Upkeep, P1);
        Buy(game, "Downwind Ambusher", "{3}{B}");
        Shows(game, after);
        Next(game, P0);
        Shows(game, "Foe 3/3");
    }

    [Fact]
    public void Downwind_Ambusher_forgets_the_damage_of_an_earlier_turn()
    {
        var game = Open("destroy target creature", "Hurt");
        var hurt = Lay(game, "their Hurt 3/3")[0];
        Hit(game, hurt, hurt, 1);
        Next(game, P0);
        Cast(game, "Downwind Ambusher");
        Shows(game, "Hurt 2/2, aimed Hurt");
    }

    [Theory]
    [InlineData("2 damage", "Foe", "Foe grave, Goblin Cratermaker grave, aimed Foe|Goblin Cratermaker|Golem|Mine")]
    [InlineData("destroy target colorless", "Golem", "Golem grave, Foe field, aimed Golem|Mox|Rock")]
    [InlineData("destroy target colorless", "Rock", "Rock grave, Golem field")]
    public void Goblin_Cratermaker_throws_itself_at_a_creature_or_something_colorless(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 2/2, their Foe 2/2, their Golem 4/4 Golem colorless, their Rock is Artifact, Mox is Artifact {0}, their Forest, their Tinker is Artifact {U}");
        var it = Buy(game, "Goblin Cratermaker", "{1}{R}");
        Pay(game, it, "{1}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("destroy", "Rock grave, Quiet Disrepair grave, life 20")]
    [InlineData("gain 2 life", "Rock field, Quiet Disrepair field, life 22")]
    public void Quiet_Disrepair_destroys_what_it_enchants_or_gives_life(string modes, string after)
    {
        var game = Played("Quiet Disrepair", "{1}{G}", modes, "Rock", "Other is Enchantment, their Rock is Artifact, their Foe 2/2", "Rock field, aimed Other|Rock");
        Begin(game, Step.Upkeep, P1);
        Shows(game, "Rock field, life 20");
        Begin(game, Step.Upkeep);
        Shows(game, after + ", Other field");
    }

    [Fact]
    public void Quiet_Disrepair_gone_in_response_still_destroys_what_it_enchanted()
    {
        var game = Played("Quiet Disrepair", "{1}{G}", "destroy", "Rock", "their Rock is Artifact", "Rock field");
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.MoveToZone(Id(game, "Quiet Disrepair"), Zone.Graveyard);
        Settle(game);
        Shows(game, "Rock grave");
    }

    [Theory]
    [InlineData("artifacts|enchantments", "Rock grave, Relic grave, Crusade grave, Small field, Large field, Foe field")]
    [InlineData("value 3 or less|value 4 or greater", "Rock field, Crusade field, Small grave, Large grave, Foe grave")]
    [InlineData("artifacts|value 3 or less", "Rock grave, Crusade field, Small grave, Large field, Foe grave")]
    [InlineData("enchantments|value 4 or greater", "Rock field, Crusade grave, Small field, Large grave, Foe field")]
    public void Austere_Command_destroys_two_kinds(string modes, string after) =>
        Played("Austere Command", "{4}{W}{W}", modes, "", "Rock is Artifact, their Relic is Artifact, their Crusade is Enchantment, Small 9/9 Bear green {2}{G}, their Foe 1/1, their Large 1/1 Bear green {3}{G}", after);

    [Theory]
    [InlineData(false, "artifact or enchantment", "Rock", "Rock grave, Three field, Mine 3/3, aimed Crusade|Rock")]
    [InlineData(false, "value 3 or greater", "Three", "Rock field, Three grave, Mine 3/3, aimed Three")]
    [InlineData(true, "artifact or enchantment|value 3 or greater", "Crusade;Three;Mine", "Crusade grave, Three grave, Mine 1/1, Rock field, Two field")]
    public void Pyrrhic_Strike_does_one_or_when_blighted_both(bool blight, string modes, string aims, string after) =>
        Played("Pyrrhic Strike", "{2}{W}", modes, aims, "Mine 3/3 Bear green {G}, their Rock is Artifact, their Crusade is Enchantment, their Two 2/2, their Three 2/2 Bear green {2}{G}", after, new Do(yes: blight));

    [Theory]
    [InlineData("power 2 or less", "Mine grave, Foe grave, Big field, Giant field, 4 field")]
    [InlineData("power 3 or greater", "Mine field, Foe field, Big grave, Giant grave, 4 field")]
    [InlineData("entwine", "Mine grave, Foe grave, Big grave, Giant grave, 2 field")]
    public void Solar_Tide_destroys_the_weak_the_strong_or_for_two_lands_both(string modes, string after)
    {
        var game = Open(modes);
        Lay(game, "4 tapped Forest, Mine 1/5, their Foe 2/2, their Big 3/1, Giant 5/5");
        Buy(game, "Solar Tide", "{4}{W}{W}");
        var parts = after.Split(", ");
        Shows(game, string.Join(", ", parts[..^1]));
        Assert.Equal(parts[^1], $"{On(game, "Forest")} field");
    }

    [Fact]
    public void Solar_Tide_is_paid_for_with_the_lands_it_then_sacrifices()
    {
        var game = Open("entwine");
        Lay(game, "6 Plains, their Foe 2/2, their Big 3/3");
        Buy(game, "Solar Tide", "");
        Shows(game, "Foe grave, Big grave");
        Assert.Equal(4, On(game, "Plains"));
    }

    [Theory]
    [InlineData(1, "Foe grave, Dead field")]
    [InlineData(0, "Foe grave")]
    public void Betrayal_of_Flesh_is_entwined_for_three_lands_if_both_its_modes_have_targets(int dead, string after)
    {
        var game = Open("entwine|destroy", dead == 1 ? "Foe;Dead" : "Foe");
        Lay(game, "3 tapped Swamp, their Foe 2/2" + (dead == 1 ? ", grave Dead 1/1" : ""));
        Buy(game, "Betrayal of Flesh", "{5}{B}");
        Shows(game, after);
        Assert.Equal(3 - 3 * dead, On(game, "Swamp"));
    }

    [Fact]
    public void Solar_Tide_isnt_entwined_without_two_lands()
    {
        var game = Played("Solar Tide", "{4}{W}{W}", "power 2 or less", "", "tapped Forest, Mine 1/1, Big 3/3", "Mine grave, Big field, Forest field");
        Assert.Single(Said(game).Offered);
    }

    [Theory]
    [InlineData("destroy", "Tough", "Tough grave, life 21, hand 0, aimed Tough|Wall")]
    [InlineData("draw a card", "", "Tough field, life 22, hand 1")]
    public void Surgical_Precision_destroys_the_tough_or_draws(string modes, string aims, string after) =>
        Played("Surgical Precision", "{1}{W}", modes, aims, "Mine 5/3, Wall 0/4, their Tough 1/4", after);

    [Theory]
    [InlineData("look around", "Leaf", true, "Leaf hand, Swamp grave, Shock grave, Deep top, life 23, hand 1, aimed Leaf|Swamp")]
    [InlineData("look around", "Swamp", true, "Leaf grave, Swamp hand, Shock grave, life 23, hand 1")]
    [InlineData("look around", "", false, "Leaf grave, Swamp grave, Shock grave, life 23, hand 0, Old grave")]
    [InlineData("bring down", "Storm Crow", true, "Storm Crow grave, Leaf library, life 20, aimed Storm Crow")]
    public void Scout_the_City_looks_around_or_brings_a_flyer_down(string modes, string aims, bool yes, string after) =>
        Played("Scout the City", "{1}{G}", modes, aims, "grave Old 1/1, their Foe 2/2, their Storm Crow, top Deep 1/1, top Shock, top Swamp, top Leaf 1/1", after, new Do(yes: yes, few: !yes));

    [Theory]
    [InlineData("deals damage", "Foe", "Foe d3, aimed Animated|Foe|Mine")]
    [InlineData("destroy", "Animated", "Animated grave, aimed Animated|Mutavault|Wastes2")]
    [InlineData("destroy", "Wastes2", "Wastes2 grave, Foe d0")]
    public void Bumi_Bash_strikes_for_my_lands_or_destroys_a_land_creature_or_nonbasic(string modes, string aims, string after) =>
        Played("Bumi Bash", "{3}{R}", modes, aims, "2 tapped Forest, tapped Mutavault, Mine 1/1, their Plains, their Foe 5/5, their Animated is Land-Creature, their Wastes2 is Land", after);

    [Fact]
    public void Bumi_Bash_may_destroy_a_basic_land_that_is_a_creature()
    {
        var game = Open("destroy", "Forest");
        var forest = Lay(game, "their Forest, their Plains")[0];
        Put(game, "Living Plane");
        Settle(game);
        Buy(game, "Bumi Bash", "{3}{R}");
        Assert.Equal(Zone.Graveyard, In(game, forest));
        Shows(game, "aimed Forest|Plains");
    }

    [Theory]
    [InlineData("target plains", "Plains;White", "Plains grave, White grave, Island field, Blue field, aimed Plains;White|WhiteBlue")]
    [InlineData("target island", "Island;WhiteBlue", "Plains field, White field, Island grave, WhiteBlue grave, aimed Island;Blue|WhiteBlue")]
    public void Reign_of_Chaos_destroys_a_land_and_a_creature_of_its_color(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "their Plains, their Island, their White 2/2 Bear white, their Blue 2/2 Bear blue, Mine 2/2");
        Put(game, Creature("WhiteBlue", cost: "{W}{U}"), P1);
        Buy(game, "Reign of Chaos", "{2}{R}{R}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("their Plains, their Blue 2/2 Bear blue", false)]
    [InlineData("their White 2/2 Bear white", false)]
    [InlineData("their Plains, White 2/2 Bear white", true)]
    public void Reign_of_Chaos_needs_both_targets_of_a_mode(string board, bool castable) =>
        Assert.Equal(castable, Castable("Reign of Chaos", "{2}{R}{R}", board));

    [Fact]
    public void Reign_of_Chaos_destroys_the_one_when_the_other_is_gone()
    {
        var game = Open("target plains", "Plains;White");
        Lay(game, "their Plains, their White 2/2 Bear white");
        Buy(game, "Reign of Chaos", "{2}{R}{R}", settle: false);
        game.MoveToZone(Id(game, "White"), Zone.Hand);
        Settle(game);
        Shows(game, "Plains grave, White hand");
    }

    [Theory]
    [InlineData("artifact.", "Rock", "Rock grave, Crusade field, Both field, aimed Both|Rock")]
    [InlineData("destroy target enchantment", "Crusade", "Rock field, Crusade grave, aimed Both|Crusade")]
    [InlineData("artifact and target", "Rock;Crusade", "Rock grave, Crusade grave, Both field, aimed Both|Rock;Both|Crusade")]
    [InlineData("artifact and target", "Both;Both", "Rock field, Crusade field, Both grave")]
    public void Hull_Breach_destroys_an_artifact_an_enchantment_or_one_of_each(string modes, string aims, string after) =>
        Played("Hull Breach", "{R}{G}", modes, aims, "their Rock is Artifact, their Crusade is Enchantment, their Both is Artifact-Enchantment", after);

    [Fact]
    public void Blinding_Beam_taps_two_creatures()
    {
        Played("Blinding Beam", "{2}{W}", "tap two", "Foe|Mine", "Mine 2/2, their Foe 2/2, their Other 2/2", "Foe tapped, Mine tapped, Other untapped, aimed Foe|Mine|Other");
        var game = Played("Blinding Beam", "{2}{W}", "untap", "P1", "their Foe 2/2", "Foe untapped");
        Assert.Empty(Said(game).Offered);
    }

    [Theory]
    [InlineData("don't untap", "{2}{W}", "P1", "Foe tapped, Rock untapped, Third untapped")]
    [InlineData("entwine", "{3}{W}", "Third|Mine;P1", "Foe tapped, Rock untapped, Third tapped, Mine tapped")]
    public void Blinding_Beam_keeps_creatures_down_through_one_untap_step(string modes, string mana, string aims, string after)
    {
        var game = Played("Blinding Beam", mana, modes, aims, "Mine 2/2, their tapped Foe 2/2, their tapped Rock is Artifact, their Third 2/2", "Foe tapped");
        Untaps(game, P1);
        Shows(game, after);
        Untaps(game, P0);
        Shows(game, "Mine untapped, Foe tapped");
        Untaps(game, P1);
        Shows(game, "Foe untapped, Third untapped");
    }

    [Theory]
    [InlineData("double", "", "Voracious Hydra x6, Voracious Hydra 6/7, Foe d0, Voracious Hydra +Trample")]
    [InlineData("fights", "Foe", "Voracious Hydra x3, Voracious Hydra 3/4, Foe grave, Voracious Hydra d2, their life 20, aimed Foe")]
    public void Voracious_Hydra_doubles_its_counters_or_fights(string modes, string aims, string after) =>
        Played("Voracious Hydra", "{3}{G}{G}", modes, aims, "Mine 1/1, their Foe 2/2", after);

    [Theory]
    [InlineData("two-weapon", "Mine", "Mine 6/4, aimed Foe|Mine|Storm Crow")]
    [InlineData("archery", "Storm Crow", "Storm Crow grave, Mine 3/2, aimed Storm Crow")]
    public void Choose_Your_Weapon_doubles_a_creature_or_shoots_a_flyer(string modes, string aims, string after)
    {
        var game = Played("Choose Your Weapon", "{2}{G}", modes, aims, "grown Mine 2/1, their Foe 2/2, their Storm Crow", after);
        Next(game, P1);
        Shows(game, "Mine 3/2, Mine x1");
    }

    [Theory]
    [InlineData("Mind Stone", "{2}", "4/4 Colorless Artifact Creature Dragon")]
    [InlineData("Foe", "{1}{G}", "4/4 Green Creature Bear Dragon")]
    [InlineData("Swamp", "", "4/4 Colorless Creature Land Dragon Swamp")]
    public void Will_of_the_Temur_copies_a_permanent_as_a_flying_Dragon(string aims, string cost, string looks)
    {
        var game = Played("Will of the Temur", "{5}{U}", "copy of target permanent", aims, "their grown Foe 1/1, their Mind Stone, their Swamp, tapped Forest", "tokens 1, their tokens 0, hand 0");
        var it = Tokens(game)[0];
        Assert.Equal((looks, true, aims, ManaCost.Parse(cost).ManaValue), (Looks(game, it.Id), Has(game, it.Id, "Flying"), it.Card.Name, it.ManaValue));
        game.Emit(new SummoningSicknessCleared(P0));
        Mana(game);
        Assert.Equal(aims == "Mind Stone", Abilities(game, it.Id).Count > 0);
        Next(game, P1);
        Assert.Equal(looks, Looks(game, it.Id));
    }

    [Theory]
    [InlineData("P0", "hand 4, their hand 0, tokens 0, aimed P0|P1")]
    [InlineData("P1", "hand 0, their hand 4")]
    public void Will_of_the_Temur_draws_for_my_costliest_permanent(string aims, string after) =>
        Played("Will of the Temur", "{5}{U}", "greatest mana value", aims, "Small 5/5, Rock is Artifact {4}, their Huge 1/1 Bear green {7}{G}", after);

    [Theory]
    [InlineData("draw cards", "hand 4, life 16, their life 20, Mine 4/1, Foe 9/9")]
    [InlineData("all creatures", "hand 0, life 20, Mine grave, Wall grave, Foe 6/6")]
    public void Rise_of_the_Deathbringer_draws_for_power_or_shrinks_all(string modes, string after)
    {
        var game = Played("Rise of the Deathbringer", "{4}{B}", modes, "", "Mine 4/1, Wall 1/3, their Foe 9/9", after);
        Next(game, P1);
        Shows(game, "Foe 9/9");
    }

    [Fact]
    public void Rise_of_the_Deathbringer_costs_life_only_for_cards_drawn()
    {
        var game = Open("draw cards");
        Lay(game, "Mine 4/4");
        while (Library(game) > 2) game.MoveToZone(game.P0().Library[0], Zone.Exile);
        Buy(game, "Rise of the Deathbringer", "{4}{B}", settle: false);
        ResolveTop(game);
        Shows(game, "hand 2, life 18");
    }

    [Theory]
    [InlineData("draw cards", "hand 3, Man 6/6, Mine 3/3")]
    [InlineData("+3/+3", "hand 0, Man 6/6, Mine 6/6, Other 4/4, Foe 8/8")]
    public void Return_of_the_Wildspeaker_counts_or_lifts_those_that_arent_Human(string modes, string after)
    {
        var game = Played("Return of the Wildspeaker", "{4}{G}", modes, "", "Mine 3/3, Other 1/1, Man 6/6 Human, their Foe 8/8", after);
        Next(game, P1);
        Shows(game, "Mine 3/3, Other 1/1");
    }

    [Theory]
    [InlineData("pray for", "", "Mine +Indestructible, Foe -Indestructible, hand 0, their hand 0")]
    [InlineData("strike a deal", "P1", "Mine -Indestructible, hand 2, their hand 2")]
    public void Your_Temple_Is_Under_Attack_protects_or_deals(string modes, string aims, string after)
    {
        var game = Played("Your Temple Is Under Attack", "{2}{W}", modes, aims, "Mine 2/2, their Foe 2/2", after);
        Next(game, P1);
        Shows(game, "Mine -Indestructible");
    }

    [Theory]
    [InlineData("draws x", "hand 3, their hand 3, grave 1, their grave 0")]
    [InlineData("mills x", "hand 0, their hand 0, grave 4, their grave 3")]
    public void Fascination_has_each_player_draw_or_mill_x(string modes, string after) =>
        Played("Fascination", "{3}{U}{U}", modes, "", "", after);

    [Theory]
    [InlineData("draw x", "", "hand 3, their hand 0, their life 20")]
    [InlineData("deals x", "P1", "hand 0, their life 17, aimed Foe|P0|P1")]
    [InlineData("deals x", "Foe", "Foe grave, their life 20")]
    public void Invoke_the_Firemind_draws_or_burns_x(string modes, string aims, string after) =>
        Played("Invoke the Firemind", "{3}{U}{U}{R}", modes, aims, "their Foe 3/3", after);

    [Fact]
    public void You_Find_Some_Prisoners_breaks_an_artifact() =>
        Played("You Find Some Prisoners", "{1}{R}", "break their chains", "Rock", "Mine 2/2, their Rock is Artifact", "Rock grave, their library 40");

    [Fact]
    public void You_Find_Some_Prisoners_lets_one_of_their_top_three_be_played_through_my_next_turn()
    {
        var game = Played("You Find Some Prisoners", "{1}{R}", "interrogate", "P1;Divination", "their top Fourth 1/1, their top Swamp, their top Divination, their top Shock", "Swamp exile, Divination exile, Shock exile, Fourth top, aimed P1;Divination|Shock|Swamp");
        var card = Id(game, "Divination");
        Assert.Equal((true, false), (Castable(game, card, "{R}{R}{R}"), Castable(game, card, "{R}{R}")));
        Assert.False(CanCast(game, Id(game, "Shock")) || CanCast(game, Id(game, "Swamp")));
        Next(game, P1);
        Assert.False(CanCast(game, card, P1));
        Next(game, P0);
        Assert.True(Castable(game, card, "{R}{R}{R}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Shows(game, "hand 2, Divination grave, their grave 1");
    }

    [Fact]
    public void You_Find_Some_Prisoners_lapses_after_my_next_turn()
    {
        var game = Played("You Find Some Prisoners", "{1}{R}", "interrogate", "P1;Shock", "their top Shock", "Shock exile");
        Next(game, P1);
        Assert.True(CanCast(game, Id(game, "Shock")));
        Next(game, P0); Next(game, P1);
        Assert.False(CanCast(game, Id(game, "Shock")));
    }

    [Theory]
    [InlineData("destroy", "Hurt", "Hurt grave, Foe field, One grave, aimed Hurt|Mine")]
    [InlineData("exile up to two", "One|Two", "One exile, Two exile, Own grave, Hurt field")]
    [InlineData("exile up to two", "Own", "One grave, Own exile")]
    [InlineData("exile up to two", "-", "One grave, Two grave, Own grave")]
    public void Qutrub_Forayer_destroys_the_hurt_or_exiles_from_one_graveyard(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        var all = Lay(game, "Mine 3/3, their Hurt 3/3, their Foe 3/3, their grave One 1/1, their grave Two 1/1, their grave Three 1/1, grave Own 1/1");
        Hit(game, all[0], all[1], 1);
        Hit(game, all[1], all[0], 1);
        Buy(game, "Qutrub Forayer", "{2}{B}");
        Shows(game, after);
    }

    [Fact]
    public void Qutrub_Forayer_cannot_take_from_two_graveyards()
    {
        var game = Open("exile up to two", "Own|One");
        Lay(game, "their grave One 1/1, grave Own 1/1");
        Cast(game, "Qutrub Forayer");
        Assert.NotEqual("Exile,Exile", Zones(game, Id(game, "One"), Id(game, "Own")));
    }

    [Theory]
    [InlineData("-x/-x", "Foe", "Foe 3/3, life 22, One grave, aimed Foe|Mine")]
    [InlineData("exile up to twice", "One|Two|Own|Three", "One exile, Two exile, Three exile, Own exile, Four grave, life 20, aimed Four|One|Own|Three|Two")]
    [InlineData("exile up to twice", "One", "One exile, Two grave, Own grave")]
    public void Erebos_Intervention_shrinks_for_life_or_exiles_twice_x_cards(string modes, string aims, string after)
    {
        var game = Played("Erebos's Intervention", "{2}{B}", modes, aims, "Mine 1/1, their Foe 5/5, their grave One 1/1, their grave Two 1/1, their grave Three 1/1, their grave Four 1/1, grave Own 1/1", after);
        Next(game, P1);
        Shows(game, "Foe 5/5");
    }

    [Fact]
    public void Erebos_Intervention_exiles_no_more_than_twice_x()
    {
        var game = Open("exile up to twice", "", new Do("One|Two|Three|Four"));
        Lay(game, "their grave One 1/1, their grave Two 1/1, their grave Three 1/1, their grave Four 1/1");
        Buy(game, "Erebos's Intervention", "{1}{B}");
        Shows(game, "One exile, Two exile, Three grave, Four grave");
    }

    [Theory]
    [InlineData("you don't control", "Foe", "Foe exile, Mine x1, aimed Foe|Loan")]
    [InlineData("exile target creature you control", "Mine", "Foe field, Mine x0, Mine field")]
    [InlineData("you don't control|exile target creature you control", "Foe;Mine", "Foe exile, Mine x0, Mine field")]
    public void Settle_Beyond_Reality_exiles_theirs_and_blinks_mine(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        var all = Lay(game, "grown Mine 2/2, their Foe 5/5, Loan 1/1");
        Controls(game, all[2], P1);
        Buy(game, "Settle Beyond Reality", "{4}{W}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("all artifacts", "Rock exile, Golem exile, Crusade field, Foe field, Dead grave")]
    [InlineData("all creatures", "Rock field, Golem exile, Crusade field, Foe exile, Mine exile, Dead grave, Theirs grave")]
    [InlineData("all enchantments", "Rock field, Golem field, Crusade exile, Foe field")]
    [InlineData("all graveyards", "Rock field, Foe field, Dead exile, Theirs exile, grave 1, their grave 0")]
    [InlineData("all artifacts|all creatures|all enchantments|all graveyards", "Rock exile, Golem exile, Crusade exile, Foe exile, Mine exile, Dead exile, Theirs exile, Forest field, Jace Beleren field")]
    public void Farewell_exiles_what_is_chosen(string modes, string after) =>
        Played("Farewell", "{4}{W}{W}", modes, "", "tapped Forest, Mine 1/1, Rock is Artifact, their Golem is Artifact-Creature, their Crusade is Enchantment, their Foe 2/2, their Jace Beleren, grave Dead 1/1, their grave Theirs 1/1", after);

    [Theory]
    [InlineData("exile", "Animated", "Animated exile, their life 20, aimed Animated")]
    [InlineData("4 damage", "P1", "their life 16, Animated field, aimed Jace Beleren|P0|P1")]
    [InlineData("4 damage", "Jace Beleren", "their life 20, Jace Beleren grave")]
    public void Consuming_Sinkhole_exiles_a_land_creature_or_burns_a_player(string modes, string aims, string after)
    {
        var game = Played("Consuming Sinkhole", "{3}{R}", modes, aims, "Mine 2/2, their Forest, their Jace Beleren, their Animated is Land-Creature", after);
        Assert.Empty(Characteristics.Of(game.State, game.Find("Consuming Sinkhole")).Colors);
    }

    [Theory]
    [InlineData("3 damage", "their life 17, life 20, Rock field, Foe d0")]
    [InlineData("exile all artifacts", "their life 20, Rock exile, Mox exile, Relic field, Golem exile, Foe field")]
    public void Ruinous_Rampage_burns_or_exiles_the_cheap_artifacts(string modes, string after) =>
        Played("Ruinous Rampage", "{1}{R}{R}", modes, "", "their Rock is Artifact {3}, Mox is Artifact {0}, their Relic is Artifact {4}, their Golem is Artifact-Creature {2}, their Foe 2/2", after);

    [Theory]
    [InlineData("+1/+1 counters", "Mine", "Mine x2, Foe field, life 20, aimed Big|Foe|Mine")]
    [InlineData("exile", "Foe", "Foe exile, Mine x0, aimed Foe|Mine")]
    [InlineData("loses 3", "", "life 23, their life 17")]
    public void Silverquill_Charm_grows_exiles_or_drains(string modes, string aims, string after) =>
        Played("Silverquill Charm", "{W}{B}", modes, aims, "Mine 1/1, their Foe 2/2, their Big 3/1", after);

    [Theory]
    [InlineData(false, "street justice", "Tough", "Tough exile, Crusade field, Mine untapped, aimed Tough")]
    [InlineData(false, "legal justice", "Crusade", "Tough field, Crusade exile, Trinket field, aimed Crusade")]
    [InlineData(true, "street justice|legal justice", "Mine;Other;Tough;Crusade", "Tough exile, Crusade exile, Mine tapped, Other tapped, Idle untapped")]
    public void Murdocks_Crusade_does_one_or_with_teamwork_both(bool team, string modes, string aims, string after) =>
        Played("Murdock's Crusade", "{1}{W}", modes, aims, "Mine 3/3, Other 1/1, Idle 1/1, their Tough 1/4, their Crusade is Enchantment {3}{W}, their Trinket is Enchantment {2}{W}", after, new Do(yes: team));

    [Theory]
    [InlineData("sacrifices|exile all", "{1}{W}{B}", "Give exile, Keep field, their grave 0, grave 2, life 20, tokens 0")]
    [InlineData("sacrifices|gain 4", "{1}{W}{B}", "Give grave, Keep field, their grave 2, life 24, tokens 0")]
    [InlineData("exile all|flying", "{1}{W}{B}", "Give field, their grave 0, Own grave, grave 2, life 20, tokens 1")]
    [InlineData("entwine", "{4}{W}{B}", "Give exile, Keep field, their grave 0, grave 2, life 24, tokens 1")]
    public void Kayas_Guile_does_two_of_four_or_all(string modes, string mana, string after)
    {
        var game = Played("Kaya's Guile", mana, modes, "", "their Keep 1/1, their Give 1/1, Mine 1/1, their grave Theirs 1/1, grave Own 1/1", after + ", Mine field", them: new Do("Give"));
        if (!after.Contains("tokens 1")) return;
        Assert.Equal(("1/1 White Black Creature Spirit", true), (Token(game), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Theory]
    [InlineData("copy|creates a 1/1", "Kith;P1", "tokens 1, their tokens 1, Mine 2/2")]
    [InlineData("+3/+3|fights", "Mine;Mine;Foe", "Mine 5/5, Foe grave, Mine d4")]
    [InlineData("fights|+3/+3", "Mine;Mine;Foe", "Mine 5/5, Foe grave, Mine d4")]
    [InlineData("creates a 1/1|fights", "P0;Mine;Weak", "tokens 1, their tokens 0, Weak grave, Mine d1, Foe d0")]
    public void Brigids_Command_does_two_of_four(string modes, string aims, string after)
    {
        var game = Played("Brigid's Command", "{1}{G}{W}", modes, aims, "Kith 1/3 Kithkin white, Mine 2/2, their Foe 4/4, their Weak 1/1", after);
        if (modes.StartsWith("copy")) Assert.Equal(("1/3 White Creature Kithkin", "1/1 White Green Creature Kithkin"), (Token(game), Token(game, P1)));
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Theory]
    [InlineData("artifact", "Rock", "Rock grave, Ghoul field, aimed Rock")]
    [InlineData("fights", "Ghoul", "Ghoul grave, Sawblade Slinger d2, Rock field, aimed Ghoul")]
    [InlineData("no mode", "", "Rock field, Ghoul field, Sawblade Slinger field")]
    public void Sawblade_Slinger_does_up_to_one_thing(string modes, string aims, string after) =>
        Played("Sawblade Slinger", "{3}{G}", modes, aims, "Own is Artifact, Corpse 1/1 Zombie, their Foe 2/2, their Ghoul 2/2 Zombie black, their Rock is Artifact", after);

    [Fact]
    public void Summon_Magus_Sisters_does_one_of_three_by_chance_each_chapter()
    {
        HashSet<string> seen = [];
        for (var n = 0; n < 24; n++)
        {
            var game = Open(me: new Do("Mine|Foe"));
            Lay(game, "Mine 2/2, their Foe 3/3, their Rest 1/1");
            for (var i = 0; i < n; i++) game.Rng.Next();
            var it = Buy(game, "Summon: Magus Sisters", "{4}{G}");
            Shows(game, "Summon: Magus Sisters 5/5, Summon: Magus Sisters +Haste, Summon: Magus Sisters lore=1");
            Assert.Empty(Said(game).Offered);
            var (mine, foe) = (Id(game, "Mine"), Id(game, "Foe"));
            seen.Add($"{Counters(game, mine)} {Counters(game, mine, "shield")} {Life(game)} {In(game, foe)} {game.State.Object(it).Damage}");
            if (Counters(game, mine, "shield") == 1)
            {
                game.Destroy(mine);
                Shows(game, "Mine field, Mine shield=0");
                game.Destroy(mine);
                Shows(game, "Mine grave");
            }
            Combat(game, Step.Main1, []);
            Shows(game, "Summon: Magus Sisters lore=2");
            if (n > 0) continue;
            Combat(game, Step.Main1, []);
            Shows(game, "Summon: Magus Sisters grave");
        }
        Assert.Equal(["0 0 20 Graveyard 3", "0 1 23 Battlefield 0", "3 0 20 Battlefield 0"], seen.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("+1/+1 counter", "Mine", "Mine x1, Rock field, aimed Hivespine Wolverine|Mine")]
    [InlineData("fights", "Pest", "Hivespine Wolverine d1, Rock field, aimed Pest")]
    [InlineData("destroy", "Rock", "Rock grave, aimed Crusade|Rock")]
    [InlineData("destroy", "Crusade", "Crusade grave, Rock field")]
    public void Hivespine_Wolverine_grows_one_fights_a_token_or_destroys(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 1/1, their Foe 1/1, their Rock is Artifact, their Crusade is Enchantment");
        Put(game, Creature("Pest", 1, 1) with { IsToken = true }, P1);
        Buy(game, "Hivespine Wolverine", "{3}{G}{G}");
        Shows(game, after);
        Assert.Equal(modes == "fights" ? 0 : 1, On(game, "Pest", P1));
    }

    [Fact]
    public void Jeskas_Will_adds_red_for_each_card_in_their_hand_and_only_that()
    {
        var game = Open("add {r}|exile the top", "P1");
        Lay(game, "3 their hand Forest, hand Opt, hand Shock");
        Buy(game, "Jeska's Will", "{2}{R}", settle: false);
        Lay(game, "their hand Swamp");
        Settle(game);
        Assert.Equal((4, 4), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
        Shows(game, "library 40");
    }

    [Fact]
    public void Jeskas_Will_lets_three_cards_be_played_this_turn()
    {
        var game = Played("Jeska's Will", "{2}{R}", "exile the top", "", "top Under 1/1, top Swamp, top Mind Stone, top Divination", "Swamp exile, Mind Stone exile, Divination exile, Under top");
        Assert.True(CanCast(game, Id(game, "Swamp")) && Castable(game, Id(game, "Divination"), "{2}{U}"));
        Assert.False(Castable(game, Id(game, "Mind Stone"), "{1}"));
        var stone = Id(game, "Mind Stone");
        Pool(game, "{2}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == stone), P0);
        Settle(game);
        Shows(game, "Mind Stone field");
        Next(game, P0);
        Assert.False(CanCast(game, Id(game, "Swamp")) || CanCast(game, Id(game, "Divination")));
    }

    [Theory]
    [InlineData("counter target spell", "Shock", "Shock grave, Rock theirs, life 20, aimed Shock")]
    [InlineData("draws two", "P1", "their hand 2, hand 0")]
    [InlineData("gain control", "Rock", "Rock mine, Two theirs, aimed Mine|One|Rock")]
    [InlineData("gain control", "One", "One mine")]
    public void Archmages_Charm_counters_draws_or_takes_something_cheap(string modes, string aims, string after)
    {
        var game = Open(modes, aims, them: new Do("P0"));
        Lay(game, "Mine 1/1 Bear green {G}, their Rock is Artifact {0}, their One 1/1 Bear green {G}, their Two 2/2, their Island, their casts Shock");
        Buy(game, "Archmage's Charm", "{U}{U}{U}", settle: false);
        ResolveTop(game);
        Shows(game, after);
        Next(game, P1);
        if (after == "One mine") Shows(game, "One mine");
    }

    [Fact]
    public void Alabaster_Potion_gives_x_life() =>
        Played("Alabaster Potion", "{3}{W}{W}", "gains x", "P1", "", "their life 23, life 20, aimed P0|P1");

    [Theory]
    [InlineData("P0", 18, 0)]
    [InlineData("Mine", 15, 0)]
    public void Alabaster_Potion_prevents_the_next_x_damage(string aims, int life, int damage)
    {
        var game = Played("Alabaster Potion", "{3}{W}{W}", "prevent", aims, "Mine 2/6, their Foe 1/1", "life 20");
        var (mine, foe) = (Id(game, "Mine"), Id(game, "Foe"));
        Hit(game, foe, P0, 2);
        Hit(game, foe, P0, 3);
        Hit(game, foe, mine, 2);
        Hit(game, foe, mine, 1);
        Assert.Equal((life, aims == "P0" ? 3 : damage), (Life(game), game.State.Object(mine).Damage));
        Hit(game, foe, mine, 1);
        Assert.Equal(aims == "P0" ? 4 : 1, game.State.Object(mine).Damage);
    }

    [Theory]
    [InlineData("you get", "", 3, "Mine x0, tokens 0")]
    [InlineData("+1/+1 counter", "Foe", 0, "Foe x1, tokens 0, aimed Foe|Inspired Inventor|Mine")]
    [InlineData("servo", "", 0, "tokens 1, Mine x0")]
    public void Inspired_Inventor_gives_energy_a_counter_or_a_Servo(string modes, string aims, int energy, string after)
    {
        var game = Played("Inspired Inventor", "{2}{W}", modes, aims, "Mine 1/1, their Foe 1/1", after);
        Assert.Equal((energy, 0), (game.P0().Energy, game.P1().Energy));
        if (modes == "servo") Assert.Equal("1/1 Colorless Artifact Creature Servo", Token(game));
    }

    [Theory]
    [InlineData("cloak", "Deep;Foe", "hand 0")]
    [InlineData("goad", "Deep;Foe", "hand 0, Best library")]
    [InlineData("draw a card", "Deep", "hand 1, Best hand")]
    public void Ransom_Note_surveils_then_cloaks_goads_or_draws(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "their Foe 2/2, top Best 3/3 Bear green {1}{G}, top Deep 1/1");
        var note = Buy(game, "Ransom Note", "{1}");
        Shows(game, "Deep grave, Best top");
        Pay(game, note, "{2}");
        Shows(game, "Ransom Note grave, " + after);
        if (modes == "goad")
        {
            game.Emit(new TurnBegan(2, P1));
            game.Emit(new SummoningSicknessCleared(P1));
            Fight(game, []);
            Shows(game, "life 18, Foe tapped");
        }
        if (modes != "cloak") return;
        var best = game.State.Battlefield.Single(x => x.FaceDown).Id;
        Assert.Equal(("2/2", true, P0), (PT(game, best), Has(game, best, "Ward"), game.State.Object(best).Controller));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is TurnFaceUp), P0);
        Settle(game);
        Shows(game, "Best 3/3, Best field");
    }

    static bool OwnerMayCast(Game game, ObjectId id, PlayerId owner, string mana)
    {
        Next(game, owner);
        Pool(game, mana, owner);
        game.Emit(new PriorityGiven(owner));
        return game.LegalActions(owner).Any(x => x is CastSpell cast && cast.Card == id);
    }

    [Fact]
    public void Airbenders_Reversal_destroys_an_attacker()
    {
        var game = Open("destroy", "Foe");
        var foe = Lay(game, "their Foe 2/2, their Idle 2/2")[0];
        game.Emit(new TurnBegan(2, P1));
        Attack(game, foe);
        Buy(game, "Airbender's Reversal", "{1}{W}");
        Shows(game, "Foe grave, Idle field, aimed Foe");
    }

    [Theory]
    [InlineData("Mine", 0)]
    [InlineData("Loan", 1)]
    public void Airbenders_Reversal_exiles_a_creature_its_owner_may_cast_for_two(string aims, int owner)
    {
        var game = Open("airbend", aims);
        var all = Lay(game, "Mine 5/5 Bear green {5}{G}, their Loan 5/5 Bear green {5}{G}, their Foe 1/1");
        Controls(game, all[1], P0);
        Buy(game, "Airbender's Reversal", "{1}{W}");
        var id = Id(game, aims);
        Shows(game, $"{aims} exile, aimed Loan|Mine");
        Assert.False(OwnerMayCast(game, id, new(1 - owner), "{2}"));
        Assert.False(OwnerMayCast(game, id, new(owner), "{1}"));
        Assert.True(OwnerMayCast(game, id, new(owner), "{2}"));
        game.Take(game.LegalActions(new(owner)).OfType<CastSpell>().First(x => x.Card == id), new(owner));
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, id), game.State.Player(new(owner)).Pool.Total));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Appa_airbends_another_permanent_of_mine_entering_or_attacking(bool attacks)
    {
        var game = Open(attacks ? "gains flying|airbend" : "airbend", attacks ? "Mine;Rock" : "Rock");
        Lay(game, "Mine 2/2, Rock is Artifact {5}, tapped Forest, their Relic is Artifact");
        var appa = Buy(game, "Appa, Loyal Sky Bison", "{4}{W}{W}");
        Shows(game, attacks ? "Mine +Flying, Rock field" : "Rock exile, Mine -Flying");
        if (attacks)
        {
            Next(game, P0);
            Shows(game, "Mine -Flying");
            Attack(game, appa);
        }
        Shows(game, "Rock exile, Relic field");
        Assert.Equal("Mine|Rock", Said(game).Seen[^1]);
        Assert.True(Has(game, appa, "Flying"));
        Assert.True(OwnerMayCast(game, Id(game, "Rock"), P0, "{2}"));
    }

    [Theory]
    [InlineData("tax", "{1}{G}", false)]
    [InlineData("tax", "{2}{G}", true)]
    [InlineData("arrest", "{1}{G}", true)]
    public void Tax_Collector_taxes_their_spells_until_my_next_turn(string modes, string mana, bool castable)
    {
        var game = Open(modes, "Foe");
        Lay(game, "their Foe 1/1");
        Buy(game, "Tax Collector", "{1}{W}");
        var (mine, theirs) = (Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P1, Zone.Hand));
        Assert.True(Castable(game, mine, "{1}{G}"));
        Next(game, P1);
        Assert.Equal(castable, Castable(game, theirs, mana, P1));
        Next(game, P0); Next(game, P1);
        Assert.True(Castable(game, theirs, "{1}{G}", P1));
    }

    [Theory]
    [InlineData("arrest", false)]
    [InlineData("tax", true)]
    public void Tax_Collector_detains_a_creature_until_my_next_turn(string modes, bool free)
    {
        var game = Open(modes, "Prodigal Sorcerer");
        var (tim, mine) = (Lay(game, "their Prodigal Sorcerer, their Foe 1/1")[0], Lay(game, "Mine 0/9")[0]);
        Buy(game, "Tax Collector", "{1}{W}");
        Shows(game, free ? "Prodigal Sorcerer field" : "aimed Foe|Prodigal Sorcerer");
        Assert.Equal(free, Offered(game, tim, by: P1));
        Fight(game, [mine], (tim, mine));
        Assert.Equal(free, game.State.Object(mine).Damage == 1);
        Next(game, P1);
        Fight(game, [tim]);
        Assert.Equal(free ? 19 : 20, Life(game));
        Next(game, P0);
        game.Emit(new Untapped(tim));
        Assert.True(Offered(game, tim, by: P1));
    }

    [Theory]
    [InlineData("dealt damage", "{2}{B}{B}", "Foe grave, Mine grave, Idle field, their life 20, life 20")]
    [InlineData("dies", "{2}{B}{B}", "Foe field, Mine field, Idle field, their life 20, life 20")]
    [InlineData("entwine", "{4}{B}{B}{B}", "Foe grave, Mine grave, Idle field, their life 14, life 15")]
    public void Shriveling_Rot_destroys_the_hurt_makes_death_cost_life_or_both(string modes, string mana, string after)
    {
        var game = Played("Shriveling Rot", mana, modes, "", "Mine 1/5, their Foe 1/6, Idle 1/4, their Late 1/3", "Foe field");
        Hit(game, Id(game, "Mine"), Id(game, "Foe"), 1);
        Hit(game, Id(game, "Foe"), Id(game, "Mine"), 1);
        Shows(game, after);
        var (life, theirs) = (Life(game), Life(game, P1));
        Dies(game, Id(game, "Idle"));
        Assert.Equal((modes == "dealt damage" ? life : life - 4, theirs), (Life(game), Life(game, P1)));
        Next(game, P1);
        Hit(game, Id(game, "Late"), Id(game, "Late"), 1);
        Shows(game, "Late field");
        Dies(game, Id(game, "Late"));
        Assert.Equal(theirs, Life(game, P1));
    }

    [Theory]
    [InlineData("+2/+2", "{4}{W}", "3/3", 20)]
    [InlineData("gain", "{4}{W}", "1/1", 24)]
    [InlineData("entwine", "{5}{W}{W}", "3/3", 24)]
    public void Stir_the_Pride_lifts_mine_or_has_their_damage_give_life(string modes, string mana, string pt, int life)
    {
        var game = Played("Stir the Pride", mana, modes, "", "Mine 1/1, their Foe 1/1", "Foe 1/1");
        Lay(game, "Late 1/1");
        Shows(game, $"Mine {pt}, Late 1/1");
        Hit(game, Id(game, "Mine"), P1, 1, combat: false);
        Hit(game, Id(game, "Mine"), Id(game, "Foe"), 3);
        Hit(game, Id(game, "Late"), P1, 5);
        Assert.Equal((life, 14), (Life(game), Life(game, P1)));
        Next(game, P1);
        Hit(game, Id(game, "Mine"), P1, 1);
        Assert.Equal((life, "1/1"), (Life(game), PT(game, Id(game, "Mine"))));
    }

    [Theory]
    [InlineData("conceal", "1/1 Green Creature Citizen", "Hexproof", "Flying")]
    [InlineData("reveal", "3/4 Green Creature Hero", "Flying|Vigilance", "Hexproof")]
    public void Secret_Identity_makes_mine_a_Citizen_or_a_Hero_for_a_turn(string modes, string looks, string has, string hasnt)
    {
        var game = Played("Secret Identity", "{U}", modes, "Mine", "Mine 5/5, their Foe 2/2", "aimed Mine");
        var mine = Id(game, "Mine");
        Assert.Equal((looks, true, false), (Looks(game, mine), has.Split('|').All(x => Has(game, mine, x)), Has(game, mine, hasnt)));
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(modes == "conceal" ? "2/2" : "4/5", PT(game, mine));
        Next(game, P1);
        Assert.Equal(("6/6 Green Creature Bear", false), (Looks(game, mine), has.Split('|').Any(x => Has(game, mine, x))));
    }

    [Theory]
    [InlineData("destroy", "Big", "Big grave, aimed Big")]
    [InlineData("becomes", "Foe", "Foe +Indestructible, Mine -Indestructible, aimed Big|Foe|Mine")]
    public void Stone_by_Sunlight_destroys_the_strong_or_turns_one_to_stone(string modes, string aims, string after)
    {
        var game = Played("Stone by Sunlight", "{1}{W}", modes, aims, "Mine 3/9, their Foe 2/2, their Big 4/4", after);
        if (modes == "destroy") return;
        var foe = Id(game, "Foe");
        Assert.Equal("2/2 Green Artifact Creature Bear", Looks(game, foe));
        Hit(game, foe, foe, 3);
        Shows(game, "Foe field");
        Next(game, P1);
        Assert.Equal(("2/2 Green Creature Bear", false), (Looks(game, foe), Has(game, foe, "Indestructible")));
    }

    [Theory]
    [InlineData("gain control", "{3}{R}", "Foe", "Foe mine, Foe +Haste, Foe untapped, Mine field, their life 20, aimed Foe|Mine")]
    [InlineData("sacrifice", "{3}{R}", "P1;Mine", "Foe theirs, Mine grave, their life 18")]
    [InlineData("entwine", "{5}{R}{R}", "Foe;P1;Foe", "Foe grave, Mine field, their life 15")]
    public void Grab_the_Reins_borrows_a_creature_throws_one_or_both(string modes, string mana, string aims, string after)
    {
        var game = Played("Grab the Reins", mana, modes, aims, "Mine 2/2, their Foe 5/5", after);
        Next(game, P1);
        if (modes.StartsWith("gain")) Shows(game, "Foe theirs, Foe -Haste");
    }

    [Fact]
    public void Grab_the_Reins_deals_no_damage_without_a_creature() =>
        Played("Grab the Reins", "{3}{R}", "sacrifice", "P1", "their Foe 5/5", "their life 20, Foe field");

    [Theory]
    [InlineData(false, "remove", "Three;Foe", "Three exile, Foe x1, Other grave")]
    [InlineData(false, "remove", "Three;Jace Beleren", "Three exile, Jace Beleren grave")]
    [InlineData(false, "-x/-x", "Three;Foe", "Three exile, Foe 6/6, Foe x4")]
    [InlineData(true, "-x/-x", "Three;Foe", "Three exile, Foe 6/6, Cemetery Desecrator grave")]
    [InlineData(true, "remove", "Three;Foe", "Three exile, Foe x1")]
    public void Cemetery_Desecrator_exiles_a_card_to_strip_counters_or_shrink(bool dies, string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        if (dies)
        {
            var it = Put(game, "Cemetery Desecrator");
            Settle(game);
            Lay(game, "their Jace Beleren, their Foe 5/5, their grave Three is Sorcery {2}{B}, grave Other 1/1");
            Count(game, Id(game, "Foe"), "+1/+1", 4);
            Dies(game, it);
            Assert.Equal("Other|Three", Said(game).Seen[0]);
        }
        else
        {
            Lay(game, "their Jace Beleren, their Foe 5/5, their grave Three is Sorcery {2}{B}, grave Other 1/1, Mine 1/1");
            Count(game, Id(game, "Foe"), "+1/+1", 4);
            Buy(game, "Cemetery Desecrator", "{4}{B}{B}");
            Shows(game, "Cemetery Desecrator +Menace");
            if (modes == "-x/-x") Assert.Equal("Foe", Said(game).Seen[1]);
        }
        Shows(game, after);
        Next(game, P1);
        if (modes == "-x/-x") Shows(game, "Foe 9/9");
    }

    [Fact]
    public void Cemetery_Desecrator_does_nothing_without_a_card_to_exile()
    {
        var game = Played("Cemetery Desecrator", "{4}{B}{B}", "", "", "their Foe 5/5", "Foe 5/5");
        Assert.Empty(Said(game).Offered);
    }

    [Fact]
    public void Kura_dead_finds_up_to_three_lands()
    {
        var game = Open("search", "Swamp|Mutavault");
        var kura = Buy(game, "Kura, the Boundless Sky", "{3}{G}{G}");
        Assert.True(Has(game, kura, "Flying") && Has(game, kura, "Deathtouch"));
        Lay(game, "top Swamp, top Mutavault, top Shock");
        Dies(game, kura);
        Shows(game, "Swamp hand, Mutavault hand, Shock library, hand 2, tokens 0");
    }

    [Fact]
    public void Kura_dead_leaves_a_Spirit_as_big_as_my_lands_are_many()
    {
        var game = Open("create");
        var kura = Put(game, "Kura, the Boundless Sky");
        Lay(game, "2 Forest, Mutavault, their Plains, Mine 1/1");
        Dies(game, kura);
        Assert.Equal("3/3 Green Creature Spirit", Token(game));
        Lay(game, "Forest");
        Assert.Equal("3/3", PT(game, Tokens(game)[0].Id));
        Shows(game, "hand 0");
    }

    [Theory]
    [InlineData("remove", "Foe", "Foe x2, Foe 7/7")]
    [InlineData("remove", "Few", "Few x0")]
    [InlineData("-x/-x", "Foe", "Foe 7/7, Foe x5, aimed Enemy|Few|Foe")]
    public void Thornmantle_Striker_strips_or_shrinks_by_my_Elves(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Elf 1/1 Elf, Second 1/1 Elf-Druid, Mine 1/1, their Foe 5/5, their grown Few 1/1, their Enemy 1/1 Elf");
        Count(game, Id(game, "Foe"), "+1/+1", 5);
        Buy(game, "Thornmantle Striker", "{4}{B}");
        Shows(game, after);
        Next(game, P1);
        Shows(game, modes == "remove" && aims == "Foe" ? "Foe 7/7" : "Foe 10/10");
    }

    [Theory]
    [InlineData("create two", "", "tokens 2, Mine 2/2")]
    [InlineData("+x/+x", "Foe", "tokens 0, Foe 6/6, Mine 2/2, aimed Foe|Mine|Other")]
    public void Frontline_Rush_makes_Goblins_or_lifts_one_by_my_creatures(string modes, string aims, string after)
    {
        var game = Played("Frontline Rush", "{R}{W}", modes, aims, "Mine 2/2, Other 1/1, their Foe 4/4", after);
        if (modes.StartsWith("create")) Assert.All(Tokens(game), x => Assert.Equal("1/1 Red Creature Goblin", Looks(game, x.Id)));
        else
        {
            Lay(game, "Late 1/1");
            Shows(game, "Foe 6/6");
        }
        Next(game, P1);
        Shows(game, "Foe 4/4");
    }

    [Theory]
    [InlineData("P0", "Swamp field, Swamp tapped, Mountain field, Mountain tapped, Shock grave, Theirs2 grave, library 41")]
    [InlineData("P1", "Swamp library, Mountain field, Mountain tapped, Theirs2 grave, their library 37")]
    public void Will_of_the_Sultai_mills_and_returns_my_lands(string aims, string after) =>
        Played("Will of the Sultai", "{4}{G}", "mills three", aims, "top Under 1/1, top Swamp, top Shock, top Opt, grave Mountain, their grave Theirs2 is Land", after);

    [Fact]
    public void Will_of_the_Sultai_puts_a_counter_for_each_land_of_mine()
    {
        var game = Played("Will of the Sultai", "{4}{G}", "put x", "Mine", "2 tapped Forest, tapped Mutavault, their Plains, Mine 1/1, their Foe 2/2", "Mine x3, Mine 4/4, Mine +Trample, Foe x0, aimed Foe|Mine");
        Next(game, P1);
        Shows(game, "Mine x3, Mine -Trample");
    }

    [Theory]
    [InlineData("deals x", "Foe", "Foe d4, aimed Fleetwheel Cruiser|Foe|Golem|Mine")]
    [InlineData("destroy", "Rock", "Rock grave, Foe d0")]
    public void Collision_Course_counts_creatures_and_Vehicles_once_each(string modes, string aims, string after) =>
        Played("Collision Course", "{1}{W}", modes, aims, "Mine 2/2, Golem is Artifact-Creature, Smuggler's Copter, Fleetwheel Cruiser, Relic is Artifact, their Foe 5/5, their Rock is Artifact", after);

    [Theory]
    [InlineData("return up to two", "{3}{U}", "Foe|Mine", "Foe hand, Mine hand, hand 3, their hand 1, their tokens 0")]
    [InlineData("return up to two", "{3}{U}", "-", "Foe field, Mine field, hand 2")]
    [InlineData("scry 2", "{3}{U}", "Best", "hand 4, Best library, Good hand, Next hand")]
    [InlineData("target player creates", "{3}{U}", "P0", "hand 2, tokens 1, their tokens 0")]
    [InlineData("return up to two|scry 2|target player creates", "{5}{U}{U}{U}", "Foe|Mine;P0;-", "hand 5, tokens 1, Best hand, Good hand, Mine hand, Foe hand")]
    [InlineData("target player creates|return up to two", "{5}{U}{U}{U}", "Foe;P1", "Foe hand, hand 2, their tokens 1, tokens 0")]
    public void Inscription_of_Insight_does_one_thing_or_when_kicked_any_number(string modes, string mana, string aims, string after)
    {
        var game = Played("Inscription of Insight", mana, modes, aims, "Mine 1/1, their Foe 1/1, 2 hand Forest, top Next 1/1, top Good 1/1, top Best 1/1", after);
        if (Tokens(game).Concat(Tokens(game, P1)).FirstOrDefault() is { } made)
        {
            var size = Hand(game, made.Controller);
            Assert.Equal($"{size}/{size} Blue Creature Illusion", Looks(game, made.Id));
            Lay(game, "hand Forest, their hand Forest");
            Assert.Equal($"{size}/{size}", PT(game, made.Id));
        }
    }

    [Fact]
    public void Yuriko_Hope_from_the_Shadows_weakens_by_my_graveyard()
    {
        var game = Open("gets -x", "Foe");
        Lay(game, "3 grave Forest, their grave Swamp, their Foe 5/5, Mine 1/1");
        Begin(game, Step.Upkeep, P1);
        Buy(game, "Yuriko, Hope from the Shadows", "{U}");
        Shows(game, "Foe 2/5");
        Assert.Equal("Foe|Mine|Yuriko, Hope from the Shadows", Said(game).Seen[0]);
        Next(game, P0);
        Shows(game, "Foe 5/5");
    }

    [Fact]
    public void Yuriko_Hope_from_the_Shadows_surveils() =>
        Played("Yuriko, Hope from the Shadows", "{U}", "surveil", "Best", "top Good 1/1, top Best 1/1, their Foe 1/1", "Best grave, Good top, hand 0, Foe 1/1");

    [Theory]
    [InlineData("draw five", "{2}{B}{B}{B}", "hand 7, life 15, tokens 0", "")]
    [InlineData("create", "{2}{B}{B}{B}", "hand 2, life 20, tokens 1", "2/2")]
    [InlineData("entwine", "{6}{B}{B}{B}", "hand 7, life 15, tokens 1", "7/7")]
    public void Promise_of_Power_draws_five_makes_a_Demon_or_both(string modes, string mana, string after, string pt)
    {
        var game = Played("Promise of Power", mana, modes, "", "2 hand Forest, 4 their hand Forest", after);
        if (pt == "") return;
        var demon = Tokens(game)[0].Id;
        Assert.Equal(($"{pt} Black Creature Demon", true), (Looks(game, demon), Has(game, demon, "Flying")));
    }

    [Theory]
    [InlineData("+1/+1 counters", "{1}{G}", "Mine", "Mine 4/4, life 20")]
    [InlineData("gains x", "{1}{G}", "P0", "life 23, their life 20, Mine x0")]
    [InlineData("gains x", "{1}{G}", "P1", "life 20, their life 24")]
    [InlineData("fights", "{1}{G}", "Mine;Foe", "Mine grave, Foe d2, aimed Mine|Tall;Foe")]
    [InlineData("fights|+1/+1 counters|gains x", "{3}{G}{G}", "Mine;P0;Mine;Foe", "Mine grave, Foe grave, life 24")]
    public void Inscription_of_Abundance_does_one_thing_or_when_kicked_any_number(string modes, string mana, string aims, string after) =>
        Played("Inscription of Abundance", mana, modes, aims, "Mine 2/2, Tall 3/9, their Foe 4/4", after);

    [Theory]
    [InlineData("dinosaur", true, "3/3", 1)]
    [InlineData("dinosaur", false, "3/3", 1)]
    [InlineData("vampire", true, "1/1", 2)]
    [InlineData("vampire", false, "1/1", 2)]
    public void Ghalta_and_Mavren_bring_a_Dinosaur_or_Vampires_as_I_attack(string modes, bool along, string pt, int tokens)
    {
        var game = Open(modes);
        Lay(game, "Three 3/3, Small 1/1, Idle 9/9");
        var it = Buy(game, "Ghalta and Mavren", "{3}{G}{G}{W}{W}");
        Shows(game, "Ghalta and Mavren 12/12, Ghalta and Mavren +Trample");
        game.Emit(new SummoningSicknessCleared(P0));
        ObjectId[] attackers = [Id(game, "Three"), Id(game, "Small"), .. along ? new[] { it } : []];
        Combat(game, Step.DeclareAttackers, attackers);
        var made = Tokens(game);
        Assert.Equal(tokens, made.Count);
        Assert.All(made, x => Assert.Equal((modes == "dinosaur", modes == "dinosaur"), (x.Tapped, x.Attacking)));
        Assert.All(made, x => Assert.Equal(modes == "dinosaur" ? $"{pt} Green Creature Dinosaur" : "1/1 White Creature Vampire", Looks(game, x.Id)));
        Assert.True(Has(game, made[0].Id, modes == "dinosaur" ? "Trample" : "Lifelink"));
        Combat(game, Step.CombatDamage, attackers);
        Shows(game, $"their life {20 - 4 - (along ? 12 : 0) - (modes == "dinosaur" ? 3 : 0)}");
    }

    [Theory]
    [InlineData("dinosaur")]
    [InlineData("vampire")]
    public void Ghalta_and_Mavren_attacking_alone_bring_nothing(string modes)
    {
        var game = Open(modes);
        var it = Put(game, "Ghalta and Mavren");
        Lay(game, "Idle 9/9");
        Attack(game, it);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("feed", "their life 12, life 23")]
    [InlineData("friends", "their life 16, life 26")]
    public void Astarion_the_Decadent_repeats_the_life_lost_or_gained(string modes, string after)
    {
        var game = Open($"{modes}|{modes}");
        var it = Buy(game, "Astarion, the Decadent", "{4}{W}{B}");
        Assert.True(Has(game, it, "Deathtouch") && Has(game, it, "Lifelink"));
        Hit(game, it, P1, 3);
        Hit(game, Lay(game, "Mine 1/1")[0], P1, 1);
        Shows(game, "life 23, their life 16");
        Begin(game, Step.End);
        Shows(game, after);
        var (life, theirs) = (Life(game), Life(game, P1));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("destroy", "Priest", "Priest grave, their life 20, aimed Priest")]
    [InlineData("return", "Dead", "Dead hand, Rest grave, aimed Dead")]
    [InlineData("loses 2", "P1", "their life 18, life 20, Priest field")]
    public void Misery_Charm_destroys_or_returns_a_Cleric_or_drains_two(string modes, string aims, string after) =>
        Played("Misery Charm", "{B}", modes, aims, "Mine 1/1, their Priest 1/1 Cleric, grave Dead 1/1 Cleric, grave Rest 1/1, their grave Theirs 1/1 Cleric", after);

    [Theory]
    [InlineData("draws x", "P1", "their hand 3, hand 0, their library 37, their grave 0, aimed P0|P1")]
    [InlineData("mills twice", "P1", "their hand 0, their library 34, their grave 6")]
    [InlineData("mills twice", "P0", "library 34, grave 7, their grave 0")]
    public void Drown_in_Dreams_draws_x_or_mills_twice_x(string modes, string aims, string after) =>
        Played("Drown in Dreams", "{5}{U}", modes, aims, "", after);
}
