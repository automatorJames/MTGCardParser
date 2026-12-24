using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGDuel.Server.Audit;

/// <summary>
/// <c>MTGDuel.Server rethink LOG turn=9 [seeds=10] [bot=search] [step=Main2] [--Duel:Setting=value ...]</c>: a saved game (a report's copy of its log
/// too) played again up to a turn, and there each choice of an action the bot made put to today's bot, with as many seeds:
/// what it did then, what it does now and what its search made of the candidates. A misplay reported by a player is mended when
/// this no longer shows it.
/// </summary>
public static class RethinkCommand
{
    public static int Run(string[] args)
    {
        var options = args.Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && !x[0].StartsWith("--", StringComparison.Ordinal)).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var builder = WebApplication.CreateBuilder([.. args.Where(x => x.StartsWith("--", StringComparison.Ordinal))]);
        var settings = builder.Configuration.GetSection("Duel").Get<DuelSettings>() ?? new DuelSettings();
        settings.ResolveAgainst(builder.Environment.ContentRootPath);
        var log = args.First(x => !x.Contains('='));
        var replay = GameReplay.Read(new[] { log, Path.Combine(settings.ReportsFolder, log), Path.Combine(settings.LogsFolder, log) }.First(File.Exists));
        var catalog = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
        var bot = replay.Header.Players.First(x => x.Kind == "bot");
        var decks = Bots.BotFactory.LikelyDecks(catalog, null, bot.Cards);
        Console.WriteLine($"{bot.Name} ({bot.Bot}) with {bot.DeckId}, guessing among {decks.Count} decks");
        var (turn, seeds, step) = (Number("turn", 0), Number("seeds", 10), options.GetValueOrDefault("step"));
        try
        {
            replay.Run(catalog, (game, index, decision) =>
            {
                if (game.State.Turn > turn)
                    throw new OperationCanceledException();
                if (game.State.Turn != turn || decision is not ChooseAction { Paying: null } choose || decision.Player.Value != bot.Player || step is not null && game.State.Step.ToString() != step)
                    return;
                string Named(int i) => i >= 0 && i < choose.Options.Count ? new Plan(i).Describe(game.State, choose.Options) : "?";
                var asked = Enumerable.Range(1, seeds).Select(seed =>
                {
                    var agent = Bots.BotFactory.Create(new BotSpec(options.GetValueOrDefault("bot", "search")), seed * 7919, decks);
                    var response = agent is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : agent.Decide(game.State, decision);
                    var search = agent as SearchAgent;
                    return (Choice: search?.LastTaken is { } taken && taken.StartsWith(Named(response.Index), StringComparison.Ordinal) ? taken : Named(response.Index), Search: search?.LastSearch ?? []);
                }).ToList();
                if (asked.All(x => x.Search.Count == 0) && asked.All(x => x.Choice == Named(replay.Answers[index].Response.Index)))
                    return;
                Console.WriteLine();
                Console.WriteLine($"decision {index}, turn {turn} {game.State.Step}: then {Named(replay.Answers[index].Response.Index)}; now {string.Join(", ", asked.GroupBy(x => x.Choice).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count()}"))}");
                foreach (var plan in asked.SelectMany(x => x.Search).GroupBy(x => x.Plan).OrderByDescending(x => x.Average(y => y.WinChance)))
                    Console.WriteLine($"    {plan.Average(x => x.WinChance):P1}  {plan.Average(x => x.Rollouts),5:F1} rollouts  best {asked.Count(x => x.Search.Count > 0 && x.Search[0].Plan == plan.Key),2}  {plan.Key}");
            });
        }
        catch (OperationCanceledException)
        {
        }
        return 0;
    }
}
