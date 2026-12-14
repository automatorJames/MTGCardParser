using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and ninety-eight: copy probes, all passing, kept as regression tests. A clone copies the printed card
/// under Lignify and under a pump; a clone of a token isn't a token (and persists as the Clone card); a clone of Spark Double's
/// copy keeps "isn't legendary" (707.9b) but not the counter it entered with.
/// </summary>
public sealed class EngineRoundSevenHundredNinetyEightTests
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

    [Fact]
    public void ACloneOfALignifiedCreatureCopiesThePrintedCard()
    {
        var game = Fresh();
        var finks = Put(game, Cards.Named("Kitchen Finks"), 1);
        var lignify = Put(game, Cards.Named("Lignify"), 1);
        game.Emit(new Attached(lignify, finks, null));
        Settle(game);
        Assert.Equal((0, 4), Stats(game, finks));
        var clone = CloneIn(game);
        Assert.Equal((3, 2), Stats(game, clone));
        Assert.Equal(22, game.State.Player(P0).Life);
    }

    [Fact]
    public void ACloneOfATokenIsNotAToken()
    {
        var game = Fresh();
        var token = Put(game, Cards.Named("Kitchen Finks") with { IsToken = true }, 1);
        var clone = CloneIn(game);
        Assert.False(game.State.Object(clone).IsToken);
        Assert.Equal("Kitchen Finks", game.State.Object(clone).Card.Name);
        // Dying, it persists: the Clone card comes back (and may copy again), where a token would cease to exist.
        game.Destroy(clone);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(clone).Zone);
        Assert.Equal(1, game.State.Object(clone).CountersOf("-1/-1"));
    }

    [Fact]
    public void ACloneOfSparkDoublesCopyKeepsTheExceptions()
    {
        var (game, aim) = Aimed();
        var thalia = Put(game, Cards.Named("Thalia, Guardian of Thraben"), 0);
        var spark = CloneIn(game, "Spark Double");
        Assert.Equal(1, game.State.Object(spark).CountersOf("+1/+1"));
        aim.Wanted = [TargetRef.Of(spark)];
        var clone = CloneIn(game);
        // 707.9b: "isn't legendary" is part of what Spark Double copied, so the clone of it isn't legendary either: all three stay.
        Assert.Equal(Zone.Battlefield, game.State.Object(thalia).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(spark).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(clone).Zone);
        Assert.DoesNotContain("Legendary", Characteristics.Of(game.State, game.State.Object(clone)).Supertypes);
        // Its +1/+1 counter came as Spark Double entered, and isn't copied.
        Assert.Equal(0, game.State.Object(clone).CountersOf("+1/+1"));
    }

    [Fact]
    public void ACloneOfAGiantGrownCreatureIsUnpumped()
    {
        var game = Fresh();
        var bear = Bear(game, 1);
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(bear, 3, 3, ["Trample"], game.State.Turn)));
        var clone = CloneIn(game);
        Assert.Equal((2, 2), Stats(game, clone));
        Assert.DoesNotContain("Trample", Characteristics.Of(game.State, game.State.Object(clone)).Keywords);
    }
}
