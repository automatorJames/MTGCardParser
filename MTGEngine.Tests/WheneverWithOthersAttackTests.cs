using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Whenever enkira and at least two zombies attack" (the others without "other") and "whenever a creature is exiled from the battlefield".
/// </summary>
public sealed class WheneverWithOthersAttackTests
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

    static CardDefinition Creature(string name, string subtype) =>
        Cards.Basic("Forest") with { Name = name, Types = ["Creature"], Subtypes = [subtype], Power = 2, Toughness = 2 };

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

    static void Attack(Game game, params ObjectId[] creatures)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. creatures], creatures.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
    }

    static bool Indestructible(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Keywords.Contains("Indestructible");

    [Theory]
    [InlineData("Enkira, Hostile Scavenger", 1, false)]
    [InlineData("Enkira, Hostile Scavenger", 2, true)]
    [InlineData("Michonne, Ruthless Survivor", 1, false)]
    [InlineData("Michonne, Ruthless Survivor", 2, true)]
    public void She_gains_indestructible_when_two_zombies_attack_with_her(string card, int zombies, bool gains)
    {
        var game = Started();
        var her = Put(game, Cards.Named(card), 0);
        var others = Enumerable.Range(0, zombies).Select(i => Put(game, Creature($"Zombie {i}", "Zombie"), 0)).ToArray();

        Attack(game, [her, .. others]);

        Assert.Equal(gains, Indestructible(game, her));
        Assert.DoesNotContain(others, x => Indestructible(game, x));
    }

    [Fact]
    public void Enkira_needs_zombies_not_just_creatures()
    {
        var game = Started();
        var her = Put(game, Cards.Named("Enkira, Hostile Scavenger"), 0);
        var bears = Enumerable.Range(0, 2).Select(i => Put(game, Creature($"Bear {i}", "Bear"), 0)).ToArray();

        Attack(game, [her, .. bears]);

        Assert.False(Indestructible(game, her));
    }

    [Fact]
    public void The_soulherder_grows_when_a_creature_is_exiled_from_the_battlefield()
    {
        var game = Started();
        var herder = Put(game, Cards.Named("Soulherder"), 0);
        var bear = Put(game, Creature("Their Bear", "Bear"), 1);
        Settle(game);
        var before = game.State.Object(herder).CountersOf("+1/+1");

        game.MoveToZone(bear, Zone.Exile, P1);
        Settle(game);

        Assert.Equal(before + 1, game.State.Object(herder).CountersOf("+1/+1"));
    }
}
