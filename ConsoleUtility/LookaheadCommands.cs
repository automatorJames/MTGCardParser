using System.Collections.Immutable;
using System.Diagnostics;
using MTGEngine.Agents;
using MTGEngine.Agents.Lookahead;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace ConsoleUtility;

/// <summary>
/// Copying games for lookahead, over the corpus: <c>copycheck</c> proves copies play exactly as their originals do, and
/// <c>lookahead-bench</c> measures how fast copies are made and played on, the budget a searching agent works within.
/// </summary>
static class LookaheadCommands
{
    /// <summary>Random two-color decks of the corpus's executable cards, as <c>simulate</c> builds them.</summary>
    sealed class Decks
    {
        readonly List<CardDefinition> _cards;
        readonly List<CardDefinition> _lands = new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" }
            .Select(name => new CardDefinition(name, ManaCost.Free, ["Basic"], ["Land"], [name], null, null, null, [], [], []))
            .ToList();

        public Decks(string rulesPath)
        {
            _cards = File.ReadLines(rulesPath)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(IrJson.Deserialize<CardRules>)
                .Where(card => card.AllLines.All(line => line.EngineClosed && !line.Abilities.SelectMany(InterpreterSupport.Unsupported).Any()))
                .Select(CardDefinition.From)
                .Where(x => !x.IsLand && x.Types.Count > 0)
                .ToList();
            Console.WriteLine($"{_cards.Count:N0} executable nonland cards");
        }

        public Deck[] For(int seed)
        {
            var rng = new Random(seed);
            Deck Build(string name)
            {
                var colors = _lands.OrderBy(_ => rng.Next()).Take(2).ToList();
                List<CardDefinition> deck = [];
                for (var i = 0; i < 24; i++)
                    deck.Add(_cards[rng.Next(_cards.Count)]);
                for (var i = 0; i < 16; i++)
                    deck.Add(colors[i % 2]);
                return new Deck(name, deck.ToImmutableList());
            }
            return [Build("A"), Build("B")];
        }
    }

    public static void CopyCheck(string rulesPath, int games, int seed)
    {
        var decks = new Decks(rulesPath);
        var copies = 0;
        var threw = 0;
        var failed = 0;
        var clock = Stopwatch.StartNew();
        for (var g = 0; g < games; g++)
        {
            var gameSeed = seed + g;
            var deck = decks.For(gameSeed);
            var picks = new Random(gameSeed);
            var result = MTGEngine.Agents.Lookahead.CopyCheck.Run(agents => Game.Start(deck, agents, gameSeed), [new RandomAgent(gameSeed), new RandomAgent(gameSeed + 7919)],
                maxTurns: 25, _ => picks.Next(8) == 0, horizon: 3);
            copies += result.Copies;
            if (result.OriginalError is not null)
                threw++;
            if (result.Differences.Count == 0)
                continue;
            failed++;
            if (failed <= 5)
                Console.WriteLine($"seed {gameSeed}: {result.Differences.Count} of {result.Copies} copies differ; the first:\n  {result.Differences[0]}");
        }
        Console.WriteLine($"{games:N0} games, {copies:N0} copies: {failed:N0} games with a copy that played differently ({threw:N0} games threw, their copies checked to throw the same); {clock.Elapsed.TotalSeconds:N0} s");
    }

    /// <summary>At every few action choices of a player, copies the game and plays rollouts on: alone, then in parallel.</summary>
    sealed class BenchAgent(IDecisionMaker inner, int every, int rollouts, int turns, Stats stats) : IGameDecisionMaker
    {
        int _actions;

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction && ++_actions % every == 0)
                Look(game, decision.Player);
            return inner.Decide(game.State, decision);
        }

        public DecisionResponse Decide(GameState state, Decision decision) => throw new InvalidOperationException();

        void Look(Game game, PlayerId me)
        {
            var through = game.State.Turn + turns;
            var copyClock = Stopwatch.StartNew();
            for (var i = 0; i < 20; i++)
                game.Copy([new PassiveAgent(), new PassiveAgent()], seed: i, state: HiddenInformation.Redeal(game.State, me, new Random(i)));
            stats.CopyMicroseconds.Add(copyClock.Elapsed.TotalMicroseconds / 20);

            (double Milliseconds, int Turns, bool Threw) Rollout(int i)
            {
                var clock = Stopwatch.StartNew();
                var copy = game.Copy([new RandomAgent(i * 31 + 1), new RandomAgent(i * 31 + 2)], seed: i, state: HiddenInformation.Redeal(game.State, me, new Random(i)));
                var start = copy.State.Turn;
                try
                {
                    copy.Continue(throughTurn: through);
                    return (clock.Elapsed.TotalMilliseconds, copy.State.Turn - start + 1, false);
                }
                catch (Exception)
                {
                    return (clock.Elapsed.TotalMilliseconds, copy.State.Turn - start + 1, true);
                }
            }

            var alone = Stopwatch.StartNew();
            for (var i = 0; i < rollouts; i++)
            {
                var (ms, played, threw) = Rollout(i);
                stats.RolloutMilliseconds.Add(ms);
                stats.RolloutTurns.Add(played);
                if (threw)
                    stats.RolloutsThrew++;
            }
            stats.AloneSeconds += alone.Elapsed.TotalSeconds;

            var parallel = Stopwatch.StartNew();
            var results = new (double, int, bool)[rollouts];
            Parallel.For(0, rollouts, i => results[i] = Rollout(i + 1000));
            stats.ParallelSeconds += parallel.Elapsed.TotalSeconds;
            stats.ParallelRollouts += rollouts;
            stats.ParallelThrew += results.Count(x => x.Item3);
        }
    }

    sealed class Stats
    {
        public readonly List<double> CopyMicroseconds = [];
        public readonly List<double> RolloutMilliseconds = [];
        public readonly List<int> RolloutTurns = [];
        public int RolloutsThrew, ParallelRollouts, ParallelThrew;
        public double AloneSeconds, ParallelSeconds;
    }

    public static void Bench(string rulesPath, int games, int seed)
    {
        var decks = new Decks(rulesPath);
        const int Every = 8, Rollouts = 16, Turns = 2;
        var stats = new Stats();
        var plainSeconds = 0.0;
        var plainTurns = 0;
        for (var g = 0; g < games; g++)
        {
            var gameSeed = seed + g;
            var deck = decks.For(gameSeed);

            var clock = Stopwatch.StartNew();
            var plain = Game.Start(deck, [new RandomAgent(gameSeed), new RandomAgent(gameSeed + 7919)], gameSeed);
            try
            {
                plain.Run(maxTurns: 25);
            }
            catch (Exception)
            {
                continue;
            }
            plainSeconds += clock.Elapsed.TotalSeconds;
            plainTurns += plain.State.Turn;

            var looking = Game.Start(deck, [new BenchAgent(new RandomAgent(gameSeed), Every, Rollouts, Turns, stats), new RandomAgent(gameSeed + 7919)], gameSeed);
            try
            {
                looking.Run(maxTurns: 25);
            }
            catch (Exception)
            {
                // The original game's own failure; the plain run above already measured it.
            }
        }

        static string Percentiles(List<double> values)
        {
            if (values.Count == 0)
                return "none";
            var sorted = values.Order().ToList();
            double At(double p) => sorted[Math.Min(sorted.Count - 1, (int)(p * sorted.Count))];
            return $"mean {values.Average():N2}, median {At(0.5):N2}, p90 {At(0.9):N2}, max {sorted[^1]:N2}";
        }

        Console.WriteLine($"Plain games: {plainTurns:N0} turns in {plainSeconds:N1} s, {plainSeconds * 1000 / Math.Max(1, plainTurns):N1} ms a turn");
        Console.WriteLine($"Copy with a redeal (µs): {Percentiles(stats.CopyMicroseconds)} over {stats.CopyMicroseconds.Count:N0} points");
        Console.WriteLine($"Rollout through {Turns} more turns (ms): {Percentiles(stats.RolloutMilliseconds)}; {stats.RolloutTurns.DefaultIfEmpty().Average():N1} turns each; {stats.RolloutsThrew:N0} of {stats.RolloutMilliseconds.Count:N0} threw");
        Console.WriteLine($"Rollouts a second: {stats.RolloutMilliseconds.Count / Math.Max(1e-9, stats.AloneSeconds):N0} on one thread, {stats.ParallelRollouts / Math.Max(1e-9, stats.ParallelSeconds):N0} in parallel on {Environment.ProcessorCount} logical processors ({stats.ParallelThrew:N0} of {stats.ParallelRollouts:N0} threw)");
    }
}
