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

    /// <summary>One of those who live in such places, who have better decks than those outside.</summary>
    Met Dweller(Random chance, DungeonDoor at, int strength, int released, bool turnkey) => Roamer(chance, at.Land, strength, released) is { } x ? x with { Deck = Swaps is { } n ? _dwellers.At(x.Name, released, n) : _dwellers.At(at, x.Name, released, turnkey) } : null;
    public int? Swaps { get; set; }

    /// <summary>What the player in this game wears instead of what was said for all.</summary>
    public static readonly AsyncLocal<IReadOnlyList<Gear>> Trying = new();

    static List<Stage> Players(string path) => path is null
        ? [.. Enumerable.Range(0, 5).Select(x => new Stage(x, 0, 0, 0, [], 1, 0, 0, [.. Starters.Deck(x)]))]
        : [.. JsonSerializer.Deserialize<Stage[]>(File.ReadAllText(path), JsonSerializerOptions.Web)];

    /// <summary>
    /// A castle as a whole, with one life for it (DungeonModule): so many of those who have no key, two who have, the fountain, and the champion. Nobody here walks past anybody.
    /// </summary>
    public void Castle(string path, int meets, int depth, bool plain, bool solo)
    {
        var players = Players(path);
        var (done, on, began) = (new ConcurrentBag<(Stage By, int Won, bool Arrived, bool Through)>(), new ConcurrentBag<(bool Turnkey, bool Won)>(), _clock.Elapsed.TotalSeconds);
        var jobs = Enumerable.Range(0, 4000).SelectMany(r => players.Select((x, i) => (By: x, Seed: r * 7919 + i * 13)));
        Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = _threads }, (job, state) =>
        {
            if (_clock.Elapsed.TotalSeconds - began > _seconds)
            {
                state.Stop();
                return;
            }
            var (chance, by) = (new Random(job.Seed), job.By);
            // Its lord is of any color, as castles change hands.
            var (land, released) = (chance.Next(5), by.Released);
            var door = new DungeonDoor("castle/1/1", Dungeons.Kinds[land], depth, land);
            var (most, left, won) = (Dungeons.Life(door), Dungeons.Life(door), 0);
            for (var n = 0; n < meets + 2 && !solo; n++)
            {
                var turnkey = n >= meets;
                var strength = Math.Min(5, turnkey ? depth + 2 : depth + n % 2);
                if ((plain ? Roamer(chance, land, strength, released) : Dweller(chance, door, strength, released, turnkey)) is not { } foe)
                    continue;
                var with = new Challenge(foe.Name, foe.Name, foe.Strength, foe.Life);
                if (turnkey)
                    with = Dungeons.Keyed(door, with with { Life = foe.Life + 6 });
                var (win, _, after) = _table(Cards(by.Deck, "You"), Cards(foe.Deck.Deck, foe.Name), with with { Carried = left }, by.Links, chance.Next());
                on.Add((turnkey, win == true));
                if (win != true)
                {
                    done.Add((by, won, false, false));
                    return;
                }
                won++;
                left = Math.Min(Math.Max(most, left), after + (turnkey ? Dungeons.Relief : 0));
            }
            left = Math.Min(most, left + Dungeons.Draught);
            var boss = Dungeons.Boss(door, released);
            done.Add((by, won, true, _table(Cards(by.Deck, "You"), Cards(boss.Own.Deck, boss.Foe), boss with { Carried = left }, by.Links, chance.Next()).Won == true));
        });
        Console.WriteLine($"{done.Count} runs through a castle {depth} deep in {_clock.Elapsed.TotalSeconds - began:F0}s; those in there are beaten {100.0 * on.Count(x => !x.Turnkey && x.Won) / Math.Max(1, on.Count(x => !x.Turnkey)):F0}% of the time, turnkeys {100.0 * on.Count(x => x.Turnkey && x.Won) / Math.Max(1, on.Count(x => x.Turnkey)):F0}%");
        foreach (var x in done.GroupBy(x => path is null ? Starters.Names[x.By.Color] : $"{x.By.Wins,3} won").OrderBy(x => x.Key).Append(done.GroupBy(_ => "all").First()))
            Console.WriteLine($"{x.Key,-20} {x.Count(),5} runs; duels won {x.Average(y => y.Won),4:F1}; to the champion {100.0 * x.Count(y => y.Arrived) / x.Count(),3:F0}%; beats them then {100.0 * x.Count(y => y.Through) / Math.Max(1, x.Count(y => y.Arrived)),3:F0}%; all the way {100.0 * x.Count(y => y.Through) / x.Count(),5:F1}%");
    }

    /// <summary>Single duels with those who live in a castle so deep, by how many of their cards are better than outside; and with its champion.</summary>
    public void Duels(string path, int depth, IReadOnlyList<int> swaps)
    {
        var players = Players(path);
        var (done, began) = (new ConcurrentBag<(int Swaps, bool Won, int Left)>(), _clock.Elapsed.TotalSeconds);
        var jobs = Enumerable.Range(0, 100000).SelectMany(r => swaps.Append(-1).Select(x => (Swaps: x, Seed: r)));
        Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = _threads }, (job, state) =>
        {
            if (_clock.Elapsed.TotalSeconds - began > _seconds)
            {
                state.Stop();
                return;
            }
            var (chance, by) = (new Random(job.Seed * 7919 + 3), players[job.Seed % players.Count]);
            var door = new DungeonDoor("castle/1/1", "crypt", depth, chance.Next(5));
            if (Roamer(chance, door.Land, depth + job.Seed / players.Count % 2, by.Released) is not { } foe)
                return;
            var with = job.Swaps < 0 ? Dungeons.Boss(door, by.Released) : new Challenge(foe.Name, foe.Name, foe.Strength, foe.Life);
            var deck = job.Swaps < 0 ? with.Own.Deck : job.Swaps == 0 ? foe.Deck.Deck : _dwellers.At(foe.Name, by.Released, job.Swaps).Deck;
            var (won, _, left) = _table(Cards(by.Deck, "You"), Cards(deck, foe.Name), with with { Carried = 16 }, by.Links, chance.Next());
            if (won is not null)
                done.Add((job.Swaps, won == true, Math.Max(0, left)));
        });
        foreach (var x in done.GroupBy(x => x.Swaps).OrderBy(x => x.Key < 0 ? 99 : x.Key))
            Console.WriteLine($"depth {depth}, {(x.Key < 0 ? "the champion" : $"{x.Key} better")}: won {100.0 * x.Count(y => y.Won) / x.Count(),3:F0}% ±{200 * Math.Sqrt(0.25 / x.Count()):F0} of {x.Count()}; of 16 life {x.Where(y => y.Won).Select(y => y.Left).DefaultIfEmpty(0).Average():F1} left then");
    }

    /// <summary>What each piece of equipment that has a say in duels adds to how often one wins on the road, against creatures of strength 2 to 5: the very same duels are played with it and without.</summary>
    public void Pieces(string path, IReadOnlyList<Gear> all)
    {
        var players = Players(path);
        Gear none = new("none", "nothing", 0, 0, "", new Does());
        var pieces = all.Where(x => x.Does.Rules || x.Does.Play is not null || x.Does.Life + x.Does.FoeLife + x.Does.Card + x.Does.Land > 0).Prepend(none).ToList();
        var (done, began) = (new ConcurrentBag<(Gear Piece, int Seed, bool Won, int Turns)>(), _clock.Elapsed.TotalSeconds);
        var jobs = Enumerable.Range(0, 100000).SelectMany(r => pieces.Select(p => (Piece: p, Seed: r)));
        Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = _threads }, (job, state) =>
        {
            if (_clock.Elapsed.TotalSeconds - began > _seconds)
            {
                state.Stop();
                return;
            }
            var chance = new Random(job.Seed * 7919 + 5);
            var by = players[job.Seed % players.Count];
            if (Roamer(chance, null, 2 + job.Seed / players.Count % 4, by.Released) is not { } foe)
                return;
            Trying.Value = job.Piece == none ? [] : [job.Piece];
            var (won, turns, _) = Road(by.Deck, foe, by.Links, chance.Next());
            if (won is not null)
                done.Add((job.Piece, job.Seed, won == true, turns));
        });
        var plain = done.Where(x => x.Piece == none).ToDictionary(x => x.Seed, x => x.Won ? 1 : 0);
        Console.WriteLine($"{done.Count} duels in {_clock.Elapsed.TotalSeconds - began:F0}s; with nothing on {100 * plain.Values.Average():F1}% are won");
        foreach (var x in done.Where(x => x.Piece != none && plain.ContainsKey(x.Seed)).GroupBy(x => x.Piece).Select(x => (x.Key, More: x.Select(y => (y.Won ? 1.0 : 0) - plain[y.Seed]).ToList())).OrderByDescending(x => x.More.Average()))
            Console.WriteLine($"  {x.Key.Tier} {x.Key.Name,-28} {100 * x.More.Average(),6:F1} ±{200 * Math.Sqrt(x.More.Average(y => y * y) / x.More.Count),4:F1}   {x.Key.Price,5}  ({x.More.Count})");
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
            if (Dweller(chance, new DungeonDoor(keep.Key, keep.Kind, depth, keep.Land), Math.Min(5, turnkey ? depth + keyed : depth + n % 2), released, turnkey) is not { } foe)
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
