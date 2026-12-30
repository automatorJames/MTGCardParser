namespace MTGWorld.Server;

/// <summary>
/// What a store remembers of the copies that came from it: what was paid for each. It never gives more than that for one of them
/// again, however prices have moved since, so that nobody gets rich between one counter and itself. In other towns nobody asks.
/// </summary>
public static class Receipts
{
    public const string Tables = """
        if object_id('WorldReceipt') is null create table WorldReceipt (
            PlayerId int not null constraint FK_WorldReceipt_Player references WorldPlayer on delete cascade, CopyId int not null, ShopId int not null, Paid int not null,
            constraint PK_WorldReceipt primary key (PlayerId, CopyId, ShopId));
        """;

    public static void Write(Work w, int player, int copy, int shop, int paid)
    {
        // A basic land is free, and no copy.
        if (copy > 0)
            w.Execute("insert WorldReceipt (PlayerId, CopyId, ShopId, Paid) values (@player, @copy, @shop, @paid)", new { player, copy, shop, paid });
    }

    /// <summary>What was paid at a shop for each of the player's copies that came from there.</summary>
    public static IReadOnlyDictionary<int, int> Of(Work w, int player, int shop) =>
        w.Query<(int Copy, int Paid)>("select r.CopyId, r.Paid from WorldReceipt r join WorldCopy c on c.CopyId = r.CopyId where r.PlayerId = @player and r.ShopId = @shop", new { player, shop }).ToDictionary(x => x.Copy, x => x.Paid);

    /// <summary>
    /// Copies went for another one, with somebody who isn't a shop: what it cost at each shop any of them came from is what those cost there, and half
    /// their worth for the others. Without this a town's collector would be the way round its keeper. Where several came for them, share is this one's part of it.
    /// </summary>
    public static void Pass(Work w, int player, IReadOnlyList<Copy> given, int copy, Func<Copy, int> worth, decimal share = 1)
    {
        var paid = w.Query<(int Copy, int Shop, int Paid)>("select CopyId, ShopId, Paid from WorldReceipt where PlayerId = @player and CopyId in @ids", new { player, ids = given.Select(x => x.Id) });
        foreach (var shop in paid.GroupBy(x => x.Shop))
            Write(w, player, copy, shop.Key, (int)Math.Ceiling(share * given.Sum(g => shop.Where(x => x.Copy == g.Id).Select(x => (int?)x.Paid).FirstOrDefault() ?? worth(g) / 2)));
    }

    /// <summary>The copies named, to be handed over by hand and not over the counter: the player's own, none of them false or left at an inn, and none that the carried deck needs.</summary>
    public static IReadOnlyList<Copy> Offered(Work w, int player, IReadOnlyList<int> copies, string fake)
    {
        var which = (copies ?? []).Distinct().ToList();
        var owned = w.Copies(player).Where(x => !x.Stored).ToList();
        var given = owned.IntersectBy(which, x => x.Id).ToList();
        if (given.Count == 0 || given.Count != which.Count)
            throw new RefusedException("You haven\u2019t got that.");
        if (given.Any(x => x.Fake))
            throw new RefusedException(fake);
        Spared(w, player, owned, given);
        return given;
    }

    /// <summary>Refuses if the carried deck needs any of the copies that are to go, by what the player has by them.</summary>
    public static void Spared(Work w, int player, IReadOnlyList<Copy> owned, IReadOnlyList<Copy> given)
    {
        foreach (var pile in given.GroupBy(x => x.Name))
        {
            var needed = w.Scalar<int>("select isnull(sum(c.Count), 0) from WorldDeckCard c join WorldPlayer p on p.DeckId = c.DeckId where p.PlayerId = @player and c.Name = @name", new { player, name = pile.Key });
            if (owned.Count(x => x.Name == pile.Key) - pile.Count() < needed)
                throw new RefusedException($"Your deck needs {pile.Key}. Take it out of the deck first.");
        }
    }
}
