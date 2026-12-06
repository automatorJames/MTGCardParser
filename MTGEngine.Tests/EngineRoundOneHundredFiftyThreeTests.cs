using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty-three: mana that may be spent only on equip abilities, on abilities of a source of
/// the chosen type or on cumulative upkeep; "if it isn't a mana ability" said of the ability a trigger names; "for each
/// color" as five targets; a half rounded by a later sentence; combat this turn with one of a kind; and a handful of
/// single phrases ("attached to a creature", "that damage", "you or a permanent you control", a planeswalker's loyalty,
/// an X bounded by the life gained, a phyrexian symbol in a mana cost).
/// </summary>
public sealed class EngineRoundOneHundredFiftyThreeTests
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

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static void Upkeep(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Upkeep, player));
        Settle(game);
    }

    static CardDefinition Goblin => Cards.Vanilla("Raider", "{R}", 1, 1, "Goblin");

    [Fact]
    public void FreyaCrescentsManaCastsEquipmentOnly()
    {
        // "{T}: Add {R}. Spend this mana only to cast an Equipment spell or activate an equip ability."
        var game = Started();
        Put(game, Cards.Named("Freya Crescent"), 0);
        var splitter = Put(game, Cards.Named("Bonesplitter"), 0, Zone.Hand);
        var goblin = Put(game, Goblin, 0, Zone.Hand);

        Assert.True(CanCast(game, splitter));
        Assert.False(CanCast(game, goblin));
    }

    [Fact]
    public void FreyaCrescentsManaPaysForEquipAndNoOtherAbility()
    {
        var game = Started();
        Put(game, Cards.Named("Freya Crescent"), 0);
        Put(game, Bear(), 0);
        var splitter = Put(game, Cards.Named("Bonesplitter"), 0);
        var rod = Put(game, Cards.Named("Rod of Ruin"), 0);

        Assert.True(CanActivate(game, splitter));

        // Rod of Ruin's {3}: two other mana and Freya's are not enough.
        game.Emit(new ManaAdded(P0, null, 2));
        Assert.False(CanActivate(game, rod));
        game.Emit(new ManaAdded(P0, null, 1));
        Assert.True(CanActivate(game, rod));
    }

    [Fact]
    public void RoninsManaIsForEquipmentToo()
    {
        // "Pay 2 life: Add two mana of any one color. Spend this mana only to cast Equipment spells or activate equip abilities."
        var game = Started();
        var ronin = Put(game, Cards.Named("Ronin, Shadow Stalker"), 0);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var crown = Put(game, Cards.Named("Hylda's Crown of Winter"), 0, Zone.Hand);
        var plate = Put(game, Cards.Named("Haunted Plate Mail"), 0, Zone.Hand);

        game.Take(new ActivateAbility(ronin, 0, "add mana"), P0);

        Assert.Equal(18, Life(game, P0));
        Assert.False(CanCast(game, bear));
        Assert.False(CanCast(game, crown));
        Assert.Equal(game.State.Object(plate).Card.ManaCost.ManaValue <= 2, CanCast(game, plate));
        Assert.Contains("Equipment", game.State.Object(plate).Card.Subtypes);
    }

    [Fact]
    public void SecludedCourtyardsColoredManaIsForCreaturesOfTheChosenType()
    {
        // "{T}: Add one mana of any color. Spend this mana only to cast a creature spell of the chosen type or activate
        // an ability of a creature source of the chosen type."
        var game = Started();
        var courtyard = Put(game, Cards.Named("Secluded Courtyard"), 0);
        var chosen = game.State.Object(courtyard).Chosen("CreatureType");
        Assert.NotNull(chosen);
        var kin = Put(game, Cards.Vanilla("Kin", "{G}", 1, 1, chosen), 0, Zone.Hand);
        var stranger = Put(game, Cub, 0, Zone.Hand);

        Assert.True(CanCast(game, kin));
        Assert.False(CanCast(game, stranger));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SecludedCourtyardsManaActivatesAbilitiesOfTheChosenType(bool ofTheType)
    {
        var game = Started();
        var courtyard = Put(game, Cards.Named("Secluded Courtyard"), 0);
        var chosen = game.State.Object(courtyard).Chosen("CreatureType");
        var dragon = Put(game, Cards.Named("Shivan Dragon") with { Subtypes = [ofTheType ? chosen : "Dragon"] }, 0);
        Assert.NotEqual("Dragon", chosen);

        Assert.Equal(ofTheType, CanActivate(game, dragon));
    }

    [Fact]
    public void EclipsedRealmsManaIsForTheChosenTypeWhateverTheSpell()
    {
        // "Spend this mana only to cast a spell of the chosen type or activate an ability of a source of the chosen type."
        var game = Started(new EagerAgent(pick: 4));
        Put(game, Cards.Named("Eclipsed Realms"), 0);
        var goblin = Put(game, Goblin, 0, Zone.Hand);
        var cub = Put(game, Cub, 0, Zone.Hand);
        var fiend = Put(game, Cards.Named("Goblin Fire Fiend"), 0);
        var dragon = Put(game, Cards.Named("Shivan Dragon"), 0);

        Assert.True(CanCast(game, goblin));
        Assert.False(CanCast(game, cub));
        Assert.True(CanActivate(game, fiend));
        Assert.False(CanActivate(game, dragon));
    }

    [Fact]
    public void AdarkarUnicornsManaPaysCumulativeUpkeepAndNothingElse()
    {
        // "{T}: Add {U} or {C}{U}. Spend this mana only to pay cumulative upkeep costs."
        var game = Started();
        Put(game, Cards.Named("Adarkar Unicorn"), 0);
        var snowfall = Put(game, Cards.Named("Snowfall"), 0);
        var sprite = Put(game, Cards.Vanilla("Sprite", "{U}", 1, 1), 0, Zone.Hand);
        Assert.False(CanCast(game, sprite));

        Upkeep(game, P0);

        Assert.Equal(1, game.State.Object(snowfall).CountersOf("age"));
        Assert.Equal(Zone.Battlefield, Where(game, snowfall));
    }

    [Fact]
    public void SnowfallIsSacrificedWithNothingToPayItsUpkeep()
    {
        var game = Started();
        var snowfall = Put(game, Cards.Named("Snowfall"), 0);

        Upkeep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, snowfall));
    }

    [Fact]
    public void SnowfallsExtraManaIsForCumulativeUpkeepOnly()
    {
        // "Whenever an Island is tapped for mana, its controller may add an additional {U}. … Spend this mana only to
        // pay cumulative upkeep costs."
        var game = Started();
        Put(game, Cards.Named("Snowfall"), 0);
        Lands(game, "Island", 1);
        var sprite = Cards.Vanilla("Sprite", "{U}", 1, 1);
        var second = Put(game, sprite, 0, Zone.Hand);

        Cast(game, sprite);

        // The Island's one more {U} is there, and casts nothing.
        var extra = Assert.Single(game.State.Player(P0).RestrictedList);
        Assert.Equal(Color.Blue, extra.Color);
        Assert.False(CanCast(game, second));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 19)]
    public void KurkeshCopiesAnArtifactsAbilityForRed(bool pay, int life)
    {
        // "Whenever you activate an ability of an artifact, if it isn't a mana ability, you may pay {R}. If you do, copy that ability."
        var game = Started(new EagerAgent(pay));
        Put(game, Cards.Named("Kurkesh, Onakke Ancient"), 0);
        var rod = Put(game, Cards.Named("Rod of Ruin"), 0);
        Flush(game);

        Activate(game, rod);

        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void KurkeshLeavesACreaturesAbilityAlone()
    {
        var game = Started();
        Put(game, Cards.Named("Kurkesh, Onakke Ancient"), 0);
        var pinger = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        Flush(game);

        Activate(game, pinger);

        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void RingsOfBrighthearthCopiesAnyAbilityForTwo()
    {
        var game = Started();
        Put(game, Cards.Named("Rings of Brighthearth"), 0);
        var pinger = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        game.Emit(new ManaAdded(P0, null, 2));

        Activate(game, pinger);

        Assert.Equal(18, Life(game, P1));
        Assert.Equal(0, Pool(game));
    }

    [Fact]
    public void RingsOfBrighthearthAsksNothingForAManaAbility()
    {
        var game = Started();
        Put(game, Cards.Named("Rings of Brighthearth"), 0);
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0);
        game.Emit(new ManaAdded(P0, null, 2));

        game.Take(new ActivateAbility(elves, 0, "add mana"), P0);
        Settle(game);

        Assert.Equal(3, Pool(game));
    }

    [Fact]
    public void NissasHorrorIsAsLargeAsHerLoyalty()
    {
        // "[+1]: Create an X/X green Phyrexian Horror creature token, where X is Nissa's loyalty."
        var game = Started();
        var nissa = Put(game, Cards.Named("Nissa, Ascended Animist"), 0);
        var loyalty = game.State.Object(nissa).CountersOf("loyalty");
        Assert.True(loyalty > 0);

        Activate(game, nissa);

        var horror = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Equal(loyalty + 1, Traits(game, horror.Id).Power);
        Assert.Equal(loyalty + 1, Traits(game, horror.Id).Toughness);
    }

    [Theory]
    [InlineData(20, 10)]
    [InlineData(19, 9)]
    public void PeerIntoTheAbyssRoundsBothHalvesUp(int life, int left)
    {
        // "Target player draws cards equal to half the number of cards in their library and loses half their life. Round up each time."
        var game = Started();
        game.ChangeLife(P1, life - 20, "test");
        if (game.State.Player(P1).Library.Count % 2 == 0)
            Put(game, Cub, 1, Zone.Library);
        var library = game.State.Player(P1).Library.Count;
        var hand = Hand(game, P1);
        Flush(game);

        Cast(game, Cards.Named("Peer into the Abyss"));

        Assert.Equal(1, library % 2);
        Assert.Equal(hand + (library + 1) / 2, Hand(game, P1));
        Assert.Equal(left, Life(game, P1));
    }

    [Fact]
    public void RoguesGalleryReturnsOneCreatureCardOfEachColor()
    {
        // "For each color, return up to one target creature card of that color from your graveyard to your hand."
        var game = Started();
        var white = Put(game, Ox, 0, Zone.Graveyard);
        var green = Put(game, Bear(), 0, Zone.Graveyard);
        var red = Put(game, Goblin, 0, Zone.Graveyard);
        var another = Put(game, Cards.Vanilla("Marauder", "{1}{R}", 2, 1), 0, Zone.Graveyard);
        var bolt = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Flush(game);

        Cast(game, Cards.Named("Rogues' Gallery"));

        Assert.Equal(Zone.Hand, Where(game, white));
        Assert.Equal(Zone.Hand, Where(game, green));
        Assert.Single(new[] { red, another }, x => Where(game, x) == Zone.Hand);
        Assert.Equal(Zone.Graveyard, Where(game, bolt));
    }

    [Fact]
    public void AllSunsDawnReturnsAnyCardOfEachColorAndIsExiled()
    {
        // "For each color, return up to one target card of that color from your graveyard to your hand. Exile All Suns' Dawn."
        var game = Started();
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        var bear = Put(game, Bear(), 0, Zone.Graveyard);
        var cub = Put(game, Cub, 0, Zone.Graveyard);
        Flush(game);

        var dawn = Cast(game, Cards.Named("All Suns' Dawn"));

        Assert.Equal(Zone.Hand, Where(game, shock));
        Assert.Single(new[] { bear, cub }, x => Where(game, x) == Zone.Hand);
        Assert.Equal(Zone.Exile, Where(game, dawn));
    }

    [Fact]
    public void SagesReverieCountsAurasOnCreatures()
    {
        // "When this Aura enters, draw a card for each Aura you control that's attached to a creature. Enchanted
        // creature gets +1/+1 for each Aura you control that's attached to a creature."
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var ox = Put(game, Ox, 0);
        Put(game, Cards.Named("Holy Strength"), 0, attachTo: ox);
        var forest = Lands(game, "Forest", 1)[0];
        Put(game, Cards.Named("Holy Strength") with { Name = "Blessed Soil" }, 0, attachTo: forest);
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Sage's Reverie"), 0, attachTo: bear);
        Settle(game);

        Assert.Equal(hand + 2, Hand(game, P0));
        Assert.Equal(4, Traits(game, bear).Power);
        Assert.Equal(4, Traits(game, bear).Toughness);
    }

    [Theory]
    [InlineData("{U}", true)]
    [InlineData("{G}", false)]
    public void SeaTrollRegeneratesOnlyAfterCombatWithABlueCreature(string cost, bool allowed)
    {
        // "{U}: Regenerate this creature. Activate only if this creature blocked or was blocked by a blue creature this turn."
        var game = Started();
        var troll = Put(game, Cards.Named("Sea Troll"), 0);
        var attacker = Put(game, Cards.Vanilla("Raider", cost, 2, 2), 1);
        Flush(game);
        Assert.False(CanActivate(game, troll));

        game.Emit(new AttackersDeclared(P1, [attacker]));
        game.Emit(new BlockersDeclared(P0, [(troll, attacker)]));

        Assert.Equal(allowed, CanActivate(game, troll));
    }

    [Fact]
    public void SeaTrollCountsBeingBlockedToo()
    {
        var game = Started();
        var troll = Put(game, Cards.Named("Sea Troll"), 0);
        var blocker = Put(game, Cards.Vanilla("Sprite", "{U}", 1, 1), 1);
        Flush(game);

        game.Emit(new AttackersDeclared(P0, [troll]));
        game.Emit(new BlockersDeclared(P1, [(blocker, troll)]));

        Assert.True(CanActivate(game, troll));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TimeToReflectExilesWhatFoughtAZombie(bool zombie)
    {
        // "Exile target creature that blocked or was blocked by a Zombie this turn."
        var game = Started();
        var mine = Put(game, zombie ? Bear("Ghoul", "Zombie") : Bear(), 0);
        var attacker = Put(game, Ox, 1);
        game.Emit(new AttackersDeclared(P1, [attacker]));
        game.Emit(new BlockersDeclared(P0, [(mine, attacker)]));
        var time = Put(game, Cards.Named("Time to Reflect"), 0, Zone.Hand);
        Flush(game);

        Assert.Equal(zombie, CanCast(game, time));
        if (!zombie)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == time), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, Where(game, attacker));
        Assert.Equal(Zone.Battlefield, Where(game, mine));
    }

    [Fact]
    public void CovertTechnicianPutsInAnArtifactNoLargerThanTheDamage()
    {
        // "Whenever this creature deals combat damage to a player, you may put an artifact card with mana value less
        // than or equal to that damage from your hand onto the battlefield."
        var game = Started();
        var technician = Put(game, Cards.Named("Covert Technician"), 0);
        var rod = Put(game, Cards.Named("Rod of Ruin"), 0, Zone.Hand);
        var splitter = Put(game, Cards.Named("Bonesplitter"), 0, Zone.Hand);

        game.DealDamage(technician, TargetRef.Of(P1), 2, combat: true);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, splitter));
        Assert.Equal(Zone.Hand, Where(game, rod));
    }

    [Fact]
    public void CovertTechnicianPutsInALargerArtifactForMoreDamage()
    {
        var game = Started();
        var technician = Put(game, Cards.Named("Covert Technician"), 0);
        var rod = Put(game, Cards.Named("Rod of Ruin"), 0, Zone.Hand);

        game.DealDamage(technician, TargetRef.Of(P1), 4, combat: true);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, rod));
    }

    [Fact]
    public void FlamebladeAngelAnswersDamageToYouOrYourPermanents()
    {
        // "Whenever a source an opponent controls deals damage to you or a permanent you control, you may have this
        // creature deal 1 damage to that source's controller."
        var game = Started();
        Put(game, Cards.Named("Flameblade Angel"), 0);
        var ox = Put(game, Ox, 0);
        var theirs = Put(game, Bear(), 1);

        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: false);
        Settle(game);
        Assert.Equal(19, Life(game, P1));

        game.DealDamage(theirs, TargetRef.Of(ox), 1, combat: false);
        Settle(game);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void FlamebladeAngelIgnoresYourOwnSourcesAndTheirPermanents()
    {
        var game = Started();
        Put(game, Cards.Named("Flameblade Angel"), 0);
        var ox = Put(game, Ox, 0);
        var theirs = Put(game, Bear(), 1);
        var other = Put(game, Courser, 1);

        game.DealDamage(ox, TargetRef.Of(P0), 1, combat: false);
        game.DealDamage(theirs, TargetRef.Of(other), 1, combat: false);
        game.DealDamage(theirs, TargetRef.Of(P1), 1, combat: false);
        Settle(game);

        Assert.Equal(19, Life(game, P1));
        Assert.Equal(19, Life(game, P0));
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 14)]
    public void HowlOfTheHordeCopiesTheNextSpellAndOnceMoreAfterAnAttack(bool attacked, int life)
    {
        // "When you next cast an instant or sorcery spell this turn, copy that spell. Raid — If you attacked this turn,
        // when you next cast an instant or sorcery spell this turn, copy that spell an additional time."
        var game = Started();
        var bear = Put(game, Bear(), 0);
        if (attacked)
            game.Emit(new AttackersDeclared(P0, [bear]));
        Flush(game);

        Cast(game, Cards.Named("Howl of the Horde"));
        Cast(game, Cards.Named("Shock"));

        Assert.Equal(life, Life(game, P1));

        // Only the next one.
        Flush(game);
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Theory]
    [InlineData(null, 3, 2)]
    [InlineData(1, 1, 4)]
    [InlineData(0, 0, 5)]
    public void WellOfLostDreamsDrawsForManaUpToTheLifeGained(int? number, int drawn, int left)
    {
        // "Whenever you gain life, you may pay {X}, where X is less than or equal to the amount of life you gained. If you do, draw X cards."
        var game = Started(new EagerAgent(number: number));
        Put(game, Cards.Named("Well of Lost Dreams"), 0);
        game.Emit(new ManaAdded(P0, null, 5));
        var hand = Hand(game, P0);

        game.ChangeLife(P0, 3, "test");
        Settle(game);

        Assert.Equal(hand + drawn, Hand(game, P0));
        Assert.Equal(left, Pool(game));
    }

    [Fact]
    public void RageExtractorAnswersAPhyrexianSpellWithItsManaValue()
    {
        // "Whenever you cast a spell with {H} in its mana cost, this artifact deals damage equal to that spell's mana value to any target."
        var game = Started();
        Put(game, Cards.Named("Rage Extractor"), 0);
        Flush(game);

        Cast(game, Cards.Named("Gut Shot"));
        Assert.Equal(18, Life(game, P1));

        Cast(game, Cards.Named("Shock"));
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData("Doublecast", 16)]
    [InlineData("Galvanic Iteration", 16)]
    [InlineData("Teach by Example", 16)]
    [InlineData("Dual Strike", 16)]
    [InlineData("Complete the Circuit", 14)]
    public void ASpellsNextCastTriggerCopiesTheNextSpell(string name, int life)
    {
        // "When you next cast an instant or sorcery spell this turn, copy that spell. You may choose new targets for the copy."
        var game = Started();
        Flush(game);
        Flush(game);

        Cast(game, Cards.Named(name));
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(life, Life(game, P1));

        Flush(game);
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void SwordOfWealthAndPowerCopiesOnlyAfterItsDamage()
    {
        // "Whenever equipped creature deals combat damage to a player, create a Treasure token. When you next cast an
        // instant or sorcery spell this turn, copy that spell."
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Sword of Wealth and Power"), 0, attachTo: bear);
        Flush(game);

        // No damage dealt yet: the sword has no trigger of its own for spells.
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(18, Life(game, P1));

        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: true);
        Settle(game);
        Assert.Equal(16, Life(game, P1));
        Assert.Single(game.State.Battlefield, x => x.IsToken);

        Cast(game, Cards.Named("Shock"));
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void EtherCopiesTheNextSpellAfterItsMana()
    {
        // "{T}, Exile this artifact: Add {U}. When you next cast an instant or sorcery spell this turn, copy that spell."
        var game = Started();
        var ether = Put(game, Cards.Named("Ether"), 0);
        Flush(game);
        var pool = Pool(game);

        game.Take(new ActivateAbility(ether, 0, "add mana"), P0);
        Settle(game);
        Assert.Equal(pool + 1, Pool(game));
        Assert.Equal(Zone.Exile, Where(game, ether));

        Cast(game, Cards.Named("Shock"));
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void IllusionistsBracersCopiesTheEquippedCreaturesAbility()
    {
        // "Whenever an ability of equipped creature is activated, if it isn't a mana ability, copy that ability."
        var game = Started();
        var pinger = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        var other = Put(game, Cards.Named("Prodigal Sorcerer"), 0);
        Put(game, Cards.Named("Illusionist's Bracers"), 0, attachTo: pinger);

        Activate(game, pinger);
        Assert.Equal(18, Life(game, P1));

        Activate(game, other);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void ErthaJoCopiesAnAbilityThatTargetsAPlayer()
    {
        // "Whenever you activate an ability that targets a creature or player, copy that ability. You may choose new targets for the copy."
        var game = Started();
        Put(game, Cards.Named("Ertha Jo, Frontier Mentor"), 0);
        var pinger = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        var rod = Put(game, Cards.Named("Mind Stone"), 0);
        Settle(game);
        Flush(game);

        Activate(game, pinger);
        Assert.Equal(18, Life(game, P1));

        // "{1}, {T}, Sacrifice this artifact: Draw a card" targets nothing.
        var hand = Hand(game, P0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == rod), P0);
        Settle(game);
        Assert.Equal(hand + 1, Hand(game, P0));
    }

    [Fact]
    public void ChandrasRegulatorCopiesALoyaltyAbilityForOne()
    {
        // "Whenever you activate a loyalty ability of a Chandra planeswalker, you may pay {1}. If you do, copy that ability."
        var game = Started();
        Put(game, Cards.Named("Chandra's Regulator"), 0);
        var chandra = Put(game, Cards.Named("Chandra, Torch of Defiance"), 0);
        game.Emit(new ManaAdded(P0, null, 1));

        // "[+1]: Exile the top card of your library. You may cast that card. …": done twice, for two cards.
        var library = game.State.Player(P0).Library.Count;
        Activate(game, chandra);

        Assert.Single(game.Log.OfType<SpellCopied>());
        Assert.Equal(library - 2, game.State.Player(P0).Library.Count);
        Assert.Equal(0, Pool(game));
    }
}
