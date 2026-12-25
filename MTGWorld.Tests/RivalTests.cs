using MTGDuel.Server.Decks;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class RivalTests(Cards cards)
{
    [Fact]
    public void Every_mob_plays_forty_cards_it_may_and_its_own_among_them()
    {
        Assert.True(Rivals.All.Count >= 60);
        Assert.Equal(Rivals.All.Count, Rivals.All.Select(x => x.DeckName).Distinct().Count());
        foreach (var x in Rivals.All)
        {
            Assert.Empty(cards.Pool.Problems(x.Deck, []));
            Assert.Equal(40, x.Deck.Sum(c => c.Count));
            // Twice at least, or it would seldom be seen.
            Assert.True(x.Deck.Single(c => c.Name == x.Name).Count >= 2, x.Name);
            // What it stakes the player may win, and must be able to have.
            Assert.All(x.Deck.Where(c => !Starters.IsFree(c.Name)), c => Assert.True(cards.Market.Of(c.Name) is { Price: > 0, Joke: false }, $"{x.Name}: {c.Name}"));
        }
    }

    [Fact]
    public void A_deck_keeps_to_the_colors_of_its_own_card()
    {
        foreach (var x in Rivals.All)
        {
            var own = cards.Pool.Card(x.Name).Identity;
            foreach (var card in x.Deck)
                Assert.True(cards.Pool.Card(card.Name).Colors.All(c => own.Contains(c)), $"{x.Name}: {card.Name}");
        }
    }

    [Fact]
    public void Each_copy_of_a_card_is_as_likely_to_be_staked_and_lands_never_are()
    {
        var chance = new Random(5);
        List<DeckEntry> deck = [new("Forest", 17), new("Giant Growth", 3), new("Craw Wurm", 1)];
        var drawn = Enumerable.Range(0, 4000).Select(_ => Ante.Draw(chance, deck)).CountBy(x => x).ToDictionary();
        Assert.Equal(2, drawn.Count);
        Assert.InRange(drawn["Giant Growth"], 2850, 3150);
        Assert.Equal("Forest", Ante.Draw(chance, [new("Forest", 40)]));
        Assert.Equal("Giant Growth", Ante.Draw(chance, [new("Snow-Covered Forest", 39), new("Giant Growth", 1)]));
        Assert.Null(Ante.Draw(chance, []));
    }
}
