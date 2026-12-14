using MTGEngine.Agents;
using System.Collections.Immutable;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eighty-one: probes of several replacement effects on one event (616), all passing, kept as
/// regression tests. Rest in Peace means nothing dies (no Blood Artist, no persist); Kalitas and Rest in Peace exile once; Hardened
/// Scales with Doubling Season gives 3 or 4 by the order chosen, with Winding Constrictor 3; Torbran and Furnace of Rath in either
/// order; Gisela doubles and halves; Solemnity or Melira lets Kitchen Finks persist forever; Laboratory Maniac wins instead of losing.
/// </summary>
public sealed class EngineRoundSevenHundredEightyOneTests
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

    static Game Fresh() => Started(new EagerAgent(), new EagerAgent());

    static int Triggers(Game game, ObjectId source) =>
        game.Log.OfType<Triggered>().Count(x => x.Item.Source == source);

    static EffectContext About(Game game, PlayerId controller, ObjectId it) =>
        new(game, controller, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Last: [TargetRef.Of(it)]);

    static void PlusOne(Game game, ObjectId creature, int count = 1) =>
        Interpreter.Execute(new PutCounters(new Reference(null, "it"), new CounterSpec("+1/+1", new Fixed(count))), About(game, game.State.Object(creature).Controller, creature));

    [Fact]
    public void UnderRestInPeaceNothingDies()
    {
        var game = Fresh();
        Put(game, Cards.Named("Rest in Peace"), 1);
        var artist = Put(game, Cards.Named("Blood Artist"), 0);
        var bear = Bear(game, 0);
        Settle(game);
        game.Destroy(bear, false);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(0, Triggers(game, artist));
    }

    [Fact]
    public void UnderRestInPeaceAKitchenFinksDoesntPersist()
    {
        var game = Fresh();
        Put(game, Cards.Named("Rest in Peace"), 1);
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);
        game.Destroy(finks, false);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(finks).Zone);
    }

    [Fact]
    public void KalitasAndRestInPeaceExileTheCreatureOnce()
    {
        var game = Fresh();
        Put(game, Cards.Named("Rest in Peace"), 1);
        Put(game, Cards.Named("Kalitas, Traitor of Ghet"), 0);
        var bear = Bear(game, 1);
        Settle(game);
        var before = game.State.Battlefield.Count(x => x.IsToken);
        game.Destroy(bear, false);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.InRange(game.State.Battlefield.Count(x => x.IsToken) - before, 0, 1);
    }

    [Fact]
    public void KalitasAloneMakesAZombie()
    {
        var game = Fresh();
        Put(game, Cards.Named("Kalitas, Traitor of Ghet"), 0);
        var bear = Bear(game, 1);
        Settle(game);
        game.Destroy(bear, false);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
    }

    [Fact]
    public void HardenedScalesAndDoublingSeasonInEitherOrder()
    {
        var game = Fresh();
        Put(game, Cards.Named("Hardened Scales"), 0);
        Put(game, Cards.Named("Doubling Season"), 0);
        var bear = Bear(game, 0);
        Settle(game);
        PlusOne(game, bear);
        Assert.Contains(game.State.Object(bear).CountersOf("+1/+1"), new[] { 3, 4 });
    }

    [Fact]
    public void HardenedScalesAndWindingConstrictorAddOneEach()
    {
        var game = Fresh();
        Put(game, Cards.Named("Hardened Scales"), 0);
        Put(game, Cards.Named("Winding Constrictor"), 0);
        var bear = Bear(game, 0);
        Settle(game);
        PlusOne(game, bear);
        Assert.Equal(3, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void TorbranAndFurnaceOfRathInEitherOrder()
    {
        var game = Fresh();
        Put(game, Cards.Named("Torbran, Thane of Red Fell"), 0);
        Put(game, Cards.Named("Furnace of Rath"), 0);
        Lands(game, "Mountain");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
        var lost = 20 - game.State.Player(P1).Life;
        var mine = 20 - game.State.Player(P0).Life;
        // The bolt at the opponent: 3 + 2 then doubled (10) or doubled then + 2 (8); at its own controller, doubled (6).
        Assert.True(lost is 8 or 10 || mine == 6, $"opponent lost {lost}, controller lost {mine}");
    }

    [Fact]
    public void GiselaHalvesDamageToItsController()
    {
        var game = Fresh();
        Put(game, Cards.Named("Gisela, Blade of Goldnight"), 0);
        var bear = Bear(game, 1);
        Settle(game);
        game.DealDamage(bear, TargetRef.Of(P0), 3, false);
        // Half of 3, rounded up, is prevented: 1 gets through.
        Assert.Equal(19, game.State.Player(P0).Life);
        game.DealDamage(bear, TargetRef.Of(P1), 3, false);
        Assert.Equal(14, game.State.Player(P1).Life);
    }

    [Fact]
    public void UnderSolemnityKitchenFinksKeepsComingBack()
    {
        var game = Fresh();
        Put(game, Cards.Named("Solemnity"), 0);
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);
        for (var i = 0; i < 3; i++)
        {
            game.Destroy(finks, false);
            Settle(game);
            Assert.Equal(Zone.Battlefield, game.State.Object(finks).Zone);
            Assert.Equal(0, game.State.Object(finks).CountersOf("-1/-1"));
        }
    }

    [Fact]
    public void UnderMeliraKitchenFinksKeepsComingBack()
    {
        var game = Fresh();
        Put(game, Cards.Named("Melira, Sylvok Outcast"), 0);
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);
        for (var i = 0; i < 2; i++)
        {
            game.Destroy(finks, false);
            Settle(game);
            Assert.Equal(Zone.Battlefield, game.State.Object(finks).Zone);
        }
    }

    [Fact]
    public void LaboratoryManiacWinsOnAnEmptyLibrary()
    {
        var game = Fresh();
        Put(game, Cards.Named("Laboratory Maniac"), 0);
        foreach (var card in game.State.Player(P0).Library.ToList())
            game.MoveToZone(card, Zone.Exile, P0);
        Settle(game);
        game.Draw(P0, 1);
        game.CheckStateAndTriggers();
        Assert.True(game.State.Player(P1).Lost);
        Assert.False(game.State.Player(P0).Lost);
    }
}
