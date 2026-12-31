using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// The deck a player carries, as it can be played now. <see cref="Copies"/> are the very ones that are in it, and <see cref="Side"/>
/// those beside it. <see cref="Short"/> is how many of the basic <see cref="Land"/> it had to be made up to forty with, and
/// <see cref="Worn"/> the cards left out because their copies are too ragged to play without sleeves.
/// </summary>
public sealed record CarriedDeck(int DeckId, string Name, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, int Short, string Land, IReadOnlyList<Copy> Copies, IReadOnlyList<Copy> Side, IReadOnlyList<string> Worn);

public sealed partial class WorldGame
{
    public IReadOnlyList<DeckView> Decks(int id) => Decks(id, store.Copies(id));

    IReadOnlyList<DeckView> Decks(int id, IReadOnlyList<Copy> copies)
    {
        var owned = copies.ToLookup(x => x.Name);
        return store.Decks(id).Select(x => new DeckView(x.DeckId, x.Name, x.Notes, x.Modified, x.Main, x.Sideboard, Problems(x.Main, x.Sideboard, owned))).ToList();
    }

    /// <summary>What keeps a deck from being played: what would anywhere, and cards the player hasn't got, hasn't got by them, or has played to rags.</summary>
    IReadOnlyList<string> Problems(IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side, ILookup<string, Copy> owned) =>
    [
        .. pool.Problems(main, side),
        .. main.Concat(side).GroupBy(x => x.Name).Where(x => !Starters.IsFree(x.Key)).Select(x =>
        {
            var (needs, has, by, fit) = (x.Sum(e => e.Count), owned[x.Key].Count(), owned[x.Key].Count(c => !c.Stored), owned[x.Key].Count(c => !c.Stored && c.Playable));
            return needs > has ? $"{x.Key}: {needs} in the deck, and you have {has}"
                : needs > by ? $"{x.Key}: {needs} in the deck, and {has - by} of your {has} on a shelf in your shop"
                : needs > fit ? $"{x.Key}: too worn to play without sleeves"
                : null;
        }).Where(x => x is not null),
    ];

    public object Save(int id, int? deck, DeckBody body)
    {
        Need(id);
        var name = body.Name?.Trim() is { Length: > 0 } given ? given[..Math.Min(given.Length, 200)] : "Untitled deck";
        var saved = store.Save(id, deck, name, body.Notes ?? "", body.Main ?? [], body.Sideboard ?? []);
        return Decks(id).First(x => x.Id == saved);
    }

    /// <summary>
    /// The deck the player carries, without the copies they no longer have by them or that are too ragged, and made up to forty with the
    /// basic land it has most of; or null when they carry none. It is played with the best copies: those in sleeves first, since
    /// that is what sleeves are for, then the least worn. With <paramref name="ragged"/> the worn ones are counted in, to be sleeved.
    /// </summary>
    public CarriedDeck Carried(int id, bool ragged = false)
    {
        var player = Need(id);
        if (store.Decks(id).FirstOrDefault(x => x.DeckId == player.DeckId) is not { } deck)
            return null;
        var by = store.Copies(id).Where(x => !x.Stored).ToLookup(x => x.Name);
        var left = by.ToDictionary(x => x.Key, x => new Queue<Copy>(Best(x).Where(c => ragged || c.Playable).Take(pool.Card(x.Key)?.Limit ?? int.MaxValue)));
        var worn = new List<string>();
        (List<DeckEntry>, List<Copy>) Have(IEnumerable<DeckEntry> entries)
        {
            var (have, copies) = (new List<DeckEntry>(), new List<Copy>());
            foreach (var x in entries)
            {
                if (Starters.IsFree(x.Name)) { have.Add(x); continue; }
                var those = left.GetValueOrDefault(x.Name);
                var count = those is null || pool.Card(x.Name) is null ? 0 : Math.Min(x.Count, those.Count);
                if (count < x.Count && by[x.Name].Any(c => !c.Playable) && !worn.Contains(x.Name))
                    worn.Add(x.Name);
                if (count == 0)
                    continue;
                for (var n = 0; n < count; n++)
                    copies.Add(those.Dequeue());
                have.Add(x with { Count = count });
            }
            return (have, copies);
        }
        var (main, played) = Have(deck.Main);
        var (side, beside) = Have(deck.Sideboard);
        var lands = main.Where(x => Starters.IsFree(x.Name)).MaxBy(x => x.Count)?.Name ?? Starters.Basics[player.Color];
        var needs = Math.Max(0, Least - main.Sum(x => x.Count));
        if (needs > 0)
            main = [.. main.Where(x => x.Name != lands), new DeckEntry(lands, main.Where(x => x.Name == lands).Sum(x => x.Count) + needs)];
        return new(deck.DeckId, deck.Name, main, side, needs, lands, played, beside, worn);
    }

    /// <summary>The best copy of a card first.</summary>
    internal static IEnumerable<Copy> Best(IEnumerable<Copy> copies) => copies.OrderBy(x => Condition.Sleeves[x.Sleeve].Wear).ThenBy(x => x.Wear).ThenByDescending(x => x.Foil).ThenBy(x => x.Id);

    /// <summary>The fewest cards a duel is played with.</summary>
    public const int Least = 40;
}
