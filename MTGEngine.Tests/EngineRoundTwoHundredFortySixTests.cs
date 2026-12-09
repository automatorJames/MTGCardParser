using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty-six: override batch 141 — control changes. Exchanging control of a permanent and one
/// that shares a card type with it, a state trigger while a player other than the owner controls a permanent, "when you
/// gain control of this from another player", control going to the player with the lowest life (a choice where they're
/// tied), and control gained as part of a regeneration.
/// </summary>
public sealed class EngineRoundTwoHundredFortySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    /// <summary>Picks the preferred objects where they're offered (else as <see cref="EagerAgent"/>), the given option of a choice, and records what it was asked.</summary>
    sealed class PickingAgent(int option = 0, bool yes = true) : IDecisionMaker
    {
        readonly EagerAgent _eager = new(yes);
        public ObjectId[] Prefer { get; set; } = [];
        public List<ChooseTargets> Targets { get; } = [];
        public List<ChooseOne> Options { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
            {
                Targets.Add(targets);
                var preferred = targets.Candidates.Where(x => x.IsObject && Prefer.Contains(x.Object.Value)).Take(targets.Max).ToList();
                if (preferred.Count > 0)
                    return DecisionResponse.Of(preferred);
            }
            if (decision is ChooseOne one)
            {
                Options.Add(one);
                return new DecisionResponse(Math.Min(option, one.Options.Count - 1));
            }
            return _eager.Decide(state, decision);
        }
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null, int seed = 0)
    {
        var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30))], [first ?? new EagerAgent(), second ?? new EagerAgent(false)], seed: seed, handSize: 0, shuffle: false);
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

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static PlayerId Controller(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    /// <summary>Hands a permanent to a player, as an effect with no end would.</summary>
    static void Give(Game game, ObjectId id, PlayerId player) =>
        game.GainControl([id], player, null, new EffectContext(game, player, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

    static int Flips(Game game, int from, string result) =>
        game.Log.Skip(from).OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "flip" && x.Choice == result);

    // --- Daring Thief: exchange with a permanent that shares a card type --------------------------------------------------

    [Fact]
    public void DaringThiefExchangesItsControllersArtifactForAnOpponentsArtifact()
    {
        var agent = new PickingAgent();
        var game = Started(agent);
        var thief = Put(game, Cards.Named("Daring Thief"), 0);
        var stone = Put(game, Cards.Named("Mind Stone"), 0);
        var ring = Put(game, Cards.Named("Sol Ring"), 1);
        var bear = Put(game, Bear(), 1);
        agent.Prefer = [stone, ring];

        game.Emit(new Tapped(thief));
        game.Untap(thief);
        Settle(game);

        Assert.Equal(P1, Controller(game, stone));
        Assert.Equal(P0, Controller(game, ring));
        Assert.Equal(P0, Controller(game, thief));
        Assert.Equal(P1, Controller(game, bear));
    }

    [Fact]
    public void DaringThiefOffersOnlyPermanentsThatShareACardTypeWithTheFirstTarget()
    {
        var agent = new PickingAgent();
        var game = Started(agent);
        var thief = Put(game, Cards.Named("Daring Thief"), 0);
        var ring = Put(game, Cards.Named("Sol Ring"), 1);
        var bear = Put(game, Bear(), 1);
        agent.Prefer = [thief, ring, bear];

        game.Emit(new Tapped(thief));
        game.Untap(thief);
        Settle(game);

        // The second target is a creature (the thief is one); the artifact was never offered.
        var second = agent.Targets.Last();
        Assert.DoesNotContain(second.Candidates, x => x.IsObject && x.Object.Value == ring);
        Assert.Equal(P1, Controller(game, thief));
        Assert.Equal(P0, Controller(game, bear));
        Assert.Equal(P1, Controller(game, ring));
    }

    [Fact]
    public void DaringThiefExchangesNothingWhenDeclined()
    {
        var game = Started(new EagerAgent(yes: false));
        var thief = Put(game, Cards.Named("Daring Thief"), 0);
        var bear = Put(game, Bear(), 1);

        game.Emit(new Tapped(thief));
        game.Untap(thief);
        Settle(game);

        Assert.Equal(P0, Controller(game, thief));
        Assert.Equal(P1, Controller(game, bear));
    }

    // --- Bronze Bombshell: controlled by a player other than its owner ---------------------------------------------------

    [Fact]
    public void BronzeBombshellIsSacrificedAndDealsSevenToThePlayerWhoTookIt()
    {
        var game = Started();
        var bomb = Put(game, Cards.Named("Bronze Bombshell"), 1);

        Give(game, bomb, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bomb));
        Assert.Contains(bomb, game.State.Player(P1).Graveyard);
        Assert.Equal(13, Life(game, P0));
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void BronzeBombshellStaysWithItsOwner()
    {
        var game = Started();
        var bomb = Put(game, Cards.Named("Bronze Bombshell"), 1);

        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, bomb));
        Assert.Equal(P1, Controller(game, bomb));
        Assert.Empty(game.State.Stack);
        Assert.Equal(20, Life(game, P0));
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void BronzeBombshellBackWithItsOwnerBeforeTheTriggerResolvesIsNotSacrificed()
    {
        var game = Started();
        var bomb = Put(game, Cards.Named("Bronze Bombshell"), 1);

        Give(game, bomb, P0);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Give(game, bomb, P1);
        game.ResolveStack();
        game.CheckStateAndTriggers();

        Assert.Equal(Zone.Battlefield, Where(game, bomb));
        Assert.Equal(P1, Controller(game, bomb));
        Assert.Empty(game.State.Stack);
        Assert.Equal(20, Life(game, P0));
        Assert.Equal(20, Life(game, P1));
    }

    // --- Loxodon Peacekeeper: the player with the lowest life total -----------------------------------------------------

    [Fact]
    public void LoxodonPeacekeeperGoesToThePlayerWithTheLowestLife()
    {
        var agent = new PickingAgent();
        var game = Started(agent);
        var keeper = Put(game, Cards.Named("Loxodon Peacekeeper"), 0);
        game.ChangeLife(P1, -5, "test");

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(P1, Controller(game, keeper));
        Assert.Empty(agent.Options);
    }

    [Fact]
    public void LoxodonPeacekeeperStaysWhenItsControllerHasTheLowestLife()
    {
        var game = Started();
        var keeper = Put(game, Cards.Named("Loxodon Peacekeeper"), 0);
        game.ChangeLife(P0, -5, "test");

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(P0, Controller(game, keeper));
    }

    [Fact]
    public void LoxodonPeacekeeperGoesBackToItsOwnerWhenTheOwnerHasTheLowestLife()
    {
        var game = Started();
        var keeper = Put(game, Cards.Named("Loxodon Peacekeeper"), 0);
        Give(game, keeper, P1);
        game.ChangeLife(P0, -3, "test");

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(P0, Controller(game, keeper));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void LoxodonPeacekeeperGoesToTheTiedPlayerItsControllerChooses(int option, int chosen)
    {
        var agent = new PickingAgent(option: option);
        var game = Started(agent);
        var keeper = Put(game, Cards.Named("Loxodon Peacekeeper"), 0);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        var asked = Assert.Single(agent.Options);
        Assert.Equal(2, asked.Options.Count);
        Assert.Equal(new PlayerId(chosen), Controller(game, keeper));
    }

    [Fact]
    public void LoxodonPeacekeeperDoesNothingOnAnOpponentsUpkeep()
    {
        var game = Started();
        var keeper = Put(game, Cards.Named("Loxodon Peacekeeper"), 0);
        game.ChangeLife(P1, -5, "test");

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(P0, Controller(game, keeper));
    }

    // --- Risky Move: "when you gain control of this enchantment from another player" ------------------------------------

    [Fact]
    public void RiskyMoveTriggersForThePlayerWhoGainsItAndTheLostFlipHandsOverOnlyTheChosenCreature()
    {
        var outcomes = new HashSet<bool>();
        for (var seed = 1; seed <= 30; seed++)
        {
            var game = Started(seed: seed);
            var move = Put(game, Cards.Named("Risky Move"), 0);
            var bears = new[] { Put(game, Bear(), 1), Put(game, Bear("Other Bear"), 1) };
            var mine = Put(game, Bear("My Bear"), 0);
            var from = game.Log.Count;

            game.Emit(new StepBegan(Step.Upkeep, P1));
            Settle(game);

            Assert.Equal(P1, Controller(game, move));
            Assert.Equal(1, Flips(game, from, "won") + Flips(game, from, "lost"));
            var lost = Flips(game, from, "lost") == 1;
            Assert.Equal(lost ? 1 : 0, bears.Count(x => Controller(game, x) == P0));
            Assert.Equal(P0, Controller(game, mine));
            outcomes.Add(lost);
        }
        Assert.Equal(2, outcomes.Count);
    }

    [Fact]
    public void RiskyMoveDoesNotTriggerOnItsControllersOwnUpkeep()
    {
        var game = Started(seed: 3);
        var move = Put(game, Cards.Named("Risky Move"), 0);
        var mine = Put(game, Bear(), 0);
        var from = game.Log.Count;

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(P0, Controller(game, move));
        Assert.Equal(0, Flips(game, from, "won") + Flips(game, from, "lost"));
        Assert.Equal(P0, Controller(game, mine));
    }

    [Fact]
    public void RiskyMoveTriggersForItsOwnerGainingItBack()
    {
        var outcomes = new HashSet<bool>();
        for (var seed = 1; seed <= 30; seed++)
        {
            var game = Started(seed: seed);
            var move = Put(game, Cards.Named("Risky Move"), 0);
            Give(game, move, P1);
            Settle(game);
            var mine = Put(game, Bear("My Bear"), 0);
            var theirs = Put(game, Bear(), 1);
            var before = Controller(game, theirs);
            var from = game.Log.Count;

            game.Emit(new StepBegan(Step.Upkeep, P0));
            Settle(game);

            Assert.Equal(P0, Controller(game, move));
            var lost = Flips(game, from, "lost") == 1;
            Assert.Equal(1, Flips(game, from, "won") + Flips(game, from, "lost"));
            // The owner chose their own creature: on a lost flip it goes to the opponent.
            Assert.Equal(lost ? P1 : P0, Controller(game, mine));
            Assert.Equal(before, Controller(game, theirs));
            outcomes.Add(lost);
        }
        Assert.Equal(2, outcomes.Count);
    }

    // --- Infernal Denizen: "sacrifice two swamps. if you can't, …" ------------------------------------------------------

    static (Game Game, ObjectId Denizen, ObjectId Bear, ObjectId[] Swamps) Denizen(int swamps, IDecisionMaker opponent)
    {
        var game = Started(second: opponent);
        var denizen = Put(game, Cards.Named("Infernal Denizen"), 0);
        var bear = Put(game, Bear(), 0);
        var lands = Enumerable.Range(0, swamps).Select(_ => Put(game, Cards.Basic("Swamp"), 0)).ToArray();
        game.Emit(new StepBegan(Step.Upkeep, P0));
        return (game, denizen, bear, lands);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void InfernalDenizenWithTwoSwampsSacrificesThemAndKeepsEverything(int swamps)
    {
        var opponent = new PickingAgent();
        var (game, denizen, bear, lands) = Denizen(swamps, opponent);
        opponent.Prefer = [bear];

        Settle(game);

        Assert.Equal(2, lands.Count(x => Where(game, x) == Zone.Graveyard));
        Assert.False(game.State.Object(denizen).Tapped);
        Assert.Equal(P0, Controller(game, bear));
        Assert.Equal(P0, Controller(game, denizen));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void InfernalDenizenShortOfTwoSwampsIsTappedAndTheOpponentTakesTheCreatureTheyChoose(int swamps)
    {
        var opponent = new PickingAgent();
        var (game, denizen, bear, lands) = Denizen(swamps, opponent);
        opponent.Prefer = [bear];

        Settle(game);

        // The one swamp there is sacrificed all the same.
        Assert.All(lands, x => Assert.Equal(Zone.Graveyard, Where(game, x)));
        Assert.True(game.State.Object(denizen).Tapped);
        Assert.Equal(P1, Controller(game, bear));
        Assert.Equal(P0, Controller(game, denizen));

        // For as long as the Denizen remains: gone, the bear comes back.
        game.Destroy(denizen);
        game.CheckStateAndTriggers();
        Assert.Equal(P0, Controller(game, bear));
    }

    [Fact]
    public void InfernalDenizenShortOfSwampsGivesNothingAwayWhenTheOpponentDeclines()
    {
        var (game, denizen, bear, _) = Denizen(1, new EagerAgent(yes: false));

        Settle(game);

        Assert.True(game.State.Object(denizen).Tapped);
        Assert.Equal(P0, Controller(game, bear));
        Assert.Equal(P0, Controller(game, denizen));
    }

    // --- Debt of Loyalty: control gained as part of the regeneration ----------------------------------------------------

    [Fact]
    public void DebtOfLoyaltyTakesTheCreatureAsTheShieldIsUsed()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);
        Flush(game);
        CastOnly(game, Cards.Named("Debt of Loyalty"));
        Settle(game);
        Assert.Equal(P1, Controller(game, bear));

        game.Destroy(bear);

        // Not a trigger: the control change came with the regeneration.
        Assert.Empty(game.State.Stack);
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.True(game.State.Object(bear).Tapped);
        Assert.Equal(P0, Controller(game, bear));
    }

    [Fact]
    public void DebtOfLoyaltyTakesNothingIfTheCreatureIsNotDestroyed()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);
        Flush(game);
        CastOnly(game, Cards.Named("Debt of Loyalty"));
        Settle(game);

        Assert.Equal(P1, Controller(game, bear));
        Assert.Equal(1, game.State.Object(bear).CountersOf("regeneration-shield"));
    }

    [Fact]
    public void DebtOfLoyaltyTakesNothingIfTheCreatureCantBeRegenerated()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);
        Flush(game);
        CastOnly(game, Cards.Named("Debt of Loyalty"));
        Settle(game);

        game.Destroy(bear, cantBeRegenerated: true);
        game.CheckStateAndTriggers();

        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Contains(bear, game.State.Player(P1).Graveyard);
    }
}
