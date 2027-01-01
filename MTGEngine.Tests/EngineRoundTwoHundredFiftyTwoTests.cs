using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty-two: override batch 147 — losing abilities and changing types (rule 613, layers 4
/// and 6). "All lands lose all abilities except mana abilities"; "basic lands of the first chosen type are the second
/// chosen type", judged after the type changes it depends on; "each planeswalker … loses all abilities and is a creature";
/// "it's a 1/1 spirit creature with flying in addition to its other types"; "loses all 'bands with other' abilities". And
/// timestamps: type changes and ability grants and losses apply in the order they began, a loss of all abilities takes
/// the mana ability a basic land type gives, a source that lost its abilities says nothing more but for type changes, and
/// "target creature loses flying until end of turn" takes the keyword away.
/// </summary>
public sealed class EngineRoundTwoHundredFiftyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the number it's told (or the largest), the options it's told by name (or the first); passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int? number = null, params string[] picks) : IDecisionMaker
    {
        readonly Queue<string> _picks = new(picks);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne one => new DecisionResponse(_picks.Count > 0 ? Math.Max(0, one.Options.IndexOf(_picks.Dequeue())) : 0),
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

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    /// <summary>The kinds of mana a permanent can be tapped for now (null for colorless), or null when it can't be tapped for mana.</summary>
    static ImmutableHashSet<Color?> TapsFor(Game game, ObjectId id) =>
        ManaPayment.Sources(game.State, game.State.Object(id).Controller).FirstOrDefault(x => x.Id == id) is { } source ? source.Options.ToImmutableHashSet() : null;

    static bool Activatable(Game game, ObjectId id) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == id);

    /// <summary>An effect for the turn on <paramref name="id"/>, as a spell's "until end of turn" leaves it.</summary>
    static void ForTheTurn(Game game, ObjectId id, ImmutableList<string> keywords = null, bool losesAbilities = false, ImmutableList<string> losesKeywords = null) =>
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, keywords ?? [], game.State.Turn, LosesAbilities: losesAbilities, LosesKeywords: losesKeywords)));

    // --- All lands lose all abilities except mana abilities ----------------------------------------------------------

    [Fact]
    public void BloodSunLeavesLandsTheirManaAbilitiesAndTakesTheRest()
    {
        // "All lands lose all abilities except mana abilities."
        var game = Started();
        var delta = Put(game, Cards.Named("Polluted Delta"), 0);
        var mutavault = Put(game, Cards.Named("Mutavault"), 0);
        var springs = Put(game, Cards.Named("Sulfurous Springs"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Flush(game);
        Assert.True(Activatable(game, delta));
        Assert.True(Activatable(game, mutavault));

        Put(game, Cards.Named("Blood Sun"), 0);

        // The fetch and the animation are gone; the mana abilities stay, a pain land's damage with its colored mana.
        Assert.False(Activatable(game, delta));
        Assert.False(Activatable(game, mutavault));
        Assert.Equal([null], TapsFor(game, mutavault));
        Assert.Equal([null, Color.Black, Color.Red], TapsFor(game, springs));
        // So does the mana ability a basic land type gives.
        Assert.Equal([Color.Green], TapsFor(game, forest));
        Assert.False(Traits(game, forest).LostAbilities);
        // Nothing else is touched: a creature keeps its abilities.
        var angel = Put(game, Cards.Named("Serra Angel"), 0);
        Assert.True(Traits(game, angel).HasKeyword("Flying"));
    }

    [Fact]
    public void BloodSunStopsALandsEntersTriggerAndItsEnteringTapped()
    {
        // Under Blood Sun a bounce land has neither its "enters tapped" (the ruling: "it will lose that ability before it applies")
        // nor a "when this land enters" to trigger.
        var game = Started();
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Named("Blood Sun"), 0);
        Settle(game);
        var chancery = Put(game, Cards.Named("Azorius Chancery"), 0);
        Settle(game);

        Assert.False(game.State.Object(chancery).Tapped);
        Assert.Equal(Zone.Battlefield, Where(game, chancery));
        Assert.Equal(Zone.Battlefield, Where(game, forest));
    }

    [Fact]
    public void WithoutBloodSunTheBounceLandReturnsALand()
    {
        var game = Started();
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Named("Azorius Chancery"), 0);
        var before = game.State.Player(P0).Hand.Count;
        Settle(game);

        Assert.Equal(before + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void BloodSunTakesALandsStaticRuleButNotItsTypeChange()
    {
        // "You have no maximum hand size" is gone with the tower's abilities; "each land is a swamp in addition to its
        // other land types" applies in layer 4, before Blood Sun takes the ability in layer 6, so it stays (613.6).
        var game = Started();
        Put(game, Cards.Named("Reliquary Tower"), 0);
        Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Assert.Contains(Characteristics.ActiveStatics(game.State), x => x.Effect is NoMaximumHandSize);

        Put(game, Cards.Named("Blood Sun"), 0);

        Assert.DoesNotContain(Characteristics.ActiveStatics(game.State), x => x.Effect is NoMaximumHandSize);
        Assert.Contains("Swamp", Traits(game, forest).Subtypes);
        Assert.Equal([Color.Green, Color.Black], TapsFor(game, forest));
    }

    [Fact]
    public void LosingAllAbilitiesTakesTheManaAbilityALandTypeGives()
    {
        // A forest's "{t}: add {g}" is an ability its land type gives it (305.6): "target creature loses all abilities
        // until end of turn" on Dryad Arbor takes it too, where "… except mana abilities" leaves it.
        var game = Started();
        var arbor = Put(game, Cards.Named("Dryad Arbor"), 0);
        Assert.Equal([Color.Green], TapsFor(game, arbor));
        Put(game, Cards.Named("Blood Sun"), 0);
        Assert.Equal([Color.Green], TapsFor(game, arbor));

        ForTheTurn(game, arbor, losesAbilities: true);

        Assert.Null(TapsFor(game, arbor));
        Assert.True(Traits(game, arbor).LostAbilities);
        Assert.Contains("Forest", Traits(game, arbor).Subtypes);
    }

    // --- Timestamps ------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheLaterAttachedOfTwoLandAurasDecidesTheLandsType()
    {
        // "Enchanted land is an island", "enchanted land is a swamp": both set the land's type in layer 4, in timestamp
        // order; an aura's timestamp is when it was attached (613.7e), so moving the first aura makes it the later one.
        var game = Started();
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var seas = Put(game, Cards.Named("Spreading Seas"), 0);
        var presence = Put(game, Cards.Named("Evil Presence"), 0);
        game.Emit(new Attached(seas, forest));
        game.Emit(new Attached(presence, forest));
        Assert.Equal(["Swamp"], Traits(game, forest).Subtypes);
        Assert.Equal([Color.Black], TapsFor(game, forest));

        game.Emit(new Attached(seas, forest));

        Assert.Equal(["Island"], Traits(game, forest).Subtypes);
        Assert.Equal([Color.Blue], TapsFor(game, forest));
    }

    [Fact]
    public void AnAuraAttachedAfterALastingTypeChangeOverridesIt()
    {
        // A static and an effect for a while go by their timestamps too: "target land becomes a swamp until end of turn"
        // that began before Spreading Seas was attached is overridden by it, and one that began after overrides it.
        var game = Started();
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var seas = Put(game, Cards.Named("Spreading Seas"), 0);
        var swamp = new TypeChange(Subtypes: ["Swamp"]);
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(forest, 0, 0, [], game.State.Turn, TypeChange: swamp)));
        game.Emit(new Attached(seas, forest));
        Assert.Equal(["Island"], Traits(game, forest).Subtypes);

        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(forest, 0, 0, [], game.State.Turn, TypeChange: swamp)));

        Assert.Equal(["Swamp"], Traits(game, forest).Subtypes);
    }

    [Fact]
    public void HumilityTakesWhatAnOlderEffectGaveButNotWhatANewerOneGives()
    {
        // "All creatures lose all abilities …" in layer 6, in timestamp order with what gives abilities.
        var game = Started();
        var older = Put(game, Bear("Older"), 0);
        var angel = Put(game, Cards.Named("Serra Angel"), 0);
        ForTheTurn(game, older, keywords: ["Flying"]);
        Put(game, Cards.Named("Humility"), 0);
        var newer = Put(game, Bear("Newer"), 0);
        ForTheTurn(game, newer, keywords: ["Flying"]);

        Assert.False(Traits(game, older).HasKeyword("Flying"));
        Assert.False(Traits(game, angel).HasKeyword("Flying"));
        Assert.True(Traits(game, newer).HasKeyword("Flying"));
        Assert.Equal(1, Traits(game, newer).Power);
    }

    [Fact]
    public void TurnToFrogAgainstAnAnthemGoesByWhichBeganLater()
    {
        // "Creatures you control have flying" from an enchantment that was there first is taken by "loses all abilities
        // until end of turn"; from one that enters after, it's given again.
        var game = Started();
        var levitation = Put(game, Cards.Named("Levitation"), 0);
        var bear = Put(game, Bear(), 0);
        Assert.True(Traits(game, bear).HasKeyword("Flying"));
        ForTheTurn(game, bear, losesAbilities: true);
        Assert.False(Traits(game, bear).HasKeyword("Flying"));

        game.MoveToZone(levitation, Zone.Graveyard);
        game.MoveToZone(levitation, Zone.Battlefield, P0);

        Assert.True(Traits(game, bear).HasKeyword("Flying"));
    }

    [Fact]
    public void ACreatureThatLostItsAbilitiesNoLongerPumpsOthers()
    {
        // Under Humility, "other creatures you control get +1/+1" is an ability the marshal no longer has.
        var game = Started();
        var marshal = Put(game, Cards.Named("Benalish Marshal"), 0);
        var bear = Put(game, Bear(), 0);
        Assert.Equal(3, Traits(game, bear).Power);
        ForTheTurn(game, marshal, losesAbilities: true);
        Assert.Equal(2, Traits(game, bear).Power);
        game.Emit(new TemporaryEffectEnded(game.State.Temporary.Single(x => x.Target == marshal)));
        Assert.Equal(3, Traits(game, bear).Power);

        Put(game, Cards.Named("Humility"), 0);

        // 1/1 from Humility, and no pump from the marshal.
        Assert.Equal(1, Traits(game, bear).Power);
        Assert.Equal(1, Traits(game, marshal).Power);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGrantedKeywordsAbilityGoesWithTheKeywordInTimestampOrder(bool lossFirst)
    {
        // "Enchanted creature gets +1/+1 and has flanking", "target creature gains flanking until end of turn": the flanking
        // trigger comes with the keyword, so "loses all abilities" after them takes both, and before them takes neither.
        static bool Flanks(Game game, ObjectId id) =>
            Traits(game, id).HasKeyword("Flanking") && Characteristics.AbilitiesOf(game.State, game.State.Object(id)).Any(x => x is TriggeredAbility { Trigger: CombatEncounterEvent });
        var game = Started();
        // (The banner's target is the first creature offered.)
        var banner = Put(game, Bear("Banner"), 0);
        var aura = Put(game, Bear("Aura"), 0);
        if (lossFirst)
        {
            ForTheTurn(game, aura, losesAbilities: true);
            ForTheTurn(game, banner, losesAbilities: true);
        }
        Put(game, Cards.Named("Agility"), 0);
        game.Emit(new Attached(game.State.Battlefield.Single(x => x.Card.Name == "Agility").Id, aura));
        var jabari = Put(game, Cards.Named("Jabari's Banner"), 0);
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == jabari), P0);
        game.ResolveStack();
        if (!lossFirst)
        {
            ForTheTurn(game, aura, losesAbilities: true);
            ForTheTurn(game, banner, losesAbilities: true);
        }

        Assert.Equal(lossFirst, Flanks(game, aura));
        Assert.Equal(lossFirst, Flanks(game, banner));
    }

    [Fact]
    public void AKeywordCounterPutAfterALossGivesItsKeywordAndOneBeforeDoesnt()
    {
        // A keyword counter gives its keyword from when it was put on (613.7): a flying counter from before "loses all
        // abilities" is taken with the rest; a first strike counter put after is had.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        game.Emit(new CountersChanged(bear, "flying", 1));
        Assert.True(Traits(game, bear).HasKeyword("Flying"));

        ForTheTurn(game, bear, losesAbilities: true);
        game.Emit(new CountersChanged(bear, "first strike", 1));

        Assert.False(Traits(game, bear).HasKeyword("Flying"));
        Assert.True(Traits(game, bear).HasKeyword("FirstStrike"));
        // Another flying counter is put later: flying again.
        game.Emit(new CountersChanged(bear, "flying", 1));
        Assert.True(Traits(game, bear).HasKeyword("Flying"));
    }

    // --- Losing a keyword for the turn -------------------------------------------------------------------------------

    [Fact]
    public void CanopyClawsTakesFlyingForTheTurn()
    {
        // "Target creature loses flying until end of turn": a keyword an effect for a while takes away; one given after
        // it is had again.
        var game = Started();
        var angel = Put(game, Cards.Named("Serra Angel"), 1);
        Flush(game);
        Put(game, Cards.Named("Canopy Claws"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => game.State.Object(x.Card).Card.Name == "Canopy Claws"), P0);
        game.ResolveStack();
        Assert.False(Traits(game, angel).HasKeyword("Flying"));
        Assert.True(Traits(game, angel).HasKeyword("Vigilance"));

        ForTheTurn(game, angel, keywords: ["Flying"]);
        Assert.True(Traits(game, angel).HasKeyword("Flying"));

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.True(Traits(game, angel).HasKeyword("Flying"));
    }

    [Fact]
    public void ShelkinBrownieTakesBandsWithOther()
    {
        // "{t}: target creature loses all 'bands with other' abilities until end of turn."
        var game = Started();
        var brownie = Put(game, Cards.Named("Shelkin Brownie"), 0);
        var bander = Put(game, Bear("Bander") with { Keywords = ["BandsWithOther", "Trample"] }, 1);
        Assert.True(Traits(game, bander).HasKeyword("BandsWithOther"));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == brownie), P0);
        game.ResolveStack();

        Assert.True(game.State.Object(brownie).Tapped);
        Assert.False(Traits(game, bander).HasKeyword("BandsWithOther"));
        Assert.True(Traits(game, bander).HasKeyword("Trample"));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.True(Traits(game, bander).HasKeyword("BandsWithOther"));
    }

    // --- Basic lands of the first chosen type are the second chosen type ---------------------------------------------

    [Fact]
    public void IllusionaryTerrainMakesBasicLandsOfTheFirstTypeTheSecond()
    {
        // "As this enchantment enters, choose two basic land types. Basic lands of the first chosen type are the second
        // chosen type": a basic forest is an island (and taps for {u}); a nonbasic forest and a plains aren't touched.
        var game = Started(new EagerAgent(true, null, "Forest", "Island"));
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var theirs = Put(game, Cards.Basic("Forest"), 1);
        var plains = Put(game, Cards.Basic("Plains"), 1);
        var arbor = Put(game, Cards.Named("Dryad Arbor"), 0);
        var terrain = Put(game, Cards.Named("Illusionary Terrain"), 0);
        Settle(game);

        Assert.Equal("Forest", game.State.Object(terrain).Chosen(Choices.FirstLandType));
        Assert.Equal("Island", game.State.Object(terrain).Chosen(Choices.SecondLandType));
        Assert.Equal(["Island"], Traits(game, forest).Subtypes);
        Assert.Equal([Color.Blue], TapsFor(game, forest));
        Assert.Equal(["Island"], Traits(game, theirs).Subtypes);
        Assert.Equal(["Plains"], Traits(game, plains).Subtypes);
        Assert.Contains("Forest", Traits(game, arbor).Subtypes);

        game.MoveToZone(terrain, Zone.Graveyard);
        Assert.Equal(["Forest"], Traits(game, forest).Subtypes);
    }

    [Fact]
    public void IllusionaryTerrainAppliesAfterTheTypeChangesItDependsOn()
    {
        // The terrain's reach depends on the types lands have (613.8): an older "enchanted land is a swamp" on a forest
        // leaves it a swamp, and a newer "enchanted land is an island" on a plains makes it an island the terrain then
        // makes a swamp (islands to swamps).
        var game = Started(new EagerAgent(true, null, "Forest", "Swamp", "Island", "Swamp"));
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var presence = Put(game, Cards.Named("Evil Presence"), 0);
        game.Emit(new Attached(presence, forest));
        Put(game, Cards.Named("Illusionary Terrain"), 0);
        Settle(game);
        var plains = Put(game, Cards.Basic("Plains"), 0);
        var otherForest = Put(game, Cards.Basic("Forest"), 0);
        Assert.Equal(["Swamp"], Traits(game, forest).Subtypes);
        Assert.Equal(["Swamp"], Traits(game, otherForest).Subtypes);

        Put(game, Cards.Named("Illusionary Terrain"), 0);
        Settle(game);
        var seas = Put(game, Cards.Named("Spreading Seas"), 0);
        game.Emit(new Attached(seas, plains));

        Assert.Equal(["Swamp"], Traits(game, plains).Subtypes);
        Assert.Equal([Color.Black], TapsFor(game, plains));
    }

    // --- Each planeswalker loses all abilities and is a creature ---------------------------------------------------

    [Fact]
    public void SparkRuptureMakesPlaneswalkersCreaturesSizedByLoyalty()
    {
        // "Each planeswalker with one or more loyalty counters on it loses all abilities and is a creature with power and
        // toughness each equal to the number of loyalty counters on it."
        var game = Started();
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);
        Assert.Equal(3, game.State.Object(jace).CountersOf("loyalty"));
        Assert.True(Activatable(game, jace));
        Assert.False(Traits(game, jace).IsCreature);

        var rupture = Put(game, Cards.Named("Spark Rupture"), 0);

        var traits = Traits(game, jace);
        Assert.True(traits.IsCreature);
        // (By its ruling it is no longer a planeswalker.)
        Assert.DoesNotContain("Planeswalker", traits.Types);
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
        Assert.False(Activatable(game, jace));

        // Damage to it is marked and takes no loyalty, as it is no planeswalker: 2 leave it, and 1 more kills it.
        game.DealDamage(null, TargetRef.Of(jace), 2, combat: false);
        Assert.Equal(3, game.State.Object(jace).CountersOf("loyalty"));
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Battlefield, Where(game, jace));
        game.DealDamage(null, TargetRef.Of(jace), 1, combat: false);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, Where(game, jace));
        Assert.Equal(Zone.Battlefield, Where(game, rupture));
    }

    [Fact]
    public void WithoutSparkRuptureAPlaneswalkerIsntACreature()
    {
        var game = Started();
        var rupture = Put(game, Cards.Named("Spark Rupture"), 0);
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);
        Assert.True(Traits(game, jace).IsCreature);

        game.MoveToZone(rupture, Zone.Graveyard);

        Assert.False(Traits(game, jace).IsCreature);
        Assert.True(Activatable(game, jace));
    }

    // --- It's a 1/1 spirit creature with flying in addition to its other types ------------------------------------

    [Fact]
    public void AbuelosAwakeningReturnsAnArtifactAsAFlyingSpirit()
    {
        // "Return target artifact or non-aura enchantment card from your graveyard to the battlefield with x additional
        // +1/+1 counters on it. It's a 1/1 spirit creature with flying in addition to its other types."
        var game = Started(new EagerAgent(true, 2));
        var relic = Put(game, Cards.Named("Darksteel Relic"), 0, Zone.Graveyard);
        Flush(game);
        var spell = Put(game, Cards.Named("Abuelo's Awakening"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.ResolveStack();

        Assert.Equal(Zone.Battlefield, Where(game, relic));
        var traits = Traits(game, relic);
        Assert.True(traits.IsCreature);
        Assert.Contains("Artifact", traits.Types);
        Assert.Contains("Spirit", traits.Subtypes);
        Assert.True(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("Indestructible"));
        Assert.Equal(2, game.State.Object(relic).CountersOf("+1/+1"));
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
        // It lasts: the next turn it's still a spirit.
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.True(Traits(game, relic).IsCreature);
    }

    [Theory]
    [InlineData("Glorious Anthem", true)]
    [InlineData("Darksteel Relic", true)]
    [InlineData("Pacifism", false)]
    public void AbuelosAwakeningTargetsAnArtifactOrANonAuraEnchantment(string card, bool offered)
    {
        var game = Started();
        Put(game, Cards.Named(card), 0, Zone.Graveyard);
        Flush(game);
        var spell = Put(game, Cards.Named("Abuelo's Awakening"), 0, Zone.Hand);

        Assert.Equal(offered, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }

    [Theory]
    [InlineData("Darksteel Relic", true)]
    [InlineData("Glorious Anthem", true)]
    [InlineData("Pacifism", false)]
    [InlineData("Grizzly Bears", false)]
    public void PuppetCraftingEnchantsAnArtifactOrANonAuraEnchantment(string card, bool enchants)
    {
        // Found on the way: "enchant artifact or non-aura enchantment" was read as an enchantment that's an artifact or
        // isn't an aura, so Puppet Crafting couldn't enchant an artifact.
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var target = Put(game, Cards.Named(card), 1);
        if (card == "Pacifism")
            game.Emit(new Attached(target, bear));
        Flush(game);
        var crafting = Put(game, Cards.Named("Puppet Crafting"), 0, Zone.Hand);

        Assert.Equal(enchants, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == crafting));
        if (!enchants)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == crafting), P0);
        game.ResolveStack();
        Assert.Equal(target, game.State.Object(crafting).AttachedTo);
        // (A Glorious Anthem made a creature is one of the creatures its controller controls: it pumps itself, 613.6.)
        Assert.Equal(card == "Glorious Anthem" ? (6, 6) : (5, 5), (Traits(game, target).Power, Traits(game, target).Toughness));
        Assert.Contains("Construct", Traits(game, target).Subtypes);
    }

    // --- A saga without chapter abilities -----------------------------------------------------------------------------

    [Fact]
    public void ASagaThatLostItsChapterAbilitiesIsntSacrificed()
    {
        // 714.4: only a saga with one or more chapter abilities is sacrificed for its lore counters.
        var game = Started();
        var kept = Put(game, Cards.Named("History of Benalia"), 0);
        var history = Put(game, Cards.Named("History of Benalia"), 0);
        Settle(game);
        ForTheTurn(game, kept, losesAbilities: true);
        game.Emit(new CountersChanged(kept, "lore", 3));
        game.Emit(new CountersChanged(history, "lore", 3));
        Settle(game);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, kept));
        Assert.Equal(Zone.Graveyard, Where(game, history));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Blood Sun", "Illusionary Terrain", "Spark Rupture", "Abuelo's Awakening", "Shelkin Brownie", "Puppet Crafting" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
