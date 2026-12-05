namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty-two: values of the IR that no engine source named. "Whenever you gain life
/// during your turn" triggered on any turn and "for the first time during each of your turns" every time; "half X,
/// rounded up" was rounded down where the lowering wrote "RoundedUp"; "two target creatures controlled by the same
/// opponent" could be the caster's own, and "controlled by different players" could be one player's.
/// </summary>
public sealed class EngineRoundOneHundredTwentyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first (or its own first), yes to every question; passes priority.</summary>
    sealed class EagerAgent(bool ownFirst = false) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? (ownFirst ? -1 : 2) : 0)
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

    static Game Started(bool ownFirst = false)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(ownFirst), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    /// <summary>A spell in the first player's hand with lands to pay for it, cast and resolved.</summary>
    static ObjectId Cast(Game game, string name, int lands, string basic)
    {
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(basic), 0);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.ResolveStack();
        return spell;
    }

    /// <summary>Makes it the other player's turn.</summary>
    static void TheirTurn(Game game)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
    }

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void VampireScrivenerGrowsOnlyDuringYourTurn(bool yourTurn, int counters)
    {
        // "Whenever you gain life during your turn, put a +1/+1 counter on this creature."
        var game = Started();
        var scrivener = Put(game, Cards.Named("Vampire Scrivener"), 0);
        if (!yourTurn)
            TheirTurn(game);
        game.Emit(new LifeChanged(P0, 2, "test"));
        Settle(game);
        Assert.Equal(counters, game.State.Object(scrivener).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void CatCollectorMakesACatForTheFirstGainOfYourTurn(bool yourTurn, int cats)
    {
        // "Whenever you gain life for the first time during each of your turns, create a 1/1 white cat creature token."
        var game = Started();
        Put(game, Cards.Named("Cat Collector"), 0);
        Settle(game);
        if (!yourTurn)
            TheirTurn(game);
        for (var i = 0; i < 2; i++)
        {
            game.Emit(new LifeChanged(P0, 1, "test"));
            Settle(game);
        }
        Assert.Equal(cats, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Cat")));
    }

    [Fact]
    public void EternalFlameDealsHalfRoundedUpToYou()
    {
        // "Eternal Flame deals X damage to target opponent or planeswalker and half X damage, rounded up, to you, where X is the number of mountains you control."
        var game = Started();
        Put(game, Cards.Basic("Mountain"), 0);
        Cast(game, "Eternal Flame", 4, "Mountain");
        Assert.Equal(15, game.P1().Life);
        Assert.Equal(17, game.P0().Life);
    }

    [Fact]
    public void AspectOfWolfRoundsOneHalfDownAndTheOtherUp()
    {
        // "Enchanted creature gets +X/+Y, where X is half the number of forests you control, rounded down, and Y is half the number of forests you control, rounded up."
        var game = Started();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var bear = Put(game, Bear, 0);
        var aspect = Put(game, Cards.Named("Aspect of Wolf"), 0);
        game.Emit(new Attached(aspect, bear));
        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal((3, 4), (traits.Power, traits.Toughness));
    }

    [Fact]
    public void RunAwayTogetherTakesOneCreatureOfEachPlayer()
    {
        // "Choose two target creatures controlled by different players. Return those creatures to their owners' hands."
        var game = Started();
        var bear = Put(game, Bear, 0);
        var oxen = new[] { Put(game, Ox, 1), Put(game, Ox, 1) };
        Cast(game, "Run Away Together", 2, "Island");
        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(1, oxen.Count(x => game.State.Object(x).Zone == Zone.Hand));
    }

    [Fact]
    public void RunAwayTogetherNeedsTwoPlayersWithCreatures()
    {
        var game = Started();
        Put(game, Ox, 1);
        Put(game, Ox, 1);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), 0);
        var spell = Put(game, Cards.Named("Run Away Together"), 0, Zone.Hand);
        if (game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == spell) is { } cast)
        {
            game.Take(cast, P0);
            game.ResolveStack();
        }
        Assert.Equal(2, game.BattlefieldOf(1).Count(x => x.Card.Name == "Ox"));
    }

    [Fact]
    public void RetributionTakesTwoCreaturesOfOneOpponent()
    {
        // "Choose two target creatures controlled by the same opponent. That player chooses and sacrifices one of those creatures. Put a -1/-1 counter on the other."
        var game = Started(ownFirst: true);
        var bears = new[] { Put(game, Bear, 0), Put(game, Bear, 0) };
        var oxen = new[] { Put(game, Ox, 1), Put(game, Ox, 1) };
        Cast(game, "Retribution", 4, "Mountain");
        Assert.All(bears, x => Assert.True(game.State.Object(x) is { Zone: Zone.Battlefield } bear && bear.CountersOf("-1/-1") == 0));
        Assert.Equal(1, oxen.Count(x => game.State.Object(x).Zone == Zone.Graveyard));
        Assert.Equal(1, oxen.Count(x => game.State.Object(x) is { Zone: Zone.Battlefield } ox && ox.CountersOf("-1/-1") == 1));
    }

    [Fact]
    public void CauldronHazeGivesPersistToEachTarget()
    {
        // "Choose any number of target creatures. Each of those creatures gains persist until end of turn."
        var game = Started();
        var creatures = new[] { Put(game, Bear, 0), Put(game, Bear, 0), Put(game, Ox, 1) };
        Cast(game, "Cauldron Haze", 2, "Swamp");
        Assert.All(creatures, x => Assert.True(Characteristics.Of(game.State, game.State.Object(x)).HasKeyword("Persist")));
    }

    [Fact]
    public void VictimizeReturnsBothChosenCards()
    {
        // "Choose two target creature cards in your graveyard. Sacrifice a creature. If you do, return the chosen cards to the battlefield tapped."
        var game = Started();
        var dead = new[] { Put(game, Ox, 0, Zone.Graveyard), Put(game, Ox, 0, Zone.Graveyard) };
        var bear = Put(game, Bear, 0);
        Cast(game, "Victimize", 3, "Swamp");
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.All(dead, x => Assert.True(game.State.Object(x) is { Zone: Zone.Battlefield, Tapped: true }));
    }

    [Fact]
    public void PredatorsRapportCountsTheTargetAndNoOther()
    {
        // "Choose target creature you control. You gain life equal to that creature's power plus its toughness."
        var game = Started();
        Put(game, Ox, 0);
        Put(game, Cards.Vanilla("Giant", "{5}{G}", 7, 7), 1);
        Cast(game, "Predator's Rapport", 3, "Forest");
        Assert.Equal(26, game.P0().Life);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void JaggedLightningNeedsTwoTargets(int creatures, bool offered)
    {
        // "Jagged Lightning deals 3 damage to each of two target creatures."
        var game = Started();
        for (var i = 0; i < creatures; i++)
            Put(game, Bear, 1);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var spell = Put(game, Cards.Named("Jagged Lightning"), 0, Zone.Hand);
        if (game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == spell) is { } cast)
        {
            game.Take(cast, P0);
            game.ResolveStack();
        }
        game.CheckStateAndTriggers();
        Assert.Equal(offered ? Zone.Graveyard : Zone.Hand, game.State.Object(spell).Zone);
        Assert.Equal(offered ? 0 : 1, game.BattlefieldOf(1).Count(x => x.Card.Name == "Bear"));
    }

    [Fact]
    public void BarrinsSpiteTakesTwoCreaturesOfThePlayerWhoHasTwo()
    {
        // "Choose two target creatures controlled by the same player. Their controller chooses and sacrifices one of them. Return the other to its owner's hand."
        var game = Started(ownFirst: true);
        var bear = Put(game, Bear, 0);
        var oxen = new[] { Put(game, Ox, 1), Put(game, Ox, 1) };
        for (var i = 0; i < 2; i++)
        {
            Put(game, Cards.Basic("Island"), 0);
            Put(game, Cards.Basic("Swamp"), 0);
        }
        Cast(game, "Barrin's Spite", 0, "Island");
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(1, oxen.Count(x => game.State.Object(x).Zone == Zone.Graveyard));
        Assert.Equal(1, oxen.Count(x => game.State.Object(x).Zone == Zone.Hand));
    }

    [Fact]
    public void VengefulVillagersStunTheCreatureTheyChose()
    {
        // "Whenever this creature attacks, choose target creature an opponent controls. Tap it, then you may sacrifice an artifact or creature. If you do, put a stun counter on the chosen creature."
        var game = Started();
        var villagers = Put(game, Cards.Named("Vengeful Villagers"), 0);
        Put(game, Bear, 0);
        var ox = Put(game, Ox, 1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [villagers]));
        Settle(game);
        Assert.True(game.State.Object(ox).Tapped);
        Assert.Equal(1, game.State.Object(ox).CountersOf("stun"));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Vampire Scrivener", "Cat Collector", "Eternal Flame", "Aspect of Wolf", "Run Away Together", "Retribution", "Cauldron Haze", "Victimize", "Predator's Rapport", "Jagged Lightning", "Barrin's Spite", "Vengeful Villagers" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
