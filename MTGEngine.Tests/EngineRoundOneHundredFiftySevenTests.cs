using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty-seven: override batch 66 — max speed and speed, Room doors unlocked and locked by
/// effects, crewing by toughness, permanents that can't be turned face up, tapped blockers, landwalk set aside,
/// triggers silenced for one side's permanents, and single lines.
/// </summary>
public sealed class EngineRoundOneHundredFiftySevenTests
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

    /// <summary>Attacks with whatever may, blocks with nothing, and keeps what it was offered.</summary>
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

    /// <summary>A Room on the battlefield with its first door unlocked and its second locked.</summary>
    static ObjectId Room(Game game)
    {
        var room = Put(game, Cards.Named("Derelict Attic // Widow's Walk"), 0, Zone.Hand);
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == room && x.Alternative == -1), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, room));
        Assert.False(Open(game, room));
        return room;
    }

    static bool Open(Game game, ObjectId room) => Game.FullyUnlocked(game.State.Object(room));

    [Theory]
    [InlineData(1, false)]
    [InlineData(4, true)]
    public void HazoretAttacksOnlyAtMaxSpeed(int speed, bool attacks)
    {
        // "Hazoret can't attack or block unless you have max speed."
        var recorder = new CombatRecorder();
        var game = Recorded(recorder, new CombatRecorder());
        var hazoret = Put(game, Cards.Named("Hazoret, Godseeker"), 0);
        var bear = Put(game, Bear(), 0);
        game.Emit(new SpeedChanged(P0, speed, game.State.Turn));

        game.PlayTurn(P0);

        Assert.NotNull(recorder.Attackers);
        Assert.Contains(bear, recorder.Attackers);
        Assert.Equal(attacks, recorder.Attackers.Contains(hazoret));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(4, true)]
    public void HazoretBlocksOnlyAtMaxSpeed(int speed, bool blocks)
    {
        var recorder = new CombatRecorder();
        var game = Recorded(new CombatRecorder(), recorder);
        var attacker = Put(game, Courser, 0);
        var hazoret = Put(game, Cards.Named("Hazoret, Godseeker"), 1);
        var bear = Put(game, Bear(), 1);
        game.Emit(new SpeedChanged(P1, speed, game.State.Turn));

        game.PlayTurn(P0);

        Assert.NotNull(recorder.Legal);
        Assert.Contains(recorder.Legal, x => x.Blocker == bear && x.Attacker == attacker);
        Assert.Equal(blocks, recorder.Legal.Any(x => x.Blocker == hazoret));
    }

    [Theory]
    [InlineData(4, 1, 0, 2)]
    [InlineData(1, 4, 2, 0)]
    [InlineData(2, 3, 2, 2)]
    public void OutpaceOblivionBurnsThePlayersShortOfMaxSpeed(int mine, int theirs, int iLose, int theyLose)
    {
        // "{2}, Sacrifice this enchantment: It deals 2 damage to each player who doesn't have max speed."
        var game = Started();
        var oblivion = Put(game, Cards.Named("Outpace Oblivion"), 0);
        Settle(game);
        game.Emit(new SpeedChanged(P0, mine, game.State.Turn));
        game.Emit(new SpeedChanged(P1, theirs, game.State.Turn));
        var (before, beforeTheirs) = (Life(game, P0), Life(game, P1));
        Mana(game, "{2}");

        Activate(game, oblivion);

        Assert.Equal(Zone.Graveyard, Where(game, oblivion));
        Assert.Equal(before - iLose, Life(game, P0));
        Assert.Equal(beforeTheirs - theyLose, Life(game, P1));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void PointTheWayFetchesAsManyLandsAsYourSpeed(int speed)
    {
        // "Search your library for up to X basic land cards, where X is your speed. Put those cards onto the battlefield tapped."
        var game = Started();
        var way = Put(game, Cards.Named("Point the Way"), 0);
        Settle(game);
        game.Emit(new SpeedChanged(P0, speed, game.State.Turn));
        Mana(game, "{3}{G}");

        Activate(game, way);

        var lands = game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.Name == "Forest").ToList();
        Assert.Equal(speed, lands.Count);
        Assert.All(lands, x => Assert.True(x.Tapped));
    }

    [Fact]
    public void RampagingSoulragerCountsUnlockedDoors()
    {
        // "This creature gets +3/+0 as long as there are two or more unlocked doors among Rooms you control."
        var game = Started();
        var soulrager = Put(game, Cards.Named("Rampaging Soulrager"), 0);
        var power = Traits(game, soulrager).Power;
        var room = Room(game);
        Assert.Equal(power, Traits(game, soulrager).Power);

        game.UnlockFree(room, P0);
        Settle(game);

        Assert.True(Open(game, room));
        Assert.Equal(power + 3, Traits(game, soulrager).Power);
    }

    [Fact]
    public void TwoRoomsWithOneDoorEachAreTwoUnlockedDoors()
    {
        var game = Started();
        var soulrager = Put(game, Cards.Named("Rampaging Soulrager"), 0);
        var power = Traits(game, soulrager).Power;
        Room(game);
        Room(game);

        Assert.Equal(power + 3, Traits(game, soulrager).Power);
    }

    [Fact]
    public void GhostlyKeybearerUnlocksADoorForFree()
    {
        // "Whenever this creature deals combat damage to a player, unlock a locked door of up to one target Room you control."
        var game = Started();
        var keybearer = Put(game, Cards.Named("Ghostly Keybearer"), 0);
        var room = Room(game);
        var floating = Pool(game);
        var hand = Hand(game, P0);

        game.DealDamage(keybearer, TargetRef.Of(P1), 3, combat: true);
        Settle(game);

        Assert.True(Open(game, room));
        Assert.Equal(floating, Pool(game));
        // Derelict Attic's door was the one cast; unlocking the other is still an unlocking, seen by the game.
        Assert.Contains(game.Log.OfType<DoorUnlocked>(), x => x.Room == room && x.Fully);
        Assert.True(Hand(game, P0) >= hand);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void GhostlyDancersReturnAnEnchantmentOrUnlockADoor(int pick)
    {
        // "When this creature enters, return an enchantment card from your graveyard to your hand or unlock a locked door of a Room you control."
        var game = Started(new EagerAgent(pick: pick));
        var room = Room(game);
        var aura = Put(game, Cards.Named("Unable to Scream"), 0, Zone.Graveyard);
        Flush(game);

        Cast(game, Cards.Named("Ghostly Dancers"));
        Settle(game);

        Assert.Equal(pick == 0 ? Zone.Hand : Zone.Graveyard, Where(game, aura));
        Assert.Equal(pick == 1, Open(game, room));
        // Eerie: "whenever you fully unlock a Room, create a 3/1 white Spirit creature token with flying."
        Assert.Equal(pick == 1, game.State.Battlefield.Any(x => x.IsToken && x.Controller == P0));
    }

    [Fact]
    public void KeysToTheHouseUnlockADoor()
    {
        // "{3}, {T}, Sacrifice this artifact: Lock or unlock a door of target Room you control. Activate only as a sorcery."
        var game = Started();
        var keys = Put(game, Cards.Named("Keys to the House"), 0);
        var room = Room(game);
        Mana(game, "{3}");

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == keys), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, keys));
        Assert.True(Open(game, room));
    }

    [Fact]
    public void MarinaVendrellUnlocksThenLocksThenUnlocksAgain()
    {
        // "{T}: Lock or unlock a door of target Room you control. Activate only as a sorcery."
        var game = Started();
        var room = Room(game);
        var marina = Put(game, Cards.Named("Marina Vendrell"), 0);
        Settle(game);
        var soulrager = Put(game, Cards.Named("Rampaging Soulrager"), 0);
        var power = Traits(game, soulrager).Power;

        void Turn()
        {
            game.Emit(new Untapped(marina));
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == marina), P0);
            Settle(game);
        }

        Turn();
        Assert.True(Open(game, room));
        Assert.Equal(power + 3, Traits(game, soulrager).Power);

        Turn();
        Assert.False(Open(game, room));
        Assert.NotNull(Game.LockedDoor(game.State.Object(room)));
        Assert.Equal(power, Traits(game, soulrager).Power);

        Turn();
        Assert.True(Open(game, room));
        Assert.Equal(2, game.Log.OfType<DoorUnlocked>().Count(x => x.Room == room && x.Fully));
    }

    [Fact]
    public void OzaiFliesWithSixUnspentMana()
    {
        // "Ozai has flying and indestructible as long as you have six or more unspent mana."
        var game = Started();
        var ozai = Put(game, Cards.Named("Ozai, the Phoenix King"), 0);
        Mana(game, "{5}");
        Assert.False(Traits(game, ozai).HasKeyword("Flying"));
        Assert.False(Traits(game, ozai).HasKeyword("Indestructible"));

        Mana(game, "{R}");

        Assert.True(Traits(game, ozai).HasKeyword("Flying"));
        Assert.True(Traits(game, ozai).HasKeyword("Indestructible"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MasakoLetsTappedCreaturesBlock(bool masako)
    {
        // "Tapped creatures you control can block as though they were untapped."
        var recorder = new CombatRecorder();
        var game = Recorded(new CombatRecorder(), recorder);
        var attacker = Put(game, Courser, 0);
        var tapped = Put(game, Bear(), 1);
        var ready = Put(game, Cub, 1);
        game.Emit(new Tapped(tapped));
        if (masako)
            Put(game, Cards.Named("Masako the Humorless"), 1);
        // The attacker's own tapped creatures gain nothing from it.
        var mine = Put(game, Cards.Named("Masako the Humorless"), 0);

        game.PlayTurn(P0);

        Assert.NotNull(recorder.Legal);
        Assert.Contains(recorder.Legal, x => x.Blocker == ready && x.Attacker == attacker);
        Assert.Equal(masako, recorder.Legal.Any(x => x.Blocker == tapped));
        Assert.DoesNotContain(recorder.Legal, x => x.Blocker == mine);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StaffOfTheAgesSetsLandwalkAside(bool staff)
    {
        // "Creatures with landwalk abilities can be blocked as though they didn't have those abilities."
        var recorder = new CombatRecorder();
        var game = Recorded(new CombatRecorder(), recorder);
        var avengers = Put(game, Cards.Named("Righteous Avengers"), 0);
        Put(game, Cards.Basic("Plains"), 1);
        var bear = Put(game, Bear(), 1);
        if (staff)
            Put(game, Cards.Named("Staff of the Ages"), 1);

        game.PlayTurn(P0);

        Assert.Equal(staff, recorder.Legal?.Any(x => x.Blocker == bear && x.Attacker == avengers) == true);
    }

    [Theory]
    [InlineData("Giant Ox", true)]
    [InlineData("Wall", false)]
    public void GiantOxCrewsWithItsToughness(string name, bool crews)
    {
        // "This creature crews Vehicles using its toughness rather than its power." Smuggler's Copter: crew 1.
        var game = Started();
        var copter = Put(game, Cards.Named("Smuggler's Copter"), 0);
        var crew = Put(game, name == "Wall" ? Cards.Vanilla("Wall", "{1}{W}", 0, 6) : Cards.Named(name), 0);
        Assert.Equal(0, Traits(game, crew).Power);

        Assert.Equal(crews, CanActivate(game, copter));
        if (!crews)
            return;
        Activate(game, copter);

        Assert.True(game.State.Object(crew).Tapped);
        Assert.True(Traits(game, copter).IsCreature);
    }

    [Fact]
    public void InterfaceAceSaddlesAndCrewsWithItsToughness()
    {
        // Rambling Possum: saddle 1. With its power lowered to nothing, the Ace still counts by its toughness.
        var game = Started();
        var possum = Put(game, Cards.Named("Rambling Possum"), 0);
        var copter = Put(game, Cards.Named("Smuggler's Copter"), 0);
        var ace = Put(game, Cards.Named("Interface Ace"), 0);
        game.Emit(new CountersChanged(ace, "-1/-0", Traits(game, ace).Power));
        Assert.True(Traits(game, ace).Power <= 0);
        Assert.True(Traits(game, ace).Toughness >= 1);

        Assert.True(CanActivate(game, copter));
        Assert.True(CanActivate(game, possum));
    }

    [Fact]
    public void KarlovWatchdogKeepsOpposingPermanentsFaceDownOnItsControllersTurn()
    {
        // "Permanents your opponents control can't be turned face up during your turn." Ascending Aven: morph {2}{U}.
        var game = Started();
        Put(game, Cards.Named("Karlov Watchdog"), 0);
        var theirs = Put(game, Cards.Named("Ascending Aven"), 1);
        game.Emit(new TurnedFace(theirs, FaceDown: true));
        var mine = Put(game, Cards.Named("Ascending Aven"), 0);
        game.Emit(new TurnedFace(mine, FaceDown: true));
        Mana(game, "{2}{U}", 1);
        Mana(game, "{2}{U}");

        Assert.DoesNotContain(game.LegalActions(P1).OfType<TurnFaceUp>(), x => x.Permanent == theirs);
        Assert.Contains(game.LegalActions(P0).OfType<TurnFaceUp>(), x => x.Permanent == mine);
        // An effect can't turn it up either.
        game.TurnUp(theirs, pay: false);
        Assert.True(game.State.Object(theirs).FaceDown);

        NextTurn(game, P1);
        Mana(game, "{2}{U}", 1);
        Assert.Contains(game.LegalActions(P1).OfType<TurnFaceUp>(), x => x.Permanent == theirs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnableToScreamKeepsItsCreatureFaceDown(bool enchanted)
    {
        // "As long as enchanted creature is face down, it can't be turned face up."
        var game = Started();
        var aven = Put(game, Cards.Named("Ascending Aven"), 0);
        game.Emit(new TurnedFace(aven, FaceDown: true));
        if (enchanted)
            Put(game, Cards.Named("Unable to Scream"), 0, attachTo: aven);
        Mana(game, "{2}{U}");

        Assert.Equal(!enchanted, game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == aven));
    }

    [Fact]
    public void EleshNornSilencesOnlyTheOpponentsPermanents()
    {
        // "Permanents entering don't cause abilities of permanents your opponents control to trigger." Soul Warden:
        // "whenever another creature enters, you gain 1 life" — and Elesh Norn has her controller's trigger twice.
        var game = Started();
        Put(game, Cards.Named("Elesh Norn, Mother of Machines"), 0);
        Put(game, Cards.Named("Soul Warden"), 0);
        Put(game, Cards.Named("Soul Warden"), 1);
        Settle(game);
        var (mine, theirs) = (Life(game, P0), Life(game, P1));

        Put(game, Cub, 0);
        Settle(game);
        Put(game, Cub, 1);
        Settle(game);

        Assert.Equal(theirs, Life(game, P1));
        Assert.Equal(mine + 4, Life(game, P0));
    }

    [Fact]
    public void WithoutEleshNornBothWardensTrigger()
    {
        var game = Started();
        Put(game, Cards.Named("Soul Warden"), 0);
        Put(game, Cards.Named("Soul Warden"), 1);
        Settle(game);
        var (mine, theirs) = (Life(game, P0), Life(game, P1));

        Put(game, Cub, 0);
        Settle(game);

        Assert.Equal(theirs + 1, Life(game, P1));
        Assert.Equal(mine + 1, Life(game, P0));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void HellkiteHatchlingFliesIfItDevoured(int devoured, bool flies)
    {
        // "This creature has flying and trample if it devoured a creature."
        var game = Started();
        var hatchling = Put(game, Cards.Named("Hellkite Hatchling"), 0);
        game.Emit(new ChoiceRecorded(hatchling, "Devoured", devoured.ToString()));

        Assert.Equal(flies, Traits(game, hatchling).HasKeyword("Flying"));
        Assert.Equal(flies, Traits(game, hatchling).HasKeyword("Trample"));
    }

    [Theory]
    [InlineData(6, 0)]
    [InlineData(7, 2)]
    [InlineData(13, 2)]
    [InlineData(14, 4)]
    public void DarkMatterManipulatorGrowsForEverySevenCards(int cards, int bonus)
    {
        // "This creature gets +2/+0 for every seven cards in your graveyard."
        var game = Started();
        var manipulator = Put(game, Cards.Named("Dark Matter Manipulator"), 0, Zone.Hand);
        var power = Traits(game, manipulator).Power;
        var toughness = Traits(game, manipulator).Toughness;
        game.MoveToZone(manipulator, Zone.Battlefield, P0);
        foreach (var card in game.State.Player(P0).Graveyard.ToList())
            game.MoveToZone(card, Zone.Exile, P0);
        for (var i = 0; i < cards; i++)
            Put(game, Cub, 0, Zone.Graveyard);

        Assert.Equal(power + bonus, Traits(game, manipulator).Power);
        Assert.Equal(toughness, Traits(game, manipulator).Toughness);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(3, 8)]
    public void MathemagicsDrawsTwoToTheX(int x, int drawn)
    {
        // "Target player draws 2ˣ cards." {X}{X}{U}{U}.
        var game = Started(new EagerAgent(number: x));
        Mana(game, "{U}{U}");
        if (x > 0)
            Mana(game, $"{{{2 * x}}}");
        var hand = Hand(game, P1);

        Cast(game, Cards.Named("Mathemagics"));

        Assert.Equal(hand + drawn, Hand(game, P1));
        Assert.Equal(0, Pool(game));
    }

    [Theory]
    [InlineData(2, false, true)]
    [InlineData(4, false, false)]
    [InlineData(4, true, true)]
    [InlineData(5, true, false)]
    public void FatalPushReachesFurtherWithRevolt(int manaValue, bool revolt, bool dies)
    {
        // "Destroy target creature if it has mana value 2 or less. Revolt — Destroy that creature if it has mana value 4
        // or less instead if a permanent left the battlefield under your control this turn."
        var game = Started();
        var victim = Put(game, Cards.Vanilla("Victim", $"{{{manaValue - 1}}}{{G}}", 2, 2), 1);
        if (revolt)
        {
            var leaving = Put(game, Cub, 0);
            game.Destroy(leaving);
            Settle(game);
        }
        Mana(game, "{B}");

        Cast(game, Cards.Named("Fatal Push"));

        Assert.Equal(dies ? Zone.Graveyard : Zone.Battlefield, Where(game, victim));
    }

    [Fact]
    public void RamblingPossumSendsItsRidersHome()
    {
        // "Whenever this creature attacks while saddled, it gets +1/+2 until end of turn. Then you may return any number
        // of creatures that saddled it this turn to their owner's hand."
        var game = Started();
        var possum = Put(game, Cards.Named("Rambling Possum"), 0);
        var rider = Put(game, Bear("Rider"), 0);
        var idle = Put(game, Bear("Idle"), 0);
        var (power, toughness) = (Traits(game, possum).Power, Traits(game, possum).Toughness);
        game.Emit(new Crewed(rider, possum, Saddle: true));
        game.Emit(new ChoiceRecorded(possum, "SaddledTurn", game.State.Turn.ToString()));

        game.Emit(new AttackersDeclared(P0, [possum]));
        Settle(game);

        Assert.Equal(power + 1, Traits(game, possum).Power);
        Assert.Equal(toughness + 2, Traits(game, possum).Toughness);
        Assert.Equal(Zone.Hand, Where(game, rider));
        Assert.Equal(Zone.Battlefield, Where(game, idle));
    }

    [Fact]
    public void WhipVineTapsTheFlyerItBlocks()
    {
        // "{T}: Tap target creature with flying blocked by this creature. That creature doesn't untap during its
        // controller's untap step for as long as this creature remains tapped."
        var game = Started();
        var vine = Put(game, Cards.Named("Whip Vine"), 0);
        var drake = Put(game, Cards.Named("Wind Drake"), 1);
        var other = Put(game, Cards.Named("Wind Drake"), 1);
        Assert.False(CanActivate(game, vine));

        game.Emit(new AttackersDeclared(P1, [drake, other]));
        game.Emit(new BlockersDeclared(P0, [(vine, drake)]));
        game.Emit(new Untapped(drake));
        game.Emit(new Untapped(other));
        Activate(game, vine);

        Assert.True(game.State.Object(vine).Tapped);
        Assert.True(game.State.Object(drake).Tapped);
        Assert.False(game.State.Object(other).Tapped);
    }

    [Fact]
    public void DesecratorHagReturnsTheStrongestCreatureCard()
    {
        // "When this creature enters, return to your hand the creature card in your graveyard with the greatest power."
        var game = Started();
        var cub = Put(game, Cub, 0, Zone.Graveyard);
        var ox = Put(game, Ox, 0, Zone.Graveyard);
        var bear = Put(game, Bear(), 0, Zone.Graveyard);
        var theirs = Put(game, Cards.Vanilla("Giant", "{5}{R}", 7, 7), 1, Zone.Graveyard);
        // A stronger creature on the battlefield isn't among the cards measured.
        Put(game, Cards.Vanilla("Giant", "{5}{R}", 7, 7), 0);
        Flush(game);

        Cast(game, Cards.Named("Desecrator Hag"));
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, ox));
        Assert.Equal(Zone.Graveyard, Where(game, cub));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, theirs));
    }

    [Fact]
    public void FulgentDistractionTapsBothAndStripsEveryEquipment()
    {
        // "Choose two target creatures. Tap those creatures, then unattach all Equipment from them."
        var game = Started();
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Bear("Second"), 1);
        var spared = Put(game, Bear("Spared"), 0);
        var blades = new[]
        {
            Put(game, Cards.Named("Leonin Scimitar"), 1, attachTo: first),
            Put(game, Cards.Named("Bonesplitter"), 1, attachTo: first),
            Put(game, Cards.Named("Leonin Scimitar"), 1, attachTo: second),
        };
        var kept = Put(game, Cards.Named("Leonin Scimitar"), 0, attachTo: spared);
        Assert.Equal(5, Traits(game, first).Power);
        Mana(game, "{2}{W}");

        Cast(game, Cards.Named("Fulgent Distraction"));

        Assert.True(game.State.Object(first).Tapped);
        Assert.True(game.State.Object(second).Tapped);
        Assert.False(game.State.Object(spared).Tapped);
        Assert.All(blades, x => Assert.Null(game.State.Object(x).AttachedTo));
        Assert.All(blades, x => Assert.Equal(Zone.Battlefield, Where(game, x)));
        Assert.Equal(spared, game.State.Object(kept).AttachedTo);
        Assert.Equal(2, Traits(game, first).Power);
    }

    [Fact]
    public void TheRoundsCardsAreExecutable()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Dark Matter Manipulator", "Desecrator Hag", "Elesh Norn, Mother of Machines", "Fatal Push", "Fulgent Distraction", "Ghostly Dancers", "Ghostly Keybearer",
                     "Giant Ox", "Hazoret, Godseeker", "Hellkite Hatchling", "Interface Ace", "Karlov Watchdog", "Keys to the House", "Marina Vendrell", "Masako the Humorless",
                     "Mathemagics", "Outpace Oblivion", "Ozai, the Phoenix King", "Point the Way", "Rambling Possum", "Rampaging Soulrager", "Staff of the Ages", "Unable to Scream",
                     "Whip Vine",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
