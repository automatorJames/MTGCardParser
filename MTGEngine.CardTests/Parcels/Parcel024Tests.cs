namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 024: abilities and spells under an ability word, that ask for a state of the game or do more in it.</summary>
public sealed class Parcel024Tests : CardPlay
{
    const int Warp = -12;

    const string Plenty = "{9}{W}{W}{U}{U}{B}{B}{R}{R}{G}{G}";

    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Rite => Thing("Rite", "{1}", "Sorcery");

    static CardDefinition Walker => Thing("Walker", "{3}", "Planeswalker");

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Buried(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static void Graves(Game game, int count, PlayerId? of = null, CardDefinition card = null)
    {
        for (var i = 0; i < count; i++)
            Buried(game, card ?? Relic, of);
    }

    static ObjectId[] Some(Game game, int count, CardDefinition card, PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, of ?? P0))];

    /// <summary>Lands that pay for nothing.</summary>
    static ObjectId[] Lands(Game game, string names, PlayerId? of = null)
    {
        ObjectId[] lands = [.. names.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => Put(game, x, of))];
        foreach (var land in lands)
            game.Emit(new Tapped(land));
        return lands;
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Damages(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => Damage(game, x)));

    static (int Mine, int Theirs) Lives(Game game) => (Life(game), Life(game, P1));

    static PlayerId Controller(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>What each token of a player is, "2/2 Black Creature Zombie", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Scried(Game game, bool surveil = false) => game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count);

    /// <summary>A player's next turn, from its untap step on.</summary>
    static void Turn(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        Begin(game, step, player);
    }

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants = "", PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false)
    {
        var agent = new Do(wants, no, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    /// <summary>An ability for what it costs once; never again, this turn or later.</summary>
    static void Once(Game game, ObjectId it, string mana, string text = "")
    {
        Pay(game, it, mana, text);
        Assert.False(Offered(game, it, Plenty, text));
        Turn(game, P1);
        Assert.False(Offered(game, it, Plenty, text));
        Turn(game, P0);
        Assert.False(Offered(game, it, Plenty, text));
    }

    /// <summary>A power-up ability, in the turn its creature entered for less and in a later one in full, and only once.</summary>
    static void PowerUp(Game game, ObjectId it, bool later, string less, string full)
    {
        if (later)
        {
            Turn(game, P1);
            Turn(game, P0);
        }
        Pay(game, it, later ? full : less, "power-up");
        Assert.False(Offered(game, it, Plenty, "power-up"));
    }

    /// <summary>Casts a card from the hand with just this mana in the pool.</summary>
    static ObjectId Spend(Game game, string name, string mana, bool settle = true)
    {
        var card = Held(game, Named(name));
        Assert.True(Castable(game, card, mana), "not castable");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    /// <summary>Whether a player may play a card now, wherever it is, with just this mana.</summary>
    static bool Playable(Game game, ObjectId card, string mana = "{1}", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    // ---- Creatures with an ability to pay for, under a condition or only once --------------------------------

    [Fact]
    public void Infected_Vermin_bites_everyone_harder_at_threshold()
    {
        var game = Start();
        var it = Play(game, "Infected Vermin", "{2}{B}");
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game, toughness: 9));
        Count(game, it, "+1/+1", 1);
        Graves(game, 6);
        Graves(game, 7, P1);
        Pay(game, it, "{2}{B}", "1 damage");
        Assert.Equal(("1,1,1", (19, 19)), (Damages(game, it, mine, foe), Lives(game)));
        Assert.False(Offered(game, it, Plenty, "3 damage"));
        Graves(game, 1);
        Pay(game, it, "{3}{B}", "3 damage");
        Assert.Equal(("4,4", (16, 16), Zone.Graveyard), (Damages(game, mine, foe), Lives(game), In(game, it)));
    }

    [Fact]
    public void Shaman_of_the_Great_Hunt_grows_whoever_hits_a_player()
    {
        var game = Start();
        var it = Cast(game, "Shaman of the Great Hunt");
        var (mine, blocked, foe) = (Mine(game), Mine(game, "Blocked"), Foe(game));
        Assert.True(Has(game, it, "Haste"));
        Fight(game, [it, mine, blocked], (foe, blocked));
        Assert.Equal((14, 1, 1, 0), (Life(game, P1), Counters(game, it), Counters(game, mine), Counters(game, blocked)));
        Hit(game, mine, P1, 1, combat: false);
        Turn(game, P1);
        Fight(game, [Foe(game, "Other")]);
        Assert.Equal((18, 1), (Life(game), Counters(game, mine)));
    }

    [Fact]
    public void Shaman_of_the_Great_Hunt_draws_for_each_strong_creature()
    {
        var game = Start();
        var it = Play(game, "Shaman of the Great Hunt", "{3}{R}");
        Mine(game, power: 3);
        Mine(game, "Strong", 5);
        Foe(game, power: 4);
        Pay(game, it, "{2}{G}{U}");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Brawn_grows_by_the_cards_in_hand(bool later)
    {
        var game = Start();
        var it = Play(game, "Brawn, Amadeus Cho", "{1}{U}");
        Assert.Equal(1, Hand(game));
        Held(game, Relic);
        Held(game, Relic);
        Held(game, Relic, P1);
        PowerUp(game, it, later, "{3}", "{4}{U}");
        Assert.Equal((3, "4/4"), (Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Abomination_fights_and_costs_less_by_a_hybrid_symbol(bool later)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Abomination, Terrifying Titan", "{3}{R}");
        var foe = Foe(game, toughness: 9);
        PowerUp(game, it, later, "{2}{G}", "{5}{R}{G}");
        Assert.Equal(("5/5", 5, 2), (PT(game, it), Damage(game, foe), Damage(game, it)));
    }

    [Fact]
    public void Lurking_Arynx_draws_a_blocker_to_itself()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Lurking Arynx", "{4}{G}");
        var mine = Mine(game, power: 4);
        var (foe, other) = (Foe(game, power: 9), Foe(game, "Other", 9));
        Assert.False(Offered(game, it, Plenty));
        Mine(game, "Little", 1);
        Pay(game, it, "{2}{G}");
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it, mine]);
        Assert.Equal((it, (ObjectId?)null), (game.State.Object(foe).Blocking, game.State.Object(other).Blocking));
    }

    [Fact]
    public void Crater_Elemental_has_base_power_8_for_a_turn()
    {
        var game = Start();
        var it = Play(game, "Crater Elemental", "{2}{R}");
        Count(game, it, "+1/+1", 1);
        Mine(game, power: 6);
        Assert.False(Offered(game, it, Plenty, "formidable"));
        Mine(game, "Little", 1);
        Pay(game, it, "{2}{R}", "formidable");
        Assert.Equal("9/7", PT(game, it));
        Next(game, P1);
        Assert.Equal("1/7", PT(game, it));
    }

    [Fact]
    public void Crater_Elemental_bursts_on_a_creature()
    {
        var game = Start(new Do("P1|Foe"));
        var it = Play(game, "Crater Elemental", "{2}{R}");
        var foe = Foe(game, toughness: 6);
        Pay(game, it, "{R}{T}", "sacrifice");
        Assert.Equal((Zone.Graveyard, 4, 20), (In(game, it), Damage(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData("", "2/2")]
    [InlineData("Forest Forest Swamp", "4/4")]
    [InlineData("Forest Plains Island Swamp Mountain", "7/7")]
    public void Sunbathing_Rootwalla_grows_by_its_domain_once_a_turn(string lands, string becomes)
    {
        var game = Start();
        var it = Play(game, "Sunbathing Rootwalla", "{1}{G}");
        Lands(game, lands);
        Lands(game, "Mountain", P1);
        Pay(game, it, "{3}{G}");
        Assert.Equal((becomes, false), (PT(game, it), Offered(game, it, Plenty)));
        Lands(game, "Plains");
        Assert.Equal(becomes, PT(game, it));
        Turn(game, P1);
        Assert.Equal(("2/2", true), (PT(game, it), Offered(game, it, "{3}{G}")));
    }

    [Fact]
    public void Mai_gets_a_double_strike_counter_once()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Mai, Jaded Edge", "{1}{R}");
        Cast(game, Bear);
        Assert.Equal("1/3", PT(game, it));
        Cast(game, "Shock");
        Assert.Equal(("2/4", false), (PT(game, it), Has(game, it, "DoubleStrike")));
        Once(game, it, "{3}");
        Assert.Equal(("1/3", true), (PT(game, it), Has(game, it, "DoubleStrike")));
        Fight(game, [it]);
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(true, "Battlefield")]
    [InlineData(false, "Graveyard")]
    public void Dragon_Scarred_Bear_regenerates_among_total_power_8(bool used, string where)
    {
        var game = Start();
        var it = Play(game, "Dragon-Scarred Bear", "{2}{G}");
        Mine(game, power: 5);
        var weak = Mine(game, "Weak", -1);
        Foe(game, power: 9);
        Assert.False(Offered(game, it, Plenty));
        game.MoveToZone(weak, Zone.Hand);
        if (used)
            Pay(game, it, "{1}{G}");
        game.Destroy(it);
        Settle(game);
        Assert.Equal((where, used), (In(game, it).ToString(), In(game, it) == Zone.Battlefield && Tapped(game, it)));
    }

    [Fact]
    public void Nantuko_Monastery_is_a_monk_at_threshold()
    {
        var game = Start();
        var it = PlayLand(game, "Nantuko Monastery");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Tapped(it));
        Graves(game, 6);
        Assert.False(Offered(game, it, Plenty));
        Graves(game, 1);
        Pay(game, it, "{G}{W}");
        Assert.Equal(("4/4 White Green Creature Land Insect Monk", true), (Looks(game, it), Has(game, it, "FirstStrike")));
        Next(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Unliving_Legionnaire_takes_a_creature_back(bool later, bool buried)
    {
        var game = Start(new Do("Relic|Theirs|Lost"));
        var it = Play(game, "Unliving Legionnaire", "{3}{B}");
        Graves(game, 1);
        Buried(game, Creature("Theirs"), P1);
        var lost = Put(game, Creature("Lost"), P0, buried ? Zone.Graveyard : Zone.Exile);
        PowerUp(game, it, later, "{2}{B}", "{5}{B}{B}");
        Assert.Equal((buried ? Zone.Hand : Zone.Exile, buried ? 1 : 0, "5/4", true), (In(game, lost), Hand(game), PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Fleshless_Gladiator_rises_while_the_opponent_is_corrupted()
    {
        var game = Start();
        var it = Play(game, "Fleshless Gladiator", "{1}{B}");
        game.Emit(new PoisonChanged(P1, 3));
        Assert.False(Offered(game, it, Plenty));
        Dies(game, it);
        game.Emit(new PoisonChanged(P1, -1));
        game.Emit(new PoisonChanged(P0, 3));
        Assert.False(Offered(game, it, Plenty));
        game.Emit(new PoisonChanged(P1, 1));
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Battlefield, true, (19, 20)), (In(game, it), Tapped(game, it), Lives(game)));
    }

    [Fact]
    public void Liliana_mills_two_for_each_other_creature_or_planeswalker()
    {
        var game = Start();
        var it = Play(game, "Liliana the Repentant", "{1}{B}");
        Put(game, Relic, P0);
        Foe(game);
        Settle(game);
        Assert.Empty(game.State.Player(P0).Graveyard);
        Mine(game);
        Settle(game);
        Assert.Equal(2, game.State.Player(P0).Graveyard.Count);
        var walker = Put(game, Walker, P0);
        Count(game, walker, "loyalty", 3);
        Assert.Equal(4, game.State.Player(P0).Graveyard.Count);
    }

    [Theory]
    [InlineData("Lost")]
    [InlineData("Walker")]
    public void Liliana_returns_a_creature_or_planeswalker_once(string what)
    {
        var game = Start(new Do("Relic|Theirs|" + what));
        var it = Play(game, "Liliana the Repentant", "{1}{B}");
        Assert.False(Offered(game, it, Plenty));
        Buried(game, Relic);
        Buried(game, Creature("Theirs"), P1);
        var (lost, walker) = (Buried(game, Creature("Lost")), Buried(game, Named("Liliana of the Veil") with { Name = "Walker" }));
        OnlyAsASorcery(game, it, "{5}{B}");
        Once(game, it, "{5}{B}");
        Assert.Equal((what == "Lost", what == "Walker", 1), (In(game, lost) == Zone.Battlefield, In(game, walker) == Zone.Battlefield, Counters(game, it)));
    }

    [Fact]
    public void Camera_Launcher_launches_a_Thopter_once()
    {
        var game = Start();
        var it = Play(game, "Camera Launcher", "{3}");
        Once(game, it, "{3}");
        Assert.Equal(("3/3", "1/1 Colorless Artifact Creature Thopter", true), (PT(game, it), Made(game), Has(game, Tokens(game).Single().Id, "Flying")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pet_Avengers_are_joined_by_a_vigilant_Hero(bool later)
    {
        var game = Start();
        var it = Play(game, "Pet Avengers", "{3}{G}");
        PowerUp(game, it, later, "{3}", "{6}{G}");
        Assert.Equal(("5/5", true, "3/2 White Creature Hero", true), (PT(game, it), Has(game, it, "Reach"), Made(game), Has(game, Tokens(game).Single().Id, "Vigilance")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ultron_Drone_builds_another(bool later)
    {
        var game = Start();
        var it = Play(game, "Ultron Drone", "{3}");
        PowerUp(game, it, later, "{3}", "{6}");
        Assert.Equal(("4/5", "2/2 Colorless Artifact Creature Robot Villain"), (PT(game, it), Made(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Namora_calls_two_Merfolk(bool later)
    {
        var game = Start();
        var it = Play(game, "Namora, the Sea Queen", "{2}{U}");
        PowerUp(game, it, later, "{3}", "{5}{U}");
        Assert.Equal(("3/4", true, "1/1 Blue Creature Merfolk; 1/1 Blue Creature Merfolk"), (PT(game, it), Has(game, it, "Flying"), Made(game)));
    }

    [Fact]
    public void Boommobile_enters_with_mana_for_abilities_alone()
    {
        var game = Start(new Do("P1|Foe", says: "red"));
        var it = Play(game, "Boommobile", "{2}{R}{R}");
        var shock = Held(game, Named("Shock"));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == shock);
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("exhaust", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((19, 1), (Life(game, P1), Counters(game, it)));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == shock);
        Assert.False(Offered(game, it, Plenty, "exhaust"));
    }

    [Theory]
    [InlineData("P1", 17, 0)]
    [InlineData("Foe", 20, 3)]
    public void Boommobile_shoots_X_and_is_crewed(string at, int life, int damage)
    {
        var game = Start(new Do(at, number: 3));
        var it = Enter(game, "Boommobile");
        var foe = Foe(game, toughness: 5);
        Assert.False(Offered(game, it, "{1}{R}", "exhaust"));
        Pay(game, it, "{5}{R}", "exhaust", x: true);
        Assert.Equal((life, damage, 1, "Red Artifact Vehicle"), (Life(game, P1), Damage(game, foe), Counters(game, it), Looks(game, it)));
        Assert.False(Offered(game, it, "", "crew"));
        var mine = Mine(game);
        Pay(game, it, "", "crew");
        Assert.Equal((true, "6/6 Red Artifact Creature Vehicle"), (Tapped(game, mine), Looks(game, it)));
    }

    [Theory]
    [InlineData(Step.Main1, true)]
    [InlineData(Step.End, false)]
    public void Argent_Sphinx_leaves_until_the_next_end_step(Step when, bool thisTurn)
    {
        var game = Start();
        var it = Play(game, "Argent Sphinx", "{2}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        var relics = Some(game, 2, Relic);
        Some(game, 1, Relic, P1);
        Assert.False(Offered(game, it, Plenty));
        Some(game, 1, Relic);
        Begin(game, when);
        Pay(game, it, "{U}");
        Assert.Equal(Zone.Exile, In(game, it));
        foreach (var relic in relics)
            Dies(game, relic);
        if (thisTurn)
            Begin(game, Step.End);
        else
        {
            Next(game, P1);
            Assert.Equal(Zone.Exile, In(game, it));
            Begin(game, Step.End, P1);
        }
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Argent_Sphinx_returns_under_the_control_of_who_exiled_it()
    {
        var game = Start();
        var it = Put(game, "Argent Sphinx", P1);
        game.Emit(new ControlChanged(it, P0));
        Some(game, 3, Relic);
        Pay(game, it, "{U}");
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P0), (In(game, it), Controller(game, it)));
    }

    [Theory]
    [InlineData("Foe;Other", "Graveyard", "Graveyard")]
    [InlineData("Foe;Foe", "Graveyard", "Battlefield")]
    public void Jeong_Jeong_copies_the_next_Lesson_of_the_turn(string aims, string foeAt, string otherAt)
    {
        var aim = aims.Split(';');
        var game = Start(new InTurn(aim));
        var it = Play(game, "Jeong Jeong, the Deserter", "{2}{R}");
        var (foe, other, third) = (Put(game, Relic with { Name = "Foe" }, P1), Put(game, Relic with { Name = "Other" }, P1), Put(game, Relic with { Name = "Third" }, P1));
        Pay(game, it, "{3}");
        Assert.Equal((1, false), (Counters(game, it), Offered(game, it, Plenty)));
        Cast(game, "Divination");
        Assert.Equal(2, Hand(game));
        Cast(game, "Containment Breach");
        Assert.Equal((foeAt, otherAt), (In(game, foe).ToString(), In(game, other).ToString()));
        Wants(game, "Third");
        var before = Tokens(game).Count;
        Cast(game, "Containment Breach");
        Assert.Equal((Zone.Graveyard, 1), (In(game, third), Tokens(game).Count - before));
    }

    [Fact]
    public void Jeong_Jeong_copies_no_Lesson_of_a_later_turn_and_bends_fire()
    {
        var game = Start();
        var it = Play(game, "Jeong Jeong, the Deserter", "{2}{R}");
        Pay(game, it, "{3}");
        Combat(game, Step.BeginCombat, [it]);
        Pool(game, "");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((1, 1), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
        Combat(game, Step.DeclareBlockers, [it]);
        Assert.Equal(1, game.P0().Pool.Total);
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Turn(game, P0);
        Some(game, 2, Relic, P1);
        Cast(game, "Containment Breach");
        Assert.Equal(1, On(game, "Relic", P1));
    }

    /// <summary>Takes what it's told in turn, one answer for each choice of targets, the last for all that follow.</summary>
    sealed class InTurn(params string[] wants) : IDecisionMaker
    {
        int _asked;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(wants[decision is ChooseTargets ? Math.Min(_asked++, wants.Length - 1) : 0]).Decide(state, decision);
    }

    [Theory]
    [InlineData(false, "Relic")]
    [InlineData(true, "Idol")]
    [InlineData(false, "")]
    public void She_Hulk_Jade_Defender_smashes_up_to_one_thing(bool later, string what)
    {
        var game = Start(new Do("Foe|" + what, few: what == ""));
        var it = Play(game, "She-Hulk, Jade Defender", "{3}{G}");
        var (foe, relic, idol) = (Foe(game), Put(game, Relic, P1), Put(game, Idol, P1));
        PowerUp(game, it, later, "{1}{G}", "{4}{G}{G}");
        Assert.Equal((true, what != "Relic", what != "Idol"), (In(game, foe) == Zone.Battlefield, In(game, relic) == Zone.Battlefield, In(game, idol) == Zone.Battlefield));
        Assert.Equal(("5/5", true, true), (PT(game, it), Has(game, it, "Reach"), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ninja_of_the_Hand_makes_the_opponent_discard(bool later)
    {
        var game = Start();
        var it = Play(game, "Ninja of the Hand", "{2}{B}");
        Held(game, Relic);
        Held(game, Relic, P1);
        Held(game, Relic, P1);
        PowerUp(game, it, later, "{2}", "{4}{B}");
        Assert.Equal((1, 1, "3/3", true), (Hand(game), Hand(game, P1), PT(game, it), Has(game, it, "Deathtouch")));
    }

    [Fact]
    public void Keen_Buccaneer_loots_once()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Keen Buccaneer", "{2}{U}");
        var relic = Held(game, Relic);
        var top = Top(game, "Shock");
        Once(game, it, "{1}{U}");
        Assert.Equal((Zone.Graveyard, Zone.Hand, 1, "3/4", true), (In(game, relic), In(game, top), Hand(game), PT(game, it), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("Relic", 3, 2)]
    [InlineData("Relic", 1, 1)]
    [InlineData("None", 3, 0)]
    public void Greasewrench_Goblin_swaps_up_to_two_cards_once(string drops, int held, int swapped)
    {
        var game = Start(new Do(drops, few: drops == "None"));
        var it = Play(game, "Greasewrench Goblin", "{R}");
        for (var i = 0; i < held; i++)
            Held(game, Relic);
        var library = Library(game);
        Once(game, it, "{2}{R}");
        Assert.Equal((swapped, library - swapped, held, "3/2"), (game.State.Player(P0).Graveyard.Count, Library(game), Hand(game), PT(game, it)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void She_Hulk_Attorney_at_Law_doubles_every_counter_of_yours(bool later)
    {
        var game = Start();
        var it = Play(game, "She-Hulk, Attorney-at-Law", "{2}{W}");
        var (mine, bare, foe) = (Mine(game), Mine(game, "Bare"), Foe(game));
        Count(game, mine, "+1/+1", 3);
        Count(game, mine, "charge", 1);
        Count(game, foe, "+1/+1", 2);
        PowerUp(game, it, later, "{4}", "{6}{W}");
        Assert.Equal((2, 6, 1, 0, 2, true), (Counters(game, it), Counters(game, mine), Counters(game, mine, "charge"), Counters(game, bare), Counters(game, foe), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Immortus_begins_the_game_anew_for_both(bool later)
    {
        var game = Start();
        var it = Play(game, "Immortus, Master of Eternity", "{2}{U}{U}");
        Held(game, Relic);
        Graves(game, 3);
        Held(game, Relic, P1);
        Graves(game, 2, P1);
        var (library, theirs) = (Library(game), Library(game, P1));
        PowerUp(game, it, later, "{3}", "{5}{U}{U}");
        Assert.Equal((7, 7, library + 4 - 7, theirs + 3 - 7), (Hand(game), Hand(game, P1), Library(game), Library(game, P1)));
        Assert.Empty(game.State.Player(P0).Graveyard.Concat(game.State.Player(P1).Graveyard));
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Immortus_taps_for_each_card_drawn_this_turn()
    {
        var game = Start();
        var it = Enter(game, "Immortus, Master of Eternity");
        var (one, two, three, creature) = (Held(game, Thing("One", "{U}", "Instant")), Held(game, Thing("Two", "{U}{U}", "Instant")), Held(game, Thing("Three", "{U}{U}{U}", "Instant")), Held(game, Creature("Fish", cost: "{U}")));
        Assert.False(Castable(game, one, ""));
        game.Draw(P0, 2);
        game.Draw(P1, 1);
        Settle(game);
        Assert.Equal((true, true, false, false), (Castable(game, one, ""), Castable(game, two, ""), Castable(game, three, ""), Castable(game, creature, "")));
        Turn(game, P1);
        Assert.False(Castable(game, one, ""));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Thought_Shucker_grows_and_draws_once_at_threshold()
    {
        var game = Start();
        var it = Play(game, "Thought Shucker", "{1}{U}");
        Graves(game, 6);
        Assert.False(Offered(game, it, Plenty));
        Graves(game, 1);
        Once(game, it, "{1}{U}");
        Assert.Equal(("2/4", 1), (PT(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Molly_Hayes_lends_a_card_until_the_end_of_the_next_turn(bool later)
    {
        var game = Start();
        var it = Play(game, "Molly Hayes, Runaway", "{2}{R}");
        var card = Top(game, "Shock");
        PowerUp(game, it, later, "{3}", "{5}{R}");
        Assert.Equal(("5/5", Zone.Exile, true), (PT(game, it), In(game, card), Playable(game, card, "{R}")));
        Turn(game, P1);
        Assert.True(Playable(game, card, "{R}"));
        Turn(game, P0);
        Assert.Equal((true, false), (Playable(game, card, "{R}"), Playable(game, card, "")));
        Turn(game, P1);
        Assert.False(Playable(game, card, "{R}"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Goliath_draws_for_each_strong_creature_himself_included(bool later)
    {
        var game = Start();
        var it = Play(game, "Goliath, Mass Manipulator", "{1}{G}");
        Mine(game, power: 4);
        Mine(game, "Small", 3);
        Foe(game, power: 5);
        PowerUp(game, it, later, "{3}", "{4}{G}");
        Assert.Equal(("4/4", 2, true), (PT(game, it), Hand(game), Has(game, it, "Reach")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gamma_Grotesque_draws_for_each_creature_with_any_counter(bool later)
    {
        var game = Start();
        var it = Play(game, "Gamma Grotesque", "{2}{G}");
        Count(game, Mine(game), "stun", 1);
        Count(game, Mine(game, "Two"), "+1/+1", 2);
        Mine(game, "Bare");
        Count(game, Foe(game), "+1/+1", 1);
        Count(game, Put(game, Relic, P0), "charge", 1);
        PowerUp(game, it, later, "{2}{G}", "{4}{G}{G}");
        Assert.Equal(("6/6", 3, true), (PT(game, it), Hand(game), Has(game, it, "Vigilance")));
    }

    [Fact]
    public void Rebellious_Captives_bend_a_land_once()
    {
        var game = Start(new Do("Island"));
        var it = Play(game, "Rebellious Captives", "{1}{G}");
        var (land, theirs) = (Lands(game, "Island")[0], Lands(game, "Island", P1)[0]);
        Pay(game, it, "{6}");
        Assert.Equal(("4/4", "2/2 Colorless Creature Land Island", true, 0), (PT(game, it), Looks(game, land), Has(game, land, "Haste"), Counters(game, theirs)));
        Assert.False(Offered(game, it, Plenty));
        game.Emit(new Untapped(land));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, "Colorless Land Island"), (In(game, land), Tapped(game, land), Looks(game, land)));
        Assert.Equal(1, On(game, "Island"));
    }

    static void Gain(Game game, int amount = 1, PlayerId? who = null)
    {
        game.Emit(new LifeChanged(who ?? P0, amount, "test"));
        Settle(game);
    }

    static int Speed(Game game) => game.State.Player(P0).Speed;

    static void SpeedUp(Game game, int speed) => game.Emit(new SpeedChanged(P0, speed, game.State.Turn));

    [Fact]
    public void Draconautics_Engineer_has_two_abilities_each_once()
    {
        var game = Start();
        var it = Play(game, "Draconautics Engineer", "{1}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{R}", "haste");
        Assert.Equal((true, false, false, 1), (Has(game, mine, "Haste"), Has(game, it, "Haste"), Has(game, foe, "Haste"), Counters(game, it)));
        Assert.False(Offered(game, it, Plenty, "haste"));
        Once(game, it, "{3}{R}", "dinosaur");
        Assert.Equal(("4/4 Red Creature Dinosaur Dragon", true, false), (Made(game), Has(game, Tokens(game).Single().Id, "Flying"), Has(game, mine, "Haste")));
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Dawnhart_Mentor_strengthens_a_creature_of_a_coven()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Dawnhart Mentor", "{2}{G}");
        Assert.Equal("1/1 White Creature Human", Made(game));
        var mine = Mine(game, power: 1);
        var foe = Foe(game, power: 3);
        Assert.False(Offered(game, it, Plenty));
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{5}{G}");
        Assert.Equal(("5/6", true, "3/2"), (PT(game, mine), Has(game, mine, "Trample"), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("2/3", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hercules_is_indestructible_for_a_turn(bool later)
    {
        var game = Start();
        var it = Play(game, "Hercules, Prince of Power", "{2}{G}");
        PowerUp(game, it, later, "{2}", "{4}{G}");
        Assert.Equal(("4/4", true, true, true), (PT(game, it), Has(game, it, "Vigilance"), Has(game, it, "Indestructible"), Has(game, it, "Haste")));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Assert.Equal(("4/4", false, false, false), (PT(game, it), Has(game, it, "Vigilance"), Has(game, it, "Indestructible"), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData("Foe", 2, 2, 20)]
    [InlineData("P1", 2, 0, 18)]
    [InlineData("P1", 5, 0, 15)]
    public void Black_Panther_passes_damage_on_to_another(string at, int dealt, int damage, int life)
    {
        var game = Start(new Do("Black Panther, Most Dangerous|" + at));
        var it = Play(game, "Black Panther, Most Dangerous", "{2}{W}");
        var foe = Foe(game, toughness: 9);
        Hit(game, foe, it, dealt);
        Assert.Equal((dealt < 3, damage, life), (In(game, it) == Zone.Battlefield, Damage(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Black_Panther_leads_the_others(bool later)
    {
        var game = Start();
        var it = Play(game, "Black Panther, Most Dangerous", "{2}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        PowerUp(game, it, later, "{3}{W}", "{5}{W}{W}");
        Assert.Equal(("5/5", "4/4", "2/2"), (PT(game, it), PT(game, mine), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("5/5", "2/2"), (PT(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Captain_Marvel_becomes_indestructible_for_good(bool later)
    {
        var game = Start();
        Next(game, P1);
        Assert.False(Castable(game, Held(game, Bear), Plenty));
        var it = Play(game, "Captain Marvel, Earth's Protector", "{3}{W}{W}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        PowerUp(game, it, later, "{2}", "{5}{W}{W}");
        Next(game, P1);
        Assert.Equal(("6/5", true), (PT(game, it), Has(game, it, "Indestructible")));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Circle_of_Elders_taps_for_three_among_total_power_8()
    {
        var game = Start();
        var it = Play(game, "Circle of Elders", "{2}{G}{G}");
        Mine(game, power: 5);
        Foe(game, power: 9);
        var (one, three, four, green) = (Held(game, Relic), Held(game, Thing("Three", "{3}", "Artifact")), Held(game, Thing("Four", "{4}", "Artifact")), Held(game, Creature("Green", cost: "{G}")));
        Assert.Equal((true, false), (Has(game, it, "Vigilance"), Castable(game, one, "")));
        Mine(game, "Little", 1);
        Assert.Equal((true, false, false), (Castable(game, three, ""), Castable(game, four, ""), Castable(game, green, "")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == three), P0);
        Assert.True(Tapped(game, it));
    }

    [Theory]
    [InlineData("theirs", "P1", 19, 0)]
    [InlineData("mine", "Foe", 20, 1)]
    public void Vengeful_Devil_stings_after_a_death(string dies, string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var it = Cast(game, "Vengeful Devil");
        Assert.True(Has(game, it, "Haste"));
        var other = Put(game, Creature("Foe", toughness: 5), P1);
        Dies(game, Put(game, Relic, P0));
        game.MoveToZone(Mine(game), Zone.Exile);
        Assert.False(Offered(game, it));
        Dead(game, dies);
        Pay(game, it, "{T}");
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, other)));
        Turn(game, P1);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("Green", "1,1,1,0,0")]
    [InlineData("Both", "1,1,1,1,0")]
    [InlineData("Robot", "0,0,0,0,1")]
    public void Wojek_Embermage_burns_all_of_a_color(string at, string damages)
    {
        var game = Start(new Do(at));
        var it = Play(game, "Wojek Embermage", "{3}{R}");
        var green = Foe(game, "Green", toughness: 5);
        var both = Foe(game, "Both", toughness: 5, cost: "{G}{W}");
        var mine = Mine(game, toughness: 5);
        var white = Foe(game, "White", toughness: 5, cost: "{W}");
        var robot = Foe(game, "Robot", toughness: 5, cost: "{2}");
        var other = Foe(game, "Golem", toughness: 5, cost: "{2}");
        Pay(game, it, "{T}");
        Assert.Equal((damages, 0, 0), (Damages(game, green, both, mine, white, robot), Damage(game, other), Damage(game, it)));
    }

    [Fact]
    public void Myr_Welder_works_as_every_artifact_exiled_with_it()
    {
        var game = Start(new Do("Dead|Rod of Ruin|Mind Stone|P1"));
        var it = Play(game, "Myr Welder", "{3}");
        var one = Held(game, Relic);
        var rod = Put(game, "Rod of Ruin", P1, Zone.Graveyard);
        var stone = Put(game, "Mind Stone", P0, Zone.Graveyard);
        var dead = Buried(game, Creature("Dead"));
        Assert.False(Offered(game, it, Plenty, "damage"));
        Pay(game, it, "{T}", "exile target");
        Assert.Equal((Zone.Exile, Zone.Graveyard, Zone.Graveyard), (In(game, rod), In(game, stone), In(game, dead)));
        game.Emit(new Untapped(it));
        Assert.False(Castable(game, one, ""));
        Pay(game, it, "{3}{T}", "1 damage");
        Assert.Equal((19, Zone.Battlefield), (Life(game, P1), In(game, it)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "exile target");
        game.Emit(new Untapped(it));
        Assert.True(Castable(game, one, ""));
        Assert.True(Offered(game, it, "{3}", "1 damage"));
        Pay(game, it, "{1}{T}", "draw a card");
        Assert.Equal((Zone.Graveyard, 2), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Urzas_Workshop_counts_Urzas_lands_at_metalcraft()
    {
        var game = Start();
        var it = PlayLand(game, "Urza's Workshop");
        Assert.Equal("C", TapsFor(game, it));
        var (one, two, three) = (Held(game, Relic), Held(game, Thing("Two", "{2}", "Artifact")), Held(game, Thing("Three", "{3}", "Artifact")));
        Lands(game, "Forest");
        game.Emit(new Tapped(Put(game, "Urza's Factory")));
        game.Emit(new Tapped(Put(game, "Urza's Factory", P1)));
        Some(game, 2, Relic);
        Assert.Equal((true, false), (Castable(game, one, ""), Castable(game, two, "")));
        Some(game, 1, Relic);
        Assert.Equal((true, false), (Castable(game, two, ""), Castable(game, three, "")));
    }

    [Theory]
    [InlineData("{W}{U}{G}", true)]
    [InlineData("{G}{G}", false)]
    [InlineData("{R}", false)]
    [InlineData("{4}", false)]
    public void Bloom_Tender_taps_for_each_color_once(string cost, bool enough)
    {
        var game = Start();
        Play(game, "Bloom Tender", "{1}{G}");
        Mine(game, cost: "{W}{U}");
        Mine(game, "Another", cost: "{U}");
        Put(game, Relic, P0);
        Lands(game, "Mountain");
        Foe(game, cost: "{R}");
        Assert.Equal(enough, Castable(game, Held(game, Thing("Spell", cost, "Sorcery")), ""));
    }

    [Fact]
    public void Matzalantli_opens_on_four_permanent_types()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Matzalantli, the Great Door // The Core", "{3}");
        var relic = Held(game, Relic);
        Pay(game, it, "{T}", "draw a card");
        Assert.Equal((Zone.Graveyard, 1), (In(game, relic), Hand(game)));
        game.Emit(new Untapped(it));
        foreach (var card in new[] { Creature("Dead"), Named("Forest"), Trick, Rite, Relic })
            Buried(game, card);
        Buried(game, Idol, P1);
        Assert.False(Offered(game, it, Plenty, "transform"));
        Buried(game, Idol);
        Pay(game, it, "{4}{T}", "transform");
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Theory]
    [InlineData("{U}{U}{U}", true)]
    [InlineData("{R}{R}", true)]
    [InlineData("{4}", false)]
    [InlineData("{U}{R}", false)]
    public void The_Core_taps_for_as_much_as_was_buried(string cost, bool enough)
    {
        var game = Start();
        var it = Enter(game, "Matzalantli, the Great Door // The Core");
        game.Emit(new Transformed(it));
        foreach (var card in new[] { Creature("Dead"), Named("Forest"), Trick, Rite, Relic })
            Buried(game, card);
        Graves(game, 3, P1);
        Assert.Equal(enough, Castable(game, Held(game, Thing("Spell", cost, "Sorcery")), ""));
    }

    [Theory]
    [InlineData("{U}{U}{R}", true)]
    [InlineData("{3}", true)]
    [InlineData("{4}", false)]
    public void Prismatic_Geoscope_taps_for_its_domain_in_any_colors(string cost, bool enough)
    {
        var game = Start();
        var it = Play(game, "Prismatic Geoscope", "{5}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        Lands(game, "Forest Forest Swamp Plains");
        Lands(game, "Island", P1);
        Assert.Equal(enough, Castable(game, Held(game, Thing("Spell", cost, "Sorcery")), ""));
    }

    [Fact]
    public void Samite_Pilgrim_shields_a_creature_by_her_domain()
    {
        var game = Start(new Do("P0|Mine"));
        var it = Play(game, "Samite Pilgrim", "{1}{W}");
        var (mine, foe) = (Mine(game, toughness: 20), Foe(game));
        Lands(game, "Forest Forest Swamp Plains");
        Pay(game, it, "{T}");
        Hit(game, foe, mine, 2);
        Assert.Equal(0, Damage(game, mine));
        Hit(game, foe, mine, 2);
        Assert.Equal(1, Damage(game, mine));
        Turn(game, P0);
        Pay(game, it, "{T}");
        Turn(game, P1);
        Hit(game, foe, mine, 2);
        Assert.Equal(2, Damage(game, mine));
    }

    [Theory]
    [InlineData(6, 2)]
    [InlineData(7, 4)]
    public void Hallowed_Healer_prevents_more_at_threshold(int graves, int prevented)
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Hallowed Healer", "{2}{W}");
        var foe = Foe(game);
        Graves(game, graves);
        Assert.Equal(graves == 7, Offered(game, it, "", "next 4"));
        Pay(game, it, "{T}", $"next {prevented}");
        Hit(game, foe, P0, 5);
        Assert.Equal(15 + prevented, Life(game));
    }

    [Theory]
    [InlineData("Green", "1,1,2,2")]
    [InlineData("Robot", "2,2,2,1")]
    public void Wojek_Apothecary_shields_all_of_a_color(string at, string damages)
    {
        var game = Start(new Do(at));
        var it = Play(game, "Wojek Apothecary", "{2}{W}{W}");
        var all = new[] { Mine(game, "Green", toughness: 5), Foe(game, toughness: 5), Mine(game, "Red", toughness: 5, cost: "{R}"), Mine(game, "Robot", toughness: 5, cost: "{2}") };
        Pay(game, it, "{T}");
        foreach (var one in all)
            Hit(game, all[1], one, 2);
        Assert.Equal(damages, Damages(game, all));
    }

    [Theory]
    [InlineData("Kitsune Palliator", "{2}{W}", "{T}", "1,1,1", 19, 19)]
    [InlineData("Samite Censer-Bearer", "{W}", "{W}", "1,1,2", 18, 18)]
    public void Kitsune_Palliator_and_Samite_Censer_Bearer_shield_each_by_itself(string name, string mana, string cost, string damages, int life, int theirs)
    {
        var game = Start();
        var it = Play(game, name, mana);
        var all = new[] { Mine(game, toughness: 5), Mine(game, "Other", toughness: 5), Foe(game, toughness: 5) };
        Pay(game, it, cost);
        var later = Mine(game, "Later", toughness: 5);
        foreach (var one in all.Append(later))
            Hit(game, all[2], one, 2);
        Hit(game, all[2], P0, 2);
        Hit(game, all[2], P1, 2);
        Assert.Equal((damages, 2, (life, theirs)), (Damages(game, all), Damage(game, later), Lives(game)));
    }

    [Theory]
    [InlineData("{G}{W}{U}", true)]
    [InlineData("{4}", false)]
    public void Faeburrow_Elder_taps_for_each_color(string cost, bool enough)
    {
        var game = Start();
        var it = Play(game, "Faeburrow Elder", "{1}{G}{W}");
        Mine(game, cost: "{U}{G}");
        Assert.Equal(("3/3", enough), (PT(game, it), Castable(game, Held(game, Thing("Spell", cost, "Sorcery")), "")));
    }

    [Fact]
    public void Amonkhet_Raceway_lends_haste_at_max_speed()
    {
        var game = Start(new Do("Mine"));
        var it = PlayLand(game, "Amonkhet Raceway");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal((1, "C"), (Speed(game), TapsFor(game, it)));
        Hit(game, mine, P1, 1);
        Hit(game, mine, P1, 1);
        Hit(game, foe, P0, 1);
        Assert.Equal(2, Speed(game));
        Turn(game, P1);
        Hit(game, mine, P1, 1);
        Assert.Equal(2, Speed(game));
        Turn(game, P0);
        Hit(game, mine, P1, 1);
        Assert.Equal((3, false), (Speed(game), Offered(game, it)));
        Turn(game, P0);
        Hit(game, mine, P1, 1);
        Assert.Equal(4, Speed(game));
        Pay(game, it, "{T}");
        Assert.Equal((true, false), (Has(game, mine, "Haste"), Has(game, foe, "Haste")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Haste"));
    }

    [Fact]
    public void The_Seedcore_makes_mana_for_Phyrexian_creatures_and_helps_the_little()
    {
        var game = Start(new Do("Foe|Mite"));
        var it = PlayLand(game, "The Seedcore");
        var (phyrexian, fish, engine, colorless) = (Held(game, Creature("Germ", type: "Phyrexian", cost: "{U}")), Held(game, Creature("Fish", cost: "{U}")), Held(game, Thing("Engine", "{U}", "Artifact") with { Subtypes = ["Phyrexian"] }), Held(game, Relic));
        Assert.Equal((true, false, false, true), (Castable(game, phyrexian, ""), Castable(game, fish, ""), Castable(game, engine, ""), Castable(game, colorless, "")));
        var foe = Foe(game);
        game.Emit(new PoisonChanged(P1, 3));
        Assert.False(Offered(game, it, "", "+2/+1"));
        var mite = Mine(game, "Mite", 1, 1);
        game.Emit(new PoisonChanged(P1, -1));
        game.Emit(new PoisonChanged(P0, 3));
        Assert.False(Offered(game, it, "", "+2/+1"));
        game.Emit(new PoisonChanged(P1, 1));
        Pay(game, it, "{T}", "+2/+1");
        Assert.Equal(("3/2", "2/2"), (PT(game, mite), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, mite));
    }

    [Fact]
    public void Perilous_Snare_holds_a_permanent_while_it_stays()
    {
        var game = Start(new Do("Forest|Mine|Idol"));
        var (forest, mine, idol, foe) = (Put(game, "Forest", P1), Mine(game), Put(game, Idol, P1), Foe(game));
        var it = Play(game, "Perilous Snare", "{2}{W}");
        Assert.Equal((1, Zone.Exile), (Speed(game), In(game, idol)));
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, forest, mine, foe));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, idol), Controller(game, idol)));
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("Sky Skiff")]
    public void Perilous_Snare_strengthens_at_max_speed(string what)
    {
        var game = Start(new Do("Foe|Relic|" + what));
        var it = Enter(game, "Perilous Snare");
        var (foe, mine, skiff) = (Foe(game), Mine(game), Put(game, "Sky Skiff"));
        Put(game, Relic, P0);
        SpeedUp(game, 3);
        Assert.False(Offered(game, it));
        SpeedUp(game, 4);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((0, what == "Mine" ? 1 : 0, what == "Mine" ? 0 : 1), (Counters(game, foe), Counters(game, mine), Counters(game, skiff)));
    }

    [Theory]
    [InlineData(true, true, 2)]
    [InlineData(true, false, 1)]
    [InlineData(false, false, 0)]
    public void Selvala_parleys_for_mana_life_and_cards(bool first, bool second, int nonlands)
    {
        var game = Start();
        var it = Play(game, "Selvala, Explorer Returned", "{1}{G}{W}");
        Top(game, first ? Relic : Named("Forest"));
        Top(game, second ? Trick : Named("Plains"), P1);
        var green = Held(game, Creature("Green", cost: "{G}"));
        Assert.False(Castable(game, green, ""));
        var (library, theirs) = (Library(game), Library(game, P1));
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((nonlands, nonlands, 20 + nonlands, 20), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Green), Life(game), Life(game, P1)));
        Assert.Equal((2, 1, library - 1, theirs - 1, true), (Hand(game), Hand(game, P1), Library(game), Library(game, P1), Tapped(game, it)));
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Foe")]
    [InlineData("Forest")]
    public void Vedalken_Certarch_taps_at_metalcraft(string what)
    {
        var game = Start(new Do("Idol|" + what));
        var it = Play(game, "Vedalken Certarch", "{U}");
        ObjectId[] all = [Put(game, Idol, P1), Put(game, Relic, P1), Foe(game), Put(game, "Forest", P1)];
        Some(game, 2, Relic with { Name = "Trinket" });
        Assert.False(Offered(game, it));
        Some(game, 1, Relic with { Name = "Trinket" });
        Pay(game, it, "{T}");
        Assert.Equal([what], all.Where(x => Tapped(game, x)).Select(x => game.State.Object(x).Card.Name));
    }

    [Theory]
    [InlineData(6, false, 1)]
    [InlineData(7, true, 3)]
    public void Krosan_Restorer_untaps_three_lands_at_threshold(int graves, bool three, int untapped)
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Krosan Restorer", "{2}{G}");
        var lands = Lands(game, "Forest Forest Forest Forest");
        Graves(game, graves);
        Assert.Equal(three, Offered(game, it, "", "three"));
        Pay(game, it, "{T}", three ? "three" : "untap target land");
        Assert.Equal(untapped, lands.Count(x => !Tapped(game, x)));
    }

    [Theory]
    [InlineData("Foe", true, "1/5")]
    [InlineData("Foe", false, "3/5")]
    [InlineData("Sky Skiff", true, "0/3")]
    public void Song_of_Stupefaction_weakens_by_what_was_buried(string on, bool mills, string becomes)
    {
        var game = Start(new Do("Relic|" + on, yes: mills));
        Put(game, Relic, P1);
        ObjectId[] all = [Foe(game, power: 5, toughness: 5), Put(game, "Sky Skiff", P1)];
        foreach (var card in new[] { Creature("Dead"), Named("Forest"), Trick, Rite })
            Buried(game, card);
        Graves(game, 3, P1);
        var it = Play(game, "Song of Stupefaction", "{1}{U}");
        Assert.Equal(mills ? 6 : 4, game.State.Player(P0).Graveyard.Count);
        var host = all[on == "Foe" ? 0 : 1];
        Assert.Equal(host, game.State.Object(it).AttachedTo);
        if (on != "Foe")
        {
            Put(game, Creature("Pilot"), P1);
            Pay(game, host, "", "crew", by: P1);
            becomes = "-2/3";
        }
        Assert.Equal(becomes, PT(game, host));
        Graves(game, 1);
        Assert.Equal(Now(game, host).Power + 1, (on == "Foe" ? 5 : 2) - (mills ? 4 : 2));
    }

    [Fact]
    public void Lightwheel_Enhancements_are_cast_from_the_graveyard_at_max_speed()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Lightwheel Enhancements", "{W}");
        Assert.Equal((1, "3/3", true), (Speed(game), PT(game, mine), Has(game, mine, "Vigilance")));
        Dies(game, it);
        Assert.Equal("2/2", PT(game, mine));
        SpeedUp(game, 3);
        Assert.False(Playable(game, it, Plenty));
        SpeedUp(game, 4);
        Assert.False(Playable(game, it, ""));
        Assert.True(Playable(game, it, "{W}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "3/3"), (In(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public void Thornfist_Striker_has_ward(bool pays, int damage)
    {
        var game = Start(second: new Do("Thornfist Striker", yes: pays));
        var it = Play(game, "Thornfist Striker", "{2}{G}");
        Cast(game, "Shock", P1);
        Assert.Equal(2 - damage, Damage(game, it));
    }

    [Fact]
    public void Thornfist_Striker_infuses_every_creature_in_a_turn_of_life_gained()
    {
        var game = Start();
        var it = Play(game, "Thornfist Striker", "{2}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Gain(game, who: P1);
        Assert.Equal(("3/3", false), (PT(game, it), Has(game, it, "Trample")));
        Gain(game);
        Assert.Equal(("4/3", "3/2", "2/2", true, true, false), (PT(game, it), PT(game, mine), PT(game, foe), Has(game, it, "Trample"), Has(game, mine, "Trample"), Has(game, foe, "Trample")));
        Assert.Equal("3/2", PT(game, Mine(game, "Later")));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, it), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Grand_Ball_Guest_celebrates_two_arrivals()
    {
        var game = Start();
        var it = Play(game, "Grand Ball Guest", "{1}{R}");
        Put(game, "Forest");
        Foe(game);
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "Trample")));
        Dies(game, Put(game, Relic, P0));
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Trample")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "Trample")));
    }

    // ---- Creatures and others that enter with counters ------------------------------------------------------

    [Theory]
    [InlineData(4, 2, "4/3")]
    [InlineData(3, 4, "3/2")]
    public void Frontier_Mastodon_enters_larger_beside_the_ferocious(int mine, int theirs, string becomes)
    {
        var game = Start();
        Mine(game, power: mine);
        Foe(game, power: theirs);
        Assert.Equal(becomes, PT(game, Play(game, "Frontier Mastodon", "{2}{G}")));
    }

    /// <summary>What has died this turn: nothing, an artifact, or a creature of one side or the other.</summary>
    static void Dead(Game game, string what)
    {
        if (what == "earlier")
        {
            Dies(game, Mine(game, "Dead"));
            Turn(game, P1);
            Turn(game, P0);
        }
        else if (what == "exiled")
        {
            game.MoveToZone(Mine(game, "Dead"), Zone.Exile);
            Settle(game);
        }
        else if (what != "none")
            Dies(game, what == "artifact" ? Put(game, Relic, P0) : what == "mine" ? Mine(game, "Dead") : Foe(game, "Dead"));
    }

    [Theory]
    [InlineData("none", "3/3")]
    [InlineData("artifact", "3/3")]
    [InlineData("exiled", "3/3")]
    [InlineData("earlier", "3/3")]
    [InlineData("theirs", "5/5")]
    [InlineData("mine", "5/5")]
    public void Festerhide_Boar_feeds_on_the_dead_of_the_turn(string what, string becomes)
    {
        var game = Start();
        Dead(game, what);
        var it = Play(game, "Festerhide Boar", "{3}{G}");
        Assert.Equal((becomes, true), (PT(game, it), Has(game, it, "Trample")));
    }

    /// <summary>What has left the battlefield this turn.</summary>
    static void Left(Game game, string what)
    {
        if (what == "land")
            game.MoveToZone(Put(game, "Forest"), Zone.Hand);
        else if (what == "theirs")
            game.MoveToZone(Foe(game, "Gone"), Zone.Hand);
        else if (what == "mine")
            game.MoveToZone(Put(game, Relic, P0), Zone.Exile);
        Settle(game);
    }

    [Theory]
    [InlineData("none", "2/1")]
    [InlineData("theirs", "2/1")]
    [InlineData("land", "4/3")]
    [InlineData("mine", "4/3")]
    public void Greenwheel_Liberator_revolts_over_a_loss(string what, string becomes)
    {
        var game = Start();
        Left(game, what);
        Assert.Equal(becomes, PT(game, Play(game, "Greenwheel Liberator", "{1}{G}")));
    }

    [Theory]
    [InlineData(true, "6/5")]
    [InlineData(false, "5/4")]
    public void Cruel_Administrator_raids_and_recruits(bool attacked, string becomes)
    {
        var game = Start();
        if (attacked)
            Fight(game, [Mine(game)]);
        else
        {
            Turn(game, P1);
            Fight(game, [Foe(game)]);
            Turn(game, P0);
        }
        Begin(game, Step.Main2);
        var it = Play(game, "Cruel Administrator", "{3}{B}{R}");
        Assert.Equal(becomes, PT(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal("2/2 Red Creature Soldier", Made(game));
        var soldier = Tokens(game).Single().Id;
        Turn(game, P1);
        Turn(game, P0);
        Combat(game, Step.BeginCombat, [soldier]);
        Pool(game, "");
        Combat(game, Step.DeclareAttackers, [soldier]);
        Combat(game, Step.DeclareBlockers, [soldier]);
        Assert.Equal((1, 1), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
    }

    [Fact]
    public void Golgari_Raiders_are_as_many_as_your_dead_creatures()
    {
        var game = Start();
        foreach (var card in new[] { Creature("One"), Creature("Two"), Thing("Robot", "{2}", "Artifact", "Creature"), Relic, Trick })
            Buried(game, card);
        Buried(game, Creature("Theirs"), P1);
        var it = Play(game, "Golgari Raiders", "{3}{G}");
        Assert.Equal(("3/3", 3, true), (PT(game, it), Counters(game, it), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}", 4)]
    [InlineData("{2}{W}{W}", 1)]
    [InlineData("{4}", 0)]
    public void Crystalline_Crawler_counts_the_colors_spent_on_it(string mana, int counters)
    {
        var game = Start();
        var it = Spend(game, "Crystalline Crawler", mana);
        Assert.Equal((counters, $"{1 + counters}/{1 + counters}"), (Counters(game, it), PT(game, it)));
    }

    [Fact]
    public void Crystalline_Crawler_gathers_counters_and_spends_them_as_mana()
    {
        var game = Start();
        var it = Spend(game, "Crystalline Crawler", "{4}");
        game.Emit(new SummoningSicknessCleared(P0));
        var green = Held(game, Creature("Green", cost: "{G}"));
        Assert.False(Castable(game, green, ""));
        Pay(game, it, "{T}", "put a");
        Assert.Equal(1, Counters(game, it));
        Pool(game, "");
        if (!Castable(game, green, ""))
            game.Take(Abilities(game, it).First(x => x.Text.Contains("remove", StringComparison.OrdinalIgnoreCase)), P0);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == green), P0);
        Settle(game);
        Assert.Equal((0, Zone.Battlefield), (Counters(game, it), In(game, green)));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}{G}", 5)]
    [InlineData("{4}{U}", 1)]
    public void Prism_Array_taps_with_the_colors_spent_on_it(string mana, int counters)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Spend(game, "Prism Array", mana);
        Assert.Equal(counters, Counters(game, it, "crystal"));
        Pay(game, it, "", "remove");
        Assert.Equal((counters - 1, true), (Counters(game, it, "crystal"), Tapped(game, foe)));
        Assert.Equal(counters > 1, Offered(game, it, "", "remove"));
        Pay(game, it, "{W}{U}{B}{R}{G}", "scry");
        Assert.Equal(3, Scried(game));
    }

    // ---- Spells by what lies in the graveyard ----------------------------------------------------------------

    [Fact]
    public void Squirming_Emergence_returns_what_the_graveyard_is_deep_enough_for()
    {
        var game = Start(new Do("Forest|Big"));
        var big = Buried(game, Creature("Big", 3, 3, cost: "{2}{G}"));
        Buried(game, Trick);
        Buried(game, Named("Forest"));
        Graves(game, 3, P1);
        Assert.False(Castable(game, Held(game, Named("Squirming Emergence")), Plenty));
        Wants(game, "Forest|Big");
        var forest = Buried(game, Named("Forest"));
        Play(game, "Squirming Emergence", "{1}{B}{G}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, big), In(game, forest)));
    }

    [Theory]
    [InlineData(3, 1, 4)]
    [InlineData(2, 0, 3)]
    public void Duel_for_Dominance_helps_the_duelist_of_a_coven(int third, int counters, int damage)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, other) = (Mine(game, power: 3, toughness: 5), Mine(game, "Other", 1));
        Mine(game, "Third", third == 3 ? 2 : 1);
        var foe = Foe(game, power: 2, toughness: 9);
        Play(game, "Duel for Dominance", "{1}{G}");
        Assert.Equal((counters, damage, 2, 0), (Counters(game, mine), Damage(game, foe), Damage(game, mine), Damage(game, other)));
    }

    /// <summary>Cards of this many types in the graveyard; the other player's has all of them.</summary>
    static void Types(Game game, int count)
    {
        CardDefinition[] cards = [Creature("Dead"), Thing("Robot", "{2}", "Artifact", "Creature"), Named("Forest"), Trick, Rite];
        foreach (var card in cards.Take(count))
            Buried(game, card);
        foreach (var card in cards)
            Buried(game, card, P1);
    }

    [Theory]
    [InlineData(3, "")]
    [InlineData(4, "4/4 White Creature Angel")]
    public void Descend_upon_the_Sinful_leaves_an_Angel_in_delirium(int types, string made)
    {
        var game = Start();
        var (mine, foe, relic) = (Mine(game), Foe(game), Put(game, Relic, P0));
        Types(game, types);
        Play(game, "Descend upon the Sinful", "{4}{W}{W}");
        Assert.Equal(("Exile,Exile,Battlefield", made), (Zones(game, mine, foe, relic), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    public void Might_Beyond_Reason_gives_three_counters_in_delirium(int types, int counters)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Types(game, types);
        Play(game, "Might Beyond Reason", "{3}{G}");
        Assert.Equal(counters, Counters(game, mine));
    }

    [Theory]
    [InlineData(3, "Forest")]
    [InlineData(4, "Nantuko Monastery")]
    [InlineData(4, "Sought")]
    public void Traverse_the_Ulvenwald_finds_any_land_or_creature_in_delirium(int types, string finds)
    {
        var game = Start(new Do(finds == "Sought" ? "Shock|Sought" : "Shock|Nantuko Monastery|Forest"));
        foreach (var card in new[] { Named("Nantuko Monastery"), Creature("Sought"), Named("Shock") })
            Put(game, card, P0, Zone.Library);
        Types(game, types);
        Play(game, "Traverse the Ulvenwald", "{G}");
        Assert.Equal([finds], game.State.Player(P0).Hand.Select(x => game.State.Object(x).Card.Name));
        Assert.Contains(game.Log, x => x is LibraryShuffled { EffectOf: not null } shuffled && shuffled.Player == P0);
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(4, 4)]
    public void Pick_the_Brain_takes_every_copy_in_delirium(int types, int exiled)
    {
        var game = Start(new Do("P1|Forest|Shock"));
        Types(game, types);
        ObjectId[] shocks = [Held(game, Named("Shock"), P1), Held(game, Named("Shock"), P1), Put(game, "Shock", P1, Zone.Library), Put(game, "Shock", P1, Zone.Graveyard)];
        var (forest, mine) = (Held(game, Named("Forest"), P1), Held(game, Named("Shock")));
        Play(game, "Pick the Brain", "{2}{B}");
        Assert.Equal((exiled, Zone.Hand, Zone.Hand), (shocks.Count(x => In(game, x) == Zone.Exile), In(game, forest), In(game, mine)));
        Assert.Equal(types == 4, game.Log.Any(x => x is LibraryShuffled { EffectOf: not null } shuffled && shuffled.Player == P1));
    }

    // ---- Spells by the mana spent ----------------------------------------------------------------------------

    [Theory]
    [InlineData("{W}", 0, "{1}", true)]
    [InlineData("{W}", 0, "{2}", false)]
    [InlineData("{W}{U}", 1, "{2}", true)]
    [InlineData("{W}{W}", 1, "{2}", false)]
    [InlineData("{W}{U}{1}", 2, "{3}", false)]
    public void Prismatic_Ending_exiles_up_to_the_colors_spent(string mana, int x, string cost, bool exiled)
    {
        var game = Start(new Do("Forest|Thing", number: x));
        Put(game, "Forest", P1);
        var thing = Put(game, Thing("Thing", cost, "Enchantment"), P1);
        Spend(game, "Prismatic Ending", mana);
        Assert.Equal(exiled ? Zone.Exile : Zone.Battlefield, In(game, thing));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}{G}", 5, true)]
    [InlineData("{3}{W}{U}", 2, true)]
    [InlineData("{3}{W}{U}", 3, false)]
    [InlineData("{4}{U}", 2, false)]
    public void Exert_Influence_takes_a_creature_as_strong_as_the_colors_spent(string mana, int power, bool taken)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power: power);
        Spend(game, "Exert Influence", mana);
        Next(game, P1);
        Assert.Equal(taken ? P0 : P1, Controller(game, foe));
    }

    [Theory]
    [InlineData("{B}{B}{B}", "Colorless Artifact Food")]
    [InlineData("{R}{B}{B}", "")]
    public void Foreboding_Fruit_leaves_a_Food_for_three_black(string mana, string made)
    {
        var game = Start(new Do("P1"));
        Spend(game, "Foreboding Fruit", mana);
        Assert.Equal((2, 0, (20, 18), made), (Hand(game, P1), Hand(game), Lives(game), Made(game)));
    }

    [Theory]
    [InlineData("{2}{R}{R}{R}", 17)]
    [InlineData("{2}{W}{R}{R}", 20)]
    public void Searing_Barrage_burns_the_controller_for_three_red(string mana, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, toughness: 9);
        Spend(game, "Searing Barrage", mana);
        Assert.Equal((5, (20, life)), (Damage(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData("{W}{W}{W}", 23)]
    [InlineData("{1}{W}{W}", 20)]
    public void Rally_for_the_Throne_gains_life_for_three_white(string mana, int life)
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Spend(game, "Rally for the Throne", mana);
        Assert.Equal(("1/1 White Creature Human; 1/1 White Creature Human", (life, 20)), (Made(game), Lives(game)));
    }

    [Theory]
    [InlineData("{R}{R}{R}", "P1", 16, 0)]
    [InlineData("{G}{R}{R}", "P1", 17, 0)]
    [InlineData("{R}{R}{R}", "Foe", 20, 4)]
    public void Slaying_Fire_burns_hotter_for_three_red(string mana, string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var foe = Foe(game, toughness: 9);
        Spend(game, "Slaying Fire", mana);
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData("{1}{G}{G}{G}", "Hand")]
    [InlineData("{2}{G}{G}", "Library")]
    public void Once_and_Future_returns_both_cards_for_three_green(string mana, string second)
    {
        var game = Start(new InTurn("Once", "Future"));
        var (once, future, left) = (Buried(game, Relic with { Name = "Once" }), Buried(game, Relic with { Name = "Future" }), Buried(game, Relic));
        var it = Spend(game, "Once and Future", mana);
        Assert.Equal($"Hand,{second},Graveyard,Exile", Zones(game, once, future, left, it));
        if (second == "Library")
            Assert.Equal(future, game.State.Player(P0).Library[0]);
    }

    [Theory]
    [InlineData("{2}{U}{U}{U}", 3)]
    [InlineData("{3}{U}{U}", 0)]
    public void Unexplained_Vision_scries_for_three_blue(string mana, int scried)
    {
        var game = Start();
        Spend(game, "Unexplained Vision", mana);
        Assert.Equal((3, scried), (Hand(game), Scried(game)));
    }

    [Theory]
    [InlineData("{1}{W}{W}{W}", true)]
    [InlineData("{2}{W}{W}", false)]
    public void Silverflame_Ritual_gives_vigilance_for_three_white(string mana, bool vigilant)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Spend(game, "Silverflame Ritual", mana);
        Assert.Equal((1, 0, vigilant, false), (Counters(game, mine), Counters(game, foe), Has(game, mine, "Vigilance"), Has(game, foe, "Vigilance")));
        Next(game, P1);
        Assert.Equal((1, false), (Counters(game, mine), Has(game, mine, "Vigilance")));
    }

    // ---- Fateful hour ----------------------------------------------------------------------------------------

    static void LifeAt(Game game, int life)
    {
        game.Emit(new LifeChanged(P0, life - Life(game), "test"));
        game.Emit(new LifeChanged(P1, 3 - Life(game, P1), "test"));
    }

    [Theory]
    [InlineData(6, 0)]
    [InlineData(5, 1)]
    public void Spell_Snuff_draws_in_the_fateful_hour(int life, int drawn)
    {
        var game = Start();
        LifeAt(game, life);
        Next(game, P1);
        var spell = Cast(game, "Divination", P1, settle: false);
        Play(game, "Spell Snuff", "{1}{U}{U}");
        Assert.Equal((Zone.Graveyard, 0, drawn), (In(game, spell), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(6, 2)]
    [InlineData(5, 5)]
    public void Gather_the_Townsfolk_gathers_five_in_the_fateful_hour(int life, int count)
    {
        var game = Start();
        LifeAt(game, life);
        Play(game, "Gather the Townsfolk", "{1}{W}");
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 White Creature Human", count)), Made(game));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(5, true)]
    public void Break_of_Day_makes_indestructible_in_the_fateful_hour(int life, bool safe)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        LifeAt(game, life);
        Play(game, "Break of Day", "{1}{W}");
        Gain(game, 10);
        var later = Mine(game, "Later");
        Assert.Equal(("3/3", "2/2", "2/2"), (PT(game, mine), PT(game, foe), PT(game, later)));
        Assert.Equal((safe, false, false), (Has(game, mine, "Indestructible"), Has(game, foe, "Indestructible"), Has(game, later, "Indestructible")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Indestructible")));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(5, true)]
    public void Clinging_Mists_hold_the_attackers_in_the_fateful_hour(int life, bool held)
    {
        var game = Start();
        LifeAt(game, life);
        Turn(game, P1);
        var (foe, home) = (Foe(game), Foe(game, "Home"));
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        game.Emit(new Untapped(foe));
        Play(game, "Clinging Mists", "{2}{G}");
        Assert.Equal((held, false), (Tapped(game, foe), Tapped(game, home)));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [foe]);
        game.Emit(new CombatEnded());
        Assert.Equal(life, Life(game));
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(life - 1, Life(game));
        game.Emit(new Tapped(foe));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal(held, Tapped(game, foe));
        Turn(game, P1);
        Assert.False(Tapped(game, foe));
    }

    // ---- Metalcraft ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(2, Zone.Battlefield)]
    [InlineData(3, Zone.Exile)]
    public void Dispatch_exiles_at_metalcraft(int relics, Zone where)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Some(game, relics, Relic);
        Some(game, 3, Relic, P1);
        Play(game, "Dispatch", "{W}");
        Assert.Equal(where, In(game, foe));
        if (where == Zone.Battlefield)
            Assert.True(Tapped(game, foe));
    }

    [Theory]
    [InlineData(2, "4/4")]
    [InlineData(3, "6/6")]
    public void Mirran_Mettle_gives_more_at_metalcraft(int relics, string becomes)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Some(game, relics, Relic);
        Some(game, 3, Relic, P1);
        Play(game, "Mirran Mettle", "{G}");
        Assert.Equal(becomes, PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(2, "Battlefield,Graveyard,Battlefield,Battlefield")]
    [InlineData(3, "Battlefield,Graveyard,Graveyard,Battlefield")]
    public void Dispense_Justice_takes_two_attackers_at_metalcraft(int relics, string zones)
    {
        var game = Start(new Do("P1"), new Do("Home|Two|Three|One"));
        Some(game, relics, Relic);
        Turn(game, P1);
        var (one, two, three, home) = (Foe(game, "One"), Foe(game, "Two"), Foe(game, "Three"), Foe(game, "Home"));
        Combat(game, Step.BeginCombat, [one, two, three]);
        Combat(game, Step.DeclareAttackers, [one, two, three]);
        Play(game, "Dispense Justice", "{2}{W}");
        Assert.Equal(zones, Zones(game, one, two, three, home));
    }

    // ---- Coven and ferocious ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(2, 5, 1)]
    [InlineData(4, 2, 0)]
    public void Might_of_the_Old_Ways_counts_the_coven_after_its_own_bonus(int second, int third, int drawn)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Mine(game, "Second", second);
        Mine(game, "Third", third);
        Foe(game, power: 7);
        Play(game, "Might of the Old Ways", "{1}{G}");
        Assert.Equal(("4/4", drawn), (PT(game, mine), Hand(game)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(3, "4/3")]
    [InlineData(2, "3/3")]
    public void Ritual_of_Hope_gives_more_to_a_coven(int third, string becomes)
    {
        var game = Start();
        var mine = Mine(game);
        Mine(game, "Little", 1);
        Mine(game, "Third", third);
        var foe = Foe(game, power: 7);
        Play(game, "Ritual of Hope", "{1}{W}");
        Assert.Equal((becomes, "7/2"), (PT(game, mine), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(3, 20)]
    [InlineData(4, 16)]
    public void Barrage_of_Boulders_stops_all_blocks_of_the_turn_if_ferocious(int power, int life)
    {
        var game = Start();
        var mine = Mine(game, power: power);
        var foe = Foe(game, power: 9, toughness: 5);
        Play(game, "Barrage of Boulders", "{2}{R}");
        Assert.Equal((1, 0), (Damage(game, foe), Damage(game, mine)));
        var later = Foe(game, "Later");
        Fight(game, [mine], (later, mine));
        Assert.Equal(life, Life(game, P1));
        game.Emit(new Untapped(mine));
        Turn(game, P1);
        Turn(game, P0);
        if (power == 4)
        {
            Fight(game, [mine], (foe, mine));
            Assert.Equal(life, Life(game, P1));
        }
    }

    [Theory]
    [InlineData(3, 20)]
    [InlineData(4, 18)]
    public void Wild_Slash_cannot_be_prevented_if_ferocious(int power, int life)
    {
        var game = Start(new Do("P1"), new Do("P1"));
        Mine(game, power: power);
        var healer = Put(game, "Hallowed Healer", P1);
        Pool(game, "", P1);
        Use(game, healer, "next 2", P1);
        Play(game, "Wild Slash", "{R}");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(3, 20, 0, 0)]
    [InlineData(4, 18, 0, 4)]
    public void Winds_of_Qal_Sisma_shelter_only_yours_if_ferocious(int power, int life, int mineHurt, int foeHurt)
    {
        var game = Start();
        var (mine, second) = (Mine(game, power: power), Mine(game, "Second"));
        var foe = Foe(game, toughness: 9);
        Play(game, "Winds of Qal Sisma", "{1}{G}");
        Fight(game, [mine, second], (foe, mine));
        Assert.Equal((life, mineHurt, foeHurt), (Life(game, P1), Damage(game, mine), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Foe", true, 1, Zone.Graveyard)]
    [InlineData("Foe", false, 0, Zone.Hand)]
    [InlineData("Strong", true, 0, Zone.Hand)]
    public void Force_Away_loots_if_still_ferocious(string at, bool draws, int drawn, Zone relicAt)
    {
        var game = Start(new Do(at + "|Relic", yes: draws));
        var strong = Mine(game, "Strong", 4);
        var foe = Foe(game, power: 5);
        var relic = Held(game, Relic);
        var library = Library(game);
        Play(game, "Force Away", "{1}{U}");
        Assert.Equal((Zone.Hand, library - drawn, relicAt), (In(game, at == "Foe" ? foe : strong), Library(game), In(game, relic)));
        Assert.Equal(at == "Foe" ? 1 : 2, Hand(game));
    }

    // ---- Spell mastery ---------------------------------------------------------------------------------------

    /// <summary>An instant and, when mastered, a sorcery in the graveyard; the other player's graveyard has many.</summary>
    static void Studied(Game game, bool mastered)
    {
        Buried(game, Trick);
        Buried(game, mastered ? Rite : Relic);
        Graves(game, 3, P1, Trick);
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 20)]
    public void Exquisite_Firecraft_cannot_be_countered_with_mastery(bool mastered, int life)
    {
        var game = Start(new Do("P1"));
        Studied(game, mastered);
        Play(game, "Exquisite Firecraft", "{1}{R}{R}", settle: false);
        Cast(game, "Cancel", P1);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Ravaging_Blaze_burns_the_controller_too_with_mastery(bool mastered, int life)
    {
        var game = Start(new Do("Foe", number: 3));
        var foe = Foe(game, toughness: 9);
        Studied(game, mastered);
        Spend(game, "Ravaging Blaze", "{3}{R}{R}");
        Assert.Equal((3, (20, life)), (Damage(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Send_to_Sleep_lasts_with_mastery(bool mastered)
    {
        var game = Start(new Do("Foe|Other"));
        var (foe, other, third) = (Foe(game), Foe(game, "Other"), Foe(game, "Third"));
        Studied(game, mastered);
        Play(game, "Send to Sleep", "{1}{U}");
        Assert.Equal((true, true, false), (Tapped(game, foe), Tapped(game, other), Tapped(game, third)));
        Turn(game, P1);
        Assert.Equal((mastered, mastered), (Tapped(game, foe), Tapped(game, other)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal((false, false), (Tapped(game, foe), Tapped(game, other)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Necromantic_Summons_raises_it_stronger_with_mastery(bool mastered, int counters)
    {
        var game = Start(new Do("Theirs"));
        Studied(game, mastered);
        Buried(game, Creature("Yours"));
        var it = Buried(game, Creature("Theirs"), P1);
        Play(game, "Necromantic Summons", "{4}{B}");
        Assert.Equal((Zone.Battlefield, P0, counters), (In(game, it), Controller(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData(true, 22)]
    [InlineData(false, 20)]
    public void Unholy_Hunger_feeds_you_with_mastery(bool mastered, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Studied(game, mastered);
        Play(game, "Unholy Hunger", "{3}{B}{B}");
        Assert.Equal((Zone.Graveyard, (life, 20)), (In(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(true, true, 2, 2)]
    [InlineData(true, false, 0, 2)]
    [InlineData(false, false, 0, 0)]
    public void Calculated_Dismissal_scries_with_mastery(bool mastered, bool pays, int drawn, int scried)
    {
        var game = Start(second: new Do(yes: pays));
        Studied(game, mastered);
        Next(game, P1);
        var spell = Cast(game, "Divination", P1, settle: false);
        Pool(game, pays ? "{3}" : "{2}", P1);
        Play(game, "Calculated Dismissal", "{2}{U}");
        Assert.Equal((Zone.Graveyard, drawn, scried, pays ? 0 : 2), (In(game, spell), Hand(game, P1), Scried(game), game.State.Player(P1).Pool.Total));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Swift_Reckoning_is_swift_with_mastery(bool mastered)
    {
        var game = Start(new Do("Awake|Foe"));
        var (foe, awake) = (Foe(game), Foe(game, "Awake"));
        game.Emit(new Tapped(foe));
        Studied(game, mastered);
        var card = Held(game, Named("Swift Reckoning"));
        Next(game, P1);
        Assert.Equal(mastered, Castable(game, card, "{1}{W}"));
        if (!mastered)
            Next(game, P0);
        Play(game, "Swift Reckoning", "{1}{W}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, foe), In(game, awake)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kytheons_Tactics_give_vigilance_with_mastery(bool mastered)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Studied(game, mastered);
        Play(game, "Kytheon's Tactics", "{1}{W}{W}");
        Assert.Equal(("4/3", "2/2", mastered, false), (PT(game, mine), PT(game, foe), Has(game, mine, "Vigilance"), Has(game, foe, "Vigilance")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Vigilance")));
    }

    // ---- Threshold and hellbent ------------------------------------------------------------------------------

    [Theory]
    [InlineData(7, 0)]
    [InlineData(6, 1)]
    public void Aven_Warcraft_protects_at_threshold(int graves, int red)
    {
        var game = Start(new Do(says: "red"));
        var mine = Mine(game, toughness: 5);
        var (burner, biter) = (Foe(game, "Burner", cost: "{R}"), Foe(game, "Biter"));
        Graves(game, graves);
        Play(game, "Aven Warcraft", "{2}{W}");
        Assert.Equal(("2/7", "2/2"), (PT(game, mine), PT(game, biter)));
        Hit(game, burner, mine, 1);
        Assert.Equal(red, Damage(game, mine));
        Hit(game, biter, mine, 1);
        Assert.Equal(red + 1, Damage(game, mine));
        Next(game, P1);
        Hit(game, burner, mine, 1);
        Assert.Equal(("2/5", 1), (PT(game, mine), Damage(game, mine)));
    }

    [Theory]
    [InlineData(6, 1, 18)]
    [InlineData(6, 2, 20)]
    [InlineData(7, 2, 18)]
    public void Demoralize_stops_single_blockers_and_at_threshold_all(int graves, int blockers, int life)
    {
        var game = Start();
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game), Foe(game, "Other")];
        Graves(game, graves);
        Play(game, "Demoralize", "{2}{R}");
        Assert.Equal((true, true), (Has(game, mine, "Menace"), Has(game, foes[0], "Menace")));
        Fight(game, [mine], [.. foes.Take(blockers).Select(x => (x, mine))]);
        Assert.Equal(life, Life(game, P1));
        Next(game, P1);
        Assert.False(Has(game, mine, "Menace"));
    }

    [Theory]
    [InlineData(6, "0,0,0")]
    [InlineData(7, "5,5,0")]
    public void Swirling_Sandstorm_blows_at_threshold_alone(int graves, string damages)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game, toughness: 9));
        var bird = Put(game, "Serra Angel", P1);
        Count(game, bird, "+1/+1", 4);
        Graves(game, graves);
        Play(game, "Swirling Sandstorm", "{3}{R}");
        Assert.Equal((damages, (20, 20)), (Damages(game, mine, foe, bird), Lives(game)));
    }

    [Theory]
    [InlineData(6, 2, 2)]
    [InlineData(7, 4, 4)]
    [InlineData(5, 2, 2)]
    public void Grizzly_Fate_brings_four_Bears_at_threshold_and_comes_back(int graves, int bears, int again)
    {
        var game = Start();
        Graves(game, graves);
        var it = Play(game, "Grizzly Fate", "{3}{G}{G}");
        Assert.Equal(string.Join("; ", Enumerable.Repeat("2/2 Green Creature Bear", bears)), Made(game));
        Assert.False(Playable(game, it, "{5}{G}"));
        Assert.True(Playable(game, it, "{5}{G}{G}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((bears + again, Zone.Exile), (Tokens(game).Count, In(game, it)));
    }

    [Theory]
    [InlineData(6, 3)]
    [InlineData(7, 5)]
    public void Thermal_Blast_burns_hotter_at_threshold(int graves, int damage)
    {
        var game = Start(new Do("P1|Foe"));
        var foe = Foe(game, toughness: 9);
        Graves(game, graves);
        Play(game, "Thermal Blast", "{4}{R}");
        Assert.Equal((damage, 20), (Damage(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData(6, Zone.Battlefield)]
    [InlineData(7, Zone.Graveyard)]
    public void Toxic_Stench_destroys_for_good_at_threshold(int graves, Zone where)
    {
        var game = Start(new Do("Dark|Dragon-Scarred Bear"));
        var dark = Foe(game, "Dark", cost: "{B}");
        var bear = Put(game, "Dragon-Scarred Bear", P1);
        Foe(game, "Strong", 8);
        Pay(game, bear, "{1}{G}", by: P1);
        Graves(game, graves);
        Play(game, "Toxic Stench", "{1}{B}");
        Assert.Equal((where, Zone.Battlefield), (In(game, bear), In(game, dark)));
        if (where == Zone.Battlefield)
            Assert.Equal(("2/1", false), (PT(game, bear), Tapped(game, bear)));
    }

    [Theory]
    [InlineData(6, 2, 1)]
    [InlineData(7, 0, 0)]
    public void Epicenter_takes_every_land_at_threshold(int graves, int mine, int theirs)
    {
        var game = Start(new Do("P1"));
        Lands(game, "Forest Swamp");
        Lands(game, "Forest Swamp", P1);
        var relic = Put(game, Relic, P1);
        Graves(game, graves);
        Play(game, "Epicenter", "{4}{R}");
        Assert.Equal((mine, theirs, Zone.Battlefield), (On(game, "Forest") + On(game, "Swamp"), On(game, "Forest", P1) + On(game, "Swamp", P1), In(game, relic)));
    }

    [Theory]
    [InlineData(6, 0)]
    [InlineData(7, 1)]
    public void Rancid_Earth_spreads_at_threshold(int graves, int damage)
    {
        var game = Start(new Do("Swamp"));
        var land = Lands(game, "Swamp", P1)[0];
        var (mine, foe) = (Mine(game), Foe(game));
        Graves(game, graves);
        Play(game, "Rancid Earth", "{1}{B}{B}");
        Assert.Equal((Zone.Graveyard, damage, damage, (20 - damage, 20 - damage)), (In(game, land), Damage(game, mine), Damage(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(0, "P1", 15, 0)]
    [InlineData(1, "P1", 17, 0)]
    [InlineData(0, "Foe", 20, 5)]
    public void Cackling_Flames_burn_hotter_when_hellbent(int held, string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var foe = Foe(game, toughness: 9);
        if (held > 0)
            Held(game, Relic);
        Held(game, Relic, P1);
        Play(game, "Cackling Flames", "{3}{R}");
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData(0, "-11/2")]
    [InlineData(1, "-1/12")]
    public void Tragic_Fall_goes_deeper_when_hellbent(int held, string becomes)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, toughness: 15);
        if (held > 0)
            Held(game, Relic);
        Held(game, Relic, P1);
        Play(game, "Tragic Fall", "{1}{B}");
        Assert.Equal(becomes, PT(game, foe));
        Next(game, P1);
        Assert.Equal("2/15", PT(game, foe));
    }

    // ---- What happened this turn -----------------------------------------------------------------------------

    [Theory]
    [InlineData("none", 1)]
    [InlineData("artifact", 1)]
    [InlineData("theirs", 3)]
    public void Predators_Howl_calls_three_Wolves_after_a_death(string what, int wolves)
    {
        var game = Start();
        Dead(game, what);
        Play(game, "Predator's Howl", "{3}{G}");
        Assert.Equal(string.Join("; ", Enumerable.Repeat("2/2 Green Creature Wolf", wolves)), Made(game));
    }

    [Theory]
    [InlineData("none", "P1", 17, 0)]
    [InlineData("mine", "P1", 15, 0)]
    [InlineData("theirs", "Foe", 20, 5)]
    public void Brimstone_Volley_burns_hotter_after_a_death(string what, string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var foe = Foe(game, toughness: 9);
        Dead(game, what);
        Play(game, "Brimstone Volley", "{2}{R}");
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData("none", 1)]
    [InlineData("earlier", 1)]
    [InlineData("theirs", 3)]
    public void Hunger_of_the_Howlpack_grows_after_a_death(string what, int counters)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Dead(game, what);
        Play(game, "Hunger of the Howlpack", "{G}");
        Assert.Equal(counters, Counters(game, mine));
    }

    [Theory]
    [InlineData("none", "Relic", P1Owns, 20)]
    [InlineData("none", "Idol", P1Owns, 20)]
    [InlineData("none", "Relic", P0Owns, 23)]
    [InlineData("theirs", "Relic", P1Owns, 20)]
    [InlineData("land", "Idol", P1Owns, 23)]
    public void Decommission_gains_life_in_a_revolt(string left, string what, bool mine, int life)
    {
        var game = Start(new Do("Foe|" + what));
        Foe(game);
        var it = Put(game, what == "Relic" ? Relic : Idol, mine ? P0 : P1);
        Left(game, left);
        Play(game, "Decommission", "{2}{W}");
        Assert.Equal((Zone.Graveyard, (life, 20)), (In(game, it), Lives(game)));
    }

    const bool P0Owns = true, P1Owns = false;

    [Theory]
    [InlineData(true, "Colorless Artifact Treasure")]
    [InlineData(false, "")]
    public void Heartless_Pillage_finds_Treasure_on_a_raid(bool attacked, string made)
    {
        var game = Start(new Do("P0|P1"));
        for (var i = 0; i < 3; i++)
            Held(game, Relic, P1);
        if (attacked)
            Fight(game, [Mine(game)]);
        Begin(game, Step.Main2);
        Play(game, "Heartless Pillage", "{2}{B}");
        Assert.Equal((1, made, ""), (Hand(game, P1), Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData(true, 6)]
    [InlineData(false, 3)]
    public void Firecannon_Blast_hits_harder_on_a_raid(bool attacked, int damage)
    {
        var game = Start(new Do("P1|Foe"));
        var foe = Foe(game, toughness: 9);
        if (attacked)
            Fight(game, [Mine(game)]);
        Begin(game, Step.Main2);
        Play(game, "Firecannon Blast", "{1}{R}{R}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData(true, false, Zone.Graveyard)]
    [InlineData(false, true, Zone.Battlefield)]
    public void Withering_Curse_destroys_after_life_gained(bool gained, bool theirs, Zone where)
    {
        var game = Start();
        var (mine, foe, small) = (Mine(game, toughness: 9), Foe(game, toughness: 9), Foe(game, "Small"));
        if (gained)
            Gain(game);
        if (theirs)
            Gain(game, who: P1);
        Play(game, "Withering Curse", "{1}{B}{B}");
        Assert.Equal((where, where, Zone.Graveyard), (In(game, mine), In(game, foe), In(game, small)));
        if (where == Zone.Battlefield)
            Assert.Equal(("0/7", "0/7"), (PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Foolish_Fate_costs_its_controller_after_life_gained(bool gained, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        if (gained)
            Gain(game);
        else
            Gain(game, 0, P1);
        Play(game, "Foolish Fate", "{2}{B}");
        Assert.Equal((Zone.Graveyard, life), (In(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Efflorescence_protects_after_life_gained(bool gained)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        if (gained)
            Gain(game);
        Play(game, "Efflorescence", "{2}{G}");
        Assert.Equal((2, gained, gained), (Counters(game, mine), Has(game, mine, "Trample"), Has(game, mine, "Indestructible")));
        Next(game, P1);
        Assert.Equal((2, false, false), (Counters(game, mine), Has(game, mine, "Trample"), Has(game, mine, "Indestructible")));
    }

    [Theory]
    [InlineData("none", 2)]
    [InlineData("mine", 3)]
    [InlineData("theirs", 2)]
    [InlineData("gone", 3)]
    public void Mysteries_of_the_Deep_draw_three_after_a_landfall(string land, int drawn)
    {
        var game = Start();
        Landfall(game, land);
        Play(game, "Mysteries of the Deep", "{4}{U}");
        Assert.Equal(drawn, Hand(game));
    }

    static void Landfall(Game game, string land)
    {
        if (land == "none")
            return;
        var it = Lands(game, "Forest", land == "theirs" ? P1 : P0)[0];
        if (land == "gone")
            game.MoveToZone(it, Zone.Graveyard);
    }

    [Theory]
    [InlineData("none", "P0", 24, 20)]
    [InlineData("mine", "P0", 28, 20)]
    [InlineData("theirs", "P1", 20, 24)]
    [InlineData("mine", "P1", 20, 28)]
    public void Rest_for_the_Weary_rests_longer_after_a_landfall(string land, string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        Landfall(game, land);
        Play(game, "Rest for the Weary", "{1}{W}");
        Assert.Equal((mine, theirs), Lives(game));
    }

    [Theory]
    [InlineData(2, 0, true, 2)]
    [InlineData(2, 0, false, 0)]
    [InlineData(3, 0, true, 0)]
    [InlineData(0, 3, true, 2)]
    public void Bring_the_Ending_counters_the_corrupted_outright(int theirs, int mine, bool pays, int drawn)
    {
        var game = Start(second: new Do(yes: pays));
        game.Emit(new PoisonChanged(P1, theirs));
        game.Emit(new PoisonChanged(P0, mine));
        Next(game, P1);
        Cast(game, "Divination", P1, settle: false);
        Pool(game, "{2}", P1);
        Play(game, "Bring the Ending", "{1}{U}");
        Assert.Equal((drawn, drawn > 0 ? 0 : 2), (Hand(game, P1), game.State.Player(P1).Pool.Total));
    }

    [Theory]
    [InlineData("{2}{G}", 0, Zone.Exile)]
    [InlineData("{3}{G}", 2, Zone.Battlefield)]
    [InlineData("{3}{G}", 3, Zone.Exile)]
    public void Anoint_with_Affliction_exiles_anything_of_the_corrupted(string cost, int poison, Zone where)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: cost);
        game.Emit(new PoisonChanged(P1, poison));
        game.Emit(new PoisonChanged(P0, 4));
        Play(game, "Anoint with Affliction", "{1}{B}");
        Assert.Equal(where, In(game, foe));
    }

    /// <summary>Makes the turn one of the void: a nonland permanent of either side gone, or a spell warped.</summary>
    static void Void(Game game, string how)
    {
        if (how != "warp")
        {
            Left(game, how);
            return;
        }
        var card = Held(game, Named("Susurian Voidborn"));
        Pool(game, "{B}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card && x.Alternative == Warp), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, card));
    }

    [Theory]
    [InlineData("none", 1)]
    [InlineData("theirs", 2)]
    [InlineData("warp", 2)]
    public void Hymn_of_the_Faller_draws_another_in_the_void(string how, int drawn)
    {
        var game = Start();
        Void(game, how);
        var hand = Hand(game);
        Play(game, "Hymn of the Faller", "{1}{B}");
        Assert.Equal((1, hand + drawn, (19, 20)), (Scried(game, surveil: true), Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("none", "P1", 18, 0)]
    [InlineData("land", "P1", 18, 0)]
    [InlineData("mine", "P1", 17, 0)]
    [InlineData("warp", "Foe", 20, 3)]
    public void Plasma_Bolt_burns_hotter_in_the_void(string how, string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var foe = Foe(game, toughness: 9);
        Void(game, how);
        Play(game, "Plasma Bolt", "{R}");
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData("none", "0/13")]
    [InlineData("land", "0/13")]
    [InlineData("theirs", "-8/5")]
    [InlineData("warp", "-8/5")]
    public void Tragic_Trajectory_goes_deeper_in_the_void(string how, string becomes)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, toughness: 15);
        Void(game, how);
        Play(game, "Tragic Trajectory", "{B}");
        Assert.Equal(becomes, PT(game, foe));
        Next(game, P1);
        Assert.Equal("2/15", PT(game, foe));
    }

    [Theory]
    [InlineData("none", 18, 20)]
    [InlineData("mine", 20, 18)]
    [InlineData("warp", 20, 18)]
    public void Decode_Transmissions_costs_the_opponent_in_the_void(string how, int mine, int theirs)
    {
        var game = Start();
        Void(game, how);
        Play(game, "Decode Transmissions", "{2}{B}");
        Assert.Equal((2, (mine, theirs)), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData(0, Step.Main1, 1)]
    [InlineData(0, Step.Main2, 1)]
    [InlineData(0, Step.Upkeep, 0)]
    [InlineData(1, Step.Main1, 0)]
    public void Arresters_Admonition_draws_in_your_main_phase(int whose, Step step, int drawn)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Next(game, new PlayerId(whose), step);
        var hand = Hand(game);
        Play(game, "Arrester's Admonition", "{2}{U}");
        Assert.Equal((Zone.Hand, hand + drawn), (In(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData(0, Step.Main1, 22)]
    [InlineData(0, Step.End, 20)]
    [InlineData(1, Step.Main1, 20)]
    public void Sphinxs_Insight_gains_life_in_your_main_phase(int whose, Step step, int life)
    {
        var game = Start();
        Next(game, new PlayerId(whose), step);
        var hand = Hand(game);
        Play(game, "Sphinx's Insight", "{2}{W}{U}");
        Assert.Equal((hand + 2, life), (Hand(game), Life(game)));
    }
}
