namespace MTGEngine.Tests;

/// <summary>Conditions on how things are and counts of what was done, read by the rules and not from overrides.</summary>
public sealed class StateReadingTests
{
    static readonly PlayerId P0 = new(0);

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Plain(), new Plain(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    sealed class Plain : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, int owner = 0)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, new(owner), position: 0);
        return id;
    }

    /// <summary>Two Forests and an Island are two names, where they counted as three lands.</summary>
    [Fact]
    public void Awakened_Amalgam_counts_names()
    {
        var game = Start();
        var amalgam = Put(game, Cards.Named("Awakened Amalgam"));
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Island"));
        var stats = Characteristics.Of(game.State, game.State.Object(amalgam));
        Assert.Equal((2, 2), (stats.Power, stats.Toughness));
    }
}
