using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using MTGDuel.Server;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Play;
using MTGEngine.Core;
using MTGWorld.Server;

// The scales: plays decks against the creatures of the overworld by the rules of the road (MTGWorld.Server/Balance.cs), and tells how
// often they win and how long the games are. What a deck is worth in a bot's hands isn't what it is worth in a person's, but the
// decks compare. Not in the solution. From the repository's root:
//
//   dotnet run -c Release --project tools/world/scales -- [names of creatures or their decks] [options]
//
// With no names: the five starter decks against every creature. With names: each of those decks against the starters by the rules of the
// road, and against every other creature's evenly (10 life each), beside what is usual for its strength.
//
//   --threads 8           games at a time
//   --seconds 60          no game is begun after so long (the decks come in a mixed order, so a part of them is a fair sample)
//   --sets Alpha,Arabian  only creatures of these files of MTGWorld.Server/Rivals and the client's src/world/rivals
//   --waylayers 0         instead of the creatures, the guards, ambushers and couriers (MTGWorld.Server/Waylayers.cs) with the decks they have when that many sets past Alpha are out
//   --cousin              instead of the creatures, Fennel's cousin, whom every new game begins with (MTGWorld.Server/First/Cousin.cs)
//   --learned             creatures that learn (MTGWorld.Server/Rivals/Learned.cs) have their second deck and are one stronger; without the others
//   --deck list.txt       another deck for the player, as text ("4 Craw Wurm" a line); may be given again; without the starters
//   --try 8,4,4,2         instead of Balance's numbers: the player's life, a creature's as 4 + its body's / 4 (0: nothing for its body), and the
//                         lands each has in play; a fifth number is life for each step of strength above 1. May be given again, to compare
//   --all games.csv       instead: every creature against a spread of the others, evenly; writes who won, for tools/world/ratings.py to rate them by
//   --write games.csv     writes every game on the road as --all does, the player's deck first
//   --grow climb.json     instead: players who grow. Four with each starter deck duel their way to two hundred won duels, with what the game pays and
//                         sells, and their decks on the way are written down (Climb.cs says how they live); some six minutes. --lines 2 for two with each
//   --climb climb.json    instead: how those decks fare at every stage, near home, against each strength and against the guardian that is next (CLIMB.md);
//                         with the word guardians, how they fare against each of them that they could walk up to; with names of guardians (keys) besides,
//                         only those, against every deck that has nine sets or more out
//   --hold 6              with --climb: how they fare in the keeps, each with one life for all of it (Gauntlet.cs), when they meet so many who have no key; 6,34,16 for
//                         other numbers than the game's, life and what the fountain gives. With names of keeps (spire) only those
//   --castle 5            instead: how the starters, and with --climb the players' decks, fare in a castle, with one life for all of it (Gauntlet.cs), when they meet so many who have no
//                         key; 5,3 how deep it is; with the word plain, against the decks the creatures have on the roads, with solo, the champion alone; --castle 2,0,6 duels:
//                         single duels with sixteen life at that depth, with so many of the creature's cards better than outside
//   --swaps 6             with --castle or --hold: so many cards of a creature's deck are better than outside, instead of what the game has (Dwellers.cs)
//   --gear                instead: what each piece of equipment is worth in duels (or only those named, by key), to the starters, or with --climb to the players' decks
//   --wear skullclamp     with --castle: what the player wears
//   --guardians a.json    instead: the guardians as GET /api/world/guardians?released=0 of a running server gives them, against the players' decks at
//                         twenty life, with all they begin with. By name (keys) only those named; may be given again, for other times
//   --real                the bots the game plays with, and for the player one that looks ahead with 32 rollouts: some hundred times slower
//   --each 4              with --real: the threads each game's bots think on; fewer games at a time then
//   --quick 1.6           how long the bots may think in a turn, in seconds, instead of what the game gives them; 0: as long as their rollouts take
//   --think               instead: how long a creature of strength 3, 4 and 5 thinks in a turn, one game at a time, with --threads for it; only those named, if any are
// (How long someone thinks is measured as they think in the game, not behind everything else that goes on.)
if (!args.Contains("--think"))
    Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.OutputEncoding = System.Text.Encoding.UTF8;
List<string> names = [], files = [], sets = [], lairs = [];
List<Rules> ways = [];
var (threads, seconds, real, think, apiece, learned) = (8, 60.0, false, false, 1, false);
string all = null, quick = null, write = null, grow = null, climb = null;
var lines = 4;
int[] hold = null, castle = null;
var gears = false;
int? swaps = null;
List<Gear> worn = [];
int? waylayers = null;
var cousin = false;
for (var i = 0; i < args.Length; i++)
    switch (args[i])
    {
        case "--threads": threads = int.Parse(args[++i]); break;
        case "--cousin": cousin = true; break;
        case "--seconds": seconds = double.Parse(args[++i]); break;
        case "--sets": sets.AddRange(args[++i].Split(',')); break;
        case "--deck": files.Add(args[++i]); break;
        case "--guardians": lairs.Add(args[++i]); break;
        case "--try": ways.Add(Rules.Read(args[++i])); break;
        case "--all": all = args[++i]; break;
        case "--learned": learned = true; break;
        case "--grow": grow = args[++i]; break;
        case "--climb": climb = args[++i]; break;
        case "--hold": hold = [.. args[++i].Split(',').Select(int.Parse)]; break;
        case "--castle": castle = [.. args[++i].Split(',').Select(int.Parse)]; break;
        case "--swaps": swaps = int.Parse(args[++i]); break;
        case "--gear": gears = true; break;
        case "--wear": worn.AddRange(args[++i].Split(',').Select(x => Gear.Of(x) ?? throw new ArgumentException($"No equipment {x}"))); break;
        case "--lines": lines = int.Parse(args[++i]); break;
        case "--write": write = args[++i]; break;
        case "--real": real = true; break;
        case "--each": apiece = int.Parse(args[++i]); break;
        case "--think": think = true; break;
        case "--waylayers": waylayers = int.Parse(args[++i]); break;
        case "--quick": quick = args[++i]; break;
        default:
            if (args[i].StartsWith("--"))
                throw new ArgumentException($"No option {args[i]}: the head of tools/world/scales/Program.cs has them.");
            names.Add(args[i]);
            break;
    }
if (ways.Count == 0)
    ways.Add(Rules.Balance);

var root = AppContext.BaseDirectory;
while (!File.Exists(Path.Combine(root, "MTGCardParser.sln")))
    root = Path.GetDirectoryName(root) ?? throw new DirectoryNotFoundException("not in the repository");
var settings = new DuelSettings();
settings.ResolveAgainst(Path.Combine(root, "MTGWorld.Server"));
var clock = Stopwatch.StartNew();
var catalog = Read();
catalog.Add(Duels.Format, Duels.Decks);
var likely = BotFactory.LikelyDecks(catalog, Duels.Format, []);

// Strength and life are the client's.
var traits = new Dictionary<string, (string Set, int Strength, int Least, int Most)>();
foreach (var file in Directory.GetFiles(Path.Combine(root, "MTGWorld.Client/src/world/rivals"), "*.ts"))
    foreach (System.Text.RegularExpressions.Match x in Regex.Matches(File.ReadAllText(file), @"name: (?:'((?:[^'\\]|\\.)*)'|""([^""]*)""),.*?strength: (\d).*?life: \[(\d+), (\d+)\]"))
        traits[(x.Groups[1].Success ? x.Groups[1].Value : x.Groups[2].Value).Replace("\\'", "'")] = (Path.GetFileNameWithoutExtension(file), int.Parse(x.Groups[3].Value), int.Parse(x.Groups[4].Value), int.Parse(x.Groups[5].Value));
List<Side> foes = [];
// (Guards are as strong as four and more, ambushers and couriers as the land they are met in.)
if (waylayers is { } released)
{
    // Some guards have a life of their own, for a deck that is better or worse than the others'.
    var lives = Regex.Matches(File.ReadAllText(Path.Combine(root, "MTGWorld.Client/src/world/waylayers.ts")), @"name: '([^']*)', girth: \[[^\]]*\], life: \[(\d+), (\d+)\]").ToDictionary(x => x.Groups[1].Value, x => (Least: int.Parse(x.Groups[2].Value), Most: int.Parse(x.Groups[3].Value)));
    var hard = Regex.Matches(File.ReadAllText(Path.Combine(root, "MTGWorld.Client/src/world/waylayers.ts")), @"name: '([^']*)', girth: [^}]*strength: 5").Select(x => x.Groups[1].Value).ToHashSet();
    foes.AddRange(Waylayers.All.Select(x => new Side(x.Name, new Deck(x.Name, catalog.Cards(x.At(released).Deck)), Waylayers.Guards.Contains(x) ? (hard.Contains(x.Name) ? 5 : 4) : Waylayers.Couriers.Contains(x) ? 2 : 3, Waylayers.Guards.Contains(x) ? lives.GetValueOrDefault(x.Name, (Least: 30, Most: 40)).Least : Waylayers.Couriers.Contains(x) ? 8 : 12, Waylayers.Guards.Contains(x) ? lives.GetValueOrDefault(x.Name, (Least: 30, Most: 40)).Most : Waylayers.Couriers.Contains(x) ? 12 : 24)));
}
else if (cousin)
    foes.Add(new Side(FirstModule.Cousin.Name, new Deck(FirstModule.Cousin.Name, catalog.Cards(FirstModule.Cousin.Deck)), 1, 16, 16));
else foreach (var x in Rivals.All)
{
    if (!traits.TryGetValue(x.Name, out var t))
        Console.WriteLine($"{x.Name} isn't among the client's creatures: left out");
    else if (x.Deck.FirstOrDefault(c => catalog.Definition(c.Name) is null) is { } unknown)
        Console.WriteLine($"{x.Name} is left out: the engine can't run {unknown.Name}");
    else if (sets.Count == 0 || sets.Contains(t.Set, StringComparer.OrdinalIgnoreCase))
        if (!learned)
            foes.Add(new Side(x.Name, new Deck(x.Name, catalog.Cards(x.Deck)), t.Strength, t.Least, t.Most));
        else if (Learned.All.TryGetValue(x.Name, out var later))
            foes.Add(new Side(x.Name, new Deck(x.Name, catalog.Cards(later.Deck.Deck)), Math.Min(5, t.Strength + 1), t.Least, t.Most));
}
List<(string File, Side Side, Ahead Ahead)> guardians = [];
foreach (var file in lairs)
    foreach (var x in System.Text.Json.JsonSerializer.Deserialize<Lair[]>(File.ReadAllText(file), System.Text.Json.JsonSerializerOptions.Web).Where(x => names.Count == 0 || names.Contains(x.Key)))
        guardians.Add((Path.GetFileNameWithoutExtension(file), new Side(x.Key, new Deck(x.Key, catalog.Cards(x.Deck)), 5), x.Ahead));
List<Side> players = [];
foreach (var file in files)
{
    var deck = catalog.Parse(File.ReadAllText(file), $"pasted/{file}");
    if (!deck.Playable)
        throw new ArgumentException($"{file} can't be played: {deck.MainCount} cards; unknown: {string.Join(", ", deck.Missing)}");
    players.Add(new Side(Path.GetFileNameWithoutExtension(file), new Deck("You", catalog.Cards(deck.Main))));
}
if (players.Count == 0)
    players = [.. Starters.Names.Select((x, i) => new Side(x, new Deck("You", catalog.Cards(Starters.Deck(i)))))];
Console.WriteLine($"{foes.Count} creatures, {players.Count} decks to play them with; read in {clock.Elapsed.TotalSeconds:F0}s");

if (grow is not null || climb is not null || castle is not null || gears)
{
    var life = new Climb(settings, catalog, traits, (yours, theirs, with, links, seed) =>
    {
        var (you, them) = Balance.Sides(with, links);
        if (with.Kind != Balance.Guardian)
            (you, them) = Gear.Dress(Climb.Trying.Value ?? worn, you, them, with.Carried is not null);
        HeadStart Start(SideView x) => new(x.Lands, x.Cards, [.. x.InPlay.Select(catalog.Definition)], x.Worn?.Select(catalog.Worn).ToList());
        var house = with.House is { Count: > 0 } ? SeatAhead.House(catalog, with.House) : null;
        var state = Sit(yours, theirs, with.Strength, (you.Life, them.Life), (Start(you), Start(them)), house, seed, real ? apiece : 0, null).State;
        return (state.Winner is { } winner ? state.Player(winner).Name == "You" : null, state.Turn, state.Players.First(x => x.Name == "You").Life);
    }, threads, seconds);
    if (grow is not null)
        life.Grow(grow, lines);
    life.Swaps = swaps;
    if (castle is not null && names.Contains("duels"))
        life.Duels(climb, castle[0], castle[1..]);
    else if (gears)
        life.Pieces(climb, names.Count > 0 ? [.. names.Select(x => Gear.Of(x) ?? throw new ArgumentException($"No equipment {x}"))] : [.. Gear.All]);
    else if (castle is not null)
        life.Castle(climb, castle[0], castle.Length > 1 ? castle[1] : 1, names.Contains("plain"), names.Contains("solo"));
    else if (hold is not null)
        life.Hold(climb, [.. names], hold[0], hold.Length > 1 ? hold[1] : null, hold.Length > 2 ? hold[2] : null, hold.Length > 3 ? hold[3] : 0, hold.Length > 4 ? hold[4] : 2, hold.Length > 5 ? hold[5] : 0);
    else if (climb is not null)
        life.Weigh(climb, names.Contains("guardians"), [.. names.Except(["guardians"])]);
    return;
}
if (think)
{
    Think();
    return;
}
if (all is not null)
{
    // In each round everyone plays two: the one so many places on, and the one as many back.
    var jobs = Enumerable.Range(0, 200).SelectMany(r => Enumerable.Range(0, foes.Count).Select(a => new Job(foes[a], foes[(a + 1 + r * 37 % (foes.Count - 1)) % foes.Count], Rules.Even, r * 100003 + a))).ToList();
    var played = Play(jobs);
    Write(all, played);
    return;
}
if (guardians.Count > 0)
{
    var played = Play([.. Mixed(from r in Enumerable.Range(0, 60) from a in Enumerable.Range(0, players.Count) from b in Enumerable.Range(0, guardians.Count) select (r, a, b))
        .Select(x => new Job(players[x.a], guardians[x.b].Side, Rules.Table, x.r * 100003 + x.a * 311 + x.b, guardians[x.b].Ahead))]);
    Console.WriteLine($"{"",-26} {"the player wins",-16} by {string.Join(", ", players.Select(x => x.Name))}; turns");
    foreach (var (file, x, _) in guardians)
    {
        var own = played.Where(y => y.Job.Theirs == x).ToList();
        Console.WriteLine($"{file + "/" + x.Name,-26} {Share(own),-16} {string.Join(" ", players.Select(p => $"{Percent(own.Where(y => y.Job.Yours == p)),4}"))}   {own.Select(y => y.Turns).DefaultIfEmpty(0).Average():F0}");
    }
    return;
}
if (names.Count == 0)
{
    var jobs = Mixed(from r in Enumerable.Range(0, real ? 1 : 40) from a in Enumerable.Range(0, players.Count) from b in Enumerable.Range(0, foes.Count) select (r, a, b))
        .SelectMany(x => ways.Select(w => new Job(players[x.a], foes[x.b], w, x.r * 100003 + x.a * 311 + x.b))).ToList();
    var played = Play(jobs);
    if (write is not null)
        Write(write, played);
    foreach (var way in ways)
    {
        var x = played.Where(y => y.Job.Rules == way).ToList();
        Console.WriteLine();
        Console.WriteLine($"{way}: {x.Count} games, the player wins {Share(x)}; {Length(x)}");
        Console.WriteLine($"  strength  {string.Join("  ", Enumerable.Range(1, 5).Select(s => $"{s}: {Share(x.Where(y => y.Job.Theirs.Strength == s))}"))}");
        foreach (var player in players)
        {
            var own = x.Where(y => y.Job.Yours == player).ToList();
            Console.WriteLine($"  {player.Name,-20} {Share(own)}   by strength {string.Join(" ", Enumerable.Range(1, 5).Select(s => $"{Percent(own.Where(y => y.Job.Theirs.Strength == s)),3}"))}");
        }
    }
    if (ways.Count == 1 && played.Count > foes.Count * 8)
    {
        Console.WriteLine();
        Console.WriteLine("Furthest from others of their strength (how often the player beats them):");
        var each = played.GroupBy(x => x.Job.Theirs).Where(x => x.Count() >= 8).Select(x => (x.Key, Won: x.Average(y => y.Won), Count: x.Count())).ToList();
        foreach (var strength in each.GroupBy(x => x.Key.Strength).OrderBy(x => x.Key))
        {
            var usual = strength.Average(x => x.Won);
            var far = strength.Where(x => Math.Abs(x.Won - usual) > 2.2 * Math.Sqrt(usual * (1 - usual) / x.Count)).OrderByDescending(x => x.Won).ToList();
            Console.WriteLine($"  {strength.Key} (usually {100 * usual:F0}%): {(far.Count == 0 ? "none" : string.Join(", ", far.Select(x => $"{x.Key.Name} {100 * x.Won:F0}%")))}");
        }
    }
}
else
{
    var weighed = names.Select(name => foes.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(Rivals.Of(x.Name).DeckName, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"No creature or deck is called {name}.")).Distinct().ToList();
    // The rest are played on the road too, a few games each, to tell what is usual.
    var road = Mixed(from r in Enumerable.Range(0, 24) from a in Enumerable.Range(0, players.Count) from b in Enumerable.Range(0, weighed.Count) select (r, a, b)).Select(x => new Job(players[x.a], weighed[x.b], ways[0], x.r * 100003 + x.a * 311 + x.b));
    var usual = Mixed(from r in Enumerable.Range(0, 3) from a in Enumerable.Range(0, players.Count) from b in Enumerable.Range(0, foes.Count) select (r, a, b)).Select(x => new Job(players[x.a], foes[x.b], ways[0], 7 + x.r * 100003 + x.a * 311 + x.b)).Take(Math.Max(300, weighed.Count * 60));
    var even = Mixed(from r in Enumerable.Range(0, 3) from a in Enumerable.Range(0, weighed.Count) from b in Enumerable.Range(0, foes.Count) where foes[b] != weighed[a] select (r, a, b)).Select(x => new Job(weighed[x.a], foes[x.b], Rules.Even, x.r * 100003 + x.a * 311 + x.b));
    List<Job>[] piles = [road.ToList(), usual.ToList(), even.ToList()];
    var played = Play([.. Enumerable.Range(0, piles.Max(x => x.Count)).SelectMany(i => piles.Where(p => i < p.Count).Select(p => p[i]))]);
    var onRoad = played.Where(x => x.Job.Rules == ways[0]).ToList();
    Console.WriteLine();
    Console.WriteLine($"{"",-28} {"players beat it",-18} {"beats others, 10 life each",-30} turns");
    foreach (var x in weighed)
    {
        var (own, others) = (onRoad.Where(y => y.Job.Theirs == x).ToList(), played.Where(y => y.Job.Rules == Rules.Even && y.Job.Yours == x).ToList());
        Console.WriteLine($"{x.Name,-26} {x.Strength} {Share(own),-18} {Share(others),-18} {string.Join(" ", Enumerable.Range(1, 5).Select(s => Percent(others.Where(y => y.Job.Theirs.Strength == s)))),-11} {own.Select(y => y.Turns).DefaultIfEmpty(0).Average():F0}");
    }
    Console.WriteLine($"(usual for strength 1 to 5: players beat it {string.Join(", ", Enumerable.Range(1, 5).Select(s => Share(onRoad.Where(y => y.Job.Theirs.Strength == s && !weighed.Contains(y.Job.Theirs)))))}. The five numbers are how often it beats those of strength 1 to 5.)");
}

static void Write(string path, IEnumerable<Result> played) =>
    File.WriteAllLines(path, played.Select(x => $"{x.Job.Yours.Name}\t{x.Job.Yours.Strength}\t{x.Job.Theirs.Name}\t{x.Job.Theirs.Strength}\t{x.Won}\t{x.Turns}"));

// The cards of these decks alone: reading all there are takes most of a minute.
DeckCatalog Read()
{
    // Those who grow may come by any card there is in the game.
    var pages = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Calendar", "sets.json"));
    var every = grow is null && climb is null && castle is null && !gears ? [] : System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement[]>(pages).SelectMany(x => new[] { "common", "uncommon", "rare" }.SelectMany(r => x.GetProperty(r).EnumerateArray())).Select(x => new DeckEntry(x.GetString(), 1))
        .Concat(Guardians.All.Concat(Guardians.Lodgers).SelectMany(x => new[] { x.Early, x.Middle, x.Late }).SelectMany(x => new Rival("", "", x.Deck).Deck.Concat((x.Ahead.Play ?? []).Append(x.Ahead.House ?? "Forest").Select(c => new DeckEntry(c, 1)))));
    var wanted = Duels.Decks.SelectMany(x => x.Main).Concat(Learned.All.Values.SelectMany(x => x.Deck.Deck)).Concat(waylayers is { } late ? Waylayers.All.SelectMany(x => x.At(late).Deck) : []).Concat(every).Select(x => x.Name).Concat(Gear.All.SelectMany(x => x.Does.Play ?? [])).Concat(lairs.SelectMany(x => System.Text.Json.JsonSerializer.Deserialize<Lair[]>(File.ReadAllText(x), System.Text.Json.JsonSerializerOptions.Web)).SelectMany(x => x.Deck.Select(c => c.Name).Concat(x.Ahead.Play ?? []).Append(x.Ahead.House ?? "Forest"))).Concat(files.SelectMany(File.ReadAllLines).Select(x => Regex.Replace(x, @"^\s*\d+x?\s+|\s*(\(.*|#.*)$", ""))).Select(DeckCatalog.Normalize).ToHashSet();
    var folder = Directory.CreateTempSubdirectory("scales").FullName;
    try
    {
        var path = Path.Combine(folder, "rules.jsonl");
        File.WriteAllLines(path, new[] { settings.RulesPath, Path.Combine(settings.DecksFolder, "vanilla.jsonl") }.Where(File.Exists).SelectMany(File.ReadLines).Where(line =>
            Regex.Match(line, @"^\{""Name"":(""(?:[^""\\]|\\.)*"")") is { Success: true } x && DeckCatalog.Normalize(System.Text.Json.JsonSerializer.Deserialize<string>(x.Groups[1].Value)) is var name && (wanted.Contains(name) || wanted.Contains(name.Split('/')[0]))));
        File.Copy(Path.Combine(settings.DecksFolder, "gear.jsonl"), Path.Combine(folder, "gear.jsonl"));
        return new DeckCatalog(path, folder);
    }
    finally
    {
        Directory.Delete(folder, true);
    }
}

List<Result> Play(IReadOnlyList<Job> jobs)
{
    var played = new ConcurrentBag<Result>();
    var failed = new ConcurrentBag<string>();
    var (began, undecided) = (clock.Elapsed.TotalSeconds, 0);
    Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = threads }, job =>
    {
        if (clock.Elapsed.TotalSeconds - began > seconds)
            return;
        try
        {
            if (Table(job, real ? apiece : 0, null) is { State: { Winner: { } winner } state })
                played.Add(new Result(job, state.Player(winner).Name == "You" ? 1 : 0, state.Turn));
            else
                Interlocked.Increment(ref undecided);
        }
        catch (Exception ex)
        {
            failed.Add($"{job.Yours.Name} against {job.Theirs.Name}, seed {job.Seed}: {ex.Message.Split('\n')[0].Trim()}");
        }
    });
    Console.WriteLine($"{played.Count} of {jobs.Count} games in {clock.Elapsed.TotalSeconds - began:F0}s; {undecided} undecided{(failed.IsEmpty ? "" : $"; {failed.Count} broken: {string.Join("; ", failed.Take(4))}")}");
    return [.. played];
}

// One game, "You" against the creature. Bots of the game's kind with so many threads each, or the simple ones for 0. The one across from
// a creature that is watched is simple.
Game Table(Job job, int think, Func<IDecisionMaker, IDecisionMaker> watch)
{
    var body = job.Theirs.Least + new Random(job.Seed).Next(job.Theirs.Most - job.Theirs.Least + 1);
    var lives = (You: job.Rules.You, Foe: job.Rules.Foe(job.Theirs.Strength, body));
    var land = new HeadStart(job.Rules.Lands);
    var a = job.Ahead;
    var theirStart = a is null ? land : new HeadStart(a.Lands, a.Cards, a.Play is null ? null : [.. a.Play.Select(catalog.Definition)]);
    if (a is not null)
        lives.Foe += a.Life;
    return Sit(job.Yours.Deck, job.Theirs.Deck, job.Theirs.Strength, lives, (land, theirStart), a?.House is null ? null : SeatAhead.House(catalog, [a.House]), job.Seed, think, watch);
}

Game Sit(Deck yours, Deck theirs, int strength, (int You, int Foe) lives, (HeadStart You, HeadStart Foe) ahead, IReadOnlyList<HouseRule> house, int seed, int think, Func<IDecisionMaker, IDecisionMaker> watch)
{
    BotSpec Threaded(BotSpec bot) => bot.Kind == "search" ? new BotSpec(bot.Kind, new(bot.Settings) { ["threads"] = think.ToString(), ["seconds"] = quick ?? bot.Settings.GetValueOrDefault("seconds", "0") }) : bot;
    IDecisionMaker you = BotFactory.Create(think > 0 && watch is null ? Threaded(new BotSpec("search", new() { ["rollouts"] = "32" })) : new BotSpec("heuristic"), seed, likely);
    IDecisionMaker foe = BotFactory.Create(think > 0 ? Threaded(Duels.Player(strength)) : new BotSpec("heuristic"), seed + 7919, likely);
    if (watch is not null)
        foe = watch(foe);
    (yours, theirs) = (yours with { PlayerName = "You" }, theirs with { PlayerName = "Foe" });
    var first = seed % 2 == 0;
    var game = Game.Start(first ? [yours, theirs] : [theirs, yours], first ? [you, foe] : [foe, you], seed, mulligans: true, lives: first ? [lives.You, lives.Foe] : [lives.Foe, lives.You], ahead: first ? [ahead.You, ahead.Foe] : [ahead.Foe, ahead.You], house: house);
    game.Run(80);
    return game;
}

void Think()
{
    foreach (var strength in new[] { 3, 4, 5 })
    {
        List<Result> played = [];
        var (watch, own, began, games) = (new Watch(), foes.Where(x => x.Strength == strength && (names.Count == 0 || names.Contains(x.Name))).ToList(), clock.Elapsed.TotalSeconds, 0);
        foreach (var job in Mixed(from r in Enumerable.Range(0, 5) from a in Enumerable.Range(0, players.Count) from b in Enumerable.Range(0, own.Count) select (r, a, b)).Select(x => new Job(players[x.a], own[x.b], ways[0], x.r * 100003 + x.a * 311 + x.b)))
        {
            if (clock.Elapsed.TotalSeconds - began > seconds / 3)
                break;
            watch.NewGame();
            watch.Of = $"{job.Theirs.Name} against {job.Yours.Name}";
            if (Table(job, threads, watch.Over).State is { Winner: { } winner } state)
                played.Add(new Result(job, state.Player(winner).Name == "You" ? 0 : 1, state.Turn));
            games++;
        }
        watch.NewGame();
        Console.WriteLine($"strength {strength}, {games} games on {threads} threads: in its own turn {Times(watch.Own)}; in the player's {Times(watch.Other)}; the longest single decision {watch.Longest}; the creature beats a simple player in {Share(played)}");
        Console.WriteLine($"  longest turns: {string.Join("; ", watch.Turns.OrderByDescending(x => x.Spent).Take(5).Select(x => $"{x.Spent:F1}s ({x.Work:F1}s of a processor's) in {x.Decisions} decisions ({x.Of})"))}");
    }

    static string Times(List<double> x)
    {
        if (x.Count == 0)
            return "nothing";
        x.Sort();
        return $"{x.Average():F1}s (half under {x[x.Count / 2]:F1}, nine in ten under {x[x.Count * 9 / 10]:F1}, longest {x[^1]:F1}; over 2s in {x.Count(y => y > 2)}, over 3s in {x.Count(y => y > 3)} of {x.Count})";
    }
}

// The same mixture each time.
static IEnumerable<(int r, int a, int b)> Mixed(IEnumerable<(int r, int a, int b)> all) => all.OrderBy(x => x.r).ThenBy(x => (x.a * 7919 + x.b * 104729 + x.r * 31) % 1009);

static string Percent(IEnumerable<Result> x) => x.Any() ? $"{100 * x.Average(y => y.Won):F0}" : "-";

// How often won, with the 95% range (Wilson's).
static string Share(IEnumerable<Result> results)
{
    var x = results.ToList();
    if (x.Count == 0)
        return "none played";
    var (n, p, z) = (x.Count, x.Average(y => y.Won), 1.96);
    var (middle, half) = ((p + z * z / (2 * n)) / (1 + z * z / n), z * Math.Sqrt(p * (1 - p) / n + z * z / (4.0 * n * n)) / (1 + z * z / n));
    return $"{100 * p:F0}% ({100 * (middle - half):F0}-{100 * (middle + half):F0})";
}

static string Length(List<Result> x)
{
    if (x.Count == 0)
        return "";
    var turns = x.Select(y => y.Turns).Order().ToList();
    return $"turns, both players' together: mean {turns.Average():F1}, half within {turns[turns.Count / 2]}, one in ten {turns[turns.Count * 9 / 10]} or more";
}

/// <summary>A deck, and of a creature its strength and the life of its body, from and to.</summary>
sealed record Side(string Name, Deck Deck, int Strength = 0, int Least = 20, int Most = 20);

sealed record Job(Side Yours, Side Theirs, Rules Rules, int Seed, Ahead Ahead = null);

sealed record Lair(string Key, string Name, DeckEntry[] Deck, Ahead Ahead);

sealed record Result(Job Job, double Won, int Turns);

/// <summary>What each side begins with.</summary>
sealed record Rules(string Name, int You, int Lands, Func<int, int, int> Foe)
{
    public static readonly Rules Balance = Of("the road's rules", 0), Even = new("even", 10, MTGWorld.Server.Balance.RoadLands, (_, _) => 10), Table = new("a whole game", MTGWorld.Server.Balance.TableLife, 0, (_, _) => MTGWorld.Server.Balance.TableLife);

    static Rules Of(string name, int links)
    {
        (SideView Yours, SideView Theirs) Sides(int body) => MTGWorld.Server.Balance.Sides(new Challenge(null, null, 1, body), links);
        return new Rules(name, Sides(20).Yours.Life, Sides(20).Yours.Lands, (_, body) => Sides(body).Theirs.Life);
    }

    public static Rules Read(string text)
    {
        var x = text.Split(',').Select(double.Parse).ToArray();
        var step = x.Length > 4 ? x[4] : 0;
        return new Rules(text, (int)x[0], (int)x[3], (strength, body) => (int)Math.Round(x[1] + (x[2] == 0 ? 0 : body / x[2]) + step * (strength - 1), MidpointRounding.AwayFromZero));
    }

    public override string ToString() => Name;
}

/// <summary>Measures how long a player thinks in each turn, its own and the other's.</summary>
sealed class Watch
{
    public readonly List<double> Own = [], Other = [];
    public readonly List<(double Spent, double Work, int Decisions, string Of)> Turns = [];
    public string Of;
    double _longest;
    string _which;

    /// <summary>The decision it thought longest about, and where.</summary>
    public string Longest => $"{_longest:F1}s ({_which})";
    int _turn = -1;
    bool _own;
    double _spent, _work;
    int _decisions;

    public IDecisionMaker Over(IDecisionMaker player) => new Watched(this, player);

    /// <summary>The turn being measured is over.</summary>
    public void NewGame()
    {
        if (_turn > 0)
        {
            (_own ? Own : Other).Add(_spent);
            Turns.Add((_spent, _work, _decisions, $"{Of}, turn {_turn}{(_own ? "" : ", the player's")}"));
        }
        (_turn, _spent, _work, _decisions) = (-1, 0, 0, 0);
    }

    T Time<T>(GameState state, PlayerId player, Decision decision, Func<T> decide)
    {
        if (state.Turn != _turn)
        {
            NewGame();
            (_turn, _own) = (state.Turn, state.ActivePlayer == player);
        }
        var worked = Environment.CpuUsage.TotalTime;
        var clock = Stopwatch.StartNew();
        var answer = decide();
        var took = clock.Elapsed.TotalSeconds;
        _work += (Environment.CpuUsage.TotalTime - worked).TotalSeconds;
        _spent += took;
        if (took > 0.02)
            _decisions++;
        if (took > _longest)
            (_longest, _which) = (took, $"{Of}, turn {state.Turn}, {state.Step}, {decision.GetType().Name}, {state.Battlefield.Count()} permanents in play");
        return answer;
    }

    sealed class Watched(Watch watch, IDecisionMaker player) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => watch.Time(state, decision.Player, decision, () => player.Decide(state, decision));
        public DecisionResponse Decide(Game game, Decision decision) => watch.Time(game.State, decision.Player, decision, () => player is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : player.Decide(game.State, decision));
    }
}
