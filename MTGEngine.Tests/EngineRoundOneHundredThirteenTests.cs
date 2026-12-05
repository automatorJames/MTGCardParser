namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirteen: sentences that continue the ability before them ("it has '…'" of a token,
/// "it doesn't untap during its controller's next untap step", "that creature gains haste", "at the beginning of the
/// next end step, sacrifice it") as steps of that ability and not abilities of the card's own.
/// </summary>
public sealed class EngineRoundOneHundredThirteenTests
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
    public void BlisterpodsTokenHasTheAbilityAndBlisterpodDoesNot()
    {
        // "When this creature dies, create a 1/1 colorless eldrazi scion creature token. It has 'sacrifice this token: add {c}.'"
        var game = Started();
        var pod = Put(game, Cards.Named("Blisterpod"), 0);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == pod);
        Assert.DoesNotContain(ManaPayment.Sources(game.State, P0), x => x.Id == pod);

        game.MoveToZone(pod, Zone.Graveyard, P0);
        Settle(game);
        var scion = Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Scion"));
        var sacrifice = Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == scion.Id);
        game.Take(sacrifice, P0);
        game.ResolveStack();
        Assert.Null(game.State.Battlefield.FirstOrDefault(x => x.Id == scion.Id));
        Assert.Equal(1, game.P0().Pool.Total);
    }

    [Fact]
    public void FrostLynxKeepsACreatureTappedThroughItsControllersNextUntapStepOnly()
    {
        // "When this creature enters, tap target creature an opponent controls. That creature doesn't untap during its controller's next untap step."
        var game = Started();
        var bear = Put(game, Bear, 1);
        Put(game, Cards.Named("Frost Lynx"), 0);
        Settle(game);
        Assert.True(game.State.Object(bear).Tapped);

        game.PlayTurn(P1);
        Assert.True(game.State.Object(bear).Tapped);

        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.False(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void CinderMarshStaysTappedThroughYourNextUntapStepOnlyWhenTappedForColor()
    {
        // "{t}: add {c}." "{t}: add {b} or {r}. This land doesn't untap during your next untap step."
        var game = Started();
        var marsh = Put(game, Cards.Named("Cinder Marsh"), 0);
        var idle = Put(game, Cards.Named("Cinder Marsh"), 0);
        game.Tap(idle);
        var colored = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == marsh).OrderBy(x => x.Index).Last();
        game.Take(colored, P0);
        game.ResolveStack();
        Assert.True(game.State.Object(marsh).Tapped);

        game.PlayTurn(P1);
        game.PlayTurn(P0);
        // Tapped for color it stays tapped through this untap step; one that was only tapped untaps as any land does.
        Assert.True(game.State.Object(marsh).Tapped);
        Assert.False(game.State.Object(idle).Tapped);

        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.False(game.State.Object(marsh).Tapped);
    }

    [Fact]
    public void ApprenticeNecromancersCreatureHasHasteAndIsSacrificedAtTheNextEndStep()
    {
        // "{b}, {t}, sacrifice this creature: return target creature card from your graveyard to the battlefield. That creature gains haste. At the beginning of the next end step, sacrifice it."
        var game = Started();
        var bear = Put(game, Bear, 0, Zone.Graveyard);
        var necromancer = Put(game, Cards.Named("Apprentice Necromancer"), 0);
        Put(game, Cards.Basic("Swamp"), 0);
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == necromancer);
        game.Take(ability, P0);
        game.ResolveStack();
        var returned = game.State.Object(bear);
        Assert.Equal(Zone.Battlefield, returned.Zone);
        Assert.True(Characteristics.Of(game.State, returned).HasKeyword("Haste"));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void PuppeteerCliqueExilesTheCreatureItTookAndNotItself()
    {
        // "When this creature enters, put target creature card from an opponent's graveyard onto the battlefield under your control. It gains haste. At the beginning of your next end step, exile it."
        var game = Started();
        var bear = Put(game, Bear, 1, Zone.Graveyard);
        var clique = Put(game, Cards.Named("Puppeteer Clique"), 0);
        Settle(game);
        var taken = game.State.Object(bear);
        Assert.Equal(Zone.Battlefield, taken.Zone);
        Assert.Equal(P0, taken.Controller);
        Assert.True(Characteristics.Of(game.State, taken).HasKeyword("Haste"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(clique)).HasKeyword("Haste"));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(clique).Zone);

        // And nothing at the end steps after that.
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(clique).Zone);
    }

    [Fact]
    public void OliviaVoldarenMakesTheCreatureSheBitesAVampire()
    {
        // "{1}{r}: this creature deals 1 damage to another target creature. That creature becomes a vampire in addition to its other types. Put a +1/+1 counter on this creature."
        var game = Started();
        var olivia = Put(game, Cards.Named("Olivia Voldaren"), 0);
        var ox = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 4), 1);
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Assert.DoesNotContain("Vampire", Characteristics.Of(game.State, game.State.Object(ox)).Subtypes);
        var bite = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == olivia).OrderBy(x => x.Index).First();
        game.Take(bite, P0);
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(ox).Damage);
        Assert.Contains("Vampire", Characteristics.Of(game.State, game.State.Object(ox)).Subtypes);
        Assert.Equal(1, game.State.Object(olivia).CountersOf("+1/+1"));
    }

    [Fact]
    public void TeferisLandsUntapOnlyAfterHisAbility()
    {
        // "[+1]: draw a card. At the beginning of the next end step, untap up to two lands."
        var game = Started();
        Put(game, Cards.Named("Teferi, Hero of Dominaria"), 0);
        var lands = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Island"), 0)).ToList();
        foreach (var land in lands)
            game.Tap(land);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.All(lands, id => Assert.True(game.State.Object(id).Tapped));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Blisterpod", "Frost Lynx", "Cinder Marsh", "Apprentice Necromancer", "Puppeteer Clique", "Olivia Voldaren", "Teferi, Hero of Dominaria" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
