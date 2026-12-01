using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fifty-first engine round: "repeat this process".</summary>
public sealed class EngineRoundFiftyOneTests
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
    public void CultivatorColossusRepeatsWhileLandsKeepComing()
    {
        // A library of bears: each repeat draws one, so the process stops when the hand has no land left.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Vanilla("Bear", "{1}{G}", 2, 2), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0, Zone.Hand);

        // "When this creature enters, you may put a land card from your hand onto the battlefield tapped. If you do, draw a card and repeat this process."
        Put(game, Cards.Named("Cultivator Colossus"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Card.IsLand));
        Assert.True(game.BattlefieldOf(0).Where(x => x.Card.IsLand).All(x => x.Tapped));
        Assert.Equal(3, game.P0().Hand.Count);
        Assert.Equal(17, game.P0().Library.Count);
    }

    [Fact]
    public void ProfessorOnyxRepeatsSixMoreTimes()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        var onyx = Put(game, Cards.Named("Professor Onyx"), 0);
        game.Emit(new CountersChanged(onyx, "loyalty", 3));

        // "[-8]: each opponent may discard a card. If they don't, they lose 3 life. Repeat this process six more times." The opponent's hand is empty.
        var ultimate = game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>().Single(x => x.Source == onyx && x.Text.StartsWith("[-8]"));
        game.Take(ultimate, new PlayerId(0));
        game.ResolveStack();

        Assert.Equal(20 - 7 * 3, game.P1().Life);
    }
}
