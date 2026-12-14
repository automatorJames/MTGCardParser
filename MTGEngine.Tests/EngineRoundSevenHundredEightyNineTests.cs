using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eighty-nine: probes of control-changing effects (Act of Treason untaps and ends, Control Magic
/// and Sower of Temptation leaving give the creature back, a Sower killed in response steals nothing, a stolen creature is summoning
/// sick), ward (counters an unpaid bolt, lets a paid one through, ignores its controller's spells), Counterspell and Twincast.
/// All passed as written; they're kept as regression tests.
/// </summary>
public sealed class EngineRoundSevenHundredEightyNineTests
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

    [Fact]
    public void ActOfTreasonEndsAtEndOfTurn()
    {
        var game = Fresh();
        var bear = Bear(game, 1);
        game.Emit(new Tapped(bear));
        Lands(game, "Mountain", "Mountain", "Mountain");
        var act = Put(game, Cards.Named("Act of Treason"), 0, Zone.Hand);
        Settle(game);
        Cast(game, act);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Assert.False(game.State.Object(bear).Tapped);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void ControlMagicLeavingGivesTheCreatureBack()
    {
        var game = Fresh();
        var bear = Bear(game, 1);
        Lands(game, "Island", "Island", "Island", "Island");
        var magic = Put(game, Cards.Named("Control Magic"), 0, Zone.Hand);
        Settle(game);
        Cast(game, magic);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        game.MoveToZone(magic, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void SowerOfTemptationLeavingGivesTheCreatureBack()
    {
        var game = Fresh();
        var bear = Bear(game, 1);
        Lands(game, "Island", "Island", "Island", "Island");
        var sower = Put(game, Cards.Named("Sower of Temptation"), 0, Zone.Hand);
        Settle(game);
        Cast(game, sower);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        game.MoveToZone(sower, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void SowerKilledInResponseStealsNothing()
    {
        var game = Fresh();
        var bear = Bear(game, 1);
        Lands(game, "Island", "Island", "Island", "Island");
        var sower = Put(game, Cards.Named("Sower of Temptation"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == sower), P0);
        game.ResolveStack(limit: 1);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.MoveToZone(sower, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void AStolenCreatureCantAttackTheTurnItIsStolen()
    {
        var game = Fresh();
        var bear = Bear(game, 1);
        Lands(game, "Island", "Island", "Island", "Island");
        var magic = Put(game, Cards.Named("Control Magic"), 0, Zone.Hand);
        Settle(game);
        Cast(game, magic);
        Assert.True(game.State.Object(bear).EnteredThisTurn);
    }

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

    static void Begin(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    [Fact]
    public void WardCountersABoltItsCasterCantPayFor()
    {
        var (game, aim) = Aimed();
        var tortoise = Put(game, Cards.Named("Hexbane Tortoise"), 1);
        aim.Wanted = [TargetRef.Of(tortoise)];
        Lands(game, "Mountain");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        Cast(game, bolt);
        Assert.Equal(0, Damage(game, tortoise));
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Contains(game.Log, x => x is Triggered);
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void WardLetsABoltThroughWhenPaid()
    {
        var (game, aim) = Aimed();
        var tortoise = Put(game, Cards.Named("Hexbane Tortoise"), 1);
        aim.Wanted = [TargetRef.Of(tortoise)];
        Lands(game, "Mountain", "Mountain", "Mountain");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        Cast(game, bolt);
        var untapped = game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand && !x.Tapped);
        // Its caster pays {2}, and the bolt kills the 2/2.
        Assert.Equal(0, untapped);
        Assert.Equal(Zone.Graveyard, game.State.Object(tortoise).Zone);
    }

    [Fact]
    public void WardIgnoresItsOwnControllersSpells()
    {
        var game = Fresh();
        var tortoise = Put(game, Cards.Named("Hexbane Tortoise"), 0);
        Lands(game, "Forest");
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        Settle(game);
        Cast(game, growth);
        Assert.Equal((Stats(game, tortoise).Item1), Cards.Named("Hexbane Tortoise").Power + 3);
    }

    [Fact]
    public void CounterspellCountersTheSpell()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        Lands(game, "Mountain", "Island", "Island");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var counter = Put(game, Cards.Named("Counterspell"), 0, Zone.Hand);
        Settle(game);
        Begin(game, bolt);
        Begin(game, counter);
        Settle(game);
        Assert.Equal(20, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(counter).Zone);
        Assert.Empty(game.State.Stack);
    }

    [Fact]
    public void TwincastCopiesAShock()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        Lands(game, "Mountain", "Island", "Island");
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var twin = Put(game, Cards.Named("Twincast"), 0, Zone.Hand);
        Settle(game);
        Begin(game, shock);
        Begin(game, twin);
        Settle(game);
        Assert.Equal(16, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Empty(game.State.Stack);
    }
}
