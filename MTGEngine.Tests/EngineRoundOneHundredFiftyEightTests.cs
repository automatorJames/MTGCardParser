using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty-eight: protection whose quality is a choice — "the color of your choice", "the
/// chosen color" of another permanent, "artifacts or the color of your choice" — which gave nothing; a player's
/// protection, which did nothing; more of protection's qualities; and override batch 67: speed amounts, the first turns
/// of the game, triggers on amounts of damage and on the order of draws and spells, and single lines.
/// </summary>
public sealed class EngineRoundOneHundredFiftyEightTests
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

    /// <summary>Whether <paramref name="guarded"/> has protection from <paramref name="from"/>.</summary>
    static bool Guards(Game game, ObjectId guarded, ObjectId from) =>
        Keywords.ProtectedFrom(game.State, game.State.Object(guarded), Traits(game, guarded), game.State.Object(from));

    static bool Shielded(Game game, PlayerId player, ObjectId from) => Game.PlayerProtectedFrom(game.State, player, game.State.Object(from));

    // --- Protection from a color chosen as it is given -----------------------------------------------------------------

    [Fact]
    public void GodsWillingGivesProtectionFromTheColorChosen()
    {
        // "Target creature you control gains protection from the color of your choice until end of turn." The colors are
        // offered with the opposing permanents' first: here red.
        var game = Started();
        var mine = Put(game, Cub, 0);
        var goblin = Put(game, Goblin, 1);
        var bear = Put(game, Bear(), 1);
        Assert.False(Guards(game, mine, goblin));
        Flush(game);

        Cast(game, Cards.Named("Gods Willing"));

        Assert.True(Traits(game, mine).HasKeyword("ProtectionFromRed"));
        Assert.True(Guards(game, mine, goblin));
        Assert.False(Guards(game, mine, bear));
        // Damage from the color is prevented.
        game.DealDamage(goblin, TargetRef.Of(mine), 5, combat: false);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, mine));

        NextTurn(game, P1);
        Assert.False(Guards(game, mine, goblin));
    }

    [Fact]
    public void TheColorChosenIsTheOneOfASpellOnTheStack()
    {
        // The likeliest color is offered first: an opposing spell's before an opposing permanent's.
        var game = Started();
        var mine = Put(game, Cub, 0);
        var bear = Put(game, Bear(), 1);
        var mother = Put(game, Cards.Named("Mother of Runes"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        Flush(game, 1);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mother), P0);
        game.ResolveStack();

        var guarded = game.State.Battlefield.Where(x => x.Controller == P0 && Traits(game, x.Id).HasKeyword("ProtectionFromRed")).ToList();
        Assert.Single(guarded);
        Assert.False(Guards(game, guarded[0].Id, bear));
        Assert.Contains(guarded[0].Id, new[] { mine, mother });
    }

    [Theory]
    [InlineData(0, "ProtectionFromRed")]
    [InlineData(5, "ProtectionFromArtifacts")]
    public void ApostlesBlessingOffersArtifactsBesideTheColors(int pick, string keyword)
    {
        // "Target artifact or creature you control gains protection from artifacts or from the color of your choice until end of turn."
        var game = Started(new EagerAgent(pick: pick));
        var mine = Put(game, Cub, 0);
        Put(game, Goblin, 1);
        Flush(game);

        Cast(game, Cards.Named("Apostle's Blessing"));

        Assert.True(Traits(game, mine).HasKeyword(keyword));
        Assert.Single(Traits(game, mine).Keywords, x => x.StartsWith("ProtectionFrom", StringComparison.Ordinal));
    }

    [Fact]
    public void AkromasBlessingProtectsFromTheColorItChose()
    {
        // "Choose a color. Creatures you control gain protection from the chosen color until end of turn."
        var game = Started(new EagerAgent(pick: 3));
        var first = Put(game, Cub, 0);
        var second = Put(game, Bear(), 0);
        var theirs = Put(game, Bear("Theirs"), 1);
        var goblin = Put(game, Goblin, 1);
        Flush(game);

        Cast(game, Cards.Named("Akroma's Blessing"));

        var color = Assert.Single(Traits(game, first).Keywords, x => x.StartsWith("ProtectionFrom", StringComparison.Ordinal));
        Assert.Equal("ProtectionFromRed", color);
        Assert.True(Guards(game, first, goblin));
        Assert.True(Guards(game, second, goblin));
        Assert.False(Guards(game, theirs, goblin));
        Assert.False(Guards(game, first, theirs));
    }

    [Fact]
    public void FlickeringWardProtectsFromItsChosenColor()
    {
        // "As this Aura enters, choose a color. Enchanted creature has protection from the chosen color. This effect doesn't remove this Aura."
        var game = Started();
        var cub = Put(game, Cub, 0);
        var goblin = Put(game, Goblin, 1);
        var bear = Put(game, Bear(), 1);
        var ward = Put(game, Cards.Named("Flickering Ward"), 0, attachTo: cub);
        game.Emit(new ChoiceRecorded(ward, "Color", "Red"));
        Settle(game);

        Assert.True(Guards(game, cub, goblin));
        Assert.False(Guards(game, cub, bear));
        Assert.Equal(cub, game.State.Object(ward).AttachedTo);

        // A second ward, of the Aura's own color, stays on as well.
        var white = Put(game, Cards.Named("Flickering Ward"), 0, attachTo: cub);
        game.Emit(new ChoiceRecorded(white, "Color", "White"));
        Settle(game);
        Assert.Equal(cub, game.State.Object(white).AttachedTo);
        Assert.Equal(cub, game.State.Object(ward).AttachedTo);
        Assert.True(Traits(game, cub).HasKeyword("ProtectionFromWhite"));
    }

    [Fact]
    public void FloatingShieldPassesItsColorOnAsItIsSacrificed()
    {
        // "Sacrifice this Aura: Target creature gains protection from the chosen color until end of turn."
        var game = Started();
        var cub = Put(game, Cub, 0);
        var goblin = Put(game, Goblin, 1);
        var shield = Put(game, Cards.Named("Floating Shield"), 0, attachTo: cub);
        game.Emit(new ChoiceRecorded(shield, "Color", "Red"));
        Settle(game);
        Assert.True(Guards(game, cub, goblin));

        Activate(game, shield);

        Assert.Equal(Zone.Graveyard, Where(game, shield));
        Assert.Single(game.State.Battlefield, x => Traits(game, x.Id).HasKeyword("ProtectionFromRed"));
    }

    [Fact]
    public void RidersOfGavonyGuardHumansFromTheChosenType()
    {
        // "As this creature enters, choose a creature type. Human creatures you control have protection from creatures of the chosen type."
        var game = Started();
        var riders = Put(game, Cards.Named("Riders of Gavony"), 0);
        game.Emit(new ChoiceRecorded(riders, "CreatureType", "Zombie"));
        var human = Put(game, Bear("Guard", "Human"), 0);
        var beast = Put(game, Bear("Beast", "Beast"), 0);
        var zombie = Put(game, Bear("Ghoul", "Zombie"), 1);
        var other = Put(game, Bear("Elf", "Elf"), 1);

        Assert.True(Guards(game, human, zombie));
        Assert.False(Guards(game, human, other));
        Assert.False(Guards(game, beast, zombie));
    }

    // --- More of what protection can be from ---------------------------------------------------------------------------

    [Fact]
    public void EarnestFellowshipGuardsEachCreatureFromItsOwnColors()
    {
        // "Each creature has protection from its colors."
        var game = Started();
        Put(game, Cards.Named("Earnest Fellowship"), 0);
        var cub = Put(game, Cub, 0);
        var bear = Put(game, Bear(), 1);
        var goblin = Put(game, Goblin, 1);

        Assert.True(Guards(game, cub, bear));
        Assert.False(Guards(game, cub, goblin));
        Assert.True(Guards(game, goblin, goblin));
        Assert.False(Guards(game, goblin, cub));
    }

    [Fact]
    public void TsaboTavocIsGuardedFromLegendaryCreatures()
    {
        var game = Started();
        var tsabo = Put(game, Cards.Named("Tsabo Tavoc"), 0);
        var legend = Put(game, Cards.Named("Hazoret, Godseeker"), 1);
        var bear = Put(game, Bear(), 1);

        Assert.True(Guards(game, tsabo, legend));
        Assert.False(Guards(game, tsabo, bear));
    }

    [Fact]
    public void MistmeadowSkulkIsGuardedFromManaValueThreeOrGreater()
    {
        var game = Started();
        var skulk = Put(game, Cards.Named("Mistmeadow Skulk"), 0);
        var ox = Put(game, Ox, 1);
        var courser = Put(game, Courser, 1);
        var bear = Put(game, Bear(), 1);

        Assert.True(Guards(game, skulk, ox));
        Assert.True(Guards(game, skulk, courser));
        Assert.False(Guards(game, skulk, bear));
    }

    [Fact]
    public void EmrakulIsGuardedFromColoredSpellsNotColoredPermanents()
    {
        // "Protection from spells that are one or more colors."
        var game = Started();
        var emrakul = Put(game, Cards.Named("Emrakul, the Aeons Torn"), 1);
        var goblin = Put(game, Goblin, 0);
        Flush(game);
        var bolt = CastOnly(game, Cards.Named("Lightning Bolt"));

        Assert.True(Guards(game, emrakul, bolt));
        Assert.False(Guards(game, emrakul, goblin));
        // So the Bolt was aimed elsewhere.
        Assert.DoesNotContain(game.State.Stack.SelectMany(x => x.Targets), x => x.IsObject && x.Object == emrakul);
    }

    [Fact]
    public void SpareFromEvilGuardsFromNonHumans()
    {
        // "Creatures you control gain protection from non-Human creatures until end of turn."
        var game = Started();
        var mine = Put(game, Cub, 0);
        var bear = Put(game, Bear(), 1);
        var human = Put(game, Bear("Guard", "Human"), 1);
        Flush(game);

        Cast(game, Cards.Named("Spare from Evil"));

        Assert.True(Guards(game, mine, bear));
        Assert.False(Guards(game, mine, human));
    }

    [Fact]
    public void CrypsisGuardsFromTheOpponentsCreatures()
    {
        // "Target creature you control gains protection from creatures your opponents control until end of turn. Untap it."
        var game = Started();
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Bear(), 1);
        Flush(game);

        Cast(game, Cards.Named("Crypsis"));
        var ally = Put(game, Bear("Ally"), 0);

        Assert.True(Guards(game, mine, theirs));
        Assert.False(Guards(game, mine, ally));
    }

    // --- A player's protection -----------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Giant Growth", false)]
    public void RunedHaloGuardsItsControllerFromTheNamedCard(string named, bool guarded)
    {
        // "As this enchantment enters, choose a card name. You have protection from the chosen card name."
        var game = Started();
        var halo = Put(game, Cards.Named("Runed Halo"), 1);
        game.Emit(new ChoiceRecorded(halo, "CardName", named));
        Flush(game);
        var (mine, theirs) = (Life(game, P0), Life(game, P1));

        // With no creature about, the Bolt goes at a player: the opponent if it may, else its own caster.
        Cast(game, Cards.Named("Lightning Bolt"));

        Assert.Equal(guarded ? theirs : theirs - 3, Life(game, P1));
        Assert.Equal(guarded ? mine - 3 : mine, Life(game, P0));
    }

    [Fact]
    public void RunedHaloPreventsTheNamedCardsDamage()
    {
        var game = Started();
        var halo = Put(game, Cards.Named("Runed Halo"), 0);
        game.Emit(new ChoiceRecorded(halo, "CardName", "Goblin"));
        var goblin = Put(game, Goblin, 1);
        var bear = Put(game, Bear(), 1);
        var life = Life(game, P0);

        game.DealDamage(goblin, TargetRef.Of(P0), 4, combat: true);
        Assert.Equal(life, Life(game, P0));

        game.DealDamage(bear, TargetRef.Of(P0), 2, combat: true);
        Assert.Equal(life - 2, Life(game, P0));
        // The other player has no such protection.
        game.DealDamage(goblin, TargetRef.Of(P1), 1, combat: false);
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void SehtsTigerGuardsItsControllerFromAColorForTheTurn()
    {
        // "When this creature enters, you gain protection from the color of your choice until end of turn."
        var game = Started();
        var goblin = Put(game, Goblin, 1);
        var bear = Put(game, Bear(), 1);
        Flush(game);

        Cast(game, Cards.Named("Seht's Tiger"));
        Settle(game);

        Assert.True(Shielded(game, P0, goblin));
        Assert.False(Shielded(game, P0, bear));
        Assert.False(Shielded(game, P1, goblin));
        var life = Life(game, P0);
        game.DealDamage(goblin, TargetRef.Of(P0), 3, combat: false);
        Assert.Equal(life, Life(game, P0));

        NextTurn(game, P1);
        Assert.False(Shielded(game, P0, goblin));
    }

    [Fact]
    public void TheStasisCoffinGuardsFromEverythingUntilYourNextTurn()
    {
        // "{2}, {T}, Exile The Stasis Coffin: You gain protection from everything until your next turn."
        var game = Started();
        var coffin = Put(game, Cards.Named("The Stasis Coffin"), 0);
        var goblin = Put(game, Goblin, 1);
        Mana(game, "{2}");

        Activate(game, coffin);

        Assert.Equal(Zone.Exile, Where(game, coffin));
        Assert.True(Shielded(game, P0, goblin));
        NextTurn(game, P1);
        Assert.True(Shielded(game, P0, goblin));
        var life = Life(game, P0);
        game.DealDamage(goblin, TargetRef.Of(P0), 3, combat: true);
        Assert.Equal(life, Life(game, P0));

        NextTurn(game, P0);
        Assert.False(Shielded(game, P0, goblin));
    }

    [Fact]
    public void AbsoluteVirtueGuardsItsControllerFromTheOpponents()
    {
        // "You have protection from each of your opponents."
        var game = Started();
        var virtue = Put(game, Cards.Named("Absolute Virtue"), 0);
        var theirs = Put(game, Goblin, 1);
        var mine = Put(game, Goblin, 0);
        var life = Life(game, P0);

        game.DealDamage(theirs, TargetRef.Of(P0), 5, combat: true);
        Assert.Equal(life, Life(game, P0));
        game.DealDamage(mine, TargetRef.Of(P0), 1, combat: false);
        Assert.Equal(life - 1, Life(game, P0));
        Assert.False(Shielded(game, P1, mine));

        // An opponent's Bolt can't be aimed at the player.
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        NextTurn(game, P1);
        Flush(game, 1);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Assert.DoesNotContain(game.State.Stack.SelectMany(x => x.Targets), x => x.IsPlayer && x.Player == P0);
        Assert.Equal(Zone.Battlefield, Where(game, virtue));
    }

    // --- Batch 67 ------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void TheSpeedDemonDrawsAndBleedsByItsControllersSpeed(int speed)
    {
        // "At the beginning of your end step, you draw X cards and lose X life, where X is your speed."
        var game = Started();
        Put(game, Cards.Named("The Speed Demon"), 0);
        Settle(game);
        game.Emit(new SpeedChanged(P0, speed, game.State.Turn));
        var (hand, life) = (Hand(game, P0), Life(game, P0));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(hand + speed, Hand(game, P0));
        Assert.Equal(life - speed, Life(game, P0));
    }

    [Fact]
    public void MomentumBreakerGivesLifeEqualToSpeed()
    {
        var game = Started();
        var breaker = Put(game, Cards.Named("Momentum Breaker"), 0);
        Settle(game);
        game.Emit(new SpeedChanged(P0, 3, game.State.Turn));
        var life = Life(game, P0);
        Mana(game, "{2}");

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == breaker), P0);
        Settle(game);

        Assert.Equal(life + 3, Life(game, P0));
    }

    [Theory]
    [InlineData("Serra Avenger")]
    [InlineData("Jace Reawakened")]
    public void CantBeCastInItsControllersFirstThreeTurns(string name)
    {
        // "You can't cast this spell during your first, second, or third turns of the game."
        var game = Started();
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        for (var turn = 1; turn <= 4; turn++)
        {
            NextTurn(game, P0);
            Flush(game);
            Assert.Equal(turn, game.State.Player(P0).TurnsBegun);
            Assert.Equal(turn > 3, CanCast(game, card));
            NextTurn(game, P1);
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void StartingTownEntersTappedAfterTheThirdTurn(int turns, bool tapped)
    {
        // "This land enters tapped unless it's your first, second, or third turn of the game."
        var game = Started();
        for (var turn = 1; turn <= turns; turn++)
        {
            if (turn > 1)
                NextTurn(game, P1);
            NextTurn(game, P0);
        }
        var town = Put(game, Cards.Named("Starting Town"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == town), P0);
        Settle(game);

        Assert.Equal(tapped, game.State.Object(town).Tapped);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void InnocentBystanderInvestigatesWhenDealtThreeOrMore(int damage, int clues)
    {
        // "Whenever this creature is dealt 3 or more damage, investigate."
        var game = Started();
        var bystander = Put(game, Cards.Named("Innocent Bystander"), 0);
        var goblin = Put(game, Goblin, 1);

        game.DealDamage(goblin, TargetRef.Of(bystander), damage, combat: false);
        Settle(game);

        Assert.Equal(clues, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void PainMagnificationMakesAnOpponentDiscard(int damage, int discarded)
    {
        // "Whenever an opponent is dealt 3 or more damage by a single source, that player discards a card."
        var game = Started();
        Put(game, Cards.Named("Pain Magnification"), 0);
        var goblin = Put(game, Goblin, 0);
        Put(game, Cub, 1, Zone.Hand);
        Put(game, Cub, 0, Zone.Hand);
        var (mine, theirs) = (Hand(game, P0), Hand(game, P1));

        game.DealDamage(goblin, TargetRef.Of(P1), damage, combat: false);
        Settle(game);
        // Its controller being dealt damage isn't an opponent's.
        game.DealDamage(goblin, TargetRef.Of(P0), 4, combat: false);
        Settle(game);

        Assert.Equal(theirs - discarded, Hand(game, P1));
        Assert.Equal(mine, Hand(game, P0));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    public void SpinneretAndSpiderlingExileACardForFourDamage(int damage, int exiled)
    {
        // "Whenever Spinneret and Spiderling deals 4 or more damage, exile the top card of your library. Until the end of your next turn, you may play that card."
        var game = Started();
        var spiders = Put(game, Cards.Named("Spinneret and Spiderling"), 0);
        var before = game.State.Player(P0).Exile.Count;

        game.DealDamage(spiders, TargetRef.Of(P1), damage, combat: true);
        Settle(game);

        Assert.Equal(before + exiled, game.State.Player(P0).Exile.Count);
        if (exiled > 0)
            Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => game.State.Object(x.Card).Zone == Zone.Exile);
    }

    [Fact]
    public void LadyOctopusCountsTheFirstTwoDrawsOfATurn()
    {
        // "Whenever you draw your first or second card each turn, put an ingenuity counter on Lady Octopus."
        var game = Started();
        var octopus = Put(game, Cards.Named("Lady Octopus, Inspired Inventor"), 0);
        NextTurn(game, P0);

        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(1, game.State.Object(octopus).CountersOf("ingenuity"));
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(2, game.State.Object(octopus).CountersOf("ingenuity"));
        game.Draw(P0, 1);
        game.Draw(P1, 1);
        Settle(game);
        Assert.Equal(2, game.State.Object(octopus).CountersOf("ingenuity"));

        NextTurn(game, P1);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(3, game.State.Object(octopus).CountersOf("ingenuity"));
    }

    [Fact]
    public void DreadhoundBleedsOpponentsForDeathsAndMilledCreatures()
    {
        // "Whenever a creature dies or a creature card is put into a graveyard from a library, each opponent loses 1 life."
        var game = Started();
        Put(game, Cards.Named("Dreadhound"), 0);
        Settle(game);
        var life = Life(game, P1);

        var dying = Put(game, Cub, 1);
        game.Destroy(dying);
        Settle(game);
        Assert.Equal(life - 1, Life(game, P1));

        var milled = Put(game, Cub, 1, Zone.Library);
        game.MoveToZone(milled, Zone.Graveyard, P1);
        Settle(game);
        Assert.Equal(life - 2, Life(game, P1));

        // A land card from a library, and a creature card from a hand, are neither.
        var land = Put(game, Cards.Basic("Plains"), 1, Zone.Library);
        game.MoveToZone(land, Zone.Graveyard, P1);
        var discarded = Put(game, Cub, 1, Zone.Hand);
        game.MoveToZone(discarded, Zone.Graveyard, P1);
        Settle(game);
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void NullstoneGargoyleCountersTheTurnsFirstNoncreatureSpell()
    {
        // "Whenever the first noncreature spell of a turn is cast, counter that spell."
        var game = Started();
        Put(game, Cards.Named("Nullstone Gargoyle"), 1);
        Flush(game);
        Flush(game);
        var life = Life(game, P1);

        // A creature spell first doesn't use it up.
        var cub = Cast(game, Cub);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, cub));

        var first = Cast(game, Cards.Named("Lightning Bolt"));
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, first));
        Assert.Equal(life, Life(game, P1));

        Assert.Single(game.Log.OfType<Countered>());
        Cast(game, Cards.Named("Lightning Bolt"));
        Settle(game);
        // The second resolves: at the Gargoyle, the opponent's only creature.
        Assert.Single(game.Log.OfType<Countered>());
        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Nullstone Gargoyle" && x.Damage == 3);
    }

    [Fact]
    public void ErayoFlipsOnTheFourthSpellOfATurn()
    {
        // "Whenever the fourth spell of a turn is cast, flip Erayo."
        var game = Started();
        var erayo = Put(game, Cards.Named("Erayo, Soratami Ascendant // Erayo's Essence"), 0);
        for (var i = 0; i < 3; i++)
        {
            Flush(game);
            Cast(game, Cub);
            Settle(game);
        }
        Assert.False(game.State.Object(erayo).Transformed);

        Flush(game);
        Cast(game, Cub);
        Settle(game);

        Assert.True(game.State.Object(erayo).Transformed);
    }

    [Fact]
    public void GeralfMakesAZombieForEachSpellAfterTheFirstOnHisControllersTurn()
    {
        // "Whenever you cast a spell during your turn other than your first spell that turn, create a 2/2 blue and black Zombie Rogue creature token."
        var game = Started();
        Put(game, Cards.Named("Geralf, the Fleshwright"), 0);
        int Zombies() => game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0);
        Flush(game);
        Flush(game);

        Cast(game, Cub);
        Settle(game);
        Assert.Equal(0, Zombies());
        Cast(game, Cub);
        Settle(game);
        Assert.Equal(1, Zombies());
        Cast(game, Cub);
        Settle(game);
        Assert.Equal(2, Zombies());

        // On another player's turn, nothing.
        NextTurn(game, P1);
        Flush(game);
        var first = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var second = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == first), P0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == second), P0);
        Settle(game);
        Assert.Equal(2, Zombies());
    }

    [Theory]
    [InlineData("Canyon Vaulter", false, Step.Main1, true)]
    [InlineData("Canyon Vaulter", true, Step.Main1, true)]
    [InlineData("Canyon Vaulter", false, Step.BeginCombat, false)]
    [InlineData("Reckless Velocitaur", false, Step.Main1, true)]
    public void CrewingOrSaddlingInTheMainPhaseLiftsTheRide(string name, bool saddle, Step step, bool lifted)
    {
        // "Whenever this creature saddles a Mount or crews a Vehicle during your main phase, that Mount or Vehicle gains flying until end of turn."
        var game = Started();
        var rider = Put(game, Cards.Named(name), 0);
        var ride = Put(game, Cards.Named(saddle ? "Rambling Possum" : "Smuggler's Copter"), 0);
        var keyword = name == "Canyon Vaulter" ? "Flying" : "Trample";
        var copterFlies = !saddle && keyword == "Flying";
        game.Emit(new StepBegan(step, P0));

        game.Emit(new Crewed(rider, ride, Saddle: saddle));
        Settle(game);

        if (!copterFlies)
            Assert.Equal(lifted, Traits(game, ride).HasKeyword(keyword));
        Assert.Equal(lifted, game.State.Temporary.Any(x => x.Target == ride));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void SkullSkaabRewardsExploitingANontokenCreature(bool token, int zombies)
    {
        // "Whenever a creature you control exploits a nontoken creature, create a 2/2 black Zombie creature token."
        // (Its own exploit declined: it would make a Zombie of its own.)
        var game = Started(new EagerAgent(false));
        Put(game, Cards.Named("Skull Skaab"), 0);
        var exploiter = Put(game, Bear("Exploiter"), 0);
        var eaten = Put(game, token ? Cub with { IsToken = true } : Cub, 0);
        var before = game.State.Battlefield.Count(x => x.Card.Subtypes.Contains("Zombie") && x.IsToken);

        game.Emit(new KeywordActionTaken("Exploit", P0, exploiter, eaten));
        Settle(game);

        Assert.Equal(before + zombies, game.State.Battlefield.Count(x => x.Card.Subtypes.Contains("Zombie") && x.IsToken));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(5, 0)]
    public void PreacherMakesAVampireAttackingThePlayerWithTheMostLife(int lead, int vampires)
    {
        // "Whenever this creature attacks the player with the most life or tied for most life, create a 1/1 white Vampire creature token with lifelink."
        var game = Started();
        var preacher = Put(game, Cards.Named("Preacher of the Schism"), 0);
        if (lead != 0)
            game.Emit(new LifeChanged(P0, lead, "test"));
        var hand = Hand(game, P0);

        game.Emit(new AttackersDeclared(P0, [preacher]));
        Settle(game);

        Assert.Equal(vampires, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Vampire")));
        // Its other trigger: a card while its controller has the most life or is tied.
        Assert.Equal(lead >= 0 ? hand + 1 : hand, Hand(game, P0));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(5, 5)]
    public void TriumphantChompBitesForTwoOrTheBiggestDinosaur(int dinosaur, int damage)
    {
        // "Triumphant Chomp deals damage to target creature equal to 2 or the greatest power among Dinosaurs you control, whichever is greater."
        var game = Started();
        if (dinosaur > 0)
            Put(game, Cards.Vanilla("Rex", "{4}{G}", dinosaur, 5, "Dinosaur"), 0);
        var victim = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 9), 1);
        Flush(game);

        Cast(game, Cards.Named("Triumphant Chomp"));

        Assert.Equal(damage, game.State.Object(victim).Damage);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public void ShannaDrawsNoMoreThanTheLifeGainedThisTurn(int gained, int drawn)
    {
        // "At the beginning of your end step, you may pay {X}. If you do, draw X cards. X can't be greater than the amount of life you gained this turn."
        var game = Started();
        Put(game, Cards.Named("Shanna, Purifying Blade"), 0);
        if (gained > 0)
            game.Emit(new LifeChanged(P0, gained, "test"));
        Flush(game);
        var hand = Hand(game, P0);

        game.Emit(new StepBegan(Step.End, P0));
        Flush(game);
        Settle(game);

        Assert.Equal(hand + drawn, Hand(game, P0));
    }

    [Fact]
    public void TheGitrogEatsItsRiderForCardsAndLands()
    {
        // "Whenever The Gitrog deals combat damage to a player, you may sacrifice a creature that saddled it this turn. If you
        // do, draw X cards, then put up to X land cards from your hand onto the battlefield tapped, where X is the sacrificed creature's power."
        var game = Started();
        var gitrog = Put(game, Cards.Named("The Gitrog, Ravenous Ride"), 0);
        var rider = Put(game, Bear("Rider"), 0);
        var idle = Put(game, Courser, 0);
        game.Emit(new Crewed(rider, gitrog, Saddle: true));
        game.Emit(new ChoiceRecorded(gitrog, "SaddledTurn", game.State.Turn.ToString()));
        var hand = Hand(game, P0);
        var lands = game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand);

        game.DealDamage(gitrog, TargetRef.Of(P1), 6, combat: true);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, rider));
        Assert.Equal(Zone.Battlefield, Where(game, idle));
        // Two cards drawn from a library of Forests, and both put onto the battlefield tapped.
        Assert.Equal(lands + 2, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand));
        Assert.Equal(hand, Hand(game, P0));
    }

    [Fact]
    public void TheGitrogKeepsItsHandsOffCreaturesThatDidntSaddleIt()
    {
        var game = Started();
        var gitrog = Put(game, Cards.Named("The Gitrog, Ravenous Ride"), 0);
        var idle = Put(game, Courser, 0);
        var hand = Hand(game, P0);

        game.DealDamage(gitrog, TargetRef.Of(P1), 6, combat: true);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, idle));
        Assert.Equal(hand, Hand(game, P0));
    }

    [Fact]
    public void CompelBrutalityHasAPlaneswalkerStrikeForItsLoyalty()
    {
        // "• Target planeswalker you control deals damage equal to its loyalty to target creature or planeswalker an opponent controls."
        var game = Started(new EagerAgent(pick: 1));
        var walker = Put(game, Cards.Named("Gideon of the Trials"), 0);
        var loyalty = game.State.Object(walker).CountersOf("loyalty");
        Assert.True(loyalty > 0);
        var victim = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 9), 1);
        Flush(game);

        Cast(game, Cards.Named("Compel Brutality"));

        Assert.Equal(loyalty, game.State.Object(victim).Damage);
    }

    [Fact]
    public void TheRoundsCardsAreExecutable()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "The Speed Demon", "Momentum Breaker", "Absolute Virtue", "Serra Avenger", "Jace Reawakened", "Starting Town", "Innocent Bystander", "Pain Magnification",
                     "Spinneret and Spiderling", "Lady Octopus, Inspired Inventor", "Dreadhound", "Nullstone Gargoyle", "Erayo, Soratami Ascendant // Erayo's Essence",
                     "Geralf, the Fleshwright", "Canyon Vaulter", "Reckless Velocitaur", "Skull Skaab", "Preacher of the Schism", "Triumphant Chomp", "Shanna, Purifying Blade",
                     "The Gitrog, Ravenous Ride", "Compel Brutality",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
