using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and seventy-nine: layers and timestamps (613). What a power/toughness or ability static reaches is
/// judged on the types the type-changing layer left (613.6): an enchantment Opalescence makes a creature gets "creatures you control
/// get +1/+1", a Glorious Anthem made a creature pumps itself. Probes confirm the rest of the order: a set base P/T (7b) under a pump
/// (7c) whatever their timestamps, Humility over a characteristic-defining ability (7a), counters and anthems on top, switching last
/// (7d), control (layer 2) before an anthem, and Blood Moon turning Urborg off before Urborg applies (613.8).
/// </summary>
public sealed class EngineRoundSevenHundredSeventyNineTests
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

    [Fact]
    public void GiantGrowthThenTurnToFrogIsAFourFour()
    {
        var game = Fresh();
        var bear = Bear(game, 0);
        Lands(game, "Forest", "Island", "Island");
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        var frog = Put(game, Cards.Named("Turn to Frog"), 0, Zone.Hand);
        Settle(game);
        Cast(game, growth);
        Cast(game, frog);
        Assert.Equal((4, 4), Stats(game, bear));
    }

    [Fact]
    public void TurnToFrogUnderAnAnthemIsATwoTwo()
    {
        var game = Fresh();
        var bear = Bear(game, 0);
        Put(game, Cards.Named("Glorious Anthem"), 0);
        Lands(game, "Island", "Island");
        var frog = Put(game, Cards.Named("Turn to Frog"), 0, Zone.Hand);
        Settle(game);
        Cast(game, frog);
        Assert.Equal((2, 2), Stats(game, bear));
    }

    [Fact]
    public void HumilityWithAnAnthemAndACounter()
    {
        var game = Fresh();
        var bear = Bear(game, 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Put(game, Cards.Named("Humility"), 0);
        Put(game, Cards.Named("Glorious Anthem"), 0);
        Settle(game);
        Assert.Equal((3, 3), Stats(game, bear));
    }

    [Fact]
    public void MaroUnderHumilityIsAOneOne()
    {
        var game = Fresh();
        var maro = Put(game, Cards.Named("Maro"), 0);
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Put(game, Cards.Named("Humility"), 0);
        Settle(game);
        Assert.Equal((1, 1), Stats(game, maro));
    }

    [Fact]
    public void TarmogoyfTurnedIntoAFrogIsAOneOne()
    {
        var game = Fresh();
        var goyf = Put(game, Cards.Named("Tarmogoyf"), 0);
        Put(game, Cards.Basic("Forest"), 1, Zone.Graveyard);
        Put(game, Cards.Named("Giant Growth"), 1, Zone.Graveyard);
        Lands(game, "Island", "Island");
        var frog = Put(game, Cards.Named("Turn to Frog"), 0, Zone.Hand);
        Settle(game);
        Assert.Equal((2, 3), Stats(game, goyf));
        Cast(game, frog);
        Assert.Equal((1, 1), Stats(game, goyf));
    }

    [Fact]
    public void SwitchingComesAfterEveryPumpWhateverItsTimestamp()
    {
        var game = Fresh();
        var vanguard = Put(game, Cards.Named("Elite Vanguard"), 0);
        Lands(game, "Forest", "Mountain", "Mountain", "Mountain");
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        var inside = Put(game, Cards.Named("Inside Out"), 0, Zone.Hand);
        Settle(game);
        Cast(game, growth);
        Assert.Equal((5, 4), Stats(game, vanguard));
        Cast(game, inside);
        Assert.Equal((4, 5), Stats(game, vanguard));
        Put(game, Cards.Named("Glorious Anthem"), 0);
        Settle(game);
        Assert.Equal((5, 6), Stats(game, vanguard));
    }

    [Fact]
    public void AStolenCreatureGetsItsNewControllersAnthem()
    {
        var game = Fresh();
        var bear = Bear(game, 1);
        Put(game, Cards.Named("Glorious Anthem"), 0);
        Lands(game, "Island", "Island", "Island", "Island", "Island");
        var magic = Put(game, Cards.Named("Control Magic"), 0, Zone.Hand);
        Settle(game);
        Assert.Equal((2, 2), Stats(game, bear));
        Cast(game, magic);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Assert.Equal((3, 3), Stats(game, bear));
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void UrborgMakesEveryLandASwamp()
    {
        var game = Fresh();
        Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 1);
        Settle(game);
        Assert.Contains("Swamp", Traits(game, forest).Subtypes);
        Assert.Contains("Forest", Traits(game, forest).Subtypes);
    }

    [Fact]
    public void BloodMoonTurnsUrborgOffFirst()
    {
        var game = Fresh();
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 1);
        Put(game, Cards.Named("Blood Moon"), 1);
        Settle(game);
        Assert.Equal(["Mountain"], Traits(game, urborg).Subtypes.ToArray());
        Assert.DoesNotContain("Swamp", Traits(game, forest).Subtypes);
    }

    [Fact]
    public void BloodMoonFirstStillTurnsUrborgOff()
    {
        var game = Fresh();
        Put(game, Cards.Named("Blood Moon"), 1);
        var forest = Put(game, Cards.Basic("Forest"), 1);
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        Settle(game);
        Assert.Equal(["Mountain"], Traits(game, urborg).Subtypes.ToArray());
        Assert.DoesNotContain("Swamp", Traits(game, forest).Subtypes);
    }

    [Fact]
    public void AnOpalescentAnthemPumpsItself()
    {
        var game = Fresh();
        Put(game, Cards.Named("Opalescence"), 0);
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 0);
        Settle(game);
        var moon = Put(game, Cards.Named("Blood Moon"), 0);
        var bear = Bear(game, 0);
        Settle(game);
        Assert.True(Traits(game, anthem).IsCreature);
        Assert.Equal(((4, 4), (4, 4), (3, 3)), (Stats(game, anthem), Stats(game, moon), Stats(game, bear)));
    }

    [Fact]
    public void MarchOfTheMachinesMakesTheLatticeASixSix()
    {
        var game = Fresh();
        Put(game, Cards.Named("March of the Machines"), 0);
        var lattice = Put(game, Cards.Named("Mycosynth Lattice"), 0);
        Settle(game);
        Assert.Equal((6, 6), Stats(game, lattice));
    }
}
