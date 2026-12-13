using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and thirty-three (override batch 421): Cathedral of Serra, Unholy Citadel - white or black legendary creatures
/// you control have "bands with other legendary creatures" (as round 524's lands).
/// </summary>
public sealed class EngineRoundFiveHundredThirtyThreeTests
{
    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Attack(string land, string legendCost)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 20)), new GreedyAgent(attacks: true), new GreedyAgent());
        Put(game, Cards.Named(land), 0);
        Put(game, Cards.Vanilla("Lord", legendCost, 3, 3) with { Supertypes = ["Legendary"] }, 0);
        Put(game, Cards.Vanilla("Hermit", "{2}{G}", 2, 2) with { Supertypes = ["Legendary"] }, 0);
        game.PlayTurn(new PlayerId(0));
        return game;
    }

    [Theory]
    [InlineData("Cathedral of Serra", "{2}{W}")]
    [InlineData("Unholy Citadel", "{2}{B}")]
    public void ItsColorsLegendBandsWithTheOthers(string land, string cost)
    {
        var game = Attack(land, cost);

        Assert.Equal(2, Assert.Single(game.Log.OfType<BandFormed>()).Members.Count);
    }

    [Theory]
    [InlineData("Cathedral of Serra", "{2}{B}")]
    [InlineData("Unholy Citadel", "{2}{W}")]
    public void NotAnotherColorsLegend(string land, string cost)
    {
        var game = Attack(land, cost);

        Assert.NotEmpty(game.Log.OfType<AttackersDeclared>());
        Assert.Empty(game.Log.OfType<BandFormed>());
    }
}
