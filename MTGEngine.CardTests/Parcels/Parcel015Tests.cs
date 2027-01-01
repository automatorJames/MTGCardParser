namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 015: activated abilities that cost mana alone and do two things, or one that lasts.</summary>
public sealed class Parcel015Tests : CardPlay
{
    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants, PlayerId? who = null, string says = null, bool yes = true, bool few = false, int? number = null)
    {
        var agent = new Do(wants, null, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    /// <summary>Takes the earliest of these options where several are named, such as the order of cards; else answers as another does.</summary>
    sealed class Ranks(string options, IDecisionMaker rest) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && options.Split('|').FirstOrDefault(x => one.Options.Contains(x)) is { } first ? DecisionResponse.Choose(one.Options.IndexOf(first)) : rest.Decide(state, decision);
    }

    static ObjectId Mine(Game game, int power = 3, int toughness = 4, string type = "Bear", string cost = "{1}{G}", string name = "Mine", params string[] has) =>
        Put(game, Creature(name, power, toughness, type, cost) with { Keywords = [.. has] }, P0);

    static ObjectId Foe(Game game, int power = 4, int toughness = 5, string type = "Bear", string cost = "{1}{G}", string name = "Foe", params string[] has) =>
        Put(game, Creature(name, power, toughness, type, cost) with { Keywords = [.. has] }, P1);

    static CardDefinition Legend(string name, string cost) => Creature(name, 2, 2, "Bear", cost) with { Supertypes = ["Legendary"] };

    static ObjectId Shelf(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Library);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static ObjectId Hold(Game game, string card, PlayerId? who = null) => Put(game, card, who, Zone.Hand);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, string card, PlayerId? who = null) => Put(game, card, who, Zone.Graveyard);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Graveyard);

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>Lands put down tapped, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? owner = null)
    {
        ObjectId[] lands = [.. Enumerable.Range(0, count).Select(_ => Put(game, name, owner))];
        Tap(game, lands);
        return lands;
    }

    static void Go(Game game, Step step, params ObjectId[] attackers) => Combat(game, step, attackers);

    static bool Attacks(Game game, params ObjectId[] attackers)
    {
        Go(game, Step.BeginCombat, attackers);
        Go(game, Step.DeclareAttackers, attackers);
        return attackers.All(x => game.State.Object(x).Attacking);
    }

    /// <summary>Attackers declared and these blocks asked for; which happened, by the blockers' names.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "an attacker didn't attack"));
        return string.Join(" ", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    /// <summary>Combat goes on from its blocks to its end.</summary>
    static void Strike(Game game, params ObjectId[] attackers)
    {
        Go(game, Step.CombatDamage, attackers);
        Go(game, Step.EndCombat, attackers);
        game.Emit(new CombatEnded());
    }

    static string Made(Game game, PlayerId? of = null) => string.Join("|", Tokens(game, of).Select(x => $"{Looks(game, x.Id)} {string.Join(" ", Now(game, x.Id).Keywords.Order())}".Trim()));

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    /// <summary>Puts cards on top of a library so that the first named is the top one.</summary>
    static ObjectId[] Stack(Game game, PlayerId of, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, of)).ToArray().Reverse()];

    static ObjectId[] Stack(Game game, PlayerId of, params string[] cards) => Stack(game, of, [.. cards.Select(Named)]);

    static string Names(Game game, IEnumerable<ObjectId> cards) => string.Join(",", cards.Select(x => game.State.Object(x).Card.Name));

    static string OnTop(Game game, int cards, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(cards));

    static string AtBottom(Game game, int cards, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(cards).Select(x => game.State.Object(x).Card.Name).Order());

    static string Shown(Game game) => Names(game, game.Log.OfType<Revealed>().LastOrDefault(x => x.To is null)?.Objects ?? []);

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.Reverse().TakeWhile(x => x is not AbilityActivated).OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Name(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    static bool CanTurnUp(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
    }

    static CardDefinition Rock(string name = "Rock", string cost = "{1}") => Thing(name, cost, "Artifact");

    // ---- The next time ... would --------------------------------------------------------------------------------

    [Fact]
    public void Words_of_Waste_makes_your_next_draw_this_turn_a_discard_of_the_opponent()
    {
        var game = Start();
        Hold(game, "Shock", P1);
        Hold(game, "Shock", P1);
        var it = Play(game, "Words of Waste", "{2}{B}");
        Pay(game, it, "{1}");
        Cast(game, "Quick Study", P1);
        Assert.Equal("0:4", Hands(game));
        Cast(game, "Quick Study");
        Assert.Equal("1:3", Hands(game));
        Pay(game, it, "{1}");
        Next(game, P1);
        Cast(game, "Quick Study");
        Assert.Equal("3:3", Hands(game));
    }

    [Fact]
    public void Forcefield_lets_one_damage_through_of_an_unblocked_creature_and_has_no_hold_on_a_blocked_one()
    {
        var game = Start(new Do("Wurm|Foe"));
        var mine = Mine(game, 1, 1);
        var it = Play(game, "Forcefield", "{3}");
        var (foe, wurm) = (Foe(game, 5), Foe(game, 6, 6, name: "Wurm", has: "Trample"));
        Next(game, P1);
        Assert.Equal("Mine", Blocks(game, [foe, wurm], (mine, wurm)));
        Pay(game, it, "{1}");
        Hit(game, foe, P0, 2, combat: false);
        Assert.Equal(18, Life(game));
        Strike(game, foe, wurm);
        Assert.Equal(18 - 1 - 5, Life(game));
        Hit(game, foe, P0, 5);
        Assert.Equal(7, Life(game));
    }

    [Fact]
    public void Circle_of_Protection_Shadow_stops_the_next_damage_of_a_creature_with_shadow()
    {
        var game = Start(new Do("Foe|Shade"));
        var (foe, shade) = (Foe(game), Foe(game, 3, name: "Shade", has: "Shadow"));
        var it = Play(game, "Circle of Protection: Shadow", "{1}{W}");
        Pay(game, it, "{1}");
        Hit(game, foe, P0, 4);
        Hit(game, shade, P1, 1);
        Hit(game, shade, P0, 3, combat: false);
        Assert.Equal("16:19", Lives(game));
        Hit(game, shade, P0, 3);
        Assert.Equal(13, Life(game));
    }

    [Theory]
    [InlineData("{R}", 20)]
    [InlineData("{G}", 16)]
    public void Prismatic_Circle_stops_a_source_of_the_color_chosen(string cost, int life)
    {
        var game = Start(new Do(says: "Red"));
        var foe = Foe(game, cost: cost);
        var it = Play(game, "Prismatic Circle", "{2}{W}");
        Pay(game, it, "{1}");
        Hit(game, foe, P0, 4);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Prismatic_Circle_costs_one_more_each_upkeep()
    {
        var game = Start(new Do(says: "Red"));
        var it = Play(game, "Prismatic Circle", "{2}{W}");
        Pool(game, "{1}");
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, 0), (In(game, it), Counters(game, it, "age"), game.P0().Pool.Total));
        Pool(game, "{1}");
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("{B}", 20)]
    [InlineData("{R}", 20)]
    [InlineData("{W}{U}{G}", 16)]
    public void Greater_Realm_of_Preservation_stops_a_black_or_red_source(string cost, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: cost);
        var it = Play(game, "Greater Realm of Preservation", "{1}{W}");
        Pay(game, it, "{1}{W}");
        Hit(game, foe, P0, 4);
        Assert.Equal(life, Life(game));
        Hit(game, foe, P0, 4);
        Assert.Equal(life - 4, Life(game));
    }

    [Fact]
    public void Haazda_Shield_Mate_stops_a_spell_and_is_gone_when_its_upkeep_is_not_paid()
    {
        var game = Start(new Do("Lightning Bolt"), new Do("P0"));
        var it = Play(game, "Haazda Shield Mate", "{2}{W}");
        Cast(game, "Lightning Bolt", P1, settle: false);
        Pay(game, it, "{W}", settle: false);
        ResolveTop(game);
        Settle(game);
        Assert.Equal(20, Life(game));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(17, Life(game));
        Pool(game, "{W}{W}");
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), game.P0().Pool.Total));
        Pool(game, "{W}{G}");
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Circle_of_Solace_stops_the_next_damage_of_any_creature_of_the_chosen_type()
    {
        var game = Start(new Do(says: "Goblin"));
        var (foe, goblin) = (Foe(game), Foe(game, type: "Goblin", name: "Goblin"));
        var it = Play(game, "Circle of Solace", "{3}{W}");
        Pay(game, it, "{1}{W}");
        var late = Foe(game, type: "Goblin", name: "Late");
        Hit(game, foe, P0, 1);
        Assert.Equal(19, Life(game));
        Hit(game, late, P0, 4);
        Assert.Equal(19, Life(game));
        Hit(game, goblin, P0, 4);
        Assert.Equal(15, Life(game));
    }

    [Fact]
    public void Mercenaries_spare_whoever_paid_them()
    {
        var game = Start();
        var it = Play(game, "Mercenaries", "{3}{W}");
        Pay(game, it, "{3}");
        Hit(game, it, P1, 3);
        Assert.Equal(17, Life(game, P1));
        Pay(game, it, "{3}", by: P1);
        Hit(game, it, P1, 3);
        Assert.Equal(17, Life(game, P1));
        Hit(game, it, P1, 3);
        Hit(game, it, P0, 3);
        Assert.Equal("20:14", Lives(game));
    }

    // ---- The library --------------------------------------------------------------------------------------------

    [Fact]
    public void Aven_Windreader_reveals_the_top_card_of_the_target_player_and_leaves_it_there()
    {
        var game = Start(new Do("P1"));
        Top(game, "Shock", P1);
        Top(game, "Opt");
        var it = Play(game, "Aven Windreader", "{3}{U}{U}");
        Pay(game, it, "{1}{U}");
        Assert.Equal(("Shock", "Shock", "0:0", true), (Shown(game), OnTop(game, 1, P1), Hands(game), Has(game, it, "Flying")));
        Wants(game, "P0");
        Pay(game, it, "{1}{U}");
        Assert.Equal("Opt", Shown(game));
    }

    [Fact]
    public void Magitek_Infantry_fetches_another_and_they_strengthen_each_other()
    {
        var game = Start(new Do("Sol Ring|Magitek Infantry"));
        Put(game, "Sol Ring", P1);
        Shelf(game, Named("Sol Ring"));
        var other = Shelf(game, Named("Magitek Infantry"));
        var it = Play(game, "Magitek Infantry", "{W}");
        Assert.Equal("1/1", PT(game, it));
        Pay(game, it, "{2}{W}");
        Assert.Equal((Zone.Battlefield, true, "2/1 2/1", true), (In(game, other), Tapped(game, other), PTs(game, it, other), Shuffled(game)));
        Pay(game, it, "{2}{W}");
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0));
        Dies(game, other);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Sisay_grows_with_the_colors_of_your_legends_and_finds_one_of_less_mana_than_her_power()
    {
        var game = Start(new Do("Rite|Plain|Dear|Fit"));
        var it = Play(game, "Sisay, Weatherlight Captain", "{2}{W}");
        Put(game, Legend("Azorius", "{W}{U}"), P0);
        Put(game, Legend("Blue", "{U}"), P0);
        Put(game, Legend("Theirs", "{R}"), P1);
        Mine(game, cost: "{B}{R}");
        Settle(game);
        Assert.Equal("4/4", PT(game, it));
        var (dear, fit) = (Shelf(game, Legend("Dear", "{3}{G}")), Shelf(game, Legend("Fit", "{2}{G}")));
        Shelf(game, Creature("Plain"));
        Shelf(game, Thing("Rite", "{1}", "Sorcery") with { Supertypes = ["Legendary"] });
        Pay(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal((Zone.Library, Zone.Battlefield, "5/5", true), (In(game, dear), In(game, fit), PT(game, it), Shuffled(game)));
    }

    [Fact]
    public void Sliver_Overlord_finds_Slivers_and_takes_control_of_them_for_good()
    {
        var game = Start(new Do("Foe|Quick Sliver|Muscle Sliver"));
        Foe(game);
        var theirs = Put(game, "Muscle Sliver", P1);
        var card = Shelf(game, Named("Muscle Sliver"));
        Shelf(game, Creature("Foe"));
        var it = Play(game, "Sliver Overlord", "{W}{U}{B}{R}{G}");
        Pay(game, it, "{3}", "search");
        Assert.Equal((Zone.Hand, "Muscle Sliver", true, "8/8"), (In(game, card), Shown(game), Shuffled(game), PT(game, it)));
        Pay(game, it, "{3}", "gain control");
        Next(game, P1);
        Dies(game, it);
        Assert.Equal((P0, 1), (Whose(game, theirs), On(game, "Foe", P1)));
    }

    [Fact]
    public void Volatile_Chimera_has_nothing_to_copy_without_a_draft()
    {
        var game = Start();
        Dead(game, Bear);
        var it = Play(game, "Volatile Chimera", "{2}{R}");
        Pay(game, it, "{1}{R}");
        Assert.Equal(("Volatile Chimera", "3/2 Red Creature Chimera Elemental"), (Name(game, it), Looks(game, it)));
    }

    // ---- What becomes a creature --------------------------------------------------------------------------------

    [Fact]
    public void Faceless_Haven_is_a_creature_of_every_type_for_snow_mana_until_end_of_turn()
    {
        var game = Start();
        var it = PlayLand(game, "Faceless Haven");
        Assert.Equal(("C", "Colorless Land"), (TapsFor(game, it), Looks(game, it)));
        Tap(game, it);
        Put(game, "Snow-Covered Forest");
        Put(game, "Snow-Covered Island");
        Put(game, "Forest");
        Assert.False(Offered(game, it, "{9}"));
        Put(game, "Snow-Covered Forest");
        Pay(game, it, x: true);
        game.Emit(new Untapped(it));
        Assert.Equal(("4/3", true, "Colorless Creature Land"), (PT(game, it), Has(game, it, "Vigilance"), Looks(game, it)[4..]));
        Put(game, "Muscle Sliver");
        Put(game, "Goblin King");
        Assert.Equal("6/5", PT(game, it));
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Tapped && x.Card.Supertypes.Contains("Snow")));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Attacks(game, it));
        Assert.False(Tapped(game, it));
        Next(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Fact]
    public void Soulstone_Sanctuary_becomes_a_creature_of_every_type_for_good()
    {
        var game = Start();
        var it = PlayLand(game, "Soulstone Sanctuary");
        Assert.Equal(("C", "Colorless Land"), (TapsFor(game, it), Looks(game, it)));
        Tap(game, it);
        Pay(game, it, "{4}");
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(it));
        Assert.Equal(("3/3", true, "Colorless Creature Land"), (PT(game, it), Has(game, it, "Vigilance"), Looks(game, it)[4..]));
        Put(game, "Muscle Sliver");
        Put(game, "Goblin King");
        Assert.Equal("5/5", PT(game, it));
        Assert.True(Attacks(game, it));
    }

    [Fact]
    public void Avalanche_Caller_sends_a_snow_land_of_yours_to_attack_at_once()
    {
        var game = Start(new Do("Forest|Snow-Covered Island|Snow-Covered Forest"));
        var it = Play(game, "Avalanche Caller", "{1}{U}");
        Lands(game, 1);
        Lands(game, 1, "Snow-Covered Island", P1);
        var land = PlayLand(game, "Snow-Covered Forest");
        Tap(game, land);
        Pay(game, it, "{2}");
        game.Emit(new Untapped(land));
        Assert.Equal(("4/4 Colorless Creature Land Elemental Forest", true, true), (Looks(game, land), Has(game, land, "Hexproof"), Has(game, land, "Haste")));
        Assert.True(Attacks(game, land));
        Assert.Equal("1/3", PT(game, it));
        Next(game, P1);
        Assert.Equal(("Colorless Land Forest", false), (Looks(game, land), Has(game, land, "Hexproof")));
    }

    [Theory]
    [InlineData("Genju of the Falls", "{U}", "Island", "Forest", "3/2 Blue Creature Land Island Spirit", true, true, Zone.Hand)]
    [InlineData("Genju of the Cedars", "{G}", "Forest", "Island", "4/4 Green Creature Land Forest Spirit", false, true, Zone.Hand)]
    [InlineData("Genju of the Cedars", "{G}", "Forest", "Island", "4/4 Green Creature Land Forest Spirit", false, false, Zone.Graveyard)]
    public void Genju_of_the_Falls_and_of_the_Cedars_wake_their_land_and_may_come_back_when_it_dies(string name, string cost, string land, string other, string looks, bool flies, bool back, Zone zone)
    {
        var game = Start(new Do(other + "|" + land));
        Lands(game, 1, other);
        var on = Lands(game, 1, land)[0];
        var it = Play(game, name, cost);
        Assert.Equal(on, game.State.Object(it).AttachedTo);
        Pay(game, it, "{2}");
        Assert.Equal((looks, flies), (Looks(game, on), Has(game, on, "Flying")));
        Next(game, P1);
        Assert.Equal(("Colorless Land " + land, false), (Looks(game, on), Has(game, on, "Flying")));
        Wants(game, "", yes: back);
        Dies(game, on);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Blinkmoth_Nexus_becomes_a_Blinkmoth_and_strengthens_itself_or_another()
    {
        var game = Start(new Do("Mine|Blinkmoth Nexus"));
        Mine(game);
        var it = PlayLand(game, "Blinkmoth Nexus");
        Assert.Equal("C", TapsFor(game, it));
        Tap(game, it);
        Pay(game, it, "{1}", "becomes");
        game.Emit(new Untapped(it));
        Assert.Equal(("1/1 Colorless Artifact Creature Land Blinkmoth", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.False(Offered(game, it, "{1}", "gets +1/+1"));
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, it, "{1}{T}", "gets +1/+1");
        Assert.Equal("2/2", PT(game, it));
        Next(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
        Next(game, P0);
        Assert.False(Offered(game, it, "{1}", "gets +1/+1"));
    }

    [Fact]
    public void Skarrg_Guildmage_wakes_a_land_which_has_no_trample_from_before()
    {
        var game = Start(new Do("Island|Forest"));
        var mine = Mine(game);
        Lands(game, 1, "Island", P1);
        var land = Lands(game, 1)[0];
        var it = Play(game, "Skarrg Guildmage", "{R}{G}");
        Pay(game, it, "{R}{G}", "trample");
        Pay(game, it, "{1}{R}{G}", "becomes");
        Assert.Equal(("4/4 Colorless Creature Land Elemental Forest", false, true, true), (Looks(game, land), Has(game, land, "Trample"), Has(game, mine, "Trample"), Has(game, it, "Trample")));
        Next(game, P1);
        Assert.Equal(("Colorless Land Forest", false), (Looks(game, land), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Kamahl_Fist_of_Krosa_wakes_any_land_and_overruns_with_his_own()
    {
        var game = Start(new Do("Island"));
        var mine = Mine(game);
        var (theirs, land, late) = (Lands(game, 1, "Island", P1)[0], Lands(game, 1)[0], Lands(game, 1, "Swamp")[0]);
        var it = Play(game, "Kamahl, Fist of Krosa", "{4}{G}{G}");
        Pay(game, it, "{G}", "becomes");
        Assert.Equal("1/1 Colorless Creature Land Island", Looks(game, theirs));
        Wants(game, "Forest");
        Pay(game, it, "{G}", "becomes");
        Pay(game, it, "{2}{G}{G}{G}", "+3/+3");
        Wants(game, "Swamp");
        Pay(game, it, "{G}", "becomes");
        Assert.Equal(("6/7 4/4 7/6 1/1 1/1", "TTTFF"), (PTs(game, mine, land, it, theirs, late), string.Concat(new[] { mine, land, it, theirs, late }.Select(x => Has(game, x, "Trample") ? 'T' : 'F'))));
        Next(game, P1);
        Assert.Equal(("3/4", "Colorless Land Forest"), (PT(game, mine), Looks(game, land)));
    }

    [Fact]
    public void Ursine_Champion_is_a_Bear_Berserker_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Ursine Champion", "{1}{G}");
        Pay(game, it, "{5}{G}");
        Assert.Equal("5/5 Green Creature Bear Berserker", Looks(game, it));
        Assert.False(Offered(game, it, "{5}{G}"));
        Next(game, P1);
        Assert.Equal("2/2 Green Creature Berserker Human", Looks(game, it));
        Assert.True(Offered(game, it, "{5}{G}"));
    }

    [Fact]
    public void Dimir_Keyrune_becomes_a_Horror_that_cannot_be_blocked()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Dimir Keyrune", "{3}");
        Assert.Equal("BU", TapsFor(game, it));
        Tap(game, it);
        Pay(game, it, "{U}{B}");
        game.Emit(new Untapped(it));
        Assert.Equal("2/2 Blue Black Artifact Creature Horror", Looks(game, it));
        Assert.Equal("", Blocks(game, [it], (foe, it)));
        Strike(game, it);
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Fact]
    public void Chimeric_Idol_taps_your_lands_and_becomes_a_Turtle()
    {
        var game = Start();
        var it = Play(game, "Chimeric Idol", "{3}");
        var (one, two, theirs) = (Put(game, "Forest"), Put(game, "Faceless Haven"), Put(game, "Plains", P1));
        Pay(game, it, settle: false);
        Assert.False(Tapped(game, one));
        Settle(game);
        Assert.Equal((true, true, false, false, "3/3 Colorless Artifact Creature Turtle"), (Tapped(game, one), Tapped(game, two), Tapped(game, theirs), Tapped(game, it), Looks(game, it)));
        Next(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Fact]
    public void Creeping_Tar_Pit_creeps_past_blockers()
    {
        var game = Start();
        var foe = Foe(game);
        var it = PlayLand(game, "Creeping Tar Pit");
        Assert.True(Tapped(game, it));
        Assert.Equal("BU", TapsFor(game, it));
        Tap(game, it);
        Pay(game, it, "{1}{U}{B}");
        game.Emit(new Untapped(it));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("3/2 Blue Black Creature Land Elemental", Looks(game, it));
        Assert.Equal("", Blocks(game, [it], (foe, it)));
        Strike(game, it);
        Assert.Equal(17, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Fact]
    public void Spawning_Pool_becomes_a_Skeleton_that_regenerates()
    {
        var game = Start(second: new Do("Spawning Pool"));
        var it = PlayLand(game, "Spawning Pool");
        Assert.True(Tapped(game, it));
        Assert.Equal("B", TapsFor(game, it));
        Tap(game, it);
        Assert.False(Offered(game, it, "{B}", "regenerate this creature"));
        Pay(game, it, "{1}{B}");
        Assert.Equal("1/1 Black Creature Land Skeleton", Looks(game, it));
        game.Emit(new Untapped(it));
        Pool(game, "{B}");
        game.Take(Abilities(game, it).First(x => x.Text.StartsWith("{b}: regenerate", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        game.Emit(new Untapped(it));
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Spawning_Pool_is_a_mere_land_again_next_turn()
    {
        var game = Start();
        var it = Lands(game, 1, "Spawning Pool")[0];
        Pay(game, it, "{1}{B}");
        Assert.True(Offered(game, it, "{B}", "regenerate"));
        Next(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.StartsWith("{b}: regenerate", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Beorns_Hospitality_becomes_a_Bear_as_big_as_your_lands_for_good()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Beorn's Hospitality", "{1}{G}");
        Lands(game, 1, owner: P1);
        Settle(game);
        Assert.Equal(0, Counters(game, mine));
        Tap(game, PlayLand(game, "Forest"));
        Assert.Equal(1, Counters(game, mine));
        Pay(game, it, "{5}{G}{G}");
        Assert.Equal("1/1 Green Creature Enchantment Bear", Looks(game, it));
        Next(game, P1);
        Next(game, P0);
        Wants(game, "Beorn's Hospitality");
        PlayLand(game, "Forest");
        Assert.Equal(("3/3 Green Creature Enchantment Bear", 1), (Looks(game, it), Counters(game, it)));
    }

    [Fact]
    public void Tendril_of_the_Mycotyrant_makes_a_noncreature_land_a_7_7_for_good()
    {
        var game = Start(new Do("Island|Dryad Arbor|Forest"));
        Lands(game, 1, "Island", P1);
        Lands(game, 1, "Dryad Arbor");
        var it = Play(game, "Tendril of the Mycotyrant", "{1}{G}");
        var land = PlayLand(game, "Forest");
        Tap(game, land);
        Pay(game, it, "{5}{G}{G}");
        game.Emit(new Untapped(land));
        Assert.Equal(("7/7 Colorless Creature Land Forest Fungus", 7, true), (Looks(game, land), Counters(game, land), Has(game, land, "Haste")));
        Assert.True(Attacks(game, land));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Dies(game, it);
        Assert.Equal("7/7 Colorless Creature Land Forest Fungus", Looks(game, land));
    }

    [Theory]
    [InlineData(3, Zone.Battlefield)]
    [InlineData(0, Zone.Graveyard)]
    public void Waker_of_the_Wilds_makes_a_land_as_big_as_was_paid(int x, Zone zone)
    {
        var game = Start(new Do("Island|Forest"));
        Lands(game, 1, "Island", P1);
        var it = Play(game, "Waker of the Wilds", "{2}{G}{G}");
        var land = Lands(game, 1)[0];
        Pay(game, it, $"{{{x}}}{{G}}{{G}}", x: true);
        Assert.Equal(zone, In(game, land));
        if (x == 0) return;
        Assert.Equal(("3/3 Colorless Creature Land Elemental Forest", 3, true), (Looks(game, land), Counters(game, land), Has(game, land, "Haste")));
        Next(game, P1);
        Pay(game, it, "{2}{G}{G}", x: true);
        Assert.Equal("5/5", PT(game, land));
    }

    [Fact]
    public void Wakeroot_Elemental_untaps_a_land_and_makes_it_a_5_5_for_good()
    {
        var game = Start(new Do("Island|Forest"));
        Lands(game, 1, "Island", P1);
        var it = Play(game, "Wakeroot Elemental", "{4}{G}{G}");
        var land = PlayLand(game, "Forest");
        Tap(game, land);
        Pay(game, it, "{G}{G}{G}{G}{G}");
        Assert.Equal(("5/5 Colorless Creature Land Elemental Forest", false, true), (Looks(game, land), Tapped(game, land), Has(game, land, "Haste")));
        Assert.True(Attacks(game, land));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.Equal("5/5 Colorless Creature Land Elemental Forest", Looks(game, land));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Chimeric_Coils_is_as_big_as_was_paid_until_it_is_sacrificed_at_the_end(int x)
    {
        var game = Start();
        var it = Play(game, "Chimeric Coils", "{1}");
        Pay(game, it, $"{{{x + 1}}}", x: true);
        if (x > 0)
        {
            Assert.Equal("3/3 Colorless Artifact Creature Construct", Looks(game, it));
            Begin(game, Step.End);
            Assert.Single(game.Log.OfType<Sacrificed>());
        }
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Dimir_Doppelganger_is_one_dead_creature_after_another()
    {
        var game = Start(new Do("Shock|Serra Angel|Prodigal Sorcerer"));
        var (angel, tim) = (Dead(game, "Serra Angel", P1), Dead(game, "Prodigal Sorcerer"));
        Dead(game, "Shock");
        var it = Play(game, "Dimir Doppelganger", "{1}{U}{B}");
        Assert.Equal("0/2", PT(game, it));
        Pay(game, it, "{1}{U}{B}");
        Assert.Equal((Zone.Exile, "Serra Angel", "4/4 White Creature Angel", true), (In(game, angel), Name(game, it), Looks(game, it), Has(game, it, "Flying")));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("4/4 White Creature Angel", Looks(game, it));
        Pay(game, it, "{1}{U}{B}");
        Assert.Equal((Zone.Exile, "1/1 Blue Creature Human Sorcerer Wizard", false), (In(game, tim), Looks(game, it), Has(game, it, "Flying")));
        Assert.True(Offered(game, it, text: "1 damage"));
        Assert.False(Offered(game, it, "{1}{U}{B}", "exile target"));
        Dead(game, Bear);
        Assert.True(Offered(game, it, "{1}{U}{B}", "exile target"));
    }

    [Fact]
    public void Terraformer_makes_all_your_lands_one_basic_type_for_a_turn()
    {
        var game = Start(new Do(says: "Island"));
        var it = Play(game, "Terraformer", "{2}{U}");
        var (forest, nexus, theirs) = (Lands(game, 1)[0], Lands(game, 1, "Blinkmoth Nexus")[0], Lands(game, 1, "Forest", P1)[0]);
        Pay(game, it, "{1}");
        Assert.Equal(("Colorless Land Island", "Colorless Land Island", "Colorless Land Forest"), (Looks(game, forest), Looks(game, nexus), Looks(game, theirs)));
        Assert.False(Offered(game, nexus, "{1}"));
        Assert.Equal(("U", "U"), (TapsFor(game, forest), TapsFor(game, nexus)));
        Next(game, P1);
        Assert.Equal(("G", "C", true), (TapsFor(game, forest), TapsFor(game, nexus), Offered(game, nexus, "{1}")));
    }

    // ---- Attacking as though it could, and coming back from the graveyard -----------------------------------------

    [Fact]
    public void The_Pride_of_Hull_Clade_costs_less_for_toughness_and_lets_a_wall_attack_and_draw()
    {
        var game = Start(new Do("Foe|The Pride of Hull Clade"));
        Mine(game, 1, 6);
        var foe = Foe(game, 9, 9);
        var it = Play(game, "The Pride of Hull Clade", "{4}{G}");
        Assert.Equal("2/15", PT(game, it));
        Assert.False(Attacks(game, it));
        Pay(game, it, "{2}{U}{U}");
        Assert.Equal(("3/15", "9/9"), (PT(game, it), PT(game, foe)));
        Fight(game, [it]);
        Assert.Equal((15, 17), (Hand(game), Life(game, P1)));
        game.Emit(new Untapped(it));
        Next(game, P1);
        Hit(game, it, P1, 1);
        Next(game, P0);
        Assert.Equal(("2/15", 7, false), (PT(game, it), Hand(game), Attacks(game, it)));
    }

    [Fact]
    public void The_Pride_of_Hull_Clade_never_costs_less_than_its_green_mana()
    {
        var game = Start();
        Mine(game, 1, 20);
        Play(game, "The Pride of Hull Clade", "{G}");
    }

    [Fact]
    public void Dark_Maze_attacks_for_a_turn_and_is_exiled()
    {
        var game = Start();
        var it = Play(game, "Dark Maze", "{4}{U}");
        Assert.False(Attacks(game, it));
        Pay(game, it);
        Fight(game, [it]);
        Assert.Equal((16, Zone.Battlefield), (Life(game, P1), In(game, it)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Roving_Keep_roves_for_seven()
    {
        var game = Start();
        var foe = Foe(game, 1, 4);
        var it = Play(game, "Roving Keep", "{7}");
        Assert.False(Attacks(game, it));
        Pay(game, it, "{7}");
        Assert.Equal(("7/7", true), (PT(game, it), Has(game, it, "Trample")));
        Fight(game, [it], (foe, it));
        Assert.Equal(17, Life(game, P1));
        game.Emit(new Untapped(it));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(("5/7", false, false), (PT(game, it), Has(game, it, "Trample"), Attacks(game, it)));
    }

    [Fact]
    public void Browse_keeps_one_of_five_and_exiles_the_rest()
    {
        var game = Start(new Do("Sol Ring"));
        var cards = Stack(game, P0, "Shock", "Opt", "Sol Ring", "Murder", "Divination", "Lightning Bolt");
        var it = Play(game, "Browse", "{2}{U}{U}");
        Pay(game, it, "{2}{U}{U}");
        Assert.Equal("Exile,Exile,Hand,Exile,Exile,Library", Zones(game, cards));
    }

    [Theory]
    [InlineData(1, "1,1,0")]
    [InlineData(2, "1,1,1,0")]
    public void Chronosavant_returns_tapped_and_each_use_costs_a_turn(int times, string turns)
    {
        var game = Start();
        var it = Play(game, "Chronosavant", "{5}{W}");
        Assert.Equal("5/5", PT(game, it));
        Assert.False(Offered(game, it, "{1}{W}"));
        Dies(game, it);
        for (var i = 0; i < times; i++)
            Pay(game, it, "{1}{W}", settle: false);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        var before = game.Log.Count;
        game.Run(1 + times + 2);
        Assert.Equal(turns, string.Join(",", game.Log.Skip(before).OfType<TurnBegan>().Select(x => x.Player.Value)));
    }

    [Fact]
    public void Lochmere_Serpent_cannot_be_blocked_or_gains_life_and_a_card_for_a_land()
    {
        var game = Start();
        Lands(game, 1);
        var island = Lands(game, 1, "Island")[0];
        var foe = Foe(game);
        var it = Play(game, "Lochmere Serpent", "{4}{U}{B}");
        Assert.Equal(("7/7", true), (PT(game, it), Has(game, it, "Flash")));
        Assert.False(Offered(game, it, "{B}", "you gain 1 life"));
        Pay(game, it, "{U}", "can't be blocked");
        Assert.Equal(Zone.Graveyard, In(game, island));
        Assert.False(Offered(game, it, "{U}", "can't be blocked"));
        Assert.Equal("", Blocks(game, [it], (foe, it)));
        Strike(game, it);
        Assert.Equal(13, Life(game, P1));
        var swamp = Lands(game, 1, "Swamp")[0];
        Pay(game, it, "{B}", "you gain 1 life");
        Assert.Equal((Zone.Graveyard, 21, 1), (In(game, swamp), Life(game), Hand(game)));
        game.Emit(new Untapped(it));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("Foe", Blocks(game, [it], (foe, it)));
    }

    [Fact]
    public void Lochmere_Serpent_returns_to_hand_for_five_cards_of_the_opponents_graveyard()
    {
        var game = Start();
        var it = Dead(game, "Lochmere Serpent");
        Dead(game, "Opt");
        var theirs = Enumerable.Range(0, 4).Select(_ => Dead(game, "Shock", P1)).ToList();
        Assert.False(Offered(game, it, "{U}{B}"));
        theirs.Add(Dead(game, "Shock", P1));
        Dead(game, "Murder", P1);
        OnlyAsASorcery(game, it, "{U}{B}");
        Pay(game, it, "{U}{B}", settle: false);
        game.MoveToZone(theirs[0], Zone.Exile);
        Settle(game);
        Assert.Equal((Zone.Hand, 1, 1), (In(game, it), game.State.Player(P1).Graveyard.Count, game.State.Player(P0).Graveyard.Count));
    }

    [Theory]
    [InlineData(2, "Pacifism", Zone.Battlefield, Zone.Battlefield, "4/4")]
    [InlineData(1, "Pacifism", Zone.Exile, Zone.Hand, "")]
    [InlineData(4, "Curse of Thirst", Zone.Exile, Zone.Hand, "")]
    [InlineData(5, "Curse of Thirst", Zone.Exile, Zone.Hand, "")]
    public void Evershrike_returns_to_wear_an_Aura_from_the_hand(int x, string card, Zone zone, Zone auraZone, string pt)
    {
        var game = Start(new Do("Pacifism|Curse of Thirst"));
        var it = Dead(game, "Evershrike");
        Hold(game, "Opt");
        var aura = Hold(game, card);
        Pay(game, it, $"{{{x}}}{{W}}{{B}}", x: true);
        Assert.Equal((zone, auraZone), (In(game, it), In(game, aura)));
        if (pt != "") Assert.Equal((pt, it), (PT(game, it), game.State.Object(aura).AttachedTo));
    }

    [Fact]
    public void Evershrike_need_not_take_the_Aura_and_grows_by_each_attached()
    {
        var game = Start(new Do("Evershrike", yes: false));
        var it = Play(game, "Evershrike", "{3}{W}{B}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        Cast(game, "Pacifism");
        Assert.Equal("4/4", PT(game, it));
        Cast(game, "Pacifism");
        Assert.Equal("6/6", PT(game, it));
        Assert.False(Offered(game, it, "{9}{W}{B}"));
        Dies(game, it);
        var aura = Hold(game, "Pacifism");
        Pay(game, it, "{9}{B}{B}", x: true);
        Assert.Equal("Exile,Hand", Zones(game, it, aura));
    }

    [Fact]
    public void Nim_Devourer_comes_back_in_your_upkeep_for_a_creature()
    {
        var game = Start(new Do("Foe|Mine"));
        Foe(game);
        var it = Play(game, "Nim Devourer", "{3}{B}{B}");
        Put(game, Rock(), P0);
        Put(game, Rock(), P0);
        Put(game, Rock(), P1);
        Assert.Equal("6/1", PT(game, it));
        Dies(game, it);
        Assert.False(Offered(game, it, "{B}{B}"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{B}{B}"));
        var mine = Mine(game);
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{B}{B}");
        Assert.Equal(("Battlefield,Graveyard", 1), (Zones(game, it, mine), On(game, "Foe", P1)));
        Dies(game, it);
        Pay(game, it, "{B}{B}");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, "6/3")]
    [InlineData(false, "2/2")]
    public void Winter_Soldier_returns_with_a_finality_counter_and_may_take_an_Equipment(bool takes, string pt)
    {
        var game = Start(new Do("Vulshok Morningstar|Bonesplitter", yes: takes));
        Put(game, "Vulshok Morningstar", P1);
        var it = Play(game, "Winter Soldier, Icy Assassin", "{W}{B}");
        Assert.Equal(("2/2", true, true), (PT(game, it), Has(game, it, "Vigilance"), Has(game, it, "Menace")));
        Assert.False(Offered(game, it, "{3}{W}{B}"));
        Dies(game, it);
        Put(game, "Bonesplitter");
        Pay(game, it, "{3}{W}{B}");
        Assert.Equal((takes ? "6/2" : pt, 1), (PT(game, it), Counters(game, it, "finality")));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Kogla_fights_smashes_and_saves_himself_with_a_Human()
    {
        var game = Start(new Do("Mine|Foe|Rock|Soldier"), new Do("Kogla, the Titan Ape"));
        var mine = Mine(game);
        var foe = Foe(game, 3, 3);
        Put(game, Rock(), P0);
        var rock = Put(game, Rock(), P1);
        var it = Play(game, "Kogla, the Titan Ape", "{3}{G}{G}{G}");
        Assert.Equal((Zone.Graveyard, 3, "Battlefield"), (In(game, foe), Damage(game, it), Zones(game, mine)));
        Assert.True(Attacks(game, it));
        Assert.Equal((Zone.Graveyard, 1), (In(game, rock), On(game, "Rock")));
        game.Emit(new CombatEnded());
        Assert.False(Offered(game, it, "{1}{G}"));
        Foe(game, type: "Human", name: "Soldier");
        Assert.False(Offered(game, it, "{1}{G}"));
        var soldier = Mine(game, type: "Human", name: "Soldier");
        Pay(game, it, "{1}{G}");
        Assert.Equal((Zone.Hand, true), (In(game, soldier), Has(game, it, "Indestructible")));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Kogla_gets_nothing_when_the_Human_is_gone_and_returns_it_to_its_owner()
    {
        var game = Start(new Do("Soldier"));
        var it = Play(game, "Kogla, the Titan Ape", "{3}{G}{G}{G}");
        var soldier = Foe(game, type: "Human", name: "Soldier");
        game.Emit(new ControlChanged(soldier, P0));
        Pay(game, it, "{1}{G}", settle: false);
        game.MoveToZone(soldier, Zone.Exile);
        Settle(game);
        Assert.False(Has(game, it, "Indestructible"));
        var other = Foe(game, type: "Human", name: "Soldier");
        game.Emit(new ControlChanged(other, P0));
        Pay(game, it, "{1}{G}");
        Assert.Equal(("0:1", true), (Hands(game), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Elemental_Augury_orders_the_top_three_of_the_target_player()
    {
        var game = Start(new Ranks("Murder|Shock|Opt", new Do("P1")));
        Stack(game, P1, "Shock", "Opt", "Murder", "Sol Ring");
        var it = Play(game, "Elemental Augury", "{U}{B}{R}");
        Pay(game, it, "{3}");
        Assert.Equal(("Murder,Shock,Opt,Sol Ring", "0:0"), (OnTop(game, 4, P1), Hands(game)));
    }

    [Fact]
    public void Soothsaying_orders_as_many_cards_as_are_paid_or_shuffles()
    {
        var game = Start(new Ranks("Sol Ring|Murder|Opt|Shock", new Do()));
        Stack(game, P0, "Shock", "Opt", "Murder", "Sol Ring");
        var it = Play(game, "Soothsaying", "{U}");
        Pay(game, it, "{3}", "look at the top", x: true);
        Assert.Equal(("Murder,Opt,Shock,Sol Ring", false), (OnTop(game, 4), Shuffled(game)));
        Pay(game, it, "{3}{U}{U}", "shuffle");
        Assert.True(Shuffled(game));
        Assert.NotEqual("Murder,Opt,Shock,Sol Ring", OnTop(game, 4));
    }

    [Theory]
    [InlineData("Recruitment Officer", "{W}", "{3}{W}", "2/1")]
    [InlineData("Squad Rallier", "{3}{W}", "{2}{W}", "3/4")]
    public void Recruitment_Officer_and_Squad_Rallier_find_a_small_creature_among_four(string name, string cost, string mana, string pt)
    {
        var game = Start(new Do("Fifth|Cheap|Weak|Rock"));
        var cards = Stack(game, P0, Rock(), Creature("Cheap", 3, 3, cost: "{2}{G}"), Creature("Weak", 2, 5, cost: "{3}{G}"), Creature("Large", 3, 1, cost: "{3}{G}"), Creature("Fifth"));
        var it = Play(game, name, cost);
        Assert.Equal(pt, PT(game, it));
        Pay(game, it, mana);
        var (found, rest) = name == "Squad Rallier" ? ("Weak", "Cheap,Large,Rock") : ("Cheap", "Large,Rock,Weak");
        Assert.Equal((found, found, rest, "Fifth"), (Names(game, game.P0().Hand), Shown(game), AtBottom(game, 3), OnTop(game, 1)));
    }

    [Fact]
    public void Geth_takes_a_card_of_exactly_the_mana_value_paid_and_mills_its_owner()
    {
        var game = Start(new Do("Shock|Idol|Small|Foe|Fit|Mine"));
        Dead(game, "Shock", P1);
        Dead(game, Thing("Idol", "{1}{W}", "Enchantment"), P1);
        Dead(game, Creature("Small", cost: "{G}"), P1);
        Dead(game, Creature("Mine"));
        var fit = Dead(game, Creature("Fit"), P1);
        var it = Play(game, "Geth, Lord of the Vault", "{4}{B}{B}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Intimidate")));
        Pay(game, it, "{2}{B}", x: true);
        Assert.Equal((Zone.Battlefield, P0, true, 38, 41 - 1, 5), (In(game, fit), Whose(game, fit), Tapped(game, fit), Library(game, P1), Library(game), game.State.Player(P1).Graveyard.Count));
        var rock = Dead(game, Rock("Fit", "{4}"), P1);
        Pay(game, it, "{4}{B}", x: true);
        Assert.Equal((P0, 34), (Whose(game, rock), Library(game, P1)));
    }

    // ---- Exiled and returned ------------------------------------------------------------------------------------

    [Fact]
    public void Eldrazi_Displacer_returns_a_creature_tapped_to_its_owner_for_colorless_mana()
    {
        var game = Start(new Do("Eldrazi Displacer|Foe"));
        var foe = Foe(game);
        var it = Play(game, "Eldrazi Displacer", "{2}{W}");
        Assert.Equal("3/3 Colorless Creature Eldrazi", Looks(game, it));
        game.Emit(new ControlChanged(foe, P0));
        Count(game, foe, "+1/+1", 1);
        Assert.False(Offered(game, it, "{G}{G}{G}"));
        Assert.False(Offered(game, it, "{1}{C}"));
        Pay(game, it, "{2}{C}", x: true);
        var back = game.State.Battlefield.Single(x => x.Card.Name == "Foe");
        Assert.Equal((P1, true, "4/5"), (back.Controller, back.Tapped, PT(game, back.Id)));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Eldrazi_Displacer_and_Lilysplash_Mentor_rid_the_game_of_a_token()
    {
        foreach (var (name, mana) in new[] { ("Eldrazi Displacer", "{2}{C}"), ("Lilysplash Mentor", "{1}{G}{U}") })
        {
            var game = Start(new Do("Soldier"));
            Cast(game, "Raise the Alarm");
            var it = Put(game, name);
            Pay(game, it, mana, x: true);
            Assert.Single(Tokens(game));
        }
    }

    [Fact]
    public void Lilysplash_Mentor_returns_your_creature_with_a_counter()
    {
        var game = Start(new Do("Foe|Lilysplash Mentor|Wall of Omens"));
        Foe(game);
        var wall = Put(game, "Wall of Omens");
        var it = Play(game, "Lilysplash Mentor", "{2}{G}{U}");
        Assert.True(Has(game, it, "Reach"));
        Tap(game, wall);
        var hand = Hand(game);
        OnlyAsASorcery(game, it, "{1}{G}{U}");
        Pay(game, it, "{1}{G}{U}");
        var back = game.State.Battlefield.Single(x => x.Card.Name == "Wall of Omens");
        Assert.Equal((false, "1/5", hand + 1, "4/4"), (back.Tapped, PT(game, back.Id), Hand(game), PT(game, it)));
    }

    [Fact]
    public void Shorecrasher_Elemental_returns_face_down_and_turns_up_with_a_counter()
    {
        var game = Start(new Do(says: "-1/+1"));
        var it = Play(game, "Shorecrasher Elemental", "{U}{U}{U}");
        Pay(game, it, "{1}");
        Assert.Equal("2/4", PT(game, it));
        Wants(game, "", says: "+1/-1");
        Pay(game, it, "{1}");
        Pay(game, it, "{1}");
        Assert.Equal("4/2", PT(game, it));
        Pay(game, it, "{U}", "exile");
        var now = game.State.Battlefield.Single();
        Assert.Equal((true, "2/2 Colorless Creature"), (now.FaceDown, Looks(game, now.Id)));
        Assert.Empty(Abilities(game, now.Id));
        Assert.False(CanTurnUp(game, now.Id, "{5}"));
        Assert.True(CanTurnUp(game, now.Id, "{4}{U}"));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(), P0);
        Settle(game);
        Assert.Equal(("4/4 Blue Creature Elemental", 1), (Looks(game, now.Id), Counters(game, now.Id)));
    }

    [Fact]
    public void Phelddagrif_gains_something_and_gives_something()
    {
        var game = Start(second: new Do());
        var it = Play(game, "Phelddagrif", "{1}{G}{W}{U}");
        Pay(game, it, "{G}", "trample");
        Assert.Equal((true, false, "1/1 Green Creature Hippo", ""), (Has(game, it, "Trample"), Has(game, it, "Flying"), Made(game, P1), Made(game)));
        Pay(game, it, "{W}", "flying");
        Assert.Equal((true, "20:22"), (Has(game, it, "Flying"), Lives(game)));
        Next(game, P1);
        Assert.Equal((false, false), (Has(game, it, "Trample"), Has(game, it, "Flying")));
        Pay(game, it, "{U}", "return");
        Assert.Equal((Zone.Hand, "1:1"), (In(game, it), Hands(game)));
        Wants(game, "", P1, yes: false);
        Pay(game, Put(game, "Phelddagrif"), "{U}", "return");
        Assert.Equal("2:1", Hands(game));
    }

    [Fact]
    public void Flickering_Spirit_returns_new_to_its_owner()
    {
        var game = Start();
        var it = Play(game, "Flickering Spirit", "{3}{W}");
        Assert.True(Has(game, it, "Flying"));
        Count(game, it, "+1/+1", 2);
        Tap(game, it);
        game.Emit(new ControlChanged(it, P1));
        Pay(game, it, "{3}{W}", by: P1);
        var now = game.State.Battlefield.Single();
        Assert.Equal((P0, "2/2", false), (now.Controller, PT(game, now.Id), now.Tapped));
    }

    [Theory]
    [InlineData("Shock,Serra Angel,Murder,Ancient Hellkite", 15)]
    [InlineData("Forest,Ornithopter,Forest,Ancient Hellkite", 20)]
    [InlineData("Shock,Opt", 19)]
    public void Heretics_Punishment_burns_for_the_greatest_mana_value_of_three_milled(string cards, int life)
    {
        var game = Start(new Do("P1"));
        if (!cards.Contains("Hellkite"))
            foreach (var card in game.P0().Library.ToList()) game.MoveToZone(card, Zone.Exile);
        Stack(game, P0, cards.Split(','));
        Dead(game, "Ancient Hellkite");
        var it = Play(game, "Heretic's Punishment", "{4}{R}");
        Pay(game, it, "{3}{R}");
        Assert.Equal((life, 1 + Math.Min(3, cards.Split(',').Length)), (Life(game, P1), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Heretics_Punishment_mills_nothing_without_its_target()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Heretic's Punishment", "{4}{R}");
        Pay(game, it, "{3}{R}", settle: false);
        game.MoveToZone(foe, Zone.Exile);
        Settle(game);
        Assert.Empty(game.P0().Graveyard);
    }

    [Fact]
    public void Oona_exiles_as_many_as_paid_and_makes_a_Faerie_for_each_of_the_color()
    {
        var game = Start(new Do(says: "Red"));
        Stack(game, P1, "Shock", "Lightning Helix", "Opt", "Plains", "Shock");
        var it = Play(game, "Oona, Queen of the Fae", "{3}{U}{B}{U}");
        Pay(game, it, "{4}{B}", x: true);
        Assert.Equal((4, "1/1 Blue Black Creature Faerie Rogue Flying|1/1 Blue Black Creature Faerie Rogue Flying", "", true), (game.State.Player(P1).Exile.Count, Made(game), Made(game, P1), Has(game, it, "Flying")));
    }

    // ---- What can't be blocked, what can't block ----------------------------------------------------------------

    [Fact]
    public void Varchilds_Crusader_passes_all_but_Walls_and_is_sacrificed_at_the_end()
    {
        var game = Start();
        var (foe, wall) = (Foe(game), Foe(game, 0, 2, "Wall", name: "Wall"));
        var it = Play(game, "Varchild's Crusader", "{3}{R}");
        Pay(game, it);
        Assert.Equal("Wall", Blocks(game, [it], (foe, it), (wall, it)));
        Strike(game, it);
        Assert.Equal((Zone.Battlefield, 20), (In(game, it), Life(game, P1)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), game.Log.OfType<Sacrificed>().Count(x => x.Object == it)));
    }

    [Theory]
    [InlineData(20, 1)]
    [InlineData(19, 0)]
    public void Marchesas_Smuggler_smuggles_a_fresh_creature_and_dethrones(int life, int counters)
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Foe(game);
        var it = Play(game, "Marchesa's Smuggler", "{U}{R}");
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        var mine = Cast(game, Creature("Mine"));
        Pay(game, it, "{1}{U}{R}");
        Assert.True(Has(game, mine, "Haste"));
        Assert.Equal("", Blocks(game, [mine, it], (foe, mine)));
        Assert.Equal((counters, 0), (Counters(game, it), Counters(game, mine)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Next(game, P1);
        Assert.False(Has(game, mine, "Haste"));
        Next(game, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
    }

    [Fact]
    public void Kaseto_slips_a_creature_past_blockers_and_strengthens_a_Snake()
    {
        var game = Start(new Do("Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Kaseto, Orochi Archmage", "{1}{G}{U}");
        Pay(game, it, "{G}{U}");
        Assert.Equal("3/4", PT(game, mine));
        Assert.Equal("", Blocks(game, [mine], (foe, mine)));
        Wants(game, "Kaseto, Orochi Archmage");
        Pay(game, it, "{G}{U}");
        Assert.Equal("4/4", PT(game, it));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Break_Through_the_Line_needs_a_power_of_two_or_less_still(bool grown)
    {
        var game = Start(new Do("Large|Small"));
        var foe = Foe(game);
        var it = Play(game, "Break Through the Line", "{1}{R}");
        Mine(game, name: "Large");
        var small = Cast(game, Creature("Small"));
        Pay(game, it, "{R}", settle: false);
        if (grown) Count2(game, small);
        Settle(game);
        if (!grown) Count2(game, small);
        Assert.Equal(!grown, Has(game, small, "Haste"));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(grown ? "Foe" : "", Blocks(game, [small], (foe, small)));
    }

    static void Count2(Game game, ObjectId id) => game.Emit(new CountersChanged(id, "+1/+1", 1));

    [Fact]
    public void Assassin_Den_trains_a_creature_that_cannot_be_blocked_this_turn()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Assassin Den", "{3}{U}");
        Assert.Equal((true, "2/4"), (Has(game, it, "Defender"), PT(game, it)));
        OnlyAsASorcery(game, it, "{3}{U}");
        Pay(game, it, "{3}{U}");
        Assert.Equal(1, Counters(game, mine));
        Assert.Equal("", Blocks(game, [mine], (foe, mine)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
    }

    /// <summary>The untap step of a new turn, as the turn does it.</summary>
    static void Untaps(Game game, PlayerId whose)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        var cast = game.State.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == game.State.ActivePlayer);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        typeof(Game).GetField("_spellsLastTurn", Hidden).SetValue(game, cast);
        Go(game, Step.Untap);
    }

    [Fact]
    public void Ballista_Watcher_shoots_by_day_and_at_night_keeps_those_it_hits_from_blocking()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 1, 9), Foe(game, 1, 9, name: "Other"));
        var it = Play(game, "Ballista Watcher // Ballista Wielder", "{2}{R}{R}");
        Assert.Equal("4/3 Red Creature Human Soldier Werewolf", Looks(game, it));
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal((1, "4/3"), (Damage(game, foe), PT(game, it)));
        Untaps(game, P1);
        Assert.Equal("4/3", PT(game, it));
        Untaps(game, P0);
        Assert.Equal("5/5 Red Creature Werewolf", Looks(game, it));
        Pay(game, it, "{2}{R}");
        Assert.Equal((1, false), (Damage(game, foe), Tapped(game, it)));
        Wants(game, "P1");
        Pay(game, it, "{2}{R}");
        Assert.Equal(19, Life(game, P1));
        Assert.Equal("Other", Blocks(game, [it], (foe, it), (other, it)));
        game.Emit(new CombatEnded());
        Cast(game, "Opt");
        Cast(game, "Opt");
        Untaps(game, P1);
        Assert.Equal("4/3", PT(game, it));
        Untaps(game, P0);
        Assert.Equal("Foe", Blocks(game, [Mine(game)], (foe, game.State.Battlefield.Last().Id)));
    }

    [Fact]
    public void Forgestoker_Dragon_keeps_a_creature_from_blocking_while_it_attacks()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, has: "Flying"), Foe(game, name: "Other", has: "Flying"));
        var it = Play(game, "Forgestoker Dragon", "{4}{R}{R}");
        Assert.True(Has(game, it, "Flying"));
        Assert.False(Offered(game, it, "{1}{R}"));
        Assert.True(Attacks(game, it));
        Pay(game, it, "{1}{R}");
        Assert.Equal(1, Damage(game, foe));
        Combat(game, Step.DeclareBlockers, [it], (foe, it), (other, it));
        Assert.Equal((false, true), (game.State.Object(foe).Blocks(it), game.State.Object(other).Blocks(it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Assert.Equal("Foe", Blocks(game, [it], (foe, it)));
    }

    // ---- The third time this turn -------------------------------------------------------------------------------

    static int Red(Game game) => game.P0().Pool.Total;

    [Fact]
    public void Soulbright_Seeker_adds_four_red_mana_the_third_time_only()
    {
        var game = Start(new Do("Foe|Mine"));
        Foe(game);
        var mine = Mine(game);
        var it = Play(game, "Soulbright Seeker", "{2}{R}");
        var made = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            Pay(game, it, "{R}");
            made.Add(Red(game));
        }
        Assert.Equal(("0 0 4 0", true), (string.Join(" ", made), Has(game, mine, "Trample")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Trample"));
        Pay(game, it, "{R}");
        Assert.Equal(0, Red(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soulbright_Seeker_beholds_an_Elemental_instead_of_paying_two(bool inHand)
    {
        var game = Start(new Do("Elemental"));
        if (inHand) Hold(game, Creature("Elemental", type: "Elemental"));
        else Mine(game, type: "Elemental", name: "Elemental");
        Play(game, "Soulbright Seeker", "{R}");
        Assert.Equal(inHand, Shown(game) == "Elemental");
    }

    [Theory]
    [InlineData(true, "0 0 8 0")]
    [InlineData(false, "0 0 0 0")]
    public void Soulbright_Flamekin_may_add_eight_red_mana_the_third_time(bool yes, string made)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Soulbright Flamekin", "{1}{R}");
        Pay(game, Put(game, "Soulbright Flamekin"), "{2}");
        Assert.Equal(made, string.Join(" ", Enumerable.Range(0, 4).Select(_ => { Pay(game, it, "{2}"); return Red(game); }).ToList()));
        Assert.True(Has(game, foe, "Trample"));
    }

    [Fact]
    public void Inner_Flame_Igniter_gives_first_strike_the_third_time()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Inner-Flame Igniter", "{2}{R}");
        Pay(game, it, "{2}{R}");
        Pay(game, it, "{2}{R}");
        Assert.Equal(("5/4 4/2 4/5", false), (PTs(game, mine, it, foe), Has(game, mine, "FirstStrike")));
        Pay(game, it, "{2}{R}");
        Assert.Equal(("6/4 5/2 4/5", true, true, false), (PTs(game, mine, it, foe), Has(game, mine, "FirstStrike"), Has(game, it, "FirstStrike"), Has(game, foe, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("3/4", false), (PT(game, mine), Has(game, mine, "FirstStrike")));
        Pay(game, it, "{2}{R}");
        Assert.False(Has(game, mine, "FirstStrike"));
    }

    [Theory]
    [InlineData("Mine Worker", "6/6", "4/4", 0)]
    [InlineData("Mine Worker|Tower Worker", "6/6", "6/6", 2)]
    public void Power_Plant_Worker_gets_counters_with_both_other_Workers(string others, string now, string later, int counters)
    {
        var game = Start();
        Foe(game, name: "Tower Worker");
        foreach (var other in others.Split('|')) Tap(game, Put(game, other));
        var it = Play(game, "Power Plant Worker", "{5}");
        Pay(game, it, "{3}");
        Assert.Equal((now, counters), (PT(game, it), Counters(game, it)));
        Assert.False(Offered(game, it, "{3}"));
        Next(game, P1);
        Assert.Equal((later, true), (PT(game, it), Offered(game, it, "{3}")));
    }

    [Fact]
    public void Ludevics_Test_Subject_hatches_at_the_fifth_counter()
    {
        var game = Start();
        var it = Play(game, "Ludevic's Test Subject // Ludevic's Abomination", "{1}{U}");
        Assert.Equal(("0/3 Blue Creature Egg Lizard", true), (Looks(game, it), Has(game, it, "Defender")));
        for (var i = 1; i < 5; i++)
        {
            Pay(game, it, "{1}{U}");
            Assert.Equal((i, "0/3"), (Counters(game, it, "hatchling"), PT(game, it)));
        }
        Pay(game, it, "{1}{U}");
        Assert.Equal((0, "13/13 Blue Creature Horror Lizard", true, false), (Counters(game, it, "hatchling"), Looks(game, it), Has(game, it, "Trample"), Has(game, it, "Defender")));
    }

    // ---- The top card, and if it is ... -------------------------------------------------------------------------

    [Theory]
    [InlineData(false, Zone.Library, Zone.Battlefield, 0)]
    [InlineData(true, Zone.Hand, Zone.Library, 1)]
    public void Thrasios_scries_then_plays_a_land_or_draws(bool keep, Zone opt, Zone forest, int drawn)
    {
        var game = Start(new Do(keep ? "" : "Opt", few: true));
        var cards = Stack(game, P0, "Opt", "Island", "Shock");
        var it = Play(game, "Thrasios, Triton Hero", "{G}{U}");
        Pay(game, it, "{4}");
        Assert.Equal((opt, forest, drawn, keep ? "Opt" : "Island"), (In(game, cards[0]), In(game, cards[1]), Hand(game), Shown(game)));
        if (keep) return;
        Assert.Equal(("Opt", true), (AtBottom(game, 1), Tapped(game, cards[1])));
    }

    [Fact]
    public void Nylea_is_a_creature_with_five_green_devotion_and_makes_creature_spells_cheaper()
    {
        var game = Start();
        var it = Play(game, "Nylea, Keen-Eyed", "{3}{G}");
        Assert.Equal(("Green Enchantment", true), (Looks(game, it), Has(game, it, "Indestructible")));
        Put(game, Thing("Charm", "{G}{G}{G}", "Enchantment"), P0);
        Assert.Equal("Green Enchantment", Looks(game, it));
        Put(game, Thing("Charm", "{G}", "Enchantment"), P0);
        Assert.Equal("5/6 Green Creature Enchantment God", Looks(game, it));
        var (bear, rock) = (Hold(game, Bear), Hold(game, Rock(cost: "{2}")));
        Assert.Equal((true, false, false), (Castable(game, bear, "{G}"), Castable(game, bear, "{1}"), Castable(game, rock, "{1}")));
    }

    [Theory]
    [InlineData("Serra Angel", true, Zone.Hand)]
    [InlineData("Shock", true, Zone.Graveyard)]
    [InlineData("Shock", false, Zone.Library)]
    public void Nylea_reveals_a_creature_to_keep_or_another_card_to_bury_perhaps(string card, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Nylea, Keen-Eyed", "{3}{G}");
        var top = Top(game, card);
        Pay(game, it, "{2}{G}");
        Assert.Equal((zone, card), (In(game, top), Shown(game)));
        if (zone == Zone.Library) Assert.Equal(card, OnTop(game, 1));
    }

    [Theory]
    [InlineData("Serra Angel", Zone.Battlefield)]
    [InlineData("Forest", Zone.Graveyard)]
    public void Call_of_the_Wild_puts_a_creature_into_play_and_buries_anything_else(string card, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Call of the Wild", "{2}{G}{G}");
        var top = Top(game, card);
        Pay(game, it, "{2}{G}{G}");
        Assert.Equal((zone, card, false), (In(game, top), Shown(game), Tapped(game, top)));
    }

    [Theory]
    [InlineData("Plains", true, Zone.Hand)]
    [InlineData("Plains", false, Zone.Battlefield)]
    [InlineData("Shock", true, Zone.Battlefield)]
    public void Dimensional_Infiltrator_may_return_when_it_exiles_a_land(string card, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var top = Top(game, card, P1);
        var it = Play(game, "Dimensional Infiltrator", "{1}{U}");
        Assert.Equal(("2/1 Colorless Creature Eldrazi", true, true), (Looks(game, it), Has(game, it, "Flash"), Has(game, it, "Flying")));
        Assert.False(Offered(game, it, "{G}{G}"));
        Pay(game, it, "{1}{C}", x: true);
        Assert.Equal((Zone.Exile, zone), (In(game, top), In(game, it)));
    }

    [Theory]
    [InlineData("Serra Angel", true, Zone.Hand)]
    [InlineData("Elspeth Resplendent", true, Zone.Hand)]
    [InlineData("Serra Angel", false, Zone.Library)]
    [InlineData("Shock", true, Zone.Library)]
    public void Viviens_Grizzly_keeps_a_creature_or_planeswalker_or_puts_the_card_on_the_bottom(string card, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var top = Top(game, card);
        var it = Play(game, "Vivien's Grizzly", "{2}{G}");
        Pay(game, it, "{3}{G}");
        Assert.Equal((zone, zone == Zone.Hand ? card : ""), (In(game, top), Shown(game)));
        if (zone == Zone.Library) Assert.Equal(card, AtBottom(game, 1));
    }

    [Theory]
    [InlineData("Forest", "2/5", false)]
    [InlineData("Shock", "1/4", true)]
    public void Harsh_Deceiver_untaps_and_grows_when_it_reveals_a_land(string card, string pt, bool tapped)
    {
        var game = Start();
        Top(game, card);
        var it = Play(game, "Harsh Deceiver", "{3}{W}");
        Tap(game, it);
        Pay(game, it, "{1}", "look at");
        Assert.Equal("", Shown(game));
        Pay(game, it, "{2}", "reveal the top");
        Assert.Equal((card, card, pt, tapped), (Shown(game), OnTop(game, 1), PT(game, it), Tapped(game, it)));
        Assert.False(Offered(game, it, "{2}", "reveal the top"));
        Next(game, P1);
        Assert.Equal(("1/4", true), (PT(game, it), Offered(game, it, "{2}", "reveal the top")));
    }

    // ---- If it was, if that is ----------------------------------------------------------------------------------

    [Fact]
    public void Ingenious_Leonin_helps_another_attacker_and_a_Cat_twice()
    {
        var game = Start(new Do("Ingenious Leonin|Home|Foe|Mine|Cat"));
        var (mine, cat) = (Mine(game), Mine(game, type: "Cat", name: "Cat"));
        Mine(game, name: "Home");
        var it = Play(game, "Ingenious Leonin", "{4}{W}");
        Assert.False(Offered(game, it, "{3}{W}"));
        Attacks(game, it, mine, cat);
        Pay(game, it, "{3}{W}");
        Assert.Equal((1, false), (Counters(game, mine), Has(game, mine, "FirstStrike")));
        Wants(game, "Cat");
        Pay(game, it, "{3}{W}");
        Assert.Equal((1, true, 0), (Counters(game, cat), Has(game, cat, "FirstStrike"), Counters(game, it)));
        Next(game, P1);
        Assert.Equal((1, false), (Counters(game, cat), Has(game, cat, "FirstStrike")));
    }

    static ObjectId Bestow(Game game, string name, string mana)
    {
        var card = Hold(game, name);
        bool For(string paid)
        {
            Pool(game, paid);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card && Game.AlternativeName(x.Alternative) == "with bestow");
        }
        Assert.DoesNotContain(TooLittle(mana), For);
        Assert.True(For(mana));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card && Game.AlternativeName(x.Alternative) == "with bestow"), P0);
        Settle(game);
        return card;
    }

    [Fact]
    public void Everflame_Eidolon_strengthens_itself_or_as_an_Aura_the_creature_it_is_on()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Everflame Eidolon", "{1}{R}");
        Pay(game, it, "{R}");
        Assert.Equal(("2/1", "3/4"), (PT(game, it), PT(game, mine)));
        Next(game, P1);
        Assert.Equal("1/1 Red Creature Enchantment Spirit", Looks(game, it));
        Next(game, P0);
        var aura = Bestow(game, "Everflame Eidolon", "{2}{R}");
        Assert.Equal(("4/5", false), (PT(game, mine), Now(game, aura).IsCreature));
        Pay(game, aura, "{R}");
        Assert.Equal("5/5", PT(game, mine));
        game.Emit(new ControlChanged(mine, P1));
        Assert.Equal("5/5", PT(game, mine));
        Dies(game, mine);
        Assert.Equal("1/1 Red Creature Enchantment Spirit", Looks(game, aura));
        Next(game, P1);
    }

    [Fact]
    public void Ethereal_Absolution_weakens_theirs_and_makes_Spirits_of_their_dead_creatures()
    {
        var game = Start(new Do("Mine|Foe"));
        Dead(game, Creature("Mine"));
        var (body, shock) = (Dead(game, Creature("Foe"), P1), Dead(game, "Shock", P1));
        var (mine, foe, small) = (Mine(game), Foe(game), Foe(game, 1, 1, name: "Small"));
        var it = Play(game, "Ethereal Absolution", "{4}{W}{B}");
        Assert.Equal(("4/5 3/4", Zone.Graveyard), (PTs(game, mine, foe), In(game, small)));
        game.MoveToZone(small, Zone.Exile);
        Pay(game, it, "{2}{W}{B}");
        Assert.Equal((Zone.Exile, "2/2 White Black Creature Spirit Flying", ""), (In(game, body), Made(game), Made(game, P1)));
        Pay(game, it, "{2}{W}{B}");
        Assert.Equal((Zone.Exile, 1, 1), (In(game, shock), Tokens(game).Count, game.P0().Graveyard.Count));
        Assert.False(Offered(game, it, "{2}{W}{B}"));
        Dies(game, it);
        Assert.Equal("3/4 4/5", PTs(game, mine, foe));
    }

    [Fact]
    public void Generals_Enforcer_guards_legendary_Humans_and_makes_Soldiers_of_dead_creatures()
    {
        var game = Start(new Do("Bear|Shock"));
        var (hero, human, legend, theirs) = (Put(game, Legend("Hero", "{W}") with { Subtypes = ["Human"] }, P0), Mine(game, type: "Human"), Put(game, Legend("Beast", "{G}"), P0), Put(game, Legend("Hero", "{W}") with { Subtypes = ["Human"] }, P1));
        var it = Play(game, "General's Enforcer", "{W}{B}");
        Assert.Equal("TFFFF", string.Concat(new[] { hero, human, legend, theirs, it }.Select(x => Has(game, x, "Indestructible") ? 'T' : 'F')));
        var (bear, shock) = (Dead(game, Creature("Bear")), Dead(game, "Shock", P1));
        Pay(game, it, "{2}{W}{B}");
        Assert.Equal((Zone.Exile, "1/1 White Creature Human Soldier"), (In(game, bear), Made(game)));
        Pay(game, it, "{2}{W}{B}");
        Assert.Equal((Zone.Exile, "1/1 White Creature Human Soldier"), (In(game, shock), Made(game)));
    }

    [Fact]
    public void Lion_Sash_eats_graveyards_and_its_counters_strengthen_whom_it_is_on()
    {
        var game = Start(new Do("Shock|Forest|Bear|Mine"));
        Dead(game, "Shock", P1);
        var (forest, bear) = (Dead(game, "Forest"), Dead(game, Bear with { Name = "Bear" }, P1));
        var mine = Mine(game);
        var it = Play(game, "Lion Sash", "{1}{W}");
        Pay(game, it, "{W}");
        Assert.Equal(("1/1", 2), (PT(game, it), game.State.Player(P1).Graveyard.Count + game.P0().Graveyard.Count));
        Pay(game, it, "{W}");
        Assert.Equal((Zone.Exile, "2/2"), (In(game, forest), PT(game, it)));
        OnlyAsASorcery(game, it, "{2}", "{2}");
        Pay(game, it, "{2}", "{2}");
        Assert.Equal((mine, "4/5", false), (game.State.Object(it).AttachedTo.Value, PT(game, mine), Now(game, it).IsCreature));
        Pay(game, it, "{W}");
        Assert.Equal((Zone.Exile, 2, "5/6"), (In(game, bear), Counters(game, it), PT(game, mine)));
        Wants(game, "", says: "unattach");
        Pay(game, it, "{2}", "{2}");
        Assert.Equal(("3/3 White Artifact Creature Cat Equipment", "3/4"), (Looks(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData("{1}", true, 16)]
    [InlineData("{1}", false, 20)]
    [InlineData("", true, 20)]
    public void Rhystic_Circle_works_unless_someone_pays_one(string theirs, bool yes, int life)
    {
        var game = Start(new Do("Foe"), new Do(yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Rhystic Circle", "{2}{W}{W}");
        Pay(game, it, "{1}", settle: false);
        Pool(game, theirs, P1);
        Settle(game);
        Assert.Equal(theirs != "" && !yes ? 1 : 0, game.State.Player(P1).Pool.Total);
        Hit(game, foe, P0, 4);
        Assert.Equal(life, Life(game));
        Hit(game, foe, P0, 4);
        Assert.Equal(life - 4, Life(game));
    }

    [Theory]
    [InlineData(true, Zone.Hand, 0)]
    [InlineData(false, Zone.Graveyard, 1)]
    public void Viashino_Sandswimmer_swims_home_on_a_won_flip(bool won, Zone zone, int sacrificed)
    {
        var game = Start();
        var it = Play(game, "Viashino Sandswimmer", "{2}{R}{R}");
        Assert.Equal("3/2", PT(game, it));
        Toss(game, won);
        Pay(game, it, "{R}");
        Assert.Equal((zone, sacrificed), (In(game, it), game.Log.OfType<Sacrificed>().Count()));
    }

    [Theory]
    [InlineData(2, true, Zone.Battlefield, Zone.Hand)]
    [InlineData(2, false, Zone.Hand, Zone.Battlefield)]
    [InlineData(3, true, Zone.Hand, Zone.Battlefield)]
    public void Metathran_Aerostat_swaps_for_a_creature_of_exactly_the_mana_value_paid(int x, bool yes, Zone card, Zone it)
    {
        var game = Start(new Do("Relic|Cheap|Fit", yes: yes));
        Hold(game, Rock("Relic", "{2}"));
        Hold(game, Creature("Cheap", cost: "{G}"));
        var fit = Hold(game, Creature("Fit"));
        var ship = Play(game, "Metathran Aerostat", "{2}{U}{U}");
        Assert.True(Has(game, ship, "Flying"));
        Pay(game, ship, $"{{{x}}}{{U}}", x: true);
        Assert.Equal((card, it), (In(game, fit), In(game, ship)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Frenetic_Efreet_phases_out_on_a_won_flip(bool won)
    {
        var game = Start();
        var it = Play(game, "Frenetic Efreet", "{1}{U}{R}");
        Assert.Equal(("2/1", true), (PT(game, it), Has(game, it, "Flying")));
        Toss(game, won);
        Pay(game, it);
        Assert.Equal((won ? Zone.Battlefield : Zone.Graveyard, won, 0), (In(game, it), game.State.Object(it).PhasedOut, game.State.Battlefield.Count()));
        if (!won) return;
        Untaps(game, P1);
        Assert.True(game.State.Object(it).PhasedOut);
        Untaps(game, P0);
        Assert.Equal((false, 1), (game.State.Object(it).PhasedOut, game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Battlefield)]
    public void Temur_Sabertooth_is_indestructible_for_another_creature_returned(bool yes, Zone zone)
    {
        var game = Start(new Do("Foe|Temur Sabertooth|Mine", yes: yes));
        Foe(game);
        var it = Play(game, "Temur Sabertooth", "{2}{G}{G}");
        Pay(game, it, "{1}{G}");
        Assert.False(Has(game, it, "Indestructible"));
        var mine = Mine(game);
        Pay(game, it, "{1}{G}");
        Assert.Equal((zone, yes, Zone.Battlefield), (In(game, mine), Has(game, it, "Indestructible"), In(game, it)));
        Next(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Theory]
    [InlineData(true, "5/4")]
    [InlineData(false, "3/2")]
    public void Orcish_Captain_gambles_with_an_Orc(bool won, string pt)
    {
        var game = Start(new Do("Foe|Mine"));
        Foe(game);
        var mine = Mine(game, type: "Orc");
        var it = Play(game, "Orcish Captain", "{R}");
        Toss(game, won);
        Pay(game, it, "{1}");
        Assert.Equal(pt, PT(game, mine));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, mine));
        Wants(game, "Orcish Captain");
        Toss(game, won);
        Pay(game, it, "{1}");
        Assert.Equal(won ? Zone.Battlefield : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Knowledge_Vault_trades_your_hand_for_what_it_hid()
    {
        var game = Start();
        var cards = Stack(game, P0, "Shock", "Opt");
        var held = Hold(game, "Murder");
        var it = Play(game, "Knowledge Vault", "{4}");
        foreach (var _ in cards)
        {
            game.Emit(new Untapped(it));
            Pay(game, it, "{2}{T}", "exile the top");
        }
        Assert.All(cards, x => Assert.Equal((Zone.Exile, true), (In(game, x), game.State.Object(x).FaceDown)));
        Pay(game, it, "", "sacrifice this artifact", settle: false);
        Pay(game, it, "", "sacrifice this artifact");
        Assert.Equal("Hand,Hand,Graveyard,Graveyard", Zones(game, [.. cards, held, it]));
    }

    [Fact]
    public void Knowledge_Vault_buries_what_it_hid_when_it_is_destroyed()
    {
        var game = Start();
        var cards = Stack(game, P0, "Shock", "Opt");
        var held = Hold(game, "Murder");
        var it = Play(game, "Knowledge Vault", "{4}");
        Pay(game, it, "{2}{T}", "exile the top");
        Pay(game, it, "", "sacrifice this artifact", settle: false);
        Dies(game, it);
        Assert.Equal("Graveyard,Library,Hand", Zones(game, [.. cards, held]));
    }

    [Fact]
    public void Akiri_draws_one_card_for_an_attack_with_equipped_creatures()
    {
        var game = Start(new Do("Mine"));
        var (one, two) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Akiri, Fearless Voyager", "{1}{R}{W}");
        Attacks(game, it, one);
        Assert.Equal(0, Hand(game));
        game.Emit(new CombatEnded());
        foreach (var who in new[] { one, two }) game.Emit(new Attached(Put(game, "Bonesplitter"), who));
        foreach (var who in new[] { it, one }) game.Emit(new Untapped(who));
        Attacks(game, it, one, two);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Akiri_makes_a_creature_indestructible_for_its_Equipment(bool yes)
    {
        var game = Start(new Do("Bonesplitter", yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Akiri, Fearless Voyager", "{1}{R}{W}");
        var (axe, theirs) = (Put(game, "Bonesplitter"), Put(game, "Bonesplitter", P1));
        game.Emit(new Attached(theirs, Foe(game)));
        Pay(game, it, "{W}");
        Assert.Equal((false, false), (Has(game, it, "Indestructible"), Has(game, mine, "Indestructible")));
        game.Emit(new Attached(axe, mine));
        Pay(game, it, "{W}");
        Assert.Equal((!yes, yes, yes, Zone.Battlefield, false), (game.State.Object(axe).AttachedTo == mine, Tapped(game, mine), Has(game, mine, "Indestructible"), In(game, axe), Has(game, it, "Indestructible")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Fact]
    public void Akiri_unattaches_one_Equipment_and_taps_who_wore_it()
    {
        var game = Start(new Do("Vulshok Morningstar"));
        var (one, two) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Akiri, Fearless Voyager", "{1}{R}{W}");
        foreach (var (gear, on) in new[] { ("Bonesplitter", one), ("Bonesplitter", two), ("Vulshok Morningstar", two) }) game.Emit(new Attached(Put(game, gear), on));
        Pay(game, it, "{W}");
        Assert.Equal(("5/4 5/4", false, true, false, true), (PTs(game, one, two), Tapped(game, one), Tapped(game, two), Has(game, one, "Indestructible"), Has(game, two, "Indestructible")));
    }

    [Theory]
    [InlineData("Forest", "")]
    [InlineData("Shock", "Foe")]
    public void Saprazzan_Breaker_cannot_be_blocked_after_milling_a_land(string card, string blocker)
    {
        var game = Start();
        var foe = Foe(game);
        var top = Top(game, card);
        var it = Play(game, "Saprazzan Breaker", "{4}{U}");
        Pay(game, it, "{U}");
        Assert.Equal(Zone.Graveyard, In(game, top));
        Assert.Equal(blocker, Blocks(game, [it], (foe, it)));
    }

    [Fact]
    public void Vengeful_Archon_gives_back_what_it_prevents()
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game);
        var it = Play(game, "Vengeful Archon", "{4}{W}{W}{W}");
        Assert.Equal(("7/7", true), (PT(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{4}", x: true);
        Assert.Equal("20:20", Lives(game));
        Hit(game, foe, P0, 3);
        Assert.Equal("20:17", Lives(game));
        Hit(game, foe, P0, 3);
        Assert.Equal("18:16", Lives(game));
        Hit(game, foe, P0, 3);
        Assert.Equal("15:16", Lives(game));
        Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Source == it && x is { Combat: false, Amount: 3 });
        Pay(game, it, "{4}", x: true);
        Next(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal("12:16", Lives(game));
    }

    // ---- Copies -------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("{U}{R}", "{2}{U}", "instant", "Shock", "Firebolt", "Open Fire")]
    [InlineData("{R}{R}", "{2}{R}", "sorcery", "Firebolt", "Shock", "Lava Axe")]
    public void Izzet_Guildmage_copies_a_cheap_spell_of_yours_with_an_ability_for_each_kind(string cost, string mana, string text, string spell, string other, string dear)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "Izzet Guildmage", cost);
        void No(string card, PlayerId by)
        {
            Cast(game, card, by, settle: false);
            Assert.False(Offered(game, it, mana, text));
            Settle(game);
        }
        No("Shock", P1);
        No(other, P0);
        No(dear, P0);
        var (foe, life) = (Foe(game, 1, 9), Life(game, P1));
        Cast(game, spell, settle: false);
        Wants(game, "Foe");
        Pay(game, it, mana, text, settle: false);
        ResolveTop(game);
        Assert.Equal(2, game.State.Stack.Count);
        Settle(game);
        Assert.Equal((2, life - 2), (Damage(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData("Lightning Bolt", 14)]
    [InlineData("Lava Axe", 10)]
    public void Nivix_Guildmage_loots_and_copies_any_instant_or_sorcery_of_yours(string spell, int life)
    {
        var game = Start(new Do("P1", yes: false), new Do("P0"));
        Hold(game, "Opt");
        var it = Play(game, "Nivix Guildmage", "{U}{R}");
        Pay(game, it, "{1}{U}{R}", "draw a card");
        Assert.Equal((1, 1), (Hand(game), game.P0().Graveyard.Count));
        Cast(game, "Shock", P1, settle: false);
        Assert.False(Offered(game, it, "{2}{U}{R}", "copy"));
        Settle(game);
        Cast(game, spell, settle: false);
        Pay(game, it, "{2}{U}{R}", "copy");
        Assert.Equal((life, 1), (Life(game, P1), game.Log.OfType<SpellCopied>().Count()));
    }

    [Fact]
    public void Mirror_Sheen_turns_a_copy_of_what_targets_you_against_its_caster()
    {
        var game = Start(new Do("P1"), new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Mirror Sheen", "{1}{U}{R}");
        Cast(game, "Shock", P1, settle: false);
        Assert.False(Offered(game, it, "{1}{U}{R}"));
        Settle(game);
        Assert.Equal(2, Damage(game, mine));
        Wants(game, "P0", P1);
        Cast(game, "Shock", P1, settle: false);
        Pay(game, it, "{1}{U}{R}", settle: false);
        ResolveTop(game);
        Assert.Equal("20:20", Lives(game));
        ResolveTop(game);
        Assert.Equal("20:18", Lives(game));
        Settle(game);
        Assert.Equal("18:18", Lives(game));
    }

    // ---- Tokens -------------------------------------------------------------------------------------------------

    [Fact]
    public void Pharika_makes_a_Snake_for_the_owner_of_a_dead_creature_and_is_one_with_seven_devotion()
    {
        var game = Start(new Do("Shock|Foe|Mine"));
        Dead(game, "Shock", P1);
        var (foe, mine) = (Dead(game, Creature("Foe"), P1), Dead(game, Creature("Mine")));
        var it = Play(game, "Pharika, God of Affliction", "{1}{B}{G}");
        Assert.Equal(("Black Green Enchantment", true), (Looks(game, it), Has(game, it, "Indestructible")));
        Pay(game, it, "{B}{G}");
        Assert.Equal((Zone.Exile, "", "1/1 Black Green Creature Enchantment Snake Deathtouch"), (In(game, foe), Made(game), Made(game, P1)));
        Pay(game, it, "{B}{G}");
        Assert.Equal((Zone.Exile, "1/1 Black Green Creature Enchantment Snake Deathtouch"), (In(game, mine), Made(game)));
        Assert.False(Offered(game, it, "{B}{G}"));
        Put(game, Thing("Charm", "{B}{G}{B}{G}", "Enchantment"), P0);
        Assert.Equal("Black Green Enchantment", Looks(game, it));
        Put(game, Thing("Charm", "{B}", "Enchantment"), P0);
        Assert.Equal("5/5 Black Green Creature Enchantment God", Looks(game, it));
    }

    [Theory]
    [InlineData("Chrome Dome", "{2}", "{5}", "1/3", Zone.Graveyard)]
    [InlineData("Cogwork Assembler", "{3}", "{7}", "2/3", Zone.Exile)]
    public void Chrome_Dome_and_Cogwork_Assembler_copy_an_artifact_until_the_end_step(string name, string cost, string mana, string pt, Zone gone)
    {
        var dome = name == "Chrome Dome";
        var game = Start(new Do(dome ? "Theirs|Chrome Dome|Ornithopter" : "Theirs|Ornithopter"));
        var theirs = Put(game, Rock("Theirs") with { Types = ["Artifact", "Creature"] }, P1);
        var it = Play(game, name, cost);
        var bird = Put(game, "Ornithopter");
        Assert.Equal((pt, dome ? "1/2" : "0/2", "2/2"), (PT(game, it), PT(game, bird), PT(game, theirs)));
        Count(game, bird, "+1/+1", 1);
        Pay(game, it, mana);
        var token = Tokens(game).Single();
        Assert.Equal((dome ? "Ornithopter" : "Theirs", true, dome ? "1/2" : "2/2"), (token.Card.Name, Has(game, token.Id, "Haste"), PT(game, token.Id)));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Equal(gone == Zone.Graveyard ? 1 : 0, game.Log.OfType<Sacrificed>().Count(x => x.Object == token.Id));
        Assert.Equal(Zone.Battlefield, In(game, bird));
    }

    [Fact]
    public void Rakdos_Guildmage_shrinks_for_a_card_and_lends_a_Goblin()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Rakdos Guildmage", "{B}{R}");
        Assert.False(Offered(game, it, "{3}{B}", "-2/-2"));
        var card = Hold(game, "Shock");
        Pay(game, it, "{3}{B}", "-2/-2");
        Assert.Equal((Zone.Graveyard, "2/3"), (In(game, card), PT(game, foe)));
        Pay(game, it, "{3}{R}", "create");
        Assert.Equal("2/1 Red Creature Goblin Haste", Made(game));
        Begin(game, Step.End);
        Assert.Equal((0, 0), (Tokens(game).Count, game.Log.OfType<Sacrificed>().Count()));
        Pay(game, it, "{3}{R}", "create");
        Assert.Single(Tokens(game));
        Next(game, P1);
        Assert.Equal((1, "4/5"), (Tokens(game).Count, PT(game, foe)));
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Faerie_Formation_makes_a_Faerie_and_draws()
    {
        var game = Start();
        var it = Play(game, "Faerie Formation", "{4}{U}");
        Assert.Equal(("5/4", true), (PT(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{3}{U}");
        Assert.Equal(("1/1 Blue Creature Faerie Flying", "1:0"), (Made(game), Hands(game)));
    }

    [Fact]
    public void Sigardas_Imprisonment_holds_a_creature_then_exiles_it_for_Blood()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Sigarda's Imprisonment", "{2}{W}");
        var mine = Mine(game);
        Assert.Equal("", Blocks(game, [mine], (foe, mine)));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.False(Attacks(game, foe));
        Assert.False(Offered(game, it, "{4}{W}", by: P1));
        Pay(game, it, "{4}{W}");
        Assert.Equal(("Exile,Graveyard", "Colorless Artifact Blood"), (Zones(game, foe, it), Made(game)));
        var blood = Tokens(game).Single().Id;
        Assert.False(Offered(game, blood, "{1}"));
        var card = Hold(game, "Shock");
        Pay(game, blood, "{1}{T}");
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, card), Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Aerid_Konstrari_makes_Heartwoods_and_grows_by_your_artifacts()
    {
        var game = Start();
        Put(game, Rock(), P1);
        var it = Play(game, "Aerid Konstrari", "{1}{R}{G}{G}");
        Assert.Equal(("Red Green Artifact Heartwood", true, "5/4"), (Made(game), Has(game, it, "Flying"), PT(game, it)));
        Assert.Equal("GR", TapsFor(game, Tokens(game)[0].Id));
        Tap(game, Tokens(game)[0].Id);
        Put(game, Rock(), P0);
        Pay(game, it, "{6}");
        Assert.Equal((2, "8/4"), (Tokens(game).Count, PT(game, it)));
        Next(game, P1);
        Assert.Equal("5/4", PT(game, it));
        Dies(game, it);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Biomechan_Engineer_lands_and_builds_a_Robot()
    {
        var game = Start(new Do("Blinkmoth Nexus|Island"));
        Shelf(game, Named("Blinkmoth Nexus"));
        var island = Shelf(game, Named("Island"));
        var it = Play(game, "Biomechan Engineer", "{G}{U}");
        var lander = Tokens(game).Single();
        Assert.Equal("Colorless Artifact Lander", Looks(game, lander.Id));
        Pay(game, it, "{8}");
        Assert.Equal((2, "Colorless Artifact Lander|2/2 Colorless Artifact Creature Robot"), (Hand(game), Made(game)));
        Pay(game, lander.Id, "{2}{T}");
        Assert.Equal((Zone.Battlefield, true, 1), (In(game, island), Tapped(game, island), Tokens(game).Count));
    }

    [Fact]
    public void Fire_Nation_Archers_burn_the_opponent_and_bring_a_Soldier()
    {
        var game = Start();
        var it = Play(game, "Fire Nation Archers", "{3}{R}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Reach")));
        Pay(game, it, "{5}");
        Assert.Equal(("20:18", "2/2 Red Creature Soldier", ""), (Lives(game), Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Necrogenesis_makes_a_Saproling_of_a_dead_creature_that_is_still_there(bool gone)
    {
        var game = Start(new Do("Shock|Foe"));
        Dead(game, "Shock");
        var it = Play(game, "Necrogenesis", "{B}{G}");
        Assert.False(Offered(game, it, "{2}"));
        var foe = Dead(game, Creature("Foe"), P1);
        Pay(game, it, "{2}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((gone ? Zone.Hand : Zone.Exile, gone ? "" : "1/1 Green Creature Saproling", ""), (In(game, foe), Made(game), Made(game, P1)));
    }

    [Fact]
    public void Ingris_Stingerquills_attackers_sting_and_Cadets_attack_at_once()
    {
        var game = Start();
        var it = Play(game, "Ingris Stingerquill", "{B}{R}{R}");
        Assert.Equal(("1/4", true), (PT(game, it), Has(game, it, "Flying")));
        var mine = Cast(game, Creature("Mine"));
        Pay(game, it, "{4}");
        var cadet = Tokens(game).Single();
        Assert.Equal(("Cadet", "2/2 Colorless Creature Soldier Wizard", true, true), (cadet.Card.Name, Looks(game, cadet.Id), Has(game, mine, "Haste"), Has(game, cadet.Id, "Haste")));
        var late = Cast(game, Creature("Late"));
        Assert.False(Has(game, late, "Haste"));
        Assert.True(Attacks(game, mine, cadet.Id));
        Assert.Equal("20:18", Lives(game));
        Assert.Equal(new[] { mine, cadet.Id }.Select(x => (ObjectId?)x).Order(Comparer<ObjectId?>.Create((a, b) => a.Value.Value.CompareTo(b.Value.Value))), game.Log.OfType<DamageDealt>().Select(x => x.Source).OrderBy(x => x.Value.Value));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.False(Has(game, mine, "Haste"));
        Attacks(game, Foe(game));
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void King_Darien_leads_raises_Soldiers_and_dies_for_the_tokens()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "King Darien XLVIII", "{1}{G}{W}");
        Assert.Equal("4/5 4/5 2/3", PTs(game, mine, foe, it));
        Pay(game, it, "{3}{G}{W}", "put a");
        Assert.Equal(("2/2 White Creature Soldier", "3/4"), (Made(game), PT(game, it)));
        var token = Tokens(game).Single().Id;
        Pay(game, it, "", "sacrifice");
        Assert.Equal((Zone.Graveyard, "1/1", true, true, false), (In(game, it), PT(game, token), Has(game, token, "Hexproof"), Has(game, token, "Indestructible"), Has(game, mine, "Hexproof")));
        Next(game, P1);
        Assert.False(Has(game, token, "Hexproof"));
    }

    // ---- Damage -------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Serra Angel", 15)]
    [InlineData("Forest", 20)]
    [InlineData("", 20)]
    public void Planeswalkers_Fury_burns_for_the_card_revealed(string card, int life)
    {
        var game = Start();
        if (card != "") Hold(game, card, P1);
        Hold(game, "Ancient Hellkite");
        var it = Play(game, "Planeswalker's Fury", "{2}{R}");
        OnlyAsASorcery(game, it, "{3}{R}");
        Pay(game, it, "{3}{R}");
        Assert.Equal((life, 20, card, card == "" ? 0 : 1), (Life(game, P1), Life(game), Shown(game), Hand(game, P1)));
    }

    [Fact]
    public void Goblin_Cannon_fires_for_each_activation_and_is_sacrificed_by_the_first()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Goblin Cannon", "{4}");
        for (var i = 0; i < 3; i++) Pay(game, it, "{2}", settle: false);
        ResolveTop(game);
        Assert.Equal((19, Zone.Graveyard), (Life(game, P1), In(game, it)));
        Settle(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Marjhan_needs_an_Island_to_live_and_one_of_theirs_to_attack()
    {
        var game = Start();
        Lands(game, 1);
        Lands(game, 1, "Island", P1);
        var island = Lands(game, 1, "Island")[0];
        var it = Play(game, "Marjhan", "{5}{U}{U}");
        Assert.Equal("8/8", PT(game, it));
        Assert.True(Attacks(game, it));
        game.Emit(new CombatEnded());
        Assert.True(Tapped(game, it));
        Untaps(game, P1);
        Untaps(game, P0);
        Assert.Equal((true, false), (Tapped(game, it), Tapped(game, island)));
        Dies(game, island);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), game.Log.OfType<Sacrificed>().Count()));
    }

    [Fact]
    public void Marjhan_cannot_attack_a_player_without_an_Island()
    {
        var game = Start();
        Lands(game, 1, "Island");
        var it = Play(game, "Marjhan", "{5}{U}{U}");
        Assert.False(Attacks(game, it));
    }

    [Fact]
    public void Marjhan_untaps_for_a_creature_in_your_upkeep_and_hits_attackers_on_the_ground()
    {
        var game = Start(new Do("Mine|Flyer|Foe"));
        Lands(game, 1, "Island");
        var mine = Mine(game);
        var it = Play(game, "Marjhan", "{5}{U}{U}");
        Tap(game, it);
        Assert.False(Offered(game, it, "{U}{U}", "untap"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{U}{U}", "untap"));
        var (foe, flyer, home) = (Foe(game), Foe(game, name: "Flyer", has: "Flying"), Foe(game, name: "Home"));
        Assert.False(Offered(game, it, "{U}{U}", "-1/-0"));
        Assert.True(Attacks(game, foe, flyer));
        Pay(game, it, "{U}{U}", "-1/-0");
        Pay(game, it, "{U}{U}", "-1/-0");
        Assert.Equal(("6/8", 2, 0), (PT(game, it), Damage(game, foe), Damage(game, flyer) + Damage(game, home)));
        game.Emit(new CombatEnded());
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{U}{U}", "untap");
        Assert.Equal((Zone.Graveyard, false, "8/8"), (In(game, mine), Tapped(game, it), PT(game, it)));
    }

    [Fact]
    public void Burning_Palm_Efreet_burns_a_flyer_out_of_the_sky()
    {
        var game = Start(new Do("Ground|Foe"));
        Foe(game, name: "Ground");
        var foe = Foe(game, has: "Flying");
        var it = Play(game, "Burning Palm Efreet", "{2}{R}{R}");
        Pay(game, it, "{1}{R}{R}");
        Assert.Equal((2, false), (Damage(game, foe), Has(game, foe, "Flying")));
        Assert.False(Offered(game, it, "{1}{R}{R}"));
        Next(game, P1);
        Assert.True(Has(game, foe, "Flying"));
    }

    [Theory]
    [InlineData("{G}", "Forest", "forestwalk")]
    [InlineData("{B}", "Swamp", "swampwalk")]
    public void Wormwood_Dryad_walks_for_a_point_of_damage(string mana, string land, string text)
    {
        var game = Start();
        var foe = Foe(game);
        Lands(game, 1, land, P1);
        var it = Play(game, "Wormwood Dryad", "{2}{G}");
        Assert.Equal("Foe", Blocks(game, [it], (foe, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Pay(game, it, mana, text);
        Assert.Equal("19:20", Lives(game));
        Assert.Equal("", Blocks(game, [it], (foe, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("Foe", Blocks(game, [it], (foe, it)));
    }

    [Fact]
    public void Wormwood_Dryad_walks_only_through_the_land_it_paid_for()
    {
        var game = Start();
        var foe = Foe(game);
        Lands(game, 1, "Swamp", P1);
        var it = Play(game, "Wormwood Dryad", "{2}{G}");
        Pay(game, it, "{G}", "forestwalk");
        Assert.Equal("Foe", Blocks(game, [it], (foe, it)));
    }

    [Fact]
    public void Electric_Eel_shocks_you_as_it_enters_and_as_it_grows()
    {
        var game = Start();
        var it = Play(game, "Electric Eel", "{U}");
        Assert.Equal(("19:20", "1/1"), (Lives(game), PT(game, it)));
        Pay(game, it, "{R}{R}");
        Assert.Equal(("18:20", "3/1"), (Lives(game), PT(game, it)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    // ---- At the beginning of the next end step ------------------------------------------------------------------

    [Theory]
    [InlineData("{W}")]
    [InlineData("{U}")]
    public void Mistmeadow_Witch_takes_a_creature_away_until_the_end_step(string half)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        var it = Play(game, "Mistmeadow Witch", "{1}" + half);
        Pay(game, it, "{2}{W}{U}");
        Assert.Equal((Zone.Exile, 1), (In(game, foe), game.State.Battlefield.Count()));
        Begin(game, Step.End);
        Assert.Equal((1, 2), (On(game, "Foe", P1), game.State.Battlefield.Count()));
    }

    [Fact]
    public void Rakalite_prevents_one_damage_each_time_and_goes_home_at_the_end()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Rakalite", "{6}");
        Pay(game, it, "{2}");
        Pay(game, it, "{2}");
        Wants(game, "P0");
        Pay(game, it, "{2}");
        var foe = Foe(game);
        Hit(game, foe, mine, 3);
        Hit(game, foe, mine, 1);
        Hit(game, foe, P0, 1);
        Hit(game, foe, P0, 1);
        Assert.Equal((2, 19, Zone.Battlefield), (Damage(game, mine), Life(game), In(game, it)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Rakalite_destroyed_before_the_end_stays_in_the_graveyard()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Rakalite", "{6}");
        Pay(game, it, "{2}");
        Dies(game, it);
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Crazed_Armodon_rages_once_and_is_destroyed()
    {
        var game = Start();
        var it = Play(game, "Crazed Armodon", "{2}{G}{G}");
        Pay(game, it, "{G}");
        Assert.Equal(("6/3", true, false), (PT(game, it), Has(game, it, "Trample"), Offered(game, it, "{G}")));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, it), game.Log.OfType<Destroyed>().Count(), game.Log.OfType<Sacrificed>().Count()));
    }

    [Fact]
    public void Crazed_Armodon_that_cannot_be_destroyed_calms_down()
    {
        var game = Start();
        var it = Put(game, Named("Crazed Armodon") with { Keywords = ["Indestructible"] }, P0);
        Pay(game, it, "{G}");
        Begin(game, Step.End);
        Next(game, P1);
        Assert.Equal((Zone.Battlefield, "3/3", false, true), (In(game, it), PT(game, it), Has(game, it, "Trample"), Offered(game, it, "{G}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Meek_Attack_sends_in_a_small_creature_for_a_turn(bool yes)
    {
        var game = Start(new Do("Large|Rock|Meek", yes: yes));
        Hold(game, Creature("Large", 3, 3));
        Hold(game, Rock());
        var meek = Hold(game, Creature("Meek", 2, 3));
        var it = Play(game, "Meek Attack", "{2}{R}");
        Pay(game, it, "{1}{R}");
        if (!yes)
        {
            Assert.Equal(3, Hand(game));
            return;
        }
        Assert.Equal((Zone.Battlefield, true, 2), (In(game, meek), Has(game, meek, "Haste"), Hand(game)));
        Assert.True(Attacks(game, meek));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 1), (In(game, meek), game.Log.OfType<Sacrificed>().Count()));
    }

    [Fact]
    public void Meek_Attack_lets_a_creature_be_that_has_left_and_come_back()
    {
        var game = Start(new Do("Flickering Spirit"));
        Hold(game, "Flickering Spirit");
        var it = Play(game, "Meek Attack", "{2}{R}");
        Pay(game, it, "{1}{R}");
        Pay(game, game.State.Battlefield.Single(x => x.Card.Name == "Flickering Spirit").Id, "{3}{W}");
        Assert.False(Has(game, game.State.Battlefield.Single(x => x.Card.Name == "Flickering Spirit").Id, "Haste"));
        Begin(game, Step.End);
        Assert.Equal(1, On(game, "Flickering Spirit"));
    }

    [Fact]
    public void Krovikan_Elementalist_strengthens_any_and_lifts_its_own_to_their_end()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Krovikan Elementalist", "{B}{B}");
        Pay(game, it, "{2}{R}", "+1/+0");
        Assert.Equal("5/5", PT(game, foe));
        Pay(game, it, "{U}{U}", "flying");
        Assert.Equal((true, false), (Has(game, mine, "Flying"), Has(game, foe, "Flying")));
        Begin(game, Step.End);
        Assert.Equal(("Graveyard,Battlefield,Battlefield", 1), (Zones(game, mine, foe, it), game.Log.OfType<Sacrificed>().Count()));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, foe));
    }

    [Fact]
    public void Wine_of_Blood_and_Iron_doubles_a_power_and_is_gone_at_the_end()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Wine of Blood and Iron", "{3}");
        Pay(game, it, "{4}", settle: false);
        Count(game, foe, "+1/+1", 1);
        Settle(game);
        Assert.Equal(("10/6", Zone.Battlefield), (PT(game, foe), In(game, it)));
        Count(game, foe, "+1/+1", 1);
        Assert.Equal("11/7", PT(game, foe));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), game.Log.OfType<Sacrificed>().Count()));
        Next(game, P1);
        Assert.Equal("6/7", PT(game, foe));
    }

    [Fact]
    public void Deathknell_Kami_grows_dies_and_returns_a_cheap_Spirit()
    {
        var game = Start(new Do("Dear|Bear|Cheap"));
        Dead(game, Creature("Dear", type: "Spirit"));
        Dead(game, Creature("Bear", cost: "{G}"));
        var cheap = Dead(game, Creature("Cheap", type: "Spirit", cost: "{W}"));
        var it = Play(game, "Deathknell Kami", "{1}{B}");
        Assert.Equal(("0/1", true), (PT(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal("2/3", PT(game, it));
        Begin(game, Step.End);
        Assert.Equal(("Graveyard,Hand", 1, 1), (Zones(game, it, cheap), Hand(game), game.Log.OfType<Sacrificed>().Count()));
    }

    [Theory]
    [InlineData(false, Zone.Graveyard)]
    [InlineData(true, Zone.Battlefield)]
    public void War_Barge_drowns_its_passenger_if_it_leaves_this_turn(bool later, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        Lands(game, 1, "Island", P1);
        var it = Play(game, "War Barge", "{4}");
        Pay(game, it, "{3}");
        Assert.Equal("", Blocks(game, [mine], (foe, mine)));
        Assert.Equal(Zone.Battlefield, In(game, mine));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        if (later)
        {
            Next(game, P1);
            Next(game, P0);
            Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
        }
        else
        {
            Wants(game, "Mine");
            Cast(game, "Regenerate");
        }
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((zone, Zone.Battlefield), (In(game, mine), In(game, foe)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hoard_Smelter_Dragon_grows_by_the_artifact_even_if_it_holds(bool holds)
    {
        var game = Start(new Do("Foe|Relic"));
        Foe(game);
        var relic = Put(game, Rock("Relic", "{3}{U}") with { Keywords = holds ? ["Indestructible"] : [] }, P1);
        var it = Play(game, "Hoard-Smelter Dragon", "{4}{R}{R}");
        Assert.True(Has(game, it, "Flying"));
        Pay(game, it, "{3}{R}");
        Assert.Equal((holds ? Zone.Battlefield : Zone.Graveyard, "9/5"), (In(game, relic), PT(game, it)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, it));
    }

    [Theory]
    [InlineData(0, "1,1,0")]
    [InlineData(1, "0,1,0")]
    public void Lethal_Vapors_kill_all_that_enters_until_a_player_gives_up_a_turn(int payer, string turns)
    {
        var game = Start();
        var it = Play(game, "Lethal Vapors", "{2}{B}{B}");
        var mine = Cast(game, Creature("Mine"));
        var foe = Foe(game);
        Settle(game);
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine, foe));
        Pay(game, it, by: new PlayerId(payer));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal(Zone.Battlefield, In(game, Cast(game, Creature("Late"))));
        var before = game.Log.Count;
        game.Run(4);
        Assert.Equal(turns, string.Join(",", game.Log.Skip(before).OfType<TurnBegan>().Select(x => x.Player.Value)));
    }

    // ---- The rest -----------------------------------------------------------------------------------------------

    [Fact]
    public void Elvish_Vatkeeper_hatches_a_token_twice_as_large()
    {
        var game = Start();
        var it = Play(game, "Elvish Vatkeeper", "{1}{B}{G}");
        Assert.Equal("3/3", PT(game, it));
        var (one, two) = (Tokens(game).Single().Id, 0);
        Assert.Equal(("Colorless Artifact Incubator", 2), (Looks(game, one), Counters(game, one)));
        Pay(game, it, "{5}");
        Assert.Equal(("4/4 Colorless Artifact Creature Phyrexian", 4), (Looks(game, one), Counters(game, one)));
        Assert.False(Offered(game, it, "{5}"));
        Put(game, "Elvish Vatkeeper");
        Settle(game);
        var other = Tokens(game).Single(x => x.Id != one).Id;
        Pay(game, other, "{2}");
        Assert.Equal(("2/2 Colorless Artifact Creature Phyrexian", 0), (Looks(game, other), two));
    }

    [Theory]
    [InlineData("{2}{B}{B}", Zone.Battlefield)]
    [InlineData("{2}{B}{B}{3}", Zone.Graveyard)]
    public void Gandalf_has_ward_three(string mana, Zone zone)
    {
        var game = Start(second: new Do("Gandalf, Wandering Wizard"));
        var it = Play(game, "Gandalf, Wandering Wizard", "{4}{U}");
        var murder = Hold(game, "Murder", P1);
        Pool(game, mana == "{2}{B}{B}" ? "{1}{B}{B}" : "{4}{B}{B}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == murder), P1);
        Settle(game);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Gandalf_goes_back_to_his_owners_library_who_draws_three()
    {
        var game = Start();
        var it = Play(game, "Gandalf, Wandering Wizard", "{4}{U}");
        game.Emit(new ControlChanged(it, P1));
        var library = Library(game);
        Pay(game, it, "{6}", by: P1);
        Assert.Equal(("3:0", library + 1 - 3, true, 0), (Hands(game), Library(game), Shuffled(game), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData("Armistice", "{2}{W}", "{3}{W}{W}", "20:23", "")]
    [InlineData("River Hoopoe", "{G}{U}", "{3}{G}{U}", "22:20", "Flying")]
    public void Armistice_and_River_Hoopoe_gain_life_for_someone_and_draw(string name, string cost, string mana, string lives, string keyword)
    {
        var game = Start();
        var it = Play(game, name, cost);
        if (keyword != "") Assert.Equal(("1/3", true), (PT(game, it), Has(game, it, keyword)));
        Pay(game, it, mana);
        Assert.Equal((lives, "1:0"), (Lives(game), Hands(game)));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Kefnet_fights_with_seven_cards_in_hand(int cards, bool fights)
    {
        var game = Start();
        var it = Play(game, "Kefnet the Mindful", "{2}{U}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Indestructible")));
        for (var i = 0; i < cards; i++) Hold(game, "Shock");
        for (var i = 0; i < 9; i++) Hold(game, "Shock", P1);
        Assert.Equal(fights, Attacks(game, it));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Next(game, P1);
        var foe = Foe(game);
        Assert.Equal(fights ? "Kefnet the Mindful" : "", Blocks(game, [foe], (it, foe)));
    }

    [Theory]
    [InlineData(true, Zone.Hand, 2)]
    [InlineData(false, Zone.Battlefield, 1)]
    public void Kefnet_draws_and_may_return_a_land_of_yours(bool yes, Zone zone, int hand)
    {
        var game = Start(new Do("Island|Forest", yes: yes));
        Lands(game, 1, "Island", P1);
        var land = Lands(game, 1)[0];
        var it = Play(game, "Kefnet the Mindful", "{2}{U}");
        Pay(game, it, "{3}{U}");
        Assert.Equal((zone, hand), (In(game, land), Hand(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Gretchen_Titchwillow_draws_a_land_to_put_down(bool yes, int lands)
    {
        var game = Start(new Do("Shock|Island", yes: yes));
        Hold(game, "Shock");
        Top(game, "Island");
        Tap(game, PlayLand(game, "Snow-Covered Forest"));
        var it = Play(game, "Gretchen Titchwillow", "{G}{U}");
        Assert.Equal("0/4", PT(game, it));
        Pay(game, it, "{2}{G}{U}");
        Assert.Equal((lands, 2 - lands), (On(game, "Island"), Hand(game)));
        if (yes) Assert.False(game.State.Battlefield.Single(x => x.Card.Name == "Island").Tapped);
    }

    [Fact]
    public void Geology_Enthusiast_digs_up_Powerstones_and_grows()
    {
        var game = Start();
        var it = Play(game, "Geology Enthusiast", "{3}{U}{U}");
        Begin(game, Step.End);
        var stone = Tokens(game).Single();
        Assert.Equal(("Colorless Artifact Powerstone", true), (Looks(game, stone.Id), stone.Tapped));
        Next(game, P1, Step.End);
        Assert.Single(Tokens(game));
        Pay(game, it, "{6}");
        Assert.Equal((1, "3/6"), (Hand(game), PT(game, it)));
        game.Emit(new Untapped(stone.Id));
        Next(game, P0);
        Assert.Equal((true, false), (Castable(game, Hold(game, Rock()), ""), Castable(game, Hold(game, Thing("Charm", "{1}", "Enchantment")), "")));
        Assert.True(Offered(game, it, "{5}"));
    }

    [Theory]
    [InlineData("Aerial Caravan", "{4}{U}{U}", "{1}{U}{U}", "4/3")]
    [InlineData("Zuko, Exiled Prince", "{3}{R}", "{3}", "4/3")]
    public void Aerial_Caravan_and_Zuko_play_the_top_card_this_turn(string name, string cost, string mana, string pt)
    {
        var game = Start();
        var (bear, land, late) = (Top(game, Bear), Top(game, "Island"), Top(game, "Shock"));
        var it = Play(game, name, cost);
        Assert.Equal((pt, name == "Aerial Caravan"), (PT(game, it), Has(game, it, "Flying")));
        for (var i = 0; i < 3; i++) Pay(game, it, mana);
        Assert.Equal("Exile,Exile,Exile", Zones(game, bear, land, late));
        Assert.Equal((false, true, false), (Castable(game, bear, "{1}"), Castable(game, bear, "{1}{G}"), game.LegalActions(P1).OfType<CastSpell>().Any(x => x.Card == late)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        Assert.Equal("Battlefield,Battlefield", Zones(game, bear, land));
        Assert.True(Castable(game, late, "{R}"));
        Next(game, P1);
        Assert.Equal((false, Zone.Exile), (Castable(game, late, "{R}"), In(game, late)));
        Next(game, P0);
        Assert.False(Castable(game, late, "{R}"));
    }

    [Fact]
    public void Zuko_bends_fire_that_lasts_until_the_end_of_combat()
    {
        var game = Start();
        var it = Play(game, "Zuko, Exiled Prince", "{3}{R}");
        Assert.True(Attacks(game, it));
        Assert.Equal((3, 3), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
        Go(game, Step.DeclareBlockers, it);
        Go(game, Step.CombatDamage, it);
        Assert.Equal((3, 16), (game.P0().Pool.Total, Life(game, P1)));
        Go(game, Step.EndCombat, it);
        Go(game, Step.Main2);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Golos_may_find_any_land(bool yes)
    {
        var game = Start(new Do("Shock|Blinkmoth Nexus", yes: yes));
        var land = Shelf(game, Named("Blinkmoth Nexus"));
        var it = Play(game, "Golos, Tireless Pilgrim", "{5}");
        Assert.Equal(("3/5 Colorless Artifact Creature Scout", yes ? Zone.Battlefield : Zone.Library, yes), (Looks(game, it), In(game, land), Tapped(game, land)));
    }

    [Fact]
    public void Golos_plays_three_cards_for_nothing_this_turn()
    {
        var game = Start(new Do("P1", no: "search"));
        var it = Play(game, "Golos, Tireless Pilgrim", "{5}");
        var cards = Stack(game, P0, "Serra Angel", "Island", "Lava Axe", "Shock");
        Pay(game, it, "{2}{W}{U}{B}{R}{G}");
        Assert.Equal("Exile,Exile,Exile,Library", Zones(game, cards));
        Pool(game, "");
        foreach (var card in new[] { cards[0], cards[2] })
        {
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
        }
        Assert.Equal(("Battlefield,Exile,Graveyard", 15), (Zones(game, cards[..3]), Life(game, P1)));
        Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == cards[1]);
        Next(game, P1);
        Next(game, P0);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == cards[1]);
    }

    // ---- Played beside them: siblings of what was mended ---------------------------------------------------------

    [Theory]
    [InlineData(false, Zone.Hand)]
    [InlineData(true, Zone.Graveyard)]
    public void Phelddagrif_killed_in_response_does_not_come_back_from_the_graveyard(bool killed, Zone zone)
    {
        var game = Start();
        var it = Put(game, "Phelddagrif");
        Pay(game, it, "{U}", "return", settle: false);
        if (killed) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((zone, 1), (In(game, it), Hand(game, P1)));
    }

    [Fact]
    public void Nurgles_Conscription_exiles_the_graveyard_it_took_from()
    {
        var game = Start(new Do("Foe"));
        var (foe, shock, mine) = (Dead(game, Creature("Foe"), P1), Dead(game, "Shock", P1), Dead(game, "Shock"));
        Cast(game, "Nurgle's Conscription");
        Assert.Equal(("Battlefield,Exile,Graveyard", P0, true), (Zones(game, foe, shock, mine), Whose(game, foe), Tapped(game, foe)));
    }

    [Fact]
    public void Ral_Leyline_Prodigy_casts_instants_and_sorceries_among_eight_cards_for_nothing_this_turn()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Ral, Monsoon Mage // Ral, Leyline Prodigy");
        Assert.True(game.Transform(it, toBack: true));
        Count(game, it, "loyalty", 8);
        var cards = Stack(game, P0, "Serra Angel", "Lava Axe", "Island", "Shock", "Opt", "Opt", "Opt", "Shock", "Shock");
        Pay(game, it, text: "top eight");
        Assert.Equal("Exile,Exile,Exile,Exile,Exile,Exile,Exile,Exile,Library", Zones(game, cards));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        var offered = game.LegalActions(P0);
        Assert.Equal(6, offered.OfType<CastSpell>().Count());
        Assert.Empty(offered.OfType<PlayLand>());
        game.Take(offered.OfType<CastSpell>().First(x => x.Card == cards[1]), P0);
        Settle(game);
        Assert.Equal(15, Life(game, P1));
        Next(game, P1);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Caves_of_Chaos_Adventurer_plays_the_top_card_this_turn_and_for_nothing_after_a_dungeon(bool dungeon)
    {
        var game = Start();
        if (dungeon) game.Emit(new DungeonCompleted(P0));
        var it = Enter(game, "Caves of Chaos Adventurer");
        var top = Top(game, Bear);
        Assert.True(Attacks(game, it));
        Assert.Equal(Zone.Exile, In(game, top));
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        bool Free()
        {
            Pool(game, "");
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == top);
        }
        Assert.Equal((dungeon, true), (Free(), Castable(game, top, "{1}{G}") || dungeon));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((false, false), (Free(), Castable(game, top, "{1}{G}")));
    }

    [Theory]
    [InlineData(false, Zone.Hand)]
    [InlineData(true, Zone.Graveyard)]
    public void Viashino_Sandstalker_killed_with_its_return_on_the_stack_stays_dead(bool killed, Zone zone)
    {
        var game = Start();
        var it = Put(game, "Viashino Sandstalker");
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        if (killed) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(zone, In(game, it));
    }
}
