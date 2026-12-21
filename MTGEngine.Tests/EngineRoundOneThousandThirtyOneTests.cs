using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyOneTests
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

    // Checkpoint r1030 (simulate): Illusionary Mask's ability resolved 82 times with no creature card in hand to cast, and
    // Muse Vessel's "choose a card exiled with this artifact" 38 times with none exiled with it.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Illusionary_mask_with_no_creature_in_hand_is_pointless(bool creatureInHand, bool pointless)
    {
        var game = Start();
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var mask = Put(game, Cards.Named("Illusionary Mask"), P0, Zone.Battlefield);
        if (creatureInHand)
            Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mask);

        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, activate));
    }

    [Fact]
    public void Muse_vessel_with_nothing_exiled_doesnt_choose_among_nothing()
    {
        var game = Start();
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var vessel = Put(game, Cards.Named("Muse Vessel"), P0, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));
        var second = game.State.Object(vessel).Card.Abilities.Select((a, i) => (a, i)).Where(x => x.a is ActivatedAbility).Last().i;
        var choose = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vessel && x.Index == second);

        Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, choose));
    }
}
