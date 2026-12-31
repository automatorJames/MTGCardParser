using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 056: abilities under an "if" about what happened this turn, the counters on a permanent, a designation, or the mana spent.</summary>
public sealed class Parcel056Tests : CardPlay
{
    const int FaceDownWay = -3, SuspendWay = -5, EvokeWay = -8, PlotWay = -10, WebWay = -34, FlashbackWay = -2, DisturbWay = -25;

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear") => Put(game, Creature(name, power, toughness, type), P1);

    static ObjectId Hold(Game game, PlayerId? who = null, string name = "Held") => Put(game, Creature(name), who ?? P0, Zone.Hand);

    static void Changes(Game game, PlayerId who, int life)
    {
        game.ChangeLife(who, life, "test");
        Settle(game);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static void Kill(Game game, params ObjectId[] dying)
    {
        game.DestroyTogether(dying);
        Settle(game);
    }

    static void Move(Game game, ObjectId id, Zone zone)
    {
        game.MoveToZone(id, zone);
        Settle(game);
    }

    static void Ready(Game game, PlayerId? who = null) => game.Emit(new SummoningSicknessCleared(who ?? P0));

    /// <summary>Goes to a step and leaves what triggers on the stack.</summary>
    static void Open(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        game.CheckStateAndTriggers();
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Tell(Game game, ObjectId id) => string.Join(" ", new[] { Looks(game, id) }.Concat(Now(game, id).Keywords.Order()));

    /// <summary>What tokens a player has, each with its keywords.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Tell(game, x.Id)).Order());

    static bool WayOpen(Game game, ObjectId card, int way, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card && cast.Alternative == way);
    }

    /// <summary>Casts (or plots, or suspends) a card in another way than for its mana cost, for exactly what that costs.</summary>
    static ObjectId Otherwise(Game game, ObjectId card, int way, string mana, bool settle = true)
    {
        foreach (var less in TooLittle(mana))
            Assert.False(WayOpen(game, card, way, less), $"open for {less}");
        Assert.True(WayOpen(game, card, way, mana), "not open");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == way), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    /// <summary>Casts a card that stands somewhere already, in whatever way is offered, with this mana and no other.</summary>
    static void CastFrom(Game game, ObjectId card, string mana = "", PlayerId? by = null, bool settle = true)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card), by ?? P0);
        if (settle)
            Settle(game);
    }

    static void TurnUp(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == card), P0);
        Settle(game);
    }

    /// <summary>Another player's answers from here on.</summary>
    sealed class Turncoat(IDecisionMaker first) : IDecisionMaker
    {
        public IDecisionMaker Now { get; set; } = first;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets { Candidates: [{ IsAbility: true } ability, ..] } ? DecisionResponse.Of([ability]) : Now.Decide(state, decision);
    }

    // ---- Creatures that died this turn --------------------------------------------------------------------------

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Kuon_Ogre_Ascendant_flips_when_three_have_died_and_then_each_player_sacrifices_in_their_upkeep(int dead, bool flips)
    {
        var game = Start(second: new Do("Small"));
        var it = Play(game, "Kuon, Ogre Ascendant // Kuon's Essence", "{B}{B}{B}");
        Next(game, P1);
        Kill(game, [.. Enumerable.Range(0, dead).Select(i => i == 0 ? Mine(game) : Foe(game))]);
        Begin(game, Step.End, P1);
        Assert.Equal(flips ? "Black Enchantment" : "2/4 Black Creature Monk Ogre", Looks(game, it));
        var (mine, small, big) = (Mine(game), Foe(game, name: "Small"), Foe(game, 5, 5, "Big"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(flips ? "Graveyard,Battlefield,Battlefield" : "Battlefield,Battlefield,Battlefield", Zones(game, mine, small, big));
        mine = Mine(game);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(flips ? "Battlefield,Graveyard,Battlefield" : "Battlefield,Battlefield,Battlefield", Zones(game, mine, small, big));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(2, 0, 2)]
    [InlineData(2, 1, 3)]
    public void Feast_of_the_Victorious_Dead_gains_life_and_shares_out_counters_for_the_dead(int dead, int inResponse, int amount)
    {
        var game = Start(new Do("One|Two"));
        Play(game, "Feast of the Victorious Dead", "{W}{B}");
        var (one, two, foe) = (Mine(game, name: "One"), Mine(game, name: "Two"), Foe(game, name: "Three"));
        var late = Foe(game);
        Kill(game, [.. Enumerable.Range(0, dead).Select(i => i == 0 ? Mine(game) : Foe(game))]);
        Open(game, Step.End);
        if (inResponse > 0)
            game.MoveToZone(late, Zone.Graveyard);
        Settle(game);
        Assert.Equal((20 + amount, amount, 0), (Life(game), Counters(game, one) + Counters(game, two), Counters(game, foe)));
        Assert.Equal(amount > 0, Counters(game, one) > 0 && Counters(game, two) > 0);
    }

    [Fact]
    public void Feast_of_the_Victorious_Dead_waits_for_your_own_end_step()
    {
        var game = Start();
        Play(game, "Feast of the Victorious Dead", "{W}{B}");
        Next(game, P1);
        Kill(game, Mine(game));
        Begin(game, Step.End, P1);
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(2, 0, 1)]
    [InlineData(0, 2, 0)]
    public void Denethor_Ruling_Steward_makes_one_soldier_if_a_creature_died_under_your_control(int mine, int theirs, int soldiers)
    {
        var game = Start();
        Kill(game, [.. Enumerable.Range(0, mine).Select(_ => Mine(game)), .. Enumerable.Range(0, theirs).Select(_ => Foe(game))]);
        Play(game, "Denethor, Ruling Steward", "{1}{W}{B}");
        Begin(game, Step.End);
        Assert.Equal(soldiers == 0 ? "" : "1/1 White Creature Human Soldier", Made(game));
    }

    [Fact]
    public void Denethor_Ruling_Steward_sacrifices_another_creature_to_drain()
    {
        var game = Start();
        var it = Play(game, "Denethor, Ruling Steward", "{1}{W}{B}");
        Foe(game);
        Assert.False(Offered(game, it, "{2}"));
        var other = Mine(game);
        Pay(game, it, "{2}");
        Assert.Equal((21, 19, "Battlefield,Graveyard"), (Life(game), Life(game, P1), Zones(game, it, other)));
    }

    [Fact]
    public void Intermediate_Chirography_makes_an_inkling_and_at_level_2_grows_a_creature_for_the_first_life_lost_each_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Intermediate Chirography", "{1}{B}");
        Assert.Equal("2/1 White Black Creature Inkling Flying", Made(game));
        var mine = Mine(game);
        Next(game, P1);
        Changes(game, P0, -1);
        Assert.Equal(0, Counters(game, mine));
        Next(game, P0);
        Changes(game, P0, -1);
        Pay(game, it, "{1}{B}", "level 2");
        Changes(game, P0, -1);
        Assert.Equal(0, Counters(game, mine));
        Next(game, P1);
        Changes(game, P1, -3);
        Assert.Equal(0, Counters(game, mine));
        Changes(game, P0, -2);
        Changes(game, P0, -2);
        Assert.Equal(1, Counters(game, mine));
    }

    [Theory]
    [InlineData("counter", 2)]
    [InlineData("my aura", 2)]
    [InlineData("their aura", 1)]
    [InlineData("equipment", 2)]
    [InlineData("nothing", 1)]
    [InlineData("theirs", 1)]
    public void Intermediate_Chirography_at_level_3_makes_an_inkling_for_a_modified_creature_that_died(string how, int inklings)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Intermediate Chirography", "{1}{B}");
        Pay(game, it, "{1}{B}", "level 2");
        Pay(game, it, "{2}{B}", "level 3");
        Next(game, P1);
        var dying = how == "theirs" ? Foe(game) : Mine(game);
        if (how is "counter" or "theirs")
            Count(game, dying, "-1/-1", 1);
        if (how.EndsWith("aura"))
            Wear(game, "Holy Strength", dying, how == "my aura" ? P0 : P1);
        if (how == "equipment")
            Wear(game, "Bonesplitter", dying);
        Kill(game, dying);
        Begin(game, Step.End, P1);
        Assert.Equal(inklings, Tokens(game).Count);
    }

    // ---- What entered this turn ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(1, 1, false)]
    public void Malcator_Purity_Overseer_makes_a_second_golem_if_three_artifacts_entered(int mine, int theirs, bool second)
    {
        var game = Start();
        const string golem = "3/3 Colorless Artifact Creature Golem Phyrexian";
        // What entered before Malcator, and what is gone again, counts too.
        for (var i = 0; i < mine; i++)
            Move(game, Put(game, "Sol Ring"), Zone.Hand);
        for (var i = 0; i < theirs; i++)
            Put(game, "Sol Ring", P1);
        Mine(game);
        Play(game, "Malcator, Purity Overseer", "{1}{W}{U}");
        Assert.Equal(golem, Made(game));
        Begin(game, Step.End);
        Assert.Equal(second ? $"{golem}, {golem}" : golem, Made(game));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal(second ? 2 : 1, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true, 1, 22)]
    [InlineData(false, 0, 20)]
    public void Spider_UK_draws_and_gains_life_if_two_creatures_entered(bool mine, int hand, int life)
    {
        var game = Start();
        Play(game, "Spider-UK", "{3}{W}");
        _ = mine ? Mine(game) : Foe(game);
        Put(game, "Sol Ring");
        Begin(game, Step.End);
        Assert.Equal((hand, life), (Hand(game), Life(game)));
        Next(game, P1);
        Mine(game);
        Mine(game);
        Begin(game, Step.End, P1);
        Assert.Equal((hand, life), (Hand(game), Life(game)));
    }

    [Fact]
    public void Spider_UK_slings_in_for_a_tapped_creature()
    {
        var game = Start();
        var (other, it) = (Mine(game), Put(game, "Spider-UK", zone: Zone.Hand));
        Assert.False(WayOpen(game, it, WebWay, "{2}{W}"));
        game.Emit(new Tapped(other));
        Otherwise(game, it, WebWay, "{2}{W}");
        Assert.Equal(("Battlefield,Hand", "3/4"), (Zones(game, it, other), PT(game, it)));
    }

    [Theory]
    [InlineData("mine", true)]
    [InlineData("theirs", false)]
    [InlineData("none", false)]
    public void Wary_Farmer_surveils_if_another_creature_entered(string who, bool surveils)
    {
        var game = Start();
        Play(game, "Wary Farmer", "{1}{G}{W}");
        if (who != "none")
            Put(game, Bear, who == "mine" ? P0 : P1);
        Top(game, "Forest");
        Begin(game, Step.End);
        Assert.Equal(surveils ? 1 : 0, game.Log.OfType<Scryed>().Count(x => x.Surveil && x.Player == P0 && x.Top.Count + x.Bottom.Count == 1));
    }

    [Theory]
    [InlineData("mine", true)]
    [InlineData("theirs", false)]
    [InlineData("none", false)]
    public void Waterspout_Warden_flies_if_another_creature_entered(string who, bool flies)
    {
        var game = Start();
        var it = Play(game, "Waterspout Warden", "{2}{U}");
        if (who != "none")
            Put(game, Bear, who == "mine" ? P0 : P1);
        Assert.False(Has(game, it, "Flying"));
        Attack(game, it);
        Assert.Equal(("3/2", flies), (PT(game, it), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.False(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(2, 0, 1)]
    [InlineData(0, 1, 0)]
    public void Oath_of_Liliana_edicts_and_makes_a_zombie_if_a_planeswalker_entered(int mine, int theirs, int zombies)
    {
        var game = Start(second: new Do("Small"));
        var (small, big, own) = (Foe(game, name: "Small"), Foe(game, 5, 5, "Big"), Mine(game));
        Play(game, "Oath of Liliana", "{2}{B}");
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, small, big, own));
        Begin(game, Step.End);
        Assert.Equal("", Made(game));
        Next(game, P1);
        for (var i = 0; i < mine; i++)
            Move(game, Put(game, "Chandra, Torch of Defiance"), Zone.Graveyard);
        for (var i = 0; i < theirs; i++)
            Put(game, "Chandra, Torch of Defiance", P1);
        Begin(game, Step.End, P1);
        Assert.Equal(zombies == 0 ? "" : "2/2 Black Creature Zombie", Made(game));
    }

    [Theory]
    [InlineData(1, 0, 18)]
    [InlineData(2, 0, 18)]
    [InlineData(0, 1, 20)]
    public void Oath_of_Chandra_burns_a_creature_and_then_the_opponent_if_a_planeswalker_entered(int mine, int theirs, int life)
    {
        var game = Start(new Do("Mine|Foe"));
        var (own, foe) = (Mine(game, 4, 4), Foe(game, 4, 4));
        Play(game, "Oath of Chandra", "{1}{R}");
        Assert.Equal((0, 3), (game.State.Object(own).Damage, game.State.Object(foe).Damage));
        Begin(game, Step.End);
        Assert.Equal(20, Life(game, P1));
        Next(game, P1);
        for (var i = 0; i < mine + theirs; i++)
            Put(game, "Chandra, Torch of Defiance", i < mine ? P0 : P1);
        Begin(game, Step.End, P1);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Iron_Man_Master_of_Machines_grows_with_artifacts_and_draws_if_one_entered()
    {
        var game = Start();
        var it = Play(game, "Iron Man, Master of Machines", "{2}{U}{R}");
        Assert.Equal((true, true, "1/4"), (Has(game, it, "Flying"), Has(game, it, "Vigilance"), PT(game, it)));
        // It is an artifact that entered itself: its text doesn't say "another".
        Attack(game, it);
        Assert.Equal(1, Hand(game));
        Next(game, P0);
        Put(game, "Sol Ring", P1);
        Attack(game, it);
        Assert.Equal((1, "1/4"), (Hand(game), PT(game, it)));
        Next(game, P0);
        Put(game, "Sol Ring");
        Put(game, "Ornithopter");
        Attack(game, it);
        Assert.Equal((2, "3/4"), (Hand(game), PT(game, it)));
    }

    [Theory]
    [InlineData("face down", 1)]
    [InlineData("face down, then up", 1)]
    [InlineData("manifested", 1)]
    [InlineData("face up", 0)]
    [InlineData("face up, then down", 0)]
    public void Tunnel_Tipster_grows_if_a_face_down_creature_entered(string how, int counters)
    {
        var game = Start();
        var it = Play(game, "Tunnel Tipster", "{1}{G}");
        Assert.Equal("G", TapsFor(game, it));
        game.Emit(new Tapped(it));
        if (how.StartsWith("face down"))
        {
            var other = Otherwise(game, Put(game, "Jeering Instigator", zone: Zone.Hand), FaceDownWay, "{3}");
            Assert.Equal((true, "2/2"), (game.State.Object(other).FaceDown, PT(game, other)));
            if (how.EndsWith("up"))
                TurnUp(game, other, "{2}{R}");
        }
        else if (how == "manifested")
            Cast(game, "Temur War Shaman");
        else
        {
            var other = Mine(game);
            if (how.EndsWith("down"))
                game.Emit(new TurnedFace(other, true));
        }
        Begin(game, Step.End);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("mine", true)]
    [InlineData("theirs", false)]
    [InlineData("creature", false)]
    public void Wandering_Troubadour_ventures_if_a_land_entered(string what, bool ventures)
    {
        var game = Start();
        Play(game, "Wandering Troubadour", "{3}{G}");
        if (what == "mine")
            PlayLand(game, "Forest");
        else if (what == "theirs")
            Put(game, "Forest", P1);
        else
            Mine(game);
        Begin(game, Step.End);
        Assert.Equal((ventures ? 1 : 0, 0), (game.P0().DungeonRoom, game.P1().DungeonRoom));
        Next(game, P1);
        PutLand(game);
        Begin(game, Step.End, P1);
        Assert.Equal(ventures ? 1 : 0, game.P0().DungeonRoom);

        static void PutLand(Game game) => Put(game, "Forest");
    }

    // ---- Damage, attacks and cards that left -------------------------------------------------------------------

    [Theory]
    [InlineData(0, "0/3")]
    [InlineData(1, "0/4")]
    [InlineData(2, "0/4")]
    public void Wall_of_Resistance_hardens_once_at_each_end_step_after_damage(int hits, string size)
    {
        var game = Start();
        var it = Play(game, "Wall of Resistance", "{1}{W}");
        Next(game, P1);
        for (var i = 0; i < hits; i++)
            Hit(game, Foe(game), it, 1);
        Begin(game, Step.End, P1);
        Assert.Equal((size, true, true), (PT(game, it), Has(game, it, "Defender"), Has(game, it, "Flying")));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData("me", 1, true)]
    [InlineData("me", 2, false)]
    [InlineData("walker", 1, false)]
    [InlineData("nobody", 1, false)]
    public void O_Kagachi_Vengeful_Kami_exiles_a_nonland_permanent_of_who_attacked_you_last_turn(string attacked, int turnsAgo, bool exiles)
    {
        var game = Start(new Do("Mine|Plains|Prize"));
        var it = Play(game, "O-Kagachi, Vengeful Kami", "{1}{W}{U}{B}{R}{G}");
        Mine(game);
        Put(game, "Plains", P1);
        var prize = Put(game, Thing("Prize", "{2}", "Artifact"), P1);
        var foe = Foe(game);
        var walker = Put(game, "Chandra, Torch of Defiance");
        Next(game, P1);
        if (attacked == "me")
            Attack(game, foe);
        else if (attacked == "walker")
        {
            game.Emit(new StepBegan(Step.DeclareAttackers, P1));
            game.Emit(new AttackersDeclared(P1, [foe], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foe, TargetRef.Of(walker))));
            Settle(game);
        }
        game.Emit(new CombatEnded());
        for (; turnsAgo > 1; turnsAgo--)
        {
            Next(game, P0);
            Next(game, P1);
        }
        Next(game, P0);
        Fight(game, [it]);
        Assert.Equal((14, exiles ? Zone.Exile : Zone.Battlefield, true, true), (Life(game, P1), In(game, prize), Has(game, it, "Flying"), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(true, "Colorless Artifact Treasure")]
    [InlineData(false, "")]
    public void Relic_Retriever_finds_a_treasure_if_a_card_left_your_graveyard(bool mine, string made)
    {
        var game = Start();
        var it = Play(game, "Relic Retriever", "{1}{R}");
        var (own, theirs) = (Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P1, Zone.Graveyard));
        Begin(game, Step.End);
        Next(game, P1);
        Move(game, mine ? own : theirs, Zone.Exile);
        Begin(game, Step.End, P1);
        Assert.Equal((made, true), (Made(game), Has(game, it, "FirstStrike")));
        if (mine)
            Assert.True(Offered(game, Tokens(game)[0].Id, "", "add one mana of any color"));
    }

    [Theory]
    [InlineData(true, false, 17)]
    [InlineData(true, true, 17)]
    [InlineData(false, false, 20)]
    public void Gau_Feral_Youth_grows_attacking_and_deals_its_power_if_a_card_left_your_graveyard(bool mine, bool gone, int life)
    {
        var game = Start();
        var it = Play(game, "Gau, Feral Youth", "{1}{R}");
        Attack(game, it);
        Assert.Equal(("3/3", 1), (PT(game, it), Counters(game, it)));
        Next(game, P1);
        Move(game, Put(game, Bear, mine ? P0 : P1, Zone.Graveyard), Zone.Hand);
        Open(game, Step.End, P1);
        if (gone)
            game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    // ---- Spells cast ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(0, 2, true)]
    public void Call_of_the_Full_Moon_is_sacrificed_if_a_player_cast_two_spells_last_turn(int mine, int theirs, bool gone)
    {
        var game = Start(new Do("Mine|P1"), new Do("P0"));
        var own = Mine(game);
        var it = Play(game, "Call of the Full Moon", "{1}{R}");
        Assert.Equal(("5/4", true), (PT(game, own), Has(game, own, "Trample")));
        // The Aura is the first of its caster's spells.
        for (var i = 0; i < mine; i++)
            Cast(game, "Opt");
        for (var i = 0; i < theirs; i++)
            Cast(game, "Opt", P1);
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((gone ? Zone.Graveyard : Zone.Battlefield, gone ? "2/2" : "5/4"), (In(game, it), PT(game, own)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(gone ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Reverberating_Summons_becomes_a_monk_in_each_combat_after_two_spells()
    {
        var game = Start();
        var it = Play(game, "Reverberating Summons", "{1}{R}");
        Cast(game, "Opt", P1);
        Begin(game, Step.BeginCombat);
        Assert.Equal("Red Enchantment", Tell(game, it));
        Next(game, P1);
        Cast(game, "Opt");
        Cast(game, "Opt");
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("3/3 Red Creature Enchantment Monk Haste", Tell(game, it));
        Next(game, P0);
        Assert.Equal("Red Enchantment", Tell(game, it));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Reverberating_Summons_trades_your_hand_for_two_cards(int held)
    {
        var game = Start();
        var it = Play(game, "Reverberating Summons", "{1}{R}");
        for (var i = 0; i < held; i++)
            Hold(game);
        Pay(game, it, "{1}{R}");
        Assert.Equal((2, held + 1, Zone.Graveyard), (Hand(game), game.P0().Graveyard.Count, In(game, it)));
    }

    [Theory]
    [InlineData("none", 0)]
    [InlineData("mine", 1)]
    [InlineData("theirs", 0)]
    public void Loan_Shark_draws_as_the_second_spell_itself_counted(string first, int hand)
    {
        var game = Start();
        if (first != "none")
            Cast(game, "Healing Salve", first == "mine" ? P0 : P1);
        Play(game, "Loan Shark", "{3}{U}");
        Assert.Equal(hand, Hand(game));
    }

    [Fact]
    public void Loan_Shark_is_plotted_and_cast_free_on_a_later_turn()
    {
        var game = Start();
        var it = Otherwise(game, Put(game, "Loan Shark", zone: Zone.Hand), PlotWay, "{3}{U}");
        Assert.Equal((Zone.Exile, false), (In(game, it), CanCast(game, it)));
        Next(game, P1);
        Assert.False(CanCast(game, it));
        Next(game, P0);
        CastFrom(game, it);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(3, 0, 0, true)]
    [InlineData(2, 2, 0, false)]
    [InlineData(3, 0, 1, false)]
    public void Arclight_Phoenix_returns_in_your_combat_after_three_instants_or_sorceries(int instants, int creatures, int whose, bool returns)
    {
        var game = Start();
        var it = Put(game, "Arclight Phoenix", zone: Zone.Graveyard);
        var player = new PlayerId(whose);
        if (whose == 1)
            Next(game, P1);
        for (var i = 0; i < instants; i++)
            Cast(game, i == 0 && whose == 0 ? "Divination" : "Opt");
        for (var i = 0; i < creatures; i++)
            Cast(game, Bear);
        Begin(game, Step.BeginCombat, player);
        Assert.Equal(returns ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (returns)
            Assert.Equal((P0, false), (game.State.Object(it).Controller, Tapped(game, it)));
    }

    [Fact]
    public void Arclight_Phoenix_flies_in_at_once()
    {
        var game = Start();
        Assert.False(Castable(game, Put(game, "Arclight Phoenix", zone: Zone.Hand), "{4}"));
        var it = Cast(game, "Arclight Phoenix");
        Fight(game, [it], (Foe(game), it));
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("Opt", 2)]
    [InlineData("Llanowar Elves", 1)]
    public void Council_of_Reeds_multiplies_after_a_noncreature_spell(string spell, int councils)
    {
        var game = Start();
        var it = Play(game, "Council of Reeds", "{2}{U}");
        Cast(game, spell);
        Begin(game, Step.BeginCombat);
        Assert.Equal((councils, councils - 1, Zone.Battlefield), (On(game, "Council of Reeds"), Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Council_of_Reeds_spares_only_your_creatures_from_the_legend_rule()
    {
        var game = Start();
        Put(game, "Council of Reeds");
        Put(game, "Gau, Feral Youth");
        Enter(game, "Gau, Feral Youth");
        Put(game, "Oath of Chandra");
        Enter(game, "Oath of Chandra");
        Put(game, "Gau, Feral Youth", P1);
        Enter(game, "Gau, Feral Youth", P1);
        Assert.Equal((2, 1, 1), (On(game, "Gau, Feral Youth"), On(game, "Oath of Chandra"), On(game, "Gau, Feral Youth", P1)));
    }

    [Theory]
    [InlineData("Opt", "Colorless Artifact Treasure")]
    [InlineData("Llanowar Elves", "")]
    public void Alicia_Masters_Skilled_Sculptor_makes_a_treasure_after_a_noncreature_spell(string spell, string made)
    {
        var game = Start();
        Play(game, "Alicia Masters, Skilled Sculptor", "{1}{R}");
        Cast(game, spell);
        Begin(game, Step.BeginCombat);
        Assert.Equal(made, Made(game));
    }

    [Fact]
    public void Alicia_Masters_Skilled_Sculptor_gives_all_creatures_back_to_their_owners()
    {
        var game = Start();
        Play(game, "Alicia Masters, Skilled Sculptor", "{1}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Wear(game, "Mind Control", foe);
        Wear(game, "Mind Control", mine, P1);
        Assert.Equal((P1, P0), (Of(mine), Of(foe)));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal((P1, P0), (Of(mine), Of(foe)));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal((P0, P1), (Of(mine), Of(foe)));

        PlayerId Of(ObjectId id) => game.State.Object(id).Controller;
    }

    [Theory]
    [InlineData("Opt", 2)]
    [InlineData("Llanowar Elves", 0)]
    public void Mister_Fantastic_draws_after_a_noncreature_spell(string spell, int hand)
    {
        var game = Start();
        var it = Play(game, "Mister Fantastic", "{2}{U}");
        Cast(game, spell);
        Begin(game, Step.BeginCombat);
        // Opt has drawn a card of its own.
        Assert.Equal((hand, true, true), (Hand(game), Has(game, it, "Reach"), Has(game, it, "Vigilance")));
    }

    [Fact]
    public void Mister_Fantastic_copies_a_triggered_ability_twice_with_new_targets()
    {
        var me = new Turncoat(new Do("First"));
        var game = Start(me);
        var it = Play(game, "Mister Fantastic", "{2}{U}");
        var (first, second) = (Foe(game, 3, 9, "First"), Foe(game, 3, 9, "Second"));
        Cast(game, "Oath of Chandra", settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        Pay(game, it, "{R}{G}{W}{U}{T}", settle: false);
        me.Now = new Do("Second");
        Settle(game);
        Assert.Equal((3, 6), (game.State.Object(first).Damage, game.State.Object(second).Damage));
    }

    [Theory]
    [InlineData("Opt", null, Zone.Battlefield)]
    [InlineData("Opt", "cast", Zone.Hand)]
    [InlineData("Llanowar Elves", null, Zone.Library)]
    public void Franklin_Richards_Ascendant_discovers_6_after_a_noncreature_spell(string spell, string no, Zone zone)
    {
        var game = Start(new Do(no: no));
        Play(game, "Franklin Richards, Ascendant", "{5}{R}");
        Cast(game, spell);
        var hit = Top(game, Creature("Six", 6, 6, cost: "{5}{G}"));
        var seven = Top(game, Creature("Seven", 7, 7, cost: "{6}{G}"));
        var land = Top(game, "Island");
        Pool(game, "");
        Begin(game, Step.BeginCombat);
        Assert.Equal((zone, "Library,Library"), (In(game, hit), Zones(game, seven, land)));
        if (zone != Zone.Library)
            Assert.Equal([seven, land], game.P0().Library.TakeLast(2).OrderBy(x => x.Value));
    }

    [Theory]
    [InlineData("{3}", 0, 0)]
    [InlineData("{4}", 0, 1)]
    [InlineData("{4}", 1, 0)]
    public void Rhino_Barreling_Brute_draws_attacking_after_a_spell_of_mana_value_4(string cost, int by, int hand)
    {
        var game = Start();
        var it = Play(game, "Rhino, Barreling Brute", "{3}{R}{R}{G}{G}");
        Assert.Equal((true, true, true), (Has(game, it, "Vigilance"), Has(game, it, "Trample"), Has(game, it, "Haste")));
        Attack(game, it);
        Assert.Equal(1, Hand(game));
        Next(game, P0);
        Cast(game, Thing("Spell", cost, "Instant"), new PlayerId(by));
        Attack(game, it);
        Assert.Equal(1 + hand, Hand(game));
    }

    [Theory]
    [InlineData("nothing", true)]
    [InlineData("from the graveyard", true)]
    [InlineData("from the hand", false)]
    [InlineData("in response", false)]
    [InlineData("the other player", true)]
    public void Wrangler_of_the_Damned_makes_a_spirit_if_you_cast_nothing_from_your_hand(string cast, bool makes)
    {
        var game = Start();
        Next(game, P1);
        Cast(game, "Wrangler of the Damned");
        Begin(game, Step.End, P1);
        Assert.Equal("", Made(game));
        Next(game, P0);
        CastSome(game, cast);
        Open(game, Step.End);
        if (cast == "in response")
            Cast(game, "Opt");
        Settle(game);
        Assert.Equal(makes ? "2/2 White Creature Spirit Flying" : "", Made(game));
    }

    static void CastSome(Game game, string cast)
    {
        if (cast == "from the graveyard")
            Otherwise(game, Put(game, "Think Twice", zone: Zone.Graveyard), FlashbackWay, "{2}{U}");
        else if (cast is "from the hand" or "the other player")
            Cast(game, "Opt", cast == "from the hand" ? P0 : P1);
    }

    [Theory]
    [InlineData("nothing", 1)]
    [InlineData("from the hand", 0)]
    [InlineData("the other player", 1)]
    public void Canyon_Crab_loots_if_you_cast_nothing_from_your_hand(string cast, int loots)
    {
        var game = Start();
        var it = Play(game, "Canyon Crab", "{1}{U}");
        Pay(game, it, "{1}{U}");
        Assert.Equal("2/3", PT(game, it));
        Begin(game, Step.End);
        Assert.Equal((0, 0), (Hand(game), game.P0().Graveyard.Count));
        Next(game, P0);
        Assert.Equal("0/5", PT(game, it));
        CastSome(game, cast);
        var (hand, dead) = (Hand(game), game.P0().Graveyard.Count);
        var library = Library(game);
        Begin(game, Step.End);
        Assert.Equal((library - loots, hand, dead + loots), (Library(game), Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("nothing", true)]
    [InlineData("from the graveyard", false)]
    [InlineData("from the hand", false)]
    [InlineData("the other player", true)]
    public void Nightpack_Ambusher_leads_wolves_and_brings_one_if_you_cast_no_spell(string cast, bool brings)
    {
        var game = Start();
        Next(game, P1);
        var it = Cast(game, "Nightpack Ambusher");
        var (wolf, werewolf, bear, foe) = (Mine(game, type: "Wolf"), Mine(game, type: "Werewolf"), Mine(game), Foe(game, type: "Wolf"));
        Assert.Equal(("4/4", "3/3", "3/3", "2/2", "2/2"), (PT(game, it), PT(game, wolf), PT(game, werewolf), PT(game, bear), PT(game, foe)));
        Next(game, P0);
        CastSome(game, cast);
        Begin(game, Step.End);
        Assert.Equal(brings ? "3/3 Green Creature Wolf" : "", Made(game));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(brings ? 1 : 0, Tokens(game).Count);
    }

    [Theory]
    [InlineData("nothing", 2)]
    [InlineData("from the graveyard", 0)]
    [InlineData("from the hand", 0)]
    public void Edgar_Moonlit_Sovereign_grows_if_you_cast_no_spell(string cast, int counters)
    {
        var game = Start();
        Next(game, P1);
        var it = Cast(game, "Edgar, Moonlit Sovereign");
        Next(game, P0);
        CastSome(game, cast);
        Begin(game, Step.End);
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Edgar_Moonlit_Sovereign_adds_to_the_counters_of_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Edgar, Moonlit Sovereign", "{3}{G}{G}");
        var (some, none, foe) = (Mine(game), Mine(game), Foe(game));
        Count(game, some, "+1/+1", 2);
        Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{4}{G}");
        Assert.Equal((0, 3, 0, 1), (Counters(game, it), Counters(game, some), Counters(game, none), Counters(game, foe)));
    }

    [Fact]
    public void Impatience_burns_each_player_who_casts_no_spell_in_their_turn()
    {
        var game = Start();
        Play(game, "Impatience", "{2}{R}");
        Begin(game, Step.End);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Next(game, P1);
        Cast(game, "Opt");
        Begin(game, Step.End, P1);
        Assert.Equal((20, 18), (Life(game), Life(game, P1)));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal((18, 18), (Life(game), Life(game, P1)));
        Next(game, P1);
        Cast(game, "Opt", P1);
        Begin(game, Step.End, P1);
        Assert.Equal((18, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("nothing", true)]
    [InlineData("Opt", true)]
    [InlineData("Llanowar Elves", false)]
    public void Predatory_Advantage_makes_a_lizard_if_the_opponent_cast_no_creature_spell(string cast, bool makes)
    {
        var game = Start();
        Play(game, "Predatory Advantage", "{3}{R}{G}");
        Begin(game, Step.End);
        Assert.Equal("", Made(game));
        Next(game, P1);
        Cast(game, "Ambush Viper");
        if (cast != "nothing")
            Cast(game, cast, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(makes ? "2/2 Green Creature Lizard" : "", Made(game));
    }

    // ---- Cards discarded and drawn ------------------------------------------------------------------------------

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Ragged_Recluse_turns_into_Odious_Witch_if_you_discarded(int who, bool turns)
    {
        var game = Start();
        var it = Play(game, "Ragged Recluse // Odious Witch", "{1}{B}");
        var player = new PlayerId(who);
        game.Discard(player, Hold(game, player));
        Begin(game, Step.End);
        Assert.Equal(turns ? "3/3 Black Creature Human Warlock" : "2/1 Black Creature Human Peasant", Looks(game, it));
        Next(game, P0);
        Attack(game, it);
        Assert.Equal(turns ? (21, 19) : (20, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(3, 0, true)]
    [InlineData(2, 3, false)]
    public void Lyra_Tolarian_Archangel_makes_an_angel_if_you_drew_three(int mine, int theirs, bool makes)
    {
        var game = Start();
        Play(game, "Lyra, Tolarian Archangel", "{1}{U}{U}");
        Next(game, P1);
        Draws(game, mine);
        Draws(game, theirs, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(makes ? "3/3 Blue Creature Angel Flying" : "", Made(game));
    }

    [Fact]
    public void Lyra_Tolarian_Archangel_draws_two_for_combat_damage_until_end_of_turn()
    {
        var game = Start();
        var it = Play(game, "Lyra, Tolarian Archangel", "{1}{U}{U}");
        Fight(game, [it], (Foe(game), it));
        Assert.Equal((17, 0), (Life(game, P1), Hand(game)));
        Next(game, P0);
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{U}{U}");
        Fight(game, [it]);
        Assert.Equal((14, 2), (Life(game, P1), Hand(game)));
        Next(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal((11, 2), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(1, "2/2", false)]
    [InlineData(2, "5/2", true)]
    public void Lake_town_Toymaker_arms_another_creature_if_you_drew_two(int drawn, string size, bool first)
    {
        var game = Start(new Do("Foe|Lake-town Toymaker|Mine"));
        var it = Play(game, "Lake-town Toymaker", "{3}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Draws(game, drawn);
        Begin(game, Step.BeginCombat);
        Assert.Equal((size, first, "3/4", "2/2"), (PT(game, mine), Has(game, mine, "FirstStrike"), PT(game, it), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "FirstStrike")));
    }

    // ---- Life gained and lost -----------------------------------------------------------------------------------

    [Theory]
    [InlineData("Gwaihir, Greatest of the Eagles", "{4}{W}", 3, true, "0 27 3/3 White Creature Bird Flying")]
    [InlineData("Resplendent Angel", "{1}{W}{W}", 5, true, "0 27 4/4 White Creature Angel Flying Vigilance")]
    [InlineData("The Gaffer", "{2}{W}", 3, true, "1 27 ")]
    [InlineData("Syndicate Heavy", "{2}{W}{B}", 4, true, "0 27 Colorless Artifact Clue")]
    [InlineData("Indulging Patrician", "{1}{W}{B}", 3, false, "0 24 ")]
    [InlineData("Regna, the Redeemer", "{5}{W}", 1, true, "0 27 1/1 White Creature Warrior, 1/1 White Creature Warrior")]
    public void An_end_step_after_life_gained_counts_only_what_you_gained_this_turn(string card, string cost, int needed, bool each, string gives)
    {
        // Gained in two parts, more lost than gained, and the other player gaining enough.
        Assert.Equal((gives, each ? gives : "0 27 ", "0 27 "), (After(needed, P0), After(needed, P1), After(needed - 1, P0)));

        string After(int gained, PlayerId whose)
        {
            var game = Start(new Do("P1"));
            Play(game, card, cost);
            Next(game, whose);
            if (gained > 1)
                Changes(game, P0, gained - 1);
            if (gained > 0)
                Changes(game, P0, 1);
            Changes(game, P0, -9);
            Changes(game, P1, 7);
            Begin(game, Step.End, whose);
            return $"{Hand(game)} {Life(game, P1)} {Made(game)}";
        }
    }

    [Fact]
    public void Gwaihir_Greatest_of_the_Eagles_and_its_bird_lift_an_attacking_creature()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Gwaihir, Greatest of the Eagles", "{4}{W}");
        var mine = Mine(game);
        Assert.True(Has(game, it, "Flying"));
        Attack(game, it);
        Assert.False(Has(game, mine, "Flying"));
        game.Emit(new CombatEnded());
        Next(game, P0);
        Attack(game, it, mine);
        Assert.True(Has(game, mine, "Flying"));
        game.Emit(new CombatEnded());
        Changes(game, P0, 3);
        Begin(game, Step.End);
        Next(game, P0);
        Assert.False(Has(game, mine, "Flying"));
        Attack(game, Tokens(game)[0].Id, mine);
        Assert.True(Has(game, mine, "Flying"));
    }

    [Fact]
    public void Resplendent_Angel_grows_and_links_life_until_end_of_turn()
    {
        var game = Start();
        var it = Play(game, "Resplendent Angel", "{1}{W}{W}");
        Assert.Equal("3/3 White Creature Angel Flying", Tell(game, it));
        Pay(game, it, "{3}{W}{W}{W}");
        Fight(game, [it]);
        Assert.Equal(("5/5 White Creature Angel Flying Lifelink", 25, 15), (Tell(game, it), Life(game), Life(game, P1)));
        Next(game, P1);
        Assert.Equal("3/3 White Creature Angel Flying", Tell(game, it));
    }

    [Theory]
    [InlineData(true, 21, 19)]
    [InlineData(false, 20, 20)]
    public void Syndicate_Heavy_extorts_as_you_cast_a_spell(bool pays, int life, int theirs)
    {
        var game = Start(new Do(yes: pays));
        Play(game, "Syndicate Heavy", "{2}{W}{B}");
        Cast(game, "Opt");
        Cast(game, "Opt", P1);
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Indulging_Patrician_flies_and_links_life()
    {
        var game = Start();
        var it = Play(game, "Indulging Patrician", "{1}{W}{B}");
        Fight(game, [it], (Foe(game), it));
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Library)]
    public void Regna_the_Redeemer_fetches_its_partner_Krav(bool yes, Zone zone)
    {
        var game = Start(new Do("P0", yes: yes));
        var krav = Put(game, "Krav, the Unredeemed", zone: Zone.Library);
        var it = Play(game, "Regna, the Redeemer", "{5}{W}");
        Assert.Equal((zone, true), (In(game, krav), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(3, 0, true)]
    [InlineData(2, 0, false)]
    [InlineData(3, 1, false)]
    public void Silversmote_Ghoul_returns_tapped_from_the_graveyard_after_three_life(int gained, int whose, bool returns)
    {
        var game = Start();
        var it = Put(game, "Silversmote Ghoul", zone: Zone.Graveyard);
        var player = new PlayerId(whose);
        Next(game, player);
        Changes(game, P0, gained);
        Changes(game, P0, -5);
        Changes(game, P1, 5);
        Begin(game, Step.End, player);
        Assert.Equal((returns ? Zone.Battlefield : Zone.Graveyard, returns), (In(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Silversmote_Ghoul_is_sacrificed_for_a_card()
    {
        var game = Start();
        var it = Play(game, "Silversmote Ghoul", "{2}{B}");
        Pay(game, it, "{1}{B}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(3, "4/4 Colorless Creature Eldrazi Horror FirstStrike Lifelink Trample")]
    [InlineData(2, "1/1 White Creature Human Knight FirstStrike Lifelink")]
    public void Lone_Rider_becomes_It_That_Rides_as_One_at_any_end_step_after_three_life(int gained, string expected)
    {
        var game = Start();
        var it = Play(game, "Lone Rider // It That Rides as One", "{1}{W}");
        Next(game, P1);
        Changes(game, P0, gained);
        Changes(game, P1, 5);
        Begin(game, Step.End, P1);
        Assert.Equal(expected, Tell(game, it));
        Next(game, P0);
        Fight(game, [it]);
        Assert.Equal(20 + gained + (gained == 3 ? 4 : 1), Life(game));
    }

    [Theory]
    [InlineData(3, 0, true)]
    [InlineData(2, 0, false)]
    [InlineData(3, 1, false)]
    public void Panicked_Bystander_gains_life_for_the_dead_and_turns_into_Cackling_Culprit(int gained, int whose, bool turns)
    {
        var game = Start();
        var it = Play(game, "Panicked Bystander // Cackling Culprit", "{1}{W}");
        Kill(game, Foe(game));
        Assert.Equal(20, Life(game));
        Kill(game, Mine(game));
        Assert.Equal(21, Life(game));
        var player = new PlayerId(whose);
        Next(game, player);
        Changes(game, P0, gained);
        Begin(game, Step.End, player);
        Assert.Equal(turns ? "3/5 Black Creature Human Rogue" : "2/2 White Creature Human Peasant", Tell(game, it));
        Kill(game, Mine(game));
        Assert.Equal(22 + gained, Life(game));
        if (turns)
        {
            Pay(game, it, "{1}{B}");
            Assert.Equal("3/5 Black Creature Human Rogue Deathtouch", Tell(game, it));
            Next(game, P1);
            Assert.False(Has(game, it, "Deathtouch"));
        }
        Kill(game, it);
        Assert.Equal(23 + gained, Life(game));
    }

    [Theory]
    [InlineData(0, 3, true, 1)]
    [InlineData(0, 3, false, 0)]
    [InlineData(0, 2, true, 0)]
    [InlineData(5, 0, true, 0)]
    public void Sygg_River_Cutthroat_may_draw_if_the_opponent_lost_three(int mine, int theirs, bool yes, int hand)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Sygg, River Cutthroat", "{U}{B}");
        Next(game, P1);
        Hit(game, it, P1, theirs - 1);
        Changes(game, P1, theirs > 0 ? -1 : 1);
        Changes(game, P1, 6);
        Changes(game, P0, -mine);
        Begin(game, Step.End, P1);
        Assert.Equal(hand, Hand(game));
    }

    [Theory]
    [InlineData(4, 0, 1)]
    [InlineData(0, 4, 1)]
    [InlineData(3, 3, 0)]
    public void Yshtola_Nights_Blessed_draws_if_one_player_lost_four(int mine, int theirs, int hand)
    {
        var game = Start();
        var it = Play(game, "Y'shtola, Night's Blessed", "{1}{W}{U}{B}");
        Next(game, P1);
        foreach (var (who, life) in new[] { (P0, mine), (P1, theirs) })
            if (life > 0)
            {
                Changes(game, who, -1);
                Changes(game, who, 1 - life);
            }
        Begin(game, Step.End, P1);
        Assert.Equal((hand, true), (Hand(game), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("{3}", "Sorcery", 0, 22, 18)]
    [InlineData("{2}", "Sorcery", 0, 20, 20)]
    [InlineData("{3}", "Creature", 0, 20, 20)]
    [InlineData("{3}", "Instant", 1, 20, 20)]
    public void Yshtola_Nights_Blessed_drains_for_a_noncreature_spell_of_mana_value_3(string cost, string type, int by, int life, int theirs)
    {
        var game = Start();
        Play(game, "Y'shtola, Night's Blessed", "{1}{W}{U}{B}");
        Cast(game, Thing("Spell", cost, type), new PlayerId(by));
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
    }

    // ---- Permanents sacrificed ----------------------------------------------------------------------------------

    static void Gives(Game game, PlayerId who, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Sacrifice(who, id);
        Settle(game);
    }

    [Theory]
    [InlineData(2, 0, true, true)]
    [InlineData(2, 0, false, false)]
    [InlineData(1, 2, true, false)]
    public void Magik_Illyana_Rasputin_may_become_Darkchild_after_two_sacrifices(int mine, int theirs, bool yes, bool turns)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Magik, Illyana Rasputin // Darkchild, Demon Uncaged", "{1}{B}{R}");
        for (var i = 0; i < mine; i++)
            Gives(game, P0, Put(game, "Sol Ring"));
        for (var i = 0; i < theirs; i++)
            Gives(game, P1, Foe(game));
        Begin(game, Step.End);
        Assert.Equal(turns ? "4/4 Black Red Creature Demon Mutant Sorcerer" : "3/3 Black Red Creature Hero Mutant Sorcerer", Looks(game, it));
    }

    [Fact]
    public void Magik_Illyana_Rasputin_lets_you_play_the_top_card_this_turn()
    {
        var game = Start();
        Play(game, "Magik, Illyana Rasputin // Darkchild, Demon Uncaged", "{1}{B}{R}");
        var (second, top) = (Top(game, Bear), Top(game, Bear));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Library,Exile", Zones(game, second, top));
        Begin(game, Step.Main1);
        Assert.False(Castable(game, top, "{1}"));
        CastFrom(game, top, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, top));
        Next(game, P0, Step.Upkeep);
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((Zone.Exile, false), (In(game, second), CanCast(game, second)));
    }

    [Fact]
    public void Darkchild_Demon_Uncaged_exiles_down_to_a_nonland_card_and_pays_life_to_endure()
    {
        var game = Start();
        var it = Play(game, "Magik, Illyana Rasputin // Darkchild, Demon Uncaged", "{1}{B}{R}");
        Gives(game, P0, Mine(game), Mine(game));
        Begin(game, Step.End);
        var (rest, bear, second, first) = (Top(game, Bear), Top(game, Bear), Top(game, "Island"), Top(game, "Swamp"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Library,Exile,Exile,Exile", Zones(game, rest, bear, second, first));
        Begin(game, Step.Main1);
        Assert.True(CanCast(game, bear) && CanCast(game, second) && CanCast(game, first));
        game.Take(new PlayLand(second), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, second));
        Assert.False(Tapped(game, it));
        Pay(game, it);
        Assert.Equal((16, true, true), (Life(game), Tapped(game, it), Has(game, it, "Indestructible")));
        Next(game, P1);
        Assert.Equal((false, false), (Has(game, it, "Indestructible"), CanCast(game, bear)));
    }

    [Theory]
    [InlineData(1, 0, 0, 2)]
    [InlineData(0, 1, 0, 1)]
    [InlineData(1, 0, 1, 1)]
    public void Phoenix_Fleet_Airship_copies_itself_if_you_sacrificed_a_permanent(int mine, int theirs, int whose, int ships)
    {
        var game = Start();
        var it = Play(game, "Phoenix Fleet Airship", "{2}{B}{B}");
        var player = new PlayerId(whose);
        Next(game, player);
        for (var i = 0; i < mine; i++)
            Gives(game, P0, Put(game, "Forest"));
        for (var i = 0; i < theirs; i++)
            Gives(game, P1, Foe(game));
        Begin(game, Step.End, player);
        Assert.Equal((ships, "Black Artifact Vehicle Crew Flying"), (On(game, "Phoenix Fleet Airship"), Tell(game, it)));
        Assert.All(Tokens(game), x => Assert.Equal("Black Artifact Vehicle Crew Flying", Tell(game, x.Id)));
    }

    [Fact]
    public void Phoenix_Fleet_Airship_is_a_creature_as_one_of_eight_or_when_crewed()
    {
        var game = Start();
        var it = Play(game, "Phoenix Fleet Airship", "{2}{B}{B}");
        for (var i = 0; i < 6; i++)
            Put(game, "Phoenix Fleet Airship");
        Put(game, "Phoenix Fleet Airship", P1);
        Assert.Equal("Black Artifact Vehicle", Looks(game, it));
        var crew = Mine(game, 1, 1);
        Pay(game, it, "", "crew");
        Assert.Equal(("4/4 Black Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, crew)));
        Next(game, P0);
        Assert.Equal("Black Artifact Vehicle", Looks(game, it));
        var last = Put(game, "Phoenix Fleet Airship");
        Assert.Equal("4/4 Black Artifact Creature Vehicle", Looks(game, it));
        Move(game, last, Zone.Graveyard);
        Assert.Equal("Black Artifact Vehicle", Looks(game, it));
    }

    [Theory]
    [InlineData("Food", true, 1)]
    [InlineData("Food", false, 0)]
    [InlineData("other", true, 0)]
    public void Elanor_Gardner_brings_food_and_finds_a_basic_land_after_it_is_eaten(string what, bool yes, int lands)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Elanor Gardner", "{3}{G}");
        var food = Assert.Single(Tokens(game)).Id;
        Assert.Equal("Colorless Artifact Food", Looks(game, food));
        if (what == "Food")
            Pay(game, food, "{2}{T}");
        else
            Gives(game, P0, Put(game, "Sol Ring"));
        var library = Library(game);
        Begin(game, Step.End);
        Assert.Equal((lands, library - lands), (On(game, "Forest"), Library(game)));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Forest"), x => Assert.True(x.Tapped));
    }

    // ---- Counters on what left ----------------------------------------------------------------------------------

    [Theory]
    [InlineData("mine", 1, 1)]
    [InlineData("mine", 0, 0)]
    [InlineData("theirs", 1, 0)]
    [InlineData("itself", 1, 0)]
    [InlineData("artifact", 1, 1)]
    public void Angelic_Sleuth_investigates_for_another_permanent_that_left_with_counters(string what, int counters, int clues)
    {
        var game = Start();
        var it = Play(game, "Angelic Sleuth", "{2}{W}");
        Assert.True(Has(game, it, "Flying"));
        var leaves = what switch { "mine" => Mine(game), "theirs" => Foe(game), "artifact" => Put(game, "Sol Ring"), _ => it };
        if (counters > 0)
            Count(game, leaves, what == "artifact" ? "charge" : "+1/+1", 2);
        Move(game, leaves, what == "mine" ? Zone.Hand : Zone.Graveyard);
        Assert.Equal(clues == 0 ? "" : "Colorless Artifact Clue", Made(game));
    }

    [Theory]
    [InlineData("Sol Ring", "3/3 Colorless Artifact Creature Robot")]
    [InlineData("Ornithopter", "3/5 Colorless Artifact Creature Thopter")]
    public void Donatello_Mutant_Mechanic_builds_a_robot_of_an_artifact(string card, string becomes)
    {
        var game = Start(new Do(card));
        var it = Play(game, "Donatello, Mutant Mechanic", "{3}{U}");
        var target = Put(game, card);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal(becomes, Looks(game, target));
        Next(game, P1);
        Assert.Equal(becomes, Looks(game, target));
    }

    [Theory]
    [InlineData("Sol Ring", 0, Zone.Graveyard, 3)]
    [InlineData("Sol Ring", 0, Zone.Hand, 0)]
    [InlineData("Sol Ring", 1, Zone.Graveyard, 0)]
    [InlineData("Test Bear", 0, Zone.Graveyard, 0)]
    public void Donatello_Mutant_Mechanic_moves_the_counters_of_a_lost_artifact(string card, int whose, Zone to, int counters)
    {
        var game = Start(new Do("Heir"));
        Play(game, "Donatello, Mutant Mechanic", "{3}{U}");
        var heir = Mine(game, name: "Heir");
        var lost = card == "Test Bear" ? Put(game, Bear, P0) : Put(game, card, new PlayerId(whose));
        Count(game, lost, "+1/+1", 3);
        Count(game, lost, "charge", 1);
        Move(game, lost, to);
        Assert.Equal((counters, counters > 0 ? 1 : 0), (Counters(game, heir), Counters(game, heir, "charge")));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    public void Resourceful_Defense_keeps_the_counters_of_what_leaves(int whose, int kept)
    {
        var game = Start(new Do("Foe|Heir"));
        Play(game, "Resourceful Defense", "{2}{W}");
        var heir = Put(game, Thing("Heir", "{2}", "Artifact"), P0);
        var lost = Put(game, "Oath of Chandra", new PlayerId(whose));
        Count(game, lost, "charge", 2);
        Count(game, lost, "+1/+1", 2);
        Move(game, lost, Zone.Hand);
        Assert.Equal((kept, kept), (Counters(game, heir, "charge"), Counters(game, heir)));
    }

    [Fact]
    public void Resourceful_Defense_moves_any_number_of_counters()
    {
        var game = Start(new Do("From|To", number: 2));
        var it = Play(game, "Resourceful Defense", "{2}{W}");
        var (from, to) = (Mine(game, name: "From"), Mine(game, name: "To"));
        Count(game, from, "+1/+1", 3);
        Pay(game, it, "{4}{W}");
        Assert.Equal((1, 2), (Counters(game, from), Counters(game, to)));
    }

    [Theory]
    [InlineData("mine", 3, 1)]
    [InlineData("mine", 0, 0)]
    [InlineData("theirs", 1, 0)]
    [InlineData("itself", 1, 0)]
    [InlineData("together", 1, 1)]
    public void Nikara_Lair_Scavenger_draws_for_another_creature_that_left_with_counters(string what, int counters, int drawn)
    {
        var game = Start();
        var it = Play(game, "Nikara, Lair Scavenger", "{2}{B}");
        var leaves = what switch { "theirs" => Foe(game), "itself" => it, _ => Mine(game) };
        if (counters > 0)
            Count(game, leaves, "-1/-1", 1);
        if (what == "together")
            Kill(game, it, leaves);
        else
            Move(game, leaves, Zone.Exile);
        Assert.Equal((drawn, 20 - drawn), (Hand(game), Life(game)));
    }

    [Fact]
    public void Nikara_Lair_Scavenger_has_menace_and_fetches_Yannik()
    {
        var game = Start(new Do("P0"));
        var yannik = Put(game, "Yannik, Scavenging Sentinel", zone: Zone.Library);
        var it = Play(game, "Nikara, Lair Scavenger", "{2}{B}");
        Assert.Equal((Zone.Hand, true), (In(game, yannik), Has(game, it, "Menace")));
    }

    // ---- Counters on the permanent itself -----------------------------------------------------------------------

    static (bool, PlayerId?) Result(Game game) => (game.State.Over, game.State.Winner);

    [Fact]
    public void Simic_Ascendancy_grows_with_your_creatures()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Simic Ascendancy", "{G}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{1}{G}{U}");
        Assert.Equal((1, 0, 1), (Counters(game, mine), Counters(game, foe), Counters(game, it, "growth")));
        Count(game, mine, "+1/+1", 3);
        Assert.Equal(4, Counters(game, it, "growth"));
        Count(game, foe, "+1/+1", 3);
        Count(game, mine, "charge", 2);
        Assert.Equal(4, Counters(game, it, "growth"));
    }

    [Theory]
    [InlineData("Simic Ascendancy", "{G}{U}", "growth", 20, "", true)]
    [InlineData("Simic Ascendancy", "{G}{U}", "growth", 19, "", false)]
    [InlineData("Simic Ascendancy", "{G}{U}", "growth", 20, "gone", true)]
    [InlineData("Simic Ascendancy", "{G}{U}", "growth", 20, "one less", false)]
    [InlineData("Helix Pinnacle", "{G}", "tower", 100, "", true)]
    [InlineData("Helix Pinnacle", "{G}", "tower", 99, "", false)]
    [InlineData("Helix Pinnacle", "{G}", "tower", 100, "gone", true)]
    [InlineData("Helix Pinnacle", "{G}", "tower", 100, "one less", false)]
    public void It_wins_the_game_with_enough_counters_in_your_upkeep(string card, string cost, string kind, int counters, string inResponse, bool wins)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Count(game, it, kind, counters);
        Next(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        Next(game, P0, Step.Cleanup);
        Open(game, Step.Upkeep);
        if (inResponse == "gone")
            game.MoveToZone(it, Zone.Graveyard);
        if (inResponse == "one less")
            game.Emit(new CountersChanged(it, kind, -1));
        Settle(game);
        Assert.Equal((wins, wins ? P0 : null), Result(game));
    }

    [Fact]
    public void Helix_Pinnacle_is_built_for_x_and_cant_be_targeted()
    {
        var game = Start();
        var it = Play(game, "Helix Pinnacle", "{G}");
        Pay(game, it, "{5}", x: true);
        Assert.Equal((5, false), (Counters(game, it, "tower"), CanCast(game, Put(game, "Disenchant", P1, Zone.Hand), P1)));
    }

    [Fact]
    public void Faithbound_Judge_gathers_three_judgment_counters_and_then_attacks()
    {
        var game = Start();
        var it = Play(game, "Faithbound Judge // Sinner's Judgment", "{1}{W}{W}");
        Assert.Equal("4/4 White Creature Soldier Spirit", Looks(game, it));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance") && Has(game, it, "Defender"));
        for (var turn = 1; turn <= 4; turn++)
        {
            Next(game, P1, Step.Upkeep);
            Next(game, P0, Step.Upkeep);
            Assert.Equal(Math.Min(turn, 3), Counters(game, it, "judgment"));
            Fight(game, [it]);
            Assert.Equal(turn < 3 ? 20 : 20 - 4 * (turn - 2), Life(game, P1));
        }
    }

    [Fact]
    public void Sinners_Judgment_condemns_a_player_after_three_upkeeps()
    {
        var game = Start(new Do("P1"));
        var it = Otherwise(game, Put(game, "Faithbound Judge // Sinner's Judgment", zone: Zone.Graveyard), DisturbWay, "{5}{W}{W}");
        Assert.Equal(("White Enchantment Aura Curse", P1), (Looks(game, it), game.State.Object(it).AttachedToPlayer));
        for (var turn = 1; turn <= 3; turn++)
        {
            Next(game, P1, Step.Upkeep);
            Assert.False(game.State.Over);
            Next(game, P0, Step.Upkeep);
            Assert.Equal(turn == 3, game.P1().Lost);
        }
    }

    [Fact]
    public void Sinners_Judgment_is_exiled_instead_of_dying()
    {
        var game = Start(new Do("P1"));
        var it = Otherwise(game, Put(game, "Faithbound Judge // Sinner's Judgment", zone: Zone.Graveyard), DisturbWay, "{5}{W}{W}");
        Kill(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(2, false, false)]
    [InlineData(1, true, false)]
    public void Budoka_Pupil_gathers_ki_and_may_flip_into_Ichiga(int spells, bool yes, bool flips)
    {
        var game = Start(new Do("Mine|P1", no: yes ? null : "flip"));
        var it = Play(game, "Budoka Pupil // Ichiga, Who Topples Oaks", "{1}{G}{G}");
        Cast(game, Bear);
        Assert.Equal(0, Counters(game, it, "ki"));
        Cast(game, Creature("Ghost", type: "Spirit"));
        if (spells > 1)
            Cast(game, "Glacial Ray");
        Assert.Equal(spells, Counters(game, it, "ki"));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(flips ? "4/3 Green Creature Spirit Trample" : "2/2 Green Creature Human Monk", Tell(game, it));
        if (!flips)
            return;
        var mine = Mine(game);
        Pay(game, it);
        Assert.Equal((1, "4/4"), (Counters(game, it, "ki"), PT(game, mine)));
        Pay(game, it);
        Assert.Equal((0, "6/6", false), (Counters(game, it, "ki"), PT(game, mine), Offered(game, it)));
        Next(game, P0);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Ichorplate_Golem_oils_what_comes_with_oil_and_strengthens_it()
    {
        var game = Start();
        var it = Play(game, "Ichorplate Golem", "{3}");
        var engraver = Cast(game, "Axiom Engraver");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal((3, 0, "2/2", "2/3"), (Counters(game, engraver, "oil"), Counters(game, mine, "oil"), PT(game, mine), PT(game, it)));
        Count(game, mine, "oil", 2);
        Count(game, foe, "oil", 2);
        Count(game, it, "oil", 1);
        Assert.Equal(("3/3", "2/2", "3/4"), (PT(game, mine), PT(game, foe), PT(game, it)));
    }

    /// <summary>Taps a permanent for mana by hand and says what came of it.</summary>
    static string Taps(Game game, ObjectId id, Color? color = null)
    {
        game.TapsForManaByHand = [P0];
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == id && (color is null || x.Color == color)), P0);
        Settle(game);
        game.TapsForManaByHand = [];
        return InPool(game);
    }

    static string InPool(Game game, PlayerId? of = null) => string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], game.State.Player(of ?? P0).Pool.Of(x))));

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Foreboding_Statue_turns_into_Forsaken_Thresher_with_three_omen_counters(int taps, bool turns)
    {
        var game = Start();
        var it = Play(game, "Foreboding Statue // Forsaken Thresher", "{3}");
        for (var i = 1; i <= taps; i++)
        {
            Next(game, P0);
            game.Emit(new Untapped(it));
            Assert.Equal("BGRUW", TapsFor(game, it));
            Assert.Equal("R", Taps(game, it, Color.Red));
            Assert.Equal(i, Counters(game, it, "omen"));
        }
        Begin(game, Step.End);
        Assert.Equal((turns ? "5/5 Colorless Artifact Creature Construct" : "1/2 Colorless Artifact Creature Construct", !turns), (Looks(game, it), Tapped(game, it)));
        Next(game, P1);
        Pool(game, "");
        Begin(game, Step.Main1, P1);
        Assert.Equal(0, game.P0().Pool.Total);
        Next(game, P0, Step.Upkeep);
        Pool(game, "");
        Begin(game, Step.Main1);
        Assert.Equal(turns ? 1 : 0, game.P0().Pool.Total);
    }

    [Fact]
    public void Airbender_Ascension_airbends_a_creature_its_owner_may_cast_for_two()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Airbender Ascension", "{1}{W}");
        Assert.Equal(Zone.Exile, In(game, foe));
        Next(game, P1);
        Assert.False(Castable(game, foe, "{1}", P1));
        CastFrom(game, foe, "{2}", P1);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Airbender_Ascension_flickers_a_creature_with_four_quest_counters(int entered, bool flickers)
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Airbender Ascension", "{1}{W}");
        Foe(game);
        Mine(game);
        for (var i = 1; i < entered; i++)
            Put(game, Bear, P0);
        Settle(game);
        Assert.Equal(entered, Counters(game, it, "quest"));
        var mine = game.State.Battlefield.First(x => x.Card.Name == "Mine").Id;
        Count(game, mine, "+1/+1", 1);
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, flickers ? 0 : 1, flickers ? 5 : 3), (In(game, mine), Counters(game, mine), Counters(game, it, "quest")));
        Assert.Equal(1, On(game, "Foe", P1));
    }

    [Fact]
    public void Airbender_Ascension_returns_the_creature_to_its_owner()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Airbender Ascension", "{1}{W}");
        Count(game, it, "quest", 4);
        var foe = Foe(game);
        Wear(game, "Mind Control", foe);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Fact]
    public void Rikala_Homarid_King_rides_the_tide()
    {
        var game = Start();
        var it = Play(game, "Rikala, Homarid King", "{1}{G}{U}");
        var (mine, foe, island, forest) = (Mine(game), Foe(game), Put(game, "Island"), Put(game, "Forest"));
        foreach (var tide in new[] { 1, 2, 3, 0, 1 })
        {
            Next(game, P1, Step.Upkeep);
            Next(game, P0, Step.Upkeep);
            Assert.Equal((tide, $"{tide}/4", $"{2 + tide}/2", "2/2"), (Counters(game, it, "tide"), PT(game, it), PT(game, mine), PT(game, foe)));
            game.Emit(new Untapped(island));
            game.Emit(new Untapped(forest));
            Assert.Equal((tide == 3 ? "UU" : "U", "G"), (Taps(game, island), Taps(game, forest)));
        }
    }

    [Fact]
    public void Serrated_Arrows_shoots_three_arrows_and_is_sacrificed()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Serrated Arrows", "{4}");
        var foe = Foe(game, 5, 5);
        for (var left = 2; left >= 0; left--)
        {
            Assert.Equal((left + 1, Zone.Battlefield), (Counters(game, it, "arrowhead"), In(game, it)));
            Pay(game, it, "{T}");
            Assert.Equal((left, 3 - left, $"{2 + left}/{2 + left}"), (Counters(game, it, "arrowhead"), Counters(game, foe, "-1/-1"), PT(game, foe)));
            game.Emit(new Untapped(it));
            Next(game, P1, Step.Upkeep);
            Assert.Equal(Zone.Battlefield, In(game, it));
            Next(game, P0, Step.Upkeep);
        }
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Mana_Bloom_gives_a_mana_a_turn_and_returns_when_it_is_spent()
    {
        var game = Start();
        var it = Put(game, "Mana Bloom", zone: Zone.Hand);
        Assert.False(Castable(game, it, "{2}"));
        CastFrom(game, it, "{2}{G}");
        for (var left = 2; left > 0; left--)
        {
            Assert.Equal((Zone.Battlefield, left), (In(game, it), Counters(game, it, "charge")));
            Assert.True(Offered(game, it));
            game.Take(Abilities(game, it)[0], P0);
            Settle(game);
            Assert.Equal((left - 1, 1, false), (Counters(game, it, "charge"), game.P0().Pool.Total, Offered(game, it)));
            Next(game, P1, Step.Upkeep);
            Assert.Equal(Zone.Battlefield, In(game, it));
            Next(game, P0, Step.Upkeep);
        }
        Assert.Equal(Zone.Hand, In(game, it));
    }

    // ---- Counters on what died ----------------------------------------------------------------------------------

    [Theory]
    [InlineData("Chronozoa", "{3}{U}", "3/3 Blue Creature Illusion Flying Vanishing, 3/3 Blue Creature Illusion Flying Vanishing")]
    [InlineData("Deadly Grub", "{2}{B}", "6/1 Green Creature Insect Shroud")]
    [InlineData("Lost Auramancers", "{2}{W}{W}", "Found")]
    public void What_vanishes_without_time_counters_leaves_something_behind(string card, string cost, string left)
    {
        var game = Start(new Do("Found"));
        var found = Put(game, Thing("Found", "{7}", "Enchantment"), P0, Zone.Library);
        var it = Play(game, card, cost);
        for (var time = 3; time > 0; time--)
        {
            Assert.Equal((time, Zone.Battlefield), (Counters(game, it, "time"), In(game, it)));
            Next(game, P1, Step.Upkeep);
            Next(game, P0, Step.Upkeep);
        }
        Assert.Equal((Zone.Graveyard, left == "Found" ? "" : left, left == "Found" ? Zone.Battlefield : Zone.Library), (In(game, it), Made(game), In(game, found)));
        if (card == "Chronozoa")
            Assert.All(Tokens(game), x => Assert.Equal(3, x.CountersOf("time")));

        // With a time counter still on it nothing comes; with none it does however it died.
        game = Start();
        found = Put(game, Thing("Found", "{7}", "Enchantment"), P0, Zone.Library);
        Kill(game, Play(game, card, cost));
        Assert.Equal(("", Zone.Library), (Made(game), In(game, found)));
        Kill(game, Put(game, card));
        Assert.Equal(("", Zone.Library), (Made(game), In(game, found)));
    }

    [Fact]
    public void Leaders_Talent_grows_an_attacker_then_gains_life_and_then_grows_all()
    {
        var game = Start(new Do("Home|Mine"));
        var it = Play(game, "Leader's Talent", "{1}{W}");
        var (home, mine) = (Mine(game, name: "Home"), Mine(game));
        Attack(game, mine);
        Assert.Equal((0, 1), (Counters(game, home), Counters(game, mine)));
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Move(game, mine, Zone.Hand);
        Assert.Equal(20, Life(game));
        Pay(game, it, "{2}{W}", "level 2");
        Cast(game, "Opt");
        Move(game, home, Zone.Hand);
        Assert.Equal(20, Life(game));
        var (one, two, foe) = (Mine(game), Mine(game), Foe(game));
        Count(game, one, "charge", 3);
        Count(game, foe, "charge", 3);
        Move(game, one, Zone.Hand);
        Move(game, foe, Zone.Hand);
        Assert.Equal((22, 0), (Life(game), Counters(game, two)));
        Pay(game, it, "{3}{W}", "level 3");
        foe = Foe(game);
        one = Mine(game);
        Cast(game, "Opt");
        Cast(game, "Opt", P1);
        Assert.Equal((1, 1, 0), (Counters(game, one), Counters(game, two), Counters(game, foe)));
    }

    [Theory]
    [InlineData("+1/+1", 0, 4)]
    [InlineData("charge", 0, 3)]
    [InlineData("+1/+1", 1, 3)]
    public void Grakmaw_Skyclave_Ravager_grows_with_the_dead_and_leaves_a_hydra_as_big(string kind, int whose, int counters)
    {
        var game = Start();
        var it = Play(game, "Grakmaw, Skyclave Ravager", "{1}{B}{G}");
        Assert.Equal("3/3 Black Green Creature Horror Hydra", Looks(game, it));
        var dying = whose == 0 ? Mine(game) : Foe(game);
        Count(game, dying, kind, 2);
        Kill(game, dying);
        Assert.Equal(counters, Counters(game, it));
        Kill(game, it);
        Assert.Equal($"{counters}/{counters} Black Green Creature Hydra", Made(game));
    }

    [Theory]
    [InlineData("{1}{R}{R}", "4/3", Zone.Hand)]
    [InlineData("{3}{R}{R}", "5/4", Zone.Battlefield)]
    public void Shatterskull_Charger_goes_back_to_the_hand_without_a_counter(string mana, string size, Zone zone)
    {
        var game = Start();
        var it = Put(game, "Shatterskull Charger", zone: Zone.Hand);
        Assert.False(Castable(game, it, "{R}{R}"));
        CastFrom(game, it, mana);
        Assert.Equal((size, true, true), (PT(game, it), Has(game, it, "Trample"), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData("+1/+1", 1)]
    [InlineData("charge", 0)]
    [InlineData("", 0)]
    public void Promising_Duskmage_draws_if_it_died_with_a_counter(string kind, int hand)
    {
        var game = Start();
        var it = Play(game, "Promising Duskmage", "{2}{B}");
        if (kind != "")
            Count(game, it, kind, 1);
        Kill(game, it);
        Assert.Equal(hand, Hand(game));
    }

    [Theory]
    [InlineData("-1/-1", true)]
    [InlineData("+1/+1", false)]
    public void Retched_Wretch_comes_back_once_to_its_owner_without_abilities(string kind, bool returns)
    {
        var game = Start();
        var it = Play(game, "Retched Wretch", "{2}{B}");
        Wear(game, "Mind Control", it, P1);
        Count(game, it, kind, 1);
        Kill(game, it);
        Assert.Equal(returns ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (!returns)
            return;
        Assert.Equal((P0, "4/2"), (game.State.Object(it).Controller, PT(game, it)));
        Next(game, P1);
        Count(game, it, kind, 1);
        Kill(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Adaptive_Training_Post_charges_and_copies_the_next_spell()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Adaptive Training Post", "{2}{U}");
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal(0, Counters(game, it, "charge"));
        for (var i = 1; i <= 4; i++)
        {
            Assert.Equal(i > 3, Offered(game, it));
            Cast(game, "Opt");
            Assert.Equal(Math.Min(i, 3), Counters(game, it, "charge"));
        }
        Pay(game, it);
        Assert.Equal(0, Counters(game, it, "charge"));
        Cast(game, Bear);
        Cast(game, "Shock");
        Assert.Equal(16, Life(game, P1));
        Cast(game, "Shock");
        Assert.Equal(14, Life(game, P1));
    }

    // ---- The monarch, the initiative and the city's blessing ----------------------------------------------------

    static void Crown(Game game, PlayerId who)
    {
        game.Emit(new BecameMonarch(who));
        Settle(game);
    }

    [Fact]
    public void Queen_Marchesa_sends_an_assassin_while_the_opponent_is_the_monarch()
    {
        var game = Start();
        var it = Play(game, "Queen Marchesa", "{1}{R}{W}{B}");
        Assert.Equal((P0, true, true), (game.State.Monarch, Has(game, it, "Deathtouch"), Has(game, it, "Haste")));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("", Made(game));
        Crown(game, P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal("", Made(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("1/1 Black Creature Assassin Deathtouch Haste", Made(game));
        // The crown won back in response: the ability does nothing.
        Next(game, P0, Step.Cleanup);
        Open(game, Step.Upkeep);
        game.Emit(new BecameMonarch(P0));
        Settle(game);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(0, "Hand,Graveyard,Graveyard")]
    [InlineData(1, "Graveyard,Graveyard,Graveyard")]
    public void Grave_Venerations_returns_a_creature_card_while_you_are_the_monarch(int monarch, string zones)
    {
        var game = Start(new Do("Theirs|Thing|Dead"));
        Play(game, "Grave Venerations", "{3}{B}");
        Assert.Equal(P0, game.State.Monarch);
        Crown(game, new PlayerId(monarch));
        var (dead, thing, theirs) = (Put(game, Creature("Dead"), P0, Zone.Graveyard), Put(game, Thing("Thing", "{2}", "Artifact"), P0, Zone.Graveyard), Put(game, Creature("Theirs"), P1, Zone.Graveyard));
        Begin(game, Step.End);
        Assert.Equal(zones, Zones(game, dead, thing, theirs));
        Kill(game, Foe(game));
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Kill(game, Mine(game));
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, 14)]
    [InlineData(1, 20)]
    public void Keeper_of_Keys_makes_your_creatures_unblockable_while_you_are_the_monarch(int monarch, int life)
    {
        var game = Start();
        var it = Play(game, "Keeper of Keys", "{3}{U}{U}");
        Assert.Equal(P0, game.State.Monarch);
        Crown(game, new PlayerId(monarch));
        Next(game, P0, Step.Upkeep);
        // One that comes only now can't be blocked either.
        var late = Mine(game);
        var (one, two) = (Foe(game, 1, 9), Foe(game, 1, 9));
        Fight(game, [it, late], (one, it), (two, late));
        Assert.Equal(life, Life(game, P1));
        Next(game, P0);
        game.Emit(new Untapped(late));
        Fight(game, [late], (two, late));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Feywild Caretaker", "{4}{U}", "1/1 Blue Creature Dragon Faerie Flying", 0)]
    [InlineData("Passageway Seer", "{3}{B}", "", 1)]
    public void It_takes_the_initiative_and_profits_while_you_have_it(string card, string cost, string made, int counters)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Assert.Equal((P0, 1), (game.State.Initiative, game.P0().DungeonRoom));
        Begin(game, Step.End);
        Assert.Equal((made, counters), (Made(game), Counters(game, it)));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Next(game, P0);
        game.Emit(new TookInitiative(P1));
        Settle(game);
        Begin(game, Step.End);
        Assert.Equal((made, counters), (Made(game), Counters(game, it)));
        Assert.Equal(card == "Passageway Seer", Has(game, it, "Lifelink"));
    }

    [Fact]
    public void Skyline_Despot_breeds_dragons_while_you_are_the_monarch()
    {
        var game = Start();
        var it = Play(game, "Skyline Despot", "{5}{R}{R}");
        Assert.Equal((P0, true), (game.State.Monarch, Has(game, it, "Flying")));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("", Made(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("5/5 Red Creature Dragon Flying", Made(game));
        Crown(game, P1);
        Next(game, P0, Step.Upkeep);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(0, 21, 19)]
    [InlineData(1, 20, 20)]
    public void Garrulous_Sycophant_drains_while_you_are_the_monarch(int monarch, int life, int theirs)
    {
        var game = Start();
        Play(game, "Garrulous Sycophant", "{2}{B}");
        Begin(game, Step.End);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Crown(game, new PlayerId(monarch));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(9, 1)]
    [InlineData(8, 0)]
    public void Deadeye_Brawler_draws_with_the_citys_blessing(int lands, int hand)
    {
        var game = Start();
        for (var i = 0; i < lands; i++)
            game.Emit(new Tapped(Put(game, "Island")));
        Put(game, "Island", P1);
        var it = Play(game, "Deadeye Brawler", "{2}{U}{B}");
        Assert.Equal((hand == 1, true), (game.P0().CitysBlessing, Has(game, it, "Deathtouch")));
        // The blessing stays when the permanents don't.
        Kill(game, [.. game.State.Battlefield.Where(x => x.Card.Name == "Island" && x.Controller == P0).Select(x => x.Id)]);
        Fight(game, [it]);
        Assert.Equal((18, hand), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(9, 0, 1)]
    [InlineData(9, 1, 0)]
    [InlineData(7, 0, 0)]
    public void Mausoleum_Harpy_feeds_on_your_dead_with_the_citys_blessing(int lands, int whose, int counters)
    {
        var game = Start();
        for (var i = 0; i < lands; i++)
            game.Emit(new Tapped(Put(game, "Swamp")));
        var it = Play(game, "Mausoleum Harpy", "{4}{B}");
        Kill(game, whose == 0 ? Mine(game) : Foe(game));
        Assert.Equal((counters, true), (Counters(game, it), Has(game, it, "Flying")));
    }

    // ---- If the creature or card is what it says ----------------------------------------------------------------

    [Theory]
    [InlineData("Air Elemental", 2, false)]
    [InlineData("Llanowar Elves", 0, true)]
    public void Earthbind_grounds_only_what_flies_as_it_enters(string card, int damage, bool flies)
    {
        var game = Start(new Do(card));
        var foe = Put(game, card, P1);
        var it = Play(game, "Earthbind", "{R}");
        Assert.Equal((foe, damage), (game.State.Object(it).AttachedTo, game.State.Object(foe).Damage));
        Count(game, foe, "Flying", card == "Air Elemental" ? 0 : 1);
        Assert.Equal(flies, Has(game, foe, "Flying"));
        Next(game, P1);
        Assert.Equal(flies, Has(game, foe, "Flying"));
        Kill(game, it);
        Assert.True(Has(game, foe, "Flying"));
    }

    [Theory]
    [InlineData("Blightbelly Rat", true)]
    [InlineData("Llanowar Elves", false)]
    public void Mazes_Mantle_hides_a_toxic_creature_for_the_turn(string card, bool hexproof)
    {
        var game = Start(new Do(card));
        Next(game, P1);
        var mine = Put(game, card);
        game.Emit(new Tapped(mine));
        var (power, toughness) = (Now(game, mine).Power, Now(game, mine).Toughness);
        Cast(game, "Maze's Mantle");
        Assert.Equal((hexproof, $"{power + 2}/{toughness + 2}"), (Has(game, mine, "Hexproof"), PT(game, mine)));
        Assert.Equal(!hexproof, CanCast(game, Put(game, "Murder", P1, Zone.Hand), P1));
        Next(game, P0);
        Assert.Equal((false, $"{power + 2}/{toughness + 2}"), (Has(game, mine, "Hexproof"), PT(game, mine)));
        Assert.False(Castable(game, Put(game, "Maze's Mantle", zone: Zone.Hand), "{G}{G}"));
    }

    [Theory]
    [InlineData("{B}{G}", "2/2")]
    [InlineData("{3}{B}{G}", "5/5")]
    public void Moss_Pit_Skeleton_comes_bigger_when_kicked(string mana, string size)
    {
        var game = Start();
        var it = Put(game, "Moss-Pit Skeleton", zone: Zone.Hand);
        Assert.False(Castable(game, it, "{1}{G}"));
        CastFrom(game, it, mana);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData(0, "+1/+1", true, true)]
    [InlineData(0, "+1/+1", false, false)]
    [InlineData(1, "+1/+1", true, false)]
    [InlineData(0, "charge", true, false)]
    public void Moss_Pit_Skeleton_climbs_from_the_graveyard_onto_the_library(int whose, string kind, bool yes, bool climbs)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Moss-Pit Skeleton", zone: Zone.Graveyard);
        Count(game, whose == 0 ? Mine(game) : Foe(game), kind, 2);
        Assert.Equal((climbs ? Zone.Library : Zone.Graveyard, climbs), (In(game, it), game.P0().Library[0] == it));
    }

    [Theory]
    [InlineData("their card", true, 6)]
    [InlineData("their card", false, 7)]
    [InlineData("their spell", true, 6)]
    [InlineData("their token", true, 7)]
    [InlineData("my card", true, 7)]
    public void Nihilith_nears_as_cards_fall_into_the_opponents_graveyard(string what, bool yes, int time)
    {
        var game = Start(new Do(yes: yes), new Do("P0"));
        var token = Put(game, Bear with { IsToken = true }, P1);
        var it = Otherwise(game, Put(game, "Nihilith", zone: Zone.Hand), SuspendWay, "{1}{B}");
        Assert.Equal((Zone.Exile, 7), (In(game, it), Counters(game, it, "time")));
        if (what == "their spell")
            Cast(game, "Shock", P1);
        else
            Move(game, what switch { "their token" => token, "my card" => Hold(game), _ => Hold(game, P1) }, Zone.Graveyard);
        Assert.Equal(time, Counters(game, it, "time"));
    }

    [Fact]
    public void Nihilith_comes_hasty_when_its_time_is_up()
    {
        var game = Start();
        var it = Otherwise(game, Put(game, "Nihilith", zone: Zone.Hand), SuspendWay, "{1}{B}");
        for (var i = 0; i < 6; i++)
            Move(game, Hold(game, P1), Zone.Graveyard);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "time"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, "4/4", true, true), (In(game, it), PT(game, it), Has(game, it, "Haste"), Has(game, it, "Fear")));
        var (green, black) = (Foe(game), Put(game, "Vampire Nighthawk", P1));
        Fight(game, [it], (green, it));
        Assert.Equal(16, Life(game, P1));
        game.Emit(new Untapped(it));
        // The black one blocks, and its lifelink gives back 2.
        Fight(game, [it], (black, it));
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Graveyard, In(game, black));
    }

    [Theory]
    [InlineData(1, true, 3)]
    [InlineData(1, false, 2)]
    [InlineData(0, true, 2)]
    public void Pardic_Dragon_is_held_back_by_an_opponent_who_casts_a_spell(int caster, bool theyDo, int time)
    {
        var game = Start(new Do(yes: !theyDo), new Do(yes: theyDo));
        var it = Otherwise(game, Put(game, "Pardic Dragon", zone: Zone.Hand), SuspendWay, "{R}{R}");
        Assert.Equal((Zone.Exile, 2), (In(game, it), Counters(game, it, "time")));
        Cast(game, "Opt", new PlayerId(caster));
        Assert.Equal(time, Counters(game, it, "time"));
    }

    [Fact]
    public void Pardic_Dragon_flies_and_breathes_fire()
    {
        var game = Start();
        var it = Play(game, "Pardic Dragon", "{4}{R}{R}");
        Pay(game, it, "{R}");
        Assert.Equal("5/4 Red Creature Dragon Flying Suspend", Tell(game, it));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, it));
        Cast(game, "Opt", P1);
        Assert.Equal(0, Counters(game, it, "time"));
    }

    [Theory]
    [InlineData(false, 3, "Battlefield,Battlefield")]
    [InlineData(true, 0, "Hand,Battlefield")]
    public void Stalking_Yeti_trades_blows_with_a_creature_if_it_is_still_there(bool gone, int damage, string zones)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 1, 5));
        var it = Play(game, "Stalking Yeti", "{2}{R}{R}", settle: false);
        ResolveTop(game);
        if (gone)
            game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((damage, gone ? 0 : 1, 0, zones), (game.State.Object(foe).Damage, game.State.Object(it).Damage, game.State.Object(mine).Damage, Zones(game, it, foe)));
    }

    [Fact]
    public void Stalking_Yeti_returns_to_the_hand_for_snow_mana()
    {
        var game = Start();
        var it = Play(game, "Stalking Yeti", "{2}{R}{R}");
        Put(game, "Mountain");
        Assert.False(Offered(game, it, "{4}"));
        Put(game, "Snow-Covered Mountain");
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{2}"));
        Begin(game, Step.Main1);
        Assert.True(Offered(game, it, "{2}"));
        game.Take(Abilities(game, it)[0], P0);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData(true, "Graveyard,Battlefield", 3)]
    [InlineData(false, "Battlefield,Battlefield", 0)]
    public void Temur_War_Shaman_manifests_and_lets_what_turns_up_fight(bool yes, string zones, int damage)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var hidden = Top(game, Creature("Hidden", 5, 5, cost: "{2}{G}"));
        var (_, foe) = (Mine(game), Foe(game, 3, 3));
        var it = Play(game, "Temur War Shaman", "{4}{G}{G}");
        Assert.Equal((Zone.Battlefield, true, "2/2 Colorless Creature", "4/5"), (In(game, hidden), game.State.Object(hidden).FaceDown, Looks(game, hidden), PT(game, it)));
        TurnUp(game, hidden, "{2}{G}");
        Assert.Equal((zones, damage), (Zones(game, foe, hidden), game.State.Object(hidden).Damage));
    }

    [Fact]
    public void Salt_Road_Ambushers_reward_another_creature_turned_up()
    {
        var game = Start();
        var it = Play(game, "Salt Road Ambushers", "{3}{G}");
        var other = Otherwise(game, Put(game, "Salt Road Ambushers", zone: Zone.Hand), FaceDownWay, "{3}");
        TurnUp(game, other, "{3}{G}{G}");
        // Its megamorph gives one counter, the first Ambushers two; its own ability is for another's turning up.
        Assert.Equal((3, 0), (Counters(game, other), Counters(game, it)));
        var theirs = Put(game, "Salt Road Ambushers", P1);
        game.Emit(new TurnedFace(theirs, true));
        game.Emit(new TurnedFace(theirs, false));
        Settle(game);
        Assert.Equal(0, Counters(game, theirs));
    }

    [Theory]
    [InlineData("Creature", "Creature", 0, 1)]
    [InlineData("Creature", "Sorcery", 0, 0)]
    [InlineData("Creature", "Creature", 1, 0)]
    [InlineData("Land", "Land", 0, 1)]
    [InlineData("Land", "Creature", 0, 0)]
    public void Cemetery_Protector_makes_a_human_for_a_card_of_the_exiled_cards_type(string exiled, string played, int by, int humans)
    {
        var game = Start(new Do("Dead"));
        Next(game, P1);
        Put(game, Thing("Other", "{2}", "Sorcery"), P0, Zone.Graveyard);
        var dead = Put(game, Thing("Dead", "{2}", exiled), P1, Zone.Graveyard);
        Cast(game, "Cemetery Protector");
        Assert.Equal((Zone.Exile, 0), (In(game, dead), Tokens(game).Count));
        var player = new PlayerId(by);
        Next(game, player);
        if (played == "Land")
            PlayLand(game, "Forest");
        else
            Cast(game, Thing("Spell", "{2}", played), player);
        Assert.Equal(humans == 0 ? "" : "1/1 White Creature Human", Made(game));
    }

    [Theory]
    [InlineData("Creature", "Creature", 0, 18, 20)]
    [InlineData("Creature", "Creature", 1, 20, 18)]
    [InlineData("Creature", "Artifact", 1, 20, 20)]
    [InlineData("Land", "Land", 0, 18, 20)]
    public void Cemetery_Gatekeeper_burns_who_plays_a_card_of_the_exiled_cards_type(string exiled, string played, int by, int life, int theirs)
    {
        var game = Start(new Do("Dead"));
        var dead = Put(game, Thing("Dead", "{2}", exiled), P1, Zone.Graveyard);
        var it = Play(game, "Cemetery Gatekeeper", "{1}{R}");
        Assert.Equal((Zone.Exile, true, 20), (In(game, dead), Has(game, it, "FirstStrike"), Life(game)));
        var player = new PlayerId(by);
        Next(game, player);
        if (played == "Land")
            PlayLand(game, "Forest");
        else
            Cast(game, Thing("Spell", "{2}", played), player);
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, 3, true)]
    [InlineData(5, 0, false)]
    public void Phyrexian_Totem_costs_a_permanent_for_each_damage_it_takes(int damage, int landsLeft, bool stays)
    {
        var game = Start(new Do("Forest|Phyrexian Totem"));
        var it = Play(game, "Phyrexian Totem", "{3}");
        Assert.Equal("B", TapsFor(game, it));
        for (var i = 0; i < 5; i++)
            game.Emit(new Tapped(Put(game, "Forest")));
        Foe(game);
        game.Emit(new Tapped(it));
        Pay(game, it, "{2}{B}");
        Assert.Equal("5/5 Black Artifact Creature Horror Phyrexian Trample", Tell(game, it));
        Hit(game, Foe(game), it, damage);
        Assert.Equal((landsLeft, stays, 2), (On(game, "Forest"), In(game, it) == Zone.Battlefield, On(game, "Foe", P1)));
        if (!stays)
            return;
        Next(game, P1);
        Assert.Equal("Colorless Artifact", Tell(game, it));
    }

    // ---- Spells: which, whose and when --------------------------------------------------------------------------

    [Theory]
    [InlineData("creature creature", true, true)]
    [InlineData("creature sorcery", true, false)]
    [InlineData("sorcery creature creature", true, true)]
    [InlineData("creature creature", false, false)]
    [InlineData("creature creature late creature", true, false)]
    public void Vengevine_returns_for_the_second_creature_spell_of_a_turn(string spells, bool yes, bool returns)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Vengevine", zone: spells.Contains("late") ? Zone.Hand : Zone.Graveyard);
        foreach (var spell in spells.Split(' '))
            if (spell == "late")
                Move(game, it, Zone.Graveyard);
            else
                Cast(game, Thing("Spell", "{1}", spell == "creature" ? "Creature" : "Sorcery"));
        Assert.Equal(returns ? Zone.Battlefield : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Vengevine_attacks_at_once()
    {
        var game = Start();
        var it = Cast(game, "Vengevine");
        Fight(game, [it]);
        Assert.Equal(16, Life(game, P1));
        Assert.False(Castable(game, Put(game, "Vengevine", zone: Zone.Hand), "{3}{G}"));
    }

    [Fact]
    public void March_of_the_World_Ooze_makes_oozes_and_an_elephant_for_a_spell_out_of_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Play(game, "March of the World Ooze", "{3}{G}{G}{G}");
        Assert.Equal(("7/7 Green Creature Bear Ooze", "2/2 Green Creature Bear"), (Looks(game, mine), Looks(game, foe)));
        Cast(game, "Opt");
        Assert.Equal("", Made(game));
        Cast(game, "Opt", P1);
        Assert.Equal("6/6 Green Creature Elephant Ooze", Made(game));
        Next(game, P1);
        Cast(game, "Opt", P1);
        Cast(game, "Opt");
        Assert.Single(Tokens(game));
        Kill(game, game.State.Battlefield.First(x => x.Card.Name == "March of the World Ooze").Id);
        Assert.Equal("3/3 Green Creature Elephant", Made(game));
    }

    [Fact]
    public void Gourmands_Talent_has_nothing_first_to_see_where_life_was_gained_before_its_level()
    {
        var game = Start();
        var it = Cast(game, "Gourmand's Talent");
        Changes(game, P0, 1);
        Use(game, it, "level 2");
        Use(game, it, "level 3");
        var mine = Mine(game);
        Changes(game, P0, 1);
        Assert.Equal((0, ""), (Counters(game, mine), Made(game)));
        Next(game, P1);
        Next(game, P0);
        Changes(game, P0, 1);
        Changes(game, P0, 1);
        Assert.Equal((1, 1), (Counters(game, mine), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Adrenaline Jockey", "{2}{R}")]
    [InlineData("Scytheclaw Raptor", "{2}{R}")]
    public void Adrenaline_Jockey_burns_who_casts_out_of_turn(string card, string cost)
    {
        var game = Start();
        Play(game, card, cost);
        Cast(game, "Opt");
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Cast(game, "Opt", P1);
        Assert.Equal((20, 16), (Life(game), Life(game, P1)));
        Next(game, P1);
        Cast(game, "Opt", P1);
        Assert.Equal((20, 16), (Life(game), Life(game, P1)));
        Cast(game, "Opt");
        Assert.Equal((16, 16), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Adrenaline_Jockey_grows_with_each_exhaust_ability()
    {
        var game = Start();
        var it = Play(game, "Adrenaline Jockey", "{2}{R}");
        var (guardian, theirs) = (Put(game, "Greenbelt Guardian"), Put(game, "Greenbelt Guardian", P1));
        Pay(game, guardian, "{G}", "trample");
        Assert.Equal(0, Counters(game, it));
        Use(game, theirs, "+1/+1", P1);
        Assert.Equal((3, 0), (Counters(game, theirs), Counters(game, it)));
        Use(game, guardian, "+1/+1");
        Assert.Equal((3, 1), (Counters(game, guardian), Counters(game, it)));
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 0, false)]
    [InlineData(0, 1, false)]
    [InlineData(1, 1, true)]
    public void Price_of_Glory_destroys_a_land_tapped_for_mana_out_of_turn(int whose, int turn, bool stays)
    {
        var game = Start();
        Play(game, "Price of Glory", "{2}{R}");
        Next(game, new PlayerId(turn));
        var player = new PlayerId(whose);
        var (land, elves) = (Put(game, "Forest", player), Put(game, "Llanowar Elves", player));
        foreach (var source in new[] { elves, land })
        {
            game.TapsForManaByHand = [player];
            game.Emit(new PriorityGiven(player));
            game.Take(game.LegalActions(player).OfType<TapForMana>().First(x => x.Source == source), player);
            Settle(game);
        }
        Assert.Equal((stays ? Zone.Battlefield : Zone.Graveyard, Zone.Battlefield), (In(game, land), In(game, elves)));
    }

    [Theory]
    [InlineData(3, "1/3", 1, 0)]
    [InlineData(4, "2/4", 1, 0)]
    [InlineData(6, "2/4", 1, 0)]
    [InlineData(7, "3/5", 1, 1)]
    [InlineData(7, "3/5", 0, 0)]
    public void Lighthouse_Chronologist_levels_up_and_takes_a_turn_after_each_other(int levels, string size, int whose, int turns)
    {
        var game = Start();
        var it = Play(game, "Lighthouse Chronologist", "{1}{U}");
        OnlyAsASorcery(game, it, "{U}");
        for (var i = 0; i < levels; i++)
            Pay(game, it, "{U}");
        Assert.Equal((levels, size), (Counters(game, it, "level"), PT(game, it)));
        var player = new PlayerId(whose);
        Next(game, player);
        Begin(game, Step.End, player);
        Assert.Equal(Enumerable.Repeat(P0, turns), game.ExtraTurns);
    }

    [Fact]
    public void Discordant_Spirit_grows_with_the_damage_dealt_to_you_and_shrinks_again()
    {
        var game = Start();
        var it = Play(game, "Discordant Spirit", "{2}{B}{R}");
        Next(game, P1);
        var foe = Foe(game);
        Hit(game, foe, P0, 2);
        Hit(game, foe, P0, 1, combat: false);
        Hit(game, it, P1, 5);
        Changes(game, P0, -4);
        Begin(game, Step.End, P1);
        Assert.Equal((3, "5/5"), (Counters(game, it), PT(game, it)));
        Next(game, P0);
        Hit(game, foe, P0, 2);
        Assert.Equal("5/5", PT(game, it));
        Begin(game, Step.End);
        Assert.Equal((0, "2/2"), (Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Jeering_Instigator_borrows_a_creature_if_turned_up_in_your_turn(int turn, bool borrows)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        var it = Otherwise(game, Put(game, "Jeering Instigator", zone: Zone.Hand), FaceDownWay, "{3}");
        Next(game, new PlayerId(turn));
        TurnUp(game, it, "{2}{R}");
        Assert.Equal((borrows ? P0 : P1, !borrows, borrows, "2/1"), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste"), PT(game, it)));
        if (borrows)
        {
            Fight(game, [foe]);
            Assert.Equal(18, Life(game, P1));
        }
        Next(game, P1);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
    }

    // ---- The mana spent -----------------------------------------------------------------------------------------

    /// <summary>Casts a spell on which that much mana is spent, whatever its mana value.</summary>
    static ObjectId Spends(Game game, string how, PlayerId? by = null)
    {
        var who = by ?? P0;
        if (how == "Fireblast")
        {
            Put(game, "Mountain", who);
            Put(game, "Mountain", who);
        }
        var id = how switch
        {
            "Fireblast" or "Everflowing Chalice" => Put(game, how, who, Zone.Hand),
            "creature" => Put(game, Creature("Large", 1, 1, cost: "{8}"), who, Zone.Hand),
            _ => Put(game, Thing("Spell", how, "Sorcery"), who, Zone.Hand),
        };
        CastFrom(game, id, how switch { "Fireblast" => "", "Everflowing Chalice" => "{4}", "creature" => "{8}", _ => how }, who);
        return id;
    }

    [Theory]
    [InlineData("{4}", 1)]
    [InlineData("{3}", 0)]
    [InlineData("Everflowing Chalice", 1)]
    [InlineData("Fireblast", 0)]
    [InlineData("creature", 0)]
    public void Four_mana_spent_on_a_noncreature_spell_is_what_counts_for_the_Prima_Vista_and_others(string how, int counts)
    {
        var game = Start(new Do("P1|Foe"));
        var (ship, bomb, sahagin, ultros) = (Play(game, "The Prima Vista", "{4}{U}"), Play(game, "Blazing Bomb", "{R}"), Play(game, "Sahagin", "{1}{U}"), Play(game, "Ultros, Obnoxious Octopus", "{1}{U}"));
        var foe = Foe(game);
        Spends(game, how);
        Assert.Equal((counts == 1 ? "5/3 Blue Artifact Creature Vehicle" : "Blue Artifact Vehicle", counts, counts), (Looks(game, ship), Counters(game, bomb), Counters(game, sahagin)));
        Assert.Equal((counts == 1, counts, 0), (Tapped(game, foe), Counters(game, foe, "stun"), Counters(game, ultros)));
        Next(game, P0);
        Assert.Equal("Blue Artifact Vehicle", Looks(game, ship));
    }

    [Fact]
    public void Another_players_spell_does_nothing_for_Sahagin_and_the_others()
    {
        var game = Start(new Do("Foe"));
        var (bomb, sahagin, ultros) = (Play(game, "Blazing Bomb", "{R}"), Play(game, "Sahagin", "{1}{U}"), Play(game, "Ultros, Obnoxious Octopus", "{1}{U}"));
        var foe = Foe(game);
        Next(game, P1);
        Spends(game, "{8}", P1);
        Assert.Equal((0, 0, 0, 0), (Counters(game, bomb), Counters(game, sahagin), Counters(game, ultros), Counters(game, foe, "stun")));
    }

    [Fact]
    public void The_Prima_Vista_flies_with_a_crew_of_two()
    {
        var game = Start();
        var it = Play(game, "The Prima Vista", "{4}{U}");
        Mine(game, 1, 1);
        Assert.False(Offered(game, it, "", "crew"));
        Mine(game, 1, 1);
        Pay(game, it, "", "crew");
        Fight(game, [it], (Foe(game), it));
        Assert.Equal((15, "5/3 Blue Artifact Creature Vehicle"), (Life(game, P1), Looks(game, it)));
    }

    [Fact]
    public void Blazing_Bomb_blows_up_for_its_power()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Blazing Bomb", "{R}");
        var foe = Foe(game, 5, 5);
        Count(game, it, "+1/+1", 2);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), game.State.Object(foe).Damage));
    }

    [Fact]
    public void Sahagin_cant_be_blocked_after_such_a_spell()
    {
        var game = Start();
        var it = Play(game, "Sahagin", "{1}{U}");
        var foe = Foe(game, 0, 9);
        Fight(game, [it], (foe, it));
        Assert.Equal(20, Life(game, P1));
        game.Emit(new Untapped(it));
        Begin(game, Step.Main1);
        Spends(game, "{4}");
        Fight(game, [it], (foe, it));
        Assert.Equal(18, Life(game, P1));
        Next(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it], (foe, it));
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("{8}", 8)]
    [InlineData("{7}", 0)]
    public void Ultros_Obnoxious_Octopus_grows_huge_for_eight_mana_and_stuns(string mana, int counters)
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Ultros, Obnoxious Octopus", "{1}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Spends(game, mana);
        Assert.Equal((counters, 1, 0), (Counters(game, it), Counters(game, foe, "stun"), Counters(game, mine, "stun")));
        Next(game, P1);
        Combat(game, Step.Untap, []);
        Assert.Equal((0, true), (Counters(game, foe, "stun"), Tapped(game, foe)));
    }

    [Theory]
    [InlineData("Fireblast", 0, 14, 16)]
    [InlineData("Fireblast", 1, 20, 11)]
    [InlineData("{1}", 0, 19, 20)]
    [InlineData("Everflowing Chalice", 0, 19, 20)]
    public void Roiling_Vortex_burns_each_upkeep_and_who_casts_for_no_mana(string how, int by, int life, int theirs)
    {
        // Fireblast deals its 4 to player 1, whoever casts it.
        var game = Start(new Do("P1"), new Do("P1"));
        Play(game, "Roiling Vortex", "{1}{R}");
        var player = new PlayerId(by);
        Next(game, player, Step.Upkeep);
        Begin(game, Step.Main1, player);
        Spends(game, how, player);
        Assert.Equal((life, by == 1 ? 10 : theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Roiling_Vortex_keeps_opponents_from_gaining_life_this_turn()
    {
        var game = Start(second: new Do("P1"));
        var it = Play(game, "Roiling Vortex", "{1}{R}");
        Pay(game, it, "{R}");
        Changes(game, P0, 3);
        Cast(game, "Healing Salve", P1);
        Assert.Equal((23, 20), (Life(game), Life(game, P1)));
        Next(game, P0);
        Changes(game, P1, 3);
        Assert.Equal(23, Life(game, P1));
    }

    [Theory]
    [InlineData("Fireblast", 0, true)]
    [InlineData("Fireblast", 1, true)]
    [InlineData("{1}", 0, false)]
    public void Vexing_Bauble_counters_a_spell_cast_for_no_mana(string how, int by, bool counters)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Vexing Bauble", "{1}");
        var player = new PlayerId(by);
        Next(game, player);
        Spends(game, how, player);
        Assert.Equal((counters, 20, 20), (game.Log.OfType<Countered>().Any(), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Vexing_Bauble_is_traded_for_a_card()
    {
        var game = Start();
        var it = Play(game, "Vexing Bauble", "{1}");
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("Ogre Savant", "{3}{R}{U}", Zone.Hand)]
    [InlineData("Ogre Savant", "{4}{R}", Zone.Battlefield)]
    [InlineData("Tin Street Hooligan", "{G}{R}", Zone.Graveyard)]
    [InlineData("Tin Street Hooligan", "{1}{R}", Zone.Battlefield)]
    public void Mana_of_the_right_color_spent_does_more(string card, string mana, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, "Ogre Savant" == card ? Creature("Foe") : Thing("Foe", "{2}", "Artifact"), P1);
        var it = Put(game, card, zone: Zone.Hand);
        Assert.False(Castable(game, it, mana.Replace("{R}", "{1}")));
        CastFrom(game, it, mana);
        Assert.Equal((Zone.Battlefield, zone), (In(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData("{4}{W}{W}", true, false)]
    [InlineData("{4}{B}{B}", false, true)]
    [InlineData("{2}{W}{W}{B}{B}", true, true)]
    [InlineData("{4}{W}{B}", false, false)]
    public void Emptiness_raises_for_two_white_and_withers_for_two_black(string mana, bool raises, bool withers)
    {
        var game = Start(new Do("Four|Three|Foe"));
        var (three, four, foe) = (Put(game, Creature("Three", cost: "{2}{G}"), P0, Zone.Graveyard), Put(game, Creature("Four", cost: "{3}{G}"), P0, Zone.Graveyard), Foe(game, 5, 5));
        var it = Put(game, "Emptiness", zone: Zone.Hand);
        Assert.False(Castable(game, it, "{5}{W}"));
        CastFrom(game, it, mana);
        Assert.Equal((raises ? Zone.Battlefield : Zone.Graveyard, Zone.Graveyard, "3/5"), (In(game, three), In(game, four), PT(game, it)));
        Assert.Equal(withers ? 3 : 0, Counters(game, foe, "-1/-1"));
    }

    [Fact]
    public void Emptiness_evoked_for_two_white_raises_and_is_sacrificed()
    {
        var game = Start(new Do("Three"));
        var three = Put(game, Creature("Three", cost: "{2}{G}"), P0, Zone.Graveyard);
        var it = Otherwise(game, Put(game, "Emptiness", zone: Zone.Hand), EvokeWay, "{W}{W}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, three, it));
    }
}
