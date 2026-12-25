using MTGDuel.Server.Decks;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class WaylayerTests(Cards cards)
{
    [Fact]
    public void One_guards_and_one_lies_in_wait_in_each_land_and_all_play_cards_that_are_out()
    {
        Assert.Equal((9, 9, 4), (Waylayers.Guards.Count, Waylayers.Ambushers.Count, Waylayers.Couriers.Count));
        Assert.Equal(Waylayers.All.Count + Rivals.All.Count, Waylayers.All.Select(x => x.Name).Concat(Rivals.All.Select(x => x.Name)).Distinct().Count());
        Assert.Equal(Waylayers.All.Count + Rivals.All.Count, Waylayers.All.Select(x => x.DeckName).Concat(Rivals.All.Select(x => x.DeckName)).Distinct().Count());
        List<string> wrong = [];
        foreach (var x in Waylayers.All)
        {
            Assert.Equal(x.Changes.Order(), x.Changes);
            foreach (var released in x.Changes.Prepend(0))
            {
                var deck = x.At(released).Deck;
                wrong.AddRange(cards.Pool.Problems(deck, []).Select(p => $"{x.Name} at {released}: {p}"));
                if (deck.Sum(c => c.Count) != 40)
                    wrong.Add($"{x.Name} at {released}: {deck.Sum(c => c.Count)} cards");
                wrong.AddRange(deck.Where(c => !Starters.IsFree(c.Name) && !(cards.Calendar.IsOut(c.Name, released) && cards.Market.Of(c.Name) is { Price: > 0, Joke: false })).Select(c => $"{x.Name} at {released}: {c.Name}"));
            }
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void A_deck_changes_as_the_sets_come_out_and_the_joke_stays()
    {
        var goose = Waylayers.Of("Honking Warden");
        int Count(int released, string card) => goose.At(released).Deck.FirstOrDefault(x => x.Name == card)?.Count ?? 0;
        Assert.Equal((4, 0, 0, 4), (Count(0, "Mesa Pegasus"), Count(0, "Suntail Hawk"), Count(29, "Mesa Pegasus"), Count(29, "Suntail Hawk")));
        Assert.Same(goose.At(0), goose.At(5));
        Assert.All(Enumerable.Range(0, 30), x => Assert.Equal("None Shall Pass", goose.At(x).DeckName));
        Assert.Null(Waylayers.Of("Craw Wurm"));
        Assert.Null(Waylayers.Of(null));
    }
}
