namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventeen, rules bugs from harness playtests: Pox's "sacrifices a third of the lands they
/// control" ran twice; Ensnaring Bridge let creatures with power greater than its controller's hand attack.
/// </summary>
public sealed class EngineRoundNineHundredSeventeenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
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

    static int Lands(Game game, PlayerId p) => game.State.Battlefield.Count(x => x.Controller == p && x.Card.IsLand);

    [Fact]
    public void Pox_takes_a_third_of_seven_lands_once()
    {
        var game = Started();
        Put(game, Cards.Named("Secluded Steppe"), P0);
        foreach (var _ in Enumerable.Range(0, 6))
            Put(game, Cards.Basic("Swamp"), P0);
        Put(game, Cards.Named("Mishra's Factory"), P1);
        foreach (var _ in Enumerable.Range(0, 6))
            Put(game, Cards.Basic("Plains"), P1);
        var pox = Put(game, Cards.Named("Pox"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 3));
        game.Take(new CastSpell(pox), P0);
        game.ResolveStack();
        Assert.Equal(4, Lands(game, P0));
        Assert.Equal(4, Lands(game, P1));
    }

    [Fact]
    public void Ensnaring_bridge_counts_its_controllers_hand()
    {
        var game = Started();
        Put(game, Cards.Named("Ensnaring Bridge"), P1);
        Put(game, Cards.Vanilla("Hand Card", "{1}", 1, 1), P1, Zone.Hand);
        foreach (var _ in Enumerable.Range(0, 6))
            Put(game, Cards.Vanilla("Attacker's Card", "{1}", 1, 1), P0, Zone.Hand);
        var big = Put(game, Cards.Vanilla("Big", "{1}", 2, 2), P0);
        var small = Put(game, Cards.Vanilla("Small", "{1}", 1, 1), P0);
        Assert.True(Characteristics.Of(game.State, game.State.Object(big)).Cant("Attack"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(small)).Cant("Attack"));
    }
    [Fact]
    public void Ensnaring_bridge_lets_creatures_no_bigger_than_its_controllers_hand_attack()
    {
        var game = Started();
        Put(game, Cards.Named("Ensnaring Bridge"), P1);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Vanilla("Hand Card", "{1}", 1, 1), P1, Zone.Hand);
        var big = Put(game, Cards.Vanilla("Big", "{1}", 3, 3), P0);
        var bigger = Put(game, Cards.Vanilla("Bigger", "{1}", 4, 4), P0);
        Assert.False(Characteristics.Of(game.State, game.State.Object(big)).Cant("Attack"));
        Assert.True(Characteristics.Of(game.State, game.State.Object(bigger)).Cant("Attack"));
    }
}
