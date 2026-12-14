using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and twenty-one: probes, all passing, kept as regression tests — mana production changes beside triggered
/// mana (Damping Sphere on Ancient Tomb, Contamination with Wild Growth, Mana Reflection not doubling Wild Growth's {g}) and Pithing
/// Needle leaving mana abilities usable (Mind Stone, Mishra's Factory).
/// </summary>
public sealed class EngineRoundEightHundredTwentyOneTests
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
        Lands(game, "Plains", "Plains", "Plains", "Plains", "Plains", "Plains");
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

    static Characteristics Of(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));


    static bool Castable(Game game, string cost)
    {
        var card = Put(game, Creature("Probe", cost, 1, 1, "Human"), 0, Zone.Hand);
        Settle(game);
        var can = game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
        game.MoveToZone(card, Zone.Exile);
        return can;
    }

    [Fact]
    public void DampingSphereMakesAncientTombTapForOneColorless()
    {
        var game = Fresh();
        Put(game, Cards.Named("Damping Sphere"), 1);
        Put(game, Cards.Named("Ancient Tomb"), 0);
        Assert.True(Castable(game, "{1}"));
        Assert.False(Castable(game, "{2}"));
    }

    [Fact]
    public void ContaminationTurnsTheForestBlackButNotWildGrowthsGreen()
    {
        var game = Fresh();
        Put(game, Cards.Named("Contamination"), 1);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var growth = Put(game, Cards.Named("Wild Growth"), 0);
        game.Emit(new Attached(growth, forest, null));
        Assert.True(Castable(game, "{B}{G}"));
        Assert.False(Castable(game, "{G}{G}"));
        var spell = Put(game, Creature("Ogre", "{B}{G}", 2, 2, "Ogre"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        Assert.Single(game.State.Stack);
    }

    [Fact]
    public void ManaReflectionDoesNotDoubleWildGrowthsTrigger()
    {
        // Mana Reflection doubles what a permanent tapped for mana produces; Wild Growth's additional {g} comes from an enchantment's
        // triggered ability, not the land, so a Forest makes {g}{g} plus {g}: three.
        var game = Fresh();
        Put(game, Cards.Named("Mana Reflection"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var growth = Put(game, Cards.Named("Wild Growth"), 0);
        game.Emit(new Attached(growth, forest, null));
        Assert.True(Castable(game, "{2}{G}"));
        Assert.False(Castable(game, "{3}{G}"));
    }

    static ObjectId Needle(Game game, string name, int controller = 1)
    {
        var needle = Put(game, Cards.Named("Pithing Needle"), controller);
        game.Emit(new ChoiceRecorded(needle, "CardName", name));
        Settle(game);
        return needle;
    }

    [Theory]
    [InlineData("Mind Stone", false)]
    [InlineData("Sol Ring", true)]
    public void PithingNeedleStopsMindStonesDrawButNotItsMana(string named, bool draws)
    {
        var game = Fresh();
        Needle(game, named);
        var stone = Put(game, Cards.Named("Mind Stone"), 0);
        Lands(game, "Forest");
        Settle(game);
        Assert.True(Castable(game, "{1}{G}"));
        Assert.Equal(draws, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == stone));
    }

    [Fact]
    public void PithingNeedleOnMishrasFactoryLeavesItsMana()
    {
        var game = Fresh();
        Needle(game, "Mishra's Factory");
        var factory = Put(game, Cards.Named("Mishra's Factory"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        Assert.True(Castable(game, "{1}{G}"));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == factory);
    }
}
