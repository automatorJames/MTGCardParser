using System.Text.Json;
using System.Text.Json.Nodes;

namespace ConsoleUtility;

/// <summary>
/// <c>evaltrain positions.jsonl [more.jsonl ...] [hidden=32] [epochs=80] [seed=1] [out=model.json] [linear=1] [target=outcome|value|mix]</c>: whether a learned
/// evaluation predicts who wins better than the standard one. Reads positions saved by <c>evalcheck … dump=</c> (the
/// standard terms' features and <see cref="MTGEngine.Agents.Evaluation.PositionFeatures"/>), splits them by game (a
/// quarter held out for testing, a quarter for choosing when to stop training), and compares on the held-out games:
/// logistic regression on the standard features (what evalcheck fits), the same on every feature, and a network with one
/// hidden layer on every feature. Log loss of a coin is 0.693. With <c>out</c>, the network is saved (feature names,
/// scaling, weights).
/// </summary>
static class EvalTrainCommands
{
    sealed record Row(int Game, int Turn, bool Won, double[] Standard, double[] All, double? Value);

    public static void Run(IEnumerable<string> arguments)
    {
        arguments = arguments.ToList();
        var files = arguments.Where(x => !x.Contains('=')).ToList();
        var options = arguments.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;

        var rows = new List<Row>();
        string[] names = null;
        var offset = 0;
        foreach (var file in files)
        {
            var lines = File.ReadLines(file).GetEnumerator();
            lines.MoveNext();
            var header = JsonNode.Parse(lines.Current)!;
            var fileNames = header["terms"]!.AsArray().SelectMany(x => new[] { $"{x}.mine", $"{x}.theirs" })
                .Concat(header["rich"]!.AsArray().Select(x => x!.GetValue<string>())).ToArray();
            names ??= fileNames;
            if (!names.SequenceEqual(fileNames))
                throw new InvalidOperationException($"{file} has different features from {files[0]}");
            var maxGame = 0;
            while (lines.MoveNext())
            {
                var x = JsonNode.Parse(lines.Current)!;
                var features = x["features"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
                var rich = x["rich"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
                var game = x["game"]!.GetValue<int>();
                maxGame = Math.Max(maxGame, game);
                rows.Add(new Row(offset + game, x["turn"]!.GetValue<int>(), x["won"]!.GetValue<bool>(), features, [.. features, .. rich], x["value"]?.GetValue<double>()));
            }
            offset += maxGame + 1;
        }
        var train = rows.Where(x => x.Game % 4 is 0 or 1).ToList();
        var validate = rows.Where(x => x.Game % 4 == 2).ToList();
        var test = rows.Where(x => x.Game % 4 == 3).ToList();
        Console.WriteLine($"{rows.Count:N0} positions from {rows.Select(x => x.Game).Distinct().Count():N0} games; {names!.Length} features; training on {train.Count:N0}, stopping on {validate.Count:N0}, testing on {test.Count:N0}.");

        void Report(string name, Func<Row, double> probability)
        {
            var scored = test.Select(x => (P: Math.Clamp(probability(x), 1e-6, 1 - 1e-6), x.Won, x.Turn)).ToList();
            var loss = scored.Average(x => x.Won ? -Math.Log(x.P) : -Math.Log(1 - x.P));
            string Accuracy(Func<int, bool> turns) =>
                scored.Where(x => turns(x.Turn)).ToList() is { Count: > 0 } some ? $"{some.Average(x => x.P > 0.5 == x.Won ? 1.0 : 0):P1}" : "-";
            Console.WriteLine($"{name,-34}{loss,10:F4}{Accuracy(_ => true),10}   {Accuracy(t => t <= 4)} / {Accuracy(t => t is > 4 and <= 8)} / {Accuracy(t => t > 8)}");
        }

        // target=outcome (who won), value (the search's estimate where there is one: evalcheck every=1), or mix (their average).
        var target = options.GetValueOrDefault("target", "outcome");
        double Target(Row x) => (target, x.Value) switch
        {
            ("value", { } v) => v,
            ("mix", { } v) => (v + (x.Won ? 1 : 0)) / 2,
            _ => x.Won ? 1 : 0,
        };
        Console.WriteLine($"Training target: {target} ({rows.Count(x => x.Value is not null):N0} positions have a search value); tested on who won.");
        Console.WriteLine($"{"model",-34}{"log loss",10}{"accuracy",10}   accuracy by turn: 1-4 / 5-8 / 9+");
        var random = new Random(Number("seed", 1));
        var standard = Network.Train(train.Select(x => (x.Standard, Target(x))).ToList(), validate.Select(x => (x.Standard, Target(x))).ToList(), 0, Number("epochs", 80), random);
        Report("logistic, standard features", x => standard.Predict(x.Standard));
        var linear = Network.Train(train.Select(x => (x.All, Target(x))).ToList(), validate.Select(x => (x.All, Target(x))).ToList(), 0, Number("epochs", 80), random);
        Report("logistic, every feature", x => linear.Predict(x.All));
        if (test.Count(x => x.Value is not null) * 2 > test.Count)
            Report("the search's own value", x => x.Value ?? 0.5);
        var hidden = Number("hidden", 32);
        var network = Network.Train(train.Select(x => (x.All, Target(x))).ToList(), validate.Select(x => (x.All, Target(x))).ToList(), hidden, Number("epochs", 80), random);
        Report($"network ({hidden} hidden), every feature", x => network.Predict(x.All));

        // The features the linear fit leans on most (weights on standardized features, logistic units).
        Console.WriteLine("Largest weights in the logistic fit on every feature (per standard deviation):");
        foreach (var (name, weight) in names.Zip(linear.Output).OrderByDescending(x => Math.Abs(x.Second)).Take(20))
            Console.WriteLine($"  {name,-30}{weight,8:F3}");

        if (options.GetValueOrDefault("out") is { } path)
        {
            // linear=1 saves the logistic fit on every feature instead of the network.
            var chosen = Number("linear", 0) != 0 ? linear : network;
            File.WriteAllText(path, chosen.ToJson(names));
            Console.WriteLine($"{(chosen == linear ? "Logistic fit" : "Network")} saved to {path}.");
        }
    }

    /// <summary>
    /// Logistic regression (no hidden layer) or one tanh hidden layer, on standardized features, trained with Adam on
    /// minibatches, keeping the epoch with the lowest validation log loss.
    /// </summary>
    sealed class Network
    {
        public double[] Mean, Scale;
        public double[][] Hidden;     // [unit][input + 1 for bias]
        public double[] Output;       // [hidden units, or inputs when none] + bias at the end

        public double Predict(double[] input)
        {
            var x = new double[input.Length];
            for (var i = 0; i < x.Length; i++)
                x[i] = (input[i] - Mean[i]) / Scale[i];
            var layer = Hidden.Length == 0 ? x : Hidden.Select(w => Math.Tanh(Dot(w, x))).ToArray();
            return 1 / (1 + Math.Exp(-Dot(Output, layer)));
        }

        static double Dot(double[] weights, double[] x)
        {
            var sum = weights[^1];
            for (var i = 0; i < x.Length; i++)
                sum += weights[i] * x[i];
            return sum;
        }

        public string ToJson(IReadOnlyList<string> names) =>
            JsonSerializer.Serialize(new { names, mean = Mean, scale = Scale, hidden = Hidden, output = Output }, new JsonSerializerOptions { WriteIndented = false });

        public static Network Train(List<(double[] X, double Y)> train, List<(double[] X, double Y)> validate, int hiddenUnits, int epochs, Random random)
        {
            var inputs = train[0].X.Length;
            var mean = Enumerable.Range(0, inputs).Select(i => train.Average(x => x.X[i])).ToArray();
            var scale = Enumerable.Range(0, inputs).Select(i => Math.Sqrt(train.Average(x => Math.Pow(x.X[i] - mean[i], 2))) is var s && s > 1e-9 ? s : 1).ToArray();
            double[] Standardize(double[] x) => x.Select((v, i) => (v - mean[i]) / scale[i]).ToArray();
            var data = train.Select(x => (X: Standardize(x.X), x.Y)).ToArray();

            var net = new Network
            {
                Mean = mean, Scale = scale,
                Hidden = Enumerable.Range(0, hiddenUnits).Select(_ => Enumerable.Range(0, inputs + 1).Select(i => i == inputs ? 0 : (random.NextDouble() * 2 - 1) / Math.Sqrt(inputs)).ToArray()).ToArray(),
                Output = new double[(hiddenUnits == 0 ? inputs : hiddenUnits) + 1],
            };
            if (hiddenUnits > 0)
                for (var i = 0; i < hiddenUnits; i++)
                    net.Output[i] = (random.NextDouble() * 2 - 1) / Math.Sqrt(hiddenUnits);
            var parameters = net.Hidden.Append(net.Output).ToArray();
            var m = parameters.Select(p => new double[p.Length]).ToArray();
            var v = parameters.Select(p => new double[p.Length]).ToArray();
            var gradient = parameters.Select(p => new double[p.Length]).ToArray();
            const double rate = 0.002, beta1 = 0.9, beta2 = 0.999, decay = 1e-4;
            const int batch = 256;
            var step = 0;
            double ValidationLoss() => validate.Average(x => net.Predict(x.X) is var p ? -x.Y * Math.Log(Math.Max(p, 1e-9)) - (1 - x.Y) * Math.Log(Math.Max(1 - p, 1e-9)) : 0);
            var best = (Loss: double.MaxValue, Hidden: net.Hidden.Select(x => (double[])x.Clone()).ToArray(), Output: (double[])net.Output.Clone());
            var stale = 0;
            var order = Enumerable.Range(0, data.Length).ToArray();
            var activations = new double[hiddenUnits];
            for (var epoch = 0; epoch < epochs && stale < 8; epoch++)
            {
                random.Shuffle(order);
                for (var start = 0; start < order.Length; start += batch)
                {
                    foreach (var g in gradient)
                        Array.Clear(g);
                    var end = Math.Min(order.Length, start + batch);
                    for (var k = start; k < end; k++)
                    {
                        var (x, y) = data[order[k]];
                        double[] layer;
                        if (hiddenUnits == 0)
                            layer = x;
                        else
                        {
                            for (var h = 0; h < hiddenUnits; h++)
                                activations[h] = Math.Tanh(Dot(net.Hidden[h], x));
                            layer = activations;
                        }
                        var error = 1 / (1 + Math.Exp(-Dot(net.Output, layer))) - y;
                        var outGrad = gradient[^1];
                        for (var i = 0; i < layer.Length; i++)
                            outGrad[i] += error * layer[i];
                        outGrad[^1] += error;
                        for (var h = 0; h < hiddenUnits; h++)
                        {
                            var back = error * net.Output[h] * (1 - activations[h] * activations[h]);
                            var hg = gradient[h];
                            for (var i = 0; i < x.Length; i++)
                                hg[i] += back * x[i];
                            hg[^1] += back;
                        }
                    }
                    step++;
                    var count = end - start;
                    for (var p = 0; p < parameters.Length; p++)
                        for (var i = 0; i < parameters[p].Length; i++)
                        {
                            var g = gradient[p][i] / count + (i < parameters[p].Length - 1 ? decay * parameters[p][i] : 0);
                            m[p][i] = beta1 * m[p][i] + (1 - beta1) * g;
                            v[p][i] = beta2 * v[p][i] + (1 - beta2) * g * g;
                            var mHat = m[p][i] / (1 - Math.Pow(beta1, step));
                            var vHat = v[p][i] / (1 - Math.Pow(beta2, step));
                            parameters[p][i] -= rate * mHat / (Math.Sqrt(vHat) + 1e-8);
                        }
                }
                var loss = ValidationLoss();
                if (loss < best.Loss - 1e-5)
                {
                    best = (loss, net.Hidden.Select(x => (double[])x.Clone()).ToArray(), (double[])net.Output.Clone());
                    stale = 0;
                }
                else
                    stale++;
            }
            net.Hidden = best.Hidden;
            net.Output = best.Output;
            return net;
        }
    }
}
