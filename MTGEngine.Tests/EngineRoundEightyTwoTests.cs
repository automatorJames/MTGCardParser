using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eighty-second engine round: support, prowl and web-slinging.</summary>
public sealed class EngineRoundEightyTwoTests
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
    public void SupportPutsCountersOnOtherCreatures()
    {
        // Expedition Raptor: "when this creature enters, support 2." Lead by Example: "support 2."
        var game = Started("Plains", 5);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0);
        var raptor = Put(game, Cards.Named("Expedition Raptor"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(ogre).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(raptor).CountersOf("+1/+1"));

        var again = Started("Forest");
        var first = Put(again, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var second = Put(again, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var lead = Put(again, Cards.Named("Lead by Example"), 0, Zone.Hand);
        again.Take(Assert.Single(Casts(again, lead)), new PlayerId(0));
        again.ResolveStack();
        Assert.Equal(1, again.State.Object(first).CountersOf("+1/+1"));
        Assert.Equal(1, again.State.Object(second).CountersOf("+1/+1"));
    }

    [Fact]
    public void ProwlIsOfferedOnceAGoblinOrRogueDealtCombatDamageToAPlayer()
    {
        // Auntie's Snitch, {2}{B}, a Goblin Rogue with prowl {1}{B}.
        var game = Started("Swamp");
        var snitch = Put(game, Cards.Named("Auntie's Snitch"), 0, Zone.Hand);
        var goblin = Put(game, Cards.Vanilla("Raider", "{R}", 2, 1, "Goblin"), 0);
        Assert.Single(Casts(game, snitch));

        game.Emit(new DamageDealt(goblin, TargetRef.Of(new PlayerId(1)), 2, true));
        var casts = Casts(game, snitch);
        Assert.Equal(2, casts.Count);
        game.Take(Assert.Single(casts, x => x.Alternative == -33), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(snitch).Zone);
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }

    [Fact]
    public void WebSlingingReturnsATappedCreatureForACheaperCast()
    {
        // Spider-Man, Web-Slinger, {2}{W}, web-slinging {W}.
        var game = Started("Plains");
        var spider = Put(game, Cards.Named("Spider-Man, Web-Slinger"), 0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Assert.Single(Casts(game, spider));

        game.Tap(bear);
        var casts = Casts(game, spider);
        Assert.Equal(2, casts.Count);
        game.Take(Assert.Single(casts, x => x.Alternative == -34), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(spider).Zone);
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }
}
