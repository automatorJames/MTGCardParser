namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty-three: what follows "choose target …" when another effect comes between the
/// choice and the words that name it ("those cards", "them", "the other", "the chosen card").
/// </summary>
public sealed class EngineRoundOneHundredTwentyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority.</summary>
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
        game.CheckStateAndTriggers();
    }

    /// <summary>A spell in the first player's hand with lands to pay for it, cast and resolved.</summary>
    static ObjectId Cast(Game game, string name, int lands, params string[] basics)
    {
        foreach (var basic in basics)
            for (var i = 0; i < lands; i++)
                Put(game, Cards.Basic(basic), 0);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
        return spell;
    }

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Fact]
    public void CommandTheDreadhordeReturnsWhatItCounted()
    {
        // "Choose any number of target creature and/or planeswalker cards in graveyards. Command the Dreadhorde deals damage to you equal to the total mana value of those cards. Put them onto the battlefield under your control."
        var game = Started();
        var dead = new[] { Put(game, Bear, 0, Zone.Graveyard), Put(game, Ox, 1, Zone.Graveyard) };
        Cast(game, "Command the Dreadhorde", 6, "Swamp");
        Assert.Equal(16, game.P0().Life);
        Assert.All(dead, x => Assert.True(game.State.Object(x) is { Zone: Zone.Battlefield } back && back.Controller == P0));
    }

    [Fact]
    public void CannibalizeExilesOneAndGrowsTheOther()
    {
        // "Choose two target creatures controlled by the same player. Exile one of those creatures and put two +1/+1 counters on the other."
        var game = Started();
        var oxen = new[] { Put(game, Ox, 1), Put(game, Ox, 1) };
        Cast(game, "Cannibalize", 2, "Swamp");
        Assert.Equal(1, oxen.Count(x => game.State.Object(x).Zone == Zone.Exile));
        Assert.Equal(1, oxen.Count(x => game.State.Object(x) is { Zone: Zone.Battlefield } ox && ox.CountersOf("+1/+1") == 2));
    }

    [Fact]
    public void GrimContestHasEachDealItsToughnessToTheOther()
    {
        // "Choose target creature you control and target creature an opponent controls. Each of those creatures deals damage equal to its toughness to the other."
        var game = Started();
        var bear = Put(game, Bear, 0);
        var ox = Put(game, Ox, 1);
        Cast(game, "Grim Contest", 2, "Swamp", "Forest");
        // The ox deals 4 to the bear; the bear deals 2 to the ox.
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(2, game.State.Object(ox).Damage);
    }

    [Fact]
    public void WakeToSlaughterSplitsTheTwoCards()
    {
        // "Choose up to two target creature cards in your graveyard. An opponent chooses one of them. Return that card to your hand. Return the other to the battlefield under your control. It gains haste. Exile it at the beginning of the next end step."
        var game = Started();
        var dead = new[] { Put(game, Bear, 0, Zone.Graveyard), Put(game, Ox, 0, Zone.Graveyard) };
        Cast(game, "Wake to Slaughter", 3, "Swamp", "Mountain");
        Assert.Equal(1, dead.Count(x => game.State.Object(x).Zone == Zone.Hand));
        Assert.Equal(1, dead.Count(x => game.State.Object(x).Zone == Zone.Battlefield));
    }

    [Fact]
    public void DreamsOfSteelAndOilExilesBothChosenCards()
    {
        // "Target opponent reveals their hand. You choose an artifact or creature card from it, then choose an artifact or creature card from their graveyard. Exile the chosen cards."
        var game = Started();
        var held = Put(game, Bear, 1, Zone.Hand);
        var dead = Put(game, Ox, 1, Zone.Graveyard);
        Cast(game, "Dreams of Steel and Oil", 1, "Swamp");
        Assert.Equal(Zone.Exile, game.State.Object(held).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(dead).Zone);
    }

    [Fact]
    public void SpiritSistersCallReturnsTheChosenCard()
    {
        // "At the beginning of your end step, choose target permanent card in your graveyard. You may sacrifice a permanent that shares a card type with the chosen card. If you do, return the chosen card from your graveyard to the battlefield …"
        var game = Started();
        Put(game, Cards.Named("Spirit-Sister's Call"), 0);
        var ox = Put(game, Ox, 0, Zone.Graveyard);
        var bear = Put(game, Bear, 0);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(ox).Zone);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Command the Dreadhorde", "Cannibalize", "Grim Contest", "Wake to Slaughter", "Dreams of Steel and Oil", "Spirit-Sister's Call", "Victimize", "Daretti, Rocketeer Engineer" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
