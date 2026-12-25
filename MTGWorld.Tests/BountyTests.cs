using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server.Cards;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class BountyTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    BountyModule Bounties => cards.Services.GetRequiredService<BountyModule>();
    PayModule Pay => cards.Services.GetRequiredService<PayModule>();
    BountyBoards Boards => Bounties.Boards;
    static readonly HashSet<string> None = [];

    int Begin(int color = 4)
    {
        var x = cards.Game.Begin(color, 7);
        _begun.Add(x.Id);
        return x.Id;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    BountiesView Mine(int player) => (BountiesView)Bounties.View(player);
    PayView Paid(int player) => (PayView)Pay.View(player);
    int Coins(int player) => cards.Store.Player(player).Coins;
    static IEnumerable<(string Name, int Id, string How, string From)> Copies(PlayerView x) => x.Cards.SelectMany(p => p.Copies.Select(c => (p.Name, c.Id, c.How, c.From)));

    /// <summary>Hangs a bounty of our own choosing in a town, as chance would have it at some time.</summary>
    string Hang(int player, int town, Bounty bounty, BountyPrize prize = null)
    {
        Bounties.Board(player, town, 0, 0);
        var posted = new Posted(bounty.Id, bounty, prize ?? new BountyPrize(bounty.Reward.Coins));
        cards.Store.Together(w => w.Execute("update WorldBountyBoard set Offers = @json where PlayerId = @player and Town = @town", new { player, town, json = System.Text.Json.JsonSerializer.Serialize(new[] { posted }, WorldStore.Json) }));
        return posted.Key;
    }

    static Bounty Written(string id) => BountyBook.Book.Written.Single(x => x.Id == id);
    static Bounty First(string kind) => BountyBook.Book.Written.First(x => x.Kind == kind);

    HeldView Take(int player, Bounty bounty, BountyPrize prize = null, int town = 3)
    {
        var key = Hang(player, town, bounty, prize);
        Bounties.Take(player, new TakeBounty(town, "Elmstead", 0, key));
        return Mine(player).Held.Single(x => x.Key == key);
    }

    void Duel(int player, Challenge with, bool? won)
    {
        var x = cards.Store.Met(player, with);
        var ante = cards.Store.Stake(player, x.Rival, "Forest", "Forest", Guid.NewGuid().ToString("N")[..12], new Staked([], null, null, null, x.Foe, x.Strength, x.Place, Kind: x.Kind, Key: x.Key));
        if (won is { } so)
            Assert.True(cards.Store.Settle(player, ante, so));
        else
            cards.Store.Draw(player, ante, null);
    }

    [Fact]
    public void The_written_ones_have_come_over_whole()
    {
        var book = BountyBook.Book;
        Assert.Equal((30, 20, 14), (book.Written.Count(x => x.Kind == "hunt"), book.Written.Count(x => x.Kind == "fetch"), book.Written.Count(x => x.Kind == "collect")));
        Assert.All(book.Written, x => Assert.True(x is { Notice: not null, Thanks: not null, Reward.Coins: > 0 }));
        foreach (var x in book.Creatures)
            Assert.NotNull(Rivals.Of(x.Name));
        Assert.All(book.Written.Where(x => x.Kind == "hunt"), x => Assert.True(book.Of(x.Creature) is { } c && c.From <= x.From));
    }

    [Fact]
    public void A_board_has_one_of_each_kind_and_nothing_of_what_is_not_out()
    {
        for (var n = 0; n < 300; n++)
        {
            var (land, released) = (n % 9, n % 3 == 0 ? 0 : n % 21);
            var offers = Boards.Draw(new Random(n), land, released, None, None);
            Assert.Equal(["hunt", "fetch", "collect"], offers.Select(x => x.Bounty.Kind));
            foreach (var (key, x, prize) in offers)
            {
                Assert.True(x.From <= released, x.Name);
                Assert.DoesNotContain("{", $"{x.Name}{x.Title}{x.Notice}{x.Greet}{x.Beaten}{x.Found}{x.Thanks}");
                Assert.True(prize.Coins > 0);
                Assert.True(prize.Card is null || cards.Calendar.IsOut(prize.Card, released), prize.Card);
                Assert.Equal(x.Reward.Card is null, prize.Card is null);
                if (x.Kind == "hunt")
                {
                    var creature = BountyBook.Book.Of(x.Creature);
                    Assert.True(creature.From <= released);
                    if (land < 5)
                        Assert.Contains(land, creature.Home);
                }
            }
        }
    }

    [Fact]
    public void When_the_written_ones_run_out_others_are_made_up()
    {
        var all = BountyBook.Book.Written.Select(x => x.Id).ToHashSet();
        var offers = Enumerable.Range(0, 60).SelectMany(n => Boards.Draw(new Random(n), 2, 5, all, all)).ToList();
        Assert.Equal(180, offers.Count);
        Assert.Equal(180, offers.Select(x => x.Key).Distinct().Count());
        Assert.All(offers, x => Assert.StartsWith("made-", x.Bounty.Id));
        Assert.True(offers.Where(x => x.Bounty.Kind == "hunt").Select(x => x.Bounty.Name + x.Bounty.Creature).Distinct().Count() > 30);
        // Nobody has lost anything twice who hasn't lost it once.
        Assert.Equal(["hunt", "collect"], Boards.Draw(new Random(1), 2, 5, all, None).Select(x => x.Bounty.Kind));
    }

    [Fact]
    public void Every_collection_can_be_filled_with_cards_that_are_out()
    {
        var made = BountyBook.Book.MadeCollections.SelectMany(x => x.Wants.AnyColor ? "WUBRG".Select(c => (x.Name, From: 0, Wants: Rule(x.Wants, c.ToString()))) : [(x.Name, 0, Rule(x.Wants, null))]);
        foreach (var (name, from, wants) in BountyBook.Book.Written.Where(x => x.Kind == "collect").Select(x => (x.Name, x.From, x.Wants)).Concat(made))
        {
            var fits = cards.Market.Values.Where(x => cards.Calendar.IsOut(x.Name, from)).Count(x => Boards.Fits(wants, new Copy(1, x.Name, null, false, false, 0, false, 0, 0, default, "shop", null, 0, 0)));
            Assert.True(fits >= (wants.Different ? wants.Count : 1), $"{name}: {fits}");
        }
        static Wants Rule(MadeWants x, string color) => new(x.Count, Color: color, Type: x.Type, Rarity: x.Rarity, Different: x.Different);
    }

    [Fact]
    public void A_board_is_the_same_all_day_and_another_the_next()
    {
        var player = Begin();
        var board = Bounties.Board(player, 3, 5, 2);
        Assert.Equal(3, board.Offers.Count);
        string Keys(BoardView x) => string.Join(" ", x.Offers.Select(o => o.Key));
        Assert.Equal(Keys(board), Keys(Bounties.Board(player, 3, 5, 2)));
        // The day before is over.
        Assert.Equal(Keys(board), Keys(Bounties.Board(player, 3, 4, 2)));
        var other = Bounties.Board(player, 8, 5, 2);
        Assert.Empty(board.Offers.Select(x => x.Key).Intersect(other.Offers.Select(x => x.Key)));
        var next = Bounties.Board(player, 3, 6, 2);
        Assert.Empty(board.Offers.Select(x => x.Key).Intersect(next.Offers.Select(x => x.Key)));
    }

    [Fact]
    public void Three_are_held_at_most_and_each_is_taken_once()
    {
        var player = Begin();
        foreach (var x in Bounties.Board(player, 3, 1, 2).Offers)
            Bounties.Take(player, new TakeBounty(3, "Elmstead", 2, x.Key));
        Assert.Empty(Bounties.Board(player, 3, 1, 2).Offers);
        Assert.Equal(3, Mine(player).Held.Count);
        var more = Bounties.Board(player, 4, 1, 2).Offers[0].Key;
        Assert.Throws<RefusedException>(() => Bounties.Take(player, new TakeBounty(4, "Thornby", 2, more)));
        Bounties.Drop(player, Mine(player).Held[0].Id);
        Bounties.Take(player, new TakeBounty(4, "Thornby", 2, more));
        Assert.Throws<RefusedException>(() => Bounties.Take(player, new TakeBounty(4, "Thornby", 2, more)));
        Assert.Throws<RefusedException>(() => Bounties.Take(player, new TakeBounty(4, "Thornby", 2, "no-such")));
        Assert.Equal(3, Mine(player).Held.Count);
        Assert.Throws<RefusedException>(() => Bounties.Board(-1, 3, 1, 2));
    }

    [Fact]
    public void A_hunt_is_done_when_its_creature_is_beaten_and_is_paid_once()
    {
        var player = Begin();
        var bounty = First("hunt");
        var held = Take(player, bounty, new BountyPrize(50, "Shivan Dragon", "lea", Pack: "lea"));
        Assert.Throws<RefusedException>(() => Bounties.Hand(player, held.Id, null));
        Assert.Throws<RefusedException>(() => Bounties.Found(player, held.Id));

        // Whatever the page says it is, it is what is written of it.
        var with = cards.Store.Met(player, new Challenge("bounty/" + held.Id, "Nobody", 1, 1, "guardian", -5, Place: "road"));
        Assert.Equal((bounty.Creature, $"{bounty.Name}, {bounty.Title}", bounty.Strength, "road", "road"), (with.Rival, with.Foe, with.Strength, with.Kind, with.Place));
        Assert.Equal(bounty.Name, MTGWorld.Server.Duels.Called(with.Foe));
        Assert.True(with.More > 0);

        var hunted = new Challenge("bounty/" + held.Id, null, 1, 1);
        Duel(player, hunted, false);
        Duel(player, hunted, null);
        // Beating another of its kind is not beating it.
        Duel(player, new Challenge(bounty.Creature, null, 1, 10), true);
        Assert.False(Mine(player).Held.Single().Ready);
        Duel(player, hunted, true);
        Assert.True(Mine(player).Held.Single().Ready);
        Assert.Throws<RefusedException>(() => cards.Store.Met(player, hunted));

        var before = Coins(player);
        var now = Bounties.Hand(player, held.Id, null);
        Assert.Equal(before + 50, now.Coins);
        Assert.Contains(Copies(now), x => x is { Name: "Shivan Dragon", How: "bounty" } && x.From == bounty.Giver);
        Assert.Equal(1, cards.Store.Together(w => w.Scalar<int>("select count(*) from WorldPack where PlayerId = @player and Source = 'bounty'", new { player })));
        Assert.Empty(Mine(player).Held);
        Assert.Equal(1, Mine(player).Done);
        Assert.Throws<RefusedException>(() => Bounties.Hand(player, held.Id, null));
        Assert.DoesNotContain(Bounties.Board(player, 3, 0, 0).Offers, x => x.Key == bounty.Id);
    }

    [Fact]
    public void Another_players_bounty_is_none_of_ones_business()
    {
        var (player, other) = (Begin(), Begin(1));
        var held = Take(player, First("fetch"));
        Assert.Throws<RefusedException>(() => Bounties.Found(other, held.Id));
        Assert.Throws<RefusedException>(() => Bounties.Drop(other, held.Id));
        Bounties.Found(player, held.Id);
        Assert.Throws<RefusedException>(() => Bounties.Hand(other, held.Id, null));
        var before = Coins(player);
        Assert.Equal(before + held.Prize.Coins, Bounties.Hand(player, held.Id, null).Coins);
    }

    [Fact]
    public void A_collection_takes_just_the_cards_that_were_handed_over()
    {
        var player = Begin();
        // The beginner's own cards out of the way.
        cards.Store.Together(w => { foreach (var x in w.Copies(player)) w.Take(player, x.Id, "lost"); });
        var held = Take(player, First("collect") with { Id = "test", Wants = new Wants(2, Color: "R", Type: "Creature", Different: true) });
        Assert.False(held.Ready);
        int Give(string name, bool fake = false) => cards.Store.Together(w => w.Gain(player, new NewCopy(name, "found", Fake: fake)));
        var (ogre, twin, fake, bear) = (Give("Gray Ogre"), Give("Gray Ogre"), Give("Hill Giant", true), Give("Grizzly Bears"));
        Assert.False(Mine(player).Held.Single().Ready);
        var giant = Give("Hill Giant");
        held = Mine(player).Held.Single();
        Assert.True(held.Ready);
        Assert.Equal([ogre, twin, giant], held.Fits.Order());
        foreach (var wrong in new int[][] { [], [ogre], [ogre, twin], [ogre, bear], [ogre, fake], [ogre, ogre], [ogre, twin, giant], [ogre, -4] })
            Assert.Throws<RefusedException>(() => Bounties.Hand(player, held.Id, new HandOver(wrong)));
        Assert.Single(Mine(player).Held);
        var now = Bounties.Hand(player, held.Id, new HandOver([twin, giant]));
        Assert.Contains(Copies(now), x => x.Id == ogre);
        Assert.DoesNotContain(Copies(now), x => x.Id == twin || x.Id == giant);
    }

    [Fact]
    public void A_collection_leaves_the_player_the_cards_their_deck_needs()
    {
        var player = Begin();
        var needed = cards.Game.Open(player).Decks[0].Main.First(c => !Starters.IsFree(c.Name));
        var held = Take(player, First("collect") with { Id = "test", Wants = new Wants(1, Card: needed.Name) });
        List<int> Have() => [.. cards.Store.Copies(player).Where(c => c.Name == needed.Name).Select(c => c.Id)];
        foreach (var x in Have().Skip(needed.Count))
            cards.Store.Together(w => w.Take(player, x, "lost"));
        Assert.Contains("deck needs", Assert.Throws<RefusedException>(() => Bounties.Hand(player, held.Id, new HandOver([Have()[0]]))).Message);
        var spare = cards.Store.Together(w => w.Gain(player, new NewCopy(needed.Name, "found")));
        Bounties.Hand(player, held.Id, new HandOver([spare]));
        Assert.Equal(needed.Count, Have().Count);
    }

    [Fact]
    public void Cards_that_are_sought_are_paid_for_by_their_worth_and_better_than_in_any_store()
    {
        var player = Begin();
        var bounty = First("collect") with { Id = "test", Wants = new Wants(4, Card: "Lightning Bolt") };
        // As they were posted before: so many coins, whatever the cards were worth.
        var held = Take(player, bounty, new BountyPrize(30));
        Assert.Equal(BountyBoards.Share, held.Prize.Share);
        var bolts = cards.Store.Together(w => Enumerable.Range(0, 4).Select(n => w.Gain(player, new NewCopy("Lightning Bolt", "found", Wear: n * 20))).ToList());
        var worth = cards.Store.Together(w => w.Copies(player).Where(x => bolts.Contains(x.Id)).Sum(cards.Market.Worth));
        var before = Coins(player);
        Bounties.Hand(player, held.Id, new HandOver(bolts));
        Assert.Equal(before + 30 + worth * BountyBoards.Share / 100, Coins(player));
        // Better than a keeper who is after them pays, and no reason to buy them for it.
        Assert.InRange(BountyBoards.Share, Terms.Best + 1, Terms.Least - 1);
        Assert.All(BountyBook.Book.Written.Where(x => x.Kind == "collect").Select(x => x.Reward.Coins).Concat(BountyBook.Book.MadeCollections.Select(x => x.Coins)), x => Assert.InRange(x, 15, 45));
    }

    [Fact]
    public void Cards_are_told_apart_by_painter_and_by_kind()
    {
        Copy Of(string name) => new(1, name, null, false, false, 0, false, 0, 0, default, "shop", null, 0, 0);
        Assert.True(Boards.Fits(Written("guest-room").Wants, Of("Hurloon Minotaur")));
        Assert.False(Boards.Fits(Written("guest-room").Wants, Of("Serra Angel")));
        Assert.False(Boards.Fits(new Wants(1, Type: "Creature"), Of("Hurloon Minotaur") with { Stored = true }));
        Assert.True(Boards.Fits(new Wants(1, Subtype: "Minotaur"), Of("Hurloon Minotaur")));
        Assert.False(Boards.Fits(new Wants(1, NameHas: "tower"), Of("Hurloon Minotaur")));
    }

    [Fact]
    public void A_duel_won_is_paid_by_strength_and_the_first_over_a_kind_with_a_pick()
    {
        var player = Begin();
        var before = Coins(player);
        // The page may say what it likes of how strong the creature was.
        Duel(player, new Challenge("Serra Angel", null, 1, 25), false);
        Assert.Equal(before, Coins(player));
        Duel(player, new Challenge("Serra Angel", null, 1, 25), true);
        Assert.Equal(before + PayModule.For(5, true), Coins(player));
        Duel(player, new Challenge("Serra Angel", null, 1, 25), true);
        Assert.Equal(before + PayModule.For(5, true) + PayModule.For(5, false), Coins(player));
        Duel(player, new Challenge("Serra Angel", null, 1, 25, Balance.Guardian), true);
        Duel(player, new Challenge("Serra Angel", null, 1, 25), null);
        Assert.Equal(before + PayModule.For(5, true) + PayModule.For(5, false), Coins(player));

        var pay = Paid(player);
        Assert.Equal([3, 1, 1], pay.Fared["Serra Angel"]);
        Assert.Equal(("Serra Angel", PayModule.For(5, false), false), (pay.Last.Creature, pay.Last.Coins, pay.Last.First));
        var pick = Assert.Single(pay.Picks);
        Assert.Equal(PayModule.Choice, pick.Cards.Select(x => x.Name).Distinct().Count());
        Assert.Throws<RefusedException>(() => Pay.Pick(player, pick.Id, "Black Lotus of Doom"));
        var now = Pay.Pick(player, pick.Id, pick.Cards[1].Name);
        Assert.Contains(Copies(now), x => x.Name == pick.Cards[1].Name && x.How == "won");
        Assert.Throws<RefusedException>(() => Pay.Pick(player, pick.Id, pick.Cards[0].Name));
        Assert.Empty(Paid(player).Picks);
    }

    [Fact]
    public void Every_creature_of_the_first_set_has_three_cards_to_pick_from()
    {
        foreach (var x in BountyBook.Book.Creatures)
        {
            var offer = Pay.Offer(new Random(3), Rivals.Of(x.Name), x.From);
            Assert.Equal(PayModule.Choice, offer.Count);
            var best = Rivals.Of(x.Name).Deck.Where(c => !Starters.IsFree(c.Name) && cards.Calendar.IsOut(c.Name, x.From) && cards.Market.Of(c.Name) is { Price: < Market.Precious }).Select(c => cards.Market.Of(c.Name).Strength).OrderDescending().Take(PayModule.Best).ToList();
            Assert.True(best.Count == 0 || offer.Any(c => cards.Market.Of(c.Name).Strength >= best[^1]), x.Name);
            Assert.All(offer, c => Assert.True(cards.Calendar.IsOut(c.Name, x.From) && !Starters.IsFree(c.Name)));
        }
        var strong = Enumerable.Range(1, 5).Select(x => PayModule.For(x, false)).ToList();
        Assert.Equal((18, 80), (strong[0], strong[4]));
        Assert.Equal(strong.Order(), strong);
    }
}
