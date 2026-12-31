using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;
using MTGDuel.Server;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGEngine.Core;
using MTGWorld.Server;
using Printings = MTGWorld.Server.Printings;

/// <summary>A player's deck when they had won so many duels, and how far they were: whom of the guardians they had beaten, by key, how many duels it had taken, how strong the creatures were they sought out, and their coins.</summary>
sealed record Stage(int Color, int Line, int Wins, int Duels, string[] Beaten, double Reach, int Coins, int Cards, DeckEntry[] Deck)
{
    public int Released => Math.Min(Beaten.Length, Guardians.Exodus);
    public int Links => Climb.LinksAt(Wins);
}

/// <summary>
/// The climb as a whole: players who begin with a starter deck and its fourteen odd cards, duel, win and lose antes, are paid (Pay.cs), pick
/// one of three cards after a first win, buy and sell now and then at a shop, open a pack of the latest set when they have coins for two (and the one a guardian leaves), build the best deck they can from what they own (Build), and try a guardian every so often, with whom another set comes out. Their duels are really played, by the
/// bots of the scales. What they don't do is open chests, hunt bounties, draft, or lie awake over a deck: a person has more cards by the
/// same number of duels, and better ideas about them.
/// </summary>
sealed partial class Climb
{
    public static readonly int[] Stages = [0, 10, 25, 50, 100, 200];

    /// <summary>After so many duels won on the road since the last try they go to a guardian again, and after so many duels to a shop.</summary>
    const int Tries = 6, Errands = 6;

    /// <summary>A town stood up for, at such a pace: a life each on the road.</summary>
    public static int LinksAt(int wins) => Math.Min(Balance.MostLinks, wins / 25);

    public delegate (bool? Won, int Turns, int Life) Table(Deck yours, Deck theirs, Challenge with, int links, int seed);

    readonly DeckCatalog _decks;
    readonly CardPool _pool;
    readonly Market _market;
    readonly Calendar _calendar;
    readonly Printings _printings;
    readonly Ratings _ratings;
    readonly Guardians _guardians;
    readonly Dwellers _dwellers;
    readonly PayModule _pay;
    readonly Dictionary<string, (string Set, int Strength, int Least, int Most)> _traits;
    readonly CardCatalog _catalog;
    readonly Table _table;
    readonly int _threads;
    readonly double _seconds;
    readonly Stopwatch _clock = Stopwatch.StartNew();

    public Climb(DuelSettings settings, DeckCatalog decks, Dictionary<string, (string Set, int Strength, int Least, int Most)> traits, Table table, int threads, double seconds)
    {
        var catalog = _catalog = new CardCatalog(settings.AssetsRoot);
        (_decks, _traits, _table, _threads, _seconds) = (decks, traits, table, threads, seconds);
        _pool = new CardPool(decks, catalog);
        _calendar = new Calendar(_pool);
        _printings = new Printings(_calendar, _pool);
        // Only read, and nothing else of the game's own database is touched.
        _market = new Market(() =>
        {
            using var db = new SqlConnection(settings.LibraryConnectionString);
            return db.Query<CardValue>("select Name, convert(int, Rarity) Rarity, Strength, Price, Joke from WorldCardValue").Where(x => _pool.Card(x.Name) is not null).ToList();
        }, _calendar);
        _ratings = new Ratings(_pool, catalog, decks, _market);
        _guardians = new Guardians(_pool, catalog, decks, _market, _calendar);
        _dwellers = new Dwellers(_pool, catalog, decks, _market, _calendar);
        _pay = new PayModule(null, null, _market, _calendar, _printings);
    }

    // Where one may go. The lands are a ring of five about the sixth, and each has a lord; between two that are neighbors stands one more.

    static readonly (string Key, int A, int B)[] Passes = [("quibble", 0, 1), ("percival", 1, 2), ("brimble", 2, 3), ("nana", 3, 4), ("oswin", 4, 0), ("lintel", 0, 8), ("ottoline", 1, 8), ("gormagog", 3, 8)];
    static readonly (string Key, int Land)[] Lords = [("reveille", 0), ("quorum", 1), ("ossric", 2), ("simmer", 3), ("quercus", 4), ("rexTacet", 8)];

    static HashSet<int> Open(int home, IReadOnlyCollection<string> beaten)
    {
        HashSet<int> open = [home];
        while (Passes.Where(x => beaten.Contains(x.Key) && open.Contains(x.A) != open.Contains(x.B)).ToList() is { Count: > 0 } more)
            more.ForEach(x => { open.Add(x.A); open.Add(x.B); });
        return open;
    }

    /// <summary>The guardians a player can walk up to and hasn't beaten.</summary>
    static List<Guardian> Next(int home, IReadOnlyCollection<string> beaten)
    {
        var open = Open(home, beaten);
        return [.. Passes.Where(x => open.Contains(x.A) || open.Contains(x.B)).Select(x => x.Key).Concat(Lords.Where(x => open.Contains(x.Land)).Select(x => x.Key)).Where(x => !beaten.Contains(x)).Select(Guardians.Of)];
    }

    sealed record Met(string Name, int Strength, Rival Deck, int Life);

    /// <summary>Someone who roams a land, about as strong as asked, as the client has it (rival and rollMob in src/world/mobs.ts).</summary>
    Met Roamer(Random chance, int? land, int strength, int released, int? exactly = null)
    {
        var all = Rivals.All.Where(x => _traits.ContainsKey(x.Name)).Select(x => (Rival: x, Book: BountyBook.Book.Of(x.Name))).Where(x => x.Book is not null && x.Book.From <= released && (land is null || exactly is not null || x.Book.Home.Contains(land.Value)))
            .Select(x => (x.Rival, x.Book, Strength: Math.Min(5, _traits[x.Rival.Name].Strength + (Learned.Has(x.Rival.Name, released) ? 1 : 0)), News: x.Book.From == released ? 3.0 : 1)).Where(x => exactly is null || x.Strength == exactly).ToList();
        var many = all.GroupBy(x => x.Strength).ToDictionary(x => x.Key, x => x.Sum(y => y.News));
        var odds = all.Select(x => (Math.Pow(0.4, Math.Abs(x.Strength - strength)) + 0.015) * x.News / many[x.Strength]).ToList();
        // Once many sets are out nobody of strength 1 is left: they have learned.
        if (all.Count == 0)
            return null;
        var at = chance.NextDouble() * odds.Sum();
        var one = all[Math.Max(0, odds.FindIndex(x => (at -= x) < 0))];
        var (_, _, least, most) = _traits[one.Rival.Name];
        return new(one.Rival.Name, one.Strength, Rivals.At(one.Rival.Name, released), (int)Math.Round(least + Math.Clamp(chance.NextDouble() * 0.7 + (strength - 1) * 0.1, 0, 1) * (most - least)));
    }

    /// <summary>How strong things are so far from where one began, from 0, at one's door, to 1, at the far end of the world (hardnessAt in src/world/sim/people.ts).</summary>
    static int Hardness(Random chance, double far) => Math.Clamp(1 + (int)(far * 3.2 + chance.NextDouble() * 1.6), 1, 5);

    Deck Cards(IEnumerable<DeckEntry> deck, string name) => new(name, _decks.Cards([.. deck]));

    (bool? Won, int Turns, int Life) Road(DeckEntry[] deck, Met foe, int links, int seed) => _table(Cards(deck, "You"), Cards(foe.Deck.Deck, foe.Name), new Challenge(foe.Name, foe.Name, foe.Strength, foe.Life), links, seed);
    (bool? Won, int Turns, int Life) Guard(DeckEntry[] deck, Guardian x, int released, int links, int seed, int? carried = null) => _table(Cards(deck, "You"), Cards(_guardians.Fitted(x, released).Deck, x.Key), Guardians.Challenge(x, released, null) with { Carried = carried }, links, seed);

    // Growing.

    public void Grow(string path, int lines)
    {
        var (stages, failed, played) = (new ConcurrentBag<Stage>(), new ConcurrentBag<string>(), 0);
        _hundred.Clear();
        var began = _clock.Elapsed.TotalSeconds;
        Parallel.ForEach(Partitioner.Create(Enumerable.Range(0, lines * 5), EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = _threads }, n =>
        {
            try
            {
                Live(n % 5, n / 5, x => { stages.Add(x); }, () => { Interlocked.Increment(ref played); return _clock.Elapsed.TotalSeconds - began < _seconds; });
            }
            catch (Exception ex)
            {
                failed.Add($"{Starters.Names[n % 5]} {n / 5}: {ex.Message.Split('\n')[0]}");
            }
        });
        File.WriteAllText(path, JsonSerializer.Serialize(stages.OrderBy(x => x.Wins).ThenBy(x => x.Color).ThenBy(x => x.Line), JsonSerializerOptions.Web));
        Console.WriteLine($"{lines * 5} players, {played} duels in {_clock.Elapsed.TotalSeconds - began:F0}s{(failed.IsEmpty ? "" : $"; {failed.Count} stopped: {string.Join("; ", failed)}")}");
        if (!_hundred.IsEmpty)
            Console.WriteLine($"after {Hundred} duels: {_hundred.Average(x => x.Wins):F0} won, {_hundred.Average(x => x.Earned):F0} coins earned by them, {_hundred.Average(x => x.Bought):F1} packs bought, {_hundred.Average(x => x.Coins):F0} coins in the purse, {_hundred.Average(x => x.Cards):F0} cards; the first pack could be had after {_hundred.Where(x => x.First > 0).Select(x => (double)x.First).DefaultIfEmpty(0).Average():F0} wins without the coins they began with");
        Console.WriteLine($"{"duels won",-10} {"players",-8} {"duels",-8} {"guardians beaten",-18} {"seeks out strength",-19} {"coins",-7} cards");
        foreach (var x in stages.GroupBy(x => x.Wins).OrderBy(x => x.Key))
            Console.WriteLine($"{x.Key,-10} {x.Count(),-8} {x.Average(y => y.Duels),-8:F0} {$"{x.Average(y => y.Beaten.Length):F1} ({x.Min(y => y.Beaten.Length)}-{x.Max(y => y.Beaten.Length)})",-18} {x.Average(y => y.Reach),-19:F1} {x.Average(y => y.Coins),-7:F0} {x.Average(y => y.Cards):F0}");
    }

    /// <summary>What a player of so many duels has: how many were won, what those paid in all, packs bought, coins and cards at hand, and after how many wins the pay had come to the price of a pack.</summary>
    const int Hundred = 100;
    readonly ConcurrentBag<(int Wins, int Earned, int Bought, int Coins, int Cards, int First)> _hundred = [];

    void Live(int color, int line, Action<Stage> note, Func<bool> goOn)
    {
        var chance = new Random(color * 1009 + line * 31 + 17);
        DeckEntry[] deck = [.. Starters.Deck(color)];
        var own = deck.Where(x => !Starters.IsFree(x.Name)).ToDictionary(x => x.Name, x => x.Count);
        foreach (var x in _market.Draw(chance, Starters.Extras, 0, Starters.Dearest))
            Get(x);
        List<string> beaten = [];
        HashSet<string> known = [];
        var (wins, duels, since, coins, reach) = (0, 0, 0, FirstModule.Prize, 1.0);
        var (earned, bought, afford) = (0, 0, 0);
        Note();
        while (wins < Stages[^1])
        {
            if (!goOn())
                return;
            var released = Math.Min(beaten.Count, Guardians.Exodus);
            var seed = chance.Next();
            bool? won;
            Rival foe;
            if (since >= Tries && Next(color, beaten) is { Count: > 0 } next)
            {
                since = 0;
                var x = next[chance.Next(next.Count)];
                foe = _guardians.Fitted(x, released);
                won = Guard(deck, x, released, LinksAt(wins), seed).Won;
                if (won == true)
                {
                    earned += GuardianModule.Coins(beaten.Count);
                    coins += GuardianModule.Coins(beaten.Count);
                    beaten.Add(x.Key);
                    Unpack();
                    if (Offer(foe) is { Count: > 0 } offer)
                        Get(offer.MaxBy(Wanted));
                }
            }
            else
            {
                var open = Open(color, beaten).ToList();
                // They go as far as they fare well: where they win three in five or so.
                var met = Roamer(chance, open[chance.Next(open.Count)], Math.Clamp((int)(reach + chance.NextDouble()), 1, 5), released);
                foe = met.Deck;
                won = Road(deck, met, LinksAt(wins), seed).Won;
                reach = Math.Clamp(reach + (won == true ? 0.1 : -0.15), 1, 5);
                if (won == true)
                {
                    since++;
                    var first = known.Add(met.Name);
                    earned += PayModule.For(met.Strength, first);
                    coins += PayModule.For(met.Strength, first);
                    if (first && _pay.Offer(chance, foe, released) is { Count: > 0 } offer)
                        Get(offer.Select(x => x.Name).MaxBy(Wanted));
                }
            }
            duels++;
            if (won is null)
                continue;
            if (won == true)
            {
                if (Ante.Draw(chance, foe.Deck) is { } got && !Starters.IsFree(got))
                    Get(got);
            }
            else if (Ante.Draw(chance, deck) is { } lost && !Starters.IsFree(lost) && --own[lost] == 0)
                own.Remove(lost);
            // One with money goes on to the next town.
            for (var shops = duels % Errands == 0 ? 1 + coins / 300 : 0; shops > 0; shops--)
            {
                Shop(released);
                Rebuild();
            }
            if (duels % Errands == 0 && Pack.Price(Latest(), _market) is var price && coins >= 2 * price)
            {
                coins -= price;
                bought++;
                Unpack();
            }
            Rebuild();
            if (won == true && Stages.Contains(++wins))
                Note();
            if (afford == 0 && earned >= Pack.Price(_calendar.Sets[0], _market))
                afford = wins;
            if (duels == Hundred)
                _hundred.Add((wins, earned, bought, coins, own.Values.Sum(), afford));
        }

        void Note() => note(new Stage(color, line, wins, duels, [.. beaten], reach, coins, own.Values.Sum(), deck));
        CardSet Latest() => _calendar.Sets[Math.Min(beaten.Count, Guardians.Exodus)];
        void Unpack() { foreach (var x in Pack.Open(Latest(), chance, _market)) Get(x.Name); }
        void Get(string name) => own[name] = own.GetValueOrDefault(name) + 1;
        bool Fits(DraftCard x) => x.Colors.All(c => deck.Any(d => d.Name == Starters.Basics["WUBRG".IndexOf(c)]));
        double Wanted(string name) => Judged(name) - (Fits(_ratings.Of(name)) ? 0 : 2.5);
        List<string> Offer(Rival x) => [.. x.Deck.Where(c => !Starters.IsFree(c.Name) && _market.Of(c.Name) is { Price: > 0 and < Market.Precious }).OrderBy(_ => chance.Next()).Take(3).Select(c => c.Name)];
        double Worst() => deck.Where(x => !Starters.IsFree(x.Name)).Select(x => Judged(x.Name)).DefaultIfEmpty(0).Min();

        // What is of no use is sold but for one of each, as a collector does, and then what makes the deck best is bought, the most for the money first.
        void Shop(int released)
        {
            foreach (var (name, count) in own.ToList())
            {
                var spare = count - Math.Max(1, deck.FirstOrDefault(x => x.Name == name)?.Count ?? 0) - (Fits(_ratings.Of(name)) && Judged(name) > Worst() ? 1 : 0);
                if (spare <= 0 || _market.Of(name) is not { Price: > 0 } card)
                    continue;
                own[name] -= spare;
                coins += spare * Market.Gives(card);
            }
            // The better shops lie further off.
            var grade = beaten.Count > 0 && chance.Next(3) == 0 ? _market.Worth(own.Select(x => new StockCard(x.Key, x.Value))) >= Market.Grades[2].Worth && chance.Next(3) == 0 ? 2 : 1 : 0;
            var least = Worst();
            foreach (var x in _market.Stock(chance, grade, released, _printings).Where(x => _market.Of(x.Name) is not null && Fits(_ratings.Of(x.Name))).Select(x => (x.Name, x.Count, Price: _market.Worth(x.Name, x.Wear, x.Foil), Better: Judged(x.Name) - least)).Where(x => x.Better >= 1).OrderByDescending(x => x.Better / (20 + x.Price)))
                for (var n = 0; n < Math.Min(x.Count, 2) && coins >= x.Price && x.Price <= 90 * x.Better; n++)
                {
                    coins -= x.Price;
                    Get(x.Name);
                }
        }

        void Rebuild()
        {
            var best = Build([.. own.SelectMany(x => Enumerable.Repeat(x.Key, Math.Min(x.Value, _pool.Card(x.Key)?.Limit ?? 4)))]);
            // What one plays and has still all of is kept until another would be clearly better.
            var whole = deck.All(x => Starters.IsFree(x.Name) || own.GetValueOrDefault(x.Name) >= x.Count);
            if (!whole || Worth(best) > Worth(deck) + 1)
                deck = [.. best];
        }
        double Worth(IEnumerable<DeckEntry> x) => Sum([.. x.Where(c => !Starters.IsFree(c.Name)).SelectMany(c => Enumerable.Repeat(Of(c.Name), c.Count))]);
        DraftCard Of(string name) => _ratings.Of(name) with { Score = Judged(name) };
    }

    // Building.

    [GeneratedRegex(@"as an additional cost|at the beginning of your upkeep, (sacrifice|unless|~ deals|you may pay|pay)|cumulative upkeep|enters[^.]*sacrifice|sacrifice (a|two) (creature|goblin|land|swamp|forest)", RegexOptions.IgnoreCase)]
    private static partial Regex Dear();

    readonly ConcurrentDictionary<string, double> _judged = [];

    /// <summary>What a card is worth to someone who builds for keeps: as the drafters judge it, but for those that ask something of their owner, which a drafter of few cards forgives.</summary>
    double Judged(string name) => _judged.GetOrAdd(name, x =>
    {
        var text = _catalog.Lookup([x]).TryGetValue(x, out var entry) && entry.GetProperty("faces")[0].TryGetProperty("oracleText", out var oracle) && oracle.ValueKind == JsonValueKind.String ? oracle.GetString().Replace(x, "~") : "";
        return Math.Max(0, _ratings.Of(x).Score - (Dear().IsMatch(text) ? 2.5 : 0));
    });

    const int Spells = 23, Creatures = 15;

    /// <summary>How good twenty-three cards are together: fifteen of them had better be creatures, and few cost much. A second color costs a little.</summary>
    static double Sum(IReadOnlyList<DraftCard> x) =>
        x.Sum(c => c.Score) - 2.2 * Math.Max(0, Creatures - 1 - x.Count(c => c.Creature)) - 0.9 * Math.Max(0, x.Count(c => c.Cost >= 5) - 5) - 1.5 * Math.Max(0, x.Count(c => c.Cost >= 7) - 1) - 4 * Math.Max(0, Spells - x.Count) - (x.SelectMany(c => c.Colors).Distinct().Count() > 1 ? 4 : 0);

    /// <summary>
    /// Forty cards for keeps. Drafters.Build is made for forty-five picks: from a chest full of cards it takes every removal spell there is and hardly
    /// a creature, and the bots lose with that. This one begins with the best of one or two colors and changes one card for another as long as that helps.
    /// </summary>
    IReadOnlyList<DeckEntry> Build(IReadOnlyList<string> pool)
    {
        var cards = pool.Select(x => _ratings.Of(x) with { Score = Judged(x) }).Where(x => !x.Land && x.Score > 0).ToList();
        List<(List<DraftCard> Chosen, List<DraftCard> Left)> tries = [];
        for (var a = 0; a < 5; a++)
            for (var b = a; b < 5; b++)
            {
                var colors = $"{"WUBRG"[a]}{"WUBRG"[b]}";
                var able = cards.Where(x => x.Colors.All(colors.Contains)).OrderByDescending(x => x.Score).ToList();
                List<DraftCard> chosen = [.. able.Where(x => x.Creature).Take(Creatures)];
                chosen.AddRange(able.Where(x => !x.Creature).Take(Spells - chosen.Count));
                var left = able.Where(x => !chosen.Any(c => ReferenceEquals(c, x))).ToList();
                var more = left.Take(Spells - chosen.Count).ToList();
                chosen.AddRange(more);
                tries.Add((chosen, [.. left.Skip(more.Count).Take(30)]));
            }
        List<DraftCard> best = null;
        foreach (var (chosen, left) in tries.OrderByDescending(x => Sum(x.Chosen)).Take(3))
        {
            for (var (better, rounds, now) = (true, 0, Sum(chosen)); better && rounds < 10; rounds++)
            {
                better = false;
                for (var i = 0; i < chosen.Count; i++)
                    for (var j = 0; j < left.Count; j++)
                    {
                        (chosen[i], left[j]) = (left[j], chosen[i]);
                        if (Sum(chosen) is var then && then > now + 0.01)
                            (better, now) = (true, then);
                        else
                            (chosen[i], left[j]) = (left[j], chosen[i]);
                    }
            }
            if (best is null || Sum(chosen) > Sum(best))
                best = chosen;
        }
        var pips = best.SelectMany(x => x.Pips).GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.Sum(p => p.Value));
        var (lands, all) = (40 - best.Count, Math.Max(1, pips.Values.Sum()));
        var main = pips.Count == 0 ? 'W' : pips.MaxBy(x => x.Value).Key;
        var second = pips.Keys.Where(x => x != main).Select(x => (Color: x, Count: Math.Max(5, lands * pips[x] / all))).ToList();
        return [.. best.GroupBy(x => x.Name).Select(x => new DeckEntry(x.Key, x.Count())), .. second.Select(x => new DeckEntry(Starters.Basics["WUBRG".IndexOf(x.Color)], x.Count)), new DeckEntry(Starters.Basics["WUBRG".IndexOf(main)], lands - second.Sum(x => x.Count))];
    }

    // Weighing.

    sealed record Cell(string Column, Stage By, Func<int, (bool? Won, int Turns, int Life)> Play);

    public void Weigh(string path, bool guardians, IReadOnlyCollection<string> only)
    {
        var stages = JsonSerializer.Deserialize<Stage[]>(File.ReadAllText(path), JsonSerializerOptions.Web);
        List<Cell> cells = [];
        foreach (var x in stages)
        {
            if (guardians)
            {
                // Those that are named are played by every deck of the last sets, beaten or not: by then hardly anyone is left to beat.
                foreach (var g in only.Count > 0 ? Guardians.All.Where(g => only.Contains(g.Key) && Guardians.Stage(x.Released) == 2) : Next(x.Color, x.Beaten).Where(_ => x.Wins > 0))
                    cells.Add(new(g.Key, x, seed => Guard(x.Deck, g, x.Released, x.Links, seed)));
                continue;
            }
            Met Of(int seed, double? far, int? strength) => new Random(seed) is var chance && Open(x.Color, x.Beaten).ToList() is var open
                ? Roamer(chance, open[chance.Next(open.Count)], strength ?? Hardness(chance, far.Value), x.Released, strength) : null;
            cells.Add(new("near", x, seed => Road(x.Deck, Of(seed, 0.15, null), x.Links, seed)));
            // The same for everyone: how good the deck is by itself, whatever else has changed.
            cells.Add(new("yardstick", x, seed => new Random(seed) is var chance ? Road(x.Deck, Roamer(chance, null, 3 + seed % 2, 0, 3 + seed % 2), 0, seed) : default));
            for (var s = 1; s <= 5; s++)
                if (s is var strength)
                    cells.Add(new($"{s}", x, seed => Of(seed, null, strength) is { } met ? Road(x.Deck, met, x.Links, seed) : default));
            if (Next(x.Color, x.Beaten) is { Count: > 0 } next)
                cells.Add(new("guardian", x, seed => Guard(x.Deck, next[seed % next.Count], x.Released, x.Links, seed)));
        }
        var (played, failed, began) = (new ConcurrentBag<(Cell Cell, double Won, int Turns)>(), new ConcurrentBag<string>(), _clock.Elapsed.TotalSeconds);
        var jobs = Enumerable.Range(0, 400).SelectMany(r => cells.Select((c, i) => (Cell: c, Seed: r * 7919 + i * 13, Order: (i * 104729L + r) % 1000003)).OrderBy(j => j.Order));
        Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = _threads }, (job, state) =>
        {
            if (_clock.Elapsed.TotalSeconds - began > _seconds)
            {
                state.Stop();
                return;
            }
            try
            {
                if (job.Cell.Play(job.Seed) is { Won: { } won } x)
                    played.Add((job.Cell, won ? 1 : 0, x.Turns));
            }
            catch (Exception ex)
            {
                failed.Add($"{job.Cell.Column}: {ex.Message.Split('\n')[0]}");
            }
        });
        Console.WriteLine($"{played.Count} games in {_clock.Elapsed.TotalSeconds - began:F0}s{(failed.IsEmpty ? "" : $"; {failed.Count} broken: {string.Join("; ", failed.Distinct().Take(4))}")}");
        if (guardians)
        {
            Console.WriteLine($"{"",-10} {"early",-16} {"middle",-16} {"late",-16}");
            foreach (var x in Guardians.All)
                Console.WriteLine($"{x.Key,-10} {string.Join(" ", Enumerable.Range(0, 3).Select(s => $"{Share(played.Where(y => y.Cell.Column == x.Key && Guardians.Stage(y.Cell.By.Released) == s)),-16}"))}");
            Console.WriteLine($"{"all",-10} {string.Join(" ", Enumerable.Range(0, 3).Select(s => $"{Share(played.Where(y => Guardians.Stage(y.Cell.By.Released) == s)),-16}"))}");
            return;
        }
        string[] columns = ["yardstick", "near", "1", "2", "3", "4", "5", "guardian"];
        Console.WriteLine($"| duels won | guardians beaten | {string.Join(" | ", columns)} | turns |");
        Console.WriteLine($"|{string.Concat(Enumerable.Repeat("---|", columns.Length + 3))}");
        foreach (var x in played.GroupBy(x => x.Cell.By.Wins).OrderBy(x => x.Key))
            Console.WriteLine($"| {x.Key} | {x.Select(y => y.Cell.By).Distinct().Average(y => y.Beaten.Length):F1} | {string.Join(" | ", columns.Select(c => Share(x.Where(y => y.Cell.Column == c))))} | {x.Average(y => y.Turns):F0} |");
        Console.WriteLine();
        Console.WriteLine("By starter deck, near home and against the next guardian:");
        foreach (var x in played.GroupBy(x => x.Cell.By.Color).OrderBy(x => x.Key))
            Console.WriteLine($"  {Starters.Names[x.Key],-20} {string.Join("  ", x.GroupBy(y => y.Cell.By.Wins).OrderBy(y => y.Key).Select(y => $"{y.Key}: {Percent(y.Where(z => z.Cell.Column == "near"))} {Percent(y.Where(z => z.Cell.Column == "guardian"))}"))}");
    }

    static string Percent(IEnumerable<(Cell, double Won, int)> x) => x.Any() ? $"{100 * x.Average(y => y.Won):F0}" : "-";

    /// <summary>How often won, and how far off that may be, two standard errors: decks differ more than games do, so it goes by how much the players' own shares differ.</summary>
    static string Share(IEnumerable<(Cell Cell, double Won, int Turns)> games)
    {
        var x = games.ToList();
        if (x.Count < 5)
            return "-";
        var mean = x.Average(y => y.Won);
        var by = x.GroupBy(y => (y.Cell.By.Color, y.Cell.By.Line)).Select(y => (N: y.Count(), Off: y.Sum(z => z.Won - mean))).ToList();
        // Two wins and two losses more than there were: ten games won of ten are no certainty.
        var careful = (x.Sum(y => y.Won) + 2) / (x.Count + 4);
        var error = Math.Max(Math.Sqrt(careful * (1 - careful) / (x.Count + 4)), by.Count < 2 ? 0 : Math.Sqrt(by.Sum(y => y.Off * y.Off) * by.Count / (by.Count - 1)) / x.Count);
        return $"{100 * mean:F0} ±{200 * error:F0}";
    }
}
