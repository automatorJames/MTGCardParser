using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The ninety-fifth engine round: snow mana spent.</summary>
public sealed class EngineRoundNinetyFiveTests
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

    static readonly CardDefinition SnowIsland = new("Snow-Covered Island", ManaCost.Free, ["Basic", "Snow"], ["Land"], ["Island"], null, null, null, [], [], []);

    [Fact]
    public void TheAmountOfSnowManaSpentIsCounted()
    {
        // Graven Lore, {3}{U}{U}: "scry x, where x is the amount of {S} spent to cast this spell. draw three cards."
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 3; i++)
            Put(game, SnowIsland, 0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), 0);
        var lore = Put(game, Cards.Named("Graven Lore"), 0, Zone.Hand);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == lore), new PlayerId(0));
        game.ResolveStack();

        Assert.Equal(3, Assert.Single(game.Log.OfType<CastOptionsChosen>(), x => x.Spell == lore).Spent.Snow);
        var scry = Assert.Single(game.Log.OfType<Scryed>());
        Assert.Equal(3, scry.Top.Count + scry.Bottom.Count);
    }
}
