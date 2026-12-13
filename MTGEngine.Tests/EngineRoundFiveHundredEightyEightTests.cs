using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and eighty-eight (override batch 476): The Chain Veil - one more loyalty activation for each of your
/// planeswalkers this turn, and 2 life lost at your end step if you activated none.
/// </summary>
public sealed class EngineRoundFiveHundredEightyEightTests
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

    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    static (Game Game, ObjectId Veil, ObjectId Jace) Ready()
    {
        var game = Started(new Yes(), new PassiveAgent());
        var veil = Put(game, Cards.Named("The Chain Veil"), 0);
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, veil, jace);
    }

    static bool Plus(Game game, ObjectId jace) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == jace);

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    [Fact]
    public void OnceMoreAfterTheVeil()
    {
        var (game, veil, jace) = Ready();
        Activate(game, jace);
        Assert.False(Plus(game, jace));

        Activate(game, veil);

        Assert.True(Plus(game, jace));
        Activate(game, jace);
        Assert.False(Plus(game, jace));
    }

    [Fact]
    public void NoLoyaltyThisTurnCostsTwo()
    {
        var (game, _, _) = Ready();
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void ALoyaltyActivationSparesIt()
    {
        var (game, _, jace) = Ready();
        Activate(game, jace);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(20, game.State.Player(P0).Life);
    }
}
