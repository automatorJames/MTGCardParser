using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and sixty-seven (override batch 256): Zimone, All-Questioning - at your end step, if a land entered
/// under your control this turn and you control a prime number of lands (Comparison.Prime), Primo with a +1/+1 counter per land.
/// </summary>
public sealed class EngineRoundThreeHundredSixtySevenTests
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

    static Game AtEndStep(int landsBefore, bool landThisTurn)
    {
        var game = Started();
        // Started() may put lands of its own on the battlefield; count from none.
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).Select(x => x.Id).ToList())
            game.MoveToZone(land, Zone.Graveyard);
        Put(game, Cards.Named("Zimone, All-Questioning"), 0);
        for (var i = 0; i < landsBefore; i++)
            Put(game, Cards.Basic("Forest"), 0);
        game.Emit(new TurnBegan(game.State.Turn + 2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        if (landThisTurn)
            game.MoveToZone(Put(game, Cards.Basic("Island"), 0, Zone.Hand), Zone.Battlefield);
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        Settle(game);
        return game;
    }

    static GameObject Primo(Game game) => game.State.Battlefield.SingleOrDefault(x => x.IsToken && x.Card.Name == "Primo, the Indivisible");

    [Fact]
    public void ThreeLandsWithOneNewMakePrimoWithThreeCounters()
    {
        var game = AtEndStep(2, landThisTurn: true);
        var primo = Primo(game);

        Assert.NotNull(primo);
        Assert.Equal(3, primo.CountersOf("+1/+1"));
        Assert.Contains("Legendary", Characteristics.Of(game.State, primo).Supertypes);
    }

    [Fact]
    public void FourLandsArentPrime() => Assert.Null(Primo(AtEndStep(3, landThisTurn: true)));

    [Fact]
    public void WithNoLandEnteringThisTurnNothingHappens() => Assert.Null(Primo(AtEndStep(3, landThisTurn: false)));
}
