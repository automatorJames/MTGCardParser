using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and eighty-three, from a playtest report: "this creature enters with two -1/-1 counters on it if
/// you cast it from your hand" (Patched Plaything; the Myojin cycle's divinity counter, Epochrasite, Nine-Lives Familiar) never
/// applied: the condition's "it" had nothing to refer to as the creature entered. It's the object entering.
/// </summary>
public sealed class EngineRoundEightHundredEightyThreeTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
            YesNo => new DecisionResponse(Yes: true),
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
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

    static ObjectId CastFromHand(Game game, string name, params string[] lands)
    {
        foreach (var land in lands)
            Put(game, Cards.Basic(land), 0);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        return card;
    }

    [Fact]
    public void Patched_Plaything_cast_from_the_hand_enters_with_two_minus_counters()
    {
        var game = Started();
        var plaything = CastFromHand(game, "Patched Plaything", "Plains", "Plains", "Plains");
        var obj = game.State.Object(plaything);
        Assert.Equal(Zone.Battlefield, obj.Zone);
        Assert.Equal(2, obj.Counters.GetValueOrDefault("-1/-1"));
        var traits = Characteristics.Of(game.State, obj);
        Assert.Equal((2, 1), (traits.Power, traits.Toughness));
    }

    [Fact]
    public void Patched_Plaything_put_onto_the_battlefield_without_being_cast_has_no_counters()
    {
        var game = Started();
        var plaything = Put(game, Cards.Named("Patched Plaything"), 0);
        Assert.Equal(0, game.State.Object(plaything).Counters?.GetValueOrDefault("-1/-1") ?? 0);
    }

    [Fact]
    public void Containment_Priest_exiles_a_creature_entering_without_being_cast_and_lets_a_cast_one_in()
    {
        var game = Started();
        Put(game, Cards.Named("Containment Priest"), 0);
        var cast = CastFromHand(game, "Grizzly Bears", "Forest", "Forest");
        Assert.Equal(Zone.Battlefield, game.State.Object(cast).Zone);
        var cheated = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        game.MoveToZone(cheated, Zone.Battlefield, P0);
        Assert.Equal(Zone.Exile, game.State.Object(cheated).Zone);
    }

    [Fact]
    public void A_Myojin_cast_from_the_hand_enters_with_a_divinity_counter()
    {
        var game = Started();
        var myojin = CastFromHand(game, "Myojin of Cleansing Fire", "Plains", "Plains", "Plains", "Plains", "Plains", "Plains", "Plains", "Plains");
        Assert.Equal(1, game.State.Object(myojin).Counters?.GetValueOrDefault("divinity") ?? 0);
    }
}
