using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty-two: override batch 137 — graveyard order ("three or more creature cards above
/// this card", "with a creature card directly above it") and "reveal cards until": a card named this one, a nonland
/// card for each of several targets.
/// </summary>
public sealed class EngineRoundTwoHundredFortyTwoTests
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

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    /// <summary>Puts cards into player 0's graveyard in order, each on top of the last; a "c" is a creature card, an "l" a land card.</summary>
    static void Pile(Game game, string cards)
    {
        foreach (var card in cards)
            Put(game, card == 'c' ? Bear() : Cards.Basic("Swamp"), 0, Zone.Graveyard);
    }

    // --- Graveyard order -----------------------------------------------------------------------------------------------

    [Fact]
    public void TheGraveyardKeepsTheOrderCardsArrivedIn()
    {
        var game = Started();
        var first = Put(game, Bear("First"), 0, Zone.Graveyard);
        var second = Put(game, Bear("Second"), 0);
        game.Destroy(second);
        Settle(game);

        Assert.Equal([first, second], game.State.Player(P0).Graveyard);
    }

    [Theory]
    [InlineData("ccc", "", true)]
    [InlineData("cc", "c", false)]
    [InlineData("clc", "", false)]
    [InlineData("lcccl", "", true)]
    public void NetherShadowReturnsWithThreeCreatureCardsAboveIt(string above, string below, bool returns)
    {
        var game = Started();
        Pile(game, below);
        var shadow = Put(game, Cards.Named("Nether Shadow"), 0, Zone.Graveyard);
        Pile(game, above);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(returns ? Zone.Battlefield : Zone.Graveyard, Where(game, shadow));
    }

    [Fact]
    public void NetherShadowDoesNotReturnOnAnOpponentsUpkeep()
    {
        var game = Started();
        var shadow = Put(game, Cards.Named("Nether Shadow"), 0, Zone.Graveyard);
        Pile(game, "ccc");

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, shadow));
    }

    [Theory]
    [InlineData("c", true)]
    [InlineData("lc", false)]
    [InlineData("", false)]
    [InlineData("cl", true)]
    public void DeathSparkReturnsForOneWithACreatureCardDirectlyAboveIt(string above, bool returns)
    {
        var game = Started();
        var spark = Put(game, Cards.Named("Death Spark"), 0, Zone.Graveyard);
        Pile(game, above);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Flush(game);
        Settle(game);

        Assert.Equal(returns ? Zone.Hand : Zone.Graveyard, Where(game, spark));
    }

    [Fact]
    public void DeathSparkStaysWithoutTheOnePaid()
    {
        var game = Started();
        var spark = Put(game, Cards.Named("Death Spark"), 0, Zone.Graveyard);
        Pile(game, "c");

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, spark));
    }

    [Theory]
    [InlineData(0, "c", true)]
    [InlineData(1, "c", true)]
    [InlineData(0, "lc", false)]
    public void KrovikanHorrorReturnsAtEachEndStepWithACreatureCardDirectlyAboveIt(int whose, string above, bool returns)
    {
        var game = Started();
        var horror = Put(game, Cards.Named("Krovikan Horror"), 0, Zone.Graveyard);
        Pile(game, above);

        game.Emit(new StepBegan(Step.End, new PlayerId(whose)));
        Settle(game);

        Assert.Equal(returns ? Zone.Hand : Zone.Graveyard, Where(game, horror));
    }

    [Fact]
    public void AnotherPlayersCreatureCardIsNotAboveACardInYourGraveyard()
    {
        var game = Started();
        var horror = Put(game, Cards.Named("Krovikan Horror"), 0, Zone.Graveyard);
        Put(game, Bear(), 1, Zone.Graveyard);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, horror));
    }

    static bool CanActivate(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    [Fact]
    public void AshenGhoulReturnsDuringYourUpkeepWithThreeCreatureCardsAboveIt()
    {
        var game = Started();
        var ghoul = Put(game, Cards.Named("Ashen Ghoul"), 0, Zone.Graveyard);
        Pile(game, "ccc");
        Flush(game);
        Assert.False(CanActivate(game, ghoul));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Flush(game);
        Assert.True(CanActivate(game, ghoul));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == ghoul), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, ghoul));
    }

    [Theory]
    [InlineData("cc", "c")]
    [InlineData("clc", "")]
    public void AshenGhoulCantBeActivatedWithFewerThanThreeCreatureCardsAboveIt(string above, string below)
    {
        var game = Started();
        Pile(game, below);
        var ghoul = Put(game, Cards.Named("Ashen Ghoul"), 0, Zone.Graveyard);
        Pile(game, above);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Flush(game);

        Assert.False(CanActivate(game, ghoul));
    }

    // --- Reveal until --------------------------------------------------------------------------------------------------

    [Fact]
    public void MirrorMadPhantasmRevealsUntilItsNameAndMillsTheRest()
    {
        var game = Started();
        var library = game.State.Player(P0).Library.Count;
        // Permanent cards revealed before it aren't "that card": they go to the graveyard too.
        for (var i = 0; i < 6; i++)
            Put(game, Bear(), 0, Zone.Library);
        var phantasm = Put(game, Cards.Named("Mirror-Mad Phantasm"), 0);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == phantasm), P0);
        Settle(game);

        var found = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Mirror-Mad Phantasm");
        Assert.Equal(P0, found.Controller);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Bear");
        var graveyard = game.State.Player(P0).Graveyard;
        Assert.Equal(library + 6, graveyard.Count + game.State.Player(P0).Library.Count);
        Assert.DoesNotContain(graveyard, id => game.State.Object(id).Card.Name == "Mirror-Mad Phantasm");
    }

    [Fact]
    public void MirrorMadPhantasmPutsOnlyTheCardsAboveItIntoTheGraveyard()
    {
        var game = Started();
        var phantasm = Put(game, Cards.Named("Mirror-Mad Phantasm"), 0);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == phantasm), P0);
        Settle(game);

        // Every card above it in the shuffled library went to the graveyard; the ones below stayed.
        Assert.Equal(Zone.Battlefield, Where(game, phantasm));
        Assert.Equal(30, game.State.Player(P0).Graveyard.Count + game.State.Player(P0).Library.Count);
        Assert.All(game.State.Player(P0).Graveyard, id => Assert.Equal("Forest", game.State.Object(id).Card.Name));
    }

    [Fact]
    public void KaboomRevealsUntilANonlandCardForEachTargetPlayer()
    {
        var game = Started();
        // From the top: a land, a bear (mana value 2), then a giant (4).
        var giant = Put(game, Cards.Named("Hill Giant"), 0, Zone.Library);
        var bear = Put(game, Bear(), 0, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var (mine, theirs) = (Life(game, P0), Life(game, P1));
        Flush(game);

        var kaboom = Put(game, Cards.Named("Kaboom!"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == kaboom), P0);
        Settle(game);

        // The opponent first (the eager agent's order), then the caster.
        Assert.Equal(theirs - 2, Life(game, P1));
        Assert.Equal(mine - 4, Life(game, P0));
        Assert.Equal([forest, bear, giant], game.State.Player(P0).Library.TakeLast(3));
    }

    [Fact]
    public void KaboomWithNoNonlandCardDealsNoDamageAndPutsTheLibraryBack()
    {
        var game = Started();
        var library = game.State.Player(P0).Library;
        var (mine, theirs) = (Life(game, P0), Life(game, P1));
        Flush(game);

        var kaboom = Put(game, Cards.Named("Kaboom!"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == kaboom), P0);
        Settle(game);

        Assert.Equal(theirs, Life(game, P1));
        Assert.Equal(mine, Life(game, P0));
        Assert.Equal(library.Count, game.State.Player(P0).Library.Count);
        Assert.DoesNotContain(game.State.Player(P0).Graveyard, id => game.State.Object(id).Card.Name == "Forest");
    }

    // Found on the way: "that card's mana value" read the first card revealed, so a land on top dealt 0.
    [Fact]
    public void ErraticExplosionDealsTheManaValueOfTheNonlandCardNotTheFirstRevealed()
    {
        var game = Started();
        Put(game, Bear(), 0, Zone.Library);
        Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var theirs = Life(game, P1);
        Flush(game);

        var spell = Put(game, Cards.Named("Erratic Explosion"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        Assert.Equal(theirs - 2, Life(game, P1));
    }
}
