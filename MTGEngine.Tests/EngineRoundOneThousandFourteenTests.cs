using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFourteenTests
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

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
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

    // Batch 1013: Captain's Hook ("whenever this equipment becomes unattached from a permanent, destroy that permanent")
    // moved to another creature left the first alive: only a plain unattach was seen.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Captains_Hook_moved_destroys_what_it_left(bool moved)
    {
        var game = Start();
        var hook = Put(game, Cards.Named("Captain's Hook"), P0, Zone.Battlefield);
        var first = Put(game, Cards.Vanilla("First Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        var second = Put(game, Cards.Vanilla("Second Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        game.Emit(new Attached(hook, first));
        Settle(game);
        // Negative case: attached the first time (from nothing), nothing is destroyed.
        if (moved)
            game.Emit(new Attached(hook, second));
        Settle(game);
        Assert.Equal(!moved, game.State.Object(first) is { Zone: Zone.Battlefield });
        Assert.Equal(Zone.Battlefield, game.State.Object(second).Zone);
    }

    // Batch 1013: Search cast Vona's Hunger ("each opponent sacrifices a creature") at a player with no creatures, for nothing.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void An_edict_at_a_player_with_no_creatures_is_wasted(bool theyHaveOne, bool wasted)
    {
        var game = Start();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var hunger = Put(game, Cards.Named("Vona's Hunger"), P0, Zone.Hand);
        // Negative case: with a creature of theirs to sacrifice, it's worth casting.
        if (theyHaveOne)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == hunger);
        Assert.Equal(wasted, MTGEngine.Agents.Heuristics.Restraint.SpellWasted(game.State, P0, cast));
    }
}
