using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty-nine: override batch 68 — creatures that attack only alone, returns to the
/// battlefield flipped and front face up, types that depend on counters, amounts counted for each object, and single
/// lines — and, found on the way, "with flying or reach" asking for both keywords and "without flying or islandwalk"
/// for the lack of either, and "abilities with {t} in their costs can't be activated" barring every ability.
/// </summary>
public sealed class EngineRoundOneHundredFiftyNineTests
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

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static CardDefinition Goblin => Cards.Vanilla("Goblin", "{R}", 1, 1);

    static bool Guards(Game game, ObjectId guarded, ObjectId from) =>
        Keywords.ProtectedFrom(game.State, game.State.Object(guarded), Traits(game, guarded), game.State.Object(from));

    /// <summary>A two-faced card on the battlefield with its other face up.</summary>
    static ObjectId Back(Game game, string name, int player = 0)
    {
        var id = Put(game, Cards.Named(name), player);
        game.Emit(new Transformed(id));
        return id;
    }

    /// <summary>Casts a card as its other half: a split card's second half, an adventure, a modal card's back face.</summary>
    static ObjectId CastBack(Game game, string name, Zone from = Zone.Hand)
    {
        var spell = Put(game, Cards.Named(name), 0, from);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell && (from != Zone.Hand || x.Alternative == Game.BackFaceCast)), P0);
        Settle(game);
        return spell;
    }

    /// <summary>Attacks with every creature it may, in the order they are offered; never blocks; records what was offered.</summary>
    sealed class CombatRecorder : IDecisionMaker
    {
        public ImmutableList<ObjectId> Attackers { get; private set; }

        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Legal { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers attackers:
                    Attackers = attackers.Candidates;
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseBlockers blockers:
                    Legal = blockers.LegalBlocks;
                    return new DecisionResponse(Blocks: []);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse(Blocks: []);
            }
        }
    }

    static Game Recorded(CombatRecorder first, CombatRecorder second) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first, second, 0);

    static ImmutableList<ObjectId> Attacked(Game game) => game.Log.OfType<AttackersDeclared>().LastOrDefault()?.Attackers ?? [];

    // --- Attacking alone -----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MasterOfCrueltiesAttacksOnlyAlone(bool namedFirst)
    {
        // "This creature can only attack alone": named first it goes by itself, otherwise it stays home.
        var game = Recorded(new CombatRecorder(), new CombatRecorder());
        var bear = namedFirst ? default : Put(game, Bear(), 0);
        var master = Put(game, Cards.Named("Master of Cruelties"), 0);
        if (namedFirst)
            bear = Put(game, Bear(), 0);

        game.PlayTurn(P0);

        Assert.Equal(namedFirst ? [master] : [bear], Attacked(game));
    }

    [Fact]
    public void MasterOfCrueltiesAttacksByItself()
    {
        var game = Recorded(new CombatRecorder(), new CombatRecorder());
        var master = Put(game, Cards.Named("Master of Cruelties"), 0);

        game.PlayTurn(P0);

        Assert.Equal([master], Attacked(game));
        // Unblocked, it sets the defending player's life to 1 and deals no damage.
        Assert.Equal(1, Life(game, P1));
    }

    [Fact]
    public void ErrantryPumpsAndIsolates()
    {
        // "Enchanted creature gets +3/+0 and can only attack alone."
        var game = Recorded(new CombatRecorder(), new CombatRecorder());
        var cub = Put(game, Cub, 0);
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Errantry"), 0, attachTo: bear);

        Assert.Equal(5, Traits(game, bear).Power);
        game.PlayTurn(P0);

        Assert.Equal([cub], Attacked(game));
    }

    // --- Returning to the battlefield ----------------------------------------------------------------------------------

    [Fact]
    public void HomuraReturnsFlipped()
    {
        // "When Homura dies, return it to the battlefield flipped."
        var game = Started();
        var homura = Put(game, Cards.Named("Homura, Human Ascendant // Homura's Essence"), 0);
        var bear = Put(game, Bear(), 0);

        game.Destroy(homura);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, homura));
        Assert.True(game.State.Object(homura).Transformed);
        Assert.False(Traits(game, homura).IsCreature);
        // Homura's Essence: creatures you control get +2/+2 and have flying.
        Assert.Equal(4, Traits(game, bear).Power);
        Assert.True(Traits(game, bear).HasKeyword("Flying"));
    }

    [Fact]
    public void GalianBeastReturnsTappedWithItsFrontFaceUp()
    {
        // "When Galian Beast dies, return it to the battlefield tapped (front face up)."
        var game = Started();
        var beast = Back(game, "Vincent Valentine // Galian Beast");
        Assert.True(Traits(game, beast).HasKeyword("Trample"));

        game.Destroy(beast);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, beast));
        Assert.True(game.State.Object(beast).Tapped);
        Assert.False(game.State.Object(beast).Transformed);
    }

    [Fact]
    public void BahamutsLastChapterDestroysAndComesBackAsDion()
    {
        // "III — Gigaflare — Destroy target permanent. Exile Bahamut, then return it to the battlefield (front face up)."
        var game = Started();
        var victim = Put(game, Ox, 1);
        var bahamut = Back(game, "Dion, Bahamut's Dominant // Bahamut, Warden of Light");
        game.Emit(new CountersChanged(bahamut, "lore", 2));
        Settle(game);

        game.Emit(new CountersChanged(bahamut, "lore", 1));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, victim));
        Assert.Equal(Zone.Battlefield, Where(game, bahamut));
        Assert.False(game.State.Object(bahamut).Transformed);
        Assert.Equal(0, game.State.Object(bahamut).CountersOf("lore"));
    }

    [Fact]
    public void EsperTerrasLastChapterAddsAllTenMana()
    {
        // "IV — Add {W}{W}, {U}{U}, {B}{B}, {R}{R}, and {G}{G}. Exile Esper Terra, then return it to the battlefield (front face up)."
        var game = Started();
        var terra = Back(game, "Terra, Magical Adept // Esper Terra");
        game.Emit(new CountersChanged(terra, "lore", 3));
        Settle(game);
        var before = Pool(game);

        game.Emit(new CountersChanged(terra, "lore", 1));
        Settle(game);

        Assert.Equal(before + 10, Pool(game));
        Assert.Equal(Zone.Battlefield, Where(game, terra));
        Assert.False(game.State.Object(terra).Transformed);
    }

    // --- Types that depend on counters ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void WarBalloonIsACreatureWithThreeFireCounters(int fire, bool creature)
    {
        var game = Started();
        var balloon = Put(game, Cards.Named("War Balloon"), 0);
        game.Emit(new CountersChanged(balloon, "fire", fire));

        Assert.Equal(creature, Traits(game, balloon).IsCreature);
        Assert.Contains("Artifact", Traits(game, balloon).Types);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void WeatherlightCompleatedIsAPhyrexianCreatureWithFourCounters(int counters, bool creature)
    {
        var game = Started();
        var ship = Put(game, Cards.Named("Weatherlight Compleated"), 0);
        game.Emit(new CountersChanged(ship, "phyresis", counters));

        Assert.Equal(creature, Traits(game, ship).IsCreature);
        Assert.Equal(creature, Traits(game, ship).Subtypes.Contains("Phyrexian"));
        Assert.Contains("Vehicle", Traits(game, ship).Subtypes);
    }

    [Fact]
    public void OneWithTheStarsMakesItsHostOnlyAnEnchantment()
    {
        // "Enchanted permanent is an enchantment and loses all other card types."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var stars = Put(game, Cards.Named("One with the Stars"), 0, attachTo: bear);
        Settle(game);

        Assert.Equal(["Enchantment"], Traits(game, bear).Types);
        Assert.False(Traits(game, bear).IsCreature);
        Assert.Equal(bear, game.State.Object(stars).AttachedTo);
    }

    // --- Counted for each object ---------------------------------------------------------------------------------------

    [Fact]
    public void LightFromWithinCountsEachCreaturesOwnWhiteSymbols()
    {
        // "Chroma — Each creature you control gets +1/+1 for each white mana symbol in its mana cost."
        var game = Started();
        var knight = Put(game, Cards.Vanilla("Knight", "{W}{W}", 2, 2), 0);
        var ox = Put(game, Ox, 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Cards.Vanilla("Knight", "{W}{W}", 2, 2), 1);
        Put(game, Cards.Named("Light from Within"), 0);

        Assert.Equal((4, 4), (Traits(game, knight).Power, Traits(game, knight).Toughness));
        Assert.Equal((5, 5), (Traits(game, ox).Power, Traits(game, ox).Toughness));
        Assert.Equal((2, 2), (Traits(game, bear).Power, Traits(game, bear).Toughness));
        Assert.Equal((2, 2), (Traits(game, theirs).Power, Traits(game, theirs).Toughness));
    }

    [Fact]
    public void MoraugCountsEachCreaturesAttacksThisTurn()
    {
        // "Each creature you control gets +1/+0 for each time it has attacked this turn."
        var game = Started();
        var moraug = Put(game, Cards.Named("Moraug, Fury of Akoum"), 0);
        var bear = Put(game, Bear(), 0);
        var idle = Put(game, Cub, 0);
        var own = Traits(game, moraug).Power;

        game.Emit(new AttackersDeclared(P0, [bear]));
        Assert.Equal((3, 2), (Traits(game, bear).Power, Traits(game, bear).Toughness));
        game.Emit(new AttackersDeclared(P0, [bear, moraug]));

        Assert.Equal(4, Traits(game, bear).Power);
        Assert.Equal(own + 1, Traits(game, moraug).Power);
        Assert.Equal(1, Traits(game, idle).Power);

        NextTurn(game, P1);
        Assert.Equal(2, Traits(game, bear).Power);
    }

    [Theory]
    [InlineData(6, 6, 0)]
    [InlineData(7, 0, 2)]
    [InlineData(7, 9, 4)]
    public void MastersCouncillorsCountFullGraveyards(int mine, int theirs, int bonus)
    {
        // "This creature gets +2/+0 for each graveyard with seven or more cards in it."
        var game = Started();
        var councillors = Put(game, Cards.Named("Master's Councillors"), 0);
        var own = Traits(game, councillors).Power;
        for (var i = 0; i < mine; i++)
            Put(game, Cub, 0, Zone.Graveyard);
        for (var i = 0; i < theirs; i++)
            Put(game, Cub, 1, Zone.Graveyard);

        Assert.Equal(own + bonus, Traits(game, councillors).Power);
    }

    [Fact]
    public void DiligentZookeeperCountsEachCreaturesTypes()
    {
        // "Each non-Human creature you control gets +1/+1 for each of its creature types, to a maximum of 10."
        var game = Started();
        Put(game, Cards.Named("Diligent Zookeeper"), 0);
        var hound = Put(game, Bear("Hound", "Dog", "Cat"), 0);
        var beast = Put(game, Bear("Beast", "Beast"), 0);
        var guard = Put(game, Bear("Guard", "Human", "Soldier"), 0);
        var theirs = Put(game, Bear("Theirs", "Dog"), 1);
        var many = Put(game, Bear("Many", "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L"), 0);

        Assert.Equal((4, 4), (Traits(game, hound).Power, Traits(game, hound).Toughness));
        Assert.Equal(3, Traits(game, beast).Power);
        Assert.Equal(2, Traits(game, guard).Power);
        Assert.Equal(2, Traits(game, theirs).Power);
        Assert.Equal(12, Traits(game, many).Power);
    }

    [Fact]
    public void WerewolfOfAncientHungerCountsEveryHand()
    {
        // "Werewolf of Ancient Hunger's power and toughness are each equal to the total number of cards in all players' hands."
        var game = Started();
        var werewolf = Back(game, "Sage of Ancient Lore // Werewolf of Ancient Hunger");
        for (var i = 0; i < 2; i++)
            Put(game, Cub, 0, Zone.Hand);
        for (var i = 0; i < 3; i++)
            Put(game, Cub, 1, Zone.Hand);
        var cards = Hand(game, P0) + Hand(game, P1);

        Assert.True(cards >= 5);
        Assert.Equal((cards, cards), (Traits(game, werewolf).Power, Traits(game, werewolf).Toughness));
    }

    // --- Protection ----------------------------------------------------------------------------------------------------

    [Fact]
    public void EmptyShrineKannushiIsGuardedFromItsControllersColors()
    {
        // "This creature has protection from each color among permanents you control."
        var game = Started();
        var kannushi = Put(game, Cards.Named("Empty-Shrine Kannushi"), 0);
        var red = Put(game, Goblin, 1);
        var white = Put(game, Ox, 1);
        var green = Put(game, Bear(), 1);

        Assert.True(Guards(game, kannushi, white));
        Assert.False(Guards(game, kannushi, red));
        Put(game, Goblin, 0);
        Assert.True(Guards(game, kannushi, red));
        Assert.False(Guards(game, kannushi, green));
    }

    [Theory]
    [InlineData("Odd", true, false)]
    [InlineData("Even", false, true)]
    public void LavabrinkVenturerIsGuardedFromTheChosenParity(string chosen, bool fromThree, bool fromFour)
    {
        // "As this creature enters, choose odd or even. This creature has protection from each mana value of the chosen quality."
        var game = Started();
        var venturer = Put(game, Cards.Named("Lavabrink Venturer"), 0);
        game.Emit(new ChoiceRecorded(venturer, "OddOrEven", chosen));
        var three = Put(game, Courser, 1);
        var four = Put(game, Ox, 1);

        Assert.Equal(fromThree, Guards(game, venturer, three));
        Assert.Equal(fromFour, Guards(game, venturer, four));
    }

    // --- Triggers ------------------------------------------------------------------------------------------------------

    [Fact]
    public void MultanisPresenceDrawsWhenYourSpellIsCountered()
    {
        // "Whenever a spell you've cast is countered, draw a card."
        var game = Started();
        Put(game, Cards.Named("Multani's Presence"), 0);
        Put(game, Cards.Named("Nullstone Gargoyle"), 1);
        Flush(game);
        var hand = Hand(game, P0);

        // The Gargoyle counters the first noncreature spell of the turn; the second resolves.
        Cast(game, Cards.Named("Lightning Bolt"));
        Assert.Equal(hand + 1, Hand(game, P0));
        Cast(game, Cards.Named("Lightning Bolt"));
        Assert.Equal(hand + 1, Hand(game, P0));
    }

    [Fact]
    public void AangAndLaPutCountersOnTappedCreatures()
    {
        // "Whenever Aang and La attack, put a +1/+1 counter on each tapped creature you control."
        var game = Started();
        var aang = Back(game, "Aang, Swift Savior // Aang and La, Ocean's Fury");
        var tapped = Put(game, Bear(), 0);
        var ready = Put(game, Cub, 0);
        var theirs = Put(game, Bear(), 1);
        game.Emit(new Tapped(tapped));
        game.Emit(new Tapped(theirs));

        game.Emit(new AttackersDeclared(P0, [aang]));
        Settle(game);

        Assert.Equal(1, game.State.Object(tapped).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(ready).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(theirs).CountersOf("+1/+1"));
    }

    [Fact]
    public void BlightsowerThallidMakesASaprolingTransformingAndDying()
    {
        // "When this creature transforms into Blightsower Thallid or dies, create a 1/1 green Phyrexian Saproling creature token."
        var game = Started();
        int Saprolings() => game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Saproling"));
        var thallid = Put(game, Cards.Named("Blightreaper Thallid // Blightsower Thallid"), 0);

        game.Emit(new Transformed(thallid));
        Settle(game);
        Assert.Equal(1, Saprolings());

        game.Destroy(thallid);
        Settle(game);
        Assert.Equal(2, Saprolings());
    }

    [Fact]
    public void ConduitOfEmrakulAddsTwoColorlessInTheNextMainPhase()
    {
        // "Whenever this creature attacks, add {C}{C} at the beginning of your next main phase this turn."
        var game = Started();
        var conduit = Back(game, "Conduit of Storms // Conduit of Emrakul");

        game.Emit(new AttackersDeclared(P0, [conduit]));
        Settle(game);
        Assert.Equal(0, Pool(game));
        game.Emit(new StepBegan(Step.Main2, P0));
        Settle(game);

        Assert.Equal(2, Pool(game));
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void MadDogIsSacrificedIfItStayedHome(bool attacked, bool arrivedThisTurn, bool sacrificed)
    {
        // "At the beginning of your end step, if this creature didn't attack or come under your control this turn, sacrifice it."
        var game = Started();
        var dog = Put(game, Cards.Named("Mad Dog"), 0);
        if (!arrivedThisTurn)
        {
            NextTurn(game, P1);
            NextTurn(game, P0);
        }
        if (attacked)
            game.Emit(new AttackersDeclared(P0, [dog]));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(sacrificed ? Zone.Graveyard : Zone.Battlefield, Where(game, dog));
    }

    [Fact]
    public void FblthpDrawsOneCastFromHand()
    {
        // "When Fblthp enters, draw a card. If it entered from your library or was cast from your library, draw two cards instead."
        var game = Started();
        Flush(game);
        var hand = Hand(game, P0);

        Cast(game, Cards.Named("Fblthp, the Lost"));

        Assert.Equal(hand + 1, Hand(game, P0));
    }

    [Fact]
    public void FblthpDrawsTwoEnteringFromTheLibrary()
    {
        var game = Started();
        var fblthp = Put(game, Cards.Named("Fblthp, the Lost"), 0, Zone.Library);
        var hand = Hand(game, P0);

        game.MoveToZone(fblthp, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(hand + 2, Hand(game, P0));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    [InlineData(5, 0)]
    public void StabwhiskerBleedsAnOpponentShortOfThreeCards(int cards, int lost)
    {
        // "At the beginning of each opponent's upkeep, that player loses 1 life for each card fewer than three in their hand."
        var game = Started();
        Back(game, "Nezumi Shortfang // Stabwhisker the Odious");
        for (var i = 0; i < cards; i++)
            Put(game, Cub, 1, Zone.Hand);
        Assert.Equal(cards, Hand(game, P1));
        var (mine, theirs) = (Life(game, P0), Life(game, P1));

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        // Its controller's own upkeep is no opponent's.
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(theirs - lost, Life(game, P1));
        Assert.Equal(mine, Life(game, P0));
    }

    // --- Activated abilities and spells --------------------------------------------------------------------------------

    [Fact]
    public void DeadlyDancerPumpsItselfAndAnother()
    {
        // "{R}{R}: This creature and another target creature each get +1/+0 until end of turn."
        var game = Started();
        var dancer = Back(game, "Alluring Suitor // Deadly Dancer");
        var other = Put(game, Bear(), 1);
        var own = Traits(game, dancer).Power;
        Mana(game, "{R}{R}");

        Activate(game, dancer);

        Assert.Equal(own + 1, Traits(game, dancer).Power);
        Assert.Equal((3, 2), (Traits(game, other).Power, Traits(game, other).Toughness));
    }

    [Fact]
    public void HenrikaPumpsCreaturesWithAnyOfThreeKeywords()
    {
        // "{1}{B}{B}: Each creature you control with flying, deathtouch, and/or lifelink gets +1/+0 until end of turn."
        var game = Started();
        var henrika = Back(game, "Henrika Domnathi // Henrika, Infernal Seer");
        var crow = Put(game, Cards.Named("Storm Crow"), 0);
        var rats = Put(game, Cards.Named("Typhoid Rats"), 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Cards.Named("Storm Crow"), 1);
        var (own, crows, ratty) = (Traits(game, henrika).Power, Traits(game, crow).Power, Traits(game, rats).Power);
        Mana(game, "{1}{B}{B}");

        Activate(game, henrika);

        Assert.Equal(own + 1, Traits(game, henrika).Power);
        Assert.Equal(crows + 1, Traits(game, crow).Power);
        Assert.Equal(ratty + 1, Traits(game, rats).Power);
        Assert.Equal(2, Traits(game, bear).Power);
        Assert.Equal(crows, Traits(game, theirs).Power);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void WhipkeeperDealsTheDamageAlreadyDealtThisTurn(int already)
    {
        // "{T}: This creature deals damage to target creature equal to the damage already dealt to it this turn."
        var game = Started();
        var keeper = Put(game, Cards.Named("Whipkeeper"), 0);
        var victim = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 9), 1);
        var goblin = Put(game, Goblin, 0);
        if (already > 0)
            game.DealDamage(goblin, TargetRef.Of(victim), already, combat: false);

        Activate(game, keeper);

        Assert.Equal(already * 2, game.State.Object(victim).Damage);
    }

    [Fact]
    public void ReversePolarityGivesBackTwiceWhatArtifactsDealt()
    {
        // "You gain X life, where X is twice the damage dealt to you so far this turn by artifacts."
        var game = Started();
        var thopter = Put(game, Cards.Named("Ornithopter"), 1);
        var goblin = Put(game, Goblin, 1);
        game.DealDamage(thopter, TargetRef.Of(P0), 3, combat: false);
        game.DealDamage(goblin, TargetRef.Of(P0), 2, combat: false);
        game.DealDamage(thopter, TargetRef.Of(P1), 4, combat: false);
        Flush(game);
        var life = Life(game, P0);

        Cast(game, Cards.Named("Reverse Polarity"));

        Assert.Equal(life + 6, Life(game, P0));
    }

    [Theory]
    [InlineData(Step.Main1, true)]
    [InlineData(Step.DeclareBlockers, true)]
    [InlineData(Step.CombatDamage, false)]
    [InlineData(Step.Main2, false)]
    public void AngusMackenzieActsOnlyBeforeCombatDamage(Step step, bool allowed)
    {
        // "{G}{W}{U}, {T}: Prevent all combat damage that would be dealt this turn. Activate only before the combat damage step."
        var game = Started();
        var angus = Put(game, Cards.Named("Angus Mackenzie"), 0);
        game.Emit(new StepBegan(step, P0));
        Mana(game, "{G}{W}{U}");

        Assert.Equal(allowed, CanActivate(game, angus));
    }

    [Fact]
    public void KomaTapsAPermanentAndSilencesItsAbilities()
    {
        // "Sacrifice another Serpent: Choose one — • Tap target permanent. Its activated abilities can't be activated this turn."
        var game = Started();
        var koma = Put(game, Cards.Named("Koma, Cosmos Serpent"), 0);
        Put(game, Bear("Coil", "Serpent"), 0);
        var pyromancer = Put(game, Cards.Named("Prodigal Pyromancer"), 1);
        Assert.True(CanActivate(game, pyromancer, P1));

        Activate(game, koma);

        Assert.True(game.State.Object(pyromancer).Tapped);
        Assert.True(Traits(game, pyromancer).Cant("Activate"));
        NextTurn(game, P1);
        game.Emit(new Untapped(pyromancer));
        Assert.False(Traits(game, pyromancer).Cant("Activate"));
        Assert.True(CanActivate(game, pyromancer, P1));
    }

    [Fact]
    public void DustExilesAnyNumberOfCreaturesWithMinusCounters()
    {
        // "Exile any number of target creatures that have -1/-1 counters on them."
        var game = Started();
        var first = Put(game, Courser, 1);
        var second = Put(game, Ox, 1);
        var clean = Put(game, Bear(), 1);
        game.Emit(new CountersChanged(first, "-1/-1", 1));
        game.Emit(new CountersChanged(second, "-1/-1", 2));
        Flush(game);

        CastBack(game, "Grind // Dust", Zone.Graveyard);

        Assert.Equal(Zone.Exile, Where(game, first));
        Assert.Equal(Zone.Exile, Where(game, second));
        Assert.Equal(Zone.Battlefield, Where(game, clean));
    }

    [Fact]
    public void TifasFinalHeavenTriples()
    {
        // "• Final Heaven — {6}{G} — Triple target creature's power and toughness until end of turn."
        var game = Started(new EagerAgent(pick: 2));
        var courser = Put(game, Courser, 0);
        Flush(game);
        Flush(game);

        Cast(game, Cards.Named("Tifa's Limit Break"));

        Assert.Equal((9, 9), (Traits(game, courser).Power, Traits(game, courser).Toughness));
        NextTurn(game, P1);
        Assert.Equal(3, Traits(game, courser).Power);
    }

    [Fact]
    public void RevelInSilenceStopsSpellsAndLoyaltyAbilities()
    {
        // "Your opponents can't cast spells or activate planeswalkers' loyalty abilities this turn."
        var game = Started();
        var gideon = Put(game, Cards.Named("Gideon of the Trials"), 1);
        var pyromancer = Put(game, Cards.Named("Prodigal Pyromancer"), 1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        NextTurn(game, P1);
        Flush(game, 1);
        Flush(game);
        Assert.True(CanCast(game, bolt, P1));
        Assert.True(CanActivate(game, gideon, P1));

        CastBack(game, "Flamescroll Celebrant // Revel in Silence");

        Flush(game, 1);
        Assert.False(CanCast(game, bolt, P1));
        Assert.False(CanActivate(game, gideon, P1));
        // Other permanents' abilities are theirs to use.
        Assert.True(CanActivate(game, pyromancer, P1));
    }

    [Fact]
    public void SeekThrillsKeepsTheMilledCardsWithAnAdventure()
    {
        // "Mill seven cards. Then put all cards that have an Adventure from among the milled cards into your hand."
        var game = Started();
        var first = Put(game, Cards.Named("Beluna Grandsquall // Seek Thrills"), 0, Zone.Library);
        var plain = Put(game, Cub, 0, Zone.Library);
        var second = Put(game, Cards.Named("Beluna Grandsquall // Seek Thrills"), 0, Zone.Library);
        Flush(game);
        var graveyard = game.State.Player(P0).Graveyard.Count;

        CastBack(game, "Beluna Grandsquall // Seek Thrills");

        Assert.Equal(Zone.Hand, Where(game, first));
        Assert.Equal(Zone.Hand, Where(game, second));
        Assert.Equal(Zone.Graveyard, Where(game, plain));
        Assert.Equal(graveyard + 5, game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void BustlePumpsAndTurnsACreatureFaceUp()
    {
        // "Creatures you control get +2/+2 and gain trample until end of turn. You may turn a creature you control face up."
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var hidden = Put(game, Courser, 0);
        game.Emit(new TurnedFace(hidden, FaceDown: true));
        Assert.True(game.State.Object(hidden).FaceDown);
        Flush(game);

        CastBack(game, "Hustle // Bustle");

        Assert.Equal((4, 4), (Traits(game, bear).Power, Traits(game, bear).Toughness));
        Assert.True(Traits(game, bear).HasKeyword("Trample"));
        Assert.False(game.State.Object(hidden).FaceDown);
        Assert.Equal(5, Traits(game, hidden).Power);
    }

    [Fact]
    public void CrazedFirecatGetsACounterForEachFlipWon()
    {
        // "When this creature enters, flip a coin until you lose a flip. Put a +1/+1 counter on this creature for each flip you won."
        for (var seed = 0; seed < 6; seed++)
        {
            var game = Started();
            for (var i = 0; i < seed; i++)
                game.Rng.Next(2);
            Flush(game);
            Flush(game);

            var cat = Cast(game, Cards.Named("Crazed Firecat"));

            var flips = game.Log.OfType<MTGEngine.Core.ChoiceMade>().Where(x => x.Prompt == "flip").ToList();
            Assert.Single(flips, x => x.Choice == "lost");
            Assert.Equal("lost", flips[^1].Choice);
            Assert.Equal(flips.Count - 1, game.State.Object(cat).CountersOf("+1/+1"));
        }
    }

    // --- Standing rules ------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 3)]
    public void EnhancedSurveillanceLooksAtTwoMore(bool enhanced, int seen)
    {
        // "You may look at an additional two cards each time you surveil."
        var game = Started();
        if (enhanced)
            Put(game, Cards.Named("Enhanced Surveillance"), 0);
        // An opponent's doesn't help.
        Put(game, Cards.Named("Enhanced Surveillance"), 1);
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

        Interpreter.Execute(new KeywordAction([new KeywordInstance("Surveil", new Fixed(1))]), ctx);

        var looked = Assert.Single(game.Log.OfType<Scryed>());
        Assert.Equal(seen, looked.Top.Count + looked.Bottom.Count);
    }

    [Fact]
    public void KatabaticWindsGroundsFliersAndTheirTapAbilities()
    {
        // "Creatures with flying can't attack or block, and their activated abilities with {T} in their costs can't be activated."
        var game = Started();
        var faeries = Put(game, Cards.Named("Thornwind Faeries"), 0);
        var hatchling = Put(game, Cards.Named("Dragon Hatchling"), 0);
        var pyromancer = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        Mana(game, "{R}{R}");
        Assert.True(CanActivate(game, faeries));

        Put(game, Cards.Named("Katabatic Winds"), 1);

        Assert.False(CanActivate(game, faeries));
        Assert.True(CanActivate(game, hatchling));
        Assert.True(CanActivate(game, pyromancer));
        Assert.True(Traits(game, faeries).Cant("Attack"));
        Assert.True(Traits(game, hatchling).Cant("Block"));
        Assert.False(Traits(game, pyromancer).Cant("Attack"));
    }

    [Fact]
    public void SerraBestiaryBarsOnlyTapAbilities()
    {
        // "Enchanted creature can't attack or block, and its activated abilities with {T} in their costs can't be activated."
        var game = Started();
        var pyromancer = Put(game, Cards.Named("Prodigal Pyromancer"), 0);
        var hatchling = Put(game, Cards.Named("Dragon Hatchling"), 0);
        Mana(game, "{R}{R}");
        Assert.True(CanActivate(game, pyromancer));

        Put(game, Cards.Named("Serra Bestiary"), 0, attachTo: pyromancer);
        Put(game, Cards.Named("Serra Bestiary"), 0, attachTo: hatchling);

        Assert.False(CanActivate(game, pyromancer));
        Assert.True(CanActivate(game, hatchling));
        Assert.True(Traits(game, hatchling).Cant("Attack"));
    }

    [Fact]
    public void GitaxianSpellstalkerHasProwessTwice()
    {
        // "Trample, ward {2}, prowess, prowess (Each instance of prowess triggers separately.)"
        var game = Started();
        var stalker = Back(game, "Khenra Spellspear // Gitaxian Spellstalker");
        var own = (Traits(game, stalker).Power, Traits(game, stalker).Toughness);
        Assert.True(Traits(game, stalker).HasKeyword("Trample"));
        Flush(game);

        Cast(game, Cards.Named("Lightning Bolt"));

        Assert.Equal((own.Power + 2, own.Toughness + 2), (Traits(game, stalker).Power, Traits(game, stalker).Toughness));
    }

    [Fact]
    public void NissaSageAnimistCreatesAshaya()
    {
        // "−2: Create Ashaya, the Awoken World, a legendary 4/4 green Elemental creature token."
        var game = Started();
        var nissa = Back(game, "Nissa, Vastwood Seer // Nissa, Sage Animist");
        game.Emit(new CountersChanged(nissa, "loyalty", 3));
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == nissa), P0);
        Settle(game);

        var ashaya = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Equal((4, 4), (Traits(game, ashaya.Id).Power, Traits(game, ashaya.Id).Toughness));
        Assert.Contains("Elemental", Traits(game, ashaya.Id).Subtypes);
        Assert.Contains("Legendary", ashaya.Card.Supertypes);
        Assert.Equal(1, game.State.Object(nissa).CountersOf("loyalty"));
    }

    // --- Found on the way: uses this turn belong to one object and one face --------------------------------------------

    [Fact]
    public void AFlipWalkerMayUseItsLoyaltyTheTurnItTurnsOver()
    {
        // Nissa, Vastwood Seer's enters-the-battlefield ability is her first; exiled and returned transformed in the same
        // turn, her first loyalty ability was counted as already used.
        var game = Started();
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var nissa = Put(game, Cards.Named("Nissa, Vastwood Seer // Nissa, Sage Animist"), 0);
        Settle(game);
        Assert.False(game.State.Object(nissa).Transformed);

        Put(game, Cards.Basic("Forest"), 0);
        Settle(game);

        Assert.True(game.State.Object(nissa).Transformed);
        // As a planeswalker she enters with her back face's loyalty; with none she went straight to the graveyard.
        Assert.Equal(3, game.State.Object(nissa).CountersOf("loyalty"));
        Assert.True(CanActivate(game, nissa));
        // Once: a second loyalty ability the same turn is not hers to use.
        Activate(game, nissa);
        Assert.False(CanActivate(game, nissa));
    }

    [Fact]
    public void LoyaltyUsedCarriesAcrossATransformInPlace()
    {
        // A permanent activates a loyalty ability once a turn, whichever face it shows.
        var game = Started();
        var nissa = Back(game, "Nissa, Vastwood Seer // Nissa, Sage Animist");
        game.Emit(new CountersChanged(nissa, "loyalty", 3));
        Activate(game, nissa);
        Assert.False(CanActivate(game, nissa));

        game.Emit(new Transformed(nissa));
        game.Emit(new Transformed(nissa));

        Assert.True(game.State.Object(nissa).Transformed);
        Assert.False(CanActivate(game, nissa));
        NextTurn(game, P1);
        NextTurn(game, P0);
        Assert.True(CanActivate(game, nissa));
    }

    [Fact]
    public void JaceReturnsTransformedWithHisLoyalty()
    {
        // "{t}: draw a card, then discard a card. If there are five or more cards in your graveyard, exile Jace, then return him to the battlefield transformed under his owner's control."
        var game = Started();
        for (var i = 0; i < 5; i++)
            Put(game, Cub, 0, Zone.Graveyard);
        Put(game, Cub, 0, Zone.Library);
        var jace = Put(game, Cards.Named("Jace, Vryn's Prodigy // Jace, Telepath Unbound"), 0);

        Activate(game, jace);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, jace));
        Assert.True(game.State.Object(jace).Transformed);
        Assert.Equal(5, game.State.Object(jace).CountersOf("loyalty"));
    }

    // --- Found on the way: a spell's "can't lose the game this turn" ------------------------------------------------------

    [Fact]
    public void AngelsGraceKeepsYouInTheGameForTheTurn()
    {
        // "You can't lose the game this turn and your opponents can't win the game this turn.": a run-time skip the simulated games showed.
        var game = Started();
        Flush(game);
        Cast(game, Cards.Named("Angel's Grace"));

        game.Emit(new LifeChanged(P0, -30, "test"));
        Settle(game);
        Assert.False(game.State.Player(P0).Lost);

        NextTurn(game, P1);
        Settle(game);
        Assert.True(game.State.Player(P0).Lost);
    }

    // --- Found on the way: an ability granted for a time ----------------------------------------------------------------

    [Fact]
    public void RetractionHelixsAbilityEndsWithTheTurn()
    {
        // "Until end of turn, target creature gains '{t}: return target nonland permanent to its owner's hand.'": it was kept for good.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Flush(game);

        Cast(game, Cards.Named("Retraction Helix"));

        Assert.Contains(Traits(game, bear).Abilities, x => x is ActivatedAbility);
        NextTurn(game, P1);
        Assert.DoesNotContain(Traits(game, bear).Abilities, x => x is ActivatedAbility);
    }

    [Fact]
    public void SupernaturalStaminasTriggerEndsWithTheTurn()
    {
        // "Until end of turn, target creature gets +2/+0 and gains 'when this creature dies, return it to the battlefield tapped under its owner's control.'"
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Flush(game);
        Cast(game, Cards.Named("Supernatural Stamina"));
        Assert.Contains(Traits(game, bear).Abilities, x => x is TriggeredAbility);

        NextTurn(game, P1);
        game.Destroy(bear);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bear));
    }

    [Fact]
    public void QuicksmithSpysGrantEndsWhenYouLoseTheSpy()
    {
        // "Target artifact you control gains '{t}: draw a card' for as long as you control this creature."
        var game = Started();
        var thopter = Put(game, Cards.Named("Ornithopter"), 0);
        Put(game, Cub, 0, Zone.Library);
        Flush(game);
        var spy = Cast(game, Cards.Named("Quicksmith Spy"));
        Assert.Contains(Traits(game, thopter).Abilities, x => x is ActivatedAbility);

        NextTurn(game, P1);
        Assert.Contains(Traits(game, thopter).Abilities, x => x is ActivatedAbility);
        game.Destroy(spy);
        Settle(game);

        Assert.DoesNotContain(Traits(game, thopter).Abilities, x => x is ActivatedAbility);
    }

    // --- Found on the way: a keyword said beside a quoted ability -------------------------------------------------------

    [Fact]
    public void TakeFlightGivesFlyingBesideItsTrigger()
    {
        // "Enchanted creature gets +1/+0 and has flying and 'whenever this creature attacks, draw a card.'": the flying was dropped.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Take Flight"), 0, attachTo: bear);

        Assert.True(Traits(game, bear).HasKeyword("Flying"));
        Assert.Equal(3, Traits(game, bear).Power);
        Assert.Contains(Traits(game, bear).Abilities, x => x is TriggeredAbility);
    }

    [Fact]
    public void DraconicDestinyGivesBothKeywords()
    {
        // "Enchanted creature gets +1/+1 and has flying, haste, and '{1}: this creature gets +1/+0 until end of turn.'"
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Draconic Destiny"), 0, attachTo: bear);

        Assert.True(Traits(game, bear).HasKeyword("Flying"));
        Assert.True(Traits(game, bear).HasKeyword("Haste"));
    }

    [Fact]
    public void AvariceAmuletGivesVigilance()
    {
        // "Equipped creature gets +2/+0 and has vigilance and 'at the beginning of your upkeep, draw a card.'"
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Avarice Amulet"), 0, attachTo: bear);

        Assert.True(Traits(game, bear).HasKeyword("Vigilance"));
    }

    [Fact]
    public void HuntersProwessGivesTrampleForTheTurn()
    {
        // "Until end of turn, target creature gets +3/+3 and gains trample and 'whenever this creature deals combat damage to a player, draw that many cards.'"
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Flush(game);

        Cast(game, Cards.Named("Hunter's Prowess"));

        Assert.True(Traits(game, bear).HasKeyword("Trample"));
        Assert.Equal(5, Traits(game, bear).Power);
        NextTurn(game, P1);
        Assert.False(Traits(game, bear).HasKeyword("Trample"));
    }

    [Fact]
    public void HomurasEssenceGivesYourCreaturesFlying()
    {
        // "Creatures you control get +2/+2 and have flying and '{r}: this creature gets +1/+0 until end of turn.'"
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear(), 1);
        Back(game, "Homura, Human Ascendant // Homura's Essence");

        Assert.True(Traits(game, bear).HasKeyword("Flying"));
        Assert.Equal(4, Traits(game, bear).Power);
        Assert.False(Traits(game, theirs).HasKeyword("Flying"));
    }

    // --- Found on the way: several keywords in one description ---------------------------------------------------------

    [Fact]
    public void OrchardSpiritIsBlockedByFlyingOrReach()
    {
        // "This creature can't be blocked except by creatures with flying or reach": either, not both.
        var recorder = new CombatRecorder();
        var game = Recorded(new CombatRecorder(), recorder);
        var spirit = Put(game, Cards.Named("Orchard Spirit"), 0);
        var crow = Put(game, Cards.Named("Storm Crow"), 1);
        var spider = Put(game, Cards.Named("Giant Spider"), 1);
        var bear = Put(game, Bear(), 1);

        game.PlayTurn(P0);

        Assert.NotNull(recorder.Legal);
        Assert.Contains(recorder.Legal, x => x.Blocker == crow && x.Attacker == spirit);
        Assert.Contains(recorder.Legal, x => x.Blocker == spider && x.Attacker == spirit);
        Assert.DoesNotContain(recorder.Legal, x => x.Blocker == bear);
    }

    [Fact]
    public void MwonvuliBeastTrackerFindsACreatureWithAnyOfItsKeywords()
    {
        // "Search your library for a creature card with deathtouch, hexproof, reach, or trample and reveal it. Shuffle and put that card on top."
        var game = Started();
        var spider = Put(game, Cards.Named("Giant Spider"), 0, Zone.Library);
        for (var i = 0; i < 3; i++)
            Put(game, Cub, 0, Zone.Library);
        Flush(game);

        Cast(game, Cards.Named("Mwonvuli Beast Tracker"));

        Assert.Equal(spider, game.State.Player(P0).Library[0]);
    }

    [Fact]
    public void StormtideLeviathanLetsFliersAttack()
    {
        // "Creatures without flying or islandwalk can't attack": one that has either may.
        var game = Started();
        var leviathan = Put(game, Cards.Named("Stormtide Leviathan"), 0);
        var crow = Put(game, Cards.Named("Storm Crow"), 1);
        var bear = Put(game, Bear(), 1);

        Assert.False(Traits(game, crow).Cant("Attack"));
        Assert.False(Traits(game, leviathan).Cant("Attack"));
        Assert.True(Traits(game, bear).Cant("Attack"));
    }

    [Fact]
    public void GrandMasterOfFlowersCantStopAFirstStriker()
    {
        // "+1: Target creature without first strike, double strike, or vigilance can't attack or block until your next turn."
        var game = Started();
        var knight = Put(game, Cards.Named("Youthful Knight"), 1);
        var bear = Put(game, Bear(), 1);
        var master = Put(game, Cards.Named("Grand Master of Flowers"), 0);
        game.Emit(new CountersChanged(master, "loyalty", 3));

        Activate(game, master);

        Assert.True(Traits(game, bear).Cant("Attack"));
        Assert.False(Traits(game, knight).Cant("Attack"));
    }

    [Fact]
    public void TheRoundsCardsAreExecutable()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Aang, Swift Savior // Aang and La, Ocean's Fury", "Alluring Suitor // Deadly Dancer", "Angus Mackenzie", "Beluna Grandsquall // Seek Thrills",
                     "Blightreaper Thallid // Blightsower Thallid", "Conduit of Storms // Conduit of Emrakul", "Crazed Firecat", "Diligent Zookeeper",
                     "Dion, Bahamut's Dominant // Bahamut, Warden of Light", "Drill Too Deep", "Empty-Shrine Kannushi", "Enhanced Surveillance", "Errantry", "Fblthp, the Lost",
                     "Flamescroll Celebrant // Revel in Silence", "Grind // Dust", "Gwen Stacy // Ghost-Spider", "Henrika Domnathi // Henrika, Infernal Seer",
                     "Homura, Human Ascendant // Homura's Essence", "Hustle // Bustle", "Jill, Shiva's Dominant // Shiva, Warden of Ice", "Katabatic Winds",
                     "Khenra Spellspear // Gitaxian Spellstalker", "Koma, Cosmos Serpent", "Lavabrink Venturer", "Light from Within", "Mad Dog", "Master of Cruelties",
                     "Master's Councillors", "Moraug, Fury of Akoum", "Multani's Presence", "Nezumi Shortfang // Stabwhisker the Odious", "Nissa, Vastwood Seer // Nissa, Sage Animist",
                     "One with the Stars", "Reverse Polarity", "Sage of Ancient Lore // Werewolf of Ancient Hunger", "Terra, Magical Adept // Esper Terra", "Tifa's Limit Break",
                     "Vincent Valentine // Galian Beast", "War Balloon", "Weatherlight Compleated", "Whipkeeper", "Serra Bestiary",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
