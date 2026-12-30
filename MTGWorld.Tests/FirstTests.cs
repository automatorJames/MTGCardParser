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
        var x = cards.Begin(color, 7);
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
    public void The_cousin_plays_forty_cards_that_are_out_and_a_new_player_begins_without_a_coin()
    {
        var deck = FirstModule.Cousin.Deck;
        Assert.Equal(40, deck.Sum(x => x.Count));
        Assert.Empty(cards.Pool.Problems(deck, []));
        Assert.All(deck, x => Assert.True(Starters.IsFree(x.Name) || cards.Services.GetRequiredService<ICalendar>().IsOut(x.Name, 0), x.Name));
        Assert.DoesNotContain(Rivals.All, x => x.Name == FirstModule.Cousin.Name || x.DeckName == FirstModule.Cousin.DeckName);
        Assert.Null(Rivals.Of(null));
        var x = cards.Game.Begin(1, 7);
        _begun.Add(x.Id);
        Assert.Equal((0, 0), (x.Coins, cards.Game.Open(x.Id).Coins));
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
