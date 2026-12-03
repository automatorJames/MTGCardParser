using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGEngine.Tests;

public class DeckModelTests
{
    static readonly CardDefinition Elf = Cards.Vanilla("Elf", "{G}", 1, 1);
    static readonly CardDefinition Goblin = Cards.Vanilla("Goblin", "{R}", 1, 1);
    static readonly CardDefinition Troll = Cards.Vanilla("Troll", "{1}{G}", 3, 3);

    static Deck List(string archetype, params (CardDefinition Card, int Count)[] cards) =>
        new(archetype, cards.SelectMany(x => Enumerable.Repeat(x.Card, x.Count)).ToImmutableList());

    static readonly DeckModel Model = new([
        List("Elves", (Elf, 20), (Cards.Basic("Forest"), 20)),
        List("Elves", (Elf, 16), (Troll, 4), (Cards.Basic("Forest"), 20)),
        List("Goblins", (Goblin, 20), (Cards.Basic("Mountain"), 20)),
    ]);

    [Fact]
    public void WithNothingSeenEachArchetypeIsEquallyLikely()
    {
        var weights = Model.Weights(new Dictionary<string, int>());
        Assert.Equal(0.25, weights[0], 6);
        Assert.Equal(0.25, weights[1], 6);
        Assert.Equal(0.5, weights[2], 6);
    }

    [Fact]
    public void SeenCardsPointToTheListsThatHaveThem()
    {
        var elves = Model.Weights(new Dictionary<string, int> { ["Elf"] = 2 });
        Assert.True(elves[2] < 0.001);
        // A Troll is in one Elves list only; a card no list has still leaves the nearest list likely.
        var troll = Model.Weights(new Dictionary<string, int> { ["Elf"] = 1, ["Troll"] = 1 });
        Assert.True(troll[1] > 0.95);
        var brew = Model.Weights(new Dictionary<string, int> { ["Goblin"] = 3, ["Elf"] = 1 });
        Assert.True(brew[2] > 0.9);
    }

    [Fact]
    public void DealingLeavesOutTheCardsSeen()
    {
        var you = new PlayerId(0);
        var opponent = new PlayerId(1);
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)),
            Cards.DeckOf("B", (Goblin, 20), (Cards.Basic("Mountain"), 20)),
            new PassiveAgent(), new PassiveAgent());
        foreach (var goblin in game.State.Player(opponent).Library.Where(id => game.State.Object(id).Card.Name == "Goblin").Take(5).ToList())
            game.MoveToZone(goblin, Zone.Battlefield, opponent);

        var hidden = game.State.Player(opponent).Hand.Count + game.State.Player(opponent).Library.Count;
        var dealt = Model.Deal(game.State, you, opponent, hidden, new Random(1));
        Assert.Equal(hidden, dealt.Count);
        Assert.Equal(15, dealt.Count(x => x.Name == "Goblin"));
        Assert.Equal(20, dealt.Count(x => x.Name == "Mountain"));
    }
}
