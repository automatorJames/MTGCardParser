using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>The draft itself: picking, building, playing among themselves. What the player and the server do with it is in DraftHallTests.</summary>
[Collection(WithCards.Name)]
public sealed class DraftTests(Cards cards, ITestOutputHelper output)
{
    static Ratings _ratings;
    readonly Calendar _calendar = new(cards.Pool, whole: true);
    Market _prices;
    /// <summary>The prices with every set out, those that aren't ready among them.</summary>
    Market Prices => _prices ??= new(() => cards.Market.Values, _calendar, cards.Pool.Card);
    Ratings Ratings => _ratings ??= new Ratings(cards.Pool, cards.Services.GetRequiredService<CardCatalog>(), cards.Decks, Prices);

    /// <summary>A draft in which the player's seat is filled as the others are.</summary>
    Draft Drafted(string set, int seed, int games = 1, Func<Draft, string> pick = null)
    {
        var draft = Draft.Begin(Mix.Of(_calendar.Set(set), _calendar), "Testing", games, seed);
        var chance = new Random(seed);
        while (draft.Phase == "picking")
            draft.Take(pick?.Invoke(draft) ?? draft.Hands[0][Drafters.Choose(draft.Hands[0], draft.Table[0].Pool, Drafters.Person("Sister Aldith"), Ratings, chance)].Name, Ratings);
        return draft;
    }

    [Theory]
    [InlineData("Serra Angel", "Craw Wurm")]
    [InlineData("Craw Wurm", "Gray Ogre")]
    [InlineData("Grizzly Bears", "Merfolk of the Pearl Trident")]
    [InlineData("Lightning Bolt", "Hill Giant")]
    [InlineData("Terror", "Pearled Unicorn")]
    [InlineData("Gray Ogre", "Circle of Protection: Red")]
    [InlineData("Hill Giant", "Black Lotus")]
    [InlineData("Air Elemental", "Counterspell")]
    [InlineData("Pacifism", "Holy Strength")]
    [InlineData("Prodigal Sorcerer", "Wall of Wood")]
    [InlineData("Fireball", "Stone Rain")]
    public void In_a_draft_this_card_is_the_better_pick(string better, string worse) =>
        Assert.True(Ratings.Of(better).Score > Ratings.Of(worse).Score, $"{better} {Ratings.Of(better).Score:F1}, {worse} {Ratings.Of(worse).Score:F1}");

    [Fact]
    public void Ratings_of_every_set_are_spread_out()
    {
        foreach (var set in _calendar.Sets)
        {
            var all = set.Cards.SelectMany(x => x).Select(Ratings.Of).OrderByDescending(x => x.Score).ToList();
            static string Some(IEnumerable<DraftCard> x) => string.Join(", ", x.Select(c => $"{c.Name} {c.Score:F1}"));
            output.WriteLine($"{set.Name}: mean {all.Average(x => x.Score):F1}\n  best {Some(all.Take(14))}\n  creatures in the middle {Some(all.Where(x => x.Creature).Skip(all.Count(x => x.Creature) / 2).Take(8))}\n  others in the middle {Some(all.Where(x => !x.Creature).Skip(all.Count(x => !x.Creature) / 3).Take(10))}\n  worst {Some(all.Where(x => !x.Land).TakeLast(8))}");
            Assert.InRange(all.Average(x => x.Score), 2.5, 6.5);
        }
    }

    [Fact]
    public void Packs_go_left_and_right_in_turn_and_nobody_is_dealt_a_card_twice_over()
    {
        var draft = Draft.Begin(Mix.Of(_calendar.Set("lea"), _calendar), "Testing", 1, 5);
        for (var round = 0; round < 3; round++)
        {
            Assert.Equal((round, 0, round is 0 or 2), (draft.Round, draft.Pick, draft.Left));
            var hands = draft.Hands.ToList();
            Assert.All(hands, x => Assert.Equal(15, x.Count));
            draft.Take(draft.Hands[0][3].Name, Ratings);
            // From the right they come when they go left.
            var from = round == 1 ? 1 : 7;
            Assert.Subset(hands[from].Select(x => x.Name).ToHashSet(), draft.Hands[0].Select(x => x.Name).ToHashSet());
            Assert.Equal(14, draft.Hands[0].Count);
            Assert.Throws<RefusedException>(() => draft.Take("Tarmogoyf", Ratings));
            while (draft.Phase == "picking" && draft.Round == round)
                draft.Take(draft.Hands[0][0].Name, Ratings);
        }
        Assert.Equal("building", draft.Phase);
        Assert.All(draft.Table, x => Assert.Equal(45, x.Pool.Count));
    }

    [Fact]
    public void Each_set_is_drafted_with_whole_packs_as_it_was()
    {
        string Of(string code) => Mix.Of(_calendar.Set(code), _calendar) is var mix ? $"{string.Join(", ", mix.Packs.Select(x => string.Join("+", x.Select(p => p.Code))))}: {mix.Cards}" : null;
        Assert.Equal("lea, lea, lea: 45", Of("lea"));
        foreach (var code in new[] { "arn", "atq", "drk", "fem" })
            Assert.Equal($"{code}+{code}, {code}+{code}, {code}+{code}: 48", Of(code));
        Assert.Equal("ice, ice, hml: 38", Of("hml"));
        Assert.Equal("ice, ice, all: 42", Of("all"));
        Assert.Equal("tmp, sth, exo: 45", Of("exo"));
        foreach (var set in _calendar.Sets)
        {
            var mix = Mix.Of(set, _calendar);
            // The set itself is opened last, and from Mirrodin Besieged on first.
            Assert.Equal((3, set), (mix.Packs.Count, mix.Packs[set.Released.Year > 2010 ? 0 : ^1][^1]));
            var draft = Draft.Begin(mix, "Testing", 1, 3);
            // Nobody holds cards of two sets at once.
            foreach (var (hands, packs) in draft.Sealed.Prepend(draft.Hands).Zip(mix.Packs))
                Assert.All(hands, x => Assert.Equal((packs.Sum(p => p.Size), packs[0].Code), (x.Count, Assert.Single(x.Select(c => c.Set).Distinct()))));
        }
    }

    [Fact]
    public void Every_set_gives_everyone_a_deck_of_two_colors()
    {
        var bad = new List<string>();
        void Hold(bool right, string what) { if (!right) bad.Add(what); }
        foreach (var set in _calendar.Sets)
            for (var seed = 0; seed < 4; seed++)
            {
                var draft = Drafted(set.Code, seed);
                var decks = draft.Table.Select(x => x.Deck ?? Drafters.Build([.. x.Pool.Select(c => c.Name)], Ratings)).ToList();
                foreach (var (seat, deck) in draft.Table.Zip(decks))
                {
                    var what = $"{set.Name} {seed} {seat.Name}: {string.Join("; ", deck.Select(x => $"{x.Count} {x.Name}"))}";
                    Hold(deck.Sum(x => x.Count) == 40, what);
                    var lands = deck.Where(x => Starters.IsFree(x.Name)).ToList();
                    var spells = deck.Except(lands).ToList();
                    Hold(spells.All(x => x.Count <= seat.Pool.Count(c => c.Name == x.Name)), what);
                    // A third of Alpha's packs are basic lands, so that its decks are what the packs allow.
                    var few = set.Code == "lea";
                    Hold(lands.Sum(x => x.Count) is >= 17 and var many && many <= (few ? 24 : 18), what);
                    // A dealer has other things on their mind.
                    Hold(few || Creatures(deck) >= (seat.Name is not null && seat.Who.Temper == "dealer" ? 1 : 5), what);
                    Hold(lands.Count <= 3, what);
                }
                Hold(decks.Average(Creatures) >= (set.Code == "lea" ? 7 : 9), $"{set.Name} {seed}: {string.Join(", ", decks.Select(Creatures))} creatures");
                if (seed == 0)
                    output.WriteLine($"{set.Name}: {string.Join(" | ", decks.Select((d, i) => $"{string.Concat(d.Where(x => Starters.IsFree(x.Name)).Select(x => "WUBRG"[Array.IndexOf(Starters.Basics, x.Name)]))} {Drafters.Judge(d, Ratings):F1} {Creatures(d)}"))}");
            }
        // Now and then a pool of a set of many colors hasn't enough to play in any three, and has to make do with more lands.
        Assert.True(bad.Count <= _calendar.Sets.Count * 4 * 8 * 3 / 1000 && bad.Select(x => x.Split(':')[0]).All(x => !x.StartsWith("Alpha")), $"{bad.Count} decks: {string.Join('\n', bad)}");
    }

    int Creatures(IReadOnlyList<DeckEntry> deck) => deck.Sum(x => cards.Pool.Card(x.Name).Types.Contains("Creature") ? x.Count : 0);

    [Fact]
    public void A_draft_put_away_after_any_pick_goes_on_as_it_would_have()
    {
        var (whole, broken) = (Drafted("arn", 11), Draft.Begin(Mix.Of(_calendar.Set("arn"), _calendar), "Testing", 1, 11));
        for (var n = 0; n < 48; n++)
        {
            broken = Draft.Load(broken.Save());
            broken.Take(whole.Table[0].Pool[n].Name, Ratings);
        }
        Assert.Equal(whole.Save(), broken.Save());
        Assert.True(whole.Save().Length < 60_000);
    }

    [Fact]
    public void Everyone_plays_three_rounds_and_each_place_is_taken_once()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var draft = new Draft { Set = "lea", Games = 3, Phase = "building", Table = [.. Enumerable.Range(0, 8).Select(x => new DraftSeat { Name = x == 0 ? null : Drafters.Townsfolk[x].Name })] };
            draft.Start([new("Forest", 40)]);
            var chance = new Random(seed);
            for (var round = 1; round <= 3; round++)
            {
                Assert.Equal(round, draft.Rounds.Count);
                Assert.Equal(Enumerable.Range(0, 8), draft.Now.SelectMany(x => new[] { x.A, x.B }).Order());
                foreach (var x in draft.Now.ToList())
                    draft.Settle(x, chance.Next(2) == 0 ? x.A : x.B, 2, chance.Next(2), "played");
            }
            Assert.Equal("over", draft.Phase);
            var standings = draft.Standings();
            Assert.Equal(Enumerable.Range(1, 8), standings.Select(x => x.Best));
            Assert.All(standings, x => Assert.Equal((x.Best, 3), (x.Worst, x.Won + x.Lost)));
            Assert.Equal([3, 2, 2, 2, 1, 1, 1, 0], standings.Select(x => x.Won).OrderDescending());
            Assert.Equal(draft.Place, standings.Single(x => x.Seat == 0).Best);
        }
    }

    [Fact]
    public void Going_home_early_costs_the_places_not_yet_won()
    {
        Draft At()
        {
            var draft = new Draft { Set = "lea", Games = 1, Phase = "building", First = 16, Table = [.. Enumerable.Range(0, 8).Select(_ => new DraftSeat())] };
            draft.Start([new("Forest", 40)]);
            return draft;
        }
        var (at, lost, won) = (At(), At(), At());
        at.Leave();
        // Before the first match there is no place to be had, and only what was picked out of the first pack.
        Assert.Equal((null, "over", false), (at.Place, at.Phase, at.Played));
        at.Table[0].Pool = [.. Enumerable.Range(0, 45).Select(x => new PackCard($"{x}", "lea", 0))];
        Assert.Equal(at.Table[0].Pool.Take(16), at.Earned);
        foreach (var x in lost.Now.ToList())
            lost.Settle(x, x.B, 1, 0, "played");
        lost.Leave();
        Assert.Equal((8, true), (lost.Place, lost.Played));
        foreach (var x in won.Now.ToList())
            won.Settle(x, x.A, 1, 0, "played");
        won.Leave();
        Assert.Equal(4, won.Place);
    }

    /// <summary>
    /// Someone who drafts for the money: takes the dearest card of every pack, loses every match, and carries each card to whichever of twelve
    /// towns gives most for it that day. It mustn't be a living, whether the cards are bought or lent, and less so for one who leaves at once.
    /// Whoever drafts to play and wins as often as not comes out ahead, in cards.
    /// </summary>
    [Fact]
    public void Nobody_gets_rich_by_drafting_the_dearest_cards()
    {
        const int Drafts = 10;
        var lines = _calendar.Sets.AsParallel().AsOrdered().Select(set =>
        {
            var mix = Mix.Of(set, _calendar);
            var (fee, lent) = (mix.Fee(Prices), mix.LentFee(Prices));
            int Worth(PackCard x) => Draft.Worth(x, Prices);
            var (sold, worth, early, honest, most) = (0.0, 0.0, 0.0, 0.0, 0.0);
            for (var seed = 0; seed < Drafts; seed++)
            {
                var towns = Enumerable.Range(0, 12).Select(i => i % 6 == 5 ? 8 : i % 6).Select((land, i) => (Place: new Place(seed, 18 + i, land, 3 * seed, set.Index), Terms: Terms.Of(seed, 18 + i, land))).ToList();
                int Best(PackCard x) => towns.Max(t => Terms.Gives(Prices.Here(t.Place, x.Name, x.Set, 0, x.Foil), t.Terms.Taste.Likes(cards.Pool.Card(x.Name))));
                var pool = Drafted(set.Code, seed, pick: d => d.Hands[0].MaxBy(Worth).Name).Table[0].Pool;
                (sold, worth, early) = (sold + pool.Sum(Best), worth + pool.Sum(Worth), early + pool.Take(mix.Packs[0].Sum(p => p.Size)).Sum(Best));
                honest += Drafted(set.Code, seed).Table[0].Pool.Sum(Worth);
                var last = new Draft { Set = set.Code, Lent = true, Fee = lent, Place = 8, Phase = "over", Table = [new() { Pool = pool }] };
                // Whichever they keep: what a card brings, less what is to be paid on it.
                most += Enumerable.Range(0, pool.Count).Select(x => Best(pool[x]) - last.Owed([x], Prices)).OrderDescending().Take(Draft.Keeps).Sum() + last.PrizeFor(8).Coins;
            }
            (sold, worth, early, honest, most) = (sold / Drafts / fee, worth / Drafts / fee, early / Drafts / fee, honest / Drafts / fee, most / Drafts / lent);
            // The leaner of the two ways to share them out.
            var prizes = Prize.Splits.Min(s => Enumerable.Range(1, 8).Average(x => Prize.Of(s, x, Pack.IsSmall(set)).Packs * Pack.Worth(set, Prices))) / fee;
            var line = $"{set.Name,-18} fee {fee,4}; the dearest cards are worth {worth:P0} of it and bring {sold:P0}, those of the first pack {early:P0}; cards to play with are worth {honest:P0}, the prizes {prizes:P0} on the average; lent for {lent}, three bring {most:P0}";
            var right = sold < 1.02 && early < 0.5 && most < 1 && honest + prizes > 0.83 && worth < 1.45 && lent is >= 60 and <= 120;
            return (line, sold, worth, honest, prizes, right);
        }).ToList();
        lines.ForEach(x => output.WriteLine(x.line));
        Assert.True(lines.All(x => x.right), string.Join('\n', lines.Where(x => !x.right).Select(x => x.line)));
        output.WriteLine($"all: brings {lines.Average(x => x.sold):P0}, worth {lines.Average(x => x.worth):P0}, to play with {lines.Average(x => x.honest):P0} and prizes {lines.Average(x => x.prizes):P0}");
        Assert.InRange(lines.Average(x => x.sold), 0.6, 0.92);
        // To an honest player who wins as often as they lose it is about worth the money, with the evening on top: the prizes are packs and no coins.
        Assert.InRange(lines.Average(x => x.honest + x.prizes), 0.95, 1.6);
    }

    [Fact]
    public void Three_lent_cards_are_kept_and_the_dear_ones_paid_for()
    {
        var pool = new[] { "Black Lotus", "Forest Fire", "Serra Angel", "Grizzly Bears", "Llanowar Elves" }.Where(x => Prices.Of(x) is not null).Select(x => new PackCard(x, "lea", 2)).ToList();
        var draft = new Draft { Set = "lea", Lent = true, Fee = 120, Phase = "over", Table = [new() { Pool = pool }] };
        Assert.Throws<RefusedException>(() => draft.Owed([0], Prices));
        draft.Place = 1;
        Assert.Equal((2, 200, 400), (draft.PrizeFor(1).Packs, draft.PrizeFor(1).Coins, draft.PrizeFor(1).Free));
        var lotus = Draft.Worth(pool[0], Prices);
        Assert.Equal(lotus - 400, draft.Owed([0], Prices));
        Assert.Equal(0, draft.Owed([], Prices));
        Assert.Equal(0, draft.Owed([pool.Count - 1], Prices));
        Assert.Throws<RefusedException>(() => draft.Owed([0, 0], Prices));
        Assert.Throws<RefusedException>(() => draft.Owed([0, 1, 2, 3], Prices));
        Assert.Throws<RefusedException>(() => draft.Owed([-1], Prices));
        draft.Kept = true;
        Assert.Throws<RefusedException>(() => draft.Owed([1], Prices));
    }

    [Fact]
    public void The_packs_are_shared_out_as_the_name_says()
    {
        int[] Packs(string split, bool small = false) => [.. Enumerable.Range(1, 8).Select(x => Prize.Of(split, x, small).Packs)];
        Assert.Equal([8, 4, 0, 0, 0, 0, 0, 0], Packs("8-4"));
        Assert.Equal([4, 3, 2, 2, 0, 0, 0, 0], Packs("4-3-2-2"));
        Assert.Equal([16, 8, 0, 0, 0, 0, 0, 0], Packs("8-4", true));
        // One begun before there was a choice pays what was promised.
        Assert.Equal((4, 1), (new Draft { Set = "lea", Fee = 100 }.PrizeFor(1).Packs, new Draft { Set = "lea", Fee = 100 }.PrizeFor(6).Packs));
    }

    [Fact]
    public void A_better_place_is_never_worth_less()
    {
        foreach (var set in _calendar.Sets)
        {
            var fee = Mix.Of(set, _calendar).Fee(Prices);
            foreach (var split in Prize.Splits)
            {
                var worth = Enumerable.Range(1, 8).Select(x => Prize.Of(split, x, Pack.IsSmall(set)).Packs * Pack.Price(set, Prices)).ToList();
                Assert.Equal(worth.OrderDescending(), worth);
                Assert.InRange(worth.Sum(), 1, 8 * fee);
            }
            var lent = Enumerable.Range(1, 8).Select(x => Prize.Lent(x, Mix.Of(set, _calendar).LentFee(Prices))).ToList();
            foreach (var (better, worse) in lent.Zip(lent.Skip(1)))
                Assert.True(better.Packs >= worse.Packs && better.Coins >= worse.Coins && better.Free >= worse.Free, $"{set.Name}: {better} {worse}");
        }
    }

    [Fact]
    public void Decks_drafted_beat_decks_picked_blindly()
    {
        var games = new QuickGames(cards.Decks, Ratings);
        string[] sets = ["lea", "arn", "atq", "leg", "fem", "hml", "mir", "exo", "uds", "apc", "jud", "scg"];
        // One at the table takes any card at all, and builds the best deck it makes: the others' decks against that one.
        var tables = sets.SelectMany(x => Enumerable.Range(0, 5).Select(seed => (Set: x, Draft: Drafted(x, seed + 50, pick: d => d.Hands[0][new Random(d.Seed * 100 + d.Round * 20 + d.Pick).Next(d.Hands[0].Count)].Name)))).ToList();
        var random = tables.Select(x => Drafters.Build([.. x.Draft.Table[0].Pool.Select(c => c.Name)], Ratings)).ToList();
        var results = new List<(string Set, int? Winner)>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Parallel.ForEach(from t in Enumerable.Range(0, tables.Count) from seat in Enumerable.Range(1, 7) select (t, seat), new ParallelOptions { MaxDegreeOfParallelism = 8 }, x =>
        {
            var winner = games.Game(tables[x.t].Draft.Table[x.seat].Deck, random[x.t], x.t * 100 + x.seat, x.seat % 2);
            lock (results)
                results.Add((tables[x.t].Set, winner));
        });
        foreach (var x in results.GroupBy(x => x.Set))
            output.WriteLine($"{x.Key}: {x.Count(r => r.Winner == 0)} won, {x.Count(r => r.Winner == 1)} lost, {x.Count(r => r.Winner is null)} without a winner");
        output.WriteLine($"{results.Count} games in {clock.Elapsed.TotalSeconds:F0} s");
        var decided = results.Where(x => x.Winner is not null).ToList();
        output.WriteLine($"{100 * decided.Average(x => x.Winner == 0 ? 1.0 : 0):F0}% won");
        Assert.True(decided.Count > results.Count * 0.9);
        Assert.True(decided.Average(x => x.Winner == 0 ? 1.0 : 0) > 0.6);
    }
}
