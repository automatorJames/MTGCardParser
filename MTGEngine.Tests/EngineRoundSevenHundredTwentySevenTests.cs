using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and twenty-seven (override batch 613): The Myriad Pools - whenever you cast a permanent spell using mana it
/// produced, up to one other target permanent you control becomes a copy of that spell until end of turn.
/// </summary>
public sealed class EngineRoundSevenHundredTwentySevenTests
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

    static (Game Game, ObjectId Bear, ObjectId Drake) Setup(bool pools)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        if (pools)
        {
            var well = Put(game, Cards.Named("The Everflowing Well // The Myriad Pools"), 0);
            game.Emit(new Transformed(well));
        }
        else
            Put(game, Cards.Basic("Island"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var drake = Put(game, Creature("Drake", "{U}", 4, 5, "Drake"), 0, Zone.Hand);
        Settle(game);
        return (game, bear, drake);
    }

    [Fact]
    public void TheBearBecomesTheDrake()
    {
        var (game, bear, drake) = Setup(pools: true);
        Cast(game, drake);

        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal((4, 5), (traits.Power, traits.Toughness));
        Assert.Equal(Zone.Battlefield, game.State.Object(drake).Zone);
    }

    [Fact]
    public void ItLastsUntilEndOfTurn()
    {
        var (game, bear, drake) = Setup(pools: true);
        Cast(game, drake);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));

        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal((2, 2), (traits.Power, traits.Toughness));
    }

    [Fact]
    public void OtherManaDoesNothing()
    {
        var (game, bear, drake) = Setup(pools: false);
        Cast(game, drake);

        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal((2, 2), (traits.Power, traits.Toughness));
        Assert.Equal(Zone.Battlefield, game.State.Object(drake).Zone);
    }
}
