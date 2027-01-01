using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server.Decks;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>The decks of the tournaments and of the shelves: legal at every time they are offered, whole, and no way to earn anything by taking one apart.</summary>
[Collection(WithCards.Name)]
public sealed class PreconTests(Cards cards, ITestOutputHelper output)
{
    readonly CupDecks _decks = cards.Services.GetRequiredService<CupDecks>();
    readonly Formats _formats = cards.Services.GetRequiredService<Formats>();
    readonly Precons _precons = cards.Services.GetRequiredService<Precons>();

    [Fact]
    public void Every_deck_is_legal_whole_and_priced_whenever_it_is_offered()
    {
        Assert.Equal(CupDecks.All.Count, CupDecks.All.Select(x => x.Name).Distinct().Count());
        foreach (var deck in CupDecks.All)
        {
            Assert.True(deck.Kind is CupDecks.Theme or CupDecks.Tuned && deck.Word.Length is > 10 and < 110 && deck.Name.Length < 40 && deck.Colors.Length > 0, deck.Name);
            Assert.True(deck.Kind == CupDecks.Tuned || deck.Beside.Count == 0, deck.Name);
            foreach (var x in deck.Cards.Concat(deck.Beside).Where(x => !Starters.IsFree(x.Name)))
                Assert.True(cards.Pool.Card(x.Name) is not null && cards.Market.Of(x.Name)?.Price > 0, $"{deck.Name}: {x.Name}");
        }
        for (var n = 0; n < cards.Calendar.Sets.Count; n++)
            foreach (var deck in _decks.At(n))
                Assert.True(_formats.Check(deck.Cards, deck.Beside, n).Legal, $"{deck.Name} with {cards.Calendar.Sets[n].Name}: {string.Join(", ", _formats.Check(deck.Cards, deck.Beside, n).Troubles)}");
    }

    [Fact]
    public void There_is_enough_to_play_with_and_to_choose_from_at_any_time()
    {
        for (var n = 0; n < cards.Calendar.Sets.Count; n++)
        {
            var (themes, tuned) = (_decks.At(n, CupDecks.Theme), _decks.At(n, CupDecks.Tuned));
            Assert.True(themes.Count >= 6 && tuned.Count >= 5, $"{n}: {themes.Count}, {tuned.Count}");
            foreach (var color in "WUBRG")
                Assert.True(themes.Concat(tuned).Any(x => x.Colors.Contains(color)), $"{n} {color}");
            for (var grade = 0; grade < 3; grade++)
                for (var day = 0; day < 40; day += 3)
                {
                    var shelf = _decks.Shelf(7, 20, day, grade, n);
                    Assert.Equal(shelf, _decks.Shelf(7, 20, day, grade, n));
                    Assert.InRange(shelf.Count, 3, 6);
                    Assert.Equal(shelf.Count, shelf.Distinct().Count());
                    // Nobody is left with nothing they could save up for.
                    Assert.True(_decks.Price(shelf[0]) <= 850, $"{n}: {_decks.Price(shelf[0])}");
                    Assert.True(grade > 0 || shelf.All(x => x.Kind == CupDecks.Theme));
                }
        }
        output.WriteLine(string.Join("; ", Enumerable.Range(0, cards.Calendar.Sets.Count).Select(n => $"{n}: {string.Join(" ", _decks.Shelf(7, 20, 8, 2, n).Select(_decks.Price))}")));
    }

    /// <summary>Each card sold where most is given for it, among twelve towns of all the lands, on the best of many days, and one a day to whoever is missing it: that is far more than anybody could do.</summary>
    [Fact]
    public void Taking_one_apart_earns_nothing_wherever_the_cards_are_sold()
    {
        int[] lands = [4, 0, 1, 2, 3, 8, 4, 0, 1, 2, 3, 0];
        var (most, printings) = (0.0, cards.Store.Printings);
        for (var n = 0; n < cards.Calendar.Sets.Count; n++)
            foreach (var deck in _decks.At(n).Where(x => _decks.First(x) == n || n % 5 == 0))
                foreach (var (seed, day) in new[] { (1, 3), (2, 10), (3, 17), (4, 23) })
                {
                    var towns = lands.Select((land, i) => (Terms: Terms.Of(seed, 18 + i, land), Place: new Place(seed, 18 + i, land, day, n))).ToList();
                    var (sum, longs) = (0, 0);
                    foreach (var x in deck.Cards.Concat(deck.Beside).Where(x => !Starters.IsFree(x.Name)))
                    {
                        var copy = new Copy(1, x.Name, printings.Of(x.Name, n), false, false, 0, false, 0, 0, default, null, null, 0, 0);
                        var best = towns.Max(t => t.Terms.Land == Terms.Green ? 0 : Terms.Gives(cards.Market.Here(t.Place, copy), x.Count >= 4 && t.Terms.Land == Terms.White || t.Terms.Taste.Likes(cards.Pool.Card(x.Name))));
                        sum += x.Count * best;
                        longs += towns.Where(t => cards.Market.Missing(t.Place) == x.Name).Sum(t => cards.Market.Longs(t.Place, copy) - best);
                    }
                    most = Math.Max(most, (double)sum / _decks.Price(deck));
                    Assert.True(sum + longs < _decks.Price(deck), $"{deck.Name}: {_decks.Price(deck)}, {sum} and {longs}");
                }
        output.WriteLine($"at the most {most:0.00} of the price");
    }

    [Fact]
    public void Buying_one_gives_its_cards_and_a_deck_that_is_ready_for_a_tournament()
    {
        var player = cards.Begin(1, 5);
        try
        {
            var shelf = _precons.Shelf(player.Id, 21, 2, 1);
            var one = shelf.Decks[0];
            Assert.Throws<RefusedException>(() => _precons.Buy(player.Id, new(one.Name, one.Price, 21, 2, 1, "a shop")));
            cards.Store.Together(w => { w.Coins(player.Id, 5000); return true; });
            Assert.Throws<RefusedException>(() => _precons.Buy(player.Id, new(one.Name, one.Price - 1, 21, 2, 1, "a shop")));
            Assert.Throws<RefusedException>(() => _precons.Buy(player.Id, new("The Deck", 10, 21, 2, 1, "a shop")));
            var before = cards.Store.Copies(player.Id).Count;
            var got = _precons.Buy(player.Id, new(one.Name, one.Price, 21, 2, 1, "a shop"));
            Assert.Equal(cards.Store.Player(player.Id).Coins, Cards.Purse + 5000 - one.Price);
            Assert.Equal(before + one.Main.Where(x => !Starters.IsFree(x.Name)).Sum(x => x.Count), cards.Store.Copies(player.Id).Count);
            var deck = cards.Game.Decks(player.Id).Single(x => x.Id == got.Deck);
            Assert.Empty(deck.Problems);
            Assert.Equal(60, deck.Main.Sum(x => x.Count));
            var by = cards.Store.Copies(player.Id).ToLookup(x => x.Name);
            Assert.True(_formats.Check(deck.Main, deck.Sideboard, 0, x => by[x].Count(c => c.Playable && !c.Stored)).Legal);
            // The receipts come to the price, and a second one gets a name of its own.
            Assert.Equal(one.Price, cards.Store.Together(w => Receipts.Of(w, player.Id, 21)).Values.Sum());
            Assert.True(got.Shelf.Decks[0].Had);
            Assert.Equal($"{one.Name} (2)", _precons.Buy(player.Id, new(one.Name, one.Price, 21, 2, 1, "a shop")).Name);
        }
        finally
        {
            cards.Store.End(player.Id);
        }
    }
}
