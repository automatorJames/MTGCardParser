using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of the cards of parcel 012: abilities that cost mana and a tap, and all that such an ability can do.</summary>
public sealed class Parcel012Tests : CardPlay
{
    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string type = "Bear", string name = "Foe") => Put(game, Creature(name, power, toughness, type), P1);

    static ObjectId Friend(Game game, int power = 2, int toughness = 2, string type = "Bear", string name = "Friend") => Put(game, Creature(name, power, toughness, type), P0);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId[] Lands(Game game, string name, int count, PlayerId? owner = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, owner))];

    static string Sizes(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static int Pooled(Game game, Color color) => game.P0().Pool.Of(color);

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.Reverse().TakeWhile(x => x is not MTGEngine.Core.Tapped).OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0));

    static string Names(Game game, IEnumerable<ObjectId> cards) => string.Join(",", cards.Select(x => game.State.Object(x).Card.Name));

    static string OnTop(Game game, int cards, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(cards));

    static string AtBottom(Game game, int cards, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.TakeLast(cards));

    /// <summary>Puts cards on top of a library so that the first named is the top one.</summary>
    static ObjectId[] Stack(Game game, PlayerId of, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, of)).ToArray().Reverse()];

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does; without any, its main phase begins.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Combat(game, step, []);
        if (steps.Length == 0) Begin(game, Step.Main1, player);
    }

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    static void Raid(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
    }

    [Fact]
    public void Akki_Coalflinger_lends_first_strike_to_attackers_alone()
    {
        var game = Start();
        var it = Play(game, "Akki Coalflinger", "{1}{R}{R}");
        var (one, home, foe) = (Friend(game), Friend(game), Foe(game));
        Raid(game, one);
        Pay(game, it, "{R}{T}");
        Assert.Equal("TFFT", string.Concat(new[] { one, home, foe, it }.Select(x => Has(game, x, "FirstStrike") ? 'T' : 'F')));
        Turn(game, P1);
        Assert.False(Has(game, one, "FirstStrike"));
    }

    [Theory]
    [InlineData("Mountain", 18)]
    [InlineData("Plains", 20)]
    public void Dwarven_Pony_takes_a_Dwarf_past_whoever_has_a_Mountain(string land, int life)
    {
        var game = Start(new Do("Friend|Dwarf"));
        var it = Play(game, "Dwarven Pony", "{R}");
        var (_, dwarf, foe) = (Friend(game), Friend(game, 2, 3, "Dwarf", "Dwarf"), Foe(game));
        Put(game, land, P1);
        Pay(game, it, "{1}{R}{T}");
        Fight(game, [dwarf], (foe, dwarf));
        Assert.Equal((life, land == "Mountain"), (Life(game, P1), Damage(game, dwarf) == 0));
        Turn(game, P1);
        Assert.False(Has(game, dwarf, "Mountainwalk"));
    }

    [Fact]
    public void Whalebone_Glider_lifts_a_creature_of_power_three_or_less()
    {
        var game = Start(new Do("Big|Small"));
        var it = Play(game, "Whalebone Glider", "{2}");
        var (big, small) = (Friend(game, 4, 4, name: "Big"), Foe(game, 3, 5, name: "Small"));
        Pay(game, it, "{2}{T}");
        Assert.Equal((false, true), (Has(game, big, "Flying"), Has(game, small, "Flying")));
        Turn(game, P1);
        Assert.False(Has(game, small, "Flying"));
    }

    [Theory]
    [InlineData("Lightning Bolt", 17, Zone.Battlefield)]
    [InlineData("Volcanic Hammer", 17, Zone.Battlefield)]
    [InlineData("Pyroclasm", 20, Zone.Battlefield)]
    [InlineData("Prodigal Sorcerer", 20, Zone.Graveyard)]
    public void Devoted_Caretaker_guards_against_instants_and_sorceries_but_not_abilities(string threat, int life, Zone zone)
    {
        var game = Start(new Do("Foe|Friend"), new Do("Friend|P0"));
        var it = Play(game, "Devoted Caretaker", "{W}");
        Foe(game);
        var friend = Friend(game, 2, 1);
        Pay(game, it, "{W}{T}");
        if (threat == "Prodigal Sorcerer") Use(game, Put(game, threat, P1), by: P1);
        else
        {
            if (threat != "Lightning Bolt") { game.Emit(new TurnBegan(game.State.Turn, P1)); game.Emit(new StepBegan(Step.Main1, P1)); }
            Cast(game, threat, P1);
        }
        Assert.Equal((life, zone), (Life(game), In(game, friend)));
    }

    [Fact]
    public void Devoted_Caretaker_guards_a_land_until_end_of_turn()
    {
        var game = Start(new Do("Forest"), new Do("Forest"));
        var it = Put(game, "Devoted Caretaker");
        var forest = Put(game, "Forest");
        Pay(game, it, "{W}{T}");
        Turn(game, P1);
        Cast(game, "Stone Rain", P1);
        Assert.Equal(Zone.Graveyard, In(game, forest));
    }

    [Fact]
    public void War_Screecher_raises_your_other_creatures()
    {
        var game = Start();
        var it = Play(game, "War Screecher", "{1}{W}");
        var (friend, foe) = (Friend(game), Foe(game));
        Pay(game, it, "{5}{W}{T}");
        Assert.Equal(("3/3 2/2 1/3", true), (Sizes(game, friend, foe, it), Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, friend));
    }

    [Fact]
    public void Scroll_of_the_Masters_gives_as_much_as_there_was_lore()
    {
        var game = Start(new Do("Foe|Friend"));
        var it = Play(game, "Scroll of the Masters", "{2}");
        var (friend, foe) = (Friend(game), Foe(game));
        Cast(game, Thing("Relic", "{1}", "Artifact"));
        Cast(game, Bear);
        Cast(game, Thing("Relic", "{1}", "Artifact"));
        Cast(game, "Opt", P1);
        Assert.Equal(2, Counters(game, it, "lore"));
        Pay(game, it, "{3}{T}");
        Count(game, it, "lore", 1);
        Assert.Equal("4/4 2/2", Sizes(game, friend, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, friend));
    }

    [Fact]
    public void Bone_Flute_weakens_all_creatures_there_are()
    {
        var game = Start();
        var it = Play(game, "Bone Flute", "{3}");
        var (friend, foe) = (Friend(game), Foe(game));
        Pay(game, it, "{2}{T}");
        Assert.Equal("1/2 1/2 2/2", Sizes(game, friend, foe, Foe(game)));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", Sizes(game, friend, foe));
    }

    [Fact]
    public void Aegis_of_the_Meek_shelters_only_a_1_1()
    {
        var game = Start(new Do("Wide|Tall|Meek"));
        var it = Play(game, "Aegis of the Meek", "{3}");
        ObjectId[] all = [Friend(game, 1, 2, name: "Tall"), Friend(game, 2, 1, name: "Wide"), Foe(game, 1, 1, name: "Meek")];
        Pay(game, it, "{1}{T}");
        Assert.Equal("1/2 2/1 2/3", Sizes(game, all));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, all[2]));
    }

    [Fact]
    public void Abbey_Matron_hardens_herself()
    {
        var game = Start();
        var it = Play(game, "Abbey Matron", "{2}{W}");
        Pay(game, it, "{W}{T}");
        Assert.Equal("1/6", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/3", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hisokas_Guard_shrouds_another_creature_while_it_stays_tapped(bool stays)
    {
        var game = Start(new Do("Hisoka's Guard|Foe|Friend", yes: !stays), new Do("Friend|P0"));
        var it = Play(game, "Hisoka's Guard", "{1}{U}");
        var (friend, foe) = (Friend(game), Foe(game));
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal("TFF", string.Concat(new[] { friend, foe, it }.Select(x => Has(game, x, "Shroud") ? 'T' : 'F')));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((17, Zone.Battlefield), (Life(game), In(game, friend)));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal((stays, stays), (Tapped(game, it), Has(game, friend, "Shroud")));
        game.Untap(it);
        Settle(game);
        game.Emit(new Tapped(it));
        Settle(game);
        Assert.False(Has(game, friend, "Shroud"));
    }

    [Theory]
    [InlineData("Ashnod's Battle Gear", "{2}", "{2}{T}", "Foe|Friend", "6/2", "4/4", true)]
    [InlineData("Ashnod's Battle Gear", "{2}", "{2}{T}", "Foe|Friend", "6/2", "4/4", false)]
    [InlineData("Endoskeleton", "{2}", "{2}{T}", "Foe|Friend", "4/4", "4/7", true)]
    [InlineData("Endoskeleton", "{2}", "{2}{T}", "Friend", "4/7", "4/4", false)]
    public void Gear_works_on_one_creature_while_it_stays_tapped(string name, string cost, string use, string wants, string friends, string foes, bool stays)
    {
        var game = Start(new Do(wants, yes: !stays));
        var it = Play(game, name, cost);
        var (friend, foe) = (Friend(game, 4, 4), Foe(game, 4, 4));
        Pay(game, it, use);
        Assert.Equal((friends, foes), (PT(game, friend), PT(game, foe)));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal((stays, stays ? friends : "4/4", stays ? foes : "4/4"), (Tapped(game, it), PT(game, friend), PT(game, foe)));
        game.MoveToZone(it, Zone.Hand);
        Assert.Equal("4/4 4/4", Sizes(game, friend, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Thran_Weaponry_arms_all_creatures_there_are_while_it_stays_tapped(bool stays)
    {
        var game = Start(new Do(yes: !stays));
        var it = Play(game, "Thran Weaponry", "{4}");
        var (friend, foe) = (Friend(game), Foe(game));
        Pay(game, it, "{2}{T}");
        Assert.Equal("4/4 4/4 2/2", Sizes(game, friend, foe, Foe(game)));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal((stays, stays ? "4/4 4/4" : "2/2 2/2"), (Tapped(game, it), Sizes(game, friend, foe)));
    }

    [Theory]
    [InlineData(4, true, Zone.Battlefield)]
    [InlineData(4, false, Zone.Graveyard)]
    [InlineData(3, true, Zone.Graveyard)]
    public void Thran_Weaponry_has_an_echo(int lands, bool pays, Zone zone)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Thran Weaponry", "{4}");
        Lands(game, "Forest", lands);
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(zone, In(game, it));
        Lands(game, "Forest", lands);
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, zone == Zone.Battlefield ? 4 : 0), (In(game, it), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData("Island", false)]
    [InlineData("Forest", true)]
    public void Archway_of_Innovation_enters_tapped_without_an_Island(string land, bool tapped)
    {
        var game = Start();
        Put(game, land);
        var it = PlayLand(game, "Archway of Innovation");
        Assert.Equal((tapped, "U"), (Tapped(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Archway_of_Innovation_lets_artifacts_pay_for_the_next_spell(bool another)
    {
        var game = Start();
        var it = Put(game, "Archway of Innovation");
        ObjectId[] relics = [.. Enumerable.Range(0, 2).Select(_ => Put(game, Thing("Relic", "{1}", "Artifact"), P0))];
        var spell = Held(game, Named("Divination"));
        Assert.False(Castable(game, spell, "{U}"));
        Pay(game, it, "{U}{T}");
        Assert.Equal((true, false), (Castable(game, spell, "{U}"), Castable(game, spell, "{2}")));
        if (another)
        {
            Pool(game, "{U}{1}{G}");
            var bear = Held(game, Bear);
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
            Settle(game);
            foreach (var relic in relics) game.Untap(relic);
            Assert.False(Castable(game, spell, "{U}"));
            return;
        }
        Pool(game, "{U}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal((2, true), (Hand(game), relics.All(x => Tapped(game, x))));
        var next = Held(game, Named("Divination"));
        foreach (var relic in relics) game.Untap(relic);
        Assert.False(Castable(game, next, "{U}"));
    }

    [Theory]
    [InlineData(false, "4/5 Colorless Artifact Creature AssemblyWorker", "5/6")]
    [InlineData(true, "2/2 White Artifact Creature AssemblyWorker", "3/3")]
    public void Autonomous_Assembler_comes_large_or_small(bool small, string looks, string size)
    {
        var game = Start(new Do("Friend|Autonomous Assembler"));
        Friend(game);
        var it = Held(game, Named("Autonomous Assembler"));
        Pool(game, small ? "{1}{W}" : "{5}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((looks, true, small ? 2 : 5), (Looks(game, it), Has(game, it, "Vigilance"), game.State.Object(it).ManaValue));
        Pay(game, it, "{1}{T}");
        Assert.Equal((size, 1), (PT(game, it), Counters(game, it)));
    }

    [Fact]
    public void Dueling_Coach_trains_those_already_trained()
    {
        var game = Start(new Do("Friend"));
        var (friend, other, foe) = (Friend(game), Friend(game, name: "Other"), Foe(game));
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Dueling Coach", "{3}{W}");
        Assert.Equal("3/3 2/2 2/2", Sizes(game, friend, other, it));
        Pay(game, it, "{4}{W}{T}");
        Assert.Equal("4/4 2/2 3/3 2/2", Sizes(game, friend, other, foe, it));
    }

    [Theory]
    [InlineData("Drannith Ruins", "{2}{T}", "C", "2/2 2/2 4/4 2/2")]
    [InlineData("Novijen, Heart of Progress", "{G}{U}{T}", "C", "2/2 3/3 3/3 3/3")]
    public void Lands_that_grow_what_entered_this_turn(string name, string cost, string taps, string sizes)
    {
        var game = Start(new Do("Old|Man|New"));
        var old = Friend(game, name: "Old");
        Turn(game, P1);
        Turn(game, P0);
        var it = PlayLand(game, name);
        Assert.Equal(taps, TapsFor(game, it));
        ObjectId[] all = [old, Foe(game, type: "Human", name: "Man"), Foe(game, name: "New"), Friend(game, name: "Third")];
        game.Untap(it);
        Pay(game, it, cost);
        Assert.Equal(sizes, Sizes(game, all));
    }

    [Theory]
    [InlineData(3, "2/2 4/4 3/3")]
    [InlineData(2, "3/3 3/3 3/3")]
    public void Ent_Draught_Basin_feeds_a_creature_of_power_X(int x, string sizes)
    {
        var game = Start(new Do("Small|Big", number: x));
        var it = Play(game, "Ent-Draught Basin", "{2}");
        ObjectId[] all = [Friend(game, name: "Small"), Friend(game, 3, 3, name: "Big"), Foe(game, 3, 3, name: "Other")];
        OnlyAsASorcery(game, it, "{3}{T}");
        Pay(game, it, $"{{{x}}}{{T}}", x: true);
        Assert.Equal(sizes, Sizes(game, all));
    }

    [Fact]
    public void Gallia_sends_a_newcomer_straight_into_battle()
    {
        var game = Start(new Do("Old|New"));
        var old = Friend(game, name: "Old");
        Turn(game, P1);
        Turn(game, P0);
        var it = Play(game, "Gallia, the Merrymaker", "{1}{R}");
        var fresh = Cast(game, Creature("New"));
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Assert.Equal((true, false), (Has(game, it, "Haste"), Has(game, fresh, "Haste")));
        Pay(game, it, "{1}{R}{T}");
        Assert.Equal((true, false, false, "3/3"), (Has(game, fresh, "Haste"), Has(game, old, "Haste"), Has(game, foe, "Haste"), PT(game, fresh)));
        Fight(game, [fresh]);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("{W}{T}", "with a +1/+1", "2/2 4/4")]
    [InlineData("{4}{W}{W}{T}", "{4}{W}{W}", "3/3 3/3")]
    public void Tempered_Veteran_hardens_the_hardened_cheaply(string cost, string text, string sizes)
    {
        var game = Start(new Do("New|Old"));
        var it = Play(game, "Tempered Veteran", "{1}{W}");
        var (fresh, old) = (Friend(game, name: "New"), Friend(game, name: "Old"));
        Count(game, old, "+1/+1", 1);
        Pay(game, it, cost, text);
        Assert.Equal(sizes, Sizes(game, fresh, old));
    }

    [Fact]
    public void Gnarled_Effigy_withers_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Gnarled Effigy", "{4}");
        var foe = Foe(game);
        Pay(game, it, "{4}{T}");
        Assert.Equal((1, "1/1"), (Counters(game, foe, "-1/-1"), PT(game, foe)));
    }

    [Fact]
    public void That_Which_Was_Taken_makes_another_permanent_last_while_it_is_there()
    {
        var game = Start(new Do("That Which Was Taken|Friend"), new Do("Friend"));
        var it = Play(game, "That Which Was Taken", "{5}");
        var friend = Friend(game);
        Pay(game, it, "{4}{T}");
        Assert.Equal((0, 1), (Counters(game, it, "divinity"), Counters(game, friend, "divinity")));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, friend));
        Turn(game, P1);
        game.MoveToZone(it, Zone.Hand);
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, friend));
    }

    [Theory]
    [InlineData("Shade")]
    [InlineData("Skeleton")]
    [InlineData("Specter")]
    [InlineData("Spirit")]
    [InlineData("Vampire")]
    [InlineData("Wraith")]
    [InlineData("Zombie")]
    public void Accursed_Duneyard_regenerates_the_undead(string type)
    {
        var game = Start(new Do("Friend|Ghoul"), new Do("Ghoul"));
        var it = PlayLand(game, "Accursed Duneyard");
        Assert.Equal("C", TapsFor(game, it));
        game.Untap(it);
        Friend(game);
        var ghoul = Friend(game, type: type, name: "Ghoul");
        Pay(game, it, "{2}{T}");
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, ghoul), Tapped(game, ghoul)));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, ghoul));
    }

    [Fact]
    public void Clockwork_Gnomes_mend_an_artifact_creature()
    {
        var game = Start(new Do("Friend|Relic|Golem"), new Do("Golem"));
        var it = Play(game, "Clockwork Gnomes", "{4}");
        Friend(game);
        Put(game, Thing("Relic", "{1}", "Artifact"), P0);
        var golem = Put(game, Thing("Golem", "{1}", "Artifact", "Creature"), P0);
        Pay(game, it, "{3}{T}");
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, golem), Tapped(game, golem)));
    }

    [Theory]
    [InlineData("{B}{B}{R}{T}", "{b}{b}{r}", "{G}", false, Zone.Battlefield)]
    [InlineData("{R}{G}{G}{T}", "{r}{g}{g}", "{B}", false, Zone.Battlefield)]
    [InlineData("{R}{G}{G}{T}", "{r}{g}{g}", "{B}", true, Zone.Graveyard)]
    public void Orcish_Healer_heals_black_and_green_or_forbids_it(string cost, string text, string color, bool forbid, Zone zone)
    {
        var game = Start(new Do("Red|Patient"), new Do("Patient"));
        var it = Play(game, "Orcish Healer", "{R}{R}");
        if (!forbid) Put(game, Creature("Red", cost: "{R}"), P0);
        var patient = Put(game, Creature("Patient", cost: color), P0);
        Pay(game, it, cost, text);
        if (forbid)
        {
            game.Untap(it);
            Pay(game, it, "{R}{R}{T}", "can't be regenerated");
        }
        Cast(game, "Murder", P1);
        Assert.Equal(zone, In(game, patient));
    }

    [Fact]
    public void Chainbreaker_strikes_off_its_own_chains()
    {
        var game = Start(new Do("Chainbreaker"));
        var it = Play(game, "Chainbreaker", "{2}");
        Assert.Equal(("1/1", 2), (PT(game, it), Counters(game, it, "-1/-1")));
        Pay(game, it, "{3}{T}");
        Assert.Equal(("2/2", 1), (PT(game, it), Counters(game, it, "-1/-1")));
    }

    [Fact]
    public void Pentagram_of_the_Ages_stops_the_chosen_source_once()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Pentagram of the Ages", "{4}");
        var (foe, other, friend) = (Foe(game), Foe(game, name: "Other"), Friend(game, 2, 9));
        Pay(game, it, "{4}{T}");
        Hit(game, other, P0, 1);
        Hit(game, foe, friend, 2);
        Assert.Equal((19, 2), (Life(game), Damage(game, friend)));
        Hit(game, foe, P0, 5, false);
        Assert.Equal(19, Life(game));
        Hit(game, foe, P0, 5);
        Assert.Equal(14, Life(game));
    }

    [Fact]
    public void Frontier_Guide_finds_a_basic_land()
    {
        var game = Start(new Do("Mutavault|Forest"));
        Top(game, "Mutavault");
        var it = Play(game, "Frontier Guide", "{1}{G}");
        Pay(game, it, "{3}{G}{T}");
        Assert.Equal((1, 0, 40, true, true), (On(game, "Forest"), On(game, "Mutavault"), Library(game), Tapped(game, game.Find("Forest", Zone.Battlefield).Id), Shuffled(game)));
    }

    [Theory]
    [InlineData(2, "Battlefield,Library,Library,Library")]
    [InlineData(3, "Library,Battlefield,Library,Library")]
    public void Lin_Sivvi_calls_a_Rebel_that_costs_X_or_less(int x, string zones)
    {
        var game = Start(new Do("Bear|Trick|Three|Two", number: x));
        ObjectId[] cards = [Top(game, Creature("Two", type: "Rebel")), Top(game, Creature("Three", type: "Rebel", cost: "{2}{W}")), Top(game, Creature("Bear")), Top(game, Thing("Trick", "{1}", "Instant") with { Subtypes = ["Rebel"] })];
        var it = Play(game, "Lin Sivvi, Defiant Hero", "{1}{W}{W}");
        Pay(game, it, $"{{{x}}}{{T}}", "search", x: true);
        Assert.Equal((zones, true), (Zones(game, cards), Shuffled(game)));
    }

    [Fact]
    public void Lin_Sivvi_puts_a_dead_Rebel_under_the_library()
    {
        var game = Start(new Do("Bear|Rebel"));
        var it = Put(game, "Lin Sivvi, Defiant Hero");
        Dead(game, Creature("Bear"));
        var rebel = Dead(game, Creature("Rebel", type: "Rebel"));
        game.Emit(new Tapped(it));
        Pay(game, it, "{3}", "bottom");
        Assert.Equal((rebel, 41), (game.P0().Library[^1], Library(game)));
    }

    [Fact]
    public void Elvish_Clancaller_calls_another()
    {
        var game = Start(new Do("Elf|Elvish Clancaller"));
        var (elf, foe) = (Friend(game, type: "Elf"), Foe(game, type: "Elf"));
        Top(game, Creature("Elf", type: "Elf"));
        var other = Top(game, "Elvish Clancaller");
        var it = Play(game, "Elvish Clancaller", "{G}{G}");
        Assert.Equal("1/1 3/3 2/2", Sizes(game, it, elf, foe));
        Pay(game, it, "{4}{G}{G}{T}");
        Assert.Equal(("2/2 2/2 4/4", true), (Sizes(game, it, other, elf), Shuffled(game)));
    }

    [Theory]
    [InlineData(2, "Hand,Library,Library")]
    [InlineData(3, "Library,Hand,Library")]
    [InlineData(1, "Library,Library,Library")]
    public void Citanul_Flute_finds_a_creature_that_costs_X_or_less(int x, string zones)
    {
        var game = Start(new Do("Relic|Three|Two", number: x));
        ObjectId[] cards = [Top(game, Creature("Two")), Top(game, Creature("Three", cost: "{2}{G}")), Top(game, Thing("Relic", "{1}", "Artifact"))];
        var it = Play(game, "Citanul Flute", "{5}");
        Pay(game, it, $"{{{x}}}{{T}}", x: true);
        Assert.Equal((zones, true), (Zones(game, cards), Shuffled(game)));
        Assert.All(cards.Where(c => In(game, c) == Zone.Hand), c => Assert.True(game.State.Object(c).IsKnownTo(P1)));
    }

    [Theory]
    [InlineData("Dragonstorm Globe", Zone.Hand)]
    [InlineData("Boulderborn Dragon", Zone.Hand)]
    [InlineData("Shivan Dragon", Zone.Library)]
    public void Dragonstorm_Forecaster_finds_either_of_two_cards(string name, Zone zone)
    {
        var game = Start(new Do(name));
        var card = Top(game, name);
        var it = Play(game, "Dragonstorm Forecaster", "{U}");
        Pay(game, it, "{2}{T}");
        Assert.Equal((zone, true), (In(game, card), Shuffled(game)));
    }

    [Fact]
    public void Planar_Portal_finds_any_card_and_shows_none()
    {
        var game = Start(new Do("Trick"));
        var card = Top(game, Thing("Trick", "{1}", "Instant"));
        var it = Play(game, "Planar Portal", "{6}");
        Pay(game, it, "{6}{T}");
        Assert.Equal((Zone.Hand, false, true), (In(game, card), game.State.Object(card).IsKnownTo(P1), Shuffled(game)));
    }

    [Fact]
    public void Three_Tree_City_gives_mana_for_creatures_of_the_chosen_type()
    {
        var game = Start(new Do(says: "Elf"));
        for (var i = 0; i < 3; i++) Friend(game, type: "Elf");
        Friend(game);
        Foe(game, type: "Elf");
        var it = PlayLand(game, "Three Tree City");
        Assert.Equal("C", TapsFor(game, it));
        game.Untap(it);
        Assert.False(Offered(game, it, "{1}"));
        Pay(game, it, "{2}{T}", left: 3);
        Assert.Equal(3, Colors.All.Max(x => Pooled(game, x)));
    }

    [Fact]
    public void Pyramid_of_the_Pantheon_pays_threefold_once_it_is_built()
    {
        var game = Start();
        var it = Play(game, "Pyramid of the Pantheon", "{1}");
        for (var i = 1; i <= 3; i++)
        {
            Assert.Equal("", TapsFor(game, it));
            game.Untap(it);
            Pay(game, it, "{2}{T}", left: 1);
            Assert.Equal((i, 0), (Counters(game, it, "brick"), game.P0().Pool.Total - Colors.All.Max(x => Pooled(game, x))));
        }
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Untap(it);
        var spell = Held(game, Creature("Costly", cost: "{G}{G}{G}"));
        Assert.True(Castable(game, spell, ""));
        Assert.False(Castable(game, Held(game, Creature("Mixed", cost: "{G}{G}{R}")), ""));
    }

    [Fact]
    public void Clan_Guildmage_wakes_a_land_of_yours_for_a_turn()
    {
        var game = Start(new Do("Plains|Forest"));
        var it = Play(game, "Clan Guildmage", "{R}{G}");
        Put(game, "Plains", P1);
        var forest = Put(game, "Forest");
        game.Emit(new Tapped(forest));
        Pay(game, it, "{2}{G}{T}", "land you control");
        Assert.Equal(("4/4 Colorless Creature Land Elemental Forest", true), (Looks(game, forest), Has(game, forest, "Haste")));
        Turn(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, forest));
    }

    [Fact]
    public void Clan_Guildmage_keeps_a_creature_from_blocking()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Clan Guildmage");
        var (foe, friend) = (Foe(game), Friend(game));
        Pay(game, it, "{1}{R}{T}", "can't block");
        Fight(game, [friend], (foe, friend));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Balduvian_Frostwaker_wakes_a_snow_land_for_good()
    {
        var game = Start(new Do("Forest|Snow-Covered Forest"));
        var it = Play(game, "Balduvian Frostwaker", "{2}{U}");
        Put(game, "Forest");
        var snow = Put(game, "Snow-Covered Forest", P1);
        Pay(game, it, "{U}{T}");
        Turn(game, P1);
        Assert.Equal(("2/2 Blue Creature Land Elemental Forest", true, "G"), (Looks(game, snow), Has(game, snow, "Flying"), TapsFor(game, snow)));
    }

    [Fact]
    public void Woodwraith_Corrupter_wakes_a_Forest_for_good()
    {
        var game = Start(new Do("Plains|Forest"));
        var it = Play(game, "Woodwraith Corrupter", "{3}{B}{B}{G}");
        Put(game, "Plains", P1);
        var forest = Put(game, "Forest", P1);
        Pay(game, it, "{1}{B}{G}{T}");
        Turn(game, P1);
        Assert.Equal(("4/4 Black Green Creature Land Elemental Forest Horror", "G"), (Looks(game, forest), TapsFor(game, forest)));
    }

    [Fact]
    public void Mistform_Wakecaster_makes_your_creatures_one_kind()
    {
        var game = Start(new Do(says: "Goblin"));
        var it = Play(game, "Mistform Wakecaster", "{4}{U}");
        var (friend, foe) = (Friend(game), Foe(game));
        Pay(game, it, "{1}", "this creature becomes");
        Assert.Equal((true, "2/3 Blue Creature Goblin", "2/2 Green Creature Bear"), (Has(game, it, "Flying"), Looks(game, it), Looks(game, friend)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("2/3 Blue Creature Illusion", Looks(game, it));
        Pay(game, it, "{2}{U}{U}{T}", "each creature you control");
        Assert.Equal("2/3 Blue Creature Goblin,2/2 Green Creature Goblin,2/2 Green Creature Bear", string.Join(",", new[] { it, friend, foe }.Select(x => Looks(game, x))));
        Turn(game, P1);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, friend));
    }

    [Fact]
    public void Disciple_of_Kangee_turns_a_creature_blue_and_lifts_it()
    {
        var game = Start(new Do("Friend"));
        var it = Play(game, "Disciple of Kangee", "{2}{W}");
        var friend = Friend(game);
        Pay(game, it, "{U}{T}");
        Assert.Equal(("2/2 Blue Creature Bear", true), (Looks(game, friend), Has(game, friend, "Flying")));
        Turn(game, P1);
        Assert.Equal(("2/2 Green Creature Bear", false), (Looks(game, friend), Has(game, friend, "Flying")));
    }

    [Fact]
    public void Tyrite_Sanctum_raises_a_god_that_lasts()
    {
        var game = Start(new Do("Friend|Hero"), new Do("Hero"));
        var it = PlayLand(game, "Tyrite Sanctum");
        Assert.Equal("C", TapsFor(game, it));
        game.Untap(it);
        Friend(game);
        var hero = Put(game, Creature("Hero") with { Supertypes = ["Legendary"] }, P0);
        Pay(game, it, "{2}{T}", "legendary");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("3/3 Green Creature Bear God", Looks(game, hero));
        game.Untap(it);
        Pay(game, it, "{4}{T}", "indestructible");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Counters(game, hero, "indestructible")));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, hero));
    }

    [Fact]
    public void Ashnods_Cylix_leaves_a_player_one_card_of_three()
    {
        var game = Start(new Do("P1|A"), new Do("Keep"));
        var cards = Stack(game, P1, Creature("A"), Creature("B"), Creature("Keep"), Creature("Next"));
        var it = Play(game, "Ashnod's Cylix", "{2}");
        Pay(game, it, "{3}{T}");
        Assert.Equal(("Exile,Exile,Library,Library", "Keep,Next", 40), (Zones(game, cards), OnTop(game, 2, P1), Library(game)));
    }

    [Theory]
    [InlineData("One", 2, "Two")]
    [InlineData("Two", 3, "One")]
    public void Soulcipher_Board_loses_an_omen_for_a_creature_card_in_your_graveyard(string buried, int omens, string left)
    {
        var game = Start(new Do(buried));
        var it = Play(game, "Soulcipher Board // Cipherbound Spirit", "{1}{U}");
        Assert.Equal(3, Counters(game, it, "omen"));
        Stack(game, P0, Creature("One"), Thing("Two", "{1}", "Instant"), Creature("Three"));
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((buried, omens, left + ",Three"), (Names(game, game.P0().Graveyard), Counters(game, it, "omen"), OnTop(game, 2)));
        var foe = Foe(game);
        Dies(game, foe);
        Assert.Equal(omens, Counters(game, it, "omen"));
    }

    [Fact]
    public void Soulcipher_Board_sets_its_Spirit_free()
    {
        var game = Start(new Do("Junk"));
        var it = Put(game, "Soulcipher Board // Cipherbound Spirit");
        Count(game, it, "omen", 1 - Counters(game, it, "omen"));
        Held(game, Creature("Keep"));
        Dies(game, Friend(game));
        Assert.Equal(("3/2 Blue Creature Spirit", true), (Looks(game, it), Has(game, it, "Flying")));
        Top(game, Creature("Junk"));
        Pay(game, it, "{3}{U}");
        Assert.Equal((2, 2), (Hand(game), game.P0().Graveyard.Count));
        var (walker, flyer) = (Foe(game), Put(game, "Storm Crow", P1));
        Turn(game, P1);
        Fight(game, [walker, flyer], (it, walker));
        Assert.Equal(17, Life(game));
        Turn(game, P1, Step.Untap);
        Fight(game, [walker, flyer], (it, flyer));
        Assert.Equal((15, Zone.Graveyard), (Life(game), In(game, flyer)));
    }

    [Theory]
    [InlineData("A", "A,B,C")]
    [InlineData("B", "B,A,C")]
    public void Gilt_Leaf_Seer_orders_the_top_two(string first, string order)
    {
        var game = Start(new Do(says: first));
        Stack(game, P0, Creature("A"), Creature("B"), Creature("C"));
        var it = Play(game, "Gilt-Leaf Seer", "{2}{G}");
        Pay(game, it, "{G}{T}");
        Assert.Equal(order, OnTop(game, 3));
    }

    [Theory]
    [InlineData(2, "Hand,Library", 0)]
    [InlineData(3, "Library,Hand", 1)]
    public void Instrument_of_the_Bards_sings_of_a_creature_as_costly_as_its_harmony(int harmony, string zones, int treasures)
    {
        var game = Start(new Do("Bear|Hero"));
        var (bear, hero) = (Top(game, Creature("Bear")), Top(game, Creature("Hero", cost: "{2}{G}") with { Supertypes = ["Legendary"] }));
        var it = Play(game, "Instrument of the Bards", "{G}");
        Begin(game, Step.Upkeep, P1);
        for (var i = 0; i < harmony; i++) Begin(game, Step.Upkeep);
        Begin(game, Step.Main1);
        Assert.Equal(harmony, Counters(game, it, "harmony"));
        Pay(game, it, "{3}{G}{T}");
        Assert.Equal((zones, treasures, true), (Zones(game, bear, hero), On(game, "Treasure"), Shuffled(game)));
    }

    [Fact]
    public void Instrument_of_the_Bards_may_go_without_harmony()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Instrument of the Bards");
        Begin(game, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "harmony"));
    }

    [Theory]
    [InlineData(true, "Library,Battlefield,Library", "Third")]
    [InlineData(false, "Library,Library,Library", "Third")]
    public void Perception_Bobblehead_casts_from_as_many_cards_as_there_are_Bobbleheads(bool yes, string zones, string top)
    {
        var game = Start(new Do("Costly|Third|Cheap", yes: yes, few: !yes));
        var it = Play(game, "Perception Bobblehead", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Untap(it);
        Put(game, Thing("Other", "{3}", "Artifact") with { Subtypes = ["Bobblehead"] }, P0);
        var cards = Stack(game, P0, Creature("Costly", cost: "{3}{G}"), Creature("Cheap", cost: "{2}{G}"), Creature("Third"));
        Pay(game, it, "{3}{T}");
        Assert.Equal((zones, top), (Zones(game, cards), OnTop(game, 1)));
        Assert.Contains("Costly", AtBottom(game, 2));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Library)]
    public void Mayael_brings_down_something_with_power_five(bool yes, Zone zone)
    {
        var game = Start(new Do("Small|Sixth|Big", yes: yes, few: !yes));
        var cards = Stack(game, P0, Creature("Small", 4, 9), Creature("Big", 5, 1), Creature("A"), Creature("B"), Creature("C"), Creature("Sixth", 6, 6));
        var it = Play(game, "Mayael the Anima", "{R}{G}{W}");
        Pay(game, it, "{3}{R}{G}{W}{T}");
        Assert.Equal((zone, "Sixth"), (In(game, cards[1]), OnTop(game, 1)));
        Assert.All(cards[..1].Concat(cards[2..5]), x => Assert.Contains(x, game.P0().Library.TakeLast(yes ? 4 : 5)));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Library)]
    public void Icon_of_Ancestry_raises_and_finds_its_kin(bool yes, Zone zone)
    {
        var game = Start(new Do("Bear|Fourth|Elf", says: "Elf", yes: yes, few: !yes));
        var it = Play(game, "Icon of Ancestry", "{3}");
        Assert.Equal("3/3 2/2 2/2", Sizes(game, Friend(game, type: "Elf"), Friend(game), Foe(game, type: "Elf")));
        var cards = Stack(game, P0, Creature("Bear"), Creature("Elf", type: "Elf"), Creature("Other"), Creature("Fourth", type: "Elf"));
        Pay(game, it, "{3}{T}");
        Assert.Equal((zone, "Fourth"), (In(game, cards[1]), OnTop(game, 1)));
        Assert.Contains(cards[0], game.P0().Library.TakeLast(3));
        Assert.Equal(yes, game.State.Object(cards[1]).IsKnownTo(P1));
    }

    [Theory]
    [InlineData(2, "Library,Hand,Library", "Third")]
    [InlineData(1, "Library,Library,Library", "Hero")]
    public void Heroes_Podium_makes_heroes_of_heroes(int x, string zones, string top)
    {
        var game = Start(new Do("Bear|Third|Hero", number: x));
        var it = Play(game, "Heroes' Podium", "{5}");
        CardDefinition Legend(string name) => Creature(name) with { Supertypes = ["Legendary"] };
        ObjectId[] all = [Put(game, Legend("One"), P0), Put(game, Legend("Two"), P0), Put(game, Legend("Three"), P0), Friend(game), Put(game, Legend("Foe"), P1)];
        Assert.Equal("4/4 4/4 4/4 2/2 2/2", Sizes(game, all));
        var cards = Stack(game, P0, Creature("Bear"), Legend("Hero"), Legend("Third"));
        Pay(game, it, $"{{{x}}}{{T}}", "look at the top", x: true);
        Assert.Equal((zones, top), (Zones(game, cards), OnTop(game, 1)));
    }

    [Fact]
    public void Loot_lets_you_play_two_lands()
    {
        var game = Start();
        Play(game, "Loot, Exuberant Explorer", "{2}{G}");
        PlayLand(game, "Forest");
        PlayLand(game, "Forest");
        Assert.False(CanCast(game, Held(game, Named("Forest"))));
    }

    [Theory]
    [InlineData(true, "Library,Battlefield,Library")]
    [InlineData(false, "Library,Library,Library")]
    public void Loot_finds_a_creature_your_lands_could_pay(bool yes, string zones)
    {
        var game = Start(new Do("Three|Seventh|Two", yes: yes, few: !yes));
        var it = Put(game, "Loot, Exuberant Explorer");
        foreach (var land in Lands(game, "Forest", 2)) game.Emit(new Tapped(land));
        Lands(game, "Plains", 2, P1);
        var cards = Stack(game, P0, Creature("Three", cost: "{2}{G}"), Creature("Two"), Named("Island"), Named("Island"), Named("Island"), Named("Island"), Creature("Seventh"));
        Pay(game, it, "{4}{G}{G}{T}");
        Assert.Equal((zones, "Seventh"), (Zones(game, [.. cards[..2], cards[6]]), OnTop(game, 1)));
    }

    [Fact]
    public void Mtenda_Griffin_changes_places_with_a_dead_Griffin_in_your_upkeep()
    {
        var game = Start(new Do("Bear|Griffin"));
        var it = Play(game, "Mtenda Griffin", "{3}{W}");
        var (bear, griffin) = (Dead(game, Creature("Bear")), Dead(game, Creature("Griffin", type: "Griffin")));
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it, "{W}")));
        Turn(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{W}"));
        Turn(game, P0, Step.Upkeep);
        Pay(game, it, "{W}{T}");
        Assert.Equal("Hand,Hand,Graveyard", Zones(game, it, griffin, bear));
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Hand)]
    public void Geth_lends_a_creature_life_once(Zone leaves)
    {
        var game = Start(new Do("Relic|Dead"));
        var it = Play(game, "Geth, Thane of Contracts", "{1}{B}{B}");
        Assert.Equal("1/1 2/2 3/4", Sizes(game, Friend(game), Foe(game), it));
        Dead(game, Thing("Relic", "{1}", "Artifact"));
        var dead = Dead(game, Creature("Dead", 3, 3));
        OnlyAsASorcery(game, it, "{1}{B}{B}{T}");
        Pay(game, it, "{1}{B}{B}{T}");
        Assert.Equal((Zone.Battlefield, "2/2"), (In(game, dead), PT(game, dead)));
        Turn(game, P1);
        game.MoveToZone(it, Zone.Hand);
        game.MoveToZone(dead, leaves);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, dead));
    }

    [Theory]
    [InlineData("Nephalia Smuggler", "{U}", "{3}{U}{T}", 0, 20)]
    [InlineData("Distinguished Conjurer", "{1}{W}", "{4}{W}{T}", 1, 21)]
    public void A_borrowed_creature_is_sent_away_and_comes_back(string name, string cost, string use, int whose, int life)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, name, cost);
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Assert.False(Offered(game, it, use));
        Cast(game, "Act of Treason");
        Assert.Equal((P0, 20), (Whose(game, foe), Life(game)));
        Pay(game, it, use);
        Assert.Equal((new PlayerId(whose), Zone.Battlefield, 0), (Whose(game, foe), In(game, foe), Counters(game, foe)));
        Turn(game, P1);
        Assert.Equal(new PlayerId(whose), Whose(game, foe));
        Friend(game);
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Mike_brings_back_whoever_fell_this_turn()
    {
        var game = Start(new Do("Old|New"));
        var it = Play(game, "Mike, the Dungeon Master", "{1}{G}{W}");
        var (old, fresh) = (Dead(game, Creature("Old")), Friend(game, name: "New"));
        Assert.False(Offered(game, it, "{2}"));
        Dies(game, fresh);
        Pay(game, it, "{2}{T}");
        Assert.Equal(("Graveyard,Battlefield", true), (Zones(game, old, fresh), Tapped(game, fresh)));
        Dies(game, fresh);
        Turn(game, P1);
        Turn(game, P0);
        game.Untap(it);
        Assert.False(Offered(game, it, "{2}"));
    }

    [Theory]
    [InlineData("{W}{T}", "return it to the battlefield", Zone.Battlefield, 0)]
    [InlineData("{B}{T}", "draws two", Zone.Exile, 2)]
    public void Triad_of_Fates_deals_with_whom_it_marked(string cost, string text, Zone zone, int drawn)
    {
        var game = Start(new Do("Triad of Fates|Foe"));
        var it = Play(game, "Triad of Fates", "{2}{W}{B}");
        var (foe, _) = (Foe(game), Friend(game));
        Assert.False(Offered(game, it, cost, text));
        Pay(game, it, "{1}{T}", "put a fate counter");
        Assert.Equal((1, 0), (Counters(game, foe, "fate"), Counters(game, it, "fate")));
        game.Emit(new Tapped(foe));
        game.Untap(it);
        Pay(game, it, cost, text);
        Assert.Equal((zone, drawn, 0, false, 0), (In(game, foe), Hand(game, P1), Hand(game), Tapped(game, foe), Counters(game, foe, "fate")));
    }

    [Theory]
    [InlineData("Forest", false)]
    [InlineData("Thawing Glaciers", true)]
    public void Ruin_Ghost_renews_a_land(string name, bool tapped)
    {
        var game = Start(new Do("Plains|" + name));
        var it = Play(game, "Ruin Ghost", "{1}{W}");
        Put(game, "Plains", P1);
        var land = Put(game, name);
        game.Emit(new Tapped(land));
        Count(game, land, "charge", 1);
        Pay(game, it, "{W}{T}");
        Assert.Equal((Zone.Battlefield, tapped, 0), (In(game, land), Tapped(game, land), Counters(game, land, "charge")));
    }

    [Fact]
    public void Cyclopean_Snare_taps_and_comes_home()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Cyclopean Snare", "{2}");
        var foe = Foe(game);
        Pay(game, it, "{3}{T}");
        Assert.Equal((true, Zone.Hand), (Tapped(game, foe), In(game, it)));
    }

    [Fact]
    public void Thran_Tome_loses_the_card_your_opponent_picks()
    {
        var game = Start(new Do("P1|A"), new Do("B"));
        var cards = Stack(game, P0, Creature("A"), Creature("B"), Creature("C"), Creature("D"));
        var it = Play(game, "Thran Tome", "{4}");
        Pay(game, it, "{5}{T}");
        Assert.Equal("Hand,Graveyard,Hand,Library", Zones(game, cards));
    }

    [Fact]
    public void Cabal_Interrogator_takes_one_of_the_cards_they_show()
    {
        var game = Start(new Do("P1|Three|Two", number: 2), new Do("One|Two"));
        var it = Play(game, "Cabal Interrogator", "{1}{B}");
        ObjectId[] cards = [Held(game, Creature("One"), P1), Held(game, Creature("Two"), P1), Held(game, Creature("Three"), P1)];
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}{T}", x: true);
        Assert.Equal(("Hand,Graveyard,Hand", false), (Zones(game, cards), game.State.Object(cards[2]).IsKnownTo(P0)));
    }

    [Fact]
    public void Yenna_copies_an_enchantment_that_has_no_double()
    {
        var game = Start(new Do("Twin|Solo"));
        var it = Play(game, "Yenna, Redtooth Regent", "{2}{G}{W}");
        for (var i = 0; i < 2; i++) Put(game, Thing("Twin", "{1}", "Enchantment"), P0);
        Put(game, Thing("Solo", "{1}", "Enchantment"), P1);
        Put(game, Thing("Solo", "{1}", "Enchantment") with { Supertypes = ["Legendary"] }, P0);
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}{T}");
        Assert.Equal((2, 2, 1, true), (On(game, "Solo"), On(game, "Twin"), Tokens(game).Count, Tapped(game, it)));
        Assert.DoesNotContain("Legendary", Now(game, Tokens(game)[0].Id).Supertypes);
    }

    [Fact]
    public void Yenna_wakes_and_scries_for_an_Aura()
    {
        var game = Start(new Do("Friend|Holy Strength"));
        var it = Play(game, "Yenna, Redtooth Regent", "{2}{G}{W}");
        var friend = Friend(game);
        Cast(game, "Holy Strength");
        Pay(game, it, "{2}{T}", settle: false);
        Settle(game);
        Assert.Equal(("4/6", 1, 2), (PT(game, friend), Tokens(game).Count, game.Log.OfType<Scryed>().Sum(x => x.Top.Count + x.Bottom.Count)));
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData(4, 1, 4)]
    [InlineData(2, 5, 5)]
    [InlineData(0, 0, 0)]
    public void Willowdusk_gives_the_greater_of_life_gained_and_lost(int gained, int lost, int counters)
    {
        var game = Start(new Do("Willowdusk, Essence Seer|Friend"));
        var it = Play(game, "Willowdusk, Essence Seer", "{1}{B}{G}");
        var friend = Friend(game);
        game.ChangeLife(P0, 7, "test");
        Turn(game, P1);
        Turn(game, P0);
        if (gained > 0) game.ChangeLife(P0, gained, "test");
        if (lost > 0) game.ChangeLife(P0, -lost, "test");
        game.ChangeLife(P1, 9, "test");
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}{T}");
        Assert.Equal((counters, 0), (Counters(game, friend), Counters(game, it)));
    }

    [Theory]
    [InlineData("{R}{R}{T}", "destroy it and this", "Graveyard,Graveyard")]
    [InlineData("{R}{R}{R}{R}{T}", "destroy it at", "Battlefield,Graveyard")]
    public void Goblin_Sappers_get_a_creature_through_and_blow_it_up(string cost, string text, string zones)
    {
        var game = Start(new Do("Foe|Friend"));
        var it = Play(game, "Goblin Sappers", "{1}{R}");
        var (friend, foe) = (Friend(game), Foe(game));
        Pay(game, it, cost, text);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage }) Combat(game, step, [friend], (foe, friend));
        Assert.Equal((18, "Battlefield,Battlefield"), (Life(game, P1), Zones(game, it, friend)));
        Combat(game, Step.EndCombat, []);
        Assert.Equal(zones, Zones(game, it, friend));
    }

    [Theory]
    [InlineData(7, 1)]
    [InlineData(8, 2)]
    public void Zimone_draws_twice_with_eight_lands(int lands, int drawn)
    {
        var game = Start();
        var it = Play(game, "Zimone, Quandrix Prodigy", "{G}{U}");
        foreach (var land in Lands(game, "Forest", lands)) game.Emit(new Tapped(land));
        Pay(game, it, "{4}{T}", "draw a card");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Hand)]
    public void Zimone_may_put_down_a_land_tapped(bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes, few: !yes));
        var it = Put(game, "Zimone, Quandrix Prodigy");
        var land = Held(game, Named("Forest"));
        Pay(game, it, "{1}{T}", "put a land card");
        Assert.Equal((zone, yes), (In(game, land), Tapped(game, land)));
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(7, false)]
    public void Orochi_Eggwatcher_flips_with_ten_creatures(int others, bool flipped)
    {
        var game = Start(new Do("Friend"));
        var it = Play(game, "Orochi Eggwatcher // Shidako, Broodmistress", "{2}{G}");
        for (var i = 0; i < others; i++) Friend(game, name: "Egg");
        Foe(game);
        Pay(game, it, "{2}{G}{T}");
        Assert.Equal(("1/1 Green Creature Snake", flipped ? "3/3 Green Creature Shaman Snake" : "1/1 Green Creature Shaman Snake"), (Looks(game, Tokens(game).Single().Id), Looks(game, it)));
        Assert.Equal(flipped, Now(game, it).Supertypes.Contains("Legendary"));
    }

    [Fact]
    public void Shidako_feeds_one_creature_to_another()
    {
        var game = Start(new Do("Foe|Egg"));
        var it = Put(game, "Orochi Eggwatcher // Shidako, Broodmistress");
        for (var i = 0; i < 8; i++) Friend(game, name: "Egg");
        var foe = Foe(game);
        Pay(game, it, "{2}{G}{T}");
        foreach (var egg in game.State.Battlefield.Where(x => x.Card.Name == "Egg").Skip(1).ToList()) game.MoveToZone(egg.Id, Zone.Hand);
        game.MoveToZone(Tokens(game)[0].Id, Zone.Hand);
        Settle(game);
        game.Emit(new Tapped(it));
        Pay(game, it, "{G}");
        Assert.Equal((0, "5/5"), (On(game, "Egg"), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData(1, true, Zone.Battlefield)]
    [InlineData(2, true, Zone.Exile)]
    [InlineData(1, false, Zone.Exile)]
    public void Collectors_Cage_opens_for_three_different_powers(int size, bool yes, Zone zone)
    {
        var game = Start(new Do("Hidden|Foe|Friend", yes: yes));
        var cards = Stack(game, P0, Creature("A"), Creature("B"), Creature("C"), Creature("Hidden", 7, 7, cost: "{7}"), Creature("D"), Creature("Sixth"));
        var it = Play(game, "Collector's Cage", "{1}{W}");
        Assert.Equal((Zone.Exile, true, "Sixth", false), (In(game, cards[3]), game.State.Object(cards[3]).FaceDown, OnTop(game, 1), game.State.Object(cards[3]).IsKnownTo(P1)));
        Assert.All(cards[..3], x => Assert.Contains(x, game.P0().Library.TakeLast(4)));
        var friend = Friend(game);
        Foe(game, 9, 9);
        Friend(game, size, 5, name: "Second");
        Friend(game, 2, 5, name: "Third");
        Pay(game, it, "{1}{T}");
        Assert.Equal(("3/3", zone), (PT(game, friend), In(game, cards[3])));
    }

    [Theory]
    [InlineData(8, "2/3 Blue Creature Human Wizard")]
    [InlineData(7, "1/2 Blue Creature Human Wizard")]
    public void Jushi_Apprentice_flips_with_nine_cards(int held, string looks)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Jushi Apprentice // Tomoya the Revealer", "{1}{U}");
        for (var i = 0; i < held; i++) Held(game, Bear);
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((held + 1, looks), (Hand(game), Looks(game, it)));
        if (held < 8) return;
        game.Untap(it);
        Pay(game, it, "{3}{U}{U}{T}");
        Assert.Equal((9, 9), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Artifact", false)]
    [InlineData("Creature", true)]
    public void Lumengrid_Augur_wakes_for_a_discarded_artifact(string type, bool tapped)
    {
        var game = Start(new Do("P1"), new Do("Junk"));
        var it = Play(game, "Lumengrid Augur", "{3}{U}");
        var junk = Held(game, Thing("Junk", "{1}", type), P1);
        Pay(game, it, "{1}{T}", settle: false);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 1, tapped), (In(game, junk), Hand(game, P1), Tapped(game, it)));
    }

    [Fact]
    public void Treasure_Map_leads_to_a_cove()
    {
        var game = Start(new Do("Treasure"));
        var it = Play(game, "Treasure Map // Treasure Cove", "{2}");
        for (var i = 1; i <= 3; i++)
        {
            game.Untap(it);
            Pay(game, it, "{1}{T}", settle: false);
            Settle(game);
            Assert.Equal((i % 3, i == 3 ? 3 : 0, i), (Counters(game, it, "landmark"), On(game, "Treasure"), game.Log.OfType<Scryed>().Sum(x => x.Top.Count + x.Bottom.Count)));
        }
        game.Untap(it);
        Assert.Equal(("Colorless Land", "C"), (Looks(game, it), TapsFor(game, it)));
        game.Untap(it);
        Pay(game, it, "{T}", "draw a card");
        Assert.Equal((1, 2), (Hand(game), On(game, "Treasure")));
    }

    [Theory]
    [InlineData("Plains", 20, true, 19, Zone.Hand)]
    [InlineData("Plains", 20, false, 20, Zone.Graveyard)]
    [InlineData("Bear", 20, true, 18, Zone.Hand)]
    [InlineData("Bear", 20, false, 20, Zone.Graveyard)]
    [InlineData("Bear", 1, true, 1, Zone.Graveyard)]
    public void Wand_of_Ith_asks_life_for_a_card(string name, int life, bool pays, int left, Zone zone)
    {
        var game = Start(new Do("P1"), new Do(yes: pays));
        var it = Play(game, "Wand of Ith", "{4}");
        game.ChangeLife(P1, life - 20, "test");
        var card = Held(game, name == "Bear" ? Creature("Bear") : Named(name), P1);
        Begin(game, Step.Upkeep, P1);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.False(Offered(game, it, "{3}"));
        Turn(game, P0);
        Pay(game, it, "{3}{T}");
        Assert.Equal((left, zone), (Life(game, P1), In(game, card)));
    }

    [Theory]
    [InlineData("Creature", Zone.Battlefield)]
    [InlineData("Artifact", Zone.Graveyard)]
    public void Zoologist_releases_a_creature_or_buries_the_card(string type, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Zoologist", "{3}{G}");
        var card = Top(game, Thing("Card", "{1}", type));
        Pay(game, it, "{3}{G}{T}");
        Assert.Equal(zone, In(game, card));
    }

    [Theory]
    [InlineData("Creature", Zone.Library, 1, 20)]
    [InlineData("Land", Zone.Battlefield, 0, 20)]
    [InlineData("Artifact", Zone.Library, 0, 22)]
    public void Druidic_Satchel_yields_by_the_kind_of_card(string type, Zone zone, int saprolings, int life)
    {
        var game = Start();
        var it = Play(game, "Druidic Satchel", "{3}");
        var card = Top(game, Thing("Card", "{0}", type));
        Pay(game, it, "{2}{T}");
        Assert.Equal((zone, saprolings, life, false), (In(game, card), On(game, "Saproling"), Life(game), Tapped(game, card)));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Green Creature Saproling", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData("Creature", 1)]
    [InlineData("Artifact", 0)]
    public void Cellar_Door_opens_on_the_bottom_card(string type, int zombies)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Cellar Door", "{2}");
        var card = Put(game, Thing("Card", "{1}", type), P1, Zone.Library);
        Assert.Equal("Card", AtBottom(game, 1, P1));
        Pay(game, it, "{3}{T}");
        Assert.Equal((Zone.Graveyard, zombies), (In(game, card), On(game, "Zombie")));
        Assert.All(Tokens(game), x => Assert.Equal("2/2 Black Creature Zombie", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData("Bear", 22)]
    [InlineData("Relic", 20)]
    public void Graveyard_Shovel_has_a_player_give_up_a_dead_card(string gives, int life)
    {
        var game = Start(new Do("P1"), new Do(gives));
        var it = Play(game, "Graveyard Shovel", "{2}");
        ObjectId[] cards = [Dead(game, Creature("Bear"), P1), Dead(game, Thing("Relic", "{1}", "Artifact"), P1)];
        Pay(game, it, "{2}{T}");
        Assert.Equal((gives == "Bear" ? "Exile,Graveyard" : "Graveyard,Exile", life, 20), (Zones(game, cards), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Bison", "", true, Zone.Battlefield)]
    [InlineData("Bison", "battlefield", true, Zone.Hand)]
    [InlineData("Bear", "", true, Zone.Hand)]
    [InlineData("Bear", "", false, Zone.Library)]
    [InlineData("Bear", "hand", true, Zone.Graveyard)]
    [InlineData("Relic", "", true, Zone.Graveyard)]
    [InlineData("Relic", "", false, Zone.Library)]
    public void Bison_Whistle_calls_a_Bison_first(string kind, string no, bool yes, Zone zone)
    {
        var game = Start(new Do(no: no == "" ? null : no, yes: yes));
        var it = Play(game, "Bison Whistle", "{1}{G}");
        var card = Top(game, kind == "Relic" ? Thing("Card", "{1}", "Artifact") : Creature("Card", type: kind));
        Pay(game, it, "{1}{T}");
        Assert.Equal((zone, 40 + (zone == Zone.Library ? 1 : 0)), (In(game, card), Library(game)));
    }

    [Theory]
    [InlineData("Mount", "", true, "hand")]
    [InlineData("Mount", "hand", true, "bottom")]
    [InlineData("Mount", "", false, "top")]
    [InlineData("Bear", "", true, "bottom")]
    [InlineData("Bear", "", false, "top")]
    public void Bucolic_Ranch_looks_for_a_Mount(string type, string no, bool yes, string where)
    {
        var game = Start(new Do(no: no == "" ? null : no, yes: yes));
        var it = PlayLand(game, "Bucolic Ranch");
        var card = Top(game, Creature("Card", type: type));
        Pay(game, it, "{3}{T}");
        Assert.Equal(where, In(game, card) == Zone.Hand ? "hand" : game.P0().Library[0] == card ? "top" : game.P0().Library[^1] == card ? "bottom" : "?");
    }

    [Fact]
    public void Bucolic_Ranch_has_colors_for_a_Mount_alone()
    {
        var game = Start();
        Put(game, "Bucolic Ranch");
        var (mount, bear, plain) = (Held(game, Creature("Mount", type: "Mount", cost: "{G}")), Held(game, Creature("Bear", cost: "{G}")), Held(game, Creature("Golem", cost: "{1}")));
        Assert.Equal((true, false, true), (Castable(game, mount, ""), Castable(game, bear, ""), Castable(game, plain, "")));
    }

    [Theory]
    [InlineData("Card", Zone.Graveyard, 0)]
    [InlineData("Other", Zone.Hand, 1)]
    public void Candles_of_Leng_burn_out_on_a_name_already_dead(string dead, Zone zone, int drawn)
    {
        var game = Start();
        var it = Play(game, "Candles of Leng", "{2}");
        Dead(game, Creature(dead));
        Dead(game, Creature("Card"), P1);
        var card = Top(game, Creature("Card"));
        Pay(game, it, "{4}{T}");
        Assert.Equal((zone, drawn), (In(game, card), Hand(game)));
    }

    [Theory]
    [InlineData("Zombie", Zone.Exile)]
    [InlineData("Bear", Zone.Battlefield)]
    public void Holy_Justiciar_banishes_Zombies(string type, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Holy Justiciar", "{3}{W}");
        var foe = Foe(game, type: type);
        Pay(game, it, "{2}{W}{T}");
        Assert.Equal((zone, zone == Zone.Battlefield), (In(game, foe), Tapped(game, foe)));
    }

    [Theory]
    [InlineData("Snow-Covered Island", true, Zone.Hand)]
    [InlineData("Snow-Covered Island", false, Zone.Library)]
    [InlineData("Island", true, Zone.Library)]
    public void Scrying_Sheets_draws_snow_with_snow(string name, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = PlayLand(game, "Scrying Sheets");
        Assert.Equal("C", TapsFor(game, it));
        game.Untap(it);
        var card = Top(game, name);
        Lands(game, "Forest", 2);
        Assert.False(Offered(game, it));
        Put(game, "Snow-Covered Forest");
        Assert.True(Offered(game, it));
        game.Take(Abilities(game, it)[0], P0);
        Settle(game);
        Assert.Equal((zone, true, 1), (In(game, card), Tapped(game, it), game.State.Battlefield.Count(x => !x.Tapped)));
    }

    [Theory]
    [InlineData("Plains", true)]
    [InlineData("Mutavault", false)]
    public void Helldozer_goes_on_after_a_nonbasic_land(string name, bool tapped)
    {
        var game = Start(new Do(name));
        var it = Play(game, "Helldozer", "{3}{B}{B}{B}");
        var land = Put(game, name, P1);
        Pay(game, it, "{B}{B}{B}{T}", settle: false);
        Settle(game);
        Assert.Equal((Zone.Graveyard, tapped), (In(game, land), Tapped(game, it)));
    }

    [Fact]
    public void Wirefly_Hive_breeds_or_loses_every_Wirefly()
    {
        var game = Start();
        var it = Play(game, "Wirefly Hive", "{3}");
        var other = Friend(game);
        for (var i = 1; i <= 2; i++)
        {
            Toss(game, true);
            Pay(game, it, "{3}{T}");
            game.Untap(it);
            Assert.Equal(i, On(game, "Wirefly"));
        }
        Assert.Equal(("2/2 Colorless Artifact Creature Insect", true), (Looks(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Flying")));
        Toss(game, false);
        Pay(game, it, "{3}{T}");
        Assert.Equal((0, "Battlefield,Battlefield"), (On(game, "Wirefly"), Zones(game, it, other)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void The_Gold_Saucer_pays_out_and_takes_prizes(bool won, int treasures)
    {
        var game = Start(new Do("Relic"));
        var it = PlayLand(game, "The Gold Saucer");
        Assert.Equal("C", TapsFor(game, it));
        game.Untap(it);
        Toss(game, won);
        Pay(game, it, "{2}{T}", "flip a coin");
        Assert.Equal(treasures, On(game, "Treasure"));
        game.Untap(it);
        foreach (var token in Tokens(game)) game.MoveToZone(token.Id, Zone.Exile);
        Settle(game);
        Put(game, Thing("Relic", "{1}", "Artifact"), P0);
        Assert.False(Offered(game, it, "{3}", "draw a card"));
        Put(game, Thing("Relic", "{1}", "Artifact"), P0);
        Pay(game, it, "{3}{T}", "draw a card");
        Assert.Equal((1, 0), (Hand(game), On(game, "Relic")));
    }

    [Theory]
    [InlineData(true, "Graveyard,Graveyard")]
    [InlineData(false, "Hand,Hand")]
    public void Dakra_Mystic_buries_or_gives_what_each_reveals(bool yes, string zones)
    {
        var game = Start(new Do(yes: yes), new Do(yes: !yes));
        var it = Play(game, "Dakra Mystic", "{U}");
        ObjectId[] cards = [Top(game, Creature("Mine")), Top(game, Creature("Theirs"), P1)];
        Pay(game, it, "{U}{T}");
        Assert.Equal((zones, 40, 40), (Zones(game, cards), Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData(2, 1, 22)]
    [InlineData(0, 0, 20)]
    public void Woeleecher_drinks_a_minus_counter(int counters, int left, int life)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Woeleecher", "{5}{W}");
        var foe = Foe(game, 5, 5);
        if (counters > 0) Count(game, foe, "-1/-1", counters);
        Pay(game, it, "{W}{T}");
        Assert.Equal((left, life), (Counters(game, foe, "-1/-1"), Life(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sanctuary_Wall_may_stun_at_its_own_cost(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes));
        var it = Play(game, "Sanctuary Wall", "{1}{W}");
        var foe = Foe(game);
        Pay(game, it, "{2}{W}{T}");
        var stuns = yes ? 1 : 0;
        Assert.Equal((true, stuns, stuns, true), (Tapped(game, foe), Counters(game, foe, "stun"), Counters(game, it, "stun"), Has(game, it, "Defender")));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal((yes, yes, 0, 0), (Tapped(game, foe), Tapped(game, it), Counters(game, foe, "stun"), Counters(game, it, "stun")));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard")]
    [InlineData(false, "Graveyard,Battlefield")]
    public void Goblin_Archaeologist_digs_or_is_buried(bool won, string zones)
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Goblin Archaeologist", "{1}{R}");
        var relic = Put(game, Thing("Relic", "{1}", "Artifact"), P1);
        Toss(game, won);
        Pay(game, it, "{R}{T}", settle: false);
        Settle(game);
        Assert.Equal((zones, false), (Zones(game, it, relic), won && Tapped(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 3)]
    [InlineData(false, Zone.Battlefield, 0)]
    public void Sorcerers_Strongbox_opens_on_a_won_flip(bool won, Zone zone, int drawn)
    {
        var game = Start();
        var it = Play(game, "Sorcerer's Strongbox", "{4}");
        Toss(game, won);
        Pay(game, it, "{2}{T}", settle: false);
        Settle(game);
        Assert.Equal((zone, drawn), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Stiltzkin_draws_for_what_he_hands_over(bool gone, int drawn)
    {
        var game = Start(new Do("P1|Stiltzkin, Moogle Merchant|Foe|Friend"));
        var it = Play(game, "Stiltzkin, Moogle Merchant", "{W}");
        var (friend, _) = (Friend(game), Foe(game));
        Pay(game, it, "{2}{T}", settle: false);
        if (gone) game.MoveToZone(friend, Zone.Graveyard);
        Settle(game);
        Assert.Equal((drawn, true, P0), (Hand(game), Has(game, it, "Lifelink"), Whose(game, it)));
        Turn(game, P1);
        Assert.Equal(gone ? P0 : P1, Whose(game, friend));
    }

    [Theory]
    [InlineData(false, 4, 2)]
    [InlineData(true, 0, 0)]
    public void Durkwood_Tracker_trades_blows_with_an_attacker_if_it_is_there(bool gone, int dealt, int taken)
    {
        var game = Start(new Do("Home|Foe"));
        var it = Play(game, "Durkwood Tracker", "{4}{G}");
        var (foe, _) = (Foe(game, 2, 6), Foe(game, name: "Home"));
        Turn(game, P1);
        Raid(game, foe);
        Pay(game, it, "{1}{G}{T}", settle: false);
        if (gone) game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((dealt, taken), (Damage(game, foe), Damage(game, it)));
    }

    [Fact]
    public void League_Guildmage_draws()
    {
        var game = Start();
        var it = Play(game, "League Guildmage", "{U}{R}");
        Pay(game, it, "{3}{U}{T}", "draw a card");
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData(1, 14, 2)]
    [InlineData(3, 17, 4)]
    public void League_Guildmage_copies_a_spell_that_costs_X(int x, int life, int drawn)
    {
        var game = Start(new Do("P1", number: x));
        var it = Put(game, "League Guildmage");
        Cast(game, "Divination", settle: false);
        Cast(game, "Lightning Bolt", settle: false);
        Pay(game, it, $"{{{x}}}{{R}}{{T}}", "copy target", x: true);
        Assert.Equal((life, drawn), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(1, "2/3", -1)]
    [InlineData(2, "2/4", 14)]
    [InlineData(4, "2/5", 11)]
    public void Echo_Mage_echoes_louder_with_each_level(int levels, string size, int life)
    {
        var game = Start(new Do("P1"), new Do("P1"));
        var it = Play(game, "Echo Mage", "{1}{U}{U}");
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{1}{U}"));
        Begin(game, Step.Main1);
        for (var i = 0; i < levels; i++) Pay(game, it, "{1}{U}");
        Assert.Equal((size, levels), (PT(game, it), Counters(game, it, "level")));
        Cast(game, "Lightning Bolt", P1, settle: false);
        if (life < 0) { Assert.False(Offered(game, it, "{U}{U}")); return; }
        Pay(game, it, "{U}{U}{T}");
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Saheeli_copies_a_creature_as_a_hasty_artifact_for_a_turn()
    {
        var game = Start(new Do("Saheeli, the Sun's Brilliance|Foe|Friend"));
        var it = Play(game, "Saheeli, the Sun's Brilliance", "{U}{R}");
        var (friend, _) = (Friend(game), Foe(game));
        Count(game, friend, "+1/+1", 1);
        Pay(game, it, "{U}{R}{T}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("2/2 Green Artifact Creature Bear", true, false), (Looks(game, token), Has(game, token, "Haste"), Has(game, friend, "Haste")));
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, friend)));
    }

    [Fact]
    public void The_Fire_Crystal_copies_a_creature_for_a_turn()
    {
        var game = Start(new Do("Foe|Friend"));
        var it = Play(game, "The Fire Crystal", "{2}{R}{R}");
        var (friend, foe) = (Friend(game), Foe(game));
        Assert.Equal((true, false), (Has(game, friend, "Haste"), Has(game, foe, "Haste")));
        Assert.Equal((true, false, false), (Castable(game, Held(game, Creature("Red", cost: "{1}{R}")), "{R}"), Castable(game, Held(game, Creature("Green", cost: "{1}{G}")), "{G}"), Castable(game, Held(game, Creature("Deep", cost: "{R}{R}")), "{R}")));
        Pay(game, it, "{4}{R}{R}{T}");
        Assert.Equal("2/2 Green Creature Bear", Looks(game, Tokens(game).Single().Id));
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, friend)));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Shorikai_is_crewed_by_its_Pilots_as_if_they_were_stronger(int power, bool crewed)
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Shorikai, Genesis Engine", "{2}{W}{U}");
        for (var i = 1; i <= 2; i++)
        {
            var junk = Held(game, Creature("Junk"));
            Pay(game, it, "{1}{T}", "draw two");
            Assert.Equal((2 * i, Zone.Graveyard, i), (Hand(game), In(game, junk), On(game, "Pilot")));
            game.Untap(it);
        }
        Assert.Equal("1/1 Colorless Creature Pilot", Looks(game, Tokens(game)[0].Id));
        Friend(game, power, 2);
        Pool(game, "");
        Assert.Equal((crewed, "White Blue Artifact Vehicle"), (Offered(game, it, "", "crew 8"), Looks(game, it)));
        if (!crewed) return;
        Pay(game, it, "", "crew 8");
        Assert.Equal(("8/8 White Blue Artifact Creature Vehicle", 3), (Looks(game, it), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Fact]
    public void Hornet_Cannon_shoots_a_Hornet()
    {
        var game = Start();
        var it = Play(game, "Hornet Cannon", "{4}");
        Pay(game, it, "{3}{T}");
        var hornet = Tokens(game).Single().Id;
        Assert.Equal(("Hornet", "1/1 Colorless Artifact Creature Insect", true, true), (game.State.Object(hornet).Card.Name, Looks(game, hornet), Has(game, hornet, "Flying"), Has(game, hornet, "Haste")));
        var spared = Put(game, Creature("Hornet"), P0);
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, spared)));
    }

    [Fact]
    public void Hornet_Cannon_destroys_its_Hornet_and_so_can_fail()
    {
        var game = Start();
        var it = Put(game, "Hornet Cannon");
        Put(game, "Darksteel Forge");
        Pay(game, it, "{3}{T}");
        Begin(game, Step.End);
        Assert.Equal(1, On(game, "Hornet"));
    }

    [Fact]
    public void Collectors_Vault_trades_a_card_and_adds_a_Treasure()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Collector's Vault", "{2}");
        var junk = Held(game, Creature("Junk"));
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Graveyard, 1, 1), (In(game, junk), Hand(game), On(game, "Treasure")));
    }

    [Fact]
    public void Cemetery_Reaper_makes_Zombies_of_the_dead()
    {
        var game = Start(new Do("Relic|Dead"));
        var it = Play(game, "Cemetery Reaper", "{1}{B}{B}");
        Dead(game, Thing("Relic", "{1}", "Artifact"), P1);
        var dead = Dead(game, Creature("Dead"), P1);
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((Zone.Exile, "3/3 Black Creature Zombie", "2/2 2/2"), (In(game, dead), Looks(game, Tokens(game).Single().Id), Sizes(game, it, Foe(game, type: "Zombie"))));
    }

    [Fact]
    public void Emil_grows_a_Fractal_by_differently_named_lands()
    {
        var game = Start();
        var it = Play(game, "Emil, Vastlands Roamer", "{2}{G}");
        foreach (var land in new[] { "Forest", "Forest", "Island", "Mutavault" }) game.Emit(new Tapped(Put(game, land)));
        Put(game, "Swamp", P1);
        var (friend, foe) = (Friend(game), Foe(game));
        Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{4}{G}{T}");
        var fractal = Tokens(game).Single().Id;
        Assert.Equal(("3/3 Blue Green Creature Fractal", 3), (Looks(game, fractal), Counters(game, fractal)));
        Assert.Equal("TFFF", string.Concat(new[] { fractal, friend, foe, it }.Select(x => Has(game, x, "Trample") ? 'T' : 'F')));
    }

    [Theory]
    [InlineData(0, "{7}{G}{T}")]
    [InlineData(2, "{3}{G}{T}")]
    [InlineData(9, "{G}{T}")]
    public void Baru_pays_less_for_a_bigger_Wurm(int power, string cost)
    {
        var game = Start();
        var it = Play(game, "Baru, Wurmspeaker", "{2}{G}{G}");
        if (power > 0) Assert.Equal($"{power + 2}/5", PT(game, Friend(game, power, 3, "Wurm")));
        Friend(game, 5, 5);
        Foe(game, 6, 6, "Wurm");
        Pay(game, it, cost);
        var wurm = Tokens(game).Single().Id;
        Assert.Equal(("6/6 Green Creature Wurm", true, false), (Looks(game, wurm), Has(game, wurm, "Trample"), Has(game, it, "Trample")));
    }

    [Fact]
    public void Berta_grows_with_costlier_spells_and_makes_mana_of_it()
    {
        var game = Start(new Do(number: 3));
        var it = Play(game, "Berta, Wise Extrapolator", "{2}{G}{U}");
        ObjectId Spell(string cost)
        {
            var card = Held(game, Thing("Spell", cost, "Artifact"));
            Pool(game, cost);
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
            return card;
        }
        Spell("{1}");
        Assert.Equal((0, 0), (Counters(game, it), game.P0().Pool.Total));
        Spell("{2}");
        Assert.Equal((1, 1), (Counters(game, it), game.P0().Pool.Total));
        Spell("{2}");
        Assert.Equal((1, 0), (Counters(game, it), game.P0().Pool.Total));
        Count(game, it, "+1/+1", 2);
        Assert.Equal((1, 0), (game.P0().Pool.Total, game.P0().Pool.Colorless));
        Pay(game, it, "{3}{T}", "fractal", x: true);
        Assert.Equal(("3/3 Blue Green Creature Fractal", 3), (Looks(game, Tokens(game).Single().Id), Counters(game, Tokens(game).Single().Id)));
    }

    [Theory]
    [InlineData("Homunculus", 0, Zone.Battlefield)]
    [InlineData("Friend", 1, Zone.Graveyard)]
    public void Stitchers_Apprentice_makes_one_and_gives_one(string gives, int tokens, Zone zone)
    {
        var game = Start(new Do(gives));
        var it = Play(game, "Stitcher's Apprentice", "{1}{U}");
        var friend = Friend(game);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((tokens, zone, Zone.Battlefield), (Tokens(game).Count, In(game, friend), In(game, it)));
        Assert.Equal(1, game.Log.OfType<ObjectCreated>().Count(x => x.Object.IsToken));
        Assert.All(Tokens(game), x => Assert.Equal("2/2 Blue Creature Homunculus", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData("Relic", 1, 20, 16, Zone.Graveyard)]
    [InlineData("Relic", 0, 16, 20, Zone.Graveyard)]
    [InlineData("Darksteel Colossus", 1, 20, 9, Zone.Battlefield)]
    public void Viashino_Heretic_burns_the_owner_of_an_artifact(string name, int whose, int mine, int theirs, Zone zone)
    {
        var game = Start(new Do(name));
        var it = Play(game, "Viashino Heretic", "{2}{R}");
        var relic = Put(game, name == "Relic" ? Thing("Relic", "{4}", "Artifact") : Named(name), new PlayerId(whose));
        Pay(game, it, "{1}{R}{T}");
        Assert.Equal((zone, mine, theirs), (In(game, relic), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{1}", Zone.Battlefield)]
    [InlineData("{2}", Zone.Graveyard)]
    public void Goblin_Tinkerer_suffers_for_what_it_breaks(string cost, Zone zone)
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Goblin Tinkerer", "{1}{R}");
        var relic = Put(game, Thing("Relic", cost, "Artifact"), P1);
        Pay(game, it, "{R}{T}");
        Assert.Equal((Zone.Graveyard, zone, zone == Zone.Battlefield ? 1 : 0), (In(game, relic), In(game, it), Damage(game, it)));
    }

    [Fact]
    public void Tahngarth_trades_blows()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Tahngarth, Talruum Hero", "{3}{R}{R}");
        var foe = Foe(game, 3, 9);
        Pay(game, it, "{1}{R}{T}");
        Assert.Equal((4, 3, true), (Damage(game, foe), Damage(game, it), Has(game, it, "Vigilance")));
    }

    [Fact]
    public void Abyssal_Hunter_taps_and_strikes_with_its_power()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Abyssal Hunter", "{3}{B}");
        Count(game, it, "+1/+1", 2);
        var foe = Foe(game, 2, 9);
        Pay(game, it, "{B}{T}");
        Assert.Equal((3, true, 0), (Damage(game, foe), Tapped(game, foe), Damage(game, it)));
    }

    [Fact]
    public void Rin_and_Seri_count_dogs_and_cats()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Rin and Seri, Inseparable", "{1}{R}{G}{W}");
        Assert.Empty(Tokens(game));
        Cast(game, Creature("Dog", type: "Dog"));
        Assert.Equal("1/1 Green Creature Cat", Looks(game, Tokens(game).Single().Id));
        Cast(game, Creature("Hound", type: "Dog"));
        Cast(game, Creature("Cat", type: "Cat"));
        Assert.Equal("1/1 White Creature Dog", Looks(game, Tokens(game)[^1].Id));
        Foe(game, type: "Dog");
        Foe(game, type: "Cat");
        Pay(game, it, "{R}{G}{W}{T}");
        Assert.Equal((16, 24), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Bullwhip_drives_a_creature_to_attack(bool used, int life)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bullwhip", "{4}");
        var foe = Foe(game, 3, 3);
        Foe(game, name: "Idle");
        Turn(game, P1, Step.Upkeep);
        if (used) Pay(game, it, "{2}{T}");
        Fight(game, []);
        Assert.Equal((life, used ? 1 : 0), (Life(game), Damage(game, foe)));
    }

    [Fact]
    public void Stun_Sniper_wounds_and_taps()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Stun Sniper", "{R}{W}");
        var foe = Foe(game);
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, true), (Damage(game, foe), Tapped(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Arbalest_Elite_shoots_into_combat_and_rests_a_turn(bool attacking)
    {
        var game = Start(new Do("Home|Foe"));
        var it = Play(game, "Arbalest Elite", "{2}{W}{W}");
        var (friend, foe) = (Friend(game), Foe(game, 2, 9));
        Foe(game, name: "Home");
        if (attacking) Turn(game, P1);
        Assert.False(Offered(game, it, "{2}{W}"));
        if (attacking) Raid(game, foe);
        else foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [friend], (foe, friend));
        Pay(game, it, "{2}{W}{T}");
        Assert.Equal(3, Damage(game, foe));
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, it));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Atreus_draws_for_experience(int experience)
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Atreus, Impulsive Son", "{1}{U}{R}");
        if (experience > 0) game.Emit(new PlayerCountersChanged(P0, "experience", experience));
        var junk = Held(game, Creature("Junk"));
        Pay(game, it, "{3}{T}");
        Assert.Equal((experience, Zone.Graveyard, 18, 20, true), (Hand(game), In(game, junk), Life(game, P1), Life(game), Has(game, it, "Reach")));
    }

    [Fact]
    public void Nin_pays_pain_with_cards()
    {
        var game = Start(new Do("Foe", number: 3));
        var it = Play(game, "Nin, the Pain Artist", "{U}{R}");
        var foe = Foe(game, 5, 5);
        Pay(game, it, "{3}{U}{R}{T}", x: true);
        Assert.Equal((3, 3, 0), (Damage(game, foe), Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Mystifying_Maze_loses_an_attacker_until_the_end_step()
    {
        var game = Start(new Do("Home|Foe"));
        var it = PlayLand(game, "Mystifying Maze");
        Assert.Equal("C", TapsFor(game, it));
        game.Untap(it);
        var (friend, foe) = (Friend(game), Foe(game));
        Foe(game, name: "Home");
        Raid(game, friend);
        Assert.False(Offered(game, it, "{4}"));
        Turn(game, P1);
        Raid(game, foe);
        Pay(game, it, "{4}{T}");
        Assert.Equal(Zone.Exile, In(game, foe));
        game.MoveToZone(it, Zone.Graveyard);
        Combat(game, Step.End, []);
        Assert.Equal((Zone.Battlefield, true, P1), (In(game, foe), Tapped(game, foe), Whose(game, foe)));
    }

    [Theory]
    [InlineData("Dragon Mask", "{3}", "{3}{T}", "4/4", Zone.Hand)]
    [InlineData("Celestial Sword", "{6}", "{3}{T}", "5/5", Zone.Graveyard)]
    [InlineData("Puffer Extract", "{5}", "{4}{T}", "6/6", Zone.Graveyard)]
    public void A_creature_grows_and_is_gone_at_the_end_step(string name, string cost, string use, string size, Zone zone)
    {
        var game = Start(new Do("Foe|Friend"));
        var it = Play(game, name, cost);
        var (friend, foe) = (Friend(game), Foe(game));
        Pay(game, it, use, x: name == "Puffer Extract");
        Assert.Equal((size, "2/2", Zone.Battlefield), (PT(game, friend), PT(game, foe), In(game, friend)));
        Begin(game, Step.End);
        Assert.Equal((zone, Zone.Battlefield), (In(game, friend), In(game, foe)));
    }

    [Theory]
    [InlineData("Celestial Sword", Zone.Graveyard)]
    [InlineData("Puffer Extract", Zone.Battlefield)]
    public void Only_a_sacrifice_ends_the_indestructible(string name, Zone zone)
    {
        var game = Start(new Do("Darksteel Myr"));
        var it = Put(game, name);
        var myr = Put(game, "Darksteel Myr");
        Pay(game, it, "{3}{T}", x: true);
        Begin(game, Step.End);
        Assert.Equal(zone, In(game, myr));
    }

    [Fact]
    public void Thawing_Glaciers_fetch_a_land_and_come_home_in_the_cleanup()
    {
        var game = Start(new Do("Mutavault|Forest"));
        Top(game, "Mutavault");
        var it = PlayLand(game, "Thawing Glaciers");
        Assert.True(Tapped(game, it));
        game.Untap(it);
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, 40, true, true), (On(game, "Forest"), Library(game), Tapped(game, game.Find("Forest", Zone.Battlefield).Id), Shuffled(game)));
        Combat(game, Step.End, []);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Combat(game, Step.Cleanup, []);
        Assert.Equal((Zone.Hand, 1), (In(game, it), On(game, "Forest")));
    }

    [Fact]
    public void Zirilan_borrows_a_Dragon_from_the_library()
    {
        var game = Start(new Do("Bear|Dragon"));
        var it = Play(game, "Zirilan of the Claw", "{3}{R}{R}");
        ObjectId[] cards = [Top(game, Creature("Dragon", 5, 5, "Dragon")), Top(game, Creature("Bear"))];
        Pay(game, it, "{1}{R}{R}{T}");
        Assert.Equal(("Battlefield,Library", true, true), (Zones(game, cards), Has(game, cards[0], "Haste"), Shuffled(game)));
        Fight(game, [cards[0]]);
        Assert.Equal(15, Life(game, P1));
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, cards[0]), In(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, Zone.Graveyard)]
    [InlineData(false, Zone.Hand, Zone.Hand)]
    public void Incandescent_Soulstoke_kindles_an_Elemental_for_a_turn(bool yes, Zone zone, Zone after)
    {
        var game = Start(new Do("Bear|Flame", yes: yes, few: !yes));
        var it = Play(game, "Incandescent Soulstoke", "{2}{R}");
        ObjectId[] cards = [Held(game, Creature("Flame", type: "Elemental")), Held(game, Creature("Bear"))];
        Pay(game, it, "{1}{R}{T}");
        Assert.Equal((zone, Zone.Hand, "2/2"), (In(game, cards[0]), In(game, cards[1]), PT(game, it)));
        if (yes) Assert.Equal(("3/3", true), (PT(game, cards[0]), Has(game, cards[0], "Haste")));
        Begin(game, Step.End);
        Assert.Equal(after, In(game, cards[0]));
    }

    [Fact]
    public void Rag_Man_robs_a_creature_card_in_your_turn()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Rag Man", "{2}{B}{B}");
        ObjectId[] cards = [Held(game, Thing("Relic", "{1}", "Artifact"), P1), Held(game, Creature("Bear"), P1), Held(game, Named("Plains"), P1)];
        Turn(game, P1);
        Assert.False(Offered(game, it, "{B}{B}{B}"));
        Turn(game, P0);
        Pay(game, it, "{B}{B}{B}{T}");
        Assert.Equal(("Hand,Graveyard,Hand", true), (Zones(game, cards), game.State.Object(cards[0]).IsKnownTo(P0)));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Ring_of_Renewal_discards_before_it_draws(int held, int buried)
    {
        var game = Start();
        var it = Play(game, "Ring of Renewal", "{5}");
        for (var i = 0; i < held; i++) Held(game, Creature("Card"));
        Pay(game, it, "{5}{T}");
        Assert.Equal((2, buried, buried), (Hand(game), game.P0().Graveyard.Count, game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Card")));
    }

    [Fact]
    public void Geier_Reach_Sanitarium_has_everyone_trade_a_card()
    {
        var game = Start(new Do("Junk"), new Do("Waste"));
        var it = PlayLand(game, "Geier Reach Sanitarium");
        Assert.Equal("C", TapsFor(game, it));
        game.Untap(it);
        ObjectId[] cards = [Held(game, Creature("Junk")), Held(game, Creature("Waste"), P1)];
        Pay(game, it, "{2}{T}");
        Assert.Equal(("Graveyard,Graveyard", 1, 1), (Zones(game, cards), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Kill_Switch_holds_other_artifacts_down_until_it_wakes()
    {
        var game = Start();
        var it = Play(game, "Kill Switch", "{3}");
        var relic = Thing("Relic", "{1}", "Artifact");
        var (mine, theirs, foe) = (Put(game, relic, P0), Put(game, relic, P1), Foe(game));
        Pay(game, it, "{2}{T}");
        Assert.Equal((true, true, false), (Tapped(game, mine), Tapped(game, theirs), Tapped(game, foe)));
        var late = Put(game, relic, P1);
        game.Emit(new Tapped(late));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, false), (Tapped(game, theirs), Tapped(game, late)));
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, true), (Tapped(game, it), Tapped(game, mine)));
        game.Emit(new Tapped(it));
        Settle(game);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, theirs));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Entrancing_Lyre_holds_a_creature_while_it_plays(bool stays)
    {
        var game = Start(new Do("Big|Foe", yes: !stays, number: 3));
        var it = Play(game, "Entrancing Lyre", "{3}");
        var (foe, big) = (Foe(game, 3, 3), Foe(game, 4, 4, name: "Big"));
        Pay(game, it, "{3}{T}", x: true);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, big)));
        Count(game, foe, "+1/+1", 3);
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        Turn(game, P0, Step.Untap);
        Assert.Equal(stays, Tapped(game, it));
        Turn(game, P1, Step.Untap);
        Assert.Equal(stays, Tapped(game, foe));
    }

    [Fact]
    public void Samite_Alchemist_shields_a_creature_and_lays_it_down()
    {
        var game = Start(new Do("Foe|Friend"));
        var it = Play(game, "Samite Alchemist", "{3}{W}");
        var (friend, foe) = (Friend(game, 2, 9), Foe(game));
        Pay(game, it, "{W}{W}{T}");
        Assert.True(Tapped(game, friend));
        Hit(game, foe, friend, 3);
        Hit(game, foe, friend, 3);
        Hit(game, foe, P0, 1);
        Assert.Equal((2, 19), (Damage(game, friend), Life(game)));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, false), (Tapped(game, friend), Tapped(game, it)));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, friend));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gwafa_Hazid_buys_a_creature_off(bool stays)
    {
        var game = Start(new Do("Friend|Foe"));
        var it = Play(game, "Gwafa Hazid, Profiteer", "{1}{W}{U}");
        var (friend, foe) = (Friend(game), Foe(game));
        Pay(game, it, "{W}{U}{T}");
        Assert.Equal((1, 1, 0), (Counters(game, foe, "bribery"), Hand(game, P1), Hand(game)));
        if (!stays) game.MoveToZone(it, Zone.Hand);
        Fight(game, [friend], (foe, friend));
        Assert.Equal(stays ? 18 : 20, Life(game, P1));
        if (!stays) return;
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Silent_Gravestone_guards_graveyards_and_then_empties_them()
    {
        var game = Start(null, new Do("Dead"));
        var dead = Dead(game, Creature("Dead"), P1);
        var rise = Held(game, Named("Raise Dead"), P1);
        game.Emit(new TurnBegan(game.State.Turn, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.True(CanCast(game, rise, P1));
        Turn(game, P0);
        var it = Play(game, "Silent Gravestone", "{1}");
        Turn(game, P1);
        Assert.False(CanCast(game, rise, P1));
        Turn(game, P0);
        var mine = Dead(game, Creature("Mine"));
        Pay(game, it, "{4}{T}");
        Assert.Equal(("Exile,Exile,Exile", 1), (Zones(game, it, dead, mine), Hand(game)));
    }

    [Theory]
    [InlineData(0, "{5}{T}")]
    [InlineData(2, "{3}{T}")]
    public void Mirror_of_Galadriel_is_clearer_with_legends(int legends, string cost)
    {
        var game = Start();
        var it = Play(game, "Mirror of Galadriel", "{2}");
        for (var i = 0; i < legends; i++) Put(game, Creature("Hero" + i) with { Supertypes = ["Legendary"] }, P0);
        Put(game, Creature("Villain") with { Supertypes = ["Legendary"] }, P1);
        Friend(game);
        Pay(game, it, cost);
        Assert.Equal((1, 1), (game.Log.OfType<Scryed>().Sum(x => x.Top.Count + x.Bottom.Count), Hand(game)));
    }

    [Theory]
    [InlineData("Swamp", false)]
    [InlineData("Forest", true)]
    public void Castle_Locthwain_gives_a_card_for_blood(string land, bool tapped)
    {
        var game = Start();
        game.Emit(new Tapped(Put(game, land)));
        var it = PlayLand(game, "Castle Locthwain");
        Assert.Equal((tapped, "B"), (Tapped(game, it), TapsFor(game, it)));
        game.Untap(it);
        for (var i = 0; i < 2; i++) Held(game, Bear);
        Pay(game, it, "{1}{B}{B}{T}");
        Assert.Equal((3, 17), (Hand(game), Life(game)));
    }

    [Fact]
    public void Bone_Mask_takes_cards_for_the_damage()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bone Mask", "{4}");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Pay(game, it, "{2}{T}");
        Hit(game, other, P0, 1);
        Assert.Equal((19, 40), (Life(game), Library(game)));
        Hit(game, foe, P0, 3);
        Assert.Equal((19, 37, 3), (Life(game), Library(game), game.State.InZone(Zone.Exile).Count()));
        Hit(game, foe, P0, 3);
        Assert.Equal((16, 37), (Life(game), Library(game)));
    }

    [Theory]
    [InlineData("Plains", false)]
    [InlineData("Island", false)]
    [InlineData("Mountain", true)]
    public void Cori_Mountain_Monastery_lends_its_top_card_until_your_next_turn_ends(string land, bool tapped)
    {
        var game = Start();
        game.Emit(new Tapped(Put(game, land)));
        var it = PlayLand(game, "Cori Mountain Monastery");
        Assert.Equal((tapped, "R"), (Tapped(game, it), TapsFor(game, it)));
        game.Untap(it);
        var card = Top(game, Creature("Card"));
        Pay(game, it, "{3}{R}{T}");
        Assert.Equal((Zone.Exile, true), (In(game, card), CanCast(game, card)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(CanCast(game, card));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Endoskeleton_moves_from_one_creature_to_the_next()
    {
        var game = Start(new Do("One", yes: true));
        var it = Put(game, "Endoskeleton");
        var (one, two) = (Friend(game, name: "One"), Friend(game, name: "Two"));
        Pay(game, it, "{2}{T}");
        Turn(game, P0, Step.Untap, Step.Main1);
        game.MoveToZone(one, Zone.Battlefield);
        Assert.Equal("2/2 2/2", Sizes(game, one, two));
        game.Emit(new Tapped(it));
        Settle(game);
        Assert.Equal("2/2 2/2", Sizes(game, one, two));
    }

    [Theory]
    [InlineData("Bravado", "4/4")]
    [InlineData("Vampirism", "4/4")]
    [InlineData("Conclave's Blessing", "2/6")]
    [InlineData("Ancestral Mask", "4/4")]
    public void An_aura_counts_others_than_the_creature_it_is_on(string aura, string size)
    {
        var game = Start(new Do("Friend"));
        var friend = Friend(game);
        for (var i = 0; i < 2; i++) Friend(game, name: "Other");
        Foe(game);
        Put(game, Thing("Shrine", "{1}", "Enchantment"), P1);
        Cast(game, aura);
        Assert.Equal(size, PT(game, friend));
    }

    [Fact]
    public void Sliver_Legion_gives_for_each_other_Sliver()
    {
        var game = Start();
        var one = Friend(game, type: "Sliver");
        var it = Put(game, "Sliver Legion");
        var foe = Foe(game, type: "Sliver");
        Assert.Equal("4/4 9/9 4/4 2/2", Sizes(game, one, it, foe, Friend(game)));
    }

    [Fact]
    public void Shared_Animosity_counts_the_others_that_attack()
    {
        var game = Start();
        Put(game, "Shared Animosity");
        ObjectId[] all = [Friend(game), Friend(game), Friend(game, type: "Elf")];
        Friend(game);
        Raid(game, all);
        Assert.Equal("3/2 3/2 2/2", Sizes(game, all));
    }

    [Fact]
    public void Hit_gives_each_attacker_one_for_each_other()
    {
        var game = Start(new Do("P1"));
        ObjectId[] all = [Friend(game), Friend(game), Friend(game)];
        Raid(game, all);
        var run = Held(game, Named("Hit // Run"));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == run && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        Assert.Equal("4/2 4/2 4/2", Sizes(game, all));
    }

    [Theory]
    [InlineData("Bogbrew Witch", "Festering Newt", Zone.Battlefield)]
    [InlineData("Bogbrew Witch", "Bubbling Cauldron", Zone.Battlefield)]
    [InlineData("Renowned Weaponsmith", "Heart-Piercer Bow", Zone.Hand)]
    [InlineData("Renowned Weaponsmith", "Vial of Dragonfire", Zone.Hand)]
    public void Either_of_two_named_cards_is_found(string name, string finds, Zone zone)
    {
        var game = Start(new Do(finds));
        var it = Put(game, name);
        var card = Top(game, finds);
        Use(game, it, "search your library");
        Assert.Equal((zone, zone == Zone.Battlefield), (In(game, card), Tapped(game, card)));
    }

    [Fact]
    public void Calix_copies_an_Aura_onto_a_creature()
    {
        var game = Start(new Do("Holy Strength|Other|Friend"));
        var it = Put(game, "Calix, Guided by Fate");
        var (friend, other) = (Friend(game), Friend(game, name: "Other"));
        var aura = Put(game, "Holy Strength", P0, Zone.Hand);
        game.MoveToZone(aura, Zone.Battlefield, P0, attachTo: friend);
        Settle(game);
        var before = PT(game, other);
        Hit(game, it, P1, 2);
        var token = Tokens(game).Single();
        Assert.Equal(("Holy Strength", (ObjectId?)other), (token.Card.Name, token.AttachedTo));
        Assert.NotEqual(before, PT(game, other));
    }

    [Fact]
    public void Gleam_of_Authority_counts_counters_on_the_others()
    {
        var game = Start(new Do("Friend"));
        var (friend, other) = (Friend(game), Friend(game, name: "Other"));
        Count(game, friend, "+1/+1", 1);
        Count(game, other, "+1/+1", 2);
        Cast(game, "Gleam of Authority");
        Assert.Equal("5/5", PT(game, friend));
    }

    [Fact]
    public void Predators_Gambit_wants_the_creature_alone()
    {
        var game = Start(new Do("Friend"));
        var friend = Friend(game);
        Cast(game, "Predator's Gambit");
        Assert.True(Has(game, friend, "Intimidate"));
        Friend(game, name: "Other");
        Assert.False(Has(game, friend, "Intimidate"));
    }

    [Fact]
    public void Favorable_Destiny_wants_a_second_creature()
    {
        var game = Start(new Do("Friend"));
        var friend = Friend(game);
        Cast(game, "Favorable Destiny");
        Assert.False(Has(game, friend, "Shroud"));
        Friend(game, name: "Other");
        Assert.True(Has(game, friend, "Shroud"));
    }

    [Fact]
    public void Necrosynthesis_grows_on_another_creatures_death()
    {
        var game = Start(new Do("Friend"));
        var (friend, other) = (Friend(game), Friend(game, name: "Other"));
        Cast(game, "Necrosynthesis");
        game.MoveToZone(other, Zone.Graveyard);
        Settle(game);
        Assert.Equal("3/3", PT(game, friend));
    }

    [Fact]
    public void Martial_Impetus_leaves_out_the_creature_it_is_on()
    {
        var game = Start(new Do("Friend"));
        ObjectId[] all = [Friend(game), Friend(game, name: "Other")];
        Cast(game, "Martial Impetus");
        Raid(game, all);
        Assert.Equal("3/3 3/3", Sizes(game, all));
    }

    [Fact]
    public void Farrels_Mantle_strikes_another_creature()
    {
        var asked = new Do("Friend|Foe", yes: true);
        var game = Start(asked);
        var (friend, foe) = (Friend(game), Foe(game));
        Cast(game, "Farrel's Mantle");
        Raid(game, friend);
        Combat(game, Step.DeclareBlockers, [friend]);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, friend), In(game, foe)));
    }
}
