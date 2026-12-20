using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// The monarch: "you become the monarch" (Thorn of the Black Rose), the monarch drawing at the beginning of their end step, a
/// creature dealing combat damage to the monarch taking it for its controller, "if you're the monarch" (Court of Ire) and
/// "whenever you become the monarch" (Custodi Lich).
/// </summary>
public sealed class MonarchTests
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

    static Game Started() =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new Attacker(), 0);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        return id;
    }

    static EffectContext Context(Game game, PlayerId controller, ObjectId? source) =>
        new(game, controller, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    static void Crown(Game game, ObjectId thorn) =>
        Interpreter.Execute(Cards.Named("Thorn of the Black Rose").Abilities.OfType<TriggeredAbility>().Single().Effect, Context(game, P0, thorn));

    [Fact]
    public void You_become_the_monarch_and_draw_at_your_end_step()
    {
        var baseline = Started();
        baseline.Emit(new StepBegan(Step.Main1, P0));
        var before = baseline.State.Player(P0).Hand.Count;
        baseline.PlayTurn(P0);
        var drawn = baseline.State.Player(P0).Hand.Count - before;

        var game = Started();
        game.Emit(new StepBegan(Step.Main1, P0));
        Crown(game, Put(game, Cards.Named("Thorn of the Black Rose"), P0));
        Assert.Equal(P0, game.State.Monarch);
        before = game.State.Player(P0).Hand.Count;
        game.PlayTurn(P0);

        Assert.Equal(drawn + 1, game.State.Player(P0).Hand.Count - before);
    }

    [Fact]
    public void Combat_damage_to_the_monarch_takes_it()
    {
        var game = Started();
        game.Emit(new StepBegan(Step.Main1, P0));
        Crown(game, Put(game, Cards.Named("Thorn of the Black Rose"), P0));
        Put(game, Cards.Named("Grizzly Bears"), P1);
        game.Emit(new SummoningSicknessCleared(P1));

        game.PlayTurn(P1);

        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.Equal(P1, game.State.Monarch);
    }

    [Fact]
    public void If_youre_the_monarch()
    {
        var game = Started();
        var ctx = Context(game, P0, null);
        var youre = new HasDesignation(new PlayerSelector(PlayerKind.You), "Monarch");
        var noMonarch = new Not(new HasDesignation(new PlayerSelector(PlayerKind.AnyPlayer), "Monarch"));
        Assert.False(Conditions.Evaluate(youre, ctx));
        Assert.True(Conditions.Evaluate(noMonarch, ctx));

        Crown(game, Put(game, Cards.Named("Thorn of the Black Rose"), P0));

        Assert.True(Conditions.Evaluate(youre, Context(game, P0, null)));
        Assert.False(Conditions.Evaluate(youre, Context(game, P1, null)));
        Assert.False(Conditions.Evaluate(noMonarch, Context(game, P0, null)));
    }

    [Fact]
    public void Whenever_you_become_the_monarch()
    {
        var game = Started();
        game.Emit(new StepBegan(Step.Main1, P0));
        var thorn = Put(game, Cards.Named("Thorn of the Black Rose"), P0);
        Crown(game, thorn);
        var lich = Put(game, Cards.Named("Custodi Lich"), P1);
        game.Emit(new SummoningSicknessCleared(P1));

        // The Lich takes the monarch in combat, and its trigger has a player sacrifice a creature: Thorn or the Lich.
        game.PlayTurn(P1);

        Assert.Equal(P1, game.State.Monarch);
        Assert.Single(new[] { thorn, lich }, x => game.State.Object(x)?.Zone == Zone.Graveyard);
    }
}
