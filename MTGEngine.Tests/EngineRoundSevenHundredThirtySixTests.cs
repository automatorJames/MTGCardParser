using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirty-six (override batch 622): Uvilda, Dean of Perfection // Nassari, Dean of Expression - refine counters
/// (a forever upkeep trigger about the exiled card, and the cast for {4} less with the last counter) and Nassari's upkeep exile of the
/// opponent's top card, castable this turn with mana of any color.
/// </summary>
public sealed class EngineRoundSevenHundredThirtySixTests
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

    static CardDefinition Bolt() => new("Test Bolt", ManaCost.Parse("{5}{U}"), [], ["Instant"], [], null, null, null, [], [], [Color.Blue]);

    [Fact]
    public void RefineCountersComeOffEachUpkeepAndTheLastOneOffersTheCast()
    {
        var asked = new List<string>();
        var game = Started(new EagerAgent(yesNo: q => { asked.Add(q.Prompt); return true; }), new PassiveAgent());
        var uvilda = Put(game, Cards.Named("Uvilda, Dean of Perfection // Nassari, Dean of Expression"), 0);
        var bolt = Put(game, Bolt(), 0, Zone.Hand);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == uvilda), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        Assert.Equal(3, game.State.Object(bolt).Counters.GetValueOrDefault("refine"));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(2, game.State.Object(bolt).Counters.GetValueOrDefault("refine"));

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(2, game.State.Object(bolt).Counters.GetValueOrDefault("refine"));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(1, game.State.Object(bolt).Counters.GetValueOrDefault("refine"));
        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void WithTheLastCounterItCostsFourLess()
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        var uvilda = Put(game, Cards.Named("Uvilda, Dean of Perfection // Nassari, Dean of Expression"), 0);
        var bolt = Put(game, Bolt(), 0, Zone.Hand);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == uvilda), P0);
        Settle(game);

        for (var i = 0; i < 3; i++)
        {
            game.Emit(new StepBegan(Step.Upkeep, P0));
            Settle(game);
        }

        Assert.Equal(0, game.State.Object(bolt).Counters.GetValueOrDefault("refine"));
        Assert.Contains(game.State.PermissionList, x => x.Card == bolt && x.Player == P0 && x.Cost?.ManaValue == 2);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void NassariExilesTheirTopCardCastableThisTurn()
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        Put(game, Cards.Named("Uvilda, Dean of Perfection // Nassari, Dean of Expression").Back, 0);
        var top = Put(game, Creature("Bear", "{1}{W}", 2, 2, "Bear"), 1, Zone.Library);
        Settle(game);

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(Zone.Library, game.State.Object(top).Zone);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(top).Zone);
        Assert.Contains(game.State.PermissionList, x => x.Card == top && x.Player == P0);
    }
}
