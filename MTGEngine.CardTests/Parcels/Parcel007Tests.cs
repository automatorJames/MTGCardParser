namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 007: abilities paid for by sacrificing a creature, an artifact or a land, often the source itself.</summary>
public sealed class Parcel007Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Robot => Thing("Robot", "{2}", "Artifact", "Creature");

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    /// <summary>A 3/4 to be sacrificed.</summary>
    static ObjectId Feed(Game game, string type = "Bear", string cost = "{1}{G}") => Mine(game, "Meal", 3, 4, type, cost);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Shelve(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Library);

    /// <summary>A land that is tapped: it can be sacrificed but pays for nothing.</summary>
    static ObjectId Land(Game game, string name, PlayerId? of = null)
    {
        var id = Put(game, name, of);
        game.Emit(new Tapped(id));
        return id;
    }

    static void Lands(Game game, int count, string name, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++)
            Land(game, name, of);
    }

    static void Make(Game game, string token, int count = 1, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++)
            game.CreateToken(new TokenSpec(Predefined: token), of ?? P0);
        Settle(game);
    }

    static ObjectId Token(Game game, string name, string type, PlayerId? of = null) => Put(game, Creature(name, 1, 1, type) with { IsToken = true }, of ?? P0);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    /// <summary>What each token of a player is, "2/2 Black Creature Zombie", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static bool Shuffled(Game game, PlayerId? whose = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (whose ?? P0) && x.EffectOf is not null);

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants = "", PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false)
    {
        var agent = new Do(wants, no, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    /// <summary>Declares an attack; whether this creature takes part.</summary>
    static bool Attacks(Game game, ObjectId attacker)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [attacker]);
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

    /// <summary>Goes as far as the declared attack, for what is done before blocks; <see cref="Finish"/> fights it out.</summary>
    static void Charge(Game game, params ObjectId[] attackers)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, attackers);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking));
    }

    static void Finish(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [], blocks);
        game.Emit(new CombatEnded());
    }

    /// <summary>Aims at the one names and pays with the others.</summary>
    sealed class Apart(string aims, string pays, string says = null) : IDecisionMaker
    {
        readonly Do _aims = new(aims, says: says), _pays = new(pays);

        public DecisionResponse Decide(GameState state, Decision decision) => (decision.Prompt is "Sacrifice" or "Choose to pay the cost" ? _pays : _aims).Decide(state, decision);
    }

    static void Untap(Game game, PlayerId player)
    {
        Next(game, player, Step.Untap);
        Combat(game, Step.Untap, []);
    }

    /// <summary>The mana in a pool, "BBG" or "CC".</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x))))) + new string('C', pool.Colorless);
    }

    /// <summary>Makes mana of a source with this much in the pool, nothing using the stack: what is in the pool then, or null if it can't.</summary>
    static string Makes(Game game, ObjectId source, Color? color = null, string mana = "", string text = "add")
    {
        Pool(game, mana);
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        var action = (LegalAction)actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && x.Color == color)
            ?? actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        if (action is not null)
            game.Take(action, P0);
        game.TapsForManaByHand = [];
        if (action is not null)
            Assert.Empty(game.State.Stack);
        return action is null ? null : Pooled(game);
    }

    /// <summary>Whether a destroying blow only taps this creature, and the next one buries it.</summary>
    static bool RegeneratesOnce(Game game, ObjectId by, ObjectId id)
    {
        Hit(game, by, id, 9);
        var lives = In(game, id) == Zone.Battlefield && Tapped(game, id) && Damage(game, id) == 0;
        Hit(game, by, id, 9);
        return lives && In(game, id) == Zone.Graveyard;
    }

    [Fact]
    public void Spawning_Pit_gathers_charges_of_the_dead_and_spawns_by_twos()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Spawning Pit", "{2}");
        Assert.False(Offered(game, it, "", "sacrifice"));
        Feed(game);
        Feed(game);
        Pay(game, it, "", "sacrifice");
        Assert.Equal((1, false), (Counters(game, it, "charge"), Offered(game, it, "{1}", "remove")));
        Pay(game, it, "", "sacrifice");
        Assert.Equal((2, 0), (Counters(game, it, "charge"), On(game, "Meal")));
        Pay(game, it, "{1}", "remove");
        Assert.Equal((0, "2/2 Colorless Artifact Creature Spawn"), (Counters(game, it, "charge"), Made(game)));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Mine")]
    public void Fanatical_Devotion_regenerates_any_creature_once(string aim)
    {
        var game = Start(new Apart(aim, "Meal"));
        var it = Play(game, "Fanatical Devotion", "{2}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Feed(game);
        Pay(game, it);
        Assert.Equal(0, On(game, "Meal"));
        var (aimed, other) = aim == "Foe" ? (foe, mine) : (mine, foe);
        Assert.True(RegeneratesOnce(game, it, aimed));
        Assert.False(RegeneratesOnce(game, it, other));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Mine")]
    public void Dark_Privilege_regenerates_the_creature_it_is_on(string on)
    {
        var game = Start(new Apart(on, "Meal"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Dark Privilege", "{1}{B}");
        var (worn, other) = on == "Foe" ? (foe, mine) : (mine, foe);
        Assert.Equal("3/3 2/2", PTs(game, worn, other));
        Feed(game);
        Pay(game, it);
        Assert.Equal(0, On(game, "Meal"));
        Assert.False(RegeneratesOnce(game, it, other));
        Assert.True(RegeneratesOnce(game, it, worn));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Horror_of_Horrors_regenerates_a_black_creature_for_a_Swamp()
    {
        var game = Start(new Do("Green|Foe"));
        var it = Play(game, "Horror of Horrors", "{3}{B}{B}");
        var green = Mine(game, "Green");
        var swamp = Land(game, "Swamp");
        Assert.False(Offered(game, it));
        var foe = Foe(game, cost: "{B}");
        Dies(game, swamp);
        var forest = Land(game, "Forest");
        Assert.False(Offered(game, it));
        swamp = Land(game, "Swamp");
        Pay(game, it);
        Assert.Equal("Graveyard,Battlefield", Zones(game, swamp, forest));
        Assert.False(RegeneratesOnce(game, it, green));
        Assert.True(RegeneratesOnce(game, it, foe));
    }

    [Fact]
    public void Martyrs_Cause_prevents_the_next_damage_of_a_source_to_a_target()
    {
        var game = Start(new Apart("P0|Foe", "Meal"));
        var it = Play(game, "Martyr's Cause", "{2}{W}");
        var (foe, other, mine) = (Foe(game), Foe(game, "Other"), Mine(game));
        Feed(game);
        Pay(game, it);
        Assert.Equal(0, On(game, "Meal"));
        Hit(game, other, P0, 1);
        Hit(game, foe, mine, 1);
        Assert.Equal((19, 1), (Life(game), Damage(game, mine)));
        Hit(game, foe, P0, 5);
        Assert.Equal(19, Life(game));
        Hit(game, foe, P0, 5);
        Assert.Equal(14, Life(game));
    }

    [Fact]
    public void Martyrs_Cause_lasts_only_this_turn()
    {
        var game = Start(new Apart("P0|Foe", "Meal"));
        var it = Enter(game, "Martyr's Cause");
        var foe = Foe(game);
        Feed(game);
        Pay(game, it);
        Next(game, P1);
        Hit(game, foe, P0, 5);
        Assert.Equal(15, Life(game));
    }

    [Theory]
    [InlineData("Thrull", "6/5")]
    [InlineData("Bear", "5/5")]
    public void Ebon_Praetor_wastes_away_unless_fed_in_its_upkeep(string type, string size)
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Ebon Praetor", "{4}{B}{B}");
        Assert.True(Has(game, it, "FirstStrike") && Has(game, it, "Trample"));
        Feed(game, type);
        Feed(game, type);
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("5/5", false), (PT(game, it), Offered(game, it)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("3/3", 1), (PT(game, it), Counters(game, it, "-2/-2")));
        Pay(game, it);
        Assert.Equal((size, 0, 1, false), (PT(game, it), Counters(game, it, "-2/-2"), On(game, "Meal"), Offered(game, it)));
        Assert.Equal(type == "Thrull" ? 1 : 0, Counters(game, it, "+1/+0"));
        Next(game, P0, Step.Upkeep);
        Assert.True(Offered(game, it));
        Begin(game, Step.Draw);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("Human", "5/2", 15)]
    [InlineData("Bear", "4/1", 16)]
    public void Falkenrath_Aristocrat_is_indestructible_for_a_creature_and_grows_for_a_Human(string type, string size, int life)
    {
        var game = Start(new Do("Meal"));
        var it = Cast(game, "Falkenrath Aristocrat");
        Feed(game, type);
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
        Pay(game, it);
        Assert.Equal((size, 0), (PT(game, it), On(game, "Meal")));
        Hit(game, it, it, 7);
        Fight(game, [it], (Foe(game), it));
        Assert.Equal((Zone.Battlefield, life), (In(game, it), Life(game, P1)));
        Next(game, P1);
        Hit(game, it, it, 7);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(2, 2, 3)]
    [InlineData(-2, 0, 1)]
    public void Greater_Good_draws_the_power_it_had_and_discards_three(int counters, int hand, int discarded)
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Greater Good", "{2}{G}{G}");
        Assert.False(Offered(game, it));
        Count(game, Feed(game), counters > 0 ? "+1/+1" : "-1/-1", Math.Abs(counters));
        var library = Library(game);
        Pay(game, it);
        Assert.Equal((hand, hand + discarded, discarded + 1), (Hand(game), library - Library(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Heroes for Hire", "{3}{R}{R}", "Shock")]
    [InlineData("Heroes for Hire", "{3}{R}{R}", "Mountain")]
    [InlineData("Professional Face-Breaker", "{2}{R}", "Shock")]
    [InlineData("Professional Face-Breaker", "{2}{R}", "Mountain")]
    public void Heroes_for_Hire_and_Professional_Face_Breaker_lend_the_top_card_for_a_Treasure(string name, string mana, string top)
    {
        var game = Start(new Do("Treasure"));
        var it = Play(game, name, mana);
        if (name == "Heroes for Hire")
            Assert.Equal(("Colorless Artifact Treasure; Colorless Artifact Treasure; Colorless Artifact Treasure"), Made(game));
        else
        {
            Assert.Empty(Tokens(game));
            Assert.False(Offered(game, it));
            Make(game, "Treasure");
        }
        var treasures = Tokens(game).Count;
        var card = Top(game, top);
        Pay(game, it);
        Assert.Equal((Zone.Exile, treasures - 1), (In(game, card), Tokens(game).Count));
        Assert.True(CanCast(game, card) && !CanCast(game, card, P1));
        Next(game, P1);
        Assert.False(CanCast(game, card));
        Next(game, P0);
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Professional_Face_Breaker_makes_one_Treasure_for_all_that_hit()
    {
        var game = Start();
        var it = Enter(game, "Professional Face-Breaker");
        var (mine, blocked) = (Mine(game), Mine(game, "Blocked"));
        Assert.True(Has(game, it, "Menace"));
        Fight(game, [blocked], (Foe(game), blocked));
        Assert.Empty(Tokens(game));
        Fight(game, [it, mine]);
        Assert.Equal((16, "Colorless Artifact Treasure"), (Life(game, P1), Made(game)));
    }

    [Theory]
    [InlineData("Goblin")]
    [InlineData("Sling-Gang Lieutenant")]
    public void Sling_Gang_Lieutenant_slings_any_Goblin_at_a_player(string food)
    {
        var game = Start(new Do("P1|" + food));
        var it = Play(game, "Sling-Gang Lieutenant", "{3}{B}");
        Assert.Equal("1/1 Red Creature Goblin; 1/1 Red Creature Goblin", Made(game));
        Feed(game);
        Pay(game, it);
        Assert.Equal((19, 21, 1), (Life(game, P1), Life(game), On(game, "Meal")));
        Assert.Equal((food == "Goblin" ? Zone.Battlefield : Zone.Graveyard, food == "Goblin" ? 1 : 2), (In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Clickslither_eats_Goblins_to_grow_and_trample()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Clickslither", "{1}{R}{R}{R}");
        Feed(game);
        Assert.Equal((true, false, false), (Has(game, it, "Haste"), Has(game, it, "Trample"), Offered(game, it)));
        Feed(game, "Goblin");
        Feed(game, "Goblin");
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(("7/7", true, 1), (PT(game, it), Has(game, it, "Trample"), On(game, "Meal")));
        Fight(game, [it], (Foe(game), it));
        Assert.Equal(15, Life(game, P1));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, it), Has(game, it, "Trample")));
    }

    [Fact]
    public void Mushroom_Watchdogs_grow_on_Food_and_are_vigilant_for_the_turn()
    {
        var game = Start(new Do("Food"));
        var it = Play(game, "Mushroom Watchdogs", "{1}{G}");
        Put(game, Relic, P0);
        Assert.False(Offered(game, it));
        Make(game, "Food");
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal(("3/3", 1, true, 0), (PT(game, it), Counters(game, it), Has(game, it, "Vigilance"), On(game, "Food")));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, it), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("", true, Zone.Graveyard, 20)]
    [InlineData("{1}", true, Zone.Graveyard, 18)]
    [InlineData("{1}", false, Zone.Graveyard, 20)]
    public void Vodalian_Hexcatcher_flashes_in_and_counters_unless_one_is_paid(string mana, bool pays, Zone after, int life)
    {
        var game = Start(new Do("Meal"), new Do("P0", yes: pays));
        Next(game, P1);
        var it = Play(game, "Vodalian Hexcatcher", "{1}{U}");
        var (fish, foe) = (Feed(game, "Merfolk"), Foe(game, type: "Merfolk"));
        Assert.Equal("4/5 1/1 2/2", PTs(game, fish, it, foe));
        Cast(game, Creature("Beast"), P1, settle: false);
        Assert.False(Offered(game, it));
        game.ResolveStack();
        var shock = Cast(game, "Shock", P1, settle: false);
        Pool(game, mana, P1);
        Pay(game, it);
        Assert.Equal((after, life, 0, life == 18 ? 0 : 1), (In(game, shock), Life(game), On(game, "Meal"), game.Log.OfType<Countered>().Count()));
        Assert.Equal(pays ? 0 : 1, game.P1().Pool.Total);
    }

    [Fact]
    public void Black_Carriage_untaps_only_for_a_creature_in_its_upkeep()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Black Carriage", "{3}{B}{B}");
        var mine = Mine(game);
        Assert.True(Has(game, it, "Trample"));
        Feed(game);
        Feed(game);
        Assert.False(Offered(game, it));
        game.Emit(new Tapped(it));
        game.Emit(new Tapped(mine));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Untap(game, P0);
        Assert.Equal((true, false), (Tapped(game, it), Tapped(game, mine)));
        Begin(game, Step.Upkeep);
        Pay(game, it);
        Assert.Equal((false, 1, true), (Tapped(game, it), On(game, "Meal"), Offered(game, it)));
    }

    [Fact]
    public void Knight_of_the_Last_Breath_makes_Spirits_of_others_and_of_itself()
    {
        var game = Start(new Do("Spirit|Meal"));
        var it = Play(game, "Knight of the Last Breath", "{5}{W}{B}");
        Make(game, "Clue");
        Token(game, "Spirit", "Spirit");
        Assert.False(Offered(game, it, "{3}"));
        foreach (var token in Tokens(game))
            game.MoveToZone(token.Id, Zone.Exile);
        Feed(game);
        Pay(game, it, "{3}");
        const string spirit = "1/1 White Black Creature Spirit";
        Assert.Equal((spirit, true, 0), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), On(game, "Meal")));
        Dies(game, it);
        Assert.Equal(string.Join("; ", Enumerable.Repeat(spirit, 4)), Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData("Food")]
    [InlineData("Meal")]
    [InlineData("Idol")]
    public void Gluttonous_Troll_eats_what_is_no_land(string food)
    {
        var game = Start(new Do(food));
        var it = Play(game, "Gluttonous Troll", "{2}{B}{G}");
        Assert.Equal(("Colorless Artifact Food", "", true), (Made(game), Made(game, P1), Has(game, it, "Trample")));
        if (food != "Food")
        {
            Dies(game, Tokens(game)[0].Id);
            Land(game, "Forest");
            Assert.False(Offered(game, it, "{1}{G}"));
            _ = food == "Idol" ? Put(game, Idol, P0) : Feed(game);
        }
        Pay(game, it, "{1}{G}");
        Assert.Equal(("5/5", 0), (PT(game, it), On(game, food)));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Magmaw")]
    [InlineData("Idol")]
    public void Magmaw_throws_what_is_no_land_even_itself(string food)
    {
        var game = Start(new Do("Foe|Forest|" + food));
        var it = Play(game, "Magmaw", "{3}{R}{R}");
        var foe = Foe(game);
        Land(game, "Forest");
        Put(game, Idol, P0);
        Pay(game, it, "{1}");
        Assert.Equal((1, 1, 0), (Damage(game, foe), On(game, "Forest"), On(game, food)));
        if (food == "Idol")
        {
            Wants(game, "P1|Magmaw");
            Pay(game, it, "{1}");
            Assert.Equal((19, Zone.Graveyard), (Life(game, P1), In(game, it)));
        }
    }

    [Theory]
    [InlineData("Forest")]
    [InlineData("Infernal Tribute")]
    [InlineData("Meal")]
    public void Infernal_Tribute_draws_for_any_permanent_that_is_no_token(string food)
    {
        var game = Start(new Do("Clue|" + food));
        var it = Play(game, "Infernal Tribute", "{B}{B}{B}");
        Make(game, "Clue");
        Land(game, "Forest");
        Feed(game);
        Pay(game, it, "{2}");
        Assert.Equal((1, 1, 0), (Hand(game), On(game, "Clue"), On(game, food)));
        Assert.Equal(food == "Infernal Tribute" ? 2 : 1, On(game, "Forest") + On(game, "Meal"));
    }

    [Fact]
    public void Ooze_Garden_grows_an_Ooze_as_large_as_the_power_it_was_given()
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Ooze Garden", "{1}{G}");
        Mine(game, "Slime", type: "Ooze");
        Assert.False(Offered(game, it, "{1}{G}"));
        Count(game, Feed(game), "+1/+1", 2);
        OnlyAsASorcery(game, it, "{1}{G}");
        Pay(game, it, "{1}{G}");
        Assert.Equal(("5/5 Green Creature Ooze", 1), (Made(game), On(game, "Slime")));
        Assert.False(Offered(game, it, "{1}{G}"));
    }

    [Fact]
    public void Korozda_Guildmage_intimidates_and_makes_Saprolings_of_toughness()
    {
        var game = Start(new Apart("Mine", "Meal"));
        var it = Play(game, "Korozda Guildmage", "{B}{G}");
        var mine = Mine(game, cost: "{W}");
        Pay(game, it, "{1}{B}{G}", "intimidate");
        Assert.Equal("3/3", PT(game, mine));
        Assert.False(Blocks(game, mine, Foe(game)));
        Assert.True(Blocks(game, mine, Foe(game, "White", cost: "{W}")));
        Begin(game, Step.Main2);
        Feed(game);
        Pay(game, it, "{2}{B}{G}", "saproling");
        Assert.Equal((string.Join("; ", Enumerable.Repeat("1/1 Green Creature Saproling", 4)), 0), (Made(game), On(game, "Meal")));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        foreach (var id in new[] { it, mine })
            Dies(game, id);
        Assert.False(Offered(game, Enter(game, "Ooze Garden"), "{2}{B}{G}", "saproling"));
    }

    [Fact]
    public void Korozda_Guildmage_wants_no_token_and_can_go_itself()
    {
        var game = Start(new Do("Saproling|Korozda Guildmage"));
        var it = Enter(game, "Korozda Guildmage");
        Token(game, "Saproling", "Saproling");
        Pay(game, it, "{2}{B}{G}", "saproling");
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{B}{U}", "Relic")]
    [InlineData("{W}{U}", "Thopter Foundry")]
    public void Thopter_Foundry_turns_artifacts_even_itself_into_Thopters(string mana, string food)
    {
        var game = Start(new Do("Clue|" + food));
        var it = Play(game, "Thopter Foundry", mana);
        Put(game, Relic, P0);
        Make(game, "Clue");
        Pay(game, it, "{1}");
        Assert.Equal(("1/1 Blue Artifact Creature Thopter; Colorless Artifact Clue", 21, 0), (Made(game), Life(game), On(game, food)));
        Assert.Contains(Tokens(game), x => Has(game, x.Id, "Flying"));
    }

    [Theory]
    [InlineData("Robot", "two treasure", "Colorless Artifact Treasure; Colorless Artifact Treasure")]
    [InlineData("Relic", "construct", "1/1 Colorless Artifact Creature Construct; 1/1 Colorless Artifact Creature Construct")]
    public void Jan_Jansen_swaps_artifact_creatures_and_other_artifacts(string food, string text, string made)
    {
        var game = Start(new Do(food));
        var it = Play(game, "Jan Jansen, Chaos Crafter", "{R}{W}{B}");
        Assert.True(Has(game, it, "Haste"));
        Feed(game);
        Put(game, food == "Robot" ? Relic : Robot, P0);
        Assert.False(Offered(game, it, "", text));
        Put(game, food == "Robot" ? Robot : Relic, P0);
        Pay(game, it, "{T}", text);
        Assert.Equal((made, 0), (Made(game), On(game, food)));
    }

    [Fact]
    public void Barrage_Tyrant_hurls_another_colorless_creature()
    {
        var game = Start(new Do("P1|Meal"));
        var it = Play(game, "Barrage Tyrant", "{4}{R}");
        Assert.Equal("5/3 Colorless Creature Eldrazi", Looks(game, it));
        Mine(game);
        Assert.False(Offered(game, it, "{2}{R}"));
        Count(game, Feed(game, cost: "{2}"), "+1/+1", 1);
        Pay(game, it, "{2}{R}");
        Assert.Equal((16, 0, it), (Life(game, P1), On(game, "Meal"), game.Log.OfType<DamageDealt>().Last().Source));
    }

    [Fact]
    public void Blood_Chin_Fanatic_drains_the_power_of_another_Warrior()
    {
        var game = Start(new Do("P1|Meal"));
        var it = Play(game, "Blood-Chin Fanatic", "{1}{B}{B}");
        Mine(game);
        Assert.False(Offered(game, it, "{1}{B}"));
        Count(game, Feed(game, "Warrior"), "+1/+1", 2);
        Pay(game, it, "{1}{B}");
        Assert.Equal((15, 25, 0), (Life(game, P1), Life(game), On(game, "Meal")));
    }

    [Fact]
    public void Airdrop_Condor_drops_Goblins()
    {
        var game = Start(new Do("Foe|Meal"));
        var it = Play(game, "Airdrop Condor", "{4}{R}");
        var foe = Foe(game, toughness: 9);
        Mine(game);
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it, "{1}{R}")));
        Count(game, Feed(game, "Goblin"), "+1/+1", 1);
        Pay(game, it, "{1}{R}");
        Assert.Equal((4, 0), (Damage(game, foe), On(game, "Meal")));
    }

    [Theory]
    [InlineData("Sunstone", "{3}", "{2}", "Snow-Covered Forest", "Forest")]
    [InlineData("Glacial Crevasses", "{2}{R}", "", "Snow-Covered Mountain", "Mountain|Snow-Covered Forest")]
    public void Sunstone_and_Glacial_Crevasses_prevent_all_combat_damage_for_snow(string name, string mana, string cost, string snow, string others)
    {
        var game = Start();
        var it = Play(game, name, mana);
        foreach (var land in others.Split('|'))
            Land(game, land);
        Assert.False(Offered(game, it, cost));
        var given = Land(game, snow);
        Pay(game, it, cost);
        Assert.Equal(Zone.Graveyard, In(game, given));
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Fight(game, [mine, other], (foe, mine));
        Assert.Equal((20, 0, 0), (Life(game, P1), Damage(game, mine), Damage(game, foe)));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(19, Life(game, P1));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("Rune-Brand Juggler")]
    public void Rune_Brand_Juggler_suspects_one_and_burns_a_suspect(string suspect)
    {
        var game = Start(new Do("Big|" + suspect));
        var (mine, foe) = (Mine(game), Foe(game, "Big", 6, 6));
        var it = Play(game, "Rune-Brand Juggler", "{B}{R}");
        var (marked, other) = suspect == "Mine" ? (mine, it) : (it, mine);
        Assert.Equal((true, false, false), (Has(game, marked, "Menace"), Has(game, other, "Menace"), Has(game, foe, "Menace")));
        Next(game, P1);
        Assert.False(Blocks(game, foe, marked));
        Assert.True(Blocks(game, foe, other));
        Next(game, P0);
        Pay(game, it, "{3}{B}{R}");
        Assert.Equal(("1/1", Zone.Graveyard, Zone.Battlefield), (PT(game, foe), In(game, marked), In(game, other)));
        Next(game, P1);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Fact]
    public void Rune_Brand_Juggler_may_suspect_nobody_and_then_has_nothing_to_give()
    {
        var game = Start(new Do(few: true));
        Mine(game);
        var it = Play(game, "Rune-Brand Juggler", "{B}{R}");
        Foe(game);
        Assert.Equal((false, false), (Has(game, it, "Menace"), Offered(game, it, "{3}{B}{R}")));
    }

    [Fact]
    public void Sophia_brings_Tiny_who_finds_Food_and_Clues_that_feed_Dogs()
    {
        var game = Start(new Do("Food"));
        var it = Play(game, "Sophia, Dogged Detective", "{1}{G}{W}{U}");
        var tiny = Assert.Single(Tokens(game));
        Assert.Equal(("Tiny", "2/2 Green Creature Detective Dog", true, true), (tiny.Card.Name, Looks(game, tiny.Id), Has(game, tiny.Id, "Trample"), Now(game, tiny.Id).Supertypes.Contains("Legendary")));
        var (dog, foe, bear) = (Mine(game, "Hound", type: "Dog"), Foe(game, type: "Dog"), Mine(game));
        Put(game, Relic, P0);
        Assert.False(Offered(game, it, "{1}"));
        Fight(game, [bear]);
        Assert.Single(Tokens(game));
        Fight(game, [tiny.Id, dog]);
        Assert.Equal((2, 2), (On(game, "Food"), On(game, "Clue")));
        Pay(game, it, "{1}");
        Assert.Equal(("3/3 3/3 2/2 2/2 3/4", 1, 2), (PTs(game, tiny.Id, dog, foe, bear, it), On(game, "Food"), On(game, "Clue")));
    }

    [Theory]
    [InlineData("Meal")]
    [InlineData("Thelonite Monk")]
    public void Thelonite_Monk_makes_a_land_a_Forest_for_good(string food)
    {
        var game = Start(new Do("Dust Bowl|" + food));
        var it = Play(game, "Thelonite Monk", "{2}{G}{G}");
        var land = Put(game, "Dust Bowl", P1);
        Mine(game, "White", cost: "{W}");
        Feed(game);
        Pay(game, it, "{T}");
        Assert.Equal(("Colorless Land Forest", "G", 0, 1), (Looks(game, land), TapsFor(game, land), On(game, food), On(game, "White")));
        Assert.Empty(Abilities(game, land, P1));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(("Colorless Land Forest", "G"), (Looks(game, land), TapsFor(game, land)));
    }

    [Fact]
    public void Whiteout_grounds_what_flies_now_and_comes_back_for_a_snow_land()
    {
        var game = Start();
        var (mine, foe) = (Put(game, "Aetherjacket"), Put(game, "Aetherjacket", P1));
        var it = Play(game, "Whiteout", "{1}{G}");
        var late = Put(game, "Aetherjacket");
        Assert.Equal((false, false, true), (Has(game, mine, "Flying"), Has(game, foe, "Flying"), Has(game, late, "Flying")));
        Next(game, P1);
        Assert.True(Has(game, mine, "Flying") && Has(game, foe, "Flying"));
        Land(game, "Forest");
        Assert.False(Offered(game, it));
        var snow = Land(game, "Snow-Covered Forest");
        Pay(game, it);
        Assert.Equal("Hand,Graveyard", Zones(game, it, snow));
        Land(game, "Snow-Covered Forest");
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("", 18)]
    [InlineData("{2}{R}", 16)]
    [InlineData("{4}{R}{R}", 14)]
    [InlineData("{2}{G}", 18)]
    public void Heroism_stops_red_attackers_whose_controller_does_not_pay_for_each(string mana, int life)
    {
        var game = Start(new Do("Meal"));
        var it = Play(game, "Heroism", "{2}{W}");
        Feed(game);
        Assert.False(Offered(game, it));
        Feed(game, cost: "{W}");
        var foes = new[] { Foe(game, "Red", cost: "{R}"), Foe(game, "Ruddy", cost: "{R}"), Foe(game) };
        Next(game, P1);
        Charge(game, foes);
        Pool(game, mana, P1);
        Pay(game, it);
        Assert.Equal((1, mana == "{2}{G}" ? 3 : 0), (On(game, "Meal"), game.P1().Pool.Total));
        Finish(game);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Drowner_of_Hope_taps_creatures_for_Scions_that_also_make_mana()
    {
        var game = Start(new Do("Foe|Eldrazi Scion"));
        var it = Play(game, "Drowner of Hope", "{5}{U}");
        const string scion = "1/1 Colorless Creature Eldrazi Scion";
        Assert.Equal(("5/5 Colorless Creature Eldrazi", $"{scion}; {scion}"), (Looks(game, it), Made(game)));
        var foe = Foe(game);
        Pay(game, it);
        Assert.Equal((true, 1), (Tapped(game, foe), Tokens(game).Count));
        Assert.Equal("C", Makes(game, Tokens(game)[0].Id));
        Settle(game);
        Assert.Equal((0, false), (Tokens(game).Count, Offered(game, it)));
    }

    [Fact]
    public void Bloodfire_Infusion_burns_every_creature_with_the_power_it_gave()
    {
        var game = Start(new Do("Foe|Meal"));
        var foe = Foe(game, toughness: 9);
        var aura = Put(game, "Bloodfire Infusion", P0, Zone.Hand);
        Assert.False(Castable(game, aura, "{2}{R}"));
        var meal = Feed(game);
        var it = Play(game, "Bloodfire Infusion", "{2}{R}");
        var mine = Mine(game, toughness: 9);
        Count(game, meal, "+1/+1", 1);
        Pay(game, it, "{R}");
        Assert.Equal((4, 4, 20, "Graveyard,Graveyard"), (Damage(game, foe), Damage(game, mine), Life(game, P1), Zones(game, meal, it)));
        Assert.All(game.Log.OfType<DamageDealt>(), x => Assert.Equal(it, x.Source));
    }

    [Fact]
    public void Betrothed_of_Fire_burns_untapped_creatures_and_at_last_its_own()
    {
        var game = Start(new Apart("Mine", "Meal"));
        var mine = Mine(game);
        var it = Play(game, "Betrothed of Fire", "{1}{R}");
        var (meal, other, foe) = (Feed(game), Mine(game, "Other"), Foe(game));
        Pay(game, it, "", "untapped creature");
        Assert.Equal(("4/2 2/2", Zone.Graveyard), (PTs(game, mine, other), In(game, meal)));
        game.Emit(new Tapped(mine));
        game.Emit(new Tapped(other));
        Assert.False(Offered(game, it, "", "untapped creature"));
        Pay(game, it, "", "sacrifice enchanted");
        var late = Mine(game, "Late");
        Assert.Equal(("4/2 2/2 2/2", "Graveyard,Graveyard"), (PTs(game, other, foe, late), Zones(game, mine, it)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, other));
    }

    [Fact]
    public void Betrothed_of_Fire_on_anothers_creature_cannot_give_that_one()
    {
        var game = Start(new Apart("Foe", "Meal"));
        var foe = Foe(game);
        var it = Play(game, "Betrothed of Fire", "{1}{R}");
        Assert.False(Offered(game, it) || Offered(game, it, by: P1));
        Feed(game);
        Pay(game, it, "", "untapped creature");
        Assert.Equal("4/2", PT(game, foe));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Scrap_Welder_trades_an_artifact_for_a_cheaper_buried_one()
    {
        var game = Start(new Do("Equal|Cheap|Fodder"));
        var it = Play(game, "Scrap Welder", "{2}{R}");
        Put(game, Robot with { Name = "Fodder", ManaCost = ManaCost.Parse("{3}") }, P0);
        var equal = Bury(game, Robot with { Name = "Equal", ManaCost = ManaCost.Parse("{3}") });
        Bury(game, Bear);
        Assert.False(Offered(game, it));
        var cheap = Bury(game, Robot with { Name = "Cheap" });
        Pay(game, it, "{T}");
        Assert.Equal(("Graveyard,Battlefield", 0, true), (Zones(game, equal, cheap), On(game, "Fodder"), Has(game, cheap, "Haste")));
        Next(game, P1);
        Assert.False(Has(game, cheap, "Haste"));
    }

    [Theory]
    [InlineData("Wall")]
    [InlineData("Portcullis Vine")]
    public void Portcullis_Vine_draws_for_a_defender_even_itself(string food)
    {
        var game = Start(new Do("Meal|" + food));
        var it = Play(game, "Portcullis Vine", "{G}");
        Assert.True(Has(game, it, "Defender") && !Attacks(game, it));
        Feed(game);
        Put(game, Named("Portcullis Vine") with { Name = "Wall" }, P0);
        Begin(game, Step.Main1);
        Pay(game, it, "{2}{T}");
        Assert.Equal((1, 1, 0), (Hand(game), On(game, "Meal"), On(game, food)));
    }

    [Fact]
    public void Flamewright_builds_defenders_and_burns_with_them()
    {
        var game = Start(new Do("P1|Construct"));
        var it = Play(game, "Flamewright", "{R}{W}");
        Feed(game);
        Assert.False(Offered(game, it, "", "sacrifice"));
        Pay(game, it, "{1}{T}", "create");
        Assert.Equal(("1/1 Colorless Artifact Creature Construct", true), (Made(game), Has(game, Tokens(game)[0].Id, "Defender")));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "sacrifice");
        Assert.Equal((19, 0, 1), (Life(game, P1), Tokens(game).Count, On(game, "Meal")));
    }

    [Fact]
    public void Towering_Titan_is_as_large_as_the_others_are_tough_and_all_trample_for_a_defender()
    {
        var game = Start(new Do("Wall"));
        var (mine, foe) = (Mine(game, toughness: 3), Foe(game, toughness: 7));
        Put(game, Named("Portcullis Vine") with { Name = "Wall" }, P0);
        var it = Play(game, "Towering Titan", "{4}{G}{G}");
        Assert.Equal(("6/6", 6), (PT(game, it), Counters(game, it)));
        Pay(game, it);
        var late = Mine(game, "Late");
        Assert.Equal((0, "6/6", false), (On(game, "Wall"), PT(game, it), Offered(game, it)));
        Assert.Equal((true, true, true, false), (Has(game, it, "Trample"), Has(game, mine, "Trample"), Has(game, foe, "Trample"), Has(game, late, "Trample")));
        Next(game, P1);
        Assert.False(Has(game, it, "Trample"));
    }

    [Fact]
    public void Bubbling_Cauldron_boils_any_creature_or_the_Newt()
    {
        var game = Start(new Do("Meal|Festering Newt"));
        var it = Play(game, "Bubbling Cauldron", "{2}");
        Feed(game);
        Assert.False(Offered(game, it, "{1}", "festering newt"));
        Pay(game, it, "{1}{T}", "you gain 4 life");
        Assert.Equal((24, 20, 0), (Life(game), Life(game, P1), On(game, "Meal")));
        game.Emit(new Untapped(it));
        Feed(game);
        Put(game, "Festering Newt");
        Pay(game, it, "{1}{T}", "festering newt");
        Assert.Equal((28, 16, 1, 0), (Life(game), Life(game, P1), On(game, "Meal"), On(game, "Festering Newt")));
    }

    [Fact]
    public void Jungle_Patrol_builds_Wood_and_burns_it()
    {
        var game = Start(new Do("Wood"));
        var it = Play(game, "Jungle Patrol", "{3}{G}");
        Mine(game, "Wood");
        Assert.Null(Makes(game, it));
        Pay(game, it, "{1}{G}{T}", "create");
        var wood = Assert.Single(Tokens(game));
        Assert.Equal(("Wood", "0/1 Green Creature Wall", true), (wood.Card.Name, Looks(game, wood.Id), Has(game, wood.Id, "Defender")));
        Assert.Equal("R", Makes(game, it));
        Assert.Equal((0, 1), (Tokens(game).Count, On(game, "Wood")));
    }

    [Fact]
    public void Doom_Cannon_shoots_creatures_of_the_chosen_type()
    {
        var game = Start(new Do("P1|Meal", says: "Goblin"));
        var it = Play(game, "Doom Cannon", "{6}");
        Feed(game);
        Assert.False(Offered(game, it, "{3}"));
        Feed(game, "Goblin");
        Pay(game, it, "{3}{T}");
        Assert.Equal((17, 1), (Life(game, P1), On(game, "Meal")));
    }

    [Fact]
    public void Etchings_of_the_Chosen_lift_a_type_and_shield_anyone_for_one()
    {
        var game = Start(new Do("Mine|Meal", says: "Goblin"));
        var it = Play(game, "Etchings of the Chosen", "{1}{W}{B}");
        var (mine, foe) = (Mine(game), Foe(game, type: "Goblin"));
        Assert.False(Offered(game, it, "{1}"));
        var meal = Feed(game, "Goblin");
        Assert.Equal("4/5 2/2 2/2", PTs(game, meal, mine, foe));
        Pay(game, it, "{1}");
        Hit(game, it, mine, 5);
        Assert.Equal("Graveyard,Battlefield", Zones(game, meal, mine));
        Next(game, P1);
        Hit(game, it, mine, 5);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData("Meal", "BBB")]
    [InlineData("Robot", "BB")]
    [InlineData("Soldevi Adnate", "BB")]
    public void Soldevi_Adnate_makes_the_mana_value_of_what_it_gives(string food, string made)
    {
        var game = Start(new Do("Green|" + food));
        var it = Play(game, "Soldevi Adnate", "{1}{B}");
        Mine(game, "Green");
        Feed(game, cost: "{2}{B}");
        Put(game, Robot, P0);
        Assert.Equal(made, Makes(game, it));
        Assert.Equal((0, 1), (On(game, food), On(game, "Green")));
    }

    [Theory]
    [InlineData("{R}", 3, 19)]
    [InlineData("{W}", 5, 18)]
    public void Freyalise_Supplicant_deals_half_the_power_rounded_down(string cost, int power, int life)
    {
        var game = Start(new Do("P1|Meal"));
        var it = Play(game, "Freyalise Supplicant", "{1}{G}");
        Mine(game);
        Assert.False(Offered(game, it));
        Mine(game, "Meal", power, 4, cost: cost);
        Pay(game, it, "{T}");
        Assert.Equal((life, 0), (Life(game, P1), On(game, "Meal")));
    }

    [Fact]
    public void Trap_Digger_springs_its_trap_on_an_attacker_on_foot()
    {
        var game = Start(new Apart("Plains|Aetherjacket|Foe", "Forest"));
        var it = Play(game, "Trap Digger", "{3}{W}");
        Land(game, "Plains", P1);
        var (forest, other) = (Land(game, "Forest"), Land(game, "Swamp"));
        Wants(game, "Plains|Forest");
        Pay(game, it, "{2}{W}{T}", "trap counter on target");
        Assert.Equal((1, 0), (Counters(game, forest, "trap"), Counters(game, other, "trap")));
        var (foe, idle, flyer) = (Foe(game, toughness: 9), Foe(game, "Idle"), Put(game, "Aetherjacket", P1));
        Wants(game, "Idle|Aetherjacket|Foe");
        Next(game, P1);
        Assert.False(Offered(game, it, "", "sacrifice"));
        Charge(game, flyer);
        Assert.False(Offered(game, it, "", "sacrifice"));
        game.Emit(new CombatEnded());
        Charge(game, foe);
        Pay(game, it, "", "sacrifice");
        Assert.Equal((3, "Graveyard,Battlefield", false), (Damage(game, foe), Zones(game, forest, other), Offered(game, it, "", "sacrifice")));
    }

    [Fact]
    public void Grove_of_the_Guardian_wakes_with_two_creatures_however_new()
    {
        var game = Start();
        var a = Cast(game, Creature("New"));
        var it = PlayLand(game, "Grove of the Guardian");
        Assert.Equal("C", TapsFor(game, it));
        Foe(game);
        Assert.False(Offered(game, it, "{3}{G}{W}"));
        var b = Cast(game, Creature("Newer"));
        Pay(game, it, "{3}{G}{W}{T}");
        Assert.Equal((true, true, Zone.Graveyard, "8/8 White Green Creature Elemental"), (Tapped(game, a), Tapped(game, b), In(game, it), Made(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Vigilance"));
    }

    [Fact]
    public void Spiral_into_Solitude_holds_a_creature_and_exiles_it_for_a_blight()
    {
        var game = Start(new Apart("Foe", "Frail"));
        var foe = Foe(game);
        var it = Play(game, "Spiral into Solitude", "{1}{W}");
        Assert.False(Offered(game, it, "{1}{W}"));
        var (mine, frail) = (Mine(game), Mine(game, "Frail", 1, 1));
        Assert.False(Blocks(game, mine, foe));
        Next(game, P1);
        Assert.False(Attacks(game, foe));
        Wants(game, "Frail");
        Pay(game, it, "{1}{W}");
        Assert.Equal(("Exile,Graveyard,Graveyard", "2/2"), (Zones(game, foe, it, frail), PT(game, mine)));
    }

    [Fact]
    public void Kaleidostone_draws_and_gives_all_five_colors()
    {
        var game = Start();
        var it = Play(game, "Kaleidostone", "{2}");
        Assert.Equal((1, null), (Hand(game), Makes(game, it, mana: "{4}")));
        Assert.Equal(("WUBRG", Zone.Graveyard), (Makes(game, it, mana: "{5}"), In(game, it)));
    }

    [Fact]
    public void Blood_Fountain_bleeds_and_returns_two_creatures()
    {
        var game = Start(new Do("Relic|Foe|A|B"));
        var it = Play(game, "Blood Fountain", "{B}");
        var blood = Assert.Single(Tokens(game));
        Assert.Equal("Colorless Artifact Blood", Looks(game, blood.Id));
        Assert.False(Offered(game, blood.Id, "{1}"));
        var held = Put(game, Relic, P0, Zone.Hand);
        Pay(game, blood.Id, "{1}{T}");
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, held), Hand(game), Tokens(game).Count));
        var cards = new[] { Bury(game, Creature("A")), Bury(game, Creature("B")), Bury(game, Creature("C")), Bury(game, Creature("Foe"), P1) };
        Pay(game, it, "{3}{B}{T}");
        Assert.Equal(("Hand,Hand,Graveyard,Graveyard", Zone.Graveyard), (Zones(game, cards), In(game, it)));
    }

    [Fact]
    public void Blood_Fountain_may_return_one_or_none()
    {
        var game = Start(new Do("A", few: true));
        var it = Enter(game, "Blood Fountain");
        var second = Enter(game, "Blood Fountain");
        var (a, b) = (Bury(game, Creature("A")), Bury(game, Creature("B")));
        Pay(game, it, "{3}{B}{T}");
        Assert.Equal("Hand,Graveyard", Zones(game, a, b));
        Pay(game, second, "{3}{B}{T}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, second), In(game, b)));
    }

    /// <summary>The colored mana of a land pays for the one kind of spell and not for the other, its colorless mana for either.</summary>
    static void PaysFor(Game game, ObjectId land, CardDefinition right, CardDefinition wrong)
    {
        game.Emit(new Untapped(land));
        var cards = new[] { right, wrong, wrong with { ManaCost = ManaCost.Parse("{1}") } }.Select(x => Put(game, x, P0, Zone.Hand)).ToArray();
        Assert.Equal((true, false, true), (Castable(game, cards[0], ""), Castable(game, cards[1], ""), Castable(game, cards[2], "")));
        foreach (var card in cards)
            game.MoveToZone(card, Zone.Exile);
    }

    [Fact]
    public void Ally_Encampment_pays_for_Allies_and_brings_one_home()
    {
        var game = Start(new Do("Bear|Foe|Friend"));
        var it = PlayLand(game, "Ally Encampment");
        Assert.Equal("C", TapsFor(game, it));
        PaysFor(game, it, Creature("Ally", type: "Ally", cost: "{R}"), Creature("Bear", cost: "{R}"));
        PaysFor(game, it, Creature("Ally", type: "Ally", cost: "{W}"), Creature("Bear", cost: "{W}"));
        Mine(game, "Bear");
        Foe(game, type: "Ally");
        Assert.False(Offered(game, it, "{1}", "return"));
        var lent = Put(game, Creature("Friend", type: "Ally"), P1);
        game.Emit(new ControlChanged(lent, P0));
        Pay(game, it, "{1}{T}", "return");
        Assert.Equal((Zone.Hand, 1, 0, Zone.Graveyard), (In(game, lent), Hand(game, P1), Hand(game), In(game, it)));
    }

    [Fact]
    public void Endless_Sands_swallow_creatures_and_give_them_back_to_their_owners()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = PlayLand(game, "Endless Sands");
        Assert.Equal(("C", "Colorless Land Desert"), (TapsFor(game, it), Looks(game, it)));
        var mine = Mine(game);
        Foe(game);
        Pay(game, it, "{2}{T}", "exile target");
        Assert.Equal((Zone.Exile, 1), (In(game, mine), On(game, "Foe", P1)));
        var (lent, token) = (Put(game, Creature("Lent"), P1), Token(game, "Token", "Bear"));
        game.Emit(new ControlChanged(lent, P0));
        foreach (var aim in new[] { "Lent", "Token" })
        {
            game.Emit(new Untapped(it));
            Wants(game, aim);
            Pay(game, it, "{2}{T}", "exile target");
        }
        var elsewhere = Mine(game, "Elsewhere");
        Wants(game, "Elsewhere");
        Pay(game, Put(game, "Endless Sands"), "{2}{T}", "exile target");
        game.Emit(new Untapped(it));
        Pay(game, it, "{4}{T}", "return each");
        Assert.Equal(("Battlefield,Battlefield,Exile", P0, P1, Zone.Graveyard, 0), (Zones(game, mine, lent, elsewhere), Whose(game, mine), Whose(game, lent), In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Crystal_Chimes_return_all_your_enchantments()
    {
        var game = Start();
        var it = Play(game, "Crystal Chimes", "{3}");
        var cards = new[] { Bury(game, Idol), Bury(game, Named("Dark Privilege")), Bury(game, Relic), Bury(game, Idol, P1) };
        Pay(game, it, "{3}{T}");
        Assert.Equal(("Hand,Hand,Graveyard,Graveyard", Zone.Graveyard), (Zones(game, cards), In(game, it)));
    }

    [Fact]
    public void Haunted_Fengraf_returns_a_creature_by_chance_even_one_buried_since()
    {
        var asked = new Asked(new Do());
        var game = Start(asked);
        var it = PlayLand(game, "Haunted Fengraf");
        Assert.Equal("C", TapsFor(game, it));
        Bury(game, Relic);
        Bury(game, Bear, P1);
        Pay(game, it, "{3}{T}", settle: false);
        var creatures = new[] { Bury(game, Creature("A")), Bury(game, Creature("B")), Bury(game, Creature("C")) };
        Settle(game);
        Assert.Equal((1, 1, 1), (creatures.Count(x => In(game, x) == Zone.Hand), Hand(game), game.P1().Graveyard.Count));
        Assert.Empty(asked.Prompts);
    }

    [Fact]
    public void The_Underworld_Cookbook_cooks_cards_and_creatures_come_back()
    {
        var game = Start(new Do("Relic|Bear|A"));
        var it = Play(game, "The Underworld Cookbook", "{1}");
        Assert.Equal((false, "Colorless Artifact Book"), (Offered(game, it, "", "discard"), Looks(game, it)));
        var held = Put(game, Relic, P0, Zone.Hand);
        Pay(game, it, "{T}", "discard");
        Assert.Equal((Zone.Graveyard, "Colorless Artifact Food"), (In(game, held), Made(game)));
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal(23, Life(game));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{4}", "return"));
        var card = Bury(game, Creature("A"));
        Pay(game, it, "{4}{T}", "return");
        Assert.Equal("Hand,Graveyard,Graveyard", Zones(game, card, it, held));
    }

    [Theory]
    [InlineData("Doomed Necromancer", Zone.Graveyard)]
    [InlineData("Soulcoil Viper", Zone.Exile)]
    public void Doomed_Necromancer_and_Soulcoil_Viper_raise_another_in_their_place(string name, Zone end)
    {
        var game = Start(new Do(name + "|Relic|Dead"));
        var it = Play(game, name, "{2}{B}");
        Bury(game, Relic);
        Bury(game, Creature("Dead"), P1);
        Assert.False(Offered(game, it, "{B}"));
        var dead = Bury(game, Creature("Dead"));
        if (name == "Soulcoil Viper")
            OnlyAsASorcery(game, it, "{B}");
        else
            Next(game, P1);
        Pay(game, it, "{B}{T}");
        Assert.Equal(("Graveyard,Battlefield", end == Zone.Exile ? 1 : 0), (Zones(game, it, dead), Counters(game, dead, "finality")));
        Dies(game, dead);
        Assert.Equal(end, In(game, dead));
    }

    [Fact]
    public void Edgewall_Inn_gives_its_color_and_returns_an_adventurer()
    {
        var game = Start(new Do("Bear", says: "Blue"));
        var it = PlayLand(game, "Edgewall Inn");
        Assert.Equal((true, "U"), (Tapped(game, it), TapsFor(game, it)));
        Bury(game, Creature("Bear"));
        Bury(game, Named("Shock"));
        Assert.False(Offered(game, it, "{3}", "return"));
        var beast = Bury(game, Named("Lovestruck Beast // Heart's Desire"));
        Pay(game, it, "{3}{T}", "return");
        Assert.Equal("Hand,Graveyard", Zones(game, beast, it));
    }

    /// <summary>Answers as another does, and keeps the options and candidates it was given.</summary>
    sealed class Listening(IDecisionMaker by) : IDecisionMaker
    {
        public List<string> Options { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne one)
                Options.AddRange(one.Options);
            return by.Decide(state, decision);
        }
    }

    [Fact]
    public void Dawn_Blessed_Pennant_cheers_and_recalls_one_of_eight_types()
    {
        var heard = new Listening(new Do("Bear|Foe|Old", says: "Merfolk"));
        var game = Start(heard);
        var it = Play(game, "Dawn-Blessed Pennant", "{1}");
        Assert.Equal(["Elemental", "Elf", "Faerie", "Giant", "Goblin", "Kithkin", "Merfolk", "Treefolk"], heard.Options.Order());
        Cast(game, Creature("Fish", type: "Merfolk"));
        Cast(game, Creature("Bear"));
        Foe(game, "Fish", type: "Merfolk");
        Settle(game);
        Assert.Equal(21, Life(game));
        Bury(game, Creature("Bear"));
        Bury(game, Creature("Foe", type: "Merfolk"), P1);
        Assert.False(Offered(game, it, "{2}"));
        var old = Bury(game, Thing("Old", "{U}", "Kindred", "Instant") with { Subtypes = ["Merfolk"] });
        Pay(game, it, "{2}{T}");
        Assert.Equal("Hand,Graveyard", Zones(game, old, it));
    }

    [Theory]
    [InlineData("Bat")]
    [InlineData("Lizard")]
    [InlineData("Rat")]
    [InlineData("Squirrel")]
    public void Mudflat_Village_pays_for_creatures_and_recalls_its_folk(string type)
    {
        var game = Start(new Do("Bear|Foe|Card"));
        var it = PlayLand(game, "Mudflat Village");
        Assert.Equal("C", TapsFor(game, it));
        PaysFor(game, it, Creature("Bear", cost: "{B}"), Idol with { ManaCost = ManaCost.Parse("{B}") });
        Bury(game, Creature("Bear"));
        Bury(game, Creature("Foe", type: type), P1);
        Assert.False(Offered(game, it, "{1}{B}", "return"));
        var card = Bury(game, Creature("Card", type: type));
        Pay(game, it, "{1}{B}{T}", "return");
        Assert.Equal("Hand,Graveyard", Zones(game, card, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Broodheart_Engine_surveils_in_your_upkeep(bool bury)
    {
        var game = Start(bury ? new Do() : new Do(few: true, yes: false, no: "graveyard"));
        Play(game, "Broodheart Engine", "{B}{G}");
        var (second, top) = (Top(game, Creature("Second")), Top(game, Creature("Top")));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Library, In(game, top));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((bury ? Zone.Graveyard : Zone.Library, Zone.Library, 1), (In(game, top), In(game, second), game.Log.OfType<Scryed>().Count(x => x.Surveil)));
    }

    [Theory]
    [InlineData("Dead")]
    [InlineData("Smuggler's Copter")]
    public void Broodheart_Engine_raises_a_creature_or_Vehicle(string aim)
    {
        var game = Start(new Do("Relic|" + aim));
        var it = Enter(game, "Broodheart Engine");
        Bury(game, Relic);
        Assert.False(Offered(game, it, "{2}{B}{G}"));
        Bury(game, Creature("Dead"));
        Bury(game, Named("Smuggler's Copter"));
        OnlyAsASorcery(game, it, "{2}{B}{G}");
        Pay(game, it, "{2}{B}{G}{T}");
        Assert.Equal((1, Zone.Graveyard), (On(game, aim), In(game, it)));
    }

    [Theory]
    [InlineData("P0", 1, 0)]
    [InlineData("P1", 0, 1)]
    public void Codex_Shredder_shreds_a_card_and_returns_any_but_itself(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Codex Shredder", "{1}");
        Pay(game, it, "{T}", "mills");
        Assert.Equal((mine, theirs), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
        game.Emit(new Untapped(it));
        if (mine == 0)
        {
            Assert.False(Offered(game, it, "{5}", "return"));
            Bury(game, Named("Forest"));
        }
        Pay(game, it, "{5}{T}", "return");
        Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("gain", 19)]
    [InlineData("prevent", 19)]
    public void Balm_of_Restoration_heals_or_prevents_two(string mode, int life)
    {
        var game = Start(new Do("P0", says: mode));
        var it = Play(game, "Balm of Restoration", "{2}");
        Pay(game, it, "{1}{T}");
        Assert.Equal((mode == "gain" ? 22 : 20, Zone.Graveyard), (Life(game), In(game, it)));
        var foe = Foe(game);
        Hit(game, foe, P0, 1);
        Assert.Equal(mode == "gain" ? 21 : 20, Life(game));
        Hit(game, foe, P0, 2);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Balm_of_Restoration_protects_a_creature_for_the_turn()
    {
        var game = Start(new Do("Mine", says: "prevent"));
        var it = Enter(game, "Balm of Restoration");
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game));
        Pay(game, it, "{1}{T}");
        Hit(game, foe, mine, 1);
        Hit(game, foe, P0, 1);
        Assert.Equal((0, 19), (Damage(game, mine), Life(game)));
        Next(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
    }

    [Fact]
    public void Runed_Arch_slips_as_many_small_creatures_through_as_was_paid()
    {
        var game = Start(new Do("Big|A|B|C"));
        var it = Play(game, "Runed Arch", "{3}");
        Assert.True(Tapped(game, it));
        var (big, a, b, c, foe) = (Mine(game, "Big", 3, 3), Mine(game, "A"), Mine(game, "B"), Mine(game, "C"), Foe(game));
        Pay(game, it, "{2}{T}", x: true);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal((true, false, false, true), (Blocks(game, big, foe), Blocks(game, a, foe), Blocks(game, b, foe), Blocks(game, c, foe)));
        Next(game, P0);
        Assert.True(Blocks(game, a, foe));
    }

    [Theory]
    [InlineData("Blue")]
    [InlineData("Relic")]
    [InlineData("")]
    public void Tezzerets_Gatebreaker_finds_a_blue_or_artifact_card_in_five(string aim)
    {
        var game = Start(aim == "" ? new Do(few: true, yes: false) : new Do("Sixth|Green|" + aim));
        var sixth = Top(game, Relic with { Name = "Sixth" });
        var cards = new[] { Top(game, Creature("Green")), Top(game, Creature("Blue", cost: "{1}{U}")), Top(game, Relic), Top(game, "Forest"), Top(game, Creature("Green")) };
        Play(game, "Tezzeret's Gatebreaker", "{4}");
        Assert.Equal((aim == "" ? 0 : 1, sixth), (Hand(game), game.P0().Library[0]));
        Assert.Equal(aim == "" ? [] : [aim], game.P0().Hand.Select(x => game.State.Object(x).Card.Name));
        Assert.Equal(cards.Where(x => In(game, x) == Zone.Library).ToHashSet(), game.P0().Library.TakeLast(aim == "" ? 5 : 4).ToHashSet());
    }

    [Fact]
    public void Tezzerets_Gatebreaker_lets_all_through_even_those_that_come_later()
    {
        var game = Start();
        var it = Put(game, "Tezzeret's Gatebreaker");
        Settle(game);
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.True(Blocks(game, mine, foe));
        Begin(game, Step.Main2);
        Pay(game, it, "{5}{U}{T}");
        Assert.False(Blocks(game, mine, foe) || Blocks(game, Mine(game, "Late"), foe));
        Next(game, P1);
        Assert.True(Blocks(game, foe, mine));
        Next(game, P0);
        Assert.True(Blocks(game, mine, foe));
    }

    [Fact]
    public void Vigilant_Martyr_gives_itself_to_regenerate_another()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Vigilant Martyr", "{W}");
        var foe = Foe(game);
        Pay(game, it, "", "regenerate");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.True(RegeneratesOnce(game, it, foe));
    }

    [Theory]
    [InlineData("Idol", true)]
    [InlineData("Relic", false)]
    public void Vigilant_Martyr_counters_what_aims_at_an_enchantment(string aim, bool may)
    {
        var game = Start(null, new Do(aim));
        var it = Enter(game, "Vigilant Martyr");
        var things = new[] { Put(game, Idol, P0), Put(game, Relic, P0) };
        var spell = Cast(game, "Naturalize", P1, settle: false);
        Assert.Equal(may, Offered(game, it, "{W}{W}", "counter"));
        if (!may)
            return;
        Pay(game, it, "{W}{W}{T}", "counter");
        Assert.Equal(("Battlefield,Battlefield", "Graveyard,Graveyard", 1), (Zones(game, things), Zones(game, spell, it), game.Log.OfType<Countered>().Count()));
    }

    [Fact]
    public void Crowded_Crypt_counts_your_dead_and_raises_them_decayed()
    {
        var game = Start();
        var it = Play(game, "Crowded Crypt", "{2}{B}");
        Assert.Equal("B", TapsFor(game, it));
        Dies(game, Foe(game));
        Dies(game, Put(game, Relic, P0));
        Assert.Equal(0, Counters(game, it, "corpse"));
        Dies(game, Mine(game));
        Dies(game, Token(game, "Token", "Bear"));
        Assert.Equal(2, Counters(game, it, "corpse"));
        Pay(game, it, "{4}{B}{B}{T}", "create");
        Assert.Equal(("2/2 Black Creature Zombie; 2/2 Black Creature Zombie", Zone.Graveyard), (Made(game), In(game, it)));
        var (one, other) = (Tokens(game)[0].Id, Tokens(game)[1].Id);
        Next(game, P1);
        Assert.False(Blocks(game, Foe(game), one));
        Untap(game, P0);
        Fight(game, [one]);
        Assert.Equal((18, 1, Zone.Battlefield), (Life(game, P1), Tokens(game).Count, In(game, other)));
    }

    /// <summary>Counts what a shrine gathers: in your upkeep, and for your spells of its color alone.</summary>
    static ObjectId Shrine(Game game, string name, string mana, string color, string other)
    {
        var it = Play(game, name, mana);
        Cast(game, Creature("Other", cost: other));
        Assert.Equal(0, Counters(game, it, "charge"));
        Cast(game, Creature("Hue", cost: color), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((1, 1), (Counters(game, it, "charge"), game.State.Stack.Count));
        Settle(game);
        Next(game, P1, Step.Upkeep);
        Begin(game, Step.Main1, P1);
        Cast(game, Creature("Foe", cost: color), P1);
        Assert.Equal(1, Counters(game, it, "charge"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "charge"));
        Begin(game, Step.Main1);
        return it;
    }

    [Fact]
    public void Shrine_of_Loyal_Legions_raises_a_Myr_for_each_charge()
    {
        var game = Start();
        var it = Shrine(game, "Shrine of Loyal Legions", "{2}", "{W}", "{R}");
        Pay(game, it, "{3}{T}");
        Assert.Equal(("1/1 Colorless Artifact Creature Myr Phyrexian; 1/1 Colorless Artifact Creature Myr Phyrexian", Zone.Graveyard), (Made(game), In(game, it)));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("Foe")]
    public void Shrine_of_Burning_Rage_burns_for_its_charges(string aim)
    {
        var game = Start(new Do(aim));
        var it = Shrine(game, "Shrine of Burning Rage", "{2}", "{R}", "{W}");
        Count(game, it, "charge", 3);
        Pay(game, it, "{3}{T}");
        Assert.Equal((aim == "P1" ? 15 : 20, aim == "P1" ? 1 : 0, Zone.Graveyard), (Life(game, P1), On(game, "Foe", P1), In(game, it)));
    }

    [Fact]
    public void Shrine_of_Limitless_Power_strips_a_hand_by_its_charges()
    {
        var game = Start(new Do("P1"));
        var it = Shrine(game, "Shrine of Limitless Power", "{3}", "{B}", "{W}");
        for (var i = 0; i < 3; i++)
            Put(game, Relic, P1, Zone.Hand);
        Put(game, Relic, P0, Zone.Hand);
        Pay(game, it, "{4}{T}");
        Assert.Equal((1, 2, 1, Zone.Graveyard), (Hand(game, P1), game.P1().Graveyard.Count, Hand(game), In(game, it)));
    }

    [Fact]
    public void Vilespawn_Spider_mills_and_hatches_an_Insect_for_each_buried_creature_itself_too()
    {
        var game = Start();
        var it = Play(game, "Vilespawn Spider", "{G}{U}");
        Assert.True(Has(game, it, "Reach"));
        Next(game, P1, Step.Upkeep);
        Assert.Empty(game.P0().Graveyard);
        var top = Top(game, Creature("Top"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal([top], game.P0().Graveyard);
        Bury(game, Relic);
        Bury(game, Bear, P1);
        OnlyAsASorcery(game, it, "{2}{G}{U}");
        // (That upkeep came again for it, and milled a Forest.)
        Dies(game, Mine(game));
        Pay(game, it, "{2}{G}{U}{T}");
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 Green Creature Insect", 3)), Made(game));
    }

    [Fact]
    public void Spawning_Bed_spawns_three_Scions_that_make_mana()
    {
        var game = Start();
        var it = PlayLand(game, "Spawning Bed");
        Assert.Equal("C", TapsFor(game, it));
        Pay(game, it, "{6}{T}", "create");
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 Colorless Creature Eldrazi Scion", 3)), Made(game));
        Assert.Equal(("C", 2, Zone.Graveyard), (Makes(game, Tokens(game)[0].Id), Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Draconic_Disciple_taps_for_any_color_and_calls_a_Dragon()
    {
        var game = Start();
        var it = Play(game, "Draconic Disciple", "{1}{R}{G}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Pay(game, it, "{7}{T}", "create");
        Assert.Equal(("5/5 Red Creature Dragon", true, Zone.Graveyard), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), In(game, it)));
    }

    [Fact]
    public void Mask_of_the_Jadecrafter_makes_a_Golem_and_is_unearthed_for_another()
    {
        var game = Start();
        var it = Play(game, "Mask of the Jadecrafter", "{2}");
        OnlyAsASorcery(game, it, "{3}", "create");
        Pay(game, it, "{3}{T}", "create", x: true);
        Assert.Equal(("3/3 Colorless Artifact Creature Golem", Zone.Graveyard), (Made(game), In(game, it)));
        OnlyAsASorcery(game, it, "{2}{G}");
        Pay(game, it, "{2}{G}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        Pay(game, it, "{1}{T}", "create", x: true);
        Assert.Equal(("1/1 Colorless Artifact Creature Golem; 3/3 Colorless Artifact Creature Golem", Zone.Exile), (Made(game), In(game, it)));
    }

    [Fact]
    public void Mask_of_the_Jadecrafter_unearthed_is_exiled_at_the_end_step()
    {
        var game = Start();
        var it = Put(game, "Mask of the Jadecrafter", P0, Zone.Graveyard);
        Pay(game, it, "{2}{G}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("{6}", 3, 0)]
    [InlineData("{5}", 2, 1)]
    public void Treasure_Vault_pays_twice_for_each_Treasure(string mana, int treasures, int left)
    {
        var game = Start();
        var it = PlayLand(game, "Treasure Vault");
        Assert.Equal(("C", "Colorless Artifact Land"), (TapsFor(game, it), Looks(game, it)));
        Pay(game, it, mana + "{T}", "create", x: true, left: left);
        Assert.Equal((treasures, treasures, Zone.Graveyard), (On(game, "Treasure"), Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Flame_Elemental_burns_a_creature_with_the_power_it_had()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Flame Elemental", "{2}{R}{R}");
        var foe = Foe(game, toughness: 9);
        Count(game, it, "+1/+1", 2);
        Pay(game, it, "{R}{T}");
        Assert.Equal((5, Zone.Graveyard, it), (Damage(game, foe), In(game, it), game.Log.OfType<DamageDealt>().Single().Source));
    }

    [Fact]
    public void Time_Bomb_ticks_in_your_upkeep_and_bursts_over_all()
    {
        var game = Start();
        var it = Play(game, "Time Bomb", "{4}");
        foreach (var player in new[] { P1, P0, P1, P0 })
            Next(game, player, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "time"));
        var (mine, foe) = (Mine(game, toughness: 3), Foe(game, toughness: 2));
        Pay(game, it, "{1}{T}");
        Assert.Equal((18, 18, 2, Zone.Graveyard, Zone.Graveyard), (Life(game), Life(game, P1), Damage(game, mine), In(game, foe), In(game, it)));
    }

    [Theory]
    [InlineData("A|B", 3, 3, 0)]
    [InlineData("B", 0, 3, 0)]
    [InlineData("", 0, 0, 0)]
    public void Fire_Shrine_Keeper_burns_up_to_two_creatures(string aims, int a, int b, int c)
    {
        var game = Start(new Do(aims, few: true));
        var it = Play(game, "Fire Shrine Keeper", "{R}");
        var foes = new[] { "A", "B", "C" }.Select(x => Foe(game, x, toughness: 9)).ToArray();
        Assert.True(Has(game, it, "Menace"));
        Pay(game, it, "{7}{R}{T}");
        Assert.Equal((a, b, c, Zone.Graveyard), (Damage(game, foes[0]), Damage(game, foes[1]), Damage(game, foes[2]), In(game, it)));
    }

    [Fact]
    public void Sunset_Strikemaster_taps_for_red_and_strikes_a_flyer()
    {
        var game = Start(new Do("Foe|Flyer"));
        var it = Play(game, "Sunset Strikemaster", "{1}{R}");
        Assert.Equal("R", TapsFor(game, it));
        Foe(game);
        Assert.False(Offered(game, it, "{2}{R}", "damage"));
        var flyer = Put(game, Named("Falkenrath Aristocrat") with { Name = "Flyer", Toughness = 9 }, P1);
        Pay(game, it, "{2}{R}{T}", "damage");
        Assert.Equal((6, Zone.Graveyard), (Damage(game, flyer), In(game, it)));
    }

    [Theory]
    [InlineData("{4}{R}", "Graveyard,Graveyard,Battlefield")]
    [InlineData("{2}{R}", "Graveyard,Battlefield,Battlefield")]
    public void Orcish_Settlers_destroy_as_many_lands_as_was_paid_twice(string mana, string after)
    {
        var game = Start(new Do("Foe|Plains|Island|Swamp"));
        var it = Play(game, "Orcish Settlers", "{1}{R}");
        Foe(game);
        var lands = new[] { Land(game, "Plains", P1), Land(game, "Island"), Land(game, "Swamp", P1) };
        Pay(game, it, mana + "{T}", x: true);
        Assert.Equal((after, Zone.Graveyard), (Zones(game, lands), In(game, it)));
    }

    [Fact]
    public void Aetherjacket_gives_itself_to_destroy_another_artifact()
    {
        var game = Start(new Do("Foe|Relic"));
        var it = Play(game, "Aetherjacket", "{3}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance"));
        Foe(game);
        Assert.False(Offered(game, it, "{2}"));
        var relic = Put(game, Relic, P1);
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}{T}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, relic));
    }

    [Fact]
    public void Nova_Cleric_destroys_all_enchantments()
    {
        var game = Start();
        var it = Play(game, "Nova Cleric", "{W}");
        var things = new[] { Put(game, Idol, P0), Put(game, Idol, P1), Put(game, Relic, P1), Mine(game) };
        Pay(game, it, "{2}{W}{T}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", Zone.Graveyard), (Zones(game, things), In(game, it)));
    }

    [Fact]
    public void Ark_of_Blight_destroys_a_land()
    {
        var game = Start(new Do("Relic|Plains"));
        var it = Play(game, "Ark of Blight", "{2}");
        var (relic, plains) = (Put(game, Relic, P1), Land(game, "Plains", P1));
        Pay(game, it, "{3}{T}");
        Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, plains, relic, it));
    }

    [Fact]
    public void Tectonic_Edge_destroys_a_nonbasic_land_against_four_lands()
    {
        var game = Start(new Do("Plains|Dust Bowl"));
        var it = PlayLand(game, "Tectonic Edge");
        Assert.Equal("C", TapsFor(game, it));
        Lands(game, 4, "Forest");
        Lands(game, 2, "Plains", P1);
        var bowl = Land(game, "Dust Bowl", P1);
        Assert.False(Offered(game, it, "{1}", "destroy"));
        Lands(game, 1, "Plains", P1);
        Pay(game, it, "{1}{T}", "destroy");
        Assert.Equal(("Graveyard,Graveyard", 3), (Zones(game, bowl, it), On(game, "Plains", P1)));
    }

    [Theory]
    [InlineData("{2}", "Battlefield,Battlefield,Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("{4}", "Battlefield,Battlefield,Battlefield,Battlefield,Graveyard,Battlefield")]
    public void Blast_Zone_bursts_over_the_mana_value_it_was_charged_to(string mana, string after)
    {
        var game = Start();
        var it = PlayLand(game, "Blast Zone");
        Assert.Equal((1, "C"), (Counters(game, it, "charge"), TapsFor(game, it)));
        Make(game, "Clue");
        var things = new[] { Tokens(game)[0].Id, Put(game, Relic, P1), Mine(game), Put(game, Robot, P1), Put(game, Idol with { ManaCost = ManaCost.Parse("{X}{1}{G}{G}") }, P1), Put(game, "Dust Bowl", P1) };
        game.Emit(new Untapped(it));
        Pay(game, it, mana + "{T}", "put", x: true);
        Assert.Equal(mana == "{2}" ? 2 : 3, Counters(game, it, "charge"));
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{T}", "destroy");
        Assert.Equal((after, Zone.Graveyard), (Zones(game, things), In(game, it)));
    }

    [Theory]
    [InlineData("White", "Graveyard,Graveyard,Battlefield,Battlefield,Battlefield")]
    [InlineData("Black", "Battlefield,Graveyard,Graveyard,Battlefield,Battlefield")]
    public void Root_Greevil_destroys_enchantments_of_one_color(string color, string after)
    {
        var game = Start(new Do(says: color));
        var it = Play(game, "Root Greevil", "{3}{G}");
        var things = new[] { Put(game, "Heroism", P1), Put(game, "Etchings of the Chosen"), Put(game, "Infernal Tribute"), Put(game, Idol, P1), Mine(game, cost: color == "White" ? "{W}" : "{B}") };
        Pay(game, it, "{2}{G}{T}");
        Assert.Equal((after, Zone.Graveyard), (Zones(game, things), In(game, it)));
    }

    [Theory]
    [InlineData("Foe|Relic|Plains", "Graveyard,Graveyard,Graveyard")]
    [InlineData("Foe", "Graveyard,Battlefield,Battlefield")]
    [InlineData("Relic|Plains", "Battlefield,Graveyard,Graveyard")]
    [InlineData("", "Battlefield,Battlefield,Battlefield")]
    public void Boom_Box_destroys_up_to_one_of_each(string aims, string after)
    {
        var game = Start(new Do(aims, few: true));
        var it = Play(game, "Boom Box", "{2}");
        var things = new[] { Foe(game), Put(game, Relic, P1), Land(game, "Plains", P1) };
        var others = new[] { Foe(game, "Else"), Put(game, Relic with { Name = "Other" }, P1), Land(game, "Forest") };
        Pay(game, it, "{6}{T}");
        Assert.Equal((after, "Battlefield,Battlefield,Battlefield", Zone.Graveyard), (Zones(game, things), Zones(game, others), In(game, it)));
    }

    [Fact]
    public void Blighted_Steppe_gives_two_life_for_each_creature()
    {
        var game = Start();
        var it = PlayLand(game, "Blighted Steppe");
        Assert.Equal("C", TapsFor(game, it));
        Mine(game);
        Foe(game);
        Pay(game, it, "{3}{W}{T}", "gain", settle: false);
        Token(game, "Token", "Bear");
        Settle(game);
        Assert.Equal((24, 20, Zone.Graveyard), (Life(game), Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("P1", 0)]
    [InlineData("P0", 1)]
    public void Door_to_Nothingness_ends_the_game_for_a_player(string who, int winner)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Door to Nothingness", "{5}");
        Assert.True(Tapped(game, it));
        Pay(game, it, "{W}{W}{U}{U}{B}{B}{R}{R}{G}{G}{T}");
        Assert.Equal((true, new PlayerId(winner), Zone.Graveyard), (game.State.Over, game.State.Winner, In(game, it)));
    }

    [Fact]
    public void Throne_of_the_High_City_crowns_you()
    {
        var game = Start();
        var it = PlayLand(game, "Throne of the High City");
        Assert.Equal(("C", null), (TapsFor(game, it), game.State.Monarch));
        Pay(game, it, "{4}{T}", "monarch");
        Assert.Equal((P0, Zone.Graveyard), (game.State.Monarch, In(game, it)));
        Combat(game, Step.End, []);
        Assert.Equal(1, Hand(game));
        Next(game, P1);
        Fight(game, [Foe(game)]);
        Assert.Equal(P1, game.State.Monarch);
    }

    [Fact]
    public void Vulshok_Factory_charges_as_it_makes_mana_and_builds_a_Golem()
    {
        var game = Start();
        var it = Play(game, "Vulshok Factory", "{2}{R}");
        for (var i = 1; i < 4; i++)
        {
            Assert.Equal(("R", i, true), (Makes(game, it, Color.Red), Counters(game, it, "charge"), Tapped(game, it)));
            game.Emit(new Untapped(it));
        }
        OnlyAsASorcery(game, it, "{2}{R}", "create");
        Pay(game, it, "{2}{R}{T}", "create");
        Assert.Equal(("3/3 Colorless Artifact Creature Golem", true, Zone.Graveyard), (Made(game), Has(game, Tokens(game)[0].Id, "Haste"), In(game, it)));
    }

    [Fact]
    public void Wickersmiths_Tools_count_each_time_a_creature_shrinks()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Wickersmith's Tools", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        var (foe, mine) = (Foe(game, toughness: 9), Mine(game, toughness: 9));
        Count(game, mine, "+1/+1", 1);
        Count(game, Put(game, Relic, P0), "-1/-1", 1);
        Assert.Equal(0, Counters(game, it, "charge"));
        Count(game, mine, "-1/-1", 3);
        Assert.Equal(1, Counters(game, it, "charge"));
        game.Emit(new Tapped(it));
        Pay(game, Put(game, "Grasping Dunes"), "{1}{T}", "counter");
        game.Emit(new Untapped(it));
        Assert.Equal((2, "1/8"), (Counters(game, it, "charge"), PT(game, foe)));
        Pay(game, it, "{5}{T}", "create");
        Assert.Equal(("2/2 Colorless Artifact Creature Scarecrow; 2/2 Colorless Artifact Creature Scarecrow", Zone.Graveyard), (Made(game), In(game, it)));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Barrins_Codex_may_fill_pages_and_is_read(bool yes, int pages)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Barrin's Codex", "{4}");
        foreach (var player in new[] { P1, P0, P1, P0 })
            Next(game, player, Step.Upkeep);
        Assert.Equal(pages, Counters(game, it, "page"));
        Pay(game, it, "{4}{T}");
        Assert.Equal((pages, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("Foe", "gain", 23, 20)]
    [InlineData("", "target opponent", 20, 17)]
    public void Dubious_Delicacy_flashes_in_to_weaken_and_feeds_or_harms(string aim, string text, int mine, int theirs)
    {
        var game = Start(new Do(aim, few: true));
        var foe = Foe(game, toughness: 9);
        Next(game, P1);
        var it = Play(game, "Dubious Delicacy", "{2}{B}");
        Assert.Equal(("Black Artifact Food", aim == "Foe" ? "-1/6" : "2/9"), (Looks(game, it), PT(game, foe)));
        Pay(game, it, "{2}{T}", text);
        Assert.Equal((mine, theirs, Zone.Graveyard), (Life(game), Life(game, P1), In(game, it)));
        Next(game, P0);
        Assert.Equal("2/9", PT(game, foe));
    }

    [Fact]
    public void Emergence_Zone_gives_flash_for_a_turn()
    {
        var game = Start();
        var it = PlayLand(game, "Emergence Zone");
        Assert.Equal("C", TapsFor(game, it));
        var cards = new[] { Put(game, Bear, P0, Zone.Hand), Put(game, "Divination", P0, Zone.Hand) };
        var theirs = Put(game, Bear, P1, Zone.Hand);
        Next(game, P1, Step.Upkeep);
        Assert.DoesNotContain(cards, x => CanCast(game, x));
        Pay(game, it, "{1}{T}", "flash");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.All(cards, x => Assert.True(CanCast(game, x)));
        Assert.False(CanCast(game, theirs, P1));
        Next(game, P0, Step.Upkeep);
        Assert.DoesNotContain(cards, x => CanCast(game, x));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shell_of_the_Last_Kappa_swallows_a_spell_and_may_cast_it(bool yes)
    {
        var game = Start(new Do("P1", yes: yes), new Do("P0"));
        var it = Play(game, "Shell of the Last Kappa", "{3}");
        var other = Cast(game, "Divination", P0, settle: false);
        Assert.False(Offered(game, it, "{3}", "exile target"));
        game.ResolveStack();
        var shock = Cast(game, "Shock", P1, settle: false);
        Pay(game, it, "{3}{T}", "exile target");
        Assert.Equal((Zone.Exile, 20, 0), (In(game, shock), Life(game), game.State.Stack.Count));
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{T}", "cast a spell");
        Assert.Equal((yes ? 18 : 20, yes ? Zone.Graveyard : Zone.Exile, Zone.Graveyard), (Life(game, P1), In(game, shock), In(game, it)));
    }

    [Fact]
    public void Shell_of_the_Last_Kappa_minds_only_spells_at_you()
    {
        var game = Start(null, new Do("Mine"));
        var it = Enter(game, "Shell of the Last Kappa");
        Mine(game);
        Cast(game, "Shock", P1, settle: false);
        Assert.False(Offered(game, it, "{3}", "exile target"));
    }

    [Fact]
    public void Encampment_Keeper_strengthens_all_it_leaves()
    {
        var game = Start();
        var it = Play(game, "Encampment Keeper", "{W}");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Assert.True(Has(game, it, "FirstStrike"));
        Pay(game, it, "{7}{W}{T}");
        Assert.Equal(("4/4 4/4 2/2 2/2", Zone.Graveyard), (PTs(game, mine, other, foe, Mine(game, "Late")), In(game, it)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Bloodtallow_Candle_withers_a_creature_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bloodtallow Candle", "{1}");
        var (foe, mine) = (Foe(game, power: 6, toughness: 6), Mine(game));
        Pay(game, it, "{6}{T}");
        Assert.Equal(("1/1 2/2", Zone.Graveyard), (PTs(game, foe, mine), In(game, it)));
        Next(game, P1);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Fact]
    public void Elvenkings_Halls_strengthen_your_Elf()
    {
        var game = Start(new Do("Mine|Foe|Elf"));
        var it = PlayLand(game, "Elvenking's Halls");
        Assert.Equal((true, "GU"), (Tapped(game, it), TapsFor(game, it)));
        Mine(game);
        Foe(game, type: "Elf");
        Assert.False(Offered(game, it, "{2}{G}{U}", "counters"));
        var elf = Mine(game, "Elf", type: "Elf");
        OnlyAsASorcery(game, it, "{2}{G}{U}", "counters");
        Pay(game, it, "{2}{G}{U}{T}", "counters");
        Assert.Equal((2, "4/4", Zone.Graveyard), (Counters(game, elf), PT(game, elf), In(game, it)));
    }

    [Fact]
    public void Captivating_Cave_turns_mana_and_strengthens_a_creature()
    {
        var game = Start(new Do("Foe", says: "Blue"));
        var it = PlayLand(game, "Captivating Cave");
        Assert.Equal(("C", "Colorless Land Cave"), (TapsFor(game, it), Looks(game, it)));
        Assert.Null(Makes(game, it, Color.Blue, text: "any color"));
        Assert.Equal("U", Makes(game, it, Color.Blue, "{1}", "any color"));
        game.Emit(new Untapped(it));
        Mine(game);
        var foe = Foe(game);
        OnlyAsASorcery(game, it, "{4}", "counters");
        Pay(game, it, "{4}{T}", "counters");
        Assert.Equal((2, "4/4", Zone.Graveyard), (Counters(game, foe), PT(game, foe), In(game, it)));
    }

    [Fact]
    public void Grasping_Dunes_wither_a_creature_for_good()
    {
        var game = Start(new Do("Foe"));
        var it = PlayLand(game, "Grasping Dunes");
        Assert.Equal(("C", "Colorless Land Desert"), (TapsFor(game, it), Looks(game, it)));
        var (foe, mine) = (Foe(game), Mine(game));
        OnlyAsASorcery(game, it, "{1}", "counter");
        Pay(game, it, "{1}{T}", "counter");
        Assert.Equal((1, "1/1", "2/2", Zone.Graveyard), (Counters(game, foe, "-1/-1"), PT(game, foe), PT(game, mine), In(game, it)));
    }

    [Fact]
    public void Gremlin_Mine_blasts_an_artifact_creature()
    {
        var game = Start(new Do("Foe|Relic|Robot"));
        var it = Play(game, "Gremlin Mine", "{1}");
        Foe(game);
        Put(game, Relic, P1);
        Assert.False(Offered(game, it, "{1}", "damage"));
        var robot = Put(game, Robot with { Toughness = 9 }, P1);
        Pay(game, it, "{1}{T}", "damage");
        Assert.Equal((4, Zone.Graveyard), (Damage(game, robot), In(game, it)));
    }

    [Theory]
    [InlineData(6, null, 2)]
    [InlineData(6, 1, 5)]
    [InlineData(6, 0, 6)]
    [InlineData(3, null, 0)]
    public void Gremlin_Mine_drains_up_to_four_charges(int charges, int? number, int left)
    {
        var game = Start(new Do("Robot|Relic", number: number));
        var it = Enter(game, "Gremlin Mine");
        var (relic, robot) = (Put(game, Relic, P1), Put(game, Robot, P1));
        Count(game, relic, "charge", charges);
        Count(game, relic, "oil", 2);
        Count(game, robot, "charge", 5);
        Pay(game, it, "{1}{T}", "remove");
        Assert.Equal((left, 2, 5), (Counters(game, relic, "charge"), Counters(game, relic, "oil"), Counters(game, robot, "charge")));
    }

    [Fact]
    public void Blighted_Fen_has_an_opponent_sacrifice_what_they_choose()
    {
        var game = Start(new Do("Good"), new Do("Bad"));
        var it = PlayLand(game, "Blighted Fen");
        Assert.Equal("C", TapsFor(game, it));
        Mine(game);
        Foe(game, "Good", 5, 5);
        Foe(game, "Bad", 1, 1);
        Put(game, Relic, P1);
        Pay(game, it, "{4}{B}{T}", "sacrifices a creature");
        Assert.Equal((1, 0, 1, 1, Zone.Graveyard), (On(game, "Good", P1), On(game, "Bad", P1), On(game, "Relic", P1), On(game, "Mine"), In(game, it)));
    }

    [Fact]
    public void Papalymo_stings_for_spells_and_then_takes_the_strongest()
    {
        var game = Start(null, new Do("Weak|Tall|Strong"));
        var it = Play(game, "Papalymo Totolymo", "{W}{B}");
        Cast(game, Creature("Ordinary"));
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        foreach (var (name, power) in new[] { ("Weak", 1), ("Strong", 5), ("Tall", 5) })
            Foe(game, name, power);
        Mine(game, "Mighty", 9);
        Cast(game, Relic, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((21, 19, 1), (Life(game), Life(game, P1), game.State.Stack.Count));
        Settle(game);
        Pay(game, it, "{4}{T}");
        Assert.Equal((1, 1, 0, 1, Zone.Graveyard), (On(game, "Weak", P1), On(game, "Strong", P1), On(game, "Tall", P1), On(game, "Mighty"), In(game, it)));
    }

    [Fact]
    public void Papalymo_spares_who_lost_no_life_this_turn()
    {
        var game = Start();
        var it = Enter(game, "Papalymo Totolymo");
        Foe(game);
        Hit(game, it, P1, 2);
        Next(game, P0);
        Pay(game, it, "{4}{T}");
        Assert.Equal((1, Zone.Graveyard), (On(game, "Foe", P1), In(game, it)));
    }

    [Theory]
    [InlineData("Forest")]
    [InlineData("Plains")]
    [InlineData("Island")]
    public void Bant_Panorama_finds_one_of_three_basics(string name)
    {
        var game = Start(new Do("Mountain|Hallowed Fountain|" + name));
        var it = PlayLand(game, "Bant Panorama");
        Assert.Equal("C", TapsFor(game, it));
        Shelve(game, Named("Mountain"));
        Shelve(game, Named("Hallowed Fountain"));
        var land = Shelve(game, Named(name));
        Pay(game, it, "{1}{T}", "search");
        Assert.Equal((1, 0, 0, Zone.Graveyard, true), (On(game, name), On(game, "Mountain"), On(game, "Hallowed Fountain"), In(game, it), Shuffled(game)));
        Assert.True(game.State.Battlefield.Single(x => x.Card.Name == name).Tapped);
    }

    [Fact]
    public void Embodiment_of_Spring_fetches_a_basic_land()
    {
        var game = Start(new Do("Hallowed Fountain|Mountain"));
        var it = Play(game, "Embodiment of Spring", "{U}");
        Shelve(game, Named("Hallowed Fountain"));
        var land = Shelve(game, Named("Mountain"));
        Pay(game, it, "{1}{G}{T}");
        Assert.Equal((Zone.Battlefield, true, 1, Zone.Graveyard, true), (In(game, land), Tapped(game, land), game.State.Battlefield.Count(), In(game, it), Shuffled(game)));
    }

    /// <summary>How a search for up to two ends: what is on the battlefield, "+" the hand.</summary>
    static string Found(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == P0).Select(x => x.Card.Name + (x.Tapped ? " tapped" : "")).Order()) + "+" + string.Join(",", game.P0().Hand.Select(x => game.State.Object(x).Card.Name).Order());

    [Theory]
    [InlineData("Blighted Woodland", "{3}{G}", "Mountain|Island", "Island tapped,Mountain tapped+")]
    [InlineData("Blighted Woodland", "{3}{G}", "Azorius Guildgate|Island", "Island tapped+")]
    [InlineData("Blighted Woodland", "{3}{G}", "", "+")]
    [InlineData("Armillary Sphere", "{2}", "Mountain|Island", "+Island,Mountain")]
    [InlineData("Armillary Sphere", "{2}", "Azorius Guildgate|Island", "+Island")]
    [InlineData("Navigation Orb", "{2}", "Azorius Guildgate|Island", "Azorius Guildgate tapped+Island")]
    [InlineData("Navigation Orb", "{2}", "Island|Azorius Guildgate", "Island tapped+Azorius Guildgate")]
    [InlineData("Navigation Orb", "{2}", "Hallowed Fountain|Mountain", "Mountain tapped+")]
    [InlineData("Troop of Ponies", "{2}", "Mountain|Island", "Mountain tapped+Island")]
    [InlineData("Troop of Ponies", "{2}", "Azorius Guildgate|Island", "Island tapped+")]
    public void Blighted_Woodland_Armillary_Sphere_Navigation_Orb_and_Troop_of_Ponies_find_up_to_two(string name, string mana, string wants, string found)
    {
        var game = Start(new Do(wants, few: true));
        var it = name == "Blighted Woodland" ? PlayLand(game, name) : Play(game, name, name == "Navigation Orb" ? "{3}" : "{2}");
        if (name == "Blighted Woodland")
            Assert.Equal("C", TapsFor(game, it));
        foreach (var land in new[] { "Mountain", "Island", "Azorius Guildgate", "Hallowed Fountain" })
            Shelve(game, Named(land));
        Pay(game, it, mana + "{T}", "search");
        Assert.Equal((found, Zone.Graveyard, true), (Found(game), In(game, it), Shuffled(game)));
    }

    [Fact]
    public void Darkwater_Egg_makes_its_mana_and_draws_by_way_of_the_stack()
    {
        var game = Start();
        var it = Play(game, "Darkwater Egg", "{1}");
        Pay(game, it, "{2}{T}", settle: false);
        Assert.Equal((1, 0, 0, Zone.Graveyard), (game.State.Stack.Count, game.P0().Pool.Total, Hand(game), In(game, it)));
        Settle(game);
        Assert.Equal((1, 1, 2, 1), (game.P0().Pool.Of(Color.Blue), game.P0().Pool.Of(Color.Black), game.P0().Pool.Total, Hand(game)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Astrolabe_makes_two_of_a_color_and_draws_in_the_next_upkeep(int next)
    {
        var game = Start(new Do(says: "Blue"));
        var it = Play(game, "Astrolabe", "{3}");
        Assert.Null(Makes(game, it, Color.Blue));
        Assert.Equal(("UU", 0, Zone.Graveyard), (Makes(game, it, Color.Blue, "{1}"), Hand(game), In(game, it)));
        Next(game, new PlayerId(next), Step.Upkeep);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Pit_Trap_destroys_an_attacker_on_foot_beyond_regeneration()
    {
        var game = Start(new Do("Idle|Aetherjacket|Foe"));
        var it = Play(game, "Pit Trap", "{2}");
        var (foe, flyer) = (Foe(game), Put(game, "Aetherjacket", P1));
        Foe(game, "Idle");
        Next(game, P1);
        Assert.False(Offered(game, it, "{2}"));
        Charge(game, flyer);
        Assert.False(Offered(game, it, "{2}"));
        game.Emit(new CombatEnded());
        Wants(game, "Foe");
        Pay(game, Put(game, "Vigilant Martyr"), "", "regenerate");
        Charge(game, foe);
        Wants(game, "Idle|Aetherjacket|Foe");
        Pay(game, it, "{2}{T}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", 1), (Zones(game, foe, it, flyer), On(game, "Idle", P1)));
    }

    [Fact]
    public void Brainstone_draws_three_and_puts_two_back_in_order()
    {
        var game = Start(new Do("Held|A|B"));
        var it = Play(game, "Brainstone", "{1}");
        var (c, b, a) = (Top(game, Creature("C")), Top(game, Creature("B")), Top(game, Creature("A")));
        var held = Put(game, Creature("Held"), P0, Zone.Hand);
        var library = Library(game);
        Pay(game, it, "{2}{T}");
        Assert.Equal(("Library,Library,Hand,Hand,Graveyard", library - 1), (Zones(game, held, a, b, c, it), Library(game)));
        Assert.Equal(new[] { held, a }.ToHashSet(), game.P0().Library.Take(2).ToHashSet());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gate_to_the_Afterlife_gives_life_and_maybe_a_card_for_your_dead(bool yes)
    {
        var game = Start(new Do("Held", yes: yes));
        Play(game, "Gate to the Afterlife", "{3}");
        var held = Put(game, Creature("Held"), P0, Zone.Hand);
        Dies(game, Foe(game));
        Dies(game, Token(game, "Token", "Bear"));
        Dies(game, Put(game, Relic, P0));
        Assert.Equal((20, 1), (Life(game), Hand(game)));
        Dies(game, Mine(game));
        Assert.Equal((21, 1, yes ? Zone.Graveyard : Zone.Hand), (Life(game), Hand(game), In(game, held)));
    }

    [Theory]
    [InlineData(Zone.Library, true)]
    [InlineData(Zone.Graveyard, null)]
    [InlineData(Zone.Hand, null)]
    public void Gate_to_the_Afterlife_finds_the_Gift_wherever_it_is(Zone zone, bool? shuffled)
    {
        var game = Start(new Do("God-Pharaoh's Gift"));
        var it = Enter(game, "Gate to the Afterlife");
        for (var i = 0; i < 5; i++)
            Bury(game, Bear);
        Bury(game, Relic);
        Bury(game, Bear, P1);
        Assert.False(Offered(game, it, "{2}"));
        Bury(game, Bear);
        var gift = Put(game, "God-Pharaoh's Gift", P0, zone);
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, gift), In(game, it)));
        if (shuffled is { } so)
            Assert.Equal(so, Shuffled(game));
    }

    [Theory]
    [InlineData("Memorial to Unity", "{2}{G}", "G", 5, "Bear")]
    [InlineData("Lupinflower Village", "{1}{W}", "C", 6, "Bat")]
    [InlineData("Lupinflower Village", "{1}{W}", "C", 6, "Bird")]
    [InlineData("Lupinflower Village", "{1}{W}", "C", 6, "Mouse")]
    [InlineData("Lupinflower Village", "{1}{W}", "C", 6, "Rabbit")]
    public void Memorial_to_Unity_and_Lupinflower_Village_look_for_a_creature(string name, string mana, string taps, int seen, string type)
    {
        foreach (var yes in new[] { true, false })
        {
            var game = Start(yes ? new Do("Deep|Relic|Wrong|Right") : new Do(few: true, yes: false));
            var it = PlayLand(game, name);
            Assert.Equal((seen == 5, taps), (Tapped(game, it), TapsFor(game, it)));
            if (seen == 6)
                PaysFor(game, it, Creature("Small", cost: "{W}"), Idol with { ManaCost = ManaCost.Parse("{W}") });
            var deep = Top(game, Creature("Deep", type: type));
            var right = Top(game, Creature("Right", type: type));
            var rest = Enumerable.Range(0, seen - 1).Select(x => x == 0 && seen == 6 ? Top(game, Creature("Wrong")) : Top(game, Relic)).ToArray();
            Pay(game, it, mana + "{T}", "look");
            Assert.Equal((yes ? Zone.Hand : Zone.Library, yes ? 1 : 0, deep, Zone.Graveyard), (In(game, right), Hand(game), game.P0().Library[0], In(game, it)));
            Assert.Equal((yes ? rest : [.. rest, right]).ToHashSet(), game.P0().Library.TakeLast(yes ? seen - 1 : seen).ToHashSet());
        }
    }

    [Fact]
    public void Northampton_Farm_keeps_your_own_creatures_and_raises_one()
    {
        var game = Start(new Do("Foe|Lent"));
        var it = PlayLand(game, "Northampton Farm");
        Assert.Equal("C", TapsFor(game, it));
        Foe(game);
        Assert.False(Offered(game, it, "{1}", "exile target"));
        var (lent, second, token) = (Mine(game, "Lent"), Mine(game, "Second"), Token(game, "Token", "Bear"));
        game.Emit(new ControlChanged(lent, P1));
        foreach (var aim in new[] { "Foe|Lent", "Second", "Token" })
        {
            game.Emit(new Untapped(it));
            Wants(game, aim);
            Pay(game, it, "{1}{T}", "exile target");
        }
        Assert.Equal(("Exile,Exile", 1, 0), (Zones(game, lent, second), On(game, "Foe", P1), Tokens(game).Count));
        game.Emit(new Untapped(it));
        Wants(game, "Second");
        Pay(game, it, "{2}{T}", "return");
        Assert.Equal(("Hand,Battlefield,Graveyard", P0, 0), (Zones(game, lent, second, it), Whose(game, second), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Milled")]
    [InlineData("Old")]
    public void Port_of_Karfell_mills_and_raises_a_creature_tapped(string wanted)
    {
        var game = Start(new Do("Relic|Theirs|" + wanted));
        var it = PlayLand(game, "Port of Karfell");
        Assert.Equal((true, "U"), (Tapped(game, it), TapsFor(game, it)));
        Bury(game, Relic);
        Bury(game, Creature("Theirs"), P1);
        var old = Bury(game, Creature("Old"));
        var (fifth, milled) = (Top(game, Creature("Fifth")), Top(game, Creature("Milled")));
        for (var i = 0; i < 3; i++)
            Top(game, Relic);
        Pay(game, it, "{3}{U}{B}{B}{T}", "mill");
        var raised = wanted == "Old" ? old : milled;
        Assert.Equal((Zone.Battlefield, true, Zone.Library, Zone.Graveyard), (In(game, raised), Tapped(game, raised), In(game, fifth), In(game, it)));
        Assert.Equal(6, game.P0().Graveyard.Count);
    }

    /// <summary>Chooses these one after another among the options offered.</summary>
    sealed class InTurn(params string[] says) : IDecisionMaker
    {
        readonly Do _rest = new();
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one ? DecisionResponse.Choose(one.Options.IndexOf(says[_next++])) : _rest.Decide(state, decision);
    }

    [Fact]
    public void Wizards_Rockets_burst_into_mana_and_a_card()
    {
        var game = Start(new InTurn("White", "Blue", "Green"));
        var it = Play(game, "Wizard's Rockets", "{1}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal("WUG", Makes(game, it, mana: "{3}"));
        Settle(game);
        Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, it)));
    }
}
