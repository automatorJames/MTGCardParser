using MTGEngine.Core;
using MTGRulesIR.Model;

namespace ConsoleUtility;

/// <summary>
/// The choice audit: where the engine took the first of more objects than a counted selection wanted, without the player
/// choosing ("return up to three cards from your graveyard" taking the first three). castcheck and abilitycheck install it
/// (<see cref="Resolver.SilentPick"/>) and list what it saw, by what was selected, with the cards.
/// </summary>
static class ChoiceAudit
{
    static readonly Dictionary<string, List<string>> _picks = [];

    /// <summary>The card being checked, which a silent pick is put down to.</summary>
    public static string Current { get; set; }

    public static void Install()
    {
        _picks.Clear();
        Resolver.SilentPick = (selector, matched, taken) =>
        {
            var key = $"{Describe(selector)} ({taken} of {(matched > 9 ? "10+" : matched.ToString())})";
            if (!_picks.TryGetValue(key, out var cards))
                _picks[key] = cards = [];
            if (Current is not null && !cards.Contains(Current))
                cards.Add(Current);
        };
    }

    public static void Uninstall() => Resolver.SilentPick = null;

    public static int Cards => _picks.Values.SelectMany(x => x).Distinct().Count();

    /// <summary>The report's section: each kind of selection taken silently, the most cards first.</summary>
    public static IEnumerable<string> Report()
    {
        yield return $"Taken without a choice (a counted selection took the first of more than it wanted; {Cards:N0} cards; what was selected, then the cards):";
        foreach (var (what, cards) in _picks.OrderByDescending(x => x.Value.Count).ThenBy(x => x.Key, StringComparer.Ordinal))
        {
            yield return $"  {cards.Count,5}  {what}";
            yield return "        " + string.Join("; ", cards.Take(12)) + (cards.Count > 12 ? "; …" : "");
        }
    }

    /// <summary>"Graveyard (You): Creature card", "Battlefield: nonland permanent you control".</summary>
    static string Describe(ObjectSelector selector)
    {
        var filter = selector.Filter;
        var zone = filter?.Zone?.Zone ?? "Battlefield";
        var owner = filter?.Zone?.Owner is PlayerSelector { Kind: var kind } ? $" ({kind})" : "";
        var parts = new List<string>();
        foreach (var q in filter?.Qualifiers ?? [])
            parts.Add((q.Negated ? "non" : "") + q.Quality);
        foreach (var k in filter?.Kinds ?? [])
            parts.Add(k.Value);
        if (filter?.Controller is { Player: PlayerSelector { Kind: var who }, Relation: var relation })
            parts.Add($"{relation} by {who}");
        if (filter?.With is { Count: > 0 } with)
            parts.Add("with " + string.Join(", ", with.Select(x => x.GetType().Name)));
        return $"{zone}{owner}: {(parts.Count == 0 ? "anything" : string.Join(" ", parts))}{(selector.UpTo ? ", up to" : "")}";
    }
}
