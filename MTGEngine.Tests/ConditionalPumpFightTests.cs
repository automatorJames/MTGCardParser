namespace MTGEngine.Tests;

/// <summary>
/// Savage Swipe: "target creature you control gets +2/+2 until end of turn if its power is 2. then it fights target creature
/// you don't control": the pump only for a 2-power creature, the fight either way.
/// </summary>
public sealed class ConditionalPumpFightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class TargetsMineThenTheirs : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject).Take(1)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Savage_swipe_pumps_only_a_two_power_creature(int power, bool pumped)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new TargetsMineThenTheirs(), new TargetsMineThenTheirs(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
            return id;
        }
        Put(Cards.Basic("Forest"), P0, Zone.Battlefield);
        var mine = Put(Cards.Vanilla("Cat", "{1}{G}", power, 3), P0, Zone.Battlefield);
        var theirs = Put(Cards.Vanilla("Wall", "{1}{W}", 1, 4), P1, Zone.Battlefield);
        var swipe = Put(Cards.Named("Savage Swipe"), P0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == swipe), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        var cat = Characteristics.Of(game.State, game.State.Object(mine));
        Assert.Equal(pumped ? (4, 5) : (power, 3), (cat.Power, cat.Toughness));
        // The fight happened: the wall took the cat's power (4 kills it, 3 doesn't).
        Assert.Equal(pumped ? Zone.Graveyard : Zone.Battlefield, game.State.Object(theirs).Zone);
        Assert.Equal(1, game.State.Object(mine).Damage);
    }
}
