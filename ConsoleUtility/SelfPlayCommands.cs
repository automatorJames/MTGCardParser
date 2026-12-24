using System.Text;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>selfplay rules.jsonl out=folder [decks=dsk] [games=20] [seed=1] [parallel=6] [threads=4] [maxturns=40] [without=thrift,pairs]</c>: the search
/// bot against itself with the duel service's own settings (MTGDuel.Server's BotFactory), each game written to a text
/// file for reading: the hands and boards, every choice either side had with more than one answer, what the search made
/// of the candidates, what was chosen, and what then happened. The deck pairs go round the format so that every deck is
/// played about equally. With <c>without</c>, the switches named (those of <see cref="SearchOptions"/>, and <c>wards</c>) are off.
/// <para>
/// <c>holds=N</c>: wherever a bot keeps its mana for an instant (<see cref="SearchOptions.Used"/>), passing and the permanent it would have cast are
/// each played to the end N times on the same deals, and a line says how many each won.
/// </para>
/// <para>
/// <c>again=FILE</c> plays those same games (the same <c>seed</c> and <c>without</c>) up to the decisions the file names, a line each ("82000001 81",
/// the game and the number in brackets; anything after is a note), and puts each to <c>bots</c> (8) bots with every switch on and to one with
/// <c>deep</c> (1600) rollouts: whether a misplay is mended, and on what margin. Nothing but these is written, to the console.
/// </para>
/// </summary>
static class SelfPlayCommands
{
    public static void Run(string rulesPath, IEnumerable<string> settings)
    {
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var format = options.GetValueOrDefault("decks", "dsk");
        var folder = options.GetValueOrDefault("out", "selfplay");
        Directory.CreateDirectory(folder);
        var decks = NetDecks.Load(rulesPath, "decks").Where(x => x.Format == format && x.Playable).ToList();
        var model = new DeckModel(decks.Select(x => x.Deck).ToList());
        var without = options.GetValueOrDefault("without", "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var (seed, threads, rollouts) = (Number("seed", 1), Number("threads", 4), Number("rollouts", 24));
        if (options.GetValueOrDefault("again") is { } again)
        {
            Again(again, decks, model, seed, threads, rollouts, without, options.GetValueOrDefault("off", "").Split(',').ToHashSet(StringComparer.OrdinalIgnoreCase), Number("bots", 8), Number("deep", 1600), Number("parallel", 2));
            return;
        }
        var summaries = new System.Collections.Concurrent.ConcurrentDictionary<int, string>();
        Parallel.For(0, Number("games", 20), new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Number("parallel", 6), 1, 8) }, g =>
        {
            // Each deck meets the next, then the one after that, …: ten games play each of ten decks twice.
            var (first, second) = (g % decks.Count, (g + 1 + g / decks.Count) % decks.Count);
            var gameSeed = seed + g;
            var search = new[] { Service(gameSeed + 7919, model, threads, without, rollouts), Service(gameSeed + 2 * 7919, model, threads, without, rollouts) };
            foreach (var bot in search)
            {
                bot.HoldPlayouts = Number("holds", 0);
                bot.HeldFor = (state, studied, ahead) =>
                {
                    var won = studied.Playouts.Select(x => x.Count(y => y.Won == true)).ToArray();
                    Console.WriteLine($"held\t{gameSeed}\tT{state.Turn}\t{state.Step}\t{studied.Plans[1]}\t{ahead:F3}\t{won[0]}\t{won[1]}\t{studied.Playouts[0].Count}\t{string.Join(", ", state.Player(studied.Player).Hand.Select(x => state.Object(x).Card.Name))}");
                };
            }
            using var writer = new StreamWriter(Path.Combine(folder, $"g{gameSeed:00}.txt"));
            var log = new GameText(writer);
            var game = Game.Start([decks[first].Deck, decks[second].Deck], search.Select(x => (IDecisionMaker)new Watched(x, log)).ToArray(), gameSeed, mulligans: true);
            writer.WriteLine($"game {gameSeed}: P0 {decks[first].Archetype} against P1 {decks[second].Archetype}");
            string error = null;
            try
            {
                game.Run(Number("maxturns", 40));
            }
            catch (Exception ex)
            {
                error = $"threw {ex.GetType().Name}: {ex.Message.Split('\n')[0]}";
            }
            log.Events(game);
            var (searched, seconds) = (search.Sum(x => x.Stats.Searched), search.Sum(x => x.Stats.Seconds));
            var end = $"game {gameSeed}: P0 {decks[first].Archetype} against P1 {decks[second].Archetype}: winner {game.State.Winner?.ToString() ?? "none"} on turn {game.State.Turn}, {log.Decisions} choices, {searched} searched, {(searched == 0 ? 0 : seconds / searched * 1000):N0} ms each{(error is null ? "" : $"; {error}")}";
            writer.WriteLine(end);
            summaries[g] = end;
            Console.Error.WriteLine(end);
        });
        foreach (var (_, line) in summaries.OrderBy(x => x.Key))
            Console.WriteLine(line);
    }

    static void Again(string file, List<NetDeck> decks, DeckModel model, int seed, int threads, int rollouts, IReadOnlySet<string> without, IReadOnlySet<string> off, int bots, int deep, int parallel)
    {
        var asked = File.ReadLines(file).Select(x => x.Split([' ', '\t'], 3, StringSplitOptions.RemoveEmptyEntries)).Where(x => x.Length > 1 && int.TryParse(x[0], out _) && int.TryParse(x[1], out _))
            .Select(x => (Game: int.Parse(x[0]), Number: int.Parse(x[1]), Note: x.ElementAtOrDefault(2) ?? "")).GroupBy(x => x.Game).ToList();
        Parallel.ForEach(asked, new ParallelOptions { MaxDegreeOfParallelism = parallel }, of =>
        {
            var g = of.Key - seed;
            var text = new StringBuilder();
            var last = of.Max(x => x.Number);
            var log = new GameText(TextWriter.Null);
            var agents = new[] { 1, 2 }.Select(i => (IDecisionMaker)new Watched(Service(of.Key + i * 7919, model, threads, without, rollouts), log, (game, decision, line) =>
            {
                foreach (var one in of.Where(x => x.Number == log.Decisions))
                {
                    text.AppendLine($"## {of.Key} [{one.Number}] {one.Note}\n   was: {line.Replace("\n", "\n   ")}");
                    string Answer(int s, int n, out SearchAgent bot)
                    {
                        bot = Service(s, model, threads, off, n);
                        var seen = new StringWriter();
                        new GameText(seen, true).Decision(game, decision, bot.Decide(game, decision), null);
                        return bot.LastSearch.Count > 0 ? bot.LastTaken ?? "wins now" : seen.ToString().Split("=>").Last().Trim();
                    }
                    foreach (var same in Enumerable.Range(1, bots).Select(s => Answer(1000 + s, rollouts, out _)).GroupBy(x => x).OrderByDescending(x => x.Count()))
                        text.AppendLine($"   {same.Count()}/{bots}: {same.Key}");
                    if (deep > 0 && decision is ChooseAction)
                    {
                        var answer = Answer(77, deep, out var bot);
                        text.AppendLine($"   deep: {answer}\n      {string.Join("\n      ", bot.LastSearch.Take(8).Select(x => $"{x.WinChance:F3}/{x.Rollouts} {x.Plan}"))}");
                    }
                }
                if (log.Decisions >= last)
                    throw new OperationCanceledException();
            })).ToArray();
            var playing = Game.Start([decks[g % decks.Count].Deck, decks[(g + 1 + g / decks.Count) % decks.Count].Deck], agents, of.Key, mulligans: true);
            try
            {
                playing.Run(40);
            }
            catch (OperationCanceledException)
            {
            }
            lock (asked)
                Console.Write(text);
        });
    }

    /// <summary>The search bot as the duel service builds it.</summary>
    public static SearchAgent Service(int seed, DeckModel decks, int threads, IReadOnlySet<string> without = null, int rollouts = 24, double explore = 0)
    {
        bool On(string name) => without?.Contains(name) != true;
        HeuristicAgent Heuristic(int s, bool restrain = false) => new(s, restrain: restrain, cardWards: On("wards"), picks: On("picks"), wiseLands: On("wiselands"), wiseCosts: On("wisecosts"), spared: On("spared"));
        var options = new SearchOptions(Rollouts: rollouts, Seed: seed, RolloutPolicy: s => Heuristic(s), Decks: decks, Parallelism: threads, HoldTricks: true, HoldInstants: true, CardWards: On("wards"), Explore: explore);
        // (A new record, so its switches can still be set by name.)
        foreach (var property in typeof(SearchOptions).GetProperties().Where(x => x.PropertyType == typeof(bool) && !On(x.Name)))
            property.SetValue(options, false);
        return new(Heuristic(seed, restrain: true), options);
    }

    sealed class Watched(SearchAgent inner, GameText log, Action<Game, Decision, string> then = null) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => inner.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var before = inner.LastSearch;
            var response = inner.Decide(game, decision);
            if (log.Decision(game, decision, response, ReferenceEquals(before, inner.LastSearch) ? null : inner.LastSearch) is { } line)
                then?.Invoke(game, decision, line);
            return response;
        }
    }
}
