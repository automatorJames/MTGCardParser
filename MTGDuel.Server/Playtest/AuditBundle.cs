using System.Text;
using MTGDuel.Server.Audit;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Play;

namespace MTGDuel.Server.Playtest;

/// <summary>
/// Everything the auditor reads of one game, once: the playtester's notes, the invariant checks' findings, and the
/// game's digest (Audit/GameDigest: every card's printed text, each turn's board, the log, and each resolution with the
/// changes it made), served in parts small enough for any model's context.
/// </summary>
public static class AuditBundle
{
    public const int PartChars = 40_000;

    public static string Build(Match match, int game, string log, IReadOnlyList<PlaytestNote> notes, IReadOnlyList<InvariantFinding> findings, DeckCatalog decks, CardCatalog cards)
    {
        var text = new StringBuilder();
        var status = match.Status();
        text.AppendLine($"AUDIT BUNDLE match {match.Id} game {game} (protocol {PlaytestProtocol.Version})");
        foreach (var s in status.Seats)
            text.AppendLine($"seat {s.Index}: {s.Name} ({(s.Human ? "playtester" : "bot " + s.Bot)}), deck {s.DeckId}");
        if (status.Games.FirstOrDefault(x => x.GameNumber == game) is { } result)
            text.AppendLine($"result: {(result.WinnerSeat is int w ? $"seat {w} won" : "drawn")} ({result.Reason}) after {result.Turns} turns");
        else
            text.AppendLine("result: the game hasn't ended");
        text.AppendLine();
        var mine = notes.Where(x => x.Game == game).ToList();
        text.AppendLine($"PLAYTESTER NOTES ({mine.Count}): suspicions to confirm or dismiss");
        foreach (var n in mine)
            text.AppendLine($"  t{n.Turn} #{n.LogIndex}: {n.Text}");
        var found = findings.Where(x => x.Game == game).ToList();
        text.AppendLine($"INVARIANT FINDINGS ({found.Count}): from the server's checks, no AI; high = nothing in the rules allows it, medium = a rare card could");
        foreach (var f in found)
            text.AppendLine($"  [{f.Confidence}] {f.Check} t{f.Turn} {f.Step} #{f.LogIndex}: {f.Text}");
        text.AppendLine();
        if (log is null || !File.Exists(log))
            text.AppendLine("(No game log to digest.)");
        else
            text.Append(GameDigest.Build(log, decks, cards).Text);
        return text.ToString();
    }

    /// <summary>The bundle cut at line ends into parts of about <see cref="PartChars"/>.</summary>
    public static IReadOnlyList<string> Parts(string bundle)
    {
        var parts = new List<string>();
        var at = 0;
        while (at < bundle.Length)
        {
            var end = Math.Min(bundle.Length, at + PartChars);
            if (end < bundle.Length && bundle.LastIndexOf('\n', end - 1, end - at) is var cut and > 0 && cut > at)
                end = cut + 1;
            parts.Add(bundle[at..end]);
            at = end;
        }
        return parts.Count == 0 ? [""] : parts;
    }
}
