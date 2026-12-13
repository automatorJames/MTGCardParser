using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and nine (override batch 497): Emrakul, the Promised End - casting it, you control target opponent during
/// their next turn, and after that turn they take an extra turn.
/// </summary>
public sealed class EngineRoundSixHundredNineTests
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

    static bool FirstDecidesForSecond(Game game) => game.Decide(new YesNo(P1, "?")).Yes;

    static Game CastEmrakul()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 13; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var emrakul = Put(game, Cards.Named("Emrakul, the Promised End"), 0, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == emrakul), P0);
        Settle(game);
        return game;
    }

    [Fact]
    public void TheirNextTurnIsYoursThenTheyTakeAnother()
    {
        var game = CastEmrakul();
        Assert.False(FirstDecidesForSecond(game));

        // Your own end step: no extra turn yet.
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Empty(game.ExtraTurns);

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.True(FirstDecidesForSecond(game));
        game.Emit(new StepBegan(Step.End, P1));
        Settle(game);

        Assert.Equal([P1], game.ExtraTurns);
    }

    [Fact]
    public void TheExtraTurnIsTheirOwn()
    {
        var game = CastEmrakul();
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.End, P1));
        Settle(game);
        game.ExtraTurns.Clear();

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.False(FirstDecidesForSecond(game));
    }
}
