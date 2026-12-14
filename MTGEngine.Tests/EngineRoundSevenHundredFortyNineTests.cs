using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty-nine (override batch 635): Cosima, God of the Voyage // The Omenkeel - exiled at your upkeep, it gains
/// a lasting trigger of its own that ends as it leaves exile ("LeavesExile"): each land you control entering may add a voyage counter, or
/// return it with that many +1/+1 counters and draw that many. The Omenkeel's lands-from-exile permission is one with no end stated.
/// </summary>
public sealed class EngineRoundSevenHundredFortyNineTests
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

    static (Game Game, ObjectId Cosima, Queue<bool> Answers) Exiled(params bool[] after)
    {
        var answers = new Queue<bool>([true, .. after]);
        var game = Started(new EagerAgent(yesNo: _ => answers.Count == 0 || answers.Dequeue()), new PassiveAgent());
        var cosima = Put(game, Cards.Named("Cosima, God of the Voyage // The Omenkeel"), 0);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Island"), 0, Zone.Library);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        return (game, cosima, answers);
    }

    static void LandEnters(Game game)
    {
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        game.Emit(new ZoneMoved(land, Zone.Hand, Zone.Battlefield, P0));
        Settle(game);
    }

    [Fact]
    public void ItIsExiledAndALandAddsAVoyageCounter()
    {
        var (game, cosima, _) = Exiled(true);
        Assert.Equal(Zone.Exile, game.State.Object(cosima).Zone);

        LandEnters(game);

        Assert.Equal(Zone.Exile, game.State.Object(cosima).Zone);
        Assert.Equal(1, game.State.Object(cosima).CountersOf("voyage"));
    }

    [Fact]
    public void DecliningReturnsItWithThatManyCountersAndCards()
    {
        var (game, cosima, _) = Exiled(true, true, false);
        LandEnters(game);
        LandEnters(game);
        var hand = game.State.Player(P0).Hand.Count;

        LandEnters(game);

        var back = game.State.Object(cosima);
        Assert.Equal(Zone.Battlefield, back.Zone);
        Assert.Equal(2, back.CountersOf("+1/+1"));
        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void TheGainedTriggerEndsAsItLeavesExile()
    {
        var (game, cosima, _) = Exiled(false);
        LandEnters(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(cosima).Zone);
        Assert.Equal(0, game.State.Object(cosima).CountersOf("+1/+1"));

        Assert.DoesNotContain(game.State.DelayedTriggers, x => x.Source == cosima);
        var hand = game.State.Player(P0).Hand.Count;
        LandEnters(game);
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void NotExiledNothingIsGained()
    {
        var answers = new Queue<bool>([false]);
        var game = Started(new EagerAgent(yesNo: _ => answers.Count == 0 || answers.Dequeue()), new PassiveAgent());
        var cosima = Put(game, Cards.Named("Cosima, God of the Voyage // The Omenkeel"), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(cosima).Zone);
        Assert.DoesNotContain(game.State.DelayedTriggers, x => x.Source == cosima);
    }
}
