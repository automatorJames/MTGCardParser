using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Melee and dethrone, read for two players: melee's +1/+1 when the creature attacks a player (Wings of the Guard), dethrone's
/// +1/+1 counter when it attacks a player with at least as much life as its controller (Marchesa's Emissary).
/// </summary>
public sealed class MeleeDethroneTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Attacker : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Attacker) Attacking(string card, int opponentLifeChange = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Attacker(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(card), P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        if (opponentLifeChange != 0)
            game.Emit(new LifeChanged(P1, opponentLifeChange, "test"));
        return (game, id);
    }

    [Fact]
    public void Melee_pumps_a_creature_attacking_a_player()
    {
        var (game, _) = Attacking("Wings of the Guard");

        game.PlayTurn(P0);

        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 0)]
    public void Dethrone_counts_the_defending_players_life(int opponentLifeChange, int counters)
    {
        var (game, emissary) = Attacking("Marchesa's Emissary", opponentLifeChange);

        game.PlayTurn(P0);

        Assert.Equal(counters, game.State.Object(emissary).Counters?.GetValueOrDefault("+1/+1") ?? 0);
        Assert.Equal(20 + opponentLifeChange - 2 - counters, game.State.Player(P1).Life);
    }
}
