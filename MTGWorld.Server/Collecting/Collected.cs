namespace MTGWorld.Server;

/// <summary>
/// How much of a set the player has: <see cref="Of"/> and <see cref="Have"/> are its different cards and those they have, common, uncommon and rare;
/// <see cref="Four"/> is how near they are to four copies of each, in hundredths.
/// </summary>
public sealed record SetTally(string Key, string Name, string Code, IReadOnlyList<int> Of, IReadOnlyList<int> Have, int Four);

/// <summary>What a player has of each set, and what they haven't. A card counts for the set it was printed in, as in the album; a fake counts too, or it would be found out.</summary>
public static class Collected
{
    /// <summary>So many of a card are all one can play.</summary>
    public const int Playset = 4;

    sealed record Row(string Name, string Set, int Count);

    static IEnumerable<Row> Rows(Work w, int player) => w.Query<Row>("select Name, [Set], count(*) Count from WorldCopy where PlayerId = @player group by Name, [Set]", new { player });

    /// <summary>The cards of one set they have.</summary>
    public static HashSet<string> Names(Work w, int player, CardSet set) =>
        [.. w.Query<string>("select distinct Name from WorldCopy where PlayerId = @player and [Set] in @codes", new { player, codes = set.Also.Append(set.Code).ToArray() }).Intersect(set.Cards.SelectMany(x => x))];

    /// <summary>Of all sets that are out, how many of each card they have, by the set's place and the card's name.</summary>
    static Dictionary<(int Set, string Name), int> Counts(Work w, int player, Calendar calendar)
    {
        var all = new Dictionary<(int, string), int>();
        foreach (var x in Rows(w, player))
            if (calendar.IndexOf(x.Set) is >= 0 and var set)
                all[(set, x.Name)] = all.GetValueOrDefault((set, x.Name)) + x.Count;
        return all;
    }

    public static IReadOnlyList<SetTally> Of(Work w, int player, Calendar calendar)
    {
        var counts = Counts(w, player, calendar);
        return [.. calendar.Out(w.Released(player)).Select(set => new SetTally(set.Key, set.Name, set.Code,
            [.. set.Cards.Select(x => x.Count)], [.. set.Cards.Select(x => x.Count(name => counts.ContainsKey((set.Index, name))))],
            set.Cards.SelectMany(x => x).Sum(name => Math.Min(Playset, counts.GetValueOrDefault((set.Index, name)))) * 100 / Math.Max(1, set.Count * Playset)))];
    }

    /// <summary>The cards missing from each set that is out, by the set.</summary>
    public static IReadOnlyList<(CardSet Set, IReadOnlyList<string> Names)> Missing(Work w, int player, Calendar calendar)
    {
        var counts = Counts(w, player, calendar);
        return [.. calendar.Out(w.Released(player)).Select(set => (set, (IReadOnlyList<string>)[.. set.Cards.SelectMany(x => x).Where(name => !counts.ContainsKey((set.Index, name)))]))];
    }
}
