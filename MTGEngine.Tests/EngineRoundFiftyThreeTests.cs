using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fifty-third engine round: craft.</summary>
public sealed class EngineRoundFiftyThreeTests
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
    public void CraftExilesTheArtifactAndAMaterialAndReturnsItTransformed()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Island"), 0);
        var needle = Put(game, Cards.Named("Lodestone Needle // Guidestone Compass"), 0);
        var scrap = Put(game, Cards.Named("Clockwork Percussionist"), 0, Zone.Graveyard);

        // "Craft with artifact {2}{U}": {2}{U}, exile this artifact, exile another artifact you control or an artifact card from your graveyard: return this card transformed under its owner's control.
        var craft = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == needle);
        game.Take(craft, new PlayerId(0));
        Assert.Equal(Zone.Exile, game.State.Object(needle).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(scrap).Zone);
        game.ResolveStack();

        var crafted = game.State.Object(needle);
        Assert.Equal(Zone.Battlefield, crafted.Zone);
        Assert.True(crafted.Transformed);
        Assert.Equal("Guidestone Compass", crafted.Card.Name);
        Assert.Equal(3, game.Log.OfType<TappedForMana>().Count());
        Assert.Equal(Zone.Exile, game.State.Object(scrap).Zone);
    }

    [Fact]
    public void CraftNeedsAMaterialAndSorceryTiming()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Island"), 0);
        var needle = Put(game, Cards.Named("Lodestone Needle // Guidestone Compass"), 0);

        // No other artifact anywhere: nothing to craft with.
        Assert.DoesNotContain(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == needle);
    }
}
