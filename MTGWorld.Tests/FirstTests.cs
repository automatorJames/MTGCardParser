using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class FirstTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    readonly SavesModule _saves = cards.Services.GetRequiredService<SavesModule>();

    PlayerView Begin(int color = 4)
    {
        var x = cards.Game.Begin(color, 7);
        _begun.Add(x.Id);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    SavedGame Of(int id) => _saves.Games(Visitor.Here).Single(x => x.Id == id);

    [Fact]
    public void The_little_ones_play_forty_cards_that_are_out_and_that_a_new_player_can_use()
    {
        Assert.Equal(5, Young.All.Count);
        for (var color = 0; color < 5; color++)
        {
            var deck = Young.All[color].Deck;
            Assert.Equal(40, deck.Sum(x => x.Count));
            Assert.Empty(cards.Pool.Problems(deck, []));
            Assert.Equal(24, deck.Single(x => x.Name == Starters.Basics[color]).Count);
            Assert.All(deck.Where(x => !Starters.IsFree(x.Name)), x =>
            {
                Assert.True(cards.Services.GetRequiredService<ICalendar>().IsOut(x.Name, 0), x.Name);
                Assert.Equal(["WUBRG"[color].ToString()], cards.Pool.Card(x.Name).Colors);
                Assert.True(cards.Market.Of(x.Name) is { Price: > 0 and < Market.Precious }, x.Name);
            });
            Assert.Same(Young.All[color], Rivals.Of(Young.All[color].Name));
        }
        Assert.DoesNotContain(Rivals.All, x => Young.Of(x.Name) is not null || Young.All.Any(y => y.DeckName == x.DeckName));
        Assert.Null(Rivals.Of(null));
    }

    [Fact]
    public void A_saved_game_has_a_name_a_place_and_the_time_it_has_been_played()
    {
        var x = Begin(2);
        Assert.Equal((null, null, 0, 1, 37), (Of(x.Id).Name, Of(x.Id).Place, Of(x.Id).Seconds, Of(x.Id).Sets, Of(x.Id).Cards));
        _saves.Keep(x.Id, new SaveNote("  Morwen the Punctual "));
        _saves.Keep(x.Id, new SaveNote(Place: "Gloamstead", More: 45));
        _saves.Keep(x.Id, new SaveNote(More: 30));
        Assert.Equal(("Morwen the Punctual", "Gloamstead", 75), (Of(x.Id).Name, Of(x.Id).Place, Of(x.Id).Seconds));
        _saves.Keep(x.Id, new SaveNote(new string('a', 90), More: 1_000_000));
        Assert.Equal((SavesModule.Longest, 75 + SavesModule.Most), (Of(x.Id).Name.Length, Of(x.Id).Seconds));
        cards.Game.Release(x.Id);
        Assert.Equal(2, Of(x.Id).Sets);
        Assert.Throws<RefusedException>(() => _saves.Keep(x.Id, new SaveNote("   ")));
        Assert.Throws<RefusedException>(() => _saves.Keep(-1, new SaveNote("Nobody")));
    }

    [Fact]
    public void A_game_from_before_anyone_kept_count_has_been_played_as_long_as_its_sun_has_gone_round()
    {
        var x = Begin();
        cards.Store.Together(w => w.Put(x.Id, "world", """{"time":1234.56}"""));
        Assert.Equal(1234, Of(x.Id).Seconds);
        _saves.Keep(x.Id, new SaveNote(More: 6));
        Assert.Equal((null, 1240), (Of(x.Id).Name, Of(x.Id).Seconds));
    }
}
