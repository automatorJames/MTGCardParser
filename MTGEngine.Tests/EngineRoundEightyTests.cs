using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eightieth engine round: emerge, conspire and replicate.</summary>
public sealed class EngineRoundEightyTests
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
    public void EmergeSacrificesACreatureAndPaysTheCostReducedByItsManaValue()
    {
        // Abundant Maw, {8}, emerge {6}{B}: "when you cast this spell, target opponent loses 3 life and you gain 3 life."
        var game = Started("Swamp");
        var maw = Put(game, Cards.Named("Abundant Maw"), 0, Zone.Hand);
        Assert.Empty(Casts(game, maw));

        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0);
        var cast = Assert.Single(Casts(game, maw));
        Assert.Equal(-31, cast.Alternative);
        game.Take(cast, new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(maw).Zone);
        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
        Assert.Equal(17, game.P1().Life);
        Assert.Equal(23, game.P0().Life);
    }

    [Fact]
    public void ConspireTapsTwoCreaturesSharingAColorAndCopiesTheSpell()
    {
        // Burn Trail, {3}{R}: "this deals 3 damage to any target. conspire."
        var game = Started("Mountain");
        var first = Put(game, Cards.Vanilla("Imp", "{R}", 1, 1), 0);
        var second = Put(game, Cards.Vanilla("Devil", "{R}", 1, 1), 0);
        var trail = Put(game, Cards.Named("Burn Trail"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, trail)), new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Contains(game.Log, x => x is CastOptionsChosen { Options: var options } && options.Contains("Conspired"));
        Assert.True(game.State.Object(first).Tapped);
        Assert.True(game.State.Object(second).Tapped);
        Assert.Single(game.Log.OfType<SpellCopied>());
        Assert.Equal(2, game.Log.OfType<DamageDealt>().Count(x => x.Amount == 3));
    }

    [Fact]
    public void ReplicateCopiesTheSpellOncePerPayment()
    {
        // Gigadrowse, {U}, replicate {U}: "tap target permanent."
        var game = Started("Island");
        Put(game, Cards.Basic("Plains"), 1);
        Put(game, Cards.Basic("Plains"), 1);
        var drowse = Put(game, Cards.Named("Gigadrowse"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, drowse)), new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        // The greedy caster pays replicate while it can: three more times with four islands.
        Assert.Contains(game.Log, x => x is CastOptionsChosen { Options: var options } && options.Contains("Replicated3"));
        Assert.Equal(3, game.Log.OfType<SpellCopied>().Count());
        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }
}
