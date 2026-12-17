namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty-four, from a harness playtest: Animate Dead set up its "when this aura leaves the
/// battlefield, that creature's controller sacrifices it" twice.
/// </summary>
public sealed class EngineRoundNineHundredTwentyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Animate_dead_sets_up_one_sacrifice()
    {
        var game = Started();
        var dead = Put(game, Cards.Vanilla("Nishoba", "{5}", 4, 4), P1, Zone.Graveyard);
        var animate = Put(game, Cards.Named("Animate Dead"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 2));
        game.Take(new CastSpell(animate), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(dead).Zone);
        Assert.Single(game.State.DelayedTriggers);
    }

    [Fact]
    public void The_creature_exiled_takes_animate_dead_to_the_graveyard()
    {
        var game = Started();
        var dead = Put(game, Cards.Vanilla("Nishoba", "{5}", 4, 4), P1, Zone.Graveyard);
        var animate = Put(game, Cards.Named("Animate Dead"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 2));
        game.Take(new CastSpell(animate), P0);
        game.ResolveStack();
        game.MoveToZone(dead, Zone.Exile);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(animate).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(dead).Zone);
    }

    [Fact]
    public void Animate_dead_leaving_sacrifices_the_creature()
    {
        var game = Started();
        var dead = Put(game, Cards.Vanilla("Nishoba", "{5}", 4, 4), P1, Zone.Graveyard);
        var animate = Put(game, Cards.Named("Animate Dead"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 2));
        game.Take(new CastSpell(animate), P0);
        game.ResolveStack();
        game.MoveToZone(animate, Zone.Exile);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(dead).Zone);
    }
}
