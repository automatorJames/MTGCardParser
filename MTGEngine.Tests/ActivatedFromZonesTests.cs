namespace MTGEngine.Tests;

/// <summary>
/// Abilities that work from more than one zone (batch 1014): Skyblade's Boon's "{2}{w}: return {this} to its owner's hand.
/// activate only if {this} is on the battlefield or in your graveyard" and Mister Immortal's "{2}{g}: return this card from your
/// graveyard or from exile to the battlefield tapped" (an ability limited to exile now works there).
/// </summary>
public sealed class ActivatedFromZonesTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Eager(), new Eager(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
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

    static bool CanActivate(Game game, ObjectId id) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == id);

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), Zone.Battlefield);
    }

    [Theory]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Exile, true)]
    [InlineData(Zone.Hand, false)]
    public void Mister_immortal_returns_from_the_graveyard_or_exile(Zone from, bool can)
    {
        var game = Start();
        Lands(game, "Forest", 3);
        var mister = Put(game, Cards.Named("Mister Immortal"), from);

        // Negative case: not from the hand.
        Assert.Equal(can, CanActivate(game, mister));
        if (!can)
            return;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mister), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(mister).Zone);
        Assert.True(game.State.Object(mister).Tapped);
    }

    [Theory]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Exile, false)]
    public void Skyblades_boon_returns_to_hand_from_the_graveyard_but_not_exile(Zone from, bool can)
    {
        var game = Start();
        Lands(game, "Plains", 3);
        var boon = Put(game, Cards.Named("Skyblade's Boon"), from);

        // Negative case: not from exile.
        Assert.Equal(can, CanActivate(game, boon));
        if (!can)
            return;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == boon), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(boon).Zone);
    }

    [Fact]
    public void Skyblades_boon_returns_to_hand_from_the_battlefield()
    {
        var game = Start();
        Lands(game, "Plains", 3);
        var bear = Put(game, Cards.Named("Grizzly Bears"), Zone.Battlefield);
        var boon = Put(game, Cards.Named("Skyblade's Boon"), Zone.Hand);
        game.MoveToZone(boon, Zone.Battlefield, P0, attachTo: bear);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == boon), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(boon).Zone);
    }
}
