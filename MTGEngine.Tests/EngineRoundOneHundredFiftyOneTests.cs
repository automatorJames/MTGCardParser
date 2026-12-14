using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty-one: modes bought with pawprints, some chosen more than once; list sentences
/// rewritten by hand (protection from three things, keywords after a reminder, a quoted ability's second half, two
/// permissions in one sentence); "that library"; a number chosen between two bounds; and players who have hexproof or
/// shroud.
/// </summary>
public sealed class EngineRoundOneHundredFiftyOneTests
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

    /// <summary>Answers "choose one" from a script and then with the first option, takes the targets it hasn't taken before first, and says yes.</summary>
    sealed class ScriptedAgent(params int[] picks) : IDecisionMaker
    {
        readonly Queue<int> _picks = new(picks);
        readonly HashSet<TargetRef> _taken = [];

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => Take(state, targets),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(Math.Min(_picks.Count > 0 ? _picks.Dequeue() : 0, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };

        DecisionResponse Take(GameState state, ChooseTargets targets)
        {
            var chosen = targets.Candidates
                .OrderBy(x => _taken.Contains(x) ? 1 : 0)
                .ThenBy(x => x.IsAbility ? 0 : x.IsPlayer ? 1 : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                .Take(targets.Max)
                .ToList();
            _taken.UnionWith(chosen);
            return DecisionResponse.Of(chosen);
        }
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static CardDefinition Colored(Color color) => new(color.ToString(), ManaCost.Parse("{2}"), [], ["Creature"], ["Elemental"], 2, 2, null, [], [], [color]);

    [Fact]
    public void SeasonOfTheBurrowSpendsFivePawprintsOnOneMode()
    {
        // "{P} — Create a 1/1 white Rabbit creature token", five times over.
        var game = Started();
        Flush(game);

        Cast(game, Cards.Named("Season of the Burrow"));

        Assert.Equal(5, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsToken && x.Card.Subtypes.Contains("Rabbit")));
    }

    [Fact]
    public void SeasonOfTheBurrowsRepeatedModeTakesATargetEachTime()
    {
        // "{P}{P} — Exile target nonland permanent. Its controller draws a card", twice, and a Rabbit with the fifth pawprint.
        var game = Started(new ScriptedAgent(1, 1, 0));
        var bear = Put(game, Bear(), 1);
        var ox = Put(game, Ox, 1);
        var hand = Hand(game, P1);
        Flush(game);

        Cast(game, Cards.Named("Season of the Burrow"));

        Assert.Equal(Zone.Exile, Where(game, bear));
        Assert.Equal(Zone.Exile, Where(game, ox));
        Assert.Equal(hand + 2, Hand(game, P1));
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsToken));
    }

    [Fact]
    public void SeasonOfWeavingDoesItsModesInTheOrderPrinted()
    {
        // The three-pawprint mode chosen first, the two-pawprint one second: the copy is made before everything is returned.
        var game = Started(new ScriptedAgent(2, 1));
        var bear = Put(game, Bear(), 0);
        Flush(game);

        Cast(game, Cards.Named("Season of Weaving"));

        Assert.Equal(Zone.Hand, Where(game, bear));
        Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.Card.IsToken && x.Card.Name == "Bear");
    }

    [Fact]
    public void SeasonOfLossSacrificesTwiceAndThenDrains()
    {
        // {P} twice — each player sacrifices a creature; {P}{P}{P} — each opponent loses life for the creature cards in your graveyard.
        var game = Started(new ScriptedAgent(0, 0, 2));
        Put(game, Bear(), 0);
        Put(game, Bear(), 0);
        Put(game, Bear(), 1);
        Put(game, Bear(), 1);
        Flush(game);

        Cast(game, Cards.Named("Season of Loss"));

        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.IsCreature);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(20, Life(game, P0));
    }

    [Fact]
    public void SeasonOfGatheringPutsTwoCountersAndDrawsForThePower()
    {
        var game = Started(new ScriptedAgent(0, 0, 2));
        var bear = Put(game, Bear(), 0);
        Flush(game);
        var season = Put(game, Cards.Named("Season of Gathering"), 0, Zone.Hand);
        var hand = Hand(game, P0);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == season), P0);
        Settle(game);

        Assert.Equal(2, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.True(Traits(game, bear).HasKeyword("Trample"));
        Assert.Equal(hand - 1 + 4, Hand(game, P0));
    }

    [Theory]
    [InlineData("Vampire", true)]
    [InlineData("Werewolf", true)]
    [InlineData("Zombie", true)]
    [InlineData("Human", false)]
    public void EliteInquisitorIsProtectedFromThreeKinds(string subtype, bool protectedFrom)
    {
        var game = Started();
        var inquisitor = Put(game, Cards.Named("Elite Inquisitor"), 0);
        var other = Put(game, Bear("Stranger", subtype), 1);

        Assert.Equal(protectedFrom, Keywords.ProtectedFrom(game.State, game.State.Object(inquisitor), Traits(game, inquisitor), game.State.Object(other)));
    }

    [Theory]
    [InlineData(Color.Blue, true)]
    [InlineData(Color.Black, true)]
    [InlineData(Color.Red, true)]
    [InlineData(Color.White, false)]
    [InlineData(Color.Green, false)]
    public void OversoulOfDuskIsProtectedFromThreeColors(Color color, bool protectedFrom)
    {
        var game = Started();
        var oversoul = Put(game, Cards.Named("Oversoul of Dusk"), 0);
        var other = Put(game, Colored(color), 1);

        Assert.Equal(protectedFrom, Keywords.ProtectedFrom(game.State, game.State.Object(oversoul), Traits(game, oversoul), game.State.Object(other)));
    }

    [Fact]
    public void SkyhunterProwlerHasBothKeywords()
    {
        var game = Started();
        var prowler = Put(game, Cards.Named("Skyhunter Prowler"), 0);

        Assert.True(Traits(game, prowler).HasKeyword("Flying"));
        Assert.True(Traits(game, prowler).HasKeyword("Vigilance"));
    }

    [Fact]
    public void OnSerrasWingsGivesAllThreeKeywords()
    {
        // "Enchanted creature is legendary, gets +1/+1, and has flying, vigilance, and lifelink."
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var wings = Put(game, Cards.Named("On Serra's Wings"), 0, attachTo: bear);
        var traits = Traits(game, bear);

        Assert.Contains("Legendary", traits.Supertypes);
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Flying") && traits.HasKeyword("Vigilance") && traits.HasKeyword("Lifelink"));
        Assert.False(Traits(game, wings).HasKeyword("Lifelink"));
    }

    [Fact]
    public void LushGrowthMakesItsLandAMountainForestAndPlains()
    {
        var game = Started();
        var island = Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Named("Lush Growth"), 0, attachTo: island);
        var subtypes = Traits(game, island).Subtypes;

        Assert.True(subtypes.Contains("Mountain") && subtypes.Contains("Forest") && subtypes.Contains("Plains"));
        Assert.DoesNotContain("Island", subtypes);
    }

    [Fact]
    public void ShalaiGivesHexproofToYouYourPlaneswalkersAndYourOtherCreatures()
    {
        var game = Started();
        var shalai = Put(game, Cards.Named("Shalai, Voice of Plenty"), 0);
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear(), 1);

        Assert.True(Traits(game, jace).HasKeyword("Hexproof"));
        Assert.True(Traits(game, bear).HasKeyword("Hexproof"));
        Assert.False(Traits(game, shalai).HasKeyword("Hexproof"));
        Assert.False(Traits(game, theirs).HasKeyword("Hexproof"));
        Assert.False(Game.Targetable(game.State, P0, P1));
        Assert.True(Game.Targetable(game.State, P0, P0));
        Assert.True(Game.Targetable(game.State, P1, P0));
    }

    [Fact]
    public void AnOpponentsHexproofLeavesAShockOnlyItsCaster()
    {
        // Witchbane Orb: "You have hexproof." With no creature to aim at, the Shock can only be turned on its caster.
        var game = Started();
        Put(game, Cards.Named("Witchbane Orb"), 1);
        Flush(game);

        Cast(game, Cards.Named("Shock"));

        Assert.Equal(20, Life(game, P1));
        Assert.Equal(18, Life(game, P0));
    }

    [Fact]
    public void YourOwnShroudKeepsYourOwnSpellsOffYou()
    {
        // Ivory Mask: "You have shroud."
        var game = Started();
        Put(game, Cards.Named("Ivory Mask"), 0);
        Put(game, Cards.Named("Witchbane Orb"), 1);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Flush(game);

        Assert.False(CanCast(game, shock));
    }

    [Fact]
    public void GildedLightGivesShroudForTheTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Witchbane Orb"), 1);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Flush(game);
        Assert.True(CanCast(game, shock));

        Cast(game, Cards.Named("Gilded Light"));
        Assert.False(CanCast(game, shock));

        NextTurn(game, P1);
        Flush(game);
        Assert.True(CanCast(game, shock));
    }

    [Fact]
    public void HoldForRansomLetsTheCreaturesControllerPayItOff()
    {
        // "Enchanted creature can't attack or block and has '{7}: Hold for Ransom's controller sacrifices it and draws a card. Activate
        // only as a sorcery.'": the ransom paid, the aura's controller sacrifices the aura and draws (round 813; it had been the creature).
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var hold = Put(game, Cards.Named("Hold for Ransom"), 0, attachTo: bear);
        Flush(game, 1);
        Flush(game, 1);
        Assert.False(CanActivate(game, bear, P1));

        NextTurn(game, P1);
        Flush(game, 1);
        Flush(game, 1);
        var (hand, mine) = (Hand(game, P1), Hand(game, P0));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == bear), P1);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, hold));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(hand, Hand(game, P1));
        Assert.Equal(mine + 1, Hand(game, P0));
    }

    [Fact]
    public void SkygamesGivesItsLandAnAbilityForItsControllersMainPhaseOnly()
    {
        // "Enchanted land has '{T}: Target creature gains flying until end of turn. Activate only as a sorcery.'"
        var game = Started();
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Named("Skygames"), 0, attachTo: forest);
        var bear = Put(game, Bear(), 1);
        Assert.True(CanActivate(game, forest));

        NextTurn(game, P1);
        Assert.False(CanActivate(game, forest));

        NextTurn(game, P0);
        Activate(game, forest);
        Assert.True(Traits(game, bear).HasKeyword("Flying"));
    }

    [Fact]
    public void TouchOfVitaesUntapIsActivatedOnlyOnce()
    {
        // "Until end of turn, target creature gains haste and '{0}: Untap this creature. Activate only once.'"
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Flush(game);
        Cast(game, Cards.Named("Touch of Vitae"));
        game.Emit(new Tapped(bear));
        Assert.True(Traits(game, bear).HasKeyword("Haste"));

        Activate(game, bear);
        Assert.False(game.State.Object(bear).Tapped);

        game.Emit(new Tapped(bear));
        Assert.False(CanActivate(game, bear));
    }

    [Fact]
    public void AMercenaryTokensAbilityIsForItsControllersMainPhaseOnly()
    {
        // "Create a 1/1 red Mercenary creature token with '{T}: Target creature you control gets +1/+0 until end of turn. Activate only as a sorcery.'"
        var game = Started();
        Put(game, Cards.Named("Lassoed by the Law"), 0);
        Settle(game);
        var token = game.State.Battlefield.Single(x => x.Card.IsToken && x.Card.Subtypes.Contains("Mercenary")).Id;
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(CanActivate(game, token));

        NextTurn(game, P1);
        Assert.False(CanActivate(game, token));

        NextTurn(game, P0);
        Activate(game, token);
        Assert.Equal(2, Traits(game, token).Power);
    }

    [Fact]
    public void RedMagesRapierGivesItsCreatureTheTriggerAndTheType()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Red Mage's Rapier"), 0, attachTo: bear);
        Flush(game);
        Assert.Contains("Wizard", Traits(game, bear).Subtypes);
        Assert.Equal(2, Traits(game, bear).Power);

        Cast(game, Cards.Named("Shock"));

        Assert.Equal((4, 2), (Traits(game, bear).Power, Traits(game, bear).Toughness));
    }

    [Fact]
    public void RadhaPlaysLandsFromTheTopOfTheLibrary()
    {
        var game = Started();
        Assert.DoesNotContain(game.LegalActions(P0).OfType<PlayLand>(), x => Where(game, x.Card) == Zone.Library);

        Put(game, Cards.Named("Radha, Heart of Keld"), 0);

        Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => Where(game, x.Card) == Zone.Library);
    }

    [Fact]
    public void UnderrealmLichTurnsADrawIntoThreeCardsLookedAt()
    {
        // "If you would draw a card, instead look at the top three cards of your library, then put one into your hand and the rest into your graveyard."
        var game = Started();
        Put(game, Cards.Named("Underrealm Lich"), 0);
        var (hand, graveyard, library) = (Hand(game, P0), game.State.Player(P0).Graveyard.Count, game.State.Player(P0).Library.Count);

        game.Draw(P0, 1);

        Assert.Equal(hand + 1, Hand(game, P0));
        Assert.Equal(graveyard + 2, game.State.Player(P0).Graveyard.Count);
        Assert.Equal(library - 3, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void ProwlerConnivesWhenAnotherVillainEnters()
    {
        var game = Started();
        Put(game, Cards.Named("Prowler, Clawed Thief"), 0);
        Settle(game);
        var (hand, graveyard) = (Hand(game, P0), game.State.Player(P0).Graveyard.Count);

        Put(game, Bear("Thug", "Villain"), 0);
        Settle(game);

        Assert.Equal(hand, Hand(game, P0));
        Assert.Equal(graveyard + 1, game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void RansackReordersTheTargetPlayersLibrary()
    {
        // "Put any number of them on the bottom of that library in any order and the rest on top of the library in any order."
        var game = Started();
        var library = game.State.Player(P1).Library.Count;
        var top = game.State.Player(P1).Library.Take(5).ToList();
        Flush(game);

        Cast(game, Cards.Named("Ransack"));

        Assert.Equal(library, game.State.Player(P1).Library.Count);
        Assert.All(top, x => Assert.Equal(Zone.Library, Where(game, x)));
    }

    [Fact]
    public void SiphonInsightExilesOneOfTwoAndBottomsTheOther()
    {
        var game = Started();
        var library = game.State.Player(P1).Library.Count;
        Flush(game);

        Cast(game, Cards.Named("Siphon Insight"));

        Assert.Equal(library - 1, game.State.Player(P1).Library.Count);
        Assert.Single(game.State.Objects.Values, x => x.Owner == P1 && x.Zone == Zone.Exile);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(null, 0)]
    public void ByInvitationOnlyHasEachPlayerSacrificeTheNumberChosen(int? number, int left)
    {
        // "Choose a number between 0 and 13. Each player sacrifices that many creatures of their choice."
        var game = Started(new EagerAgent(number: number));
        Put(game, Bear(), 0);
        Put(game, Bear(), 0);
        Put(game, Bear(), 1);
        Put(game, Bear(), 1);
        Flush(game);

        Cast(game, Cards.Named("By Invitation Only"));

        Assert.Equal(left, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsCreature));
        Assert.Equal(left, game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.IsCreature));
    }

    [Theory]
    [InlineData(2, 2, 17)]
    [InlineData(0, 0, 15)]
    [InlineData(null, 5, 20)]
    public void LiquidFireSplitsFiveByTheNumberChosen(int? number, int toCreature, int life)
    {
        // "Liquid Fire deals X damage to target creature and 5 minus X damage to that creature's controller, where X is the chosen number."
        var game = Started(new EagerAgent(number: number));
        var wall = Put(game, Cards.Vanilla("Wall", "{3}", 0, 8), 1);
        Flush(game);

        Cast(game, Cards.Named("Liquid Fire"));

        Assert.Equal(toCreature, game.State.Object(wall).Damage);
        Assert.Equal(life, Life(game, P1));
    }
}
