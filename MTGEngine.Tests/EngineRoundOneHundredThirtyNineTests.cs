namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty-nine: cloak, a library position chosen by the owner, mana of different colors,
/// all colors, losing all creature types, no longer suspected, phasing triggers, a process repeated, "choose any target",
/// creatures that enter without being cast, epic, and a type change that reaches spells and cards elsewhere.
/// </summary>
public sealed class EngineRoundOneHundredThirtyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; says yes (only so many times, when told), a number and a choice as told; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0, int? number = null, int? yeses = null) : IDecisionMaker
    {
        int _left = yeses ?? int.MaxValue;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes && _left-- > 0),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>A game in the first player's first main phase; the first player says yes (so many times, when told), the second no.</summary>
    static Game Started(int pick = 0, int? number = null, int? yeses = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(true, pick, number, yeses), new EagerAgent(false), 0);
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

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source, int index = 0)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && x.Index == index), P0);
        Settle(game);
    }

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static void Suspect(Game game, ObjectId id) =>
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, ["Menace"], null, Restrictions: ["Block", "Suspected"])));

    [Fact]
    public void HideInPlainSightCloaksTwoOfTheTopFive()
    {
        // "Look at the top five cards of your library, cloak two of them, and put the rest on the bottom of your library in a random order."
        var game = Started();
        Lands(game, "Forest", 4);
        for (var i = 0; i < 5; i++)
            Put(game, Ox, 0, Zone.Library);
        Cast(game, Cards.Named("Hide in Plain Sight"));
        var cloaked = game.State.Battlefield.Where(x => x.FaceDown).ToList();
        Assert.Equal(2, cloaked.Count);
        foreach (var each in cloaked)
        {
            var traits = Characteristics.Of(game.State, each);
            Assert.Equal((2, 2), (traits.Power, traits.Toughness));
            Assert.True(traits.HasKeyword("Ward"));
        }
    }

    [Fact]
    public void CrypticCoatCloaksTheTopCardAndIsAttachedToIt()
    {
        // "When this Equipment enters, cloak the top card of your library, then attach this Equipment to it." "Equipped creature gets +1/+0 and can't be blocked."
        var game = Started();
        Lands(game, "Island", 3);
        var top = Put(game, Ox, 0, Zone.Library);
        var coat = Cast(game, Cards.Named("Cryptic Coat"));
        Assert.True(game.State.Object(top) is { Zone: Zone.Battlefield, FaceDown: true });
        Assert.Equal(top, game.State.Object(coat).AttachedTo);
        Assert.Equal(3, Traits(game, top).Power);
    }

    [Fact]
    public void AManifestedCardHasNoWard()
    {
        var game = Started();
        var top = Put(game, Ox, 0, Zone.Library);
        game.Manifest(top, P0);
        Assert.True(game.State.Object(top).FaceDown);
        Assert.False(Traits(game, top).HasKeyword("Ward"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LostDaysPutsItSecondFromTheTopOrOnTheBottom(bool mine)
    {
        // "The owner of target creature or enchantment puts it into their library second from the top or on the bottom. You create a Clue token."
        var game = Started();
        Lands(game, "Island", 5);
        var creature = Put(game, Ox, mine ? 0 : 1);
        Cast(game, Cards.Named("Lost Days"));
        var library = game.State.Player(mine ? P0 : P1).Library;
        // The first player says yes to "second from the top"; the second says no.
        Assert.Equal(creature, mine ? library[1] : library[^1]);
        Assert.Contains(game.State.Battlefield, x => x.Controller == P0 && x.Card.Name == "Clue");
    }

    [Fact]
    public void FiremindVesselAddsTwoManaOfDifferentColors()
    {
        // "{T}: Add two mana of different colors."
        var game = Started();
        var vessel = Put(game, Cards.Named("Firemind Vessel"), 0);
        game.Emit(new Untapped(vessel));
        Activate(game, vessel, 1);
        var pool = game.State.Player(P0).Pool;
        Assert.Equal(2, pool.Total);
        Assert.Equal(2, pool.Colored.Count(x => x.Value == 1));
    }

    [Fact]
    public void TransguildCourierIsAllColors()
    {
        var game = Started();
        var courier = Put(game, Cards.Named("Transguild Courier"), 0);
        Assert.Equal(5, Traits(game, courier).Colors.Count);
    }

    [Fact]
    public void ScrapbasketBecomesAllColorsUntilEndOfTurn()
    {
        // "{1}: This creature becomes all colors until end of turn."
        var game = Started();
        Lands(game, "Forest", 1);
        var basket = Put(game, Cards.Named("Scrapbasket"), 0);
        Assert.Empty(Traits(game, basket).Colors);
        Activate(game, basket);
        Assert.Equal(5, Traits(game, basket).Colors.Count);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.Empty(Traits(game, basket).Colors);
    }

    [Fact]
    public void NamelessInversionTakesAwayEveryCreatureType()
    {
        // "Target creature gets +3/-3 and loses all creature types until end of turn."
        var game = Started();
        Lands(game, "Swamp", 2);
        var scout = Put(game, Cards.Vanilla("Scout", "{1}{G}", 2, 4, "Elf", "Warrior"), 1);
        Cast(game, Cards.Named("Nameless Inversion"));
        var traits = Traits(game, scout);
        Assert.Equal((5, 1), (traits.Power, traits.Toughness));
        Assert.Empty(traits.Subtypes);
        Assert.True(traits.IsCreature);
    }

    [Fact]
    public void AmoeboidChangelingTakesAwayAChangelingsTypes()
    {
        // "{T}: Target creature loses all creature types until end of turn."
        var game = Started();
        var mine = Put(game, Cards.Named("Amoeboid Changeling"), 0);
        var theirs = Put(game, Cards.Named("Amoeboid Changeling"), 1);
        Assert.True(Traits(game, theirs).HasKeyword("Changeling"));
        Activate(game, mine, 2);
        Assert.False(Traits(game, theirs).HasKeyword("Changeling"));
        Assert.True(Traits(game, mine).HasKeyword("Changeling"));
    }

    [Fact]
    public void AbsolvingLammasuClearsEverySuspect()
    {
        // "When this creature enters, all suspected creatures are no longer suspected."
        var game = Started();
        Lands(game, "Plains", 5);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Ox, 1);
        Suspect(game, mine);
        Suspect(game, theirs);
        Assert.True(Traits(game, theirs).HasKeyword("Menace"));
        Cast(game, Cards.Named("Absolving Lammasu"));
        Assert.False(Traits(game, mine).HasKeyword("Menace"));
        Assert.False(Traits(game, theirs).HasKeyword("Menace"));
        Assert.DoesNotContain(game.State.Temporary, x => x.Restrictions?.Contains("Suspected") == true);
    }

    [Fact]
    public void AirtightAlibiClearsTheCreatureItEnchants()
    {
        // "When this Aura enters, untap enchanted creature. It gains hexproof until end of turn. If it's suspected, it's no longer suspected."
        var game = Started();
        Lands(game, "Forest", 3);
        var mine = Put(game, Cub, 0);
        Suspect(game, mine);
        game.Emit(new Tapped(mine, null));
        Cast(game, Cards.Named("Airtight Alibi"));
        Assert.False(game.State.Object(mine).Tapped);
        Assert.False(Traits(game, mine).HasKeyword("Menace"));
        Assert.True(Traits(game, mine).HasKeyword("Hexproof"));
    }

    [Fact]
    public void TeferisImpDiscardsAsItPhasesOutAndDrawsAsItPhasesIn()
    {
        // "Whenever this creature phases out, discard a card." "Whenever this creature phases in, draw a card."
        var game = Started();
        var imp = Put(game, Cards.Named("Teferi's Imp"), 0);
        Put(game, Cub, 0, Zone.Hand);
        Put(game, Cub, 0, Zone.Hand);
        game.Emit(new PhaseChanged(imp, true));
        Settle(game);
        Assert.Single(game.State.Player(P0).Hand);
        game.Emit(new PhaseChanged(imp, false));
        Settle(game);
        Assert.Equal(2, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void WarpingWurmGrowsAsItPhasesIn()
    {
        // "Whenever this creature phases in, put a +1/+1 counter on it."
        var game = Started();
        var wurm = Put(game, Cards.Named("Warping Wurm"), 0);
        game.Emit(new PhaseChanged(wurm, true));
        Settle(game);
        Assert.Equal(0, game.State.Object(wurm).CountersOf("+1/+1"));
        game.Emit(new PhaseChanged(wurm, false));
        Settle(game);
        Assert.Equal(1, game.State.Object(wurm).CountersOf("+1/+1"));
    }

    [Fact]
    public void RemorselessPunishmentIsDoneTwice()
    {
        // "Target opponent loses 5 life unless that player discards two cards or sacrifices a creature or planeswalker of their choice. Repeat this process once."
        var game = Started();
        Lands(game, "Swamp", 5);
        var life = game.State.Player(P1).Life;
        Cast(game, Cards.Named("Remorseless Punishment"));
        Assert.Equal(life - 10, game.State.Player(P1).Life);
    }

    [Fact]
    public void AdNauseamIsRepeatedForAsLongAsItsCasterSaysSo()
    {
        // "Reveal the top card of your library and put that card into your hand. You lose life equal to its mana value. You may repeat this process any number of times."
        var game = Started(yeses: 2);
        Lands(game, "Swamp", 5);
        Put(game, Cub, 0, Zone.Library);
        Put(game, Ox, 0, Zone.Library);
        Put(game, Cub, 0, Zone.Library);
        Put(game, Ox, 0, Zone.Library);
        var life = game.State.Player(P0).Life;
        Cast(game, Cards.Named("Ad Nauseam"));
        // Ox, Cub, Ox: twice more after the first.
        Assert.Equal(3, game.State.Player(P0).Hand.Count);
        Assert.Equal(life - 5, game.State.Player(P0).Life);
    }

    [Fact]
    public void BlastOfGeniusDealsTheDiscardedCardsManaValueToWhatWasChosen()
    {
        // "Choose any target. Draw three cards, then discard a card. Blast of Genius deals damage equal to the discarded card's mana value to that permanent or player."
        var game = Started();
        Lands(game, "Island", 6);
        foreach (var land in game.State.Battlefield.Where(x => x.Controller == P0).Take(1).ToList())
            game.MoveToZone(land.Id, Zone.Graveyard);
        Lands(game, "Mountain", 1);
        for (var i = 0; i < 3; i++)
            Put(game, Ox, 0, Zone.Library);
        var life = game.State.Player(P1).Life;
        Cast(game, Cards.Named("Blast of Genius"));
        Assert.Equal(2, game.State.Player(P0).Hand.Count);
        Assert.Equal(life - 2, game.State.Player(P1).Life);
    }

    [Fact]
    public void ContainmentPriestExilesACreatureThatWasntCast()
    {
        // "If a nontoken creature would enter and it wasn't cast, exile it instead."
        var game = Started();
        Lands(game, "Forest", 1);
        Put(game, Cards.Named("Containment Priest"), 0);
        var put = Put(game, Cub, 1);
        Assert.Equal(Zone.Exile, game.State.Object(put).Zone);
        var cast = Cast(game, Cub);
        Assert.Equal(Zone.Battlefield, game.State.Object(cast).Zone);
        var token = game.CreateCopyToken(Cub, P0);
        Assert.Equal(Zone.Battlefield, game.State.Object(token).Zone);
        var land = Put(game, Cards.Basic("Forest"), 0);
        Assert.Equal(Zone.Battlefield, game.State.Object(land).Zone);
    }

    [Fact]
    public void HallowedMoonlightExilesThemUntilEndOfTurn()
    {
        // "Until end of turn, if a creature would enter and it wasn't cast, exile it instead. Draw a card."
        var game = Started();
        Lands(game, "Plains", 2);
        Cast(game, Cards.Named("Hallowed Moonlight"));
        Assert.Single(game.State.Player(P0).Hand);
        var put = Put(game, Cub, 1);
        Assert.Equal(Zone.Exile, game.State.Object(put).Zone);
        var token = game.CreateCopyToken(Cub, P0);
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == token);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        var later = Put(game, Cub, 1);
        Assert.Equal(Zone.Battlefield, game.State.Object(later).Zone);
    }

    [Fact]
    public void EndlessSwarmIsEpic()
    {
        // "Create a 1/1 green Snake creature token for each card in your hand. Epic."
        var game = Started();
        Lands(game, "Forest", 8);
        Put(game, Cub, 0, Zone.Hand);
        Put(game, Cub, 0, Zone.Hand);
        Cast(game, Cards.Named("Endless Swarm"));
        int Snakes() => game.State.Battlefield.Count(x => x.Card.Subtypes.Contains("Snake"));
        Assert.Equal(2, Snakes());
        // For the rest of the game, you can't cast spells.
        Assert.Empty(game.LegalActions(P0).OfType<CastSpell>());
        // At the beginning of each of your upkeeps, it happens again.
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(2, Snakes());
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(4, Snakes());
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(6, Snakes());
    }

    [Fact]
    public void ConspiracyReachesSpellsAndCardsElsewhere()
    {
        // "Creatures you control are the chosen type. The same is true for creature spells you control and creature cards you own that aren't on the battlefield."
        var game = Started();
        Lands(game, "Swamp", 5);
        var conspiracy = Cast(game, Cards.Named("Conspiracy"));
        var type = game.State.Object(conspiracy).Chosen("CreatureType");
        Assert.NotNull(type);
        var here = Put(game, Cub, 0);
        var inHand = Put(game, Cub, 0, Zone.Hand);
        var inGraveyard = Put(game, Ox, 0, Zone.Graveyard);
        var theirs = Put(game, Cub, 1, Zone.Hand);
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Assert.Contains(type, Traits(game, here).Subtypes);
        Assert.Contains(type, Traits(game, inHand).Subtypes);
        Assert.Contains(type, Traits(game, inGraveyard).Subtypes);
        Assert.DoesNotContain(type, Traits(game, theirs).Subtypes);
        Assert.DoesNotContain(type, Traits(game, land).Subtypes);
    }

    [Fact]
    public void EncroachingMycosynthMakesPermanentCardsElsewhereArtifacts()
    {
        // "Nonland permanents you control are artifacts in addition to their other types. The same is true for permanent spells you control and nonland permanent cards you own that aren't on the battlefield."
        var game = Started();
        Put(game, Cards.Named("Encroaching Mycosynth"), 0);
        var here = Put(game, Cub, 0);
        var inHand = Put(game, Cub, 0, Zone.Hand);
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var sorcery = Put(game, Cards.Named("Lost Days"), 0, Zone.Hand);
        Assert.Contains("Artifact", Traits(game, here).Types);
        Assert.Contains("Artifact", Traits(game, inHand).Types);
        Assert.Contains("Creature", Traits(game, inHand).Types);
        Assert.DoesNotContain("Artifact", Traits(game, land).Types);
        Assert.DoesNotContain("Artifact", Traits(game, sorcery).Types);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Absolving Lammasu", "Ad Nauseam", "Airtight Alibi", "Amoeboid Changeling", "Arcane Adaptation", "Blast of Genius", "Claim Jumper", "Conspiracy", "Containment Priest", "Cryptic Coat",
                     "Deadly Complication", "Ego Erasure", "Encroaching Mycosynth", "Endless Swarm", "Enduring Ideal", "Erratic Explosion", "Eternal Dominion", "Etrata, Deadly Fugitive", "Firemind Vessel",
                     "Forbidden Ritual", "Guild Globe", "Hallowed Moonlight", "Hide in Plain Sight", "Interplanar Beacon", "Kindle the Carnage", "Leyline of Transformation", "Leyline of the Guildpact", "Lost Days",
                     "Nameless Inversion", "Neverending Torment", "Remorseless Punishment", "Riddle of Lightning", "Scrapbasket", "Shimmering Efreet", "Sphinx of the Guildpact", "Tam, Mindful First-Year",
                     "Teferi's Imp", "Temporal Cleansing", "The Kami War // O-Kagachi Made Manifest", "Transguild Courier", "Trickster's Stratagem", "Undying Flames", "Vannifar, Evolved Enigma", "Warping Wurm",
                     "Zimone and Dina",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
