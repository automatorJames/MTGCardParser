namespace MTGWorld.Server;

/// <summary>Why a price is unlike what it is elsewhere, and which way: 1 for more and -1 for less. Why is one of <see cref="Leaning.Why"/>, or house, taste or ours.</summary>
public sealed record Sign(int Way, string Why);
/// <summary>By the ware's id and by the copy's: only those that stand out have one.</summary>
public sealed record SignsView(IReadOnlyDictionary<int, Sign> Wares, IReadOnlyDictionary<int, Sign> Copies);
/// <summary>The card the keeper is missing, and what they'd give for it: for the player's own copy, if they have one at hand, or for a clean one.</summary>
public sealed record MissingView(string Name, int Pays, int? Copy);
/// <summary>What stands in the glass cabinet. Without a price it isn't for sale, or not to a stranger.</summary>
public sealed record GlassView(string Name, string Set, bool Foil, int? Price, bool Sold);
/// <summary>What the keeper has to tell: the season, which set the town is mad about and which it is tired of, what is missed in a town nearby, and in which of those the card is that the player wishes for.</summary>
public sealed record TalkView(int Season, string Sought, string Stale, RumorView Rumor, RumorView Wish = null);
public sealed record RumorView(int Town, string Name);

/// <summary>The card in a store's cabinet: what it is, what it costs, and since when it is there, or when it was sold.</summary>
public sealed record Glass(string Name, string Set, bool Foil, int Price, int Day, bool Sold = false)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;
}

/// <summary>What there is in a town for one who trades: the card its keeper is missing, and the one in the cabinet.</summary>
public sealed partial class Stores
{
    /// <summary>What is asked for the card in the cabinet, in hundredths of its worth; for how many days the cushion is empty after; and for how many coins one must have dealt at a store to be no stranger there.</summary>
    public const int Dear = 160, EmptyDays = 4, Regular = 400;
    /// <summary>How often a store has what a town nearby is missing.</summary>
    const double Luckily = 0.3;

    /// <summary>What this store gives for a copy: never more than it had for it.</summary>
    static int Capped(int gives, Copy c, IReadOnlyDictionary<int, int> paid) => paid.TryGetValue(c.Id, out var had) ? Math.Min(gives, had) : gives;

    IReadOnlyDictionary<int, int> Paid(int id, int shop) => store.Together(w => Receipts.Of(w, id, shop));

    /// <summary>The card in the cabinet: a rare one, and the best of a few.</summary>
    public Glass Display(Random chance, int day, int released)
    {
        if (Enumerable.Range(0, 3).Select(_ => market.Draw(chance, 2, released, x => x.Price >= 80)).MaxBy(x => x?.Price ?? 0) is not { } card)
            return null;
        var foil = Condition.IsFoil(chance, 1 / 5.0);
        return new(card.Name, store.Printings.Any(chance, card.Name, released), foil, (market.Worth(card.Name, 0, foil) * Dear + 99) / 100, day);
    }

    /// <summary>Whether the player is no stranger here: the town is a friend of theirs, they have brought what was missing, or they have simply been in often enough.</summary>
    bool Known(Open x) => x.Kept.Favors > 0 || store.Together(w =>
        w.Scalar<int>("select count(*) from WorldLink where PlayerId = @id and Town = @shop", new { id = x.Player.PlayerId, shop = x.Shop }) > 0
        // (What was undone counts for nothing.
        || w.Scalar<int>("select isnull(sum(iif(Kind = 'back', -1, 1) * abs(Coins)), 0) from WorldTrade where PlayerId = @id and ShopId = @shop", new { id = x.Player.PlayerId, shop = x.Shop }) >= Regular);

    GlassView Cabinet(Open x) => x.Kept.Glass is not { } g ? null : new(g.Name, g.Set, g.Foil, !g.Sold && Known(x) ? g.Price : null, g.Sold);

    /// <summary>What the keeper is missing, unless it has been brought, or has come in by itself.</summary>
    string Missing(Open x) => x.Kept.Given == Market.Spell(x.Place) || market.Missing(x.Place) is not { } name || x.Shelf.Any(c => c.Name == name) || x.Kept.Lots.Any(l => l.Name == name) || x.Kept.Tray.Any(t => t.Name == name) ? null : name;

    MissingView Missed(Open x, IEnumerable<Copy> copies, IReadOnlyDictionary<int, int> paid)
    {
        if (Missing(x) is not { } name)
            return null;
        var best = copies.Where(c => c.Name == name).Select(c => (Copy: (int?)c.Id, Pays: Capped(market.Longs(x.Place, c), c, paid))).OrderByDescending(c => c.Pays).FirstOrDefault();
        return best.Copy is not null ? new(name, best.Pays, best.Copy) : new(name, market.Longs(x.Place, new Copy(0, name, store.Printings.Of(name, x.Released), false, false, 0, false, 0, 0, default, null, null, 0, 0)), null);
    }

    TalkView Talk(Open x)
    {
        var (sought, stale) = market.Sets(x.Place);
        var near = (x.Kept.Near ?? []).Select(t => (Town: t, Name: market.Missing(x.Place with { Town = t }))).Where(t => t.Name is not null).ToList();
        // What lies on this very shelf is worth telling before anything else.
        var told = near.FirstOrDefault(t => x.Shelf.Any(c => c.Name == t.Name));
        if (told.Name is null && near.Count > 0)
            told = near[x.Place.Day % near.Count];
        return new(x.Place.Season, sought is { } a ? calendar.Sets[a].Name : null, stale is { } b ? calendar.Sets[b].Name : null, told.Name is null ? null : new(told.Town, told.Name),
            store.Together(w => WishModule.Of(w, x.Player.PlayerId)) is { } wish && WishModule.Where(market, x.Place, x.Kept.Near, wish) is { } town ? new(town, wish.Name) : null);
    }

    Sign SignOf(Open x, Shelved c)
    {
        var lean = market.Lean(x.Place, c.Name, c.Set);
        var percent = lean.Percent * x.Terms.Percent / 100;
        var way = percent >= 113 ? 1 : percent <= 92 ? -1 : 0;
        return way == 0 ? null : new(way, lean.Percent != 100 && Math.Sign(lean.Percent - 100) == way ? lean.Why : "house");
    }

    Sign SignOf(Open x, Copy c, bool well, IReadOnlyDictionary<int, int> paid)
    {
        var lean = market.Lean(x.Place, c.Name, c.Set);
        return paid.ContainsKey(c.Id) ? new(-1, "ours") : well ? new(1, "taste") : lean.Percent >= 108 ? new(1, lean.Why) : lean.Percent <= 92 ? new(-1, lean.Why) : null;
    }

    static IReadOnlyDictionary<int, Sign> Only(IEnumerable<(int Id, Sign Sign)> all) => all.Where(x => x.Sign is not null).ToDictionary(x => x.Id, x => x.Sign);

    /// <summary>Hands the keeper the card they are missing.</summary>
    public StoreAnswer Favor(int id, int shop, StallDeal deal)
    {
        var x = Of(id, shop);
        var name = Missing(x) ?? throw new RefusedException("I\u2019m not missing any card just now. Thank you for asking.");
        store.Together(w =>
        {
            var copy = Receipts.Offered(w, id, [deal.Id ?? 0], "That card is a fake. I can\u2019t buy it.")[0];
            var kept = Held(w, id, shop);
            if (copy.Name != name || kept.Given == Market.Spell(x.Place))
                throw new RefusedException("That isn\u2019t the card I\u2019m missing.");
            var pays = Capped(market.Longs(x.Place, copy), copy, Receipts.Of(w, id, shop));
            w.Take(id, copy.Id, "sold", shop, pays);
            w.Coins(id, pays);
            w.Deed(id, "sold", name, 1, new { shop, coins = pays, missing = true });
            Keep(w, id, shop, kept with { Given = Market.Spell(x.Place), Favors = kept.Favors + 1 });
        });
        return Answer(id, shop);
    }

    /// <summary>Buys the card in the cabinet, for coins in every land.</summary>
    public StoreAnswer Unlock(int id, int shop, StoreDeal deal)
    {
        var x = Enter(id, shop);
        if (!Known(x))
            throw new RefusedException("That card isn\u2019t for sale. Not to a stranger, anyway.");
        store.Together(w =>
        {
            var kept = Held(w, id, shop);
            if (kept.Glass is not { Sold: false } g)
                throw new RefusedException("The card in the cabinet has been sold already.");
            if (g.Price != deal.Price)
                throw new RefusedException("The price has changed. Have another look.");
            w.Coins(id, -g.Price);
            Receipts.Write(w, id, w.Gain(id, new NewCopy(g.Name, "bought", deal.Where, g.Set, g.Foil), shop, -g.Price), shop, g.Price);
            w.Deed(id, "bought", g.Name, 1, new { shop, coins = g.Price, set = g.Set, cabinet = true });
            Keep(w, id, shop, kept with { Glass = g with { Sold = true, Day = kept.Day } });
        });
        return Answer(id, shop);
    }
}
