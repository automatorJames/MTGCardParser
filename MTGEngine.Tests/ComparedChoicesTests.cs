using System.Collections.Immutable;
using System.Text.Json;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>Two players' choices held against each other over a game one of them plays (arena's compare=): what differs is found, blamed on its setting and played on, and the game isn't touched by it.</summary>
public sealed class ComparedChoicesTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, string card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card is "Mountain" ? Cards.Basic(card) : Cards.Named(card), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>Discards the dearest of its cards, or the cheapest; all else as the quick player does.</summary>
    sealed class Discarding(int seed, bool dearest) : IDecisionMaker
    {
        readonly HeuristicAgent _rest = new(seed, restrain: true);

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets discard || !discard.Prompt.StartsWith("Discard", StringComparison.Ordinal))
                return _rest.Decide(state, decision);
            var ranked = discard.Candidates.OrderBy(x => state.Object(x.Object.Value).Card.ManaCost?.ManaValue ?? 0).ToList();
            return DecisionResponse.Of(dearest ? ranked.TakeLast(discard.Min) : ranked.Take(discard.Min));
        }
    }

    static SearchAgent Bot(int seed, bool dearest = true, bool combat = true) =>
        new(new Discarding(seed, dearest), new SearchOptions(Rollouts: 6, Seed: seed, Parallelism: 1, Combat: combat, RolloutPolicy: s => new HeuristicAgent(s)));

    static ComparedChoices.Setup Setup(Func<int, SearchAgent> a, Func<int, SearchAgent> b, Func<IReadOnlyList<string>, int, SearchAgent> less, params string[] settings) =>
        new(a, s => b(s), (off, s) => less(off, s), s => new HeuristicAgent(s), settings, Votes: 3, Deals: 6, Turns: 4);

    static Game Board(IDecisionMaker first, IDecisionMaker second, params (string Card, PlayerId Owner, Zone Zone)[] cards)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 40));
        var game = GameExtensions.Started(deck, deck, first, second, 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var (card, owner, zone) in cards)
            Put(game, card, owner, zone);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    /// <summary>The other seat, where the two players are one: its answers are kept too, for a copy to give again.</summary>
    static ComparedChoices Same(ComparedChoices.Setup setup, ComparedChoices.Thread thread) => new(setup, thread, Bot(2), Bot(2), 7, "theirs", "mine");

    static List<ComparedChoices.Difference> Differences(ComparedChoices.Thread thread) => [.. thread.Lines.Select(x => JsonSerializer.Deserialize<ComparedChoices.Difference>(x, ComparedChoices.Json))];

    static readonly (string, PlayerId, Zone)[] Full = [.. Enumerable.Repeat(("Hill Giant", P0, Zone.Hand), 7), ("Raging Goblin", P0, Zone.Hand), ("Raging Goblin", P0, Zone.Hand)];

    [Fact]
    public void What_is_discarded_otherwise_is_played_on_from_the_action_before_it()
    {
        var thread = new ComparedChoices.Thread();
        var setup = Setup(s => Bot(s), s => Bot(s, dearest: false), (off, s) => Bot(s, dearest: !off.Contains("dearest")), "combat", "dearest", "nothing");
        var game = Board(new ComparedChoices(setup, thread, Bot(1), Bot(1, dearest: false), 7, "mine", "theirs"), Same(setup, thread), Full);
        game.PlayTurn(P0);
        var found = Assert.Single(Differences(thread), x => x.Kind.Contains("Discard"));
        Assert.True(found.Lasts);
        Assert.Contains("Hill Giant", found.Mine);
        Assert.Contains("Raging Goblin", found.Theirs);
        Assert.Equal(["dearest"], found.By);
        Assert.Null(found.Why);
        Assert.NotNull(found.Points);
        Assert.Equal(6, found.Deals);
        Assert.Equal(7, found.Game);
    }

    [Fact]
    public void An_action_chosen_otherwise_is_played_on_and_the_game_goes_as_it_would_have()
    {
        (string, PlayerId, Zone)[] cards = [.. Enumerable.Repeat(("Mountain", P0, Zone.Battlefield), 4), ("Hill Giant", P0, Zone.Battlefield), ("Hill Giant", P0, Zone.Hand), ("Raging Goblin", P1, Zone.Battlefield)];
        var thread = new ComparedChoices.Thread();
        // (One that doesn't plan its attacks passes to combat in other words.)
        var setup = Setup(s => Bot(s), s => Bot(s, combat: false), (off, s) => Bot(s, combat: !off.Contains("combat")), "combat", "dearest");
        var compared = Board(new ComparedChoices(setup, thread, Bot(1), Bot(1, combat: false), 0, "mine", "theirs"), Same(setup, thread), cards);
        var alone = Board(Bot(1), Bot(2), cards);
        compared.PlayTurn(P0);
        alone.PlayTurn(P0);
        Assert.Equal(alone.Log.Select(x => x.ToString()), compared.Log.Select(x => x.ToString()));
        var found = Differences(thread).Where(x => x.Lasts).ToList();
        Assert.NotEmpty(found);
        Assert.All(found, x => Assert.Equal(["combat"], x.By));
        Assert.All(found, x => Assert.NotNull(x.Points));
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(3, true)]
    public void Asked_only_near_a_lethal_attack_and_judged_by_two(int life, bool near)
    {
        var thread = new ComparedChoices.Thread();
        var setup = Setup(s => Bot(s), s => Bot(s, combat: false), (off, s) => Bot(s, combat: !off.Contains("combat")), "combat") with { Near = true, Others = [s => new HeuristicAgent(s)] };
        var player = new ComparedChoices(setup, thread, Bot(1), Bot(1, combat: false), 0, "mine", "theirs");
        var game = Board(player, Same(setup, thread), [.. Enumerable.Repeat(("Mountain", P0, Zone.Battlefield), 4), ("Hill Giant", P0, Zone.Battlefield), ("Raging Goblin", P1, Zone.Battlefield)]);
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        game.PlayTurn(P0);
        Assert.NotEqual(0, player.Choices);
        Assert.Equal(near, player.Near > 0);
        Assert.Equal(near, thread.Lines.Count > 0);
        // (The same judge twice says the same twice.)
        Assert.All(Differences(thread).Where(x => x.Lasts), x => Assert.Equal([x.Points.Value, x.Error], Assert.Single(x.Others)));
    }

    [Fact]
    public void The_setting_behind_a_difference_is_found_by_halves()
    {
        string[] settings = ["a", "b", "c", "d", "e"];
        Assert.Equal(["d"], ComparedChoices.Behind(settings, off => off.Contains("d")));
        // Two that do it only together stay together.
        Assert.Equal(["a", "b"], ComparedChoices.Behind(settings, off => off.Contains("a") && off.Contains("b")));
        Assert.Equal(settings, ComparedChoices.Behind(settings, off => off.Contains("a") && off.Contains("e")));
    }

    [Fact]
    public void A_file_of_comparisons_is_summed_up_by_game()
    {
        static string Line(object x) => JsonSerializer.Serialize(x, ComparedChoices.Json);
        ComparedChoices.Difference Of(int game, double points, params string[] by) => new(game, 0, "mine", "theirs", 1, 3, "Main1", true, "action", "pass", "cast", [1, 0, 0, 1], true, by, 40, points, 1);
        var told = ComparedChoices.Summary([
            "{\"run\":1}",
            Line(Of(0, 4, "dear")), Line(Of(0, 2, "open")), Line(new ComparedChoices.Finished(0, ["mine", "theirs"], 50, 20, null, 60)),
            Line(new ComparedChoices.Finished(2, ["mine", "theirs"], 40, 18, null, 60)),
            // A game that threw doesn't count, nor one that never ended.
            Line(Of(4, 90, "dear")), Line(new ComparedChoices.Finished(4, ["mine", "theirs"], 40, 18, "threw", 60)), Line(Of(6, 90, "dear"))]).ToList();
        Assert.StartsWith("2 games (1 more threw)", told[0]);
        Assert.Contains("2 lasting", told[0]);
        // 6 points in two games of two players: 1.5 for each player of a game.
        Assert.Contains("+1.50", told.Single(x => x.StartsWith("  all")));
        Assert.Contains("+1.00", told.Single(x => x.StartsWith("  dear")));
    }
}
