using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>How someone drafts: how much a leaning to a color weighs with them, how soon they settle, how often they are mistaken, and what they can't pass by. An Eye is one for what a card costs.</summary>
public sealed record Temper(string Name, double Leaning = 1.2, double Commitment = 1, double Noise = 0.5, double Rares = 0, double Big = 0, double Cheap = 0, double Creatures = 0, double Eye = 0);

/// <summary>Someone in town who drafts. <see cref="Color"/> is numbered as everywhere, white to green; <see cref="Skill"/> is how well they play, 2 to 5.</summary>
public sealed record Townsperson(string Name, int Color, string Temper, int Skill, string Habit);

/// <summary>The seven at the table, and how they think: which card to take, and what to make of what they have.</summary>
public static class Drafters
{
    public static readonly Temper[] Tempers =
    [
        new("steady"), new("stubborn", Leaning: 3, Commitment: 1.4), new("fickle", Leaning: 0.4, Commitment: 0.6, Noise: 1.1), new("greedy", Rares: 0.7, Eye: 1.5), new("dealer", Eye: 2.5),
        new("mighty", Big: 0.35), new("hasty", Cheap: 0.35), new("crowded", Creatures: 0.8), new("sharp", Noise: 0.15, Leaning: 0.6),
    ];

    static readonly Dictionary<string, Temper> ByName = Tempers.ToDictionary(x => x.Name);

    public static readonly Townsperson[] Townsfolk =
    [
        new("Marla Quill", 1, "dealer", 5, "Writes down every pick in a very small book."),
        new("Old Tobbin", 4, "mighty", 3, "Has never thought a creature too large."),
        new("Pip Underbell", 3, "hasty", 3, "Picks before the pack has landed."),
        new("Sister Aldith", 0, "steady", 4, "Thanks each card for its trouble."),
        new("Grisk the Tanner", 2, "stubborn", 3, "Swamps. Always Swamps."),
        new("Wendeline Oat", 4, "crowded", 2, "Feels sorry for creatures left in the pack."),
        new("Dov Kettleby", 3, "greedy", 2, "Can smell a rare through the wrapper."),
        new("Professor Lund", 1, "fickle", 4, "Is testing a theory. It is a new theory each time."),
        new("Hob Farthing", 2, "dealer", 3, "Would like to know what you\u2019d take for that."),
        new("Isolde Marsh", 2, "sharp", 5, "Hums while she passes you the worse half."),
        new("Bram Cooper", 0, "crowded", 3, "Believes in strength through numbers, chiefly of squires."),
        new("Yolanda Finch", 1, "steady", 3, "Has a cousin who once countered a dragon."),
        new("Ulf Two-Hats", 4, "fickle", 2, "Wears one hat for picking and one for regretting."),
        new("Cinder Maddock", 3, "stubborn", 4, "If it doesn\u2019t burn, it goes left."),
        new("Aunt Perpetua", 0, "stubborn", 4, "Will not touch a black card without gloves."),
        new("Jory Larkspur", 4, "steady", 4, "Counts everyone\u2019s forests. Out loud."),
        new("Tamsin Wick", 2, "hasty", 3, "Prefers her endings early."),
        new("The Miller", 3, "dealer", 2, "Won\u2019t say what happened to the last deck."),
        new("Nell Copperpot", 1, "dealer", 3, "Only here for the pretty ones."),
        new("Brother Fenwick", 0, "fickle", 2, "Took a vow of poverty, and drafts accordingly."),
        new("Rook", 2, "dealer", 4, "Nobody has seen Rook arrive."),
        new("Agatha Thorne", 4, "sharp", 5, "Won last year. Mentions it."),
    ];

    /// <summary>How many dealers there are among any seven.</summary>
    public const int Dealers = 2;

    /// <summary>Who sits down with the player: any of them, but always so many dealers.</summary>
    public static IReadOnlyList<Townsperson> Company(Random chance)
    {
        var folk = Townsfolk.ToArray();
        chance.Shuffle(folk);
        Townsperson[] seven = [.. folk.Where(x => x.Temper == "dealer").Take(Dealers), .. folk.Where(x => x.Temper != "dealer").Take(Draft.Seats - 1 - Dealers)];
        chance.Shuffle(seven);
        return seven;
    }

    public static Townsperson Person(string name) => Townsfolk.FirstOrDefault(x => x.Name == name) ?? Townsfolk[0];

    /// <summary>What a drafter would rather have now, of a pack, given what they have: the place of the card in the pack.</summary>
    /// <param name="made">How many picks they have made: what they need and what they can still change follow from it.</param>
    public static int Choose(IReadOnlyList<PackCard> pack, IReadOnlyList<PackCard> pool, Townsperson who, Ratings ratings, Random chance)
    {
        var temper = ByName[who.Temper];
        var have = pool.Select(x => ratings.Of(x.Name)).ToList();
        var made = have.Count;
        // How deep they are in each color: by the cards worth playing there, and what they like to begin with.
        var depth = "WUBRG".ToDictionary(x => x, x => have.Where(c => c.Colors.Contains(x)).Sum(c => Math.Max(0, c.Score - 3.5) / c.Colors.Length));
        depth["WUBRG"[who.Color]] += temper.Leaning;
        var second = depth.Values.OrderDescending().ElementAt(1);
        var settled = Math.Min(1, temper.Commitment * made / 18.0);
        var creatures = have.Count(x => x.Creature);
        var (early, late) = (have.Count(x => x.Cost <= 2 && x.Creature), have.Count(x => x.Cost >= 5));

        double Worth(PackCard x)
        {
            var card = ratings.Of(x.Name);
            var score = card.Score + temper.Noise * Gauss(chance) + (x.Foil ? 0.3 : 0) + temper.Rares * x.Rarity
                // Nobody here passes a Black Lotus, whatever deck they are making, and dealers don't pass anything they could sell; it would be a living otherwise to pick for the money.
                + (1.6 + 0.5 * temper.Rares) * Math.Max(0, Math.Log2(Math.Max(1, card.Price) / 25.0))
                + temper.Eye * Math.Max(0, Math.Log2(Math.Max(1, card.Price * (x.Foil ? 2 : 1)) / 10.0));
            if (card.Land)
                return score;
            // A color they aren't in counts against a card the more, the further they have gone in others.
            var away = card.Colors.Length == 0 ? 0 : card.Colors.Max(c => 1 - Math.Min(1, (depth[c] + 0.5) / (second + 0.5)));
            score -= 4.5 * settled * away + (card.Colors.Length > 1 ? 0.8 * (card.Colors.Length - 1) * (1 - 0.5 * settled) : 0);
            if (card.Colors.Length > 2)
                score -= 1.5;
            if (card.Creature)
                score += temper.Creatures + Math.Clamp(0.5 * (made * 0.5 - creatures), 0, 2) + (made > 15 && early < made / 9 && card.Cost <= 2 ? 0.5 : 0);
            if (card.Cost >= 5)
                score += temper.Big * (card.Cost - 4) - (late > made / 5 + 1 ? 0.8 : 0);
            else if (card.Cost <= 2)
                score += temper.Cheap;
            // A third of the same card that isn't a creature, or is only good now and then, is one too many.
            if (!card.Creature && card.Score < 5)
                score -= 0.6 * pool.Count(p => p.Name == x.Name);
            return score;
        }

        return Enumerable.Range(0, pack.Count).MaxBy(i => Worth(pack[i]));
    }

    static double Gauss(Random chance) => Math.Sqrt(-2 * Math.Log(1 - chance.NextDouble())) * Math.Cos(2 * Math.PI * chance.NextDouble());

    public const int DeckSize = 40;
    const int Spells = 23;

    /// <summary>
    /// Forty cards from a pool: the best two colors, some twenty-three spells with enough creatures among them and not too
    /// many dear ones, and lands for them. A third color is touched only by a pool that hasn't enough in any two.
    /// </summary>
    public static IReadOnlyList<DeckEntry> Build(IReadOnlyList<string> pool, Ratings ratings)
    {
        var cards = pool.Select(ratings.Of).Where(x => !x.Land && x.Score > 0).ToList();
        var pairs = from a in Enumerable.Range(0, 5) from b in Enumerable.Range(a + 1, 4 - a) select $"{"WUBRG"[a]}{"WUBRG"[b]}";
        var best = pairs.Select(pair => Best(cards.Where(x => x.Colors.All(pair.Contains)).ToList(), pair)).MaxBy(x => x.Worth);
        var chosen = best.Cards;
        if (chosen.Count < Spells - 1)
        {
            // Not enough: the best of one more color, that one's cards with a single symbol of it first, and the others only if there are still too few.
            var third = "WUBRG".Except(best.Colors).Select(c => cards.Where(x => x.Colors.All(k => k == c || best.Colors.Contains(k)) && x.Colors.Contains(c)).OrderBy(x => x.Pips.GetValueOrDefault(c) > 1).ThenByDescending(x => x.Score).Take(Spells - 1 - chosen.Count).ToList()).MaxBy(x => x.Sum(c => c.Score));
            chosen = [.. chosen, .. third];
        }
        var lands = DeckSize - chosen.Count;
        // The lands by the symbols asked for, and of each color played three at the least.
        var pips = chosen.SelectMany(x => x.Pips).GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.Sum(p => p.Value));
        if (pips.Count == 0)
            pips['W'] = 1;
        var total = pips.Values.Sum();
        var split = pips.ToDictionary(x => x.Key, x => Math.Max(Math.Min(3, lands / pips.Count), (int)((double)lands * x.Value / total)));
        while (split.Values.Sum() != lands)
        {
            var off = split.Values.Sum() < lands ? 1 : -1;
            var at = pips.Keys.MaxBy(c => off * ((double)lands * pips[c] / total - split[c]) + (off < 0 && split[c] <= 3 ? -100 : 0));
            split[at] += off;
        }
        return [.. chosen.GroupBy(x => x.Name).Select(x => new DeckEntry(x.Key, x.Count())), .. split.Where(x => x.Value > 0).OrderByDescending(x => x.Value).Select(x => new DeckEntry(Starters.Basics["WUBRG".IndexOf(x.Key)], x.Value))];
    }

    static (string Colors, List<DraftCard> Cards, double Worth) Best(List<DraftCard> able, string colors)
    {
        var chosen = new List<DraftCard>();
        double Now(DraftCard x)
        {
            var creatures = chosen.Count(c => c.Creature);
            var dear = chosen.Count(c => c.Cost >= 5);
            return x.Score
                + (x.Creature ? creatures < 15 ? 1.2 : -0.5 * (creatures - 14) : 0)
                - (x.Cost >= 5 ? 0.45 * Math.Max(0, dear - 2) : 0) - (x.Cost >= 7 ? 0.6 * chosen.Count(c => c.Cost >= 7) : 0)
                + (x.Creature && x.Cost is 2 or 3 ? 0.4 : 0);
        }
        var left = able.ToList();
        while (chosen.Count < Spells && left.Count > 0)
        {
            var next = left.MaxBy(Now);
            left.Remove(next);
            chosen.Add(next);
        }
        return (colors, chosen, chosen.Sum(x => x.Score) + 0.3 * Math.Min(15, chosen.Count(x => x.Creature)));
    }

    /// <summary>How good a deck looks: the mean of its spells, with something off for too few creatures. Two are compared by it when there is no time to play.</summary>
    public static double Judge(IReadOnlyList<DeckEntry> deck, Ratings ratings)
    {
        var spells = deck.Where(x => !Starters.IsFree(x.Name)).SelectMany(x => Enumerable.Repeat(ratings.Of(x.Name), x.Count)).Where(x => !x.Land).ToList();
        return spells.Count == 0 ? 0 : spells.Average(x => x.Score) - 0.1 * Math.Max(0, 13 - spells.Count(x => x.Creature));
    }
}
