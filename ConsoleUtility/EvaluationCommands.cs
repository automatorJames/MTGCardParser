using System.Collections.Concurrent;
using System.Diagnostics;
using MTGEngine.Agents;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>evalcheck rules.jsonl [games] [seed]</c>: how well the board evaluation predicts who wins. Plays random games of
/// corpus decks, takes the position at the start of each player's first main phase, and asks each evaluator whether the
/// player whose turn it is will win: accuracy, log loss at the best scale, and both by stage of the game. Compares the
/// standard evaluator with life alone and with each term left out, and with weights fitted to half the games
/// (logistic regression) and tested on the other half.
/// <para>
/// Random agents play badly, so the games say what a position is worth in random hands, not good ones: read the
/// comparisons, not the fitted weights, until the games are the bot's own.
/// </para>
/// </summary>
static class EvaluationCommands
{
    sealed record Sample(GameState State, PlayerId Player, int Turn, bool Won, int Game);

    /// <summary>Plays as the inner agent, noting the position at each player's first action choice in a first main phase.</summary>
    sealed class Sampler(IDecisionMaker inner, List<(GameState, PlayerId, int)> samples) : IDecisionMaker
    {
        int _lastTurn = -1;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction && state.Step == Step.Main1 && decision.Player == state.ActivePlayer && state.Turn != _lastTurn)
            {
                _lastTurn = state.Turn;
                samples.Add((state, decision.Player, state.Turn));
            }
            return inner.Decide(state, decision);
        }
    }

    public static void Check(string rulesPath, int games, int seed)
    {
        var decks = new CorpusDecks(rulesPath);
        var clock = Stopwatch.StartNew();
        var collected = new ConcurrentBag<Sample>();
        var decided = 0;
        Parallel.For(0, games, g =>
        {
            var gameSeed = seed + g;
            var noted = new List<(GameState, PlayerId, int)>();
            var game = Game.Start(decks.For(gameSeed), [new Sampler(new RandomAgent(gameSeed), noted), new Sampler(new RandomAgent(gameSeed + 7919), noted)], gameSeed);
            try
            {
                game.Run(maxTurns: 30);
            }
            catch (Exception)
            {
                return;
            }
            if (game.State.Winner is not { } winner)
                return;
            Interlocked.Increment(ref decided);
            foreach (var (state, player, turn) in noted)
                collected.Add(new Sample(state, player, turn, player == winner, g));
        });
        var samples = collected.OrderBy(x => x.Game).ThenBy(x => x.Turn).ToList();
        Console.WriteLine($"{games:N0} games, {decided:N0} won by someone, {samples.Count:N0} positions; {clock.Elapsed.TotalSeconds:N0} s");
        Console.WriteLine("Predicting whether the player whose turn it is wins, at the start of their main phase. Log loss of a coin is 0.693.");
        Console.WriteLine($"{"evaluator",-26}{"accuracy",10}{"log loss",10}{"scale",7}   accuracy by turn: 1-4 / 5-8 / 9+");

        var standard = BoardEvaluator.Default;
        void Report(string name, Func<Sample, double> score, IReadOnlyList<Sample> over)
        {
            var scored = over.Select(x => (Score: score(x), x.Won, x.Turn)).ToList();
            var (logLoss, scale) = BestScale(scored.Select(x => (x.Score, x.Won)).ToList());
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
        Console.WriteLine($"Held out (odd games, {test.Count:N0} positions):");
        Report("standard", x => standard.Score(x.State, x.Player), test);
        Report("fitted on even games", x => Dot(fitted.Weights, standard.Features(x.State, x.Player)) + fitted.Bias, test);
        // The fitted score is in logistic units; dividing by the creatures weight puts it on the standard's scale where
        // creatures weigh 1 (cards in hand would be the natural unit, but random agents' hands are mostly cards they can't
        // cast, so that weight is near zero and noisy).
        var creatures = standard.Terms.ToList().FindIndex(t => t.Name == "Creatures");
        var unit = fitted.Weights[2 * creatures];
        Console.WriteLine($"Fitted weights (mine, theirs), scaled so that creatures (mine) weigh as in the standard; bias {fitted.Bias:F2} for having the turn:");
        for (var i = 0; i < standard.Terms.Count; i++)
            Console.WriteLine($"  {standard.Terms[i].Name,-16} {fitted.Weights[2 * i] / unit * standard.Weights["Creatures"].Mine,7:F2} {-fitted.Weights[2 * i + 1] / unit * standard.Weights["Creatures"].Mine,7:F2}   (standard {standard.Weights[standard.Terms[i].Name].Mine:F2})");
    }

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
