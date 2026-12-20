using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"When this creature enters, if a creature entered the battlefield under an opponent's control this turn, create a 3/3 green tyranid warrior creature token with trample" (Lictor).</summary>
public sealed class TimingEnteredUnderOpponentTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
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

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Lictor_makes_a_warrior_only_after_an_opposing_creature_entered(int whose, int warriors)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Grizzly Bears"), whose);
        Settle(game);
        Put(game, Cards.Named("Lictor"), 0);
        Settle(game);

        Assert.Equal(warriors, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Tyranid")));
    }
}
