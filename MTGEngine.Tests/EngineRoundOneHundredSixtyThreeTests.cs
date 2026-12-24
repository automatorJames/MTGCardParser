using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty-three: override batch 72 — different mana costs counted, +1/+1 counters counted
/// two ways, the spells cast this turn after the first, and hands revealed and discarded from both ways; and, found on the
/// way, "that token" in a trigger about an object read as that object rather than the token just made.
/// </summary>
public sealed class EngineRoundOneHundredSixtyThreeTests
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    // --- Counting ------------------------------------------------------------------------------------------------------

    [Fact]
    public void EmbodimentOfAgoniesCountsDifferentManaCosts()
    {
        // {1}{G} twice, {R}, {2}{B} and {B}{2} (the same cost), and a land: three different mana costs.
        var game = Started();
        Put(game, Bear(), 0, Zone.Graveyard);
        Put(game, Bear("Bear Two"), 0, Zone.Graveyard);
        Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1), 0, Zone.Graveyard);
        Put(game, Cards.Vanilla("Zombie", "{2}{B}", 2, 2), 0, Zone.Graveyard);
        Put(game, Cards.Vanilla("Zombie Two", "{B}{2}", 2, 2), 0, Zone.Graveyard);
        Put(game, Cards.Basic("Swamp"), 0, Zone.Graveyard);
        var embodiment = Put(game, Cards.Named("Embodiment of Agonies"), 0);

        Assert.Equal(3, game.State.Object(embodiment).CountersOf("+1/+1"));
    }

    [Fact]
    public void RumblingRuinBarsBlockersNoStrongerThanTheCountersCounted()
    {
        // Three +1/+1 counters on creatures you control: power 3 or less can't block.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 3));
        var small = Put(game, Cards.Vanilla("Small", "{2}", 3, 3), 1);
        var big = Put(game, Cards.Vanilla("Big", "{3}", 4, 4), 1);

        Put(game, Cards.Named("Rumbling Ruin"), 0);
        Settle(game);

        // (Which creatures those are is judged again as their power changes, against the same number: its ruling.)
        bool CantBlock(ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Cant("Block");
        Assert.Equal((true, false), (CantBlock(small), CantBlock(big)));
        game.Emit(new CountersChanged(small, "+1/+1", 1));
        game.Emit(new CountersChanged(big, "-1/-1", 1));
        Assert.Equal((false, true), (CantBlock(small), CantBlock(big)));
    }

    [Theory]
    [InlineData(3, 4)]
    [InlineData(1, 0)]
    public void OutlawStitcherPutsTwoCountersForEachSpellAfterTheFirst(int cast, int counters)
    {
        var game = Started();
        Flush(game);
        Flush(game);
        for (var i = 1; i < cast; i++)
        {
            CastOnly(game, Cards.Named("Shock"));
            Settle(game);
        }

        CastOnly(game, Cards.Named("Outlaw Stitcher"));
        Settle(game);

        var zombie = game.State.Battlefield.Single(x => x.Card.Subtypes.Contains("Rogue"));
        Assert.Equal(counters, zombie.CountersOf("+1/+1"));
    }

    [Fact]
    public void IridescentHornbeetleMakesAnInsectForEachCounterPutThisTurn()
    {
        // Two counters on a creature you control and one on an opponent's: two insects.
        var game = Started();
        var beetle = Put(game, Cards.Named("Iridescent Hornbeetle"), 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear("Their Bear"), 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 2, P0));
        game.Emit(new CountersChanged(theirs, "+1/+1", 1, P0));
        var insects = OnBattlefield(game, "Insect");

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(insects + 2, OnBattlefield(game, "Insect"));
    }

    [Fact]
    public void AmbitiousAugmenterPutsItsCountersOnTheTokenItMakes()
    {
        // "When this creature dies, if it had one or more counters on it, create a 0/0 green and blue Fractal creature
        // token, then put this creature's counters on that token": "that token" is the Fractal, not the creature that died.
        var game = Started();
        var augmenter = Put(game, Cards.Named("Ambitious Augmenter"), 0);
        game.Emit(new CountersChanged(augmenter, "+1/+1", 3));

        game.Destroy(augmenter);
        Settle(game);

        var fractal = game.State.Battlefield.Single(x => x.Card.Subtypes.Contains("Fractal"));
        Assert.Equal(3, fractal.CountersOf("+1/+1"));
    }

    // --- Hands revealed and discarded from -----------------------------------------------------------------------------

    [Fact]
    public void RakdosAugermageDiscardsACardFromEachHand()
    {
        var game = Started();
        var mage = Put(game, Cards.Named("Rakdos Augermage"), 0);
        Put(game, Bear(), 0, Zone.Hand);
        Put(game, Bear("Their Bear"), 1, Zone.Hand);
        var (mine, theirs) = (Hand(game, P0), Hand(game, P1));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mage), P0);
        Settle(game);

        Assert.Equal(mine - 1, Hand(game, P0));
        Assert.Equal(theirs - 1, Hand(game, P1));
    }
}
