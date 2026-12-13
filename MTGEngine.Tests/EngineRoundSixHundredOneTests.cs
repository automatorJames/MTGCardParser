using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and one (override batch 489): Roar of the Fifth People's chapter II - the saga gains "creatures you control
/// have '{t}: add {r}, {g}, or {w}.'"
/// </summary>
public sealed class EngineRoundSixHundredOneTests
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

    static (Game Game, ObjectId Saga, ObjectId Bear) Saga(int lore)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var saga = Put(game, Cards.Named("Huatli, Poet of Unity // Roar of the Fifth People"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Settle(game);
        game.Transform(saga, toBack: true);
        for (var i = 0; i < lore; i++)
        {
            game.Emit(new CountersChanged(saga, "lore", 1, P0));
            Settle(game);
        }
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))]));
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, saga, bear);
    }

    static ImmutableList<Color?> Makes(Game game, ObjectId bear) =>
        [.. ManaPayment.Sources(game.State, P0).Where(x => x.Id == bear).SelectMany(x => x.Options)];

    [Fact]
    public void ChapterTwoGivesCreaturesRedGreenOrWhite()
    {
        var (game, _, bear) = Saga(2);

        var colors = Makes(game, bear);
        Assert.Contains(Color.Red, colors);
        Assert.Contains(Color.Green, colors);
        Assert.Contains(Color.White, colors);
        Assert.DoesNotContain(Color.Blue, colors);
    }

    [Fact]
    public void ChapterOneDoesnt()
    {
        var (game, _, bear) = Saga(1);

        Assert.Empty(Makes(game, bear));
    }
}
