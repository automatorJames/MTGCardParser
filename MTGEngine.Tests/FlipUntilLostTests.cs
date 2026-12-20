using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "At the beginning of combat on your turn, flip a coin until you lose a flip. Whenever a player wins a coin flip, draw a card"
/// (Zndrsplt, Eye of Wisdom): flips until the first lost one, a card for each one won.
/// </summary>
public sealed class FlipUntilLostTests
{
    static readonly PlayerId P0 = new(0);

    [Fact]
    public void Zndrsplt_flips_until_a_loss_and_draws_for_each_win()
    {
        var anyWon = false;
        for (var seed = 1; seed <= 8; seed++)
        {
            var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
            var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], seed: seed, handSize: 0, shuffle: false);
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, Cards.Named("Zndrsplt, Eye of Wisdom"), P0, P0, Zone.Hand)));
            game.MoveToZone(id, Zone.Battlefield, P0);

            game.Emit(new StepBegan(Step.BeginCombat, P0));
            game.CheckStateAndTriggers();
            while (game.State.Stack.Count > 0)
            {
                game.ResolveStack();
                game.CheckStateAndTriggers();
            }

            var flips = game.State.ThisTurnEventList.OfType<MTGEngine.Core.ChoiceMade>().Where(x => x.Prompt == "flip").Select(x => x.Choice).ToList();
            Assert.NotEmpty(flips);
            Assert.Equal("lost", flips[^1]);
            Assert.DoesNotContain("lost", flips.Take(flips.Count - 1));
            Assert.Equal(flips.Count - 1, game.State.Player(P0).Hand.Count);
            anyWon |= flips.Count > 1;
        }
        Assert.True(anyWon);
    }
}
