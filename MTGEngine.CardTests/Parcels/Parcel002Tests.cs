namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of abilities paid for with a card discarded, a creature exerted, or cards exiled from the graveyard or the library.</summary>
public sealed class Parcel002Tests : CardPlay
{
    /// <summary>Tapped lands, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Island", PlayerId? owner = null)
    {
        var lands = Enumerable.Range(0, count).Select(_ => Put(game, name, owner)).ToArray();
        foreach (var land in lands)
            game.Emit(new Tapped(land));
        return lands;
    }

    static ObjectId Hold(Game game, CardDefinition card = null, PlayerId? who = null) => Put(game, card ?? Thing("Held", "{2}", "Enchantment"), who ?? P0, Zone.Hand);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string cost = "{1}{G}", string type = "Bear") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string cost = "{1}{G}", string type = "Bear") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static CardDefinition Flier(string name, int power = 2, int toughness = 2) => Named("Wind Drake") with { Name = name, Power = power, Toughness = toughness };

    /// <summary>Cards in a graveyard, the last one on top.</summary>
    static ObjectId[] Bury(Game game, int count, CardDefinition card = null, PlayerId? who = null) =>
        [.. Enumerable.Range(0, count).Select(_ => Put(game, card ?? Creature("Dead"), who ?? P0, Zone.Graveyard))];

    static CardDefinition Junk => Thing("Junk", "{2}", "Enchantment");

    /// <summary>Murder, cast by the other player at what their decisions name.</summary>
    static void Kill(Game game) => Cast(game, "Murder", P1);

    /// <summary>The next turn, begun with its untap step.</summary>
    static void Turn(Game game, PlayerId player)
    {
        Next(game, player, Step.Cleanup);
        Combat(game, Step.Untap, []);
        Begin(game, Step.Upkeep, player);
        Begin(game, Step.Main1, player);
    }

    /// <summary>Whether it stays tapped in its controller's next untap step and untaps in the one after, as an exerted creature does.</summary>
    static bool Exerted(Game game, ObjectId id)
    {
        Turn(game, P1);
        Turn(game, P0);
        var first = Tapped(game, id);
        Turn(game, P1);
        Turn(game, P0);
        return first && !Tapped(game, id);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    // ---- A card discarded -------------------------------------------------------------------------------------

    [Fact]
    public void Pack_Rat_copies_itself_and_so_does_the_copy()
    {
        var game = Start();
        var it = Play(game, "Pack Rat", "{1}{B}");
        Put(game, Creature("Theirs", type: "Rat"), P1);
        Assert.Equal(("1/1", false), (PT(game, it), Offered(game, it, "{2}{B}")));
        Hold(game);
        Pay(game, it, "{2}{B}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2 Black Creature Rat", "2/2", 0), (Looks(game, token), PT(game, it), Hand(game)));
        Put(game, Creature("Other", type: "Rat"), P0);
        Hold(game);
        Pay(game, token, "{2}{B}");
        Assert.Equal((3, "4/4"), (On(game, "Pack Rat"), PT(game, token)));
    }

    [Fact]
    public void Pack_Rat_gone_is_still_copied()
    {
        var game = Start();
        var it = Put(game, "Pack Rat");
        Hold(game);
        Pay(game, it, "{2}{B}", settle: false);
        Dies(game, it);
        Assert.Equal(("Pack Rat", "1/1"), (Assert.Single(Tokens(game)).Card.Name, PT(game, Tokens(game)[0].Id)));
    }

    [Theory]
    [InlineData(1, 15, 20)]
    [InlineData(2, 20, 18)]
    public void Hazoret_the_Fervent_fights_with_at_most_one_card_in_hand(int cards, int theirs, int mine)
    {
        var game = Start();
        var it = Play(game, "Hazoret the Fervent", "{3}{R}");
        Assert.True(Has(game, it, "Indestructible") && Has(game, it, "Haste"));
        for (var i = 0; i < cards; i++) Hold(game);
        Fight(game, [it]);
        Assert.Equal(theirs, Life(game, P1));
        game.Emit(new Untapped(it));
        Next(game, P1);
        var foe = Foe(game);
        Fight(game, [foe], (it, foe));
        Assert.Equal(mine, Life(game));
    }

    [Fact]
    public void Hazoret_the_Fervent_deals_two_for_a_card()
    {
        var game = Start();
        var it = Put(game, "Hazoret the Fervent");
        Assert.False(Offered(game, it, "{2}{R}"));
        Hold(game);
        Pay(game, it, "{2}{R}");
        Assert.Equal((18, 20, 0), (Life(game, P1), Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("discard", "Battlefield", 0)]
    [InlineData("sacrifice", "Graveyard", 1)]
    public void Mortiphobia_exiles_a_card_from_any_graveyard(string cost, string where, int held)
    {
        var game = Start(new Do("Theirs"));
        var it = Play(game, "Mortiphobia", "{1}{B}{B}");
        Hold(game);
        Assert.False(Offered(game, it, "{1}{B}", cost));
        var (theirs, mine) = (Bury(game, 1, Creature("Theirs"), P1)[0], Bury(game, 1)[0]);
        Pay(game, it, "{1}{B}", cost);
        Assert.Equal(("Exile,Graveyard," + where, held), (Zones(game, theirs, mine, it), Hand(game)));
    }

    [Theory]
    [InlineData("Peace of Mind", "{1}{W}", "{W}", 3)]
    [InlineData("Skullmead Cauldron", "{4}", "{T}", 3)]
    public void A_discard_gains_three_life(string name, string cost, string mana, int life)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Assert.False(Offered(game, it, mana, "discard"));
        var held = Hold(game);
        Pay(game, it, mana, "discard");
        Assert.Equal((20 + life, Zone.Graveyard, 20), (Life(game), In(game, held), Life(game, P1)));
    }

    [Fact]
    public void Skullmead_Cauldron_gains_one_life_without_a_discard()
    {
        var game = Start();
        var it = Put(game, "Skullmead Cauldron");
        Hold(game);
        Pay(game, it, "{T}", "1 life");
        Assert.Equal((21, 1), (Life(game), Hand(game)));
    }

    [Fact]
    public void Murgish_Cemetery_makes_a_Zombie_of_a_size_nobody_chooses()
    {
        var asked = new Asked(new Do());
        var game = Start(asked);
        var it = Play(game, "Murgish Cemetery", "{4}{B}{B}");
        Assert.False(Offered(game, it, "{3}{B}"));
        for (var i = 0; i < 40; i++)
        {
            Hold(game);
            Pay(game, it, "{3}{B}");
        }
        var sizes = Tokens(game).Select(x => Looks(game, x.Id)).ToList();
        Assert.Equal(40, sizes.Count);
        Assert.Equal([.. Enumerable.Range(2, 5).Select(x => $"{x}/{x} Black Creature Zombie")], sizes.Distinct().Order());
        Assert.All(asked.Prompts, x => Assert.Contains("discard", x, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("discard", "P0")]
    [InlineData("sacrifice", "P0")]
    [InlineData("discard", "Mine")]
    [InlineData("sacrifice", "Mine")]
    public void Hypochondria_prevents_three_damage_to_any_target(string cost, string to)
    {
        var game = Start(new Do(to));
        var it = Play(game, "Hypochondria", "{1}{W}");
        var (mine, foe) = (Mine(game, 2, 20), Foe(game));
        int Dealt() => to == "P0" ? 20 - Life(game) : Damage(game, mine);
        void Deal(int amount) { if (to == "P0") Hit(game, foe, P0, amount); else Hit(game, foe, mine, amount); }
        if (cost == "discard") Assert.False(Offered(game, it, "{W}", "discard"));
        Hold(game);
        Pay(game, it, "{W}", cost);
        Assert.Equal(cost == "discard" ? (Zone.Battlefield, 0) : (Zone.Graveyard, 1), (In(game, it), Hand(game)));
        Deal(2);
        Assert.Equal(0, Dealt());
        Deal(2);
        Assert.Equal(1, Dealt());
        Deal(2);
        Assert.Equal(3, Dealt());
    }

    [Fact]
    public void Hypochondria_prevents_nothing_the_next_turn()
    {
        var game = Start(new Do("P0"));
        var it = Put(game, "Hypochondria");
        Hold(game);
        Pay(game, it, "{W}", "discard");
        Next(game, P1);
        Hit(game, Foe(game), P0, 2);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Crashing_Centaur_tramples_and_counts_the_seventh_card()
    {
        var game = Start(second: new Do("Crashing Centaur|P0"));
        var it = Play(game, "Crashing Centaur", "{4}{G}{G}");
        Bury(game, 5);
        Bury(game, 5, who: P1);
        Assert.False(Offered(game, it, "{G}"));
        Hold(game);
        Pay(game, it, "{G}");
        Assert.Equal(("3/4", true, false), (PT(game, it), Has(game, it, "Trample"), Has(game, it, "Shroud")));
        Hold(game);
        Pay(game, it, "{G}");
        Assert.Equal("5/6", PT(game, it));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((0, 17), (Damage(game, it), Life(game)));
        Next(game, P1);
        Assert.Equal(("5/6", false), (PT(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("discard", "Battlefield", 0)]
    [InlineData("sacrifice", "Graveyard", 1)]
    public void Narcissism_strengthens_a_creature_for_the_turn(string cost, string where, int held)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Narcissism", "{2}{G}");
        var foe = Foe(game);
        if (cost == "discard") Assert.False(Offered(game, it, "{G}", cost));
        Hold(game);
        Pay(game, it, "{G}", cost);
        Assert.Equal((where, held, "4/4"), (Zones(game, it), Hand(game), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Aven Trooper", "{3}{W}", "{2}{W}", "2/3", "")]
    [InlineData("Inner Demons Gangsters", "{3}{B}", "", "4/4", "Menace")]
    [InlineData("Aeromoeba", "{3}{U}", "", "4/2", "")]
    [InlineData("Cephalid Inkshrouder", "{2}{U}", "", "2/1", "Shroud")]
    [InlineData("Grotesque Hybrid", "{4}{B}", "", "3/3", "Flying")]
    public void Discarding_changes_it_until_end_of_turn(string name, string cost, string mana, string then, string keyword)
    {
        var game = Start();
        var it = Play(game, name, cost);
        var (before, had) = (PT(game, it), Now(game, it).Keywords.Count);
        Assert.False(Offered(game, it, mana));
        var held = Hold(game);
        Pay(game, it, mana);
        Assert.Equal((then, Zone.Graveyard), (PT(game, it), In(game, held)));
        Assert.True(keyword == "" || Has(game, it, keyword));
        Next(game, P1);
        Assert.Equal((before, had), (PT(game, it), Now(game, it).Keywords.Count));
        Assert.Equal(name is "Aven Trooper" or "Aeromoeba", Has(game, it, "Flying"));
    }

    [Fact]
    public void Aeromoeba_switched_and_then_strengthened_counts_the_switch_last()
    {
        var game = Start(new Do("Aeromoeba"));
        var it = Put(game, "Aeromoeba");
        Hold(game);
        Hold(game);
        Pay(game, it);
        Cast(game, "Infuriate");
        Assert.Equal("6/5", PT(game, it));
        Pay(game, it);
        Assert.Equal("5/6", PT(game, it));
    }

    [Fact]
    public void Inner_Demons_Gangsters_do_it_as_a_sorcery_and_one_creature_cant_block()
    {
        var game = Start();
        var it = Put(game, "Inner Demons Gangsters");
        var foe = Foe(game);
        Hold(game);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Fight(game, [it], (foe, it));
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Cephalid_Inkshrouder_gets_past_a_blocker_and_cant_be_targeted()
    {
        var game = Start(second: new Do("Cephalid Inkshrouder|P0"));
        var it = Put(game, "Cephalid Inkshrouder");
        var foe = Foe(game);
        Hold(game);
        Pay(game, it);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((Zone.Battlefield, 17), (In(game, it), Life(game)));
        Fight(game, [it], (foe, it));
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it], (foe, it));
        Assert.Equal((18, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Grotesque_Hybrid_is_protected_from_green_and_white_for_the_turn()
    {
        var game = Start();
        var it = Put(game, "Grotesque Hybrid");
        var (green, white, black) = (Foe(game), Foe(game, cost: "{W}"), Foe(game, cost: "{B}"));
        Hold(game);
        Pay(game, it);
        Hit(game, green, it, 1);
        Hit(game, white, it, 1);
        Assert.Equal(0, Damage(game, it));
        Hit(game, black, it, 1);
        Assert.Equal(1, Damage(game, it));
        Next(game, P1);
        Hit(game, green, it, 1);
        Assert.Equal(1, Damage(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grotesque_Hybrid_destroys_what_it_fights_past_regeneration(bool combat)
    {
        var game = Start(second: new Do("Foe"));
        var it = Put(game, "Grotesque Hybrid");
        var foe = Foe(game, 1, 9);
        Cast(game, "Death Ward", P1);
        if (combat) Fight(game, [it], (foe, it));
        else Hit(game, it, foe, 3);
        Assert.Equal((combat ? Zone.Graveyard : Zone.Battlefield, 20), (In(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData("Centaur Veteran", "{5}{G}", "{G}", true)]
    [InlineData("Zombie Scavengers", "{2}{B}", "", false)]
    public void It_regenerates_once_for_each_cost(string name, string cost, string mana, bool discards)
    {
        var game = Start(second: new Do(name));
        var it = Play(game, name, cost);
        var other = discards ? Bury(game, 1)[0] : Hold(game, Creature("Held"));
        Assert.False(Offered(game, it, mana));
        var paid = discards ? Hold(game) : Bury(game, 1)[0];
        Pay(game, it, mana);
        Assert.Equal(discards ? "Graveyard,Graveyard" : "Hand,Exile", Zones(game, other, paid));
        Assert.Equal(discards, Has(game, it, "Trample"));
        Kill(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Kill(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Merciless_Javelineer_weakens_a_creature_for_good_and_keeps_it_from_blocking_this_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Merciless Javelineer", "{2}{B}{R}");
        var (foe, other) = (Foe(game, 2, 9), Foe(game, 0, 9, "Other"));
        Assert.False(Offered(game, it, "{2}"));
        Hold(game);
        Pay(game, it, "{2}");
        Assert.Equal((1, "1/8"), (Counters(game, foe, "-1/-1"), PT(game, foe)));
        Fight(game, [it], (foe, it));
        Assert.Equal(16, Life(game, P1));
        game.Emit(new Untapped(it));
        Fight(game, [it], (other, it));
        Assert.Equal((16, 4), (Life(game, P1), Damage(game, other)));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it], (foe, it));
        Assert.Equal((16, 4, "1/8"), (Life(game, P1), Damage(game, foe), PT(game, foe)));
    }

    [Theory]
    [InlineData(2, "3/3 Black Creature Soldier Vampire")]
    [InlineData(3, "4/4 Black Creature Knight Vampire")]
    public void Bloodsworn_Squire_turns_with_four_creature_cards_the_discarded_among_them(int dead, string then)
    {
        var game = Start(second: new Do("Bloodsworn Squire|Bloodsworn Knight"));
        var it = Play(game, "Bloodsworn Squire // Bloodsworn Knight", "{3}{B}");
        Bury(game, dead);
        Bury(game, 1, Junk);
        Bury(game, 2, who: P1);
        Assert.False(Offered(game, it, "{1}{B}"));
        Hold(game, Creature("Discarded"));
        Pay(game, it, "{1}{B}");
        Assert.Equal((then, true), (Looks(game, it), Tapped(game, it)));
        Kill(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Kill(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Bloodsworn_Knight_keeps_the_ability_and_stays_a_Knight()
    {
        var game = Start(second: new Do("Bloodsworn Knight"));
        var it = Put(game, "Bloodsworn Squire // Bloodsworn Knight");
        Bury(game, 4);
        Hold(game);
        Pay(game, it, "{1}{B}");
        Next(game, P1);
        game.Emit(new Untapped(it));
        Assert.Equal(("4/4", false), (PT(game, it), Has(game, it, "Indestructible")));
        Assert.False(Offered(game, it, "{1}{B}"));
        Hold(game, Creature("Discarded"));
        Pay(game, it, "{1}{B}");
        Assert.Equal(("5/5 Black Creature Knight Vampire", true, true), (Looks(game, it), Tapped(game, it), Has(game, it, "Indestructible")));
        Kill(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Nihilistic_Glee_drains_and_draws_with_an_empty_hand()
    {
        var game = Start();
        var it = Play(game, "Nihilistic Glee", "{2}{B}{B}");
        Assert.False(Offered(game, it, "{2}{B}", "discard"));
        Hold(game);
        Assert.False(Offered(game, it, "{1}", "draw"));
        Pay(game, it, "{2}{B}", "discard");
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Pay(game, it, "{1}", "draw");
        Assert.Equal((19, 1, 39), (Life(game), Hand(game), Library(game)));
        Assert.False(Offered(game, it, "{1}", "draw"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Key_to_the_City_lets_up_to_one_creature_through(bool target)
    {
        var game = Start(target ? new Do("Mine") : new Do(few: true));
        var it = Play(game, "Key to the City", "{2}");
        Assert.False(Offered(game, it, "{T}"));
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        var held = Hold(game);
        Pay(game, it, "{T}");
        Assert.Equal(Zone.Graveyard, In(game, held));
        Fight(game, [mine], (foe, mine));
        Assert.Equal(target ? 18 : 20, Life(game, P1));
    }

    [Theory]
    [InlineData(true, "{2}", 1)]
    [InlineData(true, "{1}", 0)]
    [InlineData(false, "{2}", 0)]
    public void Key_to_the_City_draws_as_it_untaps_for_two_mana(bool yes, string mana, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Key to the City");
        game.Emit(new Tapped(it));
        Pool(game, mana);
        game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal((drawn, drawn == 1 ? 0 : Symbols(mana).Sum(int.Parse)), (Hand(game), game.P0().Pool.Total));
    }

    [Fact]
    public void Viashino_Lashclaw_hastens_the_creatures_you_have_now()
    {
        var game = Start();
        var it = Play(game, "Viashino Lashclaw", "{1}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.False(Offered(game, it, "{T}"));
        Hold(game);
        Pay(game, it, "{T}");
        var late = Mine(game);
        Assert.Equal((true, true, false, false), (Has(game, it, "Haste"), Has(game, mine, "Haste"), Has(game, foe, "Haste"), Has(game, late, "Haste")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Haste"));
    }

    [Theory]
    [InlineData(2, 1, "1/3")]
    [InlineData(2, 2, "4/4")]
    [InlineData(5, 1, "4/4")]
    public void Magmatic_Channeler_grows_with_four_instants_and_sorceries(int instants, int sorceries, string then)
    {
        var game = Start();
        var it = Play(game, "Magmatic Channeler", "{1}{R}");
        Bury(game, instants, Thing("Instant", "{R}", "Instant"));
        Bury(game, sorceries, Thing("Sorcery", "{R}", "Sorcery"));
        Bury(game, 2);
        Bury(game, 4, Thing("Instant", "{R}", "Instant"), P1);
        Assert.Equal(then, PT(game, it));
    }

    [Fact]
    public void Magmatic_Channeler_lets_you_play_one_of_two_cards_this_turn()
    {
        var game = Start(new Do("One", says: "One"));
        var it = Put(game, "Magmatic Channeler");
        Assert.False(Offered(game, it, "{T}"));
        var (one, two) = (Top(game, Thing("One", "{1}{R}", "Instant")), Top(game, Thing("Two", "{1}{R}", "Instant")));
        Hold(game);
        Pay(game, it, "{T}");
        Assert.Equal("Exile,Exile", Zones(game, one, two));
        Assert.Equal((false, true, false), (Castable(game, one, "{1}"), Castable(game, one, "{1}{R}"), Castable(game, two, "{1}{R}")));
        Next(game, P1);
        Assert.False(CanCast(game, one));
    }

    [Fact]
    public void Pumpkin_Bombs_goes_back_and_forth_and_deals_more_each_time()
    {
        var game = Start();
        var it = Play(game, "Pumpkin Bombs", "{1}{R}");
        Hold(game);
        Assert.False(Offered(game, it, "{T}"));
        Hold(game);
        Pay(game, it, "{T}");
        Assert.Equal((3, 37, 1, 19, P1), (Hand(game), Library(game), Counters(game, it, "fuse"), Life(game, P1), game.State.Object(it).Controller));
        game.Emit(new Untapped(it));
        game.Emit(new SummoningSicknessCleared(P1));
        Hold(game, who: P1);
        Hold(game, who: P1);
        Pay(game, it, "{T}", by: P1);
        Assert.Equal((3, 2, 18, P0), (Hand(game, P1), Counters(game, it, "fuse"), Life(game), game.State.Object(it).Controller));
    }

    [Fact]
    public void Chase_Stein_Runaway_leaves_the_card_playable_until_the_end_of_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Chase Stein, Runaway", "{1}{R}");
        Assert.False(Offered(game, it, "{T}"));
        var top = Top(game, Thing("Top", "{1}{R}", "Instant"));
        Hold(game);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Exile, false, true), (In(game, top), Castable(game, top, "{1}"), Castable(game, top, "{1}{R}")));
        foreach (var (whose, playable) in new[] { (P1, true), (P0, true), (P1, false) })
        {
            Next(game, whose);
            Assert.Equal(playable, Castable(game, top, "{1}{R}"));
        }
    }

    [Fact]
    public void Stern_Constable_taps_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Stern Constable", "{W}");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{T}"));
        var held = Hold(game);
        Pay(game, it, "{T}");
        Assert.Equal((true, Zone.Graveyard), (Tapped(game, foe), In(game, held)));
    }

    [Fact]
    public void Skirge_Familiar_makes_black_mana_at_once()
    {
        var game = Start();
        var it = Play(game, "Skirge Familiar", "{4}{B}");
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it)));
        Hold(game);
        Pay(game, it, settle: false, left: 1);
        Assert.Equal((1, 0, 0), (game.P0().Pool.Of(Color.Black), game.State.Stack.Count, Hand(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ghostly_Wings_sends_the_creature_home_even_when_gone(bool gone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Ghostly Wings", "{1}{U}");
        Assert.Equal(("3/3", true, false), (PT(game, foe), Has(game, foe, "Flying"), Offered(game, it)));
        Hold(game);
        Assert.False(Offered(game, it, by: P1));
        Pay(game, it, settle: false);
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("Hand,Graveyard", 1), (Zones(game, foe, it), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Lands_Edge_deals_two_for_a_land_whoever_uses_it(bool land, int life)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "Land's Edge", "{1}{R}{R}");
        Assert.False(Offered(game, it) || Offered(game, it, by: P1));
        Hold(game, land ? Named("Swamp") : null);
        Pay(game, it);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
        Hold(game, land ? Named("Swamp") : null, P1);
        Assert.False(Offered(game, it));
        Pay(game, it, by: P1);
        Assert.Equal((life, life, 0), (Life(game, P1), Life(game), Hand(game, P1)));
    }

    [Fact]
    public void Lands_Edge_hits_a_planeswalker()
    {
        var game = Start(new Do("Jace Beleren"));
        var it = Put(game, "Land's Edge");
        var jace = Enter(game, "Jace Beleren", P1);
        Hold(game, Named("Swamp"));
        Pay(game, it);
        Assert.Equal((1, 20), (Counters(game, jace, "loyalty"), Life(game, P1)));
    }

    [Fact]
    public void Zombie_Infestation_wants_two_cards()
    {
        var game = Start();
        var it = Play(game, "Zombie Infestation", "{1}{B}");
        Hold(game);
        Assert.False(Offered(game, it));
        Hold(game);
        Pay(game, it);
        Assert.Equal(("2/2 Black Creature Zombie", 0), (Looks(game, Assert.Single(Tokens(game)).Id), Hand(game)));
    }

    [Fact]
    public void Thunderhead_Gunner_draws_once_each_turn_as_a_sorcery()
    {
        var game = Start();
        var it = Play(game, "Thunderhead Gunner", "{4}{R}");
        Assert.Equal((true, false), (Has(game, it, "Reach"), Offered(game, it)));
        var held = Hold(game);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 1, 39), (In(game, held), Hand(game), Library(game)));
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.False(Offered(game, it));
        Next(game, P0);
        Assert.True(Offered(game, it));
    }

    [Theory]
    [InlineData("Foe", "tap", true, true)]
    [InlineData("Swamp", "untap", true, true)]
    [InlineData("Rock", "untap", true, true)]
    [InlineData("Foe", "tap", false, false)]
    public void Mind_Over_Matter_taps_or_untaps(string what, string way, bool yes, bool changed)
    {
        var game = Start(new Do("Aura|" + what, says: way, yes: yes));
        var it = Play(game, "Mind Over Matter", "{2}{U}{U}{U}{U}");
        Hold(game);
        Put(game, Thing("Aura", "{1}", "Enchantment"), P1);
        Assert.False(Offered(game, it));
        var id = Put(game, what switch { "Foe" => Creature("Foe"), "Rock" => Thing("Rock", "{1}", "Artifact"), _ => Named(what) }, P1);
        if (way == "untap") game.Emit(new Tapped(id));
        Pay(game, it);
        Assert.Equal((way == "tap") == changed, Tapped(game, id));
    }

    [Fact]
    public void Volraths_Dungeon_is_destroyed_by_a_player_in_their_own_turn_for_five_life()
    {
        var game = Start();
        var it = Play(game, "Volrath's Dungeon", "{2}{B}{B}");
        Assert.Equal((true, false), (Offered(game, it, "", "5 life"), Offered(game, it, "", "5 life", P1)));
        Next(game, P1);
        Assert.Equal((false, true), (Offered(game, it, "", "5 life"), Offered(game, it, "", "5 life", P1)));
        game.Emit(new LifeChanged(P1, -16, "test"));
        Assert.False(Offered(game, it, "", "5 life", P1));
        game.Emit(new LifeChanged(P1, 2, "test"));
        Pay(game, it, "", "5 life", P1);
        Assert.Equal((Zone.Graveyard, 1, 20), (In(game, it), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Volraths_Dungeon_has_the_player_choose_a_card_for_the_library()
    {
        var game = Start(new Do("P1|Bad"), new Do("Good"));
        var it = Put(game, "Volrath's Dungeon");
        var (bad, good) = (Hold(game, Creature("Bad"), P1), Hold(game, Creature("Good"), P1));
        Assert.False(Offered(game, it, "", "discard"));
        var held = Hold(game);
        OnlyAsASorcery(game, it, "", "discard");
        Pay(game, it, "", "discard");
        Assert.Equal(("Hand,Graveyard", good), (Zones(game, bad, held), game.P1().Library[0]));
    }

    [Fact]
    public void Trained_Pronghorn_takes_no_damage_this_turn()
    {
        var game = Start();
        var it = Play(game, "Trained Pronghorn", "{1}{W}");
        var (foe, mine) = (Foe(game), Mine(game));
        Assert.False(Offered(game, it));
        Hold(game);
        Pay(game, it);
        Hit(game, foe, it, 5);
        Hit(game, foe, it, 5);
        Hit(game, foe, mine, 1);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Damage(game, mine)));
        Next(game, P1);
        Hit(game, foe, it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Resilient_Wanderer_gains_protection_from_the_color_chosen()
    {
        var game = Start(new Do(says: "Red"));
        var it = Play(game, "Resilient Wanderer", "{2}{W}{W}");
        var (red, green) = (Foe(game, cost: "{R}"), Foe(game));
        Assert.Equal((true, false), (Has(game, it, "FirstStrike"), Offered(game, it)));
        Hold(game);
        Pay(game, it);
        Hit(game, red, it, 2);
        Assert.Equal(0, Damage(game, it));
        Hit(game, green, it, 2);
        Assert.Equal(2, Damage(game, it));
        Next(game, P1);
        Hit(game, red, it, 1);
        Assert.Equal(1, Damage(game, it));
    }

    [Fact]
    public void Stromkirk_Condemned_strengthens_the_Vampires_you_have_once_each_turn()
    {
        var game = Start();
        var it = Play(game, "Stromkirk Condemned", "{B}{B}");
        var (vampire, bear, foe) = (Mine(game, type: "Vampire"), Mine(game), Foe(game, type: "Vampire"));
        Assert.False(Offered(game, it));
        Hold(game);
        Hold(game);
        Pay(game, it);
        var late = Mine(game, type: "Vampire");
        Assert.Equal("3/3 3/3 2/2 2/2 2/2", string.Join(" ", new[] { it, vampire, bear, foe, late }.Select(x => PT(game, x))));
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.Equal(("2/2", true), (PT(game, vampire), Offered(game, it)));
    }

    [Fact]
    public void Chromium_the_Mutable_comes_past_a_Counterspell_in_their_turn()
    {
        var game = Start(second: new Do("Chromium, the Mutable"));
        Next(game, P1);
        var it = Play(game, "Chromium, the Mutable", "{4}{W}{U}{B}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Chromium_the_Mutable_is_a_Human_for_the_turn()
    {
        var game = Start(second: new Do("Chromium, the Mutable|P0"));
        var it = Put(game, "Chromium, the Mutable");
        var foe = Foe(game);
        Count(game, it, "+1/+1", 1);
        Assert.False(Offered(game, it));
        Hold(game);
        Hold(game);
        Pay(game, it);
        Assert.Equal((2, 2, false, true), (Now(game, it).Power, Now(game, it).Toughness, Has(game, it, "Flying"), Has(game, it, "Hexproof")));
        Assert.Equal(["Human"], Now(game, it).Subtypes);
        Assert.False(Offered(game, it));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((Zone.Battlefield, 17), (In(game, it), Life(game)));
        Fight(game, [it], (foe, it));
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Equal(("8/8", true, false), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Hexproof")));
        Assert.Equal(["Dragon", "Elder"], Now(game, it).Subtypes.Order());
    }

    [Fact]
    public void Heir_of_Falkenrath_transforms_and_stays_so()
    {
        var game = Start();
        var it = Play(game, "Heir of Falkenrath // Heir to the Night", "{1}{B}");
        Assert.False(Offered(game, it));
        Hold(game);
        Hold(game);
        Pay(game, it);
        Assert.Equal(("3/2 Black Creature Berserker Vampire", true, false), (Looks(game, it), Has(game, it, "Flying"), Offered(game, it)));
        Next(game, P1);
        Assert.Equal((false, "3/2"), (Offered(game, it), PT(game, it)));
    }

    [Fact]
    public void Bomat_Courier_gives_back_only_what_it_exiled_itself()
    {
        var game = Start();
        var it = Play(game, "Bomat Courier", "{1}");
        var other = Put(game, "Bomat Courier");
        Assert.True(Has(game, it, "Haste"));
        var first = Top(game, Creature("First"));
        Fight(game, [it]);
        Assert.Equal((Zone.Exile, false, false), (In(game, first), game.State.Object(first).IsKnownTo(P0), game.State.Object(first).IsKnownTo(P1)));
        var second = Top(game, Creature("Second"));
        Fight(game, [other]);
        game.Emit(new Untapped(it));
        var third = Top(game, Creature("Third"));
        Fight(game, [it]);
        Assert.Equal("Exile,Exile,Exile", Zones(game, first, second, third));
        var held = Hold(game);
        Pay(game, it, "{R}", settle: false);
        Assert.Equal("Graveyard,Graveyard,Exile", Zones(game, it, held, first));
        Settle(game);
        Assert.Equal("Hand,Exile,Hand,Graveyard", Zones(game, first, second, third, held));
        Pay(game, other, "{R}");
        Assert.Equal((Zone.Hand, 1), (In(game, second), Hand(game)));
    }

    [Fact]
    public void Diamond_Lion_gives_mana_as_an_instant_and_not_while_casting()
    {
        var game = Start(new Do(says: "Red"));
        var it = Play(game, "Diamond Lion", "{2}");
        var held = Hold(game, Thing("Held", "{R}{R}{R}", "Instant"));
        var looting = Put(game, "Faithless Looting", P0, Zone.Graveyard);
        Assert.False(Castable(game, held, ""));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == looting);
        Pay(game, it, "{T}", settle: false, left: 3);
        Assert.Equal((3, 0, "Graveyard,Graveyard"), (game.P0().Pool.Of(Color.Red), game.State.Stack.Count, Zones(game, it, held)));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == looting);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Null_Brooch_counters_a_noncreature_spell_for_the_whole_hand(int cards)
    {
        var game = Start(second: new Do("P0"));
        var it = Play(game, "Null Brooch", "{4}");
        for (var i = 0; i < cards; i++) Hold(game);
        Next(game, P1);
        Cast(game, Creature("Theirs") with { Types = ["Artifact", "Creature"] }, P1, settle: false);
        Assert.False(Offered(game, it, "{2}{T}"));
        Settle(game);
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        Pay(game, it, "{2}{T}");
        Assert.Equal((20, Zone.Graveyard, 0, cards), (Life(game), In(game, bolt), Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Slate_of_Ancestry_draws_for_your_creatures_after_the_hand_is_gone()
    {
        var game = Start();
        var it = Play(game, "Slate of Ancestry", "{4}");
        Mine(game);
        Mine(game);
        Mine(game);
        Foe(game);
        ObjectId[] held = [Hold(game), Hold(game)];
        Pay(game, it, "{4}{T}");
        Assert.Equal(("Graveyard,Graveyard", 3, 37), (Zones(game, held), Hand(game), Library(game)));
    }

    [Fact]
    public void Subira_Tulzidi_Caravanner_lets_another_small_creature_through()
    {
        var game = Start(new Do("Large|Subira, Tulzidi Caravanner|Small"));
        var it = Play(game, "Subira, Tulzidi Caravanner", "{2}{R}");
        Mine(game, 3, 3, "Large");
        Assert.Equal((true, false), (Has(game, it, "Haste"), Offered(game, it, "{1}", "blocked")));
        var (small, foe) = (Mine(game, 2, 2, "Small"), Foe(game, 0, 9));
        Pay(game, it, "{1}", "blocked");
        Count(game, small, "+1/+1", 1);
        Fight(game, [small], (foe, small));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Subira_Tulzidi_Caravanner_draws_for_each_small_creature_that_connects()
    {
        var game = Start();
        var it = Put(game, "Subira, Tulzidi Caravanner");
        var (small, tiny, large) = (Mine(game), Mine(game, 1, 1), Mine(game, 3, 3));
        var held = Hold(game);
        Pay(game, it, "{1}{R}{T}", "discard");
        Assert.Equal((0, Zone.Graveyard), (Hand(game), In(game, held)));
        Hit(game, small, P1, 2, combat: false);
        Hit(game, Foe(game), P0, 2);
        Assert.Equal(0, Hand(game));
        Fight(game, [small, tiny, large]);
        Assert.Equal((2, 12), (Hand(game), Life(game, P1)));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(small));
        Fight(game, [small]);
        Assert.Equal(2, Hand(game));
    }

    // ---- A creature exerted -----------------------------------------------------------------------------------

    [Fact]
    public void Hope_Tender_untaps_one_land_or_exerted_two()
    {
        var game = Start(new Do("Island"));
        var it = Play(game, "Hope Tender", "{1}{G}");
        var one = Lands(game, 1);
        Assert.True(Offered(game, it, "{1}{T}", "target land"));
        Assert.False(Offered(game, it, "{1}{T}", "exert"));
        Pay(game, it, "{1}{T}", "untap target land");
        Assert.False(Tapped(game, one[0]));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Tapped(game, it));
        ObjectId[] two = [one[0], .. Lands(game, 1, owner: P1)];
        game.Emit(new Tapped(one[0]));
        Pay(game, it, "{1}{T}", "exert");
        Assert.DoesNotContain(two, x => Tapped(game, x));
        Assert.True(Exerted(game, it));
    }

    [Fact]
    public void Oasis_Ritualist_makes_one_mana_or_exerted_two_of_a_color()
    {
        var game = Start(new Do(says: "Blue"));
        var it = Play(game, "Oasis Ritualist", "{3}{G}");
        Assert.Equal("BGRUW", string.Concat(TapsFor(game, it).Distinct()));
        Pay(game, it, "{T}", "exert", settle: false, left: 2);
        Assert.Equal((2, 0), (game.P0().Pool.Of(Color.Blue), game.State.Stack.Count));
        Assert.True(Exerted(game, it));
    }

    [Fact]
    public void Steward_of_Solidarity_exerted_makes_a_Warrior()
    {
        var game = Start();
        var it = Play(game, "Steward of Solidarity", "{1}{W}");
        Pay(game, it, "{T}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 White Creature Warrior", true), (Looks(game, token), Has(game, token, "Vigilance")));
        Assert.True(Exerted(game, it));
    }

    [Fact]
    public void Fervent_Paincaster_hits_a_player_or_exerted_a_creature()
    {
        var game = Start(new Do("P1|Foe"));
        var it = Play(game, "Fervent Paincaster", "{2}{R}");
        var foe = Foe(game);
        Pay(game, it, "{T}", "player");
        Assert.Equal((19, 0), (Life(game, P1), Damage(game, foe)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Tapped(game, it));
        Pay(game, it, "{T}", "exert");
        Assert.Equal((19, 1), (Life(game, P1), Damage(game, foe)));
        Assert.True(Exerted(game, it));
    }

    [Fact]
    public void Steward_of_Solidarity_untapped_before_the_untap_step_isnt_held_a_turn_longer()
    {
        var game = Start();
        var it = Put(game, "Steward of Solidarity");
        Pay(game, it, "{T}");
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Tapped(game, it));
        game.Emit(new Tapped(it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Tapped(game, it));
    }

    // ---- Something exiled -------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Primordial_Mist_may_manifest_in_your_end_step(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Primordial Mist", "{4}{U}");
        var top = Top(game, "Lightning Bolt");
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Library, In(game, top));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Library, yes), (In(game, top), game.State.Object(top).FaceDown));
        if (yes) Assert.Equal("2/2 Colorless Creature", Looks(game, top));
    }

    [Theory]
    [InlineData("Lightning Bolt", "{R}")]
    [InlineData("Swamp", "")]
    public void Primordial_Mist_lets_you_play_the_face_down_card_this_turn(string name, string cost)
    {
        var game = Start();
        var it = Put(game, "Primordial Mist");
        Put(game, "Primordial Mist", P1);
        Next(game, P1);
        Begin(game, Step.End, P1);
        Next(game, P0);
        Assert.True(game.State.Battlefield.Any(x => x.FaceDown && x.Controller == P1) && !Offered(game, it));
        var top = Top(game, name);
        Begin(game, Step.End);
        Begin(game, Step.Main1);
        Pay(game, it);
        Assert.Equal((Zone.Exile, false), (In(game, top), game.State.Object(top).FaceDown));
        if (cost != "") Assert.Equal((false, true), (Castable(game, top, ""), Castable(game, top, cost)));
        Assert.True(CanCast(game, top));
        Next(game, P1);
        Assert.False(CanCast(game, top));
        Next(game, P0);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Drudge_Spell_makes_Skeletons_that_regenerate_and_go_with_it()
    {
        var game = Start();
        var it = Play(game, "Drudge Spell", "{B}{B}");
        Bury(game, 3, Junk);
        Bury(game, 1);
        Assert.False(Offered(game, it, "{B}"));
        Bury(game, 1);
        Pay(game, it, "{B}");
        Assert.Equal(3, game.P0().Graveyard.Count);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 Black Creature Skeleton", Looks(game, token));
        Pay(game, token, "{B}");
        Kill(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, token), Tapped(game, token)));
        var theirs = Put(game, "Drudge Spell", P1);
        Bury(game, 2, who: P1);
        Pay(game, theirs, "{B}", by: P1);
        var bones = Mine(game, type: "Skeleton");
        Pay(game, token, "{B}");
        Assert.Single(Tokens(game, P1));
        Dies(game, it);
        Assert.Equal((0, 0, Zone.Battlefield), (Tokens(game).Count, Tokens(game, P1).Count, In(game, bones)));
    }

    [Fact]
    public void Cryptwailing_makes_a_player_discard_a_card_of_their_choice()
    {
        var game = Start(new Do("P1|Good"), new Do("Bad"));
        var it = Play(game, "Cryptwailing", "{3}{B}");
        var (good, bad) = (Hold(game, Creature("Good"), P1), Hold(game, Creature("Bad"), P1));
        Bury(game, 1);
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{1}"));
        Bury(game, 1);
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}");
        Assert.Equal(("Hand,Graveyard", 1), (Zones(game, good, bad), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Alms_exiles_the_top_card_and_prevents_one_damage()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Alms", "{W}");
        var (mine, foe) = (Mine(game, 2, 9), Foe(game));
        Assert.False(Offered(game, it, "{1}"));
        var (low, high) = (Bury(game, 1)[0], Bury(game, 1, Junk)[0]);
        Pay(game, it, "{1}");
        Assert.Equal("Graveyard,Exile", Zones(game, low, high));
        Hit(game, foe, mine, 3);
        Assert.Equal(2, Damage(game, mine));
        Hit(game, foe, mine, 1);
        Assert.Equal(3, Damage(game, mine));
        Pay(game, it, "{1}");
        Next(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
    }

    [Fact]
    public void Natures_Kiss_strengthens_the_enchanted_creature_for_the_top_card()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Nature's Kiss", "{1}{G}");
        Assert.False(Offered(game, it, "{1}"));
        var (low, high) = (Bury(game, 1)[0], Bury(game, 1, Junk)[0]);
        Pay(game, it, "{1}");
        Assert.Equal(("Graveyard,Exile", "3/3"), (Zones(game, low, high), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Drivnod_Carnage_Dominus_doubles_your_death_triggers()
    {
        var game = Start();
        Put(game, "Zulaport Cutthroat");
        Put(game, "Zulaport Cutthroat", P1);
        var it = Play(game, "Drivnod, Carnage Dominus", "{3}{B}{B}");
        Dies(game, Mine(game));
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
        Dies(game, Foe(game));
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Dies(game, it);
        Assert.Equal((23, 17), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{B}{B}", 20)]
    [InlineData("{B}", 18)]
    [InlineData("", 16)]
    public void Drivnod_Carnage_Dominus_becomes_indestructible_for_mana_or_life(string mana, int life)
    {
        var game = Start();
        var it = Put(game, "Drivnod, Carnage Dominus");
        Bury(game, 2);
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{B}{B}"));
        Bury(game, 1);
        Pay(game, it, mana, x: true);
        Assert.Equal((life, 1, 1), (Life(game), Counters(game, it, "indestructible"), game.P0().Graveyard.Count));
        Kill(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Salvage_Titan_costs_six_mana_or_three_artifacts()
    {
        var game = Start();
        Play(game, "Salvage Titan", "{4}{B}{B}");
        game = Start(new Do("Rock"));
        var it = Put(game, "Salvage Titan", P0, Zone.Hand);
        var rock = Thing("Rock", "{1}", "Artifact");
        ObjectId[] two = [Put(game, rock, P0), Put(game, rock, P0)];
        Put(game, rock, P1);
        CastSpell[] Ways() { Pool(game, ""); game.Emit(new PriorityGiven(P0)); return [.. game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it)]; }
        Assert.Empty(Ways());
        var third = Put(game, rock, P0);
        game.Take(Assert.Single(Ways()), P0);
        Settle(game);
        Assert.Equal("Battlefield,Graveyard,Graveyard,Graveyard", Zones(game, [it, .. two, third]));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(2, "Exile")]
    [InlineData(3, "Hand")]
    public void Salvage_Titan_returns_unless_it_pays_with_itself(int rocks, string where)
    {
        var game = Start(new Do("Rock"));
        var it = Put(game, "Salvage Titan", P0, Zone.Graveyard);
        Bury(game, 4);
        Bury(game, 1, Thing("Rock", "{1}", "Artifact"));
        Assert.False(Offered(game, it));
        Bury(game, rocks - 1, Thing("Rock", "{1}", "Artifact"));
        Pay(game, it);
        Assert.Equal((where, 3), (Zones(game, it), game.P0().Exile.Count));
    }

    [Fact]
    public void Necratog_eats_the_top_creature_card_whatever_lies_on_it()
    {
        var game = Start();
        var it = Play(game, "Necratog", "{1}{B}{B}");
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it));
        var (low, high, junk) = (Bury(game, 1)[0], Bury(game, 1)[0], Bury(game, 1, Junk)[0]);
        Pay(game, it);
        Assert.Equal(("Graveyard,Exile,Graveyard", "3/4"), (Zones(game, low, high, junk), PT(game, it)));
        Pay(game, it);
        Assert.Equal((Zone.Exile, "5/6", false), (In(game, low), PT(game, it), Offered(game, it)));
        Next(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    [Fact]
    public void Zombie_Scavengers_exile_the_top_creature_card()
    {
        var game = Start();
        var it = Put(game, "Zombie Scavengers");
        ObjectId[] dead = [.. Bury(game, 2), .. Bury(game, 1, Junk)];
        Pay(game, it);
        Assert.Equal("Graveyard,Exile,Graveyard", Zones(game, dead));
    }

    static void Thin(Game game, int left)
    {
        foreach (var card in game.P0().Library.Skip(left).ToList())
            game.MoveToZone(card, Zone.Hand);
    }

    [Fact]
    public void Storm_Elemental_taps_a_flier()
    {
        var game = Start(new Do("Foe|Bird"));
        var it = Play(game, "Storm Elemental", "{5}{U}");
        var (foe, bird) = (Foe(game), Put(game, Flier("Bird"), P1));
        var top = game.P0().Library[0];
        Pay(game, it, "{U}", "tap target");
        Assert.Equal((false, true, Zone.Exile, true), (Tapped(game, foe), Tapped(game, bird), In(game, top), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Snow-Covered Island", "4/5")]
    [InlineData("Island", "3/4")]
    [InlineData("Boreal Druid", "3/4")]
    public void Storm_Elemental_grows_for_a_snow_land(string top, string then)
    {
        var game = Start();
        var it = Put(game, "Storm Elemental");
        var card = Top(game, top);
        Pay(game, it, "{U}", "snow");
        Assert.Equal((then, Zone.Exile), (PT(game, it), In(game, card)));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, it));
    }

    [Theory]
    [InlineData("P1", 18, 0)]
    [InlineData("Foe", 20, 2)]
    public void Arc_Slogger_exiles_ten_cards_for_two_damage(string to, int life, int damage)
    {
        var game = Start(new Do(to));
        var it = Play(game, "Arc-Slogger", "{3}{R}{R}");
        var foe = Foe(game, 2, 9);
        Pay(game, it, "{R}");
        Assert.Equal((30, 10, life, damage), (Library(game), game.P0().Exile.Count, Life(game, P1), Damage(game, foe)));
        Thin(game, 9);
        Assert.False(Offered(game, it, "{R}"));
    }

    [Fact]
    public void Whirling_Catapult_hits_the_fliers_and_the_players()
    {
        var game = Start();
        var it = Play(game, "Whirling Catapult", "{4}");
        var (foe, bird, mine) = (Foe(game), Put(game, Flier("Bird"), P1), Put(game, Flier("Mine"), P0));
        Pay(game, it, "{2}");
        Assert.Equal((0, 1, 1, 19, 19, 38), (Damage(game, foe), Damage(game, bird), Damage(game, mine), Life(game), Life(game, P1), Library(game)));
        Thin(game, 1);
        Assert.False(Offered(game, it, "{2}"));
    }

    [Fact]
    public void Royal_Herbalist_gains_a_life_for_the_top_card()
    {
        var game = Start();
        var it = Play(game, "Royal Herbalist", "{W}");
        var top = game.P0().Library[0];
        Pay(game, it, "{2}");
        Assert.Equal((21, Zone.Exile, 39), (Life(game), In(game, top), Library(game)));
        Thin(game, 0);
        Assert.False(Offered(game, it, "{2}"));
    }

    [Fact]
    public void Seasoned_Tactician_prevents_the_next_damage_of_a_source()
    {
        var game = Start(new Do("Chosen"));
        var it = Play(game, "Seasoned Tactician", "{2}{W}");
        var (chosen, foe) = (Foe(game, name: "Chosen"), Foe(game));
        Pay(game, it, "{3}");
        Assert.Equal((36, 4), (Library(game), game.P0().Exile.Count));
        Hit(game, foe, P0, 2);
        Assert.Equal(18, Life(game));
        Hit(game, chosen, it, 1);
        Assert.Equal(1, Damage(game, it));
        Hit(game, chosen, P0, 7);
        Assert.Equal(18, Life(game));
        Hit(game, chosen, P0, 2);
        Assert.Equal(16, Life(game));
        Pay(game, it, "{3}");
        Next(game, P1);
        Hit(game, chosen, P0, 2);
        Assert.Equal(14, Life(game));
        Thin(game, 3);
        Assert.False(Offered(game, it, "{3}"));
    }

    [Fact]
    public void Bone_Dragon_returns_tapped_for_seven_others()
    {
        var game = Start();
        var it = Play(game, "Bone Dragon", "{3}{B}{B}");
        Bury(game, 6, Junk);
        Assert.True(Has(game, it, "Flying"));
        Dies(game, it);
        Bury(game, 1, who: P1);
        Assert.False(Offered(game, it, "{3}{B}{B}"));
        Bury(game, 1);
        Pay(game, it, "{3}{B}{B}");
        Assert.Equal((Zone.Battlefield, true, 7, 0), (In(game, it), Tapped(game, it), game.P0().Exile.Count, game.P0().Graveyard.Count));
        Bury(game, 8);
        Assert.False(Offered(game, it, "{3}{B}{B}"));
    }

    [Fact]
    public void Cabal_Surgeon_returns_a_creature_card_for_two_others()
    {
        var game = Start(new Do("Junk|Wanted"));
        var it = Play(game, "Cabal Surgeon", "{2}{B}{B}");
        ObjectId[] junk = Bury(game, 2, Junk);
        Assert.False(Offered(game, it, "{2}{B}{B}{T}"));
        var wanted = Bury(game, 1, Creature("Wanted"))[0];
        Pay(game, it, "{2}{B}{B}{T}");
        Assert.Equal("Hand,Exile,Exile", Zones(game, [wanted, .. junk]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mines_of_Moria_enters_tapped_without_a_legendary_creature(bool legend)
    {
        var game = Start();
        Mine(game);
        Put(game, Creature("Their Legend") with { Supertypes = ["Legendary"] }, P1);
        Put(game, Thing("Legendary Rock", "{1}", "Artifact") with { Supertypes = ["Legendary"] }, P0);
        if (legend) Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P0);
        var it = PlayLand(game, "Mines of Moria");
        Assert.Equal((!legend, "R"), (Tapped(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Great_Arashin_City_enters_tapped_without_a_Forest_or_a_Plains(bool forest, bool plains, bool tapped)
    {
        var game = Start();
        Lands(game, 1);
        Lands(game, 1, "Plains", P1);
        if (forest) Lands(game, 1, "Forest");
        if (plains) Lands(game, 1, "Plains");
        var it = PlayLand(game, "Great Arashin City");
        Assert.Equal((tapped, "B"), (Tapped(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("Mines of Moria", null, "{3}{R}{T}", 3, false, 2, "Colorless Artifact Treasure", "")]
    [InlineData("Kessig Wolfrider", "{R}", "{2}{R}{T}", 3, false, 1, "3/2 Red Creature Wolf", "")]
    [InlineData("Bearscape", "{1}{G}{G}", "{1}{G}", 2, false, 1, "2/2 Green Creature Bear", "")]
    [InlineData("Moorland Haunt", null, "{W}{U}{T}", 1, true, 1, "1/1 White Creature Spirit", "Flying")]
    [InlineData("Great Arashin City", null, "{1}{B}{T}", 1, true, 1, "1/1 White Creature Spirit", "")]
    [InlineData("Vault Robber", "{1}{R}", "{1}{T}", 1, true, 1, "Colorless Artifact Treasure", "")]
    [InlineData("Sanctifier of Souls", "{3}{W}", "{2}{W}", 1, true, 1, "1/1 White Creature Spirit", "Flying")]
    [InlineData("Balduvian Dead", "{3}{B}", "{2}{R}", 1, true, 1, "3/1 Black Red Creature Graveborn", "Haste")]
    public void Cards_exiled_from_the_graveyard_make_a_token(string name, string cost, string mana, int count, bool creature, int made, string looks, string keyword)
    {
        var game = Start();
        var it = cost is null ? PlayLand(game, name) : Play(game, name, cost);
        game.Emit(new Untapped(it));
        if (creature) Bury(game, 4, Junk);
        else Bury(game, count - 1);
        Bury(game, 3, who: P1);
        Assert.False(Offered(game, it, mana, "exile"));
        var last = Bury(game, 1, creature ? null : Junk)[0];
        Pay(game, it, mana, "exile");
        Assert.Equal((Zone.Exile, count, 3), (In(game, last), game.P0().Exile.Count, game.P1().Graveyard.Count));
        Assert.Equal(made, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal((looks, keyword, false), (Looks(game, x.Id), string.Join(",", Now(game, x.Id).Keywords), x.Tapped)));
    }

    [Fact]
    public void Kessig_Wolfrider_has_menace_and_Moorland_Haunt_gives_colorless_mana()
    {
        var game = Start();
        Assert.Equal((true, "C"), (Has(game, Put(game, "Kessig Wolfrider"), "Menace"), TapsFor(game, PlayLand(game, "Moorland Haunt"))));
    }

    [Fact]
    public void Sanctifier_of_Souls_grows_for_each_other_creature_of_yours()
    {
        var game = Start();
        var it = Play(game, "Sanctifier of Souls", "{3}{W}");
        Assert.Equal("2/3", PT(game, it));
        Bury(game, 1);
        Pay(game, it, "{2}{W}");
        Assert.Equal("3/4", PT(game, it));
        Cast(game, Bear);
        Foe(game);
        Settle(game);
        Assert.Equal("4/5", PT(game, it));
        Next(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData(Step.Main1, false)]
    [InlineData(Step.End, true)]
    public void Balduvian_Dead_loses_the_Graveborn_at_the_next_end_step(Step made, bool stays)
    {
        var game = Start();
        var it = Put(game, "Balduvian Dead");
        Bury(game, 1);
        Begin(game, made);
        Pay(game, it, "{2}{R}");
        if (made != Step.End) Begin(game, Step.End);
        Assert.Equal(stays ? 1 : 0, Tokens(game).Count);
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Fleeting_Spirit_strikes_first_for_three_cards()
    {
        var game = Start();
        var it = Play(game, "Fleeting Spirit", "{1}{W}");
        Bury(game, 2);
        Assert.False(Offered(game, it, "{W}", "exile three"));
        Bury(game, 1, Junk);
        Pay(game, it, "{W}", "exile three");
        Assert.Equal((true, 3), (Has(game, it, "FirstStrike"), game.P0().Exile.Count));
        Next(game, P1);
        Assert.False(Has(game, it, "FirstStrike"));
    }

    [Fact]
    public void Fleeting_Spirit_leaves_until_the_next_end_step()
    {
        var game = Start();
        var it = Put(game, "Fleeting Spirit");
        Assert.False(Offered(game, it, "", "discard"));
        Hold(game);
        Pay(game, it, "", "discard");
        Assert.Equal(Zone.Exile, In(game, it));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P0, 0), (In(game, it), game.State.Object(it).Controller, Hand(game)));
    }

    [Fact]
    public void Organ_Grinder_makes_a_player_lose_three()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Organ Grinder", "{2}{B}");
        Bury(game, 2);
        Assert.False(Offered(game, it, "{T}"));
        Bury(game, 1, Junk);
        Pay(game, it, "{T}");
        Assert.Equal((17, 20, 3), (Life(game, P1), Life(game), game.P0().Exile.Count));
    }

    [Fact]
    public void Psychic_Frog_draws_grows_and_flies()
    {
        var game = Start();
        var it = Play(game, "Psychic Frog", "{U}{B}");
        var (foe, jace) = (Foe(game, 0, 9), Enter(game, "Jace Beleren", P1));
        Fight(game, [it]);
        Assert.Equal((19, 1), (Life(game, P1), Hand(game)));
        Hit(game, it, P1, 1, combat: false);
        game.DealDamage(it, TargetRef.Of(foe), 1, true);
        Settle(game);
        Assert.Equal(1, Hand(game));
        game.DealDamage(it, TargetRef.Of(jace), 1, true);
        Settle(game);
        Assert.Equal((2, 2), (Counters(game, jace, "loyalty"), Hand(game)));
        Pay(game, it, "", "discard");
        Assert.Equal(("2/3", 1), (PT(game, it), Hand(game)));
        Bury(game, 1);
        Assert.False(Offered(game, it, "", "exile three"));
        Bury(game, 1);
        Pay(game, it, "", "exile three");
        Assert.True(Has(game, it, "Flying"));
        Next(game, P1);
        Assert.Equal((false, "2/3"), (Has(game, it, "Flying"), PT(game, it)));
    }

    // ---- The card itself exiled from the graveyard --------------------------------------------------------------

    /// <summary>Casts a card for its cost, sees that its last ability isn't there on the battlefield, puts it into the graveyard, and sees when it is there.</summary>
    static ObjectId Spent(Game game, string name, string cost, string mana, bool sorcery = false)
    {
        var it = Play(game, name, cost);
        if (In(game, it) == Zone.Battlefield)
        {
            Assert.False(Offered(game, it, mana, "exile this card"));
            Dies(game, it);
        }
        Begin(game, Step.Upkeep);
        Assert.Equal(!sorcery, Offered(game, it, mana, "exile this card"));
        Begin(game, Step.Main1);
        return it;
    }

    /// <summary>Uses that ability for exactly its cost, and sees that the card is exiled at once.</summary>
    static void Last(Game game, ObjectId it, string mana, bool x = false)
    {
        Pay(game, it, mana, "exile this card", settle: false, x: x);
        Assert.Equal(Zone.Exile, In(game, it));
        Settle(game);
        Assert.False(Offered(game, it, mana));
    }

    [Theory]
    [InlineData("Expendable Lackey", "{U}", "{1}{U}", true, 1, false, "1/1 Blue Creature Fish", "")]
    [InlineData("Spider-Slayer, Hatred Honed", "{2}", "{6}", false, 2, true, "1/1 Colorless Artifact Creature Robot", "Flying")]
    [InlineData("Leering Onlooker", "{1}{B}", "{2}{B}{B}", false, 2, true, "1/1 Black Creature Bat", "Flying")]
    [InlineData("Fairgrounds Patrol", "{1}{W}", "{1}{W}", true, 1, false, "1/1 Colorless Artifact Creature Thopter", "Flying")]
    [InlineData("Halo Scarab", "{2}", "{2}", false, 1, false, "Colorless Artifact Treasure", "")]
    [InlineData("Illustrious Historian", "{1}{R}", "{5}", false, 1, true, "3/2 White Red Creature Spirit", "")]
    public void A_card_exiled_from_the_graveyard_leaves_tokens(string name, string cost, string mana, bool sorcery, int made, bool tapped, string looks, string keyword)
    {
        var game = Start();
        var it = Spent(game, name, cost, mana, sorcery);
        Last(game, it, mana);
        Assert.Equal(made, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal((looks, tapped, keyword), (Looks(game, x.Id), x.Tapped, string.Join(",", Now(game, x.Id).Keywords.Where(k => k == "Flying")))));
    }

    [Fact]
    public void Expendable_Lackeys_Fish_cant_be_blocked()
    {
        var game = Start();
        Last(game, Put(game, "Expendable Lackey", P0, Zone.Graveyard), "{1}{U}");
        var (fish, foe) = (Tokens(game)[0].Id, Foe(game));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [fish], (foe, fish));
        Assert.Equal((19, Zone.Battlefield), (Life(game, P1), In(game, fish)));
    }

    [Fact]
    public void Halo_Scarabs_Treasure_gives_a_mana_of_any_color()
    {
        var game = Start();
        Last(game, Put(game, "Halo Scarab", P0, Zone.Graveyard), "{2}");
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        Assert.True(Castable(game, bolt, ""));
    }

    [Fact]
    public void Spider_Slayer_Hatred_Honed_destroys_the_Spider_it_damages()
    {
        var game = Start();
        var it = Put(game, "Spider-Slayer, Hatred Honed");
        var (spider, bear) = (Foe(game, 0, 9, type: "Spider"), Foe(game, 0, 9));
        Hit(game, it, bear, 1);
        Hit(game, it, P1, 1);
        Assert.Equal(Zone.Battlefield, In(game, spider));
        Hit(game, it, spider, 1);
        Assert.Equal("Graveyard,Battlefield", Zones(game, spider, bear));
    }

    [Fact]
    public void Leering_Onlooker_flies()
    {
        var game = Start();
        Assert.True(Has(game, Put(game, "Leering Onlooker"), "Flying"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Soul_of_Innistrad_returns_up_to_three_creature_cards(bool dead)
    {
        var game = Start(new Do("Junk|One|Two|Three|Four"));
        ObjectId it;
        if (dead) it = Spent(game, "Soul of Innistrad", "{4}{B}{B}", "{3}{B}{B}");
        else Assert.True(Has(game, it = Play(game, "Soul of Innistrad", "{4}{B}{B}"), "Deathtouch"));
        var junk = Bury(game, 1, Junk)[0];
        var bodies = new[] { "One", "Two", "Three", "Four" }.Select(x => Bury(game, 1, Creature(x))[0]).ToArray();
        if (dead) Last(game, it, "{3}{B}{B}");
        else Pay(game, it, "{3}{B}{B}");
        Assert.Equal(("Hand,Hand,Hand,Graveyard,Graveyard", dead ? Zone.Exile : Zone.Battlefield), (Zones(game, [.. bodies, junk]), In(game, it)));
    }

    [Fact]
    public void Tocasia_Dig_Site_Mentor_gives_your_creatures_vigilance_and_surveil()
    {
        var game = Start();
        var it = Play(game, "Tocasia, Dig Site Mentor", "{1}{G}{W}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal((true, true, false), (Has(game, it, "Vigilance"), Has(game, mine, "Vigilance"), Has(game, foe, "Vigilance")));
        Assert.False(Offered(game, foe, by: P1));
        var top = Top(game, Creature("Top"));
        Pay(game, mine, "{T}", "surveil");
        Assert.Equal((Zone.Graveyard, 40), (In(game, top), Library(game)));
        Pay(game, it, "{T}", "surveil");
        Assert.Equal(39, Library(game));
    }

    [Theory]
    [InlineData("Five|Four|One", "Battlefield,Battlefield,Graveyard,Battlefield")]
    [InlineData("Three|Four|One", "Graveyard,Battlefield,Battlefield,Battlefield")]
    public void Tocasia_Dig_Site_Mentor_returns_artifacts_worth_ten(string wants, string zones)
    {
        var game = Start(new Do(wants));
        var it = Spent(game, "Tocasia, Dig Site Mentor", "{1}{G}{W}{U}", "{2}{G}{G}{W}{W}{U}{U}", sorcery: true);
        ObjectId[] rocks = [.. new[] { ("Five", 5), ("Four", 4), ("Three", 3), ("One", 1) }.Select(x => Bury(game, 1, Thing(x.Item1, $"{{{x.Item2}}}", "Artifact"))[0])];
        var junk = Bury(game, 1, Junk)[0];
        Last(game, it, "{2}{G}{G}{W}{W}{U}{U}");
        Assert.Equal((zones, Zone.Graveyard), (Zones(game, rocks), In(game, junk)));
    }

    [Fact]
    public void Tocasia_Dig_Site_Mentor_never_returns_artifacts_worth_more_than_ten()
    {
        var game = Start(new Do("Five|Four|Three"));
        var it = Put(game, "Tocasia, Dig Site Mentor", P0, Zone.Graveyard);
        foreach (var (name, value) in new[] { ("Five", 5), ("Four", 4), ("Three", 3) })
            Bury(game, 1, Thing(name, $"{{{value}}}", "Artifact"));
        Last(game, it, "{2}{G}{G}{W}{W}{U}{U}");
        Assert.InRange(game.State.Battlefield.Sum(x => x.ManaValue), 1, 10);
    }

    [Theory]
    [InlineData("Bonebind Orator", "{1}{B}", "{3}{B}", "Creature")]
    [InlineData("Spectral Steel", "{1}{W}", "{1}{W}", "Aura")]
    [InlineData("Spectral Steel", "{1}{W}", "{1}{W}", "Equipment")]
    public void Another_card_comes_back_from_the_graveyard(string name, string cost, string mana, string kind)
    {
        var game = Start(new Do("Mine|Other|Wanted"));
        var mine = Mine(game);
        var it = Play(game, name, cost);
        if (name == "Spectral Steel") Assert.Equal("4/4", PT(game, mine));
        Dies(game, it);
        var wrong = Bury(game, 1, kind == "Creature" ? Junk : Thing("Other", "{2}", "Artifact"))[0];
        Assert.False(Offered(game, it, mana));
        var wanted = Bury(game, 1, kind switch
        {
            "Aura" => Thing("Wanted", "{2}", "Enchantment") with { Subtypes = ["Aura"] },
            "Equipment" => Thing("Wanted", "{2}", "Artifact") with { Subtypes = ["Equipment"] },
            _ => Creature("Wanted"),
        })[0];
        Last(game, it, mana);
        Assert.Equal("Hand,Graveyard", Zones(game, wanted, wrong));
    }

    [Theory]
    [InlineData(false, "P1", 17, 3)]
    [InlineData(true, "P1", 17, 3)]
    [InlineData(false, "Karn Liberated", 20, 3)]
    [InlineData(true, "Karn Liberated", 20, 3)]
    public void Soul_of_Shandalar_hits_a_player_and_a_creature_of_theirs(bool dead, string at, int life, int damage)
    {
        var game = Start(new Do(at + "|Mine|Foe"));
        var karn = Enter(game, "Karn Liberated", P1);
        var it = dead ? Spent(game, "Soul of Shandalar", "{4}{R}{R}", "{3}{R}{R}") : Play(game, "Soul of Shandalar", "{4}{R}{R}");
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        if (dead) Last(game, it, "{3}{R}{R}");
        else Pay(game, it, "{3}{R}{R}");
        Assert.Equal((life, 0, damage, at == "P1" ? 6 : 3), (Life(game, P1), Damage(game, mine), Damage(game, foe), Counters(game, karn, "loyalty")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Soul_of_Shandalar_needs_no_creature_to_hit(bool dead)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Soul of Shandalar", P0, dead ? Zone.Graveyard : Zone.Battlefield);
        Mine(game);
        if (dead) Last(game, it, "{3}{R}{R}");
        else Assert.True(Has(game, it, "FirstStrike"));
        if (!dead) Pay(game, it, "{3}{R}{R}");
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Gravestone_Strider_filters_a_mana_each_turn_and_exiles_a_card()
    {
        var game = Start(new Do("Theirs", says: "Blue"));
        var it = Play(game, "Gravestone Strider", "{2}");
        Pay(game, it, "{1}", settle: false, left: 1);
        Assert.Equal((1, 0), (game.P0().Pool.Of(Color.Blue), game.State.Stack.Count));
        Assert.False(Offered(game, it, "{1}"));
        Next(game, P1);
        Assert.True(Offered(game, it, "{1}"));
        Dies(game, it);
        var (theirs, other) = (Bury(game, 1, Creature("Theirs"), P1)[0], Bury(game, 1)[0]);
        Last(game, it, "{2}");
        Assert.Equal("Exile,Graveyard", Zones(game, theirs, other));
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 3)]
    public void Soul_of_Ravnica_draws_for_each_color_of_your_permanents(bool dead, int cards)
    {
        var game = Start();
        var it = dead ? Spent(game, "Soul of Ravnica", "{4}{U}{U}", "{5}{U}{U}") : Play(game, "Soul of Ravnica", "{4}{U}{U}");
        Mine(game);
        Mine(game, cost: "{W}{B}");
        Mine(game, cost: "{W}");
        Mine(game, cost: "{3}");
        Lands(game, 1, "Mountain");
        Foe(game, cost: "{R}");
        if (dead) Last(game, it, "{5}{U}{U}");
        else Pay(game, it, "{5}{U}{U}");
        Assert.Equal((cards, dead), (Hand(game), !Has(game, it, "Flying") || dead));
    }

    [Fact]
    public void Bramble_Wurm_gains_five_twice()
    {
        var game = Start();
        var it = Play(game, "Bramble Wurm", "{6}{G}");
        Assert.Equal((25, true, true), (Life(game), Has(game, it, "Reach"), Has(game, it, "Trample")));
        Dies(game, it);
        Last(game, it, "{2}{G}");
        Assert.Equal(30, Life(game));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Hand)]
    public void Buried_Treasure_discovers_five(bool cast, Zone where)
    {
        var game = Start(new Do(yes: cast));
        var it = Spent(game, "Buried Treasure", "{2}", "{5}", sorcery: true);
        var below = Top(game, Thing("Below", "{1}", "Artifact"));
        var five = Top(game, Thing("Five", "{5}", "Artifact"));
        ObjectId[] passed = [Top(game, "Island"), Top(game, Thing("Six", "{6}", "Artifact"))];
        Last(game, it, "{5}");
        Assert.Equal((where, "Library,Library", below, 43), (In(game, five), Zones(game, passed), game.P0().Library[0], Library(game)));
        Assert.Equal(passed.Order(Comparer<ObjectId>.Create((x, y) => x.Value - y.Value)), game.P0().Library.TakeLast(2).OrderBy(x => x.Value));
    }

    [Fact]
    public void Buried_Treasure_is_a_Treasure()
    {
        var game = Start();
        var it = Put(game, "Buried Treasure");
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        Assert.Equal(("Colorless Artifact Treasure", true), (Looks(game, it), Castable(game, bolt, "")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Gollums_Bite_weakens_a_creature_and_then_the_Ring_tempts_you()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3);
        var it = Spent(game, "Gollum's Bite", "{B}", "{3}{B}", sorcery: true);
        Assert.Equal("1/1", PT(game, foe));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
        Next(game, P0);
        var mine = Mine(game);
        Last(game, it, "{3}{B}");
        Assert.Equal((1, mine, 0), (game.P0().RingTempted, game.P0().RingBearer, game.P1().RingTempted));
        Assert.Equal(["Legendary"], Now(game, mine).Supertypes);
    }

    [Fact]
    public void Nephalia_Moondrakes_lift_one_creature_and_then_all_of_yours()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Nephalia Moondrakes", "{5}{U}{U}");
        Assert.Equal((true, true, false), (Has(game, it, "Flying"), Has(game, foe, "Flying"), Has(game, mine, "Flying")));
        Next(game, P1);
        Assert.False(Has(game, foe, "Flying"));
        Dies(game, it);
        Last(game, it, "{4}{U}{U}");
        var late = Mine(game);
        Assert.Equal((false, true, false), (Has(game, foe, "Flying"), Has(game, mine, "Flying"), Has(game, late, "Flying")));
        Next(game, P0);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Fact]
    public void Valiant_Veteran_leads_Soldiers_and_leaves_them_counters()
    {
        var game = Start();
        var (soldier, bear, foe) = (Mine(game, type: "Soldier"), Mine(game), Foe(game, type: "Soldier"));
        var it = Play(game, "Valiant Veteran", "{1}{W}");
        Assert.Equal("2/2 3/3 2/2 2/2", string.Join(" ", new[] { it, soldier, bear, foe }.Select(x => PT(game, x))));
        Dies(game, it);
        Last(game, it, "{3}{W}{W}");
        Assert.Equal("3/3 2/2 2/2", string.Join(" ", new[] { soldier, bear, foe }.Select(x => PT(game, x))));
        Assert.Equal(1, Counters(game, soldier));
    }

    [Fact]
    public void Wither_and_Bloom_kills_and_then_strengthens_your_creature()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, other) = (Foe(game, 3, 3), Mine(game));
        var it = Spent(game, "Wither and Bloom", "{1}{B}", "{1}{B}", sorcery: true);
        Assert.Equal(Zone.Graveyard, In(game, foe));
        var still = Foe(game);
        Last(game, it, "{1}{B}");
        Assert.Equal((1, 0), (Counters(game, other), Counters(game, still)));
    }

    [Fact]
    public void Wither_and_Blooms_last_ability_needs_a_creature_of_yours()
    {
        var game = Start();
        var it = Put(game, "Wither and Bloom", P0, Zone.Graveyard);
        Foe(game);
        Assert.False(Offered(game, it, "{1}{B}"));
    }

    [Theory]
    [InlineData("Placid Rottentail", "{G}", "{2}{G}", "+1/+1", 2, "Vigilance")]
    [InlineData("Daring Fiendbonder", "{3}{B}", "{1}{B}", "indestructible", 1, "Haste")]
    [InlineData("Beetle, Legacy Criminal", "{3}{U}", "{1}{U}", "+1/+1", 1, "Flying")]
    [InlineData("Cryotheory Adept", "{1}{U}", "{3}{U}", "stun", 1, "Prowess")]
    public void The_card_leaves_counters_on_a_creature(string name, string cost, string mana, string kind, int count, string keyword)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Assert.True(Has(game, Put(game, name), keyword));
        game = Start(new Do("Foe"), new Do("Foe"));
        foe = Foe(game);
        var it = Spent(game, name, cost, mana, sorcery: true);
        Last(game, it, mana);
        Assert.Equal(count, Counters(game, foe, kind));
        Assert.Equal((name.StartsWith("Beetle"), name.StartsWith("Cryo")), (Has(game, foe, "Flying"), Tapped(game, foe)));
        if (kind == "indestructible")
        {
            Kill(game);
            Assert.Equal(Zone.Battlefield, In(game, foe));
        }
        Turn(game, P1);
        Assert.Equal((kind == "stun" ? 0 : count, kind == "stun", false), (Counters(game, foe, kind), Tapped(game, foe), Has(game, foe, "Flying")));
        Turn(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Cryotheory_Adept_has_prowess()
    {
        var game = Start();
        var it = Put(game, "Cryotheory Adept");
        Cast(game, Thing("Rock", "{1}", "Artifact"));
        Cast(game, Bear);
        Assert.Equal("3/2", PT(game, it));
        Next(game, P1);
        Assert.Equal("2/1", PT(game, it));
    }

    [Fact]
    public void Daring_Fiendbonder_must_attack()
    {
        var game = Start();
        var it = Put(game, "Daring Fiendbonder");
        Mine(game);
        Fight(game, []);
        Assert.Equal((15, true), (Life(game, P1), Tapped(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Colossal_Rattlewurm_has_flash_with_a_Desert(bool desert)
    {
        var game = Start();
        Lands(game, 1, "Desert", P1);
        if (desert) Lands(game, 1, "Desert");
        var it = Play(game, "Colossal Rattlewurm", "{2}{G}{G}");
        Assert.True(Has(game, it, "Trample"));
        var second = Put(game, "Colossal Rattlewurm", P0, Zone.Hand);
        Assert.True(CanCast(game, second));
        Next(game, P1);
        Assert.Equal(desert, CanCast(game, second));
    }

    [Theory]
    [InlineData("Colossal Rattlewurm", "{2}{G}{G}", "{1}{G}", "Desert", "Island", Zone.Battlefield)]
    [InlineData("Trustworthy Scout", "{1}{W}", "{1}{W}", "Trustworthy Scout", "Test Bear", Zone.Hand)]
    public void The_card_finds_another_in_the_library(string name, string cost, string mana, string right, string wrong, Zone where)
    {
        var game = Start(new Do(wrong + "|" + right));
        var it = Spent(game, name, cost, mana);
        var (found, not) = (Top(game, right), wrong == "Island" ? Top(game, wrong) : Top(game, Bear));
        Last(game, it, mana);
        Assert.Equal((where, Zone.Library, where == Zone.Battlefield), (In(game, found), In(game, not), Tapped(game, found)));
        Assert.True(where == Zone.Battlefield || game.State.Object(found).IsKnownTo(P1));
    }


    [Fact]
    public void Scavenged_Brawler_puts_eight_counters()
    {
        string[] four = ["Flying", "Vigilance", "Trample", "Lifelink"];
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Assert.All(four, x => Assert.True(Has(game, Put(game, "Scavenged Brawler"), x)));
        var it = Spent(game, "Scavenged Brawler", "{6}", "{5}", sorcery: true);
        Last(game, it, "{5}");
        Next(game, P1);
        Assert.Equal(("6/6", 4), (PT(game, foe), Counters(game, foe)));
        Assert.All(four, x => Assert.Equal((true, 1), (Has(game, foe, x), Counters(game, foe, x.ToLowerInvariant()))));
    }

    [Fact]
    public void Geistblast_copies_your_spell()
    {
        var game = Start(new Do("P1|Foe"), new Do("P0"));
        var it = Play(game, "Geistblast", "{2}{R}");
        Assert.Equal((18, Zone.Graveyard), (Life(game, P1), In(game, it)));
        game.Emit(new LifeChanged(P1, 2, "test"));
        var foe = Foe(game, 2, 9);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.False(Offered(game, it, "{2}{U}"));
        Settle(game);
        Cast(game, "Lightning Bolt", settle: false);
        Last(game, it, "{2}{U}");
        Assert.Equal((14, 0, 1), (Life(game, P1), Damage(game, foe), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Geistblasts_copy_may_go_elsewhere()
    {
        var game = Start(new Turned("P1", "Foe"));
        var it = Put(game, "Geistblast", P0, Zone.Graveyard);
        var foe = Foe(game, 2, 9);
        Cast(game, "Lightning Bolt", settle: false);
        Last(game, it, "{2}{U}");
        Assert.Equal((17, 3), (Life(game, P1), Damage(game, foe)));
    }

    /// <summary>Takes one target the first time a player or creature is to be damaged, and another later.</summary>
    sealed class Turned(string first, string then) : IDecisionMaker
    {
        readonly Do _first = new(first), _then = new(then);
        bool _asked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets { Candidates: var offered } || !offered.Any(x => x.IsPlayer)) return _then.Decide(state, decision);
            (var by, _asked) = (_asked ? _then : _first, true);
            return by.Decide(state, decision);
        }
    }

    [Theory]
    [InlineData("{4}{U}")]
    [InlineData("{4}{R}")]
    public void Maestros_Initiate_draws_two_and_then_discards(string mana)
    {
        var game = Start(new Do("Second"));
        var it = Play(game, "Maestros Initiate", "{2}{B}");
        Dies(game, it);
        var (second, first, held) = (Top(game, Creature("Second")), Top(game, Creature("First")), Hold(game));
        Assert.False(Offered(game, it, "{5}"));
        Last(game, it, mana);
        Assert.Equal("Hand,Graveyard,Hand", Zones(game, first, second, held));
    }

    [Fact]
    public void Runehorn_Hellkite_gives_each_player_a_new_hand()
    {
        var game = Start();
        var it = Spent(game, "Runehorn Hellkite", "{5}{R}", "{5}{R}");
        ObjectId[] held = [Hold(game), Hold(game), Hold(game, who: P1)];
        Assert.True(Has(game, Put(game, "Runehorn Hellkite"), "Flying"));
        Last(game, it, "{5}{R}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard", 7, 7, 33, 33), (Zones(game, held), Hand(game), Hand(game, P1), Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Faerie_Dreamthief_surveils_and_then_draws_for_a_life(bool bury)
    {
        var game = Start(bury ? new Do() : new Do(few: true, yes: false, no: "graveyard"));
        var top = Top(game, Creature("Top"));
        var it = Play(game, "Faerie Dreamthief", "{B}");
        Assert.Equal((bury ? Zone.Graveyard : Zone.Library, true), (In(game, top), Has(game, it, "Flying")));
        Dies(game, it);
        Last(game, it, "{2}{B}");
        Assert.Equal((19, 1, bury ? Zone.Graveyard : Zone.Hand), (Life(game), Hand(game), In(game, top)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void White_Tiger_Amulet_Keeper_draws_and_may_put_a_land(bool yes)
    {
        var game = Start(yes ? new Do("Held|Swamp") : new Do(few: true, yes: false));
        var it = Spent(game, "White Tiger, Amulet Keeper", "{1}{G}", "{3}{G}");
        var land = Top(game, "Swamp");
        var held = Hold(game);
        Last(game, it, "{3}{G}");
        Assert.Equal((yes ? "Battlefield,Hand" : "Hand,Hand", false, 0), (Zones(game, land, held), Tapped(game, land), game.P0().LandsPlayedThisTurn));
    }

    [Fact]
    public void Morbius_the_Living_Vampire_finds_one_of_three_and_puts_the_rest_below()
    {
        var game = Start(new Do("B"));
        var it = Spent(game, "Morbius the Living Vampire", "{2}{U}{B}", "{U}{B}");
        Assert.All(new[] { "Flying", "Vigilance", "Lifelink" }, x => Assert.True(Has(game, Put(game, "Morbius the Living Vampire"), x)));
        var (c, b, a) = (Top(game, Creature("C")), Top(game, Creature("B")), Top(game, Creature("A")));
        var fourth = game.P0().Library[3];
        Last(game, it, "{U}{B}");
        Assert.Equal(("Library,Hand,Library", fourth), (Zones(game, a, b, c), game.P0().Library[0]));
        Assert.Equal([c, a], game.P0().Library.TakeLast(2).OrderBy(x => x.Value));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Soul_of_Theros_strengthens_your_creatures_for_the_turn(bool dead)
    {
        var game = Start();
        var it = dead ? Spent(game, "Soul of Theros", "{4}{W}{W}", "{4}{W}{W}") : Play(game, "Soul of Theros", "{4}{W}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        if (dead) Last(game, it, "{4}{W}{W}");
        else Pay(game, it, "{4}{W}{W}");
        if (!dead) Assert.Equal(("8/8", true), (PT(game, it), Has(game, it, "Vigilance")));
        var late = Mine(game);
        Assert.Equal(("4/4", true, true), (PT(game, mine), Has(game, mine, "FirstStrike"), Has(game, mine, "Lifelink")));
        Assert.Equal(("2/2", "2/2", false), (PT(game, foe), PT(game, late), Has(game, foe, "Lifelink")));
        Next(game, P1);
        Assert.Equal(("2/2", false, false), (PT(game, mine), Has(game, mine, "FirstStrike"), Has(game, mine, "Lifelink")));
    }

    [Fact]
    public void Angel_of_Grace_keeps_damage_from_killing_you_this_turn()
    {
        var game = Start();
        Next(game, P1);
        var foe = Foe(game);
        var it = Play(game, "Angel of Grace", "{3}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Hit(game, foe, P0, 5);
        Assert.Equal(15, Life(game));
        Hit(game, foe, P0, 50);
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal((1, false), (Life(game), game.State.Over));
        Next(game, P0);
        Hit(game, foe, P0, 1);
        Assert.True(game.State.Over && game.State.Winner == P1);
    }

    [Fact]
    public void Angel_of_Grace_doesnt_stop_a_loss_of_life()
    {
        var game = Start(second: new Do("P0"));
        Play(game, "Angel of Grace", "{3}{W}{W}");
        game.Emit(new LifeChanged(P0, -19, "test"));
        Put(game, "Organ Grinder", P1);
        Bury(game, 3, who: P1);
        Pay(game, game.State.Battlefield.First(x => x.Card.Name == "Organ Grinder").Id, "{T}", by: P1);
        Assert.True(game.State.Over && game.State.Winner == P1);
    }

    [Theory]
    [InlineData(-18)]
    [InlineData(5)]
    public void Angel_of_Grace_makes_your_life_ten(int change)
    {
        var game = Start();
        var it = Put(game, "Angel of Grace", P0, Zone.Graveyard);
        game.Emit(new LifeChanged(P0, change, "test"));
        Last(game, it, "{4}{W}{W}");
        Assert.Equal((10, 20), (Life(game), Life(game, P1)));
    }

    // ---- Other cards exiled ------------------------------------------------------------------------------------

    static CardDefinition Relic(string name, int value) => Thing(name, $"{{{value}}}", "Artifact") with { Supertypes = ["Legendary"] };

    [Fact]
    public void The_Capitoline_Triad_costs_one_less_for_each_historic_card()
    {
        var game = Start();
        Bury(game, 1, Relic("Relic", 3));
        Bury(game, 1, Thing("Rock", "{1}", "Artifact"));
        Bury(game, 1, Creature("Legend") with { Supertypes = ["Legendary"] });
        Bury(game, 1, Junk with { Subtypes = ["Saga"] });
        Bury(game, 2);
        Bury(game, 2, Thing("Rock", "{1}", "Artifact"), P1);
        var it = Put(game, "The Capitoline Triad", P0, Zone.Hand);
        Assert.Equal((false, true), (Castable(game, it, "{5}"), Castable(game, it, "{6}")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0, 10), (In(game, it), game.P0().Pool.Total, game.State.Object(it).ManaValue));
    }

    [Fact]
    public void The_Capitoline_Triad_makes_an_emblem_for_thirty_mana_value()
    {
        var game = Start();
        var it = Put(game, "The Capitoline Triad");
        ObjectId[] relics = [.. Bury(game, 1, Relic("Relic", 15)), .. Bury(game, 1, Relic("Relic", 14))];
        Bury(game, 1, Creature("Large", cost: "{9}"));
        Assert.False(Offered(game, it));
        relics = [.. relics, .. Bury(game, 1, Relic("Relic", 1))];
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it);
        Assert.Equal("Exile,Exile,Exile", Zones(game, relics));
        Assert.Single(game.State.Emblems);
        Assert.Equal(("9/9", "10/10", "2/2"), (PT(game, it), PT(game, mine), PT(game, Foe(game))));
        Dies(game, it);
        Next(game, P1);
        Assert.Equal(("10/10", "9/9"), (PT(game, mine), PT(game, Mine(game))));
    }

    [Fact]
    public void Corpseweft_makes_a_horror_twice_as_big_as_the_cards_exiled()
    {
        var game = Start(new Do("One|Two"));
        var it = Play(game, "Corpseweft", "{2}{B}");
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{1}{B}"));
        var (one, two, three) = (Bury(game, 1, Creature("One"))[0], Bury(game, 1, Creature("Two"))[0], Bury(game, 1, Creature("Three"))[0]);
        Pay(game, it, "{1}{B}");
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, one, two, three));
        Pay(game, it, "{1}{B}");
        Assert.Equal(["2/2 Black Creature Horror Zombie", "4/4 Black Creature Horror Zombie"], Tokens(game).Select(x => Looks(game, x.Id)).Order());
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Altar_of_Bhaal_brings_a_creature_back_for_one_exiled()
    {
        var game = Start(new Do("Mine|Dead"));
        var it = Play(game, "Altar of Bhaal // Bone Offering", "{1}{B}");
        var dead = Bury(game, 1)[0];
        Foe(game);
        Assert.False(Offered(game, it, "{2}{B}{T}"));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{2}{B}{T}");
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal("Exile,Battlefield", Zones(game, mine, dead));
    }

    [Fact]
    public void Bone_Offering_makes_a_Skeleton_and_leaves_the_Altar_to_cast()
    {
        var game = Start();
        var it = Put(game, "Altar of Bhaal // Bone Offering", P0, Zone.Hand);
        bool Offering(string mana) { Pool(game, mana); game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == it && Game.CastsBack(cast.Alternative)); }
        Assert.Equal((false, false, true), (Offering("{1}{B}"), Offering("{3}"), Offering("{2}{B}")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && Game.CastsBack(x.Alternative)), P0);
        Settle(game);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("4/1 Black Creature Skeleton", true, true, Zone.Exile), (Looks(game, token.Id), token.Tapped, Has(game, token.Id, "Menace"), In(game, it)));
        Assert.Equal((true, false), (Castable(game, it, "{1}{B}"), Offering("{2}{B}")));
        Next(game, P0);
        Assert.True(Castable(game, it, "{1}{B}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal("Colorless Artifact", Looks(game, it).Replace("Black", "Colorless"));
    }

    [Fact]
    public void City_of_Shadows_taps_for_its_storage_counters()
    {
        var game = Start();
        var it = PlayLand(game, "City of Shadows");
        Foe(game);
        Assert.False(Offered(game, it, "", "creature"));
        ObjectId[] mine = [Mine(game), Mine(game)];
        Pay(game, it, "{T}", "creature");
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "creature");
        Assert.Equal(("Exile,Exile", 2), (Zones(game, mine), Counters(game, it, "storage")));
        game.Emit(new Untapped(it));
        var (two, three) = (Hold(game, Thing("Two", "{2}", "Artifact")), Hold(game, Thing("Three", "{3}", "Artifact")));
        Assert.Equal((true, false), (Castable(game, two, ""), Castable(game, three, "")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == two), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true, 2), (In(game, two), Tapped(game, it), Counters(game, it, "storage")));
    }

    [Fact]
    public void Osgir_the_Reconstructor_strengthens_for_an_artifact()
    {
        var game = Start(new Do("Foe|Mine|Rock"));
        var it = Play(game, "Osgir, the Reconstructor", "{2}{R}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal((true, false), (Has(game, it, "Vigilance"), Offered(game, it, "{1}", "sacrifice")));
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Pay(game, it, "{1}", "sacrifice");
        Assert.Equal(("4/2", "2/2", Zone.Graveyard), (PT(game, mine), PT(game, foe), In(game, rock)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(3, "{3}", true)]
    [InlineData(3, "{2}", false)]
    [InlineData(0, "", true)]
    public void Osgir_the_Reconstructor_copies_an_artifact_card_of_mana_value_X(int value, string mana, bool can)
    {
        var game = Start();
        var it = Put(game, "Osgir, the Reconstructor");
        Bury(game, 1);
        Assert.False(Offered(game, it, mana, "copies"));
        var rock = Bury(game, 1, Thing("Rock", value == 0 ? "{0}" : $"{{{value}}}", "Artifact"))[0];
        Assert.Equal(can, Offered(game, it, mana, "copies"));
        if (!can) return;
        OnlyAsASorcery(game, it, mana, "copies");
        Pay(game, it, mana + "{T}", "copies", x: true);
        Assert.Equal((Zone.Exile, 2, 2), (In(game, rock), On(game, "Rock"), Tokens(game).Count));
    }

    [Fact]
    public void Osgir_the_Reconstructor_exiles_only_what_fits_X()
    {
        var game = Start(new Do("Dear|Cheap", number: 1));
        var it = Put(game, "Osgir, the Reconstructor");
        var (dear, cheap) = (Bury(game, 1, Thing("Dear", "{3}", "Artifact"))[0], Bury(game, 1, Thing("Cheap", "{1}", "Artifact"))[0]);
        Pay(game, it, "{3}{T}", "copies", x: true, left: 2);
        Assert.Equal(("Graveyard,Exile", 2), (Zones(game, dear, cheap), On(game, "Cheap")));
    }

    [Fact]
    public void Thelon_of_Havenwood_gives_each_Fungus_a_spore()
    {
        var game = Start();
        var it = Play(game, "Thelon of Havenwood", "{G}{G}");
        var (mine, foe, bear) = (Mine(game, type: "Fungus"), Foe(game, type: "Fungus"), Mine(game));
        Bury(game, 1);
        Assert.False(Offered(game, it, "{B}{G}"));
        ObjectId[] dead = [Bury(game, 1, Creature("Dead", type: "Fungus"), P1)[0], Bury(game, 1, Creature("Dead", type: "Fungus"))[0]];
        Pay(game, it, "{B}{G}");
        Pay(game, it, "{B}{G}");
        Assert.Equal(("Exile,Exile", "4/4", "4/4", "2/2"), (Zones(game, dead), PT(game, mine), PT(game, foe), PT(game, bear)));
        Assert.Equal((2, 0), (Counters(game, mine, "spore"), Counters(game, bear, "spore")));
        Count(game, bear, "spore", 1);
        Assert.Equal("2/2", PT(game, bear));
        Dies(game, it);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Gallia, Tragic Host", "{1}{B}", "{4}{B}", true, "3/2")]
    [InlineData("Scrapheap Scrounger", "{2}", "{1}{B}", false, "3/2")]
    public void Another_creature_card_exiled_brings_it_back(string name, string cost, string mana, bool tapped, string then)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Bury(game, 1);
        Assert.False(Offered(game, it, mana));
        game.MoveToZone(game.P0().Graveyard[0], Zone.Exile);
        Dies(game, it);
        Bury(game, 1, Junk);
        Bury(game, 1, who: P1);
        Assert.False(Offered(game, it, mana));
        var other = Bury(game, 1)[0];
        Pay(game, it, mana);
        Assert.Equal(("Battlefield,Exile", tapped, tapped ? 1 : 0, then), (Zones(game, it, other), Tapped(game, it), Counters(game, it), PT(game, it)));
        Assert.Equal(tapped, Has(game, it, "Menace"));
    }

    [Fact]
    public void Scrapheap_Scrounger_cant_block()
    {
        var game = Start();
        var it = Put(game, "Scrapheap Scrounger");
        var foe = Foe(game);
        Next(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Dread_Rider_makes_the_opponent_lose_three()
    {
        var game = Start();
        var it = Play(game, "Dread Rider", "{5}{B}");
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{1}{B}{T}"));
        Bury(game, 1);
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((20, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Littjara_Glade_Warden_puts_two_counters_and_is_every_type()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Littjara Glade-Warden", "{3}{G}");
        var foe = Foe(game);
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{2}{G}{T}"));
        Bury(game, 1);
        OnlyAsASorcery(game, it, "{2}{G}{T}");
        Pay(game, it, "{2}{G}{T}");
        Assert.Equal("4/4", PT(game, foe));
        Put(game, "Valiant Veteran");
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData("Air Elemental", "1/1 Blue Artifact Creature Construct Elemental", "2/2")]
    [InlineData("Pack Rat", "1/1 Black Artifact Creature Construct Rat", "2/2")]
    public void Dollhouse_of_Horrors_makes_a_doll_of_a_dead_creature(string name, string looks, string beside)
    {
        var game = Start();
        var it = Play(game, "Dollhouse of Horrors", "{5}");
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{1}{T}"));
        var dead = Bury(game, 1, Named(name))[0];
        OnlyAsASorcery(game, it, "{1}{T}");
        Pay(game, it, "{1}{T}");
        var doll = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Exile, name, looks, true, name == "Air Elemental"), (In(game, dead), doll.Card.Name, Looks(game, doll.Id), Has(game, doll.Id, "Haste"), Has(game, doll.Id, "Flying")));
        Mine(game, type: "Construct");
        Foe(game, type: "Construct");
        Assert.Equal(beside, PT(game, doll.Id));
        Next(game, P1);
        Assert.False(Has(game, doll.Id, "Haste"));
    }

    [Fact]
    public void Havengul_Runebinder_strengthens_the_new_Zombie_with_the_others()
    {
        var game = Start();
        var it = Play(game, "Havengul Runebinder", "{2}{U}{U}");
        var (mine, bear, foe) = (Mine(game, type: "Zombie"), Mine(game), Foe(game, type: "Zombie"));
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{2}{U}{T}"));
        Bury(game, 1);
        Pay(game, it, "{2}{U}{T}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/3 Black Creature Zombie", "3/3", "2/2", "2/2"), (Looks(game, token), PT(game, mine), PT(game, bear), PT(game, foe)));
        Assert.Equal((1, 1), (Counters(game, token), Counters(game, mine)));
    }

    [Theory]
    [InlineData(false, 18)]
    [InlineData(true, 19)]
    public void Rust_Harvester_grows_before_it_deals_its_power(bool gone, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Rust Harvester", "{R}");
        Bury(game, 1);
        Assert.Equal((true, false), (Has(game, it, "Menace"), Offered(game, it, "{2}{T}")));
        var rock = Bury(game, 1, Thing("Rock", "{1}", "Artifact"))[0];
        Pay(game, it, "{2}{T}", settle: false);
        if (gone) Dies(game, it);
        else Settle(game);
        Assert.Equal((life, Zone.Exile), (Life(game, P1), In(game, rock)));
        if (!gone) Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Rust_Harvester_doesnt_grow_when_its_target_is_gone()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Rust Harvester");
        var foe = Foe(game);
        Bury(game, 1, Thing("Rock", "{1}", "Artifact"));
        Pay(game, it, "{2}{T}", settle: false);
        Dies(game, foe);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData(1, true, true)]
    [InlineData(1, false, false)]
    [InlineData(0, true, false)]
    public void Molten_Tail_Masticore_wants_a_card_each_upkeep(int cards, bool yes, bool stays)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Molten-Tail Masticore", "{4}");
        for (var i = 0; i < cards; i++) Hold(game);
        Next(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, cards), (In(game, it), Hand(game)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((stays ? Zone.Battlefield : Zone.Graveyard, stays ? 0 : cards), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Molten_Tail_Masticore_burns_and_regenerates()
    {
        var game = Start(new Do("P1"), new Do("Molten-Tail Masticore"));
        var it = Put(game, "Molten-Tail Masticore");
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{4}", "damage"));
        Bury(game, 1);
        Pay(game, it, "{4}", "damage");
        Assert.Equal((16, 1), (Life(game, P1), game.P0().Exile.Count));
        Pay(game, it, "{2}", "regenerate");
        Kill(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Kill(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Soul_Shepherd_gains_a_life_for_a_creature_card()
    {
        var game = Start();
        var it = Play(game, "Soul Shepherd", "{1}{W}");
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{W}"));
        var dead = Bury(game, 1)[0];
        Pay(game, it, "{W}");
        Assert.Equal((21, Zone.Exile), (Life(game), In(game, dead)));
    }

    [Fact]
    public void Dread_Defiler_takes_the_exiled_cards_power_for_colorless_mana()
    {
        var game = Start();
        var it = Play(game, "Dread Defiler", "{6}{B}");
        Assert.Empty(Now(game, it).Colors);
        Bury(game, 1, Junk);
        Assert.False(Offered(game, it, "{4}"));
        var dead = Bury(game, 1, Creature("Large", 5, 1))[0];
        Assert.False(Offered(game, it, "{B}{B}{B}{B}") || Offered(game, it, "{3}"));
        Pay(game, it, "{4}", x: true);
        Assert.Equal((15, 20, Zone.Exile), (Life(game, P1), Life(game), In(game, dead)));
    }

    [Fact]
    public void Dread_Defiler_reads_a_power_that_only_the_graveyard_tells()
    {
        var game = Start();
        var it = Put(game, "Dread Defiler");
        Put(game, Creature("Rat", type: "Rat"), P0);
        Put(game, Creature("Rat", type: "Rat"), P0);
        Bury(game, 1, Named("Pack Rat"));
        Pay(game, it, "{4}", x: true);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("sacrifice", "Battlefield,Graveyard")]
    [InlineData("exile", "Exile,Battlefield")]
    public void Cabal_Patriarch_weakens_a_creature_for_one_given_up(string cost, string zones)
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Cabal Patriarch", "{3}{B}{B}{B}");
        var (foe, mine) = (Foe(game, 5, 5), Mine(game));
        Bury(game, 1, Junk);
        if (cost == "exile") Assert.False(Offered(game, it, "{2}{B}", cost));
        var dead = Bury(game, 1)[0];
        Pay(game, it, "{2}{B}", cost);
        Assert.Equal(("3/3", cost == "exile" ? zones : "Graveyard,Graveyard"), (PT(game, foe), Zones(game, dead, mine)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Scarred_Vinebreeder_grows_for_an_Elf_card()
    {
        var game = Start();
        var it = Play(game, "Scarred Vinebreeder", "{1}{B}");
        Bury(game, 1);
        Assert.False(Offered(game, it, "{2}{B}"));
        var elf = Bury(game, 1, Creature("Elf", type: "Elf"))[0];
        Pay(game, it, "{2}{B}");
        Assert.Equal(("4/4", Zone.Exile), (PT(game, it), In(game, elf)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    // ---- Other cards with what was mended ------------------------------------------------------------------------

    [Fact]
    public void Teysa_Karlov_dying_doubles_what_her_death_triggers()
    {
        var game = Start();
        Put(game, "Zulaport Cutthroat");
        var it = Put(game, "Teysa Karlov");
        Dies(game, it);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void The_Masamune_doubles_the_death_of_its_own_bearer()
    {
        var game = Start();
        var (cutthroat, it) = (Put(game, "Zulaport Cutthroat"), Put(game, "The Masamune"));
        game.Emit(new Attached(it, cutthroat));
        Dies(game, cutthroat);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Crashing Tide")]
    [InlineData("Graveyard Shift")]
    [InlineData("Mutual Destruction")]
    [InlineData("Supernatural Rescue")]
    [InlineData("Take for a Ride")]
    public void A_sorcery_has_flash_under_its_condition(string name)
    {
        var game = Start(new Do("P1"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Put(game, name, P0, Zone.Hand);
        Bury(game, 1, Creature("Dead", cost: "{1}"));
        Assert.True(CanCast(game, it));
        Next(game, P1);
        Assert.False(CanCast(game, it));
        switch (name)
        {
            case "Crashing Tide": Mine(game, type: "Merfolk"); break;
            case "Graveyard Shift": foreach (var value in new[] { 2, 3, 4, 5 }) Bury(game, 1, Creature("Dead", cost: $"{{{value}}}")); break;
            case "Mutual Destruction": Put(game, "Angel of Grace"); break;
            case "Supernatural Rescue": Mine(game, type: "Spirit"); break;
            default: Cast(game, "Lightning Bolt"); break;
        }
        Assert.True(CanCast(game, it));
    }

    [Fact]
    public void A_whole_hand_of_no_cards_is_still_discarded()
    {
        var game = Start();
        var (slate, subira, lion, courier) = (Put(game, "Slate of Ancestry"), Put(game, "Subira, Tulzidi Caravanner"), Put(game, "Diamond Lion"), Put(game, "Bomat Courier"));
        Assert.True(Offered(game, slate, "{4}") && Offered(game, subira, "{1}{R}", "discard") && Offered(game, lion) && Offered(game, courier, "{R}"));
        Assert.True(Offered(game, Put(game, "Lion's Eye Diamond")));
    }

    [Fact]
    public void Mannichi_the_Fevered_Dream_switches_a_creature_strengthened_later()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Mannichi, the Fevered Dream");
        var foe = Foe(game, 1, 4);
        Pay(game, it, "{1}{R}");
        Assert.Equal("4/1", PT(game, foe));
        Cast(game, "Brute Strength");
        Assert.Equal("5/4", PT(game, foe));
        Next(game, P1);
        Assert.Equal("1/4", PT(game, foe));
    }

    [Theory]
    [InlineData("Lightning Bolt", 20)]
    [InlineData("Shock", 18)]
    public void Jesters_Scepter_counters_only_a_spell_of_the_name(string spell, int life)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        for (var i = 0; i < 5; i++) Top(game, "Lightning Bolt", P1);
        var it = Cast(game, "Jester's Scepter");
        Assert.Equal(5, game.P1().Exile.Count);
        Cast(game, spell, P1, settle: false);
        Pay(game, it, "{2}{T}");
        Assert.Equal((life, 4), (Life(game), game.P1().Exile.Count));
    }
}
