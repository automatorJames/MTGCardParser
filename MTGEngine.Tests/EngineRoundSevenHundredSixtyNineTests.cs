using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and sixty-nine: the hand-off's one "noticed, not yet checked" note, checked. Paladin of Prahv's forecast
/// ("whenever target creature deals damage this turn, you gain that much life") is a delayed trigger lasting the turn, so it fires each
/// time the creature deals damage, not just the first; another creature's damage gains nothing.
/// </summary>
public sealed class EngineRoundSevenHundredSixtyNineTests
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

    static (Game Game, ObjectId Bear, ObjectId Other) Forecast()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var paladin = Put(game, Cards.Named("Paladin of Prahv"), 0, Zone.Hand);
        Put(game, Cards.Named("Plains"), 0);
        Put(game, Cards.Named("Plains"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        var other = Put(game, Creature("Other", "{1}{G}", 3, 3), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == paladin), P0);
        Settle(game);
        return (game, bear, other);
    }

    [Fact]
    public void ForecastGainsLifeEachTimeTheCreatureDealsDamage()
    {
        var (game, bear, _) = Forecast();

        game.DealDamage(bear, TargetRef.Of(P1), 2, false);
        Settle(game);
        game.DealDamage(bear, TargetRef.Of(P1), 2, false);
        Settle(game);

        Assert.Equal(24, game.State.Player(P0).Life);
    }

    [Fact]
    public void ForecastIgnoresAnotherCreaturesDamage()
    {
        var (game, _, other) = Forecast();

        game.DealDamage(other, TargetRef.Of(P1), 3, false);
        Settle(game);

        Assert.Equal(20, game.State.Player(P0).Life);
    }
}
