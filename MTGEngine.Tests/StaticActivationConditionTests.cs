using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Activation conditions: planeswalker types the grammar lacked ("activate only if you control a yanggu planeswalker", Sacred White Deer), and a second window repeating "only" ("activate only if you control no creatures and only during your turn", Defenders of Humanity).</summary>
public sealed class StaticActivationConditionTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        return id;
    }

    [Theory]
    [InlineData("Yanggu", true)]
    [InlineData("Jace", false)]
    public void Sacred_white_deer_needs_a_yanggu(string type, bool offered)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Forest"));
        var deer = Put(game, Cards.Named("Sacred White Deer"));
        game.Emit(new SummoningSicknessCleared(P0));
        Put(game, Cards.Named("Jace Beleren") with { Subtypes = [type] });

        Assert.Equal(offered, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == deer));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void Defenders_of_humanity_needs_your_turn_and_no_creatures(bool yourTurn, bool creature, bool offered)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        if (!yourTurn)
            game.Emit(new TurnBegan(2, new PlayerId(1)));
        game.Emit(new StepBegan(Step.Main1, yourTurn ? P0 : new PlayerId(1)));
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Plains"));
        var defenders = Put(game, Cards.Named("Defenders of Humanity"));
        if (creature)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));

        Assert.Equal(offered, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == defenders));
    }
}
