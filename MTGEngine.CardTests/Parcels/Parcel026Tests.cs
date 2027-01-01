namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 026: what triggers under an ability word, most of it only if the word's condition holds both then and as it resolves.</summary>
public sealed class Parcel026Tests : CardPlay
{
    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Rock => Thing("Rock", "{1}", "Artifact");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Rite => Thing("Rite", "{1}", "Sorcery");

    static CardDefinition Idol => Thing("Idol", "{2}", "Enchantment");

    static CardDefinition Golem => Thing("Golem", "{3}", "Artifact", "Creature");

    static ObjectId[] Bury(Game game, PlayerId who, params CardDefinition[] cards) => [.. cards.Select(x => Put(game, x, who, Zone.Graveyard))];

    static ObjectId[] Hold(Game game, CardDefinition card, int count = 1, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, who ?? P0, Zone.Hand))];

    static ObjectId[] Some(Game game, CardDefinition card, int count, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, who ?? P0))];

    static (int Mine, int Theirs) Lives(Game game) => (Life(game), Life(game, P1));

    static int Grave(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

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

    /// <summary>A step of combat as the engine carries it out, but without the players' priority: what triggers waits.</summary>
    static void Begins(Game game, Step step)
    {
        game.Emit(new StepBegan(step, game.State.ActivePlayer));
        if (step == Step.DeclareAttackers) typeof(Game).GetMethod("DeclareAttackers", Hidden).Invoke(game, null);
        else typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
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

    /// <summary>What is on the stack waits while <paramref name="meanwhile"/> happens, and then resolves.</summary>
    static void Waits(Game game, Action meanwhile)
    {
        game.CheckStateAndTriggers();
        if (meanwhile is not null)
        {
            Assert.NotEmpty(game.State.Stack);
            meanwhile();
        }
        Settle(game);
    }

    /// <summary>A step begins (in the next turn, if that isn't the turn of <paramref name="whose"/>).</summary>
    static void When(Game game, Step step, PlayerId? whose = null, Action meanwhile = null)
    {
        if (game.State.ActivePlayer != (whose ?? P0)) Turn(game, whose ?? P0, Step.Untap);
        game.Emit(new StepBegan(step, whose ?? P0));
        Waits(game, meanwhile);
    }

    static void Attacks(Game game, ObjectId[] attackers, Action meanwhile = null)
    {
        Combat(game, Step.BeginCombat, attackers);
        Begins(game, Step.DeclareAttackers);
        Assert.Equal(attackers.OrderBy(x => x.Value), game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Id).OrderBy(x => x.Value));
        Waits(game, meanwhile);
    }

    static void Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks) => Combat(game, Step.DeclareBlockers, [], blocks);

    static void Strikes(Game game, Action meanwhile = null)
    {
        Begins(game, Step.CombatDamage);
        Waits(game, meanwhile);
    }

    /// <summary>The rest of a combat whose attackers are declared.</summary>
    static void Ends(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Blocks(game, blocks);
        Combat(game, Step.CombatDamage, []);
        Combat(game, Step.EndCombat, []);
        game.Emit(new CombatEnded());
    }

    /// <summary>Casts a permanent for its cost; what triggers as it enters waits while <paramref name="meanwhile"/> happens.</summary>
    static ObjectId Enters(Game game, string name, string mana, Action meanwhile = null)
    {
        var it = Play(game, name, mana, settle: false);
        ResolveTop(game);
        Waits(game, meanwhile);
        return it;
    }

    /// <summary>"lost": what made the condition true is gone again by the time the ability resolves.</summary>
    static Action Lost(Game game, string how, ObjectId[] ids) => how == "lost" ? () => game.MoveToZone(ids[^1], Zone.Exile) : null;

    /// <summary>Four card types among three cards, or three among three; the other player has five.</summary>
    static ObjectId[] Delirium(Game game, string how)
    {
        Bury(game, P1, Golem, Trick, Rite, Idol);
        return Bury(game, P0, Golem, Trick, how == "short" ? Trick : Rite);
    }

    static ObjectId[] Metalcraft(Game game, string how)
    {
        Some(game, Rock, 3, P1);
        return Some(game, Rock, how == "short" ? 2 : 3);
    }

    /// <summary>Creatures of powers 1 and 2, or 1 and 1, for a card whose own power is 3; the other player has all.</summary>
    static ObjectId[] Coven(Game game, string how)
    {
        foreach (var power in new[] { 1, 2, 3, 4 }) Foe(game, power, 9, "Theirs");
        return [Mine(game, 1, 1, "One"), Mine(game, how == "short" ? 1 : 2, 2, "Two")];
    }

    /// <summary>This many permanent cards in the graveyard, one less if "short", with two that are none.</summary>
    static ObjectId[] Descend(Game game, string how, int count = 4)
    {
        Bury(game, P1, [.. Enumerable.Repeat(Rock, 8)]);
        Bury(game, P0, Trick, Rite);
        return Bury(game, P0, [.. Enumerable.Range(0, how == "short" ? count - 1 : count).Select(x => new[] { Idol, Rock, Cards.Basic("Forest"), Creature("Old") }[x % 4])]);
    }

    static ObjectId[] Threshold(Game game, string how, int count = 7)
    {
        Bury(game, P1, [.. Enumerable.Repeat(Rock, 7)]);
        return Bury(game, P0, [.. Enumerable.Repeat(Trick, how == "short" ? count - 1 : count)]);
    }

    /// <summary>Takes each wanted name once, in this order, whatever it is asked.</summary>
    sealed class Once(params string[] wants) : IDecisionMaker
    {
        readonly List<string> _left = [.. wants];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets targets) return new Do().Decide(state, decision);
            string Name(TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value).Card.Name : "";
            var pick = _left.FirstOrDefault(x => targets.Candidates.Any(y => Name(y) == x));
            if (pick is null) return new Do().Decide(state, decision);
            _left.Remove(pick);
            return DecisionResponse.Of([targets.Candidates.First(x => Name(x) == pick)]);
        }
    }

    // ---- Delirium ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("met", "1,1,0")]
    [InlineData("short", "0,0,0")]
    [InlineData("lost", "0,0,0")]
    public void Gouged_Zealot_hits_each_creature_of_the_player_it_attacks_under_delirium(string how, string damages)
    {
        var game = Start();
        var grave = Delirium(game, how);
        var (a, b, mine) = (Foe(game), Foe(game), Mine(game));
        var it = Play(game, "Gouged Zealot", "{3}{R}");
        Assert.True(Has(game, it, "Reach"));
        Attacks(game, [it], Lost(game, how, grave));
        Assert.Equal((damages, (20, 20)), (Damages(game, a, b, mine), Lives(game)));
    }

    [Theory]
    [InlineData("met", 18)]
    [InlineData("short", 19)]
    [InlineData("lost", 19)]
    public void Gibbering_Fiend_burns_the_opponent_as_it_enters_and_in_their_upkeeps_under_delirium(string how, int life)
    {
        var game = Start();
        var grave = Delirium(game, how);
        Play(game, "Gibbering Fiend", "{1}{R}");
        Assert.Equal((20, 19), Lives(game));
        When(game, Step.Upkeep, P1, Lost(game, how, grave));
        Assert.Equal((20, life), Lives(game));
        When(game, Step.Upkeep, P0);
        Assert.Equal((20, life), Lives(game));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    [InlineData("lost", 0)]
    [InlineData("dying", 0)]
    public void Angel_of_Deliverance_exiles_one_creature_when_it_deals_damage_under_delirium(string how, int exiled)
    {
        var game = Start(new Do("Mine|Foe|Other"));
        var grave = Bury(game, P0, how is "met" or "lost" ? [Rock, Trick, Rite, Idol] : [Rock, Trick, Rite]);
        var it = Play(game, "Angel of Deliverance", "{6}{W}{W}");
        var mine = Mine(game, toughness: how == "dying" ? 2 : 9);
        ObjectId[] left = [Foe(game), Foe(game, name: "Other")];
        ObjectId[] wall = [Foe(game, 0, 1, "Wall", keywords: "Flying"), Foe(game, 0, 1, "Wall", keywords: "Flying"), Foe(game, 2, 9, "Ox")];
        Assert.True(Has(game, it, "Flying"));
        Attacks(game, [it, mine]);
        Blocks(game, (wall[0], it), (wall[1], it), (wall[2], mine));
        Strikes(game, Lost(game, how, grave));
        Assert.Equal(("Graveyard,Graveyard", how == "dying" ? Zone.Graveyard : Zone.Battlefield), (Zones(game, wall[..2]), In(game, mine)));
        Assert.Equal((exiled, exiled > 0 ? Zone.Exile : Zone.Battlefield), (game.State.Player(P1).Exile.Count, In(game, left[0])));
    }

    [Fact]
    public void Angel_of_Deliverance_exiles_when_its_damage_is_no_combat_damage_too()
    {
        var game = Start();
        Delirium(game, "met");
        var it = Put(game, "Angel of Deliverance");
        var foe = Foe(game);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData("met", 34)]
    [InlineData("short", 37)]
    [InlineData("lost", 37)]
    public void Manic_Scribe_mills_the_opponent_as_it_enters_and_in_their_upkeeps_under_delirium(string how, int library)
    {
        var game = Start();
        var grave = Delirium(game, how);
        Play(game, "Manic Scribe", "{1}{U}");
        Assert.Equal((40, 37), (Library(game), Library(game, P1)));
        When(game, Step.Upkeep, P1, Lost(game, how, grave));
        When(game, Step.Upkeep, P0);
        Assert.Equal((40, library), (Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData("met", "1/1")]
    [InlineData("short", "2/2")]
    [InlineData("lost", "2/2")]
    public void Tooth_Collector_shrinks_a_creature_of_the_opponent_as_it_enters_and_in_their_upkeeps_under_delirium(string how, string becomes)
    {
        var game = Start(new Do("Mine|Foe"));
        var grave = Delirium(game, how);
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Tooth Collector", "{2}{B}");
        Assert.Equal("1/1 2/2", PTs(game, foe, mine));
        When(game, Step.Upkeep, P1, Lost(game, how, grave));
        Assert.Equal(becomes + " 2/2", PTs(game, foe, mine));
        When(game, Step.Upkeep, P0);
        Assert.Equal("2/2 2/2", PTs(game, foe, mine));
    }

    [Theory]
    [InlineData("met", "7/7 6/6 2/2")]
    [InlineData("short", "7/7 2/2 2/2")]
    [InlineData("lost", "7/7 2/2 2/2")]
    public void Demolisher_Spawn_strengthens_the_other_attackers_under_delirium(string how, string sizes)
    {
        var game = Start();
        var grave = Delirium(game, how);
        var (mine, home) = (Mine(game), Mine(game, name: "Home"));
        var it = Play(game, "Demolisher Spawn", "{5}{G}{G}");
        Assert.Equal((true, true), (Has(game, it, "Trample"), Has(game, it, "Haste")));
        Attacks(game, [it, mine], Lost(game, how, grave));
        Assert.Equal(sizes, PTs(game, it, mine, home));
        Turn(game, P1);
        Assert.Equal("7/7 2/2 2/2", PTs(game, it, mine, home));
    }

    [Theory]
    [InlineData("met", 2)]
    [InlineData("short", 1)]
    [InlineData("lost", 1)]
    public void Obsessive_Skinner_puts_a_counter_as_it_enters_and_in_the_opponents_upkeeps_under_delirium(string how, int counters)
    {
        var game = Start(new Do("Foe"));
        var grave = Delirium(game, how);
        var foe = Foe(game);
        Play(game, "Obsessive Skinner", "{1}{G}");
        Assert.Equal(1, Counters(game, foe));
        When(game, Step.Upkeep, P1, Lost(game, how, grave));
        When(game, Step.Upkeep, P0);
        Assert.Equal(counters, Counters(game, foe));
    }

    [Theory]
    [InlineData("met", 3)]
    [InlineData("short", 0)]
    [InlineData("lost", 0)]
    public void Soul_Swallower_grows_by_three_in_your_upkeep_under_delirium(string how, int counters)
    {
        var game = Start();
        var grave = Delirium(game, how);
        var it = Play(game, "Soul Swallower", "{2}{G}{G}");
        Assert.True(Has(game, it, "Trample"));
        When(game, Step.Upkeep, P1);
        Assert.Equal(0, Counters(game, it));
        When(game, Step.Upkeep, P0, Lost(game, how, grave));
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("met", true)]
    [InlineData("short", false)]
    [InlineData("lost", false)]
    public void Topplegeist_taps_a_creature_of_the_opponent_as_it_enters_and_in_their_upkeeps_under_delirium(string how, bool tapped)
    {
        var game = Start(new Do("Mine|Foe"));
        var grave = Delirium(game, how);
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Topplegeist", "{W}");
        Assert.Equal((true, true, false), (Has(game, it, "Flying"), Tapped(game, foe), Tapped(game, mine)));
        When(game, Step.Upkeep, P1, Lost(game, how, grave));
        Assert.Equal((tapped, false), (Tapped(game, foe), Tapped(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Autumnal_Gloom_mills_and_transforms_at_your_end_step_under_delirium(bool mills)
    {
        var game = Start();
        Delirium(game, "short");
        Top(game, Idol);
        var it = Play(game, "Autumnal Gloom // Ancient of the Equinox", "{2}{G}");
        if (mills) Pay(game, it, "{B}", "mill");
        Assert.Equal(mills ? (40, 4) : (41, 3), (Library(game), Grave(game)));
        When(game, Step.End, P1);
        Assert.Equal("Green Enchantment", Looks(game, it));
        When(game, Step.End, P0);
        Assert.Equal(mills ? "4/4 Green Creature Treefolk" : "Green Enchantment", Looks(game, it));
        Assert.Equal((mills, mills), (Has(game, it, "Trample"), Has(game, it, "Hexproof")));
    }

    // ---- Formidable, ferocious ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(3, "met", "4,5")]
    [InlineData(2, "short", "0,0")]
    [InlineData(3, "lost", "0,0")]
    public void Gimlis_Reckless_Might_hastens_your_creatures_and_has_an_attacker_fight_at_total_power_eight(int power, string how, string damages)
    {
        var game = Start(new Do("Home|Mine|Foe"));
        var (foe, home) = (Foe(game, 4, 9), Mine(game, power, 2, "Home"));
        Play(game, "Gimli's Reckless Might", "{3}{R}");
        var mine = Cast(game, Creature("Mine", 5, 9));
        Assert.Equal("yyn", Who(game, "Haste", home, mine, foe));
        Attacks(game, [mine], Lost(game, how, [home]));
        Assert.Equal(damages, Damages(game, mine, foe));
    }

    [Fact]
    public void Gimlis_Reckless_Might_may_be_left_without_an_opponent_for_the_fight()
    {
        var game = Start(new Do("Mine", few: true));
        Put(game, "Gimli's Reckless Might");
        var (foe, mine) = (Foe(game, 4, 9), Mine(game, 9, 9));
        Attacks(game, [mine]);
        Assert.Equal("0,0", Damages(game, mine, foe));
    }

    [Theory]
    [InlineData(3, "met", "yyn")]
    [InlineData(2, "short", "nnn")]
    [InlineData(3, "lost", "nnn")]
    public void Stampeding_Elk_Herd_gives_your_creatures_trample_at_total_power_eight(int power, string how, string trample)
    {
        var game = Start();
        var (foe, mine, other) = (Foe(game, 9), Mine(game, 0), Mine(game, power));
        var it = Play(game, "Stampeding Elk Herd", "{3}{G}{G}");
        Attacks(game, [it], Lost(game, how, [other]));
        Assert.Equal(trample, Who(game, "Trample", it, mine, foe));
        Turn(game, P1);
        Assert.Equal("nnn", Who(game, "Trample", it, mine, foe));
    }

    [Theory]
    [InlineData(3, 17)]
    [InlineData(2, 20)]
    public void Surrak_the_Hunt_Caller_hastens_a_creature_at_total_power_eight(int power, int life)
    {
        var game = Start(new Do("Foe|Fresh"));
        Foe(game, 9);
        var it = Play(game, "Surrak, the Hunt Caller", "{2}{G}{G}");
        var fresh = Cast(game, Creature("Fresh", power));
        Combat(game, Step.BeginCombat, [fresh]);
        Assert.Equal((power == 3 ? "y" : "n") + "n", Who(game, "Haste", fresh, it));
        Combat(game, Step.DeclareAttackers, [fresh]);
        Ends(game);
        Assert.Equal(life, Life(game, P1));
        Turn(game, P1, Step.BeginCombat);
        Assert.False(Has(game, fresh, "Haste"));
    }

    [Theory]
    [InlineData(4, "met", true)]
    [InlineData(3, "short", false)]
    [InlineData(4, "lost", false)]
    public void Sabertooth_Outrider_strikes_first_at_total_power_eight(int power, string how, bool first)
    {
        var game = Start();
        Foe(game, 9);
        var other = Mine(game, power);
        var it = Play(game, "Sabertooth Outrider", "{3}{R}");
        Assert.Equal((true, false), (Has(game, it, "Trample"), Has(game, it, "FirstStrike")));
        Attacks(game, [it, other], Lost(game, how, [other]));
        Assert.Equal(first ? "yn" : "nn", Who(game, "FirstStrike", it, other));
        Turn(game, P1);
        Assert.False(Has(game, it, "FirstStrike"));
    }

    [Theory]
    [InlineData(4, "met", "3/3")]
    [InlineData(3, "short", "2/2")]
    [InlineData(4, "lost", "2/2")]
    public void Heir_of_the_Wilds_grows_attacking_beside_a_creature_of_power_four(int power, string how, string size)
    {
        var game = Start();
        Foe(game, 9);
        var other = Mine(game, power);
        var it = Play(game, "Heir of the Wilds", "{1}{G}");
        Assert.True(Has(game, it, "Deathtouch"));
        Attacks(game, [it], Lost(game, how, [other]));
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData(4, "met", 1)]
    [InlineData(3, "short", 0)]
    [InlineData(4, "lost", 0)]
    public void Nasty_Little_Rabbit_gets_a_counter_in_your_combat_beside_a_creature_of_power_four(int power, string how, int counters)
    {
        var game = Start();
        Foe(game, 9);
        var other = Mine(game, power);
        var it = Play(game, "Nasty Little Rabbit", "{G}");
        When(game, Step.BeginCombat, P0, Lost(game, how, [other]));
        Assert.Equal(counters, Counters(game, it));
        When(game, Step.BeginCombat, P1);
        Assert.Equal(counters, Counters(game, it));
    }

    // ---- Metalcraft ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("met", Zone.Hand)]
    [InlineData("short", Zone.Battlefield)]
    [InlineData("lost", Zone.Battlefield)]
    public void Lumengrid_Drake_returns_a_creature_at_metalcraft(string how, Zone zone)
    {
        var game = Start(new Do("Rock|Foe"));
        var rocks = Metalcraft(game, how);
        var foe = Foe(game);
        var it = Enters(game, "Lumengrid Drake", "{3}{U}", Lost(game, how, rocks));
        Assert.Equal((zone, true, Zone.Battlefield), (In(game, foe), Has(game, it, "Flying"), In(game, it)));
    }

    [Theory]
    [InlineData("met", 36)]
    [InlineData("short", 40)]
    [InlineData("lost", 40)]
    public void Screeching_Silcaw_mills_the_player_it_hits_at_metalcraft(string how, int library)
    {
        var game = Start();
        var rocks = Metalcraft(game, how);
        var it = Play(game, "Screeching Silcaw", "{1}{U}");
        Assert.True(Has(game, it, "Flying"));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(40, Library(game, P1));
        Attacks(game, [it]);
        Blocks(game);
        Strikes(game, Lost(game, how, rocks));
        Assert.Equal((18, library, 40), (Life(game, P1), Library(game, P1), Library(game)));
    }

    [Theory]
    [InlineData("met", 24, 16)]
    [InlineData("short", 20, 20)]
    [InlineData("lost", 20, 20)]
    public void Bleak_Coven_Vampires_drain_four_at_metalcraft(string how, int mine, int theirs)
    {
        var game = Start(new Do("P1"));
        var rocks = Metalcraft(game, how);
        Enters(game, "Bleak Coven Vampires", "{3}{B}{B}", Lost(game, how, rocks));
        Assert.Equal((mine, theirs), Lives(game));
    }

    [Theory]
    [InlineData("met", "1/1 2/2 5/5", "nny")]
    [InlineData("short", "4/4 5/5 5/5", "yyy")]
    [InlineData("lost", "4/4 5/5 5/5", "yyy")]
    public void Vedalken_Humiliator_humbles_the_creatures_of_the_opponent_at_metalcraft(string how, string sizes, string flying)
    {
        var game = Start();
        var rocks = Metalcraft(game, how);
        ObjectId[] all = [Foe(game, 4, 4, keywords: "Flying"), Foe(game, 4, 4, keywords: "Flying"), Mine(game, 5, 5, keywords: "Flying")];
        Count(game, all[1], "+1/+1", 1);
        var it = Play(game, "Vedalken Humiliator", "{3}{U}");
        Attacks(game, [it], Lost(game, how, rocks));
        var late = Foe(game, 4, 4, "Late", keywords: "Flying");
        Assert.Equal((sizes + " 4/4", flying + "y", "3/4"), (PTs(game, [.. all, late]), Who(game, "Flying", [.. all, late]), PT(game, it)));
        Turn(game, P1);
        Assert.Equal(("4/4 5/5 5/5", "yyy"), (PTs(game, all), Who(game, "Flying", all)));
    }

    [Theory]
    [InlineData("met", "6/6", true)]
    [InlineData("short", "3/3", false)]
    [InlineData("lost", "3/3", false)]
    public void Blade_Tribe_Berserkers_come_raging_at_metalcraft(string how, string size, bool haste)
    {
        var game = Start();
        var rocks = Metalcraft(game, how);
        var it = Enters(game, "Blade-Tribe Berserkers", "{3}{R}", Lost(game, how, rocks));
        foreach (var rock in rocks.Where(x => In(game, x) == Zone.Battlefield)) Dies(game, rock);
        Assert.Equal((size, haste), (PT(game, it), Has(game, it, "Haste")));
        Turn(game, P1);
        Assert.Equal(("3/3", false), (PT(game, it), Has(game, it, "Haste")));
    }

    // ---- Coven ---------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("met", "Battlefield,Graveyard", "Battlefield,Battlefield")]
    [InlineData("short", "Graveyard,Graveyard", "Graveyard,Graveyard")]
    [InlineData("lost", "Graveyard,Graveyard", "Graveyard,Graveyard")]
    public void Redemption_Choir_returns_a_cheap_permanent_as_it_enters_and_attacks_with_a_coven(string how, string entered, string attacked)
    {
        var game = Start(new Do("Dear|Rite|Relic|Forest"));
        var coven = Coven(game, how);
        Bury(game, P0, Thing("Dear", "{4}", "Artifact"), Rite);
        ObjectId[] old = [Bury(game, P0, Thing("Relic", "{3}", "Artifact"))[0], Bury(game, P0, Cards.Basic("Forest"))[0]];
        var it = Enters(game, "Redemption Choir", "{2}{W}{W}", Lost(game, how, coven));
        Assert.Equal((entered, true), (Zones(game, old), Has(game, it, "Lifelink")));
        game.Emit(new SummoningSicknessCleared(P0));
        Attacks(game, [it]);
        Assert.Equal((attacked, "Dear,Rite"), (Zones(game, old), string.Join(",", Names(game, Zone.Graveyard).Split(',').Where(x => x is "Dear" or "Rite"))));
    }

    [Theory]
    [InlineData("met", 2, 17)]
    [InlineData("met", 3, 20)]
    [InlineData("short", 2, 20)]
    [InlineData("lost", 2, 20)]
    public void Harvesttide_Sentry_gets_past_weak_creatures_with_a_coven(string how, int power, int life)
    {
        var game = Start();
        var coven = Coven(game, how);
        var wall = Foe(game, power, 9);
        var it = Play(game, "Harvesttide Sentry", "{1}{G}");
        When(game, Step.BeginCombat, P0, Lost(game, how, coven));
        Combat(game, Step.DeclareAttackers, [it]);
        Ends(game, (wall, it));
        Assert.Equal((life, life == 17 ? Zone.Battlefield : Zone.Graveyard), (Life(game, P1), In(game, it)));
        if (life == 20) return;
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Dies(game, coven[0]);
        Fight(game, [it], (wall, it));
        Assert.Equal((life, "3"), (Life(game, P1), Damages(game, wall)));
    }

    [Theory]
    [InlineData("Stalwart Pathlighter", "{2}{W}", "Vigilance", "met", "3/1 1/1 2/2 1/9", "Indestructible", "yyyn")]
    [InlineData("Stalwart Pathlighter", "{2}{W}", "Vigilance", "short", "3/1 1/1 1/2 1/9", "Indestructible", "nnnn")]
    [InlineData("Stalwart Pathlighter", "{2}{W}", "Vigilance", "lost", "3/1 1/1", "Indestructible", "nn")]
    [InlineData("Duelcraft Trainer", "{3}{W}", "FirstStrike", "met", "3/3 1/1 2/2 1/9", "DoubleStrike", "nynn")]
    [InlineData("Duelcraft Trainer", "{3}{W}", "FirstStrike", "short", "3/3 1/1 1/2 1/9", "DoubleStrike", "nnnn")]
    [InlineData("Duelcraft Trainer", "{3}{W}", "FirstStrike", "lost", "3/3 1/1", "DoubleStrike", "nn")]
    [InlineData("Dawnhart Wardens", "{1}{G}{W}", "Vigilance", "met", "4/3 2/1 3/2 1/9", "Menace", "nnnn")]
    [InlineData("Dawnhart Wardens", "{1}{G}{W}", "Vigilance", "short", "3/3 1/1 1/2 1/9", "Menace", "nnnn")]
    [InlineData("Dawnhart Wardens", "{1}{G}{W}", "Vigilance", "lost", "3/3 1/1", "Menace", "nn")]
    public void Stalwart_Pathlighter_Duelcraft_Trainer_and_Dawnhart_Wardens_help_in_your_combat_with_a_coven(string name, string mana, string own, string how, string sizes, string keyword, string has)
    {
        var game = Start(new Do("Theirs|One"));
        var coven = Coven(game, how);
        var it = Play(game, name, mana);
        Assert.True(Has(game, it, own));
        When(game, Step.BeginCombat, P0, Lost(game, how, coven));
        ObjectId[] all = how == "lost" ? [it, coven[0]] : [it, .. coven, game.State.Battlefield.First(x => x.Card.Name == "Theirs").Id];
        Assert.Equal((sizes, has), (PTs(game, all), Who(game, keyword, all)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("1/1", false), (PT(game, coven[0]), Has(game, coven[0], keyword)));
    }

    // ---- Descend, threshold --------------------------------------------------------------------------------------

    [Theory]
    [InlineData("met", Zone.Hand)]
    [InlineData("short", Zone.Battlefield)]
    [InlineData("lost", Zone.Battlefield)]
    public void Council_of_Echoes_returns_another_nonland_permanent_at_descend_four(string how, Zone zone)
    {
        var game = Start(new Do("Council of Echoes|Plains|Foe"));
        var grave = Descend(game, how);
        Put(game, "Plains", P1);
        var foe = Foe(game);
        var it = Enters(game, "Council of Echoes", "{4}{U}{U}", Lost(game, how, grave));
        Assert.Equal((zone, Zone.Battlefield, true, 1), (In(game, foe), In(game, it), Has(game, it, "Flying"), On(game, "Plains", P1)));
    }

    [Theory]
    [InlineData("met", "Idol")]
    [InlineData("short", "")]
    [InlineData("lost", "")]
    public void Coati_Scavenger_returns_a_permanent_card_at_descend_four(string how, string hand)
    {
        var game = Start(new Do("Trick|Rite|Idol"));
        var grave = Descend(game, how);
        Enters(game, "Coati Scavenger", "{2}{G}", Lost(game, how, grave));
        Assert.Equal(hand, Names(game, Zone.Hand));
    }

    [Theory]
    [InlineData("met", "Dusk,Idol,Old")]
    [InlineData("short", "Dusk")]
    public void Bygone_Marvels_returns_three_cards_at_descend_eight(string how, string hand)
    {
        var game = Start(new Once("Trick", "Dusk", "Idol", "Old"));
        Bury(game, P0, Thing("Dusk", "{3}", "Enchantment"));
        Descend(game, how, 7);
        var it = Play(game, "Bygone Marvels", "{G}{G}");
        Assert.Equal((hand, Zone.Exile), (Names(game, Zone.Hand), In(game, it)));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    [InlineData("lost", 0)]
    public void Malamet_Veteran_puts_a_counter_on_a_creature_attacking_at_descend_four(string how, int counters)
    {
        var game = Start(new Do("Foe"));
        var grave = Descend(game, how);
        var foe = Foe(game);
        var it = Play(game, "Malamet Veteran", "{4}{G}");
        Assert.True(Has(game, it, "Trample"));
        Attacks(game, [it], Lost(game, how, grave));
        Assert.Equal((counters, 0), (Counters(game, foe), Counters(game, it)));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    [InlineData("lost", 0)]
    public void Stinging_Cave_Crawler_draws_for_a_life_attacking_at_descend_four(string how, int drawn)
    {
        var game = Start();
        var grave = Descend(game, how);
        var it = Play(game, "Stinging Cave Crawler", "{2}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Attacks(game, [it], Lost(game, how, grave));
        Assert.Equal((drawn, (20 - drawn, 20)), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("met", "Plains|Foe", Zone.Hand, Zone.Battlefield)]
    [InlineData("met", "Tidecaller Mentor", Zone.Battlefield, Zone.Hand)]
    [InlineData("short", "Foe", Zone.Battlefield, Zone.Battlefield)]
    [InlineData("lost", "Foe", Zone.Battlefield, Zone.Battlefield)]
    public void Tidecaller_Mentor_returns_a_nonland_permanent_at_threshold(string how, string at, Zone foes, Zone its)
    {
        var game = Start(new Do(at));
        var grave = Threshold(game, how);
        Put(game, "Plains", P1);
        var foe = Foe(game);
        var it = Enters(game, "Tidecaller Mentor", "{1}{U}{B}", Lost(game, how, grave));
        Assert.Equal((foes, its), (In(game, foe), In(game, it)));
        if (its == Zone.Battlefield) Assert.True(Has(game, it, "Menace"));
    }

    [Theory]
    [InlineData("met", true, "8/8 Blue Creature Octopus")]
    [InlineData("met", false, "")]
    [InlineData("short", true, "")]
    [InlineData("lost", true, "")]
    public void Kiora_the_Rising_Tide_loots_and_calls_the_Scion_at_threshold(string how, bool yes, string made)
    {
        var game = Start(new Do("Rock", yes: yes));
        Hold(game, Rock, 2);
        var grave = Threshold(game, how, 5);
        var it = Play(game, "Kiora, the Rising Tide", "{2}{U}");
        Assert.Equal(("Forest,Forest", 2, 38), (Names(game, Zone.Hand), Names(game, Zone.Graveyard).Split(',').Count(x => x == "Rock"), Library(game)));
        Attacks(game, [it], Lost(game, how, grave));
        Assert.Equal(made, Made(game));
        if (made != "")
            Assert.Equal(("Scion of the Deep", true), (Tokens(game)[0].Card.Name, Now(game, Tokens(game)[0].Id).Supertypes.Contains("Legendary")));
    }

    [Theory]
    [InlineData("met", "5/4")]
    [InlineData("short", "3/4")]
    [InlineData("lost", "3/4")]
    public void Crypt_Feaster_is_stronger_attacking_at_threshold(string how, string size)
    {
        var game = Start();
        var grave = Threshold(game, how);
        var it = Play(game, "Crypt Feaster", "{3}{B}");
        Assert.True(Has(game, it, "Menace"));
        Attacks(game, [it], Lost(game, how, grave));
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("3/4", PT(game, it));
    }

    [Fact]
    public void Persistent_Marshstalker_is_stronger_for_each_other_rat_of_yours()
    {
        var game = Start();
        var it = Play(game, "Persistent Marshstalker", "{1}{B}");
        Foe(game, type: "Rat");
        Mine(game);
        Assert.Equal("3/1", PT(game, it));
        Some(game, Body("Rat", type: "Rat"), 2);
        Assert.Equal("5/1", PT(game, it));
    }

    [Theory]
    [InlineData("met", "Rat", true, 3, 14)]
    [InlineData("met", "Rat", false, 3, 18)]
    [InlineData("met", "Rat", true, 2, 18)]
    [InlineData("met", "Bear", true, 3, 18)]
    [InlineData("short", "Rat", true, 3, 18)]
    [InlineData("lost", "Rat", true, 3, 18)]
    public void Persistent_Marshstalker_joins_attacking_rats_from_the_graveyard_at_threshold(string how, string type, bool yes, int swamps, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Persistent Marshstalker", P0, Zone.Graveyard);
        var grave = Threshold(game, how, 6);
        var lands = Some(game, Cards.Basic("Swamp"), swamps);
        var rat = Mine(game, type: type);
        Attacks(game, [rat], Lost(game, how, grave));
        var back = life == 14;
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 3 : 0), (In(game, it), lands.Count(x => Tapped(game, x))));
        if (back) Assert.Equal((true, true), (Tapped(game, it), game.State.Object(it).Attacking));
        Ends(game);
        Assert.Equal(life, Life(game, P1));
    }

    // ---- Hellbent ------------------------------------------------------------------------------------------------

    /// <summary>An empty hand, one with a card, or one that gets a card while the ability waits.</summary>
    static Action Hellbent(Game game, string how)
    {
        if (how == "short") Hold(game, Rock);
        return how == "lost" ? () => Hold(game, Rock) : null;
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 2)]
    [InlineData("lost", 2)]
    public void Headless_Specter_has_a_card_discarded_at_random_when_hellbent(string how, int left)
    {
        var theirs = new Asked(new Do());
        var game = Start(second: theirs);
        var it = Play(game, "Headless Specter", "{1}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Hold(game, Trick, 2, P1);
        var meanwhile = Hellbent(game, how);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(2, Hand(game, P1));
        Attacks(game, [it]);
        Blocks(game);
        Strikes(game, meanwhile);
        Assert.Equal((17, left, 2 - left), (Life(game, P1), Hand(game, P1), Grave(game, P1)));
        Assert.DoesNotContain(theirs.Prompts, x => x.Contains("discard", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(5, 0)]
    public void Jagged_Poppet_costs_you_a_card_for_each_damage_dealt_to_it(int damage, int left)
    {
        var game = Start();
        var it = Play(game, "Jagged Poppet", "{1}{B}{R}");
        Hold(game, Rock, 3);
        Hold(game, Rock, 3, P1);
        Hit(game, Foe(game), it, damage);
        Assert.Equal((left, 3), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("met", "Trick")]
    [InlineData("short", "Rock,Rock,Rock,Rock,Trick")]
    [InlineData("lost", "Rock,Rock,Rock,Rock,Trick")]
    public void Jagged_Poppet_has_cards_discarded_equal_to_its_damage_when_hellbent(string how, string hand)
    {
        var game = Start(second: new Do("Rock"));
        var it = Put(game, "Jagged Poppet");
        Count(game, it, "+1/+1", 1);
        Hold(game, Trick, 1, P1);
        Hold(game, Rock, 4, P1);
        var meanwhile = Hellbent(game, how);
        Attacks(game, [it]);
        Blocks(game);
        Strikes(game, meanwhile);
        Assert.Equal((16, hand), (Life(game, P1), Names(game, Zone.Hand, P1)));
    }

    [Theory]
    [InlineData("met", "1/1")]
    [InlineData("short", "4/4")]
    [InlineData("lost", "4/4")]
    public void Slaughterhouse_Bouncer_shrinks_a_creature_as_it_dies_when_hellbent(string how, string size)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Slaughterhouse Bouncer", "{4}{B}");
        var foe = Foe(game, 4, 4);
        var meanwhile = Hellbent(game, how);
        game.MoveToZone(it, Zone.Graveyard);
        Waits(game, meanwhile);
        Assert.Equal(size, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    // ---- Morbid --------------------------------------------------------------------------------------------------

    /// <summary>A creature of the other player dies; or else one of yours leaves without dying, and something dies that is none.</summary>
    static void Morbid(Game game, string how)
    {
        if (how == "met")
        {
            Dies(game, Foe(game, name: "Gone"));
            return;
        }
        game.MoveToZone(Mine(game, name: "Back"), Zone.Library);
        Dies(game, Put(game, Rock, P1));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    public void Woodland_Sleuth_finds_a_creature_card_at_random_after_a_death(string how, int found)
    {
        var mine = new Asked(new Do());
        var game = Start(mine);
        Bury(game, P0, Trick, Creature("Old"), Trick, Creature("Old"), Rock);
        Morbid(game, how);
        Play(game, "Woodland Sleuth", "{3}{G}");
        Assert.Equal((found > 0 ? "Old" : "", 5 - found), (Names(game, Zone.Hand), Grave(game)));
        Assert.Empty(mine.Prompts);
    }

    [Fact]
    public void Woodland_Sleuth_dying_in_response_can_find_itself()
    {
        var game = Start();
        Bury(game, P0, Trick, Rock);
        Morbid(game, "met");
        ObjectId it = default;
        it = Enters(game, "Woodland Sleuth", "{3}{G}", () => game.MoveToZone(game.State.Battlefield.Single(x => x.Card.Name == "Woodland Sleuth").Id, Zone.Graveyard));
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("met", "2/2 Black Creature Zombie")]
    [InlineData("short", "")]
    public void Wakedancer_wakes_a_zombie_after_a_death(string how, string made)
    {
        var game = Start();
        Morbid(game, how);
        Play(game, "Wakedancer", "{2}{B}");
        Assert.Equal(made, Made(game));
    }

    [Theory]
    [InlineData(0, "met", Zone.Graveyard)]
    [InlineData(1, "met", Zone.Graveyard)]
    [InlineData(0, "short", Zone.Battlefield)]
    public void Reaper_from_the_Abyss_destroys_a_creature_that_is_no_demon_in_each_end_step_after_a_death(int whose, string how, Zone zone)
    {
        var game = Start(new Do("Reaper from the Abyss|Imp|Foe"));
        var it = Play(game, "Reaper from the Abyss", "{3}{B}{B}{B}");
        var (imp, foe) = (Foe(game, name: "Imp", type: "Demon"), Foe(game));
        if (whose == 1) Turn(game, P1);
        Morbid(game, how);
        When(game, Step.End, new PlayerId(whose));
        Assert.Equal((zone, "Battlefield,Battlefield", true), (In(game, foe), Zones(game, it, imp), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("met", 25)]
    [InlineData("short", 20)]
    public void Hollowhenge_Scavenger_gains_five_life_after_a_death(string how, int life)
    {
        var game = Start();
        Morbid(game, how);
        Play(game, "Hollowhenge Scavenger", "{3}{G}{G}");
        Assert.Equal((life, 20), Lives(game));
    }

    [Theory]
    [InlineData("met", "Colorless Artifact Clue")]
    [InlineData("short", "")]
    public void Funnel_Web_Recluse_investigates_after_a_death(string how, string made)
    {
        var game = Start();
        Morbid(game, how);
        var it = Play(game, "Funnel-Web Recluse", "{4}{G}");
        Assert.Equal((made, true), (Made(game), Has(game, it, "Reach")));
        if (made == "") return;
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(0, "met", 2)]
    [InlineData(0, "short", 1)]
    [InlineData(1, "met", 1)]
    public void Muster_the_Departed_brings_a_spirit_and_populates_at_your_end_step_after_a_death(int whose, string how, int spirits)
    {
        var game = Start();
        Mine(game);
        Play(game, "Muster the Departed", "{2}{W}");
        Assert.Equal("1/1 White Creature Spirit", Made(game));
        if (whose == 1) Turn(game, P1);
        Morbid(game, how);
        When(game, Step.End, new PlayerId(whose));
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 White Creature Spirit", spirits)), Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(0, "met", true, 1)]
    [InlineData(1, "met", true, 1)]
    [InlineData(0, "met", false, 0)]
    [InlineData(0, "short", true, 0)]
    public void Deathreap_Ritual_may_draw_a_card_in_each_end_step_after_a_death(int whose, string how, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        if (whose == 1) Turn(game, P1);
        Morbid(game, how);
        Morbid(game, how);
        if (whose == 1) Put(game, "Deathreap Ritual"); else Play(game, "Deathreap Ritual", "{2}{B}{G}");
        When(game, Step.End, new PlayerId(whose));
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("met", "1/1")]
    [InlineData("short", "5/5")]
    public void Morkrut_Banshee_shrinks_a_creature_by_four_after_a_death(string how, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        Morbid(game, how);
        Play(game, "Morkrut Banshee", "{3}{B}{B}");
        Assert.Equal(size, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData(0, "met", 2)]
    [InlineData(0, "short", 0)]
    [InlineData(1, "met", 0)]
    public void Needletooth_Pack_strengthens_a_creature_of_yours_at_your_end_step_after_a_death(int whose, string how, int counters)
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Needletooth Pack", "{3}{G}{G}");
        if (whose == 1) Turn(game, P1);
        Morbid(game, how);
        When(game, Step.End, new PlayerId(whose));
        Assert.Equal((counters, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Theory]
    [InlineData("met", 2)]
    [InlineData("short", 0)]
    public void Ulvenwald_Bear_puts_two_counters_on_a_creature_after_a_death(string how, int counters)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Morbid(game, how);
        Play(game, "Ulvenwald Bear", "{2}{G}");
        Assert.Equal(counters, Counters(game, foe));
    }

    [Theory]
    [InlineData(0, "met", 1)]
    [InlineData(1, "met", 1)]
    [InlineData(1, "short", 0)]
    public void Vashta_Nerada_grow_in_each_end_step_after_a_death(int whose, string how, int counters)
    {
        var game = Start();
        var it = Play(game, "Vashta Nerada", "{2}{B}");
        var (foe, shade) = (Foe(game), Foe(game, name: "Shade", keywords: "Shadow"));
        Fight(game, [it], (foe, it));
        Assert.Equal(19, Life(game, P1));
        Combat(game, Step.Main2, []);
        game.Emit(new Untapped(it));
        Fight(game, [it], (shade, it));
        Assert.Equal((19, "2,1", Zone.Battlefield), (Life(game, P1), Damages(game, it, shade), In(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        if (whose == 1) Turn(game, P1);
        Morbid(game, how);
        When(game, Step.End, new PlayerId(whose));
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData(0, "met", 1)]
    [InlineData(0, "short", 0)]
    [InlineData(1, "met", 0)]
    public void Cackling_Prowler_grows_at_your_end_step_after_a_death(int whose, string how, int counters)
    {
        var game = Start();
        var it = Play(game, "Cackling Prowler", "{3}{G}");
        if (whose == 1) Turn(game, P1);
        Morbid(game, how);
        When(game, Step.End, new PlayerId(whose));
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("{1}{B}{B}", Zone.Battlefield)]
    [InlineData("{3}{B}{B}", Zone.Graveyard)]
    public void Cackling_Prowler_wards_for_two(string pool, Zone zone)
    {
        var game = Start();
        var it = Put(game, "Cackling Prowler");
        var murder = Hold(game, Named("Murder"), 1, P1)[0];
        Pool(game, pool, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == murder), P1);
        Settle(game);
        Assert.Equal((zone, Zone.Graveyard, 0), (In(game, it), In(game, murder), game.State.Player(P1).Pool.Total));
    }

    [Theory]
    [InlineData(0, "met", false)]
    [InlineData(1, "met", false)]
    [InlineData(0, "short", true)]
    public void Slumbering_Cerberus_untaps_only_in_end_steps_after_a_death(int whose, string how, bool tapped)
    {
        var game = Start();
        var it = Play(game, "Slumbering Cerberus", "{1}{R}");
        game.Emit(new Tapped(it));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, it));
        if (whose == 1) Turn(game, P1);
        Morbid(game, how);
        When(game, Step.End, new PlayerId(whose));
        Assert.Equal(tapped, Tapped(game, it));
    }

    // ---- Revolt --------------------------------------------------------------------------------------------------

    /// <summary>A land of yours goes back to your hand and is gone; or only a permanent of the other player leaves.</summary>
    static void Revolt(Game game, string how)
    {
        var (land, theirs) = (Put(game, "Forest"), Put(game, Rock, P1));
        game.Emit(new Tapped(land));
        game.MoveToZone(how == "met" ? land : theirs, Zone.Exile);
        Settle(game);
    }

    [Theory]
    [InlineData("met", 2)]
    [InlineData("short", 0)]
    public void Hidden_Herbalists_add_mana_after_a_revolt(string how, int mana)
    {
        var game = Start();
        Revolt(game, how);
        Play(game, "Hidden Herbalists", "{1}{G}");
        Assert.Equal((mana, mana), (game.P0().Pool.Of(Color.Green), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("met", Zone.Battlefield)]
    [InlineData("short", Zone.Graveyard)]
    public void Renegade_Rallier_returns_a_cheap_permanent_after_a_revolt(string how, Zone zone)
    {
        var game = Start(new Do("Golem|Rite|Idol"));
        var old = Bury(game, P0, Golem, Rite, Idol);
        Revolt(game, how);
        Play(game, "Renegade Rallier", "{1}{G}{W}");
        Assert.Equal("Graveyard,Graveyard," + zone, Zones(game, old));
    }

    [Theory]
    [InlineData("met", "1/1 Colorless Artifact Creature Servo")]
    [InlineData("short", "")]
    public void Countless_Gears_Renegade_makes_a_servo_after_a_revolt(string how, string made)
    {
        var game = Start();
        Revolt(game, how);
        Play(game, "Countless Gears Renegade", "{1}{W}");
        Assert.Equal(made, Made(game));
    }

    [Theory]
    [InlineData(0, true, "1/1 Colorless Artifact Creature Servo")]
    [InlineData(0, false, "")]
    [InlineData(1, true, "")]
    public void Hidden_Stockpile_sacrifices_to_scry_and_makes_a_servo_at_your_end_step_after_a_revolt(int whose, bool sacrificed, string made)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Hidden Stockpile", "{W}{B}");
        var mine = Mine(game);
        Dies(game, Foe(game));
        if (whose == 1) Turn(game, P1);
        if (sacrificed)
        {
            Pay(game, it, "{1}", "scry");
            Assert.Equal((Zone.Graveyard, 1), (In(game, mine), game.Log.OfType<Scryed>().Single(x => !x.Surveil && x.Player == P0) is var s ? s.Top.Count + s.Bottom.Count : 0));
            Assert.False(Offered(game, it, "{1}", "scry"));
        }
        When(game, Step.End, new PlayerId(whose));
        Assert.Equal(made, Made(game));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    public void Silkweaver_Elite_draws_after_a_revolt(string how, int drawn)
    {
        var game = Start();
        Revolt(game, how);
        var it = Play(game, "Silkweaver Elite", "{2}{G}");
        Assert.Equal((drawn, true), (Hand(game), Has(game, it, "Reach")));
    }

    [Theory]
    [InlineData("met", 25)]
    [InlineData("short", 20)]
    public void Airdrop_Aeronauts_gain_five_life_after_a_revolt(string how, int life)
    {
        var game = Start();
        Revolt(game, how);
        var it = Play(game, "Airdrop Aeronauts", "{3}{W}{W}");
        Assert.Equal(((life, 20), true), (Lives(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("met", "1/1")]
    [InlineData("short", "4/4")]
    public void Vengeful_Rebel_shrinks_a_creature_of_the_opponent_after_a_revolt(string how, string size)
    {
        var game = Start(new Do("Mine|Foe"));
        var (foe, mine) = (Foe(game, 4, 4), Mine(game, 4, 4));
        Revolt(game, how);
        Play(game, "Vengeful Rebel", "{2}{B}");
        Assert.Equal(size + " 4/4", PTs(game, foe, mine));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData(0, "met", 1)]
    [InlineData(0, "short", 0)]
    [InlineData(1, "met", 0)]
    public void Solemn_Recruit_grows_at_your_end_step_after_a_revolt(int whose, string how, int counters)
    {
        var game = Start();
        var it = Play(game, "Solemn Recruit", "{1}{W}{W}");
        Assert.True(Has(game, it, "DoubleStrike"));
        if (whose == 1) Turn(game, P1);
        Revolt(game, how);
        When(game, Step.End, new PlayerId(whose));
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Call_for_Unity_strengthens_your_creatures_for_each_end_step_of_a_revolt()
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Call for Unity", "{3}{W}{W}");
        foreach (var (whose, how, counters) in new[] { (0, "met", 1), (1, "met", 1), (0, "short", 1), (1, "short", 1), (0, "met", 2) })
        {
            if (game.State.ActivePlayer != new PlayerId(whose)) Turn(game, new PlayerId(whose));
            Revolt(game, how);
            When(game, Step.End, new PlayerId(whose));
            Assert.Equal((counters, $"{2 + counters}/{2 + counters} 2/2"), (Counters(game, it, "unity"), PTs(game, mine, foe)));
        }
    }

    // ---- Raid ----------------------------------------------------------------------------------------------------

    /// <summary>You attack this turn with a creature that is gone again; or you did in the last turn, and the other player since.</summary>
    static void Raid(Game game, string how)
    {
        var (mine, foe) = (Mine(game, 0, name: "Raider"), Foe(game, 0, name: "Raider"));
        Fight(game, [mine]);
        if (how != "met")
        {
            Turn(game, P1);
            Fight(game, [foe]);
            Turn(game, P0);
        }
        game.MoveToZone(mine, Zone.Exile);
        game.MoveToZone(foe, Zone.Exile);
        Combat(game, how == "met" ? Step.Main2 : Step.Main1, []);
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    public void Mardu_Warshrieker_adds_mana_after_a_raid(string how, int each)
    {
        var game = Start();
        Raid(game, how);
        Play(game, "Mardu Warshrieker", "{3}{R}");
        var pool = game.P0().Pool;
        Assert.Equal((each, each, each, 3 * each), (pool.Of(Color.Red), pool.Of(Color.White), pool.Of(Color.Black), pool.Total));
    }

    [Theory]
    [InlineData("met", Zone.Battlefield)]
    [InlineData("short", Zone.Graveyard)]
    public void Timely_Hordemate_returns_a_cheap_creature_after_a_raid(string how, Zone zone)
    {
        var game = Start(new Do("Golem|Idol|Old"));
        var old = Bury(game, P0, Golem, Idol, Creature("Old"));
        Raid(game, how);
        Play(game, "Timely Hordemate", "{3}{W}");
        Assert.Equal("Graveyard,Graveyard," + zone, Zones(game, old));
    }

    [Theory]
    [InlineData("met", Zone.Battlefield)]
    [InlineData("short", Zone.Graveyard)]
    [InlineData("shrunk", Zone.Graveyard)]
    public void Alesha_Who_Laughs_at_Fate_grows_and_brings_back_a_creature_within_her_power_after_a_raid(string how, Zone zone)
    {
        var game = Start(new Do("Dear|Idol|Golem"));
        var old = Bury(game, P0, Creature("Dear", cost: "{3}{G}"), Idol, Golem);
        var it = Play(game, "Alesha, Who Laughs at Fate", "{1}{B}{R}");
        Assert.True(Has(game, it, "FirstStrike"));
        if (how == "short") Count(game, it, "+1/+1", 1);
        else Fight(game, [it]);
        Assert.Equal(("3/3", how == "short" ? 20 : 17), (PT(game, it), Life(game, P1)));
        When(game, Step.End, P0, how == "shrunk" ? () => game.Emit(new CountersChanged(it, "+1/+1", -1)) : null);
        Assert.Equal("Graveyard,Graveyard," + zone, Zones(game, old));
    }

    [Theory]
    [InlineData("met", "3/4 White Creature Bird")]
    [InlineData("short", "")]
    public void Wingmate_Roc_brings_its_mate_after_a_raid(string how, string made)
    {
        var game = Start();
        Raid(game, how);
        var it = Play(game, "Wingmate Roc", "{3}{W}{W}");
        Assert.Equal((made, true), (Made(game), Has(game, it, "Flying")));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(false, 23)]
    [InlineData(true, 22)]
    public void Wingmate_Roc_gains_life_for_each_creature_still_attacking(bool removed, int life)
    {
        var game = Start();
        var it = Put(game, "Wingmate Roc");
        ObjectId[] others = [Mine(game), Mine(game), Mine(game, name: "Home")];
        Attacks(game, [it, others[0], others[1]], removed ? () => game.MoveToZone(others[0], Zone.Hand) : null);
        Assert.Equal((life, 20), Lives(game));
    }

    [Theory]
    [InlineData("met", "Colorless Artifact Clue")]
    [InlineData("short", "")]
    public void Fire_Nation_Raider_creates_a_clue_after_a_raid(string how, string made)
    {
        var game = Start();
        Raid(game, how);
        Play(game, "Fire Nation Raider", "{3}{R}");
        Assert.Equal(made, Made(game));
        if (made == "") return;
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("met", "Colorless Artifact Food")]
    [InlineData("short", "")]
    public void Midnight_Snack_creates_a_food_at_your_end_step_after_a_raid(string how, string made)
    {
        var game = Start();
        Play(game, "Midnight Snack", "{2}{B}");
        Raid(game, how);
        When(game, Step.End, P0);
        Assert.Equal(made, Made(game));
        if (made == "") return;
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal((23, 0), (Life(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(false, 14)]
    [InlineData(true, 20)]
    public void Midnight_Snack_takes_the_life_you_gained_this_turn(bool later, int life)
    {
        var game = Start(new Do("P0"));
        var it = Put(game, "Midnight Snack");
        foreach (var change in new[] { 4, -3, 2 }) game.ChangeLife(P0, change, change > 0 ? "gain" : "lose");
        game.ChangeLife(P1, 5, "gain");
        game.ChangeLife(P1, -5, "lose");
        if (later)
        {
            Turn(game, P1);
            Turn(game, P0);
        }
        Pay(game, it, "{2}{B}", "target opponent");
        Assert.Equal(((23, life), Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData("met", "1/1 White Creature Warrior")]
    [InlineData("short", "")]
    public void Mardu_Hordechief_calls_a_warrior_after_a_raid(string how, string made)
    {
        var game = Start();
        Raid(game, how);
        Play(game, "Mardu Hordechief", "{2}{W}");
        Assert.Equal(made, Made(game));
    }

    [Theory]
    [InlineData("met", "1/1 Red Creature Goblin")]
    [InlineData("short", "")]
    public void Searslicer_Goblin_gets_company_at_your_end_step_after_a_raid(string how, string made)
    {
        var game = Start();
        Play(game, "Searslicer Goblin", "{1}{R}");
        Raid(game, how);
        When(game, Step.End, P0);
        Assert.Equal(made, Made(game));
        When(game, Step.End, P1);
        Assert.Equal(made, Made(game));
    }

    [Theory]
    [InlineData("met", "P1", 18, 0)]
    [InlineData("met", "Foe", 20, 2)]
    [InlineData("short", "P1", 20, 0)]
    public void Gorehorn_Raider_deals_two_damage_after_a_raid(string how, string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var foe = Foe(game, 2, 9);
        Raid(game, how);
        Play(game, "Gorehorn Raider", "{4}{R}");
        Assert.Equal((life, damage), (Life(game, P1), game.State.Object(foe).Damage));
    }

    [Theory]
    [InlineData("met", "Trick")]
    [InlineData("short", "Rock,Trick")]
    public void Deadeye_Tormentor_has_the_opponent_discard_after_a_raid(string how, string hand)
    {
        var game = Start(second: new Do("Rock"));
        Hold(game, Trick, 1, P1);
        Hold(game, Rock, 1, P1);
        Hold(game, Rock);
        Raid(game, how);
        Play(game, "Deadeye Tormentor", "{2}{B}");
        Assert.Equal((hand, "Rock"), (Names(game, Zone.Hand, P1), Names(game, Zone.Hand)));
    }

    [Theory]
    [InlineData("met", 14, 0)]
    [InlineData("short", 16, 1)]
    public void Raiders_Wake_punishes_the_opponents_discards_and_has_them_discard_at_your_end_step_after_a_raid(string how, int life, int left)
    {
        var game = Start(new Do("P1"));
        Hold(game, Rock, 3, P1);
        var mine = Hold(game, Rock)[0];
        Play(game, "Raiders' Wake", "{3}{B}");
        game.Discard(P0, mine);
        Settle(game);
        Cast(game, "Mind Rot");
        Assert.Equal(((20, 16), 1), (Lives(game), Hand(game, P1)));
        Raid(game, how);
        When(game, Step.End, P0);
        Assert.Equal(((20, life), left), (Lives(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    public void Skyship_Buccaneer_draws_after_a_raid(string how, int drawn)
    {
        var game = Start();
        Raid(game, how);
        var it = Play(game, "Skyship Buccaneer", "{3}{U}{U}");
        Assert.Equal((drawn, true), (Hand(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("met", 36)]
    [InlineData("short", 40)]
    public void Navigators_Ruin_mills_the_opponent_at_your_end_step_after_a_raid(string how, int library)
    {
        var game = Start();
        Play(game, "Navigator's Ruin", "{2}{U}");
        Raid(game, how);
        When(game, Step.End, P0);
        Assert.Equal((40, library), (Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData("met", true, Zone.Hand)]
    [InlineData("met", false, Zone.Battlefield)]
    [InlineData("short", true, Zone.Battlefield)]
    public void Deadeye_Rig_Hauler_may_return_a_creature_after_a_raid(string how, bool yes, Zone zone)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game);
        Raid(game, how);
        Play(game, "Deadeye Rig-Hauler", "{3}{U}");
        Assert.Equal(zone, In(game, foe));
    }

    [Theory]
    [InlineData("met", "Mine", 1, 0)]
    [InlineData("met", "Aethersphere Harvester", 0, 1)]
    [InlineData("short", "Mine", 0, 0)]
    public void Fire_Nation_Engineer_strengthens_another_creature_or_vehicle_at_your_end_step_after_a_raid(string how, string at, int creature, int vehicle)
    {
        var game = Start(new Do("Fire Nation Engineer|Foe|Rock|" + at));
        Put(game, Rock, P0);
        var (foe, mine, ship) = (Foe(game), Mine(game), Put(game, "Aethersphere Harvester"));
        var it = Play(game, "Fire Nation Engineer", "{2}{B}");
        Raid(game, how);
        When(game, Step.End, P0);
        Assert.Equal((creature, vehicle, 0, 0), (Counters(game, mine), Counters(game, ship), Counters(game, it), Counters(game, foe)));
    }

    [Theory]
    [InlineData("met", 0)]
    [InlineData("short", 1)]
    public void Storm_Fleet_Arsonist_has_the_opponent_sacrifice_what_they_choose_after_a_raid(string how, int plains)
    {
        var game = Start(second: new Do("Plains"));
        var (foe, land) = (Foe(game), Put(game, "Plains", P1));
        Mine(game);
        Raid(game, how);
        Play(game, "Storm Fleet Arsonist", "{4}{R}");
        Assert.Equal((plains, Zone.Battlefield, 1), (On(game, "Plains", P1), In(game, foe), On(game, "Mine")));
    }

    // ---- Infusion, celebration -----------------------------------------------------------------------------------

    [Theory]
    [InlineData(0, "Graveyard,Graveyard,Graveyard")]
    [InlineData(1, "Graveyard,Graveyard,Battlefield")]
    [InlineData(3, "Graveyard,Battlefield,Graveyard")]
    public void Moseo_Veins_New_Dean_brings_back_a_creature_within_the_life_you_gained(int gained, string zones)
    {
        var game = Start(new Do("Idol|Golem|Small"));
        var old = Bury(game, P0, Idol, Golem, Creature("Small", cost: "{G}"));
        var it = Play(game, "Moseo, Vein's New Dean", "{2}{B}");
        Assert.Equal(("1/1 Black Green Creature Pest", true), (Made(game), Has(game, it, "Flying")));
        game.Emit(new SummoningSicknessCleared(P0));
        if (gained > 0) Fight(game, [Tokens(game)[0].Id]);
        Assert.Equal(gained > 0 ? 21 : 20, Life(game));
        if (gained > 1) game.ChangeLife(P0, gained - 1, "gain");
        When(game, Step.End, P0);
        Assert.Equal(zones, Zones(game, old));
    }

    /// <summary>A new turn of yours in which two nonland permanents entered under your control, one of them gone again; or one, a land, and two of the other player.</summary>
    static void Celebrate(Game game, string how)
    {
        Turn(game, P1);
        Turn(game, P0);
        Some(game, Rock, 2, P1);
        Put(game, "Forest");
        foreach (var rock in Some(game, Rock, how == "met" ? 2 : 1).Skip(1)) game.MoveToZone(rock, Zone.Exile);
        Settle(game);
    }

    [Theory]
    [InlineData("met", "4/2")]
    [InlineData("short", "2/2")]
    public void Bespoke_Battlegarb_attaches_itself_when_you_celebrate(string how, string size)
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Bespoke Battlegarb", "{1}{R}");
        Celebrate(game, how);
        When(game, Step.BeginCombat, P0);
        Assert.Equal(size + " 2/2", PTs(game, mine, foe));
    }

    [Fact]
    public void Bespoke_Battlegarb_equips_for_two_as_a_sorcery()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Put(game, "Bespoke Battlegarb");
        OnlyAsASorcery(game, it, "{2}", "equip");
        Pay(game, it, "{2}", "equip");
        Assert.Equal("4/2 2/2", PTs(game, mine, foe));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    public void Lady_of_Laughter_draws_at_your_end_step_when_you_celebrate(string how, int drawn)
    {
        var game = Start();
        var it = Play(game, "Lady of Laughter", "{3}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Celebrate(game, how);
        When(game, Step.End, P0);
        Assert.Equal(drawn, Hand(game));
        Turn(game, P1);
        Some(game, Rock, 2);
        When(game, Step.End, P1);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("met", "3/3")]
    [InlineData("short", "2/2")]
    public void Raging_Battle_Mouse_strengthens_a_creature_in_your_combat_when_you_celebrate(string how, string size)
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Raging Battle Mouse", "{1}{R}");
        Celebrate(game, how);
        When(game, Step.BeginCombat, P0);
        Assert.Equal(size + " 2/2", PTs(game, mine, foe));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2", PT(game, mine));
    }

    /// <summary>The least generic mana a card can be cast for beside the colored mana given; -1 if it can't be.</summary>
    static int Price(Game game, ObjectId card, string colored, PlayerId? by = null)
    {
        for (var n = 0; n <= 15; n++)
            if (Castable(game, card, colored + (n > 0 ? $"{{{n}}}" : ""), by)) return n;
        return -1;
    }

    [Theory]
    [InlineData(false, 1, 2)]
    [InlineData(true, 2, 2)]
    public void Raging_Battle_Mouse_makes_your_second_spell_cheaper_but_not_itself(bool before, int next, int after)
    {
        var game = Start();
        if (before) Cast(game, Rock);
        Play(game, "Raging Battle Mouse", "{1}{R}");
        var spell = Hold(game, Creature("Spell", cost: "{2}{G}"))[0];
        Assert.Equal(next, Price(game, spell, "{G}"));
        Cast(game, Rock);
        Assert.Equal(after, Price(game, spell, "{G}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(2, Price(game, spell, "{G}"));
        Cast(game, Rock);
        Assert.Equal(1, Price(game, spell, "{G}"));
        Assert.Equal(1, Price(game, Hold(game, Creature("Green", cost: "{1}{G}{G}"))[0], "{G}{G}") + 1);
        Turn(game, P1);
        Cast(game, Rock, P1);
        Assert.Equal(2, Price(game, Hold(game, Creature("Spell", cost: "{2}{G}"), 1, P1)[0], "{G}", P1));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    public void Ash_Party_Crasher_grows_attacking_when_you_celebrate(string how, int counters)
    {
        var game = Start();
        var it = Play(game, "Ash, Party Crasher", "{R}{W}");
        Assert.True(Has(game, it, "Haste"));
        Celebrate(game, how);
        Attacks(game, [it]);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("short", 0)]
    public void Pests_of_Honor_grow_in_your_combat_when_you_celebrate(string how, int counters)
    {
        var game = Start();
        var it = Play(game, "Pests of Honor", "{2}{W}");
        Celebrate(game, how);
        When(game, Step.BeginCombat, P0);
        Assert.Equal(counters, Counters(game, it));
        Turn(game, P1);
        Some(game, Rock, 2);
        When(game, Step.BeginCombat, P1);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("met", "3/2", true)]
    [InlineData("short", "2/2", false)]
    public void Belligerent_of_the_Ball_makes_a_creature_menacing_in_your_combat_when_you_celebrate(string how, string size, bool menace)
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Belligerent of the Ball", "{2}{R}");
        Celebrate(game, how);
        When(game, Step.BeginCombat, P0);
        Assert.Equal((size + " 2/2", menace), (PTs(game, mine, foe), Has(game, mine, "Menace")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Menace")));
    }

    // ---- Pack tactics --------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(4, "met", true)]
    [InlineData(3, "short", false)]
    [InlineData(4, "gone", true)]
    public void Battle_Cry_Goblin_gets_a_goblin_beside_it_attacking_with_power_six(int power, string how, bool made)
    {
        var game = Start();
        Mine(game, 9, name: "Home");
        var it = Play(game, "Battle Cry Goblin", "{1}{R}");
        var mine = Mine(game, power);
        Attacks(game, [it, mine], how == "gone" ? () => game.MoveToZone(mine, Zone.Hand) : null);
        Assert.Equal(made ? "1/1 Red Creature Goblin" : "", Made(game));
        Assert.All(Tokens(game), x => Assert.Equal((true, true), (x.Tapped, x.Attacking)));
    }

    [Fact]
    public void Battle_Cry_Goblin_rallies_the_goblins_you_have_then()
    {
        var game = Start();
        var it = Play(game, "Battle Cry Goblin", "{1}{R}");
        ObjectId[] all = [it, Mine(game, type: "Goblin"), Mine(game), Foe(game, type: "Goblin")];
        Pay(game, it, "{1}{R}", "goblins");
        all = [.. all, Mine(game, type: "Goblin", name: "Late")];
        Assert.Equal(("3/2 3/2 2/2 2/2 2/2", "yynnn"), (PTs(game, all), Who(game, "Haste", all)));
        Turn(game, P1);
        Assert.Equal(("2/2 2/2 2/2 2/2 2/2", "nnnnn"), (PTs(game, all), Who(game, "Haste", all)));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 0)]
    public void Intrepid_Outlander_ventures_attacking_with_power_six(int power, int room)
    {
        var game = Start();
        var it = Play(game, "Intrepid Outlander", "{1}{G}");
        Assert.True(Has(game, it, "Reach"));
        Attacks(game, [it, Mine(game, power)]);
        Assert.Equal((room, room > 0), (game.P0().DungeonRoom, game.P0().Dungeon is not null));
    }

    [Theory]
    [InlineData(6, true, "Golem,Idol,Young", 9)]
    [InlineData(6, false, "Drake,Golem,Idol,Young", 14)]
    [InlineData(5, true, "Drake,Golem,Idol,Young", 15)]
    public void Minion_of_the_Mighty_may_bring_a_dragon_attacking_with_power_six(int power, bool yes, string hand, int life)
    {
        var game = Start(new Do("Golem|Idol|Young|Drake", yes: yes));
        foreach (var card in new[] { Golem, Idol, Creature("Young"), Body("Drake", 5, 5, "Dragon") }) Hold(game, card);
        var it = Play(game, "Minion of the Mighty", "{R}");
        Assert.True(Has(game, it, "Menace"));
        Attacks(game, [it, Mine(game, power)]);
        Assert.Equal(hand, Names(game, Zone.Hand));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Drake"), x => Assert.Equal((true, true), (x.Tapped, x.Attacking)));
        Ends(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 0)]
    public void Gnoll_Hunter_grows_attacking_with_power_six(int power, int counters)
    {
        var game = Start();
        var it = Play(game, "Gnoll Hunter", "{1}{G}");
        Attacks(game, [it, Mine(game, power)]);
        Assert.Equal(counters, Counters(game, it));
    }

    // ---- Corrupted -----------------------------------------------------------------------------------------------

    static void Poison(Game game, int theirs, int mine = 5)
    {
        game.Emit(new PoisonChanged(P1, theirs));
        game.Emit(new PoisonChanged(P0, mine));
    }

    [Theory]
    [InlineData(3, "Mine|Rock|Foe", "Graveyard,Battlefield")]
    [InlineData(3, "Mine|Rock|Jace Beleren", "Battlefield,Graveyard")]
    [InlineData(2, "Mine|Rock|Foe", "Battlefield,Battlefield")]
    public void Vivisection_Evangelist_destroys_a_creature_or_planeswalker_of_a_corrupted_opponent(int poison, string at, string zones)
    {
        var game = Start(new Do(at));
        Mine(game);
        Put(game, Rock, P1);
        var (foe, jace) = (Foe(game), Enter(game, "Jace Beleren", P1));
        Poison(game, poison);
        var it = Play(game, "Vivisection Evangelist", "{3}{W}{B}");
        Assert.Equal((zones, true), (Zones(game, foe, jace), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData(3, "2/4 3/3 2/2")]
    [InlineData(2, "1/3 2/2 2/2")]
    public void Incisor_Glider_strengthens_your_creatures_attacking_against_a_corrupted_opponent(int poison, string sizes)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Poison(game, poison);
        var it = Play(game, "Incisor Glider", "{1}{W}");
        Assert.True(Has(game, it, "Flying"));
        Attacks(game, [it]);
        Assert.Equal(sizes, PTs(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("1/3 2/2 2/2", PTs(game, it, mine, foe));
    }

    [Theory]
    [InlineData(1, true, 3, "", 1)]
    [InlineData(1, false, 3, "Forest", 0)]
    [InlineData(0, true, 2, "", 0)]
    public void Contaminant_Grafter_proliferates_once_a_combat_and_draws_against_a_corrupted_opponent(int before, bool yes, int after, string hand, int lands)
    {
        var game = Start(new Do(yes: yes));
        Poison(game, before, 0);
        var it = Play(game, "Contaminant Grafter", "{4}{G}");
        var mine = Mine(game);
        Assert.Equal((true, true), (Has(game, it, "Trample"), Has(game, it, "Toxic")));
        Fight(game, [it, mine]);
        Assert.Equal((after, 13), (game.State.Player(P1).Poison, Life(game, P1)));
        When(game, Step.End, P0);
        Assert.Equal((hand, lands), (Names(game, Zone.Hand), On(game, "Forest")));
        Turn(game, P1);
        When(game, Step.End, P1);
        Assert.Equal(hand, Names(game, Zone.Hand));
    }

    // ---- Void ----------------------------------------------------------------------------------------------------

    const int Flashback = -2, Warp = -12;

    static void As(Game game, ObjectId card, string mana, int way, bool settle = true)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card && x.Alternative == way), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle) Settle(game);
    }

    /// <summary>A nonland permanent of the other player leaves, or a spell is warped, or ("short") only a land of yours leaves.</summary>
    static void Void(Game game, string how)
    {
        if (how == "warp") As(game, Hold(game, Named("Susurian Voidborn"))[0], "{B}", Warp);
        else game.MoveToZone(how == "met" ? Foe(game, name: "Gone") : Put(game, "Forest"), Zone.Exile);
        Settle(game);
    }

    [Theory]
    [InlineData("met", "5/3")]
    [InlineData("warp", "5/3")]
    [InlineData("short", "2/2")]
    public void Hylderblade_attaches_itself_at_your_end_step_in_the_void(string how, string size)
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Hylderblade", "{B}");
        Void(game, how);
        When(game, Step.End, P0);
        Assert.Equal(size + " 2/2", PTs(game, mine, foe));
    }

    [Fact]
    public void Hylderblade_equips_for_four_as_a_sorcery_and_only_attaches_itself_at_your_end_step()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Put(game, "Hylderblade");
        Turn(game, P1);
        Void(game, "met");
        When(game, Step.End, P1);
        Assert.Equal("2/2 2/2", PTs(game, mine, foe));
        Turn(game, P0);
        OnlyAsASorcery(game, it, "{4}", "equip");
        Pay(game, it, "{4}", "equip");
        Assert.Equal("5/3 2/2", PTs(game, mine, foe));
    }

    [Theory]
    [InlineData("met", "2/2 Colorless Artifact Creature Robot")]
    [InlineData("warp", "2/2 Colorless Artifact Creature Robot")]
    [InlineData("short", "")]
    public void Elegy_Acolyte_makes_a_robot_at_your_end_step_in_the_void(string how, string made)
    {
        var game = Start();
        Play(game, "Elegy Acolyte", "{2}{B}{B}");
        Void(game, how);
        When(game, Step.End, P0);
        Assert.Equal(made, Made(game));
    }

    [Fact]
    public void Elegy_Acolyte_draws_once_for_all_your_creatures_that_connect()
    {
        var game = Start();
        var it = Put(game, "Elegy Acolyte");
        var (a, b) = (Mine(game), Mine(game));
        Fight(game, [a, b]);
        Assert.Equal((1, (19, 16)), (Hand(game), Lives(game)));
        Combat(game, Step.Main2, []);
        Hit(game, a, P1, 1, combat: false);
        Assert.Equal(1, Hand(game));
        Fight(game, [it]);
        Assert.Equal((2, (22, 11)), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("met", 1)]
    [InlineData("warp", 1)]
    [InlineData("short", 0)]
    public void Insatiable_Skittermaw_grows_at_your_end_step_in_the_void(string how, int counters)
    {
        var game = Start();
        var it = Play(game, "Insatiable Skittermaw", "{2}{B}");
        Assert.True(Has(game, it, "Menace"));
        Void(game, how);
        When(game, Step.End, P0);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("met", true, 17, Zone.Exile)]
    [InlineData("warp", true, 17, Zone.Exile)]
    [InlineData("met", false, 20, Zone.Exile)]
    [InlineData("short", true, 20, Zone.Graveyard)]
    public void Roving_Actuator_casts_a_copy_of_a_cheap_spell_in_your_graveyard_in_the_void(string how, bool yes, int life, Zone zone)
    {
        var game = Start(new Do("Dear|Rock|Lightning Bolt|P1", yes: yes));
        var old = Bury(game, P0, Thing("Dear", "{3}", "Instant"), Rock, Named("Lightning Bolt"));
        Void(game, how);
        Play(game, "Roving Actuator", "{3}{R}");
        Assert.Equal((life, "Graveyard,Graveyard," + zone), (Life(game, P1), Zones(game, old)));
        Assert.Equal(life == 17 ? 1 : 0, game.Log.OfType<SpellCast>().Count(x => x.Item.Source is { } source && source != old[2] && game.State.Object(source)?.Card.Name == "Lightning Bolt" || x.Item.Description?.Contains("Lightning Bolt") == true));
    }

    // ---- Addendum, undergrowth, chroma, domain, vivid ------------------------------------------------------------

    [Theory]
    [InlineData(Step.Main1, true)]
    [InlineData(Step.Upkeep, false)]
    public void Sentinels_Mark_gives_lifelink_too_cast_in_your_main_phase(Step step, bool links)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Begin(game, step);
        Play(game, "Sentinel's Mark", "{1}{W}");
        Assert.Equal(("3/4", true, links), (PT(game, mine), Has(game, mine, "Vigilance"), Has(game, mine, "Lifelink")));
        Turn(game, P1);
        Assert.Equal(("3/4", true, false), (PT(game, mine), Has(game, mine, "Vigilance"), Has(game, mine, "Lifelink")));
    }

    [Fact]
    public void Izoni_Thousand_Eyed_brings_an_insect_for_each_creature_card_in_your_graveyard_as_it_resolves()
    {
        var game = Start(new Do("Izoni, Thousand-Eyed|Mine"));
        Bury(game, P0, Creature("Old"), Golem, Trick, Rock);
        Bury(game, P1, Creature("Old"));
        var mine = Mine(game);
        var it = Enters(game, "Izoni, Thousand-Eyed", "{2}{B}{B}{G}{G}", () => game.MoveToZone(mine, Zone.Graveyard));
        Assert.Equal("1/1 Black Green Creature Insect; 1/1 Black Green Creature Insect; 1/1 Black Green Creature Insect", Made(game));
        foreach (var left in new[] { 2, 1, 0 })
        {
            Pay(game, it, "{B}{G}", "draw a card");
            Assert.Equal((left, 23 - left, 3 - left), (Tokens(game).Count, Life(game), Hand(game)));
        }
        Assert.False(Offered(game, it, "{B}{G}", "draw a card"));
    }

    static CardDefinition Colored(string name, string cost, params string[] types) => Thing(name, cost, types) with { Colors = [.. ManaCost.Parse(cost).Colored.Keys] };

    [Theory]
    [InlineData("", 1)]
    [InlineData("{2}{W}{W}", 3)]
    public void Springjack_Shepherd_brings_a_goat_for_each_white_mana_symbol_of_your_permanents(string cost, int goats)
    {
        var game = Start();
        if (cost != "") Put(game, Colored("Banner", cost, "Enchantment"), P0);
        Put(game, Colored("Dark", "{B}{B}", "Enchantment"), P0);
        Put(game, Colored("Theirs", "{W}{W}", "Enchantment"), P1);
        Put(game, "Plains");
        game.Emit(new Tapped(game.State.Battlefield.Last().Id));
        Play(game, "Springjack Shepherd", "{3}{W}");
        Assert.Equal(string.Join("; ", Enumerable.Repeat("0/1 White Creature Goat", goats)), Made(game));
    }

    [Theory]
    [InlineData("", "2")]
    [InlineData("{1}{R}{R}{R}", "5")]
    public void Outrage_Shaman_deals_damage_for_each_red_mana_symbol_of_your_permanents(string cost, string damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        if (cost != "") Put(game, Colored("Banner", cost, "Enchantment"), P0);
        Put(game, Colored("Dark", "{B}{B}", "Enchantment"), P0);
        Put(game, Colored("Theirs", "{R}{R}", "Enchantment"), P1);
        Play(game, "Outrage Shaman", "{3}{R}{R}");
        Assert.Equal((damage, 20), (Damages(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData("", 20)]
    [InlineData("Mountain Mountain Tropical_Island", 17)]
    public void Merias_Outrider_deals_damage_for_each_basic_land_type_of_yours(string lands, int life)
    {
        var game = Start();
        Put(game, "Plains", P1);
        foreach (var land in lands.Split(' ', StringSplitOptions.RemoveEmptyEntries)) game.Emit(new Tapped(Put(game, land.Replace('_', ' '))));
        var it = Play(game, "Meria's Outrider", "{4}{R}");
        Assert.Equal(((20, life), true), (Lives(game), Has(game, it, "Reach")));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("{U}{U} {R}{G}", 3)]
    public void Shinestriker_draws_for_each_color_among_your_permanents(string costs, int drawn)
    {
        var game = Start();
        foreach (var cost in costs.Split(' ', StringSplitOptions.RemoveEmptyEntries)) Put(game, Colored("Banner", cost, "Enchantment"), P0);
        Put(game, Rock, P0);
        game.Emit(new Tapped(Put(game, "Plains")));
        Put(game, Colored("Theirs", "{W}{B}", "Enchantment"), P1);
        var it = Play(game, "Shinestriker", "{4}{U}{U}");
        Assert.Equal((drawn, true), (Hand(game), Has(game, it, "Flying")));
    }

    // ---- Enrage --------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void Polyraptor_makes_another_of_itself_when_dealt_damage_dying_too(int damage)
    {
        var game = Start();
        var it = Play(game, "Polyraptor", "{6}{G}{G}");
        var foe = Foe(game);
        game.Emit(new CountersChanged(it, "+1/+1", damage == 2 ? 1 : 0));
        Hit(game, foe, it, damage);
        var token = Tokens(game).Single();
        Assert.Equal((damage == 2 ? Zone.Battlefield : Zone.Graveyard, "5/5 Green Creature Dinosaur", "Polyraptor", 0), (In(game, it), Looks(game, token.Id), token.Card.Name, token.Damage));
        Hit(game, foe, token.Id, 1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Raptor Hatchling", "{1}{R}", 1, "3/3 Green Creature Dinosaur", true)]
    [InlineData("Overgrown Armasaur", "{3}{G}{G}", 1, "1/1 Green Creature Saproling", false)]
    [InlineData("Overgrown Armasaur", "{3}{G}{G}", 4, "1/1 Green Creature Saproling", false)]
    public void Raptor_Hatchling_and_Overgrown_Armasaur_leave_a_token_when_dealt_damage(string name, string mana, int damage, string made, bool trample)
    {
        var game = Start();
        var it = Play(game, name, mana);
        var foe = Foe(game);
        Hit(game, it, foe, 1);
        Assert.Empty(Tokens(game));
        Hit(game, foe, it, damage);
        Assert.Equal((made, trample), (Made(game), Has(game, Tokens(game)[0].Id, "Trample")));
    }

    [Theory]
    [InlineData(1, Zone.Battlefield)]
    [InlineData(2, Zone.Graveyard)]
    public void Needletooth_Raptor_strikes_back_at_a_creature_of_the_opponent(int damage, Zone zone)
    {
        var game = Start(new Do("Mine|Foe"));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game, 2, 9));
        var it = Play(game, "Needletooth Raptor", "{3}{R}");
        Hit(game, mine, it, damage);
        Assert.Equal(("5,0", zone), (Damages(game, foe, mine), In(game, it)));
    }

    [Fact]
    public void Needletooth_Raptor_strikes_back_once_at_two_blockers()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 15);
        ObjectId[] wall = [Foe(game, 1, 9, "Wall"), Foe(game, 1, 9, "Wall")];
        var it = Put(game, "Needletooth Raptor");
        Fight(game, [it], (wall[0], it), (wall[1], it));
        Assert.Equal("5", Damages(game, foe));
    }

    [Theory]
    [InlineData("P0|Foe|P1", 18, 3)]
    [InlineData("P0|Foe|Jace Beleren", 20, 1)]
    public void Frilled_Deathspitter_spits_at_the_opponent_or_a_planeswalker(string at, int life, int loyalty)
    {
        var game = Start(new Do(at));
        var (foe, jace) = (Foe(game, 2, 9), Enter(game, "Jace Beleren", P1));
        var it = Play(game, "Frilled Deathspitter", "{2}{R}");
        Hit(game, foe, it, 2);
        Assert.Equal(((20, life), loyalty, "0", Zone.Graveyard), (Lives(game), Counters(game, jace, "loyalty"), Damages(game, foe), In(game, it)));
    }

    // ---- Magecraft, flurry, repartee, paradox --------------------------------------------------------------------

    [Fact]
    public void Sedgemoor_Witch_brings_a_pest_for_each_instant_or_sorcery_you_cast_or_copy()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var it = Play(game, "Sedgemoor Witch", "{2}{B}");
        Assert.True(Has(game, it, "Menace"));
        Cast(game, Rock);
        Cast(game, Trick, P1);
        Assert.Empty(Tokens(game));
        Cast(game, Rite);
        Assert.Equal("1/1 Black Green Creature Pest", Made(game));
        Cast(game, "Lightning Bolt", settle: false);
        Cast(game, "Twincast");
        Assert.Equal((4, 14), (Tokens(game).Count, Life(game, P1)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(21, Life(game));
    }

    [Theory]
    [InlineData(true, 17, Zone.Graveyard)]
    [InlineData(false, 20, Zone.Battlefield)]
    public void Sedgemoor_Witch_wards_for_three_life(bool pays, int life, Zone zone)
    {
        var game = Start(second: new Do("Sedgemoor Witch", yes: pays));
        var it = Put(game, "Sedgemoor Witch");
        Cast(game, "Murder", P1);
        Assert.Equal((life, zone), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Storm_Kiln_Artist_makes_treasures_and_grows_with_your_artifacts()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        Put(game, Rock, P1);
        var it = Play(game, "Storm-Kiln Artist", "{3}{R}");
        Assert.Equal("2/2", PT(game, it));
        Put(game, Rock, P0);
        Assert.Equal("3/2", PT(game, it));
        Cast(game, Rite);
        Assert.Equal(("Colorless Artifact Treasure", "4/2"), (Made(game), PT(game, it)));
        Cast(game, "Lightning Bolt", settle: false);
        Cast(game, "Twincast");
        Assert.Equal((4, "7/2"), (Tokens(game).Count, PT(game, it)));
        Cast(game, Creature("Later"));
        Cast(game, Trick, P1);
        Assert.Equal(4, Tokens(game).Count);
        var spell = Hold(game, Thing("Bluish", "{U}", "Enchantment"))[0];
        Assert.True(Castable(game, spell, ""));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 3), (In(game, spell), Tokens(game).Count));
    }

    [Fact]
    public void Wingblade_Disciple_brings_a_bird_for_your_second_spell_each_turn()
    {
        var game = Start();
        var it = Play(game, "Wingblade Disciple", "{2}{U}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Trick, P1);
        Cast(game, Trick, P1);
        Assert.Empty(Tokens(game));
        Cast(game, Rock);
        Assert.Equal(("1/1 White Creature Bird", true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
        Cast(game, Rock);
        Turn(game, P1);
        Cast(game, Trick);
        Assert.Single(Tokens(game));
        Cast(game, Trick);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Devoted_Duelist_burns_the_opponent_for_your_second_spell_each_turn()
    {
        var game = Start();
        var it = Play(game, "Devoted Duelist", "{1}{R}");
        Assert.True(Has(game, it, "Haste"));
        Cast(game, Trick, P1);
        Cast(game, Trick, P1);
        Assert.Equal((20, 20), Lives(game));
        Cast(game, Rock);
        Cast(game, Rock);
        Assert.Equal((20, 19), Lives(game));
        Turn(game, P0);
        Cast(game, Rock);
        Assert.Equal((20, 19), Lives(game));
        Cast(game, Rock);
        Assert.Equal((20, 18), Lives(game));
    }

    [Theory]
    [InlineData("Lightning Bolt", "Foe", true)]
    [InlineData("Lightning Bolt", "P1", false)]
    [InlineData("Divination", "", false)]
    [InlineData("Pacifism", "Foe", false)]
    public void Informed_Inkwright_brings_an_inkling_when_your_instant_or_sorcery_targets_a_creature(string spell, string at, bool made)
    {
        var game = Start(new Do(at));
        Foe(game, 2, 9);
        var it = Play(game, "Informed Inkwright", "{1}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        Cast(game, spell);
        Assert.Equal(made ? "1/1 White Black Creature Inkling" : "", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    /// <summary>A spell from the hand or, with flashback, from the graveyard.</summary>
    static void Think(Game game, bool again)
    {
        var card = Put(game, "Think Twice", P0, again ? Zone.Graveyard : Zone.Hand);
        As(game, card, again ? "{2}{U}" : "{1}{U}", again ? Flashback : -1);
    }

    [Theory]
    [InlineData("Graham O'Brien", "{1}{G}", "Colorless Artifact Food", "")]
    [InlineData("Iraxxa, Empress of Mars", "{2}{R}{R}", "2/2 Red Creature Alien Warrior", "Trample")]
    public void Graham_OBrien_and_Iraxxa_make_a_token_for_a_spell_cast_from_elsewhere_than_the_hand(string name, string mana, string made, string has)
    {
        var game = Start();
        var it = Play(game, name, mana);
        if (has != "") Assert.True(Has(game, it, has));
        Think(game, false);
        Assert.Equal("", Made(game));
        Think(game, true);
        Assert.Equal(made, Made(game));
    }

    [Fact]
    public void Graham_OBriens_food_gains_three_life()
    {
        var game = Start();
        Put(game, "Graham O'Brien");
        Think(game, true);
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal((23, 0), (Life(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Iraxxa, Empress of Mars")]
    [InlineData("Rosnakht, Heir of Rohgahh")]
    public void Iraxxa_and_Rosnakht_cry_for_battle(string name)
    {
        var game = Start();
        ObjectId[] all = [Put(game, name), Mine(game), Mine(game, name: "Home")];
        var own = PT(game, all[0]);
        Attacks(game, all[..2]);
        Assert.Equal(own + " 3/2 2/2", PTs(game, all));
        Turn(game, P1);
        Assert.Equal(own + " 2/2 2/2", PTs(game, all));
    }

    [Fact]
    public void Sisterhood_of_Karn_doubles_its_counters_for_a_spell_cast_from_elsewhere_than_the_hand()
    {
        var game = Start();
        var it = Play(game, "Sisterhood of Karn", "{1}{G}");
        Assert.Equal("1/1", PT(game, it));
        Think(game, false);
        Assert.Equal("1/1", PT(game, it));
        Count(game, it, "+1/+1", 2);
        Think(game, true);
        Assert.Equal("6/6", PT(game, it));
        Think(game, true);
        Assert.Equal("12/12", PT(game, it));
    }

    // ---- Heroic --------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Akroan Crusader", "{R}", "1/1 Red Creature Soldier", "", true)]
    [InlineData("Rosnakht, Heir of Rohgahh", "{R}", "0/1 Red Creature Kobold", "Kobolds of Kher Keep", false)]
    public void Akroan_Crusader_and_Rosnakht_get_company_when_you_target_them(string name, string mana, string made, string called, bool haste)
    {
        var game = Start(new Do(name), new Do(name));
        var it = Play(game, name, mana);
        Mine(game);
        Cast(game, "Giant Growth", P1);
        Assert.Equal("", Made(game));
        var before = PT(game, it);
        Cast(game, "Giant Growth", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((made, before, 1), (Made(game), PT(game, it), game.State.Stack.Count));
        Assert.Equal(haste, Has(game, Tokens(game)[0].Id, "Haste"));
        if (called != "") Assert.Equal(called, Tokens(game)[0].Card.Name);
    }

    [Theory]
    [InlineData("Akroan Crusader")]
    [InlineData("Rosnakht, Heir of Rohgahh")]
    public void Akroan_Crusader_and_Rosnakht_do_not_mind_another_target(string name)
    {
        var game = Start(new Do("Mine"));
        Put(game, name);
        Mine(game);
        Cast(game, "Giant Growth");
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Labyrinth Champion", 18, 0)]
    [InlineData("Mine", 20, 0)]
    public void Labyrinth_Champion_deals_two_damage_when_you_target_it(string at, int life, int damage)
    {
        var game = Start(new Once(at, "P1"));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game));
        Play(game, "Labyrinth Champion", "{3}{R}");
        Cast(game, "Giant Growth");
        Assert.Equal(((20, life), $"{damage},0"), (Lives(game), Damages(game, foe, mine)));
    }

    [Theory]
    [InlineData("Leonin Iconoclast", Zone.Graveyard)]
    [InlineData("Mine", Zone.Battlefield)]
    public void Leonin_Iconoclast_destroys_an_enchantment_creature_of_the_opponent_when_you_target_it(string at, Zone zone)
    {
        var game = Start(new Once(at, "Muse", "Foe", "Idol", "Nymph"));
        Put(game, Thing("Muse", "{2}", "Enchantment", "Creature"), P0);
        ObjectId[] theirs = [Foe(game), Put(game, Idol, P1), Put(game, Thing("Nymph", "{2}", "Enchantment", "Creature"), P1)];
        Mine(game);
        Play(game, "Leonin Iconoclast", "{3}{W}");
        Cast(game, "Giant Growth");
        Assert.Equal(("Battlefield,Battlefield," + zone, 1), (Zones(game, theirs), On(game, "Muse")));
    }

    [Theory]
    [InlineData("Ashiok's Adept", "Trick")]
    [InlineData("Mine", "Rock,Trick")]
    public void Ashioks_Adept_has_the_opponent_discard_when_you_target_it(string at, string hand)
    {
        var game = Start(new Do(at), new Do("Rock"));
        Hold(game, Trick, 1, P1);
        Hold(game, Rock, 1, P1);
        Hold(game, Rock);
        Mine(game);
        Play(game, "Ashiok's Adept", "{2}{B}");
        Cast(game, "Giant Growth");
        Assert.Equal((hand, "Rock"), (Names(game, Zone.Hand, P1), Names(game, Zone.Hand)));
    }

    // ---- Battalion, alliance, constellation ----------------------------------------------------------------------

    [Theory]
    [InlineData(2, false, 19)]
    [InlineData(2, true, 19)]
    [InlineData(1, false, 20)]
    public void Bomber_Corps_deals_damage_attacking_with_two_others(int others, bool gone, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Bomber Corps", "{1}{R}");
        var mine = Some(game, Creature("Mine"), 3);
        Attacks(game, [it, .. mine[..others]], gone ? () => game.MoveToZone(mine[0], Zone.Hand) : null);
        Assert.Equal((20, life), Lives(game));
        if (others == 2) return;
        Ends(game);
        Combat(game, Step.Main2, []);
        foreach (var id in mine) game.Emit(new Untapped(id));
        Attacks(game, mine);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(2, 18)]
    [InlineData(1, 20)]
    public void Sentinel_Sarah_Lyons_deals_damage_for_your_artifacts_attacking_with_two_others(int others, int life)
    {
        var game = Start(new Do("P1"));
        Some(game, Rock, 2);
        Some(game, Rock, 3, P1);
        var it = Play(game, "Sentinel Sarah Lyons", "{3}{R}{W}");
        Assert.True(Has(game, it, "Haste"));
        Attacks(game, [it, .. Some(game, Creature("Mine"), others)]);
        Assert.Equal((20, life), Lives(game));
    }

    [Fact]
    public void Sentinel_Sarah_Lyons_strengthens_your_creatures_while_an_artifact_came_this_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Put(game, Rock, P1);
        Put(game, "Forest");
        var it = Put(game, "Sentinel Sarah Lyons");
        Assert.Equal("4/4 2/2 2/2", PTs(game, it, mine, foe));
        Dies(game, Put(game, Rock, P0));
        Assert.Equal("6/6 4/4 2/2", PTs(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("4/4 2/2 2/2", PTs(game, it, mine, foe));
    }

    [Fact]
    public void Slash_Reptile_Rampager_burns_the_opponent_for_each_other_creature_and_makes_one_attacking()
    {
        var game = Start();
        var it = Play(game, "Slash, Reptile Rampager", "{3}{R}{R}");
        Foe(game);
        Put(game, Rock, P0);
        Settle(game);
        Assert.Equal((20, 20), Lives(game));
        Mine(game);
        Settle(game);
        Assert.Equal((20, 18), Lives(game));
        Attacks(game, [it]);
        Assert.Equal(("2/2 Red Creature Mutant", (20, 16)), (Made(game), Lives(game)));
    }

    [Fact]
    public void Raphael_Tough_Turtle_burns_the_opponent_for_each_other_creature()
    {
        var game = Start(new Do("P0|P1"));
        Play(game, "Raphael, Tough Turtle", "{1}{R}");
        Foe(game);
        Settle(game);
        Assert.Equal((20, 20), Lives(game));
        Mine(game);
        Mine(game);
        Settle(game);
        Assert.Equal((20, 18), Lives(game));
    }

    [Fact]
    public void Devilish_Valet_doubles_its_power_for_each_other_creature()
    {
        var game = Start();
        var it = Play(game, "Devilish Valet", "{2}{R}");
        Foe(game);
        Settle(game);
        Assert.Equal(("1/3", true, true), (PT(game, it), Has(game, it, "Trample"), Has(game, it, "Haste")));
        foreach (var size in new[] { "2/3", "4/3", "8/3" })
        {
            Mine(game);
            Settle(game);
            Assert.Equal(size, PT(game, it));
        }
        Turn(game, P1);
        Assert.Equal("1/3", PT(game, it));
    }

    [Fact]
    public void Forgeborn_Oreads_deal_damage_for_themselves_and_each_other_enchantment()
    {
        var game = Start(new Do("P1"));
        Play(game, "Forgeborn Oreads", "{2}{R}{R}");
        Assert.Equal((20, 19), Lives(game));
        Put(game, Rock, P0);
        Put(game, Idol, P1);
        Settle(game);
        Assert.Equal((20, 19), Lives(game));
        Put(game, Idol, P0);
        Settle(game);
        Assert.Equal((20, 18), Lives(game));
    }

    [Fact]
    public void Thoughtrender_Lamia_has_the_opponent_discard_for_itself_and_each_other_enchantment()
    {
        var game = Start(second: new Do("Rock"));
        Hold(game, Trick, 2, P1);
        Hold(game, Rock, 1, P1);
        var mine = Hold(game, Trick)[0];
        Play(game, "Thoughtrender Lamia", "{4}{B}{B}");
        Assert.Equal("Trick,Trick", Names(game, Zone.Hand, P1));
        Put(game, Rock, P0);
        Put(game, Idol, P1);
        Settle(game);
        Assert.Equal("Trick,Trick", Names(game, Zone.Hand, P1));
        Put(game, Idol, P0);
        Settle(game);
        Assert.Equal(("Trick", Zone.Hand), (Names(game, Zone.Hand, P1), In(game, mine)));
    }

    [Theory]
    [InlineData("Nylea's Colossus", "12/12 3/4 2/2")]
    [InlineData("Mine", "6/6 6/8 2/2")]
    [InlineData("Foe", "6/6 3/4 4/4")]
    public void Nyleas_Colossus_doubles_a_creature_for_itself_and_each_other_enchantment(string at, string sizes)
    {
        var game = Start(new Do(at));
        var (mine, foe) = (Mine(game, 3, 4), Foe(game));
        var it = Play(game, "Nylea's Colossus", "{6}{G}");
        Assert.Equal(sizes, PTs(game, it, mine, foe));
        Turn(game, P1);
        Put(game, Idol, P1);
        Settle(game);
        Assert.Equal("6/6 3/4 2/2", PTs(game, it, mine, foe));
        Put(game, Idol, P0);
        Settle(game);
        Assert.Equal(sizes, PTs(game, it, mine, foe));
    }

    // ---- Landfall ------------------------------------------------------------------------------------------------

    /// <summary>A land of the other player's enters, and then one of yours.</summary>
    static void TheirsThenYours(Game game, Action between)
    {
        game.Emit(new Tapped(Put(game, "Plains", P1)));
        Settle(game);
        between();
        PlayLand(game, "Forest");
    }

    [Fact]
    public void Mole_Man_Moloid_Master_plays_lands_from_the_graveyard_and_calls_a_moloid_for_each()
    {
        var game = Start();
        var it = Play(game, "Mole Man, Moloid Master", "{2}{G}");
        game.Emit(new Tapped(Put(game, "Plains", P1)));
        Settle(game);
        Assert.Empty(Tokens(game));
        var land = Bury(game, P0, Cards.Basic("Forest"))[0];
        var theirs = Bury(game, P1, Cards.Basic("Plains"))[0];
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(land, Assert.Single(game.LegalActions(P0).OfType<PlayLand>()).Card);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, "1/1 Green Creature Minion", "Moloid"), (In(game, land), In(game, theirs), Made(game), Tokens(game)[0].Card.Name));
        game.MoveToZone(it, Zone.Hand);
        Bury(game, P0, Cards.Basic("Forest"));
        Assert.Empty(game.LegalActions(P0).OfType<PlayLand>());
    }

    [Theory]
    [InlineData(true, 39)]
    [InlineData(false, 40)]
    public void Mole_Man_Moloid_Masters_moloid_may_mill_attacking(bool yes, int library)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Mole Man, Moloid Master");
        PlayLand(game, "Forest");
        game.Emit(new SummoningSicknessCleared(P0));
        Attacks(game, [Tokens(game)[0].Id]);
        Assert.Equal((library, 40), (Library(game), Library(game, P1)));
    }

    [Fact]
    public void Chocobo_Racetrack_brings_birds_that_run_with_each_land()
    {
        var game = Start();
        Play(game, "Chocobo Racetrack", "{3}{G}{G}");
        TheirsThenYours(game, () => Assert.Empty(Tokens(game)));
        Assert.Equal("2/2 Green Creature Bird", Made(game));
        Put(game, "Forest");
        Settle(game);
        Assert.Equal("2/2 Green Creature Bird; 3/2 Green Creature Bird", Made(game));
        Turn(game, P1);
        Assert.Equal("2/2 Green Creature Bird; 2/2 Green Creature Bird", Made(game));
        game.Emit(new Tapped(Put(game, "Plains", P1)));
        Settle(game);
        Assert.Equal("2/2 Green Creature Bird; 2/2 Green Creature Bird", Made(game));
    }

    [Fact]
    public void Dragonback_Assault_burns_every_creature_and_planeswalker_and_brings_a_dragon_for_each_land()
    {
        var game = Start();
        var (foe, mine, small, jace) = (Foe(game, 2, 9), Mine(game, 2, 9), Mine(game, 3, 3), Enter(game, "Jace Beleren", P1));
        game.Emit(new CountersChanged(jace, "loyalty", 2));
        Play(game, "Dragonback Assault", "{3}{G}{U}{R}");
        Assert.Equal(("3,3", Zone.Graveyard, 2, (20, 20)), (Damages(game, foe, mine), In(game, small), Counters(game, jace, "loyalty"), Lives(game)));
        TheirsThenYours(game, () => Assert.Empty(Tokens(game)));
        Assert.Equal(("4/4 Red Creature Dragon", true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Fact]
    public void Eusocial_Engineering_makes_a_robot_for_each_land()
    {
        var game = Start();
        Play(game, "Eusocial Engineering", "{3}{G}{G}");
        TheirsThenYours(game, () => Assert.Empty(Tokens(game)));
        Assert.Equal("2/2 Colorless Artifact Creature Robot", Made(game));
    }

    [Theory]
    [InlineData("Eusocial Engineering", "{1}{G}", "{3}{G}{G}")]
    [InlineData("Mightform Harmonizer", "{2}{G}", "{2}{G}{G}")]
    public void Eusocial_Engineering_and_Mightform_Harmonizer_warp_in_and_come_back(string name, string warp, string mana)
    {
        var game = Start();
        var it = Put(game, name, P0, Zone.Hand);
        As(game, it, warp, Warp);
        Assert.Equal(Zone.Battlefield, In(game, it));
        When(game, Step.End, P0);
        Assert.Equal(Zone.Exile, In(game, it));
        Assert.False(Castable(game, it, mana));
        Turn(game, P1);
        Turn(game, P0);
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        When(game, Step.End, P0);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Sabotender", "{1}{R}", "Reach")]
    [InlineData("Iridescent Vinelasher", "{B}", "")]
    public void Sabotender_and_Iridescent_Vinelasher_burn_the_opponent_for_each_land(string name, string mana, string has)
    {
        var game = Start(new Do("P0|P1", no: "offspring"));
        var it = Play(game, name, mana);
        if (has != "") Assert.True(Has(game, it, has));
        TheirsThenYours(game, () => Assert.Equal((20, 20), Lives(game)));
        Assert.Equal(((20, 19), 0), (Lives(game), Tokens(game).Count));
    }

    [Fact]
    public void Iridescent_Vinelasher_has_offspring_for_two()
    {
        var game = Start();
        var it = Put(game, "Iridescent Vinelasher", P0, Zone.Hand);
        As(game, it, "{2}{B}", -1);
        Assert.Equal(("1/1 Black Creature Assassin Lizard", "1/2", "Iridescent Vinelasher"), (Made(game), PT(game, it), Tokens(game)[0].Card.Name));
        PlayLand(game, "Forest");
        Assert.Equal((20, 18), Lives(game));
    }

    [Fact]
    public void Mossborn_Hydra_doubles_its_counters_for_each_land()
    {
        var game = Start();
        var it = Play(game, "Mossborn Hydra", "{2}{G}");
        Assert.True(Has(game, it, "Trample"));
        TheirsThenYours(game, () => Assert.Equal("1/1", PT(game, it)));
        Assert.Equal("2/2", PT(game, it));
        Count(game, it, "+1/+1", 1);
        Put(game, "Forest");
        Put(game, "Forest");
        Settle(game);
        Assert.Equal((12, "12/12"), (Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(0, "6/5", "12/5")]
    [InlineData(4, "-2/1", "-4/1")]
    public void Mightform_Harmonizer_doubles_the_power_of_a_creature_of_yours_for_each_land(int shrunk, string once, string twice)
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game, 3, 5));
        if (shrunk > 0) Count(game, mine, "-1/-1", shrunk);
        Play(game, "Mightform Harmonizer", "{2}{G}{G}");
        TheirsThenYours(game, () => Assert.Equal(shrunk > 0 ? "-1/1" : "3/5", PT(game, mine)));
        Assert.Equal(once + " 2/2", PTs(game, mine, foe));
        Put(game, "Forest");
        Settle(game);
        Assert.Equal(twice, PT(game, mine));
        Turn(game, P1);
        Assert.Equal(shrunk > 0 ? "-1/1" : "3/5", PT(game, mine));
    }

    [Fact]
    public void Tifa_Lockhart_doubles_her_power_for_each_land()
    {
        var game = Start();
        var it = Play(game, "Tifa Lockhart", "{1}{G}");
        Assert.True(Has(game, it, "Trample"));
        TheirsThenYours(game, () => Assert.Equal("1/2", PT(game, it)));
        Assert.Equal("2/2", PT(game, it));
        Put(game, "Forest");
        Settle(game);
        Assert.Equal("4/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    // ---- Speed ---------------------------------------------------------------------------------------------------

    static int Speed(Game game) => game.P0().Speed;

    static void Drive(Game game, int speed) => game.Emit(new SpeedChanged(P0, speed, game.State.Turn));

    [Theory]
    [InlineData("Zahur, Glory's Past", "{W}{B}")]
    [InlineData("Risen Necroregent", "{4}{B}")]
    public void Zahur_and_Risen_Necroregent_start_your_engines(string name, string mana)
    {
        var game = Start();
        Play(game, name, mana);
        Assert.Equal(1, Speed(game));
        foreach (var _ in new[] { 1, 2 })
        {
            game.ChangeLife(P1, -1, "lose");
            Settle(game);
            Assert.Equal(2, Speed(game));
        }
        Turn(game, P1);
        game.ChangeLife(P1, -1, "lose");
        Settle(game);
        Assert.Equal(2, Speed(game));
    }

    [Theory]
    [InlineData(4, "Mine", "2/2 Black Creature Zombie")]
    [InlineData(3, "Mine", "")]
    [InlineData(4, "Theirs", "")]
    public void Zahur_Glorys_Past_raises_a_zombie_for_each_nontoken_creature_of_yours_that_dies_at_max_speed(int speed, string dying, string made)
    {
        var game = Start();
        Play(game, "Zahur, Glory's Past", "{W}{B}");
        var (mine, theirs) = (Mine(game), Foe(game));
        Drive(game, speed);
        Dies(game, dying == "Mine" ? mine : theirs);
        Assert.Equal(made, Made(game));
        if (made == "") return;
        Assert.True(Tokens(game)[0].Tapped);
        Dies(game, Tokens(game)[0].Id);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Zahur_Glorys_Past_surveils_for_another_creature_once_each_turn()
    {
        var game = Start(new Do("Zahur, Glory's Past|Mine"));
        var it = Put(game, "Zahur, Glory's Past");
        Assert.False(Offered(game, it, "", "surveil"));
        var mine = Some(game, Creature("Mine"), 3);
        Pay(game, it, "", "surveil");
        Assert.Equal((2, 1, Zone.Battlefield), (mine.Count(x => In(game, x) == Zone.Battlefield), game.Log.OfType<Scryed>().Count(x => x.Surveil && x.Top.Count + x.Bottom.Count == 1), In(game, it)));
        Assert.False(Offered(game, it, "", "surveil"));
        Turn(game, P1);
        Assert.True(Offered(game, it, "", "surveil"));
    }

    [Theory]
    [InlineData(4, "2/2 Black Creature Zombie")]
    [InlineData(3, "")]
    public void Risen_Necroregent_raises_a_zombie_at_your_end_step_at_max_speed(int speed, string made)
    {
        var game = Start();
        Put(game, "Risen Necroregent");
        Settle(game);
        Drive(game, speed);
        When(game, Step.End, P0);
        Assert.Equal(made, Made(game));
        When(game, Step.End, P1);
        Assert.Equal(made, Made(game));
    }

    // ---- What was mended, on other cards -------------------------------------------------------------------------

    [Theory]
    [InlineData("Acolyte of Affliction", Zone.Hand)]
    [InlineData("Carrion Cruiser", Zone.Hand)]
    [InlineData("Ghoulraiser", Zone.Hand)]
    [InlineData("Zombie Mob", Zone.Exile)]
    public void A_creature_dead_in_response_is_among_the_cards_its_own_ability_finds_in_the_graveyard(string name, Zone zone)
    {
        var game = Start(new Do(name));
        var it = Cast(game, name, settle: false);
        ResolveTop(game);
        Waits(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(9, 0)]
    [InlineData(0, 1)]
    public void Lone_Revenant_is_not_alone_when_its_companion_dies_of_the_same_combat(int toughness, int found)
    {
        var game = Start();
        var it = Put(game, "Lone Revenant");
        var wall = Foe(game, 2, 9);
        if (toughness == 0) Fight(game, [it]);
        else
        {
            var mine = Mine(game, 2, toughness);
            Fight(game, [it, mine], (wall, mine));
            Assert.Equal(toughness == 2 ? Zone.Graveyard : Zone.Battlefield, In(game, mine));
        }
        Assert.Equal((16, found), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Unleash Fury", "{1}{R}", "-2/3")]
    [InlineData("Epic Fight", "{2}{G}", "-2/6")]
    public void A_power_below_zero_doubles_downward(string name, string mana, string size)
    {
        var game = Start(new Do("Mine", says: "double target"));
        var mine = Mine(game, 1, 5);
        Count(game, mine, "-1/-1", 2);
        Play(game, name, mana);
        Assert.Equal(size, PT(game, mine));
    }
}
