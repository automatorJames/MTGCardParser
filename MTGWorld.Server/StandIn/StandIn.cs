using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>How close a stand-in comes to the card it is for, the closest first.</summary>
public enum Likeness { Same, TypeColorsCost, TypeColors, Colors, Type, Any, Land }

/// <summary>A card that could come into a deck for one that was lost: <see cref="Copy"/> is the player's own, or null for a basic land, which is free.</summary>
public sealed record StandIn(string Card, Copy Copy, Likeness Likeness, string Why);

/// <summary>
/// Which of the player's cards comes into a deck for one that is gone from it. Only what can be played in it counts: a copy the player has by them, that isn't in
/// the deck already or too ragged, of a card the deck may have another of. A basic land there always is.
/// </summary>
public static class StandIns
{
    const string Order = "WUBRG";
    static readonly string[] Colors = ["white", "blue", "black", "red", "green"], Kinds = ["Land", "Creature", "Planeswalker", "Instant", "Sorcery", "Artifact", "Enchantment"];

    /// <summary>What a card is before anything else: an artifact creature is a creature.</summary>
    static string Kind(PoolCard x) => Kinds.FirstOrDefault(x.Types.Contains) ?? "";

    static string Sorted(IEnumerable<string> colors) => string.Concat(colors.Select(x => x[0]).Where(Order.Contains).Distinct().OrderBy(x => Order.IndexOf(x)));

    /// <summary>How many lands of each color the deck has, and how often each is asked for in its costs.</summary>
    static (int[] Lands, int[] Asked) Mana(IReadOnlyList<DeckEntry> main, Func<string, PoolCard> card)
    {
        var (lands, asked) = (new int[5], new int[5]);
        foreach (var x in main)
        {
            var basic = Array.IndexOf(Starters.Basics, x.Name.Replace("Snow-Covered ", ""));
            if (basic >= 0)
                lands[basic] += x.Count;
            else if (card(x.Name) is { } known)
                foreach (var c in Kind(known) == "Land" ? Sorted(known.Identity) : (known.ManaCost ?? "").Where(Order.Contains))
                    (Kind(known) == "Land" ? lands : asked)[Order.IndexOf(c)] += x.Count;
        }
        return (lands, asked);
    }

    /// <summary>The colors a deck can play: those of its lands, or without any those of its cards.</summary>
    static string Playable(IReadOnlyList<DeckEntry> main, Func<string, PoolCard> card)
    {
        var (lands, asked) = Mana(main, card);
        var of = lands.Any(x => x > 0) ? lands : asked;
        return string.Concat(Order.Where((_, i) => of[i] > 0));
    }

    /// <summary>The basic land a deck wants most: of the color that is asked for most, for the lands of it there are.</summary>
    public static string Basic(IReadOnlyList<DeckEntry> main, Func<string, PoolCard> card, int color)
    {
        var (lands, asked) = Mana(main, card);
        double Share(int[] of, int i) => of.Sum() is > 0 and var all ? (double)of[i] / all : 0;
        return Starters.Basics[asked.Sum() + lands.Sum() == 0 ? color : Enumerable.Range(0, 5).Where(i => asked[i] > 0 || asked.Sum() == 0 && lands[i] > 0).MaxBy(i => asked.Sum() == 0 ? lands[i] : Share(asked, i) - Share(lands, i))];
    }

    /// <summary>
    /// The card that comes in for one <paramref name="lost"/> out of the main deck, which still lists it. <paramref name="copies"/> is all the player owns,
    /// <paramref name="worth"/> what a copy is worth, and <paramref name="color"/> the player's own.
    /// </summary>
    public static StandIn For(PoolCard lost, IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side, IReadOnlyList<Copy> copies, Func<string, PoolCard> card, Func<Copy, int> worth, int color)
    {
        var fit = copies.Where(x => !x.Stored && x.Playable).ToLookup(x => x.Name);
        // The list names cards, not copies: with as many left as the main deck has of it, one of them takes the place.
        var listed = main.Where(x => x.Name == lost.Name).Sum(x => x.Count);
        if (fit[lost.Name].Count() >= listed)
            return new(lost.Name, WorldGame.Best(fit[lost.Name]).ElementAtOrDefault(listed - 1), Likeness.Same, "Another copy of the same card.");

        var used = main.Concat(side).GroupBy(x => x.Name).ToDictionary(x => x.Key, x => x.Sum(e => e.Count));
        var free = new List<(PoolCard Card, Copy Copy, int Worth)>();
        foreach (var x in fit)
        {
            var there = used.GetValueOrDefault(x.Key);
            if (x.Key != lost.Name && card(x.Key) is { } known && there < (known.Limit ?? int.MaxValue) && WorldGame.Best(x).ElementAtOrDefault(there) is { } spare)
                free.Add((known, spare, worth(spare)));
        }
        var (kind, colors, plays) = (Kind(lost), Sorted(lost.Colors), Playable(main, card));
        bool Fits(string of) => of.All(plays.Contains);
        StandIn Best(Likeness likeness, Func<PoolCard, bool> which, Func<PoolCard, string> why) => free.Where(x => (Kind(x.Card) == "Land") == (kind == "Land") && which(x.Card))
            .OrderBy(x => Math.Abs(x.Card.ManaValue - lost.ManaValue)).ThenByDescending(x => x.Worth).ThenBy(x => x.Card.Name, StringComparer.Ordinal)
            .Select(x => new StandIn(x.Card.Name, x.Copy, likeness, why(x.Card))).FirstOrDefault();

        var basic = Basic(main.Select(x => x.Name == lost.Name ? x with { Count = x.Count - 1 } : x).ToList(), card, color);
        if (kind == "Land")
        {
            var makes = Sorted(lost.Identity);
            return Best(Likeness.TypeColors, x => Sorted(x.Identity) == makes, _ => "Also a land, for the same colors.")
                ?? Best(Likeness.Type, x => Fits(Sorted(x.Identity)), _ => "Also a land, for the colors of your deck.")
                ?? new(basic, null, Likeness.Land, "You have no other land to spare, and basic lands are free.");
        }
        return Best(Likeness.TypeColorsCost, x => Kind(x) == kind && Sorted(x.Colors) == colors && x.ManaValue == lost.ManaValue, x => $"Also {InWords(x)} for {x.ManaValue:0.#} mana.")
            ?? Best(Likeness.TypeColors, x => Kind(x) == kind && Sorted(x.Colors) == colors, x => $"Also {InWords(x)}, but for {x.ManaValue:0.#} mana.")
            ?? Best(Likeness.Colors, x => Sorted(x.Colors) == colors, x => $"Also {(colors == "" ? "colorless" : Named(colors))}: {InWords(x)} for {x.ManaValue:0.#} mana.")
            ?? Best(Likeness.Type, x => Kind(x) == kind && Fits(Sorted(x.Colors)), x => $"Your deck can play it: {InWords(x)} for {x.ManaValue:0.#} mana.")
            ?? Best(Likeness.Any, x => Fits(Sorted(x.Colors)), x => $"Your deck can play it: {InWords(x)} for {x.ManaValue:0.#} mana.")
            ?? new(basic, null, Likeness.Land, "You have no card to spare that this deck can play, and basic lands are free.");
    }

    static string Named(string colors) => string.Join(" and ", colors.Select(x => Colors[Order.IndexOf(x)]));

    /// <summary>"a red creature", "an artifact", "a white and blue instant".</summary>
    static string InWords(PoolCard x)
    {
        var (colors, kind) = (Sorted(x.Colors), Kind(x).ToLowerInvariant() is { Length: > 0 } known ? known : "card");
        var words = colors != "" ? $"{Named(colors)} {kind}" : kind == "artifact" ? kind : $"colorless {kind}";
        return $"{("aeiou".Contains(words[0]) ? "an" : "a")} {words}";
    }
}
