using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and ninety-six: probes, all passing, kept as regression tests. "If that creature would die this
/// turn, exile it instead" (Magma Spray, Lava Coil, Disintegrate: now or later that turn, not next turn, over persist and
/// regeneration), and land types under a dependency (613.8): Blood Moon turns Urborg's ability off in either order, Prismatic
/// Omen and Blood Moon go by timestamp, and a Blood-Mooned Urborg pays red but not black.
/// </summary>
public sealed class EngineRoundSevenHundredNinetySixTests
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

    [Fact]
    public void MagmaSprayExilesWhatItKills()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        CastAt(game, aim, "Magma Spray", bear, "Mountain");
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
    }

    [Fact]
    public void MagmaSprayExilesWhatDiesLaterThatTurn()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        CastAt(game, aim, "Magma Spray", bear, "Mountain");
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        CastAt(game, aim, "Shock", bear, "Mountain");
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
    }

    [Fact]
    public void MagmaSprayLapsesWithTheTurn()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        CastAt(game, aim, "Magma Spray", bear, "Mountain");
        game.PlayTurn(P0);
        game.Destroy(bear);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void LavaCoilStopsPersist()
    {
        var (game, aim) = Aimed();
        var finks = Put(game, Cards.Named("Kitchen Finks"), 1);
        CastAt(game, aim, "Lava Coil", finks, "Mountain", "Mountain");
        Assert.Equal(Zone.Exile, game.State.Object(finks).Zone);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Kitchen Finks");
    }

    [Fact]
    public void DisintegrateBeatsRegenerationAndExiles()
    {
        var (game, aim) = Aimed();
        var boa = Put(game, Cards.Named("River Boa"), 0);
        Lands(game, "Forest");
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == boa), P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(boa).CountersOf("regeneration-shield"));
        CastAt(game, aim, "Disintegrate", boa, "Mountain", "Mountain", "Mountain");
        Assert.Equal(Zone.Exile, game.State.Object(boa).Zone);
    }

    [Fact]
    public void DisintegrateAtAPlayerJustDealsDamage()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        Lands(game, "Mountain", "Mountain", "Mountain");
        var card = Put(game, Cards.Named("Disintegrate"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        Assert.True(game.State.Player(P1).Life < 20);
    }

    static ImmutableHashSet<string> SubtypesOf(Game game, ObjectId id) => [.. Characteristics.Of(game.State, game.State.Object(id)).Subtypes];

    [Fact]
    public void BloodMoonMakesUrborgAMountainAndTurnsItOff()
    {
        var game = Fresh();
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        var plains = Put(game, Cards.Basic("Plains"), 0);
        Assert.Contains("Swamp", SubtypesOf(game, plains));
        Put(game, Cards.Named("Blood Moon"), 1);
        Settle(game);
        Assert.Equal(["Mountain"], SubtypesOf(game, urborg));
        Assert.Equal(["Plains"], SubtypesOf(game, plains));
    }

    [Fact]
    public void BloodMoonFirstThenUrborgIsTheSame()
    {
        var game = Fresh();
        Put(game, Cards.Named("Blood Moon"), 1);
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        var plains = Put(game, Cards.Basic("Plains"), 0);
        Settle(game);
        Assert.Equal(["Mountain"], SubtypesOf(game, urborg));
        Assert.Equal(["Plains"], SubtypesOf(game, plains));
    }

    [Fact]
    public void PrismaticOmenAfterBloodMoonGivesEveryType()
    {
        var game = Fresh();
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        Put(game, Cards.Named("Blood Moon"), 1);
        Put(game, Cards.Named("Prismatic Omen"), 0);
        Settle(game);
        Assert.Equal(["Forest", "Island", "Mountain", "Plains", "Swamp"], SubtypesOf(game, urborg).OrderBy(x => x));
    }

    [Fact]
    public void BloodMoonAfterPrismaticOmenLeavesAMountain()
    {
        var game = Fresh();
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        Put(game, Cards.Named("Prismatic Omen"), 0);
        Put(game, Cards.Named("Blood Moon"), 1);
        Settle(game);
        Assert.Equal(["Mountain"], SubtypesOf(game, urborg));
    }

    [Fact]
    public void AMountainedUrborgPaysForAShock()
    {
        var game = Fresh();
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        Put(game, Cards.Named("Blood Moon"), 1);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var dark = Put(game, Cards.Named("Disfigure"), 0, Zone.Hand);
        Settle(game);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == shock);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == dark);
    }
}
