using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and sixty-eight (override batch 257): Kianne, Dean of Substance - {4}{G}: a 0/0 fractal with a
/// +1/+1 counter for each different mana value among nonland cards you own in exile with study counters.
/// </summary>
public sealed class EngineRoundThreeHundredSixtyEightTests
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

    static ObjectId Exiled(Game game, CardDefinition card, bool studied)
    {
        var id = Put(game, card, 0, Zone.Exile);
        if (studied)
            game.Emit(new CountersChanged(id, "study", 1, P0));
        return id;
    }

    [Fact]
    public void TheFractalCountsDifferentManaValuesAmongStudiedCards()
    {
        var game = Started();
        var kianne = Put(game, Cards.Named("Kianne, Dean of Substance // Imbraham, Dean of Theory"), 0);
        Exiled(game, Cards.Named("Grizzly Bears"), studied: true);
        Exiled(game, Cards.Named("Serra Angel"), studied: true);
        Exiled(game, Creature("Another Five", "{4}{W}", 4, 4), studied: true);
        Exiled(game, Cards.Named("Giant Growth"), studied: true);
        Exiled(game, Cards.Named("Divination"), studied: false);
        Exiled(game, Cards.Basic("Forest"), studied: true);
        game.Emit(new ManaAdded(P0, Color.Green, 5));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == kianne).OrderBy(a => a.Index).Last(), P0);
        Settle(game);

        var fractal = Assert.Single(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Fractal"));
        Assert.Equal(3, fractal.CountersOf("+1/+1"));
    }

    [Fact]
    public void WithNothingStudiedTheFractalDies()
    {
        var game = Started();
        var kianne = Put(game, Cards.Named("Kianne, Dean of Substance // Imbraham, Dean of Theory"), 0);
        Exiled(game, Cards.Named("Grizzly Bears"), studied: false);
        game.Emit(new ManaAdded(P0, Color.Green, 5));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == kianne).OrderBy(a => a.Index).Last(), P0);
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Fractal"));
    }
}
