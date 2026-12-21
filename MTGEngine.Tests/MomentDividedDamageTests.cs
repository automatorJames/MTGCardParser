using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Damage divided among a counted number of targets: "deals 5 damage divided as you choose among up to five targets" (Iron Fist),
/// "… among up to x target creatures, where x is its power. each of those creatures deals damage equal to its power to this creature"
/// (Ravenous Gigantotherium, its second sentence written by hand in line-overrides-830).
/// </summary>
public sealed class MomentDividedDamageTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject ? state.Object(x.Object.Value)?.Controller == new PlayerId(1) : x.Player == new PlayerId(1)).Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: false),
                ChooseNumber asked => new DecisionResponse(Number: asked.Min),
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

    static CardDefinition Creature(string name, int power) =>
        new(name, ManaCost.Parse("{1}"), [], ["Creature"], [], power, power, null, [], [], []);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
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

    [Fact]
    public void Ravenous_gigantotherium_divides_its_power_and_takes_each_targets_own_power_back()
    {
        var game = Started();
        var bear = Put(game, Creature("Bear", 2), 1);
        var ox = Put(game, Creature("Ox", 3), 1);
        var giant = Put(game, Cards.Named("Ravenous Gigantotherium"), 0);
        Settle(game);

        var dealt = game.Log.OfType<DamageDealt>().ToList();
        // Its 3 damage (a 3/3 that devoured nothing) is split between the two targets, and nothing reaches the opponent.
        Assert.Equal(3, dealt.Where(x => x.Source == giant && x.Target.IsObject).Sum(x => x.Amount));
        Assert.DoesNotContain(dealt, x => x.Source == giant && x.Target.IsPlayer);
        // Each deals its own power back: 2 from the bear, 3 from the ox.
        Assert.Equal(2, dealt.Where(x => x.Source == bear && x.Target.Object == giant).Sum(x => x.Amount));
        Assert.Equal(3, dealt.Where(x => x.Source == ox && x.Target.Object == giant).Sum(x => x.Amount));
    }

    [Fact]
    public void Iron_fist_divides_five_damage_among_up_to_five_targets()
    {
        var game = Started();
        for (var i = 0; i < 8; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var fist = Put(game, Cards.Named("Iron Fist, Hero for Hire"), 0);
        var bear = Put(game, Creature("Bear", 2), 1);
        var ox = Put(game, Creature("Ox", 3), 1);
        var powerUp = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == fist);
        Assert.NotNull(powerUp);
        game.Take(powerUp, P0);
        Settle(game);

        var dealt = game.Log.OfType<DamageDealt>().Where(x => x.Source == fist).ToList();
        Assert.Equal(5, dealt.Sum(x => x.Amount));
        Assert.InRange(dealt.Count, 2, 5);
    }
}
