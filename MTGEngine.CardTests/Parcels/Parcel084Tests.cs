namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 084: triggers that do two things, the second often with what the first came to: destroy and gain, draw and discard, tap and hold.</summary>
public sealed class Parcel084Tests : CardPlay
{
    const int FaceDown = -3, Warp = -12;

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string has = null) => Put(game, With(Creature(name, power, toughness, type, cost), has), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string has = null) => Put(game, With(Creature(name, power, toughness, type, cost), has), P1);

    static CardDefinition With(CardDefinition card, string keyword) => keyword is null ? card : card with { Keywords = [keyword] };

    static CardDefinition Token(string name = "Token", int power = 1, int toughness = 1, string type = "Bear") => Creature(name, power, toughness, type) with { IsToken = true };

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId[] Lands(Game game, int count, PlayerId? of = null, string name = "Swamp", bool tapped = false)
    {
        var lands = Enumerable.Range(0, count).Select(_ => Put(game, name, of)).ToArray();
        foreach (var land in lands.Where(_ => tapped)) game.Emit(new Tapped(land));
        return lands;
    }

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Graves(Game game) => $"{game.P0().Graveyard.Count}:{game.P1().Graveyard.Count}";

    static string TappedOf(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? 'T' : 'u'));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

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

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Combat(game, step, []);
        if (steps.Length == 0) Begin(game, Step.Main1, player);
    }

    static bool For(Game game, ObjectId card, string mana, int? way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card && (way is null || cast.Alternative == way));
    }

    /// <summary>Casts the card from where it is for just this mana.</summary>
    static void As(Game game, ObjectId card, string mana, int? way = null, PlayerId? by = null, bool settle = true)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).First(x => x is CastSpell cast && cast.Card == card && (way is null || cast.Alternative == way)), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        game.Emit(new SummoningSicknessCleared(by ?? P0));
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

    /// <summary>Equips and sees what it costs.</summary>
    static void Equip(Game game, ObjectId equipment, string mana, ObjectId to)
    {
        Pay(game, equipment, mana, "equip");
        Assert.Equal(to, game.State.Object(equipment).AttachedTo);
    }

    // ---- destroy, and … ----

    [Fact]
    public void Urabrasks_Forge_makes_a_bigger_Horror_each_turn()
    {
        var game = Start();
        var forge = Play(game, "Urabrask's Forge", "{2}{R}");
        var other = Put(game, Token(), P0);
        Combat(game, Step.BeginCombat, []);
        var horror = Tokens(game).Single(x => x.Id != other).Id;
        Assert.Equal((1, "1/1 Red Creature Horror Phyrexian", true, true), (Counters(game, forge, "oil"), Looks(game, horror), Has(game, horror, "Trample"), Has(game, horror, "Haste")));
        Combat(game, Step.End, []);
        Assert.Equal(other, Tokens(game).Single().Id);
        Turn(game, P1, Step.BeginCombat);
        Assert.Single(Tokens(game));
        Turn(game, P0, Step.BeginCombat);
        horror = Tokens(game).Single(x => x.Id != other).Id;
        Assert.Equal((2, "2/1"), (Counters(game, forge, "oil"), PT(game, horror)));
        Count(game, forge, "oil", 3);
        Assert.Equal("2/1", PT(game, horror));
    }

    [Theory]
    [InlineData("Foe", 24, Zone.Graveyard)]
    [InlineData("Indestructible", 24, Zone.Battlefield)]
    [InlineData(null, 20, Zone.Battlefield)]
    public void Vengeant_Vampire_avenges_its_death(string foe, int life, Zone zone)
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Mine(game);
        var it = Play(game, "Vengeant Vampire", "{4}{B}{B}");
        var them = foe is null ? mine : Foe(game, has: foe == "Foe" ? null : foe);
        Assert.True(Has(game, it, "Lifelink"));
        Dies(game, it);
        Assert.Equal((life, zone, Zone.Battlefield), (Life(game), In(game, them), In(game, mine)));
    }

    [Theory]
    [InlineData(true, 23)]
    [InlineData(false, 20)]
    public void Lamentation_destroys_a_creature_of_theirs(bool foe, int life)
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Mine(game);
        var them = foe ? Foe(game) : mine;
        Play(game, "Lamentation", "{5}{B}");
        Assert.Equal((life, foe ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (Life(game), In(game, them), In(game, mine)));
    }

    [Fact]
    public void Lamentation_has_an_encore()
    {
        var game = Start();
        var it = Dead(game, Named("Lamentation"));
        var foe = Foe(game);
        OnlyAsASorcery(game, it, "{6}{B}{B}");
        Pay(game, it, "{6}{B}{B}");
        var token = Tokens(game).Single().Id;
        Assert.Equal((Zone.Exile, "5/4 Black Creature Elemental Incarnation", true, Zone.Graveyard, 23), (In(game, it), Looks(game, token), Has(game, token, "Haste"), In(game, foe), Life(game)));
        Fight(game, []);
        Assert.Equal(15, Life(game, P1));
        Combat(game, Step.End, []);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Ori_destroys_their_artifacts_and_enchantments_and_heals_for_each()
    {
        var game = Start();
        var gone = new[] { Put(game, Thing("Rock", "{2}", "Artifact"), P1), Put(game, Thing("Aura", "{2}", "Enchantment"), P1), Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P1) };
        var stay = new[] { Put(game, With(Thing("Darksteel", "{2}", "Artifact"), "Indestructible"), P1), Foe(game), Put(game, Thing("Mine", "{2}", "Artifact"), P0) };
        Play(game, "Ori, Plate Stacker", "{5}{W}{W}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard", "Battlefield,Battlefield,Battlefield", "23:20"), (Zones(game, gone), Zones(game, stay), Lives(game)));
    }

    [Theory]
    [InlineData(2, 22, 1)]
    [InlineData(0, 20, 0)]
    public void Ob_Nixilis_destroys_what_is_tapped_and_makes_an_Angel_where_life_was_gained(int tapped, int life, int angels)
    {
        var game = Start();
        var mine = Mine(game);
        var them = new[] { Foe(game), Foe(game), Foe(game) };
        foreach (var id in them.Take(tapped).Append(mine)) game.Emit(new Tapped(id));
        var it = Play(game, "Ob Nixilis, the Ascended", "{5}{W}{W}");
        Assert.Equal((life, 3 - tapped, Zone.Battlefield, true), (Life(game), On(game, "Foe", P1), In(game, mine), Has(game, it, "Flying")));
        Combat(game, Step.End, []);
        Assert.Equal(angels, Tokens(game).Count);
        foreach (var angel in Tokens(game)) Assert.Equal(("4/4 White Creature Angel", true), (Looks(game, angel.Id), Has(game, angel.Id, "Flying")));
        Turn(game, P1);
        Gain(game, P1, 2);
        Combat(game, Step.End, []);
        Assert.Equal(angels, Tokens(game).Count);
        Turn(game, P1);
        Gain(game, P0, 1);
        Combat(game, Step.End, []);
        Assert.Equal(angels + 1, Tokens(game).Count);
    }

    [Fact]
    public void Bane_of_Progress_grows_by_what_it_destroys_on_both_sides()
    {
        var game = Start();
        var gone = new[] { Put(game, Thing("Rock", "{2}", "Artifact"), P0), Put(game, Thing("Aura", "{2}", "Enchantment"), P1), Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P1) };
        var stay = new[] { Put(game, With(Thing("Darksteel", "{2}", "Artifact"), "Indestructible"), P1), Foe(game), Mine(game) };
        var it = Play(game, "Bane of Progress", "{4}{G}{G}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard", "Battlefield,Battlefield,Battlefield", 3, "5/5"), (Zones(game, gone), Zones(game, stay), Counters(game, it), PT(game, it)));
    }

    [Fact]
    public void Pure_Reflection_leaves_only_the_last_casters_Reflection()
    {
        var game = Start();
        Play(game, "Pure Reflection", "{2}{W}");
        Turn(game, P1);
        Cast(game, Creature("Three", cost: "{2}{G}"), P1);
        Turn(game, P0);
        var first = Assert.Single(Tokens(game, P1)).Id;
        Assert.Equal("3/3 White Creature Reflection", Looks(game, first));
        Cast(game, Thing("Rock", "{4}", "Artifact"));
        Assert.Equal((Zone.Battlefield, 0), (In(game, first), Tokens(game).Count));
        var spell = Cast(game, Creature("Four", cost: "{3}{G}"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, 0, "4/4"), (In(game, spell), Tokens(game, P1).Count, PT(game, Tokens(game).Single().Id)));
    }

    [Theory]
    [InlineData("Land", true, Zone.Graveyard, 1)]
    [InlineData("Land", false, Zone.Graveyard, 0)]
    [InlineData("Indestructible", true, Zone.Battlefield, 1)]
    public void Sandworm_destroys_a_land_and_its_controller_may_find_another(string land, bool yes, Zone zone, int found)
    {
        var game = Start(new Do("Target"), new Do(yes: yes, few: !yes));
        var target = Put(game, With(Thing("Target", "{0}", "Land"), land == "Land" ? null : land), P1);
        var it = Play(game, "Sandworm", "{4}{R}");
        Assert.Equal((zone, found, 0, true), (In(game, target), On(game, "Plains", P1), On(game, "Forest"), Has(game, it, "Haste")));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Plains"), x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData("Special", Zone.Graveyard, 1)]
    [InlineData("Swamp", Zone.Battlefield, 0)]
    public void White_Orchid_Phantom_destroys_a_nonbasic_land(string land, Zone zone, int found)
    {
        var game = Start(new Do("Target|Swamp"));
        var target = Put(game, land == "Swamp" ? Named("Swamp") : Thing("Target", "{0}", "Land"), P1);
        var it = Play(game, "White Orchid Phantom", "{W}{W}");
        Assert.Equal((zone, found, true, true), (In(game, target), On(game, "Plains", P1), Has(game, it, "Flying"), Has(game, it, "First strike") || Has(game, it, "FirstStrike")));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Plains"), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void White_Orchid_Phantom_may_leave_the_lands_alone()
    {
        var game = Start(new Do(few: true, wants: "nothing"));
        var target = Put(game, Thing("Target", "{0}", "Land"), P1);
        Play(game, "White Orchid Phantom", "{W}{W}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, target), On(game, "Plains", P1)));
    }

    [Fact]
    public void Whiptongue_Hydra_eats_every_flyer()
    {
        var game = Start();
        var gone = new[] { Foe(game, has: "Flying"), Mine(game, has: "Flying") };
        var stay = new[] { Foe(game), Mine(game) };
        var it = Play(game, "Whiptongue Hydra", "{5}{G}");
        Assert.Equal(("Graveyard,Graveyard", "Battlefield,Battlefield", "6/6", true), (Zones(game, gone), Zones(game, stay), PT(game, it), Has(game, it, "Reach")));
    }

    [Fact]
    public void Highcliff_Felidar_takes_their_strongest_and_its_controller_chooses_between_two()
    {
        var game = Start(new Do("Small|Second"), new Do("First"));
        var (small, first, second, mine) = (Foe(game, "Small"), Foe(game, "First", 4), Foe(game, "Second", 4), Mine(game, power: 9));
        var it = Play(game, "Highcliff Felidar", "{5}{W}{W}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Battlefield", true), (Zones(game, small, first, second, mine), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Engulfing_Slagwurm_swallows_what_it_fights(bool attacks)
    {
        var game = Start();
        var it = Play(game, "Engulfing Slagwurm", "{5}{G}{G}");
        var (one, two) = (Foe(game, "One", 5, 3), Foe(game, "Two", 5, 4, has: "Indestructible"));
        if (attacks) Fight(game, [it], (one, it), (two, it));
        else
        {
            Turn(game, P1);
            Fight(game, [one, two], (it, one));
        }
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, attacks ? "27:20" : "18:20", attacks ? 5 : 0), (In(game, one), In(game, two), Lives(game), game.State.Object(it).Damage));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kudzu_creeps_from_land_to_land(bool moves)
    {
        var game = Start(new Do("Theirs|Third"), new Do("Home", yes: moves, few: !moves));
        var (theirs, home) = (Put(game, Thing("Theirs", "{0}", "Land"), P1), Put(game, Thing("Home", "{0}", "Land"), P0));
        game.Emit(new Tapped(home));
        var kudzu = Play(game, "Kudzu", "{1}{G}{G}");
        Assert.Equal(theirs, game.State.Object(kudzu).AttachedTo);
        game.Tap(theirs);
        Settle(game);
        Assert.Equal((Zone.Graveyard, moves ? Zone.Battlefield : Zone.Graveyard, moves ? home : (ObjectId?)null), (In(game, theirs), In(game, kudzu), game.State.Object(kudzu).AttachedTo));
        if (!moves) return;
        var third = Put(game, Thing("Third", "{0}", "Land"), P1);
        game.Emit(new Untapped(home));
        game.Tap(home);
        Settle(game);
        Assert.Equal((Zone.Graveyard, third), (In(game, home), game.State.Object(kudzu).AttachedTo));
    }

    // ---- draw and discard ----

    [Fact]
    public void Noggle_Ransacker_has_each_player_draw_two_and_lose_one_by_chance()
    {
        var game = Start();
        As(game, Held(game, Named("Noggle Ransacker")), "{2}{R}");
        Assert.Equal(("1:1", "1:1", 38, 38), (Hands(game), Graves(game), Library(game), Library(game, P1)));
    }

    [Fact]
    public void Noggle_Ransacker_leaves_the_discard_to_chance()
    {
        var gone = new HashSet<string>();
        for (var before = 0; before < 40; before++)
        {
            var asked = new Asked(new Do("Old"));
            var game = Start(asked);
            for (var i = 0; i < before; i++) game.Rng.Next();
            Held(game, Bear with { Name = "Old" });
            Cast(game, "Noggle Ransacker");
            gone.Add(game.State.Object(game.P0().Graveyard.Single()).Card.Name);
            Assert.DoesNotContain(asked.Prompts, x => x.Contains("discard", StringComparison.OrdinalIgnoreCase));
        }
        Assert.Equal(2, gone.Count);
    }

    [Fact]
    public void Casting_of_Bones_lets_go_of_one_of_the_three()
    {
        var game = Start(new Do("Foe|Old|New"));
        var foe = Foe(game);
        var old = Held(game, Creature("Old"));
        Play(game, "Casting of Bones", "{2}{B}");
        var fresh = Top(game, Creature("New"));
        Dies(game, foe);
        Assert.Equal((3, Zone.Hand, Zone.Graveyard), (Hand(game), In(game, old), In(game, fresh)));
    }

    [Theory]
    [InlineData("Fallen", "4/4 Black Green Creature Bear Zombie")]
    [InlineData(null, "4/4 Blue Black Creature Zombie")]
    public void Invasion_of_Amonkhet_mills_and_comes_back_as_a_copy(string copied, string looks)
    {
        var game = Start(new Do("Fallen", no: copied is null ? "copy" : null, few: true), new Do());
        Held(game, Bear, P1);
        Held(game, Bear, P1);
        var fallen = Dead(game, With(Creature("Fallen", 1, 1), "Flying"), P1);
        var siege = Play(game, "Invasion of Amonkhet // Lazotep Convert", "{1}{U}{B}");
        Assert.Equal(("1:1", "3:5", 36), (Hands(game), Graves(game), Library(game)));
        Assert.Equal(4, Counters(game, siege, "defense"));
        Hit(game, Mine(game), siege, 4);
        Assert.Equal((Zone.Battlefield, looks, copied is not null), (In(game, siege), Looks(game, siege), Has(game, siege, "Flying")));
        Assert.Equal(Zone.Graveyard, In(game, fallen));
    }

    [Theory]
    [InlineData("Consider", 0, "Hand")]
    [InlineData("Consider", 1, "Battlefield")]
    [InlineData("Preordain", 0, "Battlefield")]
    public void Disinformation_Campaign_comes_back_for_a_surveil(string spell, int who, string zone)
    {
        var game = Start();
        Held(game, Bear, P1);
        Held(game, Bear, P1);
        var it = Play(game, "Disinformation Campaign", "{1}{U}{B}");
        Assert.Equal("1:1", Hands(game));
        Cast(game, spell, new PlayerId(who));
        Assert.Equal(zone, Zones(game, it));
    }

    [Theory]
    [InlineData(1, "0:0")]
    [InlineData(0, "1:0")]
    public void Refurbished_Familiar_draws_for_an_empty_hand(int held, string hands)
    {
        var game = Start();
        for (var i = 0; i < held; i++) Held(game, Bear, P1);
        Put(game, Thing("Rock", "{2}", "Artifact"), P0);
        Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        var it = Play(game, "Refurbished Familiar", "{2}{B}");
        Assert.Equal((hands, true), (Hands(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(1, "3/3")]
    [InlineData(0, "5/5")]
    public void Skullslither_Worm_grows_for_an_empty_hand(int held, string size)
    {
        var game = Start();
        for (var i = 0; i < held; i++) Held(game, Bear, P1);
        var mine = Held(game, Bear);
        var it = Play(game, "Skullslither Worm", "{3}{B}");
        Assert.Equal((size, 0, Zone.Hand), (PT(game, it), Hand(game, P1), In(game, mine)));
    }

    [Fact]
    public void Basilica_Bell_Haunt_takes_a_card_and_gives_life()
    {
        var game = Start(second: new Do("Give"));
        var (keep, give, mine) = (Held(game, Creature("Keep"), P1), Held(game, Creature("Give"), P1), Held(game, Bear));
        Play(game, "Basilica Bell-Haunt", "{W}{W}{B}{B}");
        Assert.Equal(("Hand,Graveyard,Hand", "23:20"), (Zones(game, keep, give, mine), Lives(game)));
    }

    [Fact]
    public void Arbiter_of_Woe_is_paid_for_with_a_creature()
    {
        var game = Start();
        Held(game, Bear, P1);
        var it = Held(game, Named("Arbiter of Woe"));
        Assert.False(For(game, it, "{4}{B}{B}"));
        var mine = Mine(game);
        As(game, it, "{4}{B}{B}");
        Assert.Equal((Zone.Graveyard, "1:0", "22:18", true), (In(game, mine), Hands(game), Lives(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Artifact Creature", "Creature", 2)]
    [InlineData("Artifact", "Creature Land", 3)]
    [InlineData("Artifact", null, 1)]
    [InlineData(null, null, 0)]
    public void Kefka_draws_for_each_card_type_discarded(string mine, string theirs, int drawn)
    {
        var game = Start();
        void Hold(string types, PlayerId who) { if (types is not null) Held(game, Thing("Held", "{2}", types.Split(' ')), who); }
        Hold(mine, P0);
        Hold(theirs, P1);
        var it = Play(game, "Kefka, Court Mage // Kefka, Ruler of Ruin", "{2}{U}{B}{R}");
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
        if (drawn != 1) return;
        Held(game, Thing("Rite", "{2}", "Sorcery"), P1);
        Fight(game, [it]);
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Kefka_turns_into_the_Ruler_of_Ruin()
    {
        var game = Start(second: new Do("Plains"));
        var it = Play(game, "Kefka, Court Mage // Kefka, Ruler of Ruin", "{2}{U}{B}{R}");
        var (land, foe) = (Put(game, "Plains", P1), Foe(game));
        OnlyAsASorcery(game, it, "{8}");
        Pay(game, it, "{8}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, "5/7", true), (In(game, land), In(game, foe), PT(game, it), Has(game, it, "Flying")));
        var hand = Hand(game);
        Gain(game, P1, -3);
        Gain(game, P0, -2);
        Assert.Equal(hand + 3, Hand(game));
        Turn(game, P1);
        Gain(game, P1, -3);
        Assert.Equal(hand + 3, Hand(game));
    }

    [Fact]
    public void Psychic_Symbiont_trades_a_card()
    {
        var game = Start(second: new Do("Give"));
        var (keep, give) = (Held(game, Creature("Keep"), P1), Held(game, Creature("Give"), P1));
        var it = Play(game, "Psychic Symbiont", "{4}{U}{B}");
        Assert.Equal(("Hand,Graveyard", "1:1", true), (Zones(game, keep, give), Hands(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Bear|Forest", 1)]
    [InlineData("Bear|Bear", 2)]
    [InlineData("Bear", 1)]
    [InlineData("", 0)]
    public void Seasoned_Pyromancer_turns_nonland_cards_into_Elementals(string held, int elementals)
    {
        var game = Start();
        foreach (var name in held.Split('|', StringSplitOptions.RemoveEmptyEntries)) Held(game, name == "Bear" ? Bear : Named(name));
        Play(game, "Seasoned Pyromancer", "{1}{R}{R}");
        Assert.Equal((2, elementals), (Hand(game), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Red Creature Elemental", Looks(game, x.Id)));
    }

    [Fact]
    public void Seasoned_Pyromancer_burns_on_from_the_graveyard()
    {
        var game = Start();
        var it = Dead(game, Named("Seasoned Pyromancer"));
        Pay(game, it, "{3}{R}{R}");
        Assert.Equal((Zone.Exile, "1/1 Red Creature Elemental,1/1 Red Creature Elemental"), (In(game, it), string.Join(",", Tokens(game).Select(x => Looks(game, x.Id)))));
    }

    [Theory]
    [InlineData("Five", "8/5")]
    [InlineData("Forest", "3/5")]
    public void Spellbound_Dragon_grows_by_the_discarded_cards_mana_value(string discarded, string size)
    {
        var game = Start(new Do(discarded));
        Held(game, Creature("Five", cost: "{3}{G}{G}"));
        var it = Play(game, "Spellbound Dragon", "{3}{U}{R}");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((size, 1, discarded, true), (PT(game, it), Hand(game), game.State.Object(game.P0().Graveyard.Single()).Card.Name, Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.Equal("3/5", PT(game, it));
    }

    [Fact]
    public void Benthic_Biomancer_loots_once_for_the_counters_it_gets()
    {
        var game = Start(new Do("Old"));
        var old = Held(game, Creature("Old"));
        var it = Play(game, "Benthic Biomancer", "{U}");
        var other = Mine(game);
        Count(game, other, "+1/+1", 1);
        Assert.Equal(Zone.Hand, In(game, old));
        Pay(game, it, "{1}{U}");
        Assert.Equal((1, Zone.Graveyard, 1, 39), (Counters(game, it), In(game, old), Hand(game), Library(game)));
        Pay(game, it, "{1}{U}");
        Assert.Equal((1, 39), (Counters(game, it), Library(game)));
        Count(game, it, "+1/+1", 2);
        Assert.Equal((38, 1), (Library(game), Hand(game)));
    }

    [Theory]
    [InlineData("Old", true, 1, 1)]
    [InlineData("Forest", true, 1, 0)]
    [InlineData("Old", false, 0, 0)]
    public void Teo_loots_once_as_flyers_attack(string discards, bool flying, int drawn, int counters)
    {
        var game = Start(new Do(discards + "|Mine"));
        Held(game, Creature("Old"));
        var it = Play(game, "Teo, Spirited Glider", "{3}{U}");
        var mine = Mine(game, has: flying ? "Flying" : null);
        Assert.True(Has(game, it, "Flying"));
        Fight(game, flying ? [it, mine] : [mine]);
        Assert.Equal((40 - drawn, 1, counters, 0), (Library(game), Hand(game), Counters(game, mine), Counters(game, it)));
    }

    [Fact]
    public void Tomebound_Lich_loots_as_it_enters_and_hits()
    {
        var game = Start(new Do("Old"));
        Held(game, Creature("Old"));
        var it = Play(game, "Tomebound Lich", "{1}{U}{B}");
        Assert.Equal((39, 1, 1, true, true), (Library(game), Hand(game), game.P0().Graveyard.Count, Has(game, it, "Deathtouch"), Has(game, it, "Lifelink")));
        Fight(game, [it]);
        Assert.Equal((38, 1, "21:19"), (Library(game), Hand(game), Lives(game)));
    }

    [Fact]
    public void Zephyr_Boots_carry_their_wearer_to_a_card()
    {
        var game = Start(new Do("Old|Mine"));
        var old = Held(game, Creature("Old"));
        var boots = Play(game, "Zephyr Boots", "{1}");
        var (mine, foe) = (Mine(game), Foe(game));
        Equip(game, boots, "{2}", mine);
        Assert.True(Has(game, mine, "Flying"));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((18, 39, 1, Zone.Graveyard), (Life(game, P1), Library(game), Hand(game), In(game, old)));
    }

    [Fact]
    public void Looter_il_Kor_loots_for_any_damage_to_the_opponent()
    {
        var game = Start(new Do("Old"));
        var old = Held(game, Creature("Old"));
        var it = Play(game, "Looter il-Kor", "{1}{U}");
        var foe = Foe(game);
        Assert.True(Has(game, it, "Shadow"));
        Hit(game, it, P0, 1, combat: false);
        Hit(game, it, foe, 1);
        Assert.Equal((40, Zone.Hand), (Library(game), In(game, old)));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal((39, 1, Zone.Graveyard), (Library(game), Hand(game), In(game, old)));
        Fight(game, [it], (foe, it));
        Assert.Equal((38, 1), (Library(game), Hand(game)));
    }

    [Fact]
    public void Thranduil_has_the_abilities_of_the_Elves_in_your_graveyard()
    {
        var game = Start(new Do("Aurora"));
        var aurora = Put(game, Thing("Aurora", "{2}", "Enchantment"), P1);
        var it = Play(game, "Thranduil, the Elvenking", "{2}{B}{G}{U}");
        Assert.Empty(Abilities(game, it));
        Assert.Equal("", TapsFor(game, it));
        Dead(game, Named("Llanowar Elves"));
        Dead(game, Named("Prodigal Sorcerer"));
        Dead(game, Named("Elvish Lyrist"), P1);
        Assert.Empty(Abilities(game, it));
        Assert.Equal("G", TapsFor(game, it));
        Dead(game, Named("Elvish Lyrist"));
        Pay(game, it, "{G}{T}", "destroy");
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, aurora));
    }

    [Theory]
    [InlineData("Ezuri, Renegade Leader", 0, 1)]
    [InlineData("Llanowar Elves", 0, 0)]
    [InlineData("Shalai, Voice of Plenty", 0, 0)]
    [InlineData("Ezuri, Renegade Leader", 1, 0)]
    public void Thranduil_draws_for_legendary_Elves_of_yours(string card, int who, int drawn)
    {
        var game = Start();
        Cast(game, "Thranduil, the Elvenking");
        Turn(game, new PlayerId(who));
        Cast(game, card, new PlayerId(who));
        Assert.Equal((drawn, drawn, 40 - 2 * drawn), (Hand(game), game.P0().Graveyard.Count, Library(game)));
    }

    [Fact]
    public void Riptide_Survivor_survives_by_being_turned_up()
    {
        var game = Start(new Do("Old"));
        var old = Held(game, Creature("Old"));
        Held(game, Creature("Old"));
        Play(game, "Riptide Survivor", "{2}{U}");
        Assert.Equal((2, 40), (Hand(game), Library(game)));
        var it = Held(game, Named("Riptide Survivor"));
        As(game, it, "{3}", FaceDown);
        Assert.Equal((true, "2/2", 40), (game.State.Object(it).FaceDown, PT(game, it), Library(game)));
        TurnUp(game, it, "{1}{U}{U}");
        Assert.Equal((3, 37, 2, Zone.Graveyard, "2/1"), (Hand(game), Library(game), game.P0().Graveyard.Count, In(game, old), PT(game, it)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void April_draws_as_many_as_the_damage(int bigger)
    {
        var game = Start();
        var it = Play(game, "April, Reporter of the Weird", "{2}{U}");
        Count(game, it, "+1/+1", bigger);
        Fight(game, [it]);
        Assert.Equal((1 + bigger, 38 - bigger, 1), (Hand(game), Library(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(1, 2, 3)]
    [InlineData(0, 2, 2)]
    [InlineData(0, 0, 0)]
    public void Green_Goblin_draws_for_every_card_discarded_this_turn(int held, int before, int drawn)
    {
        var game = Start();
        for (var i = 0; i < before; i++) Discard(game, P0);
        Discard(game, P1);
        for (var i = 0; i < held; i++) Held(game, Bear);
        var it = Play(game, "Green Goblin, Revenant", "{3}{B}{R}");
        Fight(game, [it]);
        Assert.Equal((drawn, held + before, true, true), (Hand(game), game.P0().Graveyard.Count, Has(game, it, "Flying"), Has(game, it, "Deathtouch")));
    }

    [Fact]
    public void Greeds_Gambit_gives_and_takes_back()
    {
        var game = Start();
        var it = Play(game, "Greed's Gambit", "{3}{B}");
        Assert.Equal((3, "26:20"), (Hand(game), Lives(game)));
        Assert.Equal(["2/1 Black Creature Bat True", "2/1 Black Creature Bat True", "2/1 Black Creature Bat True"], Tokens(game).Select(x => $"{Looks(game, x.Id)} {Has(game, x.Id, "Flying")}"));
        Combat(game, Step.End, []);
        Assert.Equal((2, "24:20", 2), (Hand(game), Lives(game), Tokens(game).Count));
        Turn(game, P1, Step.End);
        Assert.Equal((2, "24:20", 2), (Hand(game), Lives(game), Tokens(game).Count));
        Lands(game, 1);
        Mine(game);
        Mine(game);
        Held(game, Bear);
        Held(game, Bear);
        Dies(game, it);
        Assert.Equal((1, "18:20", 1), (Hand(game), Lives(game), game.State.Battlefield.Count(x => Now(game, x.Id).IsCreature)));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void Obsessive_Astronomer_trades_cards_as_day_and_night_change(int held, int discards)
    {
        var game = Start(new Do("Old", few: discards < 2));
        if (discards == 0) game = Start(new Do("nothing", number: 0, yes: false, few: true));
        for (var i = 0; i < held; i++) Held(game, Creature("Old"));
        Play(game, "Obsessive Astronomer", "{1}{R}");
        Assert.Equal(("Day", 40), (game.State.DayNight, Library(game)), new Loosely());
        game.SetDayNight("Night");
        Settle(game);
        Assert.Equal((held, discards, 40 - discards), (Hand(game), game.P0().Graveyard.Count, Library(game)));
    }

    sealed class Loosely : IEqualityComparer<(string, int)>
    {
        public bool Equals((string, int) x, (string, int) y) => string.Equals(x.Item1, y.Item1, StringComparison.OrdinalIgnoreCase) && x.Item2 == y.Item2;

        public int GetHashCode((string, int) x) => x.Item2;
    }

    [Fact]
    public void Obsessive_Astronomer_turns_with_the_day_too()
    {
        var game = Start();
        game.SetDayNight("Night");
        Play(game, "Obsessive Astronomer", "{1}{R}");
        Assert.Equal("Night", game.State.DayNight, ignoreCase: true);
        for (var i = 0; i < 3; i++) Held(game, Bear);
        game.SetDayNight("Day");
        Settle(game);
        Assert.Equal((3, 2, 38), (Hand(game), game.P0().Graveyard.Count, Library(game)));
    }

    [Fact]
    public void Anvil_of_Bogardan_gives_each_player_a_card_more_and_no_limit()
    {
        var game = Start(new Do("Old"), new Do("Old"));
        Play(game, "Anvil of Bogardan", "{2}");
        for (var i = 0; i < 9; i++) { Held(game, Creature("Old")); Held(game, Creature("Old"), P1); }
        Turn(game, P1, Step.Draw);
        Assert.Equal(("9:10", "0:1", 38), (Hands(game), Graves(game), Library(game, P1)));
        Turn(game, P0, Step.Draw);
        Assert.Equal(("10:10", "1:1", 38), (Hands(game), Graves(game), Library(game)));
        Turn(game, P1);
        Assert.Equal("10:10", Hands(game));
    }

    [Fact]
    public void Dimir_Cutpurse_swaps_a_card()
    {
        var game = Start(second: new Do("Give"));
        var (keep, give) = (Held(game, Creature("Keep"), P1), Held(game, Creature("Give"), P1));
        var it = Play(game, "Dimir Cutpurse", "{1}{U}{B}");
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("0:2", Hands(game));
        Fight(game, [it]);
        Assert.Equal(("1:1", "Hand,Graveyard"), (Hands(game), Zones(game, keep, give)));
    }

    [Fact]
    public void Fungal_Shambler_swaps_a_card_for_any_damage()
    {
        var game = Start();
        Held(game, Bear, P1);
        Held(game, Bear, P1);
        var it = Play(game, "Fungal Shambler", "{4}{B}{G}{U}");
        Assert.True(Has(game, it, "Trample"));
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal("0:2", Hands(game));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("1:1", Hands(game));
        Fight(game, [it]);
        Assert.Equal("2:0", Hands(game));
    }

    [Theory]
    [InlineData("Give", "Graveyard")]
    [InlineData("Jace Beleren", "Battlefield")]
    public void Archon_of_Cruelty_takes_and_gives_as_it_enters_and_attacks(string gives, string zone)
    {
        var game = Start(second: new Do(gives));
        var (give, land) = (Foe(game, "Give"), Put(game, "Plains", P1));
        var jace = Put(game, "Jace Beleren", P1);
        Held(game, Bear, P1);
        Held(game, Bear, P1);
        var it = Play(game, "Archon of Cruelty", "{6}{B}{B}");
        Assert.Equal((zone, "1:1", "23:17", Zone.Battlefield, true), (Zones(game, give), Hands(game), Lives(game), In(game, land), Has(game, it, "Flying")));
        Assert.Equal(zone == "Graveyard" ? Zone.Battlefield : Zone.Graveyard, In(game, jace));
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("Graveyard,Graveyard", "2:0", "26:14"), (Zones(game, give, jace), Hands(game), Lives(game)));
        Turn(game, P0, Step.Untap);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("3:0", "29:11"), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Sword_of_Feast_and_Famine_empties_a_hand_and_wakes_your_lands()
    {
        var game = Start(new Do("Mine"));
        Held(game, Bear, P1);
        var sword = Play(game, "Sword of Feast and Famine", "{3}");
        var mine = Mine(game, cost: "{W}");
        Equip(game, sword, "{2}", mine);
        var lands = Lands(game, 2, tapped: true);
        var theirs = Lands(game, 1, P1, tapped: true);
        var green = Foe(game);
        Assert.Equal("4/4", PT(game, mine));
        Fight(game, [mine], (green, mine));
        Assert.Equal((16, 0, "uu", "T", "T"), (Life(game, P1), Hand(game, P1), TappedOf(game, lands), TappedOf(game, theirs), TappedOf(game, mine)));
        Cast(game, "Doom Blade", P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Fact]
    public void Robber_Fly_empties_the_blockers_hand_once()
    {
        var game = Start();
        var it = Play(game, "Robber Fly", "{2}{R}");
        var (one, two, mine) = (Foe(game, "One", has: "Flying"), Foe(game, "Two", has: "Reach"), Held(game, Bear));
        for (var i = 0; i < 3; i++) Held(game, Bear, P1);
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it], (one, it), (two, it));
        Assert.Equal(("1:3", 3, 37, Zone.Hand), (Hands(game), game.P1().Graveyard.Count, Library(game, P1), In(game, mine)));
    }

    [Fact]
    public void Dragon_Mage_gives_everyone_seven_new_cards()
    {
        var game = Start();
        var it = Play(game, "Dragon Mage", "{5}{R}{R}");
        Held(game, Bear);
        for (var i = 0; i < 3; i++) Held(game, Bear, P1);
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal(("7:7", "1:3", 33, 33), (Hands(game), Graves(game), Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Anjes_Ravager_must_attack_for_three_new_cards(int held)
    {
        var game = Start();
        var it = Play(game, "Anje's Ravager", "{2}{R}");
        for (var i = 0; i < held; i++) Held(game, Bear);
        Fight(game, []);
        Assert.Equal((17, 3, held), (Life(game, P1), Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(true, "{1}{R}", Zone.Battlefield)]
    [InlineData(true, "{2}", Zone.Graveyard)]
    [InlineData(false, "{1}{R}", Zone.Graveyard)]
    public void Anjes_Ravager_has_madness(bool yes, string mana, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Held(game, Named("Anje's Ravager"));
        Pool(game, mana);
        game.Discard(P0, it);
        Settle(game);
        Assert.Equal((zone, zone == Zone.Battlefield ? 0 : 2), (In(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(2, "Battlefield,Graveyard,Graveyard")]
    [InlineData(0, "Battlefield,Battlefield,Battlefield")]
    [InlineData(5, "Graveyard,Graveyard,Graveyard")]
    public void Malfegor_costs_a_creature_for_each_card_of_yours(int held, string zones)
    {
        var game = Start(second: new Do("Give"));
        var them = new[] { Foe(game, "Keep"), Foe(game, "Give"), Foe(game, "Give") };
        var mine = Mine(game);
        for (var i = 0; i < held; i++) Held(game, Bear);
        var it = Play(game, "Malfegor", "{2}{B}{B}{R}{R}");
        Assert.Equal((zones, 0, held, Zone.Battlefield, true), (Zones(game, them), Hand(game), game.P0().Graveyard.Count, In(game, mine), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(3, 3, 4)]
    [InlineData(3, 0, 4)]
    [InlineData(0, 0, 1)]
    public void Colossus_of_the_Blood_Age_pays_out_as_it_dies(int held, int discards, int hand)
    {
        var game = Start(discards == 0 ? new Do("nothing", number: 0, few: true, yes: false) : new Do("Old"));
        var it = Play(game, "Colossus of the Blood Age", "{4}{R}{W}");
        Assert.Equal("23:17", Lives(game));
        for (var i = 0; i < held; i++) Held(game, Creature("Old"));
        Dies(game, it);
        Assert.Equal((hand, 40 - discards - 1, discards + 1), (Hand(game), Library(game), game.P0().Graveyard.Count));
    }

    // ---- tap and hold ----

    [Theory]
    [InlineData("Mine", "5/5 2/2 3/3", 25)]
    [InlineData("Mine|Foe|Glint Weaver", "3/3 3/3 4/4", 24)]
    [InlineData("Foe", "2/2 5/5 3/3", 23)]
    public void Glint_Weaver_hands_out_three_counters_and_heals_by_the_toughest(string targets, string sizes, int life)
    {
        var game = Start(new Do(targets));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Glint Weaver", "{5}{G}{G}");
        Assert.Equal((sizes, life, true), ($"{PT(game, mine)} {PT(game, foe)} {PT(game, it)}", Life(game), Has(game, it, "Reach")));
    }

    [Theory]
    [InlineData("", "TTTTu")]
    [InlineData("stolen", "uuuuu")]
    [InlineData("stolen and returned", "uuuuu")]
    [InlineData("dead", "uuuuu")]
    public void Shipbreaker_Kraken_holds_four_creatures_while_you_control_it(string fate, string held)
    {
        var game = Start(new Do("A|B|C|D"), new Do("Shipbreaker Kraken"));
        var it = Play(game, "Shipbreaker Kraken", "{4}{U}{U}");
        var them = "ABCDE".Select(x => Foe(game, x.ToString())).ToArray();
        game.Emit(new Tapped(them[0]));
        Pay(game, it, "{6}{U}{U}");
        Assert.Equal(("TTTTu", 4, "10/10"), (TappedOf(game, them), Counters(game, it), PT(game, it)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TTTTu", TappedOf(game, them));
        Begin(game, Step.Main1, P1);
        if (fate == "dead") Dies(game, it);
        if (fate.StartsWith("stolen"))
        {
            var magic = Cast(game, "Control Magic", P1);
            Assert.Equal(P1, Whose(game, it));
            if (fate != "stolen") Dies(game, magic);
        }
        Turn(game, P1, Step.Untap);
        Assert.Equal(held, TappedOf(game, them));
    }

    [Fact]
    public void Shipbreaker_Kraken_becomes_monstrous_once()
    {
        var game = Start(new Do("A"));
        var it = Play(game, "Shipbreaker Kraken", "{4}{U}{U}");
        Use(game, it);
        var foe = Foe(game, "A");
        Use(game, it);
        Assert.Equal((4, false), (Counters(game, it), Tapped(game, foe)));
    }

    [Theory]
    [InlineData("{G}", true)]
    [InlineData("{R}", true)]
    [InlineData("{U}", false)]
    public void Tidebinder_Mage_binds_a_red_or_green_creature(string color, bool bound)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, cost: color));
        var it = Play(game, "Tidebinder Mage", "{U}{U}");
        Turn(game, P1, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal((bound, false), (Tapped(game, foe), Tapped(game, mine)));
        Dies(game, it);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Merchant_Raiders_hold_a_creature_for_each_Pirate()
    {
        var game = Start(new Do("One|Two|Three"));
        var one = Foe(game, "One");
        var it = Play(game, "Merchant Raiders", "{3}{U}");
        Assert.True(Tapped(game, one));
        Dies(game, one);
        var (two, three) = (Foe(game, "Two"), Foe(game, "Three"));
        Mine(game);
        Foe(game, "Theirs", type: "Pirate");
        Settle(game);
        Assert.Equal("uu", TappedOf(game, two, three));
        Mine(game, type: "Pirate");
        Settle(game);
        Turn(game, P1, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("Tu", TappedOf(game, two, three));
        game.MoveToZone(it, Zone.Hand);
        Turn(game, P1, Step.Untap);
        Assert.Equal("uu", TappedOf(game, two, three));
    }

    [Fact]
    public void Merchant_Raiders_need_not_tap_anything()
    {
        var game = Start(new Do("nothing", few: true));
        var foe = Foe(game);
        Play(game, "Merchant Raiders", "{3}{U}");
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Somnophore_puts_their_creatures_to_sleep_while_it_lasts()
    {
        var game = Start(new Do("Mine|One|Two"));
        var (mine, one, two) = (Mine(game), Foe(game, "One"), Foe(game, "Two"));
        var it = Play(game, "Somnophore", "{2}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal("uTu", TappedOf(game, mine, one, two));
        game.Emit(new ControlChanged(it, P1));
        game.Emit(new Tapped(two));
        Turn(game, P1, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("Tu", TappedOf(game, one, two));
        Dies(game, it);
        Turn(game, P1, Step.Untap);
        Assert.Equal("uu", TappedOf(game, one, two));
    }

    [Theory]
    [InlineData(false, "TT")]
    [InlineData(true, "uu")]
    public void Thalakos_Dreamsower_holds_a_creature_while_it_stays_tapped(bool untaps, string after)
    {
        var game = Start(new Do("Foe", no: untaps ? null : "Untap"));
        var it = Play(game, "Thalakos Dreamsower", "{2}{U}");
        var foe = Foe(game);
        Assert.True(Has(game, it, "Shadow"));
        Fight(game, [it], (foe, it));
        Assert.Equal((19, "TT"), (Life(game, P1), TappedOf(game, it, foe)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TT", TappedOf(game, it, foe));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal(after, TappedOf(game, it, foe));
    }

    [Fact]
    public void Neko_Te_holds_what_its_wearer_strikes_and_costs_a_life_more()
    {
        var game = Start(new Do("Mine"));
        var claws = Play(game, "Neko-Te", "{3}");
        var (mine, foe) = (Mine(game), Foe(game, toughness: 5));
        Equip(game, claws, "{2}", mine);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((20, true, Zone.Graveyard), (Life(game, P1), Tapped(game, foe), In(game, mine)));
        Turn(game, P1, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        Dies(game, claws);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Neko_Te_costs_whoever_is_struck_a_life()
    {
        var game = Start(new Do("Mine"));
        var claws = Play(game, "Neko-Te", "{3}");
        var mine = Mine(game);
        Equip(game, claws, "{2}", mine);
        Fight(game, [mine]);
        Assert.Equal("20:17", Lives(game));
        Hit(game, mine, P0, 1, combat: false);
        Assert.Equal("18:17", Lives(game));
    }

    static ObjectId Mutate(Game game, string name, string mana)
    {
        var card = Held(game, Named(name));
        Assert.True(For(game, card, mana));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative != -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        return card;
    }

    [Fact]
    public void Archipelagore_taps_as_many_as_it_has_mutated()
    {
        var game = Start(new Do("Host|A|B|C"));
        var (host, them) = (Mine(game, "Host"), "ABC".Select(x => Foe(game, x.ToString())).ToArray());
        Mutate(game, "Archipelagore", "{5}{U}");
        Assert.Equal(("7/7", "Tuu"), (PT(game, host), TappedOf(game, them)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("Tuu", TappedOf(game, them));
        Turn(game, P1, Step.Untap);
        Assert.Equal("uuu", TappedOf(game, them));
        Turn(game, P0);
        Mutate(game, "Majestic Auricorn", "{3}{W}");
        Assert.Equal("TTu", TappedOf(game, them));
    }

    [Fact]
    public void Archipelagore_cast_plainly_taps_nothing()
    {
        var game = Start(new Do("A"));
        var foe = Foe(game, "A");
        var it = Play(game, "Archipelagore", "{5}{U}{U}");
        Assert.Equal(("7/7", false), (PT(game, it), Tapped(game, foe)));
    }

    /// <summary>What was tapped stays so through the next untap step of its controller, and no longer.</summary>
    static void HeldOnce(Game game, params ObjectId[] ids)
    {
        Assert.All(ids, x => Assert.True(Tapped(game, x)));
        Turn(game, P1, Step.Untap);
        Assert.All(ids, x => Assert.True(Tapped(game, x)));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.All(ids, x => Assert.False(Tapped(game, x)));
    }

    [Fact]
    public void Sharktocrab_adapts_and_taps_one_of_theirs()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Sharktocrab", "{2}{G}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Assert.False(Tapped(game, foe));
        Pay(game, it, "{2}{G}{U}");
        Assert.Equal(("5/5", false), (PT(game, it), Tapped(game, mine)));
        HeldOnce(game, foe);
        Use(game, it);
        Assert.Equal(("5/5", false), (PT(game, it), Tapped(game, foe)));
    }

    [Theory]
    [InlineData("Instant", true, "4/4")]
    [InlineData("Sorcery", true, "4/4")]
    [InlineData("Artifact", false, "4/4")]
    [InlineData("Creature", false, "3/3")]
    public void Niblis_of_Frost_freezes_for_instants_and_sorceries(string type, bool tapped, string size)
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Niblis of Frost", "{2}{U}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, Thing("Spell", "{1}", type));
        Assert.Equal((tapped, false, size, true), (Tapped(game, foe), Tapped(game, mine), PT(game, it), Has(game, it, "Flying")));
        if (tapped) HeldOnce(game, foe);
    }

    [Fact]
    public void Ojutai_taps_something_for_each_attacking_Dragon()
    {
        var game = Start(new Do("Plains|Rock|Foe"));
        var it = Play(game, "Ojutai, Soul of Winter", "{5}{W}{U}");
        var (land, rock, foe, dragon, bear) = (Put(game, "Plains", P1), Put(game, Thing("Rock", "{2}", "Artifact"), P1), Foe(game), Mine(game, type: "Dragon"), Mine(game));
        Combat(game, Step.DeclareAttackers, [bear]);
        Assert.Equal("uuu", TappedOf(game, land, rock, foe));
        game.Emit(new CombatEnded());
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("uTu", false, true, true), (TappedOf(game, land, rock, foe), Tapped(game, it), Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        HeldOnce(game, rock);
        Turn(game, P0);
        Combat(game, Step.DeclareAttackers, [dragon]);
        Assert.Equal("uTu", TappedOf(game, land, rock, foe));
    }

    [Fact]
    public void Junk_Winder_is_cheaper_for_tokens_and_taps_for_each_that_comes()
    {
        var game = Start(new Do("Plains|One|Two"));
        Put(game, Token(), P0);
        Put(game, Token(), P0);
        Put(game, Token(), P1);
        var it = Play(game, "Junk Winder", "{3}{U}{U}");
        var (land, one, two) = (Put(game, "Plains", P1), Foe(game, "One"), Foe(game, "Two"));
        Assert.Equal("5/6", PT(game, it));
        Mine(game);
        Put(game, Token(), P1);
        Settle(game);
        Assert.Equal("uuu", TappedOf(game, land, one, two));
        Put(game, Token(), P0);
        Settle(game);
        Assert.Equal("uTu", TappedOf(game, land, one, two));
        HeldOnce(game, one);
    }

    [Fact]
    public void Mana_Skimmer_sucks_a_land_dry()
    {
        var game = Start(new Do("Mine|Foe|Plains"));
        var it = Play(game, "Mana Skimmer", "{3}{B}");
        var (mine, foe, land, other) = (Put(game, Thing("Mine", "{0}", "Land"), P0), Foe(game), Put(game, "Plains", P1), Put(game, "Plains", P1));
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal((1, "uu"), (new[] { land, other }.Count(x => Tapped(game, x)), TappedOf(game, mine, foe)));
        HeldOnce(game, Tapped(game, land) ? land : other);
    }

    [Fact]
    public void Vertigo_Spawn_makes_what_it_blocks_dizzy()
    {
        var game = Start();
        var it = Play(game, "Vertigo Spawn", "{1}{U}");
        var (foe, other) = (Foe(game, has: "Vigilance"), Foe(game, "Other", has: "Vigilance"));
        Turn(game, P1);
        Fight(game, [foe, other], (it, foe));
        Assert.Equal((18, false, true), (Life(game), Tapped(game, other), Has(game, it, "Defender")));
        HeldOnce(game, foe);
    }

    [Fact]
    public void Frostwalk_Bastion_walks_and_freezes_what_it_hurts()
    {
        var game = Start();
        var it = PlayLand(game, "Frostwalk Bastion");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new Tapped(it));
        Lands(game, 2);
        Pool(game, "");
        Assert.Empty(Abilities(game, it));
        Lands(game, 2, name: "Snow-Covered Forest");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        game.Emit(new Untapped(it));
        Assert.Equal("2/3 Colorless Artifact Creature Land Construct", Looks(game, it));
        var foe = Foe(game, toughness: 4);
        Fight(game, [it], (foe, it));
        Assert.Equal(2, game.State.Object(foe).Damage);
        HeldOnce(game, foe);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Fact]
    public void Matsu_Tribe_Sniper_pins_down_flyers()
    {
        var game = Start(new Do("Walker|Flyer"));
        var it = Play(game, "Matsu-Tribe Sniper", "{1}{G}");
        var walker = Foe(game, "Walker");
        Assert.False(Offered(game, it));
        var flyer = Foe(game, "Flyer", has: "Flying");
        Pay(game, it, "{T}");
        Assert.Equal((1, 0), (game.State.Object(flyer).Damage, game.State.Object(walker).Damage));
        HeldOnce(game, flyer);
        game.Emit(new Untapped(it));
        Turn(game, P0);
        Fight(game, [it], (walker, it));
        HeldOnce(game, walker);
    }

    // ---- cards for both, or for whom you choose ----

    [Theory]
    [InlineData(Zone.Graveyard, "2:1")]
    [InlineData(Zone.Hand, "3:1")]
    [InlineData(Zone.Exile, "2:1")]
    public void Clockwork_Fox_leaves_cards_behind(Zone to, string hands)
    {
        var game = Start();
        var it = Play(game, "Clockwork Fox", "{3}");
        Assert.Equal("0:0", Hands(game));
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal(hands, Hands(game));
    }

    [Fact]
    public void Stormfist_Crusader_feeds_and_bleeds_both()
    {
        var game = Start();
        var it = Play(game, "Stormfist Crusader", "{B}{R}");
        Assert.True(Has(game, it, "Menace"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("0:0", "20:20"), (Hands(game), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("1:1", "19:19"), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Sphinx_of_Enlightenment_teaches_you_three_times_as_much()
    {
        var game = Start();
        var it = Play(game, "Sphinx of Enlightenment", "{4}{U}{U}");
        Assert.Equal(("3:1", true), (Hands(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(3, 1, Zone.Battlefield)]
    [InlineData(1, 0, Zone.Graveyard)]
    [InlineData(0, 0, Zone.Graveyard)]
    public void Lord_of_Tresserhorn_wants_two_creatures(int others, int left, Zone zone)
    {
        var game = Start(new Do("Mine"));
        for (var i = 0; i < others; i++) Mine(game);
        Foe(game);
        var it = Play(game, "Lord of Tresserhorn", "{1}{U}{B}{R}");
        Assert.Equal(("18:20", "0:2", left, 1, zone), (Lives(game), Hands(game), On(game, "Mine"), On(game, "Foe", P1), In(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Lord_of_Tresserhorn_regenerates(bool pays, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Lord of Tresserhorn");
        Mine(game);
        Mine(game);
        Settle(game);
        if (pays) Pay(game, it, "{B}");
        Hit(game, Foe(game), it, 5);
        Assert.Equal((zone, pays), (In(game, it), zone == Zone.Battlefield && Tapped(game, it)));
    }

    [Theory]
    [InlineData(3, true, Zone.Battlefield, "3:3", "17:20")]
    [InlineData(3, false, Zone.Graveyard, "1:0", "20:20")]
    [InlineData(1, true, Zone.Graveyard, "1:0", "20:20")]
    public void Tresserhorns_Lord_leaves_unless_all_of_it_is_paid(int others, bool yes, Zone zone, string hands, string lives)
    {
        var game = Start(new Do("Mine|P1", yes: yes));
        for (var i = 0; i < others; i++) Mine(game);
        Foe(game);
        var it = Play(game, "Tresserhorn's Lord, Returned", "{2}{U}{B}{R}");
        Assert.Equal((zone, hands, lives, yes && others == 3 ? 0 : others, 1), (In(game, it), Hands(game), Lives(game), On(game, "Mine"), On(game, "Foe", P1)));
        if (zone == Zone.Battlefield) Assert.Equal((true, true), (Has(game, it, "Trample"), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData("P1", "0:1", "20:19")]
    [InlineData("P0", "1:0", "19:20")]
    public void Vault_Plunderer_and_Bloodgift_Demon_deal_with_the_player_you_choose(string player, string hands, string lives)
    {
        var game = Start(new Do(player));
        var it = Play(game, "Vault Plunderer", "{2}{B}");
        Assert.Equal((hands, lives), (Hands(game), Lives(game)));
        game = Start(new Do(player));
        it = Play(game, "Bloodgift Demon", "{3}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("0:0", "20:20"), (Hands(game), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((hands, lives), (Hands(game), Lives(game)));
    }

    [Theory]
    [InlineData("Mine", "0:2", "20:18", "Graveyard,Battlefield")]
    [InlineData("Fell Stinger", "0:2", "20:18", "Battlefield,Graveyard")]
    [InlineData(null, "0:0", "20:20", "Battlefield,Battlefield")]
    public void Fell_Stinger_exploits_a_creature(string eats, string hands, string lives, string zones)
    {
        var game = Start(new Do(eats + "|P1", yes: eats is not null, few: true));
        var mine = Mine(game);
        var it = Play(game, "Fell Stinger", "{2}{B}");
        Assert.Equal((hands, lives, zones), (Hands(game), Lives(game), Zones(game, mine, it)));
        if (eats == "Mine") Assert.True(Has(game, it, "Deathtouch"));
    }

    [Theory]
    [InlineData("P1", true, Zone.Hand)]
    [InlineData("P1", false, Zone.Battlefield)]
    [InlineData("P0", true, Zone.Battlefield)]
    [InlineData("Foe", true, Zone.Hand)]
    public void Intimidation_Campaign_comes_back_for_a_crime(string target, bool yes, Zone zone)
    {
        var game = Start(new Do(target, yes: yes));
        Foe(game);
        var it = Play(game, "Intimidation Campaign", "{1}{U}{B}");
        Assert.Equal(("1:0", "21:19"), (Hands(game), Lives(game)));
        Cast(game, "Lightning Bolt");
        Assert.Equal(zone, In(game, it));
        if (zone == Zone.Battlefield) return;
        As(game, it, "{1}{U}{B}");
        Turn(game, P1);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    // ---- life and a card ----

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Uro_goes_unless_it_escaped(bool lands, int forests)
    {
        var game = Start(new Do(yes: lands, few: !lands));
        var it = Play(game, "Uro, Titan of Nature's Wrath", "{1}{G}{U}");
        Assert.Equal((Zone.Graveyard, 23, forests, 1 - forests, 39), (In(game, it), Life(game), On(game, "Forest"), Hand(game), Library(game)));
        for (var i = 0; i < 4; i++) Dead(game, Bear);
        foreach (var land in game.State.Battlefield) game.Emit(new Tapped(land.Id));
        Assert.False(For(game, it, "{G}{G}{U}{U}"));
        Dead(game, Bear);
        Assert.False(For(game, it, "{G}{G}{U}{1}"));
        As(game, it, "{G}{G}{U}{U}");
        Assert.Equal((Zone.Battlefield, 26, 38, "6/6", 5), (In(game, it), Life(game), Library(game), PT(game, it), game.P0().Exile.Count));
        Fight(game, [it]);
        Assert.Equal((Zone.Battlefield, "29:14", 37, 3 * forests), (In(game, it), Lives(game), Library(game), On(game, "Forest")));
    }

    [Theory]
    [InlineData("{3}{G}", 1)]
    [InlineData("{2}{G}", 0)]
    [InlineData("Endless One", 1)]
    [InlineData("Sorcery", 0)]
    public void Helga_grows_for_great_creatures(string spell, int times)
    {
        var game = Start(new Do(number: 4));
        var it = Play(game, "Helga, Skittish Seer", "{G}{W}{U}");
        Cast(game, spell switch { "Endless One" => Named(spell), "Sorcery" => Thing("Rite", "{4}", "Sorcery"), _ => Creature("Someone", cost: spell) });
        Assert.Equal((times, 20 + times, times), (Hand(game), Life(game), Counters(game, it)));
    }

    [Theory]
    [InlineData("{G}{G}{G}{G}", "Creature", true)]
    [InlineData("{G}{G}{W}{W}", "Creature", false)]
    [InlineData("{4}{G}", "Creature", false)]
    [InlineData("{2}{G}", "Creature", false)]
    [InlineData("{X}{G}{G}", "Creature", true)]
    [InlineData("{4}", "Artifact", false)]
    public void Helga_s_mana_is_for_great_creatures(string cost, string type, bool castable)
    {
        var game = Start(new Do(number: 2, says: "G"));
        var it = Play(game, "Helga, Skittish Seer", "{G}{W}{U}");
        Count(game, it, "+1/+1", 3);
        var card = Held(game, Thing("Someone", cost, type));
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Empty(game.State.Stack);
        Assert.True(Tapped(game, it));
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);
        Assert.Equal(castable, cast is not null);
        if (cast is null) return;
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 4), (In(game, card), Counters(game, it)));
    }

    [Theory]
    [InlineData(9, 1, 15, 25, 6)]
    [InlineData(8, 1, 9, 20, 1)]
    [InlineData(10, 1, 11, 20, 1)]
    [InlineData(8, 0, 16, 25, 5)]
    public void Shang_Chi_masters_the_tenth_ring(int before, int draws, int after, int life, int hand)
    {
        var game = Start();
        var it = Play(game, "Shang-Chi and the Ten Rings", "{1}{W}{U}");
        game.Emit(new CountersChanged(it, "+1/+1", before));
        game.CheckStateAndTriggers();
        game.State.Stack.ToList().ForEach(_ => ResolveTop(game));
        if (before == 10) { after += 5; hand += 5; life += 5; }
        if (draws == 0) Count(game, it, "+1/+1", 3);
        else { game.Draw(P0, 1); Settle(game); }
        Assert.Equal((after, life, hand, true), (Counters(game, it), Life(game), Hand(game), Has(game, it, "First strike") || Has(game, it, "FirstStrike")));
    }

    [Fact]
    public void Wylie_Duke_is_glad_to_be_tapped()
    {
        var game = Start();
        var it = Play(game, "Wylie Duke, Atiin Hero", "{1}{G}{W}");
        Fight(game, [it]);
        Assert.Equal(("0:0", "20:16", false), (Hands(game), Lives(game), Tapped(game, it)));
        game.Tap(it);
        Settle(game);
        Assert.Equal(("1:0", "21:16"), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Jeskai_Shrinekeeper_pays_for_combat_damage()
    {
        var game = Start();
        var it = Play(game, "Jeskai Shrinekeeper", "{2}{U}{R}{W}");
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("0:0", Hands(game));
        Fight(game, [it]);
        Assert.Equal(("1:0", "21:16", true, true), (Hands(game), Lives(game), Has(game, it, "Flying"), Has(game, it, "Haste")));
    }

    [Fact]
    public void Moldervine_Reclamation_reaps_your_dead()
    {
        var game = Start();
        Play(game, "Moldervine Reclamation", "{3}{B}{G}");
        Dies(game, Foe(game));
        Dies(game, Put(game, Thing("Rock", "{2}", "Artifact"), P0));
        Assert.Equal(("0:0", "20:20"), (Hands(game), Lives(game)));
        Dies(game, Mine(game));
        Dies(game, Put(game, Token(), P0));
        Assert.Equal(("2:0", "22:20"), (Hands(game), Lives(game)));
    }

    [Theory]
    [InlineData(2, 0, "1:0", "21:20")]
    [InlineData(3, 0, "0:0", "20:20")]
    [InlineData(2, 1, "0:0", "20:20")]
    public void Inspiring_Commander_welcomes_the_weak(int power, int who, string hands, string lives)
    {
        var game = Start();
        Play(game, "Inspiring Commander", "{4}{W}{W}");
        Assert.Equal("0:0", Hands(game));
        Put(game, Creature("Someone", power), new PlayerId(who));
        Settle(game);
        Assert.Equal((hands, lives), (Hands(game), Lives(game)));
    }

    [Theory]
    [InlineData(1, "1:1", "21:20")]
    [InlineData(0, "1:0", "20:20")]
    public void Archivist_of_Oghma_profits_by_their_searches(int who, string hands, string lives)
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, "Archivist of Oghma", "{1}{W}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, new PlayerId(who));
        Cast(game, "Demonic Tutor", new PlayerId(who));
        Assert.Equal((hands, lives), (Hands(game), Lives(game)));
    }

    [Theory]
    [InlineData("Enchantment", 0, 1)]
    [InlineData("Enchantment Creature", 0, 1)]
    [InlineData("Artifact", 0, 0)]
    [InlineData("Enchantment", 1, 0)]
    public void Sythis_blesses_your_enchantments(string types, int who, int times)
    {
        var game = Start();
        var it = Play(game, "Sythis, Harvest's Hand", "{G}{W}");
        Assert.Equal((0, "1/2 White Green Creature Enchantment Nymph"), (Hand(game), Looks(game, it)));
        Turn(game, new PlayerId(who));
        Cast(game, Thing("Spell", "{2}", types.Split(' ')), new PlayerId(who));
        Assert.Equal((times, 20 + times), (Hand(game), Life(game)));
    }

    [Fact]
    public void Rogue_Refiner_brings_a_card_and_energy()
    {
        var game = Start();
        Play(game, "Rogue Refiner", "{1}{G}{U}");
        Assert.Equal(("1:0", 2, 0), (Hands(game), game.P0().Energy, game.P1().Energy));
    }

    // ---- scry, then draw ----

    /// <summary>The top card, "Junk", went to the bottom and the one below it was drawn.</summary>
    static void Sifted(Game game, ObjectId junk, int hand = 1)
    {
        Assert.Equal((Zone.Library, hand), (In(game, junk), Hand(game)));
        Assert.Equal(junk, game.P0().Library[^1]);
    }

    [Fact]
    public void Goggles_of_Night_look_ahead_for_a_hit()
    {
        var game = Start(new Do("Junk|Mine"));
        var goggles = Play(game, "Goggles of Night", "{1}{U}");
        var (mine, junk) = (Mine(game), Top(game, Creature("Junk")));
        Equip(game, goggles, "{2}", mine);
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Fight(game, [mine]);
        Sifted(game, junk);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stitched_Assistant_looks_ahead_for_a_creature(bool eats)
    {
        var game = Start(new Do("Mine|Junk", yes: eats, few: true));
        var (mine, junk) = (Mine(game), Top(game, Creature("Junk")));
        Play(game, "Stitched Assistant", "{2}{U}");
        Assert.Equal(eats ? Zone.Graveyard : Zone.Battlefield, In(game, mine));
        if (eats) Sifted(game, junk);
        else Assert.Equal((0, junk), (Hand(game), game.P0().Library[0]));
    }

    [Fact]
    public void True_Identity_is_found_out_once_a_turn()
    {
        var game = Start(new Do("Junk"));
        var it = Held(game, Named("True Identity"));
        As(game, it, "{3}", FaceDown);
        Assert.Equal("2/2", PT(game, it));
        var junk = Top(game, Creature("Junk"));
        TurnUp(game, it, "{W}");
        Sifted(game, junk);
        Assert.Equal("White Enchantment", Looks(game, it));
        var (angel, other) = (Held(game, Named("Exalted Angel")), Held(game, Named("Exalted Angel")));
        As(game, angel, "{3}", FaceDown);
        As(game, other, "{3}", FaceDown);
        TurnUp(game, angel, "{2}{W}{W}");
        Assert.Equal(1, Hand(game));
        Turn(game, P0);
        TurnUp(game, other, "{2}{W}{W}");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void True_Identity_is_cast_openly_too()
    {
        var game = Start();
        Play(game, "True Identity", "{1}{W}");
        Assert.Equal(0, Hand(game));
    }

    [Fact]
    public void Sinister_Gnarlbark_draws_and_blights()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Sinister Gnarlbark", "{2}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1, Step.End);
        Assert.Equal(0, Hand(game));
        Turn(game, P0, Step.End);
        Assert.Equal((1, "1/1", "2/2", "0/4"), (Hand(game), PT(game, mine), PT(game, foe), PT(game, it)));
    }

    [Fact]
    public void Kasla_is_convoked_and_sifts_for_convoke()
    {
        var game = Start(new Do("Junk|P1"));
        var helpers = new[] { Mine(game, cost: "{U}"), Mine(game), Mine(game) };
        var it = Held(game, Named("Kasla, the Broken Halo"));
        Assert.False(For(game, it, "{R}{1}"));
        As(game, it, "{R}{W}{1}");
        Assert.Equal(("TTT", 0, true, true, true), (TappedOf(game, helpers), Hand(game), Has(game, it, "Flying"), Has(game, it, "Vigilance"), Has(game, it, "Haste")));
        Top(game, Creature("Third"));
        var (second, junk) = (Top(game, Creature("Junk")), Top(game, Creature("Junk")));
        Cast(game, "Lightning Bolt");
        Assert.Equal(0, Hand(game));
        Cast(game, "Stoke the Flames");
        Assert.Equal((1, "Third", "Library,Library"), (Hand(game), game.State.Object(game.P0().Hand[0]).Card.Name, Zones(game, junk, second)));
    }

    [Theory]
    [InlineData("Knight", 0, false, 1)]
    [InlineData("Knight", 0, true, 0)]
    [InlineData("Knight", 1, false, 0)]
    [InlineData("Bear", 0, false, 0)]
    [InlineData("itself", 0, false, 1)]
    public void Locthwain_Lancer_avenges_Knights(string who, int whose, bool token, int times)
    {
        var game = Start();
        var it = Play(game, "Locthwain Lancer", "{4}{B}");
        Assert.True(Has(game, it, "Menace"));
        Dies(game, who == "itself" ? it : Put(game, Creature("Someone", type: who) with { IsToken = token }, new PlayerId(whose)));
        Assert.Equal((times, $"20:{20 - times}"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Shanid_dreams_of_legends()
    {
        var game = Start();
        var (legend, plain) = (Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P0), Mine(game));
        var theirs = Put(game, Creature("Theirs") with { Supertypes = ["Legendary"] }, P1);
        var it = Play(game, "Shanid, Sleepers' Scourge", "{1}{R}{W}{B}");
        Assert.Equal((true, true, false, false, 0), (Has(game, it, "Menace"), Has(game, legend, "Menace"), Has(game, plain, "Menace"), Has(game, theirs, "Menace"), Hand(game)));
        Cast(game, Bear);
        Put(game, "Karakas");
        Settle(game);
        Assert.Equal(0, Hand(game));
        Cast(game, Thing("Relic", "{2}", "Artifact") with { Supertypes = ["Legendary"] });
        Assert.Equal((1, 19), (Hand(game), Life(game)));
        PlayLand(game, "Karakas");
        Assert.Equal((2, 18), (Hand(game), Life(game)));
        Turn(game, P1);
        Cast(game, Thing("Relic", "{2}", "Artifact") with { Supertypes = ["Legendary"] }, P1);
        Assert.Equal((2, 18), (Hand(game), Life(game)));
    }

    [Fact]
    public void Coercive_Impetus_sends_a_creature_out_and_draws_for_you()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Play(game, "Coercive Impetus", "{2}{B}");
        Assert.Equal("3/3", PT(game, foe));
        Turn(game, P1);
        Fight(game, []);
        Assert.Equal(("1:0", "16:20", true, false), (Hands(game), Lives(game), Tapped(game, foe), Tapped(game, other)));
        Turn(game, P1);
        Fight(game, [other]);
        Assert.Equal(("1:0", "14:20"), (Hands(game), Lives(game)));
    }

    // ---- a card for a life ----

    [Fact]
    public void Audacious_Thief_steals_as_it_attacks()
    {
        var game = Start();
        var it = Play(game, "Audacious Thief", "{2}{B}");
        var mine = Mine(game);
        Fight(game, [mine]);
        Assert.Equal("0:0", Hands(game));
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("1:0", "19:18"), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Black_Widow_Deadly_Hunter_profits_by_deathtouch()
    {
        var game = Start();
        var it = Play(game, "Black Widow, Deadly Hunter", "{2}{B}");
        var (snake, bear, foe) = (Mine(game, has: "Deathtouch"), Mine(game), Foe(game, has: "Deathtouch"));
        Fight(game, [bear]);
        Hit(game, snake, P1, 1, combat: false);
        Assert.Equal(("0:0", "20:17"), (Hands(game), Lives(game)));
        Fight(game, [it, snake]);
        Assert.Equal(("2:0", "18:12"), (Hands(game), Lives(game)));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(("2:0", "16:12"), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Yathan_Tombguard_profits_by_counters_of_any_kind()
    {
        var game = Start();
        var it = Play(game, "Yathan Tombguard", "{2}{B}");
        var (marked, bear, foe) = (Mine(game), Mine(game), Foe(game));
        Count(game, marked, "shield", 1);
        Count(game, foe, "+1/+1", 1);
        Assert.True(Has(game, it, "Menace"));
        Fight(game, [bear, it]);
        Assert.Equal("0:0", Hands(game));
        Fight(game, [marked]);
        Assert.Equal(("1:0", 19), (Hands(game), Life(game)));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(("1:0", 16), (Hands(game), Life(game)));
    }

    [Theory]
    [InlineData("Faerie", 0, 1)]
    [InlineData("Bear", 0, 0)]
    [InlineData("Faerie", 1, 0)]
    [InlineData("itself", 0, 0)]
    public void Tegwyll_leads_and_mourns_Faeries(string who, int whose, int times)
    {
        var game = Start();
        var it = Play(game, "Tegwyll, Duke of Splendor", "{1}{U}{B}");
        Assert.Equal(("2/3", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Deathtouch")));
        var someone = who == "itself" ? it : Put(game, Creature("Someone", type: who), new PlayerId(whose));
        if (who != "itself") Assert.Equal(times == 1 ? "3/3" : "2/2", PT(game, someone));
        Dies(game, someone);
        Assert.Equal((times, 20 - times), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Dark Prophecy", "{B}{B}{B}", 1, 1, 0)]
    [InlineData("Agent Venom", "{2}{B}", 1, 0, 0)]
    [InlineData("Novice Occultist", "{1}{B}", 0, 0, 1)]
    [InlineData("Midnight Entourage", "{2}{B}{B}", 0, 0, 1)]
    public void A_creature_s_death_is_a_card_for_a_life(string name, string mana, int another, int token, int itself)
    {
        var game = Start();
        var it = Play(game, name, mana);
        Dies(game, Foe(game));
        Assert.Equal((0, 20), (Hand(game), Life(game)));
        Dies(game, Mine(game));
        Assert.Equal((another, 20 - another), (Hand(game), Life(game)));
        Dies(game, Put(game, Token(), P0));
        Assert.Equal((another + token, 20 - another - token), (Hand(game), Life(game)));
        Dies(game, it);
        Assert.Equal((another + token + itself, 20 - another - token - itself), (Hand(game), Life(game)));
    }

    [Fact]
    public void Agent_Venom_comes_in_a_flash()
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, "Agent Venom", "{2}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Menace")));
    }

    [Fact]
    public void Midnight_Entourage_leads_Aetherborn()
    {
        var game = Start();
        var it = Play(game, "Midnight Entourage", "{2}{B}{B}");
        var (mine, foe) = (Mine(game, type: "Aetherborn"), Foe(game, type: "Aetherborn"));
        Assert.Equal(("3/3", "3/3", "2/2"), (PT(game, it), PT(game, mine), PT(game, foe)));
        Dies(game, foe);
        Dies(game, mine);
        Assert.Equal((1, 19), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData(Zone.Graveyard, 2)]
    [InlineData(Zone.Exile, 1)]
    public void Mephitic_Draught_is_drunk_twice(Zone to, int times)
    {
        var game = Start();
        var it = Play(game, "Mephitic Draught", "{1}{B}");
        Assert.Equal((1, 19), (Hand(game), Life(game)));
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal((times, 20 - times), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Mine", 2)]
    [InlineData(null, 0)]
    public void Vulturous_Aven_exploits_a_creature_for_two_cards(string eats, int times)
    {
        var game = Start(new Do(eats, yes: eats is not null, few: true));
        var mine = Mine(game);
        var it = Play(game, "Vulturous Aven", "{3}{B}");
        Assert.Equal((times, 20 - times, eats is null ? Zone.Battlefield : Zone.Graveyard, true), (Hand(game), Life(game), In(game, mine), Has(game, it, "Flying")));
    }

    [Fact]
    public void Roshan_makes_everyone_an_Assassin_and_profits_by_what_is_unmasked()
    {
        var game = Start();
        var (mine, foe, held, dead, rite) = (Mine(game), Foe(game), Held(game, Bear), Dead(game, Bear), Held(game, Thing("Rite", "{1}", "Sorcery")));
        var theirs = Held(game, Bear, P1);
        var it = Play(game, "Roshan, Hidden Magister", "{3}{B}");
        bool Assassin(ObjectId id) => Now(game, id).Subtypes.Contains("Assassin");
        Assert.Equal((true, true, true, false, false, false), (Assassin(mine), Assassin(held), Assassin(dead), Assassin(foe), Assassin(theirs), Assassin(rite)));
        Assert.Contains("Bear", Now(game, mine).Subtypes);
        var spell = Cast(game, Bear, settle: false);
        Assert.True(Assassin(spell));
        Settle(game);
        var angel = Held(game, Named("Exalted Angel"));
        As(game, angel, "{3}", FaceDown);
        Assert.Equal((true, false), (Has(game, angel, "Menace"), Has(game, mine, "Menace")));
        var hand = Hand(game);
        TurnUp(game, angel, "{2}{W}{W}");
        Assert.Equal((hand + 1, 19, false), (Hand(game), Life(game), Has(game, angel, "Menace")));
    }

    [Fact]
    public void Baleful_Force_feeds_in_every_upkeep()
    {
        var game = Start();
        Play(game, "Baleful Force", "{5}{B}{B}{B}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("1:0", "19:20"), (Hands(game), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("2:0", "18:20"), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Infernal_Sovereign_draws_for_what_you_play_and_not_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Infernal Sovereign", "{4}{B}{B}");
        Assert.Equal((0, true, true), (Hand(game), Has(game, it, "Flying"), Has(game, it, "Trample")));
        PlayLand(game, "Swamp");
        Assert.Equal((1, 19), (Hand(game), Life(game)));
        Cast(game, "Lightning Bolt");
        Assert.Equal((2, 18), (Hand(game), Life(game)));
        Put(game, "Swamp");
        Settle(game);
        Turn(game, P1);
        Cast(game, Bear, P1);
        Assert.Equal((2, 18), (Hand(game), Life(game)));
        var library = (Library(game), Library(game, P1));
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal((library.Item1, library.Item2 - 1), (Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData("Lightning Bolt", 1, 1)]
    [InlineData("Shock", 1, 0)]
    [InlineData("Lightning Bolt", 0, 0)]
    public void Silverquill_Silencer_punishes_the_named_card(string spell, int who, int times)
    {
        var game = Start(new Do("P1", says: "Lightning Bolt"), new Do("P1"));
        Dead(game, Named("Lightning Bolt"), P1);
        var it = Play(game, "Silverquill Silencer", "{W}{B}");
        Turn(game, new PlayerId(who));
        var life = Life(game, P1);
        Cast(game, Named(spell), new PlayerId(who), settle: false);
        game.CheckStateAndTriggers();
        if (times > 0) ResolveTop(game);
        Assert.Equal((times, life - 3 * times, 1), (Hand(game), Life(game, P1), game.State.Stack.Count));
        Assert.Contains("Lightning Bolt", game.State.Object(it).Choices.Values);
    }

    [Theory]
    [InlineData(true, "1:1", 1)]
    [InlineData(false, "1:0", 0)]
    public void Tataru_Taru_offers_a_card_and_banks_on_it(bool yes, string hands, int treasures)
    {
        var game = Start(second: new Do(yes: yes));
        Play(game, "Tataru Taru", "{1}{W}");
        Assert.Equal((hands, treasures), (Hands(game), On(game, "Treasure")));
        void Draws(PlayerId who) { game.Draw(who, 1); Settle(game); }
        Draws(P0);
        Assert.Equal(treasures, On(game, "Treasure"));
        Draws(P1);
        Draws(P1);
        Assert.Equal((1, true), (On(game, "Treasure"), Tapped(game, Tokens(game)[0].Id)));
        Turn(game, P1);
        Draws(P1);
        Assert.Equal(1, On(game, "Treasure"));
        Turn(game, P0);
        Draws(P1);
        Assert.Equal(2, On(game, "Treasure"));
    }

    // ---- a card, and something from the hand ----

    [Theory]
    [InlineData("Three", Zone.Battlefield)]
    [InlineData("Swamp", Zone.Battlefield)]
    [InlineData("Four", Zone.Hand)]
    [InlineData("Rite", Zone.Hand)]
    [InlineData(null, Zone.Hand)]
    public void Anticausal_Vestige_leaves_something_your_lands_could_pay_for(string wants, Zone zone)
    {
        var game = Start(new Do(wants ?? "nothing", yes: wants is not null, few: true));
        var it = Play(game, "Anticausal Vestige", "{6}");
        Assert.Equal("7/5", PT(game, it));
        Lands(game, 3);
        var held = Held(game, wants switch { "Swamp" => Named("Swamp"), "Rite" => Thing("Rite", "{1}", "Sorcery"), "Four" => Creature("Four", cost: "{3}{G}"), _ => Creature("Three", cost: "{2}{G}") });
        Dies(game, it);
        Assert.Equal((zone, 39), (In(game, held), Library(game)));
        if (zone == Zone.Battlefield) Assert.True(Tapped(game, held));
    }

    [Fact]
    public void Anticausal_Vestige_warps_out_and_back()
    {
        var game = Start(new Do("nothing", yes: false, few: true));
        var it = Held(game, Named("Anticausal Vestige"));
        Assert.False(For(game, it, "{3}", Warp));
        As(game, it, "{4}", Warp);
        Combat(game, Step.End, []);
        Assert.Equal((Zone.Exile, 1), (In(game, it), Hand(game)));
        Turn(game, P1);
        Turn(game, P0);
        As(game, it, "{6}");
        Combat(game, Step.End, []);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HERBIE_finds_a_landing_place(bool yes)
    {
        var game = Start(new Do("Swamp", yes: yes, few: true));
        var (swamp, bear) = (Held(game, Named("Swamp")), Held(game, Bear));
        var it = Play(game, "H.E.R.B.I.E. Scout Unit", "{4}");
        Assert.Equal((yes ? Zone.Battlefield : Zone.Hand, Zone.Hand, 39, true), (In(game, swamp), In(game, bear), Library(game), Has(game, it, "Flying")));
        if (yes) Assert.True(Tapped(game, swamp));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Braulios_grows_with_the_land_it_finds(bool yes)
    {
        var game = Start(new Do("Swamp", yes: yes, few: true));
        Lands(game, 5, tapped: true);
        Lands(game, 2, P1);
        var it = Play(game, "Braulios of Pheres Band", "{3}{G}{G}");
        Assert.Equal("5/5", PT(game, it));
        var swamp = Held(game, Named("Swamp"));
        Fight(game, [it]);
        Assert.Equal((yes ? "6/6" : "5/5", yes ? 14 : 15, 39), (PT(game, it), Life(game, P1), Library(game)));
        if (yes) Assert.False(Tapped(game, swamp));
    }

    [Fact]
    public void Chulane_tells_of_lands_and_returns()
    {
        var game = Start(new Do("Swamp|Foe|Test Bear"));
        var it = Play(game, "Chulane, Teller of Tales", "{2}{G}{W}{U}");
        var swamp = Held(game, Named("Swamp"));
        Cast(game, Thing("Rock", "{1}", "Artifact"));
        Assert.Equal((40, true), (Library(game), Has(game, it, "Vigilance")));
        var foe = Foe(game);
        var bear = Cast(game, Bear);
        Assert.Equal((Zone.Battlefield, false, 39, 1), (In(game, swamp), Tapped(game, swamp), Library(game), Hand(game)));
        game.Emit(new Tapped(swamp));
        Pay(game, it, "{3}{T}");
        Assert.Equal("Hand,Battlefield", Zones(game, bear, foe));
    }

    [Theory]
    [InlineData("Five", true, Zone.Battlefield)]
    [InlineData("Five", false, Zone.Hand)]
    [InlineData("Six", true, Zone.Hand)]
    public void Buster_Sword_casts_a_spell_as_big_as_the_blow(string held, bool yes, Zone zone)
    {
        var game = Start(new Do("Mine|" + held, yes: yes, few: true));
        var sword = Play(game, "Buster Sword", "{3}");
        var mine = Mine(game);
        Equip(game, sword, "{2}", mine);
        var card = Held(game, Creature(held, cost: held == "Five" ? "{4}{G}" : "{5}{G}"));
        Fight(game, [mine]);
        Assert.Equal((zone, "5/4", 15, 39), (In(game, card), PT(game, mine), Life(game, P1), Library(game)));
    }

    [Fact]
    public void Sire_of_Stagnation_eats_two_cards_for_each_land_of_theirs()
    {
        var game = Start();
        var it = Play(game, "Sire of Stagnation", "{4}{U}{B}");
        Assert.Equal("5/7 Colorless Creature Eldrazi", Looks(game, it));
        Put(game, "Swamp");
        Settle(game);
        Assert.Equal((0, 40), (Hand(game), Library(game, P1)));
        Put(game, "Swamp", P1);
        Settle(game);
        Assert.Equal((2, 38, 2, 38), (Hand(game), Library(game), game.P1().Exile.Count, Library(game, P1)));
    }

    // ---- counters and a card ----

    [Fact]
    public void Political_Triumph_comes_with_the_fourth_creature()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Political Triumph", "{W}");
        var foe = Foe(game);
        Settle(game);
        var junk = Top(game, Creature("Junk"));
        for (var i = 1; i <= 3; i++)
        {
            Mine(game);
            Settle(game);
            Assert.Equal((i, 0, junk), (Counters(game, it, "plan"), Hand(game), game.P0().Library[^1]));
            junk = Top(game, Creature("Junk"));
        }
        Mine(game);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 1, 4, 0), (In(game, it), Hand(game), game.State.Battlefield.Count(x => x.CountersOf("+1/+1") == 1), Counters(game, foe)));
    }

    [Fact]
    public void Heroes_in_a_Half_Shell_grow_together()
    {
        var game = Start();
        var it = Play(game, "Heroes in a Half Shell", "{W}{U}{B}{R}{G}");
        var (ninja, blocked, bear, home, foe) = (Mine(game, type: "Ninja"), Mine(game, type: "Turtle"), Mine(game), Mine(game, type: "Mutant"), Foe(game, toughness: 9));
        Assert.Equal((true, true, true, true), (Has(game, it, "Vigilance"), Has(game, it, "Menace"), Has(game, it, "Trample"), Has(game, it, "Haste")));
        Fight(game, [it, ninja, blocked, bear], (foe, blocked));
        Assert.Equal((1, 1, 0, 0, 0, 1), (Counters(game, it), Counters(game, ninja), Counters(game, blocked), Counters(game, bear), Counters(game, home), Hand(game)));
    }

    [Fact]
    public void Vulture_feathers_the_flyers_that_struck()
    {
        var game = Start();
        var it = Play(game, "Vulture, Feathered Fiend", "{2}{U}{U}");
        var (bird, bear, home) = (Mine(game, has: "Flying"), Mine(game), Mine(game, has: "Flying"));
        Fight(game, [it, bird, bear]);
        Assert.Equal((1, 1, 0, 0, 1), (Counters(game, it), Counters(game, bird), Counters(game, bear), Counters(game, home), Hand(game)));
    }

    [Fact]
    public void Lightmine_Field_strikes_every_attacker()
    {
        var game = Start();
        Cast(game, "Lightmine Field");
        var (one, two, home) = (Mine(game, toughness: 5), Mine(game, toughness: 5), Mine(game));
        Combat(game, Step.DeclareAttackers, [one, two]);
        Assert.Equal((2, 2, 0), (game.State.Object(one).Damage, game.State.Object(two).Damage, game.State.Object(home).Damage));
    }

    [Fact]
    public void Primo_makes_a_Fractal_as_large_as_the_damage()
    {
        var game = Start();
        Count(game, Put(game, "Primo, the Unbounded"), "+1/+1", 2);
        var mine = Mine(game, power: 0);
        Settle(game);
        Count(game, mine, "+1/+1", 3);
        Fight(game, [mine]);
        Assert.Equal(["3/3"], Tokens(game).Select(x => PT(game, x.Id)));
    }

    [Theory]
    [InlineData("{4}{G}", true)]
    [InlineData("{5}{G}", false)]
    public void Ziatoras_Envoy_casts_a_spell_as_big_as_the_blow(string cost, bool cast)
    {
        var game = Start();
        var it = Cast(game, "Ziatora's Envoy");
        var card = Top(game, Creature("Someone", cost: cost));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal(cast ? Zone.Battlefield : Zone.Hand, In(game, card));
    }

    [Theory]
    [InlineData(0, "{7}{G}{G}")]
    [InlineData(5, "{2}{G}{G}")]
    [InlineData(9, "{G}{G}")]
    public void The_Great_Henge_grows_what_comes(int power, string mana)
    {
        var game = Start();
        if (power > 0) Mine(game, power: power);
        Foe(game, power: 8);
        var it = Play(game, "The Great Henge", mana);
        Assert.Equal("G", TapsFor(game, it).Distinct().Single().ToString());
        var bear = Cast(game, Bear);
        Assert.Equal((1, 1), (Counters(game, bear), Hand(game)));
        var token = Put(game, Token(), P0);
        Foe(game);
        Settle(game);
        Assert.Equal((0, 1), (Counters(game, token), Hand(game)));
    }

    [Fact]
    public void The_Great_Henge_gives_mana_and_life()
    {
        var game = Start();
        var it = Put(game, "The Great Henge");
        var card = Held(game, Creature("Someone", cost: "{G}{G}"));
        Assert.False(For(game, Held(game, Creature("Bigger", cost: "{1}{G}{G}")), ""));
        As(game, card, "");
        Assert.Equal((22, true, Zone.Battlefield), (Life(game), Tapped(game, it), In(game, card)));
    }

    [Theory]
    [InlineData(1, "5/5", 1)]
    [InlineData(0, "4/4", 0)]
    public void Korvold_eats_another_permanent(int others, string size, int drawn)
    {
        var game = Start(new Do("Korvold, Fae-Cursed King|Rock"));
        for (var i = 0; i < others; i++) Put(game, Thing("Rock", "{2}", "Artifact"), P0);
        var it = Play(game, "Korvold, Fae-Cursed King", "{2}{B}{R}{G}");
        Assert.Equal((size, drawn, 0, true), (PT(game, it), Hand(game), On(game, "Rock"), Has(game, it, "Flying")));
        var land = Lands(game, 1)[0];
        Fight(game, [it]);
        Assert.Equal((drawn + 1, Zone.Graveyard, 1 + drawn), (Hand(game), In(game, land), Counters(game, it)));
        Cast(game, "Altar's Reap");
        Assert.Equal((Zone.Graveyard, drawn + 4), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Joel_survives_the_tokens_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Joel, Resolute Survivor", "{3}{B}{G}");
        Dies(game, Mine(game));
        Dies(game, Put(game, Thing("Rock", "{2}", "Artifact") with { IsToken = true }, P0));
        Assert.Equal((0, true), (Hand(game), Has(game, it, "Menace")));
        Dies(game, Put(game, Token(), P1));
        Dies(game, Put(game, Token(), P0));
        Assert.Equal((1, "5/5"), (Hand(game), PT(game, it)));
        Turn(game, P1);
        Dies(game, Put(game, Token(), P0));
        Assert.Equal((2, "6/6"), (Hand(game), PT(game, it)));
    }

    [Fact]
    public void Twenty_Toed_Toad_holds_twenty_cards()
    {
        var game = Start();
        Play(game, "Twenty-Toed Toad", "{3}{U}");
        for (var i = 0; i < 22; i++) { Held(game, Bear); Held(game, Bear, P1); }
        Turn(game, P1);
        Assert.Equal("20:22", Hands(game));
        Turn(game, P0);
        Assert.Equal("20:7", Hands(game));
    }

    [Theory]
    [InlineData(true, 0, 0, 1, null)]
    [InlineData(false, 0, 0, 0, null)]
    [InlineData(false, 20, 0, 20, 0)]
    [InlineData(false, 19, 0, 19, null)]
    [InlineData(true, 19, 0, 20, 0)]
    [InlineData(false, 0, 20, 0, 0)]
    [InlineData(false, 10, 10, 10, null)]
    public void Twenty_Toed_Toad_wins_with_twenty(bool two, int counters, int cards, int after, int? winner)
    {
        var game = Start();
        var it = Play(game, "Twenty-Toed Toad", "{3}{U}");
        var mine = Mine(game);
        Count(game, it, "+1/+1", counters);
        for (var i = 0; i < cards; i++) Held(game, Bear);
        Combat(game, Step.DeclareAttackers, two ? [it, mine] : [it]);
        Assert.Equal((after, cards + (two ? 1 : 0), winner is { } who ? new PlayerId(who) : (PlayerId?)null), (Counters(game, it), Hand(game), game.State.Winner));
    }

    [Fact]
    public void Black_Widow_Agile_Avenger_watches_for_their_second_card()
    {
        var game = Start();
        var it = Play(game, "Black Widow, Agile Avenger", "{1}{R}{W}");
        void Draws(PlayerId who, int count) { game.Draw(who, count); Settle(game); }
        Draws(P0, 2);
        Draws(P1, 1);
        Assert.Equal((2, "2/2", true), (Hand(game), PT(game, it), Has(game, it, "Menace")));
        Draws(P1, 1);
        Assert.Equal((3, "3/3"), (Hand(game), PT(game, it)));
        Draws(P1, 2);
        Assert.Equal((3, "3/3"), (Hand(game), PT(game, it)));
        Turn(game, P1);
        Draws(P1, 3);
        Assert.Equal((4, "4/4"), (Hand(game), PT(game, it)));
    }

    [Fact]
    public void Kraum_likes_your_second_spell()
    {
        var game = Start();
        var it = Play(game, "Kraum, Violent Cacophony", "{2}{U}{R}");
        Assert.Equal((0, true), (Hand(game), Has(game, it, "Flying")));
        Cast(game, Bear);
        Assert.Equal((1, "3/4"), (Hand(game), PT(game, it)));
        Cast(game, Bear);
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Cast(game, Bear, P1);
        Cast(game, Bear, P1);
        Turn(game, P0);
        Cast(game, Bear);
        Assert.Equal(1, Hand(game));
        Cast(game, Bear);
        Assert.Equal((2, "4/5"), (Hand(game), PT(game, it)));
    }

    [Fact]
    public void Ambling_Stormshell_is_slow_to_come_back()
    {
        var game = Start();
        var it = Play(game, "Ambling Stormshell", "{3}{U}{U}");
        Fight(game, [it]);
        Assert.Equal((3, 3, true, 15), (Counters(game, it, "stun"), Hand(game), Tapped(game, it), Life(game, P1)));
        Begin(game, Step.Main2);
        Cast(game, Bear);
        Assert.Equal(3, Counters(game, it, "stun"));
        Cast(game, Creature("Turtle", type: "Turtle"));
        Turn(game, P0, Step.Untap);
        Assert.Equal((1, true), (Counters(game, it, "stun"), Tapped(game, it)));
        Turn(game, P0, Step.Untap);
        Begin(game, Step.Main1);
        Assert.Equal((0, true), (Counters(game, it, "stun"), Tapped(game, it)));
        Cast(game, Creature("Turtle", type: "Turtle"));
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Ambling_Stormshell_has_ward_two(bool pays, Zone zone)
    {
        var game = Start(null, new Do("Ambling Stormshell"));
        var it = Put(game, "Ambling Stormshell");
        Count(game, it, "-1/-1", 6);
        As(game, Held(game, Named("Lightning Bolt"), P1), "{R}", by: P1, settle: false);
        game.Emit(new ManaAdded(P1, null, pays ? 2 : 1));
        Settle(game);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Thalia_and_the_Gitrog_Monster_hold_them_up()
    {
        var game = Start(new Do("Swamp"));
        var it = Play(game, "Thalia and The Gitrog Monster", "{1}{W}{B}{G}");
        Assert.Equal((true, true), (Has(game, it, "First strike") || Has(game, it, "FirstStrike"), Has(game, it, "Deathtouch")));
        PlayLand(game, "Swamp");
        PlayLand(game, "Swamp");
        var third = Held(game, Named("Swamp"));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand);
        var them = new[] { Foe(game), Put(game, "Karakas", P1), Put(game, "Plains", P1), Put(game, Thing("Rock", "{2}", "Artifact"), P1), Mine(game), Put(game, "Karakas") };
        Assert.Equal("TTuuuu", TappedOf(game, them));
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((1, Zone.Battlefield, 2, Zone.Hand), (On(game, "Swamp"), In(game, it), Hand(game), In(game, third)));
    }

    [Theory]
    [InlineData("Pirate", "Pirate", 1)]
    [InlineData("Forest", "Pirate", 2)]
    [InlineData("Old", "Bear", 2)]
    public void Arm_Mounted_Anchor_draws_two_and_wants_a_Pirate(string discards, string type, int gone)
    {
        var game = Start(new Do("Mine|" + discards, yes: discards == "Pirate"));
        var anchor = Play(game, "Arm-Mounted Anchor", "{3}");
        var mine = Mine(game);
        var held = Held(game, Creature(type == "Pirate" ? "Pirate" : "Old", type: type));
        Pay(game, anchor, "", "equip");
        Assert.Equal(("4/4", true), (PT(game, mine), Has(game, mine, "Menace")));
        Fight(game, [mine]);
        Assert.Equal((3 - gone, gone, discards == "Forest" ? Zone.Hand : Zone.Graveyard), (Hand(game), game.P0().Graveyard.Count, In(game, held)));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "")]
    [InlineData(2, "{2}")]
    public void Arm_Mounted_Anchor_is_free_to_equip_with_an_empty_hand(int held, string mana)
    {
        var game = Start(new Do("Mine"));
        var anchor = Play(game, "Arm-Mounted Anchor", "{3}");
        var mine = Mine(game);
        for (var i = 0; i < held; i++) Held(game, Bear);
        Equip(game, anchor, mana, mine);
    }

    [Theory]
    [InlineData("Relic", 1)]
    [InlineData("Forest", 2)]
    public void Alpharael_draws_two_and_wants_an_artifact(string discards, int gone)
    {
        var game = Start(new Do(discards, yes: discards == "Relic"));
        var relic = Held(game, Thing("Relic", "{2}", "Artifact"));
        var it = Play(game, "Alpharael, Dreaming Acolyte", "{1}{U}{B}");
        Assert.Equal((3 - gone, gone, discards == "Relic" ? Zone.Graveyard : Zone.Hand, true), (Hand(game), game.P0().Graveyard.Count, In(game, relic), Has(game, it, "Deathtouch")));
        Turn(game, P1);
        Assert.False(Has(game, it, "Deathtouch"));
    }

    [Fact]
    public void Seizan_perverts_every_upkeep()
    {
        var game = Start();
        Play(game, "Seizan, Perverter of Truth", "{3}{B}{B}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("0:2", "20:18"), (Hands(game), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("2:2", "18:18"), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Ancient_Silver_Dragon_draws_what_it_rolls_and_lifts_the_limit_for_good()
    {
        var rolls = new HashSet<int>();
        for (var before = 0; before < 6; before++)
        {
            var game = Start();
            for (var i = 0; i < before; i++) game.Rng.Next(20);
            var it = Play(game, "Ancient Silver Dragon", "{6}{U}{U}");
            Assert.True(Has(game, it, "Flying"));
            Fight(game, [it]);
            var rolled = Assert.Single(game.LastDice);
            Assert.Equal((rolled, 12), (Hand(game), Life(game, P1)));
            rolls.Add(rolled);
            Dies(game, it);
            for (var i = 0; i < 9; i++) { Held(game, Bear); Held(game, Bear, P1); }
            Turn(game, P1);
            Turn(game, P0);
            Turn(game, P1);
            Assert.Equal($"{rolled + 9}:7", Hands(game));
        }
        Assert.True(rolls.Count > 2);
    }

    [Theory]
    [InlineData(Zone.Graveyard, "5:0", "Hand,Hand")]
    [InlineData(Zone.Hand, "3:0", "Exile,Exile")]
    public void Induced_Amnesia_gives_the_forgotten_cards_back(Zone to, string hands, string zones)
    {
        var game = Start(new Do("P0"));
        var old = new[] { Held(game, Creature("One")), Held(game, Creature("Two")) };
        var it = Play(game, "Induced Amnesia", "{2}{U}");
        Assert.Equal(("2:0", "Exile,Exile", true), (Hands(game), Zones(game, old), old.All(x => game.State.Object(x).FaceDown)));
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal((to == Zone.Graveyard ? "4:0" : hands, zones), (Hands(game), Zones(game, old)));
    }

    [Fact]
    public void Induced_Amnesia_makes_an_opponent_forget()
    {
        var game = Start(new Do("P1"));
        var (mine, theirs) = (Held(game, Bear), Held(game, Bear, P1));
        var it = Play(game, "Induced Amnesia", "{2}{U}");
        Assert.Equal(("1:1", "Hand,Exile"), (Hands(game), Zones(game, mine, theirs)));
        Dies(game, it);
        Assert.Equal(("1:2", "Hand,Hand"), (Hands(game), Zones(game, mine, theirs)));
    }
}
