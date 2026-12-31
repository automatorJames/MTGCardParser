namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 014: activated abilities that cost mana alone and do one thing.</summary>
public sealed class Parcel014Tests : CardPlay
{
    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants, PlayerId? who = null, string says = null, bool yes = true, bool few = false, int? number = null)
    {
        var agent = new Do(wants, null, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    static ObjectId Mine(Game game, int power = 3, int toughness = 4, string type = "Bear", string cost = "{1}{G}", string name = "Mine", params string[] has) =>
        Put(game, Creature(name, power, toughness, type, cost) with { Keywords = [.. has] }, P0);

    static ObjectId Foe(Game game, int power = 4, int toughness = 5, string type = "Bear", string cost = "{1}{G}", string name = "Foe", params string[] has) =>
        Put(game, Creature(name, power, toughness, type, cost) with { Keywords = [.. has] }, P1);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Damages(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => Damage(game, x)));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static ObjectId Hold(Game game, string card, PlayerId? who = null) => Put(game, card, who, Zone.Hand);

    static ObjectId Dead(Game game, string card, PlayerId? who = null) => Put(game, card, who, Zone.Graveyard);

    static void Tap(Game game, ObjectId id) => game.Emit(new Tapped(id));

    /// <summary>The untap step of a new turn, as the turn does it.</summary>
    static void Untaps(Game game, PlayerId whose)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        var cast = game.State.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == game.State.ActivePlayer);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        typeof(Game).GetField("_spellsLastTurn", Hidden).SetValue(game, cast);
        Combat(game, Step.Untap, []);
    }

    static bool Attacks(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return attackers.All(x => game.State.Object(x).Attacking);
    }

    /// <summary>Attackers declared and these blocks asked for; which happened, by the blockers' names.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "an attacker didn't attack"));
        return string.Join(" ", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    static string Made(Game game, PlayerId? of = null) => string.Join("|", Tokens(game, of).Select(x => $"{Looks(game, x.Id)} {string.Join(" ", Now(game, x.Id).Keywords.Order())}".Trim()));

    /// <summary>Casts a creature of this cost with an empty pool, for what the permanents of player 0 make.</summary>
    static void PaidByPermanents(Game game, string mana)
    {
        var wish = Put(game, Creature("Wish", cost: mana), P0, Zone.Hand);
        Assert.True(Castable(game, wish, ""), "not castable");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wish), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, wish));
    }

    /// <summary>Aims each target in turn at the next of these names.</summary>
    sealed class Each(params string[] wants) : IDecisionMaker
    {
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) => new Do(decision is ChooseTargets && _next < wants.Length ? wants[_next++] : "").Decide(state, decision);
    }

    static PlayerId Owns(Game game, ObjectId id) => game.State.Object(id).Controller;

    // ---- What an ability says "if", "copy", "counter" -----------------------------------------------------------

    [Fact]
    public void Evolved_Sleeper_becomes_a_Cleric_then_a_Phyrexian_then_grows_and_each_step_needs_the_one_before()
    {
        var game = Start();
        var it = Play(game, "Evolved Sleeper", "{B}");
        Pay(game, it, "{1}{B}", "deathtouch counter");
        Pay(game, it, "{1}{B}{B}", "you draw a card");
        Assert.Equal(("1/1 Black Creature Human", 0, 0, 20), (Looks(game, it), Counters(game, it, "deathtouch") + Counters(game, it), Hand(game), Life(game)));
        Pay(game, it, "{B}", "power and toughness 2/2");
        Assert.Equal("2/2 Black Creature Cleric Human", Looks(game, it));
        Pay(game, it, "{1}{B}{B}", "you draw a card");
        Assert.Equal((0, 0, 20), (Counters(game, it), Hand(game), Life(game)));
        Pay(game, it, "{1}{B}", "deathtouch counter");
        Assert.Equal(("3/3 Black Creature Cleric Human Phyrexian", 1, true), (Looks(game, it), Counters(game, it, "deathtouch"), Has(game, it, "Deathtouch")));
        Pay(game, it, "{1}{B}{B}", "you draw a card");
        Assert.Equal((1, 1, 19), (Counters(game, it), Hand(game), Life(game)));
        Next(game, P1);
        Assert.Equal("4/4 Black Creature Cleric Human Phyrexian", Looks(game, it));
        Pay(game, it, "{B}", "power and toughness 2/2");
        Assert.Equal("3/3 Black Creature Cleric Human", Looks(game, it));
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Graveyard)]
    public void Eater_of_the_Dead_eats_and_untaps_only_if_it_is_tapped(bool tapped, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Eater of the Dead", "{4}{B}");
        if (tapped) Tap(game, it);
        Dead(game, "Shock");
        Assert.False(Offered(game, it));
        var card = Put(game, Bear, P1, Zone.Graveyard);
        Pay(game, it);
        Assert.Equal((zone, false), (In(game, card), Tapped(game, it)));
    }

    [Fact]
    public void Azorius_Guildmage_taps_a_creature_and_counters_an_activated_ability_but_no_spell_or_trigger()
    {
        var game = Start(new Do("Foe"), new Do("P0"));
        var (foe, pinger) = (Foe(game), Put(game, "Prodigal Sorcerer", P1));
        var it = Play(game, "Azorius Guildmage", "{W}{U}");
        Pay(game, it, "{2}{W}", "tap target");
        Assert.True(Tapped(game, foe));
        Cast(game, "Shock", P1, settle: false);
        Assert.False(Offered(game, it, "{2}{U}", "counter"));
        Settle(game);
        Put(game, "Wall of Omens", P1);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Assert.False(Offered(game, it, "{2}{U}", "counter"));
        Settle(game);
        Pay(game, pinger, "{T}", by: P1, settle: false);
        Pay(game, it, "{2}{U}", "counter");
        Assert.Equal((18, 0), (Life(game), game.State.Stack.Count));
    }

    [Fact]
    public void Declaration_of_Naught_counters_spells_with_the_name_chosen_as_it_entered()
    {
        var game = Start(new Do(says: "Shock"), new Do("P0"));
        Dead(game, "Shock");
        Dead(game, "Lightning Bolt");
        var it = Play(game, "Declaration of Naught", "{U}{U}");
        var shock = Cast(game, "Shock", P1, settle: false);
        Pay(game, it, "{U}", settle: false);
        ResolveTop(game);
        Assert.Equal((Zone.Graveyard, 0, 20), (In(game, shock), game.State.Stack.Count, Life(game)));
        Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.False(Offered(game, it, "{U}"));
        Settle(game);
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData("Mistfolk", true)]
    [InlineData("Mine", false)]
    public void Mistfolk_counters_a_spell_that_targets_it(string at, bool counters)
    {
        var game = Start(second: new Do(at));
        var mine = Mine(game);
        var it = Play(game, "Mistfolk", "{U}{U}");
        Cast(game, "Shock", P1, settle: false);
        Assert.Equal(counters, Offered(game, it, "{U}"));
        if (counters) Pay(game, it, "{U}");
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0, counters ? 0 : 2), (In(game, it), Damage(game, it), Damage(game, mine)));
    }

    [Fact]
    public void Urza_Prince_of_Kroog_copies_an_artifact_as_a_Soldier_and_strengthens_artifact_creatures()
    {
        var game = Start(new Do("Sol Ring"));
        var it = Play(game, "Urza, Prince of Kroog", "{2}{W}{U}");
        Put(game, "Sol Ring", P1);
        Assert.False(Offered(game, it, "{6}"));
        var ring = Put(game, "Sol Ring");
        Tap(game, ring);
        Pay(game, it, "{6}");
        var token = Tokens(game).Single();
        Assert.Equal(("Sol Ring", "3/3 Colorless Artifact Creature Soldier", false, "Colorless Artifact"), (token.Card.Name, Looks(game, token.Id), token.Tapped, Looks(game, ring)));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("C", TapsFor(game, token.Id));
        Tap(game, token.Id);
        var flyer = Put(game, "Ornithopter");
        Wants(game, "Ornithopter");
        Pay(game, it, "{6}");
        var copy = Tokens(game).Single(x => x.Card.Name == "Ornithopter").Id;
        Assert.Equal(("3/3 Colorless Artifact Creature Soldier Thopter", true, "2/4", "2/3"), (Looks(game, copy), Has(game, copy, "Flying"), PT(game, flyer), PT(game, it)));
        Dies(game, it);
        Assert.Equal(("1/1", "1/1", "0/2"), (PT(game, token.Id), PT(game, copy), PT(game, flyer)));
    }

    [Theory]
    [InlineData(false, "5/4", "7/4")]
    [InlineData(true, "3/4", "4/4")]
    public void Improvised_Arsenal_makes_a_copy_of_itself_even_if_it_is_gone_by_then(bool gone, string before, string after)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Improvised Arsenal", "{1}{R}");
        var mine = Mine(game);
        Put(game, "Sol Ring", P1);
        Pay(game, it, "{R}", "equip");
        Assert.Equal("4/4", PT(game, mine));
        Pay(game, it, "{4}{R}", "create", settle: false);
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        var token = Tokens(game).Single();
        Assert.Equal(("Improvised Arsenal", "Red Artifact Equipment", before), (token.Card.Name, Looks(game, token.Id), PT(game, mine)));
        Pay(game, token.Id, "{R}", "equip");
        Assert.Equal(after, PT(game, mine));
        Assert.True(Offered(game, token.Id, "{4}{R}", "create"));
    }

    [Fact]
    public void Propagator_Drone_makes_Spawn_that_evolve_and_can_be_sacrificed_for_mana()
    {
        var game = Start();
        var it = Play(game, "Propagator Drone", "{1}{G}");
        Assert.Equal("2/2 Colorless Creature Drone Eldrazi", Looks(game, it));
        Pay(game, it, "{3}{G}");
        var spawn = Tokens(game).Single().Id;
        Assert.Equal("0/1 Colorless Creature Eldrazi Spawn", Looks(game, spawn));
        Foe(game);
        Settle(game);
        Assert.Equal(0, Counters(game, spawn));
        Mine(game);
        Settle(game);
        Assert.Equal((1, 0), (Counters(game, spawn), Counters(game, it)));
        Mine(game, 1, 1);
        Settle(game);
        Assert.Equal(1, Counters(game, spawn));
        PaidByPermanents(game, "{1}");
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Saurian_Explorer_makes_a_tapped_planet_which_is_a_land_that_enters()
    {
        var game = Start();
        var it = Play(game, "Saurian Explorer", "{3}{G}");
        Tap(game, PlayLand(game, "Forest"));
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal("6/5", PT(game, it));
        OnlyAsASorcery(game, it, "{6}", "planet");
        Pay(game, it, "{6}", "planet");
        var planet = Tokens(game).Single();
        Assert.Equal(("New Planet", "Colorless Land Planet", true, "8/7"), (planet.Card.Name, Looks(game, planet.Id), planet.Tapped, PT(game, it)));
        Next(game, P1);
        Assert.Equal(("4/3", "BGRUW"), (PT(game, it), TapsFor(game, planet.Id)));
    }

    [Fact]
    public void Daxos_the_Returned_counts_enchantment_spells_and_makes_Spirits_as_big_as_the_count()
    {
        var game = Start();
        var it = Play(game, "Daxos the Returned", "{1}{W}{B}");
        Cast(game, Named("Propaganda") with { Keywords = ["Flash"] }, P1);
        Cast(game, Bear);
        Assert.Equal((0, 0), (game.P0().CountersOf("experience"), game.P1().CountersOf("experience")));
        Cast(game, "Propaganda");
        Pay(game, it, "{1}{W}{B}");
        Assert.Equal((1, "1/1 White Black Creature Enchantment Spirit"), (game.P0().CountersOf("experience"), Made(game)));
        Cast(game, "Propaganda", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((2, "2/2 White Black Creature Enchantment Spirit"), (game.P0().CountersOf("experience"), Made(game)));
        Dies(game, it);
        game.Emit(new PlayerCountersChanged(P0, "experience", 1));
        Assert.Equal("3/3", PT(game, Tokens(game).Single().Id));
    }

    [Fact]
    public void Deadeye_Plunderers_grow_with_your_artifacts_the_Treasure_they_make_among_them()
    {
        var game = Start();
        var it = Play(game, "Deadeye Plunderers", "{3}{U}{B}");
        Put(game, "Sol Ring", P1);
        Assert.Equal("3/3", PT(game, it));
        Pay(game, it, "{2}{U}{B}");
        Assert.Equal(("Colorless Artifact Treasure", "4/4"), (Made(game), PT(game, it)));
        PaidByPermanents(game, "{R}");
        Assert.Equal(("", "3/3"), (Made(game), PT(game, it)));
    }

    [Fact]
    public void Heliod_God_of_the_Sun_makes_Clerics_and_is_a_creature_only_with_five_devotion()
    {
        var game = Start(new Do("Heliod, God of the Sun"));
        var it = Play(game, "Heliod, God of the Sun", "{3}{W}");
        Assert.Equal("White Enchantment", Looks(game, it));
        Pay(game, it, "{2}{W}{W}");
        Assert.Equal("2/1 White Creature Enchantment Cleric Vigilance", Made(game));
        Mine(game, cost: "{W}{W}{W}");
        Foe(game, cost: "{W}{W}{W}");
        Assert.Equal("White Enchantment", Looks(game, it));
        var mine = Mine(game, cost: "{W/U}");
        Assert.Equal(("5/6 White Creature Enchantment God", false, true), (Looks(game, it), Has(game, it, "Vigilance"), Has(game, mine, "Vigilance")));
        Cast(game, "Murder");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    // ---- Damage -------------------------------------------------------------------------------------------------

    [Fact]
    public void Skarrgan_Hellkite_with_its_counter_divides_two_damage()
    {
        var game = Start(new Do("Foe|P1", says: "counter"));
        var foe = Foe(game);
        var it = Play(game, "Skarrgan Hellkite", "{3}{R}{R}");
        Assert.Equal(("5/5", true, false), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Haste")));
        Pay(game, it, "{3}{R}", settle: false);
        game.Emit(new CountersChanged(it, "+1/+1", -1));
        Settle(game);
        Assert.Equal((1, 19), (Damage(game, foe), Life(game, P1)));
        Assert.False(Offered(game, it, "{3}{R}"));
        Count(game, it, "+1/+1", 1);
        Wants(game, "Foe");
        Pay(game, it, "{3}{R}");
        Assert.Equal((3, 19), (Damage(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Skarrgan_Hellkite_with_haste_has_no_use_for_its_ability()
    {
        var game = Start(new Do(says: "haste"));
        var it = Play(game, "Skarrgan Hellkite", "{3}{R}{R}");
        Assert.Equal(("4/4", true, false), (PT(game, it), Has(game, it, "Haste"), Offered(game, it, "{3}{R}")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Falkenrath_Exterminator_shoots_for_the_counters_it_got_by_biting(bool dies)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Falkenrath Exterminator", "{1}{R}");
        Pay(game, it, "{2}{R}");
        Assert.Equal(0, Damage(game, foe));
        Fight(game, [it]);
        Assert.Equal((19, 1, "2/2"), (Life(game, P1), Counters(game, it), PT(game, it)));
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{2}{R}", settle: false);
        if (dies) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(2, Damage(game, foe));
    }

    [Fact]
    public void Ancient_Hellkite_burns_the_defending_players_creatures_while_it_attacks()
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Mine(game);
        var it = Play(game, "Ancient Hellkite", "{4}{R}{R}{R}");
        var foe = Foe(game);
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it, "{R}")));
        Assert.True(Attacks(game, it));
        Pay(game, it, "{R}");
        Pay(game, it, "{R}");
        Assert.Equal("0 2", Damages(game, mine, foe));
        Dies(game, foe);
        Assert.False(Offered(game, it, "{R}"));
    }

    [Fact]
    public void Brothers_of_Fire_burn_any_target_and_you()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Brothers of Fire", "{1}{R}{R}");
        Pay(game, it, "{1}{R}{R}");
        Assert.Equal((1, "19:20"), (Damage(game, foe), Lives(game)));
        Wants(game, "P1");
        Pay(game, it, "{1}{R}{R}");
        Assert.Equal((1, "18:19"), (Damage(game, foe), Lives(game)));
    }

    [Fact]
    public void Reckless_Embermage_burns_any_target_and_itself()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Reckless Embermage", "{3}{R}");
        Pay(game, it, "{1}{R}");
        Assert.Equal(("1 1", "20:20"), (Damages(game, foe, it), Lives(game)));
        Wants(game, "P1");
        Pay(game, it, "{1}{R}");
        Assert.Equal((Zone.Graveyard, "20:19"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Dizzying_Gaze_has_your_enchanted_creature_shoot_at_flyers()
    {
        var game = Start(new Do("Mine|Foe"));
        var foe = Foe(game);
        Assert.False(Castable(game, Hold(game, "Dizzying Gaze"), "{R}"));
        var mine = Mine(game, has: "Lifelink");
        var it = Play(game, "Dizzying Gaze", "{R}");
        Assert.Equal((mine, false), (game.State.Object(it).AttachedTo, Offered(game, it, "{R}")));
        var bird = Foe(game, has: "Flying");
        Pay(game, it, "{R}");
        Assert.Equal(("0 1 0", 21), (Damages(game, foe, bird, mine), Life(game)));
        game.Emit(new ControlChanged(mine, P1));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Harbinger_of_the_Hunt_burns_the_ground_or_the_other_flyers()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, has: "Flying"), Foe(game, has: "Flying"), Play(game, "Harbinger of the Hunt", "{3}{R}{G}")];
        Pay(game, all[4], "{2}{R}");
        Assert.Equal("1 1 0 0 0", Damages(game, all));
        Pay(game, all[4], "{2}{G}");
        Pay(game, all[4], "{2}{G}");
        Assert.Equal(("1 1 2 2 0", "20:20"), (Damages(game, all), Lives(game)));
    }

    [Fact]
    public void Flowstone_Salamander_burns_a_creature_blocking_it()
    {
        var game = Start(new Do("Other|Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Flowstone Salamander", "{3}{R}{R}");
        Assert.False(Offered(game, it, "{R}"));
        Assert.Equal("Foe Other", Blocks(game, [it, mine], (foe, it), (other, mine)));
        Pay(game, it, "{R}");
        Assert.Equal("1 0", Damages(game, foe, other));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Knight_of_Dusk_destroys_a_creature_blocking_it_but_not_one_it_blocks(bool attacks)
    {
        var game = Start(new Do("Other|Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Knight of Dusk", "{1}{B}{B}");
        if (attacks)
        {
            Blocks(game, [it, mine], (foe, it), (other, mine));
            Pay(game, it, "{B}{B}");
        }
        else
        {
            Next(game, P1);
            Blocks(game, [foe], (it, foe));
            Assert.False(Offered(game, it, "{B}{B}"));
        }
        Assert.Equal((attacks ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (In(game, foe), In(game, other)));
    }

    [Fact]
    public void Sawback_Manticore_strikes_an_attacker_or_blocker_once_a_turn_while_in_combat()
    {
        var game = Start(new Do("Other|Foe"));
        var (foe, _) = (Foe(game, toughness: 9), Foe(game, name: "Other"));
        var it = Play(game, "Sawback Manticore", "{3}{R}{G}");
        Assert.False(Offered(game, it, "{1}"));
        Blocks(game, [it], (foe, it));
        Pay(game, it, "{1}");
        Assert.Equal((2, false), (Damage(game, foe), Offered(game, it, "{1}")));
        game.Emit(new CombatEnded());
        Pay(game, it, "{4}");
        Assert.True(Has(game, it, "Flying"));
        Next(game, P1);
        Assert.False(Has(game, it, "Flying"));
        game.Emit(new Untapped(it));
        Blocks(game, [foe], (it, foe));
        Pay(game, it, "{1}");
        Assert.Equal(2, Damage(game, foe));
    }

    [Fact]
    public void Merciless_Enforcers_drain_the_opponent_through_lifelink()
    {
        var game = Start();
        var it = Play(game, "Merciless Enforcers", "{1}{B}");
        Pay(game, it, "{3}{B}");
        Assert.Equal((true, "21:19"), (Has(game, it, "Lifelink"), Lives(game)));
    }

    [Fact]
    public void Pyroclastic_Elemental_burns_a_player_and_no_creature()
    {
        var game = Start(new Do("Foe|P1"));
        var foe = Foe(game);
        var it = Play(game, "Pyroclastic Elemental", "{3}{R}{R}");
        Pay(game, it, "{1}{R}{R}");
        Wants(game, "Foe|P0");
        Pay(game, it, "{1}{R}{R}");
        Pay(game, it, "{1}{R}{R}");
        Assert.Equal((0, "18:19"), (Damage(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData("Ifh-Bíff Efreet", "{2}{G}{G}", "{G}", "0 0 1 1 1")]
    [InlineData("Warmonger", "{3}{R}", "{2}", "1 1 0 0 1")]
    public void Ifh_Biff_Efreet_and_Warmonger_burn_their_part_and_each_player_at_any_players_word(string card, string mana, string cost, string damages)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, has: "Flying"), Foe(game, has: "Flying"), Play(game, card, mana)];
        Assert.Equal(card != "Warmonger", Has(game, all[4], "Flying"));
        Pay(game, all[4], cost, by: P1);
        Assert.Equal((damages, "19:19"), (Damages(game, all), Lives(game)));
        Pay(game, all[4], cost);
        Assert.Equal("18:18", Lives(game));
    }

    [Theory]
    [InlineData("{G}{G}", 0)]
    [InlineData("{3}{G}{G}", 3)]
    public void Silklash_Spider_burns_all_flyers_for_X(string mana, int x)
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Mine(game, has: "Flying"), Foe(game, has: "Flying"), Play(game, "Silklash Spider", "{3}{G}{G}")];
        Pay(game, all[3], mana, x: true);
        Assert.Equal(($"0 {x} {x} 0", true, "20:20"), (Damages(game, all), Has(game, all[3], "Reach"), Lives(game)));
    }

    // ---- Destroy, exile ------------------------------------------------------------------------------------------

    [Fact]
    public void Silent_Assassin_destroys_a_blocker_at_end_of_combat()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, 0, 9), Foe(game));
        var it = Play(game, "Silent Assassin", "{B}{B}");
        Assert.False(Offered(game, it, "{3}{B}"));
        Blocks(game, [mine], (foe, mine));
        Pay(game, it, "{3}{B}");
        Combat(game, Step.CombatDamage, [mine], (foe, mine));
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Combat(game, Step.EndCombat, [mine], (foe, mine));
        Assert.Equal("Battlefield,Graveyard", Zones(game, mine, foe));
    }

    [Theory]
    [InlineData("{1}", "Mox Ruby")]
    [InlineData("{3}", "Sol Ring")]
    [InlineData("{5}", "Fellwar Stone")]
    public void Gorilla_Shaman_eats_a_noncreature_artifact_with_mana_value_X(string mana, string eaten)
    {
        var game = Start(new Do("Ornithopter|Mox Ruby|Sol Ring|Fellwar Stone"));
        foreach (var name in new[] { "Ornithopter", "Mox Ruby", "Sol Ring", "Fellwar Stone" }) Put(game, name, P1);
        var it = Play(game, "Gorilla Shaman", "{R}");
        Pay(game, it, mana, x: true);
        Assert.Equal((eaten, 3), (game.State.Object(game.P1().Graveyard.Single()).Card.Name, game.State.Battlefield.Count(x => x.Controller == P1)));
    }

    [Theory]
    [InlineData("{1}", "Ornithopter")]
    [InlineData("{5}", "Foe")]
    [InlineData("{3}", "Sol Ring")]
    public void Deepfire_Elemental_destroys_an_artifact_or_creature_with_mana_value_X(string mana, string destroyed)
    {
        var game = Start(new Do("Propaganda|Ornithopter|Foe|Sol Ring"));
        foreach (var name in new[] { "Ornithopter", "Sol Ring", "Propaganda" }) Put(game, name, P1);
        Foe(game);
        var it = Play(game, "Deepfire Elemental", "{4}{B}{R}");
        Pay(game, it, mana, x: true);
        Assert.Equal((destroyed, 3), (game.State.Object(game.P1().Graveyard.Single()).Card.Name, game.State.Battlefield.Count(x => x.Controller == P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cromat_destroys_what_blocks_it_or_what_it_blocks(bool attacks)
    {
        var game = Start(new Do("Other|Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Cromat", "{W}{U}{B}{R}{G}");
        Assert.False(Offered(game, it, "{W}{B}", "destroy"));
        if (attacks) Blocks(game, [it], (foe, it));
        else
        {
            Next(game, P1);
            Blocks(game, [foe, other], (it, foe));
        }
        Pay(game, it, "{W}{B}", "destroy");
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, other));
    }

    [Fact]
    public void Cromat_flies_grows_regenerates_and_goes_back_on_top_of_the_library()
    {
        var game = Start(new Do("Cromat"));
        var it = Put(game, "Cromat");
        Pay(game, it, "{U}{R}");
        Pay(game, it, "{R}{W}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Flying")));
        Next(game, P0);
        Assert.Equal(("5/5", false), (PT(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{B}{G}");
        Cast(game, "Murder");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Pay(game, it, "{G}{U}");
        Assert.Equal(it, game.P0().Library[0]);
    }

    [Fact]
    public void Ogre_Siegebreaker_destroys_a_creature_dealt_damage_this_turn()
    {
        var game = Start(new Do("Other|Foe"));
        var (foe, other, late) = (Foe(game), Foe(game, name: "Other"), Foe(game));
        var it = Play(game, "Ogre Siegebreaker", "{2}{B}{R}");
        Assert.False(Offered(game, it, "{2}{B}{R}"));
        Hit(game, it, foe, 1);
        Pay(game, it, "{2}{B}{R}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, other));
        Hit(game, it, late, 1);
        Next(game, P0);
        Assert.False(Offered(game, it, "{2}{B}{R}"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Wall_of_Vipers_dies_with_the_creature_it_blocks_at_any_players_word(int who)
    {
        var game = Start(new Do("Other|Foe"), new Do("Other|Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Wall of Vipers", "{2}{B}");
        Assert.False(Attacks(game, it));
        Next(game, P1);
        Assert.False(Offered(game, it, "{3}"));
        Blocks(game, [foe, other], (it, foe));
        Pay(game, it, "{3}", by: new PlayerId(who));
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, it, foe, other));
    }

    [Fact]
    public void Barls_Cage_holds_a_creature_down_for_its_controllers_next_untap_step()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Tap(game, foe);
        var it = Play(game, "Barl's Cage", "{4}");
        Pay(game, it, "{3}");
        Untaps(game, P1);
        Assert.True(Tapped(game, foe));
        Untaps(game, P0);
        Untaps(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Sky_Crier_has_you_and_the_opponent_draw()
    {
        var game = Start();
        var it = Play(game, "Sky Crier", "{1}{W}");
        Pay(game, it, "{3}{W}");
        Assert.Equal((1, 1, true, true), (Hand(game), Hand(game, P1), Has(game, it, "Flying"), Has(game, it, "Lifelink")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Phyrexian_Infiltrator_changes_places_with_a_creature_for_good(bool gone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Phyrexian Infiltrator", "{2}{B}");
        Pay(game, it, "{2}{U}{U}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(gone ? P0 : P1, Owns(game, it));
        if (!gone) Assert.Equal((P0, true), (Owns(game, foe), Offered(game, it, "{2}{U}{U}", by: P1)));
    }

    [Fact]
    public void Precognition_Field_shows_and_casts_instants_and_sorceries_from_the_top_and_exiles_the_rest()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Precognition Field", "{3}{U}");
        var bear = Top(game, Bear);
        Settle(game);
        Assert.Equal((true, false, false), (game.State.Object(bear).IsKnownTo(P0), game.State.Object(bear).IsKnownTo(P1), CanCast(game, bear)));
        var shock = Top(game, "Shock");
        Assert.False(CanCast(game, bear));
        Assert.True(CanCast(game, shock));
        Pool(game, "{R}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Settle(game);
        Assert.Equal((18, Zone.Graveyard), (Life(game, P1), In(game, shock)));
        Pay(game, it, "{3}");
        Assert.Equal((Zone.Exile, 40), (In(game, bear), Library(game)));
    }

    [Theory]
    [InlineData(Zone.Battlefield)]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Library)]
    public void Legacy_Weapon_exiles_any_permanent_and_goes_to_the_library_instead_of_a_graveyard(Zone from)
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var it = from == Zone.Battlefield ? Play(game, "Legacy Weapon", "{7}") : Put(game, "Legacy Weapon", zone: from);
        if (from == Zone.Battlefield)
        {
            Pay(game, it, "{W}{U}{B}{R}{G}");
            Assert.Equal(Zone.Exile, In(game, land));
        }
        var shuffles = game.Log.OfType<LibraryShuffled>().Count();
        Dies(game, it);
        Assert.Equal((Zone.Library, 41, shuffles + 1), (In(game, it), Library(game), game.Log.OfType<LibraryShuffled>().Count()));
    }

    [Theory]
    [InlineData("Glimpse the Unthinkable", "Progenitus", Zone.Library)]
    [InlineData("Glimpse the Unthinkable", "Darksteel Colossus", Zone.Library)]
    [InlineData("Mind Rot", "Blightsteel Colossus", Zone.Library)]
    [InlineData("Mind Rot", "Shock", Zone.Graveyard)]
    public void Progenitus_and_the_Colossi_are_shuffled_back_when_milled_or_discarded(string by, string card, Zone zone)
    {
        var game = Start(new Do("P1"));
        var it = by == "Mind Rot" ? Hold(game, card, P1) : Top(game, card, P1);
        Cast(game, by);
        Assert.Equal(zone, In(game, it));
        Assert.Equal(zone == Zone.Library, game.Log.OfType<LibraryShuffled>().Any(x => x.Player == P1) && game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(it)));
    }

    [Theory]
    [InlineData("Nexus of Fate", false, Zone.Library)]
    [InlineData("Nexus of Fate", true, Zone.Library)]
    [InlineData("Baithook Angler // Hook-Haunt Drifter", true, Zone.Exile)]
    [InlineData("Shock", true, Zone.Graveyard)]
    public void Nexus_of_Fate_and_a_disturbed_spell_have_their_own_way_from_the_stack(string card, bool countered, Zone zone)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, card, zone: card.StartsWith("Bait") ? Zone.Graveyard : Zone.Hand);
        Mana(game);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        var shuffles = game.Log.OfType<LibraryShuffled>().Count();
        if (countered) Cast(game, "Counterspell", P1);
        else Settle(game);
        Assert.Equal((zone, zone == Zone.Library), (In(game, it), game.Log.OfType<LibraryShuffled>().Count() > shuffles));
    }

    const string Huntmaster = "Tovolar's Huntmaster // Tovolar's Packleader";

    [Fact]
    public void Tovolars_Huntmaster_brings_wolves_and_turns_by_night_to_a_Packleader_who_makes_them_fight()
    {
        var game = Start(new Do("Tovolar's Packleader|Wolf|Foe"));
        const string two = "2/2 Green Creature Wolf|2/2 Green Creature Wolf";
        var foe = Foe(game);
        var it = Play(game, Huntmaster, "{4}{G}{G}");
        Assert.Equal((two, "6/6", false), (Made(game), PT(game, it), Offered(game, it, "{2}{G}{G}")));
        Untaps(game, P1);
        Assert.Equal("6/6", PT(game, it));
        Untaps(game, P0);
        Assert.Equal("7/7 Green Creature Werewolf", Looks(game, it));
        Attacks(game, it);
        Assert.Equal($"{two}|{two}", Made(game));
        Pay(game, it, "{2}{G}{G}");
        Assert.Equal((2, 3, 0), (Damage(game, foe), Tokens(game).Count, Damage(game, it)));
        Next(game, P0);
        Cast(game, Bear);
        Untaps(game, P1);
        Assert.Equal("7/7", PT(game, it));
        Begin(game, Step.Main1, P1);
        Cast(game, Bear, P1); Cast(game, Bear, P1);
        Untaps(game, P0);
        Assert.Equal("6/6 Green Creature Human Werewolf", Looks(game, it));
    }

    [Fact]
    public void Tovolars_Packleader_enters_as_such_by_night()
    {
        var game = Start();
        game.SetDayNight("Night");
        var it = Cast(game, Huntmaster);
        Assert.Equal(("7/7", 2), (PT(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Memnarch_makes_an_artifact_of_anything_and_takes_it_for_good()
    {
        var game = Start(new Do("Foe|Memnarch"));
        var foe = Foe(game);
        var it = Play(game, "Memnarch", "{7}");
        Pay(game, it, "{3}{U}");
        Assert.Equal(P1, Owns(game, foe));
        Pay(game, it, "{1}{U}{U}");
        Assert.Equal("4/5 Green Artifact Creature Bear", Looks(game, foe));
        Pay(game, it, "{3}{U}");
        Assert.Equal(P0, Owns(game, foe));
        Dies(game, it);
        Next(game, P1);
        Assert.Equal((P0, "4/5 Green Artifact Creature Bear"), (Owns(game, foe), Looks(game, foe)));
    }

    [Fact]
    public void New_Prahv_Guildmage_lends_wings_and_detains_until_your_next_turn()
    {
        var game = Start(new Do("Mine|Plains|Prodigal Sorcerer"));
        var mine = Mine(game);
        var it = Play(game, "New Prahv Guildmage", "{W}{U}");
        Put(game, "Plains", P1);
        Assert.False(Offered(game, it, "{3}{W}{U}", "detain"));
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        Pay(game, it, "{W}{U}", "flying");
        Assert.True(Has(game, mine, "Flying"));
        Pay(game, it, "{3}{W}{U}", "detain");
        Assert.Empty(Abilities(game, pinger, P1));
        Next(game, P1);
        Assert.False(Has(game, mine, "Flying"));
        Assert.Equal((0, false), (Abilities(game, pinger, P1).Count, Attacks(game, pinger)));
        Next(game, P0);
        Assert.Single(Abilities(game, pinger, P1));
        Pay(game, it, "{3}{W}{U}", "detain");
        Assert.Equal("", Blocks(game, [mine], (pinger, mine)));
    }

    // ---- Until end of turn ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, "1/1 Black Creature Snake Deathtouch")]
    [InlineData(false, "")]
    public void Aphelia_Viper_Whisperer_may_pay_for_a_Snake_as_she_attacks(bool pays, string made)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Aphelia, Viper Whisperer", "{1}{B}");
        ObjectId[] lands = [Put(game, "Plains"), Put(game, "Forest")];
        Assert.True(Attacks(game, it));
        Assert.Equal((made, true), (Made(game), Has(game, it, "Deathtouch")));
        Assert.All(lands, x => Assert.Equal(pays, Tapped(game, x)));
    }

    [Theory]
    [InlineData("Snake", 4)]
    [InlineData("Gorgon", 4)]
    [InlineData("Bear", 9)]
    public void Aphelia_Viper_Whisperer_has_Gorgons_and_Snakes_take_half_the_life_once(string type, int life)
    {
        var game = Start();
        var (first, second) = (Mine(game, 2, 2, type), Mine(game, 1, 1, type));
        var it = Play(game, "Aphelia, Viper Whisperer", "{1}{B}");
        game.ChangeLife(P1, -8, "test");
        Pay(game, it, "{4}{B}");
        Fight(game, [first, second]);
        Assert.Equal(life, Life(game, P1));
        Next(game, P0);
        game.Emit(new Untapped(second));
        Fight(game, [second]);
        Assert.Equal(life - 1, Life(game, P1));
    }

    [Fact]
    public void Mountain_Titan_grows_for_your_black_spells_this_turn()
    {
        var game = Start();
        var it = Play(game, "Mountain Titan", "{2}{B}{R}");
        Pay(game, it, "{1}{R}{R}");
        Cast(game, Creature("Green"));
        Cast(game, Creature("Black", cost: "{B}") with { Keywords = ["Flash"] }, P1);
        Assert.Equal(0, Counters(game, it));
        Cast(game, Creature("Black", cost: "{B}"));
        Cast(game, Creature("Black", cost: "{B}"));
        Assert.Equal((2, "4/4"), (Counters(game, it), PT(game, it)));
        Next(game, P0);
        Cast(game, Creature("Black", cost: "{B}"));
        Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(1, 2, true)]
    [InlineData(2, 3, false)]
    [InlineData(2, 4, true)]
    public void Whipgrass_Entangler_taxes_a_creature_that_would_attack_for_each_Cleric(int times, int lands, bool attacks)
    {
        var game = Start(new Do("Foe"));
        var (foe, _) = (Foe(game), Foe(game, type: "Cleric", name: "Priest"));
        var it = Play(game, "Whipgrass Entangler", "{2}{W}");
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        Next(game, P1);
        for (var i = 0; i < times; i++) Pay(game, it, "{1}{W}");
        Assert.Equal(attacks, Attacks(game, foe));
        game.Emit(new CombatEnded());
        Next(game, P0);
        foreach (var x in game.State.Battlefield.Where(x => x.Card.Name == "Plains").ToList()) Tap(game, x.Id);
        game.Emit(new Untapped(foe));
        Next(game, P1);
        Assert.True(Attacks(game, foe));
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "Foe")]
    public void Whipgrass_Entangler_taxes_a_creature_that_would_block(int lands, string blocks)
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game, type: "Cleric"), Foe(game));
        var it = Play(game, "Whipgrass Entangler", "{2}{W}");
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        Pay(game, it, "{1}{W}");
        Assert.Equal(blocks, Blocks(game, [mine], (foe, mine)));
    }

    [Fact]
    public void Commander_Mustard_leads_Soldiers_who_burn_the_defender_as_they_attack()
    {
        var game = Start();
        var (soldier, bear, foe) = (Mine(game, type: "Soldier"), Mine(game), Foe(game, type: "Soldier"));
        var it = Play(game, "Commander Mustard", "{3}{R}{W}");
        string Of(ObjectId id) => string.Join(" ", new[] { "Vigilance", "Trample", "Haste" }.Where(x => Has(game, id, x)));
        Assert.Equal(("Vigilance", "Vigilance Trample Haste", "", ""), (Of(it), Of(soldier), Of(bear), Of(foe)));
        Pay(game, it, "{2}{R}{W}");
        Assert.True(Attacks(game, it, soldier, bear));
        Assert.Equal("20:18", Lives(game));
        game.Emit(new CombatEnded());
        Next(game, P0);
        Assert.True(Attacks(game, soldier));
        Assert.Equal("20:18", Lives(game));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Simic_Basilisk_gives_a_creature_with_a_counter_a_deadly_bite(bool countered, Zone zone)
    {
        var game = Start(new Do("Mine", yes: false));
        var it = Play(game, "Simic Basilisk", "{4}{G}{G}");
        var foe = Foe(game, 0, 9);
        Assert.Equal((3, "3/3"), (Counters(game, it), PT(game, it)));
        var mine = Mine(game);
        Settle(game);
        Assert.Equal(0, Counters(game, mine));
        if (countered) Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{1}{G}");
        Blocks(game, [mine], (foe, mine));
        Combat(game, Step.CombatDamage, [mine], (foe, mine));
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Combat(game, Step.EndCombat, [mine], (foe, mine));
        Assert.Equal(zone, In(game, foe));
    }

    [Fact]
    public void Simic_Basilisk_grafts_a_counter_onto_another_creature_and_its_gift_ends_with_the_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Simic Basilisk", "{4}{G}{G}");
        var mine = Mine(game);
        Settle(game);
        Assert.Equal((2, 1), (Counters(game, it), Counters(game, mine)));
        Pay(game, it, "{1}{G}");
        Next(game, P0);
        var foe = Foe(game, 0, 9);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((4, Zone.Battlefield), (Damage(game, foe), In(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vorpal_Sword_beheads_a_player_once_it_is_paid_for(bool paid)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Vorpal Sword", "{B}");
        Pay(game, it, "{B}{B}", "equip");
        Assert.Equal(("5/4", true), (PT(game, mine), Has(game, mine, "Deathtouch")));
        if (paid) Pay(game, it, "{5}{B}{B}{B}", "loses the game");
        Fight(game, [mine]);
        Assert.Equal((paid, 15), (game.State.Over && game.State.Winner == P0, Life(game, P1)));
    }

    [Fact]
    public void Dropkick_Bomber_lets_another_Goblin_fly_and_crash()
    {
        var game = Start(new Do("Dropkick Bomber|Foe|Mine"));
        var it = Play(game, "Dropkick Bomber", "{2}{R}");
        Foe(game, type: "Goblin");
        Assert.False(Offered(game, it, "{R}"));
        var goblin = Mine(game, type: "Goblin");
        Assert.Equal(("4/5", "2/3"), (PT(game, goblin), PT(game, it)));
        Pay(game, it, "{R}");
        Assert.True(Has(game, goblin, "Flying"));
        Hit(game, goblin, P1, 1, combat: false);
        Assert.Equal(Zone.Battlefield, In(game, goblin));
        Fight(game, [goblin]);
        Assert.Equal(("20:15", Zone.Graveyard), (Lives(game), In(game, goblin)));
        var late = Mine(game, type: "Goblin", name: "Late");
        Wants(game, "Late");
        Pay(game, it, "{R}");
        Next(game, P0);
        Assert.False(Has(game, late, "Flying"));
        Fight(game, [late]);
        Assert.Equal(Zone.Battlefield, In(game, late));
    }

    [Fact]
    public void Myth_Realized_gathers_lore_and_becomes_a_Monk_as_big_as_its_lore()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Myth Realized", "{W}");
        Cast(game, Bear);
        Assert.Equal(0, Counters(game, it, "lore"));
        Cast(game, "Shock");
        Assert.Equal(1, Counters(game, it, "lore"));
        Pay(game, it, "{2}{W}", "put a lore counter");
        Pay(game, it, "{W}", "becomes a monk");
        Assert.Equal("2/2 White Creature Enchantment Avatar Monk", Looks(game, it));
        Cast(game, "Shock", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal("3/3", PT(game, it));
        Settle(game);
        Next(game, P1);
        Assert.Equal(("White Enchantment", 3), (Looks(game, it), Counters(game, it, "lore")));
    }

    [Fact]
    public void Chimeric_Mass_is_a_Construct_as_big_as_its_charge()
    {
        var game = Start();
        var it = Hold(game, "Chimeric Mass");
        Pool(game, "{3}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal(("Colorless Artifact", 3), (Looks(game, it), Counters(game, it, "charge")));
        Pay(game, it, "{1}");
        Assert.Equal("3/3 Colorless Artifact Creature Construct", Looks(game, it));
        Count(game, it, "charge", 1);
        Assert.Equal("4/4", PT(game, it));
        Next(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
        Count(game, it, "charge", -4);
        Pay(game, it, "{1}");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Chimeric_Sphere_flies_as_a_2_1_or_walks_as_a_3_2()
    {
        var game = Start();
        var it = Play(game, "Chimeric Sphere", "{3}");
        Pay(game, it, "{2}", "2/1");
        Assert.Equal(("2/1 Colorless Artifact Creature Construct", true), (Looks(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{2}", "3/2");
        Assert.Equal(("3/2 Colorless Artifact Creature Construct", false), (Looks(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{2}", "2/1");
        Assert.Equal(("2/1", true), (PT(game, it), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Fact]
    public void Minsc_Beloved_Ranger_brings_Boo_and_makes_a_Giant_of_X()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Minsc, Beloved Ranger", "{R}{G}{W}");
        Assert.Equal("1/1 Red Creature Hamster Haste Trample", Made(game));
        Assert.Contains("Legendary", Now(game, Tokens(game).Single().Id).Supertypes);
        Count(game, mine, "+1/+1", 1);
        OnlyAsASorcery(game, it, "{5}");
        Pay(game, it, "{5}", x: true);
        Assert.Equal(("6/6 Green Creature Bear Giant", "4/5"), (Looks(game, mine), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("4/5 Green Creature Bear", Looks(game, mine));
    }

    [Theory]
    [InlineData("Allosaurus Shepherd", Zone.Battlefield)]
    [InlineData("Green", Zone.Battlefield)]
    [InlineData("Red", Zone.Graveyard)]
    public void Allosaurus_Shepherd_and_your_green_spells_cant_be_countered(string spell, Zone zone)
    {
        var game = Start();
        if (spell != "Allosaurus Shepherd") Put(game, "Allosaurus Shepherd");
        var id = spell switch
        {
            "Green" => Cast(game, Creature("Green"), settle: false),
            "Red" => Cast(game, Creature("Red", cost: "{R}"), settle: false),
            _ => Play(game, spell, "{G}", settle: false),
        };
        Cast(game, "Counterspell", P1);
        Assert.Equal(zone, In(game, id));
    }

    [Fact]
    public void Allosaurus_Shepherd_turns_your_Elves_into_Dinosaurs()
    {
        var game = Start();
        var (elf, bear, foe) = (Mine(game, type: "Elf"), Mine(game), Foe(game, type: "Elf"));
        var it = Put(game, "Allosaurus Shepherd");
        Pay(game, it, "{4}{G}{G}");
        Assert.Equal(("5/5 Green Creature Dinosaur Elf Shaman", "5/5 Green Creature Dinosaur Elf", "3/4", "4/5"), (Looks(game, it), Looks(game, elf), PT(game, bear), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("1/1 Green Creature Elf Shaman", "3/4 Green Creature Elf"), (Looks(game, it), Looks(game, elf)));
    }

    [Fact]
    public void Thran_Forge_makes_a_nonartifact_creature_an_artifact_for_the_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Put(game, "Ornithopter");
        var it = Play(game, "Thran Forge", "{3}");
        Pay(game, it, "{2}", settle: false);
        Pay(game, it, "{2}", settle: false);
        Settle(game);
        Assert.Equal("4/4 Green Artifact Creature Bear", Looks(game, mine));
        Assert.False(Offered(game, it, "{2}"));
        Next(game, P1);
        Assert.Equal("3/4 Green Creature Bear", Looks(game, mine));
    }

    [Fact]
    public void Neurok_Transmuter_makes_creatures_artifacts_and_unmakes_artifact_creatures()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Neurok Transmuter", "{2}{U}");
        Assert.False(Offered(game, it, "{U}", "isn't an artifact"));
        Pay(game, it, "{U}", "becomes an artifact");
        Assert.Equal("4/5 Green Artifact Creature Bear", Looks(game, foe));
        Pay(game, it, "{U}", "isn't an artifact");
        Assert.Equal("4/5 Blue Creature Bear", Looks(game, foe));
        var toy = Put(game, "Ornithopter", P1);
        Wants(game, "Ornithopter");
        Pay(game, it, "{U}", "isn't an artifact");
        Assert.Equal("0/2 Blue Creature Thopter", Looks(game, toy));
        Next(game, P1);
        Assert.Equal(("4/5 Green Creature Bear", "0/2 Colorless Artifact Creature Thopter"), (Looks(game, foe), Looks(game, toy)));
    }

    [Fact]
    public void Dragonsoul_Knight_is_a_Dragon_and_no_Knight_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Dragonsoul Knight", "{2}{R}");
        Pay(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal(("7/5 Red Creature Dragon", true, true, true), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Trample"), Has(game, it, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("2/2 Red Creature Human Knight", false, false), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Trample")));
    }

    [Fact]
    public void Greater_Stone_Spirit_walks_under_flyers_and_lends_a_firebreath_to_its_controller()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Greater Stone Spirit", "{4}{R}{R}");
        var (foe, bird) = (Foe(game), Foe(game, name: "Bird", has: "Flying"));
        Pay(game, it, "{2}{R}");
        Assert.Equal(("4/7", 0), (PT(game, foe), Abilities(game, foe).Count));
        Pay(game, foe, "{R}", "gets +1/+0", by: P1);
        Pay(game, foe, "{R}", "gets +1/+0", by: P1);
        Assert.Equal("6/7", PT(game, foe));
        Next(game, P0);
        Assert.Equal(("4/5", 0), (PT(game, foe), Abilities(game, foe, P1).Count));
        Assert.Equal("", Blocks(game, [it], (bird, it)));
        Combat(game, Step.DeclareBlockers, [it], (foe, it));
        Assert.True(game.State.Object(foe).Blocks(it));
    }

    [Fact]
    public void Creeperhulk_makes_your_creature_a_trampling_5_5()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Creeperhulk", "{3}{G}{G}");
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{1}{G}");
        Assert.Equal(("6/6", true, "4/5", true), (PT(game, mine), Has(game, mine, "Trample"), PT(game, foe), Has(game, it, "Trample")));
        Next(game, P1);
        Assert.Equal(("4/5", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Turtle_Duck_has_base_power_4_and_its_own_toughness()
    {
        var game = Start();
        var it = Play(game, "Turtle-Duck", "{G}");
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{3}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Trample")));
        Next(game, P1);
        Assert.Equal(("1/5", false), (PT(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("double strike", "DoubleStrike")]
    [InlineData("protection from red", "ProtectionFromRed")]
    [InlineData("vigilance", "Vigilance")]
    [InlineData("shadow", "Shadow")]
    public void Jodahs_Avenger_shrinks_for_an_ability_of_your_choice(string says, string keyword)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Jodah's Avenger", "{5}{U}");
        string[] all = ["DoubleStrike", "ProtectionFromRed", "Vigilance", "Shadow"];
        Pay(game, it);
        Assert.Equal(("3/3", keyword), (PT(game, it), string.Join(" ", all.Where(x => Has(game, it, x)))));
        Next(game, P1);
        Assert.Equal(("4/4", ""), (PT(game, it), string.Join(" ", all.Where(x => Has(game, it, x)))));
    }

    [Fact]
    public void Haldir_Lorien_Lieutenant_leads_other_Elves_by_his_counters()
    {
        var game = Start();
        var (elf, bear, foe) = (Mine(game, type: "Elf"), Mine(game), Foe(game, type: "Elf"));
        var it = Hold(game, "Haldir, Lórien Lieutenant");
        Pool(game, "{2}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Vigilance")));
        Pay(game, it, "{5}{G}");
        Count(game, it, "+1/+1", 1);
        Assert.Equal(("5/6", true, "3/4", "4/5", "3/3"), (PT(game, elf), Has(game, elf, "Vigilance"), PT(game, bear), PT(game, foe), PT(game, it)));
        Next(game, P1);
        Assert.Equal(("3/4", false), (PT(game, elf), Has(game, elf, "Vigilance")));
    }

    // ---- Where X is ----------------------------------------------------------------------------------------------

    [Fact]
    public void Heroes_Bane_doubles_itself()
    {
        var game = Start();
        var it = Play(game, "Heroes' Bane", "{3}{G}{G}");
        Assert.Equal("4/4", PT(game, it));
        Pay(game, it, "{2}{G}{G}");
        Assert.Equal((8, "8/8"), (Counters(game, it), PT(game, it)));
        Next(game, P1);
        Pay(game, it, "{2}{G}{G}");
        Assert.Equal((16, "16/16"), (Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    public void Armored_Armadillo_is_warded(int lands, int life)
    {
        var game = Start(second: new Do("Armored Armadillo"));
        var it = Play(game, "Armored Armadillo", "{W}");
        for (var i = 0; i < lands; i++) Put(game, "Mountain", P1);
        var shock = Hold(game, "Shock", P1);
        Pool(game, "{R}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal(2 - life, Damage(game, it));
    }

    [Fact]
    public void Armored_Armadillo_strikes_with_its_toughness()
    {
        var game = Start();
        var it = Play(game, "Armored Armadillo", "{W}");
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{3}{W}");
        Assert.Equal("6/5", PT(game, it));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("7/6", PT(game, it));
        Next(game, P1);
        Assert.Equal("2/6", PT(game, it));
    }

    [Fact]
    public void Elder_of_Laurels_gives_a_creature_the_count_of_your_creatures()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Mine(game); Foe(game, name: "Other");
        var it = Play(game, "Elder of Laurels", "{2}{G}");
        Pay(game, it, "{3}{G}", settle: false);
        Mine(game);
        Settle(game);
        Assert.Equal("7/8", PT(game, foe));
        Mine(game);
        Assert.Equal("7/8", PT(game, foe));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, foe));
    }

    [Fact]
    public void Lich_Lord_of_Unx_raises_Zombies_and_drains_life_and_library_by_their_count()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Lich Lord of Unx", "{1}{U}{B}");
        Foe(game, type: "Zombie");
        Pay(game, it, "{U}{B}{T}");
        Assert.Equal("1/1 Blue Black Creature Wizard Zombie", Made(game));
        Pay(game, it, "{U}{U}{B}{B}");
        Assert.Equal(("20:18", 38, 2, 40), (Lives(game), Library(game, P1), game.P1().Graveyard.Count, Library(game)));
    }

    [Fact]
    public void Conifer_Wurm_grows_for_your_snow_permanents()
    {
        var game = Start();
        var it = Play(game, "Conifer Wurm", "{4}{G}");
        foreach (var (name, who) in new[] { ("Snow-Covered Forest", P0), ("Snow-Covered Forest", P1), ("Forest", P0) }) Tap(game, Put(game, name, who));
        Pay(game, it, "{3}{G}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Trample")));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Jazal_Goldmane_strengthens_your_attackers_by_their_number()
    {
        var game = Start();
        var (mine, home) = (Mine(game), Mine(game, name: "Home"));
        var it = Play(game, "Jazal Goldmane", "{2}{W}{W}");
        Assert.True(Has(game, it, "FirstStrike"));
        Assert.True(Attacks(game, it, mine));
        Pay(game, it, "{3}{W}{W}");
        Assert.Equal(("6/6", "5/6", "3/4"), (PT(game, it), PT(game, mine), PT(game, home)));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Jazal_Goldmane_counts_their_attackers_and_strengthens_none_of_them()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Put(game, "Jazal Goldmane");
        Next(game, P1);
        Assert.True(Attacks(game, foe));
        Pay(game, it, "{3}{W}{W}");
        Assert.Equal(("4/4", "4/5"), (PT(game, it), PT(game, foe)));
    }

    [Fact]
    public void Graverobber_Spider_grows_once_a_turn_for_your_dead_creatures()
    {
        var game = Start();
        var it = Play(game, "Graverobber Spider", "{3}{G}");
        Put(game, Bear, P0, Zone.Graveyard); Put(game, Bear, P0, Zone.Graveyard); Put(game, Bear, P1, Zone.Graveyard);
        Dead(game, "Shock");
        Pay(game, it, "{3}{B}");
        Assert.Equal(("4/6", true, false), (PT(game, it), Has(game, it, "Reach"), Offered(game, it, "{3}{B}")));
        Next(game, P1);
        Assert.Equal(("2/4", true), (PT(game, it), Offered(game, it, "{3}{B}")));
    }

    [Fact]
    public void Maester_Seymour_trains_another_creature_each_of_your_combats()
    {
        var game = Start(new Do("Maester Seymour|Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Maester Seymour", "{2}{G}");
        Count(game, it, "+1/+1", 1);
        Begin(game, Step.BeginCombat);
        Assert.Equal((2, 0, 1), (Counters(game, mine), Counters(game, foe), Counters(game, it)));
        Next(game, P1, Step.BeginCombat);
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Maester_Seymour_becomes_monstrous_once_by_all_counters_among_your_creatures()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Maester Seymour", "{2}{G}");
        Count(game, mine, "+1/+1", 2); Count(game, mine, "charge", 1); Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{3}{G}{G}");
        Assert.Equal((3, "4/6"), (Counters(game, it), PT(game, it)));
        Pay(game, it, "{3}{G}{G}");
        Assert.Equal(3, Counters(game, it));
    }

    [Fact]
    public void Kitsune_Loreweaver_is_as_tough_as_your_hand_is_big()
    {
        var game = Start();
        var it = Play(game, "Kitsune Loreweaver", "{1}{W}");
        Hold(game, "Shock"); Hold(game, "Shock"); Hold(game, "Shock", P1);
        Pay(game, it, "{1}{W}");
        Hold(game, "Shock");
        Assert.Equal("2/3", PT(game, it));
        Next(game, P1);
        Assert.Equal("2/1", PT(game, it));
    }

    [Fact]
    public void General_Tazri_finds_an_Ally_and_strengthens_Allies_by_their_colors()
    {
        var game = Start(new Do("Friend|Stranger"));
        var (friend, _) = (Put(game, Creature("Friend", type: "Ally"), P0, Zone.Library), Put(game, Creature("Stranger"), P0, Zone.Library));
        var it = Play(game, "General Tazri", "{4}{W}");
        Assert.Equal((Zone.Hand, 1, true), (In(game, friend), Hand(game), game.State.Object(friend).IsKnownTo(P1)));
        var (ally, bear, foe) = (Mine(game, type: "Ally", cost: "{W}{G}"), Mine(game, cost: "{B}"), Foe(game, type: "Ally", cost: "{R}"));
        Pay(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal(("5/6", "5/6", "3/4", "4/5"), (PT(game, it), PT(game, ally), PT(game, bear), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, it));
    }

    // ---- Look, lose life, move, block ----------------------------------------------------------------------------

    [Fact]
    public void Rootwater_Mystic_shows_you_the_top_card_of_a_library()
    {
        var game = Start(new Do("P1"));
        var (second, first) = (Top(game, "Shock", P1), Top(game, "Shock", P1));
        var it = Play(game, "Rootwater Mystic", "{U}");
        Pay(game, it, "{1}{U}");
        bool Knows(ObjectId id, PlayerId who) => game.State.Object(id).IsKnownTo(who);
        Assert.Equal((true, false, false, first), (Knows(first, P0), Knows(first, P1), Knows(second, P0), game.P1().Library[0]));
    }

    [Fact]
    public void Aven_Soulgazer_shows_you_a_face_down_creature()
    {
        var game = Start(new Do("Mine|Hidden"));
        Mine(game);
        var it = Play(game, "Aven Soulgazer", "{3}{W}{W}");
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it, "{2}{W}")));
        var hidden = Foe(game, name: "Hidden");
        game.Emit(new TurnedFace(hidden, true));
        Assert.False(game.State.Object(hidden).IsKnownTo(P0));
        Pay(game, it, "{2}{W}");
        Assert.Equal((true, true), (game.State.Object(hidden).IsKnownTo(P0), game.State.Object(hidden).FaceDown));
    }

    [Fact]
    public void Engine_Rat_costs_the_opponent_two_life()
    {
        var game = Start();
        var it = Play(game, "Engine Rat", "{B}");
        Pay(game, it, "{5}{B}");
        Assert.Equal(("20:18", true), (Lives(game), Has(game, it, "Deathtouch")));
    }

    [Fact]
    public void Orzhov_Guildmage_gives_a_player_a_life_and_takes_one_of_each()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Orzhov Guildmage", "{W}{B}");
        Pay(game, it, "{2}{W}", "gains");
        Assert.Equal("21:20", Lives(game));
        Pay(game, it, "{2}{B}", "loses");
        Assert.Equal("20:19", Lives(game));
    }

    [Theory]
    [InlineData(false, 3, 1)]
    [InlineData(true, 4, 0)]
    public void Daghatar_the_Adamant_moves_a_counter_between_two_creatures(bool gone, int his, int foes)
    {
        var game = Start(new Do("Daghatar the Adamant|Foe"));
        var it = Play(game, "Daghatar the Adamant", "{3}{W}");
        Assert.Equal(("4/4", true, false), (PT(game, it), Has(game, it, "Vigilance"), Offered(game, it, "{1}{B}{G}")));
        var foe = Foe(game);
        Pay(game, it, "{1}{B}{G}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((his, foes), (Counters(game, it), gone ? 0 : Counters(game, foe)));
    }

    [Theory]
    [InlineData(true, "Foe")]
    [InlineData(false, "")]
    public void Satyr_Piper_has_a_creature_blocked_if_able(bool used, string blocks)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Satyr Piper", "{2}{G}");
        if (used) Pay(game, it, "{3}{G}");
        Blocks(game, [mine, it]);
        Assert.Equal((blocks != "", false), (game.State.Object(foe).Blocks(mine), game.State.Object(foe).Blocks(it)));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("Flying", false)]
    public void Rimehorn_Aurochs_makes_a_creature_block_a_creature_for_snow_mana(string evasion, bool blocks)
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Rimehorn Aurochs", "{4}{G}");
        var (mine, foe, other) = (Mine(game, has: evasion == "" ? [] : [evasion]), Foe(game), Mine(game, type: "Aurochs", name: "Other"));
        for (var i = 0; i < 3; i++) Put(game, "Forest");
        Assert.False(Offered(game, it));
        Tap(game, game.State.Battlefield.First(x => x.Card.Name == "Forest").Id);
        var snow = Put(game, "Snow-Covered Forest");
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[0] = new Each("Foe", "Mine");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Wants(game, "");
        Assert.True(Tapped(game, snow));
        Assert.True(Attacks(game, it, mine, other));
        Assert.Equal(("4/3", "3/4", true), (PT(game, it), PT(game, other), Has(game, it, "Trample")));
        Combat(game, Step.DeclareBlockers, [it, mine, other]);
        Assert.Equal((blocks, false), (game.State.Object(foe).Blocks(mine), game.State.Object(foe).Blocks(it)));
    }

    [Fact]
    public void Mortipede_lures_all_that_can_block_it()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Mortipede", "{3}{B}");
        ObjectId[] foes = [Foe(game), Foe(game), Foe(game)];
        Tap(game, foes[2]);
        Pay(game, it, "{2}{G}");
        Blocks(game, [mine, it], (foes[0], mine));
        Assert.Equal("True True False", string.Join(" ", foes.Select(x => game.State.Object(x).Blocks(it))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shipwreck_Singer_lures_a_creature_into_attacking_and_weakens_attackers(bool lured)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Shipwreck Singer", "{U}{B}");
        Next(game, P1);
        if (lured) Pay(game, it, "{1}{U}", "attacks this turn");
        Attacks(game);
        Assert.Equal(lured, game.State.Object(foe).Attacking);
        Pay(game, it, "{1}{B}{T}", "-1/-1");
        Assert.Equal((lured ? "3/4" : "4/5", "3/4", true), (PT(game, foe), PT(game, mine), Has(game, it, "Flying")));
    }

    // ---- Hand, tapping, prevention -------------------------------------------------------------------------------

    [Theory]
    [InlineData("{U}", true)]
    [InlineData("{R}", true)]
    [InlineData("{G}", false)]
    public void Mindwrack_Liege_puts_down_a_blue_or_red_creature(string cost, bool put)
    {
        var game = Start(new Do("Held"));
        var it = Play(game, "Mindwrack Liege", "{3}{U}{R}{U}");
        var held = Put(game, Creature("Held", 1, 1, cost: cost), P0, Zone.Hand);
        Pay(game, it, "{U}{R}{R}{U}");
        Assert.Equal(put ? Zone.Battlefield : Zone.Hand, In(game, held));
        if (put) Assert.Equal("2/2", PT(game, held));
        Assert.Equal(("5/6", "4/4", "4/5"), (PT(game, Mine(game, cost: "{U}{R}")), PT(game, it), PT(game, Foe(game, cost: "{R}"))));
    }

    [Fact]
    public void Gaeas_Touch_puts_down_a_basic_Forest_once_a_turn_and_is_sacrificed_for_mana()
    {
        var game = Start(new Do("Snow-Covered Plains|Bayou|Forest"));
        var it = Play(game, "Gaea's Touch", "{G}{G}");
        var forest = Hold(game, "Forest");
        ObjectId[] others = [Hold(game, "Plains"), Hold(game, "Bayou")];
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "", "forest"));
        Begin(game, Step.Main1);
        Pay(game, it, "", "forest");
        Assert.Equal((Zone.Battlefield, "Hand,Hand", false, false), (In(game, forest), Zones(game, others), Tapped(game, forest), Offered(game, it, "", "forest")));
        Assert.True(CanCast(game, others[0]));
        Tap(game, forest);
        PaidByPermanents(game, "{G}{G}");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Thassas_Ire_taps_or_untaps_a_creature(bool before, bool after)
    {
        var game = Start(new Do("Foe", says: before ? "untap" : "tap"));
        var foe = Foe(game);
        if (before) Tap(game, foe);
        var it = Play(game, "Thassa's Ire", "{U}");
        Pay(game, it, "{3}{U}");
        Assert.Equal(after, Tapped(game, foe));
    }

    [Fact]
    public void Mindmelter_makes_the_opponent_exile_a_card_of_their_choice_for_colorless_mana()
    {
        var game = Start(second: new Do("Shock"));
        var it = Play(game, "Mindmelter", "{1}{U}{B}");
        Assert.Equal("2/2 Colorless Creature Drone Eldrazi", Looks(game, it));
        ObjectId[] held = [Hold(game, "Sol Ring", P1), Hold(game, "Shock", P1)];
        Assert.False(Offered(game, it, "{U}{U}{U}{U}"));
        OnlyAsASorcery(game, it, "{4}");
        Pay(game, it, "{4}");
        Assert.Equal("Hand,Exile", Zones(game, held));
        Assert.Equal("", Blocks(game, [it], (Foe(game), it)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cerulean_Sphinx_is_shuffled_into_its_owners_library(bool stolen)
    {
        var game = Start(new Do("Cerulean Sphinx"));
        var it = stolen ? Put(game, "Cerulean Sphinx", P1) : Play(game, "Cerulean Sphinx", "{4}{U}{U}");
        if (stolen) Cast(game, "Act of Treason");
        Assert.True(Has(game, it, "Flying"));
        var shuffles = game.Log.OfType<LibraryShuffled>().Count();
        Pay(game, it, "{U}");
        Assert.Equal((Zone.Library, stolen ? 40 : 41, stolen ? 41 : 40), (In(game, it), Library(game), Library(game, P1)));
        Assert.True(game.Log.OfType<LibraryShuffled>().Count() > shuffles);
    }

    [Fact]
    public void Decorated_Griffin_prevents_one_combat_damage_to_you()
    {
        var game = Start();
        var it = Play(game, "Decorated Griffin", "{4}{W}");
        var (foe, other) = (Foe(game), Foe(game));
        Next(game, P1);
        Pay(game, it, "{1}{W}");
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal((19, true), (Life(game), Has(game, it, "Flying")));
        Fight(game, [foe, other]);
        Assert.Equal(12, Life(game));
        Pay(game, it, "{1}{W}");
        Next(game, P0);
        Hit(game, foe, P0, 1);
        Assert.Equal(11, Life(game));
    }

    [Fact]
    public void Barbed_Wire_pricks_each_player_and_holds_back_only_its_own_damage()
    {
        var game = Start();
        var it = Play(game, "Barbed Wire", "{3}");
        var foe = Foe(game);
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Pay(game, it, "{2}", settle: false);
        ResolveTop(game);
        Hit(game, foe, P0, 1);
        Assert.Equal("19:19", Lives(game));
    }

    [Fact]
    public void Combat_Medic_prevents_one_damage_to_any_target()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Combat Medic", "{2}{W}");
        Pay(game, it, "{1}{W}");
        Hit(game, foe, mine, 1);
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Wants(game, "P0");
        Pay(game, it, "{1}{W}");
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Shield_of_the_Ages_prevents_one_damage_to_you_for_each_use()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Shield of the Ages", "{2}");
        Pay(game, it, "{2}");
        Pay(game, it, "{2}");
        Hit(game, foe, mine, 1);
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal((1, 19), (Damage(game, mine), Life(game)));
        Pay(game, it, "{2}");
        Next(game, P1);
        Hit(game, foe, P0, 1);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Safeguard_prevents_all_combat_damage_by_a_creature()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Mine(game, 1, 9), Foe(game, 4, 5), Foe(game, 1, 1, name: "Other"));
        var it = Play(game, "Safeguard", "{3}{W}{W}");
        Next(game, P1);
        Pay(game, it, "{2}{W}");
        Fight(game, [foe, other], (mine, foe));
        Assert.Equal((0, 1, 19), (Damage(game, mine), Damage(game, foe), Life(game)));
        Hit(game, foe, mine, 2);
        Assert.Equal(2, Damage(game, mine));
        Next(game, P0);
        Hit(game, foe, P0, 1);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Songstitcher_prevents_the_combat_damage_of_a_flying_attacker()
    {
        var game = Start(new Do("Foe|Home|Bird"));
        var it = Play(game, "Songstitcher", "{W}");
        var (foe, bird, home) = (Foe(game), Foe(game, 2, 2, name: "Bird", has: "Flying"), Foe(game, name: "Home", has: "Flying"));
        Assert.False(Offered(game, it, "{1}{W}"));
        Next(game, P1);
        Assert.True(Attacks(game, foe, bird));
        Pay(game, it, "{1}{W}");
        Combat(game, Step.CombatDamage, [foe, bird]);
        Assert.Equal(16, Life(game));
        Hit(game, bird, P0, 1, combat: false);
        Assert.Equal((15, false), (Life(game), Tapped(game, home)));
    }

    [Fact]
    public void Soratami_Cloud_Chariot_carries_a_creature_and_keeps_it_out_of_the_fight()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Soratami Cloud Chariot", "{5}");
        Pay(game, it, "{2}", "prevent");
        Fight(game, [mine], (foe, mine));
        Assert.Equal("0 0", Damages(game, mine, foe));
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Pay(game, it, "{2}", "gains flying");
        Assert.Equal((true, false), (Has(game, mine, "Flying"), Has(game, foe, "Flying")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Flying"));
        game.Emit(new Untapped(mine));
        Fight(game, [foe], (mine, foe));
        Assert.Equal("Graveyard,Battlefield", Zones(game, mine, foe));
    }

    [Fact]
    public void Stonewise_Fortifier_is_safe_from_one_creature()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Stonewise Fortifier", "{1}{W}");
        Pay(game, it, "{4}{W}");
        Hit(game, foe, it, 4);
        Hit(game, foe, mine, 1);
        Hit(game, other, it, 1);
        Assert.Equal("1 1", Damages(game, it, mine));
        Next(game, P1);
        Hit(game, foe, it, 1);
        Assert.Equal(1, Damage(game, it));
    }

    [Fact]
    public void Avacyn_Guardian_Angel_shields_another_creature_from_a_color()
    {
        var game = Start(new Do("Avacyn, Guardian Angel|Mine", says: "Red"));
        var (mine, red, green) = (Mine(game), Foe(game, cost: "{R}"), Foe(game));
        var it = Play(game, "Avacyn, Guardian Angel", "{2}{W}{W}{W}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        Pay(game, it, "{1}{W}", "another");
        Hit(game, red, mine, 3);
        Hit(game, red, mine, 3);
        Assert.Equal(0, Damage(game, mine));
        Hit(game, green, mine, 1);
        Hit(game, red, it, 1);
        Assert.Equal("1 1", Damages(game, mine, it));
        Next(game, P1);
        Hit(game, red, mine, 1);
        Assert.Equal(1, Damage(game, mine));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("Jace Beleren")]
    public void Avacyn_Guardian_Angel_shields_a_player_or_planeswalker_from_a_color(string whom)
    {
        var game = Start(new Do($"Mine|{whom}", says: "Red"));
        Mine(game);
        var (jace, red, green) = (Put(game, "Jace Beleren"), Foe(game, cost: "{R}"), Foe(game));
        var it = Put(game, "Avacyn, Guardian Angel");
        Pay(game, it, "{5}{W}{W}", "planeswalker");
        foreach (var foe in new[] { red, green })
        {
            Hit(game, foe, P0, 1, combat: false);
            Hit(game, foe, jace, 1);
        }
        Assert.Equal(whom == "P0" ? (19, 1) : (18, 2), (Life(game), Counters(game, jace, "loyalty")));
    }

    [Theory]
    [InlineData("Merfolk")]
    [InlineData("Kithkin")]
    [InlineData("Bear")]
    public void Wellgabber_Apothecary_shields_a_tapped_Merfolk_or_Kithkin(string type)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, type: type), Foe(game));
        var it = Play(game, "Wellgabber Apothecary", "{4}{W}");
        Assert.False(Offered(game, it, "{1}{W}"));
        Tap(game, mine);
        Assert.Equal(type != "Bear", Offered(game, it, "{1}{W}"));
        if (type == "Bear") return;
        Pay(game, it, "{1}{W}");
        game.Emit(new Untapped(mine));
        Hit(game, foe, mine, 3);
        Hit(game, foe, it, 1);
        Assert.Equal("0 1", Damages(game, mine, it));
        Next(game, P1);
        Hit(game, foe, mine, 3);
        Assert.Equal(3, Damage(game, mine));
    }

    // ---- Power, toughness and keywords until end of turn ----------------------------------------------------------

    [Fact]
    public void Gigantomancer_makes_your_creature_a_7_7()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Gigantomancer", "{7}{G}");
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{1}");
        Assert.Equal(("8/8", "4/5"), (PT(game, mine), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, mine));
    }

    [Fact]
    public void Inkfathom_Witch_makes_each_unblocked_creature_a_4_1()
    {
        var game = Start();
        var (blocked, free, foe) = (Mine(game), Mine(game), Foe(game));
        var it = Play(game, "Inkfathom Witch", "{1}{U}");
        Assert.True(Has(game, it, "Fear"));
        Pay(game, it, "{2}{U}{B}");
        Assert.Equal(("1/1", "3/4"), (PT(game, it), PT(game, free)));
        Blocks(game, [blocked, free, it], (foe, blocked));
        Pay(game, it, "{2}{U}{B}");
        Assert.Equal("3/4 4/1 4/1 4/5", string.Join(" ", new[] { blocked, free, it, foe }.Select(x => PT(game, x))));
        game.Emit(new CombatEnded());
        Assert.Equal("4/1", PT(game, free));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, free));
    }

    [Fact]
    public void Riptide_Mangler_takes_on_a_creatures_power_for_good()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Riptide Mangler", "{1}{U}");
        Count(game, it, "+1/+1", 1); Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{1}{U}");
        Assert.Equal(("6/4", "5/6"), (PT(game, it), PT(game, foe)));
        Dies(game, foe);
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("6/4", PT(game, it));
    }

    [Theory]
    [InlineData("flying", "Flying")]
    [InlineData("deathtouch", "Deathtouch")]
    [InlineData("lifelink", "Lifelink")]
    public void Assassin_Initiate_gains_an_ability_of_your_choice(string says, string keyword)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Assassin Initiate", "{B}");
        Pay(game, it, "{1}");
        Assert.Equal([keyword], Now(game, it).Keywords);
        Next(game, P1);
        Assert.Empty(Now(game, it).Keywords);
    }

    [Fact]
    public void Beacon_Behemoth_lends_vigilance_to_the_mighty()
    {
        var game = Start(new Do("Weak|Foe"));
        var (_, foe) = (Foe(game, 4, name: "Weak"), Foe(game, 5));
        var it = Play(game, "Beacon Behemoth", "{3}{G}{G}");
        Pay(game, it, "{1}");
        Assert.Equal((true, false), (Has(game, foe, "Vigilance"), Has(game, it, "Vigilance")));
        Next(game, P1);
        Assert.False(Has(game, foe, "Vigilance"));
    }

    [Fact]
    public void High_Flying_Ace_lends_wings_to_the_wingless()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "High-Flying Ace", "{2}{W}");
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it, "{3}{W}")));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{3}{W}");
        Pay(game, it, "{3}{W}");
        Assert.Equal((true, false), (Has(game, mine, "Flying"), Offered(game, it, "{3}{W}")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Theory]
    [InlineData("Might Weaver", "{1}{G}", "{R}", "{W}", "{G}", "3/4", "Trample")]
    [InlineData("Hate Weaver", "{1}{B}", "{U}", "{R}", "{B}", "4/4", "")]
    public void Might_Weaver_and_Hate_Weaver_help_creatures_of_two_colors(string card, string mana, string one, string two, string neither, string pt, string keyword)
    {
        var game = Start(new Do("Neither|Mine"));
        var it = Play(game, card, mana);
        Mine(game, cost: neither, name: "Neither");
        Assert.False(Offered(game, it, "{2}"));
        foreach (var color in new[] { one, two })
        {
            var mine = Mine(game, cost: color);
            Pay(game, it, "{2}");
            Assert.Equal((pt, keyword), (PT(game, mine), string.Join(" ", Now(game, mine).Keywords)));
            Next(game, P0);
            Assert.Equal(("3/4", ""), (PT(game, mine), string.Join(" ", Now(game, mine).Keywords)));
            game.MoveToZone(mine, Zone.Exile);
        }
    }

    [Fact]
    public void Armored_Guardian_protects_your_creature_from_a_color_and_shrouds_itself()
    {
        var game = Start(new Do("Foe|Mine", says: "Red"), new Do("Mine|Armored Guardian"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Armored Guardian", "{3}{W}{U}");
        Pay(game, it, "{1}{W}{W}");
        Assert.Equal((true, false, false), (Has(game, mine, "ProtectionFromRed"), Has(game, mine, "ProtectionFromBlue"), Has(game, foe, "ProtectionFromRed")));
        Cast(game, "Shock", P1);
        Assert.Equal("0 2", Damages(game, mine, it));
        Pay(game, it, "{1}{U}{U}");
        Assert.True(Has(game, it, "Shroud"));
        Next(game, P1);
        Assert.Equal((false, false), (Has(game, mine, "ProtectionFromRed"), Has(game, it, "Shroud")));
    }

    [Fact]
    public void Crimson_Acolyte_shares_its_protection_from_red()
    {
        var game = Start(new Do("Mine"), new Do("Crimson Acolyte|Mine|P0"));
        var mine = Mine(game);
        var it = Play(game, "Crimson Acolyte", "{1}{W}");
        Pay(game, it, "{W}");
        Assert.Equal((true, true), (Has(game, it, "ProtectionFromRed"), Has(game, mine, "ProtectionFromRed")));
        Cast(game, "Shock", P1);
        Assert.Equal(("0 0", 18), (Damages(game, it, mine), Life(game)));
        Next(game, P1);
        Cast(game, "Shock", P1);
        Assert.Equal("0 2", Damages(game, it, mine));
    }

    [Fact]
    public void Willow_Priestess_puts_down_Faeries_and_protects_green_creatures_from_black()
    {
        var game = Start(new Do("Held|White|Mine"));
        var (mine, _) = (Mine(game), Mine(game, cost: "{W}", name: "White"));
        var it = Play(game, "Willow Priestess", "{2}{G}{G}");
        Pay(game, it, "{2}{G}", "protection");
        Assert.True(Has(game, mine, "ProtectionFromBlack"));
        var bear = Put(game, Creature("Held"), P0, Zone.Hand);
        Pay(game, it, "{T}", "faerie");
        Assert.Equal(Zone.Hand, In(game, bear));
        var faerie = Put(game, Named("Bitterblossom"), P0, Zone.Hand);
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "faerie");
        Assert.Equal((Zone.Hand, Zone.Battlefield), (In(game, bear), In(game, faerie)));
        Next(game, P1);
        Assert.False(Has(game, mine, "ProtectionFromBlack"));
    }

    [Theory]
    [InlineData("Moonveil Dragon", "{3}{R}{R}{R}", "6/5 4/4 1/2 4/5")]
    [InlineData("Artificer's Dragon", "{6}", "5/4 3/4 1/2 4/5")]
    public void Moonveil_Dragon_and_Artificers_Dragon_breathe_for_your_side(string card, string mana, string after)
    {
        var game = Start();
        var (mine, toy, foe) = (Mine(game), Put(game, "Ornithopter"), Foe(game));
        var it = Play(game, card, mana);
        Pay(game, it, "{R}");
        Assert.Equal((after, true), (string.Join(" ", new[] { it, mine, toy, foe }.Select(x => PT(game, x))), Has(game, it, "Flying")));
        Assert.Equal("3/4", PT(game, Mine(game)));
        Next(game, P1);
        Assert.Equal("0/2", PT(game, toy));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Artificers_Dragon_is_unearthed_for_a_turn(bool dies)
    {
        var game = Start();
        var it = Dead(game, "Artificer's Dragon");
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{3}{R}{R}"));
        Begin(game, Step.Main1);
        Pay(game, it, "{3}{R}{R}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        if (dies) Dies(game, it);
        else Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "Foe Foe")]
    public void Safewright_Cavalry_is_blocked_by_one_at_most(int attackers, string blocks)
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Safewright Cavalry", "{3}{G}");
        var (one, two) = (Foe(game), Foe(game));
        Blocks(game, attackers == 1 ? [it] : [it, mine], (one, it), (two, attackers == 1 ? it : mine));
        var both = game.State.Object(one).Blocks(it) && game.State.Object(two).Blocks(it);
        Assert.Equal((false, blocks != ""), (both, game.State.Object(one).Blocks(it) && game.State.Object(two).Blocks(mine)));
    }

    [Fact]
    public void Safewright_Cavalry_strengthens_an_Elf_of_yours()
    {
        var game = Start(new Do("Foe|Bear|Mine"));
        var (elf, _, _) = (Mine(game, type: "Elf"), Mine(game, name: "Bear"), Foe(game, type: "Elf"));
        var it = Put(game, "Safewright Cavalry");
        Pay(game, it, "{5}");
        Assert.Equal(("5/6", "4/4"), (PT(game, elf), PT(game, it)));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, elf));
    }

    [Fact]
    public void Pack_Mastiff_leads_your_Pack_Mastiffs()
    {
        var game = Start();
        var it = Play(game, "Pack Mastiff", "{1}{R}");
        ObjectId[] all = [it, Put(game, "Pack Mastiff"), Mine(game, type: "Dog"), Put(game, "Pack Mastiff", P1)];
        Pay(game, it, "{1}{R}");
        Assert.Equal("3/2 3/2 3/4 2/2", string.Join(" ", all.Select(x => PT(game, x))));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Fyndhorn_Pollen_weakens_all_creatures_twice_and_grows_dearer()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Fyndhorn Pollen", "{2}{G}");
        Assert.Equal(("2/4", "3/5"), (PT(game, mine), PT(game, foe)));
        Pay(game, it, "{1}{G}");
        Assert.Equal(("1/4", "2/5", "3/4"), (PT(game, mine), PT(game, foe), PT(game, Mine(game, 4))));
        Next(game, P1);
        Assert.Equal(("2/4", "3/5"), (PT(game, mine), PT(game, foe)));
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Forest")];
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, 1), (In(game, it), Counters(game, it, "age"), lands.Count(x => Tapped(game, x))));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal("3/4", PT(game, mine));
    }

    [Fact]
    public void Unlikely_Alliance_toughens_a_creature_that_stays_out_of_combat()
    {
        var game = Start(new Do("Mine|Foe|Home"));
        var (mine, foe, home) = (Mine(game), Foe(game), Foe(game, name: "Home"));
        var it = Play(game, "Unlikely Alliance", "{1}{W}");
        Pay(game, it, "{1}{W}");
        Assert.Equal("3/6", PT(game, mine));
        Blocks(game, [mine], (foe, mine));
        Pay(game, it, "{1}{W}");
        Assert.Equal(("3/6", "4/5", "4/7"), (PT(game, mine), PT(game, foe), PT(game, home)));
        Next(game, P1);
        Assert.Equal(("3/4", "4/5"), (PT(game, mine), PT(game, home)));
    }

    [Fact]
    public void Balthor_the_Stout_leads_all_other_Barbarians()
    {
        var game = Start(new Do("Balthor the Stout|Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, type: "Barbarian"));
        var it = Play(game, "Balthor the Stout", "{1}{R}{R}");
        Assert.Equal(("3/4", "5/6", "2/2"), (PT(game, mine), PT(game, foe), PT(game, it)));
        Pay(game, it, "{R}");
        Assert.Equal(("3/4", "6/6", "2/2"), (PT(game, mine), PT(game, foe), PT(game, it)));
        Next(game, P1);
        Assert.Equal("5/6", PT(game, foe));
    }

    [Fact]
    public void Barbed_Back_Wurm_weakens_a_green_creature_that_blocks_it()
    {
        var game = Start(new Do("Other|Red|Foe"));
        var mine = Mine(game);
        var it = Play(game, "Barbed-Back Wurm", "{4}{B}");
        var (foe, red, other) = (Foe(game), Foe(game, cost: "{R}", name: "Red"), Foe(game, name: "Other"));
        Assert.False(Offered(game, it, "{B}"));
        Blocks(game, [it, mine], (foe, it), (red, it), (other, mine));
        Pay(game, it, "{B}");
        Assert.Equal(("3/4", "4/5", "4/5"), (PT(game, foe), PT(game, red), PT(game, other)));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, foe));
    }

    [Fact]
    public void Creeping_Trailblazer_leads_Elementals_and_grows_by_their_number()
    {
        var game = Start();
        var (mine, bear, foe) = (Mine(game, type: "Elemental"), Mine(game), Foe(game, type: "Elemental"));
        var it = Play(game, "Creeping Trailblazer", "{R}{G}");
        Assert.Equal(("4/4", "3/4", "4/5", "2/2"), (PT(game, mine), PT(game, bear), PT(game, foe), PT(game, it)));
        Pay(game, it, "{2}{R}{G}");
        Mine(game, type: "Elemental");
        Assert.Equal("4/4", PT(game, it));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Gran_Pulse_Ochu_grows_for_permanent_cards_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Gran Pulse Ochu", "{G}");
        foreach (var card in new[] { "Forest", "Sol Ring", "Shock" }) Dead(game, card);
        Dead(game, "Forest", P1);
        Pay(game, it, "{8}");
        Dead(game, "Forest");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Deathtouch")));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData("one", "7/6", "7/8")]
    [InlineData("none", "7/6", "4/5")]
    [InlineData("gone", "4/3", "")]
    public void Razorgrass_Invoker_strengthens_itself_and_up_to_one_other(string target, string its, string foes)
    {
        var game = Start(new Do(target == "none" ? "" : "Razorgrass Invoker|Foe", few: target == "none"));
        var foe = Foe(game);
        var it = Play(game, "Razorgrass Invoker", "{3}{G}");
        Pay(game, it, "{8}", settle: false);
        if (target == "gone") game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((its, foes, true), (PT(game, it), foes == "" ? "" : PT(game, foe), Has(game, it, "Vigilance")));
        Next(game, P1);
        Assert.Equal("4/3", PT(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cylian_Sunsinger_strengthens_all_of_its_name(bool gone)
    {
        var game = Start();
        var it = Play(game, "Cylian Sunsinger", "{1}{G}");
        ObjectId[] others = [Put(game, "Cylian Sunsinger"), Put(game, "Cylian Sunsinger", P1), Mine(game, type: "Elf")];
        Pay(game, it, "{R}{G}{W}", settle: false);
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("5/5 5/5 3/4", string.Join(" ", others.Select(x => PT(game, x))));
        if (!gone) Assert.Equal("5/5", PT(game, it));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, others[1]));
    }

    [Fact]
    public void Mist_Dragon_takes_wing_and_lands_for_good_and_phases_out()
    {
        var game = Start();
        var it = Play(game, "Mist Dragon", "{4}{U}{U}");
        Assert.False(Has(game, it, "Flying"));
        Pay(game, it, "", "gains flying");
        Next(game, P1); Next(game, P0);
        Assert.True(Has(game, it, "Flying"));
        Pay(game, it, "", "loses flying");
        Next(game, P1); Next(game, P0);
        Assert.False(Has(game, it, "Flying"));
        Pay(game, it, "", "gains flying");
        Assert.True(Has(game, it, "Flying"));
        Pay(game, it, "{3}{U}{U}", "phases out");
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == it);
        Untaps(game, P1);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == it);
        Untaps(game, P0);
        Assert.Contains(game.State.Battlefield, x => x.Id == it);
        Assert.True(Has(game, it, "Flying"));
    }

    // ---- Counters, redirection, regeneration, draws ----------------------------------------------------------------

    [Theory]
    [InlineData("Daily Regimen", "{W}", "{1}{W}", "+1/+1", "6/7")]
    [InlineData("Torture", "{B}", "{1}{B}", "-1/-1", "2/3")]
    public void Daily_Regimen_and_Torture_put_counters_on_the_enchanted_creature_that_stay(string card, string mana, string cost, string kind, string after)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, card, mana);
        Assert.Equal(foe, game.State.Object(it).AttachedTo);
        Pay(game, it, cost);
        Pay(game, it, cost);
        Dies(game, it);
        Assert.Equal((2, after), (Counters(game, foe, kind), PT(game, foe)));
    }

    [Fact]
    public void Yoshimaru_Beloved_Companion_adds_one_to_counters_on_your_creatures_and_grows_legends()
    {
        var game = Start(new Do("Mine|Yoshimaru, Beloved Companion|Legend"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Yoshimaru, Beloved Companion", "{2}{W}");
        Pay(game, it, "{6}");
        Assert.Equal((2, 0), (Counters(game, it), Counters(game, mine)));
        var legend = Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P1);
        Wants(game, "Legend");
        Pay(game, it, "{6}");
        Assert.Equal(1, Counters(game, legend));
        var salve = Put(game, "Fungal Bloom");
        Put(game, Creature("Fungus", type: "Fungus"), P0);
        Wants(game, "Fungus");
        Pay(game, salve, "{G}{G}");
        Assert.Equal((1, 0), (Counters(game, game.Find("Fungus").Id, "spore"), Counters(game, foe)));
        Wants(game, "Mine");
        Cast(game, "Battlegrowth");
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Herald_of_the_Sun_grows_another_flyer()
    {
        var game = Start(new Do("Herald of the Sun|Mine|Bird"));
        Mine(game);
        var it = Play(game, "Herald of the Sun", "{4}{W}{W}");
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it, "{3}{W}")));
        var bird = Foe(game, name: "Bird", has: "Flying");
        Pay(game, it, "{3}{W}");
        Assert.Equal((1, "5/6"), (Counters(game, bird), PT(game, bird)));
    }

    [Fact]
    public void Fevered_Convulsions_shrink_a_creature_to_death()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 2);
        var it = Play(game, "Fevered Convulsions", "{B}{B}");
        Pay(game, it, "{2}{B}{B}");
        Assert.Equal((1, "1/1"), (Counters(game, foe, "-1/-1"), PT(game, foe)));
        Pay(game, it, "{2}{B}{B}");
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Gideons_Company_grows_with_life_gained_and_gives_a_Gideon_loyalty()
    {
        var game = Start(new Do("Jace Beleren|Gideon Jura"));
        var it = Play(game, "Gideon's Company", "{3}{W}");
        Put(game, "Jace Beleren");
        Assert.False(Offered(game, it, "{3}{W}"));
        game.ChangeLife(P0, 3, "test");
        Settle(game);
        game.ChangeLife(P1, 3, "test");
        Settle(game);
        Assert.Equal((2, "5/5"), (Counters(game, it), PT(game, it)));
        var gideon = Put(game, "Gideon Jura", P1);
        Pay(game, it, "{3}{W}");
        Assert.Equal(7, Counters(game, gideon, "loyalty"));
    }

    [Fact]
    public void Fungal_Bloom_puts_a_spore_counter_on_a_Fungus()
    {
        var game = Start(new Do("Mine|Foe"));
        Mine(game);
        var it = Play(game, "Fungal Bloom", "{G}{G}");
        Assert.False(Offered(game, it, "{G}{G}"));
        var foe = Foe(game, type: "Fungus");
        Pay(game, it, "{G}{G}");
        Assert.Equal(1, Counters(game, foe, "spore"));
    }

    [Fact]
    public void Ward_of_Piety_passes_one_damage_on_to_any_target()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, has: "Lifelink"));
        var it = Play(game, "Ward of Piety", "{1}{W}");
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
        Wants(game, "P1");
        Pay(game, it, "{1}{W}");
        Hit(game, foe, mine, 3);
        Assert.Equal((2, "20:22"), (Damage(game, mine), Lives(game)));
        Hit(game, foe, mine, 1);
        Assert.Equal((3, "20:23"), (Damage(game, mine), Lives(game)));
    }

    [Fact]
    public void Daughter_of_Autumn_takes_a_damage_for_a_white_creature()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game, cost: "{W}"), Foe(game));
        var it = Play(game, "Daughter of Autumn", "{2}{G}{G}");
        Pay(game, it, "{W}");
        Hit(game, foe, mine, 3);
        Assert.Equal("2 1", Damages(game, mine, it));
        Hit(game, foe, mine, 1);
        Assert.Equal("3 1", Damages(game, mine, it));
        Pay(game, it, "{W}");
        Next(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal("1 0", Damages(game, mine, it));
    }

    [Theory]
    [InlineData("Jhoira's Toolbox", "{2}", "{2}", "Mine|Foe|Ornithopter", "Ornithopter")]
    [InlineData("Vagrant Plowbeasts", "{5}{G}{W}", "{1}", "Mine|Foe", "Foe")]
    [InlineData("Sporeback Troll", "{3}{G}", "{1}{G}", "Mine|Foe", "Foe")]
    [InlineData("Vital Splicer", "{3}{G}", "{1}", "Foe|Mine|Golem", "Golem")]
    public void Vital_Splicer_Jhoiras_Toolbox_Vagrant_Plowbeasts_and_Sporeback_Troll_regenerate_their_kind(string card, string mana, string cost, string wants, string who)
    {
        var game = Start(new Do(wants, yes: false));
        Mine(game);
        var foe = Foe(game, card == "Vagrant Plowbeasts" ? 5 : 4, type: "Golem");
        if (card == "Sporeback Troll") Count(game, foe, "+1/+1", 1);
        Put(game, "Ornithopter", P1);
        var it = Play(game, card, mana);
        Pay(game, it, cost);
        var saved = game.State.Battlefield.Last(x => x.Card.Name.Contains(who, StringComparison.OrdinalIgnoreCase)).Id;
        Assert.Equal(saved, game.State.Battlefield.Where(x => x.Card.Name.Contains(who, StringComparison.OrdinalIgnoreCase)).Single().Id);
        game.DestroyTogether([saved]);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, saved), Tapped(game, saved)));
        game.DestroyTogether([saved]);
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == saved);
    }

    [Fact]
    public void Vital_Splicer_brings_a_Golem()
    {
        var game = Start();
        var it = Play(game, "Vital Splicer", "{3}{G}");
        Assert.Equal(("3/3 Colorless Artifact Creature Golem Phyrexian", "1/1"), (Made(game), PT(game, it)));
    }

    [Fact]
    public void Sporeback_Troll_enters_with_two_counters_and_grafts_one()
    {
        var game = Start();
        var it = Play(game, "Sporeback Troll", "{3}{G}");
        Assert.Equal("2/2", PT(game, it));
        var foe = Foe(game);
        Settle(game);
        Assert.Equal((1, 1), (Counters(game, it), Counters(game, foe)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Shield_Dancer_turns_an_attackers_blow_back_on_it(int uses)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 9);
        var it = Play(game, "Shield Dancer", "{2}{W}");
        Assert.False(Offered(game, it, "{2}{W}"));
        Next(game, P1);
        Blocks(game, [foe], (it, foe));
        for (var i = 0; i < uses; i++) Pay(game, it, "{2}{W}");
        Combat(game, Step.CombatDamage, [foe], (it, foe));
        Assert.Equal("0 5", Damages(game, it, foe));
        Hit(game, foe, it, 1);
        Assert.Equal("1 5", Damages(game, it, foe));
    }

    [Fact]
    public void Words_of_Wilding_makes_a_Bear_of_your_next_draw()
    {
        var game = Start();
        var it = Play(game, "Words of Wilding", "{2}{G}");
        Pay(game, it, "{1}");
        game.Draw(P1, 1);
        Assert.Equal(("", 1), (Made(game), Hand(game, P1)));
        game.Draw(P0, 2);
        Settle(game);
        Assert.Equal(("2/2 Green Creature Bear", 1, 39), (Made(game), Hand(game), Library(game)));
        Pay(game, it, "{1}");
        Next(game, P1);
        game.Draw(P0, 1);
        Assert.Equal((1, 2), (Tokens(game).Count, Hand(game)));
    }

    [Fact]
    public void Words_of_War_makes_two_damage_of_your_next_draw()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Words of War", "{2}{R}");
        Pay(game, it, "{1}");
        Assert.Equal(0, Damage(game, foe));
        game.Draw(P0, 2);
        Settle(game);
        Assert.Equal((2, 1), (Damage(game, foe), Hand(game)));
        Wants(game, "P1");
        Pay(game, it, "{1}");
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(("20:18", 1), (Lives(game), Hand(game)));
    }
}
