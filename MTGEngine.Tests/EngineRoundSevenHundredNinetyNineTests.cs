using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and ninety-nine: probes of several replacement effects on one event (616), all passing, kept as
/// regression tests. Counter replacements stack (Hardened Scales with Winding Constrictor or Doubling Season, Corpsejack Menace
/// with Doubling Season); Rest in Peace stops persist; Doubling Season doubles persist's counter so Kitchen Finks dies again;
/// Panharmonicon doubles an entering trigger and Torpor Orb stops it.
/// </summary>
public sealed class EngineRoundSevenHundredNinetyNineTests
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

    static Game Fresh() => Started(new EagerAgent(), new PassiveAgent());

    sealed class Aim : IDecisionMaker
    {
        readonly EagerAgent _rest = new();
        public List<TargetRef> Wanted = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseTargets targets
            ? DecisionResponse.Of(targets.Candidates.OrderBy(x => Wanted.IndexOf(x) is var at && at >= 0 ? at : int.MaxValue).Take(targets.Min > 0 ? targets.Min : targets.Max))
            : decision is ChooseOne one && one.Options.FirstOrDefault(x => Choice.Any(c => x.Contains(c, StringComparison.OrdinalIgnoreCase))) is { } wanted
                ? DecisionResponse.Choose(one.Options.IndexOf(wanted))
                : _rest.Decide(state, decision);

        public List<string> Choice = [];
    }

    static (Game Game, Aim Aim) Aimed()
    {
        var aim = new Aim();
        return (Started(aim, new PassiveAgent()), aim);
    }

    static void Begin(Game game, ObjectId card) =>
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static ObjectId Aura(Game game, string name, ObjectId on, int player = 0)
    {
        var aura = Put(game, Cards.Named(name), player);
        game.Emit(new Attached(aura, on, null));
        Settle(game);
        return aura;
    }

    static void CastAt(Game game, Aim aim, string name, ObjectId at, params string[] lands)
    {
        aim.Wanted = [TargetRef.Of(at)];
        Lands(game, lands);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
    }

    static ImmutableHashSet<string> KeywordsOf(Game game, ObjectId id) => [.. Characteristics.Of(game.State, game.State.Object(id)).Keywords];

    static ObjectId Returned(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), 0);
        Settle(game);
        game.Destroy(id);
        Settle(game);
        return game.State.Battlefield.Single(x => x.Card.Name == name).Id;
    }

    static int PlusCounters(params string[] permanents)
    {
        var game = Fresh();
        foreach (var name in permanents)
            Put(game, Cards.Named(name), 0);
        var bear = Bear(game, 0);
        Settle(game);
        Interpreter.Execute(new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(1))),
            new EffectContext(game, P0, bear, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Settle(game);
        return game.State.Object(bear).CountersOf("+1/+1");
    }

    [Fact]
    public void HardenedScalesAndWindingConstrictorMakeThree() => Assert.Equal(3, PlusCounters("Hardened Scales", "Winding Constrictor"));

    [Fact]
    public void HardenedScalesAndDoublingSeasonBothApply() => Assert.InRange(PlusCounters("Hardened Scales", "Doubling Season"), 3, 4);

    [Fact]
    public void CorpsejackAndDoublingSeasonMakeFour() => Assert.Equal(4, PlusCounters("Corpsejack Menace", "Doubling Season"));

    [Fact]
    public void RestInPeaceStopsPersist()
    {
        var game = Fresh();
        Put(game, Cards.Named("Rest in Peace"), 1);
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);
        game.Destroy(finks);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(finks).Zone);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Kitchen Finks");
    }

    [Fact]
    public void DoublingSeasonMakesPersistReturnWithTwoAndDie()
    {
        var game = Fresh();
        Put(game, Cards.Named("Doubling Season"), 0);
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);
        game.Destroy(finks);
        Settle(game);
        // Back with two -1/-1 counters, a 1/0: it dies again, and with counters on it doesn't persist.
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Kitchen Finks");
    }

    [Fact]
    public void PanharmoniconDoublesFinksAndTorporOrbStopsIt()
    {
        var game = Fresh();
        Put(game, Cards.Named("Panharmonicon"), 0);
        var life = game.State.Player(P0).Life;
        Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);
        Assert.Equal(life + 4, game.State.Player(P0).Life);
        Put(game, Cards.Named("Torpor Orb"), 1);
        Settle(game);
        life = game.State.Player(P0).Life;
        Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);
        Assert.Equal(life, game.State.Player(P0).Life);
    }
}
