using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Time travel: "for each suspended card you own and each permanent you control with a time counter on it, you may add or
/// remove a time counter" (Rotating Fireplace); taking the last counter off a suspended card casts it.
/// </summary>
public sealed class TimeTravelTests
{
    static readonly PlayerId P0 = new(0);

    /// <summary>Answers each time travel choice by the card's name.</summary>
    sealed class Agent(Func<string, int> pick) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne one when one.Prompt.StartsWith("Time travel: ") => new DecisionResponse(pick(one.Prompt["Time travel: ".Length..])),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone, int timeCounters)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, zone, P0);
        if (timeCounters > 0)
            game.Emit(new CountersChanged(id, "time", timeCounters));
        return id;
    }

    [Fact]
    public void Time_travel_adds_or_removes_a_time_counter_on_each_suspended_card_and_permanent()
    {
        // Remove from the suspended Rift Bolt, add to the Fireplace.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)),
            new Agent(name => name == "Rift Bolt" ? 1 : 0), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var bolt = Put(game, Cards.Named("Rift Bolt"), Zone.Exile, 2);
        var fireplace = Put(game, Cards.Named("Rotating Fireplace"), Zone.Battlefield, 1);
        Put(game, Cards.Named("Ornithopter"), Zone.Battlefield, 0);
        var before = game.State.Object(fireplace).CountersOf("time");

        Interpreter.Execute(new KeywordAction([new KeywordInstance("TimeTravel")]), new EffectContext(game, P0, fireplace, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        Assert.Equal(1, game.State.Object(bolt).CountersOf("time"));
        Assert.Equal(before + 1, game.State.Object(fireplace).CountersOf("time"));
    }
}
