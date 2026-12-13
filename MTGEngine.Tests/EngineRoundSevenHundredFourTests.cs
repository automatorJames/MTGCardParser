using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and four (override batch 591): Dawnhand Dissident - during your turn, creature cards you own exiled with it
/// may be cast by removing three counters from among creatures you control in addition to their other costs (an exiled-with-this
/// MayPlayFrom with an additional cost: Permissions carries it as the permission's Extra).
/// </summary>
public sealed class EngineRoundSevenHundredFourTests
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

    static (Game Game, ObjectId Dissident, ObjectId Bear, ObjectId Holder) Exiled(int counters, bool ownTurn = true)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var dissident = Put(game, Cards.Named("Dawnhand Dissident"), 0);
        var holder = Put(game, Creature("Holder", "{2}{G}", 3, 3, "Beast"), 0);
        if (counters > 0)
            game.Emit(new CountersChanged(holder, "+1/+1", counters, P0));
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Exile);
        game.Emit(new ExiledWith(new ExileLink(dissident, game.State.Object(dissident).ZoneChangeCount, bear, game.State.Object(bear).ZoneChangeCount)));
        if (!ownTurn)
        {
            game.Emit(new TurnBegan(game.State.Turn + 1, P1));
            game.Emit(new StepBegan(Step.Main1, P1));
        }
        Settle(game);
        return (game, dissident, bear, holder);
    }

    static CastSpell CastOf(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);

    [Fact]
    public void RemovingThreeCountersCastsTheExiledBear()
    {
        var (game, _, bear, holder) = Exiled(counters: 4);

        game.Take(CastOf(game, bear), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(1, game.State.Object(holder).Counters["+1/+1"]);
    }

    [Fact]
    public void TwoCountersAreNotEnough()
    {
        var (game, _, bear, _) = Exiled(counters: 2);

        Assert.Null(CastOf(game, bear));
    }

    [Fact]
    public void NotOnTheOpponentsTurn()
    {
        var (game, _, bear, _) = Exiled(counters: 4, ownTurn: false);

        Assert.Null(CastOf(game, bear));
    }
}
