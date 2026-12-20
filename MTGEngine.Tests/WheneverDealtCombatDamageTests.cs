using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Whenever one or more creatures deal combat damage to you (while you're the monarch)": once for the creatures dealing it together.</summary>
public sealed class WheneverDealtCombatDamageTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Bear(string name) => Cards.Basic("Forest") with { Name = name, Types = ["Creature"], Subtypes = ["Bear"], Power = 2, Toughness = 2 };

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Tamiyo_stuns_the_creatures_that_hit_the_monarch(bool monarch, int stun)
    {
        var game = Started();
        Put(game, Cards.Named("Tamiyo, Upriser Crowned"), 0);
        var bears = new[] { Put(game, Bear("Their Bear"), 1), Put(game, Bear("Their Other Bear"), 1) };
        var bystander = Put(game, Bear("Their Third Bear"), 1);
        Settle(game);
        game.Emit(new BecameMonarch(monarch ? P0 : P1));

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.CombatDamage, P1));
        foreach (var bear in bears)
            game.Emit(new DamageDealt(bear, TargetRef.Of(P0), 2, true));
        Settle(game);

        Assert.All(bears, x => Assert.Equal(stun, game.State.Object(x).CountersOf("stun")));
        Assert.All(bears, x => Assert.Equal(monarch, game.State.Object(x).Tapped));
        Assert.Equal(0, game.State.Object(bystander).CountersOf("stun"));
    }

    [Fact]
    public void Noncombat_damage_doesnt_count()
    {
        var game = Started();
        Put(game, Cards.Named("Tamiyo, Upriser Crowned"), 0);
        var bear = Put(game, Bear("Their Bear"), 1);
        Settle(game);
        game.Emit(new BecameMonarch(P0));

        game.Emit(new DamageDealt(bear, TargetRef.Of(P0), 2, false));
        Settle(game);

        Assert.Equal(0, game.State.Object(bear).CountersOf("stun"));
    }
}
