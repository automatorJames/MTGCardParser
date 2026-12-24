using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGDuel.Server.Audit;

/// <summary>
/// <c>MTGDuel.Server unweighed LOG [bot=search] [judge=search,people=1] [seat=bot|person|both] [most=64] [ahead=0.02] [played=120] [only=351,420] ["kind=held back"] [strong=40 [strongrolls=8]] [--Duel:Setting=value ...]</c>: at each choice of a saved
/// game, the legal plays today's bot wouldn't even weigh (every other attack and block, actions held back, modes, targets, X, what is given up), and whether one of
/// them is better than all it weighs. No number of rollouts mends that. All are looked ahead at briefly; the best two of each kind of them, and the best
/// three weighed, again on other deals; one ahead there by <c>ahead</c> is played to the end against the best two weighed, <c>played</c> times each. A line tells
/// of each decision and kind: how many weren't weighed, how far the best of them was ahead at the horizon, and, played out, the wins of each. With <c>strong</c>, the best
/// of each such kind and the best weighed are also played to the end by the search bot on both sides; <c>only</c> looks at the choices of those numbers, <c>kind</c> at that kind.
/// </summary>
public static class UnweighedCommand
{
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
        var judge = (SearchAgent)BotFactory.Create(Spec(options.GetValueOrDefault("judge", "search,people=1")), 7919, decks);
        var (strong, rolls) = ((int)Real("strong", 0), (int)Real("strongrolls", 8));
        var only = options.GetValueOrDefault("only")?.Split(',').Select(int.Parse).ToHashSet();
        var (name, choices) = (Path.GetFileNameWithoutExtension(file), 0);

        void Look(Game game, int index, ChooseAction choose)
        {
            var state = game.State;
            var plans = weigher.Plans(game, choose);
            if (plans.Count == 0)
                return;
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
            foreach (var kind in others.Select((x, i) => (x.Kind, x.Plan, Value: screened[i])).GroupBy(x => x.Kind).Where(x => options.GetValueOrDefault("kind", x.Key) == x.Key))
            {
                var tried = kind.OrderByDescending(x => x.Value).Take(2).Select(x => x.Plan).ToList();
                var tried2 = judge.Weigh(game, choose.Player, tried, 16, 64, index).Select(Mean).ToList();
                var (best, lead) = (tried2.IndexOf(tried2.Max()), tried2.Max() - known2.Max());
                var line = $"\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t{kind.Key}\t{plans.Count}\t{kind.Count()}\t{lead:0.000}\t{tried[best].Describe(state, choose.Options)}\t{known[known2.IndexOf(known2.Max())].Describe(state, choose.Options)}";
                if (lead < ahead)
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
                    // On both sides the search bot itself, which wastes less of what is kept in hand; on other deals than the play was picked by.
                    var better = judge.Study(game, choose.Player, choose.Options, [tried[best], two[0]], strong, index + 1_000_000, players: s => BotFactory.Create(Spec($"search,rollouts={rolls},threads=1"), s, decks))
                        .Select(x => x.Select(y => y.Won == true ? 1.0 : y.Won is null ? 0.5 : 0).ToList()).ToList();
                    Console.WriteLine($"strong{line}\t{string.Join("/", better.Select(x => x.Sum()))}\t{strong}\t{better[0].Zip(better[1], (a, b) => a - b).Average():0.000}\t{string.Join("", better[0].Zip(better[1], (a, b) => a > b ? "+" : a < b ? "-" : "="))}");
                }
            }
        }

        try
        {
            replay.Run(catalog, (game, index, decision) =>
            {
                if (only?.Contains(index) != false && decision is ChooseAction { Paying: null, Options.Count: > 1 } choose && game.CanCopy && SearchAgent.KeyStop(game.State, choose.Player)
                    && (seat == "both" || seat == "bot" == (choose.Player.Value == bot.Player)))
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
