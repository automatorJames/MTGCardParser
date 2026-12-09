namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty-three: seven more glyphs that had no lowering rule. X paid in one color, an
/// effect a condition adds, two effects each under its own condition, what an effect is done to chosen at random, a
/// card with the chosen name, cards that share a color or a card type, and prevention divided among targets. Also
/// what "other" means in a spell that names permanents.
/// </summary>
public sealed class EngineRoundOneHundredThirtyThreeTests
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
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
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

    static List<ObjectId> Lands(Game game, string basic, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(basic), player)).ToList();

    /// <summary>A card in a player's hand, cast and left on the stack.</summary>
    static ObjectId OnTheStack(Game game, CardDefinition card, int player = 0)
    {
        var spell = Put(game, card, player, Zone.Hand);
        var caster = new PlayerId(player);
        game.Take(game.LegalActions(caster).OfType<CastSpell>().First(x => x.Card == spell), caster);
        return spell;
    }

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = OnTheStack(game, card);
        Settle(game);
        return spell;
    }

    /// <summary>An ability of a permanent, activated and resolved.</summary>
    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone ZoneOf(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int InZone(Game game, PlayerId player, Zone zone) => game.State.Objects.Values.Count(x => x.Zone == zone && x.Owner == player);

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    /// <summary>A card put on top of a player's library.</summary>
    static ObjectId OnTop(Game game, CardDefinition card, int player)
    {
        var id = Put(game, card, player, Zone.Hand);
        game.MoveToZone(id, Zone.Library, position: 0);
        return id;
    }

    [Theory]
    [InlineData(3, 3, 2)]
    [InlineData(1, 6, 0)]
    [InlineData(6, 0, 4)]
    public void ConsumeSpiritsXIsPaidInBlack(int swamps, int forests, int x)
    {
        // "Spend only black mana on X. Consume Spirit deals X damage to any target and you gain X life." ({X}{1}{B})
        var game = Started();
        Lands(game, "Swamp", swamps);
        Lands(game, "Forest", forests);
        Cast(game, Cards.Named("Consume Spirit"));
        Assert.Equal(20 - x, game.P1().Life);
        Assert.Equal(20 + x, game.P0().Life);
    }

    [Theory]
    [InlineData(4, 3, true)]
    [InlineData(3, 4, false)]
    public void CrimsonHellkitesXIsPaidInRed(int mountains, int forests, bool dies)
    {
        // "{X}, {T}: This creature deals X damage to target creature. Spend only red mana on X."
        var game = Started();
        var hellkite = Put(game, Cards.Named("Crimson Hellkite"), 0);
        var ox = Put(game, Ox, 1);
        Lands(game, "Mountain", mountains);
        Lands(game, "Forest", forests);
        Activate(game, hellkite);
        Assert.Equal(dies ? Zone.Graveyard : Zone.Battlefield, ZoneOf(game, ox));
        if (!dies)
            Assert.Equal(mountains, Damage(game, ox));
    }

    [Fact]
    public void EmboldenSharesItsPreventionAmongItsTargets()
    {
        // "Prevent the next 4 damage that would be dealt this turn to any number of targets, divided as you choose."
        var game = Started();
        Lands(game, "Plains", 3);
        var mine = Put(game, Ox, 0);
        var theirs = Put(game, Ox, 1);
        Cast(game, Cards.Named("Embolden"));
        foreach (var hit in new[] { TargetRef.Of(mine), TargetRef.Of(theirs), TargetRef.Of(P0), TargetRef.Of(P1) })
            game.DealDamage(theirs, hit, 3, false);
        Assert.Equal(2, Damage(game, mine));
        Assert.Equal(2, Damage(game, theirs));
        Assert.Equal(18, game.P0().Life);
        Assert.Equal(18, game.P1().Life);
    }

    [Fact]
    public void SerrasHymnPreventsAsMuchAsItHadVerseCounters()
    {
        // "Sacrifice this enchantment: Prevent the next X damage that would be dealt this turn to any number of targets, divided as you choose, where X is the number of verse counters on this enchantment."
        var game = Started();
        var hymn = Put(game, Cards.Named("Serra's Hymn"), 0);
        var land = Put(game, Cards.Basic("Plains"), 1);
        game.Emit(new CountersChanged(hymn, "verse", 3));
        Activate(game, hymn);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, hymn));
        game.DealDamage(land, TargetRef.Of(P0), 3, false);
        game.DealDamage(land, TargetRef.Of(P1), 3, false);
        Assert.Equal(37, game.P0().Life + game.P1().Life);
        Assert.True(game.P0().Life > 17 && game.P1().Life > 17);
    }

    [Fact]
    public void GoblinTestPilotHitsOneThingAtRandom()
    {
        // "{T}: This creature deals 2 damage to any target chosen at random."
        var game = Started();
        var pilot = Put(game, Cards.Named("Goblin Test Pilot"), 0);
        var ox = Put(game, Ox, 1);
        Activate(game, pilot);
        var dealt = 20 - game.P0().Life + (20 - game.P1().Life) + Damage(game, ox) + (ZoneOf(game, pilot) == Zone.Graveyard ? 2 : 0);
        Assert.Equal(2, dealt);
    }

    [Fact]
    public void ScabClanGiantFightsOneOfTheOpponentsCreatures()
    {
        // "When this creature enters, it fights target creature an opponent controls chosen at random."
        var game = Started();
        Lands(game, "Mountain", 3);
        Lands(game, "Forest", 3);
        var mine = Put(game, Cub, 0);
        var theirs = Enumerable.Range(0, 3).Select(_ => Put(game, Cub, 1)).ToList();
        var giant = Cast(game, Cards.Named("Scab-Clan Giant"));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, mine));
        Assert.Equal(1, theirs.Count(x => ZoneOf(game, x) == Zone.Graveyard));
        Assert.Equal(1, Damage(game, giant));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void PredictDrawsTwoWhenTheNamedCardIsMilled(bool another, int drawn)
    {
        // "Choose a card name, then target player mills a card. If a card with the chosen name was milled this way, you draw two cards. Otherwise, you draw a card."
        // The name chosen is the first offered: the opponent's Plains, one on the battlefield (the names offered are of
        // cards the chooser can see, so not the ones in the opponent's library).
        var game = Started();
        Lands(game, "Plains", 1, 1);
        Lands(game, "Island", 2);
        if (another)
            OnTop(game, Cub, 1);
        Cast(game, Cards.Named("Predict"));
        Assert.Equal(another ? "Cub" : "Plains", game.State.Objects.Values.Single(x => x.Zone == Zone.Graveyard && x.Owner == P1).Card.Name);
        Assert.Equal(drawn, game.P0().Hand.Count);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 4)]
    [InlineData(4, 6)]
    public void GrindstoneGoesOnWhileTheTwoCardsShareAColor(int green, int milled)
    {
        // "{3}, {T}: Target player mills two cards. If two cards that share a color were milled this way, repeat this process."
        var game = Started();
        var grindstone = Put(game, Cards.Named("Grindstone"), 0);
        Lands(game, "Forest", 3);
        for (var i = 0; i < green; i++)
            OnTop(game, Cub, 1);
        Activate(game, grindstone);
        Assert.Equal(milled, InZone(game, P1, Zone.Graveyard));
    }

    [Fact]
    public void SphinxsTutelageDoesntCountLands()
    {
        // "Whenever you draw a card, target opponent mills two cards. If two nonland cards that share a color were milled this way, repeat this process."
        var game = Started();
        Put(game, Cards.Named("Sphinx's Tutelage"), 0);
        OnTop(game, Cards.Named("Dryad Arbor"), 1);
        OnTop(game, Cards.Named("Dryad Arbor"), 1);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(2, InZone(game, P1, Zone.Graveyard));
    }

    [Fact]
    public void RowdyCrewGrowsWhenTheDiscardedCardsShareAType()
    {
        // "When this creature enters, draw three cards, then discard two cards at random. If two cards that share a card type are discarded this way, put two +1/+1 counters on this creature."
        var game = Started();
        Lands(game, "Mountain", 4);
        var crew = Cast(game, Cards.Named("Rowdy Crew"));
        Assert.Single(game.P0().Hand);
        Assert.Equal(5, Traits(game, crew).Power);
    }

    [Theory]
    [InlineData("Island", 1, 1)]
    [InlineData("Mountain", 2, 2)]
    public void UnnervingAssaultDoesWhatItsManaPaidFor(string land, int theirs, int mine)
    {
        // "Creatures your opponents control get -1/-0 until end of turn if {U} was spent to cast this spell, and creatures you control get +1/+0 until end of turn if {R} was spent to cast this spell."
        var game = Started();
        Lands(game, land, 3);
        var cub = Put(game, Cub, 0);
        var ox = Put(game, Ox, 1);
        Cast(game, Cards.Named("Unnerving Assault"));
        Assert.Equal(theirs, Traits(game, ox).Power);
        Assert.Equal(mine, Traits(game, cub).Power);
    }

    [Theory]
    [InlineData(false, 1, 0)]
    [InlineData(true, 1, 1)]
    public void MomentOfGloryCastFromTheGraveyardAlsoGrowsTheOthers(bool flashback, int target, int other)
    {
        // "Put a +1/+1 counter on target creature you control. If this spell was cast from a graveyard, also put a +1/+1 counter on each other creature you control. Flashback {4}{W}"
        var game = Started();
        Lands(game, "Plains", 5);
        var cubs = Enumerable.Range(0, 2).Select(_ => Put(game, Cub, 0)).ToList();
        var moment = Put(game, Cards.Named("Moment of Glory"), 0, flashback ? Zone.Graveyard : Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == moment), P0);
        Settle(game);
        var counters = cubs.Select(x => Traits(game, x).Power - 1).OrderByDescending(x => x).ToList();
        Assert.Equal([target, other], counters);
    }

    [Theory]
    [InlineData(12, 10, 10)]
    [InlineData(5, 3, 0)]
    public void FinaleOfGloryAlsoMakesAngelsWhenXIsTenOrMore(int lands, int soldiers, int angels)
    {
        // "Create X 2/2 white Soldier creature tokens with vigilance. If X is 10 or more, also create X 4/4 white Angel creature tokens with flying and vigilance." ({X}{W}{W})
        var game = Started();
        Lands(game, "Plains", lands);
        Cast(game, Cards.Named("Finale of Glory"));
        Assert.Equal(soldiers, game.State.Battlefield.Count(x => x.Card.Subtypes.Contains("Soldier")));
        Assert.Equal(angels, game.State.Battlefield.Count(x => x.Card.Subtypes.Contains("Angel")));
    }

    [Fact]
    public void AlacrianArmoryMakesAVehicleACreatureForTheTurn()
    {
        // "At the beginning of combat on your turn, choose up to one target Mount or Vehicle you control. Until end of turn, that permanent becomes saddled if it's a Mount and becomes an artifact creature if it's a Vehicle."
        var game = Started();
        var armory = Put(game, Cards.Named("Alacrian Armory"), 0);
        var copter = Put(game, Cards.Named("Smuggler's Copter"), 0);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Contains("Creature", Traits(game, copter).Types);
        Assert.DoesNotContain("Creature", Traits(game, armory).Types);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.DoesNotContain("Creature", Traits(game, copter).Types);
    }

    [Fact]
    public void ASpellsOtherCreaturesAreOtherThanItsTarget()
    {
        // Exhilarating Elocution: "Put two +1/+1 counters on target creature you control. Other creatures you control get +1/+1 until end of turn."
        var game = Started();
        Lands(game, "Plains", 2);
        Lands(game, "Swamp", 2);
        var cubs = Enumerable.Range(0, 2).Select(_ => Put(game, Cub, 0)).ToList();
        Cast(game, Cards.Named("Exhilarating Elocution"));
        Assert.Equal([3, 2], cubs.Select(x => Traits(game, x).Power).OrderByDescending(x => x).ToList());
    }

    [Fact]
    public void ASpellsOtherCreaturesAreOtherThanTheOnesItMade()
    {
        // White Sun's Twilight: "You gain X life. Create X 1/1 colorless Phyrexian Mite artifact creature tokens with toxic 1 and "This token can't block." If X is 5 or more, destroy all other creatures." ({X}{W}{W})
        var game = Started();
        Lands(game, "Plains", 7);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Ox, 1);
        Cast(game, Cards.Named("White Sun's Twilight"));
        Assert.Equal(25, game.P0().Life);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, mine));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, theirs));
        Assert.Equal(5, game.State.Battlefield.Count(x => x.Card.Subtypes.Contains("Mite")));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Consume Spirit", "Drain Life", "Crimson Hellkite", "Crypt Rats", "Embolden", "Remedy", "Angel of Salvation", "Serra's Hymn", "Goblin Test Pilot", "Scab-Clan Giant",
                     "Cinderheart Giant", "Predict", "Foreshadow", "Lammastide Weave", "Grindstone", "Sphinx's Tutelage", "Rowdy Crew", "The Tale of Tamiyo", "Unnerving Assault", "Invert the Skies",
                     "Moonhold", "Moment of Glory", "Dark Dabbling", "Finale of Glory", "Alacrian Armory",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
