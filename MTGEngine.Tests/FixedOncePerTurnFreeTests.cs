using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Once each turn, you may pay {0} rather than pay the mana cost for a colorless spell you cast from your hand" (Darksteel
/// Monolith): the first colorless spell from hand each turn may be free, the second may not, nor a colored one.
/// </summary>
public sealed class FixedOncePerTurnFreeTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static CardDefinition Artifact(string name, string cost) =>
        new(name, ManaCost.Parse(cost), [], ["Artifact"], [], null, null, null, [], [], [.. ManaCost.Parse(cost).Colored.Keys]);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(c => c.Card == card);

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void OnlyTheFirstColorlessSpellFromHandIsFree()
    {
        var game = Started();
        Put(game, Cards.Named("Darksteel Monolith"));
        var first = Put(game, Artifact("First", "{5}"), Zone.Hand);
        var second = Put(game, Artifact("Second", "{5}"), Zone.Hand);
        var blue = Put(game, Artifact("Blue", "{U}"), Zone.Hand);

        Assert.True(Castable(game, first));
        Assert.False(Castable(game, blue));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == first), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(first)?.Zone);
        Assert.False(Castable(game, second));
    }
}
