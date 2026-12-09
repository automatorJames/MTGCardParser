using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy: override batch 165 — choosing, adding and moving counters: a counter chosen
/// among those on a permanent and another of its kind, each kind among your creatures put on new tokens, counters
/// doubled on creatures (ordered by whoever is affected, 616.1), lands that entered this turn counted, the greatest
/// number of creatures a player controls, a lesson's additional counter, and counters and equipment passed on as a
/// creature is sacrificed — and, found on the way, +1/+1 and -1/-1 counters cancelling out (704.5q), and the engine's
/// own marks (a class's level) neither proliferated nor added to.
/// </summary>
public sealed class EngineRoundTwoHundredSeventyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        /// <summary>The option a "choose one" takes where it's offered (a counter kind, a replacement's card); otherwise the first.</summary>
        public string Pick { get; set; }

        /// <summary>The objects a target choice takes first, where they're offered.</summary>
        public HashSet<ObjectId> Prefer { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsObject && Prefer.Contains(x.Object.Value) ? -1 : x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(Math.Max(0, one.Options.IndexOf(Pick))),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static void Activate(Game game, ObjectId source) =>
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static int Counters(Game game, ObjectId id, string kind) => game.State.Object(id).CountersOf(kind);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    // --- Choosing a counter --------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("flying", 1, 2)]
    [InlineData("+1/+1", 2, 1)]
    public void IchormoonGauntletAddsAnotherCounterOfTheChosenKind(string chosen, int plusOnes, int flyings)
    {
        var agent = new EagerAgent { Pick = chosen };
        var game = Started(agent);
        Put(game, Cards.Named("Ichormoon Gauntlet"), 0);
        var bear = Put(game, Bear(), 0);
        agent.Prefer.Add(bear);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        game.Emit(new CountersChanged(bear, "flying", 1));
        Flush(game);

        CastOnly(game, Cards.Named("Divination"));
        Settle(game);

        Assert.Equal(plusOnes, Counters(game, bear, "+1/+1"));
        Assert.Equal(flyings, Counters(game, bear, "flying"));
        Assert.True(Traits(game, bear).HasKeyword("Flying"));
    }

    [Fact]
    public void IchormoonGauntletDoesNothingToAPermanentWithNoCounters()
    {
        var agent = new EagerAgent { Pick = "+1/+1" };
        var game = Started(agent);
        Put(game, Cards.Named("Ichormoon Gauntlet"), 0);
        var bear = Put(game, Bear(), 0);
        agent.Prefer.Add(bear);
        Flush(game);

        CastOnly(game, Cards.Named("Divination"));
        Settle(game);

        Assert.Empty(game.State.Object(bear).CounterMap);
    }

    [Fact]
    public void IchormoonGauntletsChosenCounterGoesThroughHardenedScales()
    {
        var agent = new EagerAgent { Pick = "+1/+1" };
        var game = Started(agent);
        Put(game, Cards.Named("Ichormoon Gauntlet"), 0);
        Put(game, Cards.Named("Hardened Scales"), 0);
        var bear = Put(game, Bear(), 0);
        agent.Prefer.Add(bear);
        game.Emit(new CountersChanged(bear, "first strike", 1));
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Assert.Equal(2, Counters(game, bear, "+1/+1"));
        Flush(game);

        CastOnly(game, Cards.Named("Divination"));
        Settle(game);

        Assert.Equal(4, Counters(game, bear, "+1/+1"));
        Assert.Equal(1, Counters(game, bear, "first strike"));
        Assert.True(Traits(game, bear).HasKeyword("FirstStrike"));
    }

    [Fact]
    public void AnimationModuleGivesAPlayerAnotherPoisonCounter()
    {
        var game = Started();
        var module = Put(game, Cards.Named("Animation Module"), 0);
        game.Emit(new PoisonChanged(P1, 2));
        Flush(game);

        Activate(game, module);
        Settle(game);

        Assert.Equal(3, game.State.Player(P1).Poison);
    }

    // --- Each kind among your creatures --------------------------------------------------------------------------------

    [Fact]
    public void ExoticPetsPutsACounterOfEachKindAmongYourCreaturesOnTheFish()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var other = Put(game, Bear("Other Bear"), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        game.Emit(new CountersChanged(other, "+1/+1", 1));
        game.Emit(new CountersChanged(other, "flying", 1));
        var theirs = Put(game, Bear("Their Bear"), 1);
        game.Emit(new CountersChanged(theirs, "deathtouch", 1));
        Flush(game);

        CastOnly(game, Cards.Named("Exotic Pets"));
        Settle(game);

        var fish = game.State.Battlefield.Where(x => x.Card.Subtypes.Contains("Fish")).ToList();
        Assert.Equal(2, fish.Count);
        // One +1/+1 and one flying between them; none of the opponent's deathtouch.
        Assert.Equal(1, fish.Sum(x => x.CountersOf("+1/+1")));
        Assert.Equal(1, fish.Sum(x => x.CountersOf("flying")));
        Assert.Equal(0, fish.Sum(x => x.CountersOf("deathtouch")));
    }

    [Fact]
    public void ExoticPetsFishGetNoCountersWithNoneAmongYourCreatures()
    {
        var game = Started();
        Put(game, Bear(), 0);
        Flush(game);

        CastOnly(game, Cards.Named("Exotic Pets"));
        Settle(game);

        var fish = game.State.Battlefield.Where(x => x.Card.Subtypes.Contains("Fish")).ToList();
        Assert.Equal(2, fish.Count);
        Assert.All(fish, x => Assert.Empty(x.CounterMap));
    }

    // --- Doubling, ordered by whoever is affected -----------------------------------------------------------------------

    [Theory]
    [InlineData(null, 4)]
    [InlineData("Loading Zone", 3)]
    public void LoadingZoneAndHardenedScalesApplyInTheOrderTheCreaturesControllerChooses(string first, int expected)
    {
        var game = Started(new EagerAgent { Pick = first });
        Put(game, Cards.Named("Loading Zone"), 0);
        Put(game, Cards.Named("Hardened Scales"), 0);
        var bear = Put(game, Bear(), 0);

        game.Emit(new CountersChanged(bear, "+1/+1", 1));

        Assert.Equal(expected, Counters(game, bear, "+1/+1"));
    }

    [Fact]
    public void LoadingZoneDoublesAnyKindOnYourCreaturesOnly()
    {
        var game = Started();
        Put(game, Cards.Named("Loading Zone"), 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear("Their Bear"), 1);
        var gauntlet = Put(game, Cards.Named("Ichormoon Gauntlet"), 0);

        game.Emit(new CountersChanged(bear, "flying", 1));
        game.Emit(new CountersChanged(theirs, "+1/+1", 1));
        game.Emit(new CountersChanged(gauntlet, "charge", 1));

        Assert.Equal(2, Counters(game, bear, "flying"));
        Assert.Equal(1, Counters(game, theirs, "+1/+1"));
        Assert.Equal(1, Counters(game, gauntlet, "charge"));
    }

    // --- 704.5q: +1/+1 and -1/-1 counters cancel out --------------------------------------------------------------------

    [Fact]
    public void PlusOneAndMinusOneCountersCancelOut()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));

        game.Emit(new CountersChanged(bear, "-1/-1", 3));
        game.CheckStateAndTriggers();

        Assert.Equal(0, Counters(game, bear, "+1/+1"));
        Assert.Equal(1, Counters(game, bear, "-1/-1"));
        Assert.Equal(1, Traits(game, bear).Power);
    }

    [Fact]
    public void APersistedCreatureGivenAPlusOneCounterPersistsAgain()
    {
        var game = Started();
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        game.Emit(new CountersChanged(finks, "-1/-1", 1));
        game.Emit(new CountersChanged(finks, "+1/+1", 1));
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Object(finks).CounterMap);

        game.MoveToZone(finks, Zone.Graveyard);
        Settle(game);

        var returned = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Kitchen Finks");
        Assert.Equal(1, returned.CountersOf("-1/-1"));
    }

    // --- Lands that entered this turn ----------------------------------------------------------------------------------

    [Fact]
    public void EmergentSequenceCountsEveryLandThatEnteredUnderYourControlThisTurn()
    {
        var game = Started();
        var wilds = Put(game, Cards.Named("Evolving Wilds"), 0);
        game.MoveToZone(wilds, Zone.Graveyard);
        Put(game, Cards.Basic("Plains"), 1);
        Flush(game);

        CastOnly(game, Cards.Named("Emergent Sequence"));
        Settle(game);

        var fractal = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Forest" && Traits(game, x.Id).IsCreature);
        // The wilds, since sacrificed, and the forest itself; not the opponent's plains.
        Assert.Equal(2, fractal.CountersOf("+1/+1"));
        Assert.Equal(2, Traits(game, fractal.Id).Power);
        Assert.Contains("Land", Traits(game, fractal.Id).Types);
    }

    [Fact]
    public void KinbindingCountsACreatureThatEnteredThisTurnAndHasSinceDied()
    {
        var game = Started();
        Put(game, Cards.Named("Kinbinding"), 0);
        var gone = Put(game, Bear("Gone Bear"), 0);
        game.MoveToZone(gone, Zone.Graveyard);
        var bear = Put(game, Bear(), 0);

        Assert.Equal(4, Traits(game, bear).Power);
    }

    // --- The greatest number of creatures a player controls --------------------------------------------------------------

    [Fact]
    public void InvestigatorsJournalEntersWithTheMostCreaturesAnyOnePlayerControls()
    {
        var game = Started();
        Put(game, Bear(), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Bear("Their Bear"), 1);

        var journal = Put(game, Cards.Named("Investigator's Journal"), 0);

        Assert.Equal(3, Counters(game, journal, "suspect"));
    }

    // --- A lesson's additional counter -----------------------------------------------------------------------------------

    [Theory]
    [InlineData("Earthbending Lesson", 6)]
    [InlineData("Shock", 1)]
    public void TophPutsAnAdditionalCounterOnTheEarthbentLandForALesson(string spell, int counters)
    {
        var game = Started();
        Put(game, Cards.Named("Toph, Hardheaded Teacher"), 0);
        var land = Put(game, Cards.Basic("Forest"), 0);
        Flush(game);

        CastOnly(game, Cards.Named(spell));
        Settle(game);

        // The lesson's own earthbend 4 on top of Toph's 1 and the additional 1.
        Assert.Equal(counters, Counters(game, land, "+1/+1"));
        Assert.True(Traits(game, land).IsCreature);
    }

    // --- Counters and equipment passed on ----------------------------------------------------------------------------------

    [Fact]
    public void ZackFairPassesItsCountersAndAnEquipmentToTheTarget()
    {
        var agent = new EagerAgent();
        var game = Started(agent);
        var zack = Put(game, Cards.Named("Zack Fair"), 0);
        game.Emit(new CountersChanged(zack, "flying", 1));
        var sword = Put(game, Cards.Named("Bonesplitter"), 0);
        game.Emit(new Attached(sword, zack));
        var bear = Put(game, Bear(), 0);
        agent.Prefer.Add(bear);
        Flush(game);

        Activate(game, zack);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(zack).Zone);
        Assert.Equal(1, Counters(game, bear, "+1/+1"));
        Assert.Equal(1, Counters(game, bear, "flying"));
        Assert.Equal(bear, game.State.Object(sword).AttachedTo);
        Assert.Equal(5, Traits(game, bear).Power);
        Assert.True(Traits(game, bear).HasKeyword("Indestructible"));
    }

    [Fact]
    public void ZackFairAttachesOnlyWhatWasAttachedToIt()
    {
        var agent = new EagerAgent();
        var game = Started(agent);
        var zack = Put(game, Cards.Named("Zack Fair"), 0);
        var sword = Put(game, Cards.Named("Bonesplitter"), 0);
        var bear = Put(game, Bear(), 0);
        agent.Prefer.Add(bear);
        Flush(game);

        Activate(game, zack);
        Settle(game);

        Assert.Equal(1, Counters(game, bear, "+1/+1"));
        Assert.Null(game.State.Object(sword).AttachedTo);
    }

    // --- The engine's own marks aren't counters ----------------------------------------------------------------------------

    [Fact]
    public void ProliferateDoesNotRaiseAClassLevel()
    {
        var game = Started();
        var druid = Put(game, Cards.Named("Druid Class"), 0);
        game.Emit(new CountersChanged(druid, "class-level", 1));
        var bear = Put(game, Bear(), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Put(game, Bear("Their Bear"), 1);
        Flush(game);

        CastOnly(game, Cards.Named("Grim Affliction"));
        Settle(game);

        Assert.Equal(1, Counters(game, druid, "class-level"));
        Assert.Equal(2, Counters(game, bear, "+1/+1"));
    }

    [Fact]
    public void PowerfulBrokerDoesNotRaiseAClassLevel()
    {
        var agent = new EagerAgent();
        var game = Started(agent);
        var druid = Put(game, Cards.Named("Druid Class"), 0);
        game.Emit(new CountersChanged(druid, "class-level", 1));
        agent.Prefer.Add(druid);
        var broker = Put(game, Cards.Named("Powerful Broker"), 0);

        Activate(game, broker);
        Settle(game);

        Assert.Equal(1, Counters(game, druid, "class-level"));
    }
}
