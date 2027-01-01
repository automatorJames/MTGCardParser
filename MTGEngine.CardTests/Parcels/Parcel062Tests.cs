using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace MTGEngine.CardTests.Parcels;

public sealed class Parcel062Tests : CardPlay
{
    static CardDefinition Relic => Rock("Relic");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Rock(string name, string cost = "{1}") => Thing(name, cost, "Artifact");

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    /// <summary>Cards for a hand: "Trash" is the one its player throws away when asked.</summary>
    static void Hold(Game game, PlayerId who, params string[] names)
    {
        foreach (var name in names) Held(game, Thing(name, "{9}", "Sorcery"), who);
    }

    static ObjectId Arrives(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0);
        Settle(game);
        return id;
    }

    /// <summary>Answers as <see cref="CardPlay.Do"/>, and keeps what was offered each time: "0-1 Bear|Relic".</summary>
    sealed class Watch(string wants, string no, int? number, string says, bool yes, bool few) : IDecisionMaker
    {
        public Do By { get; } = new(wants + "|Trash", no, number, says, yes, few);

        public List<string> Offers { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets x)
                Offers.Add($"{x.Min}-{x.Max} {string.Join("|", x.Candidates.Select(c => c.IsPlayer ? "P" + c.Player.Value.Value : c.IsAbility ? "ability" : state.Object(c.Object.Value).Card.Name).Order(StringComparer.Ordinal))}");
            return By.Decide(state, decision);
        }
    }

    static readonly ConditionalWeakTable<Game, Watch[]> _watches = [];

    static Game Open(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, string theirs = "", bool theyDo = true)
    {
        Watch[] both = [new(wants, no, number, says, yes, few), new(theirs, null, null, null, theyDo, false)];
        var game = Start(both[0], both[1]);
        _agents.AddOrUpdate(game, [both[0].By, both[1].By]);
        _watches.Add(game, both);
        return game;
    }

    /// <summary>What a player was asked to choose from.</summary>
    static List<string> Seen(Game game, PlayerId? of = null) => _watches.TryGetValue(game, out var both) ? both[(of ?? P0).Value].Offers : throw new InvalidOperationException("not watched");

    /// <summary>What a player has discarded, in order.</summary>
    static string Lost(Game game, PlayerId? of = null) => string.Join("|", game.Log.OfType<Discarded>().Where(x => x.Player == (of ?? P0)).Select(x => game.State.Object(x.Card).Card.Name));

    static int Losses(Game game, PlayerId? of = null) => game.Log.OfType<Discarded>().Count(x => x.Player == (of ?? P0));

    /// <summary>How many cards each has lost at random: nobody was asked which.</summary>
    static (int Mine, int Theirs) AtRandom(Game game)
    {
        Assert.DoesNotContain(Seen(game).Concat(Seen(game, P1)), x => x.Contains("Trash"));
        return (Losses(game), Losses(game, P1));
    }

    static (int Mine, int Theirs) Hands(Game game) => (Hand(game), Hand(game, P1));

    static (int Mine, int Theirs) Lives(Game game) => (Life(game), Life(game, P1));

    static ObjectId? Bearer(Game game, ObjectId id) => game.State.Object(id).AttachedTo;

    static void Wear(Game game, ObjectId attachment, ObjectId creature) => game.Emit(new Attached(attachment, creature));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    /// <summary>Who of these is still on the battlefield, as "YN".</summary>
    static string Alive(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => In(game, x) == Zone.Battlefield ? 'Y' : 'N'));

    /// <summary>What waits to be put on the stack is, and its top resolves.</summary>
    static void Respond(Game game)
    {
        game.CheckStateAndTriggers();
        ResolveTop(game);
    }

    /// <summary>A player's next turn, from its untap step on.</summary>
    static void Turn(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new SummoningSicknessCleared(player));
        Combat(game, Step.Untap, []);
        Begin(game, step, player);
    }

    /// <summary>A step of a combat whose triggers are on the stack and wait there.</summary>
    static void Raise(Game game, Step step, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var agent in _agents.GetValue(game, _ => []).OfType<Do>())
            (agent.Attacking, agent.Blocking) = (attackers, blocks);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [step]);
        game.CheckStateAndTriggers();
    }

    static void Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static void Gains(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

    static void Discards(Game game, ObjectId card, PlayerId? who = null)
    {
        game.Discard(who ?? P0, card);
        Settle(game);
    }

    static void Sacrifices(Game game, ObjectId id, PlayerId? who = null)
    {
        game.Sacrifice(who ?? P0, id);
        Settle(game);
    }

    static void Destroys(Game game, ObjectId id)
    {
        game.Destroy(id);
        Settle(game);
    }

    static void Taps(Game game, ObjectId id)
    {
        game.Tap(id);
        Settle(game);
    }

    static void Leaves(Game game, ObjectId id, Zone to = Zone.Hand)
    {
        game.MoveToZone(id, to);
        Settle(game);
    }

    static CastSpell Way(Game game, ObjectId card, string how, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && (how is null ? x.Alternative == -1 : how == "back" ? x.Alternative == Game.BackFaceCast : Game.AlternativeName(x.Alternative) == how));
    }

    /// <summary>Casts a card from where it is, some way ("with mutate"), for exactly what that costs.</summary>
    static ObjectId As(Game game, ObjectId card, string how, string mana, bool settle = true, bool x = false, PlayerId? by = null)
    {
        foreach (var less in x ? [] : TooLittle(mana))
            Assert.True(Way(game, card, how, less, by) is null, $"castable for {less}");
        var cast = Way(game, card, how, mana, by);
        Assert.True(cast is not null, "not castable");
        game.Take(cast, by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static ObjectId FaceDown(Game game, string name)
    {
        var card = As(game, Held(game, Named(name)), "face down", "{3}");
        Assert.Equal((true, "2/2 Colorless Creature"), (game.State.Object(card).FaceDown, Looks(game, card)));
        return card;
    }

    static bool CanTurnUp(Game game, ObjectId id, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == id);
    }

    static void FaceUp(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana))
            Assert.False(CanTurnUp(game, id, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, id, mana), "can't be turned up");
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal((false, 0), (game.State.Object(id).FaceDown, game.P0().Pool.Total));
        Settle(game);
    }

    static ObjectId Cycle(Game game, string name, string mana, bool settle = true, bool x = false)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Pay(game, card, mana, settle: settle, x: x);
        Assert.Equal(Zone.Graveyard, In(game, card));
        return card;
    }

    /// <summary>The next coins come up so: "WWL".</summary>
    static void Toss(Game game, string coins)
    {
        while (true)
        {
            var ahead = game.Rng.Copy();
            if (coins.All(x => ahead.Next(2) == 0 == (x == 'W')))
                return;
            game.Rng.Next();
        }
    }

    // ---- Destroying ---------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("{W}{U}{B}{R}{G}", true)]
    [InlineData("{10}", true)]
    [InlineData("{5}{W}{W}{W}{W}", true)]
    [InlineData("{4}{W}{W}{W}{W}", false)]
    [InlineData("{9}", false)]
    [InlineData("{W}{U}{B}{R}{1}", false)]
    public void Reaper_King_costs_two_or_a_color_five_times(string mana, bool enough)
    {
        var game = Open();
        var it = Held(game, Named("Reaper King"));
        Assert.Equal(enough, Way(game, it, null, mana) is not null);
        if (!enough) return;
        As(game, it, null, mana, x: true);
        Assert.Equal(("6/6", 5, 10, Zone.Battlefield), (PT(game, it), Now(game, it).Colors.Count, game.State.Object(it).Card.ManaCost.ManaValue, In(game, it)));
    }

    [Fact]
    public void Reaper_King_destroys_a_permanent_for_each_other_scarecrow_of_yours()
    {
        var game = Open("Plains");
        var land = Put(game, "Plains", P1);
        var it = Cast(game, "Reaper King");
        Arrives(game, Bear);
        var theirs = Arrives(game, Creature("Theirs", type: "Scarecrow"), P1);
        Assert.Empty(Seen(game));
        var crow = Arrives(game, Creature("Crow", type: "Scarecrow"));
        Assert.Equal(("1-1 Crow|Plains|Reaper King|Test Bear|Theirs", "NYY"), (Assert.Single(Seen(game)), Alive(game, land, crow, theirs)));
        Assert.Equal("6/6 3/3 2/2", PTs(game, it, crow, theirs));
    }

    [Theory]
    [InlineData("Fodder", true, "NYN")]
    [InlineData("Graf Reaver", true, "YNN")]
    [InlineData("", false, "YYY")]
    public void Graf_Reaver_destroys_a_planeswalker_when_it_exploits(string exploited, bool yes, string alive)
    {
        var game = Open(exploited + "|Jace Beleren", yes: yes);
        var (fodder, jace) = (Mine(game, "Fodder"), Put(game, "Jace Beleren", P1));
        var it = Play(game, "Graf Reaver", "{1}{B}");
        Assert.Equal(alive, Alive(game, fodder, it, jace));
        if (yes) Assert.Equal("1-1 Jace Beleren", Seen(game)[^1]);
    }

    [Fact]
    public void Graf_Reaver_bites_you_in_your_upkeep()
    {
        var game = Open(yes: false);
        Play(game, "Graf Reaver", "{1}{B}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((20, 20), Lives(game));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal((19, 20), Lives(game));
    }

    [Fact]
    public void Daru_Sanctifier_destroys_an_enchantment_when_turned_up()
    {
        var game = Open("Idol");
        var idol = Put(game, Idol, P1);
        Put(game, Relic, P1);
        Play(game, "Daru Sanctifier", "{3}{W}");
        var it = FaceDown(game, "Daru Sanctifier");
        Assert.Equal("Y", Alive(game, idol));
        FaceUp(game, it, "{1}{W}");
        Assert.Equal(("1-1 Idol", "N", "1/4"), (Assert.Single(Seen(game)), Alive(game, idol), PT(game, it)));
    }

    [Fact]
    public void Dead_Iron_Sledge_destroys_its_bearer_and_each_blocker()
    {
        var game = Open("Mine");
        var (mine, one, two, idle) = (Mine(game), Foe(game, "One", 2, 9), Foe(game, "Two", 2, 9), Foe(game, "Idle"));
        var it = Play(game, "Dead-Iron Sledge", "{1}");
        Pay(game, it, "{2}");
        Assert.Equal(mine, Bearer(game, it));
        Fight(game, [mine], (one, mine), (two, mine));
        Assert.Equal(("NNNYY", 20), (Alive(game, mine, one, two, idle, it), Life(game, P1)));
    }

    [Fact]
    public void Dead_Iron_Sledge_moved_in_response_destroys_the_two_that_met_all_the_same()
    {
        var game = Open();
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game, "Foe", 1, 9));
        var it = Put(game, "Dead-Iron Sledge");
        Wear(game, it, mine);
        Turn(game, P1);
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Raise(game, Step.DeclareBlockers, [foe], (mine, foe));
        Wear(game, it, other);
        Settle(game);
        Assert.Equal("NYN", Alive(game, mine, other, foe));
    }

    [Theory]
    [InlineData("Alaborn Zealot", false, "NN")]
    [InlineData("Alaborn Zealot", true, "NN")]
    [InlineData("Loyal Sentry", false, "NN")]
    [InlineData("Loyal Sentry", true, "NN")]
    public void Alaborn_Zealot_and_Loyal_Sentry_take_what_they_block_with_them(string name, bool gone, string alive)
    {
        var game = Open();
        var (foe, other) = (Foe(game, power: 7, toughness: 7), Foe(game, "Other"));
        var it = Play(game, name, "{W}");
        Turn(game, P1);
        Declare(game, foe, other);
        Raise(game, Step.DeclareBlockers, [foe, other], (it, foe));
        if (gone) game.Sacrifice(P0, it);
        Settle(game);
        Assert.Equal((alive, "Y"), (Alive(game, it, foe), Alive(game, other)));
    }

    [Theory]
    [InlineData("Alaborn Zealot")]
    [InlineData("Loyal Sentry")]
    public void Alaborn_Zealot_and_Loyal_Sentry_do_nothing_when_blocked(string name)
    {
        var game = Open();
        var (it, foe) = (Put(game, name), Foe(game, power: 0, toughness: 7));
        Fight(game, [it], (foe, it));
        Assert.Equal("YY", Alive(game, it, foe));
    }

    [Fact]
    public void Hythonia_destroys_all_but_gorgons_as_she_becomes_monstrous_once()
    {
        var game = Open();
        var (mine, foe, gorgon) = (Mine(game), Foe(game), Foe(game, "Sister", type: "Gorgon"));
        var it = Play(game, "Hythonia the Cruel", "{4}{B}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Assert.Equal("YYY", Alive(game, mine, foe, gorgon));
        Pay(game, it, "{6}{B}{B}");
        Assert.Equal(("NNYY", "7/9"), (Alive(game, mine, foe, gorgon, it), PT(game, it)));
        var late = Foe(game);
        Pay(game, it, "{6}{B}{B}");
        Assert.Equal(("Y", "7/9"), (Alive(game, late), PT(game, it)));
    }

    [Fact]
    public void Hythonia_gone_in_response_destroys_nothing()
    {
        var game = Open();
        var foe = Foe(game);
        var it = Put(game, "Hythonia the Cruel");
        Pay(game, it, "{6}{B}{B}", settle: false);
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal("Y", Alive(game, foe));
    }

    [Fact]
    public void Destructor_Dragon_destroys_a_noncreature_permanent_as_it_dies()
    {
        var game = Open("Plains");
        var land = Put(game, "Plains", P1);
        Put(game, Relic, P0); Put(game, Idol, P1); Foe(game); Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P1);
        var it = Play(game, "Destructor Dragon", "{4}{G}{G}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, it);
        Assert.Equal(("1-1 Idol|Plains|Relic", "N"), (Assert.Single(Seen(game)), Alive(game, land)));
    }

    [Theory]
    [InlineData("aura", "1-1 Foe|Mine", "N")]
    [InlineData("bearer", "1-1 Foe", "N")]
    [InlineData("bounce", null, "Y")]
    public void Chime_of_Night_destroys_a_nonblack_creature_when_it_goes_to_the_graveyard(string how, string offered, string alive)
    {
        var game = Open("Mine|Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        Foe(game, "Black", cost: "{B}");
        var it = Play(game, "Chime of Night", "{1}{B}");
        Assert.Equal(mine, Bearer(game, it));
        Seen(game).Clear();
        if (how == "aura") Destroys(game, it);
        else if (how == "bearer") Dies(game, mine);
        else Leaves(game, it);
        Assert.Equal(offered, Seen(game).SingleOrDefault());
        Assert.Equal(alive, Alive(game, how == "aura" ? mine : foe));
    }

    [Theory]
    [InlineData(false, "N")]
    [InlineData(true, "Y")]
    public void Rock_Soldiers_destroy_up_to_one_noncreature_artifact(bool few, string alive)
    {
        var game = Open(few ? "" : "Relic", few: few);
        var relic = Put(game, Relic, P1);
        Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P1); Put(game, Idol, P1);
        var it = Play(game, "Rock Soldiers", "{3}{R}");
        Assert.Equal(("0-1 Relic", alive, "4/3 Red Artifact Creature Elemental Soldier"), (Assert.Single(Seen(game)), Alive(game, relic), Looks(game, it)));
    }

    [Theory]
    [InlineData("{R}", 2, 2, 2, "YN", "N")]
    [InlineData("{G}", 2, 3, 2, "YN", "Y")]
    [InlineData("{R}", 2, 4, 9, "NY", "Y")]
    public void Rhinos_Rampage_destroys_an_artifact_for_excess_damage(string mana, int power, int toughness, int theirPower, string alive, string relicAlive)
    {
        var game = Open("Mine|Foe|Three");
        var (mine, foe) = (Mine(game, power: power, toughness: 3), Foe(game, power: theirPower, toughness: toughness));
        var relic = Put(game, Rock("Three", "{3}"), P1);
        Put(game, Rock("Four", "{4}"), P1); Put(game, Idol, P1);
        Play(game, "Rhino's Rampage", mana);
        Assert.Equal((alive, relicAlive), (Alive(game, mine, foe), Alive(game, relic)));
        if (alive[0] == 'Y') Assert.Equal("3/3", PT(game, mine));
        if (relicAlive == "N") Assert.Equal("0-1 Three", Seen(game)[^1]);
        else Assert.Equal(2, Seen(game).Count);
    }

    [Theory]
    [InlineData(false, "NNYYY")]
    [InlineData(true, "NNYYN")]
    public void Sunblast_Angel_destroys_all_tapped_creatures(bool tapped, string alive)
    {
        var game = Open();
        var (mine, foe, fresh, relic) = (Mine(game), Foe(game), Foe(game, "Fresh"), Put(game, Relic, P1));
        foreach (var x in new[] { mine, foe, relic }) game.Tap(x);
        var it = Play(game, "Sunblast Angel", "{4}{W}{W}", settle: false);
        ResolveTop(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
        if (tapped) game.Tap(it);
        Settle(game);
        Assert.Equal(alive, Alive(game, mine, foe, fresh, relic, it));
        if (!tapped) Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Yoke_of_the_Damned_kills_its_bearer_when_any_creature_dies(bool mine)
    {
        var game = Open("Foe");
        var (foe, other) = (Foe(game), mine ? Mine(game, "Other") : Foe(game, "Other"));
        var relic = Put(game, Relic, P1);
        var it = Play(game, "Yoke of the Damned", "{1}{B}");
        Dies(game, relic);
        Leaves(game, Mine(game, "Away"));
        Assert.Equal("YY", Alive(game, foe, it));
        Dies(game, other);
        Assert.Equal("NN", Alive(game, foe, it));
    }

    [Fact]
    public void Necroplasm_grows_and_destroys_what_costs_as_much_as_its_counters()
    {
        var game = Open();
        ObjectId[] all = [Foe(game, "Zero", cost: ""), Foe(game, "One", cost: "{G}"), Mine(game, "Two"), Foe(game, "Three", cost: "{2}{G}"), Put(game, Relic, P1)];
        var it = Play(game, "Necroplasm", "{1}{B}{B}");
        Begin(game, Step.End, P1);
        Assert.Equal("YYYYY", Alive(game, all));
        Begin(game, Step.End, P0);
        Assert.Equal("NYYYY", Alive(game, all));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(0, Counters(game, it));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal(1, Counters(game, it));
        Begin(game, Step.End, P0);
        Assert.Equal("NNYYY", Alive(game, all));
        Count(game, it, "+1/+1", 2);
        Begin(game, Step.End, P0);
        Assert.Equal(("NNYNY", "N"), (Alive(game, all), Alive(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Hand, 2)]
    [InlineData(false, Zone.Graveyard, 0)]
    public void Necroplasm_is_dredged_up_for_two_cards(bool yes, Zone zone, int milled)
    {
        var game = Open(yes: yes);
        var it = Put(game, "Necroplasm", P0, Zone.Graveyard);
        Draws(game, 1);
        Assert.Equal((zone, milled, 1), (In(game, it), game.Log.OfType<Milled>().Count(), Hand(game)));
    }

    [Theory]
    [InlineData(2, false, "0-1 Idol|Two", "YNY")]
    [InlineData(3, false, "0-1 Three", "NYY")]
    [InlineData(1, false, null, "YYY")]
    [InlineData(2, true, "0-1 Idol|Two", "YYY")]
    public void Webstrike_Elite_cycled_destroys_what_costs_x(int x, bool few, string offered, string alive)
    {
        var game = Open(few ? "" : "Two|Three", number: x, few: few);
        ObjectId[] all = [Put(game, Rock("Three", "{3}"), P1), Put(game, Rock("Two", "{2}"), P1), Put(game, Thing("Idol", "{1}{W}", "Enchantment"), P1)];
        Foe(game);
        Cycle(game, "Webstrike Elite", $"{{{x}}}{{G}}{{G}}", settle: false, x: true);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(0, offered is null ? 0 : Hand(game));
        Settle(game);
        Assert.Equal((alive, 1, offered), (Alive(game, all), Hand(game), Seen(game).SingleOrDefault(s => s.Contains('|') || s.Contains("Three"))));
    }

    [Fact]
    public void Webstrike_Elite_is_a_reaching_archer()
    {
        var game = Open();
        var it = Play(game, "Webstrike Elite", "{G}{G}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Reach")));
    }

    [Theory]
    [InlineData("Ogre Gatecrasher", "{3}{R}", "Wall of Omens", "1-1 Wall of Omens|Wall of Omens")]
    [InlineData("Hammerheim Deadeye", "{3}{R}", "Thieving Magpie", "1-1 Thieving Magpie|Thieving Magpie")]
    public void Ogre_Gatecrasher_and_Hammerheim_Deadeye_destroy_a_defender_and_a_flier(string name, string cost, string prey, string offered)
    {
        var game = Open();
        Foe(game);
        var (mine, theirs) = (Put(game, prey), Put(game, prey, P1));
        var it = Play(game, name, cost);
        Assert.Equal((offered, "YN", "3/3"), (Assert.Single(Seen(game)), Alive(game, mine, theirs), PT(game, it)));
    }

    [Theory]
    [InlineData(true, "Y", 6)]
    [InlineData(false, "N", 0)]
    public void Hammerheim_Deadeye_echoes_once(bool pays, string alive, int tapped)
    {
        var game = Open(yes: pays);
        var it = Play(game, "Hammerheim Deadeye", "{3}{R}");
        ObjectId[] lands = [.. Enumerable.Range(0, 6).Select(_ => Put(game, "Mountain"))];
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Y", Alive(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((alive, tapped), (Alive(game, it), lands.Count(x => Tapped(game, x))));
        if (!pays) return;
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Y", 0), (Alive(game, it), lands.Count(x => Tapped(game, x))));
    }

    [Fact]
    public void Kjeldoran_Frostbeast_destroys_what_it_fought_at_end_of_combat()
    {
        var game = Open();
        ObjectId[] foes = [Foe(game, "One", 1, 9), Foe(game, "Two", 1, 9), Foe(game, "Third", 1, 9)];
        var other = Mine(game, power: 0, toughness: 5);
        var it = Play(game, "Kjeldoran Frostbeast", "{3}{G}{W}");
        Combat(game, Step.BeginCombat, [it, other]);
        foreach (var step in new[] { Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, [it, other], (foes[0], it), (foes[1], it), (foes[2], other));
        Assert.Equal("YYYY", Alive(game, [.. foes, it]));
        Combat(game, Step.EndCombat, [it, other]);
        game.Emit(new CombatEnded());
        Assert.Equal("NNYY", Alive(game, [.. foes, it]));
        Turn(game, P1);
        game.Untap(it);
        Fight(game, [foes[2]], (it, foes[2]));
        Assert.Equal("NY", Alive(game, foes[2], it));
    }

    [Fact]
    public void Kjeldoran_Frostbeast_killed_in_combat_destroys_nothing()
    {
        var game = Open();
        var (it, foe) = (Put(game, "Kjeldoran Frostbeast"), Foe(game, "Foe", 7, 7));
        Fight(game, [it], (foe, it));
        Assert.Equal("NY", Alive(game, it, foe));
    }

    [Theory]
    [InlineData("Relic", false)]
    [InlineData("Idol", false)]
    [InlineData("Thieving Magpie", false)]
    [InlineData("", true)]
    public void Storm_destroys_up_to_one_artifact_enchantment_or_flier(string aim, bool few)
    {
        var game = Open(aim, few: few);
        ObjectId[] all = [Put(game, Relic, P1), Put(game, Idol, P1), Put(game, "Thieving Magpie", P1)];
        Foe(game); Put(game, "Plains", P1);
        var it = Play(game, "Storm, Shaker of Skies", "{4}{G}{G}");
        Assert.Equal(("0-1 Idol|Relic|Storm, Shaker of Skies|Thieving Magpie", true), (Assert.Single(Seen(game)), Has(game, it, "Flying")));
        Assert.Equal(few ? "" : aim, string.Join("|", all.Where(x => In(game, x) != Zone.Battlefield).Select(x => game.State.Object(x).Card.Name)));
    }

    [Fact]
    public void Treefolk_Mystic_strips_the_auras_of_what_it_meets()
    {
        var game = Open();
        var (foe, idle) = (Foe(game, power: 0, toughness: 9), Foe(game, "Idle"));
        var it = Play(game, "Treefolk Mystic", "{3}{G}");
        ObjectId[] worn = [Put(game, "Holy Strength", P1), Put(game, "Holy Strength"), Put(game, "Bonesplitter", P1), Put(game, "Holy Strength", P1), Put(game, "Holy Strength")];
        Wear(game, worn[0], foe); Wear(game, worn[1], foe); Wear(game, worn[2], foe); Wear(game, worn[3], idle); Wear(game, worn[4], it);
        Fight(game, [it], (foe, it));
        Assert.Equal("NNYYY", Alive(game, worn));
        Turn(game, P1);
        game.Untap(it);
        Fight(game, [idle], (it, idle));
        Assert.Equal("NY", Alive(game, worn[3], worn[4]));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 9)]
    public void Worldslayer_destroys_all_else_when_its_bearer_hits_a_player(bool blocked, int left)
    {
        var game = Open("Mine");
        var (mine, foe) = (Mine(game), Foe(game, power: 0, toughness: 9));
        Put(game, Relic, P0); Put(game, Idol, P1); Put(game, "Plains", P1); Put(game, "Jace Beleren"); Put(game, Creature("Another"), P1);
        var it = Play(game, "Worldslayer", "{5}");
        Pay(game, it, "{5}");
        Put(game, "Forest");
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(9, game.State.Battlefield.Count());
        Fight(game, [mine], blocked ? [(foe, mine)] : []);
        Assert.Equal((left, "Y"), (game.State.Battlefield.Count(), Alive(game, it)));
    }

    [Theory]
    [InlineData(0, "{6}{B}")]
    [InlineData(1, "{4}{B}")]
    [InlineData(3, "{B}")]
    [InlineData(4, "{B}")]
    public void Death_Rattle_Oni_is_cheaper_for_each_creature_that_died(int dead, string mana)
    {
        var game = Open();
        for (var i = 0; i < dead; i++) Dies(game, i % 2 == 0 ? Mine(game) : Foe(game));
        Dies(game, Put(game, Relic, P0));
        var it = Play(game, "Death-Rattle Oni", mana);
        Assert.Equal("5/4", PT(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.NotNull(Way(game, Held(game, Named("Death-Rattle Oni")), null, "{6}{B}"));
        Assert.Null(Way(game, Held(game, Named("Death-Rattle Oni")), null, "{4}{B}"));
    }

    [Fact]
    public void Death_Rattle_Oni_destroys_all_others_dealt_damage_this_turn()
    {
        var game = Open();
        var (mine, foe, fresh, old) = (Mine(game, toughness: 5), Foe(game, toughness: 5), Foe(game, "Fresh"), Foe(game, "Old", toughness: 5));
        Hit(game, mine, old, 1);
        Turn(game, P1);
        Hit(game, foe, mine, 1);
        Hit(game, mine, foe, 1);
        var it = Put(game, "Death-Rattle Oni", P0, Zone.Hand);
        As(game, it, null, "{6}{B}", settle: false);
        ResolveTop(game);
        game.DealDamage(foe, TargetRef.Of(it), 1, false);
        Settle(game);
        Assert.Equal("NNYYY", Alive(game, mine, foe, fresh, old, it));
    }

    [Fact]
    public void Orzhov_Euthanist_destroys_the_hurt_as_it_enters_and_as_the_haunted_dies()
    {
        var game = Open("Hurt|Host|Second");
        var (hurt, host, second, fresh) = (Foe(game, "Hurt", 2, 5), Foe(game, "Host"), Foe(game, "Second", 2, 5), Foe(game, "Fresh"));
        Hit(game, host, hurt, 1);
        var it = Play(game, "Orzhov Euthanist", "{2}{B}");
        Assert.Equal(("1-1 Hurt", "N"), (Assert.Single(Seen(game)), Alive(game, hurt)));
        Dies(game, it);
        Assert.Equal((Zone.Exile, "1-1 Fresh|Host|Second"), (In(game, it), Seen(game)[^1]));
        Dies(game, fresh);
        Hit(game, host, second, 1);
        Assert.Equal("YY", Alive(game, second, host));
        Dies(game, host);
        Assert.Equal(("N", "1-1 Second"), (Alive(game, second), Seen(game)[^1]));
    }

    [Theory]
    [InlineData(true, "N")]
    [InlineData(false, "Y")]
    public void Final_Sting_Faerie_destroys_a_creature_dealt_damage_this_turn(bool now, string alive)
    {
        var game = Open();
        var mine = Mine(game, toughness: 5);
        Hit(game, Foe(game), mine, 1);
        if (!now) { Turn(game, P1); Turn(game, P0); }
        var it = Play(game, "Final-Sting Faerie", "{3}{B}");
        Assert.Equal((alive, true, now ? "1-1 Mine" : null), (Alive(game, mine), Has(game, it, "Flying"), Seen(game).SingleOrDefault()));
    }

    [Theory]
    [InlineData(false, "N")]
    [InlineData(true, "Y")]
    public void Crumbling_Ashes_destroy_a_withered_creature_in_your_upkeep(bool healed, string alive)
    {
        var game = Open();
        var (mine, foe) = (Mine(game, toughness: 5), Foe(game));
        Count(game, mine, "-1/-1", 1);
        Count(game, foe, "+1/+1", 1);
        Play(game, "Crumbling Ashes", "{1}{B}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("Y", Alive(game, mine));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        if (healed) game.Emit(new CountersChanged(mine, "-1/-1", -1));
        Settle(game);
        Assert.Equal(("1-1 Mine", alive, "Y"), (Assert.Single(Seen(game)), Alive(game, mine), Alive(game, foe)));
    }

    [Fact]
    public void Ogre_Leadfoot_destroys_artifact_creatures_that_block_it()
    {
        var game = Open();
        var (golem, foe) = (Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P1), Foe(game));
        var it = Play(game, "Ogre Leadfoot", "{4}{R}");
        Declare(game, it);
        Combat(game, Step.DeclareBlockers, [it], (golem, it), (foe, it));
        Assert.Equal("NYY", Alive(game, golem, foe, it));
    }

    [Theory]
    [InlineData("Giant Growth", "Mine", "NY")]
    [InlineData("Giant Growth", "Horobi, Death's Wail", "YN")]
    [InlineData("Lightning Bolt", "P1", "YY")]
    public void Horobi_kills_every_creature_a_spell_targets(string spell, string aim, string alive)
    {
        var game = Open(aim);
        var mine = Mine(game);
        var it = Play(game, "Horobi, Death's Wail", "{2}{B}{B}");
        Cast(game, spell);
        Assert.Equal((alive, true), (Alive(game, mine, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Horobi_kills_what_an_ability_targets_and_serves_every_player()
    {
        var game = Open(theirs: "Foe");
        var foe = Foe(game, toughness: 9);
        Put(game, "Horobi, Death's Wail");
        var icy = Put(game, "Icy Manipulator", P1);
        Use(game, icy, by: P1);
        Assert.Equal("N", Alive(game, foe));
    }

    [Theory]
    [InlineData("tap", "N")]
    [InlineData("damage", "N")]
    [InlineData("gone", "N")]
    [InlineData("untap", "Y")]
    public void Cryoshatter_destroys_its_bearer_when_tapped_or_hurt(string how, string alive)
    {
        var game = Open("Foe");
        var (foe, mine) = (Foe(game, power: 2, toughness: 9), Mine(game));
        game.Tap(foe);
        var it = Play(game, "Cryoshatter", "{U}");
        Assert.Equal(("-3/9", "Y"), (PT(game, foe), Alive(game, foe)));
        game.Untap(foe);
        Taps(game, mine);
        if (how == "damage") game.DealDamage(mine, TargetRef.Of(foe), 1, false);
        else if (how != "untap") game.Tap(foe);
        game.CheckStateAndTriggers();
        if (how == "gone") game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((alive, "Y"), (Alive(game, foe), Alive(game, mine)));
    }

    [Fact]
    public void Mine_Layer_mines_lands_that_blow_up_when_tapped_until_it_leaves()
    {
        var game = Open("Plains|Island");
        var (plains, island, plain) = (Put(game, "Plains", P1), Put(game, "Island", P1), Put(game, "Swamp", P1));
        var it = Play(game, "Mine Layer", "{3}{R}");
        var own = Put(game, "Plains");
        game.Emit(new Tapped(own));
        game.Emit(new Tapped(plain));
        Pay(game, it, "{1}{R}{T}");
        Assert.Equal(("1-1 Island|Plains|Plains|Swamp", 1), (Seen(game)[^1], Counters(game, plains, "mine") + Counters(game, own, "mine")));
        Count(game, plains, "mine", 1);
        Count(game, island, "mine", 2);
        Taps(game, Mine(game));
        Assert.Equal("YYY", Alive(game, plains, island, plain));
        Taps(game, plains);
        Assert.Equal("NYY", Alive(game, plains, island, plain));
        Count(game, plain, "mine", 1);
        Dies(game, it);
        Assert.Equal((0, 0), (Counters(game, island, "mine"), Counters(game, plain, "mine")));
        Taps(game, island);
        Assert.Equal("Y", Alive(game, island));
    }

    [Fact]
    public void Dwindle_destroys_its_bearer_when_it_blocks_and_the_attacker_stays_blocked()
    {
        var game = Open("Foe");
        var (foe, mine) = (Foe(game), Mine(game, power: 1));
        Play(game, "Dwindle", "{2}{U}");
        Assert.Equal("-4/2", PT(game, foe));
        Turn(game, P1);
        Fight(game, [foe], (mine, foe));
        Assert.Equal("YY", Alive(game, foe, mine));
        Turn(game, P0);
        game.Untap(foe);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(("NY", 20), (Alive(game, foe, mine), Life(game, P1)));
    }

    [Fact]
    public void Venomous_Fangs_destroy_whatever_its_bearer_damages()
    {
        var game = Open("Mine");
        var (mine, foe, other) = (Mine(game, power: 1, toughness: 9), Foe(game, power: 1, toughness: 9), Foe(game, "Other", 1, 9));
        Play(game, "Venomous Fangs", "{2}{G}");
        Hit(game, other, mine, 1);
        Hit(game, mine, P1, 1);
        Assert.Equal("YYY", Alive(game, mine, foe, other));
        Hit(game, mine, other, 1);
        Assert.Equal("YYN", Alive(game, mine, foe, other));
        Fight(game, [mine], (foe, mine));
        Assert.Equal("YN", Alive(game, mine, foe));
    }

    [Fact]
    public void Termination_Facilitator_marks_and_destroys_the_opponents_hurt()
    {
        var game = Open("Foe|Jace Beleren");
        var (mine, foe, jace) = (Mine(game, toughness: 9), Foe(game, toughness: 9), Put(game, "Jace Beleren", P1));
        var it = Play(game, "Termination Facilitator", "{1}{B}");
        OnlyAsASorcery(game, it, "{T}");
        Hit(game, mine, foe, 1);
        Pay(game, it, "{T}");
        Assert.Equal(("1-1 Foe|Jace Beleren|Mine|Termination Facilitator", 1, "Y"), (Seen(game)[^1], Counters(game, foe, "bounty"), Alive(game, foe)));
        Hit(game, mine, foe, 1);
        Assert.Equal("N", Alive(game, foe));
        game.Untap(it);
        Pay(game, it, "{T}");
        Hit(game, mine, jace, 1);
        Assert.Equal("N", Alive(game, jace));
        Count(game, mine, "bounty", 1);
        Hit(game, it, mine, 1);
        Assert.Equal("Y", Alive(game, mine));
    }

    [Theory]
    [InlineData("Giant Growth")]
    [InlineData("Icy Manipulator")]
    public void Ice_Cage_holds_a_creature_until_it_is_targeted(string by)
    {
        var game = Open("Prodigal Sorcerer", theirs: "Prodigal Sorcerer");
        var (tim, mine) = (Put(game, "Prodigal Sorcerer", P1), Mine(game));
        Assert.Single(Abilities(game, tim, P1));
        var it = Play(game, "Ice Cage", "{1}{U}");
        Assert.Empty(Abilities(game, tim, P1));
        Fight(game, [mine], (tim, mine));
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1);
        Fight(game, [tim]);
        Assert.Equal(20, Life(game));
        if (by == "Giant Growth") Cast(game, by, P1, settle: false);
        else Pay(game, Put(game, by), "{1}{T}", settle: false);
        Respond(game);
        Assert.Equal(("N", 1), (Alive(game, it), game.State.Stack.Count));
        game.Emit(new Untapped(tim));
        Assert.Single(Abilities(game, tim, P1));
    }

    [Theory]
    [InlineData(true, "N")]
    [InlineData(false, "Y")]
    public void Sandals_of_Abdallah_are_lost_with_their_wearer_that_turn(bool now, string alive)
    {
        var game = Open("Mine");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Put(game, "Island", P1);
        var it = Play(game, "Sandals of Abdallah", "{4}");
        Pay(game, it, "{2}{T}");
        Dies(game, other);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((18, "Y"), (Life(game, P1), Alive(game, it)));
        if (!now)
        {
            Turn(game, P1);
            Turn(game, P0);
            Fight(game, [mine], (foe, mine));
            Assert.Equal((18, "N"), (Life(game, P1), Alive(game, foe)));
        }
        if (now) Dies(game, mine);
        else Assert.Equal("N", Alive(game, mine));
        Assert.Equal(alive, Alive(game, it));
    }

    [Theory]
    [InlineData(false, "NN")]
    [InlineData(true, "YY")]
    public void Sword_of_Sinew_and_Steel_cuts_a_planeswalker_and_an_artifact(bool few, string alive)
    {
        var game = Open(few ? "Mine" : "Mine|Jace Beleren|Relic", few: few);
        var (mine, red, black) = (Mine(game), Foe(game, "Red", cost: "{R}"), Foe(game, "Black", cost: "{B}"));
        ObjectId[] prey = [Put(game, "Jace Beleren", P1), Put(game, Relic, P1)];
        var it = Play(game, "Sword of Sinew and Steel", "{3}");
        Pay(game, it, "{2}");
        Assert.Equal("4/4", PT(game, mine));
        Seen(game).Clear();
        Fight(game, [mine], (red, mine), (black, mine));
        Assert.Equal(16, Life(game, P1));
        Assert.Equal(["0-1 Jace Beleren", "0-1 Relic|Sword of Sinew and Steel"], Seen(game));
        Assert.Equal((alive, "Y"), (Alive(game, prey), Alive(game, it)));
    }

    // ---- Discarding ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Corrupt_Official_makes_its_blocker_s_player_discard_at_random_once()
    {
        var game = Open();
        var (one, two) = (Foe(game), Foe(game, "Two"));
        Hold(game, P1, "Keep", "Trash", "Third");
        var it = Play(game, "Corrupt Official", "{4}{B}");
        Declare(game, it);
        Assert.Equal((0, 0), AtRandom(game));
        Combat(game, Step.DeclareBlockers, [it], (one, it), (two, it));
        Assert.Equal((0, 1), AtRandom(game));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{B}");
        Destroys(game, it);
        Assert.Equal(("Y", true), (Alive(game, it), Tapped(game, it)));
        Destroys(game, it);
        Assert.Equal("N", Alive(game, it));
    }

    [Fact]
    public void Black_Cat_takes_a_random_card_of_the_opponent_as_it_dies()
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        var it = Play(game, "Black Cat", "{1}{B}");
        Dies(game, it);
        Assert.Equal((0, 1), AtRandom(game));
        Assert.Equal("1-1 P1", Assert.Single(Seen(game)));
    }

    [Theory]
    [InlineData("P0", 1, 0)]
    [InlineData("P1", 0, 1)]
    public void Sanity_Gnawers_take_a_random_card_of_any_player(string who, int mine, int theirs)
    {
        var game = Open(who);
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        Play(game, "Sanity Gnawers", "{1}{B}{R}");
        Assert.Equal((mine, theirs), AtRandom(game));
        Assert.Equal("1-1 P0|P1", Assert.Single(Seen(game)));
    }

    [Theory]
    [InlineData("P0", 1, 0)]
    [InlineData("P1", 0, 1)]
    public void Resounding_Scream_takes_one_card(string who, int mine, int theirs)
    {
        var game = Open(who);
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        var it = Play(game, "Resounding Scream", "{2}{B}");
        Assert.Equal((mine, theirs), AtRandom(game));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Resounding_Scream_cycled_takes_two_cards_before_you_draw()
    {
        var game = Open("P1");
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        Cycle(game, "Resounding Scream", "{5}{U}{B}{R}", settle: false);
        Respond(game);
        Assert.Equal(((1, 2), (2, 1)), (AtRandom(game), Hands(game)));
        Settle(game);
        Assert.Equal((3, 1), Hands(game));
    }

    [Theory]
    [InlineData(Zone.Hand, 4)]
    [InlineData(Zone.Exile, 3)]
    public void Spellgorger_Barbarian_takes_a_random_card_and_gives_one_back(Zone to, int hand)
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash", "Third");
        var it = Play(game, "Spellgorger Barbarian", "{3}{R}");
        Assert.Equal(((1, 0), (2, 2)), (AtRandom(game), Hands(game)));
        Leaves(game, it, to);
        Assert.Equal((hand, 2), Hands(game));
    }

    [Fact]
    public void Rakdos_Ringleader_takes_a_random_card_for_combat_damage()
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        var it = Play(game, "Rakdos Ringleader", "{4}{B}{R}");
        Assert.True(Has(game, it, "FirstStrike"));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal((0, 0), AtRandom(game));
        Fight(game, [it]);
        Assert.Equal((0, 1), AtRandom(game));
        Pay(game, it, "{B}");
        Destroys(game, it);
        Assert.Equal("Y", Alive(game, it));
    }

    [Fact]
    public void Hypnotic_Specter_takes_a_random_card_for_any_damage_to_an_opponent()
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        var it = Play(game, "Hypnotic Specter", "{1}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Hit(game, it, P0, 1, combat: false);
        Hit(game, it, Foe(game, toughness: 9), 1);
        Assert.Equal((0, 0), AtRandom(game));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal((0, 1), AtRandom(game));
        Fight(game, [it]);
        Assert.Equal((0, 2), AtRandom(game));
    }

    [Fact]
    public void Bottomless_Pit_takes_a_card_in_each_upkeep()
    {
        HashSet<string> taken = [];
        for (var n = 0; n < 12; n++)
        {
            var game = Open();
            for (var i = 0; i < n; i++) game.Rng.Next();
            Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash", "Third");
            Play(game, "Bottomless Pit", "{1}{B}{B}");
            Begin(game, Step.Upkeep, P0);
            Assert.Equal((1, 0), AtRandom(game));
            Begin(game, Step.Upkeep, P1);
            Assert.Equal((1, 1), AtRandom(game));
            taken.Add(Lost(game));
        }
        Assert.Equal(3, taken.Count);
    }

    [Theory]
    [InlineData(false, "{G}", "", "Trash")]
    [InlineData(true, "{G}", "Trash", "")]
    [InlineData(false, "{R}", "", "")]
    public void Bereavement_costs_the_controller_of_a_green_creature_a_card(bool own, string cost, string mine, string theirs)
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash");
        Play(game, "Bereavement", "{1}{B}");
        Dies(game, own ? Mine(game, cost: cost) : Foe(game, cost: cost));
        Assert.Equal((mine, theirs), (Lost(game), Lost(game, P1)));
    }

    [Theory]
    [InlineData("Abyssal Nightstalker", "{3}{B}", 0, "Trash")]
    [InlineData("Abyssal Nightstalker", "{3}{B}", 1, "")]
    [InlineData("Alley Grifters", "{1}{B}{B}", 0, "")]
    [InlineData("Alley Grifters", "{1}{B}{B}", 2, "Trash")]
    public void Abyssal_Nightstalker_unblocked_and_Alley_Grifters_blocked_cost_the_defender_a_card(string name, string cost, int blockers, string lost)
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        ObjectId[] foes = [Foe(game), Foe(game, "Two")];
        var it = Play(game, name, cost);
        Declare(game, it);
        Assert.Equal("", Lost(game, P1));
        Combat(game, Step.DeclareBlockers, [it], [.. foes.Take(blockers).Select(x => (x, it))]);
        Assert.Equal((lost, "", 20), (Lost(game, P1), Lost(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Elvish Doomsayer", "{1}{B}", "", "Trash")]
    [InlineData("Deadbridge Shaman", "{2}{B}", "", "Trash")]
    [InlineData("Serum Raker", "{2}{U}{U}", "Trash", "Trash")]
    [InlineData("Exiled Boggart", "{1}{B}", "Trash", "")]
    public void Elvish_Doomsayer_Deadbridge_Shaman_Serum_Raker_and_Exiled_Boggart_cost_cards_as_they_die(string name, string cost, string mine, string theirs)
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash");
        var it = Play(game, name, cost);
        Leaves(game, Put(game, name), Zone.Exile);
        Assert.Equal(("", ""), (Lost(game), Lost(game, P1)));
        Dies(game, it);
        Assert.Equal((mine, theirs, name == "Serum Raker"), (Lost(game), Lost(game, P1), Has(game, Put(game, name), "Flying")));
    }

    [Theory]
    [InlineData("P0", "Trash", "")]
    [InlineData("P1", "", "Trash")]
    public void Rottenheart_Ghoul_costs_a_player_a_card_as_it_dies(string who, string mine, string theirs)
    {
        var game = Open(who);
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash");
        Dies(game, Play(game, "Rottenheart Ghoul", "{3}{B}"));
        Assert.Equal((mine, theirs, "1-1 P0|P1"), (Lost(game), Lost(game, P1), Seen(game)[0]));
    }

    [Fact]
    public void Cavern_Whisperer_costs_the_opponent_a_card_each_time_it_mutates()
    {
        var game = Open("Beast");
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        var cast = Play(game, "Cavern Whisperer", "{4}{B}");
        Assert.Equal(("", true), (Lost(game, P1), Has(game, cast, "Menace")));
        var beast = Mine(game, "Beast", type: "Beast");
        Mine(game, "Human", type: "Human");
        As(game, Held(game, Named("Cavern Whisperer")), "with mutate", "{3}{B}");
        Assert.Equal(("Trash", "", "4/4", "1-1 Beast|Cavern Whisperer"), (Lost(game, P1), Lost(game), PT(game, beast), Seen(game)[0]));
    }

    [Fact]
    public void Herald_of_Anguish_improvises_and_costs_the_opponent_a_card_each_turn()
    {
        var game = Open("Foe|Relic");
        ObjectId[] relics = [Put(game, Relic, P0), Put(game, Relic, P0), Put(game, Relic, P0)];
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash");
        var foe = Foe(game, power: 3, toughness: 3);
        var it = As(game, Held(game, Named("Herald of Anguish")), null, "{2}{B}{B}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Flying")));
        Assert.All(relics, x => Assert.True(Tapped(game, x)));
        Begin(game, Step.End, P1);
        Assert.Equal("", Lost(game, P1));
        Begin(game, Step.End, P0);
        Assert.Equal(("Trash", ""), (Lost(game, P1), Lost(game)));
        Pay(game, it, "{1}{B}");
        Assert.Equal(("1/1", 1), (PT(game, foe), relics.Count(x => In(game, x) == Zone.Graveyard)));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Earsplitting_Rats_cost_each_a_card_and_live_on_another()
    {
        var game = Open("Trash|Keep");
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash");
        var it = Play(game, "Earsplitting Rats", "{3}{B}");
        Assert.Equal(("Trash", "Trash"), (Lost(game), Lost(game, P1)));
        Pay(game, it);
        Assert.Equal(("Trash|Keep", "Trash", 0), (Lost(game), Lost(game, P1), Hand(game)));
        Destroys(game, it);
        Assert.Equal("Y", Alive(game, it));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Fell_Specter_hurts_an_opponent_for_each_card_discarded()
    {
        var game = Open();
        Hold(game, P1, "Trash"); Hold(game, P0, "Keep", "Trash");
        var (a, b, mine) = (Held(game, Relic, P1), Held(game, Relic, P1), Held(game, Relic));
        var it = Play(game, "Fell Specter", "{3}{B}");
        Assert.Equal(("Trash", (20, 18), true), (Lost(game, P1), Lives(game), Has(game, it, "Flying")));
        Discards(game, mine);
        Assert.Equal((20, 18), Lives(game));
        game.Discard(P1, a);
        game.Discard(P1, b);
        Settle(game);
        Assert.Equal((20, 14), Lives(game));
    }

    [Theory]
    [InlineData("Ordeal of Erebos", "{1}{B}", 0, 2)]
    [InlineData("Ordeal of Thassa", "{1}{U}", 2, 0)]
    public void The_Ordeals_of_Erebos_and_Thassa_pay_at_the_third_counter(string name, string cost, int drawn, int lost)
    {
        var game = Open("Mine|P1");
        Hold(game, P1, "Keep", "Trash", "Third");
        var mine = Mine(game);
        var it = Play(game, name, cost);
        Fight(game, [mine]);
        Assert.Equal((1, "Y"), (Counters(game, mine), Alive(game, it)));
        Count(game, mine, "+1/+1", 2);
        Assert.Equal("Y", Alive(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((0, 0), (Hand(game), Losses(game, P1)));
        Fight(game, [mine]);
        Assert.Equal((4, "N", drawn, lost), (Counters(game, mine), Alive(game, it), Hand(game), Losses(game, P1)));
    }

    [Theory]
    [InlineData("Ordeal of Erebos", true, 0, 2)]
    [InlineData("Ordeal of Erebos", false, 0, 0)]
    [InlineData("Ordeal of Thassa", true, 2, 0)]
    [InlineData("Ordeal of Thassa", false, 0, 0)]
    public void The_Ordeals_of_Erebos_and_Thassa_pay_for_any_sacrifice_but_no_destruction(string name, bool sacrificed, int drawn, int lost)
    {
        var game = Open("Mine|P1");
        Hold(game, P1, "Keep", "Trash", "Third");
        var it = Put(game, name);
        Wear(game, it, Mine(game));
        if (sacrificed) Sacrifices(game, it);
        else Destroys(game, it);
        Assert.Equal(("N", drawn, lost), (Alive(game, it), Hand(game), Losses(game, P1)));
    }

    [Theory]
    [InlineData(Zone.Graveyard, 3, "Trash|Keep", "1-1 P0|P1")]
    [InlineData(Zone.Graveyard, 1, "Keep", "1-1 P0|P1")]
    [InlineData(Zone.Exile, 3, "", null)]
    public void Dying_Wail_costs_a_player_two_cards_as_its_bearer_dies(Zone to, int held, string lost, string offered)
    {
        var game = Open("Foe|P1", theirs: "Trash|Keep");
        Hold(game, P1, [.. new[] { "Keep", "Trash", "Third" }.Take(held)]);
        var foe = Foe(game);
        Play(game, "Dying Wail", "{1}{B}");
        Seen(game).Clear();
        Leaves(game, foe, to);
        Assert.Equal((lost, offered), (Lost(game, P1), Seen(game).SingleOrDefault()));
    }

    [Theory]
    [InlineData("Bloodrage Brawler", "{1}{R}", "4/3", false)]
    [InlineData("Bloodrage Brawler", "{1}{R}", "4/3", true)]
    [InlineData("Rotting Regisaur", "{2}{B}", "7/6", false)]
    [InlineData("Rotting Regisaur", "{2}{B}", "7/6", true)]
    public void Bloodrage_Brawler_as_it_enters_and_Rotting_Regisaur_each_upkeep_cost_you_a_card(string name, string cost, string size, bool empty)
    {
        var game = Open();
        Hold(game, P1, "Trash");
        if (!empty) Hold(game, P0, "Keep", "Trash", "Third");
        var it = Play(game, name, cost);
        var upkeep = name == "Rotting Regisaur";
        if (upkeep)
        {
            Begin(game, Step.Upkeep, P1);
            Assert.Equal("", Lost(game));
            Begin(game, Step.Upkeep, P0);
        }
        Assert.Equal((empty ? "" : "Trash", "", size, "Y"), (Lost(game), Lost(game, P1), PT(game, it), Alive(game, it)));
    }

    [Fact]
    public void Larceny_steals_a_card_for_each_creature_of_yours_that_hits()
    {
        var game = Open(theirs: "Trash|Third");
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        var (one, two, foe) = (Mine(game, power: 3), Mine(game, "Two"), Foe(game));
        Play(game, "Larceny", "{3}{B}{B}");
        Hit(game, one, P1, 1, combat: false);
        Assert.Equal("", Lost(game, P1));
        Fight(game, [one, two]);
        Assert.Equal("Trash|Third", Lost(game, P1));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(("", 18), (Lost(game), Life(game)));
    }

    [Fact]
    public void Oonas_Blackguard_strengthens_rogues_and_steals_with_counters()
    {
        var game = Open(theirs: "Trash|Third");
        Hold(game, P1, "Keep", "Trash", "Third");
        var it = Play(game, "Oona's Blackguard", "{1}{B}");
        Assert.Equal((0, true), (Counters(game, it), Has(game, it, "Flying")));
        var (rogue, bear, theirs) = (Cast(game, Creature("Rogue", type: "Rogue")), Cast(game, Bear), Put(game, Creature("Theirs", type: "Rogue"), P1));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((1, 0, 0), (Counters(game, rogue), Counters(game, bear), Counters(game, theirs)));
        Fight(game, [it, bear]);
        Assert.Equal("", Lost(game, P1));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it, bear, rogue]);
        Assert.Equal("Trash", Lost(game, P1));
        Count(game, bear, "+1/+1", 1);
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [bear]);
        Assert.Equal("Trash|Third", Lost(game, P1));
    }

    [Fact]
    public void Cabal_Slaver_makes_every_goblin_steal()
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash");
        var (goblin, bear, theirs) = (Mine(game, type: "Goblin"), Mine(game), Foe(game, type: "Goblin"));
        var it = Play(game, "Cabal Slaver", "{2}{B}");
        Fight(game, [bear, it]);
        Hit(game, goblin, P1, 1, combat: false);
        Assert.Equal("", Lost(game, P1));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [goblin]);
        Assert.Equal(("", "Trash"), (Lost(game), Lost(game, P1)));
        Turn(game, P1);
        Fight(game, [theirs]);
        Assert.Equal(("Trash", "Trash"), (Lost(game), Lost(game, P1)));
    }

    [Fact]
    public void Specters_Shroud_makes_its_bearer_steal()
    {
        var game = Open("Mine");
        Hold(game, P1, "Keep", "Trash");
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var it = Play(game, "Specter's Shroud", "{2}");
        Pay(game, it, "{1}");
        Assert.Equal("3/2", PT(game, mine));
        Hit(game, mine, P1, 1, combat: false);
        Fight(game, [other]);
        Assert.Equal("", Lost(game, P1));
        Fight(game, [mine]);
        Assert.Equal("Trash", Lost(game, P1));
    }

    [Fact]
    public void Guul_Draz_Specter_steals_and_grows_when_the_opponent_s_hand_is_empty()
    {
        var game = Open();
        Hold(game, P1, "Trash");
        var it = Play(game, "Guul Draz Specter", "{2}{B}{B}");
        Assert.Equal((0, "2/2", true), (Hand(game), PT(game, it), Has(game, it, "Flying")));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("2/2", PT(game, it));
        Fight(game, [it]);
        Assert.Equal(("Trash", "5/5"), (Lost(game, P1), PT(game, it)));
        Hold(game, P1, "Keep");
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Elder_Mastery_makes_a_flier_whose_damage_costs_any_player_two_cards()
    {
        var game = Open("Mine|Trash|Keep", theirs: "Trash|Keep");
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash", "Third");
        var mine = Mine(game);
        Play(game, "Elder Mastery", "{3}{U}{B}{R}");
        Assert.Equal(("5/5", true), (PT(game, mine), Has(game, mine, "Flying")));
        Hit(game, mine, Foe(game, toughness: 9), 1);
        Assert.Equal("", Lost(game, P1));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(("", "Trash|Keep"), (Lost(game), Lost(game, P1)));
        Hit(game, mine, P0, 1, combat: false);
        Assert.Equal("Trash|Keep", Lost(game));
    }

    [Fact]
    public void Wei_Night_Raiders_steal_for_any_damage_to_an_opponent()
    {
        var game = Open(theirs: "Trash|Third");
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        var foe = Foe(game);
        var it = Play(game, "Wei Night Raiders", "{2}{B}{B}");
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal(("", ""), (Lost(game), Lost(game, P1)));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("Trash", Lost(game, P1));
        Fight(game, [it], (foe, it));
        Assert.Equal(("Trash|Third", 17), (Lost(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData("Oppression", "{1}{B}{B}", "{U}", true)]
    [InlineData("Putrefaction", "{4}{B}", "{G}", true)]
    [InlineData("Putrefaction", "{4}{B}", "{W}", true)]
    [InlineData("Putrefaction", "{4}{B}", "{U}", false)]
    public void Oppression_for_any_spell_and_Putrefaction_for_a_green_or_white_one_cost_its_caster_a_card(string name, string cost, string spell, bool loses)
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash");
        Play(game, name, cost);
        Assert.Equal("", Lost(game));
        var card = Cast(game, Thing("Spell", spell, "Instant"), settle: false);
        game.CheckStateAndTriggers();
        if (loses) ResolveTop(game);
        Assert.Equal((loses ? "Trash" : "", "", Zone.Stack), (Lost(game), Lost(game, P1), In(game, card)));
        Settle(game);
        Cast(game, Thing("Spell", spell, "Instant"), P1);
        Assert.Equal(loses ? "Trash" : "", Lost(game, P1));
    }

    [Fact]
    public void Mindslicer_empties_both_hands_as_it_dies()
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash", "Third");
        var it = Play(game, "Mindslicer", "{2}{B}{B}");
        Assert.Equal((3, 2), Hands(game));
        Dies(game, it);
        Assert.Equal(((0, 0), 3, 2), (Hands(game), Losses(game), Losses(game, P1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Sire_of_Insanity_empties_both_hands_at_each_end_step(int whose)
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash"); Hold(game, P0, "Keep", "Trash", "Third");
        Play(game, "Sire of Insanity", "{4}{B}{R}");
        Assert.Equal((3, 2), Hands(game));
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal(((0, 0), 3, 2), (Hands(game), Losses(game), Losses(game, P1)));
    }

    [Theory]
    [InlineData(true, "Y", 3)]
    [InlineData(false, "N", 0)]
    public void Nicol_Bolas_wants_three_mana_each_upkeep(bool pays, string alive, int tapped)
    {
        var game = Open(yes: pays);
        var it = Play(game, "Nicol Bolas", "{2}{U}{U}{B}{B}{R}{R}");
        ObjectId[] lands = [Put(game, "Island"), Put(game, "Swamp"), Put(game, "Mountain")];
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("Y", true), (Alive(game, it), Has(game, it, "Flying")));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal((alive, tapped), (Alive(game, it), lands.Count(x => Tapped(game, x))));
    }

    [Fact]
    public void Nicol_Bolas_empties_the_hand_of_an_opponent_he_damages()
    {
        var game = Open();
        Hold(game, P1, "Keep", "Trash", "Third"); Hold(game, P0, "Keep", "Trash");
        var it = Put(game, "Nicol Bolas");
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal((2, 3), Hands(game));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(((2, 0), 3), (Hands(game), Losses(game, P1)));
    }

    [Fact]
    public void Dreamstealer_takes_as_many_cards_as_its_damage()
    {
        var game = Open(theirs: "Trash|Third|Fourth");
        Hold(game, P1, "Keep", "Trash", "Third", "Fourth");
        var foe = Foe(game);
        var it = Play(game, "Dreamstealer", "{2}{B}");
        Count(game, it, "+1/+1", 2);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("", Lost(game, P1));
        Fight(game, [it], (foe, it));
        Assert.Equal(("Trash|Third|Fourth", 16), (Lost(game, P1), Life(game, P1)));
    }

    [Fact]
    public void Dreamstealer_is_eternalized_as_a_four_four_zombie()
    {
        var game = Open();
        Hold(game, P1, "A", "B", "C", "D", "E");
        var it = Put(game, "Dreamstealer", P0, Zone.Graveyard);
        OnlyAsASorcery(game, it, "{4}{B}{B}");
        Pay(game, it, "{4}{B}{B}");
        Assert.Equal((Zone.Exile, "4/4 Black Creature Human Wizard Zombie"), (In(game, it), Made(game)));
        var token = Tokens(game)[0];
        Assert.Equal((0, true), (token.Card.ManaCost.ManaValue, Has(game, token.Id, "Menace")));
        Hit(game, token.Id, P1, 4);
        Assert.Equal(1, Hand(game, P1));
    }

    // ---- Counters, untapping and doubling -----------------------------------------------------------------------------

    [Theory]
    [InlineData("One", "5/5 2/2 2/2")]
    [InlineData("One|Two", "3/3 4/4 2/2")]
    [InlineData("One|Two|Three", "3/3 3/3 3/3")]
    public void Wurmskin_Forger_distributes_three_counters(string wants, string sizes)
    {
        var game = Open(wants, number: 1);
        ObjectId[] all = [Mine(game, "One"), Foe(game, "Two"), Mine(game, "Three")];
        var it = Play(game, "Wurmskin Forger", "{5}{G}{G}");
        Assert.Equal((sizes, "2/2", "1-3 One|Three|Two|Wurmskin Forger"), (PTs(game, all), PT(game, it), Seen(game)[0]));
    }

    [Fact]
    public void Fogwalker_keeps_a_creature_tapped_for_one_untap_step()
    {
        var game = Open();
        var (foe, other, mine) = (Foe(game), Foe(game, "Other"), Mine(game));
        foreach (var x in new[] { foe, other, mine }) game.Tap(x);
        var it = Play(game, "Fogwalker", "{1}{U}");
        Assert.Equal("1-1 Foe|Other", Assert.Single(Seen(game)));
        Turn(game, P1);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
        Turn(game, P0);
        Assert.Equal((false, true), (Tapped(game, mine), Tapped(game, foe)));
        Fight(game, [it], (other, it));
        Assert.Equal(19, Life(game, P1));
        Turn(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("Creature", "{1}{U}", "{U}", true)]
    [InlineData("Creature", "{1}{G}", "{1}{G}", true)]
    [InlineData("Creature", "{1}{U}{G}", "{U}{G}", true)]
    [InlineData("Instant", "{1}{U}", "{1}{U}", false)]
    public void Kefnets_Monument_makes_blue_creatures_cheaper_and_holds_one_for_every_creature_spell(string type, string cost, string mana, bool holds)
    {
        var game = Open();
        var foe = Foe(game);
        game.Tap(foe);
        Play(game, "Kefnet's Monument", "{3}");
        Assert.Empty(Seen(game));
        var spell = As(game, Held(game, Thing("Spell", cost, type)), null, mana, settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(holds ? 2 : 1, game.State.Stack.Count);
        if (holds) ResolveTop(game);
        Assert.Equal(Zone.Stack, In(game, spell));
        Settle(game);
        Turn(game, P1);
        Assert.Equal((holds, holds ? "1-1 Foe" : null), (Tapped(game, foe), Seen(game).SingleOrDefault()));
        Turn(game, P0);
        Turn(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Shield_of_the_Righteous_keeps_what_its_bearer_blocks_tapped()
    {
        var game = Open("Mine");
        var (mine, foe, other, wall) = (Mine(game), Foe(game, power: 1, toughness: 9), Foe(game, "Other"), Foe(game, "Wall", 0, 9));
        var it = Play(game, "Shield of the Righteous", "{W}{U}");
        Pay(game, it, "{2}");
        Assert.Equal("2/4", PT(game, mine));
        Fight(game, [mine], (wall, mine));
        Assert.False(Tapped(game, mine));
        game.Tap(wall);
        Turn(game, P1);
        Assert.False(Tapped(game, wall));
        Fight(game, [foe, other], (mine, foe));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.False(Tapped(game, foe));
    }

    static string TapFor(Game game, ObjectId land, Color? color)
    {
        var who = game.State.Object(land).Controller;
        game.TapsForManaByHand = [who];
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == land && x.Color == color), who);
        game.CheckStateAndTriggers();
        if (who == P0) Assert.Empty(game.State.Stack);
        game.TapsForManaByHand = [];
        var pool = game.State.Player(who).Pool;
        var made = $"{(color is { } c ? pool.Colored.GetValueOrDefault(c) : pool.Colorless)}/{pool.Total}";
        Settle(game);
        return made;
    }

    [Fact]
    public void Vorinclex_doubles_your_lands_and_holds_the_opponent_s()
    {
        var game = Open();
        var (own, tomb, rock) = (Put(game, "Savannah"), Put(game, "Ancient Tomb"), Put(game, "Sol Ring"));
        var (theirs, second) = (Put(game, "Savannah", P1), Put(game, "Plains", P1));
        foreach (var x in new[] { own, tomb, rock }) game.Emit(new Tapped(x));
        var it = Play(game, "Vorinclex, Voice of Hunger", "{6}{G}{G}");
        foreach (var x in new[] { own, tomb, rock }) game.Emit(new Untapped(x));
        Assert.Equal(("7/6", true), (PT(game, it), Has(game, it, "Trample")));
        Assert.Equal(("2/2", "3/3", "2/2"), (TapFor(game, own, Color.White), TapFor(game, tomb, null), TapFor(game, rock, null)));
        game.Untap(own);
        Assert.Equal("2/2", TapFor(game, own, Color.Green));
        Assert.Equal("1/1", TapFor(game, theirs, Color.Green));
        game.Tap(second);
        Turn(game, P1);
        Assert.Equal((true, false), (Tapped(game, theirs), Tapped(game, second)));
        Turn(game, P0);
        Assert.False(Tapped(game, own));
        Turn(game, P1);
        Assert.False(Tapped(game, theirs));
    }

    [Fact]
    public void Vorinclex_pays_twice_as_much_with_your_lands()
    {
        var game = Open();
        Put(game, "Vorinclex, Voice of Hunger");
        Put(game, "Forest");
        var bear = As(game, Held(game, Bear), null, "");
        Assert.Equal(Zone.Battlefield, In(game, bear));
        var land = Put(game, "Plains", P1);
        As(game, Held(game, Thing("Spell", "{W}", "Instant"), P1), null, "", by: P1);
        Turn(game, P1);
        Assert.True(Tapped(game, land));
    }

    [Fact]
    public void Stitchers_Graft_tires_its_bearer()
    {
        var game = Open("Mine");
        var mine = Mine(game);
        var it = Play(game, "Stitcher's Graft", "{1}");
        Pay(game, it, "{2}");
        Assert.Equal(("5/5", "Y"), (PT(game, mine), Alive(game, mine)));
        Fight(game, [mine]);
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Tapped(game, mine));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, "Y"), (Tapped(game, mine), Alive(game, mine)));
    }

    [Theory]
    [InlineData("equip", "N")]
    [InlineData("destroyed", "N")]
    [InlineData("stolen", "Y")]
    public void Stitchers_Graft_unattached_costs_the_creature_unless_another_controls_it(string how, string alive)
    {
        var game = Open("Next");
        var (mine, next) = (how == "stolen" ? Foe(game) : Mine(game), Mine(game, "Next"));
        var it = Put(game, "Stitcher's Graft");
        Wear(game, it, mine);
        Settle(game);
        if (how == "destroyed") Destroys(game, it);
        else Pay(game, it, "{2}");
        Assert.Equal((alive, how == "destroyed" ? "2/2" : "5/5"), (Alive(game, mine), PT(game, next)));
    }

    [Fact]
    public void Apes_of_Rath_rest_after_an_attack()
    {
        var game = Open();
        var it = Play(game, "Apes of Rath", "{2}{G}{G}");
        Fight(game, [it]);
        Assert.Equal((15, true), (Life(game, P1), Tapped(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Tapped(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData("Relic|Jace Beleren|Foe", 4, 2, 6, 4, 1)]
    [InlineData("", 2, 1, 3, 2, 1)]
    public void Deepglow_Skate_doubles_every_kind_of_counter_on_its_targets(string wants, int charge, int oil, int loyalty, int plus, int other)
    {
        var game = Open(wants, few: true);
        var (relic, jace, foe, mine) = (Put(game, Relic, P0), Put(game, "Jace Beleren"), Foe(game), Mine(game));
        Count(game, relic, "charge", 2); Count(game, relic, "oil", 1); Count(game, foe, "+1/+1", 2); Count(game, mine, "+1/+1", 1);
        Play(game, "Deepglow Skate", "{4}{U}");
        Assert.Equal((charge, oil, loyalty, plus, other), (Counters(game, relic, "charge"), Counters(game, relic, "oil"), Counters(game, jace, "loyalty"), Counters(game, foe), Counters(game, mine)));
    }

    [Fact]
    public void Kalonian_Hydra_doubles_the_counters_on_each_of_your_creatures()
    {
        var game = Open();
        var (mine, plain, foe, relic) = (Mine(game), Mine(game, "Plain"), Foe(game, power: 1, toughness: 1), Put(game, Relic, P0));
        foreach (var x in new[] { mine, foe, relic }) Count(game, x, "+1/+1", 1);
        var it = Play(game, "Kalonian Hydra", "{3}{G}{G}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Trample")));
        Fight(game, [it], (foe, it));
        Assert.Equal((8, 2, 0, 1, 14), (Counters(game, it), Counters(game, mine), Counters(game, plain), Counters(game, relic), Life(game, P1)));
    }

    [Fact]
    public void Hulk_doubles_the_counters_on_gammas_in_your_upkeep()
    {
        var game = Open();
        ObjectId[] all = [Mine(game, type: "Gamma"), Mine(game, "Bear"), Foe(game, type: "Gamma")];
        foreach (var x in all) Count(game, x, "+1/+1", 3);
        var it = Play(game, "Hulk, Strongest There Is", "{2}{G}{G}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Trample")));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(1, Counters(game, it));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal((2, 6, 3, 3), (Counters(game, it), Counters(game, all[0]), Counters(game, all[1]), Counters(game, all[2])));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 2)]
    public void Ornery_Tumblewagg_doubles_when_it_attacks_saddled(bool saddled, int counters)
    {
        var game = Open("Goal|Rider");
        var (goal, rider) = (Mine(game, "Goal"), Mine(game, "Rider"));
        game.Emit(new Tapped(goal));
        Count(game, goal, "+1/+1", 1);
        var it = Play(game, "Ornery Tumblewagg", "{2}{G}");
        OnlyAsASorcery(game, it, "", "saddle");
        if (saddled)
        {
            Pay(game, it, "", "saddle");
            Assert.True(Tapped(game, rider));
        }
        Combat(game, Step.BeginCombat, [it]);
        Assert.Equal(2, Counters(game, goal));
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((counters, 0), (Counters(game, goal), Counters(game, it)));
        game.Emit(new CombatEnded());
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(counters, Counters(game, goal));
    }

    [Fact]
    public void Hydras_Growth_doubles_the_counters_in_your_upkeep()
    {
        var game = Open("Mine");
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Count(game, other, "+1/+1", 1);
        Play(game, "Hydra's Growth", "{2}{G}");
        Assert.Equal(1, Counters(game, mine));
        Count(game, mine, "+1/+1", 2);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(3, Counters(game, mine));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal((6, 1), (Counters(game, mine), Counters(game, other)));
    }

    [Fact]
    public void Byrke_doubles_the_counters_of_each_attacker_that_has_any()
    {
        var game = Open("One|Byrke, Long Ear of the Law");
        var (one, two, home) = (Mine(game, "One"), Mine(game, "Two"), Mine(game, "Home"));
        Count(game, home, "+1/+1", 1);
        Foe(game);
        var it = Play(game, "Byrke, Long Ear of the Law", "{4}{G}{W}");
        Assert.Equal(("0-2 Byrke, Long Ear of the Law|Foe|Home|One|Two", 1, 1), (Assert.Single(Seen(game)), Counters(game, one), Counters(game, it)));
        Count(game, one, "+1/+1", 2);
        Declare(game, it, one, two);
        Assert.Equal((2, 6, 0, 1, false), (Counters(game, it), Counters(game, one), Counters(game, two), Counters(game, home), Tapped(game, it)));
    }

    [Fact]
    public void Aragorn_gives_attackers_first_strike_and_renown_and_doubles_the_renowned()
    {
        var game = Open();
        var (mine, home, foe) = (Mine(game), Mine(game, "Home"), Foe(game));
        var it = Play(game, "Aragorn, Hornburg Hero", "{1}{R}{G}{W}");
        Declare(game, mine, it);
        Assert.Equal([true, true, false, false], new[] { mine, it, home, foe }.Select(x => Has(game, x, "FirstStrike")));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat }) Combat(game, step, [mine, it]);
        game.Emit(new CombatEnded());
        Assert.Equal((1, 1, 0, false, 14), (Counters(game, mine), Counters(game, it), Counters(game, home), Has(game, mine, "FirstStrike"), Life(game, P1)));
        Count(game, mine, "+1/+1", 2);
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(3, Counters(game, mine));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [mine, home]);
        Assert.Equal((6, 1, 1), (Counters(game, mine), Counters(game, it), Counters(game, home)));
    }

    [Fact]
    public void Thrakkus_doubles_the_power_of_your_dragons_for_a_turn()
    {
        var game = Open();
        ObjectId[] all = [Mine(game, type: "Dragon", power: 4), Mine(game), Foe(game, type: "Dragon")];
        var it = Play(game, "Thrakkus the Butcher", "{3}{R}{G}");
        Fight(game, [all[1]]);
        Assert.Equal("4/2 2/2 2/2 3/4", PTs(game, [.. all, it]));
        Turn(game, P1);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(("8/2 2/2 2/2 6/4", true), (PTs(game, [.. all, it]), Has(game, it, "Trample")));
        Turn(game, P1);
        Assert.Equal("4/2 2/2 2/2 3/4", PTs(game, [.. all, it]));
    }

    [Fact]
    public void Zopandrel_doubles_your_creatures_at_each_combat()
    {
        var game = Open();
        ObjectId[] all = [Mine(game, power: 3), Mine(game, "Weak", -2, 2), Foe(game)];
        var it = Play(game, "Zopandrel, Hunger Dominus", "{5}{G}{G}");
        Assert.True(Has(game, it, "Reach"));
        Begin(game, Step.BeginCombat);
        Assert.Equal("6/4 -4/4 2/2 8/12", PTs(game, [.. all, it]));
        Turn(game, P1);
        Assert.Equal("3/2 -2/2 2/2 4/6", PTs(game, [.. all, it]));
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("6/4 -4/4 2/2 8/12", PTs(game, [.. all, it]));
    }

    [Theory]
    [InlineData("{G}{G}", 20)]
    [InlineData("{G}", 18)]
    [InlineData("", 16)]
    public void Zopandrel_becomes_indestructible_for_two_creatures(string mana, int life)
    {
        var game = Open("One|Two");
        var it = Put(game, "Zopandrel, Hunger Dominus");
        var one = Mine(game, "One");
        Foe(game);
        Assert.False(Offered(game, it, "{G}{G}"));
        var (two, spare) = (Mine(game, "Two"), Mine(game, "Spare"));
        Pay(game, it, mana, x: true);
        Assert.Equal(("NNYY", 1, life), (Alive(game, one, two, spare, it), Counters(game, it, "indestructible"), Life(game)));
        Destroys(game, it);
        Assert.Equal("Y", Alive(game, it));
    }

    [Fact]
    public void Mr_Orfeo_doubles_one_creature_s_power_whenever_you_attack()
    {
        var game = Open("Goal");
        var (goal, one, two, foe) = (Mine(game, "Goal", 3), Mine(game, "One"), Mine(game, "Two"), Foe(game));
        var it = Play(game, "Mr. Orfeo, the Boulder", "{1}{B}{R}{G}");
        Declare(game, one, two);
        Assert.Equal(("1-1 Foe|Goal|Mr. Orfeo, the Boulder|One|Two", "6/2 2/2 2/4"), (Assert.Single(Seen(game)), PTs(game, goal, one, it)));
        Turn(game, P1);
        Assert.Equal("3/2", PT(game, goal));
        Declare(game, foe);
        Assert.Single(Seen(game));
    }

    [Theory]
    [InlineData(true, 16, 0)]
    [InlineData(false, 20, 4)]
    public void Wolverine_doubles_attacking_mutants_and_strikes_past_his_blocker(bool past, int life, int damage)
    {
        var game = Open(yes: past);
        var (mutant, bear, foe, home) = (Mine(game, type: "Mutant", power: 0), Mine(game, power: 0), Foe(game, toughness: 9), Mine(game, type: "Mutant"));
        var it = Play(game, "Wolverine, Claws Out", "{3}{G}");
        Count(game, mutant, "+1/+1", 1);
        Declare(game, it, bear, mutant);
        Assert.Equal("4/5 0/2 2/3 2/2", PTs(game, it, bear, mutant, home));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat }) Combat(game, step, [it, bear, mutant], (foe, it));
        Assert.Equal((life - 2, damage), (Life(game, P1), Damage(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/5", PT(game, it));
    }

    [Fact]
    public void Maular_doubles_attackers_of_mana_value_seven_or_more()
    {
        var game = Open();
        var (seven, six, foe) = (Mine(game, "Seven", cost: "{6}{G}"), Mine(game, "Six", cost: "{5}{G}"), Foe(game, "Theirs", cost: "{7}"));
        var it = Play(game, "Maular, the Next Evolution", "{5}{G}{G}");
        Declare(game, it, six, seven);
        Assert.Equal("20/20 2/2 4/4", PTs(game, it, six, seven));
        Turn(game, P1);
        Assert.Equal("10/10 2/2 2/2", PTs(game, it, six, seven));
        Declare(game, foe);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Two_Handed_Axe_doubles_its_bearer_s_power_and_comes_after_its_adventure()
    {
        var game = Open("Mine");
        var (mine, other) = (Mine(game, power: 3), Mine(game, "Other"));
        var card = As(game, Held(game, Named("Two-Handed Axe // Sweeping Cleave")), "back", "{1}{R}");
        Assert.Equal((Zone.Exile, true), (In(game, card), Has(game, mine, "DoubleStrike")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Has(game, mine, "DoubleStrike"));
        As(game, card, null, "{2}{R}");
        Pay(game, card, "{1}{R}");
        Assert.Equal(mine, Bearer(game, card));
        Declare(game, other);
        Assert.Equal("3/2", PT(game, mine));
        game.Emit(new CombatEnded());
        Declare(game, mine);
        Assert.Equal("6/2 2/2", PTs(game, mine, other));
        Turn(game, P1);
        Assert.Equal("3/2", PT(game, mine));
    }

    [Theory]
    [InlineData("L", "3/3")]
    [InlineData("WWL", "12/12")]
    public void Okaun_doubles_for_each_flip_won_in_your_combat(string coins, string size)
    {
        var game = Open();
        var it = Play(game, "Okaun, Eye of Chaos", "{4}{R}");
        Turn(game, P1);
        Toss(game, "WWL");
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P0);
        Toss(game, coins);
        Begin(game, Step.BeginCombat);
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("W", "6/6")]
    [InlineData("L", "3/3")]
    public void Okaun_doubles_when_an_opponent_wins_a_flip(string coins, string size)
    {
        var game = Open(theirs: "Relic");
        var it = Put(game, "Okaun, Eye of Chaos");
        Settle(game);
        Put(game, Relic, P0);
        var digger = Put(game, "Goblin Archaeologist", P1);
        Toss(game, coins);
        Use(game, digger, by: P1);
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Okaun_heeds_no_flip_for_heads_or_tails()
    {
        var game = Open();
        var (it, giant) = (Put(game, "Okaun, Eye of Chaos"), Put(game, "Two-Headed Giant"));
        Settle(game);
        Toss(game, "LWW");
        Declare(game, giant);
        Assert.Equal((true, "3/3"), (Has(game, giant, "DoubleStrike"), PT(game, it)));
    }

    [Theory]
    [InlineData("P0", true, 1, 0)]
    [InlineData("P1", true, 0, 1)]
    [InlineData("P0", false, 0, 0)]
    public void Okaun_lets_a_player_find_Zndrsplt(string who, bool yes, int mine, int theirs)
    {
        var game = Open(who + "|Zndrsplt, Eye of Wisdom", yes: yes, theirs: "Zndrsplt, Eye of Wisdom");
        foreach (var player in new[] { P0, P1 }) Put(game, "Zndrsplt, Eye of Wisdom", player, Zone.Library);
        Play(game, "Okaun, Eye of Chaos", "{4}{R}");
        Assert.Equal((mine, theirs), Hands(game));
    }

    // ---- Drawing ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Curse_of_Obsession_draws_two_more_and_empties_the_hand_of_the_cursed()
    {
        var game = Open("P1");
        Hold(game, P0, "Keep"); Hold(game, P1, "Keep", "Trash");
        Play(game, "Curse of Obsession", "{4}{R}");
        Begin(game, Step.Draw, P0);
        Begin(game, Step.End, P0);
        Assert.Equal((1, 2), Hands(game));
        Begin(game, Step.Draw, P1);
        Assert.Equal((1, 4), Hands(game));
        Begin(game, Step.End, P1);
        Assert.Equal(((1, 0), 4), (Hands(game), Losses(game, P1)));
    }

    [Fact]
    public void Glenn_draws_as_many_cards_as_his_power()
    {
        var game = Open();
        var foe = Foe(game, power: 4);
        var it = Play(game, "Glenn, the Voice of Calm", "{1}{W}{U}");
        Count(game, it, "+1/+1", 2);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Fight(game, [it], (foe, it));
        Assert.Equal((3, 16), (Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void Watchful_Blisterzoa_draws_for_its_oil_as_it_dies(int more, int drawn)
    {
        var game = Open();
        var it = Play(game, "Watchful Blisterzoa", "{4}{U}{U}");
        Assert.Equal((1, "4/4", true), (Counters(game, it, "oil"), PT(game, it), Has(game, it, "Flying")));
        Count(game, it, "oil", more); Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal((drawn, 0), Hands(game));
    }

    [Fact]
    public void Inspired_Sphinx_draws_for_your_one_opponent_and_makes_thopters()
    {
        var game = Open();
        var it = Play(game, "Inspired Sphinx", "{5}{U}{U}");
        Assert.Equal(((1, 0), true), (Hands(game), Has(game, it, "Flying")));
        Pay(game, it, "{3}{U}");
        Assert.Equal(("1/1 Colorless Artifact Creature Thopter", true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Fact]
    public void Nessian_Boar_is_blocked_by_all_who_can_and_each_draws_its_controller_a_card()
    {
        var game = Open();
        ObjectId[] foes = [Foe(game), Foe(game, "Two"), Foe(game, "Tired")];
        game.Tap(foes[2]);
        var it = Play(game, "Nessian Boar", "{3}{G}{G}");
        Declare(game, it);
        Combat(game, Step.DeclareBlockers, [it]);
        Assert.Equal((0, 2), Hands(game));
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal((20, 4, "Y"), (Life(game, P1), Damage(game, it), Alive(game, foes[2])));
    }

    [Theory]
    [InlineData(true, 2, 0)]
    [InlineData(false, 1, 1)]
    public void Fate_Foretold_draws_as_it_enters_and_for_the_controller_of_its_dead_bearer(bool own, int mine, int theirs)
    {
        var game = Open("Goal");
        var goal = own ? Mine(game, "Goal") : Foe(game, "Goal");
        Play(game, "Fate Foretold", "{1}{U}");
        Assert.Equal((1, 0), Hands(game));
        Dies(game, goal);
        Assert.Equal((mine, theirs), Hands(game));
    }

    [Theory]
    [InlineData(4, 0, 1, 0)]
    [InlineData(4, 1, 0, 1)]
    [InlineData(3, 0, 0, 0)]
    public void Kavu_Lair_draws_for_the_controller_of_a_big_creature(int power, int whose, int mine, int theirs)
    {
        var game = Open();
        Play(game, "Kavu Lair", "{2}{G}");
        Arrives(game, Creature("Big", power, 9), new PlayerId(whose));
        Assert.Equal((mine, theirs), Hands(game));
    }

    [Fact]
    public void Master_of_the_Feast_feeds_the_opponent_in_your_upkeep()
    {
        var game = Open();
        var it = Play(game, "Master of the Feast", "{1}{B}{B}");
        Assert.Equal(("5/5 Black Creature Enchantment Demon", true), (Looks(game, it), Has(game, it, "Flying")));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((0, 0), Hands(game));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal((0, 1), Hands(game));
    }

    [Fact]
    public void Zenith_Chronicler_draws_for_the_others_at_each_first_multicolored_spell()
    {
        var game = Open();
        var (gold, plain) = (Thing("Gold", "{W}{U}", "Instant"), Thing("Plain", "{U}", "Instant"));
        Play(game, "Zenith Chronicler", "{2}");
        Cast(game, plain);
        Assert.Equal((0, 0), Hands(game));
        Cast(game, gold);
        Assert.Equal((0, 1), Hands(game));
        Cast(game, gold);
        Assert.Equal((0, 1), Hands(game));
        Cast(game, gold, P1);
        Assert.Equal((1, 1), Hands(game));
        Turn(game, P1);
        Cast(game, gold, P1);
        Cast(game, gold, P1);
        Assert.Equal((2, 1), Hands(game));
    }

    [Fact]
    public void Howling_Golem_draws_for_each_player_as_it_attacks_or_blocks()
    {
        var game = Open();
        var foe = Foe(game, power: 0);
        var it = Play(game, "Howling Golem", "{3}");
        Declare(game, it);
        Assert.Equal((1, 1), Hands(game));
        Combat(game, Step.DeclareBlockers, [it], (foe, it));
        Assert.Equal((1, 1), Hands(game));
        game.Emit(new CombatEnded());
        game.Untap(it);
        game.Emit(new StepBegan(Step.Main2, P0));
        Turn(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal((2, 2), Hands(game));
    }

    [Fact]
    public void Soaring_Show_Off_draws_for_each_player()
    {
        var game = Open();
        var it = Play(game, "Soaring Show-Off", "{2}{U}");
        Assert.Equal(((1, 1), true), (Hands(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("P0", 2, 0)]
    [InlineData("P1", 0, 2)]
    public void Saltwater_Stalwart_draws_for_a_player_for_any_damage_to_an_opponent(string who, int mine, int theirs)
    {
        var game = Open(who);
        var it = Play(game, "Saltwater Stalwart", "{3}{U}");
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal((0, 0), Hands(game));
        Hit(game, it, P1, 1, combat: false);
        Fight(game, [it]);
        Assert.Equal(((mine, theirs), "1-1 P0|P1"), (Hands(game), Seen(game)[0]));
    }

    [Fact]
    public void Null_Profusion_skips_your_draw_step_and_draws_for_every_card_you_play()
    {
        var game = Open();
        Play(game, "Null Profusion", "{4}{B}{B}");
        Assert.Equal(0, Hand(game));
        Cast(game, Trick);
        PlayLand(game, "Forest");
        Cast(game, Trick, P1);
        Assert.Equal((2, 0), Hands(game));
        Hold(game, P0, "A", "B", "C");
        game.PlayTurn(P1);
        Assert.Equal((5, 1), Hands(game));
        game.PlayTurn(P0);
        Assert.Equal((2, 1, 38), (Hand(game), Hand(game, P1), Library(game)));
    }

    [Fact]
    public void Generous_Patron_draws_for_each_creature_of_another_you_put_counters_on()
    {
        var game = Open("Foe|Two|Mine");
        var (foe, two, mine) = (Foe(game), Foe(game, "Two"), Mine(game));
        Play(game, "Generous Patron", "{2}{G}");
        Assert.Equal(("0-2 Foe|Mine|Two", "3/3 3/3 2/2", 2), (Assert.Single(Seen(game)), PTs(game, foe, two, mine), Hand(game)));
        Cast(game, "Scar");
        Assert.Equal(("2/2", 3), (PT(game, foe), Hand(game)));
        Dies(game, foe); Dies(game, two);
        Cast(game, "Battlegrowth");
        Assert.Equal(("3/3", 3), (PT(game, mine), Hand(game)));
    }

    [Fact]
    public void Generous_Patron_draws_nothing_for_an_opponent_s_own_counters()
    {
        var game = Open(theirs: "Foe");
        var foe = Foe(game);
        Put(game, "Generous Patron");
        Settle(game);
        var hand = Hand(game);
        Cast(game, "Battlegrowth", P1);
        Assert.Equal(1 + 1, Counters(game, foe));
        Assert.Equal(hand, Hand(game));
    }

    [Fact]
    public void Exemplar_of_Light_grows_with_your_life_and_draws_once_a_turn()
    {
        var game = Open("Exemplar of Light");
        var it = Play(game, "Exemplar of Light", "{2}{W}{W}");
        Gains(game, 3, P1);
        Assert.Equal((0, 0, true), (Counters(game, it), Hand(game), Has(game, it, "Flying")));
        Gains(game, 3);
        Assert.Equal((1, 1), (Counters(game, it), Hand(game)));
        Gains(game, 1);
        Assert.Equal((2, 1), (Counters(game, it), Hand(game)));
        Turn(game, P1);
        Cast(game, "Battlegrowth");
        Assert.Equal((3, 2), (Counters(game, it), Hand(game)));
        Turn(game, P0);
        Cast(game, "Battlegrowth", P1);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Sharae_taps_stuns_and_draws_once_a_turn(bool tapped, int drawn)
    {
        var game = Open("Foe");
        var (foe, other, mine) = (Foe(game), Foe(game, "Other"), Mine(game));
        if (tapped) game.Tap(foe);
        Play(game, "Sharae of Numbing Depths", "{2}{W}{U}");
        Assert.Equal(("1-1 Foe|Other", true, 1, drawn), (Assert.Single(Seen(game)), Tapped(game, foe), Counters(game, foe, "stun"), Hand(game)));
        game.Tap(other, P0);
        Settle(game);
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Assert.Equal((true, 0, false), (Tapped(game, foe), Counters(game, foe, "stun"), Tapped(game, other)));
        game.Tap(other, P1);
        game.Tap(mine, P0);
        Settle(game);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Sharae_draws_for_a_creature_your_icy_manipulator_taps_but_not_for_an_attack()
    {
        var game = Open("Foe", yes: true);
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        game.Emit(new Tapped(foe));
        Play(game, "Sharae of Numbing Depths", "{2}{W}{U}");
        Assert.Equal(0, Hand(game));
        Turn(game, P1);
        Fight(game, [other]);
        Assert.Equal(0, Hand(game));
        game.Emit(new Untapped(foe));
        Pay(game, Put(game, "Icy Manipulator"), "{1}{T}");
        Assert.Equal((true, 1), (Tapped(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData("{4}{U}", "Instant", 2)]
    [InlineData("{3}{U}", "Creature", 1)]
    public void Up_the_Beanstalk_draws_as_it_enters_and_for_spells_of_five(string cost, string type, int drawn)
    {
        var game = Open();
        Play(game, "Up the Beanstalk", "{1}{G}");
        Assert.Equal(1, Hand(game));
        Cast(game, Thing("Spell", cost, "Instant"), P1);
        Assert.Equal(1, Hand(game));
        Cast(game, Thing("Spell", cost, type));
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(3, 1)]
    public void Up_the_Beanstalk_counts_the_x_chosen(int x, int drawn)
    {
        var game = Open("P1", number: x);
        Put(game, "Up the Beanstalk");
        Settle(game);
        Cast(game, "Blaze");
        Assert.Equal((drawn, 20 - x), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Surrak_cant_be_countered_and_draws_when_your_creatures_are_targeted()
    {
        var game = Open("Mine", theirs: "Surrak, Elusive Hunter|Test Bear|Mine");
        var mine = Mine(game);
        var it = Play(game, "Surrak, Elusive Hunter", "{2}{G}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(("Y", "4/3", true, 0), (Alive(game, it), PT(game, it), Has(game, it, "Trample"), Hand(game)));
        var bear = Cast(game, Bear, settle: false);
        Cast(game, "Essence Scatter", P1);
        Assert.Equal((Zone.Graveyard, 1), (In(game, bear), Hand(game)));
        Dies(game, it);
        Put(game, "Surrak, Elusive Hunter");
        Cast(game, "Giant Growth");
        Assert.Equal(("5/5", 1), (PT(game, mine), Hand(game)));
    }

    [Fact]
    public void Surrak_draws_for_an_opponent_s_ability_but_not_for_a_noncreature_spell()
    {
        var game = Open(theirs: "Trick|Mine");
        Mine(game);
        Put(game, "Surrak, Elusive Hunter");
        var icy = Put(game, "Icy Manipulator", P1);
        var trick = Cast(game, Trick, settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Graveyard, 0), (In(game, trick), Hand(game)));
        Use(game, icy, by: P1);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Stormchaser_Drake_draws_for_your_spells_alone()
    {
        var game = Open("Stormchaser Drake", theirs: "Stormchaser Drake");
        var it = Play(game, "Stormchaser Drake", "{1}{U}");
        Cast(game, "Giant Growth", P1);
        Pay(game, Put(game, "Icy Manipulator"), "{1}{T}");
        Assert.Equal((0, true, true), (Hand(game), Tapped(game, it), Has(game, it, "Flying")));
        Cast(game, "Giant Growth", settle: false);
        Respond(game);
        Assert.Equal((1, 1), (Hand(game), game.State.Stack.Count));
    }

    [Fact]
    public void Cloaked_Cadet_trains_and_draws_once_a_turn_for_counters_on_humans()
    {
        var game = Open("Human|Cloaked Cadet|Bear");
        var (strong, human, foe) = (Mine(game, "Bear", 3), Mine(game, "Human", type: "Human"), Foe(game, type: "Human"));
        var it = Play(game, "Cloaked Cadet", "{4}{G}");
        Count(game, foe, "+1/+1", 1);
        Count(game, strong, "+1/+1", 1);
        Assert.Equal(0, Hand(game));
        Cast(game, "Travel Preparations");
        Assert.Equal((1, 1, 1), (Counters(game, human), Counters(game, it), Hand(game)));
        Turn(game, P1);
        Turn(game, P0);
        Declare(game, it, human);
        Assert.Equal((1, 1), (Counters(game, it), Hand(game)));
        game.Emit(new CombatEnded());
        game.Untap(it);
        Declare(game, it, strong);
        Assert.Equal((2, 2), (Counters(game, it), Hand(game)));
        Count(game, human, "+1/+1", 1);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Dusk_Legion_Duelist_draws_once_a_turn_for_its_counters()
    {
        var game = Open("Dusk Legion Duelist");
        var (mine, it) = (Mine(game), Play(game, "Dusk Legion Duelist", "{1}{W}"));
        Count(game, mine, "+1/+1", 1);
        Count(game, it, "-1/-1", 1);
        Assert.Equal((0, true), (Hand(game), Has(game, it, "Vigilance")));
        Count(game, it, "+1/+1", 2);
        Assert.Equal(1, Hand(game));
        Count(game, it, "+1/+1", 2);
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Count(game, it, "+1/+1", 1);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Kindred_Discovery_draws_as_your_creatures_of_the_type_enter_or_attack()
    {
        var game = Open(says: "Goblin");
        var early = Mine(game, type: "Goblin");
        Play(game, "Kindred Discovery", "{3}{U}{U}");
        Arrives(game, Bear);
        Arrives(game, Creature("Theirs", type: "Goblin"), P1);
        Assert.Equal(0, Hand(game));
        var late = Arrives(game, Creature("Late", type: "Goblin"));
        Assert.Equal(1, Hand(game));
        Declare(game, early, late, game.Find("Test Bear").Id);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Attuma_leads_merfolk_and_draws_once_for_their_attack()
    {
        var game = Open();
        ObjectId[] all = [Mine(game, "One", type: "Merfolk"), Mine(game, "Two", type: "Merfolk"), Mine(game), Foe(game, type: "Merfolk")];
        var it = Play(game, "Attuma, Atlantean Warlord", "{2}{U}{U}");
        Assert.Equal("3/3 3/3 2/2 2/2 3/4", PTs(game, [.. all, it]));
        Declare(game, all[2]);
        Assert.Equal(0, Hand(game));
        game.Emit(new CombatEnded());
        Declare(game, all[0], all[1]);
        Assert.Equal((1, 0), Hands(game));
        Turn(game, P1);
        Declare(game, all[3]);
        Assert.Equal((1, 0), Hands(game));
    }

    [Theory]
    [InlineData(0, 19, 1)]
    [InlineData(2, 18, 0)]
    public void Eternal_of_Harsh_Truths_draws_unblocked_and_afflicts_blocked(int blockers, int life, int drawn)
    {
        var game = Open();
        ObjectId[] foes = [Foe(game), Foe(game, "Two")];
        var it = Play(game, "Eternal of Harsh Truths", "{2}{U}");
        Fight(game, [it], [.. foes.Take(blockers).Select(x => (x, it))]);
        Assert.Equal((life, drawn), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, 2, 1)]
    [InlineData(true, 0, 0)]
    [InlineData(false, 2, 0)]
    public void Sokka_draws_when_he_attacks_with_another(bool he, int others, int drawn)
    {
        var game = Open();
        ObjectId[] mine = [Mine(game), Mine(game, "Two")];
        var it = Play(game, "Sokka, Lateral Strategist", "{1}{W}{U}");
        Declare(game, [.. he ? [it] : Array.Empty<ObjectId>(), .. mine.Take(others)]);
        Assert.Equal((drawn, false), (Hand(game), Tapped(game, it)));
    }

    [Theory]
    [InlineData("{1}{W}{W}", true)]
    [InlineData("{1}{U}{U}", true)]
    [InlineData("{2}{W}", false)]
    public void Sokka_costs_white_or_blue(string mana, bool enough)
    {
        var game = Open();
        Assert.Equal(enough, Way(game, Held(game, Named("Sokka, Lateral Strategist")), null, mana) is not null);
    }

    [Theory]
    [InlineData(2, 1, 0)]
    [InlineData(0, 0, 1)]
    public void Slith_Strider_draws_blocked_and_grows_unblocked(int blockers, int drawn, int counters)
    {
        var game = Open();
        ObjectId[] foes = [Foe(game, power: 0), Foe(game, "Two", 0)];
        var it = Play(game, "Slith Strider", "{1}{U}{U}");
        Fight(game, [it], [.. foes.Take(blockers).Select(x => (x, it))]);
        Assert.Equal((drawn, counters), (Hand(game), Counters(game, it)));
    }

    [Fact]
    public void Betrayal_draws_whenever_the_opponent_s_creature_becomes_tapped()
    {
        var game = Open();
        var (foe, other, mine) = (Foe(game), Foe(game, "Other"), Mine(game));
        var it = Play(game, "Betrayal", "{U}");
        Assert.Equal("1-1 Foe|Other", Assert.Single(Seen(game)));
        var host = Bearer(game, it).Value;
        Taps(game, host == foe ? other : foe);
        Taps(game, mine);
        Assert.Equal((0, 0), Hands(game));
        Turn(game, P1);
        Fight(game, [host]);
        Assert.Equal((1, 0), Hands(game));
        game.Emit(new ControlChanged(host, P0));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("{4}{U}", 20)]
    [InlineData("{4}", 18)]
    public void Aetherblade_Agent_becomes_Gitaxian_Mindstinger_who_draws(string mana, int life)
    {
        var game = Open();
        var it = Play(game, "Aetherblade Agent // Gitaxian Mindstinger", "{1}{B}");
        Assert.Equal(("1/1 Black Creature Human Rogue", true), (Looks(game, it), Has(game, it, "Deathtouch")));
        Fight(game, [it]);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.Main2);
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, mana));
        Begin(game, Step.Main1);
        Pay(game, it, mana, x: true);
        Assert.Equal((true, "3/3", "Creature Phyrexian Rogue", 2, life), (Has(game, it, "Deathtouch"), PT(game, it), string.Join(" ", Looks(game, it).Split(' ')[^3..]), Now(game, it).Colors.Count, Life(game)));
        game.Untap(it);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Fight(game, [it]);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Keeper_of_Fables_draws_once_for_all_nonhumans_that_hit()
    {
        var game = Open();
        ObjectId[] all = [Mine(game), Mine(game, "Two"), Mine(game, "Human", type: "Human")];
        Play(game, "Keeper of Fables", "{3}{G}{G}");
        Fight(game, [all[2]]);
        Hit(game, all[0], P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, all);
        Assert.Equal((1, 0), Hands(game));
    }

    [Fact]
    public void Mu_Yanling_makes_a_flying_vehicle_and_draws_once_for_fliers_that_hit()
    {
        var game = Open("Mine");
        var (mine, magpie, other) = (Mine(game), Put(game, "Serum Raker"), Put(game, "Serum Raker"));
        Play(game, "Mu Yanling, Wind Rider", "{2}{U}{U}");
        var car = Tokens(game).Single().Id;
        Assert.Equal(("Colorless Artifact Vehicle", true, 3, 2), (Looks(game, car), Has(game, car, "Flying"), game.State.Object(car).Card.Power, game.State.Object(car).Card.Toughness));
        Fight(game, [mine]);
        Assert.Equal(0, Hand(game));
        Turn(game, P1);
        Turn(game, P0);
        Pay(game, car, "", "crew");
        Assert.Equal(("3/2 Colorless Artifact Creature Vehicle", true), (Looks(game, car), Tapped(game, mine)));
        Fight(game, [car, magpie, other]);
        Assert.Equal((1, 20 - 2 - 9), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Haliya_strengthens_and_draws_once_for_the_strengthened_that_hit()
    {
        var game = Open("Mine");
        var (mine, plain, foe) = (Mine(game), Mine(game, "Plain"), Foe(game));
        var it = Play(game, "Haliya, Ascendant Cadet", "{2}{G}{W}{W}");
        Assert.Equal(("1-1 Haliya, Ascendant Cadet|Mine|Plain", 1), (Assert.Single(Seen(game)), Counters(game, mine)));
        Fight(game, [plain]);
        Assert.Equal(0, Hand(game));
        Count(game, it, "+1/+1", 1);
        Fight(game, [it, mine]);
        Assert.Equal((2, 1), (Counters(game, mine), Hand(game)));
    }

    [Fact]
    public void Lyna_lends_shadow_and_draws_for_each_shadow_that_hits()
    {
        var game = Open("Mine");
        var (mine, bear, foe) = (Mine(game), Mine(game, "Bear"), Foe(game));
        var it = Play(game, "Lyna, Veil of Vengeance", "{W}{U}{B}");
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}");
        Assert.Equal(("1-1 Bear|Foe|Mine", 1, true, true), (Seen(game)[^1], Counters(game, mine, "shadow"), Has(game, mine, "Shadow"), Has(game, it, "Shadow")));
        Fight(game, [it, mine, bear], (foe, mine));
        Assert.Equal((2, 14), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Ray_Fillet_evolves_and_draws_for_each_creature_with_a_counter_that_hits()
    {
        var game = Open();
        var (mine, plain) = (Mine(game), Mine(game, "Plain"));
        var it = Play(game, "Ray Fillet, Wave Warrior", "{2}{U}");
        Arrives(game, Creature("Small", 0, 1));
        Arrives(game, Creature("Theirs", 5, 5), P1);
        Assert.Equal((0, true), (Counters(game, it), Has(game, it, "Flying")));
        Arrives(game, Creature("Tall", 0, 3));
        Assert.Equal("1/3", PT(game, it));
        Count(game, mine, "oil", 1);
        Fight(game, [it, mine, plain]);
        Assert.Equal((2, 15), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Thieving_Magpie_draws_for_any_damage_to_an_opponent()
    {
        var game = Open();
        var foe = Foe(game);
        var it = Play(game, "Thieving Magpie", "{2}{U}{U}");
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Hit(game, it, P1, 1, combat: false);
        Fight(game, [it], (foe, it));
        Assert.Equal((2, 18), (Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void A_Good_Day_to_Die_draws_you_a_card_if_the_creature_dies_that_turn(bool now, int drawn)
    {
        var game = Open("Foe");
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Play(game, "A Good Day to Die", "{B}");
        Assert.Equal("4/2", PT(game, foe));
        Dies(game, other);
        Assert.Equal((0, 0), Hands(game));
        if (!now)
        {
            Turn(game, P1);
            Assert.Equal("2/2", PT(game, foe));
        }
        Dies(game, foe);
        Assert.Equal((drawn, 0), Hands(game));
    }

    [Fact]
    public void Thopter_Shop_makes_thopters_and_draws_once_a_turn_for_their_deaths()
    {
        var game = Open();
        var golem = Thing("Golem", "{2}", "Artifact", "Creature");
        var it = Play(game, "Thopter Shop", "{3}");
        Dies(game, Mine(game)); Dies(game, Put(game, Relic, P0)); Dies(game, Put(game, golem, P1));
        Assert.Equal(0, Hand(game));
        Pay(game, it, "{2}{W}{T}");
        Assert.Equal(("1/1 Colorless Artifact Creature Thopter", true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
        var second = Put(game, golem, P0);
        game.MoveToZone(Tokens(game)[0].Id, Zone.Graveyard);
        Dies(game, second);
        Assert.Equal(1, Hand(game));
        Dies(game, Put(game, golem, P0));
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Dies(game, Put(game, golem, P0));
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("alone", 0)]
    [InlineData("other", 1)]
    [InlineData("both", 1)]
    public void Morbid_Opportunist_draws_once_a_turn_for_other_creatures_that_die(string who, int drawn)
    {
        var game = Open();
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Morbid Opportunist", "{2}{B}");
        if (who == "both") game.Emit(new CountersChanged(foe, "-1/-1", 2));
        if (who == "both") game.Emit(new CountersChanged(it, "-1/-1", 3));
        if (who == "alone") Dies(game, it);
        if (who == "other") Dies(game, foe);
        Settle(game);
        Assert.Equal((drawn, 0), Hands(game));
        if (who != "other") return;
        Dies(game, mine);
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Dies(game, Mine(game));
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Daryl_gives_the_opponent_walkers_shoots_them_and_draws()
    {
        var game = Open("Walker");
        var it = Play(game, "Daryl, Hunter of Walkers", "{2}{R}{G}");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Tokens(game, P1));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal(("2/2 Black Creature Zombie; 2/2 Black Creature Zombie; 2/2 Black Creature Zombie", ""), (Made(game, P1), Made(game)));
        Assert.Equal("Walker", Tokens(game, P1)[0].Card.Name);
        Begin(game, Step.Main1);
        Pay(game, it, "{T}");
        Assert.Equal((2, 1), (Tokens(game, P1).Count, Hand(game)));
        Dies(game, Foe(game));
        Dies(game, Mine(game, type: "Zombie"));
        Assert.Equal((1, 0), Hands(game));
    }

    // ---- Of the same kind as what was mended --------------------------------------------------------------------------

    [Theory]
    [InlineData("Grafted Wargear")]
    [InlineData("Grafted Exoskeleton")]
    [InlineData("Captain's Hook")]
    public void Equipment_that_goes_takes_its_bearer_along(string name)
    {
        var game = Open();
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var it = Put(game, name);
        Wear(game, it, mine);
        Settle(game);
        Assert.Equal("YY", Alive(game, mine, other));
        Destroys(game, it);
        Assert.Equal("NY", Alive(game, mine, other));
    }

    [Theory]
    [InlineData("Savannah", "GW")]
    [InlineData("Adarkar Wastes", "WU")]
    [InlineData("Ancient Tomb", "")]
    public void Exotic_Orchard_knows_what_an_opponent_s_land_makes_beside_hurting_them(string land, string colors)
    {
        var game = Open();
        Put(game, land, P1);
        Assert.Equal(string.Concat(colors.Order()), TapsFor(game, Put(game, "Exotic Orchard")));
    }

    [Theory]
    [InlineData(Color.White, "2/2")]
    [InlineData(Color.Blue, "2/2")]
    [InlineData(null, "2/2")]
    public void Mana_Flare_adds_what_the_land_did_produce(Color? color, string made)
    {
        var game = Open();
        Put(game, "Mana Flare");
        Assert.Equal(made, TapFor(game, Put(game, "Adarkar Wastes"), color));
    }

    [Theory]
    [InlineData(false, "L", "NY", 0)]
    [InlineData(true, "LL", "YY", 2)]
    public void Rakdos_s_coins_come_up_heads_with_Edgar(bool edgar, string coins, string alive, int lucky)
    {
        var game = Open();
        if (edgar) Put(game, "Edgar, King of Figaro");
        var (luck, foe) = (Put(game, "Chance Encounter"), Foe(game));
        Settle(game);
        Toss(game, coins);
        var rakdos = Enter(game, "Rakdos, the Showstopper");
        Assert.Equal((alive, lucky), (Alive(game, foe, rakdos), Counters(game, luck, "luck")));
    }

    [Theory]
    [InlineData("W", 21, 19, 1)]
    [InlineData("L", 19, 21, 0)]
    public void Game_of_Chaos_is_won_or_lost(string coin, int mine, int theirs, int lucky)
    {
        var game = Open("P1", yes: false, theyDo: false);
        var luck = Put(game, "Chance Encounter");
        Toss(game, coin);
        Cast(game, "Game of Chaos");
        Assert.Equal(((mine, theirs), lucky), (Lives(game), Counters(game, luck, "luck")));
    }

    [Fact]
    public void Ral_Zarek_s_five_coins_are_all_won_with_Edgar()
    {
        var game = Open();
        Put(game, "Edgar, King of Figaro");
        var (luck, ral) = (Put(game, "Chance Encounter"), Put(game, "Ral Zarek"));
        Count(game, ral, "loyalty", 7);
        Toss(game, "LLLLL");
        Pay(game, ral, "", "flip five coins");
        Assert.Equal((5, 5), (Counters(game, luck, "luck"), game.ExtraTurns.Count));
    }

    [Fact]
    public void Ral_Zarek_s_five_coins_are_won_by_nobody()
    {
        var game = Open();
        var (luck, ral) = (Put(game, "Chance Encounter"), Put(game, "Ral Zarek"));
        Count(game, ral, "loyalty", 7);
        Toss(game, "WWWWL");
        Pay(game, ral, "", "flip five coins");
        Assert.Equal((0, 4), (Counters(game, luck, "luck"), game.ExtraTurns.Count));
    }

    [Theory]
    [InlineData("Wurmskin Forger", 4, 2)]
    [InlineData("Deepglow Skate", 2, 2)]
    [InlineData("Steady Progress", 2, 3)]
    public void Generous_Patron_draws_for_counters_distributed_doubled_and_proliferated(string name, int counters, int drawn)
    {
        var game = Open("Foe", few: true);
        var foe = Foe(game);
        Enter(game, "Generous Patron");
        Assert.Equal((1, 1), (Counters(game, foe), Hand(game)));
        Cast(game, name);
        Assert.Equal((counters, drawn), (Counters(game, foe), Hand(game)));
    }

    [Fact]
    public void Minas_Morgul_lends_shadow_by_its_counter()
    {
        var game = Open("Mine");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, Put(game, "Minas Morgul, Dark Fortress"), "{3}{B}{T}", "shadow counter");
        Assert.Equal((true, "2/2 Green Creature Bear Wraith"), (Has(game, mine, "Shadow"), Looks(game, mine)));
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
    }
}
