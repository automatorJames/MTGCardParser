using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "At the beginning of each player's end step, if no creatures attacked this turn, put a fury counter on this creature. Then this
/// creature deals damage equal to the number of fury counters on it to that player" (Charging Cinderhorn), and "at the beginning of
/// each end step, if a creature card was put into your graveyard from anywhere this turn, create a 1/1 red devil creature token
/// with 'when this token dies, it deals 1 damage to any target'" (Raphael, Fiendish Savior).
/// </summary>
public sealed class TimingNoAttackOrGraveyardTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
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
    [InlineData(false, 1, 19)]
    [InlineData(true, 0, 20)]
    public void Cinderhorn_burns_the_player_whose_turn_had_no_attack(bool attacked, int fury, int life)
    {
        var game = Started();
        var cinderhorn = Put(game, Cards.Named("Charging Cinderhorn"), 1);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        if (attacked)
            game.Emit(new AttackersDeclared(P0, [bear], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bear, TargetRef.Of(P1))));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(fury, game.State.Object(cinderhorn).Counters?.GetValueOrDefault("fury") ?? 0);
        Assert.Equal(life, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Raphael_makes_a_devil_after_a_creature_card_reached_your_graveyard(bool discarded, int devils)
    {
        var game = Started();
        Put(game, Cards.Named("Raphael, Fiendish Savior"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        if (discarded)
            game.MoveToZone(bear, Zone.Graveyard, P0);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(devils, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Devil")));
    }
}
