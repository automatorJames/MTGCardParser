using System.Collections.Concurrent;
using System.Diagnostics;
using MTGEngine.Agents;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>evalcheck rules.jsonl [games=1000] [seed=1] [agent=heuristic] [coherent=1] [decks=premodern] [parallel=N] [out=weights.json]</c>: how well the board
/// evaluation predicts who wins. Plays corpus games between two agents of a kind (<c>random</c>, <c>heuristic</c>, or <c>search</c>
/// with the default options: slow, so set <c>parallel</c> to a few games at once, each searching in parallel), takes
/// the position at the first decision of each turn (where a rollout's horizon ends), and asks each evaluator, for each
/// player, whether that player will win: accuracy, log loss at the best scale, and accuracy by stage of the game. Compares
/// the standard evaluator with life alone and with each term left out, and with weights fitted to half the games
/// (logistic regression) and tested on the other half. With <c>out</c>, weights fitted to all the games are saved for
/// <see cref="BoardEvaluator.WithJson"/> (the arena's <c>eval=</c>).
/// <para>
/// Each position is taken from both players' sides, so the fit is symmetric and needs no term for whose turn it is.
/// The games say what a position is worth when both sides play like the agent: the heuristic agent's games are nearer
/// the search's own than random ones.
/// </para>
/// </summary>
static class EvaluationCommands
{
    sealed record Sample(GameState State, PlayerId Player, int Turn, bool Won, int Game);

    /// <summary>Plays as the inner agent; the first of a game's samplers to decide in a turn notes the position. A searching agent is handed the game.</summary>
    sealed class Sampler(IDecisionMaker inner, List<(GameState, int)> samples) : IGameDecisionMaker
    {
        void Note(GameState state)
        {
            lock (samples)
                if (samples.Count == 0 || samples[^1].Item2 != state.Turn)
                    samples.Add((state, state.Turn));
        }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Note(state);
            return inner.Decide(state, decision);
        }

        public DecisionResponse Decide(Game game, Decision decision)
        {
            Note(game.State);
            return inner is IGameDecisionMaker searching ? searching.Decide(game, decision) : inner.Decide(game.State, decision);
        }
    }

    public static void Check(string rulesPath, IEnumerable<string> settings)
    {
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var games = Number("games", 1000);
        var seed = Number("seed", 1);
        var agent = options.GetValueOrDefault("agent", "heuristic");
        var coherent = Number("coherent", 1) != 0;
        IDecisionMaker Make(int agentSeed) =>
            agent switch
            {
                "random" => new RandomAgent(agentSeed),
                "heuristic" => new HeuristicAgent(agentSeed),
                "search" => new SearchAgent(new HeuristicAgent(agentSeed), new SearchOptions(Seed: agentSeed, RolloutPolicy: s => new HeuristicAgent(s))),
                _ => throw new ArgumentException($"unknown agent {agent}: random, heuristic or search"),
            };

        var format = options.GetValueOrDefault("decks");
        var decks = ArenaCommands.DeckPairs(rulesPath, format, coherent, seed, games);
        var clock = Stopwatch.StartNew();
        RunLog.Start("evalcheck", new { games, seed, agent, decks = format ?? (coherent ? "coherent corpus decks" : "any-color corpus decks"), parallel = Number("parallel", -1), @out = options.GetValueOrDefault("out"), settings = options });
        var collected = new ConcurrentBag<Sample>();
        var decided = 0;
        var finished = 0;
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = Number("parallel", -1) }, g =>
        {
            var gameSeed = seed + g;
            var noted = new List<(GameState, int)>();
            var deck = decks[g];
            var game = Game.Start(deck, [new Sampler(Make(gameSeed), noted), new Sampler(Make(gameSeed + 7919), noted)], gameSeed, mulligans: Number("mulligans", 1) != 0);
            try
            {
                game.Run(maxTurns: 40);
            }
            catch (Exception)
            {
                return;
            }
            finally
            {
                // Progress on stderr: search games take hours.
                if (Interlocked.Increment(ref finished) is var done && done % 50 == 0)
                    Console.Error.WriteLine($"[{clock.Elapsed.TotalMinutes:F1} min] {done} of {games} games");
                RunLog.Current?.Event("progress", new { done, games, decided });
            }
            if (game.State.Winner is not { } winner)
                return;
            Interlocked.Increment(ref decided);
            foreach (var (state, turn) in noted)
                foreach (var player in state.Players)
                    collected.Add(new Sample(state, player.Id, turn, player.Id == winner, g));
        });
        var samples = collected.OrderBy(x => x.Game).ThenBy(x => x.Turn).ThenBy(x => x.Player.Value).ToList();
        Console.WriteLine($"{games:N0} games of {agent} agents on {format ?? (coherent ? "coherent" : "any-color")} decks, {decided:N0} won by someone, {samples.Count:N0} positions (each from both sides); {clock.Elapsed.TotalSeconds:N0} s");
        Console.WriteLine("Predicting whether each player wins, at the first decision of each turn. Log loss of a coin is 0.693.");
        Console.WriteLine($"{"evaluator",-26}{"accuracy",10}{"log loss",10}{"scale",7}   accuracy by turn: 1-4 / 5-8 / 9+");

        var standard = BoardEvaluator.Default;
        void Report(string name, Func<Sample, double> score, IReadOnlyList<Sample> over, bool fixedScale = false)
        {
            var scored = over.Select(x => (Score: score(x), x.Won, x.Turn)).ToList();
            var (logLoss, scale) = fixedScale ? (scored.Average(x => LogLoss(x.Score, x.Won)), 1.0) : BestScale(scored.Select(x => (x.Score, x.Won)).ToList());
            string Accuracy(Func<int, bool> turns)
            {
                var some = scored.Where(x => turns(x.Turn)).ToList();
                return some.Count == 0 ? "-" : $"{some.Average(x => x.Score == 0 ? 0.5 : x.Score > 0 == x.Won ? 1 : 0):P1}";
            }
            Console.WriteLine($"{name,-26}{Accuracy(_ => true),10}{logLoss,10:F3}{scale,7:F1}   {Accuracy(t => t <= 4)} / {Accuracy(t => t is > 4 and <= 8)} / {Accuracy(t => t > 8)}");
        }

        Report("standard", x => standard.Score(x.State, x.Player), samples);
        Report("life only", x => standard.Only(t => t.Name == "Life").Score(x.State, x.Player), samples);
        Report("cards in hand only", x => standard.Only(t => t.Name == "Hand").Score(x.State, x.Player), samples);
        foreach (var term in standard.Terms)
        {
            var without = standard.Only(t => t != term);
            Report($"without {term.Name}", x => without.Score(x.State, x.Player), samples);
        }

        // Weights fitted on the even games, tested with the standard ones on the odd games.
        var train = samples.Where(x => x.Game % 2 == 0).ToList();
        var test = samples.Where(x => x.Game % 2 == 1).ToList();
        var fitted = Fit(train.Select(x => (standard.Features(x.State, x.Player), x.Won)).ToList(), standard.Terms.Count);
        var fittedEvaluator = Evaluator(standard, fitted.Weights);
        Console.WriteLine($"Held out (odd games, {test.Count:N0} positions):");
        Report("standard", x => standard.Score(x.State, x.Player), test);
        Report("fitted on even games", x => fittedEvaluator.Score(x.State, x.Player), test, fixedScale: true);

        // The same fit with each feature also times the player's role in the matchup (Matchup.Role: +1 beatdown, -1 control).
        double[] WithRole(Sample x)
        {
            var features = standard.Features(x.State, x.Player);
            var role = Matchup.Role(x.State, x.Player);
            return [.. features, .. features.Select(f => f * role)];
        }
        var roles = Fit(train.Select(x => (WithRole(x), x.Won)).ToList(), standard.Terms.Count * 2);
        Report("fitted with roles", x => Dot(roles.Weights, WithRole(x)) + roles.Bias, test, fixedScale: true);
        var roleSpread = samples.Select(x => Matchup.Role(x.State, x.Player)).ToList();
        Console.WriteLine($"  roles: {roleSpread.Count(x => x >= 0.99) / (double)roleSpread.Count:P0} whole beatdown, {roleSpread.Count(x => x <= -0.99) / (double)roleSpread.Count:P0} whole control, {roleSpread.Count(x => Math.Abs(x) < 0.01) / (double)roleSpread.Count:P0} mirror");
        var allRoles = Fit(samples.Select(x => (WithRole(x), x.Won)).ToList(), standard.Terms.Count * 2);
        Console.WriteLine($"  {"term",-16}{"mine",8}{"theirs",8}   {"beatdown mine",14}{"theirs",8}   (role weights, logistic units: added for the beatdown, taken away for the control)");
        for (var i = 0; i < standard.Terms.Count; i++)
            Console.WriteLine($"  {standard.Terms[i].Name,-16}{allRoles.Weights[2 * i],8:F3}{-allRoles.Weights[2 * i + 1],8:F3}   {allRoles.Weights[2 * standard.Terms.Count + 2 * i],14:F3}{-allRoles.Weights[2 * standard.Terms.Count + 2 * i + 1],8:F3}");

        // The fit on all the games, in logistic units (scale 1), and on the standard's scale where creatures (mine) weigh as they do there.
        var all = Fit(samples.Select(x => (standard.Features(x.State, x.Player), x.Won)).ToList(), standard.Terms.Count);
        var final = Evaluator(standard, all.Weights);
        var unit = final.Weights["Creatures"].Mine / standard.Weights["Creatures"].Mine;
        Console.WriteLine($"Fitted on all games (bias {all.Bias:F3}, near 0 as positions are taken from both sides); logistic units, then rescaled so creatures (mine) weigh {standard.Weights["Creatures"].Mine:F2}:");
        Console.WriteLine($"  {"term",-16}{"mine",8}{"theirs",8}   {"mine",8}{"theirs",8}   standard");
        foreach (var term in standard.Terms)
        {
            var (mine, theirs) = final.Weights[term.Name];
            Console.WriteLine($"  {term.Name,-16}{mine,8:F3}{theirs,8:F3}   {mine / unit,8:F2}{theirs / unit,8:F2}   {standard.Weights[term.Name].Mine:F2}");
        }
        Console.WriteLine($"  The standard weights at their best scale correspond to a scale of {1 / unit:F2} for the rescaled ones.");
        if (options.GetValueOrDefault("out") is { } path)
        {
            File.WriteAllText(path, final.ToJson());
            Console.WriteLine($"Saved to {path}.");
        }
        // With roles: the role fit, base and role weights, in logistic units.
        if (options.GetValueOrDefault("rolesout") is { } rolesPath)
        {
            var count = standard.Terms.Count;
            var withRoles = standard.With(
                standard.Terms.Select((term, i) => (term.Name, Weights: (allRoles.Weights[2 * i], -allRoles.Weights[2 * i + 1]))).ToDictionary(x => x.Name, x => x.Weights), scale: 1,
                roleWeights: standard.Terms.Select((term, i) => (term.Name, Weights: (allRoles.Weights[2 * count + 2 * i], -allRoles.Weights[2 * count + 2 * i + 1]))).ToDictionary(x => x.Name, x => x.Weights));
            File.WriteAllText(rolesPath, withRoles.ToJson());
            Console.WriteLine($"Role fit saved to {rolesPath}.");
        }
        RunLog.Current?.Event("end", new { minutes = Math.Round(clock.Elapsed.TotalMinutes, 1), decided, positions = samples.Count });
    }

    /// <summary>The standard terms with fitted weights (features in pairs: the player's, the opponents'), in logistic units.</summary>
    static BoardEvaluator Evaluator(BoardEvaluator basis, double[] weights) =>
        basis.With(basis.Terms.Select((term, i) => (term.Name, Weights: (weights[2 * i], -weights[2 * i + 1]))).ToDictionary(x => x.Name, x => x.Weights), scale: 1);

    static double Dot(double[] weights, double[] features) => weights.Zip(features, (w, f) => w * f).Sum();

    /// <summary>The scale dividing scores into logistic units that fits best, and its mean log loss.</summary>
    static (double LogLoss, double Scale) BestScale(IReadOnlyList<(double Score, bool Won)> scored)
    {
        var best = (LogLoss: double.MaxValue, Scale: 0.0);
        for (var scale = 0.25; scale <= 40; scale *= 1.1)
        {
            var loss = scored.Average(x => LogLoss(x.Score / scale, x.Won));
            if (loss < best.LogLoss)
                best = (loss, scale);
        }
        return best;
    }

    static double LogLoss(double logit, bool won)
    {
        var p = Math.Clamp(BoardEvaluator.Logistic(logit), 1e-9, 1 - 1e-9);
        return won ? -Math.Log(p) : -Math.Log(1 - p);
    }

    /// <summary>Logistic regression by gradient descent on standardized features, with a little L2; weights returned for the raw features.</summary>
    static (double[] Weights, double Bias) Fit(IReadOnlyList<(double[] Features, bool Won)> data, int terms)
    {
        var n = terms * 2;
        var mean = new double[n];
        var sd = new double[n];
        for (var j = 0; j < n; j++)
        {
            mean[j] = data.Average(x => x.Features[j]);
            sd[j] = Math.Sqrt(data.Average(x => Math.Pow(x.Features[j] - mean[j], 2)));
            if (sd[j] < 1e-9)
                sd[j] = 1;
        }
        var z = data.Select(x => (Features: x.Features.Select((f, j) => (f - mean[j]) / sd[j]).ToArray(), x.Won)).ToList();
        var w = new double[n];
        var bias = 0.0;
        const double Rate = 0.1, L2 = 1e-3;
        for (var step = 0; step < 3000; step++)
        {
            var gradient = new double[n];
            var gradientBias = 0.0;
            foreach (var (features, won) in z)
            {
                var error = BoardEvaluator.Logistic(Dot(w, features) + bias) - (won ? 1 : 0);
                for (var j = 0; j < n; j++)
                    gradient[j] += error * features[j];
                gradientBias += error;
            }
            for (var j = 0; j < n; j++)
                w[j] -= Rate * (gradient[j] / z.Count + L2 * w[j]);
            bias -= Rate * gradientBias / z.Count;
        }
        // Back to raw features: w·(f − mean)/sd + b = (w/sd)·f + (b − Σ w·mean/sd).
        var raw = w.Select((x, j) => x / sd[j]).ToArray();
        return (raw, bias - raw.Select((x, j) => x * mean[j]).Sum());
    }
}
