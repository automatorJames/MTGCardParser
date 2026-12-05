namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and eleven: the counters that are rules of their own (stun, shield, finality, the
/// keyword counters), and what a permanent is put onto the battlefield with ("with a finality counter on it",
/// "with two additional +1/+1 counters on it", "attached to this creature").
/// </summary>
public sealed class EngineRoundOneHundredElevenTests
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
    public void AStunnedPermanentLosesACounterInsteadOfUntapping()
    {
        var game = Started();
        var bear = Put(game, Bear, 0);
        game.Tap(bear);
        game.Emit(new CountersChanged(bear, "stun", 1));

        game.Untap(bear);
        Assert.True(game.State.Object(bear).Tapped);
        Assert.Equal(0, game.State.Object(bear).CountersOf("stun"));

        game.Untap(bear);
        Assert.False(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void UnstoppableSlasherReturnsTappedWithTwoStunCounters()
    {
        // "When this creature dies, if it had no counters on it, return it to the battlefield tapped under its owner's control with two stun counters on it."
        var game = Started();
        var slasher = Put(game, Cards.Named("Unstoppable Slasher"), 0);
        game.MoveToZone(slasher, Zone.Graveyard, P0);
        Settle(game);
        var returned = game.State.Object(slasher);
        Assert.Equal(Zone.Battlefield, returned.Zone);
        Assert.True(returned.Tapped);
        Assert.Equal(2, returned.CountersOf("stun"));

        // It had counters this time: it stays dead.
        game.MoveToZone(slasher, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(slasher).Zone);
    }

    [Fact]
    public void AShieldCounterIsRemovedInsteadOfDestructionOrDamage()
    {
        var game = Started();
        var bear = Put(game, Bear, 0);
        game.Emit(new CountersChanged(bear, "shield", 2));

        Assert.False(game.Destroy(bear));
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(1, game.State.Object(bear).CountersOf("shield"));

        game.DealDamage(null, TargetRef.Of(bear), 5, combat: false);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(0, game.State.Object(bear).CountersOf("shield"));
        Assert.Equal(0, game.State.Object(bear).Damage);

        // With no shield left it is destroyed.
        Assert.True(game.Destroy(bear));
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void APermanentWithAFinalityCounterIsExiledInsteadOfDying()
    {
        var game = Started();
        var bear = Put(game, Bear, 0);
        game.Emit(new CountersChanged(bear, "finality", 1));
        game.Destroy(bear);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
    }

    [Fact]
    public void LuminousBroodmothReturnsACreatureWithAFlyingCounterOnce()
    {
        // "Whenever a creature you control without flying dies, return it to the battlefield under its owner's control with a flying counter on it."
        var game = Started();
        Put(game, Cards.Named("Luminous Broodmoth"), 0);
        var bear = Put(game, Bear, 0);
        game.MoveToZone(bear, Zone.Graveyard, P0);
        Settle(game);
        var returned = game.State.Object(bear);
        Assert.Equal(Zone.Battlefield, returned.Zone);
        Assert.Equal(1, returned.CountersOf("flying"));
        Assert.True(Characteristics.Of(game.State, returned).HasKeyword("Flying"));

        // It has flying now, so it isn't returned again.
        game.MoveToZone(bear, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void EvilReawakenedReturnsACreatureWithTwoCounters()
    {
        // "Return target creature card from your graveyard to the battlefield with two additional +1/+1 counters on it."
        var game = Started();
        var bear = Put(game, Bear, 0, Zone.Graveyard);
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var spell = Put(game, Cards.Named("Evil Reawakened"), 0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell);
        game.Take(cast, P0);
        game.ResolveStack();
        var returned = game.State.Object(bear);
        Assert.Equal(Zone.Battlefield, returned.Zone);
        Assert.Equal(2, returned.CountersOf("+1/+1"));
    }

    [Fact]
    public void CoalstokeGearhulkTakesACreatureWithAFinalityCounter()
    {
        // "When this creature enters, put target creature card with mana value 4 or less from a graveyard onto the battlefield under your control with a finality counter on it. …"
        var game = Started();
        var bear = Put(game, Bear, 1, Zone.Graveyard);
        Put(game, Cards.Named("Coalstoke Gearhulk"), 0);
        Settle(game);
        var taken = game.State.Object(bear);
        Assert.Equal(Zone.Battlefield, taken.Zone);
        Assert.Equal(P0, taken.Controller);
        Assert.Equal(1, taken.CountersOf("finality"));
        game.Destroy(bear);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
    }

    [Fact]
    public void AcademyResearchersPutAnAuraOntoThemselves()
    {
        // "When this creature enters, you may put an aura card from your hand onto the battlefield attached to this creature."
        var game = Started();
        var aura = Put(game, Cards.Named("Holy Strength"), 0, Zone.Hand);
        Put(game, Bear, 0);
        Put(game, Bear, 1);
        var researchers = Put(game, Cards.Named("Academy Researchers"), 0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(aura).Zone);
        Assert.Equal(researchers, game.State.Object(aura).AttachedTo);
    }

    [Fact]
    public void RocHatchlingGrowsOnlyOnceItsShellCountersAreGone()
    {
        // "This creature enters with four shell counters on it." "As long as this creature has no shell counters on it, it gets +3/+2 and has flying."
        var game = Started();
        var hatchling = Put(game, Cards.Named("Roc Hatchling"), 0);
        Assert.Equal(4, game.State.Object(hatchling).CountersOf("shell"));
        var shelled = Characteristics.Of(game.State, game.State.Object(hatchling));
        Assert.Equal(0, shelled.Power);
        Assert.False(shelled.HasKeyword("Flying"));

        game.Emit(new CountersChanged(hatchling, "shell", -4));
        var hatched = Characteristics.Of(game.State, game.State.Object(hatchling));
        Assert.Equal(3, hatched.Power);
        Assert.True(hatched.HasKeyword("Flying"));
    }

    [Fact]
    public void DarkDepthsStaysWhileItHasIceCounters()
    {
        // "This land enters with ten ice counters on it." "When this land has no ice counters on it, sacrifice it. If you do, create Marit Lage, …"
        var game = Started();
        var depths = Put(game, Cards.Named("Dark Depths"), 0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(depths).Zone);
        Assert.Equal(10, game.State.Object(depths).CountersOf("ice"));

        game.Emit(new CountersChanged(depths, "ice", -10));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(depths).Zone);
        Assert.Contains(game.BattlefieldOf(0), x => x.IsToken && x.Card.Power == 20);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Luminous Broodmoth", "Boon of Safety", "Evil Reawakened", "Academy Researchers", "Coalstoke Gearhulk", "Otherworldly Journey", "Unstoppable Slasher" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
