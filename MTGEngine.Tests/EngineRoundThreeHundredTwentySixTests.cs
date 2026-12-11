using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and twenty-six (override batch 215): Gabriel Angelfire - a keyword chosen as the trigger
/// resolves (Pump.ChoiceOf), now with what the chosen keyword does granted too (rampage 3's trigger, not just its name).
/// </summary>
public sealed class EngineRoundThreeHundredTwentySixTests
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

    /// <summary>Answers "choose one" with the option named, and passes otherwise.</summary>
    sealed class Picker(int option) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne => new DecisionResponse(option),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Gabriel) Upkeep(int option)
    {
        var game = Started(new Picker(option));
        var gabriel = Put(game, Cards.Named("Gabriel Angelfire"), 0);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        return (game, gabriel);
    }

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword(keyword);

    [Fact]
    public void GabrielGainsTheChosenKeyword()
    {
        var (game, gabriel) = Upkeep(0);

        Assert.True(Has(game, gabriel, "Flying"));
        Assert.False(Has(game, gabriel, "Trample"));
    }

    [Fact]
    public void ChosenRampageThreePumpsForEachBlockerBeyondTheFirst()
    {
        var (game, gabriel) = Upkeep(3);
        Assert.True(Has(game, gabriel, "Rampage"));
        Assert.False(Has(game, gabriel, "Flying"));

        var first = Put(game, Creature("Wall", "{1}", 0, 8), 1);
        var second = Put(game, Creature("Wall", "{1}", 0, 8), 1);
        var third = Put(game, Creature("Wall", "{1}", 0, 8), 1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [gabriel]));
        Settle(game);
        var before = Stats(game, gabriel);
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P0, [(first, gabriel), (second, gabriel), (third, gabriel)]));
        Settle(game);

        // Two blockers beyond the first: +6/+6.
        Assert.Equal((before.Power + 6, before.Toughness + 6), Stats(game, gabriel));
    }

    [Fact]
    public void TheKeywordLastsUntilTheNextUpkeep()
    {
        var (game, gabriel) = Upkeep(2);
        Assert.True(Has(game, gabriel, "Trample"));

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Assert.True(Has(game, gabriel, "Trample"));
    }
}
