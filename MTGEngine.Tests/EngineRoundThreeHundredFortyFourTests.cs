using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and forty-four (override batch 233): Churning Reservoir - activate only if an oil counter came off a
/// permanent you controlled this turn, or a permanent with an oil counter on it was put into a graveyard this turn.
/// </summary>
public sealed class EngineRoundThreeHundredFortyFourTests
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

    static (Game Game, ObjectId Reservoir, ObjectId Mine, ObjectId Theirs) Ready()
    {
        var game = Started();
        var reservoir = Put(game, Cards.Named("Churning Reservoir"), 0);
        var mine = Put(game, Creature("Oiled Mine", "{1}", 1, 1), 0);
        var theirs = Put(game, Creature("Oiled Theirs", "{1}", 1, 1), 1);
        game.Emit(new CountersChanged(mine, "oil", 2, P0));
        game.Emit(new CountersChanged(theirs, "oil", 2, P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        return (game, reservoir, mine, theirs);
    }

    static bool Offered(Game game, ObjectId reservoir) => game.LegalActions(P0).OfType<ActivateAbility>().Any(a => a.Source == reservoir);

    [Fact]
    public void NotOfferedUntilOilIsGone()
    {
        var (game, reservoir, _, _) = Ready();

        Assert.False(Offered(game, reservoir));
    }

    [Fact]
    public void AnOilCounterOffYourPermanentAllowsIt()
    {
        var (game, reservoir, mine, _) = Ready();
        game.Emit(new CountersChanged(mine, "oil", -1, P0));

        Assert.True(Offered(game, reservoir));
    }

    [Fact]
    public void AnOiledPermanentDyingAllowsIt()
    {
        var (game, reservoir, _, theirs) = Ready();
        game.MoveToZone(theirs, Zone.Graveyard);

        Assert.True(Offered(game, reservoir));
    }

    [Fact]
    public void AnOilCounterOffTheirPermanentDoesnt()
    {
        var (game, reservoir, _, theirs) = Ready();
        game.Emit(new CountersChanged(theirs, "oil", -1, P1));

        Assert.False(Offered(game, reservoir));
    }
}
