using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and ninety-five (override batch 284): Fatespinner - in each opponent's upkeep that player chooses the draw
/// step, main phase or combat phase, and skips each instance of it this turn.
/// </summary>
public sealed class EngineRoundThreeHundredNinetyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    /// <summary>Picks the given option and otherwise passes.</summary>
    sealed class Picks(int option) : IDecisionMaker
    {
        public int Asked { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne)
            {
                Asked++;
                return new DecisionResponse(option);
            }
            return decision is ChooseAction ? DecisionResponse.Pass : new EagerAgent().Decide(state, decision);
        }
    }

    static (List<GameEvent> Turn, Picks Them) TheirTurn(int option)
    {
        var them = new Picks(option);
        var game = Started(new Picks(0), them);
        Put(game, Cards.Named("Fatespinner"), 0);
        var before = game.Log.Count;
        game.PlayTurn(P1);
        return (game.Log.Skip(before).ToList(), them);
    }

    static bool Skipped(List<GameEvent> turn, Step step) => turn.Any(x => x is StepSkipped { Player: var p } skipped && p == P1 && skipped.Step == step);

    [Fact]
    public void ChoosingTheDrawStepSkipsTheDraw()
    {
        var (turn, them) = TheirTurn(0);

        Assert.Equal(1, them.Asked);
        Assert.True(Skipped(turn, Step.Draw));
        Assert.DoesNotContain(turn, x => x is Drew { Player: var p } && p == P1);
        Assert.False(Skipped(turn, Step.Main1));
    }

    [Fact]
    public void ChoosingTheMainPhaseSkipsBothMainPhases()
    {
        var (turn, _) = TheirTurn(1);

        Assert.True(Skipped(turn, Step.Main1));
        Assert.True(Skipped(turn, Step.Main2));
        Assert.False(Skipped(turn, Step.Draw));
    }

    [Fact]
    public void ChoosingCombatSkipsCombat()
    {
        var (turn, _) = TheirTurn(2);

        Assert.True(Skipped(turn, Step.BeginCombat));
        Assert.DoesNotContain(turn, x => x is StepBegan { Step: Step.DeclareAttackers });
    }

    [Fact]
    public void ItDoesNotTriggerOnYourOwnUpkeep()
    {
        var me = new Picks(0);
        var game = Started(me, new Picks(0));
        Put(game, Cards.Named("Fatespinner"), 0);
        var before = game.Log.Count;
        game.PlayTurn(P0);

        Assert.Equal(0, me.Asked);
        Assert.DoesNotContain(game.Log.Skip(before), x => x is StepSkipped);
    }
}
