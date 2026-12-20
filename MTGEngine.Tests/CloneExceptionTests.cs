namespace MTGEngine.Tests;

/// <summary>
/// "You may have this creature enter as a copy of a creature an opponent controls, except it's a faerie shapeshifter in
/// addition to its other types and it has flying" (Malleable Impostor): both exceptions apply to the copy, the flying too.
/// </summary>
public sealed class CloneExceptionTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        return id;
    }

    [Fact]
    public void Malleable_impostor_copies_with_both_exceptions()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 4), 1);

        var impostor = Put(game, Cards.Named("Malleable Impostor"), 0);
        game.CheckStateAndTriggers();

        var traits = Characteristics.Of(game.State, game.State.Object(impostor));
        Assert.Equal(2, traits.Power);
        Assert.Equal(4, traits.Toughness);
        Assert.Contains("Faerie", traits.Subtypes);
        Assert.True(traits.HasKeyword("Flying"));
    }
}
