using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Boards by what goes on in the player's world: the page drafts the notices, and the server hangs them up and says what they pay.</summary>
[Collection(WithCards.Name)]
public sealed class CauseTests(Cards cards) : IDisposable
{
    const string Text = "Something came of something, on the road by the town, and somebody ought to see to it before the week is out.";
    static readonly HashSet<string> None = [];
    readonly int _player = cards.Game.Begin(4, 7).Id;
    BountyModule Bounties => cards.Services.GetRequiredService<BountyModule>();
    BountyBoards Boards => Bounties.Boards;
    public void Dispose() => Assert.True(cards.Store.End(_player));

    static Bounty Some(string kind, string cause) => new()
    {
        Kind = kind, Cause = cause, Soul = "3/street/1", Giver = "Alda, baker", Name = "Percival", Notice = Text, Thanks = "Thank you!", Step = 1, At = kind == "collect" ? null : "way/3/4", Place = kind == "collect" ? null : "By the road from Elmstead to Mossglen",
    };
    static Notice Hunt(string cause, bool strong = true, string creature = "Grizzly Bears", string mark = "plain") =>
        new($"hunt/{cause}", strong, Some("hunt", cause) with { Creature = creature, Mark = mark, Title = "the Cousin", Greet = "Oh, it's you.", Beaten = "It was me.", Strength = 5, Reward = new(9999, "rare") });
    static Notice Fetch(string cause, bool strong = true, string where = "open") =>
        new($"fetch/{cause}", strong, Some("fetch", cause) with { Look = "A hat", Joke = "Worn once.", Found = "There it is.", Where = where, Picture = JsonDocument.Parse("{}").RootElement });
    static Notice Collect(string cause, bool strong = true, string deckOf = null, Wants wants = null) =>
        new($"collect/{cause}", strong, Some("collect", cause) with { Wants = wants ?? new Wants(2), Notice = deckOf is null ? Text : Text + " Two of {card}, please." }, deckOf);

    [Fact]
    public void What_it_pays_and_how_strong_a_creature_is_are_not_for_the_page_to_say()
    {
        var bear = Boards.Post(new Random(1), Hunt("lost/x"), 0);
        Assert.Equal((1, 35, null), (bear.Bounty.Strength, bear.Prize.Coins, bear.Prize.Card));
        Assert.Equal(2, Boards.Post(new Random(1), Hunt("lost/x", mark: "giant"), 0).Bounty.Strength);
        Assert.Equal(160, Boards.Post(new Random(1), Hunt("lost/x", creature: "Shivan Dragon"), 0).Prize.Coins);
        var hat = Boards.Post(new Random(1), Fetch("sight/3"), 0);
        Assert.Equal((75, null), (hat.Prize.Coins, hat.Prize.Card));
        var cards_ = Boards.Post(new Random(1), Collect("set/3"), 3);
        Assert.Equal((15, BountyBoards.Share), (cards_.Prize.Coins, cards_.Prize.Share));
    }

    [Fact]
    public void What_will_not_do_is_not_hung_up()
    {
        Assert.Null(Boards.Post(new Random(1), Hunt("a", creature: "Juzám Djinn"), 0));
        Assert.Null(Boards.Post(new Random(1), Hunt("a", creature: "Nobody"), 0));
        Assert.Null(Boards.Post(new Random(1), Hunt("a", mark: "crown"), 0));
        Assert.Null(Boards.Post(new Random(1), Fetch("a", where: "the moon"), 0));
        Assert.Null(Boards.Post(new Random(1), Collect("a", wants: new Wants(40)), 0));
        Assert.Null(Boards.Post(new Random(1), Collect("a", deckOf: "Nobody"), 0));
        var blank = Fetch("a");
        Assert.Null(Boards.Post(new Random(1), blank with { Bounty = blank.Bounty with { Notice = "{who} lost it." } }, 0));
        // In place of what won't do there is one of those there always are.
        Assert.Equal(["hunt", "fetch", "collect"], Boards.Hang(new Random(1), 2, 0, [Hunt("a", creature: "Nobody"), null], [], None, None, None).Select(x => x.Bounty.Kind));
    }

    [Fact]
    public void A_card_that_is_sought_is_one_the_creature_plays_or_who_sits_at_that_table()
    {
        foreach (var who in new[] { "Grizzly Bears", "Shivan Dragon", "Keeper of Large Pets", "Goblin's Nephew" })
            for (var n = 0; n < 20; n++)
            {
                var x = Boards.Post(new Random(n), Collect("plays", deckOf: who), 0).Bounty;
                Assert.Contains(x.Wants.Card, (Rivals.Of(who)?.Deck ?? HallPlayers.All.Single(p => p.Name == who).At(0).Deck).Select(d => d.Name));
                Assert.Contains($"Two of {x.Wants.Card}, please.", x.Notice);
                Assert.True(cards.Calendar.IsOut(x.Wants.Card, 0));
            }
    }

    [Fact]
    public void A_written_one_is_as_it_was_written_but_for_who_hangs_it_up_and_where_it_is()
    {
        var draft = new Notice("duchess", false, Some("hunt", "written/duchess") with { Reward = new(9999) });
        var x = Boards.Post(new Random(1), draft, 0);
        var was = BountyBook.Book.Written.Single(o => o.Id == "duchess");
        Assert.Equal((was.Notice, was.Creature, was.Reward.Coins, "Alda, baker", "way/3/4"), (x.Bounty.Notice, x.Bounty.Creature, x.Prize.Coins, x.Bounty.Giver, x.Bounty.At));
    }

    string[] Read(int day, IReadOnlyList<Notice> drafts, params string[] over) => [.. Bounties.Board(_player, 3, day, 2, drafts, over).Offers.Select(x => x.Bounty.Id)];

    [Fact]
    public void News_takes_the_place_of_what_there_always_is_and_what_is_over_comes_down()
    {
        IReadOnlyList<Notice> quiet = [Hunt("about", false), Fetch("sight", false), Collect("tie", false)];
        Assert.Equal(["hunt/about", "fetch/sight", "collect/tie"], Read(2, quiet));
        Assert.Equal(["hunt/about", "fetch/sight", "collect/tie"], Read(2, [Hunt("else", false), Fetch("else", false), Collect("else", false)]));
        // Something happens in the course of the day.
        Assert.Equal(["hunt/taken/7", "fetch/sight", "collect/tie"], Read(2, [Hunt("taken/7"), .. quiet]));
        // News stays, whatever news comes after, until it isn't so any more.
        Assert.Equal(["hunt/taken/7", "fetch/sight", "collect/tie"], Read(2, [Hunt("muster/8"), .. quiet]));
        var key = Bounties.Board(_player, 3, 2, 2, quiet).Offers[0].Key;
        Assert.Equal(["hunt/muster/8", "fetch/sight", "collect/tie"], Read(2, [Hunt("muster/8"), .. quiet], key));
        // One matter isn't hung in two towns, nor twice in one.
        Assert.DoesNotContain("hunt/muster/8", Bounties.Board(_player, 4, 2, 2, [Hunt("muster/8")]).Offers.Select(x => x.Bounty.Id));
        Assert.DoesNotContain("hunt/muster/8", Read(3, [Hunt("muster/8"), .. quiet]));
    }

    [Fact]
    public void What_was_taken_is_kept_and_paid_whatever_becomes_of_its_cause_and_nothing_comes_in_its_place_that_day()
    {
        IReadOnlyList<Notice> drafts = [Hunt("muster/8"), Fetch("sight", false), Collect("tie", false)];
        var fetch = Bounties.Board(_player, 3, 2, 2, drafts).Offers.Single(x => x.Bounty.Kind == "fetch").Key;
        Bounties.Take(_player, new TakeBounty(3, "Elmstead", 2, fetch));
        Assert.Equal(["hunt/muster/8", "collect/tie"], Read(2, [Fetch("taken/7"), .. drafts], fetch));
        var held = Assert.Single(((BountiesView)Bounties.View(_player)).Held);
        Assert.Equal(("sight", "3/street/1", "By the road from Elmstead to Mossglen", 1), (held.Bounty.Cause, held.Bounty.Soul, held.Bounty.Place, held.Bounty.Step));
        var had = cards.Store.Player(_player).Coins;
        Bounties.Found(_player, held.Id);
        Bounties.Hand(_player, held.Id, null);
        Assert.Equal(had + 75, cards.Store.Player(_player).Coins);
    }

    [Fact]
    public void A_board_of_three_kinds_has_three_causes_if_it_can()
    {
        var board = Boards.Hang(new Random(1), 2, 0, [Hunt("taken/7"), Fetch("taken/7"), Fetch("robber/dennis"), Collect("taken/7"), Collect("threat/9")], [], None, None, None);
        Assert.Equal(["taken/7", "robber/dennis", "threat/9"], board.Select(x => x.Bounty.Cause));
    }

    [Fact]
    public void Cards_of_a_set_are_told_by_the_copy()
    {
        Copy One(string card, string set) => new(1, card, set, false, false, 0, false, 0, 0, default, "shop", null, 0, 0);
        var wants = new Wants(3, Set: "Arabian Nights");
        Assert.True(Boards.Fits(wants, One("Kird Ape", "arn")));
        Assert.False(Boards.Fits(wants, One("Lightning Bolt", "lea")));
    }
}
