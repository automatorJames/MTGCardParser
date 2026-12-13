using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and thirty-one (override batch 519): Ertai's Meddling - the target spell exiled with X delay counters; each of
/// its owner's upkeeps one comes off, and with none left the player casts it without paying its mana cost.
/// </summary>
public sealed class EngineRoundSixHundredThirtyOneTests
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

    [Fact]
    public void DelayedThenCastOnTheirUpkeeps()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Island"), 0);
        var meddling = Put(game, Cards.Named("Ertai's Meddling"), 0, Zone.Hand);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), 1);
        var grizzly = Put(game, Creature("Grizzly", "{1}{G}", 2, 2), 1, Zone.Hand);
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));

        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == grizzly), P1);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == meddling), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, 2), (game.State.Object(grizzly).Zone, game.State.Object(grizzly).CountersOf("delay")));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(2, game.State.Object(grizzly).CountersOf("delay"));

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal((Zone.Exile, 1), (game.State.Object(grizzly).Zone, game.State.Object(grizzly).CountersOf("delay")));

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal((Zone.Battlefield, P1), (game.State.Object(grizzly).Zone, game.State.Object(grizzly).Controller));
    }
}
