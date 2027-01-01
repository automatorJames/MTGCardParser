using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MTGDuel.Server;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>Packs and drafts as the player has them: with coins, cards, and matches, for players in the real database who are deleted again.</summary>
[Collection(WithCards.Name)]
public sealed class DraftHallTests : IDisposable
{
    readonly Cards _cards;
    readonly ITestOutputHelper _output;
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-draft", Guid.NewGuid().ToString("N"));
    readonly List<int> _begun = [];
    MatchRegistry _matches;
    DraftModule _module;
    RecordsModule _records;
    Accounts _accounts;
    readonly List<int> _accountsMade = [];
    Drafts Hall => _module.Drafts;

    public DraftHallTests(Cards cards, ITestOutputHelper output)
    {
        (_cards, _output) = (cards, output);
        Start();
    }

    /// <summary>A server started, or started again on the same folder.</summary>
    void Start()
    {
        _module?.Dispose();
        _records?.Dispose();
        var settings = new DuelSettings { MatchesFolder = Path.Combine(_folder, "matches"), LogsFolder = Path.Combine(_folder, "games"), BotActionDelayMs = 0 };
        _matches = new MatchRegistry(new(_cards.Decks), settings, new NoHub(), new EngineInfo("test"), null);
        _module = new DraftModule(_cards.Store, _cards.Services.GetRequiredService<Calendar>(), _cards.Market, _cards.Pool, _cards.Services.GetRequiredService<CardCatalog>(), _cards.Decks, _matches);
        _records = new RecordsModule(_cards.Store, _cards.Services.GetRequiredService<Calendar>(), _module, settings, _cards.Decks);
        _matches.Restore();
    }

    public void Dispose()
    {
        _module.Dispose();
        foreach (var match in _matches.All.ToList())
            _matches.Discard(match.Id);
        _records.Dispose();
        foreach (var id in _begun)
            _cards.Store.End(id);
        foreach (var id in _accountsMade)
            _accounts.Delete(Visitor.Here, id);
        try
        {
            Directory.Delete(_folder, true);
        }
        catch (IOException)
        {
        }
    }

    int Begin(int coins = 5000)
    {
        var x = _cards.Begin(4, 7).Id;
        _begun.Add(x);
        if (coins > 0)
            _cards.Store.Grant(x, coins);
        return x;
    }

    static void Until(Func<bool> so, string what)
    {
        for (var i = 0; i < 6000; i++)
        {
            if (so())
                return;
            Thread.Sleep(20);
        }
        Assert.Fail(what);
    }

    static void Asked(MTGDuel.Server.Play.Match match)
    {
        for (var i = 0; i < 1500; i++)
        {
            if (match.Snapshot(0).Prompt is not null)
                return;
            Thread.Sleep(20);
        }
        Assert.Fail($"nothing was asked: {match.Status()} {match.Progress} {match.Status().Error}");
    }

    static int Refused(Action act) => Assert.Throws<RefusedException>(act).Message.Length;

    [Fact]
    public void A_pack_is_paid_for_kept_and_opened_once()
    {
        var x = Begin(1000);
        var packs = Hall.Packs(x);
        // Only Alpha is out.
        var alpha = Assert.Single(packs.Shelf);
        Assert.Equal(("lea", 1200, 0), (alpha.Set, packs.Coins, packs.Sealed.Count));
        Refused(() => Hall.Buy(x, new BuyPack("arn", 100)));
        Refused(() => Hall.Buy(x, new BuyPack("lea", alpha.Price - 1)));
        Hall.Buy(x, new BuyPack("lea", alpha.Price));
        packs = Hall.Buy(x, new BuyPack("lea", alpha.Price));
        Assert.Equal((1200 - 2 * alpha.Price, 2), (packs.Coins, Assert.Single(packs.Sealed).Count));
        var before = _cards.Store.Copies(x).Count;
        var id = packs.Sealed[0].Id;
        var opened = Hall.Open(x, id);
        Assert.Equal((15, 1), (opened.Cards.Count, Assert.Single(opened.Packs.Sealed).Count));
        var got = _cards.Store.Copies(x).Where(c => c.How == "pack").ToList();
        // Basic lands are nobody's: they are free.
        var lands = opened.Cards.Count(c => Starters.IsFree(c.Name));
        Assert.Equal((before + 15 - lands, 15 - lands), (_cards.Store.Copies(x).Count, got.Count));
        Assert.All(got, c => Assert.Equal(("lea", "Alpha", 0), (c.Set, c.From, c.Wear)));
        Assert.Equal(opened.Cards.Where(c => c.Foil).Select(c => c.Name).Order(), got.Where(c => c.Foil).Select(c => c.Name).Order());
        Refused(() => Hall.Open(x, id));
        Refused(() => Hall.Open(Begin(0), opened.Packs.Sealed[0].Id));
        var poor = Begin(0);
        if (alpha.Price > 200)
            Refused(() => Hall.Buy(poor, new BuyPack("lea", alpha.Price)));
        Assert.Equal(1, _cards.Ledger.Count(x, "opened", "alpha"));
        Assert.Equal(1, ((DraftsPart)_module.View(x)).Sealed);
    }

    /// <summary>Signs up, and picks and builds as anyone would.</summary>
    DraftView Drafted(int x, int games = 1)
    {
        var view = Hall.Begin(x, new SignUp("Nether Wallop", "lea", games));
        while (view.Phase == "picking")
            view = Hall.Take(x, new PickBody(view.Round, view.Pick, view.Pack[0].Name));
        return Hall.Submit(x, Hall.Suggest(x));
    }

    [Fact]
    public void Signing_up_costs_the_fee_and_every_card_picked_is_the_players()
    {
        var x = Begin();
        var offer = Assert.Single(Hall.Offers(x));
        Assert.Null(Hall.Current(x));
        Refused(() => Hall.Begin(x, new SignUp("Nether Wallop", "ice", 1)));
        Refused(() => Hall.Begin(Begin(0), new SignUp("Nether Wallop", "lea", 1)));
        var view = Hall.Begin(x, new SignUp("Nether Wallop", "lea", 3));
        Assert.Equal(("picking", 3, 1, 1, true, 15, 5200 - offer.Fee), (view.Phase, view.Games, view.Round, view.Pick, view.Left, view.Pack.Count, view.Coins));
        Refused(() => Hall.Begin(x, new SignUp("Nether Wallop", "lea", 1)));
        Assert.Equal(8, view.Table.Select(t => t.Name).Distinct().Count());
        var before = _cards.Store.Copies(x).Count;
        var first = view.Pack[0].Name;
        view = Hall.Take(x, new PickBody(1, 1, first));
        // A second click on the same pick takes nothing.
        Refused(() => Hall.Take(x, new PickBody(1, 1, first)));
        Refused(() => Hall.Submit(x, new DraftDeck([new("Forest", 40)])));
        // A server started again goes on where it was.
        Start();
        var again = Hall.Current(x);
        Assert.Equal(view.Pack, again.Pack);
        while (view.Phase == "picking")
        {
            Assert.Equal(before, _cards.Store.Copies(x).Count);
            view = Hall.Take(x, new PickBody(view.Round, view.Pick, view.Pack[0].Name));
        }
        // They are handed over once a match has been played.
        Assert.Equal(("building", 45, before), (view.Phase, view.Pool.Count, _cards.Store.Copies(x).Count));

        Refused(() => Hall.Submit(x, new DraftDeck([new("Forest", 39)])));
        Refused(() => Hall.Submit(x, new DraftDeck([new("Forest", 39), new("Tarmogoyf", 1)])));
        Refused(() => Hall.Submit(x, new DraftDeck([new("Forest", 41), new(view.Pool[0].Name, -1)])));
        Refused(() => Hall.Play(x));
        view = Hall.Submit(x, Hall.Suggest(x));
        Assert.Equal(("playing", 4, true, null), (view.Phase, view.Rounds[0].Tables.Count, view.CanPlay, view.Match));
        Hall.Play(x);
        Hall.GetUp(x);
        var drafted = _cards.Store.Copies(x).Where(c => c.How == "drafted").ToList();
        var picked = view.Pool.Count(c => !Starters.IsFree(c.Name));
        Assert.Equal((picked, "Nether Wallop"), (drafted.Count, drafted[0].From));
        Assert.Equal(view.Pool.Where(c => !Starters.IsFree(c.Name)).Select(c => (c.Name, c.Set)).Order(), drafted.Select(c => (c.Name, c.Set)).Order());
        Hall.Leave(x);
        Assert.Null(Hall.Current(x));
        Assert.Equal(picked, _cards.Store.Copies(x).Count(c => c.How == "drafted"));

        // Whoever goes home before the first match keeps what they took out of the first pack, and gets no prize.
        var early = Begin();
        view = Drafted(early);
        Hall.Leave(early);
        Assert.Null(Hall.Current(early));
        Assert.Equal(view.Pool.Take(15).Select(c => c.Name).Where(c => !Starters.IsFree(c)).Order(), _cards.Store.Copies(early).Where(c => c.How == "drafted").Select(c => c.Name).Order());
        Assert.Equal((view.Coins, 0), (_cards.Game.Open(early).Coins, _cards.Ledger.Count(early, "draft")));
    }

    [Fact]
    public void Three_rounds_are_played_whatever_happens_to_the_screen_and_the_place_is_paid_once()
    {
        var x = Begin();
        var view = Drafted(x);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var round = 1; round <= 3; round++)
        {
            Until(() => (view = Hall.Current(x)).Rounds.Count == round && view.CanPlay, "the round never came");
            _output.WriteLine($"round {round} after {clock.Elapsed.TotalSeconds:F1} s");
            view = Hall.Play(x);
            var match = _matches.Get(view.Match);
            Asked(match);
            Assert.Equal((20, view.Foe), (match.Snapshot(0).View.Players[0].Life, match.Seats[1].Name));
            Assert.Equal(view.Pool.Count(c => !Starters.IsFree(c.Name)), match.Status().Seats[0].Main.Concat(match.Status().Seats[0].Sideboard).Where(c => !Starters.IsFree(c.Name)).Sum(c => c.Count));
            // Asked for twice, it is the same match; and the deck stays as it is while it lasts.
            Assert.Equal(view.Match, Hall.Play(x).Match);
            Refused(() => Hall.Submit(x, Hall.Suggest(x)));
            if (round == 1)
            {
                // The server stops with nobody at the table and starts again: the match is still there, though it has no ante.
                var duels = new Duels(_cards.Game, _cards.Store, _matches);
                duels.Stop();
                Assert.Empty(_matches.All);
                duels.Restore();
                Assert.Equal(view.Match, Hall.Play(x).Match);
                match = _matches.Get(view.Match);
                Asked(match);
            }
            if (round == 2)
            {
                // Left alone long enough it is put by, and gone on with.
                _module.Tidy(DateTime.UtcNow.AddHours(1));
                Assert.Empty(_matches.All);
                Assert.True(Hall.Current(x).CanPlay);
                Assert.Equal(view.Match, Hall.Play(x).Match);
                Until(() => (match = _matches.Get(view.Match)).Snapshot(0).Prompt is not null, "it didn't go on");
            }
            if (round == 3)
            {
                // Closed under the player, by a server that stops, nobody has lost.
                _matches.Discard(view.Match);
                Thread.Sleep(300);
                Assert.True(Hall.Current(x).CanPlay);
                view = Hall.Play(x);
                match = _matches.Get(view.Match);
                Asked(match);
                Hall.GetUp(x);
            }
            else
            {
                match.Concede(0);
                Until(() => Hall.Current(x).Rounds[round - 1].Tables.Single(t => t.A == 0 || t.B == 0).Winner is > 0, "the match was never settled");
                // Getting up from it later, when the next round has been called, loses nothing.
                Until(() => Hall.Current(x).Rounds.Count == round + 1, "the next round was never called");
                if (round == 1)
                    Hall.GetUp(x);
                Assert.True(Hall.Current(x) is { CanPlay: true, Match: null });
            }
        }
        Until(() => (view = Hall.Current(x)).Phase == "over", "the tournament was never over");
        _output.WriteLine($"over after {clock.Elapsed.TotalSeconds:F1} s: {string.Join(", ", view.Standings.Select(s => $"{s.Best} {s.Name} {s.Won}-{s.Lost}"))}; {string.Join(", ", view.Rounds.SelectMany(r => r.Tables).CountBy(t => t.How))}");
        Assert.Equal((8, 8, 0), (view.Place, view.Standings[^1].Best, view.Standings[^1].Seat));
        var fee = Hall.Offers(x)[0].Fee;
        Assert.Equal(5200 - fee, view.Coins);
        Hall.GetUp(x);
        Assert.Equal(view.Coins, Hall.Current(x).Coins);
        Assert.Equal((1, 8), (_cards.Ledger.Count(x, "draft", "alpha"), _cards.Ledger.First(x, "draft").Get<int>("place")));
        Hall.Leave(x);
        Assert.Null(Hall.Current(x));
    }

    /// <summary>Somebody elsewhere with an account of their own, so that nothing here gets among what this computer's owner has drafted.</summary>
    Visitor Somebody()
    {
        _accounts ??= new Accounts(_cards.Store);
        var name = $"drafter-{Guid.NewGuid():N}"[..24];
        var id = _accounts.Create(new UserInput($"{name}@example.com", name));
        _accountsMade.Add(id);
        return new Visitor(id, name, false, $"{name}@example.com");
    }

    [Fact]
    public void From_the_menu_any_set_is_drafted_for_nothing_and_every_game_can_be_looked_at_again()
    {
        var (who, other) = (Somebody(), Somebody());
        var x = _records.Practice(who);
        Assert.Equal(x, _records.Practice(who));
        Assert.NotEqual(x, _records.Practice(other));
        Assert.True(_cards.Store.Owns(who, x) && !_cards.Store.Owns(other, x));
        // It is no game to go on with.
        Assert.Empty(_cards.Store.Players(who));
        var calendar = _cards.Services.GetRequiredService<Calendar>();
        Assert.Equal(calendar.Sets.Count, Hall.Offers(x).Count);
        var set = calendar.Sets[^1].Code;
        var view = Hall.Begin(x, new SignUp("Anywhere", set, 1, true));
        Assert.Equal((true, false, 0, Drafts.AtHome), (view.Practice, view.Lent, view.Coins, view.Town));
        Assert.Equal((set, true, false, null, 0), _records.All(who).Select(r => (r.Set, r.Menu, r.Over, r.Place, r.Matches.Count)).Single());
        while (view.Phase == "picking")
            view = Hall.Take(x, new PickBody(view.Round, view.Pick, view.Pack[0].Name));
        view = Hall.Submit(x, Hall.Suggest(x));
        for (var round = 1; round <= 3; round++)
        {
            Until(() => (view = Hall.Current(x)).Rounds.Count == round && view.CanPlay, "the round never came");
            view = Hall.Play(x);
            var match = _matches.Get(view.Match);
            Asked(match);
            // One is conceded and looked at a while longer, and the others are got up from.
            if (round == 1)
            {
                match.Concede(0);
                Until(() => _records.All(who)[0].Matches[0].Games.Count == 1, "the game was never written down");
            }
            Hall.GetUp(x);
        }
        Until(() => (view = Hall.Current(x)).Phase == "over", "the tournament was never over");
        Assert.Equal((8, null, 0), (view.Place, view.Prize, view.Coins));
        Hall.Leave(x);
        Assert.Empty(_cards.Store.Copies(x));
        Assert.Equal((0, 0), (Hall.Packs(x).Sealed.Count, _cards.Ledger.Count(x, "draft")));

        var record = Assert.Single(_records.All(who));
        Assert.Equal((true, 8, 3), (record.Over, record.Place, record.Matches.Count));
        Assert.Matches("^[WUBRG]{1,5}$", record.Colors);
        Assert.All(record.Matches, m => Assert.Equal((false, 0, 1, 1, false, true), (m.Won, m.GamesWon, m.GamesLost, m.Games.Count, m.Games[0].Won, m.Games[0].Replay)));
        Assert.Equal(record.Matches.Count, record.Matches.Select(m => m.Foe).Distinct().Count());
        Assert.Equal((view.Pool.Count, 40), (_records.One(who, record.Id).Pool.Count, _records.One(who, record.Id).Deck.Sum(c => c.Count)));
        foreach (var reveal in new[] { false, true })
        {
            using var zip = new System.IO.Compression.GZipStream(File.OpenRead(_records.Game(who, record.Matches[1].Games[0].Id, reveal)), System.IO.Compression.CompressionMode.Decompress);
            var frames = JsonDocument.Parse(zip).RootElement;
            Assert.True(frames.GetArrayLength() > 0);
            // One's own hand is open, and the other's only where that was asked for.
            var hands = frames[0].GetProperty("view").GetProperty("objects").EnumerateArray().Where(o => o.GetProperty("zone").GetString() == "Hand").ToLookup(o => o.GetProperty("hidden").GetBoolean());
            Assert.Equal((true, !reveal), (hands[false].Any(), hands[true].Any()));
        }
        // None of it is anybody else's.
        Assert.Empty(_records.All(other));
        Refused(() => _records.One(other, record.Id));
        Refused(() => _records.Game(other, record.Matches[0].Games[0].Id, true));
    }

    [Fact]
    public void The_drafts_of_a_game_are_remembered_when_the_game_is_forgotten()
    {
        var who = Somebody();
        var x = _cards.Begin(4, 7, who).Id;
        _cards.Store.Grant(x, 5000);
        _cards.Services.GetRequiredService<SavesModule>().Keep(x, new SaveNote("Old Thunder"));
        Drafted(x);
        Hall.Play(x);
        Asked(_matches.Get(Hall.Current(x).Match));
        Hall.GetUp(x);
        var before = Assert.Single(_records.All(who));
        Assert.Equal((false, "Old Thunder", "Nether Wallop", false), (before.Menu, before.Game, before.Town, before.Over));
        Assert.True(_cards.Store.End(x, drafts: true));
        var after = Assert.Single(_records.All(who));
        Assert.Equal((before.Id, false, "Old Thunder", true, 1), (after.Id, after.Menu, after.Game, after.Over, after.Matches[0].Games.Count));
        Assert.Empty(_cards.Store.Players(who));
        // It isn't in the way of the next one from the menu.
        Assert.Null(Hall.Current(_records.Practice(who)));
        // And nothing is left where that isn't wanted.
        var y = _cards.Begin(4, 7, who).Id;
        Hall.Begin(y, new SignUp("Nether Wallop", "lea", 1, true));
        Assert.Equal(2, _records.All(who).Count);
        _cards.Store.End(y);
        Assert.Single(_records.All(who));
    }

    [Fact]
    public void The_prize_for_a_place_is_packs_and_coins()
    {
        var x = Begin();
        var view = Drafted(x);
        var store = new DraftStore(_cards.Store);
        // The first round won, as it were: whoever goes home now is fourth at the worst.
        for (var tries = 0; ; tries++)
            try
            {
                var row = store.Current(x);
                var draft = Draft.Load(row.State);
                foreach (var table in draft.Now.ToList())
                    draft.Settle(table, table.A, 1, 0, "played");
                _cards.Store.Together(w => DraftStore.Update(w, row, draft, false));
                break;
            }
            catch (RefusedException) when (tries < 100)
            {
                // The others' games are being written down meanwhile.
                Thread.Sleep(50);
            }
        Hall.Leave(x);
        var prize = Prize.Of("4-3-2-2", 4);
        var packs = Hall.Packs(x);
        Assert.Equal((prize.Packs, "lea", view.Coins + prize.Coins), (Assert.Single(packs.Sealed).Count, packs.Sealed[0].Set, packs.Coins));
        Assert.Equal((4, 1), (_cards.Ledger.First(x, "draft").Get<int>("place"), _cards.Ledger.First(x, "draft").Get<int>("won")));
    }

    [Fact]
    public void Cards_laid_aside_stay_so_and_are_left_out_of_the_deck()
    {
        var x = Begin();
        Refused(() => Hall.Begin(x, new SignUp("Nether Wallop", "lea", 1, false, "9-9")));
        var view = Hall.Begin(x, new SignUp("Nether Wallop", "lea", 1, false, "8-4"));
        view = Hall.Take(x, new PickBody(view.Round, view.Pick, view.Pack[0].Name));
        Refused(() => Hall.LayAside(x, new AsideBody([1])));
        Assert.Equal([0], Hall.LayAside(x, new AsideBody([0, 0])).Aside);
        while (view.Phase == "picking")
            view = Hall.Take(x, new PickBody(view.Round, view.Pick, view.Pack[0].Name));
        Assert.Equal([0], view.Aside);
        // Of the first thirty not one is in a deck of the rest.
        view = Hall.LayAside(x, new AsideBody([.. Enumerable.Range(0, 15)]));
        var rest = view.Pool.Skip(15).GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.Count());
        Assert.All(Hall.Suggest(x, true).Main.Where(c => !Starters.IsFree(c.Name)), c => Assert.True(c.Count <= rest.GetValueOrDefault(c.Name)));
        Hall.Submit(x, Hall.Suggest(x));
        Refused(() => Hall.LayAside(x, new AsideBody([])));
        Hall.Leave(x);
    }

    [Fact]
    public void Lent_cards_go_back_but_for_the_three_one_chooses()
    {
        var x = Begin();
        var offer = Assert.Single(Hall.Offers(x)).Lent;
        var view = Hall.Begin(x, new SignUp("Nether Wallop", "lea", 1, true));
        Assert.Equal((5200 - offer.Fee, true, null), (view.Coins, view.Lent, view.Keep));
        while (view.Phase == "picking")
            view = Hall.Take(x, new PickBody(view.Round, view.Pick, view.Pack[0].Name));
        Assert.DoesNotContain(_cards.Store.Copies(x), c => c.How == "drafted");
        Refused(() => Hall.Keep(x, new KeepBody([0])));
        Hall.Submit(x, Hall.Suggest(x));
        // Whoever goes home after a match is last, and may still choose; nobody sits down to another draft before that.
        Hall.Play(x);
        Hall.GetUp(x);
        Hall.Leave(x);
        view = Hall.Current(x);
        Assert.Equal(("over", 8, 45, offer.Prizes[7].Free, true), (view.Phase, view.Place, view.Keep.Worth.Count, view.Keep.Free, ((DraftsPart)_module.View(x)).Choosing));
        Refused(() => Hall.Begin(x, new SignUp("Nether Wallop", "lea", 1, true)));
        Refused(() => Hall.Keep(x, new KeepBody([0, 1, 2, 3])));
        var dear = Enumerable.Range(0, 45).MaxBy(n => view.Keep.Worth[n]);
        int[] chosen = [dear, .. Enumerable.Range(0, 45).Where(n => n != dear && !Starters.IsFree(view.Pool[n].Name)).Take(2)];
        var owed = chosen.Sum(n => Math.Max(0, view.Keep.Worth[n] - view.Keep.Free));
        var after = Hall.Keep(x, new KeepBody(chosen));
        Assert.Equal((view.Coins - owed, null), (after.Coins, after.Keep));
        Assert.Equal(chosen.Select(n => view.Pool[n].Name).Order(), _cards.Store.Copies(x).Where(c => c.How == "kept" && c.From == "Nether Wallop").Select(c => c.Name).Order());
        Refused(() => Hall.Keep(x, new KeepBody([5])));
        Hall.Leave(x);
        Assert.Null(Hall.Current(x));
        // One that is left before a match has been played is lost, and nothing is chosen.
        view = Hall.Begin(x, new SignUp("Nether Wallop", "lea", 1, true));
        while (view.Phase == "picking")
            view = Hall.Take(x, new PickBody(view.Round, view.Pick, view.Pack[0].Name));
        Hall.Submit(x, Hall.Suggest(x));
        Hall.Leave(x);
        Assert.Null(Hall.Current(x));
    }

    [Fact]
    public void Loose_cards_are_the_players_at_once()
    {
        var x = Begin(1000);
        var alpha = Assert.Single(Hall.Packs(x).Shelf);
        var before = _cards.Store.Copies(x).Count;
        Refused(() => Hall.Loose(x, new BuyPack("lea", alpha.LoosePrice - 5)));
        var got = Hall.Loose(x, new BuyPack("lea", alpha.LoosePrice));
        Assert.Equal((alpha.LooseCards, 1200 - alpha.LoosePrice, before + 3), (got.Cards.Count, got.Packs.Coins, _cards.Store.Copies(x).Count));
    }

    [Fact]
    public async Task The_page_gets_all_of_it_as_json()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        _module.Map(app.MapGroup("/api/world"));
        await app.StartAsync();
        var x = Begin();
        using var http = new HttpClient { BaseAddress = new Uri($"{app.Urls.First()}/api/world/players/{x}/") };
        async Task<JsonElement> Post(string to, object body = null)
        {
            var answer = await http.PostAsJsonAsync(to, body ?? new { });
            Assert.True(answer.IsSuccessStatusCode, $"{to}: {answer.StatusCode} {await answer.Content.ReadAsStringAsync()}");
            return JsonDocument.Parse(await answer.Content.ReadAsStringAsync() is { Length: > 0 } text ? text : "null").RootElement;
        }
        var packs = await http.GetFromJsonAsync<JsonElement>("packs");
        packs = await Post("packs/buy", new { set = "lea", price = packs.GetProperty("shelf")[0].GetProperty("price").GetInt32() });
        var opened = await Post($"packs/{packs.GetProperty("sealed")[0].GetProperty("id").GetInt32()}/open");
        Assert.Equal(15, opened.GetProperty("cards").GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await http.GetAsync("draft")).StatusCode);
        Assert.Equal(8, (await http.GetFromJsonAsync<JsonElement>("draft/offers"))[0].GetProperty("splits")[0].GetProperty("prizes").GetArrayLength());
        var view = await Post("draft", new { town = "Lower Slaughter", set = "lea", games = 1 });
        while (view.GetProperty("phase").GetString() == "picking")
            view = await Post("draft/pick", new { round = view.GetProperty("round").GetInt32(), pick = view.GetProperty("pick").GetInt32(), name = view.GetProperty("pack")[0].GetProperty("name").GetString() });
        view = await Post("draft/deck", await http.GetFromJsonAsync<JsonElement>("draft/suggest"));
        Assert.Equal("First round", view.GetProperty("rounds")[0].GetProperty("tables")[0].GetProperty("for").GetString());
        view = await Post("draft/match");
        Assert.NotNull(_matches.Get(view.GetProperty("match").GetString()));
        view = await Post("draft/match/leave");
        Assert.Equal(JsonValueKind.Null, view.GetProperty("match").ValueKind);
        Assert.True((await http.GetStringAsync("draft")).Length < 40_000);
        await Post("draft/leave");
    }
}
