using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Whenever one or more nonland cards are milled" (once for the cards milled together, "that many" being how many) and
/// "whenever a player mills a nonland card" (once for each): cards put into a graveyard from a library, anyone's.
/// </summary>
public sealed class WheneverMilledTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Bear(string name) => Cards.Basic("Forest") with { Name = name, Types = ["Creature"], Subtypes = [], Power = 2, Toughness = 2 };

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

    /// <summary>P1 mills three cards: <paramref name="nonland"/> creature cards on top, then lands.</summary>
    static void MillThree(Game game, int nonland)
    {
        foreach (var i in Enumerable.Range(0, nonland))
            Put(game, Bear($"Milled Bear {i}"), 1, Zone.Library);
        var ctx = new EffectContext(game, P1, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        Interpreter.Execute(new Mill(new PlayerSelector(PlayerKind.You), new Fixed(3)), ctx);
        Settle(game);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public void The_glowing_one_gains_life_for_each_nonland_card_milled(int nonland, int gained)
    {
        var game = Started();
        Put(game, Cards.Named("Glowing One"), 0);
        var life = game.P0().Life;

        MillThree(game, nonland);

        Assert.Equal(life + gained, game.P0().Life);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    public void Zellix_makes_one_horror_for_creature_cards_milled_together(int creatures, int horrors)
    {
        var game = Started();
        Put(game, Cards.Named("Zellix, Sanity Flayer"), 0);

        MillThree(game, creatures);

        Assert.Equal(horrors, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Horror") && x.IsToken));
    }

    [Fact]
    public void The_scorchbeast_makes_a_zombie_for_each_nonland_card_milled_together()
    {
        var game = Started();
        Put(game, Cards.Named("Screeching Scorchbeast"), 0);

        MillThree(game, 2);

        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Zombie")));
    }

    [Fact]
    public void The_mirelurk_queen_draws_once_for_cards_milled_together_and_once_each_turn()
    {
        var game = Started();
        var queen = Put(game, Cards.Named("Mirelurk Queen"), 0);
        var hand = game.P0().Hand.Count;

        MillThree(game, 2);
        MillThree(game, 2);

        Assert.Equal(hand + 1, game.P0().Hand.Count);
        Assert.Equal(1, game.State.Object(queen).CountersOf("+1/+1"));
    }

    [Fact]
    public void The_mothman_counts_the_nonland_cards_milled()
    {
        var game = Started();
        Put(game, Cards.Named("The Wise Mothman"), 0);
        foreach (var i in Enumerable.Range(0, 3))
            Put(game, Bear($"Bear {i}"), 0);

        MillThree(game, 2);

        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.CountersOf("+1/+1") > 0));
    }
}
