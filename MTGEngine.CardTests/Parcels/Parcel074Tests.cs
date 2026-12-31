namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 074: triggers that put counters on something or take them off, and triggers that make a player sacrifice.</summary>
public sealed class Parcel074Tests : CardPlay
{
    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static CardDefinition Kind(string kind) => kind switch
    {
        "artifact" => Thing("Widget", "{2}", "Artifact"),
        "artifact creature" => Thing("Golem", "{2}", "Artifact", "Creature"),
        "enchantment" => Thing("Aurora", "{2}", "Enchantment"),
        "land" => Named("Mountain"),
        "token" => Creature("Token", 1, 1) with { IsToken = true },
        "legend" => Creature("Legend") with { Supertypes = ["Legendary"] },
        "Deathtouch" or "Infect" or "Flying" or "Trample" or "Menace" or "Lifelink" or "Vigilance" => Creature(kind + " One") with { Keywords = [kind] },
        _ => Creature(kind + " One", type: kind),
    };

    static ObjectId[] Lands(Game game, int count, PlayerId? of = null, string name = "Swamp") => [.. Enumerable.Range(0, count).Select(_ => Put(game, Named(name), of ?? P0))];

    static int Minus(Game game, ObjectId id) => Counters(game, id, "-1/-1");

    static int Of(Game game, PlayerId who, string kind) => game.State.Player(who).CountersOf(kind);

    static string Poison(Game game) => $"{Of(game, P0, "poison")}:{Of(game, P1, "poison")}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static void Gain(Game game, PlayerId who, int amount)
    {
        game.ChangeLife(who, amount, "test");
        Settle(game);
    }

    static void Discard(Game game, PlayerId who)
    {
        game.Discard(who, Put(game, Bear, who, Zone.Hand));
        Settle(game);
    }

    /// <summary>Cycles a card from the hand for exactly its cost.</summary>
    static ObjectId Cycle(Game game, string name, string mana, PlayerId? by = null)
    {
        var card = Put(game, name, by ?? P0, Zone.Hand);
        Pay(game, card, mana, by: by);
        Assert.Equal(Zone.Graveyard, In(game, card));
        return card;
    }

    /// <summary>Casts a card with just this mana in the pool, whatever part of it is for {X}.</summary>
    static ObjectId Spend(Game game, string name, string mana, int alternative = -1, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        var card = Put(game, name, who, Zone.Hand);
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == alternative), who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle)
            Settle(game);
        game.Emit(new SummoningSicknessCleared(who));
        return card;
    }

    /// <summary>Casts a card face down for {3}, and turns it up for its cost.</summary>
    static ObjectId Hidden3(Game game, string name)
    {
        var card = Spend(game, name, "{3}", -3);
        Assert.Equal((true, "2/2"), (game.State.Object(card).FaceDown, PT(game, card)));
        return card;
    }

    static bool CanTurnUp(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
    }

    static void TurnUp(Game game, ObjectId card, string mana)
    {
        foreach (var less in TooLittle(mana))
            Assert.False(CanTurnUp(game, card, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, card, mana));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == card), P0);
        Settle(game);
        Assert.False(game.State.Object(card).FaceDown);
    }

    /// <summary>The untap step of a new turn of <paramref name="player"/>.</summary>
    static void Untaps(Game game, PlayerId player)
    {
        Next(game, player, Step.Untap);
        Combat(game, Step.Untap, []);
    }

    static void Tap(Game game, ObjectId id)
    {
        game.Tap(id);
        Settle(game);
    }

    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        return string.Join(",", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    // ---- -1/-1 counters ----

    [Theory]
    [InlineData("discard", 1)]
    [InlineData("cycle", 1)]
    [InlineData("their discard", 0)]
    public void Archfiend_of_Ifnir_withers_their_creatures(string how, int counters)
    {
        var game = Start();
        var it = Play(game, "Archfiend of Ifnir", "{3}{B}{B}");
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, 3, 3));
        if (how == "cycle")
            Cycle(game, "Splendor Mare", "{1}{W}");
        else
            Discard(game, how == "discard" ? P0 : P1);
        Assert.Equal((counters, counters, 0, 0, true), (Minus(game, foe), Minus(game, other), Minus(game, mine), Minus(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Archfiend_of_Ifnir_is_cycled_itself()
    {
        var game = Start();
        var foe = Foe(game);
        Cycle(game, "Archfiend of Ifnir", "{2}");
        Assert.Equal((1, 0), (Hand(game), Minus(game, foe)));
    }

    [Fact]
    public void Soul_Snuffers_shrinks_every_creature()
    {
        var game = Start();
        var (mine, foe, small, thing) = (Mine(game, 3, 3), Foe(game), Foe(game, 1, 1), Put(game, Kind("artifact"), P1));
        var it = Play(game, "Soul Snuffers", "{2}{B}{B}");
        Assert.Equal(("2/2", "1/1", "2/2", 1, 0, Zone.Graveyard), (PT(game, mine), PT(game, foe), PT(game, it), Minus(game, it), Minus(game, thing), In(game, small)));
    }

    [Fact]
    public void Harbinger_of_Night_shrinks_every_creature_in_your_upkeep()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 3, 3));
        var it = Play(game, "Harbinger of Night", "{2}{B}{B}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal((0, 0, 0), (Minus(game, mine), Minus(game, foe), Minus(game, it)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("1/1", "2/2", "1/2", 1), (PT(game, mine), PT(game, foe), PT(game, it), Minus(game, it)));
    }

    [Fact]
    public void Unstable_Mutation_wears_off_in_the_upkeeps_of_the_creature_s_controller()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Unstable Mutation", "{U}");
        Assert.Equal("5/5", PT(game, foe));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("4/4", 1), (PT(game, foe), Minus(game, foe)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Minus(game, foe));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("3/3", 2), (PT(game, foe), Minus(game, foe)));
    }

    [Fact]
    public void Biting_Tether_takes_a_creature_and_wears_it_down()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Biting Tether", "{4}{U}");
        Assert.Equal(P0, game.State.Object(foe).Controller);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Minus(game, foe));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, "1/1"), (Minus(game, foe), PT(game, foe)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Graveyard,Graveyard", Zones(game, foe, it));
        Assert.Contains(foe, game.P1().Graveyard);
    }

    [Fact]
    public void Lockjaw_Snapper_adds_a_counter_where_there_is_one()
    {
        var game = Start();
        var it = Play(game, "Lockjaw Snapper", "{4}");
        var (foe, clean, mine) = (Foe(game, 3, 6), Foe(game), Mine(game, 4, 4));
        Count(game, mine, "-1/-1", 1);
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, 3, 0, 2, 0), (In(game, it), Minus(game, foe), Minus(game, clean), Minus(game, mine), Damage(game, foe)));
    }

    [Theory]
    [InlineData("spell", "4/4", 1)]
    [InlineData("their ability", "4/4", 1)]
    [InlineData("another", "5/5", 0)]
    public void Segmented_Wurm_shrinks_when_targeted(string what, string pt, int counters)
    {
        var game = Start(new Do(what == "another" ? "Mine" : "Segmented Wurm"), new Do("Segmented Wurm"));
        var it = Play(game, "Segmented Wurm", "{3}{R}{G}");
        Mine(game);
        if (what == "their ability")
            Pay(game, Put(game, "Prodigal Sorcerer", P1), "{T}", by: P1);
        else
            Cast(game, "Giant Growth");
        Next(game, P1);
        Assert.Equal((pt, counters), (PT(game, it), Minus(game, it)));
    }

    [Fact]
    public void Dusk_Urchins_shrinks_as_it_attacks_or_blocks_and_draws_when_it_dies()
    {
        var game = Start();
        var it = Play(game, "Dusk Urchins", "{2}{B}");
        Fight(game, [it]);
        Assert.Equal((1, 17), (Minus(game, it), Life(game, P1)));
        Next(game, P1);
        game.Emit(new Untapped(it));
        var foe = Foe(game, 0, 5);
        Fight(game, [foe], (it, foe));
        Assert.Equal((2, 2), (Minus(game, it), Damage(game, foe)));
        Dies(game, it);
        Assert.Equal("2:0", Hands(game));
    }

    [Theory]
    [InlineData(false, 16, 0)]
    [InlineData(true, 17, 1)]
    public void Ammit_Eternal_shrinks_by_their_spells_until_it_hits(bool blocked, int life, int counters)
    {
        var game = Start();
        var it = Play(game, "Ammit Eternal", "{2}{B}");
        Cast(game, "Opt");
        Assert.Equal(0, Minus(game, it));
        Cast(game, "Opt", P1);
        Assert.Equal((1, "4/4"), (Minus(game, it), PT(game, it)));
        var foe = Foe(game, 1, 1);
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((life, counters), (Life(game, P1), Minus(game, it)));
    }

    // ---- Counters on what triggers ----

    [Fact]
    public void Five_Alarm_Fire_counts_each_creature_s_combat_damage()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Five-Alarm Fire", "{1}{R}{R}");
        var (big, small, foe) = (Put(game, Creature("Big", 5, 5) with { Keywords = ["Trample"] }, P0), Mine(game), Foe(game, 1, 1));
        Fight(game, [big, small], (foe, big));
        Assert.Equal((2, 14), (Counters(game, it, "blaze"), Life(game, P1)));
        Hit(game, small, P1, 1, combat: false);
        Assert.Equal(2, Counters(game, it, "blaze"));
        Next(game, P1);
        Fight(game, [Foe(game)]);
        Count(game, it, "blaze", 2);
        Assert.False(Offered(game, it));
        Count(game, it, "blaze", 2);
        Pay(game, it);
        Assert.Equal((1, 8, 18), (Counters(game, it, "blaze"), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Shay_Cormac_takes_their_protections_away_for_the_turn()
    {
        var game = Start(new Do("Waterfall Aerialist"));
        var it = Play(game, "Shay Cormac", "{W}{B}");
        ObjectId Theirs(string name) => Put(game, name, P1);
        var (myr, knight, scout, swallower, aerialist) = (Theirs("Darksteel Myr"), Theirs("White Knight"), Theirs("Gladecover Scout"), Theirs("Simic Sky Swallower"), Theirs("Waterfall Aerialist"));
        var mine = Put(game, "Gladecover Scout");
        bool[] Kept() => [Has(game, myr, "Indestructible"), Has(game, knight, "Protection"), Has(game, scout, "Hexproof"), Has(game, swallower, "Shroud"), Has(game, aerialist, "Ward")];
        Assert.Equal([true, true, true, true, true], Kept());
        Pay(game, it, "{1}");
        Assert.Equal([false, false, false, false, false], Kept());
        Assert.True(Has(game, mine, "Hexproof") && Has(game, aerialist, "Flying") && Has(game, Theirs("Gladecover Scout"), "Hexproof"));
        Spend(game, "Murder", "{1}{B}{B}");
        Assert.Equal(Zone.Graveyard, In(game, aerialist));
        Next(game, P1);
        Assert.Equal([true, true, true, true], Kept()[..4]);
    }

    [Theory]
    [InlineData("White Knight", true)]
    [InlineData("Simic Sky Swallower", true)]
    [InlineData("White Knight", false)]
    [InlineData("Simic Sky Swallower", false)]
    public void Shay_Cormac_opens_them_to_your_black_spells(string foe, bool used)
    {
        var game = Start(new Do(foe));
        var it = Put(game, "Shay Cormac");
        var target = Put(game, foe, P1);
        if (used)
            Pay(game, it, "{1}");
        Assert.Equal(used, CanCast(game, Put(game, "Doom Blade", P0, Zone.Hand)));
        if (used)
            Cast(game, "Doom Blade");
        Assert.Equal(used ? Zone.Graveyard : Zone.Battlefield, In(game, target));
    }

    [Theory]
    [InlineData("Foe", 0, "3/3", 0)]
    [InlineData("Foe", 1, "1/1", 0)]
    [InlineData("Mine", 0, "1/1", 0)]
    public void Shay_Cormac_grows_by_the_bounties(string target, int caster, string pt, int left)
    {
        var game = Start(new Do(target), new Do(target));
        var it = Play(game, "Shay Cormac", "{W}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, "Giant Growth", caster == 0 ? P0 : P1);
        Assert.Equal((target == "Foe" && caster == 0 ? 1 : 0, 0), (Counters(game, foe, "bounty"), Counters(game, mine, "bounty")));
        Dies(game, target == "Foe" ? foe : mine);
        Assert.Equal((pt, left), (PT(game, it), Hand(game)));
    }

    /// <summary>Uses a mana ability that isn't just "tap for one", and tells what came into the pool.</summary>
    static int Makes(Game game, ObjectId source, string text = "add")
    {
        game.TapsForManaByHand = [P0];
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        LegalAction action = actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        action ??= actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && x.Color is null);
        if (action is null)
            return -1;
        game.Take(action, P0);
        game.TapsForManaByHand = [];
        Settle(game);
        return game.P0().Pool.Total + game.P0().RestrictedList.Count;
    }

    [Fact]
    public void Shrine_of_Boundless_Growth_grows_by_upkeeps_and_green_spells()
    {
        var game = Start();
        var it = Play(game, "Shrine of Boundless Growth", "{3}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "charge"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "charge"));
        Begin(game, Step.Main1);
        Cast(game, Creature("Green"));
        Assert.Equal(2, Counters(game, it, "charge"));
        Cast(game, Creature("Red", cost: "{R}"));
        Cast(game, "Giant Growth", P1);
        Assert.Equal(2, Counters(game, it, "charge"));
        Cast(game, "Giant Growth");
        Assert.Equal(3, Makes(game, it));
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), game.P0().Pool.Total));
    }

    [Fact]
    public void Talon_of_Pain_stores_their_pain_and_gives_it_back()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Talon of Pain", "{4}");
        var (mine, foe) = (Mine(game), Foe(game));
        Hit(game, mine, P1, 3);
        Assert.Equal(1, Counters(game, it, "charge"));
        Hit(game, mine, P0, 1);
        Hit(game, foe, P1, 1);
        Hit(game, mine, foe, 1);
        Assert.Equal(1, Counters(game, it, "charge"));
        Cast(game, "Shock");
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal((3, 13), (Counters(game, it, "charge"), Life(game, P1)));
        Pay(game, it, "{2}{T}", x: true);
        Assert.Equal((1, 11), (Counters(game, it, "charge"), Life(game, P1)));
    }

    [Theory]
    [InlineData("Gardenize", "{1}{G}{G}", 2, Color.Green)]
    [InlineData("Black Market", "{3}{B}{B}", 3, Color.Black)]
    public void Gardenize_and_Black_Market_turn_the_dead_into_mana(string name, string cost, int counters, Color color)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Dies(game, Mine(game));
        Dies(game, Put(game, Kind("token"), P0));
        Dies(game, Foe(game));
        Dies(game, Put(game, Kind("artifact"), P0));
        Assert.Equal(counters, Counters(game, it, "charge"));
        Next(game, P1);
        Assert.Equal((0, 0), (game.P0().Pool.Total, game.P1().Pool.Total));
        Next(game, P0);
        Assert.Equal((counters, counters, counters), (game.P0().Pool.Of(color), game.P0().Pool.Total, Counters(game, it, "charge")));
        Pool(game, "");
        Begin(game, Step.Main2);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Mace_of_the_Valiant_grows_with_your_army()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Mace of the Valiant", "{2}{W}");
        var mine = Cast(game, Creature("Mine"));
        Assert.Equal(1, Counters(game, it, "charge"));
        Put(game, Kind("token"), P0);
        Put(game, Kind("artifact"), P0);
        Foe(game);
        Settle(game);
        Assert.Equal((2, "2/2"), (Counters(game, it, "charge"), PT(game, mine)));
        Pay(game, it, "{3}");
        Assert.Equal(("4/4", true), (PT(game, mine), Has(game, mine, "Vigilance")));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [mine]);
        Assert.Equal((16, false), (Life(game, P1), Tapped(game, mine)));
    }

    [Fact]
    public void Serum_Tank_fills_with_artifacts()
    {
        var game = Start();
        var it = Play(game, "Serum Tank", "{3}");
        Assert.Equal(1, Counters(game, it, "charge"));
        Put(game, Kind("artifact"), P1);
        Settle(game);
        Mine(game);
        Settle(game);
        Assert.Equal(2, Counters(game, it, "charge"));
        Pay(game, it, "{3}{T}");
        Assert.Equal((1, 1), (Counters(game, it, "charge"), Hand(game)));
        Count(game, it, "charge", -1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{3}"));
    }

    [Fact]
    public void Excalibur_II_grows_each_time_you_gain_life()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Excalibur II", "{1}");
        var mine = Mine(game);
        Gain(game, P0, 3);
        Gain(game, P1, 3);
        Assert.Equal(1, Counters(game, it, "charge"));
        Gain(game, P0, 1);
        Pay(game, it, "{3}");
        Assert.Equal((2, "4/4"), (Counters(game, it, "charge"), PT(game, mine)));
    }

    [Fact]
    public void Chimeric_Egg_hatches_after_three_of_their_spells()
    {
        var game = Start();
        var it = Play(game, "Chimeric Egg", "{3}");
        Cast(game, "Opt");
        Next(game, P1);
        Cast(game, Kind("artifact"), P1);
        Cast(game, Kind("artifact creature"), P1);
        Assert.Equal(0, Counters(game, it, "charge"));
        Cast(game, "Opt", P1);
        Cast(game, Bear, P1);
        Assert.Equal((2, false), (Counters(game, it, "charge"), Offered(game, it)));
        Cast(game, "Opt", P1);
        Pay(game, it);
        Assert.Equal((0, "6/6 Colorless Artifact Creature Construct", true), (Counters(game, it, "charge"), Looks(game, it), Has(game, it, "Trample")));
        Next(game, P0);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Fact]
    public void Elementalist_s_Palette_makes_mana_for_x()
    {
        var game = Start(new Do("P1", number: 1));
        var it = Play(game, "Elementalist's Palette", "{3}");
        Cast(game, "Opt");
        Assert.Equal(0, Counters(game, it, "charge"));
        Cast(game, "Blaze");
        Assert.Equal(2, Counters(game, it, "charge"));
        Cast(game, "Walking Ballista");
        Assert.Equal((4, "BGRUW"), (Counters(game, it, "charge"), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("Walking Ballista", "2/2")]
    [InlineData("Helix Pinnacle", "4")]
    [InlineData("Test Golem", "no")]
    public void Elementalist_s_Palette_pays_for_x_alone(string what, string then)
    {
        var game = Start();
        var it = Put(game, "Elementalist's Palette");
        Count(game, it, "charge", 4);
        var (golem, ballista, pinnacle) = (Put(game, Thing("Test Golem", "{2}", "Artifact", "Creature"), P0, Zone.Hand), Put(game, "Walking Ballista", P0, Zone.Hand), Put(game, "Helix Pinnacle"));
        game.Emit(new PriorityGiven(P0));
        LegalAction use = what == "Helix Pinnacle" ? Abilities(game, pinnacle).First() : game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == (what == "Test Golem" ? golem : ballista));
        if (use is not null)
            game.Take(use, P0);
        Settle(game);
        Assert.Equal(then, use is null ? "no" : what == "Helix Pinnacle" ? $"{Counters(game, pinnacle, "tower")}" : PT(game, ballista));
        Assert.Equal((use is not null, 0), (Tapped(game, it), game.P0().Pool.Total + game.P0().RestrictedList.Count));
    }

    [Fact]
    public void Door_of_Destinies_strengthens_the_chosen_type()
    {
        var game = Start(new Do(says: "Goblin"));
        var it = Play(game, "Door of Destinies", "{4}");
        var (goblin, bear, foe) = (Mine(game, type: "Goblin"), Mine(game), Foe(game, type: "Goblin"));
        Settle(game);
        Assert.Equal("2/2", PT(game, goblin));
        Cast(game, Creature("Cast", type: "Goblin"));
        Cast(game, Creature("Cast"));
        Assert.Equal((1, "3/3", "2/2", "2/2"), (Counters(game, it, "charge"), PT(game, goblin), PT(game, bear), PT(game, foe)));
        Next(game, P1);
        Cast(game, Creature("Cast", type: "Goblin"), P1);
        Assert.Equal(1, Counters(game, it, "charge"));
    }

    [Fact]
    public void Vraska_Joins_Up_gives_deathtouch_and_draws_for_legends()
    {
        var game = Start();
        var (mine, legend, foe) = (Mine(game), Put(game, Kind("legend"), P0), Foe(game));
        Play(game, "Vraska Joins Up", "{B}{G}");
        Assert.Equal((1, 1, 0), (Counters(game, mine, "deathtouch"), Counters(game, legend, "deathtouch"), Counters(game, foe, "deathtouch")));
        Assert.True(Has(game, mine, "Deathtouch") && !Has(game, Mine(game), "Deathtouch"));
        Fight(game, [mine]);
        Assert.Equal(0, Hand(game));
        Fight(game, [legend]);
        Assert.Equal("1:0", Hands(game));
    }

    [Theory]
    [InlineData("Void Beckoner", "{6}{B}{B}", "{2}{B}", "deathtouch", "Deathtouch", "8/8 Deathtouch")]
    [InlineData("Sanctuary Smasher", "{4}{R}{R}", "{2}{R}", "first strike", "FirstStrike", "6/4 FirstStrike")]
    [InlineData("Avian Oddity", "{3}{U}", "{2}{U}", "flying", "Flying", "2/4 Flying")]
    [InlineData("Splendor Mare", "{2}{W}", "{1}{W}", "lifelink", "Lifelink", "3/3 Lifelink")]
    [InlineData("Titanoth Rex", "{7}{G}{G}", "{1}{G}", "trample", "Trample", "11/11 Trample")]
    public void Cycling_the_beasts_of_Ikoria_puts_a_keyword_counter(string name, string cost, string cycling, string counter, string keyword, string looks)
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, name, cost);
        Assert.Equal(looks, $"{PT(game, it)} {string.Join(" ", Now(game, it).Keywords.Where(x => x != "Cycling"))}");
        Assert.False(Has(game, mine, keyword));
        Cycle(game, name, cycling);
        Assert.Equal((1, 0, 1), (Counters(game, mine, counter), Counters(game, foe, counter), Hand(game)));
        Next(game, P1);
        Assert.True(Has(game, mine, keyword));
    }

    [Fact]
    public void Avenging_Huntbonder_arms_another_attacker()
    {
        var game = Start(new Do("Avenging Huntbonder|Home|Mine"));
        var it = Play(game, "Avenging Huntbonder", "{3}{W}{W}");
        var (mine, home) = (Mine(game), Mine(game, name: "Home"));
        Fight(game, [it, mine]);
        Assert.Equal((1, 0, 0, 20 - 6 - 4, true), (Counters(game, mine, "double strike"), Counters(game, home, "double strike"), Counters(game, it, "double strike"), Life(game, P1), Has(game, it, "DoubleStrike")));
    }

    // ---- Counters on players and more counters on what triggers ----

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Foe", 0)]
    public void Aang_Airbending_Master_airbends_and_learns_from_those_who_leave(string target, int experience)
    {
        var game = Start(new Do("Aang, Airbending Master|" + target));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Aang, Airbending Master", "{4}{W}");
        var gone = target == "Mine" ? mine : foe;
        Assert.Equal((Zone.Exile, experience), (In(game, gone), Of(game, P0, "experience")));
        Next(game, target == "Mine" ? P0 : P1);
        var owner = game.State.ActivePlayer;
        bool Offers(string mana, PlayerId who)
        {
            Pool(game, mana, who);
            game.Emit(new PriorityGiven(who));
            return game.LegalActions(who).OfType<CastSpell>().Any(x => x.Card == gone);
        }
        Assert.Equal((false, true, false), (Offers("{1}", owner), Offers("{2}", owner), Offers("{2}", owner == P0 ? P1 : P0)));
        Pool(game, "{2}", owner);
        game.Emit(new PriorityGiven(owner));
        game.Take(game.LegalActions(owner).OfType<CastSpell>().First(x => x.Card == gone), owner);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, gone), game.State.Player(owner).Pool.Total));
    }

    [Fact]
    public void Aang_Airbending_Master_counts_departures_and_not_deaths()
    {
        var game = Start();
        Enter(game, "Aang, Airbending Master");
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Assert.Equal(0, Of(game, P0, "experience"));
        Mine(game);
        Mine(game);
        Cast(game, "Evacuation");
        Assert.Equal((1, 0), (Of(game, P0, "experience"), Of(game, P1, "experience")));
        Enter(game, "Aang, Airbending Master");
        game.Emit(new PlayerCountersChanged(P0, "experience", 1));
        Next(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(["1/1 White Creature Ally", "1/1 White Creature Ally"], Tokens(game).Select(x => Looks(game, x.Id)));
    }

    [Fact]
    public void Kalemne_learns_from_great_creature_spells()
    {
        var game = Start();
        var it = Play(game, "Kalemne, Disciple of Iroas", "{2}{R}{W}");
        Assert.True(Has(game, it, "DoubleStrike") && Has(game, it, "Vigilance"));
        Cast(game, Creature("Four", cost: "{3}{G}"));
        Cast(game, Thing("Five", "{5}", "Artifact"));
        Assert.Equal((0, "3/3"), (Of(game, P0, "experience"), PT(game, it)));
        Cast(game, Creature("Five", cost: "{4}{G}"));
        Cast(game, Creature("Six", cost: "{5}{G}"));
        Next(game, P1);
        Cast(game, Creature("Six", cost: "{5}{G}"), P1);
        Assert.Equal((2, 0, "5/5"), (Of(game, P0, "experience"), Of(game, P1, "experience"), PT(game, it)));
    }

    [Fact]
    public void Soulcatchers_Aerie_honours_the_birds_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Soulcatchers' Aerie", "{1}{W}");
        var (bird, theirs, bear, lent) = (Mine(game, type: "Bird"), Foe(game, type: "Bird"), Mine(game), Mine(game, type: "Bird"));
        game.Emit(new ControlChanged(lent, P1));
        Dies(game, Foe(game, type: "Bird"));
        Dies(game, Mine(game));
        game.Discard(P0, Put(game, Kind("Bird"), P0, Zone.Hand));
        Settle(game);
        Assert.Equal((0, "2/2"), (Counters(game, it, "feather"), PT(game, bird)));
        Dies(game, lent);
        Assert.Equal((1, "3/3", "3/3", "2/2"), (Counters(game, it, "feather"), PT(game, bird), PT(game, theirs), PT(game, bear)));
    }

    [Theory]
    [InlineData("Wingspan Mentor", "{2}{U}", "1/3", "{2}{U}{T}", "flying")]
    [InlineData("Duskfang Mentor", "{2}{B}", "1/3", "{1}{B}{T}", "lifelink")]
    [InlineData("Frillscare Mentor", "{2}{R}", "3/2", "{2}{R}{T}", "menace")]
    [InlineData("Hornbash Mentor", "{2}{G}", "3/3", "{2}{G}{T}", "trample")]
    [InlineData("Keensight Mentor", "{2}{W}", "1/4", "{1}{W}{T}", "vigilance")]
    public void The_mentors_of_Ikoria_teach_and_strengthen(string name, string cost, string pt, string use, string keyword)
    {
        var game = Start(new Do($"Foe|Fellow|{name}|Mine"));
        var word = char.ToUpper(keyword[0]) + keyword[1..];
        var (mine, fellow, foe, plain, able) = (Mine(game), Mine(game, name: "Fellow", type: "Human"), Foe(game), Mine(game, name: "Plain"), Put(game, Kind(word), P1));
        var it = Play(game, name, cost);
        Assert.Equal((pt, 1, 0, 0, 0, true), (PT(game, it), Counters(game, mine, keyword), Counters(game, fellow, keyword), Counters(game, foe, keyword), Counters(game, it, keyword), Has(game, mine, word)));
        Pay(game, it, use);
        Assert.Equal(("3/3", 1), (PT(game, mine), Counters(game, mine)));
        Assert.All(new[] { fellow, foe, plain, able, it }, x => Assert.Equal(0, Counters(game, x)));
    }

    [Fact]
    public void Dragon_s_Hoard_draws_from_its_gold()
    {
        var game = Start();
        var it = Play(game, "Dragon's Hoard", "{3}");
        Mine(game);
        Put(game, Kind("Dragon"), P1);
        Settle(game);
        Assert.Equal((0, false), (Counters(game, it, "gold"), Offered(game, it, "", "draw")));
        Put(game, Kind("Dragon"), P0);
        Settle(game);
        Assert.Equal((1, "BGRUW"), (Counters(game, it, "gold"), TapsFor(game, it)));
        Pay(game, it, "{T}", "draw");
        Assert.Equal((0, "1:0"), (Counters(game, it, "gold"), Hands(game)));
    }

    [Theory]
    [InlineData("{1}{R}")]
    [InlineData("{1}{W}")]
    public void Dwalin_hones_your_equipment(string mana)
    {
        var game = Start(new Do("Dwalin, Weaponmaster"));
        var (axe, theirs, rock) = (Put(game, "Bonesplitter"), Put(game, "Bonesplitter", P1), Put(game, Kind("artifact"), P0));
        var it = Play(game, "Dwalin, Weaponmaster", mana);
        Assert.Equal((1, 0, 0, "2/1", true), (Counters(game, axe, "hone"), Counters(game, theirs, "hone"), Counters(game, rock, "hone"), PT(game, it), Has(game, it, "FirstStrike")));
        Pay(game, axe, "{1}");
        Assert.Equal("5/1", PT(game, it));
        Fight(game, [it]);
        Assert.Equal((2, 0, 14), (Counters(game, axe, "hone"), Counters(game, theirs, "hone"), Life(game, P1)));
        game.MoveToZone(axe, Zone.Hand);
        Settle(game);
        Assert.Equal("2/1", PT(game, it));
    }

    [Fact]
    public void Keldon_Warcaller_moves_a_saga_on()
    {
        var game = Start(new Do("Theirs|Ours|History of Benalia"));
        var it = Play(game, "Keldon Warcaller", "{1}{R}");
        var saga = Cast(game, "History of Benalia");
        Assert.Equal((1, 1), (Counters(game, saga, "lore"), Tokens(game).Count));
        Fight(game, [it]);
        Assert.Equal((2, 2, 18), (Counters(game, saga, "lore"), Tokens(game).Count, Life(game, P1)));
    }

    [Fact]
    public void Keldon_Warcaller_leaves_their_sagas_alone()
    {
        var game = Start();
        var it = Put(game, "Keldon Warcaller");
        var saga = Enter(game, "History of Benalia", P1);
        var before = Counters(game, saga, "lore");
        Fight(game, [it]);
        Assert.Equal((before, 18), (Counters(game, saga, "lore"), Life(game, P1)));
    }

    [Theory]
    [InlineData("Way of the Necromancer", "{1}{B}", 2, "my death", 1)]
    [InlineData("Way of the Necromancer", "{1}{B}", 2, "their death", 0)]
    [InlineData("Way of the Necromancer", "{1}{B}", 2, "my life", 0)]
    [InlineData("Way of the Mentor", "{2}{W}", 5, "my life", 1)]
    [InlineData("Way of the Mentor", "{2}{W}", 5, "their life", 0)]
    public void The_ways_empower_jace_and_every_planeswalker(string name, string mana, int loyalty, string what, int more)
    {
        var game = Start();
        var (ajani, theirs) = (Enter(game, "Ajani Goldmane"), Enter(game, "Ajani Goldmane", P1));
        var before = Counters(game, ajani, "loyalty");
        Play(game, name, mana);
        var jace = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Blue Planeswalker Jace", loyalty, before), (Looks(game, jace), Counters(game, jace, "loyalty"), Counters(game, ajani, "loyalty")));
        if (what.EndsWith("death"))
            Dies(game, what == "my death" ? Mine(game) : Foe(game));
        else
            Gain(game, what == "my life" ? P0 : P1, 3);
        Assert.Equal((loyalty + more, before + more, before), (Counters(game, jace, "loyalty"), Counters(game, ajani, "loyalty"), Counters(game, theirs, "loyalty")));
    }

    [Fact]
    public void Way_of_the_Mentor_empowers_the_jace_there_is()
    {
        var game = Start();
        Cast(game, "Way of the Necromancer");
        Play(game, "Way of the Mentor", "{2}{W}");
        var jace = Assert.Single(Tokens(game)).Id;
        Assert.Equal(7, Counters(game, jace, "loyalty"));
        Use(game, jace, "draw");
        Assert.Equal((4, 1), (Counters(game, jace, "loyalty"), Hand(game)));
        Next(game, P0);
        var before = Library(game);
        Use(game, jace, "surveil");
        Assert.Equal((3, before), (Counters(game, jace, "loyalty"), Library(game) + game.P0().Graveyard.Count));
        Assert.Contains(game.Log, x => x is Scryed { Surveil: true });
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("artifact", 1)]
    [InlineData("artifact creature", 1)]
    [InlineData("token", 1)]
    [InlineData("enchantment", 0)]
    [InlineData("theirs", 0)]
    public void Exuberant_Fuseling_is_oiled_by_losses(string what, int more)
    {
        var game = Start();
        var it = Play(game, "Exuberant Fuseling", "{R}");
        Assert.Equal((1, "1/1", true), (Counters(game, it, "oil"), PT(game, it), Has(game, it, "Trample")));
        Dies(game, what == "theirs" ? Foe(game) : Put(game, Kind(what), P0));
        Assert.Equal((1 + more, $"{1 + more}/1"), (Counters(game, it, "oil"), PT(game, it)));
    }

    [Fact]
    public void Diary_of_Dreams_is_cheaper_by_its_pages()
    {
        var game = Start();
        var it = Play(game, "Diary of Dreams", "{2}");
        Cast(game, Bear);
        Cast(game, "Shock", P1);
        Assert.Equal(0, Counters(game, it, "page"));
        Pay(game, it, "{5}{T}");
        Cast(game, "Opt");
        Cast(game, "Divination");
        Assert.Equal((2, 4), (Counters(game, it, "page"), Hand(game)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{T}");
        Count(game, it, "page", 4);
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Equal((6, 6), (Counters(game, it, "page"), Hand(game)));
    }

    [Fact]
    public void Palliation_Accord_shields_you_by_their_tapping()
    {
        var game = Start();
        var it = Play(game, "Palliation Accord", "{3}{W}{U}");
        Assert.False(Offered(game, it));
        Tap(game, Mine(game));
        Tap(game, Put(game, Kind("artifact"), P1));
        Assert.Equal(0, Counters(game, it, "palliation"));
        var (foe, other) = (Foe(game), Foe(game));
        Tap(game, foe);
        Tap(game, other);
        Tap(game, Foe(game));
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(1, Counters(game, it, "palliation"));
        Hit(game, foe, P0, 1);
        Assert.Equal(20, Life(game));
        Hit(game, foe, P0, 3);
        Assert.Equal(18, Life(game));
        Pay(game, it);
        Next(game, P1);
        Hit(game, foe, P0, 1);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Withering_Hex_spreads_with_every_cycling()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 4);
        var it = Play(game, "Withering Hex", "{B}");
        Discard(game, P0);
        Assert.Equal((0, "4/4"), (Counters(game, it, "plague"), PT(game, foe)));
        Cycle(game, "Archfiend of Ifnir", "{2}");
        Cycle(game, "Archfiend of Ifnir", "{2}", P1);
        Assert.Equal((2, "2/2"), (Counters(game, it, "plague"), PT(game, foe)));
    }

    // ---- Poison and rad ----

    [Theory]
    [InlineData(1, "0:1")]
    [InlineData(0, "1:0")]
    public void Relic_Putrescence_poisons_whoever_controls_the_artifact(int whose, string poison)
    {
        var game = Start(new Do("Widget"));
        var widget = Put(game, Kind("artifact"), new PlayerId(whose));
        game.Tap(widget);
        Play(game, "Relic Putrescence", "{2}{B}");
        Tap(game, Mine(game));
        Assert.Equal("0:0", Poison(game));
        game.Untap(widget);
        Tap(game, widget);
        Assert.Equal(poison, Poison(game));
    }

    [Fact]
    public void Noxious_Assault_poisons_for_each_blocker()
    {
        var game = Start();
        var (mine, second, foe, other) = (Mine(game), Mine(game), Foe(game, 1, 9), Foe(game, 1, 9));
        Play(game, "Noxious Assault", "{3}{G}{G}");
        Assert.Equal(("4/4", "4/4", "1/9"), (PT(game, mine), PT(game, second), PT(game, foe)));
        Fight(game, [mine, second], (foe, mine), (other, mine));
        Assert.Equal(("0:2", 16), (Poison(game), Life(game, P1)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        game.Emit(new Untapped(mine));
        Fight(game, [foe], (mine, foe));
        Assert.Equal("0:2", Poison(game));
    }

    [Fact]
    public void Noxious_Assault_poisons_whoever_blocks()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, "Noxious Assault");
        game.Emit(new TurnBegan(game.State.Turn, P1));
        Fight(game, [foe], (mine, foe));
        Assert.Equal("1:0", Poison(game));
    }

    [Fact]
    public void Reaper_of_Sheoldred_poisons_who_hurts_it()
    {
        var game = Start();
        var it = Play(game, "Reaper of Sheoldred", "{4}{B}");
        var (mine, foe) = (Mine(game), Foe(game, 3, 3));
        Fight(game, [it], (foe, it));
        Assert.Equal(("0:1", 2, 3), (Poison(game), Minus(game, foe), Damage(game, it)));
        Hit(game, mine, it, 1);
        Assert.Equal("1:1", Poison(game));
        Hit(game, mine, foe, 0);
        Hit(game, foe, mine, 1);
        Assert.Equal("1:1", Poison(game));
    }

    [Fact]
    public void Persuasive_Interrogators_make_clues_poisonous()
    {
        var game = Start();
        Play(game, "Persuasive Interrogators", "{4}{B}{B}");
        var clue = Assert.Single(Tokens(game));
        Assert.Contains("Clue", clue.Card.Subtypes);
        game.Sacrifice(P0, Put(game, Kind("artifact"), P0));
        Settle(game);
        Assert.Equal("0:0", Poison(game));
        Pay(game, clue.Id, "{2}");
        Assert.Equal(("0:2", "1:0"), (Poison(game), Hands(game)));
    }

    [Theory]
    [InlineData("Mine", 0, "0:1")]
    [InlineData("Venerated Rotpriest", 0, "0:1")]
    [InlineData("Mine", 1, "0:1")]
    [InlineData("Foe", 0, "0:0")]
    public void Venerated_Rotpriest_poisons_when_yours_are_targeted(string target, int caster, string poison)
    {
        var game = Start(new Do(target), new Do(target));
        Play(game, "Venerated Rotpriest", "{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, "Giant Growth", new PlayerId(caster));
        Assert.Equal(poison, Poison(game));
        Pay(game, Put(game, "Prodigal Sorcerer"), "{T}");
        Assert.Equal(poison, Poison(game));
    }

    [Fact]
    public void Venerated_Rotpriest_is_toxic_and_triggers_for_each_creature()
    {
        var game = Start(new Do("Mine|Second"));
        var it = Play(game, "Venerated Rotpriest", "{G}");
        Fight(game, [it]);
        Assert.Equal(("0:1", 19), (Poison(game), Life(game, P1)));
        Mine(game);
        Mine(game, name: "Second");
        Cast(game, "Rally the Peasants");
        Assert.Equal("0:1", Poison(game));
        Cast(game, "Coordinated Assault");
        Assert.Equal("0:3", Poison(game));
    }

    [Fact]
    public void Hand_of_the_Praetors_leads_the_infected()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Hand of the Praetors", "{3}{B}");
        var (elf, bear, foe) = (Put(game, "Glistener Elf"), Mine(game), Put(game, "Glistener Elf", P1));
        Assert.Equal(("2/2", "2/2", "1/1", "3/2", "0:0"), (PT(game, elf), PT(game, bear), PT(game, foe), PT(game, it), Poison(game)));
        Cast(game, Bear);
        Assert.Equal("0:0", Poison(game));
        Cast(game, "Glistener Elf");
        Assert.Equal("0:1", Poison(game));
        Fight(game, [it]);
        Assert.Equal(("0:4", 20), (Poison(game), Life(game, P1)));
    }

    [Fact]
    public void Phyrexian_Vatmother_poisons_you_and_them()
    {
        var game = Start();
        var it = Play(game, "Phyrexian Vatmother", "{2}{B}{B}");
        Fight(game, [it]);
        Assert.Equal(("0:4", 20), (Poison(game), Life(game, P1)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("0:4", Poison(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("1:4", Poison(game));
    }

    [Theory]
    [InlineData("Virulent Silencer", "{3}", "self", "0:2")]
    [InlineData("Virulent Silencer", "{3}", "artifact creature", "0:2")]
    [InlineData("Virulent Silencer", "{3}", "Bear", "0:0")]
    [InlineData("Virulent Silencer", "{3}", "token", "0:0")]
    [InlineData("Virulent Silencer", "{3}", "their", "0:0")]
    [InlineData("Fynn, the Fangbearer", "{1}{G}", "self", "0:2")]
    [InlineData("Fynn, the Fangbearer", "{1}{G}", "Deathtouch", "0:2")]
    [InlineData("Fynn, the Fangbearer", "{1}{G}", "Bear", "0:0")]
    public void Virulent_Silencer_and_Fynn_poison_by_combat(string name, string mana, string who, string poison)
    {
        var game = Start();
        var it = Play(game, name, mana);
        if (name[0] == 'F')
            Assert.True(Has(game, it, "Deathtouch"));
        var attacker = who == "self" ? it : who == "token" ? Put(game, Kind("artifact creature") with { IsToken = true }, P0) : Put(game, Kind(who == "their" ? "artifact creature" : who), who == "their" ? P1 : P0);
        if (who == "their")
            Next(game, P1);
        Hit(game, attacker, who == "their" ? P0 : P1, 1, combat: false);
        Assert.Equal("0:0", Poison(game));
        Fight(game, [attacker]);
        Assert.Equal(poison, Poison(game));
    }

    [Fact]
    public void Acquired_Mutation_goads_and_irradiates_whoever_defends()
    {
        var game = Start(new Do("Foe"), new Do());
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Play(game, "Acquired Mutation", "{2}{R}");
        Assert.Equal("4/4", PT(game, foe));
        Next(game, P1);
        Fight(game, []);
        Assert.Equal((2, 0, 16, true, false), (Of(game, P0, "rad"), Of(game, P1, "rad"), Life(game), Tapped(game, foe), Tapped(game, other)));
    }

    [Fact]
    public void Acquired_Mutation_on_your_own_creature_irradiates_them()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Cast(game, "Acquired Mutation");
        Fight(game, [mine]);
        Assert.Equal((0, 2, 16), (Of(game, P0, "rad"), Of(game, P1, "rad"), Life(game, P1)));
    }

    // ---- Shields, spores, stuns, supplies, time ----

    [Fact]
    public void Singer_of_Swift_Rivers_shields_another_and_hurries_merfolk()
    {
        var game = Start(new Do("Foe|Singer of Swift Rivers|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Next(game, P1);
        var merfolk = Put(game, "Merfolk Observer", P0, Zone.Hand);
        Assert.False(CanCast(game, merfolk));
        var it = Play(game, "Singer of Swift Rivers", "{1}{G}{U}");
        Assert.Equal((1, 0, 0), (Counters(game, mine, "shield"), Counters(game, foe, "shield"), Counters(game, it, "shield")));
        Assert.Equal((true, false), (CanCast(game, merfolk), CanCast(game, Put(game, Bear, P0, Zone.Hand))));
        Hit(game, foe, mine, 5);
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, mine), Damage(game, mine), Counters(game, mine, "shield")));
        Hit(game, foe, mine, 5);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Brokers_Veteran_leaves_a_shield_behind()
    {
        var game = Start(new Do("Foe|Mine"), new Do("Mine"));
        var it = Play(game, "Brokers Veteran", "{1}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, it);
        Assert.Equal((1, 0), (Counters(game, mine, "shield"), Counters(game, foe, "shield")));
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Counters(game, mine, "shield")));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Sporesower_Thallid_sows_spores_on_every_fungus()
    {
        var game = Start();
        var it = Play(game, "Sporesower Thallid", "{2}{G}{G}");
        var (fungus, theirs, bear) = (Mine(game, type: "Fungus"), Foe(game, type: "Fungus"), Mine(game));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "spore"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, 1, 0, 0), (Counters(game, it, "spore"), Counters(game, fungus, "spore"), Counters(game, theirs, "spore"), Counters(game, bear, "spore")));
        Count(game, it, "spore", 1);
        Assert.False(Offered(game, it));
        Count(game, it, "spore", 1);
        Pay(game, it);
        Assert.Equal((0, "1/1 Green Creature Saproling"), (Counters(game, it, "spore"), Looks(game, Assert.Single(Tokens(game)).Id)));
    }

    [Theory]
    [InlineData("none", 1)]
    [InlineData("mine", 0)]
    [InlineData("theirs", 1)]
    public void Pugnacious_Hammerskull_is_stunned_when_alone(string dinosaur, int stun)
    {
        var game = Start();
        var it = Play(game, "Pugnacious Hammerskull", "{2}{G}");
        if (dinosaur != "none")
            Put(game, Kind("Dinosaur"), dinosaur == "mine" ? P0 : P1);
        Fight(game, [it]);
        Assert.Equal((stun, 14), (Counters(game, it, "stun"), Life(game, P1)));
        Untaps(game, P0);
        Assert.Equal((stun == 1, 0), (Tapped(game, it), Counters(game, it, "stun")));
        Untaps(game, P0);
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData("Battlegrowth", "Mine", 0, 1)]
    [InlineData("Battlegrowth", "Mine", 1, 0)]
    [InlineData("Battlegrowth", "Foe", 0, 0)]
    [InlineData("Burst of Strength", "Mine", 0, 1)]
    [InlineData("Common Bond", "Mine|Second", 0, 2)]
    [InlineData("Karstoderm", "", 0, 1)]
    public void Stocking_the_Pantry_counts_each_time_you_put_counters(string spell, string target, int caster, int supplies)
    {
        var game = Start(new Do(target), new Do(target));
        var it = Play(game, "Stocking the Pantry", "{G}");
        var (mine, second, foe) = (Mine(game), Mine(game, name: "Second"), Foe(game));
        Cast(game, spell, new PlayerId(caster));
        Assert.Equal(supplies, Counters(game, it, "supply"));
        if (supplies == 0)
            Assert.False(Offered(game, it, "{2}"));
        else
            Pay(game, it, "{2}");
        Assert.Equal((Math.Max(0, supplies - 1), Math.Min(1, supplies)), (Counters(game, it, "supply"), Hand(game)));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Lavacore_Elemental_lasts_while_your_creatures_hit(bool blocked, int more)
    {
        var game = Start();
        var it = Play(game, "Lavacore Elemental", "{2}{R}");
        Assert.Equal((1, "5/3"), (Counters(game, it, "time"), PT(game, it)));
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        Fight(game, [mine], blocked ? [(foe, mine)] : []);
        Assert.Equal(blocked ? 1 : 2, Counters(game, it, "time"));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(blocked ? 1 : 2, Counters(game, it, "time"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((blocked ? Zone.Graveyard : Zone.Battlefield, 1 - more), (In(game, it), Counters(game, it, "time")));
        if (!blocked)
            Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Soultether_Golem_lasts_while_creatures_come()
    {
        var game = Start();
        var it = Play(game, "Soultether Golem", "{2}");
        Assert.Equal((1, "3/3"), (Counters(game, it, "time"), PT(game, it)));
        Cast(game, Bear);
        Foe(game);
        Put(game, Kind("artifact"), P0);
        Settle(game);
        Assert.Equal(2, Counters(game, it, "time"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, Zone.Battlefield), (Counters(game, it, "time"), In(game, it)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    // ---- Counters handed on, and "that many" ----

    [Fact]
    public void Graft_Surgeon_hands_on_all_its_counters()
    {
        var game = Start(new Do("Foe|Mine"), new Do("Graft Surgeon"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Graft Surgeon", "{2}{W}");
        Assert.Equal((1, "3/3"), (Counters(game, it), PT(game, it)));
        Count(game, it, "+1/+1", 1);
        Count(game, it, "flying", 1);
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Graveyard, 2, 1, true, 0), (In(game, it), Counters(game, mine), Counters(game, mine, "flying"), Has(game, mine, "Flying"), Counters(game, foe)));
    }

    [Fact]
    public void Graft_Surgeon_s_minus_counters_are_handed_on_too()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Put(game, "Graft Surgeon");
        Settle(game);
        game.Emit(new CountersChanged(it, "+1/+1", -Counters(game, it)));
        Count(game, it, "-1/-1", 2);
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, mine));
    }

    [Fact]
    public void Graft_Surgeon_may_die_without_an_heir()
    {
        var game = Start(new Do(few: true));
        var (mine, it) = (Mine(game), Put(game, "Graft Surgeon"));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Counters(game, mine)));
    }

    [Fact]
    public void Essence_Channeler_flies_once_you_lost_life()
    {
        var game = Start();
        var it = Play(game, "Essence Channeler", "{1}{W}");
        bool Up() => Has(game, it, "Flying") && Has(game, it, "Vigilance");
        Gain(game, P1, -2);
        Assert.False(Has(game, it, "Flying") || Has(game, it, "Vigilance"));
        Gain(game, P0, 3);
        Assert.Equal((1, "3/2", false), (Counters(game, it), PT(game, it), Up()));
        Gain(game, P0, -1);
        Assert.True(Up());
        Gain(game, P1, 3);
        Assert.Equal(1, Counters(game, it));
        Next(game, P1);
        Assert.False(Has(game, it, "Flying"));
    }

    [Fact]
    public void Essence_Channeler_hands_on_all_its_counters()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe, it) = (Mine(game), Foe(game), Put(game, "Essence Channeler"));
        Gain(game, P0, 1);
        Gain(game, P0, 1);
        Count(game, it, "shield", 1);
        Dies(game, it);
        Assert.Equal((2, 1, 0), (Counters(game, mine), Counters(game, mine, "shield"), Counters(game, foe)));
    }

    [Theory]
    [InlineData("Unsummon", Zone.Hand)]
    [InlineData("Murder", Zone.Graveyard)]
    public void Selfless_Police_Captain_hands_on_its_plus_counters_however_it_leaves(string spell, Zone to)
    {
        var game = Start(new Do("Foe|Mine"), new Do("Selfless Police Captain"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Selfless Police Captain", "{1}{W}");
        Assert.Equal((1, "2/2"), (Counters(game, it), PT(game, it)));
        Count(game, it, "+1/+1", 1);
        Count(game, it, "flying", 1);
        Cast(game, spell, P1);
        Assert.Equal((to, 2, 0, 0), (In(game, it), Counters(game, mine), Counters(game, mine, "flying"), Counters(game, foe)));
    }

    [Theory]
    [InlineData("Treefolk", 3)]
    [InlineData("Halfling", 3)]
    [InlineData("Bear", 0)]
    public void Treebeard_makes_food_and_grows_his_folk(string type, int counters)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Treebeard, Gracious Host", "{2}{G}{W}");
        Assert.Equal((2, "0/5", true, true), (Tokens(game).Count(x => x.Card.Subtypes.Contains("Food")), PT(game, it), Has(game, it, "Trample"), Has(game, it, "Ward")));
        var foe = Foe(game, type: type);
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal((23, counters, 3 - counters), (Life(game), Counters(game, foe), Counters(game, it)));
        Gain(game, P1, 2);
        Assert.Equal(counters, Counters(game, foe));
    }

    [Theory]
    [InlineData("Necropolis Regent", "{3}{B}{B}{B}", "Flying", "Bear", 2, 0)]
    [InlineData("Necropolis Regent", "{3}{B}{B}{B}", "Flying", "self", 6, 6)]
    [InlineData("Aveline de Grandpré", "{2}{G}{G}", "Deathtouch", "Deathtouch", 2, 0)]
    [InlineData("Aveline de Grandpré", "{2}{G}{G}", "Deathtouch", "Bear", 0, 0)]
    [InlineData("Aveline de Grandpré", "{2}{G}{G}", "Deathtouch", "self", 3, 3)]
    [InlineData("Abomination, Irradiated Brute", "{2}{G}{G}", "Trample", "Villain", 0, 2)]
    [InlineData("Abomination, Irradiated Brute", "{2}{G}{G}", "Trample", "Gamma", 0, 2)]
    [InlineData("Abomination, Irradiated Brute", "{2}{G}{G}", "Trample", "Bear", 0, 0)]
    [InlineData("Abomination, Irradiated Brute", "{2}{G}{G}", "Trample", "self", 4, 4)]
    public void Damage_to_a_player_becomes_that_many_counters(string name, string mana, string keyword, string who, int counters, int own)
    {
        var game = Start();
        var it = Play(game, name, mana);
        Assert.True(Has(game, it, keyword));
        var attacker = who == "self" ? it : Put(game, Kind(who), P0);
        Hit(game, attacker, P1, 1, combat: false);
        Assert.Equal(0, Counters(game, attacker));
        Fight(game, [attacker]);
        Assert.Equal((counters, own), (Counters(game, attacker), Counters(game, it)));
        var theirs = Put(game, Kind(who == "self" ? "Bear" : who), P1);
        Next(game, P1);
        Fight(game, [theirs]);
        Assert.Equal((0, own), (Counters(game, theirs), Counters(game, it)));
    }

    [Fact]
    public void Aveline_de_Grandpre_comes_in_disguise()
    {
        var game = Start();
        var it = Hidden3(game, "Aveline de Grandpré");
        Assert.True(Has(game, it, "Ward") && !Has(game, it, "Deathtouch"));
        TurnUp(game, it, "{B}{G}");
        Assert.Equal(("3/3", true, false), (PT(game, it), Has(game, it, "Deathtouch"), Has(game, it, "Ward")));
    }

    [Fact]
    public void Voracious_Brood_feeds_on_the_creature_cards_in_your_graveyard()
    {
        var game = Start(new Do("P0"));
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Kind("artifact"), P0, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        var it = Play(game, "Voracious Brood", "{2}{G}");
        Assert.Equal((2, "3/3"), (Counters(game, it), PT(game, it)));
        Top(game, Bear);
        Top(game, Bear);
        Cast(game, "Thought Scour");
        Assert.Equal(4, Counters(game, it));
        Dies(game, Put(game, Kind("token"), P0));
        Dies(game, Foe(game));
        Dies(game, Put(game, Kind("artifact"), P0));
        Assert.Equal(4, Counters(game, it));
        Discard(game, P0);
        Dies(game, Mine(game));
        Assert.Equal(6, Counters(game, it));
    }

    [Fact]
    public void Voracious_Brood_triggers_once_for_cards_that_come_together()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Voracious Brood", "{2}{G}");
        Top(game, Bear);
        Top(game, Bear);
        Cast(game, "Thought Scour", settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        Settle(game);
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Marauding_Mako_grows_by_discards()
    {
        var game = Start();
        var it = Play(game, "Marauding Mako", "{R}");
        Put(game, Bear, P0, Zone.Hand);
        Cast(game, "Faithless Looting", settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        Settle(game);
        Assert.Equal(2, Counters(game, it));
        Discard(game, P1);
        Assert.Equal((2, "3/3"), (Counters(game, it), PT(game, it)));
        Cycle(game, "Marauding Mako", "{2}");
        Assert.Equal((3, 2), (Counters(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("Kavu Predator", "{1}{G}", 1, "2/2")]
    [InlineData("Ageless Entity", "{3}{G}{G}", 0, "4/4")]
    public void Life_gained_becomes_that_many_counters(string name, string mana, int whose, string pt)
    {
        var game = Start();
        var it = Play(game, name, mana);
        Assert.Equal((pt, name == "Kavu Predator"), (PT(game, it), Has(game, it, "Trample")));
        Gain(game, new PlayerId(1 - whose), 4);
        Assert.Equal(0, Counters(game, it));
        Gain(game, new PlayerId(whose), 3);
        Assert.Equal(3, Counters(game, it));
        Gain(game, new PlayerId(whose), -2);
        Assert.Equal(3, Counters(game, it));
    }

    [Theory]
    [InlineData("{3}{U}{U}", 3, "4/4")]
    [InlineData("{U}{U}", 0, "1/1")]
    public void Awakened_Awareness_makes_a_creature_small_and_grows_it(string mana, int counters, string pt)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 6);
        var it = Spend(game, "Awakened Awareness", mana);
        Assert.Equal((counters, pt, foe), (Counters(game, foe), PT(game, foe), game.State.Object(it).AttachedTo));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((counters, $"{5 + counters}/{6 + counters}"), (Counters(game, foe), PT(game, foe)));
    }

    [Fact]
    public void Awakened_Awareness_on_a_vehicle_waits_for_its_crew()
    {
        var game = Start(new Do("Smuggler's Copter|Mine"));
        var copter = Put(game, "Smuggler's Copter");
        Mine(game);
        Spend(game, "Awakened Awareness", "{2}{U}{U}");
        Assert.Equal((2, "Colorless Artifact Vehicle"), (Counters(game, copter), Looks(game, copter)));
        Pay(game, copter, text: "crew");
        Assert.Equal("3/3 Colorless Artifact Creature Vehicle", Looks(game, copter));
    }

    // ---- Damage turned aside, regeneration ----

    [Fact]
    public void Karona_s_Zealot_turns_its_damage_on_another()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 1, 5), Foe(game, 3, 3, "Other"));
        var it = Hidden3(game, "Karona's Zealot");
        TurnUp(game, it, "{3}{W}{W}");
        Assert.Equal("2/5", PT(game, it));
        Hit(game, other, it, 2);
        Assert.Equal((0, 2), (Damage(game, it), Damage(game, foe)));
        Hit(game, other, other, 1);
        Hit(game, other, P0, 1);
        Assert.Equal((0, 2, 1, 19), (Damage(game, it), Damage(game, foe), Damage(game, other), Life(game)));
        Hit(game, other, it, 3);
        Assert.Equal((0, Zone.Graveyard), (Damage(game, it), In(game, foe)));
        Hit(game, other, it, 3);
        Assert.Equal(3, Damage(game, it));
    }

    [Fact]
    public void Karona_s_Zealot_is_safe_for_that_turn_only()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 5);
        var it = Hidden3(game, "Karona's Zealot");
        TurnUp(game, it, "{3}{W}{W}");
        Next(game, P1);
        Hit(game, foe, it, 2);
        Assert.Equal((2, 0), (Damage(game, it), Damage(game, foe)));
        Next(game, P0);
        Assert.Equal("2/5", PT(game, Play(game, "Karona's Zealot", "{4}{W}")));
    }

    [Fact]
    public void Saving_Grace_takes_everything_on_one_creature()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, second, foe, other) = (Mine(game), Mine(game, name: "Second"), Foe(game), Foe(game));
        var walker = Enter(game, "Ajani Goldmane");
        var loyalty = Counters(game, walker, "loyalty");
        Next(game, P1);
        Fight(game, []);
        Combat(game, Step.BeginCombat, [foe, other]);
        Combat(game, Step.DeclareAttackers, [foe, other]);
        var it = Play(game, "Saving Grace", "{1}{W}");
        Assert.Equal((mine, "2/5"), (game.State.Object(it).AttachedTo, PT(game, mine)));
        Combat(game, Step.DeclareBlockers, [foe, other], (second, other));
        Combat(game, Step.CombatDamage, [foe, other], (second, other));
        Assert.Equal((20, 0, 4, Zone.Battlefield), (Life(game), Damage(game, second), Damage(game, mine), In(game, mine)));
        Hit(game, foe, walker, 2);
        Assert.Equal((loyalty, Zone.Graveyard), (Counters(game, walker, "loyalty"), In(game, mine)));
        Hit(game, foe, P0, 1);
        Hit(game, second, P1, 1);
        Assert.Equal("19:19", Lives(game));
    }

    [Fact]
    public void Saving_Grace_saves_for_a_turn_and_not_them()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, 3, 3));
        Cast(game, "Saving Grace");
        Hit(game, mine, foe, 1);
        Assert.Equal((1, 0), (Damage(game, foe), Damage(game, mine)));
        Next(game, P1);
        Hit(game, foe, P0, 2);
        Assert.Equal((18, 0, "2/5"), (Life(game), Damage(game, mine), PT(game, mine)));
    }

    [Fact]
    public void Daru_Mender_regenerates_a_creature_as_it_is_turned_up()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var mine = Mine(game);
        var it = Hidden3(game, "Daru Mender");
        TurnUp(game, it, "{W}");
        Assert.Equal("1/1", PT(game, it));
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Tapped(game, mine)));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Assert.Equal(Zone.Battlefield, In(game, Play(game, "Daru Mender", "{W}")));
    }

    [Theory]
    [InlineData("Horizon Seed", "{4}{W}", "2/1", "Lava Spike", true)]
    [InlineData("Horizon Seed", "{4}{W}", "2/1", "Kami of Fire's Roar", true)]
    [InlineData("Horizon Seed", "{4}{W}", "2/1", "Opt", false)]
    [InlineData("Fiddlehead Kami", "{4}{G}", "3/3", "Lava Spike", true)]
    [InlineData("Fiddlehead Kami", "{4}{G}", "3/3", "Kami of Fire's Roar", true)]
    [InlineData("Fiddlehead Kami", "{4}{G}", "3/3", "Opt", false)]
    public void Spirits_and_arcane_spells_regenerate(string name, string mana, string pt, string spell, bool saved)
    {
        var seed = name == "Horizon Seed";
        var game = Start(new Do("Mine|P1"));
        var mine = Mine(game);
        var it = Play(game, name, mana);
        Assert.Equal(pt, PT(game, it));
        Next(game, P1);
        if (spell == "Lava Spike")
            game.Emit(new TurnBegan(game.State.Turn, P0));
        else
            Next(game, P0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Cast(game, spell);
        game.Destroy(seed ? mine : it);
        game.Destroy(seed ? it : mine);
        Settle(game);
        Assert.Equal((saved ? Zone.Battlefield : Zone.Graveyard, Zone.Graveyard), (In(game, seed ? mine : it), In(game, seed ? it : mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Duskworker_regenerates_when_blocked(bool blocked)
    {
        var game = Start();
        var it = Play(game, "Duskworker", "{4}");
        Pay(game, it, "{3}");
        Assert.Equal("3/2", PT(game, it));
        var foe = Foe(game, 5, 5);
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((Zone.Battlefield, true, 0, blocked ? 3 : 0, blocked ? 20 : 17), (In(game, it), Tapped(game, it), Damage(game, it), Damage(game, foe), Life(game, P1)));
        game.Destroy(it);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Next(game, P1);
    }

    // ---- Counters taken off ----

    [Fact]
    public void Bloodcrazed_Hoplite_trades_counters()
    {
        var game = Start(new Do("Bloodcrazed Hoplite|Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 5);
        Count(game, foe, "+1/+1", 5);
        var it = Play(game, "Bloodcrazed Hoplite", "{1}{B}");
        Cast(game, "Giant Growth");
        Assert.Equal((1, 4, 5), (Counters(game, it), Counters(game, foe), Counters(game, mine)));
        Count(game, it, "+1/+1", 2);
        Assert.Equal((3, 2, 5), (Counters(game, it), Counters(game, foe), Counters(game, mine)));
        Count(game, it, "-1/-1", 1);
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(2, Counters(game, foe));
        Next(game, P1);
        Cast(game, "Giant Growth", P1);
        Assert.Equal(2, Counters(game, foe));
    }

    static void TapForMana(Game game, ObjectId source, PlayerId? by = null)
    {
        var who = by ?? P0;
        game.TapsForManaByHand = [who];
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == source), who);
        game.TapsForManaByHand = [];
        Settle(game);
    }

    [Fact]
    public void Savage_Firecat_burns_out_as_you_tap_lands()
    {
        var game = Start();
        var it = Play(game, "Savage Firecat", "{3}{R}{R}");
        Assert.Equal((7, "7/7", true), (Counters(game, it), PT(game, it), Has(game, it, "Trample")));
        TapForMana(game, Put(game, Named("Forest"), P0));
        Assert.Equal(6, Counters(game, it));
        TapForMana(game, Put(game, Named("Forest"), P1), P1);
        TapForMana(game, Put(game, "Dragon's Hoard"));
        Tap(game, Put(game, Named("Forest"), P0));
        Assert.Equal(6, Counters(game, it));
        Lands(game, 2, name: "Forest");
        Pool(game, "");
        Cast(game, Bear, each: 0);
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Karstoderm_wastes_away_as_artifacts_come()
    {
        var game = Start();
        var it = Play(game, "Karstoderm", "{2}{G}{G}");
        Assert.Equal("5/5", PT(game, it));
        Enter(game, "Dragon's Hoard");
        Enter(game, "Dragon's Hoard", P1);
        Mine(game);
        Settle(game);
        Assert.Equal((3, "3/3"), (Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("Mine", 2, 0, 1)]
    [InlineData("Defiant Greatmaw", 0, 2, 0)]
    public void Defiant_Greatmaw_shares_out_its_wounds(string target, int mine, int own, int second)
    {
        var game = Start(new Do($"Foe|{target}|Second"));
        var (a, b, foe) = (Mine(game, 4, 4), Mine(game, 4, 4, "Second"), Foe(game, 4, 4));
        Count(game, b, "-1/-1", 1);
        Count(game, foe, "-1/-1", 1);
        var it = Play(game, "Defiant Greatmaw", "{2}{G}");
        Assert.Equal((mine, own, second, 1), (Minus(game, a), Minus(game, it), Minus(game, b), Minus(game, foe)));
        Assert.Equal(own == 0 ? "4/5" : "2/3", PT(game, it));
    }

    [Fact]
    public void Heartmender_heals_and_persists()
    {
        var game = Start();
        var it = Play(game, "Heartmender", "{2}{G}{W}");
        var (mine, foe) = (Mine(game, 4, 4), Foe(game, 4, 4));
        Count(game, mine, "-1/-1", 2);
        Count(game, foe, "-1/-1", 2);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 1, "1/1"), (In(game, it), Minus(game, it), PT(game, it)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((2, 2, 1), (Minus(game, mine), Minus(game, foe), Minus(game, it)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, 2, 0), (Minus(game, mine), Minus(game, foe), Minus(game, it)));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Minus(game, it)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Heartmender_takes_either_color()
    {
        var game = Start();
        Assert.Equal(Zone.Battlefield, In(game, Play(game, "Heartmender", "{2}{W}{W}")));
        Assert.Equal(Zone.Battlefield, In(game, Play(game, "Heartmender", "{2}{G}{G}")));
    }

    [Fact]
    public void Magmaroth_cools_and_is_stoked()
    {
        var game = Start();
        var it = Play(game, "Magmaroth", "{3}{R}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Minus(game, it));
        Next(game, P0, Step.Upkeep);
        Next(game, P0, Step.Upkeep);
        Assert.Equal((2, "3/3"), (Minus(game, it), PT(game, it)));
        Begin(game, Step.Main1);
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal(2, Minus(game, it));
        Cast(game, "Opt");
        Assert.Equal((1, "4/4"), (Minus(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("{U}", 3)]
    [InlineData("{R}", 3)]
    [InlineData("{U}{R}", 2)]
    [InlineData("{G}", 4)]
    public void Shrewd_Hatchling_sheds_counters_by_color(string spell, int counters)
    {
        var game = Start();
        var it = Play(game, "Shrewd Hatchling", spell == "{R}" ? "{3}{R}" : "{3}{U}");
        Assert.Equal((4, "2/2"), (Minus(game, it), PT(game, it)));
        Cast(game, "Opt", P1);
        Cast(game, Creature("Cast", cost: spell));
        Assert.Equal((counters, $"{6 - counters}/{6 - counters}"), (Minus(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("{U}")]
    [InlineData("{R}")]
    public void Shrewd_Hatchling_keeps_a_creature_from_blocking_it(string mana)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Shrewd Hatchling", "{3}{U}");
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Pay(game, it, mana);
        Assert.Equal("Other", Blocks(game, [it, mine], (foe, it), (other, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
        game.Emit(new CombatEnded());
        Next(game, P0);
        game.Emit(new Untapped(it));
        Assert.Equal("Foe", Blocks(game, [it], (foe, it)));
    }

    [Fact]
    public void Venarian_Gold_puts_a_creature_to_sleep()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Spend(game, "Venarian Gold", "{2}{U}{U}");
        Assert.Equal((true, 2), (Tapped(game, foe), Counters(game, foe, "sleep")));
        Untaps(game, P1);
        Assert.True(Tapped(game, foe));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(1, Counters(game, foe, "sleep"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, foe, "sleep"));
        Untaps(game, P1);
        Assert.True(Tapped(game, foe));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((0, true), (Counters(game, foe, "sleep"), Tapped(game, foe)));
        Untaps(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Mabel_takes_counters_of_any_kind()
    {
        var game = Start(new Do("Mabel, Bitter Recluse|Foe"));
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Count(game, foe, "flying", 1);
        var it = Play(game, "Mabel, Bitter Recluse", "{B}");
        Assert.Equal((0, 0, true, "1/1"), (Counters(game, foe), Counters(game, foe, "flying"), Has(game, it, "Deathtouch"), PT(game, it)));
    }

    [Fact]
    public void Mabel_shrinks_a_planeswalker_by_three()
    {
        var game = Start(new Do("Ajani Goldmane"));
        var ajani = Enter(game, "Ajani Goldmane", P1);
        Play(game, "Mabel, Bitter Recluse", "{B}");
        Assert.Equal(1, Counters(game, ajani, "loyalty"));
    }

    [Fact]
    public void Purging_Stormbrood_strips_a_creature()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 4);
        Count(game, foe, "flying", 1);
        var it = Play(game, "Purging Stormbrood // Absorb Essence", "{4}{B}");
        Assert.Equal((0, 0, "4/4", true), (Counters(game, foe), Counters(game, foe, "flying"), PT(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 18)]
    [InlineData(false, Zone.Battlefield, 20)]
    public void Purging_Stormbrood_is_warded_by_two_life(bool pay, Zone zone, int life)
    {
        var game = Start(second: new Do("Purging Stormbrood", yes: pay));
        var it = Enter(game, "Purging Stormbrood // Absorb Essence");
        Cast(game, "Murder", P1);
        Assert.Equal((zone, life), (In(game, it), Life(game, P1)));
    }

    [Fact]
    public void Absorb_Essence_strengthens_and_is_shuffled_in()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Spend(game, "Purging Stormbrood // Absorb Essence", "{1}{W}", Game.BackFaceCast);
        Assert.Equal((Zone.Library, "4/4", true, true), (In(game, it), PT(game, mine), Has(game, mine, "Lifelink"), Has(game, mine, "Hexproof")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Lifelink")));
    }

    // ---- Counters that tap down, tides, combat, dice ----

    [Fact]
    public void Temporal_Distortion_holds_what_was_tapped()
    {
        var game = Start();
        var it = Play(game, "Temporal Distortion", "{3}{U}{U}");
        var (mine, land, rock, foe, awake) = (Mine(game), Lands(game, 1)[0], Put(game, Kind("artifact"), P0), Foe(game), Mine(game));
        foreach (var x in new[] { mine, land, rock, foe })
            Tap(game, x);
        int[] Glasses() => [.. new[] { mine, land, rock, foe, awake, it }.Select(x => Counters(game, x, "hourglass"))];
        Assert.Equal([1, 1, 0, 1, 0, 0], Glasses());
        Untaps(game, P1);
        Assert.True(Tapped(game, foe));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal([1, 1, 0, 0, 0, 0], Glasses());
        Untaps(game, P0);
        Assert.Equal((true, true, false), (Tapped(game, mine), Tapped(game, land), Tapped(game, rock)));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal([0, 0, 0, 0, 0, 0], Glasses());
        Untaps(game, P0);
        Assert.Equal((false, false), (Tapped(game, mine), Tapped(game, land)));
    }

    [Fact]
    public void Tidal_Influence_ebbs_and_flows()
    {
        var game = Start();
        var (blue, foe, bear) = (Mine(game, 3, 3, cost: "{U}"), Foe(game, 3, 3, cost: "{U}"), Mine(game, 3, 3));
        var it = Play(game, "Tidal Influence", "{2}{U}");
        string Tide() => $"{Counters(game, it, "tide")} {PT(game, blue)} {PT(game, foe)} {PT(game, bear)}";
        Assert.Equal("1 1/3 1/3 3/3", Tide());
        Next(game, P1, Step.Upkeep);
        Assert.Equal("1 1/3 1/3 3/3", Tide());
        Next(game, P0, Step.Upkeep);
        Assert.Equal("2 3/3 3/3 3/3", Tide());
        Next(game, P0, Step.Upkeep);
        Assert.Equal("3 5/3 5/3 3/3", Tide());
        Next(game, P0, Step.Upkeep);
        Assert.Equal("0 3/3 3/3 3/3", Tide());
        Next(game, P0, Step.Upkeep);
        Assert.Equal("1 1/3 1/3 3/3", Tide());
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void Tidal_Influence_is_cast_only_without_another(int? whose, bool can)
    {
        var game = Start();
        if (whose is { } who)
            Enter(game, "Tidal Influence", new PlayerId(who));
        Assert.Equal(can, CanCast(game, Put(game, "Tidal Influence", P0, Zone.Hand)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hollowhenge_Spirit_takes_a_creature_out_of_combat(bool attacker)
    {
        var game = Start(new Do("Home|Foe"));
        var (mine, home, foe) = (Mine(game), Mine(game, name: "Home"), Foe(game));
        var (charging, block) = attacker ? (foe, (mine, foe)) : (mine, (foe, mine));
        Next(game, attacker ? P1 : P0);
        foreach (var step in attacker ? [Step.BeginCombat, Step.DeclareAttackers] : new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [charging], block);
        var it = Play(game, "Hollowhenge Spirit", "{3}{W}");
        Assert.Equal((false, null, "2/2", true), (game.State.Object(foe).Attacking, game.State.Object(foe).Blocking, PT(game, it), Has(game, it, "Flying")));
        if (attacker)
            Assert.True(Tapped(game, foe));
        foreach (var step in attacker ? new[] { Step.DeclareBlockers, Step.CombatDamage } : [Step.CombatDamage])
            Combat(game, step, [charging], block);
        Assert.Equal(("20:20", 0, 0, Zone.Battlefield), (Lives(game), Damage(game, foe), Damage(game, mine), In(game, home)));
    }

    [Theory]
    [InlineData("Island", 19, 1)]
    [InlineData("Forest", 20, 0)]
    public void Merfolk_Spy_walks_by_islands_and_sees_a_card(string land, int life, int known)
    {
        var game = Start();
        var it = Play(game, "Merfolk Spy", "{U}");
        Put(game, Named(land), P1);
        Put(game, Named("Island"), P0);
        ObjectId[] held = [Put(game, Bear, P1, Zone.Hand), Put(game, "Shock", P1, Zone.Hand)];
        var foe = Foe(game, 0, 4);
        Fight(game, [it], (foe, it));
        Assert.Equal((life, known, "0:2"), (Life(game, P1), held.Count(x => game.State.Object(x).IsKnownTo(P0)), Hands(game)));
    }

    /// <summary>Plays something that rolls a d20 in game after game until every row of its table has come up, and checks each by what was rolled.</summary>
    static void EveryRow(Func<Game> start, Action<Game> play, Action<Game, int> check, params int[] rows)
    {
        var seen = new HashSet<int>();
        for (var before = 0; before < 200 && seen.Count < rows.Length; before++)
        {
            var game = start();
            var random = (GameRandom)typeof(Game).GetFields(Hidden).First(x => x.FieldType == typeof(GameRandom)).GetValue(game);
            for (var i = 0; i < before; i++)
                random.Next(20);
            play(game);
            var rolled = Assert.Single(game.LastDice);
            check(game, rolled);
            seen.Add(rows.Last(x => x <= rolled));
        }
        Assert.Equal(rows.Length, seen.Count);
    }

    [Fact]
    public void Sylvan_Shepherd_finds_life_by_the_roll()
    {
        EveryRow(() => Start(), game =>
        {
            var it = Play(game, "Sylvan Shepherd", "{2}{G}");
            Fight(game, [it]);
            Assert.Equal((false, 18), (Tapped(game, it), Life(game, P1)));
        }, (game, rolled) => Assert.Equal(rolled == 20 ? 25 : rolled >= 10 ? 22 : 21, Life(game)), 1, 10, 20);
    }

    [Fact]
    public void Mathise_channels_great_spells_by_the_roll()
    {
        EveryRow(() => Start(), game =>
        {
            Play(game, "Mathise, Surge Channeler", "{2}{U}");
            Cast(game, "Divination");
        }, (game, rolled) => Assert.Equal(rolled == 20 ? "4:0" : rolled >= 10 ? "3:0" : "3:1", Hands(game)), 1, 10, 20);
    }

    [Theory]
    [InlineData("Opt", 0)]
    [InlineData("Divination", 1)]
    [InlineData("Bear", 0)]
    public void Mathise_rolls_for_instants_and_sorceries_of_three_or_more(string spell, int rolls)
    {
        var game = Start();
        Enter(game, "Mathise, Surge Channeler");
        Cast(game, spell == "Bear" ? Creature("Great", cost: "{4}{G}") : Named(spell));
        Next(game, P1);
        Cast(game, "Divination", P1);
        Assert.Equal(rolls, game.LastDice?.Count ?? 0);
    }

    // ---- Sacrifices ----

    [Fact]
    public void Ember_Swallower_swallows_three_lands_of_each()
    {
        var game = Start(new Do("Mountain"));
        var it = Play(game, "Ember Swallower", "{2}{R}{R}");
        Lands(game, 2, name: "Forest");
        Lands(game, 3, name: "Mountain");
        Lands(game, 2, P1);
        var mine = Mine(game);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList())
            game.Emit(new Tapped(land.Id));
        Pay(game, it, "{5}{R}{R}");
        Assert.Equal(("7/8", 3, 2, 0, 0, Zone.Battlefield), (PT(game, it), Counters(game, it), On(game, "Forest"), On(game, "Mountain"), On(game, "Swamp", P1), In(game, mine)));
        Use(game, it);
        Assert.Equal((3, 2), (Counters(game, it), On(game, "Forest")));
    }

    [Fact]
    public void Abyssal_Gorestalker_costs_each_two_creatures()
    {
        var game = Start(new Do("Mine|Second"), new Do("Foe"));
        var (mine, second, third, foe, thing) = (Mine(game), Mine(game, name: "Second"), Mine(game, name: "Third"), Foe(game), Put(game, Kind("artifact"), P1));
        var it = Play(game, "Abyssal Gorestalker", "{4}{B}{B}");
        Assert.Equal(("6/6", "Graveyard,Graveyard,Battlefield,Graveyard,Battlefield"), (PT(game, it), Zones(game, mine, second, third, foe, thing)));
    }

    [Fact]
    public void Abyssal_Gorestalker_alone_goes_itself()
    {
        var game = Start();
        Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Abyssal Gorestalker")));
    }

    [Fact]
    public void Voldaren_Pariah_turns_for_three_and_takes_three()
    {
        var game = Start(new Do("Voldaren Pariah // Abolisher of Bloodlines|Mine|P1"), new Do("Foe"));
        var it = Play(game, "Voldaren Pariah // Abolisher of Bloodlines", "{3}{B}{B}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Flying")));
        var (a, b) = (Mine(game), Mine(game));
        Assert.False(Offered(game, it));
        var c = Mine(game);
        ObjectId[] theirs = [Foe(game), Foe(game), Foe(game), Foe(game, name: "Last")];
        Pay(game, it);
        Assert.Equal(("6/5 Colorless Creature Eldrazi Vampire", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.Equal(("Graveyard,Graveyard,Graveyard", "Graveyard,Graveyard,Graveyard,Battlefield"), (Zones(game, a, b, c), Zones(game, theirs)));
    }

    [Theory]
    [InlineData(true, "{B}{B}{B}", Zone.Battlefield)]
    [InlineData(false, "{B}{B}{B}", Zone.Graveyard)]
    [InlineData(true, "{1}{B}{B}", Zone.Graveyard)]
    public void Voldaren_Pariah_has_madness(bool yes, string mana, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Voldaren Pariah // Abolisher of Bloodlines", P0, Zone.Hand);
        Next(game, P1);
        Pool(game, mana);
        game.Discard(P0, it);
        Assert.Equal(Zone.Exile, In(game, it));
        Settle(game);
        Assert.Equal((zone, zone == Zone.Battlefield ? 0 : 3), (In(game, it), game.P0().Pool.Total));
    }

    [Fact]
    public void Rakdos_the_Defiler_halves_both_sides()
    {
        var game = Start(new Do("Swamp"), new Do("Plains"));
        var it = Play(game, "Rakdos the Defiler", "{2}{B}{B}{R}{R}");
        Assert.Equal(("7/6", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Trample")));
        Lands(game, 5);
        Put(game, Kind("Demon"), P0);
        Lands(game, 4, P1, "Plains");
        Put(game, Kind("Demon"), P1);
        var foe = Foe(game);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [it]);
        Assert.Equal((2, 2, 4), (On(game, "Swamp"), game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Subtypes.Contains("Demon")), On(game, "Plains", P1)));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, [it]);
        Assert.Equal((13, 2, 1, 1, Zone.Battlefield), (Life(game, P1), On(game, "Swamp"), On(game, "Plains", P1), On(game, "Demon One", P1), In(game, foe)));
    }

    [Fact]
    public void Zodiark_halves_the_creatures_and_grows()
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        ObjectId[] mine = [Mine(game), Mine(game, name: "Second"), Mine(game, name: "Third"), Put(game, Kind("God"), P0)];
        ObjectId[] theirs = [Foe(game), Foe(game), .. Enumerable.Range(0, 3).Select(_ => Foe(game, name: "Rest"))];
        Put(game, Kind("artifact"), P1);
        var it = Play(game, "Zodiark, Umbral God", "{B}{B}{B}{B}{B}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Battlefield", 3, 1), (Zones(game, mine), On(game, "Rest", P1), On(game, "Widget", P1)));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, 3, "8/8", true), (In(game, theirs[0]), In(game, theirs[1]), Counters(game, it), PT(game, it), Has(game, it, "Indestructible")));
        game.Sacrifice(P1, game.Find("Widget").Id);
        Dies(game, mine[1]);
        Assert.Equal(3, Counters(game, it));
        game.Sacrifice(P1, game.Find("Rest", Zone.Battlefield).Id);
        game.Sacrifice(P0, mine[3]);
        Settle(game);
        Assert.Equal(5, Counters(game, it));
    }

    [Fact]
    public void Death_Pit_Offering_wants_all_and_strengthens_the_next()
    {
        var game = Start();
        var (mine, second, foe, thing) = (Mine(game), Mine(game), Foe(game), Put(game, Kind("artifact"), P0));
        Play(game, "Death Pit Offering", "{2}{B}{B}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, mine, second, foe, thing));
        Assert.Equal(("4/4", "2/2"), (PT(game, Mine(game)), PT(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Yukora_takes_the_others_along(bool dies)
    {
        var game = Start();
        var it = Play(game, "Yukora, the Prisoner", "{2}{B}{B}");
        var (mine, ogre, foe, thing) = (Mine(game), Mine(game, type: "Ogre"), Foe(game), Put(game, Kind("artifact"), P0));
        Assert.Equal("5/5", PT(game, it));
        game.MoveToZone(it, dies ? Zone.Graveyard : Zone.Hand);
        Settle(game);
        Assert.Equal("Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, mine, ogre, foe, thing));
    }

    [Fact]
    public void Phyrexian_Negator_bleeds_permanents()
    {
        var game = Start(new Do("Swamp"));
        var it = Play(game, "Phyrexian Negator", "{2}{B}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Trample")));
        Lands(game, 4);
        Lands(game, 4, P1);
        var foe = Foe(game);
        Hit(game, foe, it, 3);
        Assert.Equal((1, 4, Zone.Battlefield), (On(game, "Swamp"), On(game, "Swamp", P1), In(game, it)));
        Hit(game, foe, P0, 1);
        Assert.Equal(1, On(game, "Swamp"));
        Hit(game, foe, it, 1);
        Assert.Equal((0, Zone.Battlefield), (On(game, "Swamp"), In(game, it)));
        Next(game, P1);
        Hit(game, foe, it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Phyrexian_Obliterator_obliterates_what_they_have()
    {
        var game = Start(second: new Do("Foe|Plains"));
        var it = Play(game, "Phyrexian Obliterator", "{B}{B}{B}{B}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Trample")));
        Lands(game, 4, P1, "Plains");
        Lands(game, 4);
        var foe = Foe(game, 3, 3);
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, 1, 4, 18), (In(game, foe), On(game, "Plains", P1), On(game, "Swamp"), Life(game, P1)));
        Hit(game, Mine(game), it, 1);
        Assert.Equal((1, 7), (On(game, "Plains", P1), game.State.Battlefield.Count(x => x.Controller == P0) + 2));
    }

    [Theory]
    [InlineData("Morkrut Necropod", "{5}{B}", "7/7", "Menace", "Bear", true)]
    [InlineData("Morkrut Necropod", "{5}{B}", "7/7", "Menace", "land", true)]
    [InlineData("Morkrut Necropod", "{5}{B}", "7/7", "Menace", "enchantment", false)]
    [InlineData("Daemogoth Titan", "{B}{G}{B}{G}", "11/10", "", "Bear", true)]
    public void Attacking_or_blocking_costs_a_creature_or_land(string name, string mana, string pt, string keyword, string what, bool gone)
    {
        var game = Start(new Do("Bear One|Mountain|Aurora|" + name));
        var it = Play(game, name, mana);
        Assert.Equal((pt, true), (PT(game, it), keyword == "" || Has(game, it, keyword)));
        var fuel = Put(game, Kind(what), P0);
        Fight(game, [it]);
        Assert.Equal((gone ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (In(game, fuel), In(game, it)));
        Next(game, P1);
        game.Emit(new Untapped(it));
        var (more, foe) = (Put(game, Kind(what), P0), Foe(game, 1, 1));
        Fight(game, [foe], (it, foe));
        Assert.Equal((gone ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield, Zone.Graveyard), (In(game, more), In(game, it), In(game, foe)));
    }

    [Fact]
    public void Daemogoth_Titan_alone_eats_itself()
    {
        var game = Start();
        var it = Put(game, "Daemogoth Titan");
        Lands(game, 1);
        Fight(game, [it]);
        Assert.Equal((Zone.Graveyard, 20, 1), (In(game, it), Life(game, P1), On(game, "Swamp")));
    }

    [Fact]
    public void Goremand_is_paid_with_a_creature_and_takes_another()
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var it = Put(game, "Goremand", P0, Zone.Hand);
        Assert.False(CanCast(game, it));
        var (mine, second, foe, other) = (Mine(game), Mine(game, name: "Second"), Foe(game), Foe(game, name: "Other"));
        it = Spend(game, "Goremand", "{4}{B}{B}", settle: false);
        Assert.Equal((Zone.Stack, Zone.Graveyard, Zone.Battlefield), (In(game, it), In(game, mine), In(game, foe)));
        Settle(game);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, second, foe, other));
        Assert.Equal(("5/5", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ruinous_Minotaur_ruins_your_lands(bool combat)
    {
        var game = Start();
        var it = Play(game, "Ruinous Minotaur", "{1}{R}{R}");
        Lands(game, 3);
        Lands(game, 3, P1);
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        Hit(game, it, foe, 1);
        Hit(game, mine, P1, 1);
        Hit(game, it, P0, 1);
        Assert.Equal(3, On(game, "Swamp"));
        if (combat)
            Fight(game, [it]);
        else
            Hit(game, it, P1, 5, combat: false);
        Assert.Equal((2, 3, 14, "5/2"), (On(game, "Swamp"), On(game, "Swamp", P1), Life(game, P1), PT(game, it)));
    }

    [Fact]
    public void Desecration_Elemental_wants_a_creature_for_every_spell()
    {
        var game = Start(new Do("Mine|Second"));
        var it = Play(game, "Desecration Elemental", "{3}{B}");
        Assert.Equal("8/8", PT(game, it));
        var (mine, second, foe) = (Mine(game), Mine(game, name: "Second"), Foe(game));
        Cast(game, "Opt");
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, mine, second, foe));
        Cast(game, "Opt", P1);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, second, foe, it));
        Cast(game, "Opt");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Bear", "")]
    [InlineData("artifact creature", "Golem")]
    [InlineData("black", "Black")]
    public void Desecration_Elemental_is_feared(string blocker, string blocked)
    {
        var game = Start();
        var it = Put(game, "Desecration Elemental");
        var foe = Put(game, blocker == "black" ? Creature("Black", cost: "{B}") : Kind(blocker), P1);
        Assert.Equal(blocked, Blocks(game, [it], (foe, it)));
    }

    [Fact]
    public void Pharika_s_Spawn_escapes_greater()
    {
        var game = Start(second: new Do("Gorgon One|Foe"));
        var it = Put(game, "Pharika's Spawn", P0, Zone.Graveyard);
        bool Escapes(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it);
        }
        var (gorgon, foe, other) = (Put(game, Kind("Gorgon"), P1), Foe(game), Foe(game, name: "Other"));
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        Assert.False(Escapes("{5}{B}"));
        Put(game, Bear, P0, Zone.Graveyard);
        Assert.False(Escapes("{4}{B}") || Escapes("{6}"));
        Assert.True(Escapes("{5}{B}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((2, "5/6", 3, 0), (Counters(game, it), PT(game, it), game.P0().Exile.Count, game.P0().Graveyard.Count));
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, gorgon, foe, other));
    }

    [Fact]
    public void Pharika_s_Spawn_from_the_hand_is_plain()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Pharika's Spawn", "{3}{B}");
        Assert.Equal((0, "3/4", Zone.Battlefield), (Counters(game, it), PT(game, it), In(game, foe)));
    }

    [Fact]
    public void Accursed_Marauder_costs_each_a_nontoken_creature()
    {
        var game = Start(new Do("Token|Mine"), new Do("Token|Foe"));
        var (token, mine, theirs, foe, other) = (Put(game, Kind("token"), P0), Mine(game), Put(game, Kind("token"), P1), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Accursed Marauder", "{1}{B}");
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Graveyard,Battlefield", "2/1"), (Zones(game, token, mine, theirs, foe, other), PT(game, it)));
    }

    [Fact]
    public void Accursed_Marauder_alone_goes_itself()
    {
        var game = Start();
        var token = Put(game, Kind("token"), P0);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, Cast(game, "Accursed Marauder")), In(game, token)));
    }

    [Fact]
    public void Anowon_demands_blood_from_all_but_vampires()
    {
        var game = Start(new Do("Vampire One|Mine"), new Do("Vampire One|Foe"));
        var it = Play(game, "Anowon, the Ruin Sage", "{3}{B}{B}");
        var (kin, mine, theirs, foe, other) = (Put(game, Kind("Vampire"), P0), Mine(game), Put(game, Kind("Vampire"), P1), Foe(game), Foe(game, name: "Other"));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield", Zones(game, mine, foe));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Graveyard,Battlefield", "4/3"), (Zones(game, kin, mine, theirs, foe, other), PT(game, it)));
        Next(game, P0, Step.Upkeep);
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield", Zones(game, it, kin, other, theirs));
    }

    [Fact]
    public void M_O_D_O_K_punishes_with_your_second_card()
    {
        var game = Start(second: new Do("Token|Foe|Other"));
        var it = Play(game, "M.O.D.O.K., Evil Intellect", "{3}{B}{B}");
        Assert.Equal(("3/5", true), (PT(game, it), Has(game, it, "Flying")));
        var (token, foe, other, mine) = (Put(game, Kind("token"), P1), Foe(game), Foe(game, name: "Other"), Mine(game));
        void Draws(PlayerId who, int count)
        {
            game.Draw(who, count);
            Settle(game);
        }
        Draws(P1, 3);
        Draws(P0, 1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Draws(P0, 1);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, token, foe, other, mine));
        Draws(P0, 3);
        Assert.Equal(Zone.Battlefield, In(game, other));
        Next(game, P1);
        Draws(P0, 2);
        Assert.Equal(Zone.Graveyard, In(game, other));
    }

    // ---- Others with what was mended ----

    [Fact]
    public void Sting_is_honed_for_each_foe()
    {
        var game = Start(new Do("Mine|P1"));
        var mine = Mine(game);
        Foe(game);
        Foe(game);
        var it = Cast(game, "Sting, Bilbo's Sword");
        Assert.Equal((2, mine), (Counters(game, it, "hone"), game.State.Object(it).AttachedTo));
        var with = Now(game, mine).Power;
        Count(game, it, "hone", 3);
        Assert.Equal(with + 3, Now(game, mine).Power);
        Count(game, it, "hone", -5);
        Assert.Equal(with - 2, Now(game, mine).Power);
    }

    [Fact]
    public void Arcbound_Worker_hands_on_its_counters_once()
    {
        var game = Start(new Do("Golem"));
        var golem = Put(game, Kind("artifact creature"), P0);
        var it = Cast(game, "Arcbound Worker");
        Count(game, it, "+1/+1", 2);
        Count(game, it, "flying", 1);
        Dies(game, it);
        Assert.Equal((3, 0), (Counters(game, golem), Counters(game, golem, "flying")));
    }

    [Fact]
    public void Dwalin_s_hone_counters_stay_on_equipment_without_abilities()
    {
        var game = Start(new Do("Bonesplitter|Dwalin, Weaponmaster"));
        var axe = Put(game, "Bonesplitter");
        var it = Cast(game, "Dwalin, Weaponmaster");
        Pay(game, axe, "{1}");
        Assert.Equal("5/1", PT(game, it));
        Cast(game, "Stop Cold");
        Assert.Equal("3/1", PT(game, it));
    }

    // ---- Corners ----

    [Fact]
    public void Relic_Putrescence_poisons_the_one_who_sacrificed_it_too()
    {
        var game = Start(new Do("Shrine of Boundless Growth"));
        var shrine = Put(game, "Shrine of Boundless Growth");
        Count(game, shrine, "charge", 1);
        Cast(game, "Relic Putrescence");
        Assert.Equal(1, Makes(game, shrine));
        Assert.Equal((Zone.Graveyard, "1:0"), (In(game, shrine), Poison(game)));
    }

    [Fact]
    public void Defiant_Greatmaw_minds_only_the_counters_you_put()
    {
        var game = Start(new Do("Second"), new Do("Defiant Greatmaw"));
        var it = Put(game, "Defiant Greatmaw");
        game.CheckStateAndTriggers();
        var second = Mine(game, 9, 9, "Second");
        Settle(game);
        var before = Minus(game, second);
        Enter(game, "Harbinger of Night", P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal((3, before + 1), (Minus(game, it), Minus(game, second)));
        Enter(game, "Soul Snuffers");
        Assert.Equal((4, before + 1), (Minus(game, it), Minus(game, second)));
    }

    [Fact]
    public void Shay_Cormac_is_paid_for_a_creature_the_spell_itself_kills()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Shay Cormac");
        var foe = Foe(game);
        Cast(game, "Shock");
        Assert.Equal((Zone.Graveyard, "3/3"), (In(game, foe), PT(game, it)));
    }

    [Fact]
    public void Saving_Grace_saves_on_after_it_is_gone()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game));
        var it = Cast(game, "Saving Grace");
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Hit(game, foe, P0, 3);
        Assert.Equal((20, 3), (Life(game), Damage(game, mine)));
    }

    [Fact]
    public void Aang_Airbending_Master_learns_from_a_token_too()
    {
        var game = Start(new Do("Token"));
        var token = Put(game, Kind("token"), P0);
        Cast(game, "Aang, Airbending Master");
        Assert.Equal((1, 0), (Of(game, P0, "experience"), On(game, "Token")));
        Assert.DoesNotContain(token, game.P0().Exile);
    }

    [Fact]
    public void Phyrexian_Obliterator_asks_for_each_source()
    {
        var game = Start(second: new Do("Plains"));
        var it = Put(game, "Phyrexian Obliterator");
        Lands(game, 5, P1, "Plains");
        var (foe, other) = (Foe(game, 1, 9), Foe(game, 2, 9, "Other"));
        Fight(game, [it], (foe, it), (other, it));
        Assert.Equal((2, 1, 1), (On(game, "Plains", P1), On(game, "Foe", P1), On(game, "Other", P1)));
    }

    [Fact]
    public void Essence_Channeler_dying_of_minus_counters_hands_on_both_kinds()
    {
        var game = Start(new Do("Mine"));
        var (mine, it) = (Mine(game, 5, 5), Put(game, "Essence Channeler"));
        Count(game, it, "+1/+1", 2);
        Count(game, it, "-1/-1", 3);
        Assert.Equal((Zone.Graveyard, "4/4"), (In(game, it), PT(game, mine)));
    }
}
