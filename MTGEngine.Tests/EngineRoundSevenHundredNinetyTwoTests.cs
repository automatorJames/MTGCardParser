using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and ninety-two: probes, all passing, kept as regression tests. Prevention shields (Healing Salve's
/// "the next 3 damage" stops a Shock, is shared across two, covers a Bolt, ends with the turn; or its life-gain mode), and end-step
/// and delayed triggers (Ball Lightning, Kiki-Jiki's hasty token, Flickerwisp's return to its owner, Cloudshift making a new object
/// that enters afresh, Blood Artist seeing every creature that dies beside it).
/// </summary>
public sealed class EngineRoundSevenHundredNinetyTwoTests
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

    static (Game Game, Aim Aim, ObjectId Bear) Salved()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        aim.Wanted = [TargetRef.Of(bear)];
        aim.Choice = ["prevent"];
        Lands(game, "Plains", "Mountain", "Mountain");
        var salve = Put(game, Cards.Named("Healing Salve"), 0, Zone.Hand);
        Settle(game);
        Cast(game, salve);
        return (game, aim, bear);
    }

    [Fact]
    public void HealingSalvePreventsAShock()
    {
        var (game, _, bear) = Salved();
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Settle(game);
        Cast(game, shock);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(0, game.State.Object(bear).Damage);
    }

    [Fact]
    public void HealingSalvesThreeAreSharedAcrossTwoShocks()
    {
        var (game, _, bear) = Salved();
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var second = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Settle(game);
        Cast(game, shock);
        Cast(game, second);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(1, game.State.Object(bear).Damage);
    }

    [Fact]
    public void HealingSalveLeavesTheRestOfABolt()
    {
        var (game, aim, bear) = Salved();
        var player = TargetRef.Of(P1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        Cast(game, bolt);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(0, game.State.Object(bear).Damage);
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void HealingSalveEndsWithTheTurn()
    {
        var (game, _, bear) = Salved();
        game.PlayTurn(P0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Settle(game);
        Cast(game, shock);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void HealingSalveCanGainLifeInstead()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P0)];
        aim.Choice = ["gains"];
        Lands(game, "Plains");
        var salve = Put(game, Cards.Named("Healing Salve"), 0, Zone.Hand);
        Settle(game);
        Cast(game, salve);
        Assert.Equal(23, game.State.Player(P0).Life);
    }

    [Fact]
    public void BallLightningIsSacrificedAtTheEndStep()
    {
        var game = Fresh();
        var ball = Put(game, Cards.Named("Ball Lightning"), 0);
        game.PlayTurn(P0);
        Assert.Equal(Zone.Graveyard, game.State.Object(ball).Zone);
    }

    [Fact]
    public void KikiJikisTokenHasHasteAndGoesAtTheEndStep()
    {
        var (game, aim) = Aimed();
        var kiki = Put(game, Cards.Named("Kiki-Jiki, Mirror Breaker"), 0);
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        aim.Wanted = [TargetRef.Of(finks)];
        Settle(game);
        var before = game.State.Player(P0).Life;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == kiki), P0);
        Settle(game);
        var token = game.State.Battlefield.Single(x => x.IsToken && x.Card.Name == "Kitchen Finks");
        Assert.Equal(before + 2, game.State.Player(P0).Life);
        Assert.Contains("Haste", Characteristics.Of(game.State, token).Keywords);
        game.PlayTurn(P0);
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
        Assert.Equal(Zone.Battlefield, game.State.Object(finks).Zone);
    }

    [Fact]
    public void FlickerwispReturnsWhatItExiledAtTheEndStep()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        aim.Wanted = [TargetRef.Of(bear)];
        Lands(game, "Plains", "Plains", "Plains", "Plains");
        var wisp = Put(game, Cards.Named("Flickerwisp"), 0, Zone.Hand);
        Settle(game);
        Cast(game, wisp);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        game.PlayTurn(P0);
        var back = game.State.Battlefield.SingleOrDefault(x => x.Card.Name == "Bear");
        Assert.NotNull(back);
        Assert.Equal(P1, back.Controller);
    }

    [Fact]
    public void CloudshiftRetriggersEntersAndMakesANewObject()
    {
        var (game, aim) = Aimed();
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        game.Emit(new CountersChanged(finks, "-1/-1", 1));
        aim.Wanted = [TargetRef.Of(finks)];
        Lands(game, "Plains");
        var shift = Put(game, Cards.Named("Cloudshift"), 0, Zone.Hand);
        Settle(game);
        var before = game.State.Player(P0).Life;
        Cast(game, shift);
        Assert.Equal(before + 2, game.State.Player(P0).Life);
        var back = game.State.Battlefield.Single(x => x.Card.Name == "Kitchen Finks");
        Assert.Equal(0, back.CountersOf("-1/-1"));
    }

    [Fact]
    public void BloodArtistSeesEveryCreatureThatDiesWithIt()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        Put(game, Cards.Named("Blood Artist"), 0);
        Bear(game, 1);
        Bear(game, 1);
        Lands(game, "Plains", "Plains", "Plains", "Plains");
        var wrath = Put(game, Cards.Named("Wrath of God"), 0, Zone.Hand);
        Settle(game);
        Cast(game, wrath);
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(23, game.State.Player(P0).Life);
    }
}
