using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"If you would gain life while you have 5 or less life, you gain twice that much life instead" (Phial of Galadriel): a standing replacement under its static's condition.</summary>
public sealed class ConditionalStandingReplacementTests
{
    static readonly PlayerId P0 = new(0);

    [Theory]
    [InlineData(5, 9)]
    [InlineData(6, 8)]
    public void Phial_doubles_life_gained_only_at_five_or_less(int life, int after)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Plains"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 7);
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named("Phial of Galadriel"), P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test"));

        game.ChangeLife(P0, 2, "gain");

        Assert.Equal(after, game.State.Player(P0).Life);
    }
}
