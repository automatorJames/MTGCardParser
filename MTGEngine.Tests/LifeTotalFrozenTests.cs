using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Until end of turn, your life total can't change, and permanents you control gain hexproof and indestructible" (Flare of
/// Fortitude): no life gained or lost this turn, and the next turn it changes again.
/// </summary>
public sealed class LifeTotalFrozenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    [Fact]
    public void Flare_of_fortitude_holds_the_life_total_for_the_turn()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Plains"), 30));
        var game = GameExtensions.Started(deck, deck, new GreedyAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        for (var n = 0; n < 4; n++)
            Put(Cards.Basic("Plains"), Zone.Battlefield);
        var flare = Put(Cards.Named("Flare of Fortitude"), Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == flare), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        var life = game.State.Player(P0).Life;
        game.ChangeLife(P0, -5, "test");
        game.ChangeLife(P0, 3, "test");
        Assert.Equal(life, game.State.Player(P0).Life);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(2, P1));
        game.ChangeLife(P0, -5, "test");
        Assert.Equal(life - 5, game.State.Player(P0).Life);
    }
}
