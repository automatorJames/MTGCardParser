using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Once during each of your turns, you may cast a creature spell from your graveyard" (Karador, Ghost Chieftain), lowered by the
/// grammar now (OncePerTurnCast): a creature card in your graveyard may be cast during your turn, one a turn.
/// </summary>
public sealed class OncePerTurnCastTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        return game;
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

    static CardDefinition Creature(string name)
    {
        var mana = ManaCost.Parse("{G}");
        return new(name, mana, [], ["Creature"], [], 1, 1, null, [], [], [.. mana.Colored.Keys]);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    [Fact]
    public void Karador_casts_one_creature_from_the_graveyard_a_turn()
    {
        var game = Started();
        Put(game, Cards.Named("Karador, Ghost Chieftain"), Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), Zone.Battlefield);
        var elf = Put(game, Creature("Elf"), Zone.Graveyard);
        var bear = Put(game, Creature("Bear"), Zone.Graveyard);
        Settle(game);

        Assert.True(CanCast(game, elf));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == elf), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Objects[elf].Zone);
        Assert.False(CanCast(game, bear));
    }

    [Fact]
    public void Karador_lets_nothing_be_cast_from_the_graveyard_on_an_opponents_turn()
    {
        var game = Started();
        Put(game, Cards.Named("Karador, Ghost Chieftain"), Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), Zone.Battlefield);
        var elf = Put(game, Creature("Elf") with { Keywords = ["Flash"] }, Zone.Graveyard);
        game.Emit(new TurnBegan(2, new PlayerId(1)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(1)));
        Settle(game);

        Assert.False(CanCast(game, elf));
    }
}
