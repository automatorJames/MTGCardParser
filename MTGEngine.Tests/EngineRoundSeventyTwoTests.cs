using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventy-second engine round: opening-hand choices.</summary>
public sealed class EngineRoundSeventyTwoTests
{
    [Fact]
    public void ALeylineInTheOpeningHandBeginsOnTheBattlefield()
    {
        // Leyline of Anticipation: "if this card is in your opening hand, you may begin the game with it on the battlefield."
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named("Leyline of Anticipation"), 1), (Cards.Basic("Island"), 19)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 7);
        var leyline = Assert.Single(game.BattlefieldOf(0));
        Assert.Equal("Leyline of Anticipation", leyline.Card.Name);
        Assert.Equal(6, game.P0().Hand.Count);
    }

    [Fact]
    public void ARevealedChancellorDrainsAtTheFirstUpkeep()
    {
        // Chancellor of the Dross: "you may reveal this card from your opening hand. If you do, at the beginning of the first upkeep, each opponent loses 3 life, then you gain life equal to the life lost this way."
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named("Chancellor of the Dross"), 1), (Cards.Basic("Swamp"), 19)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 7);
        Assert.Contains(game.Log, x => x is Note note && note.Text.Contains("revealed from the opening hand"));
        Assert.Single(game.State.DelayedTriggers);

        game.PlayTurn(new PlayerId(0));
        Assert.Equal(17, game.P1().Life);
        Assert.Equal(23, game.P0().Life);
    }
}
