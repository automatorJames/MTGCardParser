using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 121: the longest texts with an ability of their own: melding, crafting, Sagas, copies with exceptions, votes and dice.</summary>
public sealed class Parcel121Tests : CardPlay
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
        _minds.Add(game, [me, them]);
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

    /// <summary>A step as the turn begins it: the untapping, the draw, the lore counter and the triggers of it.</summary>
    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>A whole beginning of a player's next turn, up to the main phase.</summary>
    static void Turn(Game game, PlayerId who)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, who));
        foreach (var step in new[] { Step.Untap, Step.Upkeep, Step.Draw, Step.Main1 })
            Go(game, step);
    }

    static ObjectId Ready(Game game, ObjectId id)
    {
        game.Emit(new SummoningSicknessCleared(game.State.Object(id).Controller));
        return id;
    }

    /// <summary>The next lore counter.</summary>
    static void Lore(Game game, ObjectId saga) => Count(game, saga, "lore", 1);

    static List<string> Made(Game game, PlayerId? who = null) => [.. Tokens(game, who).Select(x => Looks(game, x.Id)).Order(StringComparer.Ordinal)];

    static string Board(Game game, PlayerId? who = null) => Names(game, game.State.Battlefield.Where(x => x.Controller == (who ?? P0)).Select(x => x.Id));

    static ObjectId Find(Game game, string name, PlayerId? who = null) => game.State.Battlefield.Single(x => x.Card.Name == name && x.Controller == (who ?? P0)).Id;

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Order(StringComparer.Ordinal));

    static void Roll(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    static void Speed(Game game, PlayerId who, int speed) => game.Emit(new SpeedChanged(who, speed, game.State.Turn));

    [Fact]
    public void Jaxis_copies_another_creature_of_yours_until_the_end_step()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var jaxis = Ready(game, Buy(game, "Jaxis, the Troublemaker", "{3}{R}"));
        Lay(game, "Mine 3/4, Other 1/1, their Foe 2/2, hand Opt");
        OnlyAsASorcery(game, jaxis, "{R}{T}");
        Pay(game, jaxis, "{R}{T}");
        Assert.Equal("Mine|Other", me.Seen[0]);
        Assert.Equal((0, 2), (Hand(game), On(game, "Mine")));
        var token = Tokens(game).Single().Id;
        Assert.Equal(("3/4", true, false), (PT(game, token), Has(game, token, "Haste"), Has(game, Find(game, "Other"), "Haste")));
        Go(game, Step.End);
        Assert.Equal((0, 1, 1), (Tokens(game).Count, On(game, "Mine"), Hand(game)));
    }

    [Fact]
    public void Jaxis_lets_you_draw_when_the_token_dies_earlier()
    {
        var game = Open(new Mind("Mine"));
        var jaxis = Put(game, "Jaxis, the Troublemaker");
        Lay(game, "Mine 3/4, hand Opt");
        Pay(game, jaxis, "{R}{T}");
        Dies(game, Tokens(game).Single().Id);
        Assert.Equal(1, Hand(game));
        Go(game, Step.End);
        Assert.Equal((1, "Jaxis, the Troublemaker|Mine"), (Hand(game), Board(game)));
    }

    [Theory]
    [InlineData("blitz", "{1}{R}", true)]
    [InlineData("", "{3}{R}", false)]
    public void Jaxis_cast_for_blitz_is_gone_at_the_end_step(string way, string mana, bool blitz)
    {
        var game = Open();
        var jaxis = Buy(game, "Jaxis, the Troublemaker", mana, way);
        Assert.Equal(blitz, Has(game, jaxis, "Haste"));
        Go(game, Step.End);
        Assert.Equal((blitz ? Zone.Graveyard : Zone.Battlefield, blitz ? 1 : 0), (In(game, jaxis), Hand(game)));
    }

    [Theory]
    [InlineData("counter", "3/3", "")]
    [InlineData("banding", "2/2", "Banding")]
    [InlineData("first strike", "2/2", "FirstStrike")]
    [InlineData("trample", "2/2", "Trample")]
    public void Natures_Blessing_gives_one_of_four_things_for_good(string choice, string size, string keyword)
    {
        var game = Open(new Mind("Foe", choice, choice));
        var it = Buy(game, "Nature's Blessing", "{2}{G}{W}");
        var foe = Lay(game, "their Foe 2/2, Mine 2/2")[0];
        Assert.False(Offered(game, it, "{G}{W}"));
        Lay(game, "hand Opt");
        Pay(game, it, "{G}{W}");
        Assert.Equal((size, keyword, 0), (PT(game, foe), Kw(game, foe), Hand(game)));
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal((size, keyword), (PT(game, foe), Kw(game, foe)));
    }

    [Theory]
    [InlineData("Shock", "Ox 2/2", "Ox")]
    [InlineData("Shock", "Taiga", "Taiga")]
    public void Say_Its_Name_mills_three_and_returns_a_creature_or_land_card(string first, string second, string back)
    {
        var me = new Mind(back);
        var game = Open(me);
        Lay(game, $"top {first}, top {second}, top Opt, grave Old 1/1");
        var it = Buy(game, "Say Its Name", "{1}{G}");
        Assert.Equal((37 + 3, back, 4), (Library(game), HandOf(game), game.P0().Graveyard.Count));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal(new[] { "Old", back }.Order(StringComparer.Ordinal), me.Seen[0].Split('|'));
    }

    [Theory]
    [InlineData(Zone.Library)]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void Say_Its_Name_three_times_brings_Altanak(Zone from)
    {
        var game = Open(new Mind(no: from == Zone.Library ? null : "library too"));
        var altanak = Put(game, "Altanak, the Thrice-Called", P0, from);
        var all = Lay(game, "grave Say Its Name, grave Say Its Name");
        Assert.False(Offered(game, all[0]));
        var third = Lay(game, "grave Say Its Name, grave Opt")[0];
        OnlyAsASorcery(game, third, "");
        Pay(game, third);
        Assert.Equal((Zone.Battlefield, "Exile,Exile,Exile"), (In(game, altanak), Zones(game, all[0], all[1], third)));
        Assert.Equal("Opt", Names(game, game.P0().Graveyard));
        Assert.Equal(from == Zone.Library ? 1 : 0, game.Log.OfType<LibraryShuffled>().Count(x => x.EffectOf == P0));
    }

    [Fact]
    public void Araumi_gives_encore_for_the_mana_cost()
    {
        var me = new Mind("Dead");
        var game = Open(me);
        var araumi = Ready(game, Buy(game, "Araumi of the Dead Tide", "{1}{U}{B}"));
        var dead = Lay(game, "grave Dead 4/3 Ogre {2}{R}")[0];
        var foe = Lay(game, "their Foe 1/1")[0];
        Assert.False(Offered(game, dead, "{2}{R}"));
        Lay(game, "grave Opt");
        me.Aim("Opt");
        Pay(game, araumi, "{T}");
        Assert.Equal(("Dead", Zone.Graveyard, 1), (me.Seen[0], In(game, dead), game.P0().Graveyard.Count));
        OnlyAsASorcery(game, dead, "{2}{R}");
        Pay(game, dead, "{2}{R}");
        Assert.Equal(Zone.Exile, In(game, dead));
        var token = Tokens(game).Single().Id;
        Assert.Equal(("4/3 Red Creature Ogre", true), (Looks(game, token), Has(game, token, "Haste")));
        Fight(game, [], []);
        Assert.Equal((16, true), (Life(game, P1), Tapped(game, token)));
        Go(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, foe)));
    }

    [Fact]
    public void Araumi_gives_encore_for_this_turn_only_and_has_a_card_to_exile()
    {
        var game = Open(new Mind("Dead;Opt"));
        var araumi = Put(game, "Araumi of the Dead Tide");
        var dead = Lay(game, "grave Dead 4/3 Ogre {2}{R}, grave Opt")[0];
        Pay(game, araumi, "{T}");
        Assert.True(Offered(game, dead, "{2}{R}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Offered(game, dead, "{2}{R}"));
        game = Open();
        Assert.False(Offered(game, Put(game, "Araumi of the Dead Tide")));
    }

    [Fact]
    public void Mechtitan_Core_builds_Mechtitan_whose_parts_come_back()
    {
        var game = Open();
        var core = Buy(game, "Mechtitan Core", "{2}");
        var parts = Lay(game, "One is Artifact-Creature, Two is Artifact-Creature, Smuggler's Copter");
        var theirs = Lay(game, "their Lent is Artifact-Creature")[0];
        var others = Lay(game, "Rock is Artifact, Bear 2/2, their Foe is Artifact-Creature");
        Assert.False(Offered(game, core, "{5}", "exile"));
        game.Emit(new ControlChanged(theirs, P0));
        Pay(game, core, "{5}", "exile");
        Assert.Equal(("Exile,Exile,Exile,Exile,Exile", "Battlefield,Battlefield,Battlefield"), (Zones(game, [core, theirs, .. parts]), Zones(game, others)));
        var titan = Tokens(game).Single().Id;
        Assert.Equal("10/10 White Blue Black Red Green Artifact Creature Construct", Looks(game, titan));
        Assert.Equal("Flying,Haste,Lifelink,Trample,Vigilance", Kw(game, titan));
        Assert.Equal(("Mechtitan", true), (game.State.Object(titan).Card.Name, Now(game, titan).Supertypes.Contains("Legendary")));
        Dies(game, titan);
        Assert.Equal((Zone.Exile, "Battlefield,Battlefield,Battlefield,Battlefield"), (In(game, core), Zones(game, [theirs, .. parts])));
        Assert.All([theirs, .. parts], x => Assert.True(Tapped(game, x)));
        Assert.Equal((P1, P0), (game.State.Object(theirs).Controller, game.State.Object(parts[0]).Controller));
    }

    [Fact]
    public void Mechtitan_Core_is_crewed_by_two()
    {
        var game = Open();
        var core = Buy(game, "Mechtitan Core", "{2}");
        Lay(game, "Small 1/1");
        Assert.False(Offered(game, core, "", "crew"));
        Lay(game, "Small 1/1");
        Pay(game, core, text: "crew");
        Assert.Equal("2/4 Colorless Artifact Creature Vehicle", Looks(game, core));
    }

    [Theory]
    [InlineData("Simic Manipulator", 2, true)]
    [InlineData("Simic Manipulator", 1, false)]
    public void Simic_Manipulator_takes_a_creature_for_its_counters(string name, int removed, bool taken)
    {
        var me = new Mind(number: removed);
        var game = Open(me);
        var it = Ready(game, Buy(game, name, "{1}{U}{U}"));
        Assert.False(Offered(game, it));
        Count(game, it, "+1/+1", 3);
        var all = Lay(game, "their Foe 2/5, their Weak 1/1, their Big 4/4");
        me.Aim(taken ? "Foe" : "Weak");
        Pay(game, it, "{T}");
        Assert.Equal((3 - removed, taken ? P0 : P1, taken ? P1 : P0), (Counters(game, it), game.State.Object(all[0]).Controller, game.State.Object(all[1]).Controller));
        Assert.Equal(taken ? "Foe|Weak" : "Weak", me.Seen[^1]);
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal(P0, game.State.Object(all[taken ? 0 : 1]).Controller);
    }

    [Fact]
    public void Simic_Manipulator_does_nothing_to_a_creature_grown_meanwhile_and_evolves()
    {
        var game = Open(new Mind("Foe", number: 1));
        var it = Put(game, "Simic Manipulator");
        Cast(game, Creature("Large", 2, 2));
        Assert.Equal((1, "1/2"), (Counters(game, it), PT(game, it)));
        Cast(game, Creature("Small", 1, 2));
        Assert.Equal(1, Counters(game, it));
        var foe = Lay(game, "their Foe 1/1")[0];
        Pay(game, it, "{T}", settle: false);
        game.Emit(new CountersChanged(foe, "+1/+1", 1));
        Settle(game);
        Assert.Equal((P1, 0), (game.State.Object(foe).Controller, Counters(game, it)));
    }

    [Fact]
    public void Nita_casts_their_spell_with_any_mana_and_grows_your_creatures()
    {
        var me = new Mind("Shock");
        var game = Open(me);
        var nita = Buy(game, "Nita, Forum Conciliator", "{1}{W}{B}");
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their grave Shock, their grave Bear 2/2, grave Opt");
        OnlyAsASorcery(game, nita, "{2}");
        Pay(game, nita, "{2}");
        Assert.Equal(("Shock", "Graveyard,Battlefield,Exile"), (me.Seen[0], Zones(game, all[0], all[1], all[2])));
        Lay(game, "Other 1/1, hand Opt");
        me.Aim("P1");
        Buy(game, all[2], "{G}", more: true);
        Assert.Equal((18, 1, 1, 0, Zone.Exile), (Life(game, P1), Counters(game, nita), Counters(game, Find(game, "Other")), Counters(game, all[1]), In(game, all[2])));
        Buy(game, game.P0().Hand[0], "{U}");
        Assert.Equal(1, Counters(game, nita));
    }

    [Fact]
    public void Nitas_permission_ends_with_the_turn()
    {
        var game = Open();
        var nita = Put(game, "Nita, Forum Conciliator");
        Assert.False(Offered(game, nita, "{2}"));
        var all = Lay(game, "Mine 2/2, their grave Shock");
        Pay(game, nita, "{2}");
        Assert.True(CanCast(game, all[1]));
        Turn(game, P1);
        Assert.False(CanCast(game, all[1]));
        Assert.False(CanCast(game, all[1], P1));
        Turn(game, P0);
        Assert.False(CanCast(game, all[1]));
    }

    [Fact]
    public void Quintorius_exiles_a_card_for_a_Spirit_and_casts_it_for_one()
    {
        var me = new Mind("Divination");
        var game = Open(me);
        var it = Buy(game, "Quintorius, Loremaster", "{3}{R}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        var all = Lay(game, "grave Divination, grave Ox 2/2, grave Forest, their grave Shock, exiled Opt");
        Go(game, Step.End);
        Assert.Equal(("Divination", Zone.Exile, "3/2 White Red Creature Spirit"), (me.Seen[0], In(game, all[0]), Made(game).Single()));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, all[0]));
        me.Aim("Divination");
        Pay(game, it, "{1}{R}{W}{T}");
        Assert.Equal((0, "Divination"), (Tokens(game).Count, me.Seen[^1]));
        var (hand, library) = (Hand(game), Library(game));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == all[0]), P0);
        Settle(game);
        Assert.Equal((hand + 2, library - 1, Zone.Library, all[0]), (Hand(game), Library(game), In(game, all[0]), game.P0().Library[^1]));
    }

    [Fact]
    public void Quintorius_makes_no_Spirit_when_the_card_is_gone_and_the_permission_is_for_a_turn()
    {
        var game = Open();
        var it = Put(game, "Quintorius, Loremaster");
        var card = Lay(game, "grave Divination")[0];
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        game.MoveToZone(card, Zone.Hand);
        Settle(game);
        Assert.Empty(Tokens(game));
        game.MoveToZone(card, Zone.Graveyard);
        Go(game, Step.End);
        Turn(game, P0);
        Pay(game, it, "{1}{R}{W}{T}");
        Assert.True(CanCast(game, card));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, card));
    }

    [Theory]
    [InlineData("grave Shock, grave Opt, grave Forest, grave Ornithopter, their grave Divination", 4)]
    [InlineData("", 1)]
    public void Broodspinner_leaves_an_Insect_for_each_card_type(string graves, int insects)
    {
        var game = Open(new Mind("-"));
        var it = Ready(game, Buy(game, "Broodspinner", "{B}{G}"));
        Assert.Equal((true, 1), (Has(game, it, "Reach"), game.Log.OfType<Scryed>().Count(x => x.Surveil && x.Top.Count + x.Bottom.Count == 2)));
        Assert.Empty(game.P0().Graveyard);
        Lay(game, graves);
        Pay(game, it, "{4}{B}{G}{T}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal(Enumerable.Repeat("1/1 Black Green Creature Insect", insects), Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Soul_Separator_parts_a_soul_from_its_body()
    {
        var me = new Mind("Serra Angel");
        var game = Open(me);
        var it = Buy(game, "Soul Separator", "{3}");
        var all = Lay(game, "grave Serra Angel, grave Opt, their grave Ox 2/2");
        Pay(game, it, "{5}{T}");
        Assert.Equal(("Serra Angel", "Graveyard,Exile"), (me.Seen[0], Zones(game, it, all[0])));
        Assert.Equal(new[] { "1/1 White Creature Angel Spirit", "4/4 Black Creature Zombie" }, Made(game));
        var spirit = Find(game, "Serra Angel");
        Assert.Equal(("Flying,Vigilance", 5), (Kw(game, spirit), game.State.Object(spirit).ManaValue));
    }

    [Fact]
    public void Soul_Separator_measures_a_Tarmogoyf_in_the_graveyard()
    {
        var game = Open();
        var it = Put(game, "Soul Separator");
        Lay(game, "grave Tarmogoyf, grave Forest");
        Pay(game, it, "{5}{T}");
        Assert.Equal(new[] { "1/1 Green Creature Lhurgoyf Spirit", "3/4 Black Creature Zombie" }, Made(game));
    }

    [Theory]
    [InlineData("Outpace Oblivion", 4, 1, 20, 18)]
    [InlineData("Outpace Oblivion", 3, 4, 18, 20)]
    [InlineData("Outpace Oblivion", 2, 0, 18, 18)]
    public void Outpace_Oblivion_burns_who_is_slower(string name, int mine, int theirs, int life, int foes)
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var foe = Lay(game, "their Foe 5/6, Mine 2/2")[0];
        var it = Buy(game, name, "{2}{R}");
        Assert.Equal((1, 0, 5, "Foe|Mine"), (game.P0().Speed, game.P1().Speed, Damage(game, foe), me.Seen[0]));
        Speed(game, P0, mine);
        Speed(game, P1, theirs);
        Pay(game, it, "{2}");
        Assert.Equal((life, foes, Zone.Graveyard), (Life(game), Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("Rootwire Amalgam", "", "{5}", "5/5 Colorless Artifact Creature Golem", 0, "15/15")]
    [InlineData("Rootwire Amalgam", "prototype", "{1}{G}", "2/3 Green Artifact Creature Golem", 0, "6/6")]
    [InlineData("Rootwire Amalgam", "prototype", "{1}{G}", "2/3 Green Artifact Creature Golem", 1, "9/9")]
    public void Rootwire_Amalgam_becomes_a_Golem_three_times_as_strong(string name, string way, string mana, string looks, int counters, string size)
    {
        var game = Open();
        var it = Buy(game, name, mana, way);
        Assert.Equal(looks, Looks(game, it));
        Count(game, it, "+1/+1", counters);
        OnlyAsASorcery(game, it, "{3}{G}{G}");
        Pay(game, it, "{3}{G}{G}");
        var golem = Tokens(game).Single().Id;
        Assert.Equal((Zone.Graveyard, size + " Colorless Artifact Creature Golem", true), (In(game, it), Looks(game, golem), Has(game, golem, "Haste")));
        Turn(game, P1);
        Assert.Equal((size, false), (PT(game, golem), Has(game, golem, "Haste")));
    }

    [Theory]
    [InlineData("dies")]
    [InlineData("discarded")]
    [InlineData("milled")]
    [InlineData("spell")]
    public void Dauthi_Voidwalker_swallows_what_goes_to_their_graveyard(string how)
    {
        var game = Open(new Mind("P1"));
        var it = Buy(game, "Dauthi Voidwalker", "{B}{B}");
        Assert.True(Has(game, it, "Shadow"));
        var mine = Lay(game, "Mine 2/2")[0];
        var card = how switch
        {
            "dies" => Lay(game, "their Foe 2/2")[0],
            "milled" => Top(game, "Shock", P1),
            "spell" => Cast(game, "Opt", P1),
            _ => Lay(game, "their hand Shock")[0],
        };
        if (how == "dies") Dies(game, card);
        if (how == "milled") Cast(game, "Tome Scour");
        if (how == "discarded") Cast(game, "Mind Rot");
        Dies(game, mine);
        Assert.Equal((Zone.Exile, 1, 0), (In(game, card), Counters(game, card, "void"), game.P1().Graveyard.Count));
        Assert.Equal((Zone.Graveyard, 0), (In(game, mine), Counters(game, mine, "void")));
    }

    [Theory]
    [InlineData("Dauthi Voidwalker", "Foe")]
    [InlineData("Dauthi Voidwalker", "Taiga")]
    public void Dauthi_Voidwalker_plays_a_swallowed_card_for_nothing(string name, string wanted)
    {
        var me = new Mind(wanted);
        var game = Open(me);
        var it = Put(game, name);
        var all = Lay(game, "their Foe 2/2, their Taiga, their exiled Other 2/2");
        Dies(game, all[0]);
        Dies(game, all[1]);
        Pay(game, it, "{T}");
        Assert.Equal(("Foe|Taiga", Zone.Graveyard), (me.Seen[0], In(game, it)));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        var action = game.LegalActions(P0).Single(x => x is CastSpell or MTGEngine.Core.PlayLand);
        game.Take(action, P0);
        Settle(game);
        var played = all[wanted == "Foe" ? 0 : 1];
        Assert.Equal((Zone.Battlefield, P0, 0), (In(game, played), game.State.Object(played).Controller, Counters(game, played, "void")));
    }

    [Fact]
    public void Dauthi_Voidwalkers_gift_is_for_this_turn()
    {
        var game = Open();
        var it = Put(game, "Dauthi Voidwalker");
        var foe = Lay(game, "their Foe 2/2")[0];
        Dies(game, foe);
        Pay(game, it, "{T}");
        Assert.True(CanCast(game, foe));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, foe));
    }

    [Theory]
    [InlineData("merfolk", "4/4", true)]
    [InlineData("goblin", "1/1", false)]
    public void A_Killer_Among_Us_is_found_among_three(string chosen, string size, bool found)
    {
        var me = new Mind(says: chosen);
        var game = Open(me);
        var it = Buy(game, "A Killer Among Us", "{4}{G}");
        Assert.Equal(new[] { "1/1 Blue Creature Merfolk", "1/1 Red Creature Goblin", "1/1 White Creature Human" }, Made(game));
        Assert.Equal("Human / Merfolk / Goblin", me.Options[0], ignoreCase: true);
        var merfolk = Tokens(game).Single(x => Now(game, x.Id).Subtypes.Contains("Merfolk")).Id;
        var mine = Lay(game, "Mine 2/2")[0];
        Assert.False(Offered(game, it));
        Next(game, P0);
        Combat(game, Step.DeclareAttackers, [merfolk, mine]);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, size, found, "2/2"), (In(game, it), PT(game, merfolk), Has(game, merfolk, "Deathtouch"), PT(game, mine)));
        Next(game, P1);
        Assert.Equal((size, false), (PT(game, merfolk), Has(game, merfolk, "Deathtouch")));
    }

    [Theory]
    [InlineData("hand", true)]
    [InlineData("top", true)]
    [InlineData("hand", false)]
    public void Eladamri_puts_a_revealed_creature_onto_the_battlefield(string from, bool creature)
    {
        var what = creature ? "Ox 5/5" : "Shock";
        var me = new Mind(creature ? "Ox" : "Shock", from, from);
        var game = Open(me);
        var it = Ready(game, Buy(game, "Eladamri, Korvecdal", "{1}{G}{G}"));
        var card = Lay(game, $"{from} {what}")[0];
        var one = Lay(game, "One 1/1")[0];
        Assert.False(Offered(game, it, "{G}"));
        var two = Lay(game, "Two 1/1")[0];
        me.Aim("One|Two");
        Next(game, P1);
        Assert.False(Offered(game, it, "{G}"));
        Next(game, P0);
        Pay(game, it, "{G}{T}");
        Assert.Equal((true, true), (Tapped(game, one), Tapped(game, two)));
        Assert.Equal(creature ? Zone.Battlefield : Zone.Hand, In(game, card));
        Assert.Contains(card, game.Log.OfType<Revealed>().SelectMany(x => x.Objects));
    }

    [Fact]
    public void Eladamri_sees_and_casts_creatures_from_the_top()
    {
        var game = Open();
        Put(game, "Eladamri, Korvecdal");
        var ox = Top(game, Creature("Ox", 5, 5));
        Settle(game);
        Assert.Equal((true, false), (game.State.Object(ox).IsKnownTo(P0), game.State.Object(ox).IsKnownTo(P1)));
        Buy(game, ox, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, ox));
        Assert.False(CanCast(game, Top(game, "Shock")));
        Assert.False(CanCast(game, Top(game, "Dryad Arbor")));
    }

    [Fact]
    public void Hanweir_Battlements_gives_haste_and_melds_with_the_Garrison()
    {
        var game = Open(new Mind("Mine"));
        var land = PlayLand(game, "Hanweir Battlements // Hanweir, the Writhing Township");
        Assert.Equal("C", TapsFor(game, land));
        var mine = Lay(game, "Mine 2/2")[0];
        Pay(game, land, "{R}{T}", "haste");
        Assert.True(Has(game, mine, "Haste"));
        game.Emit(new Untapped(land));
        var garrison = Put(game, "Hanweir Garrison // Hanweir, the Writhing Township");
        Count(game, garrison, "+1/+1", 2);
        Pay(game, land, "{3}{R}{R}{T}", "meld");
        var it = Find(game, "Hanweir, the Writhing Township");
        Assert.Equal(("7/4 Colorless Creature Eldrazi Ooze", "Haste,Trample", "Hanweir, the Writhing Township|Mine"), (Looks(game, it), Kw(game, it), Board(game)));
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(Enumerable.Repeat("3/2 Colorless Creature Eldrazi Horror", 2), Made(game));
        Assert.All(Tokens(game), x => Assert.Equal((true, true), (x.Tapped, x.Attacking)));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [it]);
        Assert.Equal(20 - 13, Life(game, P1));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, land), In(game, garrison)));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("lent")]
    [InlineData("theirs")]
    public void Hanweir_Battlements_needs_a_Garrison_you_own_and_control(string garrison)
    {
        var game = Open();
        var land = Put(game, "Hanweir Battlements // Hanweir, the Writhing Township");
        if (garrison != "none")
        {
            var other = Put(game, "Hanweir Garrison // Hanweir, the Writhing Township", P1);
            if (garrison == "lent") game.Emit(new ControlChanged(other, P0));
        }
        if (Offered(game, land, "{3}{R}{R}", "meld"))
            Pay(game, land, "{3}{R}{R}{T}", "meld");
        Assert.Equal((Zone.Battlefield, 0), (In(game, land), On(game, "Hanweir, the Writhing Township")));
    }

    [Fact]
    public void Niko_makes_Shards_that_scry_and_draw()
    {
        var game = Open();
        Buy(game, "Niko, Light of Hope", "{2}{W}{U}");
        Assert.Equal(Enumerable.Repeat("Colorless Enchantment Shard", 2), Made(game));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 1, 1), (Tokens(game).Count, Hand(game), Scried(game)));
    }

    [Fact]
    public void Niko_turns_the_Shards_into_the_exiled_creature_until_the_next_end_step()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var niko = Ready(game, Buy(game, "Niko, Light of Hope", "{2}{W}{U}"));
        var all = Lay(game, "Mine 4/5, their Foe 2/2, Other 1/1");
        Count(game, all[0], "+1/+1", 1);
        Pay(game, niko, "{2}{T}");
        Assert.Equal((Zone.Exile, "Mine|Other"), (In(game, all[0]), me.Seen[0]));
        Assert.Equal(Enumerable.Repeat("4/5 Green Creature Bear", 2), Made(game));
        Go(game, Step.End);
        Assert.Equal((Zone.Battlefield, 0, "4/5"), (In(game, all[0]), Counters(game, all[0]), PT(game, all[0])));
        Assert.Equal(Enumerable.Repeat("Colorless Enchantment Shard", 2), Made(game));
    }

    [Fact]
    public void Niko_does_nothing_when_the_creature_is_gone()
    {
        var game = Open();
        var niko = Ready(game, Buy(game, "Niko, Light of Hope", "{2}{W}{U}"));
        var mine = Lay(game, "Mine 4/5")[0];
        Pay(game, niko, "{2}{T}", settle: false);
        Dies(game, mine);
        Assert.Equal(Enumerable.Repeat("Colorless Enchantment Shard", 2), Made(game));
    }

    [Fact]
    public void Ore_Rich_Stalactite_pays_for_instants_and_sorceries_only()
    {
        var game = Open(new Mind("P1"));
        var it = Buy(game, "Ore-Rich Stalactite // Cosmium Catalyst", "{1}{R}");
        var (shock, goblin) = (Put(game, "Shock", P0, Zone.Hand), Put(game, Creature("Gob", cost: "{R}"), P0, Zone.Hand));
        Assert.True(Way(game, goblin, "") is null);
        Buy(game, shock, "");
        Assert.Equal((18, true), (Life(game, P1), Tapped(game, it)));
    }

    [Fact]
    public void Cosmium_Catalyst_is_crafted_with_four_red_spells_and_casts_one_of_them_at_random()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Put(game, "Ore-Rich Stalactite // Cosmium Catalyst");
        var used = Lay(game, "grave Shock, grave Lava Spike, grave Lightning Bolt");
        Lay(game, "grave Opt, grave Gob 1/1 Goblin {R}, their grave Shock");
        Assert.False(Offered(game, it, "{3}{R}{R}", "craft"));
        used = [.. used, .. Lay(game, "grave Burst Lightning")];
        OnlyAsASorcery(game, it, "{3}{R}{R}", "craft");
        Pay(game, it, "{3}{R}{R}", "craft");
        Assert.Equal(("Cosmium Catalyst", "Exile,Exile,Exile,Exile"), (game.State.Object(it).Card.Name, Zones(game, used)));
        Assert.Equal("Red Artifact", Looks(game, it));
        for (var i = 0; i < 4; i++) me.Aim("P1");
        HashSet<ObjectId> cast = [];
        for (var i = 0; i < 4; i++)
        {
            var before = Life(game, P1);
            game.Emit(new Untapped(it));
            Pay(game, it, "{1}{R}{T}");
            cast.UnionWith(used.Where(x => In(game, x) == Zone.Graveyard));
            Assert.Equal((i + 1, true), (cast.Count, Life(game, P1) < before));
        }
    }

    [Theory]
    [InlineData("{W}", 20)]
    [InlineData("", 18)]
    public void Skrelv_lends_toxic_and_hexproof_from_a_color(string mana, int life)
    {
        var (me, them) = (new Mind("Mine", says: "blue"), new Mind("Other;Mine"));
        var game = Open(me, them);
        var it = Ready(game, Buy(game, "Skrelv, Defector Mite", "{W}"));
        var all = Lay(game, "Mine 2/2, Other 2/2, their Blue 2/2 Bear {U}, their Green 2/2");
        Assert.True(Offered(game, it, mana));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((life, "Mine|Other", true), (Life(game), me.Seen[0], Tapped(game, it)));
        Cast(game, "Unsummon", P1);
        Cast(game, "Giant Growth", P1);
        Assert.Equal(("Blue|Green|Other|Skrelv, Defector Mite", "Blue|Green|Mine|Skrelv, Defector Mite", "5/5"), (them.Seen[0], them.Seen[1], PT(game, all[0])));
        Fight(game, [all[0]], (all[2], all[0]));
        Assert.Equal((15, 1), (Life(game, P1), game.P1().Poison));
        game.Emit(new Untapped(all[0]));
        Fight(game, [all[0]], (all[3], all[0]));
        Assert.Equal((15, 1, Zone.Graveyard), (Life(game, P1), game.P1().Poison, In(game, all[3])));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [all[0]], (all[2], all[0]));
        Assert.Equal((15, 1, Zone.Graveyard), (Life(game, P1), game.P1().Poison, In(game, all[2])));
    }

    [Fact]
    public void Skrelv_is_toxic_and_cannot_block()
    {
        var game = Open();
        var it = Ready(game, Buy(game, "Skrelv, Defector Mite", "{W}"));
        var foe = Lay(game, "their Foe 2/2")[0];
        Assert.False(Offered(game, it, "{W}"));
        Fight(game, [it]);
        Assert.Equal((19, 1), (Life(game, P1), game.P1().Poison));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Fight(game, [foe], (it, foe));
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("2", "2", true)]
    [InlineData("2", "3", false)]
    public void Expert_Level_Safe_is_opened_by_two_equal_numbers(string mine, string theirs, bool open)
    {
        var game = Open(new Mind(says: mine, number: int.Parse(mine)), new Mind(says: theirs, number: int.Parse(theirs)));
        var cards = Lay(game, "top Third, top Second, top First".Replace("Third", "Shock").Replace("Second", "Opt").Replace("First", "Ox 3/3"));
        var it = Buy(game, "Expert-Level Safe", "{2}");
        Assert.Equal("Library,Exile,Exile", Zones(game, cards));
        Assert.All(cards[1..], x => Assert.Equal((true, false, false), (game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P0), game.State.Object(x).IsKnownTo(P1))));
        Pay(game, it, "{1}{T}");
        Assert.Equal(open ? "Graveyard,Library,Hand,Hand" : "Battlefield,Exile,Exile,Exile", Zones(game, [it, .. cards]));
        Assert.Equal(!open, game.State.Object(cards[0]).FaceDown);
    }

    [Fact]
    public void Blaster_gives_artifact_creatures_modular_and_is_converted_by_their_counters()
    {
        var game = Open(new Mind());
        var it = Buy(game, "Blaster, Combat DJ // Blaster, Morale Booster", "{3}{R}{G}");
        Assert.Equal("3/3 Red Green Artifact Creature Robot", Looks(game, it));
        var bot = Cast(game, Thing("Bot", "{1}", "Artifact", "Creature"));
        var copter = Cast(game, "Smuggler's Copter");
        var rock = Cast(game, Thing("Rock", "{1}", "Artifact"));
        var bear = Cast(game, Bear);
        Cast(game, "Servo Exhibition");
        Assert.Equal("0,1,1,0,0,0,0", string.Join(",", new[] { it, bot, copter, rock, bear }.Concat(Tokens(game).Select(x => x.Id)).Select(x => Counters(game, x))));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal("Blaster, Combat DJ", game.State.Object(it).Card.Name.Split(" // ")[0]);
        (Agent(game, 0) as Mind).Aim("Blaster, Combat DJ");
        Dies(game, bot);
        Assert.Equal((1, "Red Green Artifact"), (Counters(game, it), Looks(game, it)));
    }

    static IDecisionMaker Agent(Game game, int who) => _minds.GetValue(game, _ => [])[who];

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, IDecisionMaker[]> _minds = [];

    [Fact]
    public void Blaster_cast_converted_moves_its_counters_to_an_artifact()
    {
        var me = new Mind("Rock", number: 2);
        var game = Open(me);
        var it = Buy(game, "Blaster, Combat DJ // Blaster, Morale Booster", "{1}{R}{G}", "converted");
        Assert.Equal((3, "Red Green Artifact"), (Counters(game, it), Looks(game, it)));
        var all = Lay(game, "Rock is Artifact, Bot is Artifact-Creature, Mine 2/2");
        OnlyAsASorcery(game, it, "{2}");
        Assert.True(Offered(game, it, "{2}"));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("Bot|Rock", 1, 2, true, 0), (me.Seen[0], Counters(game, it), Counters(game, all[0]), Has(game, all[0], "Haste"), game.P0().Pool.Total));
        Assert.False(Now(game, it).IsCreature);
        game.Emit(new Untapped(it));
        me.Aim("Bot");
        Assert.True(Offered(game, it, "{2}"));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((0, 1, "3/3 Red Green Artifact Creature Robot"), (Counters(game, it), Counters(game, all[1]), Looks(game, it)));
        Next(game, P1);
        Assert.False(Has(game, all[1], "Haste"));
    }

    [Theory]
    [InlineData("Parcelbeast", "Taiga", true, Zone.Battlefield)]
    [InlineData("Parcelbeast", "Taiga", false, Zone.Hand)]
    [InlineData("Parcelbeast", "Shock", true, Zone.Hand)]
    public void Parcelbeast_takes_the_top_card(string name, string top, bool yes, Zone where)
    {
        var game = Open(new Mind(yes: yes));
        var it = Ready(game, Buy(game, name, "{2}{G}{U}"));
        var card = Top(game, top);
        Pay(game, it, "{1}{T}");
        Assert.Equal((where, false, 40), (In(game, card), Tapped(game, card), Library(game)));
    }

    [Fact]
    public void Parcelbeast_mutates_onto_a_creature_that_keeps_its_own()
    {
        var game = Open(new Mind("Serra Angel", says: "over"));
        var all = Lay(game, "Serra Angel, Man 1/1 Human");
        Buy(game, "Parcelbeast", "{G}{U}", "mutate");
        var it = Board(game) == "Man|Parcelbeast" ? Find(game, "Parcelbeast") : all[0];
        Assert.Equal(("2/4", true), (PT(game, it), Has(game, it, "Flying")));
        var card = Top(game, "Taiga");
        Pay(game, it, "{1}{T}");
        Assert.Equal(Zone.Battlefield, In(game, card));
    }

    [Fact]
    public void Leonardo_makes_a_Thopter_of_a_discarded_artifact()
    {
        var me = new Mind("Rock");
        var game = Open(me);
        var it = Ready(game, Buy(game, "Leonardo da Vinci", "{2}{U}"));
        var rock = Lay(game, "hand Rock is Artifact {3}")[0];
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((Zone.Exile, 1), (In(game, rock), Hand(game)));
        var token = Find(game, "Rock");
        Assert.Equal(("0/2 Colorless Artifact Creature Thopter", "Flying", 3), (Looks(game, token), Kw(game, token), game.State.Object(token).ManaValue));
        Lay(game, "hand Opt, Mine 1/1");
        Pay(game, it, "{3}{U}{U}");
        Assert.Equal(("2/2", "1/1"), (PT(game, token), PT(game, Find(game, "Mine"))));
        Lay(game, "hand Opt");
        Assert.Equal("2/2", PT(game, token));
        Next(game, P1);
        Assert.Equal("0/2", PT(game, token));
    }

    [Theory]
    [InlineData("Shock")]
    [InlineData("Ox 3/3")]
    public void Leonardo_makes_nothing_of_another_card(string what)
    {
        var game = Open(new Mind(what.Split(' ')[0]));
        var it = Put(game, "Leonardo da Vinci");
        var card = Lay(game, "hand " + what)[0];
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, card), Tokens(game).Count));
    }

    [Theory]
    [InlineData("untaps")]
    [InlineData("leaves")]
    public void Tawnoss_Coffin_gives_back_the_creature_with_counters_and_Auras(string how)
    {
        var me = new Mind("Foe", no: "untap");
        var game = Open(me);
        var it = Buy(game, "Tawnos's Coffin", "{4}");
        var foe = Lay(game, "their Foe 2/2")[0];
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "charge", 1);
        var aura = Put(game, "Holy Strength");
        game.Emit(new Attached(aura, foe));
        Settle(game);
        Pay(game, it, "{3}{T}");
        Assert.Equal("Exile,Exile", Zones(game, foe, aura));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("Exile,Exile", true), (Zones(game, foe, aura), Tapped(game, it)));
        if (how == "untaps") { game.Emit(new Untapped(it)); Settle(game); }
        else Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield", true, 2, 1), (Zones(game, foe, aura), Tapped(game, foe), Counters(game, foe), Counters(game, foe, "charge")));
        Assert.Equal((P1, P0, foe), (game.State.Object(foe).Controller, game.State.Object(aura).Controller, game.State.Object(aura).AttachedTo.Value));
        Assert.Equal("5/6", PT(game, foe));
    }

    [Fact]
    public void Tawnoss_Coffin_untaps_in_your_untap_step_if_you_like_and_keeps_what_it_got_when_gone()
    {
        var game = Open();
        var it = Put(game, "Tawnos's Coffin");
        var foe = Lay(game, "their Foe 2/2")[0];
        Pay(game, it, "{3}{T}");
        Turn(game, P0);
        Assert.Equal((Zone.Battlefield, false), (In(game, foe), Tapped(game, it)));
        Pay(game, it, "{3}{T}", settle: false);
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Ice_Cauldron_keeps_a_card_and_the_mana_for_it()
    {
        var me = new Mind("Divination", number: 2);
        var game = Open(me);
        var it = Buy(game, "Ice Cauldron", "{4}");
        var all = Lay(game, "hand Divination, hand Forest, hand Opt");
        Pool(game, "{U}{R}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, "Divination|Opt", 1, true, 0), (In(game, all[0]), me.Seen[0], Counters(game, it, "charge"), Tapped(game, it), game.P0().Pool.Total));
        Assert.False(Way(game, all[0], "") is not null);
        Turn(game, P1);
        Assert.False(CanCast(game, all[0], P1));
        Turn(game, P0);
        Pool(game, "{4}");
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("{x}", StringComparison.OrdinalIgnoreCase));
        Assert.True(Way(game, all[2], "") is null);
        var hand = Hand(game);
        Pool(game, "{1}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == all[2]);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == all[0]), P0);
        Settle(game);
        Assert.Equal(0, game.P0().Pool.Total);
        Assert.Equal((hand + 2, 0, true, Zone.Graveyard), (Hand(game), Counters(game, it, "charge"), Tapped(game, it), In(game, all[0])));
    }

    [Fact]
    public void Ice_Cauldrons_card_may_be_cast_without_it_and_nothing_need_be_exiled()
    {
        var game = Open(new Mind("Divination", number: 0));
        var it = Put(game, "Ice Cauldron");
        var all = Lay(game, "hand Divination");
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, 1), (In(game, all[0]), Counters(game, it, "charge")));
        Dies(game, it);
        Turn(game, P0);
        var hand = Hand(game);
        Buy(game, all[0], "{2}{U}");
        Assert.Equal(hand + 2, Hand(game));
        game = Open(new Mind(number: 0, yes: false));
        it = Put(game, "Ice Cauldron");
        all = Lay(game, "hand Divination");
        (Agent(game, 0) as Mind).Aim("-");
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Hand, 1), (In(game, all[0]), Counters(game, it, "charge")));
    }

    [Fact]
    public void Illusionary_Mask_casts_what_its_mana_could_pay_for_face_down()
    {
        var me = new Mind("Ox", number: 3);
        var game = Open(me);
        var it = Buy(game, "Illusionary Mask", "{2}");
        var all = Lay(game, "hand Ox 5/5 Ox {2}{G}, hand Dear 4/4 Ox {3}{G}, hand Red 3/3 Ox {R}, hand Shock");
        OnlyAsASorcery(game, it, "{3}");
        Pool(game, "{G}{U}{U}");
        game.Take(Abilities(game, it).Single(), P0);
        ResolveTop(game);
        Assert.Equal((Zone.Stack, "Ox"), (In(game, all[0]), me.Seen[0]));
        Settle(game);
        Assert.Equal((Zone.Battlefield, true, "2/2 Colorless Creature", 0), (In(game, all[0]), game.State.Object(all[0]).FaceDown, Looks(game, all[0]), game.P0().Pool.Total));
        Dies(game, it);
        Hit(game, Put(game, Bear, P1), all[0], 2);
        Assert.Equal((Zone.Battlefield, false, "5/5"), (In(game, all[0]), game.State.Object(all[0]).FaceDown, PT(game, all[0])));
    }

    [Theory]
    [InlineData("attacks")]
    [InlineData("taps")]
    [InlineData("blocks")]
    public void Illusionary_Masks_creature_shows_itself(string how)
    {
        var me = new Mind("Ox", number: 3);
        var game = Open(me);
        var it = Put(game, "Illusionary Mask");
        var ox = Lay(game, "hand Ox 5/5 Ox {2}{G}")[0];
        Pool(game, "{G}{U}{U}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        var foe = Lay(game, "their Foe 1/1")[0];
        Turn(game, P1);
        Assert.True(game.State.Object(ox).FaceDown);
        if (how == "blocks")
        {
            Fight(game, [foe], (ox, foe));
            Assert.Equal((Zone.Graveyard, 20), (In(game, foe), Life(game)));
        }
        else
        {
            Turn(game, P0);
            if (how == "attacks") Fight(game, [ox]);
            else { game.Tap(ox); Settle(game); }
            Assert.Equal((how == "attacks" ? 15 : 20, true), (Life(game, P1), Tapped(game, ox)));
        }
        Assert.Equal((false, "5/5 Green Creature Ox"), (game.State.Object(ox).FaceDown, Looks(game, ox)));
    }

    [Fact]
    public void Urza_Lord_Protector_makes_spells_cheaper()
    {
        var game = Open(new Mind("P1"));
        Buy(game, "Urza, Lord Protector // Urza, Planeswalker", "{1}{W}{U}");
        Buy(game, "Divination", "{1}{U}");
        Buy(game, "Lava Spike", "{R}");
        Buy(game, "Ornithopter", "");
        Cast(game, Thing("Rock", "{2}", "Artifact"));
        Assert.True(Way(game, Lay(game, "hand Ox 2/2")[0], "{G}") is null);
    }

    static ObjectId MeldUrza(Game game)
    {
        var it = Put(game, "Urza, Lord Protector // Urza, Planeswalker");
        game.Emit(new Tapped(Enter(game, "The Mightstone and Weakstone // Urza, Planeswalker")));
        OnlyAsASorcery(game, it, "{7}");
        Pay(game, it, "{7}");
        Assert.Equal("Urza, Planeswalker", Board(game));
        return Find(game, "Urza, Planeswalker");
    }

    static void Loyal(Game game, ObjectId id, string ability) => game.Take(Abilities(game, id).First(x => x.Text.Contains(ability, StringComparison.OrdinalIgnoreCase)), P0);

    [Fact]
    public void Urza_melds_and_acts_twice_a_turn()
    {
        var me = new Mind();
        var game = Open(me);
        var it = MeldUrza(game);
        Assert.Equal(("White Blue Planeswalker Urza", 7), (Looks(game, it), Counters(game, it, "loyalty")));
        Loyal(game, it, "cost {2} less");
        Settle(game);
        Assert.Equal((22, 9), (Life(game), Counters(game, it, "loyalty")));
        Buy(game, "Divination", "{U}");
        Assert.True(Way(game, Lay(game, "hand Ox 2/2")[0], "{G}") is null);
        var hand = Hand(game);
        me.Aim("Ox");
        Loyal(game, it, "draw two");
        Settle(game);
        Assert.Equal((hand + 1, 10), (Hand(game), Counters(game, it, "loyalty")));
        Assert.Empty(Abilities(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Way(game, Put(game, "Divination", P0, Zone.Hand), "{1}{U}") is null);
        Loyal(game, it, "create two");
        Settle(game);
        Assert.Equal(Enumerable.Repeat("1/1 Colorless Artifact Creature Soldier", 2), Made(game));
        Loyal(game, it, "create two");
        Settle(game);
        Assert.Equal((4, 10, 0), (Tokens(game).Count, Counters(game, it, "loyalty"), Abilities(game, it).Count));
    }

    [Fact]
    public void Urza_Planeswalker_exiles_a_permanent_and_destroys_the_rest()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var it = MeldUrza(game);
        Count(game, it, "loyalty", 6);
        var all = Lay(game, "their Foe 2/2, their Rock is Artifact, Mine 2/2, Stone is Artifact, their Forest, Charm is Enchantment");
        Loyal(game, it, "exile target");
        Settle(game);
        Assert.Equal((Zone.Exile, 10), (In(game, all[0]), Counters(game, it, "loyalty")));
        Assert.DoesNotContain("Forest", me.Seen[0]);
        Count(game, it, "loyalty", 1);
        Loyal(game, it, "destroy all");
        Settle(game);
        Assert.Equal(("Exile,Graveyard,Graveyard,Battlefield,Battlefield,Graveyard", Zone.Battlefield, 1), (Zones(game, all), In(game, it), Counters(game, it, "loyalty")));
        Next(game, P1);
        Assert.False(Has(game, all[3], "Indestructible"));
    }

    [Fact]
    public void Frodo_becomes_a_Scout_and_then_a_Rogue()
    {
        var game = Open();
        var it = Ready(game, Buy(game, "Frodo, Sauron's Bane", "{W}"));
        Assert.Equal("1/2 White Creature Citizen Halfling", Looks(game, it));
        Use(game, it, "scout, it");
        Assert.Equal(("1/2", "1/2 White Creature Citizen Halfling"), (PT(game, it), Looks(game, it)));
        Use(game, it, "citizen, it");
        Assert.Equal(("2/3 White Creature Halfling Scout", true), (Looks(game, it), Has(game, it, "Lifelink")));
        Use(game, it, "scout, it");
        Assert.Equal(("2/3 White Creature Halfling Rogue", true), (Looks(game, it), Has(game, it, "Lifelink")));
        Use(game, it, "citizen, it");
        Assert.Equal("2/3 White Creature Halfling Rogue", Looks(game, it));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("2/3 White Creature Halfling Rogue", Looks(game, it));
        for (var i = 1; i <= 4; i++)
        {
            Fight(game, [it]);
            game.Emit(new Untapped(it));
            Assert.Equal((i, false), (game.P0().RingTempted, game.P1().Lost));
        }
        Hit(game, it, P1, 1, combat: false);
        Assert.False(game.P1().Lost);
        Fight(game, [it]);
        Assert.Equal((4, true, false), (game.P0().RingTempted, game.P1().Lost, game.P0().Lost));
    }

    [Theory]
    [InlineData("Frodo, Sauron's Bane", "citizen, it", "{W}{B}")]
    [InlineData("Frodo, Sauron's Bane", "citizen, it", "{B}{B}")]
    [InlineData("Frodo, Sauron's Bane", "scout, it", "{B}{B}{B}")]
    public void Frodos_changes_have_their_price(string name, string text, string mana)
    {
        var game = Open();
        var it = Put(game, name);
        Assert.True(Offered(game, it, mana, text));
        Assert.False(Offered(game, it, mana[3..], text));
        Assert.False(Offered(game, it, "{R}" + mana[3..], text));
    }

    [Theory]
    [InlineData("Mavinda, Students' Advocate", "Giant Growth", "Mine", "{G}", 5)]
    [InlineData("Mavinda, Students' Advocate", "Giant Growth", "Foe", "{8}{G}", 2)]
    [InlineData("Mavinda, Students' Advocate", "Opt", "", "{8}{U}", 2)]
    public void Mavinda_casts_a_spell_from_the_graveyard_and_asks_more_when_it_isnt_for_yours(string name, string spell, string aim, string mana, int power)
    {
        var me = new Mind(spell);
        var game = Open(me);
        var it = Buy(game, name, "{2}{W}");
        Assert.True(Has(game, it, "Flying"));
        var all = Lay(game, $"grave {spell}, Mine 2/2, their Foe 2/2, grave Ox 2/2, their grave Shock");
        Assert.True(Way(game, all[0], mana) is null);
        Pay(game, it);
        Assert.Equal((spell, 0), (me.Seen[0], Abilities(game, it).Count));
        if (aim != "") me.Aim(aim);
        if (mana.StartsWith("{8}"))
            Assert.True(Way(game, all[0], mana[3..]) is null || aim == "Foe");
        Buy(game, all[0], mana, more: true);
        Assert.Equal((Zone.Exile, power), (In(game, all[0]), Now(game, all[1]).Power));
        Turn(game, P0);
        Assert.True(Offered(game, it) == game.P0().Graveyard.Any(x => Now(game, x).Types.Contains("Instant")));
    }

    [Fact]
    public void Mavindas_permission_is_for_this_turn()
    {
        var game = Open();
        var it = Put(game, "Mavinda, Students' Advocate");
        var card = Lay(game, "grave Giant Growth, Mine 2/2")[0];
        Pay(game, it);
        Assert.True(Way(game, card, "{G}") is not null);
        Turn(game, P1);
        Assert.True(Way(game, card, "{8}{G}") is null);
    }

    [Fact]
    public void Urzas_Engine_gains_banding_and_gives_its_band_trample()
    {
        var game = Open(new Mind(), new Mind());
        var it = Ready(game, Buy(game, "Urza's Engine", "{5}"));
        Assert.Equal(("1/5 Colorless Artifact Creature Juggernaut", "Trample"), (Looks(game, it), Kw(game, it)));
        var all = Lay(game, "Mine 6/6, Other 2/2, their Foe 2/2, their Wall 0/1");
        Pay(game, it, "{3}", "gains banding");
        Assert.True(Has(game, it, "Banding"));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, [it, all[0], all[1]]);
        Pay(game, it, "{3}", "gain trample");
        Assert.Equal("True,True,False,False", string.Join(",", new[] { it, all[0], all[1], all[2] }.Select(x => Has(game, x, "Trample"))));
        Combat(game, Step.DeclareBlockers, [], (all[2], all[0]), (all[3], all[1]));
        Combat(game, Step.CombatDamage, [], (all[2], all[0]), (all[3], all[1]));
        Assert.Equal(20 - 7 + 2, Life(game, P1));
        Next(game, P1);
        Assert.Equal((false, false), (Has(game, all[0], "Trample"), Has(game, it, "Banding")));
    }

    [Fact]
    public void Urzas_Engine_without_a_band_gives_nobody_trample()
    {
        var game = Open();
        var it = Put(game, "Urza's Engine");
        var mine = Lay(game, "Mine 6/6")[0];
        Combat(game, Step.DeclareAttackers, [it, mine]);
        Pay(game, it, "{3}", "gain trample");
        Assert.False(Has(game, mine, "Trample"));
    }

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    [Fact]
    public void Pinnacle_Starcage_holds_what_is_cheap_until_it_leaves()
    {
        var game = Open();
        Cast(game, "Servo Exhibition", P0);
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Rock is Artifact, Dear 2/2 Bear {2}{G}, their Charm is Enchantment");
        var it = Buy(game, "Pinnacle Starcage", "{1}{W}{W}");
        Assert.Equal(("Exile,Exile,Exile,Battlefield,Battlefield", Zone.Battlefield, 0), (Zones(game, all), In(game, it), Tokens(game).Count));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Battlefield,Battlefield", P1, 0), (Zones(game, all), Whose(game, all[1]), Tokens(game).Count));
    }

    [Fact]
    public void Pinnacle_Starcage_turns_what_it_holds_into_Robots()
    {
        var game = Open();
        Cast(game, "Servo Exhibition", P0);
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Rock is Artifact");
        var it = Put(game, "Pinnacle Starcage");
        Settle(game);
        Pay(game, it, "{6}{W}{W}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard", Zone.Graveyard), (Zones(game, all), In(game, it)));
        Assert.Equal(new[] { all[1], all[2] }.ToHashSet(), game.P1().Graveyard.ToHashSet());
        Assert.Equal(Enumerable.Repeat("2/2 Colorless Artifact Creature Robot", 3), Made(game));
    }

    [Theory]
    [InlineData("Ox 5/5", "Shock", true, false)]
    [InlineData("Ox 5/5", "Shock", false, true)]
    [InlineData("Shock", "Ox 5/5", true, true)]
    public void Hauntwoods_Shrieker_turns_up_what_is_a_creature(string first, string second, bool yes, bool down)
    {
        var me = new Mind(first.Split(' ')[0], yes: yes);
        var game = Open(me);
        var it = Ready(game, Buy(game, "Hauntwoods Shrieker", "{1}{G}{G}"));
        var all = Lay(game, $"top {first}, top {second}");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("Battlefield,Graveyard", true, "2/2 Colorless Creature"), (Zones(game, all), game.State.Object(all[0]).FaceDown, Looks(game, all[0])));
        Lay(game, "Mine 2/2");
        me.Aim(first.Split(' ')[0]);
        Pay(game, it, "{1}{G}");
        Assert.Equal(down, game.State.Object(all[0]).FaceDown);
        Assert.Equal(down ? "2/2" : "5/5", PT(game, all[0]));
        Assert.DoesNotContain("Mine", me.Seen[^1]);
        Assert.Contains(all[0], game.Log.OfType<Revealed>().SelectMany(x => x.Objects));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Splintering_Wind_makes_a_Splinter_that_hurts_as_it_leaves(bool pays)
    {
        var me = new Mind("Foe", yes: pays);
        var game = Open(me);
        var it = Buy(game, "Splintering Wind", "{2}{G}{G}");
        var all = Lay(game, "their Foe 2/2, Mine 2/2, tapped Forest");
        Pay(game, it, "{2}{G}");
        var token = Tokens(game).Single().Id;
        Assert.Equal((1, "1/1 Green Creature Splinter", true), (Damage(game, all[0]), Looks(game, token), Has(game, token, "Flying")));
        Turn(game, P1);
        Assert.Equal(0, Counters(game, token, "age"));
        Turn(game, P0);
        Assert.Equal((pays ? 1 : 0, pays ? 20 : 19, 20), (Tokens(game).Count, Life(game), Life(game, P1)));
        Assert.Equal((pays, pays ? 0 : 1, 0), (Tapped(game, all[2]), Damage(game, all[1]), Damage(game, all[0])));
        if (!pays) return;
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((0, 19, 1), (Tokens(game).Count, Life(game), Damage(game, all[1])));
    }

    [Fact]
    public void Brigid_changes_her_mind_for_a_mana_and_back()
    {
        var game = Open();
        var it = Buy(game, "Brigid, Clachan's Heart // Brigid, Doun's Mind", "{2}{W}");
        Assert.Equal(("3/2 White Creature Kithkin Warrior", "1/1 White Green Creature Kithkin"), (Looks(game, it), Made(game).Single()));
        Lay(game, "Forest, Plains, Mine 2/2, their Foe 2/2");
        Turn(game, P1);
        Assert.Equal("3/2 White Creature Kithkin Warrior", Looks(game, it));
        Turn(game, P0);
        Assert.Equal("Brigid, Doun's Mind", game.State.Object(it).Card.Name);
        Assert.Equal(("3/2 Green Creature Kithkin Soldier", 1, true, false), (Looks(game, it), Tokens(game).Count, Tapped(game, Find(game, "Forest")), Tapped(game, Find(game, "Plains"))));
        Assert.True(Way(game, Lay(game, "hand Two 2/2 Bear {W}{W}")[0], "") is not null);
        Assert.True(Way(game, Lay(game, "hand Duo 2/2 Bear {G}{G}")[0], "") is not null);
        Assert.True(Way(game, Lay(game, "hand Tri 2/2 Bear {G}{G}{G}")[0], "") is null);
        Assert.True(Way(game, Lay(game, "hand Mix 2/2 Bear {G}{G}{W}")[0], "") is not null);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("3/2 White Creature Kithkin Warrior", 2), (Looks(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Eye of Ojer Taq", "creature", "Large 7/7 Ox {5}{G}{G}", "Divination")]
    [InlineData("Eye of Ojer Taq", "artifact", "Large is Artifact {7}", "Large 7/7 Ox {5}{G}{G}")]
    public void Eye_of_Ojer_Taq_is_crafted_with_two_of_a_type(string name, string type, string free, string dear)
    {
        var me = new Mind("Ornithopter|Ornithopter", says: type);
        var game = Open(me);
        var it = Buy(game, name + " // Apex Observatory", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Tapped(it));
        Lay(game, "grave Shock, Ornithopter");
        Assert.False(Offered(game, it, "{6}", "craft"));
        Lay(game, "grave Ornithopter");
        OnlyAsASorcery(game, it, "{6}", "craft");
        Pay(game, it, "{6}", "craft");
        Assert.Equal(("Apex Observatory", true, 2), (game.State.Object(it).Card.Name, Tapped(game, it), game.P0().Exile.Count));
        Assert.Equal(new[] { "Artifact", "Creature" }, me.Options[^1].Split(" / ").Order());
        Assert.False(Offered(game, it));
        Turn(game, P0);
        var (large, other) = (Lay(game, "hand " + free)[0], Lay(game, "hand " + dear)[0]);
        Pay(game, it, "{T}");
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([large], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Hand), (In(game, large), In(game, other)));
        var second = Lay(game, "hand " + free)[0];
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == second);
    }

    [Theory]
    [InlineData("Sunbird Standard", "Gold", "3/3", "{W}{U}{R}", "{W}{W}")]
    [InlineData("Sunbird Standard", "Gold|Ox", "4/4", "{W}{U}{R}{G}", "{G}{G}")]
    public void Sunbird_Standard_is_crafted_into_as_many_colors_as_its_materials(string name, string with, string size, string mana, string tooMuch)
    {
        var game = Open(new Mind(with));
        var it = Buy(game, name + " // Sunbird Effigy", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Assert.False(Offered(game, it, "{5}", "craft"));
        Lay(game, "grave Gold 1/1 Ox {W}{U}{R}, Ox 2/2, grave Shock");
        game.Emit(new Tapped(it));
        Pay(game, it, "{5}", "craft");
        Assert.Equal((size + " Colorless Artifact Creature Bird Construct", "Flying,Haste,Vigilance"), (Looks(game, it), Kw(game, it)));
        Assert.Equal(with.Split('|').Length, game.P0().Exile.Count);
        Assert.True(Way(game, Lay(game, "hand Much 1/1 Ox " + tooMuch)[0], "") is null);
        var ox = Lay(game, "hand Next 1/1 Ox " + mana)[0];
        Buy(game, ox, "", more: true);
        Assert.Equal((Zone.Battlefield, true), (In(game, ox), Tapped(game, it)));
    }

    [Fact]
    public void Cursecloth_Wrappings_embalms_a_creature_for_its_mana_cost()
    {
        var me = new Mind("Dead");
        var game = Open(me);
        var it = Buy(game, "Cursecloth Wrappings", "{2}{B}{B}");
        var all = Lay(game, "grave Dead 4/3 Ogre {2}{R}, Ghoul 2/2 Zombie, their Foe 2/2 Zombie, grave Shock, their grave Ox 2/2");
        Assert.Equal(("3/3", "2/2"), (PT(game, all[1]), PT(game, all[2])));
        Pay(game, it, "{T}");
        Assert.Equal("Dead", me.Seen[0]);
        OnlyAsASorcery(game, all[0], "{2}{R}");
        Pay(game, all[0], "{2}{R}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("5/4 White Creature Ogre Zombie", 0, Zone.Exile), (Looks(game, token), game.State.Object(token).ManaValue, In(game, all[0])));
    }

    [Fact]
    public void Cursecloth_Wrappings_embalm_is_for_this_turn()
    {
        var game = Open();
        var it = Put(game, "Cursecloth Wrappings");
        var dead = Lay(game, "grave Dead 4/3 Ogre {2}{R}")[0];
        Pay(game, it, "{T}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Offered(game, dead, "{2}{R}"));
    }

    [Fact]
    public void Balduvian_Shaman_changes_a_color_word_and_adds_an_upkeep()
    {
        var me = new Mind("Crusade", says: "black", yes: false);
        var game = Open(me);
        var it = Ready(game, Buy(game, "Balduvian Shaman", "{U}"));
        Assert.Equal("1/1", PT(game, it));
        Assert.False(Offered(game, it));
        var all = Lay(game, "Crusade, Snow 1/1 Bear {W}, Coal 1/1 Bear {B}, their Crusade, Bad Moon");
        Assert.Equal(("3/3", "2/2"), (PT(game, all[1]), PT(game, all[2])));
        Pay(game, it, "{T}");
        Assert.Equal("Crusade", me.Seen[0]);
        Assert.Equal(("2/2", "3/3"), (PT(game, all[1]), PT(game, all[2])));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Assert.Equal(Zone.Battlefield, In(game, all[0]));
        Turn(game, P0);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, all[0]), In(game, all[3])));
    }

    [Fact]
    public void Balduvian_Shamans_upkeep_grows_by_one_each_turn()
    {
        var game = Open(new Mind("Crusade", says: "blue"));
        var it = Put(game, "Balduvian Shaman");
        var all = Lay(game, "Crusade, Mountain, Mountain");
        Pay(game, it, "{T}");
        Turn(game, P0);
        Assert.Equal((1, 1), (Counters(game, all[0], "age"), all.Count(x => Tapped(game, x))));
        Turn(game, P0);
        Assert.Equal((2, 2), (Counters(game, all[0], "age"), all.Count(x => Tapped(game, x))));
        Turn(game, P0);
        Assert.Equal(Zone.Graveyard, In(game, all[0]));
    }

    [Fact]
    public void The_Beamtown_Bullies_lend_a_creature_in_their_turn()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Buy(game, "The Beamtown Bullies", "{1}{B}{R}{G}");
        Assert.Equal(("4/4", true, true), (PT(game, it), Has(game, it, "Vigilance"), Has(game, it, "Haste")));
        var dead = Lay(game, "grave Dead 3/3, grave Jaxis; the Troublemaker, grave Shock, their grave Ox 2/2")[0];
        Assert.False(Offered(game, it));
        Turn(game, P1);
        me.Aim("Dead");
        Pay(game, it, "{T}");
        Assert.Equal("Dead", me.Seen[0]);
        Assert.Equal((Zone.Battlefield, P1, P0, true), (In(game, dead), Whose(game, dead), game.State.Object(dead).Owner, Has(game, dead, "Haste")));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.True(game.State.Object(dead).Attacking);
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, []);
        Assert.Equal(17, Life(game));
        Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, dead));
    }

    [Fact]
    public void Musician_makes_a_creature_pay_for_the_music()
    {
        var me = new Mind("Foe");
        var them = new Mind();
        var game = Open(me, them);
        var it = Ready(game, Buy(game, "Musician", "{2}{U}"));
        Assert.Equal("1/3", PT(game, it));
        var foe = Lay(game, "their Foe 2/2, their Plains, their Plains")[0];
        Pay(game, it, "{T}");
        Dies(game, it);
        Assert.Equal(1, Counters(game, foe, "music"));
        Turn(game, P1);
        Assert.Equal((Zone.Battlefield, 1), (In(game, foe), game.State.Battlefield.Count(x => x.Tapped)));
        var second = Put(game, "Musician");
        me.Aim("Foe");
        Pay(game, second, "{T}");
        Assert.Equal(2, Counters(game, foe, "music"));
        them.Asked.Clear();
        Turn(game, P1);
        Assert.Equal((Zone.Battlefield, 2, 1), (In(game, foe), game.State.Battlefield.Count(x => x.Tapped && x.Card.Name == "Plains"), them.Asked.Count));
        me.Aim("Foe");
        game.Emit(new Untapped(second));
        Pay(game, second, "{T}");
        Turn(game, P1);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Musician_has_an_upkeep_of_its_own()
    {
        var game = Open();
        var it = Put(game, "Musician");
        Lay(game, "Forest");
        Turn(game, P0);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Counters(game, it, "age")));
        Turn(game, P0);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Giant Oyster", "dies")]
    [InlineData("Giant Oyster", "untaps")]
    public void Giant_Oyster_holds_and_shrinks_a_tapped_creature(string name, string how)
    {
        var me = new Mind("Foe", no: "untap");
        var game = Open(me);
        var it = Ready(game, Buy(game, name, "{2}{U}{U}"));
        var all = Lay(game, "their tapped Foe 5/5, their Up 2/2");
        Pay(game, it, "{T}");
        Assert.Equal("Foe", me.Seen[0]);
        Turn(game, P1);
        Assert.Equal((true, 0), (Tapped(game, all[0]), Counters(game, all[0], "-1/-1")));
        Turn(game, P0);
        Assert.Equal((true, true, "4/4"), (Tapped(game, it), Tapped(game, all[0]), PT(game, all[0])));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("3/3", PT(game, all[0]));
        if (how == "dies") Dies(game, it);
        else { game.Emit(new Untapped(it)); Settle(game); }
        Assert.Equal("5/5", PT(game, all[0]));
        Turn(game, P1);
        Assert.False(Tapped(game, all[0]));
        Turn(game, P0);
        Assert.Equal("5/5", PT(game, all[0]));
    }

    [Theory]
    [InlineData("General Jarkeld", "Large 5/5", true)]
    [InlineData("General Jarkeld", "Wind Drake", false)]
    public void General_Jarkeld_exchanges_the_blockers_of_two_attackers(string name, string first, bool switched)
    {
        var game = Open(new Mind(first.Split(" 5")[0] + "|Small"));
        var it = Ready(game, Buy(game, name, "{3}{W}"));
        Assert.Equal("1/2", PT(game, it));
        var all = Lay(game, $"{first}, Small 1/1, their Chump 0/1 Bird, their Wall 0/4");
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(all[2], 0, 0, ["Flying"], game.State.Turn)));
        Combat(game, Step.DeclareAttackers, [all[0], all[1]]);
        Assert.False(Offered(game, it));
        Combat(game, Step.DeclareBlockers, [], (all[2], all[0]), (all[3], all[1]));
        Pay(game, it, "{T}");
        Assert.Equal((switched ? all[1] : all[0], switched ? all[0] : all[1]), (game.State.Object(all[2]).Blocking.Value, game.State.Object(all[3]).Blocking.Value));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal((switched ? "Graveyard,Graveyard" : "Graveyard,Battlefield", 20), (Zones(game, all[2], all[3]), Life(game, P1)));
    }

    [Theory]
    [InlineData("Ayesha Tanaka", "", true)]
    [InlineData("Ayesha Tanaka", "their Plains", false)]
    [InlineData("Ayesha Tanaka", "their Forest", true)]
    public void Ayesha_Tanaka_counters_an_artifacts_ability_unless_a_white_mana_is_paid(string name, string land, bool countered)
    {
        var (me, them) = (new Mind(), new Mind("Mine"));
        var game = Open(me, them);
        var it = Ready(game, Buy(game, name, "{W}{W}{U}{U}"));
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Banding")));
        var all = Lay(game, "Mine 2/2, their Icy Manipulator" + (land == "" ? "" : ", " + land));
        Next(game, P1);
        Assert.False(Offered(game, it));
        Assert.True(Offered(game, all[1], "{1}", by: P1));
        game.Take(Abilities(game, all[1], P1).Single(), P1);
        Pay(game, it, "{T}");
        Assert.Equal(!countered, Tapped(game, all[0]));
        Assert.Equal(land == "their Plains", land != "" && Tapped(game, all[2]));
    }

    [Fact]
    public void Ayesha_Tanaka_cannot_aim_at_a_creatures_ability()
    {
        var game = Open();
        var it = Put(game, "Ayesha Tanaka");
        var all = Lay(game, "their Prodigal Sorcerer");
        Next(game, P1);
        Pay(game, all[0], "{T}", by: P1, settle: false);
        Assert.Single(game.State.Stack);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Grim_Repriser_comes_back_when_an_opponent_was_burnt()
    {
        var game = Open(new Mind("P1"));
        var it = Buy(game, "Grim Repriser", "{B}{R}");
        var source = Lay(game, "Mine 2/2")[0];
        Dies(game, it);
        Assert.False(Offered(game, it, "{B}{R}"));
        Hit(game, source, P1, 2, combat: true);
        Hit(game, source, P0, 2, combat: false);
        Assert.False(Offered(game, it, "{B}{R}"));
        Hit(game, source, P1, 2, combat: false);
        Pay(game, it, "{B}{R}");
        Assert.Equal((Zone.Battlefield, 1, "2/2"), (In(game, it), Counters(game, it, "finality"), PT(game, it)));
        Cast(game, "Lava Spike");
        Assert.Equal("3/3", PT(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
        var next = Lay(game, "grave Grim Repriser")[0];
        Assert.True(Offered(game, next, "{B}{R}"));
        Next(game, P1);
        Assert.False(Offered(game, next, "{B}{R}"));
    }

    [Fact]
    public void Abhorrent_Oculus_is_paid_for_with_six_cards_and_manifests_in_their_upkeep()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Put(game, "Abhorrent Oculus", P0, Zone.Hand);
        Lay(game, "grave Opt, grave Opt, grave Opt, grave Opt, grave Opt, their grave Opt");
        Assert.True(Way(game, it, "{2}{U}") is null);
        Lay(game, "grave Shock, grave Shock");
        me.Aim("Opt|Opt|Opt|Opt|Opt|Shock");
        Buy(game, it, "{2}{U}");
        Assert.Equal((6, "Shock", "5/5", true), (game.P0().Exile.Count, Names(game, game.P0().Graveyard), PT(game, it), Has(game, it, "Flying")));
        var all = Lay(game, "top Ox 5/5, top Divination");
        Turn(game, P0);
        Assert.Equal((0, Zone.Hand), (game.State.Battlefield.Count(x => x.FaceDown), In(game, all[1])));
        all = Lay(game, "top Cow 5/5, top Mind Rot");
        me.Aim("Cow");
        Turn(game, P1);
        Assert.Equal(("Battlefield,Graveyard", true, "2/2", P0), (Zones(game, all), game.State.Object(all[0]).FaceDown, PT(game, all[0]), Whose(game, all[0])));
    }

    [Fact]
    public void Charred_Foyer_lets_you_play_the_top_card_each_turn()
    {
        var game = Open(new Mind("P1"));
        var it = Buy(game, "Charred Foyer // Warped Space", "{3}{R}");
        var all = Lay(game, "top Lava Spike");
        Turn(game, P0);
        Assert.Equal(Zone.Exile, In(game, all[0]));
        Assert.True(Way(game, all[0], "") is null);
        Buy(game, all[0], "{R}");
        Assert.Equal(17, Life(game, P1));
        all = Lay(game, "top Lava Spike");
        Turn(game, P0);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((Zone.Exile, false), (In(game, all[0]), CanCast(game, all[0])));
    }

    [Fact]
    public void Warped_Space_makes_one_spell_from_exile_free_each_turn()
    {
        var game = Open(new Mind("P1;P1;P1;P1"));
        var it = Buy(game, "Charred Foyer // Warped Space", "{3}{R}");
        Pool(game, "{4}{R}");
        game.Emit(new PriorityGiven(P0));
        Assert.Empty(game.LegalActions(P0).OfType<UnlockDoor>());
        Pool(game, "{4}{R}{R}");
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(), P0);
        Settle(game);
        Put(game, "Charred Foyer // Warped Space");
        var all = Lay(game, "top Lava Spike, top Lava Spike");
        Turn(game, P0);
        var exiled = all.Where(x => In(game, x) == Zone.Exile).ToList();
        Assert.True(exiled.Count >= 1);
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == exiled[0]), P0);
        Settle(game);
        Assert.Equal(17, Life(game, P1));
        Assert.True(Way(game, Lay(game, "hand Lava Spike")[0], "") is null);
    }

    [Fact]
    public void Warped_Space_cast_alone_is_free_once_a_turn()
    {
        var game = Open(new Mind("P1;P1;P1"));
        var card = Put(game, "Charred Foyer // Warped Space", P0, Zone.Hand);
        Buy(game, card, "{4}{R}{R}", "back");
        var library = Library(game);
        Turn(game, P0);
        Assert.Equal(library - 1, Library(game));
        foreach (var _ in new[] { 1, 2 })
            Cast(game, "Act on Impulse");
        var spikes = Lay(game, "top Lava Spike, top Lava Spike, top Lava Spike");
        Cast(game, "Act on Impulse");
        Assert.Equal("Exile,Exile,Exile", Zones(game, spikes));
        CastSpell Free(ObjectId id)
        {
            Pool(game, "");
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == id);
        }
        game.Take(Free(spikes[0]), P0);
        Settle(game);
        Assert.Equal((17, true), (Life(game, P1), Free(spikes[1]) is null));
        Buy(game, spikes[1], "{R}");
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Blink_sends_a_creature_home_and_an_Angel_comes()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var all = Lay(game, "their Foe 2/2, Mine 2/2");
        var it = Buy(game, "Blink", "{2}{U}{B}");
        Assert.Equal((Zone.Library, 1, "Foe|Mine"), (In(game, all[0]), game.Log.OfType<LibraryShuffled>().Count(x => x.Player == P1), me.Seen[0]));
        Assert.Equal((0, "Colorless Artifact Clue"), (Tokens(game).Count, Made(game, P1).Single()));
        Lore(game, it);
        var angel = Tokens(game).Single().Id;
        Assert.Equal(("2/2 Black Artifact Creature Alien Angel", "FirstStrike,Vigilance"), (Looks(game, angel), Kw(game, angel)));
        Cast(game, Bear);
        Assert.True(Now(game, angel).IsCreature);
        Next(game, P1);
        Cast(game, "Divination", P1);
        Assert.True(Now(game, angel).IsCreature);
        Cast(game, Creature("Other"), P1);
        Assert.Equal("Black Artifact", Looks(game, angel));
        Next(game, P0);
        Assert.Equal("2/2 Black Artifact Creature Alien Angel", Looks(game, angel));
        me.Aim("Mine");
        Lore(game, it);
        Assert.Equal((Zone.Library, 2, Zone.Battlefield), (In(game, all[1]), Tokens(game).Count, In(game, it)));
        Lore(game, it);
        Assert.Equal((3, Zone.Graveyard), (Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Huatli_becomes_a_Saga_of_Dinosaurs()
    {
        var me = new Mind("Forest");
        var game = Open(me);
        var it = Buy(game, "Huatli, Poet of Unity // Roar of the Fifth People", "{2}{G}");
        Assert.Equal((1, "Forest"), (Hand(game), HandOf(game)));
        Assert.Equal("2/3 Green Creature Bard Human Warrior", Looks(game, it));
        foreach (var mana in new[] { "{3}{R}{W}", "{3}{R}{R}", "{3}{W}{W}" })
            OnlyAsASorcery(game, it, mana);
        Assert.False(Offered(game, it, "{4}{W}"));
        Assert.True(Offered(game, it, "{3}{R}{W}"));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("Roar of the Fifth People", 1), (game.State.Object(it).Card.Name, Counters(game, it, "lore")));
        Assert.Equal(Enumerable.Repeat("3/3 Green Creature Dinosaur", 2), Made(game));
        var dino = Tokens(game)[0].Id;
        Assert.Equal("", TapsFor(game, dino));
        var all = Lay(game, "Mine 2/2, their Foe 2/2");
        Lore(game, it);
        Assert.Equal(("GRW", "GRW", ""), (TapsFor(game, dino), TapsFor(game, all[0]), TapsFor(game, all[1])));
        Lay(game, "top Colossal Dreadmaw");
        me.Aim("Colossal Dreadmaw");
        Lore(game, it);
        Assert.Contains("Colossal Dreadmaw", HandOf(game));
        Lore(game, it);
        Assert.Equal((Zone.Graveyard, "DoubleStrike,Trample", ""), (In(game, it), Kw(game, dino), Kw(game, all[0])));
        Assert.Equal("", TapsFor(game, dino));
        Next(game, P1);
        Assert.Equal("", Kw(game, dino));
    }

    [Theory]
    [InlineData("The War in Heaven", "Four|Quad|Nil", "Battlefield,Battlefield,Battlefield,Graveyard")]
    [InlineData("The War in Heaven", "Five", "Graveyard,Graveyard,Graveyard,Battlefield")]
    public void The_War_in_Heaven_returns_creatures_of_eight_in_all(string name, string aims, string zones)
    {
        var me = new Mind();
        var game = Open(me);
        var it = Buy(game, name, "{3}{B}{B}{B}");
        Assert.Equal((3, 17), (Hand(game), Life(game)));
        Lore(game, it);
        Assert.Equal(3, game.P0().Graveyard.Count);
        var all = Lay(game, "grave Four 4/4 Ogre {3}{R}, grave Quad 4/4 Ogre {3}{R}, grave Nil 1/1 Ogre {0}, grave Five 5/5 Ogre {4}{R}, their grave Ox 2/2, grave Opt");
        me.Aim(aims);
        Lore(game, it);
        Assert.Equal((zones, "Five|Four|Nil|Quad", Zone.Graveyard), (Zones(game, all[..4]), me.Seen[0], In(game, it)));
        var back = all.First(x => In(game, x) == Zone.Battlefield);
        Assert.Equal((1, true, true), (Counters(game, back, "necrodermis"), Now(game, back).Types.Contains("Artifact"), Now(game, back).IsCreature));
        Turn(game, P1);
        Assert.Contains("Artifact", Now(game, back).Types);
    }

    [Fact]
    public void The_War_in_Heaven_does_not_return_more_than_eight()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Put(game, "The War in Heaven");
        var all = Lay(game, "grave Four 4/4 Ogre {3}{R}, grave Five 5/5 Ogre {4}{R}");
        me.Aim("Five|Four");
        Count(game, it, "lore", 3 - Counters(game, it, "lore"));
        Assert.Equal(1, all.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Fact]
    public void Battle_for_Bretagard_copies_a_token_of_each_name()
    {
        var game = Open();
        var it = Buy(game, "Battle for Bretagard", "{1}{G}{W}");
        Assert.Equal("1/1 White Creature Human Warrior", Made(game).Single());
        Lore(game, it);
        Assert.Equal(new[] { "1/1 Green Creature Elf Warrior", "1/1 White Creature Human Warrior" }, Made(game));
        Cast(game, "Strike It Rich");
        Lay(game, "Mine 2/2");
        Cast(game, "Servo Exhibition");
        Lore(game, it);
        Assert.Equal(new[] { "1/1 Colorless Artifact Creature Servo", "1/1 Colorless Artifact Creature Servo", "1/1 Colorless Artifact Creature Servo", "1/1 Green Creature Elf Warrior", "1/1 Green Creature Elf Warrior",
            "1/1 White Creature Human Warrior", "1/1 White Creature Human Warrior", "Colorless Artifact Treasure", "Colorless Artifact Treasure" }, Made(game));
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), On(game, "Mine")));
    }

    [Theory]
    [InlineData("Vault 11: Voter's Dilemma", "Foe", "Foe", "Graveyard,Battlefield", 0)]
    [InlineData("Vault 11: Voter's Dilemma", "Foe", "Mine", "Graveyard,Graveyard", 0)]
    [InlineData("Vault 11: Voter's Dilemma", "Foe", "-", "Graveyard,Battlefield", 0)]
    [InlineData("Vault 11: Voter's Dilemma", "-", "-", "Battlefield,Battlefield", 1)]
    public void Vault_11_destroys_what_gets_the_most_votes(string name, string mine, string theirs, string zones, int drawn)
    {
        var (me, them) = (new Mind(mine + ";-"), new Mind(theirs + ";-"));
        var game = Open(me, them);
        var all = Lay(game, "their Foe 2/2, Mine 2/2, Rock is Artifact");
        var it = Buy(game, name, "{2}{W}{B}");
        Assert.Equal("1/1 White Creature Human Soldier", Made(game).Single());
        Lore(game, it);
        Assert.Equal((zones, drawn, drawn, 1), (Zones(game, all[0], all[1]), Hand(game), Hand(game, P1), Tokens(game).Count));
        Assert.DoesNotContain("Rock", me.Seen[0]);
        Lore(game, it);
        Assert.Equal((zones, drawn + 1, drawn + 1, Zone.Graveyard), (Zones(game, all[0], all[1]), Hand(game), Hand(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("The Misty Mountains Cold", 2)]
    [InlineData("The Misty Mountains Cold", 0)]
    public void The_Misty_Mountains_Cold_wake_the_Dragon_with_four_Treasures(string name, int before)
    {
        var game = Open();
        for (var i = 0; i < before; i++)
            Cast(game, "Strike It Rich");
        var it = Buy(game, name, "{2}{R}", more: true);
        Assert.Equal((before + 1, Zone.Battlefield), (On(game, "Treasure"), In(game, it)));
        for (var i = before + 2; i <= 4; i++)
        {
            Assert.Equal(Zone.Battlefield, In(game, it));
            Lore(game, it);
        }
        Assert.Equal((4, Zone.Graveyard), (On(game, "Treasure"), In(game, it)));
        var dragon = Tokens(game).Single(x => x.Card.Name != "Treasure").Id;
        Assert.Equal(("6/6 Red Creature Dragon", true), (Looks(game, dragon), Has(game, dragon, "Flying")));
    }

    [Theory]
    [InlineData("Braids's Frightful Return", true)]
    [InlineData("Braids's Frightful Return", false)]
    public void Braids_returns_by_three_chapters(string name, bool yes)
    {
        var me = new Mind(number: 1, yes: yes);
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, their hand Shock, grave Dead 2/2, grave Opt");
        var it = Buy(game, name, "{2}{B}");
        Assert.Equal((yes ? "Graveyard,Graveyard" : "Battlefield,Hand", 1), (Zones(game, all[0], all[1]), Counters(game, it, "lore")));
        me.Aim("Dead");
        Lore(game, it);
        Assert.Equal(("Dead", yes ? "Dead|Mine" : "Dead"), (HandOf(game), me.Seen[^1]));
    }

    [Theory]
    [InlineData("Braids's Frightful Return", true, "their Rock is Artifact, their Forest", "Graveyard", 20, 0)]
    [InlineData("Braids's Frightful Return", false, "their Rock is Artifact, their Forest", "Battlefield", 18, 1)]
    [InlineData("Braids's Frightful Return", true, "their Forest", "Battlefield", 18, 1)]
    public void Braids_read_ahead_asks_the_opponent_for_a_permanent(string name, bool yes, string board, string zone, int life, int drawn)
    {
        var (me, them) = (new Mind(number: 3), new Mind(yes: yes));
        var game = Open(me, them);
        var all = Lay(game, board + ", Mine 2/2, their hand Shock");
        var it = Buy(game, name, "{2}{B}");
        Assert.Equal((zone, life, drawn, 1, 1), (Zones(game, all[0]), Life(game, P1), Hand(game), Hand(game, P1), On(game, "Mine")));
        Assert.Equal((20, Zone.Graveyard), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("Trial of a Time Lord", "guilty", "guilty", true)]
    [InlineData("Trial of a Time Lord", "guilty", "innocent", false)]
    [InlineData("Trial of a Time Lord", "innocent", "innocent", false)]
    public void Trial_of_a_Time_Lord_ends_with_a_verdict(string name, string mine, string theirs, bool gone)
    {
        var (me, them) = (new Mind("One;Two;Three", says: mine), new Mind(says: theirs));
        var game = Open(me, them);
        Next(game, P1);
        Cast(game, "Servo Exhibition", P1);
        Next(game, P0);
        var all = Lay(game, "their One 1/1, their Two 2/2, their Three 3/3, Mine 2/2");
        var it = Buy(game, name, "{1}{W}{W}");
        Assert.Equal(("Exile,Battlefield,Battlefield", "One|Three|Two"), (Zones(game, all[..3]), me.Seen[0]));
        Lore(game, it);
        Lore(game, it);
        Assert.Equal("Exile,Exile,Exile", Zones(game, all[..3]));
        Lore(game, it);
        Assert.Equal((gone ? "Library,Library,Library" : "Battlefield,Battlefield,Battlefield", Zone.Graveyard), (Zones(game, all[..3]), In(game, it)));
        if (gone) Assert.Equal(all[..3].ToHashSet(), game.P1().Library.TakeLast(3).ToHashSet());
        else Assert.All(all[..3], x => Assert.Equal(P1, Whose(game, x)));
    }

    [Fact]
    public void Trial_of_a_Time_Lord_gives_them_back_when_it_leaves()
    {
        var game = Open(new Mind("One"));
        var one = Lay(game, "their One 1/1")[0];
        var it = Buy(game, "Trial of a Time Lord", "{1}{W}{W}");
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, one), Whose(game, one)));
    }

    [Fact]
    public void The_Tale_of_Tamiyo_mills_on_while_the_cards_share_a_type()
    {
        var game = Open();
        Lay(game, "top Taiga, top Shock, top Ox 2/2, top Forest, top Bot is Artifact-Creature, top Rock is Artifact, top Island, top Opt, top Shock");
        Buy(game, "The Tale of Tamiyo", "{2}{U}");
        Assert.Equal((6, "Forest|Island"), (game.P0().Graveyard.Count, HandOf(game)));
    }

    [Fact]
    public void The_Tale_of_Tamiyo_ends_with_copies_of_your_spells()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Put(game, "The Tale of Tamiyo");
        var all = Lay(game, "grave Lava Spike, grave Shock, grave Divination, grave Ox 2/2, grave Tamiyo; Field Researcher, their grave Opt");
        game.Emit(new CountersChanged(it, "lore", 3 - Counters(game, it, "lore")));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0) { typeof(Game).GetMethod("ResolveTop", Hidden).Invoke(game, null); }
        var inGrave = all.Where(x => In(game, x) == Zone.Graveyard).ToList();
        foreach (var aim in new[] { "Lava Spike|Shock", "Lava Spike|Shock", "P1", "P1" }) me.Aim(aim);
        Pool(game, "{R}{R}");
        game.Emit(new CountersChanged(it, "lore", 1));
        Settle(game);
        Assert.Equal(("Exile,Exile,Graveyard,Graveyard,Graveyard,Graveyard", 15), (Zones(game, all), Life(game, P1)));
        Assert.Contains("Divination|Lava Spike|Shock|Tamiyo, Field Researcher", string.Join(";", me.Seen));
        Assert.Equal((0, Zone.Graveyard, 2), (game.P0().Pool.Total, In(game, it), game.P0().Exile.Count));
    }

    [Fact]
    public void The_Cloning_of_Shredder_makes_Mutants_of_a_dead_legend()
    {
        var me = new Mind("Jaxis, the Troublemaker");
        var game = Open(me);
        var dead = Lay(game, "grave Jaxis; the Troublemaker, grave Opt, their grave Ox 2/2, exiled Cow 2/2")[0];
        var it = Buy(game, "The Cloning of Shredder", "{4}{B}{B}");
        Assert.Equal((Zone.Exile, "Jaxis, the Troublemaker"), (In(game, dead), me.Seen[0]));
        Assert.Equal("2/3 Red Creature Human Mutant Warrior", Made(game).Single());
        Lore(game, it);
        Lore(game, it);
        Assert.Equal(Enumerable.Repeat("2/3 Red Creature Human Mutant Warrior", 3), Made(game));
        Assert.All(Tokens(game), x => Assert.DoesNotContain("Legendary", Now(game, x.Id).Supertypes));
        Assert.Equal((Zone.Graveyard, Zone.Exile), (In(game, it), In(game, dead)));
    }

    [Fact]
    public void The_Phasing_of_Zhalfir_keeps_two_away_while_you_have_it()
    {
        var me = new Mind("Foe;Rock", number: 1);
        var game = Open(me);
        var all = Lay(game, "their Foe 2/2, their Rock is Artifact, Mine 2/2, their Forest");
        var it = Buy(game, "The Phasing of Zhalfir", "{2}{U}{U}");
        Assert.Equal(("Foe|Mine|Rock", true), (me.Seen[0], game.State.Object(all[0]).PhasedOut));
        Lore(game, it);
        Assert.True(game.State.Object(all[1]).PhasedOut);
        Turn(game, P1);
        Assert.Equal((true, true), (game.State.Object(all[0]).PhasedOut, game.State.Object(all[1]).PhasedOut));
        Dies(game, it);
        Assert.True(game.State.Object(all[0]).PhasedOut);
        Turn(game, P0);
        Assert.True(game.State.Object(all[0]).PhasedOut);
        Turn(game, P1);
        Assert.Equal((false, false), (game.State.Object(all[0]).PhasedOut, game.State.Object(all[1]).PhasedOut));
    }

    [Fact]
    public void The_Phasing_of_Zhalfir_ends_with_Phyrexians_for_the_dead()
    {
        var game = Open(new Mind(number: 3));
        var all = Lay(game, "their Foe 2/2, their Other 2/2, Mine 2/2, Darksteel Myr, Rock is Artifact");
        var it = Buy(game, "The Phasing of Zhalfir", "{2}{U}{U}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zone.Graveyard), (Zones(game, all), In(game, it)));
        Assert.Equal(("2/2 Black Creature Phyrexian", 2), (Made(game).Single(), Made(game, P1).Count(x => x == "2/2 Black Creature Phyrexian")));
    }

    [Fact]
    public void The_Curse_of_Fenric_makes_Mutants_and_a_Fenric_who_fight()
    {
        var me = new Mind();
        var game = Open(me);
        var all = Lay(game, "their Foe 2/2, Mine 2/2, their Serra Angel, Stays 1/1");
        foreach (var aim in new[] { "Mine", "Foe" }) me.Aim(aim);
        var it = Buy(game, "The Curse of Fenric", "{2}{G}{W}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, all));
        Assert.Equal(("3/3 Green Creature Mutant", "3/3 Green Creature Mutant"), (Made(game).Single(), Made(game, P1).Single()));
        var mutant = Tokens(game).Single().Id;
        Assert.True(Has(game, mutant, "Deathtouch"));
        me.Aim("Serra Angel");
        Lore(game, it);
        Assert.Equal(("6/6 White Creature Horror", "", "Legendary", "Serra Angel|Stays"), (Looks(game, all[2]), Kw(game, all[2]), string.Join(",", Now(game, all[2]).Supertypes), me.Seen[^1]));
        me.Aim("Mutant");
        me.Aim("Fenric");
        Lore(game, it);
        Assert.Equal((Zone.Graveyard, 0, 1), (In(game, all[2]), Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void The_Curse_of_Fenric_may_destroy_only_one()
    {
        var me = new Mind();
        var game = Open(me);
        var all = Lay(game, "their Foe 2/2, Mine 2/2");
        me.Aim("-");
        me.Aim("Foe");
        Buy(game, "The Curse of Fenric", "{2}{G}{W}");
        Assert.Equal(("Graveyard,Battlefield", 0, 1), (Zones(game, all), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Vorinclex_finds_Forests_and_evolves_and_comes_back()
    {
        var me = new Mind("Forest|Forest");
        var game = Open(me);
        var it = Buy(game, "Vorinclex // The Grand Evolution", "{3}{G}{G}");
        Assert.Equal(("6/6 Green Creature Phyrexian Praetor", "Reach,Trample", "Forest|Forest"), (Looks(game, it), Kw(game, it), HandOf(game)));
        var all = Lay(game, "top Ox 3/3, top Cow 4/4, top Pig 1/1, top Shock");
        var old = Lay(game, "grave Old 1/1")[0];
        OnlyAsASorcery(game, it, "{6}{G}{G}");
        me.Aim("Ox|Cow");
        Pay(game, it, "{6}{G}{G}");
        Assert.Equal(("The Grand Evolution", "Battlefield,Battlefield,Graveyard,Graveyard", "Cow|Ox|Pig", 9), (game.State.Object(it).Card.Name, Zones(game, all), me.Seen[^1], game.P0().Graveyard.Count));
        me.Aim("Ox|Cow");
        Lore(game, it);
        Assert.Equal((7, true), (Counters(game, all[0]) + Counters(game, all[1]), Counters(game, all[0]) > 0 && Counters(game, all[1]) > 0));
        var foe = Lay(game, "their Foe 2/2")[0];
        Lore(game, it);
        Assert.Equal(("Vorinclex", Zone.Battlefield, 0), (game.State.Object(it).Card.Name.Split(" // ")[0], In(game, it), Counters(game, it, "lore")));
        me.Aim("Foe");
        Pay(game, all[0], "{1}");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Assert.False(Offered(game, it, "{1}"));
        Lay(game, "their Foe 2/2");
        Next(game, P1);
        Assert.False(Offered(game, all[0], "{1}"));
    }

    [Theory]
    [InlineData("The War Games", true)]
    [InlineData("The War Games", false)]
    public void The_War_Games_end_when_a_creature_is_given_up(string name, bool yes)
    {
        var me = new Mind("Mine", yes: yes);
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, their Foe 2/2 Warrior");
        var it = Buy(game, name, "{2}{W}{W}");
        Assert.Equal(Enumerable.Repeat("1/1 White Creature Warrior", 3), Made(game));
        Assert.Equal(3, Made(game, P1).Count);
        Assert.All(Tokens(game).Concat(Tokens(game, P1)), x => Assert.True(x.Tapped));
        Lore(game, it);
        Assert.Equal((1, 0), (Counters(game, all[1]), Counters(game, all[0])));
        Assert.All(Tokens(game).Concat(Tokens(game, P1)), x => Assert.Equal("2/2", PT(game, x.Id)));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((3, false), (Tokens(game, P1).Count(x => x.Attacking), game.State.Object(all[1]).Attacking));
        game.Emit(new CombatEnded());
        Lore(game, it);
        Assert.Equal(2, Counters(game, all[1]));
        Lore(game, it);
        Assert.Equal((yes ? Zone.Exile : Zone.Battlefield, yes ? Zone.Exile : Zone.Battlefield, yes ? 0 : 6, Zone.Graveyard),
            (In(game, all[0]), In(game, all[1]), Tokens(game).Count + Tokens(game, P1).Count, In(game, it)));
        if (yes) return;
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal(0, Tokens(game, P1).Count(x => x.Attacking));
    }

    [Theory]
    [InlineData("Lae'zel's Acrobatics", 9, 0, 0, 1)]
    [InlineData("Lae'zel's Acrobatics", 1, 0, 0, 1)]
    [InlineData("Lae'zel's Acrobatics", 10, 1, 0, 2)]
    [InlineData("Lae'zel's Acrobatics", 20, 1, 0, 2)]
    public void Laezels_Acrobatics_flicker_once_or_twice(string name, int roll, int drawn, int there, int inAll)
    {
        var game = Open();
        Cast(game, "Servo Exhibition");
        var all = Lay(game, "Elvish Visionary, their Lent 3/3, their Foe 2/2, Rock is Artifact");
        foreach (var card in game.P0().Hand) game.MoveToZone(card, Zone.Exile);
        game.Emit(new ControlChanged(all[1], P0));
        Count(game, all[0], "+1/+1", 1);
        var spell = Put(game, name, P0, Zone.Hand);
        Roll(game, roll);
        Buy(game, spell, "{3}{W}", more: true);
        Assert.Equal(("Exile,Exile,Battlefield,Battlefield", drawn, 2 + there), (Zones(game, all), Hand(game), Tokens(game).Count));
        Go(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Battlefield", inAll, 0), (Zones(game, all), Hand(game), Counters(game, all[0])));
        Assert.Equal(P1, Whose(game, all[1]));
    }

    [Theory]
    [InlineData("Wizard's Spellbook", 9, "{2}{U}", "{1}{U}")]
    [InlineData("Wizard's Spellbook", 1, "{2}{U}", "{1}{U}")]
    [InlineData("Wizard's Spellbook", 10, "{1}", "")]
    [InlineData("Wizard's Spellbook", 19, "{1}", "")]
    public void Wizards_Spellbook_copies_a_spell_for_a_price_by_the_roll(string name, int roll, string enough, string less)
    {
        foreach (var mana in new[] { enough, less })
        {
            var me = new Mind("Divination");
            var game = Open(me);
            var it = Buy(game, name, "{5}{U}{U}");
            var all = Lay(game, "their grave Divination, grave Ox 2/2");
            OnlyAsASorcery(game, it, "");
            Roll(game, roll);
            Pool(game, mana);
            game.Take(Abilities(game, it).Single(), P0);
            Settle(game);
            Assert.Equal((Zone.Exile, "Divination", mana == enough ? 2 : 0), (In(game, all[0]), me.Seen[0], Hand(game)));
            Assert.Equal(mana == enough ? 0 : Symbols(less).Count == 0 ? 0 : 2, game.P0().Pool.Total);
            Assert.True(Tapped(game, it));
        }
    }

    [Fact]
    public void Wizards_Spellbook_copies_all_it_has_exiled_on_a_twenty()
    {
        var me = new Mind("Divination;Lava Spike;Divination|Lava Spike;P1");
        var game = Open(me);
        var it = Put(game, "Wizard's Spellbook");
        var all = Lay(game, "their grave Divination, grave Lava Spike, exiled Shock");
        Roll(game, 3);
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(0, Hand(game));
        game.Emit(new Untapped(it));
        Roll(game, 20);
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((2, 17, "Exile,Exile,Exile"), (Hand(game), Life(game, P1), Zones(game, all)));
    }

    [Fact]
    public void Ludevic_becomes_Olag_a_copy_of_a_dead_creature()
    {
        var me = new Mind(number: 2);
        var game = Open(me);
        var it = Buy(game, "Ludevic, Necrogenius // Olag, Ludevic's Hubris", "{U}{B}");
        Assert.Equal((1, "2/3 Blue Black Creature Human Wizard"), (game.P0().Graveyard.Count, Looks(game, it)));
        var all = Lay(game, "grave Serra Angel, grave Ox 2/2, grave Jaxis; the Troublemaker, grave Shock");
        Assert.False(Offered(game, it, "{U}{U}{B}{B}"));
        OnlyAsASorcery(game, it, "{2}{U}{U}{B}{B}");
        me.Aim("Serra Angel|Ox");
        me.Aim("Serra Angel");
        Pool(game, "{2}{U}{U}{B}{B}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("Exile,Exile,Graveyard,Graveyard", 0), (Zones(game, all), game.P0().Pool.Total));
        Assert.Equal(("6/6 White Blue Black Creature Angel Zombie", "Flying,Vigilance", 2), (Looks(game, it), Kw(game, it), Counters(game, it)));
        Assert.Equal(("Olag, Ludevic's Hubris", "Legendary"), (Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name, string.Join(",", Now(game, it).Supertypes)));
    }

    [Fact]
    public void Ludevic_mills_as_it_attacks()
    {
        var game = Open();
        var it = Put(game, "Ludevic, Necrogenius // Olag, Ludevic's Hubris");
        Settle(game);
        var before = game.P0().Graveyard.Count;
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((1, before + 1), (before, game.P0().Graveyard.Count));
    }

    [Fact]
    public void Curse_of_Leeches_drains_by_day_and_bites_by_night()
    {
        var me = new Mind("P1;P0");
        var game = Open(me);
        var it = Buy(game, "Curse of Leeches // Leeching Lurker", "{2}{B}");
        Assert.Equal((P1, "Day"), (game.State.Object(it).AttachedToPlayer.Value, game.State.DayNight));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        game.SetDayNight("Night");
        Settle(game);
        Assert.Equal(("4/4 Black Creature Horror Leech", true, null), (Looks(game, it), Has(game, it, "Lifelink"), game.State.Object(it).AttachedToPlayer));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        game.SetDayNight("Day");
        Settle(game);
        Assert.Equal(("Black Enchantment Aura Curse", P0, Zone.Battlefield), (Looks(game, it), game.State.Object(it).AttachedToPlayer.Value, In(game, it)));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Mind_Flayer_steals_from_the_bottom_and_awakes_with_three_of_theirs()
    {
        var game = Open();
        var it = Buy(game, "Mind Flayer, the Shadow", "{4}{B}{B}{B}");
        Assert.Equal("Black Enchantment", Looks(game, it));
        ObjectId Bottom(string what)
        {
            var card = Put(game, Card(what), P1, Zone.Library);
            game.Emit(new LibraryShuffled(P1, game.P1().Library.Remove(card).Add(card)));
            return card;
        }
        var ox = Bottom("Ox 2/2");
        Go(game, Step.End);
        Assert.Equal((Zone.Exile, true, true, false), (In(game, ox), game.State.Object(ox).FaceDown, game.State.Object(ox).IsKnownTo(P0), game.State.Object(ox).IsKnownTo(P1)));
        var shock = Bottom("Shock");
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal(Zone.Library, In(game, shock));
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, shock));
        Turn(game, P0);
        Assert.False(CanCast(game, shock));
        Assert.True(Way(game, ox, "{U}") is null);
        Buy(game, ox, "{U}{U}", more: true);
        Assert.Equal((Zone.Battlefield, P0, false), (In(game, ox), Whose(game, ox), game.State.Object(ox).FaceDown));
        foreach (var id in Lay(game, "their Rock is Artifact, their Foe 1/1"))
        {
            Assert.False(Now(game, it).IsCreature);
            game.Emit(new ControlChanged(id, P0));
        }
        Assert.Equal("9/9 Black Creature Enchantment Horror", Looks(game, it));
    }

    [Theory]
    [InlineData("Hulking Metamorph", "", "{9}", "Serra Angel", "7/7 White Artifact Creature Angel", "Flying,Vigilance")]
    [InlineData("Hulking Metamorph", "prototype", "{2}{U}{U}", "Serra Angel", "3/3 White Artifact Creature Angel", "Flying,Vigilance")]
    [InlineData("Hulking Metamorph", "", "{9}", "Rock", "7/7 Colorless Artifact Creature", "")]
    [InlineData("Hulking Metamorph", "", "{9}", "-", "7/7 Colorless Artifact Creature Shapeshifter", "Prototype")]
    [InlineData("Hulking Metamorph", "prototype", "{2}{U}{U}", "-", "3/3 Blue Artifact Creature Shapeshifter", "Prototype")]
    public void Hulking_Metamorph_keeps_its_size_as_a_copy(string name, string way, string mana, string of, string looks, string keywords)
    {
        var me = new Mind(of == "-" ? "" : of, yes: of != "-");
        var game = Open(me);
        Lay(game, "Serra Angel, Rock is Artifact, their Foe 2/2, Charm is Enchantment");
        var it = Buy(game, name, mana, way);
        Assert.Equal((looks, keywords), (Looks(game, it), Kw(game, it)));
        if (of != "-") Assert.Equal("Rock|Serra Angel", me.Seen[0]);
    }

    [Fact]
    public void Auton_Soldier_copies_a_legend_that_is_none()
    {
        var me = new Mind("Serra Angel");
        var game = Open(me);
        var legend = Put(game, Creature("Lady", 4, 5, "Angel") with { Supertypes = ["Legendary"] }, P1);
        Lay(game, "Mine 2/2, Rock is Artifact");
        var plain = Lay(game, "Serra Angel")[0];
        var it = Buy(game, "Auton Soldier", "{4}{U}{U}");
        Assert.Equal(("4/4 White Artifact Creature Angel", "Flying,Myriad,Vigilance"), (Looks(game, it), Kw(game, it)));
        Assert.Equal(("4/4 White Creature Angel", false), (Looks(game, plain), Has(game, plain, "Myriad")));
        Fight(game, [Ready(game, it)]);
        Assert.Equal((16, 0), (Life(game, P1), Tokens(game).Count));
        Begin(game, Step.Main2);
        me.Aim("Lady");
        var second = Buy(game, "Auton Soldier", "{4}{U}{U}");
        Assert.Equal(("4/5 Green Artifact Creature Angel", ""), (Looks(game, second), string.Join(",", Now(game, second).Supertypes)));
        Assert.Equal(Zone.Battlefield, In(game, legend));
    }

    [Fact]
    public void Auton_Soldier_may_copy_nothing_and_dies()
    {
        var game = Open(new Mind(yes: false));
        Lay(game, "Mine 2/2");
        Assert.Equal(Zone.Graveyard, In(game, Buy(game, "Auton Soldier", "{4}{U}{U}")));
    }

    [Theory]
    [InlineData("Case of the Filched Falcon", 1, false)]
    [InlineData("Case of the Filched Falcon", 2, true)]
    public void Case_of_the_Filched_Falcon_ends_with_a_Bird(string name, int others, bool solved)
    {
        var me = new Mind();
        var game = Open(me);
        var it = Buy(game, name, "{U}");
        Assert.Equal("Colorless Artifact Clue", Made(game).Single());
        var rocks = Lay(game, $"{others} Rock is Artifact, their Theirs is Artifact, their Foe is Artifact-Creature");
        Assert.False(Offered(game, it, "{2}{U}"));
        Turn(game, P1);
        Go(game, Step.End);
        Turn(game, P0);
        Assert.False(Offered(game, it, "{2}{U}"));
        Go(game, Step.End);
        Assert.Equal(solved, Offered(game, it, "{2}{U}"));
        if (!solved) return;
        me.Aim("Theirs");
        Pay(game, it, "{2}{U}");
        Assert.Equal((Zone.Graveyard, "4/4 Colorless Artifact Creature Bird", true, 4), (In(game, it), Looks(game, rocks[2]), Has(game, rocks[2], "Flying"), Counters(game, rocks[2])));
        Assert.DoesNotContain("Foe", me.Seen[^1]);
        Turn(game, P1);
        Assert.Equal("4/4 Colorless Artifact Creature Bird", Looks(game, rocks[2]));
    }

    [Fact]
    public void Strago_and_Relm_sketch_a_creature_for_the_turn()
    {
        var game = Open();
        var it = Buy(game, "Strago and Relm", "{2}{R}");
        Assert.Equal("1/3", PT(game, it));
        Assert.False(Offered(game, it, "{2}{R}"));
        Ready(game, it);
        var all = Lay(game, "their top Shock, their top Ox 5/5, their top Rock is Artifact, their top Forest, top Opt");
        OnlyAsASorcery(game, it, "{2}{R}");
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal(("Library,Battlefield,Exile,Exile,Library", P0, true), (Zones(game, all), Whose(game, all[1]), Has(game, all[1], "Haste")));
        Go(game, Step.End);
        Assert.Equal((Zone.Graveyard, all[1]), (In(game, all[1]), game.P1().Graveyard.Single()));
    }

    [Theory]
    [InlineData("Strago and Relm", "Lava Spike", true, 17, Zone.Graveyard)]
    [InlineData("Strago and Relm", "Lava Spike", false, 20, Zone.Exile)]
    public void Strago_and_Relm_cast_a_spell_of_theirs(string name, string spell, bool yes, int life, Zone zone)
    {
        var game = Open(new Mind("P1;P1", yes: yes));
        var it = Put(game, name);
        var card = Lay(game, "their top " + spell)[0];
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal((life, zone), (Life(game, P1), In(game, card)));
    }

    [Fact]
    public void Norman_Osborn_connives_and_turns_into_the_Green_Goblin()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Ready(game, Buy(game, "Norman Osborn // Green Goblin", "{1}{U}"));
        var foe = Lay(game, "their Foe 2/2, hand Shock")[0];
        me.Aim("Shock");
        Fight(game, [it], (foe, it));
        Assert.Equal((19, 1, 1, "Forest"), (Life(game, P1), Counters(game, it), game.P0().Graveyard.Count, HandOf(game)));
        OnlyAsASorcery(game, it, "{1}{U}{B}{R}");
        Pay(game, it, "{1}{U}{B}{R}");
        Assert.Equal(("4/4 Blue Black Red Creature Goblin Human Villain", true, true), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Menace")));
    }

    [Fact]
    public void Green_Goblin_casts_what_was_discarded_this_turn()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Put(game, "Norman Osborn // Green Goblin");
        Pay(game, it, "{1}{U}{B}{R}");
        var all = Lay(game, "hand Divination, hand Forest, hand Lava Spike, grave Divination");
        foreach (var card in all[..3]) game.Discard(P0, card);
        Settle(game);
        Buy(game, all[0], "{U}", "mayhem");
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, all[0])));
        Assert.True(Way(game, all[2], "", "mayhem") is null);
        Assert.False(CanCast(game, all[1]));
        Assert.True(Way(game, all[3], "{4}{U}", "mayhem") is null);
        Begin(game, Step.Upkeep);
        Assert.True(Way(game, all[2], "{R}", "mayhem") is null);
        Begin(game, Step.Main1);
        Assert.True(Way(game, all[2], "{R}", "mayhem") is not null);
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Way(game, all[2], "{R}", "mayhem") is null);
        Buy(game, "Divination", "{2}{U}");
    }

    [Theory]
    [InlineData("Case of the Shattered Pact", "Gold 1/1 Ox {W}{U}{B}{R}{G}", true)]
    [InlineData("Case of the Shattered Pact", "Gold 1/1 Ox {W}{U}{B}{R}, their Green 1/1", false)]
    public void Case_of_the_Shattered_Pact_is_solved_by_five_colors(string name, string board, bool solved)
    {
        var me = new Mind("Forest;Gold");
        var game = Open(me);
        Buy(game, name, "{2}");
        Assert.Equal(("Forest", 39), (HandOf(game), Library(game)));
        var gold = Lay(game, board)[0];
        Combat(game, Step.BeginCombat, []);
        Assert.Equal("", Kw(game, gold));
        Go(game, Step.End);
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal("", Kw(game, gold));
        Turn(game, P0);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(solved ? "DoubleStrike,Flying,Vigilance" : "", Kw(game, gold));
        Turn(game, P1);
        Assert.Equal("", Kw(game, gold));
    }

    [Fact]
    public void Triumph_of_Saint_Katherine_hides_among_the_top_cards()
    {
        var game = Open();
        var it = Buy(game, "Triumph of Saint Katherine", "{4}{W}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Lifelink")));
        var top = game.P0().Library.Take(6).ToList();
        var next = game.P0().Library[6];
        Dies(game, it);
        Assert.Equal((Zone.Library, 41, next), (In(game, it), Library(game), game.P0().Library[7]));
        Assert.Equal(top.Append(it).ToHashSet(), game.P0().Library.Take(7).ToHashSet());
        Assert.Empty(game.P0().Exile);
        Assert.Contains(game.Log, x => x is ZoneMoved { To: Zone.Exile } moved && moved.Object == it);
    }

    [Fact]
    public void Triumph_of_Saint_Katherine_stays_dead_with_fewer_than_six_cards_in_the_library()
    {
        var game = Open();
        var it = Put(game, "Triumph of Saint Katherine");
        Leave(game, 5);
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, 5), (In(game, it), Library(game)));
    }

    [Theory]
    [InlineData("Triumph of Saint Katherine", true)]
    [InlineData("Triumph of Saint Katherine", false)]
    public void Triumph_of_Saint_Katherine_is_cast_as_the_first_card_drawn(string name, bool first)
    {
        var game = Open();
        if (!first) Draw(game, P0);
        var it = Top(game, name);
        Pool(game, "{1}{W}");
        Draw(game, P0);
        Assert.Equal((first ? Zone.Battlefield : Zone.Hand, first ? 0 : 2), (In(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Mog, Moogle Warrior", "Ox 2/2", "Shock", 1, 1)]
    [InlineData("Mog, Moogle Warrior", "Ox 2/2", "Cow 1/1", 1, 0)]
    [InlineData("Mog, Moogle Warrior", "Shock", "", 0, 1)]
    [InlineData("Mog, Moogle Warrior", "", "Ox 2/2", 1, 0)]
    [InlineData("Mog, Moogle Warrior", "", "", 0, 0)]
    public void Mog_dances_at_your_end_step(string name, string mine, string theirs, int moogles, int counters)
    {
        var game = Open();
        var it = Buy(game, name, "{1}{R}{W}");
        Assert.Equal(("1/2", true), (PT(game, it), Has(game, it, "Lifelink")));
        Lay(game, string.Join(", ", new[] { mine == "" ? "" : "hand " + mine, theirs == "" ? "" : "their hand " + theirs }.Where(x => x != "")));
        var (library, other) = (Library(game), Library(game, P1));
        Go(game, Step.End);
        Assert.Equal((mine == "" ? 0 : 1, theirs == "" ? 0 : 1), (Hand(game), Hand(game, P1)));
        Assert.Equal((library - (mine == "" ? 0 : 1), other - (theirs == "" ? 0 : 1)), (Library(game), Library(game, P1)));
        Assert.Equal((moogles, counters, 0), (Tokens(game).Count, Counters(game, it), Tokens(game, P1).Count));
        Assert.All(Tokens(game), x => Assert.Equal((counters == 1 ? "2/3 White Creature Moogle" : "1/2 White Creature Moogle", true), (Looks(game, x.Id), Has(game, x.Id, "Lifelink"))));
    }

    [Fact]
    public void Mog_lets_each_player_keep_their_cards()
    {
        var game = Open(new Mind(yes: false), new Mind(yes: false));
        var it = Put(game, "Mog, Moogle Warrior");
        var all = Lay(game, "hand Ox 2/2, their hand Shock");
        Go(game, Step.End);
        Assert.Equal(("Hand,Hand", 0, 0, 1), (Zones(game, all), Tokens(game).Count, Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Varchilds_War_Riders_arm_the_opponent_each_turn()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Buy(game, "Varchild's War-Riders", "{1}{R}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Trample")));
        Turn(game, P0);
        Assert.Equal(("1/1 Red Creature Survivor", 0, 1), (Made(game, P1).Single(), Tokens(game).Count, Counters(game, it, "age")));
        Turn(game, P0);
        Assert.Equal((3, 0, 2, Zone.Battlefield), (Tokens(game, P1).Count, Tokens(game).Count, Counters(game, it, "age"), In(game, it)));
        var foes = Tokens(game, P1).Select(x => x.Id).ToList();
        Combat(game, Step.DeclareAttackers, [it]);
        Combat(game, Step.DeclareBlockers, [], (foes[0], it), (foes[1], it));
        Assert.Equal("4/5", PT(game, it));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Varchilds_War_Riders_are_sacrificed_by_who_will_not_arm_the_opponent()
    {
        var game = Open(new Mind(yes: false));
        var it = Put(game, "Varchild's War-Riders");
        Turn(game, P0);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Tokens(game, P1).Count));
    }

    [Fact]
    public void Flash_of_Insight_looks_at_X_cards_twice()
    {
        var me = new Mind("Ox", number: 3);
        var game = Open(me);
        var all = Lay(game, "top Fourth 1/1, top Shock, top Ox 2/2, top Opt");
        var it = Buy(game, "Flash of Insight", "{3}{1}{U}", more: true);
        Assert.Equal(("Opt|Ox|Shock", "Ox", "Opt|Shock", all[0]), (me.Seen[0], HandOf(game), LastOf(game, 2), game.P0().Library[0]));
        Lay(game, "grave Divination, grave Cow 1/1, their grave Opt");
        Assert.Equal(Zone.Graveyard, In(game, it));
        var blue = Lay(game, "grave Opt")[0];
        all = Lay(game, "top Third 1/1, top Second 1/1, top First 1/1");
        me.Aim("Second");
        Buy(game, it, "{1}{U}", "flashback");
        Assert.Equal((Zone.Exile, Zone.Exile, "Ox|Second", "First", all[0]), (In(game, it), In(game, blue), HandOf(game), LastOf(game, 1), game.P0().Library[0]));
        Assert.Equal("Cow", Names(game, game.P0().Graveyard));
    }

    [Fact]
    public void Kindle_the_Inner_Flame_makes_a_copy_for_a_turn()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        Lay(game, "Mine 4/3, Other 1/1, their Foe 2/2");
        var it = Buy(game, "Kindle the Inner Flame", "{3}{R}");
        Assert.Equal(("Mine|Other", 2), (me.Seen[0], On(game, "Mine")));
        var token = Tokens(game).Single().Id;
        Assert.Equal(("4/3", true), (PT(game, token), Has(game, token, "Haste")));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal((0, 1), (Tokens(game).Count, On(game, "Mine")));
        Turn(game, P0);
        Lay(game, "One 1/1 Elemental, hand Two 1/1 Elemental, their Third 1/1 Elemental");
        Assert.True(Way(game, it, "{1}{R}", "flashback") is null);
        Lay(game, "hand Fire is Kindred-Instant");
        Assert.True(Way(game, it, "{1}{R}", "flashback") is null);
        var last = Put(game, Creature("Last", type: "Elemental"), P0, Zone.Hand);
        me.Aim("One");
        me.Aim("One|Two|Last");
        Buy(game, it, "{1}{R}", "flashback");
        Assert.Equal((Zone.Exile, Zone.Hand, 2), (In(game, it), In(game, last), On(game, "One")));
        Go(game, Step.End);
        Assert.Equal(1, On(game, "One"));
    }

    [Fact]
    public void Flowstone_Sculpture_is_asked_in_words_which_ability_it_gains()
    {
        var me = new Mind(says: "first strike");
        var game = Open(me);
        var it = Put(game, "Flowstone Sculpture");
        Lay(game, "hand Shock");
        Pay(game, it, "{2}");
        Assert.Equal(("4/4", "FirstStrike", 0), (PT(game, it), Kw(game, it), Hand(game)));
        Turn(game, P1);
        Assert.Equal("FirstStrike", Kw(game, it));
    }

    [Theory]
    [InlineData("hand", true)]
    [InlineData("hand", false)]
    public void Agency_Outfitter_need_not_search_the_library(string from, bool library)
    {
        var game = Open(new Mind(no: library ? null : "library too"));
        var all = Lay(game, $"{from} Magnifying Glass, {from} Thinking Cap");
        Buy(game, "Agency Outfitter", "{4}{U}{U}", more: true);
        Assert.Equal(("Battlefield,Battlefield", library ? 1 : 0), (Zones(game, all), game.Log.OfType<LibraryShuffled>().Count(x => x.EffectOf == P0)));
    }

    [Theory]
    [InlineData("Avatar of Hope", "Trample", 11)]
    [InlineData("Avatar of Hope", "", 20)]
    public void Two_tramplers_share_the_lethal_damage_to_the_Avatar_of_Hope_that_blocks_both(string name, string keyword, int life)
    {
        var game = Open();
        var all = Lay(game, $"Nine 9/9, Other 9/9, their {name}");
        if (keyword != "")
            foreach (var id in all[..2]) game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, [keyword], game.State.Turn)));
        Fight(game, [all[0], all[1]], (all[2], all[0]), (all[2], all[1]));
        Assert.Equal((life, Zone.Graveyard), (Life(game, P1), In(game, all[2])));
    }

    [Fact]
    public void Grolnok_plays_a_land_that_leaves_its_croak_counter()
    {
        var game = Open();
        Put(game, "Grolnok, the Omnivore");
        var land = Top(game, "Taiga");
        Cast(game, "Tome Scour");
        Assert.Equal((Zone.Exile, 1), (In(game, land), Counters(game, land, "croak")));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<MTGEngine.Core.PlayLand>().First(x => x.Card == land), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, land), Counters(game, land, "croak")));
    }

}
