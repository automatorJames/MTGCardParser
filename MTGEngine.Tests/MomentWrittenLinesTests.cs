using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Hand-written lines (line-overrides-830): "that player may draw a card if a player other than you lost life this turn" (Ludevic),
/// "exile it and return to the battlefield all artifact and creature cards … put there from the battlefield this turn" (Gerrard).
/// </summary>
public sealed class MomentWrittenLinesTests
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

    static CardDefinition Creature(string name, int power) =>
        new(name, ManaCost.Parse("{1}"), [], ["Creature"], [], power, power, null, [], [], []);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    static EffectContext Context(Game game, ObjectId? source) =>
        new(game, P0, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Ludevic_lets_the_player_draw_only_after_an_opponent_lost_life(bool lost, int drawn)
    {
        var game = Started();
        Put(game, Cards.Named("Ludevic, Necro-Alchemist"), 0);
        if (lost)
            game.Emit(new LifeChanged(P1, -2, "Damage"));
        var before = game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(drawn, game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0) - before);
    }

    [Fact]
    public void Gerrard_returns_what_went_to_your_graveyard_from_the_battlefield_this_turn_but_not_itself()
    {
        var game = Started();
        var gerrard = Put(game, Cards.Named("Gerrard, Weatherlight Hero"), 0);
        var bear = Put(game, Creature("Bear", 2), 0);
        var oldBones = Put(game, Creature("Bones", 2), 0, Zone.Graveyard);
        game.MoveToZone(bear, Zone.Graveyard, P0);
        game.MoveToZone(gerrard, Zone.Graveyard, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(oldBones).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(gerrard).Zone);
    }
}
