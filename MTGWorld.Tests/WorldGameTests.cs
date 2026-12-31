using MTGDuel.Server.Decks;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Games begun in the real database, each of them deleted again at the end of its test with all that belonged to it.</summary>
[Collection(WithCards.Name)]
public sealed class WorldGameTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    WorldGame Game => cards.Game;

    PlayerView Begin(int color = 4)
    {
        var x = cards.Begin(color, 7);
        _begun.Add(x.Id);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    static int Has(PlayerView x, string name) => x.Cards.FirstOrDefault(c => c.Name == name)?.Count ?? 0;

    [Fact]
    public void A_town_that_takes_something_at_night_is_paid_once_and_one_without_the_coins_stays_out()
    {
        var x = Begin();
        var inn = new InnModule(cards.Store, Game);
        var had = x.Coins;
        Assert.Equal(had, inn.Enter(x.Id, "Drypost", false).Player.Coins);
        Assert.Equal(had - InnModule.Toll, inn.Enter(x.Id, "Drypost", true).Player.Coins);
        cards.Store.Together(w => { w.Coins(x.Id, 1 - (had - InnModule.Toll)); return 0; });
        Assert.Throws<RefusedException>(() => inn.Enter(x.Id, "Drypost", true));
        Assert.Equal(1, Game.Now(x.Id).Coins);
    }

    [Fact]
    public void A_new_game_has_the_deck_the_random_cards_and_no_coins()
    {
        for (var color = 0; color < 5; color++)
        {
            var x = Begin(color);
            Assert.Equal(Cards.Purse, Game.Open(x.Id).Coins);
            Assert.Equal(14, x.Extras.Count);
            // The lands are free, and not counted among one's cards.
            Assert.Equal(23 + 14, x.Cards.Sum(c => c.Count));
            var deck = Assert.Single(x.Decks);
            Assert.Equal(x.DeckId, deck.Id);
            Assert.Equal(Starters.Deck(color), deck.Main);
            Assert.Empty(deck.Problems);
        }
        Assert.NotEqual(Begin().Extras, Begin().Extras);
    }

    [Fact]
    public void The_player_looks_like_one_of_four_and_may_change()
    {
        var x = Game.Begin(2, 7, null, 1);
        _begun.Add(x.Id);
        Assert.Equal(1, x.Figure);
        Assert.Equal(0, Begin().Figure);
        foreach (var figure in new[] { 0, 1, 2, 3 })
        {
            Assert.Equal(figure, Game.Dress(x.Id, figure).Figure);
            Assert.Equal(figure, Game.Open(x.Id).Figure);
        }
        Assert.Equal(0, Game.Dress(x.Id, 4).Figure);
        Assert.Equal(0, Game.Dress(x.Id, -1).Figure);
    }

    [Fact]
    public void Opening_a_game_tells_how_the_latest_duel_went_and_with_whom()
    {
        var x = Begin();
        Assert.Null(Game.Open(x.Id).Last);
        int Play(string rival, string place, bool won)
        {
            var ante = cards.Store.Stake(x.Id, rival, "Grizzly Bears", "Air Elemental", null, new Staked([], null, null, null, "somebody", 1, place));
            Assert.True(cards.Store.Settle(x.Id, ante, won));
            return ante;
        }
        var first = Play("Air Elemental", "keep/3", true);
        Assert.Equal(new LastDuel(first, "keep/3", true, "Air Elemental", "somebody"), Game.Open(x.Id).Last);
        // A guardian is known by the key of theirs, whatever the place was called.
        var second = Play(Guardians.Prefix + "oswin", null, false);
        Assert.Equal(("guardian/oswin", false, second), (Game.Open(x.Id).Last.Post, Game.Open(x.Id).Last.Won, Game.Open(x.Id).Last.Id));
        Assert.Null(Game.Now(x.Id).Last);
    }

    [Fact]
    public void Buying_moves_the_card_and_the_coins_and_selling_it_back_loses_half()
    {
        var x = Begin();
        var shop = Game.Shop(x.Id, 3, 0);
        var card = shop.Cards.Where(c => c.Price is > 1 and <= Cards.Purse && Has(x, c.Name) == 0).MaxBy(c => c.Count);
        var bought = Game.Buy(x.Id, 3, new Deal(card.Name, 1, card.Price));
        Assert.Equal(Cards.Purse - card.Price, bought.Player.Coins);
        Assert.Equal(1, Has(bought.Player, card.Name));
        Assert.Equal(card.Count - 1, bought.Shop.Cards.FirstOrDefault(c => c.Name == card.Name)?.Count ?? 0);
        var sold = Game.Sell(x.Id, 3, new Deal(card.Name, 1, card.Price / 2));
        Assert.Equal(Cards.Purse - card.Price + card.Price / 2, sold.Player.Coins);
        Assert.Equal(0, Has(sold.Player, card.Name));
        Assert.Equal(card.Count, sold.Shop.Cards.Single(c => c.Name == card.Name).Count);
    }

    [Fact]
    public void A_shop_keeps_what_it_laid_out_for_this_player()
    {
        var x = Begin();
        var first = Game.Shop(x.Id, 5, 1).Cards;
        Assert.Equal(first.OrderBy(c => c.Name), Game.Shop(x.Id, 5, 1).Cards.OrderBy(c => c.Name));
        Assert.NotEqual(first.Select(c => c.Name).Order(), Game.Shop(x.Id, 6, 1).Cards.Select(c => c.Name).Order());
        // After its time it has others.
        var (later, _) = cards.Store.Shop(x.Id, 5, 1, TimeSpan.Zero, () => cards.Market.Stock(new Random(1), 1, 0, cards.Store.Printings));
        Assert.NotEqual(first.Select(c => c.Name).Order(), later.Select(c => c.Name).Order());
    }

    [Fact]
    public void Nothing_is_had_for_less_than_it_costs_or_sold_that_isnt_there()
    {
        var x = Begin();
        var card = Game.Shop(x.Id, 3, 0).Cards[0];
        Assert.Throws<RefusedException>(() => Game.Buy(x.Id, 3, new Deal(card.Name, 1, card.Price - 1)));
        Assert.Throws<RefusedException>(() => Game.Buy(x.Id, 3, new Deal("Black Lotus", 1, cards.Market.Of("Black Lotus").Price)));
        Assert.Throws<RefusedException>(() => Game.Buy(x.Id, 4, new Deal(card.Name, 1, card.Price)));
        Assert.Throws<RefusedException>(() => Game.Sell(x.Id, 3, new Deal("Black Lotus", 1, cards.Market.Of("Black Lotus").Price / 2)));
        // What the deck needs stays.
        Assert.Contains("deck", Assert.Throws<RefusedException>(() => Game.Sell(x.Id, 3, new Deal("Craw Wurm", Has(x, "Craw Wurm") - 1, 5))).Message);
        // Selling below nothing, or a negative number, would make cards.
        Assert.Throws<RefusedException>(() => Game.Sell(x.Id, 3, new Deal("Craw Wurm", -1, cards.Market.Of("Craw Wurm").Price / 2)));
        var now = Game.Open(x.Id);
        Assert.Equal(x.Coins, now.Coins);
        Assert.Equal(x.Cards.Select(c => (c.Name, c.Count)).Order(), now.Cards.Select(c => (c.Name, c.Count)).Order());
    }

    [Fact]
    public void Coins_run_out()
    {
        var x = Begin();
        Game.Shop(x.Id, 3, 1);
        while (Game.Shop(x.Id, 3, 1).Cards.Where(c => c.Price <= Game.Open(x.Id).Coins).MaxBy(c => c.Price) is { } card)
            Game.Buy(x.Id, 3, new Deal(card.Name, 1, card.Price));
        var left = Game.Shop(x.Id, 3, 1).Cards;
        if (left.Count == 0)
            return;
        Assert.Contains("coins", Assert.Throws<RefusedException>(() => Game.Buy(x.Id, 3, new Deal(left[0].Name, 1, left[0].Price))).Message);
        Assert.True(Game.Open(x.Id).Coins >= 0);
    }

    [Fact]
    public void Twenty_hands_on_one_card_get_it_once()
    {
        var x = Begin();
        Game.Grant(x.Id);
        var card = Game.Shop(x.Id, 3, 0).Cards.First(c => c.Count == 1 && Has(x, c.Name) == 0);
        var got = 0;
        Parallel.For(0, 20, _ => { try { Game.Buy(x.Id, 3, new Deal(card.Name, 1, card.Price)); Interlocked.Increment(ref got); } catch (RefusedException) { } });
        Assert.Equal(1, got);
        var now = Game.Open(x.Id);
        Assert.Equal((1, x.Coins + 500 - card.Price), (Has(now, card.Name), now.Coins));
    }

    [Fact]
    public void The_collectors_case_is_locked_until_ones_own_cards_are_worth_showing()
    {
        var x = Begin();
        var shop = Game.Shop(x.Id, 9, 2);
        Assert.Equal((Market.Grades[2].Worth, 0), (shop.Needs, shop.Cards.Count));
        cards.Store.Find(x.Id, null, new NewCopy("Black Lotus", "found"), 0);
        shop = Game.Shop(x.Id, 9, 2);
        Assert.Null(shop.Needs);
        Assert.Equal(21, shop.Cards.Count);
    }

    [Fact]
    public void A_chest_is_emptied_once()
    {
        var x = Begin();
        var found = Game.Find(x.Id, new Found(2, "chest/3/6"));
        Assert.Equal(2, cards.Market.Of(found.Card).Rarity);
        Assert.Equal((x.Coins + found.Coins, 1), (found.Player.Coins, Has(found.Player, found.Card) - Has(x, found.Card)));
        Assert.Equal("found", cards.Store.Copies(x.Id).Single(c => c.Id == found.Copy).How);
        var again = Game.Find(x.Id, new Found(2, "chest/3/6"));
        Assert.Equal((null, 0, found.Player.Coins), (again.Card, again.Coins, again.Player.Coins));
        // A courier is another matter: there is always another.
        Assert.NotNull(Game.Find(x.Id, new Found(0, null)).Card);
        Assert.NotNull(Game.Find(x.Id, new Found(0, null)).Card);
    }

    [Fact]
    public void Decks_are_saved_renamed_carried_and_say_what_the_player_lacks()
    {
        var x = Begin();
        var saved = (DeckView)Game.Save(x.Id, null, new DeckBody("Bolts", [new DeckEntry("Lightning Bolt", 4), new DeckEntry("Mountain", 16), new DeckEntry("Craw Wurm", 3)], [new DeckEntry("Craw Wurm", 1)], "for later"));
        Assert.Equal(2, saved.Problems.Count(p => p.Contains("and you have")));
        Assert.DoesNotContain(saved.Problems, p => p.Contains("Mountain"));
        Assert.Throws<RefusedException>(() => Game.Save(x.Id, null, new DeckBody("Bolts", [], [], "")));
        var renamed = (DeckView)Game.Save(x.Id, saved.Id, new DeckBody("Wurms", [new DeckEntry("Craw Wurm", 2)], [], ""));
        Assert.Equal((saved.Id, "Wurms", 0), (renamed.Id, renamed.Name, renamed.Problems.Count));
        Assert.True(cards.Store.Carry(x.Id, saved.Id));
        Assert.Equal(saved.Id, Game.Open(x.Id).DeckId);
        Assert.True(cards.Store.Discard(x.Id, saved.Id));
        Assert.Null(Game.Open(x.Id).DeckId);
        // Another player's deck is none of theirs.
        var other = Begin();
        Assert.False(cards.Store.Carry(other.Id, x.Decks[0].Id));
        Assert.False(cards.Store.Discard(other.Id, x.Decks[0].Id));
        Assert.Throws<RefusedException>(() => Game.Save(other.Id, x.Decks[0].Id, new DeckBody("Mine now", [], [], "")));
    }
}
