using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "The next sorcery spell you cast this turn can be cast as though it had flash" (Quicken): one spell, the next that fits,
/// whether or not it needed the permission; the one after it is cast at sorcery speed again.
/// </summary>
public sealed class NextSpellFlashTests
{
    static readonly PlayerId P0 = new(0);

    static (Game Game, Func<CardDefinition, Zone, ObjectId> Put) Started()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        for (var n = 0; n < 7; n++)
            Put(Cards.Basic("Island"), Zone.Battlefield);
        return (game, Put);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static void CastAndResolve(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void Quicken_lets_only_the_next_sorcery_be_cast_at_instant_speed()
    {
        var (game, put) = Started();
        var quicken = put(Cards.Named("Quicken"), Zone.Hand);
        var first = put(Cards.Named("Divination"), Zone.Hand);
        var second = put(Cards.Named("Divination"), Zone.Hand);
        CastAndResolve(game, quicken);

        game.Emit(new StepBegan(Step.End, P0));
        Assert.True(CanCast(game, first));
        Assert.True(CanCast(game, second));
        CastAndResolve(game, first);
        Assert.False(CanCast(game, second));
    }

    [Fact]
    public void A_sorcery_cast_at_sorcery_speed_uses_the_permission_up()
    {
        var (game, put) = Started();
        var quicken = put(Cards.Named("Quicken"), Zone.Hand);
        var first = put(Cards.Named("Divination"), Zone.Hand);
        var second = put(Cards.Named("Divination"), Zone.Hand);
        CastAndResolve(game, quicken);
        CastAndResolve(game, first);

        game.Emit(new StepBegan(Step.End, P0));
        Assert.False(CanCast(game, second));
    }
}
