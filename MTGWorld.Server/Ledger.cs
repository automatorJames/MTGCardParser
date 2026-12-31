using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>
/// Something a player did, written down for good. What <see cref="Subject"/> and <see cref="Detail"/> are goes by the kind:
/// <list type="bullet">
/// <item>duel: the creature's card; ante (its number), won (null for a draw), turns, strength, deck, deckName, foe, place, card (what changed hands)</item>
/// <item>card: the card got; how, set, from, foil, copy</item>
/// <item>found: the card; place, coins</item>
/// <item>sold, bought: the card; shop, coins (what was paid for all of them)</item>
/// <item>lost: the card; creature, foe, strength, kind, key, copy (all of it, as it was)</item>
/// <item>link, unlink: a town that is the player's friend now, or no more; town (its number on the map), how</item>
/// <item>payoff: the creature whose duel was bought off (PayOff.cs), the count being the coins; ante, foe, strength, place</item>
/// <item>release: the set's key; set (its place in the order)</item>
/// <item>turned: the set the calendar was put at by hand (<see cref="Work.Turn"/>); from, set (their places in the order)</item>
/// </list>
/// </summary>
public sealed record Deed(int Player, string Kind, string Subject, int Count, JsonElement? Detail, DateTime At)
{
    /// <summary>A field of the detail, or the default where there is none.</summary>
    public T Get<T>(string field) =>
        Detail is { ValueKind: JsonValueKind.Object } detail && detail.TryGetProperty(field, out var x) && x.ValueKind != JsonValueKind.Null ? x.Deserialize<T>(WorldStore.Json) : default;
}

/// <summary>How a player has fared against a creature.</summary>
public sealed record Fared(string Creature, int Met, int Won, int Lost, DateTime First, DateTime Last);

/// <summary>How often a thing was done, and how many in all.</summary>
public sealed record Tally(string Subject, int Times, int Count, DateTime First, DateTime Last);

/// <summary>The deeds of the players: what statistics, bounties and prizes go by.</summary>
public sealed class Ledger(WorldStore store)
{
    /// <summary>Writes down a deed that is nothing but itself. One that goes with cards or coins belongs in their <see cref="Work"/>.</summary>
    public void Add(int player, string kind, string subject = null, int count = 1, object detail = null) =>
        store.Together(w => w.Deed(player, kind, subject, count, detail));

    const string Those = " from WorldDeed where PlayerId = @player and Kind = @kind and (@subject is null or Subject = @subject)";
    const string Columns = "select PlayerId Player, Kind, Subject, Count, Detail, At";

    sealed record Row(int Player, string Kind, string Subject, int Count, string Detail, DateTime At)
    {
        public Deed Deed => new(Player, Kind, Subject, Count, Detail is null ? null : JsonSerializer.Deserialize<JsonElement>(Detail), DateTime.SpecifyKind(At, DateTimeKind.Utc));
    }

    /// <summary>How many in all: a deed done with four cards counts four.</summary>
    public int Count(int player, string kind, string subject = null) =>
        store.Together(w => w.Scalar<int>("select isnull(sum(Count), 0)" + Those, new { player, kind, subject }));

    /// <summary>The first deed of a kind, or null.</summary>
    public Deed First(int player, string kind, string subject = null) =>
        store.Together(w => w.Query<Row>(Columns.Replace("select", "select top 1") + Those + " order by DeedId", new { player, kind, subject }).FirstOrDefault()?.Deed);

    /// <summary>The latest deeds of a kind, the newest first.</summary>
    public IReadOnlyList<Deed> Latest(int player, string kind, int most = 50, string subject = null) =>
        store.Together(w => w.Query<Row>(Columns.Replace("select", "select top (@most)") + Those + " order by DeedId desc", new { player, kind, subject, most }).Select(x => x.Deed).ToList());

    /// <summary>The deeds of a kind by their subject: each card got, each thing sold.</summary>
    public IReadOnlyList<Tally> Tallies(int player, string kind) =>
        store.Together(w => w.Query<Tally>("select Subject, count(*) Times, sum(Count) Count, min(At) First, max(At) Last from WorldDeed where PlayerId = @player and Kind = @kind group by Subject", new { player, kind }));

    /// <summary>Every creature the player has dueled, and how that went.</summary>
    public IReadOnlyList<Fared> Duels(int player) => store.Together(w => w.Query<Fared>("""
        select Subject Creature, count(*) Met, sum(iif(json_value(Detail, '$.won') = 'true', 1, 0)) Won, sum(iif(json_value(Detail, '$.won') = 'false', 1, 0)) Lost, min(At) First, max(At) Last
        from WorldDeed where PlayerId = @player and Kind = 'duel' group by Subject order by max(At) desc
        """, new { player }));
}
