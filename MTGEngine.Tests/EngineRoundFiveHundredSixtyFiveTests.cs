using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and sixty-five (override batch 453): Ultima, Origin of Oblivion - a blight counter makes a land tap only for
/// {c}, and tapping a land for {c} adds an additional {c} (engine: the "tapped for colorless mana" trigger).
/// </summary>
public sealed class EngineRoundFiveHundredSixtyFiveTests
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

    static void TapFor(Game game, ObjectId land, Color? color)
    {
        game.Take(new TapForMana(land, color), P0);
        Settle(game);
    }

    [Fact]
    public void BlightedLandsMakeDoubleColorless()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var ultima = Put(game, Cards.Named("Ultima, Origin of Oblivion"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        game.Emit(new AttackersDeclared(P0, [ultima]));
        Settle(game);

        Assert.Equal(1, game.State.Object(forest).Counters.GetValueOrDefault("blight"));
        var options = Assert.Single(ManaPayment.Sources(game.State, P0), x => x.Id == forest).Options;
        Assert.Equal([null], options.ToArray());
        TapFor(game, forest, null);
        var pool = game.State.Player(P0).Pool;
        Assert.Equal(2, pool.Colorless);
        Assert.Equal(2, pool.Total);

        // The counter gone, the Forest is itself again.
        game.Emit(new Untapped(forest));
        game.Emit(new CountersChanged(forest, "blight", -1, P0));
        Assert.Equal([Color.Green], Assert.Single(ManaPayment.Sources(game.State, P0), x => x.Id == forest).Options.ToArray());
    }

    [Fact]
    public void GreenManaIsNotDoubled()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Ultima, Origin of Oblivion"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        TapFor(game, forest, Color.Green);

        Assert.Equal(1, game.State.Player(P0).Pool.Total);
        Assert.Equal(0, game.State.Player(P0).Pool.Colorless);
    }
}
