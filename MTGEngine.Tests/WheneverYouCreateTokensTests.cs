using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"Whenever you create one or more creature tokens", "whenever you create one or more tokens for the first time each turn": tokens entering under your control.</summary>
public sealed class WheneverYouCreateTokensTests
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
        return id;
    }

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

    static readonly TokenSpec Soldier = new(Types: ["Creature"], Subtypes: ["Soldier"], Power: new Fixed(1), Toughness: new Fixed(1));

    [Fact]
    public void The_staff_counts_creature_tokens_you_create()
    {
        var game = Started();
        var staff = Put(game, Cards.Named("Staff of the Storyteller"), 0);
        Settle(game);
        var before = game.State.Object(staff).CountersOf("story");

        game.CreateToken(Soldier, P0);
        Settle(game);
        Assert.Equal(before + 1, game.State.Object(staff).CountersOf("story"));

        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        game.CreateToken(Soldier, P1);
        Settle(game);
        Assert.Equal(before + 1, game.State.Object(staff).CountersOf("story"));
    }

    [Fact]
    public void Akim_makes_a_bird_only_the_first_time_each_turn()
    {
        var game = Started();
        Put(game, Cards.Named("Akim, the Soaring Wind"), 0);
        Settle(game);
        int Birds() => game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Bird"));

        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        Settle(game);
        Assert.Equal(1, Birds());

        game.CreateToken(Soldier, P0);
        Settle(game);
        Assert.Equal(1, Birds());

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.CreateToken(Soldier, P1);
        Settle(game);
        Assert.Equal(1, Birds());
        game.CreateToken(Soldier, P0);
        Settle(game);
        Assert.Equal(2, Birds());
    }
}
