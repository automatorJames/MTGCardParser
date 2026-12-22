using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Cards that counted as playable and were wrong, found by reading records back without their texts (tools/validate/readback.py).</summary>
public sealed class ValidatorReadbackTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Takes the most of everything offered and says yes (or no), attacking with all it can.</summary>
    sealed class Eager(bool yes = true, int option = 0, bool face = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            // Theirs first, creatures before players.
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => face && x.IsPlayer && x.Player != targets.Player ? -1 : x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: yes),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            ChooseOne one => DecisionResponse.Choose(Math.Min(option, one.Options.Count - 1)),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
            _ => _rest.Decide(state, decision),
        };
    }

    /// <summary>Picks what has the name given whenever it can, and pays or not as told.</summary>
    sealed class Fed(string name, bool yes = true) : IDecisionMaker
    {
        readonly Eager _else = new(yes);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == name).ToList() is { Count: > 0 } named
                ? DecisionResponse.Of(named.Take(1)) : _else.Decide(state, decision);
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Eager(), second ?? new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static ObjectId Enter(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        Settle(game);
        return id;
    }

    static void Mana(Game game, params (Color Color, int Count)[] mana)
    {
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P0, color, count));
    }

    /// <summary>Activates the source's ability numbered <paramref name="nth"/> among those legal now, the mana already in the pool.</summary>
    static void Activate(Game game, ObjectId source, int nth = 0, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<ActivateAbility>().Where(x => x.Source == source).ElementAt(nth), player);
        Settle(game);
    }

    static void To(Game game, Step step, PlayerId player)
    {
        game.Emit(new StepBegan(step, player));
        Settle(game);
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    static CardDefinition Creature(string name, int power, int toughness, string type = "Bear") => Cards.Vanilla(name, "{1}{G}", power, toughness, type);

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        var other = player == P0 ? P1 : P0;
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(other))));
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Cast(Game game, ObjectId card, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == card), player);
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id)?.CountersOf(kind) ?? 0;

    static Characteristics Of(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static bool Has(Game game, ObjectId id, string keyword) => Of(game, id).HasKeyword(keyword);

    static CardDefinition Typed(string name, int power, int toughness, params string[] types) => Creature(name, power, toughness) with { Types = [.. types], Subtypes = [] };

    static ObjectId Top(Game game, CardDefinition card, PlayerId of)
    {
        var id = Put(game, card, of, Zone.Library);
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static void Rich(Game game) => Mana(game, (Color.White, 9), (Color.Blue, 9), (Color.Black, 9), (Color.Red, 9), (Color.Green, 9));

    /// <summary>The untap step of <paramref name="player"/>'s next turn, as the engine takes it.</summary>
    static void Untaps(Game game, PlayerId player)
    {
        do
            game.Emit(new TurnBegan(game.State.Turn + 1, game.State.ActivePlayer == P0 ? P1 : P0));
        while (game.State.ActivePlayer != player);
        typeof(Game).GetMethod("BeginStep", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(game, [Step.Untap]);
    }

    /// <summary>"Choose target Human or artifact …. Gain control of that permanent, it loses all abilities, and it can't attack or block."</summary>
    [Fact]
    public void OpportunisticDragon_TakesTheTargetForAsLongAsItStays()
    {
        var game = Start();
        var human = Put(game, Creature("Guard", 2, 2, "Human") with { Keywords = ["Flying"] }, P1);
        var dragon = Enter(game, "Opportunistic Dragon");
        Assert.Equal(P0, game.State.Object(human).Controller);
        Assert.False(Has(game, human, "Flying"));
        Assert.True(Has(game, dragon, "Flying"));
        game.Emit(new PriorityGiven(P0));
        game.MoveToZone(dragon, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(P1, game.State.Object(human).Controller);
        Assert.True(Has(game, human, "Flying"));
    }

    [Fact]
    public void YasovaDragonclaw_TheCreatureTakenGainsHaste()
    {
        var game = Start();
        var yasova = Put(game, Cards.Named("Yasova Dragonclaw"), P0);
        var theirs = Put(game, Creature("Theirs", 2, 2), P1);
        Rich(game);
        To(game, Step.BeginCombat, P0);
        Assert.Equal(P0, game.State.Object(theirs).Controller);
        Assert.True(Has(game, theirs, "Haste"));
        Assert.False(Has(game, yasova, "Haste"));
    }

    [Fact]
    public void ThunderkinAwakener_SacrificesWhatItReturned()
    {
        var game = Start();
        var spark = Put(game, Creature("Spark", 3, 1, "Elemental"), P0, Zone.Graveyard);
        var awakener = Put(game, Cards.Named("Thunderkin Awakener"), P0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Attack(game, awakener);
        Assert.True(game.State.Object(spark) is { Zone: Zone.Battlefield, Tapped: true, Attacking: true });
        To(game, Step.End, P0);
        Assert.Equal(Zone.Graveyard, game.State.Object(spark).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(awakener).Zone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SummonersGrimoire_AnEnchantmentCreatureEntersAttacking(bool enchantment)
    {
        var game = Start();
        foreach (var held in game.State.Player(P0).Hand)
            game.MoveToZone(held, Zone.Library, P0);
        var bearer = Put(game, Creature("Bearer", 3, 3), P0);
        var book = Put(game, Cards.Named("Summoner's Grimoire"), P0);
        Settle(game);
        game.Emit(new Attached(book, bearer));
        var nymph = Put(game, enchantment ? Typed("Nymph", 2, 2, "Enchantment", "Creature") : Creature("Nymph", 2, 2), P0, Zone.Hand);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Attack(game, bearer);
        var arrived = game.State.Object(nymph);
        Assert.Equal((Zone.Battlefield, enchantment, enchantment), (arrived.Zone, arrived.Tapped, arrived.Attacking));
    }

    [Fact]
    public void LiegeOfTheTangle_EachLandIsACreatureWhileItHasItsCounter()
    {
        var game = Start();
        ObjectId one = Put(game, Cards.Basic("Forest"), P0), two = Put(game, Cards.Basic("Forest"), P0);
        Hit(game, Put(game, Cards.Named("Liege of the Tangle"), P0), P1, 8);
        Assert.All([one, two], land => Assert.Equal((true, true, 8), (Of(game, land).IsCreature, Of(game, land).Types.Contains("Land"), Power(game, land))));
        game.Emit(new CountersChanged(one, "awakening", -1));
        Assert.False(Of(game, one).IsCreature);
        Assert.True(Of(game, two).IsCreature);
    }

    [Fact]
    public void DragonTurtle_NeitherUntapsNextTime()
    {
        var game = Start();
        var theirs = Put(game, Creature("Theirs", 2, 2), P1);
        var turtle = Enter(game, "Dragon Turtle");
        Assert.True(game.State.Object(turtle).Tapped && game.State.Object(theirs).Tapped);
        Untaps(game, P1);
        Assert.True(game.State.Object(theirs).Tapped);
        Untaps(game, P0);
        Assert.True(game.State.Object(turtle).Tapped);
        Untaps(game, P1);
        Assert.False(game.State.Object(theirs).Tapped);
        Untaps(game, P0);
        Assert.False(game.State.Object(turtle).Tapped);
    }

    [Fact]
    public void KioraBestsTheSeaGod_WhatWasTappedStaysTapped()
    {
        var game = Start();
        var theirs = Put(game, Creature("Theirs", 2, 2), P1);
        var saga = Put(game, Cards.Named("Kiora Bests the Sea God"), P0);
        Settle(game);
        game.Emit(new CountersChanged(saga, "lore", 2 - Counters(game, saga, "lore")));
        Settle(game);
        Assert.True(game.State.Object(theirs).Tapped);
        Untaps(game, P1);
        Assert.True(game.State.Object(theirs).Tapped);
        Untaps(game, P1);
        Assert.False(game.State.Object(theirs).Tapped);
    }

    [Fact]
    public void HoldForQuestioning_InvestigatesAndIsNotTapped()
    {
        var game = Start();
        var theirs = Put(game, Creature("Theirs", 2, 2), P1);
        var aura = Put(game, Cards.Named("Hold for Questioning"), P0, Zone.Hand);
        Rich(game);
        Cast(game, aura);
        Assert.True(game.State.Object(theirs).Tapped);
        Assert.False(game.State.Object(aura).Tapped);
        Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.Name == "Clue");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Paroxysm_TheEnchantedCreatureDiesOrGrows(bool land)
    {
        var game = Start();
        var host = Put(game, Creature("Host", 2, 2), P1);
        game.Emit(new Attached(Put(game, Cards.Named("Paroxysm"), P0), host));
        Top(game, land ? Cards.Basic("Plains") : Creature("Card", 1, 1), P1);
        To(game, Step.Upkeep, P1);
        Assert.Equal(land ? Zone.Graveyard : Zone.Battlefield, game.State.Object(host).Zone);
        if (!land)
            Assert.Equal(5, Power(game, host));
    }

    [Fact]
    public void SpiritSistersCall_WhatCameBackIsExiledWhenItLeaves()
    {
        var game = Start();
        Put(game, Cards.Named("Spirit-Sister's Call"), P0);
        var offered = Put(game, Creature("Offered", 1, 1), P0);
        var back = Put(game, Creature("Chosen", 4, 4), P0, Zone.Graveyard);
        To(game, Step.End, P0);
        Assert.Equal(Zone.Graveyard, game.State.Object(offered).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(back).Zone);
        game.MoveToZone(back, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(back).Zone);
    }

    [Fact]
    public void DainIronfoot_AttachesTheAxe()
    {
        var game = Start(new Fed("Mine"));
        var mine = Put(game, Creature("Mine", 3, 3), P0);
        var dain = Enter(game, "Dáin Ironfoot");
        var axe = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Equal(mine, axe.AttachedTo);
        Assert.Null(game.State.Object(dain).AttachedTo);
        Assert.Equal(4, Power(game, mine));
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(6, 6)]
    public void DesertWarfare_AsManyAsTheDesertsAndTheyHaveHaste(int deserts, int warriors)
    {
        var game = Start();
        Put(game, Cards.Named("Desert Warfare"), P0);
        for (var i = 0; i < deserts; i++)
            Put(game, Cards.Basic("Forest") with { Name = "Sands", Subtypes = ["Desert"] }, P0);
        To(game, Step.BeginCombat, P0);
        var made = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal(warriors, made.Count);
        Assert.All(made, x => Assert.True(Has(game, x.Id, "Haste")));
        Assert.All(game.BattlefieldOf(0).Where(x => x.Card.IsLand), x => Assert.False(Has(game, x.Id, "Haste")));
    }

    [Theory]
    [InlineData(3, 2, Zone.Battlefield)]
    [InlineData(0, 5, Zone.Graveyard)]
    public void MagnanimousMagistrate_RemovesTheManaValueAndReturnsIt(int value, int left, Zone where)
    {
        var game = Start();
        var magistrate = Enter(game, "Magnanimous Magistrate");
        var mine = Put(game, Cards.Vanilla("Mine", $"{{{value}}}", 1, 1, "Bear"), P0);
        game.MoveToZone(mine, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(left, Counters(game, magistrate, "reprieve"));
        Assert.Equal(where, game.State.Object(mine).Zone);
    }

    [Theory]
    [InlineData("Teyo, Lightshield Expert")]
    [InlineData("Teyo, Diamondblade Mage")]
    public void Teyo_ALoyaltyCounterForAPlaneswalkerAndNoOther(string name)
    {
        var game = Start(new Fed("Walker"));
        var walker = Put(game, Typed("Walker", 1, 1, "Planeswalker"), P0);
        game.Emit(new CountersChanged(walker, "loyalty", 3));
        Enter(game, name);
        Assert.Equal((4, 0), (Counters(game, walker, "loyalty"), Counters(game, walker)));

        game = Start(new Fed("Mine"));
        var mine = Put(game, Creature("Mine", 1, 1), P0);
        Enter(game, name);
        Assert.Equal((0, 1), (Counters(game, mine, "loyalty"), Counters(game, mine)));
    }

    [Theory]
    [InlineData(true, "Unicorn", 2)]
    [InlineData(true, "Bear", 1)]
    [InlineData(false, "Unicorn", 0)]
    [InlineData(false, "Bear", 0)]
    public void EmielTheBlessed_NoCountersUnpaid(bool pays, string type, int counters)
    {
        var game = Start(new Eager(pays));
        Put(game, Cards.Named("Emiel the Blessed"), P0);
        Rich(game);
        var entering = Put(game, Creature("Foal", 2, 2, type), P0);
        Settle(game);
        Assert.Equal(counters, Counters(game, entering));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MitoticManipulation_OneOfTheSevenThatSharesAName(bool shares)
    {
        var game = Start();
        Put(game, Creature(shares ? "Twin" : "Another", 2, 2), P0);
        Top(game, Creature("Third", 7, 7), P0);
        var twin = Top(game, Creature("Twin", 2, 2), P0);
        var first = Top(game, Creature("First", 8, 8), P0);
        var spell = Put(game, Cards.Named("Mitotic Manipulation"), P0, Zone.Hand);
        Rich(game);
        Cast(game, spell);
        Assert.Equal(shares ? Zone.Battlefield : Zone.Library, game.State.Object(twin).Zone);
        Assert.Equal(Zone.Library, game.State.Object(first).Zone);
        Assert.Equal(shares ? 2 : 1, game.BattlefieldOf(0).Count());
    }

    [Fact]
    public void DreadWight_TheCreatureStaysTappedWhileItHasTheCounter()
    {
        var game = Start();
        var blocker = Put(game, Creature("Blocker", 1, 9), P1);
        var wight = Put(game, Cards.Named("Dread Wight"), P0);
        Attack(game, wight);
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(blocker, wight)]));
        To(game, Step.EndCombat, P0);
        Assert.Equal(1, Counters(game, blocker, "paralyzation"));
        Untaps(game, P1);
        Untaps(game, P1);
        Assert.True(game.State.Object(blocker).Tapped);
        game.Emit(new CountersChanged(blocker, "paralyzation", -1));
        Untaps(game, P1);
        Assert.False(game.State.Object(blocker).Tapped);
    }

    /// <summary>"If it shares a card type with that permanent": asked of the card on top of the library.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Amareth_TheTopCardGoesToHandIfItSharesAType(bool shares)
    {
        var game = Start(new Eager(true));
        Put(game, Cards.Named("Amareth, the Lustrous"), P0);
        var top = Top(game, Typed("Next", 2, 2, shares ? "Creature" : "Sorcery"), P0);
        Put(game, Creature("Entering", 2, 2), P0);
        Settle(game);
        Assert.Equal(shares ? Zone.Hand : Zone.Library, game.State.Object(top).Zone);
    }

    /// <summary>"A knight, aura, equipment, or legendary artifact card": only the artifact has to be legendary, and only it an artifact.</summary>
    [Theory]
    [InlineData("Creature", "Knight", false, true)]
    [InlineData("Enchantment", "Aura", false, true)]
    [InlineData("Artifact", null, true, true)]
    [InlineData("Artifact", null, false, false)]
    [InlineData("Creature", "Bear", true, false)]
    public void AcclaimedContender_AnyOfTheFourKinds(string type, string subtype, bool legendary, bool taken)
    {
        var game = Start(new Eager(true));
        Put(game, Creature("Squire", 1, 1, "Knight"), P0);
        for (var i = 0; i < 4; i++)
            Top(game, Creature("Filler", 1, 1), P0);
        var card = Top(game, Typed("Offered", 2, 2, type) with { Subtypes = subtype is null ? [] : [subtype], Supertypes = legendary ? ["Legendary"] : [] }, P0);
        Enter(game, "Acclaimed Contender");
        Settle(game);
        Assert.Equal(taken ? Zone.Hand : Zone.Library, game.State.Object(card).Zone);
    }

    [Theory]
    [InlineData("Enchantment", false, true)]
    [InlineData("Artifact", true, true)]
    [InlineData("Artifact", false, false)]
    public void RegentsAuthority_AnEnchantmentOrALegendaryCreature(string type, bool legendary, bool counter)
    {
        var game = Start();
        var target = Put(game, Typed("Target", 2, 2, type, "Creature") with { Supertypes = legendary ? ["Legendary"] : [] }, P0);
        var spell = Put(game, Cards.Named("Regent's Authority"), P0, Zone.Hand);
        Rich(game);
        Cast(game, spell);
        Assert.Equal(counter ? 1 : 0, Counters(game, target));
        Assert.Equal(4, Power(game, target));
    }

    /// <summary>"Each beast, camel, horse, elephant, and wolf creature": any one of the types is enough.</summary>
    [Fact]
    public void Jandor_AWolfIsAMountAndABearIsNot()
    {
        var game = Start();
        Put(game, Cards.Named("Jandor, Fortuned Traveler"), P0);
        var wolf = Put(game, Creature("Wolf", 2, 2, "Wolf"), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Assert.Contains("Mount", Of(game, wolf).Subtypes);
        Assert.True(Has(game, wolf, "Saddle"));
        Assert.DoesNotContain("Mount", Of(game, bear).Subtypes);
    }

    static bool Castable(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    [Fact]
    public void TheDestinedWarrior_ARogueSpellCostsLess()
    {
        var game = Start();
        Put(game, Cards.Named("The Destined Warrior"), P0);
        var rogue = Put(game, Creature("Rogue", 2, 2, "Rogue"), P0, Zone.Hand);
        var bear = Put(game, Creature("Bear", 2, 2), P0, Zone.Hand);
        Mana(game, (Color.Green, 1));
        Assert.True(Castable(game, rogue));
        Assert.False(Castable(game, bear));
    }

    [Theory]
    [InlineData("Wizard", true)]
    [InlineData("Bear", false)]
    public void Nalia_AWizardIsCastFromTheTop(string type, bool may)
    {
        var game = Start();
        Put(game, Cards.Named("Nalia de'Arnise"), P0);
        var top = Top(game, Creature("Next", 2, 2, type), P0);
        Rich(game);
        Assert.Equal(may, Castable(game, top));
    }

    [Theory]
    [InlineData("Fíli and Kíli, Joyous", "Dwarf", "Bear", 0)]
    [InlineData("Master of Dark Rites", "Cleric", "Bear", 1)]
    [InlineData("Master of Dark Rites", "Demon", "Bear", 1)]
    public void ManaForAnyOfTheListedTypes(string source, string type, string other, int victims)
    {
        var game = Start();
        var maker = Put(game, Cards.Named(source), P0);
        for (var i = 0; i < victims; i++)
            Put(game, Creature("Victim", 1, 1), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        var listed = Put(game, Creature("Listed", 2, 2, type) with { ManaCost = ManaCost.Parse("{2}") }, P0, Zone.Hand);
        var unlisted = Put(game, Creature("Unlisted", 2, 2, other) with { ManaCost = ManaCost.Parse("{2}") }, P0, Zone.Hand);
        Assert.True(Castable(game, listed));
        Assert.False(Castable(game, unlisted));
    }

    [Theory]
    [InlineData("Instant", null, true)]
    [InlineData("Creature", "Spirit", true)]
    [InlineData("Creature", "Bear", false)]
    public void SeanceBoard_AnInstantOrASpirit(string type, string subtype, bool may)
    {
        var game = Start();
        var board = Put(game, Cards.Named("Séance Board"), P0);
        game.Emit(new CountersChanged(board, "soul", 2));
        var card = Put(game, Typed("Spell", 2, 2, type) with { ManaCost = ManaCost.Parse("{2}"), Subtypes = subtype is null ? [] : [subtype] }, P0, Zone.Hand);
        Activate(game, board);
        Assert.Equal(may, Castable(game, card));
    }

    /// <summary>"A phyrexian creature or artifact creature spell": either will do.</summary>
    [Theory]
    [InlineData("Artifact", "Golem", true)]
    [InlineData("Enchantment", "Phyrexian", true)]
    [InlineData("Enchantment", "Golem", false)]
    public void Brimaz_AnArtifactCreatureOrAPhyrexian(string type, string subtype, bool incubates)
    {
        var game = Start();
        Put(game, Cards.Named("Brimaz, Blight of Oreskos"), P0);
        var spell = Put(game, Typed("Spell", 2, 2, type, "Creature") with { Subtypes = [subtype] }, P0, Zone.Hand);
        Rich(game);
        Cast(game, spell);
        Assert.Equal(incubates ? 1 : 0, game.BattlefieldOf(0).Count(x => x.IsToken));
    }

    [Theory]
    [InlineData("Creature", "Bird", false, true)]
    [InlineData("Land", null, true, true)]
    [InlineData("Land", null, false, false)]
    public void Sazh_ABirdOrABasicLand(string type, string subtype, bool basic, bool found)
    {
        var game = Start(new Eager(true));
        var card = Top(game, Typed("Wanted", 1, 1, type) with { Subtypes = subtype is null ? [] : [subtype], Supertypes = basic ? ["Basic"] : [] }, P0);
        Enter(game, "Sazh Katzroy");
        Settle(game);
        Assert.Equal(found, game.State.Object(card).Zone == Zone.Hand);
    }

    /// <summary>"An enchanted creature or enchantment creature".</summary>
    [Theory]
    [InlineData("Enchantment", true)]
    [InlineData("Artifact", false)]
    public void Kestia_AnEnchantmentCreatureDrawsWithoutAnAura(string type, bool draws)
    {
        var game = Start();
        Put(game, Cards.Named("Kestia, the Cultivator"), P0);
        var attacker = Put(game, Typed("Attacker", 2, 2, type, "Creature"), P0);
        var before = game.State.Player(P0).Hand.Count;
        Attack(game, attacker);
        Settle(game);
        Assert.Equal(draws ? before + 1 : before, game.State.Player(P0).Hand.Count);
    }

    [Theory]
    [InlineData("Enchantment", true)]
    [InlineData("Artifact", false)]
    public void KarametrasBlessing_AnEnchantmentCreatureGainsHexproof(string type, bool gains)
    {
        var game = Start();
        var target = Put(game, Typed("Target", 2, 2, type, "Creature"), P0);
        var spell = Put(game, Cards.Named("Karametra's Blessing"), P0, Zone.Hand);
        Rich(game);
        Cast(game, spell);
        Assert.Equal((4, gains, gains), (Power(game, target), Has(game, target, "Hexproof"), Has(game, target, "Indestructible")));
    }

    /// <summary>"Instant, sorcery, and dragon spells you control can't be countered".</summary>
    [Theory]
    [InlineData("Dragon", true)]
    [InlineData("Bear", false)]
    public void Taigam_ADragonSpellCantBeCountered(string type, bool safe)
    {
        var game = Start(null, new Eager());
        Put(game, Cards.Named("Taigam, Ojutai Master"), P0);
        var spell = Put(game, Creature("Spell", 2, 2, type), P0, Zone.Hand);
        var counter = Put(game, Cards.Named("Counterspell"), P1, Zone.Hand);
        Rich(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.Emit(new ManaAdded(P1, Color.Blue, 2));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == counter), P1);
        Settle(game);
        Assert.Equal(safe ? Zone.Battlefield : Zone.Graveyard, game.State.Object(spell).Zone);
    }

    /// <summary>"If you control a green or white permanent, … If you control a green permanent and a white permanent, … instead".</summary>
    [Theory]
    [InlineData("Necra Sanctuary", "", "", 20, 20)]
    [InlineData("Necra Sanctuary", "{G}", "", 20, 19)]
    [InlineData("Necra Sanctuary", "{G}", "{W}", 20, 17)]
    [InlineData("Dega Sanctuary", "", "", 20, 20)]
    [InlineData("Dega Sanctuary", "{R}", "", 22, 20)]
    [InlineData("Dega Sanctuary", "{R}", "{B}", 24, 20)]
    public void Sanctuaries_OneColorOrBoth(string sanctuary, string one, string other, int mine, int theirs)
    {
        var game = Start(new Eager(face: true));
        Put(game, Cards.Named(sanctuary), P0);
        foreach (var symbol in new[] { one, other }.Where(x => x != ""))
            Put(game, Cards.Vanilla("Colored", symbol, 1, 1, "Bear"), P0);
        To(game, Step.Upkeep, P0);
        Settle(game);
        Assert.Equal((mine, theirs), (game.State.Player(P0).Life, game.State.Player(P1).Life));
    }

    /// <summary>"That creature gets +5/+5 … instead": the target, not the black permanent the condition asks for.</summary>
    [Fact]
    public void AnaSanctuary_TheTargetGrows()
    {
        var game = Start(new Eager());
        Put(game, Cards.Named("Ana Sanctuary"), P0);
        Put(game, Cards.Vanilla("Blue", "{U}", 1, 1, "Bear"), P0);
        Put(game, Cards.Vanilla("Black", "{B}", 1, 1, "Bear"), P0);
        var theirs = Put(game, Creature("Target", 2, 2), P1);
        To(game, Step.Upkeep, P0);
        Settle(game);
        Assert.Equal(7, Power(game, theirs));
    }

    /// <summary>"A +0/+1 counter or a +1/+0 counter": one of them.</summary>
    [Fact]
    public void DwarvenArmorer_PutsOneCounter()
    {
        var game = Start(new Eager());
        var armorer = Put(game, Cards.Named("Dwarven Armorer"), P0);
        var target = Put(game, Creature("Target", 2, 2), P1);
        Put(game, Creature("Discarded", 1, 1), P0, Zone.Hand);
        game.Emit(new SummoningSicknessCleared(P0));
        Mana(game, (Color.Red, 1));
        Activate(game, armorer);
        Assert.Equal(1, Counters(game, target, "+0/+1") + Counters(game, target, "+1/+0"));
    }

    /// <summary>"When this creature becomes monstrous, create x x/x … tokens": the X of the monstrosity.</summary>
    [Fact]
    public void HydraBroodmaster_MakesAsManyAsTheMonstrosity()
    {
        var game = Start(new Eager());
        var hydra = Put(game, Cards.Named("Hydra Broodmaster"), P0);
        Mana(game, (Color.Green, 7));
        Activate(game, hydra);
        Assert.Equal(3, Counters(game, hydra));
        var tokens = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal([3, 3, 3], tokens.Select(x => Power(game, x.Id)));
    }

    [Theory]
    [InlineData("Death Kiss")]
    [InlineData("Vitality Hunter")]
    public void MonstrousTriggers_TakeUpToX(string name)
    {
        var game = Start(new Eager());
        var monster = Put(game, Cards.Named(name), P0);
        var theirs = Enumerable.Range(0, 5).Select(i => Put(game, Creature($"Other {i}", 2, 2), P1)).ToList();
        Mana(game, (Color.Red, 3), (Color.White, 3));
        Activate(game, monster);
        var x = Counters(game, monster);
        Assert.InRange(x, 1, 4);
        Assert.Equal(x, name == "Vitality Hunter" ? theirs.Count(id => Counters(game, id, "lifelink") == 1) : theirs.Count(id => Of(game, id).Has("Goaded")));
    }

    /// <summary>"Each of those creatures deals damage equal to its power to Polukranos": its own power, not Polukranos's.</summary>
    [Fact]
    public void Polukranos_IsHitForWhatTheyHave()
    {
        var game = Start(new Eager());
        var hydra = Put(game, Cards.Named("Polukranos, World Eater"), P0);
        Put(game, Creature("Small", 1, 9), P1);
        game.Emit(new SummoningSicknessCleared(P0));
        Mana(game, (Color.Green, 5));
        Activate(game, hydra);
        Assert.True(Counters(game, hydra) > 0);
        Assert.Equal(1, game.State.Object(hydra).Damage);
    }
}
