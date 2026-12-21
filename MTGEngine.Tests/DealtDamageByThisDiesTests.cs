namespace MTGEngine.Tests;

/// <summary>
/// Hawkeye, Avenging Archer: "whenever a creature an opponent controls dies, if hawkeye dealt damage to it this turn, draw a card"
/// with "{t}: hawkeye deals 1 damage to any target".
/// </summary>
public sealed class DealtDamageByThisDiesTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Picker : IDecisionMaker
    {
        public ObjectId Pick;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && x.Object == Pick).Take(1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Hawkeye_draws_for_an_opponents_creature_it_damaged(int victimOwner, bool draws)
    {
        var us = new Picker();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), us, new Picker(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            game.MoveToZone(id, Zone.Battlefield, owner);
            return id;
        }
        var hawkeye = Put(Cards.Named("Hawkeye, Avenging Archer"), P0);
        var victim = Put(Cards.Vanilla("Squirrel", "{G}", 1, 1), new PlayerId(victimOwner));
        game.Emit(new SummoningSicknessCleared(P0));
        int Hand() => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);
        var before = Hand();

        us.Pick = victim;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == hawkeye), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(Zone.Graveyard, game.State.Object(victim).Zone);
        Assert.Equal(before + (draws ? 1 : 0), Hand());
    }
}
