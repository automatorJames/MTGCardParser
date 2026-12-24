using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;

namespace MTGDuel.Server.Audit;

/// <summary>
/// <c>MTGDuel.Server likeness FOLDER [pairs=1] [trades=1] [ganged=1] [list=40] [--Duel:Setting=value ...]</c>: how far the rollouts' player attacks and
/// blocks as a person did, over the saved games in a folder that a person played against a bot. The search looks ahead at a game against that
/// player: where it never does what people do (two blockers on one attacker), the search takes an attack for free that isn't.
/// </summary>
public static class LikenessCommand
{
    public static int Run(string[] args)
    {
        var options = args.Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && !x[0].StartsWith("--", StringComparison.Ordinal)).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var builder = WebApplication.CreateBuilder([.. args.Where(x => x.StartsWith("--", StringComparison.Ordinal))]);
        var settings = builder.Configuration.GetSection("Duel").Get<DuelSettings>() ?? new DuelSettings();
        settings.ResolveAgainst(builder.Environment.ContentRootPath);
        if (args.FirstOrDefault(x => !x.Contains('=')) is not { } folder || !Directory.Exists(folder))
        {
            Console.WriteLine("likeness: no such folder: likeness FOLDER [pairs=1] ...");
            return 2;
        }
        var catalog = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
        IDecisionMaker Policy(int seed) => new HeuristicAgent(seed, extraAttackerChance: Number("extra", 10) / 100.0, pairs: Number("pairs", 0) != 0, trades: Number("trades", 0) != 0);
        IDecisionMaker Guess(int seed) => Number("ganged", 0) != 0 ? MTGEngine.Agents.Search.SearchAgent.Gang(Policy(seed)) : Policy(seed);

        var (attacks, sameAttacks, sent, alsoSent, onlyGuessed) = (0, 0, 0, 0, 0);
        var (blocks, sameBlocks) = (0, 0);
        // How many blockers an attacker met, the person's and the guess: [person, guess], two standing for two or more.
        var met = new int[3, 3];
        var shown = Number("list", 0);
        var (games, stopped) = (0, 0);
        foreach (var file in Directory.GetFiles(folder, "*.jsonl").Order())
        {
            GameReplay replay;
            try
            {
                replay = GameReplay.Read(file);
            }
            catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException)
            {
                continue;
            }
            if (replay.Header.Players.FirstOrDefault(x => x.Kind == "human") is not { } person || replay.Header.Players.All(x => x.Kind == "human"))
                continue;
            games++;
            try
            {
                replay.Run(catalog, (game, index, decision) =>
                {
                    if (decision.Player.Value != person.Player || replay.Answers[index].Auto)
                        return;
                    var state = game.State;
                    string Named(ObjectId id) => state.Object(id) is { } o ? $"{(o.FaceDown ? "face-down " : "")}{o.Card.Name}" : "?";
                    void Show(string kind, string did, string guess)
                    {
                        if (shown-- > 0)
                            Console.WriteLine($"{Path.GetFileName(file)[4..15]} [{index}] T{state.Turn} {kind}: {(did.Length == 0 ? "none" : did)} | guessed {(guess.Length == 0 ? "none" : guess)}");
                    }
                    var response = replay.Answers[index].Response.ToResponse();
                    var guess = Guess(index).Decide(state, decision);
                    if (decision is ChooseAttackers { Candidates.Count: > 0 } attackers)
                    {
                        ObjectId[] Sent(DecisionResponse x) => (x.Attacks?.Select(a => a.Attacker) ?? x.Objects ?? []).ToArray();
                        var (did, guessed) = (Sent(response), Sent(guess));
                        attacks++;
                        sent += did.Length;
                        alsoSent += did.Intersect(guessed).Count();
                        onlyGuessed += guessed.Except(did).Count();
                        if (did.Select(Named).Order().SequenceEqual(guessed.Select(Named).Order()))
                            sameAttacks++;
                        else
                            Show("attack", string.Join(", ", did.Select(Named)), string.Join(", ", guessed.Select(Named)));
                    }
                    else if (decision is ChooseBlockers { LegalBlocks.Count: > 0 } blockers)
                    {
                        var (did, guessed) = ((response.Blocks ?? []).ToList(), (guess.Blocks ?? []).ToList());
                        blocks++;
                        foreach (var attacker in blockers.LegalBlocks.Select(b => b.Attacker).Distinct())
                            met[Math.Min(2, did.Count(b => b.Attacker == attacker)), Math.Min(2, guessed.Count(b => b.Attacker == attacker))]++;
                        string[] Told(List<(ObjectId Blocker, ObjectId Attacker)> x) => x.Select(b => $"{Named(b.Attacker)} by {Named(b.Blocker)}").Order().ToArray();
                        if (Told(did).SequenceEqual(Told(guessed)))
                            sameBlocks++;
                        else
                            Show("block", string.Join(", ", Told(did)), string.Join(", ", Told(guessed)));
                    }
                });
            }
            catch (Exception ex) when (ex is GameReplay.Diverged or InvalidDataException or ArgumentException or InvalidOperationException)
            {
                stopped++;
            }
        }
        Console.WriteLine($"{games} games, {stopped} of them only to where they no longer play the same way");
        Console.WriteLine($"attacks: {sameAttacks} of {attacks} the same ({(attacks == 0 ? 0 : sameAttacks / (double)attacks):P0}); of {sent} creatures sent the guess sends {alsoSent}, and {onlyGuessed} that stayed home");
        Console.WriteLine($"blocks: {sameBlocks} of {blocks} the same ({(blocks == 0 ? 0 : sameBlocks / (double)blocks):P0})");
        for (var i = 0; i < 3; i++)
            Console.WriteLine($"  an attacker met by {(i == 2 ? "two or more" : i)}: guessed none {met[i, 0]}, one {met[i, 1]}, two or more {met[i, 2]}");
        return 0;
    }
}
