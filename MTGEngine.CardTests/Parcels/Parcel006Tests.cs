namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 006: abilities paid for by sacrificing something, one line after another.</summary>
public sealed class Parcel006Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Robot => Thing("Robot", "{2}", "Artifact", "Creature");

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    /// <summary>A 3/4 to be sacrificed.</summary>
    static ObjectId Feed(Game game, string type = "Bear", string cost = "{1}{G}") => Mine(game, "Meal", 3, 4, type, cost);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Shelve(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Library);

    static ObjectId[] Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Emit(new Tapped(id));
        return ids;
    }

    /// <summary>A land that is tapped: it can be sacrificed but pays for nothing.</summary>
    static ObjectId Land(Game game, string name, PlayerId? of = null) => Tap(game, Put(game, name, of))[0];

    static ObjectId[] Lands(Game game, int count, string name) => [.. Enumerable.Range(0, count).Select(_ => Land(game, name))];

    static void Make(Game game, string token, int count = 1, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++)
            game.CreateToken(new TokenSpec(Predefined: token), of ?? P0);
        Settle(game);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>What each token of a player is, "2/2 Black Creature Zombie", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static bool Shuffled(Game game, PlayerId? whose = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (whose ?? P0) && x.EffectOf is not null);

    static bool Goaded(Game game, ObjectId id) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains("Goaded") == true && x.ActiveIn(game.State));

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants = "", PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false)
    {
        var agent = new Do(wants, no, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    /// <summary>Declares an attack; whether this creature takes part. With <paramref name="forced"/> its player declares none.</summary>
    static bool Attacks(Game game, ObjectId attacker, bool forced = false)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, forced ? [] : [attacker]);
        var attacks = game.State.Object(attacker).Attacking;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return attacks;
    }

    /// <summary>Whether these creatures of the other player may block an attacker.</summary>
    static bool Blocks(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], [.. blockers.Select(x => (x, attacker))]);
        Assert.True(game.State.Object(attacker).Attacking, "didn't attack");
        var blocked = blockers.All(x => game.State.Object(x).Blocking == attacker);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return blocked;
    }

    /// <summary>Uses what is offered for this mana, which must all be spent.</summary>
    static void Spend(Game game, ObjectId source, string mana, string text = "", PlayerId? by = null)
    {
        Assert.True(Offered(game, source, mana, text, by), "not offered");
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        Settle(game);
    }

    /// <summary>Aims at the one names and pays with the others.</summary>
    sealed class Apart(string aims, string pays) : IDecisionMaker
    {
        readonly Do _aims = new(aims), _pays = new(pays);

        public DecisionResponse Decide(GameState state, Decision decision) => (decision.Prompt is "Sacrifice" or "Choose to pay the cost" ? _pays : _aims).Decide(state, decision);
    }

    static void Untap(Game game, PlayerId player)
    {
        Next(game, player, Step.Untap);
        Combat(game, Step.Untap, []);
    }

    /// <summary>A desert that also taps for a color at the price of 1 life.</summary>
    static void TapsForALife(Game game, ObjectId land, Color color)
    {
        var life = Life(game);
        Pool(game, "");
        Assert.Contains("C", TapsFor(game, land));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        var paid = Abilities(game, land).FirstOrDefault(x => x.Text.Contains("1 life", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(paid);
        game.Take(paid, P0);
        Settle(game);
        Assert.Equal((1, life - 1, true), (game.P0().Pool.Of(color), Life(game), Tapped(game, land)));
        game.Emit(new Untapped(land));
        Pool(game, "");
    }

    [Theory]
    [InlineData(false, "{3}{B}{R}{G}", 6)]
    [InlineData(true, "{4}{B}{R}{G}", 7)]
    public void Prossh_brings_a_Kobold_for_each_mana_spent_and_eats_them(bool dearer, string mana, int kobolds)
    {
        var game = Start(new Do("Kobolds of Kher Keep"));
        if (dearer)
            Put(game, "Sphere of Resistance");
        var it = Play(game, "Prossh, Skyraider of Kher", mana, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, kobolds), (In(game, it), On(game, "Kobolds of Kher Keep")));
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Flying")));
        Assert.All(Tokens(game), x => Assert.Equal("0/1 Red Creature Kobold", Looks(game, x.Id)));
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(("7/5", kobolds - 2), (PT(game, it), Tokens(game).Count));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, it));
    }

    [Fact]
    public void Prossh_put_down_uncast_brings_none_and_is_no_other_creature()
    {
        var game = Start();
        var it = Enter(game, "Prossh, Skyraider of Kher");
        Foe(game);
        Assert.Empty(Tokens(game));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Bloated_Processor_eats_Phyrexians_and_leaves_an_Incubator_as_large_as_it_was()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Bloated Processor", "{2}{B}");
        Feed(game);
        Foe(game, type: "Phyrexian");
        Assert.False(Offered(game, it));
        Feed(game, "Phyrexian");
        Feed(game, "Phyrexian");
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(("5/4", 2, 1), (PT(game, it), Counters(game, it), On(game, "Meal")));
        Dies(game, it);
        var egg = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Colorless Artifact Incubator", 5), (Looks(game, egg), Counters(game, egg)));
        Pay(game, egg, "{2}");
        Assert.Equal("5/5 Colorless Artifact Creature Phyrexian", Looks(game, egg));
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Meal")]
    public void Phantom_Train_runs_as_a_Spirit_for_an_artifact_or_creature(string food)
    {
        var game = Start(new Do(food));
        var it = Play(game, "Phantom Train", "{3}{B}");
        Assert.Equal(("Black Artifact Vehicle", false), (Looks(game, it), Offered(game, it)));
        var given = food == "Relic" ? Put(game, Relic, P0) : Feed(game);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "5/5 Black Artifact Creature Spirit Vehicle", true), (In(game, given), Looks(game, it), Has(game, it, "Trample")));
        var foe = Foe(game);
        Fight(game, [it], (foe, it));
        Assert.Equal(17, Life(game, P1));
        Next(game, P1);
        Assert.Equal(("Black Artifact Vehicle", 1), (Looks(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData("Treasure", true)]
    [InlineData("Relic", false)]
    [InlineData("Meal", false)]
    public void Evereth_grows_and_drinks_for_a_Treasure(string food, bool lifelink)
    {
        var game = Start(new Do(food));
        var it = Play(game, "Evereth, Viceroy of Plunder", "{2}{B}");
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it)));
        Make(game, "Treasure");
        Put(game, Relic, P0);
        Feed(game);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal(("3/3", lifelink, 0), (PT(game, it), Has(game, it, "Lifelink"), On(game, food)));
        Fight(game, [it]);
        Assert.Equal((17, lifelink ? 23 : 20), (Life(game, P1), Life(game)));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, it), Has(game, it, "Lifelink")));
    }

    [Theory]
    [InlineData("{1}{B}", true, 15)]
    [InlineData("{1}{R}", true, 15)]
    [InlineData("{1}{G}", true, 20)]
    [InlineData("{1}{B}", false, 20)]
    public void Evereth_dying_deals_the_power_it_had_for_black_or_red(string mana, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Enter(game, "Evereth, Viceroy of Plunder");
        Count(game, it, "+1/+1", 3);
        Pool(game, mana);
        Dies(game, it);
        Assert.Equal((life, 20, life == 15 ? 0 : 2), (Life(game, P1), Life(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Meal")]
    public void Snowslope_Hunter_lends_the_top_card_until_the_end_of_your_next_turn(string food)
    {
        var game = Start(new Do(food));
        var it = Play(game, "Snowslope Hunter", "{2}{R}");
        Assert.False(Offered(game, it));
        Put(game, Relic, P0);
        Feed(game);
        var card = Top(game, "Shock");
        Next(game, P1);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Pay(game, it);
        Assert.Equal((Zone.Exile, 0), (In(game, card), On(game, food)));
        Assert.False(Offered(game, it));
        Assert.True(CanCast(game, card) && !CanCast(game, card, P1));
        Next(game, P1);
        Assert.True(CanCast(game, card));
        Next(game, P0);
        Assert.True(CanCast(game, card) && Offered(game, it));
        Begin(game, Step.End);
        Assert.True(CanCast(game, card));
        Next(game, P1);
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Ingenuity_Engine_cascades_and_returns_an_artifact_to_its_owner()
    {
        var game = Start(new Apart("Ingenuity Engine", "Relic"));
        var small = Top(game, Creature("Small"));
        var (big, land) = (Top(game, Creature("Big", cost: "{6}{G}")), Top(game, "Island"));
        var it = Play(game, "Ingenuity Engine", "{7}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal((Zone.Battlefield, Zone.Stack), (In(game, small), In(game, it)));
        Assert.Equal("Library,Library", Zones(game, big, land));
        Assert.Equal([big, land], game.P0().Library.TakeLast(2).ToHashSet());
        Settle(game);
        Put(game, Relic, P0);
        Put(game, Relic, P1);
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Hand, 0, 1), (In(game, it), On(game, "Relic"), On(game, "Relic", P1)));
    }

    [Fact]
    public void Ingenuity_Engine_gives_a_borrowed_artifact_back_to_its_owner()
    {
        var game = Start(new Apart("Lent", "Relic"));
        var it = Enter(game, "Ingenuity Engine");
        Assert.True(Offered(game, it, "{1}"));
        Put(game, Relic, P0);
        var lent = Put(game, Relic with { Name = "Lent" }, P1);
        game.Emit(new ControlChanged(lent, P0));
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Hand, 1, 0), (In(game, lent), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goblin_Engineer_may_bury_an_artifact(bool yes)
    {
        var game = Start(new Do("Relic", yes: yes));
        var (relic, bear) = (Shelve(game, Relic), Shelve(game, Bear));
        Play(game, "Goblin Engineer", "{1}{R}");
        Assert.Equal((yes ? Zone.Graveyard : Zone.Library, Zone.Library, yes), (In(game, relic), In(game, bear), Shuffled(game)));
    }

    [Fact]
    public void Goblin_Engineer_trades_an_artifact_for_a_buried_one_of_three_mana_or_less()
    {
        var game = Start(new Do("Dear|Cheap|Relic", no: "search"));
        var it = Enter(game, "Goblin Engineer");
        Put(game, Relic, P0);
        var dear = Bury(game, Relic with { Name = "Dear", ManaCost = ManaCost.Parse("{4}") });
        Bury(game, Bear);
        Assert.False(Offered(game, it, "{R}"));
        var cheap = Bury(game, Relic with { Name = "Cheap", ManaCost = ManaCost.Parse("{3}") });
        Pay(game, it, "{R}{T}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, 0), (In(game, cheap), In(game, dear), On(game, "Relic")));
    }

    [Fact]
    public void Cauldron_of_Essence_drains_for_your_dead_and_raises_one()
    {
        var game = Start(new Do("Dead|Meal"));
        var it = Play(game, "Cauldron of Essence", "{1}{B}{G}");
        Dies(game, Foe(game));
        Dies(game, Put(game, Relic, P0));
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Feed(game);
        Assert.False(Offered(game, it, "{1}{B}{G}"));
        var dead = Bury(game, Creature("Dead"));
        OnlyAsASorcery(game, it, "{1}{B}{G}");
        Pay(game, it, "{1}{B}{G}{T}");
        Assert.Equal((Zone.Battlefield, 21, 19, 0), (In(game, dead), Life(game), Life(game, P1), On(game, "Meal")));
    }

    [Theory]
    [InlineData("Idol")]
    [InlineData("Meal")]
    [InlineData("Ertai, the Corrupted")]
    public void Ertai_counters_a_spell_for_a_creature_or_enchantment(string food)
    {
        var game = Start(new Do(food), new Do("P0"));
        var it = Play(game, "Ertai, the Corrupted", "{2}{W}{U}{B}");
        Put(game, Relic, P0);
        if (food == "Idol")
            Put(game, Idol, P0);
        else if (food == "Meal")
            Feed(game);
        Assert.False(Offered(game, it, "{U}"));
        var shock = Cast(game, "Shock", P1, settle: false);
        Pay(game, it, "{U}{T}");
        Assert.Equal((20, Zone.Graveyard, 0, true), (Life(game), In(game, shock), On(game, food), game.Log.OfType<Countered>().Any()));
    }

    [Fact]
    public void Retrofitter_Foundry_works_a_Servo_up_to_a_Construct()
    {
        var game = Start();
        var it = Play(game, "Retrofitter Foundry", "{1}");
        Assert.False(Offered(game, it, "{1}", "Thopter artifact") || Offered(game, it, "", "Construct"));
        Pay(game, it, "{2}{T}", "create a 1/1 colorless Servo");
        Assert.Equal("1/1 Colorless Artifact Creature Servo", Made(game));
        Pay(game, it, "{3}", "untap");
        Assert.False(Tapped(game, it));
        Pay(game, it, "{1}{T}", "sacrifice a Servo");
        Assert.Equal(("1/1 Colorless Artifact Creature Thopter", true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{1}", "sacrifice a Servo"));
        Pay(game, it, "{T}", "sacrifice a Thopter");
        Assert.Equal("4/4 Colorless Artifact Creature Construct", Made(game));
    }

    [Fact]
    public void Hammer_of_Purphoros_hastens_and_forges_Golems_of_lands()
    {
        var game = Start();
        var foe = Put(game, "Hammer of Purphoros", P1);
        var early = Cast(game, Creature("Early"));
        Assert.False(Attacks(game, early));
        Begin(game, Step.Main1);
        Dies(game, foe);
        var it = Play(game, "Hammer of Purphoros", "{1}{R}{R}");
        var fresh = Cast(game, Creature("Fresh"));
        Assert.True(Attacks(game, fresh));
        Begin(game, Step.Main2);
        Assert.False(Offered(game, it, "{2}{R}"));
        var land = Land(game, "Forest");
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal(("3/3 Colorless Artifact Creature Enchantment Golem", Zone.Graveyard, true), (Made(game), In(game, land), Has(game, Tokens(game)[0].Id, "Haste")));
    }

    [Fact]
    public void Transmogrant_Altar_makes_mana_or_Zombies_of_creatures()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Transmogrant Altar", "{3}");
        Assert.False(Offered(game, it, "{B}"));
        Feed(game);
        Feed(game);
        Pay(game, it, "{B}{T}", "add", left: 3);
        Assert.Equal((3, 1), (game.P0().Pool.Colorless, On(game, "Meal")));
        game.Emit(new Untapped(it));
        OnlyAsASorcery(game, it, "{2}", "create");
        Pay(game, it, "{2}{T}", "create");
        Assert.Equal(("3/3 Colorless Artifact Creature Zombie", 0), (Made(game), On(game, "Meal")));
    }

    [Fact]
    public void Combine_Chrysalis_lifts_tokens_and_hatches_Beasts_of_any_token()
    {
        var game = Start(new Do("Clue"));
        var it = Play(game, "Combine Chrysalis", "{G}{U}");
        var mine = Mine(game);
        Assert.False(Offered(game, it, "{2}{G}{U}"));
        Make(game, "Clue");
        OnlyAsASorcery(game, it, "{2}{G}{U}");
        Pay(game, it, "{2}{G}{U}{T}");
        Assert.Equal(("4/4 Green Creature Beast", true, false), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), Has(game, mine, "Flying")));
    }

    [Fact]
    public void Fodder_Cannon_shoots_a_creature_for_four()
    {
        var game = Start(new Do("Foe|Meal"));
        var it = Play(game, "Fodder Cannon", "{4}");
        var foe = Foe(game, toughness: 5);
        Assert.False(Offered(game, it, "{4}"));
        Feed(game);
        Pay(game, it, "{4}{T}");
        Assert.Equal((4, 0), (Damage(game, foe), On(game, "Meal")));
    }

    [Fact]
    public void Earthblighter_blights_a_land_for_a_Goblin()
    {
        var game = Start(new Do("Plains|Meal"));
        var it = Play(game, "Earthblighter", "{1}{B}");
        var land = Put(game, "Plains", P1);
        Feed(game);
        Assert.False(Offered(game, it, "{2}{B}"));
        Feed(game, "Goblin");
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, land), On(game, "Meal")));
    }

    [Theory]
    [InlineData("Forest")]
    [InlineData("Dust Bowl")]
    public void Dust_Bowl_buries_a_nonbasic_land(string food)
    {
        var game = Start(new Do("Plains|Miren, the Moaning Well|" + food));
        var it = PlayLand(game, "Dust Bowl");
        Assert.Equal("C", TapsFor(game, it));
        var (plains, mine) = (Land(game, "Plains", P1), Land(game, "Forest"));
        var miren = Land(game, "Miren, the Moaning Well", P1);
        Pay(game, it, "{3}{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, plains, miren));
        Assert.Equal(food == "Forest" ? "Graveyard,Battlefield" : "Battlefield,Graveyard", Zones(game, mine, it));
    }

    [Fact]
    public void Arcade_Cabinet_gives_four_a_counter_and_doubles_every_kind()
    {
        var game = Start(new Do("A|B|C|D|E|Clue"));
        var five = new[] { "A", "B", "C", "D", "E" }.Select(x => Mine(game, x)).ToArray();
        var it = Play(game, "Arcade Cabinet", "{3}");
        Assert.Equal("1,1,1,1,0", string.Join(",", five.Select(x => Counters(game, x))));
        Count(game, five[0], "+1/+1", 1);
        Count(game, five[0], "oil", 3);
        Assert.False(Offered(game, it, "{2}"));
        Make(game, "Clue");
        Pay(game, it, "{2}{T}");
        Assert.Equal((4, 6, 1, 0), (Counters(game, five[0]), Counters(game, five[0], "oil"), Counters(game, five[1]), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Shefet Dunes")]
    [InlineData("Scavenger Grounds")]
    public void Scavenger_Grounds_empties_both_graveyards_for_a_Desert(string food)
    {
        var game = Start(new Do(food));
        var it = PlayLand(game, "Scavenger Grounds");
        Assert.Equal("C", TapsFor(game, it));
        var (forest, desert) = (Land(game, "Forest"), Land(game, "Shefet Dunes"));
        var cards = new[] { Bury(game, Bear), Bury(game, Bear, P1), Bury(game, Relic, P1) };
        Pay(game, it, "{2}{T}");
        Assert.Equal("Exile,Exile,Exile", Zones(game, cards));
        Assert.Equal("Battlefield," + (food == "Shefet Dunes" ? "Exile,Battlefield" : "Battlefield,Exile"), Zones(game, forest, desert, it));
    }

    [Theory]
    [InlineData("kept")]
    [InlineData("untapped")]
    [InlineData("gone")]
    public void Helm_of_Possession_holds_a_creature_while_it_stays_tapped(string helm)
    {
        var game = Start(new Do("Foe|Meal", no: helm == "kept" ? "untap" : null));
        var it = Play(game, "Helm of Possession", "{4}");
        var foe = Foe(game);
        Feed(game);
        Pay(game, it, "{2}{T}");
        Assert.Equal((P0, 0), (Whose(game, foe), On(game, "Meal")));
        Untap(game, P1);
        Assert.Equal((P0, true), (Whose(game, foe), Tapped(game, it)));
        if (helm == "gone")
            Dies(game, it);
        else
            Untap(game, P0);
        Assert.Equal(helm == "kept" ? P0 : P1, Whose(game, foe));
        if (helm != "gone")
            Assert.Equal(helm == "kept", Tapped(game, it));
    }

    [Fact]
    public void Miren_gives_the_toughness_the_creature_had()
    {
        var game = Start(new Do("Meal"));
        var it = PlayLand(game, "Miren, the Moaning Well");
        Assert.Equal("C", TapsFor(game, it));
        Assert.False(Offered(game, it, "{3}"));
        Count(game, Feed(game), "+1/+1", 2);
        Pay(game, it, "{3}{T}");
        Assert.Equal((26, 20, 0), (Life(game), Life(game, P1), On(game, "Meal")));
    }

    [Theory]
    [InlineData("Food")]
    [InlineData("Tough Cookie")]
    public void Tempting_Witch_feeds_a_player_any_Food(string food)
    {
        var game = Start(new Do("P1|" + food));
        var it = Play(game, "Tempting Witch", "{2}{B}");
        Assert.Equal("Colorless Artifact Food", Made(game));
        Enter(game, "Tough Cookie");
        foreach (var token in Tokens(game).Skip(1))
            game.MoveToZone(token.Id, Zone.Exile);
        Put(game, Relic, P0);
        Pay(game, it, "{2}{T}");
        Assert.Equal((17, 0, 1), (Life(game, P1), On(game, food), On(game, "Relic")));
    }

    [Fact]
    public void Ipnu_Rivulet_washes_four_cards_away_for_a_Desert()
    {
        var game = Start(new Do("P1"));
        var it = PlayLand(game, "Ipnu Rivulet");
        TapsForALife(game, it, Color.Blue);
        Land(game, "Forest");
        Pay(game, it, "{1}{U}{T}", "mill");
        Assert.Equal((4, Zone.Graveyard, 1), (game.P1().Graveyard.Count, In(game, it), On(game, "Forest")));
    }

    [Fact]
    public void Shefet_Dunes_strengthens_your_creatures_for_a_Desert()
    {
        var game = Start();
        var it = PlayLand(game, "Shefet Dunes");
        TapsForALife(game, it, Color.White);
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        OnlyAsASorcery(game, it, "{2}{W}{W}", "+1/+1");
        Pay(game, it, "{2}{W}{W}{T}", "+1/+1");
        Assert.Equal(("3/3", "3/3", "2/2", Zone.Graveyard), (PT(game, mine), PT(game, other), PT(game, foe), In(game, it)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Hashep_Oasis_strengthens_a_creature_for_a_Desert()
    {
        var game = Start(new Do("Foe"));
        var it = PlayLand(game, "Hashep Oasis");
        TapsForALife(game, it, Color.Green);
        var (mine, foe) = (Mine(game), Foe(game));
        OnlyAsASorcery(game, it, "{1}{G}{G}", "+3/+3");
        Pay(game, it, "{1}{G}{G}{T}", "+3/+3");
        Assert.Equal(("2/2", "5/5", Zone.Graveyard), (PT(game, mine), PT(game, foe), In(game, it)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Goblin_Soothsayer_strengthens_everyones_red_creatures()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Goblin Soothsayer", "{R}");
        var (red, green, foe) = (Mine(game, "Red", cost: "{R}"), Mine(game), Foe(game, cost: "{R}"));
        Feed(game);
        Feed(game, "Goblin");
        Pay(game, it, "{R}{T}");
        Assert.Equal(("2/2", "3/3", "2/2", "3/3", 1), (PT(game, it), PT(game, red), PT(game, green), PT(game, foe), On(game, "Meal")));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, red));
    }

    [Fact]
    public void Tel_Jilad_Lifebreather_regenerates_a_creature_once_for_a_Forest()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Tel-Jilad Lifebreather", "{4}{G}");
        var mine = Mine(game);
        Land(game, "Island");
        Assert.False(Offered(game, it, "{G}"));
        var forest = Land(game, "Forest");
        Pay(game, it, "{G}{T}");
        Hit(game, it, mine, 2);
        Assert.Equal((Zone.Battlefield, true, 0, Zone.Graveyard), (In(game, mine), Tapped(game, mine), Damage(game, mine), In(game, forest)));
        Hit(game, it, mine, 2);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Elvish_Reclaimer_swaps_lands_and_grows_with_three_buried()
    {
        var game = Start(new Do("Meal|Mountain|Island"));
        var it = Play(game, "Elvish Reclaimer", "{G}");
        Bury(game, Named("Forest"));
        Bury(game, Named("Forest"));
        Bury(game, Bear);
        Bury(game, Named("Forest"), P1);
        Assert.Equal("1/2", PT(game, it));
        Land(game, "Mountain");
        var (meal, island) = (Shelve(game, Creature("Meal")), Shelve(game, Named("Island")));
        Pay(game, it, "{2}{T}");
        Assert.Equal(("3/4", Zone.Battlefield, true, Zone.Library, 0, true), (PT(game, it), In(game, island), Tapped(game, island), In(game, meal), On(game, "Mountain"), Shuffled(game)));
    }

    [Theory]
    [InlineData("{3}{G}", "{1}{G}", 20, 20)]
    [InlineData("{3}", "{1}", 18, 16)]
    public void Birthing_Pod_finds_a_creature_one_dearer(string cast, string use, int life, int then)
    {
        var game = Start(new Do("Meal|Same|Two|Relic|One"));
        var it = Hold(game, Named("Birthing Pod"));
        Assert.False(Castable(game, it, "{1}{G}"));
        Assert.True(Castable(game, it, cast));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, life), (In(game, it), Life(game)));
        Feed(game);
        var cards = new[] { Shelve(game, Creature("Same")), Shelve(game, Creature("Two", cost: "{3}{G}")), Shelve(game, Relic with { ManaCost = ManaCost.Parse("{3}") }), Shelve(game, Creature("One", cost: "{2}{G}")) };
        OnlyAsASorcery(game, it, use);
        Spend(game, it, use);
        Assert.Equal(("Library,Library,Library,Battlefield", then, 0, true), (Zones(game, cards), Life(game), On(game, "Meal"), Shuffled(game)));
    }

    [Fact]
    public void Corpse_Harvester_fetches_one_Zombie_and_one_Swamp()
    {
        var game = Start(new Do("Meal|Zed|Swamp|Island|Bear"));
        var it = Play(game, "Corpse Harvester", "{3}{B}{B}");
        Feed(game);
        var cards = new[] { Shelve(game, Creature("Zed", type: "Zombie")), Shelve(game, Creature("Zed", type: "Zombie")), Shelve(game, Named("Swamp")), Shelve(game, Named("Swamp")), Shelve(game, Named("Island")) };
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((2, 1, 1, 0, true), (Hand(game), cards.Take(2).Count(x => In(game, x) == Zone.Hand), cards.Skip(2).Take(2).Count(x => In(game, x) == Zone.Hand), On(game, "Meal"), Shuffled(game)));
        Assert.Equal(2, game.Log.OfType<Revealed>().Where(x => x.To is null).SelectMany(x => x.Objects).Intersect(cards).Count());
    }

    [Fact]
    public void Thelonite_Druid_wakes_the_Forests_you_have()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Thelonite Druid", "{2}{G}");
        var (forest, island, theirs) = (Put(game, "Forest"), Land(game, "Island"), Put(game, "Forest", P1));
        Tap(game, forest);
        Feed(game);
        Pay(game, it, "{1}{G}{T}");
        game.Emit(new Untapped(forest));
        var late = Put(game, "Forest");
        Assert.Equal(("2/3 Colorless Creature Land Forest", "Colorless Land Forest", "Colorless Land Island", "Colorless Land Forest"), (Looks(game, forest), Looks(game, late), Looks(game, island), Looks(game, theirs)));
        Assert.True(Attacks(game, forest));
        Next(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, forest));
    }

    [Fact]
    public void Deathmark_Prelate_kills_what_is_no_Zombie_past_regeneration()
    {
        var game = Start(new Do("Undead|Drudge Skeletons|Meal"));
        var it = Play(game, "Deathmark Prelate", "{3}{B}");
        var (undead, skeletons) = (Foe(game, "Undead", type: "Zombie"), Put(game, "Drudge Skeletons", P1));
        Use(game, skeletons, by: P1);
        Feed(game);
        Assert.False(Offered(game, it, "{2}{B}"));
        Feed(game, "Zombie");
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, 1), (In(game, undead), In(game, skeletons), On(game, "Meal")));
    }

    [Theory]
    [InlineData("Idol")]
    [InlineData("Meal")]
    public void Blood_Aspirant_grows_with_each_sacrifice_and_bars_a_block(string food)
    {
        var game = Start(new Do("Foe|" + food));
        var it = Play(game, "Blood Aspirant", "{1}{R}");
        var (foe, attacker) = (Foe(game, toughness: 3), Mine(game, "Attacker"));
        Dies(game, Feed(game));
        Assert.Equal(0, Counters(game, it));
        Put(game, Relic, P0);
        if (food == "Idol")
            Put(game, Idol, P0);
        else
            Feed(game);
        Pay(game, it, "{1}{R}{T}");
        Assert.Equal((1, 1, 0), (Counters(game, it), Damage(game, foe), On(game, food)));
        Assert.False(Blocks(game, attacker, foe));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Blocks(game, attacker, foe));
    }

    [Fact]
    public void Tempestra_copies_a_legend_for_a_turn()
    {
        var game = Start(new Do("Foe|Tempestra, Dame of Games|Boss|Relic"));
        var it = Play(game, "Tempestra, Dame of Games", "{1}{R}");
        Put(game, Relic, P0);
        Foe(game);
        Assert.False(Offered(game, it, "{2}{R}"));
        Put(game, Creature("Boss", 4, 5) with { Supertypes = ["Legendary"] }, P0);
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal((2, 0), (On(game, "Boss"), On(game, "Relic")));
        var copy = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("4/5 Green Creature Bear", true, false), (Looks(game, copy), Has(game, copy, "Haste"), Now(game, copy).Supertypes.Contains("Legendary")));
        Assert.True(Attacks(game, copy));
        Begin(game, Step.End);
        Assert.Equal((1, 0), (On(game, "Boss"), Tokens(game).Count));
    }

    [Fact]
    public void Redrock_Sentinel_turns_a_land_into_a_card_and_a_Treasure()
    {
        var game = Start();
        var it = Play(game, "Redrock Sentinel", "{3}");
        Assert.False(Attacks(game, it));
        Begin(game, Step.Main1);
        var land = Land(game, "Forest");
        Pay(game, it, "{2}{T}");
        Assert.Equal((1, "Colorless Artifact Treasure", Zone.Graveyard), (Hand(game), Made(game), In(game, land)));
    }

    [Fact]
    public void Witchs_Cauldron_gives_a_life_and_a_card()
    {
        var game = Start();
        var it = Play(game, "Witch's Cauldron", "{B}");
        Assert.False(Offered(game, it, "{1}{B}"));
        Feed(game);
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((21, 1, 0), (Life(game), Hand(game), On(game, "Meal")));
    }

    [Theory]
    [InlineData(false, 2, true, 0)]
    [InlineData(false, 1, true, 1)]
    [InlineData(false, 2, false, 2)]
    [InlineData(true, 3, true, 1)]
    [InlineData(true, 0, true, 0)]
    public void Liberty_Prime_fights_on_energy(bool blocks, int energy, bool yes, int left)
    {
        var game = Start(new Do(yes: yes));
        var it = Cast(game, "Liberty Prime, Recharged");
        Assert.Equal((true, true, true), (Has(game, it, "Vigilance"), Has(game, it, "Trample"), Has(game, it, "Haste")));
        game.Emit(new EnergyChanged(P0, energy));
        var foe = Foe(game);
        if (blocks)
        {
            Next(game, P1);
            Assert.Equal(energy, game.P0().Energy);
            Fight(game, [foe], (it, foe));
        }
        else
            Fight(game, [it]);
        var stays = energy >= 2 && yes;
        Assert.Equal((stays ? Zone.Battlefield : Zone.Graveyard, left), (In(game, it), game.P0().Energy));
        Assert.Equal((stays && !blocks ? 12 : 20, stays && blocks ? Zone.Graveyard : Zone.Battlefield), (Life(game, P1), In(game, foe)));
    }

    [Fact]
    public void Liberty_Prime_makes_energy_of_artifacts()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Liberty Prime, Recharged", "{2}{U}{R}{W}");
        Put(game, Relic, P0);
        Pay(game, it, "{2}{T}");
        Assert.Equal((2, 1, 0), (game.P0().Energy, Hand(game), On(game, "Relic")));
    }

    [Fact]
    public void Arcane_Spyglass_draws_for_lands_and_for_three_charges()
    {
        var game = Start();
        var it = Play(game, "Arcane Spyglass", "{4}");
        Lands(game, 3, "Forest");
        for (var i = 1; i <= 3; i++)
        {
            Assert.False(Offered(game, it, "", "remove"));
            Pay(game, it, "{2}{T}", "sacrifice a land");
            Assert.Equal((i, i, 3 - i), (Hand(game), Counters(game, it, "charge"), On(game, "Forest")));
            game.Emit(new Untapped(it));
        }
        Pay(game, it, "", "remove");
        Assert.Equal((4, 0), (Hand(game), Counters(game, it, "charge")));
    }

    [Fact]
    public void Ravenous_Amulet_gathers_souls_and_lets_them_loose()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Ravenous Amulet", "{2}");
        Feed(game);
        Feed(game);
        OnlyAsASorcery(game, it, "{1}", "draw");
        for (var i = 1; i <= 2; i++)
        {
            Pay(game, it, "{1}{T}", "draw");
            Assert.Equal((i, i), (Hand(game), Counters(game, it, "soul")));
            game.Emit(new Untapped(it));
        }
        Pay(game, it, "{4}{T}", "loses");
        Assert.Equal((18, 20, Zone.Graveyard), (Life(game, P1), Life(game), In(game, it)));
    }

    [Fact]
    public void Alquist_Proft_turns_a_Clue_into_X_cards_and_life()
    {
        var game = Start(new Do("Clue", number: 3));
        var it = Play(game, "Alquist Proft, Master Sleuth", "{1}{W}{U}");
        Assert.Equal(("Colorless Artifact Clue", true), (Made(game), Has(game, it, "Vigilance")));
        Make(game, "Clue");
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal(1, Hand(game));
        Assert.False(Offered(game, it, "{2}{W}{U}") || Offered(game, it, "{U}{U}{U}"));
        Pay(game, it, "{3}{W}{U}{U}{T}", x: true);
        Assert.Equal((4, 23, 0), (Hand(game), Life(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Warehouse Thief")]
    public void Warehouse_Thief_lends_a_card_until_the_end_of_your_next_turn(string food)
    {
        var game = Start(new Do(food));
        var it = Play(game, "Warehouse Thief", "{3}{R}");
        Put(game, Relic, P0);
        var card = Top(game, "Shock");
        Next(game, P1);
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Exile, 0), (In(game, card), On(game, food)));
        Assert.True(CanCast(game, card) && !CanCast(game, card, P1));
        Next(game, P0);
        Assert.True(CanCast(game, card));
        Next(game, P1);
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Eye_of_Yawgmoth_shows_a_card_for_each_power_and_keeps_one()
    {
        var game = Start(new Do("Meal|Want"));
        var it = Play(game, "Eye of Yawgmoth", "{3}");
        var cards = new[] { Top(game, "Shock"), Top(game, "Shock"), Top(game, Creature("Want")), Top(game, "Shock") };
        Feed(game);
        Pay(game, it, "{3}{T}");
        Assert.Equal(("Library,Exile,Hand,Exile", 1), (Zones(game, cards), Hand(game)));
        Assert.Equal(3, game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Intersect(cards).Count());
    }

    [Theory]
    [InlineData("Kukemssa Serpent")]
    [InlineData("Dreamwinder")]
    public void A_serpent_floods_a_land_to_attack(string name)
    {
        var game = Start(new Do("Plains|Mountain|Island"));
        var mountain = Land(game, "Mountain");
        var two = Lands(game, 2, "Island");
        var it = Play(game, name, "{3}{U}");
        var plains = Put(game, "Plains", P1);
        Assert.False(Attacks(game, it));
        Begin(game, Step.Main1);
        Pay(game, it, "{U}");
        Assert.Equal(("Colorless Land Island", "U", "Colorless Land Mountain", 1), (Looks(game, plains), TapsFor(game, plains), Looks(game, mountain), two.Count(x => In(game, x) == Zone.Battlefield)));
        Assert.True(Attacks(game, it));
        Next(game, P1);
        Assert.Equal(("Colorless Land Plains", Zone.Battlefield), (Looks(game, plains), In(game, it)));
    }

    [Fact]
    public void Kukemssa_Serpent_floods_no_land_of_yours_and_dies_without_Islands()
    {
        var game = Start(new Do("Mountain|Island"));
        Land(game, "Island");
        var it = Play(game, "Kukemssa Serpent", "{3}{U}");
        Land(game, "Mountain");
        Assert.False(Offered(game, it, "{U}"));
        var theirs = Land(game, "Forest", P1);
        Pay(game, it, "{U}");
        Assert.Equal((Zone.Graveyard, "Colorless Land Island"), (In(game, it), Looks(game, theirs)));
    }

    [Fact]
    public void Dreamwinder_floods_your_own_land_and_lives_without_Islands()
    {
        var game = Start(new Do("Mountain|Island"));
        Land(game, "Island");
        var it = Put(game, "Dreamwinder");
        var mine = Land(game, "Mountain");
        Pay(game, it, "{U}");
        Assert.Equal((Zone.Battlefield, "Colorless Land Island"), (In(game, it), Looks(game, mine)));
        Dies(game, mine);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Meal")]
    public void Grafted_Butcher_leads_Phyrexians_and_comes_back_for_a_sacrifice(string food)
    {
        var game = Start(new Do(food));
        var (kin, bear, foe) = (Mine(game, type: "Phyrexian"), Mine(game, "Other"), Foe(game, type: "Phyrexian"));
        var it = Play(game, "Grafted Butcher", "{1}{B}");
        Assert.Equal(("2/2", "3/3", "2/2", "2/2"), (PT(game, it), PT(game, kin), PT(game, bear), PT(game, foe)));
        Assert.Equal((true, true, false, false), (Has(game, it, "Menace"), Has(game, kin, "Menace"), Has(game, bear, "Menace"), Has(game, foe, "Menace")));
        Assert.False(Has(game, Mine(game, "Late", type: "Phyrexian"), "Menace"));
        Next(game, P1);
        Assert.False(Has(game, it, "Menace") || Has(game, kin, "Menace"));
        Next(game, P0);
        Put(game, Relic, P0);
        Feed(game);
        Assert.False(Offered(game, it, "{3}{B}"));
        Dies(game, it);
        Assert.Equal("2/2", PT(game, kin));
        OnlyAsASorcery(game, it, "{3}{B}");
        Pay(game, it, "{3}{B}");
        Assert.Equal((Zone.Battlefield, 0, "3/3", true), (In(game, it), On(game, food), PT(game, kin), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData("Idol")]
    [InlineData("Plains")]
    public void Barrin_returns_a_creature_for_any_permanent(string food)
    {
        var game = Start(new Do("Foe|" + food));
        var it = Play(game, "Barrin, Master Wizard", "{1}{U}{U}");
        var foe = Foe(game);
        Put(game, Idol, P0);
        Land(game, "Plains");
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Hand, 1, 0), (In(game, foe), Hand(game, P1), On(game, food)));
    }

    [Fact]
    public void Golgari_Guildmage_regrows_a_creature_and_grows_one()
    {
        var game = Start(new Do("Dead|Golgari Guildmage|Meal"));
        var it = Hold(game, Named("Golgari Guildmage"));
        Assert.False(Castable(game, it, "{B}{R}") || Castable(game, it, "{1}{G}"));
        Assert.True(Castable(game, it, "{B}{B}") && Castable(game, it, "{G}{G}") && Castable(game, it, "{B}{G}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Pay(game, it, "{4}{G}", "+1/+1");
        Assert.Equal("3/3", PT(game, it));
        var (dead, relic) = (Bury(game, Creature("Dead")), Bury(game, Relic));
        Wants(game, "Relic|Dead|Meal");
        Feed(game);
        Pay(game, it, "{4}{B}", "sacrifice");
        Assert.Equal((Zone.Hand, Zone.Graveyard, 0), (In(game, dead), In(game, relic), On(game, "Meal")));
    }

    [Fact]
    public void Martyred_Rusalka_keeps_a_creature_from_attacking_this_turn()
    {
        var game = Start(new Do("Foe|Meal"));
        var it = Play(game, "Martyred Rusalka", "{W}");
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Feed(game);
        Next(game, P1);
        Pay(game, it, "{W}");
        Assert.Equal(0, On(game, "Meal"));
        Assert.Equal((false, true), (Attacks(game, foe), Attacks(game, other)));
        Next(game, P0);
        Next(game, P1);
        Assert.True(Attacks(game, foe));
    }

    [Fact]
    public void Krark_Clan_Ogre_keeps_a_creature_from_blocking_this_turn()
    {
        var game = Start(new Do("Foe|Relic"));
        var it = Play(game, "Krark-Clan Ogre", "{3}{R}{R}");
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Assert.False(Offered(game, it, "{R}"));
        Put(game, Relic, P0);
        Pay(game, it, "{R}");
        Assert.Equal((false, 0), (Blocks(game, it, foe), On(game, "Relic")));
        Assert.True(Blocks(game, it, other));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Blocks(game, it, foe));
    }

    [Theory]
    [InlineData("Meal")]
    [InlineData("Voidmage Prodigy")]
    public void Voidmage_Prodigy_counters_a_spell_for_a_Wizard(string food)
    {
        var game = Start(new Do(food), new Do("P0"));
        var it = Play(game, "Voidmage Prodigy", "{U}{U}");
        Mine(game);
        Feed(game, "Wizard");
        var shock = Cast(game, "Shock", P1, settle: false);
        Pay(game, it, "{U}{U}");
        Assert.Equal((20, Zone.Graveyard, 0, 1), (Life(game), In(game, shock), On(game, food), On(game, "Mine")));
    }

    [Fact]
    public void Voidmage_Prodigy_is_cast_face_down_and_turned_up_for_blue()
    {
        var game = Start();
        var it = Hold(game, Named("Voidmage Prodigy"));
        Pool(game, "{3}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((0, true, "2/2"), (game.P0().Pool.Total, game.State.Object(it).FaceDown, PT(game, it)));
        foreach (var mana in new[] { "{R}", "{U}" })
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            Assert.Equal(mana == "{U}", game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == it));
        }
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Assert.Equal((false, "2/1", 0), (game.State.Object(it).FaceDown, PT(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Bat")]
    [InlineData("Meal")]
    public void Skeletal_Vampire_trades_Bats_for_more_Bats_or_its_own_life(string food)
    {
        var game = Start(new Do(food));
        var it = Play(game, "Skeletal Vampire", "{4}{B}{B}");
        Assert.Equal(("1/1 Black Creature Bat; 1/1 Black Creature Bat", true), (Made(game), Has(game, it, "Flying")));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
        Feed(game, "Bat");
        var left = food == "Meal" ? 2 : 1;
        Pay(game, it, "{3}{B}{B}", "create");
        Assert.Equal((left + 2, food == "Meal" ? 0 : 1), (Tokens(game).Count, On(game, "Meal")));
        Assert.All(Tokens(game), x => Assert.Equal(("1/1 Black Creature Bat", true), (Looks(game, x.Id), Has(game, x.Id, "Flying"))));
        Wants(game, "Bat");
        Pay(game, it, "", "regenerate");
        Assert.Equal(left + 1, Tokens(game).Count);
        Hit(game, it, it, 3);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Hit(game, it, it, 3);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Ruthless_Knave_sells_a_creature_and_buys_a_card()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Ruthless Knave", "{2}{B}");
        Feed(game);
        Assert.False(Offered(game, it, "", "treasures: draw"));
        Pay(game, it, "{2}{B}", "create");
        Assert.Equal(("Colorless Artifact Treasure; Colorless Artifact Treasure", 0), (Made(game), On(game, "Meal")));
        Assert.False(Offered(game, it, "", "treasures: draw"));
        Make(game, "Treasure", 2);
        Pay(game, it, "", "treasures: draw");
        Assert.Equal((1, 1), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Arensons_Aura_destroys_and_counters_enchantments()
    {
        var game = Start(new Do("Theirs|Idol"));
        var it = Play(game, "Arenson's Aura", "{2}{W}");
        var theirs = Put(game, Idol with { Name = "Theirs" }, P1);
        Put(game, Idol, P0);
        Pay(game, it, "{W}", "destroy");
        Assert.Equal((Zone.Graveyard, 0, Zone.Battlefield), (In(game, theirs), On(game, "Idol"), In(game, it)));
        Next(game, P1);
        var bear = Cast(game, Creature("Spell"), P1, settle: false);
        Assert.False(Offered(game, it, "{3}{U}{U}", "counter"));
        Settle(game);
        var spell = Cast(game, Idol, P1, settle: false);
        Pay(game, it, "{3}{U}{U}", "counter");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, true), (In(game, bear), In(game, spell), game.Log.OfType<Countered>().Any()));
    }

    [Fact]
    public void Attrition_kills_what_is_not_black()
    {
        var game = Start(new Do("Dark|Foe|Meal"));
        var it = Play(game, "Attrition", "{1}{B}{B}");
        var (dark, foe) = (Foe(game, "Dark", cost: "{B}"), Foe(game));
        Assert.False(Offered(game, it, "{B}"));
        Feed(game);
        Pay(game, it, "{B}");
        Assert.Equal(("Battlefield,Graveyard", 0), (Zones(game, dark, foe), On(game, "Meal")));
    }

    [Fact]
    public void Elvish_Skysweeper_sweeps_a_flier()
    {
        var game = Start(new Do("Walker|Flier|Meal"));
        var it = Play(game, "Elvish Skysweeper", "{G}");
        var walker = Foe(game, "Walker");
        Feed(game);
        Assert.False(Offered(game, it, "{4}{G}"));
        var flier = Put(game, Creature("Flier") with { Keywords = ["Flying"] }, P1);
        Pay(game, it, "{4}{G}");
        Assert.Equal(("Battlefield,Graveyard", 0), (Zones(game, walker, flier), On(game, "Meal")));
    }

    [Theory]
    [InlineData("{1}{G}", "Graveyard,Graveyard,Battlefield,Battlefield,Battlefield")]
    [InlineData("{6}{B}{B}", "Battlefield,Battlefield,Battlefield,Battlefield,Graveyard")]
    [InlineData("", "Battlefield,Battlefield,Battlefield,Graveyard,Battlefield")]
    public void Sanguine_Praetor_destroys_all_of_the_same_mana_value(string cost, string where)
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Sanguine Praetor", "{6}{B}{B}");
        var ids = new[] { Mine(game), Foe(game), Foe(game, "Three", cost: "{2}{G}"), Foe(game, "Zero", cost: ""), it };
        Put(game, Relic with { ManaCost = ManaCost.Parse("{2}") }, P1);
        Feed(game, cost: cost);
        Pay(game, it, "{B}");
        Assert.Equal((where, 0, 1), (Zones(game, ids), On(game, "Meal"), On(game, "Relic", P1)));
    }

    [Fact]
    public void Nezumi_Bone_Reader_makes_a_player_discard()
    {
        var game = Start(new Do("P1|Meal"), new Do("Junk"));
        var it = Play(game, "Nezumi Bone-Reader", "{1}{B}");
        var cards = new[] { Hold(game, Creature("Best"), P1), Hold(game, Creature("Junk"), P1) };
        Feed(game);
        OnlyAsASorcery(game, it, "{B}");
        Pay(game, it, "{B}");
        Assert.Equal(("Hand,Graveyard", 0), (Zones(game, cards), On(game, "Meal")));
    }

    [Fact]
    public void Disciple_of_Griselbrand_drinks_the_toughness()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Disciple of Griselbrand", "{1}{B}");
        Count(game, Feed(game), "+1/+1", 1);
        Pay(game, it, "{1}");
        Assert.Equal((25, 0), (Life(game), On(game, "Meal")));
    }

    [Theory]
    [InlineData("P0", "Relic")]
    [InlineData("P1", "Meal")]
    public void Laurine_calls_Kamber_and_goads_for_a_sacrifice(string player, string food)
    {
        var game = Start(new Do(player + "|Foe|Kamber, the Plunderer|" + food), new Do("Kamber, the Plunderer"));
        var (ours, theirs) = (Shelve(game, Named("Kamber, the Plunderer")), Shelve(game, Named("Kamber, the Plunderer"), P1));
        var it = Play(game, "Laurine, the Diversion", "{2}{R}");
        Assert.Equal(player == "P0" ? "Hand,Library" : "Library,Hand", Zones(game, ours, theirs));
        Assert.Equal((true, true), (Shuffled(game, player == "P0" ? P0 : P1), Has(game, it, "FirstStrike")));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Put(game, Relic, P0);
        Feed(game);
        Pay(game, it, "{2}");
        Assert.Equal((true, false, 0), (Goaded(game, foe), Goaded(game, other), On(game, food)));
        Next(game, P1);
        Assert.Equal((true, false), (Attacks(game, foe, true), Attacks(game, other, true)));
        Next(game, P0);
        Assert.False(Goaded(game, foe));
        Next(game, P1);
        Assert.False(Attacks(game, foe, true));
    }

    [Theory]
    [InlineData("P0", 19, 20)]
    [InlineData("P1", 20, 19)]
    public void Golgari_Rotwurm_drains_a_player(string player, int mine, int theirs)
    {
        var game = Start(new Do(player + "|Meal"));
        var it = Play(game, "Golgari Rotwurm", "{3}{B}{G}");
        Feed(game);
        Pay(game, it, "{B}");
        Assert.Equal((mine, theirs, 0), (Life(game), Life(game, P1), On(game, "Meal")));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("Mine")]
    public void Caregiver_shields_one_damage(string target)
    {
        var game = Start(new Apart(target, "Meal"));
        var it = Play(game, "Caregiver", "{W}");
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game));
        Feed(game);
        Feed(game);
        void Strike()
        {
            if (target == "P0") Hit(game, foe, P0, 2);
            else Hit(game, foe, mine, 2);
        }
        int Hurt() => target == "P0" ? 20 - Life(game) : Damage(game, mine);
        Pay(game, it, "{W}");
        Strike();
        Assert.Equal((1, 1), (Hurt(), On(game, "Meal")));
        Strike();
        Assert.Equal(3, Hurt());
        Pay(game, it, "{W}");
        Next(game, P1);
        var before = Hurt();
        Strike();
        Assert.Equal(before + 2, Hurt());
    }

    [Fact]
    public void Knight_Captain_of_Eos_stops_a_combat_for_a_Soldier()
    {
        var game = Start(new Do("Soldier"));
        var it = Play(game, "Knight-Captain of Eos", "{4}{W}");
        Assert.Equal("1/1 White Creature Soldier; 1/1 White Creature Soldier", Made(game));
        var (foe, blocker) = (Foe(game), Mine(game, power: 1));
        var other = Foe(game, "Other");
        Next(game, P1);
        Pay(game, it, "{W}");
        Assert.Single(Tokens(game));
        Fight(game, [foe, other], (blocker, other));
        Assert.Equal((20, 0, 0), (Life(game), Damage(game, blocker), Damage(game, other)));
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(19, Life(game));
        foreach (var token in Tokens(game))
            game.MoveToZone(token.Id, Zone.Exile);
        Assert.False(Offered(game, it, "{W}"));
        Next(game, P0);
        Next(game, P1);
        game.Emit(new Untapped(foe));
        Fight(game, [foe]);
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData("vigilance", "Vigilance")]
    [InlineData("lifelink", "Lifelink")]
    [InlineData("hexproof", "Hexproof")]
    public void Ezrim_takes_the_keyword_you_choose_for_an_artifact(string says, string keyword)
    {
        var game = Start(new Do("Clue", says: says));
        var it = Play(game, "Ezrim, Agency Chief", "{1}{W}{W}{U}{U}");
        Assert.Equal(("Colorless Artifact Clue; Colorless Artifact Clue", true), (Made(game), Has(game, it, "Flying")));
        string Chosen() => string.Join(" ", new[] { "Vigilance", "Lifelink", "Hexproof" }.Where(x => Has(game, it, x)));
        Assert.Equal("", Chosen());
        Pay(game, it, "{1}");
        Assert.Equal((keyword, 1), (Chosen(), Tokens(game).Count));
        Next(game, P1);
        Assert.Equal("", Chosen());
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Iizuka_doubles_the_strikes_of_your_Samurai()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Iizuka the Ruthless", "{3}{R}{R}");
        var (kin, bear, foe) = (Mine(game, type: "Samurai"), Mine(game, "Bear"), Foe(game, type: "Samurai"));
        Feed(game, "Samurai");
        Pay(game, it, "{2}{R}");
        Assert.Equal((true, true, false, false, 0), (Has(game, it, "DoubleStrike"), Has(game, kin, "DoubleStrike"), Has(game, bear, "DoubleStrike"), Has(game, foe, "DoubleStrike"), On(game, "Meal")));
        Fight(game, [kin]);
        Assert.Equal(16, Life(game, P1));
        var wall = Foe(game, "Wall", 0, 20);
        Begin(game, Step.Main2);
        Fight(game, [it], (wall, it));
        Assert.Equal(10, Damage(game, wall));
        Next(game, P1);
        Assert.False(Has(game, it, "DoubleStrike") || Has(game, kin, "DoubleStrike"));
        game.Emit(new Untapped(it));
        Fight(game, [foe], (it, foe));
        Assert.Equal(("5/5", 2), (PT(game, it), Damage(game, it)));
    }

    [Fact]
    public void Squirrel_Wrangler_makes_and_strengthens_Squirrels_of_lands()
    {
        var game = Start();
        var it = Play(game, "Squirrel Wrangler", "{2}{G}{G}");
        var theirs = Foe(game, type: "Squirrel");
        Lands(game, 2, "Island");
        Pay(game, it, "{1}{G}", "create");
        Assert.Equal(("1/1 Green Creature Squirrel; 1/1 Green Creature Squirrel", 1), (Made(game), On(game, "Island")));
        Pay(game, it, "{1}{G}", "get +1/+1");
        Assert.Equal(("2/2 Green Creature Squirrel; 2/2 Green Creature Squirrel", 0, "3/3", "2/2"), (Made(game), On(game, "Island"), PT(game, theirs), PT(game, it)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, theirs));
    }

    [Fact]
    public void General_Chang_rewards_your_Klingons()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "General Chang, Cold Warrior", "{B}");
        var (kin, bear, foe) = (Mine(game, type: "Klingon"), Mine(game, "Bear"), Foe(game, type: "Klingon"));
        Feed(game);
        Pay(game, it, "{1}");
        Assert.Equal((1, 1, 0, 0, 0), (Counters(game, it), Counters(game, kin), Counters(game, bear), Counters(game, foe), On(game, "Meal")));
    }

    [Fact]
    public void Dwarven_Armory_arms_a_creature_in_any_upkeep()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Dwarven Armory", "{2}{R}{R}");
        var foe = Foe(game);
        Lands(game, 2, "Forest");
        Assert.False(Offered(game, it, "{2}"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{2}");
        Begin(game, Step.Draw);
        Assert.False(Offered(game, it, "{2}"));
        Next(game, P1, Step.Upkeep);
        Pay(game, it, "{2}");
        Assert.Equal((2, "6/6", 0), (Counters(game, foe, "+2/+2"), PT(game, foe), On(game, "Forest")));
    }

    [Fact]
    public void Fungus_Elemental_grows_on_Forests_the_turn_it_enters()
    {
        var game = Start();
        var it = Play(game, "Fungus Elemental", "{3}{G}");
        Lands(game, 2, "Island");
        Assert.False(Offered(game, it, "{G}"));
        Lands(game, 3, "Forest");
        Pay(game, it, "{G}");
        Pay(game, it, "{G}");
        Assert.Equal((2, "7/7", 1), (Counters(game, it, "+2/+2"), PT(game, it), On(game, "Forest")));
        Next(game, P1);
        Assert.False(Offered(game, it, "{G}"));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("Mine")]
    public void Circle_of_Despair_prevents_the_next_damage_of_one_source_to_one_target(string target)
    {
        var game = Start(new Apart(target, "Meal"));
        var it = Play(game, "Circle of Despair", "{1}{W}{B}");
        var (mine, foe, other) = (Mine(game, toughness: 30), Foe(game), Foe(game, "Other"));
        Feed(game);
        Pay(game, it, "{1}", settle: false);
        Wants(game, "Foe");
        Settle(game);
        Assert.Equal(0, On(game, "Meal"));
        void Strike(ObjectId source, bool same)
        {
            if (same == (target == "P0")) Hit(game, source, P0, 5);
            else Hit(game, source, mine, 5);
        }
        (int, int) Hurt() => target == "P0" ? (20 - Life(game), Damage(game, mine)) : (Damage(game, mine), 20 - Life(game));
        Strike(other, true);
        Assert.Equal((5, 0), Hurt());
        Strike(foe, false);
        Assert.Equal((5, 5), Hurt());
        Strike(foe, true);
        Assert.Equal((5, 5), Hurt());
        Strike(foe, true);
        Assert.Equal((10, 5), Hurt());
    }

    [Theory]
    [InlineData("{2}{B}", "sacrifice a creature", "Meal", "Foe")]
    [InlineData("{2}{R}", "sacrifice an artifact", "Relic", "Relic")]
    [InlineData("{2}{G}", "sacrifice an enchantment", "Idol", "Idol")]
    public void Shattergang_Brothers_make_the_other_player_match_the_sacrifice(string mana, string text, string food, string lost)
    {
        var game = Start(new Do(food), new Do("Foe"));
        var it = Play(game, "Shattergang Brothers", "{1}{B}{R}{G}");
        Assert.Equal(food == "Meal", Offered(game, it, mana, text));
        Feed(game);
        Put(game, Relic, P0);
        Put(game, Idol, P0);
        var theirs = new[] { Foe(game), Foe(game, "Better"), Put(game, Relic, P1), Put(game, Idol, P1) };
        Pay(game, it, mana, text);
        var (mine, gone) = (new[] { "Meal", "Relic", "Idol" }.Where(x => On(game, x) == 0), theirs.Where(x => In(game, x) == Zone.Graveyard));
        Assert.Equal((food, lost, Zone.Battlefield), (string.Join(" ", mine), string.Join(" ", gone.Select(x => game.State.Object(x).Card.Name)), In(game, it)));
    }

    [Fact]
    public void Corpse_Traders_take_the_card_you_choose()
    {
        var game = Start(new Do("Best|Meal"), new Do("Junk"));
        var it = Play(game, "Corpse Traders", "{3}{B}");
        var cards = new[] { Hold(game, Creature("Junk"), P1), Hold(game, Creature("Best"), P1) };
        Feed(game);
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal(("Hand,Graveyard", 0, 2), (Zones(game, cards), On(game, "Meal"), game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Intersect(cards).Count()));
    }

    [Fact]
    public void Penregon_Strongbull_charges_on_artifacts()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Penregon Strongbull", "{2}{R}");
        Assert.False(Offered(game, it, "{1}"));
        Put(game, Relic, P0);
        Pay(game, it, "{1}");
        Assert.Equal(("3/4", 19, 20, 0), (PT(game, it), Life(game, P1), Life(game), On(game, "Relic")));
        Next(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Fact]
    public void Ghost_Council_of_Orzhova_steps_out_until_the_end_step_and_drains_anew()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Ghost Council of Orzhova", "{W}{W}{B}{B}");
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Count(game, it, "+1/+1", 1);
        Feed(game);
        Feed(game);
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Exile, 1), (In(game, it), On(game, "Meal")));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, 0, 22, 18, false), (In(game, it), Counters(game, it), Life(game), Life(game, P1), Has(game, it, "Haste")));
        Pay(game, it, "{1}");
        Assert.Equal(Zone.Exile, In(game, it));
        Next(game, P1);
        Assert.Equal(Zone.Exile, In(game, it));
        Begin(game, Step.End, P1);
        Assert.Equal((Zone.Battlefield, 23), (In(game, it), Life(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ghost_Council_of_Orzhova_given_for_itself_or_killed_in_response_stays_dead(bool killed)
    {
        var game = Start(new Do("Meal"));
        var it = Put(game, "Ghost Council of Orzhova");
        if (killed)
            Feed(game);
        Pay(game, it, "{1}", settle: false);
        Assert.Equal(killed ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Drowned_Rusalka_discards_before_it_draws(bool card)
    {
        var game = Start(new Do("Meal|New|Old"));
        var it = Play(game, "Drowned Rusalka", "{U}");
        Feed(game);
        var drawn = Top(game, Creature("New"));
        if (card)
            Hold(game, Creature("Old"));
        Pay(game, it, "{U}");
        Assert.Equal((Zone.Hand, 1, card ? 2 : 1), (In(game, drawn), Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Greta_bakes_strength_and_cards()
    {
        var game = Start(new Do("Foe|Food"));
        var it = Play(game, "Greta, Sweettooth Scourge", "{1}{B}{G}");
        Assert.Equal("Colorless Artifact Food", Made(game));
        Make(game, "Food");
        var foe = Foe(game);
        OnlyAsASorcery(game, it, "{G}", "put a");
        Pay(game, it, "{G}", "put a");
        Assert.Equal((1, 1), (Counters(game, foe), Tokens(game).Count));
        Pay(game, it, "{1}{B}", "draw");
        Assert.Equal((1, 19, 20, 0), (Hand(game), Life(game), Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void She_Hulk_draws_and_grows_on_a_land()
    {
        var game = Start();
        var it = Play(game, "She-Hulk, Jennifer Walters", "{3}{R}");
        Assert.True(Has(game, it, "Trample"));
        Assert.False(Offered(game, it, "{2}{R}"));
        Land(game, "Forest");
        Pay(game, it, "{2}{R}");
        Assert.Equal((1, "5/5", 1, 0), (Hand(game), PT(game, it), Counters(game, it), On(game, "Forest")));
    }

    [Theory]
    [InlineData("Shock")]
    [InlineData("Island")]
    public void Dark_Dweller_Oracle_lends_a_card_for_this_turn(string name)
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Dark-Dweller Oracle", "{1}{R}");
        var card = Top(game, name);
        Feed(game);
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Exile, 0), (In(game, card), On(game, "Meal")));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(name == "Island", game.LegalActions(P0).Any(x => x is PlayLand land && land.Card == card || x is CastSpell cast && cast.Card == card));
        Assert.True(CanCast(game, card) && !CanCast(game, card, P1));
        Next(game, P0);
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Thoughtpicker_Witch_exiles_one_of_the_top_two()
    {
        var game = Start(new Do("Best|Meal"));
        var it = Play(game, "Thoughtpicker Witch", "{B}");
        var cards = new[] { Top(game, Creature("Third"), P1), Top(game, Creature("Best"), P1), Top(game, Creature("Junk"), P1) };
        Feed(game);
        Pay(game, it, "{1}");
        Assert.Equal(("Library,Exile,Library", 0), (Zones(game, cards), On(game, "Meal")));
        Assert.Equal(cards[2], game.P1().Library[0]);
    }

    [Fact]
    public void Lampad_of_Deaths_Vigil_drains_one()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Lampad of Death's Vigil", "{1}{B}");
        Feed(game);
        Pay(game, it, "{1}");
        Assert.Equal((21, 19, 0), (Life(game), Life(game, P1), On(game, "Meal")));
    }

    [Fact]
    public void Cabal_Archon_drains_two_for_a_Cleric()
    {
        var game = Start(new Do("P1|Meal|Cabal Archon"));
        var it = Play(game, "Cabal Archon", "{2}{B}");
        Feed(game);
        Pay(game, it, "{B}");
        Assert.Equal((22, 18, Zone.Graveyard, 1), (Life(game), Life(game, P1), In(game, it), On(game, "Meal")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Undercity_Informer_mills_down_to_a_land(bool land)
    {
        var game = Start(new Do("P1|Meal"));
        var it = Play(game, "Undercity Informer", "{2}{B}");
        Feed(game);
        if (!land)
            foreach (var card in game.P1().Library)
                game.MoveToZone(card, Zone.Exile);
        var cards = new[] { Top(game, Bear, P1), Top(game, land ? Named("Plains") : Bear, P1), Top(game, Bear, P1), Top(game, Relic, P1) };
        Pay(game, it, "{1}");
        Assert.Equal(((land ? "Library" : "Graveyard") + ",Graveyard,Graveyard,Graveyard", 0), (Zones(game, cards), On(game, "Meal")));
    }

    [Fact]
    public void Bosco_brings_Food_for_your_legends_and_eats_it()
    {
        var game = Start(new Do("Food"));
        Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P0);
        Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P1);
        Put(game, Relic with { Supertypes = ["Legendary"] }, P0);
        Mine(game);
        var it = Play(game, "Bosco, Just a Bear", "{4}{G}");
        Assert.Equal("Colorless Artifact Food; Colorless Artifact Food", Made(game));
        Pay(game, it, "{2}{G}");
        Assert.Equal(("6/6", 2, true, 1), (PT(game, it), Counters(game, it), Has(game, it, "Trample"), Tokens(game).Count));
        Next(game, P1);
        Assert.Equal(("6/6", false), (PT(game, it), Has(game, it, "Trample")));
    }

    [Fact]
    public void Prosperity_Tycoon_hires_a_Mercenary_and_hides_behind_a_token()
    {
        var game = Start(new Do("Prosperity Tycoon|Mercenary"));
        var it = Play(game, "Prosperity Tycoon", "{3}{W}");
        Assert.Equal("1/1 Red Creature Mercenary", Made(game));
        var hired = Tokens(game)[0].Id;
        game.Emit(new SummoningSicknessCleared(P0));
        OnlyAsASorcery(game, hired, "");
        Pay(game, hired, "{T}");
        Assert.Equal("5/2", PT(game, it));
        Pay(game, it, "{2}");
        Assert.Equal((true, true, 0), (Has(game, it, "Indestructible"), Tapped(game, it), Tokens(game).Count));
        Hit(game, Foe(game), it, 9);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Assert.Equal(("4/2", false), (PT(game, it), Has(game, it, "Indestructible")));
        Assert.False(Offered(game, it, "{2}"));
    }

    [Fact]
    public void Drooling_Groodion_strengthens_one_and_weakens_another()
    {
        var game = Start(new Do("First|Second|Meal"));
        var it = Play(game, "Drooling Groodion", "{3}{B}{B}{G}");
        var (first, second) = (Foe(game, "First"), Foe(game, "Second", 3, 3));
        Feed(game);
        Pay(game, it, "{2}{B}{G}");
        Assert.Equal(("4/4", "1/1", 0), (PT(game, first), PT(game, second), On(game, "Meal")));
        Next(game, P1);
        Assert.Equal(("2/2", "3/3"), (PT(game, first), PT(game, second)));
    }

    [Fact]
    public void Drooling_Groodion_needs_two_targets()
    {
        var game = Start();
        var it = Enter(game, "Drooling Groodion");
        Assert.False(Offered(game, it, "{2}{B}{G}"));
        Feed(game);
        Assert.True(Offered(game, it, "{2}{B}{G}"));
    }

    [Theory]
    [InlineData("{X}{3}", 3)]
    [InlineData("{2}{W}{W}", 4)]
    [InlineData("{0}", 0)]
    public void Priest_of_Yawgmoth_melts_an_artifact_into_black_mana(string cost, int mana)
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Priest of Yawgmoth", "{1}{B}");
        Assert.False(Offered(game, it));
        Put(game, Relic with { ManaCost = ManaCost.Parse(cost) }, P0);
        Pay(game, it, "{T}", left: mana);
        Assert.Equal((mana, 0), (game.P0().Pool.Of(Color.Black), On(game, "Relic")));
    }

    [Fact]
    public void Hells_Caretaker_trades_a_creature_in_your_upkeep()
    {
        var game = Start(new Do("Dead|Meal"));
        var it = Play(game, "Hell's Caretaker", "{3}{B}");
        Feed(game);
        var dead = Bury(game, Creature("Dead"));
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, dead), On(game, "Meal")));
    }

    [Fact]
    public void Hells_Caretaker_cannot_raise_what_it_eats()
    {
        var game = Start();
        var it = Enter(game, "Hell's Caretaker");
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it));
        var dead = Bury(game, Bear);
        Pay(game, it, "{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, dead, it));
    }

    [Fact]
    public void Wand_of_the_Elements_shapes_water_and_stone()
    {
        var game = Start();
        var it = Play(game, "Wand of the Elements", "{4}");
        Land(game, "Forest");
        Assert.False(Offered(game, it));
        Land(game, "Island");
        Pay(game, it, "{T}", "Island");
        Assert.Equal(("2/2 Blue Creature Elemental", true, 0), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), On(game, "Island")));
        game.MoveToZone(Tokens(game)[0].Id, Zone.Exile);
        game.Emit(new Untapped(it));
        Land(game, "Mountain");
        Pay(game, it, "{T}", "Mountain");
        Assert.Equal(("3/3 Red Creature Elemental", false, 0, 1), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), On(game, "Mountain"), On(game, "Forest")));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("Foe")]
    public void Bloodshot_Cyclops_throws_a_creature_with_the_power_it_had(string target)
    {
        var game = Start(new Do(target + "|Meal"));
        var it = Play(game, "Bloodshot Cyclops", "{5}{R}");
        var foe = Foe(game, toughness: 9);
        Count(game, Feed(game), "+1/+1", 2);
        Pay(game, it, "{T}");
        Assert.Equal((target == "P1" ? 15 : 20, target == "Foe" ? 5 : 0, 0), (Life(game, P1), Damage(game, foe), On(game, "Meal")));
    }

    [Fact]
    public void Embraal_Gear_Smasher_smashes_an_artifact_for_two_damage()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Embraal Gear-Smasher", "{2}{R}");
        Assert.False(Offered(game, it));
        Put(game, Relic, P0);
        Pay(game, it, "{T}");
        Assert.Equal((18, 20, 0), (Life(game, P1), Life(game), On(game, "Relic")));
    }

    [Fact]
    public void Army_Ants_trade_land_for_land()
    {
        var game = Start(new Do("Plains|Forest"));
        var it = Play(game, "Army Ants", "{1}{B}{R}");
        var theirs = Land(game, "Plains", P1);
        Assert.False(Offered(game, it));
        var mine = Land(game, "Forest");
        Pay(game, it, "{T}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, theirs, mine));
    }

    [Fact]
    public void Stronghold_Assassin_kills_what_is_not_black()
    {
        var game = Start(new Do("Dark|Foe|Meal"));
        var it = Play(game, "Stronghold Assassin", "{1}{B}{B}");
        var (dark, foe) = (Foe(game, "Dark", cost: "{B}"), Foe(game));
        Feed(game);
        Pay(game, it, "{T}");
        Assert.Equal(("Battlefield,Graveyard", 0), (Zones(game, dark, foe), On(game, "Meal")));
    }

    [Fact]
    public void High_Market_sells_a_creature_for_a_life()
    {
        var game = Start(new Do("Meal"));
        var it = PlayLand(game, "High Market");
        Assert.Equal("C", TapsFor(game, it));
        Assert.False(Offered(game, it, "", "gain"));
        Feed(game);
        Pay(game, it, "{T}", "gain");
        Assert.Equal((21, 0), (Life(game), On(game, "Meal")));
    }

    [Fact]
    public void Plaguemaw_Beast_proliferates_what_you_choose()
    {
        var game = Start(new Do("P1|Mine|Relic|Meal"));
        var it = Play(game, "Plaguemaw Beast", "{3}{G}{G}");
        var (mine, foe, relic) = (Mine(game), Foe(game), Put(game, Relic, P0));
        Count(game, mine, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        Count(game, relic, "oil", 2);
        Count(game, relic, "charge", 1);
        game.Emit(new PoisonChanged(P1, 1));
        var none = Mine(game, "None");
        Wants(game, "Meal");
        Feed(game);
        Assert.True(Offered(game, it));
        game.Take(Abilities(game, it).First(), P0);
        Wants(game, "P1|Mine|Relic");
        Settle(game);
        Assert.Equal((2, 1, 3, 2, 2, 0, 0), (Counters(game, mine), Counters(game, foe), Counters(game, relic, "oil"), Counters(game, relic, "charge"), game.P1().Poison, Counters(game, none), On(game, "Meal")));
    }

    [Theory]
    [InlineData("Artifact", "", "", true)]
    [InlineData("Creature", "Legendary", "", true)]
    [InlineData("Enchantment", "", "Saga", true)]
    [InlineData("Enchantment", "", "Aura", false)]
    [InlineData("Creature", "", "", false)]
    public void Gloin_is_paid_for_the_first_historic_spell_of_a_turn(string type, string supertype, string subtype, bool historic)
    {
        var game = Start();
        var it = Play(game, "Glóin, Dwarf Emissary", "{2}{R}");
        Assert.Empty(Tokens(game));
        var spell = Thing("Spell", "{1}", type) with { Supertypes = [.. new[] { supertype }.Where(x => x != "")], Subtypes = [.. new[] { subtype }.Where(x => x != "" && x != "Aura")] };
        var card = Cast(game, spell, settle: false);
        game.CheckStateAndTriggers();
        if (historic)
            ResolveTop(game);
        Assert.Equal((Zone.Stack, historic ? "Colorless Artifact Treasure" : ""), (In(game, card), Made(game)));
        Settle(game);
        Cast(game, spell);
        Assert.Equal(historic ? 1 : 0, Tokens(game).Count);
        Next(game, P1);
        Cast(game, Thing("Spell", "{1}", "Artifact") with { Keywords = ["Flash"] }, P1);
        Assert.Equal(historic ? 1 : 0, Tokens(game).Count);
        Next(game, P0);
        Cast(game, spell);
        Assert.Equal(historic ? 2 : 0, Tokens(game).Count);
    }

    [Fact]
    public void Gloin_goads_a_creature_for_a_Treasure()
    {
        var game = Start(new Do("Foe|Treasure"));
        var it = Enter(game, "Glóin, Dwarf Emissary");
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Assert.False(Offered(game, it));
        Make(game, "Treasure");
        Pay(game, it, "{T}");
        Next(game, P1);
        Assert.Equal((true, false, 0), (Attacks(game, foe, true), Attacks(game, other, true), Tokens(game).Count));
        Next(game, P0);
        Next(game, P1);
        Assert.False(Attacks(game, foe, true));
    }

    [Fact]
    public void Marrow_Gnawer_frightens_and_breeds_as_many_as_are_left()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Marrow-Gnawer", "{3}{B}{B}");
        var (rat, bear, theirs) = (Mine(game, type: "Rat"), Mine(game, "Bear"), Foe(game, "Rat", type: "Rat"));
        Foe(game, "Dark Rat", type: "Rat");
        var (foe, dark, robot) = (Foe(game), Foe(game, "Dark", cost: "{B}"), Put(game, Robot, P1));
        Assert.Equal((true, true, true, false), (Has(game, it, "Fear"), Has(game, rat, "Fear"), Has(game, theirs, "Fear"), Has(game, bear, "Fear")));
        Assert.Equal((false, true, true), (Blocks(game, rat, foe), Blocks(game, rat, dark), Blocks(game, rat, robot)));
        Begin(game, Step.Main2);
        Feed(game, "Rat");
        Pay(game, it, "{T}");
        Assert.Equal(("1/1 Black Creature Rat; 1/1 Black Creature Rat", 0), (Made(game), On(game, "Meal")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grinding_Station_grinds_and_may_untap_for_any_artifact(bool yes)
    {
        var game = Start(new Do("P1|Relic", yes: yes));
        var it = Play(game, "Grinding Station", "{2}");
        Put(game, Relic, P0);
        game.CheckStateAndTriggers();
        Settle(game);
        Pay(game, it, "{T}");
        Assert.Equal((3, 0), (game.P1().Graveyard.Count, On(game, "Relic")));
        Enter(game, "Glorious Anthem");
        Assert.True(Tapped(game, it));
        Enter(game, "Sol Ring", P1);
        Assert.Equal(!yes, Tapped(game, it));
        Tap(game, it);
        Cast(game, "Sol Ring");
        Assert.Equal(!yes, Tapped(game, it));
    }

    [Fact]
    public void Brine_Shaman_strengthens_a_creature_and_counters_one()
    {
        var game = Start(new Do("Foe|Meal"));
        var it = Play(game, "Brine Shaman", "{1}{B}");
        var foe = Foe(game);
        Feed(game);
        Feed(game);
        Pay(game, it, "{T}", "+2/+2");
        Assert.Equal(("4/4", 1), (PT(game, foe), On(game, "Meal")));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
        Cast(game, "Divination", P1, settle: false);
        Assert.False(Offered(game, it, "{1}{U}{U}", "counter"));
        Settle(game);
        var spell = Cast(game, Creature("Spell"), P1, settle: false);
        Pay(game, it, "{1}{U}{U}", "counter");
        Assert.Equal((Zone.Graveyard, 0), (In(game, spell), On(game, "Meal")));
    }

    [Fact]
    public void Goblin_Lookout_rallies_all_Goblins()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Goblin Lookout", "{1}{R}");
        var (kin, bear, foe) = (Mine(game, type: "Goblin"), Mine(game, "Bear"), Foe(game, type: "Goblin"));
        Feed(game);
        Feed(game, "Goblin");
        Pay(game, it, "{T}");
        Assert.Equal(("3/2", "4/2", "2/2", "4/2", 1), (PT(game, it), PT(game, kin), PT(game, bear), PT(game, foe), On(game, "Meal")));
        Next(game, P1);
        Assert.Equal(("1/2", "2/2"), (PT(game, it), PT(game, foe)));
    }

    [Fact]
    public void Bog_Glider_recruits_a_cheap_Mercenary()
    {
        var game = Start(new Do("Dear|Bear|Hired"));
        var it = Play(game, "Bog Glider", "{2}{B}");
        Assert.True(Has(game, it, "Flying"));
        Assert.False(Offered(game, it));
        Land(game, "Forest");
        var cards = new[] { Shelve(game, Creature("Dear", type: "Mercenary", cost: "{3}")), Shelve(game, Creature("Bear")), Shelve(game, Creature("Hired", type: "Mercenary", cost: "{2}")) };
        Pay(game, it, "{T}");
        Assert.Equal(("Library,Library,Battlefield", 0, true), (Zones(game, cards), On(game, "Forest"), Shuffled(game)));
    }

    [Theory]
    [InlineData("Forest")]
    [InlineData("Plains")]
    public void Knight_of_the_Reliquary_swaps_lands_and_grows(string food)
    {
        var game = Start(new Do("Bear|Wasteland|" + food));
        var it = Play(game, "Knight of the Reliquary", "{1}{G}{W}");
        Assert.Equal("2/2", PT(game, it));
        Bury(game, Named("Island"));
        Bury(game, Bear);
        Bury(game, Named("Island"), P1);
        Assert.Equal("3/3", PT(game, it));
        Land(game, "Island");
        Assert.False(Offered(game, it));
        Land(game, "Forest");
        Land(game, "Plains");
        var cards = new[] { Shelve(game, Creature("Bear")), Shelve(game, Named("Wasteland")) };
        Pay(game, it, "{T}");
        Assert.Equal(("Library,Battlefield", false, "4/4", 0, true), (Zones(game, cards), Tapped(game, cards[1]), PT(game, it), On(game, food), Shuffled(game)));
    }

    [Fact]
    public void Scrapyard_Recombiner_finds_a_Construct_and_hands_on_its_counters()
    {
        var game = Start(new Do("Robot|Relic|Golem|Construct"));
        var it = Play(game, "Scrapyard Recombiner", "{3}");
        Assert.Equal((2, "2/2"), (Counters(game, it), PT(game, it)));
        Put(game, Relic, P0);
        var cards = new[] { Shelve(game, Robot with { Name = "Golem", Subtypes = ["Golem"] }), Shelve(game, Robot with { Name = "Construct", Subtypes = ["Construct"] }) };
        Pay(game, it, "{T}");
        Assert.Equal(("Library,Hand", 0, true), (Zones(game, cards), On(game, "Relic"), Shuffled(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.To is null && x.Objects.Contains(cards[1]));
        Count(game, it, "+1/+1", 1);
        var robot = Put(game, Robot, P1);
        Dies(game, it);
        Assert.Equal(3, Counters(game, robot));
    }

    [Fact]
    public void Scrapyard_Recombiner_may_keep_its_counters()
    {
        var game = Start(new Do(yes: false));
        var it = Enter(game, "Scrapyard Recombiner");
        var robot = Put(game, Robot, P0);
        Dies(game, it);
        Assert.Equal(0, Counters(game, robot));
    }

    [Fact]
    public void Audacious_Reshapers_take_the_next_artifact_and_a_damage_a_card()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Audacious Reshapers", "{2}{R}");
        Put(game, Relic, P0);
        var deep = Top(game, Bear);
        var cards = new[] { Top(game, Relic with { Name = "Found" }), Top(game, Bear), Top(game, "Island") };
        Pay(game, it, "{T}");
        Assert.Equal((17, 20, 0, "Battlefield,Library,Library"), (Life(game), Life(game, P1), On(game, "Relic"), Zones(game, cards)));
        Assert.Equal(deep, game.P0().Library[0]);
        Assert.Equal(cards.Skip(1).ToHashSet(), game.P0().Library.TakeLast(2).ToHashSet());
        Assert.Equal(3, game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Intersect(cards).Count());
    }

    [Fact]
    public void Audacious_Reshapers_find_nothing_in_a_library_without_artifacts()
    {
        var game = Start(new Do("Relic"));
        var it = Enter(game, "Audacious Reshapers");
        Put(game, Relic, P0);
        foreach (var card in game.P0().Library.Skip(5))
            game.MoveToZone(card, Zone.Exile);
        Pay(game, it, "{T}");
        Assert.Equal((15, 5), (Life(game), Library(game)));
    }

    [Fact]
    public void Bjorna_burns_and_goads()
    {
        var game = Start(new Do("Foe|Relic"));
        var it = Play(game, "Bjorna, Nightfall Alchemist", "{U}{R}");
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Put(game, Relic, P0);
        Pay(game, it, "{T}");
        Assert.Equal((1, 0, 0), (Damage(game, foe), Damage(game, other), On(game, "Relic")));
        Next(game, P1);
        Assert.Equal((true, false), (Attacks(game, foe, true), Attacks(game, other, true)));
        Next(game, P0);
        Next(game, P1);
        Assert.False(Attacks(game, foe, true));
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Meal")]
    public void Dreg_Recycler_drains_for_an_artifact_or_creature(string food)
    {
        var game = Start(new Do(food));
        var it = Play(game, "Dreg Recycler", "{1}{B}");
        Put(game, Relic, P0);
        Feed(game);
        Pay(game, it, "{T}");
        Assert.Equal((21, 19, 0), (Life(game), Life(game, P1), On(game, food)));
    }

    [Theory]
    [InlineData("blue", Color.Blue)]
    [InlineData("red", Color.Red)]
    public void Phyrexian_Altar_makes_a_mana_of_the_color_you_choose(string says, Color color)
    {
        var game = Start(new Do("Meal", says: says));
        var it = Play(game, "Phyrexian Altar", "{3}");
        Assert.False(Offered(game, it));
        Feed(game);
        Pool(game, "");
        game.Take(Abilities(game, it).First(x => x.Text.Contains(says, StringComparison.OrdinalIgnoreCase) || x.Text.Contains("any color", StringComparison.OrdinalIgnoreCase)), P0);
        Assert.Equal((1, 1, 0, 0), (game.P0().Pool.Total, game.P0().Pool.Of(color), On(game, "Meal"), game.State.Stack.Count));
    }



    [Fact]
    public void Capenna_Express_runs_on_a_Treasure_or_a_crew()
    {
        var game = Start(new Do("Treasure"));
        var it = Play(game, "Capenna Express", "{3}{G}");
        Put(game, Relic, P0);
        Assert.Equal(("Green Artifact Vehicle", false), (Looks(game, it), Offered(game, it)));
        Make(game, "Treasure");
        Pay(game, it, "", "sacrifice");
        Assert.Equal(("6/6 Green Artifact Creature Vehicle", 0), (Looks(game, it), Tokens(game).Count));
        Fight(game, [it]);
        Assert.Equal(14, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Green Artifact Vehicle", Looks(game, it));
        var small = Mine(game);
        Assert.False(Offered(game, it));
        var big = Feed(game);
        Pay(game, it, "", "crew");
        Assert.Equal(("6/6 Green Artifact Creature Vehicle", true, false), (Looks(game, it), Tapped(game, big), Tapped(game, small) && !Tapped(game, big)));
    }

    [Fact]
    public void Stormwatch_Eagle_flies_home_to_its_owner()
    {
        var game = Start();
        var it = Play(game, "Stormwatch Eagle", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        Assert.False(Offered(game, it));
        Lands(game, 2, "Forest");
        Pay(game, it);
        Assert.Equal((Zone.Hand, 1, 1), (In(game, it), Hand(game), On(game, "Forest")));
        var theirs = Put(game, "Stormwatch Eagle", P1);
        game.Emit(new ControlChanged(theirs, P0));
        Pay(game, theirs);
        Assert.Equal((Zone.Hand, 1, 0), (In(game, theirs), Hand(game, P1), On(game, "Forest")));
    }

    [Fact]
    public void Stimulus_Package_turns_Treasures_into_Citizens()
    {
        var game = Start();
        var it = Play(game, "Stimulus Package", "{2}{R}{G}");
        Assert.Equal("Colorless Artifact Treasure; Colorless Artifact Treasure", Made(game));
        Pay(game, it);
        Assert.Equal("1/1 White Green Creature Citizen; Colorless Artifact Treasure", Made(game));
        Pay(game, it);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("Foe")]
    public void Goblin_Bombardment_shoots_any_target_for_one(string target)
    {
        var game = Start(new Do(target + "|Meal"));
        var it = Play(game, "Goblin Bombardment", "{1}{R}");
        var foe = Foe(game);
        Assert.False(Offered(game, it));
        Feed(game);
        Pay(game, it);
        Assert.Equal((target == "P1" ? 19 : 20, target == "Foe" ? 1 : 0, 0), (Life(game, P1), Damage(game, foe), On(game, "Meal")));
    }

    [Theory]
    [InlineData("Spitting Spider", "{3}{G}{G}", "Forest", true)]
    [InlineData("Krark-Clan Shaman", "{R}", "Relic", false)]
    public void A_sweep_of_one_damage_tells_fliers_apart(string name, string mana, string food, bool fliers)
    {
        var game = Start(new Do(food));
        var it = Play(game, name, mana);
        Assert.Equal((fliers, false), (Has(game, it, "Reach"), Offered(game, it)));
        var flying = Creature("Flier") with { Keywords = ["Flying"] };
        var ids = new[] { Put(game, flying, P0), Put(game, flying, P1), Mine(game), Foe(game), it };
        if (food == "Relic")
            Put(game, Relic, P0);
        else
            Land(game, food);
        Pay(game, it, settle: false);
        Assert.Equal(0, On(game, food));
        Settle(game);
        Assert.Equal(fliers ? "1,1,0,0,0" : "0,0,1,1,1", string.Join(",", ids.Select(x => x == it && !fliers ? In(game, x) == Zone.Graveyard ? 1 : 0 : Damage(game, x))));
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Aura_Fracture_breaks_an_enchantment_for_a_land()
    {
        var game = Start(new Do("Idol"));
        var it = Play(game, "Aura Fracture", "{2}{W}");
        var (idol, _) = (Put(game, Idol, P1), Put(game, Relic, P1));
        Assert.False(Offered(game, it));
        var land = Land(game, "Plains");
        Pay(game, it);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, idol, land, it));
    }

    [Fact]
    public void Sadistic_Hypnotist_strips_two_cards()
    {
        var game = Start(new Do("P1|Meal"), new Do("Junk|Waste"));
        var it = Play(game, "Sadistic Hypnotist", "{3}{B}{B}");
        var cards = new[] { Hold(game, Creature("Best"), P1), Hold(game, Creature("Junk"), P1), Hold(game, Creature("Waste"), P1) };
        Feed(game);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal(("Hand,Graveyard,Graveyard", 0), (Zones(game, cards), On(game, "Meal")));
    }

    [Fact]
    public void Aggressive_Mining_digs_lands_up_and_lets_none_be_played()
    {
        var game = Start();
        var hand = Hold(game, Named("Island"));
        Assert.True(CanCast(game, hand));
        var it = Play(game, "Aggressive Mining", "{3}{R}");
        var (theirs, spell) = (Hold(game, Named("Island"), P1), Hold(game, Named("Shock")));
        Assert.Equal((false, true), (CanCast(game, hand), CanCast(game, spell)));
        Lands(game, 3, "Forest");
        Pay(game, it);
        Assert.Equal((4, 2), (Hand(game), On(game, "Forest")));
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.True(CanCast(game, theirs, P1));
        Pay(game, it);
        Assert.Equal((6, 1), (Hand(game), On(game, "Forest")));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("{2}{W}", 23)]
    [InlineData("{X}{W}", 21)]
    public void Faith_Healer_heals_by_mana_value(string cost, int life)
    {
        var game = Start(new Do("Idol"));
        var it = Play(game, "Faith Healer", "{1}{W}");
        Put(game, Relic, P0);
        Assert.False(Offered(game, it));
        Put(game, Idol with { ManaCost = ManaCost.Parse(cost) }, P0);
        Pay(game, it);
        Assert.Equal((life, 0), (Life(game), On(game, "Idol")));
    }

    [Fact]
    public void Life_Chisel_carves_toughness_in_your_upkeep()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Life Chisel", "{4}");
        Feed(game);
        Feed(game);
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Pay(game, it);
        Pay(game, it);
        Assert.Equal((28, 0), (Life(game), On(game, "Meal")));
    }

    [Fact]
    public void Bill_the_Pony_lets_toughness_strike()
    {
        var game = Start(new Do("Wall|Food"));
        var it = Play(game, "Bill the Pony", "{3}{W}");
        Assert.Equal("Colorless Artifact Food; Colorless Artifact Food", Made(game));
        var theirs = Foe(game);
        Assert.True(Offered(game, it));
        var wall = Mine(game, "Wall", 1, 6);
        Pay(game, it);
        Assert.Equal(("1/6", 1), (PT(game, wall), Tokens(game).Count));
        Fight(game, [wall, it]);
        Assert.Equal(13, Life(game, P1));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(wall));
        Fight(game, [wall]);
        Assert.Equal(12, Life(game, P1));
        Dies(game, wall);
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, theirs));
    }

    [Fact]
    public void Vish_Kal_feeds_on_power_and_hurls_the_counters()
    {
        var game = Start(new Do("Foe|Meal"));
        var it = Play(game, "Vish Kal, Blood Arbiter", "{4}{W}{B}{B}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        Count(game, Feed(game), "+1/+1", 1);
        var foe = Foe(game, power: 6, toughness: 9);
        Pay(game, it, "", "sacrifice");
        Assert.Equal((4, "9/9", 0), (Counters(game, it), PT(game, it), On(game, "Meal")));
        Pay(game, it, "", "remove");
        Assert.Equal((0, "2/5", 20), (Counters(game, it), PT(game, foe), Life(game)));
        Next(game, P1);
        Assert.Equal("6/9", PT(game, foe));
    }

    [Fact]
    public void Altar_of_Dementia_mills_by_power()
    {
        var game = Start(new Do("P1|Meal"));
        var it = Play(game, "Altar of Dementia", "{2}");
        Count(game, Feed(game), "+1/+1", 2);
        Pay(game, it);
        Assert.Equal((5, 0, 0), (game.P1().Graveyard.Count, On(game, "Meal"), game.P0().Library.Count - 40));
    }

    [Fact]
    public void Maraleaf_Rider_is_blocked_by_the_creature_you_choose()
    {
        var game = Start(new Do("Foe|Food"));
        var it = Play(game, "Maraleaf Rider", "{1}{G}");
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        var bear = Mine(game);
        Assert.False(Offered(game, it));
        Make(game, "Food");
        Pay(game, it);
        Assert.Empty(Tokens(game));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it, bear]);
        Assert.Equal((it, null), (game.State.Object(foe).Blocking, game.State.Object(other).Blocking));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(it));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it]);
        Assert.Null(game.State.Object(foe).Blocking);
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("Mine")]
    public void Troubled_Healer_shields_two_damage_for_a_land(string target)
    {
        var game = Start(new Do(target + "|Forest"));
        var it = Play(game, "Troubled Healer", "{2}{W}");
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game));
        Assert.False(Offered(game, it));
        Land(game, "Forest");
        Pay(game, it);
        int Hurt() => target == "P0" ? 20 - Life(game) : Damage(game, mine);
        for (var i = 1; i <= 2; i++)
        {
            if (target == "P0") Hit(game, foe, P0, 3);
            else Hit(game, foe, mine, 3);
            Assert.Equal((i * 3 - 2, 0), (Hurt(), On(game, "Forest")));
        }
    }

    [Fact]
    public void Marsh_Flitter_swells_over_a_Goblin()
    {
        var game = Start(new Do("Goblin Rogue"));
        var it = Play(game, "Marsh Flitter", "{3}{B}");
        Assert.Equal(("1/1 Black Creature Goblin Rogue; 1/1 Black Creature Goblin Rogue", true), (Made(game), Has(game, it, "Flying")));
        Count(game, it, "+1/+1", 1);
        Pay(game, it);
        Assert.Equal(("4/4", 1), (PT(game, it), Tokens(game).Count));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
        Dies(game, Tokens(game)[0].Id);
        Feed(game);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Sylvan_Safekeeper_hides_a_creature_for_a_land()
    {
        var game = Start(new Do("Foe|Mine|Forest"));
        var it = Play(game, "Sylvan Safekeeper", "{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Lands(game, 2, "Forest");
        Pay(game, it);
        Assert.Equal((true, false, false, 1), (Has(game, mine, "Shroud"), Has(game, foe, "Shroud"), Has(game, it, "Shroud"), On(game, "Forest")));
        Wants(game, "Mine");
        Cast(game, "Giant Growth");
        Assert.Equal("2/2", PT(game, mine));
        Next(game, P1);
        Assert.False(Has(game, mine, "Shroud"));
    }

    [Fact]
    public void Need_for_Speed_hurries_a_creature_for_a_land()
    {
        var game = Start(new Do("Fresh|Forest"));
        var it = Play(game, "Need for Speed", "{R}");
        Lands(game, 2, "Forest");
        var fresh = Cast(game, Creature("Fresh"));
        Assert.False(Attacks(game, fresh));
        Begin(game, Step.Main1);
        Pay(game, it);
        Assert.Equal((true, 1), (Attacks(game, fresh), On(game, "Forest")));
        Next(game, P1);
        Assert.False(Has(game, fresh, "Haste"));
    }

    [Fact]
    public void Maw_of_the_Obzedat_strengthens_your_creatures()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Maw of the Obzedat", "{3}{W}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Feed(game);
        Pay(game, it);
        Assert.Equal(("4/4", "3/3", "2/2", 0), (PT(game, it), PT(game, mine), PT(game, foe), On(game, "Meal")));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Pallid_Mycoderm_breeds_and_eats_Saprolings()
    {
        var game = Start(new Do("Saproling"));
        var it = Play(game, "Pallid Mycoderm", "{3}{W}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "spore"));
        for (var i = 1; i <= 3; i++)
        {
            Assert.False(Offered(game, it, "", "remove"));
            Next(game, P0, Step.Upkeep);
            Assert.Equal(i, Counters(game, it, "spore"));
        }
        Pay(game, it, "", "remove");
        Assert.Equal((0, "1/1 Green Creature Saproling"), (Counters(game, it, "spore"), Made(game)));
        var (both, bear, foe) = (Put(game, Creature("Both") with { Subtypes = ["Fungus", "Saproling"] }, P0), Mine(game), Foe(game, type: "Fungus"));
        var other = Mine(game, "Sprout", type: "Saproling");
        Pay(game, it, "", "sacrifice");
        Assert.Equal(("3/5", "3/3", "2/2", "2/2", "3/3", 0), (PT(game, it), PT(game, both), PT(game, bear), PT(game, foe), PT(game, other), Tokens(game).Count));
        Next(game, P1);
        Assert.Equal("2/4", PT(game, it));
    }

    [Fact]
    public void Nemata_grows_Saprolings_and_strengthens_all_of_them()
    {
        var game = Start(new Do("Saproling"));
        var it = Play(game, "Nemata, Grove Guardian", "{4}{G}{G}");
        Assert.False(Offered(game, it, "", "sacrifice"));
        Pay(game, it, "{2}{G}", "create");
        Pay(game, it, "{2}{G}", "create");
        Assert.Equal("1/1 Green Creature Saproling; 1/1 Green Creature Saproling", Made(game));
        var theirs = Foe(game, type: "Saproling");
        Pay(game, it, "", "sacrifice");
        Assert.Equal(("2/2 Green Creature Saproling", "3/3", "4/5"), (Made(game), PT(game, theirs), PT(game, it)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, theirs));
    }

    [Fact]
    public void Elven_Palisade_blunts_an_attacker_for_a_Forest()
    {
        var game = Start(new Do("Idle|Foe"));
        var it = Play(game, "Elven Palisade", "{G}");
        var (idle, foe) = (Foe(game, "Idle"), Foe(game, power: 4));
        Land(game, "Forest");
        Land(game, "Island");
        Next(game, P1);
        Assert.False(Offered(game, it));
        Attack(game, foe);
        Pay(game, it);
        Assert.Equal(("1/2", "2/2", 0, 1), (PT(game, foe), PT(game, idle), On(game, "Forest"), On(game, "Island")));
        Clash(game);
        Assert.Equal(19, Life(game));
        Next(game, P0);
        Assert.Equal("4/2", PT(game, foe));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(true, 3)]
    [InlineData(false, 4)]
    public void Extruder_asks_for_its_echo_once(bool yes, int lands)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Extruder", "{4}");
        Next(game, P1, Step.Upkeep);
        Next(game, P1);
        var mine = Enumerable.Range(0, lands).Select(_ => Put(game, "Forest")).ToList();
        Next(game, P0, Step.Upkeep);
        Assert.Equal(yes && lands == 4 ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (In(game, it) != Zone.Battlefield)
            return;
        Assert.All(mine, x => Assert.True(Tapped(game, x)));
        Next(game, P1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Extruder")]
    public void Extruder_strengthens_a_creature_for_an_artifact(string food)
    {
        var game = Start(new Do("Foe|" + food));
        var it = Enter(game, "Extruder");
        var foe = Foe(game);
        Put(game, Relic, P0);
        Pay(game, it);
        Assert.Equal((1, 0), (Counters(game, foe), On(game, food)));
    }

    [Fact]
    public void Helm_of_Possession_untapped_in_response_takes_nothing()
    {
        var game = Start(new Do("Foe|Meal"));
        var it = Enter(game, "Helm of Possession");
        var foe = Foe(game);
        Feed(game);
        Pay(game, it, "{2}{T}", settle: false);
        game.Emit(new Untapped(it));
        Settle(game);
        Tap(game, it);
        Assert.Equal((P1, 0), (Whose(game, foe), On(game, "Meal")));
    }

    [Fact]
    public void Drooling_Groodion_works_on_the_one_target_left()
    {
        var game = Start(new Do("Meal|Drooling Groodion"));
        var it = Enter(game, "Drooling Groodion");
        Feed(game);
        Count(game, it, "+1/+1", 3);
        Pay(game, it, "{2}{B}{G}");
        Assert.Equal(("5/4", 0), (PT(game, it), On(game, "Meal")));
    }

    // ---- Siblings of what was mended ------------------------------------------------------------------------

    [Theory]
    [InlineData("Human", false, 1)]
    [InlineData("Human", true, 1)]
    [InlineData("Bear", true, 0)]
    public void Falkenrath_Aristocrat_grows_on_a_Human_token_or_card(string type, bool token, int counters)
    {
        var game = Start(new Do("Meal"));
        var it = Enter(game, "Falkenrath Aristocrat");
        if (token)
            game.CreateToken(new TokenSpec(Name: "Meal", Types: ["Creature"], Subtypes: [type], Power: new Fixed(1), Toughness: new Fixed(1)), P0);
        else
            Feed(game, type);
        Pay(game, it);
        Assert.Equal((counters, true, 0), (Counters(game, it), Has(game, it, "Indestructible"), On(game, "Meal")));
    }

    [Theory]
    [InlineData("Boo", 1)]
    [InlineData("Meal", 0)]
    public void Minsc_throws_Boo_and_draws_for_a_Hamster(string food, int cards)
    {
        var game = Start(new Do(food + "|P1"));
        var it = Enter(game, "Minsc & Boo, Timeless Heroes");
        Assert.Equal(1, On(game, "Boo"));
        Feed(game);
        game.Take(Abilities(game, it).First(x => x.Text.Contains('2')), P0);
        Settle(game);
        Assert.Equal((cards, food == "Boo" ? 19 : 17, 0), (Hand(game), Life(game, P1), On(game, food)));
    }

    [Theory]
    [InlineData("Thrull", 1)]
    [InlineData("Bear", 0)]
    public void Soul_Exchange_strengthens_for_a_Thrull_token(string type, int counters)
    {
        var game = Start(new Do("Dead|Meal"));
        var dead = Bury(game, Creature("Dead"));
        game.CreateToken(new TokenSpec(Name: "Meal", Types: ["Creature"], Subtypes: [type], Power: new Fixed(1), Toughness: new Fixed(1)), P0);
        Cast(game, "Soul Exchange");
        Assert.Equal((Zone.Battlefield, counters), (In(game, dead), Counters(game, dead, "+2/+2")));
    }

    [Fact]
    public void Madcap_Experiment_hurts_for_every_card_it_shows()
    {
        var game = Start();
        var cards = new[] { Top(game, Relic), Top(game, Bear), Top(game, "Island") };
        Cast(game, "Madcap Experiment");
        Assert.Equal((17, "Battlefield,Library,Library"), (Life(game), Zones(game, cards)));
    }

    [Fact]
    public void Daghatar_moves_a_counter_onto_himself()
    {
        var game = Start(new Do("Mine|Daghatar the Adamant"));
        var it = Enter(game, "Daghatar the Adamant");
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 2);
        var had = Counters(game, it);
        Assert.True(Offered(game, it, "{1}{B}{B}"));
        game.Take(Abilities(game, it).First(), P0);
        Settle(game);
        Assert.Equal((1, had + 1), (Counters(game, mine), Counters(game, it)));
    }

    [Fact]
    public void Ulvenwald_Tracker_may_be_what_your_creature_fights()
    {
        var game = Start(new Do("Mine|Ulvenwald Tracker"));
        var it = Enter(game, "Ulvenwald Tracker");
        var mine = Mine(game, toughness: 3);
        Pay(game, it, "{1}{G}{T}");
        Assert.Equal((1, Zone.Graveyard), (Damage(game, mine), In(game, it)));
    }

    [Fact]
    public void Razia_takes_the_damage_meant_for_another()
    {
        var game = Start(new Do("Mine|Razia, Boros Archangel"));
        var it = Enter(game, "Razia, Boros Archangel");
        Count(game, it, "+1/+1", 3);
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game));
        Pay(game, it, "{T}");
        Hit(game, foe, mine, 4);
        Assert.Equal((1, 3), (Damage(game, mine), Damage(game, it)));
    }

    [Fact]
    public void Amy_Rose_strengthens_another_attacker_than_herself()
    {
        var game = Start(new Do("Amy Rose|Mine"));
        var it = Enter(game, "Amy Rose");
        var mine = Mine(game);
        var power = Now(game, it).Power;
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [it, mine]);
        Assert.Equal((power, 2 + power), (Now(game, it).Power, Now(game, mine).Power));
    }
}
