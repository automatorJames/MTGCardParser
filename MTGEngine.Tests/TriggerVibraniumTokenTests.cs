using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Create a tapped vibranium token (it's an artifact with indestructible and "{t}: add {c}. this mana can't be spent to cast a nonartifact spell.")".</summary>
public sealed class TriggerVibraniumTokenTests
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

    static void Mountains(Game game, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic("Mountain"), 0);
    }

    static GameObject Vibranium(Game game) => Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Vibranium"));

    [Fact]
    public void The_mound_makes_a_tapped_indestructible_artifact()
    {
        var game = Started();
        var mound = Put(game, Cards.Named("The Great Mound"), 0);
        Mountains(game, 3);
        Settle(game);

        var make = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == mound && x.Index == 1);
        game.Take(make, P0);
        Settle(game);

        var token = Vibranium(game);
        Assert.True(token.Tapped);
        Assert.Contains("Artifact", token.Card.Types);
        Assert.Contains("Indestructible", Characteristics.Of(game.State, token).Keywords);
    }

    [Fact]
    public void Its_mana_casts_artifacts_but_not_other_spells()
    {
        var game = Started();
        game.CreateToken(new TokenSpec(Predefined: "Vibranium"), P0);
        Settle(game);
        var token = Vibranium(game);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}", 2, 2, "Bear"), 0, Zone.Hand);
        var thopter = Put(game, Cards.Vanilla("Thopter", "{1}", 1, 1, "Thopter") with { Types = ["Artifact", "Creature"] }, 0, Zone.Hand);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == thopter);
        game.Take(new TapForMana(token.Id, null), P0);
        Assert.Equal(1, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void The_fabricator_makes_two()
    {
        var game = Started();
        Put(game, Cards.Named("Shuri's Fabricator"), 0);
        Settle(game);

        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Vibranium") && x.Tapped));
    }
}
