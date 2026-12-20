using System.Text.RegularExpressions;
using MTGDuel.Server.Logs;

namespace MTGDuel.Server.Playtest;

/// <summary>
/// What a playtest report must hold before it's saved (protocol 2): the log index it's about (one the game has), the
/// card or cards (engine reports; names the corpus knows), what was expected and what happened instead; and whether
/// it looks like a report already filed (open, reopened or judged not a bug: an addressed one coming back is news).
/// </summary>
public static partial class ReportCheck
{
    /// <summary>The cards named in a report's cards field: "Card A; Card B" (a name may hold a comma, so ";" or "|" part them).</summary>
    public static IReadOnlyList<string> Cards(string cards) =>
        string.IsNullOrWhiteSpace(cards) ? [] : cards.Split([';', '|', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Everything wrong with a report, as one message for the agent to fix and file again; null when it's fine.</summary>
    public static string Problems(string category, string title, int? logIndex, IReadOnlyList<string> cards, string expected, string actual, int eventCount, Func<string, bool> knownCard)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(title))
            problems.Add("title: name the card and the symptom");
        if (logIndex is not int index)
            problems.Add("logIndex: the #index of the log line the bug shows at");
        else if (index < 0 || index >= eventCount)
            problems.Add($"logIndex: #{index} isn't in this game's log (0 to {eventCount - 1})");
        if (category == BugReportKinds.Engine && cards.Count == 0)
            problems.Add("cards: the card or cards involved, separated by ';'");
        var unknown = cards.Where(x => !knownCard(x)).ToList();
        if (unknown.Count > 0)
            problems.Add($"cards: no card named {string.Join(", ", unknown.Select(x => $"\"{x}\""))} (use the exact name, as the card tool finds it)");
        if (string.IsNullOrWhiteSpace(expected))
            problems.Add("expected: what the card text or rules say should have happened");
        if (string.IsNullOrWhiteSpace(actual))
            problems.Add("actual: what the game did instead");
        return problems.Count == 0 ? null : "Not filed. Fix: " + string.Join("; ", problems) + ".";
    }

    static readonly HashSet<string> Stop = ["the", "and", "for", "with", "its", "his", "her", "their", "that", "this", "from", "into", "onto", "when", "was", "were", "not", "but", "has", "had", "have", "does", "doesn", "didn", "isn", "aren", "wasn", "while", "after", "before", "of", "to", "on", "in", "is", "it", "a", "an", "at", "by", "or", "as", "be"];

    [GeneratedRegex(@"[a-z0-9']+")]
    private static partial Regex Word();

    static HashSet<string> Words(string text) => Word().Matches(text?.ToLowerInvariant() ?? "").Select(x => x.Value.Trim('\'')).Where(x => x.Length > 2 && !Stop.Contains(x)).ToHashSet();

    /// <summary>
    /// Reports that look like this one, most alike first: an open, reopened or not-a-bug report whose title names one of
    /// its cards and shares words with its title, or one whose title shares most of its words.
    /// </summary>
    public static IReadOnlyList<BugReportSummary> Duplicates(string title, IReadOnlyList<string> cards, IEnumerable<BugReportSummary> existing)
    {
        var mine = Words(title);
        var cardWords = cards.SelectMany(Words).ToHashSet();
        var found = new List<(BugReportSummary Report, double Score)>();
        foreach (var report in existing)
        {
            if (report.Status == BugReports.Addressed || string.IsNullOrWhiteSpace(report.Title))
                continue;
            var theirs = Words(report.Title);
            if (theirs.Count == 0 || mine.Count == 0)
                continue;
            var namesCard = cards.Any(c => report.Title.Contains(c, StringComparison.OrdinalIgnoreCase));
            // Alike beyond the card's own name: "Lightning Bolt deals no damage" and "Lightning Bolt: no damage dealt".
            var rest = mine.Except(cardWords).ToHashSet();
            var theirRest = theirs.Except(cardWords).ToHashSet();
            var restScore = rest.Count + theirRest.Count == 0 ? 1 : (double)rest.Intersect(theirRest).Count() / rest.Union(theirRest).Count();
            var score = (double)mine.Intersect(theirs).Count() / mine.Union(theirs).Count();
            if (namesCard && restScore >= 0.25 || score >= 0.6)
                found.Add((report, Math.Max(score, restScore)));
        }
        return found.OrderByDescending(x => x.Score).Take(3).Select(x => x.Report).ToList();
    }
}
