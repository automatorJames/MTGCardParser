using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"You may have this land enter tapped. If you do, you get two rad counters" (Mariposa Military Base): the choice is made as it enters; tapped and two rad counters, or neither.</summary>
public sealed class EnterTappedIfYouDoTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Answering(bool yes) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is YesNo ? new DecisionResponse(Yes: yes) : decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mariposa_enters_tapped_with_rad_counters_or_untapped_without(bool yes)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Plains"), 30));
        var game = GameExtensions.Started(deck, deck, new Answering(yes), new PassiveAgent(), 7);
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named("Mariposa Military Base"), P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);

        Assert.Equal(yes, game.State.Object(id).Tapped);
        Assert.Equal(yes ? 2 : 0, game.State.Player(P0).CountersOf("rad"));
    }
}
