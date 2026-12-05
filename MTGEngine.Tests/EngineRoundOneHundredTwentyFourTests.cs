namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty-four: the tokens known by their names. Only treasure, food, clue and powerstone
/// had rules; blood, map, lander, mutagen, gold, shard, heartwood and the mutavault token were made with none, and a
/// role token was an aura with no abilities, made attached to nothing, which went to the graveyard at once. Each now
/// has its rules, a role enters attached to what the effect names, and of two roles one player controls on a permanent
/// the older goes.
/// </summary>
public sealed class EngineRoundOneHundredTwentyFourTests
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

    /// <summary>Attacks with all it has; otherwise as the eager agent.</summary>
    sealed class AttackingAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                ChooseAction => DecisionResponse.Pass,
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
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

    static Game Started(bool attacking = false)
    {
        IDecisionMaker first = attacking ? new AttackingAgent() : new EagerAgent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first, new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    /// <summary>A spell in the first player's hand, with four of each basic land to pay for it, cast and resolved.</summary>
    static ObjectId Cast(Game game, string name)
    {
        if (!game.BattlefieldOf(0).Any(x => x.Card.IsLand))
            foreach (var basic in new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" })
                for (var i = 0; i < 8; i++)
                    Put(game, Cards.Basic(basic), 0);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.ResolveStack();
        Settle(game);
        return spell;
    }

    /// <summary>A token known by its name, under the first player's control.</summary>
    static ObjectId Token(Game game, string predefined) => game.CreateToken(new TokenSpec(Predefined: predefined), P0);

    static void Activate(Game game, ObjectId source, bool last = false)
    {
        var abilities = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
        game.Take(last ? abilities[^1] : abilities[0], P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static bool OnBattlefield(Game game, ObjectId id) => game.State.Battlefield.Any(x => x.Id == id);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static List<GameObject> Roles(Game game, ObjectId host) => game.State.Battlefield.Where(x => x.IsToken && x.AttachedTo == host).ToList();

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Fact]
    public void ABloodTokenLoots()
    {
        // "When this creature enters, create a blood token." Blood: "{1}, {t}, discard a card, sacrifice this token: draw a card."
        var game = Started();
        Put(game, Cards.Named("Blood Servitor"), 0);
        Settle(game);
        var blood = game.BattlefieldOf(0).Single(x => x.IsToken).Id;
        Put(game, Cards.Basic("Swamp"), 0);
        var held = Put(game, Bear, 0, Zone.Hand);
        Activate(game, blood);
        Assert.False(OnBattlefield(game, blood));
        Assert.Equal(Zone.Graveyard, game.State.Object(held).Zone);
        Assert.Single(game.Log.OfType<Drew>());
    }

    [Fact]
    public void AGoldTokenPaysForASpell()
    {
        // "Sacrifice this token: add one mana of any color."
        var game = Started();
        var gold = Token(game, "Gold");
        var cub = Put(game, Cards.Vanilla("Cub", "{1}", 1, 1), 0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == cub);
        Activate(game, gold);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cub), P0);
        game.ResolveStack();
        Assert.False(OnBattlefield(game, gold));
        Assert.Equal(Zone.Battlefield, game.State.Object(cub).Zone);
    }

    [Fact]
    public void AMapTokenHasACreatureExplore()
    {
        // "{1}, {t}, sacrifice this token: target creature you control explores. Activate only as a sorcery."
        var game = Started();
        var map = Token(game, "Map");
        Put(game, Cards.Basic("Forest"), 0);
        // With no creature to explore there is nothing to activate.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == map);
        Put(game, Bear, 0);
        var held = game.P0().Hand.Count;
        Activate(game, map);
        Assert.False(OnBattlefield(game, map));
        // The top card was a forest, which goes to the hand.
        Assert.Equal(held + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void ALanderTokenFetchesABasicLand()
    {
        // "{2}, {t}, sacrifice this token: search your library for a basic land card, put it onto the battlefield tapped, then shuffle."
        var game = Started();
        var lander = Token(game, "Lander");
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Activate(game, lander);
        Assert.False(OnBattlefield(game, lander));
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Card.IsLand));
    }

    [Fact]
    public void AMutagenTokenPutsACounter()
    {
        // "{1}, {t}, sacrifice this token: put a +1/+1 counter on target creature. Activate only as a sorcery."
        var game = Started();
        Put(game, Cards.Named("Crustacean Commando"), 0);
        Settle(game);
        var mutagen = game.BattlefieldOf(0).Single(x => x.IsToken).Id;
        Put(game, Cards.Basic("Forest"), 0);
        Activate(game, mutagen);
        Assert.False(OnBattlefield(game, mutagen));
        Assert.Equal(1, game.BattlefieldOf(0).Sum(x => x.CountersOf("+1/+1")));
    }

    [Fact]
    public void HeartwoodTokensAreRedAndGreenAndMakeMana()
    {
        // "When this creature enters, you may sacrifice a land. If you do, create two tapped heartwood tokens." Heartwood: a red and green artifact with "{t}: add {r} or {g}."
        var game = Started();
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Named("Tenured Tethermage"), 0);
        Settle(game);
        var heartwood = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal(2, heartwood.Count);
        Assert.All(heartwood, x =>
        {
            Assert.True(x.Tapped);
            Assert.True(x.Card.IsArtifact);
            Assert.Equal([Color.Red, Color.Green], Traits(game, x.Id).Colors.Order());
            Assert.Single(x.Card.Abilities.OfType<ActivatedAbility>());
        });
    }

    [Fact]
    public void AShardTokenScriesAndDraws()
    {
        // "{2}, sacrifice this token: scry 1, then draw a card."
        var game = Started();
        var shard = Token(game, "Shard");
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Activate(game, shard);
        Assert.False(OnBattlefield(game, shard));
        Assert.True(game.State.Object(shard) is null || !game.State.Object(shard).Card.IsArtifact);
        Assert.Single(game.Log.OfType<Drew>());
    }

    [Fact]
    public void AMutavaultTokenIsALandThatBecomesACreature()
    {
        // A land with "{t}: add {c}" and "{1}: this token becomes a 2/2 creature with all creature types until end of turn. It's still a land."
        var game = Started();
        var mutavault = Token(game, "Mutavault");
        Assert.True(game.State.Object(mutavault).Card.IsLand);
        Put(game, Cards.Basic("Forest"), 0);
        Activate(game, mutavault, last: true);
        var traits = Traits(game, mutavault);
        Assert.True(traits.IsCreature);
        Assert.Contains("Land", traits.Types);
        Assert.Equal((2, 2), (traits.Power, traits.Toughness));
    }

    [Fact]
    public void ARoyalRoleEntersAttached()
    {
        // "When this creature enters, create a royal role token attached to another target creature you control." Royal: "enchanted creature gets +1/+1 and has ward {1}."
        var game = Started();
        var bear = Put(game, Bear, 0);
        Put(game, Cards.Named("Charmed Clothier"), 0);
        Settle(game);
        var role = Assert.Single(Roles(game, bear));
        Assert.Equal("Royal", role.Card.Name);
        Assert.True(role.Card.IsAura);
        var traits = Traits(game, bear);
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Ward"));
    }

    [Fact]
    public void ACursedRoleMakesItOneOne()
    {
        // "When this creature enters, create a cursed role token attached to target creature you control." Cursed: "enchanted creature is 1/1."
        var game = Started();
        var ox = Put(game, Ox, 0);
        Put(game, Cards.Named("Spiteful Hexmage"), 0);
        Settle(game);
        Assert.Single(Roles(game, ox));
        var traits = Traits(game, ox);
        Assert.Equal((1, 1), (traits.Power, traits.Toughness));
    }

    [Fact]
    public void AsinineAnticsCursesEachOpposingCreature()
    {
        // "For each creature your opponents control, create a cursed role token attached to that creature."
        var game = Started();
        var theirs = new[] { Put(game, Ox, 1), Put(game, Bear, 1) };
        Cast(game, "Asinine Antics");
        Assert.All(theirs, x =>
        {
            // The role is its maker's, on the other player's creature.
            Assert.Equal(P0, Assert.Single(Roles(game, x)).Controller);
            Assert.Equal((1, 1), (Traits(game, x).Power, Traits(game, x).Toughness));
        });
    }

    [Fact]
    public void AMonsterRoleGivesTrampleAndANewRoleReplacesIt()
    {
        // "Create a monster role token attached to target creature you control. …" Monster: "enchanted creature gets +1/+1 and has trample."
        var game = Started();
        var bear = Put(game, Bear, 0);
        Cast(game, "Curse of the Werefox");
        Assert.Equal("Monster", Assert.Single(Roles(game, bear)).Card.Name);
        Assert.Equal(3, Traits(game, bear).Power);
        Assert.True(Traits(game, bear).HasKeyword("Trample"));
        // "Target creature you control gains hexproof until end of turn. Create a royal role token attached to that creature. (If you control another role on it, put that one into the graveyard.)"
        Cast(game, "Royal Treatment");
        Assert.Equal("Royal", Assert.Single(Roles(game, bear)).Card.Name);
        Assert.Equal(3, Traits(game, bear).Power);
        Assert.False(Traits(game, bear).HasKeyword("Trample"));
        Assert.True(Traits(game, bear).HasKeyword("Ward"));
    }

    [Fact]
    public void ASorcererRoleOnItsMaker()
    {
        // "When this creature enters, you may pay {2}. If you do, create a sorcerer role token attached to it."
        var game = Started();
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var sage = Put(game, Cards.Named("Unassuming Sage"), 0);
        Settle(game);
        Assert.Equal("Sorcerer", Assert.Single(Roles(game, sage)).Card.Name);
        Assert.Equal(game.State.Object(sage).Card.Power + 1, Traits(game, sage).Power);
        // "… and has 'whenever this creature attacks, scry 1.'"
        Assert.Contains(Traits(game, sage).Abilities, x => x is TriggeredAbility { Effect: KeywordAction });
    }

    [Fact]
    public void AYoungHeroGrowsAsItAttacks()
    {
        // "Return target creature card with mana value 3 or less from your graveyard to the battlefield. Create a young hero role token attached to it."
        // Young hero: "enchanted creature has 'whenever this creature attacks, if its toughness is 3 or less, put a +1/+1 counter on it.'"
        var game = Started(attacking: true);
        var bear = Put(game, Bear, 0, Zone.Graveyard);
        Cast(game, "Return Triumphant");
        Assert.Equal("Young Hero", Assert.Single(Roles(game, bear)).Card.Name);
        game.PlayTurn(P0);
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void AWickedRoleCostsEachOpponentALifeWhenItGoes()
    {
        // "Destroy target creature or enchantment. Create a wicked role token attached to up to one target creature you control."
        // Wicked: "enchanted creature gets +1/+1. When this token is put into a graveyard, each opponent loses 1 life."
        var game = Started();
        var bear = Put(game, Bear, 0);
        var ox = Put(game, Ox, 1);
        Cast(game, "Shatter the Oath");
        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
        Assert.Equal("Wicked", Assert.Single(Roles(game, bear)).Card.Name);
        Assert.Equal(3, Traits(game, bear).Power);
        Assert.Equal(20, game.P1().Life);
        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);
        Assert.Equal(19, game.P1().Life);
        Assert.Equal(20, game.P0().Life);
    }

    [Fact]
    public void WithNothingToAttachToNoRoleIsMade()
    {
        // "Target opponent discards two cards. Create a wicked role token attached to up to one target creature you control."
        var game = Started();
        Cast(game, "Eriette's Whisper");
        Assert.DoesNotContain(game.Log.OfType<ObjectCreated>(), x => x.Object.IsToken);
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void TwistedSewerWitchGivesItsRatARole()
    {
        // "When this creature enters, create a 1/1 black rat creature token with 'this creature can't block.' Then for each rat you control, create a wicked role token attached to that rat."
        var game = Started();
        Put(game, Cards.Named("Twisted Sewer-Witch"), 0);
        Settle(game);
        var rat = game.BattlefieldOf(0).Single(x => x.IsToken && x.Card.IsCreature);
        Assert.Single(Roles(game, rat.Id));
        Assert.Equal((2, 2), (Traits(game, rat.Id).Power, Traits(game, rat.Id).Toughness));
    }

    [Fact]
    public void EveryNamedTokenHasRules()
    {
        foreach (var name in PredefinedTokens.Names.Concat(["Treasure", "Food", "Clue", "Powerstone"]))
            Assert.NotEmpty(CardDefinition.FromToken(new TokenSpec(Predefined: name)).Abilities);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Blood Servitor", "Crustacean Commando", "Tenured Tethermage", "Charmed Clothier", "Spiteful Hexmage", "Asinine Antics", "Curse of the Werefox",
                     "Royal Treatment", "Unassuming Sage", "Return Triumphant", "Shatter the Oath", "Eriette's Whisper", "Twisted Sewer-Witch", "Diminisher Witch", "Gadwick's First Duel",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
