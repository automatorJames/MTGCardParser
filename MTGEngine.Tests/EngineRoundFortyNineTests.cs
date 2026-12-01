using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The forty-ninth engine round: job select and living weapon.</summary>
public sealed class EngineRoundFortyNineTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    [Theory]
    [InlineData("Warrior's Sword", "Hero", 1)]
    public void TheEquipmentEntersAttachedToATokenItMakes(string name, string subtype, int power)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        var equipment = Put(game, Cards.Named(name), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var token = Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);
        Assert.Contains(subtype, token.Card.Subtypes);
        Assert.Equal(power, token.Card.Power);
        Assert.Equal(token.Id, game.State.Object(equipment).AttachedTo);
    }

    [Fact]
    public void LivingWeaponMakesAGermThatDiesWithNothingToHold()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        Put(game, Cards.Named("Bonehoard"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        // A 0/0 germ with no creature cards in graveyards to grow it: made, attached, then gone to state-based actions.
        Assert.Contains(game.Log, x => x is ObjectCreated created && created.Object.Card.Subtypes.Contains("Germ"));
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.Card.IsToken);
    }
}
