using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The forty-fourth engine round: amass.</summary>
public sealed class EngineRoundFortyFourTests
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        return game;
    }

    [Fact]
    public void AmassMakesAnArmyThenGrowsIt()
    {
        var game = Started();
        // The reminder text's "it's also a zombie" and "create a token first" aren't abilities of the card.
        Assert.DoesNotContain(Cards.Named("Lazotep Reaver").Abilities, a => a is StaticAbility or EffectLine);

        Put(game, Cards.Named("Lazotep Reaver"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var army = Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);
        Assert.Contains("Army", army.Card.Subtypes);
        Assert.Equal(1, army.CountersOf("+1/+1"));
        Assert.Equal(1, Characteristics.Of(game.State, army).Power);

        // A second amass grows the same army.
        Put(game, Cards.Named("Lazotep Reaver"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);
        Assert.Equal(2, game.State.Object(army.Id).CountersOf("+1/+1"));
    }

    [Fact]
    public void AmassZombiesMakesTheArmyAZombieAndTheArmyYouAmassedIsKnown()
    {
        var game = Started();
        for (var i = 0; i < 3; i++)
        {
            Put(game, Cards.Basic("Swamp"), 0);
            Put(game, Cards.Basic("Mountain"), 0);
        }
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 1, 1), 1);
        var brutality = Put(game, Cards.Named("Widespread Brutality"), 0, Zone.Hand);

        // "Amass zombies 2, then the army you amassed deals damage equal to its power to each non-army creature."
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == brutality), new PlayerId(0));
        game.ResolveStack();

        var army = Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);
        var traits = Characteristics.Of(game.State, army);
        Assert.Contains("Zombie", traits.Subtypes);
        Assert.Equal(2, traits.Power);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }
}
