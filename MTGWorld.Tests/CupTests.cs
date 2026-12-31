using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>The constructed tournaments as the player has them: signing up with a legal deck, three matches that survive anything, and a prize that is no living.</summary>
[Collection(WithCards.Name)]
public sealed class CupTests : IDisposable
{
    readonly Cards _cards;
    readonly ITestOutputHelper _output;
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-cup", Guid.NewGuid().ToString("N"));
    readonly List<int> _begun = [];
    MatchRegistry _matches;
    CupModule _module;
    Cups Hall => _module.Cups;
    static readonly CupLocal[] Folk = [new("Alda the Baker", 0, 3), new("Bryn the Smith", 0, 201_014), new("Alda the Baker", 0, 3), new("Corin the Fisher", 0, 25), new("Dela the Healer", 0, 36), new("Edda the Hunter", 0, 47), new("  ", 0, 1), new("Rook", 0, 1)];
    static CupEntry At(int town = 30, int day = 4, int grade = 0, int? deck = null) => new("Nether Wallop", town, day, grade, Folk, deck);

    public CupTests(Cards cards, ITestOutputHelper output)
    {
        (_cards, _output) = (cards, output);
        Start();
    }

    /// <summary>A server started, or started again on the same folder.</summary>
    void Start()
    {
        _module?.Dispose();
        var settings = new DuelSettings { MatchesFolder = Path.Combine(_folder, "matches"), LogsFolder = Path.Combine(_folder, "games"), BotActionDelayMs = 0 };
        _matches = new MatchRegistry(new(_cards.Decks), settings, new NoHub(), new EngineInfo("test"), null);
        T Of<T>() => _cards.Services.GetRequiredService<T>();
        _module = new CupModule(_cards.Store, Of<Calendar>(), _cards.Market, Of<Formats>(), Of<CupDecks>(), Of<Precons>(), _cards.Pool, Of<CardCatalog>(), _cards.Decks, _matches);
        _matches.Restore();
    }

    public void Dispose()
    {
        _module.Dispose();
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

    /// <summary>Somebody with coins and a ready made deck.</summary>
    (int Player, int Deck) Begin(int coins = 5000)
    {
        var x = _cards.Begin(4, 7).Id;
        _begun.Add(x);
        _cards.Store.Grant(x, coins);
        var precons = _cards.Services.GetRequiredService<Precons>();
        var one = precons.Shelf(x, 30, 1, 0).Decks[0];
        return (x, precons.Buy(x, new(one.Name, one.Price, 30, 1, 0, "a shop")).Deck);
    }

    static void Until(Func<bool> so, string what)
    {
        for (var i = 0; i < 1200; i++)
        {
            if (so())
                return;
            Thread.Sleep(20);
        }
        Assert.Fail(what);
    }

    static void Asked(MTGDuel.Server.Play.Match match) => Until(() => match.Snapshot(0).Prompt is not null, "nothing was asked");
    static void Refused(Action act) => Assert.Throws<RefusedException>(act);

    /// <summary>Has the match end with the other giving up every game.</summary>
    void End(int player, string id, int round)
    {
        Until(() =>
        {
            if (Hall.Current(player).Rounds[round - 1].Tables.Single(t => t.A == 0 || t.B == 0).Winner is not null)
                return true;
            try
            {
                _matches.Get(id).EndAs(0, true);
            }
            catch (HubException)
            {
                // Between two games there is nothing to give up.
            }
            if (_matches.All.FirstOrDefault(m => m.Id == id) is { } match && match.Status().Phase == "sideboarding")
                match.SubmitDeck(0, match.Status().Seats[0].Main, match.Status().Seats[0].Sideboard);
            Thread.Sleep(100);
            return false;
        }, "the match was never settled");
    }

    [Fact]
    public void Who_comes_is_settled_by_the_day_and_everybody_has_a_legal_deck()
    {
        var decks = _cards.Services.GetRequiredService<CupDecks>();
        for (var released = 0; released < _cards.Calendar.Sets.Count; released += 3)
            for (var grade = 0; grade < 3; grade++)
            {
                var field = Hall.Field(7, At(grade: grade), released);
                Assert.Equal(7, field.Select(x => x.Name).Distinct().Count());
                Assert.Equal(Cups.Locals, field.Count(x => Folk.Any(f => f.Name == x.Name) && x.Name != "Rook"));
                Assert.All(field, x => Assert.InRange(x.Skill, 2, 5));
                Assert.All(field, x => Assert.Contains(decks.At(released), d => d.Name == x.Deck && d.Cards.SequenceEqual(x.Main)));
                Assert.Equal(field.Select(x => (x.Name, x.Deck)), Hall.Field(7, At(grade: grade), released).Select(x => (x.Name, x.Deck)));
                Assert.Equal(7, field.Select(x => x.Deck).Distinct().Count());
            }
        // The better shop has the better decks; and a town of nobody has seven all the same.
        int Tuned(int grade) => Hall.Field(7, At(grade: grade), 8).Count(x => CupDecks.Of(x.Deck).Kind == CupDecks.Tuned);
        Assert.True(Tuned(0) < Tuned(1) && Tuned(1) < Tuned(2));
        Assert.Equal(7, Hall.Field(7, At() with { Locals = null }, 0).Count);
        // Whether somebody is a man or a woman is in the hundred-thousands of what they look like, and has to come back as it was.
        Assert.Contains(Enumerable.Range(0, 40).SelectMany(n => Hall.Field(n, At(), 0)), x => x.Name == "Bryn the Smith" && x.Variant == 201_014);
    }

    [Fact]
    public void One_signs_up_once_a_day_with_a_legal_deck_and_the_fee()
    {
        var (x, deck) = Begin();
        var offer = Hall.Offer(x, At());
        Assert.Equal((0, "Constructed", false, false, 7), (offer.Released, offer.Format, offer.Entered, offer.Busy, offer.Field.Count));
        // The deck one begins with has forty cards.
        var starter = _cards.Store.Decks(x).First(d => d.DeckId != deck).DeckId;
        Refused(() => Hall.Begin(x, At(deck: starter)));
        Refused(() => Hall.Begin(x, At()));
        var (coins, cards) = (_cards.Store.Player(x).Coins, _cards.Store.Copies(x).Count);
        var view = Hall.Begin(x, At(deck: deck));
        Assert.Equal((coins - offer.Fee, "playing", 3, true), (view.Coins, view.Phase, view.Games, view.CanPlay));
        Assert.Equal(offer.Field.Select(f => f.Name), view.Table.Skip(1).Select(t => t.Name));
        Assert.All(view.Table.Skip(1), t => Assert.Null(t.Deck));
        Refused(() => Hall.Begin(x, At(town: 31, deck: deck)));
        // Going home at once gives nothing back, and there is no second try that day, nor on one before it; but in the next town, and tomorrow.
        Hall.Leave(x);
        Assert.Null(Hall.Current(x));
        Assert.True(Hall.Offer(x, At()).Entered);
        Refused(() => Hall.Begin(x, At(deck: deck)));
        Refused(() => Hall.Begin(x, At(day: 3, deck: deck)));
        Hall.Begin(x, At(town: 31, deck: deck));
        Hall.Leave(x);
        Hall.Begin(x, At(day: 5, deck: deck));
        Hall.Leave(x);
        Assert.Equal((cards, 0), (_cards.Store.Copies(x).Count, _cards.Ledger.Count(x, "cup")));
    }

    [Fact]
    public void Three_matches_are_played_whatever_happens_to_the_screen_and_the_winner_chooses_a_card()
    {
        var (x, deck) = Begin();
        var view = Hall.Begin(x, At(deck: deck));
        var (coins, before) = (view.Coins, _cards.Store.Copies(x).Count);
        // Whatever becomes of the deck now, it is played as it was handed in.
        _cards.Store.Discard(x, deck);
        for (var round = 1; round <= 3; round++)
        {
            Until(() => (view = Hall.Current(x)).Rounds.Count == round && view.CanPlay, "the round never came");
            view = Hall.Play(x);
            var match = _matches.Get(view.Match);
            Asked(match);
            Assert.Equal((20, view.Foe, 60), (match.Snapshot(0).View.Players[0].Life, match.Seats[1].Name, match.Status().Seats[0].Main.Sum(c => c.Count)));
            Assert.Equal(view.Match, Hall.Play(x).Match);
            if (round == 1)
            {
                // The server stops and starts again.
                var duels = new Duels(_cards.Game, _cards.Store, _matches);
                duels.Stop();
                Assert.Empty(_matches.All);
                duels.Restore();
                Assert.Equal(view.Match, Hall.Play(x).Match);
                Asked(_matches.Get(view.Match));
            }
            if (round == 2)
            {
                // Left alone long enough it is put by, and gone on with.
                _module.Tidy(DateTime.UtcNow.AddHours(1));
                Assert.Empty(_matches.All);
                Assert.Equal(view.Match, Hall.Play(x).Match);
            }
            Assert.Equal(new CupPart("playing", "Nether Wallop", true, false), _module.View(x));
            End(x, view.Match, round);
            Hall.GetUp(x);
        }
        Until(() => (view = Hall.Current(x)).Phase == "over", "the tournament was never over");
        Assert.Equal((1, 3, 3), (view.Place, view.Keepsakes.Count, view.Prize.Packs));
        Assert.All(view.Table, t => Assert.NotNull(t.Deck));
        Refused(() => Hall.Leave(x));
        Refused(() => Hall.Choose(x, new("Black Lotus")));
        Refused(() => Hall.Begin(x, At(day: 9, deck: deck)));
        view = Hall.Choose(x, new(view.Keepsakes[1]));
        Refused(() => Hall.Choose(x, new(view.Chosen)));
        var kept = Assert.Single(_cards.Store.Copies(x), c => c.How == "cup");
        Assert.Equal((view.Chosen, 0, "Nether Wallop", before + 1), (kept.Name, kept.Wear, kept.From, _cards.Store.Copies(x).Count));
        var deed = _cards.Ledger.First(x, "cup");
        Assert.Equal((1, 1, 3, "alpha", coins), (_cards.Ledger.Count(x, "cup"), deed.Get<int>("place"), deed.Get<int>("won"), deed.Subject, _cards.Store.Player(x).Coins));
        Assert.Equal(3, _cards.Store.Together(w => w.Scalar<int>("select count(*) from WorldPack where PlayerId = @x", new { x })));
        Assert.Equal(1, _cards.Store.Together(w => new Stir(_cards.Services.GetRequiredService<Calendar>()).Goal(w, x)).Ways.Single(s => s.What == "cup").Times);
        Hall.Leave(x);
        Assert.Null(Hall.Current(x));
    }

    [Fact]
    public void Walking_out_in_the_middle_takes_the_last_place_still_open()
    {
        var (x, deck) = Begin();
        Hall.Begin(x, At(deck: deck));
        var view = Hall.Play(x);
        Asked(_matches.Get(view.Match));
        Hall.GetUp(x);
        Until(() => (view = Hall.Current(x)).Rounds.Count == 2, "the next round was never called");
        Hall.Leave(x);
        Assert.Equal((1, 8), (_cards.Ledger.Count(x, "cup"), _cards.Ledger.First(x, "cup").Get<int>("place")));
    }

    /// <summary>
    /// What the packs and the card bring if everything in them is sold. Whoever wins as often as they lose gets about their fee back, for some seven games; and one who
    /// wins every time gets no more than for a tournament of drafting.
    /// </summary>
    [Fact]
    public void The_prizes_are_worth_entering_for_and_are_no_living()
    {
        for (var n = 0; n < _cards.Calendar.Sets.Count; n++)
        {
            var set = ((Calendar)_cards.Calendar).Sets[n];
            var fee = CupPrizes.Fee(set, _cards.Market);
            var sold = Pack.Worth(set, _cards.Market) * Terms.Usual / 100;
            var card = Enumerable.Range(1, 60).Average(s => CupPrizes.Draw(new Random(s), _cards.Services.GetRequiredService<Formats>(), _cards.Market, n, fee).Max(x => _cards.Market.Worth(x, 0, true))) * Terms.Usual / 100;
            double Of(int place) => CupPrizes.Of(place, Pack.IsSmall(set)).Packs * sold + (place == 1 ? card : 0);
            var (middling, winner) = (Enumerable.Range(1, 8).Average(Of) - fee, Of(1) - fee);
            _output.WriteLine($"{set.Name}: fee {fee}, middling {middling:0}, winner {winner:0}; card {card:0}");
            Assert.True(Math.Abs(middling) < fee / 5.0, $"{set.Name}: {middling:0} for {fee}");
            Assert.True(winner > fee && winner < 3 * fee, $"{set.Name}: {winner:0}");
            // Nobody buys their way in for the packs: they can be had for less than two entries.
            Assert.True(fee * 2 > Pack.Price(set, _cards.Market), set.Name);
            Assert.Equal(0, CupPrizes.Of(8, false).Packs);
            Assert.All(Enumerable.Range(1, 7), p => Assert.True(CupPrizes.Of(p, false).Packs > 0));
        }
    }
}
