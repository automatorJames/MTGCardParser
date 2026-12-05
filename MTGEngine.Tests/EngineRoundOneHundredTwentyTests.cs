namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty: what the lowering carried and the engine never read. "Unless you control …"
/// was judged as "if you control …" (the lands that enter tapped unless, the creatures that can't attack unless);
/// "whenever you tap a swamp for mana" was anyone's tap; "put into your graveyard" was any graveyard; "cast or copy"
/// was the cast alone; "when you next cast … this turn" waited for ever; "exile this with three time counters" put
/// none; "all creature types" gave none; and "you don't lose the game for having 0 or less life" barred every loss.
/// </summary>
public sealed class EngineRoundOneHundredTwentyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered (the other player's first), yes to every question; passes priority.</summary>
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

    /// <summary>Attacks with all it may; otherwise passes.</summary>
    sealed class AttackingAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                ChooseAction => DecisionResponse.Pass,
                YesNo => new DecisionResponse(Yes: true),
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
    }

    /// <summary>A spell in the first player's hand with lands to pay for it, cast and resolved, with what it triggers.</summary>
    static ObjectId Cast(Game game, string name, int lands, string basic)
    {
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(basic), 0);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
        return spell;
    }

    static void Dies(Game game, ObjectId creature)
    {
        game.Emit(new DamageDealt(creature, TargetRef.Of(creature), 9, false));
        Settle(game);
    }

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Theory]
    [InlineData("Mountain", false)]
    [InlineData("Plains", false)]
    [InlineData("Forest", true)]
    public void ClifftopRetreatEntersTappedUnlessYouControlAMountainOrAPlains(string land, bool tapped)
    {
        // "This land enters tapped unless you control a mountain or a plains."
        var game = Started();
        Put(game, Cards.Basic(land), 0);
        var retreat = Put(game, Cards.Named("Clifftop Retreat"), 0);
        Assert.Equal(tapped, game.State.Object(retreat).Tapped);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void BlackcleaveCliffsEntersTappedUnlessYouControlTwoOrFewerOtherLands(int lands, bool tapped)
    {
        // "This land enters tapped unless you control two or fewer other lands."
        var game = Started();
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var cliffs = Put(game, Cards.Named("Blackcleave Cliffs"), 0);
        Assert.Equal(tapped, game.State.Object(cliffs).Tapped);
    }

    [Theory]
    [InlineData(true, 15)]
    [InlineData(false, 20)]
    public void BogSerpentAttacksOnlyAPlayerWithASwamp(bool theyHaveASwamp, int life)
    {
        // "This creature can't attack unless defending player controls a swamp."
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new AttackingAgent(), new EagerAgent(), 0);
        Put(game, Cards.Basic("Swamp"), 0);
        if (theyHaveASwamp)
            Put(game, Cards.Basic("Swamp"), 1);
        Put(game, Cards.Named("Bog Serpent"), 0);
        game.PlayTurn(P0);
        Assert.Equal(life, game.P1().Life);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void CryptGhastAddsOnlyForYourOwnSwamps(int tapper, int mana)
    {
        // "Whenever you tap a swamp for mana, add an additional {b}."
        var game = Started();
        Put(game, Cards.Named("Crypt Ghast"), 0);
        var swamp = Put(game, Cards.Basic("Swamp"), tapper);
        game.Emit(new TappedForMana(swamp, new PlayerId(tapper)));
        Settle(game);
        Assert.Equal(mana, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData(1, 21)]
    [InlineData(0, 20)]
    public void SanctimonyGainsOnlyForAnOpponentsMountain(int tapper, int life)
    {
        // "Whenever an opponent taps a mountain for mana, you may gain 1 life."
        var game = Started();
        Put(game, Cards.Named("Sanctimony"), 0);
        var mountain = Put(game, Cards.Basic("Mountain"), tapper);
        game.Emit(new TappedForMana(mountain, new PlayerId(tapper)));
        Settle(game);
        Assert.Equal(life, game.P0().Life);
    }

    [Theory]
    [InlineData(0, Zone.Hand)]
    [InlineData(1, Zone.Graveyard)]
    public void EnduringRenewalReturnsOnlyWhatGoesToYourGraveyard(int owner, Zone ends)
    {
        // "Whenever a creature is put into your graveyard from the battlefield, return it to your hand."
        var game = Started();
        Put(game, Cards.Named("Enduring Renewal"), 0);
        var bear = Put(game, Bear, owner);
        Dies(game, bear);
        Assert.Equal(ends, game.State.Object(bear).Zone);
    }

    [Theory]
    [InlineData(1, 24)]
    [InlineData(0, 20)]
    public void GrimFeastGainsOnlyForAnOpponentsGraveyard(int owner, int life)
    {
        // "Whenever a creature is put into an opponent's graveyard from the battlefield, you gain life equal to its toughness."
        var game = Started();
        Put(game, Cards.Named("Grim Feast"), 0);
        var ox = Put(game, Ox, owner);
        Dies(game, ox);
        Assert.Equal(life, game.P0().Life);
    }

    [Fact]
    public void ArchmageEmeritusDrawsForTheCopyToo()
    {
        // "Magecraft — whenever you cast or copy an instant or sorcery spell, draw a card."
        // Twinferno: "When you cast your next instant or sorcery spell this turn, copy that spell."
        var game = Started();
        Put(game, Cards.Named("Archmage Emeritus"), 0);
        var hand = game.P0().Hand.Count;
        Cast(game, "Twinferno", 2, "Mountain");
        Cast(game, "Lightning Bolt", 1, "Mountain");
        Settle(game);
        // Bolt and its copy.
        Assert.Equal(14, game.P1().Life);
        // Twinferno, the bolt, the copy.
        Assert.Equal(hand + 3, game.P0().Hand.Count);
    }

    [Fact]
    public void TwinfernoWaitsOnlyForThisTurn()
    {
        // "When you cast your next instant or sorcery spell this turn, copy that spell."
        var game = Started();
        Cast(game, "Twinferno", 2, "Mountain");
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Cast(game, "Lightning Bolt", 1, "Mountain");
        Settle(game);
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void ArcBladeIsExiledWithThreeTimeCounters()
    {
        // "Arc Blade deals 2 damage to any target. Exile Arc Blade with three time counters on it."
        var game = Started();
        var blade = Cast(game, "Arc Blade", 5, "Mountain");
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(Zone.Exile, game.State.Object(blade).Zone);
        Assert.Equal(3, game.State.Object(blade).CountersOf("time"));
    }

    [Fact]
    public void MutavaultIsEveryCreatureType()
    {
        // "{1}: this land becomes a 2/2 creature with all creature types until end of turn. It's still a land."
        // Elvish Archdruid: "Other elf creatures you control get +1/+1."
        var game = Started();
        Put(game, Cards.Named("Elvish Archdruid"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var vault = Put(game, Cards.Named("Mutavault"), 0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == vault).OrderBy(x => x.Index).Last(), P0);
        game.ResolveStack();
        var traits = Characteristics.Of(game.State, game.State.Object(vault));
        Assert.Contains("Creature", traits.Types);
        Assert.Equal(3, traits.Power);
    }

    [Fact]
    public void LichsTombBarsOnlyTheLossForNoLife()
    {
        // "You don't lose the game for having 0 or less life."
        var game = Started();
        Put(game, Cards.Named("Lich's Tomb"), 0);
        game.Emit(new LifeChanged(P0, -20, "test"));
        game.CheckStateAndTriggers();
        Assert.False(game.P0().Lost);
        game.Emit(new PoisonChanged(P0, 10));
        game.CheckStateAndTriggers();
        Assert.True(game.P0().Lost);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void TranscendenceLosesAtTwentyLifeUnlessYouCantLose(bool angel, bool lost)
    {
        // "You don't lose the game for having 0 or less life. When you have 20 or more life, you lose the game."
        // Platinum Angel: "You can't lose the game and your opponents can't win the game."
        var game = Started();
        if (angel)
            Put(game, Cards.Named("Platinum Angel"), 0);
        Put(game, Cards.Named("Transcendence"), 0);
        Settle(game);
        game.CheckStateAndTriggers();
        Assert.Equal(lost, game.P0().Lost);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Clifftop Retreat", "Blackcleave Cliffs", "Bog Serpent", "Crypt Ghast", "Sanctimony", "Enduring Renewal", "Grim Feast", "Archmage Emeritus", "Twinferno", "Arc Blade", "Mutavault", "Lich's Tomb", "Transcendence", "Platinum Angel" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
