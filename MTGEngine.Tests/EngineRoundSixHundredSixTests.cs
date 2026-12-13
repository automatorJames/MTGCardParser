using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and six (override batch 494): The Great Work's chapter III - instants and sorceries from any graveyard this
/// turn, exiled instead of going back; the saga then returns as Urabrask.
/// </summary>
public sealed class EngineRoundSixHundredSixTests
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

    static (Game Game, ObjectId Saga, ObjectId Bolt) Ready(int lore)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var saga = Put(game, Cards.Named("Urabrask // The Great Work"), 0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Graveyard);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Transform(saga, toBack: true);
        Settle(game);
        for (var i = 0; i < lore; i++)
        {
            game.Emit(new CountersChanged(saga, "lore", 1, P0));
            Settle(game);
        }
        return (game, saga, bolt);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    [Fact]
    public void ChapterThreeCastsFromTheirGraveyardAndExiles()
    {
        var (game, saga, bolt) = Ready(3);
        Assert.Equal(Zone.Battlefield, game.State.Object(saga).Zone);
        Assert.False(game.State.Object(saga).Transformed);

        Assert.True(CanCast(game, bolt));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void BeforeChapterThreeTheGraveyardIsShut()
    {
        var (game, _, bolt) = Ready(2);

        Assert.False(CanCast(game, bolt));
    }
}
