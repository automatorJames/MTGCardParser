using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Join forces: "starting with you, each player may pay any amount of mana. Each player draws x cards, where x is the total amount
/// of mana paid this way." Each player in turn pays what they choose; the total is what every player gets.
/// </summary>
public sealed class FixedJoinForcesTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class PayingAgent(int pay) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseNumber asked when asked.Prompt.StartsWith("Join forces") => new DecisionResponse(Number: Math.Min(pay, asked.Max)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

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

    static Game Started(int youPay, int theyPay)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PayingAgent(youPay), new PayingAgent(theyPay), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Lands(Game game, int player, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), player);
    }

    static void Cast(Game game, string name)
    {
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    [Fact]
    public void EachPlayerDrawsTheTotalBothPaid()
    {
        var game = Started(youPay: 2, theyPay: 1);
        Lands(game, 0, "Island", 5);
        Lands(game, 1, "Plains", 3);

        Cast(game, "Minds Aglow");

        Assert.Equal(3, game.State.Player(P0).Hand.Count);
        Assert.Equal(3, game.State.Player(P1).Hand.Count);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P1 && x.Tapped));
    }

    [Fact]
    public void NobodyPayingDrawsNothing()
    {
        var game = Started(youPay: 0, theyPay: 0);
        Lands(game, 0, "Island", 5);
        Lands(game, 1, "Plains", 3);

        Cast(game, "Minds Aglow");

        Assert.Empty(game.State.Player(P0).Hand);
        Assert.Empty(game.State.Player(P1).Hand);
    }

    [Fact]
    public void EachPlayerSearchesForUpToTheTotalInBasicLands()
    {
        var game = Started(youPay: 1, theyPay: 1);
        Lands(game, 0, "Forest", 3);
        Lands(game, 1, "Plains", 1);
        var before0 = game.State.Battlefield.Count(x => x.Controller == P0);
        var before1 = game.State.Battlefield.Count(x => x.Controller == P1);

        Cast(game, "Collective Voyage");

        Assert.Equal(before0 + 2, game.State.Battlefield.Count(x => x.Controller == P0));
        Assert.Equal(before1 + 2, game.State.Battlefield.Count(x => x.Controller == P1));
    }

    [Fact]
    public void TheDragonGetsPlusTheTotalWhenItAttacks()
    {
        var game = Started(youPay: 2, theyPay: 0);
        Lands(game, 0, "Mountain", 2);
        var dragon = Put(game, Cards.Named("Mana-Charged Dragon"), 0);
        var power = Characteristics.Of(game.State, game.State.Object(dragon)).Power;

        game.Emit(new AttackersDeclared(P0, [dragon]));
        Settle(game);

        Assert.Equal(power + 2, Characteristics.Of(game.State, game.State.Object(dragon)).Power);
    }
}
