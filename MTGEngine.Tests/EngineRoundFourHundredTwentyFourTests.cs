using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and twenty-four (override batch 313): Seraph - a creature it dealt damage to this turn that dies returns
/// under your control at the next end step, and is sacrificed when you lose control of Seraph. A delayed trigger's "this creature" is the
/// permanent that set it up (Stangg's twin is exiled when Stangg leaves).
/// </summary>
public sealed class EngineRoundFourHundredTwentyFourTests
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

    static (Game Game, ObjectId Seraph, ObjectId Bear) Slain(bool bySeraph)
    {
        var game = Started();
        var seraph = Put(game, Cards.Named("Seraph"), 0);
        var bolt = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        Settle(game);
        game.DealDamage(bySeraph ? seraph : bolt, TargetRef.Of(bear), 3, false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        // The next end step is the opponent's turn's.
        game.PlayTurn(P1);
        return (game, seraph, bear);
    }

    [Fact]
    public void ItReturnsUnderYourControlAtTheNextEndStep()
    {
        var (game, _, bear) = Slain(bySeraph: true);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(bear).Controller);
    }

    [Fact]
    public void LosingControlOfSeraphSacrificesIt()
    {
        var (game, seraph, bear) = Slain(bySeraph: true);

        game.Emit(new ControlChanged(seraph, P1));
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void SeraphLeavingSacrificesItToo()
    {
        var (game, seraph, bear) = Slain(bySeraph: true);

        game.Destroy(seraph);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void NotACreatureAnotherSourceKilled()
    {
        var (game, _, bear) = Slain(bySeraph: false);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    static (Game Game, ObjectId Stangg, ObjectId Twin) Twins()
    {
        var game = Started();
        var stangg = Put(game, Cards.Named("Stangg"), 0);
        Settle(game);
        var twin = Assert.Single(game.State.Battlefield, x => x.Card.Name != "Stangg" && x.Controller == P0 && x.Card.Types.Contains("Creature")).Id;
        return (game, stangg, twin);
    }

    [Fact]
    public void StanggLeavingExilesTheTwin()
    {
        var (game, stangg, twin) = Twins();

        game.Destroy(stangg);
        Settle(game);

        Assert.NotEqual(Zone.Battlefield, game.State.Object(twin)?.Zone ?? Zone.Exile);
    }

    [Fact]
    public void TheTwinLeavingSacrificesStangg()
    {
        var (game, stangg, twin) = Twins();

        game.Destroy(twin);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(stangg).Zone);
    }

    [Fact]
    public void BothStayOtherwise()
    {
        var (game, stangg, twin) = Twins();

        Assert.Equal(Zone.Battlefield, game.State.Object(stangg).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(twin).Zone);
    }
}
