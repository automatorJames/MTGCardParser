using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Narrower triggers: "whenever you cast a spell during combat" (Zuko, Firebending Master), "whenever you cast a spell other
/// than your first spell each turn" (Arcbound Tracker), "whenever Smaug is dealt noncombat damage, create that many treasure
/// tokens" (Smaug the Impenetrable).
/// </summary>
public sealed class TailTriggerNarrowingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Aims at the opponent where it can, says yes, and picks the largest number.</summary>
    sealed class FaceAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsPlayer && x.Player == P1 ? 0 : 1).Take(Math.Max(1, targets.Min))),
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
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new FaceAgent(), new FaceAgent(), 0);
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

    static void Bolt(Game game)
    {
        Put(game, Cards.Basic("Mountain"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == bolt), P0);
        Settle(game);
    }

    [Fact]
    public void Zuko_gets_experience_only_for_spells_cast_during_combat()
    {
        var game = Started();
        Put(game, Cards.Named("Zuko, Firebending Master"), 0);
        Settle(game);

        Bolt(game);
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(0, game.State.Player(P0).CountersOf("experience"));

        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Bolt(game);
        Assert.Equal(14, game.State.Player(P1).Life);
        Assert.Equal(1, game.State.Player(P0).CountersOf("experience"));
    }

    [Fact]
    public void Arcbound_Tracker_grows_from_the_second_spell_on()
    {
        var game = Started();
        var tracker = Put(game, Cards.Named("Arcbound Tracker"), 0);
        Settle(game);
        var start = game.State.Object(tracker).CountersOf("+1/+1");

        Bolt(game);
        Assert.Equal(start, game.State.Object(tracker).CountersOf("+1/+1"));
        Bolt(game);
        Assert.Equal(start + 1, game.State.Object(tracker).CountersOf("+1/+1"));
        Bolt(game);
        Assert.Equal(start + 2, game.State.Object(tracker).CountersOf("+1/+1"));
    }

    [Fact]
    public void Smaug_makes_treasure_from_noncombat_damage_only()
    {
        int Treasures(Game game) => game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Treasure"));

        var game = Started();
        var smaug = Put(game, Cards.Named("Smaug the Impenetrable"), 0);
        var shock = Put(game, Cards.Named("Lightning Bolt"), 1);
        Settle(game);

        game.DealDamage(shock, TargetRef.Of(smaug), 3, combat: false);
        Settle(game);
        Assert.Equal(3, Treasures(game));

        game.DealDamage(shock, TargetRef.Of(smaug), 2, combat: true);
        Settle(game);
        Assert.Equal(3, Treasures(game));
    }
}
