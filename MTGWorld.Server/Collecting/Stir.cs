using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>Something that brings the next set nearer: how much each time, and the most it can come to for one set, so that nobody gets there by one thing alone.</summary>
public sealed record StirWay(string What, int Worth, int Most);

/// <summary>The same with how often it was done since the latest set came out, and what that has come to.</summary>
public sealed record StirView(string What, int Worth, int Most, int Times, int Made);

/// <summary>How far it is to the next set, whose name is <see cref="Next"/>: so much of so much, some of it (<see cref="Left"/>) from before the latest came out.</summary>
public sealed record GoalView(int Have, int Of, int Left, string Next, IReadOnlyList<StirView> Ways);

/// <summary>
/// The stir a player makes with the latest set, and what brings the next one out. Everything one does in the world adds to it, most of all what has to do with the
/// latest set itself: its creatures beaten for the first time, its cards collected, a tournament of it won. Once there is <see cref="Enough"/> the next set comes
/// out, and it begins again; what was too much goes over, but not all of it, so that each set has its day.
/// </summary>
public sealed class Stir(Calendar calendar)
{
    public const int Enough = 100, Over = 30;

    /// <summary>The same words are in the client (src/books/stir.ts), and a test sees to it.</summary>
    public static readonly StirWay[] Ways =
    [
        new("own", 8, 40), new("cards", 6, 60), new("draft", 40, 40), new("guardian", 50, 100), new("castle", 12, 36), new("dungeon", 12, 36),
        new("bounty", 5, 30), new("kind", 3, 24), new("page", 2, 20), new("whole", 30, 60), new("tournament", 20, 40), new("cup", 40, 40),
    ];

    /// <summary>Under this it is written how much of a stir was over when the latest set came out.</summary>
    public const string Key = "stir";

    /// <summary>What can make a stir.</summary>
    static readonly HashSet<string> Kinds = ["duel", "card", "draft", "cup", "guardian", "dungeon", "bounty", "prize"];

    sealed record Done(string Kind, string Subject, string Place, string Castle);

    static int Since(Work w, int player) => w.Scalar<int>("select isnull(max(DeedId), 0) from WorldDeed where PlayerId = @player and Kind in ('release', 'turned')", new { player });

    /// <summary>How often each was done since the latest set came out.</summary>
    Dictionary<string, int> Times(Work w, int player, CardSet set)
    {
        var since = Since(w, player);
        var times = new Dictionary<string, int>();
        void Add(string what, int n = 1) => times[what] = times.GetValueOrDefault(what) + n;
        foreach (var x in w.Query<Done>("""
            select Kind, Subject, json_value(Detail, '$.place') Place, json_value(Detail, '$.castle') Castle from WorldDeed
            where PlayerId = @player and DeedId > @since and Kind in ('bounty', 'dungeon', 'draft', 'cup', 'guardian', 'prize')
            """, new { player, since }))
            switch (x.Kind)
            {
                case "dungeon": Add(x.Castle == "true" ? "castle" : "dungeon"); break;
                case "draft" or "cup" when x.Place != "1": break;
                case "draft": Add(calendar.IndexOf(x.Subject) == set.Index ? "draft" : "tournament"); break;
                // A page of the latest set is counted by its cards; and a clean one is no news, as every page out of packs is.
                case "prize" when x.Subject.StartsWith("set/") || x.Subject.EndsWith("/all"): Add("whole"); break;
                case "prize" when x.Subject.Split('/') is ["page" or "won" or "foil", var of, ..] && (of != set.Key || !x.Subject.StartsWith("page/")): Add("page"); break;
                case "prize": break;
                default: Add(x.Kind); break;
            }
        foreach (var name in w.Query<string>("select Subject from WorldDeed where PlayerId = @player and Kind = 'duel' and json_value(Detail, '$.won') = 'true' group by Subject having min(DeedId) > @since", new { player, since }))
            if (Roams.Contains(name))
                Add(calendar.FirstSet(name)?.Index == set.Index ? "own" : "kind");
        Add("cards", Collected.Names(w, player, set).Count * 10 / Math.Max(1, set.Count));
        return times;
    }

    /// <summary>Only what roams the land is a kind.</summary>
    static readonly HashSet<string> Roams = [.. Rivals.All.Select(x => x.Name)];

    static int Left(Work w, int player) => w.State(player, Key) is { } x ? JsonSerializer.Deserialize<int>(x) : 0;

    /// <summary>How it stands, or null once every set is out.</summary>
    public GoalView Goal(Work w, int player)
    {
        var released = w.Released(player);
        if (released + 1 >= calendar.Sets.Count)
            return null;
        var (times, left) = (Times(w, player, calendar.Sets[released]), Left(w, player));
        IReadOnlyList<StirView> ways = [.. Ways.Select(x => times.GetValueOrDefault(x.What) is var n ? new StirView(x.What, x.Worth, x.Most, n, Math.Min(x.Most, n * x.Worth)) : null)];
        return new(left + ways.Sum(x => x.Made), Enough, left, calendar.Sets[released + 1].Name, ways);
    }

    /// <summary>Something was done: if that was enough, the next set comes out, with a pack of it hot off the press. One at a time.</summary>
    public CardSet Tell(Work w, Deed deed)
    {
        if (!Kinds.Contains(deed.Kind) || deed.Kind == "duel" && deed.Get<bool?>("won") != true)
            return null;
        // Cards come by the dozen, and only those of the latest set make a difference.
        if (deed.Kind == "card" && calendar.IndexOf(deed.Get<string>("set")) != w.Released(deed.Player))
            return null;
        if (Goal(w, deed.Player) is not { } goal || goal.Have < Enough || w.Release(deed.Player) is not { } set)
            return null;
        w.Put(deed.Player, Key, JsonSerializer.Serialize(Math.Min(Over, goal.Have - Enough)));
        DraftStore.AddPacks(w, deed.Player, set.Code, 1, "release");
        return calendar.Sets[set.Index];
    }
}
