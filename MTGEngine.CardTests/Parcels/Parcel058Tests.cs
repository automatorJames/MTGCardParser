namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 058: tokens in a number the game counts, tokens that copy, and tokens with abilities of their own; and three that counter a spell.</summary>
public sealed class Parcel058Tests : CardPlay
{
    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants = "", PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false)
    {
        var agent = new Do(wants, no, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string type = "Bear", string name = "Mine", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string type = "Bear", string name = "Foe", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static CardDefinition Relic(string name = "Relic", string cost = "{1}") => Thing(name, cost, "Artifact");

    static CardDefinition Trick(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static CardDefinition Legend(CardDefinition card) => card with { Supertypes = ["Legendary"] };

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static bool Gone(Game game, ObjectId id) => game.State.Object(id) is not { Zone: Zone.Battlefield };

    static bool Attacking(Game game, ObjectId id) => game.State.Object(id).Attacking;

    static ObjectId Token(Game game, string name = null, PlayerId? of = null) => Tokens(game, of).Last(x => name is null || x.Card.Name == name).Id;

    /// <summary>A player's tokens: "2 1/1 Black Creature Harpy, Flying, tapped", or "" for none.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of)
        .GroupBy(x => string.Join(", ", new[] { Looks(game, x.Id) }.Concat(Now(game, x.Id).Keywords.Order()).Concat(new[] { x.Tapped ? "tapped" : "", x.Attacking ? "attacking" : "" }).Where(k => k != "")))
        .Select(x => $"{x.Count()} {x.Key}").Order());

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps.Length == 0 ? [Step.Main1] : steps) Combat(game, step, []);
    }

    static void Declare(Game game, params ObjectId[] attackers)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, attackers);
    }

    static void Finish(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [], blocks);
        game.Emit(new CombatEnded());
    }

    static void Draws(Game game, int count = 1, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static void Bury(Game game, params ObjectId[] dying)
    {
        game.DestroyTogether(dying);
        Settle(game);
    }

    static void Give(Game game, ObjectId id, PlayerId whose, bool yes = true)
    {
        Assert.Equal(yes, game.Sacrifice(whose, id));
        Settle(game);
    }

    static ObjectId Wear(Game game, ObjectId it, ObjectId on)
    {
        game.Emit(new Attached(it, on));
        Settle(game);
        return it;
    }

    static ObjectId Wear(Game game, string card, ObjectId on, PlayerId? of = null) => Wear(game, Put(game, card, of), on);

    /// <summary>Casts a card for all the mana given, X as large as that allows, the ordinary way or as <paramref name="how"/> says.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, string how = null, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == card && Game.AlternativeName(x.Alternative) == how), who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle)
            Settle(game);
        game.Emit(new SummoningSicknessCleared(who));
        return card;
    }

    static ObjectId Spend(Game game, string card, string mana, string how = null, PlayerId? by = null, bool settle = true) =>
        Spend(game, Put(game, card, by, Zone.Hand), mana, how, by, settle);

    /// <summary>Whether a spell of this cost can be paid for with an empty pool, so by what is on the battlefield.</summary>
    static bool Affords(Game game, string cost, string type = "Sorcery")
    {
        var wish = Put(game, Trick(cost, type, "Wish"), P0, Zone.Hand);
        var can = Castable(game, wish, "");
        game.MoveToZone(wish, Zone.Exile);
        return can;
    }

    /// <summary>A token is sacrificed for mana that pays this cost; there is nothing else that could.</summary>
    static void Sacrificed(Game game, string cost)
    {
        var tokens = Tokens(game).Count;
        var wish = Put(game, Trick(cost, "Sorcery", "Wish"), P0, Zone.Hand);
        Assert.True(Castable(game, wish, ""), "no token pays");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wish), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, tokens - 1), (In(game, wish), Tokens(game).Count));
    }

    static void TurnUp(Game game, ObjectId card, string mana)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.DoesNotContain(game.LegalActions(P0), x => x is TurnFaceUp up && up.Permanent == card);
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == card), P0);
        Settle(game);
    }

    /// <summary>In a new turn of the other player's a creature attacks, and this one is told to block it.</summary>
    static bool Blocks(Game game, ObjectId blocker, string keyword = null, string type = "Bear")
    {
        var other = game.State.Object(blocker).Controller == P0 ? P1 : P0;
        game.Emit(new Untapped(blocker));
        Turn(game, other);
        var raider = Put(game, Creature("Raider", 1, 1, type) with { Keywords = keyword is null ? [] : [keyword] }, other);
        Declare(game, raider);
        Assert.True(Attacking(game, raider));
        Combat(game, Step.DeclareBlockers, [raider], (blocker, raider));
        var did = game.State.Object(blocker).Blocks(raider);
        game.Emit(new CombatEnded());
        game.MoveToZone(raider, Zone.Exile);
        return did;
    }

    /// <summary>In a new turn of its controller's this creature attacks, and a creature of that type is told to block it.</summary>
    static bool Blockable(Game game, ObjectId attacker, string type = "Bear")
    {
        var owner = game.State.Object(attacker).Controller;
        game.Emit(new Untapped(attacker));
        Turn(game, owner);
        var guard = Put(game, Creature("Guard", 1, 9, type), owner == P0 ? P1 : P0);
        Declare(game, attacker);
        Assert.True(Attacking(game, attacker));
        Combat(game, Step.DeclareBlockers, [attacker], (guard, attacker));
        var did = game.State.Object(guard).Blocks(attacker);
        game.Emit(new CombatEnded());
        game.MoveToZone(guard, Zone.Exile);
        return did;
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    [Theory]
    [InlineData("Creature", true, Zone.Graveyard)]
    [InlineData("Creature", false, Zone.Battlefield)]
    [InlineData("Artifact", true, Zone.Battlefield)]
    public void Silumgar_Sorcerer_counters_a_creature_spell_for_a_creature_exploited(string type, bool exploits, Zone zone)
    {
        var game = Start(new Do("Mine|Theirs", yes: exploits, few: !exploits));
        var mine = Mine(game);
        Turn(game, P1);
        var spell = Cast(game, type == "Creature" ? Creature("Theirs") : Relic("Theirs"), P1, settle: false);
        var it = Play(game, "Silumgar Sorcerer", "{1}{U}{U}");
        Assert.Equal((zone, exploits ? Zone.Graveyard : Zone.Battlefield, "2/1", true), (In(game, spell), In(game, mine), PT(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Creature", Zone.Graveyard)]
    [InlineData("Artifact", Zone.Graveyard)]
    [InlineData("Enchantment", Zone.Battlefield)]
    public void Voracious_Greatshark_counters_an_artifact_or_creature_spell(string type, Zone zone)
    {
        var game = Start();
        Turn(game, P1);
        var spell = Cast(game, Thing("Theirs", "{1}", type), P1, settle: false);
        var it = Play(game, "Voracious Greatshark", "{3}{U}{U}");
        Assert.Equal((zone, Zone.Battlefield), (In(game, spell), In(game, it)));
    }

    [Theory]
    [InlineData("Instant", true)]
    [InlineData("Sorcery", true)]
    [InlineData("Creature", false)]
    public void Stratus_Dancer_turned_up_counters_an_instant_or_sorcery_spell(string type, bool countered)
    {
        var game = Start();
        var it = Spend(game, "Stratus Dancer", "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        Turn(game, P1);
        Cast(game, type == "Creature" ? Creature("Theirs") : Trick("{1}", type), P1, settle: false);
        TurnUp(game, it, "{1}{U}");
        Assert.Equal((countered, "3/2", 1, true), (game.Log.OfType<Countered>().Any(), PT(game, it), Counters(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Stratus_Dancer_cast_face_up_counters_nothing()
    {
        var game = Start();
        Assert.Equal("2/1 Blue Creature Djinn Monk", Looks(game, Play(game, "Stratus Dancer", "{1}{U}")));
    }

    [Theory]
    [InlineData("Enchantment", 0, Zone.Graveyard)]
    [InlineData("Enchantment", 1, Zone.Graveyard)]
    [InlineData("Artifact", 1, Zone.Battlefield)]
    public void Presence_of_the_Master_counters_every_enchantment_spell(string type, int who, Zone zone)
    {
        var game = Start();
        Play(game, "Presence of the Master", "{3}{W}");
        Turn(game, new PlayerId(who));
        Assert.Equal(zone, In(game, Cast(game, Thing("Spell", "{1}", type), new PlayerId(who))));
    }

    [Fact]
    public void Goldvein_Hydra_leaves_a_tapped_Treasure_for_each_point_of_its_last_power()
    {
        var game = Start(new Do("Goldvein Hydra"));
        var it = Spend(game, "Goldvein Hydra", "{3}{G}");
        Assert.Equal(("3/3", true, true, true), (PT(game, it), Has(game, it, "Vigilance"), Has(game, it, "Trample"), Has(game, it, "Haste")));
        Cast(game, "Giant Growth");
        Cast(game, "Murder");
        Assert.Equal((Zone.Graveyard, "6 Colorless Artifact Treasure, tapped"), (In(game, it), Made(game)));
    }

    [Fact]
    public void Threefold_Thunderhulk_makes_Gnomes_equal_to_its_power_as_it_enters_and_attacks()
    {
        var game = Start();
        var it = Play(game, "Threefold Thunderhulk", "{7}");
        Assert.Equal(("3/3", "3 1/1 Colorless Artifact Creature Gnome"), (PT(game, it), Made(game)));
        Pay(game, it, "{2}", "sacrifice another artifact");
        Assert.Equal(("4/4", 2), (PT(game, it), Tokens(game).Count));
        Declare(game, it);
        Assert.Equal("6 1/1 Colorless Artifact Creature Gnome", Made(game));
        Bury(game, [.. Tokens(game).Select(x => x.Id)]);
        Assert.False(Offered(game, it, "{2}"));
    }

    [Theory]
    [InlineData("{6}{W}", 5, "6/7", 1)]
    [InlineData("{5}{W}", 4, "5/6", 0)]
    public void Jacked_Rabbit_brings_Rabbits_equal_to_its_power(string mana, int counters, string pt, int drawn)
    {
        var game = Start();
        var it = Spend(game, "Jacked Rabbit", mana);
        Assert.Equal((counters, pt, drawn), (Counters(game, it), PT(game, it), Hand(game)));
        Declare(game, it);
        Assert.Equal($"{counters + 1} 1/1 White Creature Rabbit", Made(game));
    }

    [Fact]
    public void Nadier_grows_as_your_tokens_leave_and_leaves_Elf_Warriors_equal_to_its_power()
    {
        var game = Start(new Do("Nadier, Agent of the Duskenel"));
        var it = Play(game, "Nadier, Agent of the Duskenel", "{5}{B}");
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Bury(game, Token(game), Token(game, of: P1), Mine(game));
        Assert.Equal("4/4", PT(game, it));
        Cast(game, "Unsummon");
        Assert.Equal((Zone.Hand, "1 1/1 White Creature Soldier; 4 1/1 Green Creature Elf Warrior"), (In(game, it), Made(game)));
    }

    [Fact]
    public void Hare_Apparent_brings_a_Rabbit_for_each_other_one()
    {
        var game = Start();
        Play(game, "Hare Apparent", "{1}{W}");
        Assert.Equal("", Made(game));
        Put(game, "Hare Apparent", P1);
        Mine(game, type: "Rabbit");
        Play(game, "Hare Apparent", "{1}{W}");
        Assert.Equal("1 1/1 White Creature Rabbit", Made(game));
        Play(game, "Hare Apparent", "{1}{W}");
        Assert.Equal("3 1/1 White Creature Rabbit", Made(game));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(0, false)]
    public void Ribtruss_Roaster_makes_a_Pest_for_each_of_its_counters(int eaten, bool dies)
    {
        var game = Start(new Do("Food"));
        if (eaten > 0) { Mine(game, name: "Food"); Mine(game, name: "Food"); }
        var it = Play(game, "Ribtruss Roaster", "{4}{G}");
        Assert.Equal((eaten, $"{3 + eaten}/{3 + eaten}"), (Counters(game, it), PT(game, it)));
        Turn(game, P1, Step.End);
        Assert.Equal("", Made(game));
        Turn(game, P0);
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        if (dies) game.Destroy(it);
        Settle(game);
        Assert.Equal(eaten == 0 ? "" : "2 1/1 Black Green Creature Pest", Made(game));
        if (eaten == 0) return;
        Bury(game, Token(game));
        Assert.Equal("21:20", Lives(game));
    }

    [Fact]
    public void Big_Mother_Mouser_doubles_its_counters_and_leaves_a_Robot_for_each()
    {
        var game = Start();
        var it = Play(game, "Big Mother Mouser", "{4}");
        Assert.Equal("2/2", PT(game, it));
        Declare(game, it);
        Assert.Equal("4/4", PT(game, it));
        Bury(game, it);
        Assert.Equal("4 1/1 Colorless Artifact Creature Robot", Made(game));
    }

    [Fact]
    public void Royal_Talon_Fighter_Jet_brings_Soldiers_for_its_counters_as_it_enters_and_attacks()
    {
        var game = Start();
        var it = Spend(game, "Royal Talon Fighter Jet", "{3}{W}{W}");
        Assert.Equal((3, "3 1/1 White Creature Soldier"), (Counters(game, it), Made(game)));
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "", "crew");
        Assert.Equal(("5/5", true, 2), (PT(game, it), Has(game, it, "Flying"), Tokens(game).Count(x => x.Tapped)));
        Declare(game, it);
        Assert.Equal(7, Tokens(game).Count);
    }

    [Theory]
    [InlineData("now", "1 2/2 White Creature Knight, Vigilance")]
    [InlineData("last turn", "")]
    [InlineData("never", "")]
    public void Militant_Angel_brings_a_Knight_if_you_attacked(string attacked, string made)
    {
        var game = Start();
        var mine = Mine(game);
        if (attacked != "never") Fight(game, [mine]);
        if (attacked == "last turn") { Turn(game, P1); Fight(game, [Foe(game)]); Turn(game, P0); }
        else Combat(game, Step.Main2, []);
        var it = Play(game, "Militant Angel", "{3}{W}{W}");
        Assert.Equal((made, true, true), (Made(game), Has(game, it, "Flying"), Has(game, it, "Lifelink")));
    }

    [Fact]
    public void Silverwing_Squadron_is_as_big_as_your_army_and_adds_a_Knight()
    {
        var game = Start();
        Mine(game); Foe(game);
        var it = Play(game, "Silverwing Squadron", "{5}{W}");
        Assert.Equal(("2/2", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        Declare(game, it);
        Assert.Equal(("1 2/2 White Creature Knight, Vigilance", "3/3"), (Made(game), PT(game, it)));
    }

    [Fact]
    public void Abhorrent_Overlord_brings_Harpies_for_devotion_and_eats_a_creature_each_upkeep()
    {
        var game = Start(new Do("Harpy"));
        Put(game, Thing("Shrine", "{1}{B}{B/R}", "Enchantment"), P0);
        Put(game, Thing("Shrine", "{B}{B}", "Enchantment"), P1);
        var it = Play(game, "Abhorrent Overlord", "{5}{B}{B}");
        Assert.Equal(("4 1/1 Black Creature Harpy, Flying", true), (Made(game), Has(game, it, "Flying")));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(4, Tokens(game).Count);
        Begin(game, Step.Upkeep);
        Assert.Equal((3, Zone.Battlefield), (Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Evangel_of_Heliod_brings_Soldiers_for_devotion_to_white()
    {
        var game = Start();
        Put(game, Thing("Shrine", "{2}{W}{G/W}{B}", "Enchantment"), P0);
        Put(game, Thing("Shrine", "{W}{W}", "Enchantment"), P1);
        Play(game, "Evangel of Heliod", "{4}{W}{W}");
        Assert.Equal("4 1/1 White Creature Soldier", Made(game));
    }

    [Fact]
    public void Dune_Brood_Nephilim_raises_a_Sand_for_each_of_your_lands()
    {
        var game = Start();
        foreach (var land in new[] { "Forest", "Plains", "Mutavault" }) game.Emit(new Tapped(Put(game, land)));
        Put(game, "Plains", P1);
        var it = Play(game, "Dune-Brood Nephilim", "{B}{R}{G}{W}");
        var foe = Foe(game, 0, 9);
        Fight(game, [it], (foe, it));
        Assert.Equal("", Made(game));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(("3 1/1 Colorless Creature Sand", "20:17"), (Made(game), Lives(game)));
    }

    [Fact]
    public void Honden_of_Lifes_Web_makes_a_Spirit_for_each_of_your_Shrines()
    {
        var game = Start();
        Play(game, "Honden of Life's Web", "{4}{G}");
        Put(game, "Honden of Seeing Winds");
        Put(game, "Honden of Seeing Winds", P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", Made(game));
        Begin(game, Step.Upkeep);
        Assert.Equal("2 1/1 Colorless Creature Spirit", Made(game));
    }

    [Fact]
    public void Great_Desert_Prospector_brings_a_Powerstone_for_each_other_creature()
    {
        var game = Start();
        Mine(game); Foe(game);
        Play(game, "Great Desert Prospector", "{4}{W}");
        Assert.Equal(("1 Colorless Artifact Powerstone, tapped", false), (Made(game), Affords(game, "{1}", "Artifact")));
        game.Emit(new Untapped(Token(game)));
        Assert.Equal((true, false, false), (Affords(game, "{1}", "Artifact"), Affords(game, "{1}"), Affords(game, "{W}", "Artifact")));
        game.Emit(new Tapped(Token(game)));
        Mine(game);
        Play(game, "Great Desert Prospector", "{4}{W}");
        Assert.Equal("4 Colorless Artifact Powerstone, tapped", Made(game));
    }

    [Fact]
    public void Infinite_Guideline_Station_counts_your_multicolored_permanents()
    {
        var game = Start();
        Mine(game, cost: "{G}{W}"); Mine(game); Foe(game, cost: "{G}{W}");
        var it = Play(game, "Infinite Guideline Station", "{W}{U}{B}{R}{G}");
        Assert.Equal("2 2/2 Colorless Artifact Creature Robot, tapped", Made(game));
        var big = Mine(game, 11, 11, name: "Big");
        Wants(game, "Big|Small");
        OnlyAsASorcery(game, it, "", "station");
        Pay(game, it, "", "station");
        Assert.Equal((11, true, "White Blue Black Red Green Artifact Spacecraft"), (Counters(game, it, "charge"), Tapped(game, big), Looks(game, it)));
        Mine(game, 1, 1, name: "Small");
        Pay(game, it, "", "station");
        Assert.Equal(("7/15", true), (PT(game, it), Has(game, it, "Flying")));
        Declare(game, it);
        Assert.Equal((true, 2), (Attacking(game, it), Hand(game)));
    }

    [Fact]
    public void Phylath_brings_Plants_for_basic_lands_and_landfall_grows_one()
    {
        var game = Start(new Do("Plant"));
        foreach (var land in new[] { "Forest", "Mountain", "Mutavault" }) game.Emit(new Tapped(Put(game, land)));
        Put(game, "Plains", P1);
        Play(game, "Phylath, World Sculptor", "{4}{R}{G}");
        Assert.Equal("2 0/1 Green Creature Plant", Made(game));
        Enter(game, "Plains", P1);
        Assert.Equal("2 0/1 Green Creature Plant", Made(game));
        PlayLand(game, "Forest");
        Assert.Equal("1 0/1 Green Creature Plant; 1 4/5 Green Creature Plant", Made(game));
    }

    [Fact]
    public void Wingmantle_Chaplain_brings_a_Bird_for_each_defender_and_each_later_one()
    {
        var game = Start();
        var wall = Creature("Wall", 0, 4, "Wall") with { Keywords = ["Defender"] };
        Put(game, wall, P0); Put(game, wall, P1); Mine(game);
        var it = Play(game, "Wingmantle Chaplain", "{3}{W}");
        Assert.Equal(("2 1/1 White Creature Bird, Flying", true), (Made(game), Has(game, it, "Defender")));
        Cast(game, Bear);
        Cast(game, wall with { Keywords = ["Defender", "Flash"] }, P1);
        Assert.Equal(2, Tokens(game).Count);
        Cast(game, wall);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData(0, "{7}{R}{R}")]
    [InlineData(3, "{4}{R}{R}")]
    [InlineData(9, "{R}{R}")]
    public void Cavern_Hoard_Dragon_is_cheaper_and_richer_by_their_artifacts(int theirs, string mana)
    {
        var game = Start();
        Put(game, Relic(), P0);
        for (var i = 0; i < theirs; i++) Put(game, Relic(), P1);
        var it = Play(game, "Cavern-Hoard Dragon", mana);
        Assert.Equal((true, true, true), (Has(game, it, "Flying"), Has(game, it, "Trample"), Has(game, it, "Haste")));
        Fight(game, [it]);
        Assert.Equal((theirs, 0, 14), (On(game, "Treasure"), Tokens(game, P1).Count, Life(game, P1)));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Gadrak_attacks_only_with_four_artifacts(int artifacts, bool attacks)
    {
        var game = Start();
        var it = Play(game, "Gadrak, the Crown-Scourge", "{2}{R}");
        for (var i = 0; i < artifacts; i++) Put(game, Relic(), P0);
        for (var i = 0; i < 4; i++) Put(game, Relic(), P1);
        Declare(game, it);
        Assert.Equal((attacks, true), (Attacking(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Gadrak_brings_a_Treasure_for_each_nontoken_creature_that_died()
    {
        var game = Start();
        Cast(game, "Raise the Alarm");
        Bury(game, Mine(game), Foe(game), Token(game), Put(game, Relic(), P0));
        Play(game, "Gadrak, the Crown-Scourge", "{2}{R}");
        Begin(game, Step.End);
        Assert.Equal(2, On(game, "Treasure"));
        Turn(game, P1);
        Bury(game, Foe(game));
        Begin(game, Step.End, P1);
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal(2, On(game, "Treasure"));
    }

    [Fact]
    public void The_Ooze_turns_counters_and_graveyard_cards_into_Mutagen()
    {
        var game = Start(new Do("Corpse|Mine"));
        var it = Play(game, "The Ooze", "{2}");
        var (mine, plain, foe) = (Mine(game), Mine(game, name: "Plain"), Foe(game));
        Count(game, mine, "+1/+1", 2);
        Count(game, mine, "charge", 1);
        Count(game, foe, "+1/+1", 1);
        Bury(game, plain, foe);
        Assert.Equal("", Made(game));
        game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        Assert.Equal("2 Colorless Artifact Mutagen", Made(game));
        var corpse = Dead(game, Creature("Corpse"), P1);
        Pay(game, it, "{T}", "exile target card");
        Assert.Equal((Zone.Exile, 3), (In(game, corpse), Tokens(game).Count));
        var grown = Mine(game);
        OnlyAsASorcery(game, Token(game), "{1}{T}");
        Pay(game, Token(game), "{1}{T}", "+1/+1 counter on target creature");
        Assert.Equal(("3/3", 2), (PT(game, grown), Tokens(game).Count));
    }

    [Fact]
    public void Sporogenesis_makes_Saprolings_of_fungus_counters()
    {
        var game = Start(new Do("Soldier|Foe|Mine"));
        var it = Play(game, "Sporogenesis", "{3}{G}");
        Cast(game, "Raise the Alarm");
        var (mine, foe) = (Mine(game), Foe(game));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(0, Counters(game, foe, "fungus"));
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep);
        Assert.Equal((2, 0), (Counters(game, foe, "fungus"), Tokens(game).Sum(x => Counters(game, x.Id, "fungus"))));
        Bury(game, foe);
        Assert.Equal("2 1/1 Green Creature Saproling; 2 1/1 White Creature Soldier", Made(game));
        Wants(game, "Mine", yes: false, few: true);
        Begin(game, Step.Upkeep);
        Wants(game, "Mine");
        Assert.Equal(0, Counters(game, mine, "fungus"));
        Begin(game, Step.Upkeep);
        var (other, relic) = (Foe(game), Put(game, Relic(), P1));
        Count(game, other, "fungus", 3);
        Count(game, relic, "fungus", 1);
        Bury(game, relic);
        Assert.Equal((4, 1), (Tokens(game).Count, Counters(game, mine, "fungus")));
        Bury(game, it);
        Assert.Equal((0, 0), (Counters(game, mine, "fungus"), Counters(game, other, "fungus")));
        Bury(game, other);
        Assert.Equal(4, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Plains", "Island", 2)]
    [InlineData("Plains", "Forest", 2)]
    [InlineData("Forest", "Forest", 1)]
    public void Jotun_Owl_Keeper_leaves_a_Bird_for_each_age_counter(string land, string second, int birds)
    {
        var game = Start();
        var it = Play(game, "Jötun Owl Keeper", "{2}{W}");
        var plains = Put(game, land);
        Begin(game, Step.Upkeep);
        if (land != "Forest")
        {
            Assert.Equal((1, Zone.Battlefield, true), (Counters(game, it, "age"), In(game, it), Tapped(game, plains)));
            game.Emit(new Untapped(plains));
            Put(game, second);
            Begin(game, Step.Upkeep);
            Assert.Equal((second == "Island" ? Zone.Battlefield : Zone.Graveyard, second == "Island" ? 0 : 2), (In(game, it), Tokens(game).Count));
            Dies(game, it);
        }
        Assert.Equal((Zone.Graveyard, $"{birds} 1/1 White Creature Bird, Flying"), (In(game, it), Made(game)));
    }

    [Fact]
    public void Kessig_Cagebreakers_brings_attacking_Wolves_for_creature_cards_in_your_graveyard()
    {
        var game = Start();
        Dead(game, Bear); Dead(game, Bear); Dead(game, Relic()); Dead(game, Bear, P1);
        var it = Play(game, "Kessig Cagebreakers", "{4}{G}");
        Declare(game, it);
        Assert.Equal("2 2/2 Green Creature Wolf, tapped, attacking", Made(game));
        Finish(game);
        Assert.Equal(13, Life(game, P1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Kemba_brings_a_Cat_for_each_Equipment_she_wears(bool dies)
    {
        var game = Start();
        var it = Play(game, "Kemba, Kha Regent", "{1}{W}{W}");
        Wear(game, "Vulshok Morningstar", it); Wear(game, "Bonesplitter", it, P1); Wear(game, "Rancor", it);
        Wear(game, "Bonesplitter", Mine(game));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", Made(game));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        if (dies) game.Destroy(it);
        Settle(game);
        Assert.Equal((dies, "2 2/2 White Creature Cat"), (Gone(game, it), Made(game)));
    }

    [Fact]
    public void Kinsbaile_Borderguard_leaves_a_Kithkin_for_every_counter()
    {
        var game = Start();
        Mine(game, type: "Kithkin"); Mine(game, type: "Kithkin"); Mine(game); Foe(game, type: "Kithkin");
        var it = Play(game, "Kinsbaile Borderguard", "{1}{W}{W}");
        Assert.Equal("3/3", PT(game, it));
        Count(game, it, "charge", 1);
        Bury(game, it);
        Assert.Equal("3 1/1 White Creature Kithkin Soldier", Made(game));
    }

    [Fact]
    public void Seed_the_Land_gives_a_Snake_to_whoever_the_land_belongs_to()
    {
        var game = Start();
        Play(game, "Seed the Land", "{2}{G}{G}");
        PlayLand(game, "Forest");
        Assert.Equal(("1 1/1 Green Creature Snake", ""), (Made(game), Made(game, P1)));
        Enter(game, "Plains", P1); Enter(game, "Plains", P1);
        Assert.Equal((1, "2 1/1 Green Creature Snake"), (Tokens(game).Count, Made(game, P1)));
    }

    [Fact]
    public void Slaughter_Specialist_gives_them_a_Human_and_grows_as_their_creatures_die()
    {
        var game = Start();
        var it = Play(game, "Slaughter Specialist", "{1}{B}");
        Assert.Equal(("", "1 1/1 White Creature Human"), (Made(game), Made(game, P1)));
        Bury(game, Mine(game));
        Assert.Equal("3/3", PT(game, it));
        Bury(game, Token(game, of: P1));
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Marching_Duodrone_gives_each_player_a_Treasure()
    {
        var game = Start();
        var it = Play(game, "Marching Duodrone", "{2}");
        Assert.Equal("", Made(game));
        Declare(game, it);
        Assert.Equal(("1 Colorless Artifact Treasure", "1 Colorless Artifact Treasure"), (Made(game), Made(game, P1)));
        Finish(game);
        Begin(game, Step.Main2);
        Sacrificed(game, "{U}");
    }

    [Fact]
    public void Edge_Rover_leaves_each_player_a_Lander()
    {
        var game = Start();
        var it = Play(game, "Edge Rover", "{G}");
        Assert.True(Has(game, it, "Reach"));
        Bury(game, it);
        Assert.Equal(("1 Colorless Artifact Lander", "1 Colorless Artifact Lander"), (Made(game), Made(game, P1)));
        Pay(game, Token(game), "{2}{T}", "search your library for a basic land");
        Assert.Equal((0, 39, true), (Tokens(game).Count, Library(game), Tapped(game, game.Find("Forest").Id)));
        Pay(game, Token(game, of: P1), "{2}{T}", by: P1);
        Assert.Equal((39, 1), (Library(game, P1), On(game, "Plains", P1)));
    }

    [Fact]
    public void Wanted_Scoundrels_leave_an_opponent_two_Treasures()
    {
        var game = Start();
        Bury(game, Play(game, "Wanted Scoundrels", "{1}{B}"));
        Assert.Equal(("", "2 Colorless Artifact Treasure"), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Forbidden_Orchard_gives_them_a_Spirit_whenever_it_makes_mana()
    {
        var game = Start();
        var it = PlayLand(game, "Forbidden Orchard");
        Assert.Equal(("BGRUW", ""), (TapsFor(game, it), Made(game, P1)));
        var spell = Put(game, Trick("{U}"), P0, Zone.Hand);
        Assert.True(Castable(game, spell, ""));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal((true, "", "1 1/1 Colorless Creature Spirit"), (Tapped(game, it), Made(game), Made(game, P1)));
        game.Emit(new Untapped(it));
        game.Emit(new Tapped(it));
        Settle(game);
        Assert.Single(Tokens(game, P1));
    }

    [Fact]
    public void Relic_Robber_leaves_the_player_it_hits_a_Construct_that_hurts_them()
    {
        var game = Start();
        var it = Play(game, "Relic Robber", "{2}{R}");
        Assert.True(Has(game, it, "Haste"));
        Fight(game, [it]);
        Assert.Equal(("", "1 0/1 Colorless Artifact Creature Construct Goblin"), (Made(game), Made(game, P1)));
        var token = Token(game, of: P1);
        Begin(game, Step.Upkeep);
        Assert.Equal("20:18", Lives(game));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("20:17", false, true), (Lives(game), Blocks(game, token), Blocks(game, Foe(game))));
    }

    [Fact]
    public void Goblin_Spymaster_gives_them_a_Goblin_that_makes_them_attack()
    {
        var game = Start();
        var it = Play(game, "Goblin Spymaster", "{2}{R}");
        Assert.True(Has(game, it, "FirstStrike"));
        Begin(game, Step.End);
        Assert.Equal(("", ""), (Made(game), Made(game, P1)));
        Turn(game, P1);
        var foe = Foe(game);
        Declare(game);
        Assert.False(Attacking(game, foe));
        Begin(game, Step.End, P1);
        Assert.Equal(("", "1 1/1 Red Creature Goblin"), (Made(game), Made(game, P1)));
        Turn(game, P0);
        Declare(game);
        Assert.False(Attacking(game, it));
        Turn(game, P1);
        Declare(game);
        Assert.Equal((true, true), (Attacking(game, foe), Attacking(game, Token(game, of: P1))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mirrorhall_Mimic_enters_as_a_copy_that_is_also_a_Spirit(bool copies)
    {
        var game = Start(new Do("Foe", yes: copies, few: !copies));
        Mine(game);
        Foe(game, 3, 4, "Elk");
        var it = Play(game, "Mirrorhall Mimic // Ghastly Mimicry", "{3}{U}");
        if (copies) Assert.Equal(("3/4 Green Creature Elk Spirit", "Foe"), (Looks(game, it), game.State.Object(it).Card.Name));
        else Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Ghastly_Mimicry_copies_the_creature_it_is_on_each_upkeep_and_is_exiled()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Legend(Creature("Foe", 3, 4, "Elk")), P1);
        var it = Dead(game, Named("Mirrorhall Mimic // Ghastly Mimicry"));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == it);
        Spend(game, it, "{3}{U}{U}", "with disturb");
        Assert.Equal((Zone.Battlefield, foe), (In(game, it), game.State.Object(it).AttachedTo));
        Count(game, foe, "+1/+1", 1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("", ""), (Made(game), Made(game, P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal(("1 3/4 Green Creature Elk Spirit", 1), (Made(game), On(game, "Foe")));
        Bury(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Uugguu_splits_another_nontoken_Ooze_that_dies_in_two()
    {
        var game = Start();
        var it = Play(game, "Uugguu, the Omniplasm", "{B}{G}{U}");
        Bury(game, Mine(game), Foe(game, type: "Ooze"));
        Assert.Equal("", Made(game));
        Bury(game, Put(game, Legend(Creature("Blob", 5, 6, "Ooze") with { Keywords = ["Trample"] }), P0));
        Assert.Equal(("2 2/2 Green Creature Ooze, Trample", 2), (Made(game), On(game, "Blob")));
        Bury(game, Token(game));
        Assert.Single(Tokens(game));
        Bury(game, it);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Impostor_Syndrome_copies_a_nontoken_creature_that_hits_a_player()
    {
        var game = Start();
        Play(game, "Impostor Syndrome", "{4}{U}{U}");
        var (mine, foe) = (Put(game, Legend(Creature("Mine", 3, 3)), P0), Foe(game));
        Fight(game, [mine]);
        Assert.Equal((2, "1 3/3 Green Creature Bear"), (On(game, "Mine"), Made(game)));
        Turn(game, P1);
        Fight(game, [foe]);
        Turn(game, P0);
        Fight(game, [Token(game)]);
        Assert.Equal(("18:14", 1, 0), (Lives(game), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Miirym_copies_each_other_nontoken_Dragon_that_enters()
    {
        var game = Start();
        var it = Play(game, "Miirym, Sentinel Wyrm", "{3}{G}{U}{R}");
        Assert.Equal((true, ""), (Has(game, it, "Flying"), Made(game)));
        Put(game, "Shivan Dragon", P1); Settle(game);
        Cast(game, Bear);
        Assert.Equal("", Made(game));
        Play(game, "Gadrak, the Crown-Scourge", "{2}{R}");
        Assert.Equal((2, "1 5/4 Red Creature Dragon, Flying"), (On(game, "Gadrak, the Crown-Scourge"), Made(game)));
    }

    [Theory]
    [InlineData("Miirym, Sentinel Wyrm")]
    [InlineData("Kwia Vigorbloom")]
    public void Ward_two_of_Miirym_and_Kwia_must_be_paid(string card)
    {
        var game = Start(null, new Do(card));
        var it = Put(game, card);
        Turn(game, P1);
        Spend(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Pool(game, "{3}{B}{B}", P1);
        var murder = Put(game, "Murder", P1, Zone.Hand);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == murder), P1);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData("Giant Growth", "Mine", 1)]
    [InlineData("Giant Growth", "Foe", 0)]
    [InlineData("Shatter", "Relic", 1)]
    [InlineData("Symbiosis", "Mine|Other", 0)]
    [InlineData("Divination", "Mine", 0)]
    public void Vesuvan_Duplimancy_copies_the_one_thing_your_spell_targets(string spell, string target, int copies)
    {
        var game = Start(new Do(target));
        Play(game, "Vesuvan Duplimancy", "{3}{U}");
        Put(game, Legend(Creature("Mine")), P0); Mine(game, name: "Other"); Foe(game);
        Put(game, Legend(Relic()), P0);
        Cast(game, spell);
        Assert.Equal(copies, Tokens(game).Count);
        if (copies > 0) Assert.Equal(((target, target == "Mine" ? 2 : 1), target == "Mine" ? "1 2/2 Green Creature Bear" : "1 Colorless Artifact"), ((Tokens(game)[0].Card.Name, On(game, target)), Made(game)));
        Turn(game, P1);
        Cast(game, "Giant Growth", P1);
        Assert.Equal(copies, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Lightning Bolt", "Foe", 0)]
    [InlineData("Lightning Bolt", "Foe", 1)]
    [InlineData("Symbiosis", "Foe|Mine", 1)]
    public void Loki_takes_the_only_creature_your_spell_targets(string spell, string target, int turn)
    {
        var game = Start(new Do(target));
        Play(game, "Loki, God of Lies", "{1}{R}{R}");
        var (_, foe) = (Mine(game), Foe(game, 4, 4));
        if (turn == 1) Turn(game, P1);
        game.Emit(new Tapped(foe));
        Cast(game, spell);
        var taken = spell != "Symbiosis";
        Assert.Equal((taken ? P0 : P1, taken && turn == 0, !(taken && turn == 0)), (game.State.Object(foe).Controller, Has(game, foe, "Haste"), Tapped(game, foe)));
        Turn(game, turn == 0 ? P1 : P0);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
    }

    [Fact]
    public void Storm_lifts_the_creatures_your_spell_targets()
    {
        var game = Start(new Do("Mine|Foe"));
        Put(game, "Storm, Windrider");
        var (mine, foe, other) = (Mine(game), Foe(game), Mine(game, name: "Other"));
        Cast(game, "Symbiosis");
        Assert.Equal((true, true, false), (Has(game, mine, "Flying"), Has(game, foe, "Flying"), Has(game, other, "Flying")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Perch_Protection_gives_an_extra_turn_as_its_gift(bool promised)
    {
        var game = Start(new Do(yes: promised));
        Cast(game, "Perch Protection");
        Assert.Equal(promised ? [P1] : [], game.ExtraTurns);
        if (!promised) Assert.Equal("4 2/2 Blue Creature Bird, Flying", Made(game));
    }

    [Fact]
    public void Donatello_sneaks_in_and_copies_an_artifact_as_he_hits()
    {
        var game = Start(new Do("Relic"));
        Put(game, Relic(), P0); Put(game, Relic("Theirs"), P1);
        var (mine, held, foe) = (Mine(game), Mine(game, name: "Held"), Foe(game));
        var it = Put(game, "Donatello, Gadget Master", P0, Zone.Hand);
        Declare(game, mine, held);
        Combat(game, Step.DeclareBlockers, [mine, held], (foe, held));
        Spend(game, it, "{1}{U}", "with sneak");
        Assert.Equal((Zone.Hand, Zone.Battlefield, true, true), (In(game, mine), In(game, held), Tapped(game, it), Attacking(game, it)));
        Combat(game, Step.CombatDamage, [], (foe, held));
        Assert.Equal((17, 2, "1 Colorless Artifact"), (Life(game, P1), On(game, "Relic"), Made(game)));
    }

    [Fact]
    public void Donatello_is_cast_for_his_cost_and_does_nothing_without_an_artifact_of_yours()
    {
        var game = Start();
        Put(game, Relic(), P1);
        var it = Play(game, "Donatello, Gadget Master", "{2}{U}");
        Assert.False(Tapped(game, it));
        Fight(game, [it]);
        Assert.Equal((17, ""), (Life(game, P1), Made(game)));
    }

    [Fact]
    public void Specimen_Collector_brings_two_tokens_and_leaves_a_copy_of_one()
    {
        var game = Start(new Do("Mine|Crab"));
        Mine(game);
        var it = Play(game, "Specimen Collector", "{4}{U}");
        Assert.Equal("1 0/3 Blue Creature Crab; 1 1/1 Green Creature Squirrel", Made(game));
        Bury(game, it);
        Assert.Equal("1 1/1 Green Creature Squirrel; 2 0/3 Blue Creature Crab", Made(game));
    }

    [Fact]
    public void Extravagant_Replication_copies_another_nonland_permanent_of_yours()
    {
        var game = Start(new Do("Extravagant Replication|Forest|Foe|Relic"));
        Play(game, "Extravagant Replication", "{4}{U}{U}");
        Put(game, "Forest"); Foe(game);
        Begin(game, Step.Upkeep);
        Assert.Equal("", Made(game));
        Put(game, Relic(), P0);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", Made(game));
        Begin(game, Step.Upkeep);
        Assert.Equal("1 Colorless Artifact", Made(game));
    }

    [Fact]
    public void Schema_Thief_copies_an_artifact_of_the_player_it_hits()
    {
        var game = Start(new Do("Mine|Theirs"));
        Put(game, Relic("Mine"), P0); Put(game, Relic("Theirs"), P1);
        var it = Play(game, "Schema Thief", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal((1, 1, 0), (On(game, "Theirs"), On(game, "Theirs", P1), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("stays", "Foe")]
    [InlineData("moves", "Other")]
    [InlineData("goes", "Foe")]
    public void Followed_Footsteps_copies_the_creature_it_is_on_each_upkeep(string what, string copied)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Mine(game, name: "Other"));
        var it = Play(game, "Followed Footsteps", "{3}{U}{U}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("", ""), (Made(game), Made(game, P1)));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        if (what == "moves") game.Emit(new Attached(it, other));
        if (what == "goes") game.DestroyTogether([it, foe]);
        Settle(game);
        Assert.Equal(copied, Assert.Single(Tokens(game)).Card.Name);
    }

    [Theory]
    [InlineData(true, "1 8/8 Blue Creature Octopus")]
    [InlineData(false, "")]
    public void Octomancer_gives_an_Octopus_and_copies_it_the_same_turn(bool promised, string made)
    {
        var game = Start(new Do("Soldier|Octopus", yes: promised));
        Turn(game, P1);
        Cast(game, "Raise the Alarm");
        Turn(game, P0);
        Play(game, "Octomancer", "{3}{G}{U}");
        Assert.Equal(("2 1/1 White Creature Soldier", made), (Made(game), Made(game, P1)));
        Begin(game, Step.End);
        Assert.Equal((promised ? "1 8/8 Blue Creature Octopus; 2 1/1 White Creature Soldier" : "2 1/1 White Creature Soldier", made), (Made(game), Made(game, P1)));
        Turn(game, P1);
        Cast(game, "Raise the Alarm", P1);
        Begin(game, Step.End, P1);
        Assert.Equal(promised ? 4 : 3, Tokens(game).Count);
    }

    [Fact]
    public void Necroduality_doubles_each_nontoken_Zombie()
    {
        var game = Start();
        Play(game, "Necroduality", "{3}{U}");
        Cast(game, Bear);
        Put(game, Creature("Theirs", type: "Zombie"), P1); Settle(game);
        Assert.Equal("", Made(game));
        Cast(game, Creature("Walker", 3, 3, "Zombie", "{B}"));
        Assert.Equal(("1 3/3 Black Creature Zombie", 2), (Made(game), On(game, "Walker")));
    }

    [Fact]
    public void Splitting_Slime_splits_as_it_becomes_monstrous()
    {
        var game = Start();
        var it = Play(game, "Splitting Slime", "{3}{G}{G}");
        Pay(game, it, "{4}{G}{G}");
        Assert.Equal(("6/6", "1 3/3 Green Creature Ooze"), (PT(game, it), Made(game)));
        Pay(game, it, "{4}{G}{G}");
        Assert.Equal(("6/6", 1), (PT(game, it), Tokens(game).Count));
        Pay(game, Token(game), "{4}{G}{G}");
        Assert.Equal("1 3/3 Green Creature Ooze; 1 6/6 Green Creature Ooze", Made(game));
    }

    [Fact]
    public void Bloodforged_Battle_Axe_makes_a_copy_that_does_the_same()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Bloodforged Battle-Axe", "{1}");
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Pay(game, it, "{2}", "equip");
        Assert.Equal("4/2", PT(game, mine));
        Fight(game, [other]);
        Assert.Equal("", Made(game));
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal(("1 Colorless Artifact Equipment, Equip", 2, null), (Made(game), On(game, "Bloodforged Battle-Axe"), game.State.Object(Token(game)).AttachedTo));
        Turn(game, P0);
        Pay(game, Token(game), "{2}", "equip");
        Assert.Equal("6/2", PT(game, mine));
        game.Emit(new Untapped(mine));
        Fight(game, [mine]);
        Assert.Equal((3, 8), (Tokens(game).Count, Life(game, P1)));
    }

    [Fact]
    public void Conclave_Evangelist_copies_itself_as_it_hits()
    {
        var game = Start();
        var it = Play(game, "Conclave Evangelist", "{3}{G}{W}");
        Declare(game, it);
        Assert.Equal((true, ""), (Has(game, it, "Myriad"), Made(game)));
        Finish(game);
        Assert.Equal(("1 4/4 White Green Creature Cleric Elephant, Myriad", 16), (Made(game), Life(game, P1)));
        Turn(game, P0);
        Fight(game, [Token(game)]);
        Assert.Equal((2, 12), (Tokens(game).Count, Life(game, P1)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Watchful_Radstag_copies_itself_as_it_evolves(bool dies)
    {
        var game = Start();
        var it = Play(game, "Watchful Radstag", "{2}{G}");
        Count(game, it, "+1/+1", 1);
        Cast(game, Creature("Even", 3, 3));
        Assert.Equal(("3/3", ""), (PT(game, it), Made(game)));
        Cast(game, Creature("Tall", 1, 4), settle: false);
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal("4/4", PT(game, it));
        if (dies) game.Destroy(it);
        Settle(game);
        Assert.Equal("1 2/2 Green Creature Elk Mutant, Evolve", Made(game));
    }

    [Theory]
    [InlineData("Homunculus Horde", "{3}{U}", "1 2/2 Blue Creature Homunculus")]
    [InlineData("Emrakul's Messenger", "{1}{U}", "1 0/1 Colorless Creature Eldrazi Spawn")]
    [InlineData("Foggy Swamp Spirit Keeper", "{1}{U}{B}", "1 1/1 Colorless Creature Spirit")]
    [InlineData("Thopter Fabricator", "{2}{U}", "1 1/1 Colorless Artifact Creature Thopter, Flying")]
    public void Homunculus_Horde_Emrakuls_Messenger_Foggy_Swamp_Spirit_Keeper_and_Thopter_Fabricator_reward_the_second_card(string card, string mana, string made)
    {
        var game = Start();
        var it = Play(game, card, mana);
        Draws(game, 2, P1);
        Draws(game);
        Assert.Equal("", Made(game));
        Draws(game);
        Assert.Equal(made, Made(game));
        if (card[0] == 'H') Bury(game, Token(game));
        Draws(game, 2);
        Assert.Equal(card[0] == 'H' ? "" : made, Made(game));
        if (card[0] != 'H') Bury(game, Token(game));
        Turn(game, P1);
        Draws(game, 2);
        Assert.Equal(made, Made(game));
        Assert.Equal(card switch
        {
            "Homunculus Horde" => "2/2 Blue Creature Homunculus",
            "Emrakul's Messenger" => "2/1 Colorless Creature Eldrazi Faerie Rogue Flying",
            "Foggy Swamp Spirit Keeper" => "2/4 Blue Black Creature Ally Druid Human Lifelink",
            _ => "Blue Artifact Vehicle Flying",
        }, string.Join(" ", Now(game, it).Keywords.Where(x => x is not ("Devoid" or "Crew")).Prepend(Looks(game, it))));
    }

    [Fact]
    public void Tokens_of_Emrakuls_Messenger_and_Foggy_Swamp_Spirit_Keeper_are_what_they_say()
    {
        var game = Start();
        var it = Put(game, "Emrakul's Messenger");
        Draws(game, 2);
        Sacrificed(game, "{C}");
        game.MoveToZone(it, Zone.Exile);
        Put(game, "Foggy Swamp Spirit Keeper");
        Turn(game, P0);
        Draws(game, 2);
        OnlySpiritsMeet(game, Token(game));
    }

    /// <summary>"This token can't block or be blocked by non-Spirit creatures."</summary>
    static void OnlySpiritsMeet(Game game, ObjectId token) =>
        Assert.Equal((false, true, false, true), (Blocks(game, token), Blocks(game, token, type: "Spirit"), Blockable(game, token), Blockable(game, token, "Spirit")));

    [Fact]
    public void Thopter_Fabricator_is_crewed_by_two_power()
    {
        var game = Start();
        var it = Play(game, "Thopter Fabricator", "{2}{U}");
        Mine(game, 1, 1);
        Assert.False(Offered(game, it, "", "crew"));
        Mine(game, 1, 1);
        Pay(game, it, "", "crew");
        Assert.Equal("4/4 Blue Artifact Creature Vehicle", Looks(game, it));
    }

    [Fact]
    public void Leitmotif_Composer_draws_and_copies_itself_for_big_spells()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Leitmotif Composer", "{2}{U}");
        Cast(game, Trick("{4}"));
        Cast(game, Relic(cost: "{5}"));
        Cast(game, Trick("{5}", "Instant"), P1);
        Assert.Equal("", Made(game));
        Cast(game, Trick("{4}{U}"));
        Assert.Equal(("1 2/2 Blue Creature Bard Human", 2), (Made(game), On(game, "Leitmotif Composer")));
        Spend(game, "Blaze", "{4}{R}");
        Assert.Equal(3, Tokens(game).Count);
        Fight(game, [it]);
        Assert.Equal((1, 14), (Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 20)]
    public void Leitmotif_Composers_cant_be_blocked_for_a_turn(bool used, int life)
    {
        var game = Start();
        var (it, other) = (Play(game, "Leitmotif Composer", "{2}{U}"), Put(game, "Leitmotif Composer"));
        var bear = Mine(game);
        if (used) Pay(game, it, "{2}{U}");
        var walls = new[] { Foe(game, 0, 9), Foe(game, 0, 9), Foe(game, 0, 9) };
        Fight(game, [it, other, bear], (walls[0], it), (walls[1], other), (walls[2], bear));
        Assert.Equal(life, Life(game, P1));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it], (walls[0], it));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Everquill_Phoenix_mutates_for_a_Feather_that_brings_a_Phoenix_back()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: "Bear");
        Mine(game, type: "Human", name: "Person");
        Spend(game, "Everquill Phoenix", "{3}{R}", "with mutate");
        Assert.Equal(("1 Red Artifact", 1, true), (Made(game), On(game, "Feather"), Has(game, mine, "Flying")));
        var (phoenix, other, theirs) = (Dead(game, Named("Everquill Phoenix")), Dead(game, Bear), Dead(game, Named("Everquill Phoenix"), P1));
        Pay(game, Token(game), "{1}", "return target Phoenix card");
        Assert.Equal(("Battlefield,Graveyard,Graveyard", true, ""), (Zones(game, phoenix, other, theirs), Tapped(game, phoenix), Made(game)));
    }

    [Fact]
    public void Everquill_Phoenix_cast_the_ordinary_way_has_no_Feather()
    {
        var game = Start();
        var it = Play(game, "Everquill Phoenix", "{2}{R}{R}");
        Assert.Equal(("4/4 Red Creature Phoenix", true, ""), (Looks(game, it), Has(game, it, "Flying"), Made(game)));
    }

    [Theory]
    [InlineData("Sorcery", 0, Zone.Graveyard, true)]
    [InlineData("Artifact", 0, Zone.Graveyard, true)]
    [InlineData("Artifact", 1, Zone.Battlefield, true)]
    [InlineData("Creature", 0, Zone.Battlefield, false)]
    public void Mages_Attendant_brings_a_Wizard_that_taxes_a_noncreature_spell(string type, int spare, Zone zone, bool aimed)
    {
        var game = Start();
        Play(game, "Mage's Attendant", "{2}{W}");
        Assert.Equal("1 1/1 Blue Creature Wizard", Made(game));
        Turn(game, P1);
        var theirs = Put(game, Thing("Theirs", "{2}", type), P1, Zone.Hand);
        Pool(game, $"{{{2 + spare}}}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().Single(x => x.Card == theirs), P1);
        Assert.Equal(aimed, Offered(game, Token(game), "{1}"));
        if (aimed) Pay(game, Token(game), "{1}", "counter target noncreature spell");
        Settle(game);
        Assert.Equal((zone, !aimed, type != "Sorcery" && spare == 0 && aimed || type == "Sorcery"), (In(game, theirs), Tokens(game).Count == 1, game.Log.OfType<Countered>().Any()));
    }

    [Fact]
    public void Vraska_makes_Sculptures_that_are_Treasure_and_watch()
    {
        var game = Start();
        Play(game, "Vraska, Soul of Stone", "{U}{R}{W}");
        Cast(game, Bear);
        Assert.Equal("", Made(game));
        Cast(game, Trick());
        Assert.Equal(("1 1/1 Colorless Artifact Creature Sculpture Treasure, Vigilance", false), (Made(game), Has(game, Mine(game), "Vigilance")));
        Bury(game, game.Find("Vraska, Soul of Stone").Id);
        Sacrificed(game, "{G}");
    }

    [Fact]
    public void Kwia_brings_a_Lotus_the_first_time_you_gain_life_each_turn()
    {
        var game = Start();
        var it = Play(game, "Kwia Vigorbloom", "{3}{G}{W}{W}");
        Assert.Equal((true, true, true), (Has(game, it, "Flying"), Has(game, it, "Vigilance"), Has(game, it, "Lifelink")));
        game.ChangeLife(P1, 3, "test"); Settle(game);
        Assert.Equal("", Made(game));
        game.ChangeLife(P0, 3, "test"); Settle(game);
        game.ChangeLife(P0, 3, "test"); Settle(game);
        Assert.Equal(("1 Colorless Artifact", 1), (Made(game), On(game, "Lotus")));
        Assert.Equal((true, false), (Affords(game, "{U}{U}{U}"), Affords(game, "{U}{U}{R}")));
        Turn(game, P1);
        game.ChangeLife(P0, 3, "test"); Settle(game);
        Assert.Equal(2, On(game, "Lotus"));
        Bury(game, Token(game));
        Turn(game, P0);
        Sacrificed(game, "{B}{B}{B}");
    }

    [Theory]
    [InlineData("{5}{G}{U}", "2 0/1 Colorless Creature Eldrazi Spawn")]
    [InlineData("{R}{R}{R}{R}{R}{G}{U}", "")]
    public void Drowner_of_Truth_brings_Spawn_if_colorless_mana_was_spent(string mana, string made)
    {
        var game = Start();
        var it = Spend(game, "Drowner of Truth // Drowned Jungle", mana, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((made, made == "" ? Zone.Battlefield : Zone.Stack), (Made(game), In(game, it)));
        Settle(game);
        Assert.Equal((made, "7/6 Colorless Creature Eldrazi"), (Made(game), Looks(game, it)));
        if (made != "") Sacrificed(game, "{C}");
    }

    [Fact]
    public void Drowned_Jungle_enters_tapped_and_makes_green_or_blue()
    {
        var game = Start();
        var it = Put(game, "Drowner of Truth // Drowned Jungle", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal(("Colorless Land", true, "GU"), (Looks(game, it), Tapped(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData(3, 0, 0)]
    [InlineData(4, 2, 0)]
    [InlineData(6, 2, 0)]
    [InlineData(7, 0, 3)]
    public void Kozileks_Unsealing_pays_out_by_mana_value(int value, int spawn, int drawn)
    {
        var game = Start();
        var it = Play(game, "Kozilek's Unsealing", "{2}{U}");
        Cast(game, Trick($"{{{value}}}"));
        Assert.Equal(("Colorless Enchantment", 0, 0), (Looks(game, it), Tokens(game).Count, Hand(game)));
        Cast(game, Creature("Big", cost: $"{{{value}}}"));
        Assert.Equal((spawn == 0 ? "" : "2 0/1 Colorless Creature Eldrazi Spawn", drawn), (Made(game), Hand(game)));
        if (spawn > 0) Sacrificed(game, "{C}");
    }

    [Fact]
    public void Skittering_Precursor_makes_Spawn_of_nontoken_permanents_sacrificed()
    {
        var game = Start();
        var it = Play(game, "Skittering Precursor", "{2}{R}");
        Assert.Equal(("3/3 Colorless Creature Drone Eldrazi", true), (Looks(game, it), Has(game, it, "Menace")));
        Give(game, Foe(game), P1);
        Bury(game, Mine(game));
        Assert.Equal("", Made(game));
        Give(game, Put(game, "Forest"), P0);
        Assert.Equal("1 0/1 Colorless Creature Eldrazi Spawn", Made(game));
        Sacrificed(game, "{C}");
        Assert.Equal("", Made(game));
        Give(game, it, P0);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Sifter_of_Skulls_makes_Scions_of_other_nontoken_creatures_that_die()
    {
        var game = Start();
        var it = Play(game, "Sifter of Skulls", "{3}{B}");
        Bury(game, Foe(game), Put(game, Relic(), P0));
        Assert.Equal((true, ""), (Now(game, it).Colors.IsEmpty, Made(game)));
        Bury(game, Mine(game));
        Assert.Equal("1 1/1 Colorless Creature Eldrazi Scion", Made(game));
        Sacrificed(game, "{C}");
        Assert.Equal("", Made(game));
        Bury(game, it);
        Assert.Equal("", Made(game));
    }

    [Fact]
    public void Path_of_Annihilation_brings_Spawn_that_tap_for_any_color_and_life_for_big_creatures()
    {
        var game = Start();
        var it = Play(game, "Path of Annihilation", "{3}{G}");
        Assert.Equal(("Colorless Enchantment", "2 0/1 Colorless Creature Eldrazi Spawn"), (Looks(game, it), Made(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("BGRUW", TapsFor(game, Token(game)));
        Cast(game, Creature("Six", cost: "{6}")); Cast(game, Trick("{7}"));
        Assert.Equal(20, Life(game));
        Cast(game, Creature("Seven", cost: "{7}"));
        Assert.Equal(24, Life(game));
        Bury(game, it);
        foreach (var token in Tokens(game).Skip(1)) game.MoveToZone(token.Id, Zone.Exile);
        Sacrificed(game, "{C}");
    }

    [Fact]
    public void Chittering_Dispatcher_leaves_a_Spawn_wherever_it_goes()
    {
        var game = Start(new Do("Chittering Dispatcher"));
        var it = Play(game, "Chittering Dispatcher", "{2}{G}");
        Assert.Equal(("2/3 Colorless Creature Drone Eldrazi", true), (Looks(game, it), Has(game, it, "Myriad")));
        Cast(game, "Unsummon");
        Assert.Equal((Zone.Hand, "1 0/1 Colorless Creature Eldrazi Spawn"), (In(game, it), Made(game)));
        Sacrificed(game, "{C}");
        Bury(game, Put(game, "Chittering Dispatcher"));
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Drownyard_Lurker_brings_a_Spawn_cast_or_cycled()
    {
        var game = Start();
        var it = Play(game, "Drownyard Lurker", "{7}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("1 0/1 Colorless Creature Eldrazi Spawn", Zone.Stack), (Made(game), In(game, it)));
        Settle(game);
        Assert.True(Has(game, it, "Vigilance"));
        Sacrificed(game, "{C}");
        var other = Put(game, "Drownyard Lurker", P0, Zone.Hand);
        Pay(game, other, "{2}{U}", "cycling", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((1, 0, Zone.Graveyard), (Tokens(game).Count, Hand(game), In(game, other)));
        Settle(game);
        Assert.Equal((1, 1), (Tokens(game).Count, Hand(game)));
    }

    [Fact]
    public void Glaring_Fleshraker_makes_Spawn_of_colorless_spells_and_burns_for_colorless_creatures()
    {
        var game = Start();
        var it = Put(game, "Glaring Fleshraker", P0, Zone.Hand);
        Assert.False(Castable(game, it, "{G}{G}{G}"));
        Assert.False(Castable(game, it, "{2}"));
        Spend(game, it, "{3}");
        Assert.Equal(("", "20:20"), (Made(game), Lives(game)));
        Cast(game, Bear);
        Cast(game, Trick("{1}", "Instant"), P1);
        Assert.Equal(("", "20:20"), (Made(game), Lives(game)));
        Cast(game, Relic());
        Assert.Equal(("1 0/1 Colorless Creature Eldrazi Spawn", "20:19"), (Made(game), Lives(game)));
        Cast(game, Creature("Golem", cost: "{3}"));
        Assert.Equal((2, "20:17"), (Tokens(game).Count, Lives(game)));
        Enter(game, "Ornithopter", P1);
        Assert.Equal("20:17", Lives(game));
        Bury(game, it);
        Sacrificed(game, "{C}");
    }

    [Fact]
    public void Brood_Keeper_brings_a_fire_breathing_Dragon_for_each_Aura()
    {
        var game = Start(new Do("Brood Keeper"), new Do("Brood Keeper"));
        var it = Play(game, "Brood Keeper", "{3}{R}");
        var mine = Mine(game);
        var aura = Wear(game, "Rancor", mine);
        Wear(game, "Bonesplitter", it);
        Assert.Equal("", Made(game));
        Cast(game, "Holy Strength");
        Assert.Equal("1 2/2 Red Creature Dragon, Flying", Made(game));
        Wear(game, aura, it);
        Wear(game, "Pacifism", it, P1);
        Assert.Equal(("3 2/2 Red Creature Dragon, Flying", ""), (Made(game), Made(game, P1)));
        Breathes(game, Token(game));
    }

    /// <summary>"{R}: this token gets +1/+0 until end of turn."</summary>
    static void Breathes(Game game, ObjectId token)
    {
        Pay(game, token, "{R}", "gets +1/+0 until end of turn");
        Pay(game, token, "{R}", "gets +1/+0 until end of turn");
        Assert.Equal("4/2", PT(game, token));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, token));
    }

    [Fact]
    public void Dragon_Egg_hatches_a_fire_breathing_Dragon()
    {
        var game = Start();
        var it = Play(game, "Dragon Egg", "{2}{R}");
        Assert.True(Has(game, it, "Defender"));
        Bury(game, it);
        Assert.Equal("1 2/2 Red Creature Dragon, Flying", Made(game));
        Breathes(game, Token(game));
    }

    [Theory]
    [InlineData(3, "")]
    [InlineData(5, "now")]
    [InlineData(5, "later")]
    [InlineData(5, "another")]
    public void Skeletonize_raises_a_Skeleton_if_the_creature_dies_this_turn(int toughness, string dies)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 1, toughness), Foe(game, name: "Other"));
        Play(game, "Skeletonize", "{4}{R}");
        Assert.Equal(toughness == 3 ? Zone.Graveyard : Zone.Battlefield, In(game, foe));
        if (dies == "later") Turn(game, P1);
        if (dies == "another") Bury(game, other);
        else if (toughness > 3) { Assert.Equal((3, ""), (dies == "now" ? Damage(game, foe) : 3, Made(game))); Bury(game, foe); }
        Assert.Equal((dies is "" or "now" ? "1 1/1 Black Creature Skeleton" : "", ""), (Made(game), Made(game, P1)));
        if (dies != "now") return;
        var token = Token(game);
        Pay(game, token, "{B}", "regenerate this token");
        Bury(game, token);
        Assert.Equal("1 1/1 Black Creature Skeleton, tapped", Made(game));
        Bury(game, token);
        Assert.Equal("", Made(game));
    }

    [Fact]
    public void Roxanne_drops_a_Meteorite_as_she_enters_and_attacks()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Roxanne, Starfall Savant", "{3}{R}{G}");
        Assert.Equal(("1 Colorless Artifact, tapped", 1, "20:18"), (Made(game), On(game, "Meteorite"), Lives(game)));
        Assert.Equal("BGRUW", TapsFor(game, Token(game)));
        Declare(game, it);
        Assert.Equal((2, "20:16"), (On(game, "Meteorite"), Lives(game)));
    }

    [Theory]
    [InlineData("Meteorite", 2)]
    [InlineData("Treasure", 2)]
    [InlineData("Mox Ruby", 1)]
    [InlineData("Mountain", 1)]
    public void Roxanne_adds_one_mana_as_an_artifact_token_is_tapped_for_mana(string source, int mana)
    {
        var game = Start(new Do("P1", says: "Red"));
        Enter(game, "Roxanne, Starfall Savant");
        if (source == "Treasure") Cast(game, "Strike It Rich");
        var it = source is "Meteorite" or "Treasure" ? Token(game, source) : Put(game, source);
        game.Emit(new Untapped(it));
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is TapForMana tap && tap.Source == it && tap.Color == Color.Red || x is ActivateAbility use && use.Source == it), P0);
        game.CheckStateAndTriggers();
        Assert.Equal((mana, mana, 0), (game.P0().Pool.Of(Color.Red), game.P0().Pool.Total, game.State.Stack.Count));
    }

    [Theory]
    [InlineData("Nezumi Linkbreaker", "{B}")]
    [InlineData("Angelic Sell-Sword", "{4}{W}")]
    [InlineData("At Knifepoint", "{1}{B}{R}")]
    public void The_Mercenary_of_Nezumi_Linkbreaker_Angelic_Sell_Sword_and_At_Knifepoint_helps_a_creature(string card, string mana)
    {
        var game = Start(new Do("Foe|Mine|P1"));
        var it = Play(game, card, mana);
        if (card[0] == 'N') Bury(game, it);
        if (card == "At Knifepoint") Cast(game, "Shock");
        Assert.Equal("1 1/1 Red Creature Mercenary" + (card == "At Knifepoint" ? ", FirstStrike" : ""), Made(game));
        var (mine, foe, token) = (Mine(game), Foe(game), Token(game));
        OnlyAsASorcery(game, token, "{T}");
        Pay(game, token, "{T}", "target creature you control gets +1/+0");
        Assert.Equal(("3/2", "2/2"), (PT(game, mine), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void Angelic_Sell_Sword_hires_for_each_nontoken_creature_and_draws_at_six_power(int counters, int drawn)
    {
        var game = Start();
        var it = Play(game, "Angelic Sell-Sword", "{4}{W}");
        Assert.Equal((1, true, true), (Tokens(game).Count, Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        Cast(game, "Raise the Alarm");
        Enter(game, "Ornithopter", P1);
        Assert.Equal((1, 0), (On(game, "Mercenary"), Tokens(game, P1).Count));
        Cast(game, Bear);
        Assert.Equal(2, On(game, "Mercenary"));
        Count(game, it, "+1/+1", counters);
        Declare(game, it);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void At_Knifepoint_pays_for_one_crime_a_turn_and_arms_your_outlaws()
    {
        var game = Start(new Do("Mine|P1"));
        Play(game, "At Knifepoint", "{1}{B}{R}");
        var (mine, rogue, warlock, theirs) = (Mine(game), Mine(game, type: "Rogue", name: "Rogue"), Mine(game, type: "Warlock", name: "Warlock"), Foe(game, type: "Pirate"));
        string Strikers() => string.Concat(new[] { mine, rogue, warlock, theirs }.Select(x => Has(game, x, "FirstStrike") ? 'Y' : 'n'));
        Assert.Equal("nYYn", Strikers());
        Cast(game, "Giant Growth");
        Assert.Equal("", Made(game));
        Wants(game, "P1");
        Cast(game, "Shock");
        Cast(game, "Shock");
        Assert.Single(Tokens(game));
        Turn(game, P1);
        Assert.Equal("nnnn", Strikers());
        Wants(game, "Foe");
        Cast(game, "Shock");
        Assert.Equal(2, Tokens(game).Count);
        Wants(game, "P0", P1);
        Cast(game, "Shock", P1);
        Assert.Equal((2, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Mabel_brings_Cragflame_and_leads_the_Mice()
    {
        var game = Start(new Do("Mouse"));
        var (mouse, bear, theirs) = (Mine(game, type: "Mouse", name: "Mouse"), Mine(game), Foe(game, type: "Mouse"));
        var it = Play(game, "Mabel, Heir to Cragflame", "{1}{R}{W}");
        Assert.Equal(("3/3", "3/3", "2/2", "2/2"), (PT(game, it), PT(game, mouse), PT(game, bear), PT(game, theirs)));
        Assert.Equal(("1 Colorless Artifact Equipment", 1), (Made(game), On(game, "Cragflame")));
        Assert.Contains("Legendary", Now(game, Token(game)).Supertypes);
        Pay(game, Token(game), "{2}", "equip");
        Assert.Equal(("4/4", true, true, true), (PT(game, mouse), Has(game, mouse, "Vigilance"), Has(game, mouse, "Trample"), Has(game, mouse, "Haste")));
    }

    [Fact]
    public void Ka_Zar_brings_Zabu_who_grows_with_your_lands_and_plays_lands_from_the_library()
    {
        var game = Start();
        var it = Play(game, "Ka-Zar of the Savage Land", "{4}{G}");
        Assert.Equal(("1 2/2 Green Creature Cat", 1, true), (Made(game), On(game, "Zabu"), Now(game, Token(game)).Supertypes.Contains("Legendary")));
        Enter(game, "Plains", P1);
        Assert.Equal("2/2", PT(game, Token(game)));
        Top(game, "Forest");
        Top(game, "Shock");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is MTGEngine.Core.PlayLand or CastSpell);
        var land = Top(game, "Mountain");
        Settle(game);
        Assert.Equal((true, false), (game.State.Object(land).IsKnownTo(P0), game.State.Object(land).IsKnownTo(P1)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "3/3", 1, "3/2"), (In(game, land), PT(game, Token(game)), Counters(game, Token(game)), PT(game, it)));
    }

    [Fact]
    public void Ominous_Roost_brings_a_Bird_as_it_enters_and_for_spells_from_the_graveyard()
    {
        var game = Start();
        Play(game, "Ominous Roost", "{2}{U}");
        Assert.Equal("1 1/1 Blue Creature Bird, Flying", Made(game));
        var spell = Cast(game, "Think Twice");
        Assert.Equal((Zone.Graveyard, 1), (In(game, spell), Tokens(game).Count));
        Spend(game, spell, "{2}{U}", "with flashback");
        Assert.Equal((Zone.Exile, 2), (In(game, spell), Tokens(game).Count));
        Spend(game, Dead(game, Named("Think Twice"), P1), "{2}{U}", "with flashback", P1);
        Assert.Equal((2, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal((false, true), (Blocks(game, Token(game)), Blocks(game, Token(game), "Flying")));
    }

    [Fact]
    public void Baboon_Spirit_brings_a_Spirit_for_each_other_nontoken_Spirit()
    {
        var game = Start(new Do("Friend"));
        var it = Play(game, "Baboon Spirit", "{2}{U}");
        Cast(game, Bear);
        Put(game, Creature("Theirs", type: "Spirit"), P1); Settle(game);
        Assert.Equal("", Made(game));
        var friend = Cast(game, Creature("Friend", type: "Spirit"));
        Assert.Equal("1 1/1 Colorless Creature Spirit", Made(game));
        Pay(game, it, "{3}{U}");
        Assert.Equal(Zone.Exile, In(game, friend));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P0, 2), (In(game, friend), game.State.Object(friend).Controller, Tokens(game).Count));
        OnlySpiritsMeet(game, Token(game));
        game.MoveToZone(friend, Zone.Exile);
        foreach (var x in game.State.Battlefield.Where(x => x.Controller == P0 && x.Id != it)) game.MoveToZone(x.Id, Zone.Exile);
        Assert.False(Offered(game, it, "{3}{U}"));
    }

    [Fact]
    public void Kuruk_tells_three_chapters_and_brings_Spirits_as_the_Avatar()
    {
        var game = Start();
        var it = Play(game, "The Legend of Kuruk // Avatar Kuruk", "{2}{U}{U}");
        Assert.Equal((1, 1, 1), (Counters(game, it, "lore"), Hand(game), game.Log.OfType<Scryed>().Count()));
        Turn(game, P0);
        Assert.Equal((2, 2, 2), (Counters(game, it, "lore"), Hand(game), game.Log.OfType<Scryed>().Count()));
        Turn(game, P0);
        Assert.Equal(("4/3 Colorless Creature Avatar", 2, P0), (Looks(game, it), Hand(game), game.State.Object(it).Controller));
        Turn(game, P0);
        Cast(game, Trick("{1}", "Instant"), P1);
        Assert.Equal("", Made(game));
        Cast(game, Trick());
        Assert.Equal("1 1/1 Colorless Creature Spirit", Made(game));
        OnlySpiritsMeet(game, Token(game));
    }

    [Fact]
    public void Avatar_Kuruk_waterbends_twenty_for_an_extra_turn_once()
    {
        var game = Start();
        var it = Play(game, "The Legend of Kuruk // Avatar Kuruk", "{2}{U}{U}");
        Turn(game, P0); Turn(game, P0);
        var helpers = new[] { Mine(game), Mine(game), Put(game, Relic(), P0) };
        Assert.False(Offered(game, it, "{15}", "waterbend"));
        Assert.True(Offered(game, it, "{17}", "waterbend"));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((true, 0, 1, P0), (helpers.All(x => Tapped(game, x)), game.P0().Pool.Total, game.ExtraTurns.Count, game.ExtraTurns.Peek()));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{20}"));
    }

    [Theory]
    [InlineData("Infested Fleshcutter", "{1}{W}", 1)]
    [InlineData("Basilica Shepherd", "{3}{W}{W}", 2)]
    public void Infested_Fleshcutter_and_Basilica_Shepherd_bring_toxic_Mites_that_cant_block(string card, string mana, int mites)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, card, mana);
        if (mites == 1)
        {
            var mine = Mine(game);
            Pay(game, it, "{2}{W}", "equip");
            Assert.Equal(("4/2", ""), (PT(game, mine), Made(game)));
            Declare(game, mine);
        }
        else Assert.True(Has(game, it, "Flying"));
        Assert.Equal((mites, "1/1 Colorless Artifact Creature Mite Phyrexian"), (Tokens(game).Count, Looks(game, Token(game))));
        Assert.False(Blocks(game, Token(game)));
        Turn(game, P0);
        Fight(game, [Token(game)]);
        Assert.Equal((1, "20:19"), (game.P1().Poison, Lives(game)));
    }

    [Fact]
    public void Experimental_Confectioner_brings_Food_and_a_Rat_for_each_Food_eaten()
    {
        var game = Start();
        Play(game, "Experimental Confectioner", "{2}{B}");
        Assert.Equal("1 Colorless Artifact Food", Made(game));
        Give(game, Put(game, Relic(), P0), P0);
        Pay(game, Token(game), "{2}{T}", "you gain 3 life");
        Assert.Equal(("1 1/1 Black Creature Rat", 23), (Made(game), Life(game)));
        Assert.False(Blocks(game, Token(game)));
        Give(game, Put(game, Relic("Pie") with { Subtypes = ["Food"] }, P0), P0);
        Give(game, Put(game, Relic("Pie") with { Subtypes = ["Food"] }, P1), P1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Gnawing_Crescendo_pumps_and_makes_Rats_of_nontoken_creatures_that_die_this_turn()
    {
        var game = Start();
        Cast(game, "Raise the Alarm");
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Gnawing Crescendo", "{2}{R}");
        var late = Mine(game);
        Assert.Equal(("4/2", "2/2", "2/2", "3/1"), (PT(game, mine), PT(game, foe), PT(game, late), PT(game, Token(game))));
        Bury(game, [foe, .. Tokens(game).Select(x => x.Id)]);
        Assert.Equal("", Made(game));
        Bury(game, mine, late);
        Assert.Equal("2 1/1 Black Creature Rat", Made(game));
        var last = Mine(game);
        Turn(game, P1);
        Bury(game, last);
        Assert.Equal(2, Tokens(game).Count);
        Assert.False(Blocks(game, Token(game)));
    }

    [Fact]
    public void Harried_Spearguard_leaves_a_Rat_that_cant_block()
    {
        var game = Start();
        var it = Play(game, "Harried Spearguard", "{R}");
        Assert.True(Has(game, it, "Haste"));
        Bury(game, it);
        Assert.Equal("1 1/1 Black Creature Rat", Made(game));
        Assert.False(Blocks(game, Token(game)));
    }

    [Fact]
    public void Totentanz_pipes_up_Rats_for_the_dead_and_makes_an_attacking_one_deadly()
    {
        var game = Start(new Do("Foe|Mine|Rat"));
        var it = Play(game, "Totentanz, Swarm Piper", "{1}{B}{R}");
        Bury(game, Foe(game));
        Assert.Equal("", Made(game));
        Bury(game, Mine(game));
        Assert.Equal("1 1/1 Black Creature Rat", Made(game));
        var (rat, mine) = (Token(game), Mine(game));
        Assert.False(Offered(game, it, "{1}{B}"));
        Turn(game, P0);
        Declare(game, rat, mine);
        Pay(game, it, "{1}{B}");
        Assert.Equal((true, false), (Has(game, rat, "Deathtouch"), Has(game, mine, "Deathtouch")));
        Turn(game, P1);
        Assert.False(Has(game, rat, "Deathtouch"));
        Assert.False(Blocks(game, rat));
        Bury(game, rat);
        Assert.Equal("", Made(game));
        Bury(game, it);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Warehouse_Tabby_brings_a_Rat_for_each_of_your_enchantments_lost()
    {
        var game = Start();
        var it = Play(game, "Warehouse Tabby", "{B}");
        var charm = Thing("Charm", "{1}", "Enchantment");
        Bury(game, Put(game, charm, P1), Put(game, Relic(), P0));
        var held = Put(game, charm, P0, Zone.Hand);
        game.MoveToZone(held, Zone.Graveyard); Settle(game);
        game.MoveToZone(Put(game, charm, P0), Zone.Exile); Settle(game);
        Assert.Equal("", Made(game));
        Bury(game, Put(game, charm, P0));
        Assert.Equal("1 1/1 Black Creature Rat", Made(game));
        Assert.False(Blocks(game, Token(game)));
        Pay(game, it, "{1}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Deathtouch"));
    }

    static ObjectId Vehicle(Game game, int crew, string name = "Wagon") => Put(game, Named(crew == 2 ? "Thopter Fabricator" : crew == 3 ? "Aethersphere Harvester" : "Demolition Stomper"), P0);

    [Fact]
    public void Prodigys_Prototype_brings_one_Pilot_for_an_attack_with_Vehicles()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Prodigy's Prototype", "{1}{W}{U}");
        var crew = Mine(game);
        Fight(game, [crew]);
        Assert.Equal("", Made(game));
        Turn(game, P0);
        game.Emit(new Untapped(crew));
        Pay(game, it, "", "crew");
        var other = Vehicle(game, 2);
        Mine(game);
        Pay(game, other, "", "crew");
        Declare(game, it, other);
        Assert.Equal((true, true, "1 1/1 Colorless Creature Pilot"), (Attacking(game, it), Attacking(game, other), Made(game)));
    }

    [Theory]
    [InlineData("Prodigy's Prototype", false)]
    [InlineData("Roadside Assistance", true)]
    public void The_Pilot_of_Prodigys_Prototype_and_Roadside_Assistance_counts_for_three(string card, bool saddles)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        if (saddles) Play(game, card, "{2}{W}");
        else { var it = Play(game, card, "{1}{W}{U}"); Pay(game, it, "", "crew"); Declare(game, it); Finish(game); game.MoveToZone(it, Zone.Exile); }
        game.Emit(new Tapped(mine));
        Begin(game, Step.Main2);
        Assert.Equal("1 1/1 Colorless Creature Pilot", Made(game));
        var (three, more, mount) = (Vehicle(game, 3), Vehicle(game, 5), Put(game, "Giant Beaver"));
        game.Emit(new Tapped(mount));
        Assert.Equal((true, false, saddles), (Offered(game, three, "", "crew"), Offered(game, more, "", "crew"), Offered(game, mount, "", "saddle")));
        Pay(game, three, "", "crew");
        Assert.Equal((true, true), (Now(game, three).Types.Contains("Creature"), Tapped(game, Token(game))));
    }

    [Theory]
    [InlineData("Mine", "3/3")]
    [InlineData("Thopter Fabricator", "5/5")]
    public void Roadside_Assistance_helps_a_creature_or_a_Vehicle(string on, string pt)
    {
        var game = Start(new Do(on));
        var host = on == "Mine" ? Mine(game) : Put(game, on);
        Foe(game);
        var it = Play(game, "Roadside Assistance", "{2}{W}");
        if (on != "Mine") Mine(game);
        if (on != "Mine") Pay(game, host, "", "crew");
        Assert.Equal((host, pt, true), (game.State.Object(it).AttachedTo, PT(game, host), Has(game, host, "Lifelink")));
    }

    [Fact]
    public void The_Prydwen_brings_Knights_that_are_bigger_the_turn_an_artifact_came()
    {
        var game = Start();
        var it = Play(game, "The Prydwen, Steel Flagship", "{4}{W}{W}");
        Cast(game, "Strike It Rich");
        Enter(game, "Ornithopter", P1);
        Assert.Equal("1 Colorless Artifact Treasure", Made(game));
        Bury(game, Token(game));
        Cast(game, Relic());
        Assert.Equal("1 4/4 White Creature Human Knight", Made(game));
        Turn(game, P1);
        Assert.Equal("1 2/2 White Creature Human Knight", Made(game));
        Enter(game, "Mox Ruby", P1);
        Assert.Equal("1 2/2 White Creature Human Knight", Made(game));
        Turn(game, P0);
        Pay(game, it, "", "crew");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Flying")));
        Cast(game, "Strike It Rich");
        Assert.Equal("4/4", PT(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Simulacrum_Synthesizer_builds_Constructs_for_artifacts_of_three_or_more()
    {
        var game = Start();
        Play(game, "Simulacrum Synthesizer", "{2}{U}");
        Assert.Equal((2, ""), (game.Log.OfType<Scryed>().Sum(x => x.Top.Count + x.Bottom.Count), Made(game)));
        Cast(game, Relic(cost: "{2}"));
        Put(game, Relic(cost: "{3}"), P1); Settle(game);
        Assert.Equal("", Made(game));
        var relic = Cast(game, Relic(cost: "{3}"));
        Assert.Equal("1 4/4 Colorless Artifact Creature Construct", Made(game));
        Bury(game, relic);
        Assert.Equal("1 3/3 Colorless Artifact Creature Construct", Made(game));
    }

    [Fact]
    public void Consuming_Blob_and_its_children_grow_with_the_card_types_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Consuming Blob", "{3}{G}{G}");
        Assert.Equal("0/1", PT(game, it));
        Dead(game, Named("Ornithopter")); Dead(game, Relic()); Dead(game, Trick(), P1);
        Assert.Equal("2/3", PT(game, it));
        Turn(game, P1, Step.End);
        Assert.Equal("", Made(game));
        Turn(game, P0, Step.End);
        Assert.Equal("1 2/3 Green Creature Ooze", Made(game));
        Dead(game, Trick());
        Assert.Equal(("1 3/4 Green Creature Ooze", "3/4"), (Made(game), PT(game, it)));
    }

    [Fact]
    public void Doomed_Artisan_brings_Sculptures_that_stand_still_while_it_lives()
    {
        var game = Start();
        var it = Play(game, "Doomed Artisan", "{2}{W}");
        Turn(game, P1, Step.End);
        Assert.Equal("", Made(game));
        Turn(game, P0, Step.End);
        Assert.Equal("1 1/1 Colorless Artifact Creature Sculpture", Made(game));
        Begin(game, Step.End);
        Assert.Equal("2 2/2 Colorless Artifact Creature Sculpture", Made(game));
        var token = Token(game);
        Assert.False(Blocks(game, token));
        game.Emit(new Untapped(token));
        Turn(game, P0);
        Declare(game, token, it);
        Assert.Equal((false, true), (Attacking(game, token), Attacking(game, it)));
        Bury(game, it);
        Assert.True(Blocks(game, token));
        Turn(game, P0);
        Declare(game, token);
        Assert.True(Attacking(game, token));
    }

    [Fact]
    public void Vernal_Sovereign_brings_Elementals_as_big_as_your_army()
    {
        var game = Start();
        Foe(game);
        var it = Play(game, "Vernal Sovereign", "{4}{G}{W}");
        Assert.Equal("1 2/2 White Green Creature Elemental", Made(game));
        Declare(game, it);
        Assert.Equal("2 3/3 White Green Creature Elemental", Made(game));
        Mine(game);
        Assert.Equal("4/4", PT(game, Token(game)));
    }

    [Fact]
    public void Kalonian_Twingrove_and_its_twin_count_your_Forests()
    {
        var game = Start();
        foreach (var land in new[] { "Forest", "Forest", "Plains" }) game.Emit(new Tapped(Put(game, land)));
        Put(game, "Forest", P1);
        var it = Play(game, "Kalonian Twingrove", "{5}{G}");
        Assert.Equal(("2/2", "1 2/2 Green Creature Treefolk Warrior"), (PT(game, it), Made(game)));
        Put(game, "Forest");
        Assert.Equal(("3/3", "3/3"), (PT(game, it), PT(game, Token(game))));
    }

    [Fact]
    public void Hallowed_Haunting_brings_Clerics_and_lifts_all_at_seven_enchantments()
    {
        var game = Start();
        var charm = Thing("Charm", "{1}", "Enchantment");
        Play(game, "Hallowed Haunting", "{2}{W}{W}");
        Cast(game, Relic());
        Assert.Equal("", Made(game));
        Cast(game, charm);
        Assert.Equal("1 1/1 White Creature Cleric Spirit", Made(game));
        Mine(game, type: "Spirit"); Foe(game, type: "Spirit");
        Cast(game, charm);
        Assert.Equal("2 3/3 White Creature Cleric Spirit", Made(game));
        for (var i = 0; i < 3; i++) Put(game, charm, P0);
        Put(game, charm, P1);
        Assert.Equal("2 3/3 White Creature Cleric Spirit", Made(game));
        Put(game, charm, P0);
        Assert.Equal(("2 3/3 White Creature Cleric Spirit, Flying, Vigilance", false), (Made(game), Has(game, game.Find("Foe").Id, "Flying")));
    }

    [Fact]
    public void Mitotic_Slime_splits_twice()
    {
        var game = Start();
        Bury(game, Play(game, "Mitotic Slime", "{4}{G}"));
        Assert.Equal("2 2/2 Green Creature Ooze", Made(game));
        Bury(game, Token(game));
        Assert.Equal("1 2/2 Green Creature Ooze; 2 1/1 Green Creature Ooze", Made(game));
        Bury(game, [.. Tokens(game).Where(x => PT(game, x.Id) == "1/1").Select(x => x.Id)]);
        Assert.Equal("1 2/2 Green Creature Ooze", Made(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pugnacious_Pugilist_brings_an_attacking_Devil(bool blitz)
    {
        var game = Start(new Do("P1"));
        var it = blitz ? Spend(game, "Pugnacious Pugilist", "{3}{R}", "with blitz") : Play(game, "Pugnacious Pugilist", "{3}{R}{R}");
        Assert.Equal((blitz, "4/4"), (Has(game, it, "Haste"), PT(game, it)));
        Declare(game, it);
        Assert.Equal("1 1/1 Red Creature Devil, tapped, attacking", Made(game));
        Finish(game);
        Assert.Equal(15, Life(game, P1));
        Bury(game, Token(game));
        Assert.Equal(14, Life(game, P1));
        Begin(game, Step.End);
        Assert.Equal((blitz ? Zone.Graveyard : Zone.Battlefield, blitz ? 1 : 0), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Weapons_Manufacturing_brings_Munitions_that_blow_up_as_they_leave()
    {
        var game = Start(new Do("P1"));
        Play(game, "Weapons Manufacturing", "{1}{R}");
        Cast(game, "Strike It Rich");
        Put(game, Relic(), P1); Settle(game);
        Assert.Equal(0, On(game, "Munitions"));
        Bury(game, Token(game));
        Cast(game, Relic());
        Assert.Equal(("1 Colorless Artifact", 1), (Made(game), On(game, "Munitions")));
        game.MoveToZone(Token(game), Zone.Exile); Settle(game);
        Assert.Equal("20:18", Lives(game));
    }

    [Theory]
    [InlineData("Queen Brahne", "{2}{R}")]
    [InlineData("Mysidian Elder", "{2}{R}")]
    public void Queen_Brahne_and_Mysidian_Elder_bring_a_Wizard_that_burns_with_noncreature_spells(string card, string mana)
    {
        var game = Start();
        var it = Play(game, card, mana);
        if (card[0] == 'Q') { Assert.Equal("", Made(game)); Declare(game, it); }
        Assert.Equal("1 0/1 Black Creature Wizard", Made(game));
        Cast(game, Creature("Quick") with { Keywords = ["Flash"] });
        Cast(game, Trick(type: "Instant"), P1);
        Assert.Equal(("20:20", card[0] == 'Q' ? "2/1" : "1/3"), (Lives(game), PT(game, it)));
        Cast(game, Trick(type: "Instant"));
        Assert.Equal(("20:19", card[0] == 'Q' ? "3/2" : "1/3"), (Lives(game), PT(game, it)));
    }

    [Fact]
    public void Mesmerizing_Benthid_brings_Illusions_that_hold_down_what_they_block()
    {
        var game = Start();
        var it = Play(game, "Mesmerizing Benthid", "{3}{U}{U}");
        Assert.Equal(("2 0/2 Blue Creature Illusion", true), (Made(game), Has(game, it, "Hexproof")));
        Turn(game, P1);
        var (blocked, free) = (Foe(game, 1, 1), Foe(game, 1, 1));
        Fight(game, [blocked, free], (Token(game), blocked));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, false), (Tapped(game, blocked), Tapped(game, free)));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, blocked));
        Bury(game, [.. Tokens(game).Select(x => x.Id)]);
        Assert.False(Has(game, it, "Hexproof"));
    }

    [Fact]
    public void Pestbrood_Sloth_leaves_two_Pests_that_gain_life_as_they_attack()
    {
        var game = Start();
        var it = Play(game, "Pestbrood Sloth", "{3}{G}");
        Assert.True(Has(game, it, "Reach"));
        Bury(game, it);
        Assert.Equal("2 1/1 Black Green Creature Pest", Made(game));
        Turn(game, P0);
        Declare(game, Token(game));
        Assert.Equal(21, Life(game));
        Bury(game, Token(game));
        Assert.Equal(21, Life(game));
    }

    [Fact]
    public void Blight_Mound_makes_Pests_of_your_dead_and_menaces_with_them()
    {
        var game = Start();
        Play(game, "Blight Mound", "{2}{B}");
        Bury(game, Foe(game));
        Assert.Equal("", Made(game));
        Bury(game, Mine(game));
        Assert.Equal("1 1/1 Black Green Creature Pest", Made(game));
        var (pest, mine) = (Token(game), Mine(game));
        Turn(game, P0);
        Declare(game, pest, mine);
        Assert.Equal(("2/1", true, "2/2", false), (PT(game, pest), Has(game, pest, "Menace"), PT(game, mine), Has(game, mine, "Menace")));
        Finish(game);
        Assert.Equal("1/1", PT(game, pest));
        Bury(game, pest);
        Assert.Equal((21, ""), (Life(game), Made(game)));
    }

    [Fact]
    public void Professor_of_Zoomancy_brings_a_Pest()
    {
        var game = Start();
        Play(game, "Professor of Zoomancy", "{3}{G}");
        Assert.Equal("1 1/1 Black Green Creature Pest", Made(game));
        Bury(game, Token(game));
        Assert.Equal((21, ""), (Life(game), Made(game)));
    }

    [Fact]
    public void Beledros_brings_a_Pest_each_upkeep_and_untaps_your_lands_for_ten_life()
    {
        var game = Start();
        var it = Play(game, "Beledros Witherbloom", "{5}{B}{G}");
        Assert.True(Has(game, it, "Flying"));
        Begin(game, Step.Upkeep, P1);
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal("2 1/1 Black Green Creature Pest", Made(game));
        Bury(game, Token(game));
        Assert.Equal(21, Life(game));
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Swamp"), Put(game, "Plains", P1), Put(game, Relic(), P0)];
        foreach (var x in lands) game.Emit(new Tapped(x));
        Pay(game, it);
        Assert.Equal((11, "F,F,T,T"), (Life(game), string.Join(",", lands.Select(x => Tapped(game, x) ? "T" : "F"))));
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Assert.True(Offered(game, it));
        game.ChangeLife(P0, -2, "test");
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("Falconer Adept", "{3}{W}", "1 1/1 White Creature Bird, Flying, tapped, attacking", 17)]
    [InlineData("Sigiled Sword of Valeron", "{3}", "1 2/2 White Creature Knight, Vigilance, attacking", 14)]
    [InlineData("Captain's Claws", "{2}", "1 1/1 White Creature Ally Kor, tapped, attacking", 16)]
    public void Falconer_Adept_Sigiled_Sword_of_Valeron_and_Captains_Claws_bring_an_attacker(string card, string mana, string made, int life)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, card, mana);
        var mine = Mine(game);
        if (card[0] != 'F')
        {
            Pay(game, it, card[0] == 'S' ? "{3}" : "{1}", "equip");
            Assert.Equal(card[0] == 'S' ? ("4/2 Green Creature Bear Knight", true) : ("3/2 Green Creature Bear", false), (Looks(game, mine), Has(game, mine, "Vigilance")));
            Fight(game, [Mine(game, name: "Other", power: 0)]);
            Assert.Equal("", Made(game));
            Turn(game, P0);
            it = mine;
        }
        Declare(game, it);
        Assert.Equal(made, Made(game));
        Finish(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void General_Kreat_brings_one_attacking_Goblin_and_burns_for_each_creature()
    {
        var game = Start();
        var it = Play(game, "General Kreat, the Boltbringer", "{2}{R}");
        Assert.Equal("20:20", Lives(game));
        Enter(game, "Ornithopter", P1);
        var (goblin, bear) = (Cast(game, Creature("Goblin One", type: "Goblin")), Cast(game, Bear));
        Assert.Equal("20:18", Lives(game));
        Declare(game, bear);
        Assert.Equal("", Made(game));
        Turn(game, P0);
        Declare(game, it, goblin);
        Assert.Equal(("1 1/1 Red Creature Goblin, tapped, attacking", "20:17"), (Made(game), Lives(game)));
        Finish(game);
        Assert.Equal("20:12", Lives(game));
    }

    [Fact]
    public void Mardu_Ascendancy_brings_a_Goblin_for_each_nontoken_attacker()
    {
        var game = Start();
        var it = Play(game, "Mardu Ascendancy", "{R}{W}{B}");
        var (one, two, foe) = (Mine(game), Mine(game), Foe(game));
        Declare(game, one, two);
        Assert.Equal("2 1/1 Red Creature Goblin, tapped, attacking", Made(game));
        Finish(game);
        Assert.Equal(14, Life(game, P1));
        Turn(game, P0);
        Declare(game, Tokens(game)[0].Id);
        Assert.Equal(2, Tokens(game).Count);
        Pay(game, it, settle: false);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Settle(game);
        Assert.Equal(("2/5", "1/4", "2/2"), (PT(game, one), PT(game, Token(game)), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, one));
    }

    [Fact]
    public void Fire_Nation_Occupation_brings_Soldiers_for_spells_in_their_turn()
    {
        var game = Start();
        Play(game, "Fire Nation Occupation", "{2}{B}");
        Assert.Equal("1 2/2 Red Creature Soldier, Firebending", Made(game));
        Cast(game, Trick());
        Turn(game, P1);
        Cast(game, Trick(type: "Instant"), P1);
        Assert.Single(Tokens(game));
        Cast(game, Trick(type: "Instant"));
        Assert.Equal("2 2/2 Red Creature Soldier, Firebending", Made(game));
        Turn(game, P0);
        Pool(game, "");
        Declare(game, [.. Tokens(game).Select(x => x.Id)]);
        Assert.Equal((2, 2), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
    }

    [Fact]
    public void Stone_Giant_brings_Boulders_and_throws_artifacts()
    {
        var game = Start(new Do("Stone Boulder|P1"));
        var it = Play(game, "Stone-Giant of High Pass", "{5}{R}{R}");
        Assert.Equal(("1 3/1 Colorless Artifact Creature Wall, Defender", 1), (Made(game), On(game, "Stone Boulder")));
        Declare(game, it);
        Assert.Equal(2, On(game, "Stone Boulder"));
        Finish(game);
        Bury(game, Token(game));
        Wants(game, "P1");
        Pay(game, it, "{2}{R}");
        Assert.Equal((9, ""), (Life(game, P1), Made(game)));
        Assert.False(Offered(game, it, "{2}{R}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gadget_Technician_brings_a_Thopter_entering_or_turned_up(bool disguised)
    {
        var game = Start();
        var it = disguised ? Spend(game, "Gadget Technician", "{3}", "face down") : Play(game, "Gadget Technician", "{2}{U}{R}");
        if (disguised)
        {
            Assert.Equal(("2/2 Colorless Creature", true, ""), (Looks(game, it), Has(game, it, "Ward"), Made(game)));
            TurnUp(game, it, "{U}{R}");
        }
        Assert.Equal(("3/2 Blue Red Creature Artificer Goblin", "1 1/1 Colorless Artifact Creature Thopter, Flying"), (Looks(game, it), Made(game)));
    }

    [Fact]
    public void Rangers_Aetherhive_brings_a_Thopter_for_an_exhaust_ability()
    {
        var game = Start();
        var it = Play(game, "Rangers' Aetherhive", "{1}{G}{U}");
        Mine(game, 1, 1);
        Pay(game, it, "", "crew");
        Assert.Equal(("3/5", true, ""), (PT(game, it), Has(game, it, "Vigilance"), Made(game)));
        var expert = Put(game, "Afterburner Expert");
        Pay(game, expert, "{2}{G}{G}");
        Assert.Equal((2, "1 1/1 Colorless Artifact Creature Thopter, Flying"), (Counters(game, expert), Made(game)));
        Pay(game, Put(game, "Afterburner Expert", P1), "{2}{G}{G}", by: P1);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("Opt")]
    [InlineData("Consider")]
    public void Saheeli_Consul_brings_a_Thopter_for_the_first_look_each_turn(string card)
    {
        var game = Start();
        var it = Play(game, "Saheeli, Consul of Oversight", "{3}{W}{W}");
        Cast(game, card, P1);
        Assert.Equal((true, ""), (Has(game, it, "Flying"), Made(game)));
        Cast(game, card);
        Cast(game, card);
        Assert.Equal("1 1/1 Colorless Artifact Creature Thopter, Flying", Made(game));
        Turn(game, P1);
        Cast(game, card);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Saheeli_Jewel_brings_hasty_Thopters_for_noncreature_spells()
    {
        var game = Start();
        Play(game, "Saheeli, Jewel of Avishkar", "{2}{U}{R}");
        Cast(game, Bear);
        Cast(game, Trick(type: "Instant"), P1);
        Assert.Equal("", Made(game));
        Cast(game, Relic());
        Assert.Equal(("1 1/1 Colorless Artifact Creature Thopter, Flying, Haste", false), (Made(game), Has(game, Mine(game), "Haste")));
    }

    [Theory]
    [InlineData("{3}", 0)]
    [InlineData("{3}{G}", 1)]
    public void Etherium_Spinner_brings_a_Thopter_for_a_spell_of_four_or_more(string cost, int thopters)
    {
        var game = Start();
        Play(game, "Etherium Spinner", "{2}{U}");
        Cast(game, Trick("{5}", "Instant"), P1);
        Cast(game, Creature("Spell", cost: cost));
        Assert.Equal(thopters == 0 ? "" : "1 1/1 Colorless Artifact Creature Thopter, Flying", Made(game));
    }

    [Fact]
    public void The_Locust_God_brings_an_Insect_for_every_card_and_comes_back()
    {
        var game = Start();
        var it = Play(game, "The Locust God", "{4}{U}{R}");
        Assert.True(Has(game, it, "Flying"));
        Draws(game, 2, P1);
        Assert.Equal("", Made(game));
        Draws(game, 2);
        Assert.Equal("2 1/1 Blue Red Creature Insect, Flying, Haste", Made(game));
        Pay(game, it, "{2}{U}{R}");
        Assert.Equal((3, 2, 1), (Tokens(game).Count, Hand(game), game.P0().Graveyard.Count));
        Bury(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Fumulus_brings_an_Insect_for_each_nontoken_creature_sacrificed()
    {
        var game = Start();
        var it = Play(game, "Fumulus, the Infestation", "{3}{B}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Deathtouch")));
        Cast(game, "Raise the Alarm");
        Give(game, Token(game), P0); Give(game, Token(game), P0);
        Bury(game, Mine(game));
        Give(game, Put(game, Relic(), P0), P0);
        Assert.Equal("", Made(game));
        Give(game, Mine(game), P0);
        Give(game, Foe(game), P1);
        Assert.Equal(("2 1/1 Black Creature Insect, Flying", ""), (Made(game), Made(game, P1)));
        Turn(game, P0);
        Declare(game, Token(game), it, Mine(game), Mine(game, type: "Worm"));
        Assert.Equal("23:17", Lives(game));
    }

    [Fact]
    public void Belfry_Spirit_brings_Bats_and_two_more_as_the_creature_it_haunts_dies()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Belfry Spirit", "{3}{W}{W}");
        Assert.Equal(("2 1/1 Black Creature Bat, Flying", true), (Made(game), Has(game, it, "Flying")));
        Bury(game, it);
        Assert.Equal((Zone.Exile, 2), (In(game, it), Tokens(game).Count));
        Bury(game, other);
        Assert.Equal(2, Tokens(game).Count);
        Bury(game, foe);
        Assert.Equal((4, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }
}
