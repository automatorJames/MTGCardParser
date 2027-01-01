using MTGDuel.Server.Decks;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Which card comes into a deck for one that was lost.</summary>
[Collection(WithCards.Name)]
public sealed class StandInTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    static int _id = 1;
    static Copy Own(string name, bool stored = false, int wear = 0) => new(_id++, name, "lea", false, false, wear, stored, 0, 0, DateTime.UtcNow, "found", null, 0, 0);
    static List<Copy> Several(params string[] names) => [.. names.Select(x => Own(x))];

    static readonly DeckEntry[] Red = [new("Mountain", 17), new("Hill Giant", 1), new("Lightning Bolt", 4)];

    StandIn For(string lost, IReadOnlyList<Copy> owned, IReadOnlyList<DeckEntry> main = null, IReadOnlyList<DeckEntry> side = null) =>
        StandIns.For(cards.Pool.Card(lost), main ?? Red, side ?? [], owned, cards.Pool.Card, cards.Market.Worth, 3);

    [Fact]
    public void The_closest_there_is_comes_in()
    {
        // A red creature for four mana is lost. Each time the best one is taken away, the next has to do.
        List<Copy> owned = Several("Hill Giant", "Roc of Kher Ridges", "Gray Ogre", "Stone Rain", "Obsianus Golem", "Sol Ring", "Craw Wurm", "Underground Sea");
        foreach (var (card, likeness, why) in new[]
        {
            ("Hill Giant", Likeness.Same, "Another copy of the same card."),
            ("Roc of Kher Ridges", Likeness.TypeColorsCost, "Also a red creature for 4 mana."),
            ("Gray Ogre", Likeness.TypeColors, "Also a red creature, but for 3 mana."),
            ("Stone Rain", Likeness.Colors, "Also red: a red sorcery for 3 mana."),
            ("Obsianus Golem", Likeness.Type, "Your deck can play it: a colorless creature for 6 mana."),
            ("Sol Ring", Likeness.Any, "Your deck can play it: an artifact for 1 mana."),
            // Neither what is of another color nor a land is any use for it.
            ("Mountain", Likeness.Land, "You have no card to spare that this deck can play, and basic lands are free."),
        })
        {
            var x = For("Hill Giant", owned);
            Assert.Equal((card, likeness, why), (x.Card, x.Likeness, x.Why));
            owned.RemoveAll(c => c.Name == card);
        }
    }

    [Fact]
    public void Only_a_copy_that_is_free_comes_in()
    {
        // On a shelf in the shop, too ragged, in the deck already, or beside it.
        Assert.Equal("Mountain", For("Hill Giant", [Own("Gray Ogre", stored: true), Own("Stone Rain", wear: 100), .. Several("Lightning Bolt", "Lightning Bolt", "Lightning Bolt", "Lightning Bolt")]).Card);
        Assert.Equal("Mountain", For("Hill Giant", Several("Gray Ogre"), side: [new("Gray Ogre", 1)]).Card);
        // Four are the most of a card, however many the player has.
        Assert.Equal("Mountain", For("Hill Giant", Several("Lightning Bolt", "Lightning Bolt", "Lightning Bolt", "Lightning Bolt", "Lightning Bolt")).Card);
        Assert.Equal("Lightning Bolt", For("Hill Giant", Several("Lightning Bolt", "Lightning Bolt"), [new("Mountain", 17), new("Hill Giant", 1), new("Lightning Bolt", 1)]).Card);
        // With one of three gone, two others are no replacement for it: the deck has them already.
        Assert.Equal("Gray Ogre", For("Hill Giant", Several("Hill Giant", "Hill Giant", "Gray Ogre"), [new("Mountain", 17), new("Hill Giant", 3)]).Card);
        // Of two that are as close, the one that is worth more.
        Assert.Equal("Wheel of Fortune", For("Stone Rain", Several("Shatter", "Wheel of Fortune", "Tunnel"), [new("Mountain", 17), new("Stone Rain", 1)]).Card);
    }

    [Fact]
    public void A_land_comes_in_for_a_land()
    {
        DeckEntry[] main = [new("Island", 9), new("Swamp", 4), new("Underground Sea", 1), new("Air Elemental", 1), new("Bog Wraith", 4)];
        Assert.Equal("Underground River", For("Underground Sea", Several("Taiga", "Underground River", "Mishra's Factory", "Bog Wraith"), main).Card);
        Assert.Equal("Mishra's Factory", For("Underground Sea", Several("Taiga", "Mishra's Factory", "Bog Wraith"), main).Card);
        // Most of it asks for black mana, and most of its lands are blue.
        Assert.Equal(("Swamp", null), For("Underground Sea", Several("Taiga", "Bog Wraith"), main) is var x ? (x.Card, x.Copy) : default);
    }

    [Fact]
    public void The_swap_is_made_once_and_leaves_the_deck_whole()
    {
        var x = cards.Begin(3, 7);
        _begun.Add(x.Id);
        var module = new StandInModule(cards.Store, cards.Game, cards.Market, cards.Pool);
        // One more than the player has: the one that is lost. It is one without a spare among the cards that came with the deck.
        var (deck, own) = (x.Decks[0], cards.Store.Copies(x.Id));
        var lost = deck.Main.First(c => !Starters.IsFree(c.Name) && own.Count(o => o.Name == c.Name) == c.Count).Name;
        cards.Store.Together(w => w.Gain(x.Id, new NewCopy("Sol Ring", "found")));
        var copy = own.First(c => c.Name == lost).Id;
        var ante = cards.Store.Stake(x.Id, "Juggernaut", lost, "Juggernaut", "m-" + x.Id, new Staked([copy], copy, deck.Id, deck.Name, "The Gatekeeper", 1, null));
        Assert.Throws<RefusedException>(() => module.For(x.Id, ante));
        Assert.True(cards.Store.Settle(x.Id, ante, false));
        Assert.NotEmpty(cards.Game.Decks(x.Id)[0].Problems);
        var view = module.For(x.Id, ante);
        Assert.Equal((lost, false), (view.Lost, view.Done));
        Assert.Contains("can", Assert.Throws<RefusedException>(() => module.Swap(x.Id, ante, "Black Lotus")).Message);
        var after = module.Swap(x.Id, ante, view.Card);
        int Of(DeckView d, string name) => d.Main.Where(c => c.Name == name).Sum(c => c.Count);
        Assert.Equal((Of(deck, lost) - 1, Of(deck, view.Card) + 1), (Of(after.Decks[0], lost), Of(after.Decks[0], view.Card)));
        Assert.Empty(after.Decks[0].Problems);
        Assert.Equal((0, deck.Main.Sum(c => c.Count)), (cards.Game.Carried(x.Id).Short, after.Decks[0].Main.Sum(c => c.Count)));
        Assert.Equal(after.Decks[0].Main, module.Swap(x.Id, ante, view.Card).Decks[0].Main);
        Assert.Throws<RefusedException>(() => module.Swap(x.Id, ante, "Black Lotus"));
        Assert.Equal((view.Card, true), (module.For(x.Id, ante).Card, module.For(x.Id, ante).Done));
    }

    [Fact]
    public void Nothing_is_to_be_done_where_there_is_another_copy_or_the_deck_was_changed()
    {
        var x = cards.Begin(3, 7);
        _begun.Add(x.Id);
        var module = new StandInModule(cards.Store, cards.Game, cards.Market, cards.Pool);
        var deck = x.Decks[0];
        var lost = deck.Main.First(c => !Starters.IsFree(c.Name)).Name;
        cards.Store.Together(w => w.Gain(x.Id, new NewCopy(lost, "found")));
        var copy = cards.Store.Copies(x.Id).First(c => c.Name == lost).Id;
        var ante = cards.Store.Stake(x.Id, "Juggernaut", lost, "Juggernaut", "m-" + x.Id, new Staked([copy], copy, deck.Id, deck.Name, "The Gatekeeper", 1, null));
        cards.Store.Settle(x.Id, ante, false);
        Assert.Equal((lost, "Same", true), module.For(x.Id, ante) is var same ? (same.Card, same.Likeness, same.Done) : default);
        Assert.Equal(deck.Main, module.Swap(x.Id, ante, lost).Decks[0].Main);
        cards.Game.Save(x.Id, deck.Id, new DeckBody(deck.Name, [.. deck.Main.Where(c => c.Name != lost)], [], ""));
        Assert.Null(module.For(x.Id, ante).Card);
        Assert.Contains("any more", Assert.Throws<RefusedException>(() => module.Swap(x.Id, ante, lost)).Message);
        // What was won or never lost has nothing to put in for it.
        Assert.Throws<RefusedException>(() => module.For(x.Id, ante + 1_000_000));
    }
}
