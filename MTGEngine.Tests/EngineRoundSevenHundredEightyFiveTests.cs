using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eighty-five: a game in 3,000 didn't replay — the characteristics kept as Sanar left the battlefield
/// (round 778) had Favor of the Mighty's protection on replay and not live. "The creature with the highest mana value" compares with
/// a depth cut-off, and characteristics computed under that cut-off were cached for the state, so later answers depended on what had
/// been asked first; they're no longer cached (Filters.Comparing), and the reducer computes what it keeps with every guard reset
/// (Characteristics.Settled). Probes of target legality on resolution (608.2b) pass and are kept: a bolt whose target left fizzles,
/// Decimate destroys the targets still legal, Fling fizzles with its creature still sacrificed.
/// </summary>
public sealed class EngineRoundSevenHundredEightyFiveTests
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

    static ObjectId Bear(Game game, int player) => Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), player);

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    static ObjectId OnBattlefield(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    sealed class Aim : IDecisionMaker
    {
        readonly EagerAgent _rest = new();
        public List<TargetRef> Wanted = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseTargets targets
            ? DecisionResponse.Of(targets.Candidates.OrderBy(x => Wanted.IndexOf(x) is var at && at >= 0 ? at : int.MaxValue).Take(targets.Min > 0 ? targets.Min : targets.Max))
            : _rest.Decide(state, decision);
    }

    static (Game Game, Aim Aim) Aimed()
    {
        var aim = new Aim();
        return (Started(aim, new PassiveAgent()), aim);
    }

    static void CastOnly(Game game, ObjectId card) =>
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);

    [Fact]
    public void BoltFizzlesWhenItsTargetLeaves()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        aim.Wanted = [TargetRef.Of(bear)];
        Lands(game, "Mountain");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        CastOnly(game, bolt);
        Assert.Equal(TargetRef.Of(bear), Assert.Single(game.State.Stack).Targets.Single());
        game.MoveToZone(bear, Zone.Hand, P1);
        game.ResolveStack();
        Assert.Contains(game.Log, x => x is Fizzled);
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
        Assert.Equal((20, 20), (game.State.Player(P0).Life, game.State.Player(P1).Life));
    }

    [Fact]
    public void DecimateDestroysTheTargetsStillLegal()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        var thopter = Put(game, Cards.Named("Ornithopter"), 1);
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 1);
        var forest = Put(game, Cards.Basic("Forest"), 1);
        aim.Wanted = [TargetRef.Of(thopter), TargetRef.Of(bear), TargetRef.Of(anthem), TargetRef.Of(forest)];
        Lands(game, "Mountain", "Mountain", "Forest", "Forest");
        var decimate = Put(game, Cards.Named("Decimate"), 0, Zone.Hand);
        Settle(game);
        CastOnly(game, decimate);
        var targets = Assert.Single(game.State.Stack).Targets.Where(x => x.IsObject).Select(x => x.Object.Value).ToHashSet();
        Assert.Equal(new HashSet<ObjectId> { bear, thopter, anthem, forest }, targets);
        game.MoveToZone(bear, Zone.Hand, P1);
        game.ResolveStack();
        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(thopter).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(anthem).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(forest).Zone);
    }

    [Fact]
    public void FlingFizzlesButTheCreatureStaysSacrificed()
    {
        var (game, aim) = Aimed();
        var mine = Bear(game, 0);
        var theirs = Bear(game, 1);
        aim.Wanted = [TargetRef.Of(theirs)];
        Lands(game, "Mountain", "Mountain");
        var fling = Put(game, Cards.Named("Fling"), 0, Zone.Hand);
        Settle(game);
        CastOnly(game, fling);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        game.MoveToZone(theirs, Zone.Hand, P1);
        game.ResolveStack();
        Assert.Contains(game.Log, x => x is Fizzled);
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void LastKnownTraitsMatchAReplay()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Favor of the Mighty"), 1);
        var big = Put(game, Creature("Big", "{2}{U}", 2, 2, "Human"), 1);
        Put(game, Creature("Small", "{U}", 1, 1, "Fish"), 1);
        Settle(game);
        Assert.NotEmpty(Characteristics.Of(game.State, game.State.Object(big)).Keywords);
        game.MoveToZone(big, Zone.Hand, P1);
        var live = game.State.LastKnownTraitsOf(big);
        var replayed = game.Log.Aggregate(game.Initial, Reducer.Apply).LastKnownTraitsOf(big);
        Assert.Equal(replayed.Keywords.Count, live.Keywords.Count);
        Assert.NotEmpty(live.Keywords);
    }
}
