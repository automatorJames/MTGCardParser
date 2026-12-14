using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and eight: replacement-effect probes across subsystems, all passing, kept as regression tests.
/// Platinum Emperion over Tainted Remedy, Worship through Furnace of Rath (and not without a creature), wither on an
/// indestructible 0/1, Rest in Peace stopping persist and "dies" triggers, Phyrexian Unlife's damage as poison below 1 life.
/// </summary>
public sealed class EngineRoundEightHundredEightTests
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

    static int Life(Game game, PlayerId p) => game.State.Player(p).Life;

    [Fact]
    public void PlatinumEmperionStopsTaintedRemedysLoss()
    {
        var game = Fresh();
        Put(game, Cards.Named("Tainted Remedy"), 0);
        Put(game, Cards.Named("Platinum Emperion"), 1);
        Settle(game);
        game.ChangeLife(P1, 3, "test");
        Settle(game);
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void TaintedRemedyTurnsAnOpponentsGainIntoLoss()
    {
        var game = Fresh();
        Put(game, Cards.Named("Tainted Remedy"), 0);
        Settle(game);
        game.ChangeLife(P1, 3, "test");
        game.ChangeLife(P0, 3, "test");
        Settle(game);
        Assert.Equal(17, Life(game, P1));
        Assert.Equal(23, Life(game, P0));
    }

    [Fact]
    public void WorshipHoldsLifeAtOneThroughDoubledDamage()
    {
        var game = Fresh();
        Put(game, Cards.Named("Worship"), 0);
        Bear(game, 0);
        Put(game, Cards.Named("Furnace of Rath"), 1);
        var source = Bear(game, 1);
        Settle(game);
        game.ChangeLife(P0, -15, "test");
        game.DealDamage(source, TargetRef.Of(P0), 3, combat: false);
        Settle(game);
        Assert.Equal(1, Life(game, P0));
        Assert.False(game.State.Over);
    }

    [Fact]
    public void WorshipWithoutACreatureDoesNothing()
    {
        var game = Fresh();
        Put(game, Cards.Named("Worship"), 0);
        var source = Bear(game, 1);
        Settle(game);
        game.ChangeLife(P0, -15, "test");
        game.DealDamage(source, TargetRef.Of(P0), 6, combat: false);
        Settle(game);
        Assert.True(game.State.Over);
        Assert.Equal(P1, game.State.Winner);
    }

    [Fact]
    public void WitherDamageKillsAnIndestructibleOneToughnessCreature()
    {
        var game = Fresh();
        var ramgang = Put(game, Cards.Named("Boggart Ram-Gang"), 1);
        var myr = Put(game, Cards.Named("Darksteel Myr"), 0);
        Settle(game);
        game.DealDamage(ramgang, TargetRef.Of(myr), 1, combat: false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(myr).Zone);
    }

    [Fact]
    public void RestInPeaceStopsPersistAndDiesTriggers()
    {
        var game = Fresh();
        Put(game, Cards.Named("Rest in Peace"), 1);
        Put(game, Cards.Named("Blood Artist"), 0);
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);
        var before = Life(game, P0);
        game.Destroy(finks);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(finks).Zone);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Kitchen Finks");
        Assert.Equal(before, Life(game, P0));
    }

    [Fact]
    public void PhyrexianUnlifeTurnsDamageToPoisonBelowOne()
    {
        var game = Fresh();
        Put(game, Cards.Named("Phyrexian Unlife"), 0);
        var source = Bear(game, 1);
        Settle(game);
        game.ChangeLife(P0, -19, "test");
        game.DealDamage(source, TargetRef.Of(P0), 3, combat: false);
        Settle(game);
        Assert.Equal(-2, Life(game, P0));
        Assert.False(game.State.Over);
        game.DealDamage(source, TargetRef.Of(P0), 2, combat: false);
        Settle(game);
        Assert.Equal(-2, Life(game, P0));
        Assert.Equal(2, game.State.Player(P0).Poison);
    }
}
