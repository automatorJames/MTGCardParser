namespace MTGWorld.Server;

/// <summary>A card and which set it is from.</summary>
public sealed record Printed(string Name, string Set);

/// <summary>
/// Cards that are hard to come by. What one wins is what creatures play, and nobody plays the bad ones; so what turns up by chance, in a chest, a courier's bag or a
/// hole in the ground, leans towards pockets of the album that are empty, and of those towards cards no deck out there has. It gives nothing much away: a card that is
/// worth more than <see cref="Dearest"/> comes as seldom as ever.
/// </summary>
public sealed class Strays(Market market, Calendar calendar)
{
    /// <summary>How often a find is one of these, if there is one to be had; and how often it is of the latest set, if that lacks any.</summary>
    public const double Leans = 0.5, Latest = 0.6;

    /// <summary>The most one of them may be worth, by its rarity: about what a card of it is worth as a rule, or less.</summary>
    public static readonly int[] Dearest = [10, 25, 75, 75];

    /// <summary>In how many decks of those who roam each card is, by how many sets are out.</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<int, IReadOnlyDictionary<string, int>> _played = [];

    IReadOnlyDictionary<string, int> Played(int released) => _played.GetOrAdd(released, r =>
        Rivals.All.Where(x => calendar.FirstSet(x.Name)?.Index <= r).SelectMany(x => Rivals.At(x.Name, r).Deck.Select(c => c.Name).Distinct()).CountBy(x => x).ToDictionary());

    /// <summary>How many of those who roam have a card in their decks.</summary>
    public int PlayedBy(string card, int released) => Played(released).GetValueOrDefault(card);

    /// <summary>One card the player hasn't got of a rarity, that few play or none, or null if there is none to be had. The rarity is that of the market, which is what a find is measured by.</summary>
    public Printed Missing(Work w, int player, Random chance, int rarity, Func<string, bool> may = null)
    {
        var (released, dearest) = (w.Released(player), Dearest[Math.Clamp(rarity, 0, 3)]);
        var sets = Collected.Missing(w, player, calendar)
            .Select(x => (x.Set, Names: x.Names.Where(n => (may is null || may(n)) && market.Of(n) is { Price: > 0, Joke: false } card && card.Rarity == Math.Min(rarity, 2) && card.Price <= dearest).ToList()))
            .Where(x => x.Names.Count > 0).ToList();
        if (sets.Count == 0)
            return null;
        // An older set is the likelier the more of it there is to find.
        var (set, names) = sets[^1].Set.Index == released && chance.NextDouble() < Latest ? sets[^1] : Weighed(chance, sets);
        var name = Enumerable.Range(0, 4).Select(_ => names[chance.Next(names.Count)]).MinBy(n => PlayedBy(n, released));
        return new(name, set.Code);
    }

    static (CardSet Set, List<string> Names) Weighed(Random chance, List<(CardSet Set, List<string> Names)> sets)
    {
        var at = chance.Next(sets.Sum(x => x.Names.Count));
        return sets.First(x => (at -= x.Names.Count) < 0);
    }

    /// <summary>What turns up somewhere by chance: a card of a rarity, half the time one that is missing. Null if there is nothing at all.</summary>
    public Printed Find(Work w, int player, Random chance, int rarity, Printings printings, Func<CardValue, bool> may = null)
    {
        if (chance.NextDouble() < Leans && Missing(w, player, chance, rarity, may is null ? null : x => may(market.Of(x))) is { } stray)
            return stray;
        var released = w.Released(player);
        return market.Draw(chance, rarity, released, may) is { } card ? new(card.Name, printings.Any(chance, card.Name, released)) : null;
    }
}

/// <summary>The latest card that fell out of somebody's pocket: which duel it was (its ante), what it is and whose.</summary>
public sealed record PocketView(int Ante, string Card, string Set, int Copy, string Foe);

/// <summary>Now and then whoever is beaten on the road has a card on them besides the one they staked, which they don't play and the player hasn't got.</summary>
public sealed class PocketModule(WorldStore store, Market market, Calendar calendar) : IWorldModule
{
    /// <summary>How often. The tests, which count cards after a duel, have it at nothing.</summary>
    public double Often { get; set; } = 0.2;
    public const string At = "pocket";

    readonly Strays _strays = new(market, calendar);

    public string Key => "pocket";
    public object View(int player) => store.State(player, At) is { } x ? System.Text.Json.JsonSerializer.Deserialize<PocketView>(x, WorldStore.Json) : null;

    public void With(Work w, Deed deed)
    {
        if (deed.Kind == "duel" && deed.Get<bool?>("won") == true && deed.Get<string>("kind") is null or Balance.Road && Rivals.All.Any(x => x.Name == deed.Subject))
            Turn(w, deed.Player, Random.Shared, deed.Get<int>("ante"), deed.Get<string>("foe") ?? deed.Subject);
    }

    /// <summary>Turns out their pockets: mostly a common, if there is anything.</summary>
    public PocketView Turn(Work w, int player, Random chance, int ante, string foe, bool surely = false)
    {
        if (!surely && chance.NextDouble() >= Often)
            return null;
        var rarity = chance.NextDouble() switch { < 0.68 => 0, < 0.94 => 1, _ => 2 };
        if ((_strays.Missing(w, player, chance, rarity) ?? _strays.Missing(w, player, chance, 0)) is not { } card)
            return null;
        var found = new PocketView(ante, card.Name, card.Set, w.Gain(player, new NewCopy(card.Name, "pocket", foe, card.Set, false, Condition.Worn(chance, "found"))), foe);
        w.Put(player, At, System.Text.Json.JsonSerializer.Serialize(found, WorldStore.Json));
        return found;
    }
}
