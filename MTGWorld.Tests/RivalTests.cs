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
        Assert.Equal(30, Rivals.All.Count);
        Assert.Equal(30, Rivals.All.Select(x => x.DeckName).Distinct().Count());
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
    public void A_deck_of_a_color_keeps_to_it()
    {
        for (var i = 0; i < 30; i++)
            foreach (var card in Rivals.All[i].Deck)
                Assert.True(cards.Pool.Card(card.Name).Colors.All(c => i < 25 && $"{c}" == $"{"WUBRG"[i / 5]}"), $"{Rivals.All[i].Name}: {card.Name}");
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
        Assert.Null(Ante.Draw(chance, []));
    }

    [Fact]
    public void The_winner_of_a_duel_takes_the_card_the_other_staked_and_only_once()
    {
        var x = cards.Game.Begin(4, 7);
        try
        {
            int Has(string name) => cards.Game.Open(x.Id).Cards.FirstOrDefault(c => c.Name == name)?.Count ?? 0;
            var ante = cards.Game.Stake(x.Id, "Sengir Vampire");
            Assert.Contains(ante.Yours, x.Decks[0].Main.Select(c => c.Name));
            Assert.Contains(ante.Theirs, Rivals.Of("Sengir Vampire").Deck.Select(c => c.Name));
            var (mine, theirs) = (Has(ante.Yours), Has(ante.Theirs));
            // Being asked to play costs nothing.
            Assert.Equal(x.Cards.OrderBy(c => c.Name), cards.Game.Open(x.Id).Cards.OrderBy(c => c.Name));
            Assert.True(cards.Store.Settle(x.Id, ante.Id, true));
            Assert.False(cards.Store.Settle(x.Id, ante.Id, true));
            Assert.False(cards.Store.Settle(x.Id, ante.Id, false));
            Assert.Equal((mine, theirs + 1), (Has(ante.Yours), Has(ante.Theirs)));
            var second = cards.Game.Stake(x.Id, "Juggernaut");
            mine = Has(second.Yours);
            Assert.False(cards.Store.Settle(x.Id + 1_000_000, second.Id, false));
            Assert.True(cards.Store.Settle(x.Id, second.Id, false));
            Assert.Equal(mine - 1, Has(second.Yours));
            // The deck is a card short now, and says so.
            Assert.NotEmpty(cards.Game.Open(x.Id).Decks[0].Problems);
            Assert.Throws<RefusedException>(() => cards.Game.Stake(x.Id, "Nobody"));
            cards.Store.Discard(x.Id, x.Decks[0].Id);
            Assert.Null(cards.Game.Stake(x.Id, "Juggernaut").Yours);
        }
        finally
        {
            cards.Store.End(x.Id);
        }
    }
}
