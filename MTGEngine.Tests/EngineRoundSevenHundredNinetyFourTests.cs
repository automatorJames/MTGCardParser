using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and ninety-four: probes, all passing, kept as regression tests. Layer 6 in timestamp order (Turn to
/// Frog and Lignify take away an aura's flying when later, not when earlier; the aura's legendary stays), and counterspells (Mana
/// Leak unpaid, Remand, Memory Lapse, Essence Scatter's creature-only target, Abrupt Decay and Supreme Verdict uncounterable).
/// </summary>
public sealed class EngineRoundSevenHundredNinetyFourTests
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
    public void TurnToFrogAfterTheAuraTakesItsFlying()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        Aura(game, "On Serra's Wings", bear);
        Assert.Contains("Flying", KeywordsOf(game, bear));
        CastAt(game, aim, "Turn to Frog", bear, "Island", "Island");
        Assert.DoesNotContain("Flying", KeywordsOf(game, bear));
        Assert.DoesNotContain("Lifelink", KeywordsOf(game, bear));
        // The aura's +1/+1 is layer 7c, after the frog's 1/1: 2/2.
        Assert.Equal((2, 2), Stats(game, bear));
    }

    [Fact]
    public void AnAuraAfterTurnToFrogGivesFlying()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        CastAt(game, aim, "Turn to Frog", bear, "Island", "Island");
        Aura(game, "On Serra's Wings", bear);
        Assert.Contains("Flying", KeywordsOf(game, bear));
        Assert.Contains("Lifelink", KeywordsOf(game, bear));
        Assert.Equal((2, 2), Stats(game, bear));
    }

    [Fact]
    public void LignifyAfterTheAuraTakesItsFlying()
    {
        var game = Fresh();
        var bear = Bear(game, 0);
        Aura(game, "On Serra's Wings", bear);
        Aura(game, "Lignify", bear);
        Assert.DoesNotContain("Flying", KeywordsOf(game, bear));
        Assert.Equal((1, 5), Stats(game, bear));
    }

    [Fact]
    public void AnAuraAfterLignifyGivesFlying()
    {
        var game = Fresh();
        var bear = Bear(game, 0);
        Aura(game, "Lignify", bear);
        Aura(game, "On Serra's Wings", bear);
        Assert.Contains("Flying", KeywordsOf(game, bear));
    }

    [Fact]
    public void TurnToFrogAfterTheAuraKeepsItLegendary()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        Aura(game, "On Serra's Wings", bear);
        CastAt(game, aim, "Turn to Frog", bear, "Island", "Island");
        Assert.Contains("Legendary", Characteristics.Of(game.State, game.State.Object(bear)).Supertypes);
    }

    [Fact]
    public void ManaLeakCountersWhenItsControllerCantPay()
    {
        var game = Fresh();
        Lands(game, "Mountain", "Island", "Island");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var leak = Put(game, Cards.Named("Mana Leak"), 0, Zone.Hand);
        Settle(game);
        Begin(game, bolt);
        Begin(game, leak);
        Settle(game);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(20, game.State.Player(P1).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void RemandReturnsTheSpellAndDraws()
    {
        var game = Fresh();
        Lands(game, "Mountain", "Island", "Island");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var remand = Put(game, Cards.Named("Remand"), 0, Zone.Hand);
        Settle(game);
        var hand = game.State.Player(P0).Hand.Count;
        Begin(game, bolt);
        Begin(game, remand);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(remand).Zone);
        // Less the bolt and Remand, plus the bolt back and the card drawn.
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Fact]
    public void MemoryLapsePutsItOnTop()
    {
        var game = Fresh();
        Lands(game, "Mountain", "Island", "Island");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var lapse = Put(game, Cards.Named("Memory Lapse"), 0, Zone.Hand);
        Settle(game);
        Begin(game, bolt);
        Begin(game, lapse);
        Settle(game);
        Assert.Equal(Zone.Library, game.State.Object(bolt).Zone);
        Assert.Equal(bolt, game.State.Player(P0).Library[0]);
    }

    [Fact]
    public void AbruptDecayCantBeCountered()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        aim.Wanted = [TargetRef.Of(bear)];
        Lands(game, "Swamp", "Forest", "Island", "Island");
        var decay = Put(game, Cards.Named("Abrupt Decay"), 0, Zone.Hand);
        var counter = Put(game, Cards.Named("Counterspell"), 0, Zone.Hand);
        Settle(game);
        Begin(game, decay);
        if (game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == counter))
            Begin(game, counter);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(decay).Zone);
    }

    [Fact]
    public void EssenceScatterCantTargetAnInstant()
    {
        var game = Fresh();
        Lands(game, "Mountain", "Island", "Island");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var scatter = Put(game, Cards.Named("Essence Scatter"), 0, Zone.Hand);
        Settle(game);
        Begin(game, bolt);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == scatter);
    }

    [Fact]
    public void EssenceScatterCountersACreatureSpell()
    {
        var game = Fresh();
        Lands(game, "Forest", "Forest", "Island", "Island");
        var finks = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        var scatter = Put(game, Cards.Named("Essence Scatter"), 0, Zone.Hand);
        Settle(game);
        Begin(game, finks);
        Begin(game, scatter);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(finks).Zone);
    }

    [Fact]
    public void SupremeVerdictCantBeCountered()
    {
        var game = Fresh();
        var bear = Bear(game, 1);
        Lands(game, "Plains", "Plains", "Plains", "Island", "Island", "Island");
        var verdict = Put(game, Cards.Named("Supreme Verdict"), 0, Zone.Hand);
        var counter = Put(game, Cards.Named("Counterspell"), 0, Zone.Hand);
        Settle(game);
        Begin(game, verdict);
        if (game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == counter))
            Begin(game, counter);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }
}
