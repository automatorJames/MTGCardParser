namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 065: keyword actions done by a trigger (scry, surveil, amass, proliferate, goad, detain, ...), abilities given until end of turn, and an X read off what triggered.</summary>
public sealed class Parcel065Tests : CardPlay
{
    const int Plotted = -11, Warp = -12, Prototype = -23, FaceDown = -3, Foretold = -7;

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Combat(game, step, []);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, bool surveil = false, PlayerId? of = null) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static string Surveiled(Game game) => Scried(game, true);

    static int Clues(Game game, PlayerId? of = null) => Tokens(game, of).Count(x => x.Card.Subtypes.Contains("Clue"));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static string Army(Game game) => string.Join(", ", Tokens(game).Where(x => x.Card.Subtypes.Contains("Army")).Select(x => PT(game, x.Id) + " " + string.Join(" ", Now(game, x.Id).Subtypes.Order())));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static ObjectId Add(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe") => Add(game, Creature(name, power, toughness), P1);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0, Zone.Graveyard);
        Settle(game);
        return id;
    }

    static CardDefinition Spell(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static CardDefinition Legend(string cost, string name = "Legend") => Creature(name, cost: cost) with { Supertypes = ["Legendary"] };

    /// <summary>Destroys these at the same time.</summary>
    static void Together(Game game, params ObjectId[] ids)
    {
        game.DestroyTogether(ids);
        Settle(game);
    }

    static void Goes(Game game, ObjectId id, Zone zone = Zone.Hand)
    {
        game.MoveToZone(id, zone);
        Settle(game);
    }

    /// <summary>Whether the card is offered, from where it is, for this mana.</summary>
    static bool For(Game game, ObjectId card, string mana, int? way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card && (way is null || cast.Alternative == way) || way is null && x is PlayLand land && land.Card == card);
    }

    /// <summary>Casts (or plays, or foretells) the card from where it is for this mana.</summary>
    static void As(Game game, ObjectId card, string mana, int? way = null, PlayerId? by = null, bool settle = true)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).First(x => x is CastSpell cast && cast.Card == card && (way is null || cast.Alternative == way) || way is null && x is PlayLand land && land.Card == card), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
    }

    static bool Bars(Game game, ObjectId id, string what) => Now(game, id).Cant(what);

    static bool Goaded(Game game, ObjectId id) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains("Goaded") == true && x.ActiveIn(game.State));

    /// <summary>Which of these attack in the active player's combat, when the player sends all of them or, with <paramref name="forced"/>, none.</summary>
    static string Attack(Game game, ObjectId[] ids, bool forced = false)
    {
        Combat(game, Step.BeginCombat, forced ? [] : ids);
        Combat(game, Step.DeclareAttackers, forced ? [] : ids);
        var sent = string.Concat(ids.Select(x => game.State.Object(x).Attacking ? 'T' : 'F'));
        game.Emit(new CombatEnded());
        return sent;
    }

    /// <summary>Casts a Shock with this mana, the ward's included: by default at something of the other player's.</summary>
    static ObjectId Shock(Game game, PlayerId by, string mana)
    {
        var shock = Held(game, Named("Shock"), by);
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by));
        game.Take(game.LegalActions(by).OfType<CastSpell>().First(x => x.Card == shock), by);
        Settle(game);
        return shock;
    }

    [Fact]
    public void Aetherwind_Basker_stores_energy_and_grows_with_it()
    {
        var game = Start();
        Foe(game);
        Add(game, Bear);
        var it = Play(game, "Aetherwind Basker", "{4}{G}{G}{G}");
        Assert.Equal((2, true, 0), (game.P0().Energy, Has(game, it, "Trample"), game.P1().Energy));
        Fight(game, [it]);
        Assert.Equal((4, 13), (game.P0().Energy, Life(game, P1)));
        Pay(game, it);
        Assert.Equal((3, "8/8"), (game.P0().Energy, PT(game, it)));
        game.Emit(new EnergyChanged(P0, -3));
        Assert.False(Offered(game, it, "{G}"));
        Turn(game, P1);
        Assert.Equal("7/7", PT(game, it));
    }

    [Fact]
    public void Rivaz_of_the_Claw_casts_one_Dragon_a_turn_from_the_graveyard()
    {
        var game = Start();
        var rivaz = Play(game, "Rivaz of the Claw", "{1}{B}{R}");
        Assert.True(Has(game, rivaz, "Menace"));
        CardDefinition drake = Creature("Drake", 4, 4, "Dragon", "{2}"), egg = Thing("Dragon's Egg", "{2}", "Artifact") with { Subtypes = ["Dragon"] };
        var (one, two, bear, other) = (Dead(game, drake), Dead(game, drake), Dead(game, Creature("Bear", cost: "{2}")), Dead(game, egg));
        game.Emit(new Tapped(rivaz));
        Assert.Equal((false, false), (For(game, bear, "{2}"), For(game, other, "{2}")));
        As(game, one, "{2}");
        Assert.False(For(game, two, "{2}"));
        var held = Held(game, drake);
        As(game, held, "{2}");
        Together(game, one, held);
        Assert.Equal("Exile,Graveyard", Zones(game, one, held));
        Turn(game, P1);
        Assert.False(For(game, two, "{2}"));
        Turn(game, P0);
        game.Emit(new Tapped(rivaz));
        Assert.True(For(game, two, "{2}"));
    }

    [Theory]
    [InlineData("Dragon", true)]
    [InlineData("Bear", false)]
    public void Rivaz_of_the_Claw_makes_mana_for_Dragons_alone(string type, bool castable)
    {
        var game = Start();
        Enter(game, "Rivaz of the Claw");
        Assert.False(For(game, Held(game, Creature("Three", 4, 4, type, "{U}{G}{G}")), ""));
        var one = Held(game, Creature("One", 4, 4, type, "{U}{G}"));
        Assert.Equal(castable, For(game, one, ""));
        if (castable) As(game, one, "");
        Assert.Equal(castable ? Zone.Battlefield : Zone.Hand, In(game, one));
    }

    [Fact]
    public void Eloise_investigates_deaths_and_surveils_for_tokens()
    {
        var game = Start();
        var (foe, bear) = (Foe(game), Add(game, Bear));
        var it = Play(game, "Eloise, Nephalia Sleuth", "{3}{U}{B}");
        var stone = Enter(game, "Mind Stone");
        Dies(game, foe);
        Assert.Equal(0, Clues(game));
        Dies(game, bear);
        Assert.Equal(1, Clues(game));
        Pay(game, stone, "{1}{T}", "sacrifice");
        Assert.Equal((1, ""), (Hand(game), Surveiled(game)));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((2, "1", 0), (Hand(game), Surveiled(game), Clues(game)));
        Dies(game, it);
        Assert.Equal(0, Clues(game));
    }

    [Fact]
    public void Unshakable_Tail_surveils_and_investigates_creature_cards()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Unshakable Tail", "{2}{B}");
        Assert.Equal(("1", 0), (Surveiled(game), Clues(game)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("1", Surveiled(game));
        var bear = Held(game, Bear);
        game.Discard(P0, bear);
        Settle(game);
        Assert.Equal(0, Clues(game));
        Top(game, Bear);
        Top(game, Bear);
        Cast(game, "Thought Scour");
        Assert.Equal(1, Clues(game));
        Dies(game, it);
        Assert.Equal(1, Clues(game));
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Hand, 0), (In(game, it), Clues(game)));
    }

    [Fact]
    public void Unshakable_Tail_surveils_a_creature_card_away_in_your_upkeep()
    {
        var game = Start(new Do("Test Bear", few: true));
        Enter(game, "Unshakable Tail");
        var top = Top(game, Bear);
        Begin(game, Step.Upkeep);
        Assert.Equal(("1,1", Zone.Graveyard, 1), (Surveiled(game), In(game, top), Clues(game)));
    }

    [Fact]
    public void Sapphire_Dragon_counters_first_and_scries_in_combat()
    {
        var game = Start(new Do("Trick"));
        var it = Held(game, Named("Sapphire Dragon // Psionic Pulse"));
        var creature = Held(game, Bear, P1);
        Turn(game, P1);
        Mana(game, 4, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == creature), P1);
        Assert.False(For(game, it, "{2}{U}"));
        Settle(game);
        var trick = Cast(game, Spell(), P1, settle: false);
        As(game, it, "{2}{U}");
        Assert.Equal("Graveyard,Exile", Zones(game, trick, it));
        Turn(game, P0);
        As(game, it, "{5}{U}{U}");
        Assert.Equal(("5/6", true, ""), (PT(game, it), Has(game, it, "Flying"), Scried(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal("2", Scried(game));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Turn(game, P1);
        Fight(game, [creature], (it, creature));
        Assert.Equal(("2,2", Zone.Graveyard), (Scried(game), In(game, creature)));
    }

    [Fact]
    public void Clandestine_Meddler_suspects_another_of_yours_and_surveils_once()
    {
        var game = Start(new Do("Foe|Clandestine Meddler|Friend"));
        var (foe, friend, plain) = (Foe(game), Add(game, Creature("Friend")), Add(game, Bear));
        var it = Play(game, "Clandestine Meddler", "{2}{B}");
        Assert.Equal((false, false, true, true), (Has(game, foe, "Menace"), Has(game, it, "Menace"), Has(game, friend, "Menace"), Bars(game, friend, "Block")));
        Turn(game, P1);
        Fight(game, [foe], (friend, foe));
        Assert.Equal(18, Life(game));
        Turn(game, P0);
        Fight(game, [plain, it]);
        Assert.Equal("", Surveiled(game));
        Turn(game, P0, Step.Untap);
        game.Emit(new StepBegan(Step.Main1, P0));
        var offender = Enter(game, "Repeat Offender");
        Use(game, offender);
        Fight(game, [friend, offender, plain]);
        Assert.Equal("1", Surveiled(game));
    }

    [Fact]
    public void Clandestine_Meddler_may_suspect_nobody()
    {
        var game = Start(new Do("Nobody", few: true));
        var friend = Add(game, Creature("Friend"));
        Cast(game, "Clandestine Meddler");
        Assert.False(Has(game, friend, "Menace"));
    }

    [Fact]
    public void Dromoka_bolsters_for_each_attacking_Dragon()
    {
        var game = Start(new Do("Runt"));
        var it = Play(game, "Dromoka, the Eternal", "{3}{G}{W}");
        var (drake, runt, foe) = (Add(game, Creature("Drake", 4, 6, "Dragon")), Add(game, Creature("Runt", 1, 1)), Foe(game, 0, 1));
        Fight(game, [runt]);
        Assert.Equal((0, true), (Counters(game, runt), Has(game, it, "Flying")));
        Turn(game, P0, Step.Untap);
        Fight(game, [it, drake]);
        Assert.Equal((4, 0, 0, 0), (Counters(game, runt), Counters(game, it), Counters(game, drake), Counters(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aqueous_Form_slips_past_blockers_and_scries_for_its_controller(bool mine)
    {
        var game = Start(new Do("Runner"));
        var runner = Add(game, Creature("Runner"), mine ? P0 : P1);
        var wall = Add(game, Creature("Wall", 0, 9), mine ? P1 : P0);
        Play(game, "Aqueous Form", "{U}");
        if (!mine) Turn(game, P1);
        Fight(game, [runner], (wall, runner));
        Assert.Equal((18, "1", ""), (Life(game, mine ? P1 : P0), Scried(game), Scried(game, of: P1)));
    }

    [Fact]
    public void Attentive_Sunscribe_scries_as_it_becomes_tapped()
    {
        var game = Start();
        var (it, bear) = (Play(game, "Attentive Sunscribe", "{1}{W}"), Add(game, Bear));
        Fight(game, [bear]);
        Assert.Equal("", Scried(game));
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal("1", Scried(game));
        game.Tap(it);
        Settle(game);
        Assert.Equal("1", Scried(game));
        game.Untap(it);
        game.Tap(it);
        Settle(game);
        Assert.Equal("1,1", Scried(game));
    }

    [Theory]
    [InlineData(2, "1")]
    [InlineData(0, "")]
    public void Great_Fierce_Bee_scries_once_for_others_that_die_together(int others, string scried)
    {
        var game = Start();
        var it = Play(game, "Great Fierce Bee", "{2}{B}");
        Assert.True(Has(game, it, "Flying"));
        for (var i = 0; i < others; i++) Add(game, Bear, new PlayerId(i));
        Cast(game, "Day of Judgment");
        Assert.Equal((Zone.Graveyard, scried), (In(game, it), Scried(game)));
    }

    [Fact]
    public void Catacomb_Sifter_scries_as_its_Scion_dies()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Catacomb Sifter", "{1}{B}{G}");
        Assert.Equal(("1/1 Colorless Creature Eldrazi Scion", 0), (Made(game), Now(game, it).Colors.Count));
        Dies(game, foe);
        Assert.Equal("", Scried(game));
        Pay(game, Tokens(game)[0].Id, left: 1);
        Assert.Equal((1, "1", 0), (game.P0().Pool.Colorless, Scried(game), Tokens(game).Count));
        Dies(game, it);
        Assert.Equal("1", Scried(game));
    }

    [Fact]
    public void Gift_of_Compleation_incubates_a_Phyrexian_and_surveils_when_it_dies()
    {
        var game = Start();
        Play(game, "Gift of Compleation", "{1}{B}");
        var token = Tokens(game).Single().Id;
        Assert.Equal((3, false), (Counters(game, token), Now(game, token).Types.Contains("Creature")));
        Pay(game, token, "{2}");
        Assert.Equal("3/3 Colorless Artifact Creature Phyrexian", Looks(game, token));
        Dies(game, Add(game, Creature("Theirs", type: "Phyrexian"), P1));
        Dies(game, Add(game, Bear));
        Assert.Equal("", Surveiled(game));
        Dies(game, token);
        Assert.Equal("1", Surveiled(game));
    }

    [Fact]
    public void Reaper_of_the_Wilds_scries_for_any_other_death_and_arms_itself()
    {
        var game = Start();
        var it = Play(game, "Reaper of the Wilds", "{2}{B}{G}");
        Together(game, Foe(game), Add(game, Bear));
        Assert.Equal("1,1", Scried(game));
        Pay(game, it, "{B}");
        Assert.Equal((true, false), (Has(game, it, "Deathtouch"), Has(game, it, "Hexproof")));
        Pay(game, it, "{1}{G}");
        Assert.True(Has(game, it, "Hexproof"));
        Turn(game, P1);
        Assert.Equal((false, false), (Has(game, it, "Deathtouch"), Has(game, it, "Hexproof")));
        Dies(game, it);
        Assert.Equal("1,1", Scried(game));
    }

    [Fact]
    public void Shadows_of_the_Past_scries_for_each_death_and_drains_with_four_dead()
    {
        var game = Start();
        var it = Play(game, "Shadows of the Past", "{1}{B}");
        Together(game, Foe(game), Add(game, Bear));
        Assert.Equal("1,1", Scried(game));
        for (var i = 0; i < 2; i++) Dead(game, Bear);
        Assert.False(Offered(game, it, "{4}{B}"));
        Dead(game, Bear);
        Pay(game, it, "{4}{B}");
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(4, "2")]
    [InlineData(5, "")]
    public void Failed_Conversion_surveils_two_when_its_creature_dies(int toughness, string surveiled)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, toughness);
        Play(game, "Failed Conversion", "{4}{B}");
        Assert.Equal(surveiled, Surveiled(game));
        if (surveiled == "") Assert.Equal("1/1", PT(game, foe));
        else Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Warteye_Witch_scries_for_itself_and_yours()
    {
        var game = Start();
        var it = Play(game, "Warteye Witch", "{2}{B}");
        Dies(game, Foe(game));
        Assert.Equal("", Scried(game));
        Together(game, it, Add(game, Bear));
        Assert.Equal("1,1", Scried(game));
    }

    [Theory]
    [InlineData("Rabbit", true)]
    [InlineData("Bat", true)]
    [InlineData("Bird", true)]
    [InlineData("Mouse", true)]
    [InlineData("Bear", false)]
    public void Valley_Questcaller_leads_four_kinds(string type, bool led)
    {
        var game = Start();
        var it = Play(game, "Valley Questcaller", "{1}{W}");
        var foe = Add(game, Creature("Foe", type: type), P1);
        Assert.Equal(("", "2/3"), (Scried(game), PT(game, it)));
        var mine = Cast(game, Creature("Mine", type: type));
        Assert.Equal((led ? "1" : "", led ? "3/3" : "2/2", "2/2"), (Scried(game), PT(game, mine), PT(game, foe)));
    }

    [Fact]
    public void Valley_Questcaller_scries_once_for_two_Birds_at_once()
    {
        var game = Start();
        Enter(game, "Valley Questcaller");
        Cast(game, "Battle Screech");
        Assert.Equal((2, "1"), (Tokens(game).Count, Scried(game)));
    }

    [Fact]
    public void Haru_earthbends_for_another_Ally()
    {
        var game = Start();
        var theirs = Put(game, "Plains", P1);
        Play(game, "Haru, Hidden Talent", "{1}{G}");
        var land = Put(game, "Forest");
        Cast(game, Bear);
        Assert.DoesNotContain("Creature", Now(game, land).Types);
        Cast(game, Creature("Friend", type: "Ally"));
        Assert.Equal(("1/1 Colorless Creature Land Forest", true, false), (Looks(game, land), Has(game, land, "Haste"), Now(game, theirs).Types.Contains("Creature")));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, "Colorless Land Forest"), (In(game, land), Tapped(game, land), Looks(game, land)));
    }

    [Fact]
    public void Anafenza_bolsters_for_another_nontoken_creature()
    {
        var game = Start(new Do("Runt"));
        var it = Play(game, "Anafenza, Kin-Tree Spirit", "{W}{W}");
        Assert.Equal(0, Counters(game, it));
        Cast(game, "Raise the Alarm");
        Foe(game, 1, 1);
        Assert.Equal(0, game.State.Battlefield.Sum(x => Counters(game, x.Id)));
        var runt = Cast(game, Creature("Runt", 1, 1));
        Assert.Equal((1, 1), (Counters(game, runt), game.State.Battlefield.Sum(x => Counters(game, x.Id))));
    }

    [Theory]
    [InlineData(2, "1")]
    [InlineData(3, "")]
    public void Snarling_Gorehound_surveils_for_small_creatures(int power, string surveiled)
    {
        var game = Start();
        var it = Play(game, "Snarling Gorehound", "{B}");
        Foe(game);
        Assert.Equal(("", true), (Surveiled(game), Has(game, it, "Menace")));
        Cast(game, Creature("New", power));
        Assert.Equal(surveiled, Surveiled(game));
    }

    [Theory]
    [InlineData("{G}", "3/3", "1")]
    [InlineData("{W}", "2/2", "")]
    public void Sylvan_Anthem_is_for_green_creatures(string cost, string pt, string scried)
    {
        var game = Start();
        Play(game, "Sylvan Anthem", "{G}{G}");
        var foe = Foe(game);
        var it = Cast(game, Creature("New", cost: cost));
        Assert.Equal((pt, scried, "2/2"), (PT(game, it), Scried(game), PT(game, foe)));
    }

    [Fact]
    public void Proctor_of_Potential_surveils_and_comes_back_once()
    {
        var game = Start();
        var it = Play(game, "Proctor of Potential", "{W}{U}");
        Assert.Equal("1", Surveiled(game));
        Foe(game);
        Cast(game, Bear);
        Assert.Equal("1,1", Surveiled(game));
        Dies(game, it);
        Turn(game, P1);
        Assert.False(Offered(game, it, "{W}{U}"));
        Cast(game, "Opt");
        Pay(game, it, "{W}{U}");
        Assert.Equal((Zone.Battlefield, 1, "1,1,1"), (In(game, it), Counters(game, it, "finality"), Surveiled(game)));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Seer_of_Stolen_Sight_surveils_once_for_a_board()
    {
        var game = Start();
        var it = Play(game, "Seer of Stolen Sight", "{2}{B}");
        Assert.True(Has(game, it, "Menace"));
        Dies(game, Add(game, Thing("Dream", "{1}", "Enchantment")));
        Dies(game, Foe(game));
        Goes(game, Add(game, Bear), Zone.Exile);
        Assert.Equal("", Surveiled(game));
        Dies(game, Add(game, Thing("Rock", "{1}", "Artifact")));
        Assert.Equal("1", Surveiled(game));
        Together(game, it, Add(game, Bear), Add(game, Thing("Rock", "{1}", "Artifact")));
        Assert.Equal("1,1", Surveiled(game));
    }

    [Fact]
    public void Stonebound_Mentor_scries_as_cards_leave_your_graveyard()
    {
        var game = Start(new Do("P1"));
        Play(game, "Stonebound Mentor", "{1}{R}{W}");
        for (var i = 0; i < 4; i++) Dead(game, Bear, new PlayerId(i % 2));
        Use(game, Enter(game, "Tormod's Crypt"));
        Assert.Equal((0, ""), (game.P1().Graveyard.Count, Scried(game)));
        Cast(game, "Rest in Peace");
        Assert.Equal((0, "1"), (game.P0().Graveyard.Count, Scried(game)));
    }

    [Fact]
    public void Nefarious_Imp_scries_as_your_permanents_leave()
    {
        var game = Start();
        var it = Play(game, "Nefarious Imp", "{2}{B}");
        Goes(game, Foe(game));
        Assert.Equal(("", true), (Scried(game), Has(game, it, "Flying")));
        Goes(game, Put(game, "Forest"));
        Assert.Equal("1", Scried(game));
        Together(game, it, Add(game, Bear));
        Assert.Equal("1,1", Scried(game));
    }

    [Fact]
    public void Watcher_of_Hours_surveils_for_each_hour_of_its_suspension()
    {
        var game = Start();
        var it = Held(game, Named("Watcher of Hours"));
        Assert.Equal((false, false), (For(game, it, "{U}", Game.SuspendCast), For(game, it, "{2}", Game.SuspendCast)));
        As(game, it, "{1}{U}", Game.SuspendCast);
        Assert.Equal((Zone.Exile, 6), (In(game, it), Counters(game, it, "time")));
        for (var i = 5; i > 0; i--)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((i, Zone.Exile, string.Join(",", Enumerable.Repeat(1, 6 - i))), (Counters(game, it, "time"), In(game, it), Surveiled(game)));
        }
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, "1,1,1,1,1,1", "6/6", true, true, true), (In(game, it), Surveiled(game), PT(game, it), Has(game, it, "Haste"), Has(game, it, "Flying"), Has(game, it, "Ward")));
    }

    [Fact]
    public void Watcher_of_Hours_is_cast_from_the_hand_and_warded_by_three()
    {
        var game = Start();
        var it = Play(game, "Watcher of Hours", "{5}{U}");
        Shock(game, P1, "{R}{2}");
        Assert.Equal((0, "", false), (Damage(game, it), Surveiled(game), Has(game, it, "Haste")));
        Shock(game, P1, "{R}{3}");
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Marauding_Sphinx_surveils_for_one_crime_a_turn()
    {
        var game = Start(new Do("Mine|P1"));
        var it = Play(game, "Marauding Sphinx", "{3}{U}{U}");
        Assert.Equal((true, true, true), (Has(game, it, "Flying"), Has(game, it, "Vigilance"), Has(game, it, "Ward")));
        var mine = Add(game, Creature("Mine", 2, 9));
        Cast(game, "Shock");
        Assert.Equal((2, ""), (Damage(game, mine), Surveiled(game)));
        Dies(game, mine);
        Cast(game, "Shock");
        Assert.Equal((18, "2"), (Life(game, P1), Surveiled(game)));
        Cast(game, "Shock");
        Assert.Equal((16, "2"), (Life(game, P1), Surveiled(game)));
        Turn(game, P1);
        Shock(game, P1, "{R}");
        Assert.Equal((0, "2"), (Damage(game, it), Surveiled(game)));
        Shock(game, P1, "{R}{2}");
        Assert.Equal((2, "2"), (Damage(game, it), Surveiled(game)));
        Cast(game, "Shock");
        Assert.Equal((14, "2,2"), (Life(game, P1), Surveiled(game)));
    }

    [Fact]
    public void Curator_of_Mysteries_scries_for_cycling_and_discarding()
    {
        var game = Start();
        var other = Held(game, Named("Curator of Mysteries"));
        Pay(game, other, "{U}");
        Assert.Equal((Zone.Graveyard, 1, ""), (In(game, other), Hand(game), Scried(game)));
        var it = Play(game, "Curator of Mysteries", "{2}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        Pay(game, Held(game, Named("Curator of Mysteries")), "{U}");
        Assert.Equal((2, "1"), (Hand(game), Scried(game)));
        game.Discard(P0, Held(game, Bear));
        game.Discard(P1, Held(game, Bear, P1));
        Settle(game);
        Assert.Equal("1,1", Scried(game));
    }

    [Fact]
    public void Vanguard_Seraph_surveils_for_the_first_life_each_turn()
    {
        var game = Start();
        var it = Play(game, "Vanguard Seraph", "{3}{W}");
        void Gain(PlayerId who) { game.ChangeLife(who, 1, "gain"); Settle(game); }
        Gain(P1);
        Assert.Equal(("", true), (Surveiled(game), Has(game, it, "Flying")));
        Gain(P0);
        Gain(P0);
        Assert.Equal("1", Surveiled(game));
        Turn(game, P1);
        Gain(P0);
        Assert.Equal("1,1", Surveiled(game));
    }

    [Fact]
    public void Tiller_of_Flesh_incubates_for_spells_that_target_permanents()
    {
        var game = Start(new Do("P1"));
        Play(game, "Tiller of Flesh", "{3}{W}");
        Cast(game, "Shock");
        Cast(game, Bear);
        Shock(game, P1, "{R}");
        Assert.Empty(Tokens(game));
        var game2 = Start(new Do("Foe"));
        Foe(game2);
        Cast(game2, "Tiller of Flesh");
        Cast(game2, "Shock");
        var token = Tokens(game2).Single().Id;
        Assert.Equal((2, "Colorless Artifact Incubator"), (Counters(game2, token), Looks(game2, token)));
        Pay(game2, token, "{2}");
        Assert.Equal("2/2 Colorless Artifact Creature Phyrexian", Looks(game2, token));
    }

    [Fact]
    public void March_from_the_Black_Gate_grows_an_Orc_Army_that_attacks()
    {
        var game = Start();
        Play(game, "March from the Black Gate", "{1}{B}");
        Assert.Equal("1/1 Black Creature Army Orc", Made(game));
        var (bear, army) = (Add(game, Bear), Tokens(game)[0].Id);
        Fight(game, [bear]);
        Assert.Equal("1/1 Army Orc", Army(game));
        Turn(game, P0);
        Fight(game, [army]);
        Assert.Equal(("2/2 Army Orc", 16), (Army(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(false, "1/1 Black Creature Army Orc")]
    [InlineData(true, "3/3 Black Creature Army Goblin Orc")]
    public void Easterling_Vanguard_leaves_an_Orc_Army(bool raided, string army)
    {
        var game = Start();
        if (raided)
        {
            Enter(game, "Misty Mountains Raider");
            Fight(game, [game.Find("Misty Mountains Raider").Id]);
            game.Emit(new StepBegan(Step.Main1, P0));
        }
        var it = Play(game, "Easterling Vanguard", "{1}{B}");
        Dies(game, it);
        Assert.Equal(army, Made(game));
    }

    [Theory]
    [InlineData(4, "2/2 Army Orc")]
    [InlineData(3, "")]
    public void Warbeast_of_Gorgoroth_is_followed_by_Orcs_for_power_four(int power, string army)
    {
        var game = Start();
        var it = Play(game, "Warbeast of Gorgoroth", "{4}{R}");
        Dies(game, Foe(game, 5));
        Dies(game, Add(game, Creature("Mine", power)));
        Assert.Equal(army, Army(game));
        Dies(game, it);
        Assert.Equal(power == 4 ? "4/4 Army Orc" : "2/2 Army Orc", Army(game));
    }

    [Fact]
    public void Along_the_Crooked_Way_calls_Goblins_as_creature_cards_leave()
    {
        var game = Start(new Do("Dead"));
        var (dead, rock) = (Dead(game, Creature("Dead")), Dead(game, Spell()));
        Dead(game, Bear, P1);
        var it = Play(game, "Along the Crooked Way", "{2}{B}");
        Assert.Equal((Zone.Hand, "1/1 Black Creature Army Goblin"), (In(game, dead), Made(game)));
        Goes(game, rock);
        Goes(game, game.P1().Graveyard[0]);
        Assert.Equal("1/1 Army Goblin", Army(game));
        var (bear, orc) = (Add(game, Bear), Add(game, Creature("Orc", type: "Orc")));
        Pay(game, it, "{1}{B}");
        Assert.Equal((true, true, false), (Has(game, Tokens(game)[0].Id, "Menace"), Has(game, orc, "Menace"), Has(game, bear, "Menace")));
        Turn(game, P1);
        Assert.False(Has(game, orc, "Menace"));
    }

    [Fact]
    public void Misty_Mountains_Raider_calls_two_Goblins_an_attack()
    {
        var game = Start();
        var it = Play(game, "Misty Mountains Raider", "{4}{R}");
        var bear = Add(game, Bear);
        Fight(game, [it, bear]);
        Assert.Equal("2/2 Black Creature Army Goblin", Made(game));
        var foe = Foe(game);
        Turn(game, P1);
        Fight(game, [foe]);
        Turn(game, P0, Step.Untap);
        Assert.Equal("2/2 Army Goblin", Army(game));
        Fight(game, [bear]);
        Assert.Equal("4/4 Army Goblin", Army(game));
    }

    [Fact]
    public void Bothersome_Noisemaker_calls_a_Goblin_for_noncreature_spells()
    {
        var game = Start();
        Play(game, "Bothersome Noisemaker", "{1}{R}");
        Cast(game, Bear);
        Cast(game, Spell(type: "Instant"), P1);
        Assert.Empty(Tokens(game));
        Cast(game, Spell(type: "Artifact"));
        Assert.Equal("1/1 Black Creature Army Goblin", Made(game));
    }

    [Fact]
    public void Saruman_the_White_calls_Orcs_for_the_second_spell()
    {
        var game = Start();
        var it = Play(game, "Saruman the White", "{4}{U}");
        Assert.True(Has(game, it, "Ward"));
        Cast(game, Spell());
        Assert.Equal("2/2 Black Creature Army Orc", Made(game));
        Cast(game, Spell());
        Turn(game, P1);
        Cast(game, Spell(type: "Instant"));
        Shock(game, P1, "{R}{1}");
        Assert.Equal(("2/2 Army Orc", 0), (Army(game), Damage(game, it)));
        Cast(game, Spell(type: "Instant"));
        Assert.Equal("4/4 Army Orc", Army(game));
    }

    [Fact]
    public void Thorough_Investigation_finds_clues_and_a_dungeon()
    {
        var game = Start();
        Play(game, "Thorough Investigation", "{2}{W}");
        var (one, two, foe) = (Add(game, Bear), Add(game, Bear), Foe(game));
        Fight(game, [one, two]);
        Assert.Equal((1, 0), (Clues(game), game.P0().DungeonRoom));
        var stone = Enter(game, "Mind Stone");
        Pay(game, stone, "{1}{T}", "sacrifice");
        Assert.Equal(0, game.P0().DungeonRoom);
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 2, 0), (game.P0().DungeonRoom, Hand(game), game.P1().DungeonRoom));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(0, Clues(game));
    }

    [Theory]
    [InlineData("Junk", 1, 0)]
    [InlineData("Forest", 0, 1)]
    public void Illuminator_Virtuoso_connives_when_your_spell_targets_it(string discard, int counters, int junk)
    {
        var game = Start(new Do($"Illuminator Virtuoso|{discard}"));
        var held = Held(game, Creature("Junk"));
        var it = Play(game, "Illuminator Virtuoso", "{1}{W}");
        Assert.True(Has(game, it, "DoubleStrike"));
        Shock(game, P1, "{R}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
        it = Play(game, "Illuminator Virtuoso", "{1}{W}");
        Cast(game, "Giant Growth");
        Assert.Equal((counters, $"{4 + counters}/{4 + counters}", 1, junk), (Counters(game, it), PT(game, it), Hand(game), In(game, held) == Zone.Hand ? 1 : 0));
    }

    [Fact]
    public void Agent_13_investigates_a_lone_attack()
    {
        var game = Start();
        var it = Play(game, "Agent 13, Sharon Carter", "{2}{W}");
        var (bear, foe) = (Add(game, Bear), Foe(game));
        Fight(game, [it, bear]);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(0, Clues(game));
        Turn(game, P0, Step.Untap);
        Fight(game, [bear]);
        Assert.Equal(1, Clues(game));
    }

    [Fact]
    public void Search_the_Premises_investigates_each_attacker_of_yours()
    {
        var game = Start();
        Play(game, "Search the Premises", "{3}{W}");
        var (bear, jace) = (Add(game, Bear), Put(game, "Jace Beleren"));
        var foes = new[] { Foe(game), Foe(game), Foe(game) };
        Fight(game, [bear]);
        Assert.Equal(0, Clues(game));
        Turn(game, P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [foes[0], foes[1]], System.Collections.Immutable.ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foes[0], TargetRef.Of(P0)).Add(foes[1], TargetRef.Of(jace))));
        Settle(game);
        Assert.Equal((2, 0), (Clues(game), Clues(game, P1)));
    }

    [Fact]
    public void Delvers_Torch_leads_its_bearer_into_the_dungeon()
    {
        var game = Start(new Do("Bearer"));
        var it = Play(game, "Delver's Torch", "{1}{W}");
        var (bearer, bear) = (Add(game, Creature("Bearer")), Add(game, Bear));
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}");
        Assert.Equal(("3/3", "2/2"), (PT(game, bearer), PT(game, bear)));
        Fight(game, [bear]);
        Assert.Equal(0, game.P0().DungeonRoom);
        Turn(game, P0);
        Fight(game, [bearer]);
        Assert.Equal(1, game.P0().DungeonRoom);
    }

    [Fact]
    public void Kilo_proliferates_as_it_becomes_tapped()
    {
        var game = Start(new Do("Mine|P1"));
        var it = Play(game, "Kilo, Apogee Mind", "{U}{R}{W}");
        var (mine, foe, bare) = (Add(game, Creature("Mine")), Foe(game), Add(game, Creature("Mine")));
        foreach (var id in new[] { mine, foe }) Count(game, id, "+1/+1", 1);
        Count(game, mine, "charge", 1);
        game.Emit(new PoisonChanged(P1, 1));
        Fight(game, [mine]);
        Assert.Equal(1, Counters(game, mine));
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal((2, 2, 1, 0, 2, true), (Counters(game, mine), Counters(game, mine, "charge"), Counters(game, foe), Counters(game, bare), game.P1().Poison, Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData(20, 2, 17)]
    [InlineData(19, 0, 17)]
    public void Park_Heights_Maverick_dethrones_and_proliferates(int theirs, int counters, int left)
    {
        var game = Start(new Do("Mine|Park Heights Maverick"));
        var it = Play(game, "Park Heights Maverick", "{2}{G}");
        var (mine, foe) = (Add(game, Creature("Mine")), Foe(game, 2, 9));
        Count(game, mine, "+1/+1", 1);
        game.ChangeLife(P1, theirs - 20, "test");
        Fight(game, [it], (foe, it));
        Assert.Equal((counters, 2), (Counters(game, it), Counters(game, mine)));
        Dies(game, it);
        Assert.Equal((3, left), (Counters(game, mine), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, 17)]
    [InlineData(3, 20)]
    public void Park_Heights_Maverick_is_blocked_by_power_three(int power, int life)
    {
        var game = Start();
        var it = Enter(game, "Park Heights Maverick");
        var foe = Foe(game, power, 9);
        Fight(game, [it], (foe, it));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Grateful_Apparition_proliferates_when_it_hits_a_player_or_planeswalker(bool walker)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Grateful Apparition", "{1}{W}");
        var (mine, foe, jace) = (Add(game, Creature("Mine")), Foe(game, 2, 9), Put(game, "Jace Beleren", P1));
        Count(game, mine, "+1/+1", 1);
        game.DealDamage(it, TargetRef.Of(foe), 1, true);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal((1, true), (Counters(game, mine), Has(game, it, "Flying")));
        if (walker) { game.DealDamage(it, TargetRef.Of(jace), 1, true); Settle(game); }
        else Fight(game, [it], (foe, it));
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Forth_Eorlingas_rides_out_and_takes_the_crown()
    {
        var game = Start(new Do(number: 2));
        var it = Held(game, Named("Forth Eorlingas!"));
        As(game, it, "{2}{R}{W}");
        Assert.Equal("2/2 Red Creature Human Knight, 2/2 Red Creature Human Knight", Made(game));
        var knights = Tokens(game).Select(x => x.Id).ToArray();
        Assert.True(knights.All(x => Has(game, x, "Trample") && Has(game, x, "Haste")));
        Hit(game, knights[0], P1, 1, combat: false);
        Assert.Null(game.State.Monarch);
        Fight(game, knights);
        Assert.Equal((P0, 15, 1), (game.State.Monarch, Life(game, P1), game.Log.OfType<BecameMonarch>().Count()));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Forth_Eorlingas_crowns_only_this_turn(bool later, bool crowned)
    {
        var game = Start(new Do(number: 0));
        Cast(game, "Forth Eorlingas!");
        var bear = Add(game, Bear);
        if (later) Turn(game, P0);
        Fight(game, [bear]);
        Assert.Equal((crowned, 0), (game.State.Monarch == P0, Tokens(game).Count));
    }

    [Theory]
    [InlineData("Bear", 1, 0)]
    [InlineData("Forest", 0, 1)]
    public void Francisco_explores_once_for_Pirates_that_hit(string top, int counters, int hand)
    {
        var game = Start();
        var it = Play(game, "Francisco, Fowl Marauder", "{1}{B}");
        var pirates = new[] { Add(game, Creature("One", type: "Pirate")), Add(game, Creature("Two", type: "Pirate")) };
        var (bear, foe) = (Add(game, Bear), Foe(game));
        Top(game, top == "Bear" ? Bear : Named("Forest"));
        Hit(game, bear, P1, 1, combat: false);
        Assert.Equal((0, 0, true), (Counters(game, it), Hand(game), Has(game, it, "Flying")));
        Fight(game, pirates);
        Assert.Equal((counters, hand), (Counters(game, it), Hand(game)));
        Turn(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(18, Life(game));
        Top(game, Bear);
        Hit(game, pirates[0], P1, 1, combat: false);
        Assert.Equal(counters + 1, Counters(game, it));
    }

    [Fact]
    public void Gulping_Scraptrap_proliferates_coming_and_going()
    {
        var game = Start(new Do("Mine"));
        var mine = Add(game, Creature("Mine"));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Gulping Scraptrap", "{4}{B}");
        Assert.Equal(2, Counters(game, mine));
        Dies(game, it);
        Assert.Equal(3, Counters(game, mine));
    }

    [Fact]
    public void Ghireds_Belligerence_populates_for_each_creature_it_kills()
    {
        var game = Start(new Do("Hurt", number: 5));
        Cast(game, "Raise the Alarm");
        var hurt = new[] { Foe(game, 1, 1, "Hurt"), Foe(game, 1, 1, "Hurt"), Foe(game, 1, 9, "Hurt") };
        var spared = Foe(game);
        var it = Held(game, Named("Ghired's Belligerence"));
        As(game, it, "{5}{R}{R}");
        Assert.Equal((2, 4), (hurt.Count(x => In(game, x) == Zone.Graveyard), Tokens(game).Count));
        Dies(game, spared);
        Assert.Equal(4, Tokens(game).Count);
        Assert.True(Damage(game, hurt[2]) > 0);
        Dies(game, hurt[2]);
        Assert.Equal((5, "1/1 White Creature Soldier"), (Tokens(game).Count, Looks(game, Tokens(game)[4].Id)));
    }

    [Fact]
    public void Ghireds_Belligerence_forgets_the_wounded_after_the_turn()
    {
        var game = Start(new Do("Hurt", number: 1));
        Cast(game, "Raise the Alarm");
        var hurt = Foe(game, 1, 9, "Hurt");
        Cast(game, "Ghired's Belligerence");
        Assert.Equal(1, Damage(game, hurt));
        Turn(game, P1);
        Dies(game, hurt);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Ulvenwald_Mysteries_turns_deaths_into_clues_and_clues_into_Soldiers()
    {
        var game = Start();
        Play(game, "Ulvenwald Mysteries", "{2}{G}");
        Dies(game, Foe(game));
        Assert.Equal(0, Clues(game));
        Dies(game, Add(game, Bear));
        Assert.Equal(1, Clues(game));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal("1/1 White Creature Human Soldier", Made(game));
        Dies(game, Tokens(game)[0].Id);
        Pay(game, Enter(game, "Mind Stone"), "{1}{T}", "sacrifice");
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Mutant", 1)]
    [InlineData("Ninja", 1)]
    [InlineData("Turtle", 1)]
    [InlineData("Bear", 0)]
    public void April_ONeil_investigates_the_strange(string type, int clues)
    {
        var game = Start();
        Play(game, "April O'Neil, Live on the Scene", "{1}{U}");
        Add(game, Creature("Theirs", type: type), P1);
        Assert.Equal(0, Clues(game));
        Cast(game, Creature("Mine", type: type));
        Assert.Equal(clues, Clues(game));
    }

    [Theory]
    [InlineData(4, 3)]
    [InlineData(3, 2)]
    public void Life_Finds_a_Way_populates_for_big_nontoken_creatures(int power, int tokens)
    {
        var game = Start();
        Play(game, "Life Finds a Way", "{2}{G}");
        Cast(game, "Raise the Alarm");
        Foe(game, 5);
        Assert.Equal(2, Tokens(game).Count);
        Cast(game, Creature("Big", power));
        Assert.Equal(tokens, Tokens(game).Count);
        game.CreateCopyToken(Creature("Copy", 5), P0);
        Settle(game);
        Assert.Equal(tokens + 1, Tokens(game).Count);
    }

    [Theory]
    [InlineData("{3}{G}", true, true)]
    [InlineData("{2}{G}", true, false)]
    [InlineData("{3}{G}", false, false)]
    public void Faramir_crowns_you_for_a_great_legend(string cost, bool legendary, bool crowned)
    {
        var game = Start();
        Play(game, "Faramir, Steward of Gondor", "{1}{W}{U}");
        Add(game, Legend("{4}"), P1);
        Assert.Null(game.State.Monarch);
        Cast(game, legendary ? Legend(cost, "Mine") : Creature("Mine", cost: cost));
        Assert.Equal(crowned, game.State.Monarch == P0);
        Combat(game, Step.End, []);
        Assert.Equal(crowned ? "1/1 White Creature Human Soldier, 1/1 White Creature Human Soldier" : "", Made(game));
        Turn(game, P1, Step.End);
        Assert.Equal(crowned ? 2 : 0, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Frodo Baggins", true)]
    [InlineData("Other", false)]
    public void Frodo_as_Ring_bearer_must_be_blocked(string bearer, bool blocked)
    {
        var game = Start(new Do(bearer));
        Add(game, Creature("Other"));
        var it = Play(game, "Frodo Baggins", "{G}{W}");
        Assert.Equal((1, bearer), (game.P0().RingTempted, Game.RingBearerOf(game.State, P0).Card.Name));
        var foe = Foe(game, 1, 1);
        Add(game, Legend("{1}"), P1);
        Cast(game, Bear);
        Assert.Equal(1, game.P0().RingTempted);
        Fight(game, [it]);
        Assert.Equal((blocked, blocked ? 20 : 19), (In(game, foe) == Zone.Graveyard, Life(game, P1)));
        game.Emit(new StepBegan(Step.Main1, P0));
        Cast(game, Legend("{1}", "Mine"));
        Assert.Equal(2, game.P0().RingTempted);
    }

    [Fact]
    public void Zalto_ventures_when_hurt()
    {
        var game = Start();
        var it = Play(game, "Zalto, Fire Giant Duke", "{3}{R}{R}");
        var foe = Foe(game);
        Hit(game, it, foe, 1);
        Assert.Equal((0, true), (game.P0().DungeonRoom, Has(game, it, "Trample")));
        Hit(game, foe, it, 1);
        Assert.Equal((1, 0), (game.P0().DungeonRoom, game.P1().DungeonRoom));
        Hit(game, foe, it, 2);
        Assert.Equal((2, Zone.Graveyard), (game.P0().DungeonRoom, In(game, it)));
    }

    [Fact]
    public void Sally_Sparrow_has_flash_for_creatures_and_investigates_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Sally Sparrow", "{2}{W}{U}");
        var bears = Enumerable.Range(0, 4).Select(_ => Add(game, Bear)).ToArray();
        Goes(game, Foe(game));
        Assert.Equal(0, Clues(game));
        Goes(game, bears[0]);
        Goes(game, bears[1], Zone.Exile);
        Assert.Equal(1, Clues(game));
        Turn(game, P1);
        Assert.False(CanCast(game, Held(game, Spell())));
        Cast(game, Bear);
        Together(game, bears[2], bears[3]);
        Assert.Equal(2, Clues(game));
        Turn(game, P0);
        Goes(game, it);
        Assert.Equal(2, Clues(game));
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Exile)]
    public void Gollum_leaves_with_a_temptation_and_comes_back_for_a_creature(Zone zone)
    {
        var game = Start(new Do("Fodder"));
        var it = Play(game, "Gollum, Patient Plotter", "{1}{B}");
        Assert.Equal(0, game.P0().RingTempted);
        Goes(game, it, zone);
        Assert.Equal(1, game.P0().RingTempted);
        Foe(game);
        Assert.False(Offered(game, it, "{B}"));
        var fodder = Add(game, Creature("Fodder"));
        if (zone == Zone.Exile)
        {
            Assert.False(Offered(game, it, "{B}"));
            return;
        }
        OnlyAsASorcery(game, it, "{B}");
        Pay(game, it, "{B}");
        Assert.Equal("Hand,Graveyard", Zones(game, it, fodder));
    }

    [Fact]
    public void Atraxa_proliferates_in_your_end_step()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Atraxa, Praetors' Voice", "{G}{W}{U}{B}");
        Assert.True(new[] { "Flying", "Vigilance", "Deathtouch", "Lifelink" }.All(x => Has(game, it, x)));
        var mine = Add(game, Creature("Mine"));
        Count(game, mine, "+1/+1", 1);
        Begin(game, Step.End, P1);
        Assert.Equal(1, Counters(game, mine));
        Begin(game, Step.End);
        Assert.Equal(2, Counters(game, mine));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 0)]
    public void Meddling_Youths_investigate_in_a_gang(int gang, int clues)
    {
        var game = Start();
        var it = Play(game, "Meddling Youths", "{3}{R}{W}");
        Assert.True(Has(game, it, "Haste"));
        Fight(game, [it, .. Enumerable.Range(1, gang - 1).Select(_ => Add(game, Bear))]);
        Assert.Equal(clues, Clues(game));
    }

    [Theory]
    [InlineData("Elf", 2)]
    [InlineData("Bear", 1)]
    public void Arboreal_Alliance_populates_when_Elves_attack(string type, int treefolk)
    {
        var game = Start(new Do(number: 3));
        As(game, Held(game, Named("Arboreal Alliance")), "{3}{G}{G}");
        Assert.Equal("3/3 Green Creature Treefolk", Made(game));
        Fight(game, [Add(game, Creature("One", type: type)), Add(game, Creature("Two", type: type))]);
        Assert.Equal(string.Join(", ", Enumerable.Repeat("3/3 Green Creature Treefolk", treefolk)), Made(game));
    }

    [Fact]
    public void Patrolling_Peacemaker_proliferates_for_their_crimes()
    {
        var game = Start(new Do("P1|Patrolling Peacemaker"), new Do("P0"));
        var it = Play(game, "Patrolling Peacemaker", "{2}{W}");
        Assert.Equal(("2/2", 2), (PT(game, it), Counters(game, it)));
        Cast(game, "Shock");
        Cast(game, Spell(type: "Instant"), P1);
        Assert.Equal((18, 2), (Life(game, P1), Counters(game, it)));
        Shock(game, P1, "{R}");
        Assert.Equal((18, 3), (Life(game), Counters(game, it)));
    }

    [Fact]
    public void Hostile_Investigator_investigates_the_first_discard_of_a_turn()
    {
        var game = Start();
        var held = Held(game, Bear, P1);
        Play(game, "Hostile Investigator", "{3}{B}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, held), Clues(game)));
        void Discard() { game.Discard(P0, Held(game, Bear)); Settle(game); }
        Discard();
        Assert.Equal(1, Clues(game));
        Turn(game, P1);
        Discard();
        Assert.Equal(2, Clues(game));
    }

    [Theory]
    [InlineData("Junk", "1/1 White Creature Human Soldier")]
    [InlineData("Forest", "")]
    public void The_Queen_of_Dale_recruits_for_their_first_noncreature_spell(string discard, string soldier)
    {
        var game = Start(new Do(discard));
        Play(game, "The Queen of Dale", "{1}{W}");
        Held(game, Creature("Junk"));
        Cast(game, Spell(type: "Instant"));
        Turn(game, P1);
        Cast(game, Bear, P1);
        Assert.Equal((0, 40), (Tokens(game).Count, Library(game)));
        Cast(game, Spell(), P1);
        Assert.Equal((soldier, 1, 39), (Made(game), Hand(game), Library(game)));
        Cast(game, Spell(), P1);
        Assert.Equal(39, Library(game));
    }

    [Fact]
    public void Dreamtide_Whale_lingers_when_a_second_spell_is_cast()
    {
        var game = Start(new Do("Dreamtide Whale"));
        var it = Play(game, "Dreamtide Whale", "{2}{U}");
        Assert.Equal(("7/5", 2), (PT(game, it), Counters(game, it, "time")));
        Cast(game, Spell());
        Assert.Equal(3, Counters(game, it, "time"));
        Cast(game, Spell());
        Turn(game, P1, Step.Upkeep);
        game.Emit(new StepBegan(Step.Main1, P1));
        Cast(game, Spell(), P1);
        Assert.Equal(3, Counters(game, it, "time"));
        Cast(game, Spell(), P1);
        Assert.Equal(4, Counters(game, it, "time"));
        for (var i = 3; i > 0; i--)
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal(i, Counters(game, it, "time"));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Inexorable_Tide_proliferates_for_each_spell_of_yours()
    {
        var game = Start(new Do("Mine"));
        var mine = Add(game, Creature("Mine"));
        Count(game, mine, "+1/+1", 1);
        Play(game, "Inexorable Tide", "{3}{U}{U}");
        Cast(game, Spell(type: "Instant"), P1);
        Assert.Equal(1, Counters(game, mine));
        Cast(game, Bear);
        Cast(game, Spell());
        Assert.Equal(3, Counters(game, mine));
    }

    [Fact]
    public void Flux_Channeler_proliferates_for_noncreature_spells()
    {
        var game = Start(new Do("Mine"));
        var mine = Add(game, Creature("Mine"));
        Count(game, mine, "+1/+1", 1);
        Play(game, "Flux Channeler", "{2}{U}");
        Cast(game, Bear);
        Cast(game, Spell(type: "Instant"), P1);
        Assert.Equal(1, Counters(game, mine));
        Cast(game, Spell(type: "Artifact"));
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Forensic_Gadgeteer_investigates_artifacts_and_makes_them_cheaper()
    {
        var game = Start();
        Play(game, "Forensic Gadgeteer", "{2}{U}");
        Cast(game, Spell());
        Assert.Equal(0, Clues(game));
        Cast(game, Spell(type: "Artifact"));
        Assert.Equal(1, Clues(game));
        Pay(game, Tokens(game)[0].Id, "{1}");
        Pay(game, Enter(game, "Mind Stone"), "{1}{T}", "sacrifice");
        Assert.Equal((2, 0), (Hand(game), Clues(game)));
        Assert.False(Offered(game, Enter(game, "Tormod's Crypt", P1), "", by: P0));
    }

    [Theory]
    [InlineData("{2}{G}", "Creature", 1)]
    [InlineData("{3}{G}", "Creature", 0)]
    [InlineData("{2}{G}", "Sorcery", 0)]
    public void Bygone_Bishop_investigates_small_creature_spells(string cost, string type, int clues)
    {
        var game = Start();
        var it = Play(game, "Bygone Bishop", "{2}{W}");
        Turn(game, P1);
        Cast(game, Bear, P1);
        Assert.Equal((0, true), (Clues(game), Has(game, it, "Flying")));
        Turn(game, P0);
        Cast(game, type == "Creature" ? Creature("New", cost: cost) : Spell(cost));
        Assert.Equal(clues, Clues(game));
    }

    [Fact]
    public void Varis_ventures_once_a_turn_until_a_Wolf_comes()
    {
        var game = Start(new Do("Varis, Silverymoon Ranger"));
        var it = Play(game, "Varis, Silverymoon Ranger", "{1}{G}{G}");
        Assert.Equal((true, true, 0), (Has(game, it, "Reach"), Has(game, it, "Ward"), game.P0().DungeonRoom));
        Cast(game, Spell());
        Assert.Equal(0, game.P0().DungeonRoom);
        Cast(game, "Jace Beleren");
        Cast(game, Bear);
        Assert.Equal(1, game.P0().DungeonRoom);
        for (var i = 0; i < 3; i++)
        {
            Assert.DoesNotContain("Wolf", Made(game));
            Turn(game, P0);
            Cast(game, Bear);
        }
        Assert.Equal((1, "1/1 Red Creature Goblin, 2/2 Green Creature Wolf"), (game.P0().DungeonsCompleted, Made(game)));
        Turn(game, P1);
        Shock(game, P1, "{R}");
        Assert.Equal(0, Damage(game, it));
    }

    [Fact]
    public void Azorius_Justiciar_detains_two_creatures_until_your_next_turn()
    {
        var game = Start(new Do("Mine|Prodigal Sorcerer|Foe"));
        var mine = Add(game, Creature("Mine"));
        var (tim, foe, other) = (Enter(game, "Prodigal Sorcerer", P1), Foe(game, 2, 9), Foe(game, name: "Other"));
        Play(game, "Azorius Justiciar", "{2}{W}{W}");
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1);
        Assert.Empty(Abilities(game, tim, P1));
        Assert.Equal("FFT", Attack(game, [tim, foe, other]));
        Turn(game, P0, Step.Untap);
        Assert.Single(Abilities(game, tim, P1));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((18, Zone.Battlefield), (Life(game, P1), In(game, foe)));
        Turn(game, P1);
        Assert.Equal("TT", Attack(game, [tim, foe]));
    }

    [Fact]
    public void Archon_of_the_Triumvirate_detains_two_nonland_permanents_as_it_attacks()
    {
        var game = Start(new Do("Plains|Mine|Mind Stone|Foe"));
        var it = Play(game, "Archon of the Triumvirate", "{5}{W}{U}");
        var (mine, land, stone, foe) = (Add(game, Creature("Mine")), Put(game, "Plains", P1), Put(game, "Mind Stone", P1), Foe(game));
        Assert.Equal(("C", true), (TapsFor(game, stone), Has(game, it, "Flying")));
        Fight(game, [it]);
        Assert.Equal(("", "W", false), (TapsFor(game, stone), TapsFor(game, land), Bars(game, mine, "Attack")));
        Turn(game, P1);
        Assert.Equal("F", Attack(game, [foe]));
        Turn(game, P0);
        Assert.Equal("C", TapsFor(game, stone));
    }

    [Theory]
    [InlineData("+1/+1", 1)]
    [InlineData("", 0)]
    public void Guardian_of_the_Forgotten_manifests_for_a_modified_creature(string counter, int manifested)
    {
        var game = Start();
        var it = Play(game, "Guardian of the Forgotten", "{3}{W}");
        var (mine, foe) = (Add(game, Bear), Foe(game));
        Count(game, foe, "+1/+1", 1);
        Dies(game, foe);
        if (counter != "") Count(game, mine, counter, 1);
        Dies(game, mine);
        Assert.Equal((manifested, true), (game.State.Battlefield.Count(x => x.FaceDown && x.Controller == P0), Has(game, it, "Vigilance")));
        Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal(manifested + 1, game.State.Battlefield.Count(x => x.FaceDown && x.Controller == P0));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Guardian_of_the_Forgotten_asks_whose_Aura_it_is(bool theirs, int manifested)
    {
        var game = Start();
        Enter(game, "Guardian of the Forgotten");
        var mine = Add(game, Bear);
        var aura = Put(game, "Aqueous Form", theirs ? P1 : P0);
        game.Emit(new Attached(aura, mine));
        Settle(game);
        Dies(game, mine);
        Assert.Equal(manifested, game.State.Battlefield.Count(x => x.FaceDown));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soul_Strike_Technique_leaves_you_a_manifested_card(bool mine)
    {
        var game = Start(new Do("Host"));
        var host = Add(game, Creature("Host"), mine ? P0 : P1);
        Play(game, "Soul-Strike Technique", "{1}{W}");
        Assert.Equal(("3/3", true), (PT(game, host), Has(game, host, "Vigilance")));
        var top = Top(game, Creature("Hidden", 5, 5));
        Dies(game, host);
        Assert.Equal((Zone.Battlefield, true, "2/2", P0), (In(game, top), game.State.Object(top).FaceDown, PT(game, top), game.State.Object(top).Controller));
    }

    [Theory]
    [InlineData("Hidden", true)]
    [InlineData("Forest", false)]
    public void Sultai_Emissary_leaves_a_manifested_card_that_a_creatures_cost_turns_up(string top, bool turns)
    {
        var game = Start();
        var it = Play(game, "Sultai Emissary", "{1}{B}");
        var card = Top(game, top == "Forest" ? Named(top) : Creature(top, 5, 5));
        Dies(game, it);
        Assert.Equal((true, "2/2 Colorless Creature"), (game.State.Object(card).FaceDown, Looks(game, card)));
        Pool(game, "{1}{G}");
        game.Emit(new PriorityGiven(P0));
        var turn = game.LegalActions(P0).OfType<TurnFaceUp>().Where(x => x.Permanent == card).ToList();
        Assert.Equal(turns, turn.Count == 1);
        if (!turns) return;
        game.Take(turn[0], P0);
        Assert.Equal("5/5", PT(game, card));
    }

    [Fact]
    public void Appa_airbends_yours_and_makes_Allies_of_what_is_cast_from_exile()
    {
        var game = Start(new Do("Foe|Forest|Appa, Steadfast Guardian|Friend|Rock"));
        var (foe, land, friend, rock, stays) = (Foe(game), Put(game, "Forest"), Add(game, Creature("Friend", cost: "{4}{G}")), Add(game, Thing("Rock", "{5}", "Artifact")), Add(game, Bear));
        Tap(game, land);
        Turn(game, P1);
        var it = Play(game, "Appa, Steadfast Guardian", "{2}{W}{W}");
        Assert.Equal(("Battlefield,Battlefield,Exile,Exile,Battlefield,Battlefield", true), (Zones(game, foe, land, friend, rock, stays, it), Has(game, it, "Flying")));
        Turn(game, P0);
        Tap(game, land);
        Assert.False(For(game, friend, "{1}"));
        As(game, friend, "{2}");
        Assert.Equal((Zone.Battlefield, "1/1 White Creature Ally"), (In(game, friend), Made(game)));
        Cast(game, Bear);
        Assert.Single(Tokens(game));
        Turn(game, P1);
        Turn(game, P0);
        Tap(game, land);
        As(game, rock, "{2}");
        Assert.Equal(2, Tokens(game).Count);
    }

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    [Fact]
    public void Taunting_Kobold_goads_a_creature_into_its_next_attack()
    {
        var game = Start(new Do("Mine|Foe"));
        Add(game, Creature("Mine"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Taunting Kobold", "{R}");
        Assert.True(Has(game, it, "Haste"));
        Fight(game, [it]);
        Turn(game, P1);
        Assert.Equal("TF", Attack(game, [foe, other], forced: true));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.Equal("FF", Attack(game, [foe, other], forced: true));
    }

    [Fact]
    public void Martial_Law_detains_a_creature_each_of_your_upkeeps()
    {
        var game = Start(new Do("Mine|Prodigal Sorcerer"));
        var (mine, tim, foe) = (Add(game, Creature("Mine")), Enter(game, "Prodigal Sorcerer", P1), Foe(game));
        Play(game, "Martial Law", "{2}{W}{W}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, "TT"), (Abilities(game, tim, P1).Count, Attack(game, [tim, foe])));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.False(Bars(game, mine, "Attack"));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal((0, "FT"), (Abilities(game, tim, P1).Count, Attack(game, [tim, foe])));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Assert.False(Bars(game, tim, "Block"));
    }

    [Fact]
    public void Bothersome_Quasit_goads_and_keeps_the_goaded_from_blocking()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bothersome Quasit", "{2}{R}");
        var (foe, other) = (Foe(game, 2, 9), Foe(game, 2, 9, "Other"));
        Cast(game, Bear);
        Assert.False(Goaded(game, foe));
        Cast(game, Spell());
        Assert.Equal((true, false, true), (Goaded(game, foe), Goaded(game, other), Has(game, it, "Menace")));
        Fight(game, [it], (foe, it), (other, it));
        Assert.Equal(17, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("TF", Attack(game, [foe, other], forced: true));
        Turn(game, P0, Step.Untap);
        foreach (var id in new[] { foe, other }) game.Emit(new Untapped(id));
        Fight(game, [it], (foe, it), (other, it));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Bohn_foretells_the_hand_for_two_less()
    {
        var game = Start();
        Play(game, "Bohn, Beguiling Balladeer", "{1}{U}{R}");
        var (card, land) = (Held(game, Creature("Card", cost: "{3}{G}")), Held(game, Named("Forest")));
        Assert.False(For(game, land, "{2}", Game.ForetellExile));
        As(game, card, "{2}", Game.ForetellExile);
        Assert.Equal((Zone.Exile, true, false), (In(game, card), game.State.Object(card).FaceDown, For(game, card, "{1}{G}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, card, "{G}"));
        As(game, card, "{1}{G}", Foretold);
        Assert.Equal(Zone.Battlefield, In(game, card));
    }

    [Fact]
    public void Bohn_goads_with_the_second_spell()
    {
        var game = Start(new Do("Mine|Foe"));
        Add(game, Creature("Mine"));
        var foe = Foe(game);
        Enter(game, "Bohn, Beguiling Balladeer");
        Cast(game, Spell());
        Assert.False(Goaded(game, foe));
        Cast(game, Spell());
        Assert.True(Goaded(game, foe));
        Turn(game, P1);
        Assert.Equal("T", Attack(game, [foe], forced: true));
        Turn(game, P0);
        Assert.False(Goaded(game, foe));
        Cast(game, Spell());
        Assert.False(Goaded(game, foe));
    }

    [Fact]
    public void Lyev_Skyknight_detains_a_nonland_permanent()
    {
        var game = Start(new Do("Plains|Rock|Mind Stone"));
        Add(game, Thing("Rock", "{1}", "Artifact"));
        var (land, stone, foe) = (Put(game, "Plains", P1), Put(game, "Mind Stone", P1), Foe(game));
        var it = Play(game, "Lyev Skyknight", "{1}{W}{U}");
        Assert.Equal(("W", "", true, false), (TapsFor(game, land), TapsFor(game, stone), Has(game, it, "Flying"), Bars(game, foe, "Attack")));
        Assert.False(Offered(game, stone, "{1}", by: P1));
        Turn(game, P0);
        Assert.True(Offered(game, stone, "{1}", by: P1));
    }

    [Theory]
    [InlineData("Forest", 0, Zone.Hand)]
    [InlineData("Bear", 1, Zone.Graveyard)]
    public void Miners_Guidewing_sends_another_exploring(string top, int counters, Zone zone)
    {
        var game = Start(new Do("Foe|Friend"));
        var (foe, friend) = (Foe(game), Add(game, Creature("Friend")));
        var it = Play(game, "Miner's Guidewing", "{W}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        var card = Top(game, top == "Bear" ? Bear : Named(top));
        Dies(game, it);
        Assert.Equal((counters, 0, zone), (Counters(game, friend), Counters(game, foe), In(game, card)));
    }

    [Fact]
    public void Lavinia_detains_all_their_small_permanents()
    {
        var game = Start(null, new Do("Lavinia of the Tenth|Test Bear"));
        var (small, big, land, mine) = (Add(game, Creature("Small", cost: "{3}{G}"), P1), Add(game, Creature("Big", cost: "{4}{G}"), P1), Put(game, "Plains", P1), Add(game, Bear));
        var stone = Put(game, "Mind Stone", P1);
        var it = Play(game, "Lavinia of the Tenth", "{3}{W}{U}");
        var late = Foe(game);
        Assert.Equal(("", "W", false), (TapsFor(game, stone), TapsFor(game, land), Bars(game, mine, "Attack")));
        Turn(game, P1);
        Assert.Equal("FTT", Attack(game, [small, big, late]));
        Shock(game, P1, "{R}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, mine), Damage(game, it)));
        Turn(game, P0);
        Assert.False(Bars(game, small, "Block"));
    }

    [Fact]
    public void Marisi_silences_combat_and_goads_whom_it_hits()
    {
        var game = Start();
        var it = Play(game, "Marisi, Breaker of the Coil", "{1}{R}{G}{W}");
        var (mine, foes) = (Add(game, Bear), new[] { Foe(game), Foe(game) });
        CardDefinition trick = Spell(type: "Instant");
        var (theirs, own) = (Held(game, trick, P1), Held(game, trick));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((false, true), (For(game, theirs, "{1}", by: P1), For(game, own, "{1}")));
        Hit(game, mine, P1, 1, combat: false);
        Assert.False(Goaded(game, foes[0]));
        Combat(game, Step.DeclareAttackers, [mine]);
        Combat(game, Step.DeclareBlockers, [mine]);
        Combat(game, Step.CombatDamage, [mine]);
        Assert.Equal((true, true, false, false), (Goaded(game, foes[0]), Goaded(game, foes[1]), Goaded(game, it), Goaded(game, mine)));
        Assert.False(For(game, theirs, "{1}", by: P1));
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.True(For(game, theirs, "{1}", by: P1));
        Turn(game, P1);
        Assert.Equal("TT", Attack(game, foes, forced: true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Komainu_Battle_Armor_goads_worn_or_not(bool worn)
    {
        var game = Start(new Do("Wearer", says: "unattach"));
        var it = Play(game, "Komainu Battle Armor", "{2}{R}");
        var (wearer, bear, foe) = (Add(game, Creature("Wearer")), Add(game, Bear), Foe(game));
        Assert.True(Has(game, it, "Menace"));
        Fight(game, [bear]);
        Assert.False(Goaded(game, foe));
        game.Emit(new StepBegan(Step.Main1, P0));
        if (worn)
        {
            OnlyAsASorcery(game, it, "{4}");
            Pay(game, it, "{4}");
            Assert.Equal(("4/4", true, false), (PT(game, wearer), Has(game, wearer, "Menace"), Now(game, it).Types.Contains("Creature")));
        }
        Fight(game, [worn ? wearer : it]);
        Assert.Equal((true, false), (Goaded(game, foe), Goaded(game, bear)));
        if (!worn) return;
        game.Emit(new StepBegan(Step.Main1, P0));
        Pay(game, it, "{4}");
        Assert.Equal(("2/2", true), (PT(game, wearer), Now(game, it).Types.Contains("Creature")));
    }

    [Fact]
    public void Alela_conjures_a_Faerie_in_their_turn_that_goads()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Alela, Cunning Conqueror", "{2}{U}{B}");
        Add(game, Creature("Mine"));
        var foe = Foe(game);
        CardDefinition trick = Spell(type: "Instant");
        Cast(game, trick);
        Assert.Empty(Tokens(game));
        Turn(game, P1);
        Cast(game, trick, P1);
        Cast(game, trick);
        Cast(game, trick);
        Assert.Equal(("1/1 Black Creature Faerie Rogue", true, true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), Has(game, it, "Flying")));
        Turn(game, P0);
        Assert.False(Goaded(game, foe));
        Fight(game, [it, Tokens(game)[0].Id]);
        Assert.Equal((true, 1), (Goaded(game, foe), game.State.Temporary.Count(x => x.Target == foe)));
        Turn(game, P1);
        Assert.Equal("T", Attack(game, [foe], forced: true));
    }

    [Fact]
    public void Convenient_Target_leaves_its_creature_suspected()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Convenient Target", "{R}");
        Assert.Equal(("3/3", true, true), (PT(game, foe), Has(game, foe, "Menace"), Bars(game, foe, "Block")));
        Dies(game, it);
        Assert.Equal(("2/2", true, true), (PT(game, foe), Has(game, foe, "Menace"), Bars(game, foe, "Block")));
        Pay(game, it, "{2}{R}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Captain_Janeway_sends_each_newcomer_exploring()
    {
        var game = Start();
        var it = Play(game, "Captain Kathryn Janeway", "{3}{G}");
        Assert.Equal((1, 0), (Hand(game), Counters(game, it)));
        Foe(game);
        var top = Top(game, Creature("Top"));
        var bear = Cast(game, Bear);
        Assert.Equal((1, 1, 0, Zone.Graveyard), (Hand(game), Counters(game, bear), Counters(game, it), In(game, top)));
        PlayLand(game, "Forest");
        PlayLand(game, "Forest");
        Assert.False(CanCast(game, Held(game, Named("Forest"))));
        Top(game, Creature("Top"));
        Goes(game, it);
        Assert.Equal(1, Counters(game, Cast(game, "Captain Kathryn Janeway")));
    }

    [Fact]
    public void Rune_Tail_flips_at_thirty_life_and_shields_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Rune-Tail, Kitsune Ascendant // Rune-Tail's Essence", "{2}{W}");
        var (mine, foe) = (Add(game, Bear), Foe(game));
        void Gain(PlayerId who, int life) { game.ChangeLife(who, life, "gain"); Settle(game); }
        Gain(P1, 15);
        Gain(P0, 9);
        Hit(game, foe, mine, 1);
        Assert.Equal(("2/2", 1), (PT(game, it), Damage(game, mine)));
        Gain(P0, 1);
        Assert.Equal("White Enchantment", Looks(game, it));
        Hit(game, foe, mine, 5);
        Hit(game, mine, foe, 1);
        Hit(game, foe, P0, 2);
        Assert.Equal((1, 1, 28, false), (Damage(game, mine), Damage(game, foe), Life(game), Now(game, it).Types.Contains("Creature")));
    }

    [Fact]
    public void Bushi_Tenderfoot_flips_when_what_it_hurt_dies()
    {
        var game = Start();
        var it = Play(game, "Bushi Tenderfoot // Kenzo the Hardhearted", "{W}");
        Dies(game, Foe(game));
        var (foe, old) = (Foe(game, 2, 9), Foe(game, 2, 9));
        Hit(game, it, old, 1);
        Turn(game, P1);
        Dies(game, old);
        Hit(game, it, foe, 1);
        Assert.Equal("1/1", PT(game, it));
        Dies(game, foe);
        Assert.Equal(("3/4 White Creature Human Samurai", true, "Kenzo the Hardhearted"), (Looks(game, it), Has(game, it, "DoubleStrike"), game.State.Object(it).Card.Name));
        Turn(game, P0);
        var wall = Foe(game, 0, 11);
        Fight(game, [it], (wall, it));
        Assert.Equal(("5/6", 10), (PT(game, it), Damage(game, wall)));
    }

    [Fact]
    public void Infested_Thrinax_leaves_Saprolings_for_each_death_this_turn()
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, "Infested Thrinax", "{3}{B}{G}");
        Dies(game, Foe(game, 5));
        Dies(game, Add(game, Creature("Three", 3)));
        Assert.Equal("1/1 Green Creature Saproling, 1/1 Green Creature Saproling, 1/1 Green Creature Saproling", Made(game));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(2, Tokens(game).Count);
        Dies(game, it);
        Assert.Equal(6, Tokens(game).Count);
        Turn(game, P0);
        Dies(game, Add(game, Bear));
        Assert.Equal(6, Tokens(game).Count);
    }

    [Fact]
    public void Electric_Seaweed_shocks_all_but_Walls_for_each_other_death()
    {
        var game = Start(new Do("P1"));
        var (big, small, wall, fodder) = (Foe(game, 5, 5), Foe(game, 1, 1), Add(game, Creature("Wall", 0, 1, "Wall"), P1), Add(game, Bear));
        var it = Play(game, "Electric Seaweed", "{2}{R}{R}");
        Assert.Equal((true, true), (Has(game, it, "Defender"), Has(game, it, "Haste")));
        Dies(game, fodder);
        Assert.Equal((2, Zone.Graveyard, 0, 0), (Damage(game, big), In(game, small), Damage(game, wall), Damage(game, it)));
        Pay(game, it, "{T}");
        Assert.Equal(19, Life(game, P1));
        Turn(game, P1);
        Dies(game, wall);
        Assert.Equal(0, Damage(game, big));
    }

    [Fact]
    public void Mistway_Spy_unmasked_investigates_for_every_creature_that_hits()
    {
        var game = Start();
        var it = Held(game, Named("Mistway Spy"));
        As(game, it, "{3}", FaceDown);
        Assert.Equal(("2/2 Colorless Creature", true), (Looks(game, it), Has(game, it, "Ward")));
        var bear = Add(game, Bear);
        game.Emit(new SummoningSicknessCleared(P0));
        Pool(game, "{1}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Settle(game);
        Assert.Equal(("1/1 Blue Creature Detective Merfolk", true, 0), (Looks(game, it), Has(game, it, "Flying"), Clues(game)));
        Hit(game, bear, P1, 1, combat: false);
        Assert.Equal(0, Clues(game));
        Fight(game, [it, bear]);
        Assert.Equal(2, Clues(game));
        Turn(game, P0);
        Fight(game, [it, bear]);
        Assert.Equal(2, Clues(game));
    }

    [Fact]
    public void Mistway_Spy_cast_face_up_finds_nothing()
    {
        var game = Start();
        Fight(game, [Play(game, "Mistway Spy", "{U}")]);
        Assert.Equal((19, 0), (Life(game, P1), Clues(game)));
    }

    [Theory]
    [InlineData("Friend", 2, 20)]
    [InlineData("Iron Fist, Living Weapon", 0, 15)]
    public void Iron_Fist_strikes_another_target_when_a_spell_targets_one_of_yours(string target, int hurt, int life)
    {
        var game = Start(new Do($"{target}|P1"));
        var friend = Add(game, Creature("Friend"));
        var it = Play(game, "Iron Fist, Living Weapon", "{2}{R}");
        Assert.False(Offered(game, it));
        Cast(game, "Giant Growth");
        Pay(game, it, "{T}");
        Assert.Equal((hurt, life), (Damage(game, friend), Life(game, P1)));
        Turn(game, P0);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("P1")]
    public void Iron_Fist_isnt_roused_by_a_spell_at_the_enemy(string target)
    {
        var game = Start(new Do(target));
        Foe(game);
        var it = Enter(game, "Iron Fist, Living Weapon");
        Cast(game, "Shock");
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Furystoke_Giant_gives_the_others_two_damage_and_does_it_again()
    {
        var game = Start(new Do("P1"));
        var (friend, foe) = (Add(game, Creature("Friend")), Foe(game));
        var it = Play(game, "Furystoke Giant", "{3}{R}{R}");
        Assert.Equal((false, false), (Offered(game, it), Offered(game, foe, by: P1)));
        Pay(game, friend, "{T}");
        Assert.Equal(18, Life(game, P1));
        var late = Add(game, Creature("Late"));
        Assert.False(Offered(game, late));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 1, "2/2"), (In(game, it), Counters(game, it, "-1/-1"), PT(game, it)));
        Assert.True(Offered(game, late));
        Turn(game, P0);
        Assert.False(Offered(game, late));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Sygg_makes_a_creature_draw_for_a_turn()
    {
        var game = Start(new Do("Friend"));
        var (friend, foe) = (Add(game, Creature("Friend")), Foe(game, 2, 9));
        var it = Play(game, "Sygg, Wanderwine Wisdom // Sygg, Wanderbrine Shield", "{1}{U}");
        Fight(game, [it, friend], (foe, it));
        Assert.Equal((16, 1), (Life(game, P1), Hand(game)));
        Turn(game, P0, Step.Untap, Step.Main1);
        Fight(game, [friend]);
        Assert.Equal((14, 1, false), (Life(game, P1), Hand(game), game.State.Object(it).Transformed));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sygg_pays_white_to_shield_a_creature(bool pays)
    {
        var game = Start(new Do("Friend", yes: pays));
        var friend = Add(game, Creature("Friend"));
        var foe = Foe(game, 5, 5);
        var it = Enter(game, "Sygg, Wanderwine Wisdom // Sygg, Wanderbrine Shield");
        var plains = Put(game, "Plains");
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal((pays, pays, pays), (game.State.Object(it).Transformed, Tapped(game, plains), Now(game, friend).Keywords.Any(x => x.StartsWith("ProtectionFrom"))));
        Assert.Equal(pays ? "2/2 White Creature Merfolk Rogue" : "2/2 Blue Creature Merfolk Wizard", Looks(game, it));
        if (!pays) return;
        Fight(game, [it], (foe, it));
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1);
        Fight(game, [foe], (friend, foe));
        Hit(game, Add(game, Creature("Golem", cost: "{3}"), P1), friend, 1);
        Assert.Equal((1, Zone.Battlefield), (Damage(game, friend), In(game, friend)));
        var island = Put(game, "Island");
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal((false, true), (game.State.Object(it).Transformed, Tapped(game, island)));
        Fight(game, [friend]);
        Assert.Equal((16, 1), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Subterfuge_lets_a_flyer_draw_as_much_as_it_hits_for()
    {
        var game = Start(new Do("Friend"));
        var (friend, foe) = (Add(game, Creature("Friend", 3)), Foe(game, 2, 9));
        var it = Play(game, "Subterfuge", "{4}{U}");
        Assert.True(Has(game, friend, "Flying"));
        Fight(game, [friend, it], (foe, friend));
        Assert.Equal((14, 3), (Life(game, P1), Hand(game)));
        Turn(game, P0);
        Assert.False(Has(game, friend, "Flying"));
        Hit(game, friend, P1, 1);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Subterfuge_has_an_encore()
    {
        var game = Start(new Do("Subterfuge"));
        var it = Dead(game, Named("Subterfuge"));
        OnlyAsASorcery(game, it, "{7}{U}{U}");
        Pay(game, it, "{7}{U}{U}");
        var token = Tokens(game).Single().Id;
        Assert.Equal((Zone.Exile, "3/5 Blue Creature Elemental Incarnation", true, true), (In(game, it), Looks(game, token), Has(game, token, "Haste"), Has(game, token, "Flying")));
        Fight(game, []);
        Assert.Equal((17, 3), (Life(game, P1), Hand(game)));
        Combat(game, Step.End, []);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Perigee_Beckoner_brings_a_creature_back_tapped()
    {
        var game = Start(new Do("Perigee Beckoner|Foe|Friend"));
        var (friend, foe) = (Add(game, Creature("Friend")), Foe(game));
        var it = Play(game, "Perigee Beckoner", "{4}{B}");
        Assert.Equal(("4/2", "2/2", "4/5"), (PT(game, friend), PT(game, foe), PT(game, it)));
        Dies(game, friend);
        Assert.Equal((Zone.Battlefield, true, "2/2"), (In(game, friend), Tapped(game, friend), PT(game, friend)));
        Dies(game, friend);
        Assert.Equal(Zone.Graveyard, In(game, friend));
    }

    [Fact]
    public void Perigee_Beckoners_promise_ends_with_the_turn()
    {
        var game = Start(new Do("Friend"));
        var friend = Add(game, Creature("Friend"));
        Cast(game, "Perigee Beckoner");
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, friend));
        Dies(game, friend);
        Assert.Equal(Zone.Graveyard, In(game, friend));
    }

    [Fact]
    public void Perigee_Beckoner_warps_in_and_out()
    {
        var game = Start(new Do("Friend"));
        var friend = Add(game, Creature("Friend"));
        var it = Held(game, Named("Perigee Beckoner"));
        As(game, it, "{1}{B}", Warp);
        Assert.Equal((Zone.Battlefield, "4/2"), (In(game, it), PT(game, friend)));
        Combat(game, Step.End, []);
        Assert.Equal(Zone.Exile, In(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, it, "{1}{B}"));
        As(game, it, "{4}{B}");
        Combat(game, Step.End, []);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("{3}{W}{W}", null, "{5}", true)]
    [InlineData("{3}{W}{W}", null, "{6}", false)]
    [InlineData("{2}{W}", Warp, "{3}", true)]
    [InlineData("{2}{W}", Warp, "{4}", false)]
    [InlineData("", null, "{1}", false)]
    public void Astelli_Reclaimer_returns_what_the_mana_spent_allows(string mana, int? way, string cost, bool back)
    {
        var game = Start(new Do("Bear|Forest|Relic"));
        var relic = Dead(game, Thing("Relic", cost, "Artifact"));
        var (bear, land) = (Dead(game, Creature("Bear", cost: "{0}")), Dead(game, Named("Forest")));
        var it = Held(game, Named("Astelli Reclaimer"));
        if (mana == "") Goes(game, it, Zone.Battlefield);
        else As(game, it, mana, way);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, "Graveyard,Graveyard", "5/4", true), (In(game, relic), Zones(game, bear, land), PT(game, it), Has(game, it, "Flying")));
        Combat(game, Step.End, []);
        Assert.Equal(way is null ? Zone.Battlefield : Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(true, "4/4")]
    [InlineData(false, "")]
    public void Toph_earthbends_with_the_mana_spent_on_her(bool cast, string land)
    {
        var game = Start();
        var it = cast ? Play(game, "Toph, Greatest Earthbender", "{2}{R}{G}") : default;
        if (cast)
        {
            Goes(game, it);
            Assert.Empty(Tokens(game));
        }
        var forest = Put(game, "Forest");
        if (cast) it = Cast(game, "Toph, Greatest Earthbender", each: 1);
        else Enter(game, "Toph, Greatest Earthbender");
        if (!cast)
        {
            Assert.Equal((Zone.Battlefield, true, false), (In(game, forest), Tapped(game, forest), Now(game, forest).Types.Contains("Creature")));
            return;
        }
        Assert.Equal((land, true, true, false), (PT(game, forest), Has(game, forest, "Haste"), Has(game, forest, "DoubleStrike"), Has(game, it, "DoubleStrike")));
        Fight(game, [forest]);
        Assert.Equal(12, Life(game, P1));
    }

    [Theory]
    [InlineData("{3}", 0, true, true)]
    [InlineData("{4}", 0, true, false)]
    [InlineData("{3}", 0, false, false)]
    [InlineData("{2}", 1, true, true)]
    [InlineData("{3}", 1, true, false)]
    public void Venerable_Warsinger_returns_as_much_as_it_dealt(string cost, int blockers, bool yes, bool back)
    {
        var game = Start(new Do("Dead", yes: yes));
        var dead = Dead(game, Creature("Dead", cost: cost));
        var it = Play(game, "Venerable Warsinger", "{1}{R}{W}");
        Assert.Equal((true, true), (Has(game, it, "Vigilance"), Has(game, it, "Trample")));
        Fight(game, [it], [.. Enumerable.Range(0, blockers).Select(_ => (Foe(game, 0, 1), it))]);
        Assert.Equal((17 + blockers, back ? Zone.Battlefield : Zone.Graveyard), (Life(game, P1), In(game, dead)));
    }

    [Theory]
    [InlineData("{7}", 3, true)]
    [InlineData("{6}", 2, false)]
    [InlineData("{5}", 1, false)]
    [InlineData("{4}", 0, false)]
    public void Runadi_readies_behemoths(string cost, int counters, bool haste)
    {
        var game = Start();
        var it = Play(game, "Runadi, Behemoth Caller", "{2}{G}");
        Assert.Equal("G", TapsFor(game, it));
        var beast = Cast(game, Creature("Beast", 5, 5, "Beast", cost));
        Assert.Equal((counters, haste), (Counters(game, beast), Has(game, beast, "Haste")));
        Count(game, beast, "+1/+1", 3 - counters);
        Count(game, it, "+1/+1", 2);
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 3);
        Assert.Equal((true, false, false), (Has(game, beast, "Haste"), Has(game, it, "Haste"), Has(game, foe, "Haste")));
        Assert.Equal(0, Counters(game, Add(game, Creature("Put", 7, 7, "Beast", "{7}"))));
    }

    [Fact]
    public void Gloom_Ripper_counts_Elves_here_and_in_the_graveyard()
    {
        var game = Start(new Do("Friend|Foe"));
        var (friend, foe) = (Add(game, Creature("Friend")), Foe(game, 5, 5));
        Add(game, Creature("Elf", type: "Elf"));
        Add(game, Creature("Theirs", type: "Elf"), P1);
        Dead(game, Creature("Dead", type: "Elf"));
        Dead(game, Bear);
        Dead(game, Creature("Theirs", type: "Elf"), P1);
        Play(game, "Gloom Ripper", "{3}{B}{B}");
        Assert.Equal(("5/2", "5/2"), (PT(game, friend), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal(("2/2", "5/5"), (PT(game, friend), PT(game, foe)));
    }

    [Fact]
    public void Gloom_Ripper_may_leave_them_alone()
    {
        var game = Start(new Do("Gloom Ripper", few: true));
        var foe = Foe(game, 1, 1);
        var it = Cast(game, "Gloom Ripper");
        Assert.Equal(("5/4", Zone.Battlefield), (PT(game, it), In(game, foe)));
    }

    static void Hands(Game game, int mine, int theirs)
    {
        for (var i = 0; i < mine; i++) Held(game, Bear);
        for (var i = 0; i < theirs; i++) Held(game, Bear, P1);
    }

    [Theory]
    [InlineData("Dark Suspicions", "{2}{B}{B}", 2, 5, 17)]
    [InlineData("Dark Suspicions", "{2}{B}{B}", 5, 2, 20)]
    [InlineData("Iron Maiden", "{3}", 0, 6, 18)]
    [InlineData("Iron Maiden", "{3}", 9, 3, 20)]
    [InlineData("Rackling", "{4}", 9, 1, 18)]
    [InlineData("Rackling", "{4}", 0, 5, 20)]
    [InlineData("Storm World", "{R}", 1, 2, 18)]
    [InlineData("Storm World", "{R}", 1, 6, 20)]
    public void Each_upkeep_hurts_by_the_cards_in_hand(string name, string cost, int mine, int theirs, int life)
    {
        var game = Start();
        Play(game, name, cost);
        Hands(game, mine, theirs);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((name == "Storm World" ? 17 : 20, life), (Life(game), Life(game, P1)));
    }

    /// <summary>Says each of these to one choice after the other, where it's among the options.</summary>
    sealed class Saying(string wants, params string[] words) : IDecisionMaker
    {
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && _next < words.Length && one.Options.FindIndex(x => x.Contains(words[_next], StringComparison.OrdinalIgnoreCase)) is >= 0 and var at
                ? Say(at) : new Do(wants).Decide(state, decision);

        DecisionResponse Say(int at) { _next++; return DecisionResponse.Choose(at); }
    }

    [Fact]
    public void Plasm_Capture_keeps_the_mana_of_what_it_counters()
    {
        var game = Start(new Saying("Trick", "Red", "Blue", "Red"));
        var it = Held(game, Named("Plasm Capture"));
        Turn(game, P1);
        var trick = Cast(game, Spell("{2}{R}"), P1, settle: false);
        As(game, it, "{G}{G}{U}{U}");
        Assert.Equal(Zone.Graveyard, In(game, trick));
        string Added() => string.Join(",", game.Log.OfType<ManaAdded>().Where(x => x.Source == it && x.Player == P0).Select(x => x.Color));
        Turn(game, P1, Step.Main1);
        Assert.Equal("", Added());
        Turn(game, P0, Step.Main1);
        Turn(game, P0, Step.Main1);
        Assert.Equal("Red,Blue,Red", Added());
    }

    [Fact]
    public void Endrek_Sahr_breeds_Thrulls_until_there_are_seven()
    {
        var game = Start();
        var it = Play(game, "Endrek Sahr, Master Breeder", "{4}{B}");
        Cast(game, Spell("{3}"));
        Assert.Empty(Tokens(game));
        Cast(game, Creature("Six", cost: "{5}{G}"));
        Assert.Equal((6, Zone.Battlefield, "1/1 Black Creature Thrull"), (Tokens(game).Count, In(game, it), Looks(game, Tokens(game)[0].Id)));
        Cast(game, Creature("One", cost: "{G}"));
        Assert.Equal((7, Zone.Graveyard), (Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Chrome_Host_Seedshark_incubates_the_mana_value()
    {
        var game = Start();
        var it = Play(game, "Chrome Host Seedshark", "{2}{U}");
        Cast(game, Bear);
        Assert.Equal((0, true), (Tokens(game).Count, Has(game, it, "Flying")));
        Cast(game, Spell("{3}{R}"));
        var token = Tokens(game).Single().Id;
        Assert.Equal((4, "Colorless Artifact Incubator"), (Counters(game, token), Looks(game, token)));
        Pay(game, token, "{2}");
        Assert.Equal("4/4 Colorless Artifact Creature Phyrexian", Looks(game, token));
    }

    [Theory]
    [InlineData(5, true, Zone.Battlefield)]
    [InlineData(5, false, Zone.Hand)]
    [InlineData(4, true, Zone.Library)]
    public void Monstrous_Vortex_discovers_for_a_monster(int power, bool yes, Zone found)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Monstrous Vortex", "{3}{G}");
        var three = Top(game, Creature("Three", cost: "{2}{G}"));
        Top(game, Creature("Four", cost: "{3}{G}"));
        Top(game, "Forest");
        Cast(game, Creature("New", power, cost: "{2}{G}"));
        Assert.Equal((found, power == 5 ? 42 : 43, 0), (In(game, three), Library(game), game.P0().Exile.Count));
    }

    [Fact]
    public void Saruman_the_White_Hand_amasses_mana_values_and_wards_Orcs()
    {
        var game = Start(null, new Do("Mine|Zombie Army|Orc Army|Army"));
        Play(game, "Saruman, the White Hand", "{1}{U}{B}{R}");
        Cast(game, Bear);
        Assert.Empty(Tokens(game));
        Cast(game, Spell("{2}{R}"));
        var army = Tokens(game)[0].Id;
        Assert.Equal("3/3 Black Creature Army Orc", Looks(game, army));
        var (goblin, foe) = (Add(game, Creature("Mine", 2, 5, "Goblin")), Add(game, Creature("Theirs", type: "Orc"), P1));
        Assert.Equal((true, true, false), (Has(game, army, "Ward"), Has(game, goblin, "Ward"), Has(game, foe, "Ward")));
        Shock(game, P1, "{R}{1}");
        Assert.Equal(0, Damage(game, goblin));
        Shock(game, P1, "{R}{2}");
        Assert.Equal(2, Damage(game, goblin));
    }

    [Fact]
    public void Skittering_Cicada_swells_with_colorless_spells_at_any_time()
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, "Skittering Cicada", "{3}");
        Assert.False(CanCast(game, Held(game, Bear)));
        Cast(game, Spell("{4}", "Artifact"));
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Trample")));
        Cast(game, Spell("{R}", "Instant"));
        Assert.Equal("6/6", PT(game, it));
        Turn(game, P0);
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("Spirit", true, 3)]
    [InlineData("Arcane", true, 3)]
    [InlineData("Bear", true, 0)]
    [InlineData("Spirit", false, 0)]
    public void Cloudhoof_Kirin_may_mill_the_mana_value(string type, bool yes, int milled)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Cloudhoof Kirin", "{3}{U}{U}");
        Cast(game, type == "Arcane" ? Spell("{2}{U}", "Instant") with { Subtypes = ["Arcane"] } : Creature("New", type: type, cost: "{2}{U}"));
        Assert.Equal((milled, 40, true), (game.P1().Graveyard.Count, Library(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Livaan_strengthens_a_creature_by_the_mana_value()
    {
        var game = Start(new Do("Friend"));
        var friend = Add(game, Creature("Friend"));
        var it = Play(game, "Livaan, Cultist of Tiamat", "{2}{R}");
        Cast(game, Bear);
        Assert.Equal("2/2", PT(game, friend));
        Cast(game, Spell("{2}{R}"));
        Assert.Equal(("5/2", "1/3"), (PT(game, friend), PT(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, friend));
    }

    [Fact]
    public void Manaplasm_grows_by_each_spells_mana_value()
    {
        var game = Start(new Do(number: 3));
        var it = Play(game, "Manaplasm", "{2}{G}");
        Cast(game, Spell(type: "Instant"), P1);
        Assert.Equal("1/1", PT(game, it));
        Cast(game, Bear);
        Assert.Equal("3/3", PT(game, it));
        As(game, Held(game, Spell("{X}{X}{R}")), "{6}{R}");
        Assert.Equal("10/10", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData("Artifact", "4/4")]
    [InlineData("Legendary", "4/4")]
    [InlineData("Saga", "4/4")]
    [InlineData("Sorcery", "2/2")]
    public void Jamie_McCrimmon_grows_with_history(string kind, string pt)
    {
        var game = Start();
        var it = Play(game, "Jamie McCrimmon", "{2}{G}");
        Assert.True(Has(game, it, "Trample"));
        Cast(game, kind switch
        {
            "Legendary" => Legend("{1}{G}"),
            "Saga" => Spell("{2}", "Enchantment") with { Subtypes = ["Saga"] },
            _ => Spell("{2}", kind),
        }, settle: false);
        game.CheckStateAndTriggers();
        if (pt != "2/2") ResolveTop(game);
        Assert.Equal(pt, PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Dancing_from_Dark_to_Dawn_strengthens_and_brings_Bears()
    {
        var game = Start(new Do("Foe|Friend"));
        var (friend, foe) = (Add(game, Creature("Friend")), Foe(game));
        Play(game, "Dancing from Dark to Dawn", "{3}{G}{G}");
        Cast(game, Spell("{3}"));
        Assert.Equal(0, Counters(game, friend));
        Cast(game, Creature("New", cost: "{3}{G}"));
        Assert.Equal((4, 0, 0), (Counters(game, friend), Counters(game, foe), Tokens(game).Count));
        Add(game, Named("Plains"), P1);
        Assert.Empty(Tokens(game));
        PlayLand(game, "Forest");
        Assert.Equal("2/2 Green Creature Bear", Made(game));
    }

    [Theory]
    [InlineData(1, true, 1, 20)]
    [InlineData(1, true, 2, 18)]
    [InlineData(1, false, 2, 20)]
    [InlineData(0, true, 2, 18)]
    public void In_the_Eye_of_Chaos_taxes_every_instant(int caster, bool pays, int lands, int life)
    {
        var (by, other) = (new PlayerId(caster), new PlayerId(1 - caster));
        var game = Start(new Do(other == P0 ? "P0" : "P1", yes: pays), new Do(other == P0 ? "P0" : "P1", yes: pays));
        Play(game, "In the Eye of Chaos", "{2}{U}");
        Cast(game, Spell("{2}"));
        var bolt = Held(game, Named("Searing Spear"), by);
        for (var i = 0; i < lands; i++) Put(game, "Mountain", by);
        As(game, bolt, "{1}{R}", by: by);
        Assert.Equal((life == 20 ? 20 : 17, Zone.Graveyard), (Life(game, other), In(game, bolt)));
        Assert.Equal(pays && lands == 2 ? 2 : 0, game.State.Battlefield.Count(x => x.Card.Name == "Mountain" && x.Tapped));
    }

    [Fact]
    public void Murder_Investigation_calls_as_many_Soldiers_as_the_victims_power()
    {
        var game = Start(new Do("Foe|Friend"));
        var (friend, foe) = (Add(game, Creature("Friend")), Foe(game));
        var it = Play(game, "Murder Investigation", "{1}{W}");
        Assert.Equal(friend, game.State.Object(it).AttachedTo);
        Count(game, friend, "+1/+1", 1);
        Dies(game, foe);
        Assert.Empty(Tokens(game));
        Dies(game, friend);
        Assert.Equal("1/1 White Creature Soldier, 1/1 White Creature Soldier, 1/1 White Creature Soldier", Made(game));
    }

    [Fact]
    public void Beifongs_Bounty_Hunters_earthbend_by_the_power_lost()
    {
        var game = Start();
        var it = Play(game, "Beifong's Bounty Hunters", "{2}{B}{G}");
        var land = Put(game, "Forest");
        Dies(game, Foe(game));
        Assert.DoesNotContain("Creature", Now(game, land).Types);
        Dies(game, Add(game, Creature("Mine", 3)));
        Assert.Equal(("3/3", true), (PT(game, land), Has(game, land, "Haste")));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, false), (In(game, land), Tapped(game, land), Now(game, land).Types.Contains("Creature")));
        Dies(game, it);
        Assert.Equal("4/4", PT(game, land));
        game.MoveToZone(land, Zone.Exile);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "Colorless Land Forest"), (In(game, land), Looks(game, land)));
    }

    [Theory]
    [InlineData(true, 8)]
    [InlineData(false, 0)]
    public void Kresh_may_grow_by_the_power_of_the_dead(bool yes, int counters)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Kresh the Bloodbraided", "{2}{B}{R}{G}");
        var (foe, mine) = (Foe(game, 3), Add(game, Creature("Mine", 4)));
        Count(game, mine, "+1/+1", 1);
        Dies(game, foe);
        Assert.Equal(yes ? 3 : 0, Counters(game, it));
        Dies(game, mine);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 0)]
    public void Hamletback_Goliath_may_grow_by_newcomers(bool yes, int counters)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Hamletback Goliath", "{6}{R}");
        Assert.Equal(0, Counters(game, it));
        Foe(game, 3);
        Cast(game, Bear);
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Arni_gains_the_power_of_your_newcomers()
    {
        var game = Start();
        var it = Play(game, "Arni, Renowned Champion", "{3}{R}");
        Foe(game, 3);
        Assert.Equal(("1/5", true), (PT(game, it), Has(game, it, "Trample")));
        Cast(game, Creature("New", 4));
        Assert.Equal("5/5", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/5", PT(game, it));
    }

    [Fact]
    public void Railway_Brawler_doubles_newcomers_and_can_be_plotted()
    {
        var game = Start();
        var it = Play(game, "Railway Brawler", "{3}{G}{G}");
        Assert.Equal((0, true, true), (Counters(game, it), Has(game, it, "Reach"), Has(game, it, "Trample")));
        Assert.Equal(("6/6", "3/3"), (PT(game, Cast(game, Creature("New", 3, 3))), PT(game, Foe(game, 3, 3))));
        var second = Held(game, Named("Railway Brawler"));
        As(game, second, "{3}{G}", Game.PlotExile);
        Assert.Equal((Zone.Exile, false), (In(game, second), For(game, second, "")));
        Turn(game, P0);
        As(game, second, "");
        Assert.Equal((Zone.Battlefield, "10/10"), (In(game, second), PT(game, second)));
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Hand)]
    public void Ukkima_takes_life_as_it_leaves(Zone zone)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Ukkima, Stalking Shadow", "{1}{U}{B}");
        var foe = Foe(game, 2, 9);
        Fight(game, [it], (foe, it));
        Assert.Equal(18, Life(game, P1));
        Count(game, it, "+1/+1", 1);
        Goes(game, it, zone);
        Assert.Equal((23, 15), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Ukkima_finds_its_partner()
    {
        var game = Start(new Do("P0"));
        var cazur = Put(game, "Cazur, Ruthless Stalker", zone: Zone.Library);
        Cast(game, "Ukkima, Stalking Shadow");
        Assert.Equal((Zone.Hand, 40), (In(game, cazur), Library(game)));
    }

    [Fact]
    public void Dying_Wish_drains_by_the_power_of_the_dead()
    {
        var game = Start(new Do("Foe|Friend|P1"));
        var (friend, foe) = (Add(game, Creature("Friend")), Foe(game));
        var it = Play(game, "Dying Wish", "{1}{B}");
        Assert.Equal(friend, game.State.Object(it).AttachedTo);
        Count(game, friend, "+1/+1", 1);
        Dies(game, foe);
        Assert.Equal(20, Life(game));
        Dies(game, friend);
        Assert.Equal((23, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Xenagos_doubles_a_creature_each_of_your_combats()
    {
        var game = Start(new Do("Xenagos, God of Revels|Foe|Friend"));
        var it = Play(game, "Xenagos, God of Revels", "{3}{R}{G}");
        var (friend, foe) = (Add(game, Creature("Friend", 3, 3, cost: "{1}")), Foe(game));
        Assert.Equal((false, true), (Now(game, it).Types.Contains("Creature"), Has(game, it, "Indestructible")));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("6/6", true, "2/2"), (PT(game, friend), Has(game, friend, "Haste"), PT(game, foe)));
        var devout = Add(game, Thing("Altar", "{R}{R}{G}{G}", "Enchantment"));
        Assert.DoesNotContain("Creature", Now(game, it).Types);
        Add(game, Thing("Altar", "{G}", "Enchantment"));
        Assert.Equal("6/5 Green Red Enchantment Creature God".Split(' ').Order(), Looks(game, it).Split(' ').Order());
        Assert.False(game.Destroy(it));
        Goes(game, devout);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("3/3", PT(game, friend));
    }

    [Theory]
    [InlineData(false, "{4}", true)]
    [InlineData(false, "{5}", false)]
    [InlineData(true, "{3}", true)]
    [InlineData(true, "{4}", false)]
    public void Guardian_Scalelord_reclaims_by_the_power_of_who_attacks(bool friends, string cost, bool back)
    {
        var game = Start(new Do(friends ? "Friend|Forest|Relic" : "Guardian Scalelord|Forest|Relic"));
        var friend = Add(game, Creature("Friend"));
        var (relic, land) = (Dead(game, Thing("Relic", cost, "Artifact")), Dead(game, Named("Forest")));
        var it = Play(game, "Guardian Scalelord", "{4}{W}");
        Assert.Equal((friends ? "3/4" : "4/5", friends ? "3/3" : "2/2", friends, true), (PT(game, it), PT(game, friend), Has(game, friend, "Flying"), Has(game, it, "Flying")));
        Fight(game, [friends ? friend : it]);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, Zone.Graveyard), (In(game, relic), In(game, land)));
        Turn(game, P1);
        Assert.False(Has(game, friend, "Flying"));
    }

    [Fact]
    public void Flesh_Carver_feeds_and_leaves_a_Horror_as_strong()
    {
        var game = Start();
        var it = Play(game, "Flesh Carver", "{2}{B}");
        Assert.True(Has(game, it, "Intimidate"));
        Foe(game);
        Assert.False(Offered(game, it, "{1}{B}"));
        var fodder = Add(game, Bear);
        Pay(game, it, "{1}{B}");
        Assert.Equal(("4/4", Zone.Graveyard), (PT(game, it), In(game, fodder)));
        Dies(game, it);
        Assert.Equal("4/4 Black Creature Horror", Made(game));
    }

    [Fact]
    public void Elendas_Hierophant_grows_with_life_and_leaves_Vampires()
    {
        var game = Start();
        var it = Play(game, "Elenda's Hierophant", "{2}{W}");
        game.ChangeLife(P0, 3, "gain");
        Settle(game);
        game.ChangeLife(P1, 3, "gain");
        Settle(game);
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        Dies(game, it);
        Assert.Equal(("1/1 White Creature Vampire, 1/1 White Creature Vampire", true), (Made(game), Tokens(game).All(x => Has(game, x.Id, "Lifelink"))));
    }

    [Fact]
    public void Nested_Shambler_hides_as_many_tapped_Squirrels_as_its_power()
    {
        var game = Start();
        var it = Play(game, "Nested Shambler", "{B}");
        Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal(("1/1 Green Creature Squirrel, 1/1 Green Creature Squirrel", true), (Made(game), Tokens(game).All(x => x.Tapped)));
    }

    [Theory]
    [InlineData("{8}", null, "4/5 Colorless Artifact Creature Thopter", "4")]
    [InlineData("{3}{U}", Prototype, "2/3 Blue Artifact Creature Thopter", "2")]
    public void Spotter_Thopter_scries_by_its_size(string mana, int? way, string looks, string scried)
    {
        var game = Start();
        var it = Held(game, Named("Spotter Thopter"));
        As(game, it, mana, way);
        Assert.Equal((looks, scried, true), (Looks(game, it), Scried(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Skeletonize_waits_for_the_creature_it_damaged()
    {
        var game = Start(new Do("Hurt"));
        var (hurt, other) = (Foe(game, 2, 9, "Hurt"), Foe(game));
        Cast(game, "Skeletonize");
        Dies(game, other);
        Assert.Empty(Tokens(game));
        Dies(game, hurt);
        Assert.Equal("1/1 Black Creature Skeleton", Made(game));
    }

    [Fact]
    public void Reckless_Blaze_makes_mana_for_yours_it_burned_alone()
    {
        var game = Start();
        var (mine, tough) = (Add(game, Bear), Add(game, Creature("Tough", 2, 9)));
        Foe(game);
        Cast(game, "Reckless Blaze");
        Assert.Equal((Zone.Graveyard, 16), (In(game, mine), game.P0().Pool.Total));
        var late = Add(game, Bear);
        Dies(game, late);
        Assert.Equal(16, game.P0().Pool.Total);
        Dies(game, tough);
        Assert.Equal(17, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData("Smokebraider", "Elemental", "{U}{G}", true)]
    [InlineData("Smokebraider", "Elemental", "{G}{G}", true)]
    [InlineData("Smokebraider", "Elemental", "{U}{R}{G}", false)]
    [InlineData("Smokebraider", "Bear", "{U}{G}", false)]
    [InlineData("Sage of the Maze", "Bear", "{W}{B}", true)]
    [InlineData("Relic of Sauron", "Bear", "{U}{R}", true)]
    [InlineData("Relic of Sauron", "Bear", "{U}{G}", false)]
    public void Mana_in_any_combination_pays_for_two_colors(string source, string type, string cost, bool castable)
    {
        var game = Start();
        var from = Enter(game, source);
        var card = Held(game, Creature("New", type: type, cost: cost));
        Assert.Equal(castable, For(game, card, ""));
        if (!castable) return;
        As(game, card, "");
        Assert.Equal((Zone.Battlefield, true), (In(game, card), Tapped(game, from)));
    }
}
