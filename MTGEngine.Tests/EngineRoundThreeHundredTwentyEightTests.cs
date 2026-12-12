using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and twenty-eight (override batch 217): "if it's the first time counters have been put on that
/// creature this turn" - Special TimesCountersPutOnItThisTurn (and its +1/+1-only twin) counting the puts this turn on what the
/// trigger is about. Stalwart Successor and Botanical Brawler.
/// </summary>
public sealed class EngineRoundThreeHundredTwentyEightTests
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

    static int Plus(Game game, ObjectId id) => game.State.Object(id).CountersOf("+1/+1");

    static void Give(Game game, ObjectId id, string kind = "+1/+1")
    {
        game.Emit(new CountersChanged(id, kind, 1, P0));
        Settle(game);
    }

    [Fact]
    public void StalwartAddsACounterOnlyTheFirstTimeEachTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Stalwart Successor"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);

        Give(game, bear);
        Assert.Equal(2, Plus(game, bear));

        Give(game, bear);
        Assert.Equal(3, Plus(game, bear));

        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Give(game, bear);
        Assert.Equal(5, Plus(game, bear));
    }

    [Fact]
    public void StalwartCountsAnyKindOfCounterAsTheFirst()
    {
        var game = Started();
        Put(game, Cards.Named("Stalwart Successor"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);

        Give(game, bear, "shield");
        Assert.Equal(1, Plus(game, bear));
        // The +1/+1 counters put next are a later time: no more from Stalwart.
        Give(game, bear);
        Assert.Equal(2, Plus(game, bear));
    }

    [Fact]
    public void StalwartIgnoresTheOpponentsCreatures()
    {
        var game = Started();
        Put(game, Cards.Named("Stalwart Successor"), 0);
        var theirs = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);

        Give(game, theirs);
        Assert.Equal(1, Plus(game, theirs));
    }

    [Fact]
    public void BrawlerGrowsTheFirstTimeEachOtherPermanentGetsCounters()
    {
        var game = Started();
        var brawler = Put(game, Cards.Named("Botanical Brawler"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        var wolf = Put(game, Creature("Wolf", "{1}{G}", 2, 2), 0);
        var before = Plus(game, brawler);

        Give(game, bear);
        Assert.Equal(before + 1, Plus(game, brawler));
        Give(game, bear);
        Assert.Equal(before + 1, Plus(game, brawler));
        Give(game, wolf);
        Assert.Equal(before + 2, Plus(game, brawler));
    }
}
