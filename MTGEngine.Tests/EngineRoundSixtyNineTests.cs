using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixty-ninth engine round: ascend and the city's blessing.</summary>
public sealed class EngineRoundSixtyNineTests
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
    public void TenPermanentsWithAscendGiveTheCitysBlessing()
    {
        // Arch of Orazca: ascend; "{5}, {t}: draw a card. Activate only if you have the city's blessing."
        var game = Started("Plains", lands: 5);
        var arch = Put(game, Cards.Named("Arch of Orazca"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Vanilla($"Bear {i}", "{1}{G}", 2, 2), 0);
        game.CheckStateAndTriggers();
        Assert.False(game.P0().CitysBlessing);
        Assert.DoesNotContain(game.LegalActions(new PlayerId(0)), x => x is ActivateAbility activate && activate.Source == arch);

        // The tenth permanent: the blessing, for the rest of the game, and the ability opens up.
        Put(game, Cards.Vanilla("Tenth", "{1}{G}", 2, 2), 0);
        game.CheckStateAndTriggers();
        Assert.True(game.P0().CitysBlessing);
        var hand = game.P0().Hand.Count;
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == arch), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void DuskChargerGrowsWithTheBlessing()
    {
        // Dusk Charger, a 3/3 with ascend: "this creature gets +2/+2 as long as you have the city's blessing."
        var game = Started("Swamp", lands: 6);
        var charger = Put(game, Cards.Named("Dusk Charger"), 0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Vanilla($"Bear {i}", "{1}{G}", 2, 2), 0);
        game.CheckStateAndTriggers();
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(charger)).Power);

        Put(game, Cards.Vanilla("Tenth", "{1}{G}", 2, 2), 0);
        game.CheckStateAndTriggers();
        Assert.Equal(5, Characteristics.Of(game.State, game.State.Object(charger)).Power);
    }
}
