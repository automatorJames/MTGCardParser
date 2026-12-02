using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventy-eighth engine round: attack requirements about the other attackers, and "if it attacked during your last turn".</summary>
public sealed class EngineRoundSeventyEightTests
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

    static Game Attacking(string land) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new PassiveAgent(), 0);

    static IEnumerable<ObjectId> Attackers(Game game) => game.Log.OfType<AttackersDeclared>().SelectMany(x => x.Attackers);

    [Fact]
    public void OkkStaysHomeUnlessACreatureWithGreaterPowerAlsoAttacks()
    {
        // Okk, a 4/4: "this creature can't attack unless a creature with greater power also attacks."
        var game = Attacking("Mountain");
        var okk = Put(game, Cards.Named("Okk"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        game.PlayTurn(new PlayerId(0));
        Assert.Contains(bear, Attackers(game));
        Assert.DoesNotContain(okk, Attackers(game));

        var again = Attacking("Mountain");
        var okk2 = Put(again, Cards.Named("Okk"), 0);
        var giant = Put(again, Cards.Vanilla("Giant", "{4}{R}", 5, 5), 0);
        again.PlayTurn(new PlayerId(0));
        Assert.Contains(giant, Attackers(again));
        Assert.Contains(okk2, Attackers(again));
    }

    [Fact]
    public void OrcishConscriptsNeedTwoOtherAttackers()
    {
        // Orcish Conscripts: "this creature can't attack unless at least two other creatures attack."
        var game = Attacking("Mountain");
        var conscripts = Put(game, Cards.Named("Orcish Conscripts"), 0);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        game.PlayTurn(new PlayerId(0));
        Assert.DoesNotContain(conscripts, Attackers(game));

        var again = Attacking("Mountain");
        var conscripts2 = Put(again, Cards.Named("Orcish Conscripts"), 0);
        Put(again, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Put(again, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        again.PlayTurn(new PlayerId(0));
        Assert.Contains(conscripts2, Attackers(again));
    }

    [Fact]
    public void OkkBlocksOnlyAlongsideACreatureWithGreaterPower()
    {
        // Okk: "this creature can't block unless a creature with greater power also blocks." The defender blocks whatever it can profitably.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 20)), new GreedyAgent(attacks: true), new GreedyAgent(blocks: true), 0);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var okk = Put(game, Cards.Named("Okk"), 1);
        game.PlayTurn(new PlayerId(0));
        Assert.Contains(game.Log, x => x is BlockersDeclared);
        Assert.DoesNotContain(game.Log, x => x is BlockersDeclared declared && declared.Blocks.Any(b => b.Blocker == okk));

        var again = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 20)), new GreedyAgent(attacks: true), new GreedyAgent(blocks: true), 0);
        Put(again, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Put(again, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var okk2 = Put(again, Cards.Named("Okk"), 1);
        var giant = Put(again, Cards.Vanilla("Giant", "{4}{R}", 5, 5), 1);
        again.PlayTurn(new PlayerId(0));
        Assert.Contains(again.Log, x => x is BlockersDeclared declared && declared.Blocks.Any(b => b.Blocker == giant) && declared.Blocks.Any(b => b.Blocker == okk2));
    }

    [Fact]
    public void GiantTurtleCantAttackIfItAttackedDuringYourLastTurn()
    {
        // Giant Turtle: "this creature can't attack if it attacked during your last turn."
        var game = Attacking("Forest");
        var turtle = Put(game, Cards.Named("Giant Turtle"), 0);
        game.PlayTurn(new PlayerId(0));
        Assert.Equal(1, Attackers(game).Count(x => x == turtle));

        game.PlayTurn(new PlayerId(1));
        game.PlayTurn(new PlayerId(0));
        Assert.Equal(1, Attackers(game).Count(x => x == turtle));

        // The turn after that, it may attack again.
        game.PlayTurn(new PlayerId(1));
        game.PlayTurn(new PlayerId(0));
        Assert.Equal(2, Attackers(game).Count(x => x == turtle));
    }
}
