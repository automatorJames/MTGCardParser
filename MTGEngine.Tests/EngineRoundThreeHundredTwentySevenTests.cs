using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and twenty-seven (override batch 216): Nine-Lives Familiar, returned with one fewer revival
/// counter - ChangeZone's entering counters (With PutCounters) are now counted before the card moves, as it last was.
/// </summary>
public sealed class EngineRoundThreeHundredTwentySevenTests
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

    static (Game Game, ObjectId Familiar) Died(int revival)
    {
        var game = Started();
        var familiar = Put(game, Cards.Named("Nine-Lives Familiar"), 0);
        if (revival > 0)
            game.Emit(new CountersChanged(familiar, "revival", revival));
        game.MoveToZone(familiar, Zone.Graveyard);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        return (game, familiar);
    }

    [Fact]
    public void TheFamiliarReturnsAtTheEndStepWithOneFewerRevivalCounter()
    {
        var (game, familiar) = Died(3);

        var back = game.State.Object(familiar);
        Assert.Equal(Zone.Battlefield, back.Zone);
        Assert.Equal(2, back.CountersOf("revival"));
    }

    [Fact]
    public void WithNoRevivalCounterItStaysDead()
    {
        var (game, familiar) = Died(0);

        Assert.Equal(Zone.Graveyard, game.State.Object(familiar).Zone);
    }

    [Fact]
    public void ItWaitsForTheEndStep()
    {
        var game = Started();
        var familiar = Put(game, Cards.Named("Nine-Lives Familiar"), 0);
        game.Emit(new CountersChanged(familiar, "revival", 1));
        game.MoveToZone(familiar, Zone.Graveyard);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(familiar).Zone);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(familiar).Zone);
        Assert.Equal(0, game.State.Object(familiar).CountersOf("revival"));
    }
}
