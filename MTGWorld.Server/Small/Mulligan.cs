namespace MTGWorld.Server;

/// <summary>Something the paper may have got wind of: a deed, the card it was about and what that is worth. The rest of what is known of it is in the detail.</summary>
public sealed record News(string Kind, string Subject, int Count, DateTime At, object Detail, string Card, int Price, string Set);

/// <summary>What the Daily Mulligan goes by: the player's latest doings, the newest first. How it is told is the client's (world/mulligan).</summary>
public sealed class Mulligan(WorldStore store, Ledger ledger, Market market, ICalendar calendar) : IWorldModule
{
    static readonly string[] Kinds = ["duel", "found", "bought", "sold", "release", "draft", "cup", "guardian", "bounty", "robbed", "robber", "patch"];
    public const int Most = 25;

    public string Key => "mulligan";
    public void Map(RouteGroupBuilder world) => world.MapGet("/players/{id:int}/mulligan", (int id) => Latest(id));

    public IReadOnlyList<News> Latest(int player)
    {
        if (store.Player(player) is null)
            throw new RefusedException("There is no such game.");
        return [.. Kinds.SelectMany(x => ledger.Latest(player, x, Most)).OrderByDescending(x => x.At).Select(Tell)];
    }

    News Tell(Deed x)
    {
        var card = x.Kind is "duel" ? x.Get<string>("card") : x.Kind is "found" or "bought" or "sold" or "robbed" ? x.Subject : null;
        var set = x.Kind is "release" or "draft" or "cup" ? calendar.Sets.FirstOrDefault(s => s.Key == x.Subject)?.Name : null;
        return new(x.Kind, x.Subject, x.Count, x.At, x.Detail, card, card is null ? 0 : market.Of(card)?.Price ?? 0, set);
    }
}
