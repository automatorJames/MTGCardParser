using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Damage triggers: "it deals that much damage to any target that isn't a dinosaur", and "surveil x / it connives x, where x is the amount of damage it dealt to that player".</summary>
public sealed class TriggerDamageDealtTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public List<ImmutableList<TargetRef>> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => Aim(targets),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };

        DecisionResponse Aim(ChooseTargets targets)
        {
            Offered.Add(targets.Candidates);
            return DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsPlayer && x.Player == P1 ? 0 : 1).Take(Math.Max(1, targets.Min)));
        }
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

    static Game Started() => Started(new EagerAgent());

    static Game Started(EagerAgent me)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new EagerAgent(), 0);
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

    [Fact]
    public void The_raptors_pass_damage_on_but_never_to_a_dinosaur()
    {
        var me = new EagerAgent();
        var game = Started(me);
        var raptors = Put(game, Cards.Named("Wrathful Raptors"), 0);
        var otherDino = Put(game, Cards.Vanilla("Other Dino", "{2}", 3, 3, "Dinosaur"), 1);
        var bear = Put(game, Bear("Their Bear"), 1);
        Settle(game);

        game.DealDamage(bear, TargetRef.Of(raptors), 3, combat: false);
        Settle(game);

        var offered = Assert.Single(me.Offered);
        Assert.DoesNotContain(TargetRef.Of(raptors), offered);
        Assert.DoesNotContain(TargetRef.Of(otherDino), offered);
        Assert.Contains(TargetRef.Of(bear), offered);
        Assert.Contains(TargetRef.Of(P1), offered);
        Assert.Equal(17, game.State.Player(P1).Life);
    }

    [Fact]
    public void Desmond_surveils_the_damage_he_dealt()
    {
        var game = Started();
        var desmond = Put(game, Cards.Named("Desmond Miles"), 0);
        Settle(game);
        var power = Characteristics.Of(game.State, game.State.Object(desmond)).Power;

        game.Emit(new StepBegan(Step.CombatDamage, P0));
        game.DealDamage(desmond, TargetRef.Of(P1), power, combat: true);
        Settle(game);

        Assert.Contains(game.Log, x => x is KeywordActionTaken { Keyword: "Surveil" });
        Assert.Equal(power, game.P0().Graveyard.Count);
    }

    [Fact]
    public void The_mask_connives_for_the_damage_dealt()
    {
        var game = Started();
        var bear = Put(game, Bear("Big Bear", 3), 0);
        var mask = Put(game, Cards.Named("Mask of the Schemer"), 0);
        game.Emit(new Attached(mask, bear));
        Settle(game);
        foreach (var _ in Enumerable.Range(0, 5))
            Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var hand = game.P0().Hand.Count;

        game.Emit(new StepBegan(Step.CombatDamage, P0));
        game.DealDamage(bear, TargetRef.Of(P1), 3, combat: true);
        Settle(game);

        Assert.Equal(3, game.P0().Graveyard.Count);
        Assert.Equal(hand, game.P0().Hand.Count);
    }
}
