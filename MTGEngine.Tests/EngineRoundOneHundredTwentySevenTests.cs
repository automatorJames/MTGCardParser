namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty-seven: glyphs the grammar matched that had no lowering rule, each the only
/// thing blocking its cards: the number of opponents, the starting life total and life above it, controlling exactly
/// one, an empty library, a basic land type, the colors of an object, a poisoned player, the cards milled this way,
/// cards owned across zones, a hand shuffled into a library, "discard one of them", life totals exchanged, a choice of
/// counter on entering, and spells that can't be cast.
/// </summary>
public sealed class EngineRoundOneHundredTwentySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Lands(Game game, string basic, int count, int player = 0)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), player);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static bool Offered(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static CardDefinition Gold => Cards.Vanilla("Gold Cat", "{R}{G}", 2, 2);

    [Fact]
    public void ChitteringWitchMakesARatForEachOpponent()
    {
        // "When this creature enters, create a number of 1/1 black Rat creature tokens equal to the number of opponents you have."
        var game = Started();
        Lands(game, "Swamp", 6);
        Cast(game, Cards.Named("Chittering Witch"));
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Rat")));
    }

    [Fact]
    public void RighteousValkyrieNeedsSevenLifeAboveTheStartingTotal()
    {
        // "As long as you have at least 7 life more than your starting life total, creatures you control get +2/+2."
        var game = Started();
        var cub = Put(game, Cub, 0);
        Put(game, Cards.Named("Righteous Valkyrie"), 0);
        game.ChangeLife(P0, 6, "test");
        Assert.Equal(1, Traits(game, cub).Power);
        game.ChangeLife(P0, 1, "test");
        Assert.Equal(3, Traits(game, cub).Power);
    }

    [Fact]
    public void SpeakerOfTheHeavensActivatesOnlyAtTwentySeven()
    {
        // "{T}: Create a 4/4 white Angel creature token with flying. Activate only if you have at least 7 life more than your starting life total and only as a sorcery."
        var game = Started();
        var speaker = Put(game, Cards.Named("Speaker of the Heavens"), 0);
        Assert.False(Offered(game, speaker));
        game.ChangeLife(P0, 7, "test");
        Assert.True(Offered(game, speaker));
    }

    [Fact]
    public void PathOfBraveryComparesWithTheStartingLifeTotal()
    {
        // "As long as your life total is greater than or equal to your starting life total, creatures you control get +1/+1."
        var game = Started();
        var cub = Put(game, Cub, 0);
        Put(game, Cards.Named("Path of Bravery"), 0);
        Assert.Equal(2, Traits(game, cub).Power);
        game.ChangeLife(P0, -1, "test");
        Assert.Equal(1, Traits(game, cub).Power);
    }

    [Fact]
    public void CosmosElixirDrawsOnlyAboveTheStartingLifeTotal()
    {
        // "At the beginning of your end step, draw a card if your life total is greater than your starting life total. Otherwise, you gain 2 life."
        var game = Started();
        Put(game, Cards.Named("Cosmos Elixir"), 0);
        var hand = game.P0().Hand.Count;
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(22, game.P0().Life);
        Assert.Equal(hand, game.P0().Hand.Count);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(22, game.P0().Life);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(0, false)]
    public void DemonicRisingWantsExactlyOneCreature(int creatures, bool demon)
    {
        // "At the beginning of your end step, if you control exactly one creature, create a 5/5 black Demon creature token with flying."
        var game = Started();
        Put(game, Cards.Named("Demonic Rising"), 0);
        for (var i = 0; i < creatures; i++)
            Put(game, Cub, 0);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(demon, game.BattlefieldOf(0).Any(x => x.Card.Subtypes.Contains("Demon")));
    }

    [Fact]
    public void HomicidalSeclusionPumpsTheOnlyCreature()
    {
        // "As long as you control exactly one creature, that creature gets +3/+1 and has lifelink."
        var game = Started();
        Put(game, Cards.Named("Homicidal Seclusion"), 0);
        var cub = Put(game, Cub, 0);
        Assert.Equal((4, 2), (Traits(game, cub).Power, Traits(game, cub).Toughness));
        Assert.True(Traits(game, cub).HasKeyword("Lifelink"));
        Put(game, Cub, 0);
        Assert.Equal(1, Traits(game, cub).Power);
        Assert.False(Traits(game, cub).HasKeyword("Lifelink"));
    }

    [Fact]
    public void LaboratoryManiacWinsOnADrawFromAnEmptyLibrary()
    {
        // "If you would draw a card while your library has no cards in it, you win the game instead."
        var game = Started();
        Put(game, Cards.Named("Laboratory Maniac"), 0);
        game.Draw(P0, 1);
        Assert.False(game.State.Over);
        foreach (var card in game.P0().Library.ToList())
            game.MoveToZone(card, Zone.Exile);
        game.Draw(P0, 1);
        game.CheckStateAndTriggers();
        Assert.True(game.State.Over);
        Assert.Equal(P0, game.State.Winner);
    }

    [Fact]
    public void PerilousForaysFindsALandWithABasicLandType()
    {
        // "{1}, Sacrifice a creature: Search your library for a land card with a basic land type, put it onto the battlefield tapped, then shuffle."
        var game = Started();
        foreach (var card in game.P0().Library.ToList())
            game.MoveToZone(card, Zone.Exile);
        var forays = Put(game, Cards.Named("Perilous Forays"), 0);
        Put(game, Cub, 0);
        Lands(game, "Swamp", 1);
        var tower = Put(game, Cards.Basic("Tower") with { Supertypes = [], Subtypes = [] }, 0, Zone.Library);
        var tropics = Put(game, Cards.Basic("Tropics") with { Supertypes = [], Subtypes = ["Forest", "Island"] }, 0, Zone.Library);
        Activate(game, forays);
        Assert.Equal(Zone.Library, game.State.Object(tower).Zone);
        Assert.True(game.State.Object(tropics) is { Zone: Zone.Battlefield, Tapped: true });
    }

    [Fact]
    public void MightOfTheNephilimCountsTheTargetsColors()
    {
        // "Target creature gets +2/+2 until end of turn for each of its colors."
        var game = Started();
        var cat = Put(game, Gold, 1);
        Lands(game, "Forest", 2);
        Cast(game, Cards.Named("Might of the Nephilim"));
        Assert.Equal((6, 6), (Traits(game, cat).Power, Traits(game, cat).Toughness));
    }

    [Fact]
    public void KnightOfNewAlaraCountsEachCreaturesOwnColors()
    {
        // "Each other multicolored creature you control gets +1/+1 for each of its colors."
        var game = Started();
        var knight = Put(game, Cards.Named("Knight of New Alara"), 0);
        var cat = Put(game, Gold, 0);
        var cub = Put(game, Cub, 0);
        Assert.Equal((4, 4), (Traits(game, cat).Power, Traits(game, cat).Toughness));
        Assert.Equal(1, Traits(game, cub).Power);
        Assert.Equal(game.State.Object(knight).Card.Power, Traits(game, knight).Power);
    }

    [Fact]
    public void ViridianBetrayersHaveInfectWhileAnOpponentIsPoisoned()
    {
        // "This creature has infect as long as an opponent is poisoned."
        var game = Started();
        var betrayers = Put(game, Cards.Named("Viridian Betrayers"), 0);
        Assert.False(Traits(game, betrayers).HasKeyword("Infect"));
        game.Emit(new PoisonChanged(P0, 1));
        Assert.False(Traits(game, betrayers).HasKeyword("Infect"));
        game.Emit(new PoisonChanged(P1, 1));
        Assert.True(Traits(game, betrayers).HasKeyword("Infect"));
    }

    [Fact]
    public void WastefulHarvestTakesAPermanentCardFromThoseMilled()
    {
        // "Mill five cards. You may put a permanent card from among the cards milled this way into your hand."
        var game = Started();
        Lands(game, "Forest", 3);
        var buried = Put(game, Cub, 0, Zone.Graveyard);
        var hand = game.P0().Hand.Count;
        var harvest = Cast(game, Cards.Named("Wasteful Harvest"));
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        // The card that was in the graveyard before isn't one of those milled.
        Assert.Equal(Zone.Graveyard, game.State.Object(buried).Zone);
        Assert.Equal(4, game.P0().Graveyard.Count(x => x != buried && x != harvest));
    }

    [Fact]
    public void CracklingDrakeCountsTheGraveyardAndExile()
    {
        // "Crackling Drake's power is equal to the total number of instant and sorcery cards you own in exile and in your graveyard."
        var game = Started();
        var drake = Put(game, Cards.Named("Crackling Drake"), 0);
        Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Exile);
        Put(game, Cub, 0, Zone.Graveyard);
        Put(game, Cards.Named("Shock"), 1, Zone.Graveyard);
        Assert.Equal(2, Traits(game, drake).Power);
    }

    [Fact]
    public void CosmogoyfCountsTheCardsItsControllerOwnsInExile()
    {
        // "Cosmogoyf's power is equal to the number of cards you own in exile and its toughness is equal to that number plus 1."
        var game = Started();
        var goyf = Put(game, Cards.Named("Cosmogoyf"), 0);
        Put(game, Cub, 0, Zone.Exile);
        Put(game, Cub, 0, Zone.Exile);
        Put(game, Cub, 1, Zone.Exile);
        Assert.Equal((2, 3), (Traits(game, goyf).Power, Traits(game, goyf).Toughness));
    }

    [Fact]
    public void KeldonBattlewagonGetsThePowerOfTheCreatureTapped()
    {
        // "Tap an untapped creature you control: This creature gets +X/+0 until end of turn, where X is the power of the creature tapped this way."
        var game = Started();
        var wagon = Put(game, Cards.Named("Keldon Battlewagon"), 0);
        var before = Traits(game, wagon).Power;
        var ox = Put(game, Ox, 0);
        Activate(game, wagon);
        Assert.Equal(1, new[] { ox, wagon }.Count(x => game.State.Object(x).Tapped));
        Assert.Equal(before + (game.State.Object(ox).Tapped ? 2 : before), Traits(game, wagon).Power);
    }

    [Fact]
    public void WhirlpoolRiderShufflesTheHandAwayAndDrawsAsMany()
    {
        // "When this creature enters, shuffle the cards from your hand into your library, then draw that many cards."
        var game = Started();
        Lands(game, "Island", 2);
        foreach (var card in game.P0().Hand.ToList())
            game.MoveToZone(card, Zone.Exile);
        var held = new[] { Put(game, Cub, 0, Zone.Hand), Put(game, Cub, 0, Zone.Hand), Put(game, Cub, 0, Zone.Hand) };
        var library = game.P0().Library.Count;
        Cast(game, Cards.Named("Whirlpool Rider"));
        Assert.Equal(3, game.P0().Hand.Count);
        Assert.Equal(library, game.P0().Library.Count);
        Assert.All(held, x => Assert.Contains(game.State.Object(x).Zone, new[] { Zone.Hand, Zone.Library }));
    }

    [Fact]
    public void WindsOfChangeHasEachPlayerDrawAsManyAsTheyShuffledAway()
    {
        // "Each player shuffles the cards from their hand into their library, then draws that many cards."
        var game = Started();
        Lands(game, "Mountain", 1);
        foreach (var card in game.P0().Hand.Concat(game.P1().Hand).ToList())
            game.MoveToZone(card, Zone.Exile);
        Put(game, Cub, 0, Zone.Hand);
        Put(game, Cub, 0, Zone.Hand);
        Put(game, Ox, 1, Zone.Hand);
        var libraries = (game.P0().Library.Count, game.P1().Library.Count);
        Cast(game, Cards.Named("Winds of Change"));
        Assert.Equal((2, 1), (game.P0().Hand.Count, game.P1().Hand.Count));
        Assert.Equal(libraries, (game.P0().Library.Count, game.P1().Library.Count));
    }

    [Fact]
    public void SoldeviSageDiscardsOneOfTheCardsDrawn()
    {
        // "{T}, Sacrifice two lands: Draw three cards, then discard one of them."
        var game = Started();
        foreach (var card in game.P0().Hand.ToList())
            game.MoveToZone(card, Zone.Exile);
        var sage = Put(game, Cards.Named("Soldevi Sage"), 0);
        Lands(game, "Island", 2);
        var held = Put(game, Cub, 0, Zone.Hand);
        Activate(game, sage);
        Assert.Equal(Zone.Hand, game.State.Object(held).Zone);
        Assert.Equal(3, game.P0().Hand.Count);
        Assert.Equal(1, game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Forest"));
    }

    [Fact]
    public void MirrorUniverseExchangesLifeTotals()
    {
        // "{T}, Sacrifice this artifact: Exchange life totals with target opponent. Activate only during your upkeep."
        var game = Started();
        var mirror = Put(game, Cards.Named("Mirror Universe"), 0);
        game.ChangeLife(P0, -15, "test");
        Assert.False(Offered(game, mirror));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Activate(game, mirror);
        Assert.Equal((20, 5), (game.P0().Life, game.P1().Life));
    }

    [Fact]
    public void SoulConduitExchangesTheLifeTotalsOfTwoPlayers()
    {
        // "{6}, {T}: Two target players exchange life totals."
        var game = Started();
        var conduit = Put(game, Cards.Named("Soul Conduit"), 0);
        Lands(game, "Swamp", 6);
        game.ChangeLife(P1, -12, "test");
        Activate(game, conduit);
        Assert.Equal((8, 20), (game.P0().Life, game.P1().Life));
    }

    [Fact]
    public void FlycatcherGiraffidEntersWithOneOfItsTwoCounters()
    {
        // "This creature enters with your choice of a reach counter or a vigilance counter on it."
        var game = Started();
        Lands(game, "Forest", 3);
        Lands(game, "Plains", 3);
        var giraffid = Cast(game, Cards.Named("Flycatcher Giraffid"));
        var entered = game.State.Object(giraffid);
        Assert.Equal(1, entered.CountersOf("reach") + entered.CountersOf("vigilance"));
        Assert.True(Traits(game, giraffid).HasKeyword("Reach") ^ Traits(game, giraffid).HasKeyword("Vigilance"));
    }

    [Fact]
    public void AetherStormStopsCreatureSpells()
    {
        // "Creature spells can't be cast."
        var game = Started();
        Lands(game, "Forest", 1);
        Lands(game, "Mountain", 1);
        var cub = Put(game, Cub, 0, Zone.Hand);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Assert.True(CanCast(game, cub));
        Put(game, Cards.Named("Aether Storm"), 1);
        Assert.False(CanCast(game, cub));
        Assert.True(CanCast(game, shock));
    }

    [Fact]
    public void RelentlessPursuitTakesACreatureCardAndALandCard()
    {
        // "Reveal the top four cards of your library. You may put a creature card and/or a land card from among them into your hand. Put the rest into your graveyard."
        var game = Started();
        Lands(game, "Forest", 4);
        foreach (var card in game.P0().Hand.ToList())
            game.MoveToZone(card, Zone.Exile);
        var cub = Put(game, Cub, 0, Zone.Library);
        var second = Put(game, Cub, 0, Zone.Library);
        foreach (var card in new[] { cub, second })
            game.MoveToZone(card, Zone.Library, position: 0);
        var pursuit = Cast(game, Cards.Named("Relentless Pursuit"));
        // Of two cubs and two forests: one cub and one forest to the hand, the others to the graveyard.
        Assert.Equal(2, game.P0().Hand.Count);
        Assert.Equal(1, new[] { cub, second }.Count(x => game.State.Object(x).Zone == Zone.Hand));
        Assert.Equal(2, game.P0().Graveyard.Count(x => x != pursuit));
    }

    [Fact]
    public void BlanchwoodProwlerTakesALandFromThoseMilled()
    {
        // "When this creature enters, mill three cards. You may put a land card from among the cards milled this way into your hand. If you don't, put a +1/+1 counter on this creature."
        var game = Started();
        Lands(game, "Forest", 2);
        var hand = game.P0().Hand.Count;
        var prowler = Cast(game, Cards.Named("Blanchwood Prowler"));
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        Assert.Equal(2, game.P0().Graveyard.Count);
        Assert.Equal(0, game.State.Object(prowler).CountersOf("+1/+1"));
    }

    [Fact]
    public void MagneticMountainUntapsForFourEach()
    {
        // "At the beginning of each player's upkeep, that player may choose any number of tapped blue creatures they control and pay {4} for each creature chosen this way. If the player does, untap those creatures."
        var game = Started();
        Put(game, Cards.Named("Magnetic Mountain"), 1);
        var blue = Put(game, Cards.Vanilla("Blue Fish", "{U}", 1, 1), 0);
        game.Emit(new Tapped(blue));
        Lands(game, "Island", 4);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.False(game.State.Object(blue).Tapped);
        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }

    [Fact]
    public void MeddlingMageStopsSpellsWithTheChosenName()
    {
        // "As this creature enters, choose a nonland card name. Spells with the chosen name can't be cast."
        var game = Started();
        Lands(game, "Plains", 2);
        Lands(game, "Island", 2);
        Lands(game, "Forest", 2);
        var cub = Put(game, Cub, 0, Zone.Hand);
        var mage = Cast(game, Cards.Named("Meddling Mage"));
        var name = game.State.Object(mage).Chosen("CardName");
        Assert.Contains(name, new[] { "Cub", "Meddling Mage" });
        var second = Put(game, Cards.Named("Meddling Mage"), 0, Zone.Hand);
        Assert.Equal(name != "Cub", CanCast(game, cub));
        Assert.Equal(name == "Cub", CanCast(game, second));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void SepticRatsGrowWhenTheDefenderIsPoisoned(bool poisoned, int power)
    {
        // "Whenever this creature attacks, if defending player is poisoned, it gets +1/+1 until end of turn."
        var game = Started();
        var rats = Put(game, Cards.Named("Septic Rats"), 0);
        if (poisoned)
            game.Emit(new PoisonChanged(P1, 1));
        else
            game.Emit(new PoisonChanged(P0, 1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [rats]));
        Settle(game);
        Assert.Equal(power, Traits(game, rats).Power);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Chittering Witch", "Righteous Valkyrie", "Speaker of the Heavens", "Path of Bravery", "Cosmos Elixir", "Demonic Rising", "Homicidal Seclusion", "Laboratory Maniac",
                     "Perilous Forays", "Might of the Nephilim", "Knight of New Alara", "Viridian Betrayers", "Wasteful Harvest", "Crackling Drake", "Cosmogoyf", "Keldon Battlewagon",
                     "Whirlpool Rider", "Winds of Change", "Soldevi Sage", "Mirror Universe", "Soul Conduit", "Flycatcher Giraffid", "Aether Storm", "Relentless Pursuit", "Blanchwood Prowler", "Magnetic Mountain", "Meddling Mage", "Septic Rats",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
