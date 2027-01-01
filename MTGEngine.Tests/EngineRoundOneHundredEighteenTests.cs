namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and eighteen: words of a description that the lowering dropped. "Enchanted land is a 3/3
/// black ooze creature" lost its size and its color; "can't be the target of blue or black spells" lost the colors and
/// barred every spell and every ability; "can't be the target of spells" barred abilities too; "enters with two +1/+1
/// counters on it and with flying" lost the flying.
/// </summary>
public sealed class EngineRoundOneHundredEighteenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered (the other player's first), yes to every question; passes priority.</summary>
    sealed class EagerAgent(int mode = 0) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseOne => new DecisionResponse(Index: mode),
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

    static Game Started(int mode = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(mode), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    /// <summary>A spell in <paramref name="player"/>'s hand, with <paramref name="lands"/> of <paramref name="basic"/> to pay for it.</summary>
    static ObjectId InHand(Game game, int player, string name, int lands, string basic)
    {
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(basic), player);
        return Put(game, Cards.Named(name), player, Zone.Hand);
    }

    static bool Offered(Game game, PlayerId player, ObjectId spell) =>
        game.LegalActions(player).OfType<CastSpell>().Any(x => x.Card == spell);

    static void Cast(Game game, ObjectId spell)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.ResolveStack();
    }

    /// <summary>Activates the first ability of <paramref name="source"/> and resolves it.</summary>
    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        game.ResolveStack();
    }

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    [Fact]
    public void CorruptedZendikonMakesItsLandAThreeThreeBlackOoze()
    {
        // "Enchanted land is a 3/3 black ooze creature. It's still a land."
        var game = Started();
        var land = Put(game, Cards.Basic("Forest"), 0);
        var aura = Put(game, Cards.Named("Corrupted Zendikon"), 0);
        game.Emit(new Attached(aura, land));
        Settle(game);
        var traits = Characteristics.Of(game.State, game.State.Object(land));
        Assert.Equal(Zone.Battlefield, game.State.Object(land).Zone);
        Assert.True(traits.IsCreature);
        Assert.Contains("Land", traits.Types);
        Assert.Contains("Ooze", traits.Subtypes);
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
        Assert.Equal([Color.Black], traits.Colors);
    }

    [Fact]
    public void WindZendikonMakesItsLandATwoTwoBlueFlier()
    {
        // "Enchanted land is a 2/2 blue elemental creature with flying. It's still a land."
        var game = Started();
        var land = Put(game, Cards.Basic("Forest"), 0);
        var aura = Put(game, Cards.Named("Wind Zendikon"), 0);
        game.Emit(new Attached(aura, land));
        Settle(game);
        var traits = Characteristics.Of(game.State, game.State.Object(land));
        Assert.Equal((2, 2), (traits.Power, traits.Toughness));
        Assert.Equal([Color.Blue], traits.Colors);
        Assert.True(traits.HasKeyword("Flying"));
    }

    [Fact]
    public void KarplusanStriderIsSafeFromBlueAndBlackSpellsOnly()
    {
        // "This creature can't be the target of blue or black spells."
        var game = Started();
        var strider = Put(game, Cards.Named("Karplusan Strider"), 1);
        var unsummon = InHand(game, 0, "Unsummon", 1, "Island");
        var blade = InHand(game, 0, "Doom Blade", 2, "Swamp");
        var bolt = InHand(game, 0, "Lightning Bolt", 1, "Mountain");
        Assert.False(Offered(game, P0, unsummon));
        Assert.False(Offered(game, P0, blade));
        Cast(game, bolt);
        Assert.Equal(3, game.State.Object(strider).Damage);
    }

    [Fact]
    public void FiendslayerPaladinIsSafeFromItsOpponentsBlackAndRedSpells()
    {
        // "This creature can't be the target of black or red spells your opponents control."
        var game = Started();
        var theirs = Put(game, Cards.Named("Fiendslayer Paladin"), 1);
        var blade = InHand(game, 0, "Doom Blade", 2, "Swamp");
        var growth = InHand(game, 0, "Giant Growth", 1, "Forest");
        Assert.False(Offered(game, P0, blade));
        Assert.True(Offered(game, P0, growth));
        // Its controller's own black spell may target it.
        var mine = Put(game, Cards.Named("Fiendslayer Paladin"), 0);
        game.MoveToZone(theirs, Zone.Graveyard, P1);
        Assert.True(Offered(game, P0, blade));
        Cast(game, blade);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
    }

    [Fact]
    public void DenseFoliageKeepsSpellsOffCreaturesButNotAbilities()
    {
        // "Creatures can't be the targets of spells."
        var game = Started();
        Put(game, Cards.Named("Dense Foliage"), 1);
        var bear = Put(game, Bear, 1);
        var pyromancer = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        var bolt = InHand(game, 0, "Lightning Bolt", 1, "Mountain");
        // The bolt finds no creature and goes to the player; the pyromancer's ability finds the bear.
        Cast(game, bolt);
        Assert.Equal(0, game.State.Object(bear).Damage);
        Assert.Equal(17, game.P1().Life);
        Activate(game, pyromancer);
        Assert.Equal(1, game.State.Object(bear).Damage);
    }

    [Fact]
    public void ShannaIsSafeFromHerOpponentsAbilitiesButNotTheirSpells()
    {
        // "Shanna can't be the target of abilities your opponents control."
        var game = Started();
        var shanna = Put(game, Cards.Named("Shanna, Sisay's Legacy"), 1);
        var pyromancer = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        var bolt = InHand(game, 0, "Lightning Bolt", 1, "Mountain");
        Activate(game, pyromancer);
        Assert.Equal(Zone.Battlefield, game.State.Object(shanna).Zone);
        Assert.Equal(19, game.P1().Life);
        Cast(game, bolt);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(shanna).Zone);
    }

    [Fact]
    public void ArtifactWardKeepsArtifactsAbilitiesOffItsCreature()
    {
        // "Enchanted creature can't be the target of abilities from artifact sources."
        var game = Started();
        var bear = Put(game, Bear, 1);
        var ward = Put(game, Cards.Named("Artifact Ward"), 1);
        game.Emit(new Attached(ward, bear));
        var rod = Put(game, Cards.Named("Rod of Ruin"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var pyromancer = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        Activate(game, rod);
        Assert.Equal(0, game.State.Object(bear).Damage);
        Assert.Equal(19, game.P1().Life);
        Activate(game, pyromancer);
        Assert.Equal(1, game.State.Object(bear).Damage);
    }

    [Fact]
    public void ThrunIsSafeFromHisOpponentsNongreenSpells()
    {
        // "Thrun can't be the target of nongreen spells your opponents control or abilities from nongreen sources your opponents control."
        var game = Started();
        var thrun = Put(game, Cards.Named("Thrun, Breaker of Silence"), 1);
        var blade = InHand(game, 0, "Doom Blade", 2, "Swamp");
        var growth = InHand(game, 0, "Giant Growth", 1, "Forest");
        Assert.False(Offered(game, P0, blade));
        Assert.True(Offered(game, P0, growth));
        var pyromancer = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        Activate(game, pyromancer);
        Assert.Equal(0, game.State.Object(thrun).Damage);
        Assert.Equal(19, game.P1().Life);
    }

    [Fact]
    public void TomikKeepsHisOpponentsSpellsOffLands()
    {
        // "Lands on the battlefield and land cards in graveyards can't be the targets of spells or abilities your opponents control."
        var game = Started();
        Put(game, Cards.Named("Tomik, Distinguished Advokist"), 1);
        Put(game, Cards.Basic("Plains"), 1);
        var rain = InHand(game, 0, "Stone Rain", 3, "Mountain");
        // No land at all, its caster's own neither; one of his controller's spells may take any.
        Assert.False(Offered(game, P0, rain));
        game = Started();
        Put(game, Cards.Named("Tomik, Distinguished Advokist"), 0);
        Assert.True(Offered(game, P0, InHand(game, 0, "Stone Rain", 3, "Mountain")));
    }

    [Fact]
    public void DisplayOfDominanceKeepsBlueAndBlackSpellsOffYourPermanentsThisTurn()
    {
        // "• Permanents you control can't be the targets of blue or black spells your opponents control this turn."
        var game = Started(mode: 1);
        var bear = Put(game, Bear, 0);
        var blade = InHand(game, 1, "Doom Blade", 2, "Swamp");
        var display = InHand(game, 0, "Display of Dominance", 2, "Forest");
        Assert.True(Offered(game, P1, blade));
        Cast(game, display);
        Assert.False(Offered(game, P1, blade));
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(0, false)]
    public void FaerieSquadronEntersWithFlyingWhenKicked(int more, bool kicked)
    {
        // "Kicker {3}{u}. If this creature was kicked, it enters with two +1/+1 counters on it and with flying."
        var hand = new Deck("A", [Cards.Basic("Island"), Cards.Named("Faerie Squadron"), .. Enumerable.Repeat(Cards.Basic("Plains"), 20)]);
        var game = GameExtensions.Started(hand, Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false));
        for (var i = 0; i < more; i++)
            Put(game, Cards.Basic("Island"), 0);

        game.PlayTurn(P0);

        var faerie = game.Find("Faerie Squadron", Zone.Battlefield);
        Assert.NotNull(faerie);
        Assert.Equal(kicked ? 2 : 0, faerie.CountersOf("+1/+1"));
        Assert.Equal(kicked, Characteristics.Of(game.State, faerie).HasKeyword("Flying"));
    }

    [Fact]
    public void DemonicPactSpendsEachModeOnce()
    {
        // "At the beginning of your upkeep, choose one that hasn't been chosen — • 4 damage to any target and you gain
        // 4 life. • Target opponent discards two cards. • Draw two cards. • You lose the game."
        var game = Started();
        Put(game, Cards.Named("Demonic Pact"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Bear, 1, Zone.Hand);
        var (hand, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        for (var upkeep = 0; upkeep < 3; upkeep++)
        {
            game.Emit(new StepBegan(Step.Upkeep, P0));
            Settle(game);
        }
        // The agent takes the first mode left each time: the damage once, the discard once, the cards once.
        Assert.Equal(16, game.P1().Life);
        Assert.Equal(24, game.P0().Life);
        Assert.Equal(theirs - 2, game.P1().Hand.Count);
        Assert.Equal(hand + 2, game.P0().Hand.Count);
        Assert.Equal([0, 1, 2], game.Log.OfType<ModesChosen>().SelectMany(x => x.Modes));
    }

    [Fact]
    public void KarganIntimidatorChoosesEachModeOnceATurn()
    {
        // "{1}: choose one that hasn't been chosen this turn — • +1/+1 until end of turn. • Target creature becomes a
        // coward until end of turn. • Target warrior gains trample until end of turn."
        var game = Started();
        // A second creature takes the Coward mode so Kargan stays a Warrior (205.1a: "becomes a Coward" replaces creature types).
        var bystander = Put(game, Bear, 1);
        var kargan = Put(game, Cards.Named("Kargan Intimidator"), 0);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        for (var i = 0; i < 3; i++)
            Activate(game, kargan);
        var traits = Characteristics.Of(game.State, game.State.Object(kargan));
        Assert.Equal((4, 2), (traits.Power, traits.Toughness));
        Assert.Contains("Coward", Characteristics.Of(game.State, game.State.Object(bystander)).Subtypes);
        Assert.True(traits.HasKeyword("Trample"));
        Assert.Equal([0, 1, 2], game.Log.OfType<ModesChosen>().SelectMany(x => x.Modes));
        // The next turn they may all be chosen again.
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Activate(game, kargan);
        Assert.Equal(0, game.Log.OfType<ModesChosen>().Last().Modes.Single());
    }

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    /// <summary>Attacks with all it may; otherwise passes.</summary>
    sealed class AttackingAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GravenAbominationExilesFromTheDefendingPlayersGraveyard(bool theirsHasACard)
    {
        // "Whenever this creature attacks, exile target card from defending player's graveyard."
        var game = Started();
        var mine = Put(game, Bear, 0, Zone.Graveyard);
        var theirs = theirsHasACard ? Put(game, Ox, 1, Zone.Graveyard) : (ObjectId?)null;
        var abomination = Put(game, Cards.Named("Graven Abomination"), 0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [abomination]));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        if (theirs is { } card)
            Assert.Equal(Zone.Exile, game.State.Object(card).Zone);
    }

    [Theory]
    [InlineData(true, 15)]
    [InlineData(false, 20)]
    public void VantressGargoyleAttacksOnlyAFullGraveyard(bool theirsIsFull, int life)
    {
        // "This creature can't attack unless defending player has seven or more cards in their graveyard."
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new AttackingAgent(), new EagerAgent(), 0);
        Put(game, Cards.Named("Vantress Gargoyle"), 0);
        for (var i = 0; i < 7; i++)
            Put(game, Bear, theirsIsFull ? 1 : 0, Zone.Graveyard);
        game.PlayTurn(P0);
        Assert.Equal(life, game.P1().Life);
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 1)]
    public void JacesPhantasmCountsAnOpponentsGraveyard(bool theirsIsFull, int power)
    {
        // "This creature gets +4/+4 as long as an opponent has ten or more cards in their graveyard."
        var game = Started();
        var phantasm = Put(game, Cards.Named("Jace's Phantasm"), 0);
        for (var i = 0; i < 10; i++)
            Put(game, Bear, theirsIsFull ? 1 : 0, Zone.Graveyard);
        Assert.Equal(power, Characteristics.Of(game.State, game.State.Object(phantasm)).Power);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Demonic Pact", "Kargan Intimidator", "Graven Abomination", "Vantress Gargoyle", "Jace's Phantasm", "Corrupted Zendikon", "Wind Zendikon", "Karplusan Strider", "Fiendslayer Paladin", "Dense Foliage", "Shanna, Sisay's Legacy", "Artifact Ward", "Thrun, Breaker of Silence", "Tomik, Distinguished Advokist", "Display of Dominance", "Faerie Squadron" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
