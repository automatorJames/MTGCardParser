using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 030: planeswalkers' larger abilities, and spells and abilities with modes: spree, charms, commands, sieges, entwine.</summary>
public sealed class Parcel030Tests : CardPlay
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

    /// <summary>Activates a loyalty ability by its label ("[+1]"), a new turn of its player's begun if one was used, and sees that its loyalty changes by that.</summary>
    static void Loyal(Game game, ObjectId walker, string label, int with = 0, bool settle = true)
    {
        if (with > 0) Count(game, walker, "loyalty", with - Loyalty(game, walker));
        List<ActivateAbility> Offered() => Abilities(game, walker).Where(x => x.Text.StartsWith(label)).ToList();
        if (Offered().Count == 0) Next(game, P0);
        var before = Loyalty(game, walker);
        game.Take(Offered().First(), P0);
        if (int.TryParse(label.Trim('[', ']'), out var by) && In(game, walker) == Zone.Battlefield)
            Assert.Equal(before + by, Loyalty(game, walker));
        if (settle)
            Settle(game);
    }

    /// <summary>The next turn, this player's, through its untap step.</summary>
    static void Untaps(Game game, PlayerId whose)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        Combat(game, Step.Untap, []);
    }

    static GameObject Emblem(Game game) => Assert.Single(game.State.Emblems);

    [Fact]
    public void Gideon_Martial_Paragon_untaps_and_lifts_the_creatures_there_are()
    {
        var game = Open();
        Lay(game, "tapped Mine 2/2, Other 1/1, their tapped Foe 2/2, tapped Rock is Artifact");
        var gideon = Buy(game, "Gideon, Martial Paragon", "{4}{W}");
        Assert.Equal(5, Loyalty(game, gideon));
        Loyal(game, gideon, "[+2]");
        Lay(game, "Late 2/2");
        Shows(game, "Mine untapped, Mine 3/3, Other 2/2, Foe tapped, Foe 2/2, Rock tapped, Late 2/2");
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Fact]
    public void Gideon_Martial_Paragon_is_a_soldier_no_damage_is_dealt_to()
    {
        var game = Open();
        var gideon = Put(game, "Gideon, Martial Paragon");
        var foe = Lay(game, "their Foe 2/2")[0];
        Loyal(game, gideon, "[0]");
        Assert.Equal("5/5 White Creature Planeswalker Gideon Human Soldier", Looks(game, gideon));
        Assert.True(Has(game, gideon, "Indestructible"));
        Hit(game, foe, gideon, 3);
        Assert.Equal((5, 0), (Loyalty(game, gideon), game.State.Object(gideon).Damage));
        Next(game, P1);
        Assert.Equal("White Planeswalker Gideon", Looks(game, gideon));
        Hit(game, foe, gideon, 3);
        Assert.Equal(2, Loyalty(game, gideon));
    }

    [Fact]
    public void Gideon_Martial_Paragon_taps_their_creatures_and_lifts_mine()
    {
        var game = Open();
        var gideon = Put(game, "Gideon, Martial Paragon");
        Lay(game, "Mine 2/2, their Foe 2/2, their Rock is Artifact");
        Loyal(game, gideon, "[-10]", with: 11);
        Shows(game, "Mine 4/4, Mine untapped, Foe tapped, Foe 2/2, Rock untapped");
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Fact]
    public void Archangel_Elspeth_makes_a_soldier_and_an_angel()
    {
        var game = Open(aims: "Foe");
        Lay(game, "their Foe 2/2 Bear black, Mine 1/1");
        var elspeth = Buy(game, "Archangel Elspeth", "{2}{W}{W}");
        Loyal(game, elspeth, "[+1]");
        Assert.Equal((5, "1/1 White Creature Soldier"), (Loyalty(game, elspeth), Token(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Lifelink"));
        Loyal(game, elspeth, "[-2]");
        Next(game, P1); Next(game, P0);
        Shows(game, "Foe 4/4, Foe x2, Foe +Flying, Mine 1/1, Mine -Flying");
        Assert.Equal("4/4 Black Creature Angel Bear", Looks(game, Id(game, "Foe")));
    }

    [Fact]
    public void Archangel_Elspeth_returns_permanent_cards_of_three_or_less()
    {
        var game = Open();
        var elspeth = Put(game, "Archangel Elspeth");
        Lay(game, "grave Three 3/3 Bear green {2}{G}, grave Four 4/4 Bear green {3}{G}, grave Rock is Artifact {1}, grave Forest, grave Shock, their grave Theirs 1/1");
        Loyal(game, elspeth, "[-6]", with: 7);
        Shows(game, "Three field, Four grave, Rock field, Forest grave, Shock grave, Theirs grave");
    }

    [Fact]
    public void Ajani_Unyielding_takes_the_nonland_permanents_of_three()
    {
        var game = Open();
        Lay(game, "top Deep 1/1, top Rock is Artifact, top Shock, top Swamp");
        var ajani = Buy(game, "Ajani Unyielding", "{4}{G}{W}");
        Loyal(game, ajani, "[+2]");
        Shows(game, "Rock hand, Deep top, hand 1, library 43");
        Assert.Equal((6, "Shock Swamp"), (Loyalty(game, ajani), string.Join(" ", game.P0().Library.TakeLast(2).Select(x => game.State.Object(x).Card.Name).Order())));
    }

    [Fact]
    public void Ajani_Unyielding_exiles_for_life_and_grows_the_others()
    {
        var game = Open(aims: "Foe");
        var ajani = Put(game, "Ajani Unyielding");
        Lay(game, "their grown Foe 3/3, their Rest 1/1, Mine 1/1, their Jace Beleren");
        var (mine, theirs) = (Put(game, "Tezzeret the Seeker"), Id(game, "Jace Beleren"));
        var (had, theirHad) = (Loyalty(game, mine), Loyalty(game, theirs));
        Loyal(game, ajani, "[-2]");
        Shows(game, "Foe exile, their life 24, life 20");
        Loyal(game, ajani, "[-9]", with: 10);
        Shows(game, "Mine x5, Rest x0");
        Assert.Equal((1, had + 5, theirHad), (Loyalty(game, ajani), Loyalty(game, mine), Loyalty(game, theirs)));
    }

    [Theory]
    [InlineData(true, "Leaf field, Ember hand, Moss hand")]
    [InlineData(false, "Leaf hand, Ember hand, Moss hand")]
    public void Garruk_Caller_of_Beasts_finds_creatures_and_puts_a_green_one_down(bool yes, string after)
    {
        var game = Open(aims: "Leaf", me: new Do(yes: yes));
        var garruk = Buy(game, "Garruk, Caller of Beasts", "{4}{G}{G}");
        Lay(game, "top Sixth 1/1, top Leaf 2/2, top Forest, top Ember 2/2 Bear red, top Shock, top Rock is Artifact");
        Loyal(game, garruk, "[+1]");
        Shows(game, "Leaf hand, Ember hand, Sixth top, hand 2, library 44");
        Lay(game, "their hand Theirs 1/1, hand Moss 1/1");
        Loyal(game, garruk, "[-3]");
        Assert.Equal(yes ? "Leaf|Moss" : null, Said(game).Seen.FirstOrDefault());
        Shows(game, after);
    }

    [Fact]
    public void Garruk_Caller_of_Beasts_has_an_emblem_that_finds_a_creature_for_each_creature_spell()
    {
        var game = Open(aims: "Found");
        var garruk = Put(game, "Garruk, Caller of Beasts");
        Loyal(game, garruk, "[-7]", with: 8);
        Lay(game, "top Found 5/5, top Rock is Artifact");
        Cast(game, "Sol Ring");
        Next(game, P1);
        Cast(game, Creature("Theirs"), P1);
        Next(game, P0);
        Shows(game, "Found library");
        var bear = Cast(game, Creature("Cast"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(Zone.Stack, In(game, bear));
        Shows(game, "Found field, Rock library");
        Assert.Equal("Garruk, Caller of Beasts", Emblem(game).Card.Name.Replace(" emblem", "", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Wrenn_and_Seven_finds_lands_and_puts_them_down_tapped()
    {
        var game = Open();
        var wrenn = Buy(game, "Wrenn and Seven", "{3}{G}{G}");
        Lay(game, "top Fifth 1/1, top Swamp, top Shock, top Island, top Leaf 2/2, hand Held 1/1");
        Loyal(game, wrenn, "[+1]");
        Shows(game, "Swamp hand, Island hand, Shock grave, Leaf grave, Fifth top");
        Loyal(game, wrenn, "[0]");
        Shows(game, "Swamp field, Island field, Swamp tapped, Island tapped, Held hand");
        Loyal(game, wrenn, "[-3]");
        var treefolk = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2 Green Creature Treefolk", true, 3), (Looks(game, treefolk), Has(game, treefolk, "Reach"), Loyalty(game, wrenn)));
        Lay(game, "Forest, their Plains");
        Assert.Equal("3/3", PT(game, treefolk));
    }

    [Fact]
    public void Wrenn_and_Seven_returns_the_permanent_cards_and_no_hand_is_too_large()
    {
        var game = Open();
        var wrenn = Put(game, "Wrenn and Seven");
        Lay(game, "7 grave Forest, grave Leaf 2/2, grave Shock, their grave Theirs 1/1");
        Loyal(game, wrenn, "[-8]", with: 8);
        Shows(game, "Leaf hand, Shock grave, Theirs grave, Wrenn and Seven hand, hand 9");
        Next(game, P1);
        Shows(game, "hand 9");
        Emblem(game);
    }

    [Fact]
    public void Nissa_Natures_Artisan_gains_finds_and_lifts()
    {
        var game = Open();
        Lay(game, "top Third 1/1, top Shock, top Swamp, Mine 2/2, their Foe 2/2");
        var nissa = Buy(game, "Nissa, Nature's Artisan", "{4}{G}{G}");
        Loyal(game, nissa, "[+3]");
        Shows(game, "life 23");
        Loyal(game, nissa, "[-4]");
        Shows(game, "Swamp field, Swamp untapped, Shock hand, Third top");
        Loyal(game, nissa, "[-12]", with: 13);
        Shows(game, "Mine 7/7, Mine +Trample, Foe 2/2");
    }

    [Fact]
    public void Dovin_Architect_of_Law_draws_and_holds_a_creature_down()
    {
        var game = Open(aims: "Foe");
        Lay(game, "their Foe 2/2, their tapped Other 2/2");
        var dovin = Buy(game, "Dovin, Architect of Law", "{4}{W}{U}");
        Loyal(game, dovin, "[+1]");
        Shows(game, "life 22, hand 1");
        Loyal(game, dovin, "[-1]");
        Shows(game, "Foe tapped");
        Untaps(game, P1);
        Shows(game, "Foe tapped, Other untapped");
        Untaps(game, P0); Untaps(game, P1);
        Shows(game, "Foe untapped");
    }

    [Fact]
    public void Dovin_Architect_of_Law_taps_everything_and_an_untap_step_is_skipped()
    {
        var game = Open();
        var dovin = Put(game, "Dovin, Architect of Law");
        Lay(game, "their Foe 2/2, their Plains, their Rock is Artifact, Mine 2/2");
        Loyal(game, dovin, "[-9]", with: 10);
        Shows(game, "Foe tapped, Plains tapped, Rock tapped, Mine untapped");
        Untaps(game, P1);
        Shows(game, "Foe tapped, Plains tapped, Rock tapped");
        Untaps(game, P0); Untaps(game, P1);
        Shows(game, "Foe untapped, Plains untapped, Rock untapped");
    }

    [Fact]
    public void Invasion_of_New_Phyrexia_makes_x_knights_and_Teferi_of_Zhalfir()
    {
        var game = Open(them: new Do("Knight"));
        var siege = Buy(game, "Invasion of New Phyrexia // Teferi Akosa of Zhalfir", "{W}{U}{3}");
        Assert.Equal((3, 6), (Tokens(game).Count, Counters(game, siege, "defense")));
        Assert.All(Tokens(game), x => Assert.Equal(("2/2 White Blue Creature Knight", true), (Looks(game, x.Id), Has(game, x.Id, "Vigilance"))));
        game.DealDamage(Tokens(game)[0].Id, TargetRef.Of(siege), 6, true);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 4, 3), (In(game, siege), Loyalty(game, siege), Tokens(game).Count));
        Loyal(game, siege, "[-2]");
        Lay(game, "Mine 2/2, their Foe 2/2 Knight");
        Assert.All(Tokens(game), x => Assert.Equal("3/2", PT(game, x.Id)));
        Shows(game, "Mine 2/2, Foe 2/2");
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Pool(game, "{R}{1}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        ResolveTop(game);
        Settle(game);
        Assert.Equal((0, 2), (game.State.Player(P1).Pool.Total, Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, "hand 3")]
    [InlineData(false, "hand 1")]
    public void Teferi_Akosa_of_Zhalfir_draws_two_and_discards_a_creature_card_or_two_cards(bool creature, string after)
    {
        var game = Open();
        var teferi = Teferi(game);
        Lay(game, "hand Shock" + (creature ? ", hand Leaf 1/1" : ""));
        Loyal(game, teferi, "[+1]");
        Shows(game, after + (creature ? ", Leaf grave, Shock hand" : ""));
        if (creature)
            Shows(game, "library 38");
    }

    static ObjectId Teferi(Game game)
    {
        var siege = Put(game, "Invasion of New Phyrexia // Teferi Akosa of Zhalfir");
        Settle(game);
        Count(game, siege, "defense", -6);
        Assert.Contains("Planeswalker", Now(game, siege).Types);
        return siege;
    }

    [Fact]
    public void Teferi_Akosa_of_Zhalfir_shuffles_away_what_costs_as_much_as_creatures_were_tapped()
    {
        var game = Open(aims: "One|Two;Cheap");
        var teferi = Teferi(game);
        Lay(game, "One 1/1, Two 1/1, Three 1/1, tapped Four 1/1, Own 1/1, their Cheap is Artifact {2}, their Dear is Artifact {3}, their Plains");
        Loyal(game, teferi, "[-3]");
        Assert.Equal("One|Own|Three|Two", Said(game).Seen[0]);
        Assert.Equal("Cheap", Said(game).Seen[1]);
        Shows(game, "One tapped, Two tapped, Three untapped, Cheap library, Dear field, their library 41");
    }

    [Theory]
    [InlineData("their Foe 2/2, their hand Opt", "Foe", "Foe grave, Opt hand, their life 20")]
    [InlineData("their hand Opt, their Plains", "Opt", "Opt grave, Plains field, their life 20")]
    [InlineData("their Plains", "", "Plains field, their life 17")]
    public void Nicol_Bolas_the_Deceiver_takes_a_permanent_a_card_or_three_life(string board, string gives, string after)
    {
        var game = Open(them: new Do(gives, says: gives == "Foe" ? "sacrifice" : "discard"));
        Lay(game, board + ", Mine 1/1, hand Shock");
        var bolas = Buy(game, "Nicol Bolas, the Deceiver", "{5}{U}{B}{R}");
        Loyal(game, bolas, "[+3]");
        Shows(game, after + ", Mine field, Shock hand, life 20");
    }

    [Fact]
    public void Nicol_Bolas_the_Deceiver_lets_them_keep_all_for_three_life()
    {
        var game = Open(them: new Do(says: "life", yes: false));
        Lay(game, "their Foe 2/2, their hand Opt");
        var bolas = Put(game, "Nicol Bolas, the Deceiver");
        Loyal(game, bolas, "[+3]");
        Shows(game, "Foe field, Opt hand, their life 17");
    }

    [Fact]
    public void Nicol_Bolas_the_Deceiver_destroys_and_ends_it()
    {
        var game = Open(aims: "Foe");
        var bolas = Put(game, "Nicol Bolas, the Deceiver");
        Lay(game, "their Foe 2/2");
        Loyal(game, bolas, "[-3]");
        Shows(game, "Foe grave, hand 1");
        Loyal(game, bolas, "[-11]", with: 12);
        Shows(game, "their life 13, life 20, hand 8, their hand 0");
    }

    [Theory]
    [InlineData(2, "Two", "One|Two")]
    [InlineData(1, "One", "One")]
    [InlineData(4, "Three", "One|Three|Two")]
    public void Tezzeret_the_Seeker_fetches_an_artifact_of_x_or_less(int x, string takes, string among)
    {
        var game = Open(aims: takes, me: new Do(number: x));
        var tezzeret = Buy(game, "Tezzeret the Seeker", "{3}{U}{U}");
        Lay(game, "top One is Artifact {1}, top Two is Artifact {2}, top Three is Artifact {3}, top Five is Artifact {5}, top Bear 1/1 Bear green {G}");
        Loyal(game, tezzeret, "[−X]");
        Shows(game, takes + " field, Five library, Bear library");
        Assert.Equal((among, 4 - x), (Said(game).Seen[0], Loyalty(game, tezzeret)));
    }

    [Fact]
    public void Tezzeret_the_Seeker_untaps_two_artifacts_and_makes_them_all_creatures()
    {
        var game = Open(aims: "One|Two");
        var tezzeret = Put(game, "Tezzeret the Seeker");
        Lay(game, "tapped One is Artifact, tapped Two is Artifact, tapped Three is Artifact, their Theirs is Artifact, grown Golem is Artifact-Creature, Bear 1/1");
        Loyal(game, tezzeret, "[+1]");
        Shows(game, "One untapped, Two untapped, Three tapped");
        Loyal(game, tezzeret, "[-5]", with: 6);
        Shows(game, "One 5/5, Three 5/5, Golem 6/6, Bear 1/1");
        Assert.Equal(("5/5 Colorless Artifact Creature", "Colorless Artifact"), (Looks(game, Id(game, "One")), Looks(game, Id(game, "Theirs"))));
        Next(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, Id(game, "One")));
    }

    [Fact]
    public void Sorin_Vengeful_Bloodlord_drains_in_my_turn_only()
    {
        var game = Open(aims: "P1");
        Lay(game, "Mine 2/2, their Foe 2/2, their Jace Beleren");
        var sorin = Buy(game, "Sorin, Vengeful Bloodlord", "{2}{W}{B}");
        Loyal(game, sorin, "[+2]");
        Shows(game, "life 21, their life 19, Mine +Lifelink, Foe -Lifelink");
        Assert.Equal("Jace Beleren|P0|P1|Sorin, Vengeful Bloodlord", Said(game).Seen[0]);
        Hit(game, Id(game, "Mine"), P1, 2);
        Shows(game, "life 23");
        Next(game, P1);
        Hit(game, Id(game, "Mine"), P1, 2);
        Shows(game, "life 23, Mine -Lifelink");
    }

    [Fact]
    public void Sorin_Vengeful_Bloodlord_returns_a_creature_of_just_x_as_a_vampire()
    {
        var game = Open(aims: "Two", me: new Do(number: 2));
        var sorin = Put(game, "Sorin, Vengeful Bloodlord");
        Lay(game, "grave One 1/1 Bear green {G}, grave Two 2/2, grave Three 3/3 Bear green {2}{G}, grave Rock is Artifact, their grave Theirs 2/2");
        Loyal(game, sorin, "[−X]");
        Assert.Equal(("Two", 2), (Said(game).Seen[0], Loyalty(game, sorin)));
        Next(game, P1);
        Assert.Equal("2/2 Green Creature Bear Vampire", Looks(game, Id(game, "Two")));
    }

    [Fact]
    public void Huatli_Warrior_Poet_gains_makes_a_dinosaur_and_divides_damage()
    {
        var game = Open(aims: "Foe|Other", me: new Do(number: 3));
        Lay(game, "Mine 4/4, Small 1/1, their Big 6/6, their Foe 5/5, their Other 3/3, their Bird 2/2");
        var huatli = Buy(game, "Huatli, Warrior Poet", "{3}{R}{W}");
        Loyal(game, huatli, "[+2]");
        Shows(game, "life 24");
        Loyal(game, huatli, "[0]");
        Assert.Equal(("3/3 Green Creature Dinosaur", true), (Token(game), Has(game, Tokens(game)[0].Id, "Trample")));
        Count(game, huatli, "loyalty", -1);
        Said(game).Rest.Blocking = null;
        Loyal(game, huatli, "[−X]");
        Assert.Equal((2, 1), (game.State.Object(Id(game, "Foe")).Damage + 0, game.State.Object(Id(game, "Other")).Damage));
        Assert.Equal("Bird", Blockers(game, Id(game, "Mine"), "Foe", "Other", "Bird"));
        Next(game, P1); Next(game, P0);
        Assert.Equal("Foe Other Bird", Blockers(game, Id(game, "Mine"), "Foe", "Other", "Bird"));
    }

    /// <summary>Which of these the engine lets block an attacker; then the combat is over, before damage.</summary>
    static string Blockers(Game game, ObjectId attacker, params string[] blockers)
    {
        ObjectId[] ids = [.. blockers.Select(x => Id(game, x))];
        (ObjectId, ObjectId)[] blocks = [.. ids.Select(x => (x, attacker))];
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], blocks);
        Assert.True(game.State.Object(attacker).Attacking);
        var did = string.Join(" ", ids.Where(x => game.State.Object(x).Blocks(attacker)).Select(x => game.State.Object(x).Card.Name));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        Begin(game, Step.Main2, game.State.ActivePlayer);
        return did;
    }

    [Theory]
    [InlineData("gets +1/+0|gets +1/+0|destroy each", "Mine;Three", "Mine 3/2, Mine +Deathtouch, Three 4/3, Three +Deathtouch, Foe grave, Zombie field, Four field", "Mine 2/2 Zombie")]
    [InlineData("when this creature dies|destroy each", "Three", "Three field, Three tapped, Three theirs, Foe grave", "Mine 2/2")]
    [InlineData("when this creature dies|when this creature dies|gets +1/+0", "Foe;Mine;Three", "Foe 3/2, Mine -Deathtouch, Foe +Deathtouch, Three field", "Mine 2/2")]
    public void Helas_Arcanum_does_five_pawprints_worth_in_the_order_printed(string modes, string aims, string after, string mine)
    {
        var game = Played("Hela's Arcanum", "{3}{B}{B}", modes, aims, mine + ", their Foe 2/2, their Three 3/3, their Zombie 1/1 Zombie, their Four 4/4", after);
        Next(game, P1);
        if (modes.StartsWith("gets"))
            Shows(game, "Three 3/3, Three -Deathtouch");
        Dies(game, Id(game, "Three"));
        Shows(game, "Three grave");
    }

    [Fact]
    public void Helas_Arcanum_gives_a_return_that_lasts_the_turn()
    {
        var game = Played("Hela's Arcanum", "{3}{B}{B}", "when this creature dies", "Mine", "Mine 2/2, Other 2/2", "Mine field");
        Dies(game, Id(game, "Other")); Dies(game, Id(game, "Mine"));
        Shows(game, "Other grave, Mine field, Mine tapped");
        Dies(game, Id(game, "Mine"));
        Shows(game, "Mine grave");
    }

    [Theory]
    [InlineData("{U}{1}", "becomes a white rabbit", "Foe", "Foe 1/2, hand 0")]
    [InlineData("{U}{3}", "draws two", "P1", "Foe 5/5, their hand 2, hand 0")]
    [InlineData("{U}{4}", "becomes a white rabbit|draws two", "Foe;P0", "Foe 1/2, hand 2")]
    public void Metamorphic_Blast_makes_a_rabbit_and_draws(string mana, string modes, string aims, string after)
    {
        var game = Played("Metamorphic Blast", mana, modes, aims, "their grown Foe 4/4 Bear blue, worn Flight, Mine 2/2", after);
        if (!modes.StartsWith("becomes"))
            return;
        Assert.Equal("1/2 White Creature Rabbit", Looks(game, Id(game, "Foe")));
        Shows(game, "Foe +Flying");
        Next(game, P1);
        Assert.Equal("5/5 Blue Creature Bear", Looks(game, Id(game, "Foe")));
    }

    [Theory]
    [InlineData("{1}{B}{1}", "search your library", "Deep", "Deep grave, Two grave, library 40")]
    [InlineData("{1}{B}{2}", "return up to two", "Two|Three", "Deep library")]
    [InlineData("{1}{B}{2}", "return up to two", "Two|Other", "Two field, Other field, Three grave")]
    [InlineData("{1}{B}{3}", "search your library|return up to two", "Deep;Deep|Other", "Deep field, Other field, Two grave, Shock grave, Five grave")]
    public void Lively_Dirge_buries_a_card_and_returns_two_worth_four(string mana, string modes, string aims, string after)
    {
        var game = Played("Lively Dirge", mana, modes, aims, "top Deep 2/2, grave Two 2/2, grave Other 1/1, grave Three 3/3 Bear green {2}{G}, grave Five 5/5 Bear green {4}{G}, grave Shock", after);
        Assert.InRange(game.State.Battlefield.Sum(x => x.Card.ManaCost.ManaValue), modes.StartsWith("return") ? 2 : 0, 4);
    }

    [Theory]
    [InlineData("{2}{W}{2}", "return target creature", "Bear", "Bear field, Cart grave, Sword grave", "Bear|Horse")]
    [InlineData("{2}{W}{1}", "mount or vehicle", "Horse", "Horse field, Bear grave", "Debris Beetle|Horse")]
    [InlineData("{2}{W}{1}", "mount or vehicle", "Debris Beetle", "Debris Beetle field", "Debris Beetle|Horse")]
    public void One_Last_Job_returns_a_creature_a_mount_or_a_vehicle(string mana, string modes, string aims, string after, string among)
    {
        var game = Played("One Last Job", mana, modes, aims, "grave Bear 2/2, grave Horse 2/2 Horse-Mount, grave Debris Beetle, grave Cart is Artifact, grave Sword is Artifact, their grave Theirs 2/2", after);
        Assert.Equal(among, Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("Rancor", "Mine 4/2")]
    [InlineData("Short Sword", "Mine 3/3")]
    public void One_Last_Job_returns_an_aura_or_equipment_attached_to_my_creature(string card, string after)
    {
        var game = Played("One Last Job", "{2}{W}{1}", "aura or equipment", card, $"grave Rancor, grave Short Sword, grave Rock is Artifact, Mine 2/2, their Foe 2/2", after + ", Foe 2/2");
        Assert.Equal("Rancor|Short Sword", Said(game).Seen[0]);
        Assert.Equal(Id(game, "Mine"), game.State.Object(Id(game, card)).AttachedTo);
    }

    [Fact]
    public void One_Last_Job_attaches_to_the_creature_it_has_just_returned()
    {
        var game = Played("One Last Job", "{2}{W}{4}", "return target creature|mount or vehicle|aura or equipment", "Bear;Horse;Rancor;Bear", "grave Bear 2/2, grave Horse 2/2 Horse-Mount, grave Rancor", "Bear 4/2, Horse 2/2");
        Assert.Equal(Zone.Battlefield, In(game, Id(game, "Rancor")));
    }

    [Fact]
    public void Unfortunate_Accident_destroys_and_makes_a_mercenary()
    {
        var game = Played("Unfortunate Accident", "{B}{2}{B}{1}", "destroy|mercenary", "Foe;Mine", "their Foe 2/2, their Other 2/2", "Foe grave, Other field");
        var mercenary = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 Red Creature Mercenary", Looks(game, mercenary));
        Lay(game, "Mine 2/2");
        OnlyAsASorcery(game, mercenary, "{T}");
        Pay(game, mercenary, "{T}");
        Shows(game, "Mine 3/2, Other 2/2");
        Assert.Equal("Mercenary|Mine", Said(game).Seen[1]);
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Theory]
    [InlineData("{R}{R}{1}", "each outlaw", "grave", "field")]
    [InlineData("{R}{R}{1}", "each non-outlaw", "field", "grave")]
    [InlineData("{R}{R}{2}", "each outlaw|each non-outlaw", "grave", "grave")]
    public void Caught_in_the_Crossfire_hits_outlaws_or_the_others(string mana, string modes, string outlaws, string others) =>
        Played("Caught in the Crossfire", mana, modes, "", "Assassin 1/2 Assassin, Mercenary 1/2 Mercenary, their Pirate 1/2 Pirate, their Rogue 1/2 Human-Rogue, Warlock 1/2 Warlock, Bear 1/2, their Wizard 1/2 Wizard, their Sturdy 1/3 Pirate",
            string.Join(", ", new[] { "Assassin", "Mercenary", "Pirate", "Rogue", "Warlock" }.Select(x => $"{x} {outlaws}")) + $", Bear {others}, Wizard {others}, Sturdy field, their life 20");

    [Theory]
    [InlineData("{U}{U}{2}", "two target creatures", "Mine|Foe", "Mine theirs, Foe mine, Rock mine, Relic theirs", "Foe|Mine|Other")]
    [InlineData("{U}{U}{1}", "two target artifacts", "Rock|Relic", "Rock theirs, Relic mine, Mine mine", "Relic|Rock")]
    [InlineData("{U}{U}{1}", "two target enchantments", "Shrine|Temple", "Shrine theirs, Temple mine, Mine mine", "Shrine|Temple")]
    [InlineData("{U}{U}{4}", "two target creatures|two target artifacts|two target enchantments", "Mine|Foe;Rock|Relic;Shrine|Temple", "Mine theirs, Foe mine, Rock theirs, Relic mine, Shrine theirs, Temple mine", "Foe|Mine|Other")]
    [InlineData("{U}{U}{2}", "two target creatures", "Mine|Other", "Mine mine, Other mine", "Foe|Mine|Other")]
    public void Shifting_Grift_exchanges_two_of_a_kind_for_good(string mana, string modes, string aims, string after, string among)
    {
        var game = Played("Shifting Grift", mana, modes, aims, "Mine 2/2, Other 2/2, Rock is Artifact, Shrine is Enchantment, their Foe 3/3, their Relic is Artifact, their Temple is Enchantment", after);
        Assert.Equal(among, Said(game).Seen[0]);
        Next(game, P1); Next(game, P0);
        Shows(game, after);
    }

    [Fact]
    public void Shifting_Grift_exchanges_nothing_with_one_of_them_gone()
    {
        var game = Open("two target creatures", "Mine|Foe");
        Lay(game, "Mine 2/2, their Foe 3/3");
        Buy(game, "Shifting Grift", "{U}{U}{2}", settle: false);
        Dies(game, Id(game, "Foe"));
        Shows(game, "Mine mine, Foe grave");
    }

    [Fact]
    public void Trash_the_Town_grows_a_creature_that_draws_for_combat_damage()
    {
        var game = Played("Trash the Town", "{G}{2}{1}{1}", "two +1/+1 counters|gains trample|draw two cards", "Mine;Mine;Mine", "Mine 2/2, Other 2/2, their Foe 1/1", "Mine 4/4, Mine x2, Mine +Trample, Other -Trample");
        var mine = Id(game, "Mine");
        Hit(game, mine, P1, 1, combat: false);
        Shows(game, "hand 0");
        Fight(game, [mine, Id(game, "Other")], (Id(game, "Foe"), mine));
        Shows(game, "hand 2, their life 14, Foe grave");
        Next(game, P1);
        Hit(game, mine, P1, 1);
        Shows(game, "hand 2, Mine 4/4, Mine -Trample");
    }

    [Theory]
    [InlineData("{W}{1}", "destroy target artifact", "Relic", "Relic grave, Temple field, Foe x0", "Relic|Rock")]
    [InlineData("{W}{1}", "destroy target enchantment", "Temple", "Temple grave, Relic field, Foe x0", "Temple")]
    [InlineData("{W}{1}", "each creature target player controls", "P1", "Foe x1, Other x1, Mine x0, Relic field", "P0|P1")]
    [InlineData("{W}{3}", "destroy target artifact|destroy target enchantment|each creature target player controls", "Relic;Temple;P0", "Relic grave, Temple grave, Foe x0, Mine x1", "Relic|Rock")]
    public void Requisition_Raid_breaks_and_strengthens(string mana, string modes, string aims, string after, string among) =>
        Played("Requisition Raid", mana, modes, aims, "Mine 2/2, Rock is Artifact, their Foe 2/2, their Other 2/2, their Relic is Artifact, their Temple is Enchantment", $"{after}, aimed {among}");

    [Fact]
    public void Jailbreak_Scheme_makes_a_creature_unblockable_for_the_turn()
    {
        var game = Played("Jailbreak Scheme", "{U}{3}", "can't be blocked", "Mine", "Mine 2/2, Other 2/2, their Foe 2/2", "Mine 3/3, Mine x1, Other x0");
        Assert.Equal(("", "Foe"), (Blockers(game, Id(game, "Mine"), "Foe"), Blockers(game, Id(game, "Other"), "Foe")));
        Next(game, P1); Next(game, P0);
        Assert.Equal("Foe", Blockers(game, Id(game, "Mine"), "Foe"));
    }

    [Theory]
    [InlineData("Foe", "top")]
    [InlineData("Relic", "bottom")]
    public void Jailbreak_Scheme_has_the_owner_put_it_on_top_or_bottom(string aim, string where)
    {
        var game = Open("choice of the top or bottom", aim, new Do(says: where == "top" ? "bottom" : "top", yes: where != "top"), new Do(says: where, yes: where == "top"));
        Lay(game, "their Foe 2/2, their Relic is Artifact, their Temple is Enchantment");
        Buy(game, "Jailbreak Scheme", "{U}{2}");
        Shows(game, $"{aim} {where}, aimed Foe|Relic");
    }

    [Theory]
    [InlineData("{1}{B}{B}{1}", "sacrifices half", 1, 3, 17)]
    [InlineData("{1}{B}{B}{2}", "discards half", 3, 1, 17)]
    [InlineData("{1}{B}{B}{2}", "loses half", 3, 3, 8)]
    [InlineData("{1}{B}{B}{5}", "sacrifices half|discards half|loses half", 1, 1, 8)]
    public void Rush_of_Dread_halves_rounded_up(string mana, string modes, int creatures, int hand, int life)
    {
        var game = Open(modes);
        Lay(game, "3 their Foe 2/2, their Relic is Artifact, 3 their hand Shock, 3 Mine 2/2");
        game.Emit(new LifeChanged(P1, -3, "test"));
        Buy(game, "Rush of Dread", mana);
        Assert.Equal((creatures, hand, life), (On(game, "Foe", P1), Hand(game, P1), Life(game, P1)));
        Shows(game, "Relic field, life 20");
        Assert.Equal((3, "P1"), (On(game, "Mine"), Said(game).Seen[0]));
    }

    [Theory]
    [InlineData("{W}{1}", "lose all abilities", "", "Foe -Flying, Mine -Flying, Foe field")]
    [InlineData("{W}{1}", "choose a creature you control", "Mine", "Mine +Indestructible, Other -Indestructible, Foe +Flying, Foe field")]
    [InlineData("{W}{3}{W}{W}", "destroy all creatures", "", "Mine grave, Other grave, Foe grave, Rock field")]
    [InlineData("{W}{1}{1}{3}{W}{W}", "lose all abilities|choose a creature you control|destroy all creatures", "Mine", "Mine field, Mine -Flying, Mine +Indestructible, Other grave, Foe grave, Rock field")]
    public void Final_Showdown_strips_saves_and_sweeps(string mana, string modes, string aims, string after)
    {
        var game = Played("Final Showdown", mana, modes, aims, "Mine 2/2, worn Flight, Other 2/2, their Foe 2/2, worn Flight, Rock is Artifact", after);
        if (after.Contains("Mine field"))
            return;
        Next(game, P1);
        if (modes.StartsWith("lose"))
            Shows(game, "Foe +Flying, Mine +Flying");
        if (modes.StartsWith("choose"))
            Shows(game, "Mine -Indestructible");
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 18)]
    public void Phantom_Interference_counters_unless_two_are_paid_and_makes_a_spirit(bool pays, int life)
    {
        var game = Open("spirit|counter target spell", "Shock", them: new Do("P0", yes: pays));
        Lay(game, "their casts Shock");
        Pool(game, "{W}{1}", P1);
        Buy(game, "Phantom Interference", "{U}{3}{1}");
        Shows(game, $"life {life}");
        Assert.Equal((pays ? 0 : 2, "2/2 White Creature Spirit", true), (game.State.Player(P1).Pool.Total, Token(game), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Theory]
    [InlineData("{W}{1}", "untap all", "P1", "Foe untapped, Other untapped, Mine tapped, Relic tapped")]
    [InlineData("{W}{2}", "untap all|double strike", "P0;Mine", "Mine untapped, Foe tapped, Mine +DoubleStrike, Foe -DoubleStrike")]
    public void Rustler_Rampage_untaps_a_players_creatures_and_gives_double_strike(string mana, string modes, string aims, string after)
    {
        var game = Played("Rustler Rampage", mana, modes, aims, "tapped Mine 2/2, their tapped Foe 2/2, their tapped Other 2/2, their tapped Relic is Artifact", after);
        Next(game, P1);
        Shows(game, "Mine -DoubleStrike");
    }

    [Theory]
    [InlineData("mardu", 24, 18)]
    [InlineData("jeskai", 22, 19)]
    public void Windcrag_Siege_as_mardu_doubles_what_attacking_triggers(string says, int life, int theirs)
    {
        var game = Open(me: new Do(says: says));
        Lay(game, "Herald of Faith, Hissing Miasma, their Foe 0/1");
        Buy(game, "Windcrag Siege", "{1}{R}{W}");
        Cast(game, "Elvish Visionary");
        Shows(game, "hand 1");
        Combat(game, Step.BeginCombat, [Id(game, "Herald of Faith")]); Combat(game, Step.DeclareAttackers, [Id(game, "Herald of Faith")]);
        Shows(game, $"life {life}, their life 20");
        Next(game, P1);
        Combat(game, Step.BeginCombat, [Id(game, "Foe")]); Combat(game, Step.DeclareAttackers, [Id(game, "Foe")]);
        Shows(game, $"life {life}, their life {theirs}");
    }

    [Fact]
    public void Windcrag_Siege_as_mardu_leaves_the_others_triggers_alone()
    {
        var game = Open(me: new Do(says: "mardu"));
        Lay(game, "their Herald of Faith");
        Cast(game, "Windcrag Siege");
        Next(game, P1);
        Combat(game, Step.BeginCombat, [Id(game, "Herald of Faith")]); Combat(game, Step.DeclareAttackers, [Id(game, "Herald of Faith")]);
        Shows(game, "their life 22");
    }

    [Theory]
    [InlineData("jeskai", 1)]
    [InlineData("mardu", 0)]
    public void Windcrag_Siege_as_jeskai_makes_a_goblin_each_upkeep(string says, int goblins)
    {
        var game = Open(me: new Do(says: says));
        Cast(game, "Windcrag Siege");
        Next(game, P1, Step.Upkeep);
        Shows(game, "tokens 0");
        Next(game, P0, Step.Upkeep);
        Shows(game, $"tokens {goblins}");
        if (goblins == 0)
            return;
        var goblin = Tokens(game)[0].Id;
        Assert.Equal(("1/1 Red Creature Goblin", true, true), (Looks(game, goblin), Has(game, goblin, "Lifelink"), Has(game, goblin, "Haste")));
        Next(game, P1);
        Assert.Equal((false, false), (Has(game, goblin, "Lifelink"), Has(game, goblin, "Haste")));
    }

    [Theory]
    [InlineData("{4}{G}", "untap all", "Swamp untapped, Island untapped, Plains tapped, Rock tapped", "Colorless Land Swamp")]
    [InlineData("{4}{G}", "become 2/2", "Swamp tapped, Plains tapped, Swamp 2/2", "2/2 Colorless Creature Land Swamp")]
    [InlineData("{4}{G}{2}{G}", "entwine", "Swamp untapped, Island untapped, Plains tapped, Swamp 2/2", "2/2 Colorless Creature Land Swamp")]
    public void Rude_Awakening_untaps_or_wakes_my_lands(string mana, string modes, string after, string looks)
    {
        var game = Played("Rude Awakening", mana, modes, "", "tapped Swamp, tapped Island, tapped Rock is Artifact, their tapped Plains", after);
        Lay(game, "Mountain");
        Assert.Equal((looks, "Colorless Land Plains", "Colorless Land Mountain"), (Looks(game, Id(game, "Swamp")), Looks(game, Id(game, "Plains")), Looks(game, Id(game, "Mountain"))));
        Next(game, P1);
        Assert.Equal("Colorless Land Swamp", Looks(game, Id(game, "Swamp")));
    }

    [Theory]
    [InlineData("becomes snow", "Rock", true, "Foe|Rock")]
    [InlineData("isn't snow", "Boreal Druid", false, "Boreal Druid")]
    public void Thermal_Flux_adds_or_takes_snow_and_draws_later(string modes, string aims, bool snow, string among)
    {
        var game = Played("Thermal Flux", "{U}", modes, aims, "Rock is Artifact, Boreal Druid, their Foe 2/2", $"hand 0, aimed {among}");
        bool Snow() => Now(game, Id(game, aims)).Supertypes?.Contains("Snow") == true;
        Assert.Equal(snow, Snow());
        Next(game, P1, Step.Upkeep);
        Shows(game, "hand 1");
        Assert.Equal(!snow, Snow());
        Next(game, P0, Step.Upkeep);
        Shows(game, "hand 1");
    }

    [Theory]
    [InlineData("becomes prepared", "Studious First-Year", false, true)]
    [InlineData("becomes unprepared", "Studious First-Year", true, false)]
    [InlineData("Choose no mode", "", true, true)]
    [InlineData("becomes prepared", "Bear", false, false)]
    public void Biblioplex_Tomekeeper_prepares_or_unprepares(string modes, string aims, bool before, bool after)
    {
        var game = Open(modes, aims);
        Lay(game, "Studious First-Year // Rampant Growth, Bear 2/2, their Foe 2/2");
        var student = Id(game, "Studious First-Year");
        game.Emit(new ChoiceRecorded(student, Game.PreparedChoice, before ? "true" : "false"));
        var it = Buy(game, "Biblioplex Tomekeeper", "{4}");
        Assert.Equal("3/4 Colorless Artifact Creature Construct", Looks(game, it));
        Pool(game, "{1}{G}");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(after, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == student));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == Id(game, "Bear"));
        Assert.False(Game.IsPrepared(game.State.Object(Id(game, "Bear"))));
    }

    [Theory]
    [InlineData("can't gain life|3 damage", "their life 17, Mine 2/2", 17)]
    [InlineData("can't gain life|get +1/+1", "their life 20, Mine 3/3, Mine +Reach, Foe 2/2", 20)]
    [InlineData("3 damage|land card", "their life 17, Forest field, Mine 2/2", 20)]
    public void Atarkas_Command_does_two_of_four(string modes, string after, int theirs)
    {
        var game = Open(modes);
        var forest = Lay(game, "hand Forest, hand Opt, Mine 2/2, their Foe 2/2")[0];
        Buy(game, "Atarka's Command", "{R}{G}");
        Shows(game, after);
        Assert.Equal(modes.Contains("land") ? Zone.Battlefield : Zone.Hand, In(game, forest));
        Cast(game, "Revitalize", P1); Cast(game, "Revitalize");
        Shows(game, $"their life {theirs}, life 23");
        if (modes.Contains("land"))
            return;
        Next(game, P1);
        Cast(game, "Revitalize", P1);
        Shows(game, $"their life {theirs + 3}, Mine 2/2, Mine -Reach");
    }

    [Fact]
    public void Spectral_Shift_makes_a_swampwalker_walk_islands()
    {
        var game = Open("basic land type", "Bog Wraith", says: "Island");
        Lay(game, "Bog Wraith, their Swamp, their Foe 2/2");
        Assert.Equal("", Blockers(game, Id(game, "Bog Wraith"), "Foe"));
        Buy(game, "Spectral Shift", "{1}{U}");
        Next(game, P1); Next(game, P0);
        Assert.Equal("Foe", Blockers(game, Id(game, "Bog Wraith"), "Foe"));
        Next(game, P1); Next(game, P0);
        Lay(game, "their Island");
        Assert.Equal("", Blockers(game, Id(game, "Bog Wraith"), "Foe"));
    }

    [Theory]
    [InlineData("{1}{U}", "color word", "Auriok Champion", false)]
    [InlineData("{1}{U}{2}", "entwine", "Bog Wraith;Auriok Champion", true)]
    public void Spectral_Shift_changes_what_a_creature_is_protected_from(string mana, string modes, string aims, bool both)
    {
        var game = Open(modes, aims, them: new Do("Auriok Champion"), says: (both ? "Island;" : "") + "Black;Green");
        Lay(game, "Auriok Champion, Bog Wraith, their Swamp, their Foe 2/2");
        Buy(game, "Spectral Shift", mana);
        Next(game, P1); Next(game, P0);
        Assert.Equal(both ? "Foe" : "", Blockers(game, Id(game, "Bog Wraith"), "Foe"));
        Assert.Equal("", Blockers(game, Id(game, "Auriok Champion"), "Foe"));
        Cast(game, "Murder", P1);
        Shows(game, "Auriok Champion grave, Bog Wraith field");
    }

    [Fact]
    public void Spectral_Shift_changes_what_a_spell_destroys()
    {
        var game = Open("basic land type", "Flashfires", says: "Island");
        Lay(game, "Plains, Island, their Foe 2/2");
        Next(game, P1);
        Lay(game, "their casts Flashfires");
        Buy(game, "Spectral Shift", "{1}{U}");
        Shows(game, "Plains field, Island grave");
    }

    [Theory]
    [InlineData("search your library", "Deep", "Deep hand, Opt outside, hand 1")]
    [InlineData("outside the game", "Opt", "Deep library, Opt hand, hand 1")]
    public void Masterminds_Acquisition_finds_a_card_in_the_library_or_outside_the_game(string modes, string aims, string after) =>
        Played("Mastermind's Acquisition", "{2}{B}{B}", modes, aims, "top Deep 2/2, outside Opt, outside Shock", after);

    [Theory]
    [InlineData("additional +1/+1", "Big", "Big field, Big 5/5, Big x1, One grave", "Big|One|Two")]
    [InlineData("power 2 or less", "One|Two", "One field, One x0, Two field, Big grave", "One|Two")]
    [InlineData("power 2 or less", "Two", "One grave, Two field", "One|Two")]
    public void Graceful_Restoration_returns_one_grown_or_two_small(string modes, string aims, string after, string among) =>
        Played("Graceful Restoration", "{3}{W}{B}", modes, aims, "grave One 1/1, grave Two 2/2, grave Big 4/4, grave Rock is Artifact, their grave Theirs 1/1", $"{after}, aimed {among}");

    [Theory]
    [InlineData("ninja or rogue", "Ninja", "Ninja hand, Bear grave", "Ninja|Rogue")]
    [InlineData("ninja or rogue", "-", "Ninja grave, Rogue grave", "Ninja|Rogue")]
    [InlineData("on top of your library", "Bear", "Bear top, Ninja grave, hand 0", "Bear|Ninja|Rogue")]
    public void Kami_of_Restless_Shadows_brings_a_ninja_back_or_a_creature_on_top(string modes, string aims, string after, string among)
    {
        var game = Played("Kami of Restless Shadows", "{4}{B}", modes, aims, "grave Ninja 1/1 Human-Ninja, grave Rogue 2/2 Rogue, grave Bear 2/2, grave Shock, their grave Theirs 1/1 Ninja", $"{after}, aimed {among}");
        Assert.Equal("3/3 Black Creature Spirit", Looks(game, Id(game, "Kami of Restless Shadows")));
    }

    [Theory]
    [InlineData("return target creature card", "Bear", "Bear hand, hand 1", "Bear|Ghoul|Zombie")]
    [InlineData("two target zombie", "Zombie|Ghoul", "Zombie hand, Ghoul hand, Bear grave", "Ghoul|Zombie")]
    public void Ghoulcallers_Chant_returns_a_creature_or_two_zombies(string modes, string aims, string after, string among) =>
        Played("Ghoulcaller's Chant", "{B}", modes, aims, "grave Zombie 1/1 Zombie, grave Ghoul 2/2 Zombie, grave Bear 2/2, their grave Theirs 1/1 Zombie", $"{after}, aimed {among}");

    [Fact]
    public void Ghoulcallers_Chant_with_one_zombie_has_one_mode()
    {
        var game = Played("Ghoulcaller's Chant", "{B}", "", "Zombie", "grave Zombie 1/1 Zombie, grave Bear 2/2", "Zombie hand, Bear grave, aimed Bear|Zombie");
        Assert.Empty(Said(game).Offered);
        Assert.False(Castable("Ghoulcaller's Chant", "{B}", "grave Rock is Artifact, their grave Theirs 1/1"));
    }

    [Theory]
    [InlineData("get -1/-1", "P1", "Foe grave, Big 2/2, Mine 1/1, One grave")]
    [InlineData("up to two target", "One|Two", "One hand, Two hand, Three grave, Foe field")]
    public void Wail_of_War_shrinks_an_opponents_creatures_or_returns_two(string modes, string aims, string after)
    {
        var game = Played("Wail of War", "{2}{B}", modes, aims, "Mine 1/1, their Foe 1/1, their Big 3/3, grave One 1/1, grave Two 2/2, grave Three 3/3, grave Shock", after);
        Assert.Equal(aims == "P1" ? "P1" : "One|Three|Two", Said(game).Seen[0]);
        Next(game, P1);
        Shows(game, "Big 3/3");
    }

    [Theory]
    [InlineData("{5}{G}{G}", "search your library", "Deep|Under", "Deep hand, Under hand, Held hand")]
    [InlineData("{5}{G}{G}", "from your hand onto", "Held|Other", "Held field, Other field, Shock hand, Deep library")]
    [InlineData("{5}{G}{G}{2}", "entwine", "Deep|Under;Deep|Under", "Deep field, Under field, Held hand, Other hand")]
    public void Tooth_and_Nail_finds_two_creatures_and_puts_two_down(string mana, string modes, string aims, string after) =>
        Played("Tooth and Nail", mana, modes, aims, "top Deep 5/5, top Under 6/6, hand Held 2/2, hand Other 3/3, hand Shock", after);

    [Fact]
    public void Bow_of_Nylea_gives_attackers_deathtouch()
    {
        var game = Open();
        Lay(game, "Mine 1/1, Home 1/1, their Foe 5/5");
        Buy(game, "Bow of Nylea", "{1}{G}{G}");
        Shows(game, "Mine -Deathtouch");
        Combat(game, Step.BeginCombat, [Id(game, "Mine")]); Combat(game, Step.DeclareAttackers, [Id(game, "Mine")]);
        Shows(game, "Mine +Deathtouch, Home -Deathtouch, Foe -Deathtouch");
    }

    [Theory]
    [InlineData("+1/+1 counter", "Mine", "Mine x1", "Bird|Mine")]
    [InlineData("2 damage", "Bird", "Bird grave, Mine field", "Bird")]
    [InlineData("gain 3 life", "", "life 23", "")]
    [InlineData("up to four", "One|Two|Three|Shock", "One library, Two library, Three library, Shock library, Five grave, library 44", "Five|One|Shock|Three|Two")]
    public void Bow_of_Nylea_does_one_of_four(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        var bow = Put(game, "Bow of Nylea");
        Lay(game, "Mine 2/2, their Bird 1/1 Bird, worn Flight, grave One 1/1, grave Two 1/1, grave Three 1/1, grave Shock, grave Five 1/1, their grave Theirs 1/1");
        Pay(game, bow, "{1}{G}{T}");
        Shows(game, $"{after}, aimed {among}");
        if (modes == "up to four")
            Assert.Equal("One Shock Three Two", string.Join(" ", game.P0().Library.TakeLast(4).Select(x => game.State.Object(x).Card.Name).Order()));
    }

    [Theory]
    [InlineData(false, "creates a 6/5", "P0", "Rock field, tokens 1, Big untapped")]
    [InlineData(false, "nonland permanents", "Rock|Relic", "Rock hand, Relic hand, tokens 0, their hand 1, hand 1, Big untapped")]
    [InlineData(false, "nonland permanents", "Relic", "Rock field, Relic hand, tokens 0")]
    [InlineData(true, "creates a 6/5|nonland permanents", "Big;P0;Rock|Relic", "Rock hand, Relic hand, tokens 1, Big tapped")]
    public void Atlantis_Attacks_does_both_with_teamwork(bool team, string modes, string aims, string after)
    {
        var game = Open(modes, aims, new Do(no: team ? null : "teamwork"));
        Lay(game, "Big 4/4, Rock is Artifact, their Relic is Artifact, their Plains");
        Buy(game, "Atlantis Attacks", "{5}{U}{U}");
        Shows(game, after);
        Assert.All(Tokens(game), x => Assert.Equal(("6/5 Blue Creature Leviathan", true), (Looks(game, x.Id), Has(game, x.Id, "Hexproof"))));
    }

    [Theory]
    [InlineData("exile target", "Foe", "Foe exile", "Foe|Jace Beleren|Mine")]
    [InlineData("return one or two", "Bear|Garruk, Caller of Beasts", "Bear hand, Garruk, Caller of Beasts hand, Rock grave", "Bear|Garruk, Caller of Beasts")]
    [InlineData("return one or two", "Bear", "Bear hand, Rock grave", "Bear|Garruk, Caller of Beasts")]
    [InlineData("two +1/+1", "Mine", "Mine x2, Mine +Lifelink", "Mine")]
    public void Archenemys_Charm_exiles_returns_or_grows(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 2/2, their Foe 2/2, their Jace Beleren, grave Bear 2/2, grave Rock is Artifact, their grave Theirs 1/1");
        Put(game, "Garruk, Caller of Beasts", P0, Zone.Graveyard);
        Buy(game, "Archenemy's Charm", "{B}{B}{B}");
        foreach (var item in after.Replace("Garruk, ", "Garruk~ ").Split(", ").Select(x => x.Replace("Garruk~ ", "Garruk, ")))
            Assert.Equal(item, AsItIs(game, item));
        Assert.Equal(among, Said(game).Seen[0]);
        Next(game, P1);
        Shows(game, "Mine -Lifelink");
    }

    [Fact]
    public void Orcus_Prince_of_Undeath_shrinks_the_others_by_x()
    {
        var game = Played("Orcus, Prince of Undeath", "{2}{B}{R}{2}", "gets -x/-x", "", "Mine 3/3, their Foe 2/2, their Big 4/4", "Mine 1/1, Foe grave, Big 2/2, life 18, their life 20");
        var orcus = Id(game, "Orcus, Prince of Undeath");
        Assert.Equal(("5/3", true, true), (PT(game, orcus), Has(game, orcus, "Flying"), Has(game, orcus, "Trample")));
        Next(game, P1);
        Shows(game, "Mine 3/3, Big 4/4");
    }

    [Theory]
    [InlineData("{3}", "One|Two", "One field, Two field, One +Haste, Two +Haste, Three grave, Four grave", "One|Three|Two")]
    [InlineData("{3}", "Three", "One grave, Three field", "One|Three|Two")]
    [InlineData("{1}", "One", "One field, Two grave", "One")]
    public void Orcus_Prince_of_Undeath_returns_up_to_x_worth_x(string x, string aims, string after, string among)
    {
        var game = Played("Orcus, Prince of Undeath", "{2}{B}{R}" + x, "return up to x", aims, "grave One 1/1 Bear green {G}, grave Two 2/2, grave Three 3/3 Bear green {2}{G}, grave Four 4/4 Bear green {3}{G}, their grave Theirs 1/1 Bear green {G}", $"{after}, aimed {among}, life 20");
        Next(game, P1);
        Shows(game, aims == "Three" ? "Three -Haste" : "One -Haste");
    }

    [Fact]
    public void Hullbreaker_Horror_returns_their_spell_when_i_cast_mine()
    {
        var game = Open("target spell you don't control", "Divination");
        Lay(game, "Hullbreaker Horror");
        Next(game, P1);
        var spell = Lay(game, "their casts Divination")[0];
        Cast(game, "Holy Day");
        Assert.Equal((Zone.Hand, 1), (In(game, spell), Hand(game, P1)));
        Assert.Equal("Divination", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("nonland permanent", "Rock", "Rock hand, Foe field")]
    [InlineData("Choose no mode", "", "Rock field, Foe field, Plains field")]
    public void Hullbreaker_Horror_cant_be_countered_and_returns_a_permanent(string modes, string aims, string after)
    {
        var game = Open(modes, aims, them: new Do("Hullbreaker Horror"));
        Lay(game, "their Rock is Artifact, their Foe 2/2, their Plains");
        Next(game, P1);
        var horror = Buy(game, "Hullbreaker Horror", "{5}{U}{U}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal("7/8 Blue Creature Horror Kraken", Looks(game, horror));
        Cast(game, "Holy Day", P1);
        Shows(game, "Rock field");
        Cast(game, "Holy Day");
        Shows(game, after);
        if (aims != "")
            Assert.Equal("Foe|Hullbreaker Horror|Rock", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("to your hand|on the bottom|exile target player's graveyard", "Lovestruck Beast;Brazen Borrower;P1", "hand", "bottom", "exile")]
    [InlineData("to your hand", "Lovestruck Beast", "hand", "exile", "grave")]
    [InlineData("on the bottom", "Brazen Borrower", "exile", "bottom", "grave")]
    [InlineData("exile target player's graveyard", "P0", "exile", "exile", "grave")]
    public void Sentinel_of_Lost_Lore_takes_adventurers_out_of_exile(string modes, string aims, string mine, string theirs, string grave)
    {
        var game = Played("Sentinel of Lost Lore", "{1}{G}{G}", modes, aims, "exiled Lovestruck Beast // Heart's Desire, exiled Opt, their exiled Brazen Borrower // Petty Theft, their exiled Shock, their grave Theirs 1/1, grave Mine 1/1",
            $"Lovestruck Beast {mine}, Brazen Borrower {theirs}, Theirs {grave}, Mine {(aims == "P0" ? "exile" : "grave")}, Opt exile, Shock exile");
        Assert.Equal(aims == "P0" ? "P0|P1" : aims.Split(';')[0], Said(game).Seen[0]);
        Assert.Equal("3/4 Green Creature Elf Knight", Looks(game, Id(game, "Sentinel of Lost Lore")));
    }

    [Theory]
    [InlineData("gets +1/+2", "Mine", "Mine 3/4")]
    [InlineData("owner's hand", "Mine", "Mine hand")]
    public void Alley_Evasion_lifts_or_saves_my_creature(string modes, string aims, string after) =>
        Played("Alley Evasion", "{W}", modes, aims, "Mine 2/2, their Foe 2/2", $"{after}, aimed Mine, Foe field");

    [Fact]
    public void Alley_Evasion_returns_a_creature_to_its_owner()
    {
        var game = Open("owner's hand", "Lent");
        var lent = Lay(game, "their Lent 2/2")[0];
        game.Emit(new ControlChanged(lent, P0));
        Buy(game, "Alley Evasion", "{W}");
        Shows(game, "Lent hand, their hand 1, hand 0");
    }

    [Fact]
    public void Satsuki_the_Living_Lore_moves_my_sagas_on()
    {
        var game = Open();
        Lay(game, "History of Benalia");
        Next(game, P1);
        Lay(game, "their History of Benalia");
        Next(game, P0);
        Shows(game, "tokens 1, their tokens 1");
        var satsuki = Buy(game, "Satsuki, the Living Lore", "{G}{W}");
        Assert.Empty(Abilities(game, satsuki));
        game.Emit(new SummoningSicknessCleared(P0));
        OnlyAsASorcery(game, satsuki, "{T}");
        Pay(game, satsuki, "{T}");
        Shows(game, "tokens 2, their tokens 1");
        Assert.Equal([2, 1], game.State.Battlefield.Where(x => x.Card.Name == "History of Benalia").Select(x => x.CountersOf("lore")));
    }

    [Theory]
    [InlineData("owner's hand", "History of Benalia", "History of Benalia hand", "Boon|History of Benalia")]
    [InlineData("owner's hand", "Boon", "Boon hand, History of Benalia field", "Boon|History of Benalia")]
    [InlineData("from your graveyard", "The Binding of the Titans", "The Binding of the Titans hand, Boon field", "The Binding of the Titans")]
    [InlineData("Choose no mode", "", "Boon field, The Binding of the Titans grave", "")]
    public void Satsuki_the_Living_Lore_dies_for_a_saga(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        var satsuki = Put(game, "Satsuki, the Living Lore");
        Lay(game, "History of Benalia, Boon is Enchantment-Creature, Shrine is Enchantment, Mine 2/2, their Theirs is Enchantment-Creature, grave The Binding of the Titans, grave Shock");
        Dies(game, satsuki);
        Shows(game, $"{after}, aimed {among}");
    }

    [Theory]
    [InlineData("destroy target artifact", "Relic", "Relic grave, Foe field", "Relic")]
    [InlineData("bottom of its owner's library", "Foe", "Foe bottom, their library 41, Relic field", "Foe|Mine")]
    [InlineData("counter target instant", "Shock", "life 20, Relic field, Foe field", "Shock")]
    public void Bant_Charm_destroys_buries_or_counters(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims, them: new Do("P0"));
        Lay(game, "Mine 2/2, their Relic is Artifact, their Foe 2/2, their casts Shock");
        Buy(game, "Bant Charm", "{G}{W}{U}");
        Shows(game, $"{after}, aimed {among}");
    }

    [Theory]
    [InlineData("discards two", "", "their hand 1, their life 18, life 20, Theirs grave")]
    [InlineData("non-dragon", "Theirs", "Theirs field, Theirs mine, their hand 3, life 18, their life 20")]
    [InlineData("non-dragon", "Own", "Own field, Own mine, life 18")]
    public void Junji_the_Midnight_Sky_dies_for_cards_or_a_creature(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "3 their hand Shock, their grave Theirs 2/2, grave Own 3/3, their grave Drake 4/4 Dragon, grave Opt");
        var junji = Buy(game, "Junji, the Midnight Sky", "{3}{B}{B}");
        Assert.Equal(("5/5 Black Creature Dragon Spirit", true, true), (Looks(game, junji), Has(game, junji, "Flying"), Has(game, junji, "Menace")));
        Dies(game, junji);
        Shows(game, after);
        if (aims != "")
            Assert.Equal("Own|Theirs", Said(game).Seen[0]);
    }

    [Theory]
    [InlineData("target human", "Human", "Human hand, Bear grave", "Human")]
    [InlineData("target non-human", "Bear", "Human grave, Bear hand", "Bear")]
    [InlineData("target human|target non-human", "Human;Bear", "Human hand, Bear hand", "Human")]
    public void Survivors_Bond_returns_a_human_another_or_both(string modes, string aims, string after, string among) =>
        Played("Survivors' Bond", "{1}{G}", modes, aims, "grave Human 1/1 Human-Wizard, grave Bear 2/2, grave Shock, their grave Theirs 2/2", $"{after}, aimed {among}");

    [Theory]
    [InlineData("destroy|destroy|return|return", "Foe;Relic;One;Rock", "Foe grave, Relic grave, One field, Rock field, Forest grave, Shock grave")]
    [InlineData("return|return|return|destroy", "Foe;One;Rock;Two", "Foe grave, Relic field, One field, Rock field, Two field")]
    [InlineData("return", "Two", "Two field, One grave, Foe field")]
    public void Moment_of_Reckoning_destroys_and_returns_up_to_four(string modes, string aims, string after) =>
        Played("Moment of Reckoning", "{3}{W}{W}{B}{B}", modes, aims, "their Foe 2/2, their Relic is Artifact, grave One 1/1, grave Two 2/2, grave Rock is Artifact, grave Forest, grave Shock, their grave Theirs 1/1", after);

    [Theory]
    [InlineData("bird creature", "", "tokens 1, hand 0")]
    [InlineData("another target", "Rock", "Rock hand, tokens 0")]
    [InlineData("draw a card", "", "hand 1, tokens 0")]
    public void Aether_Channeler_makes_a_bird_returns_or_draws(string modes, string aims, string after)
    {
        var game = Played("Aether Channeler", "{2}{U}", modes, aims, "Mine 2/2, their Rock is Artifact, their Plains", after);
        Assert.Equal("2/1 Blue Creature Human Wizard", Looks(game, Id(game, "Aether Channeler")));
        if (aims != "")
            Assert.Equal("Mine|Rock", Said(game).Seen[0]);
        Assert.All(Tokens(game), x => Assert.Equal(("1/1 White Creature Bird", true), (Looks(game, x.Id), Has(game, x.Id, "Flying"))));
    }

    [Theory]
    [InlineData("all creature tokens", "tokens 0, their tokens 0, Mine field, Foe field, Rock field, hand 0, their hand 0")]
    [InlineData("all nontoken", "tokens 2, their tokens 2, Mine hand, Foe hand, Rock field, hand 1, their hand 1")]
    public void Perplexing_Test_returns_tokens_or_the_others(string modes, string after)
    {
        var game = Open(modes);
        Cast(game, "Raise the Alarm"); Cast(game, "Raise the Alarm", P1);
        Lay(game, "Mine 2/2, Rock is Artifact, their Foe 2/2");
        Buy(game, "Perplexing Test", "{3}{U}{U}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("gain 1 life", "", "life 21, One grave", "")]
    [InlineData("mana value 1", "One", "life 20, One field, Two grave", "One|Uno")]
    public void Abiding_Grace_gains_or_returns_each_of_my_end_steps(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        Lay(game, "grave One 1/1 Bear green {G}, grave Uno 2/1 Bear green {G}, grave Two 2/2, grave Rock is Artifact {1}, their grave Theirs 1/1 Bear green {G}");
        Buy(game, "Abiding Grace", "{2}{W}");
        Begin(game, Step.End);
        Shows(game, $"{after}, aimed {among}");
        Next(game, P1, Step.End);
        Shows(game, after);
    }

    [Theory]
    [InlineData("multicolored", "Gold", "Gold field, Gold tapped, Dear grave", "Gold")]
    [InlineData("counter target instant or sorcery", "Shock", "life 20, Gold grave", "Shock")]
    [InlineData("destroy target creature or planeswalker", "Foe", "Foe grave, Big field", "Foe|Jace Beleren|Mine")]
    public void Obscura_Charm_returns_counters_or_destroys(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims, them: new Do("P0"));
        Lay(game, "Mine 2/2, their Foe 3/3 Bear green {2}{G}, their Big 4/4 Bear green {3}{G}, their Jace Beleren, grave Gold 2/2 Bear gold, grave Dear 5/5 Bear green {2}{G}{W}, grave Plain 2/2, their grave Theirs 2/2 Bear gold, their casts Shock");
        Buy(game, "Obscura Charm", "{W}{U}{B}");
        Shows(game, $"{after}, aimed {among}");
    }

    [Theory]
    [InlineData("puff piece", "Mine|Foe", "Mine x1, Foe x1, Other x0")]
    [InlineData("puff piece", "-", "Mine x0, Foe x0")]
    [InlineData("investigative", "Two", "Two hand, Three grave, Mine x0")]
    public void Daily_Bugle_Reporters_puff_or_investigate(string modes, string aims, string after)
    {
        var game = Played("Daily Bugle Reporters", "{3}{W}", modes, aims, "Mine 2/2, Other 1/1, their Foe 2/2, grave One 1/1 Bear green {G}, grave Two 2/2, grave Three 3/3 Bear green {2}{G}, grave Rock is Artifact, their grave Theirs 1/1", after);
        Assert.Equal(("2/3 White Creature Citizen Human", modes[0] == 'p' ? "Daily Bugle Reporters|Foe|Mine|Other" : "One|Two"), (Looks(game, Id(game, "Daily Bugle Reporters")), Said(game).Seen[0]));
    }

    [Theory]
    [InlineData("repair", "Four", "Four hand, Three grave", "Four|Turn")]
    [InlineData("impound", "Relic", "Relic exile, Four grave", "Relic|Temple")]
    public void Damage_Control_Crew_repairs_or_impounds(string modes, string aims, string after, string among)
    {
        var game = Played("Damage Control Crew", "{3}{G}", modes, aims, "their Relic is Artifact, their Temple is Enchantment, their Foe 2/2, grave Three 3/3 Bear green {2}{G}, grave Four 4/4 Bear green {3}{G}, grave Turn is Sorcery {5}, their grave Theirs 5/5 Bear green {4}{G}", $"{after}, aimed {among}");
        Assert.Equal("3/3 Green Creature Citizen Human", Looks(game, Id(game, "Damage Control Crew")));
    }

    [Theory]
    [InlineData("exile target", "Mine", "Mine field, Mine x0, Mine untapped, Three grave", "Lent|Mine|Rock")]
    [InlineData("exile target", "Lent", "Lent field, Lent theirs", "Lent|Mine|Rock")]
    [InlineData("from your graveyard", "Three", "Three field, Four grave, Mine x1", "Gem|Three")]
    [InlineData("exile target|from your graveyard", "Mine;Gem", "Mine x0, Gem field", "Lent|Mine|Rock")]
    public void Against_All_Odds_blinks_mine_and_returns_a_small_one(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims);
        Lay(game, "tapped grown Mine 2/2, Rock is Artifact, their Foe 2/2, their Lent 1/1, grave Three 3/3 Bear green {2}{G}, grave Four 4/4 Bear green {3}{G}, grave Gem is Artifact, grave Shock, their grave Theirs 1/1");
        game.Emit(new ControlChanged(Id(game, "Lent"), P0));
        Buy(game, "Against All Odds", "{3}{W}");
        Shows(game, $"{after}, aimed {among}");
    }

    [Fact]
    public void Azorius_Charm_puts_an_attacker_or_blocker_on_top()
    {
        var game = Open("attacking or blocking", "Foe");
        Lay(game, "Blocker 2/2, Idle 1/1, their Foe 3/3, their Home 1/1");
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [Id(game, "Foe")], (Id(game, "Blocker"), Id(game, "Foe")));
        Buy(game, "Azorius Charm", "{W}{U}");
        Shows(game, "Foe top, their library 41, aimed Blocker|Foe");
    }

    [Theory]
    [InlineData("gain lifelink", "Mine +Lifelink, Foe -Lifelink, hand 0")]
    [InlineData("draw a card", "Mine -Lifelink, hand 1")]
    public void Azorius_Charm_gives_lifelink_or_draws(string modes, string after)
    {
        var game = Played("Azorius Charm", "{W}{U}", modes, "", "Mine 2/2, their Foe 2/2", after);
        Next(game, P1);
        Shows(game, "Mine -Lifelink");
    }

    [Theory]
    [InlineData("return target aura", "Pacifism", "Pacifism hand, their hand 1, hand 0, Leaf -Trample", "Flight|Pacifism")]
    [InlineData("regenerate", "Leaf", "Leaf field, Leaf untapped", "Leaf|Theirs")]
    [InlineData("gains trample", "Leaf", "Leaf +Trample, Pacifism field", "Drake|Leaf|Theirs")]
    public void Seedling_Charm_returns_an_aura_regenerates_or_gives_trample(string modes, string aims, string after, string among)
    {
        var game = Open(modes, aims, them: new Do("Leaf"));
        Lay(game, "Leaf 2/2, their worn Pacifism, Drake 2/2 Drake blue, worn Flight, Forest, worn Wild Growth, their Theirs 1/1");
        Buy(game, "Seedling Charm", "{G}");
        Shows(game, $"{after}, aimed {among}");
        Cast(game, "Murder", P1);
        Shows(game, modes == "regenerate" ? "Leaf field, Leaf tapped" : "Leaf grave");
        if (modes != "regenerate")
            return;
        Cast(game, "Murder", P1);
        Shows(game, "Leaf grave");
    }

    [Theory]
    [InlineData("3 damage", "Foe", "Foe grave, Theirs grave")]
    [InlineData("card from a graveyard", "Theirs", "Theirs hand, their hand 1, hand 0")]
    [InlineData("card from a graveyard", "Opt", "Opt hand, their hand 0, hand 1")]
    [InlineData("tap all creatures", "P1", "Foe tapped, Other tapped, Relic untapped, Mine untapped")]
    [InlineData("tap all creatures", "P0", "Foe untapped, Mine tapped")]
    public void Naya_Charm_burns_returns_or_taps(string modes, string aims, string after) =>
        Played("Naya Charm", "{R}{G}{W}", modes, aims, "Mine 2/2, their Foe 3/3, their Other 1/1, their Relic is Artifact, their grave Theirs 1/1, grave Opt", after);

    [Theory]
    [InlineData("return target creature you control", "Mine", "Mine hand, Flight hand, Pacifism grave, Agility field, hand 2, life 20", "Mine|Other")]
    [InlineData("destroy target creature", "Foe", "Foe grave, life 15, their life 20", "Darksteel Myr|Foe|Mine|Other")]
    [InlineData("destroy target creature", "Darksteel Myr", "Darksteel Myr field, life 19", "Darksteel Myr|Foe|Mine|Other")]
    [InlineData("mana value 1 or less", "One", "One field, Two grave, life 20", "One")]
    public void Orzhov_Charm_saves_destroys_or_returns(string modes, string aims, string after, string among) =>
        Played("Orzhov Charm", "{W}{B}", modes, aims, "Mine 2/2, worn Flight, their worn Pacifism, Other 2/2, worn Agility, their Foe 2/5, their Darksteel Myr, grave One 1/1 Bear green {G}, grave Two 2/2, grave Rock is Artifact {1}, their grave Theirs 1/1 Bear green {G}", $"{after}, aimed {among}");

    [Fact]
    public void Masterful_Replication_makes_two_golems()
    {
        var game = Played("Masterful Replication", "{5}{U}", "golem", "", "Rock is Artifact", "tokens 2, Rock field");
        Assert.All(Tokens(game), x => Assert.Equal("3/3 Colorless Artifact Creature Golem", Looks(game, x.Id)));
    }

    [Fact]
    public void Masterful_Replication_makes_my_other_artifacts_copies_for_the_turn()
    {
        var game = Played("Masterful Replication", "{5}{U}", "becomes a copy", "Darksteel Myr", "Darksteel Myr, Rock is Artifact, Golem 3/3, Gem is Artifact-Creature, their Relic is Artifact", "aimed Darksteel Myr|Gem|Rock");
        string NameOf(string was) => game.State.Object(Id(game, was)).Card.Name;
        Assert.Equal(("Darksteel Myr", "Darksteel Myr", "Golem", "Relic"), (NameOf("Rock"), NameOf("Gem"), NameOf("Golem"), NameOf("Relic")));
        Shows(game, "Rock 0/1, Rock +Indestructible");
        Next(game, P1);
        Assert.Equal(("Rock", "Gem"), (NameOf("Rock"), NameOf("Gem")));
    }

    [Fact]
    public void Hearth_Charm_destroys_an_artifact_creature() =>
        Played("Hearth Charm", "{R}", "destroy", "Golem", "Mine 2/2, their Golem is Artifact-Creature, their Relic is Artifact", "Golem grave, Relic field, aimed Golem");

    [Fact]
    public void Hearth_Charm_lifts_whatever_attacks()
    {
        var game = Open("attacking creatures");
        Lay(game, "Mine 2/2, their Foe 2/2, their Home 2/2");
        Next(game, P1);
        Combat(game, Step.BeginCombat, [Id(game, "Foe")]); Combat(game, Step.DeclareAttackers, [Id(game, "Foe")]);
        Buy(game, "Hearth Charm", "{R}");
        Shows(game, "Foe 3/2, Mine 2/2, Home 2/2");
        Next(game, P0);
        Shows(game, "Foe 2/2");
    }

    [Fact]
    public void Hearth_Charm_lets_a_small_creature_by()
    {
        var game = Played("Hearth Charm", "{R}", "can't be blocked", "Two", "Two 2/2, Three 3/3, their Foe 2/2", "aimed Foe|Two");
        Assert.Equal(("", "Foe"), (Blockers(game, Id(game, "Two"), "Foe"), Blockers(game, Id(game, "Three"), "Foe")));
        Next(game, P1); Next(game, P0);
        Assert.Equal("Foe", Blockers(game, Id(game, "Two"), "Foe"));
    }

    [Theory]
    [InlineData("can't block", "One|Two", "Three")]
    [InlineData("can't block", "Two", "One Three")]
    [InlineData("can't block", "-", "One Two Three")]
    [InlineData("gets +3/+1", "Mine", "One Two Three")]
    public void You_Come_to_the_Gnoll_Camp_keeps_two_from_blocking_or_lifts_one(string modes, string aims, string blockers)
    {
        var game = Played("You Come to the Gnoll Camp", "{1}{R}", modes, aims, "Mine 2/2, their One 1/1, their Two 2/2, their Three 3/3", modes[0] == 'g' ? "Mine 5/3" : "Mine 2/2");
        Assert.Equal(blockers, Blockers(game, Id(game, "Mine"), "One", "Two", "Three"));
        Next(game, P1); Next(game, P0);
        Assert.Equal("One Two Three", Blockers(game, Id(game, "Mine"), "One", "Two", "Three"));
        Shows(game, "Mine 2/2");
    }

    [Fact]
    public void Temur_Charm_keeps_the_weak_from_blocking_also_those_that_come_later()
    {
        var game = Played("Temur Charm", "{G}{U}{R}", "can't block this turn", "", "Mine 2/2, their Three 3/3, their Four 4/4", "Mine 2/2");
        Lay(game, "their Late 1/1");
        Assert.Equal("Four", Blockers(game, Id(game, "Mine"), "Three", "Four", "Late"));
        Next(game, P1); Next(game, P0);
        Assert.Equal("Three Four Late", Blockers(game, Id(game, "Mine"), "Three", "Four", "Late"));
    }

    [Theory]
    [InlineData("fights", "Mine;Foe", true, "Mine 3/3, Foe grave, Mine field, life 18")]
    [InlineData("counter target spell", "Shock", false, "life 20, Foe field")]
    [InlineData("counter target spell", "Shock", true, "life 18, Foe field")]
    public void Temur_Charm_fights_or_counters_unless_three_are_paid(string modes, string aims, bool pays, string after)
    {
        var game = Open(modes, aims, them: new Do("P0", yes: pays));
        Lay(game, "Mine 2/2, their Foe 2/3, their casts Shock");
        Pool(game, "{3}", P1);
        Buy(game, "Temur Charm", "{G}{U}{R}");
        Shows(game, after);
        Assert.Equal(modes[0] == 'c' && pays ? 0 : 3, game.State.Player(P1).Pool.Total);
    }

    [Theory]
    [InlineData("without flying", "Bird", "Foe field, Bird field, Lent theirs")]
    [InlineData("permanents you own", "Foe Bird", "Lent mine, Foe theirs, Stolen mine, Gift mine")]
    [InlineData("3 damage", "Foe", "Bird grave, Foe field, Mine field")]
    public void Gruul_Charm_grounds_reclaims_or_burns_flyers(string modes, string blockers, string after)
    {
        var game = Open(modes);
        Lay(game, "Mine 4/4, Lent 2/2, Gift is Artifact, their Stolen 1/1, their Foe 3/3, their Bird 3/3, worn Flight");
        game.Emit(new ControlChanged(Id(game, "Lent"), P1)); game.Emit(new ControlChanged(Id(game, "Gift"), P1)); game.Emit(new ControlChanged(Id(game, "Stolen"), P0));
        Buy(game, "Gruul Charm", "{R}{G}");
        Shows(game, after);
        Next(game, P1); Next(game, P0);
        Shows(game, after);
        if (modes[0] != 'w')
            return;
        game = Open(modes);
        Lay(game, "Mine 4/4, their Foe 3/3, their Bird 3/3, worn Flight");
        Buy(game, "Gruul Charm", "{R}{G}");
        Assert.Equal(blockers, Blockers(game, Id(game, "Mine"), "Foe", "Bird"));
        Next(game, P1); Next(game, P0);
        Assert.Equal("Foe Bird", Blockers(game, Id(game, "Mine"), "Foe", "Bird"));
    }

    [Theory]
    [InlineData("return target", "Small;Fodder", "Small field, Fodder grave, Foe field")]
    [InlineData("return target", "Big;Fodder", "Big grave, Fodder grave, Foe field")]
    [InlineData("return target|destroy target", "Big;Foe;Ogre", "Big field, Ogre grave, Foe grave, Fodder field")]
    public void Desperate_Plea_returns_a_creature_no_stronger_than_the_one_given_up(string modes, string aims, string after)
    {
        var game = Played("Desperate Plea", "{1}{B}", modes, aims, "Fodder 2/2, Ogre 3/3, grave Small 2/2, grave Big 3/3, their Foe 2/2, their grave Theirs 1/1", after);
        Assert.Equal("Big|Small", Said(game).Seen[0]);
        Assert.False(Castable("Desperate Plea", "{1}{B}", "grave Small 2/2, their Foe 2/2"));
    }

    [Fact]
    public void Venser_Corpse_Puppet_makes_one_hollow_sentinel_as_i_proliferate()
    {
        var game = Open("hollow sentinel");
        var venser = Buy(game, "Venser, Corpse Puppet", "{U}{B}");
        Assert.Equal("1/3 Blue Black Creature Phyrexian Wizard Zombie", Looks(game, venser));
        Next(game, P1);
        Cast(game, "Glistening Sphere", P1);
        Shows(game, "tokens 0");
        Next(game, P0);
        Cast(game, "Glistening Sphere");
        var sentinel = Assert.Single(Tokens(game));
        Assert.Equal(("the hollow sentinel", "3/3 Colorless Artifact Creature Golem Phyrexian", true), (sentinel.Card.Name.ToLowerInvariant(), Looks(game, sentinel.Id), Now(game, sentinel.Id).Supertypes.Contains("Legendary")));
        Cast(game, "Glistening Sphere");
        Shows(game, "tokens 1");
        Fight(game, [venser]);
        Shows(game, "life 21, their life 19");
        Assert.Equal(1, game.State.Player(P1).Poison);
    }

    [Fact]
    public void Venser_Corpse_Puppet_gives_an_artifact_creature_flying_and_lifelink()
    {
        var game = Open("gains flying and lifelink", "Golem");
        Lay(game, "Golem is Artifact-Creature, Gem is Artifact-Creature, Rock is Artifact, Mine 1/1, their Theirs is Artifact-Creature");
        Put(game, "Venser, Corpse Puppet");
        Cast(game, "Glistening Sphere");
        Shows(game, "Golem +Flying, Golem +Lifelink, Gem -Flying, tokens 0");
        Assert.Contains("Gem|Golem", Said(game).Seen);
        Next(game, P1);
        Shows(game, "Golem -Flying, Golem -Lifelink");
    }

    [Theory]
    [InlineData("counter on it|enchanted creature|equipped creature", "grown Mine 2/2, worn Flight, Other 1/1, worn Short Sword", 2, 1, 1)]
    [InlineData("counter on it|enchanted creature|equipped creature", "grown Mine 2/2, their Foe 2/2, worn Flight, their worn Short Sword", 2, 0, 0)]
    [InlineData("equipped creature", "grown Mine 2/2, worn Flight, worn Short Sword", 1, 0, 1)]
    public void Concord_with_the_Kami_does_as_many_as_i_choose_each_end_step(string modes, string board, int counters, int hand, int tokens)
    {
        var game = Open(modes, "Mine");
        Lay(game, board + ", Plain 2/2");
        Buy(game, "Concord with the Kami", "{3}{G}");
        Begin(game, Step.End);
        Shows(game, $"Mine x{counters}, hand {hand}, tokens {tokens}");
        Assert.Equal(counters == 2 ? "Mine" : null, Said(game).Seen.FirstOrDefault());
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Colorless Creature Spirit", Looks(game, x.Id)));
        Next(game, P1, Step.End);
        Shows(game, $"hand {hand}, tokens {tokens}");
    }

    [Theory]
    [InlineData("+1/+1 counter", "Mine", "Mine 4/4", "Mine x1, tokens 0")]
    [InlineData("raccoon", "", "Mine 4/4", "Mine x0, tokens 1")]
    [InlineData("raccoon", "", "Mine 3/9, their Foe 4/4", "tokens 0")]
    public void Sylvan_Scavenging_grows_or_makes_a_raccoon_for_a_strong_creature(string modes, string aims, string board, string after)
    {
        var game = Open(modes, aims);
        Lay(game, board);
        Buy(game, "Sylvan Scavenging", "{1}{G}{G}");
        Begin(game, Step.End);
        Shows(game, after);
        Assert.All(Tokens(game), x => Assert.Equal("3/3 Green Creature Raccoon", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData("+1/+1 counter", "Mine", "Mine 2/2", "Mine x1, Mine +Vigilance, hand 0")]
    [InlineData("draw a card", "", "grown Mine 2/2", "hand 1")]
    [InlineData("draw a card", "", "their grown Mine 2/2", "hand 0")]
    public void Federation_Field_Medic_strengthens_or_draws_for_a_counter(string modes, string aims, string board, string after)
    {
        var game = Played("Federation Field Medic", "{3}{W}", modes, aims, board, after);
        Assert.Equal("3/2 White Creature Doctor Human", Looks(game, Id(game, "Federation Field Medic")));
        Shows(game, "Federation Field Medic +Vigilance");
        Next(game, P1);
        Shows(game, "Mine -Vigilance");
    }

    [Theory]
    [InlineData("counter target spell", "Shock", "Shock", "life 20")]
    [InlineData("counter target spell", "Revitalize", "Revitalize", "their life 23")]
    [InlineData("destroy target permanent", "Ember", "Shock", "Ember grave, Leaf field, life 18")]
    [InlineData("destroy target permanent", "Leaf", "Shock", "Ember field, Leaf field, life 18")]
    public void Hydroblast_stops_only_what_is_red(string modes, string aims, string spell, string after)
    {
        var game = Open(modes, aims, them: new Do(spell == "Shock" ? "P0" : "P1"));
        Lay(game, $"their Ember 2/2 Bear red, their Leaf 2/2, their casts {spell}");
        Buy(game, "Hydroblast", "{U}");
        Shows(game, $"{after}, aimed {(modes[0] == 'c' ? spell : "Ember|Leaf")}");
    }

    [Theory]
    [InlineData("khans", 1, 39, Zone.Graveyard)]
    [InlineData("dragons", 1, 40, Zone.Hand)]
    public void Monastery_Siege_as_khans_draws_and_discards(string says, int hand, int library, Zone opt)
    {
        var game = Open(aims: "Opt", me: new Do(says: says));
        Buy(game, "Monastery Siege", "{2}{U}");
        Lay(game, "hand Opt");
        Begin(game, Step.Draw);
        Assert.Equal((hand, library, opt), (Hand(game), Library(game), In(game, Id(game, "Opt"))));
        Next(game, P1, Step.Draw);
        Assert.Equal((hand, library), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData("dragons", "Murder", "Mine 2/2", "{1}{B}{B}", false)]
    [InlineData("dragons", "Murder", "Mine 2/2", "{3}{B}{B}", true)]
    [InlineData("dragons", "Murder", "their Foe 2/2", "{1}{B}{B}", true)]
    [InlineData("dragons", "Stone Rain", "Forest", "{2}{R}", false)]
    [InlineData("dragons", "Stone Rain", "Forest", "{4}{R}", true)]
    [InlineData("dragons", "Divination", "Mine 2/2", "{2}{U}", true)]
    [InlineData("khans", "Murder", "Mine 2/2", "{1}{B}{B}", true)]
    public void Monastery_Siege_as_dragons_taxes_what_targets_me_or_mine(string says, string spell, string board, string mana, bool castable)
    {
        var game = Open(me: new Do(says: says));
        Lay(game, board);
        Cast(game, "Monastery Siege");
        var mine = Put(game, spell, P0, Zone.Hand);
        Assert.True(Castable(game, mine, mana));
        Next(game, P1);
        var theirs = Put(game, spell, P1, Zone.Hand);
        Assert.True(Castable(game, theirs, mana, P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == theirs), P1);
        Assert.Equal(castable ? Zone.Stack : Zone.Hand, In(game, theirs));
    }

    [Theory]
    [InlineData("mana value 2 or less", "Shock", "Revitalize|Shock")]
    [InlineData("red or green", "Blaze", "Blaze|Shock")]
    public void Change_the_Equation_counters_the_cheap_or_the_red_and_green(string modes, string aims, string among)
    {
        var game = Open(modes, aims, them: new Do("P0"));
        var spells = Lay(game, "their casts Revitalize, their casts Shock, their casts Blaze is Instant {5}{G}, their casts Boom is Instant {6}{R}, their casts Murk is Instant {2}{B}");
        Buy(game, "Change the Equation", "{1}{U}", settle: false);
        ResolveTop(game);
        Shows(game, $"{aims} grave, Murk stack, aimed {among}");
        Assert.Equal(4, spells.Count(x => In(game, x) == Zone.Stack));
    }

    [Fact]
    public void Dawn_Charm_prevents_all_combat_damage()
    {
        var game = Played("Dawn Charm", "{1}{W}", "prevent all combat damage", "", "Mine 2/2, Other 2/2, their Foe 2/2", "life 20");
        Fight(game, [Id(game, "Mine"), Id(game, "Other")], (Id(game, "Foe"), Id(game, "Mine")));
        Shows(game, "Mine field, Foe field, their life 20");
        Hit(game, Id(game, "Mine"), P1, 2, combat: false);
        Shows(game, "their life 18");
        Untaps(game, P1); Untaps(game, P0);
        Fight(game, [Id(game, "Mine")]);
        Shows(game, "their life 16");
    }

    [Fact]
    public void Dawn_Charm_regenerates_a_creature()
    {
        var game = Open("regenerate", "Mine", them: new Do("Mine"));
        Lay(game, "Mine 2/2");
        Buy(game, "Dawn Charm", "{1}{W}");
        Cast(game, "Murder", P1);
        Shows(game, "Mine field, Mine tapped");
        Cast(game, "Murder", P1);
        Shows(game, "Mine grave");
    }

    [Theory]
    [InlineData("P0", true)]
    [InlineData("P1", false)]
    [InlineData("Mine", false)]
    public void Dawn_Charm_counters_a_spell_that_targets_me(string target, bool counters)
    {
        var game = Open("counter target spell", "Shock", them: new Do(target));
        Lay(game, "Mine 2/2, their casts Shock");
        if (!counters)
        {
            var charm = Put(game, "Dawn Charm", P0, Zone.Hand);
            Assert.True(Castable(game, charm, "{1}{W}"));
            Assert.ThrowsAny<Exception>(() => game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == charm), P0));
            Assert.DoesNotContain("counter", Said(game).Offered.Single());
            return;
        }
        Buy(game, "Dawn Charm", "{1}{W}");
        Shows(game, "life 20, their life 20, Mine field, Shock grave");
    }

    [Theory]
    [InlineData("warrior", "P1", 3, 0)]
    [InlineData("warrior", "P0", 2, 0)]
    [InlineData("deals damage", "Foe", 0, 2)]
    public void Will_of_the_Mardu_makes_warriors_or_deals_damage(string modes, string aims, int warriors, int damage)
    {
        var game = Played("Will of the Mardu", "{2}{W}", modes, aims, "2 Mine 1/1, their Foe 5/5, 2 their Other 1/1, their Relic is Artifact", $"tokens {warriors}, their tokens 0");
        Assert.Equal(damage, game.State.Object(Id(game, "Foe")).Damage);
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Red Creature Warrior", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Youve_Been_Caught_Stealing_makes_every_creature_block(bool cast)
    {
        var game = Open("blocks this turn");
        Lay(game, "Mine 2/2, their Foe 2/2, their Other 1/1, their tapped Sleeper 1/1");
        if (cast)
            Buy(game, "You've Been Caught Stealing", "{1}{R}");
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [Id(game, "Mine")]);
        Assert.Equal((cast, cast, false), (game.State.Object(Id(game, "Foe")).Blocks(Id(game, "Mine")), game.State.Object(Id(game, "Other")).Blocks(Id(game, "Mine")), game.State.Object(Id(game, "Sleeper")).Blocks(Id(game, "Mine"))));
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 0)]
    [InlineData(false, false, 0)]
    public void Youve_Been_Caught_Stealing_pays_a_treasure_for_an_opponent_dealt_damage(bool them, bool me, int treasures)
    {
        var game = Open("bribe");
        var mine = Lay(game, "Mine 2/2")[0];
        if (them) { Hit(game, mine, P1, 1, combat: false); Hit(game, mine, P1, 1); }
        if (me) Hit(game, mine, P0, 1);
        Buy(game, "You've Been Caught Stealing", "{1}{R}");
        Shows(game, $"tokens {treasures}, their tokens 0");
        if (treasures == 0)
            return;
        Assert.Equal("Colorless Artifact Treasure", Token(game));
        Assert.True(Castable(game, Put(game, "Opt", P0, Zone.Hand), ""));
    }

    [Theory]
    [InlineData("copy of target artifact", "Relic", "Relic", "Relic|Rock")]
    [InlineData("copy of target creature", "Elvish Visionary", "Elvish Visionary", "Elvish Visionary|Mine")]
    [InlineData("copy of target artifact|copy of target creature", "Relic;Elvish Visionary", "Elvish Visionary Relic", "Relic|Rock")]
    public void Saheelis_Artistry_copies_an_artifact_and_a_creature(string modes, string aims, string made, string among)
    {
        var game = Played("Saheeli's Artistry", "{4}{U}{U}", modes, aims, "Mine 2/2, Rock is Artifact, their Relic is Artifact {3}", "their tokens 0", late: "their Elvish Visionary");
        Assert.Equal((made, among), (string.Join(" ", Tokens(game).Select(x => x.Card.Name).Order()), Said(game).Seen[0]));
        Shows(game, $"hand {(made.Contains("Elvish") ? 1 : 0)}");
        if (Tokens(game).FirstOrDefault(x => x.Card.Name == "Elvish Visionary") is { } copy)
            Assert.Equal("1/1 Green Artifact Creature Elf Shaman", Looks(game, copy.Id));
    }

    [Theory]
    [InlineData("{2}{U}", "target artifact creature", "Golem", "Golem", "Golem")]
    [InlineData("{2}{U}", "nonartifact creature", "Mine", "Mine", "Mine")]
    [InlineData("{2}{U}{2}{U}", "entwine", "Golem;Mine", "Golem Mine", "Golem")]
    public void Mirage_Mockery_copies_my_creatures(string mana, string modes, string aims, string made, string among)
    {
        var game = Played("Mirage Mockery", mana, modes, aims, "grown Mine 2/3, Golem is Artifact-Creature, Rock is Artifact, their Foe 2/2, their Gem is Artifact-Creature", $"their tokens 0, aimed {among}");
        Assert.Equal(made, string.Join(" ", Tokens(game).Select(x => x.Card.Name).Order()));
        if (made.Contains("Mine"))
            Assert.Equal("2/3 Green Creature Bear", Looks(game, Tokens(game).Last().Id));
    }

    [Fact]
    public void Oltec_Matterweaver_makes_gnomes_and_copies_them()
    {
        var game = Open("copy of target artifact token", "Gnome");
        var it = Buy(game, "Oltec Matterweaver", "{2}{W}");
        Assert.Equal(("2/4 White Creature Artificer Human", 0), (Looks(game, it), Tokens(game).Count));
        Cast(game, "Holy Day");
        Shows(game, "tokens 0");
        var bear = Cast(game, Creature("Spell"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(Zone.Stack, In(game, bear));
        Assert.Equal("1/1 Colorless Artifact Creature Gnome", Token(game));
        Settle(game);
        Next(game, P1);
        Cast(game, Creature("Theirs"), P1);
        Shows(game, "tokens 1");
        Next(game, P0);
        Lay(game, "Rock is Artifact");
        Cast(game, Creature("Second"));
        Assert.Equal(["Gnome", "Gnome"], Tokens(game).Select(x => x.Card.Name));
        Assert.Contains("copy of target artifact token", Said(game).Offered.Last());
        Assert.Equal("Gnome", Said(game).Seen[^1]);
    }

    [Fact]
    public void Defend_the_Rider_guards_a_permanent()
    {
        var game = Played("Defend the Rider", "{G}", "hexproof", "Forest", "Forest, their Foe 2/2", "Forest +Hexproof, Forest +Indestructible, tokens 0, aimed Forest");
        Next(game, P1);
        Shows(game, "Forest -Hexproof, Forest -Indestructible");
    }

    [Theory]
    [InlineData("Debris Beetle", "crew")]
    [InlineData("Giant Beaver", "saddle")]
    public void Defend_the_Rider_makes_a_pilot_that_crews_as_with_power_three(string ridden, string text)
    {
        var game = Open("pilot");
        Lay(game, $"{ridden}, their Foe 2/2");
        Buy(game, "Defend the Rider", "{G}");
        var pilot = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 Colorless Creature Pilot", Looks(game, pilot));
        Pay(game, Id(game, ridden), "", text);
        Assert.True(Tapped(game, pilot));
    }

    [Theory]
    [InlineData("-2/-0|scry 1", "Foe 0/2, Mine 2/2, hand 1, tokens 0, library 39")]
    [InlineData("powerstone|construct", "Foe 2/2, Mine 2/2, hand 0, tokens 2")]
    public void Urzas_Command_does_two_of_four(string modes, string after)
    {
        var game = Played("Urza's Command", "{2}{U}{U}", modes, "", "Mine 2/2, Rock is Artifact, their Foe 2/2, their Relic is Artifact", after);
        if (!modes.StartsWith("power"))
        {
            Next(game, P1);
            Shows(game, "Foe 2/2");
            return;
        }
        var (stone, construct) = (Tokens(game)[0].Id, Tokens(game)[1].Id);
        Assert.Equal(("Colorless Artifact Powerstone", "3/3 Colorless Artifact Creature Construct", true, true), (Looks(game, stone), Looks(game, construct), Tapped(game, stone), Tapped(game, construct)));
        Assert.Equal("C", TapsFor(game, stone));
        Lay(game, "Gem is Artifact");
        Assert.Equal("4/4", PT(game, construct));
    }

    /// <summary>Whether it attacks when told to.</summary>
    static bool MayAttack(Game game, string name)
    {
        var id = Id(game, name);
        Combat(game, Step.BeginCombat, [id]); Combat(game, Step.DeclareAttackers, [id]);
        var did = game.State.Object(id).Attacking;
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2, game.State.ActivePlayer);
        return did;
    }

    [Fact]
    public void Hollowmurk_Siege_as_sultai_draws_for_a_counter_once_each_turn()
    {
        var game = Open(me: new Do(says: "sultai"));
        Lay(game, "Mine 2/2, their Foe 2/2");
        Cast(game, "Hollowmurk Siege");
        game.Emit(new CountersChanged(Id(game, "Foe"), "+1/+1", 1)); Settle(game);
        Shows(game, "hand 0");
        game.Emit(new CountersChanged(Id(game, "Mine"), "+1/+1", 1)); Settle(game);
        game.Emit(new CountersChanged(Id(game, "Mine"), "+1/+1", 1)); Settle(game);
        Shows(game, "hand 1");
        Next(game, P1);
        game.Emit(new CountersChanged(Id(game, "Mine"), "+1/+1", 1)); Settle(game);
        Shows(game, "hand 2");
        Next(game, P0);
        Combat(game, Step.BeginCombat, [Id(game, "Mine")]); Combat(game, Step.DeclareAttackers, [Id(game, "Mine")]);
        Shows(game, "Mine x3, Mine -Menace");
    }

    [Fact]
    public void Hollowmurk_Siege_as_abzan_grows_an_attacker_that_gains_menace()
    {
        var game = Open(me: new Do(says: "abzan"));
        Lay(game, "Mine 2/2");
        Cast(game, "Hollowmurk Siege");
        Combat(game, Step.BeginCombat, [Id(game, "Mine")]); Combat(game, Step.DeclareAttackers, [Id(game, "Mine")]);
        Shows(game, "Mine x1, Mine +Menace, hand 0");
        Next(game, P1);
        Shows(game, "Mine x1, Mine -Menace");
    }

    [Fact]
    public void Moat_and_Bower_Passage_know_a_creature_Flight_was_given_to()
    {
        var game = Open();
        Lay(game, "Moat, Walker 2/2, Bird 3/3, worn Flight");
        Assert.Equal((false, true), (MayAttack(game, "Walker"), MayAttack(game, "Bird")));
        game = Open();
        Lay(game, "Bower Passage, Mine 4/4, their Foe 3/3, their Bird 3/3, worn Flight");
        Assert.Equal("Foe", Blockers(game, Id(game, "Mine"), "Foe", "Bird"));
    }

    [Fact]
    public void Technomancer_returns_artifact_creatures_worth_six_at_most()
    {
        var game = Open(aims: "Four|Three|Two");
        Lay(game, "grave Four is Artifact-Creature {4}, grave Three is Artifact-Creature {3}, grave Two is Artifact-Creature {2}");
        Buy(game, "Technomancer", "{5}{B}{B}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, Id(game, "Three")), game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name is "Four" or "Three" or "Two")));
    }

    [Fact]
    public void Ovika_Enigma_Goliaths_goblins_gain_haste()
    {
        var game = Open(them: new Do("P0"));
        Put(game, "Ovika, Enigma Goliath");
        Lay(game, "Mine 2/2");
        Cast(game, "Divination");
        Assert.Equal(3, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Haste")));
        Shows(game, "Mine -Haste");
    }

    [Fact]
    public void Alter_Reality_changes_both_colors_of_a_protection_one_at_a_time()
    {
        var game = Open(aims: "Auriok Champion", says: "Red;Blue");
        Lay(game, "Auriok Champion");
        Cast(game, "Alter Reality");
        Assert.Equal(["Black", "Blue"], Game.WordsIn(game.State.Object(Id(game, "Auriok Champion")).Card, Game.ColorWord));
    }

    [Fact]
    public void Favorable_Winds_and_Chaosphere_know_what_flies_by_now()
    {
        var game = Open();
        Lay(game, "Favorable Winds, Mine 2/2, Bird 3/3, worn Flight, Wind Drake, worn Pacifism");
        Shows(game, "Mine 2/2, Bird 4/4, Wind Drake 3/3");
        Lay(game, "Chaosphere, Crosswinds");
        Shows(game, "Mine +Reach, Mine 2/2, Bird -Reach, Bird 2/4, Wind Drake 1/3");
        game = Open();
        Lay(game, "Chaosphere, Favorable Winds, Wind Drake, worn Colossus Hammer");
        Shows(game, "Wind Drake -Flying, Wind Drake +Reach, Wind Drake 12/12");
    }

    [Fact]
    public void Favorable_Winds_lifts_a_land_that_became_a_flying_creature()
    {
        var game = Open();
        Lay(game, "Favorable Winds, Faerie Conclave");
        Pool(game, "{1}{U}");
        Use(game, Id(game, "Faerie Conclave"), "becomes");
        Shows(game, "Faerie Conclave 3/2, Faerie Conclave +Flying");
    }

    [Fact]
    public void Nomad_Mythmaker_aims_at_one_aura()
    {
        var game = Open(aims: "Rancor;Mine");
        Lay(game, "Nomad Mythmaker, Mine 2/2, grave Rancor, their grave Flight");
        Use(game, Id(game, "Nomad Mythmaker"));
        Shows(game, "Rancor field, Mine 4/2, Flight grave");
        Assert.Equal(["Flight|Rancor", "Mine|Nomad Mythmaker"], Said(game).Seen);
    }
}
