namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 050: creatures, Auras and Equipment whose size, types, colors and abilities stand or fall with a condition or a count.</summary>
public sealed class Parcel050Tests : CardPlay
{
    /// <summary>From now on this player answers so; an Aura is cast on one thing, and what it gives aims at another.</summary>
    static void Wants(Game game, string wants, PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false)
    {
        var agent = new Do(wants, no, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    static ObjectId Mine(Game game, int power = 3, int toughness = 4, string type = "Bear", string cost = "{1}{G}", string name = "Mine", params string[] keywords) =>
        Put(game, Creature(name, power, toughness, type, cost) with { Keywords = [.. keywords] }, P0);

    static ObjectId Foe(Game game, int power = 4, int toughness = 5, string type = "Ox", string cost = "{1}{G}", string name = "Foe", params string[] keywords) =>
        Put(game, Creature(name, power, toughness, type, cost) with { Keywords = [.. keywords] }, P1);

    static CardDefinition Token(CardDefinition card) => card with { IsToken = true };

    static ObjectId Hold(Game game, string card, PlayerId? who = null) => Put(game, card, who, Zone.Hand);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static ObjectId? Wearer(Game game, ObjectId id) => game.State.Object(id).AttachedTo;

    static void Untap(Game game, ObjectId id) => game.Emit(new Untapped(id));

    static void Tap(Game game, ObjectId id) => game.Emit(new Tapped(id));

    static void SetLife(Game game, PlayerId who, int life) => game.Emit(new LifeChanged(who, life - Life(game, who), "test"));

    /// <summary>An Aura cast for exactly its cost on "Mine", a 3/4 Bear, or on "Foe", a 4/5 Ox of the other player's.</summary>
    static (Game Game, ObjectId Mine, ObjectId Foe, ObjectId It) Enchant(string card, string mana, string on = "Mine", CardDefinition mine = null, CardDefinition foe = null)
    {
        var game = Start(new Do(on));
        var ours = mine is null ? Mine(game) : Put(game, mine, P0);
        var theirs = foe is null ? Foe(game) : Put(game, foe, P1);
        var it = Play(game, card, mana);
        Assert.Equal(on == "Mine" ? ours : theirs, Wearer(game, it));
        return (game, ours, theirs, it);
    }

    /// <summary>An Equipment cast, and put on "Mine", for exactly what these cost.</summary>
    static (Game Game, ObjectId Mine, ObjectId Foe, ObjectId It) Equip(string card, string mana, string equip, CardDefinition mine = null)
    {
        var game = Start(new Do("Mine"));
        var ours = mine is null ? Mine(game) : Put(game, mine, P0);
        var theirs = Foe(game);
        var it = Play(game, card, mana);
        Pay(game, it, equip, "equip {");
        Assert.Equal(ours, Wearer(game, it));
        return (game, ours, theirs, it);
    }

    static void Wear(Game game, ObjectId it, ObjectId on)
    {
        game.Emit(new Attached(it, on));
        Settle(game);
    }

    static bool Attacks(Game game, ObjectId attacker, params ObjectId[] with)
    {
        Combat(game, Step.BeginCombat, [attacker, .. with]);
        Combat(game, Step.DeclareAttackers, [attacker, .. with]);
        return game.State.Object(attacker).Attacking;
    }

    /// <summary>Attackers declared and these blocks asked for; which happened, by the blockers' names.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "an attacker didn't attack"));
        return string.Join(" ", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    /// <summary>Which of these could each block the attacker alone, asked in a combat of its own.</summary>
    static string CouldBlock(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        var able = new List<string>();
        foreach (var blocker in blockers)
        {
            if (Blocks(game, [attacker], (blocker, attacker)) is { Length: > 0 } name)
                able.Add(name);
            game.Emit(new CombatEnded());
            Untap(game, attacker);
        }
        return string.Join(" ", able);
    }

    static ObjectId Alternatively(Game game, string card, string mana)
    {
        var it = Hold(game, card);
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && x.Alternative != -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        return it;
    }

    static string Made(Game game, PlayerId? of = null) => string.Join("|", Tokens(game, of).Select(x => $"{Looks(game, x.Id)} {string.Join(" ", Now(game, x.Id).Keywords)}".Trim()));

    [Fact]
    public void Ivory_Guardians_grow_together_by_a_nontoken_red_permanent_of_an_opponent()
    {
        var game = Start();
        var mine = Play(game, "Ivory Guardians", "{4}{W}{W}");
        var theirs = Put(game, "Ivory Guardians", P1);
        Assert.Equal(("3/3", "3/3"), (PT(game, mine), PT(game, theirs)));
        Put(game, Token(Creature("Goblin", cost: "{R}")), P1);
        Assert.Equal(("3/3", "3/3"), (PT(game, mine), PT(game, theirs)));
        Put(game, Creature("Red", cost: "{R}"), P0);
        Assert.Equal(("4/4", "4/4"), (PT(game, mine), PT(game, theirs)));
        Put(game, Creature("Red", cost: "{R}"), P1); Put(game, Creature("Red", cost: "{R}"), P1);
        Assert.Equal(("5/5", "5/5"), (PT(game, mine), PT(game, theirs)));
        Wants(game, "Ivory Guardians");
        Cast(game, "Lightning Bolt");
        Assert.Equal((0, 0), (Damage(game, mine), Damage(game, theirs)));
    }

    [Theory]
    [InlineData("Mountain", "3/2")]
    [InlineData("Stomping Ground", "2/2")]
    [InlineData("Forest", "2/2")]
    public void Goblin_Shrine_strengthens_goblins_from_a_basic_mountain_and_burns_them_as_it_leaves(string land, string size)
    {
        var game = Start(new Do(land));
        Put(game, land, P1);
        var (mine, theirs, bear) = (Mine(game, 2, 2, "Goblin"), Foe(game, 2, 2, "Goblin"), Mine(game, 2, 2));
        var it = Play(game, "Goblin Shrine", "{1}{R}{R}");
        Assert.Equal((size, size, "2/2"), (PT(game, mine), PT(game, theirs), PT(game, bear)));
        Dies(game, it);
        Assert.Equal((1, 1, 0), (Damage(game, mine), Damage(game, theirs), Damage(game, bear)));
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Sliver_Legion_gives_each_sliver_as_much_as_there_are_others()
    {
        var game = Start();
        var it = Play(game, "Sliver Legion", "{W}{U}{B}{R}{G}");
        Assert.Equal("7/7", PT(game, it));
        var (mine, theirs, bear) = (Mine(game, 1, 1, "Sliver"), Foe(game, 1, 1, "Sliver"), Mine(game));
        Assert.Equal(("9/9", "3/3", "3/3", "3/4"), (PT(game, it), PT(game, mine), PT(game, theirs), PT(game, bear)));
        Dies(game, theirs);
        Assert.Equal(("8/8", "2/2"), (PT(game, it), PT(game, mine)));
    }

    [Fact]
    public void Black_Scarab_keeps_black_blockers_off_and_grows_by_an_opponents_black_permanent()
    {
        var (game, mine, foe, _) = Enchant("Black Scarab", "{W}");
        Assert.Equal("3/4", PT(game, mine));
        Mine(game, cost: "{B}");
        Assert.Equal("3/4", PT(game, mine));
        var black = Foe(game, cost: "{B}", name: "Black");
        Assert.Equal("5/6", PT(game, mine));
        Assert.Equal("Foe", CouldBlock(game, mine, black, foe));
    }

    [Fact]
    public void Bravado_counts_the_other_creatures_of_its_own_controller()
    {
        var (game, mine, foe, it) = Enchant("Bravado", "{1}{R}");
        Assert.Equal("3/4", PT(game, mine));
        Mine(game); Mine(game);
        Assert.Equal("5/6", PT(game, mine));
        Wear(game, it, foe);
        Assert.Equal("7/8", PT(game, foe));
    }

    [Fact]
    public void Stoneforge_Masterwork_counts_your_others_that_share_a_creature_type_once_each()
    {
        var (game, mine, _, _) = Equip("Stoneforge Masterwork", "{1}", "{2}", Creature("Mine", 1, 1) with { Subtypes = ["Human", "Shaman"] });
        Assert.Equal("1/1", PT(game, mine));
        Mine(game, type: "Human"); Mine(game, type: "Shaman"); Mine(game, type: "Elf"); Foe(game, type: "Human");
        Assert.Equal("3/3", PT(game, mine));
        Put(game, Creature("Both") with { Subtypes = ["Human", "Shaman"] }, P0);
        Assert.Equal("4/4", PT(game, mine));
    }

    [Fact]
    public void Ancestral_Mask_counts_the_other_enchantments_of_everybody_twice()
    {
        var (game, mine, _, _) = Enchant("Ancestral Mask", "{2}{G}");
        Assert.Equal("3/4", PT(game, mine));
        Put(game, Thing("Ours", "{1}", "Enchantment"), P0); Put(game, Thing("Theirs", "{1}", "Enchantment"), P1); Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Assert.Equal("7/8", PT(game, mine));
    }

    [Fact]
    public void Gleam_of_Authority_counts_the_counters_on_your_other_creatures_and_bolsters()
    {
        var (game, mine, foe, _) = Enchant("Gleam of Authority", "{1}{W}");
        Assert.Equal(("3/4", true), (PT(game, mine), Has(game, mine, "Vigilance")));
        var small = Mine(game, 1, 1, name: "Small");
        Count(game, mine, "+1/+1", 1); Count(game, foe, "+1/+1", 2);
        Assert.Equal("4/5", PT(game, mine));
        Count(game, small, "+1/+1", 2); Count(game, small, "charge", 1);
        Assert.Equal("6/7", PT(game, mine));
        Pay(game, mine, "{W}{T}", "bolster");
        Assert.Equal((3, 1, 2, "7/8"), (Counters(game, small), Counters(game, mine), Counters(game, foe), PT(game, mine)));
    }

    [Fact]
    public void Malefic_Scythe_gathers_a_soul_each_time_its_bearer_dies()
    {
        var (game, mine, foe, it) = Equip("Malefic Scythe", "{1}{B}", "{1}");
        Assert.Equal((1, "4/5"), (Counters(game, it, "soul"), PT(game, mine)));
        Dies(game, foe);
        Assert.Equal(1, Counters(game, it, "soul"));
        Dies(game, mine);
        Assert.Equal(2, Counters(game, it, "soul"));
        var next = Mine(game);
        Pay(game, it, "{1}", "equip");
        Assert.Equal("5/6", PT(game, next));
    }

    [Fact]
    public void Alpha_Status_counts_each_other_creature_that_shares_a_type_whoever_has_it()
    {
        var (game, mine, _, _) = Enchant("Alpha Status", "{2}{G}", mine: Creature("Mine", 1, 1) with { Subtypes = ["Human", "Shaman"] });
        Assert.Equal("1/1", PT(game, mine));
        Mine(game, type: "Elf"); Foe(game, type: "Human"); Put(game, Creature("Both") with { Subtypes = ["Human", "Shaman"] }, P0);
        Assert.Equal("5/5", PT(game, mine));
    }

    [Fact]
    public void Gavel_of_the_Righteous_is_charged_in_your_combats_and_equips_for_mana_or_a_counter()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Gavel of the Righteous", "{2}");
        Assert.False(Offered(game, it, "{2}", "equip"));
        Pay(game, it, "{3}", "equip");
        Assert.Equal((mine, "3/4"), (Wearer(game, it), PT(game, mine)));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((1, "4/5"), (Counters(game, it, "charge"), PT(game, mine)));
        Next(game, P1); Combat(game, Step.BeginCombat, []);
        Assert.Equal(1, Counters(game, it, "charge"));
        Next(game, P0);
        Count(game, it, "charge", 1); Count(game, it, "oil", 1);
        Assert.Equal(("6/7", false), (PT(game, mine), Has(game, mine, "DoubleStrike")));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("7/8", true), (PT(game, mine), Has(game, mine, "DoubleStrike")));
        var other = Mine(game, name: "Other");
        Combat(game, Step.Main2, []);
        Wants(game, "Other");
        Assert.True(Offered(game, it, "", "equip"));
        game.Take(Abilities(game, it).First(x => x.Text.Contains("equip", StringComparison.OrdinalIgnoreCase)), P0); Settle(game);
        Assert.Equal((other, 3, "6/7", "3/4"), (Wearer(game, it), Counters(game, it, "charge") + Counters(game, it, "oil"), PT(game, other), PT(game, mine)));
    }

    [Fact]
    public void Righteous_Authority_counts_the_hand_of_the_enchanted_creatures_controller_and_lets_that_player_draw()
    {
        var (game, _, foe, _) = Enchant("Righteous Authority", "{3}{W}{U}", "Foe");
        Hold(game, "Plains");
        Assert.Equal("4/5", PT(game, foe));
        Hold(game, "Plains", P1); Hold(game, "Plains", P1);
        Assert.Equal("6/7", PT(game, foe));
        Begin(game, Step.Draw);
        Assert.Equal((1, 2), (Hand(game), Hand(game, P1)));
        Begin(game, Step.Draw, P1);
        Assert.Equal((1, 3, "7/8"), (Hand(game), Hand(game, P1), PT(game, foe)));
    }

    [Fact]
    public void Empyrial_Armor_counts_your_own_hand()
    {
        var (game, mine, foe, it) = Enchant("Empyrial Armor", "{1}{W}{W}");
        Hold(game, "Plains", P1);
        Assert.Equal("3/4", PT(game, mine));
        Hold(game, "Plains"); Hold(game, "Plains");
        Assert.Equal("5/6", PT(game, mine));
        Wear(game, it, foe);
        Assert.Equal("6/7", PT(game, foe));
    }

    [Theory]
    [InlineData("{W}{U}{B}", "6/7")]
    [InlineData("{2}{G}{G}", "4/5")]
    [InlineData("{3}", "3/4")]
    public void Blessing_of_the_Nephilim_counts_the_colors_of_the_creature(string cost, string size)
    {
        var (game, mine, _, _) = Enchant("Blessing of the Nephilim", "{W}", mine: Creature("Mine", 3, 4, cost: cost));
        Assert.Equal(size, PT(game, mine));
    }

    [Fact]
    public void Gravitational_Shift_lifts_the_flyers_and_weighs_the_others_down()
    {
        var game = Start();
        var (mine, foe, bird, theirs) = (Mine(game), Foe(game), Mine(game, keywords: "Flying"), Foe(game, keywords: "Flying"));
        Play(game, "Gravitational Shift", "{3}{U}{U}");
        Assert.Equal(("1/4", "2/5", "5/4", "6/5"), (PT(game, mine), PT(game, foe), PT(game, bird), PT(game, theirs)));
    }

    [Fact]
    public void Watchdog_untapped_weakens_all_that_attack_you_and_must_block()
    {
        var game = Start();
        var (foe, other, home, mine) = (Foe(game), Foe(game), Foe(game), Mine(game));
        var it = Play(game, "Watchdog", "{3}");
        Assert.True(Attacks(game, mine));
        Assert.Equal("3/4", PT(game, mine));
        game.Emit(new CombatEnded());
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [foe, other]);
        Assert.Equal(("3/5", "3/5", "4/5"), (PT(game, foe), PT(game, other), PT(game, home)));
        Assert.True(game.State.Object(it).Blocks(foe) || game.State.Object(it).Blocks(other), "it didn't block");
        Tap(game, it);
        Assert.Equal(("4/5", "4/5"), (PT(game, foe), PT(game, other)));
    }

    [Fact]
    public void Syndicate_Infiltrator_wants_five_different_mana_values_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Syndicate Infiltrator", "{2}{U}{B}");
        foreach (var cost in new[] { "{1}", "{2}", "{1}{U}", "{3}", "{5}" })
            Put(game, Creature("Card", cost: cost), P0, Zone.Graveyard);
        Put(game, "Forest", P1, Zone.Graveyard);
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Flying")));
        Put(game, "Forest", P0, Zone.Graveyard);
        Assert.Equal("5/5", PT(game, it));
    }

    [Fact]
    public void Ruthless_Cullblade_grows_when_an_opponent_has_ten_life_or_less()
    {
        var game = Start();
        var it = Play(game, "Ruthless Cullblade", "{1}{B}");
        SetLife(game, P0, 5); SetLife(game, P1, 11);
        Assert.Equal("2/1", PT(game, it));
        SetLife(game, P1, 10);
        Assert.Equal("4/2", PT(game, it));
    }

    [Theory]
    [InlineData("Crash of Rhino Beetles", "{4}{G}", 10, "5/5", "15/15")]
    [InlineData("Vortex Runner", "{2}{U}", 8, "2/3", "3/3")]
    public void Ten_or_eight_lands_of_yours_make_it_bigger(string card, string mana, int lands, string without, string with)
    {
        var game = Start();
        var (foe, it) = (Foe(game), Play(game, card, mana));
        Put(game, "Forest", P1);
        for (var i = 1; i < lands; i++) Put(game, "Forest");
        Assert.Equal(without, PT(game, it));
        Assert.Equal("Foe", CouldBlock(game, it, foe));
        Put(game, "Forest");
        Assert.Equal(with, PT(game, it));
        Assert.Equal(card == "Vortex Runner" ? "" : "Foe", CouldBlock(game, it, foe));
        Assert.Equal(card != "Vortex Runner", Has(game, it, "Trample"));
    }

    [Fact]
    public void Vexing_Beetle_resists_a_counterspell_and_grows_while_no_opponent_has_a_creature()
    {
        var game = Start(null, new Do("Vexing Beetle"));
        var it = Play(game, "Vexing Beetle", "{4}{G}", settle: false);
        Cast(game, "Counterspell", P1);
        Mine(game);
        Assert.Equal((Zone.Battlefield, "6/6"), (In(game, it), PT(game, it)));
        var foe = Foe(game);
        Assert.Equal("3/3", PT(game, it));
        Dies(game, foe);
        Assert.Equal("6/6", PT(game, it));
    }

    [Fact]
    public void Beasts_of_Bogardan_grow_by_an_opponents_nontoken_white_permanent()
    {
        var game = Start(new Do("Beasts of Bogardan"));
        var it = Play(game, "Beasts of Bogardan", "{4}{R}");
        Put(game, Token(Creature("Soldier", cost: "{W}")), P1); Put(game, Creature("White", cost: "{W}"), P0);
        Assert.Equal("3/3", PT(game, it));
        Put(game, Thing("Light", "{W}", "Enchantment"), P1);
        Assert.Equal("4/4", PT(game, it));
        Cast(game, "Lightning Bolt");
        Assert.Equal(0, Damage(game, it));
    }

    [Theory]
    [InlineData("Skyshroud Elite", "{G}", "1/1", "2/3", "Forest", "Stomping Ground")]
    [InlineData("Radiant Essence", "{1}{G}{W}", "2/3", "3/5", "Savannah Lions", "Dark Ritual Altar")]
    public void It_grows_by_what_an_opponent_controls(string card, string mana, string without, string with, string wrong, string right)
    {
        var game = Start();
        var it = Play(game, card, mana);
        CardDefinition Of(string name) => name switch { "Savannah Lions" => Creature(name, cost: "{W}"), "Dark Ritual Altar" => Thing(name, "{B}", "Artifact"), _ => Named(name) };
        Put(game, Of(right), P0); Put(game, Of(wrong), P1);
        Assert.Equal(without, PT(game, it));
        Put(game, Of(right), P1);
        Assert.Equal(with, PT(game, it));
    }

    [Fact]
    public void Ashenmoor_Cohort_grows_by_another_black_creature_of_yours()
    {
        var game = Start();
        var it = Play(game, "Ashenmoor Cohort", "{5}{B}");
        Foe(game, cost: "{B}"); Mine(game); Put(game, Thing("Altar", "{B}", "Artifact"), P0);
        Assert.Equal("4/3", PT(game, it));
        Mine(game, cost: "{B}{W}");
        Assert.Equal("5/4", PT(game, it));
    }

    [Theory]
    [InlineData("Angrath's Ambusher", "{2}{B}", "2/3", "4/3", "Angrath, the Flame-Chained", "Jace Beleren")]
    [InlineData("Rowan's Battleguard", "{3}{R}", "3/3", "6/3", "Rowan Kenrith", "Jace Beleren")]
    [InlineData("Jace's Sentinel", "{1}{U}", "1/3", "2/3", "Jace Beleren", "Rowan Kenrith")]
    public void It_is_stronger_beside_its_own_planeswalker(string card, string mana, string without, string with, string walker, string other)
    {
        var game = Start();
        var (foe, it) = (Foe(game), Play(game, card, mana));
        Put(game, walker, P1); Put(game, other);
        Assert.Equal((without, card[0] == 'R'), (PT(game, it), Has(game, it, "FirstStrike")));
        Assert.Equal("Foe", CouldBlock(game, it, foe));
        Put(game, walker);
        Assert.Equal(with, PT(game, it));
        Assert.Equal(card[0] == 'J' ? "" : "Foe", CouldBlock(game, it, foe));
    }

    [Theory]
    [InlineData("{W}", "1/1")]
    [InlineData("{U}", "1/1")]
    [InlineData("{B}{R}{G}", "2/2")]
    public void Skittish_Kavu_fears_an_opponents_white_or_blue_creature(string cost, string size)
    {
        var game = Start();
        var it = Play(game, "Skittish Kavu", "{1}{R}");
        Mine(game, cost: "{W}{U}"); Put(game, Thing("Light", "{W}", "Enchantment"), P1);
        Assert.Equal("2/2", PT(game, it));
        Foe(game, cost: cost);
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Kavu_Runner_is_hasty_while_no_opponent_has_a_white_or_blue_creature()
    {
        var game = Start();
        Mine(game, cost: "{W}");
        var it = Play(game, "Kavu Runner", "{3}{R}");
        Assert.True(Has(game, it, "Haste"));
        Foe(game, cost: "{U}");
        Assert.False(Has(game, it, "Haste"));
    }

    [Fact]
    public void Champions_Drake_grows_by_a_creature_with_three_level_counters()
    {
        var game = Start();
        var it = Play(game, "Champion's Drake", "{1}{U}");
        var (mine, other, foe) = (Mine(game), Mine(game), Foe(game));
        Count(game, mine, "level", 2); Count(game, other, "level", 1); Count(game, other, "+1/+1", 3); Count(game, foe, "level", 3);
        Assert.Equal(("1/1", true), (PT(game, it), Has(game, it, "Flying")));
        Count(game, mine, "level", 1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData("Island")]
    [InlineData("Irrigated Farmland")]
    [InlineData("Merfolk")]
    public void Kumenas_Speaker_grows_once_by_another_merfolk_or_an_island(string with)
    {
        var game = Start();
        var it = Play(game, "Kumena's Speaker", "{G}");
        Put(game, "Island", P1); Foe(game, type: "Merfolk"); Put(game, "Forest");
        Assert.Equal("1/1", PT(game, it));
        if (with == "Merfolk") Mine(game, type: "Merfolk"); else Put(game, with);
        Assert.Equal("2/2", PT(game, it));
        Put(game, "Island"); Mine(game, type: "Merfolk");
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Scoria_Cat_is_big_while_you_control_no_untapped_land()
    {
        var game = Start();
        var it = Play(game, "Scoria Cat", "{3}{R}{R}");
        Put(game, "Forest", P1);
        Assert.Equal("6/6", PT(game, it));
        var land = Put(game, "Mountain");
        Assert.Equal("3/3", PT(game, it));
        Tap(game, land);
        Assert.Equal("6/6", PT(game, it));
    }

    [Fact]
    public void Briarbridge_Tracker_investigates_and_is_stronger_while_you_control_a_token()
    {
        var game = Start();
        var it = Play(game, "Briarbridge Tracker", "{2}{G}");
        Assert.Equal(("Colorless Artifact Clue", "4/3", true), (Made(game), PT(game, it), Has(game, it, "Vigilance")));
        Put(game, Token(Bear), P1);
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 0, "2/3"), (Hand(game), Tokens(game).Count, PT(game, it)));
    }

    [Fact]
    public void Formation_Breaker_grows_by_any_counter_on_a_creature_of_yours_and_small_ones_cant_block_it()
    {
        var game = Start();
        var it = Play(game, "Formation Breaker", "{1}{G}");
        var (small, even, mine) = (Foe(game, 1, 1, name: "Small"), Foe(game, 2, 2, name: "Even"), Mine(game));
        Count(game, even, "charge", 1); Count(game, Put(game, "Sol Ring"), "charge", 1);
        Assert.Equal("2/1", PT(game, it));
        Assert.Equal("Even", CouldBlock(game, it, small, even));
        Count(game, mine, "stun", 1);
        Assert.Equal("3/3", PT(game, it));
        Assert.Equal("", CouldBlock(game, it, small, even));
        Count(game, mine, "stun", -1); Count(game, it, "charge", 1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Gorilla_Titan_is_huge_while_your_graveyard_is_empty()
    {
        var game = Start();
        var it = Play(game, "Gorilla Titan", "{3}{G}{G}");
        Put(game, Bear, P1, Zone.Graveyard);
        Assert.Equal(("8/8", true), (PT(game, it), Has(game, it, "Trample")));
        Put(game, "Forest", P0, Zone.Graveyard);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Swimmer_in_Nightmares_wants_ten_cards_in_one_graveyard_and_an_Ashiok()
    {
        var game = Start();
        var (foe, it) = (Foe(game), Play(game, "Swimmer in Nightmares", "{2}{U}"));
        for (var i = 0; i < 9; i++) { Put(game, Bear, P0, Zone.Graveyard); Put(game, Bear, P1, Zone.Graveyard); }
        Put(game, "Ashiok, Nightmare Weaver", P1);
        Assert.Equal(("1/4", "Foe"), (PT(game, it), CouldBlock(game, it, foe)));
        Put(game, Bear, P1, Zone.Graveyard);
        Assert.Equal("4/4", PT(game, it));
        Put(game, Bear, P0, Zone.Graveyard);
        Assert.Equal("4/4", PT(game, it));
        Put(game, "Ashiok, Nightmare Weaver");
        Assert.Equal("", CouldBlock(game, it, foe));
    }

    [Theory]
    [InlineData(0, 0, "4/3")]
    [InlineData(2, 2, "4/3")]
    [InlineData(2, 1, "7/6")]
    [InlineData(1, 2, "4/3")]
    public void Okina_Nightwatch_grows_while_you_have_more_cards_in_hand(int mine, int theirs, string size)
    {
        var game = Start();
        var it = Play(game, "Okina Nightwatch", "{4}{G}");
        for (var i = 0; i < mine; i++) Hold(game, "Forest");
        for (var i = 0; i < theirs; i++) Hold(game, "Forest", P1);
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Thresher_Lizard_grows_with_one_card_in_hand_or_none()
    {
        var game = Start();
        var it = Play(game, "Thresher Lizard", "{2}{R}");
        Hold(game, "Forest", P1); Hold(game, "Forest", P1);
        Assert.Equal("4/4", PT(game, it));
        Hold(game, "Forest");
        Assert.Equal("4/4", PT(game, it));
        Hold(game, "Forest");
        Assert.Equal("3/2", PT(game, it));
    }

    [Fact]
    public void Slickshot_Vault_Buster_is_stronger_in_a_turn_you_committed_a_crime()
    {
        var game = Start(new Do("Mine"), new Do("P0"));
        var mine = Mine(game);
        var it = Play(game, "Slickshot Vault-Buster", "{2}{U}");
        Cast(game, "Shock"); Cast(game, "Shock", P1);
        Assert.Equal(("1/4", true, 2), (PT(game, it), Has(game, it, "Vigilance"), Damage(game, mine)));
        Wants(game, "P1");
        Cast(game, "Shock", settle: false);
        Assert.Equal("3/4", PT(game, it));
        Settle(game); Next(game, P1);
        Assert.Equal("1/4", PT(game, it));
        Put(game, Bear, P1, Zone.Graveyard); Wants(game, "Test Bear");
        Cast(game, "Cremate");
        Assert.Equal("3/4", PT(game, it));
    }

    [Fact]
    public void Bristlebane_Outrider_is_stronger_when_another_creature_of_yours_entered_and_weak_ones_cant_block_it()
    {
        var game = Start();
        Mine(game); Next(game, P1); Next(game, P0);
        var it = Play(game, "Bristlebane Outrider", "{3}{G}");
        var (weak, strong) = (Foe(game, 2, 9, name: "Weak"), Foe(game, 3, 3, name: "Strong"));
        Put(game, "Forest");
        Assert.Equal(("3/5", "Strong"), (PT(game, it), CouldBlock(game, it, weak, strong)));
        Mine(game);
        Assert.Equal("5/5", PT(game, it));
        Next(game, P1);
        Assert.Equal("3/5", PT(game, it));
    }

    [Fact]
    public void Saddled_Rimestag_remembers_the_other_creature_that_entered_before_it_and_left()
    {
        var game = Start();
        Foe(game);
        var first = Play(game, "Saddled Rimestag", "{1}{G}");
        Assert.Equal("2/2", PT(game, first));
        Next(game, P1); Next(game, P0);
        Dies(game, Mine(game));
        var second = Play(game, "Saddled Rimestag", "{1}{G}");
        Mine(game);
        Assert.Equal(("4/4", "4/4"), (PT(game, first), PT(game, second)));
        Next(game, P1);
        Assert.Equal(("2/2", "2/2"), (PT(game, first), PT(game, second)));
    }

    [Fact]
    public void Brightspear_Zealot_counts_itself_among_the_spells_of_the_turn()
    {
        var game = Start(null, new Do("P0"));
        var it = Play(game, "Brightspear Zealot", "{2}{W}");
        Cast(game, "Shock", P1); Cast(game, "Shock", P1);
        Assert.Equal(("2/4", true), (PT(game, it), Has(game, it, "Vigilance")));
        Cast(game, "Ornithopter", settle: false);
        Assert.Equal("4/4", PT(game, it));
        Settle(game); Next(game, P1);
        Assert.Equal("2/4", PT(game, it));
    }

    [Theory]
    [InlineData("Divination", "3/2")]
    [InlineData("Reach Through Mists", "1/2")]
    public void Eyekite_is_stronger_when_two_cards_were_drawn_also_before_it_came(string draws, string size)
    {
        var game = Start();
        Cast(game, draws); Cast(game, "Reach Through Mists", P1); Cast(game, "Reach Through Mists", P1);
        var it = Play(game, "Eyekite", "{1}{U}");
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    [Fact]
    public void Homarid_ebbs_and_flows_with_its_tide_counters()
    {
        var game = Start();
        var it = Play(game, "Homarid", "{2}{U}");
        Assert.Equal((1, "1/1"), (Counters(game, it, "tide"), PT(game, it)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(1, Counters(game, it, "tide"));
        foreach (var (counters, size) in new[] { (2, "2/2"), (3, "3/3"), (0, "2/2"), (1, "1/1") })
        {
            Begin(game, Step.Upkeep);
            Assert.Equal((counters, size), (Counters(game, it, "tide"), PT(game, it)));
        }
    }

    [Fact]
    public void Intrepid_Ace_is_stronger_out_of_combat()
    {
        var game = Start();
        var it = Play(game, "Intrepid Ace", "{R}");
        var foe = Foe(game);
        Assert.Equal("4/1", PT(game, it));
        Assert.True(Attacks(game, it));
        Assert.Equal("2/1", PT(game, it));
        game.Emit(new CombatEnded());
        Assert.Equal("4/1", PT(game, it));
        Untap(game, it); Next(game, P1);
        Assert.Equal("Intrepid Ace", Blocks(game, [foe], (it, foe)));
        Assert.Equal("2/1", PT(game, it));
    }

    [Fact]
    public void First_Time_Flyer_grows_by_a_lesson_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "First-Time Flyer", "{1}{U}");
        Put(game, "Environmental Sciences", P1, Zone.Graveyard); Put(game, "Divination", P0, Zone.Graveyard);
        Assert.Equal(("1/2", true), (PT(game, it), Has(game, it, "Flying")));
        Put(game, "Environmental Sciences", P0, Zone.Graveyard);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData("Clue")]
    [InlineData("Food")]
    [InlineData("Treasure")]
    public void The_Third_Doctor_makes_the_token_you_choose_and_counts_noncreature_tokens(string token)
    {
        var game = Start(new Do(says: token));
        var it = Play(game, "The Third Doctor", "{2}{G}{U}");
        Assert.Equal(($"Colorless Artifact {token}", "3/3", true), (Made(game), PT(game, it), Has(game, it, "Trample")));
        Put(game, Token(Bear), P0); Put(game, Token(Thing("Rock", "{1}", "Artifact")), P1); Put(game, "Sol Ring");
        Assert.Equal("3/3", PT(game, it));
        Put(game, Token(Thing("Rock", "{1}", "Artifact")), P0);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Skycat_Sovereign_counts_your_other_flyers_and_makes_them()
    {
        var game = Start();
        var it = Play(game, "Skycat Sovereign", "{W}{U}");
        Mine(game); Foe(game, keywords: "Flying");
        Assert.Equal("1/1", PT(game, it));
        Pay(game, it, "{2}{W}{U}");
        Assert.Equal(("1/1 White Creature Bird Cat Flying", "2/2", true), (Made(game), PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void High_Sentinels_of_Arashin_count_your_other_creatures_with_a_counter_and_put_them_there()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "High Sentinels of Arashin", "{3}{W}");
        Count(game, it, "+1/+1", 1); Count(game, foe, "+1/+1", 1); Count(game, mine, "charge", 1);
        Assert.Equal(("4/5", true), (PT(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{3}{W}");
        Assert.Equal((1, "5/6"), (Counters(game, mine), PT(game, it)));
        Pay(game, it, "{3}{W}");
        Assert.Equal((2, "5/6"), (Counters(game, mine), PT(game, it)));
    }

    [Fact]
    public void Walker_of_the_Wastes_counts_your_lands_named_Wastes()
    {
        var game = Start();
        var held = Hold(game, "Walker of the Wastes");
        Assert.False(Castable(game, held, "{W}{U}{B}{R}{G}"));
        var it = Play(game, "Walker of the Wastes", "{5}");
        Put(game, "Wastes", P1); Put(game, "Forest");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Trample")));
        Put(game, "Wastes"); Put(game, "Wastes");
        Assert.Equal("6/6", PT(game, it));
    }

    [Fact]
    public void Copperhoof_Vorrac_counts_the_untapped_permanents_of_your_opponents()
    {
        var game = Start();
        var it = Play(game, "Copperhoof Vorrac", "{3}{G}{G}");
        Mine(game); Put(game, "Forest");
        Assert.Equal("2/2", PT(game, it));
        Foe(game); Put(game, "Sol Ring", P1); var land = Put(game, "Plains", P1);
        Assert.Equal("5/5", PT(game, it));
        Tap(game, land);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Aura_Gnarlid_counts_every_aura_and_smaller_ones_cant_block_it()
    {
        var game = Start();
        var it = Play(game, "Aura Gnarlid", "{2}{G}");
        var (small, three) = (Foe(game, 1, 1, name: "Small"), Foe(game, 3, 3, name: "Three"));
        Assert.Equal(("2/2", "Three"), (PT(game, it), CouldBlock(game, it, small, three)));
        Wear(game, Put(game, "Dust Corona"), small); Wear(game, Put(game, "Pacifism", P1), small); Put(game, Thing("Plain", "{1}", "Enchantment"), P0);
        Assert.Equal("4/4", PT(game, it));
        Assert.Equal("", CouldBlock(game, it, three));
    }

    [Fact]
    public void Xande_Dark_Mage_counts_the_noncreature_nonland_cards_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Xande, Dark Mage", "{2}{U}{B}");
        foreach (var card in new[] { "Shock", "Sol Ring", "Forest", "Ornithopter" }) Put(game, card, P0, Zone.Graveyard);
        Put(game, "Shock", P1, Zone.Graveyard);
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Menace")));
    }

    [Fact]
    public void Wight_of_Precinct_Six_counts_the_creature_cards_in_your_opponents_graveyards()
    {
        var game = Start();
        var it = Play(game, "Wight of Precinct Six", "{1}{B}");
        Put(game, Bear, P0, Zone.Graveyard); Put(game, "Shock", P1, Zone.Graveyard);
        Assert.Equal("1/1", PT(game, it));
        Put(game, Bear, P1, Zone.Graveyard); Put(game, "Ornithopter", P1, Zone.Graveyard);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Vile_Manifestation_counts_cards_with_any_cycling_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Vile Manifestation", "{1}{B}");
        Put(game, "Shock", P0, Zone.Graveyard); Put(game, "Ash Barrens", P1, Zone.Graveyard);
        Assert.Equal("0/4", PT(game, it));
        Put(game, "Ash Barrens", P0, Zone.Graveyard);
        Assert.Equal("1/4", PT(game, it));
        var held = Hold(game, "Vile Manifestation");
        Pay(game, held, "{2}", "cycling");
        Assert.Equal((Zone.Graveyard, 1, "2/4"), (In(game, held), Hand(game), PT(game, it)));
    }

    [Fact]
    public void Nyxathid_shrinks_by_the_hand_of_the_chosen_opponent()
    {
        var game = Start();
        var it = Play(game, "Nyxathid", "{1}{B}{B}");
        Hold(game, "Forest"); Hold(game, "Forest");
        Assert.Equal("7/7", PT(game, it));
        Hold(game, "Plains", P1); Hold(game, "Plains", P1); Hold(game, "Plains", P1);
        Assert.Equal("4/4", PT(game, it));
        game.Emit(new ControlChanged(it, P1));
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Enemy_of_Enlightenment_shrinks_by_your_opponents_hands_and_everybody_discards()
    {
        var game = Start();
        var it = Play(game, "Enemy of Enlightenment", "{5}{B}");
        Hold(game, "Forest"); Hold(game, "Forest"); Hold(game, "Plains", P1); Hold(game, "Plains", P1); Hold(game, "Plains", P1);
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((2, 3), (Hand(game), Hand(game, P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal((1, 2, "3/3"), (Hand(game), Hand(game, P1), PT(game, it)));
    }

    [Theory]
    [InlineData("Sacred Excavation", Zone.Hand)]
    [InlineData("Herald of the Forgotten", Zone.Battlefield)]
    public void A_card_with_typecycling_is_one_with_cycling(string card, Zone to)
    {
        var game = Start(new Do("Ash Barrens|Shock|Sol Ring"));
        var (barrens, ring) = (Put(game, "Ash Barrens", P0, Zone.Graveyard), Put(game, "Sol Ring", P0, Zone.Graveyard));
        Cast(game, card);
        Assert.Equal((to, Zone.Graveyard), (In(game, barrens), In(game, ring)));
    }

    /// <summary>Casts a card face down for {3} and turns it up for its morph cost.</summary>
    static ObjectId Morphed(Game game, string name, string morph)
    {
        var card = Hold(game, name);
        Pool(game, "{3}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((true, "2/2"), (game.State.Object(card).FaceDown, PT(game, card)));
        Pool(game, morph);
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == card), P0);
        Settle(game);
        Assert.Equal((false, 0), (game.State.Object(card).FaceDown, game.P0().Pool.Total));
        return card;
    }

    [Theory]
    [InlineData(false, 17, 4)]
    [InlineData(true, 13, 0)]
    public void Weathered_Bodyguards_take_the_damage_of_unblocked_creatures(bool tapped, int life, int damage)
    {
        var game = Start();
        var it = Morphed(game, "Weathered Bodyguards", "{3}{W}");
        Assert.Equal("2/5", PT(game, it));
        var (blocker, foe, trampler) = (Mine(game, 1, 1), Foe(game), Foe(game, keywords: "Trample"));
        if (tapped) Tap(game, it);
        Next(game, P1);
        Fight(game, [foe, trampler], (blocker, trampler));
        Assert.Equal((life, damage), (Life(game), Damage(game, it)));
        Hit(game, foe, P0, 2, combat: false);
        Assert.Equal(life - 2, Life(game));
    }

    [Fact]
    public void Weathered_Bodyguards_can_be_cast_face_up()
    {
        var game = Start();
        Assert.Equal("2/5", PT(game, Play(game, "Weathered Bodyguards", "{5}{W}")));
    }

    [Fact]
    public void Martyrs_of_Korlis_untapped_take_what_artifacts_deal_to_you()
    {
        var game = Start(null, new Do("P0"));
        var it = Play(game, "Martyrs of Korlis", "{3}{W}{W}");
        var (rod, golem, foe) = (Put(game, "Rod of Ruin", P1), Put(game, Creature("Golem", 2, 2) with { Types = ["Artifact", "Creature"] }, P1), Foe(game));
        Use(game, rod, "", P1);
        Assert.Equal((20, 1), (Life(game), Damage(game, it)));
        Next(game, P1);
        Fight(game, [golem, foe]);
        Assert.Equal((16, 2), (Life(game), Damage(game, it)));
        Tap(game, it); Untap(game, rod);
        Use(game, rod, "", P1);
        Assert.Equal((15, 2), (Life(game), Damage(game, it)));
        Untap(game, it);
        Hit(game, rod, P1, 1, combat: false);
        Assert.Equal((19, 2), (Life(game, P1), Damage(game, it)));
    }

    [Fact]
    public void Ichthyomorphosis_makes_a_blue_fish_without_abilities_that_stays_an_artifact()
    {
        var (game, _, foe, it) = Enchant("Ichthyomorphosis", "{2}{U}", "Foe", foe: Creature("Foe", 4, 5, "Golem", "{R}") with { Types = ["Artifact", "Creature"], Keywords = ["Flying"] });
        Assert.Equal(("0/1 Blue Artifact Creature Fish", false), (Looks(game, foe), Has(game, foe, "Flying")));
        Count(game, foe, "+1/+1", 1);
        Assert.Equal("1/2", PT(game, foe));
        Dies(game, it);
        Assert.Equal(("5/6 Red Artifact Creature Golem", true), (Looks(game, foe), Has(game, foe, "Flying")));
        var (other, _, tim, _) = Enchant("Ichthyomorphosis", "{2}{U}", "Prodigal Sorcerer", foe: Named("Prodigal Sorcerer"));
        Assert.Empty(Abilities(other, tim, P1));
    }

    [Fact]
    public void Amphibian_Downpour_makes_a_frog_that_is_nothing_else_for_each_spell_of_the_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 4, 5, "Golem", "{R}") with { Types = ["Artifact", "Creature"], Keywords = ["Flying"] }, P1);
        var (other, mine) = (Foe(game, name: "Other"), Mine(game));
        Next(game, P1);
        Cast(game, "Ornithopter", P1);
        var it = Play(game, "Amphibian Downpour", "{2}{U}", settle: false);
        Wants(game, "Other");
        Settle(game);
        Assert.Equal(("1/1 Blue Creature Frog", false), (Looks(game, foe), Has(game, foe, "Flying")));
        Assert.Equal(("1/1 Blue Creature Frog", "3/4 Green Creature Bear"), (Looks(game, other), Looks(game, mine)));
        Assert.Equal((foe, other, 1), (Wearer(game, it), Wearer(game, Tokens(game).Single().Id), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Ygra_Eater_of_All_is_warded_by_a_food(bool pays, Zone after)
    {
        var game = Start(null, new Do("Ygra, Eater of All|Foe", yes: pays));
        var foe = Foe(game);
        var it = Play(game, "Ygra, Eater of All", "{3}{B}{G}");
        Cast(game, "Murder", P1);
        Assert.Equal((after, pays ? Zone.Graveyard : Zone.Battlefield), (In(game, it), In(game, foe)));
    }

    [Fact]
    public void Ygra_Eater_of_All_makes_food_of_the_others_and_grows_as_they_are_eaten()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Ygra, Eater of All", "{3}{B}{G}");
        Assert.Equal(("6/6 Black Green Creature Cat Elemental", "3/4 Green Artifact Creature Bear Food", "4/5 Green Artifact Creature Food Ox"), (Looks(game, it), Looks(game, mine), Looks(game, foe)));
        Pay(game, mine, "{2}{T}", "gain 3 life");
        Assert.Equal((Zone.Graveyard, 23, 2), (In(game, mine), Life(game), Counters(game, it)));
        Pay(game, foe, "{2}{T}", "gain 3 life", P1);
        Assert.Equal((23, 4), (Life(game, P1), Counters(game, it)));
        Dies(game, Put(game, "Sol Ring"));
        game.MoveToZone(Mine(game), Zone.Exile); Settle(game);
        Assert.Equal("10/10", PT(game, it));
        Dies(game, Mine(game));
        Assert.Equal("12/12", PT(game, it));
    }

    [Fact]
    public void Spider_Suit_makes_a_spider_hero()
    {
        var (game, mine, _, _) = Equip("Spider-Suit", "{1}", "{3}");
        Assert.Equal("5/6 Green Creature Bear Hero Spider", Looks(game, mine));
    }

    [Fact]
    public void Sugar_Coat_makes_a_food_of_a_creature_in_the_other_players_turn()
    {
        var game = Start(new Do("Foe"));
        Mine(game);
        var foe = Put(game, Named("Prodigal Sorcerer") with { Name = "Foe" }, P1);
        Wear(game, Put(game, "Bonesplitter", P1), foe);
        var blade = game.State.Battlefield.Single(x => x.Card.Name == "Bonesplitter").Id;
        Next(game, P1);
        Play(game, "Sugar Coat", "{2}{U}");
        Assert.Equal(("Colorless Artifact Food", null), (Looks(game, foe), Wearer(game, blade)));
        
        Pay(game, foe, "{2}{T}", "gain 3 life", P1);
        Assert.Equal((Zone.Graveyard, 23), (In(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Sugar_Coat_may_enchant_a_food_but_no_other_artifact()
    {
        var game = Start();
        Put(game, "Sol Ring", P1);
        var held = Hold(game, "Sugar Coat");
        Assert.False(CanCast(game, held));
        Put(game, Thing("Pie", "{1}", "Artifact") with { Subtypes = ["Food"] }, P1);
        Assert.True(CanCast(game, held));
    }

    [Fact]
    public void Minimus_Containment_makes_a_treasure_that_keeps_its_color()
    {
        var game = Start(new Do("Foe"), new Do(says: "Red"));
        var (mine, foe) = (Mine(game, 5, 5), Put(game, Named("Prodigal Sorcerer") with { Name = "Foe" }, P1));
        Play(game, "Minimus Containment", "{2}{W}");
        Assert.Equal("Blue Artifact Treasure", Looks(game, foe));
        Wants(game, "Mine", P1);
        Cast(game, "Shock", P1, each: 0);
        Assert.Equal((Zone.Graveyard, 2, 0), (In(game, foe), Damage(game, mine), game.P1().Pool.Total));
    }

    [Fact]
    public void Minimus_Containment_takes_the_abilities_of_an_enchantment_and_cant_hold_a_land()
    {
        var game = Start(new Do("Honor of the Pure"));
        var white = Foe(game, 1, 1, cost: "{W}");
        Put(game, "Plains", P1);
        var held = Hold(game, "Minimus Containment");
        Assert.True(CanCast(game, held));
        var honor = Put(game, "Honor of the Pure", P1);
        Assert.Equal("2/2", PT(game, white));
        Play(game, "Minimus Containment", "{2}{W}");
        Assert.Equal(("White Artifact Treasure", "1/1"), (Looks(game, honor), PT(game, white)));
        Dies(game, white); game.MoveToZone(honor, Zone.Exile); Settle(game);
        Assert.False(CanCast(game, held));
    }

    [Fact]
    public void Gauntlets_of_Light_deal_combat_damage_by_toughness_and_untap()
    {
        var (game, mine, foe, _) = Enchant("Gauntlets of Light", "{2}{W}");
        Assert.Equal("3/6", PT(game, mine));
        Fight(game, [mine]);
        Assert.Equal((14, true), (Life(game, P1), Tapped(game, mine)));
        Pay(game, mine, "{2}{W}", "untap");
        Assert.False(Tapped(game, mine));
        Combat(game, Step.Main2, []);
        Wants(game, "Mine|Foe");
        Cast(game, "Prey Upon");
        Assert.Equal((3, 4), (Damage(game, foe), Damage(game, mine)));
    }

    [Fact]
    public void Graaz_Unstoppable_Juggernaut_makes_juggernauts_of_your_others_that_must_attack_past_walls()
    {
        var game = Start();
        var (mine, wall, foe) = (Mine(game), Foe(game, 0, 9, "Wall", name: "Wall"), Foe(game));
        var it = Play(game, "Graaz, Unstoppable Juggernaut", "{8}");
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(("7/5", "6/4 Green Creature Bear Juggernaut", "4/5"), (PT(game, it), Looks(game, mine), PT(game, foe)));
        Combat(game, Step.BeginCombat, []); Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((true, true), (game.State.Object(it).Attacking, game.State.Object(mine).Attacking));
        Combat(game, Step.DeclareBlockers, [], (wall, mine), (foe, it));
        Assert.Equal((false, true), (game.State.Object(wall).Blocks(mine), game.State.Object(foe).Blocks(it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ragost_Deft_Gastronaut_cooks_your_artifacts(bool eats)
    {
        var game = Start();
        var it = Play(game, "Ragost, Deft Gastronaut", "{R}{W}");
        var (ring, rock, theirs) = (Put(game, "Sol Ring"), Put(game, Thing("Rock", "{1}", "Artifact"), P0), Put(game, Thing("Rock", "{1}", "Artifact"), P1));
        Assert.Equal(("Colorless Artifact Food", "Colorless Artifact", "{C}{C}"), (Looks(game, rock), Looks(game, theirs), TapsFor(game, ring).Length > 0 ? "{C}{C}" : ""));
        Wants(game, "Rock");
        Tap(game, ring);
        Pay(game, it, "{1}{T}", "3 damage");
        Assert.Equal((17, 20, Zone.Graveyard, Zone.Battlefield), (Life(game, P1), Life(game), In(game, rock), In(game, ring)));
        if (eats)
        {
            Untap(game, ring);
            Pay(game, ring, "{2}{T}", "gain 3 life");
            Assert.Equal((Zone.Graveyard, 23), (In(game, ring), Life(game)));
        }
        Begin(game, Step.End, P1);
        Assert.Equal(!eats, Tapped(game, it));
    }

    [Fact]
    public void Senator_Peacock_makes_clues_of_your_artifacts_and_a_sacrificed_one_slips_a_creature_past()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Senator Peacock", "{3}{U}{U}");
        var (rock, food, theirs) = (Put(game, Thing("Rock", "{1}", "Artifact"), P0), Put(game, Thing("Stone", "{1}", "Artifact"), P0), Put(game, Thing("Rock", "{1}", "Artifact"), P1));
        Assert.Equal(("Colorless Artifact Clue", "Colorless Artifact"), (Looks(game, rock), Looks(game, theirs)));
        Dies(game, food);
        Assert.Equal("Foe", CouldBlock(game, mine, foe));
        Pay(game, rock, "{2}", "draw a card");
        Assert.Equal((Zone.Graveyard, 1, ""), (In(game, rock), Hand(game), CouldBlock(game, mine, foe)));
        Next(game, P1); Next(game, P0);
        Assert.Equal("Foe", CouldBlock(game, mine, foe));
    }

    [Fact]
    public void Mephidross_Vampire_feeds_all_your_creatures()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Mephidross Vampire", "{4}{B}{B}");
        Assert.Equal(("3/4 Green Creature Bear Vampire", "4/5 Green Creature Ox", true), (Looks(game, mine), Looks(game, foe), Has(game, it, "Flying")));
        Hit(game, mine, foe, 2); Hit(game, it, foe, 1); Hit(game, foe, mine, 1); Hit(game, mine, P1, 1);
        Assert.Equal((1, 1, 0), (Counters(game, mine), Counters(game, it), Counters(game, foe)));
    }

    [Fact]
    public void Sigardas_Summons_makes_angels_of_your_creatures_with_a_counter()
    {
        var game = Start();
        var (mine, plain, foe) = (Mine(game), Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1); Count(game, foe, "+1/+1", 1); Count(game, plain, "charge", 1);
        Play(game, "Sigarda's Summons", "{4}{W}{W}");
        Assert.Equal(("5/5 Green Creature Angel Bear", true), (Looks(game, mine), Has(game, mine, "Flying")));
        Assert.Equal(("3/4 Green Creature Bear", false, "5/6 Green Creature Ox"), (Looks(game, plain), Has(game, plain, "Flying"), Looks(game, foe)));
        Count(game, mine, "+1/+1", -1);
        Assert.Equal(("3/4 Green Creature Bear", false), (Looks(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData("Giant Growth")]
    [InlineData("Prodigal Sorcerer")]
    public void Dismiss_into_Dream_lets_their_creatures_go_as_they_are_targeted(string by)
    {
        var game = Start(new Do("Foe|Mine"), new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Dismiss into Dream", "{6}{U}");
        Assert.Equal(("3/4 Green Creature Bear", "4/5 Green Creature Illusion Ox"), (Looks(game, mine), Looks(game, foe)));
        if (by == "Giant Growth") Cast(game, by, P1); else Use(game, Put(game, by), "1 damage");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Wants(game, "Mine");
        Cast(game, "Giant Growth");
        Assert.Equal((Zone.Battlefield, "6/7"), (In(game, mine), PT(game, mine)));
    }

    [Fact]
    public void Kudo_King_Among_Bears_makes_bears_of_all_the_others()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 5, 1, "Elf"), Foe(game));
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Kudo, King Among Bears", "{G}{W}");
        Count(game, it, "+1/+1", 2);
        Assert.Equal(("2/2 Green Creature Bear Elf", "3/3 Green Creature Bear Ox", "4/4 White Green Creature Bear"), (Looks(game, mine), Looks(game, foe), Looks(game, it)));
    }

    [Fact]
    public void Dralnus_Crusade_makes_black_zombies_of_all_goblins()
    {
        var game = Start();
        var (mine, theirs, foe) = (Mine(game, 1, 1, "Goblin", "{R}"), Foe(game, 2, 2, "Goblin", "{R}{G}"), Foe(game));
        Play(game, "Dralnu's Crusade", "{1}{B}{R}");
        Assert.Equal(("2/2 Black Creature Goblin Zombie", "3/3 Black Creature Goblin Zombie", "4/5 Green Creature Ox"), (Looks(game, mine), Looks(game, theirs), Looks(game, foe)));
    }

    [Fact]
    public void Luxior_Giadas_Gift_makes_a_creature_of_a_planeswalker()
    {
        var game = Start(new Do("Jace Beleren"));
        var (jace, foe) = (Put(game, "Jace Beleren"), Foe(game));
        var it = Play(game, "Luxior, Giada's Gift", "{1}");
        Pay(game, it, "{1}", "equip planeswalker");
        Assert.Equal((jace, "3/3 Blue Creature Jace"), (Wearer(game, it), Looks(game, jace)));
        Use(game, jace, "+2");
        Assert.Equal((5, "5/5", 1), (Counters(game, jace, "loyalty"), PT(game, jace), Hand(game)));
        Hit(game, foe, jace, 2);
        Assert.Equal((5, 2), (Counters(game, jace, "loyalty"), Damage(game, jace)));
        game.Emit(new SummoningSicknessCleared(P0)); 
        Fight(game, [jace]);
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Luxior_Giadas_Gift_counts_each_counter_on_the_equipped_creature()
    {
        var (game, mine, _, _) = Equip("Luxior, Giada's Gift", "{1}", "{3}");
        Assert.Equal("3/4 Green Creature Bear", Looks(game, mine));
        Count(game, mine, "charge", 1); Count(game, mine, "+1/+1", 1);
        Assert.Equal("6/7", PT(game, mine));
    }

    [Fact]
    public void Blade_of_the_Oni_makes_a_demon_while_attached()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Blade of the Oni", "{1}{B}");
        Assert.Equal(("3/1 Black Artifact Creature Demon Equipment", true), (Looks(game, it), Has(game, it, "Menace")));
        Pay(game, it, "{2}{B}{B}");
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(("6/6 Black Green Creature Bear Demon", true, "Black Artifact Equipment"), (Looks(game, mine), Has(game, mine, "Menace"), Looks(game, it)));
        Wants(game, "Mine", says: "unattach");
        Pay(game, it, "{2}{B}{B}");
        Assert.Equal(("4/5 Green Creature Bear", false, "3/1 Black Artifact Creature Demon Equipment"), (Looks(game, mine), Has(game, mine, "Menace"), Looks(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Paladins_Arms_come_with_a_hero_and_make_a_warded_knight(bool pays, Zone after)
    {
        var game = Start(new Do("Mine"), new Do("Mine", yes: pays));
        var it = Play(game, "Paladin's Arms", "{2}{W}");
        var hero = Assert.Single(Tokens(game)).Id;
        Assert.Equal((hero, "3/2 Colorless Creature Hero Knight"), (Wearer(game, it), Looks(game, hero)));
        var mine = Mine(game);
        Pay(game, it, "{4}", "equip");
        Assert.Equal(("5/5 Green Creature Bear Knight", "1/1 Colorless Creature Hero"), (Looks(game, mine), Looks(game, hero)));
        Pool(game, "{2}{B}{B}", P1);
        Cast(game, "Murder", P1, each: 0);
        Assert.Equal((after, pays ? 0 : 1), (In(game, mine), game.P1().Pool.Total));
    }

    [Fact]
    public void Machinists_Arsenal_counts_your_artifacts_twice_itself_among_them()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Machinist's Arsenal", "{4}{W}");
        var hero = Assert.Single(Tokens(game)).Id;
        Assert.Equal((hero, "3/3 Colorless Creature Artificer Hero"), (Wearer(game, it), Looks(game, hero)));
        Tap(game, Put(game, "Sol Ring")); Put(game, "Sol Ring", P1);
        Assert.Equal("5/5", PT(game, hero));
        var mine = Mine(game);
        Pay(game, it, "{4}", "equip");
        Assert.Equal(("7/8 Green Creature Artificer Bear", "1/1 Colorless Creature Hero"), (Looks(game, mine), Looks(game, hero)));
    }

    [Fact]
    public void Reapers_Scythe_takes_a_soul_for_each_player_who_lost_life_in_your_turn()
    {
        var game = Start(new Do("Mine"));
        var foe = Foe(game);
        var it = Play(game, "Reaper's Scythe", "{2}{B}");
        var hero = Assert.Single(Tokens(game)).Id;
        Assert.Equal((hero, "1/1 Colorless Creature Assassin Hero"), (Wearer(game, it), Looks(game, hero)));
        Begin(game, Step.End);
        Assert.Equal(0, Counters(game, it, "soul"));
        Hit(game, foe, P0, 1); Hit(game, foe, P1, 1); Hit(game, foe, P1, 1);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Counters(game, it, "soul"));
        Begin(game, Step.End);
        Assert.Equal((2, "3/3"), (Counters(game, it, "soul"), PT(game, hero)));
        Next(game, P1); Next(game, P0);
        Hit(game, foe, P1, 1);
        Begin(game, Step.End);
        Assert.Equal(3, Counters(game, it, "soul"));
        var mine = Mine(game);
        Begin(game, Step.Main2);
        Pay(game, it, "{2}", "equip");
        Assert.Equal("6/7 Green Creature Assassin Bear", Looks(game, mine));
    }

    [Fact]
    public void Aurification_gilds_what_hurts_you()
    {
        var game = Start();
        var it = Play(game, "Aurification", "{2}{W}{W}");
        var (foe, other, mine) = (Foe(game), Foe(game), Mine(game));
        Hit(game, foe, P0, 1, combat: false); Hit(game, other, P1, 1); Hit(game, mine, P0, 1); Hit(game, Put(game, "Rod of Ruin", P1), P0, 1, combat: false);
        Assert.Equal((1, 0, 1), (Counters(game, foe, "gold"), Counters(game, other, "gold"), Counters(game, mine, "gold")));
        Assert.Equal(("4/5 Green Creature Ox Wall", true, "4/5 Green Creature Ox"), (Looks(game, foe), Has(game, foe, "Defender"), Looks(game, other)));
        Next(game, P1);
        Assert.False(Attacks(game, foe));
        Dies(game, it);
        Assert.Equal((0, 0, "4/5 Green Creature Ox", false), (Counters(game, foe, "gold"), Counters(game, mine, "gold"), Looks(game, foe), Has(game, foe, "Defender")));
    }

    [Fact]
    public void Curse_of_Conformity_evens_out_the_nonlegendary_creatures_of_the_cursed_player()
    {
        var game = Start(new Do("P1"));
        var (mine, foe, legend) = (Mine(game), Foe(game), Put(game, Creature("Legend", 4, 5) with { Supertypes = ["Legendary"] }, P1));
        var it = Play(game, "Curse of Conformity", "{4}{W}");
        Count(game, foe, "+1/+1", 1);
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        Assert.Equal(("4/4 Green Creature", "4/5 Green Creature Bear", "3/4 Green Creature Bear"), (Looks(game, foe), Looks(game, legend), Looks(game, mine)));
    }

    [Fact]
    public void Fog_on_the_Barrow_Downs_makes_an_idle_spirit()
    {
        var (game, mine, foe, _) = Enchant("Fog on the Barrow-Downs", "{2}{W}", "Foe");
        Assert.Equal("4/5 Green Creature Spirit", Looks(game, foe));
        Assert.Equal("", CouldBlock(game, mine, foe));
        Next(game, P1);
        Assert.False(Attacks(game, foe));
    }

    [Theory]
    [InlineData("your main phase", Zone.Battlefield)]
    [InlineData("your main phase, a spell waiting", Zone.Graveyard)]
    [InlineData("their main phase", Zone.Graveyard)]
    public void Grave_Servitude_cast_out_of_time_is_sacrificed_in_the_cleanup(string when, Zone after)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        if (when[0] == 't') Next(game, P1);
        if (when.Contains("waiting")) Cast(game, "Ornithopter", settle: false);
        var it = Play(game, "Grave Servitude", "{1}{B}");
        Assert.Equal("6/3 Black Creature Bear", Looks(game, mine));
        Begin(game, Step.End, game.State.ActivePlayer);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Combat(game, Step.Cleanup, []);
        Assert.Equal((after, after == Zone.Graveyard ? "3/4 Green Creature Bear" : "6/3 Black Creature Bear"), (In(game, it), Looks(game, mine)));
    }

    [Theory]
    [InlineData("Armor of Thorns", "{1}{G}")]
    [InlineData("Soar", "{1}{U}")]
    [InlineData("Parapet", "{1}{W}")]
    public void Others_cast_as_though_they_had_flash_go_in_the_cleanup_too(string card, string mana)
    {
        foreach (var late in new[] { false, true })
        {
            var game = Start(new Do("Mine"));
            Mine(game);
            if (late) Next(game, P1);
            var it = Play(game, card, mana);
            Assert.Equal(Zone.Battlefield, In(game, it));
            Combat(game, Step.Cleanup, []);
            Assert.Equal(late ? Zone.Graveyard : Zone.Battlefield, In(game, it));
        }
    }

    [Fact]
    public void Vanguards_Shield_lets_its_bearer_block_two()
    {
        var (game, mine, foe, _) = Equip("Vanguard's Shield", "{2}", "{3}");
        Assert.Equal("3/7", PT(game, mine));
        var (second, third) = (Foe(game), Foe(game));
        Next(game, P1);
        Blocks(game, [foe, second, third], (mine, foe), (mine, second));
        Assert.Equal((true, true, false), (game.State.Object(mine).Blocks(foe), game.State.Object(mine).Blocks(second), game.State.Object(mine).Blocks(third)));
    }

    [Fact]
    public void Gelid_Shackles_hold_a_blocker_and_its_abilities_and_for_snow_mana_an_attacker()
    {
        var (game, mine, foe, it) = Enchant("Gelid Shackles", "{W}", "Foe", foe: Named("Prodigal Sorcerer") with { Name = "Foe" });
        Assert.Equal("", CouldBlock(game, mine, foe));
        Put(game, "Prodigal Sorcerer", P1);
        Assert.Empty(Abilities(game, foe, P1));
        Next(game, P1);
        Assert.True(Attacks(game, foe));
        game.Emit(new CombatEnded()); Untap(game, foe);
        Assert.False(Offered(game, it, "{W}{W}"));
        Put(game, "Snow-Covered Plains");
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal((true, false), (Has(game, foe, "Defender"), Attacks(game, foe)));
        Next(game, P0);
        Assert.False(Has(game, foe, "Defender"));
    }

    [Theory]
    [InlineData("Viper's Kiss", "{B}", "2/2", "", 20)]
    [InlineData("Faith's Fetters", "{3}{W}", "3/3", "G", 24)]
    public void It_silences_all_abilities_or_all_but_mana_abilities(string card, string mana, string size, string taps, int life)
    {
        var (game, mine, elf, it) = Enchant(card, mana, "Foe", foe: Named("Llanowar Elves") with { Name = "Foe", Power = 3, Toughness = 3 });
        Assert.Equal((size, taps, life), (PT(game, elf), TapsFor(game, elf), Life(game)));
        Untap(game, elf);
        var tim = Put(game, "Prodigal Sorcerer", P1);
        Count(game, tim, "+1/+1", 2);
        Assert.NotEmpty(Abilities(game, tim, P1));
        Assert.Equal(card[0] == 'V' ? "Foe" : "", CouldBlock(game, mine, elf));
        Next(game, P1);
        Assert.Equal(card[0] == 'V', Attacks(game, elf));
        Wear(game, it, tim);
        Assert.Empty(Abilities(game, tim, P1));
    }

    [Fact]
    public void Faiths_Fetters_silence_a_planeswalker()
    {
        var game = Start(new Do("Jace Beleren"));
        var jace = Put(game, "Jace Beleren");
        Assert.NotEmpty(Abilities(game, jace));
        Play(game, "Faith's Fetters", "{3}{W}");
        Assert.Empty(Abilities(game, jace));
    }

    [Fact]
    public void Thryx_the_Sudden_Storm_cheapens_and_guards_your_great_spells()
    {
        var game = Start(new Do(), new Do("Big|Small"));
        Next(game, P1);
        var it = Play(game, "Thryx, the Sudden Storm", "{3}{U}{U}");
        Assert.Equal(("4/5", true), (PT(game, it), Has(game, it, "Flying")));
        Next(game, P0);
        var (big, small) = (Put(game, Creature("Big", cost: "{4}{G}"), P0, Zone.Hand), Put(game, Creature("Small", cost: "{3}{G}"), P0, Zone.Hand));
        Assert.Equal((false, true, false, true), (Castable(game, big, "{2}{G}"), Castable(game, big, "{3}{G}"), Castable(game, small, "{2}{G}"), Castable(game, small, "{3}{G}")));
        foreach (var spell in new[] { big, small })
        {
            Pool(game, "{3}{G}"); game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
            Cast(game, "Counterspell", P1);
        }
        Assert.Equal("Battlefield,Graveyard", Zones(game, big, small));
        Next(game, P1);
        Assert.False(Castable(game, Put(game, Creature("Big", cost: "{4}{G}"), P1, Zone.Hand), "{3}{G}", P1));
    }

    [Fact]
    public void Spectral_Shield_keeps_every_spell_away_but_no_ability()
    {
        var (game, mine, foe, _) = Enchant("Spectral Shield", "{1}{W}{U}");
        Assert.Equal("3/6", PT(game, mine));
        game.MoveToZone(foe, Zone.Exile); Settle(game);
        Assert.Equal((false, false), (CanCast(game, Hold(game, "Giant Growth")), CanCast(game, Hold(game, "Murder", P1), P1)));
        Use(game, Put(game, "Prodigal Sorcerer"), "1 damage");
        Assert.Equal(1, Damage(game, mine));
    }

    [Fact]
    public void Alpha_Authority_keeps_targets_and_a_second_blocker_off()
    {
        var (game, mine, foe, _) = Enchant("Alpha Authority", "{1}{G}");
        var second = Foe(game, name: "Second");
        Blocks(game, [mine], (foe, mine), (second, mine));
        Assert.InRange(new[] { foe, second }.Count(x => game.State.Object(x).Blocks(mine)), 0, 1);
        game.Emit(new CombatEnded()); Untap(game, mine);
        Assert.Equal("Foe", CouldBlock(game, mine, foe));
        Dies(game, foe); Dies(game, second);
        Assert.Equal((true, false), (CanCast(game, Hold(game, "Giant Growth")), CanCast(game, Hold(game, "Murder", P1), P1)));
    }

    [Theory]
    [InlineData(true, 3, 4)]
    [InlineData(false, 0, 0)]
    public void Meltstriders_Resolve_lets_its_bearer_fight_and_keeps_a_second_blocker_off(bool fights, int dealt, int taken)
    {
        var game = Start(new Do("Mine"));
        var (foe, second) = (Foe(game), Foe(game, name: "Second"));
        Assert.False(CanCast(game, Hold(game, "Meltstrider's Resolve")));
        var mine = Mine(game);
        Play(game, "Meltstrider's Resolve", "{G}", settle: false);
        Wants(game, fights ? "Foe" : "Nobody", few: !fights);
        typeof(CardPlay).GetMethod("ResolveTop", Hidden).Invoke(null, [game]);
        Settle(game);
        Assert.Equal(("3/6", dealt, taken), (PT(game, mine), Damage(game, foe), Damage(game, mine)));
        Blocks(game, [mine], (foe, mine), (second, mine));
        Assert.InRange(new[] { foe, second }.Count(x => game.State.Object(x).Blocks(mine)), 0, 1);
        game.Emit(new CombatEnded()); Untap(game, mine);
        Assert.Equal("Foe", CouldBlock(game, mine, foe));
    }

    [Fact]
    public void Cloak_of_Invisibility_phases_and_only_walls_block()
    {
        var (game, mine, foe, it) = Enchant("Cloak of Invisibility", "{U}");
        var wall = Foe(game, 0, 9, "Wall", name: "Wall");
        Assert.Equal("Wall", CouldBlock(game, mine, foe, wall));
        foreach (var (whose, gone) in new[] { (P1, false), (P0, true), (P1, true), (P0, false) })
        {
            typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
            game.Emit(new TurnBegan(game.State.Turn + 1, whose));
            Combat(game, Step.Untap, []);
            Assert.Equal((gone, gone), (game.State.Object(mine).PhasedOut, game.State.Object(it).PhasedOut));
        }
    }

    [Fact]
    public void Frost_Fair_Lure_Fish_bring_fish_and_treasure_and_slip_past_humans()
    {
        var game = Start();
        var (human, ox) = (Foe(game, type: "Human", name: "Human"), Foe(game));
        var mine = Mine(game);
        var it = Cast(game, "Frost Fair Lure Fish");
        Assert.Equal("1/1 Blue Creature Fish Haste|1/1 Blue Creature Fish Haste|Colorless Artifact Treasure|Colorless Artifact Treasure", Made(game));
        Assert.Equal("False False True True", string.Join(" ", Tokens(game).Select(x => x.Tapped)));
        var fish = Tokens(game)[0].Id;
        Assert.Equal(("7/7", "Foe", "Foe", "Human Foe"), (PT(game, it), CouldBlock(game, it, human, ox), CouldBlock(game, fish, human, ox), CouldBlock(game, mine, human, ox)));
    }

    [Fact]
    public void Frost_Fair_Lure_Fish_foretold_cost_less_on_a_later_turn()
    {
        var game = Start();
        var held = Hold(game, "Frost Fair Lure Fish");
        Pool(game, "{2}"); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == held && x.Alternative == Game.ForetellExile), P0);
        Assert.Equal((Zone.Exile, 0), (In(game, held), game.P0().Pool.Total));
        bool Offers(string mana)
        {
            Pool(game, mana); game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == held);
        }
        Assert.False(Offers("{3}{U}{R}"));
        Next(game, P1); Next(game, P0);
        Assert.Equal((false, true), (Offers("{2}{U}{R}"), Offers("{3}{U}{R}")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == held), P0); Settle(game);
        Assert.Equal((Zone.Battlefield, 4), (In(game, held), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{U}{R}{G}{W}")]
    [InlineData("{R}{G}{W}{B}")]
    public void Nephilim_Epochal_finds_another_and_they_strengthen_each_other(string mana)
    {
        var game = Start();
        var found = Top(game, "Witch-Maw Nephilim"); Top(game, "Sol Ring");
        var it = Play(game, "Nephilim Epochal", mana);
        Assert.Equal((Zone.Hand, 1, "4/4"), (In(game, found), Hand(game), PT(game, it)));
        var (second, theirs) = (Put(game, "Witch-Maw Nephilim"), Put(game, "Witch-Maw Nephilim", P1));
        Assert.Equal(("5/5", "2/2", "1/1"), (PT(game, it), PT(game, second), PT(game, theirs)));
        Mine(game, type: "Nephilim");
        Assert.Equal("6/6", PT(game, it));
        var (mono, two, none, mine) = (Foe(game, name: "Mono"), Foe(game, cost: "{G}{W}", name: "Two"), Foe(game, cost: "{2}", name: "None"), Mine(game));
        Assert.Equal(("Two None", "Mono"), (CouldBlock(game, it, mono, two, none), CouldBlock(game, mine, mono)));
    }

    [Fact]
    public void Wrecking_Ball_Arm_goes_cheaply_on_a_legend_and_weak_ones_cant_block_it()
    {
        var game = Start(new Do("Legend"));
        var it = Play(game, "Wrecking Ball Arm", "{2}");
        var mine = Mine(game);
        Assert.False(Offered(game, it, "{3}", "equip"));
        var legend = Put(game, Creature("Legend", 1, 1) with { Supertypes = ["Legendary"] }, P0);
        Assert.False(Offered(game, it, "{2}", "equip"));
        Assert.True(Offered(game, it, "{3}", "equip"));
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Count(game, legend, "+1/+1", 1);
        Assert.Equal((legend, "8/8"), (Wearer(game, it), PT(game, legend)));
        Assert.Equal("Three", CouldBlock(game, legend, Foe(game, 2, 9, name: "Two"), Foe(game, 3, 3, name: "Three")));
        Combat(game, Step.Main2, []);
        Wants(game, "Mine");
        Assert.False(Offered(game, it, "{6}", "equip {7}"));
        Assert.True(Offered(game, it, "{7}"));
        foreach (var ability in Abilities(game, it))
            if (Wearer(game, it) == legend) { Pool(game, "{7}"); game.Take(ability, P0); Settle(game); }
        Assert.Equal((mine, "7/7", "2/2"), (Wearer(game, it), PT(game, mine), PT(game, legend)));
    }

    [Theory]
    [InlineData("Saddle of the Cavalier", "{2}{G}", "{3}", "6/7", "Four")]
    public void Equipment_of_strength_keeps_weaker_blockers_off(string card, string mana, string equip, string size, string able)
    {
        var (game, mine, _, _) = Equip(card, mana, equip);
        Assert.Equal((size, able), (PT(game, mine), CouldBlock(game, mine, Foe(game, 3, 9, name: "Three"), Foe(game, 4, 4, name: "Four"))));
    }

    [Fact]
    public void Infiltrators_Magemark_helps_all_your_enchanted_creatures_past_all_but_defenders()
    {
        var (game, mine, foe, _) = Enchant("Infiltrator's Magemark", "{2}{U}");
        var (second, plain, wall) = (Mine(game), Mine(game), Foe(game, 0, 9, name: "Guard", keywords: "Defender"));
        Wear(game, Put(game, "Treetop Bracers", P1), second); Wear(game, Put(game, "Dust Corona"), foe);
        Assert.Equal(("4/5", "5/6", "3/4", "6/5"), (PT(game, mine), PT(game, second), PT(game, plain), PT(game, foe)));
        Assert.Equal(("Guard", "Foe Guard"), (CouldBlock(game, mine, foe, wall), CouldBlock(game, plain, foe, wall)));
    }

    [Theory]
    [InlineData("Treetop Bracers", "{1}{G}", "4/5", "Bird")]
    [InlineData("Dust Corona", "{R}", "5/4", "Foe Spider")]
    public void Flyers_alone_or_all_but_flyers_may_block_it(string card, string mana, string size, string able)
    {
        var (game, mine, foe, _) = Enchant(card, mana);
        Assert.Equal((size, able), (PT(game, mine), CouldBlock(game, mine, foe, Foe(game, name: "Spider", keywords: "Reach"), Foe(game, name: "Bird", keywords: "Flying"))));
    }

    [Fact]
    public void Sightless_Brawler_cant_attack_alone()
    {
        var game = Start();
        var it = Play(game, "Sightless Brawler", "{1}{W}");
        Assert.Equal("3/2 White Creature Enchantment Human Warrior", Looks(game, it));
        Assert.False(Attacks(game, it));
        game.Emit(new CombatEnded());
        var mine = Mine(game);
        Assert.True(Attacks(game, it, mine));
        Assert.True(game.State.Object(mine).Attacking);
    }

    [Fact]
    public void Sightless_Brawler_bestowed_strengthens_a_creature_that_cant_attack_alone_either()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Alternatively(game, "Sightless Brawler", "{4}{W}");
        Assert.Equal((mine, "6/6"), (Wearer(game, it), PT(game, mine)));
        Assert.False(Attacks(game, mine));
        game.Emit(new CombatEnded());
        var other = Mine(game);
        Assert.True(Attacks(game, mine, other));
        game.Emit(new CombatEnded());
        Dies(game, mine);
        Assert.Equal((Zone.Battlefield, "3/2"), (In(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("Cagemail", "{1}{W}", "5/6", false)]
    [InlineData("Vow of Duty", "{2}{W}", "5/6", true)]
    public void It_strengthens_what_may_not_attack_you(string card, string mana, string size, bool vow)
    {
        var (game, mine, foe, it) = Enchant(card, mana);
        Assert.Equal((size, vow), (PT(game, mine), Has(game, mine, "Vigilance")));
        Assert.Equal((vow, false), (Attacks(game, mine), Tapped(game, mine)));
        game.Emit(new CombatEnded());
        Wear(game, it, foe);
        Put(game, "Jace Beleren");
        Next(game, P1);
        Assert.False(Attacks(game, foe));
        game.Emit(new CombatEnded()); Next(game, P0);
        Assert.Equal("Foe", CouldBlock(game, mine, foe));
    }

    [Fact]
    public void Retro_Mutation_makes_a_turtle_that_cant_attack()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 4, 5, "Golem", "{R}") with { Types = ["Artifact", "Creature"], Keywords = ["Flying"] }, P1);
        Next(game, P1);
        Play(game, "Retro-Mutation", "{2}{U}");
        Assert.Equal(("0/1 Red Artifact Creature Turtle", false), (Looks(game, foe), Has(game, foe, "Flying")));
        Assert.False(Attacks(game, foe));
        game.Emit(new CombatEnded()); Next(game, P0);
        Assert.Equal("Foe", CouldBlock(game, Mine(game), foe));
    }

    [Fact]
    public void Varchild_Betrayer_of_Kjeldor_gives_survivors_that_never_turn_on_you_and_come_over_as_it_leaves()
    {
        var game = Start();
        var (mine, old) = (Mine(game), Foe(game, type: "Survivor", name: "Old"));
        var it = Play(game, "Varchild, Betrayer of Kjeldor", "{2}{R}");
        Fight(game, [it]);
        Assert.Equal("1/1 Red Creature Survivor|1/1 Red Creature Survivor|1/1 Red Creature Survivor", Made(game, P1));
        var token = Tokens(game, P1)[0];
        Assert.Equal(P1, token.Owner);
        Assert.Equal("", CouldBlock(game, mine, old, token.Id));
        Put(game, "Jace Beleren");
        Next(game, P1);
        Assert.Equal((false, false), (Attacks(game, token.Id), Attacks(game, old)));
        game.Emit(new CombatEnded()); Next(game, P0);
        Dies(game, it);
        Assert.Equal((3, 0, P0), (Tokens(game).Count, Tokens(game, P1).Count, game.State.Object(old).Controller));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Attacks(game, token.Id));
    }

    [Fact]
    public void My_Precious_hides_its_bearer_for_mana_and_life()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "My Precious // Allure of Power", "{3}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal((mine, 18, true), (Wearer(game, it), Life(game), Has(game, mine, "Hexproof")));
        Assert.Equal((false, true), (CanCast(game, Hold(game, "Murder", P1), P1), CanCast(game, Hold(game, "Murder"))));
        Assert.Equal("", CouldBlock(game, mine, Foe(game)));
        SetLife(game, P0, 1); Combat(game, Step.Main2, []); Mine(game);
        Assert.False(Offered(game, it, "{2}", "equip"));
    }

    [Fact]
    public void Allure_of_Power_takes_a_creature_for_two_cards_and_then_waits_as_My_Precious()
    {
        var game = Start();
        var held = Hold(game, "My Precious // Allure of Power");
        List<CastSpell> Offers(string mana)
        {
            Pool(game, mana); game.Emit(new PriorityGiven(P0));
            return [.. game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == held)];
        }
        Assert.Empty(Offers("{1}{B}"));
        var mine = Mine(game);
        game.Take(Assert.Single(Offers("{1}{B}")), P0);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Settle(game);
        Assert.Equal((2, Zone.Exile), (Hand(game), In(game, held)));
        game.Take(Assert.Single(Offers("{3}")), P0); Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, held));
    }

    [Theory]
    [InlineData("{W}", "{2}{U}", "4/5", "Foe", 24)]
    [InlineData("{U}", "{2}{W}", "4/5", "", 20)]
    [InlineData("{W}{U}", "{2}{W}", "5/6", "", 25)]
    [InlineData("{G}", "{2}{W}", "3/4", "Foe", 20)]
    public void Steel_of_the_Godhead_helps_by_the_colors_of_the_creature(string cost, string mana, string size, string blocks, int life)
    {
        var (game, mine, foe, _) = Enchant("Steel of the Godhead", mana, mine: Creature("Mine", 3, 4, cost: cost));
        Assert.Equal((size, blocks), (PT(game, mine), CouldBlock(game, mine, foe)));
        Fight(game, [mine]);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Slippery_Scoundrel_keeps_the_citys_blessing_once_ten_permanents_are_yours()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Slippery Scoundrel", "{2}{U}");
        for (var i = 0; i < 8; i++) Put(game, "Forest");
        Settle(game);
        var murder = Hold(game, "Murder", P1);
        game.MoveToZone(foe, Zone.Exile);
        Assert.Equal((false, true), (Has(game, it, "Hexproof"), CanCast(game, murder, P1)));
        foe = Foe(game);
        Assert.Equal("Foe", CouldBlock(game, it, foe));
        var last = Put(game, "Forest"); Settle(game);
        game.MoveToZone(last, Zone.Graveyard); Settle(game);
        Assert.Equal("", CouldBlock(game, it, foe));
        game.MoveToZone(foe, Zone.Exile);
        Assert.Equal((true, false), (Has(game, it, "Hexproof"), CanCast(game, murder, P1)));
    }

    [Fact]
    public void Nahiri_Storm_of_Stone_arms_your_creatures_in_your_turn_and_strikes_a_tapped_one()
    {
        var game = Start(new Do("Foe", number: 4));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Nahiri, Storm of Stone", "{2}{R}{W}");
        Assert.Equal((6, true, false), (Counters(game, it, "loyalty"), Has(game, mine, "FirstStrike"), Has(game, foe, "FirstStrike")));
        var saddle = Put(game, "Saddle of the Cavalier");
        Pay(game, saddle, "{2}", "equip");
        Assert.False(Offered(game, it, "", "X"));
        Tap(game, foe);
        Assert.True(Offered(game, it, "", "X"));
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal((4, 2), (Damage(game, foe), Counters(game, it, "loyalty")));
        Next(game, P1);
        Assert.False(Has(game, mine, "FirstStrike"));
    }

    [Fact]
    public void Heartseeker_is_shot_off_by_its_bearer()
    {
        var (game, mine, foe, it) = Equip("Heartseeker", "{4}", "{5}");
        Assert.Equal("5/5", PT(game, mine));
        Wants(game, "Foe");
        Pay(game, mine, "{T}", "destroy", settle: false);
        Assert.Equal((null, Zone.Battlefield, "3/4"), (Wearer(game, it), In(game, it), PT(game, mine)));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Hankyu_shoots_for_as_much_as_it_was_aimed()
    {
        var (game, mine, _, it) = Equip("Hankyu", "{1}", "{4}");
        Pay(game, mine, "{T}", "put an aim counter"); Untap(game, mine);
        Pay(game, mine, "{T}", "put an aim counter"); Untap(game, mine);
        Assert.Equal(2, Counters(game, it, "aim"));
        Wants(game, "P1");
        Pay(game, mine, "{T}", "remove all aim counters", settle: false);
        Assert.Equal((0, 20), (Counters(game, it, "aim"), Life(game, P1)));
        Settle(game);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Consecrated_by_Blood_regenerates_for_two_other_creatures()
    {
        var (game, mine, foe, _) = Enchant("Consecrated by Blood", "{2}{B}{B}");
        Assert.Equal(("5/6", true), (PT(game, mine), Has(game, mine, "Flying")));
        var first = Mine(game, name: "Other");
        Assert.False(Offered(game, mine, "", "regenerate"));
        var second = Mine(game, name: "Other");
        Pay(game, mine, "", "regenerate");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, first, second, mine, foe));
        Wants(game, "Mine");
        Cast(game, "Murder");
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Tapped(game, mine)));
        Cast(game, "Murder");
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData("Forest", "5/6")]
    [InlineData("Lunarch Mantle", "3/4")]
    public void Lunarch_Mantle_lets_the_creature_fly_for_any_permanent(string sacrificed, string size)
    {
        var (game, mine, _, it) = Enchant("Lunarch Mantle", "{1}{W}");
        Assert.Equal("5/6", PT(game, mine));
        var land = Put(game, "Forest"); Tap(game, land);
        Wants(game, sacrificed);
        Pay(game, mine, "{1}", "flying");
        Assert.Equal((Zone.Graveyard, size, true), (In(game, sacrificed == "Forest" ? land : it), PT(game, mine), Has(game, mine, "Flying")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Theory]
    [InlineData("Sol Ring")]
    [InlineData("Honor of the Pure")]
    public void Citizens_Crowbar_brings_a_citizen_who_breaks_things_with_it(string broken)
    {
        var game = Start(new Do(broken + "|Mine"));
        var target = Put(game, broken, P1); Tap(game, target);
        var it = Play(game, "Citizen's Crowbar", "{1}{W}");
        var citizen = Assert.Single(Tokens(game)).Id;
        Assert.Equal((citizen, "2/2 White Green Creature Citizen"), (Wearer(game, it), Looks(game, citizen)));
        var mine = Mine(game);
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("4/5", "1/1"), (PT(game, mine), PT(game, citizen)));
        Pay(game, mine, "{W}{T}", "destroy");
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, it, target, mine));
    }

    [Fact]
    public void Lotus_Ring_turns_its_bearer_into_three_mana_of_one_color()
    {
        var (game, mine, _, it) = Equip("Lotus Ring", "{3}", "{3}");
        Assert.Equal(("6/7", true), (PT(game, mine), Has(game, mine, "Vigilance")));
        Wants(game, "Lotus Ring", P1);
        Cast(game, "Disenchant", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Assert.False(Castable(game, Put(game, Creature("Mixed", cost: "{U}{U}{R}"), P0, Zone.Hand), ""));
        var blue = Put(game, Creature("Blue", cost: "{U}{U}{U}"), P0, Zone.Hand);
        Assert.True(Castable(game, blue, ""));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == blue), P0); Settle(game);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, mine, blue, it));
    }

    [Fact]
    public void Mortarpod_fires_its_germ_and_the_next_bearer()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Mortarpod", "{2}");
        var germ = Assert.Single(Tokens(game)).Id;
        Assert.Equal((germ, "0/1 Black Creature Germ Phyrexian"), (Wearer(game, it), Looks(game, germ)));
        Pay(game, germ, "", "1 damage");
        Assert.Equal((19, 0, Zone.Battlefield), (Life(game, P1), Tokens(game).Count, In(game, it)));
        var mine = Mine(game);
        Pay(game, it, "{2}", "equip");
        Assert.Equal("3/5", PT(game, mine));
        Pay(game, mine, "", "1 damage");
        Assert.Equal((18, Zone.Graveyard), (Life(game, P1), In(game, mine)));
    }

    [Fact]
    public void Thornbite_Staff_readies_its_bearer_at_each_death_and_goes_to_shamans()
    {
        var (game, mine, _, it) = Equip("Thornbite Staff", "{2}", "{4}");
        var (small, other) = (Foe(game, 1, 1, name: "Small"), Foe(game, 1, 1, name: "Other"));
        Wants(game, "Small|P1");
        Pay(game, mine, "{2}{T}", "1 damage", settle: false);
        Assert.True(Tapped(game, mine));
        Settle(game);
        Assert.Equal((Zone.Graveyard, false), (In(game, small), Tapped(game, mine)));
        Pay(game, mine, "{2}{T}", "1 damage");
        Assert.Equal((19, true), (Life(game, P1), Tapped(game, mine)));
        Cast(game, Creature("Elf", 1, 1, "Elf"));
        Assert.Equal(mine, Wearer(game, it));
        var shaman = Cast(game, Creature("Shaman", 1, 1, "Shaman"));
        Assert.Equal(shaman, Wearer(game, it));
        Wants(game, "", no: "attach");
        Cast(game, Creature("Shaman", 1, 1, "Shaman") with { Keywords = ["Flash"] }, P1);
        Assert.Equal(shaman, Wearer(game, it));
        Dies(game, other);
        Assert.True(Tapped(game, mine));
    }

    [Fact]
    public void Swashbucklers_Whip_taps_things_and_discovers()
    {
        var (game, mine, foe, _) = Equip("Swashbuckler's Whip", "{1}", "{1}");
        Assert.True(Has(game, mine, "Reach"));
        var ring = Put(game, "Sol Ring", P1);
        Wants(game, "Sol Ring");
        Pay(game, mine, "{2}{T}", "tap target");
        Assert.Equal((true, false), (Tapped(game, ring), Tapped(game, foe)));
        Untap(game, mine);
        var found = Top(game, Creature("Found", cost: "{9}{G}")); Top(game, Creature("Too Big", cost: "{10}{G}")); Top(game, "Forest");
        var before = Library(game);
        Pay(game, mine, "{8}{T}", "discover");
        Assert.Equal((Zone.Battlefield, before - 1, 0), (In(game, found), Library(game), game.State.All.Count(x => x.Zone == Zone.Exile)));
    }

    [Fact]
    public void Screaming_Shield_mills_a_player()
    {
        var (game, mine, _, _) = Equip("Screaming Shield", "{1}", "{3}");
        Assert.Equal("3/7", PT(game, mine));
        Wants(game, "P1");
        Pay(game, mine, "{2}{T}", "mill");
        Assert.Equal((40, 37), (Library(game), Library(game, P1)));
    }

    [Fact]
    public void Wrench_taps_a_creature_and_is_a_clue_besides()
    {
        var (game, mine, foe, it) = Equip("Wrench", "{W}", "{2}");
        Assert.Equal(("4/5", true, "White Artifact Clue Equipment"), (PT(game, mine), Has(game, mine, "Vigilance"), Looks(game, it)));
        Wants(game, "Foe");
        Pay(game, mine, "{3}{T}", "tap target");
        Assert.True(Tapped(game, foe));
        Pay(game, it, "{2}", "draw a card");
        Assert.Equal((1, Zone.Graveyard, "3/4"), (Hand(game), In(game, it), PT(game, mine)));
    }

    [Fact]
    public void Rime_Transfusion_for_snow_mana_lets_only_snow_creatures_block()
    {
        var (game, mine, foe, _) = Enchant("Rime Transfusion", "{1}{B}");
        var snow = Put(game, Creature("Yeti") with { Supertypes = ["Snow"] }, P1);
        Assert.Equal(("5/5", "Foe Yeti"), (PT(game, mine), CouldBlock(game, mine, foe, snow)));
        Assert.False(Offered(game, mine, "{B}{B}"));
        Put(game, "Snow-Covered Swamp");
        Pool(game, "");
        game.Take(Abilities(game, mine).Single(), P0); Settle(game);
        Assert.Equal("Yeti", CouldBlock(game, mine, foe, snow));
        Next(game, P1); Next(game, P0);
        Assert.Equal("Foe Yeti", CouldBlock(game, mine, foe, snow));
    }

    [Fact]
    public void Fearsome_Temper_frightens_a_creature_from_blocking_its_bearer()
    {
        var (game, mine, foe, _) = Enchant("Fearsome Temper", "{2}{R}");
        var (other, second) = (Mine(game), Foe(game, name: "Second"));
        Assert.Equal("5/6", PT(game, mine));
        Wants(game, "Foe");
        Pay(game, mine, "{2}{R}", "can't block");
        Assert.Equal(("Second", "Foe Second"), (CouldBlock(game, mine, foe, second), CouldBlock(game, other, foe, second)));
        Next(game, P1); Next(game, P0);
        Assert.Equal("Foe Second", CouldBlock(game, mine, foe, second));
    }
}
