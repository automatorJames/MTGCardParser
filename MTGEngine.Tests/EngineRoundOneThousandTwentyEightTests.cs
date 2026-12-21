using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyEightTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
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

    // Batch 1027: at 3 life against a lethal Griselbrand, Search cast Gerrard's Verdict with Caves of Koilos, its only white
    // source, and couldn't cast Dromar's Charm's "you gain 5 life".
    [Theory]
    [InlineData(3, true)]
    [InlineData(9, false)]
    public void Bot_keeps_mana_for_the_life_gain_that_survives(int life, bool held)
    {
        var game = Start();
        foreach (var land in new[] { "Caves of Koilos", "Swamp", "Island", "Island" })
            Put(game, land == "Caves of Koilos" ? Cards.Named(land) : Cards.Basic(land), P0, Zone.Battlefield);
        var verdict = Put(game, Cards.Named("Gerrard's Verdict"), P0, Zone.Hand);
        Put(game, Cards.Named("Dromar's Charm"), P0, Zone.Hand);
        Put(game, Cards.Named("Griselbrand"), P1, Zone.Battlefield);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == verdict);

        Assert.Equal(held, MTGEngine.Agents.Heuristics.Restraint.SpendsLifeSaver(game.State, P0, cast));
    }
}
