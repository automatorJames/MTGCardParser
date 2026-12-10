using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety-one (override batch 180):
/// Divine Intervention; The Three Seasons; Zuko, Conflicted;
/// Bumi, King of Three Trials; Terror of the Peaks; and Fasting.
/// </summary>
public sealed class EngineRoundTwoHundredNinetyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseOne, int> pick = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(pick is not null ? pick(one) : 0),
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
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Divine Intervention ----

    [Fact]
    public void DivineInterventionEndsGameInDrawWhenLastCounterRemoved()
    {
        var game = Started();
        var intervention = Put(game, Cards.Named("Divine Intervention"), 0);
        Assert.Equal(2, game.State.Object(intervention).CountersOf("intervention"));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.False(game.State.Over);
        Assert.Equal(1, game.State.Object(intervention).CountersOf("intervention"));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.True(game.State.Over);
        Assert.Null(game.State.Winner);
    }

    // ---- 2. The Three Seasons ----

    [Fact]
    public void TheThreeSeasonsChapterThreeShufflesThreeCardsFromEachGraveyardIntoLibraries()
    {
        var game = Started();
        var saga = Put(game, Cards.Named("The Three Seasons"), 0);
        game.Emit(new CountersChanged(saga, "lore", 1)); // now 2 lore counters
        Settle(game);

        var p0Cards = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard)).ToList();
        var p1Cards = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Plains"), 1, Zone.Graveyard)).ToList();
        var gy0Before = game.State.Player(P0).Graveyard.Count;

        game.Emit(new CountersChanged(saga, "lore", 1)); // chapter 3
        Settle(game);

        // 3 shuffled out of P0's graveyard, plus the Saga itself is sacrificed to P0's graveyard after chapter III.
        Assert.Equal(gy0Before - 3 + 1, game.State.Player(P0).Graveyard.Count);
        Assert.Equal(Zone.Graveyard, game.State.Object(saga).Zone);
        foreach (var id in p1Cards)
            Assert.Equal(Zone.Library, game.State.Object(id).Zone);
    }

    // ---- 3. Zuko, Conflicted ----

    [Fact]
    public void ZukoConflictedLosesTwoLifeAndChoosesUnchosenMode()
    {
        var game = Started();
        var zuko = Put(game, Cards.Named("Zuko, Conflicted"), 0);
        var handBefore = game.State.Player(P0).Hand.Count;

        // First trigger: loses 2 life and chooses mode 0 (draw a card).
        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);
        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(0, game.State.Object(zuko).CountersOf("+1/+1"));

        // Second trigger: mode 0 is spent, so chooses mode 1 (+1/+1 counter on Zuko) and loses 2 more life.
        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);
        Assert.Equal(16, game.State.Player(P0).Life);
        Assert.Equal(1, game.State.Object(zuko).CountersOf("+1/+1"));
    }

    // ---- 4. Bumi, King of Three Trials ----

    [Fact]
    public void BumiKingOfThreeTrialsChoosesUpToLessonCountModes()
    {
        var game = Started();
        Flush(game);
        var lesson = new CardDefinition("Study", ManaCost.Parse("{1}"), [], ["Sorcery"], ["Lesson"], null, null, null, [], [], []);
        Put(game, lesson, 0, Zone.Graveyard);
        var bumi = Put(game, Cards.Named("Bumi, King of Three Trials"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bumi), P0);
        Settle(game);

        // With 1 Lesson in graveyard, X = 1: chooses mode 0 (+3/+3 counters) and cannot choose a second mode.
        Assert.Equal(3, game.State.Object(bumi).CountersOf("+1/+1"));
    }

    // ---- 5. Terror of the Peaks ----

    [Fact]
    public void TerrorOfThePeaksChargesOpponentThreeLifeToTargetIt()
    {
        var game = Started(new EagerAgent(), new EagerAgent(yes: true));
        var terror = Put(game, Cards.Named("Terror of the Peaks"), 0);
        var killSpell = new CardDefinition("Slay", ManaCost.Parse("{B}"), [], ["Instant"], [], null, null, null,
            [new SpellAbility(new Destroy(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")]), Binding: "#1")))], [], [Color.Black]);
        var slay = Put(game, killSpell, 1, Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P1));
        Flush(game, 1);

        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == slay), P1);
        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(terror).Zone);
    }

    // ---- 6. Fasting ----

    [Fact]
    public void FastingOptionalSkipDrawStepGainsTwoLife()
    {
        var game = Started(new EagerAgent(yes: true), new EagerAgent(yes: false));
        var fasting = Put(game, Cards.Named("Fasting"), 0);
        var handBefore = game.State.Player(P0).Hand.Count;

        // Run a full turn for P0: Fasting skips draw step, gains 2 life, draws 0 cards, stays on battlefield.
        game.PlayTurn(P0);

        Assert.Equal(22, game.State.Player(P0).Life);
        Assert.Equal(handBefore, game.State.Player(P0).Hand.Count);
        Assert.Equal(Zone.Battlefield, game.State.Object(fasting).Zone);
    }
}
