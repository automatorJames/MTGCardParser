using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGDuel.Server.Audit;

/// <summary>
/// <c>MTGDuel.Server unweighed LOG [bot=search] [judge=search,people=1] [seat=bot|person|both] [most=64] [ahead=0.02] [played=120] [--Duel:Setting=value ...]</c>: at each choice of a saved
/// game, the legal plays today's bot wouldn't even weigh (every other attack and block, actions held back, modes, targets, X, what is given up), and whether one of
/// them is better than all it weighs. No number of rollouts mends that. All are looked ahead at briefly; the best two of each kind of them, and the best
/// three weighed, again on other deals; one ahead there by <c>ahead</c> is played to the end against the best two weighed, <c>played</c> times each. A line tells
/// of each decision and kind: how many weren't weighed, how far the best of them was ahead at the horizon, and, played out, the wins of each.
/// With <c>strong=40</c>, those are played on so many times by the search bot on both sides too, on the first of the same deals (<c>strongbot=search,rollouts=8</c>), for <c>strongturns=15</c> more turns at the most, what isn't over then counted as the evaluation has it: simple
/// players waste what is held for later, a counterspell above all. A line <c>strong</c> tells the wins of each and how far the play not weighed is ahead of the first and
/// of the second weighed, with 95% intervals. A playout takes a thread five to twenty seconds, so name the choices: <c>at=113,240</c> (the number each line has)
/// and <c>only=held back</c> (the kind); those are played on however far behind they were. <c>threads=6</c> is how many threads it takes (all of them otherwise).
/// <c>passing=1</c> looks only at the attacks and blocks chosen where the player could do nothing but pass; <c>listed=1</c> only names the plans weighed at each choice, <c>listed=2</c> with the rollouts each got and the win chance seen, what an order of two plays came to (<see cref="SearchAgent.LastOrder"/>), and the time and rollouts in all.
/// </summary>
public static class UnweighedCommand
{
    /// <summary>Plans played to the end by <paramref name="players"/> on both sides, all on the same deals: the plans, the wins of each, how often, how far the first is ahead of each of the others, with 95% intervals, and what one took on its thread.</summary>
    public static string Strongly(SearchAgent by, Game game, ChooseAction choose, List<Plan> plans, int times, int index, int turns, Func<int, IDecisionMaker> players)
    {
        var played = by.Study(game, choose.Player, choose.Options, plans, times, index, turns, whole: false, players: players);
        // (A game not over by then, two full boards that can take a thread minutes, counts as the evaluation has it.)
        double Worth(SearchAgent.StudiedPlayout x) => x.Won is { } winner ? winner ? 1 : 0 : x.At.LastOrDefault(s => s is not null) is { } end ? by.Judged(end, game.State.Turn, choose.Player) : 0.5;
        var won = played.Select(x => x.Select(Worth).ToList()).ToList();
        string Ahead(List<double> of)
        {
            var apart = won[0].Zip(of, (x, y) => x - y).ToList();
            var mean = apart.Average();
            return $"{mean:+0.000;-0.000} ±{1.96 * Math.Sqrt(apart.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, apart.Count - 1) / apart.Count):0.000}";
        }
        return $"{string.Join(" / ", plans.Select(x => x.Describe(game.State, choose.Options)))}\t{string.Join("/", won.Select(x => $"{x.Sum():0.0}"))}\t{times}\t{string.Join("\t", won.Skip(1).Select(Ahead))}\t{played.SelectMany(x => x).Average(x => x.Seconds):0.0} s each, {played.Sum(x => x.Count(y => y.Won is null))} not over";
    }

    public static int Run(string[] args)
    {
        var options = args.Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && !x[0].StartsWith("--", StringComparison.Ordinal)).ToDictionary(x => x[0], x => x[1]);
        double Real(string key, double fallback) => double.TryParse(options.GetValueOrDefault(key), System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : fallback;
        var builder = WebApplication.CreateBuilder([.. args.Where(x => x.StartsWith("--", StringComparison.Ordinal))]);
        var settings = builder.Configuration.GetSection("Duel").Get<DuelSettings>() ?? new DuelSettings();
        settings.ResolveAgainst(builder.Environment.ContentRootPath);
        if (args.FirstOrDefault(x => !x.Contains('=')) is not { } file || !File.Exists(file) || !File.Exists(settings.RulesPath))
        {
            Console.WriteLine("unweighed: no such log, or no rules: unweighed LOG [seat=both] ... --Duel:RulesPath=...");
            return 2;
        }
        var replay = GameReplay.Read(file);
        var catalog = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
        if (replay.Header.Players.FirstOrDefault(x => x.Kind == "bot") is not { } bot)
        {
            Console.WriteLine("unweighed: no bot played in this game");
            return 2;
        }
        BotSpec Spec(string text)
        {
            var parts = text.Split(',');
            return new(parts[0], parts.Skip(1).Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]));
        }
        var decks = BotFactory.LikelyDecks(catalog, null, bot.Cards);
        var (most, ahead, played, seat) = ((int)Real("most", 64), Real("ahead", 0.02), (int)Real("played", 120), options.GetValueOrDefault("seat", "bot"));
        var weigher = (SearchAgent)BotFactory.Create(Spec(options.GetValueOrDefault("bot", "search")), 7919, decks);
        var judge = (SearchAgent)BotFactory.Create(Spec(options.GetValueOrDefault("judge", "search,people=1") + (options.TryGetValue("threads", out var threads) ? $",threads={threads}" : "")), 7919, decks);
        var (name, choices) = (Path.GetFileNameWithoutExtension(file), 0);
        var (strong, strongBot) = ((int)Real("strong", 0), Spec(options.GetValueOrDefault("strongbot", "search,rollouts=8") + ",threads=1"));
        var at = options.GetValueOrDefault("at")?.Split(',').Select(int.Parse).ToHashSet();
        var only = options.GetValueOrDefault("only");

        void Look(Game game, int index, ChooseAction choose)
        {
            var state = game.State;
            var plans = weigher.Plans(game, choose);
            if (plans.Count == 0)
                return;
            if (options.GetValueOrDefault("listed") is "1" or "2")
            {
                choices++;
                if (options["listed"] == "2")
                {
                    var (clock, before) = (System.Diagnostics.Stopwatch.StartNew(), weigher.Stats.Rollouts);
                    weigher.Decide(game, choose);
                    Console.WriteLine($"searched\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t{weigher.LastSearch.Count}\t{weigher.LastSearch.Sum(x => x.Rollouts)}\t{weigher.LastTaken}\t{string.Join(" / ", weigher.LastSearch.Select(x => $"{x.Plan} {x.WinChance:0.000} of {x.Rollouts}"))}\t{weigher.LastOrder}\t{clock.Elapsed.TotalMilliseconds:0} ms\t{weigher.Stats.Rollouts - before} rollouts");
                    return;
                }
                Console.WriteLine($"listed\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t{plans.Count}\t{string.Join(" / ", plans.Select(x => x.Describe(state, choose.Options)))}");
                return;
            }
            List<string> tooMany = [];
            var others = weigher.Unweighed(game, choose, plans, most, tooMany);
            foreach (var kind in tooMany)
                Console.WriteLine($"many\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t{kind}");
            static double Mean(double?[] x) => x.Any(y => y is not null) ? x.Average(y => y ?? 0) : -1;
            var first = judge.Weigh(game, choose.Player, plans, 0, 16, index).Select(Mean).ToList();
            var ranked = Enumerable.Range(0, plans.Count).OrderByDescending(i => first[i]).Select(i => plans[i]).ToList();
            // What is decided on the way of the best that does something is weighed by no search: the rollouts' player answers.
            if (ranked.Take(2).FirstOrDefault(x => choose.Options[x.Action] is not PassPriority) is { } acting)
                others.AddRange(judge.OtherAnswers(game, choose, acting));
            choices++;
            if (others.Count == 0)
            {
                Console.WriteLine($"all\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t-\t{plans.Count}\t0");
                return;
            }
            var screened = judge.Weigh(game, choose.Player, others.Select(x => x.Plan).ToList(), 0, 16, index).Select(Mean).ToList();
            var known = ranked.Take(3).ToList();
            var known2 = judge.Weigh(game, choose.Player, known, 16, 64, index).Select(Mean).ToList();
            foreach (var kind in others.Select((x, i) => (x.Kind, x.Plan, Value: screened[i])).GroupBy(x => x.Kind).Where(x => only is null || x.Key == only))
            {
                var tried = kind.OrderByDescending(x => x.Value).Take(2).Select(x => x.Plan).ToList();
                var tried2 = judge.Weigh(game, choose.Player, tried, 16, 64, index).Select(Mean).ToList();
                var (best, lead) = (tried2.IndexOf(tried2.Max()), tried2.Max() - known2.Max());
                var line = $"\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t{kind.Key}\t{plans.Count}\t{kind.Count()}\t{lead:0.000}\t{tried[best].Describe(state, choose.Options)}\t{known[known2.IndexOf(known2.Max())].Describe(state, choose.Options)}";
                if (lead < ahead && at is null)
                {
                    Console.WriteLine("behind" + line);
                    continue;
                }
                var two = Enumerable.Range(0, known.Count).OrderByDescending(i => known2[i]).Take(2).Select(i => known[i]).ToList();
                var won = judge.Study(game, choose.Player, choose.Options, [tried[best], .. two], played, index).Select(x => x.Select(y => y.Won == true ? 1.0 : y.Won is null ? 0.5 : 0).ToList()).ToList();
                // The better of the two weighed by one half of the deals, measured on the other, both ways.
                var gain = Enumerable.Range(0, 2).Average(half =>
                {
                    double Part(List<double> x, int part) => x.Where((_, i) => i % 2 == part).DefaultIfEmpty(0).Average();
                    return Part(won[0], half) - Part(won.Skip(1).MaxBy(x => Part(x, 1 - half)), half);
                });
                Console.WriteLine($"played{line}\t{string.Join("/", won.Select(x => x.Sum()))}\t{played}\t{gain:0.000}");
                if (strong > 0)
                {
                    Console.WriteLine($"strong\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t{kind.Key}\t{Strongly(judge, game, choose, [tried[best], .. two], strong, index, (int)Real("strongturns", 15), s => BotFactory.Create(strongBot, s, decks))}");
                }
            }
        }

        try
        {
            replay.Run(catalog, (game, index, decision) =>
            {
                // (With nothing to do but pass there is still the attack, or the block, to choose: half of the bot's combats, with its mana spent.)
                if (decision is ChooseAction { Paying: null } choose && (choose.Options.Count > 1 ? options.GetValueOrDefault("passing") != "1" : game.State.StackIsEmpty
                        && (game.State.ActivePlayer == choose.Player ? game.State.Step == Step.BeginCombat : game.State.Step == Step.DeclareAttackers)) && game.CanCopy && SearchAgent.KeyStop(game.State, choose.Player)
                    && at?.Contains(index) != false && (seat == "both" || seat == "bot" == (choose.Player.Value == bot.Player)))
                    Look(game, index, choose);
            });
        }
        catch (Exception ex) when (ex is GameReplay.Diverged or InvalidDataException)
        {
            Console.WriteLine($"stopped\t{name}\t{ex.Message}");
        }
        Console.WriteLine($"done\t{name}\t{choices}");
        return 0;
    }
}
