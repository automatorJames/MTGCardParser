using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and five: removal-from-combat probes (506.4) sourced from another engine's combat code, all passing,
/// kept as regression tests. A blocked attacker whose blocker leaves combat stays blocked and deals nothing (a lifelinker gains
/// nothing), a trampler assigns it all to the player (702.19e), and an attacker removed from combat deals and takes no damage.
/// </summary>
public sealed class EngineRoundEightHundredFiveTests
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

    /// <summary>Attacks like the greedy agent, and once blockers are declared does <see cref="Then"/> at its first priority.</summary>
    sealed class Hook : IDecisionMaker
    {
        readonly GreedyAgent _rest = new(attacks: true);
        public Action<GameState> Then;
        bool _done;
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction && state.Step == Step.DeclareBlockers && !_done && Then is not null)
            {
                _done = true;
                Then(state);
                return DecisionResponse.Pass;
            }
            return _rest.Decide(state, decision);
        }
    }

    static Game Removing(CardDefinition attacker, CardDefinition blocker, bool removeBlocker)
    {
        var hook = new Hook();
        var game = GameExtensions.Started(Lands("A"), Lands("B"), hook, new GreedyAgent(attacks: false, blocks: true));
        var a = Put(game, attacker, 0);
        var b = Put(game, blocker, 1);
        hook.Then = _ => game.Emit(new RemovedFromCombat(removeBlocker ? b : a));
        game.PlayTurn(new PlayerId(0));
        return game;
    }

    [Fact]
    public void ATramplerWhoseBlockerIsRemovedAssignsAllToThePlayer()
    {
        var game = Removing(Beast("Trampler", 3, 3, "Trample"), Bears, removeBlocker: true);
        Assert.Equal(17, game.P1().Life);
        Assert.Equal(0, game.Find("Grizzly Bears").Damage);
    }

    [Fact]
    public void ABlockedAttackerWhoseBlockerIsRemovedDealsNoDamage()
    {
        var game = Removing(Beast("Brute", 3, 3), Bears, removeBlocker: true);
        Assert.Equal(20, game.P1().Life);
        Assert.Equal(0, game.Find("Grizzly Bears").Damage);
    }

    [Fact]
    public void AnAttackerRemovedFromCombatDealsAndTakesNoDamage()
    {
        var game = Removing(Beast("Brute", 3, 3), Bears, removeBlocker: false);
        Assert.Equal(20, game.P1().Life);
        Assert.Equal(Zone.Battlefield, game.Find("Grizzly Bears").Zone);
        Assert.Equal(0, game.Find("Brute").Damage);
    }

    [Fact]
    public void ABlockedLifelinkerWhoseBlockerIsRemovedGainsNothing()
    {
        var game = Removing(Beast("Leech", 3, 3, "Lifelink"), Bears, removeBlocker: true);
        Assert.Equal(20, game.State.Player(new PlayerId(0)).Life);
    }
}
