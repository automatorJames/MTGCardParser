using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGDuel.Server.Audit;

/// <summary>
/// <c>MTGDuel.Server shorthand LOG... [show=40] [--Duel:Setting=value ...]</c>: saved games (the paths of their logs) played again, and in each position where a player starts a main
/// phase or a combat, the bots' own idea of the rules put beside the engine's (<see cref="ShorthandCheck"/>).
/// </summary>
public static class ShorthandCommand
{
    public static int Run(string[] args)
    {
        var builder = WebApplication.CreateBuilder([.. args.Where(x => x.StartsWith("--", StringComparison.Ordinal))]);
        var settings = builder.Configuration.GetSection("Duel").Get<DuelSettings>() ?? new DuelSettings();
        settings.ResolveAgainst(builder.Environment.ContentRootPath);
        var logs = args.Where(x => !x.Contains('=') && File.Exists(x)).ToList();
        if (logs.Count == 0 || !File.Exists(settings.RulesPath))
        {
            Console.WriteLine($"shorthand: {(logs.Count == 0 ? "no log given" : $"no rules at {settings.RulesPath}")}: shorthand LOG... [show=40] [--Duel:RulesPath=...]");
            return 2;
        }
        var catalog = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
        var check = new ShorthandCheck();
        foreach (var log in logs)
        {
            var seen = new HashSet<(int, Step, int)>();
            try
            {
                GameReplay.Read(log).Run(catalog, (game, _, decision) =>
                {
                    if (decision is ChooseAction choose && seen.Add((game.State.Turn, game.State.Step, choose.Player.Value)))
                        check.Look(game, choose, $"{Path.GetFileNameWithoutExtension(log)} T{game.State.Turn}");
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{Path.GetFileName(log)} stopped: {ex.Message.Split('\n')[0]}");
            }
        }
        foreach (var line in check.Report(args.FirstOrDefault(x => x.StartsWith("show=", StringComparison.Ordinal)) is { } show && int.TryParse(show[5..], out var most) ? most : 40))
            Console.WriteLine(line);
        return 0;
    }
}
