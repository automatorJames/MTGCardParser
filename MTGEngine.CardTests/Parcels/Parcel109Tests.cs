using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 109: modes and choices as a permanent enters, replacements of damage, draws and dying, and spells that do more under a condition.</summary>
public sealed class Parcel109Tests : CardPlay
{
    /// <summary>
    /// Answers in turn: the modes with <paramref name="modes"/>' words ("tap|draw"), each choice of objects with the names in the next part of <paramref name="aims"/>
    /// ("Foe|Mine;Rock", "-" for none), each other choice with <paramref name="says"/>' ("red;blue", "=Shock" for a card name). A name that isn't offered fails the play.
    /// </summary>
    sealed class Mind(string aims = "", string modes = "", string says = "", string no = null, int? number = null, bool yes = true, int times = int.MaxValue) : IDecisionMaker
    {
        readonly Queue<string> _modes = Parts(modes, '|'), _aims = Parts(aims, ';'), _says = Parts(says, ';');
        readonly int _wanted = modes.Split('|').Length;
        int _chosen = 1, _times = times;

        static Queue<string> Parts(string all, char by) => new(all.Split(by, StringSplitOptions.RemoveEmptyEntries));

        public Do Rest { get; } = new(no: no, number: number, yes: yes);

        /// <summary>What each choice of objects offered, as names in order.</summary>
        public List<string> Seen { get; } = [];
        public List<string> Options { get; } = [];
        public List<string> Asked { get; } = [];

        public void Aim(string next) => _aims.Enqueue(next);

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name.Split(" // ")[0] : "?";

        static int Find(ChooseOne one, string words) => one.Options.FindIndex(x => x.Contains(words, StringComparison.OrdinalIgnoreCase));

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case YesNo { Prompt: "Choose another mode?" }:
                    return new DecisionResponse(Yes: _chosen++ < _wanted);
                case YesNo asked:
                    Asked.Add(asked.Prompt);
                    if (_times-- <= 0)
                        return new DecisionResponse();
                    return Rest.Decide(state, decision);
                case ChooseOne one when one.Prompt.StartsWith("Choose a mode"):
                    Options.Add(string.Join(" / ", one.Options));
                    if (_modes.Count == 0)
                        return Rest.Decide(state, decision);
                    Assert.True(Find(one, _modes.Peek()) >= 0, $"no mode \"{_modes.Peek()}\" among {Options[^1]}");
                    return DecisionResponse.Choose(Find(one, _modes.Dequeue()));
                case ChooseOne one:
                    Options.Add(string.Join(" / ", one.Options));
                    if (_says.Count == 0)
                        return Rest.Decide(state, decision);
                    var said = _says.Dequeue();
                    if (said[0] == '=' && one.AnyName is not null)
                        return new DecisionResponse(Text: said[1..]);
                    Assert.True(Find(one, said) >= 0, $"no \"{said}\" among {Options[^1]} ({one.Prompt})");
                    return DecisionResponse.Choose(Find(one, said));
                case ChooseTargets targets:
                    Seen.Add(string.Join("|", targets.Candidates.Select(x => NameOf(state, x)).Order(StringComparer.Ordinal)));
                    if (_aims.Count == 0)
                        return Rest.Decide(state, decision);
                    var names = _aims.Dequeue().Split('|');
                    if (names is ["-"])
                        return DecisionResponse.Of(Array.Empty<TargetRef>());
                    List<TargetRef> picked = [];
                    foreach (var name in names)
                    {
                        var at = targets.Candidates.FindIndex(x => NameOf(state, x) == name && !picked.Contains(x));
                        Assert.True(at >= 0, $"no {name} among {Seen[^1]} ({targets.Prompt})");
                        picked.Add(targets.Candidates[at]);
                    }
                    return DecisionResponse.Of(picked);
                default:
                    return Rest.Decide(state, decision);
            }
        }
    }

    static Game Open(Mind me = null, Mind them = null)
    {
        (me, them) = (me ?? new Mind(), them ?? new Mind());
        var game = Start(me, them);
        // A fight tells the attackers and blockers to the decision makers it finds here.
        _agents.Remove(game);
        _agents.Add(game, [me.Rest, them.Rest]);
        game.CardNamed = Named;
        return game;
    }

    /// <summary>"Foe 3/3 Zombie black {3}" (a green 2/2 Bear for {1}{G} unless said), "Rock is Artifact {2}", or a card of the corpus ("Umaro; Raging Yeti").</summary>
    static CardDefinition Card(string name)
    {
        if (Regex.Match(name, @"^(\S+) is ([\w-]+)(?: (\{\S+))?$") is { Success: true } thing)
            return Thing(thing.Groups[1].Value, thing.Groups[3].Success ? thing.Groups[3].Value : "{2}", thing.Groups[2].Value.Split('-'));
        if (Regex.Match(name, @"^(\S+) (\d+)/(\d+)(?: ([A-Z][\w-]+))?(?: (\{\S+))?$") is not { Success: true } made)
            return Named(name.Replace(";", ","));
        return Cards.Vanilla(made.Groups[1].Value, made.Groups[5].Success ? made.Groups[5].Value : "{1}{G}", int.Parse(made.Groups[2].Value), int.Parse(made.Groups[3].Value), made.Groups[4].Success ? made.Groups[4].Value.Split('-') : ["Bear"]);
    }

    /// <summary>Puts down what is listed, in this order: "2 tapped Forest, their Foe 2/2, grave Shock, their hand Forest, exiled Opt, top Shock".</summary>
    static ObjectId[] Lay(Game game, string board)
    {
        List<ObjectId> all = [];
        foreach (var item in board.Split(", ", StringSplitOptions.RemoveEmptyEntries))
        {
            var (who, zone, times, tapped, top, rest) = (P0, Zone.Battlefield, 1, false, false, item);
            for (var more = true; more;)
            {
                var word = rest.Split(' ')[0];
                switch (word)
                {
                    case "their": who = P1; break;
                    case "grave": zone = Zone.Graveyard; break;
                    case "exiled": zone = Zone.Exile; break;
                    case "hand": zone = Zone.Hand; break;
                    case "top": top = true; break;
                    case "tapped": tapped = true; break;
                    default:
                        if (!(more = int.TryParse(word, out var number)))
                            continue;
                        times = number;
                        break;
                }
                rest = rest[(word.Length + 1)..];
            }
            for (var i = 0; i < times; i++)
            {
                all.Add(top ? Top(game, Card(rest), who) : Put(game, Card(rest), who, zone));
                if (tapped)
                    game.Emit(new Tapped(all[^1]));
            }
        }
        if (game.State.Stack.Count == 0)
            Settle(game);
        return [.. all];
    }

    /// <summary>The way to cast a card with just this mana: for its mana cost, or "alt", "back", "flashback" and the like.</summary>
    static CastSpell Way(Game game, ObjectId card, string mana, string way = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && way switch
        {
            "" => x.Alternative == -1,
            "alt" => x.Alternative is >= 0 and < Game.BackAlternative,
            "back" => x.Alternative == Game.BackFaceCast,
            _ => Game.AlternativeName(x.Alternative)?.Contains(way) == true,
        });
    }

    /// <summary>Casts a card for just this mana, and sees that less isn't enough (unless <paramref name="more"/>: with X or a cost beyond the least).</summary>
    static ObjectId Buy(Game game, ObjectId card, string mana, string way = "", PlayerId? by = null, bool more = false, bool settle = true, int left = 0)
    {
        foreach (var less in more ? [] : TooLittle(mana))
            Assert.True(Way(game, card, less, way, by) is null, $"castable for {less}");
        var cast = Way(game, card, mana, way, by);
        Assert.True(cast is not null, $"not castable for {mana} {way}");
        game.Take(cast, by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static ObjectId Buy(Game game, string card, string mana, string way = "", PlayerId? by = null, bool more = false, bool settle = true, int left = 0) =>
        Buy(game, Put(game, card, by, Zone.Hand), mana, way, by, more, settle, left);

    static void Draw(Game game, PlayerId who, int cards = 1)
    {
        game.Draw(who, cards);
        Settle(game);
    }

    static int Scried(Game game, PlayerId? who = null) => game.Log.OfType<Scryed>().Where(x => !x.Surveil && x.Player == (who ?? P0)).Sum(x => x.Top.Count + x.Bottom.Count);

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join("|", ids.Select(x => game.State.Object(x).Card.Name.Split(" // ")[0]).Order(StringComparer.Ordinal));

    static string HandOf(Game game, PlayerId? who = null) => Names(game, game.State.Player(who ?? P0).Hand);

    static string LastOf(Game game, int count, PlayerId? who = null) => Names(game, game.State.Player(who ?? P0).Library.TakeLast(count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    /// <summary>Turns cards of a library into nothing: it holds this many afterwards.</summary>
    static void Leave(Game game, int cards, PlayerId? who = null)
    {
        foreach (var id in game.State.Player(who ?? P0).Library.Skip(cards).ToList())
            game.MoveToZone(id, Zone.Exile);
    }

    [Fact]
    public void Shadrix_Silverquill_gives_two_different_players_a_mode_each()
    {
        var me = new Mind("P0;P1", "draws a card|+1/+1 counter");
        var game = Open(me);
        var shadrix = Buy(game, "Shadrix Silverquill", "{3}{W}{B}");
        Assert.Equal(("2/5", true, true), (PT(game, shadrix), Has(game, shadrix, "Flying"), Has(game, shadrix, "DoubleStrike")));
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Other 1/1, their Rock is Artifact");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((1, 19, 0, 20), (Hand(game), Life(game), Hand(game, P1), Life(game, P1)));
        Assert.Equal("0,0,1,1,0", string.Join(",", all.Prepend(shadrix).Select(x => Counters(game, x))));
        Assert.Equal("P0|P1,P1", string.Join(",", me.Seen));
    }

    [Theory]
    [InlineData("Shadrix Silverquill", "inkling|draws a card", "P0;P1", 1, 0, 1)]
    [InlineData("Shadrix Silverquill", "inkling|draws a card", "P1;P0", 0, 1, 0)]
    public void Shadrix_Silverquill_makes_an_Inkling(string name, string modes, string aims, int mine, int theirs, int drawn)
    {
        var game = Open(new Mind(aims, modes));
        Put(game, name);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((mine, theirs, drawn, 20 - drawn), (Tokens(game).Count, Tokens(game, P1).Count, Hand(game, P1), Life(game, P1)));
        var token = Tokens(game).Concat(Tokens(game, P1)).Single();
        Assert.Equal(("2/1 White Black Creature Inkling", true), (Looks(game, token.Id), Has(game, token.Id, "Flying")));
    }

    [Fact]
    public void Shadrix_Silverquill_may_choose_nothing_and_waits_for_your_own_turn()
    {
        var game = Open(new Mind(modes: "Choose no mode"));
        Put(game, "Shadrix Silverquill");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((0, 0, 20, 20, 0), (Hand(game), Hand(game, P1), Life(game), Life(game, P1), game.State.Battlefield.Count(x => x.IsToken)));
        game = Open();
        Put(game, "Shadrix Silverquill");
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((0, 0), (Hand(game) + Hand(game, P1), game.State.Battlefield.Count(x => x.IsToken)));
    }

    [Fact]
    public void Umaro_Raging_Yeti_does_one_of_three_things_at_random()
    {
        var game = Open(new Mind("P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1;P1"));
        var umaro = Buy(game, "Umaro, Raging Yeti", "{5}{R}");
        Assert.True(Has(game, umaro, "Trample"));
        var (bear, foe) = (Put(game, Bear, P0), Put(game, Bear, P1));
        HashSet<string> seen = [];
        for (var turn = 0; turn < 20; turn++)
        {
            foreach (var card in game.P0().Hand)
                game.MoveToZone(card, Zone.Graveyard);
            var held = new[] { Put(game, "Shock", P0, Zone.Hand), Put(game, "Opt", P0, Zone.Hand) };
            game.Emit(new LifeChanged(P1, 20 - Life(game, P1), "again"));
            Combat(game, Step.BeginCombat, []);
            var happened = $"{PT(game, umaro)} {PT(game, bear)} {Has(game, bear, "Trample")} {PT(game, foe)} {Zones(game, held)} {Hand(game)} {Life(game, P1)}";
            Assert.Contains(happened, new[]
            {
                "6/6 5/2 True 2/2 Hand,Hand 2 20",
                "6/6 2/2 False 2/2 Graveyard,Graveyard 4 20",
                "6/6 2/2 False 2/2 Hand,Hand 2 15",
            });
            seen.Add(happened);
            Next(game, P0);
            Assert.Equal(("2/2", false), (PT(game, bear), Has(game, bear, "Trample")));
        }
        Assert.Equal(3, seen.Count);
    }

    [Theory]
    [InlineData("Phyrexian Splicer", "Flying", "Wind Drake")]
    [InlineData("Phyrexian Splicer", "FirstStrike", "White Knight")]
    [InlineData("Phyrexian Splicer", "Trample", "Garruk's Companion")]
    [InlineData("Phyrexian Splicer", "Shadow", "Soltari Foot Soldier")]
    public void Phyrexian_Splicer_moves_an_ability_from_one_creature_to_another(string name, string keyword, string from)
    {
        var me = new Mind($"{from};Mine", says: keyword == "FirstStrike" ? "first strike" : keyword);
        var game = Open(me);
        var splicer = Buy(game, name, "{2}");
        var all = Lay(game, $"their {from}, Mine 2/2, Third 2/2");
        Pay(game, splicer, "{2}{T}");
        Assert.Equal("False,True,False", string.Join(",", all.Select(x => Has(game, x, keyword))));
        Assert.Equal((from, "Mine|Third"), (me.Seen[0], me.Seen[1]));
        Next(game, P1);
        Assert.Equal("True,False,False", string.Join(",", all.Select(x => Has(game, x, keyword))));
    }

    [Fact]
    public void Phyrexian_Splicer_still_gives_the_ability_when_the_first_creature_is_gone()
    {
        var game = Open(new Mind("Wind Drake;Mine", says: "flying"));
        var splicer = Put(game, "Phyrexian Splicer");
        var all = Lay(game, "their Wind Drake, Mine 2/2");
        Pay(game, splicer, "{2}{T}", settle: false);
        Dies(game, all[0]);
        Assert.True(Has(game, all[1], "Flying"));
    }

    [Fact]
    public void Cryptic_Command_taps_their_creatures_and_draws()
    {
        var game = Open(new Mind(modes: "tap all|draw a card"));
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Other 2/2, their Rock is Artifact");
        Buy(game, "Cryptic Command", "{1}{U}{U}{U}");
        Assert.Equal(("False,True,True,False", 1), (string.Join(",", all.Select(x => Tapped(game, x))), Hand(game)));
    }

    [Theory]
    [InlineData("Cryptic Command", "counter target|return target", "Divination;Foe", "Graveyard,Hand", 0)]
    [InlineData("Cryptic Command", "counter target|draw a card", "Divination", "Graveyard,Battlefield", 1)]
    public void Cryptic_Command_counters_and_returns_or_draws(string name, string modes, string aims, string zones, int drawn)
    {
        var game = Open(new Mind(aims, modes));
        var foe = Lay(game, "their Foe 2/2")[0];
        Next(game, P1);
        var spell = Cast(game, "Divination", P1, settle: false);
        Buy(game, name, "{1}{U}{U}{U}");
        Assert.Equal((zones, drawn, zones.Contains("Hand") ? 1 : 0), (Zones(game, spell, foe), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Cryptic_Command_draws_nothing_when_its_only_target_is_gone()
    {
        var game = Open(new Mind("Foe", "return target|draw a card"));
        var foe = Lay(game, "their Foe 2/2")[0];
        Buy(game, "Cryptic Command", "{1}{U}{U}{U}", settle: false);
        Dies(game, foe);
        Assert.Equal((0, Zone.Graveyard), (Hand(game), In(game, foe)));
    }

    [Fact]
    public void Glissa_Herald_of_Predation_incubates_then_transforms_then_leads()
    {
        var game = Open(new Mind(modes: "incubate 2|transform all|first strike"));
        Buy(game, "Glissa, Herald of Predation", "{3}{B}{G}");
        Combat(game, Step.BeginCombat, []);
        var mine = Tokens(game).Select(x => x.Id).ToList();
        Assert.Equal((2, "2,2", "Colorless Artifact Incubator"), (mine.Count, string.Join(",", mine.Select(x => Counters(game, x))), Looks(game, mine[0])));
        Next(game, P1);
        Cast(game, "Eyes of Gitaxias", P1);
        var theirs = Tokens(game, P1).Single().Id;
        Next(game, P0);
        Combat(game, Step.BeginCombat, []);
        Assert.All(mine, x => Assert.Equal("2/2 Colorless Artifact Creature Phyrexian", Looks(game, x)));
        Assert.Equal("Colorless Artifact Incubator", Looks(game, theirs));
        var bear = Put(game, Bear, P0);
        Next(game, P0);
        Combat(game, Step.BeginCombat, []);
        var glissa = game.State.Battlefield.Single(x => x.Card.Name.StartsWith("Glissa")).Id;
        Assert.Equal("True,True,True,False", string.Join(",", new[] { glissa, mine[0], mine[1], bear }.Select(x => Has(game, x, "FirstStrike") && Has(game, x, "Deathtouch"))));
        Next(game, P1);
        Assert.False(Has(game, mine[0], "Deathtouch"));
    }

    static ObjectId FaceDown(Game game, string name, PlayerId? by = null)
    {
        var card = Buy(game, name, "{3}", "face down", by);
        Assert.Equal((true, "2/2"), (game.State.Object(card).FaceDown, PT(game, card)));
        return card;
    }

    [Fact]
    public void Expose_the_Culprit_turns_up_a_face_down_creature()
    {
        var me = new Mind("Hunted Bonebrute", "face up");
        var game = Open(me);
        Next(game, P1);
        var brute = FaceDown(game, "Hunted Bonebrute", P1);
        Next(game, P0);
        Lay(game, "their Foe 2/2, Mine 2/2");
        Buy(game, "Expose the Culprit", "{1}{R}", settle: false);
        Pool(game, "{2}");
        Settle(game);
        Assert.Equal((false, "6/2", 1, 0), (game.State.Object(brute).FaceDown, PT(game, brute), me.Seen[0].Split('|').Length, game.State.Battlefield.Count(x => x.IsToken)));
    }

    [Fact]
    public void Expose_the_Culprit_cloaks_any_number_of_your_creatures_with_disguise()
    {
        var me = new Mind("P1;Dog Walker|Hunted Bonebrute", "exile any number");
        var game = Open(me);
        Lay(game, "Dog Walker, Hunted Bonebrute, Nervous Gardener, Mine 2/2, their Dog Walker");
        Buy(game, "Expose the Culprit", "{1}{R}");
        Assert.Equal("Dog Walker|Hunted Bonebrute|Nervous Gardener", me.Seen[1]);
        foreach (var token in Tokens(game, P1))
            game.MoveToZone(token.Id, Zone.Exile);
        var down = game.State.Battlefield.Where(x => x.FaceDown).ToList();
        Assert.Equal((2, "Dog Walker|Hunted Bonebrute"), (down.Count, Names(game, down.Select(x => x.Id))));
        Assert.All(down, x => Assert.Equal(("2/2 Colorless Creature", true, P0), (Looks(game, x.Id), Has(game, x.Id, "Ward"), x.Controller)));
        Assert.Equal(1, On(game, "Dog Walker", P1));
        Pool(game, "{1}{B}");
        game.Emit(new PriorityGiven(P0));
        var brute = down.Single(x => x.Card.Name == "Hunted Bonebrute").Id;
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == brute), P0);
        Settle(game);
        Assert.Equal((false, "6/2", 0), (game.State.Object(brute).FaceDown, PT(game, brute), Tokens(game, P1).Count));
    }

    [Fact]
    public void Expose_the_Culprit_does_both()
    {
        var game = Open(new Mind("Hunted Bonebrute;Dog Walker", "face up|exile any number"));
        var walker = Lay(game, "Dog Walker")[0];
        var brute = FaceDown(game, "Hunted Bonebrute");
        Buy(game, "Expose the Culprit", "{1}{R}");
        Assert.Equal((false, true), (game.State.Object(brute).FaceDown, game.State.Battlefield.Single(x => x.Card.Name == "Dog Walker").FaceDown));
    }

    [Fact]
    public void Booby_Trap_goes_off_when_the_named_card_is_drawn()
    {
        var game = Open(new Mind(says: "=Shock"));
        var trap = Buy(game, "Booby Trap", "{6}");
        Draw(game, P0);
        Top(game, "Shock");
        Draw(game, P0);
        Draw(game, P1);
        Assert.Equal((Zone.Battlefield, 20, 20), (In(game, trap), Life(game), Life(game, P1)));
        Assert.Equal(1, game.Log.OfType<Revealed>().Count(x => x.To is null && x.Objects.Contains(game.P1().Hand[0])));
        Top(game, "Shock", P1);
        Top(game, "Opt", P1);
        Draw(game, P1, 2);
        Assert.Equal((Zone.Graveyard, 20, 10), (In(game, trap), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Booby_Trap_destroyed_in_response_does_nothing()
    {
        var game = Open(new Mind(says: "=Shock"));
        var trap = Cast(game, "Booby Trap");
        Top(game, "Shock", P1);
        game.Draw(P1, 1);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Dies(game, trap);
        Assert.Equal(20, Life(game, P1));
    }

    [Theory]
    [InlineData("Booby Trap", "=Plains")]
    [InlineData("Booby Trap", "=Forest")]
    public void Booby_Trap_cannot_name_a_basic_land(string name, string said)
    {
        var game = Open(new Mind(says: said));
        Cast(game, name);
        Top(game, said[1..], P1);
        Draw(game, P1);
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void Arachne_Psionic_Weaver_taxes_the_type_chosen_after_a_look()
    {
        var me = new Mind(says: "Instant");
        var game = Open(me);
        var held = Lay(game, "their hand Shock, their hand Foe 2/2");
        Assert.False(game.State.Object(held[0]).IsKnownTo(P0));
        var arachne = Buy(game, "Arachne, Psionic Weaver", "{2}{W}");
        Assert.Equal(("3/3", true, true), (PT(game, arachne), game.State.Object(held[0]).IsKnownTo(P0), game.State.Object(held[1]).IsKnownTo(P0)));
        Assert.DoesNotContain("Creature", me.Options[0]);
        Buy(game, "Shock", "{1}{R}");
        Buy(game, "Lava Spike", "{R}");
        Buy(game, held[0], "{1}{R}", by: P1);
    }

    [Theory]
    [InlineData("Arachne, Psionic Weaver", true)]
    [InlineData("Arachne, Psionic Weaver", false)]
    public void Arachne_Psionic_Weaver_swings_in_for_a_tapped_creature(string name, bool tapped)
    {
        var game = Open();
        var (bear, other) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        game.Emit(new Tapped(other));
        if (tapped)
            game.Emit(new Tapped(bear));
        var arachne = Put(game, name, P0, Zone.Hand);
        if (tapped)
            Buy(game, arachne, "{W}", "web-slinging");
        else
            Assert.Null(Way(game, arachne, "{W}", "web-slinging"));
        Assert.Equal(tapped ? "Battlefield,Hand,Battlefield" : "Hand,Battlefield,Battlefield", Zones(game, arachne, bear, other));
    }

    [Fact]
    public void Anointed_Peacekeeper_taxes_the_spells_an_opponent_casts_with_the_name()
    {
        var game = Open(new Mind(says: "=Shock"));
        var held = Lay(game, "their hand Shock, their hand Opt");
        var keeper = Buy(game, "Anointed Peacekeeper", "{2}{W}");
        Assert.Equal((true, true, true), (Has(game, keeper, "Vigilance"), game.State.Object(held[0]).IsKnownTo(P0), game.State.Object(held[1]).IsKnownTo(P0)));
        Buy(game, "Shock", "{R}");
        Buy(game, held[0], "{2}{R}", by: P1);
        Buy(game, held[1], "{U}", by: P1);
    }

    [Theory]
    [InlineData("Anointed Peacekeeper", "Millstone", "{4}", "{2}")]
    [InlineData("Anointed Peacekeeper", "Opt", "{2}", "{2}")]
    public void Anointed_Peacekeeper_taxes_the_activated_abilities_of_the_name(string name, string named, string cost, string usual)
    {
        var game = Open(new Mind(says: "=" + named));
        var (mine, theirs) = (Put(game, "Millstone"), Put(game, "Millstone", P1));
        Cast(game, name);
        Pay(game, mine, cost + "{T}");
        Pay(game, theirs, cost + "{T}", by: P1);
        Assert.Equal(named == "Opt", cost == usual);
    }

    [Fact]
    public void Anointed_Peacekeeper_leaves_mana_abilities_alone()
    {
        var game = Open(new Mind(says: "=Mind Stone"));
        var stone = Put(game, "Mind Stone", P1);
        Cast(game, "Anointed Peacekeeper");
        Assert.Equal("C", TapsFor(game, stone));
        Pay(game, stone, "{3}{T}", "draw", P1);
        Assert.Equal(1, Hand(game, P1));
    }

    [Theory]
    [InlineData("Indominus Rex, Alpha", "Wind Drake", "Flying")]
    [InlineData("Indominus Rex, Alpha", "White Knight", "First Strike")]
    [InlineData("Indominus Rex, Alpha", "Fencing Ace", "Double Strike")]
    [InlineData("Indominus Rex, Alpha", "Typhoid Rats", "Deathtouch")]
    [InlineData("Indominus Rex, Alpha", "Gladecover Scout", "Hexproof")]
    [InlineData("Indominus Rex, Alpha", "Raging Goblin", "Haste")]
    [InlineData("Indominus Rex, Alpha", "Darksteel Myr", "Indestructible")]
    [InlineData("Indominus Rex, Alpha", "Child of Night", "Lifelink")]
    [InlineData("Indominus Rex, Alpha", "Alley Strangler", "Menace")]
    [InlineData("Indominus Rex, Alpha", "Giant Spider", "Reach")]
    [InlineData("Indominus Rex, Alpha", "Garruk's Companion", "Trample")]
    [InlineData("Indominus Rex, Alpha", "Ardent Militia", "Vigilance")]
    public void Indominus_Rex_Alpha_takes_the_keyword_of_a_discarded_creature(string name, string food, string keyword)
    {
        var me = new Mind($"{food}|Mine");
        var game = Open(me);
        var held = Lay(game, $"hand {food}, hand Mine 2/2, hand Shock, hand Other 1/1");
        var rex = Buy(game, name, "{1}{U}{B}{G}{G}");
        Assert.Equal("Graveyard,Graveyard,Hand,Hand", Zones(game, held));
        Assert.Equal((keyword.ToLowerInvariant(), true, 3), (Kinds(game, rex), Has(game, rex, keyword.Replace(" ", "")), Hand(game)));
        Assert.DoesNotContain("Shock", me.Seen[0]);
    }

    /// <summary>The kinds of counters on a permanent, each as often as it is there.</summary>
    static string Kinds(Game game, ObjectId id) => string.Join(",", (game.State.Object(id).Counters ?? []).SelectMany(x => Enumerable.Repeat(x.Key.ToLowerInvariant(), x.Value)).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("Indominus Rex, Alpha", "Vampire Nighthawk|Wind Drake|Ardent Militia", "deathtouch,flying,lifelink,vigilance")]
    [InlineData("Indominus Rex, Alpha", "-", "")]
    public void Indominus_Rex_Alpha_gets_each_counter_once_and_draws_for_them(string name, string discards, string counters)
    {
        var game = Open(new Mind(discards));
        Lay(game, "hand Vampire Nighthawk, hand Wind Drake, hand Ardent Militia, hand Forest");
        var rex = Buy(game, name, "{1}{B}{B}{G}{G}");
        var all = counters.Split(',', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal((counters, all.Length + (discards == "-" ? 4 : 1)), (Kinds(game, rex), Hand(game)));
    }

    [Fact]
    public void Valki_God_of_Lies_takes_a_creature_card_and_becomes_it()
    {
        var me = new Mind("Foe", number: 3);
        var game = Open(me);
        var held = Lay(game, "their hand Foe 4/5 Zombie {2}{B}, their hand Other 1/1, their hand Shock");
        var valki = Buy(game, "Valki, God of Lies // Tibalt, Cosmic Impostor", "{1}{B}");
        Assert.Equal(("Exile,Hand,Hand", "Foe|Other"), (Zones(game, held), me.Seen[0]));
        Pool(game, "{3}");
        game.Take(Abilities(game, valki).Single(), P0);
        Settle(game);
        Assert.Equal((0, "4/5 Black Creature Zombie", "Foe"), (game.P0().Pool.Total, Looks(game, valki), game.State.Object(valki).Card.Name));
        Dies(game, valki);
        Assert.Equal("Graveyard,Hand", Zones(game, valki, held[0]));
    }

    [Theory]
    [InlineData("Valki, God of Lies // Tibalt, Cosmic Impostor", 2)]
    [InlineData("Valki, God of Lies // Tibalt, Cosmic Impostor", 4)]
    public void Valki_God_of_Lies_stays_himself_for_another_X(string name, int x)
    {
        var game = Open(new Mind("Foe", number: x));
        Lay(game, "their hand Foe 4/5 Zombie {2}{B}");
        var valki = Buy(game, name, "{1}{B}");
        Mana(game);
        game.Take(Abilities(game, valki).Single(), P0);
        Settle(game);
        Assert.Equal("2/1 Black Creature God", Looks(game, valki));
    }

    [Fact]
    public void Tibalt_Cosmic_Impostor_exiles_the_top_cards_and_lets_you_play_them()
    {
        var game = Open();
        var tibalt = Buy(game, "Valki, God of Lies // Tibalt, Cosmic Impostor", "{5}{B}{R}", "back");
        Assert.Equal(5, Counters(game, tibalt, "loyalty"));
        var (mine, theirs) = (Top(game, "Forest"), Top(game, "Divination", P1));
        Use(game, tibalt, "top card of each");
        Assert.Equal((7, "Exile,Exile"), (Counters(game, tibalt, "loyalty"), Zones(game, mine, theirs)));
        Dies(game, tibalt);
        Assert.Null(Way(game, theirs, "{R}{R}"));
        Assert.NotNull(Way(game, theirs, "{2}{U}"));
        Buy(game, theirs, "{R}{R}{R}", more: true);
        Assert.Equal((2, Zone.Graveyard, 1), (Hand(game), In(game, theirs), game.P1().Graveyard.Count));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == mine), P0);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Assert.Null(Way(game, Lay(game, "exiled Shock")[0], "{R}"));
    }

    [Theory]
    [InlineData("Valki, God of Lies // Tibalt, Cosmic Impostor", "Rock")]
    [InlineData("Valki, God of Lies // Tibalt, Cosmic Impostor", "Foe")]
    public void Tibalt_Cosmic_Impostor_exiles_an_artifact_or_creature(string name, string target)
    {
        var me = new Mind(target);
        var game = Open(me);
        var all = Lay(game, "their Rock is Artifact {1}, their Foe 2/2, their Glorious Anthem, their Forest");
        var tibalt = Buy(game, name, "{5}{B}{R}", "back");
        Use(game, tibalt, "target artifact or creature");
        Assert.Equal((2, Zone.Exile, "Foe|Rock"), (Counters(game, tibalt, "loyalty"), In(game, all[target == "Rock" ? 0 : 1]), me.Seen[0]));
        Assert.NotNull(Way(game, all[target == "Rock" ? 0 : 1], "{B}{B}"));
    }

    [Fact]
    public void Tibalt_Cosmic_Impostor_exiles_all_graveyards_for_red_mana()
    {
        var game = Open();
        var dead = Lay(game, "grave Shock, their grave Foe 2/2, their grave Divination");
        var tibalt = Buy(game, "Valki, God of Lies // Tibalt, Cosmic Impostor", "{5}{B}{R}", "back");
        Count(game, tibalt, "loyalty", 4);
        Pool(game, "");
        game.Take(Abilities(game, tibalt).Single(x => x.Text.Contains("graveyards")), P0);
        Settle(game);
        Assert.Equal(("Exile,Exile,Exile", 1, 3, 3), (Zones(game, dead), Counters(game, tibalt, "loyalty"), game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
        Assert.Null(Way(game, dead[2], "{R}{R}"));
        Buy(game, dead[2], "{R}{R}{R}", more: true);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("Dragon Broodmother", "Mine|Other", 4, "5/5")]
    [InlineData("Dragon Broodmother", "Dragon Broodmother", 2, "3/3")]
    [InlineData("Dragon Broodmother", "-", 0, "1/1")]
    public void Dragon_Broodmother_makes_a_hungry_Dragon(string name, string food, int counters, string size)
    {
        var me = new Mind(food + ";-");
        var game = Open(me);
        var mother = Buy(game, name, "{2}{R}{R}{R}{G}");
        Assert.Equal(("4/4", true), (PT(game, mother), Has(game, mother, "Flying")));
        var all = Lay(game, "Mine 1/1, Other 1/1, their Foe 2/2");
        Next(game, P1, Step.Upkeep);
        var token = Tokens(game).Single().Id;
        Assert.Equal((counters, size, true, "Dragon Broodmother|Mine|Other"), (Counters(game, token), PT(game, token), Has(game, token, "Flying"), me.Seen[0]));
        Assert.Equal($"{size} Red Green Creature Dragon", Looks(game, token).Replace("Green Red", "Red Green"));
        Assert.Equal(food == "Mine|Other" ? "Graveyard,Graveyard" : "Battlefield,Battlefield", Zones(game, all[0], all[1]));
        Assert.Equal(food == "Dragon Broodmother" ? Zone.Graveyard : Zone.Battlefield, In(game, mother));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(food == "Dragon Broodmother" ? 1 : 2, Tokens(game).Count);
    }

    [Fact]
    public void Sphere_of_the_Suns_enters_tapped_and_shines_three_times()
    {
        var game = Open();
        var sphere = Buy(game, "Sphere of the Suns", "{2}");
        Assert.Equal((true, 3), (Tapped(game, sphere), Counters(game, sphere, "charge")));
        Assert.Null(Way(game, Lay(game, "hand Shock")[0], ""));
        foreach (var (spell, left) in new[] { ("Shock", 2), ("Opt", 1), ("Llanowar Elves", 0) })
        {
            game.Emit(new Untapped(sphere));
            Buy(game, spell, "");
            Assert.Equal((true, left), (Tapped(game, sphere), Counters(game, sphere, "charge")));
        }
        game.Emit(new Untapped(sphere));
        Assert.Equal(Zone.Battlefield, In(game, sphere));
        Assert.Null(Way(game, Lay(game, "hand Shock")[0], ""));
    }

    [Theory]
    [InlineData("Grimdancer", "menace counter, put a deathtouch", true, true, false)]
    [InlineData("Grimdancer", "menace counter, put a lifelink", true, false, true)]
    [InlineData("Grimdancer", "deathtouch counter, put a lifelink", false, true, true)]
    public void Grimdancer_enters_with_two_different_counters(string name, string says, bool menace, bool deathtouch, bool lifelink)
    {
        var me = new Mind(says: says);
        var game = Open(me);
        var dancer = Buy(game, name, "{1}{B}{B}");
        Assert.Equal((menace, deathtouch, lifelink, "3/3"), (Has(game, dancer, "Menace"), Has(game, dancer, "Deathtouch"), Has(game, dancer, "Lifelink"), PT(game, dancer)));
        Assert.Equal((menace ? 1 : 0, deathtouch ? 1 : 0, lifelink ? 1 : 0), (Counters(game, dancer, "menace"), Counters(game, dancer, "deathtouch"), Counters(game, dancer, "lifelink")));
    }

    [Fact]
    public void Dakkon_Shadow_Slayer_enters_with_loyalty_for_your_lands()
    {
        var game = Open(new Mind("Foe"));
        Lay(game, "4 tapped Forest, 2 their Plains, Rock is Artifact");
        var dakkon = Buy(game, "Dakkon, Shadow Slayer", "{W}{U}{B}");
        Assert.Equal(4, Counters(game, dakkon, "loyalty"));
        var foe = Lay(game, "their Foe 2/2")[0];
        Use(game, dakkon, "exile target creature");
        Assert.Equal((1, Zone.Exile), (Counters(game, dakkon, "loyalty"), In(game, foe)));
        Next(game, P0);
        Use(game, dakkon, "surveil");
        Assert.Equal((2, 2), (Counters(game, dakkon, "loyalty"), game.Log.OfType<Scryed>().Where(x => x.Surveil && x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count)));
    }

    [Theory]
    [InlineData("Dakkon, Shadow Slayer", "hand", 0)]
    [InlineData("Dakkon, Shadow Slayer", "grave", 6)]
    public void Dakkon_Shadow_Slayer_brings_an_artifact(string name, string from, int lands)
    {
        var game = Open(new Mind("Rock"));
        Lay(game, $"{lands} tapped Forest");
        var dakkon = Cast(game, name);
        if (lands == 0)
        {
            Assert.Equal(Zone.Graveyard, In(game, dakkon));
            return;
        }
        var rock = Lay(game, $"{from} Rock is Artifact, {from} Shock")[0];
        Use(game, dakkon, "artifact card");
        Assert.Equal("Battlefield,Graveyard", Zones(game, rock, dakkon));
    }

    [Fact]
    public void Dakkon_Shadow_Slayer_brings_an_artifact_from_the_hand()
    {
        var me = new Mind("Rock");
        var game = Open(me);
        Lay(game, "7 tapped Forest");
        var dakkon = Cast(game, "Dakkon, Shadow Slayer");
        var rock = Lay(game, "hand Rock is Artifact, hand Other is Artifact, hand Mine 2/2")[0];
        Use(game, dakkon, "artifact card");
        Assert.Equal(("Battlefield,Battlefield", 1, "Rock"), (Zones(game, rock, dakkon), Counters(game, dakkon, "loyalty"), me.Seen[0].Replace("Other|", "")));
    }

    [Fact]
    public void Paradox_Zone_doubles_its_growth_each_turn()
    {
        var game = Open();
        var zone = Buy(game, "Paradox Zone", "{4}{G}");
        Assert.Equal(1, Counters(game, zone, "growth"));
        Begin(game, Step.End);
        Assert.Equal((2, "2/2 Green Blue Creature Fractal"), (Counters(game, zone, "growth"), Looks(game, Tokens(game).Single().Id).Replace("Blue Green", "Green Blue")));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(2, Counters(game, zone, "growth"));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal((4, "2/2,4/4"), (Counters(game, zone, "growth"), string.Join(",", Tokens(game).Select(x => PT(game, x.Id)).Order())));
    }

    [Fact]
    public void Soul_Echo_soaks_up_damage_while_the_opponent_allows_it()
    {
        var game = Open(new Mind(number: 3), new Mind());
        var echo = Buy(game, "Soul Echo", "{3}{W}{W}", more: true);
        Assert.Equal(3, Counters(game, echo, "echo"));
        var foe = Lay(game, "their Foe 2/2")[0];
        Hit(game, foe, P0, 1);
        Assert.Equal((19, 3), (Life(game), Counters(game, echo, "echo")));
        Next(game, P0, Step.Upkeep);
        Hit(game, foe, P0, 2);
        Assert.Equal((19, 1), (Life(game), Counters(game, echo, "echo")));
        Next(game, P1);
        Hit(game, foe, P0, 5, combat: false);
        Assert.Equal((19, 0, Zone.Battlefield), (Life(game), Counters(game, echo, "echo"), In(game, echo)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, echo));
    }

    [Fact]
    public void Soul_Echo_lets_the_damage_through_when_the_opponent_says_so_but_keeps_you_alive()
    {
        var game = Open(new Mind(number: 1), new Mind(yes: false));
        var echo = Cast(game, "Soul Echo");
        var foe = Lay(game, "their Foe 2/2")[0];
        Next(game, P0, Step.Upkeep);
        Hit(game, foe, P0, 25);
        Assert.Equal((-5, 1, false), (Life(game), Counters(game, echo, "echo"), game.State.Over));
        Dies(game, echo);
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
    }

    [Theory]
    [InlineData("Fated Firepower", "P1", 2, 4)]
    [InlineData("Fated Firepower", "P1", 0, 2)]
    [InlineData("Fated Firepower", "P0", 2, 2)]
    [InlineData("Fated Firepower", "Foe", 2, 4)]
    [InlineData("Fated Firepower", "Mine", 2, 2)]
    public void Fated_Firepower_adds_its_counters_to_your_damage(string name, string target, int x, int damage)
    {
        var game = Open(new Mind(target, number: x));
        Next(game, P1);
        var fire = Buy(game, name, $"{{{x}}}{{R}}{{R}}{{R}}", more: true);
        Assert.Equal(x, Counters(game, fire, "fire"));
        var all = Lay(game, "their Foe 2/9, Mine 2/9");
        Buy(game, "Shock", "{R}");
        Assert.Equal(damage, 40 - Life(game) - Life(game, P1) + all.Sum(x => Damage(game, x)));
        Hit(game, all[0], P0, 1);
        Assert.Equal(target == "P0" ? 17 : 19, Life(game));
    }

    [Fact]
    public void Iceberg_stores_mana_in_ice()
    {
        var game = Open(new Mind(number: 2));
        var berg = Buy(game, "Iceberg", "{2}{U}{U}", more: true);
        Assert.Equal(2, Counters(game, berg, "ice"));
        foreach (var ice in new[] { 3 })
        {
            Assert.False(Offered(game, berg, "", "ice counter on"));
            Pool(game, "{3}");
            game.Take(Abilities(game, berg).Single(x => x.Text.Contains("ice counter on")), P0);
            Settle(game);
            Assert.Equal((ice, 0), (Counters(game, berg, "ice"), game.P0().Pool.Total));
        }
        var rock = Put(game, Thing("Rock", "{3}", "Artifact"), P0, Zone.Hand);
        Buy(game, rock, "");
        Assert.Equal((Zone.Battlefield, 0, false), (In(game, rock), Counters(game, berg, "ice"), Tapped(game, berg)));
        Assert.Null(Way(game, Lay(game, "hand Rock is Artifact {1}")[0], ""));
    }

    [Fact]
    public void Lattice_Library_studies_the_first_spell_with_X_each_turn()
    {
        var game = Open(new Mind("P1;P1;P1;P1", number: 2), new Mind("P0", number: 2));
        string Fractals() => string.Join(",", Tokens(game).Select(x => PT(game, x.Id)));
        var library = Buy(game, "Lattice Library", "{2}{G}{G}", more: true);
        Assert.Equal((2, "2/2", "2/2 Green Blue Creature Fractal"), (Counters(game, library, "study"), Fractals(), Looks(game, Tokens(game)[0].Id).Replace("Blue Green", "Green Blue")));
        Cast(game, "Blaze");
        Assert.Equal("2/2", Fractals());
        Next(game, P1);
        Cast(game, "Volcanic Geyser", P1);
        Assert.Equal("2/2", Fractals());
        Cast(game, "Shock");
        Assert.Equal("2/2", Fractals());
        Cast(game, "Volcanic Geyser", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("2/2,2/2", 1), (Fractals(), game.State.Stack.Count));
        Settle(game);
        Cast(game, "Volcanic Geyser");
        Assert.Equal("2/2,2/2", Fractals());
    }

    [Fact]
    public void Sphere_of_Annihilation_takes_everything_small_in_your_upkeep()
    {
        var game = Open(new Mind(number: 2));
        var sphere = Buy(game, "Sphere of Annihilation", "{2}{B}", more: true);
        Assert.Equal(2, Counters(game, sphere, "void"));
        var all = Lay(game, "Two 2/2 Bear {1}{G}, their One 9/9 Bear {G}, their Three 1/1 Bear {2}{G}, their Rock is Artifact {1}, their Chandra is Planeswalker {1}, "
            + "grave Two 2/2 Bear {1}{G}, their grave Three 1/1 Bear {2}{G}, their grave Shock, their grave Walker is Planeswalker {2}");
        Count(game, all[4], "loyalty", 3);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, sphere));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Exile,Exile,Exile,Battlefield,Battlefield,Exile,Exile,Graveyard,Graveyard,Exile", Zones(game, [sphere, .. all]));
    }

    [Theory]
    [InlineData("Osteomancer Adept", "3 grave Shock", true)]
    [InlineData("Osteomancer Adept", "2 grave Shock", false)]
    [InlineData("Osteomancer Adept", "Gingerbread Cabin", false)]
    public void Osteomancer_Adept_lets_you_forage_for_a_creature_in_the_graveyard(string name, string also, bool may)
    {
        var game = Open();
        var adept = Buy(game, name, "{1}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Has(game, adept, "Deathtouch"));
        var mine = Lay(game, $"grave Mine 3/3 Ox {{1}}{{G}}, {also}")[0];
        Assert.Empty(Ways(game, mine, "{1}{G}"));
        Pay(game, adept, "{T}");
        Assert.Equal(may, Ways(game, mine, "{1}{G}").Any());
        if (!may)
            return;
        Assert.Empty(Ways(game, mine, "{G}"));
        game.Take(Ways(game, mine, "{1}{G}").Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0, 1, 3), (In(game, mine), game.P0().Graveyard.Count, Counters(game, mine, "finality"), game.State.All.Count(x => x.Zone == Zone.Exile)));
        Dies(game, mine);
        Assert.Equal(Zone.Exile, In(game, mine));
    }

    static List<CastSpell> Ways(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return [.. game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card)];
    }

    [Fact]
    public void Osteomancer_Adept_takes_a_Food_and_only_creatures_this_turn()
    {
        var game = Open();
        Lay(game, "their Foe 2/2");
        Cast(game, "Savor");
        var food = Tokens(game).Single().Id;
        foreach (var card in game.P0().Graveyard)
            game.MoveToZone(card, Zone.Exile);
        var adept = Put(game, "Osteomancer Adept");
        var all = Lay(game, "grave Mine 3/3 Ox {1}{G}, grave Divination");
        Pay(game, adept, "{T}");
        Assert.Empty(Ways(game, all[1], "{2}{U}"));
        game.Take(Ways(game, all[0], "{1}{G}").Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0, 1), (In(game, all[0]), Tokens(game).Count, Counters(game, all[0], "finality")));
        var later = Lay(game, "grave Later 1/1, 3 grave Shock")[0];
        Next(game, P0);
        Assert.Empty(Ways(game, later, "{1}{G}"));
    }

    [Fact]
    public void Anafenza_the_Foremost_trains_another_tapped_creature_as_she_attacks()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var anafenza = Buy(game, "Anafenza, the Foremost", "{W}{B}{G}");
        var all = Lay(game, "tapped Mine 2/2, tapped Third 2/2, Awake 2/2, their tapped Foe 2/2");
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [anafenza]);
        Assert.Equal(("Mine|Third", "1,0,0,0", 16), (me.Seen[0], string.Join(",", all.Select(x => Counters(game, x))), Life(game, P1)));
    }

    [Theory]
    [InlineData("Anafenza, the Foremost", "their Foe 2/2", Zone.Exile)]
    [InlineData("Anafenza, the Foremost", "Foe 2/2", Zone.Graveyard)]
    [InlineData("Anafenza, the Foremost", "their Rock is Artifact", Zone.Graveyard)]
    [InlineData("Anafenza, the Foremost", "their hand Foe 2/2", Zone.Exile)]
    [InlineData("Anafenza, the Foremost", "their top Foe 2/2", Zone.Exile)]
    [InlineData("Anafenza, the Foremost", "their top Shock", Zone.Graveyard)]
    [InlineData("Anafenza, the Foremost", "hand Foe 2/2", Zone.Graveyard)]
    public void Anafenza_the_Foremost_exiles_their_creatures_instead(string name, string what, Zone to)
    {
        var game = Open();
        Put(game, name);
        var it = Lay(game, what)[0];
        Dies(game, it);
        Assert.Equal(to, In(game, it));
    }

    [Theory]
    [InlineData("Anafenza, the Foremost")]
    [InlineData("Draugr Necromancer")]
    public void Anafenza_the_Foremost_and_Draugr_Necromancer_let_tokens_die(string name)
    {
        var game = Open();
        Put(game, name);
        Next(game, P1);
        Cast(game, "Raise the Alarm", P1);
        var tokens = Tokens(game, P1);
        Dies(game, tokens[0].Id);
        Assert.Equal((1, 0), (game.Log.OfType<ZoneMoved>().Count(x => x.Object == tokens[0].Id && x.To == Zone.Graveyard), game.State.All.Count(x => x.Zone == Zone.Exile)));
    }

    [Fact]
    public void Anafenza_the_Foremost_exiles_what_you_stole()
    {
        var game = Open();
        Put(game, "Anafenza, the Foremost");
        var (stolen, lent) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Mine"), P0));
        game.Emit(new ControlChanged(stolen, P0));
        game.Emit(new ControlChanged(lent, P1));
        Dies(game, stolen);
        Dies(game, lent);
        Assert.Equal("Exile,Graveyard", Zones(game, stolen, lent));
    }

    [Fact]
    public void Draugr_Necromancer_freezes_their_dead_and_casts_them_with_snow_mana()
    {
        var game = Open();
        Buy(game, "Draugr Necromancer", "{3}{B}");
        var all = Lay(game, "their Foe 2/2 Zombie {1}{W}, Mine 2/2, exiled Shock, 2 Mountain");
        Dies(game, all[0]);
        Dies(game, all[1]);
        Assert.Equal(("Exile,Graveyard", 1), (Zones(game, all[0], all[1]), Counters(game, all[0], "ice")));
        Assert.Null(Way(game, all[0], ""));
        Assert.Null(Way(game, all[2], "{R}"));
        foreach (var land in all[3..])
            game.Emit(new Tapped(land));
        var snow = Lay(game, "Snow-Covered Swamp, tapped Snow-Covered Swamp, Mountain");
        game.Take(Ways(game, all[0], "").Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0, 0), (In(game, all[0]), game.State.Object(all[0]).Controller, Counters(game, all[0], "ice")));
        Assert.True(Tapped(game, snow[0]) && Tapped(game, snow[2]));
    }

    [Fact]
    public void Draugr_Necromancer_freezes_what_an_opponent_controls_but_you_cannot_cast_your_own()
    {
        var game = Open();
        Put(game, "Draugr Necromancer");
        var (stolen, lent) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Mine"), P0));
        game.Emit(new ControlChanged(stolen, P0));
        game.Emit(new ControlChanged(lent, P1));
        Dies(game, stolen);
        Dies(game, lent);
        Assert.Equal(("Graveyard,Exile", 1), (Zones(game, stolen, lent), Counters(game, lent, "ice")));
        Assert.Empty(Ways(game, lent, "{1}{G}"));
    }

    [Theory]
    [InlineData("Ojer Taq, Deepest Foundation // Temple of Civilization", "Raise the Alarm", 6, 0)]
    [InlineData("Ojer Taq, Deepest Foundation // Temple of Civilization", "Servo Exhibition", 6, 0)]
    [InlineData("Ojer Taq, Deepest Foundation // Temple of Civilization", "Strike It Rich", 1, 0)]
    public void Ojer_Taq_Deepest_Foundation_triples_your_creature_tokens(string name, string spell, int mine, int theirs)
    {
        var game = Open();
        var ojer = Buy(game, name, "{4}{W}{W}");
        Assert.Equal(("6/6", true), (PT(game, ojer), Has(game, ojer, "Vigilance")));
        Cast(game, spell);
        Assert.Equal((mine, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal(2, Tokens(game, P1).Count);
    }

    static (Game Game, ObjectId Temple) Fallen()
    {
        var game = Open();
        var ojer = Buy(game, "Ojer Taq, Deepest Foundation // Temple of Civilization", "{4}{W}{W}");
        Dies(game, ojer);
        Assert.Equal((Zone.Battlefield, true, "Colorless Land", P0), (In(game, ojer), Tapped(game, ojer), Looks(game, ojer), game.State.Object(ojer).Controller));
        return (game, ojer);
    }

    [Theory]
    [InlineData("Temple of Civilization", 3, true)]
    [InlineData("Temple of Civilization", 2, false)]
    public void Temple_of_Civilization_becomes_Ojer_Taq_again_after_three_attackers(string name, int attackers, bool may)
    {
        var (game, temple) = Fallen();
        var army = Lay(game, "4 Mine 1/1");
        Assert.Equal((name, "W"), (game.State.Object(temple).Card.Name.Split(" // ")[^1], TapsFor(game, temple)));
        Assert.False(Offered(game, temple, "{2}{W}", "transform"));
        Fight(game, army[..attackers]);
        Assert.False(Offered(game, temple, "{2}{W}", "transform"));
        Combat(game, Step.Main2, []);
        Assert.Equal(may, Offered(game, temple, "{2}{W}", "transform"));
        if (!may)
            return;
        Pay(game, temple, "{2}{W}{T}", "transform");
        Assert.Equal("6/6 White Creature God", Looks(game, temple));
        Next(game, P0);
        Dies(game, temple);
        Assert.False(Offered(game, temple, "{2}{W}", "transform"));
    }

    [Theory]
    [InlineData("Draconic Visitor", "Servo Exhibition", 2, 0)]
    [InlineData("Draconic Visitor", "Strike It Rich", 1, 0)]
    [InlineData("Draconic Visitor", "Raise the Alarm", 0, 2)]
    public void Draconic_Visitor_turns_artifact_tokens_into_Dragons(string name, string spell, int dragons, int others)
    {
        var game = Open();
        var visitor = Buy(game, name, "{3}{R}{R}");
        Assert.Equal(("5/5", true), (PT(game, visitor), Has(game, visitor, "Flying")));
        Cast(game, spell);
        var made = Tokens(game).Where(x => Looks(game, x.Id) == "5/5 Red Creature Dragon" && Has(game, x.Id, "Flying")).ToList();
        Assert.Equal((dragons, others), (made.Count, Tokens(game).Count - made.Count));
        Assert.All(made, x => Assert.Empty(Abilities(game, x.Id)));
        Next(game, P1);
        Cast(game, "Servo Exhibition", P1);
        Assert.All(Tokens(game, P1), x => Assert.Equal("1/1 Colorless Artifact Creature Servo", Looks(game, x.Id)));
    }

    [Fact]
    public void Akki_Lavarunner_flips_when_it_hurts_an_opponent()
    {
        var game = Open();
        var akki = Put(game, "Akki Lavarunner // Tok-Tok, Volcano Born", P0, Zone.Hand);
        Buy(game, akki, "{3}{R}");
        Assert.Equal(("1/1 Red Creature Goblin Warrior", true), (Looks(game, akki), Has(game, akki, "Haste")));
        Fight(game, [akki]);
        Assert.Equal((19, "2/2 Red Creature Goblin Shaman", true), (Life(game, P1), Looks(game, akki), Now(game, akki).Supertypes.Contains("Legendary")));
    }

    static ObjectId TokTok(Game game)
    {
        var akki = Put(game, "Akki Lavarunner // Tok-Tok, Volcano Born");
        Hit(game, akki, P1, 1);
        Assert.Equal("2/2", PT(game, akki));
        return akki;
    }

    [Theory]
    [InlineData("Tok-Tok, Volcano Born", "Shock", "P1", 0, 3)]
    [InlineData("Tok-Tok, Volcano Born", "Shock", "P0", 3, 0)]
    [InlineData("Tok-Tok, Volcano Born", "Steam Blast", "", 3, 3)]
    [InlineData("Tok-Tok, Volcano Born", "a green creature", "P0", 2, 0)]
    [InlineData("Tok-Tok, Volcano Born", "a green creature", "P1", 0, 2)]
    public void Tok_Tok_Volcano_Born_adds_one_to_red_damage_to_players(string name, string spell, string target, int me, int them)
    {
        var game = Open(new Mind(target));
        var tok = TokTok(game);
        Assert.EndsWith(name, game.State.Object(tok).Card.Name);
        var foe = Lay(game, "their Foe 2/9")[0];
        var (mine, theirs) = (Life(game), Life(game, P1));
        if (spell == "a green creature")
            Hit(game, foe, target == "P0" ? P0 : P1, 2);
        else
            Cast(game, spell);
        Assert.Equal((me, them, spell == "Steam Blast" ? 2 : 0, Zone.Battlefield), (mine - Life(game), theirs - Life(game, P1), Damage(game, foe), In(game, tok)));
    }

    [Fact]
    public void Tok_Tok_Volcano_Born_is_protected_from_red()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var tok = TokTok(game);
        Lay(game, "their Foe 2/9");
        Cast(game, "Shock");
        Assert.DoesNotContain("Lavarunner", me.Seen[0]);
        Hit(game, Put(game, Creature("Ogre", 3, 3, "Ogre", "{2}{R}"), P1), tok, 3);
        Assert.Equal((Zone.Battlefield, 0), (In(game, tok), Damage(game, tok)));
    }

    [Theory]
    [InlineData("Uncivil Unrest", "counter", "3/3", false, 14)]
    [InlineData("Uncivil Unrest", "haste", "2/2", true, 18)]
    public void Uncivil_Unrest_gives_riot_and_doubles_the_damage_of_what_has_grown(string name, string says, string size, bool haste, int life)
    {
        var game = Open(new Mind(says: says));
        Buy(game, name, "{4}{R}");
        var bear = Put(game, Bear, P0, Zone.Hand);
        Buy(game, bear, "{1}{G}");
        Assert.Equal((size, haste), (PT(game, bear), Has(game, bear, "Haste")));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [bear]);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Uncivil_Unrest_doubles_damage_to_creatures_but_not_theirs_and_gives_tokens_nothing()
    {
        var game = Open();
        Put(game, "Uncivil Unrest");
        Cast(game, "Raise the Alarm");
        Assert.All(Tokens(game), x => Assert.Equal(("1/1", false), (PT(game, x.Id), Has(game, x.Id, "Haste"))));
        var all = Lay(game, "their Foe 2/9, their Other 2/9");
        var token = Tokens(game)[0].Id;
        Count(game, token, "+1/+1", 1);
        Count(game, all[1], "+1/+1", 1);
        Hit(game, token, all[0], 2);
        Hit(game, all[1], P0, 3);
        Assert.Equal((4, 17), (Damage(game, all[0]), Life(game)));
    }

    [Theory]
    [InlineData("Curse of Bloodletting", "P1", 20, 16)]
    [InlineData("Curse of Bloodletting", "P0", 16, 20)]
    public void Curse_of_Bloodletting_doubles_damage_to_the_player_it_enchants(string name, string cursed, int mine, int theirs)
    {
        var game = Open(new Mind(cursed));
        Buy(game, name, "{3}{R}{R}");
        var foe = Lay(game, "their Foe 2/9")[0];
        Hit(game, foe, cursed == "P1" ? P1 : P0, 2, combat: false);
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
        Hit(game, foe, cursed == "P1" ? P0 : P1, 2);
        Hit(game, foe, foe, 1);
        Assert.Equal((mine + theirs - 2, 1), (Life(game) + Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Phial of Galadriel", 0, 1, 2)]
    [InlineData("Phial of Galadriel", 0, 2, 3)]
    [InlineData("Phial of Galadriel", 1, 1, 1)]
    public void Phial_of_Galadriel_draws_two_into_an_empty_hand(string name, int held, int draws, int drawn)
    {
        var game = Open();
        Buy(game, name, "{3}");
        if (held > 0)
            Lay(game, "hand Shock");
        Draw(game, P0, draws);
        Draw(game, P1);
        Assert.Equal((held + drawn, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Phial of Galadriel", 5, 19)]
    [InlineData("Phial of Galadriel", 6, 13)]
    public void Phial_of_Galadriel_doubles_life_gained_when_low(string name, int life, int after)
    {
        var game = Open();
        var phial = Put(game, name);
        game.Emit(new LifeChanged(P0, life - 20, "play"));
        game.Emit(new LifeChanged(P1, life - 20, "play"));
        Cast(game, "Angel's Mercy");
        Cast(game, "Angel's Mercy", P1);
        Assert.Equal((after, life + 7, "BGRUW"), (Life(game), Life(game, P1), TapsFor(game, phial)));
    }

    [Fact]
    public void Undead_Alchemist_mills_with_Zombies_and_makes_more_of_the_creatures()
    {
        var game = Open();
        var alchemist = Buy(game, "Undead Alchemist", "{3}{U}");
        var all = Lay(game, "Bear 3/3 Bear, their top Shock, their top Foe 2/2, their top Opt, their top Other 2/2");
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [alchemist, all[0]]);
        Assert.Equal((17, "Graveyard,Exile,Graveyard,Exile", 2), (Life(game, P1), Zones(game, all[1..]), Tokens(game).Count));
        Assert.Equal("2/2 Black Creature Zombie", Looks(game, Tokens(game)[0].Id));
        Hit(game, alchemist, P1, 2, combat: false);
        Assert.Equal(15, Life(game, P1));
        var mine = Lay(game, "top Mine 2/2")[0];
        Next(game, P1);
        Cast(game, "Tome Scour", P1);
        Assert.Equal((Zone.Graveyard, 2), (In(game, mine), Tokens(game).Count));
    }

    [Fact]
    public void Ormos_Archive_Keeper_grows_when_the_library_is_empty()
    {
        var game = Open();
        var ormos = Buy(game, "Ormos, Archive Keeper", "{4}{U}{U}");
        Assert.Equal(("5/5", true), (PT(game, ormos), Has(game, ormos, "Flying")));
        Leave(game, 1);
        Draw(game, P0, 3);
        Assert.Equal((1, 10, false), (Hand(game), Counters(game, ormos), game.State.Over));
    }

    [Theory]
    [InlineData("Ormos, Archive Keeper", "hand Shock, hand Opt, hand Divination, hand Opt", true)]
    [InlineData("Ormos, Archive Keeper", "hand Shock, hand Opt, hand Shock, hand Opt", false)]
    public void Ormos_Archive_Keeper_trades_three_different_cards_for_five(string name, string held, bool may)
    {
        var game = Open(new Mind("Shock|Opt|Divination"));
        var ormos = Put(game, name);
        var cards = Lay(game, held);
        if (!may)
        {
            Assert.False(Offered(game, ormos, "{1}{U}{U}"));
            return;
        }
        Pay(game, ormos, "{1}{U}{U}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Hand", 6), (Zones(game, cards), Hand(game)));
    }

    [Fact]
    public void Soul_Scar_Mage_scars_with_noncombat_damage()
    {
        var game = Open(new Mind("Foe;Mine;P1"));
        var mage = Buy(game, "Soul-Scar Mage", "{R}");
        var all = Lay(game, "their Foe 4/6, Mine 4/4");
        Cast(game, "Shock");
        Assert.Equal((2, 0, "2/4", "2/3"), (Counters(game, all[0], "-1/-1"), Damage(game, all[0]), PT(game, all[0]), PT(game, mage)));
        Cast(game, "Shock");
        Cast(game, "Shock");
        Assert.Equal((0, 2, 18), (Counters(game, all[1], "-1/-1"), Damage(game, all[1]), Life(game, P1)));
        Next(game, P1);
        Fight(game, [all[0]], (mage, all[0]));
        Assert.Equal((2, 1), (Counters(game, all[0], "-1/-1"), Damage(game, all[0])));
        Hit(game, all[0], all[0], 1);
        Assert.Equal(2, Counters(game, all[0], "-1/-1"));
    }

    [Fact]
    public void Delaying_Shield_puts_damage_off_until_your_upkeep()
    {
        var game = Open();
        var shield = Buy(game, "Delaying Shield", "{3}{W}");
        var foe = Lay(game, "their Foe 3/3, Forest, Plains, Forest, Plains")[0];
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal((20, 4), (Life(game), Counters(game, shield, "delay")));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(4, Counters(game, shield, "delay"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((18, 0, 4), (Life(game), Counters(game, shield, "delay"), game.State.Battlefield.Count(x => x.Tapped)));
        Hit(game, foe, P1, 1);
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Notion_Thief_takes_their_extra_draws()
    {
        var game = Open();
        Next(game, P1);
        var thief = Buy(game, "Notion Thief", "{2}{U}{B}");
        Assert.Equal("3/1", PT(game, thief));
        Draw(game, P1, 2);
        Assert.Equal((2, 0, 38, 40), (Hand(game), Hand(game, P1), Library(game), Library(game, P1)));
        Draw(game, P0);
        Assert.Equal((3, 0), (Hand(game), Hand(game, P1)));
        Next(game, P1, Step.Cleanup);
        Combat(game, Step.Draw, []);
        Assert.Equal((3, 1), (Hand(game), Hand(game, P1)));
        Draw(game, P1);
        Assert.Equal((4, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Obstinate Familiar", true, 0)]
    [InlineData("Obstinate Familiar", false, 2)]
    public void Obstinate_Familiar_may_skip_your_draws(string name, bool skips, int drawn)
    {
        var game = Open(new Mind(yes: skips), new Mind(yes: skips));
        var lizard = Buy(game, name, "{R}");
        Draw(game, P0, 2);
        Draw(game, P1, 2);
        Assert.Equal(("1/1", drawn, 40 - drawn, 2), (PT(game, lizard), Hand(game), Library(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Chains of Mephistopheles", "", 1, 0, 0, 1)]
    [InlineData("Chains of Mephistopheles", "Shock", 1, 1, 1, 0)]
    [InlineData("Chains of Mephistopheles", "Shock", 2, 1, 2, 0)]
    public void Chains_of_Mephistopheles_makes_draws_cost_a_card(string name, string held, int draws, int hand, int discarded, int milled)
    {
        var game = Open();
        Buy(game, name, "{1}{B}");
        foreach (var who in new[] { P0, P1 })
        {
            var card = held == "" ? default : Put(game, held, who, Zone.Hand);
            Draw(game, who, draws);
            Assert.Equal((hand, discarded, milled), (Hand(game, who), game.Log.OfType<Discarded>().Count(x => x.Player == who), game.Log.OfType<Milled>().Count(x => x.Player == who)));
            if (held != "")
                Assert.Equal(Zone.Graveyard, In(game, card));
        }
    }

    [Fact]
    public void Chains_of_Mephistopheles_spares_the_first_card_of_the_draw_step()
    {
        var game = Open();
        Put(game, "Chains of Mephistopheles");
        var held = Lay(game, "their hand Shock")[0];
        Next(game, P1, Step.Cleanup);
        Combat(game, Step.Draw, []);
        Assert.Equal((2, 0), (Hand(game, P1), game.P1().Graveyard.Count));
        Draw(game, P1);
        Assert.Equal((2, 1), (Hand(game, P1), game.P1().Graveyard.Count));
        Assert.True(In(game, held) is Zone.Hand or Zone.Graveyard);
    }

    [Fact]
    public void Enduring_Renewal_buries_the_creatures_you_would_draw()
    {
        var game = Open();
        Buy(game, "Enduring Renewal", "{2}{W}{W}");
        var all = Lay(game, "top Mine 2/2, top Shock, hand Opt, their hand Opt");
        game.CheckStateAndTriggers();
        Assert.Equal((true, false), (game.State.Object(all[2]).IsKnownTo(P1), game.State.Object(all[3]).IsKnownTo(P0)));
        Draw(game, P0, 2);
        Assert.Equal(("Graveyard,Hand", 1), (Zones(game, all[0], all[1]), game.Log.OfType<Drew>().Count(x => x.Player == P0 && x.Card is not null)));
        var foe = Top(game, Creature("Foe"), P1);
        Draw(game, P1);
        Assert.Equal(Zone.Hand, In(game, foe));
    }

    [Fact]
    public void Enduring_Renewal_returns_your_dead()
    {
        var game = Open();
        Put(game, "Enduring Renewal");
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Dies(game, mine);
        Dies(game, foe);
        Assert.Equal("Hand,Graveyard", Zones(game, mine, foe));
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Ravenloft_Adventurer_marks_the_dead_and_cashes_in_after_a_dungeon()
    {
        var game = Open();
        var adventurer = Buy(game, "Ravenloft Adventurer", "{3}{B}");
        Assert.Equal(("3/4", P0), (PT(game, adventurer), game.State.Initiative));
        var all = Lay(game, "their Foe 2/2, their Other 2/2, Mine 2/2, exiled Opt");
        foreach (var id in all[..3])
            Dies(game, id);
        Assert.Equal(("Exile,Exile,Graveyard", 1, 1), (Zones(game, all[..3]), Counters(game, all[0], "hit"), Counters(game, all[1], "hit")));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [adventurer]);
        Assert.Equal(17, Life(game, P1));
        game.Emit(new Untapped(adventurer));
        game.Emit(new DungeonCompleted(P0, "Undercity"));
        Fight(game, [adventurer]);
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void Tomorrow_Azamis_Familiar_picks_from_the_top_three()
    {
        var me = new Mind("Divination;Opt");
        var game = Open(me);
        var familiar = Buy(game, "Tomorrow, Azami's Familiar", "{5}{U}");
        Assert.Equal("1/5", PT(game, familiar));
        var all = Lay(game, "top Opt, top Shock, top Divination, top Lava Spike");
        Draw(game, P0, 2);
        Assert.Equal(("Divination|Opt", "Divination|Lava Spike|Shock", "Forest|Forest|Opt"), (HandOf(game), me.Seen[0], me.Seen[1]));
        Assert.Equal(("Forest|Forest|Lava Spike|Shock", 42, 0), (LastOf(game, 4), Library(game), game.Log.OfType<Drew>().Count(x => x.Player == P0)));
        Leave(game, 0);
        Draw(game, P0, 2);
        Assert.Equal((2, false), (Hand(game), game.State.Over));
        Draw(game, P1);
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void Weeping_Angel_shuffles_away_what_it_fights()
    {
        var game = Open();
        var angel = Buy(game, "Weeping Angel", "{1}{U}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("2/2", true, true), (PT(game, angel), Has(game, angel, "FirstStrike"), Has(game, angel, "Vigilance")));
        var foe = Lay(game, "their Foe 5/5")[0];
        Fight(game, [angel], (foe, angel));
        Assert.Equal(("Battlefield,Library", 41, 0, true), (Zones(game, angel, foe), Library(game, P1), Damage(game, angel), game.Log.OfType<LibraryShuffled>().Any(x => x.Player == P1)));
        Next(game, P0);
        Fight(game, [angel]);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Weeping_Angel_freezes_when_an_opponent_casts_a_creature()
    {
        var game = Open(them: new Mind("P0"));
        var angel = Put(game, "Weeping Angel", P0, Zone.Hand);
        Next(game, P1);
        Buy(game, angel, "{1}{U}{B}");
        Next(game, P0);
        Cast(game, Bear);
        Assert.Contains("Creature", Now(game, angel).Types);
        Next(game, P1);
        Cast(game, "Shock", P1);
        Cast(game, Bear, P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        Assert.Equal(("Artifact", ""), (string.Join(",", Now(game, angel).Types), string.Join(",", Now(game, angel).Subtypes)));
        Settle(game);
        Next(game, P0);
        Assert.Equal("2/2 Blue Black Artifact Creature Alien Angel", Looks(game, angel).Replace("Black Blue", "Blue Black"));
    }

    [Fact]
    public void Jared_Carthalion_True_Heir_gives_the_crown_away_for_the_turn()
    {
        var game = Open();
        game.Emit(new BecameMonarch(P0));
        var jared = Buy(game, "Jared Carthalion, True Heir", "{R}{G}{W}");
        Assert.Equal(P1, game.State.Monarch);
        var bear = Put(game, Bear, P0);
        Fight(game, [bear]);
        Assert.Equal((18, P1), (Life(game, P1), game.State.Monarch));
        Hit(game, bear, jared, 2);
        Assert.Equal((2, "3/3"), (Damage(game, jared), PT(game, jared)));
        game.Emit(new CombatEnded());
        Next(game, P0);
        game.Emit(new Untapped(bear));
        Fight(game, [bear]);
        Assert.Equal(P0, game.State.Monarch);
        Hit(game, bear, jared, 4);
        Assert.Equal((0, "7/7", Zone.Battlefield), (Damage(game, jared), PT(game, jared), In(game, jared)));
    }

    [Fact]
    public void Protean_Hydra_loses_a_head_and_grows_two()
    {
        var game = Open(new Mind(number: 5));
        var hydra = Buy(game, "Protean Hydra", "{5}{G}", more: true);
        Assert.Equal("5/5", PT(game, hydra));
        Hit(game, Put(game, Bear, P1), hydra, 2);
        Assert.Equal((3, 0), (Counters(game, hydra), Damage(game, hydra)));
        Begin(game, Step.End);
        Assert.Equal(7, Counters(game, hydra));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(7, Counters(game, hydra));
        Count(game, hydra, "+1/+1", -1);
        Next(game, P0);
        Assert.Equal(6, Counters(game, hydra));
        Begin(game, Step.End);
        Assert.Equal(8, Counters(game, hydra));
    }

    [Fact]
    public void Protean_Hydra_dies_of_more_damage_than_it_has_counters()
    {
        var game = Open(new Mind(number: 2));
        var hydra = Cast(game, "Protean Hydra");
        Hit(game, Put(game, Bear, P1), hydra, 7);
        Assert.Equal(Zone.Graveyard, In(game, hydra));
    }


    [Theory]
    [InlineData("Sacrifice", "Mine 2/2 Bear {2}{B}", 3)]
    [InlineData("Sacrifice", "Mine 1/1 Bear {R}", 1)]
    public void Sacrifice_turns_a_creature_into_black_mana(string name, string food, int mana)
    {
        var me = new Mind("Mine");
        var game = Open(me);
        Assert.Null(Way(game, Put(game, name, P0, Zone.Hand), "{B}"));
        var mine = Lay(game, $"{food}, Other 1/1, Rock is Artifact {{5}}, their Foe 2/2")[0];
        Buy(game, name, "{B}", settle: false);
        Assert.Equal((Zone.Graveyard, "Mine|Other"), (In(game, mine), me.Seen[0]));
        Settle(game);
        Assert.Equal((mana, mana), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Black)));
    }

    [Fact]
    public void Desolation_of_Smaug_burns_all_but_Dragons_and_pays_for_one()
    {
        var game = Open(new Mind(says: "Red;Red;Blue;Green"));
        var all = Lay(game, "Mine 3/3, their Foe 4/4, their Dragon 2/2 Dragon");
        Buy(game, "Desolation of Smaug", "{2}{R}{R}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield", 3, 0), (Zones(game, all), Damage(game, all[1]), Damage(game, all[2])));
        var held = Lay(game, "hand Mine 2/2 Bear {2}{R}{R}, hand Wyrm 4/4 Dragon {G}{U}{R}{R}, hand Shock");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([held[1]], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, held[1]));
        Assert.Empty(game.LegalActions(P0).OfType<CastSpell>());
    }

    [Fact]
    public void Life_animates_your_lands_for_the_turn()
    {
        var game = Open();
        var all = Lay(game, "tapped Forest, tapped Mountain, their Forest, Mine 2/2");
        var late = Put(game, "Life // Death", P0, Zone.Hand);
        Buy(game, late, "{G}");
        var after = Put(game, "Plains");
        Assert.Equal(("1/1 Colorless Creature Land Forest", "1/1 Colorless Creature Land Mountain", "Colorless Land Forest", "Colorless Land Plains"),
            (Looks(game, all[0]), Looks(game, all[1]), Looks(game, all[2]), Looks(game, after)));
        Assert.Equal("G", TapsFor(game, all[0]));
        game.Emit(new Untapped(all[0]));
        game.Emit(new Untapped(all[1]));
        Fight(game, [all[0], all[1]]);
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, all[0]));
    }

    [Theory]
    [InlineData("Death", "{2}{B}{B}", 4)]
    [InlineData("Death", "{R}", 1)]
    public void Death_returns_a_creature_for_its_mana_value_in_life(string name, string cost, int life)
    {
        var me = new Mind("Mine");
        var game = Open(me);

        var all = Lay(game, $"grave Mine 2/2 Bear {cost}, grave Shock, their grave Foe 2/2, hand Life // {name}");
        Buy(game, all[3], "{1}{B}", "back");
        Assert.Equal((Zone.Battlefield, 20 - life, "Mine", Zone.Graveyard), (In(game, all[0]), Life(game), me.Seen.FirstOrDefault() ?? "Mine", In(game, all[3])));
    }

    [Fact]
    public void Choking_Vines_blocks_and_scratches_X_attackers()
    {
        var me = new Mind("Foe|Stalker", number: 2);
        var game = Open(me);
        var all = Lay(game, "their Foe 3/3, their Stalker 3/3, their Third 3/3, their Idle 1/1");
        var vines = Put(game, "Choking Vines", P0, Zone.Hand);
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
        {
            Combat(game, step, all[..3]);
            Assert.Null(Way(game, vines, "{2}{G}"));
        }
        Combat(game, Step.DeclareBlockers, all[..3]);
        Buy(game, vines, "{2}{G}", more: true);
        Assert.Equal(("Foe|Stalker|Third", "1,1,0,0"), (me.Seen[0], string.Join(",", all.Select(x => Damage(game, x)))));
        Combat(game, Step.CombatDamage, all[..3]);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Vines_of_Vastwood_shields_a_creature_from_opponents()
    {
        var game = Open(new Mind("Mine;Mine"), new Mind("Mine"));
        var mine = Lay(game, "Mine 2/2")[0];
        Buy(game, "Vines of Vastwood", "{G}");
        Assert.Equal("2/2", PT(game, mine));
        Assert.Null(Way(game, Put(game, "Murder", P1, Zone.Hand), "{1}{B}{B}", by: P1));
        Cast(game, "Giant Growth");
        Assert.Equal("5/5", PT(game, mine));
        Next(game, P1);
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Vines_of_Vastwood_kicked_grows_it_and_keeps_an_opponent_off_their_own()
    {
        var game = Open(new Mind("Foe"));
        var foe = Lay(game, "their Foe 2/2")[0];
        Buy(game, "Vines of Vastwood", "{G}{G}", more: true);
        Assert.Equal("6/6", PT(game, foe));
        Assert.Null(Way(game, Put(game, "Giant Growth", P1, Zone.Hand), "{G}", by: P1));
        Assert.NotNull(Way(game, Put(game, "Murder", P0, Zone.Hand), "{1}{B}{B}"));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Mandate_of_Peace_ends_combat_and_hushes_the_opponent()
    {
        var game = Open(them: new Mind("P0"));
        var foe = Lay(game, "their Foe 3/3")[0];
        var mandate = Put(game, "Mandate of Peace", P0, Zone.Hand);
        Next(game, P1);
        Assert.Null(Way(game, mandate, "{1}{W}"));
        Combat(game, Step.DeclareAttackers, [foe]);
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        Buy(game, mandate, "{1}{W}", settle: false);
        ResolveTop(game);
        Assert.Equal(("Exile,Exile", 0, 20), (Zones(game, mandate, bolt), game.State.Stack.Count, Life(game)));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Attacking);
        Assert.False(CanCast(game, Put(game, "Shock", P1, Zone.Hand), P1));
        Assert.True(CanCast(game, Put(game, "Shock", P0, Zone.Hand)));
        Next(game, P0);
        Assert.True(CanCast(game, Put(game, "Shock", P1, Zone.Hand), P1));
    }

    [Fact]
    public void Crystal_Spray_changes_a_color_word_on_a_permanent()
    {
        var them = new Mind("P0");
        var game = Open(new Mind("White Knight", says: "red"), them);
        var knight = Lay(game, "White Knight")[0];
        Buy(game, "Crystal Spray", "{2}{U}");
        Assert.Equal(1, Hand(game));
        Cast(game, "Shock", P1);
        Assert.Equal(("P0|P1", 18), (them.Seen[0], Life(game)));
        var murder = Put(game, "Murder", P1, Zone.Hand);
        Assert.NotNull(Way(game, murder, "{1}{B}{B}", by: P1));
        Next(game, P1);
        Assert.Null(Way(game, murder, "{1}{B}{B}", by: P1));
    }

    [Theory]
    [InlineData("Crystal Spray", "Forest", "island", "U")]
    [InlineData("Crystal Spray", "Forest", "mountain", "R")]
    public void Crystal_Spray_changes_a_basic_land_type(string name, string land, string says, string mana)
    {
        var game = Open(new Mind(land, says: says));
        var it = Lay(game, "tapped " + land)[0];
        Buy(game, name, "{2}{U}");
        Assert.Equal(mana, TapsFor(game, it));
        Next(game, P1);
        Assert.Equal("G", TapsFor(game, it));
    }

    [Fact]
    public void Crystal_Spray_changes_the_text_of_a_spell()
    {
        var game = Open(new Mind("Doom Blade", says: "green"), new Mind("Mine"));
        var mine = Lay(game, "Mine 2/2, Other 3/3 Zombie {2}{B}")[0];
        var blade = Cast(game, "Doom Blade", P1, settle: false);
        Buy(game, "Crystal Spray", "{2}{U}");
        Assert.Equal(("Battlefield,Graveyard", 1), (Zones(game, mine, blade), Hand(game)));
    }

    [Fact]
    public void Corpse_Dance_raises_the_top_creature_for_a_turn()
    {
        var game = Open(new Mind(no: "buyback"));
        var all = Lay(game, "grave First 1/1, grave Mine 3/3, grave Shock, their grave Foe 2/2");
        var dance = Buy(game, "Corpse Dance", "{2}{B}");
        Assert.Equal(("Graveyard,Battlefield,Graveyard,Graveyard", true, Zone.Graveyard), (Zones(game, all), Has(game, all[1], "Haste"), In(game, dance)));
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Exile,Graveyard,Graveyard", Zones(game, all));
    }

    [Fact]
    public void Corpse_Dance_comes_back_for_its_buyback()
    {
        var game = Open();
        var mine = Lay(game, "grave Mine 3/3")[0];
        var dance = Buy(game, "Corpse Dance", "{2}{B}{2}", more: true);
        Assert.Equal("Battlefield,Hand", Zones(game, mine, dance));
    }

    [Theory]
    [InlineData("Erratic Mutation", "their Foe 2/4", "5/1")]
    [InlineData("Erratic Mutation", "Foe 2/3", "dead")]
    public void Erratic_Mutation_reveals_until_a_nonland_card(string name, string target, string size)
    {
        var game = Open(new Mind("Foe"));
        var all = Lay(game, $"{target}, top Opt, top Divination, top Mountain, top Mountain");
        Buy(game, name, "{2}{U}");
        Assert.Equal(size, In(game, all[0]) == Zone.Graveyard ? "dead" : PT(game, all[0]));
        Assert.Equal(("Divination|Mountain|Mountain", all[1], 3), (LastOf(game, 3), game.P0().Library[0], game.Log.OfType<Revealed>().Where(x => x.To is null).SelectMany(x => x.Objects).Distinct().Count()));
        Next(game, P1);
        Assert.Equal(size == "dead" ? "dead" : "2/4", size == "dead" ? "dead" : PT(game, all[0]));
    }

    [Fact]
    public void Hurkyls_Recall_returns_the_artifacts_a_player_owns()
    {
        var game = Open(new Mind("P1"));
        var all = Lay(game, "their Rock is Artifact, their Golem is Artifact-Creature, their Foe 2/2, Mine is Artifact, their Stolen is Artifact, Lent is Artifact");
        game.Emit(new ControlChanged(all[4], P0));
        game.Emit(new ControlChanged(all[5], P1));
        Buy(game, "Hurkyl's Recall", "{1}{U}");
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield,Hand,Battlefield", 3), (Zones(game, all), Hand(game, P1)));
    }

    [Fact]
    public void Narrow_Escape_saves_a_permanent_of_yours()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, tapped Forest, their Foe 2/2, Third 1/1");
        Buy(game, "Narrow Escape", "{2}{W}");
        Assert.Equal((Zone.Hand, 24, "Forest|Mine|Third"), (In(game, all[0]), Life(game), me.Seen[0]));
    }

    [Fact]
    public void Narrow_Escape_returns_a_borrowed_permanent_to_its_owner()
    {
        var game = Open(new Mind("Foe"));
        var foe = Lay(game, "their Foe 2/2")[0];
        game.Emit(new ControlChanged(foe, P0));
        Buy(game, "Narrow Escape", "{2}{W}");
        Assert.Equal((0, 1, 24), (Hand(game), Hand(game, P1), Life(game)));
    }

    [Fact]
    public void Persist_raises_a_nonlegendary_creature_a_little_smaller()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var all = Lay(game, "grave Mine 3/3, grave Other 2/2, grave Shock, grave Umaro; Raging Yeti, their grave Foe 2/2");
        Buy(game, "Persist", "{1}{B}");
        Assert.Equal((Zone.Battlefield, 1, "2/2", "Mine|Other"), (In(game, all[0]), Counters(game, all[0], "-1/-1"), PT(game, all[0]), me.Seen[0]));
    }

    [Fact]
    public void Champions_Victory_sends_an_attacker_home()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var all = Lay(game, "their Foe 3/3, their Other 2/2, their Idle 1/1, Mine 2/2");
        var victory = Put(game, "Champion's Victory", P0, Zone.Hand);
        Combat(game, Step.DeclareAttackers, [all[3]]);
        Assert.Null(Way(game, victory, "{U}"));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Combat(game, Step.BeginCombat, all[..2]);
        Assert.Null(Way(game, victory, "{U}"));
        Combat(game, Step.DeclareAttackers, all[..2]);
        Buy(game, victory, "{U}");
        Assert.Equal(("Foe|Other", Zone.Hand), (me.Seen[0], In(game, all[0])));
        Combat(game, Step.DeclareBlockers, all[..2]);
        Assert.Null(Way(game, Put(game, "Champion's Victory", P0, Zone.Hand), "{U}"));
    }

    [Theory]
    [InlineData("Erratic Explosion", "P1", 17, 0)]
    [InlineData("Erratic Explosion", "Foe", 20, 3)]
    public void Erratic_Explosion_deals_the_mana_value_revealed(string name, string target, int life, int damage)
    {
        var game = Open(new Mind(target));
        var all = Lay(game, "their Foe 2/9, top Divination, top Mountain, top Mountain");
        Buy(game, name, "{2}{R}");
        Assert.Equal((life, damage, "Divination|Mountain|Mountain"), (Life(game, P1), Damage(game, all[0]), LastOf(game, 3)));
    }

    [Theory]
    [InlineData("Pull from Eternity", "Foe")]
    [InlineData("Pull from Eternity", "Shock")]
    public void Pull_from_Eternity_buries_a_face_up_exiled_card(string name, string target)
    {
        var me = new Mind(target);
        var game = Open(me);
        var all = Lay(game, "their exiled Foe 2/2, exiled Shock, exiled Hidden 2/2, grave Opt");
        game.Emit(new TurnedFace(all[2], true));
        Buy(game, name, "{W}");
        Assert.Equal(("Foe|Shock", target == "Foe" ? "Graveyard,Exile,Exile" : "Exile,Graveyard,Exile"), (me.Seen[0], Zones(game, all[..3])));
        Assert.Equal(target == "Foe" ? 1 : 0, game.P1().Graveyard.Count);
    }

    [Fact]
    public void Call_Forth_the_Tempest_cascades_twice_and_counts_the_other_spells()
    {
        var game = Open();
        Cast(game, "Thraben Inspector");
        var all = Lay(game, "their Foe 2/9, their Other 2/2, Mine 2/2, top Third 1/1 Bear {2}{G}, top Forest, top Second 1/1 Bear {1}{G}, top Big 9/9 Bear {8}, top Mountain");
        Buy(game, "Call Forth the Tempest", "{5}{R}{R}{R}", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(3, game.State.Stack.Count);
        Settle(game);
        Assert.Equal(("Battlefield,Library,Battlefield,Library,Library", "Big|Forest|Mountain"), (Zones(game, all[3..]), LastOf(game, 3)));
        Assert.Equal((6, Zone.Graveyard, 0, 20), (Damage(game, all[0]), In(game, all[1]), Damage(game, all[2]), Life(game, P1)));
    }

    [Fact]
    public void Praetors_Counsel_returns_the_whole_graveyard_and_lifts_the_hand_limit()
    {
        var game = Open();
        Lay(game, "9 grave Shock, grave Forest, their grave Opt");
        var counsel = Buy(game, "Praetor's Counsel", "{5}{G}{G}{G}");
        Assert.Equal((10, 0, 1, Zone.Exile), (Hand(game), game.P0().Graveyard.Count, game.P1().Graveyard.Count, In(game, counsel)));
        Lay(game, "9 their hand Shock");
        Next(game, P1);
        Next(game, P0);
        Next(game, P1);
        Assert.Equal((10, 7), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Great Intelligence's Plan", "discard", 1, 5)]
    [InlineData("Great Intelligence's Plan", "cast", 4, 3)]
    public void Great_Intelligences_Plan_gives_a_villainous_choice(string name, string choice, int theirs, int mine)
    {
        var me = new Mind("P1;Grave Titan");
        var game = Open(me, new Mind(says: choice));
        var all = Lay(game, "4 their hand Shock, hand Grave Titan, hand Forest");
        Buy(game, name, "{4}{U}{B}");
        Assert.Equal((theirs, mine + (choice == "cast" ? 1 : 0), choice == "cast" ? Zone.Battlefield : Zone.Hand), (Hand(game, P1), Hand(game), In(game, all[4])));
    }

    [Theory]
    [InlineData("Agonizing Remorse", "Shock")]
    [InlineData("Agonizing Remorse", "Mountain")]
    public void Agonizing_Remorse_exiles_from_hand_or_graveyard(string name, string target)
    {
        var me = new Mind($"P1;{target}", says: target == "Shock" ? "hand" : "graveyard");
        var game = Open(me);
        var all = Lay(game, "their hand Shock, their hand Forest, their grave Mountain, their grave Opt, their Foe 2/2, grave Divination");
        Buy(game, name, "{1}{B}");
        Assert.Equal((Zone.Exile, 1, 19, 20, target == "Shock" ? "Shock" : "Mountain|Opt"), (In(game, all[target == "Shock" ? 0 : 2]), game.State.All.Count(x => x.Zone == Zone.Exile), Life(game), Life(game, P1), me.Seen[^1]));
        Assert.True(game.State.Object(all[1]).IsKnownTo(P0));
    }

    [Theory]
    [InlineData("Agonizing Remorse", "their hand Forest, their grave Opt", "Hand,Exile")]
    [InlineData("Agonizing Remorse", "their hand Shock, their hand Forest", "Exile,Hand")]
    [InlineData("Agonizing Remorse", "their hand Forest, their hand Island", "Hand,Hand")]
    public void Agonizing_Remorse_takes_what_there_is(string name, string held, string zones)
    {
        foreach (var second in new[] { false, true })
        {
            var game = Open(new Mind("P1", says: second ? "graveyard" : ""));
            var all = Lay(game, held);
            Buy(game, name, "{1}{B}");
            Assert.Equal((zones, 19), (Zones(game, all), Life(game)));
        }
    }

    [Theory]
    [InlineData("Abundant Harvest", "nonland", "Shock", "Forest|Mountain")]
    [InlineData("Abundant Harvest", "land", "Mountain", "")]
    public void Abundant_Harvest_finds_the_kind_you_chose(string name, string kind, string found, string bottom)
    {
        var me = new Mind(says: kind == "land" ? "land" : "nonland");
        var game = Open(me);
        var all = Lay(game, "top Opt, top Shock, top Forest, top Mountain");
        if (kind == "land")
            all = [.. all, Top(game, "Divination")];
        Buy(game, name, "{G}");
        Assert.Equal((found, kind == "land" ? "Divination" : bottom), (HandOf(game), LastOf(game, kind == "land" ? 1 : 2)));
        Assert.Equal(kind == "land" ? "Forest" : "Opt", Names(game, game.P0().Library.Take(1)));
    }

    [Fact]
    public void Aunties_Sentence_takes_a_nonland_permanent_card()
    {
        var me = new Mind("P1;Foe", "nonland permanent");
        var game = Open(me);
        var all = Lay(game, "their hand Foe 2/2, their hand Shock, their hand Forest, their hand Rock is Artifact");
        Buy(game, "Auntie's Sentence", "{1}{B}");
        Assert.Equal(("Graveyard,Hand,Hand,Hand", "Foe|Rock", true), (Zones(game, all), me.Seen[^1], game.State.Object(all[1]).IsKnownTo(P0)));
    }

    [Fact]
    public void Aunties_Sentence_shrinks_a_creature()
    {
        var game = Open(new Mind("Foe", "-2/-2"));
        var foe = Lay(game, "their Foe 3/3")[0];
        Buy(game, "Auntie's Sentence", "{1}{B}");
        Assert.Equal("1/1", PT(game, foe));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Eunuchs_Intrigues_leaves_one_blocker_of_their_choice()
    {
        var them = new Mind("Foe");
        var game = Open(them: them);
        var all = Lay(game, "Mine 2/2, their Foe 1/4, their Other 1/4");
        Buy(game, "Eunuchs' Intrigues", "{2}{R}");
        Assert.Equal("Foe|Other", them.Seen[0]);
        Fight(game, [all[0]], (all[2], all[0]));
        Assert.Equal((18, 0), (Life(game, P1), Damage(game, all[2])));
        game.Emit(new Untapped(all[0]));
        Fight(game, [all[0]], (all[1], all[0]));
        Assert.Equal((18, 2), (Life(game, P1), Damage(game, all[1])));
        Next(game, P0);
        Fight(game, [all[0]], (all[2], all[0]));
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("Nissa's Pilgrimage", "grave Shock", 1)]
    [InlineData("Nissa's Pilgrimage", "grave Shock, grave Opt", 2)]
    [InlineData("Nissa's Pilgrimage", "grave Shock, their grave Opt", 1)]
    public void Nissas_Pilgrimage_finds_Forests(string name, string graveyard, int held)
    {
        var me = new Mind();
        var game = Open(me);
        Lay(game, graveyard + ", top Plains, top Snow-Covered Forest");
        Buy(game, name, "{2}{G}");
        var land = game.State.Battlefield.Single();
        Assert.Equal((true, held, 41 - held), (land.Tapped, Hand(game), Library(game)));
        Assert.All(game.P0().Hand, x => Assert.Contains("Forest", game.State.Object(x).Card.Name));
        Assert.DoesNotContain("Plains", me.Seen[0]);
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0 && x.EffectOf is not null);
    }

    [Theory]
    [InlineData("Flow State", "", "Opt", "Divination|Shock")]
    [InlineData("Flow State", "grave Firebolt", "Opt", "Divination|Shock")]
    [InlineData("Flow State", "grave Firebolt, grave Shock", "Opt|Shock", "Divination")]
    [InlineData("Flow State", "grave Firebolt, their grave Shock", "Opt", "Divination|Shock")]
    public void Flow_State_keeps_two_with_both_kinds_in_the_graveyard(string name, string graveyard, string kept, string bottom)
    {
        var game = Open(new Mind(kept));
        Lay(game, (graveyard == "" ? "" : graveyard + ", ") + "top Divination, top Shock, top Opt");
        Buy(game, name, "{1}{U}");
        Assert.Equal((kept, bottom, 43 - kept.Split('|').Length), (HandOf(game), LastOf(game, bottom.Split('|').Length), Library(game)));
    }

    [Theory]
    [InlineData("Starfall Invocation", true, "Foe", "Graveyard,Battlefield,Graveyard", 1)]
    [InlineData("Starfall Invocation", false, "", "Graveyard,Graveyard,Graveyard", 0)]
    public void Starfall_Invocation_kills_all_and_for_a_gift_returns_one(string name, bool gift, string pick, string zones, int drawn)
    {
        var me = new Mind(pick, no: gift ? null : "gift");
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, their Foe 3/3, grave Old 4/4, Rock is Artifact");
        Buy(game, name, "{3}{W}{W}");
        Assert.Equal((zones, drawn, 0, Zone.Battlefield), (Zones(game, all[..3]), Hand(game, P1), Hand(game), In(game, all[3])));
        if (gift)
            Assert.Equal((P0, "Foe|Mine"), (game.State.Object(all[1]).Controller, me.Seen[0]));
    }

    [Theory]
    [InlineData("Dewdrop Cure", false, "Battlefield,Battlefield,Graveyard", 0)]
    [InlineData("Dewdrop Cure", true, "Battlefield,Battlefield,Battlefield", 1)]
    public void Dewdrop_Cure_returns_two_or_for_a_gift_three(string name, bool gift, string zones, int drawn)
    {
        var me = new Mind(gift ? "One|Two|Three" : "One|Two", no: gift ? null : "gift");
        var game = Open(me);
        var all = Lay(game, "grave One 1/1 Bear {G}, grave Two 2/2, grave Three 2/2 Bear {2}, grave Big 3/3 Bear {3}, grave Shock, their grave Foe 2/2");
        Buy(game, name, "{2}{W}");
        Assert.Equal((zones, drawn, "One|Three|Two"), (Zones(game, all[..3]), Hand(game, P1), me.Seen[0]));
    }

    [Theory]
    [InlineData("Into the Flood Maw", false, "Foe", "Foe|Golem", 0)]
    [InlineData("Into the Flood Maw", true, "Rock", "Foe|Golem|Rock", 1)]
    public void Into_the_Flood_Maw_returns_a_creature_or_for_a_gift_any_nonland(string name, bool gift, string target, string offered, int fish)
    {
        var me = new Mind(target, no: gift ? null : "gift");
        var game = Open(me);
        var all = Lay(game, "their Foe 2/2, their Rock is Artifact, their Golem is Artifact-Creature, their Forest, Mine 2/2");
        Buy(game, name, "{U}");
        Assert.Equal((Zone.Hand, offered, fish), (In(game, all[gift ? 1 : 0]), me.Seen[0], Tokens(game, P1).Count));
        if (gift)
            Assert.Equal(("1/1 Blue Creature Fish", true), (Looks(game, Tokens(game, P1)[0].Id), Tapped(game, Tokens(game, P1)[0].Id)));
    }

    [Theory]
    [InlineData("Behind the Mask", "Rock is Artifact", false, "4/3 Colorless Artifact Creature")]
    [InlineData("Behind the Mask", "Rock is Artifact", true, "1/1 Colorless Artifact Creature")]
    [InlineData("Behind the Mask", "their Rock 6/6 Ox {4}{G}", true, "1/1 Green Artifact Creature Ox")]
    public void Behind_the_Mask_reshapes_an_artifact_or_creature(string name, string target, bool evidence, string looks)
    {
        var game = Open(new Mind("Rock", yes: evidence));
        var all = Lay(game, $"{target}, grave Big 1/1 Bear {{4}}{{G}}, grave Small 1/1 Bear {{G}}, Third 2/2");
        var before = Looks(game, all[0]);

        Buy(game, name, "{U}");
        Assert.Equal((looks, evidence ? "Exile,Exile" : "Graveyard,Graveyard", "2/2"), (Looks(game, all[0]), Zones(game, all[1], all[2]), PT(game, all[3])));
        Next(game, P1);
        Assert.Equal(before, Looks(game, all[0]));
    }

    [Theory]
    [InlineData("Cruelclaw's Heist", true)]
    [InlineData("Cruelclaw's Heist", false)]
    public void Cruelclaws_Heist_exiles_a_card_and_for_a_gift_lends_it(string name, bool gift)
    {
        var me = new Mind("P1;Divination", no: gift ? null : "gift");
        var game = Open(me);
        var all = Lay(game, "their hand Divination, their hand Forest, their hand Shock");
        Buy(game, name, "{B}{B}");
        Assert.Equal((Zone.Exile, gift ? 3 : 2, "Divination|Shock", true), (In(game, all[0]), Hand(game, P1), me.Seen[^1], game.State.Object(all[1]).IsKnownTo(P0)));
        Next(game, P1);
        Next(game, P0);
        Assert.Empty(Ways(game, all[0], "{R}{R}"));
        Assert.Equal(gift ? 1 : 0, Ways(game, all[0], "{R}{R}{R}").Count);
        if (!gift)
            return;
        game.Take(Ways(game, all[0], "{R}{R}{R}").Single(), P0);
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Perch_Protection_hides_everything_for_an_extra_turn()
    {
        var them = new Mind();
        var game = Open(them: them);
        var all = Lay(game, "Mine 2/2, tapped Forest, their Foe 2/2");
        var perch = Buy(game, "Perch Protection", "{4}{W}{W}");
        Assert.Equal((Zone.Exile, P1), (In(game, perch), Assert.Single(game.ExtraTurns)));
        var birds = game.State.All.Where(x => x.IsToken).ToList();
        Assert.Equal((4, true, false), (birds.Count, birds.All(x => x.PhasedOut) && game.State.Object(all[0]).PhasedOut && game.State.Object(all[1]).PhasedOut, game.State.Object(all[2]).PhasedOut));
        Next(game, P1);
        Hit(game, all[2], P0, 5);
        Cast(game, "Blood Tithe", P1);
        Cast(game, "Angel's Mercy");
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        them.Aim("Foe");
        Cast(game, "Shock", P1);
        Assert.Equal("Foe|P1", them.Seen[^1]);
        all[2] = Lay(game, "their Foe 2/2")[0];
        Next(game, P0, Step.Cleanup);
        Combat(game, Step.Untap, []);
        Assert.Equal((4, "2/2 Blue Creature Bird", false), (Tokens(game).Count(x => !x.PhasedOut && Has(game, x.Id, "Flying")), Looks(game, Tokens(game)[0].Id), game.State.Object(all[0]).PhasedOut));
        Hit(game, all[2], P0, 5);
        Assert.Equal(15, Life(game));
    }

    [Fact]
    public void Perch_Protection_without_a_gift_is_four_Birds()
    {
        var game = Open(new Mind(no: "gift"));
        Lay(game, "their Foe 2/2");
        var perch = Buy(game, "Perch Protection", "{4}{W}{W}");
        Assert.Equal((Zone.Exile, 0, 4, false), (In(game, perch), game.ExtraTurns.Count, Tokens(game).Count, Tokens(game).Any(x => x.PhasedOut)));
        Hit(game, game.State.Battlefield.First(x => x.Controller == P1).Id, P0, 2);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData("Advice from the Fae", "{U}{U}{U}", "2 Mine 1/1, their Foe 1/1", "Lava Spike|Opt", 3)]
    [InlineData("Advice from the Fae", "{2}{U}{U}", "Mine 1/1, their Foe 1/1", "Opt", 4)]
    [InlineData("Advice from the Fae", "{6}", "Mine 1/1", "Lava Spike|Opt", 3)]
    [InlineData("Advice from the Fae", "{4}{U}", "their Foe 1/1", "Opt", 4)]
    public void Advice_from_the_Fae_keeps_two_with_the_most_creatures(string name, string cost, string board, string kept, int bottom)
    {
        var me = new Mind(kept);
        var game = Open(me);
        Lay(game, board + ", top Shock, top Divination, top Opt, top Lava Spike, top Firebolt");
        Buy(game, name, cost);
        Assert.Equal((kept, bottom, "Divination|Firebolt|Lava Spike|Opt|Shock", false), (HandOf(game), LastOf(game, bottom).Split('|').Count(x => x != "Forest"), me.Seen[0], game.State.Object(game.P0().Library[0]).Card.Name != "Forest"));
    }

    [Theory]
    [InlineData("Roku's Mastery", 3, 0)]
    [InlineData("Roku's Mastery", 4, 2)]
    public void Rokus_Mastery_burns_for_X_and_scries_at_four(string name, int x, int scried)
    {
        var game = Open(new Mind("Foe", number: x));
        var foe = Lay(game, "their Foe 2/9")[0];
        Buy(game, name, $"{{{x}}}{{R}}{{R}}", more: true);
        Assert.Equal((x, scried), (Damage(game, foe), Scried(game)));
    }

    [Theory]
    [InlineData("Turntimber Symbiosis", "Small", "4/4", 3)]
    [InlineData("Turntimber Symbiosis", "Big", "5/5", 0)]
    [InlineData("Turntimber Symbiosis", "-", "", 0)]
    public void Turntimber_Symbiosis_plants_a_creature_from_the_top_seven(string name, string pick, string size, int counters)
    {
        var me = new Mind(pick, yes: pick != "-");
        var game = Open(me);
        var all = Lay(game, "top Deep 9/9, top Small 1/1 Bear {2}{G}, top Big 5/5 Bear {3}{G}, 4 top Shock, top Opt");
        Buy(game, $"{name} // Turntimber, Serpentine Wood", "{4}{G}{G}{G}");
        if (pick == "-")
            Assert.Empty(game.State.Battlefield);
        else
        {
            var it = all[pick == "Small" ? 1 : 2];
            Assert.Equal((Zone.Battlefield, size, counters, "Big|Small"), (In(game, it), PT(game, it), Counters(game, it), me.Seen[0]));
        }
        Assert.Equal((all[0], pick == "-" ? 7 : 6), (game.P0().Library[0], game.P0().Library.TakeLast(7).Count(x => all.Contains(x))));
    }

    [Theory]
    [InlineData("Turntimber, Serpentine Wood", true, 17)]
    [InlineData("Turntimber, Serpentine Wood", false, 20)]
    public void Turntimber_Serpentine_Wood_enters_tapped_unless_you_pay_3_life(string name, bool pays, int life)
    {
        var game = Open(new Mind(yes: pays));
        var land = Put(game, $"Turntimber Symbiosis // {name}", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, !pays, life, "G"), (In(game, land), Tapped(game, land), Life(game), TapsFor(game, land)));
    }

    [Theory]
    [InlineData("Cosmic Rebirth", "{2}{G}", true, Zone.Battlefield)]
    [InlineData("Cosmic Rebirth", "{2}{G}", false, Zone.Hand)]
    [InlineData("Cosmic Rebirth", "{3}{G}", true, Zone.Hand)]
    public void Cosmic_Rebirth_returns_a_permanent_card(string name, string cost, bool yes, Zone to)
    {
        var me = new Mind("Mine", yes: yes);
        var game = Open(me);
        var all = Lay(game, $"grave Mine 2/2 Bear {cost}, grave Shock, grave Forest, their grave Foe 2/2");
        Buy(game, name, "{1}{G}{W}");
        Assert.Equal((to, 23, "Forest|Mine"), (In(game, all[0]), Life(game), me.Seen[0]));
    }

    [Theory]
    [InlineData("Reverent Silence", "tapped Forest", true)]
    [InlineData("Reverent Silence", "tapped Mountain, their Forest", false)]
    public void Reverent_Silence_is_free_for_six_life_to_them(string name, string board, bool free)
    {
        var game = Open();
        var all = Lay(game, "Glorious Anthem, their Glorious Anthem, Mine 2/2, " + board);
        var silence = Put(game, name, P0, Zone.Hand);
        Assert.Equal(free, Way(game, silence, "", "alt") is not null);
        if (free)
            Buy(game, silence, "", "alt");
        else
            Buy(game, silence, "{3}{G}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", 20, free ? 26 : 20), (Zones(game, all[..3]), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Mind Swords", "tapped Swamp, Mine 2/2", true)]
    [InlineData("Mind Swords", "tapped Swamp, their Foe 2/2", false)]
    [InlineData("Mind Swords", "tapped Forest, Mine 2/2", false)]
    public void Mind_Swords_may_cost_a_creature(string name, string board, bool free)
    {
        var game = Open(new Mind("Opt|Shock"), new Mind("Shock|Opt"));
        var all = Lay(game, "hand Opt, hand Shock, hand Divination, their hand Shock, their hand Forest, their hand Opt, " + board);
        var swords = Put(game, name, P0, Zone.Hand);
        Assert.Equal(free, Way(game, swords, "", "alt") is not null);
        Buy(game, swords, free ? "" : "{1}{B}", free ? "alt" : "");
        Assert.Equal(("Exile,Exile,Hand,Exile,Hand,Exile", free ? Zone.Graveyard : Zone.Battlefield), (Zones(game, all[..6]), In(game, all[^1])));
    }

    [Theory]
    [InlineData("Angelic Favor", "tapped Plains, Mine 2/2", true)]
    [InlineData("Angelic Favor", "tapped Plains, tapped Mine 2/2", false)]
    [InlineData("Angelic Favor", "tapped Forest, Mine 2/2", false)]
    public void Angelic_Favor_may_cost_a_tapped_creature(string name, string board, bool free)
    {
        var game = Open();
        var all = Lay(game, board);
        var favor = Put(game, name, P0, Zone.Hand);
        Assert.Null(Way(game, favor, "{3}{W}"));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(free, Way(game, favor, "", "alt") is not null);
        Buy(game, favor, free ? "" : "{3}{W}", free ? "alt" : "");
        var angel = Tokens(game).Single().Id;
        Assert.Equal(("4/4 White Creature Angel", true), (Looks(game, angel), Has(game, angel, "Flying")));
        if (free)
            Assert.True(Tapped(game, all[1]));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Roar of Jukai", "tapped Forest", "4/4", "5/5", "2/2")]
    [InlineData("Roar of Jukai", "tapped Mountain", "2/2", "3/3", "2/2")]
    public void Roar_of_Jukai_grows_each_blocked_creature(string name, string land, string blocked, string second, string unblocked)
    {
        var game = Open();
        var all = Lay(game, $"Mine 2/2, Third 3/3, Free 2/2, their Foe 0/9, their Other 0/9, {land}");
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, all[..3], (all[3], all[0]), (all[4], all[1]));
        Buy(game, name, "{2}{G}");
        Assert.Equal((blocked, second, unblocked, "0/9"), (PT(game, all[0]), PT(game, all[1]), PT(game, all[2]), PT(game, all[3])));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, all[0]));
    }

    [Fact]
    public void Roar_of_Jukai_is_spliced_for_5_life_to_the_opponent()
    {
        var game = Open();
        var all = Lay(game, "Mine 2/2, their Foe 0/9, tapped Forest");
        var roar = Put(game, "Roar of Jukai", P0, Zone.Hand);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, all[..1], (all[1], all[0]));
        Buy(game, "Reach Through Mists", "{U}");
        Assert.Equal((Zone.Hand, "4/4", 25, 20, 2), (In(game, roar), PT(game, all[0]), Life(game, P1), Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("Flames of the Raze-Boar", "Mine 4/4", "4,2,2")]
    [InlineData("Flames of the Raze-Boar", "Mine 3/9", "4,0,0")]
    public void Flames_of_the_Raze_Boar_spreads_with_a_strong_creature(string name, string mine, string damage)
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var all = Lay(game, $"their Foe 2/9, their Other 2/9, their Third 4/9, {mine}");
        Buy(game, name, "{5}{R}");
        Assert.Equal(("Foe|Other|Third", damage, 0), (me.Seen[0], string.Join(",", all[..3].Select(x => Damage(game, x))), Damage(game, all[3])));
    }

    [Theory]
    [InlineData("Lofty Denial", "Mine 2/2", 1, true)]
    [InlineData("Lofty Denial", "Mine 2/2", 0, false)]
    [InlineData("Lofty Denial", "Wind Drake", 3, false)]
    [InlineData("Lofty Denial", "Wind Drake", 4, true)]
    [InlineData("Lofty Denial", "their Wind Drake", 1, true)]
    public void Lofty_Denial_asks_for_more_with_a_flier(string name, string board, int mana, bool resolves)
    {
        var game = Open(new Mind("Angel's Mercy"));
        Lay(game, board);
        Cast(game, "Angel's Mercy", P1, settle: false);
        Buy(game, name, "{1}{U}", settle: false);
        Pool(game, $"{{{mana}}}", P1);
        Settle(game);
        Assert.Equal((resolves ? 27 : 20, 0), (Life(game, P1), resolves ? game.P1().Pool.Total : 0));
    }

    [Theory]
    [InlineData("Seedtime", "Opt", 1)]
    [InlineData("Seedtime", "Shock", 0)]
    [InlineData("Seedtime", "mine", 0)]
    public void Seedtime_rewards_their_blue_spell_in_your_turn(string name, string spell, int turns)
    {
        var game = Open();
        var seedtime = Put(game, name, P0, Zone.Hand);
        Cast(game, spell == "mine" ? "Opt" : spell, spell == "mine" ? P0 : P1);
        Buy(game, seedtime, "{1}{G}");
        Assert.Equal((turns, turns), (game.ExtraTurns.Count, game.ExtraTurns.Count(x => x == P0)));
        Next(game, P1);
        Assert.Null(Way(game, Put(game, name, P0, Zone.Hand), "{1}{G}"));
    }

    [Theory]
    [InlineData("Refraction Trap", "Shock", true)]
    [InlineData("Refraction Trap", "Reach Through Mists", false)]
    [InlineData("Refraction Trap", "mine", false)]
    public void Refraction_Trap_is_cheap_after_a_red_spell_of_theirs(string name, string spell, bool cheap)
    {
        var game = Open(new Mind(spell == "mine" ? "P1;P1;Foe" : "P1;Foe"), new Mind("P0"));
        var all = Lay(game, "their Foe 5/5, their Other 2/2, Mine 2/2");
        Cast(game, spell == "mine" ? "Lava Spike" : spell, spell == "mine" ? P0 : P1);
        var (mine, theirs) = (Life(game), Life(game, P1));
        var trap = Put(game, name, P0, Zone.Hand);
        Assert.Equal(cheap, Way(game, trap, "{W}", "alt") is not null);
        Buy(game, trap, cheap ? "{W}" : "{3}{W}", cheap ? "alt" : "");
        Hit(game, all[1], P0, 1);
        Assert.Equal((mine - 1, theirs), (Life(game), Life(game, P1)));
        Hit(game, all[0], all[2], 1);
        Hit(game, all[0], P0, 5);
        Assert.Equal((mine - 4, theirs - 3, 0), (Life(game), Life(game, P1), Damage(game, all[2])));
    }

    [Theory]
    [InlineData("Veil of Summer", "Reach Through Mists", 1)]
    [InlineData("Veil of Summer", "Dark Ritual", 1)]
    [InlineData("Veil of Summer", "Shock", 0)]
    public void Veil_of_Summer_hides_you_from_blue_and_black(string name, string spell, int drawn)
    {
        var them = new Mind(spell == "Shock" ? "P1;P1;Test Bear" : "P1;Test Bear");
        var game = Open(them: them);
        Lay(game, "Mine 2/2");
        Cast(game, spell, P1);
        var held = Lay(game, "their hand Murder, their hand Unsummon");
        Assert.NotNull(Way(game, held[0], "{1}{B}{B}", by: P1));
        Buy(game, name, "{G}");
        Assert.Equal(drawn, Hand(game));
        Assert.Null(Way(game, held[0], "{1}{B}{B}", by: P1));
        Assert.Null(Way(game, held[1], "{U}", by: P1));
        Cast(game, "Shock", P1);
        Assert.Equal("Mine|P0|P1", them.Seen[^1]);
        var bear = Cast(game, Bear, settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Battlefield, In(game, bear));
        Next(game, P1);
        Assert.NotNull(Way(game, held[0], "{1}{B}{B}", by: P1));
    }

    [Theory]
    [InlineData("Vona's Hunger", 9, 3)]
    [InlineData("Vona's Hunger", 8, 1)]
    public void Vonas_Hunger_eats_half_with_the_citys_blessing(string name, int lands, int eaten)
    {
        var game = Open();
        Lay(game, $"{lands} tapped Forest, Mine 2/2, 5 their Foe 2/2, their Rock is Artifact");
        Buy(game, name, "{2}{B}");
        Assert.Equal((eaten, 1, 1), (5 - On(game, "Foe", P1), On(game, "Mine"), On(game, "Rock", P1)));
    }

    [Theory]
    [InlineData("Rapid Fire", "Mine 2/2", "6/6")]
    [InlineData("Rapid Fire", "Craw Giant", "10/8")]
    public void Rapid_Fire_gives_first_strike_and_rampage(string name, string mine, string size)
    {
        var game = Open(new Mind(mine.Split(" 2/")[0]));
        var all = Lay(game, $"{mine}, their Foe 0/9, their Other 0/9, their Third 0/9");
        var late = Put(game, name, P0, Zone.Hand);
        Combat(game, Step.DeclareAttackers, all[..1]);
        Buy(game, name, "{3}{W}");
        Assert.True(Has(game, all[0], "FirstStrike"));
        Combat(game, Step.DeclareBlockers, all[..1], (all[1], all[0]), (all[2], all[0]), (all[3], all[0]));
        Assert.Equal((size, true), (PT(game, all[0]), Way(game, late, "{3}{W}") is null));
        Next(game, P1);
        Assert.False(Has(game, all[0], "FirstStrike"));
    }

    [Theory]
    [InlineData("Discover the Impossible", "Shock", true, 0)]
    [InlineData("Discover the Impossible", "Shock", false, 1)]
    [InlineData("Discover the Impossible", "Lava Spike", true, 1)]
    [InlineData("Discover the Impossible", "Inspiration", true, 1)]
    public void Discover_the_Impossible_casts_a_small_instant_or_keeps_the_card(string name, string pick, bool yes, int held)
    {
        var me = new Mind($"{pick};P1", yes: yes);
        var game = Open(me);
        Lay(game, "top Forest, top Shock, top Lava Spike, top Inspiration, top Divination");
        Buy(game, name, "{2}{U}");
        Assert.Equal((held, held == 1 ? pick : "", held == 1 ? 20 : 18), (Hand(game), HandOf(game), Life(game, P1)));
        Assert.Equal(("Divination|Forest|Inspiration|Lava Spike|Shock", 44, 4), (me.Seen[0], Library(game), LastOf(game, 4).Split('|').Except(["", pick]).Count()));
    }

    [Fact]
    public void Overpowering_Attack_gives_the_attackers_another_combat()
    {
        var game = Open();
        var all = Lay(game, "Mine 2/2, tapped Idle 2/2, their tapped Foe 2/2");
        var attack = Put(game, "Overpowering Attack", P0, Zone.Hand);
        Fight(game, [all[0]]);
        Combat(game, Step.Main2, []);
        Assert.Null(Way(game, attack, "{2}{R}", "freerunning"));
        var steps = Turn(game, Step.Main2);
        Assert.Equal("End,Cleanup", steps());
        Buy(game, attack, "{3}{R}{R}");
        Assert.Equal("False,True,True", string.Join(",", all.Select(x => Tapped(game, x))));
        Assert.Equal("BeginCombat,DeclareAttackers,DeclareBlockers,CombatDamage,EndCombat,Main2,End,Cleanup", steps());
    }

    [Fact]
    public void Overpowering_Attack_outside_your_main_phase_only_untaps()
    {
        var game = Open();
        var all = Lay(game, "Mine 2/2, Vedalken Orrery");
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [all[0]]);
        var steps = Turn(game, Step.DeclareAttackers);
        var before = steps();
        Buy(game, "Overpowering Attack", "{3}{R}{R}");
        Assert.Equal((false, before), (Tapped(game, all[0]), steps()));
    }

    /// <summary>Tells the game it is in this step of a whole turn; what it returns reads the steps still to come.</summary>
    static Func<string> Turn(Game game, Step now)
    {
        List<Step> steps = [Step.Main1, Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat, Step.Main2, Step.End, Step.Cleanup];
        typeof(Game).GetField("_turnSteps", Hidden).SetValue(game, steps);
        typeof(Game).GetField("_stepIndex", Hidden).SetValue(game, steps.IndexOf(now));
        return () => string.Join(",", steps.Skip((int)typeof(Game).GetField("_stepIndex", Hidden).GetValue(game) + 1));
    }

    [Fact]
    public void Overpowering_Attack_runs_free_after_an_Assassin_hits()
    {
        var game = Open();
        var assassin = Lay(game, "Killer 2/2 Assassin, Mine 2/2")[0];
        Fight(game, [assassin]);
        Combat(game, Step.Main2, []);
        Buy(game, "Overpowering Attack", "{2}{R}", "freerunning");
        Assert.False(Tapped(game, assassin));
    }


    [Theory]
    [InlineData("Rowan's Grim Search", true)]
    [InlineData("Rowan's Grim Search", false)]
    public void Rowans_Grim_Search_sets_up_the_draw_when_bargained(string name, bool bargain)
    {
        var me = new Mind(bargain ? "Opt|Shock" : "", no: bargain ? null : "bargain");
        var game = Open(me);
        var all = Lay(game, "Rock is Artifact, Mine 2/2, top Divination, top Shock, top Lava Spike, top Opt");
        Buy(game, name, "{2}{B}");
        Assert.Equal((bargain ? "Opt|Shock" : "Lava Spike|Opt", 18), (HandOf(game), Life(game)));
        Assert.Equal(bargain ? "Graveyard,Battlefield,Graveyard,Hand,Graveyard,Hand" : "Battlefield,Battlefield,Library,Library,Hand,Hand", Zones(game, all));
    }

    [Theory]
    [InlineData("Foul-Tongue Invocation", "hand Wyrm 4/4 Dragon", true)]
    [InlineData("Foul-Tongue Invocation", "Wyrm 4/4 Dragon", true)]
    [InlineData("Foul-Tongue Invocation", "their Wyrm 4/4 Dragon", false)]
    [InlineData("Foul-Tongue Invocation", "hand Mine 2/2", false)]
    public void Foul_Tongue_Invocation_gains_life_with_a_Dragon(string name, string board, bool dragon)
    {
        var game = Open(new Mind("P1", no: dragon && board.StartsWith("hand") ? null : "additional"), new Mind("Foe"));
        Lay(game, board);
        var foe = Lay(game, "their Foe 2/2, their Other 2/2")[0];
        Buy(game, name, "{2}{B}");
        Assert.Equal((Zone.Graveyard, dragon ? 24 : 20), (In(game, foe), Life(game)));
    }

    [Theory]
    [InlineData("Silumgar's Scorn", "hand Wyrm 4/4 Dragon", 4, false)]
    [InlineData("Silumgar's Scorn", "Wyrm 4/4 Dragon", 4, false)]
    [InlineData("Silumgar's Scorn", "hand Mine 2/2", 1, true)]
    [InlineData("Silumgar's Scorn", "hand Mine 2/2", 0, false)]
    public void Silumgars_Scorn_counters_outright_with_a_Dragon(string name, string board, int mana, bool resolves)
    {
        var game = Open(new Mind("Angel's Mercy"));
        Lay(game, board);
        Cast(game, "Angel's Mercy", P1, settle: false);
        Buy(game, name, "{U}{U}", settle: false);
        Pool(game, $"{{{mana}}}", P1);
        Settle(game);
        Assert.Equal((resolves ? 27 : 20, resolves ? 0 : mana), (Life(game, P1), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData("Visions of Beyond", 20, "their ", 3)]
    [InlineData("Visions of Beyond", 20, "", 3)]
    [InlineData("Visions of Beyond", 19, "", 1)]
    [InlineData("Visions of Beyond", 0, "", 1)]
    public void Visions_of_Beyond_draws_three_for_a_full_graveyard(string name, int cards, string whose, int drawn)
    {
        var game = Open();
        Lay(game, cards == 0 ? "15 grave Shock, 15 their grave Shock" : $"{cards} {whose}grave Shock");
        Buy(game, name, "{U}");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Controvert", "{2}{U}{U}", Zone.Hand)]
    [InlineData("Controvert", "{1}{U}{U}", Zone.Exile)]
    public void Controvert_recovers_when_your_creature_dies(string name, string mana, Zone to)
    {
        var game = Open(new Mind("Divination"));
        var all = Lay(game, "Mine 2/2, their Foe 2/2");
        Next(game, P1);
        var spell = Cast(game, "Divination", P1, settle: false);
        var controvert = Buy(game, name, "{2}{U}{U}");
        Assert.Equal(("Graveyard,Graveyard", 0), (Zones(game, controvert, spell), Hand(game, P1)));
        Pool(game, mana);
        Dies(game, all[1]);
        Assert.Equal(Zone.Graveyard, In(game, controvert));
        Dies(game, all[0]);
        Assert.Equal((to, to == Zone.Hand ? 0 : 3), (In(game, controvert), game.P0().Pool.Total));
    }

    [Fact]
    public void Controvert_declined_is_exiled()
    {
        var game = Open(new Mind(yes: false));
        var controvert = Lay(game, "grave Controvert")[0];
        Mana(game);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(Zone.Exile, In(game, controvert));
    }

    [Theory]
    [InlineData("Kindle the Carnage", 3, 9, 3)]
    [InlineData("Kindle the Carnage", 1, 3, 1)]
    public void Kindle_the_Carnage_burns_for_each_card_discarded(string name, int times, int damage, int discarded)
    {
        var game = Open(new Mind(times: times - 1));
        var all = Lay(game, "3 hand Divination, hand Divination, Mine 2/20, their Foe 2/20");
        Buy(game, name, "{1}{R}{R}");
        Assert.Equal((damage, damage, 4 - discarded, 20), (Damage(game, all[4]), Damage(game, all[5]), Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Kindle_the_Carnage_lets_the_creatures_die_only_afterwards()
    {
        var game = Open(new Mind(times: 1));
        var all = Lay(game, "2 hand Divination, Mine 2/2, their Foe 2/2");
        Buy(game, "Kindle the Carnage", "{1}{R}{R}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Graveyard", 4), (Zones(game, all), game.Log.OfType<DamageDealt>().Count()));
    }


    [Fact]
    public void Lat_Nams_Legacy_shuffles_a_card_away_for_two_in_the_next_upkeep()
    {
        var game = Open(new Mind("Shock"));
        var all = Lay(game, "hand Shock, hand Opt");
        Buy(game, "Lat-Nam's Legacy", "{1}{U}");
        Assert.Equal(("Library,Hand", 1, 41), (Zones(game, all), Hand(game), Library(game)));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0 && x.EffectOf is not null);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(3, Hand(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Lat_Nams_Legacy_does_nothing_without_a_card()
    {
        var game = Open();
        Buy(game, "Lat-Nam's Legacy", "{1}{U}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData("Yuna's Decision", true)]
    [InlineData("Yuna's Decision", false)]
    public void Yunas_Decision_continues_for_a_sacrifice(string name, bool creature)
    {
        var game = Open(new Mind(creature ? "Big;Mountain" : "", "sacrifice a creature"));
        var all = Lay(game, $"{(creature ? "Mine 2/2, " : "")}hand Big 6/6, hand Mountain, hand Other 1/1, top Shock, Rock is Artifact, their Foe 2/2");
        Buy(game, name, "{3}{G}");
        Assert.Equal(creature ? "Graveyard,Battlefield,Battlefield,Hand,Hand" : "Hand,Hand,Hand,Library", Zones(game, all[..^2]));
    }

    [Theory]
    [InlineData("Yuna's Decision", "Mine|Forest", "Hand,Hand,Graveyard")]
    [InlineData("Yuna's Decision", "Mine", "Hand,Graveyard,Graveyard")]
    public void Yunas_Decision_finds_another_way(string name, string aims, string zones)
    {
        var me = new Mind(aims, "return one or two");
        var game = Open(me);
        var all = Lay(game, "grave Mine 2/2, grave Forest, grave Shock, their grave Foe 2/2");
        Buy(game, name, "{3}{G}");
        Assert.Equal((zones, "Forest|Mine"), (Zones(game, all[..3]), me.Seen[0]));
    }

    [Theory]
    [InlineData("Forbidden Ritual", "pay", 16, 0, 0)]
    [InlineData("Forbidden Ritual", "discard", 20, 0, 2)]
    [InlineData("Forbidden Ritual", "sacrifice", 20, 2, 0)]
    public void Forbidden_Ritual_repeats_while_you_have_permanents(string name, string answer, int life, int sacrificed, int discarded)
    {
        var game = Open(new Mind("P1;Mine;Rock"), new Mind(yes: answer != "pay", says: answer == "pay" ? "" : $"{answer};{answer}"));
        Cast(game, "Raise the Alarm");
        var all = Lay(game, "Mine 2/2, Rock is Artifact, 3 their Foe 2/2, 3 their hand Shock");
        Buy(game, name, "{2}{B}{B}");
        Assert.Equal(("Graveyard,Graveyard", 2, life), (Zones(game, all[..2]), Tokens(game).Count, Life(game, P1)));
        Assert.Equal((3 - sacrificed, 3 - discarded), (On(game, "Foe", P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Nemesis Trap", "{1}{W}", true)]
    [InlineData("Nemesis Trap", "{1}{G}", false)]
    public void Nemesis_Trap_steals_the_shape_of_an_attacker(string name, string cost, bool cheap)
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var all = Lay(game, $"their Foe 3/3 Ogre {{2}}{{R}}, their Other 1/1 Bear {cost}, their Idle 1/1 Bear {{W}}");
        Next(game, P1);
        Count(game, all[0], "+1/+1", 1);
        var trap = Put(game, name, P0, Zone.Hand);
        Assert.Null(Way(game, trap, "{B}{B}", "alt"));
        Combat(game, Step.DeclareAttackers, all[..2]);
        Assert.Equal(cheap, Way(game, trap, "{B}{B}", "alt") is not null);
        Buy(game, trap, cheap ? "{B}{B}" : "{4}{B}{B}", cheap ? "alt" : "");
        Assert.Equal((Zone.Exile, "3/3 Red Creature Ogre", "Foe|Other"), (In(game, all[0]), Looks(game, Tokens(game).Single().Id), me.Seen[0]));
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Plea for Power", "time", "time", 1, 0)]
    [InlineData("Plea for Power", "time", "knowledge", 0, 3)]
    [InlineData("Plea for Power", "knowledge", "knowledge", 0, 3)]
    public void Plea_for_Power_is_put_to_the_vote(string name, string mine, string theirs, int turns, int drawn)
    {
        var (me, them) = (new Mind(says: mine), new Mind(says: theirs));
        var game = Open(me, them);
        Buy(game, name, "{3}{U}");
        Assert.Equal((turns, turns, drawn), (game.ExtraTurns.Count, game.ExtraTurns.Count(x => x == P0), Hand(game)));
        Assert.Equal((1, 1), (me.Options.Count, them.Options.Count));
    }

    [Theory]
    [InlineData("Tyrant's Choice", "death", "death", 1, 20)]
    [InlineData("Tyrant's Choice", "death", "torture", 2, 16)]
    [InlineData("Tyrant's Choice", "torture", "torture", 2, 16)]
    public void Tyrants_Choice_is_put_to_the_vote(string name, string mine, string theirs, int foes, int life)
    {
        var game = Open(new Mind(says: mine), new Mind("Foe", says: theirs));
        Lay(game, "their Foe 2/2, their Other 2/2, Mine 2/2");
        Buy(game, name, "{1}{B}");
        Assert.Equal((foes, life, 20, 1), (On(game, "Foe", P1) + On(game, "Other", P1), Life(game, P1), Life(game), On(game, "Mine")));
    }

    [Theory]
    [InlineData("Sail into the West", "return", "return")]
    [InlineData("Sail into the West", "return", "embark")]
    public void Sail_into_the_West_is_put_to_the_vote(string name, string mine, string theirs)
    {
        var game = Open(new Mind(mine == theirs ? "Shock|Opt" : "", says: mine), new Mind(mine == theirs ? "Shock" : "", says: theirs));
        var all = Lay(game, "grave Shock, grave Opt, grave Forest, their grave Shock, their grave Opt, hand Divination, their hand Lava Spike");
        var sail = Buy(game, name, "{2}{G}{U}");
        if (mine == theirs)
            Assert.Equal(("Hand,Hand,Graveyard,Hand,Graveyard,Hand,Hand", Zone.Exile), (Zones(game, all), In(game, sail)));
        else
            Assert.Equal(("Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard", Zone.Graveyard, 7, 7), (Zones(game, all), In(game, sail), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Sail_into_the_West_lets_each_player_stay_ashore()
    {
        var game = Open(new Mind(says: "embark", yes: false), new Mind(says: "embark"));
        var all = Lay(game, "hand Divination, their hand Lava Spike");
        Buy(game, "Sail into the West", "{2}{G}{U}");
        Assert.Equal(("Hand,Graveyard", 1, 7), (Zones(game, all), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Split Decision", "denial", "denial", 0, 20)]
    [InlineData("Split Decision", "denial", "duplication", 3, 17)]
    [InlineData("Split Decision", "duplication", "duplication", 3, 17)]
    public void Split_Decision_is_put_to_the_vote(string name, string mine, string theirs, int toThem, int myLife)
    {
        var game = Open(new Mind("Lightning Bolt;P1", says: mine), new Mind("P0", says: theirs));
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        Buy(game, name, "{1}{U}");
        Assert.Equal((20 - toThem, myLife, Zone.Graveyard), (Life(game, P1), Life(game), In(game, bolt)));
    }

    [Theory]
    [InlineData("Lammastide Weave", "Divination", "P1", 23)]
    [InlineData("Lammastide Weave", "Shock", "P1", 20)]
    [InlineData("Lammastide Weave", "Divination", "P0", 20)]
    public void Lammastide_Weave_gains_life_for_a_named_card_milled(string name, string named, string target, int life)
    {
        var game = Open(new Mind(target, says: "=" + named));
        var theirs = Top(game, "Divination", P1);
        var mine = Top(game, "Opt");
        Buy(game, name, "{1}{G}");
        Assert.Equal((life, target == "P1" ? Zone.Graveyard : Zone.Library, target == "P1" ? Zone.Hand : Zone.Graveyard, 1), (Life(game), In(game, theirs), In(game, mine), Hand(game)));
    }

    [Theory]
    [InlineData("Nibelheim Aflame", false)]
    [InlineData("Nibelheim Aflame", true)]
    public void Nibelheim_Aflame_lets_a_creature_burn_the_others(string name, bool flashback)
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var all = Lay(game, "Mine 3/3, Other 1/9, their Foe 2/9, hand Shock, hand Opt");
        var spell = Put(game, name, P0, flashback ? Zone.Graveyard : Zone.Hand);
        Buy(game, spell, flashback ? "{5}{R}{R}" : "{2}{R}{R}", flashback ? "flashback" : "");
        Assert.Equal(("0,3,3", "Mine|Other"), (string.Join(",", all[..3].Select(x => Damage(game, x))), me.Seen[0]));
        Assert.Equal(all[0], game.Log.OfType<DamageDealt>().First().Source);
        Assert.Equal(flashback ? (4, Zone.Graveyard, Zone.Exile) : (2, Zone.Hand, Zone.Graveyard), (Hand(game), In(game, all[3]), In(game, spell)));
    }

    [Theory]
    [InlineData("Notorious Throng", "Rogue", 3, 1)]
    [InlineData("Notorious Throng", "Bear", 3, 0)]
    public void Notorious_Throng_counts_the_damage_of_the_turn(string name, string type, int faeries, int turns)
    {
        var game = Open();
        var all = Lay(game, $"Mine 2/2 {type}, their Foe 2/2");
        Hit(game, all[0], P1, 2);
        Hit(game, all[1], P1, 1, combat: false);
        Hit(game, all[1], P0, 5);
        var throng = Put(game, name, P0, Zone.Hand);
        Assert.Equal(type == "Rogue", Way(game, throng, "{5}{U}", "prowl") is not null);
        Buy(game, throng, type == "Rogue" ? "{5}{U}" : "{3}{U}", type == "Rogue" ? "prowl" : "");
        Assert.Equal((faeries, turns), (Tokens(game).Count, game.ExtraTurns.Count(x => x == P0)));
        Assert.Equal(("1/1 Black Creature Faerie Rogue", true), (Looks(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Fact]
    public void Spirit_Water_Revival_draws_two_or_with_waterbending_seven()
    {
        var game = Open(new Mind(no: "waterbend"));
        var revival = Buy(game, "Spirit Water Revival", "{1}{U}{U}");
        Assert.Equal((2, Zone.Exile), (Hand(game), In(game, revival)));

        game = Open();
        var all = Lay(game, "3 grave Shock, Rock is Artifact, 3 Mine 2/2, hand Opt");
        revival = Buy(game, "Spirit Water Revival", "{1}{U}{U}{2}", more: true);
        Assert.Equal((8, 0, 36, Zone.Exile, 4), (Hand(game), game.P0().Graveyard.Count, Library(game), In(game, revival), all[3..7].Count(x => Tapped(game, x))));
        Next(game, P1);
        Next(game, P0);
        Next(game, P1);
        Assert.Equal(8, Hand(game));
    }

    [Theory]
    [InlineData("Repulsor Blast", "Mine 2/2", 18, true)]
    [InlineData("Repulsor Blast", "Mine 1/1", 20, false)]
    public void Repulsor_Blast_hurts_the_controller_with_teamwork(string name, string helper, int life, bool tapped)
    {
        var game = Open(new Mind(tapped ? "Mine;Foe" : "Foe"));
        var all = Lay(game, $"their Foe 2/9, {helper}");
        Buy(game, name, "{3}{R}");
        Assert.Equal((5, life, tapped, 20), (Damage(game, all[0]), Life(game, P1), Tapped(game, all[1]), Life(game)));
    }

    [Theory]
    [InlineData("Probe", "{2}{U}", 2)]
    [InlineData("Probe", "{2}{U}{1}{B}", 0)]
    public void Probe_loots_and_kicked_strips_two(string name, string cost, int theirs)
    {
        var game = Open(new Mind(cost == "{2}{U}" ? "Shock|Opt" : "P1;Shock|Opt"));
        var all = Lay(game, "hand Shock, hand Opt, 2 their hand Shock");
        Buy(game, name, cost, more: cost != "{2}{U}");
        Assert.Equal((3, "Graveyard,Graveyard", theirs), (Hand(game), Zones(game, all[0], all[1]), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Blood Tribute", "Fang 1/1 Vampire", true)]
    [InlineData("Blood Tribute", "tapped Fang 1/1 Vampire", false)]
    [InlineData("Blood Tribute", "Mine 1/1", false)]
    public void Blood_Tribute_halves_their_life_and_feeds_a_Vampire(string name, string board, bool kicked)
    {
        var game = Open();
        var vampire = Lay(game, board)[0];
        game.Emit(new LifeChanged(P1, -3, "play"));
        Buy(game, name, "{4}{B}{B}");
        Assert.Equal((8, kicked ? 29 : 20, kicked || board.StartsWith("tapped")), (Life(game, P1), Life(game), Tapped(game, vampire)));
    }

    [Theory]
    [InlineData("Sheoldred's Restoration", "{3}{B}", 16)]
    [InlineData("Sheoldred's Restoration", "{3}{B}{2}{W}", 24)]
    public void Sheoldreds_Restoration_raises_a_creature_for_life(string name, string cost, int life)
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var all = Lay(game, "grave Mine 2/2 Bear {2}{B}{B}, grave Other 1/1, grave Shock, their grave Foe 2/2");
        var spell = Buy(game, name, cost, more: cost != "{3}{B}");
        Assert.Equal((Zone.Battlefield, life, Zone.Exile, "Mine|Other"), (In(game, all[0]), Life(game), In(game, spell), me.Seen[0]));
    }

    [Theory]
    [InlineData("Blood Beckoning", "{B}", "Hand,Graveyard,Graveyard")]
    [InlineData("Blood Beckoning", "{B}{3}", "Hand,Hand,Graveyard")]
    public void Blood_Beckoning_returns_one_or_kicked_two(string name, string cost, string zones)
    {
        var game = Open(new Mind(cost == "{B}" ? "Mine" : "Mine|Other"));
        var all = Lay(game, "grave Mine 2/2, grave Other 1/1, grave Third 1/1, grave Shock");
        Buy(game, name, cost, more: cost != "{B}");
        Assert.Equal((zones, Zone.Graveyard), (Zones(game, all[..3]), In(game, all[3])));
    }

    [Theory]
    [InlineData("Haunting Voyage", false, "Battlefield,Battlefield,Graveyard,Graveyard")]
    [InlineData("Haunting Voyage", true, "Battlefield,Battlefield,Battlefield,Graveyard")]
    public void Haunting_Voyage_raises_two_of_a_type_or_foretold_all(string name, bool foretold, string zones)
    {
        var game = Open(new Mind(foretold ? "" : "One|Two", says: "Zombie"));
        var all = Lay(game, "grave One 1/1 Zombie, grave Two 1/1 Zombie, grave Three 1/1 Zombie, grave Mine 1/1, their grave Foe 1/1 Zombie");
        var voyage = Put(game, name, P0, Zone.Hand);
        if (foretold)
        {
            Buy(game, voyage, "{2}", "foretell");
            Assert.Equal((Zone.Exile, true), (In(game, voyage), game.State.Object(voyage).FaceDown));
            Assert.Empty(Ways(game, voyage, "{5}{B}{B}"));
            Next(game, P0);
        }
        Buy(game, voyage, foretold ? "{5}{B}{B}" : "{4}{B}{B}", foretold ? "foretold" : "");
        Assert.Equal((zones, Zone.Graveyard), (Zones(game, all[..4]), In(game, all[4])));
    }

    [Theory]
    [InlineData("Hyperion's Atomic Vision", "Champ 1/1 Hero", 2)]
    [InlineData("Hyperion's Atomic Vision", "hand Champ 1/1 Hero", 2)]
    [InlineData("Hyperion's Atomic Vision", "hand Mine 1/1", 0)]
    [InlineData("Hyperion's Atomic Vision", "their Champ 1/1 Hero", 0)]
    public void Hyperions_Atomic_Vision_scries_when_a_Hero_is_beheld(string name, string board, int scried)
    {
        var game = Open();
        Lay(game, board);
        var all = Lay(game, "their tapped Foe 5/5, their Other 5/5");
        Buy(game, name, "{1}{W}");
        Assert.Equal(("Graveyard,Battlefield", scried), (Zones(game, all), Scried(game)));
    }

    [Theory]
    [InlineData("Warhost's Frenzy", "{2}{R}", 0)]
    [InlineData("Warhost's Frenzy", "{2}{R}{B}", 2)]
    public void Warhosts_Frenzy_strengthens_and_kicked_mourns(string name, string cost, int drawn)
    {
        var game = Open();
        var all = Lay(game, "Mine 2/2, Other 1/1, their Foe 2/2");
        Buy(game, name, cost, more: drawn > 0);
        Assert.Equal(("4/2", "3/1", "2/2"), (PT(game, all[0]), PT(game, all[1]), PT(game, all[2])));
        Dies(game, all[0]);
        Dies(game, all[2]);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(drawn, Hand(game));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, all[1]));
        Dies(game, all[1]);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Hunting Wilds", "{3}{G}", false)]
    [InlineData("Hunting Wilds", "{3}{G}{3}{G}", true)]
    public void Hunting_Wilds_fetches_Forests_that_hunt_when_kicked(string name, string cost, bool kicked)
    {
        var game = Open();
        var old = Lay(game, "tapped Forest, top Plains")[0];
        Buy(game, name, cost, more: kicked);
        var found = game.State.Battlefield.Where(x => x.Id != old).Select(x => x.Id).ToList();
        Assert.Equal((2, true), (found.Count, Tapped(game, old)));
        Assert.All(found, x => Assert.Equal((kicked ? "3/3 Green Creature Land Forest" : "Colorless Land Forest", !kicked, kicked), (Looks(game, x), Tapped(game, x), Has(game, x, "Haste"))));
        Next(game, P1);
        Assert.Equal(kicked ? "3/3 Green Creature Land Forest" : "Colorless Land Forest", Looks(game, found[0]));
    }

    [Theory]
    [InlineData("Ingenious Mastery", "alt", 3, 2, 2)]
    [InlineData("Ingenious Mastery", "", 4, 0, 0)]
    public void Ingenious_Mastery_draws_X_or_three_at_a_price(string name, string way, int drawn, int treasures, int scried)
    {
        var game = Open(new Mind(number: 4));
        Buy(game, name, way == "alt" ? "{2}{U}" : "{4}{2}{U}", way, more: way == "");
        Assert.Equal((drawn, treasures, scried, 0), (Hand(game), On(game, "Treasure", P1), Scried(game, P1), Scried(game)));
    }

    [Fact]
    public void The_End_ends_every_copy()
    {
        var game = Open(new Mind("Foe;Foe|Foe|Foe"));
        var foe = Creature("Foe");
        var all = new[] { Put(game, foe, P1), Put(game, foe, P1), Put(game, foe, P1, Zone.Graveyard), Put(game, foe, P1, Zone.Hand), Put(game, "Shock", P1, Zone.Hand), Put(game, foe, P1, Zone.Library), Put(game, foe, P0) };
        Assert.Null(Way(game, Put(game, "The End", P0, Zone.Hand), "{B}{B}"));
        Buy(game, "The End", "{2}{B}{B}");
        Assert.Equal(("Exile,Battlefield,Exile,Exile,Hand,Exile,Battlefield", 2), (Zones(game, all), Hand(game, P1)));
    }

    [Theory]
    [InlineData("The End", 5, "{B}{B}")]
    [InlineData("The End", 6, "{2}{B}{B}")]
    public void The_End_is_cheaper_when_yours_is_near(string name, int life, string cost)
    {
        var game = Open(new Mind("Chandra"));
        var walker = Put(game, Card("Chandra is Planeswalker"), P1);
        Count(game, walker, "loyalty", 3);
        game.Emit(new LifeChanged(P0, life - 20, "play"));
        Buy(game, name, cost);
        Assert.Equal(Zone.Exile, In(game, walker));
    }

    [Fact]
    public void Mental_Modulation_is_cheaper_in_your_turn()
    {
        var me = new Mind("Foe;Rock");
        var game = Open(me);
        var all = Lay(game, "their Foe 2/2, their Rock is Artifact, their Forest");
        Buy(game, "Mental Modulation", "{U}");
        Assert.Equal((true, 1, "Foe|Rock"), (Tapped(game, all[0]), Hand(game), me.Seen[0]));
        Next(game, P1);
        Buy(game, "Mental Modulation", "{1}{U}");
        Assert.Equal((true, 2), (Tapped(game, all[1]), Hand(game)));
    }

    [Theory]
    [InlineData("Heroic Return", "Hero", 2)]
    [InlineData("Heroic Return", "Bear", 0)]
    public void Heroic_Return_is_cheaper_under_attack_and_helps_Heroes(string name, string type, int counters)
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var all = Lay(game, $"grave Mine 2/2 {type}, grave Shock, grave Other 1/1, their Foe 2/2, Ally 2/2");
        var spell = Put(game, name, P0, Zone.Hand);
        Combat(game, Step.DeclareAttackers, [all[4]]);
        Assert.Null(Way(game, spell, "{3}{W}"));
        Assert.NotNull(Way(game, spell, "{5}{W}"));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.Null(Way(game, spell, "{3}{W}"));
        Combat(game, Step.DeclareAttackers, [all[3]]);
        Buy(game, spell, "{3}{W}");
        Assert.Equal((Zone.Battlefield, counters), (In(game, all[0]), Counters(game, all[0])));
    }

    [Fact]
    public void Covetous_Elegy_spares_two_each_and_pays_for_theirs()
    {
        var game = Open(new Mind("One"), new Mind("Foe|Third"));
        var all = Lay(game, "One 1/1, Two 1/1, Three 1/1, their Foe 2/2, their Other 2/2, their Third 2/2, Rock is Artifact");
        Buy(game, "Covetous Elegy", "{4}{W}{B}");
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Battlefield,Graveyard,Battlefield,Battlefield", 2, 2), (Zones(game, all), On(game, "Treasure"), Tokens(game).Count(x => x.Tapped)));
    }

    [Fact]
    public void Indulge_brings_a_citizen_along_with_each_attacker()
    {
        var game = Open();
        var all = Lay(game, "Mine 2/2, Other 2/2, Idle 1/1");
        Buy(game, "Indulge // Excess", "{2}{R}");
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, all[..2]);
        var tokens = Tokens(game);
        Assert.Equal((2, 2), (tokens.Count, tokens.Count(x => x.Tapped && x.Attacking && Looks(game, x.Id) is "1/1 White Green Creature Citizen" or "1/1 Green White Creature Citizen")));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, all[..2]);
        Assert.Equal(14, Life(game, P1));
        game.Emit(new CombatEnded());
        Next(game, P0);
        Fight(game, [all[2]]);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Excess_pays_a_Treasure_for_each_creature_that_hit()
    {
        var game = Open();
        var all = Lay(game, "Mine 2/2, Other 2/2, Third 1/1, Idle 1/1, their Foe 2/2");
        var card = Put(game, "Indulge // Excess", P0, Zone.Graveyard);
        var held = Put(game, "Indulge // Excess", P0, Zone.Hand);
        Assert.Empty(Ways(game, held, "{1}{R}"));
        Fight(game, all[..3], (all[4], all[2]));
        Dies(game, all[1]);
        Combat(game, Step.Main2, []);
        Assert.Empty(Ways(game, card, "{R}"));
        game.Take(Ways(game, card, "{1}{R}").Single(), P0);
        Settle(game);
        Assert.Equal((2, Zone.Exile, 0), (On(game, "Treasure"), In(game, card), game.P0().Pool.Total));
    }

    [Fact]
    public void Apex_Devastator_cascades_four_times()
    {
        var game = Open();
        var found = Lay(game, "5 top Bear 1/1 {1}{G}, top Big 12/12 {11}");
        var apex = Buy(game, "Apex Devastator", "{8}{G}{G}", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(5, game.State.Stack.Count);
        Settle(game);
        Assert.Equal((4, "10/10", Zone.Library), (found.Count(x => In(game, x) == Zone.Battlefield), PT(game, apex), In(game, found[5])));
    }

    [Theory]
    [InlineData("Thunderous Debut", true, Zone.Battlefield)]
    [InlineData("Thunderous Debut", false, Zone.Hand)]
    public void Thunderous_Debut_puts_out_what_it_reveals_only_when_bargained(string name, bool bargained, Zone where)
    {
        var game = Open(new Mind(bargained ? "Rock;Mine|Other" : "Mine|Other", no: bargained ? null : "Bargain:"));
        var all = Lay(game, "Rock is Artifact, Scrap is Artifact, top Mine 2/2, top Third 1/1, top Other 2/2");
        Buy(game, name, "{6}{G}{G}", more: true);
        Assert.Equal((bargained ? Zone.Graveyard : Zone.Battlefield, where, where, Zone.Library), (In(game, all[0]), In(game, all[2]), In(game, all[4]), In(game, all[3])));
    }

    [Theory]
    [InlineData("Ruinous Waterbending", true, 22)]
    [InlineData("Ruinous Waterbending", false, 20)]
    public void Ruinous_Waterbending_is_helped_by_artifacts_and_creatures(string name, bool bent, int life)
    {
        var game = Open(new Mind(yes: bent));
        var all = Lay(game, "Rock is Artifact, Mine 2/2, Big 5/5, their Foe 2/2");
        Buy(game, name, bent ? "{1}{B}{B}{1}" : "{1}{B}{B}", more: bent);
        Assert.Equal((life, bent, "3/3", Zone.Graveyard, Zone.Graveyard), (Life(game), Tapped(game, all[0]) && Tapped(game, all[2]), PT(game, all[2]), In(game, all[1]), In(game, all[3])));
    }

    [Fact]
    public void Canopy_Cover_on_their_creature_keeps_them_off_and_not_you()
    {
        var game = Open(new Mind("Foe"));
        var foe = Lay(game, "their Foe 2/2")[0];
        Buy(game, "Canopy Cover", "{1}{G}");
        Assert.Null(Way(game, Put(game, "Giant Growth", P1, Zone.Hand), "{G}", by: P1));
        Assert.NotNull(Way(game, Put(game, "Murder", P0, Zone.Hand), "{1}{B}{B}"));
        Assert.False(Has(game, foe, "Hexproof"));
    }

    [Theory]
    [InlineData("Mark for Death", "{3}{R}", true)]
    [InlineData("Goblin War Cry", "{2}{R}", false)]
    public void Only_the_creature_named_can_block(string name, string cost, bool untaps)
    {
        var game = Open(new Mind(untaps ? "Foe" : "P1"), new Mind("Foe"));
        var all = Lay(game, "Mine 2/2, their tapped Foe 1/4, their Other 1/4");
        if (!untaps)
            game.Emit(new Untapped(all[1]));
        Buy(game, name, cost);
        Assert.False(Tapped(game, all[1]));
        Fight(game, [all[0]], (all[2], all[0]));
        Assert.Equal((untaps ? 20 : 18, 0), (Life(game, P1), Damage(game, all[2])));
    }

    [Theory]
    [InlineData("Alpine Moon", "=Shock;=Taiga", "", true)]
    [InlineData("Alpine Moon", "=Forest;=Taiga", "", true)]
    public void Alpine_Moon_takes_a_nonbasic_land_by_any_name(string name, string says, string subtypes, bool mana)
    {
        var me = new Mind(says: says);
        var game = Open(me);
        Cast(game, name);
        var taiga = Lay(game, "their Taiga")[0];
        Assert.Equal((subtypes, mana), (string.Join(",", Now(game, taiga).Subtypes), Now(game, taiga).Abilities.Count == 1));
        Assert.Equal(2, me.Options.Count);
    }

    [Fact]
    public void Advice_from_the_Fae_has_mana_value_six_whatever_was_paid()
    {
        var game = Open(them: new Mind("Advice from the Fae"));
        var advice = Buy(game, "Advice from the Fae", "{U}{U}{U}", settle: false);
        Cast(game, "Disdainful Stroke", P1);
        Assert.Equal((Zone.Graveyard, 0), (In(game, advice), Hand(game)));
    }
}
