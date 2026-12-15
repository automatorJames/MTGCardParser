using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty-two: waterbend as an additional cost, with an X of its own; Paradigm; the Oaths,
/// whose target the upkeep's player chooses among their opponents; creature types shared with another creature; the
/// greatest power among creatures on the battlefield; and spells that can't be copied.
/// </summary>
public sealed class EngineRoundOneHundredFiftyTwoTests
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

    /// <summary>The mana a card costs, and so much more colorless.</summary>
    static void Exactly(Game game, CardDefinition card, int more = 0)
    {
        foreach (var (color, amount) in card.ManaCost.Colored)
            game.Emit(new ManaAdded(P0, color, amount));
        if (card.ManaCost.Generic + card.ManaCost.Colorless + more > 0)
            game.Emit(new ManaAdded(P0, null, card.ManaCost.Generic + card.ManaCost.Colorless + more));
    }

    static void Upkeep(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Upkeep, player));
        Settle(game);
    }

    static int Emblems(Game game, string name) => game.State.Objects.Values.Count(x => x.Zone == Zone.Command && x.Card.Name == name);

    [Fact]
    public void BenevolentRiverSpiritCostsItsWaterbendToo()
    {
        // "As an additional cost to cast this spell, waterbend {5}."
        var game = Started();
        var card = Cards.Named("Benevolent River Spirit");
        var spirit = Put(game, card, 0, Zone.Hand);
        Exactly(game, card);
        Assert.False(CanCast(game, spirit));

        game.Emit(new ManaAdded(P0, null, 5));
        Assert.True(CanCast(game, spirit));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spirit), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, spirit));
        Assert.Equal(0, Pool(game));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(4, 21)]
    public void RuinousWaterbendingGainsLifeOnlyWhenItsWaterbendWasPaid(int more, int life)
    {
        // "You may waterbend {4} … if this spell's additional cost was paid, whenever a creature dies this turn, you gain 1 life."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var card = Cards.Named("Ruinous Waterbending");
        Exactly(game, card, more);

        Cast(game, card);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(life, Life(game, P0));
        Assert.Equal(0, Pool(game));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(6, 7)]
    public void SpiritWaterRevivalDrawsSevenWhenItsWaterbendWasPaid(int more, int drawn)
    {
        var game = Started();
        var card = Cards.Named("Spirit Water Revival");
        Exactly(game, card, more);

        var spell = Cast(game, card);

        Assert.Equal(drawn, Hand(game, P0));
        Assert.Equal(Zone.Exile, Where(game, spell));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void FoggySwampVisionsCopiesAsManyCreatureCardsAsWereWaterbent(int x)
    {
        // "As an additional cost to cast this spell, waterbend {X}. Exile X target creature cards from graveyards. For each creature card exiled this way, create a token that's a copy of it."
        var game = Started();
        var first = Put(game, Bear(), 1, Zone.Graveyard);
        var second = Put(game, Ox, 1, Zone.Graveyard);
        var card = Cards.Named("Foggy Swamp Visions");
        Exactly(game, card, x);

        Cast(game, card);

        Assert.Equal(x, new[] { first, second }.Count(id => Where(game, id) == Zone.Exile));
        Assert.Equal(x, game.State.Battlefield.Count(o => o.Controller == P0 && o.Card.IsToken));
        Assert.Equal(0, Pool(game));
    }

    [Fact]
    public void CrashingWaveTapsAsManyCreaturesAsWereWaterbent()
    {
        // "Tap up to X target creatures, then distribute three stun counters among any number of tapped creatures your opponents control."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var ox = Put(game, Ox, 1);
        var card = Cards.Named("Crashing Wave");
        Exactly(game, card, 2);

        Cast(game, card);

        Assert.True(game.State.Object(bear).Tapped && game.State.Object(ox).Tapped);
        Assert.Equal(3, game.State.Object(bear).CountersOf("stun") + game.State.Object(ox).CountersOf("stun"));
    }

    [Fact]
    public void GerminationPracticumIsCastAgainFromExileEachFirstMainPhase()
    {
        // "Paradigm (Then exile this spell. After you first resolve a spell with this name, you may cast a copy of it
        // from exile without paying its mana cost at the beginning of each of your first main phases.)"
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Flush(game);
        var practicum = Cast(game, Cards.Named("Germination Practicum"));
        Assert.Equal(2, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(Zone.Exile, Where(game, practicum));
        Assert.Equal(1, Emblems(game, "Germination Practicum"));

        NextTurn(game, P1);
        Settle(game);
        Assert.Equal(2, game.State.Object(bear).CountersOf("+1/+1"));

        NextTurn(game, P0);
        Settle(game);
        Assert.Equal(4, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(Zone.Exile, Where(game, practicum));
        Assert.Equal(1, Emblems(game, "Germination Practicum"));
        Assert.DoesNotContain(game.State.Objects.Values, x => x.IsToken && x.Card.Name == "Germination Practicum" && x.Zone != Zone.Battlefield);
    }

    [Fact]
    public void ASecondSpellOfTheSameNameSetsUpNoSecondParadigm()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Flush(game);
        Cast(game, Cards.Named("Germination Practicum"));
        Flush(game);
        var second = Cast(game, Cards.Named("Germination Practicum"));

        Assert.Equal(Zone.Exile, Where(game, second));
        Assert.Equal(1, Emblems(game, "Germination Practicum"));

        NextTurn(game, P1);
        NextTurn(game, P0);
        Settle(game);
        Assert.Equal(6, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void DecorumDissertationsCopyChoosesItsOwnTarget()
    {
        // "Target player draws two cards and loses 2 life."
        var game = Started();
        Flush(game);
        Cast(game, Cards.Named("Decorum Dissertation"));
        Assert.Equal(18, Life(game, P1));

        NextTurn(game, P1);
        NextTurn(game, P0);
        Settle(game);

        Assert.Equal(16, Life(game, P1));
        Assert.Equal(4, Hand(game, P1));
    }

    [Fact]
    public void OathOfLiegesFetchesALandForThePlayerWithFewer()
    {
        // "At the beginning of each player's upkeep, that player chooses target player who controls more lands than
        // they do and is their opponent. The first player may search their library for a basic land card, put that
        // card onto the battlefield, then shuffle."
        var game = Started(second: new EagerAgent());
        Put(game, Cards.Named("Oath of Lieges"), 0);
        Lands(game, "Plains", 2, 1);

        Upkeep(game, P0);
        Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.Card.Name == "Forest");

        // The player with more lands has no one to choose.
        Upkeep(game, P1);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.IsLand));

        Upkeep(game, P0);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Name == "Forest"));

        // Level: no one has more.
        Upkeep(game, P0);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Name == "Forest"));
    }

    [Fact]
    public void OathOfLiegesWorksForItsControllersOpponentToo()
    {
        var game = Started(second: new EagerAgent());
        Put(game, Cards.Named("Oath of Lieges"), 0);
        Lands(game, "Forest", 2, 0);

        Upkeep(game, P1);

        Assert.Single(game.State.Battlefield, x => x.Controller == P1 && x.Card.Name == "Plains");
    }

    [Fact]
    public void OathOfMagesHasTheLowerPlayerDealDamageToTheHigher()
    {
        // "… chooses target player who has more life than they do and is their opponent. The first player may have this enchantment deal 1 damage to the second player."
        var game = Started(second: new EagerAgent());
        Put(game, Cards.Named("Oath of Mages"), 0);
        game.DealDamage(null, TargetRef.Of(P0), 3, false);

        Upkeep(game, P0);
        Assert.Equal((17, 19), (Life(game, P0), Life(game, P1)));

        Upkeep(game, P1);
        Assert.Equal((17, 19), (Life(game, P0), Life(game, P1)));
    }

    [Fact]
    public void OathOfDruidsRevealsUntilACreatureForThePlayerWithFewer()
    {
        var game = Started(second: new EagerAgent());
        Put(game, Cards.Named("Oath of Druids"), 0);
        Put(game, Bear(), 1);
        var courser = Put(game, Courser, 0, Zone.Hand);
        game.MoveToZone(courser, Zone.Library, P0, position: 2);
        var graveyard = game.State.Player(P0).Graveyard.Count;

        Upkeep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, courser));
        Assert.Equal(P0, game.State.Object(courser).Controller);
        Assert.Equal(graveyard + 2, game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void OathOfScholarsRefillsTheSmallerHand()
    {
        // "… who has more cards in hand than they do and is their opponent. The first player may discard their hand and draw three cards."
        var game = Started(second: new EagerAgent());
        Put(game, Cards.Named("Oath of Scholars"), 0);
        var held = Put(game, Bear(), 0, Zone.Hand);
        Put(game, Bear(), 1, Zone.Hand);
        Put(game, Bear(), 1, Zone.Hand);

        Upkeep(game, P0);
        Assert.Equal(Zone.Graveyard, Where(game, held));
        Assert.Equal(3, Hand(game, P0));

        // Now the larger hand: nothing to choose.
        Upkeep(game, P0);
        Assert.Equal(3, Hand(game, P0));
    }

    [Fact]
    public void CoatOfArmsCountsTheOtherCreaturesOfASharedType()
    {
        // "Each creature gets +1/+1 for each other creature on the battlefield that shares at least one creature type with it."
        var game = Started();
        var one = Put(game, Bear("Raider", "Goblin", "Warrior"), 0);
        var two = Put(game, Bear("Shaman", "Goblin", "Shaman"), 1);
        var three = Put(game, Bear("Knight", "Human", "Warrior"), 1);
        var elf = Put(game, Bear("Ranger", "Elf"), 0);
        Put(game, Cards.Named("Coat of Arms"), 0);

        Assert.Equal((4, 4), (Traits(game, one).Power, Traits(game, one).Toughness));
        Assert.Equal((3, 3), (Traits(game, two).Power, Traits(game, two).Toughness));
        Assert.Equal((3, 3), (Traits(game, three).Power, Traits(game, three).Toughness));
        Assert.Equal((2, 2), (Traits(game, elf).Power, Traits(game, elf).Toughness));
    }

    [Theory]
    [InlineData("Elf", true)]
    [InlineData("Goblin", false)]
    public void DescendantsPathCastsACreatureThatSharesAType(string subtype, bool cast)
    {
        // "Reveal the top card of your library. If it's a creature card that shares a creature type with a creature you
        // control, you may cast it without paying its mana cost. If you don't cast it, put it on the bottom of your library."
        var game = Started();
        Put(game, Cards.Named("Descendants' Path"), 0);
        Put(game, Bear("Elder", "Elf"), 0);
        var top = Put(game, Bear("Young", subtype), 0, Zone.Library);

        Upkeep(game, P0);
        Settle(game);

        Assert.Equal(cast ? Zone.Battlefield : Zone.Library, Where(game, top));
        if (!cast)
            Assert.Equal(top, game.State.Player(P0).Library[^1]);
    }

    [Fact]
    public void ToppleTakesOnlyTheGreatestPower()
    {
        // "Exile target creature with the greatest power among creatures on the battlefield."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var ox = Put(game, Ox, 0);
        Flush(game);

        Cast(game, Cards.Named("Topple"));

        Assert.Equal(Zone.Exile, Where(game, ox));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PrimalEmpathyDrawsForTheGreatestPowerOrGrowsACreature(bool greatest)
    {
        var game = Started();
        Put(game, Cards.Named("Primal Empathy"), 0);
        var mine = Put(game, greatest ? Ox : Bear(), 0);
        Put(game, greatest ? Bear() : Ox, 1);
        var hand = Hand(game, P0);

        Upkeep(game, P0);

        Assert.Equal(greatest ? hand + 1 : hand, Hand(game, P0));
        Assert.Equal(greatest ? 0 : 1, game.State.Object(mine).CountersOf("+1/+1"));
    }

    [Fact]
    public void PathToExilesLandIsItsSearchersOwn()
    {
        // "Exile target creature. Its controller may search their library for a basic land card, put that card onto the battlefield tapped, then shuffle."
        var game = Started(second: new EagerAgent());
        var bear = Put(game, Bear(), 1);
        Flush(game);

        Cast(game, Cards.Named("Path to Exile"));

        Assert.Equal(Zone.Exile, Where(game, bear));
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Plains" && x.Controller == P1 && x.Tapped);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.IsLand && x.Controller == P0);
    }

    [Fact]
    public void PathToExilesSearchIsTheCreaturesControllersToDecline()
    {
        // The second player says no; the caster's yes isn't asked.
        var game = Started();
        var bear = Put(game, Bear(), 1);
        Flush(game);

        Cast(game, Cards.Named("Path to Exile"));

        Assert.Equal(Zone.Exile, Where(game, bear));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.IsLand);
    }

    [Fact]
    public void VeteranExplorerFetchesEachPlayersOwnLands()
    {
        // "When this creature dies, each player may search their library for up to two basic land cards, put them onto the battlefield, then shuffle."
        var game = Started(second: new EagerAgent());
        var explorer = Put(game, Cards.Named("Veteran Explorer"), 0);

        game.DealDamage(null, TargetRef.Of(explorer), 5, false);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, explorer));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name == "Forest" && x.Controller == P0));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Controller == P1));
        Assert.Equal(4, game.State.Battlefield.Count(x => x.Card.IsLand));
    }

    [Fact]
    public void GhostQuartersReplacementLandIsItsOwners()
    {
        // "{T}, Sacrifice this land: Destroy target land. Its controller may search their library for a basic land card, put it onto the battlefield, then shuffle."
        var game = Started(second: new EagerAgent());
        var quarter = Put(game, Cards.Named("Ghost Quarter"), 0);
        var plains = Put(game, Cards.Basic("Plains"), 1);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == quarter && x.Index != 0), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, plains));
        Assert.Single(game.State.Battlefield, x => x.Card.IsLand);
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Plains" && x.Controller == P1);
    }

    [Fact]
    public void FertilidsLandIsTheTargetPlayersOwn()
    {
        // "{1}{G}, Remove a +1/+1 counter from this creature: Target player searches their library for a basic land card, puts it onto the battlefield tapped, then shuffles."
        var game = Started();
        var fertilid = Put(game, Cards.Named("Fertilid"), 0);
        Flush(game);

        Activate(game, fertilid);

        Assert.Single(game.State.Battlefield, x => x.Card.IsLand);
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Plains" && x.Controller == P1 && x.Tapped);
    }

    [Fact]
    public void SeeDoubleCantBeCopied()
    {
        var game = Started();
        Put(game, Bear(), 1);
        Flush(game);
        var shock = CastOnly(game, Cards.Named("Shock"));
        Assert.Single(game.CopySpell(shock, P0, 1, false));
        Settle(game);

        Flush(game);
        // (See Double's modes copy a spell or become a creature's copy: it needs something to aim at — a spell on the stack.)
        CastOnly(game, Cards.Named("Shock"));
        var see = CastOnly(game, Cards.Named("See Double"));
        Assert.Empty(game.CopySpell(see, P0, 1, false));
    }
}
