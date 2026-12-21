using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyNineTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    // Open since batch 1024: Search held Wild Ride (a sorcery) as a trick and passed its main phase, though on Slickshot
    // Show-Off, with Leyline of Resonance's copy and Slickshot's own +2, it made the flier's attack exactly lethal at 9.
    [Theory]
    [InlineData(9, true)]
    [InlineData(10, false)]
    public void Search_casts_the_pump_that_makes_its_attack_lethal(int life, bool lethal)
    {
        var game = Start();
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Slickshot Show-Off"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Leyline of Resonance"), P0, Zone.Battlefield);
        var ride = Put(game, Cards.Named("Wild Ride"), P0, Zone.Hand);
        Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0);
        var cast = options.IndexOf(options.OfType<CastSpell>().First(x => x.Card == ride));

        Assert.Equal(lethal, MTGEngine.Agents.Search.SearchAgent.LethalMainPump(game.State, P0, options).Contains(cast));
        var search = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 2, Seed: 1, Parallelism: 1));
        var candidates = search.Candidates(game.State, options);
        Assert.Equal(lethal, candidates.Contains(cast) && !candidates.Any(i => options[i] is PassPriority));
    }
}
