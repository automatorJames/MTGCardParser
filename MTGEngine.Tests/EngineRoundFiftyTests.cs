using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fiftieth engine round: separating cards into piles and choosing one.</summary>
public sealed class EngineRoundFiftyTests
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
    public void FactOrFictionPutsOnePileInHandAndTheOtherInTheGraveyard()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new GreedyAgent(attacks: false), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        var spell = Put(game, Cards.Named("Fact or Fiction"), 0, Zone.Hand);
        var library = game.P0().Library.Count;

        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == spell), new PlayerId(0));
        game.ResolveStack();

        Assert.Equal(library - 5, game.P0().Library.Count);
        // The five revealed cards went to the hand and the graveyard, and the spell itself to the graveyard.
        Assert.Equal(5 + 1, game.P0().Hand.Count + game.P0().Graveyard.Count);
        Assert.Equal(Zone.Graveyard, game.State.Object(spell).Zone);
    }
}
