using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Attack triggers about the player attacked: "whenever this creature attacks the player with the most life or tied for most
/// life", "whenever equipped creature attacks the monarch" (and "whenever that creature attacks the monarch this turn"), and
/// tokens "tapped and attacking that player".
/// </summary>
public sealed class WheneverAttacksWhomTests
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

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Basic("Forest") with { Name = name, Types = ["Creature"], Subtypes = [], Power = 2, Toughness = 2 };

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

    static void Life(Game game, PlayerId player, int life) => game.Emit(new LifeChanged(player, life - game.State.Player(player).Life, "test"));

    static void Attack(Game game, params ObjectId[] creatures)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. creatures], creatures.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
    }

    static int Angels(Game game) => game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Angel"));

    [Theory]
    [InlineData(20, 1)]
    [InlineData(25, 1)]
    [InlineData(15, 0)]
    public void The_greatsword_makes_an_attacking_angel_against_the_player_with_the_most_life(int theirs, int angels)
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var sword = Put(game, Cards.Named("Seraphic Greatsword"), 0);
        game.Emit(new Attached(sword, bear));
        Life(game, P1, theirs);

        Attack(game, bear);

        Assert.Equal(angels, Angels(game));
        if (angels > 0)
        {
            var angel = game.BattlefieldOf(0).Single(x => x.Card.Subtypes.Contains("Angel"));
            Assert.True(angel.Tapped);
            Assert.True(angel.Attacking);
        }
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void The_spear_destroys_a_tapped_permanent_of_the_monarch(bool theyreMonarch, int destroyed)
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var spear = Put(game, Cards.Named("The Spear of Bashenga"), 0);
        game.Emit(new Attached(spear, bear));
        var tapped = Put(game, Bear("Their Bear"), 1);
        game.Emit(new Tapped(tapped));
        game.Emit(new BecameMonarch(theyreMonarch ? P1 : P0));

        Attack(game, bear);

        Assert.Equal(destroyed, game.P1().Graveyard.Count(x => x == tapped));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Okoyes_creature_strikes_twice_attacking_the_monarch(bool theyreMonarch, bool strikes)
    {
        var game = Started();
        Put(game, Cards.Named("Okoye, Mighty and Adored"), 0);
        Settle(game);
        game.Emit(new BecameMonarch(theyreMonarch ? P1 : P0));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        var bear = game.BattlefieldOf(0).Single(x => x.CountersOf("+1/+1") > 0).Id;

        Attack(game, bear);

        Assert.Equal(strikes, Characteristics.Of(game.State, game.State.Object(bear)).Keywords.Contains("DoubleStrike"));
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(10, true)]
    public void The_butler_cant_be_blocked_attacking_the_player_with_the_most_life(int theirs, bool blocked)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new GreedyAgent(blocks: true));
        Put(game, Cards.Named("Undercover Butler"), 0);
        Put(game, Cards.Vanilla("Wall of Wood", "{G}", 0, 9, "Wall"), 1);
        Life(game, P1, theirs);

        game.PlayTurn(P0);

        Assert.Equal(blocked, game.Log.Any(x => x is BlockersDeclared { Blocks.Count: > 0 }));
    }

    [Fact]
    public void Each_attack_on_the_opponent_brings_a_ninja_attacking_them()
    {
        var game = Started();
        Put(game, Cards.Named("Endless Foot Assault"), 0);
        var bear = Put(game, Bear(), 0);

        Attack(game, bear);

        var ninja = Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Ninja"));
        Assert.True(ninja.Attacking);
        Assert.Equal(TargetRef.Of(P1), Game.AttackTargetOf(game.State, ninja));
    }

    [Fact]
    public void Attacking_a_player_brings_a_glimmer()
    {
        var game = Started();
        Put(game, Cards.Named("Soaring Lightbringer"), 0);
        var bear = Put(game, Bear(), 0);

        Attack(game, bear);

        Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Glimmer") && x.Attacking);
    }
}
