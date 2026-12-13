using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and twenty-four (override batch 412): Mountain Stronghold, Seafarer's Quay, Adventurers' Guildhouse - legendary
/// creatures of their color have "bands with other legendary creatures": the legendary attackers attack as one band.
/// </summary>
public sealed class EngineRoundFiveHundredTwentyFourTests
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

    static (Game Game, ObjectId Red, ObjectId White, ObjectId Plain) Attack(bool stronghold)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 20)), new GreedyAgent(attacks: true), new GreedyAgent());
        if (stronghold)
            Put(game, Cards.Named("Mountain Stronghold"), 0);
        var red = Put(game, Cards.Vanilla("Warlord", "{2}{R}", 3, 3) with { Supertypes = ["Legendary"] }, 0);
        var white = Put(game, Cards.Vanilla("Paladin", "{2}{W}", 2, 2) with { Supertypes = ["Legendary"] }, 0);
        var plain = Put(game, Cards.Vanilla("Soldier", "{1}{W}", 2, 2), 0);
        game.PlayTurn(new PlayerId(0));
        return (game, red, white, plain);
    }

    [Fact]
    public void TheLegendsBand()
    {
        var (game, red, white, plain) = Attack(stronghold: true);

        var band = Assert.Single(game.Log.OfType<BandFormed>()).Members;
        Assert.Contains(red, band);
        Assert.Contains(white, band);
        Assert.DoesNotContain(plain, band);
    }

    [Fact]
    public void NotWithoutIt()
    {
        var (game, _, _, _) = Attack(stronghold: false);

        Assert.Empty(game.Log.OfType<BandFormed>());
    }
}
