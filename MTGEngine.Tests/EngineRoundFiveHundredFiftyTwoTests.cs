using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and fifty-two (override batch 440): Worms of the Earth - at each upkeep any player may sacrifice two lands or
/// take 5 damage from it, and then it's destroyed.
/// </summary>
public sealed class EngineRoundFiveHundredFiftyTwoTests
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

    sealed class Pays(bool pays, int option) : IDecisionMaker
    {
        readonly EagerAgent eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: pays),
            ChooseOne => new DecisionResponse(option),
            _ => eager.Decide(state, decision),
        };
    }

    static (Game Game, ObjectId Worms) Upkeep(IDecisionMaker opponent)
    {
        var game = Started(new Pays(false, 0), opponent);
        var worms = Put(game, Cards.Named("Worms of the Earth"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 1);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        return (game, worms);
    }

    static int Lands(Game game) => game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.IsLand);

    [Fact]
    public void FiveLifeToBeRidOfIt()
    {
        var (game, worms) = Upkeep(new Pays(true, 1));

        Assert.Equal(15, game.State.Player(P1).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(worms).Zone);
        Assert.Equal(3, Lands(game));
    }

    [Fact]
    public void TwoLandsToBeRidOfIt()
    {
        var (game, worms) = Upkeep(new Pays(true, 0));

        Assert.Equal(1, Lands(game));
        Assert.Equal(Zone.Graveyard, game.State.Object(worms).Zone);
    }

    [Fact]
    public void NoOnePaysItStays()
    {
        var (game, worms) = Upkeep(new Pays(false, 0));

        Assert.Equal(3, Lands(game));
        Assert.Equal(Zone.Battlefield, game.State.Object(worms).Zone);
    }
}
