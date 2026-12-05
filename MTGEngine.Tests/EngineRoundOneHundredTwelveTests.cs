namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twelve: "at the beginning of the end step" and "at the beginning of the upkeep of
/// enchanted creature's controller" as triggers, what an aura that was sacrificed for its ability was attached to,
/// and who acts in an ability a permanent is given.
/// </summary>
public sealed class EngineRoundOneHundredTwelveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered (the other player's first), yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    [Fact]
    public void BallLightningIsSacrificedAtTheEndStep()
    {
        // "At the beginning of the end step, sacrifice this creature."
        var game = Started();
        var lightning = Put(game, Cards.Named("Ball Lightning"), 0);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(lightning).Zone);
    }

    [Fact]
    public void BallLightningIsSacrificedAtAnotherPlayersEndStepToo()
    {
        var game = Started();
        var lightning = Put(game, Cards.Named("Ball Lightning"), 0);
        game.Emit(new StepBegan(Step.End, P1));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(lightning).Zone);
    }

    [Fact]
    public void ViashinoSandscoutReturnsToItsOwnersHandAtTheEndStep()
    {
        // "At the beginning of the end step, return this creature to its owner's hand."
        var game = Started();
        var scout = Put(game, Cards.Named("Viashino Sandscout"), 0);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(scout).Zone);
    }

    [Fact]
    public void EssenceFlareWearsDownItsCreatureInItsControllersUpkeepOnly()
    {
        // "At the beginning of the upkeep of enchanted creature's controller, put a -0/-1 counter on that creature."
        var game = Started();
        var bear = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 4), 1);
        var flare = Put(game, Cards.Named("Essence Flare"), 0);
        game.Emit(new Attached(flare, bear));

        // The aura's controller's upkeep isn't the creature's controller's.
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(0, game.State.Object(bear).CountersOf("-0/-1"));

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(1, game.State.Object(bear).CountersOf("-0/-1"));
    }

    [Fact]
    public void CarapaceSacrificedRegeneratesTheCreatureItWasOn()
    {
        // "Sacrifice this aura: regenerate enchanted creature."
        var game = Started();
        var bear = Put(game, Bear, 0);
        var carapace = Put(game, Cards.Named("Carapace"), 0);
        game.Emit(new Attached(carapace, bear));
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == carapace);
        game.Take(ability, P0);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(carapace).Zone);
        Assert.True(game.Destroy(bear));
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Fact]
    public void ASliverGivenMnemonicSliversAbilityDrawsForItsController()
    {
        // "All slivers have '{2}, sacrifice this permanent: draw a card.'"
        var game = Started();
        var sliver = Put(game, Cards.Named("Mnemonic Sliver"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var hand = game.P0().Hand.Count;
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == sliver);
        game.Take(ability, P0);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(sliver).Zone);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void AngelicGuardianProtectsEveryCreatureThatAttacked()
    {
        // "Whenever one or more creatures you control attack, they gain indestructible until end of turn."
        var game = Started();
        Put(game, Cards.Named("Angelic Guardian"), 0);
        var attackers = Enumerable.Range(0, 2).Select(_ => Put(game, Bear, 0)).ToImmutableList();
        var home = Put(game, Bear, 0);
        game.Emit(new AttackersDeclared(P0, attackers));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.ResolveStack();
        Assert.All(attackers, id => Assert.True(Characteristics.Of(game.State, game.State.Object(id)).HasKeyword("Indestructible")));
        Assert.False(Characteristics.Of(game.State, game.State.Object(home)).HasKeyword("Indestructible"));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Ball Lightning", "Viashino Sandscout", "Essence Flare", "Carapace", "Mnemonic Sliver", "Angelic Guardian" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
