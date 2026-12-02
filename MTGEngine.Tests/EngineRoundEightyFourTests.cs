using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eighty-fourth engine round: cipher and teamwork.</summary>
public sealed class EngineRoundEightyFourTests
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
    public void ACipheredSpellIsEncodedAndCastAgainAsACopyOnCombatDamage()
    {
        // Shadow Slice, {4}{B}: "target opponent loses 3 life. cipher."
        var game = Started("Swamp", 5);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var slice = Put(game, Cards.Named("Shadow Slice"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, slice)), new PlayerId(0));
        game.ResolveStack();

        Assert.Equal(17, game.P1().Life);
        Assert.Equal(Zone.Exile, game.State.Object(slice).Zone);
        Assert.Equal(bear.Value.ToString(), game.State.Object(slice).Chosen("EncodedOn"));

        // The encoded creature deals combat damage to the opponent: a free copy is cast and resolves.
        game.Emit(new DamageDealt(bear, TargetRef.Of(new PlayerId(1)), 2, true));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(14, game.P1().Life);
        Assert.Equal(Zone.Exile, game.State.Object(slice).Zone);
        Assert.Equal(5, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }

    [Fact]
    public void TeamworkTapsCreaturesAndChoosesBothModes()
    {
        // HULK SMASH!, {1}{R}, teamwork 4: "choose one. if this spell was cast using teamwork, choose both instead.
        // • destroy target noncreature artifact. • target creature you control deals damage equal to its power to target creature an opponent controls."
        var game = Started("Mountain");
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{R}", 5, 5), 0);
        var key = Put(game, Cards.Named("Cloud Key"), 1);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var smash = Put(game, Cards.Named("HULK SMASH!"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, smash)), new PlayerId(0));
        game.ResolveStack();

        Assert.Contains(game.Log, x => x is CastOptionsChosen { Options: var options } && options.Contains("Teamwork"));
        Assert.True(game.State.Object(giant).Tapped);
        Assert.Equal(Zone.Graveyard, game.State.Object(key).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }
}
