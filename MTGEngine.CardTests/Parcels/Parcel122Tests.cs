using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 122: planeswalkers, votes and offers, and spells with a long chain of things to do.</summary>
public sealed class Parcel122Tests : CardPlay
{
    /// <summary>
    /// Answers in turn: the modes with <paramref name="modes"/>' words ("tap|draw"), each choice of objects with the names in the next part of <paramref name="aims"/>
    /// ("Foe|Mine;Rock", "-" for none), each other choice with <paramref name="says"/>' ("red;blue", "=Shock" for a card name), each number with <paramref name="numbers"/>'
    /// ("5;1"). No to the questions with <paramref name="no"/>'s words. A name that isn't offered fails the play.
    /// </summary>
    sealed class Mind(string aims = "", string modes = "", string says = "", string no = null, string numbers = "", bool yes = true) : IDecisionMaker
    {
        readonly Queue<string> _modes = Parts(modes, '|'), _aims = Parts(aims, ';'), _says = Parts(says, ';'), _numbers = Parts(numbers, ';');
        readonly int _wanted = modes.Split('|').Length;
        int _chosen = 1;

        static Queue<string> Parts(string all, char by) => new(all.Split(by, StringSplitOptions.RemoveEmptyEntries));

        public Do Rest { get; } = new();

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
                    return new DecisionResponse(Yes: yes && (no is null || !no.Split('|').Any(x => asked.Prompt.Contains(x, StringComparison.OrdinalIgnoreCase))));
                case ChooseNumber number when _numbers.Count > 0:
                    Asked.Add($"{number.Prompt} {number.Min}-{number.Max}");
                    var wanted = int.Parse(_numbers.Dequeue());
                    Assert.True(wanted >= number.Min && wanted <= number.Max, $"{wanted} isn't from {number.Min} to {number.Max} ({number.Prompt})");
                    return new DecisionResponse(Number: wanted);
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
            "fused" => x.Alternative == Game.FusedCast,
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

    static string Different(string names) => string.Join("|", names.Split('|').Distinct());

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    /// <summary>
    /// Activates a loyalty ability by its change, a new turn of its player's begun if one was used, and sees that its loyalty changes by that and that one loyalty less isn't enough.
    /// </summary>
    static void Loyal(Game game, ObjectId walker, int change, int with = 0, bool settle = true, string says = "")
    {
        void Set(int loyalty) => game.Emit(new CountersChanged(walker, "loyalty", loyalty - Loyalty(game, walker)));
        List<ActivateAbility> Offered() => Abilities(game, walker).Where(x => x.Text.StartsWith(change == 0 ? "[0]" : $"[{change:+#;-#}]") && x.Text.Contains(says)).ToList();
        if (Abilities(game, walker).Count == 0) Next(game, P0);
        if (with > 0) Set(with);
        var before = Loyalty(game, walker);
        if (change < 0)
        {
            Set(-change - 1);
            Assert.Empty(Offered());
            Set(before);
        }
        game.Take(Assert.Single(Offered()), P0);
        Assert.Equal(before + change, Loyalty(game, walker));
        if (settle)
            Settle(game);
    }

    static void Poison(Game game, PlayerId who, int counters) => game.Emit(new PoisonChanged(who, counters));

    /// <summary>The next turn, this player's, through its untap step.</summary>
    static void Untaps(Game game, PlayerId whose)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        Combat(game, Step.Untap, []);
        Begin(game, Step.Main1, whose);
    }


    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static ObjectId Of(Game game, string name, PlayerId? whose = null) => Assert.Single(game.State.Battlefield, x => x.Card.Name.Split(" // ")[0] == name && x.Controller == (whose ?? P0)).Id;


    [Theory]
    [InlineData("Boseiju, Who Endures", "", "{1}{G}", "Rock")]
    [InlineData("Boseiju, Who Endures", "Skrelv; Defector Mite", "{G}", "Spell")]
    [InlineData("Boseiju, Who Endures", "Skrelv; Defector Mite, Kytheon; Hero of Akros // Gideon; Battle-Forged, their Bruce Banner // The Incredible Hulk", "{G}", "Maze of Ith")]
    public void Boseiju_Who_Endures_destroys_and_lets_them_find_a_land(string name, string legends, string cost, string target)
    {
        var (me, them) = (new Mind(target), new Mind("Tundra"));
        var game = Open(me, them);
        Lay(game, legends);
        var all = Lay(game, "their Rock is Artifact, their Spell is Enchantment, their Maze of Ith, their Plains, their Foe 2/2, Mine is Artifact, their top Tundra, their top Wastes, their top Island");
        var boseiju = Put(game, name, P0, Zone.Hand);
        Pay(game, boseiju, cost);
        Assert.Equal("Maze of Ith|Rock|Spell", me.Seen[0]);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, 2), (In(game, boseiju), In(game, all.Single(x => game.State.Object(x).Card.Name == target)), all[..3].Count(x => In(game, x) == Zone.Battlefield)));
        Assert.Equal((Zone.Battlefield, P1, false), (In(game, all[6]), game.State.Object(all[6]).Controller, Tapped(game, all[6])));
        Assert.Equal(("Island|Plains|Tundra", 0), (Different(them.Seen[0]), On(game, "Forest")));
    }

    [Fact]
    public void Boseiju_Who_Endures_is_a_Forest_like_land_and_they_need_not_search()
    {
        var them = new Mind(yes: false);
        var game = Open(new Mind("Rock"), them);
        var land = PlayLand(game, "Boseiju, Who Endures");
        Assert.Equal(("G", false), (TapsFor(game, land), Tapped(game, land)));
        game.Emit(new Tapped(land));
        Lay(game, "their Rock is Artifact");
        Pay(game, Put(game, "Boseiju, Who Endures", P0, Zone.Hand), "{1}{G}");
        Assert.Equal((0, 0, 40), (On(game, "Rock", P1), On(game, "Plains", P1), Library(game, P1)));
    }

    [Theory]
    [InlineData("Nick Fury, Agent of S.H.I.E.L.D.", true, "Bonesplitter", "{U}{B}{R}{G}")]
    [InlineData("Nick Fury, Agent of S.H.I.E.L.D.", false, "Smuggler's Copter", "{W}{U}{B}{R}{G}")]
    [InlineData("Nick Fury, Agent of S.H.I.E.L.D.", true, "Champ", "{U}{B}{R}{G}")]
    public void Nick_Fury_powers_up_once_and_brings_help(string name, bool now, string found, string cost)
    {
        var me = new Mind(found);
        var game = Open(me);
        var nick = Play(game, name, "{W}");
        Assert.Equal("2/1 White Creature Hero Human Spy", Looks(game, nick));
        var all = Lay(game, "top Bruce Banner // The Incredible Hulk, top Foe 2/2, top Shock, top Opt, top Bonesplitter, top Champ 1/1 Hero, top Smuggler's Copter, top Sol Ring");
        if (!now) Next(game, P0);
        Pay(game, nick, cost);
        Assert.Equal(("4/3", "Bonesplitter|Champ|Smuggler's Copter"), (PT(game, nick), me.Seen[0]));
        Assert.Equal((1, 0, 48), (On(game, found), Hand(game), Library(game) + On(game, found)));
        Assert.Equal(all[0], game.P0().Library[0]);
        Assert.Equal(6, game.P0().Library.TakeLast(6).Count(all.Contains));
        Next(game, P0);
        Assert.False(Offered(game, nick, "{W}{U}{B}{R}{G}{9}"));
    }

    [Theory]
    [InlineData("Nick Fury, Agent of S.H.I.E.L.D.", null, "8/8", 1)]
    [InlineData("Nick Fury, Agent of S.H.I.E.L.D.", "transform", "1/1", 1)]
    [InlineData("Nick Fury, Agent of S.H.I.E.L.D.", "Put|may", null, 0)]
    public void Nick_Fury_may_transform_a_double_faced_Hero(string name, string no, string stats, int there)
    {
        var me = new Mind(there == 1 ? "Bruce Banner" : "-", no: no);
        var game = Open(me);
        var nick = Put(game, name);
        Next(game, P0);
        var bruce = Top(game, "Bruce Banner // The Incredible Hulk");
        Pay(game, nick, "{W}{U}{B}{R}{G}");
        Assert.Equal(there == 1 ? Zone.Battlefield : Zone.Library, In(game, bruce));
        if (there == 1)
            Assert.Equal(stats, PT(game, bruce));
    }

    [Theory]
    [InlineData("Wurmquake", 3, 0, 2)]
    [InlineData("Wurmquake", 2, 5, 1)]
    public void Wurmquake_makes_Wurms_as_big_as_the_mana_spent(string name, int theirs, int mine, int wurms)
    {
        var game = Open();
        Poison(game, P1, theirs);
        Poison(game, P0, mine);
        var card = Play(game, name, "{4}{G}{G}");
        Assert.Equal((wurms, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(Tokens(game), x => Assert.Equal(("6/6 Green Creature Phyrexian Wurm", true), (Looks(game, x.Id), Has(game, x.Id, "Trample"))));
        Fight(game, [Tokens(game)[0].Id]);
        Assert.Equal((theirs + 1, 14), (game.P1().Poison, Life(game, P1)));
        foreach (var token in Tokens(game)) game.MoveToZone(token.Id, Zone.Exile);
        Begin(game, Step.Main2);
        Buy(game, card, "{8}{G}{G}", "flashback");
        Assert.Equal((2, Zone.Exile), (Tokens(game).Count, In(game, card)));
        Assert.All(Tokens(game), x => Assert.Equal("10/10", PT(game, x.Id)));
    }

    [Theory]
    [InlineData("Impending Flux", false, false, 1)]
    [InlineData("Impending Flux", false, true, 2)]
    [InlineData("Impending Flux", true, false, 2)]
    [InlineData("Impending Flux", true, true, 3)]
    public void Impending_Flux_counts_spells_cast_from_elsewhere(string name, bool foretold, bool before, int damage)
    {
        var game = Open();
        var flux = Put(game, name, P0, Zone.Hand);
        if (foretold)
        {
            Buy(game, flux, "{2}", "foretell");
            Assert.Null(Way(game, flux, "{1}{R}{R}", "foretold"));
            Next(game, P0);
        }
        var all = Lay(game, "Mine 9/9, their Foe 9/9, their Other 9/9, their Rock is Artifact, grave Think Twice");
        Cast(game, "Opt");
        if (before) Buy(game, all[4], "{2}{U}", "flashback");
        Buy(game, flux, foretold ? "{1}{R}{R}" : "{2}{R}", foretold ? "foretold" : "");
        Assert.Equal(($"20:{20 - damage}", 0, damage, damage), (Lives(game), Damage(game, all[0]), Damage(game, all[1]), Damage(game, all[2])));
    }

    [Theory]
    [InlineData("Tempt with Discovery", true, 2)]
    [InlineData("Tempt with Discovery", false, 1)]
    public void Tempt_with_Discovery_tempts_the_opponent(string name, bool taken, int mine)
    {
        var (me, them) = (new Mind("Maze of Ith;Wastes"), new Mind("Tundra", yes: taken));
        var game = Open(me, them);
        Lay(game, "top Maze of Ith, top Wastes, top Shock, their top Tundra");
        var log = game.Log.OfType<LibraryShuffled>().Count();
        Play(game, name, "{3}{G}");
        Assert.Equal((1, mine - 1, taken ? 1 : 0), (On(game, "Maze of Ith"), On(game, "Wastes"), On(game, "Tundra", P1)));
        Assert.Equal((43 - mine, taken ? 40 : 41, "Forest|Maze of Ith|Wastes"), (Library(game), Library(game, P1), Different(me.Seen[0])));
        Assert.False(Tapped(game, Of(game, "Maze of Ith")));
        Assert.Equal(taken ? "True,True" : "True,False", string.Join(",", new[] { P0, P1 }.Select(p => game.Log.OfType<LibraryShuffled>().Skip(log).Any(x => x.Player == p))));
    }

    [Theory]
    [InlineData("Osseous Sticktwister", "Rock", "Rock", 20, 20, 1, 1)]
    [InlineData("Osseous Sticktwister", "Shock", "Shock", 20, 20, 1, 1)]
    [InlineData("Osseous Sticktwister", "", "", 23, 17, 2, 1)]
    public void Osseous_Sticktwister_takes_a_permanent_a_card_or_life(string name, string gives, string gone, int life, int theirs, int kept, int lands)
    {
        var them = new Mind(gives, says: gives switch { "Rock" => "sacrifice", "Shock" => "discard", _ => "" }, yes: gives != "");
        var game = Open(null, them);
        var it = Play(game, name, "{1}{B}");
        Assert.Equal(("2/2 Black Artifact Creature Scarecrow", true), (Looks(game, it), Has(game, it, "Lifelink")));
        Lay(game, "grave Shock, grave Divination, grave Rock is Artifact, their Plains, their Rock is Artifact, their hand Shock");
        Combat(game, Step.End, []);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0);
        Put(game, Bear, P0, Zone.Graveyard);
        Count(game, it, "+1/+1", 1);
        Combat(game, Step.End, []);
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
        Assert.Equal((kept, lands, gone), (On(game, "Rock", P1) + Hand(game, P1), On(game, "Plains", P1), Names(game, game.P1().Graveyard)));
    }

    [Fact]
    public void Osseous_Sticktwister_waits_for_your_own_end_step()
    {
        var game = Open();
        Put(game, "Osseous Sticktwister");
        Lay(game, "grave Shock, grave Divination, grave Rock is Artifact, grave Mine 2/2");
        Next(game, P1);
        Combat(game, Step.End, []);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0);
        Combat(game, Step.End, []);
        Assert.Equal("22:18", Lives(game));
    }

    [Theory]
    [InlineData("Goliath Hatchery", 3, "Phyrexian Beast", 1)]
    [InlineData("Goliath Hatchery", 3, "Skrelv, Defector Mite", 2)]
    [InlineData("Goliath Hatchery", 3, "Mine", 0)]
    [InlineData("Goliath Hatchery", 2, "", 0)]
    public void Goliath_Hatchery_draws_by_the_toxic_of_one_creature(string name, int poison, string chosen, int drawn)
    {
        var me = new Mind(chosen);
        var game = Open(me);
        Play(game, name, "{4}{G}{G}");
        Assert.Equal(2, Tokens(game).Count);
        var beast = Tokens(game)[0].Id;
        Assert.Equal("3/3 Green Creature Beast Phyrexian", Looks(game, beast));
        Fight(game, [beast]);
        Assert.Equal((17, 1), (Life(game, P1), game.P1().Poison));
        var all = Lay(game, "Mine 2/2, Skrelv; Defector Mite, their Foe 2/2, Prosthetic Injector");
        game.Emit(new Attached(all[3], all[1]));
        Poison(game, P1, poison - 1);
        Poison(game, P0, 4);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((drawn, poison == 3 ? 1 : 0), (Hand(game), me.Seen.Count));
        if (poison == 3)
            Assert.DoesNotContain("Foe", me.Seen[0]);
    }

    [Theory]
    [InlineData("Aurora Awakener", "", "Serra Angel", "Forest|Forest|Forest", 45)]
    [InlineData("Aurora Awakener", "White 1/1 Bear {W}, Duo 1/1 Bear {U}{B}, their Red 1/1 Bear {R}", "Maze of Ith|Serra Angel|Sol Ring|Wastes", "Maze of Ith|Shock|Wastes", 44)]
    public void Aurora_Awakener_puts_in_permanents_by_your_colors(string name, string board, string revealed, string last, int library)
    {
        var me = new Mind(board == "" ? "Serra Angel" : "Serra Angel|Sol Ring");
        var game = Open(me);
        Lay(game, board);
        var all = Lay(game, "top Mine 2/2, top Wastes, top Sol Ring, top Maze of Ith, top Shock, top Serra Angel");
        var it = Play(game, name, "{6}{G}");
        Assert.Equal(("7/7 Green Creature Druid Giant", true), (Looks(game, it), Has(game, it, "Trample")));
        Assert.Equal((revealed, last, library), (me.Seen[0], LastOf(game, 3), Library(game)));
        Assert.Equal((Zone.Battlefield, board != "" ? Zone.Battlefield : Zone.Library, Zone.Library), (In(game, all[5]), In(game, all[2]), In(game, all[0])));
    }

    [Theory]
    [InlineData("Elemental Expressionist", "Murder", "{1}{B}{B}", 1)]
    [InlineData("Elemental Expressionist", "Unsummon", "{U}", 1)]
    [InlineData("Elemental Expressionist", "Unsummon", "{U}", 2)]
    public void Elemental_Expressionist_turns_what_leaves_into_an_Elemental(string name, string removal, string cost, int times)
    {
        var me = new Mind(string.Join(";", Enumerable.Repeat("P1;Mine", times)) + ";Mine;Other");
        var game = Open(me);
        var it = Buy(game, name, "{U}{R}{U}{R}", more: true);
        Assert.Equal("4/4 Blue Red Creature Orc Wizard", Looks(game, it));
        var all = Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2");
        for (var i = 0; i < times; i++)
            Buy(game, "Lightning Bolt", "{R}");
        Assert.Empty(Tokens(game));
        Assert.Equal("Elemental Expressionist|Mine|Other", me.Seen[1]);
        Buy(game, removal, cost);
        Assert.Equal((Zone.Exile, times), (In(game, all[0]), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("4/4 Blue Red Creature Elemental", Looks(game, x.Id)));
        Next(game, P1);
        Dies(game, all[1]);
        Assert.Equal((Zone.Graveyard, times), (In(game, all[1]), Tokens(game).Count));
    }

    [Fact]
    public void Elemental_Expressionist_hears_a_creature_spell_not_at_all_and_a_token_too()
    {
        var me = new Mind("Mine;Goblin;Goblin");
        var game = Open(me);
        Put(game, "Elemental Expressionist");
        Cast(game, Creature("Mine"));
        Assert.Empty(me.Seen);
        Cast(game, "Dragon Fodder");
        Cast(game, "Murder");
        Assert.Equal("Elemental|Goblin", string.Join("|", Tokens(game).Select(x => x.Card.Name).Order()));
    }

    [Fact]
    public void Zimone_Mystery_Unraveler_manifests_dread_then_turns_up()
    {
        var me = new Mind("Serra Angel;Forest");
        var game = Open(me);
        var it = Play(game, "Zimone, Mystery Unraveler", "{2}{G}{U}");
        Assert.Equal("3/3 Blue Green Creature Human Wizard", Looks(game, it));
        var all = Lay(game, "top Shock, top Serra Angel");
        Lay(game, "their Forest");
        Assert.DoesNotContain(game.State.Battlefield, x => x.FaceDown);
        PlayLand(game, "Forest");
        Assert.Equal((Zone.Battlefield, true, "2/2 Colorless Creature", Zone.Graveyard), (In(game, all[1]), game.State.Object(all[1]).FaceDown, Looks(game, all[1]), In(game, all[0])));
        Pool(game, "");
        Lay(game, "Forest");
        Assert.Equal((false, "4/4 White Creature Angel", 1), (game.State.Object(all[1]).FaceDown, Looks(game, all[1]), game.P0().Graveyard.Count));
        Next(game, P1);
        Lay(game, "Forest");
        Assert.Equal((1, 2), (game.State.Battlefield.Count(x => x.FaceDown), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Zimone_Mystery_Unraveler_need_not_turn_anything_up()
    {
        var game = Open(new Mind("Serra Angel", yes: false));
        Put(game, "Zimone, Mystery Unraveler");
        var all = Lay(game, "top Shock, top Serra Angel");
        Lay(game, "Forest");
        Lay(game, "Forest");
        Assert.True(game.State.Object(all[1]).FaceDown);
    }

    [Theory]
    [InlineData("Taigam, Master Opportunist", "Lightning Bolt", "{R}")]
    [InlineData("Taigam, Master Opportunist", "Serra Angel", "{3}{W}{W}")]
    public void Taigam_Master_Opportunist_copies_the_second_spell_and_suspends_it(string name, string second, string cost)
    {
        var bolt = second == "Lightning Bolt";
        var game = Open(new Mind(bolt ? "P1;P1;P1" : ""));
        var it = Play(game, name, "{1}{U}");
        Assert.Equal("2/2 Blue Creature Human Monk", Looks(game, it));
        var spell = Buy(game, second, cost);
        Assert.Equal((Zone.Exile, 4), (In(game, spell), Counters(game, spell, "time")));
        Assert.Equal((bolt ? 17 : 20, bolt ? 0 : 1), (Life(game, P1), Tokens(game).Count(x => x.Card.Name == second)));
        Cast(game, "Sol Ring");
        Assert.Equal(1, On(game, "Sol Ring"));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(4, Counters(game, spell, "time"));
        foreach (var left in new[] { 3, 2, 1 })
        {
            Next(game, P0, Step.Upkeep);
            Assert.Equal((Zone.Exile, left), (In(game, spell), Counters(game, spell, "time")));
        }
        Next(game, P0, Step.Upkeep);
        Assert.Equal((bolt ? 14 : 20, bolt ? Zone.Graveyard : Zone.Battlefield), (Life(game, P1), In(game, spell)));
        if (!bolt)
            Assert.True(Has(game, spell, "Haste"));
    }

    [Theory]
    [InlineData("Magister of Worth", "grace", "grace", "Battlefield,Battlefield,Battlefield,Graveyard,Battlefield,Battlefield")]
    [InlineData("Magister of Worth", "grace", "condemnation", "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard")]
    [InlineData("Magister of Worth", "condemnation", "condemnation", "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Magister_of_Worth_is_put_to_the_vote(string name, string mine, string theirs, string zones)
    {
        var (me, them) = (new Mind(says: mine), new Mind(says: theirs));
        var game = Open(me, them);
        var all = Lay(game, "grave One 1/1, grave Two 1/1, their grave Foe 1/1, grave Shock, Mine 2/2, their Other 2/2, Rock is Artifact");
        var it = Play(game, name, "{4}{W}{B}");
        Assert.Equal(("4/4 White Black Creature Angel", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.Equal((zones, Zone.Battlefield, 1, 1), (Zones(game, all[..6]), In(game, all[6]), me.Options.Count, them.Options.Count));
        if (zones.StartsWith("B"))
            Assert.Equal(P1, game.State.Object(all[2]).Controller);
    }

    [Theory]
    [InlineData("Phabine, Boss's Confidant", "Wastes", "Wastes", 2, 0)]
    [InlineData("Phabine, Boss's Confidant", "Wastes", "Shock", 1, 1)]
    [InlineData("Phabine, Boss's Confidant", "Shock", "Opt", 0, 2)]
    public void Phabine_Bosss_Confidant_parleys(string name, string mine, string theirs, int citizens, int more)
    {
        var game = Open();
        var it = Play(game, name, "{3}{R}{G}{W}");
        Assert.Equal("3/6 White Red Green Creature Advisor Cat", Looks(game, it));
        var all = Lay(game, $"Mine 2/2, their Foe 2/2, top {mine}, their top {theirs}");
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Next(game, P0);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((citizens, $"{2 + more}/{2 + more}", "2/2", $"{3 + more}/{6 + more}"), (Tokens(game).Count, PT(game, all[0]), PT(game, all[1]), PT(game, it)));
        Assert.Equal((mine, theirs), (HandOf(game), HandOf(game, P1)));
        foreach (var token in Tokens(game))
            Assert.Equal(($"{1 + more}/{1 + more} White Green Creature Citizen", true), (Looks(game, token.Id), Has(game, token.Id, "Haste")));
        Assert.False(Has(game, all[0], "Haste"));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, all[0]));
    }

    [Theory]
    [InlineData("Tivit, Seller of Secrets", "evidence;evidence", "bribery", 2, 1)]
    [InlineData("Tivit, Seller of Secrets", "bribery;evidence", "bribery", 1, 2)]
    public void Tivit_Seller_of_Secrets_votes_twice(string name, string mine, string theirs, int clues, int treasures)
    {
        var (me, them) = (new Mind(says: mine + ";" + mine), new Mind(says: theirs + ";" + theirs));
        var game = Open(me, them);
        var it = Play(game, name, "{3}{W}{U}{B}");
        Assert.Equal(("6/6 White Blue Black Creature Rogue Sphinx", true, true), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Ward")));
        Assert.Equal((clues, treasures, 0), (On(game, "Clue"), On(game, "Treasure"), Tokens(game, P1).Count));
        Fight(game, [it]);
        Assert.Equal((2 * clues, 2 * treasures, 14), (On(game, "Clue"), On(game, "Treasure"), Life(game, P1)));
        Assert.Equal((4, 2), (me.Options.Count, them.Options.Count));
    }

    [Theory]
    [InlineData("Tivit, Seller of Secrets", 2, Zone.Battlefield)]
    [InlineData("Tivit, Seller of Secrets", 3, Zone.Graveyard)]
    public void Tivit_Seller_of_Secrets_need_not_vote_again_and_wards(string name, int mana, Zone zone)
    {
        var (me, them) = (new Mind(says: "evidence;Don't vote again"), new Mind($"{name}", says: "evidence"));
        var game = Open(me, them);
        var it = Enter(game, name);
        Assert.Equal((2, 0), (On(game, "Clue"), On(game, "Treasure")));
        Next(game, P1);
        Buy(game, "Murder", $"{{1}}{{B}}{{B}}{{{mana}}}", by: P1, more: true, left: mana);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Jeska_Thrice_Reborn_enters_with_nothing_without_a_commander()
    {
        var game = Open();
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Jeska, Thrice Reborn", "{2}{R}")));
    }

    static ObjectId Jeska(Game game, int loyalty)
    {
        var jeska = Put(game, "Jeska, Thrice Reborn");
        game.Emit(new CountersChanged(jeska, "loyalty", loyalty));
        return jeska;
    }

    [Fact]
    public void Jeska_Thrice_Reborn_triples_combat_damage_to_you_until_your_next_turn()
    {
        var game = Open(new Mind("Mine"));
        var all = Lay(game, "Mine 2/2, Other 2/2, their Foe 2/9");
        var jeska = Jeska(game, 3);
        Loyal(game, jeska, 0);
        Fight(game, [all[0], all[1]]);
        Assert.Equal("20:12", Lives(game));
        Hit(game, all[0], P1, 1, false);
        Assert.Equal(11, Life(game, P1));
        game.Emit(new Untapped(all[0]));
        Fight(game, [all[0]], (all[2], all[0]));
        Assert.Equal((11, 2), (Life(game, P1), Damage(game, all[2])));
        Next(game, P1);
        Hit(game, all[0], P1, 1);
        Assert.Equal(8, Life(game, P1));
        Next(game, P0);
        Hit(game, all[1], P1, 1);
        Hit(game, all[0], P1, 1);
        Assert.Equal(6, Life(game, P1));
    }

    [Theory]
    [InlineData("Jeska, Thrice Reborn", "P1|Foe|Other", 2)]
    [InlineData("Jeska, Thrice Reborn", "Foe", 3)]
    public void Jeska_Thrice_Reborn_deals_X_to_each_of_three(string name, string aims, int x)
    {
        var me = new Mind(aims, numbers: $"{x}");
        var game = Open(me);
        var all = Lay(game, "their Foe 9/9, their Other 9/9, Mine 9/9");
        var jeska = Jeska(game, 4);
        Assert.Equal(name, game.State.Object(jeska).Card.Name);
        game.Take(Abilities(game, jeska).Single(a => a.Text.StartsWith("[−X]")), P0);
        Settle(game);
        Assert.Equal(4 - x, Loyalty(game, jeska));
        Assert.Equal((aims.Contains("P1") ? 20 - x : 20, x, aims.Contains("Other") ? x : 0, 0), (Life(game, P1), Damage(game, all[0]), Damage(game, all[1]), Damage(game, all[2])));
    }

    [Fact]
    public void Kaito_Bane_of_Nightmares_is_a_Ninja_on_your_turn()
    {
        var game = Open(new Mind("Foe;P1"));
        var it = Play(game, "Kaito, Bane of Nightmares", "{2}{U}{B}");
        Assert.Equal((4, "3/4 Blue Black Creature Ninja", true), (Loyalty(game, it), Looks(game, it), Has(game, it, "Hexproof")));
        Hit(game, it, it, 1);
        Assert.Equal((4, 1), (Loyalty(game, it), Damage(game, it)));
        Loyal(game, it, 1);
        Assert.Equal("4/5", PT(game, it));
        var other = Lay(game, "Mine 1/1 Ninja, Other 1/1, their Foe 1/1 Ninja");
        Assert.Equal("2/2,1/1,1/1", string.Join(",", other.Select(x => PT(game, x))));
        Next(game, P1);
        Assert.Equal((false, false, true), (Now(game, it).Types.Contains("Creature"), Has(game, it, "Hexproof"), Now(game, it).Types.Contains("Planeswalker")));
        Hit(game, other[2], it, 1);
        Assert.Equal(4, Loyalty(game, it));
        game.MoveToZone(it, Zone.Graveyard);
        Assert.Equal("2/2", PT(game, other[0]));
    }

    [Theory]
    [InlineData("Kaito, Bane of Nightmares", true, 1)]
    [InlineData("Kaito, Bane of Nightmares", false, 0)]
    public void Kaito_Bane_of_Nightmares_surveils_and_draws_for_lost_life(string name, bool lost, int drawn)
    {
        var game = Open(new Mind("Shock"));
        var it = Put(game, name);
        var all = Lay(game, "top Opt, top Shock, top Divination");
        if (lost)
        {
            game.Emit(new LifeChanged(P1, -1, "test"));
            game.Emit(new LifeChanged(P1, 3, "test"));
        }
        game.Emit(new LifeChanged(P0, -1, "test"));
        Loyal(game, it, 0);
        Assert.Equal(1, game.Log.OfType<Scryed>().Count(x => x.Surveil && x.Top.Count + x.Bottom.Count == 2));
        Assert.Equal((Zone.Graveyard, drawn, 4), (In(game, all[1]), Hand(game), Loyalty(game, it)));
    }

    [Fact]
    public void Kaito_Bane_of_Nightmares_comes_by_ninjutsu_and_stuns()
    {
        var game = Open(new Mind("Foe"));
        var all = Lay(game, "Sneak 1/1, their Foe 2/2");
        var it = Put(game, "Kaito, Bane of Nightmares", zone: Zone.Hand);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [all[0]]);
        Pay(game, it, "{1}{U}{B}");
        Assert.Equal((Zone.Hand, Zone.Battlefield, true), (In(game, all[0]), In(game, it), Tapped(game, it)));
        Combat(game, Step.CombatDamage, [all[0]]);
        Assert.Equal(17, Life(game, P1));
        Combat(game, Step.EndCombat, []);
        Begin(game, Step.Main2);
        Loyal(game, it, -2);
        Assert.Equal((true, 2, 2), (Tapped(game, all[1]), Counters(game, all[1], "stun"), Loyalty(game, it)));
        foreach (var (stun, tapped) in new[] { (1, true), (0, true), (0, false) })
        {
            Untaps(game, P1);
            Assert.Equal((stun, tapped), (Counters(game, all[1], "stun"), Tapped(game, all[1])));
        }
    }

    [Fact]
    public void Kaya_Ghost_Haunter_haunts_and_comes_back()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var it = Play(game, "Kaya, Ghost Haunter", "{2}{W}{B}");
        Assert.Equal(3, Loyalty(game, it));
        var foe = Lay(game, "their Foe 2/2")[0];
        Loyal(game, it, 0);
        Assert.Equal(Zone.Exile, In(game, it));
        Next(game, P0);
        Assert.Equal(Zone.Exile, In(game, it));
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, 3, P0), (In(game, it), Loyalty(game, it), game.State.Object(it).Controller));
    }

    [Fact]
    public void Kaya_Ghost_Haunter_hurts_the_owner_of_the_haunted()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var it = Put(game, "Kaya, Ghost Haunter");
        Lay(game, "their Foe 2/2, their Other 2/2, Mine 2/2");
        Loyal(game, it, -1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Begin(game, Step.Main1);
        Loyal(game, it, 0);
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("20:17", "Foe"), (Lives(game), me.Seen[^1]));
        Dies(game, Of(game, "Foe", P1));
        Assert.Equal(1, On(game, "Kaya, Ghost Haunter"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Kaya_Ghost_Haunter_takes_the_haunted_while_it_is_haunted()
    {
        var game = Open(new Mind("Foe"));
        var it = Put(game, "Kaya, Ghost Haunter");
        var foe = Lay(game, "their Foe 2/2, their Other 2/2")[0];
        Loyal(game, it, -2);
        Loyal(game, it, 0);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        Next(game, P1);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(P1, game.State.Object(foe).Controller);
    }


    [Theory]
    [InlineData("Tamiyo, Compleated Sage", "{2}{G}{G}{U}", 5, 20)]
    [InlineData("Tamiyo, Compleated Sage", "{2}{G}{U}{U}", 5, 20)]
    [InlineData("Tamiyo, Compleated Sage", "{2}{G}{U}", 3, 18)]
    public void Tamiyo_Compleated_Sage_taps_and_holds(string name, string mana, int loyalty, int life)
    {
        var game = Open(new Mind("Foe"));
        var it = Buy(game, name, mana, more: true);
        Assert.Equal((loyalty, life), (Loyalty(game, it), Life(game)));
        var all = Lay(game, "their Foe 2/2, their Rock is Artifact, their Spell is Enchantment, tapped Mine 2/2");
        Loyal(game, it, 1);
        Assert.Equal("True,False", string.Join(",", all[..2].Select(x => Tapped(game, x))));
        Untaps(game, P1);
        Assert.True(Tapped(game, all[0]));
        Untaps(game, P0);
        Untaps(game, P1);
        Assert.False(Tapped(game, all[0]));
    }

    [Fact]
    public void Tamiyo_Compleated_Sage_need_not_tap_anything()
    {
        var me = new Mind("-");
        var game = Open(me);
        var it = Put(game, "Tamiyo, Compleated Sage");
        var all = Lay(game, "their Foe 2/2, their Rock is Artifact, their Spell is Enchantment");
        Loyal(game, it, 1);
        Assert.Equal(("Foe|Rock", 0), (me.Seen[0], all.Count(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData("Tamiyo, Compleated Sage", 2, "Mine", "Mine|Spell")]
    [InlineData("Tamiyo, Compleated Sage", 5, "Serra Angel", "Serra Angel")]
    public void Tamiyo_Compleated_Sage_copies_a_card_of_mana_value_X(string name, int x, string target, string offered)
    {
        var me = new Mind(target, numbers: $"{x}");
        var game = Open(me);
        var it = Enter(game, name);
        var all = Lay(game, "grave Mine 3/2, grave Spell is Enchantment {1}{W}, grave Divination, grave Counterspell, grave Serra Angel, grave Forest, their grave Foe 2/2");
        game.Take(Abilities(game, it).Single(a => a.Text.StartsWith("[−X]")), P0);
        Settle(game);
        var token = Assert.Single(Tokens(game));
        Assert.Equal((target, offered), (token.Card.Name, me.Seen[0]));
        Assert.Equal(Zone.Exile, In(game, all.Single(c => game.State.Object(c).Card.Name == target)));
        Assert.Equal(x == 2 ? "3/2 Green Creature Bear" : "4/4 White Creature Angel", Looks(game, token.Id));
    }

    [Fact]
    public void Tamiyo_Compleated_Sage_makes_her_Notebook()
    {
        var game = Open();
        var it = Put(game, "Tamiyo, Compleated Sage");
        Loyal(game, it, -7, 7);
        var book = Assert.Single(Tokens(game));
        Assert.Equal(("Tamiyo's Notebook", "Colorless Artifact Book", true), (book.Card.Name, Looks(game, book.Id), Now(game, book.Id).Supertypes.Contains("Legendary")));
        Play(game, "Serra Angel", "{1}{W}{W}");
        var hand = Hand(game);
        Pay(game, book.Id, "{T}");
        Assert.Equal(hand + 1, Hand(game));
        var theirs = Put(game, "Serra Angel", P1, Zone.Hand);
        Next(game, P1);
        Assert.False(Castable(game, theirs, "{1}{W}{W}", P1));
    }

    [Theory]
    [InlineData("Vivien, Monsters' Advocate", "reach")]
    [InlineData("Vivien, Monsters' Advocate", "vigilance")]
    [InlineData("Vivien, Monsters' Advocate", "trample")]
    public void Vivien_Monsters_Advocate_makes_a_Beast_with_a_counter(string name, string kind)
    {
        var me = new Mind(says: kind);
        var game = Open(me);
        var it = Play(game, name, "{3}{G}{G}");
        Assert.Equal(3, Loyalty(game, it));
        Loyal(game, it, 1);
        var beast = Assert.Single(Tokens(game)).Id;
        Assert.Equal("3/3 Green Creature Beast", Looks(game, beast));
        Assert.Equal((1, "1/3"), (Counters(game, beast, kind), $"{new[] { "Reach", "Vigilance", "Trample" }.Count(x => Has(game, beast, x))}/{me.Options[0].Split(" / ").Length}"));
        Assert.True(Has(game, beast, char.ToUpperInvariant(kind[0]) + kind[1..]));
    }

    [Theory]
    [InlineData("Vivien, Monsters' Advocate", "Mine 2/2", true)]
    [InlineData("Vivien, Monsters' Advocate", "Shock", false)]
    [InlineData("Vivien, Monsters' Advocate", "Forest", false)]
    public void Vivien_Monsters_Advocate_casts_creatures_from_the_top(string name, string top, bool can)
    {
        var game = Open();
        Put(game, name);
        var all = Lay(game, $"top Deep 2/2, top {top}");
        Assert.Equal((can, false), (CanCast(game, all[1]), CanCast(game, all[0])));
        Assert.Equal((true, false), (game.State.Object(all[1]).IsKnownTo(P0), game.State.Object(all[1]).IsKnownTo(P1)));
        if (!can) return;
        Buy(game, all[1], "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, all[1]));
        Next(game, P1);
        Assert.False(CanCast(game, all[0]));
    }

    [Fact]
    public void Vivien_Monsters_Advocate_finds_a_lesser_creature()
    {
        var me = new Mind("Small");
        var game = Open(me);
        var it = Put(game, "Vivien, Monsters' Advocate");
        Lay(game, "top Small 1/1 Bear {2}{G}, top Equal 1/1 Bear {3}{G}, top Shock, top Opt");
        Loyal(game, it, -2);
        Cast(game, "Divination");
        Assert.Empty(me.Seen);
        Cast(game, Creature("Big", 4, 4, cost: "{2}{G}{G}"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("Small", 1, 0), (me.Seen[0], On(game, "Small"), On(game, "Big")));
        Settle(game);
        Cast(game, Creature("Next", 4, 4, cost: "{2}{G}{G}"));
        Assert.Equal((1, 1, 1), (me.Seen.Count, On(game, "Big"), On(game, "Next")));
        Loyal(game, it, 1);
        Loyal(game, it, -2);
        Next(game, P1);
        Next(game, P0);
        Cast(game, Creature("Late", 4, 4, cost: "{2}{G}{G}"));
        Assert.Single(me.Seen);
    }

    [Fact]
    public void Chandra_Heart_of_Fire_trades_the_hand_for_three_cards()
    {
        var game = Open(new Mind("P1;P1"));
        var it = Play(game, "Chandra, Heart of Fire", "{3}{R}{R}");
        Assert.Equal(5, Loyalty(game, it));
        var all = Lay(game, "hand Opt, hand Divination, top Deep 2/2, top Shock, top Mine 2/2, top Wastes");
        Loyal(game, it, 1, says: "iscard your hand");
        Assert.Equal("Graveyard,Graveyard,Library,Exile,Exile,Exile", Zones(game, all));
        Buy(game, all[3], "{R}");
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == all[5]), P0);
        Assert.Equal((18, 1), (Life(game, P1), On(game, "Wastes")));
        Assert.True(CanCast(game, all[4]));
        Next(game, P1);
        Assert.False(CanCast(game, all[4]));
        Next(game, P0);
        Assert.False(CanCast(game, all[4]));
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("2 damage")), P0);
        Settle(game);
        Assert.Equal((16, 7), (Life(game, P1), Loyalty(game, it)));
    }

    [Fact]
    public void Chandra_Heart_of_Fire_burns_all_her_red_spells()
    {
        var me = new Mind("Shock|Lava Axe;P1;P1");
        var game = Open(me);
        var it = Put(game, "Chandra, Heart of Fire");
        var all = Lay(game, "grave Shock, grave Divination, grave Mine 2/2 Bear {R}, top Lava Axe, top Counterspell, top Tarfire, top Goblin 1/1 Goblin {R}");
        Loyal(game, it, -9, 9, settle: false);
        game.Emit(new PoolEmptied(P0));
        Settle(game);
        Assert.Equal("Lava Axe|Shock|Tarfire", string.Join("|", me.Seen.TakeWhile(x => !x.Contains('P')).SelectMany(x => x.Split('|')).Distinct().Order()));
        Assert.Equal("Exile,Graveyard,Graveyard,Exile,Library,Library,Library", Zones(game, all));
        Assert.Equal((6, 6), (game.P0().Pool.Total, game.P0().Pool.Colored.GetValueOrDefault(Color.Red)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == all[0]), P0);
        Settle(game);
        Assert.Equal((18, 5), (Life(game, P1), game.P0().Pool.Total));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == all[3]), P0);
        Settle(game);
        Assert.Equal((13, 0, Zone.Graveyard), (Life(game, P1), game.P0().Pool.Total, In(game, all[3])));
    }

    [Fact]
    public void Chandra_Heart_of_Fire_lets_them_be_cast_this_turn_only()
    {
        var game = Open(new Mind("Shock"));
        var it = Put(game, "Chandra, Heart of Fire");
        var shock = Put(game, "Shock", zone: Zone.Graveyard);
        Loyal(game, it, -9, 9);
        Assert.True(CanCast(game, shock));
        Next(game, P1);
        Assert.False(CanCast(game, shock));
    }

    [Theory]
    [InlineData("Jared Carthalion", "One|Two", "1,2,0", "0")]
    [InlineData("Jared Carthalion", "Five|Zero", "0,0,0", "5")]
    public void Jared_Carthalion_grows_creatures_by_their_colors(string name, string aims, string counters, string five)
    {
        var game = Open(new Mind(aims));
        var it = Play(game, name, "{W}{U}{B}{R}{G}");
        Assert.Equal(5, Loyalty(game, it));
        var all = Lay(game, "One 1/1 Bear {3}{G}, their Two 1/1 Bear {W}{U}, Zero 1/1 Bear {3}, Five 1/1 Bear {W}{U}{B}{R}{G}");
        Loyal(game, it, -3);
        Assert.Equal((counters, five), (string.Join(",", all[..3].Select(x => Counters(game, x))), $"{Counters(game, all[3])}"));
        Loyal(game, it, 1);
        var kavu = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/3 White Blue Black Red Green Creature Kavu", true), (Looks(game, kavu), Has(game, kavu, "Trample")));
    }

    [Theory]
    [InlineData("Jared Carthalion", "Two", 1, 0)]
    [InlineData("Jared Carthalion", "Five", 2, 2)]
    public void Jared_Carthalion_returns_a_multicolored_card(string name, string target, int hand, int treasures)
    {
        var me = new Mind(target);
        var game = Open(me);
        var it = Put(game, name);
        Lay(game, "grave One 1/1 Bear {3}{G}, grave Two 1/1 Bear {W}{U}, grave Zero 1/1 Bear {3}, grave Five 1/1 Bear {W}{U}{B}{R}{G}, their grave Foe 1/1 Bear {W}{U}");
        Loyal(game, it, -6, 6);
        Assert.Equal(("Five|Two", hand, treasures), (me.Seen[0], Hand(game), On(game, "Treasure")));
        Assert.Contains(target, HandOf(game));
    }

    [Fact]
    public void Vronos_Masked_Inquisitor_phases_out_others_at_the_end_step()
    {
        var me = new Mind("Ajani Goldmane|Jace Beleren");
        var game = Open(me);
        var it = Play(game, "Vronos, Masked Inquisitor", "{3}{U}{U}");
        Assert.Equal(5, Loyalty(game, it));
        var all = Lay(game, "Ajani Goldmane, Jace Beleren, their Chandra; Heart of Fire, Mine 2/2");
        bool[] Out() => [.. all.Prepend(it).Select(x => game.State.Object(x).PhasedOut)];
        Loyal(game, it, 1);
        Assert.Equal("Ajani Goldmane|Jace Beleren", me.Seen[0]);
        Assert.DoesNotContain(true, Out());
        Combat(game, Step.End, []);
        Assert.Equal([false, true, true, false, false], Out());
        Untaps(game, P1);
        Assert.Equal([false, true, true, false, false], Out());
        Combat(game, Step.End, []);
        Untaps(game, P0);
        Assert.DoesNotContain(true, Out());
        Assert.Equal(4, Loyalty(game, all[0]));
        Combat(game, Step.End, []);
        Assert.DoesNotContain(true, Out());
    }

    [Theory]
    [InlineData("Vronos, Masked Inquisitor", "Foe", "Hand,Battlefield")]
    [InlineData("Vronos, Masked Inquisitor", "-", "Battlefield,Battlefield")]
    public void Vronos_Masked_Inquisitor_returns_one_of_theirs(string name, string aim, string zones)
    {
        var me = new Mind(aim);
        var game = Open(me);
        var it = Put(game, name);
        var all = Lay(game, "their Foe 2/2, their Rock is Artifact, their Plains, Mine 2/2");
        Loyal(game, it, -2);
        Assert.Equal(("Foe|Rock", zones), (me.Seen[0], Zones(game, all[..2])));
    }

    [Theory]
    [InlineData("Vronos, Masked Inquisitor", "Bonesplitter", "9/9 Colorless Artifact Creature Construct Equipment")]
    [InlineData("Vronos, Masked Inquisitor", "Darksteel Myr", "9/9 Colorless Artifact Creature Construct")]
    public void Vronos_Masked_Inquisitor_makes_a_9_9_Construct(string name, string target, string looks)
    {
        var me = new Mind(target);
        var game = Open(me);
        var it = Put(game, name);
        var all = Lay(game, $"{target}, Mine 2/2, their Rock is Artifact, their Foe 9/9");
        if (target == "Bonesplitter") game.Emit(new Attached(all[0], all[1]));
        Loyal(game, it, -7, 8);
        Assert.Equal((target, looks), (me.Seen[0], Looks(game, all[0])));
        Assert.Equal((true, true, null), (Has(game, all[0], "Vigilance"), Has(game, all[0], "Indestructible"), game.State.Object(all[0]).AttachedTo));
        Next(game, P1);
        Next(game, P0);
        Fight(game, [all[0]], (all[3], all[0]));
        Assert.Equal((11, looks), (Life(game, P1), Looks(game, all[0])));
    }

    static (Game Game, ObjectId Jace, ObjectId[] All) Sectors(Mind me = null)
    {
        var game = Open(me ?? new Mind(says: "alpha;beta"), new Mind(says: "alpha;beta"));
        var jace = Play(game, "Space Beleren", "{2}{W}{U}");
        Assert.Equal(3, Loyalty(game, jace));
        return (game, jace, Lay(game, "their Foe 2/2, their Other 2/2, Mine 2/2, Third 2/2"));
    }

    static string Life4(Game game, ObjectId[] all) => string.Join(",", all.Select(x => In(game, x) == Zone.Battlefield ? PT(game, x) : "-"));

    [Fact]
    public void Space_Beleren_keeps_blockers_to_their_own_sector()
    {
        var (game, jace, all) = Sectors();
        Fight(game, [all[2]], (all[1], all[2]));
        Assert.Equal((Zone.Graveyard, 20), (In(game, all[2]), Life(game, P1)));
        (game, jace, all) = Sectors();
        Loyal(game, jace, 1);
        Fight(game, [all[2], all[3]], (all[1], all[2]), (all[0], all[3]));
        Assert.Equal(("2/2,2/2,2/2,2/2", 16), (Life4(game, all), Life(game, P1)));
        foreach (var one in all) game.Emit(new Untapped(one));
        Begin(game, Step.Main2);
        Fight(game, [all[2], all[3]], (all[0], all[2]), (all[1], all[3]));
        Assert.Equal(("-,-,-,-", 16), (Life4(game, all), Life(game, P1)));
    }

    [Fact]
    public void Space_Beleren_keeps_them_to_their_sector_for_the_turn_only()
    {
        var (game, jace, all) = Sectors();
        Loyal(game, jace, 1);
        Next(game, P1);
        Fight(game, [all[0]], (all[3], all[0]));
        Assert.Equal("-,2/2,2/2,-", Life4(game, all));
    }

    [Theory]
    [InlineData("Space Beleren", "alpha", "3/3,2/2,3/3,2/2")]
    [InlineData("Space Beleren", "beta", "2/2,3/3,2/2,3/3")]
    [InlineData("Space Beleren", "gamma", "2/2,2/2,2/2,2/2")]
    public void Space_Beleren_grows_a_sector(string name, string sector, string after)
    {
        var (game, jace, all) = Sectors(new Mind(says: "alpha;beta;" + sector));
        Assert.Equal(name, game.State.Object(jace).Card.Name);
        Loyal(game, jace, -1);
        Assert.Equal(after, Life4(game, all));
    }

    [Theory]
    [InlineData("Space Beleren", "alpha", "-,2/2,-,2/2")]
    [InlineData("Space Beleren", "beta", "2/2,-,2/2,-")]
    public void Space_Beleren_destroys_a_sector(string name, string sector, string after)
    {
        var (game, jace, all) = Sectors(new Mind(says: "alpha;beta;" + sector));
        Assert.Equal(name, game.State.Object(jace).Card.Name);
        Loyal(game, jace, -5, 5);
        Assert.Equal(after, Life4(game, all));
    }

    [Fact]
    public void Chandra_Fire_of_Kaladesh_sparks_after_three_damage()
    {
        var game = Open(new Mind("P1;P1;P1;P1;P1;P1"));
        var it = Play(game, "Chandra, Fire of Kaladesh // Chandra, Roaring Flame", "{1}{R}{R}");
        Assert.Equal("2/2 Red Creature Human Shaman", Looks(game, it));
        Pay(game, it, "{T}");
        Cast(game, "Divination");
        Assert.True(Tapped(game, it));
        Cast(game, "Shock");
        Assert.False(Tapped(game, it));
        Pay(game, it, "{T}");
        Assert.Equal((16, "2/2"), (Life(game, P1), PT(game, it)));
        Cast(game, "Shock");
        Pay(game, it, "{T}", settle: false);
        Settle(game);
        var now = Of(game, "Chandra, Roaring Flame");
        Assert.Equal((13, "Red Planeswalker Chandra", 4), (Life(game, P1), Looks(game, now), Loyalty(game, now)));
    }

    [Theory]
    [InlineData("Chandra, Fire of Kaladesh // Chandra, Roaring Flame", true, "Red Planeswalker Chandra")]
    [InlineData("Chandra, Fire of Kaladesh // Chandra, Roaring Flame", false, "2/2 Red Creature Human Shaman")]
    public void Chandra_Fire_of_Kaladesh_counts_combat_damage_of_this_turn(string name, bool sameTurn, string looks)
    {
        var game = Open(new Mind("P1"));
        var it = Put(game, name);
        Fight(game, [it]);
        game.Emit(new Untapped(it));
        if (!sameTurn) Next(game, P0);
        Begin(game, Step.Main2);
        Pay(game, it, "{T}", settle: false);
        Settle(game);
        Assert.Equal((17, looks), (Life(game, P1), Looks(game, game.State.Battlefield.Single().Id)));
    }

    static ObjectId Roaring(Game game)
    {
        var it = Put(game, "Chandra, Fire of Kaladesh // Chandra, Roaring Flame");
        Hit(game, it, P1, 2, false);
        game.Take(Assert.Single(Abilities(game, it)), P0);
        Settle(game);
        return Of(game, "Chandra, Roaring Flame");
    }

    [Fact]
    public void Chandra_Roaring_Flame_burns()
    {
        var me = new Mind("P1;P1;Foe");
        var game = Open(me);
        var foe = Lay(game, "their Foe 3/3, Mine 3/3")[0];
        var it = Roaring(game);
        Assert.Equal(("P0|P1", 17), (me.Seen[0], Life(game, P1)));
        Loyal(game, it, 1);
        Assert.Equal((15, 5), (Life(game, P1), Loyalty(game, it)));
        Loyal(game, it, -2);
        Assert.Equal((2, "Foe|Mine"), (Damage(game, foe), me.Seen[^1]));
    }

    [Theory]
    [InlineData("Chandra, Roaring Flame", "", 11, 8)]
    [InlineData("Chandra, Roaring Flame", "their Energy Field", 17, 17)]
    public void Chandra_Roaring_Flame_gives_an_emblem_to_whoever_she_hurt(string name, string board, int after, int later)
    {
        var game = Open(new Mind("P1"));
        var it = Roaring(game);
        Assert.Equal(name, game.State.Object(it).Card.Name);
        var field = Lay(game, board);
        Loyal(game, it, -7, 7);
        Assert.Equal((after, after == 11 ? 1 : 0), (Life(game, P1), game.State.Emblems.Count()));
        foreach (var gone in field) game.MoveToZone(gone, Zone.Exile);
        Next(game, P1, Step.Upkeep);
        Assert.Equal($"20:{later}", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal($"20:{later}", Lives(game));
    }

    [Theory]
    [InlineData("Skinshifter", "rhino", "4/4 Green Creature Rhino", "Trample")]
    [InlineData("Skinshifter", "bird", "2/2 Green Creature Bird", "Flying")]
    [InlineData("Skinshifter", "plant", "0/8 Green Creature Plant", "")]
    public void Skinshifter_becomes_something_else(string name, string mode, string looks, string keyword)
    {
        var game = Open(new Mind(modes: mode));
        var it = Play(game, name, "{1}{G}");
        Pay(game, it, "{G}");
        Assert.Equal((looks, keyword), (Looks(game, it), string.Concat(new[] { "Trample", "Flying" }.Where(x => Has(game, it, x)))));
        Assert.False(Offered(game, it, "{G}"));
        Count(game, it, "+1/+1", 1);
        Next(game, P1);
        Assert.Equal(("2/2 Green Creature Human Shaman", ""), (Looks(game, it), string.Concat(new[] { "Trample", "Flying" }.Where(x => Has(game, it, x)))));
        Assert.True(Offered(game, it, "{G}"));
    }

    [Fact]
    public void Vision_Charm_turns_Forests_into_Islands()
    {
        var game = Open(new Mind(modes: "land type", says: "Forest;Island"));
        var all = Lay(game, "Forest, their Forest, their Tropical Island, Swamp, Wastes");
        Buy(game, "Vision Charm", "{U}");
        Assert.Equal("U,U,U,B,C", string.Join(",", all.Select(x => TapsFor(game, x))));
        Next(game, P1);
        Assert.Equal("G,G,GU,B,C", string.Join(",", all.Select(x => TapsFor(game, x))));
    }

    [Theory]
    [InlineData("Vision Charm", "mills", "P1", 4, false)]
    [InlineData("Vision Charm", "phases", "Rock", 0, true)]
    public void Vision_Charm_mills_or_phases_an_artifact_out(string name, string mode, string aim, int milled, bool gone)
    {
        var me = new Mind(aim, mode);
        var game = Open(me);
        var all = Lay(game, "their Rock is Artifact, their Foe 2/2");
        Buy(game, name, "{U}");
        Assert.Equal((aim == "Rock" ? "Rock" : "P0|P1", milled, gone), (me.Seen[0], game.P1().Graveyard.Count, game.State.Object(all[0]).PhasedOut));
        Untaps(game, P1);
        Assert.False(game.State.Object(all[0]).PhasedOut);
    }

    [Theory]
    [InlineData("Dragon's Disciple", "hand Scaly 4/4 Dragon", true, 1)]
    [InlineData("Dragon's Disciple", "hand Scaly 4/4 Dragon", false, 0)]
    [InlineData("Dragon's Disciple", "Scaly 4/4 Dragon", false, 1)]
    [InlineData("Dragon's Disciple", "Scaly 4/4 Dragon, hand Other 4/4 Dragon", true, 1)]
    [InlineData("Dragon's Disciple", "their Scaly 4/4 Dragon, hand Mine 2/2", true, 0)]
    public void Dragons_Disciple_looks_for_a_Dragon(string name, string board, bool yes, int counters)
    {
        var game = Open(new Mind(yes: yes, aims: yes ? "" : "-"));
        Lay(game, board);
        var it = Play(game, name, "{1}{W}");
        Assert.Equal((counters, $"{1 + counters}/{3 + counters} White Creature Human Monk"), (Counters(game, it), Looks(game, it)));
    }

    [Theory]
    [InlineData("Dragon's Disciple", "Scaly", 0, Zone.Battlefield)]
    [InlineData("Dragon's Disciple", "Scaly", 1, Zone.Graveyard)]
    [InlineData("Dragon's Disciple", "Mine", 0, Zone.Graveyard)]
    public void Dragons_Disciple_wards_your_Dragons(string name, string target, int mana, Zone zone)
    {
        var game = Open(null, new Mind(target));
        var all = Lay(game, $"{name}, Scaly 4/4 Dragon, Mine 2/2");
        Next(game, P1);
        Buy(game, "Murder", $"{{1}}{{B}}{{B}}{{{mana}}}", by: P1, more: true, left: mana);
        Assert.Equal(zone, In(game, all[target == "Scaly" ? 1 : 2]));
    }

    [Theory]
    [InlineData("Rock Hydra", 2, 1, 0)]
    [InlineData("Rock Hydra", 4, 0, 1)]
    public void Rock_Hydra_loses_a_head_for_each_damage(string name, int damage, int heads, int marked)
    {
        var game = Open(new Mind(numbers: "3"));
        var it = Buy(game, name, "{3}{R}{R}", more: true);
        Assert.Equal(("3/3 Red Creature Hydra", 3), (Looks(game, it), Counters(game, it)));
        Lay(game, "their Foe 2/2");
        Put(game, "Glorious Anthem");
        Hit(game, Of(game, "Foe", P1), it, damage);
        Assert.Equal((heads, marked == 1 ? Zone.Graveyard : Zone.Battlefield), (Counters(game, it), In(game, it)));
        if (marked == 0)
            Assert.Equal(0, Damage(game, it));
    }

    [Fact]
    public void Rock_Hydra_is_shielded_and_grows_heads_in_your_upkeep()
    {
        var game = Open(new Mind(numbers: "2"));
        var it = Buy(game, "Rock Hydra", "{2}{R}{R}", more: true);
        var foe = Lay(game, "their Foe 2/2")[0];
        Pay(game, it, "{R}");
        Hit(game, foe, it, 1);
        Assert.Equal((2, 0), (Counters(game, it), Damage(game, it)));
        Hit(game, foe, it, 1);
        Assert.Equal((1, 0), (Counters(game, it), Damage(game, it)));
        Assert.False(Offered(game, it, "{R}{R}{R}", "counter on this"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{R}{R}{R}", "counter on this"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{R}{R}{R}", "counter on this");
        Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData("Cosmic Intervention", false)]
    [InlineData("Cosmic Intervention", true)]
    public void Cosmic_Intervention_brings_your_permanents_back(string name, bool foretold)
    {
        var game = Open();
        Cast(game, "Dragon Fodder");
        var card = Put(game, name, P0, Zone.Hand);
        if (foretold)
        {
            Buy(game, card, "{2}", "foretell");
            Next(game, P1);
        }
        var all = Lay(game, "Mine 2/2, Rock is Artifact, tapped Forest, their Foe 2/2");
        var stolen = Put(game, Creature("Stolen"), P1);
        game.Emit(new ControlChanged(stolen, P0));
        Buy(game, card, foretold ? "{1}{W}" : "{3}{W}", foretold ? "foretold" : "");
        game.Destroy(Tokens(game)[0].Id);
        game.Destroy(all[0]);
        game.Sacrifice(P0, all[1]);
        foreach (var id in new[] { all[2], all[3], stolen }) game.Destroy(id);
        Settle(game);
        Assert.Equal("Exile,Exile,Exile,Graveyard,Exile", Zones(game, [.. all, stolen]));
        Combat(game, Step.End, []);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Graveyard,Battlefield", Zones(game, [.. all, stolen]));
        Assert.Equal((P1, P0, 1), (game.State.Object(stolen).Controller, game.State.Object(all[0]).Controller, Tokens(game).Count));
        Next(game, P0);
        Dies(game, all[0]);
        Assert.Equal(Zone.Graveyard, In(game, all[0]));
    }

    [Fact]
    public void Wolverine_Best_There_Is_deals_double_and_grows()
    {
        var game = Open();
        var it = Play(game, "Wolverine, Best There Is", "{1}{R}{G}");
        Assert.Equal("2/2 Red Green Creature Berserker Hero Mutant", Looks(game, it));
        var all = Lay(game, "Mine 2/2, their Foe 0/9");
        Fight(game, [it, all[0]]);
        Assert.Equal(14, Life(game, P1));
        Combat(game, Step.End, []);
        Assert.Equal(0, Counters(game, it));
        Next(game, P1);
        Hit(game, it, all[1], 3);
        Assert.Equal(6, Damage(game, all[1]));
        Combat(game, Step.End, []);
        Assert.Equal(1, Counters(game, it));
        Next(game, P0);
        Combat(game, Step.End, []);
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Wolverine_Best_There_Is_regenerates()
    {
        var game = Open();
        var it = Play(game, "Wolverine, Best There Is", "{1}{R}{G}");
        Pay(game, it, "{1}{G}");
        game.Destroy(it);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        game.Destroy(it);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }


    [Theory]
    [InlineData("Ojer Axonil, Deepest Might // Temple of Power", "Shock", "{R}", 4)]
    [InlineData("Ojer Axonil, Deepest Might // Temple of Power", "Lava Axe", "{4}{R}", 5)]
    public void Ojer_Axonil_Deepest_Might_raises_red_damage_to_his_power(string name, string spell, string cost, int damage)
    {
        var game = Open(new Mind("P1;P1"));
        var it = Play(game, name, "{2}{R}{R}");
        Assert.Equal(("4/4 Red Creature God", true), (Looks(game, it), Has(game, it, "Trample")));
        Buy(game, spell, cost);
        Assert.Equal(20 - damage, Life(game, P1));
        Count(game, it, "+1/+1", 2);
        Buy(game, "Shock", "{R}");
        Assert.Equal(20 - damage - 6, Life(game, P1));
    }

    [Theory]
    [InlineData("combat", "Ember 1/1 Goblin {R}", 1)]
    [InlineData("green", "Grass 1/1 Bear {G}", 1)]
    [InlineData("red", "Ember 1/1 Goblin {R}", 4)]
    [InlineData("theirs", "their Ember 1/1 Goblin {R}", 1)]
    public void Ojer_Axonil_Deepest_Might_changes_only_noncombat_damage_of_your_red_sources(string what, string source, int damage)
    {
        var game = Open();
        var all = Lay(game, $"Ojer Axonil; Deepest Might // Temple of Power, {source}, their Foe 9/9, Mine 9/9");
        Hit(game, all[1], P1, 1, what == "combat");
        Hit(game, all[1], all[2], 1);
        Hit(game, all[1], P0, 1, false);
        Assert.Equal((20 - damage, 1, 19), (Life(game, P1), Damage(game, all[2]), Life(game)));
    }

    [Theory]
    [InlineData("Ojer Axonil, Deepest Might // Temple of Power", 4, false, true)]
    [InlineData("Ojer Axonil, Deepest Might // Temple of Power", 3, false, false)]
    [InlineData("Ojer Axonil, Deepest Might // Temple of Power", 4, true, false)]
    public void Ojer_Axonil_Deepest_Might_dies_into_a_Temple_and_rises(string name, int damage, bool combat, bool may)
    {
        var game = Open();
        var all = Lay(game, $"{name.Replace(',', ';')}, Ember 1/1 Goblin {{R}}, their Foe 9/9, Grass 1/1 Bear");
        Dies(game, all[0]);
        var temple = Of(game, "Temple of Power");
        Assert.Equal((true, "Colorless Land"), (Tapped(game, temple), Looks(game, temple)));
        Next(game, P0);
        Assert.Equal("R", TapsFor(game, temple));
        game.Emit(new Untapped(temple));
        Hit(game, all[3], P1, 4, false);
        game.DealDamage(all[1], TargetRef.Of(all[2]), 1, false);
        game.DealDamage(all[1], TargetRef.Of(P0), damage - 1, combat);
        Assert.Equal(may, Offered(game, temple, "{2}{R}"));
        if (!may) return;
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, temple, "{2}{R}"));
        Begin(game, Step.Main1);
        foreach (var less in new[] { "{2}", "{1}{R}", "{3}" }) Assert.False(Offered(game, temple, less));
        game.Emit(new Untapped(temple));
        Pool(game, "{2}{R}");
        game.Take(Assert.Single(Abilities(game, temple)), P0);
        Settle(game);
        Assert.Equal(("4/4 Red Creature God", true), (Looks(game, temple), Tapped(game, temple)));
    }

    [Theory]
    [InlineData("Loading Zone", "Mine 2/2", "+1/+1", 2)]
    [InlineData("Loading Zone", "their Foe 2/2", "+1/+1", 1)]
    [InlineData("Loading Zone", "Mine 2/2", "shield", 2)]
    [InlineData("Loading Zone", "Warmaker Gunship", "charge", 2)]
    [InlineData("Loading Zone", "Rock is Artifact", "charge", 1)]
    [InlineData("Loading Zone", "Jace Beleren", "loyalty", 3)]
    public void Loading_Zone_doubles_counters_on_your_creatures(string name, string board, string kind, int counters)
    {
        var game = Open(new Mind(Regex.Replace(board, @"^their | \d/\d| is Artifact", "")));
        Play(game, name, "{3}{G}");
        var it = Lay(game, board)[0];
        switch (kind)
        {
            case "+1/+1": Cast(game, "Battlegrowth"); break;
            case "shield": Cast(game, "Boon of Safety"); break;
            case "charge": Pay(game, Put(game, "Coretapper"), "{T}", "put a charge"); break;
        }
        Assert.Equal(counters, Counters(game, it, kind));
    }

    [Fact]
    public void Loading_Zone_doubles_what_a_spell_or_entering_puts()
    {
        var game = Open(new Mind("Mine|Foe", numbers: "2"));
        var zone = Buy(game, "Loading Zone", "{G}", "warp");
        var all = Lay(game, "Mine 2/2, their Foe 2/2");
        Cast(game, "Travel Preparations");
        Assert.Equal((2, 1), (Counters(game, all[0]), Counters(game, all[1])));
        Assert.Equal(4, Counters(game, Buy(game, "Rock Hydra", "{2}{R}{R}", more: true)));
        Combat(game, Step.End, []);
        Assert.Equal(Zone.Exile, In(game, zone));
        Next(game, P0);
        Buy(game, zone, "{3}{G}");
        Assert.Equal(Zone.Battlefield, In(game, zone));
    }

    [Fact]
    public void Vorinclex_Monstrous_Raider_doubles_yours_and_halves_theirs()
    {
        var (me, them) = (new Mind("Mine|Foe"), new Mind("Mine|Foe;Mine"));
        var game = Open(me, them);
        var it = Play(game, "Vorinclex, Monstrous Raider", "{4}{G}{G}");
        Assert.Equal(("6/6 Green Creature Phyrexian Praetor", true, true), (Looks(game, it), Has(game, it, "Trample"), Has(game, it, "Haste")));
        var all = Lay(game, "Mine 2/2, their Foe 2/2");
        Cast(game, "Travel Preparations");
        Assert.Equal((2, 2), (Counters(game, all[0]), Counters(game, all[1])));
        Next(game, P1);
        Cast(game, "Travel Preparations", P1);
        Assert.Equal((2, 2), (Counters(game, all[0]), Counters(game, all[1])));
        var ajani = Put(game, "Ajani Goldmane", P1);
        Settle(game);
        Assert.Equal(2, Loyalty(game, ajani));
        game.Take(Abilities(game, ajani, P1).Single(x => x.Text.StartsWith("[+1]")), P1);
        Settle(game);
        Assert.Equal((2, 22), (Loyalty(game, ajani), Life(game, P1)));
        Cast(game, "Hunger of the Howlpack", P1);
        Assert.Equal(2, Counters(game, all[0]));
    }

    [Theory]
    [InlineData("Hollow One", "{2}", true, "Battlefield,Library,Library,Library,Library", 0, "Forest")]
    [InlineData("Sandbar Merfolk", "{2}", true, "Library,Library,Library,Battlefield,Library", 0, "Shock|Sol Ring|Wastes")]
    [InlineData("Sandbar Merfolk", "{2}", false, "Library,Library,Library,Library,Library", 0, "Mine|Shock|Sol Ring|Wastes")]
    [InlineData("Lonely Sandbar", "{U}", true, "Hand,Library,Library,Library,Library", 1, "Forest")]
    [InlineData("Unpredictable Cyclone", "{2}", true, "Library,Library,Library,Library,Library", 0, "Deep|Mine|Shock|Sol Ring|Wastes")]
    public void Unpredictable_Cyclone_turns_cycling_into_a_spell(string cycled, string cost, bool yes, string zones, int hand, string last)
    {
        var game = Open(new Mind(yes: yes));
        Play(game, "Unpredictable Cyclone", "{3}{R}{R}");
        var all = Lay(game, "top Deep 2/2, top Mine 2/2, top Shock, top Wastes, top Sol Ring").Reverse().ToArray();
        var card = Put(game, cycled, zone: Zone.Hand);
        if (cycled == "Unpredictable Cyclone")
            Leave(game, 5);
        Pay(game, card, cost);
        Assert.Equal((Zone.Graveyard, hand), (In(game, card), Hand(game)));

        Assert.Equal((zones, last), (Zones(game, all), LastOf(game, last.Split('|').Length)));
    }

    [Theory]
    [InlineData("Wake to Slaughter", "One", "Hand,Battlefield,Graveyard")]
    [InlineData("Wake to Slaughter", "Two", "Battlefield,Hand,Graveyard")]
    public void Wake_to_Slaughter_lets_an_opponent_choose(string name, string theirs, string zones)
    {
        var (me, them) = (new Mind("One|Two"), new Mind(theirs));
        var game = Open(me, them);
        var all = Lay(game, "grave One 3/3, grave Two 2/2, grave Three 1/1, grave Shock, their grave Foe 2/2");
        var card = Play(game, name, "{3}{B}{R}");
        Assert.Equal(("One|Three|Two", zones, "One|Two"), (me.Seen[0], Zones(game, all[..3]), Assert.Single(them.Seen)));
        var back = all[..2].Single(x => In(game, x) == Zone.Battlefield);
        Assert.Equal((true, P0), (Has(game, back, "Haste"), game.State.Object(back).Controller));
        Combat(game, Step.End, []);
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, back), In(game, card)));
    }

    [Theory]
    [InlineData("Wake to Slaughter", "Two", false)]
    [InlineData("Wake to Slaughter", "One|Two", true)]
    public void Wake_to_Slaughter_gives_a_lone_target_to_the_hand(string name, string aims, bool response)
    {
        var game = Open(new Mind(aims));
        var all = Lay(game, "grave One 3/3, grave Two 2/2");
        var card = Put(game, name, zone: Zone.Graveyard);
        Buy(game, card, "{4}{B}{R}", "flashback", settle: false);
        if (response) game.MoveToZone(all[0], Zone.Exile);
        Settle(game);
        Assert.Equal((response ? "Exile,Hand" : "Graveyard,Hand", Zone.Exile), (Zones(game, all), In(game, card)));
    }

    [Theory]
    [InlineData("Ensnared by the Mara", "nonland", true, "Battlefield,Exile,Library,Library", 20)]
    [InlineData("Ensnared by the Mara", "nonland", false, "Exile,Exile,Library,Library", 20)]
    [InlineData("Ensnared by the Mara", "four", true, "Exile,Exile,Exile,Exile", 12)]
    public void Ensnared_by_the_Mara_faces_them_with_a_choice(string name, string choice, bool cast, string zones, int life)
    {
        var (me, them) = (new Mind(yes: cast), new Mind(says: choice));
        var game = Open(me, them);
        var all = Lay(game, "their top Angel 4/4 Angel {3}{W}{W}, their top Duo 1/1 Bear {U}, their top Mine 2/2, their top Wastes");
        Play(game, name, "{2}{R}{R}");
        Assert.Equal((zones, life, 20), (Zones(game, all[2], all[3], all[1], all[0]), Life(game, P1), Life(game)));
        if (zones.StartsWith("B"))
            Assert.Equal(P0, game.State.Object(all[2]).Controller);
        Assert.Equal((1, 0), (them.Options.Count, me.Options.Count));
    }

    [Theory]
    [InlineData("Talent of the Telepath", 1, "Divination", 2, 20)]
    [InlineData("Talent of the Telepath", 2, "Divination|Shock", 2, 18)]
    public void Talent_of_the_Telepath_casts_from_their_top_seven(string name, int spells, string cast, int drawn, int life)
    {
        var me = new Mind("P1;" + cast + ";P1");
        var game = Open(me);
        Lay(game, "grave Mine 2/2" + (spells > 1 ? ", grave Opt, grave Opt" : ", grave Opt"));
        var all = Lay(game, "their top Opt, their top Wastes, their top Shock, their top Divination, their top Mine 2/2, their top Lava Spike, their top Forest, their top Plains");
        Play(game, name, "{2}{U}{U}");
        Assert.Equal((drawn, life), (Hand(game), Life(game, P1)));
        Assert.Equal("Library,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, all));
        Assert.Equal(0, Hand(game, P1));

    }

    [Theory]
    [InlineData("The Eagles Are Coming!", "{1}{W}", "Mine", "Hand,Battlefield,Battlefield", 1)]
    [InlineData("The Eagles Are Coming!", "{3}{W}{W}{W}", "Mine|Other|Goblin", "Hand,Hand,Battlefield", 3)]
    public void The_Eagles_Are_Coming_saves_your_creatures(string name, string cost, string aims, string zones, int birds)
    {
        var me = new Mind(aims);
        var game = Open(me);
        Cast(game, "Dragon Fodder");
        game.MoveToZone(Tokens(game)[0].Id, Zone.Exile);
        var all = Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2");
        var lent = Put(game, Creature("Lent"), P0);
        game.Emit(new ControlChanged(lent, P1));
        Buy(game, name, cost, more: birds == 3);
        Assert.Equal(("Goblin|Lent|Mine|Other", zones, birds == 3 ? 0 : 1), (me.Seen[0], Zones(game, all), Tokens(game).Count));
        Next(game, P1, Step.Upkeep);
        var eagles = Tokens(game).Where(x => x.Card.Name != "Goblin").ToList();
        Assert.Equal(birds, eagles.Count);
        Assert.All(eagles, x => Assert.Equal(("4/4 White Creature Bird Soldier", true), (Looks(game, x.Id), Has(game, x.Id, "Flying"))));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(birds, Tokens(game).Count(x => x.Card.Name != "Goblin"));
    }

    [Theory]
    [InlineData("Parting Gust", true)]
    [InlineData("Parting Gust", false)]
    public void Parting_Gust_exiles_for_good_with_a_gift(string name, bool gift)
    {
        var me = new Mind("Foe", yes: gift);
        var game = Open(me);
        Cast(game, "Dragon Fodder");
        var foe = Lay(game, "their Foe 2/2")[0];
        Play(game, name, "{W}{W}");
        Assert.Equal((Zone.Exile, "Foe"), (In(game, foe), me.Seen[0]));
        Assert.Equal(gift ? "True 1/1 Blue Creature Fish" : "", string.Concat(Tokens(game, P1).Select(x => $"{x.Tapped} {Looks(game, x.Id)}")));
        Combat(game, Step.End, []);
        Assert.Equal(gift ? Zone.Exile : Zone.Battlefield, In(game, foe));
        if (!gift)
            Assert.Equal((P1, 1), (game.State.Object(foe).Controller, Counters(game, foe)));
    }

    [Theory]
    [InlineData("Bottle-Cap Blast", "Foe", 3)]
    [InlineData("Bottle-Cap Blast", "Big", 0)]
    [InlineData("Bottle-Cap Blast", "P1", 0)]
    [InlineData("Bottle-Cap Blast", "Jace Beleren", 2)]
    public void Bottle_Cap_Blast_turns_excess_into_Treasure(string name, string aim, int treasures)
    {
        var game = Open(new Mind(aim));
        Lay(game, "their Foe 2/2, their Big 5/5, their Jace Beleren");
        Play(game, name, "{4}{R}");
        Assert.Equal((treasures, treasures), (On(game, "Treasure"), Tokens(game).Count(x => x.Tapped)));
    }

    [Fact]
    public void Bottle_Cap_Blast_counts_damage_marked_before_and_improvises()
    {
        var game = Open(new Mind("Foe"));
        var all = Lay(game, "their Foe 2/6, Rock is Artifact, Stone is Artifact");
        game.DealDamage(all[1], TargetRef.Of(all[0]), 3, false);
        Buy(game, "Bottle-Cap Blast", "{2}{R}", more: true);
        Assert.Equal((2, "True,True"), (On(game, "Treasure"), string.Join(",", all[1..].Select(x => Tapped(game, x)))));
    }

    [Theory]
    [InlineData("Solstice Revelations", 3, true, "Battlefield", 0)]
    [InlineData("Solstice Revelations", 2, true, "Hand", 1)]
    [InlineData("Solstice Revelations", 3, false, "Hand", 1)]
    public void Solstice_Revelations_needs_more_Mountains(string name, int mountains, bool cast, string zone, int hand)
    {
        var game = Open(new Mind(yes: cast));
        Lay(game, $"{mountains} tapped Mountain, their 3 Mountain");
        var all = Lay(game, "top Mine 2/2, top Wastes, top Forest");
        var card = Play(game, name, "{2}{R}");
        Assert.Equal(($"{zone},Exile,Exile", hand), (Zones(game, all), Hand(game)));
        Lay(game, "top Mine 2/2");
        Buy(game, card, "{6}{R}", "flashback");
        Assert.Equal((Zone.Exile, 2), (In(game, card), On(game, "Mine") + Hand(game)));
    }

    [Theory]
    [InlineData("Hit the Mother Lode", "Angel 4/4 Angel {3}{W}{W}", true, 5)]
    [InlineData("Hit the Mother Lode", "Angel 4/4 Angel {3}{W}{W}", false, 5)]
    [InlineData("Hit the Mother Lode", "Titan 4/4 Giant {10}", true, 0)]
    public void Hit_the_Mother_Lode_pays_the_difference(string name, string found, bool cast, int treasures)
    {
        var game = Open(new Mind(yes: cast));
        var all = Lay(game, $"top {found}, top Wastes, top Huge 9/9 Giant {{11}}");
        Play(game, name, "{4}{R}{R}{R}");
        Assert.Equal(((cast ? "Battlefield" : "Hand") + ",Library,Library", treasures, treasures), (Zones(game, all), On(game, "Treasure"), Tokens(game).Count(x => x.Tapped)));
        Assert.Equal("Huge|Wastes", LastOf(game, 2));
    }

    [Theory]
    [InlineData("Wail of the Forgotten", 7, "owner's hand", "Foe", "Hand,Hand", 0)]
    [InlineData("Wail of the Forgotten", 7, "discards", "P1", "Battlefield,Graveyard", 0)]
    [InlineData("Wail of the Forgotten", 7, "look at", "Opt", "Battlefield,Hand", 1)]
    [InlineData("Wail of the Forgotten", 8, "owner's hand|discards|look at", "Foe;P1;Opt", "Graveyard,Hand", 1)]
    [InlineData("Wail of the Forgotten", 8, "discards", "P1", "Battlefield,Graveyard", 0)]
    public void Wail_of_the_Forgotten_does_more_with_eight_descended(string name, int cards, string modes, string aims, string zones, int drawn)
    {
        var game = Open(new Mind(aims, modes), new Mind(cards == 7 ? "Shock" : zones[0] == 'G' ? "Foe" : "Shock"));
        Lay(game, $"{cards} grave Mine 2/2, 3 grave Shock, their 9 grave Foe 2/2");
        var all = Lay(game, "their Foe 2/2, their hand Shock, top Shock, top Opt, top Divination");

        Buy(game, name, "{U}{B}");
        Assert.Equal((zones, drawn, drawn), (Zones(game, all[..2]), Hand(game), all[2..].Count(x => In(game, x) == Zone.Hand)));
        Assert.Equal(drawn == 1 ? "Graveyard,Hand,Graveyard" : "Library,Library,Library", Zones(game, all[2..]));

    }

    [Fact]
    public void Wail_of_the_Forgotten_offers_a_second_mode_only_with_eight()
    {
        foreach (var (cards, zone) in new[] { (7, Zone.Hand), (8, Zone.Graveyard) })
        {
            var game = Open(new Mind("Foe;P1", "owner's hand|discards"), new Mind("Shock"));
            Lay(game, $"{cards} grave Mine 2/2, grave Opt");
            var all = Lay(game, "their Foe 2/2, their hand Shock");
            Buy(game, "Wail of the Forgotten", "{U}{B}");
            Assert.Equal((Zone.Hand, zone), (In(game, all[0]), In(game, all[1])));
        }
    }

    [Theory]
    [InlineData("Cache Grab", "Mine", "", 1, 0)]
    [InlineData("Cache Grab", "Acorn", "", 1, 1)]
    [InlineData("Cache Grab", "-", "", 0, 0)]
    [InlineData("Cache Grab", "-", "Nut 1/1 Squirrel", 0, 1)]
    [InlineData("Cache Grab", "Mine", "their Nut 1/1 Squirrel", 1, 0)]
    public void Cache_Grab_feeds_Squirrels(string name, string taken, string board, int hand, int food)
    {
        var me = new Mind(taken, no: taken == "-" ? "put" : null);
        var game = Open(me);
        Lay(game, board);
        var all = Lay(game, "top Deep 1/1 Squirrel, top Mine 2/2, top Acorn 1/1 Squirrel, top Shock, top Wastes");
        Play(game, name, "{1}{G}");
        Assert.Equal((hand, food, Zone.Library, Zone.Graveyard), (Hand(game), On(game, "Food"), In(game, all[0]), In(game, all[3])));
        if (taken != "-")
            Assert.Equal(("Acorn|Mine|Wastes", taken), (me.Seen[0], HandOf(game)));
    }

    [Fact]
    public void Trickbind_counters_an_ability_and_locks_the_permanent()
    {
        var (me, them) = (new Mind("?"), new Mind("P0;P0;P0"));
        var game = Open(me, them);
        var all = Lay(game, "their Prodigal Sorcerer, their Mind Stone, their Prodigal Pyromancer, Prodigal Sorcerer");
        Next(game, P1);
        Pay(game, all[0], "{T}", by: P1, settle: false);
        var trick = Put(game, "Trickbind", zone: Zone.Hand);
        Buy(game, trick, "{1}{U}", settle: false);
        Assert.False(Offered(game, all[2], by: P1));
        Assert.False(Offered(game, all[3]));
        Settle(game);
        Assert.Equal(20, Life(game));
        game.Emit(new Untapped(all[0]));
        Assert.Equal((false, true), (Offered(game, all[0], by: P1), Offered(game, all[2], by: P1)));
        Next(game, P0);
        game.Emit(new Untapped(all[0]));
        Assert.True(Offered(game, all[0], by: P1));
    }

    [Fact]
    public void Trickbind_stops_even_mana_abilities()
    {
        var game = Open(new Mind("?"));
        var castle = Lay(game, "their Castle Ardenvale")[0];
        game.Emit(new Untapped(castle));
        Next(game, P1);
        Assert.Equal("W", TapsFor(game, castle));
        Pay(game, castle, "{2}{W}{W}{T}", by: P1, settle: false);
        Buy(game, "Trickbind", "{1}{U}");
        Assert.Equal((0, ""), (Tokens(game, P1).Count, TapsFor(game, castle)));
        Next(game, P0);
        Assert.Equal("W", TapsFor(game, castle));
    }

    [Fact]
    public void Trickbind_counters_a_triggered_ability()
    {
        var game = Open(new Mind("?"));
        Next(game, P1);
        Cast(game, "Mulldrifter", P1, settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        Buy(game, "Trickbind", "{1}{U}");
        Assert.Equal((0, 1), (Hand(game, P1), On(game, "Mulldrifter", P1)));
    }


    [Theory]
    [InlineData("Transforming Flourish", "Foe 2/2", true, "Graveyard,Exile,Battlefield,Library")]
    [InlineData("Transforming Flourish", "Foe 2/2", false, "Graveyard,Exile,Exile,Library")]
    [InlineData("Transforming Flourish", "Darksteel Myr", true, "Battlefield,Library,Library,Library")]
    public void Transforming_Flourish_gives_them_another_card(string name, string foe, bool cast, string zones)
    {
        var (me, them) = (new Mind(no: "copy|demonstrate"), new Mind(yes: cast));
        var game = Open(me, them);
        var all = Lay(game, $"their {foe}, their top Deep 2/2, their top New 3/3, their top Wastes, Mine 2/2");
        Play(game, name, "{2}{R}");
        Assert.Equal((zones, foe == "Foe 2/2" ? "Foe" : foe), (Zones(game, all[0], all[3], all[2], all[1]), me.Seen.Count == 0 ? "Foe" : me.Seen[0]));
        if (zones.Contains("Exile,Battlefield"))
            Assert.Equal(P1, game.State.Object(all[2]).Controller);
        Assert.Equal(Zone.Battlefield, In(game, all[4]));
    }

    [Fact]
    public void Transforming_Flourish_demonstrated_is_copied_by_both()
    {
        var (me, them) = (new Mind("Foe;Other"), new Mind("Mine"));
        var game = Open(me, them);
        var all = Lay(game, "their Foe 2/2, their Other 2/2, Mine 2/2, top New 3/3, their top Late 1/1, their top Newer 1/1");
        Play(game, "Transforming Flourish", "{2}{R}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, all));
        Assert.Equal((P0, P1), (game.State.Object(all[3]).Controller, game.State.Object(all[4]).Controller));
    }

    [Fact]
    public void Transpose_makes_a_Wizard_only_from_the_hand()
    {
        var me = new Mind("Opt;Shock");
        var game = Open(me);
        Lay(game, "hand Opt, hand Shock, top Divination");
        var card = Play(game, "Transpose", "{2}{B}");
        Assert.Equal(("Divination|Shock", "Opt", "19:20", Zone.Exile), (HandOf(game), Names(game, game.P0().Graveyard), Lives(game), In(game, card)));
        var wizard = Assert.Single(Tokens(game)).Id;
        Assert.Equal("0/1 Black Creature Wizard", Looks(game, wizard));
        Cast(game, Creature("Mine"));
        Assert.Equal("19:20", Lives(game));
        Cast(game, "Sol Ring");
        Assert.Equal("19:19", Lives(game));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, card));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("18:18", Zone.Graveyard, 1), (Lives(game), In(game, card), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Hulk's Thunderclap", "hand Hulk; Gamma Goliath", true, "Rock", "Graveyard,Battlefield,Battlefield")]
    [InlineData("Hulk's Thunderclap", "Hulk; Gamma Goliath", true, "Spell", "Battlefield,Graveyard,Battlefield")]
    [InlineData("Hulk's Thunderclap", "hand Hulk; Gamma Goliath", false, "", "Battlefield,Battlefield,Battlefield")]
    [InlineData("Hulk's Thunderclap", "", true, "", "Battlefield,Battlefield,Battlefield")]
    public void Hulks_Thunderclap_bites_and_beholds(string name, string board, bool behold, string aim, string zones)
    {
        var me = new Mind($"Mine;Foe{(aim == "" ? "" : ";" + aim)}", yes: behold);
        var game = Open(me);
        Lay(game, board);
        var all = Lay(game, "their Rock is Artifact, their Spell is Enchantment, their Steel Wall, Mine 3/3, their Foe 9/9");
        Play(game, name, "{1}{G}");
        Assert.Equal((zones, 3, 0), (Zones(game, all[..3]), Damage(game, all[4]), Damage(game, all[3])));
        if (aim != "")
            Assert.Equal("Rock|Spell", me.Seen[^1]);
    }

    [Theory]
    [InlineData("Avacyn's Judgment", "P1|Foe", "1;1", 19, 1)]
    [InlineData("Avacyn's Judgment", "Foe", "", 20, 2)]
    public void Avacyns_Judgment_divides_two(string name, string aims, string numbers, int life, int marked)
    {
        var game = Open(new Mind(aims, numbers: numbers));
        var foe = Lay(game, "their Foe 9/9")[0];
        Play(game, name, "{1}{R}");
        Assert.Equal((life, marked), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Avacyn's Judgment", true, 16, 1)]
    [InlineData("Avacyn's Judgment", false, 20, 0)]
    public void Avacyns_Judgment_divides_X_for_madness(string name, bool cast, int life, int marked)
    {
        var game = Open(new Mind($"{name};P1|Foe", numbers: "5;4;1", yes: cast));
        var all = Lay(game, $"their Foe 9/9, Merfolk Looter, 6 Mountain, hand {name}");
        Pay(game, all[1], "{T}");
        Assert.Equal((life, marked, Zone.Graveyard), (Life(game, P1), Damage(game, all[0]), In(game, all[^1])));
        Assert.Equal(cast ? 6 : 0, all[2..8].Count(x => Tapped(game, x)));
    }

    [Theory]
    [InlineData("Monastery Raid", "", 2)]
    [InlineData("Monastery Raid", "with freerunning", 3)]
    public void Monastery_Raid_exiles_cards_to_play_until_your_next_turn_ends(string name, string way, int exiled)
    {
        var game = Open(new Mind(numbers: way == "" ? "" : "3"));
        var killer = Lay(game, "Killer 1/1 Human-Assassin")[0];
        var all = Lay(game, "top Deep 2/2, top Opt, top Wastes, top Mine 2/2").Reverse().ToArray();
        var card = Put(game, name, zone: Zone.Hand);
        Assert.Null(Way(game, card, "{9}{R}{R}", "freerunning"));
        Fight(game, [killer]);
        Begin(game, Step.Main2);
        Buy(game, card, way == "" ? "{2}{R}" : "{3}{R}", way == "" ? "" : "freerunning", more: way != "");
        Assert.Equal(exiled, all.Count(x => In(game, x) == Zone.Exile));
        Assert.True(CanCast(game, all[0]));
        Next(game, P1);
        Next(game, P0);
        Assert.True(CanCast(game, all[1]));
        Buy(game, all[0], "{1}{G}");
        Assert.Equal(1, On(game, "Mine"));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, all[1]));
    }

    [Theory]
    [InlineData("Consult the Star Charts", "{1}{U}", "Opt", "Opt")]
    [InlineData("Consult the Star Charts", "{2}{U}{U}", "Opt|Shock", "Opt|Shock")]
    public void Consult_the_Star_Charts_looks_as_deep_as_your_lands(string name, string cost, string aims, string hand)
    {
        var me = new Mind(aims);
        var game = Open(me);
        Lay(game, "3 tapped Forest, their Plains");
        Lay(game, "top Deep 2/2, top Shock, top Divination, top Opt");
        Buy(game, name, cost, more: true);
        Assert.Equal(("Divination|Opt|Shock", hand), (me.Seen[0], HandOf(game)));
        Assert.Equal(("Deep", hand == "Opt" ? "Divination|Shock" : "Divination|Forest"), (game.State.Object(game.P0().Library[0]).Card.Name, LastOf(game, 2)));
    }

    [Theory]
    [InlineData("Chocobo Kick", true, 6, "Hand")]
    [InlineData("Chocobo Kick", false, 3, "Battlefield")]
    public void Chocobo_Kick_kicks_twice_as_hard(string name, bool kicked, int damage, string land)
    {
        var game = Open(new Mind(kicked ? "Mine;Foe;Wastes" : "Mine;Foe", yes: kicked));
        var all = Lay(game, "Mine 3/3, their Foe 9/9, tapped Wastes, tapped Forest");
        Play(game, name, "{1}{G}");
        Assert.Equal((damage, 0, land, Zone.Battlefield), (Damage(game, all[1]), Damage(game, all[0]), $"{In(game, all[2])}", In(game, all[3])));
    }

    [Fact]
    public void Sirens_Call_draws_them_out()
    {
        var game = Open();
        var all = Lay(game, "their Foe 2/2, their tapped Tired 2/2, their Brick 0/4 Wall, Mine 2/2");
        var card = Put(game, "Siren's Call", zone: Zone.Hand);
        Assert.False(Castable(game, card, "{U}"));
        Next(game, P1);
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))]));
        var late = Put(game, Creature("Late"), P1, Zone.Hand);
        game.MoveToZone(late, Zone.Battlefield);
        Buy(game, card, "{U}");
        Assert.Equal(20, Life(game));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.True(Tapped(game, all[0]));
        Assert.False(Castable(game, Put(game, "Siren's Call", zone: Zone.Hand), "{U}"));
        Combat(game, Step.DeclareBlockers, []);
        Combat(game, Step.CombatDamage, []);
        Combat(game, Step.EndCombat, []);
        Combat(game, Step.End, []);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, [.. all, late]));
    }

    [Theory]
    [InlineData("Dichotomancy", false)]
    [InlineData("Dichotomancy", true)]
    public void Dichotomancy_takes_copies_of_what_is_tapped(string name, bool suspended)
    {
        var me = new Mind();
        var game = Open(me);
        var all = Lay(game, "their tapped Foe 2/2, their tapped Rock is Artifact, their Other 2/2, their tapped Plains, tapped Mine 2/2, their top Foe 2/2, their top Foe 2/2, their top Rock is Artifact, their top Other 2/2, their top Mine 2/2");
        if (!suspended)
            Play(game, name, "{7}{U}{U}");
        else
        {
            var card = Put(game, name, zone: Zone.Hand);
            Buy(game, card, "{1}{U}{U}", "suspend");
            Assert.Equal((Zone.Exile, 3), (In(game, card), Counters(game, card, "time")));
            foreach (var _ in new[] { 1, 2, 3 })
            {
                Assert.Equal(0, On(game, "Foe"));
                Next(game, P0, Step.Upkeep);
            }
            Assert.Equal(Zone.Graveyard, In(game, card));
        }
        Assert.Equal((1, 1, 0, 1, 0), (On(game, "Foe"), On(game, "Rock"), On(game, "Other"), On(game, "Mine"), On(game, "Plains")));
        Assert.Equal((1, 1, 43), (On(game, "Foe", P1), On(game, "Rock", P1), Library(game, P1)));
    }

    [Theory]
    [InlineData("Unexplained Absence", "Mine;Foe", "Exile,Exile", 1, 1)]
    [InlineData("Unexplained Absence", "-;Rock", "Battlefield,Battlefield", 0, 1)]
    [InlineData("Unexplained Absence", "-;-", "Battlefield,Battlefield", 0, 0)]
    public void Unexplained_Absence_cloaks_for_what_it_exiles(string name, string aims, string zones, int mine, int theirs)
    {
        var me = new Mind(aims);
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Rock is Artifact, tapped Forest, their Plains, top Serra Angel, their top Shock");
        Play(game, name, "{3}{W}");
        Assert.Equal((zones, "Mine"), (Zones(game, all[..2]), me.Seen[0]));
        Assert.Equal((mine, theirs), (Cloaked(game, P0), Cloaked(game, P1)));
        Assert.Equal((mine == 1, theirs == 1), (In(game, all[5]) == Zone.Battlefield, In(game, all[6]) == Zone.Battlefield));
        if (mine == 0) return;
        Assert.Equal(("2/2 Colorless Creature", true), (Looks(game, all[5]), Has(game, all[5], "Ward")));
        Pool(game, "{3}{W}{W}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(), P0);
        Assert.Equal("4/4 White Creature Angel", Looks(game, all[5]));
    }

    static int Cloaked(Game game, PlayerId whose) => game.State.Battlefield.Count(x => x.FaceDown && x.Controller == whose && Has(game, x.Id, "Ward"));

    [Theory]
    [InlineData("Travel Through Caradhras", "redhorn", "redhorn", 2, 0)]
    [InlineData("Travel Through Caradhras", "redhorn", "mines", 1, 1)]
    [InlineData("Travel Through Caradhras", "mines", "mines", 0, 2)]
    public void Travel_Through_Caradhras_is_put_to_the_vote(string name, string mine, string theirs, int lands, int cards)
    {
        var game = Open(new Mind(says: mine), new Mind(says: theirs));
        Lay(game, "grave Opt, grave Mine 2/2, grave Shock, their grave Foe 2/2");
        var card = Play(game, name, "{5}{G}");
        Assert.Equal((lands, cards, 3 - cards, Zone.Exile), (On(game, "Forest"), Hand(game), game.P0().Graveyard.Count, In(game, card)));
        Assert.Equal((40 - lands, lands), (Library(game), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Fact]
    public void Lethal_Scheme_connives_with_those_that_convoked_it()
    {
        var game = Open(new Mind("Foe;Shock;Wastes"));
        var all = Lay(game, "One 1/1 Bear {B}, Two 1/1 Bear {B}, tapped Three 1/1, their Foe 2/2, top Deep 2/2, top Opt, top Divination, hand Shock, hand Wastes");
        Buy(game, "Lethal Scheme", "{2}", more: true);
        Assert.Equal((Zone.Graveyard, "True,True"), (In(game, all[3]), string.Join(",", all[..2].Select(x => Tapped(game, x)))));
        Assert.Equal(("0,1", 0, 2), (string.Join(",", all[..2].Select(x => Counters(game, x)).Order()), Counters(game, all[2]), Hand(game)));
        Assert.Equal("Library,Hand,Hand,Graveyard,Graveyard", Zones(game, all[4..]));
    }

    [Theory]
    [InlineData("Lethal Scheme", "Jace Beleren")]
    [InlineData("Lethal Scheme", "Foe")]
    public void Lethal_Scheme_paid_with_mana_connives_with_nobody(string name, string aim)
    {
        var game = Open(new Mind(aim));
        var all = Lay(game, "their Jace Beleren, their Foe 2/2, tapped Mine 1/1");
        Play(game, name, "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, 0, 40), (In(game, all[aim == "Foe" ? 1 : 0]), Hand(game), Library(game)));
    }

    [Fact]
    public void Jaces_Machinations_lets_Jaces_act_at_any_time()
    {
        var game = Open();
        var all = Lay(game, "Jace Beleren, Ajani Goldmane, top Opt, top Shock");
        Next(game, P1);
        Assert.Empty(Abilities(game, all[0]));
        Play(game, "Jace's Machinations", "{2}{U}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Blue Planeswalker Jace", 8), (Looks(game, token), Loyalty(game, token)));
        Assert.Equal((2, 0), (Abilities(game, token).Count, Abilities(game, all[1]).Count));
        Assert.NotEmpty(Abilities(game, all[0]));
        game.Take(Abilities(game, token).Single(x => x.Text.StartsWith("[-3]")), P0);
        Settle(game);
        Assert.Equal((5, 1, 0), (Loyalty(game, token), Hand(game), Abilities(game, token).Count));
        Next(game, P0);
        Next(game, P1);
        Assert.Empty(Abilities(game, token));
    }

    [Fact]
    public void Jaces_Machinations_empowers_the_token_already_there()
    {
        var game = Open(new Mind("Shock"));
        Lay(game, "top Shock");
        Play(game, "Jace's Machinations", "{2}{U}");
        Play(game, "Jace's Machinations", "{2}{U}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(16, Loyalty(game, token));
        Begin(game, Step.End);
        game.Take(Abilities(game, token).Single(x => x.Text.StartsWith("[-1]")), P0);
        Settle(game);
        Assert.Equal((15, "Shock"), (Loyalty(game, token), string.Join("|", Names(game, game.P0().Graveyard).Split('|').Where(x => x == "Shock"))));
    }

    [Theory]
    [InlineData("Suspended Sentence", false)]
    [InlineData("Suspended Sentence", true)]
    public void Suspended_Sentence_comes_again_and_again(string name, bool suspended)
    {
        var me = new Mind("Foe;Other");
        var game = Open(me);
        var all = Lay(game, "their Foe 2/2, their Other 2/2, Mine 2/2");
        var card = Put(game, name, zone: Zone.Hand);
        if (suspended)
            Buy(game, card, "{1}{B}", "suspend");
        else
        {
            Buy(game, card, "{3}{B}");
            Assert.Equal(("Graveyard,Battlefield", "20:17"), (Zones(game, all[..2]), Lives(game)));
        }
        Assert.Equal((Zone.Exile, 3), (In(game, card), Counters(game, card, "time")));
        var (life, dead) = (Life(game, P1), all[suspended ? 0 : 1]);
        foreach (var left in new[] { 2, 1, 0 })
        {
            Assert.Equal(Zone.Battlefield, In(game, dead));
            Next(game, P1, Step.Upkeep);
            Next(game, P0, Step.Upkeep);
            if (left > 0) Assert.Equal(left, Counters(game, card, "time"));
        }
        Assert.Equal((Zone.Graveyard, life - 3, Zone.Exile, 3), (In(game, dead), Life(game, P1), In(game, card), Counters(game, card, "time")));
        Assert.DoesNotContain("Mine", me.Seen[0]);
    }

    [Theory]
    [InlineData("Xander's Pact", true, 2)]
    [InlineData("Xander's Pact", false, 1)]
    public void Xanders_Pact_casts_their_cards_for_life(string name, bool casualty, int exiled)
    {
        var me = new Mind(casualty ? "Mine" : "", yes: casualty);
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, Weak 1/1, their top Wastes, their top Angel 4/4 Angel {3}{W}{W}, their top New 3/3 Bear {1}{G}").Reverse().ToArray();
        Play(game, name, "{4}{B}{B}");
        Assert.Equal((exiled, casualty ? Zone.Graveyard : Zone.Battlefield, 20), (all[..3].Count(x => In(game, x) == Zone.Exile), In(game, all[4]), Life(game)));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == all[0]), P0);
        Settle(game);
        Assert.Equal((1, 18), (On(game, "New"), Life(game)));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(casualty, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == all[1]));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == all[1]);
    }

    [Theory]
    [InlineData("Petty Larceny", "", "{3}{B}")]
    [InlineData("Petty Larceny", "freerunning", "{1}{B}")]
    public void Petty_Larceny_steals_two_cards(string name, string way, string cost)
    {
        var game = Open(new Mind("P1"));
        var killer = Lay(game, "Killer 1/1 Human-Assassin")[0];
        var all = Lay(game, "their top Deep 2/2, their top Serra Angel, their top Wastes");
        var card = Put(game, name, zone: Zone.Hand);
        Fight(game, [killer]);
        Begin(game, Step.Main2);
        Buy(game, card, cost, way);
        Assert.Equal(("Library,Exile,Exile", 1), (Zones(game, all), On(game, "Treasure")));
        Assert.All(all[1..], x => Assert.Equal((true, true, false), (game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P0), game.State.Object(x).IsKnownTo(P1))));
        game.MoveToZone(Tokens(game)[0].Id, Zone.Exile);
        Next(game, P1);
        Assert.False(CanCast(game, all[1], P1));
        Next(game, P0);
        Buy(game, all[1], "{4}{R}", more: true);
        Assert.Equal((P0, "4/4 White Creature Angel"), (game.State.Object(all[1]).Controller, Looks(game, all[1])));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == all[2]), P0);
        Assert.Equal(1, On(game, "Wastes"));
    }


    [Fact]
    public void Visions_of_Dread_takes_what_they_choose()
    {
        var (me, them) = (new Mind("P1"), new Mind("Small"));
        var game = Open(me, them);
        var all = Lay(game, "their grave Big 9/9, their grave Small 1/1, their grave Shock, grave Mine 2/2");
        var card = Play(game, "Visions of Dread", "{2}{B}");
        Assert.Equal(("Graveyard,Battlefield,Graveyard,Graveyard", "Big|Small"), (Zones(game, all), Assert.Single(them.Seen)));
        Assert.Equal((P0, P1), (game.State.Object(all[1]).Controller, game.State.Object(all[1]).Owner));
        them.Aim("Big");
        Buy(game, card, "{8}{B}{B}", "flashback");
        Assert.Equal((P0, Zone.Exile), (game.State.Object(all[0]).Controller, In(game, card)));
    }

    [Theory]
    [InlineData("Comeuppance", "Foe", 2, 20)]
    [InlineData("Comeuppance", "Rock", 0, 17)]
    public void Comeuppance_sends_damage_back(string name, string source, int marked, int life)
    {
        var game = Open();
        var all = Lay(game, "their Foe 2/5, their Rock is Artifact, Jace Beleren, Mine 2/2, My is Artifact");
        Play(game, name, "{3}{W}");
        var from = all[source == "Foe" ? 0 : 1];
        Hit(game, from, P0, source == "Foe" ? 1 : 2, false);
        Hit(game, from, all[2], 1);
        Assert.Equal(("20", 3, marked, life), ($"{Life(game)}", Loyalty(game, all[2]), Damage(game, all[0]), Life(game, P1)));
        Hit(game, from, all[3], 1);
        Hit(game, all[4], P0, 1, false);
        Assert.Equal((1, 19), (Damage(game, all[3]), Life(game)));
        Next(game, P1);
        Hit(game, from, P0, 1, false);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Comeuppance_kills_the_attackers()
    {
        var game = Open();
        var all = Lay(game, "their Foe 2/2, their Other 1/4");
        Next(game, P1);
        Play(game, "Comeuppance", "{3}{W}");
        Fight(game, [all[0], all[1]]);
        Assert.Equal(("20:20", "Graveyard,Battlefield", 1), (Lives(game), Zones(game, all), Damage(game, all[1])));
    }

    [Fact]
    public void Catch_takes_a_permanent_for_the_turn()
    {
        var game = Open(new Mind("Foe"));
        var foe = Lay(game, "their tapped Foe 2/2")[0];
        Play(game, "Catch // Release", "{1}{U}{R}");
        Assert.Equal((P0, false, true), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste")));
        Next(game, P1);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
    }

    [Fact]
    public void Release_takes_one_of_each_kind_from_each_player()
    {
        var (me, them) = (new Mind("Rock;One;Forest;Jace Beleren"), new Mind("Steel Wall;Foe;Plains"));
        var game = Open(me, them);
        var mine = Lay(game, "Rock is Artifact, Stone is Artifact, One 1/1, Two 1/1, Spell is Enchantment, tapped Forest, tapped Wastes, Jace Beleren, Ajani Goldmane");
        var theirs = Lay(game, "their Steel Wall, their Foe 2/2, their Plains");
        Buy(game, Put(game, "Catch // Release", zone: Zone.Hand), "{4}{R}{W}", "back");
        Assert.Equal("Graveyard,Battlefield,Graveyard,Battlefield,Graveyard,Graveyard,Battlefield,Graveyard,Battlefield", Zones(game, mine));
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, theirs));
    }

    [Fact]
    public void Catch_and_Release_fused_give_up_what_was_caught()
    {
        var game = Open(new Mind("Foe"));
        var all = Lay(game, "their Foe 2/2, their Other 2/2");
        Buy(game, Put(game, "Catch // Release", zone: Zone.Hand), "{5}{U}{R}{R}{W}", "fused");
        Assert.Equal("Graveyard,Graveyard", Zones(game, all));
    }

    [Theory]
    [InlineData("Extirpate", "P1")]
    [InlineData("Extirpate", "P0")]
    public void Extirpate_exiles_every_copy_from_its_owner(string name, string whose)
    {
        var me = new Mind("Shock;Shock|Shock|Shock");
        var game = Open(me);
        var who = whose == "P1" ? "their " : "";
        var all = Lay(game, $"{who}grave Shock, {who}grave Plains, {who}hand Shock, {who}hand Opt, {who}top Shock, {who}top Opt, {(who == "" ? "their " : "")}hand Shock");
        var shuffled = game.Log.OfType<LibraryShuffled>().Count();
        var card = Put(game, name, zone: Zone.Hand);
        Buy(game, card, "{B}", settle: false);
        Assert.False(CanCast(game, all[6], who == "" ? P1 : P0));
        Settle(game);
        Assert.Equal(("Exile,Graveyard,Exile,Hand,Exile,Library,Hand", "Shock"), (Zones(game, all), me.Seen[0]));
        Assert.Equal(whose, $"P{game.Log.OfType<LibraryShuffled>().Skip(shuffled).Single().Player.Value}");
    }

    [Theory]
    [InlineData("Celestial Reunion", "One 1/1 Elf, hand Two 1/1 Elf", true, "Battlefield")]
    [InlineData("Celestial Reunion", "One 1/1 Elf, hand Two 1/1 Elf", false, "Hand")]
    [InlineData("Celestial Reunion", "One 1/1 Elf, hand Two 1/1 Goblin", true, "Hand")]
    [InlineData("Celestial Reunion", "One 1/1 Goblin, Two 1/1 Goblin", true, "Hand")]
    public void Celestial_Reunion_beholds_two_of_a_type(string name, string board, bool behold, string zone)
    {
        var me = new Mind(zone == "Battlefield" || !board.Contains("hand") ? "One|Two;Found" : "Found", says: board.EndsWith("Two 1/1 Goblin") && !board.Contains("hand") ? "Goblin" : "Elf", numbers: "3", yes: behold);
        var game = Open(me);
        Lay(game, board);
        var all = Lay(game, "top Big 1/1 Elf {3}{G}, top Found 1/1 Elf {2}{G}, top Shock");
        Buy(game, name, "{3}{G}", more: true);
        Assert.Equal((zone, Zone.Library), ($"{In(game, all[1])}", In(game, all[0])));
        Assert.DoesNotContain("Big", me.Seen[^1]);
    }

    [Theory]
    [InlineData("Selective Adaptation", "Serra Angel;Giant Spider", "Hand,Graveyard,Hand,Battlefield")]
    [InlineData("Selective Adaptation", "Flying Men;Serra Angel", "Battlefield,Hand,Hand,Hand")]
    public void Selective_Adaptation_sorts_by_keyword(string name, string aims, string zones)
    {
        var me = new Mind(aims);
        var game = Open(me);
        var all = Lay(game, "top Deep 2/2, top Serra Angel, top Flying Men, top Typhoid Rats, top Giant Spider, top Mine 2/2, top Shock, top Wind Drake");
        Play(game, name, "{4}{G}{G}");
        Assert.Equal(("Library", zones, "Graveyard,Graveyard,Graveyard"), (Zones(game, all[0]), Zones(game, all[1..5]), Zones(game, all[5..])));
        Assert.Equal("Flying Men|Serra Angel|Wind Drake", me.Seen[0]);
    }

    [Theory]
    [InlineData("Verdant Mastery", "{5}{G}", "", 0, 2, 2)]
    [InlineData("Verdant Mastery", "{3}{G}", "alt", 1, 2, 1)]
    public void Verdant_Mastery_shares_a_land_when_it_is_cheap(string name, string cost, string way, int theirs, int mine, int hand)
    {
        var game = Open();
        Lay(game, "top Maze of Ith, top Shock");
        Buy(game, name, cost, way);
        Assert.Equal((theirs, mine, hand, 42 - theirs - mine - hand), (On(game, "Forest", P1), On(game, "Forest"), Hand(game), Library(game)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
        Assert.All(game.State.Battlefield, x => Assert.Equal(P0, x.Owner));
    }

    [Fact]
    public void Hew_the_Entwood_trades_lands_for_what_it_reveals()
    {
        var game = Open(new Mind("One|Two|Three;Sol Ring;Wastes"));
        var all = Lay(game, "tapped One is Land, tapped Two is Land, tapped Three is Land, tapped Four is Land, top Deep is Artifact, top Sol Ring, top Wastes, top Mine 2/2");
        Play(game, "Hew the Entwood", "{3}{R}{R}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Library,Battlefield,Battlefield,Library", Zones(game, all));
        Assert.Equal((false, true, "Mine"), (Tapped(game, all[5]), Tapped(game, all[6]), LastOf(game, 1)));
    }

    [Theory]
    [InlineData("Green Sun's Twilight", 2, "", "Mine;Wastes", "Hand,Hand,Library,Library")]
    [InlineData("Green Sun's Twilight", 2, "", "Mine;-", "Hand,Library,Library,Library")]
    [InlineData("Green Sun's Twilight", 5, "battlefield", "Mine;Wastes", "Battlefield,Battlefield,Library,Library")]
    [InlineData("Green Sun's Twilight", 5, "hand", "Mine;Wastes", "Hand,Hand,Library,Library")]
    public void Green_Suns_Twilight_finds_a_creature_and_a_land(string name, int x, string says, string aims, string zones)
    {
        var me = new Mind(aims, says: says, numbers: $"{x}");
        var game = Open(me);
        var all = Lay(game, "top Mine 2/2, top Wastes, top Shock, top Opt, top Shock, top Opt");
        if (x == 2)
            all = Lay(game, "top Mine 2/2, top Wastes, top Shock");
        Buy(game, name, $"{{{x}}}{{G}}", more: true);
        Assert.Equal(zones, Zones(game, all[0], all[1], all[2], all[^1]));
    }

    [Theory]
    [InlineData("Calibrated Blast", "Angel 4/4 Angel {3}{W}{W}", 5)]
    [InlineData("Calibrated Blast", "Ornithopter", 0)]
    public void Calibrated_Blast_hits_as_hard_as_what_it_reveals(string name, string card, int damage)
    {
        var me = new Mind("P1;P1");
        var game = Open(me);
        var all = Lay(game, $"top {card}, top Wastes, top Maze of Ith");
        var blast = Play(game, name, "{2}{R}");
        Assert.Equal((20 - damage, "Library,Library,Library"), (Life(game, P1), Zones(game, all)));
        Assert.Equal(string.Join("|", new[] { "Maze of Ith", "Wastes", card.Split(' ')[0] }.Order(StringComparer.Ordinal)), LastOf(game, 3));
        Lay(game, "top Two 1/1");
        Buy(game, blast, "{3}{R}{R}", "flashback");
        Assert.Equal((18 - damage, Zone.Exile), (Life(game, P1), In(game, blast)));
    }

    [Theory]
    [InlineData("Tibalt's Trickery", true)]
    [InlineData("Tibalt's Trickery", false)]
    public void Tibalts_Trickery_gives_them_something_else(string name, bool cast)
    {
        var game = Open(null, new Mind(yes: cast));
        Lay(game, string.Join(", ", Enumerable.Repeat("their top Mine 2/2, their top Sol Ring, their top Wastes", 3)));
        Next(game, P1);
        var spell = Cast(game, "Sol Ring", P1, settle: false);
        var before = Library(game, P1);
        Play(game, name, "{1}{R}");
        var milled = game.P1().Graveyard.Count - 1;
        Assert.Equal((Zone.Graveyard, true), (In(game, spell), milled is >= 1 and <= 3));
        Assert.Equal((cast ? 1 : 0, 0, 0), (On(game, "Mine", P1), On(game, "Sol Ring", P1), game.P1().Exile.Count));
        Assert.Equal(before - milled - (cast ? 1 : 0), Library(game, P1));
        Assert.DoesNotContain("Plains", LastOf(game, milled == 3 ? 2 : 1, P1).Split('|'));
    }

    [Fact]
    public void Glyph_of_Reincarnation_trades_the_dead_for_others()
    {
        var me = new Mind("Brick;Old");
        var game = Open(me);
        var all = Lay(game, "Brick 0/9 Wall, their Foe 2/2, their Free 2/2, their grave Old 5/5, their grave Shock, grave Mine 2/2");
        var card = Put(game, "Glyph of Reincarnation", zone: Zone.Hand);
        Assert.False(Castable(game, card, "{G}"));
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [all[1], all[2]], (all[0], all[1]));
        Assert.False(Castable(game, card, "{G}"));
        foreach (var step in new[] { Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [all[1], all[2]], (all[0], all[1]));
        Begin(game, Step.Main2, P1);
        Buy(game, card, "{G}");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, all));
        Assert.Equal((P1, "Foe|Old"), (game.State.Object(all[3]).Controller, me.Seen[^1]));
    }

    [Fact]
    public void Remove_Enchantments_returns_yours_and_destroys_theirs()
    {
        var game = Open();
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Home 2/2, Spell is Enchantment, their Alien is Enchantment");
        ObjectId On(string aura, PlayerId owner, int host)
        {
            var id = Put(game, aura, owner);
            game.Emit(new Attached(id, all[host]));
            return id;
        }
        var (a, b, c, d, e, f) = (On("Holy Strength", P0, 0), On("Holy Strength", P0, 1), On("Holy Strength", P0, 2), On("Unholy Strength", P1, 0), On("Unholy Strength", P1, 1), On("Unholy Strength", P1, 2));
        var lent = Put(game, Thing("Lent", "{1}", "Enchantment"), P1);
        game.Emit(new ControlChanged(lent, P0));
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [all[1]]);
        Play(game, "Remove Enchantments", "{W}");
        Assert.Equal("Battlefield,Battlefield,Battlefield,Hand,Battlefield", Zones(game, all));
        Assert.Equal("Hand,Hand,Hand,Graveyard,Graveyard,Battlefield,Graveyard", Zones(game, a, b, c, d, e, f, lent));
    }

    [Theory]
    [InlineData("Abstract Performance", "face-down", true)]
    [InlineData("Abstract Performance", "face-up", true)]
    [InlineData("Abstract Performance", "face-up", false)]
    public void Abstract_Performance_lets_an_opponent_throw_a_pile_away(string name, string pile, bool cast)
    {
        var (me, them) = (new Mind(cast ? pile == "face-up" ? "Under" : "Over" : "-", yes: cast), new Mind(says: pile == "face-up" ? "Wastes" : pile));
        var game = Open(me, them);
        var all = Lay(game, "top Deep 2/2, top Over 2/2, top Opt, top Wastes, top Shock, top Under 3/3, top Divination, top Swamp, top Murder");
        Play(game, name, "{5}{U}");
        var (up, down) = (all[1..5], all[5..9]);
        var (gone, kept) = pile == "face-up" ? (up, down) : (down, up);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, gone));
        Assert.Equal((cast ? "Battlefield" : "Hand") + ",Hand,Hand,Hand", Zones(game, kept));
        Assert.DoesNotContain("Murder", string.Join(" ", them.Options));
    }

    [Theory]
    [InlineData("Natural Balance", 7, 2, 5, 5)]
    [InlineData("Natural Balance", 5, 4, 5, 5)]
    [InlineData("Natural Balance", 3, 6, 5, 5)]
    public void Natural_Balance_brings_everyone_to_five_lands(string name, int mine, int theirs, int after, int theirsAfter)
    {
        var game = Open();
        Lay(game, $"{mine} tapped Forest, {theirs} their tapped Plains");
        Play(game, name, "{2}{G}{G}");
        Assert.Equal((after, theirsAfter), (On(game, "Forest"), On(game, "Plains", P1)));
        Assert.Equal((Math.Max(0, mine - 5), Math.Max(0, theirs - 5)), (game.P0().Graveyard.Count - 1, game.P1().Graveyard.Count));
        Assert.Equal((Math.Max(0, 5 - mine), Math.Max(0, 5 - theirs)), (game.State.Battlefield.Count(x => !x.Tapped && x.Controller == P0), game.State.Battlefield.Count(x => !x.Tapped && x.Controller == P1)));
    }

    [Fact]
    public void Natural_Balance_need_not_be_searched_for()
    {
        var game = Open(new Mind(yes: false), new Mind("Plains;Plains"));
        Lay(game, "tapped Forest, their Plains");
        Play(game, "Natural Balance", "{2}{G}{G}");
        Assert.Equal((1, 2), (On(game, "Forest"), On(game, "Plains", P1)));
    }

    [Theory]
    [InlineData("Winter's Chill", "2;2", "Battlefield", 18, 2)]
    [InlineData("Winter's Chill", "1;1", "Battlefield", 20, 0)]
    [InlineData("Winter's Chill", "", "Graveyard", 18, 2)]
    public void Winters_Chill_makes_attackers_pay(string name, string pays, string zone, int life, int marked)
    {
        var them = new Mind(no: pays == "1;1" ? "pay {2}" : null, yes: pays != "");
        var game = Open(new Mind("Foe|Blocked", numbers: "2"), them);
        var all = Lay(game, "their Foe 2/9, their Blocked 2/9, their Third 1/1, Mine 3/9, 2 tapped Snow-Covered Forest, tapped Forest");
        var card = Put(game, name, zone: Zone.Hand);
        Next(game, P1);
        Assert.False(Castable(game, card, "{2}{U}"));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, all[..3]);
        Lay(game, "4 their Plains");
        Buy(game, card, "{2}{U}", more: true);
        Assert.Equal(pays == "" ? 0 : 2 * int.Parse(pays[..1]), game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, all[..3], (all[3], all[1]));
        Assert.Equal((life - 1, marked), (Life(game), Damage(game, all[3])));
        Assert.Equal(pays == "1;1" ? 0 : 3, Damage(game, all[1]));
        Assert.Equal("Battlefield,Battlefield", Zones(game, all[..2]));
        Combat(game, Step.EndCombat, []);
        Assert.Equal($"{zone},{zone},Battlefield", Zones(game, all[..3]));
    }

    [Theory]
    [InlineData("Winter's Chill", 2, 2)]
    [InlineData("Winter's Chill", 5, 3)]
    public void Winters_Chill_is_bound_by_snow_lands_and_attackers(string name, int snow, int most)
    {
        var me = new Mind(string.Join("|", Enumerable.Repeat("Foe", most)), numbers: $"{most}");
        var game = Open(me);
        var all = Lay(game, $"their Foe 2/9, their Foe 2/9, their Foe 2/9, {snow} tapped Snow-Covered Forest");
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, all[..3]);
        Buy(game, name, "{9}{U}", more: true, left: 9 - most);
        Assert.EndsWith($"-{most}", me.Asked[0]);
        var late = Put(game, name, zone: Zone.Hand);
        Assert.True(Castable(game, late, "{9}{U}"));
        Combat(game, Step.DeclareBlockers, all[..3]);
        Assert.False(Castable(game, late, "{9}{U}"));
    }

    [Theory]
    [InlineData("Disorienting Choice", "Rock", true, "Exile", 0)]
    [InlineData("Disorienting Choice", "Rock", false, "Battlefield", 1)]
    [InlineData("Disorienting Choice", "-", false, "Battlefield", 0)]
    public void Disorienting_Choice_exiles_or_ramps(string name, string aim, bool gives, string zone, int lands)
    {
        var me = new Mind(aim + ";Maze of Ith");
        var game = Open(me, new Mind(yes: gives));
        var all = Lay(game, "their Rock is Artifact, their Spell is Enchantment, their Foe 2/2, Mine is Artifact, top Maze of Ith");
        Play(game, name, "{3}{G}");
        Assert.Equal(("Rock|Spell", zone, lands), (me.Seen[0], $"{In(game, all[0])}", On(game, "Maze of Ith")));
        if (lands == 1)
            Assert.True(Tapped(game, all[4]));
        Assert.Equal(41 - lands, Library(game));
    }

    [Theory]
    [InlineData("Grisly Sigil", false, false, 1)]
    [InlineData("Grisly Sigil", true, false, 3)]
    [InlineData("Grisly Sigil", true, true, 1)]
    public void Grisly_Sigil_hurts_more_what_is_hurt(string name, bool hurt, bool combat, int damage)
    {
        var game = Open(new Mind("Foe", no: "Casualty"));
        var all = Lay(game, "their Foe 2/9, Mine 2/2");
        if (hurt) game.DealDamage(all[1], TargetRef.Of(all[0]), 1, combat);
        Play(game, name, "{B}");
        Assert.Equal((damage + (hurt ? 1 : 0), 20 + damage), (Damage(game, all[0]), Life(game)));
    }

    [Theory]
    [InlineData("Grisly Sigil", "Foe", 4, 24, 3)]
    [InlineData("Grisly Sigil", "Jace Beleren", 1, 22, 2)]
    public void Grisly_Sigil_with_casualty_strikes_twice(string name, string second, int damage, int life, int loyalty)
    {
        var game = Open(new Mind($"Foe;{second}"));
        var all = Lay(game, "their Foe 2/9, Mine 1/1, their Jace Beleren, Weak 0/1");
        Play(game, name, "{B}");
        Assert.Equal((damage, life, loyalty, Zone.Graveyard), (Damage(game, all[0]), Life(game), Loyalty(game, all[2]), In(game, all[1])));
    }

    [Theory]
    [InlineData("Dire-Strain Rampage", "Rock", true, "Graveyard", 1)]
    [InlineData("Dire-Strain Rampage", "Maze of Ith", true, "Graveyard", 2)]
    [InlineData("Dire-Strain Rampage", "Maze of Ith", false, "Graveyard", 0)]
    [InlineData("Dire-Strain Rampage", "Darksteel Citadel", true, "Battlefield", 1)]
    public void Dire_Strain_Rampage_gives_lands_for_what_it_destroys(string name, string aim, bool search, string zone, int lands)
    {
        var me = new Mind(aim + ";Foe");
        var game = Open(me, new Mind(yes: search));
        var all = Lay(game, "their Rock is Artifact, their Maze of Ith, their Darksteel Citadel, their Foe 2/2, their Spell is Enchantment");
        var card = Play(game, name, "{1}{R}{G}");
        Assert.Equal((zone, lands, lands), ($"{In(game, all.Single(x => game.State.Object(x).Card.Name == aim))}", On(game, "Plains", P1), game.State.Battlefield.Count(x => x.Tapped)));
        Assert.Equal("Darksteel Citadel|Maze of Ith|Rock|Spell", me.Seen[0]);
        if (aim != "Rock") return;
        game = Open(new Mind("Mine"), null);
        Lay(game, "Mine is Artifact");
        card = Put(game, name, zone: Zone.Graveyard);
        Buy(game, card, "{3}{R}{G}", "flashback");
        Assert.Equal((Zone.Exile, 1), (In(game, card), On(game, "Forest")));
    }

    [Theory]
    [InlineData("Beseech the Mirror", "Four 4/4 Bear {3}{G}", true, true, "Battlefield")]
    [InlineData("Beseech the Mirror", "Four 4/4 Bear {3}{G}", true, false, "Hand")]
    [InlineData("Beseech the Mirror", "Four 4/4 Bear {4}{G}", true, true, "Hand")]
    [InlineData("Beseech the Mirror", "Four 4/4 Bear {3}{G}", false, true, "Hand")]
    public void Beseech_the_Mirror_casts_what_it_finds_when_bargained(string name, string card, bool bargain, bool cast, string zone)
    {
        var me = new Mind("Four", no: (bargain, cast) switch { (false, _) => "Bargain", (_, false) => "Cast", _ => null });
        var game = Open(me);
        var all = Lay(game, $"top {card}, top Shock, Rock is Artifact, Mine 2/2");
        Play(game, name, "{1}{B}{B}{B}");
        Assert.Equal((zone, bargain ? Zone.Graveyard : Zone.Battlefield), ($"{In(game, all[0])}", In(game, all[2])));
        Assert.False(game.State.Object(all[0]).FaceDown);
        Assert.Equal(41, Library(game));
    }

    [Theory]
    [InlineData("Finale of Promise", "Shock;Lava Spike;P1;P1", 1, 15, "Exile,Exile")]
    [InlineData("Finale of Promise", "Shock;-;P1", 1, 18, "Exile,Graveyard")]
    public void Finale_of_Promise_casts_from_the_graveyard(string name, string aims, int x, int life, string zones)
    {
        var me = new Mind(aims, numbers: $"{x}");
        var game = Open(me);
        var all = Lay(game, "grave Shock, grave Lava Spike, grave Divination, grave Mine 2/2 Bear {G}, their grave Opt");
        Buy(game, name, $"{{{x}}}{{R}}{{R}}", more: true);
        Assert.Equal((life, zones, "Shock", "Lava Spike"), (Life(game, P1), Zones(game, all[..2]), me.Seen[0], me.Seen[1]));
        Assert.Equal(Zone.Graveyard, In(game, all[2]));
    }

    [Fact]
    public void Finale_of_Promise_copies_each_twice_with_ten()
    {
        var game = Open(new Mind("Shock;Lava Spike;P1;P1;Foe;Foe;P1;P1", numbers: "10"));
        var foe = Lay(game, "grave Shock, grave Lava Spike, their Foe 2/9")[2];
        Buy(game, "Finale of Promise", "{10}{R}{R}", more: true);
        Assert.Equal((11, 4), (20 - Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Finale_of_Promise_need_not_cast_them()
    {
        var game = Open(new Mind("Shock;Lava Spike", numbers: "2", yes: false));
        var all = Lay(game, "grave Shock, grave Lava Spike");
        Buy(game, "Finale of Promise", "{2}{R}{R}", more: true);
        Assert.Equal((20, "Graveyard,Graveyard"), (Life(game, P1), Zones(game, all)));
    }

    [Fact]
    public void Lethal_Scheme_leaves_an_indestructible_target_as_it_was()
    {
        var game = Open(new Mind("Darksteel Myr;Shock"));
        var all = Lay(game, "One 1/1 Bear {B}, their Darksteel Myr, hand Shock");
        Buy(game, "Lethal Scheme", "{2}{B}", more: true);
        Assert.Equal((1, 0, Zone.Battlefield), (Counters(game, all[0]), Counters(game, all[1]), In(game, all[1])));
    }

    [Fact]
    public void Glyph_of_Reincarnation_counts_a_token_that_died()
    {
        var game = Open(new Mind("Brick;Old"));
        var all = Lay(game, "Brick 0/9 Wall, their grave Old 5/5, their grave Other 1/1");
        Cast(game, "Raise the Alarm", P1);
        Next(game, P1);
        game.Emit(new SummoningSicknessCleared(P1));
        var token = Tokens(game, P1)[0].Id;
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [token], (all[0], token));
        Assert.True(game.State.Object(token).Tapped);
        Begin(game, Step.Main2, P1);
        Buy(game, "Glyph of Reincarnation", "{G}");
        Assert.Equal((1, "Battlefield,Battlefield,Graveyard"), (Tokens(game, P1).Count, Zones(game, all)));
    }


    [Fact]
    public void Unexplained_Absence_cloaks_for_the_controller_of_a_stolen_permanent()
    {
        var game = Open(new Mind("Lent;-"));
        var lent = Put(game, Creature("Lent"), P1);
        game.Emit(new ControlChanged(lent, P0));
        Lay(game, "top Serra Angel, their top Shock, their Foe 2/2");
        Play(game, "Unexplained Absence", "{3}{W}");
        Assert.Equal((Zone.Exile, 1, 0), (In(game, lent), Cloaked(game, P0), Cloaked(game, P1)));
    }

    [Fact]
    public void Vorinclex_Monstrous_Raider_counts_poison_too()
    {
        var game = Open();
        var all = Lay(game, "Vorinclex; Monstrous Raider, Skrelv; Defector Mite, their Skrelv; Defector Mite");
        Hit(game, all[1], P1, 1);
        Hit(game, all[2], P0, 1);
        Assert.Equal((2, 0), (game.P1().Poison, game.P0().Poison));
    }

    [Theory]
    [InlineData("Ballot Broker", "evidence;evidence;bribery", 2, 1)]
    [InlineData("Ballot Broker", "evidence;evidence;Don't vote again", 2, 0)]
    [InlineData("Ballot Broker", "evidence;Don't vote again", 1, 0)]
    public void Ballot_Broker_and_Tivit_may_each_vote_once_more(string name, string votes, int clues, int treasures)
    {
        var (me, them) = (new Mind(says: votes), new Mind(says: "evidence"));
        var game = Open(me, them);
        Play(game, name, "{2}{W}");
        Enter(game, "Tivit, Seller of Secrets");
        Assert.Equal((clues + 1, treasures), (On(game, "Clue"), On(game, "Treasure")));
    }

    [Theory]
    [InlineData(true, "Exile,Battlefield")]
    [InlineData(false, "Exile,Exile")]
    public void Ballot_Broker_may_vote_for_a_permanent_once_more(bool again, string zones)
    {
        var game = Open(new Mind("Foe;Foe", yes: again), new Mind("Other"));
        var all = Lay(game, "Ballot Broker, their Foe 2/2, their Other 2/2");
        Cast(game, "Council's Judgment");
        Assert.Equal(zones, Zones(game, all[1..]));
    }
}
