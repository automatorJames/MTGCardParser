using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty-four: cost changes that read an ability's targets, the turn's first ability or
/// next spell, or a keyword's cost (plot, dash, unlock, the {2} of foretelling); what an opponent's spells and abilities
/// can't make a player do (sacrifice, discard, search their own library); untap limits for some players or while a
/// condition holds; tokens of a kind plus one more; and abilities only opponents, or any player at a set time, may
/// activate.
/// </summary>
public sealed class EngineRoundOneHundredFiftyFourTests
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
    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static void Upkeep(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Upkeep, player));
        Settle(game);
    }

    static CardDefinition Golem => Cards.Vanilla("Golem", "{3}", 3, 3);

    static CardDefinition Chimera => Cards.Vanilla("Chimera", "{R}{G}", 2, 2);

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Emit(new Tapped(id));
    }

    static bool IsTapped(Game game, ObjectId id) => game.State.Object(id).Tapped;

    /// <summary>Whether, in a game arranged so, the first player could activate an ability of the permanent returned with exactly this mana.</summary>
    static bool ActivatesFor(string mana, Func<Game, ObjectId> arrange)
    {
        var game = Started();
        var source = arrange(game);
        Settle(game);
        Mana(game, mana);
        return CanActivate(game, source);
    }

    /// <summary>The generic mana the first player would pay to cast a card in their hand.</summary>
    static int Generic(Game game, ObjectId card) => game.CostToCast(game.State.Object(card), P0, game.State.Object(card).Card.ManaCost, null).Generic;

    [Fact]
    public void GhostfireBladeEquipsAColorlessCreatureForLess()
    {
        // "Equip {3}. This Equipment's equip ability costs {2} less to activate if it targets a colorless creature."
        ObjectId WithGolem(Game game)
        {
            Put(game, Golem, 0);
            return Put(game, Cards.Named("Ghostfire Blade"), 0);
        }

        ObjectId WithBear(Game game)
        {
            Put(game, Bear(), 0);
            return Put(game, Cards.Named("Ghostfire Blade"), 0);
        }

        Assert.True(ActivatesFor("{1}", WithGolem));
        Assert.False(ActivatesFor("{2}", WithBear));
        Assert.True(ActivatesFor("{3}", WithBear));

        var game = Started();
        var golem = Put(game, Golem, 0);
        var blade = Put(game, Cards.Named("Ghostfire Blade"), 0);
        Mana(game, "{1}");
        Activate(game, blade);
        Assert.Equal(golem, game.State.Object(blade).AttachedTo);
        Assert.Equal(0, Pool(game));
    }

    [Fact]
    public void WarriorsBladesCostLessForEachCounterOnTheCreature()
    {
        // "Equip {3}. This ability costs {1} less to activate for each +1/+1 counter on the creature it targets."
        ObjectId Arrange(Game game, int counters)
        {
            var bear = Put(game, Bear(), 0);
            if (counters > 0)
                game.Emit(new CountersChanged(bear, "+1/+1", counters));
            return Put(game, Cards.Named("Warrior's Blades"), 0);
        }

        Assert.True(ActivatesFor("{1}", game => Arrange(game, 2)));
        Assert.False(ActivatesFor("{2}", game => Arrange(game, 0)));
        Assert.True(ActivatesFor("{3}", game => Arrange(game, 0)));

        var played = Started();
        var bear = Put(played, Bear(), 0);
        played.Emit(new CountersChanged(bear, "+1/+1", 2));
        var blades = Put(played, Cards.Named("Warrior's Blades"), 0);
        Settle(played);
        Mana(played, "{1}");
        Activate(played, blades);
        Assert.Equal(bear, played.State.Object(blades).AttachedTo);
        Assert.Equal(0, Pool(played));
    }

    [Fact]
    public void DragonfireBladeCostsLessForEachColorOfTheCreature()
    {
        // "Equip {4}. This ability costs {1} less to activate for each color of the creature it targets."
        ObjectId Arrange(Game game, CardDefinition creature)
        {
            Put(game, creature, 0);
            return Put(game, Cards.Named("Dragonfire Blade"), 0);
        }

        Assert.True(ActivatesFor("{2}", game => Arrange(game, Chimera)));
        Assert.False(ActivatesFor("{1}", game => Arrange(game, Chimera)));
        Assert.True(ActivatesFor("{3}", game => Arrange(game, Bear())));
        Assert.False(ActivatesFor("{3}", game => Arrange(game, Golem)));
        Assert.True(ActivatesFor("{4}", game => Arrange(game, Golem)));
    }

    [Fact]
    public void RaftSecurityOfficerTapsASmallCreatureForLess()
    {
        // "{2}, {T}: Tap target creature. This ability costs {1} less to activate if it targets a creature with power 3 or less."
        var game = Started();
        var officer = Put(game, Cards.Named("Raft Security Officer"), 0);
        var cub = Put(game, Cub, 1);
        Mana(game, "{1}");

        Activate(game, officer);

        Assert.True(IsTapped(game, cub));
        Assert.Equal(0, Pool(game));
    }

    [Fact]
    public void LullmagesDominationCostsLessAgainstAFullGraveyard()
    {
        // "This spell costs {3} less to cast if it targets a creature whose controller has eight or more cards in their graveyard."
        var game = Started();
        var ox = Put(game, Ox, 1);
        var spell = Put(game, Cards.Named("Lullmage's Domination"), 0, Zone.Hand);
        var targets = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [new Fixed(0)] = [TargetRef.Of(ox)] };
        int Cost() => game.CostToCast(game.State.Object(spell), P0, game.State.Object(spell).Card.ManaCost.WithX(4), targets).Generic;
        for (var i = 0; i < 7; i++)
            Put(game, Cub, 1, Zone.Graveyard);
        // The caster's own graveyard isn't the one asked about.
        for (var i = 0; i < 9; i++)
            Put(game, Cub, 0, Zone.Graveyard);

        Assert.Equal(4, Cost());
        Put(game, Cub, 1, Zone.Graveyard);
        Assert.Equal(1, Cost());
    }

    [Fact]
    public void HearthElementalCountsInstantsSorceriesAndAdventures()
    {
        // "This spell costs {X} less to cast, where X is the number of cards in your graveyard that are instant cards, sorcery cards, and/or have an Adventure."
        var game = Started();
        var elemental = Put(game, Cards.Named("Hearth Elemental // Stoke Genius"), 0, Zone.Hand);
        var printed = game.State.Object(elemental).Card.ManaCost.Generic;
        Assert.Equal(printed, Generic(game, elemental));

        Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Mind Rot"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Hearth Elemental // Stoke Genius"), 0, Zone.Graveyard);
        Put(game, Bear(), 0, Zone.Graveyard);
        Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Graveyard);

        Assert.Equal(printed - 3, Generic(game, elemental));
    }

    [Fact]
    public void MomoMakesTheFirstFlierOfYourTurnCheaper()
    {
        // "The first non-Lemur creature spell with flying you cast during each of your turns costs {1} less to cast."
        var game = Started();
        Put(game, Cards.Named("Momo, Friendly Flier"), 0);
        var charger = Put(game, Cards.Named("Cosmos Charger"), 0, Zone.Hand);
        var second = Put(game, Cards.Named("Cosmos Charger"), 0, Zone.Hand);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var printed = game.State.Object(charger).Card.ManaCost.Generic;

        Assert.Equal(printed - 1, Generic(game, charger));
        Assert.Equal(1, Generic(game, bear));

        Flush(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == charger && x.Alternative == -1), P0);
        Settle(game);
        Assert.Equal(printed, Generic(game, second));

        // Not on another player's turn.
        NextTurn(game, P1);
        Assert.Equal(printed, Generic(game, second));
        NextTurn(game, P0);
        Assert.Equal(printed - 1, Generic(game, second));
    }

    [Fact]
    public void TezzeretMakesTheFirstArtifactAbilityEachTurnCheaper()
    {
        // "The first activated ability of an artifact you activate each turn costs {2} less to activate."
        var game = Started();
        Put(game, Cards.Named("Tezzeret, Betrayer of Flesh"), 0);
        var first = Put(game, Cards.Named("Rod of Ruin"), 0);
        var second = Put(game, Cards.Named("Rod of Ruin"), 0);
        Mana(game, "{1}");
        Assert.True(CanActivate(game, first));

        Activate(game, first);
        Assert.Equal(0, Pool(game));
        Assert.Equal(19, Life(game, P1));

        Mana(game, "{2}");
        Assert.False(CanActivate(game, second));
        Mana(game, "{1}");
        Assert.True(CanActivate(game, second));

        NextTurn(game, P1);
        NextTurn(game, P0);
        Assert.Equal(3, Pool(game));
        game.Emit(new Untapped(first));
        Assert.True(CanActivate(game, first));
    }

    [Fact]
    public void KazaMakesTheNextInstantOrSorceryCheaperByItsWizards()
    {
        // "{T}: The next instant or sorcery spell you cast this turn costs {X} less to cast, where X is the number of Wizards you control as this ability resolves."
        var game = Started();
        var kaza = Put(game, Cards.Named("Kaza, Roil Chaser"), 0);
        Put(game, Bear("Mage", "Wizard"), 0);
        var peer = Put(game, Cards.Named("Peer into the Abyss"), 0, Zone.Hand);
        var rot = Put(game, Cards.Named("Mind Rot"), 0, Zone.Hand);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var printed = game.State.Object(peer).Card.ManaCost.Generic;
        var wizards = game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Wizard"));
        Assert.Equal(2, wizards);

        Activate(game, kaza);

        Assert.Equal(printed - 2, Generic(game, peer));
        Assert.Equal(1, Generic(game, bear));
        // Mind Rot, {2}{B}, for {B}; the one after it costs what it says.
        Mana(game, "{B}");
        Assert.True(CanCast(game, rot));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rot), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, rot));
        Assert.Equal(printed, Generic(game, peer));
    }

    [Fact]
    public void MaelstromMuseMakesTheNextSpellCheaperByItsPower()
    {
        // "Whenever this creature attacks, the next instant or sorcery spell you cast this turn costs {X} less to cast, where X is this creature's power as this ability resolves."
        var game = Started();
        var muse = Put(game, Cards.Named("Maelstrom Muse"), 0);
        var peer = Put(game, Cards.Named("Peer into the Abyss"), 0, Zone.Hand);
        var printed = game.State.Object(peer).Card.ManaCost.Generic;
        var power = Characteristics.Of(game.State, game.State.Object(muse)).Power;
        Assert.True(power > 0);

        game.Emit(new AttackersDeclared(P0, [muse]));
        Settle(game);

        Assert.Equal(Math.Max(0, printed - power), Generic(game, peer));
        NextTurn(game, P1);
        NextTurn(game, P0);
        Assert.Equal(printed, Generic(game, peer));
    }

    [Fact]
    public void DocAurlockPlotsForLess()
    {
        // "Plotting cards from your hand costs {2} less." Longhorn Sharpshooter: plot {3}{R}.
        bool CanPlot(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == Game.PlotExile);

        var without = Started();
        var plain = Put(without, Cards.Named("Longhorn Sharpshooter"), 0, Zone.Hand);
        Mana(without, "{1}{R}");
        Assert.False(CanPlot(without, plain));

        var game = Started();
        Put(game, Cards.Named("Doc Aurlock, Grizzled Genius"), 0);
        var sharpshooter = Put(game, Cards.Named("Longhorn Sharpshooter"), 0, Zone.Hand);
        Mana(game, "{1}{R}");
        Assert.True(CanPlot(game, sharpshooter));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == sharpshooter && x.Alternative == Game.PlotExile), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, sharpshooter));
        Assert.Equal(0, Pool(game));
    }

    [Fact]
    public void WarbringerDashesForLess()
    {
        // "Dash costs you pay cost {2} less." Alesha's Vanguard: dash {2}{B}.
        var without = Started();
        var plain = Put(without, Cards.Named("Alesha's Vanguard"), 0, Zone.Hand);
        Mana(without, "{B}");
        Assert.False(CanCast(without, plain));

        var game = Started();
        Put(game, Cards.Named("Warbringer"), 0);
        var vanguard = Put(game, Cards.Named("Alesha's Vanguard"), 0, Zone.Hand);
        Mana(game, "{B}");
        var dash = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == vanguard);
        Assert.NotEqual(-1, dash.Alternative);

        game.Take(dash, P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, vanguard));
        Assert.Equal(0, Pool(game));
        // An opponent's dash costs what it says.
        var theirs = Put(game, Cards.Named("Alesha's Vanguard"), 1, Zone.Hand);
        NextTurn(game, P1);
        Mana(game, "{B}", 1);
        Assert.False(CanCast(game, theirs, P1));
    }

    [Fact]
    public void InquisitiveGlimmerUnlocksDoorsForLess()
    {
        // "Unlock costs you pay cost {1} less." Widow's Walk: {3}{B}.
        ObjectId Room(Game game)
        {
            var room = Put(game, Cards.Named("Derelict Attic // Widow's Walk"), 0, Zone.Hand);
            Flush(game);
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == room && x.Alternative == -1), P0);
            Settle(game);
            Assert.Equal(Zone.Battlefield, Where(game, room));
            return room;
        }

        var without = Started();
        Room(without);
        var floating = Pool(without);
        Assert.NotEmpty(without.LegalActions(P0).OfType<UnlockDoor>());
        without.Take(without.LegalActions(P0).OfType<UnlockDoor>().First(), P0);
        Assert.Equal(floating - 4, Pool(without));

        var game = Started();
        Put(game, Cards.Named("Inquisitive Glimmer"), 0);
        var room = Room(game);
        floating = Pool(game);
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().First(), P0);
        Assert.Equal(floating - 3, Pool(game));
        Assert.True(Game.FullyUnlocked(game.State.Object(room)));
    }

    [Fact]
    public void CosmosChargerForetellsForLessOnAnyTurn()
    {
        // "Foretelling cards from your hand costs {1} less and can be done on any player's turn."
        bool CanForetell(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == Game.ForetellExile);

        var without = Started();
        var plain = Put(without, Cards.Named("Demon Bolt"), 0, Zone.Hand);
        Mana(without, "{1}");
        Assert.False(CanForetell(without, plain));
        Mana(without, "{1}");
        Assert.True(CanForetell(without, plain));
        NextTurn(without, P1);
        Mana(without, "{2}");
        Assert.False(CanForetell(without, plain));

        var game = Started();
        Put(game, Cards.Named("Cosmos Charger"), 0);
        var bolt = Put(game, Cards.Named("Demon Bolt"), 0, Zone.Hand);
        NextTurn(game, P1);
        Mana(game, "{1}");
        Assert.True(CanForetell(game, bolt));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt && x.Alternative == Game.ForetellExile), P0);
        Assert.True(game.State.Object(bolt) is { Zone: Zone.Exile, FaceDown: true });
        Assert.Equal(0, Pool(game));
    }

    [Fact]
    public void BladeholdWarWhipMakesOtherEquipmentCheaperToEquip()
    {
        // "Equip abilities you activate of other Equipment cost {1} less to activate."
        ObjectId Arrange(Game game, bool whip)
        {
            Put(game, Bear(), 0);
            if (whip)
                Put(game, Cards.Named("Bladehold War-Whip"), 0);
            return Put(game, Cards.Named("Ghostfire Blade"), 0);
        }

        Assert.True(ActivatesFor("{2}", game => Arrange(game, true)));
        Assert.False(ActivatesFor("{2}", game => Arrange(game, false)));
        Assert.False(ActivatesFor("{1}", game => Arrange(game, true)));

        // Its own equip, {3}{R}{W}, costs what it says.
        ObjectId Whip(Game game)
        {
            Put(game, Bear(), 0);
            return Put(game, Cards.Named("Bladehold War-Whip"), 0);
        }

        Assert.False(ActivatesFor("{2}{R}{W}", Whip));
        Assert.True(ActivatesFor("{3}{R}{W}", Whip));
    }

    [Fact]
    public void SigardaIsNotSacrificedToAnOpponentsSpell()
    {
        // "Spells and abilities your opponents control can't cause you to sacrifice permanents."
        var control = Started();
        var bear = Put(control, Bear(), 1);
        Flush(control);
        Cast(control, Cards.Named("Devour Flesh"));
        Assert.Equal(Zone.Graveyard, Where(control, bear));

        var game = Started();
        var sigarda = Put(game, Cards.Named("Sigarda, Host of Herons"), 1);
        Flush(game);
        Cast(game, Cards.Named("Devour Flesh"));
        Assert.Equal(Zone.Battlefield, Where(game, sigarda));
    }

    [Fact]
    public void SigardasControllerStillSacrificesToTheirOwnSpell()
    {
        var game = Started();
        var sigarda = Put(game, Cards.Named("Sigarda, Host of Herons"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Put(game, Bear(), 0, Zone.Hand);
        Flush(game);

        Cast(game, Cards.Named("Smallpox"));

        Assert.Equal(Zone.Graveyard, Where(game, sigarda));
        Assert.Equal(Zone.Graveyard, Where(game, forest));
    }

    [Fact]
    public void TajuruPreserverKeepsItsControllersPermanentsThroughSmallpox()
    {
        // "Each player loses 1 life, discards a card, sacrifices a creature of their choice, then sacrifices a land of their choice."
        var game = Started();
        var preserver = Put(game, Cards.Named("Tajuru Preserver"), 1);
        var theirLand = Put(game, Cards.Basic("Plains"), 1);
        var theirCard = Put(game, Bear(), 1, Zone.Hand);
        var bear = Put(game, Bear(), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Flush(game);

        Cast(game, Cards.Named("Smallpox"));

        Assert.Equal(Zone.Battlefield, Where(game, preserver));
        Assert.Equal(Zone.Battlefield, Where(game, theirLand));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, forest));
        // The rest of it still happens to them.
        Assert.Equal(19, Life(game, P1));
        Assert.Equal(Zone.Graveyard, Where(game, theirCard));
    }

    [Fact]
    public void TamiyoKeepsHerControllersHandAndPermanents()
    {
        // "Spells and abilities your opponents control can't cause you to discard cards or sacrifice permanents."
        var control = Started();
        for (var i = 0; i < 3; i++)
            Put(control, Bear(), 1, Zone.Hand);
        Flush(control);
        Cast(control, Cards.Named("Mind Rot"));
        Assert.Equal(1, Hand(control, P1));

        var game = Started();
        var tamiyo = Put(game, Cards.Named("Tamiyo, Collector of Tales"), 1);
        var theirBear = Put(game, Bear(), 1);
        for (var i = 0; i < 3; i++)
            Put(game, Bear(), 1, Zone.Hand);
        Flush(game);

        Cast(game, Cards.Named("Mind Rot"));
        Assert.Equal(3, Hand(game, P1));

        Flush(game);
        Cast(game, Cards.Named("Smallpox"));
        Assert.Equal(3, Hand(game, P1));
        Assert.Equal(Zone.Battlefield, Where(game, theirBear));
        Assert.Equal(Zone.Battlefield, Where(game, tamiyo));
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void AshiokStopsAnOpponentSearchingTheirOwnLibrary()
    {
        // "Spells and abilities your opponents control can't cause their controller to search their library."
        int Forests(Game game) => game.BattlefieldOf(0).Count(x => x.Card.Name == "Forest");

        var game = Started();
        Put(game, Cards.Named("Ashiok, Dream Render"), 1);
        Flush(game);
        Cast(game, Cards.Named("Rampant Growth"));
        Assert.Equal(0, Forests(game));

        // Its controller's own searching is untouched.
        var own = Started();
        Put(own, Cards.Named("Ashiok, Dream Render"), 0);
        Flush(own);
        Cast(own, Cards.Named("Rampant Growth"));
        Assert.Equal(1, Forests(own));
    }

    [Fact]
    public void MunghaWurmsControllerUntapsOneLand()
    {
        // "You can't untap more than one land during your untap step."
        var game = Started();
        Put(game, Cards.Named("Mungha Wurm"), 0);
        var lands = Lands(game, "Forest", 3);
        var bear = Put(game, Bear(), 0);
        var theirs = Lands(game, "Plains", 3, 1);
        Tap(game, lands);
        Tap(game, bear);
        Tap(game, theirs);

        game.PlayTurn(P1);
        Assert.All(theirs, x => Assert.False(IsTapped(game, x)));

        game.PlayTurn(P0);
        Assert.Equal(1, lands.Count(x => !IsTapped(game, x)));
        Assert.False(IsTapped(game, bear));
    }

    [Fact]
    public void StaticOrbHoldsAllButTwoWhileItIsUntapped()
    {
        // "As long as this artifact is untapped, players can't untap more than two permanents during their untap steps."
        var game = Started();
        var orb = Put(game, Cards.Named("Static Orb"), 0);
        var lands = Lands(game, "Forest", 3);
        var bear = Put(game, Bear(), 0);
        Tap(game, lands);
        Tap(game, bear);

        game.PlayTurn(P0);
        Assert.Equal(2, lands.Append(bear).Count(x => !IsTapped(game, x)));

        // Tapped, it holds nothing: everything untaps, the Orb with it.
        Tap(game, lands.Append(bear).Where(x => !IsTapped(game, x)).ToArray());
        Tap(game, orb);
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.All(lands.Append(bear).Append(orb), x => Assert.False(IsTapped(game, x)));
    }

    [Fact]
    public void DovinBaansEmblemHoldsHisOpponentsPermanents()
    {
        // "[−7]: You get an emblem with "Your opponents can't untap more than two permanents during their untap steps.""
        var game = Started();
        var dovin = Put(game, Cards.Named("Dovin Baan"), 0);
        game.Emit(new CountersChanged(dovin, "loyalty", 7 - game.State.Object(dovin).CountersOf("loyalty")));
        var mine = Lands(game, "Forest", 4);
        var theirs = Lands(game, "Plains", 4, 1);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == dovin && x.Index == 2), P0);
        Settle(game);
        Assert.Single(game.State.Emblems);

        Tap(game, mine);
        Tap(game, theirs);
        game.PlayTurn(P1);
        Assert.Equal(2, theirs.Count(x => !IsTapped(game, x)));
        game.PlayTurn(P0);
        Assert.All(mine, x => Assert.False(IsTapped(game, x)));
    }

    [Fact]
    public void XornAddsATreasureToTreasures()
    {
        // "If you would create one or more Treasure tokens, instead create those tokens plus an additional Treasure token."
        int Count(Game game, int player, string subtype) => game.BattlefieldOf(player).Count(x => x.IsToken && x.Card.Subtypes.Contains(subtype));

        var game = Started();
        Put(game, Cards.Named("Xorn"), 0);

        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        Assert.Equal(2, Count(game, 0, "Treasure"));

        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        Assert.Equal(1, Count(game, 0, "Food"));
        Assert.Equal(2, Count(game, 0, "Treasure"));

        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P1);
        Assert.Equal(1, Count(game, 1, "Treasure"));
    }

    [Fact]
    public void WorldwalkerHelmAddsAMapToArtifactTokens()
    {
        // "If you would create one or more artifact tokens, instead create those tokens plus an additional Map token."
        int Count(Game game, int player, string subtype) => game.BattlefieldOf(player).Count(x => x.IsToken && x.Card.Subtypes.Contains(subtype));

        var game = Started();
        Put(game, Cards.Named("Worldwalker Helm"), 0);

        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        Assert.Equal(1, Count(game, 0, "Treasure"));
        Assert.Equal(1, Count(game, 0, "Map"));

        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P1);
        Assert.Equal(1, Count(game, 0, "Map"));
        Assert.Equal(0, Count(game, 1, "Map"));
    }

    [Theory]
    [InlineData("Clergy of the Holy Nimbus", "{1}")]
    [InlineData("Knight of the Holy Nimbus", "{2}")]
    public void OnlyAnOpponentTurnsOffTheNimbus(string name, string cost)
    {
        // "{1}: This creature can't be regenerated this turn. Only your opponents may activate this ability."
        var game = Started();
        var creature = Put(game, Cards.Named(name), 0);
        Flush(game);
        Assert.False(CanActivate(game, creature));

        Mana(game, cost, 1);
        Assert.True(CanActivate(game, creature, P1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == creature), P1);
        Settle(game);
        Assert.Equal(0, game.State.Player(P1).Pool.Total);

        // Destroyed now, it stays destroyed.
        game.Destroy(creature);
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, creature));
    }

    [Fact]
    public void TheNimbusRegeneratesWhenNoOpponentPays()
    {
        var game = Started();
        var clergy = Put(game, Cards.Named("Clergy of the Holy Nimbus"), 0);
        game.Destroy(clergy);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, clergy));
    }

    [Fact]
    public void SoulRansomIsBoughtBackByAnOpponent()
    {
        // "Discard two cards: This Aura's controller sacrifices it, then draws two cards. Only your opponents may activate this ability."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var ransom = Put(game, Cards.Named("Soul Ransom"), 0, attachTo: bear);
        Settle(game);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        for (var i = 0; i < 2; i++)
            Put(game, Cub, 1, Zone.Hand);
        var hand = Hand(game, P0);
        Assert.False(CanActivate(game, ransom));

        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == ransom), P1);
        Settle(game);

        Assert.Equal(0, Hand(game, P1));
        Assert.Equal(Zone.Graveyard, Where(game, ransom));
        Assert.Equal(hand + 2, Hand(game, P0));
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void DetentionVortexIsDestroyedByAnOpponentAsASorcery()
    {
        // "{3}: Destroy this Aura. Only your opponents may activate this ability and only as a sorcery."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var vortex = Put(game, Cards.Named("Detention Vortex"), 0, attachTo: bear);
        Flush(game);
        Flush(game, 1);
        Assert.False(CanActivate(game, vortex));
        Assert.False(CanActivate(game, vortex, P1));

        NextTurn(game, P1);
        Flush(game, 1);
        Assert.True(CanActivate(game, vortex, P1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == vortex), P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, vortex));
    }

    [Fact]
    public void InfiniteHourglassIsWoundDownByAnyPlayerDuringAnUpkeep()
    {
        // "{3}: Remove a time counter from this artifact. Any player may activate this ability but only during any upkeep step."
        var game = Started();
        var hourglass = Put(game, Cards.Named("Infinite Hourglass"), 0);
        game.Emit(new CountersChanged(hourglass, "time", 2));
        Flush(game);
        Flush(game, 1);
        Assert.False(CanActivate(game, hourglass));
        Assert.False(CanActivate(game, hourglass, P1));

        Upkeep(game, P1);
        Flush(game);
        Flush(game, 1);
        Assert.True(CanActivate(game, hourglass));
        Assert.True(CanActivate(game, hourglass, P1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == hourglass), P1);
        Settle(game);
        Assert.Equal(1, game.State.Object(hourglass).CountersOf("time"));
    }

    [Fact]
    public void ManaCacheIsDrawnOnByThePlayerWhoseTurnItIs()
    {
        // "Remove a charge counter from this enchantment: Add {C}. Any player may activate this ability but only during their turn before the end step."
        var game = Started();
        var cache = Put(game, Cards.Named("Mana Cache"), 0);
        game.Emit(new CountersChanged(cache, "charge", 3));
        Assert.True(CanActivate(game, cache));
        Assert.False(CanActivate(game, cache, P1));

        NextTurn(game, P1);
        Assert.False(CanActivate(game, cache));
        Assert.True(CanActivate(game, cache, P1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == cache), P1);
        Assert.Equal(1, game.State.Player(P1).Pool.Total);
        Assert.Equal(2, game.State.Object(cache).CountersOf("charge"));

        game.Emit(new StepBegan(Step.End, P1));
        Assert.False(CanActivate(game, cache, P1));
    }

    [Fact]
    public void AllIsDustSparesWhatHasNoColor()
    {
        // "Each player sacrifices all permanents they control that are one or more colors."
        var game = Started();
        var golem = Put(game, Golem, 0);
        var bear = Put(game, Bear(), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var theirs = Put(game, Bear(), 1);
        var theirGolem = Put(game, Golem, 1);
        Flush(game);

        Cast(game, Cards.Named("All Is Dust"));

        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, theirs));
        Assert.Equal(Zone.Battlefield, Where(game, golem));
        Assert.Equal(Zone.Battlefield, Where(game, theirGolem));
        Assert.Equal(Zone.Battlefield, Where(game, forest));
    }

    [Fact]
    public void EldraziAggressorHasHasteBesideAnotherColorlessCreature()
    {
        // "This creature has haste as long as you control another colorless creature."
        var game = Started();
        var aggressor = Put(game, Cards.Named("Eldrazi Aggressor"), 0);
        Put(game, Bear(), 0);
        Assert.False(Characteristics.Of(game.State, game.State.Object(aggressor)).HasKeyword("Haste"));

        Put(game, Golem, 0);
        Assert.True(Characteristics.Of(game.State, game.State.Object(aggressor)).HasKeyword("Haste"));
    }

    [Fact]
    public void ForerunnerOfSlaughterTargetsOnlyColorlessCreatures()
    {
        // "{1}: Target colorless creature gains haste until end of turn."
        var game = Started();
        var forerunner = Put(game, Cards.Named("Forerunner of Slaughter"), 0);
        var bear = Put(game, Bear(), 1);
        Mana(game, "{1}");

        Activate(game, forerunner);

        Assert.True(Characteristics.Of(game.State, game.State.Object(forerunner)).HasKeyword("Haste"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("Haste"));
    }

    [Fact]
    public void TheRoundsCardsAreExecutable()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Ashiok, Dream Render", "Bladehold War-Whip", "Clergy of the Holy Nimbus", "Cosmos Charger", "Detention Vortex", "Doc Aurlock, Grizzled Genius", "Dovin Baan",
                     "Dragonfire Blade", "Ghostfire Blade", "Hearth Elemental // Stoke Genius", "Infinite Hourglass", "Inquisitive Glimmer", "Kaza, Roil Chaser",
                     "Knight of the Holy Nimbus", "Lullmage's Domination", "Maelstrom Muse", "Mana Cache", "Momo, Friendly Flier", "Mungha Wurm", "Sigarda, Host of Herons",
                     "Soul Ransom", "Static Orb", "Tajuru Preserver", "Tamiyo, Collector of Tales", "Tezzeret, Betrayer of Flesh", "Warbringer", "Warrior's Blades",
                     "Worldwalker Helm", "Xorn",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
