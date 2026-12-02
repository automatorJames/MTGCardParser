using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eighty-first engine round: harmonize.</summary>
public sealed class EngineRoundEightyOneTests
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

    static List<CastSpell> Casts(Game game, ObjectId card) =>
        game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Where(x => x.Card == card).ToList();

    [Fact]
    public void HarmonizeCastsFromTheGraveyardTappingACreatureToReduceTheCost()
    {
        // Wild Ride, {R}, harmonize {4}{R}: "target creature gets +3/+0 and gains haste until end of turn."
        var game = Started("Mountain");
        var ride = Put(game, Cards.Named("Wild Ride"), 0, Zone.Graveyard);
        Assert.Empty(Casts(game, ride));

        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0);
        var cast = Assert.Single(Casts(game, ride));
        Assert.Equal(-32, cast.Alternative);
        game.Take(cast, new PlayerId(0));
        game.ResolveStack();

        Assert.True(game.State.Object(ogre).Tapped);
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
        Assert.Equal(6, Characteristics.Of(game.State, game.State.Object(ogre)).Power);
        Assert.Equal(Zone.Exile, game.State.Object(ride).Zone);
    }
}
