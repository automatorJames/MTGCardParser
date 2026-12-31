using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of the cards of parcel 064: "for each" amounts, changes of control, and life gained for this and that.</summary>
public sealed class Parcel064Tests : CardPlay
{
    static int Pool(Game game, Color color, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Of(color);

    static int Energy(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Energy;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static ObjectId Play(Game game, string land)
    {
        var id = Put(game, land, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == id), P0);
        Settle(game);
        return id;
    }

    /// <summary>Casts a creature and has it ready to attack.</summary>
    static ObjectId Ready(Game game, string card)
    {
        var id = Cast(game, card);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static ObjectId CastOtherwise(Game game, ObjectId card)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative != -1), P0);
        Settle(game);
        return card;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static void Move(Game game, ObjectId id, Zone zone)
    {
        game.MoveToZone(id, zone);
        Settle(game);
    }

    static void Loses(Game game, PlayerId player, int life)
    {
        game.ChangeLife(player, -life, "test");
        Settle(game);
    }

    static void Together(Game game, params ObjectId[] dying)
    {
        game.DestroyTogether(dying);
        Settle(game);
    }

    static void Hold(Game game, int cards, PlayerId? who = null)
    {
        for (var i = 0; i < cards; i++) Put(game, Bear, who ?? P0, Zone.Hand);
    }

    static void Bury(Game game, int cards, PlayerId? who = null)
    {
        for (var i = 0; i < cards; i++) Put(game, Bear, who ?? P0, Zone.Graveyard);
    }

    static int Discards(Game game, PlayerId who) => game.State.Player(who).Graveyard.Count;

    [Theory]
    [InlineData(0, Step.Main1, 3)]
    [InlineData(0, Step.Main2, 0)]
    [InlineData(1, Step.Main1, 0)]
    public void Altar_of_Shadows_makes_black_mana_in_your_first_main_phase_only(int whose, Step step, int black)
    {
        var game = Start();
        var altar = Put(game, "Altar of Shadows");
        Count(game, altar, "charge", 3);
        Next(game, new PlayerId(whose), Step.Upkeep);
        if (step == Step.Main2) Begin(game, Step.Main1, new PlayerId(whose));
        var before = Pool(game, Color.Black);
        Begin(game, step, new PlayerId(whose));
        Assert.Equal(black, Pool(game, Color.Black) - before);
    }

    [Theory]
    [InlineData("Llanowar Elves", Zone.Graveyard)]
    [InlineData("Darksteel Myr", Zone.Battlefield)]
    public void Altar_of_Shadows_gets_its_counter_even_if_nothing_is_destroyed(string victim, Zone zone)
    {
        var game = Start();
        var foe = Put(game, victim, P1);
        var altar = Cast(game, "Altar of Shadows");
        Use(game, altar, "destroy");
        Assert.Equal((zone, 1, true), (In(game, foe), Counters(game, altar, "charge"), game.State.Object(altar).Tapped));
    }

    [Theory]
    [InlineData(Zone.Graveyard, 2)]
    [InlineData(Zone.Exile, 0)]
    public void Eumidian_Hatchery_hatches_an_insect_for_each_counter_when_it_dies(Zone to, int insects)
    {
        var game = Start();
        var land = Play(game, "Eumidian Hatchery");
        for (var i = 0; i < 2; i++)
        {
            Use(game, land, "add {b}");
            game.Untap(land);
        }
        Assert.Equal((18, 2, 10), (Life(game), Counters(game, land, "hatchling"), Pool(game, Color.Black)));
        Move(game, land, to);
        Assert.Equal(insects, Tokens(game).Count(x => PT(game, x.Id) == "1/1" && Has(game, x.Id, "Flying") && Now(game, x.Id).Subtypes.Contains("Insect") && Now(game, x.Id).Colors.Contains(Color.Black)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Private_Research_draws_for_each_page_when_the_creature_dies(bool yes, int drawn)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Put(game, Creature("Foe"), P1);
        var aura = Cast(game, "Private Research");
        Assert.Equal(foe, game.State.Object(aura).AttachedTo);
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Upkeep);
        Dies(game, foe);
        Assert.Equal((drawn, 0, Zone.Graveyard), (Hand(game), Hand(game, P1), In(game, aura)));
    }

    [Fact]
    public void Bloodtracker_draws_for_its_counters_however_it_leaves()
    {
        var game = Start();
        var tracker = Cast(game, "Bloodtracker");
        Use(game, tracker, "pay 2 life");
        Use(game, tracker, "pay 2 life");
        Assert.Equal((16, "4/4", true), (Life(game), PT(game, tracker), Has(game, tracker, "Flying")));
        Move(game, tracker, Zone.Exile);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Walking_Archive_has_each_player_draw_in_their_own_upkeep()
    {
        var game = Start();
        var archive = Cast(game, "Walking Archive");
        Assert.Equal((1, true), (Counters(game, archive), Has(game, archive, "Defender")));
        Use(game, archive, "+1/+1 counter");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((0, 2), (Hand(game), Hand(game, P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal((2, 2), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(2, false, 2)]
    [InlineData(1, false, 1)]
    [InlineData(2, true, 0)]
    [InlineData(5, false, 3)]
    public void Quarantine_Field_exiles_one_for_each_counter_until_it_leaves(int x, bool few, int exiled)
    {
        var game = Start(new Do(number: x, few: few));
        ObjectId[] theirs = [Put(game, Creature("A"), P1), Put(game, Thing("B", "{2}", "Artifact"), P1), Put(game, Thing("C", "{2}", "Enchantment"), P1)];
        ObjectId[] safe = [Put(game, "Plains", P1), Put(game, Bear, P0)];
        var field = Cast(game, "Quarantine Field");
        Assert.Equal((x, exiled), (Counters(game, field, "isolation"), theirs.Count(id => In(game, id) == Zone.Exile)));
        Assert.Equal("Battlefield,Battlefield", Zones(game, safe));
        Move(game, field, Zone.Hand);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, theirs));
        Assert.All(theirs, id => Assert.Equal(P1, Whose(game, id)));
    }

    [Theory]
    [InlineData("Soulstinger|Foe", true, "3/3")]
    [InlineData("Soulstinger|Foe", false, "5/5")]
    [InlineData("Friend|Foe", true, "5/5")]
    public void Soulstinger_hands_on_the_counters_it_died_with(string wants, bool yes, string foes)
    {
        var game = Start(new Do(wants, yes: yes));
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        var friend = Put(game, Creature("Friend", 5, 5), P0);
        var stinger = Cast(game, "Soulstinger");
        Assert.Equal(wants.StartsWith("Friend") ? "4/5" : "2/3", PT(game, stinger));
        Dies(game, stinger);
        Assert.Equal((foes, wants.StartsWith("Friend") ? "3/3" : "5/5"), (PT(game, foe), PT(game, friend)));
    }

    [Theory]
    [InlineData(0, "5/5")]
    [InlineData(4, "1/1")]
    public void Grief_Tyrant_hands_on_every_counter(int more, string left)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        var tyrant = Cast(game, "Grief Tyrant");
        Assert.Equal("4/4", PT(game, tyrant));
        if (more > 0) Count(game, tyrant, "-1/-1", more); else Dies(game, tyrant);
        Assert.Equal((Zone.Graveyard, left), (In(game, tyrant), PT(game, foe)));
    }

    [Fact]
    public void Smokestack_costs_each_player_a_permanent_for_each_soot_in_their_own_upkeep()
    {
        var game = Start(second: new Do("Junk"));
        var stack = Cast(game, "Smokestack");
        Count(game, stack, "soot", 2);
        var bear = Put(game, Bear, P0);
        ObjectId[] theirs = [Put(game, "Plains", P1), Put(game, Creature("Junk"), P1), Put(game, Creature("Junk"), P1)];
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("Battlefield,Graveyard,Graveyard", 2), (Zones(game, theirs), Counters(game, stack, "soot")));
        Assert.Equal("Battlefield,Battlefield", Zones(game, stack, bear));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Smokestack_may_get_soot_in_your_upkeep(bool yes, int soot)
    {
        var game = Start(new Do("Junk", yes: yes));
        var stack = Put(game, "Smokestack");
        Count(game, stack, "soot", 1);
        for (var i = 0; i < 3; i++) Put(game, Creature("Junk"), P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(soot, Counters(game, stack, "soot"));
        Assert.InRange(On(game, "Junk"), yes ? 1 : 2, 2);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    public void Voice_of_Many_draws_if_the_opponent_has_fewer_creatures_itself_counted(int theirs, int drawn)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1);
        Put(game, "Plains", P1);
        Cast(game, "Voice of Many");
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("hit", 0, 1)]
    [InlineData("hit twice", 0, 1)]
    [InlineData("life lost", 0, 0)]
    [InlineData("hit me", 0, 0)]
    [InlineData("hit", 1, 0)]
    public void Furious_Spinesplitter_grows_for_an_opponent_dealt_damage(string what, int whose, int counters)
    {
        var game = Start();
        var ogre = Cast(game, "Furious Spinesplitter");
        var bear = Put(game, Bear, P0);
        if (whose == 1) Next(game, P1);
        if (what == "life lost") Loses(game, P1, 3); else Hit(game, bear, what == "hit me" ? P0 : P1, 1, false);
        if (what == "hit twice") Hit(game, bear, P1, 1);
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal((counters, true), (Counters(game, ogre), Has(game, ogre, "Trample")));
    }

    [Fact]
    public void Bladewing_raises_a_knight_for_each_creature_card_in_your_graveyard()
    {
        var game = Start();
        Bury(game, 2);
        Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        Bury(game, 3, P1);
        var dragon = Cast(game, "Bladewing, Deathless Tyrant");
        Fight(game, [dragon]);
        Assert.Equal((14, 2), (Life(game, P1), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal(("2/2", true, true, true), (PT(game, x.Id), Has(game, x.Id, "Menace"), Now(game, x.Id).Subtypes.Contains("Knight") && Now(game, x.Id).Subtypes.Contains("Zombie"), Now(game, x.Id).Colors.Contains(Color.Black))));
    }

    [Theory]
    [InlineData("Jace Beleren", true, 1)]
    [InlineData("Llanowar Elves", true, 0)]
    [InlineData("Jace Beleren", false, 0)]
    public void Bladewing_counts_combat_damage_to_a_planeswalker_too(string hit, bool combat, int knights)
    {
        var game = Start();
        Bury(game, 1);
        var dragon = Put(game, "Bladewing, Deathless Tyrant");
        var target = Put(game, hit, P1);
        game.DealDamage(dragon, TargetRef.Of(target), 1, combat);
        Settle(game);
        Assert.Equal(knights, Tokens(game).Count);
    }

    [Fact]
    public void Murmuration_makes_a_storm_crow_for_each_spell_you_cast_this_turn()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Lightning Bolt");
        Cast(game, "Murmuration");
        Cast(game, "Lightning Bolt", P1);
        Begin(game, Step.End, P0);
        Assert.Equal(2, On(game, "Storm Crow"));
        Assert.All(Tokens(game), x => Assert.Equal(("2/3", true, true, true), (PT(game, x.Id), Has(game, x.Id, "Flying"), Has(game, x.Id, "Vigilance"), Now(game, x.Id).Colors.Contains(Color.Blue))));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(2, On(game, "Storm Crow"));
    }

    [Theory]
    [InlineData("Hero", 2)]
    [InlineData("Bear", 0)]
    public void She_Hulk_gives_a_blocked_hero_a_counter_for_each_blocker(string type, int counters)
    {
        var game = Start();
        var hulk = Ready(game, "She-Hulk, Wallbreaker");
        var other = Put(game, Creature("Other", 2, 2, type), P0);
        ObjectId[] foes = [Put(game, Creature("One"), P1), Put(game, Creature("Two"), P1)];
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [hulk, other], (foes[0], other), (foes[1], other));
        Assert.Equal((counters, 0, type == "Hero", true), (Counters(game, other), Counters(game, hulk), Has(game, other, "Trample"), Has(game, hulk, "Trample")));
    }

    [Fact]
    public void She_Hulk_herself_grows_when_blocked()
    {
        var game = Start();
        var hulk = Ready(game, "She-Hulk, Wallbreaker");
        var foe = Put(game, Creature("One"), P1);
        Fight(game, [hulk], (foe, hulk));
        Assert.Equal((1, 16), (Counters(game, hulk), Life(game, P1)));
    }

    [Fact]
    public void Wyleth_draws_for_each_aura_and_equipment_on_him()
    {
        var game = Start();
        var wyleth = Ready(game, "Wyleth, Soul of Steel");
        var bear = Put(game, Bear, P0);
        Wear(game, "Sylvok Lifestaff", wyleth);
        Wear(game, "Luminous Wake", wyleth, P1);
        Wear(game, "Sylvok Lifestaff", bear);
        Fight(game, [wyleth, bear]);
        Assert.Equal((2, 0, true), (Hand(game), Hand(game, P1), Has(game, wyleth, "Trample")));
    }

    [Fact]
    public void Ardent_Electromancer_adds_red_for_the_party_itself_a_wizard()
    {
        var game = Start();
        Put(game, Creature("Cleric", type: "Cleric"), P0);
        for (var i = 0; i < 2; i++) Put(game, Creature("Rogue", type: "Rogue"), P0);
        Put(game, Creature("Wizard", type: "Wizard"), P0);
        Put(game, Creature("Warrior", type: "Warrior"), P1);
        Cast(game, "Ardent Electromancer", each: 1);
        Assert.Equal(3, Pool(game, Color.Red));
    }

    [Theory]
    [InlineData("Warrior", 1)]
    [InlineData("Wizard", 2)]
    public void Emeria_Captain_gets_a_counter_for_each_of_the_party(string other, int counters)
    {
        var game = Start();
        Put(game, Creature("Other", type: other), P0);
        Put(game, Creature("Theirs", type: "Rogue"), P1);
        var captain = Cast(game, "Emeria Captain");
        Assert.Equal((counters, true, true), (Counters(game, captain), Has(game, captain, "Flying"), Has(game, captain, "Vigilance")));
    }

    [Theory]
    [InlineData("Ashen-Skin Zubera", false, 0, 4)]
    [InlineData("Ashen-Skin Zubera", true, 0, 1)]
    [InlineData("Floating-Dream Zubera", false, 1, 5)]
    [InlineData("Floating-Dream Zubera", true, 4, 5)]
    public void A_zubera_counts_all_zubera_that_died_this_turn(string name, bool twins, int mine, int theirs)
    {
        // Two that die together see each other: each triggers for two.
        var game = Start();
        Hold(game, 5, P1);
        var one = Cast(game, name);
        var other = twins ? Put(game, name) : Put(game, Bear, P0);
        Together(game, one, other);
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Ashen_Skin_Zubera_doesnt_count_last_turns_dead()
    {
        var game = Start();
        Hold(game, 5, P1);
        Dies(game, Put(game, "Floating-Dream Zubera", P1));
        Next(game, P1);
        Dies(game, Put(game, "Floating-Dream Zubera", P1));
        var held = Hand(game, P1);
        Dies(game, Put(game, "Ashen-Skin Zubera"));
        Assert.Equal(held - 2, Hand(game, P1));
    }

    [Theory]
    [InlineData("Khabál Ghoul", "+1/+1")]
    [InlineData("Scavenging Ghoul", "corpse")]
    public void A_ghoul_counts_the_creatures_that_died_at_each_end_step(string name, string kind)
    {
        var game = Start();
        Dies(game, Put(game, Bear, P1));
        var ghoul = Cast(game, name);
        Dies(game, Put(game, Bear, P0));
        Dies(game, Put(game, Thing("Rock", "{2}", "Artifact"), P0));
        game.Discard(P0, Put(game, Bear, P0, Zone.Hand));
        Begin(game, Step.End);
        Assert.Equal(2, Counters(game, ghoul, kind));
        Next(game, P1);
        Dies(game, Put(game, Bear, P1));
        Begin(game, Step.End, P1);
        Assert.Equal(3, Counters(game, ghoul, kind));
    }

    [Fact]
    public void Scavenging_Ghoul_regenerates_for_a_corpse()
    {
        var game = Start();
        var ghoul = Put(game, "Scavenging Ghoul");
        Assert.Empty(Abilities(game, ghoul));
        Count(game, ghoul, "corpse", 1);
        Use(game, ghoul, "regenerate");
        Together(game, ghoul);
        Assert.Equal((Zone.Battlefield, true, 0), (In(game, ghoul), game.State.Object(ghoul).Tapped, Counters(game, ghoul, "corpse")));
        Together(game, ghoul);
        Assert.Equal(Zone.Graveyard, In(game, ghoul));
    }

    [Fact]
    public void Asmira_counts_creatures_put_into_your_own_graveyard()
    {
        var game = Start();
        Dies(game, Put(game, Bear, P0));
        Dies(game, Put(game, Bear, P1));
        var asmira = Cast(game, "Asmira, Holy Avenger");
        var token = game.CreateCopyToken(Bear, P0);
        Dies(game, token);
        var borrowed = Put(game, Bear, P1);
        game.Emit(new ControlChanged(borrowed, P0));
        Dies(game, borrowed);
        game.Discard(P0, Put(game, Bear, P0, Zone.Hand));
        Begin(game, Step.End);
        Assert.Equal((2, true), (Counters(game, asmira), Has(game, asmira, "Flying")));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(2, Counters(game, asmira));
    }

    [Fact]
    public void The_Master_of_Lake_town_mills_whoever_loses_life()
    {
        var game = Start();
        var master = Ready(game, "The Master of Lake-town");
        Fight(game, [master]);
        Assert.Equal((17, 37, 40), (Life(game, P1), Library(game, P1), Library(game)));
        Loses(game, P0, 2);
        Assert.Equal((37, 38, true), (Library(game, P1), Library(game), Has(game, master, "Deathtouch")));
    }

    [Theory]
    [InlineData(6, 7, 2)]
    [InlineData(5, 7, 1)]
    [InlineData(5, 6, 0)]
    public void The_Master_of_Lake_town_draws_for_each_full_graveyard_his_own_card_counted(int mine, int theirs, int drawn)
    {
        var game = Start();
        Bury(game, mine);
        Bury(game, theirs, P1);
        Dies(game, Put(game, "The Master of Lake-town"));
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Neheb_turns_the_life_opponents_lost_into_red_mana()
    {
        var game = Start();
        var neheb = Ready(game, "Neheb, the Eternal");
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        Fight(game, [neheb], (foe, neheb));
        Assert.Equal(17, Life(game, P1));
        game.ChangeLife(P1, 8, "test");
        Loses(game, P1, 1);
        Loses(game, P0, 5);
        var red = Pool(game, Color.Red);
        Begin(game, Step.Main2);
        Assert.Equal(4, Pool(game, Color.Red) - red);
        Next(game, P1);
        Loses(game, P1, 2);
        red = Pool(game, Color.Red);
        Begin(game, Step.Main2, P1);
        Assert.Equal(red, Pool(game, Color.Red));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    public void April_O_Neil_draws_for_each_card_type_among_your_spells(int bolter, int drawn)
    {
        var game = Start(new Do("P1"), new Do("P1"));
        Cast(game, "Ornithopter");
        Cast(game, "April O'Neil, Hacktivist");
        Cast(game, "Lightning Bolt", new PlayerId(bolter));
        Begin(game, Step.End);
        Assert.Equal(drawn, Hand(game));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Ramos_gets_a_counter_for_each_color_of_your_spell_and_gives_ten_mana_once_a_turn()
    {
        var game = Start(new Do("P1"), new Do("P1"));
        var ramos = Cast(game, "Ramos, Dragon Engine");
        Cast(game, "Ornithopter");
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((0, true), (Counters(game, ramos), Has(game, ramos, "Flying")));
        Cast(game, "Lightning Helix");
        Assert.Equal(2, Counters(game, ramos));
        Count(game, ramos, "+1/+1", 8);
        var before = game.P0().Pool;
        Use(game, ramos, "remove five");
        Assert.Equal(5, Counters(game, ramos));
        Assert.All(Colors.All, x => Assert.Equal(before.Of(x) + 4 + 2, Pool(game, x)));
        Assert.Empty(Abilities(game, ramos));
    }

    [Fact]
    public void Agent_Frank_Horrigan_proliferates_twice_and_is_indestructible_once_he_attacked()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Count(game, bear, "+1/+1", 1);
        game.Emit(new PoisonChanged(P1, 1));
        var frank = Ready(game, "Agent Frank Horrigan");
        Assert.Equal((3, 3, false, true), (Counters(game, bear), game.P1().Poison, Has(game, frank, "Indestructible"), Has(game, frank, "Trample")));
        Fight(game, [frank]);
        Assert.Equal((5, 5, true), (Counters(game, bear), game.P1().Poison, Has(game, frank, "Indestructible")));
        Next(game, P1);
        Assert.False(Has(game, frank, "Indestructible"));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    public void Bloodhusk_Ritualist_takes_a_card_for_each_kick(int kicks, int left)
    {
        var game = Start(new Do(yes: kicks > 0));
        Hold(game, 3, P1);
        Cast(game, "Bloodhusk Ritualist", each: 1 + kicks);
        Assert.Equal(left, Hand(game, P1));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Jace Beleren")]
    public void Dragonlord_Silumgar_holds_what_he_took_while_you_control_him(string wanted)
    {
        var game = Start(new Do(wanted));
        var taken = wanted == "Foe" ? Put(game, Creature("Foe"), P1) : Put(game, wanted, P1);
        var silumgar = Cast(game, "Dragonlord Silumgar");
        Assert.Equal((P0, true, true), (Whose(game, taken), Has(game, silumgar, "Flying"), Has(game, silumgar, "Deathtouch")));
        Next(game, P1);
        Assert.Equal(P0, Whose(game, taken));
        game.Emit(new ControlChanged(silumgar, P1));
        Settle(game);
        Assert.Equal(P1, Whose(game, taken));
        game.Emit(new ControlChanged(silumgar, P0));
        Settle(game);
        Assert.Equal(P1, Whose(game, taken));
    }

    [Fact]
    public void Dragonlord_Silumgar_takes_nothing_if_he_is_gone_before_the_trigger_resolves()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var silumgar = Cast(game, "Dragonlord Silumgar", settle: false);
        game.ResolveStack(1);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.MoveToZone(silumgar, Zone.Graveyard);
        Settle(game);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Theory]
    [InlineData(true, 5, "6/6", 0)]
    [InlineData(true, 6, "6/6", 1)]
    [InlineData(false, 1, "2/2", 0)]
    [InlineData(false, 2, "2/2", 1)]
    public void Vodalian_Mindsinger_takes_a_weaker_creature(bool kicked, int power, string size, int whose)
    {
        var game = Start(new Do("Foe", yes: kicked));
        var foe = Put(game, Creature("Foe", power, 5), P1);
        var singer = Cast(game, "Vodalian Mindsinger");
        Assert.Equal((size, new PlayerId(whose)), (PT(game, singer), Whose(game, foe)));
        Dies(game, singer);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Vodalian_Mindsinger_kicked_once_gets_two_counters()
    {
        var game = Start();
        var singer = Put(game, "Vodalian Mindsinger", P0, Zone.Hand);
        foreach (var (color, amount) in new[] { (Color.Blue, 2), (Color.White, 2), (Color.Red, 2) })
            game.Emit(new ManaAdded(P0, color, amount));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == singer), P0);
        Settle(game);
        Assert.Equal((2, 1), (Counters(game, singer), game.P0().Pool.Total));
    }

    [Fact]
    public void The_Wretched_takes_all_that_block_it_at_end_of_combat()
    {
        var game = Start();
        var wretched = Ready(game, "The Wretched");
        ObjectId[] foes = [Put(game, Creature("One", 1, 4), P1), Put(game, Creature("Two", 1, 4), P1), Put(game, Creature("Idle", 1, 4), P1)];
        Fight(game, [wretched], (foes[0], wretched), (foes[1], wretched));
        Assert.Equal([P0, P0, P1], foes.Select(x => Whose(game, x)));
        Dies(game, wretched);
        Assert.Equal([P1, P1, P1], foes.Select(x => Whose(game, x)));
    }

    [Theory]
    [InlineData("Giant Growth", 0, 0)]
    [InlineData("Prodigal Pyromancer", 0, 0)]
    [InlineData("Giant Growth", 1, 1)]
    public void Willbreaker_takes_what_you_target(string with, int caster, int whose)
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        var breaker = Cast(game, "Willbreaker");
        if (with == "Giant Growth") Cast(game, with, new PlayerId(caster)); else Use(game, Put(game, with));
        Assert.Equal(new PlayerId(whose), Whose(game, foe));
        Dies(game, breaker);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Giants_Grasp_holds_a_nonland_permanent_while_it_stays()
    {
        var game = Start(new Do("Rock|My Giant"));
        var giant = Put(game, Creature("My Giant", type: "Giant"), P0);
        Put(game, Bear, P0);
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        var grasp = Cast(game, "Giant's Grasp");
        Assert.Equal((giant, P0), (game.State.Object(grasp).AttachedTo.Value, Whose(game, rock)));
        Dies(game, giant);
        Assert.Equal((Zone.Graveyard, P1), (In(game, grasp), Whose(game, rock)));
    }

    [Fact]
    public void Giants_Grasp_goes_only_on_your_own_giant()
    {
        var game = Start();
        Put(game, Creature("Their Giant", type: "Giant"), P1);
        Put(game, Bear, P0);
        Assert.False(CanCast(game, Put(game, "Giant's Grasp", P0, Zone.Hand)));
    }

    [Fact]
    public void Charisma_wins_over_the_creature_it_damages()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine", 2, 5), P0);
        var foe = Put(game, Creature("Foe", 1, 5), P1);
        var idle = Put(game, Creature("Idle", 1, 5), P1);
        var charisma = Cast(game, "Charisma");
        Hit(game, mine, P1, 2);
        Hit(game, foe, mine, 1);
        Assert.Equal(P1, Whose(game, foe));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((P0, P1), (Whose(game, foe), Whose(game, idle)));
        Dies(game, charisma);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Sky_Swallower_gives_the_rest_away()
    {
        var game = Start();
        ObjectId[] mine = [Put(game, "Forest"), Put(game, Bear, P0), Put(game, "Contemplation"), game.CreateCopyToken(Bear, P0)];
        var theirs = Put(game, Bear, P1);
        var swallower = Cast(game, "Sky Swallower");
        Assert.All(mine, x => Assert.Equal(P1, Whose(game, x)));
        Assert.Equal((P0, P1, true), (Whose(game, swallower), Whose(game, theirs), Has(game, swallower, "Flying")));
        Dies(game, swallower);
        Next(game, P1);
        Assert.All(mine, x => Assert.Equal(P1, Whose(game, x)));
    }

    [Fact]
    public void Trostani_Discordant_sends_every_creature_home_at_your_end_step()
    {
        var game = Start();
        ObjectId mine = Put(game, Bear, P0), theirs = Put(game, Bear, P1), rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        game.Emit(new ControlChanged(mine, P1));
        game.Emit(new ControlChanged(theirs, P0));
        game.Emit(new ControlChanged(rock, P0));
        var trostani = Cast(game, "Trostani Discordant");
        Assert.Equal((2, "1/4", "3/3", "2/2"), (Tokens(game).Count, PT(game, trostani), PT(game, theirs), PT(game, mine)));
        Assert.All(Tokens(game), x => Assert.Equal(("2/2", true), (PT(game, x.Id), Has(game, x.Id, "Lifelink"))));
        game.Emit(new ControlChanged(Tokens(game)[0].Id, P1));
        Begin(game, Step.End, P1);
        Assert.Equal(P1, Whose(game, mine));
        Begin(game, Step.End);
        Assert.Equal((P0, P1, P0, 2), (Whose(game, mine), Whose(game, theirs), Whose(game, rock), Tokens(game).Count));
    }

    [Fact]
    public void Aura_Thief_takes_all_enchantments_and_moves_no_aura()
    {
        var game = Start();
        var thief = Cast(game, "Aura Thief");
        var foe = Put(game, Bear, P1);
        var chorus = Put(game, "Angelic Chorus", P1);
        var wake = Wear(game, "Luminous Wake", foe, P1);
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        Assert.True(Has(game, thief, "Flying"));
        Dies(game, thief);
        Assert.Equal((P0, P0, foe, P1, P1), (Whose(game, chorus), Whose(game, wake), game.State.Object(wake).AttachedTo.Value, Whose(game, rock), Whose(game, foe)));
        Next(game, P1);
        Assert.Equal(P0, Whose(game, chorus));
    }

    [Fact]
    public void Keiga_leaves_you_a_creature_for_good()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var keiga = Cast(game, "Keiga, the Tide Star");
        Assert.True(Has(game, keiga, "Flying"));
        Dies(game, keiga);
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(P0, Whose(game, foe));
    }

    [Theory]
    [InlineData("Souvenir Snatcher")]
    [InlineData("Majestic Auricorn")]
    public void Mutating_sets_off_the_trigger_of_the_merged_creature(string name)
    {
        var game = Start(new Do("Host|Rock"));
        var host = Put(game, Creature("Host"), P0);
        Put(game, Creature("Someone", type: "Human"), P0);
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        var robot = Put(game, Thing("Robot", "{2}", "Artifact", "Creature"), P1);
        CastOtherwise(game, Put(game, name, P0, Zone.Hand));
        var snatched = name == "Souvenir Snatcher";
        Assert.Equal((name, "4/4", true), (game.State.Object(host).Card.Name, PT(game, host), Has(game, host, snatched ? "Flying" : "Vigilance")));
        Assert.Equal((snatched ? P0 : P1, P1, snatched ? 20 : 24), (Whose(game, rock), Whose(game, robot), Life(game)));
        Dies(game, host);
        Assert.Equal(snatched ? P0 : P1, Whose(game, rock));
    }

    [Theory]
    [InlineData("Souvenir Snatcher")]
    [InlineData("Majestic Auricorn")]
    public void A_mutate_card_cast_for_its_mana_cost_doesnt_mutate(string name)
    {
        var game = Start();
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        Put(game, Creature("Someone", type: "Human"), P0);
        var card = Cast(game, name);
        Assert.Equal((Zone.Battlefield, P1, 20), (In(game, card), Whose(game, rock), Life(game)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Fractured_Loyalty_hands_the_creature_to_whoever_targets_it(int caster, int owner)
    {
        var game = Start(new Do("It"), new Do("It"));
        var it = Put(game, Creature("It"), new PlayerId(owner));
        Cast(game, "Fractured Loyalty");
        Assert.Equal(new PlayerId(owner), Whose(game, it));
        Cast(game, "Giant Growth", new PlayerId(caster));
        Assert.Equal(new PlayerId(caster), Whose(game, it));
        Next(game, P1);
        Assert.Equal(new PlayerId(caster), Whose(game, it));
    }

    [Fact]
    public void Contested_War_Zone_goes_to_whoever_hits_you_and_pumps_all_attackers()
    {
        var game = Start();
        var zone = Play(game, "Contested War Zone");
        ObjectId mine = Put(game, Bear, P0), idle = Put(game, Bear, P0), foe = Put(game, Bear, P1);
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(P0, Whose(game, zone));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Use(game, zone, "+1/+0");
        Assert.Equal(("3/2", "2/2"), (PT(game, mine), PT(game, idle)));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [mine]);
        Assert.Equal((17, P0), (Life(game, P1), Whose(game, zone)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Fight(game, [foe]);
        Assert.Equal((17, P1), (Life(game), Whose(game, zone)));
    }

    [Fact]
    public void Contested_War_Zone_taps_for_colorless()
    {
        var game = Start();
        var zone = Put(game, "Contested War Zone");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().Single(x => x.Source == zone), P0);
        Assert.Equal((1, true), (game.P0().Pool.Colorless, game.State.Object(zone).Tapped));
    }

    [Fact]
    public void Crag_Saurian_goes_to_whoever_damages_it()
    {
        var game = Start();
        var saurian = Cast(game, "Crag Saurian");
        ObjectId mine = Put(game, Bear, P0), foe = Put(game, Bear, P1);
        Hit(game, mine, saurian, 1);
        Assert.Equal(P0, Whose(game, saurian));
        Hit(game, foe, saurian, 1);
        Assert.Equal(P1, Whose(game, saurian));
        Next(game, P1);
        Hit(game, mine, saurian, 1);
        Assert.Equal(P0, Whose(game, saurian));
    }

    [Fact]
    public void Drooling_Ogre_goes_to_whoever_casts_an_artifact_spell()
    {
        var game = Start();
        var ogre = Cast(game, "Drooling Ogre");
        Next(game, P1);
        Cast(game, Bear, P1);
        Assert.Equal(P0, Whose(game, ogre));
        Cast(game, "Ornithopter", P1);
        Assert.Equal(P1, Whose(game, ogre));
        Next(game, P0);
        Assert.Equal(P1, Whose(game, ogre));
        Cast(game, "Ornithopter");
        Assert.Equal(P0, Whose(game, ogre));
    }

    [Theory]
    [InlineData(false, 26, "6/5")]
    [InlineData(true, 23, "3/3")]
    public void Boulderbranch_Golem_gains_life_equal_to_the_power_it_was_cast_with(bool prototype, int life, string size)
    {
        var game = Start();
        var golem = prototype ? CastOtherwise(game, Put(game, "Boulderbranch Golem", P0, Zone.Hand)) : Cast(game, "Boulderbranch Golem");
        Assert.Equal((life, size, prototype), (Life(game), PT(game, golem), Now(game, golem).Colors.Contains(Color.Green)));
        Assert.Equal(prototype ? 4 : 7, game.State.Object(golem).ManaValue);
    }

    [Fact]
    public void South_Wind_Avatar_gains_the_toughness_of_another_creature_and_drains()
    {
        var game = Start();
        var avatar = Cast(game, "South Wind Avatar");
        var bear = Put(game, Creature("Mine", 1, 3), P0);
        Count(game, bear, "+1/+1", 2);
        Dies(game, Put(game, Bear, P1));
        Assert.Equal((20, 20, true), (Life(game), Life(game, P1), Has(game, avatar, "Deathtouch")));
        Dies(game, bear);
        Assert.Equal((25, 19), (Life(game), Life(game, P1)));
        Dies(game, avatar);
        Assert.Equal((25, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Proper_Burial_gains_the_toughness_of_your_dead()
    {
        var game = Start();
        Cast(game, "Proper Burial");
        Dies(game, Put(game, Creature("Theirs", 1, 6), P1));
        Dies(game, Put(game, Thing("Rock", "{2}", "Artifact"), P0));
        Assert.Equal(20, Life(game));
        var mine = Put(game, Creature("Mine", 1, 3), P0);
        Count(game, mine, "+1/+1", 1);
        Dies(game, mine);
        Assert.Equal((24, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Angelic_Chorus_gains_the_toughness_of_what_enters()
    {
        var game = Start();
        Cast(game, "Angelic Chorus");
        Put(game, Creature("Theirs", 1, 6), P1);
        Settle(game);
        Assert.Equal(20, Life(game));
        Enter(game, "Walking Archive");
        Assert.Equal(22, Life(game));
        game.CreateCopyToken(Creature("Copied", 1, 3), P0);
        Settle(game);
        Assert.Equal(25, Life(game));
    }

    [Fact]
    public void Verdant_Suns_Avatar_counts_itself_and_the_others()
    {
        var game = Start();
        Cast(game, "Verdant Sun's Avatar");
        Assert.Equal(25, Life(game));
        Put(game, Creature("Theirs", 1, 6), P1);
        Settle(game);
        Cast(game, Creature("Mine", 1, 3));
        Assert.Equal((28, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Revered_Unicorn_gains_life_for_its_age_even_if_unpaid(bool keep, int age)
    {
        var agent = new Do(yes: true);
        var game = Start(agent);
        var unicorn = Cast(game, "Revered Unicorn");
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, 20), (In(game, unicorn), Counters(game, unicorn, "age"), Life(game)));
        if (keep) Move(game, unicorn, Zone.Exile);
        else
        {
            game.Emit(new PoolEmptied(P0));
            Begin(game, Step.Upkeep);
            Assert.Equal(Zone.Graveyard, In(game, unicorn));
        }
        Assert.Equal(20 + age, Life(game));
    }

    [Fact]
    public void Nyleas_Disciple_gains_life_for_devotion_to_green()
    {
        var game = Start();
        Put(game, Creature("Hybrid", cost: "{G/W}{G}{2}"), P0);
        Put(game, Creature("White", cost: "{W}{W}"), P0);
        Put(game, Creature("Theirs", cost: "{G}{G}"), P1);
        Cast(game, "Nylea's Disciple");
        Assert.Equal(24, Life(game));
    }

    [Theory]
    [InlineData(true, 24)]
    [InlineData(false, 20)]
    public void Flourishing_Hunter_gains_the_greatest_toughness_among_your_others(bool others, int life)
    {
        var game = Start();
        if (others)
        {
            Put(game, Creature("Small", 5, 2), P0);
            Put(game, Creature("Tough", 1, 4), P0);
        }
        Put(game, Creature("Theirs", 1, 9), P1);
        Cast(game, "Flourishing Hunter");
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Centaur_Peacemaker_gives_each_player_four()
    {
        var game = Start();
        Cast(game, "Centaur Peacemaker");
        Assert.Equal((24, 24), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Soldevi_Steam_Beast_gives_the_opponent_two_whenever_it_taps()
    {
        var game = Start();
        var beast = Ready(game, "Soldevi Steam Beast");
        Fight(game, [beast]);
        Assert.Equal((18, 20), (Life(game, P1), Life(game)));
        game.Tap(beast);
        Settle(game);
        Assert.Equal(18, Life(game, P1));
        game.Untap(beast);
        Use(game, beast, "regenerate");
        Together(game, beast);
        Assert.Equal((Zone.Battlefield, true, 20), (In(game, beast), game.State.Object(beast).Tapped, Life(game, P1)));
    }

    [Theory]
    [InlineData("P0", 24, 20)]
    [InlineData("P1", 20, 24)]
    public void Skystreamer_gives_the_target_player_four(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        var griffin = Cast(game, "Skystreamer");
        Assert.Equal((mine, theirs, true), (Life(game), Life(game, P1), Has(game, griffin, "Flying")));
    }

    [Fact]
    public void Sheoldred_pays_you_for_your_draws_and_drains_theirs()
    {
        var game = Start();
        var sheoldred = Cast(game, "Sheoldred, the Apocalypse");
        game.Draw(P0, 2);
        Settle(game);
        Assert.Equal((24, 20, true), (Life(game), Life(game, P1), Has(game, sheoldred, "Deathtouch")));
        game.Draw(P1, 3);
        Settle(game);
        Assert.Equal((24, 14), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Graf_Mole_likes_your_clues()
    {
        var game = Start();
        Cast(game, "Graf Mole");
        Enter(game, "Thraben Inspector");
        Enter(game, "Thraben Inspector", P1);
        Use(game, Tokens(game, P1).Single().Id, by: P1);
        Assert.Equal((20, 20, 1), (Life(game), Life(game, P1), Hand(game, P1)));
        Use(game, Tokens(game).Single().Id);
        Assert.Equal((23, 1), (Life(game), Hand(game)));
        game.Sacrifice(P0, Put(game, Thing("Rock", "{2}", "Artifact"), P0));
        Settle(game);
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Gluttonous_Guest_brings_a_blood_and_gains_a_life_for_its_sacrifice()
    {
        var game = Start();
        Cast(game, "Gluttonous Guest");
        var card = Put(game, Bear, P0, Zone.Hand);
        var blood = Tokens(game).Single();
        Assert.Contains("Blood", Now(game, blood.Id).Subtypes);
        Use(game, blood.Id);
        Assert.Equal((21, 1, Zone.Graveyard), (Life(game), Hand(game), In(game, card)));
        game.Sacrifice(P0, Put(game, Thing("Rock", "{2}", "Artifact"), P0));
        Settle(game);
        Assert.Equal(21, Life(game));
    }

    [Theory]
    [InlineData(0, false, 20, Zone.Battlefield)]
    [InlineData(2, false, 30, Zone.Graveyard)]
    [InlineData(0, true, 20, Zone.Graveyard)]
    public void Ordeal_of_Heliod_gives_ten_when_sacrificed(int had, bool destroyed, int life, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        if (had > 0) Count(game, mine, "+1/+1", had);
        var ordeal = Cast(game, "Ordeal of Heliod");
        Fight(game, [mine]);
        if (destroyed) Together(game, ordeal);
        Assert.Equal((had + 1, life, zone), (Counters(game, mine), Life(game), In(game, ordeal)));
    }

    [Theory]
    [InlineData(true, false, 22, true)]
    [InlineData(true, true, 20, true)]
    [InlineData(false, false, 20, false)]
    public void Merchant_Ship_trades_only_over_an_open_sea(bool theirIsland, bool blocked, int life, bool attacked)
    {
        var game = Start();
        var island = Put(game, "Island");
        if (theirIsland) Put(game, "Island", P1);
        var foe = Put(game, Creature("Foe", 0, 3), P1);
        var ship = Ready(game, "Merchant Ship");
        Fight(game, [ship], blocked ? [(foe, ship)] : []);
        Assert.Equal((life, attacked, Zone.Battlefield), (Life(game), game.State.Object(ship).Tapped, In(game, ship)));
        Dies(game, island);
        Assert.Equal(Zone.Graveyard, In(game, ship));
    }

    [Fact]
    public void Luminous_Wake_pays_its_controller_when_the_creature_attacks_or_blocks()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 0, 4), P1);
        var mine = Put(game, Creature("Mine", 1, 4), P0);
        Cast(game, "Luminous Wake");
        Fight(game, [mine], (foe, mine));
        Assert.Equal((24, 20), (Life(game), Life(game, P1)));
        Next(game, P1);
        game.Untap(foe);
        Fight(game, [foe]);
        Assert.Equal((28, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Linden, the Steadfast Queen", 22)]
    [InlineData("Righteous Cause", 23)]
    [InlineData("Herald of Faith", 22)]
    public void Attacks_that_pay_life(string name, int life)
    {
        // With it attack a white and a green creature where it is one itself, else a third.
        var game = Start();
        var card = Ready(game, name);
        ObjectId white = Put(game, Creature("White", cost: "{W}"), P0), green = Put(game, Creature("Green", cost: "{G}"), P0), third = Put(game, Creature("Third", cost: "{G}"), P0);
        Put(game, Creature("White", cost: "{W}"), P0);
        Fight(game, [white, green, Now(game, card).IsCreature ? card : third]);
        Assert.Equal((life, true), (Life(game), name == "Righteous Cause" || Has(game, card, name.StartsWith("Linden") ? "Vigilance" : "Flying")));
    }

    [Theory]
    [InlineData("Linden, the Steadfast Queen", 18)]
    [InlineData("Righteous Cause", 19)]
    [InlineData("Herald of Faith", 18)]
    public void Attacks_of_the_opponent_pay_only_Righteous_Cause(string name, int life)
    {
        var game = Start();
        Put(game, name);
        var foe = Put(game, Creature("White", cost: "{W}"), P1);
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal((life, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 22)]
    [InlineData(2, 22)]
    public void Deepwood_Tantiv_gains_two_once_however_many_block(int blockers, int life)
    {
        var game = Start();
        var tantiv = Ready(game, "Deepwood Tantiv");
        var foes = Enumerable.Range(0, blockers).Select(_ => Put(game, Bear, P1)).ToList();
        Fight(game, [tantiv], [.. foes.Select(x => (x, tantiv))]);
        Assert.Equal((life, blockers == 0 ? 18 : 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Lifeblood_watches_the_opponents_mountains()
    {
        var game = Start();
        Cast(game, "Lifeblood");
        ObjectId theirs = Put(game, "Mountain", P1), forest = Put(game, "Forest", P1), mine = Put(game, "Mountain");
        game.Tap(forest);
        game.Tap(mine);
        Settle(game);
        Assert.Equal(20, Life(game));
        game.Tap(theirs);
        Settle(game);
        game.Tap(theirs);
        Settle(game);
        Assert.Equal((21, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Noble Stand", 24)]
    [InlineData("Favor of the Woods", 23)]
    [InlineData("Pride Guardian", 23)]
    public void Blocks_that_pay_life(string name, int life)
    {
        var game = Start(new Do("One"));
        ObjectId one = Put(game, Creature("One", 1, 4), P0), two = Put(game, Creature("Two", 1, 4), P0), foe = Put(game, Creature("Foe", 1, 4), P1), other = Put(game, Creature("Other", 1, 4), P1);
        var card = Cast(game, name);
        Next(game, P1);
        Fight(game, [foe, other], (name == "Pride Guardian" ? card : one, foe), (two, foe));
        // The other attacker isn't blocked and deals 1.
        Assert.Equal((life - 1, 20), (Life(game), Life(game, P1)));
        if (name == "Pride Guardian") Assert.True(Has(game, card, "Defender"));
    }

    [Fact]
    public void Blocks_of_the_opponent_dont_pay_Noble_Stand()
    {
        var game = Start();
        Put(game, "Noble Stand");
        ObjectId mine = Put(game, Bear, P0), foe = Put(game, Bear, P1);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Daxos_is_as_tough_as_you_are_devoted_and_gains_life_as_others_come_and_go()
    {
        var game = Start();
        var daxos = Cast(game, "Daxos, Blessed by the Sun");
        Assert.Equal(("2/2", 20), (PT(game, daxos), Life(game)));
        var white = Cast(game, Creature("White", cost: "{W}{W/G}{1}"));
        Assert.Equal(("2/4", 21), (PT(game, daxos), Life(game)));
        Enter(game, "Llanowar Elves", P1);
        Dies(game, white);
        Assert.Equal(("2/2", 22), (PT(game, daxos), Life(game)));
        Dies(game, daxos);
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void Apex_Witchstalker_gains_two_coming_and_going_and_cycles_for_a_basic()
    {
        var game = Start();
        var wolf = Cast(game, "Apex Witchstalker");
        Assert.Equal((22, true), (Life(game), Has(game, wolf, "Menace")));
        Dies(game, wolf);
        Assert.Equal(24, Life(game));
        var other = Put(game, "Apex Witchstalker", P0, Zone.Hand);
        Use(game, other);
        Assert.Equal((24, Zone.Graveyard, "Forest"), (Life(game), In(game, other), game.State.Object(game.P0().Hand.Single()).Card.Name));
        var exiled = Cast(game, "Apex Witchstalker");
        Move(game, exiled, Zone.Exile);
        Assert.Equal(26, Life(game));
    }

    [Theory]
    [InlineData("bite", 22)]
    [InlineData("later this turn", 22)]
    [InlineData("next turn", 20)]
    [InlineData("mine dies", 20)]
    [InlineData("walker", 22)]
    public void Devouring_Tendrils_pays_when_the_bitten_permanent_dies_this_turn(string how, int life)
    {
        var game = Start(new Do("Mine|Foe|Jace Beleren"));
        var mine = Put(game, Creature("Mine", 3, 3), P0);
        var foe = how == "walker" ? Put(game, "Jace Beleren", P1) : Put(game, Creature("Foe", 1, how == "bite" ? 3 : 4), P1);
        Cast(game, "Devouring Tendrils");
        if (how is "bite" or "walker") Assert.Equal(Zone.Graveyard, In(game, foe));
        else Assert.Equal((3, 20), (game.State.Object(foe).Damage, Life(game)));
        if (how == "next turn") Next(game, P1);
        if (how == "mine dies") Dies(game, mine);
        else if (how is "later this turn" or "next turn") Dies(game, foe);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData(4, 0, 0, 24)]
    [InlineData(3, 0, 0, 20)]
    [InlineData(3, 1, 0, 24)]
    [InlineData(5, 0, 1, 20)]
    public void Sultai_Flayer_gains_four_for_a_tough_creature_of_yours(int toughness, int counters, int whose, int life)
    {
        var game = Start();
        var flayer = Cast(game, "Sultai Flayer");
        var other = Put(game, Creature("Other", 1, toughness), new PlayerId(whose));
        if (counters > 0) Count(game, other, "+1/+1", counters);
        Dies(game, other);
        Assert.Equal(life, Life(game));
        Dies(game, flayer);
        Assert.Equal(life + 4, Life(game));
    }

    [Fact]
    public void Gladehart_Cavalry_supports_six_and_gains_two_for_each_that_dies_with_a_counter()
    {
        var game = Start(new Do("Mine"));
        var mine = Enumerable.Range(0, 7).Select(_ => Put(game, Creature("Mine"), P0)).ToList();
        var foe = Put(game, Bear, P1);
        var cavalry = Cast(game, "Gladehart Cavalry");
        Assert.Equal((6, 6, 0), (mine.Count(x => Counters(game, x) == 1), mine.Sum(x => Counters(game, x)), Counters(game, cavalry)));
        Dies(game, mine.First(x => Counters(game, x) == 0));
        Count(game, foe, "+1/+1", 1);
        Dies(game, foe);
        Assert.Equal(20, Life(game));
        Dies(game, mine.First(x => Counters(game, x) == 1));
        Assert.Equal(22, Life(game));
        Count(game, cavalry, "+1/+1", 1);
        Dies(game, cavalry);
        Assert.Equal(24, Life(game));
    }

    [Fact]
    public void Sylvok_Lifestaff_pays_when_its_bearer_dies()
    {
        var game = Start(new Do("Mine"));
        ObjectId mine = Put(game, Creature("Mine"), P0), idle = Put(game, Creature("Idle"), P0);
        var staff = Cast(game, "Sylvok Lifestaff");
        Use(game, staff);
        Assert.Equal((mine, "3/2"), (game.State.Object(staff).AttachedTo.Value, PT(game, mine)));
        Dies(game, idle);
        Assert.Equal(20, Life(game));
        Dies(game, mine);
        Assert.Equal((23, Zone.Battlefield), (Life(game), In(game, staff)));
    }

    [Fact]
    public void Titanbones_gains_life_when_discarded_and_grows_when_you_gain_some()
    {
        var game = Start();
        var bones = Cast(game, "Titanbones, Towering Heart");
        var other = Put(game, "Titanbones, Towering Heart", P0, Zone.Hand);
        game.Discard(P0, Put(game, Bear, P0, Zone.Hand));
        Settle(game);
        Assert.Equal((20, 0), (Life(game), Counters(game, bones)));
        game.Discard(P0, other);
        Settle(game);
        Assert.Equal((23, 2, true), (Life(game), Counters(game, bones), Has(game, bones, "Reach")));
        Dies(game, bones);
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Anointer_Priest_gains_life_for_creature_tokens_its_own_embalmed_self_too()
    {
        var game = Start();
        var priest = Cast(game, "Anointer Priest");
        Enter(game, "Llanowar Elves");
        game.CreateCopyToken(Thing("Rock", "{2}", "Artifact"), P0);
        game.CreateCopyToken(Bear, P1);
        Settle(game);
        Assert.Equal(20, Life(game));
        game.CreateCopyToken(Bear, P0);
        Settle(game);
        Assert.Equal(21, Life(game));
        Dies(game, priest);
        Use(game, priest);
        var token = Tokens(game).Single(x => x.Card.Name == "Anointer Priest");
        Assert.Equal((22, Zone.Exile, "1/3", true, 0), (Life(game), In(game, priest), PT(game, token.Id), new[] { "Zombie", "Human", "Cleric" }.All(Now(game, token.Id).Subtypes.Contains), token.ManaValue));
        Assert.Equal([Color.White], Now(game, token.Id).Colors);
    }

    [Fact]
    public void Dromad_Purebred_gains_one_each_time_it_is_hurt()
    {
        var game = Start();
        var camel = Cast(game, "Dromad Purebred");
        var foe = Put(game, Bear, P1);
        Hit(game, foe, camel, 3);
        Assert.Equal(21, Life(game));
        Hit(game, camel, foe, 1);
        Hit(game, foe, camel, 9);
        Assert.Equal((22, Zone.Graveyard), (Life(game), In(game, camel)));
    }

    [Theory]
    [InlineData("Artifact", 0, true, 21)]
    [InlineData("Enchantment", 0, true, 21)]
    [InlineData("Creature", 0, true, 20)]
    [InlineData("Artifact", 1, true, 20)]
    [InlineData("Artifact", 0, false, 20)]
    public void Scrapheap_gains_a_life_for_an_artifact_or_enchantment_lost(string type, int whose, bool fromPlay, int life)
    {
        var game = Start();
        var heap = Cast(game, "Scrapheap");
        var thing = Put(game, Thing("Thing", "{2}", type), new PlayerId(whose), fromPlay ? Zone.Battlefield : Zone.Hand);
        Dies(game, thing);
        Assert.Equal(life, Life(game));
        Dies(game, heap);
        Assert.Equal(life + 1, Life(game));
    }

    [Theory]
    [InlineData(Zone.Graveyard, 26)]
    [InlineData(Zone.Exile, 20)]
    public void Viridian_Harvest_pays_when_the_artifact_goes_to_the_graveyard(Zone to, int life)
    {
        var game = Start(new Do("Rock"));
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        var harvest = Cast(game, "Viridian Harvest");
        Assert.Equal(rock, game.State.Object(harvest).AttachedTo);
        Move(game, rock, to);
        Assert.Equal((life, 20, Zone.Graveyard), (Life(game), Life(game, P1), In(game, harvest)));
    }

    [Fact]
    public void Viridian_Harvest_pays_even_if_it_goes_with_the_artifact()
    {
        var game = Start();
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        Together(game, rock, Wear(game, "Viridian Harvest", rock));
        Assert.Equal(26, Life(game));
    }

    [Fact]
    public void Lunarch_Veteran_welcomes_and_its_phantom_says_goodbye()
    {
        var game = Start();
        var veteran = Cast(game, "Lunarch Veteran // Luminous Phantom");
        Enter(game, "Llanowar Elves", P1);
        Assert.Equal(20, Life(game));
        var bear = Cast(game, Bear);
        Assert.Equal(21, Life(game));
        Dies(game, veteran);
        CastOtherwise(game, veteran);
        Assert.Equal((21, "Luminous Phantom", true, "1/1"), (Life(game), game.State.Object(veteran).Card.Name, Has(game, veteran, "Flying"), PT(game, veteran)));
        Move(game, bear, Zone.Hand);
        Assert.Equal(22, Life(game));
        Together(game, veteran);
        Assert.Equal((22, Zone.Exile), (Life(game), In(game, veteran)));
    }

    [Fact]
    public void Tocasias_Onulet_gains_two_each_time_it_leaves()
    {
        var game = Start();
        var onulet = Cast(game, "Tocasia's Onulet");
        Dies(game, onulet);
        Assert.Equal(22, Life(game));
        Use(game, onulet);
        Assert.Equal((Zone.Battlefield, true, 22), (In(game, onulet), Has(game, onulet, "Haste"), Life(game)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, 24), (In(game, onulet), Life(game)));
    }

    [Fact]
    public void Profane_Memento_counts_creature_cards_from_anywhere()
    {
        var game = Start();
        Cast(game, "Profane Memento");
        Dies(game, Put(game, Bear, P0));
        Dies(game, Put(game, Thing("Rock", "{2}", "Artifact"), P1));
        Dies(game, game.CreateCopyToken(Bear, P1));
        Assert.Equal(20, Life(game));
        Dies(game, Put(game, Bear, P1));
        game.Discard(P1, Put(game, Bear, P1, Zone.Hand));
        Settle(game);
        Move(game, Top(game, Bear, P1), Zone.Graveyard);
        Assert.Equal((23, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 21)]
    [InlineData(false, 20)]
    public void Skola_Grovedancer_mills_for_lands(bool land, int life)
    {
        var game = Start();
        var satyr = Cast(game, "Skola Grovedancer");
        var top = land ? Top(game, Named("Forest")) : Top(game, Bear);
        Dies(game, Put(game, "Plains", P1));
        Use(game, satyr);
        Assert.Equal((Zone.Graveyard, life), (In(game, top), Life(game)));
        Dies(game, Put(game, "Forest"));
        Assert.Equal(life + 1, Life(game));
    }

    [Fact]
    public void Celestial_Force_gains_three_in_every_upkeep()
    {
        var game = Start();
        Cast(game, "Celestial Force");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((23, 20), (Life(game), Life(game, P1)));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal(26, Life(game));
    }

    [Fact]
    public void Drannith_Healer_likes_the_cycling_of_other_cards()
    {
        var game = Start();
        var cycled = Put(game, "Drannith Healer", P0, Zone.Hand);
        Use(game, cycled);
        Assert.Equal((20, 1, Zone.Graveyard), (Life(game), Hand(game), In(game, cycled)));
        Cast(game, "Drannith Healer");
        Use(game, Put(game, "Drannith Healer", P0, Zone.Hand));
        Assert.Equal(21, Life(game));
        Use(game, Put(game, "Drannith Healer", P1, Zone.Hand), by: P1);
        game.Discard(P0, game.P0().Hand[0]);
        Settle(game);
        Assert.Equal((21, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Rewards of Diversity", "Lightning Helix", 1, 24)]
    [InlineData("Rewards of Diversity", "Lightning Bolt", 1, 20)]
    [InlineData("Rewards of Diversity", "Lightning Helix", 0, 23)]
    [InlineData("Solarium Sentry", "Lightning Helix", 1, 22)]
    [InlineData("Solarium Sentry", "Murder", 1, 20)]
    [InlineData("Solarium Sentry", "Lightning Bolt", 0, 20)]
    [InlineData("Sol'kanar the Swamp King", "Murder", 1, 21)]
    [InlineData("Sol'kanar the Swamp King", "Murder", 0, 21)]
    [InlineData("Sol'kanar the Swamp King", "Lightning Bolt", 0, 20)]
    [InlineData("Contemplation", "Lightning Bolt", 0, 21)]
    [InlineData("Contemplation", "Lightning Bolt", 1, 20)]
    [InlineData("Student of Ojutai", "Lightning Bolt", 0, 22)]
    [InlineData("Student of Ojutai", "Ornithopter", 0, 20)]
    [InlineData("Student of Ojutai", "Lightning Bolt", 1, 20)]
    [InlineData("God-Pharaoh's Faithful", "Lightning Bolt", 0, 21)]
    [InlineData("God-Pharaoh's Faithful", "Murder", 0, 21)]
    [InlineData("God-Pharaoh's Faithful", "Opt", 0, 21)]
    [InlineData("God-Pharaoh's Faithful", "Baleful Strix", 0, 21)]
    [InlineData("God-Pharaoh's Faithful", "Giant Growth", 0, 20)]
    [InlineData("God-Pharaoh's Faithful", "Lightning Bolt", 1, 20)]
    public void A_spell_cast_pays_life(string watcher, string spell, int caster, int life)
    {
        // Everything aims at the opponent of the watcher, or at a creature of theirs; a Helix of one's own gains its 3 besides.
        var game = Start(new Do("P1|Foe"), new Do("P1|Foe"));
        Put(game, Creature("Foe", 1, 9), P1);
        Cast(game, watcher);
        Assert.Equal(20, Life(game));
        Cast(game, spell, new PlayerId(caster));
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData(true, 15)]
    [InlineData(false, 20)]
    public void Solkanar_walks_through_a_swamp(bool swamp, int life)
    {
        var game = Start();
        var king = Put(game, "Sol'kanar the Swamp King");
        Put(game, swamp ? "Swamp" : "Plains", P1);
        var foe = Put(game, Bear, P1);
        Fight(game, [king], (foe, king));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Red", 21)]
    [InlineData("Green", 20)]
    public void Diamond_Mare_likes_spells_of_the_chosen_color(string color, int life)
    {
        var game = Start(new Do("P1", says: color), new Do("P1"));
        Cast(game, "Diamond Mare");
        Cast(game, "Lightning Bolt", P1);
        Cast(game, "Ornithopter");
        Assert.Equal(20, Life(game));
        Cast(game, "Lightning Bolt");
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Sengir_grows_by_two_for_each_other_dead()
    {
        // His last ability needs a player who loses while the game goes on, so a third.
        var game = Start();
        var sengir = Cast(game, "Sengir, the Dark Baron");
        Dies(game, Put(game, Bear, P1));
        Dies(game, Put(game, Thing("Rock", "{2}", "Artifact"), P0));
        Assert.Equal((2, "6/6", true), (Counters(game, sengir), PT(game, sengir), Has(game, sengir, "Flying")));
    }

    [Theory]
    [InlineData(0, 40, 15)]
    [InlineData(1, 15, 40)]
    public void Celestial_Mantle_doubles_the_life_of_the_creatures_controller(int whose, int mine, int theirs)
    {
        var game = Start(new Do("It"));
        var owner = new PlayerId(whose);
        var it = Put(game, Creature("It"), owner);
        Cast(game, "Celestial Mantle");
        Assert.Equal("5/5", PT(game, it));
        Hit(game, it, owner == P0 ? P1 : P0, 1, combat: false);
        game.ChangeLife(owner == P0 ? P1 : P0, 1, "test");
        if (owner == P1) Next(game, P1);
        Fight(game, [it]);
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Honorable_Scout_counts_a_black_and_red_creature_once()
    {
        var game = Start();
        foreach (var cost in new[] { "{B}", "{R}", "{B}{R}", "{G}" })
            Put(game, Creature("Theirs", cost: cost), P1);
        Put(game, Creature("Mine", cost: "{B}"), P0);
        Cast(game, "Honorable Scout");
        Assert.Equal(26, Life(game));
    }

    [Fact]
    public void Rhys_the_Exiled_gains_life_for_his_elves_and_regenerates_for_one()
    {
        var game = Start(new Do("Llanowar Elves"));
        var rhys = Ready(game, "Rhys the Exiled");
        var elf = Put(game, "Llanowar Elves");
        Put(game, "Llanowar Elves", P1);
        Put(game, Bear, P0);
        Fight(game, [rhys]);
        Assert.Equal(22, Life(game));
        Use(game, rhys);
        Together(game, rhys);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, elf), In(game, rhys)));
    }

    [Fact]
    public void Angel_of_Renewal_gains_a_life_for_each_creature_you_control()
    {
        var game = Start();
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Put(game, Thing("Rock", "{2}", "Artifact"), P0);
        var angel = Cast(game, "Angel of Renewal");
        Assert.Equal((22, true), (Life(game), Has(game, angel, "Flying")));
    }

    [Fact]
    public void Mastery_of_the_Unseen_manifests_and_gains_life_when_you_turn_it_up()
    {
        var game = Start();
        var mastery = Cast(game, "Mastery of the Unseen");
        var top = Top(game, Creature("Hidden", 5, 5));
        Use(game, mastery);
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Assert.Equal((Zone.Battlefield, true, "2/2", 0), (In(game, top), game.State.Object(top).FaceDown, PT(game, top), game.State.Object(top).ManaValue));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == top), P0);
        Settle(game);
        Assert.Equal(("5/5", 22), (PT(game, top), Life(game)));
    }

    [Fact]
    public void Honden_of_Cleansing_Fire_gains_two_for_each_shrine()
    {
        var game = Start();
        Cast(game, "Honden of Cleansing Fire");
        Begin(game, Step.Upkeep);
        Assert.Equal(22, Life(game));
        Put(game, "Honden of Life's Web");
        Put(game, "Honden of Life's Web", P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(22, Life(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(26, Life(game));
    }

    [Fact]
    public void Dwynen_counts_attacking_elves()
    {
        var game = Start();
        var dwynen = Ready(game, "Dwynen, Gilt-Leaf Daen");
        ObjectId elf = Put(game, "Llanowar Elves"), home = Put(game, "Llanowar Elves"), bear = Put(game, Bear, P0);
        Fight(game, [dwynen, elf, bear]);
        Assert.Equal((22, "3/4", "2/2", "2/2", true), (Life(game), PT(game, dwynen), PT(game, elf), PT(game, home), Has(game, dwynen, "Reach")));
    }

    [Fact]
    public void Breaker_of_Creation_gains_life_on_the_cast_and_annihilates()
    {
        var game = Start();
        Put(game, "Forest");
        Put(game, "Ornithopter");
        Put(game, Bear, P0);
        Put(game, "Ornithopter", P1);
        game.Emit(new ManaAdded(P0, null, 2));
        var breaker = Cast(game, "Breaker of Creation", settle: false);
        game.CheckStateAndTriggers();
        game.ResolveStack(1);
        Assert.Equal((22, Zone.Stack), (Life(game), In(game, breaker)));
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((22, "8/4"), (Life(game), PT(game, breaker)));
        Put(game, "Plains", P1);
        Put(game, "Plains", P1);
        Fight(game, [breaker]);
        Assert.Equal((12, 1), (Life(game, P1), game.State.Battlefield.Count(x => x.Controller == P1)));
    }

    [Theory]
    [InlineData("Murder", false)]
    [InlineData("Scour from Existence", true)]
    public void Breaker_of_Creation_is_hexproof_from_colors_only(string spell, bool can)
    {
        var game = Start();
        Put(game, "Breaker of Creation");
        Assert.Equal(can, CanCast(game, Put(game, spell, P1, Zone.Hand), P1));
    }

    [Fact]
    public void Cleric_of_the_Forward_Order_counts_its_namesakes()
    {
        var game = Start();
        Cast(game, "Cleric of the Forward Order");
        Assert.Equal(22, Life(game));
        Put(game, Bear, P0);
        Put(game, "Cleric of the Forward Order", P1);
        Cast(game, "Cleric of the Forward Order");
        Assert.Equal(26, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Atlas_gains_life_for_the_strong_whether_he_attacks_or_blocks(bool attacks)
    {
        var game = Start();
        var atlas = Ready(game, "Atlas, Sizable Stooge");
        Assert.True(Has(game, atlas, "Reach"));
        Put(game, Creature("Strong", 4, 4), P0);
        Put(game, Creature("Weak", 3, 3), P0);
        var foe = Put(game, Creature("Foe", 9, 2), P1);
        if (!attacks) Next(game, P1);
        Fight(game, [attacks ? atlas : foe], attacks ? [] : [(atlas, foe)]);
        Assert.Equal((22, attacks ? 15 : 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Aven_Gagglemaster_gains_two_for_each_flier()
    {
        var game = Start();
        Put(game, "Ornithopter");
        Put(game, Bear, P0);
        Put(game, "Ornithopter", P1);
        Cast(game, "Aven Gagglemaster");
        Assert.Equal(24, Life(game));
    }

    [Fact]
    public void Alert_Heedbonder_counts_the_vigilant_at_your_end_step()
    {
        var game = Start();
        Cast(game, "Alert Heedbonder");
        Put(game, "Serra Angel");
        Put(game, "Serra Angel", P1);
        Put(game, Bear, P0);
        Begin(game, Step.End);
        Assert.Equal(22, Life(game));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal((22, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Emissary_of_Hope_counts_that_players_artifacts()
    {
        var game = Start();
        var emissary = Ready(game, "Emissary of Hope");
        Put(game, "Ornithopter", P1);
        Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        Put(game, Thing("Rock", "{2}", "Artifact"), P0);
        Assert.True(Has(game, emissary, "Flying"));
        Fight(game, [emissary]);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Benediction_of_Moons_gains_a_life_for_each_player_twice()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var benediction = Cast(game, "Benediction of Moons");
        Assert.Equal((22, Zone.Exile), (Life(game), In(game, benediction)));
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(22, Life(game));
        Dies(game, foe);
        Assert.Equal((24, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, 0, 22)]
    [InlineData(1, 1, 22)]
    [InlineData(0, 2, 20)]
    public void Orims_Prayer_answers_an_attack_on_you(int onMe, int onJace, int life)
    {
        var game = Start();
        Cast(game, "Orim's Prayer");
        var jace = Put(game, "Jace Beleren");
        Next(game, P1);
        var foes = Enumerable.Range(0, 2).Select(_ => Put(game, Creature("Foe"), P1)).ToList();
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [.. foes], foes.ToImmutableDictionary(x => x, x => foes.IndexOf(x) < onMe ? TargetRef.Of(P0) : TargetRef.Of(jace))));
        Settle(game);
        Assert.Equal((life, 2), (Life(game), onMe + onJace));
    }

    [Fact]
    public void Ancestor_Dragon_gains_a_life_for_each_of_your_attackers()
    {
        var game = Start();
        var dragon = Ready(game, "Ancestor Dragon");
        ObjectId bear = Put(game, Bear, P0), foe = Put(game, Bear, P1);
        Fight(game, [dragon, bear]);
        Assert.Equal((22, 13, true), (Life(game), Life(game, P1), Has(game, dragon, "Flying")));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Aetherflux_Reservoir_counts_all_your_spells_of_the_turn()
    {
        var game = Start(new Do("P1"), new Do("P1"));
        Cast(game, "Ornithopter");
        Cast(game, "Aetherflux Reservoir");
        Assert.Equal(20, Life(game));
        Cast(game, "Ornithopter");
        Assert.Equal(23, Life(game));
        Cast(game, "Lightning Bolt", P1);
        Cast(game, "Ornithopter");
        Assert.Equal(27, Life(game));
    }

    [Theory]
    [InlineData(51, true)]
    [InlineData(49, false)]
    public void Aetherflux_Reservoir_fires_for_fifty_life(int life, bool can)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 1, 60), P1);
        var reservoir = Put(game, "Aetherflux Reservoir");
        game.ChangeLife(P0, life - 20, "test");
        if (can) Use(game, reservoir); else Assert.Empty(Abilities(game, reservoir));
        Assert.Equal((can ? 1 : 49, can ? 50 : 0), (Life(game), game.State.Object(foe).Damage));
    }

    [Fact]
    public void Shepherd_of_Heroes_gains_two_for_each_of_the_party()
    {
        var game = Start();
        Put(game, Creature("Rogue", type: "Rogue"), P0);
        Put(game, Creature("Cleric", type: "Cleric"), P0);
        Put(game, Creature("Wizard", type: "Wizard"), P1);
        var shepherd = Cast(game, "Shepherd of Heroes");
        Assert.Equal((24, true), (Life(game), Has(game, shepherd, "Flying")));
    }

    [Fact]
    public void Gerrard_Capashen_reads_their_hand_and_taps_while_attacking()
    {
        var game = Start(new Do("P1|Foe"));
        var gerrard = Ready(game, "Gerrard Capashen");
        Hold(game, 3, P1);
        Hold(game, 1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(20, Life(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(23, Life(game));
        var foe = Put(game, Creature("Foe"), P1);
        Begin(game, Step.Main1);
        Mana(game);
        Assert.Empty(Abilities(game, gerrard));
        Combat(game, Step.BeginCombat, [gerrard]);
        Combat(game, Step.DeclareAttackers, [gerrard]);
        Use(game, gerrard);
        Assert.True(game.State.Object(foe).Tapped);
    }

    [Fact]
    public void Ancestors_Chosen_gains_a_life_for_each_card_in_your_graveyard()
    {
        var game = Start();
        Bury(game, 2);
        Put(game, "Forest", P0, Zone.Graveyard);
        Bury(game, 4, P1);
        var chosen = Cast(game, "Ancestor's Chosen");
        Assert.Equal((23, true), (Life(game), Has(game, chosen, "FirstStrike")));
    }

    [Fact]
    public void Vensers_Journal_keeps_and_counts_your_whole_hand()
    {
        var game = Start();
        Cast(game, "Venser's Journal");
        Hold(game, 9);
        Hold(game, 9, P1);
        Next(game, P1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal((9, 7, 29, 20), (Hand(game), Hand(game, P1), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Essence_Sliver_feeds_the_controller_of_each_sliver()
    {
        var game = Start();
        var essence = Ready(game, "Essence Sliver");
        var theirs = Put(game, Creature("Theirs", type: "Sliver"), P1);
        var bear = Put(game, Bear, P0);
        Fight(game, [essence, bear]);
        Assert.Equal((23, 15), (Life(game), Life(game, P1)));
        Hit(game, theirs, essence, 2);
        Assert.Equal((23, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Grollub_feeds_the_opponent()
    {
        var game = Start();
        var grollub = Cast(game, "Grollub");
        Hit(game, Put(game, Bear, P1), grollub, 2);
        Hit(game, grollub, P1, 1);
        Assert.Equal((20, 21), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Noble_Purpose_gains_all_combat_damage_of_your_creatures()
    {
        var game = Start();
        Cast(game, "Noble Purpose");
        ObjectId one = Put(game, Creature("One", 3, 3), P0), two = Put(game, Creature("Two", 2, 2), P0), foe = Put(game, Creature("Foe", 1, 9), P1);
        Hit(game, one, P1, 1, combat: false);
        Assert.Equal(20, Life(game));
        Fight(game, [one, two], (foe, one));
        Assert.Equal((25, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Sunhome_Enforcer_gains_the_combat_damage_it_deals()
    {
        var game = Start();
        var giant = Ready(game, "Sunhome Enforcer");
        var foe = Put(game, Creature("Foe", 0, 9), P1);
        Use(game, giant);
        Hit(game, giant, foe, 4);
        Assert.Equal(("3/4", 20), (PT(game, giant), Life(game)));
        Fight(game, [giant], (foe, giant));
        Assert.Equal((23, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Lightning Bolt", 0, 23)]
    [InlineData("Lightning Bolt", 1, 20)]
    [InlineData("Prodigal Pyromancer", 0, 20)]
    public void Tamanoa_gains_the_damage_of_your_noncreature_sources(string source, int whose, int life)
    {
        var game = Start(new Do("P1"), new Do("P1"));
        Cast(game, "Tamanoa");
        if (source == "Lightning Bolt") Cast(game, source, new PlayerId(whose)); else Use(game, Put(game, source));
        Assert.Equal((life, source == "Lightning Bolt" ? 17 : 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Pious_Warrior_gains_combat_damage_dealt_to_it()
    {
        var game = Start();
        var warrior = Ready(game, "Pious Warrior");
        var foe = Put(game, Creature("Foe", 4, 9), P1);
        Hit(game, foe, warrior, 1);
        Assert.Equal(20, Life(game));
        Fight(game, [warrior], (foe, warrior));
        Assert.Equal((24, 20, Zone.Graveyard), (Life(game), Life(game, P1), In(game, warrior)));
    }

    [Fact]
    public void Soul_Link_gains_the_damage_the_creature_deals_and_takes()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        var bear = Put(game, Bear, P0);
        Cast(game, "Soul Link");
        Hit(game, foe, bear, 1);
        Assert.Equal(21, Life(game));
        Hit(game, bear, foe, 4);
        Assert.Equal(25, Life(game));
        Hit(game, foe, foe, 2);
        Assert.Equal((29, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Kami_of_the_Honored_Dead_gains_the_damage_and_brings_back_a_spirit()
    {
        var game = Start(new Do("Small Spirit|Large Spirit"));
        ObjectId small = Put(game, Creature("Small Spirit", type: "Spirit", cost: "{5}{W}"), P0, Zone.Graveyard), large = Put(game, Creature("Large Spirit", type: "Spirit", cost: "{6}{W}"), P0, Zone.Graveyard);
        var kami = Cast(game, "Kami of the Honored Dead");
        Assert.True(Has(game, kami, "Flying"));
        Hit(game, Put(game, Bear, P1), kami, 6);
        Assert.Equal((26, Zone.Graveyard, Zone.Hand, Zone.Graveyard), (Life(game), In(game, kami), In(game, small), In(game, large)));
    }

    [Theory]
    [InlineData(1, 21)]
    [InlineData(2, 22)]
    [InlineData(0, 20)]
    public void Amazing_Alliance_gains_a_life_for_each_legendary_attacker(int legends, int life)
    {
        var game = Start();
        Cast(game, "Amazing Alliance");
        var attackers = Enumerable.Range(0, 3).Select(i => Put(game, i < legends ? Creature($"Legend {i}") with { Supertypes = ["Legendary"] } : Bear, P0)).ToArray();
        Put(game, Creature("At Home") with { Supertypes = ["Legendary"] }, P0);
        Fight(game, attackers);
        Assert.Equal((life, 11, "3/3"), (Life(game), Life(game, P1), PT(game, attackers[0])));
    }

    [Fact]
    public void Bloodthirsty_Conqueror_drinks_what_the_opponent_loses()
    {
        var game = Start();
        var vampire = Ready(game, "Bloodthirsty Conqueror");
        Fight(game, [vampire]);
        Assert.Equal((25, 15), (Life(game), Life(game, P1)));
        Loses(game, P1, 2);
        Loses(game, P0, 3);
        Assert.Equal((24, 13, true, true), (Life(game), Life(game, P1), Has(game, vampire, "Flying"), Has(game, vampire, "Deathtouch")));
    }

    [Theory]
    [InlineData(18, true, false)]
    [InlineData(19, true, true)]
    [InlineData(19, false, false)]
    public void Darksteel_Reactor_wins_with_twenty_counters(int had, bool yes, bool won)
    {
        var game = Start(new Do(yes: yes));
        var reactor = Cast(game, "Darksteel Reactor");
        Together(game, reactor);
        Count(game, reactor, "charge", had);
        Assert.Equal((Zone.Battlefield, false), (In(game, reactor), game.State.Over));
        Begin(game, Step.Upkeep);
        Assert.Equal((had + (yes ? 1 : 0), won, won ? P0 : null), (Counters(game, reactor, "charge"), game.State.Over, game.State.Winner));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Glorious_End_ends_the_turn_and_you_at_your_next_end_step(int turnOf)
    {
        var game = Start();
        if (turnOf == 1) Next(game, P1);
        var bear = turnOf == 1 ? Cast(game, Bear, P1, settle: false) : Cast(game, "Lightning Bolt", P1, settle: false);
        var end = Cast(game, "Glorious End");
        Assert.Equal("Exile,Exile", Zones(game, bear, end));
        if (turnOf == 0) Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.False(game.State.Over);
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Glint_Sleeve_Siphoner_stores_energy_and_draws_with_it()
    {
        var game = Start();
        var siphoner = Ready(game, "Glint-Sleeve Siphoner");
        Assert.Equal((1, true), (Energy(game), Has(game, siphoner, "Menace")));
        Begin(game, Step.Upkeep);
        Assert.Equal((1, 0, 20), (Energy(game), Hand(game), Life(game)));
        Fight(game, [siphoner]);
        Assert.Equal(2, Energy(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((0, 1, 19), (Energy(game), Hand(game), Life(game)));
    }

    [Fact]
    public void Stone_Idol_Generator_stores_energy_and_builds_a_construct()
    {
        var game = Start();
        var generator = Cast(game, "Stone Idol Generator");
        ObjectId[] mine = [Put(game, Bear, P0), Put(game, Bear, P0)];
        var foe = Put(game, Bear, P1);
        Fight(game, mine);
        Assert.Equal(2, Energy(game));
        game.Emit(new EnergyChanged(P0, 3));
        Begin(game, Step.Main2);
        Assert.Empty(Abilities(game, generator));
        game.Emit(new EnergyChanged(P0, 1));
        Begin(game, Step.End);
        Assert.Empty(Abilities(game, generator));
        Begin(game, Step.Main2);
        Use(game, generator);
        var idol = Tokens(game).Single();
        Assert.Equal((0, "6/12", true, 0, true), (Energy(game), PT(game, idol.Id), Has(game, idol.Id, "Trample"), Now(game, idol.Id).Colors.Count, Now(game, idol.Id).Subtypes.Contains("Construct")));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal((0, 0), (Energy(game), Energy(game, P1)));
    }

    [Fact]
    public void Shielded_Aether_Thief_stores_energy_by_blocking_and_draws()
    {
        var game = Start();
        Next(game, P1);
        var foe = Put(game, Bear, P1);
        var thief = Cast(game, "Shielded Aether Thief");
        Fight(game, [foe], (thief, foe));
        Assert.Equal((1, 20), (Energy(game), Life(game)));
        game.Emit(new EnergyChanged(P0, 2));
        game.Emit(new SummoningSicknessCleared(P0));
        Use(game, thief);
        Assert.Equal((0, 1, true), (Energy(game), Hand(game), game.State.Object(thief).Tapped));
    }

    [Fact]
    public void Longtusk_Cub_eats_energy()
    {
        var game = Start();
        var cub = Ready(game, "Longtusk Cub");
        Assert.Empty(Abilities(game, cub));
        Fight(game, [cub]);
        Assert.Equal((2, 18), (Energy(game), Life(game, P1)));
        Use(game, cub);
        Assert.Equal((0, "3/3"), (Energy(game), PT(game, cub)));
    }

    [Fact]
    public void Decoction_Module_stores_energy_for_creatures_and_takes_one_back()
    {
        var game = Start(new Do("Foe|Mine"));
        var module = Cast(game, "Decoction Module");
        Enter(game, "Llanowar Elves", P1);
        Cast(game, "Contemplation");
        Assert.Equal(0, Energy(game));
        Put(game, Creature("Foe"), P1);
        var mine = Cast(game, Creature("Mine"));
        Assert.Equal(1, Energy(game));
        Use(game, module);
        Assert.Equal((Zone.Hand, true), (In(game, mine), game.State.Object(module).Tapped));
    }

    [Theory]
    [InlineData("Venomous Fangs", Zone.Graveyard)]
    [InlineData("Sword of Kaldra", Zone.Exile)]
    public void What_the_bearer_damages_suffers_and_not_the_bearer(string attachment, Zone zone)
    {
        var game = Start();
        ObjectId mine = Put(game, Bear, P0), foe = Put(game, Creature("Foe", 1, 30), P1);
        Wear(game, attachment, mine);
        Hit(game, foe, mine, 1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Hit(game, mine, foe, 1);
        Assert.Equal((Zone.Battlefield, zone), (In(game, mine), In(game, foe)));
    }

    [Fact]
    public void Neko_Te_ties_up_what_its_bearer_damages()
    {
        var game = Start();
        ObjectId mine = Put(game, Bear, P0), foe = Put(game, Creature("Foe", 1, 30), P1);
        var claws = Wear(game, "Neko-Te", mine);
        Hit(game, mine, foe, 1);
        Assert.Equal((false, true), (game.State.Object(mine).Tapped, game.State.Object(foe).Tapped));
        Next(game, P1);
        Combat(game, Step.Untap, []);
        Assert.True(game.State.Object(foe).Tapped);
        Dies(game, claws);
        Combat(game, Step.Untap, []);
        Assert.False(game.State.Object(foe).Tapped);
    }

    [Theory]
    [InlineData("Fresh Meat", 3)]
    [InlineData("Caller of the Claw", 2)]
    public void The_dead_of_your_graveyard_are_counted_tokens_where_no_card_is_asked_for(string name, int made)
    {
        var game = Start();
        ObjectId first = Put(game, Bear, P0), second = Put(game, Bear, P0), token = game.CreateCopyToken(Bear, P0), theirs = Put(game, Bear, P1);
        Together(game, first, second, token, theirs);
        // One that has left the graveyard since still was put there.
        Move(game, first, Zone.Exile);
        Cast(game, name);
        Assert.Equal(made, Tokens(game).Count);
    }

    [Fact]
    public void Devotion_counts_no_mana_cost_of_a_face_down_creature_and_a_prototypes_own()
    {
        var game = Start();
        Top(game, Creature("Hidden", cost: "{G}{G}{G}"));
        Use(game, Put(game, "Mastery of the Unseen"));
        CastOtherwise(game, Put(game, "Boulderbranch Golem", P0, Zone.Hand));
        var life = Life(game);
        Cast(game, "Nylea's Disciple");
        Assert.Equal(3, Life(game) - life);
    }

    /// <summary>Casts what it can as soon as the opponent attacks; else as <see cref="Do"/>.</summary>
    sealed class CastsWhenAttacked : IDecisionMaker
    {
        readonly Do _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAction choose
                ? DecisionResponse.Choose(state.Step == Step.DeclareAttackers && state.ActivePlayer == P1 ? Math.Max(0, choose.Options.FindIndex(x => x is CastSpell)) : 0)
                : _rest.Decide(state, decision);
    }

    [Fact]
    public void Glorious_End_stops_an_attack_and_loses_the_next_turn_played_in_full()
    {
        var game = Start(new CastsWhenAttacked());
        for (var i = 0; i < 3; i++) Put(game, "Mountain");
        var end = Put(game, "Glorious End", P0, Zone.Hand);
        Put(game, Creature("Foe", 5, 5), P1);
        game.PlayTurn(P1);
        Assert.Equal((20, Zone.Exile, false), (Life(game), In(game, end), game.State.Over));
        Assert.Single(game.Log, x => x is AttackersDeclared { Attackers.Count: 1 });
        Assert.DoesNotContain(game.Log, x => x is StepBegan { Step: Step.End });
        game.PlayTurn(P0);
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
    }
}
