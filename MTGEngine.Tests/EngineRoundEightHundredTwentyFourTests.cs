using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and twenty-four: damage replacement order probes (616.1), all passing, kept as regression tests — the
/// damaged player orders Furnace of Rath against Benevolent Unicorn and Ghosts of the Innocent, Divine Presence applying once a doubling
/// lifts the damage over its threshold and not again after, Pyromancer's Swath feeding Phytohydra's counters and leaving creatures' damage alone.
/// </summary>
public sealed class EngineRoundEightHundredTwentyFourTests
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

    static int Burn(string spell, string first, params string[] modifiers)
    {
        var aim = new Aim();
        var victim = new Aim { Choice = [first] };
        var game = Started(aim, victim);
        foreach (var name in modifiers)
            Put(game, Cards.Named(name), 1);
        Lands(game, "Mountain", "Mountain", "Mountain", "Mountain", "Mountain");
        var burn = Put(game, Cards.Named(spell), 0, Zone.Hand);
        Settle(game);
        aim.Wanted = [TargetRef.Of(P1)];
        Cast(game, burn);
        Settle(game);
        return 20 - game.State.Player(P1).Life;
    }

    [Theory]
    [InlineData("Unicorn", 2)]
    [InlineData("Furnace", 3)]
    public void FurnaceAndUnicornApplyInTheOrderTheDamagedPlayerChooses(string first, int dealt) =>
        Assert.Equal(dealt, Burn("Shock", first, "Furnace of Rath", "Benevolent Unicorn"));

    [Theory]
    [InlineData("Ghosts", 2)]
    [InlineData("Furnace", 2)]
    public void GhostsAndFurnaceApplyInTheOrderChosen(string first, int dealt) =>
        Assert.Equal(dealt, Burn("Shock", first, "Furnace of Rath", "Ghosts of the Innocent"));

    [Theory]
    [InlineData("Divine")]
    [InlineData("Furnace")]
    public void DivinePresenceCapsShockOnceFurnaceDoublesIt(string first) =>
        Assert.Equal(3, Burn("Shock", first, "Furnace of Rath", "Divine Presence"));

    [Theory]
    [InlineData("Divine", 6)]
    [InlineData("Furnace", 3)]
    public void DivinePresenceThenFurnaceOnLavaAxe(string first, int dealt) =>
        Assert.Equal(dealt, Burn("Lava Axe", first, "Furnace of Rath", "Divine Presence"));

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 2)]
    public void PhytohydraTakesCountersForShockPlusSwath(bool swath, int counters)
    {
        var aim = new Aim();
        var game = Started(aim, new PassiveAgent());
        if (swath)
            Put(game, Cards.Named("Pyromancer's Swath"), 0);
        var hydra = Put(game, Cards.Named("Phytohydra"), 1);
        Lands(game, "Mountain");
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Settle(game);
        aim.Wanted = [TargetRef.Of(hydra)];
        Cast(game, shock);
        Settle(game);
        Assert.Equal(counters, game.State.Object(hydra).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(hydra).Damage);
    }

    [Fact]
    public void SwathDoesNotAddToACreaturesDamage()
    {
        var game = Fresh();
        Put(game, Cards.Named("Pyromancer's Swath"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: false);
        Assert.Equal(18, game.State.Player(P1).Life);
    }
}
