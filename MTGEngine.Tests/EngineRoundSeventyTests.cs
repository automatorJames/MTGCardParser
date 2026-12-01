using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventieth engine round: soulbond.</summary>
public sealed class EngineRoundSeventyTests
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

    static Game Started(string land, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void ASoulbondCreaturePairsAsItEntersAndThePairEndsWhenOneDies()
    {
        // Druid's Familiar, a 2/2 with soulbond: "as long as this creature is paired with another creature, each of those creatures gets +2/+2."
        var game = Started("Forest");
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var familiar = Put(game, Cards.Named("Druid's Familiar"), 0, Zone.Hand);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == familiar), new PlayerId(0));
        game.ResolveStack();
        game.CheckStateAndTriggers();

        Assert.Equal(bear, game.State.Object(familiar).PairedWith);
        Assert.Equal(familiar, game.State.Object(bear).PairedWith);
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(familiar)).Power);
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(bear)).Power);

        game.MoveToZone(bear, Zone.Graveyard, new PlayerId(0));
        game.CheckStateAndTriggers();
        Assert.Null(game.State.Object(familiar).PairedWith);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(familiar)).Power);
    }

    [Fact]
    public void WithoutASoulbondCreatureNothingPairs()
    {
        var game = Started("Forest");
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var other = Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2), 0);
        game.CheckStateAndTriggers();
        Assert.Null(game.State.Object(other).PairedWith);
    }
}
