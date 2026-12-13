using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and twenty-three (override batch 511): Sen Triplets - at your upkeep, target opponent can't cast spells or
/// activate abilities this turn and reveals their hand, and you may play lands and cast spells from that hand this turn.
/// </summary>
public sealed class EngineRoundSixHundredTwentyThreeTests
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

    static (Game Game, ObjectId Grizzly, ObjectId Forest, ObjectId Bolt) Ready()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Named("Sen Triplets"), 0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Mountain"), 1);
        var grizzly = Put(game, Creature("Grizzly", "{1}{G}", 2, 2), 1, Zone.Hand);
        var forest = Put(game, Cards.Basic("Forest"), 1, Zone.Hand);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        Settle(game);
        return (game, grizzly, forest, bolt);
    }

    [Fact]
    public void TheirHandIsYoursThisTurn()
    {
        var (game, grizzly, forest, bolt) = Ready();
        Assert.Contains(game.LegalActions(P1).OfType<CastSpell>(), x => x.Card == bolt);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.DoesNotContain(game.LegalActions(P1).OfType<CastSpell>(), x => x.Card == bolt);

        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == forest), P0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == grizzly), P0);
        Settle(game);

        Assert.Equal((Zone.Battlefield, P0), (game.State.Object(forest).Zone, game.State.Object(forest).Controller));
        Assert.Equal((Zone.Battlefield, P0), (game.State.Object(grizzly).Zone, game.State.Object(grizzly).Controller));
    }

    [Fact]
    public void NotAfterTheTurn()
    {
        var (game, grizzly, _, _) = Ready();
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        // (Their turn played out ends this one's permissions at cleanup.)
        game.PlayTurn(P1);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));

        Assert.Equal(Zone.Hand, game.State.Object(grizzly).Zone);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == grizzly);
    }
}
