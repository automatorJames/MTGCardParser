namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 021: damage prevented, what holds only in one player's turn, creatures that must attack or block or pay to, exert, renew, boast and abilities behind a flavor word.</summary>
public sealed class Parcel021Tests : CardPlay
{
    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static CardDefinition Rock(string name = "Rock", string cost = "{1}") => Thing(name, cost, "Artifact");

    static CardDefinition Legend(string name = "Legend") => Creature(name) with { Supertypes = ["Legendary"] };

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Hand);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Graveyard);

    static ObjectId Token(Game game, CardDefinition card, PlayerId? who = null) => game.CreateCopyToken(card, who ?? P0);

    static ObjectId[] Lands(Game game, int count, PlayerId? owner = null, string name = "Island") => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, owner))];

    static int Spent(Game game, ObjectId[] lands) => lands.Count(x => Tapped(game, x));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Abilities(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static void Broke(Game game)
    {
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PoolEmptied(P1));
    }

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        Broke(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Combat(game, step, []);
    }

    /// <summary>Declares these attackers, and names the creatures that attack.</summary>
    static string Attackers(Game game, params ObjectId[] named)
    {
        Combat(game, Step.BeginCombat, named);
        Combat(game, Step.DeclareAttackers, named);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>Declares these blocks, and names the creatures that block.</summary>
    static string Blockers(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    /// <summary>Whether it misses its controller's next untap step and no other.</summary>
    static bool Exerted(Game game, ObjectId id)
    {
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        var first = Tapped(game, id);
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        return first && !Tapped(game, id);
    }

    /// <summary>Casts a card in the way its keyword gives, for this mana and no less.</summary>
    static void Otherwise(Game game, ObjectId card, string mana, bool settle = true)
    {
        List<CastSpell> Ways(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card && x.Alternative != -1).ToList();
        }
        foreach (var less in TooLittle(mana)) Assert.Empty(Ways(less));
        game.Take(Ways(mana).First(), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle) Settle(game);
    }

    static List<Scryed> Scries(Game game) => [.. game.Log.OfType<Scryed>().Where(x => !x.Surveil)];

    [Fact]
    public void Rescue_Retriever_strengthens_soldiers_and_shields_those_that_attack()
    {
        var game = Start();
        var (soldier, home, bear) = (Mine(game, name: "Soldier", type: "Soldier"), Mine(game, 1, 5, "Home", "Soldier"), Mine(game));
        ObjectId[] foes = [Foe(game, 5, 6, type: "Soldier"), Foe(game, 5, 6), Foe(game, 5, 6)];
        var it = Play(game, "Rescue Retriever", "{3}{W}{W}");
        Assert.Equal("3/3 2/6 2/2 5/6 3/3", string.Join(" ", new[] { soldier, home, bear, foes[0], it }.Select(x => PT(game, x))));
        Fight(game, [soldier, bear, it], (foes[0], soldier), (foes[1], bear), (foes[2], it));
        Assert.Equal((0, 3, "Battlefield,Graveyard,Graveyard"), (Damage(game, soldier), Damage(game, foes[0]), Zones(game, soldier, bear, it)));
        Put(game, "Rescue Retriever");
        Hit(game, bear, home, 1);
        Assert.Equal(1, Damage(game, home));
        Turn(game, P1);
        Assert.True(CanCast(game, Hold(game, Named("Rescue Retriever"))));
    }

    [Fact]
    public void Emmara_Tandris_shields_your_creature_tokens_only()
    {
        var game = Start();
        var it = Play(game, "Emmara Tandris", "{5}{G}{W}");
        ObjectId[] all = [Token(game, Bear), Mine(game), Token(game, Bear, P1), it];
        foreach (var one in all) Hit(game, it, one, 1);
        Assert.Equal("0 1 1 1", string.Join(" ", all.Select(x => Damage(game, x))));
        var foe = Foe(game, 5, 5);
        Fight(game, [all[0]], (foe, all[0]));
        Assert.Equal((Zone.Battlefield, 2), (In(game, all[0]), Damage(game, foe)));
    }

    [Fact]
    public void Bubble_Matrix_shields_every_creature_and_no_player()
    {
        var game = Start();
        Play(game, "Bubble Matrix", "{4}");
        var (one, two, foe) = (Mine(game), Mine(game), Foe(game, 5, 5));
        Fight(game, [one, two], (foe, one));
        Hit(game, foe, two, 9);
        Assert.Equal((0, 0, 0, 18), (Damage(game, one), Damage(game, two), Damage(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData("Inviolability", "{1}{W}", 2)]
    [InlineData("Heart of Light", "{2}{W}", 0)]
    public void Inviolability_and_Heart_of_Light_shield_whom_they_enchant(string aura, string mana, int dealt)
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game, 3, 9));
        var it = Play(game, aura, mana);
        Fight(game, [mine, other], (foe, mine));
        Hit(game, foe, mine, 7);
        Hit(game, foe, other, 1);
        Assert.Equal((0, 1, dealt, 18), (Damage(game, mine), Damage(game, other), Damage(game, foe), Life(game, P1)));
        Turn(game, P0, Step.Untap);
        Fight(game, [mine]);
        Assert.Equal(18 - dealt, Life(game, P1));
        game.MoveToZone(it, Zone.Graveyard);
        Hit(game, foe, mine, 7);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Snowmelt_Stag_is_five_two_in_your_turn_and_may_slip_by()
    {
        var game = Start();
        var foe = Foe(game, 1, 5);
        var it = Play(game, "Snowmelt Stag", "{3}{U}");
        Count(game, it, "+1/+1", 1);
        Assert.Equal("6/3", PT(game, it));
        Pay(game, it, "{5}{U}{U}");
        Fight(game, [it], (foe, it));
        Assert.Equal((14, false), (Life(game, P1), Tapped(game, it)));
        Turn(game, P1);
        Assert.Equal("3/6", PT(game, it));
        Turn(game, P0);
        Fight(game, [it], (foe, it));
        Assert.Equal((14, Zone.Graveyard), (Life(game, P1), In(game, foe)));
    }

    [Fact]
    public void Oak_Street_Innkeeper_hides_your_tapped_creatures_in_their_turn()
    {
        var game = Start();
        var it = Play(game, "Oak Street Innkeeper", "{2}{G}");
        var (tapped, awake, foe) = (Mine(game), Mine(game), Foe(game));
        Tap(game, tapped, foe);
        Assert.False(Has(game, tapped, "Hexproof"));
        Turn(game, P1);
        Assert.Equal((true, false, false, false), (Has(game, tapped, "Hexproof"), Has(game, awake, "Hexproof"), Has(game, foe, "Hexproof"), Has(game, it, "Hexproof")));
        Tap(game, it);
        Assert.True(Has(game, it, "Hexproof"));
        var bolt = Hold(game, Named("Murder"), P1);
        Tap(game, awake);
        game.MoveToZone(foe, Zone.Graveyard);
        Assert.False(CanCast(game, bolt, P1));
        game.Emit(new Untapped(awake));
        Assert.True(CanCast(game, bolt, P1));
    }

    [Fact]
    public void Bayek_of_Siwa_gives_other_historic_creatures_double_strike_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Bayek of Siwa", "{3}{R}{W}");
        ObjectId[] all = [Put(game, Legend(), P0), Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P0), Mine(game), Put(game, Legend("Theirs"), P1), it];
        Assert.Equal("True True False False True", string.Join(" ", all.Select(x => Has(game, x, "DoubleStrike"))));
        Fight(game, all[..3]);
        Assert.Equal(10, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("False False False False True", string.Join(" ", all.Select(x => Has(game, x, "DoubleStrike"))));
    }

    [Fact]
    public void Bayek_of_Siwa_goes_in_disguise()
    {
        var game = Start();
        var it = Hold(game, Named("Bayek of Siwa"));
        Otherwise(game, it, "{3}");
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "DoubleStrike")));
        Lands(game, 1, P1);
        var murder = Hold(game, Named("Murder"), P1);
        Pool(game, "{1}{B}{B}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == murder), P1);
        Settle(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, murder));
        Pool(game, "{1}{R}{W}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Assert.Equal(("3/4", true, 0), (PT(game, it), Has(game, it, "DoubleStrike"), game.P0().Pool.Total));
    }

    [Fact]
    public void Inspiring_Paladin_gives_first_strike_to_those_with_counters_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Inspiring Paladin", "{2}{W}");
        ObjectId[] all = [Mine(game), Mine(game), Foe(game), it];
        Count(game, all[0], "+1/+1", 1);
        Count(game, all[2], "+1/+1", 1);
        string First() => string.Join(" ", all.Select(x => Has(game, x, "FirstStrike")));
        Assert.Equal("True False False True", First());
        Fight(game, [all[0]], (all[2], all[0]));
        Assert.Equal("Battlefield,Graveyard", Zones(game, all[0], all[2]));
        Turn(game, P1);
        Assert.Equal("False False False False", First());
    }

    [Fact]
    public void Hunters_Blowgun_is_deadly_in_your_turn_and_reaches_in_theirs()
    {
        var game = Start(new Do("Mine"));
        var (mine, big, drake) = (Mine(game, 1, 1), Foe(game, 5, 5), Put(game, "Wind Drake", P1));
        var it = Play(game, "Hunter's Blowgun", "{1}");
        Pay(game, it, "{2}");
        Assert.Equal(("2/2", "Deathtouch"), (PT(game, mine), Abilities(game, mine, "Deathtouch", "Reach")));
        Fight(game, [mine], (big, mine));
        Assert.Equal(Zone.Graveyard, In(game, big));
        mine = Mine(game, 1, 1);
        Begin(game, Step.Main2);
        Pay(game, it, "{2}");
        Turn(game, P1);
        Assert.Equal("Reach", Abilities(game, mine, "Deathtouch", "Reach"));
        Fight(game, [drake], (mine, drake));
        Assert.Equal((20, Zone.Graveyard), (Life(game), In(game, drake)));
    }

    [Fact]
    public void Memorial_Team_Leader_leads_the_others_in_your_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Memorial Team Leader", "{3}{R}");
        Assert.Equal("4/3 3/2 2/2", $"{PT(game, it)} {PT(game, mine)} {PT(game, foe)}");
        Turn(game, P1);
        Assert.Equal("4/3 2/2 2/2", $"{PT(game, it)} {PT(game, mine)} {PT(game, foe)}");
    }

    [Fact]
    public void Memorial_Team_Leader_warps_in_for_a_turn_and_is_cast_from_exile_later()
    {
        var game = Start();
        var it = Hold(game, Named("Memorial Team Leader"));
        Otherwise(game, it, "{1}{R}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
        Begin(game, Step.Main1);
        Assert.False(CanCast(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Begin(game, Step.Main1);
        Assert.True(CanCast(game, it));
        Pool(game, "{3}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Prava_of_the_Steel_Legion_makes_her_tokens_a_phalanx_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Prava of the Steel Legion", "{2}{W}");
        var (mine, theirs) = (Mine(game), Token(game, Bear, P1));
        Pay(game, it, "{3}{W}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal("2/5 White Creature Soldier|2/2|2/2|1/4", $"{Looks(game, token)}|{PT(game, mine)}|{PT(game, theirs)}|{PT(game, it)}");
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, token));
    }

    [Fact]
    public void Raphs_Bravado_spurs_your_attackers_in_your_turn()
    {
        var game = Start();
        Play(game, "Raph's Bravado", "{1}{R}");
        var (mine, home, foe) = (Mine(game), Mine(game), Foe(game, 2, 9));
        Attackers(game, mine);
        Assert.Equal("3/2 2/2", $"{PT(game, mine)} {PT(game, home)}");
        Blockers(game, (foe, mine));
        Assert.Equal("2/9", PT(game, foe));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Dapper_Shieldmate_is_stronger_in_your_turn_and_shielded_once()
    {
        var game = Start();
        var it = Play(game, "Dapper Shieldmate", "{3}{W}");
        Assert.Equal(("4/2", 1), (PT(game, it), Counters(game, it, "shield")));
        Hit(game, it, it, 5);
        Assert.Equal((0, 0, Zone.Battlefield), (Counters(game, it, "shield"), Damage(game, it), In(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
        Hit(game, it, it, 5);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Empyrial_Archangel_takes_what_would_hurt_you()
    {
        var game = Start();
        var it = Play(game, "Empyrial Archangel", "{4}{G}{W}{W}{U}");
        Assert.Equal("Flying,Shroud", Abilities(game, it, "Flying", "Shroud"));
        Assert.False(CanCast(game, Hold(game, Named("Murder"))));
        var foe = Foe(game, 3, 3);
        Hit(game, it, P1, 1);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((20, 3, 19), (Life(game), Damage(game, it), Life(game, P1)));
        Hit(game, foe, P0, 10, combat: false);
        Assert.Equal((20, Zone.Graveyard), (Life(game), In(game, it)));
        Hit(game, foe, P0, 2);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Arcades_draws_for_defenders_and_sends_them_to_attack_with_their_toughness()
    {
        var game = Start();
        CardDefinition Wall(string name, int power, int toughness) => Creature(name, power, toughness, "Wall", "{1}") with { Keywords = ["Defender"] };
        var it = Play(game, "Arcades, the Strategist", "{1}{G}{W}{U}");
        Assert.Equal("Flying,Vigilance", Abilities(game, it, "Flying", "Vigilance"));
        var wall = Cast(game, Wall("Wall", 0, 5));
        Assert.Equal(1, Hand(game));
        Cast(game, Bear);
        Put(game, Wall("Theirs", 0, 4), P1);
        Settle(game);
        Assert.Equal(1, Hand(game));
        var (thin, long_) = (Put(game, Wall("Thin", 3, 1), P0), Mine(game, 1, 6, "Long"));
        Settle(game);
        Turn(game, P0);
        Fight(game, [wall, thin, long_]);
        Assert.Equal((20 - 5 - 1 - 1, "0/5"), (Life(game, P1), PT(game, wall)));
        Turn(game, P1);
        Assert.Equal("", Attackers(game, game.Find("Theirs").Id));
    }

    [Fact]
    public void Glassblowers_Puzzleknot_scries_and_gives_energy_twice()
    {
        var game = Start();
        var it = Play(game, "Glassblower's Puzzleknot", "{2}");
        Assert.Equal((2, 2), (game.P0().Energy, Scries(game).Sum(x => x.Top.Count + x.Bottom.Count)));
        Pay(game, it, "{2}{U}");
        Assert.Equal((4, 4, Zone.Graveyard), (game.P0().Energy, Scries(game).Sum(x => x.Top.Count + x.Bottom.Count), In(game, it)));
    }

    [Fact]
    public void Kimoyo_Beads_use_each_bead_once_until_the_last_brings_them_back_new()
    {
        var game = Start();
        var it = Play(game, "Kimoyo Beads", "{4}");
        string Now() => $"{Hand(game)} {Tokens(game).Count} {Life(game)}";
        Begin(game, Step.End, P1);
        Assert.Equal("0 0 20", Now());
        Begin(game, Step.End);
        Assert.Equal("1 0 20", Now());
        Begin(game, Step.End);
        Assert.Equal("1 2 20", Now());
        Assert.All(Tokens(game), x => Assert.Equal("1/1 White Creature Soldier", Looks(game, x.Id)));
        var before = game.State.Object(it).ZoneChangeCount;
        Begin(game, Step.End);
        Assert.Equal(("1 2 23", Zone.Battlefield, true), (Now(), In(game, it), game.State.Object(it).ZoneChangeCount > before));
        Begin(game, Step.End);
        Assert.Equal("2 2 23", Now());
    }

    [Theory]
    [InlineData(false, 2, 0, 0)]
    [InlineData(true, 0, 2, 2)]
    public void Topography_Tracker_has_your_creatures_explore_twice(bool spells, int lands, int counters, int buried)
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var it = Play(game, "Topography Tracker", "{2}{G}");
        if (spells) { Top(game, Rock()); Top(game, Rock()); }
        var mine = Mine(game);
        var map = Assert.Single(Tokens(game));
        Assert.Contains("Map", map.Card.Subtypes);
        Pay(game, map.Id, "{1}{T}");
        Assert.Equal((lands, counters, buried, 0), (Hand(game), Counters(game, mine), game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Rock"), Counters(game, it)));
        var foe = Foe(game);
        Top(game, Rock(), P1);
        Top(game, Rock(), P1);
        Turn(game, P1);
        Begin(game, Step.Main1, P1);
        Cast(game, "Enter the Unknown", P1);
        Assert.Equal(1, Counters(game, foe));
    }

    [Fact]
    public void Topography_Tracker_beside_another_doubles_again()
    {
        var game = Start(new Do("Mine"));
        Put(game, "Topography Tracker");
        Put(game, "Topography Tracker");
        var mine = Mine(game);
        for (var i = 0; i < 6; i++) Top(game, Rock());
        Cast(game, "Enter the Unknown");
        Assert.Equal(4, Counters(game, mine));
    }

    [Fact]
    public void Redemption_Arc_guards_and_goads_and_at_last_exiles()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 2, 3), Foe(game, name: "Other"));
        var it = Play(game, "Redemption Arc", "{2}{W}");
        Cast(game, "Murder");
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P1);
        Assert.Equal("Foe", Attackers(game));
        Pay(game, it, "{1}{W}");
        Assert.Equal("Exile,Graveyard,Battlefield", Zones(game, foe, it, other));
    }

    [Fact]
    public void Hellraiser_Goblin_drives_your_creatures_on_at_once()
    {
        var game = Start();
        Cast(game, "Hellraiser Goblin");
        Cast(game, Creature("Fresh"));
        var foe = Foe(game);
        Assert.Equal((true, false), (Has(game, game.Find("Fresh").Id, "Haste"), Has(game, foe, "Haste")));
        Assert.Equal("Hellraiser Goblin,Fresh", Attackers(game));
        Turn(game, P1);
        Assert.Equal("", Attackers(game));
    }

    [Fact]
    public void Avatar_of_Slaughter_drives_everyone_to_attack_with_double_strike()
    {
        var game = Start();
        var it = Play(game, "Avatar of Slaughter", "{6}{R}{R}");
        var (mine, tired, foe) = (Mine(game), Mine(game, name: "Tired"), Foe(game));
        Tap(game, tired);
        Fight(game, []);
        Assert.Equal((0, true, true), (Life(game, P1), Tapped(game, it), Tapped(game, mine)));
        game = Start();
        Put(game, "Avatar of Slaughter");
        foe = Foe(game);
        Turn(game, P1);
        Fight(game, []);
        Assert.Equal((16, true), (Life(game), Tapped(game, foe)));
    }

    [Fact]
    public void Spirespine_blocks_if_it_can()
    {
        var game = Start();
        var it = Play(game, "Spirespine", "{2}{G}");
        var (foe, mine) = (Foe(game, 1, 1), Mine(game));
        Assert.Equal("4/1", PT(game, it));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((20, "Graveyard,Graveyard,Battlefield"), (Life(game), Zones(game, foe, it, mine)));
    }

    [Fact]
    public void Spirespine_bestowed_makes_the_enchanted_creature_block()
    {
        var game = Start(new Do("Mine"));
        var (other, mine) = (Mine(game, name: "Other"), Mine(game));
        var it = Hold(game, Named("Spirespine"));
        Otherwise(game, it, "{4}{G}");
        Assert.Equal(("6/3", mine, false), (PT(game, mine), game.State.Object(it).AttachedTo.Value, Now(game, it).IsCreature));
        var foe = Foe(game);
        Turn(game, P1);
        Attackers(game, foe);
        Assert.Equal("Mine", Blockers(game));
        Dies(game, mine);
        Assert.Equal("4/1", PT(game, it));
        Assert.False(Tapped(game, other));
    }

    [Theory]
    [InlineData("artifact", 1)]
    [InlineData("legend", 1)]
    [InlineData("History of Benalia", 1)]
    [InlineData("bear", 0)]
    [InlineData("theirs", 0)]
    public void Artificers_Assistant_scries_for_historic_spells(string spell, int scries)
    {
        var game = Start();
        var it = Play(game, "Artificer's Assistant", "{U}");
        Assert.True(Has(game, it, "Flying"));
        if (spell == "theirs") Turn(game, P1, Step.Main1);
        Cast(game, spell switch { "artifact" or "theirs" => Rock(), "legend" => Legend(), "bear" => Bear, _ => Named(spell) }, spell == "theirs" ? P1 : P0);
        Assert.Equal(scries, Scries(game).Count(x => x.Player == P0 && x.Top.Count + x.Bottom.Count == 1));
    }

    [Theory]
    [InlineData(2, 2, "Foe", 2)]
    [InlineData(2, 1, "", 0)]
    [InlineData(0, 0, "Foe", 0)]
    public void Cowed_by_Wisdom_charges_its_controller_for_your_hand(int hand, int lands, string fights, int spent)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Cowed by Wisdom", "{W}");
        for (var i = 0; i < hand; i++) Hold(game, Rock());
        for (var i = 0; i < 5; i++) Hold(game, Rock(), P1);
        var (mine, theirs) = (Mine(game), Lands(game, lands, P1));
        Turn(game, P1);
        Assert.Equal((fights, spent), (Attackers(game, foe), Spent(game, theirs)));
        Turn(game, P1, Step.Untap);
        Turn(game, P0);
        Attackers(game, mine);
        Assert.Equal((fights, spent), (Blockers(game, (foe, mine)), Spent(game, theirs)));
    }

    [Theory]
    [InlineData("Qal Sisma Behemoth", "{2}{R}", 0, 2, true)]
    [InlineData("Myr Prototype", "{5}", 3, 3, true)]
    [InlineData("Phyrexian Marauder", "", 3, 3, false)]
    public void Qal_Sisma_Behemoth_Myr_Prototype_and_Phyrexian_Marauder_pay_to_fight(string name, string mana, int counters, int price, bool blocks)
    {
        foreach (var (lands, yes) in new[] { (price, true), (price - 1, true), (price, false) })
        {
            var game = Start(new Do(yes: yes));
            var it = mana == "" ? Put(game, Named(name) with { Power = 1, Toughness = 1 }, P0) : Play(game, name, mana);
            if (counters > 0) Count(game, it, "+1/+1", counters);
            var (foe, mine) = (Foe(game), Lands(game, lands));
            Broke(game);
            var pays = lands == price && yes;
            Assert.Equal((pays ? name : "", pays ? price : 0), (Attackers(game, it), Spent(game, mine)));
            Turn(game, P0, Step.Untap);
            Turn(game, P1);
            Attackers(game, foe);
            Assert.Equal((pays && blocks ? name : "", pays && blocks ? price : 0), (Blockers(game, (it, foe)), Spent(game, mine)));
        }
    }

    [Fact]
    public void Myr_Prototype_grows_in_your_upkeep_and_attacks_freely_without_counters()
    {
        var game = Start();
        var it = Play(game, "Myr Prototype", "{5}");
        Assert.Equal("Myr Prototype", Attackers(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Phyrexian_Marauder_enters_with_X_counters(int x)
    {
        var game = Start(new Do(number: x));
        var it = Hold(game, Named("Phyrexian Marauder"));
        Pool(game, $"{{{x}}}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == it), P0);
        Settle(game);
        Assert.Equal((x > 0 ? Zone.Battlefield : Zone.Graveyard, x, 0), (In(game, it), Counters(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(3, true, "Foe")]
    [InlineData(2, true, "")]
    [InlineData(3, false, "")]
    public void Brainwash_charges_three_to_attack_and_nothing_to_block(int lands, bool yes, string attacks)
    {
        var game = Start(new Do("Foe"), new Do(yes: yes));
        var foe = Foe(game);
        Play(game, "Brainwash", "{W}");
        var (mine, theirs) = (Mine(game), Lands(game, lands, P1));
        Turn(game, P1);
        Assert.Equal((attacks, attacks == "" ? 0 : 3), (Attackers(game, foe), Spent(game, theirs)));
        Turn(game, P0);
        game.Emit(new Untapped(foe));
        Tap(game, theirs);
        Attackers(game, mine);
        Assert.Equal("Foe", Blockers(game, (foe, mine)));
    }

    [Theory]
    [InlineData("mine", true, "Floodtide Serpent")]
    [InlineData("mine", false, "")]
    [InlineData("theirs", true, "")]
    public void Floodtide_Serpent_attacks_for_an_enchantment_of_yours_returned(string whose, bool yes, string attacks)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Floodtide Serpent", "{4}{U}");
        var shrine = Put(game, Thing("Shrine", "{1}", "Enchantment"), whose == "mine" ? P0 : P1);
        Assert.Equal((attacks, attacks == "" ? Zone.Battlefield : Zone.Hand), (Attackers(game, it), In(game, shrine)));
        Turn(game, P1);
        var foe = Foe(game);
        Attackers(game, foe);
        game.Emit(new Untapped(it));
        Assert.Equal("Floodtide Serpent", Blockers(game, (it, foe)));
    }

    [Theory]
    [InlineData(5, true, 1)]
    [InlineData(6, true, 2)]
    [InlineData(6, false, 0)]
    public void Awesome_Presence_charges_three_for_each_blocker(int lands, bool yes, int blockers)
    {
        var game = Start(new Do("Mine"), new Do(yes: yes));
        var (mine, other) = (Mine(game, 1, 9), Mine(game, name: "Other"));
        Play(game, "Awesome Presence", "{U}");
        var (one, two, three, theirs) = (Foe(game), Foe(game), Foe(game, name: "Free"), Lands(game, lands, P1));
        Broke(game);
        Attackers(game, mine, other);
        var blocks = Blockers(game, (one, mine), (two, mine), (three, other)).Split(',');
        Assert.Equal((blockers, 1, 3 * blockers), (blocks.Count(x => x == "Foe"), blocks.Count(x => x == "Free"), Spent(game, theirs)));
    }

    static ObjectId Exerts(Game game, string name, string mana)
    {
        var it = Play(game, name, mana);
        Assert.Equal(name, Attackers(game, it));
        return it;
    }

    /// <summary>Player 0's answers from here on.</summary>
    static void Answers(Game game, Do with) =>
        _agents.GetValue(game, _ => [])[0] = ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[0] = with;

    [Theory]
    [InlineData(true, "Battlefield,Graveyard,Graveyard")]
    [InlineData(false, "Graveyard,Graveyard,Graveyard")]
    public void Devoted_Crop_Mate_exerted_brings_back_a_small_creature(bool exert, string zones)
    {
        var game = Start(new Do("Big|Theirs|Small", yes: exert));
        ObjectId[] dead = [Bury(game, Creature("Small", cost: "{1}{B}")), Bury(game, Creature("Big", cost: "{2}{B}")), Bury(game, Creature("Theirs", cost: "{B}"), P1)];
        var it = Exerts(game, "Devoted Crop-Mate", "{2}{W}");
        Assert.Equal((zones, exert), (Zones(game, dead), Exerted(game, it)));
    }

    [Theory]
    [InlineData(true, "Other")]
    [InlineData(false, "Foe,Other")]
    public void Ahn_Crop_Crasher_exerted_keeps_a_blocker_off_at_once(bool exert, string blockers)
    {
        var game = Start(new Do("Foe", yes: exert));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Cast(game, "Ahn-Crop Crasher");
        Assert.Equal("Ahn-Crop Crasher", Attackers(game, it));
        Assert.Equal(blockers, Blockers(game, (foe, it), (other, it)));
        Assert.Equal(exert, Exerted(game, it));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Watchful_Naga_exerted_draws(bool exert, int cards)
    {
        var game = Start(new Do(yes: exert));
        var it = Exerts(game, "Watchful Naga", "{2}{G}");
        Assert.Equal((cards, exert), (Hand(game), Exerted(game, it)));
    }

    [Theory]
    [InlineData(true, "6/6")]
    [InlineData(false, "2/2")]
    public void Hydra_Trainer_exerted_pumps_by_the_counters_on_your_permanents(bool exert, string size)
    {
        var game = Start(new Do("Mine", yes: exert));
        var (mine, foe, rock) = (Mine(game), Foe(game), Put(game, Rock(), P0));
        Count(game, rock, "charge", 2);
        Count(game, foe, "+1/+1", 5);
        var it = Play(game, "Hydra Trainer", "{1}{G}");
        Pay(game, it, "{2}{G}", "adapt");
        Assert.Equal(("3/3", 2), (PT(game, it), Counters(game, it)));
        Pay(game, it, "{2}{G}", "adapt");
        Assert.Equal(2, Counters(game, it));
        Attackers(game, it);
        Count(game, rock, "charge", 3);
        Assert.Equal((size, "3/3"), (PT(game, mine), PT(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Turn(game, P0);
        Assert.Equal(exert, Exerted(game, it));
    }

    [Theory]
    [InlineData(true, null, Zone.Battlefield)]
    [InlineData(true, "onto the battlefield", Zone.Hand)]
    [InlineData(false, null, Zone.Hand)]
    public void Champion_of_Rhonas_exerted_may_put_a_creature_in(bool exert, string no, Zone zone)
    {
        var game = Start(new Do("Rock|Card", no, yes: exert));
        var (rock, card) = (Hold(game, Rock()), Hold(game, Creature("Card", 9, 9, cost: "{9}")));
        var it = Exerts(game, "Champion of Rhonas", "{3}{G}");
        Assert.Equal((Zone.Hand, zone), (In(game, rock), In(game, card)));
        Assert.Equal(exert, Exerted(game, it));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Oketras_Avenger_exerted_takes_no_combat_damage(bool exert, Zone zone)
    {
        var game = Start(new Do(yes: exert));
        var foe = Foe(game, 5, 5);
        var it = Play(game, "Oketra's Avenger", "{1}{W}");
        Fight(game, [it], (foe, it));
        Assert.Equal((zone, 3), (In(game, it), Damage(game, foe)));
        if (!exert) return;
        Assert.True(Exerted(game, it));
        Attackers(game, it);
        Hit(game, foe, it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        it = Put(game, "Oketra's Avenger");
        Turn(game, P0);
        Attackers(game, it);
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Fight(game, [foe], (it, foe));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, "3/3 3/3 2/2")]
    [InlineData(false, "2/2 2/2 2/2")]
    public void Tah_Crop_Elite_exerted_lifts_your_creatures(bool exert, string sizes)
    {
        var game = Start(new Do(yes: exert));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Exerts(game, "Tah-Crop Elite", "{3}{W}");
        string Sizes() => $"{PT(game, it)} {PT(game, mine)} {PT(game, foe)}";
        Assert.Equal((sizes, true), (Sizes(), Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/2", Sizes());
        Turn(game, P0);
        Assert.Equal(exert, Exerted(game, it));
    }

    [Theory]
    [InlineData(true, "3/3", "Big")]
    [InlineData(false, "2/2", "Big,Small")]
    public void Rhonass_Stalwart_exerted_grows_and_slips_by_the_weak(bool exert, string size, string blockers)
    {
        var game = Start(new Do(yes: exert));
        var (big, small) = (Foe(game, 3, 1, "Big"), Foe(game, 2, 9, "Small"));
        var it = Exerts(game, "Rhonas's Stalwart", "{1}{G}");
        Assert.Equal(size, PT(game, it));
        Assert.Equal(blockers, Blockers(game, (big, it), (small, it)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P0);
        Assert.Equal(exert, Exerted(game, it));
    }

    [Theory]
    [InlineData(true, 17, 1)]
    [InlineData(false, 20, 0)]
    public void Clockwork_Droid_exerted_slips_by_and_scries(bool exert, int life, int scries)
    {
        var game = Start(new Do(yes: exert));
        var foe = Foe(game, 0, 9);
        var it = Play(game, "Clockwork Droid", "{2}");
        Fight(game, [it], (foe, it));
        Assert.Equal((life, scries), (Life(game, P1), Scries(game).Sum(x => x.Top.Count + x.Bottom.Count)));
        Assert.Equal(exert, Exerted(game, it));
        Answers(game, new Do(yes: false));
        Fight(game, [it], (foe, it));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(true, "5/4", "")]
    [InlineData(false, "4/3", "Foe")]
    public void Emberhorn_Minotaur_exerted_grows_and_wants_two_blockers(bool exert, string size, string alone)
    {
        var game = Start(new Do(yes: exert));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Exerts(game, "Emberhorn Minotaur", "{3}{R}");
        Assert.Equal((size, alone), (PT(game, it), Blockers(game, (foe, it))));
        if (alone == "") Assert.Equal("Foe,Other", Blockers(game, (foe, it), (other, it)));
        Turn(game, P1);
        Assert.Equal(("4/3", false), (PT(game, it), Has(game, it, "Menace")));
        Turn(game, P0);
        Assert.Equal(exert, Exerted(game, it));
    }

    static void Pass(Game game)
    {
        Turn(game, P1, Step.Untap, Step.Upkeep, Step.Draw, Step.Main1, Step.Main2, Step.End);
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Draw, Step.Main1);
    }

    [Theory]
    [InlineData("target creature card", "Exile,Graveyard", 2, 1)]
    [InlineData("noncreature", "Graveyard,Exile", 1, 2)]
    public void Teachings_of_the_Kirin_ends_as_an_Orochi_that_eats_from_graveyards(string mode, string zones, int spirits, int counters)
    {
        var game = Start(new Do("Foe|Mine|Dead|Rock", says: mode));
        var it = Play(game, "Teachings of the Kirin // Kirin-Touched Orochi", "{1}{G}");
        Assert.Equal((3, 1, 0), (game.P0().Graveyard.Count, Tokens(game).Count, game.P1().Graveyard.Count));
        var (mine, foe) = (Mine(game), Foe(game));
        Pass(game);
        Assert.Equal((1, 0), (Counters(game, mine), Counters(game, foe)));
        Pass(game);
        Assert.Equal("1/1 Green Creature Enchantment Monk Snake", Looks(game, it));
        ObjectId[] dead = [Bury(game, Creature("Dead"), P1), Bury(game, Rock(), P1)];
        Pass(game);
        Assert.Equal("Kirin-Touched Orochi", Attackers(game, it));
        Assert.Equal((zones, spirits, counters, 0), (Zones(game, dead), Tokens(game).Count, Counters(game, mine), Counters(game, foe)));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Colorless Creature Spirit", Looks(game, x.Id)));
    }

    [Fact]
    public void Threads_of_Disloyalty_takes_only_what_costs_two_or_less()
    {
        var game = Start(new Do("Big|Small"));
        var big = Foe(game, name: "Big", cost: "{2}{G}");
        Assert.False(CanCast(game, Hold(game, Named("Threads of Disloyalty"))));
        var small = Foe(game, name: "Small", cost: "{G}{G}");
        var it = Play(game, "Threads of Disloyalty", "{1}{U}{U}");
        Assert.Equal((P0, P1, small), (Whose(game, small), Whose(game, big), game.State.Object(it).AttachedTo.Value));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(P1, Whose(game, small));
    }

    [Theory]
    [InlineData("Runner's Bane", "{1}{U}")]
    [InlineData("Roots", "{3}{G}")]
    public void Runners_Bane_and_Roots_hold_whom_they_may_enchant(string name, string mana)
    {
        var game = Start(new Do("Not|Foe"));
        var bane = name == "Runner's Bane";
        var not = bane ? Foe(game, 4, 1, "Not") : Put(game, Named("Wind Drake") with { Name = "Not" }, P1);
        Assert.False(CanCast(game, Hold(game, Named(name))));
        var foe = Foe(game, 3, 3);
        var it = Play(game, name, mana);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, not)));
        Tap(game, not);
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, not)));
        Count(game, foe, bane ? "+1/+1" : "flying", 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Stegron_makes_a_dinosaur_of_your_creature_from_the_hand()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        var it = Hold(game, Named("Stegron the Dinosaur Man"));
        Pay(game, it, "{1}{R}");
        Assert.Equal((Zone.Graveyard, "5/3 Green Creature Bear Dinosaur", "2/2"), (In(game, it), Looks(game, mine), PT(game, foe)));
        Turn(game, P0);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, mine));
        Begin(game, Step.Main1);
        it = Play(game, "Stegron the Dinosaur Man", "{4}{R}");
        Attackers(game, it);
        Assert.Equal("", Blockers(game, (foe, it)));
    }

    [Theory]
    [InlineData(40, true, 3)]
    [InlineData(40, false, 0)]
    [InlineData(2, true, 0)]
    public void Lasyd_Prowler_may_mill_for_each_of_your_lands(int library, bool yes, int milled)
    {
        var game = Start(new Do(yes: yes));
        while (Library(game) > library) game.MoveToZone(game.P0().Library[0], Zone.Exile);
        Tap(game, [.. Lands(game, 3), .. Lands(game, 2, P1)]);
        Play(game, "Lasyd Prowler", "{2}{G}{G}");
        Assert.Equal((milled, 0), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(2, 0)]
    public void Rainveil_Rejuvenator_may_not_mill_more_than_there_is(int library, int milled)
    {
        var game = Start();
        while (Library(game) > library) game.MoveToZone(game.P0().Library[0], Zone.Exile);
        Cast(game, "Rainveil Rejuvenator");
        Assert.Equal(milled, game.P0().Graveyard.Count);
    }

    [Theory]
    [InlineData("Lasyd Prowler", "{1}{G}", 1, "6/6", "+1/+1:4")]
    [InlineData("Adorned Crocodile", "{B}", 0, "3/3", "+1/+1:1")]
    [InlineData("Alchemist's Assistant", "{1}{B}", 0, "2/2", "lifelink:1")]
    [InlineData("Sage of the Fang", "{3}{G}", 1, "6/6", "+1/+1:4")]
    [InlineData("Kheru Goldkeeper", "{2}{B}{G}{U}", 0, "4/4", "+1/+1:2 flying:1")]
    [InlineData("Sagu Pummeler", "{4}{G}", 0, "4/4", "+1/+1:2 reach:1")]
    [InlineData("Constrictor Sage", "{2}{U}", 0, "2/2", "stun:1")]
    public void Renew_exiles_the_card_from_your_graveyard_for_counters(string name, string mana, int before, string size, string counters)
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        if (before > 0) Count(game, foe, "+1/+1", before);
        for (var i = 0; i < 3; i++) Bury(game, Named("Forest"));
        Bury(game, Rock());
        Bury(game, Named("Forest"), P1);
        var it = Bury(game, Named(name));
        OnlyAsASorcery(game, it, mana);
        Pay(game, it, mana);
        Assert.Equal((Zone.Exile, size, "2/2"), (In(game, it), PT(game, foe), PT(game, mine)));
        Assert.Equal(counters, string.Join(" ", game.State.Object(foe).Counters.Where(x => x.Value > 0).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key}:{x.Value}")));
        Assert.Equal(name switch { "Alchemist's Assistant" => "Lifelink", "Kheru Goldkeeper" => "Flying", "Sagu Pummeler" => "Reach", _ => "" }, Abilities(game, foe, "Lifelink", "Flying", "Reach"));
        Assert.Equal(name == "Constrictor Sage", Tapped(game, foe));
    }

    [Fact]
    public void Adorned_Crocodile_leaves_a_Zombie_Druid()
    {
        var game = Start();
        Dies(game, Play(game, "Adorned Crocodile", "{4}{B}"));
        Assert.Equal("2/2 Black Creature Druid Zombie", Looks(game, Assert.Single(Tokens(game)).Id));
    }

    [Fact]
    public void Alchemists_Assistant_and_Sagu_Pummeler_are_cast_with_lifelink_and_reach()
    {
        var game = Start();
        var beast = Play(game, "Sagu Pummeler", "{3}{G}");
        Fight(game, [Play(game, "Alchemist's Assistant", "{1}{B}")]);
        var drake = Put(game, "Wind Drake", P1);
        Turn(game, P1);
        Attackers(game, drake);
        Assert.Equal((22, "Sagu Pummeler"), (Life(game), Blockers(game, (beast, drake))));
    }

    [Fact]
    public void Sage_of_the_Fang_gives_a_counter_as_it_enters()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Sage of the Fang", "{2}{G}");
        Assert.Equal(1, Counters(game, mine));
    }

    [Theory]
    [InlineData("yours", 1, 0)]
    [InlineData("theirs", 0, 3)]
    [InlineData("their turn", 0, 0)]
    public void Kheru_Goldkeeper_makes_a_Treasure_when_cards_leave_your_graveyard_in_your_turn(string when, int treasures, int left)
    {
        var game = Start(new Do(when == "theirs" ? "P1" : "P0"));
        var it = Play(game, "Kheru Goldkeeper", "{1}{B}{G}{U}");
        Assert.True(Has(game, it, "Flying"));
        var crypt = Put(game, "Tormod's Crypt");
        for (var i = 0; i < 2; i++) { Bury(game, Rock()); Bury(game, Rock(), P1); }
        if (when == "their turn") Turn(game, P1);
        Pay(game, crypt, "{T}");
        Assert.Equal((treasures, left), (Tokens(game).Count(x => x.Card.Name == "Treasure"), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Constrictor_Sage_stuns_as_it_enters()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Constrictor Sage", "{4}{U}");
        Assert.Equal((true, 1, false), (Tapped(game, foe), Counters(game, foe, "stun"), Tapped(game, mine)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, 0), (Tapped(game, foe), Counters(game, foe, "stun")));
    }

    [Fact]
    public void Stirge_gives_its_life_and_one_of_yours_for_a_card()
    {
        var game = Start();
        var it = Play(game, "Stirge", "{B}");
        Assert.True(Has(game, it, "Flying"));
        var foe = Foe(game);
        Pay(game, it, "{1}{B}");
        Assert.Equal((Zone.Graveyard, 19, 1), (In(game, it), Life(game), Hand(game)));
        it = Put(game, "Stirge");
        Turn(game, P1);
        Attackers(game, foe);
        Assert.Equal("", Blockers(game, (it, foe)));
    }

    [Fact]
    public void Arco_Flagellant_comes_with_a_squad_and_endures_for_life()
    {
        var game = Start(new Do(number: 2));
        var it = Hold(game, Named("Arco-Flagellant"));
        Pool(game, "{6}{B}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Last(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal("3/1 3/1", string.Join(" ", Tokens(game).Select(x => PT(game, x.Id))));
        Pay(game, it);
        Assert.Equal((17, true, false), (Life(game), Has(game, it, "Indestructible"), Has(game, Tokens(game)[0].Id, "Indestructible")));
        Hit(game, it, it, 5);
        Assert.Equal(Zone.Battlefield, In(game, it));
        var foe = Foe(game);
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
        Attackers(game, foe);
        Assert.Equal("", Blockers(game, (it, foe)));
        game.Emit(new LifeChanged(P0, 2 - Life(game), "test"));
        Assert.False(Offered(game, it));
    }

    /// <summary>The mana abilities the engine offers of a permanent, with an empty pool.</summary>
    static List<LegalAction> ManaWays(Game game, ObjectId id)
    {
        Broke(game);
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).Where(x => x is ActivateAbility a && a.Source == id || x is TapForMana t && t.Source == id).ToList();
    }

    [Fact]
    public void Haruspex_feeds_on_the_dead_and_turns_counters_into_mana()
    {
        var game = Start(new Do(number: 2, says: "Blue"));
        var it = Play(game, "Haruspex", "{3}{G}");
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Dies(game, Token(game, Bear));
        Dies(game, Put(game, Rock(), P0));
        Assert.Equal((3, "5/5"), (Counters(game, it), PT(game, it)));
        var ways = ManaWays(game, it);
        game.Take(ways.Find(x => x is TapForMana { Color: Color.Blue }) ?? ways[0], P0);
        Assert.Empty(game.State.Stack);
        Assert.Equal((1, 2, 2, true), (Counters(game, it), game.P0().Pool.Of(Color.Blue), game.P0().Pool.Total, Tapped(game, it)));
    }

    [Fact]
    public void Chronomancer_transmutes_another_artifact_and_unearths()
    {
        var game = Start();
        var it = Play(game, "Chronomancer", "{1}{B}");
        Assert.True(Has(game, it, "Flying"));
        Assert.False(Offered(game, it, "{1}"));
        var (rock, theirs) = (Put(game, Rock(), P0), Put(game, Rock(), P1));
        Pay(game, it, "{1}{T}");
        Assert.Equal(("Battlefield,Graveyard,Battlefield", 1), (Zones(game, it, rock, theirs), Hand(game)));
        Dies(game, it);
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Commissar_Severina_Raine_leads_and_executes()
    {
        var game = Start(new Do("Foe|Home"));
        var it = Play(game, "Commissar Severina Raine", "{1}{W}{B}");
        Assert.False(Offered(game, it, "{2}"));
        var (one, two, home, foe) = (Mine(game), Mine(game), Mine(game, name: "Home"), Foe(game));
        Attackers(game, it, one, two);
        Assert.Equal((18, 20), (Life(game, P1), Life(game)));
        Pay(game, it, "{2}");
        Assert.Equal(("Graveyard,Battlefield", 22, 1), (Zones(game, home, foe), Life(game), Hand(game)));
        Turn(game, P0);
        Attackers(game, one);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Illuminor_Szeras_burns_a_creature_for_black_mana_of_its_value()
    {
        var game = Start(new Do("Fodder"));
        var it = Play(game, "Illuminor Szeras", "{2}{B}");
        Assert.Empty(ManaWays(game, it));
        var fodder = Mine(game, name: "Fodder", cost: "{3}{G}{G}");
        game.Take(ManaWays(game, it).First(), P0);
        Assert.Empty(game.State.Stack);
        Assert.Equal((Zone.Graveyard, 5, 5, true), (In(game, fodder), game.P0().Pool.Of(Color.Black), game.P0().Pool.Total, Tapped(game, it)));
    }

    [Fact]
    public void Elder_Arthur_Maxson_trains_tokens_and_survives_by_betrayal()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Elder Arthur Maxson", "{1}{W}{B}");
        Assert.False(Offered(game, it));
        var (token, mine, foe) = (Token(game, Creature("Token")), Mine(game), Foe(game));
        Attackers(game, it, token, mine);
        Assert.Equal((1, 0, 0), (Counters(game, token), Counters(game, mine), Counters(game, it)));
        Pay(game, it);
        Hit(game, it, it, 9);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, it, mine, foe));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
        Turn(game, P0);
        Attackers(game, token, Token(game, Creature("Equal", 3, 3)));
        Assert.Equal(1, Counters(game, token));
    }

    [Theory]
    [InlineData("Sloppity Bilepiper", "{3}{B}", "{2}{T}", "Creature", "Artifact")]
    [InlineData("Dark Apostle", "{3}{R}", "{3}{T}", "Artifact", "Creature")]
    public void Sloppity_Bilepiper_and_Dark_Apostle_give_the_next_spell_of_a_kind_cascade(string name, string mana, string cost, string kind, string other)
    {
        var game = Start(new Do("Fodder"));
        CardDefinition Spell(string called, string type, string price) => Creature(called, cost: price) with { Types = [type], Subtypes = [] };
        var it = Play(game, name, mana);
        var fodder = Mine(game, name: "Fodder");
        ObjectId[] found = [Top(game, Spell("Second", "Artifact", "{1}")), Top(game, Spell("First", "Artifact", "{1}"))];
        Top(game, Spell("Dear", "Artifact", "{4}"));
        Top(game, "Forest");
        Pay(game, it, cost);
        Assert.Equal(name[0] == 'S' ? Zone.Graveyard : Zone.Battlefield, In(game, fodder));
        Cast(game, Spell("Other", other, "{4}"));
        Assert.Equal("Library,Library", Zones(game, found));
        Cast(game, Spell("Cast", kind, "{4}"));
        Assert.Equal(("Library,Battlefield", Zone.Library, 1), (Zones(game, found), In(game, game.Find("Dear").Id), On(game, "Cast")));
        Cast(game, Spell("Again", kind, "{4}"));
        Assert.Equal(("Library,Battlefield", 1), (Zones(game, found), On(game, "Again")));
    }

    [Fact]
    public void Oswald_Fiddlebender_tinkers_one_step_up()
    {
        var game = Start(new Do("Used|Three|One|Two|Bear"));
        var it = Play(game, "Oswald Fiddlebender", "{1}{W}");
        Assert.False(Offered(game, it, "{W}"));
        var used = Put(game, Rock("Used", "{1}"), P0);
        ObjectId[] library = [Top(game, Rock("One", "{1}")), Top(game, Rock("Two", "{2}")), Top(game, Rock("Three", "{3}")), Top(game, Creature("Bear", cost: "{2}"))];
        OnlyAsASorcery(game, it, "{W}");
        Pay(game, it, "{W}{T}");
        Assert.Equal((Zone.Graveyard, "Library,Battlefield,Library,Library"), (In(game, used), Zones(game, library)));
    }

    [Fact]
    public void Strax_fights_a_creature_of_a_player_chosen_at_random_and_grows()
    {
        var fought = new HashSet<string>();
        for (var i = 0; i < 12; i++)
        {
            var game = Start(new Do("Rock|Mine|Foe"));
            for (var skip = 0; skip < i; skip++) game.Rng.Next();
            var it = Put(game, "Strax, Sontaran Nurse");
            var (mine, foe, rock) = (Mine(game, 0, 9), Foe(game, 0, 9), Put(game, Rock(), P0));
            Pay(game, it, "{2}{T}");
            Assert.Equal((Zone.Graveyard, 5, 1), (In(game, rock), Damage(game, mine) + Damage(game, foe), Counters(game, it)));
            fought.Add(Damage(game, foe) > 0 ? "Foe" : "Mine");
        }
        Assert.Equal(2, fought.Count);
    }

    [Fact]
    public void Strax_grows_for_damage_to_a_creature_not_to_a_player()
    {
        var game = Start();
        var it = Play(game, "Strax, Sontaran Nurse", "{3}{R}{G}");
        Assert.False(Offered(game, it, "{2}"));
        Fight(game, [it]);
        Assert.Equal((15, 0, false), (Life(game, P1), Counters(game, it), Tapped(game, it)));
        var foe = Foe(game);
        Turn(game, P0);
        Fight(game, [it], (foe, it));
        Assert.Equal((12, 1, Zone.Graveyard), (Life(game, P1), Counters(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData("Rock")]
    [InlineData("Bloodboil Sorcerer")]
    public void Bloodboil_Sorcerer_takes_the_initiative_and_goads_until_your_next_turn(string sacrificed)
    {
        var game = Start(new Do("Foe|" + sacrificed));
        var it = Play(game, "Bloodboil Sorcerer", "{3}{R}");
        Assert.Equal((P0, 1), (game.State.Initiative, game.P0().DungeonRoom));
        var (foe, rock) = (Foe(game), Put(game, Rock(), P0));
        Pay(game, it, "{1}{R}");
        Assert.Equal((Zone.Graveyard, sacrificed == "Rock" ? Zone.Battlefield : Zone.Graveyard), (In(game, game.Find(sacrificed).Id), In(game, it)));
        Turn(game, P1);
        Assert.Equal("Foe", Attackers(game));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.Equal("", Attackers(game));
    }

    [Theory]
    [InlineData("Mine", false, 1, 1)]
    [InlineData("", false, 1, 0)]
    [InlineData("Mine", true, 0, 0)]
    public void Bagel_and_Schmear_shared_strengthens_one_creature_and_draws(string target, bool gone, int cards, int counters)
    {
        var game = Start(new Do(target, few: true));
        var mine = Mine(game);
        var it = Play(game, "Bagel and Schmear", "{1}");
        OnlyAsASorcery(game, it, "{W}", "counter");
        Pay(game, it, "{W}{T}", "counter", settle: false);
        Assert.Equal(Zone.Graveyard, In(game, it));
        if (gone) game.MoveToZone(mine, Zone.Exile);
        Settle(game);
        Assert.Equal((cards, counters), (Hand(game), gone ? 0 : Counters(game, mine)));
    }

    [Fact]
    public void Bagel_and_Schmear_eaten_gives_three_life_and_a_card()
    {
        var game = Start();
        var it = Put(game, "Bagel and Schmear");
        Turn(game, P1);
        Pay(game, it, "{2}{T}", "life");
        Assert.Equal((23, 1, Zone.Graveyard), (Life(game), Hand(game), In(game, it)));
    }

    [Fact]
    public void Lychguard_brings_back_every_legendary_creature_card_of_yours()
    {
        var game = Start();
        var it = Play(game, "Lychguard", "{2}{B}");
        ObjectId[] dead = [Bury(game, Legend("A")), Bury(game, Legend("B")), Bury(game, Bear), Bury(game, Rock() with { Supertypes = ["Legendary"] }), Bury(game, Legend("C"), P1)];
        Pay(game, it, "{3}{B}");
        Assert.Equal("Hand,Hand,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, [.. dead, it]));
    }

    [Fact]
    public void Adric_copies_an_ability_of_yours()
    {
        var game = Start(new Do("P1"));
        var sorcerer = Put(game, "Prodigal Sorcerer");
        var it = Play(game, "Adric, Mathematical Genius", "{1}{U}");
        Assert.False(Offered(game, it, "{2}{U}", "copy"));
        Pay(game, sorcerer, "{T}", settle: false);
        Pay(game, it, "{2}{U}{T}", "copy", settle: false);
        ResolveTop(game);
        Assert.Equal((20, 2), (Life(game, P1), game.State.Stack.Count));
        ResolveTop(game);
        Assert.Equal(19, Life(game, P1));
        Settle(game);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Adric_counters_an_ability_with_his_life(bool triggered)
    {
        var game = Start(null, new Do("P0"));
        var it = Put(game, "Adric, Mathematical Genius");
        if (triggered)
        {
            var visionary = Put(game, "Elvish Visionary", P1);
            game.CheckStateAndTriggers();
            Assert.Equal(Zone.Battlefield, In(game, visionary));
        }
        else
            Pay(game, Put(game, "Prodigal Sorcerer", P1), "{T}", by: P1, settle: false);
        Assert.Single(game.State.Stack);
        Assert.False(Offered(game, it, "{2}{U}", "copy"));
        Pay(game, it, "{1}{U}", "counter");
        Assert.Equal((Zone.Graveyard, 20, 0, 0), (In(game, it), Life(game), Hand(game, P1), game.State.Stack.Count));
    }

    [Fact]
    public void Radioactive_Spider_bites_its_way_to_a_Spider_Hero()
    {
        var game = Start(new Do("Spider|Hero|Both"));
        var it = Play(game, "Radioactive Spider", "{G}");
        Assert.Equal("Reach,Deathtouch", Abilities(game, it, "Reach", "Deathtouch"));
        ObjectId[] library = [Top(game, Creature("Spider", type: "Spider")), Top(game, Creature("Hero", type: "Hero")), Top(game, Creature("Both") with { Subtypes = ["Spider", "Hero"] })];
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, "Library,Library,Hand"), (In(game, it), Zones(game, library)));
    }

    [Fact]
    public void Shao_Jun_leaps_in_your_turn_and_throws_darts_with_two_artifacts()
    {
        var game = Start();
        var it = Play(game, "Shao Jun", "{1}{U}{R}");
        Assert.Equal("Flying,FirstStrike", Abilities(game, it, "Flying", "FirstStrike"));
        var rock = Put(game, Rock(), P0);
        Put(game, Rock(), P1);
        Assert.False(Offered(game, it));
        var golem = Cast(game, Thing("Golem", "{2}", "Artifact", "Creature"));
        Turn(game, P1);
        Assert.Equal("", Abilities(game, it, "Flying", "FirstStrike"));
        Pay(game, it);
        Assert.Equal((19, 20, true, true, false), (Life(game, P1), Life(game), Tapped(game, rock), Tapped(game, golem), Tapped(game, it)));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(3, 2, 2)]
    [InlineData(1, 4, 1)]
    public void Necron_Overlord_marches_with_as_many_artifacts_as_mana(int rocks, int mana, int lost)
    {
        var game = Start();
        var it = Play(game, "Necron Overlord", "{2}{B}{B}");
        var mine = Enumerable.Range(0, rocks).Select(_ => Put(game, Rock(), P0)).ToArray();
        Pay(game, it, $"{{{mana}}}{{T}}", x: true, left: mana - lost);
        Assert.Equal((20 - lost, lost), (Life(game, P1), Spent(game, mine)));
    }

    [Fact]
    public void Belisarius_Cawl_founds_a_chapter_with_two_other_artifacts()
    {
        var game = Start();
        var it = Play(game, "Belisarius Cawl", "{2}{W}{U}");
        var one = Put(game, Rock(), P0);
        Assert.False(Offered(game, it, text: "create"));
        var two = Put(game, Rock(), P0);
        Pay(game, it, "{T}", "create");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2 White Creature Astartes Warrior", true, true, true), (Looks(game, token), Has(game, token, "Vigilance"), Tapped(game, one), Tapped(game, two)));
    }

    [Theory]
    [InlineData(2, "Hand,Library,Library", 2)]
    [InlineData(1, "Library,Library,Library", 1)]
    public void Belisarius_Cawl_looks_as_deep_as_the_creatures_tapped(int x, string zones, int tapped)
    {
        var game = Start(new Do("Bear|Rock|Deep", number: x));
        var it = Put(game, "Belisarius Cawl");
        ObjectId[] library = [Top(game, Rock("Deep")), Top(game, Rock()), Top(game, Creature("Bear"))];
        ObjectId[] fresh = [Cast(game, Creature("One")), Cast(game, Creature("Two"))];
        Pay(game, it, "{T}", "look at the top");
        Assert.Equal((zones, tapped), (Zones(game, library[1], library[0], library[2]), Spent(game, fresh)));
        Assert.Equal((library[2 - x], library[2]), (game.P0().Library[0], game.P0().Library[^1]));
    }

    [Fact]
    public void The_Blackstaff_of_Waterdeep_keeps_a_statue_walking_while_it_stays_tapped()
    {
        var game = Start(new Do("Token|Theirs|Statue", "Untap The Blackstaff"));
        var it = Play(game, "The Blackstaff of Waterdeep", "{U}");
        Token(game, Rock("Token"));
        Put(game, Rock("Theirs"), P1);
        Assert.False(Offered(game, it, "{1}{U}"));
        var statue = Put(game, Rock("Statue"), P0);
        OnlyAsASorcery(game, it, "{1}{U}");
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal("4/4 Colorless Artifact Creature", Looks(game, statue));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, "4/4 Colorless Artifact Creature"), (Tapped(game, it), Looks(game, statue)));
        Answers(game, new Do());
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, "Colorless Artifact"), (Tapped(game, it), Looks(game, statue)));
    }

    [Fact]
    public void Duggan_investigates_and_punches_once()
    {
        var game = Start(new Do("Duggan, Private Detective|Foe"));
        Hold(game, Bear);
        Hold(game, Bear);
        var it = Play(game, "Duggan, Private Detective", "{2}{G}{U}");
        var foe = Foe(game, 1, 9);
        Assert.Equal(("2/2", 1), (PT(game, it), Tokens(game).Count(x => x.Card.Name == "Clue")));
        Pay(game, it, "{1}{G}{T}");
        Assert.Equal(4, Damage(game, foe));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.False(Offered(game, it, "{1}{G}"));
        Attackers(game, it);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Fifty_Feet_of_Rope_climbs_ties_and_rappels()
    {
        var game = Start(new Do("Foe|Wall"));
        var (wall, foe, mine) = (Foe(game, 0, 4, "Wall", "Wall"), Foe(game), Mine(game));
        var it = Play(game, "Fifty Feet of Rope", "{1}");
        OnlyAsASorcery(game, it, "{4}", "venture");
        Pay(game, it, "{T}", "block");
        Attackers(game, mine);
        Assert.Equal("Foe", Blockers(game, (wall, mine), (foe, mine)));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Tap(game, foe, wall);
        Pay(game, it, "{3}{T}", "untap");
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, wall)));
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
        Turn(game, P0, Step.Untap);
        Begin(game, Step.Main1);
        Pay(game, it, "{4}{T}", "venture");
        Assert.Equal(1, game.P0().DungeonRoom);
    }

    [Fact]
    public void Convergence_of_Dominion_mills_three_and_makes_nothing_cheaper_without_a_commander()
    {
        var game = Start();
        var it = Play(game, "Convergence of Dominion", "{3}");
        Pay(game, it, "{3}{T}");
        Assert.Equal((3, 0), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
        Pay(game, Bury(game, Named("Chronomancer")), "{2}{B}");
    }

    [Fact]
    public void Daily_Bugle_Building_makes_mana_and_smears_a_legend()
    {
        var game = Start(new Do("Bear|Legend"));
        var it = PlayLand(game, "Daily Bugle Building");
        Assert.Equal("C", TapsFor(game, it));
        Mine(game, name: "Bear");
        Assert.False(Offered(game, it, "{1}", "menace"));
        var legend = Put(game, Legend(), P0);
        OnlyAsASorcery(game, it, "{1}", "menace");
        Pay(game, it, "{1}{T}", "menace");
        Assert.True(Has(game, legend, "Menace"));
        Turn(game, P1);
        Assert.False(Has(game, legend, "Menace"));
        game.Emit(new Untapped(it));
        Pool(game, "{1}");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is TapForMana { Color: Color.Red } t && t.Source == it || x is ActivateAbility a && a.Source == it && a.Text.Contains("any color")), P0);
        Assert.Equal(1, game.P0().Pool.Total);
        Assert.Contains(Colors.All, x => game.P0().Pool.Of(x) == 1);
    }

    [Fact]
    public void Guy_in_the_Chair_makes_any_mana_and_helps_a_spider()
    {
        var game = Start(new Do("Bear|Spidey"));
        var it = Play(game, "Guy in the Chair", "{2}{G}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Mine(game, name: "Bear");
        Assert.False(Offered(game, it, "{2}{G}", "counter"));
        var spider = Foe(game, name: "Spidey", type: "Spider");
        OnlyAsASorcery(game, it, "{2}{G}", "counter");
        Pay(game, it, "{2}{G}{T}", "counter");
        Assert.Equal(1, Counters(game, spider));
    }

    [Theory]
    [InlineData(true, "Graveyard", 1)]
    [InlineData(false, "Hand", 1)]
    public void Rydia_turns_a_card_over_for_a_land(bool yes, string held, int hand)
    {
        var game = Start(new Do("Held", yes: yes));
        Play(game, "Rydia, Summoner of Mist", "{R}{G}");
        PlayLand(game, "Forest");
        Assert.Equal(0, Hand(game));
        var card = Hold(game, Rock("Held"));
        Put(game, "Forest", P1);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, card));
        Put(game, "Forest");
        Settle(game);
        Assert.Equal((held, hand, yes ? 39 : 40), (In(game, card).ToString(), Hand(game), Library(game)));
    }

    [Fact]
    public void Rydia_summons_a_saga_of_value_X_that_is_exiled_in_the_end()
    {
        var game = Start(new Do("Teachings of the Kirin // Kirin-Touched Orochi|History of Benalia", number: 3));
        var it = Put(game, "Rydia, Summoner of Mist");
        var (saga, other) = (Bury(game, Named("History of Benalia")), Bury(game, Named("Teachings of the Kirin // Kirin-Touched Orochi")));
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}{T}", x: true);
        Assert.Equal(("Battlefield,Graveyard", 1, true, 1), (Zones(game, saga, other), Counters(game, saga, "finality"), Has(game, saga, "Haste"), Tokens(game).Count));
        Turn(game, P1);
        Assert.False(Has(game, saga, "Haste"));
        Dies(game, saga);
        Assert.Equal(Zone.Exile, In(game, saga));
    }

    [Fact]
    public void Half_Elf_Monk_stuns_a_creature()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Half-Elf Monk", "{3}{W}");
        Attackers(game, it);
        Assert.False(Tapped(game, it));
        Pay(game, it, "{1}{W}{T}");
        Assert.True(Tapped(game, foe));
    }

    /// <summary>Casts a creature that boasts, attacks with it and boasts: not before the attack, only once, and not in a turn without an attack.</summary>
    static ObjectId Boasts(Game game, string name, string mana, string cost)
    {
        var it = Play(game, name, mana);
        Assert.False(Offered(game, it, cost));
        Assert.Equal(name, Attackers(game, it));
        Pay(game, it, cost);
        Assert.False(Offered(game, it, cost));
        return it;
    }

    static void BoastsAgain(Game game, ObjectId it, string cost)
    {
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.False(Offered(game, it, cost));
        Attackers(game, it);
        Assert.True(Offered(game, it, cost));
    }

    [Fact]
    public void Draugr_Recruiter_boasts_of_the_dead()
    {
        var game = Start(new Do("Theirs|Rock|Dead"));
        ObjectId[] dead = [Bury(game, Creature("Dead")), Bury(game, Rock()), Bury(game, Creature("Theirs"), P1), Bury(game, Creature("Dead"))];
        var it = Boasts(game, "Draugr Recruiter", "{3}{B}", "{3}{B}");
        Assert.Equal("Hand,Graveyard,Graveyard,Graveyard", Zones(game, dead));
        BoastsAgain(game, it, "{3}{B}");
    }

    [Fact]
    public void Displacer_Beast_ventures_and_slips_back_to_the_hand()
    {
        var game = Start();
        var it = Play(game, "Displacer Beast", "{2}{U}");
        Assert.Equal(1, game.P0().DungeonRoom);
        Pay(game, it, "{3}{U}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Guild_Thief_grows_by_hits_that_cunning_lets_through()
    {
        var game = Start();
        var it = Play(game, "Guild Thief", "{1}{U}");
        var foe = Foe(game, 0, 9);
        Fight(game, [it], (foe, it));
        Assert.Equal(0, Counters(game, it));
        Turn(game, P0, Step.Untap);
        Pay(game, it, "{3}{U}");
        Fight(game, [it], (foe, it));
        Assert.Equal((1, 19), (Counters(game, it), Life(game, P1)));
        Turn(game, P0, Step.Untap);
        Fight(game, [it], (foe, it));
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Hagi_Mob_boasts_with_a_stone()
    {
        var game = Start(new Do("Foe|P1"));
        var foe = Foe(game, 1, 1);
        var it = Boasts(game, "Hagi Mob", "{4}{R}", "{1}{R}");
        Assert.Equal((Zone.Graveyard, 20), (In(game, foe), Life(game, P1)));
        BoastsAgain(game, it, "{1}{R}");
        Pay(game, it, "{1}{R}");
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Bhaals_Invoker_scorches_each_opponent()
    {
        var game = Start();
        var it = Play(game, "Bhaal's Invoker", "{2}{R}");
        Pay(game, it, "{8}");
        Pay(game, it, "{8}");
        Assert.Equal((20, 12), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Tymoras_Invoker_draws_two()
    {
        var game = Start();
        Pay(game, Play(game, "Tymora's Invoker", "{1}{U}"), "{8}");
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Reptil_becomes_one_dinosaur_and_then_another()
    {
        var game = Start();
        var it = Play(game, "Reptil, Dinomorpher", "{G}");
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{3}", "3/5");
        Assert.Equal(("4/6 Green Creature Dinosaur Hero", "Reach,Vigilance"), (Looks(game, it), Abilities(game, it, "Reach", "Vigilance", "Trample")));
        Pay(game, it, "{6}", "6/6");
        Assert.Equal(("7/7 Green Creature Dinosaur Hero", "Reach,Vigilance,Trample"), (Looks(game, it), Abilities(game, it, "Reach", "Vigilance", "Trample")));
        Turn(game, P1);
        Assert.Equal(("2/3 Green Creature Hero Human", ""), (Looks(game, it), Abilities(game, it, "Reach", "Vigilance", "Trample")));
    }

    [Fact]
    public void Robe_of_Stars_phases_out_with_its_wearer()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Robe of Stars", "{1}{W}");
        Pay(game, it, "{1}", "equip");
        Assert.Equal("2/5", PT(game, mine));
        Pay(game, it, "{1}{W}", "phase");
        Assert.Equal((true, true), (game.State.Object(mine).PhasedOut, game.State.Object(it).PhasedOut));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, true), (game.State.Object(mine).PhasedOut, game.State.Object(it).PhasedOut));
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, false, "2/5"), (game.State.Object(mine).PhasedOut, game.State.Object(it).PhasedOut, PT(game, mine)));
    }

    [Fact]
    public void Blink_Dog_blinks_out_of_combat_until_your_turn()
    {
        var game = Start();
        var it = Play(game, "Blink Dog", "{2}{W}");
        var foe = Foe(game);
        Fight(game, [it]);
        Assert.Equal(18, Life(game, P1));
        Turn(game, P0, Step.Untap);
        Attackers(game, it);
        Blockers(game, (foe, it));
        Pay(game, it, "{3}{W}");
        Assert.True(game.State.Object(it).PhasedOut);
        Combat(game, Step.CombatDamage, []);
        Turn(game, P1, Step.Untap);
        Assert.True(game.State.Object(it).PhasedOut);
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, Zone.Battlefield, 0), (game.State.Object(it).PhasedOut, In(game, it), Damage(game, foe)));
    }

    [Fact]
    public void Towering_Viewpoint_lets_a_creature_leap()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Towering Viewpoint", "{2}");
        Assert.Equal("Defender,Reach", Abilities(game, it, "Defender", "Reach"));
        Pay(game, it, "{3}");
        Assert.Equal((true, false), (Has(game, mine, "Flying"), Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Fact]
    public void Battershield_Warrior_boasts_for_all_your_creatures()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Boasts(game, "Battershield Warrior", "{2}{W}", "{1}{W}");
        Assert.Equal("3/3 3/3 2/2", $"{PT(game, it)} {PT(game, mine)} {PT(game, foe)}");
        BoastsAgain(game, it, "{1}{W}");
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Fearless_Pup_boasts_and_bites_first()
    {
        var game = Start();
        var it = Boasts(game, "Fearless Pup", "{R}", "{2}{R}");
        Assert.Equal(("3/1", true), (PT(game, it), Has(game, it, "FirstStrike")));
        BoastsAgain(game, it, "{2}{R}");
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Horizon_Seeker_boasts_of_a_basic_land()
    {
        var game = Start(new Do("Reliquary Tower|Bear|Swamp"));
        ObjectId[] library = [Top(game, "Reliquary Tower"), Top(game, Creature("Bear")), Top(game, "Swamp")];
        var it = Boasts(game, "Horizon Seeker", "{2}{G}", "{1}{G}");
        Assert.Equal("Library,Library,Hand", Zones(game, library));
        BoastsAgain(game, it, "{1}{G}");
    }

    [Fact]
    public void Silvanuss_Invoker_wakes_a_land()
    {
        var game = Start(new Do("Island|Forest"));
        var it = Play(game, "Silvanus's Invoker", "{2}{G}");
        Put(game, "Island", P1);
        var land = PlayLand(game, "Forest");
        Tap(game, land);
        Pay(game, it, "{8}");
        Assert.Equal((false, "8/8 Colorless Creature Land Elemental Forest", "Trample,Haste"), (Tapped(game, land), Looks(game, land), Abilities(game, land, "Trample", "Haste")));
        Assert.Equal("Forest", Attackers(game, land));
        Turn(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, land));
    }

    [Fact]
    public void Zygon_Infiltrator_copies_whom_it_stuns_until_that_one_wakes()
    {
        var game = Start(new Do("Zygon Infiltrator|Original"));
        var it = Play(game, "Zygon Infiltrator", "{2}{U}");
        Assert.False(Offered(game, it, "{2}{U}"));
        var foe = Put(game, Creature("Original", 1, 6, "Turtle", "{G}") with { Keywords = ["Reach"] }, P1);
        OnlyAsASorcery(game, it, "{2}{U}");
        Pay(game, it, "{2}{U}");
        string Name() => game.State.Object(it).Card.Name;
        Assert.Equal((true, 1, "1/6 Green Creature Turtle", "Original"), (Tapped(game, foe), Counters(game, foe, "stun"), Looks(game, it), Name()));
        Assert.True(Has(game, it, "Reach"));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, 0, "Original"), (Tapped(game, foe), Counters(game, foe, "stun"), Name()));
        Turn(game, P1, Step.Untap);
        Assert.Equal((false, "Zygon Infiltrator", "3/2 Blue Creature Alien Shapeshifter Soldier"), (Tapped(game, foe), Name(), Looks(game, it)));
    }

    [Fact]
    public void Tuskeri_Firewalker_boasts_of_a_card_to_play_this_turn()
    {
        var game = Start();
        ObjectId[] top = [Top(game, Thing("Second", "{R}", "Instant")), Top(game, Thing("First", "{R}", "Instant"))];
        var it = Boasts(game, "Tuskeri Firewalker", "{2}{R}", "{1}");
        Assert.Equal(("Library,Exile", true), (Zones(game, top), CanCast(game, top[1])));
        Assert.False(CanCast(game, top[1], P1));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, top[1]));
        BoastsAgain(game, it, "{1}");
    }

    [Fact]
    public void Duskwielder_boasts_a_life_away()
    {
        var game = Start();
        var it = Boasts(game, "Duskwielder", "{B}", "{1}");
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        BoastsAgain(game, it, "{1}");
    }

    [Theory]
    [InlineData("Mine|Other", "4/4 4/4 2/2")]
    [InlineData("Other", "2/2 4/4 2/2")]
    public void Banes_Invoker_lifts_up_to_two(string wants, string sizes)
    {
        var game = Start(new Do(wants, few: true));
        ObjectId[] all = [Mine(game), Mine(game, name: "Other"), Mine(game, name: "Third")];
        Pay(game, Play(game, "Bane's Invoker", "{1}{W}"), "{8}");
        Assert.Equal((sizes, sizes.Split("4/4").Length - 1), (string.Join(" ", all.Select(x => PT(game, x))), all.Count(x => Has(game, x, "Flying"))));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, all[1]), Has(game, all[1], "Flying")));
    }

    [Fact]
    public void Myrkuls_Invoker_arms_your_creatures_with_menace()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Play(game, "Myrkul's Invoker", "{2}{B}")];
        string Now() => string.Join(" ", all.Select(x => PT(game, x) + (Has(game, x, "Menace") ? "!" : "")));
        Pay(game, all[2], "{8}");
        var late = Mine(game);
        Assert.Equal(("4/2! 2/2 4/3!", "2/2"), (Now(), PT(game, late)));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/3", Now());
    }

    [Fact]
    public void Miles_Morales_strengthens_two_and_becomes_the_Ultimate_Spider_Man()
    {
        var game = Start(new Do("Mine|Spider", few: true));
        var (mine, spider, foe) = (Mine(game), Mine(game, name: "Spider", type: "Spider"), Put(game, Legend("Theirs"), P1));
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Miles Morales // Ultimate Spider-Man", "{1}{G}");
        Assert.Equal((1, 1, 0), (Counters(game, mine), Counters(game, spider), Counters(game, it)));
        OnlyAsASorcery(game, it, "{3}{R}{G}{W}");
        Pay(game, it, "{3}{R}{G}{W}");
        Assert.Equal(("4/3 White Red Green Creature Hero Human Spider", "FirstStrike,Haste"), (Looks(game, it), Abilities(game, it, "FirstStrike", "Haste", "Hexproof")));
        Pay(game, it, "{2}");
        Assert.Equal(("5/4 Colorless Creature Hero Human Spider", true), (Looks(game, it), Has(game, it, "Hexproof")));
        Count(game, it, "charge", 3);
        Attackers(game, mine);
        Assert.Equal((2, 6, 2, 1, 1), (Counters(game, it), Counters(game, it, "charge"), Counters(game, spider), Counters(game, mine), Counters(game, foe)));
        Turn(game, P1);
        Assert.Equal(("6/5 White Red Green Creature Hero Human Spider", false), (Looks(game, it), Has(game, it, "Hexproof")));
        Attackers(game, foe);
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Axgard_Braggart_boasts_up_from_the_ground_and_grows()
    {
        var game = Start();
        var it = Boasts(game, "Axgard Braggart", "{3}{W}", "{1}{W}");
        Assert.Equal((false, 1), (Tapped(game, it), Counters(game, it)));
        BoastsAgain(game, it, "{1}{W}");
    }

    [Fact]
    public void Flatman_folds_over()
    {
        var game = Start();
        var it = Play(game, "Flatman", "{3}{G}");
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{2}{G}");
        Assert.Equal("11/2", PT(game, it));
        Pay(game, it, "{2}{G}");
        Assert.Equal("2/11", PT(game, it));
        Pay(game, it, "{2}{G}");
        Turn(game, P1);
        Assert.Equal("2/11", PT(game, it));
    }

    [Fact]
    public void Goldmaw_Champion_boasts_a_creature_down()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Boasts(game, "Goldmaw Champion", "{2}{W}", "{1}{W}");
        Assert.True(Tapped(game, foe));
        BoastsAgain(game, it, "{1}{W}");
    }

    [Fact]
    public void Stirring_Bard_takes_the_initiative_and_inspires()
    {
        var game = Start(new Do("Fresh"));
        var it = Play(game, "Stirring Bard", "{3}{R}");
        Assert.Equal((P0, 1, true), (game.State.Initiative, game.P0().DungeonRoom, Has(game, it, "Defender")));
        var fresh = Cast(game, Creature("Fresh"));
        Pay(game, it, "{T}");
        Assert.Equal("Menace,Haste", Abilities(game, fresh, "Menace", "Haste"));
        Assert.Equal("Fresh", Attackers(game, fresh));
        Turn(game, P1);
        Assert.Equal("", Abilities(game, fresh, "Menace", "Haste"));
    }

    [Fact]
    public void Red_Death_goads_for_a_red_mana_and_their_card()
    {
        var game = Start(new Do("Mine|Foe"));
        Mine(game);
        var it = Play(game, "Red Death, Shipwrecker", "{U}{R}");
        Assert.False(Offered(game, it));
        Foe(game);
        Pay(game, it, "{T}", settle: false);
        Assert.Single(game.State.Stack);
        ResolveTop(game);
        Assert.Equal((1, 1, 1, 0), (game.P0().Pool.Of(Color.Red), game.P0().Pool.Total, Hand(game, P1), Hand(game)));
        Turn(game, P1);
        Assert.Equal("Foe", Attackers(game));
    }

    [Fact]
    public void Nimbleclaw_Adept_untaps_two_others_once_a_turn()
    {
        var game = Start(new Do("Nimbleclaw Adept|Mine|Island"));
        var it = Play(game, "Nimbleclaw Adept", "{3}{U}");
        var (mine, land, third) = (Mine(game), Put(game, "Island"), Put(game, "Swamp"));
        Tap(game, mine, land, third);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal("False False True True", string.Join(" ", new[] { mine, land, third, it }.Select(x => Tapped(game, x))));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        Turn(game, P0);
        Begin(game, Step.Main1);
        Assert.True(Offered(game, it));
    }

    [Theory]
    [InlineData("mine", true)]
    [InlineData("theirs", true)]
    [InlineData("rock", false)]
    [InlineData("last turn", false)]
    public void Grim_Wanderer_comes_only_after_a_death(string died, bool castable)
    {
        var game = Start();
        var it = Hold(game, Named("Grim Wanderer"));
        Assert.False(CanCast(game, it));
        Dies(game, died switch { "theirs" => Foe(game), "rock" => Put(game, Rock(), P0), _ => Mine(game) });
        if (died == "last turn") Turn(game, P1);
        else Begin(game, Step.Upkeep, P1);
        Assert.Equal(castable, Castable(game, it, "{1}{B}"));
        if (castable) Assert.Equal("5/3", PT(game, Play(game, "Grim Wanderer", "{1}{B}")));
    }

    [Fact]
    public void Circle_of_the_Moon_Druid_is_a_bear_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Circle of the Moon Druid", "{2}{G}");
        Count(game, it, "+1/+1", 1);
        Assert.Equal("5/3 Green Creature Bear", Looks(game, it));
        Turn(game, P1);
        Assert.Equal("3/5 Green Creature Druid Elf Human", Looks(game, it));
    }

    [Theory]
    [InlineData("Foe", "7/2", Zone.Exile)]
    [InlineData("nobody", "2/2", Zone.Battlefield)]
    public void DrachNyen_strikes_with_the_power_of_what_it_exiled(string exiles, string size, Zone zone)
    {
        var game = Start(new Do(exiles, few: true));
        var foe = Foe(game, 5, 1);
        var it = Play(game, "Drach'Nyen", "{4}{B}{R}");
        Assert.Equal(zone, In(game, foe));
        var mine = Mine(game);
        Pay(game, it, "{2}");
        Assert.Equal((size, true), (PT(game, mine), Has(game, mine, "Menace")));
    }

    [Fact]
    public void Dark_Knights_Greatsword_comes_with_a_hero_and_is_taken_up_for_life_once_a_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Dark Knight's Greatsword", "{2}{B}");
        var hero = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("4/1 Colorless Creature Hero Knight", 20), (Looks(game, hero), Life(game)));
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal(("5/2 Green Creature Bear Knight", "1/1 Colorless Creature Hero", 17), (Looks(game, mine), Looks(game, hero), Life(game)));
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Begin(game, Step.Main1);
        Assert.True(Offered(game, it));
        game.Emit(new LifeChanged(P0, 2 - Life(game), "test"));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Spider_Woman_has_their_artifacts_and_creatures_enter_tapped()
    {
        var game = Start();
        var it = Play(game, "Spider-Woman, Stunning Savior", "{1}{U}");
        Assert.True(Has(game, it, "Flying"));
        Turn(game, P1);
        Begin(game, Step.Main1, P1);
        ObjectId[] all = [Cast(game, Bear, P1), Cast(game, Rock(), P1), Cast(game, Thing("Shrine", "{1}", "Enchantment"), P1), Put(game, "Plains", P1), Put(game, Bear, P0), Token(game, Bear, P1)];
        Assert.Equal("True True False False False True", string.Join(" ", all.Select(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 0)]
    public void Sautekh_Immortal_counts_this_turns_dead(bool lastTurn, int counters)
    {
        var game = Start();
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Dies(game, Token(game, Bear));
        Dies(game, Put(game, Rock(), P0));
        if (lastTurn) Turn(game, P1);
        Begin(game, Step.Upkeep, P1);
        var it = Play(game, "Sautekh Immortal", "{2}{B}");
        Assert.Equal(counters, Counters(game, it));
        Dies(game, Mine(game));
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Plague_Drone_turns_their_life_gain_into_loss()
    {
        var game = Start();
        var it = Play(game, "Plague Drone", "{3}{B}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, "Revitalize", P1);
        Cast(game, "Revitalize");
        Assert.Equal((23, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Kharn_goes_over_to_whom_he_is_fighting()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "Khârn the Betrayer", "{3}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal(("Khârn the Betrayer", "Foe"), (Attackers(game), Blockers(game, (foe, it))));
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal((P1, 0, Zone.Graveyard, 2, 0), (Whose(game, it), Damage(game, it), In(game, foe), Hand(game), Hand(game, P1)));
        Hit(game, mine, it, 3);
        Assert.Equal((P0, 0, 2, 2), (Whose(game, it), Damage(game, it), Hand(game), Hand(game, P1)));
        foe = Foe(game, 1, 1);
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Attackers(game, foe);
        Assert.Equal("Khârn the Betrayer", Blockers(game));
        Dies(game, it);
        Assert.Equal((4, 2), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Kharn_stolen_for_a_turn_pays_each_who_loses_him()
    {
        var game = Start(new Do("Khârn the Betrayer"), new Do("Khârn the Betrayer"));
        Put(game, "Khârn the Betrayer");
        Turn(game, P1);
        Begin(game, Step.Main1, P1);
        Cast(game, "Act of Treason", P1);
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0);
        Settle(game);
        Assert.Equal((2, 2), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Duplicity_taken_by_another_buries_its_five_cards()
    {
        var game = Start(new Do(), new Do("Duplicity"));
        Cast(game, "Duplicity");
        Assert.Equal((5, 0), (game.P0().ZoneList(Zone.Exile).Count, game.P0().Graveyard.Count));
        Turn(game, P1);
        Begin(game, Step.Main1, P1);
        Cast(game, "Confiscate", P1);
        Assert.Equal((0, 5), (game.P0().ZoneList(Zone.Exile).Count, game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void Hexmark_Destroyer_takes_six_to_block(int blockers)
    {
        var game = Start();
        var it = Play(game, "Hexmark Destroyer", "{4}{B}{B}");
        var foes = Enumerable.Range(0, blockers).Select(_ => Foe(game)).ToArray();
        Attackers(game, it);
        Assert.Equal(blockers == 6 ? 6 : 0, Blockers(game, [.. foes.Select(x => (x, it))]).Split(',').Count(x => x == "Foe"));
        Dies(game, it);
        Begin(game, Step.Main2);
        Pay(game, it, "{4}{B}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        game.MoveToZone(it, Zone.Hand);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Magnus_the_Red_casts_for_less_with_tokens_and_makes_spawn()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Magnus the Red", "{3}{U}{R}");
        Assert.True(Has(game, it, "Flying"));
        Token(game, Bear);
        Token(game, Rock());
        Token(game, Bear, P1);
        Mine(game);
        bool Can(string type, string mana) => Castable(game, Hold(game, Thing("Spell", "{3}{R}", type)), mana);
        Assert.Equal((true, false, true, false), (Can("Instant", "{2}{R}"), Can("Instant", "{1}{R}"), Can("Sorcery", "{2}{R}"), Can("Artifact", "{2}{R}")));
        Fight(game, [it]);
        Assert.Equal("3/3 Red Creature Spawn", Looks(game, Tokens(game).Single(x => x.Card.Name == "Spawn").Id));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(3, Tokens(game).Count);
        Begin(game, Step.Main2);
        Assert.Equal((true, false), (Can("Sorcery", "{1}{R}"), Can("Sorcery", "{R}")));
    }

    [Fact]
    public void Herald_of_Slaanesh_calls_demons_cheaply_and_in_haste()
    {
        var game = Start();
        var it = Play(game, "Herald of Slaanesh", "{2}{R}");
        bool Can(string type, string mana) => Castable(game, Hold(game, Creature("Card", type: type, cost: "{3}{B}")), mana);
        Assert.Equal((true, false, false), (Can("Demon", "{1}{B}"), Can("Demon", "{B}"), Can("Bear", "{2}{B}")));
        Assert.Equal((true, false, false, false), (Has(game, Mine(game, type: "Demon"), "Haste"), Has(game, Mine(game), "Haste"), Has(game, Foe(game, type: "Demon"), "Haste"), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Alisaie_Leveilleur_has_a_player_fetch_Alphinaud(string who)
    {
        var game = Start(new Do(who + "|Alphinaud Leveilleur"), new Do("Alphinaud Leveilleur"));
        ObjectId[] twins = [Top(game, "Alphinaud Leveilleur"), Top(game, "Alphinaud Leveilleur", P1)];
        var it = Play(game, "Alisaie Leveilleur", "{2}{W}");
        Assert.Equal((who == "P0" ? "Hand,Library" : "Library,Hand", true), (Zones(game, twins), Has(game, it, "FirstStrike")));
    }

    [Fact]
    public void Alisaie_Leveilleur_makes_the_second_spell_of_a_turn_cheaper()
    {
        var game = Start();
        Play(game, "Alisaie Leveilleur", "{2}{W}");
        var card = Hold(game, Rock(cost: "{3}"));
        Assert.Equal((true, false), (Castable(game, card, "{1}"), Castable(game, card, "")));
        Cast(game, Rock());
        Assert.Equal((true, false), (Castable(game, card, "{3}"), Castable(game, card, "{2}")));
        Turn(game, P1);
        Turn(game, P0);
        Begin(game, Step.Main1);
        Assert.False(Castable(game, card, "{2}"));
        Turn(game, P1);
        Begin(game, Step.Main1, P1);
        Cast(game, Rock(), P1);
        Assert.False(Castable(game, Hold(game, Rock("Late", "{3}"), P1), "{1}", P1));
    }

    [Fact]
    public void Nexos_has_basic_lands_give_two_for_costs_with_X()
    {
        var game = Start(new Do(number: 9));
        Play(game, "Nexos", "{1}{G}");
        Put(game, "Forest");
        var (tower, rock) = (Put(game, "Reliquary Tower"), Hold(game, Rock(cost: "{3}")));
        Assert.False(Castable(game, rock, ""));
        Assert.True(Castable(game, rock, "{1}"));
        var it = Hold(game, Named("Phyrexian Marauder"));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal(3, Counters(game, it));
        Assert.Equal("C", TapsFor(game, tower));
    }

    [Fact]
    public void Bloodcrusher_of_Khorne_has_the_others_trample()
    {
        var game = Start();
        var it = Play(game, "Bloodcrusher of Khorne", "{3}{R}");
        Assert.Equal((true, true, false), (Has(game, it, "Trample"), Has(game, Mine(game), "Trample"), Has(game, Foe(game), "Trample")));
    }

    [Fact]
    public void Barbara_Wright_reads_ahead_in_your_sagas()
    {
        var game = Start(new Do(number: 2), new Do(number: 3));
        Play(game, "Barbara Wright", "{1}{W}");
        var knight = Mine(game, type: "Knight");
        var saga = Cast(game, "History of Benalia");
        Assert.Equal((2, 1, "2/2"), (Counters(game, saga, "lore"), Tokens(game).Count, PT(game, knight)));
        Answers(game, new Do(number: 3));
        saga = Cast(game, "History of Benalia");
        Assert.Equal((Zone.Graveyard, 1, "4/3"), (In(game, saga), Tokens(game).Count, PT(game, knight)));
        Turn(game, P1);
        Begin(game, Step.Main1, P1);
        saga = Cast(game, "History of Benalia", P1);
        Assert.Equal((1, 1), (Counters(game, saga, "lore"), Tokens(game, P1).Count));
    }
}
