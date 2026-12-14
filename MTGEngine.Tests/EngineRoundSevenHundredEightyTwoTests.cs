using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eighty-two: combat probes, all passing, kept as regression tests. Double strike with and without
/// trample after its blocker dies in the first-strike step, deathtouch with trample assigning 1, a first-strike blocker killing first,
/// menace against one blocker and two, trample over two blockers, and lifelink on both of a double striker's hits.
/// </summary>
public sealed class EngineRoundSevenHundredEightyTwoTests
{
    static Deck Hand(string player, params CardDefinition[] cards) =>
        new(player, [.. cards, .. Enumerable.Repeat(Cards.Basic("Plains"), 20)]);

    static Deck Lands(string player, string land = "Plains") => Cards.DeckOf(player, (Cards.Basic(land), 20));

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static readonly CardDefinition Bears = Cards.Vanilla("Grizzly Bears", "{1}{G}", 2, 2, "Bear");

    static CardDefinition With(CardDefinition card, params KeywordInstance[] keywords) =>
        CardDefinition.From(new CardRules(card.Name, string.Join(",", card.Types), [new LineRules(0, "", [new KeywordLine(keywords)], [])],
            new CardInfo(card.ManaCost.ToString(), Subtypes: string.Join(",", card.Subtypes), Power: card.Power?.ToString(), Toughness: card.Toughness?.ToString())));

    static CardDefinition Beast(string name, int power, int toughness, params string[] keywords) =>
        With(Cards.Vanilla(name, "{3}", power, toughness), [.. keywords.Select(x => new KeywordInstance(x))]);

    static Game Fight(CardDefinition attacker, params CardDefinition[] blockers)
    {
        var game = GameExtensions.Started(Lands("A"), Lands("B"), new GreedyAgent(attacks: true), new GreedyAgent(attacks: false, blocks: true));
        Put(game, attacker, 0);
        foreach (var blocker in blockers)
            Put(game, blocker, 1);
        game.PlayTurn(new PlayerId(0));
        return game;
    }

    [Fact]
    public void DoubleStrikeWithoutTrampleDealsNothingToThePlayerOnceItsBlockerIsDead()
    {
        var game = Fight(Beast("Striker", 2, 2, "DoubleStrike"), Bears);
        Assert.Equal(Zone.Graveyard, game.Find("Grizzly Bears").Zone);
        Assert.Equal(20, game.P1().Life);
        Assert.Equal(Zone.Battlefield, game.Find("Striker").Zone);
    }

    [Fact]
    public void DoubleStrikeWithTrampleDealsItsSecondHitToThePlayer()
    {
        var game = Fight(Beast("Striker", 2, 2, "DoubleStrike", "Trample"), Bears);
        Assert.Equal(Zone.Graveyard, game.Find("Grizzly Bears").Zone);
        Assert.Equal(18, game.P1().Life);
    }

    [Fact]
    public void DeathtouchAndTrampleAssignsOneToTheBlocker()
    {
        var game = Fight(Beast("Toucher", 4, 4, "Deathtouch", "Trample"), Bears);
        Assert.Equal(Zone.Graveyard, game.Find("Grizzly Bears").Zone);
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void AFirstStrikeBlockerKillsTheAttackerFirst()
    {
        var game = Fight(Bears, Beast("Guard", 2, 1, "FirstStrike"));
        Assert.Equal(Zone.Graveyard, game.Find("Grizzly Bears").Zone);
        Assert.Equal(Zone.Battlefield, game.Find("Guard").Zone);
    }

    [Fact]
    public void MenaceCantBeBlockedByOne()
    {
        var game = Fight(Beast("Menacer", 3, 3, "Menace"), Bears);
        Assert.Equal(17, game.P1().Life);
        Assert.Equal(Zone.Battlefield, game.Find("Grizzly Bears").Zone);
    }

    [Fact]
    public void MenaceIsBlockedByTwo()
    {
        var game = Fight(Beast("Menacer", 3, 3, "Menace"), Bears, Cards.Vanilla("Second Bear", "{1}{G}", 2, 2, "Bear"));
        Assert.Equal(20, game.P1().Life);
        Assert.Equal(Zone.Graveyard, game.Find("Menacer").Zone);
    }

    [Fact]
    public void TrampleOverTwoBlockersAssignsLethalToEachFirst()
    {
        var game = Fight(Beast("Trampler", 6, 6, "Trample"), Bears, Cards.Vanilla("Second Bear", "{1}{G}", 2, 2, "Bear"));
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(Zone.Graveyard, game.Find("Grizzly Bears").Zone);
        Assert.Equal(Zone.Graveyard, game.Find("Second Bear").Zone);
    }

    [Fact]
    public void LifelinkWithDoubleStrikeGainsTwice()
    {
        var game = Fight(Beast("Linker", 2, 2, "DoubleStrike", "Lifelink"));
        Assert.Equal(16, game.P1().Life);
        Assert.Equal(24, game.P0().Life);
    }
}
