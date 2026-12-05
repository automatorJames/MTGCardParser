namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty-four: nine more glyphs that had no lowering rule. Two things a copy differs in,
/// the attacking or blocking creature of a block, what an Aura is attached to as a target, the most creatures with a
/// creature type in common, tokens created with a permanent, whether something was beheld or a stated cost paid, a
/// counter of each kind, and targets that share a type.
/// </summary>
public sealed class EngineRoundOneHundredThirtyFourTests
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

    static CardDefinition Elf => Cards.Vanilla("Elf", "{G}", 1, 1) with { Subtypes = ["Elf"] };

    static GameObject TokenNamed(Game game, string name) => game.State.Battlefield.Single(x => x.IsToken && x.Card.Name == name);

    [Fact]
    public void NightmareShepherdsCopyIsAOneOneNightmare()
    {
        // "Whenever another nontoken creature you control dies, you may exile it. If you do, create a token that's a copy of that creature, except it's 1/1 and it's a Nightmare in addition to its other types."
        var game = Started();
        Put(game, Cards.Named("Nightmare Shepherd"), 0);
        var ox = Put(game, Ox with { Subtypes = ["Ox"] }, 0);
        game.DealDamage(ox, TargetRef.Of(ox), 4, false);
        Settle(game);
        Assert.Equal(Zone.Exile, ZoneOf(game, ox));
        var token = TokenNamed(game, "Ox");
        var traits = Traits(game, token.Id);
        Assert.Equal((1, 1), (traits.Power, traits.Toughness));
        Assert.Contains("Nightmare", traits.Subtypes);
        Assert.Contains("Ox", traits.Subtypes);
    }

    [Fact]
    public void RatadrabiksCopyIsATwoTwoBlackZombieThatIsntLegendary()
    {
        // "Whenever another legendary creature you control dies, create a token that's a copy of that creature, except it's not legendary and it's a 2/2 black Zombie in addition to its other colors and types."
        var game = Started();
        Put(game, Cards.Named("Ratadrabik of Urborg"), 0);
        var hero = Put(game, Cards.Vanilla("Hero", "{1}{W}", 3, 3) with { Supertypes = ["Legendary"], Subtypes = ["Human"] }, 0);
        game.DealDamage(hero, TargetRef.Of(hero), 3, false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, hero));
        var traits = Traits(game, TokenNamed(game, "Hero").Id);
        Assert.Equal((2, 2), (traits.Power, traits.Toughness));
        Assert.DoesNotContain("Legendary", traits.Supertypes ?? []);
        Assert.Contains("Zombie", traits.Subtypes);
        Assert.Contains("Human", traits.Subtypes);
        Assert.Contains(Color.Black, traits.Colors);
        Assert.Contains(Color.White, traits.Colors);
    }

    [Fact]
    public void EmberIslandProductionsCopyIsAFourFourHero()
    {
        // "Create a token that's a copy of target creature you control, except it's not legendary and it's a 4/4 Hero in addition to its other types."
        var game = Started();
        Lands(game, "Island", 5);
        Put(game, Ox with { Subtypes = ["Ox"] }, 0);
        Cast(game, Cards.Named("Ember Island Production"));
        var traits = Traits(game, TokenNamed(game, "Ox").Id);
        Assert.Equal((4, 4), (traits.Power, traits.Toughness));
        Assert.Contains("Hero", traits.Subtypes);
        Assert.Contains("Ox", traits.Subtypes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NoQuarterDestroysTheWeakerOfTheTwoInABlock(bool weakBlocker)
    {
        // "Whenever a creature becomes blocked by a creature with lesser power, destroy the blocking creature."
        // "Whenever a creature blocks a creature with lesser power, destroy the attacking creature."
        var game = Started();
        Put(game, Cards.Named("No Quarter"), 0);
        var attacker = Put(game, weakBlocker ? Ox : Cub, 0);
        var blocker = Put(game, weakBlocker ? Cub : Ox, 1);
        game.Emit(new AttackersDeclared(P0, [attacker]));
        game.Emit(new BlockersDeclared(P1, [(blocker, attacker)]));
        Settle(game);
        Assert.Equal(weakBlocker ? Zone.Battlefield : Zone.Graveyard, ZoneOf(game, attacker));
        Assert.Equal(weakBlocker ? Zone.Graveyard : Zone.Battlefield, ZoneOf(game, blocker));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void RighteousIndignationPumpsWhatBlocksABlackOrRedCreature(bool red, int power)
    {
        // "Whenever a creature blocks a black or red creature, the blocking creature gets +1/+1 until end of turn."
        var game = Started();
        Put(game, Cards.Named("Righteous Indignation"), 1);
        var attacker = Put(game, red ? Cards.Vanilla("Imp", "{R}", 1, 1) : Cub, 0);
        var blocker = Put(game, Ox, 1);
        game.Emit(new AttackersDeclared(P0, [attacker]));
        game.Emit(new BlockersDeclared(P1, [(blocker, attacker)]));
        Settle(game);
        Assert.Equal(power, Traits(game, blocker).Power);
        Assert.Equal(1, Traits(game, attacker).Power);
    }

    [Fact]
    public void StripBareDestroysWhatIsAttachedToTheTarget()
    {
        // "Destroy all Auras and Equipment attached to target creature."
        var game = Started();
        Lands(game, "Plains", 1);
        var ox = Put(game, Ox, 1);
        var other = Put(game, Cub, 1);
        var aura = Put(game, Cards.Named("Holy Strength"), 1);
        var sword = Put(game, Cards.Named("Bonesplitter"), 1);
        var elsewhere = Put(game, Cards.Named("Bonesplitter"), 1);
        game.Emit(new Attached(aura, ox));
        game.Emit(new Attached(sword, ox));
        game.Emit(new Attached(elsewhere, other));
        Cast(game, Cards.Named("Strip Bare"));
        var stripped = new[] { ox, other }.Single(x => !game.State.Battlefield.Any(o => o.AttachedTo == x));
        var gone = new[] { aura, sword, elsewhere }.Count(x => ZoneOf(game, x) == Zone.Graveyard);
        Assert.Equal(stripped == ox ? 2 : 1, gone);
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(0, 1)]
    public void BasaltRavagerCountsTheLargestTribe(int elves, int damage)
    {
        // "When this creature enters, it deals X damage to any target, where X is the greatest number of creatures you control that have a creature type in common."
        var game = Started();
        Lands(game, "Mountain", 4);
        for (var i = 0; i < elves; i++)
            Put(game, Elf, 0);
        Put(game, Cub, 0);
        Cast(game, Cards.Named("Basalt Ravager"));
        Assert.Equal(20 - damage, game.P1().Life);
    }

    [Fact]
    public void SkemfarShadowsageDrainsForTheLargestTribe()
    {
        // "When this creature enters, choose one — • Each opponent loses X life, where X is the greatest number of creatures you control that have a creature type in common."
        var game = Started();
        Lands(game, "Swamp", 4);
        Put(game, Elf, 0);
        Put(game, Elf, 0);
        Cast(game, Cards.Named("Skemfar Shadowsage"));
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void DualNatureTakesItsTokensWithIt()
    {
        // "Whenever a nontoken creature enters, its controller creates a token that's a copy of that creature."
        // "When this enchantment leaves the battlefield, exile all tokens created with this enchantment."
        var game = Started();
        var dual = Put(game, Cards.Named("Dual Nature"), 0);
        Lands(game, "Forest", 1);
        var treasure = game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        Cast(game, Cub);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name == "Cub"));
        game.MoveToZone(dual, Zone.Graveyard);
        Settle(game);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Card.Name == "Cub"));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, treasure));
    }

    [Fact]
    public void SaprolingBurstsTokensDieWithIt()
    {
        // "Remove a fade counter from this enchantment: Create a green Saproling creature token. …"
        // "When this enchantment leaves the battlefield, destroy all tokens created with this enchantment. They can't be regenerated."
        var game = Started();
        var burst = Put(game, Cards.Named("Saproling Burst"), 0);
        if (game.State.Object(burst).CounterMap.GetValueOrDefault("fade") == 0)
            game.Emit(new CountersChanged(burst, "fade", 7));
        Activate(game, burst);
        Activate(game, burst);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken));
        game.MoveToZone(burst, Zone.Graveyard);
        Settle(game);
        Assert.Equal(0, game.State.Battlefield.Count(x => x.IsToken));
    }

    [Theory]
    [InlineData(true, 22)]
    [InlineData(false, 20)]
    public void OsseousExhaleGainsLifeWhenADragonWasBeheld(bool dragon, int life)
    {
        // "As an additional cost to cast this spell, you may behold a Dragon."
        // "Osseous Exhale deals 5 damage to target attacking or blocking creature. If a Dragon was beheld, you gain 2 life."
        var game = Started();
        Lands(game, "Plains", 2);
        if (dragon)
            Put(game, Cards.Named("Dragon Whelp"), 0, Zone.Hand);
        var attacker = Put(game, Ox, 1);
        game.Emit(new AttackersDeclared(P1, [attacker]));
        var exhale = Put(game, Cards.Named("Osseous Exhale"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == exhale), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, attacker));
        Assert.Equal(life, game.P0().Life);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void BalefulMasteryGivesAnOpponentACardWhenCastForItsLesserCost(bool lesser, int drawn)
    {
        // "You may pay {1}{B} rather than pay this spell's mana cost. If the {1}{B} cost was paid, an opponent draws a card. Exile target creature or planeswalker."
        var game = Started();
        var swamps = Lands(game, "Swamp", 4);
        var ox = Put(game, Ox, 1);
        var mastery = Put(game, Cards.Named("Baleful Mastery"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == mastery && x.Alternative >= 0 == lesser), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, ZoneOf(game, ox));
        Assert.Equal(drawn, game.P1().Hand.Count);
        Assert.Equal(lesser ? 2 : 4, swamps.Count(x => game.State.Object(x).Tapped));
    }

    [Theory]
    [InlineData(true, 3, 2)]
    [InlineData(false, 2, 0)]
    public void IngeniousMasteryDrawsThreeForItsLesserCostOrXForItsOwn(bool lesser, int drawn, int treasures)
    {
        // "You may pay {2}{U} rather than pay this spell's mana cost. If the {2}{U} cost was paid, you draw three cards, then an opponent creates two Treasure tokens and they scry 2. If that cost wasn't paid, you draw X cards." ({X}{2}{U})
        var game = Started();
        Lands(game, "Island", 5);
        var mastery = Put(game, Cards.Named("Ingenious Mastery"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == mastery && x.Alternative >= 0 == lesser), P0);
        Settle(game);
        Assert.Equal(drawn, game.P0().Hand.Count);
        Assert.Equal(treasures, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P1));
    }

    [Fact]
    public void PowerfulBrokerGivesAnotherCounterOfEachKind()
    {
        // "{T}: For each kind of counter on target permanent or player, give that permanent or player another counter of that kind. Activate only as a sorcery."
        var game = Started();
        var broker = Put(game, Cards.Named("Powerful Broker"), 0);
        var ox = Put(game, Ox, 1);
        game.Emit(new CountersChanged(ox, "+1/+1", 2));
        game.Emit(new CountersChanged(ox, "stun", 1));
        Activate(game, broker);
        Assert.Equal(3, game.State.Object(ox).CounterMap["+1/+1"]);
        Assert.Equal(2, game.State.Object(ox).CounterMap["stun"]);
    }

    [Fact]
    public void ShiftingLoyaltiesTradesTwoPermanentsThatShareAType()
    {
        // "Exchange control of two target permanents that share a card type."
        var game = Started();
        Lands(game, "Island", 6);
        var cub = Put(game, Cub, 0);
        var ox = Put(game, Ox, 1);
        Put(game, Cards.Named("Holy Strength"), 1);
        Cast(game, Cards.Named("Shifting Loyalties"));
        Assert.Equal(P0, game.State.Object(ox).Controller);
        Assert.Equal(P1, game.State.Object(cub).Controller);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void WhatFollowsThenIsUnderTheConditionTheSentenceBeginsWith(bool creatureCard, int hand)
    {
        // Corpse Appraiser: "When this creature enters, exile up to one target creature card from a graveyard. If a card is put into exile this way, look at the top three cards of your library, then put one of those cards into your hand and the rest into your graveyard."
        var game = Started();
        Lands(game, "Island", 1);
        Lands(game, "Swamp", 1);
        Lands(game, "Mountain", 1);
        if (creatureCard)
            Put(game, Cub, 1, Zone.Graveyard);
        Cast(game, Cards.Named("Corpse Appraiser"));
        Assert.Equal(hand, game.P0().Hand.Count);
        Assert.Equal(creatureCard ? 2 : 0, InZone(game, P0, Zone.Graveyard));
    }

    [Fact]
    public void CivilizedScholarStaysAsItIsWhenALandIsDiscarded()
    {
        // "{T}: Draw a card, then discard a card. If a creature card is discarded this way, untap this creature, then transform it."
        var game = Started();
        var scholar = Put(game, Cards.Named("Civilized Scholar // Homicidal Brute"), 0);
        Activate(game, scholar);
        Assert.Empty(game.P0().Hand);
        Assert.True(game.State.Object(scholar).Tapped);
        Assert.Equal(0, Traits(game, scholar).Power);
    }

    [Fact]
    public void FerventMasteryCastForItsLesserCostHasAnOpponentDiscardAndDraw()
    {
        // "You may pay {2}{R}{R} rather than pay this spell's mana cost. If the {2}{R}{R} cost was paid, an opponent discards any number of cards, then draws that many cards."
        var game = Started();
        Lands(game, "Mountain", 5);
        Put(game, Cub, 1, Zone.Hand);
        Put(game, Cub, 1, Zone.Hand);
        var mastery = Put(game, Cards.Named("Fervent Mastery"), 0, Zone.Hand);
        var library = game.P1().Library.Count;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == mastery && x.Alternative < 0), P0);
        Settle(game);
        Assert.Equal(library, game.P1().Library.Count);
        Assert.Equal(2, game.P1().Hand.Count);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Nightmare Shepherd", "Ratadrabik of Urborg", "Ember Island Production", "No Quarter", "Righteous Indignation", "Strip Bare", "Street Sweeper", "Scarab of the Unseen",
                     "Basalt Ravager", "White Lotus Tile", "Skemfar Shadowsage", "Dual Nature", "Saproling Burst", "Osseous Exhale", "Dispelling Exhale", "Piercing Exhale", "Baleful Mastery",
                     "Ingenious Mastery", "Fervent Mastery", "Skyship Plunderer", "Maulfist Revolutionary", "Powerful Broker", "Shifting Loyalties", "Role Reversal", "Secret Tunnel", "Tombstone Stairwell", "Corpse Appraiser", "Civilized Scholar // Homicidal Brute",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
