using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "This creature can't attack a player it has already attacked this turn" (Port Razer, Bloodthirster): after Port Razer's
/// extra combat it stays home, while a creature without the rule attacks again.
/// </summary>
public sealed class FixedSamePlayerAttackTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Attacker : IDecisionMaker
    {
        public List<ImmutableList<ObjectId>> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers attackers:
                    Offered.Add(attackers.Candidates);
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(targets.Min));
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseOne:
                    return new DecisionResponse(0);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    [Fact]
    public void PortRazerAttacksThePlayerOnceAndTheBearTwice()
    {
        var agent = new Attacker();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), agent, new Attacker(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var razer = Put(game, Cards.Named("Port Razer"), 0);
        var bear = Put(game, new CardDefinition("Bear", ManaCost.Parse("{1}{G}"), [], ["Creature"], ["Bear"], 2, 2, null, [], [], []), 0);

        game.PlayTurn(P0);

        Assert.Equal(2, agent.Offered.Count);
        Assert.Contains(razer, agent.Offered[0]);
        Assert.DoesNotContain(razer, agent.Offered[1]);
        Assert.Contains(bear, agent.Offered[1]);
        Assert.Equal(20 - 4 - 2 - 2, game.State.Player(P1).Life);
    }
}
