using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of the cards of parcel 076: equipment that brings its bearer, destruction past regeneration, looking at the top of a library, and returns from graveyard and exile.</summary>
public sealed class Parcel076Tests : CardPlay
{
    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Elf", string cost = "{1}{G}", Zone zone = Zone.Battlefield) =>
        Put(game, Creature(name, power, toughness, type, cost), P0, zone);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Elf", string cost = "{1}{G}", Zone zone = Zone.Battlefield) =>
        Put(game, Creature(name, power, toughness, type, cost), P1, zone);

    static void Shield(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new CountersChanged(id, "regeneration-shield", 1));
    }

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static void Move(Game game, ObjectId id, Zone zone)
    {
        game.MoveToZone(id, zone);
        Settle(game);
    }

    /// <summary>Moves it and leaves what triggers on the stack.</summary>
    static void Moving(Game game, ObjectId id, Zone zone = Zone.Graveyard)
    {
        game.MoveToZone(id, zone);
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
    }

    /// <summary>Casts a permanent and lets it enter, with what triggers then still on the stack.</summary>
    static ObjectId Entering(Game game, string name)
    {
        var id = Cast(game, name, settle: false);
        while (In(game, id) == Zone.Stack) ResolveTop(game);
        Assert.NotEmpty(game.State.Stack);
        return id;
    }

    static ObjectId Ready(Game game, string name)
    {
        var id = Cast(game, name);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    /// <summary>Puts these on top of a library, the first on top of all.</summary>
    static ObjectId[] Deck(Game game, PlayerId of, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, of)).Reverse()];

    static ObjectId[] Deck(Game game, params CardDefinition[] cards) => Deck(game, P0, cards);

    static CardDefinition Junk(string name = "Junk") => Thing(name, "{1}{R}", "Sorcery");

    static CardDefinition[] Times(int count, CardDefinition card) => [.. Enumerable.Repeat(card, count)];

    /// <summary>The names of the cards on top of a library.</summary>
    static string OnTop(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.Take(count).Select(x => game.State.Object(x).Card.Name));

    static string AtBottom(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string InHand(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string Kinds(Game game, PlayerId? of = null) => string.Join(",", Tokens(game, of).Select(x => x.Card.Name));

    static bool Is(Game game, ObjectId id, string type) => Now(game, id).Subtypes.Contains(type) || Now(game, id).Types.Contains(type);

    /// <summary>Casts a card face down for {3} and turns it up for its morph or disguise cost.</summary>
    static ObjectId FaceDown(Game game, string name)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Pool(game, "{3}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -3), P0);
        Settle(game);
        Assert.Equal((true, "2/2"), (game.State.Object(card).FaceDown, PT(game, card)));
        return card;
    }

    static void TurnUp(Game game, ObjectId card, string cost, bool settle = true)
    {
        foreach (var less in TooLittle(cost))
        {
            Pool(game, less);
            Assert.DoesNotContain(game.LegalActions(P0), x => x is TurnFaceUp);
        }
        Pool(game, cost);
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == card), P0);
        if (settle) Settle(game); else game.CheckStateAndTriggers();
        Assert.False(game.State.Object(card).FaceDown);
    }

    static ObjectId CastFor(Game game, ObjectId card, string mana, bool settle = true)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        if (settle) Settle(game);
        return card;
    }

    [Theory]
    [InlineData(false, "4/2")]
    [InlineData(true, "2/2")]
    public void Sting_gets_a_hone_counter_for_each_creature_of_the_opponent(bool few, string looks)
    {
        var game = Start(new Do(few ? "P1" : "P1|Mine", few: few));
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Foe(game); Foe(game); Put(game, "Plains", P1);
        var sting = Play(game, "Sting, Bilbo's Sword", "{2}");
        Assert.Equal((2, looks, few ? null : mine), (Counters(game, sting, "hone"), PT(game, mine), On(game, sting)));
        game.MoveToZone(mine, Zone.Hand);
        Pay(game, sting, "{3}", "equip");
        Assert.Equal((other, "4/2"), (On(game, sting), PT(game, other)));
        Count(game, sting, "hone", -1);
        Assert.Equal("3/2", PT(game, other));
    }

    [Fact]
    public void Sting_can_be_cast_in_the_opponents_turn()
    {
        var game = Start();
        var (sting, spike) = (Put(game, "Sting, Bilbo's Sword", P0, Zone.Hand), Put(game, "Barbed Spike", P0, Zone.Hand));
        Next(game, P1);
        Assert.Equal((true, false), (CanCast(game, sting), CanCast(game, spike)));
    }

    [Fact]
    public void Pre_War_Formalwear_returns_a_cheap_creature_and_is_worn_by_it()
    {
        var game = Start(new Do("Dear|Cheap|Other"));
        var (cheap, dear, other) = (Mine(game, "Cheap", cost: "{2}{G}", zone: Zone.Graveyard), Mine(game, "Dear", cost: "{3}{G}", zone: Zone.Graveyard), Mine(game, "Other"));
        var wear = Play(game, "Pre-War Formalwear", "{2}{W}");
        Assert.Equal(("Battlefield,Graveyard", cheap, "4/4", true, false), (Zones(game, cheap, dear), On(game, wear), PT(game, cheap), Has(game, cheap, "Vigilance"), Has(game, other, "Vigilance")));
        game.MoveToZone(cheap, Zone.Exile);
        Pay(game, wear, "{3}", "equip");
        Assert.Equal((other, "4/4"), (On(game, wear), PT(game, other)));
    }

    [Theory]
    [InlineData("Barbed Spike", "{1}{W}", "{2}", "2/1 Colorless Artifact Creature Thopter", "Flying", "3/2")]
    [InlineData("HYDRA Disintegrator", "{4}{B}", "{4}", "5/4 Black Creature Villain", "Menace", "5/5")]
    [InlineData("Auxiliary Boosters", "{4}{W}", "{3}", "3/4 Colorless Artifact Creature Robot", "Flying", "3/4")]
    public void It_makes_its_own_bearer(string name, string cost, string equip, string looks, string keyword, string other)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, name, cost);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal((looks, true, token), (Looks(game, token), Has(game, token, keyword), On(game, it)));
        Pay(game, it, equip, "equip");
        Assert.Equal((mine, other, name == "Auxiliary Boosters"), (On(game, it), PT(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData("Barbed Spike", "1/1", true)]
    [InlineData("HYDRA Disintegrator", "2/1", true)]
    [InlineData("Auxiliary Boosters", "2/2", false)]
    public void The_bearer_comes_though_the_equipment_is_gone(string name, string looks, bool own)
    {
        var game = Start();
        var it = Entering(game, name);
        Move(game, it, Zone.Graveyard);
        Settle(game);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal((looks, own), (PT(game, token), Has(game, token, "Flying") || Has(game, token, "Menace")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nascent_Metamorph_copies_the_opponents_first_creature_card_for_the_turn(bool blocks)
    {
        var game = Start();
        var foe = Foe(game, toughness: 9);
        var it = Play(game, "Nascent Metamorph", "{1}{U}");
        var cards = Deck(game, P1, Junk("One"), Named("Serra Angel"), Junk("Three"));
        var count = Library(game, P1);
        if (blocks)
        {
            Next(game, P1);
            Attack(game, foe);
            Block(game, (it, foe));
        }
        else
            Attack(game, it);
        Assert.Equal(("4/4 White Creature Angel", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.Equal((count, "Three", "One,Serra Angel"), (Library(game, P1), OnTop(game, 1, P1), AtBottom(game, 2, P1)));
        Next(game, blocks ? P0 : P1);
        Assert.Equal("1/1 Blue Creature Shapeshifter", Looks(game, it));
    }

    [Fact]
    public void Nascent_Metamorph_stays_itself_if_there_is_no_creature_card()
    {
        var game = Start();
        var it = Put(game, "Nascent Metamorph");
        Top(game, "Serra Angel", P0);
        Attack(game, it);
        Assert.Equal(("1/1 Blue Creature Shapeshifter", 40), (Looks(game, it), Library(game, P1)));
    }

    [Fact]
    public void Xolatoyac_floods_a_land_for_as_long_as_the_counter_lies_on_it()
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var it = Play(game, "Xolatoyac, the Smiling Flood", "{4}{G}{U}");
        Assert.Equal((1, "Colorless Land Island Plains", "UW"), (Counters(game, land, "flood"), Looks(game, land), TapsFor(game, land)));
        Fight(game, [it]);
        Assert.Equal((2, 14), (Counters(game, land, "flood"), Life(game, P1)));
        Move(game, it, Zone.Hand);
        Next(game, P1);
        Assert.Equal("UW", TapsFor(game, land));
        Count(game, land, "flood", -2);
        Assert.Equal("W", TapsFor(game, land));
        Count(game, land, "flood", 1);
        Assert.Equal("W", TapsFor(game, land));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Xolatoyac_untaps_what_you_control_with_a_counter_in_your_end_step(int whose, bool tapped)
    {
        var game = Start();
        Put(game, "Xolatoyac, the Smiling Flood");
        ObjectId[] all = [Mine(game), Put(game, "Forest"), Mine(game, "Bare"), Foe(game)];
        foreach (var id in all) game.Emit(new Tapped(id));
        Count(game, all[0], "+1/+1", 1);
        Count(game, all[1], "charge", 1);
        Count(game, all[3], "+1/+1", 1);
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal([tapped, tapped, true, true], all.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Curious_Colossus_makes_cowards_of_the_opponents_creatures_for_good()
    {
        var game = Start();
        var (angel, elf, mine) = (Put(game, "Serra Angel", P1), Foe(game, "Elf", 3, 3), Mine(game));
        Count(game, elf, "+1/+1", 1);
        var it = Play(game, "Curious Colossus", "{5}{W}{W}");
        var later = Enter(game, "Serra Angel", P1);
        Move(game, it, Zone.Hand);
        Next(game, P1);
        Assert.Equal(("1/1 White Creature Angel Coward", false, false), (Looks(game, angel), Has(game, angel, "Flying"), Has(game, angel, "Vigilance")));
        Assert.Equal(("2/2 Green Creature Coward Elf", "2/2 Green Creature Elf", "4/4", true), (Looks(game, elf), Looks(game, mine), PT(game, later), Has(game, later, "Flying")));
    }

    [Theory]
    [InlineData("Mine", 1, 0, 2, "4/4 Green Creature Bear Elf")]
    [InlineData("Mine", 0, 0, 0, "4/4 Green Creature Bear Elf")]
    [InlineData("", 2, 0, 2, "2/2 Green Creature Elf")]
    [InlineData("Mine", 2, 1, 0, "2/2 Green Creature Elf")]
    public void Beorn_makes_a_bear_and_draws_two_for_three_bears(string wants, int bears, int whose, int drawn, string looks)
    {
        var game = Start(new Do(wants, few: true));
        var mine = Mine(game);
        for (var i = 0; i < bears; i++) Put(game, Bear, P0);
        var foe = Foe(game, type: "Bear");
        var it = Play(game, "Beorn the Fierce", "{3}{G}{G}");
        Assert.Equal(("6/6", true, "2/2"), (PT(game, it), Has(game, it, "Trample"), PT(game, foe)));
        Begin(game, Step.BeginCombat, new PlayerId(whose));
        Assert.Equal((looks, looks.Contains("Bear"), drawn), (Looks(game, mine), Has(game, mine, "Trample"), Hand(game)));
        Move(game, it, Zone.Hand);
        Next(game, P1);
        Assert.Equal((looks.Contains("Bear"), "2/2"), (Is(game, mine, "Bear"), PT(game, mine)));
    }

    [Theory]
    [InlineData(0, 1, 3)]
    [InlineData(2, 3, 5)]
    public void Jenova_makes_a_mutant_as_strong_as_her_and_draws_as_it_dies(int more, int counters, int drawn)
    {
        var game = Start(new Do("Jenova, Ancient Calamity|Mine"));
        var mine = Mine(game);
        var it = Play(game, "Jenova, Ancient Calamity", "{2}{B}{G}");
        Count(game, it, "+1/+1", more);
        Begin(game, Step.BeginCombat);
        Assert.Equal((counters, "Creature Elf Mutant", more), (Counters(game, mine), Looks(game, mine).Split(' ', 3)[2], Counters(game, it)));
        Dies(game, mine);
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(0, 0, "Mutant", 2)]
    [InlineData(0, 0, "Elf", 0)]
    [InlineData(1, 0, "Mutant", 0)]
    [InlineData(0, 1, "Mutant", 0)]
    public void Jenova_draws_for_a_mutant_of_yours_in_your_turn(int whose, int turn, string type, int drawn)
    {
        var game = Start();
        Put(game, "Jenova, Ancient Calamity");
        var mutant = whose == 0 ? Mine(game, type: type) : Foe(game, type: type);
        if (turn == 1) Next(game, P1);
        Dies(game, mutant);
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Jenova_gone_in_response_still_gives_counters_for_the_power_she_had()
    {
        var game = Start(new Do("Mine"));
        var (mine, it) = (Mine(game), Put(game, "Jenova, Ancient Calamity"));
        Count(game, it, "+1/+1", 2);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Move(game, it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((3, true), (Counters(game, mine), Is(game, mine, "Mutant")));
    }

    [Theory]
    [InlineData(false, Zone.Exile)]
    [InlineData(true, Zone.Graveyard)]
    public void Cyclopean_Giant_turns_a_land_into_a_swamp_and_is_exiled(bool gone, Zone zone)
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var it = Play(game, "Cyclopean Giant", "{2}{B}{B}");
        Assert.Equal("4/2", PT(game, it));
        Moving(game, it);
        if (gone) game.MoveToZone(land, Zone.Hand);
        Settle(game);
        Assert.Equal(zone, In(game, it));
        if (gone) return;
        Next(game, P1);
        Assert.Equal(("Colorless Land Swamp", "B"), (Looks(game, land), TapsFor(game, land)));
    }

    [Fact]
    public void Wave_of_Terror_destroys_each_creature_of_the_mana_value_of_its_age()
    {
        var game = Start();
        ObjectId[] all = [Foe(game, "One", cost: "{G}"), Mine(game, "Own", cost: "{R}"), Foe(game, "Two"), Foe(game, "Three", cost: "{2}{G}")];
        Shield(game, all);
        var wave = Play(game, "Wave of Terror", "{2}{B}");
        Pool(game, "{1}");
        Begin(game, Step.Upkeep);
        Assert.Equal((1, 0), (Counters(game, wave, "age"), game.P0().Pool.Total));
        Begin(game, Step.Draw, P1);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, all));
        Begin(game, Step.Draw);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, all));
        Pool(game, "{2}");
        Begin(game, Step.Upkeep);
        Begin(game, Step.Draw);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, [.. all, wave]));
        Pool(game, "{2}");
        Begin(game, Step.Upkeep);
        Begin(game, Step.Draw);
        Assert.Equal("Battlefield,Graveyard", Zones(game, all[3], wave));
    }

    [Fact]
    public void Magus_of_the_Abyss_has_each_player_choose_a_creature_of_theirs_to_lose()
    {
        var game = Start(new Do("Big|Mine"), new Do("Ornithopter|Small"));
        ObjectId[] theirs = [Foe(game, "Big", 6, 6), Foe(game, "Small"), Put(game, "Ornithopter", P1)];
        var mine = Mine(game);
        Shield(game, [.. theirs, mine]);
        var it = Play(game, "Magus of the Abyss", "{3}{B}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, [.. theirs, mine, it]));
        Begin(game, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield", Zones(game, theirs[0], theirs[2], mine, it));
        Begin(game, Step.Upkeep);
        Assert.Equal("Battlefield,Graveyard", Zones(game, theirs[0], it));
    }

    [Fact]
    public void Serenity_destroys_all_artifacts_and_enchantments_itself_among_them_in_your_upkeep()
    {
        var game = Start();
        ObjectId[] all = [Put(game, "Ornithopter", P1), Put(game, "Bonesplitter"), Put(game, "Island Sanctuary", P1), Mine(game), Put(game, "Plains", P1)];
        Shield(game, all[0]);
        var it = Play(game, "Serenity", "{1}{W}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, it), In(game, all[0])));
        Begin(game, Step.Upkeep);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Graveyard", Zones(game, [.. all, it]));
    }

    [Theory]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Exile, false)]
    public void Child_of_Alara_takes_all_nonland_permanents_with_it_when_it_dies(Zone to, bool destroyed)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Put(game, "Sol Ring", P1), Put(game, "Serenity"), Put(game, "Jace Beleren", P1), Put(game, "Plains", P1), Put(game, "Forest")];
        Shield(game, all[0], all[1]);
        game.Emit(new Tapped(all[6]));
        var it = Play(game, "Child of Alara", "{W}{U}{B}{R}{G}");
        Assert.True(Has(game, it, "Trample"));
        Move(game, it, to);
        Assert.Equal(string.Join(",", Enumerable.Repeat(destroyed ? "Graveyard" : "Battlefield", 5)) + ",Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Dark_Hatchling_destroys_a_nonblack_creature_past_regeneration()
    {
        var game = Start(new Do("Black|Green"));
        var (black, green) = (Foe(game, "Black", cost: "{B}"), Foe(game, "Green"));
        Shield(game, green);
        var it = Play(game, "Dark Hatchling", "{4}{B}{B}");
        Assert.Equal(("Battlefield,Graveyard", true), (Zones(game, black, green), Has(game, it, "Flying")));
    }

    [Fact]
    public void Skinthinner_turned_up_destroys_a_nonblack_creature_past_regeneration()
    {
        var game = Start(new Do("Black|Green"));
        var (black, green) = (Foe(game, "Black", cost: "{B}"), Foe(game, "Green"));
        Shield(game, green);
        var up = Play(game, "Skinthinner", "{1}{B}");
        Move(game, up, Zone.Hand);
        var it = FaceDown(game, "Skinthinner");
        Assert.Equal("Battlefield,Battlefield", Zones(game, black, green));
        TurnUp(game, it, "{3}{B}{B}");
        Assert.Equal(("Battlefield,Graveyard", "2/1"), (Zones(game, black, green), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Parallax_Dementia_destroys_its_creature_as_it_leaves(bool fades)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Shield(game, foe);
        var it = Play(game, "Parallax Dementia", "{1}{B}");
        Assert.Equal(("5/4", 1), (PT(game, foe), Counters(game, it, "fade")));
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((0, "Battlefield,Battlefield"), (Counters(game, it, "fade"), Zones(game, it, foe)));
        if (fades) Begin(game, Step.Upkeep); else Move(game, it, Zone.Hand);
        Assert.Equal((fades ? Zone.Graveyard : Zone.Hand, Zone.Graveyard), (In(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Exile)]
    public void Phyrexian_Bloodstock_destroys_a_white_creature_however_it_leaves(Zone to)
    {
        var game = Start(new Do("Green|White"));
        var (white, green) = (Foe(game, "White", cost: "{W}"), Foe(game, "Green"));
        Shield(game, white);
        var it = Play(game, "Phyrexian Bloodstock", "{4}{B}");
        Assert.Equal(Zone.Battlefield, In(game, white));
        Move(game, it, to);
        Assert.Equal("Graveyard,Battlefield", Zones(game, white, green));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Big_Game_Hunter_destroys_a_creature_of_power_four_also_out_of_madness(bool mad)
    {
        var game = Start(new Do("Small|Large"));
        var (small, large) = (Foe(game, "Small", 3, 9), Foe(game, "Large", 4, 1));
        Shield(game, large);
        ObjectId it;
        if (mad)
        {
            it = Put(game, "Big Game Hunter", P0, Zone.Hand);
            Use(game, Put(game, "Wild Mongrel"), "discard");
            Assert.Equal(19, game.P0().Pool.Total);
        }
        else
            it = Play(game, "Big Game Hunter", "{1}{B}{B}");
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, small, large, it));
    }

    [Fact]
    public void Abu_Jafar_takes_all_he_fought_with_him()
    {
        var game = Start();
        ObjectId[] foes = [Foe(game, "A", 2, 9), Foe(game, "B", 2, 9), Foe(game, "C", 2, 9)];
        Shield(game, foes);
        var it = Play(game, "Abu Ja'far", "{W}");
        Fight(game, [it], (foes[0], it), (foes[1], it));
        Assert.Equal("Graveyard,Graveyard,Battlefield,Graveyard", Zones(game, [.. foes, it]));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Abu_Jafar_blocking_destroys_the_attacker_he_blocked(bool blocks, Zone zone)
    {
        var game = Start();
        var (a, b) = (Foe(game, "A", 2, 9), Foe(game, "B", 2, 9));
        var it = Put(game, "Abu Ja'far");
        Next(game, P1);
        if (blocks) Fight(game, [a, b], (it, a));
        else
        {
            Fight(game, [a, b]);
            Dies(game, it);
        }
        Assert.Equal((zone, Zone.Battlefield, Zone.Graveyard, blocks ? 18 : 16), (In(game, a), In(game, b), In(game, it), Life(game)));
    }

    [Fact]
    public void Spreading_Plague_destroys_all_that_share_a_color_with_the_newcomer()
    {
        var game = Start();
        var it = Play(game, "Spreading Plague", "{4}{B}");
        var green = Enter(game, "Llanowar Elves", P1);
        ObjectId[] all = [green, Enter(game, "Serra Angel", P1), Enter(game, "Ornithopter"), Enter(game, "Ornithopter")];
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, all));
        Shield(game, green);
        var both = Cast(game, Creature("Both", cost: "{G}{W}"));
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, [.. all, both, it]));
    }

    [Theory]
    [InlineData("Foe", Zone.Graveyard)]
    [InlineData("Other", Zone.Battlefield)]
    public void Spinal_Graft_breaks_when_the_creature_is_targeted(string aimed, Zone zone)
    {
        var game = Start(new Do("Foe"), new Do(aimed));
        var foe = Foe(game);
        Foe(game, "Other");
        Shield(game, foe);
        var it = Play(game, "Spinal Graft", "{1}{B}");
        Assert.Equal(("5/5", Zone.Battlefield), (PT(game, foe), In(game, foe)));
        Cast(game, "Giant Growth", P1);
        Assert.Equal((zone, zone), (In(game, foe), In(game, it)));
    }

    [Theory]
    [InlineData("Sliver", 0, Zone.Graveyard)]
    [InlineData("Elf", 0, Zone.Battlefield)]
    [InlineData("Sliver", 1, Zone.Graveyard)]
    public void Toxin_Sliver_makes_the_combat_damage_of_every_sliver_deadly(string type, int whose, Zone zone)
    {
        var game = Start();
        var (mine, foe) = whose == 0 ? (Mine(game, "Biter", 1, 9, type), Foe(game, "Bitten", 1, 9)) : (Mine(game, "Bitten", 1, 9), Foe(game, "Biter", 1, 9, type));
        var (biter, bitten) = whose == 0 ? (mine, foe) : (foe, mine);
        Shield(game, bitten);
        Play(game, "Toxin Sliver", "{3}{B}");
        Hit(game, biter, bitten, 1);
        Assert.Equal(Zone.Battlefield, In(game, bitten));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((zone, Zone.Battlefield), (In(game, bitten), In(game, biter)));
    }

    [Fact]
    public void Suleimans_Legacy_destroys_djinns_and_efreets_there_and_coming()
    {
        var game = Start();
        ObjectId[] all = [Foe(game, type: "Djinn"), Mine(game, type: "Efreet"), Foe(game)];
        Shield(game, all);
        var it = Play(game, "Suleiman's Legacy", "{R}{W}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, [.. all, it]));
        ObjectId[] later = [Cast(game, Creature("D", type: "Djinn")), Foe(game, "E", type: "Efreet"), Cast(game, Creature("F"))];
        Settle(game);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, later));
    }

    [Fact]
    public void Fatal_Mutation_destroys_its_creature_as_it_is_turned_up()
    {
        var game = Start(new Do("Exalted Angel"));
        var angel = FaceDown(game, "Exalted Angel");
        var it = Play(game, "Fatal Mutation", "{B}");
        Assert.Equal((angel, Zone.Battlefield), (On(game, it), In(game, angel)));
        Shield(game, angel);
        TurnUp(game, angel, "{2}{W}{W}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, angel, it));
    }

    [Theory]
    [InlineData("Dear|Cheap", false, 3)]
    [InlineData("", false, 2)]
    [InlineData("Dear|Cheap", true, 0)]
    public void General_Leo_returns_a_cheap_creature_and_grows_for_each_of_yours(string wants, bool gone, int counters)
    {
        var game = Start(new Do(wants, few: true));
        var (cheap, dear) = (Mine(game, "Cheap", cost: "{2}{G}", zone: Zone.Graveyard), Mine(game, "Dear", cost: "{3}{G}", zone: Zone.Graveyard));
        Mine(game); Foe(game);
        ObjectId it;
        if (gone)
        {
            it = Entering(game, "General Leo Cristophe");
            Move(game, cheap, Zone.Exile);
            Settle(game);
        }
        else
            it = Play(game, "General Leo Cristophe", "{4}{W}");
        Assert.Equal((counters, counters == 3 ? Zone.Battlefield : gone ? Zone.Exile : Zone.Graveyard, Zone.Graveyard), (Counters(game, it), In(game, cheap), In(game, dear)));
    }

    [Fact]
    public void Smile_at_Death_returns_two_weak_creatures_with_a_counter_each()
    {
        var game = Start(new Do("Strong|Tiny|Small", few: true));
        ObjectId[] all = [Mine(game, "Strong", 3, zone: Zone.Graveyard), Mine(game, "Tiny", 1, 1, zone: Zone.Graveyard), Mine(game, "Small", zone: Zone.Graveyard), Mine(game, "More", zone: Zone.Graveyard), Mine(game, "Tiny there", 1, 1)];
        Play(game, "Smile at Death", "{3}{W}{W}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(Zone.Graveyard, In(game, all[1]));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Graveyard", "2/2", "3/3", "1/1"), (Zones(game, all[..4]), PT(game, all[1]), PT(game, all[2]), PT(game, all[4])));
    }

    [Theory]
    [InlineData("Grunt|Eagle|Priest", 2, "Graveyard,Battlefield,Battlefield")]
    [InlineData("Celestial Gatekeeper|Priest", 2, "Graveyard,Graveyard,Battlefield")]
    [InlineData("", 0, "Graveyard,Graveyard,Graveyard")]
    public void Celestial_Gatekeeper_is_exiled_and_returns_birds_and_clerics(string wants, int targets, string zones)
    {
        var game = Start(new Do(wants, few: true));
        ObjectId[] cards = [Mine(game, "Grunt", zone: Zone.Graveyard), Mine(game, "Eagle", type: "Bird", zone: Zone.Graveyard), Mine(game, "Priest", type: "Cleric", zone: Zone.Graveyard)];
        var it = Play(game, "Celestial Gatekeeper", "{3}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Moving(game, it);
        Assert.Equal(targets, game.State.Stack[^1].Targets.Count);
        Settle(game);
        Assert.Equal((zones, Zone.Exile), (Zones(game, cards), In(game, it)));
    }

    [Theory]
    [InlineData(12, Zone.Graveyard, true)]
    [InlineData(13, Zone.Graveyard, false)]
    [InlineData(0, Zone.Exile, false)]
    public void Getaway_Barrel_lets_a_creature_out_of_the_top_thirteen_cards(int above, Zone to, bool found)
    {
        var game = Start();
        var deep = Top(game, Creature("Hidden"));
        for (var i = 0; i < above; i++) Top(game, Junk());
        var it = Play(game, "Getaway Barrel", "{3}{R}");
        var count = Library(game);
        Move(game, it, to);
        Assert.Equal((found ? Zone.Battlefield : Zone.Library, count - (found ? 1 : 0)), (In(game, deep), Library(game)));
        Assert.Equal(to == Zone.Exile ? "Hidden" : found ? "Forest" : "Hidden", OnTop(game, 1));
        Assert.Equal(to == Zone.Graveyard ? "Junk" : "Forest", AtBottom(game, 1));
    }

    [Fact]
    public void Getaway_Barrel_lets_out_only_one()
    {
        var game = Start();
        Deck(game, Creature("One"), Creature("Two"), Creature("Three"));
        Dies(game, Put(game, "Getaway Barrel"));
        Assert.Equal((1, 42), (game.State.Battlefield.Count(), Library(game)));
    }

    [Fact]
    public void Lord_of_the_Void_exiles_seven_cards_and_takes_a_creature_among_them()
    {
        var game = Start(new Do("Good"));
        var cards = Deck(game, P1, [Junk(), Creature("Bad"), Junk(), Junk(), Junk(), Junk(), Creature("Good"), Creature("Eighth")]);
        var it = Play(game, "Lord of the Void", "{4}{B}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal(("Exile,Exile,Exile,Exile,Exile,Exile,Battlefield,Library", P0, P1, 13), (Zones(game, cards), Whose(game, cards[6]), game.State.Object(cards[6]).Owner, Life(game, P1)));
        Hit(game, it, P1, 1, false);
        Assert.Equal(Zone.Library, In(game, cards[7]));
    }

    [Theory]
    [InlineData(true, "Forest", "")]
    [InlineData(false, "", "Treasure")]
    public void Patient_Naturalist_mills_a_land_into_the_hand_or_makes_a_treasure(bool land, string hand, string tokens)
    {
        var game = Start();
        var old = Put(game, "Plains", P0, Zone.Graveyard);
        Deck(game, Junk(), land ? Named("Forest") : Junk(), Junk());
        Play(game, "Patient Naturalist", "{2}{G}");
        Assert.Equal((hand, tokens, land ? 3 : 4, Zone.Graveyard), (InHand(game), Kinds(game), game.P0().Graveyard.Count, In(game, old)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mistmoon_Griffin_brings_back_the_top_creature_card_of_the_graveyard(bool gone)
    {
        var game = Start(new Do("First"));
        ObjectId[] cards = [Mine(game, "First", zone: Zone.Graveyard), Mine(game, "Second", zone: Zone.Graveyard), Put(game, Junk(), P0, Zone.Graveyard)];
        var it = Play(game, "Mistmoon Griffin", "{3}{W}");
        Assert.True(Has(game, it, "Flying"));
        Moving(game, it);
        if (gone) game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(("Graveyard,Battlefield,Graveyard", gone ? Zone.Hand : Zone.Exile), (Zones(game, cards), In(game, it)));
    }

    [Theory]
    [InlineData("Elf|Drazi", 0, Zone.Hand, 2)]
    [InlineData("", 0, Zone.Graveyard, 2)]
    [InlineData("Drazi", 1, Zone.Graveyard, 0)]
    public void Spawnbed_Protector_returns_an_eldrazi_and_makes_two_scions(string wants, int whose, Zone zone, int scions)
    {
        var game = Start(new Do(wants, few: true));
        var (elf, drazi) = (Mine(game, "Elf", zone: Zone.Graveyard), Mine(game, "Drazi", type: "Eldrazi", zone: Zone.Graveyard));
        Play(game, "Spawnbed Protector", "{7}");
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal((Zone.Graveyard, zone, scions), (In(game, elf), In(game, drazi), Tokens(game).Count));
        if (scions == 0) return;
        var scion = Tokens(game)[0].Id;
        Assert.Equal("1/1 Colorless Creature Eldrazi Scion", Looks(game, scion));
        Pool(game, "");
        game.Take(Abilities(game, scion).Single(), P0);
        Settle(game);
        Assert.Equal((1, 1, 0), (Tokens(game).Count, game.P0().Pool.Total, Colors.All.Sum(x => game.P0().Pool.Of(x))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cavalier_of_Gales_draws_three_puts_two_back_and_is_shuffled_away(bool gone)
    {
        var asked = new Asked(new Do("A|B"));
        var game = Start(asked);
        Deck(game, Junk("A"), Junk("B"), Junk("C"));
        var it = Play(game, "Cavalier of Gales", "{2}{U}{U}{U}");
        Assert.Equal(("C", 42, true, true), (InHand(game), Library(game), OnTop(game, 2) is "A,B" or "B,A", Has(game, it, "Flying")));
        Moving(game, it);
        if (gone) game.MoveToZone(it, Zone.Exile);
        asked.Prompts.Clear();
        Settle(game);
        Assert.Equal((gone ? Zone.Exile : Zone.Library, gone ? 42 : 43), (In(game, it), Library(game)));
        Assert.Contains(asked.Prompts, x => x.Contains("scry", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Gustha_Ebbasdotter_draws_for_your_first_spell_in_each_turn_of_the_opponent()
    {
        var game = Start(new Do("P1|A|B"));
        Deck(game, Junk("A"), Junk("B"), Junk("C"));
        var it = Play(game, "Gustha Ebbasdotter", "{3}{U}{U}");
        Assert.True(Has(game, it, "ProtectionFromRed"));
        Cast(game, "Lightning Bolt");
        Assert.Equal(0, Hand(game));
        Next(game, P1);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(0, Hand(game));
        Cast(game, "Lightning Bolt");
        Assert.Equal(("C", true), (InHand(game), OnTop(game, 2) is "A,B" or "B,A"));
        Cast(game, "Lightning Bolt");
        Assert.Equal("C", InHand(game));
        Next(game, P0);
        Next(game, P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(null, "Sawtooth Loon")]
    [InlineData("{U}", "Mine")]
    [InlineData("{W}", "Mine")]
    [InlineData("{G}", "Sawtooth Loon")]
    public void Sawtooth_Loon_returns_a_white_or_blue_creature_and_sifts_two(string color, string returned)
    {
        var game = Start(new Do("A|B|Foe|Mine|Sawtooth Loon"));
        Deck(game, Junk("A"), Junk("B"));
        Foe(game, cost: "{W}");
        if (color is not null) Mine(game, cost: color);
        Play(game, "Sawtooth Loon", "{2}{W}{U}");
        Assert.Equal((returned, 42, "A,B", 1), (InHand(game), Library(game), AtBottom(game, 2), On(game, "Foe", P1)));
        Assert.True(Has(game, Put(game, "Sawtooth Loon"), "Flying"));
    }

    [Theory]
    [InlineData("P1|B")]
    [InlineData("P0|B")]
    public void Wu_Spy_puts_one_of_the_top_two_cards_into_the_graveyard(string wants)
    {
        var game = Start(new Do(wants));
        var whose = wants[1] == '0' ? P0 : P1;
        var cards = Deck(game, whose, Junk("A"), Junk("B"), Junk("C"));
        Play(game, "Wu Spy", "{1}{U}");
        Assert.Equal(("Library,Graveyard,Library", "A,C"), (Zones(game, cards), OnTop(game, 2, whose)));
    }

    [Fact]
    public void Organ_Hoarder_keeps_one_of_three_cards()
    {
        var game = Start(new Do("B"));
        var cards = Deck(game, Junk("A"), Junk("B"), Junk("C"), Junk("D"));
        Play(game, "Organ Hoarder", "{3}{U}");
        Assert.Equal("Graveyard,Hand,Graveyard,Library", Zones(game, cards));
    }

    [Theory]
    [InlineData("Four|Three|Two", "Battlefield,Graveyard,Battlefield")]
    [InlineData("Three|Two", "Graveyard,Battlefield,Battlefield")]
    [InlineData("", "Graveyard,Graveyard,Graveyard")]
    public void Technomancer_returns_artifact_creatures_worth_six_or_less(string wants, string zones)
    {
        var game = Start(new Do(wants, few: true));
        var four = Put(game, Thing("Four", "{4}", "Artifact", "Creature"), P0, Zone.Graveyard);
        ObjectId[] no = [Mine(game, zone: Zone.Graveyard), Put(game, "Bonesplitter", P0, Zone.Graveyard)];
        var milled = Deck(game, Thing("Three", "{3}", "Artifact", "Creature"), Junk(), Thing("Two", "{2}", "Artifact", "Creature"), Thing("Below", "{0}", "Artifact", "Creature"));
        Play(game, "Technomancer", "{5}{B}{B}");
        Assert.Equal((zones, "Graveyard,Graveyard,Graveyard,Library"), (Zones(game, four, milled[0], milled[2]), Zones(game, [.. no, milled[1], milled[3]])));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Forum_Familiar_turned_up_returns_another_permanent_and_grows(bool gone)
    {
        var game = Start(new Do("Foe|Forum Familiar|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = FaceDown(game, "Forum Familiar");
        Assert.Contains(Now(game, it).Keywords, x => x.StartsWith("Ward"));
        TurnUp(game, it, "{1}{W}", settle: false);
        if (gone) game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal((gone ? Zone.Graveyard : Zone.Hand, Zone.Battlefield, gone ? "1/1" : "2/2"), (In(game, mine), In(game, foe), PT(game, it)));
    }

    [Theory]
    [InlineData("Foe|Mirkwood Nurturer|Mine", "{2}{G}", Zone.Hand, "4/3")]
    [InlineData("", "{2}{U}", Zone.Battlefield, "3/2")]
    public void Mirkwood_Nurturer_grows_if_it_returned_something(string wants, string mana, Zone zone, string looks)
    {
        var game = Start(new Do(wants, few: true));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Mirkwood Nurturer", mana);
        Assert.Equal((zone, Zone.Battlefield, looks), (In(game, mine), In(game, foe), PT(game, it)));
    }

    [Theory]
    [InlineData("Soldier", 1, 1, 0)]
    [InlineData("Mine", 2, 0, 1)]
    [InlineData("Forest", 2, 0, 0)]
    public void Sunpearl_Kirin_draws_a_card_for_a_token_returned(string wants, int soldiers, int drawn, int returned)
    {
        var game = Start(new Do("Sunpearl Kirin|" + wants, few: true));
        Mine(game);
        Cast(game, "Raise the Alarm");
        game.Emit(new Tapped(Put(game, "Forest")));
        var it = Play(game, "Sunpearl Kirin", "{1}{W}");
        Assert.Equal((soldiers, drawn + returned, returned, true, true), (Tokens(game).Count, Hand(game), InHand(game) == "Mine" ? 1 : 0, Has(game, it, "Flash"), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Forest|Pixie|Foe|Mine", Zone.Hand, "2/2")]
    [InlineData("", Zone.Battlefield, "1/1")]
    public void Nurturing_Pixie_returns_a_non_faerie_nonland_permanent_and_grows(string wants, Zone zone, string looks)
    {
        var game = Start(new Do(wants, few: true));
        var (mine, foe) = (Mine(game), Foe(game));
        ObjectId[] no = [Mine(game, "Pixie", type: "Faerie"), Put(game, "Forest"), foe];
        game.Emit(new Tapped(no[1]));
        var it = Play(game, "Nurturing Pixie", "{W}");
        Assert.Equal((zone, "Battlefield,Battlefield,Battlefield", looks, true), (In(game, mine), Zones(game, no), PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Bottled_Cloister_hides_your_hand_in_the_opponents_turn_and_draws_a_card()
    {
        var game = Start();
        ObjectId[] cards = [Put(game, Junk("A"), P0, Zone.Hand), Put(game, Junk("B"), P0, Zone.Hand)];
        var theirs = Put(game, Junk(), P1, Zone.Hand);
        var it = Play(game, "Bottled Cloister", "{4}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("Exile,Exile,Hand", 0, true), (Zones(game, [.. cards, theirs]), Hand(game), cards.All(x => game.State.Object(x).FaceDown)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("A,B,Forest", 1), (InHand(game), Hand(game, P1)));
        Next(game, P1, Step.Upkeep);
        Move(game, it, Zone.Graveyard);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("Exile,Exile", 0), (Zones(game, cards), Hand(game)));
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Foe", 0)]
    [InlineData("", 0)]
    public void Hotshot_Investigators_investigate_if_they_returned_your_creature(string wants, int clues)
    {
        var game = Start(new Do(wants, few: true));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Hotshot Investigators", "{5}{U}");
        Assert.Equal((wants == "Mine" ? Zone.Hand : Zone.Battlefield, wants == "Foe" ? Zone.Hand : Zone.Battlefield, clues), (In(game, mine), In(game, foe), Tokens(game).Count(x => Is(game, x.Id, "Clue"))));
    }

    /// <summary>Answers as another does, but puts cards in the order named.</summary>
    sealed class Orders(string order, IDecisionMaker by) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne { Prompt: var prompt } one && prompt.StartsWith("Choose the card to put")
                ? DecisionResponse.Choose(one.Options.IndexOf(order.Split('|').First(one.Options.Contains)))
                : by.Decide(state, decision);
    }

    [Theory]
    [InlineData(false, "C", "A,B")]
    [InlineData(true, "Forest", "Forest,Forest")]
    public void Pondering_Mage_orders_three_cards_may_shuffle_and_draws(bool shuffles, string drawn, string left)
    {
        var asked = new Asked(new Do(no: shuffles ? null : "shuffle"));
        var game = Start(new Orders("C|A|B", asked));
        Deck(game, Junk("A"), Junk("B"), Junk("C"));
        Play(game, "Pondering Mage", "{3}{U}{U}");
        Assert.Equal("You may shuffle?", Assert.Single(asked.Prompts));
        Assert.Equal((drawn, left), (InHand(game), OnTop(game, 2)));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Architects_of_Will_order_the_top_three_cards_of_a_player(string whose)
    {
        var game = Start(new Orders("C|A|B", new Do(whose)));
        foreach (var player in new[] { P0, P1 }) Deck(game, player, Junk("A"), Junk("B"), Junk("C"), Junk("D"));
        Play(game, "Architects of Will", "{2}{U}{B}");
        Assert.Equal(("C,A,B,D", "A,B,C,D"), whose == "P0" ? (OnTop(game, 4), OnTop(game, 4, P1)) : (OnTop(game, 4, P1), OnTop(game, 4)));
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{U}")]
    [InlineData("{B}")]
    public void Architects_of_Will_can_be_cycled(string mana)
    {
        var game = Start();
        var it = Put(game, "Architects of Will", P0, Zone.Hand);
        Pay(game, it, mana, "cycling");
        Assert.Equal(("Forest", Zone.Graveyard), (InHand(game), In(game, it)));
    }

    [Fact]
    public void Aven_Fateshaper_orders_four_cards_as_it_enters_and_for_mana()
    {
        var game = Start(new Orders("D|C|A|B|Forest", new Do()));
        Deck(game, Junk("A"), Junk("B"), Junk("C"), Junk("D"));
        var it = Play(game, "Aven Fateshaper", "{6}{U}");
        Assert.Equal(("D,C,A,B", true), (OnTop(game, 4), Has(game, it, "Flying")));
        Deck(game, Junk("B"), Junk("A"));
        Pay(game, it, "{4}{U}");
        Assert.Equal(("D,C,A,B,A,B", 0), (OnTop(game, 6), Hand(game)));
    }

    [Fact]
    public void Duskmantle_Seer_gives_each_player_a_card_for_its_mana_value_in_life()
    {
        var game = Start();
        var it = Play(game, "Duskmantle Seer", "{2}{U}{B}");
        Top(game, Creature("Two"));
        Top(game, Creature("Five", cost: "{3}{U}{U}"), P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((0, 0, true), (Hand(game), Hand(game, P1), Has(game, it, "Flying")));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Two", "Five", 18, 15), (InHand(game), InHand(game, P1), Life(game), Life(game, P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Forest,Two", 18, 15), (InHand(game), Life(game), Life(game, P1)));
        Assert.Empty(game.State.ThisTurnEventList.OfType<Drew>());
    }

    [Theory]
    [InlineData(Zone.Library, true)]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Graveyard, false)]
    [InlineData(null, true)]
    public void The_First_Doctor_finds_the_tardis_in_library_or_graveyard(Zone? zone, bool library)
    {
        var game = Start(new Do("TARDIS", yes: library));
        Top(game, Junk("Red herring"));
        if (zone is { } where) Put(game, "TARDIS", P0, where);
        var it = Play(game, "The First Doctor", "{1}{W}{U}");
        Assert.Equal((zone is null ? "" : "TARDIS", "2/2"), (InHand(game), PT(game, it)));
        Assert.Equal(!library, OnTop(game, 1) == "Red herring");
    }

    [Theory]
    [InlineData("Bloodbraid Elf", 1)]
    [InlineData("Serra Angel", 0)]
    public void The_First_Doctor_marks_an_artifact_or_creature_for_a_spell_with_cascade(string spell, int counters)
    {
        var game = Start(new Do("Forest|Sol Ring"));
        ObjectId[] all = [Put(game, "Forest"), Put(game, "Sol Ring", P1), Put(game, "The First Doctor")];
        Cast(game, spell);
        Assert.Equal((0, counters, 0), (Counters(game, all[0]), Counters(game, all[1]), Counters(game, all[2])));
    }

    [Fact]
    public void Captain_Kirk_may_search_the_graveyard_alone()
    {
        var game = Start(new Do("Starship Enterprise|Plains", yes: false));
        Put(game, "Plains", P0, Zone.Graveyard);
        Deck(game, Junk(), Thing("Starship Enterprise", "{5}", "Artifact"));
        Cast(game, "Captain Kirk, Boldly Going");
        Assert.Equal(("Plains", "Junk,Starship Enterprise"), (InHand(game), OnTop(game, 2)));
    }

    [Fact]
    public void Captain_Kirk_finds_a_basic_land_or_the_Enterprise_and_strengthens_spacecraft()
    {
        var game = Start(new Do("Evolving Wilds|Starship Enterprise|Plains"));
        ObjectId[] cards = [Put(game, "Evolving Wilds", P0, Zone.Graveyard), Put(game, "Plains", P0, Zone.Graveyard), Put(game, Thing("Starship Enterprise", "{5}", "Artifact"), P0, Zone.Library)];
        var (ship, ground, foe) = (Mine(game, type: "Spacecraft"), Mine(game), Foe(game, type: "Spacecraft"));
        var it = Play(game, "Captain Kirk, Boldly Going", "{1}{G}{W}{U}");
        Assert.Equal(("5/5", "2/2", "2/2", true, "Starship Enterprise"), (PT(game, ship), PT(game, ground), PT(game, foe), Has(game, it, "Vigilance"), InHand(game)));
        Fight(game, [it]);
        Assert.Equal(("Plains,Starship Enterprise", Zone.Graveyard), (InHand(game), In(game, cards[0])));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sowing_Mycospawn_fetches_a_land_as_it_is_cast_and_kicked_exiles_one(bool kicked)
    {
        var game = Start(new Do("Evolving Wilds|Plains", kicked ? null : "kick"));
        Top(game, Creature("Not this"));
        var (found, plains) = (Put(game, "Evolving Wilds", P0, Zone.Library), Put(game, "Plains", P1));
        var it = Put(game, "Sowing Mycospawn", P0, Zone.Hand);
        Assert.False(Castable(game, it, "{4}"));
        CastFor(game, it, kicked ? "{5}{G}" : "{3}{G}", settle: false);
        Assert.Equal(0, game.P0().Pool.Total);
        game.CheckStateAndTriggers();
        Assert.Equal(kicked ? 3 : 2, game.State.Stack.Count);
        while (game.State.Stack.Count > 1) ResolveTop(game);
        Assert.Equal((Zone.Battlefield, false, kicked ? Zone.Exile : Zone.Battlefield, Zone.Stack), (In(game, found), Tapped(game, found), In(game, plains), In(game, it)));
        Settle(game);
        Assert.Equal("3/3 Colorless Creature Eldrazi Fungus", Looks(game, it));
    }

    [Theory]
    [InlineData("Five|Three|Mine", "Graveyard,Battlefield,Library")]
    [InlineData("Five|Mine", "Graveyard,Battlefield,Library")]
    [InlineData("Mine", "Graveyard,Library,Library")]
    [InlineData("nothing", "Battlefield,Library,Library")]
    public void Birthing_Ritual_trades_a_creature_for_one_a_mana_dearer(string wants, string zones)
    {
        var game = Start(new Do(wants, yes: wants != "nothing"));
        var mine = Mine(game);
        Play(game, "Birthing Ritual", "{1}{G}");
        var cards = Deck(game, Junk(), Creature("Three", cost: wants == "Mine" ? "{3}{G}" : "{2}{G}"), Creature("Five", cost: "{4}{G}"), Junk(), Junk(), Junk(), Junk(), Creature("Three", cost: "{2}{G}"));
        Begin(game, Step.End, P1);
        Assert.Equal((Zone.Battlefield, 48), (In(game, mine), Library(game)));
        Begin(game, Step.End);
        Assert.Equal((zones, "Three"), (Zones(game, mine, cards[1], cards[2]), OnTop(game, 1)));
        Assert.Equal((5, Library(game)), (AtBottom(game, 7).Split(',').Count(x => x == "Junk"), zones.StartsWith("Graveyard,B") ? 47 : 48));
    }

    [Fact]
    public void Birthing_Ritual_does_nothing_without_a_creature()
    {
        var game = Start();
        Put(game, "Birthing Ritual");
        Foe(game);
        Top(game, Creature("One", cost: "{G}"));
        Begin(game, Step.End);
        Assert.Equal("One", OnTop(game, 1));
    }

    [Theory]
    [InlineData("gain", 0, "Weak")]
    [InlineData("lose", 0, "Weak")]
    [InlineData("theirs", 0, "")]
    [InlineData("gain", 1, "")]
    public void Star_Charter_finds_a_weak_creature_if_your_life_changed(string what, int whose, string hand)
    {
        var game = Start(new Do("Strong|Weak"));
        var it = Play(game, "Star Charter", "{3}{W}");
        Assert.True(Has(game, it, "Flying"));
        Deck(game, Creature("Strong", 4), Junk(), Junk(), Creature("Weak", 3), Creature("Weak", 1));
        if (whose == 1) Next(game, P1);
        game.ChangeLife(what == "theirs" ? P1 : P0, what == "lose" ? -1 : 1, "test");
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal((hand, hand == "" ? "Strong" : "Weak", hand == "" ? "Forest,Forest,Forest" : "Junk,Junk,Strong"), (InHand(game), OnTop(game, 1), AtBottom(game, 3)));
    }

    [Theory]
    [InlineData("Unsummon", 1, true)]
    [InlineData("Murder", 1, true)]
    [InlineData("Lightning Bolt", 1, false)]
    [InlineData("Unsummon", 0, false)]
    [InlineData(null, 1, false)]
    public void Sandstalker_Moloch_looks_if_an_opponent_cast_a_blue_or_black_spell(string spell, int by, bool looks)
    {
        var game = Start(new Do("Bonesplitter|Victim"), new Do("Victim"));
        Foe(game, "Victim");
        Deck(game, Junk(), Junk(), Junk(), Named("Bonesplitter"), Junk("Fifth"));
        if (spell is not null) Cast(game, spell, new PlayerId(by));
        var it = Play(game, "Sandstalker Moloch", "{1}{G}{G}");
        Assert.Equal((looks ? "Bonesplitter" : "", looks ? "Fifth" : "Junk", true), (InHand(game), OnTop(game, 1), Has(game, it, "Flash")));
    }

    [Theory]
    [InlineData("Forest", 1, 1)]
    [InlineData("Junk", 1, 2)]
    [InlineData("Forest", 0, 2)]
    public void Contagious_Vorrac_takes_a_land_or_proliferates(string top, int taken, int counters)
    {
        var game = Start(new Do(taken == 0 ? "Mine" : "Mine|Forest", few: true, yes: taken == 1));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Deck(game, Junk(), Junk(), Junk(), top == "Forest" ? Named("Forest") : Junk(), Junk("Fifth"));
        Play(game, "Contagious Vorrac", "{2}{G}");
        Assert.Equal((top == "Forest" && taken == 1 ? "Forest" : "", "Fifth", counters), (InHand(game), OnTop(game, 1), Counters(game, mine)));
    }

    [Theory]
    [InlineData("Pulsar Squadron Ace", "{1}{W}", 5, "Spacecraft", "Right", "1/2")]
    [InlineData("Pulsar Squadron Ace", "{1}{W}", 5, "Artifact", "", "2/3")]
    [InlineData("Pulsar Squadron Ace", "{1}{W}", 6, "Spacecraft", "", "2/3")]
    [InlineData("Rosecot Knight", "{4}{W}", 6, "Artifact", "Right", "3/4")]
    [InlineData("Rosecot Knight", "{4}{W}", 6, "Enchantment", "Right", "3/4")]
    [InlineData("Rosecot Knight", "{4}{W}", 6, "Elf", "", "4/5")]
    [InlineData("Rosecot Knight", "{4}{W}", 7, "Artifact", "", "4/5")]
    public void It_finds_a_card_or_grows(string name, string cost, int at, string kind, string hand, string looks)
    {
        var game = Start();
        var right = kind is "Artifact" or "Enchantment" ? Thing("Right", "{1}", kind) : Thing("Right", "{1}", "Artifact") with { Subtypes = [kind], Types = [kind == "Elf" ? "Creature" : "Artifact"] };
        Deck(game, [.. Times(at - 1, Junk()), right, Junk("Next")]);
        var it = Play(game, name, cost);
        Assert.Equal((hand, looks, name == "Rosecot Knight"), (InHand(game), PT(game, it), Has(game, it, "Vigilance")));
        Assert.Equal((41 + at - (hand == "" ? 0 : 1), at > (name == "Rosecot Knight" ? 6 : 5) ? "Right" : "Next"), (Library(game), OnTop(game, 1)));
    }

    [Theory]
    [InlineData(true, "Right", "Third")]
    [InlineData(false, "", "Junk")]
    public void Trail_of_Crumbs_looks_for_a_permanent_card_as_you_eat(bool pays, string hand, string top)
    {
        var game = Start(new Do("Right", yes: pays));
        Play(game, "Trail of Crumbs", "{1}{G}");
        var food = Assert.Single(Tokens(game)).Id;
        Assert.True(Is(game, food, "Food"));
        Deck(game, Junk(), Creature("Right"), Creature("Third"));
        Pool(game, "{3}");
        game.Take(Abilities(game, food).Single(), P0);
        Settle(game);
        Assert.Equal((23, pays ? 0 : 1, hand, top), (Life(game), game.P0().Pool.Total, InHand(game), OnTop(game, 1)));
    }

    [Fact]
    public void Trail_of_Crumbs_wants_a_food_of_yours()
    {
        var game = Start();
        Put(game, "Trail of Crumbs");
        Put(game, "Trail of Crumbs", P1);
        Settle(game);
        var bomb = Put(game, "Ratchet Bomb");
        Top(game, "Bonesplitter");
        Use(game, bomb, "sacrifice");
        Assert.Equal((Zone.Graveyard, 0, 0), (In(game, bomb), Hand(game), Hand(game, P1)));
        Cast(game, "Trail of Crumbs");
        var food = Assert.Single(Tokens(game)).Id;
        Top(game, "Bonesplitter", P1);
        Use(game, food);
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Herald_of_Amity_casts_an_aura_among_eight_cards_and_grows_for_auras()
    {
        var game = Start(new Do("Holy Strength|Herald of Amity"));
        var cards = Deck(game, [.. Times(7, Named("Lightning Bolt")), Named("Holy Strength"), Named("Pacifism")]);
        var it = Play(game, "Herald of Amity", "{3}{W}");
        Assert.Equal((it, "3/4", true, "Pacifism", "Lightning Bolt,Lightning Bolt,Lightning Bolt,Lightning Bolt,Lightning Bolt,Lightning Bolt,Lightning Bolt", 0), (On(game, cards[7]), PT(game, it), Has(game, it, "Flying"), OnTop(game, 1), AtBottom(game, 7), game.State.Player(P0).Graveyard.Count));
        Put(game, "Pacifism", P1);
        Fight(game, [it]);
        Assert.Equal((16, "4/5"), (Life(game, P1), PT(game, it)));
    }

    [Fact]
    public void Ancestral_Knowledge_exiles_and_orders_the_top_ten_and_shuffles_as_it_leaves()
    {
        var game = Start(new Orders("C|B|A|Forest", new Do("Junk", few: true)));
        var cards = Deck(game, Junk("A"), Junk(), Junk("B"), Junk(), Junk("C"), Named("Forest"), Named("Forest"), Named("Forest"), Named("Forest"), Named("Forest"), Junk());
        var it = Play(game, "Ancestral Knowledge", "{1}{U}");
        Assert.Equal(("Library,Exile,Library,Exile,Library", "C,B,A,Forest,Forest,Forest,Forest,Forest,Junk", 0), (Zones(game, cards[..5]), OnTop(game, 9), Hand(game)));
        Pool(game, "{1}");
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, 0), (In(game, it), Counters(game, it, "age"), game.P0().Pool.Total));
        Pool(game, "{1}");
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.NotEqual("C,B,A", OnTop(game, 3));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public void Djeru_and_Hazoret_are_quick_with_one_card_in_hand(int cards, bool quick)
    {
        var game = Start();
        for (var i = 0; i < cards; i++) Put(game, Junk(), P0, Zone.Hand);
        var it = Put(game, "Djeru and Hazoret");
        Assert.Equal((quick, quick), (Has(game, it, "Vigilance"), Has(game, it, "Haste")));
    }

    [Fact]
    public void Djeru_and_Hazoret_exile_a_legendary_creature_to_cast_free_this_turn()
    {
        var game = Start(new Do("Mahamoti Djinn|Child of Alara"));
        var cards = Deck(game, [.. Times(4, Junk()), Named("Mahamoti Djinn"), Named("Child of Alara"), Junk("Next")]);
        var it = Play(game, "Djeru and Hazoret", "{2}{R}{R}{W}");
        Fight(game, [it]);
        Assert.Equal(("Library,Exile", "Next", 15), (Zones(game, cards[4], cards[5]), OnTop(game, 1), Life(game, P1)));
        Combat(game, Step.Main2, []);
        CastFor(game, cards[5], "");
        Assert.Equal(Zone.Battlefield, In(game, cards[5]));
        var other = Deck(game, Named("Child of Alara"));
        Next(game, P0);
        Attack(game, it);
        Assert.Equal(Zone.Exile, In(game, other[0]));
        Next(game, P0);
        Assert.False(CanCast(game, other[0]));
    }

    [Theory]
    [InlineData("Kraken", true, "Four", "Next")]
    [InlineData("Serpent", true, "Four", "Next")]
    [InlineData("Elf", true, "", "Five")]
    [InlineData("Octopus", false, "", "Five")]
    public void Kiora_casts_a_cheaper_spell_free_from_among_as_many_cards(string type, bool fromHand, string cast, string top)
    {
        var game = Start(new Do("Five|Four"));
        var it = Play(game, "Kiora, Sovereign of the Deep", "{3}{G}{U}");
        Assert.Equal((true, true), (Has(game, it, "Vigilance"), Now(game, it).Keywords.Any(x => x.StartsWith("Ward"))));
        Deck(game, Creature("Five", cost: "{4}{G}"), Junk(), Junk(), Junk(), Creature("Four", cost: "{3}{G}"), Junk("Next"));
        var beast = Creature("Beast", 5, 5, type, "{4}{U}");
        if (fromHand) Cast(game, beast);
        else
        {
            Put(game, beast, P0);
            Settle(game);
        }
        Assert.Equal((cast == "" ? 0 : 1, top, 1), (On(game, "Four"), OnTop(game, 1), On(game, "Beast")));
    }

    [Fact]
    public void Jet_brings_a_cheap_creature_into_the_attack()
    {
        var game = Start(new Do("Four|Three"));
        var cards = Deck(game, Creature("Four", cost: "{3}{G}"), Junk(), Junk(), Junk(), Creature("Three", cost: "{2}{G}"), Creature("Next"));
        var it = Play(game, "Jet, Rebel Leader", "{3}{W}");
        Fight(game, [it]);
        Assert.Equal(("Library,Battlefield,Library", true, "Next", 15), (Zones(game, cards[0], cards[4], cards[5]), Tapped(game, cards[4]), OnTop(game, 1), Life(game, P1)));
    }

    [Fact]
    public void Aang_at_the_Crossroads_finds_a_cheap_creature_and_becomes_the_savior()
    {
        var game = Start(new Do("Five|Four"));
        var cards = Deck(game, Creature("Five", cost: "{4}{G}"), Junk(), Junk(), Junk(), Creature("Four", cost: "{3}{G}"), Junk("Next"));
        var it = Play(game, "Aang, at the Crossroads // Aang, Destined Savior", "{2}{G}{W}{U}");
        Assert.Equal(("Library,Battlefield", "Next", "3/3", true), (Zones(game, cards[0], cards[4]), OnTop(game, 1), PT(game, it), Has(game, it, "Flying")));
        var foe = Foe(game);
        Move(game, foe, Zone.Hand);
        Begin(game, Step.Upkeep, P1);
        Assert.False(game.State.Object(it).Transformed);
        Move(game, cards[4], Zone.Hand);
        Assert.False(game.State.Object(it).Transformed);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((true, "4/4", true), (game.State.Object(it).Transformed, PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Aang_Destined_Savior_earthbends_two_in_your_combat()
    {
        var game = Start(new Do("Forest"));
        var (land, theirs) = (Put(game, "Forest"), Put(game, "Plains", P1));
        var it = Put(game, "Aang, at the Crossroads // Aang, Destined Savior");
        Settle(game);
        Dies(game, Mine(game));
        Begin(game, Step.Upkeep);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal((true, false), (game.State.Object(it).Transformed, Now(game, land).IsCreature));
        Begin(game, Step.BeginCombat);
        Assert.Equal(("2/2", true, true, true, false), (PT(game, land), Has(game, land, "Haste"), Has(game, land, "Vigilance"), Is(game, land, "Land"), Now(game, theirs).IsCreature));
        Assert.False(Has(game, Mine(game), "Vigilance"));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, false), (In(game, land), Tapped(game, land), Now(game, land).IsCreature));
    }

    [Theory]
    [InlineData(4, Zone.Battlefield)]
    [InlineData(5, Zone.Library)]
    public void Elvish_Rejuvenator_puts_a_land_among_five_onto_the_battlefield_tapped(int above, Zone zone)
    {
        var game = Start(new Do("Evolving Wilds"));
        var land = Put(game, "Evolving Wilds", P0, Zone.Library);
        Deck(game, [.. Times(above, Creature("Not this")), Named("Evolving Wilds"), .. Times(1, Junk("Next"))]);
        Play(game, "Elvish Rejuvenator", "{2}{G}");
        Assert.Equal((zone == Zone.Battlefield ? 1 : 0, zone == Zone.Battlefield ? "Next" : "Evolving Wilds", Zone.Library, "Not this"), (On(game, "Evolving Wilds"), OnTop(game, 1), In(game, land), AtBottom(game, 1)));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Evolving Wilds"), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Ureni_puts_a_dragon_onto_the_battlefield_as_it_enters_and_attacks()
    {
        var game = Start(new Do("Elf guy|Shivan Dragon"));
        var cards = Deck(game, [Creature("Elf guy"), .. Times(6, Junk()), Named("Shivan Dragon"), Named("Shivan Dragon")]);
        var it = Play(game, "Ureni of the Unwritten", "{4}{G}{U}{R}");
        Assert.Equal(("Library,Battlefield,Library", true, true), (Zones(game, cards[0], cards[7], cards[8]), Has(game, it, "Flying"), Has(game, it, "Trample")));
        Fight(game, [it]);
        Assert.Equal((Zone.Battlefield, false, 13), (In(game, cards[8]), Tapped(game, cards[8]), Life(game, P1)));
    }

    [Theory]
    [InlineData("Elf", 0, true)]
    [InlineData("Human", 0, false)]
    [InlineData("Elf", 1, false)]
    public void Winota_joins_a_human_to_the_attack_of_a_non_human(string type, int whose, bool joined)
    {
        var game = Start(new Do("Elf guy|Joiner"));
        Play(game, "Winota, Joiner of Forces", "{2}{R}{W}");
        var attacker = whose == 0 ? Mine(game, type: type) : Foe(game, type: type);
        var cards = Deck(game, Creature("Elf guy"), Junk(), Junk(), Junk(), Junk(), Creature("Joiner", 3, 1, "Human"), Creature("Next", type: "Human"));
        if (whose == 1) Next(game, P1);
        Attack(game, attacker);
        Assert.Equal((joined ? "Library,Battlefield,Library" : "Library,Library,Library", joined ? "Next" : "Elf guy"), (Zones(game, cards[0], cards[5], cards[6]), OnTop(game, 1)));
        if (!joined) return;
        Assert.Equal((true, true), (Tapped(game, cards[5]), Has(game, cards[5], "Indestructible")));
        Clash(game);
        Assert.Equal(15, Life(game, P1));
        Next(game, P1);
        Assert.False(Has(game, cards[5], "Indestructible"));
    }

    [Fact]
    public void Freestrider_Lookout_finds_a_land_for_one_crime_a_turn()
    {
        var game = Start(new Do("P1|Forest"), new Do("P0"));
        Deck(game, [.. Times(3, Junk())]);
        var it = Play(game, "Freestrider Lookout", "{2}{G}");
        Assert.True(Has(game, it, "Reach"));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(0, On(game, "Forest"));
        Cast(game, "Lightning Bolt");
        Assert.Equal((1, true), (On(game, "Forest"), Tapped(game, game.State.Battlefield.Single(x => x.Card.Name == "Forest").Id)));
        Cast(game, "Lightning Bolt");
        Assert.Equal(1, On(game, "Forest"));
        Next(game, P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(2, On(game, "Forest"));
    }

    [Fact]
    public void Web_of_Life_and_Destiny_is_convoked_and_brings_a_creature_each_combat()
    {
        var game = Start(new Do("Fifth|Mine"));
        ObjectId[] mine = [Mine(game), Mine(game), Mine(game)];
        var web = Put(game, "Web of Life and Destiny", P0, Zone.Hand);
        Assert.False(Castable(game, web, "{4}"));
        CastFor(game, web, "{5}");
        Assert.Equal((Zone.Battlefield, 3), (In(game, web), mine.Count(x => Tapped(game, x))));
        var cards = Deck(game, Junk(), Junk(), Junk(), Junk(), Creature("Fifth"), Creature("Sixth"));
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(Zone.Library, In(game, cards[4]));
        Begin(game, Step.BeginCombat);
        Assert.Equal(("Battlefield,Library", "Sixth", false), (Zones(game, cards[4], cards[5]), OnTop(game, 1), Tapped(game, cards[4])));
    }

    [Fact]
    public void Ayesha_Tanaka_brings_any_number_of_artifacts_no_dearer_than_her_power()
    {
        var game = Start(new Do("Dear|Two|One"));
        var cards = Deck(game, Thing("Two", "{2}", "Artifact"), Thing("Dear", "{3}", "Artifact"), Thing("One", "{1}", "Artifact"), Creature("Elf"), Thing("Two", "{2}", "Artifact"));
        var it = Play(game, "Ayesha Tanaka, Armorer", "{3}{W}{U}");
        Attack(game, it);
        Assert.Equal(("Battlefield,Library,Battlefield,Library,Library", true, true), (Zones(game, cards), Tapped(game, cards[0]), Tapped(game, cards[2])));
    }

    [Theory]
    [InlineData(2, 18)]
    [InlineData(3, 20)]
    public void Ayesha_Tanaka_cant_be_blocked_with_three_artifacts_there(int artifacts, int life)
    {
        var game = Start();
        var it = Put(game, "Ayesha Tanaka, Armorer");
        var foe = Foe(game, toughness: 9);
        for (var i = 0; i < 3; i++) Put(game, "Bonesplitter", i < artifacts ? P1 : P0);
        Fight(game, [it], (foe, it));
        Assert.Equal(38 - life, Life(game, P1));
    }

    [Theory]
    [InlineData(0, "Library,Graveyard,Library")]
    [InlineData(2, "Graveyard,Library,Library")]
    public void Velomachus_Lorehold_casts_a_spell_as_dear_as_its_power(int more, string zones)
    {
        var game = Start(new Do("Six|Five|P1"));
        CardDefinition Token(string name, string cost) => Named("Raise the Alarm") with { Name = name, ManaCost = ManaCost.Parse(cost) };
        var cards = Deck(game, Token("Six", "{5}{W}"), Junk("No"), Creature("Elf"), Junk(), Junk(), Junk(), Token("Five", "{4}{W}"), Token("Five", "{4}{W}"));
        var it = Play(game, "Velomachus Lorehold", "{5}{R}{W}");
        Assert.Equal((true, true, true), (Has(game, it, "Flying"), Has(game, it, "Vigilance"), Has(game, it, "Haste")));
        Count(game, it, "+1/+1", more);
        Fight(game, [it]);
        Assert.Equal((zones, 15 - more, 2), (Zones(game, cards[0], cards[6], cards[7]), Life(game, P1), Tokens(game).Count));

    }

    [Theory]
    [InlineData("Fourth", "Fourth,Fifth")]
    [InlineData("Forest", "Forest,Fifth")]
    [InlineData("", "Fifth,Forest")]
    public void Silhana_Wayfinder_puts_a_creature_or_land_back_on_top(string wants, string top)
    {
        var game = Start(new Do(wants, few: true, yes: wants != ""));
        Deck(game, Junk(), Junk(), Named("Forest"), Creature("Fourth"), Creature("Fifth"));
        Play(game, "Silhana Wayfinder", "{1}{G}");
        Assert.Equal((top, 0, 45), (OnTop(game, 2), Hand(game), Library(game)));
        Assert.Equal(2, AtBottom(game, wants == "" ? 4 : 3).Split(',').Count(x => x == "Junk"));
    }

    [Fact]
    public void Gavony_Dawnguard_finds_a_cheap_creature_as_day_and_night_change()
    {
        var game = Start(new Do("Four|Three"));
        var cards = Deck(game, Creature("Four", cost: "{3}{G}"), Junk(), Junk(), Creature("Three", cost: "{2}{G}"), Creature("Three", cost: "{2}{G}"));
        var it = Play(game, "Gavony Dawnguard", "{1}{W}{W}");
        Assert.Equal(("Day", 0), (game.State.DayNight, Hand(game)));
        Assert.Contains(Now(game, it).Keywords, x => x.StartsWith("Ward"));
        game.SetDayNight("Night");
        Settle(game);
        Assert.Equal(("Library,Hand,Library", "Three"), (Zones(game, cards[0], cards[3], cards[4]), OnTop(game, 1)));
        game.SetDayNight("Night");
        Settle(game);
        Assert.Equal(1, Hand(game));
        game.SetDayNight("Day");
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, cards[4]));
    }

    [Theory]
    [InlineData("Militia Bugler", "{2}{W}", 4, "cast", "Strong|Weak", "Weak", "Vigilance")]
    [InlineData("Ashe, Princess of Dalmasca", "{2}{W}", 5, "attack", "Weak|Ring", "Ring", null)]
    [InlineData("Brazen Upstart", "{R}{G}{W}", 5, "die", "Ring|Weak", "Weak", "Vigilance")]
    [InlineData("Master Piandao", "{4}{W}", 4, "attack", "Weak|Ring|Friend", "Friend", "First strike")]
    [InlineData("Master Piandao", "{4}{W}", 4, "attack", "Weak|Ring|Sword", "Sword", "First strike")]
    [InlineData("Master Piandao", "{4}{W}", 4, "attack", "Weak|Ring|Teaching", "Teaching", "First strike")]
    [InlineData("Bucky Barnes, Eager Ally", "{1}{W}", 4, "die", "Weak|Ring|Sword", "Sword", "Vigilance")]
    [InlineData("Bucky Barnes, Eager Ally", "{1}{W}", 4, "die", "Weak|Ring|Hero", "Hero", "Vigilance")]
    [InlineData("Bucky Barnes, Eager Ally", "{1}{W}", 4, "die", "Weak|Ring|Soldier", "Soldier", "Vigilance")]
    [InlineData("Boromir, Gondor's Hope", "{2}{W}{U}", 6, "cast", "Weak|Human", "Human", null)]
    [InlineData("Boromir, Gondor's Hope", "{2}{W}{U}", 6, "attack", "Weak|Ring", "Ring", null)]
    [InlineData("Director Nick Fury", "{U}{R}{W}", 4, "attack", "Weak|Ring|Hero", "Hero", null)]
    [InlineData("Overgrown Pest", "{2}{G}", 5, "cast", "Weak|Ring|Forest", "Forest", null)]
    [InlineData("Overgrown Pest", "{2}{G}", 5, "cast", "Weak|Ring|Growing Rites of Itlimoc", "Growing Rites of Itlimoc // Itlimoc, Cradle of the Sun", null)]
    [InlineData("Coralhelm Chronicler", "{2}{U}", 5, "cast", "Weak|Ring|Burst Lightning", "Burst Lightning", null)]
    [InlineData("Growing Rites of Itlimoc // Itlimoc, Cradle of the Sun", "{2}{G}", 4, "cast", "Ring|Weak", "Weak", null)]
    public void It_takes_the_card_it_looks_for(string name, string cost, int depth, string when, string wants, string found, string keyword)
    {
        var game = Start(new Do(wants + "|" + found));
        Deck(game, Times(depth, Junk()));
        var it = Play(game, name, cost);
        if (keyword is not null) Assert.True(Has(game, it, keyword.Replace(" ", "").Replace("strike", "Strike")) || Has(game, it, keyword));
        CardDefinition Card(string x) => x switch
        {
            "Strong" => Creature("Strong", 3), "Weak" => Creature("Weak"), "Ring" => Thing("Ring", "{1}", "Artifact"),
            "Sword" => Thing("Sword", "{1}", "Artifact") with { Subtypes = ["Equipment"] }, "Teaching" => Junk("Teaching") with { Subtypes = ["Lesson"] },
            "Friend" => Creature("Friend", type: "Ally"), "Hero" or "Soldier" or "Human" => Creature(x, type: x), _ => Named(found),
        };
        void Now_(bool first)
        {
            if (when == "attack") Attack(game, it);
            else if (when == "die") Dies(game, first ? it : Put(game, name));
            else Cast(game, name);
        }
        var others = wants.Split('|')[..^1].Select(Card).ToList();
        Deck(game, [.. others, .. Times(depth - 1 - others.Count, Junk()), Card(wants.Split('|')[^1]), Junk("Next")]);
        var count = Library(game);
        Now_(true);
        Assert.Equal((found, "Next", count - 1), (InHand(game), OnTop(game, 1), Library(game)));
        Deck(game, [.. Times(depth, Junk()), Card(wants.Split('|')[^1])]);
        Now_(false);
        Assert.Equal((found, 1), (InHand(game), Hand(game)));
    }

    [Fact]
    public void Militia_Bugler_may_find_nothing()
    {
        var game = Start(new Do("nothing", few: true, yes: false));
        Deck(game, Creature("Weak"), Junk(), Junk(), Junk(), Junk("Next"));
        Play(game, "Militia Bugler", "{2}{W}");
        Assert.Equal((0, "Next"), (Hand(game), OnTop(game, 1)));
    }

    [Fact]
    public void Ashe_and_others_look_only_when_they_attack_or_die()
    {
        var game = Start();
        Top(game, Creature("Human", type: "Human") with { Types = ["Artifact", "Creature"], Subtypes = ["Hero", "Ally", "Human", "Equipment"] });
        foreach (var name in new[] { "Ashe, Princess of Dalmasca", "Brazen Upstart", "Master Piandao", "Bucky Barnes, Eager Ally", "Director Nick Fury", "Horn of the Mark", "Harper Recruiter" })
            Cast(game, name);
        var foe = Foe(game);
        Next(game, P1);
        Attack(game, foe);
        Assert.Equal(("Human", 0), (OnTop(game, 1), Hand(game)));
    }

    [Theory]
    [InlineData("One|Two|Three", "One,Two", 42)]
    [InlineData("Two", "Two", 43)]
    public void Pictures_of_Spider_Man_reveal_up_to_two_creatures_and_become_a_treasure(string wants, string hand, int left)
    {
        var game = Start(new Do(wants));
        Deck(game, Creature("One"), Creature("Two"), Junk(), Creature("Three"));
        var it = Play(game, "Pictures of Spider-Man", "{2}{G}");
        Assert.Equal((hand, left), (InHand(game), Library(game)));
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Graveyard, "Treasure"), (In(game, it), Kinds(game)));
    }

    [Fact]
    public void Adaptive_Omnitool_counts_your_artifacts_and_finds_one()
    {
        var game = Start(new Do("Weak|Ring|Mine"));
        var mine = Mine(game);
        Put(game, "Bonesplitter", P1);
        var it = Play(game, "Adaptive Omnitool", "{2}");
        Pay(game, it, "{3}", "equip");
        Assert.Equal((mine, "3/3"), (On(game, it), PT(game, mine)));
        Put(game, "Bonesplitter");
        Assert.Equal("4/4", PT(game, mine));
        Deck(game, Creature("Weak"), Junk(), Junk(), Junk(), Junk(), Thing("Ring", "{1}", "Artifact"), Junk("Next"));
        var other = Mine(game, "Other");
        Attack(game, other);
        Assert.Equal(0, Hand(game));
        Attack(game, mine);
        Assert.Equal(("Ring", "Next"), (InHand(game), OnTop(game, 1)));
    }

    [Theory]
    [InlineData("Ring")]
    [InlineData("Legend")]
    [InlineData("Saga")]
    public void Weatherlight_finds_a_historic_card_for_combat_damage(string found)
    {
        var game = Start(new Do("Weak|" + found));
        var crew = Mine(game, "Crew", 3);
        var it = Play(game, "Weatherlight", "{4}");
        Assert.False(Now(game, it).IsCreature);
        Pay(game, it, "", "crew");
        Assert.Equal(("4/5", true, true), (PT(game, it), Has(game, it, "Flying"), Tapped(game, crew)));
        Deck(game, Creature("Weak"), Junk(), Junk(), Junk(), found switch
        {
            "Ring" => Thing("Ring", "{1}", "Artifact"),
            "Saga" => Thing("Saga", "{1}", "Enchantment") with { Subtypes = ["Saga"] },
            _ => Creature("Legend") with { Supertypes = ["Legendary"] },
        }, Junk("Next"));
        Fight(game, [it]);
        Assert.Equal((found, "Next", 16), (InHand(game), OnTop(game, 1), Life(game, P1)));
    }

    [Theory]
    [InlineData(3, 0, false)]
    [InlineData(4, 0, true)]
    [InlineData(4, 1, false)]
    public void Growing_Rites_of_Itlimoc_become_a_land_with_four_creatures(int creatures, int whose, bool transformed)
    {
        var game = Start();
        for (var i = 0; i < creatures; i++) Mine(game);
        Foe(game);
        var it = Play(game, "Growing Rites of Itlimoc // Itlimoc, Cradle of the Sun", "{2}{G}");
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal((transformed, transformed), (game.State.Object(it).Transformed, Is(game, it, "Land")));
        if (!transformed) return;

        Assert.Equal("G", TapsFor(game, it));
        Pool(game, "");
        Pay(game, it, "{T}", "for each", left: 4);
        foreach (var creature in game.State.Battlefield.Where(x => x.Id != it).ToList()) game.MoveToZone(creature.Id, Zone.Hand);
        game.Emit(new Untapped(it));
        Begin(game, Step.Main1);
        Assert.True(Castable(game, Mine(game, "Green", cost: "{G}", zone: Zone.Hand), ""));

    }

    [Theory]
    [InlineData(2, "Weak")]
    [InlineData(1, "")]
    public void Horn_of_the_Mark_sounds_for_two_attackers(int attackers, string hand)
    {
        var game = Start(new Do("Ring|Weak"));
        Play(game, "Horn of the Mark", "{2}");
        ObjectId[] mine = [Mine(game), Mine(game), Mine(game)];
        Deck(game, Junk(), Junk(), Junk(), Thing("Ring", "{1}", "Artifact"), Creature("Weak"), Creature("Next"));
        Attack(game, mine[..attackers]);
        Assert.Equal((hand, hand == "" ? "Junk" : "Next"), (InHand(game), OnTop(game, 1)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Coralhelm_Chronicler_sifts_for_a_kicked_spell(bool kicked, int discarded)
    {
        var game = Start(new Do("P1|Junk", kicked ? null : "kick"));
        Put(game, "Coralhelm Chronicler");
        Put(game, Junk(), P0, Zone.Hand);
        Cast(game, "Burst Lightning");
        Assert.Equal((discarded, kicked ? "Forest" : "Junk", kicked ? 16 : 18), (game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Junk"), InHand(game), Life(game, P1)));
    }

    [Fact]
    public void Karumonix_finds_rats_and_makes_the_others_toxic()
    {
        var game = Start(new Do("Elf guy|Rat"));
        var (rat, elf) = (Mine(game, type: "Rat"), Mine(game));
        Deck(game, Creature("Rat", type: "Rat"), Creature("Elf guy"), Creature("Rat", type: "Rat"), Junk(), Creature("Rat", type: "Rat"), Creature("Rat", type: "Rat"));
        var it = Play(game, "Karumonix, the Rat King", "{1}{B}{B}");
        Assert.Equal(("Rat,Rat,Rat", "Rat"), (InHand(game), OnTop(game, 1)));
        Fight(game, [rat, elf, it]);
        Assert.Equal((2, 13), (game.State.Player(P1).Poison, Life(game, P1)));
    }

    [Fact]
    public void Director_Nick_Fury_makes_heroes_cheaper()
    {
        var game = Start();
        Put(game, "Director Nick Fury");
        var (hero, elf) = (Mine(game, "Hero", type: "Hero", cost: "{2}{G}", zone: Zone.Hand), Mine(game, "Elf", cost: "{2}{G}", zone: Zone.Hand));
        Assert.Equal((true, false, false), (Castable(game, hero, "{1}{G}"), Castable(game, hero, "{G}"), Castable(game, elf, "{1}{G}")));
    }

    [Theory]
    [InlineData("Cleric|Rogue|Warrior|Wizard", "Cleric,Rogue,Warrior,Wizard")]
    [InlineData("Rogue|Rogue|Elf|Wizard", "Rogue,Wizard")]
    public void Harper_Recruiter_takes_one_card_of_each_class(string among, string hand)
    {
        var game = Start(new Do(among));
        var it = Play(game, "Harper Recruiter", "{2}{W}");
        Deck(game, [.. among.Split('|').Select(x => Creature(x, type: x)), Creature("Next", type: "Rogue")]);
        Fight(game, [it]);
        Assert.Equal((hand, "Next", 17, true), (InHand(game), OnTop(game, 1), Life(game, P1), Has(game, it, "Flying")));
    }

    [Fact]
    public void The_Key_to_the_Vault_opens_as_many_cards_as_damage_was_dealt()
    {
        var game = Start(new Do("Fourth|Raise the Alarm|Mine"));
        var mine = Mine(game, power: 3);
        var it = Play(game, "The Key to the Vault", "{1}{U}");
        Pay(game, it, "{2}{U}", "equip");
        var cards = Deck(game, Named("Forest"), Named("Raise the Alarm"), Junk(), Junk("Fourth"));
        Pool(game, "");
        Fight(game, [mine]);
        Assert.Equal((Zone.Graveyard, 2, "Fourth", "Forest,Junk"), (In(game, cards[1]), Tokens(game).Count, OnTop(game, 1), AtBottom(game, 2)));
    }

    [Fact]
    public void The_Key_to_the_Vault_leaves_what_you_dont_cast_in_exile()
    {
        var game = Start(new Do("Raise the Alarm|Mine", no: "cast"));
        var mine = Mine(game, power: 2);
        var it = Put(game, "The Key to the Vault");
        Use(game, it, "equip");
        var cards = Deck(game, Named("Raise the Alarm"), Junk());
        Fight(game, [mine]);
        Assert.Equal((Zone.Exile, false), (In(game, cards[0]), CanCast(game, cards[0])));
    }

    [Theory]
    [InlineData("Doomskar Warrior", "Forest")]
    [InlineData("Mine", "Weak")]
    public void Doomskar_Warrior_backs_up_and_looks_at_as_many_cards_as_damage(string backed, string found)
    {
        var game = Start(new Do(backed + "|Fifth|Next|" + found));
        var mine = Mine(game);
        var it = Play(game, "Doomskar Warrior", "{2}{G}{G}");
        var (attacker, power) = backed == "Mine" ? (mine, 3) : (it, 5);
        Assert.Equal((power, true, true), (Now(game, attacker).Power, Has(game, attacker, "Trample"), Has(game, it, "Trample")));
        var right = found == "Weak" ? Creature("Weak") : Named("Forest");
        Deck(game, [.. Times(power - 1, Junk()), right, Creature("Next")]);
        Fight(game, [attacker]);
        Assert.Equal((found, "Next"), (InHand(game), OnTop(game, 1)));
        Next(game, P0);
        Assert.Equal(backed != "Mine", Has(game, attacker, "Trample"));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void Kaslems_Stonetree_finds_a_land_among_six_cards(int above, bool found)
    {
        var game = Start();
        Deck(game, [.. Times(above, Creature("Elf guy")), Named("Evolving Wilds"), Junk("Next")]);
        Play(game, "Kaslem's Stonetree // Kaslem's Strider", "{2}{G}");
        Assert.Equal((found ? 1 : 0, found ? "Next" : "Evolving Wilds"), (On(game, "Evolving Wilds"), OnTop(game, 1)));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Evolving Wilds"), x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData(Zone.Battlefield)]
    [InlineData(Zone.Graveyard)]
    public void Kaslems_Stonetree_is_crafted_with_a_cave(Zone from)
    {
        var game = Start();
        var it = Put(game, "Kaslem's Stonetree // Kaslem's Strider");
        Settle(game);
        game.Emit(new Tapped(Put(game, "Plains", P0, from)));
        Assert.False(Offered(game, it, "{5}{G}"));
        var cave = Put(game, Named("Evolving Wilds") with { Name = "Grotto", Subtypes = ["Cave"] }, P0, from);
        Pay(game, it, "{5}{G}");
        Assert.Equal((Zone.Exile, "5/5", "Kaslem's Strider"), (In(game, cave), PT(game, it), game.State.Object(it).Card.Name));
    }

    [Theory]
    [InlineData("B", "B", "A,C")]
    [InlineData("nothing", "Fourth", "A,B,C")]
    public void Gurmag_Nightwatch_may_keep_one_of_three_cards_on_top(string wants, string top, string buried)
    {
        var game = Start(new Do(wants, few: true, yes: wants == "B"));
        Deck(game, Junk("A"), Junk("B"), Junk("C"), Junk("Fourth"));
        Play(game, "Gurmag Nightwatch", "{B}{G}{U}");
        Assert.Equal((top, buried), (OnTop(game, 1), string.Join(",", game.P0().Graveyard.Select(x => game.State.Object(x).Card.Name).Order())));
    }

    [Theory]
    [InlineData("{2}{G}{U}", true)]
    [InlineData("{2}{2}{U}", true)]
    [InlineData("{2}{2}{2}", true)]
    [InlineData("{2}{2}{1}", false)]
    public void Gurmag_Nightwatch_costs_two_for_each_color_missing(string mana, bool castable)
    {
        var game = Start();
        Assert.Equal(castable, Castable(game, Put(game, "Gurmag Nightwatch", P0, Zone.Hand), mana));
    }

    [Theory]
    [InlineData(true, "Plains", 3)]
    [InlineData(false, "", 4)]
    public void Satyr_Wayfinder_may_keep_a_land_of_four_cards(bool takes, string hand, int buried)
    {
        var game = Start(new Do(takes ? "Junk|Plains" : "nothing", yes: takes, few: true));
        Deck(game, Junk(), Junk(), Junk(), Named("Plains"), Junk("Fifth"));
        Play(game, "Satyr Wayfinder", "{1}{G}");
        Assert.Equal((hand, buried, "Fifth"), (InHand(game), game.P0().Graveyard.Count, OnTop(game, 1)));
    }

    [Fact]
    public void Glorious_Purpose_is_fulfilled_at_the_sixth_connive()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Glorious Purpose", "{1}{U}");
        var schemer = Put(game, "Raffine's Informant");
        Settle(game);
        var foe = Put(game, "Raffine's Informant", P1);
        Settle(game);
        Assert.Equal((1, true), (Counters(game, it, "plan"), Counters(game, schemer) >= 1));
        Count(game, it, "plan", 4);
        Assert.Equal(Zone.Battlefield, In(game, it));
        var cards = Deck(game, Junk("Drawn"), Named("Raise the Alarm"), Named("Forest"), Named("Raise the Alarm"), Creature("Friend"), Junk("Next"));
        Put(game, "Raffine's Informant");
        Settle(game);
        Assert.Equal((Zone.Graveyard, 4, 1, Zone.Hand, "Next"), (In(game, it), Tokens(game).Count, On(game, "Friend"), In(game, cards[2]), OnTop(game, 1)));
        Assert.True(In(game, foe) == Zone.Battlefield);
    }

    [Fact]
    public void Curse_of_Unbinding_takes_the_first_creature_card_each_upkeep()
    {
        var game = Start(new Do("P1"));
        var cards = Deck(game, P1, Junk(), Named("Plains"), Creature("Prey"), Creature("Next"));
        var it = Play(game, "Curse of Unbinding", "{6}{U}");
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Library, In(game, cards[0]));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Library", P0, Zone.Battlefield), (Zones(game, cards), Whose(game, cards[2]), In(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Hand)]
    public void Court_of_Ardenvale_returns_a_cheap_permanent_card_to_the_monarchs_battlefield(bool monarch, Zone zone)
    {
        var game = Start(new Do("Four|Junk|Three"));
        ObjectId[] cards = [Mine(game, "Four", cost: "{3}{G}", zone: Zone.Graveyard), Put(game, Junk(), P0, Zone.Graveyard), Mine(game, "Three", cost: "{2}{G}", zone: Zone.Graveyard)];
        Play(game, "Court of Ardenvale", "{2}{W}{W}");
        Assert.Equal(P0, game.State.Monarch);
        if (!monarch)
        {
            var thief = Foe(game);
            Next(game, P1);
            Fight(game, [thief]);
        }
        Assert.Equal(monarch ? P0 : P1, game.State.Monarch);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(Zone.Graveyard, In(game, cards[2]));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Graveyard", zone, P0), (Zones(game, cards[..2]), In(game, cards[2]), Whose(game, cards[2])));
    }

    [Fact]
    public void Extraction_Specialist_returns_a_creature_that_neither_attacks_nor_blocks_while_it_stays()
    {
        var game = Start(new Do("Three|Two"));
        var (three, two) = (Mine(game, "Three", cost: "{2}{G}", zone: Zone.Graveyard), Mine(game, "Two", zone: Zone.Graveyard));
        var it = Play(game, "Extraction Specialist", "{2}{W}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true), (In(game, three), In(game, two), Has(game, it, "Lifelink")));
        Fight(game, [two]);
        Assert.Equal(20, Life(game, P1));
        var foe = Foe(game);
        Next(game, P1);
        Fight(game, [foe], (two, foe));
        Assert.Equal(18, Life(game));
        Move(game, it, Zone.Hand);
        Next(game, P0);
        Fight(game, [two]);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Carnage_returns_a_creature_that_must_attack_and_is_sacrificed_for_its_damage()
    {
        var game = Start(new Do("Four|Three"));
        var (four, three) = (Mine(game, "Four", cost: "{3}{G}", zone: Zone.Graveyard), Mine(game, "Three", cost: "{2}{G}", zone: Zone.Graveyard));
        var it = Play(game, "Carnage, Crimson Chaos", "{2}{B}{R}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true), (In(game, four), In(game, three), Has(game, it, "Trample")));
        Hit(game, three, P1, 1, false);
        Assert.Equal(Zone.Battlefield, In(game, three));
        Move(game, it, Zone.Hand);
        Fight(game, []);
        Assert.Equal((17, Zone.Graveyard), (Life(game, P1), In(game, three)));
    }

    [Fact]
    public void Carnage_can_be_cast_from_the_graveyard_once_discarded()
    {
        var game = Start();
        var it = Put(game, "Carnage, Crimson Chaos", P0, Zone.Hand);
        Use(game, Put(game, "Wild Mongrel"), "discard");
        Assert.Equal(Zone.Graveyard, In(game, it));
        var old = Put(game, "Carnage, Crimson Chaos", P0, Zone.Graveyard);
        Pool(game, "{B}{R}");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == old);
        CastFor(game, it, "{B}{R}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Hero", 1)]
    [InlineData("Elf", 0)]
    public void Winter_Soldier_returns_a_creature_no_dearer_than_his_power(string type, int counters)
    {
        var game = Start(new Do("Four|Three"));
        var (four, three) = (Mine(game, "Four", type: "Hero", cost: "{3}{G}", zone: Zone.Graveyard), Mine(game, "Three", type: type, cost: "{2}{G}", zone: Zone.Graveyard));
        var it = Play(game, "Winter Soldier, Reborn Avenger", "{4}{W}");
        Attack(game, it);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, counters), (In(game, four), In(game, three), Counters(game, three)));
        Count(game, it, "+1/+1", 1);
        Attack(game, it);
        Assert.Equal((Zone.Battlefield, 1), (In(game, four), Counters(game, four)));
    }

    [Fact]
    public void Gisa_raises_what_she_exiled_decayed()
    {
        var game = Start();
        var it = Play(game, "Gisa, Glorious Resurrector", "{2}{B}{B}");
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, "Exiled otherwise"));
        var bouncer = Mine(game, "Third");
        Dies(game, mine); Dies(game, foe); Move(game, other, Zone.Exile);
        Assert.Equal("Graveyard,Exile,Exile", Zones(game, mine, foe, other));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(Zone.Exile, In(game, foe));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield,Exile", P0), (Zones(game, mine, foe, other), Whose(game, foe)));
        game.Emit(new SummoningSicknessCleared(P0));
        var attacker = Foe(game, "Attacker");
        Next(game, P1);
        Fight(game, [attacker], (foe, attacker));
        Assert.Equal(18, Life(game));
        Next(game, P0);
        Fight(game, [foe, bouncer]);
        Assert.Equal((16, Zone.Graveyard, Zone.Battlefield), (Life(game, P1), In(game, foe), In(game, bouncer)));
    }

    [Fact]
    public void Emperor_of_Bones_adapts_and_borrows_an_exiled_creature_for_a_turn()
    {
        var game = Start(new Do("Prey"));
        var prey = Foe(game, "Prey", 3, 3, zone: Zone.Graveyard);
        var it = Play(game, "Emperor of Bones", "{1}{B}");
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(Zone.Graveyard, In(game, prey));
        Begin(game, Step.BeginCombat);
        Assert.Equal(Zone.Exile, In(game, prey));
        Pay(game, it, "{1}{B}", "adapt");
        Assert.Equal((2, Zone.Battlefield, P0, 1, true), (Counters(game, it), In(game, prey), Whose(game, prey), Counters(game, prey, "finality"), Has(game, prey, "Haste")));
        Pay(game, it, "{1}{B}", "adapt");
        Assert.Equal(2, Counters(game, it));
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, prey), In(game, it)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal(Zone.Exile, In(game, prey));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sylvan_Hierophant_returns_another_creature_card_to_your_hand(bool gone)
    {
        var game = Start(new Do("Sylvan Hierophant|Mine"));
        var mine = Mine(game, zone: Zone.Graveyard);
        var it = Play(game, "Sylvan Hierophant", "{1}{G}");
        Moving(game, it);
        if (gone) game.MoveToZone(it, Zone.Library);
        Settle(game);
        Assert.Equal((Zone.Hand, gone ? Zone.Library : Zone.Exile), (In(game, mine), In(game, it)));
    }

    [Fact]
    public void Illicit_Masquerade_swaps_a_dying_impostor_for_another_creature()
    {
        var game = Start(new Do("Mine|Dead", few: true));
        var (mine, foe, dead) = (Mine(game), Foe(game), Mine(game, "Dead", zone: Zone.Graveyard));
        var it = Play(game, "Illicit Masquerade", "{3}{B}");
        Assert.Equal((1, 0, true), (Counters(game, mine, "impostor"), Counters(game, foe, "impostor"), Has(game, it, "Flash")));
        Dies(game, mine);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, mine), In(game, dead)));
        Dies(game, dead);
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Fact]
    public void Lumra_is_as_big_as_your_lands_and_returns_them_from_the_graveyard()
    {
        var game = Start();
        var old = Put(game, "Plains", P0, Zone.Graveyard);
        var theirs = Put(game, "Plains", P1, Zone.Graveyard);
        var cards = Deck(game, Junk(), Named("Island"), Named("Forest"), Creature("Elf"), Named("Swamp"));
        var it = Play(game, "Lumra, Bellow of the Woods", "{4}{G}{G}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Graveyard,Library", Zone.Battlefield, Zone.Graveyard), (Zones(game, cards), In(game, old), In(game, theirs)));
        Assert.Equal((true, true, true), (Tapped(game, old), Tapped(game, cards[1]), Tapped(game, cards[2])));
        Assert.Equal(("3/3", true, true), (PT(game, it), Has(game, it, "Reach"), Has(game, it, "Vigilance")));
        Put(game, "Forest"); Put(game, "Forest", P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Angel_of_Glorys_Rise_exiles_zombies_and_returns_humans()
    {
        var game = Start();
        ObjectId[] all = [Foe(game, type: "Zombie"), Mine(game, type: "Zombie"), Mine(game, type: "Zombie", zone: Zone.Graveyard), Mine(game, type: "Human", zone: Zone.Graveyard), Mine(game, type: "Human", zone: Zone.Graveyard), Foe(game, type: "Human", zone: Zone.Graveyard), Mine(game, zone: Zone.Graveyard)];
        var it = Play(game, "Angel of Glory's Rise", "{5}{W}{W}");
        Assert.Equal(("Exile,Exile,Graveyard,Battlefield,Battlefield,Graveyard,Graveyard", true), (Zones(game, all), Has(game, it, "Flying")));
    }

    [Fact]
    public void Blossoming_Tortoise_returns_a_land_and_cheapens_and_strengthens_lands()
    {
        var game = Start(new Do("Mutavault"));
        var cards = Deck(game, Junk(), Named("Mutavault"), Junk(), Named("Plains"), Junk(), Junk());
        var it = Play(game, "Blossoming Tortoise", "{2}{G}{G}");
        Assert.Equal(("Graveyard,Battlefield,Graveyard,Library", true, 2), (Zones(game, cards[..4]), Tapped(game, cards[1]), game.P0().Graveyard.Count));
        var theirs = Put(game, "Mutavault", P1);
        game.Emit(new Tapped(theirs));
        Assert.False(Offered(game, theirs, "", by: P1));
        Assert.True(Offered(game, theirs, "{1}", by: P1));
        Pay(game, cards[1], "", "becomes");
        Assert.Equal("3/3", PT(game, cards[1]));

        Fight(game, [it]);
        Assert.Equal((Zone.Battlefield, 5), (In(game, cards[3]), game.P0().Graveyard.Count + 1));
    }

    [Fact]
    public void Sauron_brings_an_army_and_a_creature_as_he_is_cast()
    {
        var game = Start(new Do("Deep"));
        var cards = Deck(game, Junk(), Junk(), Junk(), Junk(), Creature("Deep", 5, 5), Creature("Sixth"));
        var it = Cast(game, "Sauron, Lord of the Rings", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        var army = Assert.Single(Tokens(game)).Id;
        Assert.Equal((Zone.Stack, "5/5 Black Creature Army Orc", "Graveyard,Battlefield,Library"), (In(game, it), Looks(game, army), Zones(game, cards[3..])));
        Settle(game);
        Assert.Equal(("9/9", true, 4), (PT(game, it), Has(game, it, "Trample"), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Olivia_brings_an_attacker_that_stays_while_there_is_a_legendary_vampire()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, power: 5, zone: Zone.Graveyard);
        var it = Play(game, "Olivia, Crimson Bride", "{4}{B}{R}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Haste")));
        Fight(game, [it]);
        Assert.Equal((Zone.Battlefield, true, 12), (In(game, mine), Tapped(game, mine), Life(game, P1)));
        var second = Put(game, Creature("Vamp", type: "Vampire") with { Supertypes = ["Legendary"] }, P0);
        Move(game, it, Zone.Hand);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Move(game, second, Zone.Hand);
        Assert.Equal(Zone.Exile, In(game, mine));
    }

    [Theory]
    [InlineData("Goblin", true)]
    [InlineData("Elf", false)]
    public void Warren_Pilferers_are_hasty_for_a_goblin(string type, bool haste)
    {
        var game = Start();
        var mine = Mine(game, type: type, zone: Zone.Graveyard);
        var it = Play(game, "Warren Pilferers", "{4}{B}");
        Assert.Equal((Zone.Hand, haste), (In(game, mine), Has(game, it, "Haste")));
        Next(game, P1);
        Assert.False(Has(game, it, "Haste"));
    }

    [Fact]
    public void Karai_returns_a_creature_card_to_your_hand()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, zone: Zone.Graveyard);
        var it = Play(game, "Karai, Future of the Foot", "{1}{W}{B}");
        Hit(game, it, P1, 1, false);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Fight(game, [it]);
        Assert.Equal((Zone.Hand, 16), (In(game, mine), Life(game, P1)));
    }

    [Fact]
    public void Karai_sneaked_in_returns_a_creature_card_to_the_battlefield_this_turn()
    {
        var game = Start(new Do("Dead"));
        var (free, dead) = (Mine(game, "Free"), Mine(game, "Dead", zone: Zone.Graveyard));
        var it = Put(game, "Karai, Future of the Foot", P0, Zone.Hand);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [free]);
        CastFor(game, it, "{2}{W}{B}");
        Assert.Equal((Zone.Battlefield, true, Zone.Hand), (In(game, it), Tapped(game, it), In(game, free)));
        Combat(game, Step.CombatDamage, [free]);
        Assert.Equal((17, Zone.Battlefield), (Life(game, P1), In(game, dead)));
        Dies(game, dead);
        game.Emit(new CombatEnded());
        Next(game, P0);
        Hit(game, it, P1, 3);
        Assert.Equal(Zone.Hand, In(game, dead));
    }

    [Fact]
    public void Razor_Hippogriff_returns_an_artifact_and_gains_its_mana_value()
    {
        var game = Start(new Do("Elf|Ring"));
        var (ring, elf) = (Put(game, Thing("Ring", "{4}", "Artifact"), P0, Zone.Graveyard), Mine(game, "Elf", zone: Zone.Graveyard));
        var it = Play(game, "Razor Hippogriff", "{3}{W}{W}");
        Assert.Equal(("Hand,Graveyard", 24, true), (Zones(game, ring, elf), Life(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Mirkwood_Elk_returns_an_elf_and_gains_its_power()
    {
        var game = Start(new Do("Bear|Elf"));
        var (bear, elf) = (Mine(game, "Bear", type: "Bear", zone: Zone.Graveyard), Mine(game, "Elf", 3, 1, zone: Zone.Graveyard));
        var it = Play(game, "Mirkwood Elk", "{5}{G}");
        Assert.Equal(("Graveyard,Hand", 23, true), (Zones(game, bear, elf), Life(game), Has(game, it, "Trample")));
        Move(game, elf, Zone.Graveyard);
        Fight(game, [it]);
        Assert.Equal((Zone.Hand, 26, 14), (In(game, elf), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Creature", true, Zone.Battlefield)]
    [InlineData("Creature", false, Zone.Exile)]
    [InlineData("Sorcery", true, Zone.Exile)]
    public void Body_Snatcher_is_exiled_unless_you_discard_a_creature_card(string type, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var card = Put(game, Thing("Held", "{1}", type), P0, Zone.Hand);
        var it = Play(game, "Body Snatcher", "{2}{B}{B}");
        Assert.Equal((zone, zone == Zone.Battlefield ? Zone.Graveyard : Zone.Hand), (In(game, it), In(game, card)));
    }

    [Theory]
    [InlineData("Mine", Zone.Battlefield)]
    [InlineData("Body Snatcher", Zone.Graveyard)]
    public void Body_Snatcher_dying_is_exiled_and_returns_a_creature(string wants, Zone zone)
    {
        var game = Start(new Do(wants));
        var mine = Mine(game, zone: Zone.Graveyard);
        var it = Put(game, "Body Snatcher");
        Dies(game, it);
        Assert.Equal((zone, Zone.Exile), (In(game, mine), In(game, it)));
    }

    [Fact]
    public void Cleric_Class_rises_to_return_a_creature_and_gain_its_toughness()
    {
        var game = Start(new Do("Mine|Dead"));
        var (mine, dead) = (Mine(game), Mine(game, "Dead", 1, 4, zone: Zone.Graveyard));
        var it = Play(game, "Cleric Class", "{W}");
        Mana(game);
        game.ChangeLife(P0, 2, "test");
        Settle(game);
        Assert.Equal((23, 0), (Life(game), Counters(game, mine)));
        Assert.False(Offered(game, it, "{4}{W}", "level 3"));
        Pay(game, it, "{3}{W}", "level 2");
        game.ChangeLife(P0, 1, "test");
        Settle(game);
        Assert.Equal((25, 1), (Life(game), Counters(game, mine)));
        Pay(game, it, "{4}{W}", "level 3");
        Assert.Equal((Zone.Battlefield, 30, 2), (In(game, dead), Life(game), Counters(game, mine)));
    }

    [Fact]
    public void Phyrexian_Delver_pays_life_for_the_creature_it_returns()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, cost: "{4}{G}", zone: Zone.Graveyard);
        Play(game, "Phyrexian Delver", "{3}{B}{B}");
        Assert.Equal((Zone.Battlefield, 15), (In(game, mine), Life(game)));
    }

    [Fact]
    public void Day_of_the_Dragons_trades_your_creatures_for_dragons_while_it_stays()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game), Foe(game)];
        Cast(game, "Raise the Alarm");
        var it = Play(game, "Day of the Dragons", "{4}{U}{U}{U}");
        Assert.Equal(("Exile,Exile,Battlefield", 4), (Zones(game, all), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal(("5/5 Red Creature Dragon", true), (Looks(game, x.Id), Has(game, x.Id, "Flying"))));
        var (own, theirs) = (Mine(game, type: "Dragon"), Foe(game, type: "Dragon"));
        Dies(game, Tokens(game)[0].Id);
        Move(game, it, Zone.Hand);
        Assert.Equal(("Battlefield,Battlefield,Battlefield", 0, "Graveyard,Battlefield"), (Zones(game, all), Tokens(game).Count, Zones(game, own, theirs)));
    }

    [Fact]
    public void Skullwinder_returns_a_card_to_each_player()
    {
        var game = Start(new Do("Bad|Mine|P1"), new Do("Good"));
        ObjectId[] all = [Mine(game, zone: Zone.Graveyard), Mine(game, "Other", zone: Zone.Graveyard), Foe(game, "Bad", zone: Zone.Graveyard), Put(game, Junk("Good"), P1, Zone.Graveyard)];
        var it = Play(game, "Skullwinder", "{2}{G}");
        Assert.Equal(("Hand,Graveyard,Graveyard,Hand", "Good", true), (Zones(game, all), InHand(game, P1), Has(game, it, "Deathtouch")));
    }

    [Fact]
    public void Arjun_swaps_your_hand_for_as_many_cards()
    {
        var game = Start(new Orders("B|A", new Do("P1")));
        var it = Play(game, "Arjun, the Shifting Flame", "{4}{U}{R}");
        Put(game, Junk("A"), P0, Zone.Hand); Put(game, Junk("B"), P0, Zone.Hand);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal("A,B", InHand(game));
        Cast(game, "Lightning Bolt");
        Assert.Equal(("Forest,Forest", "A,B", 40, true), (InHand(game), AtBottom(game, 2), Library(game), Has(game, it, "Flying")));
        Assert.Equal("A", game.State.Object(game.P0().Library[^1]).Card.Name);
    }

    [Theory]
    [InlineData("Theirs", Zone.Battlefield, true)]
    [InlineData("Soldier", Zone.Battlefield, false)]
    [InlineData("nothing", Zone.Battlefield, false)]
    public void The_Mighty_Thor_flickers_a_nontoken_artifact_or_creature(string wants, Zone zone, bool returned)
    {
        var game = Start(new Do(wants, few: true));
        var theirs = Put(game, Creature("Theirs"), P1);
        Cast(game, "Raise the Alarm");
        Count(game, theirs, "+1/+1", 1);
        var it = Play(game, "The Mighty Thor, Jane Foster", "{1}{W}{U}");
        Fight(game, [it]);
        Assert.Equal((zone, returned, returned ? 0 : 1, 2, P1), (In(game, theirs), Tapped(game, theirs), Counters(game, theirs), Tokens(game).Count, Whose(game, theirs)));
        Assert.True(Has(game, it, "Flying"));
        Combat(game, Step.Main2, []);
        Cast(game, "Bonesplitter");
        Assert.Equal(1, Hand(game));
        Cast(game, "Ornithopter");
        Enter(game, "Bonesplitter", P1);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void The_Mighty_Thor_returns_a_stolen_creature_to_its_owner()
    {
        var game = Start(new Do("Theirs"));
        var it = Put(game, "The Mighty Thor, Jane Foster");
        var theirs = Foe(game, "Theirs");
        game.Emit(new ControlChanged(theirs, P0));
        Assert.Equal(P0, Whose(game, theirs));
        Attack(game, it);
        Assert.Equal((P1, Zone.Battlefield), (Whose(game, theirs), In(game, theirs)));
    }

    [Theory]
    [InlineData(false, Zone.Hand)]
    [InlineData(true, Zone.Graveyard)]
    public void Night_Nurse_returns_a_permanent_card_buried_this_turn(bool earlier, Zone zone)
    {
        var game = Start(new Do("Junk|Mine"));
        var (junk, mine) = (Put(game, Junk(), P0, Zone.Graveyard), Mine(game, zone: Zone.Graveyard));
        if (earlier) Next(game, P0);
        var it = Play(game, "Night Nurse, Healer of Heroes", "{1}{W}");
        Assert.Equal((zone, Zone.Graveyard, true, true), (In(game, mine), In(game, junk), Has(game, it, "Flash"), Has(game, it, "Lifelink")));
    }

    [Fact]
    public void Ignorant_Bliss_hides_your_hand_until_the_end_step_and_draws()
    {
        var game = Start();
        ObjectId[] cards = [Put(game, Junk("A"), P0, Zone.Hand), Put(game, Junk("B"), P0, Zone.Hand)];
        Play(game, "Ignorant Bliss", "{1}{R}");
        Assert.Equal(("Exile,Exile", 0, true), (Zones(game, cards), Hand(game), cards.All(x => game.State.Object(x).FaceDown)));
        Begin(game, Step.End);
        Assert.Equal("A,B,Forest", InHand(game));
        Next(game, P1, Step.End);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Brago_flickers_any_number_of_your_nonland_permanents()
    {
        var game = Start(new Do("Brago, King Eternal|Mine|Ring|Forest|Foe"));
        ObjectId[] all = [Mine(game), Put(game, Thing("Ring", "{1}", "Artifact"), P0), Put(game, "Forest"), Foe(game)];
        game.Emit(new Tapped(all[2]));
        var it = Play(game, "Brago, King Eternal", "{2}{W}{U}");
        Assert.True(Has(game, it, "Flying"));
        foreach (var id in all) Count(game, id, "charge", 1);
        Hit(game, it, P1, 1, false);
        Assert.Equal(1, Counters(game, all[0], "charge"));
        Fight(game, [it]);
        Assert.Equal((0, 0, 1, 1, false), (Counters(game, all[0], "charge"), Counters(game, all[1], "charge"), Counters(game, all[2], "charge"), Counters(game, all[3], "charge"), Tapped(game, it)));
        Assert.Equal("Battlefield,Battlefield", Zones(game, all[..2]));
    }

    [Theory]
    [InlineData("Photon, Lady of Light", "{3}{W}")]
    [InlineData("Flickering Hound", "{3}{W}")]
    [InlineData("Teleportation Circle", "{3}{W}")]
    public void It_flickers_a_creature_of_yours(string name, string cost)
    {
        var game = Start(new Do($"Foe|{name}|Mine", few: true));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, name, cost);
        foreach (var id in new[] { mine, foe, it }) Count(game, id, "charge", 1);
        void Does(PlayerId who)
        {
            if (name[0] == 'P') Attack(game, who == P0 ? it : foe);
            else if (name[0] == 'F') { if (who == P0) Cast(game, Creature("Spell")); else Cast(game, "Raise the Alarm"); }
            else Begin(game, Step.End, who);
        }
        Does(P1);
        Assert.Equal(1, Counters(game, mine, "charge"));
        Does(P0);
        Assert.Equal((0, 1, 1, Zone.Battlefield), (Counters(game, mine, "charge"), Counters(game, foe, "charge"), Counters(game, it, "charge"), In(game, mine)));
        if (name[0] == 'P') Assert.True(Has(game, it, "Flying"));
    }

    [Fact]
    public void Teleportation_Circle_takes_an_artifact_too_and_a_token_is_gone()
    {
        var game = Start(new Do("Ring|Soldier"));
        Put(game, "Teleportation Circle");
        var ring = Put(game, Thing("Ring", "{1}", "Artifact"), P0);
        Count(game, ring, "charge", 1);
        Cast(game, "Raise the Alarm");
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield, 2), (Counters(game, ring, "charge"), In(game, ring), Tokens(game).Count));
        Move(game, ring, Zone.Hand);
        Begin(game, Step.End);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("Alabaster Dragon", false)]
    [InlineData("Alabaster Dragon", true)]
    [InlineData("Angel of Fury", false)]
    [InlineData("Angel of Fury", true)]
    public void It_is_shuffled_into_the_library_from_the_graveyard_alone(string name, bool gone)
    {
        var game = Start();
        var it = Put(game, name);
        Moving(game, it);
        if (gone) game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal((gone ? Zone.Exile : Zone.Library, gone ? 40 : 41), (In(game, it), Library(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tower_Winder_searches_the_graveyard_alone_if_you_like(bool library)
    {
        var game = Start(new Do(yes: library));
        Put(game, "Command Tower", P0, Zone.Graveyard);
        Top(game, Junk("Red herring"));
        Cast(game, "Tower Winder");
        Assert.Equal(("Command Tower", !library), (InHand(game), OnTop(game, 1) == "Red herring"));
    }

    [Fact]
    public void Ponder_asks_about_the_shuffling_alone()
    {
        var asked = new Asked(new Do(yes: false));
        var game = Start(asked);
        Cast(game, "Ponder");
        Assert.Contains("You may shuffle?", asked.Prompts);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("Hotshot Investigators")]
    [InlineData("Nurturing Pixie")]
    [InlineData("Mirkwood Nurturer")]
    [InlineData("Zephyr Sentinel")]
    public void A_token_it_returned_counts_though_it_is_gone(string name)
    {
        var game = Start(new Do("Soldier", few: true));
        Cast(game, "Raise the Alarm");
        var it = Cast(game, name);
        Assert.Equal(name == "Hotshot Investigators" ? (1, 0, true) : (1, 1, false), (Tokens(game).Count(x => x.Card.Name == "Soldier"), Counters(game, it), Tokens(game).Any(x => Is(game, x.Id, "Clue"))));
    }

    [Fact]
    public void Abu_Jafar_dying_after_combat_takes_nobody_with_him()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Abu Ja'far"), Foe(game, power: 0));
        Next(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(Zone.Battlefield, In(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Jenova_draws_for_a_mutant_that_dies_with_her()
    {
        var game = Start();
        var (it, mutant) = (Put(game, "Jenova, Ancient Calamity"), Mine(game, type: "Mutant"));
        game.DestroyTogether([it, mutant]);
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Day_of_the_Dragons_gone_in_response_exiles_the_creatures_for_good()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Entering(game, "Day of the Dragons");
        Move(game, it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Exile, 1), (In(game, mine), Tokens(game).Count));
    }

    [Fact]
    public void Extraction_Specialist_gone_in_response_leaves_the_creature_free()
    {
        var game = Start();
        var mine = Mine(game, zone: Zone.Graveyard);
        Move(game, Entering(game, "Extraction Specialist"), Zone.Exile);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [mine]);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Ignorant_Bliss_in_an_end_step_lasts_until_the_next_one()
    {
        var game = Start();
        Put(game, Junk("A"), P0, Zone.Hand);
        Begin(game, Step.End);
        Cast(game, "Ignorant Bliss");
        Assert.Equal(0, Hand(game));
        Next(game, P1);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.End, P1);
        Assert.Equal("A,Forest", InHand(game));
    }

    [Fact]
    public void Cleric_Class_counts_the_toughness_the_creature_has_on_the_battlefield()
    {
        var game = Start(new Do("Dead"));
        Put(game, "Glorious Anthem");
        Mine(game, "Dead", 1, 4, zone: Zone.Graveyard);
        var it = Put(game, "Cleric Class");
        Use(game, it, "level 2");
        Use(game, it, "level 3");
        Assert.Equal(26, Life(game));
    }
}
