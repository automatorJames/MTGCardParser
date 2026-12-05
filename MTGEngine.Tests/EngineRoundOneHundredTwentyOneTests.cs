namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty-one: the legend rule, which the engine did not have. A player who controls two
/// or more legendary permanents with the same name keeps one, and the rest go to their owners' graveyards; a token
/// said to be legendary is; a copy "except it isn't legendary" stays; and "the legend rule doesn't apply" is a
/// standing effect the rule reads.
/// </summary>
public sealed class EngineRoundOneHundredTwentyOneTests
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

    /// <summary>Keeps the last of what the legend rule offers, to show the choice is the player's.</summary>
    sealed class KeepsTheLast : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.TakeLast(targets.Max)),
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

    static Game Started(bool keepsTheLast = false)
    {
        IDecisionMaker first = keepsTheLast ? new KeepsTheLast() : new EagerAgent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first, new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    /// <summary>A legendary 2/2 with no abilities.</summary>
    static CardDefinition Hound => Cards.Vanilla("Hound", "{W}", 2, 2) with { Supertypes = ["Legendary"] };

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static int On(Game game, string name, int player) => game.BattlefieldOf(player).Count(x => x.Card.Name == name);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APlayerKeepsOneOfTwoLegendsWithTheSameName(bool keepsTheLast)
    {
        var game = Started(keepsTheLast);
        var first = Put(game, Hound, 0);
        var second = Put(game, Hound, 0);
        Settle(game);
        Assert.Equal(keepsTheLast ? Zone.Graveyard : Zone.Battlefield, game.State.Object(first).Zone);
        Assert.Equal(keepsTheLast ? Zone.Battlefield : Zone.Graveyard, game.State.Object(second).Zone);
        // Put into the graveyard, not destroyed: nothing was.
        Assert.Empty(game.Log.OfType<Destroyed>());
    }

    [Fact]
    public void EachPlayerMayHaveOne()
    {
        var game = Started();
        Put(game, Hound, 0);
        Put(game, Hound, 1);
        Settle(game);
        Assert.Equal(1, On(game, "Hound", 0));
        Assert.Equal(1, On(game, "Hound", 1));
    }

    [Fact]
    public void WhatIsNotLegendaryIsNotConcerned()
    {
        var game = Started();
        Put(game, Bear, 0);
        Put(game, Bear, 0);
        Settle(game);
        Assert.Equal(2, On(game, "Bear", 0));
    }

    [Fact]
    public void ALegendaryTokenIsLegendary()
    {
        // "When Tuktuk the Explorer dies, create Tuktuk the Returned, a legendary 5/5 colorless goblin golem artifact creature token."
        var game = Started();
        Put(game, Cards.Named("Tuktuk the Explorer"), 0);
        var second = Put(game, Cards.Named("Tuktuk the Explorer"), 0);
        // The second explorer goes by the legend rule, which is dying.
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.IsToken));
        Put(game, Cards.Named("Tuktuk the Explorer"), 0);
        Settle(game);
        // A second token came, and one of the two went.
        Assert.Equal(2, game.Log.OfType<ObjectCreated>().Count(x => x.Object.IsToken));
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.IsToken));
    }

    [Fact]
    public void HelmOfTheHostsCopyIsNotLegendary()
    {
        // "At the beginning of combat on your turn, create a token that's a copy of equipped creature, except the token isn't legendary. That token gains haste."
        var game = Started();
        var helm = Put(game, Cards.Named("Helm of the Host"), 0);
        var hound = Put(game, Hound, 0);
        game.Emit(new Attached(helm, hound));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal(2, On(game, "Hound", 0));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    public void MirrorGalleryTurnsTheRuleOffForAll(int galleryOf, int hounds)
    {
        // "The legend rule doesn't apply."
        var game = Started();
        Put(game, Cards.Named("Mirror Gallery"), galleryOf);
        Put(game, Hound, 0);
        Put(game, Hound, 0);
        Settle(game);
        Assert.Equal(hounds, On(game, "Hound", 0));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    public void MirrorBoxTurnsTheRuleOffForItsControllersPermanents(int boxOf, int hounds)
    {
        // "The legend rule doesn't apply to permanents you control."
        var game = Started();
        Put(game, Cards.Named("Mirror Box"), boxOf);
        Put(game, Hound, 0);
        Put(game, Hound, 0);
        Settle(game);
        Assert.Equal(hounds, On(game, "Hound", 0));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    public void BrothersYamazakiAreTwo(int put, int stay)
    {
        // "If there are exactly two permanents named Brothers Yamazaki on the battlefield, the legend rule doesn't apply to them."
        var game = Started();
        for (var i = 0; i < put; i++)
            Put(game, Cards.Named("Brothers Yamazaki"), 0);
        Settle(game);
        Assert.Equal(stay, On(game, "Brothers Yamazaki", 0));
    }

    [Fact]
    public void TwoPlaneswalkersWithTheSameNameAreOne()
    {
        var game = Started();
        Put(game, Cards.Named("Jace Beleren"), 0);
        Put(game, Cards.Named("Jace Beleren"), 0);
        Settle(game);
        Assert.Equal(1, On(game, "Jace Beleren", 0));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Tuktuk the Explorer", "Helm of the Host", "Mirror Gallery", "Mirror Box", "Brothers Yamazaki", "Jace Beleren" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
