using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Partner with pippin, warden of isengard (when this creature enters, target player may put pippin into their hand from their
/// library, then shuffle)": outside Commander, the fetching half still plays.
/// </summary>
public sealed class PartnerWithTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Merry_fetches_pippin()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Yes(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var pippin = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(pippin, Cards.Named("Pippin, Warden of Isengard"), P0, P0, Zone.Hand)));
        game.MoveToZone(pippin, Zone.Library, P0, position: 5);

        var trigger = Cards.Named("Merry, Warden of Isengard").Abilities.OfType<TriggeredAbility>().Single(x => x.Effect is SearchLibrary);
        var targets = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [((SearchLibrary)trigger.Effect).Searcher] = [TargetRef.Of(P0)] };
        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, null, targets));

        Assert.Contains(pippin, game.State.Player(P0).Hand);
    }
}
