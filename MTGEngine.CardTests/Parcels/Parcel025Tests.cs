namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 025: what stands under an ability word and is counted or asked for as a spell resolves, as a permanent enters or for as long as it is there.</summary>
public sealed class Parcel025Tests : CardPlay
{
    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Colored(string name, string cost, params string[] types) => Thing(name, cost, types) with { Colors = [.. ManaCost.Parse(cost).Colored.Keys] };

    static CardDefinition Rock => Thing("Rock", "{1}", "Artifact");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Rite => Thing("Rite", "{1}", "Sorcery");

    static CardDefinition Idol => Thing("Idol", "{2}", "Enchantment");

    static ObjectId[] Bury(Game game, CardDefinition card, int count = 1, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, who ?? P0, Zone.Graveyard))];

    static ObjectId[] Hold(Game game, CardDefinition card, int count = 1, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, who ?? P0, Zone.Hand))];

    static ObjectId[] Some(Game game, CardDefinition card, int count, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, who ?? P0))];

    /// <summary>Lands that pay for nothing; the other player has all five types.</summary>
    static ObjectId[] Domain(Game game, string names, string theirs = "Plains Island Swamp Mountain Forest")
    {
        foreach (var name in theirs.Split(' ', StringSplitOptions.RemoveEmptyEntries)) game.Emit(new Tapped(Put(game, name, P1)));
        ObjectId[] lands = [.. names.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => Put(game, x.Replace('_', ' ')))];
        foreach (var land in lands) game.Emit(new Tapped(land));
        return lands;
    }

    static (int Mine, int Theirs) Lives(Game game) => (Life(game), Life(game, P1));

    static int Grave(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static int Exiled(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Exile.Count;

    static string Damages(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => game.State.Object(x).Damage));

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Who(Game game, string keyword, params ObjectId[] ids) => string.Concat(ids.Select(x => Has(game, x, keyword) ? "y" : "n"));

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static string Names(Game game, Zone zone, PlayerId? of = null)
    {
        var player = game.State.Player(of ?? P0);
        var ids = zone == Zone.Hand ? player.Hand : zone == Zone.Graveyard ? player.Graveyard : zone == Zone.Exile ? player.Exile : player.Library;
        return string.Join(",", ids.Select(x => game.State.Object(x).Card.Name).Order());
    }

    static void Stack(Game game, PlayerId who, params CardDefinition[] fromTheTop)
    {
        foreach (var card in fromTheTop.Reverse()) Top(game, card, who);
    }

    /// <summary>Leaves this many cards in a library.</summary>
    static void Deplete(Game game, int left = 0, PlayerId? of = null)
    {
        foreach (var id in game.State.Player(of ?? P0).Library.Skip(left).ToList()) game.MoveToZone(id, Zone.Exile);
    }

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PoolEmptied(P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps.DefaultIfEmpty(Step.Main1)) Combat(game, step, []);
    }

    /// <summary>The moment a spell is cast: "main", "second main", "upkeep" or the other player's main phase.</summary>
    static void At(Game game, string when)
    {
        if (when == "upkeep") Begin(game, Step.Upkeep);
        if (when == "second main") Begin(game, Step.Main2);
        if (when == "their main") Turn(game, P1);
    }

    /// <summary>Casts a card from the hand with just this mana in the pool.</summary>
    static ObjectId Spend(Game game, string card, string mana, PlayerId? by = null, bool settle = true) => Spend(game, Hold(game, Named(card), 1, by)[0], mana, by, settle);

    static ObjectId Spend(Game game, ObjectId card, string mana, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        Assert.True(Castable(game, card, mana, who), "not castable");
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle) Settle(game);
        game.Emit(new SummoningSicknessCleared(who));
        return card;
    }

    /// <summary>The least generic mana a card can be cast for beside the colored mana given; -1 if it can't be.</summary>
    static int Price(Game game, ObjectId card, string colored)
    {
        for (var n = 0; n <= 15; n++)
            if (Castable(game, card, colored + (n > 0 ? $"{{{n}}}" : ""))) return n;
        return -1;
    }

    /// <summary>Casts a card for its colored mana and what generic mana it costs now, which it returns.</summary>
    static int Pays(Game game, ObjectId card, string colored)
    {
        var price = Price(game, card, colored);
        Spend(game, card, colored + (price > 0 ? $"{{{price}}}" : ""));
        return price;
    }

    static void Poison(Game game, int theirs, int mine = 5)
    {
        game.Emit(new PoisonChanged(P1, theirs));
        game.Emit(new PoisonChanged(P0, mine));
    }

    /// <summary>Divides counters among targets as told.</summary>
    sealed class Dividing(string wants, params (string Name, int Count)[] shares) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseNumber { Prompt: var asked } && shares.FirstOrDefault(x => asked.Contains(x.Name)) is { Name: not null } share
                ? new DecisionResponse(Number: share.Count)
                : new Do(wants).Decide(state, decision);
    }

    // ---- Addendum --------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("main", 5)]
    [InlineData("second main", 5)]
    [InlineData("upkeep", 3)]
    [InlineData("their main", 3)]
    public void Summary_Judgment_hits_a_tapped_creature_harder_in_your_main_phase(string when, int damage)
    {
        var game = Start(new Do("Calm|Foe"));
        var (calm, foe) = (Foe(game, 2, 9, "Calm"), Foe(game, 2, 9));
        game.Emit(new Tapped(foe));
        At(game, when);
        Play(game, "Summary Judgment", "{1}{W}");
        Assert.Equal($"0,{damage}", Damages(game, calm, foe));
    }

    [Theory]
    [InlineData("main", true, "Dear,Trick,Trick,Trick,Trick,Trick", 1)]
    [InlineData("main", false, "Dear,Seven,Trick,Trick,Trick,Trick,Trick", 0)]
    [InlineData("upkeep", true, "Dear,Seven,Trick,Trick,Trick,Trick,Trick", 0)]
    public void Emergency_Powers_gives_new_hands_and_a_permanent_in_your_main_phase(string when, bool yes, string hand, int put)
    {
        var game = Start(new Do("Dear|Trick|Seven", yes: yes));
        Deplete(game);
        Hold(game, Thing("Dear", "{8}", "Artifact"));
        Hold(game, Thing("Seven", "{7}", "Artifact"));
        Bury(game, Trick, 5);
        Hold(game, Rock, 2, P1);
        Bury(game, Rock, 1, P1);
        At(game, when);
        var it = Play(game, "Emergency Powers", "{5}{W}{U}");
        Assert.Equal((hand, put, 0, 0), (Names(game, Zone.Hand), On(game, "Seven"), Grave(game), Library(game)));
        Assert.Equal((7, 36, 0, Zone.Exile), (Hand(game, P1), Library(game, P1), Grave(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("main", true)]
    [InlineData("upkeep", false)]
    [InlineData("their main", false)]
    public void Arresters_Zeal_gives_flying_too_in_your_main_phase(string when, bool flies)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        At(game, when);
        Play(game, "Arrester's Zeal", "{W}");
        Assert.Equal(("4/4 2/2", flies, false), (PTs(game, mine, other), Has(game, mine, "Flying"), Has(game, other, "Flying")));
        Turn(game, P0);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData("main", false, true)]
    [InlineData("main", true, true)]
    [InlineData("upkeep", false, false)]
    public void Code_of_Constraint_taps_the_creature_for_a_turn_in_your_main_phase(string when, bool before, bool held)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 6, 6), Foe(game, name: "Other"));
        Top(game, Creature("Drawn"));
        if (before) game.Emit(new Tapped(foe));
        At(game, when);
        Play(game, "Code of Constraint", "{2}{U}");
        Assert.Equal(("2/6 2/2", held, false, 1), (PTs(game, foe, other), Tapped(game, foe), Tapped(game, other), Hand(game)));
        game.Emit(new Tapped(foe));
        game.Emit(new Tapped(other));
        Turn(game, P1, Step.Untap);
        Assert.Equal(("6/6", held, false), (PT(game, foe), Tapped(game, foe), Tapped(game, other)));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("main", "C,D,E")]
    [InlineData("their main", "A,B,C")]
    public void Precognitive_Perception_scries_first_in_your_main_phase(string when, string drawn)
    {
        var game = Start(new Do("A|B"));
        At(game, when);
        Stack(game, P0, [.. "ABCDEF".Select(x => Thing(x.ToString(), "{1}", "Artifact"))]);
        Play(game, "Precognitive Perception", "{3}{U}{U}");
        Assert.Equal(drawn, Names(game, Zone.Hand));
        Assert.Equal(when == "main" ? 1 : 0, game.Log.OfType<Scryed>().Count(x => !x.Surveil));
    }

    [Theory]
    [InlineData("main", "3/3 3/3 2/2 2/2", "yynn")]
    [InlineData("upkeep", "2/2 2/2 2/2 2/2", "nnnn")]
    public void Unbreakable_Formation_strengthens_your_creatures_in_your_main_phase(string when, string sizes, string vigilant)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, name: "Other"), Foe(game), default];
        At(game, when);
        Play(game, "Unbreakable Formation", "{2}{W}");
        all[3] = Mine(game, name: "Late");
        Assert.Equal((sizes, "yynn", vigilant), (PTs(game, all), Who(game, "Indestructible", all), Who(game, "Vigilance", all)));
        Turn(game, P1);
        Assert.Equal((sizes, "nnnn", "nnnn"), (PTs(game, all), Who(game, "Indestructible", all), Who(game, "Vigilance", all)));
    }

    // ---- Spells that cost less ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(3, 0)]
    [InlineData(2, 1)]
    public void Stoic_Rebuttal_counters_for_less_at_metalcraft(int artifacts, int price)
    {
        var game = Start();
        Some(game, Rock, artifacts);
        Some(game, Rock, 3, P1);
        var it = Hold(game, Named("Stoic Rebuttal"))[0];
        var spell = Cast(game, Rock with { Name = "Spell", Keywords = ["Flash"] }, P1, settle: false);
        Assert.Equal((price, Zone.Graveyard), (Pays(game, it, "{U}{U}"), In(game, spell)));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(2, 2)]
    public void Distorted_Curiosity_costs_less_against_a_corrupted_opponent(int poison, int price)
    {
        var game = Start();
        Poison(game, poison);
        Assert.Equal((price, 2), (Pays(game, Hold(game, Named("Distorted Curiosity"))[0], "{U}"), Hand(game)));
    }

    [Theory]
    [InlineData("nothing", 2)]
    [InlineData("land", 2)]
    [InlineData("theirs", 0)]
    [InlineData("warped", 0)]
    public void Temporal_Intervention_costs_less_in_the_void_and_takes_a_nonland_card(string gone, int price)
    {
        var game = Start(new Do("Forest|Trick"));
        Hold(game, Rock, 1, P1);
        Hold(game, Trick, 1, P1);
        Hold(game, Named("Forest"), 1, P1);
        var it = Hold(game, Named("Temporal Intervention"))[0];
        if (gone == "land") game.MoveToZone(Put(game, "Forest"), Zone.Graveyard);
        if (gone == "theirs") game.MoveToZone(Foe(game), Zone.Exile);
        if (gone == "warped")
        {
            var warp = Hold(game, Named("Susurian Voidborn"))[0];
            Pool(game, "{B}");
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == warp && Game.AlternativeName(x.Alternative) == "with warp"), P0);
            Settle(game);
        }
        Assert.Equal((price, "Forest,Rock", "Trick"), (Pays(game, it, "{B}"), Names(game, Zone.Hand, P1), Names(game, Zone.Graveyard, P1)));
    }

    [Theory]
    [InlineData("", 6)]
    [InlineData("{G}", 5)]
    [InlineData("{G}|{2}{G}|{W}{U}", 3)]
    [InlineData("{W}{U}{B}{R}{G}", 1)]
    public void Rime_Chill_costs_less_for_each_color_and_freezes_two_creatures(string costs, int price)
    {
        var game = Start(new Do("Foe|Second"));
        Put(game, "Forest");
        Put(game, Colored("Theirs", "{W}{U}{B}{R}{G}", "Enchantment"), P1);
        foreach (var cost in costs.Split('|', StringSplitOptions.RemoveEmptyEntries)) Put(game, Colored("Sign", cost, "Enchantment"), P0);
        game.Emit(new Tapped(game.State.Battlefield.First(x => x.Card.Name == "Forest").Id));
        ObjectId[] foes = [Foe(game), Foe(game, name: "Second"), Foe(game, name: "Third")];
        Assert.Equal((price, 1), (Pays(game, Hold(game, Named("Rime Chill"))[0], "{U}"), Hand(game)));
        Assert.Equal((true, true, false), (Tapped(game, foes[0]), Tapped(game, foes[1]), Tapped(game, foes[2])));
        Assert.Equal("1,1,0", string.Join(",", foes.Select(x => Counters(game, x, "stun"))));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, 0), (Tapped(game, foes[0]), Counters(game, foes[0], "stun")));
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foes[0]));
    }

    [Fact]
    public void Rime_Chill_without_a_target_still_draws()
    {
        var game = Start();
        Spend(game, "Rime Chill", "{6}{U}");
        Assert.Equal(1, Hand(game));
    }

    // ---- As many as there are colors, land types or creatures ----------------------------------------------------

    [Theory]
    [InlineData("{W}{U}|{2}{U}", 2, 23)]
    [InlineData("", 0, 21)]
    public void Elemental_Spectacle_makes_an_elemental_for_each_color(string costs, int made, int life)
    {
        var game = Start();
        Mine(game, cost: "{3}");
        Foe(game, cost: "{R}{G}");
        foreach (var cost in costs.Split('|', StringSplitOptions.RemoveEmptyEntries)) Put(game, Colored("Sign", cost, "Enchantment"), P0);
        Play(game, "Elemental Spectacle", "{5}{G}");
        Assert.Equal((string.Join("; ", Enumerable.Repeat("5/5 Red Green Creature Elemental", made)), (life, 20)), (Made(game), Lives(game)));
    }

    [Theory]
    [InlineData("Forest Forest Island", 2)]
    [InlineData("Tundra Tropical_Island Wastes", 3)]
    [InlineData("", 0)]
    public void Ordered_Migration_makes_a_bird_for_each_basic_land_type(string lands, int birds)
    {
        var game = Start();
        Domain(game, lands);
        Play(game, "Ordered Migration", "{3}{W}{U}");
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 Blue Creature Bird", birds)), Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData("{U}{U}", 1)]
    [InlineData("{3}{U}{U}", 1)]
    [InlineData("{W}{U}{U}{B}{R}{G}", 5)]
    [InlineData("{R}{R}{U}{U}", 2)]
    public void Sweep_the_Skies_makes_a_thopter_for_each_color_spent(string mana, int thopters)
    {
        var game = Start();
        Spend(game, "Sweep the Skies", mana);
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 Colorless Artifact Creature Thopter", thopters)), Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData("{3}{W}", 1)]
    [InlineData("{W}{W}{G}{G}", 2)]
    [InlineData("{W}{U}{B}{R}", 4)]
    public void Unified_Front_makes_an_ally_for_each_color_spent(string mana, int allies)
    {
        var game = Start();
        if (mana == "{3}{W}") Assert.False(Castable(game, Hold(game, Named("Unified Front"))[0], "{2}{W}"));
        Spend(game, "Unified Front", mana);
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 White Creature Ally Kor", allies)), Made(game));
    }

    [Theory]
    [InlineData("Foe", "3,3,3,0,0", 29)]
    [InlineData("Both", "3,3,3,3,0", 32)]
    [InlineData("Golem", "0,0,0,0,3", 23)]
    public void Brightflame_burns_all_that_share_a_color_with_the_target(string target, string damages, int life)
    {
        var game = Start(new Do(target));
        ObjectId[] all = [Foe(game, 2, 9), Mine(game, 2, 9), Foe(game, 2, 9, "Both", cost: "{G}{W}"), Foe(game, 2, 9, "White", cost: "{W}"), Foe(game, 2, 9, "Golem", cost: "{2}")];
        Mine(game, 2, 9, "Gray", cost: "{2}");
        Spend(game, "Brightflame", "{3}{R}{R}{W}{W}");
        Assert.Equal((damages, (life, 20)), (Damages(game, all), Lives(game)));
    }

    [Fact]
    public void Brightflame_gives_life_only_for_damage_that_was_dealt()
    {
        var game = Start(new Do("Foe"));
        var (foe, safe) = (Foe(game, 2, 1, cost: "{W}"), Put(game, "Silver Knight", P1));
        Spend(game, "Brightflame", "{4}{R}{R}{W}{W}");
        Assert.Equal((Zone.Graveyard, "0", (24, 20)), (In(game, foe), Damages(game, safe), Lives(game)));
    }

    [Theory]
    [InlineData("Dawn", "Graveyard,Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("Idol", "Battlefield,Battlefield,Battlefield,Battlefield,Graveyard")]
    public void Leave_No_Trace_destroys_all_enchantments_that_share_a_color(string target, string zones)
    {
        var game = Start(new Do(target));
        ObjectId[] all = [Put(game, Colored("Dawn", "{W}", "Enchantment"), P1), Put(game, Colored("Mist", "{W}{U}", "Enchantment"), P0), Put(game, Colored("Sun", "{1}{W}", "Enchantment"), P1),
            Put(game, Colored("Sea", "{U}", "Enchantment"), P1), Put(game, Idol, P1)];
        var others = (Foe(game, cost: "{W}"), Put(game, Idol, P0));
        Play(game, "Leave No Trace", "{1}{W}");
        Assert.Equal((zones, "Battlefield,Battlefield"), (Zones(game, all), Zones(game, others.Item1, others.Item2)));
    }

    [Theory]
    [InlineData("Swamp Swamp Plains", 3)]
    [InlineData("", 5)]
    public void Voices_from_the_Void_empties_a_hand_by_domain(string lands, int left)
    {
        var game = Start(new Do("P1"));
        Domain(game, lands);
        Hold(game, Rock, 5, P1);
        Hold(game, Rock, 2);
        Play(game, "Voices from the Void", "{4}{B}");
        Assert.Equal((left, 5 - left, 2), (Hand(game, P1), Grave(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("P0", 2, 0)]
    [InlineData("P1", 0, 3)]
    public void Allied_Strategies_counts_the_lands_of_the_player_who_draws(string target, int mine, int theirs)
    {
        var game = Start(new Do(target));
        Domain(game, "Island Island Forest", "Swamp Plains Mountain Swamp");
        Play(game, "Allied Strategies", "{4}{U}");
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Shamanic_Revelation_draws_for_all_and_gains_for_the_ferocious()
    {
        var game = Start();
        Mine(game);
        Mine(game, 4, 4);
        Mine(game, 5, 1);
        Mine(game, 3, 9);
        Foe(game, 6, 6);
        Play(game, "Shamanic Revelation", "{3}{G}{G}");
        Assert.Equal((4, 0, (28, 20)), (Hand(game), Hand(game, P1), Lives(game)));
    }

    [Theory]
    [InlineData("Forest Forest Swamp Tundra", 28)]
    [InlineData("", 20)]
    public void Wandering_Stream_gives_two_life_for_each_type(string lands, int life)
    {
        var game = Start();
        Domain(game, lands);
        Play(game, "Wandering Stream", "{2}{G}");
        Assert.Equal((life, 20), Lives(game));
    }

    [Fact]
    public void Tromp_the_Domains_sets_its_bonus_as_it_resolves()
    {
        var game = Start();
        Domain(game, "Forest Forest Swamp Island");
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Tromp the Domains", "{5}{G}");
        Put(game, "Plains");
        var late = Mine(game);
        Assert.Equal(("5/5 2/2 2/2", "ynn"), (PTs(game, mine, foe, late), Who(game, "Trample", mine, foe, late)));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Theory]
    [InlineData("Plains Plains Island", 3)]
    [InlineData("", 1)]
    public void Artillery_Blast_hits_a_tapped_creature_for_one_and_the_domain(string lands, int damage)
    {
        var game = Start(new Do("Calm|Foe"));
        Domain(game, lands);
        var (calm, foe) = (Foe(game, 2, 9, "Calm"), Foe(game, 2, 9));
        game.Emit(new Tapped(foe));
        Play(game, "Artillery Blast", "{1}{W}");
        Assert.Equal($"0,{damage}", Damages(game, calm, foe));
    }

    [Theory]
    [InlineData("Swamp Swamp Island", "6/6 5/5")]
    [InlineData("", "8/8 7/7")]
    public void Drag_to_the_Bottom_shrinks_each_creature(string lands, string sizes)
    {
        var game = Start();
        Domain(game, lands);
        var (mine, foe, weak) = (Mine(game, 9, 9), Foe(game, 8, 8), Foe(game, 1, 1));
        Play(game, "Drag to the Bottom", "{2}{B}{B}");
        Assert.Equal((sizes, Zone.Graveyard), (PTs(game, mine, foe), In(game, weak)));
        Turn(game, P1);
        Assert.Equal("9/9 8/8", PTs(game, mine, foe));
    }

    [Fact]
    public void Undercity_Upheaval_divides_counters_by_the_graveyard_it_was_cast_with()
    {
        var game = Start(new Dividing("One|Two", ("One", 2), ("Two", 1)));
        var (one, two, foe) = (Mine(game, name: "One"), Mine(game, name: "Two"), Foe(game));
        var other = Mine(game, name: "Three");
        var dead = Bury(game, Creature("Dead"), 2)[0];
        Bury(game, Thing("Golem", "{2}", "Artifact", "Creature"));
        Bury(game, Rock);
        Bury(game, Creature("Theirs"), 3, P1);
        Play(game, "Undercity Upheaval", "{1}{G}{G}", settle: false);
        game.MoveToZone(dead, Zone.Exile);
        Settle(game);
        Assert.Equal(("4/4 3/3 2/2 2/2", "yyyn"), (PTs(game, one, two, other, foe), Who(game, "Vigilance", one, two, other, foe)));
        Turn(game, P1);
        Assert.Equal(("4/4", false), (PT(game, one), Has(game, one, "Vigilance")));
    }

    [Fact]
    public void Undercity_Upheaval_with_an_empty_graveyard_gives_vigilance()
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Undercity Upheaval", "{1}{G}{G}");
        Assert.Equal(("2/2", true), (PT(game, mine), Has(game, mine, "Vigilance")));
    }

    [Theory]
    [InlineData("P1", "Mountain Forest Forest Swamp", 17, 0)]
    [InlineData("Foe", "Mountain Tundra", 20, 3)]
    [InlineData("P1", "", 20, 0)]
    public void Tribal_Flames_burns_by_domain(string target, string lands, int life, int damage)
    {
        var game = Start(new Do(target));
        Domain(game, lands);
        var foe = Foe(game, 2, 9);
        Play(game, "Tribal Flames", "{1}{R}");
        Assert.Equal(((20, life), $"{damage}"), (Lives(game), Damages(game, foe)));
    }

    [Theory]
    [InlineData("Swamp Island Forest Forest Plains", "B,D", "A,C,Shadow Prophecy")]
    [InlineData("Swamp", "A", "Shadow Prophecy")]
    [InlineData("", "", "Shadow Prophecy")]
    public void Shadow_Prophecy_looks_as_deep_as_the_domain(string lands, string hand, string grave)
    {
        var game = Start(new Do("B|D|A"));
        Domain(game, lands);
        Stack(game, P0, [.. "ABCDEF".Select(x => Thing(x.ToString(), "{1}", "Artifact"))]);
        Play(game, "Shadow Prophecy", "{2}{B}");
        Assert.Equal((hand, grave, (18, 20)), (Names(game, Zone.Hand), Names(game, Zone.Graveyard), Lives(game)));
    }

    [Theory]
    [InlineData("Swamp Swamp Forest Mountain", 23, 17)]
    [InlineData("", 20, 20)]
    public void Exotic_Disease_drains_by_domain(string lands, int mine, int theirs)
    {
        var game = Start(new Do("P1"));
        Domain(game, lands);
        Play(game, "Exotic Disease", "{4}{B}");
        Assert.Equal((mine, theirs), Lives(game));
    }

    // ---- Converge ------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("{2}{G}{G}", "Rock", 5)]
    [InlineData("{U}{R}{G}{G}", "Forest,Idol,Rock", 3)]
    public void Uncles_Musings_returns_a_permanent_card_for_each_color(string mana, string hand, int left)
    {
        var game = Start(new Do("Trick|Rock|Idol|Forest"));
        Bury(game, Trick, 2);
        foreach (var card in new[] { Rock, Idol, Named("Forest"), Creature("Dead") }) Bury(game, card);
        var it = Spend(game, "Uncle's Musings", mana);
        Assert.Equal((hand, left, Zone.Exile), (Names(game, Zone.Hand), Grave(game), In(game, it)));
    }

    [Theory]
    [InlineData("{2}{R}", 1)]
    [InlineData("{G}{U}{R}", 3)]
    public void Radiant_Flames_burns_each_creature_by_colors(string mana, int damage)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Spend(game, "Radiant Flames", mana);
        Assert.Equal(($"{damage},{damage}", (20, 20)), (Damages(game, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData("{W}{U}{G}{R}{R}", 0, 2)]
    [InlineData("{W}{U}{G}{R}{R}", 1, 3)]
    [InlineData("{4}{R}", 0, 0)]
    public void Archaics_Agony_exiles_a_card_for_each_excess_damage(string mana, int before, int exiled)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 2);
        if (before > 0) Hit(game, foe, foe, before);
        var top = game.State.Player(P0).Library.Take(4).ToList();
        Spend(game, "Archaic's Agony", mana);
        Assert.Equal((exiled, exiled > 0 ? Zone.Graveyard : Zone.Battlefield), (Exiled(game), In(game, foe)));
        Assert.Equal(top.Take(exiled), game.State.Player(P0).Exile);
        Turn(game, P1);
        Turn(game, P0);
        foreach (var card in top.Take(exiled)) Assert.True(CanCast(game, card));
        Turn(game, P1);
        Turn(game, P0);
        foreach (var card in top.Take(exiled)) Assert.False(CanCast(game, card));
    }

    [Theory]
    [InlineData("{4}{B}", 4)]
    [InlineData("{W}{U}{R}{B}{B}", 1)]
    public void Arcane_Omens_makes_a_player_discard_by_colors(string mana, int left)
    {
        var game = Start(new Do("P1"));
        Hold(game, Rock, 5, P1);
        Spend(game, "Arcane Omens", mana);
        Assert.Equal((left, 5 - left), (Hand(game, P1), Grave(game, P1)));
    }

    [Theory]
    [InlineData("{3}{U}", 1)]
    [InlineData("{W}{B}{G}{U}", 4)]
    public void Brilliant_Spectrum_draws_by_colors_then_discards_two(string mana, int drawn)
    {
        var game = Start();
        Hold(game, Rock, 3);
        Spend(game, "Brilliant Spectrum", mana);
        Assert.Equal((1 + drawn, 3, 40 - drawn), (Hand(game), Grave(game), Library(game)));
    }

    [Theory]
    [InlineData("{3}{U}", "4/5")]
    [InlineData("{W}{B}{G}{U}", "1/5")]
    public void Roilmages_Trick_weakens_their_creatures_by_colors(string mana, string size)
    {
        var game = Start();
        var (foe, mine) = (Foe(game, 5, 5), Mine(game));
        Spend(game, "Roilmage's Trick", mana);
        Assert.Equal(($"{size} 2/2", 1), (PTs(game, foe, mine), Hand(game)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("{3}{G}", 1)]
    [InlineData("{W}{B}{B}{G}", 3)]
    public void Infuse_with_the_Elements_counts_colors(string mana, int counters)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Spend(game, "Infuse with the Elements", mana);
        Assert.Equal((counters, true), (Counters(game, mine), Has(game, mine, "Trample")));
        Turn(game, P1);
        Assert.Equal((counters, false), (Counters(game, mine), Has(game, mine, "Trample")));
    }

    // ---- Radiance, domain and the rest ------------------------------------------------------------------------------

    [Theory]
    [InlineData("Surge of Zeal", "{R}", "Mine", "yyyn")]
    [InlineData("Surge of Zeal", "{R}", "Gray", "nnny")]
    public void Surge_of_Zeal_hurries_all_that_share_a_color(string name, string mana, string target, string hasty)
    {
        var game = Start(new Do(target));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Both", cost: "{G}{W}"), Mine(game, name: "Gray", cost: "{2}")];
        var white = Mine(game, name: "White", cost: "{W}");
        Play(game, name, mana);
        Assert.Equal((hasty, false), (Who(game, "Haste", all), Has(game, white, "Haste")));
        Turn(game, P1);
        Assert.Equal("nnnn", Who(game, "Haste", all));
    }

    [Theory]
    [InlineData("Mine", "3/3 3/3 3/3 2/2 2/2")]
    [InlineData("White", "2/2 2/2 3/3 3/3 2/2")]
    [InlineData("Gray", "2/2 2/2 2/2 2/2 3/3")]
    public void Wojek_Siren_strengthens_all_that_share_a_color(string target, string sizes)
    {
        var game = Start(new Do(target));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Both", cost: "{G}{W}"), Mine(game, name: "White", cost: "{W}"), Mine(game, name: "Gray", cost: "{2}")];
        Play(game, "Wojek Siren", "{W}");
        Assert.Equal(sizes, PTs(game, all));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/2 2/2 2/2", PTs(game, all));
    }

    [Theory]
    [InlineData("Planar Despair", "{3}{B}{B}", "6/6 6/6")]
    [InlineData("Drag Down", "{2}{B}", "9/9 6/6")]
    public void Planar_Despair_and_Drag_Down_shrink_by_domain(string name, string mana, string sizes)
    {
        var game = Start(new Do("Foe"));
        Domain(game, "Swamp Swamp Plains Forest");
        var (mine, foe) = (Mine(game, 9, 9), Foe(game, 9, 9));
        Play(game, name, mana);
        Assert.Equal(sizes, PTs(game, mine, foe));
        Turn(game, P1);
        Assert.Equal("9/9 9/9", PTs(game, mine, foe));
    }

    [Theory]
    [InlineData("Rock", "Trick", 2)]
    [InlineData("Forest", "Rock", 1)]
    [InlineData("Forest", "Forest", 0)]
    public void Rousing_of_Souls_makes_a_spirit_for_each_nonland_card_revealed(string mine, string theirs, int spirits)
    {
        var game = Start();
        CardDefinition Card(string name) => name == "Rock" ? Rock : name == "Trick" ? Trick : Named(name);
        Top(game, Card(mine));
        Top(game, Card(theirs), P1);
        Play(game, "Rousing of Souls", "{2}{W}");
        Assert.Equal((string.Join("; ", Enumerable.Repeat("1/1 White Creature Spirit", spirits)), "", mine, theirs), (Made(game), Made(game, P1), Names(game, Zone.Hand), Names(game, Zone.Hand, P1)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData("Mountain Forest", 17)]
    [InlineData("Mountain Plains", 18)]
    public void Exploding_Borders_counts_the_land_it_finds(string lands, int life)
    {
        var game = Start(new Do("P1|Tundra|Plains"));
        Domain(game, lands);
        Deplete(game, 5);
        Top(game, "Tundra");
        var found = Top(game, "Plains");
        Play(game, "Exploding Borders", "{2}{R}{G}");
        Assert.Equal((Zone.Battlefield, true, (20, life), 6), (In(game, found), Tapped(game, found), Lives(game), Library(game)));
    }

    [Theory]
    [InlineData(3, "Three")]
    [InlineData(2, "Two")]
    public void Mausoleum_Secrets_finds_a_black_card_as_cheap_as_the_dead_are_many(int dead, string found)
    {
        var game = Start(new Do("Four|Gray|Swamp|Three|Two"));
        foreach (var card in new[] { Colored("Four", "{3}{B}", "Instant"), Colored("Gray", "{1}", "Artifact"), Named("Swamp"), Colored("Three", "{2}{B}", "Sorcery"), Colored("Two", "{1}{B}", "Instant") }) Top(game, card);
        Bury(game, Creature("Dead"), dead);
        Bury(game, Rock, 4);
        Bury(game, Creature("Theirs"), 5, P1);
        Play(game, "Mausoleum Secrets", "{1}{B}");
        Assert.Equal((found, 44), (Names(game, Zone.Hand), Library(game)));
    }

    [Theory]
    [InlineData(2, true, "Graveyard")]
    [InlineData(3, true, "Battlefield")]
    [InlineData(3, false, "Graveyard")]
    public void Evasive_Action_taxes_by_domain(int mana, bool pays, string zone)
    {
        var game = Start(null, new Do(yes: pays));
        Domain(game, "Island Island Plains Swamp");
        var spell = Cast(game, Rock with { Name = "Spell", Keywords = ["Flash"] }, P1, settle: false);
        Play(game, "Evasive Action", "{1}{U}", settle: false);
        Pool(game, $"{{{mana}}}", P1);
        Settle(game);
        Assert.Equal((zone, zone == "Battlefield" ? 0 : mana), ($"{In(game, spell)}", game.P1().Pool.Total));
    }

    // ---- Seven cards, four types, no hand and the like: what a permanent is as long as that holds -------------

    /// <summary>Cards in the graveyard; the other player's has enough of everything.</summary>
    static void Seven(Game game, int count)
    {
        Bury(game, Rock, count);
        Theirs(game);
    }

    static void Theirs(Game game)
    {
        foreach (var card in new[] { Rock, Trick, Rite, Idol, Creature("Dead"), Named("Forest") }) Bury(game, card, 2, P1);
    }

    /// <summary>Cards of this many types in the graveyard, one of them of two types; the other player's has enough of everything.</summary>
    static void Types(Game game, int count)
    {
        foreach (var card in new[] { Creature("Dead"), Thing("Golem", "{2}", "Artifact", "Creature"), Trick, Named("Forest") }.Take(count)) Bury(game, card);
        if (count < 4) Bury(game, Creature("Dead"), 4);
        Theirs(game);
    }

    /// <summary>Permanent cards in the graveyard, beside others.</summary>
    static void Descend(Game game, int count)
    {
        Bury(game, Trick, 3);
        Bury(game, Named("Forest"));
        Bury(game, Idol, count - 1);
        Theirs(game);
    }

    /// <summary>What a creature is: size, colors, and those of these keywords it has.</summary>
    static string Sum(Game game, ObjectId id) => PT(game, id) + string.Concat(new[] { "Flying", "Trample", "FirstStrike", "DoubleStrike", "Vigilance", "Haste", "Shroud", "Shadow", "ProtectionFromBlack" }
        .Where(x => Has(game, id, x)).Select(x => " " + x));

    /// <summary>Attacks with one creature alone into the blockers given, all of which would block it: how many did.</summary>
    static int Blockers(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        Combat(game, Step.BeginCombat, [attacker]);
        Combat(game, Step.DeclareAttackers, [attacker]);
        Assert.True(game.State.Object(attacker).Attacking);
        Combat(game, Step.DeclareBlockers, [attacker], [.. blockers.Select(x => (x, attacker))]);
        return blockers.Count(x => game.State.Object(x).Blocks(attacker));
    }

    static bool MayAttack(Game game, ObjectId id)
    {
        Combat(game, Step.BeginCombat, [id]);
        Combat(game, Step.DeclareAttackers, [id]);
        var did = game.State.Object(id).Attacking;
        game.Emit(new CombatEnded());
        Combat(game, Step.Main2, []);
        return did;
    }

    [Theory]
    [InlineData("Mystic Visionary", "{1}{W}", "2/1", "2/1 Flying")]
    [InlineData("Silver Seraph", "{5}{W}{W}{W}", "6/6 Flying", "6/6 Flying")]
    [InlineData("Mystic Familiar", "{1}{W}", "1/2 Flying", "2/3 Flying ProtectionFromBlack")]
    [InlineData("Nightwhorl Hermit", "{2}{U}", "1/4 Vigilance", "2/4 Vigilance")]
    [InlineData("Fledgling Dragon", "{2}{R}{R}", "2/2 Flying", "5/5 Flying")]
    [InlineData("Vigilant Sentry", "{1}{W}{W}", "2/2", "3/3")]
    [InlineData("Bloodcurdler", "{1}{B}", "1/1 Flying", "2/2 Flying")]
    [InlineData("Treacherous Vampire", "{4}{B}", "4/4 Flying", "6/6 Flying")]
    [InlineData("Boneshard Slasher", "{1}{B}", "1/1 Flying", "3/3 Flying")]
    [InlineData("Wayward Angel", "{4}{W}{W}", "4/4 Flying Vigilance", "7/7 Flying Trample Vigilance")]
    public void Mystic_Visionary_and_others_are_more_at_threshold(string name, string mana, string before, string after)
    {
        var game = Start();
        Seven(game, 6);
        var it = Play(game, name, mana);
        Assert.Equal(before, Sum(game, it));
        var last = Bury(game, Trick)[0];
        Assert.Equal(after, Sum(game, it));
        game.MoveToZone(last, Zone.Exile);
        Assert.Equal(before, Sum(game, it));
    }

    [Theory]
    [InlineData("Auriok Edgewright", "{W}{W}", "2/2", "2/2 DoubleStrike")]
    [InlineData("Ardent Recruit", "{W}", "1/1", "3/3")]
    [InlineData("Auriok Sunchaser", "{1}{W}", "1/1", "3/3 Flying")]
    [InlineData("Jor Kadeen, the Prevailer", "{3}{R}{W}", "5/4 FirstStrike", "8/4 FirstStrike")]
    public void Auriok_Edgewright_and_others_are_more_at_metalcraft(string name, string mana, string before, string after)
    {
        var game = Start();
        Some(game, Rock, 2);
        Some(game, Rock, 3, P1);
        var it = Play(game, name, mana);
        Assert.Equal(before, Sum(game, it));
        var last = Put(game, Rock, P0);
        Assert.Equal(after, Sum(game, it));
        Dies(game, last);
        Assert.Equal(before, Sum(game, it));
    }

    [Theory]
    [InlineData("Cutthroat il-Dal", "{3}{B}", "4/1", "4/1 Shadow")]
    [InlineData("Demon's Jester", "{3}{B}", "2/2 Flying", "4/3 Flying")]
    [InlineData("Gobhobbler Rats", "{B}{R}", "2/2", "3/2")]
    public void Cutthroat_il_Dal_and_others_are_more_when_hellbent(string name, string mana, string before, string after)
    {
        var game = Start();
        var it = Play(game, name, mana);
        Hold(game, Rock, 1, P1);
        Assert.Equal(after, Sum(game, it));
        Hold(game, Rock);
        Assert.Equal(before, Sum(game, it));
    }

    [Fact]
    public void Cutthroat_il_Dal_slips_past_blockers_without_shadow()
    {
        var game = Start();
        var it = Play(game, "Cutthroat il-Dal", "{3}{B}");
        Assert.Equal(0, Blockers(game, it, Foe(game)));
    }

    [Theory]
    [InlineData("Gallant Pie-Wielder", "{2}{W}", "2/3 FirstStrike", "2/3 FirstStrike DoubleStrike")]
    [InlineData("Armory Mice", "{1}{W}", "3/1", "3/3")]
    public void Gallant_Pie_Wielder_and_Armory_Mice_celebrate_a_second_arrival(string name, string mana, string before, string after)
    {
        var game = Start();
        Put(game, Rock, P0);
        Turn(game, P0);
        var it = Play(game, name, mana);
        Put(game, "Forest");
        Some(game, Rock, 2, P1);
        Assert.Equal(before, Sum(game, it));
        var second = Put(game, Rock, P0);
        Assert.Equal(after, Sum(game, it));
        game.MoveToZone(second, Zone.Hand);
        Assert.Equal(after, Sum(game, it));
        Turn(game, P1);
        Assert.Equal(before, Sum(game, it));
    }

    [Theory]
    [InlineData("Didact Echo", "{4}{U}", "3/2", "3/2 Flying", 1)]
    [InlineData("Basking Capybara", "{1}{G}", "1/3", "4/3", 0)]
    [InlineData("Akawalli, the Seething Tower", "{1}{B}{G}", "3/3", "5/5 Trample", 0)]
    public void Didact_Echo_and_others_are_more_once_four_permanent_cards_are_down(string name, string mana, string before, string after, int drawn)
    {
        var game = Start();
        Descend(game, 3);
        var it = Play(game, name, mana);
        Assert.Equal((before, drawn), (Sum(game, it), Hand(game)));
        Bury(game, Trick);
        Assert.Equal(before, Sum(game, it));
        Bury(game, Creature("Dead"));
        Assert.Equal(after, Sum(game, it));
    }

    [Theory]
    [InlineData(7, "5/5 Trample", 2)]
    [InlineData(8, "7/7 Trample", 1)]
    public void Akawalli_grows_again_at_eight_and_meets_one_blocker_at_most(int cards, string sum, int blockers)
    {
        var game = Start();
        Descend(game, cards);
        var it = Put(game, "Akawalli, the Seething Tower");
        Assert.Equal(sum, Sum(game, it));
        var foes = Some(game, Creature("Wall", 0, 9), 2, P1);
        if (blockers == 1) Assert.Equal(1, Blockers(game, it, foes[0]));
        else Assert.Equal(2, Blockers(game, it, foes));
    }

    [Fact]
    public void Akawalli_at_eight_is_not_blocked_by_two()
    {
        var game = Start();
        Descend(game, 8);
        Assert.True(Blockers(game, Put(game, "Akawalli, the Seething Tower"), Some(game, Creature("Wall", 0, 9), 2, P1)) < 2);
    }

    [Theory]
    [InlineData(2, "4/4 Flying")]
    [InlineData(3, "4/4 Flying DoubleStrike")]
    public void Apostle_of_Invasion_strikes_twice_at_the_corrupted(int poison, string sum)
    {
        var game = Start();
        Poison(game, poison);
        Assert.Equal(sum, Sum(game, Play(game, "Apostle of Invasion", "{4}{W}{W}")));
    }

    [Theory]
    [InlineData(3, "2/2 Trample")]
    [InlineData(4, "4/4 Trample")]
    public void Grim_Flayer_grows_in_delirium(int types, string sum)
    {
        var game = Start();
        Types(game, types);
        Assert.Equal(sum, Sum(game, Play(game, "Grim Flayer", "{B}{G}")));
    }

    [Fact]
    public void Grim_Flayer_surveils_three_when_it_hits_a_player()
    {
        var game = Start(new Do("A|C"));
        Stack(game, P0, [.. "ABCD".Select(x => Thing(x.ToString(), "{1}", "Artifact"))]);
        var it = Put(game, "Grim Flayer");
        Hit(game, it, P1, 2, combat: false);
        Assert.Equal(0, Grave(game));
        Fight(game, [it]);
        Assert.Equal((16, "A,C", "B"), (Life(game, P1), Names(game, Zone.Graveyard), game.State.Object(game.State.Player(P0).Library[0]).Card.Name));
    }

    // ---- What holds for others ------------------------------------------------------------------------------

    [Fact]
    public void Silver_Seraph_strengthens_your_other_creatures_at_threshold()
    {
        var game = Start();
        Seven(game, 6);
        var it = Put(game, "Silver Seraph");
        ObjectId[] all = [it, Mine(game), Foe(game)];
        Assert.Equal("6/6 2/2 2/2", PTs(game, all));
        Bury(game, Rock);
        Assert.Equal("6/6 4/4 2/2", PTs(game, all));
    }

    [Theory]
    [InlineData(6, "nn", "2/2 2/2")]
    [InlineData(5, "yn", "3/6 2/2")]
    public void Village_Survivors_and_Gavony_Ironwright_rally_in_the_fateful_hour(int life, string vigilant, string sizes)
    {
        var game = Start();
        var survivors = Play(game, "Village Survivors", "{4}{G}");
        var ironwright = Play(game, "Gavony Ironwright", "{2}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        game.ChangeLife(P1, -17, "test");
        game.ChangeLife(P0, life - 20, "test");
        Assert.Equal((vigilant, sizes), (Who(game, "Vigilance", mine, foe), PTs(game, mine, foe)));
        Assert.Equal((true, life == 5, life == 5 ? "5/9" : "4/5", "1/4"), (Has(game, survivors, "Vigilance"), Has(game, ironwright, "Vigilance"), PT(game, survivors), PT(game, ironwright)));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Indomitable_Archangel_shrouds_your_artifacts_at_metalcraft(int artifacts, bool shroud)
    {
        var game = Start();
        var it = Play(game, "Indomitable Archangel", "{2}{W}{W}");
        var (rocks, theirs) = (Some(game, Rock, artifacts), Some(game, Rock, 3, P1));
        Assert.Equal((shroud, false, "4/4 Flying"), (Has(game, rocks[0], "Shroud"), Has(game, theirs[0], "Shroud"), Sum(game, it)));
        Wants(game, "Rock");
        Cast(game, "Shatter");
        Assert.Equal((shroud ? artifacts : artifacts - 1, shroud ? 2 : 3), (On(game, "Rock"), On(game, "Rock", P1)));
    }

    /// <summary>From now on player 0 answers so.</summary>
    static void Wants(Game game, string wants = "", bool yes = true)
    {
        var agent = new Do(wants, yes: yes);
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[0] = agent;
        _agents.GetValue(game, _ => [])[0] = agent;
    }

    [Fact]
    public void Jor_Kadeen_arms_all_your_creatures_at_metalcraft()
    {
        var game = Start();
        Put(game, "Jor Kadeen, the Prevailer");
        ObjectId[] all = [Mine(game), Foe(game)];
        Some(game, Rock, 2);
        Assert.Equal("2/2 2/2", PTs(game, all));
        Some(game, Rock, 1);
        Assert.Equal("5/2 2/2", PTs(game, all));
    }

    [Theory]
    [InlineData(6, "2/2 2/2")]
    [InlineData(7, "2/2 1/2")]
    public void Mindwhisker_weakens_their_creatures_at_threshold(int cards, string sizes)
    {
        var game = Start();
        Seven(game, cards);
        Play(game, "Mindwhisker", "{2}{U}");
        Assert.Equal(sizes, PTs(game, Mine(game), Foe(game)));
    }

    [Theory]
    [InlineData("A", "A")]
    [InlineData("Nothing", "")]
    public void Mindwhisker_surveils_in_your_upkeep(string wants, string grave)
    {
        var game = Start(new Do(wants, few: true));
        Put(game, "Mindwhisker");
        Stack(game, P0, Thing("A", "{1}", "Artifact"), Thing("B", "{1}", "Artifact"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Grave(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(grave, Names(game, Zone.Graveyard));
    }

    [Fact]
    public void Nut_Collector_makes_squirrels_and_feeds_all_of_them_at_threshold()
    {
        var game = Start();
        Seven(game, 6);
        var it = Play(game, "Nut Collector", "{5}{G}");
        var theirs = Foe(game, 1, 1, type: "Squirrel");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", Made(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("1/1 Green Creature Squirrel", "1/1 1/1"), (Made(game), PTs(game, theirs, it)));
        Bury(game, Rock);
        Assert.Equal(("3/3 Green Creature Squirrel", "3/3 1/1"), (Made(game), PTs(game, theirs, it)));
        Wants(game, yes: false);
        Turn(game, P0, Step.Upkeep);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Divine_Sacrament_blesses_all_white_creatures_twice_at_threshold()
    {
        var game = Start();
        Seven(game, 6);
        Play(game, "Divine Sacrament", "{1}{W}{W}");
        ObjectId[] all = [Mine(game, cost: "{W}"), Foe(game, cost: "{W}{U}"), Mine(game)];
        Assert.Equal("3/3 3/3 2/2", PTs(game, all));
        Bury(game, Rock);
        Assert.Equal("4/4 4/4 2/2", PTs(game, all));
    }

    [Theory]
    [InlineData("Strange Augmentation", "{B}", "3/3", "5/5")]
    [InlineData("Kamahl's Desire", "{1}{R}", "2/2 FirstStrike", "5/2 FirstStrike")]
    [InlineData("Aboshan's Desire", "{U}", "2/2 Flying", "2/2 Flying Shroud")]
    [InlineData("Taste for Mayhem", "{R}", "4/2", "6/2")]
    [InlineData("Zealot's Conviction", "{W}", "3/3", "4/3 FirstStrike")]
    public void Strange_Augmentation_and_other_auras_do_more_when_their_word_holds(string name, string mana, string before, string after)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        Seven(game, 6);
        Poison(game, 2);
        var held = Hold(game, Rock)[0];
        var it = Play(game, name, mana);
        Assert.Equal((foe, before, "2/2"), (game.State.Object(it).AttachedTo.Value, Sum(game, foe), Sum(game, mine)));
        if (name.StartsWith("Strange")) Types(game, 4);
        else if (name.StartsWith("Zealot")) Poison(game, 1);
        else if (name.StartsWith("Taste")) game.MoveToZone(held, Zone.Library);
        else Bury(game, Rock);
        Settle(game);
        Assert.Equal((after, "2/2", Zone.Battlefield), (Sum(game, foe), Sum(game, mine), In(game, it)));
    }

    [Fact]
    public void Zealots_Conviction_is_cast_at_any_time()
    {
        var game = Start();
        var foe = Foe(game);
        Begin(game, Step.Upkeep);
        Play(game, "Zealot's Conviction", "{W}");
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(7, 0)]
    public void Kirtars_Desire_keeps_a_creature_home_and_from_blocking_at_threshold(int cards, int blocked)
    {
        var game = Start(new Do("Foe"));
        Seven(game, cards);
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Kirtar's Desire", "{W}");
        Assert.Equal(blocked, Blockers(game, mine, foe));
        Turn(game, P1);
        Assert.False(MayAttack(game, foe));
        Assert.True(MayAttack(game, Foe(game, name: "Other")));
    }

    [Fact]
    public void Exotic_Curse_follows_your_domain()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, 9, 9), Mine(game));
        Domain(game, "Swamp Swamp Tundra");
        Play(game, "Exotic Curse", "{2}{B}");
        Assert.Equal("6/6 2/2", PTs(game, foe, mine));
        Domain(game, "Forest", "");
        Assert.Equal("5/5 2/2", PTs(game, foe, mine));
    }

    [Theory]
    [InlineData(3, "0/3")]
    [InlineData(4, "1/4")]
    public void Scuttletide_makes_crabs_that_grow_in_delirium(int types, string size)
    {
        var game = Start();
        Types(game, types);
        var it = Play(game, "Scuttletide", "{1}{U}");
        Assert.False(Offered(game, it, "{1}"));
        Hold(game, Trick);
        Pay(game, it, "{1}");
        Assert.Equal(($"{size} Blue Creature Crab", 0), (Made(game), Hand(game)));
        Assert.Equal("2/2 2/2", PTs(game, Foe(game, type: "Crab"), Mine(game)));
    }

    [Theory]
    [InlineData(6, "2/2")]
    [InlineData(7, "4/4")]
    public void Nantuko_Blightcutter_counts_their_black_permanents_at_threshold(int cards, string size)
    {
        var game = Start();
        Seven(game, cards);
        Foe(game, cost: "{B}");
        Put(game, Colored("Dusk", "{B}{G}", "Enchantment"), P1);
        Put(game, "Swamp", P1);
        Mine(game, cost: "{B}");
        Assert.Equal(size + " ProtectionFromBlack", Sum(game, Play(game, "Nantuko Blightcutter", "{2}{G}")));
    }

    [Theory]
    [InlineData("Kavu Scout", "{2}{R}", "3/2", "4/2")]
    [InlineData("Territorial Maro", "{4}{G}", "6/6", "8/8")]
    public void Kavu_Scout_and_Territorial_Maro_grow_with_your_domain(string name, string mana, string before, string after)
    {
        var game = Start();
        Domain(game, "Mountain Mountain Tundra");
        var it = Play(game, name, mana);
        Assert.Equal(before, PT(game, it));
        Domain(game, "Forest Forest", "");
        Assert.Equal(after, PT(game, it));
    }

    [Fact]
    public void Primalcrux_counts_green_symbols_in_costs_hybrid_ones_too()
    {
        var game = Start();
        Foe(game, cost: "{G}{G}{G}");
        game.Emit(new Tapped(Put(game, "Forest")));
        var it = Play(game, "Primalcrux", "{G}{G}{G}{G}{G}{G}");
        Assert.Equal("6/6 Trample", Sum(game, it));
        Mine(game, cost: "{3}{G}{G}{W}");
        Assert.Equal("8/8", PT(game, it));
        Mine(game, cost: "{1}{G/W}{G/U}{R/W}");
        Assert.Equal("10/10", PT(game, it));
    }

    // ---- Spells made cheaper, blocks made impossible, and cascade --------------------------------------------------

    [Theory]
    [InlineData(3, 5)]
    [InlineData(4, 3)]
    public void Dusk_Feaster_costs_less_in_delirium(int types, int price)
    {
        var game = Start();
        Types(game, types);
        var it = Hold(game, Named("Dusk Feaster"))[0];
        Assert.Equal((price, "4/5 Flying"), (Pays(game, it, "{B}{B}"), Sum(game, it)));
    }

    [Theory]
    [InlineData("no", 3)]
    [InlineData("this turn", 2)]
    [InlineData("last turn", 3)]
    public void Siren_Reaver_costs_less_after_a_raid(string raid, int price)
    {
        var game = Start();
        var (raider, it) = (Mine(game), Hold(game, Named("Siren Reaver"))[0]);
        if (raid != "no")
        {
            Fight(game, [raider]);
            Combat(game, Step.Main2, []);
            Dies(game, raider);
        }
        if (raid == "last turn")
        {
            Turn(game, P1);
            Turn(game, P0);
        }
        Assert.Equal((price, "3/2 Flying"), (Pays(game, it, "{U}"), Sum(game, it)));
    }

    [Fact]
    public void Molderhulk_costs_less_for_each_dead_creature_and_returns_a_land()
    {
        var game = Start(new Do("Rock|Forest"));
        Bury(game, Creature("Dead"), 2);
        Bury(game, Thing("Golem", "{2}", "Artifact", "Creature"));
        Bury(game, Rock);
        var land = Bury(game, Named("Forest"))[0];
        Theirs(game);
        var it = Hold(game, Named("Molderhulk"))[0];
        Assert.Equal((4, "6/6", Zone.Battlefield, false), (Pays(game, it, "{B}{G}"), PT(game, it), In(game, land), Tapped(game, land)));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(4, 1)]
    public void Racers_Scoreboard_makes_your_spells_cheaper_at_max_speed(int speed, int price)
    {
        var game = Start();
        Play(game, "Racers' Scoreboard", "{4}");
        Assert.Equal((1, 1, 1), (game.P0().Speed, Hand(game), Grave(game)));
        game.ChangeLife(P1, -1, "test");
        Settle(game);
        Assert.Equal(2, game.P0().Speed);
        game.Emit(new SpeedChanged(P0, speed, game.State.Turn));
        Assert.Equal(price, Price(game, Hold(game, Colored("Spell", "{2}{G}", "Sorcery"))[0], "{G}"));
        Turn(game, P1);
        Pool(game, "{1}{G}", P1);
        game.Emit(new PriorityGiven(P1));
        Assert.False(Castable(game, Hold(game, Colored("Spell", "{2}{G}", "Sorcery"), 1, P1)[0], "{1}{G}", P1));
    }

    [Theory]
    [InlineData("Cephalid Inkmage", "threshold", 6, 1)]
    [InlineData("Cephalid Inkmage", "threshold", 7, 0)]
    [InlineData("Nightwhorl Hermit", "threshold", 6, 1)]
    [InlineData("Nightwhorl Hermit", "threshold", 7, 0)]
    [InlineData("Waterlogged Hulk // Watertight Gondola", "descend", 7, 1)]
    [InlineData("Waterlogged Hulk // Watertight Gondola", "descend", 8, 0)]
    public void Cephalid_Inkmage_Nightwhorl_Hermit_and_Watertight_Gondola_cannot_be_blocked_when_their_word_holds(string name, string word, int cards, int blockers)
    {
        var game = Start(new Do(few: name.StartsWith("Cephalid")));
        if (word == "threshold") Seven(game, cards);
        else Descend(game, cards);
        var foe = Foe(game, 0, 9);
        var it = Put(game, name);
        if (word == "descend")
        {
            Mine(game, 1, 1);
            game.Emit(new Transformed(it));
            Pay(game, it, text: "crew");
        }
        Assert.Equal(blockers, Blockers(game, it, foe));
    }

    [Fact]
    public void Cephalid_Inkmage_surveils_three_as_it_enters()
    {
        var game = Start(new Do("A|C"));
        Stack(game, P0, [.. "ABCD".Select(x => Thing(x.ToString(), "{1}", "Artifact"))]);
        var it = Play(game, "Cephalid Inkmage", "{2}{U}");
        Assert.Equal(("2/2", "A,C"), (PT(game, it), Names(game, Zone.Graveyard)));
    }

    [Fact]
    public void Waterlogged_Hulk_mills_and_is_crafted_with_an_island()
    {
        var game = Start(new Do("Island"));
        var it = Play(game, "Waterlogged Hulk // Watertight Gondola", "{U}");
        Pay(game, it, "{T}", "mill");
        Assert.Equal((1, 39, false), (Grave(game), Library(game), Offered(game, it, "{3}{U}", "craft")));
        var island = Bury(game, Named("Island"))[0];
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{3}{U}", "craft"));
        Begin(game, Step.Main1);
        Pay(game, it, "{3}{U}", "craft");
        Assert.Equal((Zone.Exile, Zone.Battlefield, "Watertight Gondola", false), (In(game, island), In(game, it), game.State.Object(it).Card.Name, Now(game, it).IsCreature));
        Assert.False(Offered(game, it, "", "crew"));
        var crew = Mine(game, 1, 1);
        Pay(game, it, text: "crew");
        Assert.Equal((true, "4/4 Vigilance"), (Tapped(game, crew), Sum(game, it)));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    public void Bloodbraid_Marauder_cascades_in_delirium_and_cannot_block(int types, int found)
    {
        var game = Start();
        Types(game, types);
        Stack(game, P0, Named("Forest"), Thing("Even", "{2}", "Artifact"), Thing("Less", "{1}", "Artifact"), Thing("Less", "{1}", "Artifact"));
        var it = Play(game, "Bloodbraid Marauder", "{1}{R}");
        Assert.Equal((found, 0, 44 - found, "3/1"), (On(game, "Less"), On(game, "Even"), Library(game), PT(game, it)));
        var foe = Foe(game);
        Turn(game, P1);
        Assert.Equal(0, Blockers(game, foe, it));
    }

    [Theory]
    [InlineData(2, "3 3 9", false)]
    [InlineData(2, "3 4 9", true)]
    [InlineData(2, "3 2", false)]
    public void Augur_of_Autumn_casts_creatures_off_the_library_with_a_coven(int others, string powers, bool castable)
    {
        var game = Start();
        foreach (var power in powers.Split(' ').Take(others)) Mine(game, int.Parse(power), 3, "P" + power);
        Foe(game, 7, 7);
        var it = Play(game, "Augur of Autumn", "{1}{G}{G}");
        Assert.Equal("2/3", PT(game, it));
        var land = Top(game, "Forest");
        Settle(game);
        Assert.Equal((true, false), (game.State.Object(land).IsKnownTo(P0), game.State.Object(land).IsKnownTo(P1)));
        Assert.True(CanCast(game, land));
        Assert.False(CanCast(game, Top(game, Rock)));
        var bear = Top(game, Creature("Found"));
        Settle(game);
        Assert.Equal(castable, CanCast(game, bear));
        if (!castable) return;
        Spend(game, bear, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Viral_Spawning_makes_a_toxic_beast_and_comes_back_against_the_corrupted(int poison, bool again)
    {
        var game = Start();
        var it = Play(game, "Viral Spawning", "{2}{G}");
        Assert.Equal(("3/3 Green Creature Beast Phyrexian", Zone.Graveyard), (Made(game), In(game, it)));
        Poison(game, poison);
        CastSpell Back(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == it && Game.AlternativeName(x.Alternative) == "with flashback");
        }
        Assert.Equal((false, again), (Back("{1}{G}") is not null, Back("{2}{G}") is not null));
        if (again)
        {
            game.Take(Back("{2}{G}"), P0);
            Settle(game);
            Assert.Equal((2, Zone.Exile), (Tokens(game).Count, In(game, it)));
        }
        Fight(game, [Tokens(game)[0].Id]);
        Assert.Equal((17, poison + 1), (Life(game, P1), game.P1().Poison));
    }

    // ---- Abilities had only at threshold ------------------------------------------------------------------------

    [Theory]
    [InlineData(6, 20)]
    [InlineData(7, 17)]
    public void Pardic_Arsonist_burns_as_it_enters_at_threshold(int cards, int life)
    {
        var game = Start(new Do("P1"));
        Seven(game, cards);
        var it = Play(game, "Pardic Arsonist", "{2}{R}{R}");
        Bury(game, Rock, 3);
        Settle(game);
        Assert.Equal(("3/3", (20, life)), (PT(game, it), Lives(game)));
    }

    [Theory]
    [InlineData(6, true, "Hand")]
    [InlineData(7, true, "Battlefield")]
    [InlineData(7, false, "Hand")]
    public void Hunting_Grounds_lets_a_creature_in_when_they_cast_a_spell_at_threshold(int cards, bool yes, string zone)
    {
        var game = Start(new Do("Rock|Beast", yes: yes));
        Seven(game, cards);
        Play(game, "Hunting Grounds", "{G}{W}");
        var (beast, rock) = (Hold(game, Creature("Beast"))[0], Hold(game, Rock)[0]);
        Cast(game, Trick);
        Assert.Equal("Hand,Hand", Zones(game, beast, rock));
        foreach (var id in game.State.Player(P0).Graveyard.Skip(cards).ToList()) game.MoveToZone(id, Zone.Exile);
        Cast(game, Trick, P1);
        Assert.Equal($"{zone},Hand", Zones(game, beast, rock));
    }

    [Theory]
    [InlineData(6, true, 1)]
    [InlineData(7, true, 2)]
    [InlineData(7, false, 0)]
    public void Chlorophant_grows_in_your_upkeep_and_again_at_threshold(int cards, bool yes, int counters)
    {
        var game = Start(new Do(yes: yes));
        Seven(game, cards);
        var it = Play(game, "Chlorophant", "{G}{G}{G}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("1/1", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData(6, "nnnn")]
    [InlineData(7, "yynn")]
    public void Terohs_Vanguard_protects_your_creatures_from_black_at_threshold(int cards, string guarded)
    {
        var game = Start();
        Seven(game, cards);
        var (mine, foe) = (Mine(game), Foe(game));
        Begin(game, Step.Upkeep);
        var it = Play(game, "Teroh's Vanguard", "{3}{W}");
        ObjectId[] all = [it, mine, foe, Mine(game)];
        Assert.Equal(("2/3", guarded), (PT(game, it), Who(game, "ProtectionFromBlack", all)));
        Turn(game, P1);
        Assert.Equal("nnnn", Who(game, "ProtectionFromBlack", all));
    }

    [Theory]
    [InlineData(6, "4/4 4/4 4/4")]
    [InlineData(7, "2/2 2/2 4/4")]
    public void Gloomdrifter_shrinks_nonblack_creatures_at_threshold(int cards, string sizes)
    {
        var game = Start();
        Seven(game, cards);
        ObjectId[] all = [Mine(game, 4, 4), Foe(game, 4, 4), Foe(game, 4, 4, cost: "{B}{G}")];
        var it = Play(game, "Gloomdrifter", "{3}{B}");
        Assert.Equal((sizes, "2/2 Flying"), (PTs(game, all), Sum(game, it)));
        Turn(game, P1);
        Assert.Equal("4/4 4/4 4/4", PTs(game, all));
    }

    [Fact]
    public void Decaying_Soil_exiles_a_card_in_your_upkeep()
    {
        var game = Start(new Do("Trick"));
        Bury(game, Rock, 2);
        Bury(game, Trick);
        Bury(game, Trick, 1, P1);
        Play(game, "Decaying Soil", "{1}{B}{B}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(3, Grave(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Rock,Rock", "Trick", 1), (Names(game, Zone.Graveyard), Names(game, Zone.Exile), Grave(game, P1)));
    }

    [Theory]
    [InlineData("mine", 7, true, "Hand", 0)]
    [InlineData("mine", 6, true, "Graveyard", 1)]
    [InlineData("mine", 7, false, "Graveyard", 1)]
    [InlineData("theirs", 7, true, "Graveyard", 1)]
    [InlineData("stolen by me", 7, true, "Graveyard", 1)]
    [InlineData("stolen by them", 7, true, "Hand", 0)]
    public void Decaying_Soil_returns_a_creature_for_one_at_threshold(string whose, int cards, bool yes, string zone, int mana)
    {
        var game = Start(new Do(yes: yes));
        Seven(game, cards);
        Put(game, "Decaying Soil");
        var one = whose is "mine" or "stolen by them" ? Mine(game) : Foe(game);
        if (whose.StartsWith("stolen")) game.Emit(new ControlChanged(one, whose == "stolen by me" ? P0 : P1));
        Pool(game, "{1}");
        Dies(game, one);
        Assert.Equal((zone, mana), ($"{In(game, one)}", game.P0().Pool.Total));
    }

    [Fact]
    public void Decaying_Soil_ignores_tokens()
    {
        var game = Start();
        Seven(game, 7);
        Put(game, "Decaying Soil");
        Cast(game, "Raise the Alarm");
        Pool(game, "{1}");
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal((1, 0), (game.P0().Pool.Total, Hand(game)));
    }

    [Theory]
    [InlineData(7, "{W}{W}", true, "Battlefield")]
    [InlineData(7, "{1}{W}", true, "Graveyard")]
    [InlineData(7, "{W}{W}", false, "Graveyard")]
    [InlineData(6, "{W}{W}", true, "Graveyard")]
    public void Reborn_Hero_returns_for_two_white_when_the_graveyard_was_full_before(int cards, string mana, bool yes, string zone)
    {
        var game = Start(new Do(yes: yes));
        Seven(game, cards);
        var it = Play(game, "Reborn Hero", "{2}{W}");
        Assert.Equal("2/2 Vigilance", Sum(game, it));
        Pool(game, mana);
        Dies(game, it);
        Assert.Equal((zone, zone == "Battlefield" ? 0 : 2), ($"{In(game, it)}", game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(6, "3/3 Haste", "2/2")]
    [InlineData(7, "4/4 Trample Haste", "3/3 Trample")]
    public void Centaur_Chieftain_leads_a_charge_at_threshold(int cards, string own, string others)
    {
        var game = Start();
        Seven(game, cards);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Centaur Chieftain", "{3}{G}");
        Assert.Equal((own, others, "2/2", "2/2"), (Sum(game, it), Sum(game, mine), Sum(game, foe), Sum(game, Mine(game))));
        Turn(game, P1);
        Assert.Equal(("3/3 Haste", "2/2"), (Sum(game, it), Sum(game, mine)));
    }

    [Fact]
    public void Anthem_of_Rakdos_lifts_attackers_for_a_damage_each()
    {
        var game = Start();
        Play(game, "Anthem of Rakdos", "{2}{B}{R}{R}");
        Hold(game, Rock);
        ObjectId[] two = [Mine(game), Mine(game)];
        Fight(game, two);
        Assert.Equal(("4/2 4/2", (18, 12)), (PTs(game, two), Lives(game)));
    }

    [Fact]
    public void Anthem_of_Rakdos_doubles_all_your_damage_when_hellbent()
    {
        var game = Start(new Do("Foe"));
        Put(game, "Anthem of Rakdos");
        Hold(game, Rock, 1, P1);
        var (mine, foe) = (Mine(game), Foe(game, 3, 9));
        Fight(game, [mine]);
        Assert.Equal((18, 12), Lives(game));
        Cast(game, "Shock");
        Assert.Equal("4", Damages(game, foe));
        Hit(game, foe, P0, 3);
        Assert.Equal((15, 12), Lives(game));
    }

    [Theory]
    [InlineData(6, "3/3 Black Creature Vampire")]
    [InlineData(7, "3/3 White Creature Vampire")]
    public void Repentant_Vampire_turns_white_and_destroys_black_creatures_at_threshold(int cards, string looks)
    {
        var game = Start(new Do("Foe|Night"));
        Seven(game, cards);
        var it = Play(game, "Repentant Vampire", "{3}{B}{B}");
        Assert.Equal((looks, true), (Looks(game, it), Has(game, it, "Flying")));
        var (foe, night) = (Foe(game), Foe(game, name: "Night", cost: "{B}"));
        if (cards == 7)
        {
            Pay(game, it, "{T}", "destroy");
            Assert.Equal("Battlefield,Graveyard", Zones(game, foe, night));
        }
        else Assert.False(Offered(game, it, "", "destroy"));
    }

    [Fact]
    public void Repentant_Vampire_feeds_on_the_creatures_it_hurt_this_turn()
    {
        var game = Start();
        var it = Put(game, "Repentant Vampire");
        var (foe, other) = (Foe(game, 1, 9), Foe(game, 1, 9));
        Hit(game, it, foe, 1);
        Dies(game, other);
        Assert.Equal(0, Counters(game, it));
        Dies(game, foe);
        Assert.Equal(1, Counters(game, it));
        var later = Foe(game, 1, 9);
        Hit(game, it, later, 1);
        Turn(game, P1);
        Dies(game, later);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(6, "White", "Battlefield")]
    [InlineData(7, "Black", "Graveyard")]
    public void Wayward_Angel_turns_black_and_wants_a_sacrifice_at_threshold(int cards, string color, string zone)
    {
        var game = Start(new Do("Mine"));
        Seven(game, cards);
        var (it, mine, foe) = (Put(game, "Wayward Angel"), Mine(game), Foe(game));
        Assert.StartsWith(color, Looks(game, it).Split(' ', 2)[1]);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal($"{zone},Battlefield,Battlefield", Zones(game, mine, it, foe));
    }

    [Fact]
    public void Fledgling_Dragon_breathes_fire_at_threshold()
    {
        var game = Start();
        Seven(game, 6);
        var it = Put(game, "Fledgling Dragon");
        Assert.False(Offered(game, it, "{R}"));
        Bury(game, Rock);
        Pay(game, it, "{R}", "+1/+0");
        Pay(game, it, "{R}", "+1/+0");
        Assert.Equal("7/5", PT(game, it));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, it));
    }

    [Fact]
    public void Gobhobbler_Rats_regenerate_when_hellbent()
    {
        var game = Start();
        var it = Put(game, "Gobhobbler Rats");
        var held = Hold(game, Rock)[0];
        Assert.False(Offered(game, it, "{B}"));
        game.MoveToZone(held, Zone.Library);
        Pay(game, it, "{B}", "regenerate");
        Hit(game, it, it, 5);
        Assert.Equal((Zone.Battlefield, true, "0"), (In(game, it), Tapped(game, it), Damages(game, it)));
        Hit(game, it, it, 5);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Vigilant_Sentry_helps_a_creature_in_combat_at_threshold()
    {
        var game = Start(new Do("Idle|Mine"));
        Seven(game, 6);
        var it = Put(game, "Vigilant Sentry");
        var (mine, idle, foe) = (Mine(game), Mine(game, name: "Idle"), Foe(game));
        Blockers(game, mine, foe);
        Assert.False(Offered(game, it));
        Bury(game, Rock);
        Pay(game, it, "{T}", "+3/+3");
        Assert.Equal("5/5 2/2 2/2", PTs(game, mine, idle, foe));
        game.Emit(new Untapped(it));
        Wants(game, "Foe");
        Use(game, it);
        Assert.Equal("5/5 2/2 5/5", PTs(game, mine, idle, foe));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/2", PTs(game, mine, idle, foe));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(5, 6)]
    [InlineData(6, 5)]
    public void Bloodcurdler_mills_and_at_threshold_exiles_two(int cards, int left)
    {
        var game = Start();
        Seven(game, cards);
        Put(game, "Bloodcurdler");
        Turn(game, P1, Step.Upkeep, Step.End);
        Assert.Equal((cards, 40), (Grave(game), Library(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((cards + 1, 39), (Grave(game), Library(game)));
        Combat(game, Step.End, []);
        Assert.Equal((left, cards + 1 - left), (Grave(game), Exiled(game)));
    }

    [Theory]
    [InlineData(6, "attack", true, "Battlefield", 5)]
    [InlineData(6, "block", true, "Battlefield", 5)]
    [InlineData(6, "attack", false, "Graveyard", 7)]
    [InlineData(0, "attack", true, "Graveyard", 1)]
    public void Treacherous_Vampire_is_sacrificed_unless_a_card_is_exiled_as_it_fights(int cards, string how, bool yes, string zone, int left)
    {
        var game = Start(new Do(yes: yes));
        Seven(game, cards);
        var it = Play(game, "Treacherous Vampire", "{4}{B}");
        var foe = Foe(game, 1, 9, keywords: "Flying");
        if (how == "block") Turn(game, P1);
        Fight(game, [how == "block" ? foe : it], how == "block" ? [(it, foe)] : []);
        Assert.Equal((zone, left, 20), ($"{In(game, it)}", Grave(game), Life(game)));
    }

    [Theory]
    [InlineData(6, 20)]
    [InlineData(7, 14)]
    public void Treacherous_Vampire_costs_six_life_as_it_dies_from_a_full_graveyard(int cards, int life)
    {
        var game = Start();
        Seven(game, cards);
        Dies(game, Put(game, "Treacherous Vampire"));
        Assert.Equal((life, 20), Lives(game));
    }

    [Theory]
    [InlineData(6, "Battlefield")]
    [InlineData(7, "Graveyard")]
    public void Boneshard_Slasher_is_sacrificed_when_targeted_at_threshold(int cards, string zone)
    {
        var game = Start(new Do("Boneshard Slasher"));
        Seven(game, cards);
        var it = Play(game, "Boneshard Slasher", "{1}{B}");
        var effect = Cast(game, Named("Unsummon"), settle: false);
        game.CheckStateAndTriggers();
        if (cards == 7) ResolveTop(game);
        Assert.Equal((zone, Zone.Stack), ($"{In(game, it)}", In(game, effect)));
    }

    // ---- Landfall, magecraft, heroic, repartee, constellation, alliance, battalion -------------------------------------

    [Fact]
    public void Lotus_Cobra_gives_a_mana_of_any_color_for_your_lands()
    {
        var game = Start(new Do(says: "Red"));
        var it = Play(game, "Lotus Cobra", "{1}{G}");
        Put(game, "Forest", P1);
        Settle(game);
        Assert.Equal(("2/1", 0), (PT(game, it), game.P0().Pool.Total));
        PlayLand(game, "Forest");
        Assert.Equal(1, game.P0().Pool.Total);
        Assert.True(game.P0().Pool.Colored.GetValueOrDefault(Color.Red) == 1);
    }

    [Fact]
    public void Daxoss_Torment_is_a_demon_for_a_turn_with_each_enchantment()
    {
        var game = Start();
        var it = Play(game, "Daxos's Torment", "{3}{B}");
        Assert.Equal(("5/5 Black Creature Enchantment Demon", "5/5 Flying Haste"), (Looks(game, it), Sum(game, it)));
        Turn(game, P1);
        Assert.Equal("Black Enchantment", Looks(game, it));
        Put(game, Idol, P1);
        Put(game, Rock, P0);
        Settle(game);
        Assert.Equal("Black Enchantment", Looks(game, it));
        Put(game, Idol, P0);
        Settle(game);
        Assert.Equal("5/5 Flying Haste", Sum(game, it));
    }

    [Fact]
    public void Tam_is_prepared_by_a_land_and_casts_Deep_Sight_once()
    {
        var game = Start();
        var it = Play(game, "Tam, Observant Sequencer // Deep Sight", "{2}{G}{U}");
        bool Ready(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it);
        }
        Put(game, "Forest", P1);
        Settle(game);
        Assert.Equal(("4/3", false, false), (PT(game, it), Game.IsPrepared(game.State.Object(it)), Ready("{G}{U}")));
        game.Emit(new Tapped(PlayLand(game, "Forest")));
        Assert.Equal((true, false, true), (Game.IsPrepared(game.State.Object(it)), Ready("{G}{G}"), Ready("{G}{U}")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((1, (21, 20), false, Zone.Battlefield), (Hand(game), Lives(game), Ready("{G}{U}"), In(game, it)));
    }

    [Theory]
    [InlineData("nothing", false)]
    [InlineData("their land", false)]
    [InlineData("land", true)]
    public void Skyclave_Squid_attacks_after_a_landfall(string what, bool attacks)
    {
        var game = Start();
        var it = Play(game, "Skyclave Squid", "{1}{U}");
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "Defender")));
        if (what == "land") PlayLand(game, "Forest");
        if (what == "their land") Put(game, "Forest", P1);
        Settle(game);
        Assert.Equal(attacks, MayAttack(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(MayAttack(game, it));
    }

    [Theory]
    [InlineData("none", false)]
    [InlineData("Trick", true)]
    [InlineData("Rite", true)]
    [InlineData("Rock", false)]
    [InlineData("their Trick", false)]
    [InlineData("copy", true)]
    public void Prismari_Pledgemage_attacks_after_an_instant_or_sorcery_or_a_copy(string what, bool attacks)
    {
        var game = Start(new Do("Trick"));
        var it = Play(game, "Prismari Pledgemage", "{U}{R}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Defender")));
        if (what == "their Trick") Cast(game, Trick, P1);
        else if (what == "copy")
        {
            Cast(game, Trick, P1, settle: false);
            Put(game, "Dualcaster Mage");
            Settle(game);
        }
        else if (what != "none") Cast(game, what == "Trick" ? Trick : what == "Rite" ? Rite : Rock);
        Assert.Equal(attacks, MayAttack(game, it));
    }

    [Theory]
    [InlineData("Trick", "Hand")]
    [InlineData("Rock", "Graveyard")]
    public void Extus_returns_a_nonlegendary_creature_for_an_instant(string spell, string zone)
    {
        var game = Start(new Do("Queen|Rock|Dead"));
        Bury(game, Creature("Queen") with { Supertypes = ["Legendary"] });
        Bury(game, Rock);
        var dead = Bury(game, Creature("Dead"))[0];
        var it = Play(game, "Extus, Oriq Overlord // Awaken the Blood Avatar", "{1}{W}{B}{B}");
        Assert.Equal("2/4 DoubleStrike", Sum(game, it));
        Cast(game, Trick, P1);
        Assert.Equal(Zone.Graveyard, In(game, dead));
        Cast(game, spell == "Trick" ? Trick : Rock);
        Assert.Equal(($"{zone}", "Queen"), ($"{In(game, dead)}", Names(game, Zone.Graveyard).Split(',').Single(x => x == "Queen")));
    }

    [Theory]
    [InlineData(0, "{6}{B}{R}")]
    [InlineData(2, "{2}{B}{R}")]
    [InlineData(4, "{B}{R}")]
    public void Awaken_the_Blood_Avatar_costs_less_for_creatures_sacrificed(int fodder, string mana)
    {
        var game = Start(new Do("Mine", yes: fodder > 0), new Do("Foe"));
        var (mine, foes) = (Some(game, Creature("Mine"), fodder), (Foe(game), Foe(game, name: "Other")));
        var it = Hold(game, Named("Extus, Oriq Overlord // Awaken the Blood Avatar"))[0];
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Last(x => x.Card == it), P0);
        Assert.Equal((0, 0), (game.P0().Pool.Total, On(game, "Mine")));
        Settle(game);
        Assert.Equal(("3/6 Black Red Creature Avatar", "Graveyard,Battlefield"), (Made(game), Zones(game, foes.Item1, foes.Item2)));
        var avatar = Tokens(game)[0].Id;
        Assert.True(Has(game, avatar, "Haste"));
        Attack(game, avatar);
        Assert.Equal((20, 17), Lives(game));
    }

    [Fact]
    public void Tethmos_High_Priest_returns_a_cheap_creature_when_you_target_it()
    {
        var game = Start(new Do("Tethmos High Priest|Dear|Cheap"), new Do("Tethmos High Priest"));
        var (dear, cheap) = (Bury(game, Creature("Dear", cost: "{2}{G}"))[0], Bury(game, Creature("Cheap"))[0]);
        var it = Play(game, "Tethmos High Priest", "{2}{W}");
        Assert.Equal("2/3", PT(game, it));
        Cast(game, "Arrester's Zeal", P1);
        Assert.Equal(("Graveyard,Graveyard", "4/5"), (Zones(game, dear, cheap), PT(game, it)));
        Cast(game, "Arrester's Zeal");
        Assert.Equal(("Graveyard,Battlefield", "6/7"), (Zones(game, dear, cheap), PT(game, it)));
    }

    [Theory]
    [InlineData("Arrester's Zeal", "Battlefield")]
    [InlineData("Holy Strength", "Graveyard")]
    [InlineData("Trick", "Graveyard")]
    public void Forum_Necroscribe_returns_a_creature_for_an_instant_at_a_creature(string spell, string zone)
    {
        var game = Start(new Do("Foe|Rock|Dead"));
        Bury(game, Rock);
        var dead = Bury(game, Creature("Dead"))[0];
        Foe(game);
        var it = Play(game, "Forum Necroscribe", "{5}{B}");
        Assert.Equal("5/4", PT(game, it));
        Cast(game, spell == "Trick" ? Trick : Named(spell));
        Assert.Equal(zone, $"{In(game, dead)}");
    }

    [Theory]
    [InlineData("Forum Necroscribe", 2, true, "Hand", 1)]
    [InlineData("Forum Necroscribe", 2, false, "Battlefield", 2)]
    [InlineData("Forum Necroscribe", 0, true, "Battlefield", 0)]
    [InlineData("Tragedy Feaster", 2, true, "Hand", 1)]
    [InlineData("Tragedy Feaster", 2, false, "Battlefield", 2)]
    [InlineData("Tragedy Feaster", 0, true, "Battlefield", 0)]
    public void Forum_Necroscribe_and_Tragedy_Feaster_are_warded_by_a_discard(string name, int cards, bool pays, string zone, int left)
    {
        var game = Start(null, new Do(name, yes: pays));
        var it = Put(game, name);
        Hold(game, Rock, cards, P1);
        Cast(game, "Unsummon", P1);
        Assert.Equal((zone, left), ($"{In(game, it)}", Hand(game, P1)));
    }

    [Theory]
    [InlineData("opponent", true, true)]
    [InlineData("untap", false, false)]
    public void Elven_Raft_Steerer_taps_or_untaps_with_a_land(string says, bool foeTapped, bool mineTapped)
    {
        var game = Start(new Do("Mine|Foe", says: says));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Elven Raft-Steerer", "{2}{U}");
        game.Emit(new Tapped(mine));
        Assert.Equal("3/2", PT(game, it));
        Put(game, "Forest", P1);
        Settle(game);
        Assert.Equal((false, true), (Tapped(game, foe), Tapped(game, mine)));
        PlayLand(game, "Forest");
        Assert.Equal((foeTapped, mineTapped), (Tapped(game, foe), Tapped(game, mine)));
    }

    [Fact]
    public void Gala_Greeters_choose_each_mode_once_a_turn()
    {
        var game = Start(new Asked(new Do(says: "counter")));
        var it = Play(game, "Gala Greeters", "{1}{G}");
        Assert.Equal("1/1", PT(game, it));
        Foe(game);
        Settle(game);
        string State() => $"{Counters(game, it)} {On(game, "Treasure")} {Life(game)}";
        Assert.Equal("0 0 20", State());
        Mine(game);
        Settle(game);
        Assert.Equal("1 0 20", State());
        Mine(game);
        Settle(game);
        Assert.Equal("1 1 20", State());
        Assert.True(Tapped(game, Tokens(game)[0].Id));
        Mine(game);
        Settle(game);
        Mine(game);
        Settle(game);
        Assert.Equal("1 1 22", State());
        Turn(game, P1);
        Mine(game);
        Settle(game);
        Assert.Equal("2 1 22", State());
    }

    [Theory]
    [InlineData("itself", 0)]
    [InlineData("another", 0)]
    [InlineData("theirs", 1)]
    public void Whitewater_Naiads_make_a_creature_unblockable_with_an_enchantment(string what, int blockers)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        if (what == "itself") Assert.Equal("4/4 Blue Creature Enchantment Nymph", Looks(game, Play(game, "Whitewater Naiads", "{3}{U}{U}")));
        else
        {
            Put(game, "Whitewater Naiads");
            Settle(game);
            Turn(game, P1);
            Turn(game, P0);
            Put(game, Idol, what == "theirs" ? P1 : P0);
            Settle(game);
        }
        Assert.Equal(blockers, Blockers(game, mine, foe));
        if (blockers > 0) return;
        Turn(game, P1);
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal(1, Blockers(game, mine, foe));
    }

    [Theory]
    [InlineData("Arrester's Zeal", 0)]
    [InlineData("Holy Strength", 1)]
    [InlineData("Trick", 1)]
    public void Snooping_Page_cannot_be_blocked_after_a_spell_at_a_creature(string spell, int blockers)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Snooping Page", "{1}{W}{B}");
        Cast(game, spell == "Trick" ? Trick : Named(spell));
        Assert.Equal(("2/3", blockers), (PT(game, it), Blockers(game, it, foe)));
    }

    [Fact]
    public void Snooping_Page_draws_for_a_life_when_it_hits_a_player()
    {
        var game = Start();
        Fight(game, [Put(game, "Snooping Page")]);
        Assert.Equal((1, (19, 18)), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("Arena Athlete", true, 0)]
    [InlineData("Arena Athlete", false, 1)]
    [InlineData("Mine", true, 1)]
    public void Arena_Athlete_stops_a_blocker_when_you_target_it(string target, bool yours, int blockers)
    {
        var game = Start(new Do($"{target}|Foe"), new Do(target));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Arena Athlete", "{1}{R}");
        Assert.Equal("2/1", PT(game, it));
        Cast(game, "Giant Growth", yours ? P0 : P1);
        Assert.Equal(blockers, Blockers(game, mine, foe));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Firefist_Striker_stops_a_blocker_in_a_battalion(int attackers, bool stopped)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 0, 9);
        var it = Play(game, "Firefist Striker", "{1}{R}");
        ObjectId[] all = [it, .. Some(game, Creature("Mine"), attackers - 1)];
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, all, (foe, it));
        Assert.Equal(("2/1", !stopped), (PT(game, it), game.State.Object(foe).Blocks(it)));
    }

    // ---- Infusion, raid, delirium and corruption as something enters or a step begins ----------------------------------

    [Theory]
    [InlineData(false, "4/6 2/2")]
    [InlineData(true, "4/6 4/6")]
    public void Lumarets_Favor_is_copied_for_another_target_once_you_gained_life(bool gained, string sizes)
    {
        var game = Start(new Once("Mine", "Other"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        game.ChangeLife(P1, 1, "gain");
        if (gained) game.ChangeLife(P0, 1, "gain");
        Play(game, "Lumaret's Favor", "{1}{G}");
        Assert.Equal(sizes, PTs(game, mine, other));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, mine, other));
    }

    /// <summary>Picks these targets, one after the other.</summary>
    sealed class Once(params string[] wants) : IDecisionMaker
    {
        int _at;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(wants[decision is ChooseTargets ? Math.Min(_at++, wants.Length - 1) : 0]).Decide(state, decision);
    }

    [Theory]
    [InlineData(false, "4/4")]
    [InlineData(true, "6/6")]
    public void Old_Growth_Educator_grows_if_you_gained_life(bool gained, string size)
    {
        var game = Start();
        game.ChangeLife(P1, 1, "gain");
        if (gained) game.ChangeLife(P0, 1, "gain");
        var it = Play(game, "Old-Growth Educator", "{2}{B}{G}");
        Assert.Equal((size, true, true), (PT(game, it), Has(game, it, "Reach"), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData(3, 16)]
    [InlineData(4, 20)]
    public void Mindwrack_Demon_costs_four_life_in_your_upkeep_without_delirium(int types, int life)
    {
        var game = Start();
        Types(game, types);
        Stack(game, P0, Rock, Rock, Rock, Rock);
        Enter(game, "Mindwrack Demon");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((20, 20), Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, 20), Lives(game));
    }

    [Fact]
    public void Mindwrack_Demon_mills_four_as_it_enters()
    {
        var game = Start();
        var it = Play(game, "Mindwrack Demon", "{2}{B}{B}");
        Assert.Equal(("4/5 Flying Trample", 4, 36), (Sum(game, it), Grave(game), Library(game)));
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 20)]
    public void Bellowing_Saddlebrute_costs_four_life_without_a_raid(bool raid, int life)
    {
        var game = Start();
        var raider = Mine(game);
        if (raid)
        {
            Fight(game, [raider]);
            Combat(game, Step.Main2, []);
        }
        Assert.Equal(("4/5", life), (PT(game, Play(game, "Bellowing Saddlebrute", "{3}{B}")), Life(game)));
    }

    [Theory]
    [InlineData(false, "Graveyard")]
    [InlineData(true, "Battlefield")]
    public void Tragedy_Feaster_eats_a_permanent_unless_you_gained_life(bool gained, string zone)
    {
        var game = Start(new Do("Rock"));
        var it = Play(game, "Tragedy Feaster", "{2}{B}{B}");
        var rock = Put(game, Rock, P0);
        Assert.Equal("7/6 Trample", Sum(game, it));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, rock));
        Turn(game, P0);
        game.ChangeLife(P1, 1, "gain");
        if (gained) game.ChangeLife(P0, 1, "gain");
        Combat(game, Step.End, []);
        Assert.Equal((zone, Zone.Battlefield), ($"{In(game, rock)}", In(game, it)));
    }

    [Theory]
    [InlineData(2, "Mine", "Graveyard,Battlefield")]
    [InlineData(2, "Ravenous Necrotitan", "Battlefield,Graveyard")]
    [InlineData(3, "Mine", "Battlefield,Battlefield")]
    public void Ravenous_Necrotitan_wants_a_creature_unless_they_are_corrupted(int poison, string eaten, string zones)
    {
        var game = Start(new Do(eaten));
        Poison(game, poison);
        var mine = Mine(game);
        var it = Play(game, "Ravenous Necrotitan", "{2}{B}{B}");
        Assert.Equal(zones, Zones(game, mine, it));
    }

    [Theory]
    [InlineData(3, 2, true)]
    [InlineData(4, 2, false)]
    [InlineData(4, 3, true)]
    public void Mournwillow_keeps_the_weak_from_blocking_in_delirium(int types, int power, bool blocks)
    {
        var game = Start();
        Types(game, types);
        var it = Play(game, "Mournwillow", "{1}{B}{G}");
        Assert.Equal("3/2 Haste", Sum(game, it));
        var late = Foe(game, power, 9);
        Assert.Equal(blocks ? 1 : 0, Blockers(game, it, late));
        Turn(game, P1);
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal(1, Blockers(game, it, late));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 3)]
    public void Ishkanah_brings_spiders_in_delirium_and_drains_for_each(int types, int spiders)
    {
        var game = Start(new Do("P1"));
        Types(game, types);
        var it = Play(game, "Ishkanah, Grafwidow", "{4}{G}");
        Assert.Equal(("3/5", true, string.Join("; ", Enumerable.Repeat("1/2 Green Creature Spider", spiders))), (PT(game, it), Has(game, it, "Reach"), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Reach")));
        Foe(game, type: "Spider");
        Pay(game, it, "{6}{B}");
        Assert.Equal((20, 19 - spiders), Lives(game));
    }


    // ---- Siblings of what was mended ------------------------------------------------------------------------------------

    [Theory]
    [InlineData("the only Cleric", 21, 19)]
    [InlineData("a Bear beside a Cleric", 21, 19)]
    [InlineData("a Bear alone", 20, 20)]
    public void Relic_Vial_sees_the_last_Cleric_die(string dies, int mine, int theirs)
    {
        var game = Start();
        var it = Cast(game, "Relic Vial");
        if (dies != "a Bear alone") Mine(game, type: "Cleric", name: "Priest");
        if (dies != "the only Cleric") Mine(game);
        Wants(game, dies == "the only Cleric" ? "Priest" : "Mine");
        Pay(game, it, "{2}{T}", "draw");
        Assert.Equal((1, (mine, theirs)), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(7, 0)]
    public void Decaying_Soil_sees_neither_of_two_that_fill_the_graveyard_together(int cards, int mana)
    {
        var game = Start();
        Seven(game, cards);
        Put(game, "Decaying Soil");
        ObjectId[] two = [Mine(game), Mine(game)];
        Cast(game, "Day of Judgment", settle: false);
        Pool(game, "{2}");
        Settle(game);
        Assert.Equal((mana == 2 ? "Graveyard,Graveyard" : "Hand,Hand", mana), (Zones(game, two), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(5, "One")]
    [InlineData(6, "One,Three,Two")]
    public void Bygone_Marvels_chooses_anew_for_each_of_its_copies(int others, string hand)
    {
        var game = Start(new Once("One", "Two", "Three"));
        foreach (var name in new[] { "One", "Two" }) Bury(game, Creature(name));
        if (others == 6) Bury(game, Creature("Three"));
        Bury(game, Rock, 5);
        Bury(game, Trick, 3);
        var it = Cast(game, "Bygone Marvels");
        Assert.Equal((hand, Zone.Exile), (Names(game, Zone.Hand), In(game, it)));
    }
}
