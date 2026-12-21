namespace MTGEngine.Tests;

/// <summary>
/// "Whenever a nontoken creature you control dies, if it had counters on it, create x tapped 2/1 … inkling creature tokens
/// with flying, where x is the number of counters it had on it" (Felisa, Fang of Silverquill), and Yuna, Grand Summoner's
/// "whenever another permanent you control is put into a graveyard from the battlefield, if it had one or more counters on
/// it, you may put that number of +1/+1 counters on target creature": the counters it had as it last was on the battlefield.
/// </summary>
public sealed class ReactiveHadCountersTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Yes : IDecisionMaker
    {
        public ObjectId? Aim;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && x.Object == Aim).Take(1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started(Yes agent)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), agent, new Yes(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public void Felisa_makes_an_inkling_per_counter_the_creature_had(int counters, int inklings)
    {
        var game = Started(new Yes());
        Put(game, Cards.Named("Felisa, Fang of Silverquill"), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        if (counters > 0)
            game.Emit(new CountersChanged(bear, "+1/+1", counters));
        Settle(game);
        game.Destroy(bear);
        Settle(game);
        var made = game.BattlefieldOf(0).Where(x => x.Card.Subtypes.Contains("Inkling")).ToList();
        Assert.Equal(inklings, made.Count);
        Assert.All(made, x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    public void Yuna_moves_that_many_counters_to_target_creature(int counters, int moved)
    {
        var agent = new Yes();
        var game = Started(agent);
        Put(game, Cards.Named("Yuna, Grand Summoner"), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        var other = Put(game, Cards.Vanilla("Elk", "{1}{G}", 2, 2), P0);
        agent.Aim = other;
        // Counters of any kind count.
        if (counters > 0)
            game.Emit(new CountersChanged(bear, "-1/-1", 1));
        if (counters > 1)
            game.Emit(new CountersChanged(bear, "charge", counters - 1));
        Settle(game);
        game.Destroy(bear);
        Settle(game);
        Assert.Equal(moved, game.State.Object(other).CountersOf("+1/+1"));
    }
}
