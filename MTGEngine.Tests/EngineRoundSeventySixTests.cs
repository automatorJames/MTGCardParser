using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventy-sixth engine round: mutate.</summary>
public sealed class EngineRoundSeventySixTests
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

    [Fact]
    public void AMutatingSpellMergesWithItsTargetAndTheMergedCreatureMutates()
    {
        // Mysterious Egg, a 0/2: "whenever this creature mutates, put a +1/+1 counter on it." Sea-Dasher Octopus, a 2/2 with mutate {1}{U}.
        var game = Started("Island");
        var egg = Put(game, Cards.Named("Mysterious Egg"), 0);
        var octopus = Put(game, Cards.Named("Sea-Dasher Octopus"), 0, Zone.Hand);

        var casts = game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Where(x => x.Card == octopus).ToList();
        Assert.Equal(2, casts.Count);
        game.Take(Assert.Single(casts, x => x.Alternative == -30), new PlayerId(0));
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();

        // The greedy caster puts the octopus on top: the egg is now a 2/2 octopus with the egg's ability, grown by its own trigger.
        Assert.Contains(game.Log, x => x is Mutated mutated && mutated.Object == egg);
        Assert.Equal(Zone.Exile, game.State.Object(octopus).Zone);
        var merged = game.State.Object(egg);
        Assert.Equal("Sea-Dasher Octopus", merged.Card.Name);
        Assert.Equal(1, merged.CountersOf("+1/+1"));
        Assert.Equal(3, Characteristics.Of(game.State, merged).Power);
        Assert.Single(game.BattlefieldOf(0), x => Characteristics.Of(game.State, x).IsCreature);
    }

    [Fact]
    public void WithoutATargetMutateIsNotOffered()
    {
        var game = Started("Island");
        var octopus = Put(game, Cards.Named("Sea-Dasher Octopus"), 0, Zone.Hand);
        var casts = game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Where(x => x.Card == octopus).ToList();
        Assert.Single(casts);
        Assert.NotEqual(-30, casts[0].Alternative);
    }
}
