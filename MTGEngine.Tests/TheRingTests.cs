using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "The Ring tempts you" (Game.TemptWithRing): the player chooses a Ring-bearer, which is legendary and has the Ring's
/// abilities so far: evasion from creatures with greater power, then a loot on attacking, then more.
/// </summary>
public sealed class TheRingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new SummoningSicknessCleared(P0));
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

    static CardDefinition Creature(string name, int power, int toughness) => new(name, ManaCost.Parse("{W}"), [], ["Creature"], [], power, toughness, null, [], [], []);

    [Fact]
    public void A_creature_entering_tempts_its_controller_and_becomes_the_ring_bearer()
    {
        var game = Started();
        var rohirrim = Put(game, Cards.Named("Relentless Rohirrim"), P0);
        Settle(game);

        Assert.Equal(1, game.State.Player(P0).RingTempted);
        Assert.Equal(rohirrim, Game.RingBearerOf(game.State, P0)?.Id);
        var traits = Characteristics.Of(game.State, game.State.Object(rohirrim));
        Assert.Contains("Legendary", traits.Supertypes);
        Assert.Contains(traits.Rules, x => x.Cant == "BeBlocked");
    }

    [Fact]
    public void The_ring_gains_an_ability_each_time_it_tempts_up_to_four()
    {
        var game = Started();
        var bearer = Put(game, Creature("Hobbit", 1, 1), P0);
        var printed = game.State.Object(bearer).Card.Abilities.Count;

        for (var i = 1; i <= 5; i++)
        {
            game.TemptWithRing(P0);
            Assert.Equal(printed + Math.Min(i, 4), Characteristics.Of(game.State, game.State.Object(bearer)).Abilities.Count);
        }
        Assert.Equal(5, game.State.Player(P0).RingTempted);
    }

    [Fact]
    public void The_ring_bearer_loots_as_it_attacks_once_tempted_twice()
    {
        var game = Started();
        var bearer = Put(game, Creature("Hobbit", 1, 1), P0);
        game.TemptWithRing(P0);
        game.TemptWithRing(P0);
        var hand = game.State.Player(P0).Hand.Count;
        var graveyard = game.State.Player(P0).Graveyard.Count;

        game.Emit(new AttackersDeclared(P0, [bearer], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bearer, TargetRef.Of(P1))));
        Settle(game);

        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
        Assert.Equal(graveyard + 1, game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void A_ring_bearer_that_leaves_the_battlefield_is_no_longer_one()
    {
        var game = Started();
        var bearer = Put(game, Creature("Hobbit", 1, 1), P0);
        game.TemptWithRing(P0);
        Assert.NotNull(Game.RingBearerOf(game.State, P0));

        game.MoveToZone(bearer, Zone.Hand, P0);
        game.MoveToZone(bearer, Zone.Battlefield, P0);

        Assert.Null(Game.RingBearerOf(game.State, P0));
        Assert.DoesNotContain("Legendary", Characteristics.Of(game.State, game.State.Object(bearer)).Supertypes);
    }

    [Fact]
    public void Tempted_with_no_creature_the_ring_still_gains_its_ability()
    {
        var game = Started();
        game.TemptWithRing(P0);
        Assert.Equal(1, game.State.Player(P0).RingTempted);
        Assert.Null(Game.RingBearerOf(game.State, P0));

        var later = Put(game, Creature("Hobbit", 1, 1), P0);
        game.TemptWithRing(P0);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(later)).Abilities.Count - game.State.Object(later).Card.Abilities.Count);
    }
}
