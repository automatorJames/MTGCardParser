using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"{4}: put this card from your hand onto the battlefield" (Talon Gates of Madara): an ability activated from the hand, any time there's priority.</summary>
public sealed class FromHandAbilityTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    [Fact]
    public void Talon_gates_puts_itself_onto_the_battlefield_from_hand()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Plains"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P1));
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
        var gates = Put(Cards.Named("Talon Gates of Madara"), Zone.Hand);

        var activate = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == gates).ToList();
        Assert.NotEmpty(activate);
        game.Take(activate[0], P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.Equal(Zone.Battlefield, game.State.Object(gates).Zone);
    }
}
