using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and fifty-three (override batch 441): Call the Spirit Dragons - at your upkeep a +1/+1 counter on a dragon of
/// each color you control; counters on five different dragons win the game.
/// </summary>
public sealed class EngineRoundFiveHundredFiftyThreeTests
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

    static (Game Game, List<ObjectId> Dragons) Upkeep(params string[] costs)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Call the Spirit Dragons"), 0);
        var dragons = costs.Select((cost, i) => Put(game, Creature($"Dragon {i}", cost, 4, 4, "Dragon"), 0)).ToList();
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        return (game, dragons);
    }

    [Fact]
    public void FiveColorsFiveDragonsWin()
    {
        var (game, dragons) = Upkeep("{4}{W}", "{4}{U}", "{4}{B}", "{4}{R}", "{4}{G}");

        Assert.All(dragons, x => Assert.Equal(1, game.State.Object(x).CountersOf("+1/+1")));
        Assert.Contains(game.Log, x => x is PlayerLost { Player: var lost } && lost == P1);
    }

    [Fact]
    public void FourColorsNoWin()
    {
        var (game, dragons) = Upkeep("{4}{W}", "{4}{U}", "{4}{B}", "{4}{R}");

        Assert.All(dragons, x => Assert.Equal(1, game.State.Object(x).CountersOf("+1/+1")));
        Assert.DoesNotContain(game.Log, x => x is PlayerLost);
    }
}
