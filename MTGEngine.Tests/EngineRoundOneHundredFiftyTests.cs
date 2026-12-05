using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty: the costs a keyword names made dearer or cheaper, loyalty abilities activated
/// twice a turn, what a permanent tapped for mana produces instead, "the chosen cards" against "the rest", and energy
/// paid in an amount chosen or counted.
/// </summary>
public sealed class EngineRoundOneHundredFiftyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no, a number and a choice as told; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0, int? number = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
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

    /// <summary>Four mana of every color.</summary>
    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    /// <summary>Exactly this mana: the colored symbols as written, the generic part colorless.</summary>
    static void Mana(Game game, string symbols, int player = 0)
    {
        var cost = ManaCost.Parse(symbols);
        foreach (var (color, amount) in cost.Colored)
            game.Emit(new ManaAdded(new PlayerId(player), color, amount));
        if (cost.Generic + cost.Colorless > 0)
            game.Emit(new ManaAdded(new PlayerId(player), null, cost.Generic + cost.Colorless));
    }

    static ObjectId[] Lands(Game game, string name, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(name), player)).ToArray();

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = CastOnly(game, card);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static bool CanCast(Game game, ObjectId card, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<CastSpell>().Any(x => x.Card == card);

    static bool CanActivate(Game game, ObjectId source, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{3}{W}", 4, 4);

    static CardDefinition Bear(string name = "Bear", params string[] subtypes) => Cards.Vanilla(name, "{1}{G}", 2, 2, subtypes);

    static CardDefinition Courser => Cards.Vanilla("Courser", "{2}{G}", 3, 3);

    static int Pool(Game game) => game.State.Player(P0).Pool.Total;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static void NextTurn(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>How often the first loyalty ability of <paramref name="walker"/> can be activated before it's no longer offered.</summary>
    static int Activations(Game game, ObjectId walker)
    {
        var done = 0;
        while (done < 5 && CanActivate(game, walker))
        {
            Activate(game, walker);
            done++;
        }
        return done;
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void AuriokSteelshaperMakesTheEquipCostsYouPayCheaper(int steelshaper, bool free)
    {
        // Bonesplitter's equip {1}, with no mana at all.
        var game = Started();
        Put(game, Bear(), 0);
        var splitter = Put(game, Cards.Named("Bonesplitter"), 0);
        if (steelshaper >= 0)
            Put(game, Cards.Named("Auriok Steelshaper"), steelshaper);

        Assert.Equal(free, CanActivate(game, splitter));
    }

    [Theory]
    [InlineData(-1, "{2}{U}", true)]
    [InlineData(-1, "{U}", false)]
    [InlineData(0, "{U}", true)]
    [InlineData(1, "{2}{U}", false)]
    [InlineData(1, "{4}{U}", true)]
    public void CatalystStoneChangesFlashbackCosts(int stone, string mana, bool castable)
    {
        // Think Twice's flashback {2}{U}: {2} less for the Stone's controller, {2} more for their opponents.
        var game = Started();
        if (stone >= 0)
            Put(game, Cards.Named("Catalyst Stone"), stone);
        var twice = Put(game, Cards.Named("Think Twice"), 0, Zone.Graveyard);
        Mana(game, mana);

        Assert.Equal(castable, CanCast(game, twice));
        if (!castable)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == twice), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, twice));
        Assert.Equal(0, Pool(game));
    }

    [Theory]
    [InlineData(false, "{2}{U}", true)]
    [InlineData(true, "{2}{U}", false)]
    [InlineData(true, "{4}{U}", true)]
    public void ExiledDoomsayerMakesMorphCostsDearer(bool doomsayer, string mana, bool turns)
    {
        // Ascending Aven's morph {2}{U}; the {3} to cast it face down isn't a morph cost.
        var game = Started();
        if (doomsayer)
            Put(game, Cards.Named("Exiled Doomsayer"), 1);
        var aven = Put(game, Cards.Named("Ascending Aven"), 0, Zone.Hand);
        Mana(game, "{3}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == aven && x.Alternative != -1), P0);
        Settle(game);
        Assert.True(game.State.Object(aven).FaceDown);
        Assert.Equal(0, Pool(game));

        Mana(game, mana);
        Assert.Equal(turns, game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == aven));
        if (!turns)
            return;
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == aven), P0);
        Assert.False(game.State.Object(aven).FaceDown);
        Assert.Equal(0, Pool(game));
    }

    [Theory]
    [InlineData(false, "{3}{U}", Zone.Graveyard)]
    [InlineData(false, "{5}{U}", Zone.Hand)]
    [InlineData(true, "{3}{U}", Zone.Hand)]
    public void MemoryCrystalMakesBuybackCheaper(bool crystal, string mana, Zone ends)
    {
        // Whispers of the Muse: {U}, buyback {5}.
        var game = Started();
        if (crystal)
            Put(game, Cards.Named("Memory Crystal"), 0);
        Mana(game, mana);

        var whispers = Cast(game, Cards.Named("Whispers of the Muse"));

        Assert.Equal(ends, Where(game, whispers));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void OathOfTeferiLetsAPlaneswalkerActTwiceEachTurn(bool oath, int times)
    {
        // The Oath first, so that its own "exile another target permanent you control" finds nothing.
        var game = Started();
        if (oath)
            Put(game, Cards.Named("Oath of Teferi"), 0);
        Settle(game);
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);

        Assert.Equal(times, Activations(game, jace));

        NextTurn(game, P1);
        NextTurn(game, P0);
        Assert.Equal(times, Activations(game, jace));
    }

    [Fact]
    public void AnOpponentsOathOfTeferiGivesNothing()
    {
        var game = Started();
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);
        Put(game, Cards.Named("Oath of Teferi"), 1);

        Assert.Equal(1, Activations(game, jace));
    }

    [Fact]
    public void UrzaActsTwiceAndOnlyUrza()
    {
        // "You may activate the loyalty abilities of Urza twice each turn rather than only once."
        var game = Started();
        var urza = Put(game, Cards.Named("Urza, Planeswalker"), 0);
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);

        Assert.Equal(2, Activations(game, urza));
        Assert.Equal(1, Activations(game, jace));
    }

    [Fact]
    public void UrzaAssemblesTheTitansGivesASecondActivationForTheTurn()
    {
        // "III — You may activate the loyalty abilities of planeswalkers you control twice this turn rather than only once."
        var game = Started();
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);
        var saga = Put(game, Cards.Named("Urza Assembles the Titans"), 0);
        Settle(game);
        game.Emit(new CountersChanged(saga, "lore", 3 - game.State.Object(saga).CountersOf("lore")));
        Settle(game);

        Assert.Equal(2, Activations(game, jace));

        NextTurn(game, P1);
        NextTurn(game, P0);
        Assert.Equal(1, Activations(game, jace));
    }

    [Fact]
    public void APlaneswalkersOwnTriggerDoesntUseUpItsActivation()
    {
        // Kiora: "Whenever a creature with power 4 or greater enters under your control, draw a card."
        var game = Started();
        var kiora = Put(game, Cards.Named("Kiora, Behemoth Beckoner"), 0);
        var hand = game.State.Player(P0).Hand.Count;
        Put(game, Ox, 0);
        Settle(game);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);

        Assert.Equal(1, Activations(game, kiora));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ContaminationMakesALandProduceOneBlack(int controller)
    {
        var game = Started();
        Put(game, Cards.Named("Contamination"), controller);
        Lands(game, "Forest", 1);
        var cub = Put(game, Cub, 0, Zone.Hand);
        var ritual = Put(game, Cards.Named("Dark Ritual"), 0, Zone.Hand);

        Assert.False(CanCast(game, cub));
        Assert.True(CanCast(game, ritual));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ritual), P0);
        Settle(game);
        Assert.Equal(3, game.State.Player(P0).Pool.Of(Color.Black));
    }

    [Fact]
    public void ContaminationLeavesACreaturesManaAlone()
    {
        var game = Started();
        Put(game, Cards.Named("Contamination"), 0);
        Put(game, Cards.Named("Llanowar Elves"), 0);
        var cub = Put(game, Cub, 0, Zone.Hand);

        Assert.True(CanCast(game, cub));
    }

    [Fact]
    public void InfernalDarknessKeepsTheAmountALandMakes()
    {
        // "It produces {B} instead of any other type" - a land that makes two makes two black.
        var game = Started();
        Put(game, Cards.Named("Infernal Darkness"), 1);
        var chamber = Put(game, Cards.Named("Simic Growth Chamber"), 0);
        game.Emit(new Untapped(chamber));
        var black = Put(game, Cards.Vanilla("Ghoul", "{B}{B}", 2, 2), 0, Zone.Hand);
        var bear = Put(game, Bear(), 0, Zone.Hand);

        Assert.True(CanCast(game, black));
        Assert.False(CanCast(game, bear));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void DampingSphereTurnsALandsTwoManaIntoOneColorless(bool sphere, bool castable)
    {
        var game = Started();
        if (sphere)
            Put(game, Cards.Named("Damping Sphere"), 1);
        var chamber = Put(game, Cards.Named("Simic Growth Chamber"), 0);
        game.Emit(new Untapped(chamber));
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var golem = Put(game, Cards.Vanilla("Golem", "{1}", 1, 1), 0, Zone.Hand);

        Assert.Equal(castable, CanCast(game, bear));
        Assert.True(CanCast(game, golem));
    }

    [Fact]
    public void DampingSphereLeavesALandTappedForOneManaAlone()
    {
        var game = Started();
        Put(game, Cards.Named("Damping Sphere"), 1);
        Lands(game, "Forest", 1);
        var cub = Put(game, Cub, 0, Zone.Hand);

        Assert.True(CanCast(game, cub));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void PulseOfLlanowarLetsABasicLandMakeAnyColor(int controller, bool castable)
    {
        // "If a basic land you control is tapped for mana, it produces mana of a color of your choice instead of any other type."
        var game = Started();
        Put(game, Cards.Named("Pulse of Llanowar"), controller);
        Lands(game, "Forest", 1);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);

        Assert.Equal(castable, CanCast(game, shock));
    }

    [Fact]
    public void RitualOfSubdualMakesLandsProduceColorless()
    {
        var game = Started();
        Put(game, Cards.Named("Ritual of Subdual"), 1);
        Lands(game, "Forest", 1);
        var cub = Put(game, Cub, 0, Zone.Hand);
        var golem = Put(game, Cards.Vanilla("Golem", "{1}", 1, 1), 0, Zone.Hand);

        Assert.False(CanCast(game, cub));
        Assert.True(CanCast(game, golem));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void ManaReflectionDoublesWhatYouTapFor(int controller, bool castable)
    {
        // One Forest pays for a Bear, {1}{G}, under your own Mana Reflection.
        var game = Started();
        if (controller >= 0)
            Put(game, Cards.Named("Mana Reflection"), controller);
        Lands(game, "Forest", 1);
        var bear = Put(game, Bear(), 0, Zone.Hand);

        Assert.Equal(castable, CanCast(game, bear));
        if (!castable)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(0, Pool(game));
    }

    [Theory]
    [InlineData("Llanowar Elves", 2)]
    [InlineData("Sol Ring", 4)]
    public void ManaReflectionDoublesAnAbilityActivatedByHand(string name, int made)
    {
        var game = Started();
        Put(game, Cards.Named("Mana Reflection"), 0);
        var source = Put(game, Cards.Named(name), 0);

        // A plain tap ability is paid with as costs are, not offered; activated here as a player doing it by hand would.
        game.Take(new ActivateAbility(source, 0, "add mana"), P0);

        Assert.Equal(made, Pool(game));
        Assert.Contains(game.Log.OfType<TappedForMana>(), x => x.Object == source);
    }

    [Fact]
    public void NyxbloomAncientTriplesWhatYouTapFor()
    {
        var game = Started();
        Put(game, Cards.Named("Nyxbloom Ancient"), 0);
        Lands(game, "Forest", 1);
        var courser = Put(game, Courser, 0, Zone.Hand);
        var ox = Put(game, Cards.Vanilla("Baloth", "{3}{G}", 4, 4), 0, Zone.Hand);

        Assert.True(CanCast(game, courser));
        Assert.False(CanCast(game, ox));
    }

    [Fact]
    public void VirtueOfStrengthTriplesBasicLandsOnly()
    {
        // "If you tap a basic land for mana, it produces three times as much of that mana instead."
        var game = Started();
        Put(game, Cards.Named("Virtue of Strength // Garenbrig Growth"), 0);
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0);
        var courser = Put(game, Courser, 0, Zone.Hand);
        Assert.False(CanCast(game, courser));

        Lands(game, "Forest", 1);
        game.Emit(new Tapped(elves));
        Assert.True(CanCast(game, courser));
    }

    [Fact]
    public void GiftsUngivenSplitsTheFourBetweenGraveyardAndHand()
    {
        // "Target opponent chooses two of those cards. Put the chosen cards into your graveyard and the rest into your hand."
        var game = Started();
        ObjectId[] four = [Put(game, Cub, 0, Zone.Library), Put(game, Ox, 0, Zone.Library), Put(game, Bear(), 0, Zone.Library), Put(game, Cards.Named("Shock"), 0, Zone.Library)];
        Flush(game);

        Cast(game, Cards.Named("Gifts Ungiven"));

        Assert.Equal(2, four.Count(x => Where(game, x) == Zone.Graveyard));
        Assert.Equal(2, four.Count(x => Where(game, x) == Zone.Hand));
    }

    [Fact]
    public void RealmsUnchartedSplitsTheFourLands()
    {
        var game = Started();
        ObjectId[] four = [.. new[] { "Island", "Swamp", "Mountain", "Plains" }.Select(x => Put(game, Cards.Basic(x), 0, Zone.Library))];
        Flush(game);

        Cast(game, Cards.Named("Realms Uncharted"));

        Assert.Equal(2, four.Count(x => Where(game, x) == Zone.Graveyard));
        Assert.Equal(2, four.Count(x => Where(game, x) == Zone.Hand));
    }

    [Theory]
    [InlineData(null, 3, 0)]
    [InlineData(1, 1, 2)]
    [InlineData(0, 0, 3)]
    public void HarnessedLightningDealsTheEnergyPaid(int? pays, int damage, int left)
    {
        // "You get {E}{E}{E}, then you may pay any amount of {E}. Harnessed Lightning deals that much damage to that creature."
        var game = Started(new EagerAgent(number: pays));
        var ox = Put(game, Ox, 1);
        Flush(game);

        Cast(game, Cards.Named("Harnessed Lightning"));

        Assert.Equal(damage, game.State.Object(ox).Damage);
        Assert.Equal(left, game.State.Player(P0).Energy);
    }

    [Theory]
    [InlineData("{1}{G}", true, 2)]
    [InlineData("{3}{W}", true, 0)]
    [InlineData("{4}{G}", false, 4)]
    public void ConfiscationCoupTakesWhatItsEnergyPaysFor(string cost, bool taken, int left)
    {
        // "You get {E}{E}{E}{E}, then you may pay an amount of {E} equal to that permanent's mana value. If you do, gain control of it."
        var game = Started();
        var prize = Put(game, Cards.Vanilla("Prize", cost, 2, 2), 1);
        Flush(game);

        Cast(game, Cards.Named("Confiscation Coup"));

        Assert.Equal(taken ? P0 : P1, game.State.Object(prize).Controller);
        Assert.Equal(left, game.State.Player(P0).Energy);
    }

    [Fact]
    public void PeemaAetherSeerGetsEnergyForTheGreatestPower()
    {
        // "When this creature enters, you get an amount of {E} equal to the greatest power among creatures you control."
        var game = Started();
        Put(game, Ox, 0);
        Flush(game);

        Cast(game, Cards.Named("Peema Aether-Seer"));

        Assert.Equal(4, game.State.Player(P0).Energy);
    }
}
