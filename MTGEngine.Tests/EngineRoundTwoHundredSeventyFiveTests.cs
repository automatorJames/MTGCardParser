using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy-five: override batch 170 — lands: their types, their mana abilities, and what
/// happens when they're tapped for mana. "Each land of the first chosen type becomes the second chosen type until end of
/// turn"; "whenever a land's ability causes you to add one or more mana of the chosen color"; "each land with an activated
/// ability that isn't a mana ability doesn't untap"; "tap all lands with mana abilities"; "tap all lands that player
/// controls that could produce any type of mana that land could produce"; "each player who tapped a land for mana this
/// turn"; snow landwalk of the chosen type; landwalk of each land type of the sacrificed land; "that player chooses
/// artifact, creature, land, or non-aura enchantment". And, found on the way: a land given a land type by another effect
/// loses what its rules text says (Blood Moon and Urborg), and "choose a color and a creature type" chooses both.
/// </summary>
public sealed class EngineRoundTwoHundredSeventyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// Takes every target offered, the other player's first; answers yes, the largest number, the options it's told by name
    /// ("#n" for the nth, counting from 0) or the first; passes priority.
    /// </summary>
    sealed class EagerAgent(bool yes = true, params string[] picks) : IDecisionMaker
    {
        readonly Queue<string> _picks = new(picks);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(Pick(one)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };

        int Pick(ChooseOne one)
        {
            if (_picks.Count == 0)
                return 0;
            var pick = _picks.Dequeue();
            return pick.StartsWith('#') ? int.Parse(pick[1..]) : Math.Max(0, one.Options.IndexOf(pick));
        }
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

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    /// <summary>The kinds of mana a permanent can be tapped for now (null for colorless), or null when it can't be tapped for mana.</summary>
    static ImmutableHashSet<Color?> TapsFor(Game game, ObjectId id) =>
        ManaPayment.Sources(game.State, game.State.Object(id).Controller).FirstOrDefault(x => x.Id == id) is { } source ? source.Options.ToImmutableHashSet() : null;

    static int Pool(Game game, PlayerId player, Color color) => game.State.Player(player).Pool.Of(color);

    static void EndTurn(Game game) => game.Emit(new TemporaryEffectsExpired(game.State.Turn));

    static void Activate(Game game, ObjectId source, int index = 0) =>
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).OrderBy(x => x.Index).ElementAt(index), P0);

    // --- Vision Charm: each land of the first chosen type becomes the second until end of turn -------------------------

    [Fact]
    public void VisionCharmMakesEachLandOfTheFirstTypeTheSecondUntilEndOfTurn()
    {
        // "Choose a land type and a basic land type. Each land of the first chosen type becomes the second chosen type
        // until end of turn": every forest, anyone's, is an island (and taps for {u}); other lands aren't touched.
        var game = Started(new EagerAgent(true, "#1", "Forest", "Island"));
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var theirs = Put(game, Cards.Basic("Forest"), 1);
        var volcanic = Put(game, Cards.Named("Volcanic Island"), 0);
        Flush(game);

        CastOnly(game, Cards.Named("Vision Charm"));
        Settle(game);

        Assert.Equal(["Island"], Traits(game, forest).Subtypes);
        Assert.Equal([Color.Blue], TapsFor(game, forest));
        Assert.Equal(["Island"], Traits(game, theirs).Subtypes);
        Assert.Equal(["Island", "Mountain"], Traits(game, volcanic).Subtypes.Order());
        Assert.Contains("Basic", Traits(game, forest).Supertypes);

        EndTurn(game);
        Assert.Equal(["Forest"], Traits(game, forest).Subtypes);
        Assert.Equal([Color.Green], TapsFor(game, forest));
    }

    [Fact]
    public void VisionCharmReplacesBothTypesOfADualLand()
    {
        // A volcanic island is a mountain: made a swamp, it is a swamp alone (305.7), tapped for {b} only.
        var game = Started(new EagerAgent(true, "#1", "Mountain", "Swamp"));
        var volcanic = Put(game, Cards.Named("Volcanic Island"), 0);
        var island = Put(game, Cards.Basic("Island"), 0);
        Flush(game);

        CastOnly(game, Cards.Named("Vision Charm"));
        Settle(game);

        Assert.Equal(["Swamp"], Traits(game, volcanic).Subtypes);
        Assert.Equal([Color.Black], TapsFor(game, volcanic));
        Assert.Equal(["Island"], Traits(game, island).Subtypes);
    }

    [Fact]
    public void VisionCharmAndBloodMoonApplyInTimestampOrder()
    {
        // Under Blood Moon a volcanic island is a mountain; a later "mountains become islands" makes it an island, and
        // the basic mountain too.
        var game = Started(new EagerAgent(true, "#1", "Mountain", "Island", "#1", "Island", "Plains"));
        Put(game, Cards.Named("Blood Moon"), 0);
        var volcanic = Put(game, Cards.Named("Volcanic Island"), 0);
        var mountain = Put(game, Cards.Basic("Mountain"), 0);
        Assert.Equal(["Mountain"], Traits(game, volcanic).Subtypes);
        Flush(game);

        CastOnly(game, Cards.Named("Vision Charm"));
        Settle(game);

        Assert.Equal(["Island"], Traits(game, volcanic).Subtypes);
        Assert.Equal(["Island"], Traits(game, mountain).Subtypes);

        // The other way about: the charm first, then a Blood Moon that comes later makes the nonbasic land a mountain.
        EndTurn(game);
        foreach (var moon in game.State.Battlefield.Where(x => x.Card.Name == "Blood Moon").ToList())
            game.MoveToZone(moon.Id, Zone.Graveyard);
        Assert.Equal(["Island", "Mountain"], Traits(game, volcanic).Subtypes.Order());
        CastOnly(game, Cards.Named("Vision Charm"));
        Settle(game);
        Assert.Equal(["Plains"], Traits(game, volcanic).Subtypes);

        Put(game, Cards.Named("Blood Moon"), 0);

        Assert.Equal(["Mountain"], Traits(game, volcanic).Subtypes);
        Assert.Equal([Color.Red], TapsFor(game, volcanic));
    }

    // --- Blood Moon takes what a land's rules text says ---------------------------------------------------------------

    [Fact]
    public void UnderBloodMoonUrborgMakesNoLandASwamp()
    {
        // Urborg, a nonbasic land, is a mountain under Blood Moon and has lost "each land is a swamp in addition to its
        // other land types" (305.7); its effect depends on Blood Moon's, which applies first whatever the timestamps
        // (613.8).
        var game = Started();
        Put(game, Cards.Named("Blood Moon"), 0);
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);

        Assert.Equal(["Mountain"], Traits(game, urborg).Subtypes);
        Assert.Equal([Color.Red], TapsFor(game, urborg));
        Assert.Equal(["Forest"], Traits(game, forest).Subtypes);
        Assert.Equal([Color.Green], TapsFor(game, forest));
    }

    [Fact]
    public void UnderBloodMoonReliquaryTowerLeavesTheMaximumHandSize()
    {
        var game = Started();
        Put(game, Cards.Named("Reliquary Tower"), 0);
        Assert.Contains(Characteristics.ActiveStatics(game.State), x => x.Effect is NoMaximumHandSize);

        Put(game, Cards.Named("Blood Moon"), 0);

        Assert.DoesNotContain(Characteristics.ActiveStatics(game.State), x => x.Effect is NoMaximumHandSize);
    }

    [Fact]
    public void WithoutBloodMoonUrborgMakesEachLandASwamp()
    {
        var game = Started();
        Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);

        Assert.Equal(["Forest", "Swamp"], Traits(game, forest).Subtypes.Order());
        Assert.Equal([Color.Green, Color.Black], TapsFor(game, forest));
    }

    // --- Caged Sun ----------------------------------------------------------------------------------------------------

    [Fact]
    public void CagedSunAddsOneMoreWhenALandAddsTheChosenColor()
    {
        // "Whenever a land's ability causes you to add one or more mana of the chosen color, add an additional one mana
        // of that color."
        var game = Started(new EagerAgent(true, "Red"));
        Put(game, Cards.Named("Caged Sun"), 0);
        Settle(game);
        var mountain = Put(game, Cards.Basic("Mountain"), 0);
        var volcanic = Put(game, Cards.Named("Volcanic Island"), 0);

        game.Take(new TapForMana(mountain, Color.Red), P0);
        Settle(game);
        Assert.Equal(2, Pool(game, P0, Color.Red));

        // Tapped for blue, a red-or-blue land adds nothing of the chosen color.
        game.Take(new TapForMana(volcanic, Color.Blue), P0);
        Settle(game);
        Assert.Equal(1, Pool(game, P0, Color.Blue));
        Assert.Equal(2, Pool(game, P0, Color.Red));
    }

    [Fact]
    public void CagedSunTriggersOnceForAllTheManaOneAbilityMakes()
    {
        // "{t}, sacrifice this land: add {r}{r}": one more, not two.
        var game = Started(new EagerAgent(true, "Red"));
        Put(game, Cards.Named("Caged Sun"), 0);
        Settle(game);
        var ruins = Put(game, Cards.Named("Dwarven Ruins"), 0);
        game.Emit(new Untapped(ruins));

        Activate(game, ruins, game.LegalActions(P0).OfType<ActivateAbility>().Count(x => x.Source == ruins) - 1);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, ruins));
        Assert.Equal(3, Pool(game, P0, Color.Red));
    }

    [Fact]
    public void CagedSunTriggersForALandThatAddsTwoColors()
    {
        // "{t}: add {r}{w}" adds one or more red: one more red, and no more white. (Under Blood Sun the karoo has its
        // mana ability and no "return a land you control".)
        var game = Started(new EagerAgent(true, "Red"));
        Put(game, Cards.Named("Caged Sun"), 0);
        Put(game, Cards.Named("Blood Sun"), 0);
        Settle(game);
        var garrison = Put(game, Cards.Named("Boros Garrison"), 0);
        Settle(game);
        game.Emit(new Untapped(garrison));

        Assert.NotNull(TapsFor(game, garrison));
        game.Take(new TapForMana(garrison, Color.Red), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, garrison));
        Assert.Equal(2, Pool(game, P0, Color.Red));
        Assert.Equal(1, Pool(game, P0, Color.White));
    }

    [Fact]
    public void CagedSunIgnoresAnOpponentsLandsAndCreatures()
    {
        // "Causes you to add": the opponent's mountain doesn't; nor does a creature that adds the chosen color.
        var game = Started(new EagerAgent(true, "Green"));
        Put(game, Cards.Named("Caged Sun"), 0);
        Settle(game);
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0);
        var theirs = Put(game, Cards.Basic("Forest"), 1);

        game.Take(new TapForMana(elves, Color.Green), P0);
        game.Take(new TapForMana(theirs, Color.Green), P1);
        Settle(game);

        Assert.Equal(1, Pool(game, P0, Color.Green));
        Assert.Equal(1, Pool(game, P1, Color.Green));
    }

    // --- Tsabo's Web ---------------------------------------------------------------------------------------------------

    [Fact]
    public void TsabosWebHoldsLandsWithNonManaActivatedAbilities()
    {
        // "Each land with an activated ability that isn't a mana ability doesn't untap during its controller's untap
        // step": Mishra's Factory stays tapped; a forest, and a gemstone mine (mana abilities only), untap.
        var game = Started();
        var factory = Put(game, Cards.Named("Mishra's Factory"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var mine = Put(game, Cards.Named("Gemstone Mine"), 0);
        Put(game, Cards.Named("Tsabo's Web"), 0);
        Settle(game);
        game.Tap(factory);
        game.Tap(forest);
        game.Tap(mine);

        game.PlayTurn(P0);

        Assert.True(game.State.Object(factory).Tapped);
        Assert.False(game.State.Object(forest).Tapped);
        Assert.False(game.State.Object(mine).Tapped);
    }

    [Fact]
    public void TsabosWebLetsALandThatLostItsAbilityUntap()
    {
        // Under Blood Sun the factory has only its mana ability: it untaps.
        var game = Started();
        var factory = Put(game, Cards.Named("Mishra's Factory"), 0);
        Put(game, Cards.Named("Tsabo's Web"), 0);
        Put(game, Cards.Named("Blood Sun"), 0);
        Settle(game);
        game.Tap(factory);

        game.PlayTurn(P0);

        Assert.False(game.State.Object(factory).Tapped);
    }

    // --- Power Sink ----------------------------------------------------------------------------------------------------

    [Fact]
    public void PowerSinkTapsOnlyTheLandsWithManaAbilities()
    {
        // "If that player doesn't, they tap all lands with mana abilities they control and lose all unspent mana": a
        // forest and a dual land are tapped, a Maze of Ith (no mana ability) isn't.
        var game = Started();
        var forest = Put(game, Cards.Basic("Forest"), 1);
        var tropical = Put(game, Cards.Named("Tropical Island"), 1);
        var maze = Put(game, Cards.Named("Maze of Ith"), 1);
        var bears = Put(game, Bear(), 1, Zone.Hand);
        Flush(game, 1);
        game.Take(new CastSpell(bears), P1);
        Flush(game, 1);
        Flush(game);

        CastOnly(game, Cards.Named("Power Sink"));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bears));
        Assert.True(game.State.Object(forest).Tapped);
        Assert.True(game.State.Object(tropical).Tapped);
        Assert.False(game.State.Object(maze).Tapped);
        Assert.Equal(0, Pool(game, P1, Color.Green));
    }

    // --- Mana Web ------------------------------------------------------------------------------------------------------

    [Fact]
    public void ManaWebTapsTheLandsThatCouldMakeWhatTheTappedLandCould()
    {
        // "Whenever a land an opponent controls is tapped for mana, tap all lands that player controls that could produce
        // any type of mana that land could produce": a forest tapped taps the other forest and the tropical island (green
        // or blue), not the island or the volcanic island.
        var game = Started();
        Put(game, Cards.Named("Mana Web"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 1);
        var otherForest = Put(game, Cards.Basic("Forest"), 1);
        var tropical = Put(game, Cards.Named("Tropical Island"), 1);
        var island = Put(game, Cards.Basic("Island"), 1);
        var volcanic = Put(game, Cards.Named("Volcanic Island"), 1);
        var mine = Put(game, Cards.Basic("Forest"), 0);

        game.Take(new TapForMana(forest, Color.Green), P1);
        Settle(game);

        Assert.True(game.State.Object(otherForest).Tapped);
        Assert.True(game.State.Object(tropical).Tapped);
        Assert.False(game.State.Object(island).Tapped);
        Assert.False(game.State.Object(volcanic).Tapped);

        // Its controller's own lands don't trigger it.
        var myOther = Put(game, Cards.Basic("Forest"), 0);
        game.Take(new TapForMana(mine, Color.Green), P0);
        Settle(game);
        Assert.False(game.State.Object(myOther).Tapped);
    }

    // --- Desolation ----------------------------------------------------------------------------------------------------

    [Fact]
    public void DesolationMakesThePlayersWhoTappedLandsForManaSacrificeOne()
    {
        // "At the beginning of each end step, each player who tapped a land for mana this turn sacrifices a land of their
        // choice. This enchantment deals 2 damage to each player who sacrificed a plains this way."
        var game = Started();
        Put(game, Cards.Named("Desolation"), 0);
        var plains = Put(game, Cards.Basic("Plains"), 0);
        var theirs = Put(game, Cards.Basic("Forest"), 1);
        game.Take(new TapForMana(plains, Color.White), P0);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, plains));
        Assert.Equal(18, game.State.Player(P0).Life);
        // The player who tapped nothing for mana keeps their land and their life.
        Assert.Equal(Zone.Battlefield, Where(game, theirs));
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void DesolationDealsNoDamageForALandThatIsntAPlains()
    {
        var game = Started();
        Put(game, Cards.Named("Desolation"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 1);
        game.Take(new TapForMana(forest, Color.Green), P1);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, forest));
        Assert.Equal(20, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    // --- Landwalk of a land type read now ------------------------------------------------------------------------------

    [Fact]
    public void BarbarianGuidesGivesSnowLandwalkOfTheChosenType()
    {
        // "Choose a land type. Target creature you control gains snow landwalk of the chosen type until end of turn.
        // Return that creature to its owner's hand at the beginning of the next end step."
        var game = Started(new EagerAgent(true, "Swamp"));
        var guides = Put(game, Cards.Named("Barbarian Guides"), 0);
        Flush(game);

        Activate(game, guides);
        Settle(game);

        Assert.True(Traits(game, guides).HasKeyword("SnowSwampwalk"));
        Assert.False(Traits(game, guides).HasKeyword("Swampwalk"));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Hand, Where(game, guides));
    }

    [Fact]
    public void ExcavatorGivesLandwalkOfEachTypeTheSacrificedLandHad()
    {
        // "{t}, sacrifice a basic land: target creature gains landwalk of each of the land types of the sacrificed land
        // until end of turn": a forest that Urborg makes a swamp too gives forestwalk and swampwalk.
        var game = Started();
        Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var excavator = Put(game, Cards.Named("Excavator"), 0);
        var bear = Put(game, Bear(), 0);

        Activate(game, excavator);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, forest));
        Assert.True(Traits(game, bear).HasKeyword("Forestwalk"));
        Assert.True(Traits(game, bear).HasKeyword("Swampwalk"));
        Assert.False(Traits(game, bear).HasKeyword("Islandwalk"));
    }

    // --- Teferi's Realm ------------------------------------------------------------------------------------------------

    [Fact]
    public void TeferisRealmPhasesOutThePermanentsOfTheChosenType()
    {
        // "At the beginning of each player's upkeep, that player chooses artifact, creature, land, or non-aura
        // enchantment. All nontoken permanents of that type phase out."
        var game = Started(new EagerAgent(true, "Creature"), new EagerAgent(false, "NonAuraEnchantment"));
        var realm = Put(game, Cards.Named("Teferi's Realm"), 0);
        var bear = Put(game, Bear(), 1);
        var forest = Put(game, Cards.Basic("Forest"), 0);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.True(game.State.Object(bear).PhasedOut);
        Assert.False(game.State.Object(forest).PhasedOut);
        Assert.False(game.State.Object(realm).PhasedOut);
    }

    [Fact]
    public void TeferisRealmsNonAuraEnchantmentLeavesAuras()
    {
        var game = Started(new EagerAgent(true), new EagerAgent(false, "NonAuraEnchantment"));
        var realm = Put(game, Cards.Named("Teferi's Realm"), 0);
        var bear = Put(game, Bear(), 1);
        var pacifism = Put(game, Cards.Named("Pacifism"), 0);
        game.Emit(new Attached(pacifism, bear));

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.True(game.State.Object(realm).PhasedOut);
        Assert.False(game.State.Object(pacifism).PhasedOut);
        Assert.False(game.State.Object(bear).PhasedOut);
    }

    // --- Choosing a color and a creature type --------------------------------------------------------------------------

    [Fact]
    public void VolrathsLaboratoryMakesATokenOfTheChosenColorAndType()
    {
        // "As this artifact enters, choose a color and a creature type. {5}, {t}: create a 2/2 creature token of the
        // chosen color and type": both chosen, each recorded.
        var game = Started(new EagerAgent(true, "Blue", "Elf"));
        var laboratory = Put(game, Cards.Named("Volrath's Laboratory"), 0);
        Settle(game);
        Assert.Equal("Blue", game.State.Object(laboratory).Chosen("Color"));
        Assert.Equal("Elf", game.State.Object(laboratory).Chosen("CreatureType"));
        Flush(game);

        Activate(game, laboratory);
        Settle(game);

        var token = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Contains("Elf", Traits(game, token.Id).Subtypes);
        Assert.Contains(Color.Blue, Traits(game, token.Id).Colors);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Vision Charm", "Caged Sun", "Tsabo's Web", "Power Sink", "Mana Web", "Desolation", "Barbarian Guides", "Excavator", "Teferi's Realm", "Volrath's Laboratory", "Riptide Replicator", "Jihad" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
