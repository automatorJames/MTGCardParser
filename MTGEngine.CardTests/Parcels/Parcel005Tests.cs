namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 005: abilities paid for with counters, with cards shown from the hand, and with what is sacrificed.</summary>
public sealed class Parcel005Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Robot => Thing("Robot", "{2}", "Artifact", "Creature");

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Bury(Game game, string name) => Bury(game, Creature(name));

    static ObjectId Shelve(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Library);

    static ObjectId[] Some(Game game, int count, CardDefinition card) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, P0))];

    static void Make(Game game, string token, int count = 1, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++)
            game.CreateToken(new TokenSpec(Predefined: token), of ?? P0);
        Settle(game);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>What each token of a player is, "2/2 Black Creature Zombie", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static ObjectId Token(Game game, string subtype) => Tokens(game).First(x => Now(game, x.Id).Subtypes.Contains(subtype)).Id;

    static bool Shuffled(Game game, PlayerId? whose = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (whose ?? P0) && x.EffectOf is not null);

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants = "", PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false)
    {
        var agent = new Do(wants, no, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    /// <summary>Declares an attack; whether this creature takes part.</summary>
    static bool Attacks(Game game, ObjectId attacker)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [attacker]);
        var attacks = game.State.Object(attacker).Attacking;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return attacks;
    }

    /// <summary>Whether these creatures of the other player may block an attacker.</summary>
    static bool Blocks(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], [.. blockers.Select(x => (x, attacker))]);
        Assert.True(game.State.Object(attacker).Attacking, "didn't attack");
        var blocked = blockers.All(x => game.State.Object(x).Blocking == attacker);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return blocked;
    }

    /// <summary>A Shock on top of the library that was exiled: to be cast by its owner, this turn.</summary>
    static void Lent(Game game, ObjectId card)
    {
        Assert.Equal(Zone.Exile, In(game, card));
        Assert.False(CanCast(game, card, P1));
        Assert.True(CanCast(game, card));
        Next(game, P1);
        Assert.False(CanCast(game, card));
    }

    static bool Protected(Game game, ObjectId id, string spell) =>
        !CanCast(game, Hold(game, Named(spell), P1), P1);

    // ---- Counters taken off ---------------------------------------------------------------------------------

    [Theory]
    [InlineData("Foe")]
    [InlineData("Relic")]
    public void Tamiyos_Immobilizer_taps_an_artifact_or_creature_four_times(string what)
    {
        var game = Start(new Do("Forest|" + what));
        var it = Play(game, "Tamiyo's Immobilizer", "{3}{U}");
        Assert.Equal(4, Counters(game, it, "oil"));
        var (land, foe, relic) = (Put(game, "Forest", P1), Foe(game), Put(game, Relic, P1));
        Pay(game, it, "{T}");
        Assert.Equal((3, false, what == "Foe", what == "Relic"), (Counters(game, it, "oil"), Tapped(game, land), Tapped(game, foe), Tapped(game, relic)));
        Count(game, it, "oil", -3);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Rustvine_Cultivator_untaps_a_land_for_its_oil()
    {
        var game = Start(new Do("Mine|Mountain"));
        var it = Play(game, "Rustvine Cultivator", "{G}");
        var (mine, land) = (Mine(game), Put(game, "Mountain"));
        game.Emit(new Tapped(mine));
        game.Emit(new Tapped(land));
        Assert.False(Offered(game, it, "", "untap"));
        Pay(game, it, "{T}", "put an oil");
        Assert.Equal(1, Counters(game, it, "oil"));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "untap");
        Assert.Equal((0, false, true), (Counters(game, it, "oil"), Tapped(game, land), Tapped(game, mine)));
    }

    [Fact]
    public void Meldweb_Strider_is_a_creature_for_its_oil_or_its_crew()
    {
        var game = Start();
        var it = Play(game, "Meldweb Strider", "{4}{U}");
        Assert.Equal((1, "Blue Artifact Vehicle"), (Counters(game, it, "oil"), Looks(game, it)));
        Pay(game, it, "", "remove");
        Assert.Equal((0, "5/5 Blue Artifact Creature Vehicle"), (Counters(game, it, "oil"), Looks(game, it)));
        Fight(game, [it]);
        Assert.Equal((15, false), (Life(game, P1), Tapped(game, it)));
        Next(game, P0);
        Assert.Equal("Blue Artifact Vehicle", Looks(game, it));
        Assert.False(Offered(game, it));
        var small = Mine(game, "Small");
        Assert.False(Offered(game, it));
        var big = Mine(game, "Big", 1);
        Pay(game, it);
        Assert.Equal((true, true, "5/5 Blue Artifact Creature Vehicle"), (Tapped(game, small), Tapped(game, big), Looks(game, it)));
    }

    [Fact]
    public void Furnace_Strider_makes_itself_or_another_hasty_for_oil()
    {
        var game = Start(new Do("Foe|Furnace Strider"));
        var foe = Foe(game);
        var it = Cast(game, "Furnace Strider");
        Assert.Equal((2, false), (Counters(game, it, "oil"), Attacks(game, it)));
        Begin(game, Step.Main1);
        Pay(game, it);
        Assert.Equal((1, true, false), (Counters(game, it, "oil"), Has(game, it, "Haste"), Has(game, foe, "Haste")));
        Assert.True(Attacks(game, it));
        Next(game, P1);
        Assert.False(Has(game, it, "Haste"));
        Pay(game, it);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Atmosphere_Surgeon_gathers_oil_from_noncreature_spells_and_lends_flying()
    {
        var game = Start(new Do("Mine|P1"), new Do("P0"));
        var it = Play(game, "Atmosphere Surgeon", "{1}{U}");
        Cast(game, Bear);
        Cast(game, "Shock", P1);
        Assert.False(Offered(game, it));
        Cast(game, "Shock");
        Assert.Equal(1, Counters(game, it, "oil"));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal((0, true, false), (Counters(game, it, "oil"), Has(game, mine, "Flying"), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Fact]
    public void Gitaxian_Raptor_trades_toughness_for_power_three_times()
    {
        var game = Start();
        var it = Play(game, "Gitaxian Raptor", "{2}{U}");
        Assert.Equal(("1/4", 3, true), (PT(game, it), Counters(game, it, "oil"), Has(game, it, "Flying")));
        Pay(game, it);
        Assert.Equal("2/3", PT(game, it));
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(("4/1", false), (PT(game, it), Offered(game, it)));
        Next(game, P1);
        Assert.Equal("1/4", PT(game, it));
    }

    [Theory]
    [InlineData("Lightning Bolt", true, 1, 3, "Graveyard")]
    [InlineData("Lightning Bolt", false, 1, 0, "Hand")]
    [InlineData("Mountain", true, 1, 0, "Hand")]
    public void Serum_Core_Chimera_draws_and_strikes_if_a_nonland_is_discarded(string drawn, bool discards, int draws, int damage, string where)
    {
        var game = Start(new Do("Foe|P1"));
        var it = Play(game, "Serum-Core Chimera", "{2}{U}{R}");
        var foe = Foe(game, toughness: 5);
        for (var i = 0; i < 3; i++)
        {
            Assert.False(Offered(game, it));
            Cast(game, Relic);
        }
        Cast(game, Bear);
        Assert.Equal((3, true), (Counters(game, it, "oil"), Has(game, it, "Flying")));
        OnlyAsASorcery(game, it, "");
        Wants(game, "Foe|Lightning Bolt|Mountain", yes: discards, few: !discards);
        var card = Top(game, drawn);
        var before = Library(game);
        Pay(game, it);
        Assert.Equal((0, before - draws, damage, where), (Counters(game, it, "oil"), Library(game), Damage(game, foe), In(game, card).ToString()));
    }

    [Fact]
    public void Serum_Core_Chimera_strikes_a_planeswalker()
    {
        var game = Start(new Do("Walker|Lightning Bolt"));
        var it = Enter(game, "Serum-Core Chimera");
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker"), P1);
        Count(game, walker, "loyalty", 5);
        Count(game, it, "oil", 4);
        Top(game, "Lightning Bolt");
        Pay(game, it);
        Assert.Equal((1, 2), (Counters(game, it, "oil"), Counters(game, walker, "loyalty")));
    }

    [Fact]
    public void Charforger_gathers_oil_from_what_is_lost_and_lends_a_card()
    {
        var game = Start();
        var it = Play(game, "Charforger", "{1}{B}{R}");
        Assert.Equal("1/1 Red Creature Goblin Phyrexian", Made(game));
        Dies(game, Token(game, "Goblin"));
        Assert.Equal(1, Counters(game, it, "oil"));
        Dies(game, Foe(game));
        Dies(game, Put(game, "Forest"));
        Dies(game, Put(game, Idol, P0));
        game.MoveToZone(Put(game, Relic, P0), Zone.Exile);
        Settle(game);
        Assert.Equal(1, Counters(game, it, "oil"));
        Dies(game, Put(game, Relic, P0));
        Assert.False(Offered(game, it));
        Dies(game, Put(game, Robot, P0));
        Assert.Equal(3, Counters(game, it, "oil"));
        var card = Top(game, "Shock");
        Pay(game, it);
        Assert.Equal(0, Counters(game, it, "oil"));
        Lent(game, card);
    }

    [Fact]
    public void Coral_Reef_takes_Islands_and_blue_creatures()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Coral Reef", "{U}{U}");
        Assert.Equal(4, Counters(game, it, "polyp"));
        Put(game, "Forest");
        Assert.False(Offered(game, it, "", "sacrifice"));
        var island = Put(game, "Island");
        Pay(game, it, "", "sacrifice");
        Assert.Equal((Zone.Graveyard, 6), (In(game, island), Counters(game, it, "polyp")));
        var foe = Foe(game, cost: "{U}");
        Mine(game, "Green");
        var blue = Mine(game, "Blue", cost: "{U}");
        game.Emit(new Tapped(blue));
        Assert.False(Offered(game, it, "{U}", "tap an"));
        game.Emit(new Untapped(blue));
        Pay(game, it, "{U}", "tap an");
        Assert.Equal((true, false, 5, "2/3"), (Tapped(game, blue), Tapped(game, foe), Counters(game, it, "polyp"), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("2/3", PT(game, foe));
    }

    [Fact]
    public void Duchess_marks_who_hits_and_sells_the_marks_for_Junk()
    {
        var game = Start();
        var it = Play(game, "Duchess, Wayward Tavernkeep", "{3}{R}");
        var (mine, idle, foe) = (Mine(game), Mine(game, "Idle"), Foe(game));
        Fight(game, [mine, it], (foe, it));
        Assert.Equal((1, 0, 0), (Counters(game, mine, "quest"), Counters(game, it, "quest"), Counters(game, idle, "quest")));
        Combat(game, Step.Main2, []);
        Pay(game, it, "{1}");
        Assert.Equal((0, "Colorless Artifact Junk"), (Counters(game, mine, "quest"), Made(game)));
        Assert.False(Offered(game, it, "{1}"));
        Count(game, Foe(game, "Other"), "quest", 1);
        Assert.False(Offered(game, it, "{1}"));
        var junk = Token(game, "Junk");
        var card = Top(game, "Shock");
        OnlyAsASorcery(game, junk, "");
        Pay(game, junk, "{T}");
        Assert.Empty(Tokens(game));
        Lent(game, card);
    }

    static ObjectId Grown(Game game, string name, string mana)
    {
        var it = Play(game, name, mana);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "spore"));
        for (var i = 0; i < 3; i++)
        {
            Assert.False(Offered(game, it));
            Next(game, P0, Step.Upkeep);
        }
        Assert.Equal(3, Counters(game, it, "spore"));
        return it;
    }

    [Theory]
    [InlineData("P1", 19, 0)]
    [InlineData("Foe", 20, 1)]
    public void Thorn_Thallid_grows_three_spores_into_a_damage(string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var it = Grown(game, "Thorn Thallid", "{1}{G}{G}");
        var foe = Foe(game);
        Pay(game, it);
        Assert.Equal((0, life, damage), (Counters(game, it, "spore"), Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Spore_Flower_prevents_all_combat_damage_of_the_turn()
    {
        var game = Start(new Do("P1"));
        var it = Grown(game, "Spore Flower", "{G}{G}");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Pay(game, it);
        Fight(game, [mine, other], (foe, mine));
        Assert.Equal((20, 0, 0), (Life(game, P1), Damage(game, mine), Damage(game, foe)));
        Cast(game, "Shock", each: 4);
        Assert.Equal((18, 0), (Life(game, P1), Counters(game, it, "spore")));
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Fight(game, [mine]);
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(true, "Battlefield")]
    [InlineData(false, "Graveyard")]
    public void Feral_Thallid_regenerates_for_three_spores(bool used, string where)
    {
        var game = Start();
        var it = Grown(game, "Feral Thallid", "{3}{G}{G}{G}");
        if (used)
            Pay(game, it);
        Cast(game, "Murder", P1);
        Assert.Equal(where, In(game, it).ToString());
        if (used)
            Assert.Equal((true, 0), (Tapped(game, it), Counters(game, it, "spore")));
    }

    [Fact]
    public void Ring_of_Three_Wishes_finds_any_card_three_times()
    {
        var game = Start(new Do("Wish"));
        var wishes = Enumerable.Range(0, 3).Select(_ => Shelve(game, Thing("Wish", "{9}", "Sorcery"))).ToArray();
        var it = Play(game, "Ring of Three Wishes", "{5}");
        Assert.Equal(3, Counters(game, it, "wish"));
        for (var i = 1; i <= 3; i++)
        {
            game.Emit(new Untapped(it));
            Pay(game, it, "{5}{T}");
            Assert.Equal((3 - i, i, i), (Counters(game, it, "wish"), Hand(game), wishes.Count(x => In(game, x) == Zone.Hand)));
        }
        Assert.True(Shuffled(game));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{5}"));
    }

    [Fact]
    public void Wishclaw_Talisman_goes_to_the_opponent_and_is_used_in_ones_own_turn()
    {
        var game = Start(new Do("Wish"), new Do("Wish"));
        var (wish, theirs) = (Shelve(game, Thing("Wish", "{9}", "Sorcery")), Shelve(game, Thing("Wish", "{9}", "Sorcery"), P1));
        var it = Play(game, "Wishclaw Talisman", "{1}{B}");
        Next(game, P1);
        Assert.False(Offered(game, it, "{1}"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Hand, 2, P1), (In(game, wish), Counters(game, it, "wish"), Whose(game, it)));
        Assert.True(Shuffled(game));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{1}", by: P1));
        Assert.False(Offered(game, it, "{1}"));
        Next(game, P1);
        Pay(game, it, "{1}{T}", by: P1);
        Assert.Equal((Zone.Hand, 1, P0), (In(game, theirs), Counters(game, it, "wish"), Whose(game, it)));
    }

    static void Wear(Game game, ObjectId on, int count)
    {
        foreach (var blade in Some(game, count, Relic with { Name = "Blade", Subtypes = ["Equipment"] }))
            game.Emit(new Attached(blade, on));
        Settle(game);
    }

    [Fact]
    public void Catti_brie_grows_for_her_Equipment_and_shoots_a_blocker()
    {
        var game = Start(new Do("Idle|Other|Foe"));
        var it = Play(game, "Catti-brie of Mithral Hall", "{G}{W}");
        Wear(game, it, 2);
        Wear(game, Mine(game, "Other"), 1);
        var (foe, idle) = (Foe(game, toughness: 6), Foe(game, "Idle"));
        Assert.Equal((true, true), (Has(game, it, "Reach"), Has(game, it, "FirstStrike")));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((2, "4/4"), (Counters(game, it), PT(game, it)));
        Assert.False(Offered(game, it, "{1}"));
        Combat(game, Step.DeclareBlockers, [it], (foe, it));
        Pay(game, it, "{1}");
        Assert.Equal((0, 2, 0), (Counters(game, it), Damage(game, foe), Damage(game, idle)));
    }

    [Fact]
    public void Catti_brie_deals_what_was_removed_for_each_activation()
    {
        var game = Start(new Do("Foe"));
        var it = Enter(game, "Catti-brie of Mithral Hall");
        var foe = Foe(game, toughness: 9);
        Count(game, it, "+1/+1", 3);
        Next(game, P1);
        Attack(game, foe);
        Pay(game, it, "{1}", settle: false);
        game.Emit(new CountersChanged(it, "+1/+1", 1));
        Pay(game, it, "{1}", settle: false);
        ResolveTop(game);
        Assert.Equal(1, Damage(game, foe));
        ResolveTop(game);
        Assert.Equal((0, 4), (Counters(game, it), Damage(game, foe)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Molten_Hydra_spits_all_its_counters(bool killed)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Molten Hydra", "{1}{R}");
        Pay(game, it, "{1}{R}{R}", "put a");
        Pay(game, it, "{1}{R}{R}", "put a");
        Assert.Equal("3/3", PT(game, it));
        Pay(game, it, "{T}", "remove all", settle: false);
        Assert.Equal("1/1", PT(game, it));
        if (killed)
            game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Geometric_Nexus_counts_the_mana_value_of_instants_and_sorceries_into_a_Fractal()
    {
        var game = Start(new Do("P1", number: 2));
        var it = Play(game, "Geometric Nexus", "{2}");
        Mine(game);
        Cast(game, "Murder", P1);
        Assert.Equal(3, Counters(game, it, "charge"));
        Cast(game, Bear);
        Cast(game, "Blaze");
        Assert.Equal((18, 6), (Life(game, P1), Counters(game, it, "charge")));
        Pay(game, it, "{6}{T}");
        Assert.Equal((0, "6/6 Blue Green Creature Fractal", 6), (Counters(game, it, "charge"), Made(game), Counters(game, Token(game, "Fractal"))));
    }

    [Fact]
    public void Torture_Chamber_hurts_its_owner_until_its_pain_goes_to_a_creature()
    {
        var game = Start(new Do("P1|Foe"));
        var it = Play(game, "Torture Chamber", "{3}");
        var foe = Foe(game, toughness: 6);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "pain"));
        Next(game, P0, Step.Upkeep);
        Next(game, P0, Step.Upkeep);
        Assert.Equal((2, 20), (Counters(game, it, "pain"), Life(game)));
        Begin(game, Step.End);
        Assert.Equal((2, 18), (Counters(game, it, "pain"), Life(game)));
        Next(game, P1, Step.End);
        Assert.Equal(18, Life(game));
        Pay(game, it, "{1}{T}");
        Assert.Equal((0, 2, 20), (Counters(game, it, "pain"), Damage(game, foe), Life(game, P1)));
        Next(game, P0, Step.End);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Ant_Man_turns_any_number_of_counters_into_Insects(int removed)
    {
        var game = Start(new Do("P1", number: removed));
        var it = Play(game, "The Astonishing Ant-Man", "{G}{U}");
        game.Draw(P0, 3);
        Settle(game);
        Assert.Equal((3, "4/4"), (Counters(game, it), PT(game, it)));
        Pay(game, it, "{2}{G}{T}");
        Assert.Equal((3 - removed, string.Join("; ", Enumerable.Repeat("1/1 Green Creature Insect", removed))), (Counters(game, it), Made(game)));
    }

    [Theory]
    [InlineData("P1", 2, 18, 0)]
    [InlineData("Foe", 3, 20, 3)]
    public void Geistflame_Reservoir_deals_as_much_as_is_removed(string at, int removed, int life, int damage)
    {
        var game = Start(new Do("P0", number: removed));
        var it = Play(game, "Geistflame Reservoir", "{2}{R}");
        for (var i = 0; i < 3; i++)
            Cast(game, "Shock");
        Cast(game, Bear);
        Cast(game, "Shock", P1);
        Assert.Equal(3, Counters(game, it, "charge"));
        var foe = Foe(game, toughness: 6);
        Wants(game, at, number: removed);
        Pay(game, it, "{1}{R}{T}", "damage", settle: false);
        Assert.Equal(3 - removed, Counters(game, it, "charge"));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Geistflame_Reservoir_lends_the_top_card()
    {
        var game = Start();
        var it = Enter(game, "Geistflame Reservoir");
        var card = Top(game, "Shock");
        Pay(game, it, "{1}{R}{T}", "exile");
        Lent(game, card);
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(0, 1)]
    public void Black_Mana_Battery_adds_black_for_each_counter_and_one_more(int removed, int made)
    {
        var game = Start(new Do(number: removed));
        var it = Play(game, "Black Mana Battery", "{4}");
        for (var i = 0; i < 3; i++)
        {
            Pay(game, it, "{2}{T}", "put a charge");
            game.Emit(new Untapped(it));
        }
        Assert.Equal(3, Counters(game, it, "charge"));
        Assert.Equal(made, Black(game, it));
        Assert.Equal((3 - removed, true, made), (Counters(game, it, "charge"), Tapped(game, it), game.P0().Pool.Total));
    }

    /// <summary>Uses a permanent for black mana, without letting anything resolve: how much there is then.</summary>
    static int Black(Game game, ObjectId source)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        game.Take((LegalAction)actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && x.Color == Color.Black) ?? actions.OfType<ActivateAbility>().First(x => x.Source == source && x.Text.Contains("add", StringComparison.OrdinalIgnoreCase)), P0);
        game.TapsForManaByHand = [];
        Assert.Empty(game.State.Stack);
        return game.P0().Pool.Of(Color.Black);
    }

    [Theory]
    [InlineData("charge", "Mine|Relic", 1, 3, 0)]
    [InlineData("+1/+1", "Relic|Foe", 3, 0, 2)]
    public void Moxite_Refinery_moves_and_turns_counters(string mode, string wants, int mine, int relics, int foes)
    {
        var game = Start(new Do(wants, number: 2, says: mode));
        var it = Play(game, "Moxite Refinery", "{2}");
        var (creature, relic, foe) = (Mine(game), Put(game, Relic, P0), Foe(game));
        Count(game, foe, "+1/+1", 0);
        Count(game, creature, "+1/+1", 3);
        Count(game, relic, "charge", mode == "charge" ? 1 : 2);
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}{T}");
        Assert.Equal((mine, relics, foes), (Counters(game, creature), Counters(game, relic, "charge"), Counters(game, foe)));
    }

    [Fact]
    public void Moxite_Refinery_takes_them_all_from_one_permanent_of_yours()
    {
        var game = Start(new Do("Mine|Foe", says: "+1/+1"));
        var it = Enter(game, "Moxite Refinery");
        var (creature, relic, foe) = (Mine(game), Put(game, Relic, P0), Foe(game));
        Count(game, creature, "+1/+1", 2);
        Count(game, relic, "charge", 1);
        Count(game, foe, "+1/+1", 5);
        Pay(game, it, "{2}{T}", settle: false);
        Assert.Equal((0, 1, 5), (Counters(game, creature), Counters(game, relic, "charge"), Counters(game, foe)));
        Settle(game);
        Assert.Equal(2, Counters(game, creature));
    }

    [Fact]
    public void Retribution_of_the_Ancients_takes_counters_from_among_your_creatures()
    {
        var game = Start(new Do("Foe|One|Two"));
        var it = Play(game, "Retribution of the Ancients", "{B}");
        var (one, two, foe) = (Mine(game, "One"), Mine(game, "Two"), Foe(game, power: 4, toughness: 4));
        Count(game, one, "+1/+1", 2);
        Count(game, two, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{B}");
        Assert.Equal((0, 0, "2/2"), (Counters(game, one), Counters(game, two), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Auntie_Blyte_grows_from_harm_you_do_yourself_and_hands_it_on()
    {
        var game = Start(new Do("P0"), new Do("P0"));
        var it = Play(game, "Auntie Blyte, Bad Influence", "{2}{R}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, "Shock", P1);
        Assert.Equal((18, 0), (Life(game), Counters(game, it)));
        Cast(game, "Lightning Bolt");
        Assert.Equal((15, 3), (Life(game), Counters(game, it)));
        Wants(game, "P1", number: 2);
        Pay(game, it, "{1}{R}{T}");
        Assert.Equal((1, 18), (Counters(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData("put x", "4/4", 0, "")]
    [InlineData("deals x", "2/2", 2, "")]
    [InlineData("create", "2/2", 0, "2/2 Green Creature Elemental")]
    public void Marath_spends_its_counters_three_ways(string mode, string foes, int damage, string token)
    {
        var game = Start(new Do("Foe", number: 2, says: mode));
        var it = Play(game, "Marath, Will of the Wild", "{R}{G}{W}");
        Assert.Equal((3, "3/3"), (Counters(game, it), PT(game, it)));
        var foe = Foe(game, toughness: 2);
        if (damage > 0)
        {
            Pay(game, it, "{2}", x: true);
            Assert.Equal((1, Zone.Graveyard), (Counters(game, it), In(game, foe)));
            return;
        }
        Pay(game, it, "{2}", x: true);
        Assert.Equal((1, foes, token), (Counters(game, it), PT(game, foe), Made(game)));
    }

    [Fact]
    public void Marath_counts_all_the_mana_spent_and_takes_no_zero()
    {
        var game = Start(new Do("Foe", number: 0, says: "create"));
        Put(game, "Sphere of Resistance", P1);
        var it = Cast(game, "Marath, Will of the Wild");
        Assert.Equal(4, Counters(game, it));
        Assert.False(Offered(game, it));
        Pay(game, it, "{1}", x: true);
        Assert.Equal((3, "1/1 Green Creature Elemental"), (Counters(game, it), Made(game)));
        Cast(game, "Glorious Anthem");
        Count(game, it, "+1/+1", -3);
        Assert.False(Offered(game, it, "{3}"));
    }

    [Fact]
    public void Arcbound_Javelineer_shoots_an_attacker_and_leaves_its_counters()
    {
        var game = Start(new Do("Idle|Foe|Robot", number: 2));
        var it = Play(game, "Arcbound Javelineer", "{W}");
        Assert.Equal((1, "1/2"), (Counters(game, it), PT(game, it)));
        Count(game, it, "+1/+1", 2);
        var (foe, idle, robot, mine) = (Foe(game, toughness: 5), Foe(game, "Idle"), Put(game, Robot, P0), Mine(game));
        Next(game, P1);
        Assert.False(Offered(game, it));
        Attack(game, foe);
        Pay(game, it, "{T}");
        Assert.Equal((1, 2, 0), (Counters(game, it), Damage(game, foe), Damage(game, idle)));
        Dies(game, it);
        Assert.Equal((1, 0), (Counters(game, robot), Counters(game, mine)));
    }

    [Theory]
    [InlineData("Quillmane Baku", "{4}{U}")]
    [InlineData("Skullmane Baku", "{3}{B}{B}")]
    [InlineData("Blademane Baku", "{1}{R}")]
    [InlineData("Waxmane Baku", "{2}{W}")]
    public void Quillmane_Skullmane_Blademane_and_Waxmane_Baku_may_take_ki_from_Spirits_and_Arcane(string name, string mana)
    {
        var game = Start();
        var it = Play(game, name, mana);
        var spirit = Creature("Ghost", type: "Spirit");
        Cast(game, spirit);
        Cast(game, Thing("Rite", "{1}", "Sorcery") with { Subtypes = ["Arcane"] });
        Assert.Equal(2, Counters(game, it, "ki"));
        Cast(game, Bear);
        Cast(game, spirit with { Keywords = ["Flash"] }, P1);
        Wants(game, yes: false);
        Cast(game, spirit);
        Assert.Equal(2, Counters(game, it, "ki"));
    }

    [Fact]
    public void Quillmane_Baku_returns_what_costs_no_more_than_the_ki()
    {
        var game = Start(new Do("Three|Two", number: 2));
        var it = Enter(game, "Quillmane Baku");
        Count(game, it, "ki", 3);
        var (two, three) = (Foe(game, "Two"), Foe(game, "Three", cost: "{2}{G}"));
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, "Hand,Battlefield"), (Counters(game, it, "ki"), Zones(game, two, three)));
    }

    [Fact]
    public void Skullmane_Baku_shrinks_a_creature_by_the_ki()
    {
        var game = Start(new Do("Foe", number: 2));
        var it = Enter(game, "Skullmane Baku");
        Count(game, it, "ki", 3);
        var foe = Foe(game, power: 4, toughness: 5);
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, "2/3"), (Counters(game, it, "ki"), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, foe));
    }

    [Fact]
    public void Blademane_Baku_grows_by_two_for_each_ki()
    {
        var game = Start(new Do(number: 2));
        var it = Enter(game, "Blademane Baku");
        Count(game, it, "ki", 3);
        Pay(game, it, "{1}");
        Assert.Equal((1, "5/1", false), (Counters(game, it, "ki"), PT(game, it), Tapped(game, it)));
        Pay(game, it, "{1}");
        Assert.Equal((0, "7/1"), (Counters(game, it, "ki"), PT(game, it)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Waxmane_Baku_taps_as_many_creatures_as_ki()
    {
        var game = Start(new Do("A|B|C", number: 2));
        var it = Enter(game, "Waxmane Baku");
        Count(game, it, "ki", 3);
        var (a, b, c) = (Foe(game, "A"), Foe(game, "B"), Foe(game, "C"));
        Pay(game, it, "{1}");
        Assert.Equal((1, true, true, false, false), (Counters(game, it, "ki"), Tapped(game, a), Tapped(game, b), Tapped(game, c), Tapped(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mercadian_Lift_brings_a_creature_of_just_that_mana_value(bool brings)
    {
        var game = Start(new Do("One|Relic|Two", number: 2, yes: brings, few: true));
        if (!brings)
            Wants(game, "One|Relic", number: 2, yes: false, few: true);
        var it = Play(game, "Mercadian Lift", "{2}");
        for (var i = 1; i <= 3; i++)
        {
            Pay(game, it, "{1}{T}", "put a winch");
            Assert.Equal(i, Counters(game, it, "winch"));
            game.Emit(new Untapped(it));
        }
        var cards = new[] { Hold(game, Creature("One", cost: "{G}")), Hold(game, Creature("Two")), Hold(game, Relic with { ManaCost = ManaCost.Parse("{2}") }) };
        Pay(game, it, "{T}", "remove");
        Assert.Equal((1, brings ? "Hand,Battlefield,Hand" : "Hand,Hand,Hand"), (Counters(game, it, "winch"), Zones(game, cards)));
    }

    // ---- Cards shown from the hand --------------------------------------------------------------------------

    static ObjectId Martyr(Game game, string name, string mana, string color)
    {
        var it = Play(game, name, mana);
        Hold(game, Creature("Shown", cost: color));
        Hold(game, Creature("Shown too", cost: "{2}" + color));
        Hold(game, Relic);
        return it;
    }

    [Theory]
    [InlineData("A|B|C", "Exile,Exile,Graveyard,Graveyard")]
    [InlineData("A|Own|B", "")]
    [InlineData("Own|A", "")]
    public void Martyr_of_Bones_exiles_from_a_single_graveyard(string wants, string zones)
    {
        var game = Start(new Do(wants));
        var it = Martyr(game, "Martyr of Bones", "{B}", "{B}");
        var cards = new[] { Bury(game, Creature("A"), P1), Bury(game, Creature("B"), P1), Bury(game, Creature("C"), P1), Bury(game, "Own") };
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), Hand(game)));
        if (zones != "")
            Assert.Equal(zones, Zones(game, cards));
        else
            Assert.True(In(game, cards[3]) == Zone.Graveyard || cards[..3].All(x => In(game, x) == Zone.Graveyard), Zones(game, cards));
    }

    [Theory]
    [InlineData(null, "4/4")]
    [InlineData(1, "3/3")]
    public void Martyr_of_Spores_grows_a_creature_by_the_green_cards_shown(int? number, string pt)
    {
        var game = Start(new Do("Mine", number: number));
        var it = Martyr(game, "Martyr of Spores", "{G}", "{G}");
        var mine = Mine(game);
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, 3, pt), (In(game, it), Hand(game), PT(game, mine)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("{2}", true, 18)]
    [InlineData("{1}", true, 20)]
    [InlineData("{2}", false, 20)]
    public void Martyr_of_Frost_counters_unless_X_is_paid(string has, bool pays, int life)
    {
        var game = Start(new Do("Shock"), new Do("P0", yes: pays));
        var it = Martyr(game, "Martyr of Frost", "{U}", "{U}");
        Cast(game, "Shock", P1, settle: false);
        Pool(game, has, P1);
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, life, life == 18 ? 0 : has == "{1}" ? 1 : 2), (In(game, it), Life(game), game.P1().Pool.Total));
    }

    // ---- Several things sacrificed --------------------------------------------------------------------------

    /// <summary>Uses what is offered for this mana, which must all be spent: for a cost with hybrid or Phyrexian symbols.</summary>
    static void Spend(Game game, ObjectId source, string mana, string text = "")
    {
        Assert.True(Offered(game, source, mana, text), "not offered");
        game.Take(Abilities(game, source).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    static ObjectId[] Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Emit(new Tapped(id));
        return ids;
    }

    static void Living(Game game, int life, PlayerId? of = null)
    {
        game.Emit(new LifeChanged(of ?? P0, life - Life(game, of), "test"));
        Settle(game);
    }

    [Fact]
    public void Keskit_keeps_two_of_three_cards_for_three_other_things()
    {
        var game = Start(new Do("A|C"));
        var it = Play(game, "Keskit, the Flesh Sculptor", "{2}{B}");
        var cards = new[] { Top(game, Creature("C")), Top(game, Creature("B")), Top(game, Creature("A")) };
        var fed = new[] { Mine(game), Put(game, Relic, P0) };
        Put(game, Idol, P0);
        Foe(game);
        Assert.False(Offered(game, it));
        fed = [.. fed, Put(game, Robot, P0)];
        Pay(game, it, "{T}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard", "Hand,Graveyard,Hand", Zone.Battlefield), (Zones(game, fed), Zones(game, cards), In(game, it)));
    }

    [Fact]
    public void Akul_brings_a_creature_for_three_others_once_a_turn()
    {
        var game = Start(new Do("Big|Mine"));
        var it = Play(game, "Akul the Unrepentant", "{B}{B}{R}{R}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Trample")));
        Some(game, 2, Creature("Mine"));
        var (big, relic) = (Hold(game, Creature("Big", 9, 9, cost: "{9}")), Hold(game, Relic));
        Assert.False(Offered(game, it));
        Some(game, 4, Creature("Mine"));
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal((Zone.Battlefield, Zone.Hand, 3), (In(game, big), In(game, relic), On(game, "Mine")));
        Assert.False(Offered(game, it));
        Next(game, P0);
        Assert.True(Offered(game, it));
        var second = Hold(game, Creature("Big"));
        Wants(game, "none", yes: false, few: true);
        Pay(game, it);
        Assert.Equal((Zone.Hand, 1), (In(game, second), On(game, "Mine") + On(game, "Big")));
    }

    [Fact]
    public void Grim_Reapers_Scythe_makes_one_Zombie_however_many_creature_cards_leave()
    {
        var game = Start(second: new Do("P0"));
        Play(game, "Grim Reaper's Scythe", "{2}{B}");
        var first = Bury(game, "One");
        Bury(game, "Two");
        game.MoveToZone(Bury(game, Relic), Zone.Exile);
        game.MoveToZone(Bury(game, Creature("Theirs"), P1), Zone.Exile);
        Settle(game);
        Assert.Empty(Tokens(game));
        Pay(game, Put(game, "Tormod's Crypt", P1), "{T}", by: P1);
        Assert.Equal((Zone.Exile, "2/2 Black Creature Zombie"), (In(game, first), Made(game)));
        Dies(game, Mine(game));
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Grim_Reapers_Scythe_returns_a_creature_that_dies_but_once_more()
    {
        var game = Start(new Do("Relic|Dead|A|B"));
        var it = Enter(game, "Grim Reaper's Scythe");
        var dead = Bury(game, "Dead");
        Mine(game, "A");
        Assert.False(Offered(game, it, "{3}{B}"));
        Mine(game, "B");
        OnlyAsASorcery(game, it, "{3}{B}");
        Pay(game, it, "{3}{B}{T}");
        Assert.Equal((Zone.Battlefield, 1, 0, 1), (In(game, dead), Counters(game, dead, "finality"), On(game, "A") + On(game, "B"), Tokens(game).Count));
        Cast(game, "Murder", P1);
        if (In(game, dead) == Zone.Battlefield)
            Dies(game, dead);
        Assert.Equal(Zone.Exile, In(game, dead));
    }

    [Fact]
    public void Piper_of_the_Swarm_breeds_Rats_and_takes_a_creature_for_good()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Piper of the Swarm", "{1}{B}");
        var foe = Foe(game);
        for (var i = 0; i < 3; i++)
        {
            Assert.False(Offered(game, it, "{2}{B}{B}", "sacrifice"));
            Pay(game, it, "{1}{B}{T}", "create");
            game.Emit(new Untapped(it));
        }
        var theirs = Foe(game, "Their rat", type: "Rat");
        Assert.Equal("1/1 Black Creature Rat; 1/1 Black Creature Rat; 1/1 Black Creature Rat", Made(game));
        Assert.True(Tokens(game).All(x => Has(game, x.Id, "Menace")) && !Has(game, it, "Menace") && !Has(game, theirs, "Menace"));
        Pay(game, it, "{2}{B}{B}{T}", "sacrifice");
        Assert.Equal((P0, 0), (Whose(game, foe), Tokens(game).Count));
        Dies(game, it);
        Next(game, P1);
        Assert.Equal(P0, Whose(game, foe));
    }

    [Fact]
    public void Westvale_Abbey_becomes_Ormendahl_for_five_creatures()
    {
        var game = Start();
        var it = PlayLand(game, "Westvale Abbey // Ormendahl, Profane Prince");
        Assert.Equal("C", TapsFor(game, it));
        Pay(game, it, "{5}{T}", "create");
        Assert.Equal((19, "1/1 White Black Creature Cleric Human"), (Life(game), Made(game)));
        game.Emit(new Untapped(it));
        Some(game, 3, Bear);
        Assert.False(Offered(game, it, "{5}", "transform"));
        Some(game, 1, Bear);
        Assert.True(Offered(game, it, "{5}", "transform"));
        Pool(game, "{5}");
        game.Take(Abilities(game, it).First(x => x.Text.Contains("transform", StringComparison.OrdinalIgnoreCase)), P0);
        Assert.Equal((true, 0, 0), (Tapped(game, it), On(game, "Test Bear"), Tokens(game).Count));
        Settle(game);
        Assert.Equal((false, "9/7 Black Creature Demon"), (Tapped(game, it), Looks(game, it)));
        Assert.All(["Flying", "Lifelink", "Indestructible", "Haste"], x => Assert.True(Has(game, it, x), x));
        Fight(game, [it]);
        Assert.Equal((28, 11), (Life(game), Life(game, P1)));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Dutiful_Griffin_comes_back_for_two_enchantments()
    {
        var game = Start();
        var it = Play(game, "Dutiful Griffin", "{3}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        var idols = Some(game, 1, Idol);
        Put(game, Idol, P1);
        Dies(game, it);
        Assert.False(Offered(game, it, "{2}{W}"));
        idols = [.. idols, .. Some(game, 1, Idol)];
        game.MoveToZone(it, Zone.Battlefield);
        Assert.False(Offered(game, it, "{2}{W}"));
        Dies(game, it);
        Pay(game, it, "{2}{W}");
        Assert.Equal((Zone.Hand, "Graveyard,Graveyard"), (In(game, it), Zones(game, idols)));
    }

    [Fact]
    public void Turntimber_Sower_grows_one_Plant_for_lands_lost_together()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Turntimber Sower", "{2}{G}");
        Cast(game, "Tome Scour");
        Assert.Equal("0/1 Green Creature Plant", Made(game));
        Dies(game, Put(game, "Mountain"));
        Assert.Equal(2, Tokens(game).Count);
        Dies(game, Put(game, "Mountain", P1));
        Dies(game, Put(game, Relic, P0));
        Assert.Equal(2, Tokens(game).Count);
        Wants(game, "Relic|Mountain|Plant|Turntimber Sower");
        Pay(game, it, "{G}");
        Assert.Equal((0, Zone.Graveyard, 1), (Tokens(game).Count, In(game, it), Hand(game)));
        Assert.Equal("Mountain", game.State.Object(game.P0().Hand[0]).Card.Name);
    }

    [Theory]
    [InlineData("3 damage", "P1", 20, 17, "5/5")]
    [InlineData("-4/-4", "Foe", 20, 20, "1/1")]
    [InlineData("gain 5", "", 25, 20, "5/5")]
    public void Breya_brings_two_Thopters_and_has_three_uses_for_them(string mode, string at, int life, int theirs, string foes)
    {
        var game = Start(new Do(at + "|Thopter", says: mode));
        var it = Play(game, "Breya, Etherium Shaper", "{W}{U}{B}{R}");
        Assert.Equal("1/1 Blue Artifact Creature Thopter; 1/1 Blue Artifact Creature Thopter", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
        var foe = Foe(game, power: 5, toughness: 5);
        Pay(game, it, "{2}");
        Assert.Equal((life, theirs, foes, 0, Zone.Battlefield), (Life(game), Life(game, P1), PT(game, foe), Tokens(game).Count, In(game, it)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Goblin_Warrens_makes_three_Goblins_of_two()
    {
        var game = Start();
        var it = Play(game, "Goblin Warrens", "{2}{R}");
        Mine(game, "One", type: "Goblin");
        Mine(game);
        Assert.False(Offered(game, it, "{2}{R}"));
        Mine(game, "Two", type: "Goblin");
        Pay(game, it, "{2}{R}");
        Assert.Equal(("1/1 Red Creature Goblin; 1/1 Red Creature Goblin; 1/1 Red Creature Goblin", 0, 1), (Made(game), On(game, "One") + On(game, "Two"), On(game, "Mine")));
        Pay(game, it, "{2}{R}");
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Keldon_Arsonist_burns_a_land_for_two()
    {
        var game = Start(new Do("Foe|Island|Forest"));
        var it = Play(game, "Keldon Arsonist", "{2}{R}");
        var target = Put(game, "Island", P1);
        Foe(game);
        var mine = Tap(game, Put(game, "Forest"));
        Assert.False(Offered(game, it, "{1}"));
        mine = [.. mine, .. Tap(game, Put(game, "Forest"))];
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, "Graveyard,Graveyard"), (In(game, target), Zones(game, mine)));
    }

    [Fact]
    public void Nemata_turns_their_dead_into_Saprolings_and_feeds_on_these()
    {
        var game = Start(new Do("Saproling"));
        var it = Play(game, "Nemata, Primeval Warden", "{2}{B}{G}");
        Assert.True(Has(game, it, "Reach"));
        var (foe, mine) = (Foe(game), Mine(game));
        Dies(game, foe);
        Dies(game, mine);
        Assert.Equal((Zone.Exile, Zone.Graveyard, "1/1 Green Creature Saproling"), (In(game, foe), In(game, mine), Made(game)));
        Assert.False(Offered(game, it, "{1}{B}", "draw"));
        Pay(game, it, "{G}", "+2/+2");
        Assert.Equal(("5/6", 0), (PT(game, it), Tokens(game).Count));
        Dies(game, Foe(game));
        Dies(game, Foe(game));
        Pay(game, it, "{1}{B}", "draw");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, it));
    }

    [Fact]
    public void Olivia_pays_her_outlaws_once_a_strike_and_grows_all_yours()
    {
        var game = Start();
        var it = Play(game, "Olivia, Opulent Outlaw", "{1}{R}{W}{B}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        var (pirate, rogue, bear, foe) = (Mine(game, "Pirate", type: "Pirate"), Mine(game, "Rogue", type: "Rogue"), Mine(game), Foe(game));
        Fight(game, [bear]);
        Assert.Empty(Tokens(game));
        Fight(game, [pirate, rogue]);
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Fight(game, [it]);
        Assert.Equal((2, 23), (Tokens(game).Count, Life(game)));
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}");
        Assert.Equal((0, "5/5", "4/4", "4/4", "2/2"), (Tokens(game).Count, PT(game, it), PT(game, bear), PT(game, rogue), PT(game, foe)));
    }

    [Fact]
    public void Scion_of_Opulence_leaves_Treasure_and_sells_artifacts_for_a_card()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Scion of Opulence", "{2}{R}");
        Dies(game, Put(game, Creature("Token", type: "Vampire") with { IsToken = true }, P0));
        Dies(game, Foe(game, type: "Vampire"));
        Dies(game, Mine(game));
        Assert.Empty(Tokens(game));
        Dies(game, Mine(game, "Kin", type: "Vampire"));
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Tap(game, Tokens(game)[0].Id);
        Some(game, 2, Relic);
        var card = Top(game, "Shock");
        Pay(game, it, "{R}");
        Assert.Equal((0, 1), (On(game, "Relic"), Tokens(game).Count));
        Dies(game, it);
        Assert.Equal(2, Tokens(game).Count);
        Lent(game, card);
    }

    [Fact]
    public void Whisper_raises_a_creature_for_herself_and_another()
    {
        var game = Start(new Do("Relic|Dead"));
        var it = Play(game, "Whisper, Blood Liturgist", "{3}{B}");
        var (mine, dead) = (Mine(game), Bury(game, "Dead"));
        Bury(game, Relic);
        Pay(game, it, "{T}", settle: false);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, it, mine, dead));
        Settle(game);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, it, mine, dead));
    }

    [Fact]
    public void Time_Sieve_gives_the_next_turn_for_five_artifacts()
    {
        var game = Start();
        var it = Play(game, "Time Sieve", "{U}{B}");
        Some(game, 3, Relic);
        Put(game, Relic, P1);
        Assert.False(Offered(game, it));
        Put(game, Robot, P0);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, 0, 1, P0), (In(game, it), On(game, "Relic"), game.ExtraTurns.Count, game.ExtraTurns.Peek()));
    }

    [Fact]
    public void Kuldotha_Forgemaster_fetches_an_artifact_for_three()
    {
        var game = Start(new Do("Bear|Colossus"));
        var it = Play(game, "Kuldotha Forgemaster", "{5}");
        var (colossus, bear) = (Shelve(game, Thing("Colossus", "{9}", "Artifact")), Shelve(game, Creature("Bear")));
        Some(game, 1, Relic);
        Mine(game);
        Assert.False(Offered(game, it));
        Some(game, 1, Relic);
        Pay(game, it, "{T}");
        Assert.Equal(("Graveyard,Battlefield,Library", true), (Zones(game, it, colossus, bear), Shuffled(game)));
    }

    [Fact]
    public void Tamiyos_Journal_investigates_and_finds_a_card_for_three_Clues()
    {
        var game = Start(new Do("Wish"));
        var it = Play(game, "Tamiyo's Journal", "{5}");
        var wish = Shelve(game, Creature("Wish"));
        Next(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Next(game, P0, Step.Upkeep);
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Colorless Artifact Clue; Colorless Artifact Clue", Made(game));
        Assert.False(Offered(game, it));
        var wrench = Put(game, Relic with { Name = "Wrench", Subtypes = ["Clue"] }, P0);
        Pay(game, it, "{T}");
        Assert.Equal(("Hand,Graveyard", 0, 1, true), (Zones(game, wish, wrench), Tokens(game).Count, Hand(game), Shuffled(game)));
    }

    [Theory]
    [InlineData(Zone.Library)]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void Dark_Supplicant_calls_the_Scion_of_Darkness_from_anywhere(Zone from)
    {
        var game = Start(new Do("Scion of Darkness"));
        var it = Play(game, "Dark Supplicant", "{B}");
        var scion = Put(game, "Scion of Darkness", P0, from);
        Mine(game, "Priest", type: "Cleric");
        Mine(game);
        Assert.False(Offered(game, it));
        Mine(game, "Priest", type: "Cleric");
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, 0, 1), (In(game, scion), In(game, it), On(game, "Priest"), On(game, "Mine")));
        if (from == Zone.Library)
            Assert.True(Shuffled(game));
    }

    [Fact]
    public void Hedron_Detonator_pings_for_artifacts_and_blows_two_up_for_a_card()
    {
        var game = Start();
        var it = Play(game, "Hedron Detonator", "{2}{R}");
        Put(game, Relic, P1);
        Mine(game);
        Settle(game);
        Assert.Equal(20, Life(game, P1));
        Some(game, 1, Relic);
        Settle(game);
        Assert.Equal(19, Life(game, P1));
        Assert.False(Offered(game, it));
        Make(game, "Treasure");
        Assert.Equal((18, 20), (Life(game, P1), Life(game)));
        var card = Top(game, "Shock");
        Pay(game, it, "{T}");
        Assert.Equal(0, On(game, "Relic") + Tokens(game).Count);
        Lent(game, card);
    }

    [Fact]
    public void Eldrazi_Ravager_annihilates_cycles_and_comes_back_for_two_Eldrazi()
    {
        var game = Start();
        var it = Put(game, "Eldrazi Ravager", P0, Zone.Hand);
        Assert.False(Castable(game, it, "{G}{G}{G}{G}{G}{G}"));
        Assert.True(Castable(game, it, "{G}{G}{G}{G}{G}{C}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        var land = Put(game, "Plains", P1);
        Fight(game, [it]);
        Assert.Equal((Zone.Graveyard, 14), (In(game, land), Life(game, P1)));
        var kin = Some(game, 2, Creature("Kin", type: "Eldrazi"));
        Assert.Empty(Abilities(game, it));
        Dies(game, it);
        Pay(game, it);
        Assert.Equal("Hand,Graveyard,Graveyard", Zones(game, it, kin[0], kin[1]));
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("Artifact", "", "", true)]
    [InlineData("Creature", "Legendary", "", true)]
    [InlineData("Enchantment", "", "Saga", true)]
    [InlineData("Creature", "", "", false)]
    public void Samwise_feeds_on_company_and_brings_history_back(string type, string super, string sub, bool offered)
    {
        var game = Start(new Do("Old"));
        var it = Play(game, "Samwise Gamgee", "{G}{W}");
        Assert.Empty(Tokens(game));
        Make(game, "Treasure");
        game.CreateToken(new TokenSpec(Types: ["Creature"], Power: new Fixed(1), Toughness: new Fixed(1)), P0);
        Settle(game);
        Cast(game, Bear with { Keywords = ["Flash"] }, P1);
        Assert.Equal(0, On(game, "Food"));
        for (var i = 1; i <= 3; i++)
        {
            Assert.False(Offered(game, it));
            Cast(game, Bear);
            Assert.Equal(i, On(game, "Food"));
        }
        var old = Bury(game, Thing("Old", "{2}", type) with { Supertypes = super == "" ? [] : [super], Subtypes = sub == "" ? [] : [sub] });
        Assert.Equal(offered, Offered(game, it));
        if (!offered)
            return;
        Pay(game, it);
        Assert.Equal((Zone.Hand, 0), (In(game, old), On(game, "Food")));
    }

    [Fact]
    public void Magda_the_Hoardmaster_is_paid_for_one_crime_a_turn()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Magda, the Hoardmaster", "{1}{R}");
        Cast(game, "Shock");
        Assert.Empty(Tokens(game));
        Wants(game, "P1");
        Cast(game, "Shock");
        Assert.Equal((1, true), (On(game, "Treasure"), Tokens(game)[0].Tapped));
        Cast(game, "Shock");
        Assert.Equal(1, On(game, "Treasure"));
        Next(game, P1);
        Cast(game, "Shock");
        Assert.Equal(2, On(game, "Treasure"));
        Next(game, P0);
        Assert.False(Offered(game, it));
        Make(game, "Treasure");
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal("4/4 Red Creature Dragon Scorpion", Made(game));
        Assert.Equal((true, true), (Has(game, Tokens(game)[0].Id, "Flying"), Has(game, Tokens(game)[0].Id, "Haste")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Kellogg_holds_a_creature_as_long_as_you_have_him(bool goneFirst)
    {
        var game = Start(new Do("Foe"));
        var it = Cast(game, "Kellogg, Dangerous Mind");
        var foe = Put(game, Creature("Foe"), P1);
        Assert.Equal((true, true), (Has(game, it, "FirstStrike"), Has(game, it, "Haste")));
        Fight(game, [it]);
        Assert.Equal((17, "Colorless Artifact Treasure"), (Life(game, P1), Made(game)));
        Make(game, "Treasure", 3);
        Begin(game, Step.Main1);
        Assert.False(Offered(game, it));
        Make(game, "Treasure");
        OnlyAsASorcery(game, it, "");
        Pay(game, it, settle: false);
        Assert.Empty(Tokens(game));
        if (goneFirst)
            game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(goneFirst ? P1 : P0, Whose(game, foe));
        if (goneFirst)
            return;
        Next(game, P1);
        Assert.Equal(P0, Whose(game, foe));
        Dies(game, it);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Torpid_Moloch_wakes_for_three_lands()
    {
        var game = Start();
        var it = Play(game, "Torpid Moloch", "{R}");
        var lands = new[] { Put(game, "Forest"), Put(game, "Forest"), Put(game, "Forest") };
        Assert.False(Attacks(game, it));
        Begin(game, Step.Main1);
        Pay(game, it);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, lands));
        Assert.True(Attacks(game, it));
        Next(game, P0);
        Assert.False(Attacks(game, it));
        Assert.False(Offered(game, it));
    }

    /// <summary>What a creature is hurt by: a green creature, a red one, a colorless artifact.</summary>
    static string HurtBy(Game game, ObjectId id)
    {
        var hurts = "";
        foreach (var source in new[] { Creature("Green"), Creature("Red", cost: "{R}"), Relic })
        {
            var before = Damage(game, id);
            Hit(game, Put(game, source, P1), id, 1);
            if (Damage(game, id) > before)
                hurts += source.Name + " ";
        }
        return hurts.Trim();
    }

    [Theory]
    [InlineData("artifacts", "Green Red")]
    [InlineData("red", "Green Relic")]
    public void Jeweled_Spirit_is_safe_from_artifacts_or_a_color(string says, string hurt)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Jeweled Spirit", "{3}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Put(game, "Forest");
        Assert.False(Offered(game, it));
        Put(game, "Forest");
        Pay(game, it);
        Count(game, it, "+1/+1", 5);
        Assert.Equal((hurt, 0), (HurtBy(game, it), On(game, "Forest")));
        Next(game, P1);
        Assert.Contains(says == "red" ? "Red" : "Relic", HurtBy(game, it));
    }

    [Theory]
    [InlineData("Wyrm")]
    [InlineData("Relic")]
    public void Magda_Brazen_Outlaw_is_paid_by_tapped_Dwarves_and_finds_a_treasure(string found)
    {
        var game = Start(new Do("Bear|" + found));
        var it = Play(game, "Magda, Brazen Outlaw", "{1}{R}");
        var (dwarf, bear) = (Mine(game, "Dwarf", type: "Dwarf"), Mine(game));
        Assert.Equal(("2/1", "3/2", "2/2"), (PT(game, it), PT(game, dwarf), PT(game, bear)));
        Fight(game, [it, dwarf, bear]);
        Assert.Equal("Colorless Artifact Treasure; Colorless Artifact Treasure", Made(game));
        Make(game, "Treasure", 2);
        Assert.False(Offered(game, it));
        Make(game, "Treasure");
        var cards = new[] { Shelve(game, Creature("Bear")), Shelve(game, Creature(found, type: "Dragon") with { Types = found == "Relic" ? ["Artifact"] : ["Creature"] }) };
        Pay(game, it);
        Assert.Equal(("Library,Battlefield", 0, true), (Zones(game, cards), Tokens(game).Count, Shuffled(game)));
    }

    [Fact]
    public void Fungal_Plots_grows_Saprolings_from_the_dead_and_life_from_these()
    {
        var game = Start(new Do("Dead|Saproling"));
        var it = Play(game, "Fungal Plots", "{1}{G}");
        var relic = Bury(game, Relic);
        Assert.False(Offered(game, it, "{1}{G}"));
        var dead = new[] { Bury(game, "Dead"), Bury(game, "Dead") };
        Pay(game, it, "{1}{G}", "create");
        Assert.Equal("1/1 Green Creature Saproling", Made(game));
        Assert.False(Offered(game, it, "", "sacrifice"));
        Pay(game, it, "{1}{G}", "create");
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, dead[0], dead[1], relic));
        Pay(game, it, "", "draw");
        Assert.Equal((22, 1, 0), (Life(game), Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Falkenrath_Forebear_drinks_blood_and_returns_for_two()
    {
        var game = Start();
        var it = Play(game, "Falkenrath Forebear", "{2}{B}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal((17, "Colorless Artifact Blood"), (Life(game, P1), Made(game)));
        Hit(game, it, P1, 1, combat: false);
        Assert.Single(Tokens(game));
        game.Emit(new Untapped(it));
        var foe = Foe(game);
        Next(game, P1);
        Assert.False(Blocks(game, foe, it));
        Dies(game, it);
        Assert.False(Offered(game, it, "{B}"));
        Make(game, "Blood");
        Pay(game, it, "{B}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Tokens(game).Count));
        Assert.False(Offered(game, it, "{B}"));
    }

    [Fact]
    public void Shadowborn_Apostles_six_together_call_a_Demon()
    {
        var game = Start(new Do("Bear|Fiend"));
        var it = Play(game, "Shadowborn Apostle", "{B}");
        var cards = new[] { Shelve(game, Creature("Bear")), Shelve(game, Creature("Fiend", 6, 6, "Demon")) };
        Some(game, 4, Named("Shadowborn Apostle"));
        Mine(game);
        Assert.False(Offered(game, it, "{B}"));
        Some(game, 1, Named("Shadowborn Apostle"));
        Pay(game, it, "{B}");
        Assert.Equal((0, 1, "Library,Battlefield", true), (On(game, "Shadowborn Apostle"), On(game, "Mine"), Zones(game, cards), Shuffled(game)));
    }

    [Fact]
    public void Deathless_Behemoth_returns_for_two_Eldrazi_Scions()
    {
        var game = Start();
        var it = Play(game, "Deathless Behemoth", "{6}");
        Fight(game, [it]);
        Assert.Equal((14, false), (Life(game, P1), Tapped(game, it)));
        Dies(game, it);
        Some(game, 2, Creature("Titan", type: "Eldrazi"));
        Some(game, 2, Creature("Heir", type: "Scion"));
        var scion = Creature("Small", 1, 1) with { Subtypes = ["Eldrazi", "Scion"] };
        Some(game, 1, scion);
        Assert.False(Offered(game, it));
        Some(game, 1, scion);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal((Zone.Hand, 0, 2, 2), (In(game, it), On(game, "Small"), On(game, "Titan"), On(game, "Heir")));
    }

    [Theory]
    [InlineData("blood")]
    [InlineData("clue")]
    [InlineData("food")]
    public void Transmutation_Font_makes_the_token_chosen(string kind)
    {
        var game = Start(new Do(says: kind));
        var it = Play(game, "Transmutation Font", "{5}");
        Pay(game, it, "{T}", "create");
        Assert.Equal("Colorless Artifact " + kind, Made(game), ignoreCase: true);
    }

    [Theory]
    [InlineData("Blood|Food|Clue", "", true)]
    [InlineData("Blood|Food|Food|Food", "", false)]
    [InlineData("Blood|Food", "Relic", false)]
    public void Transmutation_Font_melts_three_tokens_of_different_names_down(string tokens, string card, bool offered)
    {
        var game = Start(new Do("Bear|Colossus"));
        var it = Enter(game, "Transmutation Font");
        foreach (var token in tokens.Split('|'))
            Make(game, token);
        if (card != "")
            Put(game, Relic, P0);
        var cards = new[] { Shelve(game, Creature("Bear")), Shelve(game, Thing("Colossus", "{9}", "Artifact")) };
        Assert.Equal(offered, Offered(game, it, "{3}", "sacrifice"));
        if (!offered)
            return;
        OnlyAsASorcery(game, it, "{3}", "sacrifice");
        Make(game, "Food");
        Pay(game, it, "{3}{T}", "sacrifice");
        Assert.Equal(("Library,Battlefield", "Colorless Artifact Food", true), (Zones(game, cards), Made(game), Shuffled(game)));
    }

    [Theory]
    [InlineData("Ogre", 20)]
    [InlineData("Bear", 19)]
    public void Tomb_of_Urami_hurts_without_an_Ogre(string type, int life)
    {
        var game = Start();
        var it = PlayLand(game, "Tomb of Urami");
        Mine(game, type: type);
        Foe(game, type: "Ogre");
        Assert.Equal((1, life), (Black(game, it), Life(game)));
    }

    [Fact]
    public void Tomb_of_Urami_gives_all_lands_for_Urami()
    {
        var game = Start();
        var it = PlayLand(game, "Tomb of Urami");
        var lands = Tap(game, Put(game, "Forest"), Put(game, "Mountain"));
        var theirs = Put(game, "Plains", P1);
        Pay(game, it, "{2}{B}{B}{T}", "create");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield", "5/5 Black Creature Demon Spirit"), (Zones(game, it, lands[0], lands[1], theirs), Made(game)));
        var urami = Tokens(game)[0].Id;
        Assert.Equal(("Urami", true, true), (game.State.Object(urami).Card.Name, Has(game, urami, "Flying"), Now(game, urami).Supertypes.Contains("Legendary")));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Radiant_Lotus_gives_three_mana_an_artifact_to_the_player_aimed_at(string at)
    {
        var game = Start(new Do(at + "|Relic", says: "red"));
        var it = Play(game, "Radiant Lotus", "{6}");
        Some(game, 2, Relic);
        Pay(game, it, "{T}");
        var (gets, other) = at == "P1" ? (game.P1(), game.P0()) : (game.P0(), game.P1());
        Assert.Equal((6, 6, 0, 0), (gets.Pool.Of(Color.Red), gets.Pool.Total, other.Pool.Total, On(game, "Relic")));
    }

    [Fact]
    public void Champion_of_Stray_Souls_trades_the_living_for_the_dead()
    {
        var game = Start(new Do("DeadA|DeadB|MineA|MineB", number: 2));
        var it = Play(game, "Champion of Stray Souls", "{4}{B}{B}");
        var living = new[] { Mine(game, "MineA"), Mine(game, "MineB"), Mine(game, "MineC") };
        var dead = new[] { Bury(game, "DeadA"), Bury(game, "DeadB"), Bury(game, "DeadC") };
        Assert.False(Offered(game, it, "{5}{B}{B}", "on top"));
        Pay(game, it, "{3}{B}{B}{T}", "return");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "Battlefield,Battlefield,Graveyard", Zone.Battlefield), (Zones(game, living), Zones(game, dead), In(game, it)));
        Dies(game, it);
        Pay(game, it, "{5}{B}{B}", "on top");
        Assert.Equal((Zone.Library, it), (In(game, it), game.P0().Library[0]));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Krav_finds_Regna_for_a_player_who_wants_her(string at)
    {
        var game = Start(new Do(at), new Do("Regna, the Redeemer"));
        var who = at == "P1" ? P1 : P0;
        var regna = Put(game, "Regna, the Redeemer", who, Zone.Library);
        Play(game, "Krav, the Unredeemed", "{4}{B}");
        Assert.Equal((Zone.Hand, true), (In(game, regna), Shuffled(game, who)));
    }

    [Fact]
    public void Krav_leaves_Regna_where_the_player_says_no()
    {
        var game = Start(new Do("P1"), new Do("none", yes: false, few: true));
        var regna = Put(game, "Regna, the Redeemer", P1, Zone.Library);
        Play(game, "Krav, the Unredeemed", "{4}{B}");
        Assert.Equal(Zone.Library, In(game, regna));
    }

    [Theory]
    [InlineData("P1|Mine", 2)]
    [InlineData("P1|Krav, the Unredeemed|Mine", 0)]
    public void Krav_draws_and_heals_for_what_is_given_up(string wants, int grows)
    {
        var game = Start(new Do(wants, number: 2));
        var it = Enter(game, "Krav, the Unredeemed");
        Some(game, 3, Creature("Mine"));
        Pay(game, it, "{B}");
        Assert.Equal((2, 22, 0, 20, grows, grows > 0 ? 1 : 2), (Hand(game, P1), Life(game, P1), Hand(game), Life(game), Counters(game, it), On(game, "Mine")));
    }

    [Theory]
    [InlineData(7, true, 3, 1)]
    [InlineData(2, true, 1, 2)]
    [InlineData(7, false, 1, 7)]
    public void Insatiable_Frugivore_digs_up_Food_three_cards_at_a_time(int cards, bool yes, int foods, int left)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < cards; i++)
            Bury(game, "Dead");
        Play(game, "Insatiable Frugivore", "{3}{B}");
        Assert.Equal((foods, left), (On(game, "Food"), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(2, "4/4", "4/2")]
    [InlineData(0, "2/4", "2/2")]
    public void Insatiable_Frugivore_frightens_with_as_much_Food_as_is_eaten(int eaten, string pt, string others)
    {
        var game = Start(new Do(number: eaten));
        var it = Enter(game, "Insatiable Frugivore");
        Make(game, "Food", 2);
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{3}{B}");
        Assert.Equal((3 - eaten, pt, others, "2/2"), (On(game, "Food"), PT(game, it), PT(game, mine), PT(game, foe)));
        Assert.Equal((true, true, false), (Has(game, it, "Menace"), Has(game, mine, "Menace"), Has(game, foe, "Menace")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Menace")));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Springjack_Pasture_breeds_Goats_for_mana_and_life(int given)
    {
        var game = Start(new Do(number: given, says: "black"));
        var it = PlayLand(game, "Springjack Pasture");
        Assert.Contains("C", TapsFor(game, it));
        Pay(game, it, "{4}{T}", "create");
        Assert.Equal("0/1 White Creature Goat", Made(game));
        game.Emit(new Untapped(it));
        Some(game, 2, Creature("Goat", type: "Goat"));
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == it && x.Text.Contains("goat", StringComparison.OrdinalIgnoreCase) && x.Text.Contains("add", StringComparison.OrdinalIgnoreCase)), P0);
        game.TapsForManaByHand = [];
        Assert.Empty(game.State.Stack);
        Assert.Equal((given, given, 20 + given, 3 - given), (game.P0().Pool.Of(Color.Black), game.P0().Pool.Total, Life(game), On(game, "Goat")));
    }

    // ---- Another thing sacrificed ---------------------------------------------------------------------------

    [Theory]
    [InlineData("Legion Extruder", "{2}", "golem", "Artifact")]
    [InlineData("Brion Stoutarm", "{R}", "", "Creature")]
    [InlineData("Tavern Scoundrel", "{1}", "", "Enchantment")]
    [InlineData("Compleated Huntmaster", "{1}", "", "Creature")]
    [InlineData("Compleated Huntmaster", "{1}", "", "Artifact")]
    [InlineData("Qarsi High Priest", "{1}{B}", "", "Creature")]
    [InlineData("Dina, Essence Brewer", "{2}", "", "Creature")]
    [InlineData("Shadowheart, Dark Justiciar", "{1}{B}", "", "Creature")]
    [InlineData("Aron, Benalia's Ruin", "{W}{B}", "", "Creature")]
    [InlineData("Repurposing Bay", "{2}", "", "Artifact")]
    [InlineData("Shadow-Rite Priest", "{3}{B}{B}", "", "Cleric")]
    [InlineData("Cirith Ungol Patrol", "{1}", "", "Creature")]
    [InlineData("Bushmeat Poacher", "{1}", "", "Creature")]
    [InlineData("June, Bounty Hunter", "{1}", "", "Creature")]
    [InlineData("Junk Jet", "{3}", "double", "Artifact")]
    [InlineData("Ayli, Eternal Pilgrim", "{1}", "gain", "Creature")]
    [InlineData("Legion Vanguard", "{1}", "", "Creature")]
    [InlineData("Junkyard Genius", "{1}{B}{R}", "", "Creature")]
    [InlineData("Junkyard Genius", "{1}{B}{R}", "", "Artifact")]
    [InlineData("Dina, Soul Steeper", "{1}", "", "Creature")]
    [InlineData("Lord of the Forsaken", "{B}", "mill", "Creature")]
    [InlineData("Novice Dissector", "{1}", "", "Creature")]
    [InlineData("Agency Coroner", "{2}{B}", "", "Creature")]
    [InlineData("Thallid Omnivore", "{1}", "", "Creature")]
    [InlineData("Stormclaw Rager", "{1}", "", "Creature")]
    [InlineData("Stormclaw Rager", "{1}", "", "Artifact")]
    [InlineData("Ecstatic Awakener // Awoken Demon", "{2}{B}", "", "Creature")]
    [InlineData("Blood Host", "{1}{B}", "", "Creature")]
    [InlineData("Bontu the Glorified", "{1}{B}", "", "Creature")]
    [InlineData("Hungering Puppetbeast", "{1}", "", "Artifact")]
    [InlineData("Skophos Warleader", "{R}", "", "Creature")]
    [InlineData("Skophos Warleader", "{R}", "", "Enchantment")]
    [InlineData("Edgar, Ancient Bloodlord", "{2}", "", "Creature")]
    [InlineData("Edgar, Ancient Bloodlord", "{2}", "", "Planeswalker")]
    [InlineData("Chained Brute", "{1}", "", "Creature")]
    [InlineData("Ayara, Widow of the Realm // Ayara, Furnace Queen", "", "", "Creature")]
    [InlineData("Ayara, Widow of the Realm // Ayara, Furnace Queen", "", "", "Artifact")]
    [InlineData("Orc General", "", "", "Goblin")]
    [InlineData("Orc General", "", "", "Orc")]
    [InlineData("Scourge of Skola Vale", "", "", "Creature")]
    [InlineData("Wight of the Reliquary", "", "", "Creature")]
    [InlineData("Prime Speaker Vannifar", "", "", "Creature")]
    [InlineData("Technodrome", "", "", "Artifact")]
    [InlineData("Acolyte of Aclazotz", "", "", "Creature")]
    [InlineData("Acolyte of Aclazotz", "", "", "Artifact")]
    [InlineData("Memorial Vault", "", "", "Artifact")]
    [InlineData("Bogardan Dragonheart", "", "", "Creature")]
    [InlineData("Butcher of the Horde", "", "", "Creature")]
    [InlineData("Corpse Blockade", "", "", "Creature")]
    [InlineData("Cartel Aristocrat", "", "", "Creature")]
    public void Another_is_neither_itself_nor_theirs_nor_of_another_kind(string name, string mana, string text, string kind)
    {
        var game = Start(second: new Do("none"));
        var it = Put(game, name);
        CardDefinition Of(string type) => type switch
        {
            "Creature" => Creature("Food"),
            "Goblin" or "Orc" or "Cleric" => Creature("Food", type: type),
            _ => Thing("Food", "{2}", type),
        };
        if (kind == "Creature" && name == "Ayli, Eternal Pilgrim")
            Living(game, 20);
        Put(game, Of(kind), P1);
        if (name != "Tavern Scoundrel")
            Put(game, "Forest");
        if (kind != "Enchantment" && name != "Skophos Warleader")
            Put(game, Idol, P0);
        if (name is "Shadow-Rite Priest" or "Orc General")
            Mine(game, "Wrong");
        else if (kind == "Artifact" && name is "Legion Extruder" or "Repurposing Bay" or "Junk Jet" or "Hungering Puppetbeast" or "Technodrome" or "Memorial Vault")
            Mine(game, "Wrong");
        Tap(game, [.. game.State.Battlefield.Where(x => x.Id != it && x.Controller == P0).Select(x => x.Id)]);
        Assert.False(Offered(game, it, mana, text));
        var food = Put(game, Of(kind), P0);
        Assert.True(Offered(game, it, mana, text));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == it && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), P0);
        Assert.Equal(Zone.Graveyard, In(game, food));
    }

    static ObjectId Feed(Game game, int power = 3, int toughness = 4, string type = "Bear", string cost = "{1}{G}") => Mine(game, "Meal", power, toughness, type, cost);

    [Fact]
    public void Legion_Extruder_burns_and_makes_Golems_of_artifacts()
    {
        var game = Start(new Do("P1|Relic"));
        var it = Play(game, "Legion Extruder", "{1}{R}");
        Assert.Equal(18, Life(game, P1));
        Some(game, 1, Relic);
        Pay(game, it, "{2}{T}");
        Assert.Equal(("3/3 Colorless Artifact Creature Golem", 0), (Made(game), On(game, "Relic")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Brion_Stoutarm_hurls_a_creature_with_lifelink(bool gone)
    {
        var game = Start(new Do("P1|Meal"));
        var it = Play(game, "Brion Stoutarm", "{2}{R}{W}");
        Assert.True(Has(game, it, "Lifelink"));
        Count(game, Feed(game), "+1/+1", 1);
        Pay(game, it, "{R}{T}", settle: false);
        if (gone)
            game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((16, 24, 0), (Life(game, P1), Life(game), On(game, "Meal")));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Tavern_Scoundrel_wagers_a_permanent(bool won, int treasures)
    {
        var game = Start();
        var it = Play(game, "Tavern Scoundrel", "{1}{R}");
        var land = Tap(game, Put(game, "Forest"))[0];
        while (game.Rng.Copy().Next(2) == 0 != won)
            game.Rng.Next();
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Graveyard, treasures), (In(game, land), On(game, "Treasure")));
    }

    [Fact]
    public void Compleated_Huntmaster_incubates_three()
    {
        var game = Start();
        var it = Play(game, "Compleated Huntmaster", "{2}{B}");
        Feed(game);
        Pay(game, it, "{1}{T}");
        var egg = Token(game, "Incubator");
        Assert.Equal((3, "Colorless Artifact Incubator"), (Counters(game, egg), Looks(game, egg)));
        Pay(game, egg, "{2}");
        Assert.Equal("3/3 Colorless Artifact Creature Phyrexian", Looks(game, egg));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Qarsi_High_Priest_manifests_the_top_card(bool creature)
    {
        var game = Start();
        var it = Play(game, "Qarsi High Priest", "{B}");
        Feed(game);
        var card = Top(game, creature ? Creature("Giant", 5, 5, cost: "{2}{R}") : Relic);
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((Zone.Battlefield, true, "2/2 Colorless Creature"), (In(game, card), game.State.Object(card).FaceDown, Looks(game, card)));
        TurnFaceUp Up(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<TurnFaceUp>().SingleOrDefault(x => x.Permanent == card);
        }
        Assert.Null(Up("{3}"));
        Assert.Equal(creature, Up("{2}{R}") is not null);
        if (!creature)
            return;
        game.Take(Up("{2}{R}"), P0);
        Assert.Equal(("5/5 Red Creature Bear", 0), (Looks(game, card), game.P0().Pool.Total));
    }

    [Fact]
    public void Dina_Essence_Brewer_brews_power_into_life_and_counters_and_draws_once_a_turn()
    {
        var game = Start(new Do("Dina, Essence Brewer|Meal"));
        var it = Play(game, "Dina, Essence Brewer", "{1}{B}{G}");
        Count(game, Feed(game), "+1/+1", 1);
        Pay(game, it, "{2}{T}");
        Assert.Equal((1, 24, "6/7", 0), (Hand(game), Life(game), PT(game, it), On(game, "Meal")));
        Feed(game);
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{T}");
        Assert.Equal((1, 27, "9/10"), (Hand(game), Life(game), PT(game, it)));
        Next(game, P1);
        Dies(game, Feed(game));
        Assert.Equal(1, Hand(game));
        Feed(game);
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{T}");
        Assert.Equal((2, 30), (Hand(game), Life(game)));
    }

    [Fact]
    public void Shadowheart_draws_for_the_power_given_up()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Shadowheart, Dark Justiciar", "{3}{B}");
        Count(game, Feed(game), "+1/+1", 1);
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((4, 0), (Hand(game), On(game, "Meal")));
    }

    [Fact]
    public void Aron_strengthens_all_for_one()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Aron, Benalia's Ruin", "{W}{W}{B}");
        var (mine, foe, second) = (Mine(game), Foe(game), Foe(game, "Second"));
        Assert.False(Blocks(game, it, foe));
        Assert.True(Blocks(game, it, foe, second));
        Begin(game, Step.Main2);
        Feed(game);
        Pay(game, it, "{W}{B}{T}");
        Assert.Equal(("4/4", "3/3", "2/2"), (PT(game, it), PT(game, mine), PT(game, foe)));
    }

    [Fact]
    public void Repurposing_Bay_finds_an_artifact_one_dearer()
    {
        var game = Start(new Do("A|D|B|C"));
        var it = Play(game, "Repurposing Bay", "{2}{U}");
        Put(game, Thing("Old", "{X}{2}", "Artifact"), P0);
        var cards = new[] { Shelve(game, Thing("A", "{2}", "Artifact")), Shelve(game, Thing("B", "{3}", "Artifact")), Shelve(game, Thing("C", "{4}", "Artifact")), Shelve(game, Creature("D", cost: "{2}{G}")) };
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}{T}");
        Assert.Equal(("Library,Battlefield,Library,Library", 0, true), (Zones(game, cards), On(game, "Old"), Shuffled(game)));
    }

    [Fact]
    public void Fiend_Artisan_grows_with_the_dead_and_finds_what_X_pays_for()
    {
        var game = Start(new Do("Three|Two|Meal", number: 2));
        var it = Put(game, "Fiend Artisan", P0, Zone.Hand);
        Assert.False(Castable(game, it, "{R}{B}"));
        Assert.True(Castable(game, it, "{G}{G}"));
        Assert.True(Castable(game, it, "{B}{G}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Bury(game, "Dead");
        Bury(game, Relic);
        Bury(game, Creature("Theirs"), P1);
        Assert.Equal("2/2", PT(game, it));
        Assert.False(Offered(game, it, "{2}{G}"));
        var cards = new[] { Shelve(game, Creature("Two")), Shelve(game, Creature("Three", cost: "{2}{G}")) };
        Feed(game);
        Assert.False(Offered(game, it, "{2}{R}"));
        OnlyAsASorcery(game, it, "{2}{G}");
        Spend(game, it, "{2}{G}");
        Assert.Equal(("Battlefield,Library", "3/3", 0, true, true), (Zones(game, cards), PT(game, it), On(game, "Meal"), Tapped(game, it), Shuffled(game)));
    }

    [Fact]
    public void Shadow_Rite_Priest_leads_Clerics_and_trades_one_for_a_black_creature()
    {
        var game = Start(new Do("Green|Night|Black|Cleric"));
        var it = Play(game, "Shadow-Rite Priest", "{1}{B}");
        var (cleric, bear, theirs) = (Mine(game, "Cleric", type: "Cleric"), Mine(game), Foe(game, type: "Cleric"));
        Assert.Equal(("2/2", "3/3", "2/2", "2/2"), (PT(game, it), PT(game, cleric), PT(game, bear), PT(game, theirs)));
        var cards = new[] { Shelve(game, Creature("Green")), Shelve(game, Thing("Night", "{B}", "Enchantment")), Shelve(game, Creature("Black", cost: "{7}{B}")) };
        Pay(game, it, "{3}{B}{B}{T}");
        Assert.Equal(("Library,Library,Battlefield", Zone.Graveyard, true), (Zones(game, cards), In(game, cleric), Shuffled(game)));
    }

    [Fact]
    public void Cirith_Ungol_Patrol_turns_a_creature_into_a_card_and_Food()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Cirith Ungol Patrol", "{4}{B}");
        Feed(game);
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, "Colorless Artifact Food", 0), (Hand(game), Made(game), On(game, "Meal")));
        Pay(game, Token(game, "Food"), "{2}{T}");
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Bushmeat_Poacher_gains_the_toughness_and_draws_one()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Bushmeat Poacher", "{3}{B}");
        Count(game, Feed(game), "+1/+1", 1);
        Pay(game, it, "{1}{T}");
        Assert.Equal((25, 1), (Life(game), Hand(game)));
    }

    [Fact]
    public void June_slips_by_after_two_cards_and_makes_Clues_in_your_turn()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "June, Bounty Hunter", "{1}{B}");
        var foe = Foe(game);
        game.Draw(P0, 1);
        Assert.True(Blocks(game, it, foe));
        Begin(game, Step.Main2);
        game.Draw(P0, 1);
        Assert.False(Blocks(game, it, foe));
        Feed(game);
        Next(game, P1);
        Assert.False(Offered(game, it, "{1}"));
        Next(game, P0, Step.Upkeep);
        Assert.True(Blocks(game, it, foe));
        Pay(game, it, "{1}");
        Assert.Equal(("Colorless Artifact Clue", 0), (Made(game), On(game, "Meal")));
    }

    [Fact]
    public void Junk_Jet_brings_Junk_and_doubles_its_bearers_power()
    {
        var game = Start(new Do("Mine|Junk"));
        var it = Play(game, "Junk Jet", "{1}{R}");
        Assert.Equal("Colorless Artifact Junk", Made(game));
        var (mine, other) = (Mine(game, power: 3), Mine(game, "Other"));
        Pay(game, it, "{1}", "equip");
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
        Pay(game, it, "{3}", "double");
        Assert.Equal(("6/2", "2/2", 0), (PT(game, mine), PT(game, other), Tokens(game).Count));
        Some(game, 1, Relic);
        Pay(game, it, "{3}", "double");
        Assert.Equal("12/2", PT(game, mine));
        Next(game, P1);
        Assert.Equal("3/2", PT(game, mine));
    }

    [Fact]
    public void Ayli_gains_the_toughness_given_up_and_exiles_at_ten_life_above_the_start()
    {
        var game = Start(new Do("Plains|Idol|Meal"));
        var it = Play(game, "Ayli, Eternal Pilgrim", "{W}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Feed(game);
        Pay(game, it, "{1}", "gain");
        Assert.Equal((24, 0), (Life(game), On(game, "Meal")));
        var (land, idol) = (Put(game, "Plains", P1), Put(game, Idol, P1));
        Feed(game);
        Living(game, 29);
        Assert.False(Offered(game, it, "{1}{W}{B}", "exile"));
        Living(game, 30);
        Pay(game, it, "{1}{W}{B}", "exile");
        Assert.Equal((Zone.Exile, Zone.Battlefield, 0), (In(game, idol), In(game, land), On(game, "Meal")));
    }

    [Theory]
    [InlineData("Forest", true, Zone.Hand, 0)]
    [InlineData("Shock", true, Zone.Graveyard, 1)]
    [InlineData("Shock", false, Zone.Library, 1)]
    public void Legion_Vanguard_explores_for_a_creature(string found, bool yes, Zone zone, int counters)
    {
        var game = Start(new Do("Meal|Shock", yes: yes, few: !yes));
        var it = Play(game, "Legion Vanguard", "{1}{B}");
        Feed(game);
        var card = Top(game, found);
        Pay(game, it, "{1}");
        Assert.Equal((zone, counters, 0), (In(game, card), Counters(game, it), On(game, "Meal")));
        if (zone == Zone.Library)
            Assert.Equal(card, game.P0().Library[0]);
    }

    [Fact]
    public void Junkyard_Genius_brings_a_Powerstone_and_rouses_the_others()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Junkyard Genius", "{1}{B}{R}");
        var stone = Token(game, "Powerstone");
        Assert.True(Tapped(game, stone));
        Feed(game);
        var foe = Foe(game);
        var mine = Cast(game, Creature("Mine"));
        Pay(game, it, "{1}{B}{R}");
        Assert.Equal(("3/2", "2/2", "2/2", 0), (PT(game, mine), PT(game, it), PT(game, foe), On(game, "Meal")));
        Assert.Equal((true, true, false, false), (Has(game, mine, "Menace"), Has(game, mine, "Haste"), Has(game, it, "Menace"), Has(game, it, "Haste")));
        game.Emit(new Untapped(stone));
        Assert.False(Castable(game, Hold(game, Creature("Cheap", cost: "{1}")), ""));
        Assert.True(Castable(game, Hold(game, Relic), ""));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Menace")));
    }

    [Fact]
    public void Dina_Soul_Steeper_bleeds_them_for_life_and_takes_the_power_given_up()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Dina, Soul Steeper", "{B}{G}");
        game.ChangeLife(P0, 3, "gain");
        Settle(game);
        Assert.Equal((23, 19), (Life(game), Life(game, P1)));
        game.ChangeLife(P1, 3, "gain");
        Settle(game);
        Assert.Equal((23, 22), (Life(game), Life(game, P1)));
        Count(game, Feed(game), "+1/+1", 1);
        Pay(game, it, "{1}");
        Assert.Equal("5/3", PT(game, it));
        Next(game, P1);
        Assert.Equal("1/3", PT(game, it));
    }

    [Fact]
    public void Lord_of_the_Forsaken_mills_and_pays_life_for_spells_of_the_graveyard()
    {
        var game = Start(new Do("P1|Meal"));
        var it = Play(game, "Lord of the Forsaken", "{4}{B}{B}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Trample")));
        Feed(game);
        var library = Library(game, P1);
        Pay(game, it, "{B}", "mill");
        Assert.Equal((library - 3, 3, 0), (Library(game, P1), game.P1().Graveyard.Count, On(game, "Meal")));
        var (souls, relic) = (Put(game, "Lingering Souls", P0, Zone.Graveyard), Hold(game, Relic));
        Pool(game, "{B}");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == it && x.Text.Contains("add", StringComparison.OrdinalIgnoreCase)), P0);
        Assert.Equal(19, Life(game));
        game.Emit(new PriorityGiven(P0));
        var spells = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Contains(souls, spells);
        Pool(game, "");
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == it && x.Text.Contains("add", StringComparison.OrdinalIgnoreCase)), P0);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(18, Life(game));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == relic);
    }

    [Fact]
    public void Novice_Dissector_stitches_a_counter_on_any_creature()
    {
        var game = Start(new Do("Foe|Meal"));
        var it = Play(game, "Novice Dissector", "{3}{B}");
        Feed(game);
        var foe = Foe(game);
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}");
        Assert.Equal(("3/3", 0), (PT(game, foe), On(game, "Meal")));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Agency_Coroner_draws_two_for_a_suspect(bool suspected, int drawn)
    {
        var game = Start(new Do("Repeat Offender"));
        var it = Play(game, "Agency Coroner", "{4}{B}");
        var offender = Put(game, "Repeat Offender");
        if (suspected)
            Use(game, offender);
        Pool(game, "");
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Graveyard, drawn), (In(game, offender), Hand(game)));
    }

    [Theory]
    [InlineData("Saproling", 22)]
    [InlineData("Bear", 20)]
    public void Thallid_Omnivore_eats_Saprolings_with_relish(string type, int life)
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Thallid Omnivore", "{3}{B}");
        Feed(game, type: type);
        Mine(game, "Idle", type: "Saproling");
        Pay(game, it, "{1}");
        Assert.Equal(("5/5", life), (PT(game, it), Life(game)));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Stormclaw_Rager_grows_and_draws()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Stormclaw Rager", "{1}{B}{R}");
        var relic = Put(game, Relic, P0);
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}");
        Assert.Equal(("3/3", 1, Zone.Graveyard), (PT(game, it), Hand(game), In(game, relic)));
    }

    [Fact]
    public void Ecstatic_Awakener_draws_and_wakes_the_Demon_once()
    {
        var game = Start(new Do("Meal"));
        var it = Put(game, "Ecstatic Awakener // Awoken Demon", P0, Zone.Hand);
        Assert.False(Castable(game, it, "{1}"));
        Assert.True(Castable(game, it, "{B}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal("1/1 Black Creature Human Wizard", Looks(game, it));
        Feed(game);
        Feed(game);
        Pay(game, it, "{2}{B}", settle: false);
        Assert.False(Offered(game, it, "{2}{B}"));
        Settle(game);
        Assert.Equal((1, "4/4 Black Creature Demon", 1), (Hand(game), Looks(game, it), On(game, "Meal")));
    }

    [Fact]
    public void Anje_draws_one_Blood_a_turn_from_Vampires_and_drains()
    {
        var game = Start();
        var it = Play(game, "Anje, Maid of Dishonor", "{2}{B}{R}");
        Assert.Equal("Colorless Artifact Blood", Made(game));
        Cast(game, Creature("Kin", type: "Vampire"));
        Assert.Single(Tokens(game));
        Next(game, P1);
        Cast(game, Creature("Theirs", type: "Vampire"), P1);
        Assert.Single(Tokens(game));
        Next(game, P0);
        Cast(game, Bear);
        Assert.Single(Tokens(game));
        Cast(game, Creature("Kin", type: "Vampire"));
        Assert.Equal(2, Tokens(game).Count);
        Wants(game, "Blood");
        Pay(game, it, "{2}");
        Assert.Equal((1, 18, 22), (Tokens(game).Count, Life(game, P1), Life(game)));
        Wants(game, "Kin");
        Pay(game, it, "{2}");
        Assert.Equal((1, 16, 24), (On(game, "Kin"), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Anje_cannot_give_herself_or_an_artifact_that_is_no_Blood_token()
    {
        var game = Start();
        var it = Enter(game, "Anje, Maid of Dishonor");
        Assert.True(Offered(game, it, "{2}"));
        foreach (var token in Tokens(game))
            Dies(game, token.Id);
        Make(game, "Food");
        Put(game, Relic with { Subtypes = ["Blood"] }, P0);
        Assert.False(Offered(game, it, "{2}"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Blood_Host_drinks_a_creature(bool gone)
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Blood Host", "{3}{B}{B}");
        Feed(game);
        Pay(game, it, "{1}{B}", settle: false);
        if (gone)
            game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((22, gone ? 0 : 1, 0), (Life(game), Counters(game, it), On(game, "Meal")));
    }

    [Fact]
    public void Bontu_fights_only_after_a_death_of_yours_and_drains()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Bontu the Glorified", "{2}{B}");
        Assert.Equal((true, true), (Has(game, it, "Menace"), Has(game, it, "Indestructible")));
        Dies(game, Foe(game));
        Assert.False(Attacks(game, it));
        Begin(game, Step.Main1);
        Feed(game);
        Pay(game, it, "{1}{B}");
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Assert.Equal(1, game.Log.OfType<Scryed>().Where(x => x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count));
        Assert.True(Attacks(game, it));
        var foe = Foe(game);
        Next(game, P1);
        Assert.False(Blocks(game, foe, it));
        Dies(game, Feed(game));
        Assert.True(Blocks(game, foe, it));
    }

    [Theory]
    [InlineData("Trample")]
    [InlineData("Hexproof")]
    [InlineData("Haste")]
    public void Hungering_Puppetbeast_eats_artifacts_for_a_counter_and_a_keyword(string keyword)
    {
        var game = Start(new Do(says: keyword));
        var it = Play(game, "Hungering Puppetbeast", "{3}{G}{G}");
        Assert.Equal("Red Green Artifact Heartwood", Made(game));
        var wood = Tokens(game)[0].Id;
        Assert.Equal("GR", TapsFor(game, wood));
        Tap(game, wood);
        Pay(game, it, "{1}");
        Assert.Equal(("6/6", 0, keyword), (PT(game, it), Tokens(game).Count, string.Join(" ", new[] { "Trample", "Hexproof", "Haste" }.Where(x => Has(game, it, x)))));
        Next(game, P1);
        Assert.Equal(("6/6", false), (PT(game, it), Has(game, it, keyword)));
    }

    [Fact]
    public void Skophos_Warleader_charges_for_an_enchantment()
    {
        var game = Start(new Do("Idol"));
        var it = Play(game, "Skophos Warleader", "{4}{R}");
        var (idol, foe) = (Put(game, Idol, P0), Foe(game));
        Assert.True(Blocks(game, it, foe));
        Begin(game, Step.Main2);
        Pay(game, it, "{R}");
        Assert.Equal((Zone.Graveyard, "5/5", true), (In(game, idol), PT(game, it), Has(game, it, "Menace")));
        Assert.False(Blocks(game, it, foe));
        Next(game, P1);
        Assert.Equal(("4/5", false), (PT(game, it), Has(game, it, "Menace")));
    }

    [Fact]
    public void Edgar_gains_from_your_other_dead_and_grows_on_a_planeswalker()
    {
        var game = Start(new Do("Walker"));
        var it = Play(game, "Edgar, Ancient Bloodlord", "{W}{B}");
        Dies(game, Foe(game));
        Dies(game, Put(game, Relic, P0));
        Assert.Equal(20, Life(game));
        Dies(game, Mine(game));
        Assert.Equal(21, Life(game));
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker"), P0);
        game.Emit(new CountersChanged(walker, "loyalty", 3));
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, 22, "3/4", true), (In(game, walker), Life(game), PT(game, it), Has(game, it, "Menace")));
        Next(game, P1);
        Assert.Equal(("3/4", false), (PT(game, it), Has(game, it, "Menace")));
        Dies(game, it);
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void Chained_Brute_untaps_only_for_blood_in_your_turn()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Chained Brute", "{1}{R}");
        var mine = Mine(game);
        Tap(game, it, mine);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Combat(game, Step.Untap, []);
        Assert.Equal((true, false), (Tapped(game, it), Tapped(game, mine)));
        Feed(game);
        Next(game, P1);
        Assert.False(Offered(game, it, "{1}"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{1}");
        Assert.Equal((false, 0), (Tapped(game, it), On(game, "Meal")));
    }

    [Fact]
    public void Ayara_drains_for_the_mana_value_and_becomes_the_Furnace_Queen()
    {
        var game = Start(new Do("P1|Relic"));
        var it = Put(game, "Ayara, Widow of the Realm // Ayara, Furnace Queen", P0, Zone.Hand);
        Assert.False(Castable(game, it, "{2}{B}"));
        Assert.True(Castable(game, it, "{1}{B}{B}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Put(game, Relic with { ManaCost = ManaCost.Parse("{4}") }, P0);
        Pay(game, it, "{T}", "damage");
        Assert.Equal((16, 24, 0), (Life(game, P1), Life(game), On(game, "Relic")));
        OnlyAsASorcery(game, it, "{5}{R}", "transform");
        Spend(game, it, "{5}", "transform");
        Assert.Equal((22, "4/4 Black Red Creature Elf Noble Phyrexian"), (Life(game), Looks(game, it)));
    }

    [Fact]
    public void Ayara_burns_a_battle()
    {
        var game = Start(new Do("Siege|Meal"));
        var it = Enter(game, "Ayara, Widow of the Realm // Ayara, Furnace Queen");
        var siege = Put(game, Thing("Siege", "{2}", "Battle"), P1);
        Count(game, siege, "defense", 5);
        Feed(game);
        Pay(game, it, "{T}", "damage");
        Assert.Equal((3, 20, 22), (Counters(game, siege, "defense"), Life(game, P1), Life(game)));
        Spend(game, it, "{5}{R}", "transform");
        Assert.Equal((22, "4/4"), (Life(game), PT(game, it)));
    }

    [Theory]
    [InlineData("Dead", "Battlefield")]
    [InlineData("Relic", "Battlefield")]
    [InlineData("Idol", "Graveyard")]
    [InlineData("none", "Graveyard")]
    public void Ayara_Furnace_Queen_returns_a_thing_for_a_turn(string wants, string where)
    {
        var game = Start(new Do(wants, few: true));
        var it = Enter(game, "Ayara, Widow of the Realm // Ayara, Furnace Queen");
        Spend(game, it, "{5}{R}", "transform");
        var card = wants == "Relic" ? Bury(game, Relic) : wants == "Idol" ? Bury(game, Idol) : Bury(game, "Dead");
        Next(game, P1, Step.BeginCombat);
        Assert.Equal(Zone.Graveyard, In(game, card));
        Next(game, P0, Step.BeginCombat);
        Assert.Equal(where, In(game, card).ToString());
        if (where == "Graveyard")
            return;
        Assert.True(Has(game, card, "Haste"));
        if (wants == "Dead")
            Assert.True(Attacks(game, card));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, card));
    }

    [Fact]
    public void Orc_General_drives_all_other_Orcs()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Orc General", "{2}{R}");
        var (orc, theirs, goblin) = (Mine(game, type: "Orc"), Foe(game, type: "Orc"), Mine(game, "Gob", type: "Goblin"));
        Feed(game, type: "Goblin");
        Pay(game, it, "{T}");
        Assert.Equal(("2/2", "3/3", "3/3", "2/2", 0), (PT(game, it), PT(game, orc), PT(game, theirs), PT(game, goblin), On(game, "Meal")));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, orc));
    }

    [Fact]
    public void Scourge_of_Skola_Vale_swallows_toughness()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Scourge of Skola Vale", "{2}{G}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Trample")));
        Count(game, Feed(game), "+1/+1", 1);
        Pay(game, it, "{T}");
        Assert.Equal((7, "7/7"), (Counters(game, it), PT(game, it)));
    }

    [Fact]
    public void Wight_of_the_Reliquary_grows_with_the_dead_and_digs_up_a_land()
    {
        var game = Start(new Do("Relic|Meal|Island"));
        var it = Play(game, "Wight of the Reliquary", "{B}{G}");
        Bury(game, "Dead");
        Bury(game, Relic);
        Bury(game, Creature("Theirs"), P1);
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Vigilance")));
        Feed(game);
        var (island, relic) = (Shelve(game, Named("Island")), Shelve(game, Relic));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Battlefield, true, Zone.Library, "4/4", true), (In(game, island), Tapped(game, island), In(game, relic), PT(game, it), Shuffled(game)));
    }

    [Fact]
    public void Vannifar_finds_a_creature_one_dearer()
    {
        var game = Start(new Do("Meal|A|C|D|B"));
        var it = Play(game, "Prime Speaker Vannifar", "{2}{G}{U}");
        Feed(game);
        var cards = new[] { Shelve(game, Creature("A")), Shelve(game, Creature("B", cost: "{2}{G}")), Shelve(game, Creature("C", cost: "{3}{G}")), Shelve(game, Thing("D", "{3}", "Artifact")) };
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal(("Library,Battlefield,Library,Library", 0, true), (Zones(game, cards), On(game, "Meal"), Shuffled(game)));
    }

    [Fact]
    public void Technodrome_needs_six_power_to_roll()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Technodrome", "{2}");
        Assert.Equal((true, true), (Has(game, it, "Reach"), Has(game, it, "Trample")));
        Some(game, 1, Relic);
        Pay(game, it, "{T}");
        Assert.Equal((1, "4/4", 0), (Hand(game), PT(game, it), On(game, "Relic")));
        game.Emit(new Untapped(it));
        Count(game, it, "+1/+1", 1);
        Assert.False(Attacks(game, it));
        var foe = Foe(game);
        Next(game, P1);
        Assert.False(Blocks(game, foe, it));
        Count(game, it, "+1/+1", 1);
        Assert.True(Blocks(game, foe, it));
        Next(game, P0);
        Assert.True(Attacks(game, it));
    }

    [Fact]
    public void Acolyte_of_Aclazotz_drains_one()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Acolyte of Aclazotz", "{2}{B}");
        Some(game, 1, Relic);
        Pay(game, it, "{T}");
        Assert.Equal((21, 19, 0), (Life(game), Life(game, P1), On(game, "Relic")));
    }

    [Fact]
    public void Memorial_Vault_opens_one_card_more_than_the_mana_value()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Memorial Vault", "{3}{R}");
        Put(game, Relic with { ManaCost = ManaCost.Parse("{X}{2}") }, P0);
        var cards = new[] { Top(game, "Shock"), Top(game, "Shock"), Top(game, "Shock"), Top(game, "Shock") };
        Pay(game, it, "{T}");
        Assert.Equal("Library,Exile,Exile,Exile", Zones(game, cards));
        Assert.True(CanCast(game, cards[2]) && CanCast(game, cards[3]));
        Lent(game, cards[1]);
    }

    [Fact]
    public void Bogardan_Dragonheart_becomes_a_Dragon_and_keeps_its_counters()
    {
        var game = Start(new Do("Meal"));
        var it = Cast(game, "Bogardan Dragonheart");
        Assert.Equal(("2/2 Red Creature Human Shaman", false), (Looks(game, it), Attacks(game, it)));
        Begin(game, Step.Main1);
        Count(game, it, "+1/+1", 1);
        game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Creature("Meal"), P0, P0, Zone.Battlefield)));
        Pay(game, it);
        Assert.Equal(("5/5 Red Creature Dragon", true, true, 0), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Haste"), On(game, "Meal")));
        Assert.True(Attacks(game, it));
        Next(game, P1);
        Assert.Equal(("3/3 Red Creature Human Shaman", false), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Vigilance")]
    [InlineData("Lifelink")]
    [InlineData("Haste")]
    public void Butcher_of_the_Horde_takes_the_keyword_you_choose(string keyword)
    {
        var game = Start(new Do("Meal", says: keyword));
        var it = Play(game, "Butcher of the Horde", "{1}{R}{W}{B}");
        Assert.True(Has(game, it, "Flying"));
        Feed(game);
        Pay(game, it);
        Assert.Equal((keyword, 0), (string.Join(" ", new[] { "Vigilance", "Lifelink", "Haste" }.Where(x => Has(game, it, x))), On(game, "Meal")));
        Next(game, P1);
        Assert.False(Has(game, it, keyword));
    }

    [Fact]
    public void Corpse_Blockade_turns_deadly()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Corpse Blockade", "{2}{B}");
        Assert.False(Attacks(game, it));
        Feed(game);
        var foe = Foe(game, power: 1, toughness: 5);
        Next(game, P1);
        Pay(game, it);
        Assert.True(Has(game, it, "Deathtouch"));
        Fight(game, [foe], (it, foe));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, foe), In(game, it)));
        Next(game, P0);
        Assert.False(Has(game, it, "Deathtouch"));
    }

    [Theory]
    [InlineData("red", "Green Relic")]
    [InlineData("green", "Red Relic")]
    public void Cartel_Aristocrat_is_safe_from_the_color_you_choose(string color, string hurt)
    {
        var game = Start(new Do("Meal", says: color));
        var it = Play(game, "Cartel Aristocrat", "{W}{B}");
        Count(game, it, "+1/+1", 5);
        Feed(game);
        Pay(game, it);
        Assert.Equal((hurt, 0), (HurtBy(game, it), On(game, "Meal")));
        Next(game, P1);
        Assert.Equal("Green Red Relic", HurtBy(game, it));
    }

    // ---- Siblings of what was mended ------------------------------------------------------------------------

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public void Swashbuckler_Extraordinaire_arms_as_many_as_Treasures_are_given(int armed)
    {
        var game = Start(new Do("A|B|Treasure"));
        var it = Enter(game, "Swashbuckler Extraordinaire");
        foreach (var token in Tokens(game))
            game.MoveToZone(token.Id, Zone.Exile);
        var (a, b) = (Mine(game, "A"), Mine(game, "B"));
        Make(game, "Treasure", armed);
        Attacks(game, it);
        Assert.Equal((0, armed), (On(game, "Treasure"), new[] { a, b }.Count(x => Has(game, x, "DoubleStrike"))));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void A_Scion_of_the_Eldrazi_pays_for_a_sacrifice_or_is_it(int scions, bool offered)
    {
        var game = Start(new Do("Eldrazi Scion"));
        var it = Enter(game, "Bushmeat Poacher");
        for (var i = 0; i < scions; i++)
            game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Eldrazi", "Scion"], Power: new Fixed(1), Toughness: new Fixed(1),
                Abilities: [new ActivatedAbility([new ActionCost(new Sacrifice(new PlayerSelector(PlayerKind.You), new Self()))], new AddMana([new ManaAmount(["{c}"])]))]), P0);
        Assert.Equal(offered, Offered(game, it));
        if (!offered)
            return;
        Pool(game, "");
        game.Take(Abilities(game, it).First(), P0);
        Settle(game);
        Assert.Equal((0, 21, 1), (Tokens(game).Count, Life(game), Hand(game)));
    }

    [Fact]
    public void Olivia_takes_no_Treasure_for_mana_that_she_needs()
    {
        var game = Start();
        var it = Enter(game, "Olivia, Opulent Outlaw");
        Make(game, "Treasure", 2);
        Assert.False(Offered(game, it, "{2}"));
        Make(game, "Treasure");
        Assert.True(Offered(game, it, "{2}"));
        game.Take(Abilities(game, it).First(), P0);
        Settle(game);
        Assert.Equal((0, 2), (Tokens(game).Count, Counters(game, it)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void Plumb_the_Forbidden_is_copied_for_each_creature_given(int creatures, int cards)
    {
        var game = Start(new Do("A|B"));
        foreach (var name in new[] { "A", "B" }.Take(creatures))
            Mine(game, name);
        Cast(game, "Plumb the Forbidden");
        Assert.Equal((0, cards, 20 - cards), (On(game, "A") + On(game, "B"), Hand(game), Life(game)));
    }
}
