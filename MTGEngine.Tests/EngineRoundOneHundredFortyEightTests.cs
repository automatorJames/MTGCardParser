using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty-eight: a permanent that regenerates or is saved when it would be destroyed, damage
/// doubled whatever it is dealt to, abilities activated as though creatures had haste, equipment attachable only to some
/// creatures, payments "plus an additional {1} for each …", mana and life paid together, an object's mana cost as a
/// payment, cards put onto the battlefield when an opponent makes you discard them, and spells cast only in a player's
/// own turn or at sorcery speed.
/// </summary>
public sealed class EngineRoundOneHundredFortyEightTests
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

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{3}{W}", 4, 4);

    static CardDefinition Bear(string name = "Bear", params string[] subtypes) => Cards.Vanilla(name, "{1}{G}", 2, 2, subtypes);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Pool(Game game) => game.State.Player(P0).Pool.Total;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static void NextTurn(Game game, PlayerId player)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Main1, player));
    }

    [Fact]
    public void MossbridgeTrollRegeneratesWheneverItWouldBeDestroyed()
    {
        var game = Started();
        var troll = Put(game, Cards.Named("Mossbridge Troll"), 0);

        game.Destroy(troll);
        Assert.Equal(Zone.Battlefield, Where(game, troll));
        Assert.True(game.State.Object(troll).Tapped);

        // Lethal damage destroys it, and it regenerates again.
        game.DealDamage(null, TargetRef.Of(troll), 9, combat: false);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, troll));
        Assert.Equal(0, game.State.Object(troll).Damage);

        // "It can't be regenerated."
        game.Destroy(troll, cantBeRegenerated: true);
        Assert.Equal(Zone.Graveyard, Where(game, troll));
    }

    [Theory]
    [InlineData("Harmonious Emergence")]
    [InlineData("Crackling Emergence")]
    public void TheAuraIsSacrificedInsteadOfItsLandBeingDestroyed(string name)
    {
        var game = Started();
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var aura = Put(game, Cards.Named(name), 0, attachTo: forest);
        var other = Put(game, Cards.Basic("Forest"), 0);

        game.Destroy(forest);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, forest));
        Assert.Equal(Zone.Graveyard, Where(game, aura));
        Assert.True(Traits(game, forest).HasKeyword("Indestructible"));

        game.Destroy(other);
        Assert.Equal(Zone.Graveyard, Where(game, other));
    }

    [Fact]
    public void FireServantDoublesWhatARedSpellDeals()
    {
        var game = Started();
        Put(game, Cards.Named("Fire Servant"), 0);
        var bear = Put(game, Bear(), 0);
        Flush(game);

        Cast(game, Cards.Named("Shock"));
        Assert.Equal(16, Life(game, P1));

        // Not what a creature deals.
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: false);
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void ShockDealsTwoWithoutFireServant()
    {
        var game = Started();
        Flush(game);

        Cast(game, Cards.Named("Shock"));

        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void InquisitorsFlailDoublesCombatDamageBothWays()
    {
        var game = Started();
        var ox = Put(game, Ox, 0);
        Put(game, Cards.Named("Inquisitor's Flail"), 0, attachTo: ox);
        var theirs = Put(game, Cub, 1);

        game.DealDamage(ox, TargetRef.Of(P1), 4, combat: true);
        Assert.Equal(12, Life(game, P1));

        game.DealDamage(ox, TargetRef.Of(P1), 4, combat: false);
        Assert.Equal(8, Life(game, P1));

        game.DealDamage(theirs, TargetRef.Of(ox), 1, combat: true);
        Assert.Equal(2, game.State.Object(ox).Damage);
    }

    [Fact]
    public void InsultDoublesDamageFromYourSourcesForTheTurn()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear(), 1);
        Flush(game);

        Cast(game, Cards.Named("Insult // Injury"));
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: true);
        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: true);

        Assert.Equal(16, Life(game, P1));
        Assert.Equal(18, Life(game, P0));

        // Gone with the turn.
        game.PlayTurn(P1);
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: false);
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void UnbreathingHordeLosesACounterInsteadOfTakingDamage()
    {
        var game = Started();
        Put(game, Bear("Ghoul", "Zombie"), 0);
        var horde = Put(game, Cards.Named("Unbreathing Horde"), 0);
        Assert.Equal(1, game.State.Object(horde).CountersOf("+1/+1"));
        game.Emit(new CountersChanged(horde, "+1/+1", 2));

        game.DealDamage(null, TargetRef.Of(horde), 5, combat: false);
        Settle(game);

        Assert.Equal(0, game.State.Object(horde).Damage);
        Assert.Equal(2, game.State.Object(horde).CountersOf("+1/+1"));
        Assert.Equal(Zone.Battlefield, Where(game, horde));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("Thousand-Year Elixir", true)]
    [InlineData("Tyvar, Jubilant Brawler", true)]
    [InlineData("Shang-Chi, Master of Kung Fu", true)]
    public void AbilitiesAreActivatedAsThoughTheCreaturesHadHaste(string name, bool allowed)
    {
        // Llanowar Elves, just entered, is the only mana there is for a one-mana spell.
        var game = Started();
        if (name is not null)
            Put(game, Cards.Named(name), 0);
        var cub = Put(game, Cub, 0, Zone.Hand);
        Put(game, Cards.Named("Llanowar Elves"), 0, sick: true);

        Assert.Equal(allowed, CanCast(game, cub));
    }

    [Fact]
    public void GateSmasherStaysOnlyOnACreatureWithToughnessFourOrGreater()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var ox = Put(game, Ox, 0);

        var smasher = Put(game, Cards.Named("Gate Smasher"), 0, attachTo: ox);
        Settle(game);
        Assert.Equal(ox, game.State.Object(smasher).AttachedTo);
        Assert.Equal(7, Traits(game, ox).Power);

        // Its toughness falls to three: the equipment comes off.
        game.Emit(new CountersChanged(ox, "-1/-1", 1));
        Settle(game);
        Assert.Null(game.State.Object(smasher).AttachedTo);

        // Equipping the 2/2 does nothing.
        game.MoveToZone(ox, Zone.Graveyard);
        Flush(game);
        Activate(game, smasher);
        Assert.Null(game.State.Object(smasher).AttachedTo);
        Assert.Equal(2, Traits(game, bear).Power);
    }

    [Fact]
    public void KondasBannerStaysOnlyOnALegendaryCreature()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var banner = Put(game, Cards.Named("Konda's Banner"), 0);
        Flush(game);

        Activate(game, banner);
        Assert.Null(game.State.Object(banner).AttachedTo);

        // Leyline of Singularity makes the bear legendary.
        Put(game, Cards.Named("Leyline of Singularity"), 1);
        Activate(game, banner);
        Assert.Equal(bear, game.State.Object(banner).AttachedTo);
    }

    [Theory]
    [InlineData("Rune Snag")]
    [InlineData("Spell Stutter")]
    public void TheSpellsControllerPaysTwoPlusMoreForEach(string name)
    {
        // Rune Snag: {2} more for the one in a graveyard. Spell Stutter: {1} more for each of two faeries.
        var game = Started();
        Put(game, Cards.Named("Rune Snag"), 1, Zone.Graveyard);
        Put(game, Bear("Sprite", "Faerie"), 0);
        Put(game, Bear("Pixie", "Faerie"), 0);
        Flush(game);
        Flush(game);

        var bear = CastOnly(game, Bear());
        CastOnly(game, Cards.Named(name));
        var before = Pool(game);
        Settle(game);

        Assert.Equal(before - 4, Pool(game));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Fact]
    public void RuneSnagCountersWhenTheMoreCantBePaid()
    {
        var game = Started();
        Put(game, Cards.Named("Rune Snag"), 1, Zone.Graveyard);
        Put(game, Cards.Named("Rune Snag"), 1, Zone.Graveyard);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        game.Emit(new ManaAdded(P0, Color.Red, 5));

        // {2} and {2} for each of two: six, with five left.
        var bear = CastOnly(game, Bear());
        CastOnly(game, Cards.Named("Rune Snag"));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(5, Pool(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MundunguAsksForManaAndLifeTogether(bool pays)
    {
        var game = Started(new EagerAgent(pays));
        var mundungu = Put(game, Cards.Named("Mundungu"), 0);
        Flush(game);

        var bear = CastOnly(game, Bear());
        var before = Pool(game);
        Activate(game, mundungu);

        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, Where(game, bear));
        Assert.Equal(pays ? 19 : 20, Life(game, P0));
        Assert.Equal(pays ? before - 1 : before, Pool(game));
    }

    [Fact]
    public void ZoralinePaysManaAndLifeToReturnACard()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0, Zone.Graveyard);
        Flush(game);

        Put(game, Cards.Named("Zoraline, Cosmos Caller"), 0);
        Settle(game);
        Settle(game);

        Assert.Equal(18, Life(game, P0));
        Assert.Equal(18, Pool(game));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(1, game.State.Object(bear).CountersOf("finality"));
    }

    [Theory]
    [InlineData("Pendrell Flux", true, 2, true)]
    [InlineData("Pendrell Flux", true, 1, false)]
    [InlineData("Essence Leak", true, 1, false)]
    [InlineData("Essence Leak", true, 2, true)]
    [InlineData("Essence Leak", false, 0, true)]
    public void ThePermanentIsSacrificedUnlessItsManaCostIsPaid(string name, bool green, int forests, bool stays)
    {
        // A {1}{G} bear, or a {3}{W} ox that Essence Leak (red or green permanents only) leaves alone.
        var game = Started();
        var creature = Put(game, green ? Bear() : Ox, 0);
        Put(game, Cards.Named(name), 1, attachTo: creature);
        var lands = Enumerable.Range(0, forests).Select(_ => Put(game, Cards.Basic("Forest"), 0)).ToList();

        game.PlayTurn(P0);

        Assert.Equal(stays ? Zone.Battlefield : Zone.Graveyard, Where(game, creature));
        if (green && stays)
            Assert.All(lands, x => Assert.True(game.State.Object(x).Tapped));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FlashPutsACreatureOntoTheBattlefieldForItsCostLessTwo(bool rich)
    {
        var game = Started();
        var ox = Put(game, Ox, 0, Zone.Hand);
        if (rich)
            Flush(game);
        else
        {
            game.Emit(new ManaAdded(P0, Color.Blue, 2));
            game.Emit(new ManaAdded(P0, Color.White, 1));
        }

        Cast(game, Cards.Named("Flash"));

        // {3}{W} reduced by {2}: {1}{W} beyond what Flash cost.
        Assert.Equal(rich ? Zone.Battlefield : Zone.Graveyard, Where(game, ox));
        Assert.Equal(rich ? 16 : 1, Pool(game));
    }

    [Theory]
    [InlineData("Loxodon Smiter", 0)]
    [InlineData("Obstinate Baloth", 0)]
    [InlineData("Wilt-Leaf Liege", 0)]
    [InlineData("Nullhide Ferox", 0)]
    [InlineData("Dodecapod", 2)]
    public void ACardAnOpponentMakesYouDiscardGoesOntoTheBattlefield(string name, int counters)
    {
        var game = Started();
        var forced = Put(game, Cards.Named(name), 0, Zone.Hand);
        var own = Put(game, Cards.Named(name), 0, Zone.Hand);

        game.Discard(P0, forced, causedBy: P1);
        game.Discard(P0, own, causedBy: P0);

        Assert.Equal(Zone.Battlefield, Where(game, forced));
        Assert.Equal(P0, game.State.Object(forced).Controller);
        Assert.Equal(counters, game.State.Object(forced).CountersOf("+1/+1"));
        Assert.Equal(Zone.Graveyard, Where(game, own));
        Assert.Equal(2, game.Log.OfType<Discarded>().Count());
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData("City of Solitude", false, false)]
    [InlineData("Dosan the Falling Leaf", false, true)]
    [InlineData("Teferi, Time Raveler", false, true)]
    public void SpellsAreCastOnlyInAPlayersOwnTurnOrAtSorcerySpeed(string name, bool casts, bool activates)
    {
        // In the first player's turn, the second holds an instant and controls an artifact with an ability.
        var game = Started();
        if (name is not null)
            Put(game, Cards.Named(name), 0);
        Put(game, Bear(), 1);
        var elixir = Put(game, Cards.Named("Thousand-Year Elixir"), 1);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        Flush(game, 1);

        Assert.Equal(casts, CanCast(game, shock, P1));
        Assert.Equal(activates, game.LegalActions(P1).OfType<ActivateAbility>().Any(x => x.Source == elixir));

        // In their own main phase, either way.
        NextTurn(game, P1);
        Flush(game, 1);
        Assert.True(CanCast(game, shock, P1));
        Assert.Contains(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == elixir);
    }

    [Fact]
    public void TeferiHoldsOpponentsToSorcerySpeedInTheirOwnTurnToo()
    {
        var game = Started();
        Put(game, Cards.Named("Teferi, Time Raveler"), 0);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        NextTurn(game, P1);
        Flush(game, 1);
        Assert.True(CanCast(game, shock, P1));

        // Outside a main phase, no.
        game.Emit(new StepBegan(Step.End, P1));
        Assert.False(CanCast(game, shock, P1));
    }

    static CardDefinition Guard => Cards.Vanilla("Guard", "{1}{W}", 2, 2, "Human");

    static CardDefinition Hero => new("Hero", ManaCost.Parse("{R}"), ["Legendary"], ["Creature"], ["Human", "Wizard"], 1, 1, null, [], [], [Color.Red]);

    [Fact]
    public void ButchersCleaverGivesLifelinkToAHumanOnly()
    {
        var game = Started();
        var human = Put(game, Guard, 0);
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Butcher's Cleaver"), 0, attachTo: human);
        Put(game, Cards.Named("Butcher's Cleaver"), 0, attachTo: bear);

        Assert.True(Traits(game, human).HasKeyword("Lifelink"));
        Assert.Equal(5, Traits(game, human).Power);
        Assert.False(Traits(game, bear).HasKeyword("Lifelink"));
        Assert.Equal(5, Traits(game, bear).Power);
    }

    [Fact]
    public void TenzaReadsItsLegendaryRedBearer()
    {
        var game = Started();
        var hero = Put(game, Hero, 0);
        var guard = Put(game, Guard, 0);
        Put(game, Cards.Named("Tenza, Godo's Maul"), 0, attachTo: hero);
        Put(game, Cards.Named("Tenza, Godo's Maul"), 0, attachTo: guard);

        Assert.Equal((4, 4), (Traits(game, hero).Power, Traits(game, hero).Toughness));
        Assert.True(Traits(game, hero).HasKeyword("Trample"));
        Assert.Equal((3, 3), (Traits(game, guard).Power, Traits(game, guard).Toughness));
        Assert.False(Traits(game, guard).HasKeyword("Trample"));
    }

    [Fact]
    public void HerosHeirloomGivesTrampleAndHasteToALegend()
    {
        var game = Started();
        var hero = Put(game, Hero, 0);
        var guard = Put(game, Guard, 0);
        Put(game, Cards.Named("Hero's Heirloom"), 0, attachTo: hero);
        Put(game, Cards.Named("Hero's Heirloom"), 0, attachTo: guard);

        Assert.True(Traits(game, hero).HasKeyword("Trample") && Traits(game, hero).HasKeyword("Haste"));
        Assert.False(Traits(game, guard).HasKeyword("Trample") || Traits(game, guard).HasKeyword("Haste"));
    }

    [Fact]
    public void HistoriansWisdomPumpsACreatureItEnchants()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Historian's Wisdom"), 0, attachTo: bear);

        Assert.Equal((4, 3), (Traits(game, bear).Power, Traits(game, bear).Toughness));
    }

    [Fact]
    public void LavamancersSkillGivesItsAbilityToAWizard()
    {
        var game = Started();
        var hero = Put(game, Hero, 0);
        var guard = Put(game, Guard, 0);
        Put(game, Cards.Named("Lavamancer's Skill"), 0, attachTo: hero);
        Put(game, Cards.Named("Lavamancer's Skill"), 0, attachTo: guard);
        var theirs = Put(game, Bear(), 1);

        // One damage from anyone it enchants, two more from a wizard.
        Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == guard);
        Assert.Equal(2, game.LegalActions(P0).OfType<ActivateAbility>().Count(x => x.Source == hero));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == hero), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, theirs));
    }

    [Fact]
    public void NaturesEmbraceReadsWhatItEnchants()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Named("Nature's Embrace"), 0, attachTo: bear);
        Put(game, Cards.Named("Nature's Embrace"), 0, attachTo: forest);
        game.CheckStateAndTriggers();

        Assert.Equal((4, 4), (Traits(game, bear).Power, Traits(game, bear).Toughness));
        Assert.DoesNotContain(Characteristics.AbilitiesOf(game.State, game.State.Object(bear)), x => x is ActivatedAbility);
        Assert.Contains(Characteristics.AbilitiesOf(game.State, game.State.Object(forest)), x => x is ActivatedAbility);
    }

    [Fact]
    public void MishrasDominationPumpsYourCreatureAndKeepsAnotherFromBlocking()
    {
        var game = Started();
        var mine = Put(game, Bear(), 0);
        var theirs = Put(game, Bear(), 1);
        Put(game, Cards.Named("Mishra's Domination"), 0, attachTo: mine);
        Put(game, Cards.Named("Mishra's Domination"), 0, attachTo: theirs);

        Assert.Equal(4, Traits(game, mine).Power);
        Assert.False(Traits(game, mine).Cant("Block"));
        Assert.Equal(2, Traits(game, theirs).Power);
        Assert.True(Traits(game, theirs).Cant("Block"));
    }

    [Fact]
    public void WarmongersChariotLetsADefenderAttack()
    {
        var game = Started();
        var wall = Put(game, new CardDefinition("Wall", ManaCost.Parse("{1}{W}"), [], ["Creature"], ["Wall"], 0, 4, null, [], ["Defender"], [Color.White]), 0);
        Assert.False(Traits(game, wall).Cant("AttackDespiteDefender"));

        Put(game, Cards.Named("Warmonger's Chariot"), 0, attachTo: wall);

        Assert.True(Traits(game, wall).Cant("AttackDespiteDefender"));
        Assert.Equal(2, Traits(game, wall).Power);
    }

    [Theory]
    [InlineData("Lightning Dart", true, 4)]
    [InlineData("Lightning Dart", false, 1)]
    public void LightningDartDealsFourToAWhiteOrBlueCreature(string name, bool white, int damage)
    {
        var game = Started();
        var theirs = Put(game, Cards.Vanilla("Giant", white ? "{4}{W}" : "{4}{B}", 5, 5), 1);
        Flush(game);

        Cast(game, Cards.Named(name));

        Assert.Equal(damage, game.State.Object(theirs).Damage);
    }

    [Theory]
    [InlineData("{1}{G}", true)]
    [InlineData("{1}{B}", false)]
    public void GloomlanceMakesAGreenOrWhiteCreaturesControllerDiscard(string cost, bool discards)
    {
        var game = Started();
        Put(game, Cards.Vanilla("Beast", cost, 2, 2), 1);
        var held = Put(game, Cub, 1, Zone.Hand);
        Flush(game);
        Flush(game);

        Cast(game, Cards.Named("Gloomlance"));

        Assert.Equal(discards ? Zone.Graveyard : Zone.Hand, Where(game, held));
    }

    [Fact]
    public void NoviceKnightAttacksWhenEquipped()
    {
        var game = Started();
        var knight = Put(game, Cards.Named("Novice Knight"), 0);
        Assert.False(Traits(game, knight).Cant("AttackDespiteDefender"));

        Put(game, Cards.Named("Butcher's Cleaver"), 0, attachTo: knight);

        Assert.True(Traits(game, knight).Cant("AttackDespiteDefender"));
    }

    [Fact]
    public void TromokratisHasHexproofUnlessAttackingOrBlocking()
    {
        var game = Started();
        var kraken = Put(game, Cards.Named("Tromokratis"), 0);
        Assert.True(Traits(game, kraken).HasKeyword("Hexproof"));

        game.Emit(new AttackersDeclared(P0, [kraken]));

        Assert.False(Traits(game, kraken).HasKeyword("Hexproof"));
    }

    [Fact]
    public void AetherFlashDamagesTheCreatureThatEnters()
    {
        var game = Started();
        var flash = Put(game, Cards.Named("Aether Flash"), 0);
        var ox = Put(game, Ox, 1);
        Settle(game);

        Assert.Equal(2, game.State.Object(ox).Damage);
        Assert.Equal(Zone.Battlefield, Where(game, flash));
    }

    [Fact]
    public void MaraudingRaptorDamagesTheCreatureThatEnters()
    {
        var game = Started();
        var raptor = Put(game, Cards.Named("Marauding Raptor"), 0);
        var ox = Put(game, Ox, 0);
        Settle(game);

        Assert.Equal(2, game.State.Object(ox).Damage);
        Assert.Equal(0, game.State.Object(raptor).Damage);
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 2)]
    public void ElectrostaticBoltDealsFourToAnArtifactCreature(bool artifact, int damage)
    {
        var game = Started();
        var theirs = Put(game, new CardDefinition("Golem", ManaCost.Parse("{5}"), [], artifact ? ["Artifact", "Creature"] : ["Creature"], ["Golem"], 5, 5, null, [], [], []), 1);
        Flush(game);

        Cast(game, Cards.Named("Electrostatic Bolt"));

        Assert.Equal(damage, game.State.Object(theirs).Damage);
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 3)]
    public void BringLowDealsFiveToACreatureWithACounter(bool counter, int damage)
    {
        var game = Started();
        var theirs = Put(game, Cards.Vanilla("Giant", "{4}{B}", 6, 6), 1);
        if (counter)
            game.Emit(new CountersChanged(theirs, "+1/+1", 1));
        Flush(game);

        Cast(game, Cards.Named("Bring Low"));

        Assert.Equal(damage, game.State.Object(theirs).Damage);
    }

    [Fact]
    public void RequiemMonolithDamagesTheCreatureItTargets()
    {
        var game = Started();
        var monolith = Put(game, Cards.Named("Requiem Monolith"), 0);
        var ox = Put(game, Ox, 0);
        var hand = game.State.Player(P0).Hand.Count;

        Activate(game, monolith);
        Settle(game);

        Assert.Equal(1, game.State.Object(ox).Damage);
        Assert.Equal(19, Life(game, P0));
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Mossbridge Troll", "Harmonious Emergence", "Crackling Emergence", "Fire Servant", "Inquisitor's Flail", "Insult // Injury", "Unbreathing Horde",
                     "Thousand-Year Elixir", "Shang-Chi, Master of Kung Fu", "Tyvar, Jubilant Brawler", "Gate Smasher", "Konda's Banner", "O-Naginata", "Rune Snag", "Concerted Defense",
                     "Spell Stutter", "Mundungu", "Purgatory", "Zoraline, Cosmos Caller", "Disruption Aura", "Pendrell Flux", "Essence Leak", "Flash", "Dodecapod", "Loxodon Smiter",
                     "Obstinate Baloth", "Wilt-Leaf Liege", "Nullhide Ferox", "City of Solitude", "Dosan the Falling Leaf", "Teferi, Time Raveler",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
