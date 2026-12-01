using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixty-third engine round: exert as it attacks (with its "when you do"), devour, and compound costs.</summary>
public sealed class EngineRoundSixtyThreeTests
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

    [Fact]
    public void ExertingAhnCropChampionUntapsTheOthersAndKeepsItTappedNextTurn()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new PassiveAgent(), 0);
        var champion = Put(game, Cards.Named("Ahn-Crop Champion"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        // Both attack; the greedy player exerts the champion: "when you do, untap all other creatures you control."
        game.PlayTurn(new PlayerId(0));
        Assert.Contains(game.Log, x => x is KeywordActionTaken { Keyword: "Exert" } exerted && exerted.Object == champion);
        Assert.Equal(14, game.P1().Life);
        Assert.False(game.State.Object(bear).Tapped);
        Assert.True(game.State.Object(champion).Tapped);

        // The exerted champion doesn't untap during its controller's next untap step.
        game.PlayTurn(new PlayerId(1));
        var before = game.Log.Count;
        game.PlayTurn(new PlayerId(0));
        var turn = game.Log.Skip(before).ToList();
        Assert.DoesNotContain(turn, x => x is Untapped untapped && untapped.Object == champion);
        Assert.Contains(turn, x => x is AttackersDeclared declared && declared.Attackers.Contains(bear) && !declared.Attackers.Contains(champion));
    }

    [Fact]
    public void ExertingGlorybringerBurnsATargetAsATrigger()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new PassiveAgent(), 0);
        Put(game, Cards.Named("Glorybringer"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        // "When you do, it deals 4 damage to target non-Dragon creature an opponent controls."
        game.PlayTurn(new PlayerId(0));
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(16, game.P1().Life);
    }

    [Fact]
    public void DevourEatsAnyNumberOfCreaturesForCounters()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        var first = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var second = Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2), 0);

        // The greedy player sacrifices everything it may: two creatures, two counters for devour 1.
        var slime = Put(game, Cards.Named("Gluttonous Slime"), 0);
        Assert.Equal(Zone.Graveyard, game.State.Object(first).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
        Assert.Equal(2, game.State.Object(slime).CountersOf("+1/+1"));

        // Devour 2 with one creature left to eat (the slime): two counters.
        var mycoloth = Put(game, Cards.Named("Mycoloth"), 0);
        Assert.Equal(Zone.Graveyard, game.State.Object(slime).Zone);
        Assert.Equal(2, game.State.Object(mycoloth).CountersOf("+1/+1"));
    }
}
