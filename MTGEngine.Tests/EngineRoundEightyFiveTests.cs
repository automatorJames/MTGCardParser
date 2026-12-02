using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eighty-fifth engine round: empower, and excess damage.</summary>
public sealed class EngineRoundEightyFiveTests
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
    public void EmpowerMakesAJaceAndThenGrowsIt()
    {
        // Avatar of Burgeoning Echoes: "landfall — whenever a land you control enters, empower jace 2."
        var game = Started("Forest", 0);
        Put(game, Cards.Named("Avatar of Burgeoning Echoes"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var jace = Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.IsPlaneswalker);
        Assert.Contains("Jace", jace.Card.Subtypes);
        Assert.Equal(2, jace.CountersOf("loyalty"));
        Assert.Equal(2, jace.Card.Abilities.Count(a => a is LoyaltyAbility));

        Put(game, Cards.Basic("Forest"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.IsPlaneswalker);
        Assert.Equal(4, game.State.Object(jace.Id).CountersOf("loyalty"));
    }

    [Fact]
    public void ExcessDamageGoesToTheCreaturesController()
    {
        // Pigment Storm, {3}{R}{R}: "this deals 5 damage to target creature. excess damage is dealt to that creature's controller instead."
        var game = Started("Mountain", 5);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var storm = Put(game, Cards.Named("Pigment Storm"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, storm)), new PlayerId(0));
        game.ResolveStack();

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(17, game.P1().Life);
    }
}
