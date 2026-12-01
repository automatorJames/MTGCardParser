using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fifty-second engine round: zones named together ("their graveyard or hand"), and playing an exiled card until the end of your next turn.</summary>
public sealed class EngineRoundFiftyTwoTests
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Vanilla("Bear", "{1}{G}", 2, 2), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new GreedyAgent(attacks: false), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), 0);
        return game;
    }

    [Fact]
    public void ScroungeTakesTheArtifactCardTheOpponentChoosesFromTheirGraveyard()
    {
        var game = Started();
        var relic = Put(game, Cards.Named("Lodestone Needle // Guidestone Compass"), 1, Zone.Graveyard);
        Put(game, Cards.Vanilla("Dead Bear", "{1}{G}", 2, 2), 1, Zone.Graveyard);
        var scrounge = Put(game, Cards.Named("Scrounge"), 0, Zone.Hand);

        // "Target opponent chooses an artifact card in their graveyard. Put that card onto the battlefield under your control."
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == scrounge), new PlayerId(0));
        game.ResolveStack();

        var taken = game.State.Object(relic);
        Assert.Equal(Zone.Battlefield, taken.Zone);
        Assert.Equal(new PlayerId(0), taken.Controller);
        Assert.Single(game.P1().Graveyard);
    }

    [Fact]
    public void ClockworkPercussionistsExiledCardCanBePlayedThisTurn()
    {
        var game = Started();
        var drummer = Put(game, Cards.Named("Clockwork Percussionist"), 0);
        var top = game.P0().Library[0];

        // "When this creature dies, exile the top card of your library. You may play it until the end of your next turn."
        game.MoveToZone(drummer, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(Zone.Exile, game.State.Object(top).Zone);
        Assert.Contains(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == top);
    }
}
