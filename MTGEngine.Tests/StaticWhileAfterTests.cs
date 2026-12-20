using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>A static ability with its condition last, for a predicate with no duration of its own: "this creature can block an additional creature each combat as long as you're the monarch" (Entourage of Trest).</summary>
public sealed class StaticWhileAfterTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        return id;
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Entourage_of_trest_blocks_an_additional_creature_while_youre_the_monarch(bool monarch, int extra)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var entourage = Put(game, Cards.Named("Entourage of Trest"));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        // (It makes you the monarch as it enters.)
        if (!monarch)
            game.Emit(new BecameMonarch(P1));

        Assert.Equal(extra, Characteristics.Of(game.State, game.State.Object(entourage)).ExtraBlocks);
    }
}
