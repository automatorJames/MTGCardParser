using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty-nine: keywords a creature can't have or gain, permanents that can't be enchanted or
/// equipped, damage sent to another recipient, players barred from activating abilities, base power and toughness equal
/// to a mana value, "loses all other abilities", a number counted for the next sentence, and opponents with more life
/// or more creatures.
/// </summary>
public sealed class EngineRoundOneHundredFortyNineTests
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

    static CardDefinition Flyer => new("Hawk", ManaCost.Parse("{1}{W}"), [], ["Creature"], ["Bird"], 1, 1, null, [], ["Flying"], [Color.White]);

    static void Activate(Game game, ObjectId source, PlayerId player)
    {
        game.Take(game.LegalActions(player).OfType<ActivateAbility>().First(x => x.Source == source), player);
        Settle(game);
    }

    static bool CanActivate(Game game, ObjectId source, PlayerId player) => game.LegalActions(player).OfType<ActivateAbility>().Any(x => x.Source == source);

    [Fact]
    public void ArchetypeOfImaginationTakesFlyingFromOpponentsCreatures()
    {
        var game = Started();
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Flyer, 1);
        Assert.True(Traits(game, theirs).HasKeyword("Flying"));

        Put(game, Cards.Named("Archetype of Imagination"), 0);

        Assert.True(Traits(game, mine).HasKeyword("Flying"));
        Assert.False(Traits(game, theirs).HasKeyword("Flying"));
    }

    [Fact]
    public void TwoArchetypesLeaveNoCreatureWithFlying()
    {
        // Each gives its controller's creatures flying; each says the other's can't have or gain it.
        var game = Started();
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Flyer, 1);
        Put(game, Cards.Named("Archetype of Imagination"), 0);
        Put(game, Cards.Named("Archetype of Imagination"), 1);

        Assert.False(Traits(game, mine).HasKeyword("Flying"));
        Assert.False(Traits(game, theirs).HasKeyword("Flying"));
    }

    [Theory]
    [InlineData("Archetype of Aggression", "Trample")]
    [InlineData("Archetype of Courage", "FirstStrike")]
    [InlineData("Archetype of Endurance", "Hexproof")]
    [InlineData("Archetype of Finality", "Deathtouch")]
    public void TheOtherArchetypesTakeTheirKeyword(string name, string keyword)
    {
        var game = Started();
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, new CardDefinition("Champion", ManaCost.Parse("{2}{G}"), [], ["Creature"], ["Elf"], 3, 3, null, [], [keyword], [Color.Green]), 1);
        Put(game, Cards.Named(name), 0);

        Assert.True(Traits(game, mine).HasKeyword(keyword));
        Assert.False(Traits(game, theirs).HasKeyword(keyword));
    }

    [Fact]
    public void GoblinBrawlerCantBeEquipped()
    {
        var game = Started();
        var brawler = Put(game, Cards.Named("Goblin Brawler"), 0);
        var bear = Put(game, Bear(), 0);
        var cleaver = Put(game, Cards.Named("Butcher's Cleaver"), 0, attachTo: brawler);
        Settle(game);
        Assert.Null(game.State.Object(cleaver).AttachedTo);

        game.Emit(new Attached(cleaver, bear));
        Settle(game);
        Assert.Equal(bear, game.State.Object(cleaver).AttachedTo);
    }

    [Fact]
    public void ConsecrateLandKeepsOtherAurasOffItsLand()
    {
        var game = Started();
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var consecrate = Put(game, Cards.Named("Consecrate Land"), 0, attachTo: forest);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, consecrate));
        Assert.True(Traits(game, forest).HasKeyword("Indestructible"));

        var other = Put(game, Cards.Named("Harmonious Emergence"), 0, attachTo: forest);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, other));
        Assert.Equal(Zone.Battlefield, Where(game, consecrate));
    }

    [Fact]
    public void AntiMagicAuraKeepsOtherAurasOffItsCreature()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var aura = Put(game, Cards.Named("Anti-Magic Aura"), 0, attachTo: bear);
        var other = Put(game, Cards.Named("Historian's Wisdom"), 0, attachTo: bear);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, aura));
        Assert.Equal(Zone.Graveyard, Where(game, other));
        Assert.Equal(2, Traits(game, bear).Power);
    }

    [Fact]
    public void BeaconOfDestinyTakesTheDamageItsControllerWouldBeDealt()
    {
        var game = Started();
        var beacon = Put(game, Cards.Named("Beacon of Destiny"), 0);
        var theirs = Put(game, Bear(), 1);

        Activate(game, beacon);
        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: false);

        Assert.Equal(20, Life(game, P0));
        Assert.Equal(2, game.State.Object(beacon).Damage);

        // Only the next time.
        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: false);
        Assert.Equal(18, Life(game, P0));
    }

    [Fact]
    public void ReflectDamageSendsTheDamageToTheSourcesController()
    {
        var game = Started();
        var theirs = Put(game, Bear(), 1);
        Flush(game);

        Cast(game, Cards.Named("Reflect Damage"));
        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: false);

        Assert.Equal(20, Life(game, P0));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void GeneralsRegaliaSendsTheDamageToACreatureYouControl()
    {
        var game = Started();
        var regalia = Put(game, Cards.Named("General's Regalia"), 0);
        var ox = Put(game, Ox, 0);
        var theirs = Put(game, Bear(), 1);
        Flush(game);

        Activate(game, regalia);
        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: false);

        Assert.Equal(20, Life(game, P0));
        Assert.Equal(2, game.State.Object(ox).Damage);
    }

    [Theory]
    [InlineData(15, true)]
    [InlineData(20, false)]
    public void KeeperOfTheFlameBurnsAnOpponentWithMoreLife(int life, bool allowed)
    {
        var game = Started();
        var keeper = Put(game, Cards.Named("Keeper of the Flame"), 0);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        Flush(game);

        if (CanActivate(game, keeper, P0))
            Activate(game, keeper);

        Assert.Equal(allowed ? 18 : 20, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KeeperOfTheBeastsMakesABeastAgainstMoreCreatures(bool outnumbered)
    {
        var game = Started();
        var keeper = Put(game, Cards.Named("Keeper of the Beasts"), 0);
        Put(game, Bear(), 1);
        if (outnumbered)
            Put(game, Bear(), 1);
        Flush(game);

        if (CanActivate(game, keeper, P0))
            Activate(game, keeper);

        Assert.Equal(outnumbered ? 1 : 0, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));
    }

    [Fact]
    public void KeeperOfTheLightGainsLifeAgainstMoreLife()
    {
        var game = Started();
        var keeper = Put(game, Cards.Named("Keeper of the Light"), 0);
        game.Emit(new LifeChanged(P0, -5, "test"));
        Flush(game);

        Activate(game, keeper);

        Assert.Equal(18, Life(game, P0));
    }

    [Fact]
    public void TouchOfTheEternalSetsLifeToThePermanentsYouControl()
    {
        var game = Started();
        Put(game, Cards.Named("Touch of the Eternal"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Bear(), 1);

        game.PlayTurn(P0);

        Assert.Equal(3, Life(game, P0));
    }

    [Fact]
    public void InvincibleHymnSetsLifeToTheCardsInYourLibrary()
    {
        var game = Started();
        Flush(game);
        Flush(game);

        Cast(game, Cards.Named("Invincible Hymn"));

        Assert.Equal(game.State.Player(P0).Library.Count, Life(game, P0));
        Assert.NotEqual(20, Life(game, P0));
    }

    [Fact]
    public void OpalescenceMakesOtherEnchantmentsCreaturesOfTheirManaValue()
    {
        var game = Started();
        var city = Put(game, Cards.Named("City of Solitude"), 1);
        var bear = Put(game, Bear(), 0);
        var aura = Put(game, Cards.Named("Historian's Wisdom"), 0, attachTo: bear);
        var opalescence = Put(game, Cards.Named("Opalescence"), 0);

        var traits = Traits(game, city);
        Assert.True(traits.IsCreature);
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
        Assert.False(Traits(game, opalescence).IsCreature);
        Assert.False(Traits(game, aura).IsCreature);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void StarfieldOfNyxNeedsFiveEnchantments(int enchantments, bool creatures)
    {
        var game = Started();
        Put(game, Cards.Named("Starfield of Nyx"), 0);
        var cities = Enumerable.Range(0, enchantments - 1).Select(_ => Put(game, Cards.Named("City of Solitude"), 0)).ToList();

        Assert.All(cities, x => Assert.Equal(creatures, Traits(game, x).IsCreature));
        if (creatures)
            Assert.Equal((3, 3), (Traits(game, cities[0]).Power, Traits(game, cities[0]).Toughness));
    }

    [Fact]
    public void ZurMakesAnEnchantmentACreatureOfItsManaValue()
    {
        var game = Started();
        var zur = Put(game, Cards.Named("Zur, Eternal Schemer"), 0);
        var city = Put(game, Cards.Named("City of Solitude"), 0);
        Flush(game);

        Activate(game, zur);

        var traits = Traits(game, city);
        Assert.True(traits.IsCreature);
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Deathtouch"));
    }

    [Fact]
    public void StasisFieldLeavesADefenderWithNoOtherAbilities()
    {
        var game = Started();
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0);
        Put(game, Cards.Named("Stasis Field"), 1, attachTo: elves);

        var traits = Traits(game, elves);
        Assert.Equal((0, 2), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Defender"));
        Assert.DoesNotContain(traits.Abilities, x => x is ActivatedAbility);
    }

    [Fact]
    public void SpiderManNoMoreLeavesACitizenWithDefender()
    {
        var game = Started();
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0);
        Put(game, Cards.Named("Spider-Man No More"), 1, attachTo: elves);

        var traits = Traits(game, elves);
        Assert.Equal((1, 1), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Defender"));
        Assert.Contains("Citizen", traits.Subtypes);
        Assert.DoesNotContain("Elf", traits.Subtypes);
        Assert.DoesNotContain(traits.Abilities, x => x is ActivatedAbility);
    }

    [Theory]
    [InlineData("Infectious Bloodlust", "Haste", 4, 3)]
    [InlineData("Iona's Blessing", "Vigilance", 4, 4)]
    [InlineData("Aether Web", "Reach", 3, 3)]
    [InlineData("Rope", "Reach", 3, 4)]
    public void AThreePartSentenceSpeaksOfTheCreatureThroughout(string name, string keyword, int power, int toughness)
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var attachment = Put(game, Cards.Named(name), 0, attachTo: bear);

        var traits = Traits(game, bear);
        Assert.Equal((power, toughness), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword(keyword));
        Assert.False(Traits(game, attachment).HasKeyword(keyword));
    }

    [Fact]
    public void InfectiousBloodlustMakesItsCreatureAttack()
    {
        var game = Started(new GreedyAgent(attacks: false), new EagerAgent(false));
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Infectious Bloodlust"), 0, attachTo: bear);

        game.PlayTurn(P0);

        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void RopeLetsOnlyOneCreatureBlock()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Rope"), 0, attachTo: bear);

        Assert.NotEmpty(Traits(game, bear).CombatRules);
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData("Grand Abolisher", false, false)]
    public void GrandAbolisherSilencesOpponentsInItsControllersTurn(string name, bool casts, bool activates)
    {
        var game = Started();
        if (name is not null)
            Put(game, Cards.Named(name), 0);
        Put(game, Bear(), 1);
        var elixir = Put(game, Cards.Named("Thousand-Year Elixir"), 1);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        Flush(game, 1);

        Assert.Equal(casts, CanCast(game, shock, P1));
        Assert.Equal(activates, CanActivate(game, elixir, P1));

        // In their own turn they may.
        NextTurn(game, P1);
        Flush(game, 1);
        Assert.True(CanCast(game, shock, P1));
        Assert.True(CanActivate(game, elixir, P1));
    }

    [Fact]
    public void HandToHandBarsInstantsAndAbilitiesDuringCombat()
    {
        var game = Started();
        Put(game, Cards.Named("Hand to Hand"), 1);
        Put(game, Bear(), 0);
        var elixir = Put(game, Cards.Named("Thousand-Year Elixir"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Flush(game);
        Assert.True(CanCast(game, shock));
        Assert.True(CanActivate(game, elixir, P0));

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Flush(game);

        Assert.False(CanCast(game, shock));
        Assert.False(CanActivate(game, elixir, P0));
        Assert.False(game.State.Object(forest).Tapped);
    }

    [Fact]
    public void AbeyanceSilencesItsTargetForTheTurn()
    {
        var game = Started();
        Put(game, Bear(), 1);
        var elixir = Put(game, Cards.Named("Thousand-Year Elixir"), 1);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        var cub = Put(game, Cub, 1, Zone.Hand);
        Flush(game);
        Flush(game, 1);
        Assert.True(CanCast(game, shock, P1));

        Cast(game, Cards.Named("Abeyance"));

        Assert.False(CanCast(game, shock, P1));
        Assert.False(CanActivate(game, elixir, P1));

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        NextTurn(game, P1);
        Flush(game, 1);
        Assert.True(CanCast(game, shock, P1));
        Assert.True(CanCast(game, cub, P1));
        Assert.True(CanActivate(game, elixir, P1));
    }

    [Fact]
    public void OverwhelmingSplendorBarsTheEnchantedPlayersAbilities()
    {
        var game = Started();
        Put(game, Bear(), 1);
        var elixir = Put(game, Cards.Named("Thousand-Year Elixir"), 1);
        var mine = Put(game, Cards.Named("Thousand-Year Elixir"), 0);
        Put(game, Bear(), 0);
        NextTurn(game, P1);
        Flush(game, 1);
        Assert.True(CanActivate(game, elixir, P1));

        var splendor = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(splendor, Cards.Named("Overwhelming Splendor"), P0, P0, Zone.Hand)));
        game.MoveToZone(splendor, Zone.Battlefield, P0, attachToPlayer: P1);

        Assert.False(CanActivate(game, elixir, P1));
        NextTurn(game, P0);
        Flush(game);
        Assert.True(CanActivate(game, mine, P0));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Archetype of Aggression", "Archetype of Courage", "Archetype of Endurance", "Archetype of Finality", "Archetype of Imagination", "Anti-Magic Aura", "Consecrate Land",
                     "Goblin Brawler", "Tetravus", "Beacon of Destiny", "General's Regalia", "Nova Pentacle", "Reflect Damage", "Shaman en-Kor", "Keeper of the Beasts", "Keeper of the Flame",
                     "Keeper of the Light", "Touch of the Eternal", "Invincible Hymn", "Opalescence", "Starfield of Nyx", "Zur, Eternal Schemer", "Stasis Field", "Spider-Man No More",
                     "Grand Abolisher", "Hand to Hand", "Abeyance", "Overwhelming Splendor", "Ashes of the Abhorrent", "Myrel, Shield of Argive",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
