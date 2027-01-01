using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Duels on real matches, for players in the real database who are deleted again, with the matches kept in a folder that is too.</summary>
[Collection(WithCards.Name)]
public sealed class DuelTests : IDisposable
{
    readonly Cards _cards;
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-duels", Guid.NewGuid().ToString("N"));
    readonly List<int> _begun = [];
    readonly NoHub _hub = new();
    MatchRegistry _matches;
    Duels _duels;

    public DuelTests(Cards cards)
    {
        _cards = cards;
        Start();
    }

    /// <summary>A server started, or started again on the same folder.</summary>
    void Start()
    {
        var settings = new DuelSettings { MatchesFolder = Path.Combine(_folder, "matches"), LogsFolder = Path.Combine(_folder, "games"), BotActionDelayMs = 0 };
        _matches = new MatchRegistry(new(_cards.Decks), settings, _hub, new EngineInfo("test"), null);
        _duels = new Duels(_cards.Game, _cards.Store, _matches);
        _duels.Restore();
    }

    public void Dispose()
    {
        foreach (var match in _matches.All.ToList())
            _matches.Discard(match.Id);
        foreach (var id in _begun)
            _cards.Store.End(id);
        try
        {
            Directory.Delete(_folder, true);
        }
        catch (IOException)
        {
        }
    }

    MTGWorld.Server.PlayerView Begin(int color = 4)
    {
        var x = _cards.Begin(color, 7);
        _begun.Add(x.Id);
        return x;
    }

    /// <summary>The cards by number: each pile is a list of copies too, which are not the same objects twice.</summary>
    static IEnumerable<(string, int)> Counts(MTGWorld.Server.PlayerView x) => x.Cards.Select(c => (c.Name, c.Count)).Order();

    int Has(int player, string name) => _cards.Game.Open(player).Cards.FirstOrDefault(c => c.Name == name)?.Count ?? 0;

    static void Until(Func<bool> so, string what)
    {
        for (var i = 0; i < 6000; i++)
        {
            if (so())
                return;
            Thread.Sleep(10);
        }
        Assert.Fail(what);
    }

    SeatView Seen(DuelView duel)
    {
        SeatView view = null;
        Until(() => (view = _matches.Get(duel.Match).Snapshot(0).View) is not null && _matches.Get(duel.Match).Snapshot(0).Prompt is not null, "nothing was asked");
        return view;
    }

    [Fact]
    public void Whoever_caught_the_player_sits_down_with_their_own_deck_and_life_and_a_card_of_each_deck_is_staked()
    {
        var x = Begin();
        var duel = _duels.Begin(x.Id, new Challenge("Juggernaut", "Gatekeeper", 4, 34));
        Assert.Equal(("The Gatekeeper", 0), (duel.Foe, duel.Lands));
        Assert.Contains(duel.Yours, x.Decks[0].Main.Where(c => c.Name != "Forest").Select(c => c.Name));
        Assert.Contains(duel.Theirs, Rivals.Of("Juggernaut").Deck.Select(c => c.Name));
        var view = Seen(duel);
        // Life on the road is short, and both have two lands in play already.
        Assert.Equal(8, view.Players.Single(p => p.Name == "You").Life);
        Assert.Equal(13, view.Players.Single(p => p.Name == "The Gatekeeper").Life);
        Assert.Equal([2, 2], view.Players.Select(p => view.Objects.Count(o => o.Zone == "Battlefield" && o.Controller == p.Id && o.Supertypes.Contains("Basic"))));
        Assert.Equal((8, 2, 13, 2), (duel.You.Life, duel.You.Lands, duel.Them.Life, duel.Them.Lands));
        var again = _duels.Current(x.Id);
        Assert.Equal((8, 2, 13, 2), (again.You.Life, again.You.Lands, again.Them.Life, again.Them.Lands));
        // Being asked to play costs nothing, and one duel at a time is enough.
        Assert.Equal(Counts(x), Counts(_cards.Game.Open(x.Id)));
        Assert.Equal(duel.Id, _duels.Begin(x.Id, new Challenge("Serra Angel", "Serra Angel", 5, 20)).Id);
        Assert.Throws<RefusedException>(() => _duels.Begin(x.Id, new Challenge("Nobody", "Nobody", 1, 20)));
    }

    [Fact]
    public void Who_would_rather_begin_with_no_lands_in_play_does_and_so_does_the_other()
    {
        var x = Begin();
        void Lands(int n) => _cards.Store.Keep(x.Id, "lands", System.Text.Json.JsonSerializer.SerializeToElement(n));
        Lands(0);
        var duel = _duels.Begin(x.Id, new Challenge("Juggernaut", "Gatekeeper", 4, 34, Ahead: new(1)));
        // What one of them openly has beyond the usual is theirs all the same.
        Assert.Equal((8, 0, 13, 1), (duel.You.Life, duel.You.Lands, duel.Them.Life, duel.Them.Lands));
        var view = Seen(duel);
        Assert.Equal([0, 1], view.Players.OrderByDescending(p => p.Name == "You").Select(p => view.Objects.Count(o => o.Zone == "Battlefield" && o.Controller == p.Id)));
        // And it can be changed from one duel to the next, and not in the middle of one.
        Lands(2);
        Assert.Equal(0, _duels.Current(x.Id).You.Lands);
        _duels.Leave(x.Id, duel.Id);
        Assert.Equal((2, 2), (_duels.Begin(x.Id, new Challenge("Juggernaut", "Gatekeeper", 4, 34)) is var next ? next.You.Lands : -1, next.Them.Lands));
    }

    [Fact]
    public void A_duel_can_be_bought_off_once_for_more_each_time_and_both_keep_their_cards()
    {
        var x = Begin();
        var before = Counts(_cards.Game.Open(x.Id));
        int Coins() => _cards.Game.Open(x.Id).Coins;
        var had = Coins();
        foreach (var (times, price) in new[] { (0, 24), (1, 36), (2, 48), (3, 60) })
        {
            // How strong it is isn't for the page to say.
            var duel = _duels.Begin(x.Id, new Challenge("Savannah Lions", "Savannah Lions", 1, 20));
            Assert.Equal(new PayOffView(PayOff.Price(2, times), times), duel.PayOff);
            Assert.Equal((price, duel.PayOff), (duel.PayOff.Price, _duels.Current(x.Id).PayOff));
            Assert.Equal(had -= price, _duels.BuyOff(x.Id, duel.Id).Coins);
            Assert.Null(_duels.Current(x.Id));
            Assert.DoesNotContain(_matches.All, m => m.Id == duel.Match);
            Assert.Throws<RefusedException>(() => _duels.BuyOff(x.Id, duel.Id));
            Assert.Null(_duels.Leave(x.Id, duel.Id).Won);
            Assert.Equal((had, times + 1), (Coins(), new Ledger(_cards.Store).Latest(x.Id, "payoff").Count));
        }
        // Two hundred coins don't go far, and what isn't there can't be paid.
        var last = _duels.Begin(x.Id, new Challenge("Savannah Lions", "Savannah Lions", 1, 20));
        Assert.True(last.PayOff.Price > had);
        Assert.Throws<RefusedException>(() => _duels.BuyOff(x.Id, last.Id));
        Assert.Equal((last.Id, had), (_duels.Current(x.Id).Id, Coins()));
        Assert.Equal(before, Counts(_cards.Game.Open(x.Id)));
        Assert.Equal(0, new Ledger(_cards.Store).Count(x.Id, "duel"));
    }

    [Fact]
    public void Nobody_is_paid_off_whom_the_player_went_looking_for()
    {
        foreach (var with in new[] { new Challenge("Juggernaut", "Gatekeeper", 4, 34, Balance.Guardian), new Challenge("Juggernaut", "Gatekeeper", 4, 34, Key: "bounty/1"), new Challenge("Juggernaut", "Gatekeeper", 4, 34, Place: "dungeon/3/1") })
        {
            var x = Begin();
            var duel = _duels.Begin(x.Id, with);
            Assert.Null(duel.PayOff);
            Assert.Throws<RefusedException>(() => _duels.BuyOff(x.Id, duel.Id));
            Assert.Equal((duel.Id, x.Coins), (_duels.Current(x.Id).Id, _cards.Game.Open(x.Id).Coins));
        }
    }

    [Fact]
    public void Always_paying_makes_one_poor()
    {
        for (var strength = 1; strength <= 5; strength++)
        {
            // Once is less than such a duel pays. But two in a day are more than two won bring in.
            Assert.InRange(PayOff.Price(strength, 0), PayModule.For(strength, false) * 3 / 4, PayModule.For(strength, false) - 1);
            Assert.True(PayOff.Price(strength, 0) + PayOff.Price(strength, 1) > 2 * PayModule.For(strength, false));
            Assert.True(PayOff.Price(strength, 2) > PayOff.Price(strength, 1));
        }
        // Whoever plays none of them is through what a game begins with within a day.
        Assert.True(Enumerable.Range(0, 6).Sum(x => PayOff.Price(1, x)) > Cards.Purse);
    }

    [Fact]
    public void Who_guards_a_door_plays_a_deck_of_their_own_whatever_the_page_calls_them()
    {
        var x = Begin();
        var duel = _duels.Begin(x.Id, new Challenge("Honking Warden", "Swan", 3, 34));
        Assert.Equal(("The Honking Warden", "None Shall Pass"), (duel.Foe, duel.DeckName));
        Assert.Contains(duel.Theirs, Waylayers.Of("Honking Warden").At(0).Deck.Select(c => c.Name));
        Assert.Equal(13, Seen(duel).Players.Single(p => p.Name == "The Honking Warden").Life);
        Assert.Equal("None Shall Pass", _duels.Current(x.Id).DeckName);
        // Neither deck says which world it is of, and it has to think of the player as playing something.
        Assert.Equal(Duels.Format, _matches.Get(duel.Match).Setup.Among);
    }

    [Fact]
    public void Each_town_that_is_a_friend_gives_a_life_on_the_road_up_to_five()
    {
        var (two, many) = (Begin(), Begin());
        _cards.Store.Together(w => { for (var i = 0; i < 7; i++) Links.Make(w, i < 2 ? two.Id : many.Id, i, $"Town {i}", "bounty"); });
        var duel = _duels.Begin(two.Id, new Challenge("Juggernaut", "Juggernaut", 4, 34));
        Assert.Equal(10, duel.You.Life);
        Assert.Equal(10, Seen(duel).Players.Single(p => p.Name == "You").Life);
        _cards.Store.Together(w => Links.Make(w, many.Id, 9, "Town 9", "bounty"));
        Assert.Equal(13, _duels.Begin(many.Id, new Challenge("Juggernaut", "Juggernaut", 4, 34)).You.Life);
    }

    [Fact]
    public void A_guardian_plays_a_whole_game_and_cheats_openly()
    {
        var x = Begin();
        var duel = _duels.Begin(x.Id, new Challenge("Juggernaut", "Doorkeeper", 5, 40, Balance.Guardian, More: 5, Ahead: new SeatAhead(1, 1, ["Drudge Skeletons"]), House: ["Howling Mine"]));
        Assert.Equal((20, 0, 0), (duel.You.Life, duel.You.Lands, duel.You.Cards));
        Assert.Equal((25, 1, 1, "Drudge Skeletons"), (duel.Them.Life, duel.Them.Lands, duel.Them.Cards, string.Join(",", duel.Them.InPlay)));
        Assert.Equal(["Howling Mine"], duel.House);
        var view = Seen(duel);
        Assert.Equal([20, 25], view.Players.OrderBy(p => p.Name == "You" ? 0 : 1).Select(p => p.Life));
        Assert.Contains(view.Objects, o => o is { Name: "Drudge Skeletons", Zone: "Battlefield" });
        Assert.Contains(view.Objects, o => o is { Name: "Howling Mine", Zone: "Command", House: true });
        Assert.Contains(_matches.Get(duel.Match).Snapshot(0).Lines, l => l.Text.StartsWith("The Doorkeeper begins with a "));
    }

    [Theory]
    [InlineData(10, 0, 8, 7)]
    [InlineData(40, 3, 11, 14)]
    [InlineData(22, 9, 13, 10)]
    public void Life_on_the_road(int body, int links, int yours, int theirs)
    {
        var (you, them) = Balance.Sides(new Challenge("Juggernaut", null, 1, body), links);
        Assert.Equal((yours, theirs, 2, 2), (you.Life, them.Life, you.Lands, them.Lands));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(3, 2, 0)]
    [InlineData(5, 2, 1)]
    public void Towns_help_whoever_goes_to_a_guardian(int links, int cards, int lands)
    {
        var (you, them) = Balance.Sides(new Challenge("Juggernaut", null, 5, 20, Balance.Guardian), links);
        Assert.Equal((20, cards, lands), (you.Life, you.Cards, you.Lands));
        Assert.Equal((20, 0, 0), (them.Life, them.Cards, them.Lands));
    }

    [Theory]
    [InlineData(true, FirstModule.Prize)]
    [InlineData(false, FirstModule.Pity)]
    public void The_cousin_plays_for_no_ante_and_Fennel_pays_once(bool won, int coins)
    {
        var first = new FirstModule(_cards.Store, _duels);
        var x = Begin();
        var cards = Counts(_cards.Game.Open(x.Id)).ToList();
        var duel = first.Begin(x.Id, "first/cousin");
        Assert.Equal(("Peregrine", "Nothing but the Best", true, null, null, null), (duel.Foe, duel.DeckName, duel.Fun, duel.Copy, duel.PayOff, duel.Rolls));
        Assert.Equal((Balance.RoadLife, Balance.RoadLife), (duel.You.Life, duel.Them.Life));
        // And the player is told so, also when the page comes back to it.
        var back = _duels.Current(x.Id);
        Assert.Equal((duel.Id, true, duel.DeckName), (back.Id, back.Fun, back.DeckName));
        Assert.Null(first.View(x.Id));
        Seen(duel);
        if (won)
            Assert.True(_cards.Store.Settle(x.Id, duel.Id, true, 9));
        else
        {
            _matches.Get(duel.Match).Concede(0);
            Until(() => _cards.Store.Ante(x.Id, duel.Id).Won is not null, "the duel was never settled");
        }
        var outcome = _duels.Leave(x.Id, duel.Id);
        Assert.Equal((won, null, Cards.Purse + coins), (outcome.Won, outcome.Card, outcome.Player.Coins));
        // No card came or went, nor anything else that a won duel brings.
        Assert.Equal(cards, Counts(outcome.Player));
        Assert.Equal(new CousinView(won, coins), first.View(x.Id));
        Assert.Equal((1, coins, 0, 0), (_cards.Ledger.Count(x.Id, "duel"), _cards.Ledger.Count(x.Id, "cousin"), _cards.Ledger.Count(x.Id, "paid"), _cards.Ledger.Count(x.Id, "lost")));
        Assert.Throws<RefusedException>(() => first.Begin(x.Id, "first/cousin"));
    }

    [Fact]
    public void A_duel_with_the_cousin_that_came_to_nothing_is_played_again()
    {
        var first = new FirstModule(_cards.Store, _duels);
        var x = Begin();
        var duel = first.Begin(x.Id, null);
        _cards.Store.Void(duel.Id);
        Assert.Null(first.View(x.Id));
        Assert.NotEqual(duel.Id, first.Begin(x.Id, null).Id);
    }

    [Fact]
    public void Conceding_costs_the_card_staked_and_leaves_the_deck_a_land_in_its_place()
    {
        var x = Begin();
        var duel = _duels.Begin(x.Id, new Challenge("Juggernaut", null, 1, 20));
        Seen(duel);
        Assert.False(duel.Fun);
        var had = Has(x.Id, duel.Yours);
        _matches.Get(duel.Match).Concede(0);
        // Settled as the match ends, with no screen to ask for it.
        Until(() => _cards.Store.Ante(x.Id, duel.Id).Won is not null, "the ante was never settled");
        Assert.Equal(had - 1, Has(x.Id, duel.Yours));
        var outcome = _duels.Leave(x.Id, duel.Id);
        Assert.Equal((false, duel.Yours), (outcome.Won, outcome.Card));
        Assert.Equal(had - 1, Has(x.Id, duel.Yours));
        Assert.Null(_duels.Current(x.Id));
        var next = _duels.Begin(x.Id, new Challenge("Juggernaut", null, 1, 20));
        // Unless one of the cards thrown in at the beginning was another of it.
        Assert.Equal(had > x.Decks[0].Main.Single(c => c.Name == duel.Yours).Count ? (0, null) : (1, "Forest"), (next.Lands, next.Land));
        Assert.Equal(40, _matches.Get(next.Match).Status().Seats[0].Main.Sum(c => c.Count));
    }

    [Fact]
    public void The_winner_takes_the_others_card()
    {
        var x = Begin(3);
        // With four life they are soon beaten by anyone who plays all they can and attacks with everything; if not always at once.
        for (var n = 1; ; n++)
        {
            var duel = _duels.Begin(x.Id, new Challenge("Jade Statue", "Jade Statue", 1, 1));
            var match = _matches.Get(duel.Match);
            var (mine, theirs) = (Has(x.Id, duel.Yours), Has(x.Id, duel.Theirs));
            PromptView last = null;
            Until(() =>
            {
                var prompt = match.Snapshot(0).Prompt;
                if (prompt is not null && !ReferenceEquals(prompt, last))
                    match.Human(0).Answer(Play(last = prompt));
                return match.Status().Phase is "over" or "error";
            }, "the duel was never over");
            var status = match.Status();
            Assert.Null(status.Error);
            var won = status.Score[0] > status.Score[1];
            var outcome = _duels.Leave(x.Id, duel.Id);
            Assert.Equal((won, won ? duel.Theirs : duel.Yours), (outcome.Won, outcome.Card));
            Assert.Equal(won ? (mine, theirs + 1) : (mine - 1, theirs), (Has(x.Id, duel.Yours), Has(x.Id, duel.Theirs)));
            if (won)
                return;
            Assert.True(n < 20, "lost twenty times to someone with four life");
        }
    }

    internal static PromptAnswer Play(PromptView p) => p.Kind switch
    {
        "action" => new PromptAnswer(p.Seq, Index: (p.Actions.FirstOrDefault(a => a.Kind == "land") ?? p.Actions.LastOrDefault(a => a is { Kind: "cast", Disabled: false }) ?? p.Actions.First(a => a.Kind == "pass")).Index),
        "mulligan" or "yesno" => new PromptAnswer(p.Seq, Yes: true),
        "targets" or "bottom" => new PromptAnswer(p.Seq, Targets: p.Candidates.OrderBy(t => t.Player is { } who && who != p.Player ? 0 : 1).Take(p.Kind == "targets" ? Math.Max(1, p.Min) : p.Min).ToList()),
        "attackers" => new PromptAnswer(p.Seq, Objects: p.Attackers.ToList()),
        "blockers" => new PromptAnswer(p.Seq, Blocks: []),
        "number" => new PromptAnswer(p.Seq, Number: p.Min),
        _ => new PromptAnswer(p.Seq, Index: 0),
    };

    [Fact]
    public void Leaving_the_table_loses_and_a_card_changes_hands_once_only()
    {
        var x = Begin();
        var duel = _duels.Begin(x.Id, new Challenge("Juggernaut", null, 5, 20));
        Seen(duel);
        var had = Has(x.Id, duel.Yours);
        Assert.Throws<RefusedException>(() => _duels.Leave(x.Id + 1_000_000, duel.Id));
        Assert.Equal(false, _duels.Leave(x.Id, duel.Id).Won);
        Assert.Equal(false, _duels.Leave(x.Id, duel.Id).Won);
        Assert.Equal(had - 1, Has(x.Id, duel.Yours));
        Assert.False(_cards.Store.Settle(x.Id, duel.Id, true));
    }

    [Fact]
    public void A_duel_walked_away_from_waits_for_the_player_also_through_a_restart()
    {
        var x = Begin();
        var duel = _duels.Begin(x.Id, new Challenge("Juggernaut", null, 1, 20));
        var before = Seen(duel);
        var had = Has(x.Id, duel.Yours);
        _duels.Tidy(DateTime.UtcNow);
        Assert.Contains(_matches.All, m => m.Id == duel.Match);
        _duels.Tidy(DateTime.UtcNow.AddHours(1));
        Assert.Empty(_matches.All);
        Thread.Sleep(300);
        Assert.Null(_cards.Store.Ante(x.Id, duel.Id).Won);
        Assert.Equal(had, Has(x.Id, duel.Yours));
        Start();
        var again = _duels.Current(x.Id);
        Assert.Equal((duel.Id, duel.Match, duel.Yours, duel.Theirs, "The Juggernaut"), (again.Id, again.Match, again.Yours, again.Theirs, again.Foe));
        static string Hand(SeatView v) => string.Join(",", v.Objects.Where(o => o.Zone == "Hand" && !o.Hidden).Select(o => o.Name).Order());
        Assert.Equal(Hand(before), Hand(Seen(again)));
        // The match gone for good, nobody has lost.
        _matches.Discard(duel.Match);
        Thread.Sleep(300);
    }

    [Fact]
    public void A_forgotten_players_duel_is_not_kept()
    {
        var (x, y) = (Begin(), Begin());
        Seen(_duels.Begin(x.Id, new Challenge("Juggernaut", null, 1, 20)));
        Seen(_duels.Begin(y.Id, new Challenge("Juggernaut", null, 1, 20)));
        _cards.Store.End(x.Id);
        _duels.Tidy(DateTime.UtcNow.AddHours(1));
        Assert.Single(_matches.Saved());
        _cards.Store.End(y.Id);
        Start();
        Assert.Empty(_matches.Saved());
    }

    [Fact]
    public void A_duel_the_server_no_longer_has_comes_to_nothing()
    {
        var x = Begin();
        var id = _cards.Store.Stake(x.Id, "Juggernaut", "Craw Wurm", "Juggernaut", "nosuchmatch");
        Assert.Null(_duels.Current(x.Id));
        Assert.Null(_duels.Leave(x.Id, id).Won);
        Assert.Equal(Counts(x), Counts(_cards.Game.Open(x.Id)));
    }

    [Fact]
    public void One_who_is_one_of_a_kind_is_beaten_and_paid_for_once_though_the_page_was_closed_on_the_victory()
    {
        var x = Begin();
        var guard = new Challenge("Juggernaut", "Gatekeeper", 4, 34, Place: "keep/3");
        // The match ends and is settled by itself; the page never hears of it, and asks for the same duel again.
        var duel = _duels.Begin(x.Id, _cards.Store.Met(x.Id, guard));
        Assert.True(_cards.Store.Settle(x.Id, duel.Id, true, 5));
        var coins = _cards.Game.Open(x.Id).Coins;
        Assert.True(coins > x.Coins);
        Assert.Null(_duels.Current(x.Id));
        Assert.Equal(["keep/3"], (IReadOnlyList<string>)_cards.Game.Open(x.Id).Parts["once"]);
        Assert.Contains("already", Assert.Throws<RefusedException>(() => _cards.Store.Met(x.Id, guard)).Message);
        Assert.Equal(coins, _cards.Game.Open(x.Id).Coins);
        // One who won stands there still, and so does the next guard.
        var other = _duels.Begin(x.Id, _cards.Store.Met(x.Id, guard with { Place = "keep/4" }));
        _cards.Store.Settle(x.Id, other.Id, false);
        Assert.Equal("keep/4", _cards.Store.Met(x.Id, guard with { Place = "keep/4" }).Place);
        // On the road anyone may come by twice.
        var road = _duels.Begin(x.Id, _cards.Store.Met(x.Id, guard with { Place = null }));
        _cards.Store.Settle(x.Id, road.Id, true);
        Assert.Null(_cards.Store.Met(x.Id, guard with { Place = null }).Place);
    }

    [Fact]
    public void Someone_in_the_duelists_hall_plays_a_deck_of_their_own_for_the_ante_and_once_a_day()
    {
        var x = Begin();
        var chair = new Challenge("Patient Angler", "Odo the Baker", 5, 40, Place: "hall/3/2/17");
        var met = _cards.Store.Met(x.Id, chair);
        // How strong they are isn't for the page to say.
        Assert.Equal((2, 16, "hall/3/2/17", "Odo the Baker"), (met.Strength, met.Life, met.Key, met.Foe));
        var duel = _duels.Begin(x.Id, met);
        Assert.Equal(("Odo the Baker", "It Was This Big", 8, 8), (duel.Foe, duel.DeckName, duel.You.Life, duel.Them.Life));
        Assert.Contains(duel.Theirs, HallPlayers.All.Single(p => p.Name == "Patient Angler").At(0).Deck.Select(c => c.Name));
        Assert.Equal("It Was This Big", _duels.Current(x.Id).DeckName);
        _cards.Store.Settle(x.Id, duel.Id, true);
        var after = _cards.Game.Open(x.Id);
        Assert.True(after.Coins > x.Coins);
        Assert.Equal(["hall/3/2/17"], (IReadOnlyList<string>)after.Parts["hall"]);
        // A regular of the shop is no guard, who is beaten for good.
        Assert.False(after.Parts.ContainsKey("once"));
        Assert.Throws<RefusedException>(() => _cards.Store.Met(x.Id, chair));
        Assert.Equal("hall/3/2/18", _cards.Store.Met(x.Id, chair with { Place = "hall/3/2/18" }).Key);
        Assert.Throws<RefusedException>(() => _cards.Store.Met(x.Id, chair with { Place = "hall/3/9/18" }));
        Assert.Throws<RefusedException>(() => _cards.Store.Met(x.Id, chair with { Rival = "Juggernaut", Place = "hall/3/2/19" }));
    }

    [Fact]
    public void Without_a_deck_there_is_no_duel_and_a_deck_of_cards_not_owned_is_played_without_them()
    {
        var x = Begin();
        _cards.Game.Save(x.Id, x.Decks[0].Id, new DeckBody("Greed", [new("Black Lotus", 4), new("Craw Wurm", 4), new("Swamp", 3), new("Forest", 9)], [], ""));
        var deck = _cards.Game.Carried(x.Id);
        var wurms = Has(x.Id, "Craw Wurm");
        var lotus = Has(x.Id, "Black Lotus");
        Assert.Equal((wurms, lotus, 3, 40), (Of(deck.Main, "Craw Wurm"), Of(deck.Main, "Black Lotus"), Of(deck.Main, "Swamp"), deck.Main.Sum(c => c.Count)));
        Assert.Equal((40 - 12 - wurms - lotus, "Forest"), (deck.Short, deck.Land));
        _cards.Store.Discard(x.Id, x.Decks[0].Id);
        Assert.Contains("no deck", Assert.Throws<RefusedException>(() => _duels.Begin(x.Id, new Challenge("Juggernaut", null, 1, 20))).Message);

        static int Of(IReadOnlyList<DeckEntry> deck, string name) => deck.Where(c => c.Name == name).Sum(c => c.Count);
    }

    [Fact]
    public void A_deck_that_is_short_can_be_filled_up_at_the_ante_but_the_card_staked_stays_in_it()
    {
        var x = Begin();
        var (deck, all) = (x.Decks[0].Id, x.Decks[0].Main);
        var few = all.Where(c => !Starters.IsFree(c.Name)).Take(3).ToList();
        _cards.Game.Save(x.Id, deck, new DeckBody("Few", few, [], ""));
        var duel = _duels.Begin(x.Id, new Challenge("Juggernaut", "Gatekeeper", 4, 34));
        Assert.Equal((true, "Juggernaut", 4, 13), (duel.Lands > 20, duel.Waiting.Deck, duel.Waiting.Strength, duel.Waiting.Life));
        // Nobody has sat down yet, so the page may be loaded anew in the middle, and is at the ante again.
        var again = _duels.Current(x.Id);
        Assert.Equal((duel.Match, duel.Lands, duel.Copy, duel.Waiting), (again.Match, again.Lands, again.Copy, again.Waiting));
        // Neither the list, nor another deck, nor the end of the deck gets round it.
        var other = few.First(c => c.Name != duel.Yours);
        string Refused(Action act) => Assert.Throws<RefusedException>(act).Message;
        Assert.Contains("your ante", Refused(() => _cards.Game.Save(x.Id, deck, new DeckBody("Few", [other], [], ""))));
        Assert.Contains("your ante", Refused(() => _cards.Game.Save(x.Id, deck, new DeckBody("Few", [other], [new(duel.Yours, 1)], ""))));
        Assert.Contains("your ante", Refused(() => _cards.Store.Discard(x.Id, deck)));
        var without = _cards.Store.Save(x.Id, null, "Without", "", [other], []);
        Assert.Contains("your ante", Refused(() => _cards.Store.Carry(x.Id, without)));
        // The whole deck, with that card in it: the match is made anew, with the same foe and the same stakes.
        _cards.Game.Save(x.Id, deck, new DeckBody("All of it", all, [], ""));
        var now = _duels.Refit(x.Id, duel.Id);
        Assert.Equal((duel.Id, duel.Foe, duel.Yours, duel.Theirs, duel.TheirSet, duel.Copy, duel.You, duel.Them, 0), (now.Id, now.Foe, now.Yours, now.Theirs, now.TheirSet, now.Copy, now.You, now.Them, now.Lands));
        Assert.NotEqual(duel.Match, now.Match);
        Assert.Equal(now.Match, _duels.Refit(x.Id, duel.Id).Match);
        Assert.Throws<HubException>(() => _matches.Get(duel.Match));
        Assert.Equal(all.Sum(c => c.Count), _matches.Get(now.Match).Status().Seats[0].Main.Sum(c => c.Count));
        // Another deck with the card in it does as well.
        var with = _cards.Store.Save(x.Id, null, "With", "", [new(duel.Yours, 1), new("Forest", 39)], []);
        Assert.True(_cards.Store.Carry(x.Id, with));
        var last = _duels.Current(x.Id);
        Assert.NotEqual(now.Match, last.Match);
        // Once they have sat down it is played as it is, whatever becomes of the deck.
        _cards.Store.Sit(last.Match);
        Assert.Contains("has begun", Refused(() => _duels.Refit(x.Id, duel.Id)));
        _cards.Game.Save(x.Id, with, new DeckBody("With", [new(duel.Yours, 1), new("Forest", 45)], [], ""));
        Assert.Equal((last.Match, (WaitingView)null), _duels.Current(x.Id) is var sat ? (sat.Match, sat.Waiting) : default);
        // It is lost out of the deck that was played with.
        Seen(last);
        _matches.Get(last.Match).Concede(0);
        var had = Has(x.Id, duel.Yours);
        var outcome = _duels.Leave(x.Id, duel.Id);
        Assert.Equal((false, duel.Yours), (outcome.Won, outcome.Card));
        Assert.True(_cards.Store.Discard(x.Id, with));
        Assert.True(had >= Has(x.Id, duel.Yours));
    }

    [Fact]
    public void Whoever_waits_at_the_ante_is_the_same_with_another_deck()
    {
        var guardian = Guardians.All[0];
        foreach (var with in new[]
        {
            Guardians.Challenge(guardian, 0, null) with { Own = new Rival(Guardians.Prefix + guardian.Key, Guardians.At(guardian, 0).DeckName, "4 Juggernaut; 36 Swamp") },
            new Challenge("Patient Angler", "Odo the Baker", 5, 40, Place: "hall/3/2/17"),
            new Challenge("Juggernaut", "Gatekeeper", 4, 34, Key: "bounty/12"),
            // As much life as was left to them in a dungeon, and with something in play.
            new Challenge("Juggernaut", "Doorkeeper", 5, 40, Balance.Guardian, More: 5, Ahead: new SeatAhead(1, 1, ["Drudge Skeletons"]), House: ["Howling Mine"]) { Carried = 5 },
            null,
        })
        {
            var x = Begin();
            var (deck, all) = (x.Decks[0].Id, x.Decks[0].Main);
            _cards.Game.Save(x.Id, deck, new DeckBody("Few", all.Take(4).ToList(), [], ""));
            // None is the cousin, with whom it is for nothing.
            var duel = with is null ? new FirstModule(_cards.Store, _duels).Begin(x.Id, "first/cousin") : _duels.Begin(x.Id, _cards.Store.Met(x.Id, with));
            _cards.Game.Save(x.Id, deck, new DeckBody("All of it", all, [], ""));
            var now = _duels.Refit(x.Id, duel.Id);
            Assert.NotEqual(duel.Match, now.Match);
            Assert.Equal((duel.Foe, duel.DeckName, duel.Yours, duel.Theirs, duel.Key, duel.Waiting, duel.Fun), (now.Foe, now.DeckName, now.Yours, now.Theirs, now.Key, now.Waiting, now.Fun));
            Assert.Equal((duel.You.Life, duel.You.Lands, duel.Them.Life, duel.Them.Lands, duel.Them.Cards), (now.You.Life, now.You.Lands, now.Them.Life, now.Them.Lands, now.Them.Cards));
            Assert.Equal((duel.You.InPlay, duel.Them.InPlay, duel.House), (now.You.InPlay, now.Them.InPlay, now.House));
            Assert.Equal(with is null ? FirstModule.Cousin.Name : with.Key?.StartsWith("bounty/") == true ? with.Key : with.Rival.StartsWith(Guardians.Prefix) ? guardian.Key : with.Rival, now.Waiting.Deck);
        }
    }

    [Fact]
    public void The_bots_guess_among_the_decks_of_this_world()
    {
        var likely = MTGDuel.Server.Bots.BotFactory.LikelyDecks(_cards.Decks, Duels.Format, []);
        Assert.Equal(Rivals.All.Count + 5, likely.Count);
        Assert.Equal(["heuristic", "heuristic", "search", "search", "search"], Enumerable.Range(1, 5).Select(x => Duels.Player(x).Kind));
    }
}
