using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyThreeTests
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

    // Batch 1032: after Ad Nauseam emptied its library the bot cast Spoils of the Vault twice, finding nothing.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Bot_doesnt_dig_in_an_empty_library(bool empty, bool nothing)
    {
        var game = Start();
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var spoils = Put(game, Cards.Named("Spoils of the Vault"), P0, Zone.Hand);
        if (empty)
            foreach (var id in game.State.Player(P0).Library.ToList())
                game.MoveToZone(id, Zone.Exile);
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spoils);

        Assert.Equal(nothing, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, cast));
    }
}
