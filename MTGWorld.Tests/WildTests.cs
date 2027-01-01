using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Surprises on the road. A duel is settled here as if it had been played: what comes of it is all that matters.</summary>
[Collection(WithCards.Name)]
public sealed class WildTests(Cards cards) : IDisposable
{
    const string Bears = "Grizzly Bears", Angel = "Serra Angel";
    readonly List<int> _begun = [];
    readonly WildModule _wild = cards.Services.GetRequiredService<WildModule>();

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

    PlayerView Now(int player) => cards.Game.Now(player);
    WildView Wild(int player) => (WildView)Now(player).Parts["wild"];
    IReadOnlyList<Copy> Copies(int player, string name) => [.. cards.Store.Copies(player).Where(x => x.Name == name)];

    /// <summary>A duel for these cards, with whoever is known by that key, if one is; staked is the player's copy.</summary>
    void Duel(int player, bool? won, string yours, string theirs, string key = null, string rival = Angel, int? staked = null, string foe = "the Serra Angel", string kind = Balance.Road)
    {
        var ante = cards.Store.Stake(player, rival, yours, theirs, Guid.NewGuid().ToString("N"), new Staked([], staked ?? Copies(player, yours).FirstOrDefault()?.Id, null, "Deck", foe, 3, null, Kind: kind, Key: key));
        if (won is { } decided)
            cards.Store.Settle(player, ante, decided);
        else
            cards.Store.Draw(player, ante, null);
    }

    int Give(int player, string name, bool foil = false, int wear = 0) => cards.Store.Together(w => w.Gain(player, new NewCopy(name, "found", Set: "lea", Foil: foil, Wear: wear)));
    void Until(int player, Func<WildView, bool> so, Action<int> act, int most = 80)
    {
        for (var i = 0; i < most; i++)
        {
            if (so(Wild(player)))
                return;
            act(player);
        }
        Assert.Fail("It never came.");
    }

    [Fact]
    public void A_shiny_creature_turns_up_after_some_duels_and_its_own_card_is_won_as_good_as_new()
    {
        var x = Begin();
        Assert.Null(Wild(x.Id).Shiny);
        Assert.Throws<RefusedException>(() => _wild.Meet(x.Id, new Challenge(Angel, null, 3, 20, Place: "shiny/1")));
        var duels = 0;
        Until(x.Id, w => w.Shiny is not null, p => { Duel(p, null, "Forest", "Plains"); duels++; });
        Assert.InRange(duels, WildModule.FirstShiny.Least, WildModule.FirstShiny.Most);
        var met = _wild.Meet(x.Id, new Challenge(Angel, "Whoever", 3, 20, Place: "shiny/1"));
        Assert.Equal((Angel, "Shiny Serra Angel", Angel, "shiny/1"), (met.Rival, met.Foe, met.Stake, met.Key));
        // One of a set that isn't out has no business here.
        Assert.Throws<RefusedException>(() => _wild.Meet(x.Id, new Challenge("Juz\u00e1m Djinn", null, 3, 20, Place: "shiny/1")));
        // Nobody wins, and it is still about.
        Duel(x.Id, null, "Forest", Angel, met.Key);
        Assert.Equal(1, Wild(x.Id).Shiny);
        Duel(x.Id, true, "Forest", Angel, met.Key);
        Assert.Contains(Copies(x.Id, Angel), c => c is { Wear: 0, How: "won" } && c.Foil == Condition.Foils);
        Assert.Null(Wild(x.Id).Shiny);
        Assert.Throws<RefusedException>(() => _wild.Meet(x.Id, new Challenge(Angel, null, 3, 20, Place: "shiny/1")));
    }

    [Fact]
    public void Whoever_wins_a_card_has_it_and_gives_it_back_just_as_it_was()
    {
        var x = Begin();
        var id = Give(x.Id, "Shivan Dragon", foil: true, wear: 12);
        cards.Store.Together(w => w.Execute("update WorldCopy set Played = 9, Won = 4 where CopyId = @id; insert WorldScar (PlayerId, CopyId, Kind, [By], At) values (@player, @id, 'bite', 'a goblin', sysutcdatetime())", new { id, player = x.Id }));
        Duel(x.Id, false, "Shivan Dragon", Bears, staked: id);
        // (The first cards may hold another of the name.)
        Assert.DoesNotContain(Copies(x.Id, "Shivan Dragon"), c => c.Played == 9);
        var away = Assert.Single(Wild(x.Id).Away);
        Assert.Equal((Angel, "the Serra Angel", "Shivan Dragon", 12, Condition.Foils), (away.Creature, away.Foe, away.Cards[0].Name, away.Cards[0].Wear, away.Cards[0].Foil));

        // It is met again, wins again, and has two.
        var met = _wild.Meet(x.Id, new Challenge("Anything", "Serra Angel", 1, 20, Place: $"away/{away.Id}"));
        Assert.Equal((Angel, "Shivan Dragon", 3), (met.Rival, met.Stake, met.Strength));
        var lost = Give(x.Id, "Lightning Bolt");
        Duel(x.Id, false, "Lightning Bolt", met.Stake, met.Key, staked: lost);
        Assert.Equal(["Shivan Dragon", "Lightning Bolt"], Assert.Single(Wild(x.Id).Away).Cards.Select(c => c.Name));

        Duel(x.Id, true, "Forest", met.Stake, met.Key);
        var back = Assert.Single(Copies(x.Id, "Shivan Dragon"), c => c.Played == 9);
        Assert.Equal((Condition.Foils, 9, 4, "lea"), (back.Foil, back.Played, back.Won, back.Set));
        Assert.InRange(back.Wear, 12, 14);
        Assert.Contains("won it from you", back.From);
        Assert.NotEmpty(Copies(x.Id, "Lightning Bolt"));
        Assert.Contains(((ThingsView)Now(x.Id).Parts["things"]).Scars, s => s.Copy == back.Id && s.Kind == "bite");
        Assert.Empty(Wild(x.Id).Away);
        Assert.Throws<RefusedException>(() => _wild.Meet(x.Id, new Challenge(Angel, null, 1, 20, Place: $"away/{away.Id}")));
        Assert.Equal(2, cards.Ledger.Count(x.Id, "revenge"));
    }

    [Fact]
    public void No_card_is_ever_lost_for_good_however_many_creatures_have_one()
    {
        var x = Begin();
        var names = new[] { "Air Elemental", "Black Knight", "Craw Wurm", "Fear", "Giant Growth", "Hill Giant", "Mahamoti Djinn", "Nightmare" };
        foreach (var name in names)
            Duel(x.Id, false, name, Bears, staked: Give(x.Id, name));
        var away = Wild(x.Id).Away;
        Assert.Equal(WildModule.MostAway, away.Count);
        Assert.Equal(names.Order(), away.SelectMany(a => a.Cards).Select(c => c.Name).Order());
        // A bounty's creature, a guardian or a robber isn't one that got away. Nor is a land a loss.
        Duel(x.Id, false, "Fog", Bears, key: "bounty/1", staked: Give(x.Id, "Fog"));
        Duel(x.Id, false, "Fog", Bears, staked: Give(x.Id, "Fog"), kind: Balance.Guardian);
        Duel(x.Id, false, "Forest", Bears);
        Assert.Equal(names.Length, Wild(x.Id).Away.Sum(a => a.Cards.Count));
    }

    [Fact]
    public void A_shiny_creature_that_wins_is_at_large_with_the_card_and_shines_on()
    {
        var x = Begin();
        Until(x.Id, w => w.Shiny is not null, p => Duel(p, null, "Forest", "Plains"));
        Duel(x.Id, false, "Fog", Angel, "shiny/1", staked: Give(x.Id, "Fog"));
        Assert.Null(Wild(x.Id).Shiny);
        var away = Assert.Single(Wild(x.Id).Away);
        Assert.True(away.Shiny);
        var had = Copies(x.Id, Angel).Count;
        Duel(x.Id, true, "Forest", "Fog", $"away/{away.Id}");
        Assert.Equal(had + 1, Copies(x.Id, Angel).Count);
        Assert.Contains(Copies(x.Id, Angel), c => c.Wear == 0 && c.Foil == Condition.Foils);
    }

    [Fact]
    public void Maps_come_with_wins_and_finds_and_are_dug_up_once()
    {
        var x = Begin();
        var wins = 0;
        Until(x.Id, w => w.Scraps.Count > 0, p => { Duel(p, true, "Forest", "Forest"); wins++; });
        Assert.InRange(wins, WildModule.FirstMap.Least, WildModule.FirstMap.Most);
        var scrap = Wild(x.Id).Scraps[0];
        Assert.True(cards.Market.Of(scrap.Card).Rarity >= 1 && cards.Calendar.IsOut(scrap.Card, 0));
        var had = (cards: Copies(x.Id, scrap.Card).Count, Now(x.Id).Coins);
        var dug = _wild.Dig(x.Id, scrap.Id);
        Assert.Equal((scrap.Card, had.cards + 1, had.Coins + dug.Coins), (dug.Card, Copies(x.Id, scrap.Card).Count, dug.Player.Coins));
        Assert.Empty(Wild(x.Id).Scraps);
        Assert.Throws<RefusedException>(() => _wild.Dig(x.Id, scrap.Id));
        var other = Begin();
        for (var i = 0; i < 60; i++)
            cards.Game.Find(other.Id, new Found(0, null));
        Assert.Equal(WildModule.MostMaps, Wild(other.Id).Scraps.Count);
        Assert.Throws<RefusedException>(() => _wild.Dig(x.Id, Wild(other.Id).Scraps[0].Id));
    }

    [Fact]
    public void Double_or_nothing_is_for_the_card_just_won_against_one_worth_as_much_or_more()
    {
        var x = Begin();
        var asked = 0;
        for (var i = 0; i < 60; i++)
        {
            Duel(x.Id, true, "Forest", Bears);
            asked += Wild(x.Id).Dare is null ? 0 : 1;
        }
        Assert.InRange(asked, 1, 30);
        Until(x.Id, w => w.Dare is not null, p => Duel(p, true, "Forest", Bears), 200);
        var dare = Wild(x.Id).Dare;
        Assert.Equal((Bears, 1, "Serra Angel"), (dare.Card, dare.Round, dare.Foe));
        Assert.True(cards.Market.Of(dare.Theirs).Price >= cards.Market.Of(Bears).Price);
        var met = _wild.Meet(x.Id, new Challenge("Anything", null, 1, 20, Place: $"dare/{dare.Id}"));
        Assert.Equal((Angel, dare.Theirs, dare.Copy), (met.Rival, met.Stake, met.Risk.Id));
        // What was won is lost again, and only that; and it is at large, like any card that was lost.
        var had = Copies(x.Id, Bears).Count;
        Duel(x.Id, false, Bears, dare.Theirs, met.Key, staked: dare.Copy);
        Assert.Equal(had - 1, Copies(x.Id, Bears).Count);
        Assert.DoesNotContain(Copies(x.Id, Bears), c => c.Id == dare.Copy);
        Assert.Null(Wild(x.Id).Dare);
        Assert.Equal(Bears, Wild(x.Id).Away[^1].Cards[^1].Name);

        // Won, it may be asked again, but not more than so often.
        for (var i = 0; i < 40; i++)
        {
            Until(x.Id, w => w.Dare is not null, p => Duel(p, true, "Forest", Bears), 200);
            while (Wild(x.Id).Dare is { } next)
            {
                Assert.InRange(next.Round, 1, WildModule.Rounds);
                Duel(x.Id, true, next.Card, next.Theirs, $"dare/{next.Id}", staked: next.Copy);
                if (Wild(x.Id).Dare is { Round: 1 })
                    break;
            }
        }
        Until(x.Id, w => w.Dare is not null, p => Duel(p, true, "Forest", Bears), 200);
        _wild.Decline(x.Id, Wild(x.Id).Dare.Id);
        Assert.Null(Wild(x.Id).Dare);
    }

    [Fact]
    public void Each_ring_of_stones_gives_one_card()
    {
        var x = Begin();
        var got = _wild.Sung(x.Id, 31, new Random(1));
        Assert.NotNull(got.Card);
        Assert.Contains(Copies(x.Id, got.Card), c => c.Id == got.Copy && c.From.Contains("stones"));
        Assert.Null(_wild.Sung(x.Id, 31, new Random(2)).Card);
        Assert.NotNull(_wild.Sung(x.Id, 32, new Random(3)).Card);
        Assert.Equal([31, 32], Wild(x.Id).Stones.Order());
    }

    [Fact]
    public void Every_cat_is_counted_once_however_often_it_is_petted_and_now_and_then_one_brings_something()
    {
        var x = Begin(4);
        WonderView Pet(int n) => _wild.Pet(x.Id, new Petting($"town/{n}", $"Cat {n}", n % 4, "Nowhere"), new Random(n));
        // It may be among the cards one sets out with, and a cat brings only what one hasn't got.
        cards.Store.Together(w => w.Execute("delete WorldCopy where PlayerId = @Id and Name = 'Savannah Lions'", new { x.Id }));
        Assert.Null(Pet(1).Card);
        Pet(1);
        Assert.Equal((1, 2), (Wild(x.Id).Cats.Count, Wild(x.Id).Cats[0].Times));
        Assert.Equal(["Savannah Lions"], _wild.Cats(0));
        Assert.True(_wild.Cats(29).Count > 8);
        var second = Pet(2);
        // The only cat that is out at first; the next time there is none left, and it is coins.
        Assert.Equal("Savannah Lions", second.Card);
        Assert.Equal(5, Wild(x.Id).NextCat);
        for (var n = 3; n < 5; n++)
            Assert.Equal((null, 0), (Pet(n).Card, Pet(n).Coins));
        Assert.True(Pet(5).Coins > 0);
        Assert.Throws<RefusedException>(() => _wild.Pet(x.Id, new Petting("", "Dog", 0, ""), Random.Shared));
    }
}
