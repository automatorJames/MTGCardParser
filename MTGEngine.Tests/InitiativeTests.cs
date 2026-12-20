using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// The initiative (725): taking it ventures into Undercity, its holder ventures again at the beginning of their upkeep,
/// and combat damage to its holder gives it to the attacking creature's controller.
/// </summary>
public sealed class InitiativeTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Attacker : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : Math.Max(1, targets.Max))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Attacker(), new Attacker(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static EffectContext Context(Game game, PlayerId controller) =>
        new(game, controller, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    static void TakeIt(Game game, PlayerId player) =>
        Interpreter.Execute(new KeywordAction([new KeywordInstance("TakeTheInitiative")]), Context(game, player));

    [Fact]
    public void Taking_the_initiative_ventures_into_undercity()
    {
        var game = Started();
        var hand = game.State.Player(P0).Hand.Count;

        TakeIt(game, P0);

        Assert.Equal(P0, game.State.Initiative);
        Assert.Equal(Game.Undercity, game.State.Player(P0).Dungeon);
        Assert.Equal(1, game.State.Player(P0).DungeonRoom);
        // Secret Entrance: a basic land card from the library into hand.
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        Assert.True(Conditions.Evaluate(new HasDesignation(new PlayerSelector(PlayerKind.You), "Initiative"), Context(game, P0)));
        Assert.False(Conditions.Evaluate(new HasDesignation(new PlayerSelector(PlayerKind.You), "Initiative"), Context(game, P1)));
    }

    [Fact]
    public void Its_holder_ventures_again_at_the_beginning_of_their_upkeep()
    {
        var game = Started();
        TakeIt(game, P0);

        game.PlayTurn(P0);

        Assert.Equal(P0, game.State.Initiative);
        Assert.Contains(game.State.Player(P0).DungeonRoom, new[] { 2, 3 });
    }

    [Fact]
    public void Combat_damage_to_its_holder_takes_the_initiative()
    {
        var game = Started();
        TakeIt(game, P0);
        var bears = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(bears, Cards.Named("Grizzly Bears"), P1, P1, Zone.Hand)));
        game.MoveToZone(bears, Zone.Battlefield, P1);
        game.Emit(new SummoningSicknessCleared(P1));

        game.PlayTurn(P1);

        Assert.Equal(P1, game.State.Initiative);
        Assert.Equal(Game.Undercity, game.State.Player(P1).Dungeon);
        Assert.Equal(1, game.State.Player(P1).DungeonRoom);
    }
}
