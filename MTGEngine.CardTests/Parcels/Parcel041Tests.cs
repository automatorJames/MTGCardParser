namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 041: instants and sorceries, most of them measured by an X that says itself what it counts, or lasting until end of turn.</summary>
public sealed class Parcel041Tests : CardPlay
{
    const int Flashback = -2, ForetellExile = -6, Foretold = -7, PlotExile = -10, Plotted = -11, Retrace = -17, BackFace = -26;

    /// <summary>Answers each choice of targets with a list of its own ("A;B|C"), the last one from then on, and shares out what is divided.</summary>
    sealed class Picks(string wants, string says = null, params int[] shares) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants.Split(';'));
        readonly Queue<int> _shares = new(shares);

        public Do Rest { get; } = new(wants.Split(';')[^1], says: says, few: true);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets when _wants.Count > 0 => new Do(_wants.Dequeue(), few: true).Decide(state, decision),
            ChooseNumber when _shares.Count > 0 => new(Number: _shares.Dequeue()),
            _ => Rest.Decide(state, decision),
        };
    }

    /// <summary>Names these in turn when asked for a color.</summary>
    sealed class Colors(params string[] colors) : IDecisionMaker
    {
        readonly Queue<string> _colors = new(colors);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(says: decision is ChooseOne && _colors.Count > 0 ? _colors.Dequeue() : null).Decide(state, decision);
    }

    static Game Start(Picks picks)
    {
        var second = new Do();
        var game = Start((IDecisionMaker)picks, second);
        _agents.AddOrUpdate(game, [picks.Rest, second]);
        return game;
    }

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string has = null) => Put(game, With(Creature(name, power, toughness, type, cost), has), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string has = null) => Put(game, With(Creature(name, power, toughness, type, cost), has), P1);

    static CardDefinition With(CardDefinition card, string keyword) => keyword is null ? card : card with { Keywords = [keyword] };

    static CardDefinition Token(string name = "Token", int power = 1, int toughness = 1, string type = "Bear") => Creature(name, power, toughness, type) with { IsToken = true };

    static CardDefinition Of(string subtype, string name, string cost, params string[] types) => Thing(name, cost, types) with { Subtypes = [subtype] };

    static CardDefinition Walker(int loyalty = 5) => Thing("Walker", "{3}", "Planeswalker") with { Loyalty = loyalty };

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? of = null) => Held(game, Named(card), of);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Dead(Game game, string card, PlayerId? of = null) => Dead(game, Named(card), of);

    static ObjectId[] Many(Game game, int count, CardDefinition card, PlayerId? of = null, Zone zone = Zone.Battlefield) => Enumerable.Range(0, count).Select(_ => Put(game, card, of ?? P0, zone)).ToArray();

    /// <summary>Lands of this name that are tapped, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Swamp", PlayerId? of = null, bool tapped = true)
    {
        var lands = Many(game, count, Named(name), of);
        foreach (var land in lands.Where(_ => tapped)) game.Emit(new Tapped(land));
        return lands;
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name).Order());

    static string HandNames(Game game, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Hand);

    static int Hurt(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static bool HasAll(Game game, ObjectId id, params string[] keywords) => keywords.All(x => Has(game, id, x));

    static bool HasAny(Game game, ObjectId id, params string[] keywords) => keywords.Any(x => Has(game, id, x));

    /// <summary>What the tokens of a player are, each kind once with its number.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).GroupBy(x => Looks(game, x.Id)).Select(x => $"{x.Count()} {x.Key}").Order());

    static void Gain(Game game, PlayerId who, int amount)
    {
        game.ChangeLife(who, amount, "test");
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

    static bool For(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card && cast.Alternative == way);
    }

    /// <summary>Casts the card from where it is for just this mana, after seeing that less isn't enough.</summary>
    static ObjectId As(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null, bool settle = true, bool less = true)
    {
        foreach (var little in less ? TooLittle(mana) : [])
            Assert.False(For(game, card, little, way, by), $"castable for {little}");
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).First(x => x is CastSpell cast && cast.Card == card && cast.Alternative == way), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, int way = -1, bool settle = true) => As(game, Held(game, card), mana, way, settle: settle);

    // ---- until end of turn ----

    [Theory]
    [InlineData("Rock", "4/4 Colorless Artifact Creature Angel", "Colorless Artifact")]
    [InlineData("Bear", "4/4 Green Artifact Creature Angel", "2/2 Green Creature Bear")]
    [InlineData("Sword", "4/4 Colorless Artifact Creature Angel Equipment", "Colorless Artifact Equipment")]
    public void Majestic_Metamorphosis_makes_an_Angel_for_a_turn(string what, string during, string after)
    {
        var game = Start();
        var it = Put(game, what switch { "Rock" => Thing("Rock", "{2}", "Artifact"), "Bear" => Creature("Bear"), _ => Of("Equipment", "Sword", "{2}", "Artifact") }, P0);
        Play(game, "Majestic Metamorphosis", "{2}{U}");
        Assert.Equal((during, true, 1), (Looks(game, it), Has(game, it, "Flying"), Hand(game)));
        Turn(game, P1);
        Assert.Equal((after, false), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Enter_the_Avatar_State_makes_your_creature_an_Avatar_too()
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Foe(game);
        Assert.False(Castable(game, Held(game, "Enter the Avatar State"), "{W}"));
        var it = Mine(game);
        Play(game, "Enter the Avatar State", "{W}");
        Assert.Equal(("2/2 Green Creature Avatar Bear", true, "2/2 Green Creature Bear"), (Looks(game, it), HasAll(game, it, "Flying", "FirstStrike", "Lifelink", "Hexproof"), Looks(game, foe)));
        Turn(game, P1);
        Assert.Equal(("2/2 Green Creature Bear", false), (Looks(game, it), HasAny(game, it, "Flying", "FirstStrike", "Lifelink", "Hexproof")));
    }

    [Fact]
    public void Nightcreep_makes_what_is_there_black_and_the_lands_Swamps()
    {
        var game = Start();
        var (mine, foe, forest, plains) = (Mine(game), Foe(game), Put(game, "Forest"), Put(game, "Plains", P1));
        var walking = Put(game, Of("Island", "Walking", "{0}", "Land", "Creature"), P1);
        Play(game, "Nightcreep", "{B}{B}");
        var later = (Mine(game, "Later"), Put(game, "Mountain"));
        Assert.Equal(("2/2 Black Creature Bear", "2/2 Black Creature Bear", "Colorless Land Swamp", "Colorless Land Swamp", "2/2 Black Creature Land Swamp"),
            (Looks(game, mine), Looks(game, foe), Looks(game, forest), Looks(game, plains), Looks(game, walking)));
        Assert.Equal(("B", "B", "2/2 Green Creature Bear", "R"), (TapsFor(game, forest), TapsFor(game, plains), Looks(game, later.Item1), TapsFor(game, later.Item2)));
        Turn(game, P1);
        Assert.Equal(("2/2 Green Creature Bear", "Colorless Land Forest", "G"), (Looks(game, mine), Looks(game, forest), TapsFor(game, forest)));
    }

    [Fact]
    public void Im_a_Doctor_heals_and_makes_a_Doctor_for_a_turn()
    {
        var game = Start(new Do("Foe|Mine"));
        var (it, foe) = (Mine(game), Foe(game));
        game.Emit(new Tapped(it));
        Play(game, "I'm a Doctor, Not a . . .", "{G}");
        Assert.Equal(("4/4 Green Creature Doctor", 1, false, 0), (Looks(game, it), Counters(game, it), Tapped(game, it), Counters(game, foe)));
        Turn(game, P1);
        Assert.Equal("3/3 Green Creature Bear", Looks(game, it));
    }

    [Theory]
    [InlineData("{1}{R}")]
    [InlineData("{1}{W}")]
    public void Legion_Leadership_doubles_the_power_as_it_is(string mana)
    {
        var game = Start();
        var it = Mine(game, power: 3);
        Count(game, it, "+1/+1", 1);
        As(game, Held(game, "Legion Leadership // Legion Stronghold"), mana);
        Assert.Equal(("8/3", true), (PT(game, it), Has(game, it, "FirstStrike")));
        Turn(game, P1);
        Assert.Equal(("4/3", false), (PT(game, it), Has(game, it, "FirstStrike")));
    }

    [Fact]
    public void Legion_Stronghold_is_a_tapped_land_for_red_or_white()
    {
        var game = Start();
        Assert.False(Castable(game, Held(game, "Legion Leadership // Legion Stronghold"), "{1}{U}"));
        var land = PlayLand(game, "Legion Leadership // Legion Stronghold");
        Assert.Equal(("Legion Stronghold", true, "RW"), (game.State.Object(land).Card.Name, Tapped(game, land), TapsFor(game, land)));
    }

    [Fact]
    public void Besmirch_borrows_a_creature_that_then_must_attack_until_your_next_turn()
    {
        var game = Start();
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        Play(game, "Besmirch", "{1}{R}{R}");
        Assert.Equal((P0, true, false), (Whose(game, foe), Has(game, foe, "Haste"), Tapped(game, foe)));
        Fight(game, []);
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1, Step.Untap);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
        Fight(game, []);
        Assert.Equal("18:18", Lives(game));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Fight(game, []);
        Assert.Equal("18:18", Lives(game));
    }

    [Fact]
    public void Dead_Before_Sunrise_arms_your_outlaws()
    {
        var game = Start(new Do("Foe"));
        var (rogue, pirate, bear, theirs) = (Mine(game, "Rogue", type: "Rogue"), Mine(game, "Pirate", type: "Pirate"), Mine(game), Foe(game, "Theirs", type: "Warlock"));
        var foe = Foe(game, toughness: 9);
        Play(game, "Dead Before Sunrise", "{3}{R}");
        Assert.Equal("3/2 3/2 2/2 2/2", PTs(game, rogue, pirate, bear, theirs));
        Assert.Empty(Abilities(game, bear));
        Assert.Empty(Abilities(game, theirs, P1));
        Pay(game, rogue, "{T}");
        Assert.Equal(3, Hurt(game, foe));
        Turn(game, P0);
        Assert.Empty(Abilities(game, pirate));
        Assert.Equal("2/2", PT(game, pirate));
    }

    [Fact]
    public void Setessan_Tactics_costs_a_green_more_for_each_target_beyond_the_first()
    {
        var game = Start(new Do("One|Two|Three|Foe"));
        var (one, two, three, foe) = (Mine(game, "One"), Mine(game, "Two"), Mine(game, "Three"), Foe(game, power: 1, toughness: 4));
        var tactics = Held(game, "Setessan Tactics");
        Pool(game, "{1}{G}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == tactics), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.Equal("3/3 3/3 2/2 1/4", PTs(game, one, two, three, foe));
        Assert.Empty(Abilities(game, three));
        Assert.True(Offered(game, two, "{T}", "fight"));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, one));
        Assert.Empty(Abilities(game, one));
    }

    [Fact]
    public void Setessan_Tactics_lets_its_target_fight_another_creature()
    {
        var game = Start(new Do("Mine"));
        var it = Mine(game);
        As(game, "Setessan Tactics", "{1}{G}");
        var foe = Foe(game, power: 1, toughness: 4);
        Pay(game, it, "{T}", "fight");
        Assert.Equal((1, 3), (Hurt(game, it), Hurt(game, foe)));
    }

    [Theory]
    [InlineData("Return to Action", "{1}{B}", "3/2", true, 0, false)]
    [InlineData("Demonic Gifts", "{1}{B}", "4/2", false, 0, false)]
    [InlineData("Fake Your Own Death", "{1}{B}", "4/2", true, 1, false)]
    [InlineData("Presumed Dead", "{1}{B}", "4/2", false, 0, true)]
    public void It_comes_back_from_death_under_its_owner_and_only_once(string card, string mana, string size, bool tapped, int treasures, bool suspected)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        Play(game, card, mana);
        Assert.Equal((size, card == "Return to Action"), (PT(game, foe), Has(game, foe, "Lifelink")));
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, P1, "2/2", tapped, treasures, suspected), (In(game, foe), Whose(game, foe), PT(game, foe), Tapped(game, foe), On(game, "Treasure"), Has(game, foe, "Menace")));
        Assert.Empty(Tokens(game, P1));
        var mine = Mine(game);
        game.Emit(new Untapped(foe));
        Fight(game, [mine], (foe, mine));
        Assert.Equal(suspected ? 18 : 20, Life(game, P1));
        if (In(game, foe) == Zone.Battlefield) Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData("Return to Action", "{1}{B}")]
    [InlineData("Demonic Gifts", "{1}{B}")]
    [InlineData("Fake Your Own Death", "{1}{B}")]
    [InlineData("Presumed Dead", "{1}{B}")]
    [InlineData("Ashnod's Intervention", "{B}")]
    public void The_gift_of_a_second_life_ends_with_the_turn(string card, string mana)
    {
        var game = Start(new Do("Mine"));
        var it = Mine(game);
        Play(game, card, mana);
        Turn(game, P1);
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Fake_Your_Own_Death_leaves_a_Treasure_for_a_token_too()
    {
        var game = Start(new Do("Token"));
        var token = Put(game, Token(), P0);
        Play(game, "Fake Your Own Death", "{1}{B}");
        Dies(game, token);
        var treasure = Tokens(game).Single().Id;
        Assert.Equal("Colorless Artifact Treasure", Looks(game, treasure));
    }

    [Theory]
    [InlineData(Zone.Graveyard, Zone.Hand)]
    [InlineData(Zone.Exile, Zone.Hand)]
    [InlineData(Zone.Library, Zone.Library)]
    public void Ashnods_Intervention_returns_the_dead_and_the_exiled_to_their_owners_hand(Zone gone, Zone then)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        Play(game, "Ashnod's Intervention", "{B}");
        Assert.Equal("4/2", PT(game, foe));
        game.MoveToZone(foe, gone);
        Settle(game);
        Assert.Equal((then, then == Zone.Hand ? "0:1" : "0:0"), (In(game, foe), Hands(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Storm_the_Citadel_lets_each_creature_that_hits_destroy_something(bool walker)
    {
        var game = Start(new Do("My Rock|Rock|Aura"));
        var (one, two) = (Mine(game, "One"), Mine(game, "Two"));
        var myRock = Put(game, Thing("My Rock", "{2}", "Artifact"), P0);
        var (rock, aura, bear) = (Put(game, Thing("Rock", "{2}", "Artifact"), P1), Put(game, Thing("Aura", "{2}", "Enchantment"), P1), Foe(game));
        var target = Put(game, Walker(9), P1);
        Play(game, "Storm the Citadel", "{4}{G}");
        var later = Mine(game, "Later");
        Assert.Equal("4/4 4/4 2/2 2/2", PTs(game, one, two, later, bear));
        if (walker)
        {
            Attack(game, one);
            game.DealDamage(one, TargetRef.Of(target), 4, true);
            Settle(game);
        }
        else
        {
            Fight(game, [one, later]);
            Assert.Equal("Graveyard,Battlefield", Zones(game, rock, aura));
            Fight(game, [two]);
        }
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, walker ? Zone.Battlefield : Zone.Graveyard, Zone.Battlefield), (In(game, myRock), In(game, rock), In(game, aura), In(game, bear)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, one));
    }

    [Fact]
    public void Dreadmaws_Ire_is_for_an_attacker_and_breaks_an_artifact_of_the_player_it_hits()
    {
        var game = Start(new Do("My Rock|Rock|Home|Mine"));
        var (home, it, foe) = (Mine(game, "Home"), Mine(game), Foe(game));
        var (myRock, rock) = (Put(game, Thing("My Rock", "{2}", "Artifact"), P0), Put(game, Thing("Rock", "{2}", "Artifact"), P1));
        Assert.False(Castable(game, Held(game, "Dreadmaw's Ire"), "{R}"));
        Combat(game, Step.DeclareAttackers, [it]);
        Play(game, "Dreadmaw's Ire", "{R}");
        Assert.Equal(("2/2 4/4", true), (PTs(game, home, it), Has(game, it, "Trample")));
        Combat(game, Step.DeclareBlockers, [it], (foe, it));
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal((18, "Battlefield,Graveyard"), (Life(game, P1), Zones(game, myRock, rock)));
    }

    [Fact]
    public void Rabid_Attack_gives_any_number_of_your_creatures_a_card_to_die_for()
    {
        var game = Start(new Do("One|Two|Foe"));
        var (one, two, three, foe) = (Mine(game, "One"), Mine(game, "Two"), Mine(game, "Three"), Foe(game));
        Play(game, "Rabid Attack", "{1}{B}");
        Assert.Equal("3/2 3/2 2/2 2/2", PTs(game, one, two, three, foe));
        Dies(game, one);
        Dies(game, three);
        Assert.Equal("1:0", Hands(game));
        Dies(game, two);
        Assert.Equal("2:0", Hands(game));
    }

    [Fact]
    public void Rabid_Attack_ends_with_the_turn_and_may_have_no_target()
    {
        var game = Start();
        As(game, "Rabid Attack", "{1}{B}");
        var it = Mine(game);
        As(game, "Rabid Attack", "{1}{B}");
        Turn(game, P1);
        Dies(game, it);
        Assert.Equal(0, Hand(game));
    }

    [Fact]
    public void Root_Manipulation_gains_a_life_for_each_attacker()
    {
        var game = Start();
        var (one, two, foe) = (Mine(game, "One"), Mine(game, "Two"), Foe(game));
        Play(game, "Root Manipulation", "{3}{B}{G}");
        Assert.Equal(("4/4 4/4 2/2", true, false), (PTs(game, one, two, foe), HasAll(game, one, "Menace"), Has(game, foe, "Menace")));
        Fight(game, [one, two], (foe, one));
        Assert.Equal("22:12", Lives(game));
        Turn(game, P0, Step.Untap);
        Fight(game, [one]);
        Assert.Equal(("22:10", false), (Lives(game), Has(game, one, "Menace")));
    }

    [Theory]
    [InlineData("{G}{G}{G}", true)]
    [InlineData("{6}", true)]
    [InlineData("{4}{G}", true)]
    [InlineData("{5}", false)]
    [InlineData("{1}{G}{G}", false)]
    public void Tower_Above_has_three_costs_of_a_green_or_two(string mana, bool enough)
    {
        var game = Start();
        Mine(game);
        var it = Held(game, "Tower Above");
        Assert.Equal((enough, 6), (For(game, it, mana), game.State.Object(it).Card.ManaCost.ManaValue));
        if (enough) As(game, it, mana, less: false);
    }

    [Fact]
    public void Tower_Above_makes_the_creature_of_your_choice_block()
    {
        var game = Start(new Picks("Mine;Second"));
        var (it, first, second) = (Mine(game), Foe(game, "First", toughness: 9), Foe(game, "Second", toughness: 9));
        As(game, "Tower Above", "{G}{G}{G}");
        Assert.Equal(("6/6", true), (PT(game, it), HasAll(game, it, "Trample", "Wither")));
        Fight(game, [it]);
        Assert.Equal((6, 0, "2/9 -4/3", 20), (Counters(game, second, "-1/-1"), Hurt(game, second), PTs(game, first, second), Life(game, P1)));
        Turn(game, P0, Step.Untap);
        Assert.Equal("2/2", PT(game, it));
        Fight(game, [it]);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("Heir", 4)]
    [InlineData("", 0)]
    public void Galufs_Final_Act_passes_the_power_it_had_on(string heir, int counters)
    {
        var game = Start(new Do("Mine|" + heir, few: true));
        var it = Mine(game);
        Count(game, it, "+1/+1", 1);
        var other = Foe(game, "Heir");
        Play(game, "Galuf's Final Act", "{1}{G}");
        Assert.Equal("4/3", PT(game, it));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, counters), (In(game, it), Counters(game, other)));
        Turn(game, P1);
        Dies(game, other);
    }

    [Fact]
    public void Water_Wings_sets_the_base_and_leaves_the_counters()
    {
        var game = Start(new Do("Foe|Mine"));
        var (it, foe) = (Mine(game), Foe(game));
        Count(game, it, "+1/+1", 1);
        Play(game, "Water Wings", "{1}{U}");
        Assert.Equal(("5/5", true, "2/2"), (PT(game, it), HasAll(game, it, "Flying", "Hexproof"), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal(("3/3", false), (PT(game, it), HasAny(game, it, "Flying", "Hexproof")));
    }

    [Fact]
    public void Aspirants_Ascent_flies_over_and_poisons_once()
    {
        var game = Start(new Do("Mine"));
        var (it, foe) = (Mine(game), Foe(game));
        Play(game, "Aspirant's Ascent", "{U}");
        Assert.Equal(("3/5 2/2", true, false), (PTs(game, it, foe), Has(game, it, "Flying"), Has(game, foe, "Flying")));
        Fight(game, [it], (foe, it));
        Assert.Equal((17, 1), (Life(game, P1), game.P1().Poison));
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Assert.Equal((15, 1), (Life(game, P1), game.P1().Poison));
    }

    [Fact]
    public void Heroic_Reinforcements_makes_two_Soldiers_and_lifts_all_of_yours()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Heroic Reinforcements", "{2}{R}{W}");
        var later = Mine(game, "Later");
        Assert.Equal(("2 2/2 White Creature Soldier", "3/3 2/2 2/2", true, false), (Made(game), PTs(game, mine, foe, later), Tokens(game).All(x => Has(game, x.Id, "Haste")) && Has(game, mine, "Haste"), HasAny(game, later, "Haste")));
        Turn(game, P1);
        Assert.Equal(("2 1/1 White Creature Soldier", "2/2", false), (Made(game), PT(game, mine), Has(game, mine, "Haste")));
    }

    [Fact]
    public void Armor_of_Shadows_keeps_a_creature_alive_for_the_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Mine(game);
        Play(game, "Armor of Shadows", "{B}");
        Hit(game, it, it, 5);
        Assert.Equal(("3/2", Zone.Battlefield, true), (PT(game, it), In(game, it), Has(game, it, "Indestructible")));
        Turn(game, P1);
        Hit(game, it, it, 5);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Chorus_of_Might_counts_your_creatures_as_it_resolves()
    {
        var game = Start(new Do("Foe"));
        var (one, two) = (Mine(game, "One"), Mine(game, "Two"));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        var chorus = As(game, "Chorus of Might", "{3}{G}", settle: false);
        game.MoveToZone(one, Zone.Graveyard);
        Mine(game, "Three");
        Mine(game, "Four");
        Settle(game);
        Assert.Equal(("5/5", true, "2/2", Zone.Graveyard), (PT(game, foe), Has(game, foe, "Trample"), PT(game, two), In(game, chorus)));
    }

    [Fact]
    public void Fists_of_Flame_counts_the_card_it_draws_and_no_later_one()
    {
        var game = Start();
        var it = Mine(game);
        game.Draw(P0, 1);
        game.Draw(P1, 3);
        Play(game, "Fists of Flame", "{1}{R}");
        Assert.Equal(("4/2", true, 2), (PT(game, it), Has(game, it, "Trample"), Hand(game)));
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal("4/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Traitorous_Instinct_borrows_a_creature_until_the_end_of_the_turn()
    {
        var game = Start();
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        Play(game, "Traitorous Instinct", "{3}{R}");
        Assert.Equal((P0, false, "4/2", true), (Whose(game, foe), Tapped(game, foe), PT(game, foe), Has(game, foe, "Haste")));
        Turn(game, P1);
        Assert.Equal((P1, "2/2", false), (Whose(game, foe), PT(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData(null, "3/3", "1/1")]
    [InlineData("Mine", null, "1/1")]
    [InlineData("Foe", "3/3", null)]
    public void Skulduggery_needs_both_targets_but_does_with_one_left(string gone, string mine, string theirs)
    {
        var game = Start();
        var it = Mine(game);
        Assert.False(Castable(game, Held(game, "Skulduggery"), "{B}"));
        var foe = Foe(game);
        As(game, "Skulduggery", "{B}", settle: false);
        if (gone is not null) game.MoveToZone(gone == "Mine" ? it : foe, Zone.Graveyard);
        Settle(game);
        Assert.Equal((mine, theirs), (gone == "Mine" ? null : PT(game, it), gone == "Foe" ? null : PT(game, foe)));
    }

    [Fact]
    public void Zealous_Persecution_lifts_yours_and_lowers_theirs()
    {
        var game = Start();
        var (mine, foe, weak) = (Mine(game), Foe(game), Foe(game, "Weak", 1, 1));
        Play(game, "Zealous Persecution", "{W}{B}");
        Assert.Equal(("3/3 1/1", Zone.Graveyard), (PTs(game, mine, foe), In(game, weak)));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, mine, foe));
    }

    [Fact]
    public void Rookie_Mistake_is_for_two_different_creatures()
    {
        var game = Start(new Do("One|Two"));
        var one = Mine(game, "One");
        Assert.False(Castable(game, Held(game, "Rookie Mistake"), "{U}"));
        var two = Foe(game, "Two");
        Play(game, "Rookie Mistake", "{U}");
        Assert.Equal("2/4 0/2", PTs(game, one, two));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, one, two));
    }

    [Fact]
    public void Release_to_the_Wind_lets_the_owner_cast_the_card_for_nothing()
    {
        var game = Start(new Do("Land|Foe"));
        var land = Put(game, Thing("Land", "{0}", "Land"), P1);
        var foe = Foe(game, cost: "{5}{G}{G}");
        game.Emit(new ControlChanged(foe, P0));
        Play(game, "Release to the Wind", "{2}{U}");
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, foe), In(game, land)));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == foe);
        Turn(game, P1);
        Turn(game, P0);
        Turn(game, P1);
        Pool(game, "", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().Single(x => x.Card == foe), P1);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Gandalf_Goblins_Bane_answers_noncreature_spells()
    {
        var game = Start();
        var it = Play(game, "Gandalf, Goblins' Bane // Flameshape", "{2}{R}");
        Cast(game, Creature("Ally"));
        Assert.Equal(("2/3", "20:20"), (PT(game, it), Lives(game)));
        Cast(game, Thing("Rock", "{2}", "Artifact"));
        Cast(game, "Opt", P1);
        Assert.Equal(("3/4", "20:19"), (PT(game, it), Lives(game)));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Fact]
    public void Flameshape_hides_two_cards_a_Wizard_may_play()
    {
        var game = Start();
        var (deep, land, spell) = (Top(game, "Shock"), Top(game, "Mountain"), Top(game, Creature("Ogre", cost: "{2}{R}")));
        var gandalf = As(game, "Gandalf, Goblins' Bane // Flameshape", "{1}{R}", BackFace);
        Assert.Equal("Library,Exile,Exile,Exile", Zones(game, deep, land, spell, gandalf));
        Assert.True(game.State.Object(land).FaceDown && game.State.Object(spell).FaceDown);
        Assert.False(CanCast(game, land) || CanCast(game, spell));
        As(game, gandalf, "{2}{R}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, deep));
        As(game, spell, "{2}{R}");
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Settle(game);
        Assert.Equal("Library,Battlefield,Battlefield", Zones(game, deep, land, spell));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Makeshift_Mannequin_falls_apart_when_aimed_at_while_it_has_the_counter(bool counter, Zone zone)
    {
        var game = Start(new Do("Dead"));
        var it = Dead(game, Creature("Dead", 2, 5));
        Play(game, "Makeshift Mannequin", "{3}{B}");
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Counters(game, it, "mannequin")));
        Turn(game, P1);
        if (!counter) Count(game, it, "mannequin", -1);
        Cast(game, "Giant Growth");
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Memory_Deluge_looks_as_deep_as_the_mana_spent()
    {
        var game = Start(new Do("Eight|Seven|Five|Four|Three"));
        foreach (var name in new[] { "Eight", "Seven", "Six", "Five", "Four", "Three", "Two", "One" }) Top(game, Creature(name));
        var deluge = Play(game, "Memory Deluge", "{2}{U}{U}");
        Assert.Equal(("Four,Three", "Five", Zone.Graveyard), (HandNames(game), game.State.Object(game.P0().Library[0]).Card.Name, In(game, deluge)));
        Assert.Equal("One,Two", Names(game, game.P0().Library.TakeLast(2)));
        foreach (var name in new[] { "Eight", "Seven", "Six", "Five", "Four", "Three", "Two", "One" }) Top(game, Creature(name));
        As(game, deluge, "{5}{U}{U}", Flashback);
        Assert.Equal(("Five,Four,Seven,Three", Zone.Exile), (HandNames(game), In(game, deluge)));
    }

    [Theory]
    [InlineData(3, "creatures", "Three")]
    [InlineData(1, "creatures", null)]
    [InlineData(3, "planeswalkers", "Walker")]
    [InlineData(0, "creatures", "Zero")]
    public void Blood_on_the_Snow_returns_as_much_as_the_snow_paid(int snow, string mode, string back)
    {
        var game = Start(new Do("Four|Walker|Three|Zero", says: mode));
        var walker = Put(game, Walker(), P0);
        var (four, three) = (Mine(game, "Four", cost: "{3}{G}"), Mine(game, "Three", cost: "{2}{G}"));
        var foe = Foe(game);
        if (back == "Zero") Mine(game, "Zero", cost: "{0}");
        Lands(game, snow, "Snow-Covered Swamp", tapped: false);
        Lands(game, 6 - snow, "Swamp", tapped: false);
        As(game, Held(game, "Blood on the Snow"), "");
        var after = mode == "creatures" ? Zone.Graveyard : Zone.Battlefield;
        Assert.Equal((after, after, Zone.Battlefield), (In(game, four), In(game, foe), In(game, walker)));
        Assert.Equal(back == "Three" || mode != "creatures" ? 1 : 0, On(game, "Three"));
        Assert.Equal(back == "Zero" ? 1 : 0, On(game, "Zero"));
        Assert.Equal(P0, Whose(game, three));
    }

    [Theory]
    [InlineData(2, 2, 1)]
    [InlineData(0, 0, 0)]
    public void Blessing_of_Frost_hands_out_what_the_snow_paid_then_draws(int snow, int counters, int cards)
    {
        var game = Start(new Do("Mine", number: 2));
        var (it, small, foe) = (Mine(game), Mine(game, "Small", 1, 1), Foe(game, power: 7));
        Lands(game, snow, "Snow-Covered Forest", tapped: false);
        Lands(game, 4 - snow, "Forest", tapped: false);
        As(game, Held(game, "Blessing of Frost"), "");
        Assert.Equal((counters, 0, 0, cards), (Counters(game, it), Counters(game, small), Counters(game, foe), Hand(game)));
    }

    [Fact]
    public void Blessing_of_Frost_may_spread_its_counters()
    {
        var game = Start(new Do(number: 1));
        var (one, two, three) = (Mine(game, "One"), Mine(game, "Two", 3), Mine(game, "Three", 3));
        Lands(game, 4, "Snow-Covered Forest", tapped: false);
        As(game, Held(game, "Blessing of Frost"), "");
        Assert.Equal(4, Counters(game, one) + Counters(game, two) + Counters(game, three));
        Assert.All(new[] { one, two, three }, x => Assert.InRange(Counters(game, x), 1, 2));
        Assert.Equal(new[] { one, two, three }.Count(x => Now(game, x).Power >= 4), Hand(game));
    }

    [Theory]
    [InlineData(2, 0, "5/2")]
    [InlineData(5, 0, "2/2")]
    [InlineData(5, 2, "4/2")]
    [InlineData(6, 0, "2/2")]
    public void Overwhelming_Victory_gives_the_excess_as_power(int toughness, int damage, string size)
    {
        var game = Start(new Do("Foe"));
        var (one, two, foe, other) = (Mine(game, "One"), Mine(game, "Two"), Foe(game, toughness: toughness), Foe(game, "Other"));
        if (damage > 0) Hit(game, one, foe, damage);
        Play(game, "Overwhelming Victory", "{4}{R}");
        Assert.Equal((size, size, "2/2", true, false), (PT(game, one), PT(game, two), PT(game, other), Has(game, one, "Trample") && Has(game, two, "Trample"), Has(game, other, "Trample")));
        Assert.Equal(toughness > 5 ? Zone.Battlefield : Zone.Graveyard, In(game, foe));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, one), Has(game, one, "Trample")));
    }

    // ---- as much damage, as many cards ----

    [Fact]
    public void Hobbits_Sting_counts_creatures_and_Foods_and_a_Food_creature_twice()
    {
        var game = Start(new Do("Foe"));
        Mine(game);
        Put(game, Of("Food", "Bread", "{1}", "Artifact"), P0);
        Put(game, Of("Food", "Cookie", "{1}", "Artifact", "Creature"), P0);
        Put(game, Of("Food", "Theirs", "{1}", "Artifact"), P1);
        var foe = Foe(game, toughness: 9);
        Play(game, "Hobbit's Sting", "{1}{W}");
        Assert.Equal(4, Hurt(game, foe));
    }

    [Fact]
    public void Calamitous_Cave_In_counts_your_Caves_here_and_in_the_graveyard()
    {
        var game = Start();
        var cave = Of("Cave", "Cave", "{0}", "Land");
        Put(game, cave, P0);
        Put(game, cave, P1);
        Many(game, 2, cave, zone: Zone.Graveyard);
        Dead(game, cave, P1);
        Dead(game, "Forest");
        var (mine, foe, walker) = (Mine(game, toughness: 9), Foe(game, toughness: 9), Put(game, Walker(5), P1));
        Play(game, "Calamitous Cave-In", "{3}{R}");
        Assert.Equal((3, 3, 2, "20:20"), (Hurt(game, mine), Hurt(game, foe), Counters(game, walker, "loyalty"), Lives(game)));
    }

    [Fact]
    public void Metamorphosis_turns_a_creature_into_mana_for_creatures()
    {
        var game = Start(new Do("Mine", says: "red"));
        Assert.False(Castable(game, Held(game, "Metamorphosis"), "{G}"));
        var it = Mine(game, cost: "{2}{G}{G}");
        var (small, big, spell) = (Held(game, Creature("Small", cost: "{4}{R}")), Held(game, Creature("Big", cost: "{5}{R}")), Held(game, Thing("Rock", "{1}", "Artifact")));
        Play(game, "Metamorphosis", "{G}");
        Assert.Equal((Zone.Graveyard, 5), (In(game, it), game.P0().Pool.Total + game.P0().RestrictedList.Sum(x => x.Amount)));
        game.Emit(new PriorityGiven(P0));
        var offered = game.LegalActions(P0).OfType<CastSpell>().ToList();
        Assert.Equal((true, false, false), (offered.Any(x => x.Card == small), offered.Any(x => x.Card == big), offered.Any(x => x.Card == spell)));
        game.Take(offered.First(x => x.Card == small), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, small));
    }

    [Fact]
    public void Eldritch_Evolution_finds_a_creature_of_two_more()
    {
        var game = Start(new Do("Mine|Five|Four|Rock"));
        Assert.False(Castable(game, Held(game, "Eldritch Evolution"), "{1}{G}{G}"));
        var it = Mine(game);
        var (five, four, rock) = (Top(game, Creature("Five", cost: "{4}{G}")), Top(game, Creature("Four", cost: "{3}{G}")), Top(game, Thing("Rock", "{1}", "Artifact")));
        var spell = Play(game, "Eldritch Evolution", "{1}{G}{G}");
        Assert.Equal("Graveyard,Library,Battlefield,Library,Exile", Zones(game, it, five, four, rock, spell));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Road_Rage_counts_your_Mounts_and_Vehicles(bool walker)
    {
        var game = Start(new Do(walker ? "Walker" : "Foe"));
        Mine(game);
        Mine(game, "Horse", type: "Mount");
        Put(game, Of("Vehicle", "Car", "{2}", "Artifact"), P0);
        Put(game, Thing("Both", "{2}", "Artifact", "Creature") with { Subtypes = ["Mount", "Vehicle"] }, P0);
        Put(game, Of("Vehicle", "Theirs", "{2}", "Artifact"), P1);
        var (foe, target) = (Foe(game, toughness: 9), Put(game, Walker(9), P1));
        Play(game, "Road Rage", "{R}");
        Assert.Equal(walker ? (0, 4) : (5, 9), (Hurt(game, foe), Counters(game, target, "loyalty")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Focus_Fire_is_for_a_creature_in_combat_and_counts_creatures_and_Spacecraft_once(bool blocking)
    {
        var game = Start(new Do("Home|Foe"));
        var it = Mine(game, toughness: 9);
        Put(game, Of("Spacecraft", "Ship", "{2}", "Artifact"), P0);
        Put(game, Of("Spacecraft", "Living Ship", "{2}", "Artifact", "Creature"), P0);
        Put(game, Of("Spacecraft", "Theirs", "{2}", "Artifact"), P1);
        var (home, foe) = (Foe(game, "Home"), Foe(game, toughness: 9));
        Assert.False(Castable(game, Held(game, "Focus Fire"), "{W}"));
        if (blocking)
        {
            Attack(game, it);
            Block(game, (foe, it));
        }
        else
        {
            Turn(game, P1);
            Attack(game, foe);
        }
        Play(game, "Focus Fire", "{W}");
        Assert.Equal((5, 0), (Hurt(game, foe), Hurt(game, home)));
    }

    [Fact]
    public void Thunder_Salvo_counts_your_other_spells_this_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, toughness: 19);
        Cast(game, "Opt");
        Turn(game, P1);
        Turn(game, P0);
        Cast(game, "Opt");
        Cast(game, "Opt", P1);
        var salvo = As(game, "Thunder Salvo", "{1}{R}", settle: false);
        Cast(game, Thing("Lamp", "{1}", "Artifact") with { Keywords = ["Flash"] });
        Assert.Equal((4, Zone.Graveyard), (Hurt(game, foe), In(game, salvo)));
    }

    [Fact]
    public void Aether_Burst_has_a_target_more_for_each_in_any_graveyard_as_it_is_cast()
    {
        var game = Start(new Do("One|Two|Three|Four|Mine"));
        var ids = new[] { Foe(game, "One"), Foe(game, "Two"), Foe(game, "Three"), Foe(game, "Four"), Mine(game) };
        Dead(game, "Aether Burst");
        var theirs = Dead(game, "Aether Burst", P1);
        As(game, "Aether Burst", "{1}{U}", settle: false);
        game.MoveToZone(theirs, Zone.Exile);
        Settle(game);
        Assert.Equal(("Hand,Hand,Hand,Battlefield,Battlefield", "0:3"), (Zones(game, ids), Hands(game)));
        Turn(game, P1);
        Turn(game, P0);
        game.MoveToZone(game.P0().Graveyard[0], Zone.Exile);
        game.MoveToZone(game.P0().Graveyard[0], Zone.Exile);
        As(game, "Aether Burst", "{1}{U}");
        Assert.Equal("Hand,Battlefield", Zones(game, ids[3], ids[4]));
    }

    [Fact]
    public void Mind_Burst_counts_its_namesakes_in_all_graveyards()
    {
        var game = Start(new Do("P1"));
        Many(game, 4, Bear, P1, Zone.Hand);
        Many(game, 2, Bear, P0, Zone.Hand);
        Play(game, "Mind Burst", "{1}{B}");
        Assert.Equal("2:3", Hands(game));
        Dead(game, "Mind Burst", P1);
        Play(game, "Mind Burst", "{1}{B}");
        Assert.Equal("2:0", Hands(game));
    }

    [Fact]
    public void Kjeldoran_War_Cry_counts_its_namesakes_in_all_graveyards()
    {
        var game = Start();
        var (one, two, foe) = (Mine(game, "One"), Mine(game, "Two"), Foe(game));
        Dead(game, "Kjeldoran War Cry", P1);
        Dead(game, "Opt");
        Play(game, "Kjeldoran War Cry", "{1}{W}");
        var later = Mine(game, "Later");
        Assert.Equal("4/4 4/4 2/2 2/2", PTs(game, one, two, foe, later));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, one));
        Play(game, "Kjeldoran War Cry", "{1}{W}");
        Assert.Equal("5/5", PT(game, one));
    }

    [Theory]
    [InlineData(false, 22, 2)]
    [InlineData(true, 20, 0)]
    public void Feast_of_Flesh_counts_its_namesakes_in_all_graveyards(bool gone, int life, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, toughness: 9);
        Dead(game, "Feast of Flesh", P1);
        As(game, "Feast of Flesh", "{B}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((life, damage), (Life(game), Hurt(game, foe)));
    }

    [Fact]
    public void Galvanic_Bombardment_counts_its_namesakes_in_your_graveyard()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, toughness: 19);
        Dead(game, "Galvanic Bombardment", P1);
        Play(game, "Galvanic Bombardment", "{R}");
        Assert.Equal(2, Hurt(game, foe));
        Dead(game, "Galvanic Bombardment");
        Play(game, "Galvanic Bombardment", "{R}");
        Assert.Equal(6, Hurt(game, foe));
    }

    [Fact]
    public void Ancestral_Anger_counts_its_namesakes_in_your_graveyard_and_draws()
    {
        var game = Start(new Do("Mine"));
        var it = Mine(game);
        Dead(game, "Ancestral Anger", P1);
        Play(game, "Ancestral Anger", "{R}");
        Assert.Equal(("3/2", true, 1), (PT(game, it), Has(game, it, "Trample"), Hand(game)));
        Play(game, "Ancestral Anger", "{R}");
        Assert.Equal(("5/2", 2), (PT(game, it), Hand(game)));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("", "One,Three,Two")]
    [InlineData("Cleric", "Four,One,Two")]
    [InlineData("Cleric|Cleric|Wizard|Bear", "Five,Four,One")]
    [InlineData("Cleric Wizard|Rogue|Warrior", "Five,Four,Six")]
    public void Skyclave_Plunder_looks_three_deep_and_one_for_each_of_the_party(string party, string found)
    {
        var game = Start(new Do("Eight|Seven|Six|Five|Four|One"));
        foreach (var member in party.Split('|').Where(x => x != "")) Put(game, Creature("Mine") with { Subtypes = [.. member.Split(' ')] }, P0);
        Foe(game, type: "Warrior");
        foreach (var name in new[] { "Eight", "Seven", "Six", "Five", "Four", "Three", "Two", "One" }) Top(game, Creature(name));
        Play(game, "Skyclave Plunder", "{4}{U}");
        Assert.Equal((found, 45), (HandNames(game), Library(game)));
        Assert.DoesNotContain("Two", Names(game, game.P0().Library.Take(40)).Split(','));
    }

    [Fact]
    public void Serpentine_Curve_counts_instants_and_sorceries_you_own_in_exile_and_graveyard()
    {
        var game = Start();
        Dead(game, "Opt");
        Put(game, "Shock", P0, Zone.Exile);
        Put(game, Thing("Rite", "{1}", "Sorcery"), P0, Zone.Exile);
        Put(game, "Shock", P1, Zone.Exile);
        Dead(game, "Shock", P1);
        Dead(game, Bear);
        Play(game, "Serpentine Curve", "{3}{U}");
        Assert.Equal(("1 4/4 Blue Green Creature Fractal", 4), (Made(game), Counters(game, Tokens(game).Single().Id)));
    }

    [Fact]
    public void Burnt_Offering_burns_a_creature_for_as_much_black_and_red()
    {
        var game = Start(new Do("Mine"));
        Assert.False(Castable(game, Held(game, "Burnt Offering"), "{B}"));
        var it = Mine(game, cost: "{2}{G}");
        Play(game, "Burnt Offering", "{B}");
        var pool = game.P0().Pool;
        Assert.Equal((Zone.Graveyard, 3, 3), (In(game, it), pool.Total, pool.Of(Color.Black) + pool.Of(Color.Red)));
    }

    [Fact]
    public void Burnt_Offering_may_mix_its_mana()
    {
        var game = Start(new Colors("Red", "Black", "Red"));
        Mine(game, cost: "{2}{G}");
        Play(game, "Burnt Offering", "{B}");
        var pool = game.P0().Pool;
        Assert.Equal((3, 1, 2), (pool.Total, pool.Of(Color.Black), pool.Of(Color.Red)));
    }

    [Fact]
    public void Disaster_Radius_deals_what_the_creature_card_shown_costs()
    {
        var game = Start(new Do("Shown"));
        var radius = Held(game, "Disaster Radius");
        Held(game, Thing("Rock", "{4}", "Artifact"));
        Assert.False(Castable(game, radius, "{5}{R}{R}"));
        var shown = Held(game, Creature("Shown", cost: "{2}{G}"));
        var (mine, one, two) = (Mine(game, toughness: 9), Foe(game, "One", toughness: 9), Foe(game, "Two", toughness: 9));
        As(game, radius, "{5}{R}{R}");
        Assert.Equal((0, 3, 3, Zone.Hand, "20:20"), (Hurt(game, mine), Hurt(game, one), Hurt(game, two), In(game, shown), Lives(game)));
    }

    [Fact]
    public void Induce_Despair_weakens_by_what_the_creature_card_shown_costs()
    {
        var game = Start(new Do("Shown|Foe"));
        var despair = Held(game, "Induce Despair");
        var foe = Foe(game, power: 9, toughness: 9);
        Assert.False(Castable(game, despair, "{2}{B}"));
        var shown = Held(game, Creature("Shown", cost: "{2}{G}"));
        As(game, despair, "{2}{B}");
        Assert.Equal(("6/6", Zone.Hand), (PT(game, foe), In(game, shown)));
        Turn(game, P1);
        Assert.Equal("9/9", PT(game, foe));
    }

    [Fact]
    public void Forge_Armor_puts_as_many_counters_as_the_artifact_cost()
    {
        var game = Start(new Do("Rock|Mine"));
        var it = Mine(game);
        Put(game, Thing("Theirs", "{9}", "Artifact"), P1);
        Assert.False(Castable(game, Held(game, "Forge Armor"), "{4}{R}"));
        var rock = Put(game, Thing("Rock", "{3}", "Artifact"), P0);
        Play(game, "Forge Armor", "{4}{R}");
        Assert.Equal((Zone.Graveyard, 3, "5/5"), (In(game, rock), Counters(game, it), PT(game, it)));
    }

    [Fact]
    public void Draconic_Intervention_spares_the_Dragons_and_exiles_the_dead()
    {
        var game = Start(new Do("Rite"));
        Dead(game, Bear);
        Dead(game, "Shock", P1);
        Assert.False(Castable(game, Held(game, "Draconic Intervention"), "{2}{R}{R}"));
        var rite = Dead(game, Thing("Rite", "{3}", "Sorcery"));
        var (weak, foe, strong, dragon) = (Mine(game, "Weak", toughness: 3), Foe(game), Foe(game, "Strong", toughness: 5), Foe(game, "Dragon", type: "Dragon"));
        var spell = Play(game, "Draconic Intervention", "{2}{R}{R}");
        Assert.Equal("Exile,Exile,Exile,Battlefield,Battlefield,Exile", Zones(game, rite, weak, foe, strong, dragon, spell));
        Assert.Equal((3, 0), (Hurt(game, strong), Hurt(game, dragon)));
        Dies(game, strong);
        Assert.Equal(Zone.Exile, In(game, strong));
    }

    [Fact]
    public void Access_Denied_makes_a_Thopter_for_each_mana_of_the_spell()
    {
        var game = Start();
        var spell = Cast(game, "Lightning Helix", P1, settle: false);
        Play(game, "Access Denied", "{3}{U}{U}");
        Assert.Equal((Zone.Graveyard, "20:20", "2 1/1 Colorless Artifact Creature Thopter", true), (In(game, spell), Lives(game), Made(game), Tokens(game).All(x => Has(game, x.Id, "Flying"))));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Hand)]
    public void Hurl_into_History_counters_and_discovers_as_much(bool cast, Zone zone)
    {
        var game = Start(new Do("Spell", yes: cast, says: cast ? null : "hand"));
        Turn(game, P1);
        var (deep, find, big, land) = (Top(game, Creature("Deep", cost: "{1}")), Top(game, Creature("Find", cost: "{2}{G}")), Top(game, Creature("Big", cost: "{3}{G}")), Top(game, "Forest"));
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.False(Castable(game, Held(game, "Hurl into History"), "{3}{U}{U}"));
        Settle(game);
        var spell = Cast(game, Creature("Spell", cost: "{2}{G}"), P1, settle: false);
        As(game, "Hurl into History", "{3}{U}{U}");
        Assert.Equal((Zone.Graveyard, zone), (In(game, spell), In(game, find)));
        Assert.Equal("Library,Library,Library", Zones(game, deep, big, land));
        Assert.Equal("Big,Forest", Names(game, game.P0().Library.TakeLast(2)));
        Assert.Equal(deep, game.P0().Library[0]);
        Assert.Equal(Zone.Graveyard, In(game, bolt));
    }

    [Theory]
    [InlineData("Great Defender", "{W}")]
    [InlineData("Subdue", "{G}")]
    public void Its_toughness_grows_by_its_own_mana_value(string card, string mana)
    {
        var game = Start(new Do("Foe"));
        var (it, foe) = (Mine(game, power: 3), Foe(game, cost: "{2}{G}{G}"));
        Play(game, card, mana);
        Assert.Equal("2/6", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
        Assert.Equal("3/2", PT(game, it));
    }

    [Theory]
    [InlineData("Great Defender", "{W}", 2)]
    [InlineData("Subdue", "{G}", 0)]
    public void Subdue_keeps_the_combat_damage_of_its_target_from_all(string card, string mana, int damage)
    {
        var game = Start(new Do("Foe"));
        var (it, foe) = (Mine(game, power: 3, toughness: 9), Foe(game, cost: "{2}{G}{G}"));
        Play(game, card, mana);
        Fight(game, [it], (foe, it));
        Assert.Equal((damage, 3), (Hurt(game, it), Hurt(game, foe)));
        Hit(game, foe, it, 1);
        Assert.Equal(damage + 1, Hurt(game, it));
    }

    [Fact]
    public void Ichor_Explosion_weakens_all_by_the_power_it_had()
    {
        var game = Start(new Do("Fodder"));
        var ichor = Held(game, "Ichor Explosion");
        var foe = Foe(game, power: 5, toughness: 5);
        Assert.False(Castable(game, ichor, "{5}{B}{B}"));
        var (it, mine, weak) = (Mine(game, "Fodder"), Mine(game, power: 4, toughness: 4), Foe(game, "Weak", 3, 3));
        Count(game, it, "+1/+1", 1);
        As(game, ichor, "{5}{B}{B}");
        Assert.Equal(("1/1 2/2", Zone.Graveyard, Zone.Graveyard), (PTs(game, mine, foe), In(game, it), In(game, weak)));
        Turn(game, P1);
        Assert.Equal("4/4 5/5", PTs(game, mine, foe));
    }

    [Fact]
    public void Call_for_Blood_weakens_one_by_the_power_it_had()
    {
        var game = Start(new Do("Foe|Fodder"));
        var foe = Foe(game, power: 5, toughness: 5);
        Assert.False(Castable(game, Held(game, "Call for Blood"), "{4}{B}"));
        var (fodder, other) = (Mine(game, "Fodder"), Foe(game, "Other", 5, 5));
        Count(game, fodder, "+1/+1", 1);
        var blood = Held(game, "Call for Blood");
        var beside = Mine(game, "Beside");
        game.Emit(new ControlChanged(beside, P1));
        As(game, blood, "{4}{B}");
        Assert.Equal((Zone.Graveyard, "2/2 5/5"), (In(game, fodder), PTs(game, foe, other)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Astarions_Thirst_exiles_a_creature()
    {
        var game = Start(new Do("Foe"));
        var (it, foe) = (Mine(game), Foe(game));
        Play(game, "Astarion's Thirst", "{3}{B}");
        Assert.Equal((Zone.Exile, "2/2"), (In(game, foe), PT(game, it)));
    }

    [Theory]
    [InlineData("P1", null, 17, 3)]
    [InlineData("Other", null, 20, 3)]
    [InlineData("Other", "Other", 20, 3)]
    [InlineData("P1", "Mine", 20, 0)]
    public void Self_Destruct_hits_itself_as_hard_as_the_other(string target, string gone, int life, int damage)
    {
        var game = Start(new Picks("Mine;" + (target == "Other" ? "Mine|Other" : target)));
        var it = Mine(game, power: 3, toughness: 9);
        var other = Foe(game, "Other", toughness: 9);
        As(game, "Self-Destruct", "{1}{R}", settle: false);
        if (gone is not null) game.MoveToZone(gone == "Mine" ? it : other, Zone.Hand);
        Settle(game);
        Assert.Equal((life, damage, target == "Other" && gone is null ? 3 : 0), (Life(game, P1), Hurt(game, it), Hurt(game, other)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Fatal_Frenzy_doubles_a_creature_that_dies_at_the_end_step(bool lost, Zone zone)
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Foe(game);
        Assert.False(Castable(game, Held(game, "Fatal Frenzy"), "{2}{R}"));
        var it = Mine(game, power: 3);
        Play(game, "Fatal Frenzy", "{2}{R}");
        Assert.Equal(("6/2", true, "2/2"), (PT(game, it), Has(game, it, "Trample"), PT(game, foe)));
        if (lost) game.Emit(new ControlChanged(it, P1));
        Combat(game, Step.End, []);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Onward_doubles_the_power_and_Victory_strikes_twice_from_the_graveyard()
    {
        var game = Start();
        var it = Mine(game, power: 3);
        var card = Held(game, "Onward // Victory");
        Assert.False(For(game, card, "{2}{W}", BackFace) || For(game, card, "{2}{W}"));
        As(game, card, "{2}{R}");
        Assert.Equal(("6/2", Zone.Graveyard), (PT(game, it), In(game, card)));
        As(game, card, "{2}{W}", BackFace);
        Assert.Equal((true, Zone.Exile), (Has(game, it, "DoubleStrike"), In(game, card)));
        Turn(game, P1);
        Assert.Equal(("3/2", false), (PT(game, it), Has(game, it, "DoubleStrike")));
    }

    [Fact]
    public void Souls_Might_puts_a_counter_for_each_point_of_power()
    {
        var game = Start(new Do("Mine"));
        var it = Mine(game, power: 3, toughness: 1);
        Count(game, it, "+1/+1", 1);
        Play(game, "Soul's Might", "{4}{G}");
        Assert.Equal((5, "8/6"), (Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(null, "6/6", Zone.Hand)]
    [InlineData("Dead", "9/9", Zone.Exile)]
    [InlineData("Foe", null, Zone.Hand)]
    public void Foul_Renewal_weakens_by_the_toughness_of_the_card_returned(string gone, string size, Zone zone)
    {
        var game = Start(new Do("Dead|Foe"));
        var foe = Foe(game, power: 9, toughness: 9);
        Assert.False(Castable(game, Held(game, "Foul Renewal"), "{3}{B}"));
        var it = Dead(game, Creature("Dead", 1, 3));
        As(game, "Foul Renewal", "{3}{B}", settle: false);
        if (gone is not null) game.MoveToZone(gone == "Foe" ? foe : it, Zone.Exile);
        Settle(game);
        Assert.Equal((zone, size), (In(game, it), gone == "Foe" ? null : PT(game, foe)));
    }

    [Fact]
    public void Scour_the_Desert_makes_Birds_for_the_toughness_exiled()
    {
        var game = Start(new Do("Dead"));
        Dead(game, Creature("Dead", 1, 3), P1);
        Assert.False(Castable(game, Held(game, "Scour the Desert"), "{3}{W}{W}"));
        var it = Dead(game, Creature("Dead", 1, 3));
        Play(game, "Scour the Desert", "{3}{W}{W}");
        Assert.Equal((Zone.Exile, "3 1/1 White Creature Bird", true), (In(game, it), Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Fact]
    public void Entrapment_Maneuver_takes_an_attacker_of_their_choice()
    {
        var game = Start(new Do("P1"), new Do("Second"));
        var (home, one, two) = (Foe(game, "Home"), Foe(game, "First"), Foe(game, "Second", 1, 3));
        Count(game, two, "+1/+1", 1);
        Turn(game, P1);
        Attack(game, one, two);
        Play(game, "Entrapment Maneuver", "{3}{W}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard", "4 1/1 White Creature Soldier"), (Zones(game, home, one, two), Made(game)));
        game.Emit(new CombatEnded());
        Play(game, "Entrapment Maneuver", "{3}{W}");
        Assert.Equal(("Battlefield,Battlefield", 4), (Zones(game, home, one), Tokens(game).Count));
    }

    [Fact]
    public void Reap_returns_as_many_cards_as_they_had_black_permanents_when_it_was_cast()
    {
        var game = Start(new Do("P1|One|Two|Three"));
        var black = Foe(game, "Black", cost: "{B}");
        Foe(game, "Black", cost: "{B}{G}");
        Foe(game);
        Mine(game, cost: "{B}");
        var cards = new[] { Dead(game, Creature("One")), Dead(game, "Forest"), Dead(game, Creature("Two")), Dead(game, Creature("Three")), Dead(game, Creature("One"), P1) };
        var reap = As(game, "Reap", "{1}{G}", settle: false);
        game.MoveToZone(black, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("Hand,Graveyard,Hand,Graveyard,Graveyard", Zone.Graveyard), (Zones(game, cards), In(game, reap)));
    }

    [Fact]
    public void Spectral_Deluge_washes_away_what_isnt_tougher_than_your_Islands()
    {
        var game = Start();
        var (mine, two, three, four) = (Mine(game), Foe(game, "Two"), Foe(game, "Three", 9, 3), Foe(game, "Four", 1, 4));
        Lands(game, 3, "Island");
        Lands(game, 2, "Island", P1);
        Lands(game, 2, "Forest");
        Play(game, "Spectral Deluge", "{4}{U}{U}");
        Assert.Equal("Battlefield,Hand,Hand,Battlefield", Zones(game, mine, two, three, four));
    }

    [Fact]
    public void Spectral_Deluge_is_foretold()
    {
        var game = Start();
        var (foe, deluge) = (Foe(game), Held(game, "Spectral Deluge"));
        Lands(game, 2, "Island");
        As(game, deluge, "{2}", ForetellExile);
        Assert.Equal((Zone.Exile, true, false), (In(game, deluge), game.State.Object(deluge).FaceDown, For(game, deluge, "{1}{U}{U}", Foretold)));
        Turn(game, P1);
        Turn(game, P0);
        As(game, deluge, "{1}{U}{U}", Foretold);
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, foe), In(game, deluge)));
    }

    [Fact]
    public void Jaws_of_Stone_divides_a_damage_for_each_Mountain_there_was_as_it_was_cast()
    {
        var game = Start(new Picks("Foe|P1", null, 2, 1));
        var foe = Foe(game, toughness: 9);
        var mountains = Lands(game, 3, "Mountain");
        Lands(game, 3, "Mountain", P1);
        As(game, "Jaws of Stone", "{5}{R}", settle: false);
        game.MoveToZone(mountains[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal((2, "20:19"), (Hurt(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(2, 18)]
    [InlineData(0, 20)]
    public void Judgment_Bolt_hits_the_controller_for_each_Equipment_you_have(int swords, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, toughness: 9);
        Many(game, swords, Of("Equipment", "Sword", "{1}", "Artifact"));
        Put(game, Of("Equipment", "Sword", "{1}", "Artifact"), P1);
        Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Play(game, "Judgment Bolt", "{3}{R}");
        Assert.Equal((5, $"20:{life}"), (Hurt(game, foe), Lives(game)));
    }

    [Fact]
    public void Jaws_of_Stone_has_no_more_targets_than_damage()
    {
        var game = Start(new Do("One|Two|Three|P1"));
        var foes = new[] { Foe(game, "One", toughness: 9), Foe(game, "Two", toughness: 9), Foe(game, "Three", toughness: 9) };
        As(game, "Jaws of Stone", "{5}{R}");
        Assert.Equal("20:20", Lives(game));
        Lands(game, 2, "Mountain");
        As(game, "Jaws of Stone", "{5}{R}");
        Assert.Equal(("1,1,0", "20:20"), (string.Join(",", foes.Select(x => Hurt(game, x))), Lives(game)));
    }

    [Theory]
    [InlineData("Volcanic Wind", "{4}{R}{R}")]
    [InlineData("Monstrous Onslaught", "{3}{G}{G}")]
    public void It_divides_the_damage_there_was_as_it_was_cast(string card, string mana)
    {
        var game = Start(new Picks("One|Two", null, 1, 3));
        var (one, two) = (Foe(game, "One", toughness: 9), Foe(game, "Two", toughness: 9));
        var (big, small) = (Mine(game, "Big", 4), Mine(game, "Small"));
        As(game, card, mana, settle: false);
        game.MoveToZone(big, Zone.Hand);
        Settle(game);
        Assert.Equal((1, 3, 0), (Hurt(game, one), Hurt(game, two), Hurt(game, small)));
    }

    [Fact]
    public void Undercity_Upheaval_shares_out_the_counters_there_were_as_it_was_cast()
    {
        var game = Start(new Picks("One|Two", null, 2, 1));
        var (one, two, three) = (Mine(game, "One"), Mine(game, "Two"), Mine(game, "Three"));
        var dead = Many(game, 3, Bear, zone: Zone.Graveyard);
        As(game, "Undercity Upheaval", "{1}{G}{G}", settle: false);
        game.MoveToZone(dead[0], Zone.Exile);
        Settle(game);
        Assert.Equal((2, 1, 0, true), (Counters(game, one), Counters(game, two), Counters(game, three), Has(game, three, "Vigilance")));
    }

    [Fact]
    public void Gates_Ablaze_burns_every_creature_for_each_Gate_you_have()
    {
        var game = Start();
        Many(game, 3, Of("Gate", "Gate", "{0}", "Land"));
        Put(game, Of("Gate", "Gate", "{0}", "Land"), P1);
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game, toughness: 9));
        Play(game, "Gates Ablaze", "{2}{R}");
        Assert.Equal((3, 3, "20:20"), (Hurt(game, mine), Hurt(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Exile, true)]
    [InlineData(Zone.Hand, false)]
    public void Rockalanche_bends_a_land_that_comes_back(Zone gone, bool back)
    {
        var game = Start(new Do("Plains"));
        Lands(game, 3, "Forest");
        Lands(game, 2, "Forest", P1);
        var land = Lands(game, 1, "Plains")[0];
        var spell = Play(game, "Rockalanche", "{2}{G}");
        Assert.Equal(("3/3 Colorless Creature Land Plains", 3, true, "W"), (Looks(game, land), Counters(game, land), Has(game, land, "Haste"), TapsFor(game, land)));
        Turn(game, P1);
        game.MoveToZone(land, gone);
        Settle(game);
        Assert.Equal(back ? (Zone.Battlefield, true, "Colorless Land Plains") : (gone, false, "Colorless Land Plains"), (In(game, land), Tapped(game, land), Looks(game, land)));
        if (!back) return;
        Turn(game, P0);
        As(game, spell, "{5}{G}", Flashback);
        Assert.Equal(("3/3", Zone.Exile), (PT(game, land), In(game, spell)));
    }

    [Fact]
    public void Appeal_grows_by_your_creatures_and_Authority_taps_two_of_theirs()
    {
        var game = Start(new Do("Mine|One|Two|Three"));
        var (it, other) = (Mine(game), Mine(game, "Other"));
        var foes = new[] { Foe(game, "One"), Foe(game, "Two"), Foe(game, "Three") };
        var card = Held(game, "Appeal // Authority");
        As(game, card, "{G}");
        Assert.Equal(("4/4 2/2", true, Zone.Graveyard), (PTs(game, it, other), Has(game, it, "Trample"), In(game, card)));
        Assert.False(Has(game, it, "Vigilance"));
        As(game, card, "{1}{W}", BackFace);
        Assert.Equal(("True,True,False", true, false, Zone.Exile), (string.Join(",", foes.Select(x => Tapped(game, x))), Has(game, it, "Vigilance") && Has(game, other, "Vigilance"), Tapped(game, it), In(game, card)));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, it), HasAny(game, it, "Vigilance", "Trample")));
    }

    [Fact]
    public void Dreadwaters_mills_a_card_for_each_land_of_yours()
    {
        var game = Start(new Do("P1"));
        Lands(game, 3);
        Lands(game, 2, "Island", P1);
        Play(game, "Dreadwaters", "{3}{U}");
        Assert.Equal((40, 37, 3), (Library(game), Library(game, P1), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData(false, "5/2", 3)]
    [InlineData(true, "4/2", 2)]
    public void Downhill_Charge_may_cost_one_of_the_Mountains_it_counts(bool sacrifice, string size, int left)
    {
        var game = Start(new Do("Mine"));
        var it = Mine(game);
        var charge = Held(game, "Downhill Charge");
        Lands(game, 2, "Mountain", P1);
        Assert.False(For(game, charge, "", 0));
        Lands(game, 3, "Mountain");
        As(game, charge, sacrifice ? "" : "{2}{R}", sacrifice ? 0 : -1);
        Assert.Equal((size, left, 2), (PT(game, it), On(game, "Mountain"), On(game, "Mountain", P1)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Olivias_Wrath_weakens_all_but_Vampires_by_your_Vampires()
    {
        var game = Start();
        var (one, two, theirs) = (Mine(game, "One", type: "Vampire"), Mine(game, "Two", type: "Vampire"), Foe(game, "Theirs", type: "Vampire"));
        var (mine, foe, weak) = (Mine(game, power: 5, toughness: 5), Foe(game, power: 4, toughness: 4), Foe(game, "Weak"));
        Play(game, "Olivia's Wrath", "{4}{B}");
        Assert.Equal(("2/2 2/2 2/2 3/3 2/2", Zone.Graveyard), (PTs(game, one, two, theirs, mine, foe), In(game, weak)));
        Turn(game, P1);
        Assert.Equal("5/5 4/4", PTs(game, mine, foe));
    }

    [Fact]
    public void Leyline_Invocation_makes_a_Fractal_as_big_as_your_lands_are_many()
    {
        var game = Start();
        Lands(game, 3);
        Lands(game, 2, "Island", P1);
        Mine(game);
        Play(game, "Leyline Invocation", "{5}{G}");
        Assert.Equal(("1 3/3 Blue Green Creature Fractal", 3), (Made(game), Counters(game, Tokens(game).Single().Id)));
    }

    [Theory]
    [InlineData("Foe", false, 23, 3, 9)]
    [InlineData("Walker", false, 23, 0, 6)]
    [InlineData("Foe", true, 20, 0, 9)]
    public void Consuming_Corruption_drains_for_each_Swamp(string target, bool gone, int life, int damage, int loyalty)
    {
        var game = Start(new Do(target));
        var (foe, walker) = (Foe(game, toughness: 9), Put(game, Walker(9), P1));
        Lands(game, 3);
        Lands(game, 2, "Forest");
        Lands(game, 2, "Swamp", P1);
        As(game, "Consuming Corruption", "{B}{B}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((life, damage, loyalty), (Life(game), Hurt(game, foe), Counters(game, walker, "loyalty")));
    }

    [Theory]
    [InlineData("P1", "0:2", "20:18")]
    [InlineData("P0", "2:0", "18:20")]
    public void Monumental_Corruption_draws_and_drains_for_your_artifacts(string target, string hands, string lives)
    {
        var game = Start(new Do(target));
        Many(game, 2, Thing("Rock", "{1}", "Artifact"));
        Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Play(game, "Monumental Corruption", "{3}{B}{B}");
        Assert.Equal((hands, lives), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Camaraderie_gains_draws_and_lifts()
    {
        var game = Start();
        var (one, two, foe) = (Mine(game, "One"), Mine(game, "Two"), Foe(game));
        Play(game, "Camaraderie", "{4}{G}{W}");
        Assert.Equal(("22:20", "2:0", "3/3 3/3 2/2", "2/2"), (Lives(game), Hands(game), PTs(game, one, two, foe), PT(game, Mine(game, "Later"))));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, one));
    }

    [Fact]
    public void Minions_Murmurs_draws_and_costs_a_life_for_each_creature()
    {
        var game = Start();
        Many(game, 3, Bear);
        Foe(game);
        Play(game, "Minions' Murmurs", "{2}{B}{B}");
        Assert.Equal(("17:20", "3:0"), (Lives(game), Hands(game)));
    }

    [Fact]
    public void Haunt_the_Network_counts_its_own_Thopters()
    {
        var game = Start();
        Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Many(game, 4, Thing("Rock", "{1}", "Artifact"), P1);
        Play(game, "Haunt the Network", "{3}{U}{B}");
        Assert.Equal(("2 1/1 Colorless Artifact Creature Thopter", true, "23:17"), (Made(game), Tokens(game).All(x => Has(game, x.Id, "Flying")), Lives(game)));
    }

    [Fact]
    public void Curry_Favor_drains_for_each_Knight_and_leaves_the_Swordmaster()
    {
        var game = Start();
        Mine(game, "One", type: "Knight");
        Mine(game, "Two", type: "Knight");
        Mine(game);
        Foe(game, type: "Knight");
        var it = As(game, "Smitten Swordmaster // Curry Favor", "{B}", BackFace);
        Assert.Equal(("22:18", Zone.Exile), (Lives(game), In(game, it)));
        As(game, it, "{1}{B}");
        Assert.Equal(("2/1 Black Creature Human Knight", true), (Looks(game, it), Has(game, it, "Lifelink")));
        Hit(game, it, P1, 2);
        Assert.Equal("24:16", Lives(game));
    }

    [Fact]
    public void Hare_Raising_lifts_one_by_your_creatures_and_the_Hare_lifts_the_tokens()
    {
        var game = Start(new Do("Mine"));
        var (it, token, theirs) = (Mine(game), Put(game, Token(), P0), Put(game, Token("Theirs"), P1));
        var hare = As(game, "Pollen-Shield Hare // Hare Raising", "{G}", BackFace);
        Assert.Equal(("4/4 1/1", true, false, Zone.Exile), (PTs(game, it, token), Has(game, it, "Vigilance"), Has(game, token, "Vigilance"), In(game, hare)));
        As(game, hare, "{1}{W}");
        Assert.Equal("4/4 2/2 1/1 2/2", PTs(game, it, token, theirs, hare));
        Turn(game, P1);
        Assert.Equal(("2/2 2/2", false), (PTs(game, it, token), Has(game, it, "Vigilance")));
    }

    [Fact]
    public void Dead_of_Winter_weakens_what_isnt_snow_by_your_snow_permanents()
    {
        var game = Start();
        Lands(game, 2, "Snow-Covered Swamp");
        Lands(game, 2, "Snow-Covered Swamp", P1);
        Lands(game, 2);
        var yeti = Put(game, Creature("Yeti") with { Supertypes = ["Snow"] }, P0);
        var theirs = Put(game, Creature("Theirs") with { Supertypes = ["Snow"] }, P1);
        var (mine, foe, weak) = (Mine(game, power: 5, toughness: 5), Foe(game, power: 4, toughness: 4), Foe(game, "Weak", 3, 3));
        Play(game, "Dead of Winter", "{2}{B}");
        Assert.Equal(("2/2 2/2 2/2 1/1", Zone.Graveyard, "4/4"), (PTs(game, yeti, theirs, mine, foe), In(game, weak), PT(game, Foe(game, "Later", 4, 4))));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, mine));
    }

    [Fact]
    public void Harvest_Season_finds_a_basic_for_each_tapped_creature()
    {
        var game = Start(new Do("Cave|Forest"));
        foreach (var id in new[] { Mine(game, "One"), Mine(game, "Two"), Foe(game) }) game.Emit(new Tapped(id));
        Mine(game);
        var cave = Top(game, Thing("Cave", "{0}", "Land"));
        Play(game, "Harvest Season", "{2}{G}");
        Assert.Equal((2, Zone.Library, true), (On(game, "Forest"), In(game, cave), game.State.Battlefield.Where(x => x.Card.IsLand).All(x => x.Tapped)));
    }

    [Fact]
    public void Curious_Herd_makes_a_Beast_for_each_artifact_of_theirs()
    {
        var game = Start();
        Many(game, 2, Thing("Rock", "{1}", "Artifact"), P1);
        Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Play(game, "Curious Herd", "{3}{G}");
        Assert.Equal(("2 3/3 Green Creature Beast", 0), (Made(game), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("P1", "0:2", "20:18")]
    [InlineData("P0", "1:0", "19:20")]
    public void Pact_of_the_Serpent_counts_the_chosen_kind_among_the_targets_creatures(string target, string hands, string lives)
    {
        var game = Start(new Do(target, says: "Goblin"));
        Mine(game, type: "Goblin");
        Foe(game, "One", type: "Goblin");
        Foe(game, "Two", type: "Goblin");
        Foe(game);
        Play(game, "Pact of the Serpent", "{1}{B}{B}");
        Assert.Equal((hands, lives), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Deploy_to_the_Front_makes_a_Soldier_for_each_creature_there_is()
    {
        var game = Start();
        Mine(game);
        Many(game, 2, Bear, P1);
        Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Play(game, "Deploy to the Front", "{5}{W}{W}");
        Assert.Equal("3 1/1 White Creature Soldier", Made(game));
    }

    [Fact]
    public void Chain_Reaction_burns_every_creature_for_each_creature()
    {
        var game = Start();
        var ids = new[] { Mine(game, toughness: 9), Foe(game, "One", toughness: 9), Foe(game, "Two", toughness: 9) };
        Play(game, "Chain Reaction", "{2}{R}{R}");
        Assert.Equal(("3,3,3", "20:20"), (string.Join(",", ids.Select(x => Hurt(game, x))), Lives(game)));
    }

    [Fact]
    public void Thunder_of_Hooves_tramples_what_doesnt_fly_and_the_players()
    {
        var game = Start();
        var (beast, foe, bird) = (Mine(game, type: "Beast", toughness: 9), Foe(game, type: "Beast", toughness: 9), Foe(game, "Bird", toughness: 9, has: "Flying"));
        Play(game, "Thunder of Hooves", "{3}{R}");
        Assert.Equal((2, 2, 0, "18:18"), (Hurt(game, beast), Hurt(game, foe), Hurt(game, bird), Lives(game)));
    }

    [Fact]
    public void Feeding_Frenzy_weakens_by_all_Zombies()
    {
        var game = Start(new Do("Foe"));
        Mine(game, type: "Zombie");
        Foe(game, "Theirs", type: "Zombie");
        var foe = Foe(game, power: 5, toughness: 5);
        Play(game, "Feeding Frenzy", "{2}{B}");
        Assert.Equal("3/3", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Profane_Prayers_drains_for_every_Cleric()
    {
        var game = Start(new Do("P1"));
        Mine(game, type: "Cleric");
        Foe(game, type: "Cleric");
        Foe(game);
        Play(game, "Profane Prayers", "{2}{B}{B}");
        Assert.Equal("22:18", Lives(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rise_of_the_Dread_Marn_raises_a_Zombie_for_each_card_that_died(bool foretold)
    {
        var game = Start();
        var rise = Held(game, "Rise of the Dread Marn");
        Dies(game, Mine(game));
        if (foretold)
        {
            As(game, rise, "{2}", ForetellExile);
            Assert.False(For(game, rise, "{B}", Foretold));
            Turn(game, P1);
            Dies(game, Mine(game));
        }
        Dies(game, Foe(game));
        Dies(game, Put(game, Token(), P0));
        Dead(game, Bear);
        As(game, rise, foretold ? "{B}" : "{2}{B}", foretold ? Foretold : -1);
        Assert.Equal("2 2/2 Black Creature Berserker Zombie", Made(game));
    }

    [Fact]
    public void Flame_On_counts_spells_in_your_graveyard_and_rebounds()
    {
        var game = Start(new Do("Mine"));
        var it = Mine(game);
        Dead(game, "Opt");
        Dead(game, Thing("Rock", "{1}", "Artifact"));
        Dead(game, Thing("Golem", "{1}", "Artifact", "Creature"));
        Dead(game, "Forest");
        Dead(game, "Opt", P1);
        var flame = Play(game, "Flame On!", "{4}{R}");
        Assert.Equal((2, "4/4", true, Zone.Exile), (Counters(game, it), PT(game, it), Has(game, it, "Flying"), In(game, flame)));
        Turn(game, P1);
        Assert.False(Has(game, it, "Flying"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((4, true, Zone.Graveyard), (Counters(game, it), Has(game, it, "Flying"), In(game, flame)));
    }

    [Theory]
    [InlineData("Flurry of Wings", "{G}{W}{U}", "2 1/1 White Creature Bird Soldier", 16)]
    [InlineData("Galadhrim Ambush", "{3}{G}", "2 1/1 Green Creature Elf Warrior", 18)]
    [InlineData("Arachnogenesis", "{2}{G}", "2 1/2 Green Creature Spider", 20)]
    public void An_ambush_raises_one_for_each_attacker(string card, string mana, string made, int life)
    {
        var game = Start();
        Foe(game, "Home");
        var (bear, elf) = (Foe(game, "Bear"), Foe(game, "Elf", type: "Elf"));
        Turn(game, P1);
        Attack(game, bear, elf);
        Play(game, card, mana);
        Assert.Equal(made, Made(game));
        Assert.Equal((card == "Flurry of Wings", card == "Arachnogenesis"), (Tokens(game).All(x => Has(game, x.Id, "Flying")), Tokens(game).All(x => Has(game, x.Id, "Reach"))));
        Clash(game);
        Assert.Equal($"{life}:20", Lives(game));
        game.Emit(new CombatEnded());
        Play(game, card, mana);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Arachnogenesis_lets_the_Spiders_bite_and_counts_only_who_attacks_you()
    {
        var game = Start();
        var (one, two) = (Mine(game, "One"), Mine(game, "Two"));
        Attack(game, one, two);
        Play(game, "Arachnogenesis", "{2}{G}");
        Assert.Empty(Tokens(game));
        Turn(game, P1);
        var foe = Foe(game, toughness: 9);
        var spider = Mine(game, "Spider", 3, 9, "Spider");
        Attack(game, foe);
        Play(game, "Arachnogenesis", "{2}{G}");
        Block(game, (spider, foe));
        Clash(game);
        Assert.Equal((0, 3, 1), (Hurt(game, spider), Hurt(game, foe), Tokens(game).Count));
        Hit(game, foe, spider, 1);
        Assert.Equal(1, Hurt(game, spider));
    }

    [Fact]
    public void Strength_in_Numbers_counts_the_attackers()
    {
        var game = Start(new Do("Mine"));
        var (it, other) = (Mine(game), Mine(game, "Other"));
        Mine(game, "Home");
        Attack(game, it, other);
        Play(game, "Strength in Numbers", "{1}{G}");
        Assert.Equal(("4/4 2/2", true), (PTs(game, it, other), Has(game, it, "Trample")));
        game.Emit(new CombatEnded());
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Tears_of_Rage_lifts_your_attackers_and_loses_them_at_the_end_step()
    {
        var game = Start();
        var (one, two, home) = (Mine(game, "One"), Mine(game, "Two"), Mine(game, "Home"));
        var tears = Held(game, "Tears of Rage");
        Assert.False(Castable(game, tears, "{2}{R}{R}"));
        Attack(game, one, two);
        As(game, tears, "{2}{R}{R}");
        Assert.Equal("4/2 4/2 2/2", PTs(game, one, two, home));
        Block(game);
        Assert.False(Castable(game, Held(game, "Tears of Rage"), "{2}{R}{R}"));
        game.Emit(new CombatEnded());
        Combat(game, Step.End, []);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, one, two, home));
    }

    [Theory]
    [InlineData("Red One|Red Two|Green One|P1", 2)]
    [InlineData("Red Two|P1", 1)]
    [InlineData("P1", 0)]
    public void Scent_of_Cinder_burns_for_each_red_card_shown(string shown, int damage)
    {
        var game = Start(new Picks("P1;" + shown));
        foreach (var name in new[] { "Red One", "Red Two", "Green One" }) Held(game, Creature(name, cost: name[0] == 'R' ? "{R}" : "{G}"));
        Play(game, "Scent of Cinder", "{1}{R}");
        Assert.Equal(($"20:{20 - damage}", 3), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("Green One|Green Two|Red One", "4/4")]
    [InlineData("Green Two", "3/3")]
    [InlineData("None", "2/2")]
    public void Scent_of_Ivy_grows_for_each_green_card_shown(string shown, string size)
    {
        var game = Start(new Picks("Mine;" + shown));
        var (it, foe) = (Mine(game), Foe(game));
        foreach (var name in new[] { "Green One", "Green Two", "Red One" }) Held(game, Creature(name, cost: name[0] == 'R' ? "{R}" : "{G}"));
        Play(game, "Scent of Ivy", "{G}");
        Assert.Equal((size, "2/2", 3), (PT(game, it), PT(game, foe), Hand(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Overwrite_the_Multiverse_exiles_the_creatures_and_empowers_Jace_by_them()
    {
        var game = Start();
        var ids = new[] { Mine(game), Foe(game, "One"), Foe(game, "Two") };
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Play(game, "Overwrite the Multiverse", "{4}{B}{B}");
        var jace = Tokens(game).Single().Id;
        Assert.Equal(("Exile,Exile,Exile", Zone.Battlefield, "Blue Planeswalker Jace", 3), (Zones(game, ids), In(game, rock), Looks(game, jace), Counters(game, jace, "loyalty")));
        Foe(game);
        Play(game, "Overwrite the Multiverse", "{4}{B}{B}");
        Assert.Equal((1, 4), (Tokens(game).Count, Counters(game, jace, "loyalty")));
        Use(game, jace, "draw a card");
        Assert.Equal((1, 1), (Hand(game), Counters(game, jace, "loyalty")));
        Turn(game, P1);
        Turn(game, P0);
        var top = game.P0().Library[0];
        Use(game, jace, "surveil");
        Assert.Equal((Zone.Graveyard, 0), (In(game, top), Tokens(game).Count));
    }

    [Fact]
    public void The_Final_Days_makes_two_and_from_the_graveyard_one_for_each_creature_card()
    {
        var game = Start();
        Many(game, 3, Bear, zone: Zone.Graveyard);
        Dead(game, "Opt");
        Dead(game, Bear, P1);
        var days = Play(game, "The Final Days", "{2}{B}{B}");
        Assert.Equal(("2 2/2 Black Creature Horror", true), (Made(game), Tokens(game).All(x => x.Tapped)));
        As(game, days, "{4}{B}{B}", Flashback);
        Assert.Equal(("5 2/2 Black Creature Horror", true, Zone.Exile), (Made(game), Tokens(game).All(x => x.Tapped), In(game, days)));
    }

    [Fact]
    public void Formless_Genesis_makes_a_Shapeshifter_and_is_cast_again_for_a_land()
    {
        var game = Start(new Do("Forest|P1"));
        Many(game, 2, Named("Forest"), zone: Zone.Graveyard);
        Dead(game, "Forest", P1);
        Dead(game, Bear);
        var genesis = Play(game, "Formless Genesis", "{2}{G}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("2/2", true, true), (PT(game, token), HasAll(game, token, "Changeling", "Deathtouch"), Now(game, token).Colors.IsEmpty));
        Held(game, Bear);
        Assert.False(For(game, genesis, "{2}{G}", Retrace));
        var land = Held(game, "Forest");
        As(game, genesis, "{2}{G}", Retrace);
        Assert.Equal(("Graveyard,Graveyard", "3/3", "2/2"), (Zones(game, land, genesis), PT(game, Tokens(game).Single(x => x.Id != token).Id), PT(game, token)));
        Cast(game, "Profane Prayers");
        Assert.Equal("22:18", Lives(game));
    }

    [Fact]
    public void Formless_Genesis_is_itself_a_card_of_every_creature_type()
    {
        var game = Start(new Do("Formless Genesis"));
        var (genesis, other) = (Dead(game, "Formless Genesis"), Dead(game, "Opt"));
        Play(game, "Boggart Birth Rite", "{B}");
        Assert.Equal("Hand,Graveyard", Zones(game, genesis, other));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Experimental_Overload_makes_a_Weird_and_may_return_a_spell(bool yes)
    {
        var game = Start(new Do("Shock", yes: yes, few: !yes));
        var (shock, opt, bear) = (Dead(game, "Shock"), Dead(game, "Opt"), Dead(game, Bear));
        Dead(game, "Opt", P1);
        var spell = Play(game, "Experimental Overload", "{2}{U}{R}");
        Assert.Equal((Zone.Exile, "2/2", yes ? Zone.Hand : Zone.Graveyard, Zone.Graveyard, Zone.Graveyard), (In(game, spell), PT(game, Tokens(game).Single().Id), In(game, shock), In(game, opt), In(game, bear)));
        var weird = Now(game, Tokens(game).Single().Id);
        Assert.True(weird.Colors.SetEquals([Color.Blue, Color.Red]) && weird.Subtypes.SetEquals(["Weird"]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rise_of_the_Varmints_raises_one_for_each_creature_card(bool plotted)
    {
        var game = Start();
        Many(game, 2, Bear, zone: Zone.Graveyard);
        Dead(game, Bear, P1);
        Dead(game, "Opt");
        var rise = Held(game, "Rise of the Varmints");
        if (plotted)
        {
            As(game, rise, "{2}{G}", PlotExile);
            Assert.Equal((Zone.Exile, false), (In(game, rise), For(game, rise, "", Plotted)));
            Turn(game, P1);
            Assert.False(For(game, rise, "", Plotted));
            Turn(game, P0);
            As(game, rise, "", Plotted);
        }
        else As(game, rise, "{3}{G}");
        Assert.Equal(("2 2/1 Green Creature Varmint", Zone.Graveyard), (Made(game), In(game, rise)));
    }

    [Theory]
    [InlineData("Immolating Gyre", "{4}{R}{R}", 2)]
    [InlineData("Volcanic Torrent", "{4}{R}", 1)]
    public void It_burns_only_what_they_control(string card, string mana, int damage)
    {
        var game = Start();
        Dead(game, "Opt");
        Dead(game, "Shock");
        Dead(game, Bear);
        Dead(game, "Opt", P1);
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game, toughness: 9));
        var (home, walker) = (Put(game, Walker(9) with { Name = "Home" }, P0), Put(game, Walker(9), P1));
        Play(game, card, mana);
        Assert.Equal((0, damage, 9, 9 - damage, "20:20"), (Hurt(game, mine), Hurt(game, foe), Counters(game, home, "loyalty"), Counters(game, walker, "loyalty"), Lives(game)));
    }

    [Fact]
    public void Volcanic_Torrent_counts_itself_and_the_spell_it_cascades_into()
    {
        var game = Start();
        var foe = Foe(game, toughness: 9);
        Cast(game, "Opt");
        Cast(game, "Opt", P1);
        var (deep, find, same, land) = (Top(game, "Opt"), Top(game, Creature("Find", cost: "{3}{G}")), Top(game, Creature("Same", cost: "{4}{G}")), Top(game, "Forest"));
        Play(game, "Volcanic Torrent", "{4}{R}");
        Assert.Equal((3, "Library,Battlefield,Library,Library", deep), (Hurt(game, foe), Zones(game, deep, find, same, land), game.P0().Library[0]));
    }

    [Fact]
    public void Invade_the_City_amasses_a_Zombie_for_each_spell_in_the_graveyard()
    {
        var game = Start();
        Many(game, 2, Named("Opt"), zone: Zone.Graveyard);
        Dead(game, "Opt", P1);
        Dead(game, Bear);
        Play(game, "Invade the City", "{1}{U}{R}");
        Assert.Equal("1 2/2 Black Creature Army Zombie", Made(game));
        Play(game, "Invade the City", "{1}{U}{R}");
        Assert.Equal(("1 5/5 Black Creature Army Zombie", 5), (Made(game), Counters(game, Tokens(game).Single().Id)));
    }

    [Fact]
    public void Soulshriek_lifts_a_creature_that_is_sacrificed_at_the_end_step()
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Foe(game);
        Assert.False(Castable(game, Held(game, "Soulshriek"), "{B}"));
        var it = Mine(game);
        Many(game, 3, Bear, zone: Zone.Graveyard);
        Dead(game, Bear, P1);
        Dead(game, "Opt");
        Play(game, "Soulshriek", "{B}");
        Assert.Equal("5/2", PT(game, it));
        Combat(game, Step.End, []);
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, foe));
    }

    [Fact]
    public void Ghouls_Feast_counts_the_creature_cards_in_your_graveyard()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Many(game, 3, Bear, zone: Zone.Graveyard);
        Dead(game, Bear, P1);
        Dead(game, "Opt");
        Play(game, "Ghoul's Feast", "{1}{B}");
        Dead(game, Bear);
        Assert.Equal("5/2", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Fractal_Anomaly_counts_the_cards_drawn_this_turn()
    {
        var game = Start();
        game.Draw(P0, 2);
        Turn(game, P1);
        Turn(game, P0);
        game.Draw(P0, 3);
        game.Draw(P1, 1);
        Play(game, "Fractal Anomaly", "{U}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("3/3", 3, true), (PT(game, token), Counters(game, token), Now(game, token).Colors.SetEquals([Color.Blue, Color.Green])));
    }

    [Theory]
    [InlineData(false, "22:18")]
    [InlineData(true, "20:20")]
    public void Zenith_Flare_counts_cycling_cards(bool gone, string lives)
    {
        var game = Start(new Do(gone ? "Foe" : "P1"));
        var foe = Foe(game, toughness: 9);
        Many(game, 2, Named("Desert Cerodon"), zone: Zone.Graveyard);
        Dead(game, "Desert Cerodon", P1);
        Dead(game, Bear);
        As(game, "Zenith Flare", "{2}{R}{W}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Jaheiras_Respite_finds_a_basic_for_each_attacker_and_prevents_the_damage()
    {
        var game = Start(new Do("Cave|Forest"));
        var (one, two) = (Foe(game, "One"), Foe(game, "Two"));
        Foe(game, "Home");
        var cave = Top(game, Thing("Cave", "{0}", "Land"));
        Turn(game, P1);
        Attack(game, one, two);
        Play(game, "Jaheira's Respite", "{4}{G}");
        Clash(game);
        Assert.Equal((2, true, Zone.Library, "20:20"), (On(game, "Forest"), game.State.Battlefield.Where(x => x.Card.IsLand).All(x => x.Tapped), In(game, cave), Lives(game)));
        Hit(game, one, P0, 1, combat: false);
        Assert.Equal(19, Life(game));
    }

    [Theory]
    [InlineData("Cleric|Rogue Warrior|Rogue", 17, 4)]
    [InlineData("Bear", 20, 4)]
    [InlineData("Cleric", 20, 0)]
    public void Synchronized_Spellcraft_hits_the_controller_for_your_party(string party, int life, int damage)
    {
        var game = Start(new Do("Foe"));
        foreach (var member in party.Split('|')) Put(game, Creature("Mine") with { Subtypes = [.. member.Split(' ')] }, P0);
        Foe(game, "Theirs", type: "Wizard");
        var foe = Foe(game, toughness: 9);
        As(game, "Synchronized Spellcraft", "{4}{R}", settle: false);
        if (damage == 0) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((damage, $"20:{life}"), (Hurt(game, foe), Lives(game)));
    }

    [Fact]
    public void Allied_Assault_lifts_up_to_two_by_your_party()
    {
        var game = Start(new Do("Mine|Foe"));
        var (it, foe, other) = (Mine(game, type: "Cleric"), Foe(game), Foe(game, "Other", type: "Rogue"));
        Mine(game, "Second", type: "Cleric");
        Mine(game, "Wizard", type: "Wizard");
        Play(game, "Allied Assault", "{2}{W}");
        Assert.Equal("4/4 4/4 2/2", PTs(game, it, foe, other));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, it, foe));
    }

    [Theory]
    [InlineData(2, 1, "3:0", "17:20")]
    [InlineData(0, 0, "0:0", "20:20")]
    public void Parting_Thoughts_draws_for_every_counter_of_any_kind(int plus, int charge, string hands, string lives)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        if (plus > 0) Count(game, foe, "+1/+1", plus);
        if (charge > 0) Count(game, foe, "charge", charge);
        Play(game, "Parting Thoughts", "{2}{B}");
        Assert.Equal((Zone.Graveyard, hands, lives), (In(game, foe), Hands(game), Lives(game)));
    }

    [Fact]
    public void Spoils_of_Blood_counts_every_creature_that_died_tokens_too()
    {
        var game = Start();
        Dies(game, Mine(game));
        Turn(game, P1);
        Dies(game, Mine(game));
        Dies(game, Put(game, Token(), P1));
        Dead(game, Bear);
        var spoils = As(game, "Spoils of Blood", "{B}", settle: false);
        game.MoveToZone(Foe(game), Zone.Graveyard);
        Settle(game);
        Assert.Equal(("1 3/3 Black Creature Horror", Zone.Graveyard), (Made(game), In(game, spoils)));
    }

    [Theory]
    [InlineData("P1", "0:3", "20:17")]
    [InlineData("P0", "1:0", "19:20")]
    public void Eldritch_Pact_counts_the_targets_own_graveyard(string target, string hands, string lives)
    {
        var game = Start(new Do(target));
        Dead(game, Bear);
        Many(game, 3, Bear, P1, Zone.Graveyard);
        Play(game, "Eldritch Pact", "{6}{B}");
        Assert.Equal((hands, lives), (Hands(game), Lives(game)));
    }

    [Fact]
    public void Become_the_Avalanche_draws_for_the_strong_and_then_counts_the_hand()
    {
        var game = Start();
        var (four, five, small, foe) = (Mine(game, "Four", 4, 4), Mine(game, "Five", 5, 5), Mine(game), Foe(game, power: 4));
        Held(game, Bear);
        Play(game, "Become the Avalanche", "{4}{G}{G}");
        Assert.Equal((3, "7/7 8/8 5/5 4/2"), (Hand(game), PTs(game, four, five, small, foe)));
        game.Draw(P0, 1);
        Assert.Equal("5/5", PT(game, small));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, four));
    }

    [Fact]
    public void Inner_Calm_Outer_Strength_counts_your_hand()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Many(game, 3, Bear, zone: Zone.Hand);
        Many(game, 4, Bear, P1, Zone.Hand);
        Play(game, "Inner Calm, Outer Strength", "{2}{G}");
        Assert.Equal("5/5", PT(game, foe));
        game.Draw(P0, 1);
        Assert.Equal("5/5", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Body_of_Research_is_as_big_as_your_library()
    {
        var game = Start();
        game.Draw(P0, 3);
        Play(game, "Body of Research", "{G}{G}{G}{U}{U}{U}");
        var token = Tokens(game).Single();
        Assert.Equal((37, "37/37"), (Counters(game, token.Id), PT(game, token.Id)));
    }

    [Fact]
    public void Germinate_Recruits_makes_a_Cadet_for_each_life_gained()
    {
        var game = Start();
        Gain(game, P0, 2);
        Turn(game, P1);
        Gain(game, P0, 1);
        Gain(game, P0, -3);
        Gain(game, P0, 2);
        Gain(game, P1, 4);
        Play(game, "Germinate Recruits", "{2}{W}");
        Assert.Equal(("3 2/2 Colorless Creature Soldier Wizard", 3), (Made(game), On(game, "Cadet")));
    }

    [Fact]
    public void Essence_Pulse_counts_the_life_it_gains()
    {
        var game = Start();
        var (mine, foe, weak) = (Mine(game, power: 7, toughness: 7), Foe(game, power: 6, toughness: 6), Foe(game, "Weak", 5, 5));
        Gain(game, P0, -3);
        Gain(game, P0, 3);
        Gain(game, P1, 3);
        Play(game, "Essence Pulse", "{3}{B}");
        Assert.Equal((22, "2/2 1/1", Zone.Graveyard), (Life(game), PTs(game, mine, foe), In(game, weak)));
        Turn(game, P1);
        Assert.Equal("7/7", PT(game, mine));
    }

    [Fact]
    public void Fortifying_Draught_counts_the_life_it_gains()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Gain(game, P0, 3);
        Gain(game, P0, -2);
        Play(game, "Fortifying Draught", "{G}");
        Assert.Equal((23, "7/7"), (Life(game), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("{B}", "{1}{B}{B}")]
    [InlineData("{1}{B}{B/R}", "{B}{B}")]
    [InlineData("{B}{B}{B}{B}", "{B}{B}")]
    [InlineData("{2}{R}", "{2}{B}{B}")]
    public void Drag_to_the_Underworld_costs_less_for_the_devotion_to_black(string has, string mana)
    {
        var game = Start(new Do("Foe"));
        Mine(game, cost: has);
        var foe = Foe(game, cost: "{B}{B}");
        Play(game, "Drag to the Underworld", mana);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Sanguimancy_draws_and_costs_a_life_for_each_black_in_costs()
    {
        var game = Start();
        Mine(game, cost: "{1}{B}{B}");
        Put(game, Thing("Aura", "{B/G}", "Enchantment"), P0);
        Foe(game, cost: "{B}{B}");
        Play(game, "Sanguimancy", "{4}{B}");
        Assert.Equal(("3:0", "17:20"), (Hands(game), Lives(game)));
    }

    [Theory]
    [InlineData("{2}", Zone.Graveyard)]
    [InlineData("{3}", Zone.Battlefield)]
    public void Thassas_Rebuff_asks_for_the_devotion_to_blue(string left, Zone zone)
    {
        var game = Start();
        Mine(game, cost: "{1}{U}{U}");
        Put(game, Thing("Aura", "{U}", "Enchantment"), P0);
        Turn(game, P1);
        var spell = As(game, Held(game, Creature("Spell"), P1), "{1}{G}", by: P1, settle: false);
        As(game, "Thassa's Rebuff", "{1}{U}", settle: false);
        Pool(game, left, P1);
        Settle(game);
        Assert.Equal((zone, zone == Zone.Battlefield ? 0 : 2), (In(game, spell), game.P1().Pool.Total));
    }

    [Fact]
    public void Celebrate_the_Harvest_finds_a_basic_for_each_different_power()
    {
        var game = Start(new Do("Cave|Forest"));
        Mine(game, "One", 1);
        Mine(game, "Two", 2);
        Mine(game, "Two Again", 2);
        Foe(game, power: 7);
        var cave = Top(game, Thing("Cave", "{0}", "Land"));
        Play(game, "Celebrate the Harvest", "{3}{G}");
        Assert.Equal((2, Zone.Library, true), (On(game, "Forest"), In(game, cave), game.State.Battlefield.Where(x => x.Card.IsLand).All(x => x.Tapped)));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}{G}{G}", 5)]
    [InlineData("{R}{G}{G}{G}{G}{G}", 2)]
    [InlineData("{5}{G}", 1)]
    public void Snarl_Song_counts_the_colors_spent(string mana, int colors)
    {
        var game = Start();
        As(game, Held(game, "Snarl Song"), mana, less: false);
        Assert.Equal((2, true, 20 + colors), (Tokens(game).Count, Tokens(game).All(x => PT(game, x.Id) == $"{colors}/{colors}" && Counters(game, x.Id) == colors && Now(game, x.Id).Subtypes.Contains("Fractal")), Life(game)));
    }

    [Fact]
    public void Deluge_of_Doom_counts_the_card_types_in_your_graveyard()
    {
        var game = Start();
        Dead(game, "Opt");
        Dead(game, "Shock");
        Dead(game, Thing("Golem", "{1}", "Artifact", "Creature"));
        Dead(game, "Forest", P1);
        var (mine, foe, weak) = (Mine(game, power: 5, toughness: 5), Foe(game, power: 4, toughness: 4), Foe(game, "Weak", 3, 3));
        Play(game, "Deluge of Doom", "{2}{B}");
        Assert.Equal(("2/2 1/1", Zone.Graveyard), (PTs(game, mine, foe), In(game, weak)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, mine));
    }

    [Fact]
    public void Accelerated_Mutation_grows_by_your_dearest_permanent()
    {
        var game = Start(new Do("Foe"));
        Mine(game);
        Put(game, Thing("Aura", "{3}{W}", "Enchantment"), P0);
        var foe = Foe(game, cost: "{8}");
        Play(game, "Accelerated Mutation", "{3}{G}{G}");
        Assert.Equal("6/6", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Fake_Your_Own_Death_gives_the_Treasure_to_whoever_controlled_the_creature()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Fake Your Own Death", "{1}{B}");
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, 0, 1), (In(game, foe), Tokens(game).Count, On(game, "Treasure", P1)));
    }

    [Fact]
    public void Dead_Before_Sunrise_deals_the_power_of_an_outlaw_that_has_left()
    {
        var game = Start(new Do("Foe"));
        var (rogue, foe) = (Mine(game, type: "Rogue"), Foe(game, toughness: 9));
        Count(game, rogue, "+1/+1", 1);
        Play(game, "Dead Before Sunrise", "{3}{R}");
        Pay(game, rogue, "{T}", settle: false);
        game.MoveToZone(rogue, Zone.Hand);
        Settle(game);
        Assert.Equal(4, Hurt(game, foe));
    }

    [Fact]
    public void Setessan_Tactics_has_no_target_it_isnt_paid_for()
    {
        var game = Start(new Do("One|Two"));
        As(game, "Setessan Tactics", "{1}{G}");
        var (one, two) = (Mine(game, "One"), Mine(game, "Two"));
        As(game, "Setessan Tactics", "{1}{G}");
        Assert.Equal("3/3 2/2", PTs(game, one, two));
    }

    [Theory]
    [InlineData(1, "2/2")]
    [InlineData(2, "3/2")]
    public void Overwhelming_Victory_counts_what_is_marked_already(int damage, string size)
    {
        var game = Start(new Do("Foe"));
        var (it, foe) = (Mine(game), Foe(game, toughness: 6));
        Hit(game, it, foe, damage);
        Play(game, "Overwhelming Victory", "{4}{R}");
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData("Ureni, the Song Unending", "Land")]
    [InlineData("Quirion Beastcaller", null)]
    [InlineData("Lukka, Bound to Ruin", "Big")]
    [InlineData("Magmatic Core", "Core")]
    [InlineData("Ravenous Gigantotherium", "It")]
    [InlineData("Yannik, Scavenging Sentinel", null)]
    public void A_division_stands_as_it_was_put_on_the_stack(string card, string lost)
    {
        var mine = card is "Quirion Beastcaller" or "Yannik, Scavenging Sentinel";
        var game = Start(new Picks(card == "Yannik, Scavenging Sentinel" ? "P0;Big;One|Two" : "One|Two", null, 1, 2));
        var (one, two, three) = (mine ? Mine(game, "One") : Foe(game, "One", toughness: 9), mine ? Mine(game, "Two") : Foe(game, "Two", toughness: 9), mine ? Mine(game, "Three") : Foe(game, "Three", toughness: 9));
        var lands = Lands(game, 3);
        var big = card.StartsWith("Ravenous") ? default : Mine(game, "Big", 3, 1);
        var it = Put(game, card);
        if (card == "Quirion Beastcaller")
        {
            game.Emit(new CountersChanged(it, "+1/+1", 3));
            game.MoveToZone(it, Zone.Graveyard);
        }
        if (card == "Magmatic Core") game.Emit(new CountersChanged(it, "age", 3));
        if (card == "Lukka, Bound to Ruin") game.Take(Abilities(game, it).First(x => x.Text.Contains("divided") || x.Text.Contains("4")), P0);
        else if (card == "Magmatic Core") game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        if (lost == "Land") game.MoveToZone(lands[0], Zone.Graveyard);
        if (lost == "Big") game.MoveToZone(big, Zone.Graveyard);
        if (lost == "Core") game.Emit(new CountersChanged(it, "age", 1));
        if (lost == "It") game.Emit(new CountersChanged(it, "+1/+1", 1));
        Settle(game);
        Assert.Equal((1, 2, 0), mine ? (Counters(game, one), Counters(game, two), Counters(game, three)) : (Hurt(game, one), Hurt(game, two), Hurt(game, three)));
    }
}
