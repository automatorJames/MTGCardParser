using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty-nine: override batch 144 — cumulative upkeep and upkeep payments. Paying or not
/// paying a cumulative upkeep is an event triggers see (Hibernation's End, Balduvian Fallen with the {b} and {r} the
/// payment took, Heart of Bogardan as it goes), and Cyclone's "if you pay" reads its own upkeep payment. Found on the way:
/// a cumulative upkeep that isn't mana was paid once, not once per age counter (Glacial Chasm, Polar Kraken, Arctic
/// Nishoba, Infernal Darkness, Thought Lash), and "an opponent gains 1 life" asked the opponent whether to pay it (Wall of Shards).
/// </summary>
public sealed class EngineRoundTwoHundredFortyNineTests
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

    static void Upkeep(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Upkeep, player));
        Settle(game);
    }

    static List<ObjectId> Lands(Game game, string basic, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(basic), player)).ToList();

    /// <summary>A permanent that has been around for <paramref name="upkeeps"/> upkeeps already.</summary>
    static ObjectId Aged(Game game, string name, int upkeeps, string kind = "age", int player = 0)
    {
        var id = Put(game, Cards.Named(name), player);
        if (upkeeps > 0)
            game.Emit(new CountersChanged(id, kind, upkeeps));
        return id;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    static int Tapped(Game game, IEnumerable<ObjectId> ids) => ids.Count(x => game.State.Object(x) is { Tapped: true });

    [Fact]
    public void HibernationsEndFindsACreatureWithManaValueEqualToItsAgeCounters()
    {
        // "Whenever you pay this enchantment's cumulative upkeep, you may search your library for a creature card with mana
        // value equal to the number of age counters on this enchantment, put it onto the battlefield, then shuffle."
        var game = Started();
        var forests = Lands(game, "Forest", 2);
        var end = Aged(game, "Hibernation's End", 1);
        var three = Put(game, Cards.Vanilla("Ox", "{2}{G}", 3, 3), 0, Zone.Library);
        var two = Put(game, Bear(), 0, Zone.Library);
        var one = Put(game, Cards.Vanilla("Elf", "{G}", 1, 1), 0, Zone.Library);

        Upkeep(game, P0);

        Assert.Equal(2, game.State.Object(end).CountersOf("age"));
        Assert.Equal(2, Tapped(game, forests));
        Assert.Equal(Zone.Battlefield, Where(game, end));
        Assert.Equal(Zone.Battlefield, Where(game, two));
        Assert.Equal(Zone.Library, Where(game, three));
        Assert.Equal(Zone.Library, Where(game, one));
    }

    [Fact]
    public void HibernationsEndSearchesNothingWhenItsUpkeepGoesUnpaid()
    {
        var game = Started(new EagerAgent(false));
        Lands(game, "Forest", 2);
        var end = Aged(game, "Hibernation's End", 1);
        var two = Put(game, Bear(), 0, Zone.Library);

        Upkeep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, end));
        Assert.Equal(Zone.Library, Where(game, two));
    }

    [Fact]
    public void BalduvianFallenGrowsForEachBlackOrRedManaItsUpkeepTook()
    {
        // "Whenever this creature's cumulative upkeep is paid, it gets +1/+0 until end of turn for each {b} or {r} spent this way."
        var game = Started();
        var lands = Lands(game, "Swamp", 1).Concat(Lands(game, "Mountain", 1)).Concat(Lands(game, "Forest", 1)).ToList();
        var fallen = Aged(game, "Balduvian Fallen", 2);
        Assert.Equal(3, Power(game, fallen));

        Upkeep(game, P0);

        Assert.Equal(3, game.State.Object(fallen).CountersOf("age"));
        Assert.Equal(3, Tapped(game, lands));
        Assert.Equal(5, Power(game, fallen));
    }

    [Fact]
    public void BalduvianFallenPaidWithGreenManaStaysTheSame()
    {
        var game = Started();
        Lands(game, "Forest", 1);
        var fallen = Aged(game, "Balduvian Fallen", 0);

        Upkeep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, fallen));
        Assert.Equal(3, Power(game, fallen));
    }

    [Fact]
    public void BalduvianFallenUnpaidIsSacrificed()
    {
        var game = Started(new EagerAgent(false));
        Lands(game, "Swamp", 2);
        var fallen = Aged(game, "Balduvian Fallen", 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, fallen));
    }

    [Fact]
    public void HeartOfBogardanUnpaidBurnsTheTargetPlayerAndTheirCreatures()
    {
        // "When a player doesn't pay this enchantment's cumulative upkeep, this enchantment deals X damage to target player or
        // planeswalker and each creature that player or that planeswalker's controller controls, where X is twice the number
        // of age counters on this enchantment minus 2."
        var game = Started();
        var heart = Aged(game, "Heart of Bogardan", 2);
        var theirs = Put(game, Cards.Vanilla("Giant", "{3}{R}", 4, 4), 1);
        var small = Put(game, Bear(), 1);
        var mine = Put(game, Bear("Cub"), 0);

        Upkeep(game, P0);

        // Three age counters as it went: 3 × 2 − 2 = 4.
        Assert.Equal(Zone.Graveyard, Where(game, heart));
        Assert.Equal(16, Life(game, P1));
        Assert.Equal(20, Life(game, P0));
        Assert.Equal(Zone.Graveyard, Where(game, theirs));
        Assert.Equal(Zone.Graveyard, Where(game, small));
        Assert.Equal(Zone.Battlefield, Where(game, mine));
        Assert.Equal(0, game.State.Object(mine).Damage);
    }

    [Fact]
    public void HeartOfBogardanPaidDealsNoDamage()
    {
        var game = Started();
        Lands(game, "Mountain", 4);
        var heart = Aged(game, "Heart of Bogardan", 1);
        var theirs = Put(game, Bear(), 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, heart));
        Assert.Equal(2, game.State.Object(heart).CountersOf("age"));
        Assert.Equal(20, Life(game, P1));
        Assert.Equal(Zone.Battlefield, Where(game, theirs));
    }

    [Fact]
    public void HeartOfBogardanUnpaidAtItsFirstAgeCounterDealsNothing()
    {
        var game = Started();
        var heart = Aged(game, "Heart of Bogardan", 0);
        var theirs = Put(game, Bear(), 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, heart));
        Assert.Equal(20, Life(game, P1));
        Assert.Equal(0, game.State.Object(theirs).Damage);
    }

    [Fact]
    public void CyclonePaidDealsItsWindCountersToEachCreatureAndEachPlayer()
    {
        // "At the beginning of your upkeep, put a wind counter on this enchantment, then sacrifice this enchantment unless you
        // pay {g} for each wind counter on it. If you pay, this enchantment deals damage equal to the number of wind counters
        // on it to each creature and each player."
        var game = Started();
        var forests = Lands(game, "Forest", 2);
        var cyclone = Aged(game, "Cyclone", 1, "wind");
        var bear = Put(game, Bear(), 1);
        var giant = Put(game, Cards.Vanilla("Giant", "{3}{R}", 4, 4), 0);

        Upkeep(game, P0);

        Assert.Equal(2, Tapped(game, forests));
        Assert.Equal(Zone.Battlefield, Where(game, cyclone));
        Assert.Equal(18, Life(game, P0));
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(2, game.State.Object(giant).Damage);
    }

    [Fact]
    public void CycloneUnpaidIsSacrificedWithoutDamage()
    {
        var game = Started();
        Lands(game, "Forest", 1);
        var cyclone = Aged(game, "Cyclone", 1, "wind");
        var bear = Put(game, Bear(), 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, cyclone));
        Assert.Equal(20, Life(game, P0));
        Assert.Equal(20, Life(game, P1));
        Assert.Equal(0, game.State.Object(bear).Damage);
    }

    [Fact]
    public void GlacialChasmPaysTwoLifeForEachAgeCounter()
    {
        // "Cumulative upkeep—pay 2 life."
        var game = Started();
        Lands(game, "Forest", 1);
        var chasm = Aged(game, "Glacial Chasm", 2);
        // Its "when this land enters, sacrifice a land" takes the forest.
        Settle(game);

        Upkeep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, chasm));
        Assert.Equal(14, Life(game, P0));
    }

    [Fact]
    public void GlacialChasmIsSacrificedWithTooLittleLife()
    {
        var game = Started();
        Lands(game, "Forest", 1);
        var chasm = Aged(game, "Glacial Chasm", 2);
        // Its "when this land enters, sacrifice a land" takes the forest.
        Settle(game);
        game.Emit(new LifeChanged(P0, -15, "test"));

        Upkeep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, chasm));
        Assert.Equal(5, Life(game, P0));
    }

    [Fact]
    public void PolarKrakenSacrificesALandForEachAgeCounter()
    {
        // "Cumulative upkeep—sacrifice a land."
        var game = Started();
        var islands = Lands(game, "Island", 3);
        var kraken = Aged(game, "Polar Kraken", 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, kraken));
        Assert.Equal(2, islands.Count(x => Where(game, x) == Zone.Graveyard));
    }

    [Fact]
    public void PolarKrakenWithTooFewLandsIsSacrificedAndKeepsTheLand()
    {
        var game = Started();
        var islands = Lands(game, "Island", 1);
        var kraken = Aged(game, "Polar Kraken", 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, kraken));
        Assert.Equal(Zone.Battlefield, Where(game, islands[0]));
    }

    [Fact]
    public void ArcticNishobaPaysGreenOrWhiteForEachAgeCounter()
    {
        // "Cumulative upkeep {g} or {w}": a forest and a plains pay two age counters' worth.
        var game = Started();
        var lands = Lands(game, "Forest", 1).Concat(Lands(game, "Plains", 1)).ToList();
        var nishoba = Aged(game, "Arctic Nishoba", 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, nishoba));
        Assert.Equal(2, Tapped(game, lands));
    }

    [Fact]
    public void ArcticNishobaWithOneLandForTwoAgeCountersIsSacrificed()
    {
        var game = Started();
        var forest = Lands(game, "Forest", 1);
        var nishoba = Aged(game, "Arctic Nishoba", 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, nishoba));
        Assert.Equal(0, Tapped(game, forest));
    }

    [Fact]
    public void InfernalDarknessPaysBlackAndLifeForEachAgeCounter()
    {
        // "Cumulative upkeep—pay {b} and 1 life."
        var game = Started();
        var swamps = Lands(game, "Swamp", 3);
        var darkness = Aged(game, "Infernal Darkness", 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, darkness));
        Assert.Equal(2, Tapped(game, swamps));
        Assert.Equal(18, Life(game, P0));
    }

    [Fact]
    public void WallOfShardsIsPaidByItsControllerWithTheOpponentGainingLife()
    {
        // "Cumulative upkeep—an opponent gains 1 life": the wall's controller chooses to pay; the opponent (who'd say no) gains.
        var game = Started(new EagerAgent(), new EagerAgent(false));
        var wall = Aged(game, "Wall of Shards", 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, wall));
        Assert.Equal(22, Life(game, P1));
    }

    [Fact]
    public void ThoughtLashExilesATopCardForEachAgeCounter()
    {
        // "Cumulative upkeep—exile the top card of your library."
        var game = Started();
        var lash = Aged(game, "Thought Lash", 2);
        var library = game.State.Player(P0).Library.Count;

        Upkeep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, lash));
        Assert.Equal(library - 3, game.State.Player(P0).Library.Count);
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    [Fact]
    public void MusiciansGiveTheUpkeepAbilityOnceHoweverManyMusicCounters()
    {
        // "{T}: Put a music counter on target creature. If it doesn't have 'At the beginning of your upkeep, destroy this creature
        // unless you pay {1} for each music counter on it,' it gains that ability."
        var game = Started(new EagerAgent(), new EagerAgent());
        var first = Put(game, Cards.Named("Musician"), 0);
        var second = Put(game, Cards.Named("Musician"), 0);
        var bear = Put(game, Bear(), 1);
        var plains = Lands(game, "Plains", 4, 1);

        Activate(game, first);
        Activate(game, second);
        Assert.Equal(2, game.State.Object(bear).CountersOf("music"));

        Upkeep(game, P1);

        // One ability, {1} for each of two music counters: two plains, not four.
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(2, Tapped(game, plains));
    }

    [Fact]
    public void MusiciansCreatureIsDestroyedAtItsControllersUpkeepUnlessPaid()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var musician = Put(game, Cards.Named("Musician"), 0);
        var bear = Put(game, Bear(), 1);

        Activate(game, musician);
        // Not at the Musician's controller's upkeep (its own cumulative upkeep is paid there, from no lands: it goes).
        Upkeep(game, P0);
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, musician));

        // The ability stays after the Musician is gone.
        Upkeep(game, P1);
        Assert.Equal(Zone.Graveyard, Where(game, bear));
    }
}
