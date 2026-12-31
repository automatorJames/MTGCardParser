namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 067: triggers that cost a player life, mill, look at hidden cards or make a creature block, choices left to another player, and permanents that become creatures for a turn.</summary>
public sealed class Parcel067Tests : CardPlay
{
    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static CardDefinition Rock(string name = "Rock", string cost = "{1}") => Thing(name, cost, "Artifact");

    static CardDefinition Aurora => Thing("Aurora", "{2}", "Enchantment");

    static ObjectId[] Bury(Game game, CardDefinition card, int count = 1, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, who ?? P0, Zone.Graveyard))];

    static ObjectId[] Hold(Game game, CardDefinition card, int count = 1, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, who ?? P0, Zone.Hand))];

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static int Grave(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    /// <summary>How many cards each player has milled so far.</summary>
    static string Mills(Game game) => $"{game.Log.OfType<Milled>().Count(x => x.Player == P0)}:{game.Log.OfType<Milled>().Count(x => x.Player == P1)}";

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static void Change(Game game, PlayerId who, int life)
    {
        game.ChangeLife(who, life, "test");
        Settle(game);
    }

    /// <summary>What a player alone was shown.</summary>
    static string Seen(Game game, PlayerId? by = null) => string.Join(",", game.Log.OfType<Revealed>().Where(x => x.To == (by ?? P0)).SelectMany(x => x.Objects).Select(x => game.State.Object(x).Card.Name));

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PoolEmptied(P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Combat(game, step, []);
    }

    /// <summary>Declares these attackers, and names the creatures that attack.</summary>
    static string Attackers(Game game, params ObjectId[] named)
    {
        Combat(game, Step.BeginCombat, named);
        Combat(game, Step.DeclareAttackers, named);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>Declares these blocks, and names the creatures that block.</summary>
    static string Blockers(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    /// <summary>Casts a card with just this mana in the pool, whatever part of it is for {X} or a kicker, in the way named ("with mutate").</summary>
    static ObjectId Spend(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => Spend(game, Hold(game, card, 1, by)[0], mana, way, by, settle);

    static ObjectId Spend(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        CastSpell Way(string pool)
        {
            Pool(game, pool, who);
            game.Emit(new PriorityGiven(who));
            return game.LegalActions(who).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && (way is null ? x.Alternative == -1 : Game.AlternativeName(x.Alternative) == way));
        }
        if (way is not null)
            foreach (var less in TooLittle(mana)) Assert.Null(Way(less));
        Assert.NotNull(Way(mana));
        game.Take(Way(mana), who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle) Settle(game);
        game.Emit(new SummoningSicknessCleared(who));
        return card;
    }

    static bool CanTurnUp(Game game, ObjectId id, string mana = "")
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == id);
    }

    static void TurnUp(Game game, ObjectId id, string mana = "")
    {
        foreach (var less in TooLittle(mana)) Assert.False(CanTurnUp(game, id, less));
        Assert.True(CanTurnUp(game, id, mana));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    static ObjectId Cycle(Game game, string name, string mana)
    {
        var card = Put(game, name, zone: Zone.Hand);
        Pay(game, card, mana);
        Assert.Equal(Zone.Graveyard, In(game, card));
        return card;
    }

    static void Together(Game game, params ObjectId[] dying)
    {
        game.DestroyTogether(dying);
        Settle(game);
    }

    static void Tap(Game game, ObjectId id)
    {
        game.Emit(new Tapped(id));
        Settle(game);
    }

    static void Give(Game game, ObjectId id, PlayerId to)
    {
        game.Emit(new ControlChanged(id, to));
        Settle(game);
    }

    static string Flags(params bool[] all) => string.Concat(all.Select(x => x ? 'T' : 'F'));

    [Theory]
    [InlineData(0, "FFF")]
    [InlineData(1, "TFF")]
    [InlineData(2, "TTF")]
    public void Voyager_Drake_lifts_a_creature_for_each_kick(int kicks, string flies)
    {
        var game = Start(new Do("Mine|Foe|Other"));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Other")];
        var it = Spend(game, Named("Voyager Drake"), "{3}{U}" + string.Concat(Enumerable.Repeat("{U}", kicks)));
        Assert.Equal((flies, true, "3/3"), (Flags([.. all.Select(x => Has(game, x, "Flying"))]), Has(game, it, "Flying"), PT(game, it)));
        Turn(game, P1);
        Assert.False(Has(game, all[0], "Flying"));
    }

    [Fact]
    public void Huntmaster_Liger_strengthens_the_others_by_the_times_it_has_mutated()
    {
        var game = Start(new Do("Host|Huntmaster Liger"));
        var (host, mine, foe) = (Mine(game, name: "Host"), Mine(game), Foe(game));
        Spend(game, Named("Huntmaster Liger"), "{2}{W}", "with mutate");
        Assert.Equal("3/4 3/3 2/2", $"{PT(game, host)} {PT(game, mine)} {PT(game, foe)}");
        Spend(game, Named("Huntmaster Liger"), "{2}{W}", "with mutate");
        Assert.Equal("3/4 7/7 2/2", $"{PT(game, host)} {PT(game, mine)} {PT(game, foe)}");
        Assert.Equal("2/2", PT(game, Mine(game, name: "Late")));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Turn(game, P0, Step.Main1);
        Assert.Equal("3/4", PT(game, Play(game, "Huntmaster Liger", "{3}{W}")));
    }

    sealed class Rainbow : IDecisionMaker
    {
        readonly Do _rest = new();
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseOne { Prompt: "Choose a color" } one ? DecisionResponse.Choose(_next++ % one.Options.Count) : _rest.Decide(state, decision);
    }

    [Fact]
    public void Klauth_makes_mana_for_spells_that_lasts_the_turn()
    {
        var game = Start(new Rainbow());
        var it = Play(game, "Klauth, Unrivaled Ancient", "{5}{R}{G}");
        Assert.Equal((true, true, "4/4"), (Has(game, it, "Flying"), Has(game, it, "Haste"), PT(game, it)));
        var (mine, idol) = (Mine(game, 1, 1), Put(game, "Glint Hawk Idol"));
        Tap(game, Mine(game, 7, 7, "Home"));
        var spell = Hold(game, Creature("Rainbow", cost: "{W}{U}{B}{R}{G}"))[0];
        var other = Hold(game, Creature("Seventh", cost: "{W}"))[0];
        Attack(game, it, mine);
        Assert.Equal((5, 0), (game.P0().RestrictedList.Sum(x => x.Amount), game.P0().Pool.Total));
        typeof(Game).GetMethod("EmptyPools", Hidden).Invoke(game, null);
        Combat(game, Step.Main2, []);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == idol);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, spell));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == other);
    }

    [Fact]
    public void Klauths_mana_is_gone_with_the_turn()
    {
        var game = Start(new Rainbow());
        var it = Play(game, "Klauth, Unrivaled Ancient", "{5}{R}{G}");
        Attack(game, it);
        Assert.Equal((4, 0), (game.P0().RestrictedList.Sum(x => x.Amount), game.P0().Pool.Total));
        Next(game, P1);
        Assert.Empty(game.P0().RestrictedList);
    }

    [Theory]
    [InlineData("Saheeli's Silverwing", "{4}", "Their Top")]
    [InlineData("Talas Explorer", "{1}{U}", "Their Hand,Their Hand")]
    [InlineData("Dewdrop Spy", "{1}{U}{U}", "Their Top")]
    [InlineData("Dewdrop Spy", "{1}{U}{U}", "My Top", "P0")]
    [InlineData("Ingenious Thief", "{1}{U}", "Their Hand,Their Hand")]
    [InlineData("Ingenious Thief", "{1}{U}", "My Hand", "P0")]
    public void Saheelis_Silverwing_Talas_Explorer_Dewdrop_Spy_and_Ingenious_Thief_look(string name, string mana, string seen, string at = "P1")
    {
        var game = Start(new Do(at));
        Top(game, Rock("My Top"));
        Top(game, Rock("Their Top"), P1);
        Hold(game, Rock("My Hand"));
        Hold(game, Rock("Their Hand"), 2, P1);
        var it = Play(game, name, mana);
        Assert.Equal((seen, "", true), (Seen(game), Seen(game, P1), Has(game, it, "Flying")));
        if (name == "Dewdrop Spy")
        {
            Turn(game, P1, Step.Upkeep);
            Assert.True(CanCast(game, Hold(game, Named(name))[0]));
        }
    }

    [Fact]
    public void Dragons_Eye_Savants_look_at_a_hand_when_turned_up()
    {
        var game = Start();
        Hold(game, Rock("Their Hand"), 2, P1);
        var it = Spend(game, Named("Dragon's Eye Savants"), "{3}", "face down");
        Hold(game, Creature("Green"));
        Assert.Equal(("2/2", false), (PT(game, it), CanTurnUp(game, it, "{4}{U}{U}")));
        Hold(game, Creature("Blue", cost: "{U}"));
        TurnUp(game, it);
        Assert.Equal(("Their Hand,Their Hand", "0/6"), (Seen(game), PT(game, it)));
        game = Start();
        Hold(game, Rock("Their Hand"), 2, P1);
        Play(game, "Dragon's Eye Savants", "{1}{U}");
        Assert.Equal("", Seen(game));
    }

    [Fact]
    public void Walker_of_Secret_Ways_comes_by_ninjutsu_and_looks_at_the_hand_it_reached()
    {
        var game = Start(new Do("Mine"));
        Hold(game, Rock("Their Hand"), 1, P1);
        var mine = Mine(game);
        var it = Hold(game, Named("Walker of Secret Ways"))[0];
        Attackers(game, mine);
        Blockers(game);
        Pay(game, it, "{1}{U}");
        Assert.Equal(("Battlefield,Hand", ""), (Zones(game, it, mine), Seen(game)));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal((19, "Their Hand"), (Life(game, P1), Seen(game)));
    }

    [Fact]
    public void Walker_of_Secret_Ways_returns_a_ninja_in_your_turn()
    {
        var game = Start(new Do("Ninja|Mine|Theirs"));
        var (ninja, mine, theirs) = (Mine(game, name: "Ninja", type: "Ninja"), Mine(game), Foe(game, name: "Theirs", type: "Ninja"));
        var it = Play(game, "Walker of Secret Ways", "{2}{U}");
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("", Seen(game));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{1}{U}"));
        Turn(game, P0);
        Pay(game, it, "{1}{U}");
        Assert.Equal("Hand,Battlefield,Battlefield", Zones(game, ninja, mine, theirs));
        Pay(game, it, "{1}{U}");
        Assert.Equal("Hand,Battlefield,Battlefield", Zones(game, it, mine, theirs));
    }

    [Fact]
    public void Banewasp_Affliction_costs_the_controller_the_creatures_last_toughness()
    {
        var game = Start(new Do("Taken"));
        var (taken, foe) = (Mine(game, 1, 3, "Taken"), Foe(game, 5, 5));
        Give(game, taken, P1);
        Play(game, "Banewasp Affliction", "{1}{B}");
        Count(game, taken, "+1/+1", 1);
        Dies(game, foe);
        Assert.Equal("20:20", Lives(game));
        Dies(game, taken);
        Assert.Equal(("20:16", Zone.Graveyard), (Lives(game), In(game, game.Find("Banewasp Affliction").Id)));
    }

    [Fact]
    public void Shaman_of_the_Pack_counts_your_elves_with_itself()
    {
        var game = Start();
        Mine(game, type: "Elf");
        Mine(game);
        Foe(game, type: "Elf");
        Play(game, "Shaman of the Pack", "{1}{B}{G}");
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Black_Widow_mills_and_strikes_for_the_creatures_in_your_graveyard()
    {
        var game = Start();
        foreach (var card in new[] { Bear, Rock(), Bear }) Top(game, card);
        Bury(game, Bear, 4, P1);
        var it = Play(game, "Black Widow, Daring Operative", "{4}{B}");
        Assert.Equal(("3:0", 3), (Mills(game), Grave(game)));
        var foe = Foe(game);
        Fight(game, [it], (foe, it));
        Assert.Equal("20:15", Lives(game));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Graveblade_Marauder_counts_the_creature_cards_in_your_graveyard()
    {
        var game = Start();
        Bury(game, Bear, 2);
        Bury(game, Rock());
        Bury(game, Bear, 4, P1);
        var it = Play(game, "Graveblade Marauder", "{2}{B}");
        Fight(game, [it]);
        Assert.Equal("20:17", Lives(game));
        var foe = Foe(game, 1, 9);
        Turn(game, P0, Step.Untap);
        Fight(game, [it], (foe, it));
        Assert.Equal(("20:17", Zone.Graveyard), (Lives(game), In(game, foe)));
    }

    [Theory]
    [InlineData("Wound Reflection", "{5}{B}", 6)]
    [InlineData("Archfiend of Despair", "{6}{B}{B}", 0)]
    public void Wound_Reflection_and_Archfiend_of_Despair_repeat_the_life_an_opponent_lost_this_turn(string name, string mana, int gained)
    {
        var game = Start();
        Change(game, P1, -3);
        Change(game, P0, -2);
        Play(game, name, mana);
        Change(game, P1, 6);
        Change(game, P0, 1);
        Assert.Equal($"19:{17 + gained}", Lives(game));
        Begin(game, Step.End);
        Assert.Equal($"19:{14 + gained}", Lives(game));
        Turn(game, P1);
        Change(game, P1, -1);
        Begin(game, Step.End, P1);
        Assert.Equal($"19:{12 + gained}", Lives(game));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal($"19:{12 + gained}", Lives(game));
        Put(game, name);
        Change(game, P1, -1);
        Begin(game, Step.End);
        Assert.Equal($"19:{8 + gained}", Lives(game));
        if (name == "Archfiend of Despair") Assert.Equal(("6/6", true), (PT(game, game.Find(name).Id), Has(game, game.Find(name).Id, "Flying")));
    }

    [Fact]
    public void Forsaken_Wastes_drains_both_and_punishes_whoever_aims_a_spell_at_it()
    {
        var game = Start(null, new Do("Forsaken Wastes"));
        var it = Play(game, "Forsaken Wastes", "{2}{B}");
        Change(game, P0, 3);
        Change(game, P1, 3);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("19:19", Lives(game));
        var pridemage = Put(game, "Qasali Pridemage", P1);
        Pool(game, "{1}", P1);
        game.Take(Abilities(game, pridemage, P1).First(), P1);
        game.CheckStateAndTriggers();
        Assert.Equal((1, 19), (game.State.Stack.Count, Life(game, P1)));
        Settle(game);
        Assert.Equal((Zone.Graveyard, "19:19"), (In(game, it), Lives(game)));
        Put(game, "Forsaken Wastes");
        Cast(game, "Disenchant", P1);
        Assert.Equal((0, "19:14"), (On(game, "Forsaken Wastes"), Lives(game)));
    }

    [Fact]
    public void Forsaken_Wastes_is_the_one_world()
    {
        var game = Start();
        var old = Put(game, "Forsaken Wastes", P1);
        var it = Play(game, "Forsaken Wastes", "{2}{B}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, old, it));
    }

    [Fact]
    public void Nettling_Curse_bites_when_its_creature_fights_and_drives_it_on()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game, 1, 9), Foe(game, name: "Other"), Mine(game, 1, 9));
        var it = Play(game, "Nettling Curse", "{2}{B}");
        Fight(game, [mine], (foe, mine));
        Assert.Equal("20:17", Lives(game));
        Turn(game, P1);
        Assert.Equal("", Attackers(game));
        Turn(game, P1);
        Pay(game, it, "{1}{R}");
        Assert.Equal("Foe", Attackers(game));
        Assert.Equal("20:14", Lives(game));
        Turn(game, P1);
        Assert.Equal("Other", Attackers(game, other));
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Hissing_Miasma_stings_for_each_creature_that_attacks_you()
    {
        var game = Start();
        Play(game, "Hissing Miasma", "{1}{B}{B}");
        var mine = Mine(game);
        Attackers(game, mine);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1);
        Attackers(game, Foe(game), Foe(game));
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Pooling_Venom_bites_when_its_land_is_tapped_and_destroys_it()
    {
        var game = Start(new Do("Island"));
        var (land, other) = (Put(game, "Island", P1), Put(game, "Mountain", P1));
        var it = Play(game, "Pooling Venom", "{1}{B}");
        Tap(game, other);
        Assert.Equal("20:20", Lives(game));
        Tap(game, land);
        Assert.Equal("20:18", Lives(game));
        Pay(game, it, "{3}{B}");
        Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, land, other, it));
    }

    [Theory]
    [InlineData("creature")]
    [InlineData("planeswalker")]
    public void Mage_Hunters_Onslaught_destroys_and_makes_blocking_cost_life_this_turn(string what)
    {
        var game = Start(new Do("Target"));
        var target = Put(game, what == "creature" ? Creature("Target") : Thing("Target", "{3}", "Planeswalker") with { Loyalty = 4 }, P1);
        var (one, two, foe, other) = (Mine(game, 1, 9), Mine(game, 1, 9), Foe(game, 1, 9), Foe(game, 1, 9));
        Play(game, "Mage Hunters' Onslaught", "{2}{B}{B}");
        Assert.Equal(Zone.Graveyard, In(game, target));
        Fight(game, [one, two], (foe, one), (other, two));
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0, Step.Untap);
        Turn(game, P1);
        Fight(game, [foe], (one, foe));
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Carnage_Gladiator_bleeds_whoever_blocks_and_regenerates()
    {
        var game = Start();
        var it = Play(game, "Carnage Gladiator", "{2}{B}{R}");
        var (mine, foe, other) = (Mine(game, 1, 9), Foe(game, 9, 9), Foe(game, 9, 9));
        Pay(game, it, "{1}{B}{R}");
        Fight(game, [it, mine], (foe, it), (other, it));
        Assert.Equal(("20:17", Zone.Battlefield), (Lives(game), In(game, it)));
        Turn(game, P0, Step.Untap);
        Turn(game, P1);
        Fight(game, [foe], (mine, foe));
        Assert.Equal("19:17", Lives(game));
    }

    [Fact]
    public void Decomposition_rots_a_black_creature_and_its_controllers_life()
    {
        var game = Start(new Do("Black"), new Do());
        var (black, green) = (Foe(game, name: "Black", cost: "{B}"), Foe(game, name: "Green"));
        Play(game, "Decomposition", "{1}{G}");
        game.MoveToZone(green, Zone.Graveyard);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:19", 1), (Lives(game), Counters(game, black, "age")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:17", Zone.Battlefield), (Lives(game), In(game, black)));
        Dies(game, black);
        Assert.Equal("20:15", Lives(game));
        Foe(game, name: "Green");
        Assert.False(CanCast(game, Hold(game, Named("Decomposition"))[0]));
    }

    [Fact]
    public void Decompositions_creature_is_sacrificed_if_its_life_isnt_paid()
    {
        var game = Start(null, new Do(yes: false));
        var foe = Foe(game, cost: "{B}");
        Play(game, "Decomposition", "{1}{G}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:18", Zone.Graveyard), (Lives(game), In(game, foe)));
    }

    /// <summary>What a turn's untap step does about day and night, this many spells having been cast in the turn before.</summary>
    static void DayOrNight(Game game, int spells) => typeof(Game).GetMethod("DayNightAtTurnStart", Hidden).Invoke(game, [spells]);

    [Theory]
    [InlineData(false, "4/3", "20:20")]
    [InlineData(true, "5/4", "20:19")]
    public void Baneblade_Scoundrel_and_Baneclaw_Marauder_wither_their_blockers(bool night, string size, string lives)
    {
        var game = Start();
        var it = Play(game, "Baneblade Scoundrel // Baneclaw Marauder", "{3}{B}");
        Assert.Equal("4/3", PT(game, it));
        var (weak, tough, idle) = (Foe(game, 1, 1), Foe(game, 1, 9), Foe(game, 1, 1));
        if (night)
        {
            DayOrNight(game, 1);
            Assert.Equal("4/3", PT(game, it));
            DayOrNight(game, 0);
        }
        Assert.Equal(size, PT(game, it));
        Attackers(game, it);
        Blockers(game, (weak, it), (tough, it));
        Assert.Equal(("Graveyard,Battlefield", "0/8", "1/1", lives), (Zones(game, weak, tough), PT(game, tough), PT(game, idle), Lives(game)));
        Dies(game, idle);
        Assert.Equal(lives, Lives(game));
        Turn(game, P1);
        Assert.Equal("1/9", PT(game, tough));
        DayOrNight(game, 2);
        Assert.Equal("4/3", PT(game, it));
    }

    [Fact]
    public void Poisonbelly_Ogre_costs_whoever_controls_the_creature_that_enters()
    {
        var game = Start();
        Play(game, "Poisonbelly Ogre", "{4}{B}");
        Assert.Equal("20:20", Lives(game));
        Cast(game, Bear);
        Assert.Equal("19:20", Lives(game));
        Cast(game, Rock());
        Foe(game);
        Settle(game);
        Assert.Equal("19:19", Lives(game));
    }

    [Fact]
    public void Leeching_Sliver_drains_for_each_of_your_slivers_that_attacks()
    {
        var game = Start();
        var it = Play(game, "Leeching Sliver", "{1}{B}");
        Attackers(game, it, Mine(game, type: "Sliver"), Mine(game));
        Assert.Equal("20:18", Lives(game));
        Turn(game, P1);
        Attackers(game, Foe(game, type: "Sliver"));
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Silent_Skimmer_drains_the_defender_as_it_attacks()
    {
        var game = Start();
        var it = Play(game, "Silent Skimmer", "{3}{B}");
        Assert.Equal(("0/4 Colorless Creature Drone Eldrazi", true), (Looks(game, it), Has(game, it, "Flying")));
        Attackers(game, it);
        Assert.Equal("20:18", Lives(game));
        Give(game, it, P1);
        Turn(game, P1, Step.Untap);
        Attackers(game, it);
        Assert.Equal("18:18", Lives(game));
    }

    [Fact]
    public void Spiteful_Returned_drains_as_it_or_the_enchanted_creature_attacks()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Spiteful Returned", "{1}{B}");
        Attackers(game, it);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0, Step.Main1);
        game.MoveToZone(it, Zone.Exile);
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var aura = Spend(game, Named("Spiteful Returned"), "{3}{B}", "with bestow");
        Assert.Equal(("3/3", mine), (PT(game, mine), game.State.Object(aura).AttachedTo.Value));
        Attackers(game, mine, other);
        Assert.Equal("20:16", Lives(game));
        Dies(game, mine);
        Assert.Equal("1/1", PT(game, aura));
    }

    [Fact]
    public void Vedalken_Ghoul_drains_once_as_it_becomes_blocked()
    {
        var game = Start();
        var it = Play(game, "Vedalken Ghoul", "{U}{B}");
        Fight(game, [it]);
        Assert.Equal("20:19", Lives(game));
        var (foe, other) = (Foe(game), Foe(game));
        Turn(game, P0, Step.Untap);
        Attackers(game, it);
        Blockers(game, (foe, it), (other, it));
        Assert.Equal("20:15", Lives(game));
    }

    [Fact]
    public void Drossclaw_brings_a_germ_and_drains_as_its_bearer_attacks()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Drossclaw", "{1}{B}");
        var germ = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 Black Creature Germ Phyrexian", germ), (Looks(game, germ), game.State.Object(it).AttachedTo.Value));
        var mine = Mine(game);
        Attackers(game, germ, mine);
        Assert.Equal("20:19", Lives(game));
        Turn(game, P0, Step.Untap, Step.Main1);
        Pay(game, it, "{2}");
        Assert.Equal(("3/3", Zone.Battlefield), (PT(game, mine), In(game, it)));
        Assert.Empty(Tokens(game));
        Attackers(game, mine);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Elas_il_Kor_gains_for_arrivals_and_drains_for_deaths()
    {
        var game = Start();
        var it = Play(game, "Elas il-Kor, Sadistic Pilgrim", "{W}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Cast(game, Bear);
        var (mine, foe) = (game.Find("Test Bear").Id, Foe(game));
        Settle(game);
        Assert.Equal("21:20", Lives(game));
        Dies(game, foe);
        Assert.Equal("21:20", Lives(game));
        Together(game, mine, it);
        Assert.Equal("21:19", Lives(game));
    }

    [Fact]
    public void The_Meathook_Massacre_shrinks_all_by_X_then_drains_and_gives_life_for_the_dead()
    {
        var game = Start(new Do(number: 2));
        var (mine, big, foe, foe2, bigger) = (Mine(game), Mine(game, 3, 3), Foe(game), Foe(game, 1, 1), Foe(game, 5, 5));
        var it = Spend(game, Named("The Meathook Massacre"), "{2}{B}{B}");
        Assert.Equal(("Graveyard,Battlefield,Graveyard,Graveyard,Battlefield", "1/1 3/3", "22:19"), (Zones(game, mine, big, foe, foe2, bigger), PT(game, big) + " " + PT(game, bigger), Lives(game)));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, big));
        Dies(game, it);
        Dies(game, big);
        Assert.Equal("22:19", Lives(game));
    }

    [Fact]
    public void The_Meathook_Massacre_put_down_uncast_has_an_X_of_zero()
    {
        var game = Start();
        var mine = Mine(game, 1, 1);
        Enter(game, "The Meathook Massacre");
        Assert.Equal(("1/1", "20:20"), (PT(game, mine), Lives(game)));
    }

    [Fact]
    public void Poison_Tip_Archer_drains_for_any_other_creatures_death()
    {
        var game = Start();
        var it = Play(game, "Poison-Tip Archer", "{2}{B}{G}");
        Assert.True(Has(game, it, "Reach") && Has(game, it, "Deathtouch"));
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Assert.Equal("20:18", Lives(game));
        Together(game, it, Foe(game));
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Lead_Pipe_drains_as_its_bearer_dies_and_is_a_clue()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Lead Pipe", "{B}");
        Pay(game, it, "{2}", "equip {");
        Assert.Equal("4/2", PT(game, mine));
        Dies(game, other);
        Assert.Equal("20:20", Lives(game));
        Dies(game, mine);
        Assert.Equal("20:19", Lives(game));
        Pay(game, it, "{2}", "draw a card");
        Assert.Equal((1, Zone.Graveyard, true), (Hand(game), In(game, it), Named("Lead Pipe").Subtypes.Contains("Clue")));
    }

    [Fact]
    public void Vengeful_Dead_drains_for_itself_and_every_other_zombie()
    {
        var game = Start();
        var it = Play(game, "Vengeful Dead", "{3}{B}");
        Dies(game, Mine(game));
        Assert.Equal("20:20", Lives(game));
        Dies(game, Foe(game, type: "Zombie"));
        Assert.Equal("20:19", Lives(game));
        Together(game, it, Mine(game, type: "Zombie"));
        Assert.Equal("20:17", Lives(game));
    }

    [Theory]
    [InlineData("counter", "2/3", 0)]
    [InlineData("Servo", "1/2", 1)]
    public void Marionette_Apprentice_fabricates_and_drains_for_your_lost_creatures_and_artifacts(string pick, string size, int servos)
    {
        var game = Start(new Do(says: pick, yes: pick == "counter"));
        var it = Play(game, "Marionette Apprentice", "{1}{B}");
        Assert.Equal((size, servos), (PT(game, it), Tokens(game).Count));
        if (servos > 0)
        {
            Assert.Equal("1/1 Colorless Artifact Creature Servo", Looks(game, Tokens(game)[0].Id));
            Dies(game, Tokens(game)[0].Id);
        }
        Dies(game, Put(game, Rock(), P0));
        Dies(game, Mine(game));
        Assert.Equal($"20:{18 - servos}", Lives(game));
        Dies(game, Put(game, Rock(), P1));
        Dies(game, Put(game, Aurora, P0));
        game.MoveToZone(Mine(game), Zone.Exile);
        Settle(game);
        Dies(game, it);
        Assert.Equal($"20:{18 - servos}", Lives(game));
    }

    [Fact]
    public void Wicked_Visitor_drains_as_your_enchantments_go_to_the_graveyard()
    {
        var game = Start();
        Play(game, "Wicked Visitor", "{1}{B}");
        Dies(game, Put(game, Aurora, P0));
        Assert.Equal("20:19", Lives(game));
        Dies(game, Put(game, Aurora, P1));
        game.MoveToZone(Put(game, Aurora, P0), Zone.Hand);
        Settle(game);
        Dies(game, Mine(game));
        Assert.Equal("20:19", Lives(game));
        Dies(game, game.CreateCopyToken(Aurora, P0));
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Vela_the_Night_Clad_drains_as_your_creatures_leave_and_intimidates()
    {
        var game = Start();
        var it = Play(game, "Vela the Night-Clad", "{4}{U}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal("TTF", Flags(Has(game, it, "Intimidate"), Has(game, mine, "Intimidate"), Has(game, foe, "Intimidate")));
        game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        Dies(game, foe);
        Dies(game, Put(game, Rock(), P0));
        Assert.Equal("20:19", Lives(game));
        Together(game, it, Mine(game));
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Caustic_Hound_takes_four_from_each_as_it_dies()
    {
        var game = Start();
        var it = Play(game, "Caustic Hound", "{5}{B}");
        Assert.Equal("20:20", Lives(game));
        Dies(game, it);
        Assert.Equal("16:16", Lives(game));
    }

    [Fact]
    public void Blood_Toll_Harpy_takes_one_from_each()
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Blood-Toll Harpy", "{2}{B}"), "Flying"));
        Assert.Equal("19:19", Lives(game));
    }

    [Fact]
    public void Diregraf_Captain_leads_zombies_and_drains_for_those_that_fall()
    {
        var game = Start();
        var it = Play(game, "Diregraf Captain", "{1}{U}{B}");
        var (mine, bear, foe) = (Mine(game, type: "Zombie"), Mine(game), Foe(game, type: "Zombie"));
        Assert.Equal(("3/3 2/2 2/2 2/2", true), ($"{PT(game, mine)} {PT(game, bear)} {PT(game, foe)} {PT(game, it)}", Has(game, it, "Deathtouch")));
        Dies(game, bear);
        Dies(game, foe);
        Assert.Equal("20:20", Lives(game));
        Together(game, mine, it);
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Flayer_Drone_drains_for_your_other_colorless_creatures()
    {
        var game = Start();
        var it = Play(game, "Flayer Drone", "{1}{B}{R}");
        Assert.Equal(("3/1 Colorless Creature Drone Eldrazi", true, "20:20"), (Looks(game, it), Has(game, it, "FirstStrike"), Lives(game)));
        Cast(game, Bear);
        Cast(game, Rock());
        Foe(game, cost: "{3}");
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        Cast(game, Creature("Golem", cost: "{3}"));
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Geralfs_Messenger_drains_twice_with_undying()
    {
        var game = Start();
        var it = Play(game, "Geralf's Messenger", "{B}{B}{B}");
        Assert.Equal((true, "20:18"), (Tapped(game, it), Lives(game)));
        Dies(game, it);
        Assert.Equal((true, "20:16", "4/3"), (Tapped(game, it), Lives(game), PT(game, it)));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, "20:16"), (In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("P1", "20:18")]
    [InlineData("P0", "18:20")]
    public void Infectious_Host_takes_two_from_the_player_you_choose_as_it_dies(string who, string lives)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Infectious Host", "{2}{B}");
        Assert.Equal("20:20", Lives(game));
        Dies(game, it);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Ruthless_Ripper_takes_two_as_it_is_turned_up()
    {
        var game = Start(new Do("P1"));
        var it = Spend(game, Named("Ruthless Ripper"), "{3}", "face down");
        Hold(game, Creature("Blue", cost: "{U}"));
        Assert.Equal(("2/2", false, false), (PT(game, it), Has(game, it, "Deathtouch"), CanTurnUp(game, it)));
        Hold(game, Creature("Black", cost: "{B}"));
        TurnUp(game, it);
        Assert.Equal(("1/1", true, "20:18", 2), (PT(game, it), Has(game, it, "Deathtouch"), Lives(game), Hand(game)));
        Play(game, "Ruthless Ripper", "{B}");
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Smoldering_Tar_burns_a_player_each_upkeep_and_at_last_a_creature()
    {
        var game = Start(new Do("P1|Foe"));
        var foe = Foe(game, 5, 5);
        var it = Play(game, "Smoldering Tar", "{2}{B}{R}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal((4, Zone.Graveyard, "20:18"), (Damage(game, foe), In(game, it), Lives(game)));
    }

    [Fact]
    public void Tethered_Skirge_costs_you_a_life_whoever_aims_at_it()
    {
        var game = Start(new Do("Tethered Skirge"), new Do("Tethered Skirge"));
        var it = Play(game, "Tethered Skirge", "{2}{B}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, "Giant Growth");
        Assert.Equal("19:20", Lives(game));
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        Use(game, pinger, by: P1);
        Assert.Equal(("18:20", 1), (Lives(game), Damage(game, it)));
        Cast(game, "Shock", P1);
        Assert.Equal(("17:20", Zone.Battlefield, 3), (Lives(game), In(game, it), Damage(game, it)));
    }

    [Fact]
    public void Oscorp_Industries_takes_two_only_from_the_graveyard()
    {
        var game = Start();
        var it = PlayLand(game, "Oscorp Industries");
        Assert.Equal((true, "20:20", "BRU"), (Tapped(game, it), Lives(game), TapsFor(game, it)));
        Turn(game, P0, Step.Main1);
        var card = Hold(game, Named("Oscorp Industries"))[0];
        var buried = Bury(game, Named("Oscorp Industries"))[0];
        game.Discard(P0, card);
        Settle(game);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand land && land.Card == buried);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true, "18:20"), (In(game, card), Tapped(game, card), Lives(game)));
    }

    [Fact]
    public void Wretched_Anurid_costs_you_a_life_for_each_other_creature_that_enters()
    {
        var game = Start();
        Play(game, "Wretched Anurid", "{1}{B}");
        Assert.Equal("20:20", Lives(game));
        Cast(game, Bear);
        Foe(game);
        Settle(game);
        Cast(game, Rock());
        Assert.Equal("18:20", Lives(game));
    }

    [Fact]
    public void Cao_Ren_costs_three_and_rides_past_the_unmounted()
    {
        var game = Start();
        var it = Play(game, "Cao Ren, Wei Commander", "{2}{B}{B}");
        Assert.Equal("17:20", Lives(game));
        var foe = Put(game, Creature("Foe") with { Keywords = ["Flying"] }, P1);
        Fight(game, [it], (foe, it));
        Assert.Equal("17:17", Lives(game));
    }

    [Fact]
    public void Delusions_of_Mediocrity_lend_ten_life()
    {
        var game = Start();
        var it = Play(game, "Delusions of Mediocrity", "{3}{U}");
        Assert.Equal("30:20", Lives(game));
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
    }

    [Theory]
    [InlineData(true, "3/3", 19)]
    [InlineData(false, "1/1", 20)]
    public void Cloistered_Youth_may_become_an_Unholy_Fiend_that_costs_life(bool yes, string size, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Cloistered Youth // Unholy Fiend", "{1}{W}");
        Assert.Equal("1/1", PT(game, it));
        Turn(game, P1, Step.Upkeep, Step.End);
        Assert.Equal("1/1", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Begin(game, Step.End, P0);
        Assert.Equal((size, life), (PT(game, it), Life(game)));
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Ebon_Drake_costs_you_a_life_for_every_spell()
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Ebon Drake", "{2}{B}"), "Flying"));
        Assert.Equal("20:20", Lives(game));
        Cast(game, Rock());
        Cast(game, "Shock", P1);
        Assert.Equal((18, 20), (Life(game) + Damaged(game, P0), Life(game, P1) + Damaged(game, P1)));
    }

    static int Damaged(Game game, PlayerId who) => game.Log.OfType<DamageDealt>().Where(x => x.Target == TargetRef.Of(who)).Sum(x => x.Amount);

    [Fact]
    public void Ashenmoor_Liege_leads_black_and_red_and_makes_an_opponent_pay_to_aim_at_it()
    {
        var game = Start(new Do("Ashenmoor Liege"), new Do("Ashenmoor Liege"));
        var it = Play(game, "Ashenmoor Liege", "{1}{B}{R}{B}");
        ObjectId[] all = [Mine(game, cost: "{B}"), Mine(game, cost: "{R}"), Mine(game, cost: "{B}{R}"), Mine(game), Foe(game, cost: "{B}"), it];
        Assert.Equal("3/3 3/3 4/4 2/2 2/2 4/1", string.Join(" ", all.Select(x => PT(game, x))));
        Cast(game, "Giant Growth");
        Assert.Equal("20:20", Lives(game));
        Cast(game, "Giant Growth", P1);
        Assert.Equal("20:16", Lives(game));
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal("20:12", Lives(game));
    }

    [Fact]
    public void Psychic_Purge_hurts_the_opponent_who_makes_you_discard_it()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Psychic Purge", "{U}");
        Assert.Equal("20:19", Lives(game));
        var card = Hold(game, Named("Psychic Purge"))[0];
        Turn(game, P1, Step.Main1);
        Cast(game, "Mind Rot", P1);
        Assert.Equal((Zone.Graveyard, "20:14"), (In(game, card), Lives(game)));
        Turn(game, P0, Step.Main1);
        card = Hold(game, Named("Psychic Purge"))[0];
        game.Discard(P0, card);
        Settle(game);
        Assert.Equal((Zone.Graveyard, "20:14"), (In(game, card), Lives(game)));
    }

    [Fact]
    public void Psychic_Purge_minds_nothing_you_discard_to_your_own_spell()
    {
        var game = Start(new Do("P0"));
        var card = Hold(game, Named("Psychic Purge"))[0];
        Cast(game, "Mind Rot");
        Assert.Equal((Zone.Graveyard, "20:20"), (In(game, card), Lives(game)));
    }

    [Fact]
    public void Massacre_Wurm_shrinks_their_creatures_and_bleeds_them_for_the_dead()
    {
        var game = Start();
        var (mine, foe, foe2, big) = (Mine(game), Foe(game), Foe(game, 1, 1), Foe(game, 5, 5));
        var it = Play(game, "Massacre Wurm", "{3}{B}{B}{B}");
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Battlefield", "3/3", "20:16"), (Zones(game, mine, foe, foe2, big), PT(game, big), Lives(game)));
        Dies(game, mine);
        Assert.Equal("20:16", Lives(game));
        Together(game, it, big);
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Liability_costs_the_owner_of_each_nontoken_permanent_buried()
    {
        var game = Start();
        Play(game, "Liability", "{1}{B}{B}");
        Dies(game, Foe(game));
        Dies(game, Put(game, "Island", P1));
        Assert.Equal("20:18", Lives(game));
        Dies(game, game.CreateCopyToken(Bear, P1));
        Bury(game, Bear, 1, P1);
        Settle(game);
        Assert.Equal("20:18", Lives(game));
        var lent = Mine(game);
        Give(game, lent, P1);
        Dies(game, lent);
        Assert.Equal("19:18", Lives(game));
    }

    [Theory]
    [InlineData("artifact")]
    [InlineData("creature")]
    public void Numbing_Dose_holds_what_it_enchants_and_drains_its_controller(string what)
    {
        var game = Start(new Do("Target"));
        var target = Put(game, what == "artifact" ? Rock("Target") : Creature("Target"), P1);
        var other = Foe(game);
        Play(game, "Numbing Dose", "{3}{U}{U}");
        Tap(game, target);
        Tap(game, other);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal(("TF", "20:19"), (Flags(Tapped(game, target), Tapped(game, other)), Lives(game)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Mage_Hunter_bleeds_an_opponent_who_casts_or_copies_a_spell()
    {
        var game = Start(new Do("P0"), new Do("Foe"));
        Play(game, "Mage Hunter", "{3}{B}");
        Foe(game, 9, 9);
        Cast(game, "Shock");
        var lost = Life(game, P1);
        Turn(game, P1, Step.Main1);
        Cast(game, Bear, P1);
        Assert.Equal(20, lost);
        Cast(game, "Shock", P1, settle: false);
        Cast(game, "Twincast", P1);
        Assert.Equal((17, 6), (Life(game, P1), Damage(game, game.Find("Foe").Id) + 2));
    }

    [Fact]
    public void Havoc_burns_an_opponent_for_white_spells()
    {
        var game = Start();
        Play(game, "Havoc", "{1}{R}");
        Cast(game, Rock("White", "{W}"));
        Turn(game, P1, Step.Main1);
        Cast(game, Rock("Blue", "{U}"), P1);
        Assert.Equal("20:20", Lives(game));
        Cast(game, Rock("White", "{W}{U}"), P1);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Dragonlord_Kolaghan_punishes_a_second_copy_and_hastens_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Dragonlord Kolaghan", "{4}{B}{R}");
        var (mine, foe) = (Cast(game, Bear), Foe(game));
        Assert.Equal("TTTF", Flags(Has(game, it, "Haste"), Has(game, it, "Flying"), Has(game, mine, "Haste"), Has(game, foe, "Haste")));
        Bury(game, Creature("Mine"));
        Cast(game, Creature("Mine"));
        Turn(game, P1, Step.Main1);
        Bury(game, Creature("Twice"));
        Bury(game, Rock("Thing"), 1, P1);
        Cast(game, Creature("Twice"), P1);
        Cast(game, Rock("Thing"), P1);
        Assert.Equal("20:20", Lives(game));
        Bury(game, Creature("Twice"), 1, P1);
        Cast(game, Creature("Twice"), P1);
        Assert.Equal("20:10", Lives(game));
        var walker = Thing("Walker", "{1}", "Planeswalker") with { Loyalty = 3 };
        Change(game, P1, 10);
        Bury(game, walker, 1, P1);
        Cast(game, walker, P1);
        Assert.Equal("20:10", Lives(game));
    }

    [Fact]
    public void Liesa_takes_two_from_whoever_casts_a_spell()
    {
        var game = Start();
        var it = Play(game, "Liesa, Shroud of Dusk", "{2}{W}{W}{B}");
        Assert.Equal(("20:20", true, true), (Lives(game), Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        Cast(game, Rock());
        Assert.Equal("18:20", Lives(game));
        Cast(game, "Opt", P1);
        Assert.Equal("18:18", Lives(game));
    }

    [Fact]
    public void Mai_takes_two_from_whoever_casts_a_noncreature_spell()
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Mai, Scornful Striker", "{1}{B}"), "FirstStrike"));
        Cast(game, Thing("Golem", "{2}", "Artifact", "Creature"));
        Assert.Equal("20:20", Lives(game));
        Cast(game, Rock());
        Cast(game, "Opt", P1);
        Assert.Equal("18:18", Lives(game));
    }

    [Fact]
    public void Curse_of_Wizardry_bites_whoever_casts_the_chosen_color()
    {
        var game = Start(new Do(says: "Blue"));
        Play(game, "Curse of Wizardry", "{2}{B}{B}");
        Cast(game, Bear);
        Assert.Equal("20:20", Lives(game));
        Cast(game, Rock("Blue", "{U}{G}"));
        Cast(game, "Opt", P1);
        Assert.Equal("19:19", Lives(game));
    }

    [Fact]
    public void Bishop_of_the_Bloodstained_counts_your_vampires()
    {
        var game = Start();
        Mine(game, type: "Vampire");
        Mine(game);
        Foe(game, type: "Vampire");
        Play(game, "Bishop of the Bloodstained", "{3}{B}{B}");
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Emissary_of_Despair_counts_the_artifacts_of_whom_it_hits()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Put(game, Rock(), P1);
        Put(game, Rock(), P0);
        Foe(game);
        var it = Play(game, "Emissary of Despair", "{1}{B}{B}");
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("20:19", Lives(game));
        Fight(game, [it]);
        Assert.Equal(("20:14", true), (Lives(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Embalmed_Brawler_is_amplified_by_zombies_and_costs_you_to_fight()
    {
        var game = Start();
        Hold(game, Creature("Zombie", type: "Zombie"), 2);
        Hold(game, Bear);
        var it = Play(game, "Embalmed Brawler", "{2}{B}");
        Assert.Equal((2, "4/4"), (Counters(game, it), PT(game, it)));
        Attackers(game, it);
        Assert.Equal("18:20", Lives(game));
        Turn(game, P0, Step.Untap);
        Turn(game, P1);
        var foe = Foe(game);
        Attackers(game, foe);
        Blockers(game, (it, foe));
        Assert.Equal("16:20", Lives(game));
    }

    [Fact]
    public void Phyrexian_Etchings_draw_for_their_age_and_cost_twice_that_at_the_end()
    {
        var game = Start(new Do(no: "upkeep"));
        var it = Play(game, "Phyrexian Etchings", "{B}{B}{B}");
        Begin(game, Step.End);
        Assert.Equal(0, Hand(game));
        Count(game, it, "age", 2);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.End);
        Assert.Equal(2, Hand(game));
        Dies(game, it);
        Assert.Equal("16:20", Lives(game));
    }

    [Theory]
    [InlineData(2, "20:20", Zone.Battlefield, 2)]
    [InlineData(1, "16:20", Zone.Graveyard, 0)]
    public void Phyrexian_Etchings_have_a_black_upkeep_for_each_age(int swamps, string lives, Zone zone, int drawn)
    {
        var game = Start();
        var it = Play(game, "Phyrexian Etchings", "{B}{B}{B}");
        Count(game, it, "age", 1);
        for (var i = 0; i < swamps; i++) Put(game, "Swamp");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lives, zone), (Lives(game), In(game, it)));
        Begin(game, Step.End);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Rug_of_Smothering_costs_a_player_more_with_each_spell_of_the_turn()
    {
        var game = Start();
        Cast(game, "Opt", P1);
        Assert.True(Has(game, Play(game, "Rug of Smothering", "{3}"), "Flying"));
        Assert.Equal("20:20", Lives(game));
        Cast(game, Rock());
        Assert.Equal("18:20", Lives(game));
        Cast(game, "Opt", P1);
        Assert.Equal("18:18", Lives(game));
        Cast(game, Rock());
        Assert.Equal("15:18", Lives(game));
        Turn(game, P1, Step.Main1);
        Cast(game, Rock(), P1);
        Assert.Equal("15:17", Lives(game));
    }

    [Fact]
    public void Guiltfeeder_drains_for_the_defenders_graveyard_when_unblocked()
    {
        var game = Start();
        Bury(game, Rock(), 5, P1);
        Bury(game, Rock(), 2);
        var it = Play(game, "Guiltfeeder", "{3}{B}{B}");
        Assert.True(Has(game, it, "Fear"));
        Fight(game, [it]);
        Assert.Equal("20:15", Lives(game));
        var foe = Foe(game, 0, 1, cost: "{B}");
        Turn(game, P0, Step.Untap);
        Fight(game, [it], (foe, it));
        Assert.Equal("20:15", Lives(game));
    }

    [Fact]
    public void Demonic_Lore_draws_three_and_costs_two_a_card()
    {
        var game = Start();
        Play(game, "Demonic Lore", "{2}{B}");
        Assert.Equal(3, Hand(game));
        Hold(game, Rock(), 2, P1);
        Begin(game, Step.End, P1);
        Assert.Equal("20:20", Lives(game));
        Begin(game, Step.End);
        Assert.Equal("14:20", Lives(game));
    }

    [Fact]
    public void Dire_Fleet_Ravager_takes_a_third_from_each()
    {
        var game = Start();
        Change(game, P1, -7);
        var it = Play(game, "Dire Fleet Ravager", "{3}{B}{B}");
        Assert.Equal(("13:8", true, true), (Lives(game), Has(game, it, "Menace"), Has(game, it, "Deathtouch")));
    }

    [Fact]
    public void Quietus_Spike_halves_whom_its_bearer_hits()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, 3, 3), Foe(game, 1, 9));
        var it = Play(game, "Quietus Spike", "{3}");
        Pay(game, it, "{3}");
        Assert.True(Has(game, mine, "Deathtouch"));
        Fight(game, [mine]);
        Assert.Equal("20:8", Lives(game));
        Turn(game, P0, Step.Untap);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(("20:8", Zone.Graveyard), (Lives(game), In(game, foe)));
    }

    [Fact]
    public void Havoc_Festival_halves_each_player_in_their_upkeep_and_no_one_gains_life()
    {
        var game = Start();
        Play(game, "Havoc Festival", "{4}{B}{R}");
        Change(game, P0, 5);
        Change(game, P1, -5);
        Change(game, P1, 5);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:7", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("10:7", Lives(game));
    }

    [Fact]
    public void Ebonblade_Reaper_halves_you_then_them()
    {
        var game = Start();
        var it = Spend(game, Named("Ebonblade Reaper"), "{3}", "face down");
        TurnUp(game, it, "{3}{B}{B}");
        Assert.Equal("1/1", PT(game, it));
        Change(game, P0, -5);
        Attackers(game, it);
        Assert.Equal("7:20", Lives(game));
        Blockers(game);
        Combat(game, Step.CombatDamage, []);
        Assert.Equal("7:9", Lives(game));
        Assert.Equal("1/1", PT(game, Play2(game, "Ebonblade Reaper", "{2}{B}")));
    }

    static ObjectId Play2(Game game, string name, string mana)
    {
        Turn(game, P0, Step.Main1);
        return Play(game, name, mana);
    }

    [Fact]
    public void Flayed_Nim_flays_the_controller_of_the_creature_it_hurts()
    {
        var game = Start();
        var it = Play(game, "Flayed Nim", "{3}{B}");
        var foe = Foe(game, 3, 1);
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{2}{B}");
        Fight(game, [it], (foe, it));
        Assert.Equal(("20:17", "Battlefield,Graveyard"), (Lives(game), Zones(game, it, foe)));
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Assert.Equal("20:14", Lives(game));
        Hit(game, it, Foe(game, 1, 9), 2);
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Visions_of_Brutality_keep_a_creature_from_blocking_and_turn_its_damage_on_its_controller()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, 3, 3), Mine(game, 1, 9));
        var it = Play(game, "Visions of Brutality", "{1}{B}");
        Assert.Equal("Colorless Enchantment Aura", Looks(game, it));
        Attackers(game, mine);
        Assert.Equal("", Blockers(game, (foe, mine)));
        Hit(game, foe, mine, 2);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal("17:15", Lives(game));
    }

    [Fact]
    public void Ragged_Veins_turn_a_creatures_wounds_on_its_controller()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game, 3, 9), Foe(game, name: "Other"), Mine(game, 4, 4));
        Turn(game, P1, Step.Upkeep);
        Play(game, "Ragged Veins", "{1}{B}");
        Hit(game, mine, other, 1);
        Assert.Equal("20:20", Lives(game));
        Hit(game, mine, foe, 2);
        Assert.Equal("20:18", Lives(game));
        Fight(game, [foe], (mine, foe));
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Emberwilde_Caliph_must_attack_and_costs_you_what_it_deals()
    {
        var game = Start();
        var it = Play(game, "Emberwilde Caliph", "{2}{U}{R}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        Assert.Equal("Emberwilde Caliph", Attackers(game));
        Blockers(game);
        Combat(game, Step.CombatDamage, []);
        Assert.Equal("16:16", Lives(game));
        Hit(game, it, Foe(game, 1, 9), 3);
        Assert.Equal("13:16", Lives(game));
    }

    [Fact]
    public void Filthy_Cur_costs_you_the_damage_dealt_to_it()
    {
        var game = Start();
        var it = Play(game, "Filthy Cur", "{1}{B}");
        Hit(game, it, it, 1);
        Assert.Equal("19:20", Lives(game));
        var foe = Foe(game, 5, 5);
        Fight(game, [it], (foe, it));
        Assert.Equal(("14:20", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    static void AttackThing(Game game, ObjectId attacker, ObjectId thing)
    {
        var player = game.State.Object(attacker).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(thing))));
        Settle(game);
    }

    [Fact]
    public void Riddlekeeper_mills_for_each_attack_on_you_or_your_planeswalker()
    {
        var game = Start();
        Play(game, "Riddlekeeper", "{2}{U}");
        Attackers(game, Mine(game));
        Assert.Equal("0:0", Mills(game));
        Turn(game, P1);
        Attackers(game, Foe(game), Foe(game));
        Assert.Equal("0:4", Mills(game));
        Turn(game, P1);
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker") with { Loyalty = 4 }, P0);
        AttackThing(game, Foe(game), walker);
        Assert.Equal("0:6", Mills(game));
    }

    [Fact]
    public void Chronic_Flooding_mills_three_as_its_land_is_tapped()
    {
        var game = Start(new Do("Island"));
        var (land, other) = (Put(game, "Island", P1), Put(game, "Mountain", P1));
        Play(game, "Chronic Flooding", "{1}{U}");
        Tap(game, other);
        Assert.Equal("0:0", Mills(game));
        Tap(game, land);
        Assert.Equal("0:3", Mills(game));
    }

    [Fact]
    public void Mesmeric_Orb_mills_for_each_permanent_untapped()
    {
        var game = Start();
        Play(game, "Mesmeric Orb", "{2}");
        ObjectId[] all = [Foe(game), Put(game, "Island", P1), Mine(game)];
        Foe(game);
        foreach (var one in all) Tap(game, one);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal("0:2", Mills(game));
        game.Emit(new Untapped(all[2]));
        Settle(game);
        Assert.Equal("1:2", Mills(game));
    }

    [Fact]
    public void Flint_Golem_mills_the_defender_once_as_it_becomes_blocked()
    {
        var game = Start();
        var it = Play(game, "Flint Golem", "{4}");
        var (foe, other) = (Foe(game), Foe(game));
        Attackers(game, it);
        Assert.Equal("0:0", Mills(game));
        Blockers(game, (foe, it), (other, it));
        Assert.Equal("0:3", Mills(game));
    }

    [Fact]
    public void Psychic_Corrosion_mills_two_for_each_card_you_draw()
    {
        var game = Start();
        Play(game, "Psychic Corrosion", "{2}{U}");
        Cast(game, "Divination");
        Assert.Equal("0:4", Mills(game));
        game.Draw(P1, 1);
        Settle(game);
        Assert.Equal("0:4", Mills(game));
    }

    [Fact]
    public void Altar_of_the_Brood_mills_for_each_other_permanent_of_yours()
    {
        var game = Start();
        Play(game, "Altar of the Brood", "{1}");
        Assert.Equal("0:0", Mills(game));
        Cast(game, Bear);
        PlayLand(game, "Island");
        game.CreateCopyToken(Bear, P0);
        Settle(game);
        Assert.Equal("0:3", Mills(game));
        Foe(game);
        Settle(game);
        Assert.Equal("0:3", Mills(game));
    }

    [Fact]
    public void Thieves_Guild_Enforcer_mills_for_rogues_and_grows_at_eight()
    {
        var game = Start();
        Turn(game, P1, Step.Upkeep);
        var it = Play(game, "Thieves' Guild Enforcer", "{B}");
        Assert.Equal(("0:2", "1/1"), (Mills(game), PT(game, it)));
        Mine(game);
        Foe(game, type: "Rogue");
        Settle(game);
        Assert.Equal("0:2", Mills(game));
        Mine(game, type: "Rogue");
        Settle(game);
        Bury(game, Bear, 3, P1);
        Bury(game, Bear, 9);
        Assert.Equal(("0:4", 7, "1/1", false), (Mills(game), Grave(game, P1), PT(game, it), Has(game, it, "Deathtouch")));
        Bury(game, Bear, 1, P1);
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "Deathtouch")));
    }

    [Fact]
    public void Fractured_Sanity_mills_fourteen_or_four_when_cycled()
    {
        var game = Start();
        Play(game, "Fractured Sanity", "{U}{U}{U}");
        Assert.Equal("0:14", Mills(game));
        Cycle(game, "Fractured Sanity", "{1}{U}");
        Assert.Equal(("0:18", 1), (Mills(game), Hand(game)));
    }

    [Fact]
    public void Mystic_Redaction_scries_and_mills_for_your_discards()
    {
        var game = Start();
        Play(game, "Mystic Redaction", "{2}{U}");
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(game.Log.OfType<Scryed>());
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((P0, 1), (Assert.Single(game.Log.OfType<Scryed>()).Player, game.Log.OfType<Scryed>().Sum(x => x.Top.Count + x.Bottom.Count)));
        game.Discard(P0, Hold(game, Bear)[0]);
        Settle(game);
        game.Discard(P1, Hold(game, Bear, 1, P1)[0]);
        Settle(game);
        Assert.Equal("0:2", Mills(game));
    }

    [Fact]
    public void Tenured_Oilcaster_mills_both_as_it_fights_and_grows_at_eight()
    {
        var game = Start();
        var it = Play(game, "Tenured Oilcaster", "{3}{B}");
        Bury(game, Bear, 6, P1);
        Bury(game, Bear, 9);
        Assert.Equal(("2/4", true), (PT(game, it), Has(game, it, "Menace")));
        Attackers(game, it);
        Assert.Equal(("1:1", "2/4"), (Mills(game), PT(game, it)));
        Turn(game, P0, Step.Untap);
        Turn(game, P1);
        var foe = Foe(game);
        Attackers(game, foe);
        Blockers(game, (it, foe));
        Assert.Equal(("2:2", "5/4"), (Mills(game), PT(game, it)));
    }

    [Fact]
    public void Komas_Faithful_mills_three_from_each_as_it_dies()
    {
        var game = Start();
        var it = Play(game, "Koma's Faithful", "{2}{B}");
        Assert.Equal((true, "0:0"), (Has(game, it, "Lifelink"), Mills(game)));
        Dies(game, it);
        Assert.Equal("3:3", Mills(game));
    }

    [Fact]
    public void Mindwrack_Harpy_mills_three_from_each_at_your_combat()
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Mindwrack Harpy", "{3}{B}"), "Flying"));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal("3:3", Mills(game));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("3:3", Mills(game));
    }

    [Fact]
    public void Teferis_Tutelage_loots_once_and_mills_for_each_draw()
    {
        var game = Start();
        Play(game, "Teferi's Tutelage", "{2}{U}");
        Assert.Equal((0, 1, "0:2"), (Hand(game), Grave(game), Mills(game)));
        Cast(game, "Divination");
        Assert.Equal("0:6", Mills(game));
        game.Draw(P1, 1);
        Settle(game);
        Assert.Equal("0:6", Mills(game));
    }

    [Fact]
    public void Nimana_Skydancer_mills_two()
    {
        var game = Start();
        Turn(game, P1, Step.Upkeep);
        Assert.True(Has(game, Play(game, "Nimana Skydancer", "{2}{B}"), "Flying"));
        Assert.Equal("0:2", Mills(game));
    }

    [Theory]
    [InlineData("P1", "0:4")]
    [InlineData("P0", "4:0")]
    public void Restless_Reef_becomes_a_shark_that_mills_four_as_it_attacks(string who, string mills)
    {
        var game = Start(new Do(who));
        var it = PlayLand(game, "Restless Reef");
        Assert.Equal((true, "BU"), (Tapped(game, it), TapsFor(game, it)));
        Tap(game, it);
        Turn(game, P0);
        Pay(game, it, "{2}{U}{B}");
        game.Emit(new Untapped(it));
        Assert.Equal(("4/4 Blue Black Creature Land Shark", true), (Looks(game, it), Has(game, it, "Deathtouch")));
        Attackers(game, it);
        Assert.Equal(mills, Mills(game));
        Turn(game, P1);
        Assert.False(Now(game, it).IsCreature);
    }

    [Theory]
    [InlineData("P1", "0:4")]
    [InlineData("P0", "4:0")]
    public void Mindscour_Dragon_mills_four_from_a_player_as_it_connects(string who, string mills)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Mindscour Dragon", "{4}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("0:0", Mills(game));
        Foe(game);
        Fight(game, [it]);
        Assert.Equal((mills, "20:15"), (Mills(game), Lives(game)));
    }

    [Theory]
    [InlineData("P1", "0:5")]
    [InlineData("P0", "5:0")]
    public void Mindeye_Drake_mills_five_from_a_player_as_it_dies(string who, string mills)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Mindeye Drake", "{4}{U}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, it);
        Assert.Equal(mills, Mills(game));
    }

    [Fact]
    public void Selhoff_Occultist_mills_a_player_for_every_death()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Selhoff Occultist", "{2}{U}");
        Dies(game, Put(game, Rock(), P0));
        Assert.Equal("0:0", Mills(game));
        Dies(game, Foe(game));
        Assert.Equal("0:1", Mills(game));
        Together(game, it, Mine(game));
        Assert.Equal("0:3", Mills(game));
    }

    [Fact]
    public void Sages_Row_Denizen_mills_a_player_for_your_other_blue_creatures()
    {
        var game = Start(new Do("P1"));
        Play(game, "Sage's Row Denizen", "{2}{U}");
        Cast(game, Bear);
        Cast(game, Rock("Blue", "{U}"));
        Foe(game, cost: "{U}");
        Settle(game);
        Assert.Equal("0:0", Mills(game));
        Cast(game, Creature("Blue", cost: "{U}{G}"));
        Assert.Equal("0:2", Mills(game));
    }

    [Theory]
    [InlineData("artifact", "0:2")]
    [InlineData("legend", "0:2")]
    [InlineData("History of Benalia", "0:2")]
    [InlineData("bear", "0:0")]
    [InlineData("theirs", "0:0")]
    public void Diligent_Excavator_mills_a_player_for_historic_spells(string spell, string mills)
    {
        var game = Start(new Do("P1"));
        Play(game, "Diligent Excavator", "{1}{U}");
        if (spell == "theirs") Turn(game, P1, Step.Main1);
        Cast(game, spell switch { "artifact" or "theirs" => Rock(), "legend" => Bear with { Supertypes = ["Legendary"] }, "bear" => Bear, _ => Named(spell) }, spell == "theirs" ? P1 : P0, settle: false);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 1) ResolveTop(game);
        Assert.Equal(mills, Mills(game));
    }

    [Fact]
    public void Festerleech_mills_you_as_it_connects_and_swells_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Festerleech", "{B}");
        Pay(game, it, "{1}{B}");
        Assert.Equal(("3/3", false), (PT(game, it), Offered(game, it, "{1}{B}")));
        Fight(game, [it]);
        Assert.Equal(("2:0", "20:17"), (Mills(game), Lives(game)));
        Turn(game, P1);
        Assert.Equal(("1/1", true), (PT(game, it), Offered(game, it, "{1}{B}")));
    }

    [Fact]
    public void Crow_of_Dark_Tidings_mills_you_as_it_comes_and_goes()
    {
        var game = Start();
        var it = Play(game, "Crow of Dark Tidings", "{2}{B}");
        Assert.Equal(("2:0", true), (Mills(game), Has(game, it, "Flying")));
        Dies(game, it);
        Assert.Equal("4:0", Mills(game));
    }

    [Theory]
    [InlineData("P1", "3/3", "4/4", "0:1")]
    [InlineData("P0", "1/1", "3/3", "1:0")]
    public void Sewer_Nemesis_feeds_on_the_graveyard_of_the_player_it_chose(string who, string first, string then, string mills)
    {
        var game = Start(new Do(who, says: who == "P0" ? "A" : "B"));
        Bury(game, Rock(), 3, P1);
        Bury(game, Rock());
        var it = Play(game, "Sewer Nemesis", "{3}{B}");
        Assert.Equal(first, PT(game, it));
        Cast(game, "Opt");
        Assert.Equal((who == "P0" ? then : first, who == "P0" ? "1:0" : "0:0"), (PT(game, it), Mills(game)));
        if (who == "P0") return;
        Turn(game, P1, Step.Main1);
        Cast(game, Bear, P1);
        Assert.Equal((then, mills), (PT(game, it), Mills(game)));
    }

    [Fact]
    public void Reef_Pirates_mill_an_opponent_a_card_for_any_damage()
    {
        var game = Start();
        var it = Play(game, "Reef Pirates", "{1}{U}{U}");
        Fight(game, [it]);
        Hit(game, it, P1, 3, combat: false);
        Assert.Equal("0:2", Mills(game));
        Hit(game, it, P0, 1);
        Hit(game, it, Foe(game), 1);
        Assert.Equal("0:2", Mills(game));
    }

    [Fact]
    public void Worry_Beads_mill_each_player_in_their_upkeep()
    {
        var game = Start();
        Play(game, "Worry Beads", "{3}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("0:1", Mills(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("1:1", Mills(game));
    }

    [Fact]
    public void Memory_Erosion_mills_the_opponent_who_casts()
    {
        var game = Start();
        Play(game, "Memory Erosion", "{1}{U}{U}");
        Cast(game, Rock());
        Assert.Equal("0:0", Mills(game));
        Cast(game, "Opt", P1);
        Assert.Equal("0:2", Mills(game));
    }

    [Theory]
    [InlineData("P1", "0:20")]
    [InlineData("P0", "20:0")]
    public void Fleet_Swallower_mills_half_a_library_rounded_up(string who, string mills)
    {
        var game = Start(new Do(who));
        game.MoveToZone(game.P0().Library[0], Zone.Exile);
        game.MoveToZone(game.P1().Library[0], Zone.Exile);
        var it = Play(game, "Fleet Swallower", "{5}{U}{U}");
        Attackers(game, it);
        Assert.Equal((mills, 39 + 19), (Mills(game), Library(game) + Library(game, P1)));
    }

    [Fact]
    public void Towering_Wave_Mystic_mills_a_player_as_many_as_the_damage()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Towering-Wave Mystic", "{1}{U}");
        Fight(game, [it]);
        Assert.Equal("0:2", Mills(game));
        Hit(game, it, Foe(game, 1, 9), 3);
        Assert.Equal("0:5", Mills(game));
    }

    [Fact]
    public void Crosstown_Courier_mills_as_many_as_its_combat_damage()
    {
        var game = Start();
        var it = Play(game, "Crosstown Courier", "{1}{U}");
        Count(game, it, "+1/+1", 1);
        Fight(game, [it]);
        Assert.Equal("0:3", Mills(game));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("0:3", Mills(game));
    }

    [Fact]
    public void Mindcrank_mills_an_opponent_as_many_as_the_life_lost()
    {
        var game = Start();
        Play(game, "Mindcrank", "{2}");
        Fight(game, [Mine(game, 3, 3)]);
        Assert.Equal("0:3", Mills(game));
        Change(game, P1, -2);
        Change(game, P1, 2);
        Change(game, P0, -2);
        Assert.Equal("0:5", Mills(game));
    }

    [Fact]
    public void Afiya_Grove_hands_out_its_counters_and_is_sacrificed_empty()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Afiya Grove", "{1}{G}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(3, Counters(game, it));
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(3, Counters(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 1, 0), (Counters(game, it), Counters(game, mine), Counters(game, foe)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 2, Zone.Battlefield), (Counters(game, it), Counters(game, mine), In(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, Zone.Graveyard), (Counters(game, mine), In(game, it)));
    }

    [Fact]
    public void Spike_Cannibal_eats_the_counters_of_all_creatures()
    {
        var game = Start();
        var (mine, foe, hollow, rock) = (Mine(game), Foe(game), Foe(game, 0, 0), Put(game, Rock(), P1));
        game.Emit(new CountersChanged(hollow, "+1/+1", 1));
        foreach (var (one, count) in new[] { (mine, 1), (foe, 2), (rock, 3) }) Count(game, one, "+1/+1", count);
        var it = Play(game, "Spike Cannibal", "{1}{B}{B}");
        Assert.Equal(("5/5", 0, 0, 3, Zone.Graveyard), (PT(game, it), Counters(game, mine), Counters(game, foe), Counters(game, rock), In(game, hollow)));
    }

    [Fact]
    public void Avalanche_Tusker_makes_a_creature_block_it()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Avalanche Tusker", "{2}{G}{U}{R}");
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Attackers(game, it, mine);
        Assert.Equal("Foe", Blockers(game, (foe, mine)));
        Assert.Equal(it, game.State.Object(foe).Blocking);
        Assert.Null(game.State.Object(other).Blocking);
    }

    [Fact]
    public void Avalanche_Tusker_leaves_a_creature_that_cant_block_it_alone()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Avalanche Tusker", "{2}{G}{U}{R}");
        var foe = Foe(game);
        Tap(game, foe);
        Attackers(game, it);
        Assert.Equal("", Blockers(game));
    }

    [Theory]
    [InlineData(false, "Foe")]
    [InlineData(true, "")]
    public void Impetuous_Devils_may_make_a_creature_block_and_are_sacrificed(bool none, string blocks)
    {
        var game = Start(new Do(none ? "nobody" : "Foe", few: true));
        var it = Play(game, "Impetuous Devils", "{2}{R}{R}");
        Assert.True(Has(game, it, "Trample") && Has(game, it, "Haste"));
        var foe = Foe(game, 0, 9);
        Attackers(game, it);
        Assert.Equal(blocks, Blockers(game));
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(2, "2/2", 0)]
    [InlineData(5, "5/5", 1)]
    public void Ravener_enters_with_X_counters_and_sends_a_creature_to_attack(int x, string size, int drawn)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Spend(game, Named("Ravener"), $"{{{x}}}{{G}}{{U}}");
        Assert.Equal((size, drawn), (PT(game, it), Hand(game)));
        Assert.Equal("Mine", Attackers(game));
        Assert.False(Tapped(game, other));
        Turn(game, P1, Step.Upkeep);
        Assert.True(CanCast(game, Hold(game, Named("Ravener"))[0]));
        Turn(game, P0, Step.Untap);
        Assert.Equal("", Attackers(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Culvert_Ambusher_makes_a_creature_block_as_it_enters_or_is_turned_up(bool disguised)
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        ObjectId it;
        if (disguised)
        {
            it = Spend(game, Named("Culvert Ambusher"), "{3}", "face down");
            Assert.Equal(("2/2", true), (PT(game, it), Now(game, it).Keywords.Contains("Ward")));
            TurnUp(game, it, "{4}{G}");
        }
        else it = Play(game, "Culvert Ambusher", "{3}{G}{G}");
        Assert.Equal("4/5", PT(game, it));
        Attackers(game, mine);
        Assert.Equal("Foe", Blockers(game));
        Assert.Null(game.State.Object(other).Blocking);
        Turn(game, P0, Step.Untap);
        Attackers(game, mine);
        Assert.Equal("", Blockers(game));
    }

    [Theory]
    [InlineData("Brood Sliver", "{4}{G}", true)]
    [InlineData("Brood Sliver", "{4}{G}", false)]
    [InlineData("Synapse Sliver", "{4}{U}", true)]
    [InlineData("Synapse Sliver", "{4}{U}", false)]
    public void Brood_Sliver_and_Synapse_Sliver_reward_whoever_controls_the_sliver_that_connects(string name, string mana, bool yes)
    {
        var game = Start(new Do(yes: yes), new Do(yes: yes));
        var it = Play(game, name, mana);
        string Got(PlayerId who) => name == "Brood Sliver" ? string.Join(",", Tokens(game, who).Select(x => Looks(game, x.Id))) : string.Concat(Enumerable.Repeat("1/1 Colorless Creature Sliver", Hand(game, who)));
        Hit(game, it, P1, 1, combat: false);
        Fight(game, [Mine(game)]);
        Assert.Equal("", Got(P0));
        Fight(game, [it]);
        Assert.Equal((yes ? "1/1 Colorless Creature Sliver" : "", ""), (Got(P0), Got(P1)));
        Turn(game, P1);
        Fight(game, [Foe(game, type: "Sliver")]);
        Assert.Equal(yes ? "1/1 Colorless Creature Sliver" : "", Got(P1));
        Assert.Equal(yes ? "1/1 Colorless Creature Sliver" : "", Got(P0));
    }

    [Fact]
    public void Pandemonium_lets_whoever_controls_the_arrival_have_it_deal_damage()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Pandemonium", "{3}{R}");
        Cast(game, Creature("Mine", 3, 1));
        Assert.Equal("20:17", Lives(game));
        Turn(game, P1, Step.Main1);
        Cast(game, Creature("Foe", 4, 1), P1);
        Assert.Equal("16:17", Lives(game));
        Cast(game, Rock(), P1);
        Assert.Equal("16:17", Lives(game));
    }

    [Theory]
    [InlineData(true, false, "20:20")]
    [InlineData(false, true, "16:20")]
    public void Pandemonium_asks_the_controller_of_the_creature(bool mine, bool theirs, string lives)
    {
        var game = Start(new Do(yes: mine), new Do("P0", yes: theirs));
        Put(game, "Pandemonium");
        Turn(game, P1, Step.Main1);
        var big = Cast(game, Creature("Foe", 4, 1), P1, settle: false);
        ResolveTop(game);
        Assert.NotEmpty(game.State.Stack);
        game.MoveToZone(big, Zone.Graveyard);
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Edric_draws_for_whoever_hits_your_opponent()
    {
        var game = Start();
        Play(game, "Edric, Spymaster of Trest", "{1}{G}{U}");
        var mine = Mine(game);
        Fight(game, [mine, Mine(game)]);
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
        Hit(game, mine, P1, 1, combat: false);
        Turn(game, P1);
        Fight(game, [Foe(game)]);
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
        game = Start(new Do(yes: false));
        Put(game, "Edric, Spymaster of Trest");
        Fight(game, [Mine(game)]);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard")]
    [InlineData(false, "Battlefield,Battlefield")]
    public void Death_Match_lets_the_arrivals_controller_shrink_a_creature(bool yes, string zones)
    {
        var game = Start(new Do("Foe", yes: yes), new Do("Mine", yes: yes));
        Play(game, "Death Match", "{3}{B}");
        var foe = Foe(game, 3, 3);
        var mine = Cast(game, Creature("Mine", 4, 4));
        Assert.Equal(zones, Zones(game, mine, foe));
        Turn(game, P1, Step.Main1);
        Cast(game, Creature("Late", 1, 4), P1);
        Assert.Equal(yes ? "1/1" : "4/4", PT(game, mine));
        Turn(game, P0);
        Assert.Equal("4/4", PT(game, mine));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Harbor_Guardian_lets_the_defender_draw(bool yes, int drawn)
    {
        var game = Start(null, new Do(yes: yes));
        var it = Play(game, "Harbor Guardian", "{2}{W}{U}");
        Assert.True(Has(game, it, "Reach"));
        Attackers(game, it);
        Assert.Equal((0, drawn), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Hand,Hand")]
    [InlineData(false, "Hand,Hand,Hand")]
    public void Iwamori_lets_the_opponent_bring_a_legend(bool yes, string zones)
    {
        var game = Start(null, new Do("Test Bear|Legend", yes: yes, few: !yes));
        var legend = Bear with { Name = "Legend", Supertypes = ["Legendary"] };
        ObjectId[] all = [Hold(game, legend, 1, P1)[0], Hold(game, Bear, 1, P1)[0], Hold(game, legend)[0]];
        var it = Play(game, "Iwamori of the Open Fist", "{2}{G}{G}");
        Assert.Equal((zones, true), (Zones(game, all), Has(game, it, "Trample")));
        if (yes) Assert.Equal(P1, game.State.Object(all[0]).Controller);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    [InlineData(0)]
    public void Indentured_Djinn_lets_the_other_draw_up_to_three(int number)
    {
        var game = Start(null, new Do(number: number, yes: number > 0));
        Assert.True(Has(game, Play(game, "Indentured Djinn", "{1}{U}{U}"), "Flying"));
        Assert.Equal((0, number), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard,Graveyard")]
    [InlineData(false, "Graveyard,Graveyard,Graveyard")]
    public void Enslaved_Horror_lets_the_other_raise_a_creature(bool yes, string zones)
    {
        var game = Start(null, new Do("Rock|Test Bear", yes: yes, few: !yes));
        ObjectId[] all = [Bury(game, Bear, 1, P1)[0], Bury(game, Rock(), 1, P1)[0], Bury(game, Bear)[0]];
        Play(game, "Enslaved Horror", "{3}{B}");
        Assert.Equal(zones, Zones(game, all));
        if (yes) Assert.Equal(P1, game.State.Object(all[0]).Controller);
    }

    [Theory]
    [InlineData(true, true, "P0,P1")]
    [InlineData(false, true, "P1")]
    [InlineData(true, false, "P0")]
    public void Eager_Construct_lets_each_player_scry(bool mine, bool theirs, string who)
    {
        var game = Start(new Do(yes: mine), new Do(yes: theirs));
        Play(game, "Eager Construct", "{2}");
        Assert.Equal(who, string.Join(",", game.Log.OfType<Scryed>().Select(x => "P" + x.Player.Value).Order()));
    }

    [Theory]
    [InlineData(true, true, "7:7", "2:1")]
    [InlineData(false, true, "2:7", "0:1")]
    [InlineData(true, false, "7:1", "2:0")]
    public void Ruin_Grinder_lets_each_player_wheel_as_it_dies(bool mine, bool theirs, string hands, string discarded)
    {
        var game = Start(new Do(yes: mine), new Do(yes: theirs));
        var it = Play(game, "Ruin Grinder", "{5}{R}");
        Assert.True(Has(game, it, "Menace"));
        Hold(game, Rock(), 2);
        Hold(game, Rock(), 1, P1);
        Dies(game, it);
        Assert.Equal((hands, discarded), ($"{Hand(game)}:{Hand(game, P1)}", $"{Grave(game) - 1}:{Grave(game, P1)}"));
    }

    [Fact]
    public void Ruin_Grinder_cycles_for_a_mountain()
    {
        var game = Start();
        var mountain = Put(game, "Mountain", zone: Zone.Library);
        Cycle(game, "Ruin Grinder", "{2}");
        Assert.Equal((Zone.Hand, 1), (In(game, mountain), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spell_Queller_holds_a_spell_until_it_leaves(bool yes)
    {
        var game = Start(null, new Do(yes: yes));
        Turn(game, P1, Step.Main1);
        var spell = Cast(game, Creature("Quelled", cost: "{3}{G}"), P1, settle: false);
        var it = Play(game, "Spell Queller", "{1}{W}{U}");
        Assert.Equal(("Battlefield,Exile", true), (Zones(game, it, spell), Has(game, it, "Flying")));
        game.Emit(new PoolEmptied(P1));
        Dies(game, it);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Exile, P1), (In(game, spell), game.State.Object(spell).Controller));
    }

    [Fact]
    public void Spell_Queller_lets_a_spell_of_five_mana_pass()
    {
        var game = Start();
        Turn(game, P1, Step.Main1);
        var spell = Cast(game, Creature("Large", cost: "{4}{G}"), P1, settle: false);
        Play(game, "Spell Queller", "{1}{W}{U}");
        Assert.Equal(Zone.Battlefield, In(game, spell));
    }

    [Fact]
    public void Spell_Queller_gone_before_it_quells_loses_the_spell_for_good()
    {
        var game = Start();
        Turn(game, P1, Step.Main1);
        var spell = Cast(game, Creature("Quelled", cost: "{3}{G}"), P1, settle: false);
        var it = Play(game, "Spell Queller", "{1}{W}{U}", settle: false);
        ResolveTop(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, spell));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Radha_may_add_two_red_as_she_attacks(bool yes, int red)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Radha, Heir to Keld", "{R}{G}");
        Assert.Equal("G", TapsFor(game, it));
        Attack(game, it);
        Assert.Equal((red, red), (game.P0().Pool.Of(Color.Red), game.P0().Pool.Total));
    }

    [Fact]
    public void Mana_Echoes_count_your_creatures_that_share_a_type_with_the_arrival()
    {
        var game = Start();
        Play(game, "Mana Echoes", "{2}{R}{R}");
        Mine(game, type: "Elf");
        Mine(game, type: "Goblin");
        Settle(game);
        Foe(game, type: "Elf");
        Settle(game);
        game.Emit(new PoolEmptied(P0));
        Put(game, Creature("Both") with { Subtypes = ["Elf", "Warrior"] }, P0);
        Settle(game);
        Assert.Equal((2, 2), (game.P0().Pool.Colorless, game.P0().Pool.Total));
        game.Emit(new PoolEmptied(P0));
        Foe(game, type: "Warrior");
        Settle(game);
        Assert.Equal((1, 0), (game.P0().Pool.Colorless, game.P1().Pool.Total));
    }

    [Theory]
    [InlineData(true, "5/4 Red Creature Enchantment Dinosaur")]
    [InlineData(false, "Red Enchantment")]
    public void Reptilian_Reflection_becomes_a_dinosaur_as_you_cycle(bool yes, string looks)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Reptilian Reflection", "{2}{R}");
        game.Discard(P0, Hold(game, Bear)[0]);
        Settle(game);
        Assert.Equal("Red Enchantment", Looks(game, it));
        Cycle(game, "Fractured Sanity", "{1}{U}");
        Assert.Equal((looks, yes, yes), (Looks(game, it), Has(game, it, "Trample"), Has(game, it, "Haste")));
        Turn(game, P1);
        Assert.Equal("Red Enchantment", Looks(game, it));
    }

    [Theory]
    [InlineData(true, "3/3 Blue Creature Enchantment Sphinx")]
    [InlineData(false, "Blue Enchantment")]
    public void Riddleform_becomes_a_sphinx_for_noncreature_spells(bool yes, string looks)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Riddleform", "{1}{U}");
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal("Blue Enchantment", Looks(game, it));
        Cast(game, Rock());
        Assert.Equal((looks, yes), (Looks(game, it), Has(game, it, "Flying")));
        var scries = game.Log.OfType<Scryed>().Count();
        Pay(game, it, "{2}{U}");
        Assert.Equal(1, game.Log.OfType<Scryed>().Count() - scries);
        Turn(game, P1);
        Assert.Equal("Blue Enchantment", Looks(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vihaan_turns_treasures_into_assassins_and_spurs_outlaws(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Vihaan, Goldwaker", "{R}{W}{B}");
        var treasure = Put(game, Thing("Treasure", "", "Artifact") with { Subtypes = ["Treasure"] }, P0);
        var theirs = Put(game, Thing("Treasure", "", "Artifact") with { Subtypes = ["Treasure"] }, P1);
        ObjectId[] all = [Mine(game, type: "Pirate"), Mine(game), Foe(game, type: "Rogue"), it];
        Assert.Equal("TFFF", Flags([.. all.Select(x => Has(game, x, "Vigilance") && Has(game, x, "Haste"))]));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(yes ? "3/3 Colorless Artifact Creature Assassin Construct Treasure" : "Colorless Artifact Treasure", Looks(game, treasure));
        Assert.Equal(yes, Has(game, treasure, "Vigilance") && Has(game, treasure, "Haste"));
        Assert.Equal("Colorless Artifact Treasure", Looks(game, theirs));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("Colorless Artifact Treasure", Looks(game, treasure));
    }

    [Theory]
    [InlineData(true, "3/3 Red Artifact Creature Vampire")]
    [InlineData(false, "Red Artifact")]
    public void Sanguine_Statuette_brings_blood_and_wakes_as_it_is_sacrificed(bool yes, string looks)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Sanguine Statuette", "{1}{R}");
        var blood = Assert.Single(Tokens(game)).Id;
        Assert.Equal("Colorless Artifact Blood", Looks(game, blood));
        Hold(game, Bear);
        Assert.Equal("Red Artifact", Looks(game, it));
        Pay(game, blood, "{1}{T}");
        Assert.Equal((looks, yes, 1, 1), (Looks(game, it), Has(game, it, "Haste"), Hand(game), Grave(game)));
        Turn(game, P1);
        Assert.Equal("Red Artifact", Looks(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Glint_Hawk_Idol_wakes_for_artifacts_or_white_mana(bool yes)
    {
        const string bird = "2/2 Colorless Artifact Creature Bird";
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Glint Hawk Idol", "{2}");
        Cast(game, Bear);
        Put(game, Rock(), P1);
        Settle(game);
        Assert.Equal("Colorless Artifact", Looks(game, it));
        Cast(game, Rock());
        Assert.Equal((yes ? bird : "Colorless Artifact", yes), (Looks(game, it), Has(game, it, "Flying")));
        Turn(game, P0);
        Assert.Equal("Colorless Artifact", Looks(game, it));
        Pay(game, it, "{W}");
        Assert.Equal((bird, true), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true, "3/3 White Artifact Creature Angel")]
    [InlineData(false, "Colorless Artifact")]
    public void Angels_Tomb_wakes_for_your_creatures(bool yes, string looks)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Angel's Tomb", "{3}");
        Foe(game);
        Settle(game);
        Cast(game, Rock());
        Assert.Equal("Colorless Artifact", Looks(game, it));
        Cast(game, Bear);
        Assert.Equal((looks, yes), (Looks(game, it), Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Beatrix_may_hand_all_your_equipment_to_one_creature(bool yes)
    {
        var game = Start(new Do("Bonesplitter|Quietus Spike|Mine", yes: yes, few: !yes));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Beatrix, Loyal General", "{4}{W}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        ObjectId[] gear = [Put(game, "Bonesplitter"), Put(game, "Quietus Spike")];
        var theirs = Put(game, "Bonesplitter", P1);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2", PT(game, mine));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((yes ? "4/2" : "2/2", yes), (PT(game, mine), Has(game, mine, "Deathtouch")));
        Assert.All(gear, x => Assert.Equal(yes ? mine : null, game.State.Object(x).AttachedTo));
        Assert.Null(game.State.Object(theirs).AttachedTo);
    }

    [Theory]
    [InlineData("Gathan Raiders", "Bear", 1, "5/5")]
    [InlineData("Putrid Raptor", "Zombie", 1, "4/4")]
    [InlineData("Putrid Raptor", "Bear", -1, "")]
    [InlineData("Zombie Cutthroat", "", 0, "3/4")]
    [InlineData("Raven Guild Initiate", "Bird", 0, "1/4")]
    [InlineData("Skirk Volcanist", "Mountain", 0, "3/1")]
    [InlineData("Fathom Seer", "Island", 0, "1/3")]
    [InlineData("Watcher of the Roost", "White", 0, "2/1")]
    public void Raptor_and_other_creatures_are_turned_up_for_what_their_morph_asks(string name, string with, int discarded, string size)
    {
        var game = Start(new Do("Foe"));
        var it = Spend(game, Named(name), "{3}", "face down");
        Assert.True(with == "" || !CanTurnUp(game, it));
        ObjectId[] given = with switch
        {
            "" => [],
            "Mountain" or "Island" => [Put(game, with), Put(game, with)],
            "Bird" => [Mine(game, type: "Bird")],
            "White" => Hold(game, Rock("White", "{W}")),
            _ => Hold(game, Creature("Given", type: with)),
        };
        if (discarded < 0)
        {
            Assert.False(CanTurnUp(game, it));
            return;
        }
        Foe(game, 1, 9);
        TurnUp(game, it);
        var other = game.State.Battlefield.Any(x => x.Id != it && x.Controller == P0);
        Assert.Equal((size, discarded, false), (PT(game, it), Grave(game) - (with == "Mountain" ? 2 : 0), other));
        Assert.All(given, x => Assert.Equal(with switch { "Mountain" => Zone.Graveyard, "Bird" or "White" => Zone.Hand, "Island" => In(game, x), _ => Zone.Graveyard }, In(game, x)));
        Assert.Equal((with == "" ? 15 : 20) + (with == "White" ? 2 : 0), Life(game));
        if (with == "") { Change(game, P0, -11); Assert.False(CanTurnUp(game, Spend(game, Named(name), "{3}", "face down"))); }
    }

    [Fact]
    public void Kondas_Banner_strengthens_its_bearer_as_well()
    {
        var game = Start(new Do("Legend"));
        var legend = Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P0);
        var (bear, green, blue) = (Foe(game), Foe(game, type: "Elf"), Foe(game, type: "Bear", cost: "{U}"));
        var it = Play(game, "Konda's Banner", "{2}");
        Pay(game, it, "{2}");
        Assert.Equal("4/4 4/4 3/3 3/3", string.Join(" ", new[] { legend, bear, green, blue }.Select(x => PT(game, x))));
    }

    [Fact]
    public void Karn_Legacy_Reforged_makes_mana_that_lasts_the_turn()
    {
        var game = Start();
        Put(game, "Karn, Legacy Reforged");
        Put(game, Rock(), P0);
        var (rock, other) = (Hold(game, Rock("Rock", "{2}"))[0], Hold(game, Aurora)[0]);
        Begin(game, Step.Upkeep);
        typeof(Game).GetMethod("EmptyPools", Hidden).Invoke(game, null);
        Assert.Equal(2, game.P0().RestrictedList.Sum(x => x.Amount) + game.P0().Pool.Total);
        Begin(game, Step.Main1);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([rock], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).Distinct());
        Next(game, P1);
        Assert.Empty(game.P0().RestrictedList);
        Assert.NotEqual(Zone.Battlefield, In(game, other));
    }
}
