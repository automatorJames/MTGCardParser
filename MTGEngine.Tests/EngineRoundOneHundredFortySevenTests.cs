using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty-seven: a supertype or every creature type something is, creature types it also
/// is, "if that creature is 1/1", the life opponents lost, counters that can't be put on a permanent, unspent mana that
/// isn't lost or becomes colorless, cards that can't enter the battlefield from a graveyard or library, and a batch of
/// hand-written lines (quoted abilities with their last clause, delayed draws in modes, and others).
/// </summary>
public sealed class EngineRoundOneHundredFortySevenTests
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

    /// <summary>Casts the card it is told to as soon as it can, and remembers the red mana it had each time it was given priority.</summary>
    sealed class CastingAgent(string name) : IDecisionMaker
    {
        readonly EagerAgent _inner = new();

        public Dictionary<Step, int> Red { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseAction choose)
                return _inner.Decide(state, decision);
            Red[state.Step] = state.Player(choose.Player).Pool.Of(Color.Red);
            var cast = choose.Options.FindIndex(x => x is CastSpell spell && state.Object(spell.Card)?.Card.Name == name);
            return cast >= 0 ? DecisionResponse.Choose(cast) : DecisionResponse.Pass;
        }
    }

    /// <summary>Remembers what its player was asked.</summary>
    sealed class Recording(IDecisionMaker inner) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return inner.Decide(state, decision);
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, int? controller = null, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, controller is { } other ? new PlayerId(other) : owner, attachTo: attachTo);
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

    /// <summary>Mana of every color, enough for any of the round's spells.</summary>
    static void Flush(Game game)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(P0, color, 4));
    }

    static ObjectId Cast(Game game, CardDefinition card)
    {
        Flush(game);
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{3}{W}", 4, 4);

    static CardDefinition Bear(string name = "Bear", params string[] subtypes) => Cards.Vanilla(name, "{1}{G}", 2, 2, subtypes);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int Counters(Game game, ObjectId id, string kind) => game.State.Object(id).CountersOf(kind);

    static int Drawn(Game game, PlayerId player, int since) => game.Log.Skip(since).OfType<Drew>().Count(x => x.Player == player);

    [Fact]
    public void AllNonlandPermanentsAreLegendary()
    {
        // Leyline of Singularity.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Assert.DoesNotContain("Legendary", Traits(game, bear).Supertypes ?? []);

        Put(game, Cards.Named("Leyline of Singularity"), 1);

        Assert.Contains("Legendary", Traits(game, bear).Supertypes);
        Assert.DoesNotContain("Legendary", Traits(game, forest).Supertypes ?? []);
    }

    [Fact]
    public void EnchantedPermanentIsLegendaryAndEnchantedLandIsSnow()
    {
        // In Bolas's Clutches; Glittering Frost.
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var forest = Put(game, Cards.Basic("Forest"), 0);

        Put(game, Cards.Named("In Bolas's Clutches"), 0, attachTo: bear);
        Put(game, Cards.Named("Glittering Frost"), 0, attachTo: forest);
        Settle(game);

        Assert.Contains("Legendary", Traits(game, bear).Supertypes);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Assert.Contains("Snow", Traits(game, forest).Supertypes);
    }

    [Fact]
    public void PermanentsWithIceCountersAreSnow()
    {
        // Rimefeather Owl: its power and toughness are the snow permanents on the battlefield.
        var game = Started();
        var owl = Put(game, Cards.Named("Rimefeather Owl"), 0);
        var bear = Put(game, Bear(), 0);
        var forest = Put(game, Cards.Basic("Forest"), 1);

        game.Emit(new CountersChanged(owl, "ice", 1));
        Assert.Equal(1, Traits(game, owl).Power);

        game.Emit(new CountersChanged(bear, "ice", 1));
        game.Emit(new CountersChanged(forest, "ice", 1));

        Assert.Contains("Snow", Traits(game, bear).Supertypes);
        Assert.Equal(3, Traits(game, owl).Power);
        Assert.Equal(3, Traits(game, owl).Toughness);
    }

    [Theory]
    [InlineData("Runed Stalactite", 3)]
    [InlineData("Stalactite Dagger", 3)]
    [InlineData("Arachnoform", 4)]
    public void WhatIsAttachedToIsEveryCreatureType(string name, int power)
    {
        // "Is every creature type", "is all creature types": Relic Vial sees a cleric in it.
        var game = Started();
        var vial = Put(game, Cards.Named("Relic Vial"), 0);
        var bear = Put(game, Bear(), 0);
        var cub = Put(game, Cub, 0);
        Assert.DoesNotContain(Traits(game, vial).Abilities, x => x is TriggeredAbility);

        Put(game, Cards.Named(name), 0, attachTo: bear);
        Settle(game);

        Assert.Equal(power, Traits(game, bear).Power);
        Assert.True(Traits(game, bear).HasKeyword("Changeling"));
        Assert.Contains(Traits(game, vial).Abilities, x => x is TriggeredAbility);
        Assert.DoesNotContain(Traits(game, cub).Keywords, x => x == "Changeling");
    }

    [Fact]
    public void UndercoverSkrullIsEveryCreatureTypeWithTwoCreatureCardsInTheGraveyard()
    {
        var game = Started();
        var skrull = Put(game, Cards.Named("Undercover Skrull"), 0);
        var power = Traits(game, skrull).Power;
        Assert.False(Traits(game, skrull).HasKeyword("Changeling"));

        Put(game, Bear(), 0, Zone.Graveyard);
        Put(game, Cub, 0, Zone.Graveyard);

        Assert.True(Traits(game, skrull).HasKeyword("Changeling"));
        Assert.Equal(power + 2, Traits(game, skrull).Power);
    }

    [Theory]
    [InlineData("Tajuru Paragon")]
    [InlineData("Veteran Adventurer")]
    [InlineData("Stonework Packbeast")]
    public void ItIsAlsoAClericRogueWarriorAndWizard(string name)
    {
        var game = Started();
        var party = Put(game, Cards.Named(name), 0);

        var subtypes = Traits(game, party).Subtypes;
        Assert.Contains("Cleric", subtypes);
        Assert.Contains("Rogue", subtypes);
        Assert.Contains("Warrior", subtypes);
        Assert.Contains("Wizard", subtypes);
        Assert.NotEmpty(subtypes.Except(["Cleric", "Rogue", "Warrior", "Wizard"]));
    }

    [Fact]
    public void SigilCaptainPutsCountersOnACreatureThatIsOneOne()
    {
        var game = Started();
        Put(game, Cards.Named("Sigil Captain"), 0);

        var cub = Put(game, Cub, 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Cub, 1);
        Settle(game);

        Assert.Equal(2, Counters(game, cub, "+1/+1"));
        Assert.Equal(0, Counters(game, bear, "+1/+1"));
        Assert.Equal(0, Counters(game, theirs, "+1/+1"));
    }

    [Fact]
    public void CryptbornHorrorEntersWithTheLifeOpponentsLostThisTurn()
    {
        var game = Started();
        game.ChangeLife(P1, -3, "test");
        game.ChangeLife(P0, -2, "test");

        var horror = Put(game, Cards.Named("Cryptborn Horror"), 0);

        Assert.Equal(3, Counters(game, horror, "+1/+1"));
    }

    [Fact]
    public void NightDealingsCountsDamageDealtToAnotherPlayer()
    {
        var game = Started();
        var dealings = Put(game, Cards.Named("Night Dealings"), 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear(), 1);

        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: false);
        Settle(game);
        Assert.Equal(2, Counters(game, dealings, "theft"));

        // Not what an opponent's source deals, nor what yours deals to a creature.
        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: false);
        game.DealDamage(bear, TargetRef.Of(theirs), 1, combat: false);
        Settle(game);
        Assert.Equal(2, Counters(game, dealings, "theft"));
    }

    [Theory]
    [InlineData("Melira's Keepers", "+1/+1", true, false)]
    [InlineData("Tatterkite", "-1/-1", true, false)]
    [InlineData("Melira, Sylvok Outcast", "-1/-1", false, true)]
    [InlineData("Melira, Sylvok Outcast", "+1/+1", false, false)]
    public void CountersCantBePutOnIt(string name, string kind, bool itself, bool yours)
    {
        var game = Started();
        var holder = Put(game, Cards.Named(name), 0);
        var mine = Put(game, Ox, 0);
        var theirs = Put(game, Ox, 1);

        foreach (var id in new[] { holder, mine, theirs })
            game.Emit(new CountersChanged(id, kind, 1));

        Assert.Equal(itself || yours ? 0 : 1, Counters(game, holder, kind));
        Assert.Equal(yours ? 0 : 1, Counters(game, mine, kind));
        Assert.Equal(1, Counters(game, theirs, kind));
    }

    [Fact]
    public void BlightbeetleKeepsCountersOffOpponentsCreatures()
    {
        var game = Started();
        Put(game, Cards.Named("Blightbeetle"), 0);
        var mine = Put(game, Ox, 0);
        var theirs = Put(game, Ox, 1);

        foreach (var id in new[] { mine, theirs })
        {
            game.Emit(new CountersChanged(id, "+1/+1", 2));
            game.Emit(new CountersChanged(id, "-1/-1", 1));
        }

        Assert.Equal(2, Counters(game, mine, "+1/+1"));
        Assert.Equal(0, Counters(game, theirs, "+1/+1"));
        Assert.Equal(1, Counters(game, theirs, "-1/-1"));
    }

    [Theory]
    [InlineData("Upwelling", 0, 2, 3, 0)]
    [InlineData("Upwelling", 1, 2, 3, 0)]
    [InlineData("Leyline Tyrant", 0, 2, 0, 0)]
    [InlineData("Electro, Assaulting Battery", 0, 2, 0, 0)]
    [InlineData("Leyline Tyrant", 1, 0, 0, 0)]
    [InlineData("Kruphix, God of Horizons", 0, 0, 0, 5)]
    [InlineData("Kruphix, God of Horizons", 1, 0, 0, 0)]
    public void UnspentManaIsKeptAsStepsAndPhasesEnd(string name, int controller, int red, int green, int colorless)
    {
        // "You don't lose unspent red mana", "players don't lose unspent mana", "that mana becomes colorless instead".
        var game = Started();
        Put(game, Cards.Named(name), controller);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Emit(new ManaAdded(P0, Color.Green, 3));

        game.PlayTurn(P0);

        var pool = game.State.Player(P0).Pool;
        Assert.Equal(red, pool.Of(Color.Red));
        Assert.Equal(green, pool.Of(Color.Green));
        Assert.Equal(colorless, pool.Colorless);
    }

    [Fact]
    public void TheLastAgniKaiKeepsRedManaUntilEndOfTurn()
    {
        var agent = new CastingAgent("The Last Agni Kai");
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), agent, new EagerAgent(false), 0);
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Ox, 0);
        var cub = Put(game, Cub, 1);
        Put(game, Cards.Named("The Last Agni Kai"), 0, Zone.Hand);

        game.PlayTurn(P0);

        // The 4/4 dealt the 1/1 three more than it took: three red mana, there through the turn's later steps and gone with the turn.
        Assert.Equal(Zone.Graveyard, game.State.Object(cub).Zone);
        Assert.Equal(3, agent.Red[Step.Main2]);
        Assert.Equal(3, agent.Red[Step.End]);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
    }

    [Theory]
    [InlineData("Grafdigger's Cage", true, true)]
    [InlineData("Kunoros, Hound of Athreos", true, false)]
    [InlineData("Soulless Jailer", true, false)]
    [InlineData("Weathered Runestone", true, true)]
    public void CreatureCardsInGraveyardsCantEnterTheBattlefield(string name, bool graveyards, bool libraries)
    {
        var game = Started();
        var dead = Put(game, Bear(), 0, Zone.Graveyard);
        var buried = Put(game, Bear(), 0, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        Put(game, Cards.Named(name), 1);

        game.MoveToZone(dead, Zone.Battlefield, P0);
        game.MoveToZone(buried, Zone.Battlefield, P0);
        game.MoveToZone(forest, Zone.Battlefield, P0);

        Assert.Equal(graveyards ? Zone.Graveyard : Zone.Battlefield, game.State.Object(dead).Zone);
        Assert.Equal(libraries ? Zone.Library : Zone.Battlefield, game.State.Object(buried).Zone);
        // A land card is no creature card, and Weathered Runestone names nonland cards; Soulless Jailer stops every permanent card.
        Assert.Equal(name == "Soulless Jailer" ? Zone.Graveyard : Zone.Battlefield, game.State.Object(forest).Zone);
        // From a hand, as ever.
        var cast = Put(game, Bear(), 0);
        Assert.Equal(Zone.Battlefield, game.State.Object(cast).Zone);
    }

    [Fact]
    public void ReanimateDoesNothingUnderGrafdiggersCage()
    {
        var game = Started();
        var dead = Put(game, Bear(), 0, Zone.Graveyard);
        Put(game, Cards.Named("Grafdigger's Cage"), 1);

        Cast(game, Cards.Named("Reanimate"));

        Assert.Equal(Zone.Graveyard, game.State.Object(dead).Zone);
    }

    [Fact]
    public void GiadaGivesEachOtherAngelACounterForEachAngelAlreadyThere()
    {
        var game = Started();
        var giada = Put(game, Cards.Named("Giada, Font of Hope"), 0);

        var first = Put(game, Bear("Seraph", "Angel"), 0);
        var second = Put(game, Bear("Cherub", "Angel"), 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear("Fallen", "Angel"), 1);

        Assert.Equal(1, Counters(game, first, "+1/+1"));
        Assert.Equal(2, Counters(game, second, "+1/+1"));
        Assert.Equal(0, Counters(game, bear, "+1/+1"));
        Assert.Equal(0, Counters(game, theirs, "+1/+1"));
        Assert.Equal(0, Counters(game, giada, "+1/+1"));
    }

    [Fact]
    public void GoldenRatioDrawsForEachDifferentPower()
    {
        var game = Started();
        Put(game, Cub, 0);
        Put(game, Bear(), 0);
        Put(game, Bear("Other bear"), 0);
        Put(game, Ox, 0);
        Put(game, Cards.Vanilla("Giant", "{4}{R}", 5, 5), 1);
        var hand = Hand(game, P0);

        Cast(game, Cards.Named("Golden Ratio"));

        Assert.Equal(hand + 3, Hand(game, P0));
    }

    [Theory]
    [InlineData("Baleful Stare", "Mountain", "{R}")]
    [InlineData("Withering Gaze", "Forest", "{G}")]
    public void ACardForEachCardOfThatLandTypeOrColorInTheRevealedHand(string name, string land, string cost)
    {
        var game = Started();
        Put(game, Cards.Basic(land), 1, Zone.Hand);
        Put(game, Cards.Basic(land), 1, Zone.Hand);
        Put(game, Cards.Vanilla("Colored", cost, 1, 1), 1, Zone.Hand);
        Put(game, Cards.Vanilla("Other", "{U}", 1, 1), 1, Zone.Hand);
        var hand = Hand(game, P0);

        Cast(game, Cards.Named(name));

        Assert.Equal(hand + 3, Hand(game, P0));
    }

    [Fact]
    public void SapphireCharmsDrawWaitsForTheNextTurnsUpkeep()
    {
        var agent = new Recording(new EagerAgent());
        var game = Started(agent);
        var before = game.Log.Count;

        Cast(game, Cards.Named("Sapphire Charm"));
        Assert.Equal(0, Drawn(game, P1, before));

        game.PlayTurn(P1);

        // The charm's card (this first turn of the game has no draw of its own), for the player targeted as the charm was cast.
        Assert.Equal(1, Drawn(game, P1, before));
        Assert.Equal(0, Drawn(game, P0, before));
        Assert.Single(agent.Asked.OfType<ChooseTargets>());
    }

    [Fact]
    public void LibraryOfLatNamsDrawWaitsForTheNextTurnsUpkeep()
    {
        var game = Started();
        var before = game.Log.Count;

        Cast(game, Cards.Named("Library of Lat-Nam"));
        Assert.Equal(0, Drawn(game, P0, before));

        game.PlayTurn(P1);

        Assert.Equal(3, Drawn(game, P0, before));
        Assert.Equal(0, Drawn(game, P1, before));
    }

    [Fact]
    public void IntoTheFiresSecondModeTradesCardsForThatManyPlusOne()
    {
        var game = Started(new EagerAgent(pick: 1));
        var hand = Hand(game, P0);
        var library = game.State.Player(P0).Library.Count;

        Cast(game, Cards.Named("Into the Fire"));

        Assert.Equal(hand + 1, Hand(game, P0));
        Assert.Equal(library - 1, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void QuintessentialKatanasTriggerUntapsAndGainsLife()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Quintessential Katana"), 0, attachTo: bear);
        game.Tap(bear);

        game.DealDamage(bear, TargetRef.Of(P1), 3, combat: true);
        Settle(game);

        Assert.False(game.State.Object(bear).Tapped);
        Assert.Equal(22, Life(game, P0));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void RelicVialDrainsWhileYouControlACleric()
    {
        var game = Started();
        Put(game, Cards.Named("Relic Vial"), 0);
        var bear = Put(game, Bear(), 0);
        var cub = Put(game, Cub, 0);

        game.MoveToZone(cub, Zone.Graveyard);
        Settle(game);
        Assert.Equal(20, Life(game, P1));

        Put(game, Bear("Priest", "Cleric"), 0);
        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);

        Assert.Equal(19, Life(game, P1));
        Assert.Equal(21, Life(game, P0));
    }

    [Fact]
    public void NinjasBladesMakeANinjaThatDrawsDiscardsAndDrains()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Ninja's Blades"), 0, attachTo: bear);
        Assert.Contains("Ninja", Traits(game, bear).Subtypes);
        Assert.Contains("Bear", Traits(game, Put(game, Bear("Bear", "Bear"), 0)).Subtypes);
        Assert.Equal(3, Traits(game, bear).Power);

        // An empty hand and a four-mana card on top: it is drawn, discarded, and the player dealt damage loses 4.
        foreach (var card in game.State.Player(P0).Hand)
            game.MoveToZone(card, Zone.Exile);
        var ox = Put(game, Ox, 0, Zone.Library);

        game.DealDamage(bear, TargetRef.Of(P1), 3, combat: true);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
        Assert.Equal(20 - 3 - 4, Life(game, P1));
        Assert.Equal(20, Life(game, P0));
    }

    [Fact]
    public void SkeletalSwarmingPumpsEachSkeletonByTheOthers()
    {
        var game = Started();
        Put(game, Cards.Named("Skeletal Swarming"), 0);
        var skeletons = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Vanilla("Bones", "{B}", 1, 1, "Skeleton"), 0)).ToList();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Vanilla("Bones", "{B}", 1, 1, "Skeleton"), 1);

        foreach (var skeleton in skeletons)
        {
            Assert.Equal(3, Traits(game, skeleton).Power);
            Assert.Equal(1, Traits(game, skeleton).Toughness);
            Assert.True(Traits(game, skeleton).HasKeyword("Trample"));
        }
        Assert.Equal(2, Traits(game, bear).Power);
        Assert.False(Traits(game, bear).HasKeyword("Trample"));
    }

    [Fact]
    public void LaughingJasperFlintMakesMercenariesOfCreaturesYouDontOwn()
    {
        var game = Started();
        Put(game, Cards.Named("Laughing Jasper Flint"), 0);
        var mine = Put(game, Bear(), 0);
        var stolen = Put(game, Bear(), 1, controller: 0);
        var theirs = Put(game, Bear(), 1);

        Assert.Contains("Mercenary", Traits(game, stolen).Subtypes);
        Assert.DoesNotContain("Mercenary", Traits(game, mine).Subtypes);
        Assert.DoesNotContain("Mercenary", Traits(game, theirs).Subtypes);
    }

    [Fact]
    public void InfiniteCourseworkTapsTheEnchantedCreature()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);

        Put(game, Cards.Named("Infinite Coursework"), 0, attachTo: bear);
        Settle(game);

        Assert.True(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void ACountSeesWhatAnUnconditionalStaticSaysALandIs()
    {
        // Nightmare counts the swamps you control; under Urborg, Tomb of Yawgmoth every land is one.
        var game = Started();
        var nightmare = Put(game, Cards.Named("Nightmare"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Plains"), 1);
        Assert.Equal(0, Traits(game, nightmare).Power);

        Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 1);

        Assert.Equal(2, Traits(game, nightmare).Power);
        Assert.Equal(2, Traits(game, nightmare).Toughness);
    }

    [Theory]
    [InlineData("Crimson Muckwader", "Urborg, Tomb of Yawgmoth", 1, 1)]
    [InlineData("Kird Ape", "Prismatic Omen", 1, 2)]
    public void AConditionSeesWhatAnUnconditionalStaticSaysALandIs(string name, string land, int power, int toughness)
    {
        // "As long as you control a swamp", "… a forest", with only a plains: one once the other card says what lands are.
        var game = Started();
        var creature = Put(game, Cards.Named(name), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var before = Traits(game, creature);

        Put(game, Cards.Named(land), 0);

        Assert.Equal(before.Power + power, Traits(game, creature).Power);
        Assert.Equal(before.Toughness + toughness, Traits(game, creature).Toughness);
    }

    [Fact]
    public void APumpForEachSeesWhatAnUnconditionalStaticSaysALandIs()
    {
        // Blanchwood Armor: +1/+1 for each forest you control.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Blanchwood Armor"), 0, attachTo: bear);
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Assert.Equal(3, Traits(game, bear).Power);

        Put(game, Cards.Named("Prismatic Omen"), 0);

        Assert.Equal(5, Traits(game, bear).Power);
        Assert.Equal(5, Traits(game, bear).Toughness);
    }

    [Fact]
    public void SakikoAddsThatMuchMana()
    {
        // "Whenever a creature you control deals combat damage to a player, add that much {g}."
        var game = Started();
        Put(game, Cards.Named("Sakiko, Mother of Summer"), 0);
        var ox = Put(game, Ox, 0);

        game.DealDamage(ox, TargetRef.Of(P1), 4, combat: true);
        Settle(game);

        Assert.Equal(4, game.State.Player(P0).Pool.Of(Color.Green));
    }

    [Fact]
    public void RaphaelAddsThatMuchManaWhenDealtDamage()
    {
        var game = Started();
        var raphael = Put(game, Cards.Named("Raphael, Ninja Destroyer"), 0);
        var bear = Put(game, Bear(), 1);

        game.DealDamage(bear, TargetRef.Of(raphael), 2, combat: false);
        Settle(game);

        Assert.Equal(2, game.State.Player(P0).Pool.Of(Color.Red));
    }

    [Fact]
    public void ManaSeismAddsAManaForEachLandSacrificed()
    {
        var game = Started();
        var lands = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Forest"), 0)).ToList();
        Flush(game);
        var colorless = game.State.Player(P0).Pool.Colorless;
        var seism = Put(game, Cards.Named("Mana Seism"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == seism), P0);
        var afterPaying = game.State.Player(P0).Pool.Colorless;
        Settle(game);

        Assert.All(lands, x => Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone));
        Assert.Equal(afterPaying + 3, game.State.Player(P0).Pool.Colorless);
        Assert.True(colorless >= 0);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Arachnoform", "Baleful Stare", "Blightbeetle", "Cryptborn Horror", "Electro, Assaulting Battery", "Giada, Font of Hope", "Glittering Frost", "Golden Ratio",
                     "Grafdigger's Cage", "In Bolas's Clutches", "Infinite Coursework", "Into the Fire", "Kruphix, God of Horizons", "Kunoros, Hound of Athreos", "Laughing Jasper Flint",
                     "Leyline Tyrant", "Leyline of Singularity", "Library of Lat-Nam", "Melira's Keepers", "Melira, Sylvok Outcast", "Night Dealings", "Ninja's Blades", "Quintessential Katana",
                     "Relic Vial", "Rimefeather Owl", "Runed Stalactite", "Sapphire Charm", "Sigil Captain", "Skeletal Swarming", "Soulless Jailer", "Stalactite Dagger", "Stonework Packbeast",
                     "Tajuru Paragon", "Tatterkite", "The Last Agni Kai", "Undercover Skrull", "Upwelling", "Veteran Adventurer", "Weathered Runestone", "Withering Gaze",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
