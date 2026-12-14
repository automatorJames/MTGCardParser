using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred: an exception that sets a copy's power and toughness ("except it's 7/7", "a 4/4 black zombie") means
/// the copy doesn't have the characteristic-defining ability that would define them (707.9d) — a Quicksilver Gargantuan copying
/// Nightmare, or God-Pharaoh's Gift's token of it, was a 0/0 that died. Found by mining the special cases another engine's copy
/// code guards. Probes of eternalize, a cloned Nightmare counting its own controller's swamps, and last-known information (a bolt
/// whose target is blinked fizzles; Swords and Fling read the creature as it last was; Bone Splinters' sacrifice is a cost) pass
/// and are kept.
/// </summary>
public sealed class EngineRoundEightHundredTests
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

    [Fact]
    public void QuicksilverGargantuanIsSevenSevenCopyingABear()
    {
        var game = Fresh();
        Bear(game, 1);
        var copy = Gargantuan(game);
        Assert.Equal((7, 7), Stats(game, copy));
    }

    [Fact]
    public void QuicksilverGargantuanIsSevenSevenCopyingNightmare()
    {
        var game = Fresh();
        var nightmare = Nightmare(game, 3);
        Settle(game);
        Assert.Equal((3, 3), Stats(game, nightmare));
        var copy = Gargantuan(game);
        // 707.9d: the exception sets power and toughness, so the characteristic-defining "equal to the number of swamps you
        // control" isn't copied (the copier controls none: it would be a 0/0).
        Assert.Equal(Zone.Battlefield, game.State.Object(copy).Zone);
        Assert.Equal((7, 7), Stats(game, copy));
        Assert.Contains("Flying", Characteristics.Of(game.State, game.State.Object(copy)).Keywords);
    }

    [Fact]
    public void AClonedNightmareCountsItsOwnControllersSwamps()
    {
        var game = Fresh();
        Nightmare(game, 3);
        Put(game, Cards.Basic("Swamp"), 0);
        var clone = CloneIn(game);
        Assert.Equal((1, 1), Stats(game, clone));
    }

    [Fact]
    public void GodPharaohsGiftMakesAFourFourOfNightmare()
    {
        var game = Fresh();
        Put(game, Cards.Named("God-Pharaoh's Gift"), 0);
        var card = Put(game, Cards.Named("Nightmare"), 0, Zone.Graveyard);
        game.PlayTurn(P0);
        var token = game.State.Battlefield.Single(x => x.IsToken);
        Assert.Equal((4, 4), Stats(game, token.Id));
        var traits = Characteristics.Of(game.State, token);
        Assert.Equal([Color.Black], traits.Colors);
        Assert.Contains("Zombie", traits.Subtypes);
        Assert.Contains("Flying", traits.Keywords);
    }

    [Fact]
    public void AnEternalizedTokenIsABlackFourFourWithNoManaCost()
    {
        var game = Fresh();
        var pouncer = Put(game, Cards.Named("Adorned Pouncer"), 0, Zone.Graveyard);
        Lands(game, "Plains", "Plains", "Plains", "Plains", "Plains");
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == pouncer), P0);
        Settle(game);
        var token = game.State.Battlefield.Single(x => x.IsToken);
        Assert.Equal((4, 4), Stats(game, token.Id));
        var traits = Characteristics.Of(game.State, token);
        Assert.Equal([Color.Black], traits.Colors);
        Assert.Contains("Zombie", traits.Subtypes);
        Assert.Contains("Cat", traits.Subtypes);
        Assert.Contains("DoubleStrike", traits.Keywords);
        Assert.Equal(0, token.Card.ManaCost.ManaValue);
        Assert.Equal(Zone.Exile, game.State.Object(pouncer).Zone);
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

    [Fact]
    public void ABoltWhoseTargetIsBlinkedInResponseFizzles()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        aim.Wanted = [TargetRef.Of(bear)];
        Lands(game, "Mountain", "Plains", "Plains");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var blink = Put(game, Cards.Named("Momentary Blink"), 0, Zone.Hand);
        Settle(game);
        Begin(game, bolt);
        Begin(game, blink);
        Settle(game);
        var back = game.State.Battlefield.Single(x => x.Card.Name == "Bear");
        Assert.Equal(0, back.Damage);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void SwordsGivesLifeEqualToTheExiledCreaturesPumpedPower()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(bear, 3, 3, [], game.State.Turn)));
        CastAt(game, aim, "Swords to Plowshares", bear, "Plains");
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(25, game.State.Player(P1).Life);
    }

    [Fact]
    public void FlingDealsTheSacrificedCreaturesLastPower()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        aim.Wanted = [TargetRef.Of(P1), TargetRef.Of(bear)];
        Lands(game, "Mountain", "Mountain");
        var fling = Put(game, Cards.Named("Fling"), 0, Zone.Hand);
        Settle(game);
        Cast(game, fling);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(16, game.State.Player(P1).Life);
    }

    [Fact]
    public void BoneSplintersSacrificeIsACostSoTheSpellStands()
    {
        var (game, aim) = Aimed();
        var mine = Bear(game, 0);
        var theirs = Put(game, Cards.Named("Kitchen Finks"), 1);
        aim.Wanted = [TargetRef.Of(theirs), TargetRef.Of(mine)];
        Lands(game, "Swamp");
        var splinters = Put(game, Cards.Named("Bone Splinters"), 0, Zone.Hand);
        Settle(game);
        Cast(game, splinters);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        // Destroyed, it persists back as a new object.
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Kitchen Finks" && x.CountersOf("-1/-1") == 1);
    }
}
