using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Triggers that fire only while something holds ("whenever you attack while creatures you control have total power 8 or greater", "whenever an opponent attacks you while you're the monarch", "whenever you tap a land for mana while you're the monarch"), and "whenever an opponent attacks you".</summary>
public sealed class TriggerWhileTests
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

    static CardDefinition Bear(string name = "Bear", int power = 2) => Cards.Basic("Forest") with { Name = name, Types = ["Creature"], Subtypes = [], Power = power, Toughness = 2 };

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

    static void TheyAttack(Game game, params ObjectId[] creatures)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [.. creatures], creatures.ToImmutableDictionary(x => x, _ => TargetRef.Of(P0))));
        Settle(game);
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(5, 0)]
    public void The_officer_grows_while_your_creatures_total_eight_power(int bigPower, int counters)
    {
        var game = Started();
        var officer = Put(game, Cards.Named("Tactical Officer"), 0);
        var big = Put(game, Bear("Big", bigPower), 0);
        var power = Characteristics.Of(game.State, game.State.Object(officer)).Power;
        Assert.Equal(2, power);

        Attack(game, big);

        Assert.Equal(counters, game.State.Object(officer).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void The_captain_burns_an_attacker_of_the_monarch_for_their_hand(bool monarch, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Emberwilde Captain"), 0);
        Settle(game);
        game.Emit(new BecameMonarch(monarch ? P0 : P1));
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        var theirs = Put(game, Bear("Their Bear"), 1);

        TheyAttack(game, theirs);

        Assert.Equal(life, game.State.Player(P1).Life);
    }

    [Fact]
    public void Lulu_stuns_a_creature_attacking_you()
    {
        var game = Started();
        Put(game, Cards.Named("Lulu, Stern Guardian"), 0);
        var theirs = Put(game, Bear("Their Bear"), 1);

        TheyAttack(game, theirs);

        Assert.Equal(1, game.State.Object(theirs).CountersOf("stun"));
    }

    [Fact]
    public void Lulu_doesnt_trigger_on_your_own_attack()
    {
        var game = Started();
        Put(game, Cards.Named("Lulu, Stern Guardian"), 0);
        var mine = Put(game, Bear(), 0);

        Attack(game, mine);

        Assert.Equal(0, game.State.Object(mine).CountersOf("stun"));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void The_behemoth_adds_a_mana_while_you_are_the_monarch(bool monarch, int mana)
    {
        var game = Started();
        Put(game, Cards.Named("Regal Behemoth"), 0);
        Settle(game);
        game.Emit(new BecameMonarch(monarch ? P0 : P1));
        var forest = Put(game, Cards.Basic("Forest"), 0);

        game.Take(new TapForMana(forest, Color.Green), P0);
        Settle(game);

        Assert.Equal(mana, game.State.Player(P0).Pool.Total);
    }
}
