using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>A set as it comes out in the game: its place in the order, what it is called, and the code its cards bear.</summary>
public record WorldSet(int Index, string Key, string Name, string Code);

/// <summary>
/// Which card is in which set, and so which cards there are yet. "Released" is always the place in <see cref="Sets"/> of the
/// latest that is out.
/// </summary>
public interface ICalendar
{
    IReadOnlyList<WorldSet> Sets { get; }

    /// <summary>Whether any set with this card in it is out.</summary>
    bool IsOut(string card, int released);

    /// <summary>The first set a card was in, or null if it is in none of them.</summary>
    WorldSet FirstSet(string card);

    /// <summary>The sets a card is in, first to last.</summary>
    IReadOnlyList<WorldSet> SetsOf(string card);
}

/// <summary>The calendar as the card pool tells it, by every set a card was printed in.</summary>
public sealed class PlainCalendar(CardPool pool) : ICalendar
{
    public IReadOnlyList<WorldSet> Sets { get; } =
        [.. """
            alpha Alpha lea; arabian Arabian Nights arn; antiquities Antiquities atq; legends Legends leg; dark The Dark drk; fallen Fallen Empires fem;
            iceage Ice Age ice; homelands Homelands hml; alliances Alliances all; mirage Mirage mir; visions Visions vis; weatherlight Weatherlight wth;
            tempest Tempest tmp; stronghold Stronghold sth; exodus Exodus exo; saga Urza's Saga usg; legacy Urza's Legacy ulg; destiny Urza's Destiny uds;
            masques Mercadian Masques mmq; nemesis Nemesis nem; prophecy Prophecy pcy; invasion Invasion inv; planeshift Planeshift pls; apocalypse Apocalypse apc;
            odyssey Odyssey ody; torment Torment tor; judgment Judgment jud; onslaught Onslaught ons; legions Legions lgn; scourge Scourge scg
            """.Split(';', StringSplitOptions.TrimEntries).Select((x, i) => new WorldSet(i, x[..x.IndexOf(' ')], x[(x.IndexOf(' ') + 1)..^4], x[^3..]))];

    /// <summary>Alpha stands for Beta and Unlimited too, which have the same cards.</summary>
    static readonly HashSet<string> Alpha = ["lea", "leb", "2ed"];

    public IReadOnlyList<WorldSet> SetsOf(string card)
    {
        var printed = pool.Card(card)?.Sets ?? [];
        return [.. Sets.Where(x => x.Index == 0 ? printed.Any(Alpha.Contains) : printed.Contains(x.Code))];
    }

    public WorldSet FirstSet(string card) => SetsOf(card).FirstOrDefault();
    public bool IsOut(string card, int released) => FirstSet(card)?.Index <= released;
}

/// <summary>Which printing a copy of a card is.</summary>
public sealed class Printings(ICalendar calendar, CardPool pool)
{
    /// <summary>
    /// The code of the set a copy is from: the giver's <paramref name="own"/> if the card is in it, or the latest that is out and
    /// has it. A card of none of the game's sets, as old games may have, bears the set the card pool shows it in.
    /// </summary>
    public string Of(string card, int released, WorldSet own = null)
    {
        var sets = calendar.SetsOf(card);
        if (sets.Count == 0)
            return pool.Card(card)?.Set ?? "";
        return (own is not null && sets.Contains(own) ? own : sets.LastOrDefault(x => x.Index <= released, sets[0])).Code;
    }

    /// <summary>Any printing that is out, one as likely as another: what turns up in a shop or a chest.</summary>
    public string Any(Random chance, string card, int released)
    {
        var sets = calendar.SetsOf(card).Where(x => x.Index <= released).ToList();
        return sets.Count == 0 ? Of(card, released) : sets[chance.Next(sets.Count)].Code;
    }

    /// <summary>The set a creature is of: the first its own card was in.</summary>
    public WorldSet SetOf(string creature) => calendar.FirstSet(creature);

    public IReadOnlyList<WorldSet> Sets => calendar.Sets;
}
