using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Whenever two or more creatures you control attack a player" (yours) and "whenever two or more creatures attack" (anyone's),
/// and "whenever a player attacks one of your opponents, that attacking player creates … a token that's attacking that opponent".
/// </summary>
public sealed class WheneverCreaturesAttackTogetherTests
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

    static void Attack(Game game, PlayerId attacker, params ObjectId[] creatures)
    {
        var defender = attacker == P0 ? P1 : P0;
        game.Emit(new TurnBegan(game.State.Turn + 1, attacker));
        game.Emit(new StepBegan(Step.DeclareAttackers, attacker));
        game.Emit(new AttackersDeclared(attacker, [.. creatures], creatures.ToImmutableDictionary(x => x, _ => TargetRef.Of(defender))));
        Settle(game);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Landroval_gives_flying_when_two_or_more_of_yours_attack(int attackers, bool flies)
    {
        var game = Started();
        Put(game, Cards.Named("Landroval, Horizon Witness"), 0);
        var bears = Enumerable.Range(0, attackers).Select(i => Put(game, Bear($"Bear {i}"), 0)).ToArray();

        Attack(game, P0, bears);

        Assert.Equal(flies, bears.Any(x => Characteristics.Of(game.State, game.State.Object(x)).Keywords.Contains("Flying")));
    }

    [Fact]
    public void Landroval_ignores_the_opponents_attack()
    {
        var game = Started();
        Put(game, Cards.Named("Landroval, Horizon Witness"), 0);
        var bears = Enumerable.Range(0, 2).Select(i => Put(game, Bear($"Their Bear {i}"), 1)).ToArray();

        Attack(game, P1, bears);

        Assert.DoesNotContain(bears, x => Characteristics.Of(game.State, game.State.Object(x)).Keywords.Contains("Flying"));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void The_dais_oils_up_when_anyones_two_creatures_attack(int attackers, int oil)
    {
        var game = Started();
        var dais = Put(game, Cards.Named("Argent Dais"), 0);
        game.Emit(new CountersChanged(dais, "oil", 2 - game.State.Object(dais).CountersOf("oil")));
        var bears = Enumerable.Range(0, attackers).Select(i => Put(game, Bear($"Their Bear {i}"), 1)).ToArray();

        Attack(game, P1, bears);

        Assert.Equal(oil, game.State.Object(dais).CountersOf("oil"));
    }

    [Fact]
    public void The_calligrapher_gives_you_an_attacking_inkling_when_you_attack_your_opponent()
    {
        var game = Started();
        Put(game, Cards.Named("Combat Calligrapher"), 0);
        var bear = Put(game, Bear("Bear"), 0);

        Attack(game, P0, bear);

        var inkling = Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Inkling"));
        Assert.True(inkling.Tapped);
        Assert.Equal(TargetRef.Of(P1), Game.AttackTargetOf(game.State, inkling));
    }

    [Fact]
    public void The_calligrapher_does_nothing_when_you_are_attacked()
    {
        var game = Started();
        Put(game, Cards.Named("Combat Calligrapher"), 0);
        var bear = Put(game, Bear("Their Bear"), 1);

        Attack(game, P1, bear);

        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Subtypes.Contains("Inkling"));
    }

    [Fact]
    public void Ellie_gives_you_an_attacking_cordyceps()
    {
        var game = Started();
        Put(game, Cards.Named("Ellie, Brick Master"), 0);
        var bear = Put(game, Bear("Bear"), 0);

        Attack(game, P0, bear);

        Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Fungus") && x.Attacking);
    }
}
