using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eighty-four: combat damage assignment probes, all passing, kept as regression tests: lethal to
/// the first of two blockers before the second, deathtouch making 1 lethal to each, trample over an indestructible blocker (its
/// toughness is lethal) and over one with damage already marked, a double striker and a first striker trading in the first step.
/// </summary>
public sealed class EngineRoundSevenHundredEightyFourTests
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

    static readonly CardDefinition SecondBear = Cards.Vanilla("Second Bear", "{1}{G}", 2, 2, "Bear");

    static Game Brawl(CardDefinition attacker, Action<Game, ObjectId[]> before, params CardDefinition[] blockers)
    {
        var game = GameExtensions.Started(Lands("A"), Lands("B"), new GreedyAgent(attacks: true), new GreedyAgent(attacks: false, blocks: true));
        Put(game, attacker, 0);
        var ids = blockers.Select(x => Put(game, x, 1)).ToArray();
        before?.Invoke(game, ids);
        game.PlayTurn(new PlayerId(0));
        return game;
    }

    static Zone Where(Game game, string name) => game.Find(name).Zone;

    [Fact]
    public void ThreeDamageOverTwoBearsKillsOneAndHurtsTheOther()
    {
        var game = Brawl(Beast("Brute", 3, 5), null, Bears, SecondBear);
        var dead = new[] { Where(game, "Grizzly Bears"), Where(game, "Second Bear") }.Count(x => x == Zone.Graveyard);
        Assert.Equal(1, dead);
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void DeathtouchKillsTwoBlockersWithOneDamageEach()
    {
        var game = Brawl(Beast("Toucher", 2, 5, "Deathtouch"), null, Bears, SecondBear);
        Assert.Equal(Zone.Graveyard, Where(game, "Grizzly Bears"));
        Assert.Equal(Zone.Graveyard, Where(game, "Second Bear"));
    }

    [Fact]
    public void TrampleOverAnIndestructibleBlockerAssignsItsToughness()
    {
        var game = Brawl(Beast("Trampler", 4, 4, "Trample"), null, Beast("Wall", 0, 2, "Indestructible"));
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(Zone.Battlefield, Where(game, "Wall"));
    }

    [Fact]
    public void TrampleCountsDamageAlreadyMarked()
    {
        var game = Brawl(Beast("Trampler", 4, 4, "Trample"), (g, ids) => g.DealDamage(null, TargetRef.Of(ids[0]), 1, false), Beast("Wall", 0, 3));
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(Zone.Graveyard, Where(game, "Wall"));
    }

    [Fact]
    public void ADoubleStrikerBlockedByAFirstStrikerTradesBlowsInTheFirstStep()
    {
        var game = Brawl(Beast("Striker", 2, 2, "DoubleStrike"), null, Beast("Guard", 2, 2, "FirstStrike"));
        Assert.Equal(Zone.Graveyard, Where(game, "Striker"));
        Assert.Equal(Zone.Graveyard, Where(game, "Guard"));
        Assert.Equal(20, game.P1().Life);
    }
}
