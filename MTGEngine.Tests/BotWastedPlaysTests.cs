using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>Plain waste found by the second round of games against Opus (25 December): mana, cards and attacks given away for nothing. Each fails with its switch off.</summary>
public sealed class BotWastedPlaysTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, string name, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>A game with nothing in hand but these, the first player's third turn, its creatures able to attack.</summary>
    static Game Board(IDecisionMaker first, string[] mine, string[] theirs, params string[] hand)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 20), (Cards.Basic("Swamp"), 20));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var card in mine)
            Put(game, card, P0);
        foreach (var card in theirs)
            Put(game, card, P1);
        foreach (var card in hand)
            Put(game, card, P0, Zone.Hand);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static SearchAgent Bot(Func<SearchOptions, SearchOptions> with = null)
    {
        var options = new SearchOptions(Rollouts: 16, Seed: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true, Parallelism: 2);
        return new SearchAgent(new HeuristicAgent(1), with?.Invoke(options) ?? options);
    }

    /// <summary>What it weighs doing at a step of the first player's turn, in words.</summary>
    static List<string> Weighed(Game game, Step step, Func<SearchOptions, SearchOptions> with)
    {
        game.Emit(new StepBegan(step, P0));
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0);
        return [.. Bot(with).Candidates(game.State, options).Select(i => new Plan(i).Describe(game.State, options))];
    }

    // 151452 T6: one Mountain open, Clockwork Percussionist (1/1, haste) and Scorching Dragonfire in hand, the opponent without an untapped creature: it attacked first and cast the
    // Percussionist after combat, for in the rollouts a second untapped creature frightened the opponent's three Gremlins off.
    [Fact]
    public void An_instant_it_cannot_pay_for_keeps_no_haste_creature_from_the_attack()
    {
        List<string> At(bool hasty, params string[] lands) => Weighed(Board(null, lands, [], "Raging Goblin", "Murder"), Step.Main1, x => x with { Hasty = hasty });
        Assert.Contains(At(false, "Mountain"), x => x.Contains("Pass", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(["cast Raging Goblin"], At(true, "Mountain"));
        // Three lands pay for Murder, and not for both: there is something to weigh.
        Assert.Contains(At(true, "Swamp", "Swamp", "Mountain"), x => x.Contains("Pass", StringComparison.OrdinalIgnoreCase));
        // Four pay for both.
        Assert.Equal(["cast Raging Goblin"], At(true, "Swamp", "Swamp", "Mountain", "Swamp"));
    }
}
