using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and two: cost-modification probes sourced from the special cases another engine's cost code guards,
/// all passing, kept as regression tests (601.2f): Trinisphere's minimum applies after reductions and taxes, Thalia and Baral
/// cancel, Baral reduces only generic mana, Thalia spares creature spells, Sphere of Resistance taxes everything.
/// </summary>
public sealed class EngineRoundEightHundredTwoTests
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

    static ObjectId CloneIn(Game game, string name = "Clone")
    {
        Lands(game, "Island", "Island", "Island", "Island", "Island");
        var clone = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        Cast(game, clone);
        return clone;
    }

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

    static ObjectId Gargantuan(Game game)
    {
        Lands(game, "Island", "Island", "Island", "Island", "Island", "Island", "Island");
        var card = Put(game, Cards.Named("Quicksilver Gargantuan"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        return card;
    }

    static ObjectId Nightmare(Game game, int swamps)
    {
        for (var i = 0; i < swamps; i++)
            Put(game, Cards.Basic("Swamp"), 1);
        return Put(game, Cards.Named("Nightmare"), 1);
    }

    static void CastAt(Game game, Aim aim, string name, ObjectId at, params string[] lands)
    {
        aim.Wanted = [TargetRef.Of(at)];
        Lands(game, lands);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
    }

    static void Begin(Game game, ObjectId card) =>
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);

    /// <summary>Whether <paramref name="spell"/> can be cast with exactly these lands under the given permanents.</summary>
    static bool Castable(string spell, string[] permanents, params string[] lands)
    {
        var game = Fresh();
        foreach (var name in permanents)
            Put(game, Cards.Named(name), name == "Thalia, Guardian of Thraben" || name == "Sphere of Resistance" ? 1 : 0);
        Lands(game, lands);
        var card = Put(game, Cards.Named(spell), 0, Zone.Hand);
        Settle(game);
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    [Fact]
    public void TrinisphereMakesABoltCostThree()
    {
        Assert.False(Castable("Lightning Bolt", ["Trinisphere"], "Mountain", "Mountain"));
        Assert.True(Castable("Lightning Bolt", ["Trinisphere"], "Mountain", "Mountain", "Mountain"));
    }

    [Fact]
    public void TrinisphereAppliesAfterReductions()
    {
        Assert.False(Castable("Lightning Bolt", ["Trinisphere", "Baral, Chief of Compliance"], "Mountain", "Mountain"));
        Assert.True(Castable("Lightning Bolt", ["Trinisphere", "Baral, Chief of Compliance"], "Mountain", "Mountain", "Mountain"));
    }

    [Fact]
    public void TrinisphereDoesNothingToAnExpensiveSpell()
    {
        Assert.True(Castable("Wrath of God", ["Trinisphere"], "Plains", "Plains", "Plains", "Plains"));
    }

    [Fact]
    public void ThaliaAndBaralCancelOnABolt()
    {
        Assert.True(Castable("Lightning Bolt", ["Thalia, Guardian of Thraben", "Baral, Chief of Compliance"], "Mountain"));
        Assert.False(Castable("Lightning Bolt", ["Thalia, Guardian of Thraben"], "Mountain"));
    }

    [Fact]
    public void BaralDoesntReduceColoredMana()
    {
        Assert.False(Castable("Counterspell", ["Baral, Chief of Compliance"], "Island"));
    }

    [Fact]
    public void BaralReducesGeneric()
    {
        Assert.False(Castable("Divination", [], "Island", "Island"));
        Assert.True(Castable("Divination", ["Baral, Chief of Compliance"], "Island", "Island"));
    }

    [Fact]
    public void ThaliaDoesntTaxCreatureSpells()
    {
        Assert.True(Castable("Grizzly Bears", ["Thalia, Guardian of Thraben"], "Forest", "Forest"));
    }

    [Fact]
    public void SphereTaxesEverySpell()
    {
        Assert.False(Castable("Grizzly Bears", ["Sphere of Resistance"], "Forest", "Forest"));
        Assert.True(Castable("Grizzly Bears", ["Sphere of Resistance"], "Forest", "Forest", "Forest"));
    }

    [Fact]
    public void SphereAndTrinisphereMakeABoltCostThreeNotFour()
    {
        Assert.True(Castable("Lightning Bolt", ["Trinisphere", "Sphere of Resistance"], "Mountain", "Mountain", "Mountain"));
    }
}
