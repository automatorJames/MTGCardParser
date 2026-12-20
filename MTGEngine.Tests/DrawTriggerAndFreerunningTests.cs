using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Whenever an opponent draws a card except the first one they draw in each of their draw steps" (Leela, Sevateem Warrior;
/// Orcish Bowmasters; Xyris), and freerunning, cast for its cost once an assassin you control has dealt combat damage to a
/// player this turn (Eagle Vision).
/// </summary>
public sealed class DrawTriggerAndFreerunningTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, Zone zone, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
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

    static int Counters(Game game, ObjectId id) => game.State.Objects[id].Counters?.GetValueOrDefault("+1/+1") ?? 0;

    [Fact]
    public void Leela_skips_the_opponents_draw_step_draw_and_counts_their_others()
    {
        var game = Started();
        var leela = Put(game, Cards.Named("Leela, Sevateem Warrior"), Zone.Battlefield, P0);
        Settle(game);

        // The second turn: the first has no draw.
        game.Emit(new TurnBegan(1, P0));
        game.PlayTurn(P1);
        Settle(game);
        Assert.Contains(game.Log, x => x is Drew { DrawStep: true } drew && drew.Player == P1);
        Assert.Equal(0, Counters(game, leela));

        game.Draw(P1, 2);
        Settle(game);
        Assert.Equal(2, Counters(game, leela));
    }

    [Fact]
    public void Leela_ignores_its_controllers_own_draws()
    {
        var game = Started();
        var leela = Put(game, Cards.Named("Leela, Sevateem Warrior"), Zone.Battlefield, P0);
        Settle(game);

        game.Draw(P0, 1);
        Settle(game);

        Assert.Equal(0, Counters(game, leela));
    }

    static CardDefinition Creature(string name, string subtype) => new(name, ManaCost.Parse("{U}"), [], ["Creature"], [subtype], 1, 1, null, [], [], []);

    [Theory]
    [InlineData("Assassin", true)]
    [InlineData("Rogue", false)]
    public void Eagle_vision_is_cast_for_its_freerunning_cost_after_an_assassin_hits_a_player(string subtype, bool offered)
    {
        var game = Started();
        var vision = Put(game, Cards.Named("Eagle Vision"), Zone.Hand, P0);
        Put(game, Cards.Basic("Island"), Zone.Battlefield, P0);
        Put(game, Cards.Basic("Island"), Zone.Battlefield, P0);
        var attacker = Put(game, Creature("Hooded Figure", subtype), Zone.Battlefield, P0);
        Settle(game);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == vision);

        game.Emit(new DamageDealt(attacker, TargetRef.Of(P1), 1, true));

        Assert.Equal(offered, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == vision));
    }
}
