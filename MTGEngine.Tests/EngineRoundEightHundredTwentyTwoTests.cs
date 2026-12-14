using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and twenty-two: combat keyword probes, all passing, kept as regression tests — infect with lifelink at a
/// player and at a blocker, wither's lasting counters, a first-strike deathtouch blocker, deathtouch against indestructible (with and
/// without trample), and ten poison ending the game.
/// </summary>
public sealed class EngineRoundEightHundredTwentyTwoTests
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
    public void InfectWithLifelinkGivesPoisonAndLife()
    {
        var game = Fight(Beast("Blight", 3, 3, "Infect", "Lifelink"));
        Assert.Equal(20, game.P1().Life);
        Assert.Equal(3, game.P1().Poison);
        Assert.Equal(23, game.P0().Life);
    }

    [Fact]
    public void InfectBlockedGivesCountersAndLifelinkStillGains()
    {
        var game = Fight(Beast("Blight", 3, 3, "Infect", "Lifelink"), Bears);
        Assert.Equal(Zone.Graveyard, game.Find("Grizzly Bears").Zone);
        Assert.Equal(23, game.P0().Life);
        Assert.Equal(Zone.Battlefield, game.Find("Blight").Zone);
    }

    [Fact]
    public void WitherShrinksASurvivingBlockerForGood()
    {
        var game = Fight(Beast("Witherer", 1, 1, "Wither"), Beast("Wall", 0, 4));
        var wall = game.Find("Wall");
        Assert.Equal(1, wall.CountersOf("-1/-1"));
        Assert.Equal(0, wall.Damage);
    }

    [Fact]
    public void AFirstStrikeDeathtouchBlockerKillsBeforeTheAttackerHits()
    {
        var game = Fight(Beast("Giant", 6, 6), Beast("Needler", 1, 1, "FirstStrike", "Deathtouch"));
        Assert.Equal(Zone.Graveyard, game.Find("Giant").Zone);
        Assert.Equal(Zone.Battlefield, game.Find("Needler").Zone);
    }

    [Fact]
    public void DeathtouchDoesNotKillAnIndestructibleBlocker()
    {
        var game = Fight(Beast("Toucher", 1, 1, "Deathtouch"), Beast("Rock", 0, 3, "Indestructible"));
        Assert.Equal(Zone.Battlefield, game.Find("Rock").Zone);
        Assert.Equal(Zone.Battlefield, game.Find("Toucher").Zone);
    }

    [Fact]
    public void DeathtouchTrampleOverAnIndestructibleBlockerStillAssignsOnlyOne()
    {
        var game = Fight(Beast("Toucher", 4, 4, "Deathtouch", "Trample"), Beast("Rock", 0, 3, "Indestructible"));
        Assert.Equal(Zone.Battlefield, game.Find("Rock").Zone);
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void TenPoisonEndsTheGame()
    {
        var game = GameExtensions.Started(Lands("A"), Lands("B"), new GreedyAgent(attacks: true), new GreedyAgent(attacks: false));
        game.Emit(new PoisonChanged(new PlayerId(1), 8));
        Put(game, Beast("Blight", 2, 2, "Infect"), 0);
        game.PlayTurn(new PlayerId(0));
        Assert.True(game.State.Over);
    }
}
