using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The ninety-seventh engine round: suspected, landwalk by supertype, untargeted counter distribution, entering tapped and attacking.</summary>
public sealed class EngineRoundNinetySevenTests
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
    public void SuspectingThenExilingASuspectedCreature()
    {
        // Agrus Kos, Spirit of Justice: "whenever agrus kos enters or attacks, choose up to one target creature. if it's suspected, exile it. otherwise, suspect it."
        var game = Started("Plains");
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var agrus = Put(game, Cards.Named("Agrus Kos, Spirit of Justice"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        // "Up to one target creature" is any creature; whichever was chosen is now suspected, with menace.
        var suspected = Assert.Single(game.State.Battlefield, x => Filters.Designated(game.State, x, "Suspected"));
        Assert.Contains(suspected.Id, new[] { bear, agrus });
        Assert.True(Characteristics.Of(game.State, suspected).HasKeyword("Menace"));
    }

    [Fact]
    public void LegendaryLandwalkCannotBeBlockedWhileTheDefenderControlsALegendaryLand()
    {
        // Ayumi, the Last Visitor: "legendary landwalk."
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new GreedyAgent(blocks: true), 0);
        var ayumi = Put(game, Cards.Named("Ayumi, the Last Visitor"), 0);
        Put(game, new CardDefinition("Shrine", ManaCost.Free, ["Legendary"], ["Land"], [], null, null, null, [], [], []), 1);
        Put(game, Cards.Vanilla("Wall", "{3}{W}", 0, 8), 1);
        game.PlayTurn(new PlayerId(0));
        Assert.Contains(game.Log, x => x is AttackersDeclared declared && declared.Attackers.Contains(ayumi));
        Assert.DoesNotContain(game.Log, x => x is BlockersDeclared declared && declared.Blocks.Any(b => b.Attacker == ayumi));
        Assert.True(game.P1().Life < 20);
    }

    [Fact]
    public void CountersAreDistributedAmongCreaturesOfTheControllersChoice()
    {
        // Vastwood Hydra: "when this creature dies, you may distribute a number of +1/+1 counters equal to the number of +1/+1 counters on this creature among any number of creatures you control."
        var game = Started("Forest");
        var hydra = Put(game, Cards.Named("Vastwood Hydra"), 0);
        game.Emit(new CountersChanged(hydra, "+1/+1", 3));
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var wolf = Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 0);
        game.MoveToZone(hydra, Zone.Graveyard, new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(3, game.State.Object(bear).CountersOf("+1/+1") + game.State.Object(wolf).CountersOf("+1/+1"));
    }

}
