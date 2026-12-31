using System.Collections.Concurrent;
using System.Text.Json;
using MTGDuel.Server.Decks;
using MTGWorld.Server;

/// <summary>
/// The keeps as a whole: the decks of players who grew (Climb.cs) go through one after another, with one life for all the duels in there, as the game has it (DungeonModule). They meet a part
/// of those who stand and go about, every turnkey, drink from the fountain, and come to the lord; and the lodger is tried by itself, with all of one's life. What they don't do is use a flask, wear anything, or walk round anybody they could.
/// </summary>
sealed partial class Climb
{
    /// <summary>Whom they won against on the way, by strength.</summary>
    readonly ConcurrentBag<(int Strength, bool Turnkey, bool Won)> fell = [];

    public sealed record Run(string Keep, Stage By, int Beaten, int Arrived, bool Through, bool? Lodger);

    /// <param name="easier">By how much less deep the keeps are than the client has them, how much stronger than that a turnkey is, and of an ordinary dungeon how deep it is, to be compared with.</param>
    /// <param name="meets">How many are met who have no key; less than none to try the lodgers alone.</param>
    /// <param name="life">With how much one goes in, instead of what the game gives; and what the fountain gives back.</param>
    public void Hold(string path, IReadOnlyCollection<string> only, int meets, int? life, int? draught, int easier, int keyed, int dungeon)
    {
        var stages = JsonSerializer.Deserialize<Stage[]>(File.ReadAllText(path), JsonSerializerOptions.Web).Where(x => x.Wins >= 25).ToList();
        // Whose door one could be at: in a land that is open, with the lord not beaten; or with all of them open the hardest of it.
        var jobs = (from x in stages
                    from k in Keeps.All
                    where (only.Count == 0 || only.Contains(k.Kind)) && Open(x.Color, x.Beaten).Contains(k.Land)
                    select (By: x, Keep: k)).ToList();
        var (done, failed, began) = (new ConcurrentBag<Run>(), new ConcurrentBag<string>(), _clock.Elapsed.TotalSeconds);
        var all = Enumerable.Range(0, 200).SelectMany(r => jobs.Select((j, i) => (j.By, j.Keep, Seed: r * 7919 + i * 13, Order: (i * 104729L + r) % 1000003)).OrderBy(j => j.Order));
        Parallel.ForEach(Partitioner.Create(all, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = _threads }, (job, state) =>
        {
            if (_clock.Elapsed.TotalSeconds - began > _seconds)
            {
                state.Stop();
                return;
            }
            try
            {
                done.Add(Through(job.By, job.Keep, job.Seed, meets, life ?? Dungeons.KeepLife, draught ?? Dungeons.KeepDraught, easier, keyed, dungeon));
            }
            catch (Exception ex)
            {
                failed.Add(ex.Message.Split('\n')[0]);
            }
        });
        Console.WriteLine($"{done.Count} runs in {_clock.Elapsed.TotalSeconds - began:F0}s{(failed.IsEmpty ? "" : $"; {failed.Count} broken: {string.Join("; ", failed.Distinct().Take(4))}")}");
        Console.WriteLine($"{"",-10} {"stage",-7} {"runs",5} {"to lord %",10} {"with life",10} {"lord then %",12} {"through %",10} {"lodger %",9}");
        void Line(string name, string stage, List<Run> x)
        {
            if (x.Count == 0)
                return;
            var (there, tried) = (x.Where(y => y.Arrived > 0).ToList(), x.Where(y => y.Lodger is not null).ToList());
            Console.WriteLine($"{name,-10} {stage,-7} {x.Count,5} {100.0 * there.Count / x.Count,10:F0} {there.Select(y => y.Arrived).DefaultIfEmpty(0).Average(),10:F1} {100.0 * there.Count(y => y.Through) / Math.Max(1, there.Count),12:F0} {100.0 * x.Count(y => y.Through) / x.Count,10:F0} {100.0 * tried.Count(y => y.Lodger == true) / Math.Max(1, tried.Count),9:F0}");
        }
        foreach (var k in Keeps.All)
            foreach (var (s, name) in new[] { "early", "middle", "late" }.Index())
                Line(k.Kind, name, [.. done.Where(x => x.Keep == k.Kind && Guardians.Stage(x.By.Released) == s)]);
        foreach (var x in done.GroupBy(x => x.By.Wins).OrderBy(x => x.Key))
            Line("all", $"{x.Key} won", [.. x]);
        Console.WriteLine("on the way: " + string.Join(", ", fell.GroupBy(x => (x.Turnkey, x.Strength)).OrderBy(x => x.Key).Select(x => $"{(x.Key.Turnkey ? "turnkeys " : "")}{x.Key.Strength}: {100.0 * x.Count(y => y.Won) / x.Count():F0}% of {x.Count()}")));
    }

    Run Through(Stage by, Keep keep, int seed, int meets, int most, int draught, int easier, int keyed, int dungeon)
    {
        var chance = new Random(seed);
        // How deep it is goes by how far it is from home (depthOf in the client): their own land's is the nearest.
        var apart = keep.Land == 8 ? 2 : Math.Min(Math.Abs(keep.Land - by.Color), 5 - Math.Abs(keep.Land - by.Color)) switch { 0 => 0, 1 => 2, _ => 3 };
        var (released, left, depth) = (by.Released, most, Math.Max(2, Math.Min(5, 2 + apart - easier)));
        if (dungeon > 0)
            (depth, most, draught, left) = (dungeon, 20 + 2 * dungeon, Dungeons.Draught, 20 + 2 * dungeon);
        var (tried, _, _) = Guard(by.Deck, Guardians.Of(keep.Lodger), released, by.Links, seed + 5, most);
        if (meets < 0)
            return new(keep.Kind, by, 0, 0, false, tried);
        // Two without a key for each who has one, and none after the last.
        for (var n = 0; n < meets + Dungeons.Turnkeys; n++)
        {
            var turnkey = n % ((meets + Dungeons.Turnkeys) / Dungeons.Turnkeys) == (meets + Dungeons.Turnkeys) / Dungeons.Turnkeys - 1;
            if (Roamer(chance, keep.Land, Math.Min(5, turnkey ? depth + keyed : depth + n % 2), released) is not { } foe)
                continue;
            var with = new Challenge(foe.Name, foe.Name, foe.Strength, foe.Life);
            if (turnkey)
                with = Dungeons.Keyed(new DungeonDoor(keep.Key, keep.Kind, depth, keep.Land), with with { Life = foe.Life + 6 });
            var (won, _, after) = _table(Cards(by.Deck, "You"), Cards(foe.Deck.Deck, foe.Name), with with { Carried = left }, by.Links, chance.Next());
            if (won != true)
                {
                fell.Add((with.Strength, turnkey, false));
                return new(keep.Kind, by, n, 0, false, tried);
            }
            fell.Add((with.Strength, turnkey, true));
            left = Math.Min(Math.Max(most, 0), after + (turnkey ? Dungeons.Relief : 0));
        }
        left = Math.Min(most, left + draught);
        return new(keep.Kind, by, meets + Dungeons.Turnkeys, left, dungeon > 0 ? Boss() : Guard(by.Deck, Guardians.Of(keep.Lord), released, by.Links, chance.Next(), left).Won == true, tried);

        bool Boss()
        {
            var with = Dungeons.Boss(new DungeonDoor("dungeon/1", Dungeons.Kinds[Math.Min(5, keep.Land)], dungeon, keep.Land), released);
            return _table(Cards(by.Deck, "You"), Cards(with.Own.Deck, with.Foe), with with { Carried = left }, by.Links, chance.Next()).Won == true;
        }
    }
}
