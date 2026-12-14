using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and ninety-three: layer 7b in timestamp order (613.4b, 613.7). Lasting effects that set base power and
/// toughness were applied before every static one, so Lignify's 0/4 beat a Turn to Frog cast after it. The object's own
/// characteristic-defining "its power is …" still comes first (7a); the rest now go by timestamp. Probes of switching (7d after
/// auras, pumps and counters, a switch to toughness 0) and of Lignify taking away protection pass and are kept.
/// </summary>
public sealed class EngineRoundSevenHundredNinetyThreeTests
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

    [Fact]
    public void ASwitchComesAfterAnAurasPump()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        Aura(game, "Unholy Strength", bear);
        Assert.Equal((4, 3), Stats(game, bear));
        CastAt(game, aim, "Inside Out", bear, "Island", "Island");
        Assert.Equal((3, 4), Stats(game, bear));
    }

    [Fact]
    public void APumpAfterTheSwitchIsStillSwitched()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        Aura(game, "Unholy Strength", bear);
        CastAt(game, aim, "Inside Out", bear, "Island", "Island");
        CastAt(game, aim, "Giant Growth", bear, "Forest");
        Assert.Equal((6, 7), Stats(game, bear));
    }

    [Fact]
    public void LignifySetsTheBaseUnderTheAurasPumpAndCounters()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Aura(game, "Unholy Strength", bear);
        Aura(game, "Lignify", bear);
        Assert.Equal((3, 6), Stats(game, bear));
        Assert.Contains("Treefolk", Characteristics.Of(game.State, game.State.Object(bear)).Subtypes);
        Assert.DoesNotContain("Bear", Characteristics.Of(game.State, game.State.Object(bear)).Subtypes);
        CastAt(game, aim, "Inside Out", bear, "Island", "Island");
        Assert.Equal((6, 3), Stats(game, bear));
    }

    [Fact]
    public void LignifyTakesAwayProtection()
    {
        var (game, aim) = Aimed();
        var knight = Put(game, Cards.Named("White Knight"), 1);
        Aura(game, "Lignify", knight, 0);
        var traits = Characteristics.Of(game.State, game.State.Object(knight));
        Assert.DoesNotContain(traits.Keywords, x => x.StartsWith("Protection") || x == "FirstStrike");
        Assert.Equal((0, 4), Stats(game, knight));
        aim.Wanted = [TargetRef.Of(knight)];
        Lands(game, "Swamp", "Swamp");
        var blade = Put(game, Cards.Named("Doom Blade"), 0, Zone.Hand);
        Settle(game);
        Cast(game, blade);
        Assert.Equal(Zone.Graveyard, game.State.Object(knight).Zone);
    }

    [Fact]
    public void TurnToFrogAfterLignifyWinsByTimestamp()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        Aura(game, "Lignify", bear);
        CastAt(game, aim, "Turn to Frog", bear, "Island", "Island");
        Assert.Equal((1, 1), Stats(game, bear));
        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Contains("Frog", traits.Subtypes);
        Assert.DoesNotContain("Treefolk", traits.Subtypes);
        Assert.Contains(Color.Blue, traits.Colors);
    }

    [Fact]
    public void TurnToFrogKeepsCounters()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        CastAt(game, aim, "Turn to Frog", bear, "Island", "Island");
        Assert.Equal((3, 3), Stats(game, bear));
    }

    [Fact]
    public void ACreatureWhoseToughnessIsSwitchedToZeroDies()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        Aura(game, "Lignify", bear);
        CastAt(game, aim, "Inside Out", bear, "Island", "Island");
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void LignifyAfterTurnToFrogWinsByTimestamp()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        CastAt(game, aim, "Turn to Frog", bear, "Island", "Island");
        Assert.Equal((1, 1), Stats(game, bear));
        Aura(game, "Lignify", bear);
        Assert.Equal((0, 4), Stats(game, bear));
        Assert.Contains("Treefolk", Characteristics.Of(game.State, game.State.Object(bear)).Subtypes);
    }

    [Fact]
    public void TheFrogEndsAndLignifyRemains()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        Aura(game, "Lignify", bear);
        CastAt(game, aim, "Turn to Frog", bear, "Island", "Island");
        game.PlayTurn(P0);
        Assert.Equal((0, 4), Stats(game, bear));
    }
}
