using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty-one: override batch 136 — mana production and spending. Lands that make another
/// type of mana for the turn (Pale Moon, Deep Water, Harvest Mage, Hall of Gemstone) or for good (Naked Singularity,
/// Reality Twist, Quarum Trench Gnomes), with a land of two changed types making either and a pain land still hurting;
/// spells paid for only with mana from some sources (Imperiosaur, Myr Superion); and doubling the pool (Doubling Cube).
/// </summary>
public sealed class EngineRoundTwoHundredFortyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static ObjectId[] Lands(Game game, string name, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(name), player)).ToArray();

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static void Cast(Game game, ObjectId card) => game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    /// <summary>What a permanent can be tapped for now, as payment sees it.</summary>
    static ManaPayment.Source SourceOf(Game game, ObjectId id, int player = 0) => ManaPayment.Sources(game.State, new PlayerId(player)).Single(x => x.Id == id);

    static Color?[] Makes(Game game, ObjectId id, int player = 0) => SourceOf(game, id, player).Options.OrderBy(x => x).ToArray();

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static bool Tapped(Game game, ObjectId id) => game.State.Object(id).Tapped;

    static void EndTurn(Game game) => game.Emit(new TemporaryEffectsExpired(game.State.Turn));

    // --- For the turn ----------------------------------------------------------------------------------------------------

    [Fact]
    public void PaleMoonMakesEveryNonbasicLandProduceColorlessForTheTurn()
    {
        var game = Started();
        var river = Put(game, Cards.Named("Underground River"), 0);
        var swamp = Put(game, Cards.Basic("Swamp"), 0);
        var theirs = Put(game, Cards.Named("Underground River"), 1);
        var ghoul = Put(game, Cards.Vanilla("Ghoul", "{B}{B}", 2, 2), 0, Zone.Hand);
        Assert.True(CanCast(game, ghoul));

        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        CastOnly(game, Cards.Named("Pale Moon"));
        Settle(game);

        Assert.Equal([null], Makes(game, river));
        Assert.Equal([null], Makes(game, theirs, 1));
        // A basic land is left alone.
        Assert.Equal([Color.Black], Makes(game, swamp));
        Assert.False(CanCast(game, ghoul));
        // Tapped for colorless, without the pain of its colored ability.
        game.Take(new TapForMana(river, null), P0);
        Assert.Equal(1, game.State.Player(P0).Pool.Colorless);
        Assert.Equal(20, Life(game, P0));

        EndTurn(game);
        Assert.Equal([null, Color.Blue, Color.Black], Makes(game, theirs, 1));
    }

    [Fact]
    public void DeepWaterMakesYourLandsProduceBlueOnceActivated()
    {
        var game = Started();
        var deep = Put(game, Cards.Named("Deep Water"), 0);
        var forests = Lands(game, "Forest", 2);
        var theirs = Put(game, Cards.Basic("Forest"), 1);
        var drake = Put(game, Cards.Vanilla("Drake", "{U}{U}", 2, 2), 0, Zone.Hand);
        Assert.False(CanCast(game, drake));

        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        Activate(game, deep);

        Assert.Equal([Color.Blue], Makes(game, forests[0]));
        // Only lands its controller taps.
        Assert.Equal([Color.Green], Makes(game, theirs, 1));
        Cast(game, drake);
        Assert.Equal(Zone.Stack, game.State.Object(drake).Zone);
        Assert.All(forests, x => Assert.True(Tapped(game, x)));
    }

    [Fact]
    public void HarvestMageMakesALandProduceOneManaOfAChosenColorAndAPainLandStillHurts()
    {
        var game = Started();
        var mage = Put(game, Cards.Named("Harvest Mage"), 0);
        var tomb = Put(game, Cards.Named("Ancient Tomb"), 0);
        Lands(game, "Plains", 1);
        Assert.False(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{B}{R}")));
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count;

        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Activate(game, mage);

        Assert.Equal(hand - 1, game.State.Player(P0).Hand.Count);
        // "Instead of any other type and amount": one mana where it made two.
        Assert.Equal(1, SourceOf(game, tomb).Amount);
        Assert.Equal(5, SourceOf(game, tomb).Options.Length);
        var imp = Put(game, Cards.Vanilla("Imp", "{B}{R}", 2, 2), 0, Zone.Hand);
        Assert.True(CanCast(game, imp));
        Cast(game, imp);
        Assert.Equal(18, Life(game, P0));
    }

    [Fact]
    public void HallOfGemstoneTurnsColoredManaFromLandsIntoTheUpkeepPlayersColor()
    {
        var game = Started();
        var hall = Put(game, Cards.Named("Hall of Gemstone"), 1);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var river = Put(game, Cards.Named("Underground River"), 0);
        var tomb = Put(game, Cards.Named("Ancient Tomb"), 0);
        var theirs = Put(game, Cards.Basic("Forest"), 1);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        var chosen = Colors.OfName(game.State.Object(hall).Chosen("Color"));
        Assert.NotNull(chosen);
        Assert.NotEqual(Color.Green, chosen);

        Assert.Equal([chosen], Makes(game, forest));
        Assert.Equal([chosen], Makes(game, theirs, 1));
        // "Instead of any other color": colorless mana stays colorless.
        Assert.Equal([null, chosen], Makes(game, river));
        Assert.Equal([null], Makes(game, tomb));
        // The pain land's colored ability still deals its damage.
        var two = Put(game, Cards.Vanilla("Pair", "{" + "WUBRG"[(int)chosen.Value] + "}{" + "WUBRG"[(int)chosen.Value] + "}", 2, 2), 0, Zone.Hand);
        Cast(game, two);
        Assert.Equal(19, Life(game, P0));

        EndTurn(game);
        Assert.Equal([Color.Green], Makes(game, theirs, 1));
    }

    // --- For good --------------------------------------------------------------------------------------------------------

    [Fact]
    public void NakedSingularityChangesEachBasicTypeAndADualLandMakesEither()
    {
        var game = Started();
        Put(game, Cards.Named("Naked Singularity"), 1);
        var plains = Put(game, Cards.Basic("Plains"), 0);
        var tundra = Put(game, Cards.Named("Tundra"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 1);

        Assert.Equal([Color.Red], Makes(game, plains));
        Assert.Equal([Color.Black], Makes(game, forest, 1));
        // A plains island: red or green, whichever change its controller has apply last.
        Assert.Equal([Color.Red, Color.Green], Makes(game, tundra));
        var white = Put(game, Cards.Vanilla("Knight", "{W}", 2, 2), 0, Zone.Hand);
        var gruul = Put(game, Cards.Vanilla("Gruul", "{R}{G}", 2, 2), 0, Zone.Hand);
        Assert.False(CanCast(game, white));
        Assert.True(CanCast(game, gruul));

        // Tapped by hand, for the color asked.
        game.Take(new TapForMana(tundra, Color.Green), P0);
        Assert.Equal(1, game.State.Player(P0).Pool.Of(Color.Green));
    }

    [Fact]
    public void RealityTwistLeavesIslandsAlone()
    {
        var game = Started();
        Put(game, Cards.Named("Reality Twist"), 0);
        var island = Put(game, Cards.Basic("Island"), 0);
        var swamp = Put(game, Cards.Basic("Swamp"), 0);
        var tundra = Put(game, Cards.Named("Tundra"), 0);

        Assert.Equal([Color.Blue], Makes(game, island));
        Assert.Equal([Color.Green], Makes(game, swamp));
        // A plains island is a plains: all it makes is red.
        Assert.Equal([Color.Red], Makes(game, tundra));
    }

    [Fact]
    public void QuarumTrenchGnomesTurnATargetPlainssWhiteManaColorlessIndefinitely()
    {
        var game = Started();
        var gnomes = Put(game, Cards.Named("Quarum Trench Gnomes"), 0);
        var tundra = Put(game, Cards.Named("Tundra"), 0);

        Activate(game, gnomes);
        Assert.True(Tapped(game, gnomes));

        // "Instead of white mana": its blue mana is as it was.
        Assert.Equal([null, Color.Blue], Makes(game, tundra));
        var other = Put(game, Cards.Basic("Plains"), 0);
        Assert.Equal([Color.White], Makes(game, other));
        EndTurn(game);
        Assert.Equal([null, Color.Blue], Makes(game, tundra));
    }

    // --- Paid for with some mana only --------------------------------------------------------------------------------------

    [Fact]
    public void ImperiosaurIsPaidForOnlyWithManaFromBasicLands()
    {
        var game = Started();
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0);
        Put(game, Cards.Named("Savannah"), 0);
        var forests = Lands(game, "Forest", 3);
        var dino = Put(game, Cards.Named("Imperiosaur"), 0, Zone.Hand);
        Assert.False(CanCast(game, dino));

        // Mana floating from the elves doesn't count; a basic land's does.
        game.Take(new TapForMana(elves, Color.Green), P0);
        Assert.False(CanCast(game, dino));
        var fourth = Put(game, Cards.Basic("Forest"), 0);
        game.Take(new TapForMana(fourth, Color.Green), P0);
        Assert.True(CanCast(game, dino));

        Cast(game, dino);
        Assert.Equal(Zone.Stack, game.State.Object(dino).Zone);
        Assert.All(forests, x => Assert.True(Tapped(game, x)));
        // The elves' mana is what's left.
        Assert.Equal(1, game.State.Player(P0).Pool.Of(Color.Green));
    }

    [Fact]
    public void MyrSuperionIsPaidForOnlyWithManaFromCreatures()
    {
        var game = Started();
        var forests = Lands(game, "Forest", 2);
        var myr = Put(game, Cards.Named("Myr Superion"), 0, Zone.Hand);
        Assert.False(CanCast(game, myr));
        var first = Put(game, Cards.Named("Llanowar Elves"), 0);
        Assert.False(CanCast(game, myr));
        var second = Put(game, Cards.Named("Llanowar Elves"), 0);
        Assert.True(CanCast(game, myr));

        Cast(game, myr);
        Assert.True(Tapped(game, first) && Tapped(game, second));
        Assert.All(forests, x => Assert.False(Tapped(game, x)));
    }

    // --- Doubling ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void DoublingCubeDoublesEachTypeOfManaInThePool()
    {
        var game = Started();
        var cube = Put(game, Cards.Named("Doubling Cube"), 0);
        var forests = Lands(game, "Forest", 3);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Emit(new ManaAdded(P0, null, 1));

        Activate(game, cube);

        // The {3} is paid by the forests, so the pool before it is what doubles; a mana ability, it doesn't wait on the stack.
        Assert.All(forests, x => Assert.True(Tapped(game, x)));
        Assert.Empty(game.State.Stack);
        var pool = game.State.Player(P0).Pool;
        Assert.Equal(4, pool.Of(Color.Red));
        Assert.Equal(2, pool.Colorless);
        Assert.Equal(0, pool.Of(Color.Green));
    }

    [Fact]
    public void DoublingCubePaidFromThePoolDoublesWhatsLeft()
    {
        var game = Started();
        var cube = Put(game, Cards.Named("Doubling Cube"), 0);
        game.Emit(new ManaAdded(P0, Color.Red, 5));

        Activate(game, cube);

        Assert.Equal(4, game.State.Player(P0).Pool.Of(Color.Red));
    }
}
