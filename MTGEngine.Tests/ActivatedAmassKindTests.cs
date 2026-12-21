namespace MTGEngine.Tests;

/// <summary>
/// "Amass orcs 2": the army is also an orc. The lowering dropped the kind from "amass orcs n" and "amass goblins n" (and
/// "amasses orcs"), so the army was read as the zombie of "amass n"; it now carries the kind it names.
/// </summary>
public sealed class ActivatedAmassKindTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Warg_rider_amasses_an_orc_army()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Eager(), new Eager(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var rider = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(rider, Cards.Named("Warg Rider"), P0, P0, Zone.Hand)));
        game.MoveToZone(rider, Zone.Battlefield, P0);

        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        var army = Assert.Single(game.State.Battlefield, x => Characteristics.Of(game.State, x).Subtypes.Contains("Army"));
        Assert.Equal(2, army.Counters?.GetValueOrDefault("+1/+1") ?? 0);
        Assert.Contains("Orc", Characteristics.Of(game.State, army).Subtypes);
        // Negative case: not a zombie, the kind "amass n" alone makes.
        Assert.DoesNotContain("Zombie", Characteristics.Of(game.State, army).Subtypes);
    }
}
