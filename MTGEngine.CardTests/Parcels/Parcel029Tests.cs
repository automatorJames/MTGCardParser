using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 029: planeswalkers, their loyalty abilities, emblems and what lasts until your next turn.</summary>
public sealed class Parcel029Tests : CardPlay
{
    /// <summary>Casts a planeswalker for exactly its cost and sees its loyalty.</summary>
    static ObjectId Arrive(Game game, string name, string mana, int loyalty)
    {
        var id = Play(game, name, mana);
        Assert.Equal((Zone.Battlefield, loyalty), (In(game, id), Loyalty(game, id)));
        return id;
    }

    static int Loyalty(Game game, ObjectId id) => Counters(game, id, "loyalty");

    static void Set(Game game, ObjectId id, int loyalty) => game.Emit(new CountersChanged(id, "loyalty", loyalty - Loyalty(game, id)));

    static bool CanUse(Game game, ObjectId walker, string cost, string text = "", PlayerId? by = null) =>
        Abilities(game, walker, by).Any(x => x.Text.StartsWith($"[{cost}]") && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Activates the loyalty ability with this cost: not offered with too little loyalty, the counters paid as it is activated (leaving <paramref name="left"/>,
    /// and what a plus adds), and no second one that turn. <paramref name="x"/>: what the deciding player answers for X.
    /// </summary>
    static void Loyal(Game game, ObjectId walker, string cost, string text = "", int left = 3, int x = 0, bool settle = true, PlayerId? by = null)
    {
        var change = cost == "−X" ? -x : int.Parse(cost);
        if (change < 0 && cost != "−X")
        {
            Set(game, walker, -change - 1);
            Assert.False(CanUse(game, walker, cost, text, by), "offered with too little loyalty");
        }
        Set(game, walker, left + Math.Max(-change, 0));
        Assert.True(CanUse(game, walker, cost, text, by), "not offered");
        game.Take(Abilities(game, walker, by).First(a => a.Text.StartsWith($"[{cost}]") && a.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Assert.Equal(left + Math.Max(change, 0), Loyalty(game, walker));
        Assert.DoesNotContain(Abilities(game, walker, by), a => a.Text.StartsWith('['));
        if (settle)
            Settle(game);
    }

    /// <summary>The opponent's turn passes, and the next one of player 0 begins.</summary>
    static void Round(Game game)
    {
        Next(game, P1);
        Next(game, P0);
    }

    static void ResolveTop(Game game)
    {
        typeof(Game).GetMethod("ResolveTop", Hidden).Invoke(game, null);
        game.CheckStateAndTriggers();
    }

    static ObjectId PutTapped(Game game, CardDefinition card, PlayerId owner)
    {
        var id = Put(game, card, owner);
        game.Tap(id);
        return id;
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Of(Game game, ObjectId id) => game.State.Object(id).Controller;

    static bool Lost(Game game, PlayerId who) => game.State.Player(who).Lost;

    static int Emblems(Game game, PlayerId? of = null) => game.State.Emblems.Count(x => x.Controller == (of ?? P0));

    static string Taps(Game game, params ObjectId[] ids) => string.Concat(ids.Select(y => Tapped(game, y) ? "T" : "u"));

    /// <summary>"3 x 1/1 Red Creature Goblin": the tokens a player has, all alike.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).GroupBy(x => x).Select(x => $"{x.Count()} x {x.Key}"));

    static CardDefinition Flier(string name, int power = 2, int toughness = 2) => Creature(name, power, toughness) with { Keywords = ["Flying"] };


    static bool Attacks(Game game, ObjectId attacker)
    {
        Combat(game, Step.BeginCombat, [attacker]);
        Combat(game, Step.DeclareAttackers, [attacker]);
        return game.State.Object(attacker).Attacking;
    }

    static bool Blocks(Game game, ObjectId blocker, ObjectId attacker)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], (blocker, attacker));
        return game.State.Object(blocker).Blocks(attacker);
    }

    /// <summary>Says one after another of <paramref name="colors"/> as colors are asked for.</summary>
    sealed class Mix(params string[] colors) : IDecisionMaker
    {
        int _asked;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(says: decision is ChooseOne { Prompt: "Choose a color" } ? colors[_asked++ % colors.Length] : null).Decide(state, decision);
    }

    [Theory]
    [InlineData("Mine|Yours|His", "Yours,His,Mine", 3)]
    [InlineData("Yours", "Yours", 1)]
    [InlineData("nothing", "", 0)]
    public void Jace_Ingenious_Mind_Mage_draws_untaps_and_takes_up_to_three(string wants, string taken, int count)
    {
        var game = Start(new Do(wants, few: true));
        var jace = Arrive(game, "Jace, Ingenious Mind-Mage", "{4}{U}{U}", 5);
        Loyal(game, jace, "+1", "draw");
        Assert.Equal(1, Hand(game));

        Round(game);
        var (one, two, thing, theirs) = (PutTapped(game, Creature("One"), P0), PutTapped(game, Creature("Two"), P0), PutTapped(game, Thing("Rock", "{2}", "Artifact"), P0), PutTapped(game, Creature("Yours"), P1));
        Loyal(game, jace, "+1", "untap");
        Assert.Equal("uuTT", Taps(game, one, two, thing, theirs));

        Round(game);
        var others = new[] { "His", "Mine", "Last" }.Select(x => Put(game, Creature(x), P1)).Prepend(theirs).ToArray();
        Loyal(game, jace, "-9");
        Round(game);
        Assert.Equal(taken, string.Join(",", others.Where(x => Of(game, x) == P0).Select(x => game.State.Object(x).Card.Name)));
        Assert.Equal(count, others.Count(x => Of(game, x) == P0));
    }

    [Theory]
    [InlineData(4, 24)]
    [InlineData(0, 20)]
    public void Huatli_the_Suns_Heart_fights_with_toughness(int toughness, int life)
    {
        var game = Start();
        var huatli = Arrive(game, "Huatli, the Sun's Heart", "{2}{W}", 7);
        var (wall, foe) = (Put(game, Creature("Wall", 0, 5), P0), Put(game, Creature("Giant", 1, 6), P1));
        Fight(game, [wall]);
        Assert.Equal(15, Life(game, P1));
        Round(game);
        game.Emit(new Untapped(wall));
        Fight(game, [wall], (foe, wall));
        Assert.Equal((5, 1), (Damage(game, foe), Damage(game, wall)));
        Dies(game, wall);
        if (toughness > 0)
        {
            Put(game, Creature("Small", 7, 1), P0);
            Put(game, Creature("Large", 1, toughness), P0);
        }
        game.Emit(new StepBegan(Step.Main2, P0));
        Loyal(game, huatli, "-3");
        Assert.Equal((life, 15), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Ajani_Wise_Counselor_counts_creatures_pumps_and_puts_counters_for_life()
    {
        var game = Start(new Do("Test Bear"));
        var ajani = Arrive(game, "Ajani, Wise Counselor", "{3}{W}{W}", 5);
        var (one, two, foe) = (Put(game, Bear, P0), Put(game, Creature("Elk"), P0), Put(game, Creature("Foe"), P1));
        Loyal(game, ajani, "+2");
        Assert.Equal(22, Life(game));

        Round(game);
        Loyal(game, ajani, "-3");
        var late = Put(game, Creature("Late"), P0);
        Assert.Equal(["4/4", "4/4", "2/2", "2/2"], new[] { one, two, late, foe }.Select(x => PT(game, x)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, one));

        Next(game, P0);
        Loyal(game, ajani, "-9", settle: false);
        game.Emit(new LifeChanged(P0, -15, "test"));
        Settle(game);
        game.Emit(new LifeChanged(P0, 5, "test"));
        Assert.Equal((7, 0, "9/9"), (Counters(game, one), Counters(game, two), PT(game, one)));
    }

    [Theory]
    [InlineData(false, "1 x 2/2 Black Creature Army Zombie", "")]
    [InlineData(true, "", "3/3 Green Creature Army Orc Zombie")]
    public void Angrath_Captain_of_Chaos_gives_menace_and_amasses_Zombies(bool army, string made, string old)
    {
        var game = Start();
        var angrath = Arrive(game, "Angrath, Captain of Chaos", "{2}{B}{R}", 5);
        var (mine, theirs, second) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Bear, P1));
        Assert.Equal((true, false), (Has(game, mine, "Menace"), Has(game, theirs, "Menace")));
        Assert.False(Blocks(game, theirs, mine));
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, P0));
        var orcs = army ? Put(game, Cards.Vanilla("Orcs", "{G}", 1, 1, "Orc", "Army"), P0) : default;
        Loyal(game, angrath, "-2");
        Assert.Equal(made, Made(game));
        if (army)
            Assert.Equal((old, 2), (Looks(game, orcs), Counters(game, orcs)));
        else
            Assert.Equal(2, Counters(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Kiora_the_Crashing_Wave_shuts_a_permanent_off_until_her_next_turn()
    {
        var game = Start(new Do("Shark"));
        var kiora = Arrive(game, "Kiora, the Crashing Wave", "{2}{G}{U}", 2);
        var (shark, bear, mine) = (Put(game, Creature("Shark", 3, 3), P1), Put(game, Bear, P1), Put(game, Creature("Mine"), P0));
        Loyal(game, kiora, "+1");
        Hit(game, mine, shark, 2);
        Hit(game, mine, bear, 1);
        Hit(game, shark, P0, 3);
        Assert.Equal((0, 1, 20), (Damage(game, shark), Damage(game, bear), Life(game)));
        Next(game, P1);
        Fight(game, [shark, bear]);
        Assert.Equal(18, Life(game));
        Hit(game, shark, mine, 1);
        Assert.Equal(0, Damage(game, mine));
        Next(game, P0);
        Hit(game, shark, P0, 3);
        Hit(game, mine, shark, 2);
        Assert.Equal((15, 2), (Life(game), Damage(game, shark)));
    }

    [Fact]
    public void Kiora_the_Crashing_Wave_draws_gives_a_land_drop_and_makes_Krakens()
    {
        var game = Start();
        var kiora = Arrive(game, "Kiora, the Crashing Wave", "{2}{G}{U}", 2);
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        var second = Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        PlayLand(game, "Island");
        Assert.False(CanCast(game, second));
        Loyal(game, kiora, "-1");
        Assert.Equal(3, Hand(game));
        PlayLand(game, "Island");
        Assert.False(CanCast(game, second));

        Round(game);
        PlayLand(game, "Island");
        Assert.False(CanCast(game, second));
        Loyal(game, kiora, "-5", left: 0);
        Assert.Equal((Zone.Graveyard, 1), (In(game, kiora), Emblems(game)));
        Begin(game, Step.End);
        Assert.Equal("1 x 9/9 Blue Creature Kraken", Made(game));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Single(Tokens(game));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Sorin_Solemn_Visitor_feeds_his_creatures_until_his_next_turn()
    {
        var game = Start();
        var sorin = Arrive(game, "Sorin, Solemn Visitor", "{2}{W}{B}", 4);
        var (bear, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        Loyal(game, sorin, "+1");
        var late = Put(game, Creature("Late"), P0);
        Assert.Equal(["3/2", "2/2", "2/2"], new[] { bear, late, foe }.Select(x => PT(game, x)));
        Fight(game, [bear, late]);
        Assert.Equal((23, 15), (Life(game), Life(game, P1)));
        Next(game, P1);
        Assert.Equal(("3/2", true), (PT(game, bear), Has(game, bear, "Lifelink")));
        Next(game, P0);
        Assert.Equal(("2/2", false), (PT(game, bear), Has(game, bear, "Lifelink")));

        Loyal(game, sorin, "-2");
        Assert.Equal("1 x 2/2 Black Creature Vampire", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Fact]
    public void Sorin_Solemn_Visitors_emblem_has_the_opponent_sacrifice_in_each_upkeep()
    {
        var game = Start(second: new Do("Worse"));
        var sorin = Put(game, "Sorin, Solemn Visitor");
        Loyal(game, sorin, "-6");
        var (mine, better, worse) = (Put(game, Bear, P0), Put(game, Creature("Better"), P1), Put(game, Creature("Worse"), P1));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, Zone.Graveyard), (In(game, mine), In(game, better), In(game, worse)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, mine), In(game, better)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, better));
        Next(game, P0);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Fact]
    public void Dovin_Grand_Arbiter_grows_with_each_creature_that_connects()
    {
        var game = Start();
        var dovin = Arrive(game, "Dovin, Grand Arbiter", "{1}{W}{U}", 3);
        var (one, two, three, wall) = (Put(game, Creature("One", 3, 3), P0), Put(game, Creature("Two"), P0), Put(game, Creature("Three"), P0), Put(game, Creature("Wall", 0, 9), P1));
        Loyal(game, dovin, "+1");
        Assert.Equal(4, Loyalty(game, dovin));
        Hit(game, one, P1, 1, combat: false);
        Hit(game, wall, P0, 1);
        Assert.Equal(4, Loyalty(game, dovin));
        var late = Put(game, Creature("Late"), P0);
        Fight(game, [one, two, three, late], (wall, three));
        Assert.Equal(7, Loyalty(game, dovin));
        Next(game, P1);
        Hit(game, one, P1, 1);
        Assert.Equal(7, Loyalty(game, dovin));

        Next(game, P0);
        Loyal(game, dovin, "-1");
        Assert.Equal(("1 x 1/1 Colorless Artifact Creature Thopter", 20), (Made(game), Life(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));

        Round(game);
        var cards = Enumerable.Range(1, 11).Reverse().Select(x => Top(game, Creature($"Card {x}"))).Reverse().ToArray();
        Loyal(game, dovin, "-7");
        Assert.Equal((3, 48), (Hand(game), Library(game)));
        Assert.Equal(cards[10], game.P0().Library[0]);
        Assert.Equal(cards.Take(10).Except(game.P0().Hand).ToHashSet(), game.P0().Library.TakeLast(7).ToHashSet());
    }

    [Fact]
    public void Sorin_Vampire_Lord_pumps_drains_and_lets_Vampires_take_creatures()
    {
        var game = Start(new Do("Foe|Vampire"));
        var sorin = Arrive(game, "Sorin, Vampire Lord", "{4}{B}{B}", 4);
        var (vampire, bear, foe) = (Put(game, Creature("Vampire", type: "Vampire"), P0), Put(game, Bear, P0), Put(game, Creature("Foe", 1, 4), P1));
        Loyal(game, sorin, "+1");
        Assert.Equal(("3/4", "2/2"), (PT(game, foe), PT(game, bear)));
        Next(game, P1);
        Assert.Equal("1/4", PT(game, foe));

        Next(game, P0);
        Loyal(game, sorin, "-2");
        Assert.Equal((Zone.Graveyard, 24), (In(game, foe), Life(game)));

        Round(game);
        var next = Put(game, Creature("Foe"), P1);
        Loyal(game, sorin, "-8");
        Assert.Empty(Abilities(game, bear));
        Pay(game, vampire, "{T}", "control");
        Assert.Equal(P0, Of(game, next));
        game.Emit(new Untapped(vampire));
        Assert.NotEmpty(Abilities(game, vampire));
        Round(game);
        Assert.Empty(Abilities(game, vampire));
        Assert.Equal(P0, Of(game, next));
    }

    [Fact]
    public void Sorin_Vampire_Lord_gives_no_life_when_his_target_is_gone()
    {
        var game = Start(new Do("Foe"));
        var (sorin, foe) = (Put(game, "Sorin, Vampire Lord"), Put(game, Creature("Foe"), P1));
        Loyal(game, sorin, "-2", settle: false);
        game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Vraska_Scheming_Gorgon_makes_her_creatures_deadly(bool early, bool wins)
    {
        var game = Start(new Do("Foe"));
        var vraska = Arrive(game, "Vraska, Scheming Gorgon", "{4}{B}{B}", 5);
        var (bear, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe", 3, 3), P1));
        Loyal(game, vraska, "+2");
        Assert.Equal(("3/2", "3/3"), (PT(game, bear), PT(game, foe)));
        Round(game);
        Assert.Equal("2/2", PT(game, bear));
        Loyal(game, vraska, "-3");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Round(game);
        Loyal(game, vraska, "-10");
        var late = Put(game, Creature("Late"), P0);
        Assert.Equal((true, false), (Has(game, bear, "Deathtouch"), Has(game, late, "Deathtouch")));
        Hit(game, bear, P0, 1);
        Assert.False(Lost(game, P0));
        Hit(game, early ? bear : late, P1, 1, combat: false);
        Assert.Equal((wins, false), (Lost(game, P1), Lost(game, P0)));
    }

    [Theory]
    [InlineData(true, true, Zone.Graveyard)]
    [InlineData(false, true, Zone.Graveyard)]
    [InlineData(true, false, Zone.Battlefield)]
    public void Sarkhan_the_Masterless_has_each_Dragon_burn_the_attacker(bool attacksPlayer, bool twoDragons, Zone zone)
    {
        var game = Start();
        var sarkhan = Arrive(game, "Sarkhan the Masterless", "{3}{R}{R}", 5);
        Loyal(game, sarkhan, "-3");
        Assert.Equal("1 x 4/4 Red Creature Dragon", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        if (twoDragons)
            Put(game, Creature("Drake", type: "Dragon"), P0);
        Put(game, Bear, P0);
        Next(game, P1);
        var foe = Put(game, Creature("Foe"), P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [foe], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foe, attacksPlayer ? TargetRef.Of(P0) : TargetRef.Of(sarkhan))));
        Settle(game);
        Assert.Equal(zone, In(game, foe));
        if (!twoDragons)
            Assert.Equal(1, Damage(game, foe));
    }

    [Fact]
    public void Sarkhan_the_Masterless_turns_planeswalkers_into_Dragons_for_the_turn()
    {
        var game = Start();
        var (sarkhan, ajani, theirs, bear) = (Put(game, "Sarkhan the Masterless"), Put(game, "Ajani, Wise Counselor"), Put(game, "Liliana Vess", P1), Put(game, Bear, P0));
        Settle(game);
        Loyal(game, sarkhan, "+1");
        Assert.Equal(["4/4 Red Creature Dragon", "4/4 Red Creature Dragon"], new[] { sarkhan, ajani }.Select(x => Looks(game, x)));
        Assert.Equal([true, true, false, false], new[] { sarkhan, ajani, theirs, bear }.Select(x => Has(game, x, "Flying")));
        Assert.Contains("Planeswalker", Now(game, theirs).Types);
        Loyal(game, ajani, "+2", left: 5);
        Assert.Equal(23, Life(game));
        Hit(game, bear, ajani, 3);
        Assert.Equal((7, 3), (Loyalty(game, ajani), Damage(game, ajani)));
        Fight(game, [sarkhan, ajani]);
        Assert.Equal(12, Life(game, P1));
        Next(game, P1);
        Assert.Contains("Planeswalker", Now(game, sarkhan).Types);
        Assert.DoesNotContain("Creature", Now(game, ajani).Types);
    }

    [Fact]
    public void Nissa_Voice_of_Zendikar_grows_plants_and_counts_lands()
    {
        var game = Start();
        var nissa = Arrive(game, "Nissa, Voice of Zendikar", "{1}{G}{G}", 3);
        var foe = Put(game, Bear, P1);
        Loyal(game, nissa, "+1");
        Assert.Equal("1 x 0/1 Green Creature Plant", Made(game));
        var bear = Put(game, Bear, P0);
        Round(game);
        Loyal(game, nissa, "-2");
        Assert.Equal(("1/2", "3/3", "2/2"), (PT(game, Tokens(game)[0].Id), PT(game, bear), PT(game, foe)));
        Round(game);
        foreach (var land in new[] { "Forest", "Island", "Swamp" })
            Put(game, land);
        Put(game, "Plains", P1);
        Loyal(game, nissa, "-7");
        Assert.Equal((23, 3), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("Foe", 20, 18, Zone.Graveyard)]
    [InlineData("Mine", 18, 20, Zone.Graveyard)]
    [InlineData("Darksteel Myr", 20, 18, Zone.Battlefield)]
    public void Liliana_Death_Mage_destroys_a_creature_and_hurts_its_controller(string target, int life, int theirs, Zone zone)
    {
        var game = Start(new Do(target));
        var liliana = Arrive(game, "Liliana, Death Mage", "{4}{B}{B}", 4);
        Put(game, Creature("Foe"), P1);
        Put(game, Creature("Mine"), P0);
        Put(game, "Darksteel Myr", P1);
        Loyal(game, liliana, "-3");
        Assert.Equal((life, theirs, zone), (Life(game), Life(game, P1), game.Find(target).Zone));
    }

    [Fact]
    public void Liliana_Death_Mage_returns_a_creature_and_counts_their_dead()
    {
        var game = Start(new Do("Dead"));
        var liliana = Put(game, "Liliana, Death Mage");
        var (dead, spell) = (Put(game, Creature("Dead"), P0, Zone.Graveyard), Put(game, "Shock", P0, Zone.Graveyard));
        Loyal(game, liliana, "+1");
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, dead), In(game, spell)));
        Round(game);
        Loyal(game, liliana, "+1");
        Assert.Equal(Zone.Graveyard, In(game, spell));
        Round(game);
        foreach (var name in new[] { "Shock", "Forest", "Ornithopter", "Llanowar Elves", "Darksteel Myr" })
            Put(game, name, P1, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        Loyal(game, liliana, "-7");
        Assert.Equal((20, 14), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Elspeth_Suns_Nemesis_pumps_makes_soldiers_heals_and_escapes()
    {
        var game = Start(new Do("One|Two|Three|Foe"));
        var elspeth = Arrive(game, "Elspeth, Sun's Nemesis", "{2}{W}{W}", 5);
        var creatures = new[] { "One", "Two", "Three" }.Select(x => Put(game, Creature(x), P0)).Append(Put(game, Creature("Foe"), P1)).ToArray();
        Loyal(game, elspeth, "-1");
        Assert.Equal(["4/3", "4/3", "2/2", "2/2"], creatures.Select(x => PT(game, x)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, creatures[0]));
        Next(game, P0);
        Loyal(game, elspeth, "-2");
        Assert.Equal("2 x 1/1 White Creature Human Soldier", Made(game));
        Round(game);
        Loyal(game, elspeth, "-3", left: 0);
        Assert.Equal((25, Zone.Graveyard), (Life(game), In(game, elspeth)));

        Round(game);
        var others = new[] { "Shock", "Opt", "Forest" }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToList();
        Assert.False(CanCast(game, elspeth));
        others.Add(Put(game, "Murder", P0, Zone.Graveyard));
        game.Emit(new PriorityGiven(P0));
        Pool(game, "{4}{W}");
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == elspeth);
        Pool(game, "{4}{W}{W}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == elspeth), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 5, 0), (In(game, elspeth), Loyalty(game, elspeth), game.P0().Pool.Total));
        Assert.All(others, x => Assert.Equal(Zone.Exile, In(game, x)));
    }

    [Theory]
    [InlineData("Foe|Mine", "Hand,Hand,Battlefield")]
    [InlineData("Foe", "Hand,Battlefield,Battlefield")]
    [InlineData("nothing", "Battlefield,Battlefield,Battlefield")]
    public void Mu_Yanling_Celestial_Wind_shrinks_returns_and_lifts_fliers(string wants, string zones)
    {
        var game = Start(new Do(wants, few: true));
        var yanling = Arrive(game, "Mu Yanling, Celestial Wind", "{4}{U}{U}", 5);
        var (foe, mine, bird) = (Put(game, Creature("Foe", 6, 6), P1), Put(game, Creature("Mine"), P0), Put(game, Flier("Bird"), P0));
        var theirBird = Put(game, Flier("Their Bird"), P1);
        Loyal(game, yanling, "+1");
        Next(game, P1);
        Assert.Equal(wants == "nothing" ? "6/6" : "1/6", PT(game, foe));
        Next(game, P0);
        Assert.Equal("6/6", PT(game, foe));

        Loyal(game, yanling, "-7");
        Assert.Equal(["7/7", "2/2", "2/2"], new[] { bird, mine, theirBird }.Select(x => PT(game, x)));
        Round(game);
        Assert.Equal("2/2", PT(game, bird));
        Loyal(game, yanling, "-3");
        Assert.Equal(zones, Zones(game, foe, mine, bird));
        Assert.Equal(wants.Contains("Foe") ? 1 : 0, Hand(game, P1));
    }

    [Fact]
    public void Liliana_Death_Wielder_kills_what_has_a_minus_counter()
    {
        var game = Start(new Do("Ox"));
        var liliana = Arrive(game, "Liliana, Death Wielder", "{5}{B}{B}", 5);
        var (ox, bear) = (Put(game, Creature("Ox", 3, 5), P1), Put(game, Bear, P1));
        Set(game, liliana, 9);
        Assert.False(CanUse(game, liliana, "-3"));
        Loyal(game, liliana, "+2");
        Assert.Equal((1, "2/4", "2/2"), (Counters(game, ox, "-1/-1"), PT(game, ox), PT(game, bear)));
        Round(game);
        Loyal(game, liliana, "-3");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, ox), In(game, bear)));

        Round(game);
        Dies(game, bear);
        var cards = new[] { "Llanowar Elves", "Ornithopter", "Shock", "Forest" }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToArray();
        Loyal(game, liliana, "-10");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard,Graveyard", Zones(game, [.. cards, bear]));
    }

    [Theory]
    [InlineData(2, "uuTT")]
    [InlineData(0, "TTTT")]
    public void Dyfed_the_Guiding_Hand_untaps_X_artifacts(int x, string tapped)
    {
        var game = Start(new Do("One|Two|Three", number: x));
        var dyfed = Arrive(game, "Dyfed, the Guiding Hand", "{3}{U}{U}", 4);
        Loyal(game, dyfed, "+1");
        Assert.Equal((2, "TT"), (On(game, "Powerstone"), Taps(game, [.. Tokens(game).Select(t => t.Id)])));
        var stone = Tokens(game)[0].Id;
        game.Emit(new Untapped(stone));
        var rock = Put(game, "Sol Ring", P0, Zone.Hand);
        var bear = Put(game, Creature("Cheap", cost: "{1}"), P0, Zone.Hand);
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([rock], game.LegalActions(P0).OfType<CastSpell>().Select(c => c.Card));

        Round(game);
        var things = new[] { "One", "Two", "Three" }.Select(n => PutTapped(game, Thing(n, "{2}", "Artifact"), P0)).Append(PutTapped(game, Bear, P0)).ToArray();
        Loyal(game, dyfed, "−X", x: x);
        Assert.Equal(tapped, Taps(game, things));
    }

    [Fact]
    public void Dyfed_the_Guiding_Hand_fetches_an_artifact()
    {
        var game = Start(new Do("Bear|Darksteel Myr"));
        var dyfed = Put(game, "Dyfed, the Guiding Hand");
        Top(game, "Darksteel Myr");
        Top(game, Bear);
        Loyal(game, dyfed, "-6");
        Assert.Equal((1, 0, 41), (On(game, "Darksteel Myr"), On(game, "Test Bear"), Library(game)));
    }

    [Theory]
    [InlineData("Foe", 2, 20)]
    [InlineData("Foe|P1", 1, 19)]
    public void Samut_the_Tested_divides_two_damage(string wants, int damage, int life)
    {
        var game = Start(new Do(wants));
        var samut = Arrive(game, "Samut, the Tested", "{2}{R}{G}", 4);
        var foe = Put(game, Creature("Foe", 2, 5), P1);
        Loyal(game, samut, "-2");
        Assert.Equal((damage, life), (Damage(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Samut_the_Tested_gives_double_strike_and_fetches_two()
    {
        var game = Start(new Do("Test Bear|Llanowar Elves|Liliana Vess|Shock"));
        var samut = Put(game, "Samut, the Tested");
        var bear = Put(game, Bear, P0);
        Loyal(game, samut, "+1");
        Fight(game, [bear]);
        Assert.Equal(16, Life(game, P1));
        Next(game, P1);
        Assert.False(Has(game, bear, "DoubleStrike"));
        Next(game, P0);
        foreach (var name in new[] { "Shock", "Liliana Vess", "Llanowar Elves", "Ornithopter" })
            Top(game, name);
        Loyal(game, samut, "-7");
        Assert.Equal((1, 1, 0, 42), (On(game, "Llanowar Elves"), On(game, "Liliana Vess"), On(game, "Ornithopter"), Library(game)));
        Assert.Equal(5, Loyalty(game, game.Find("Liliana Vess").Id));
    }

    [Fact]
    public void Nissa_Revane_calls_her_Chosen_and_the_Elves()
    {
        var game = Start();
        var nissa = Arrive(game, "Nissa Revane", "{2}{G}{G}", 2);
        Loyal(game, nissa, "+1", "nissa's chosen");
        Assert.Equal(40, Library(game));
        Round(game);
        Top(game, "Nissa's Chosen");
        Top(game, Bear);
        Loyal(game, nissa, "+1", "nissa's chosen");
        Assert.Equal((1, 41), (On(game, "Nissa's Chosen"), Library(game)));

        Round(game);
        Put(game, "Llanowar Elves");
        Put(game, "Llanowar Elves", P1);
        Loyal(game, nissa, "+1", "each elf");
        Assert.Equal(24, Life(game));

        Round(game);
        foreach (var name in new[] { "Llanowar Elves", "Nissa's Chosen", "Ornithopter", "Llanowar Elves" })
            Top(game, name);
        Loyal(game, nissa, "-7");
        Assert.Equal((3, 2, 0, 42), (On(game, "Llanowar Elves"), On(game, "Nissa's Chosen"), On(game, "Ornithopter"), Library(game)));
    }

    [Fact]
    public void Liliana_Vess_has_them_discard_finds_a_card_and_raises_all_the_dead()
    {
        var game = Start(new Do("P1|Shock"), new Do("Opt"));
        var liliana = Arrive(game, "Liliana Vess", "{3}{B}{B}", 5);
        var (opt, keep) = (Put(game, "Opt", P1, Zone.Hand), Put(game, "Murder", P1, Zone.Hand));
        Put(game, "Murder", P0, Zone.Hand);
        Loyal(game, liliana, "+1");
        Assert.Equal((Zone.Graveyard, Zone.Hand, 1), (In(game, opt), In(game, keep), Hand(game)));

        Round(game);
        var shock = Put(game, "Shock", P0, Zone.Library);
        Loyal(game, liliana, "-2");
        Assert.Equal((shock, 41, 1), (game.P0().Library[0], Library(game), Hand(game)));

        Round(game);
        var dead = new[] { Put(game, Bear, P0, Zone.Graveyard), Put(game, "Ornithopter", P1, Zone.Graveyard), Put(game, "Llanowar Elves", P1, Zone.Graveyard) };
        Loyal(game, liliana, "-8");
        Assert.All(dead, x => Assert.Equal((Zone.Battlefield, P0), (In(game, x), Of(game, x))));
        Assert.Equal(Zone.Graveyard, In(game, opt));
    }

    [Fact]
    public void Sarkhan_Unbroken_draws_adds_mana_and_calls_Dragons()
    {
        var game = Start(new Do(says: "Blue"));
        var sarkhan = Arrive(game, "Sarkhan Unbroken", "{2}{G}{U}{R}", 4);
        Pool(game, "");
        Loyal(game, sarkhan, "+1");
        Assert.Equal((1, 1, 1), (Hand(game), game.P0().Pool.Total, game.P0().Pool.Of(Color.Blue)));
        Round(game);
        Loyal(game, sarkhan, "-2");
        Assert.Equal("1 x 4/4 Red Creature Dragon", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Round(game);
        foreach (var type in new[] { "Dragon", "Goblin", "Dragon", "Dragon" })
            Top(game, Creature($"A {type}", type: type));
        Loyal(game, sarkhan, "-8");
        Assert.Equal((3, 0, 40), (On(game, "A Dragon"), On(game, "A Goblin"), Library(game)));
    }

    [Fact]
    public void Nissa_Vital_Force_wakes_a_land_until_her_next_turn()
    {
        var game = Start(new Do("Forest"));
        var nissa = Arrive(game, "Nissa, Vital Force", "{3}{G}{G}", 5);
        Put(game, "Plains", P1);
        Assert.False(CanUse(game, nissa, "+1"));
        var forest = Put(game, "Forest");
        game.Tap(forest);
        Loyal(game, nissa, "+1");
        Assert.Equal(("5/5 Colorless Creature Land Elemental Forest", "u", true), (Looks(game, forest), Taps(game, [forest]), Has(game, forest, "Haste")));
        Assert.Equal("G", TapsFor(game, forest));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, forest));
        Next(game, P0);
        Assert.Equal(("Colorless Land Forest", false), (Looks(game, forest), Has(game, forest, "Haste")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Nissa_Vital_Force_returns_a_permanent_card_and_draws_for_lands(bool draws, int drawn)
    {
        var game = Start(new Do("Shock|Mind Stone", yes: draws));
        var nissa = Put(game, "Nissa, Vital Force");
        var shock = Put(game, "Shock", P0, Zone.Graveyard);
        Set(game, nissa, 9);
        Assert.False(CanUse(game, nissa, "-3"));
        var stone = Put(game, "Mind Stone", P0, Zone.Graveyard);
        Loyal(game, nissa, "-3");
        Assert.Equal("Graveyard,Hand", Zones(game, shock, stone));
        Round(game);
        Loyal(game, nissa, "-6", left: 0);
        Enter(game, "Forest", P1);
        Enter(game, "Mind Stone");
        Assert.Equal(1, Hand(game));
        PlayLand(game, "Forest");
        Assert.Equal(1 + drawn, Hand(game));
    }

    [Fact]
    public void Tezzeret_Cruel_Machinist_draws_and_makes_an_artifact_fight()
    {
        var game = Start(new Do("Bonesplitter"));
        var tezzeret = Arrive(game, "Tezzeret, Cruel Machinist", "{4}{U}{U}", 4);
        Loyal(game, tezzeret, "+1");
        Assert.Equal(1, Hand(game));
        Round(game);
        Put(game, "Sol Ring", P1);
        Assert.False(CanUse(game, tezzeret, "0"));
        var blade = Put(game, "Bonesplitter");
        Loyal(game, tezzeret, "0");
        Assert.Equal((3, "5/5 Colorless Artifact Creature Equipment"), (Loyalty(game, tezzeret), Looks(game, blade)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, blade));
        Next(game, P0);
        Assert.Equal("Colorless Artifact Equipment", Looks(game, blade));
    }

    [Theory]
    [InlineData("Shock|Forest|Llanowar Elves", 3)]
    [InlineData("nothing", 0)]
    public void Tezzeret_Cruel_Machinist_puts_cards_face_down_as_artifact_creatures(string wants, int count)
    {
        var game = Start(new Do(wants, few: true));
        var tezzeret = Put(game, "Tezzeret, Cruel Machinist");
        var cards = new[] { "Shock", "Forest", "Llanowar Elves" }.Select(x => Put(game, x, P0, Zone.Hand)).ToArray();
        Loyal(game, tezzeret, "-7");
        Assert.Equal(3 - count, Hand(game));
        foreach (var card in cards.Take(count))
        {
            Assert.Equal((Zone.Battlefield, true, "5/5 Colorless Artifact Creature"), (In(game, card), game.State.Object(card).FaceDown, Looks(game, card)));
            Assert.Empty(Abilities(game, card));
        }
        Round(game);
        foreach (var card in cards.Take(count))
            Assert.Equal("5/5 Colorless Artifact Creature", Looks(game, card));
    }

    [Fact]
    public void Nissa_Worldwaker_wakes_lands_for_good()
    {
        var game = Start(new Do("Island|Forest|Plains|Cave"));
        var nissa = Arrive(game, "Nissa, Worldwaker", "{3}{G}{G}", 3);
        var island = Put(game, "Island");
        Loyal(game, nissa, "+1", "elemental");
        Assert.Equal(("4/4 Colorless Creature Land Elemental Island", true), (Looks(game, island), Has(game, island, "Trample")));
        Round(game);
        Round(game);
        Assert.Equal("4/4 Colorless Creature Land Elemental Island", Looks(game, island));

        game.Tap(island);
        var forests = Enumerable.Range(0, 5).Select(_ => PutTapped(game, Named("Forest"), P0)).ToArray();
        Loyal(game, nissa, "+1", "forest");
        Assert.Equal((1, "T"), (forests.Count(x => Tapped(game, x)), Taps(game, [island])));

        Round(game);
        var (cave, plains) = (Top(game, Thing("Cave", "{0}", "Land")), Top(game, "Plains"));
        Loyal(game, nissa, "-7");
        Assert.Equal((1, 0, "4/4 Colorless Creature Land Elemental Plains", true), (Library(game), Hand(game), Looks(game, plains), Has(game, plains, "Trample")));
        Assert.Equal(Zone.Library, In(game, cave));
        Assert.Equal(40, game.State.Battlefield.Count(x => x.Card.Name == "Forest" && !forests.Contains(x.Id) && PT(game, x.Id) == "4/4"));
        Assert.DoesNotContain("Creature", Now(game, forests[0]).Types);
        Round(game);
        Assert.Equal("4/4", PT(game, plains));
    }

    [Fact]
    public void Liliana_Deaths_Majesty_raises_Zombies_and_kills_the_rest()
    {
        var game = Start(new Do("Elk"));
        var liliana = Arrive(game, "Liliana, Death's Majesty", "{3}{B}{B}", 5);
        Loyal(game, liliana, "+1");
        Assert.Equal(("1 x 2/2 Black Creature Zombie", 38, 2), (Made(game), Library(game), game.P0().Graveyard.Count));
        Round(game);
        var (elk, theirs) = (Put(game, Creature("Elk", 3, 3, "Elk"), P0, Zone.Graveyard), Put(game, Creature("Elk"), P1, Zone.Graveyard));
        Loyal(game, liliana, "-3");
        Assert.Equal((Zone.Battlefield, "3/3 Black Green Creature Elk Zombie", Zone.Graveyard), (In(game, elk), Looks(game, elk), In(game, theirs)));
        Round(game);
        Assert.Equal("3/3 Black Green Creature Elk Zombie", Looks(game, elk));
        var (mine, foe, ghoul) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Creature("Ghoul", type: "Zombie"), P1));
        Loyal(game, liliana, "-7");
        Assert.Equal("Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, elk, mine, foe, ghoul));
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("One|Two", 2, "Battlefield,Battlefield")]
    [InlineData("One|Old", 2, "Battlefield,Battlefield")]
    [InlineData("nothing", 0, "Battlefield,Battlefield")]
    public void Liliana_the_Necromancer_takes_what_she_has_killed(string wants, int mine, string zones)
    {
        var game = Start(new Do(wants, few: true));
        var liliana = Put(game, "Liliana, the Necromancer");
        var (one, two, old, shock) = (Put(game, Creature("One"), P1), Put(game, Creature("Two"), P1), Put(game, Creature("Old"), P0, Zone.Graveyard), Put(game, "Shock", P0, Zone.Graveyard));
        Loyal(game, liliana, "-7");
        Assert.Equal((zones, mine), (Zones(game, one, two), new[] { one, two, old }.Count(x => In(game, x) == Zone.Battlefield && Of(game, x) == P0)));
        Assert.Equal((wants.Contains("Old") ? Zone.Battlefield : Zone.Graveyard, Zone.Graveyard), (In(game, old), In(game, shock)));
    }

    [Fact]
    public void Liliana_the_Necromancer_drains_and_returns_a_creature_card()
    {
        var game = Start(new Do("P1|Old"));
        var liliana = Arrive(game, "Liliana, the Necromancer", "{3}{B}{B}", 4);
        Loyal(game, liliana, "+1");
        Assert.Equal((20, 18), (Life(game), Life(game, P1)));
        Round(game);
        var (old, shock) = (Put(game, Creature("Old"), P0, Zone.Graveyard), Put(game, "Shock", P0, Zone.Graveyard));
        Loyal(game, liliana, "-1");
        Assert.Equal("Hand,Graveyard", Zones(game, old, shock));
    }

    [Theory]
    [InlineData(3, "6/6", "7/7")]
    [InlineData(0, "3/3", "4/4")]
    public void Elspeth_Undaunted_Hero_counts_devotion_as_she_ends(int left, string bear, string elk)
    {
        var game = Start(new Do("Elk"));
        var elspeth = Arrive(game, "Elspeth, Undaunted Hero", "{2}{W}{W}{W}", 5);
        var (one, two, foe) = (Put(game, Bear, P0), Put(game, Creature("Elk"), P0), Put(game, Creature("Knight", cost: "{W}{W}"), P1));
        Loyal(game, elspeth, "+2");
        Assert.Equal((1, 0), (Counters(game, two), Counters(game, foe)));
        Round(game);
        Put(game, Thing("Banner", "{1}{W}", "Artifact"), P0);
        Loyal(game, elspeth, "-8", left: left);
        var late = Put(game, Creature("Late"), P0);
        Assert.Equal([bear, elk, "2/2", "2/2"], new[] { one, two, foe, late }.Select(x => PT(game, x)));
        Assert.Equal([true, true, false, false], new[] { one, two, foe, late }.Select(x => Has(game, x, "Flying")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, one), Has(game, one, "Flying")));
    }

    [Theory]
    [InlineData(Zone.Library)]
    [InlineData(Zone.Graveyard)]
    public void Elspeth_Undaunted_Hero_finds_a_Sunlit_Hoplite(Zone from)
    {
        var game = Start();
        var elspeth = Put(game, "Elspeth, Undaunted Hero");
        var hoplite = Put(game, "Sunlit Hoplite", P0, from);
        Loyal(game, elspeth, "-2");
        Assert.Equal((Zone.Battlefield, 40), (In(game, hoplite), Library(game)));
    }

    [Fact]
    public void Nissa_Genesis_Mage_untaps_pumps_and_sows()
    {
        var game = Start(new Do("One|Two|Three|Forest|Island"));
        var nissa = Arrive(game, "Nissa, Genesis Mage", "{5}{G}{G}", 5);
        var creatures = new[] { "One", "Two", "Three" }.Select(x => PutTapped(game, Creature(x), P0)).ToArray();
        var lands = new[] { "Forest", "Forest", "Island" }.Select(x => PutTapped(game, Named(x), P0)).ToArray();
        Loyal(game, nissa, "+2");
        Assert.Equal("uuTuuT", Taps(game, [.. creatures, .. lands]));
        Round(game);
        Loyal(game, nissa, "-3");
        Assert.Equal(("7/7", "2/2"), (PT(game, creatures[0]), PT(game, creatures[1])));
        Round(game);
        Assert.Equal("2/2", PT(game, creatures[0]));
    }

    [Fact]
    public void Nissa_Genesis_Mage_puts_creatures_and_lands_from_the_top_ten()
    {
        var game = Start();
        var nissa = Put(game, "Nissa, Genesis Mage");
        var eleventh = Top(game, Creature("Eleventh"));
        foreach (var name in new[] { "Shock", "Opt", "Murder", "Mind Stone", "Duress", "Island", "Forest", "Ornithopter", "Llanowar Elves", "Divination" })
            Top(game, name);
        Loyal(game, nissa, "-10");
        Assert.Equal((5, 47, eleventh), (game.State.Battlefield.Count(), Library(game), game.P0().Library[0]));
        Assert.Equal(["Divination", "Duress", "Mind Stone", "Murder", "Opt", "Shock"], game.P0().Library.TakeLast(6).Select(x => game.State.Object(x).Card.Name).Order());
        Assert.Equal((1, 1), (On(game, "Ornithopter"), On(game, "Llanowar Elves")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Tezzeret_Agent_of_Bolas_looks_for_an_artifact(bool yes, int found)
    {
        var game = Start(new Do("Shock|Mind Stone", yes: yes, few: !yes));
        var tezzeret = Arrive(game, "Tezzeret, Agent of Bolas", "{2}{U}{B}", 3);
        var sixth = Top(game, "Sol Ring");
        foreach (var name in new[] { "Opt", "Mind Stone", "Shock", "Forest", "Murder" })
            Top(game, name);
        Loyal(game, tezzeret, "+1");
        Assert.Equal((found, sixth, 46 - found), (Hand(game), game.P0().Library[0], Library(game)));
        Assert.Equal(found == 1 ? Zone.Hand : Zone.Library, game.Find("Mind Stone").Zone);
    }

    [Fact]
    public void Tezzeret_Agent_of_Bolas_animates_an_artifact_and_drains_twice_the_artifacts()
    {
        var game = Start(new Do("Ornithopter|Mind Stone|P1"));
        var tezzeret = Put(game, "Tezzeret, Agent of Bolas");
        var (thopter, stone) = (Put(game, "Ornithopter"), Put(game, "Mind Stone", P1));
        Count(game, thopter, "+1/+1", 1);
        Loyal(game, tezzeret, "-1");
        Assert.Equal(("6/6 Colorless Artifact Creature Thopter", true), (Looks(game, thopter), Has(game, thopter, "Flying")));
        game.MoveToZone(thopter, Zone.Hand);
        Round(game);
        Loyal(game, tezzeret, "-1");
        Round(game);
        Assert.Equal("5/5 Colorless Artifact Creature", Looks(game, stone));
        Put(game, "Sol Ring");
        Loyal(game, tezzeret, "-4", settle: false);
        Put(game, "Ornithopter");
        Put(game, "Bonesplitter");
        Settle(game);
        Assert.Equal((26, 14), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Kiora_Master_of_the_Depths_untaps_digs_and_lets_Octopuses_fight()
    {
        var game = Start(new Do("Foe|Island|Llanowar Elves"));
        var kiora = Arrive(game, "Kiora, Master of the Depths", "{2}{G}{U}", 4);
        Loyal(game, kiora, "+1");
        Round(game);
        var (foe, bear, island) = (PutTapped(game, Creature("Foe", 1, 9), P1), PutTapped(game, Bear, P0), PutTapped(game, Named("Island"), P0));
        Loyal(game, kiora, "+1");
        Assert.Equal("uTu", Taps(game, foe, bear, island));

        Round(game);
        foreach (var name in new[] { "Ornithopter", "Llanowar Elves", "Island", "Shock" })
            Top(game, name);
        Loyal(game, kiora, "-2");
        Assert.Equal(["Island", "Llanowar Elves"], game.P0().Hand.Select(x => game.State.Object(x).Card.Name).Order());
        Assert.Equal(["Ornithopter", "Shock"], game.P0().Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

        Round(game);
        Loyal(game, kiora, "-8", settle: false);
        ResolveTop(game);
        Assert.Equal("3 x 8/8 Blue Creature Octopus", Made(game));
        ResolveTop(game);
        Assert.Equal((8, 1), (Damage(game, foe), Tokens(game).Count(x => Damage(game, x.Id) == 1)));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Tamiyo_Inquisitive_Student_investigates_and_becomes_a_scholar_with_the_third_draw()
    {
        var game = Start(new Do("Giant Growth"));
        var tamiyo = Play(game, "Tamiyo, Inquisitive Student // Tamiyo, Seasoned Scholar", "{U}");
        Assert.Equal(("0/3", true), (PT(game, tamiyo), Has(game, tamiyo, "Flying")));
        Fight(game, [tamiyo]);
        Assert.Equal(1, On(game, "Clue"));
        Next(game, P1);
        for (var i = 0; i < 2; i++)
            game.Draw(P0, 1);
        for (var i = 0; i < 3; i++)
            game.Draw(P1, 1);
        Settle(game);
        Assert.Equal("0/3", PT(game, tamiyo));
        game.Draw(P0, 1);
        Settle(game);
        var scholar = game.State.Battlefield.Single(x => x.Id == tamiyo || x.Card.Name.Contains("Tamiyo")).Id;
        Assert.Equal((2, "Blue Green Planeswalker Tamiyo", P0), (Loyalty(game, scholar), Looks(game, scholar), Of(game, scholar)));

        Next(game, P0);
        Loyal(game, scholar, "+2");
        Next(game, P1);
        var (one, two) = (Put(game, Creature("One", 3, 3), P1), Put(game, Creature("Two", 3, 3), P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [one, two], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(one, TargetRef.Of(P0)).Add(two, TargetRef.Of(scholar))));
        Settle(game);
        Assert.Equal(("2/3", "2/3"), (PT(game, one), PT(game, two)));
        Next(game, P0);
        Assert.Equal("3/3", PT(game, one));
    }

    [Theory]
    [InlineData("Giant Growth", 1)]
    [InlineData("Shock", 0)]
    public void Tamiyo_Seasoned_Scholar_returns_a_spell_and_draws_half_the_library(string spell, int mana)
    {
        var game = Start(new Do($"Llanowar Elves|{spell}"));
        var tamiyo = Put(game, "Tamiyo, Inquisitive Student // Tamiyo, Seasoned Scholar");
        for (var i = 0; i < 3; i++)
            game.Draw(P0, 1);
        Settle(game);
        var scholar = game.State.Battlefield.Single().Id;
        Put(game, "Llanowar Elves", P0, Zone.Graveyard);
        var card = Put(game, spell, P0, Zone.Graveyard);
        Pool(game, "");
        Loyal(game, scholar, "-3");
        Assert.Equal((Zone.Hand, mana), (In(game, card), game.P0().Pool.Total));

        Round(game);
        Loyal(game, scholar, "-7");
        Assert.Equal((4 + 19, 18), (Hand(game), Library(game)));
        Round(game);
        Assert.Equal(23, Hand(game));
    }

    [Fact]
    public void Sorin_Grim_Nemesis_reveals_burns_for_X_and_makes_Knights()
    {
        var game = Start(new Do("Foe", number: 4));
        var sorin = Arrive(game, "Sorin, Grim Nemesis", "{4}{W}{B}", 6);
        var card = Top(game, "Nissa, Genesis Mage");
        Loyal(game, sorin, "+1");
        Assert.Equal((Zone.Hand, 20, 13), (In(game, card), Life(game), Life(game, P1)));
        Round(game);
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Loyal(game, sorin, "−X", x: 4, left: 2);
        Assert.Equal((4, 24), (Damage(game, foe), Life(game)));
        Round(game);
        game.Emit(new LifeChanged(P1, 14, "test"));
        Loyal(game, sorin, "-9");
        Assert.Equal("27 x 1/1 Black Creature Knight Vampire", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Lifelink"));
    }

    [Fact]
    public void Oko_Lorwyn_Liege_shifts_shape_and_shrinks()
    {
        var game = Start(new Do("Foe"));
        var oko = Arrive(game, "Oko, Lorwyn Liege // Oko, Shadowmoor Scion", "{2}{U}", 3);
        var foe = Put(game, Creature("Foe"), P1);
        Loyal(game, oko, "+2");
        Round(game);
        Assert.True(new[] { "Goblin", "Elf", "Sliver", "Bear" }.All(Now(game, foe).Subtypes.Contains) || Has(game, foe, "Changeling"));
        Loyal(game, oko, "+1");
        Assert.Equal("0/2", PT(game, foe));
        Next(game, P1);
        Assert.Equal("0/2", PT(game, foe));
        Next(game, P0);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Forest", true)]
    [InlineData("Forest", false)]
    [InlineData("Island", true)]
    public void Oko_turns_for_a_mana_as_the_first_main_phase_begins(string land, bool yes)
    {
        var game = Start(new Do("Shock|Llanowar Elves", yes: yes, says: "Elf"));
        var oko = Put(game, "Oko, Lorwyn Liege // Oko, Shadowmoor Scion");
        var (first, other) = (Put(game, land), Put(game, "Island"));
        Settle(game);
        Next(game, P1);
        Assert.Contains("Blue", Looks(game, oko));
        Next(game, P0);
        var turned = land == "Forest" && yes;
        Assert.Equal((turned ? "Green Planeswalker Oko" : "Blue Planeswalker Oko", 3, turned), (Looks(game, oko), Loyalty(game, oko), Tapped(game, first)));
        if (!turned)
            return;
        foreach (var name in new[] { "Shock", "Llanowar Elves", "Island" })
            Top(game, name);
        Loyal(game, oko, "-1");
        Assert.Equal((1, 2, Zone.Hand), (Hand(game), game.P0().Graveyard.Count, game.Find("Llanowar Elves").Zone));

        game.Tap(other);
        Round(game);
        Loyal(game, oko, "-3");
        Assert.Equal("2 x 3/3 Green Creature Elk", Made(game));

        Round(game);
        var (elf, theirs) = (Put(game, "Llanowar Elves"), Put(game, "Llanowar Elves", P1));
        Loyal(game, oko, "-6");
        Assert.Equal(("4/4", true, true, "1/1"), (PT(game, elf), Has(game, elf, "Vigilance"), Has(game, elf, "Hexproof"), PT(game, theirs)));
        Assert.Equal("3/3", PT(game, Tokens(game)[0].Id));

        game.Emit(new Untapped(other));
        Round(game);
        Assert.Equal("Blue Planeswalker Oko", Looks(game, oko));
    }

    [Fact]
    public void Kaito_Cunning_Infiltrator_grows_slips_by_and_answers_every_spell()
    {
        var game = Start(new Do("One|Shock"));
        var kaito = Arrive(game, "Kaito, Cunning Infiltrator", "{1}{U}{U}", 3);
        var (one, two, wall) = (Put(game, Creature("One"), P0), Put(game, Creature("Two"), P0), Put(game, Creature("Wall", 0, 9), P1));
        var (shock, keep) = (Put(game, "Shock", P0, Zone.Hand), Put(game, "Opt", P0, Zone.Hand));
        Loyal(game, kaito, "+1");
        Assert.Equal((Zone.Graveyard, Zone.Hand, 2), (In(game, shock), In(game, keep), Hand(game)));
        Fight(game, [one, two], (wall, one));
        Assert.Equal((6, 16), (Loyalty(game, kaito), Life(game, P1)));
        Hit(game, one, P1, 1, combat: false);
        Hit(game, wall, P0, 1);
        Assert.Equal(6, Loyalty(game, kaito));

        Round(game);
        Fight(game, [one], (wall, one));
        Assert.Equal(6, Loyalty(game, kaito));
        game.Emit(new StepBegan(Step.Main2, P0));
        Loyal(game, kaito, "-2");
        Assert.Equal("1 x 2/1 Blue Creature Ninja", Made(game));

        Round(game);
        Loyal(game, kaito, "-9", left: 0);
        Cast(game, "Opt", P1);
        Assert.Equal("2 x 2/1 Blue Creature Ninja", Made(game));
        Cast(game, "Divination");
        Assert.Equal(("3 x 2/1 Blue Creature Ninja", ""), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Rowan_Fearless_Sparkmage_strikes_singes_and_takes_everything()
    {
        var game = Start(new Do("One|Two|Mine"));
        var rowan = Arrive(game, "Rowan, Fearless Sparkmage", "{3}{R}{R}", 5);
        var (one, two, three, mine) = (Put(game, Creature("One"), P1), Put(game, Creature("Two"), P1), Put(game, Creature("Three"), P1), Put(game, Creature("Mine"), P0));
        Loyal(game, rowan, "+1");
        Assert.Equal(("5/2", true, "2/2"), (PT(game, one), Has(game, one, "FirstStrike"), PT(game, two)));
        Round(game);
        Loyal(game, rowan, "-2");
        Assert.Equal((1, 1, 0), (Damage(game, one), Damage(game, two), Damage(game, three)));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [mine], (one, mine), (two, mine), (three, mine));
        Assert.Equal([false, false, true], new[] { one, two, three }.Select(x => game.State.Object(x).Blocks(mine)));
        game.Emit(new CombatEnded());

        Next(game, P1);
        Next(game, P0);
        foreach (var x in new[] { one, mine })
            game.Tap(x);
        Loyal(game, rowan, "-9");
        Assert.All(new[] { one, two, three, mine }, x => Assert.Equal((P0, false, true), (Of(game, x), Tapped(game, x), Has(game, x, "Haste"))));
        Next(game, P1);
        Assert.Equal((P1, P1, P1, P0), (Of(game, one), Of(game, two), Of(game, three), Of(game, mine)));
    }

    static void Leave(Game game, PlayerId of, int cards)
    {
        foreach (var id in game.State.Player(of).Library.Skip(cards).ToList())
            game.MoveToZone(id, Zone.Exile);
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(5, true)]
    [InlineData(8, false)]
    public void Jace_Wielder_of_Mysteries_wins_with_an_empty_library(int cards, bool wins)
    {
        var game = Start(new Do("P1"));
        var jace = Arrive(game, "Jace, Wielder of Mysteries", "{1}{U}{U}{U}", 4);
        Loyal(game, jace, "+1");
        Assert.Equal((1, 38, 39), (Hand(game), Library(game, P1), Library(game)));
        Round(game);
        Leave(game, P0, cards);
        Loyal(game, jace, "-8", left: 0);
        Assert.Equal(wins ? P0 : null, game.State.Winner);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jace_Wielder_of_Mysteries_replaces_the_draw_from_nothing(bool there)
    {
        var game = Start();
        if (there)
            Put(game, "Jace, Wielder of Mysteries");
        Leave(game, P0, 0);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(there ? P0 : P1, game.State.Winner);
    }

    [Theory]
    [InlineData("Llanowar Elves", true, Zone.Hand)]
    [InlineData("Llanowar Elves", false, Zone.Library)]
    [InlineData("Shock", true, Zone.Library)]
    public void Domri_Rade_looks_for_a_creature(string top, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var domri = Arrive(game, "Domri Rade", "{1}{R}{G}", 3);
        var card = Top(game, top);
        Loyal(game, domri, "+1");
        Assert.Equal(zone, In(game, card));
        if (zone == Zone.Library)
            Assert.Equal(card, game.P0().Library[0]);
    }

    [Fact]
    public void Domri_Rade_has_creatures_fight_and_leaves_an_emblem()
    {
        var game = Start(new Do("Mine|Foe"));
        var (domri, mine) = (Put(game, "Domri Rade"), Put(game, Creature("Mine", 3, 5), P0));
        Set(game, domri, 9);
        Assert.False(CanUse(game, domri, "-2"));
        var foe = Put(game, Creature("Foe", 2, 6), P1);
        Loyal(game, domri, "-2");
        Assert.Equal((2, 3), (Damage(game, mine), Damage(game, foe)));
        Round(game);
        Loyal(game, domri, "-2", settle: false);
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal(0, Damage(game, mine));

        Round(game);
        Loyal(game, domri, "-7", left: 0);
        foe = Put(game, Creature("Foe", 2, 6), P1);
        var late = Put(game, Creature("Late"), P0);
        foreach (var keyword in new[] { "DoubleStrike", "Trample", "Hexproof", "Haste" })
            Assert.Equal((true, true, false), (Has(game, mine, keyword), Has(game, late, keyword), Has(game, foe, keyword)));
    }

    [Theory]
    [InlineData("Ornithopter", "1/1 White Artifact Creature Spirit Thopter")]
    [InlineData("Nissa's Chosen", "1/1 White Creature Elf Spirit Warrior")]
    [InlineData("Glorious Anthem", "2/2 White Creature Enchantment Spirit")]
    [InlineData("Holy Strength", "")]
    public void Kaya_Intangible_Slayer_exiles_and_keeps_a_Spirit_copy(string target, string made)
    {
        var game = Start(new Do(target));
        var kaya = Arrive(game, "Kaya, Intangible Slayer", "{3}{W}{W}{B}{B}", 6);
        var bear = Put(game, Bear, P1);
        var id = Put(game, target, P1);
        if (target == "Holy Strength")
            game.Emit(new Attached(id, bear));
        Settle(game);
        Loyal(game, kaya, "-3");
        Assert.Equal((Zone.Exile, made == "" ? "" : "1 x " + made), (In(game, id), Made(game)));
        if (made != "")
            Assert.Equal((true, target), (Has(game, Tokens(game)[0].Id, "Flying"), Tokens(game)[0].Card.Name));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kaya_Intangible_Slayer_drains_and_has_the_opponent_scry(bool scries)
    {
        var asked = new Asked(new Do("Top", yes: scries, few: true));
        var game = Start(second: asked);
        var kaya = Put(game, "Kaya, Intangible Slayer");
        Assert.True(Has(game, kaya, "Hexproof"));
        var spike = Put(game, "Hero's Downfall", P1, Zone.Hand);
        Assert.False(CanCast(game, spike, P1));
        Loyal(game, kaya, "+2");
        Assert.Equal((23, 17), (Life(game), Life(game, P1)));
        Round(game);
        var top = Top(game, Creature("Top"), P1);
        asked.Prompts.Clear();
        Loyal(game, kaya, "0");
        Assert.Equal((2, 38, true), (Hand(game), Library(game), asked.Prompts.Count > 0));
        Assert.Equal(top, scries ? game.P1().Library[^1] : game.P1().Library[0]);
    }

    [Theory]
    [InlineData(true, 21, 1)]
    [InlineData(false, 20, 0)]
    public void Vraska_Golgari_Queen_trades_a_permanent_for_a_card(bool yes, int life, int cards)
    {
        var game = Start(new Do("Vraska, Golgari Queen|Forest", yes: yes, few: true));
        var vraska = Arrive(game, "Vraska, Golgari Queen", "{2}{B}{G}", 4);
        Loyal(game, vraska, "+2");
        Assert.Equal((20, 0, Zone.Battlefield), (Life(game), Hand(game), In(game, vraska)));
        Round(game);
        var forest = Put(game, "Forest");
        Loyal(game, vraska, "+2");
        Assert.Equal((life, cards, yes ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (Life(game), Hand(game), In(game, forest), In(game, vraska)));
    }

    [Fact]
    public void Vraska_Golgari_Queen_destroys_the_cheap_and_makes_assassins()
    {
        var game = Start(new Do("Dear|Forest|Cheap"));
        var vraska = Put(game, "Vraska, Golgari Queen");
        var (dear, land, cheap) = (Put(game, Creature("Dear", cost: "{3}{G}"), P1), Put(game, "Forest", P1), Put(game, Thing("Cheap", "{2}{W}", "Enchantment"), P1));
        Loyal(game, vraska, "-3");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, dear, land, cheap));
        Round(game);
        Loyal(game, vraska, "-9", left: 0);
        var bear = Put(game, Bear, P0);
        Hit(game, dear, P0, 1);
        Hit(game, bear, P1, 1, combat: false);
        Assert.False(Lost(game, P1));
        Fight(game, [bear]);
        Assert.Equal((P0, false), (game.State.Winner, Lost(game, P0)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Quintorius_History_Chaser_makes_Spirits_of_what_leaves_the_graveyard(bool discards)
    {
        var game = Start(new Do("Shock", yes: discards, few: true));
        var quintorius = Arrive(game, "Quintorius, History Chaser", "{2}{R}{W}", 5);
        var shock = Put(game, "Shock", P0, Zone.Hand);
        Loyal(game, quintorius, "+1");
        Assert.Equal((discards ? Zone.Graveyard : Zone.Hand, discards ? 2 : 1, discards ? 37 : 40, discards ? 2 : 0), (In(game, shock), Hand(game), Library(game), game.P0().Graveyard.Count));
        Assert.Empty(Tokens(game));

        Round(game);
        var (old, theirs) = (Put(game, "Opt", P0, Zone.Graveyard), Put(game, "Opt", P1, Zone.Graveyard));
        game.MoveToZone(theirs, Zone.Exile);
        Settle(game);
        Assert.Empty(Tokens(game));
        game.MoveToZone(old, Zone.Hand);
        Settle(game);
        Assert.Equal("1 x 3/2 White Red Creature Spirit", Made(game));
        foreach (var name in new[] { "Llanowar Elves", "Ornithopter" })
            Put(game, name, P0, Zone.Graveyard);
        Put(game, Bear, P0);
        Cast(game, "Rest in Peace");
        Assert.Equal(2, Tokens(game).Count);

        Loyal(game, quintorius, "-4");
        var (spirit, bear) = (Tokens(game)[0].Id, game.Find("Test Bear").Id);
        Assert.Equal((true, true, false, false), (Has(game, spirit, "DoubleStrike"), Has(game, spirit, "Vigilance"), Has(game, bear, "DoubleStrike"), Has(game, bear, "Vigilance")));
        Next(game, P1);
        Assert.False(Has(game, spirit, "DoubleStrike"));
    }

    [Theory]
    [InlineData("Forest", 2, Zone.Graveyard)]
    [InlineData("Shock", 1, Zone.Graveyard)]
    [InlineData("", 1, Zone.Graveyard)]
    public void Lord_Windgrace_draws_another_for_a_land(string card, int hand, Zone zone)
    {
        var game = Start(new Do("Swamp|Island"));
        var windgrace = Arrive(game, "Lord Windgrace", "{2}{B}{R}{G}", 5);
        var id = card == "" ? default(ObjectId?) : Put(game, card, P0, Zone.Hand);
        Loyal(game, windgrace, "+2");
        Assert.Equal(hand, Hand(game));
        if (id is { } discarded)
            Assert.Equal(zone, In(game, discarded));

        Round(game);
        var cards = new[] { "Swamp", "Island", "Plains", "Shock" }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToArray();
        Loyal(game, windgrace, "-3");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, cards));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 7)]
    public void Lord_Windgrace_destroys_six_and_makes_six_Cat_Warriors(bool targets, int left)
    {
        var game = Start(new Do(targets ? "Foe|Rock" : "nothing", few: true));
        var windgrace = Put(game, "Lord Windgrace");
        for (var i = 0; i < 6; i++)
            Put(game, Creature("Foe"), P1);
        Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        Put(game, "Forest", P1);
        Loyal(game, windgrace, "-11");
        Assert.Equal((left + 1, "6 x 2/2 Green Creature Cat Warrior"), (game.State.Battlefield.Count(x => x.Controller == P1), Made(game)));
        var foe = Put(game, Bear, P1);
        Assert.False(Blocks(game, foe, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData("Shock", "Ghoul", 22, 18)]
    [InlineData("Shock", "Test Bear", 20, 20)]
    [InlineData("Ghoul", "Ghoul", 22, 18)]
    public void Liliana_Untouched_by_Death_drains_for_a_milled_Zombie(string one, string two, int life, int theirs)
    {
        var game = Start();
        var liliana = Arrive(game, "Liliana, Untouched by Death", "{2}{B}{B}", 4);
        CardDefinition Card(string name) => name == "Shock" ? Named(name) : Creature(name, type: name == "Ghoul" ? "Zombie" : "Bear");
        Put(game, Creature("Ghoul", type: "Zombie"), P0, Zone.Graveyard);
        Top(game, Creature("Ghoul", type: "Zombie"));
        foreach (var name in new[] { one, two, "Shock" })
            Top(game, Card(name));
        Loyal(game, liliana, "+1");
        Assert.Equal((life, theirs, 41, 4), (Life(game), Life(game, P1), Library(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Liliana_Untouched_by_Death_shrinks_and_lets_Zombies_be_cast_from_the_graveyard()
    {
        var game = Start(new Do("Foe"));
        var liliana = Put(game, "Liliana, Untouched by Death");
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        for (var i = 0; i < 2; i++)
            Put(game, Creature("Ghoul", type: "Zombie"), P0);
        Put(game, Creature("Ghoul", type: "Zombie"), P1);
        Loyal(game, liliana, "-2", settle: false);
        Put(game, Creature("Ghoul", type: "Zombie"), P0);
        Settle(game);
        Assert.Equal("2/2", PT(game, foe));

        Round(game);
        Assert.Equal("5/5", PT(game, foe));
        var (corpse, bear) = (Put(game, "Dregscape Zombie", P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        Assert.False(CanCast(game, corpse));
        Loyal(game, liliana, "-3", left: 0);
        var late = Put(game, "Dregscape Zombie", P0, Zone.Graveyard);
        Assert.Equal((true, true, false), (CanCast(game, corpse), CanCast(game, late), CanCast(game, bear)));
        Pool(game, "{1}");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell);
        Pool(game, "{1}{B}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == corpse), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, corpse), game.P0().Pool.Total));
        Round(game);
        Assert.False(CanCast(game, late));
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, false, 0)]
    [InlineData(true, true, 0)]
    public void Saheeli_Filigree_Master_scries_and_taps_an_artifact_for_a_card(bool yes, bool tapped, int cards)
    {
        var game = Start(new Do("Shock|Sol Ring", yes: yes, few: true));
        var saheeli = Arrive(game, "Saheeli, Filigree Master", "{2}{U}{R}", 3);
        var ring = Put(game, "Sol Ring");
        if (tapped)
            game.Tap(ring);
        Put(game, "Mind Stone", P1);
        var top = Top(game, "Shock");
        Loyal(game, saheeli, "+1");
        Assert.Equal((cards, tapped || yes, top), (Hand(game), Tapped(game, ring), game.P0().Library[^1]));
    }

    [Fact]
    public void Saheeli_Filigree_Master_makes_hasty_Thopters_and_cheaper_artifacts()
    {
        var game = Start();
        var saheeli = Put(game, "Saheeli, Filigree Master");
        var (myr, ring, bear) = (Put(game, "Darksteel Myr"), PutTapped(game, Named("Sol Ring"), P0), Put(game, Bear, P0));
        Loyal(game, saheeli, "-2");
        Assert.Equal("2 x 1/1 Colorless Artifact Creature Thopter", Made(game));
        var thopter = Tokens(game)[0].Id;
        Assert.Equal((true, true), (Has(game, thopter, "Flying"), Has(game, thopter, "Haste")));
        Next(game, P1);
        Assert.Equal((true, false), (Has(game, thopter, "Flying"), Has(game, thopter, "Haste")));
        Next(game, P0);
        Loyal(game, saheeli, "-4", left: 0);
        Assert.Equal(("2/2", "2/2", "1/2", "0/2"), (PT(game, thopter), PT(game, bear), PT(game, myr), PT(game, Put(game, "Ornithopter", P1))));
        var (second, divination) = (Put(game, "Darksteel Myr", P0, Zone.Hand), Put(game, "Divination", P0, Zone.Hand));
        Assert.Equal((false, true, false), (Castable(game, second, "{1}"), Castable(game, second, "{2}"), Castable(game, divination, "{1}{U}")));
        Assert.DoesNotContain("Creature", Now(game, ring).Types);
    }

    [Theory]
    [InlineData("P1", 19, 4)]
    [InlineData("Liliana Vess", 20, 3)]
    [InlineData("nothing", 20, 4)]
    public void Chandra_Dressed_to_Kill_adds_red_and_singes(string wants, int life, int loyalty)
    {
        var game = Start(new Do(wants, few: true));
        var chandra = Arrive(game, "Chandra, Dressed to Kill", "{1}{R}{R}", 3);
        var liliana = Put(game, "Liliana Vess", P1);
        Set(game, liliana, 4);
        Pool(game, "");
        Loyal(game, chandra, "+1", "add {r}");
        Assert.Equal((life, loyalty, 1, 1), (Life(game, P1), Loyalty(game, liliana), game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
    }

    [Theory]
    [InlineData("Volcanic Hammer", true)]
    [InlineData("Divination", false)]
    [InlineData("Mountain", false)]
    public void Chandra_Dressed_to_Kill_exiles_a_card_to_cast_if_red(string name, bool castable)
    {
        var game = Start(new Do("P1"));
        var chandra = Put(game, "Chandra, Dressed to Kill");
        var card = Top(game, name);
        Loyal(game, chandra, "+1", "exile the top");
        Assert.Equal((Zone.Exile, castable), (In(game, card), CanCast(game, card)));
        if (castable)
        {
            Pool(game, "{R}");
            game.Emit(new PriorityGiven(P0));
            Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell);
        }
        Round(game);
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Chandra_Dressed_to_Kill_exiles_five_and_burns_for_the_mana_spent()
    {
        var game = Start(new Do("P1", number: 3));
        var chandra = Put(game, "Chandra, Dressed to Kill");
        var cards = new[] { "Raging Goblin", "Fireball", "Divination", "Mountain", "Volcanic Hammer" }.Select(x => Top(game, x)).ToArray();
        var sixth = game.P0().Library[5];
        Loyal(game, chandra, "-7", left: 0);
        Assert.Equal((Zone.Library, 1), (In(game, sixth), Emblems(game)));
        Assert.All(cards, x => Assert.Equal(Zone.Exile, In(game, x)));
        Assert.Equal([true, true, false, false, true], cards.Select(x => CanCast(game, x)));
        Pool(game, "{3}{R}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cards[1]), P0);
        Settle(game);
        Assert.Equal((13, 0), (Life(game, P1), game.P0().Pool.Total));
        Cast(game, "Divination");
        Assert.Equal(13, Life(game, P1));
        Round(game);
        Assert.False(CanCast(game, cards[0]));
        Cast(game, "Raging Goblin");
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void Dihada_Binder_of_Wills_guards_a_legend_and_sorts_the_top_four()
    {
        var game = Start(new Do("Test Bear|Thalia, Guardian of Thraben|Sorin, Grim Nemesis|Shock"));
        var dihada = Arrive(game, "Dihada, Binder of Wills", "{1}{R}{W}{B}", 5);
        var (bear, thalia) = (Put(game, Bear, P0), Put(game, "Thalia, Guardian of Thraben"));
        Loyal(game, dihada, "+2");
        Next(game, P1);
        foreach (var keyword in new[] { "Vigilance", "Lifelink", "Indestructible" })
            Assert.Equal((true, false), (Has(game, thalia, keyword), Has(game, bear, keyword)));
        Next(game, P0);
        Assert.False(Has(game, thalia, "Indestructible"));

        foreach (var name in new[] { "Shock", "Sorin, Grim Nemesis", "Forest", "Thalia, Guardian of Thraben" })
            Top(game, name);
        Loyal(game, dihada, "-3");
        Assert.Equal(["Sorin, Grim Nemesis", "Thalia, Guardian of Thraben"], game.P0().Hand.Select(x => game.State.Object(x).Card.Name).Order());
        Assert.Equal((2, 2, 40), (game.P0().Graveyard.Count, On(game, "Treasure"), Library(game)));
    }

    [Fact]
    public void Dihada_Binder_of_Wills_takes_all_nonland_permanents_for_a_turn()
    {
        var game = Start();
        var dihada = Put(game, "Dihada, Binder of Wills");
        var (bear, ring, land) = (PutTapped(game, Bear, P1), PutTapped(game, Named("Sol Ring"), P1), PutTapped(game, Named("Forest"), P1));
        var mine = PutTapped(game, Bear, P0);
        Loyal(game, dihada, "-11");
        Assert.Equal((P0, P0, P1, "uuTu"), (Of(game, bear), Of(game, ring), Of(game, land), Taps(game, [bear, ring, land, mine])));
        Assert.Equal((true, false), (Has(game, bear, "Haste"), Has(game, land, "Haste")));
        Next(game, P1);
        Assert.Equal((P1, P1, false), (Of(game, bear), Of(game, ring), Has(game, bear, "Haste")));
    }

    [Theory]
    [InlineData("Mind Stone", Zone.Graveyard, 1)]
    [InlineData("Glorious Anthem", Zone.Graveyard, 1)]
    [InlineData("Darksteel Myr", Zone.Battlefield, 1)]
    public void Vraska_Relic_Seeker_destroys_for_a_Treasure(string target, Zone zone, int treasures)
    {
        var game = Start(new Do($"Forest|{target}|P1"));
        var vraska = Arrive(game, "Vraska, Relic Seeker", "{4}{B}{G}", 6);
        Loyal(game, vraska, "+2");
        Assert.Equal("1 x 2/2 Black Creature Pirate", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Menace"));
        Round(game);
        Put(game, "Forest", P1);
        var id = Put(game, target, P1);
        Loyal(game, vraska, "-3");
        Assert.Equal((zone, treasures), (In(game, id), On(game, "Treasure")));
        Round(game);
        Loyal(game, vraska, "-10");
        Assert.Equal((20, 1), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Mine", 2)]
    [InlineData("Kasmina, Enigmatic Mentor", 2)]
    [InlineData("Theirs", 0)]
    [InlineData("P0", 0)]
    public void Kasmina_Enigmatic_Mentor_taxes_spells_at_her_side(string target, int more)
    {
        var game = Start(new Do("Shock"), new Do(target));
        var kasmina = Arrive(game, "Kasmina, Enigmatic Mentor", "{3}{U}", 5);
        var bolt = Put(game, "Shock", P1, Zone.Hand);
        if (target == "Mine")
            Put(game, Creature("Mine", 2, 5), P0);
        if (target == "Theirs")
            Put(game, Creature("Theirs", 2, 5), P1);
        Pool(game, "{4}{R}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Assert.Equal(4 - more, game.P1().Pool.Total);
        Settle(game);
        Assert.Equal(target switch { "Mine" => (5, 20, 2), "Theirs" => (5, 20, 2), "P0" => (5, 18, 0), _ => (3, 20, 0) },
            (Loyalty(game, kasmina), Life(game), target is "Mine" or "Theirs" ? Damage(game, game.Find(target).Id) : 0));

        var (shock, keep) = (Put(game, "Shock", P0, Zone.Hand), Put(game, "Opt", P0, Zone.Hand));
        Assert.True(Castable(game, shock, "{R}"));
        Loyal(game, kasmina, "-2");
        Assert.Equal(("1 x 2/2 Blue Creature Wizard", Zone.Graveyard, Zone.Hand, 2), (Made(game), In(game, shock), In(game, keep), Hand(game)));
    }

    [Theory]
    [InlineData("Foe", 3, 20, 0)]
    [InlineData("Foe|P1", 0, 0, 0)]
    [InlineData("Foe|P1|Other", 1, 19, 1)]
    public void Ral_Caller_of_Storms_divides_three_damage(string wants, int foes, int life, int others)
    {
        var game = Start(new Do(wants));
        var ral = Arrive(game, "Ral, Caller of Storms", "{4}{U}{R}", 4);
        Loyal(game, ral, "+1");
        Assert.Equal(1, Hand(game));
        Round(game);
        var (foe, other) = (Put(game, Creature("Foe", 2, 9), P1), Put(game, Creature("Other", 2, 9), P1));
        Loyal(game, ral, "-2");
        if (foes == 0)
            Assert.Equal((3, true, true), (Damage(game, foe) + 20 - Life(game, P1), Damage(game, foe) > 0, Life(game, P1) < 20));
        else
            Assert.Equal((foes, life, others), (Damage(game, foe), Life(game, P1), Damage(game, other)));
        Assert.Equal(3, Loyalty(game, ral));
        Round(game);
        var mine = Put(game, Creature("Mine", 2, 9), P0);
        Loyal(game, ral, "-7");
        Assert.Equal((8, 7, 7, 0), (Hand(game), Damage(game, foe), Damage(game, other), Damage(game, mine)));
    }

    [Theory]
    [InlineData("Shock", 0)]
    [InlineData("", 0)]
    public void Angrath_the_Flame_Chained_discards_and_burns(string held, int hand)
    {
        var game = Start();
        var angrath = Arrive(game, "Angrath, the Flame-Chained", "{3}{B}{R}", 4);
        if (held != "")
            Put(game, held, P1, Zone.Hand);
        Put(game, "Opt", P0, Zone.Hand);
        Loyal(game, angrath, "+1");
        Assert.Equal((hand, 18, 1, 20), (Hand(game, P1), Life(game, P1), Hand(game), Life(game)));
        Round(game);
        foreach (var name in new[] { "Shock", "Forest", "Murder" })
            Put(game, name, P1, Zone.Graveyard);
        Put(game, "Murder", P0, Zone.Graveyard);
        Loyal(game, angrath, "-8");
        Assert.Equal((20, held == "" ? 15 : 14), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{2}{G}", 0, Zone.Graveyard)]
    [InlineData("{3}{G}", 1, Zone.Battlefield)]
    public void Angrath_the_Flame_Chained_borrows_and_sacrifices_the_cheap(string cost, int back, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var angrath = Put(game, "Angrath, the Flame-Chained");
        var foe = PutTapped(game, Creature("Foe", cost: cost), P1);
        Loyal(game, angrath, "-3");
        Assert.Equal((P0, false, true), (Of(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Assert.True(Attacks(game, foe));
        Begin(game, Step.End);
        Assert.Equal(zone, In(game, foe));
        Next(game, P1);
        Assert.Equal(back, On(game, "Foe", P1));
    }

    [Theory]
    [InlineData("Foe", 3, 18, 20)]
    [InlineData("Foe", 0, 20, 20)]
    [InlineData("Mine", 3, 20, 20)]
    public void Ob_Nixilis_the_Hate_Twisted_kills_and_punishes_drawing(string target, int left, int theirs, int life)
    {
        var game = Start(new Do(target));
        var nixilis = Arrive(game, "Ob Nixilis, the Hate-Twisted", "{3}{B}{B}", 5);
        var ids = new[] { Put(game, Creature("Foe"), P1), Put(game, Creature("Mine"), P0) };
        Loyal(game, nixilis, "-2", left: left);
        Assert.Equal(Zone.Graveyard, game.Find(target).Zone);
        Assert.Equal((theirs, life, target == "Foe" ? 2 : 0, target == "Foe" ? 0 : 2), (Life(game, P1), Life(game), Hand(game, P1), Hand(game)));
        Assert.Single(ids, x => In(game, x) == Zone.Battlefield);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chandra_Flames_Catalyst_burns_and_replays_a_red_spell(bool yes)
    {
        var game = Start(new Do("Divination|Raging Goblin|Volcanic Hammer|P1", yes: yes));
        var chandra = Arrive(game, "Chandra, Flame's Catalyst", "{4}{R}{R}", 5);
        Loyal(game, chandra, "+1");
        Assert.Equal((17, 20), (Life(game, P1), Life(game)));
        Round(game);
        var others = new[] { "Divination", "Raging Goblin" }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToArray();
        Set(game, chandra, 9);
        Assert.False(CanUse(game, chandra, "-2"));
        var hammer = Put(game, "Volcanic Hammer", P0, Zone.Graveyard);
        Pool(game, "{1}{R}{R}");
        Loyal(game, chandra, "-2");
        Assert.Equal(yes ? (Zone.Exile, 14, 1) : (Zone.Graveyard, 17, 3), (In(game, hammer), Life(game, P1), game.P0().Pool.Total));
        Assert.Equal("Graveyard,Graveyard", Zones(game, others));
    }

    [Fact]
    public void Chandra_Flames_Catalyst_has_the_whole_hand_cast_free()
    {
        var game = Start(new Do("P1"));
        var chandra = Put(game, "Chandra, Flame's Catalyst");
        var old = Put(game, "Shock", P0, Zone.Hand);
        var top = new[] { "Volcanic Hammer", "Divination", "Murder" }.Select(x => Top(game, x)).ToArray();
        Pool(game, "");
        Loyal(game, chandra, "-8", left: 0);
        Assert.Equal((Zone.Graveyard, 7), (In(game, old), Hand(game)));
        var late = Put(game, "Lava Spike", P0, Zone.Hand);
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        foreach (var card in new[] { top[0], late })
        {
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
            game.Emit(new PriorityGiven(P0));
        }
        Assert.Equal(14, Life(game, P1));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == top[1]);
        Round(game);
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell);
    }

    [Fact]
    public void The_Theorist_Jace_Beleren_draws_in_their_draw_step_bounces_and_grows()
    {
        var game = Start(new Do("Forest|Foe"));
        var jace = Arrive(game, "The Theorist, Jace Beleren", "{2}{U}{U}", 3);
        Begin(game, Step.Draw);
        Assert.Equal(0, Hand(game));
        Next(game, P1, Step.Draw);
        Assert.Equal(1, Hand(game));
        Next(game, P0);
        Loyal(game, jace, "+1");
        Assert.Equal("1 x 1/1 Blue Creature Illusion", Made(game));

        Round(game);
        var (foe, mine, land) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Foe"), P0), Put(game, "Forest", P1));
        Loyal(game, jace, "-2");
        Assert.Equal("Hand,Battlefield,Battlefield", Zones(game, foe, mine, land));
        Round(game);
        Loyal(game, jace, "-2");
        Round(game);
        var theirs = Put(game, Bear, P1);
        Loyal(game, jace, "-6");
        Assert.Equal((4, 4, 4, 0), (Hand(game), Counters(game, mine), Counters(game, Tokens(game)[0].Id), Counters(game, theirs)));
    }

    [Theory]
    [InlineData("P1", 0, 20)]
    [InlineData("P1|P0", 20, 20)]
    [InlineData("nothing", 0, 0)]
    public void Jace_Memory_Adept_mills_and_has_players_draw_twenty(string wants, int mine, int theirs)
    {
        var game = Start(new Do(wants, few: true));
        var jace = Arrive(game, "Jace, Memory Adept", "{3}{U}{U}", 4);
        if (wants != "nothing")
        {
            Loyal(game, jace, "+1");
            Assert.Equal((1, 1), (Hand(game), game.P1().Graveyard.Count));
            Round(game);
            Loyal(game, jace, "0");
            Assert.Equal((11, 0), (game.P1().Graveyard.Count, game.P0().Graveyard.Count));
            Round(game);
        }
        var held = Hand(game);
        Loyal(game, jace, "-7");
        Assert.Equal((mine, theirs), (Hand(game) - held, Hand(game, P1)));
    }

    [Theory]
    [InlineData("One")]
    [InlineData("Two")]
    public void Jace_the_Living_Guildpact_sifts_and_bounces(string buried)
    {
        var game = Start(new Do($"{buried}|Jace, the Living Guildpact|Forest|Foe"));
        var jace = Arrive(game, "Jace, the Living Guildpact", "{2}{U}{U}", 5);
        var (three, two, one) = (Top(game, Creature("Three")), Top(game, Creature("Two")), Top(game, Creature("One")));
        Loyal(game, jace, "+1");
        var (gone, kept) = buried == "One" ? (one, two) : (two, one);
        Assert.Equal((Zone.Graveyard, kept, three), (In(game, gone), game.P0().Library[0], game.P0().Library[1]));

        Round(game);
        Set(game, jace, 9);
        Put(game, "Forest", P1);
        Assert.False(CanUse(game, jace, "-3"));
        var foe = Put(game, Creature("Foe"), P1);
        Loyal(game, jace, "-3");
        Assert.Equal((1, Zone.Hand, Zone.Battlefield), (Hand(game, P1), In(game, foe), In(game, jace)));

        Round(game);
        Put(game, "Shock", P0, Zone.Hand);
        Put(game, "Shock", P1, Zone.Graveyard);
        Loyal(game, jace, "-8", settle: false);
        Settle(game);
        Assert.Equal((7, 37, 0, 0, 42, 0), (Hand(game), Library(game), game.P0().Graveyard.Count, Hand(game, P1), Library(game, P1), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData(40, 14)]
    [InlineData(3, 20)]
    public void The_Royal_Scions_loot_pump_and_throw_a_hand(int library, int life)
    {
        var game = Start(new Do("Shock|Bear|P1"));
        var scions = Arrive(game, "The Royal Scions", "{1}{U}{R}", 5);
        var (shock, keep, bear) = (Put(game, "Shock", P0, Zone.Hand), Put(game, "Opt", P0, Zone.Hand), Put(game, Creature("Bear"), P0));
        Loyal(game, scions, "+1", "draw");
        Assert.Equal((Zone.Graveyard, Zone.Hand, 2), (In(game, shock), In(game, keep), Hand(game)));
        Round(game);
        Loyal(game, scions, "+1", "first strike");
        Assert.Equal(("4/2", true, true), (PT(game, bear), Has(game, bear, "FirstStrike"), Has(game, bear, "Trample")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, bear), Has(game, bear, "Trample")));
        Next(game, P0);
        game.MoveToZone(bear, Zone.Exile);
        Leave(game, P0, library);
        Loyal(game, scions, "-8", left: 0);
        Assert.Equal((life, library == 40 ? 6 : 5), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(0, 3)]
    public void Xenagos_the_Reveler_adds_mana_for_creatures_in_any_mix(int red, int green)
    {
        var game = Start(new Mix([.. Enumerable.Repeat("Red", red), .. Enumerable.Repeat("Green", green)]));
        var xenagos = Arrive(game, "Xenagos, the Reveler", "{2}{R}{G}", 3);
        for (var i = 0; i < 3; i++)
            Put(game, Bear, P0);
        Put(game, Bear, P1);
        Pool(game, "");
        Loyal(game, xenagos, "+1");
        var pool = game.P0().Pool;
        Assert.Equal((3, 3), (pool.Total, pool.Of(Color.Red) + pool.Of(Color.Green)));
        Assert.Equal((red, green), (pool.Of(Color.Red), pool.Of(Color.Green)));
    }

    [Fact]
    public void Goblin_Clearcutter_adds_red_and_green_and_no_other_color()
    {
        var game = Start(new Do(number: 2, says: "Blue"));
        var clearcutter = Put(game, "Goblin Clearcutter");
        Put(game, "Forest");
        // (Use leaves four of each color in the pool.)
        Use(game, clearcutter);
        Settle(game);
        var pool = game.P0().Pool;
        Assert.Equal((23, 11), (pool.Total, pool.Of(Color.Red) + pool.Of(Color.Green)));
    }

    [Fact]
    public void Anikthea_Hand_of_Erebos_makes_a_copy_black_and_nothing_else()
    {
        var game = Start(new Do("Glorious Anthem"));
        var anthem = Put(game, "Glorious Anthem", P0, Zone.Graveyard);
        Enter(game, "Anikthea, Hand of Erebos");
        Settle(game);
        Assert.Equal((Zone.Exile, "1 x 4/4 Black Creature Enchantment Zombie"), (In(game, anthem), Made(game)));
    }

    [Theory]
    [InlineData("Island|Llanowar Elves|Ornithopter|Shock|Mind Stone", 3)]
    [InlineData("Island", 1)]
    public void Xenagos_the_Reveler_makes_a_Satyr_and_opens_the_top_seven(string wants, int count)
    {
        var game = Start(new Do(wants, few: true));
        var xenagos = Put(game, "Xenagos, the Reveler");
        Loyal(game, xenagos, "0");
        Assert.Equal("1 x 2/2 Red Green Creature Satyr", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Haste"));
        Round(game);
        var cards = new[] { "Shock", "Mind Stone", "Opt", "Murder", "Ornithopter", "Llanowar Elves", "Island" }.Select(x => Top(game, x)).ToArray();
        Loyal(game, xenagos, "-6");
        Assert.Equal((count, 7 - count, 40), (cards.Count(x => In(game, x) == Zone.Battlefield), cards.Count(x => In(game, x) == Zone.Exile), Library(game)));
        Assert.Equal(count, cards[4..].Count(x => In(game, x) == Zone.Battlefield));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Quintorius_Kand_discovers_and_rewards_spells_from_exile(bool casts)
    {
        var game = Start(new Do("P1", yes: casts));
        var quintorius = Arrive(game, "Quintorius Kand", "{3}{R}{W}", 4);
        Loyal(game, quintorius, "+1");
        Assert.Equal("1 x 3/2 White Red Creature Spirit", Made(game));
        Round(game);
        Cast(game, "Shock");
        Assert.Equal((18, 20), (Life(game, P1), Life(game)));
        var (elves, colossus) = (Top(game, "Llanowar Elves"), Top(game, "Nissa, Genesis Mage"));
        Loyal(game, quintorius, "-3");
        Assert.Equal((Zone.Library, casts ? Zone.Battlefield : Zone.Hand), (In(game, colossus), In(game, elves)));
        Assert.Equal(casts ? (16, 22) : (18, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Quintorius_Kand_exiles_a_graveyard_for_mana_and_plays_it()
    {
        var game = Start(new Do("P1|Volcanic Hammer|Forest|Divination"));
        var quintorius = Put(game, "Quintorius Kand");
        var cards = new[] { "Volcanic Hammer", "Forest", "Divination" }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToArray();
        var rest = Put(game, "Opt", P0, Zone.Graveyard);
        Pool(game, "");
        Loyal(game, quintorius, "-6");
        Assert.Equal((Zone.Graveyard, 3, 3), (In(game, rest), game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
        Assert.All(cards, x => Assert.Equal(Zone.Exile, In(game, x)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cards[0]), P0);
        Settle(game);
        Assert.Equal((1, 15, 22), (game.P0().Pool.Total, Life(game, P1), Life(game)));
        Assert.True(CanCast(game, cards[1]));
        Round(game);
        Assert.Equal((false, false), (CanCast(game, cards[1]), CanCast(game, cards[2])));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void Jace_Multiverse_Architect_taxes_attacks_on_Jaces(bool pays, bool hasMana, bool attacks)
    {
        var agent = new Do(yes: pays);
        var game = Start(null, agent);
        var jace = Arrive(game, "Jace, Multiverse Architect", "{1}{W}{U}{B}{R}", 4);
        var vess = Put(game, "Liliana Vess");
        Next(game, P1);
        var lands = Enumerable.Range(0, hasMana ? 2 : 1).Select(_ => Put(game, "Plains", P1)).ToArray();
        var foe = Put(game, Bear, P1);
        Combat(game, Step.BeginCombat, [foe]);
        Assert.Equal(attacks, lands.Count(x => Tapped(game, x)) == 2);
        var defenders = Defenders(game, foe);
        Assert.Equal((attacks, true, true), (defenders.Contains(TargetRef.Of(jace)), defenders.Contains(TargetRef.Of(vess)), defenders.Contains(TargetRef.Of(P0))));
        Next(game, P0);
        Next(game, P1);
        Assert.Contains(TargetRef.Of(jace), Defenders(game, foe));
    }

    sealed class Attackers : IDecisionMaker
    {
        public ChooseAttackers Asked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAttackers attackers)
                Asked = attackers;
            return new DecisionResponse();
        }
    }

    /// <summary>What a creature may attack now, as the game lists it when attackers are declared.</summary>
    static List<TargetRef> Defenders(Game game, ObjectId attacker)
    {
        var agents = (IDecisionMaker[])typeof(Game).GetFields(Hidden).Select(x => x.GetValue(game)).First(x => x is IDecisionMaker[]);
        var (at, asked) = (game.State.ActivePlayer.Value, new Attackers());
        (var before, agents[at]) = (agents[at], asked);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.DeclareAttackers]);
        agents[at] = before;
        return asked.Asked.LegalAttacks.Where(x => x.Attacker == attacker).Select(x => x.Defender).ToList();
    }

    [Fact]
    public void Jace_Multiverse_Architect_draws_and_turns_a_permanent_into_another()
    {
        var game = Start(new Do("Jace, Multiverse Architect|Foe|Shock|Mine"));
        var jace = Put(game, "Jace, Multiverse Architect");
        var shock = Put(game, "Shock", P0, Zone.Hand);
        Loyal(game, jace, "+1");
        Assert.Equal((2, shock, 39), (Hand(game), game.P0().Library[^1], Library(game)));
        Round(game);
        Set(game, jace, 9);
        var foe = Put(game, Creature("Foe"), P1);
        Assert.False(CanUse(game, jace, "-3"));
        var mine = Put(game, Creature("Mine"), P0);
        var (below, vess, opt, land) = (Top(game, Bear), Top(game, "Liliana Vess"), Top(game, "Opt"), Top(game, "Island"));
        Loyal(game, jace, "-3");
        Assert.Equal("Exile,Battlefield,Battlefield,Library,Library", Zones(game, mine, foe, vess, opt, land));
        Assert.Equal((5, below, true), (Loyalty(game, vess), game.P0().Library[0], game.P0().Library.TakeLast(2).ToHashSet().SetEquals([opt, land])));
    }

    [Fact]
    public void Jace_Architect_of_Thought_weakens_attackers_until_his_next_turn()
    {
        var game = Start();
        var jace = Arrive(game, "Jace, Architect of Thought", "{2}{U}{U}", 4);
        var (foe, mine) = (Put(game, Creature("Foe", 3, 3), P1), Put(game, Creature("Mine", 3, 3), P0));
        Loyal(game, jace, "+1");
        Attack(game, mine);
        Assert.Equal("3/3", PT(game, mine));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal((18, "2/3"), (Life(game), PT(game, foe)));
        Next(game, P0);
        Assert.Equal("3/3", PT(game, foe));
        Next(game, P1);
        game.Emit(new Untapped(foe));
        Fight(game, [foe]);
        Assert.Equal(15, Life(game));
    }

    [Theory]
    [InlineData("One|Two", "One", 2)]
    [InlineData("One|Two", "Three", 1)]
    public void Jace_Architect_of_Thought_has_the_opponent_make_piles(string pile, string wanted, int hand)
    {
        var game = Start(new Do(wanted, says: wanted), new Do(pile));
        var jace = Put(game, "Jace, Architect of Thought");
        var (fourth, cards) = (Top(game, Creature("Four")), new[] { "Three", "Two", "One" }.Select(x => Top(game, Creature(x))).ToArray());
        Loyal(game, jace, "-2");
        Assert.Equal((hand, 44 - hand, fourth), (Hand(game), Library(game), game.P0().Library[0]));
        Assert.Equal(hand == 2, In(game, cards[1]) == Zone.Hand && In(game, cards[2]) == Zone.Hand);
        Assert.Equal(hand == 1, In(game, cards[0]) == Zone.Hand);
        Assert.Equal(cards.Where(x => In(game, x) != Zone.Hand).ToHashSet(), game.P0().Library.TakeLast(3 - hand).ToHashSet());
    }

    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 20)]
    public void Jace_Architect_of_Thought_takes_a_card_from_each_library_to_cast(bool casts, int life)
    {
        var game = Start(new Do("P1|Volcanic Hammer|Lightning Bolt", yes: casts, few: !casts));
        var jace = Put(game, "Jace, Architect of Thought");
        var (mine, theirs) = (Put(game, "Volcanic Hammer", P0, Zone.Library), Put(game, "Lightning Bolt", P1, Zone.Library));
        Pool(game, "");
        Loyal(game, jace, "-8");
        Assert.Equal((life, casts ? Zone.Graveyard : Zone.Exile, casts ? Zone.Graveyard : Zone.Exile), (Life(game, P1), In(game, mine), In(game, theirs)));
        Assert.Equal((40, 40), (Library(game), Library(game, P1)));
        Assert.False(CanCast(game, mine));
    }

    [Fact]
    public void Tibalt_the_Fiend_Blooded_discards_at_random_burns_and_steals()
    {
        var game = Start(new Do("P1"));
        var tibalt = Arrive(game, "Tibalt, the Fiend-Blooded", "{R}{R}", 2);
        for (var i = 0; i < 3; i++)
            Put(game, "Shock", P0, Zone.Hand);
        Loyal(game, tibalt, "+1");
        Assert.Equal((3, 39, 1), (Hand(game), Library(game), game.P0().Graveyard.Count));
        Round(game);
        for (var i = 0; i < 5; i++)
            Put(game, "Shock", P1, Zone.Hand);
        Loyal(game, tibalt, "-4");
        Assert.Equal((15, 20), (Life(game, P1), Life(game)));
        Round(game);
        var (foe, mine, ring) = (PutTapped(game, Bear, P1), PutTapped(game, Bear, P0), PutTapped(game, Named("Sol Ring"), P1));
        Loyal(game, tibalt, "-6");
        Assert.Equal((P0, P1, "uuT", true, true), (Of(game, foe), Of(game, ring), Taps(game, [foe, mine, ring]), Has(game, foe, "Haste"), Has(game, mine, "Haste")));
        Next(game, P1);
        Assert.Equal((P1, false), (Of(game, foe), Has(game, foe, "Haste")));
    }

    [Fact]
    public void Tibalt_the_Fiend_Blooded_does_not_let_the_discard_be_chosen()
    {
        var asked = new Asked(new Do("Shock"));
        var game = Start(asked);
        var tibalt = Put(game, "Tibalt, the Fiend-Blooded");
        Put(game, "Shock", P0, Zone.Hand);
        asked.Prompts.Clear();
        Loyal(game, tibalt, "+1");
        Assert.Equal((1, 0), (Hand(game), asked.Prompts.Count));
    }

    [Fact]
    public void Sarkhan_Vol_rallies_borrows_and_makes_Dragons()
    {
        var game = Start(new Do("Foe"));
        var sarkhan = Arrive(game, "Sarkhan Vol", "{2}{R}{G}", 4);
        var (mine, foe) = (Put(game, Bear, P0), PutTapped(game, Creature("Foe"), P1));
        Loyal(game, sarkhan, "+1");
        Assert.Equal(("3/3", true, "2/2"), (PT(game, mine), Has(game, mine, "Haste"), PT(game, foe)));
        Round(game);
        Loyal(game, sarkhan, "-2");
        Assert.Equal((P0, false, true), (Of(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Assert.True(Attacks(game, foe));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.Equal((P1, false), (Of(game, foe), Has(game, foe, "Haste")));
        Next(game, P0);
        Loyal(game, sarkhan, "-6");
        Assert.Equal(("5 x 4/4 Red Creature Dragon", true), (Made(game), Has(game, Tokens(game)[4].Id, "Flying")));
    }

    [Fact]
    public void Ajani_Inspiring_Leader_heals_exiles_and_gives_wings()
    {
        var game = Start(new Do("Foe"));
        var ajani = Arrive(game, "Ajani, Inspiring Leader", "{4}{W}{W}", 5);
        Loyal(game, ajani, "+2");
        Assert.Equal(22, Life(game));
        Round(game);
        var (foe, mine) = (Put(game, Creature("Foe"), P1), Put(game, Bear, P0));
        Loyal(game, ajani, "+2");
        Assert.Equal((24, 2, 0), (Life(game), Counters(game, foe), Counters(game, mine)));
        Round(game);
        Loyal(game, ajani, "-3");
        Assert.Equal((Zone.Exile, 22, 24), (In(game, foe), Life(game, P1), Life(game)));
        Round(game);
        Loyal(game, ajani, "-10");
        var late = Put(game, Creature("Late"), P0);
        Assert.Equal((true, true, false), (Has(game, mine, "Flying"), Has(game, mine, "DoubleStrike"), Has(game, late, "Flying")));
        Next(game, P1);
        Assert.False(Has(game, mine, "DoubleStrike"));

        foe = Put(game, Creature("Foe"), P1);
        Next(game, P0);
        Loyal(game, ajani, "+2", settle: false);
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal(24, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Samut_Tyrant_Smasher_hastens_and_scries(bool gone)
    {
        var game = Start(new Do("Foe|Top", few: true));
        var samut = Arrive(game, "Samut, Tyrant Smasher", "{2}{R}{G}", 5);
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        Assert.Equal((true, false), (Has(game, mine, "Haste"), Has(game, foe, "Haste")));
        var top = Top(game, Creature("Top"));
        Loyal(game, samut, "-1", settle: false);
        if (gone)
            game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal(gone ? 0 : 40, game.P0().Library.IndexOf(top));
        if (gone)
            return;
        Assert.Equal(("4/3", true), (PT(game, foe), Has(game, foe, "Haste")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, foe), Has(game, foe, "Haste")));
    }

    [Fact]
    public void Ugin_Eye_of_the_Storms_exiles_the_colored_as_colorless_spells_are_cast()
    {
        var game = Start(new Do("Rock|Foe|Bird"));
        var (rock, foe, bird) = (Put(game, Thing("Rock", "{2}", "Artifact"), P1), Put(game, Creature("Foe"), P1), Put(game, Flier("Bird"), P1));
        var ugin = Play(game, "Ugin, Eye of the Storms", "{7}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, Zone.Exile, Zone.Battlefield, Zone.Battlefield), (In(game, ugin), In(game, foe), In(game, bird), In(game, rock)));
        Settle(game);
        Assert.Equal((Zone.Battlefield, 7), (In(game, ugin), Loyalty(game, ugin)));
        Cast(game, "Opt");
        Assert.Equal(Zone.Battlefield, In(game, bird));
        Next(game, P1);
        Cast(game, "Sol Ring", P1);
        Assert.Equal(Zone.Battlefield, In(game, bird));
        Next(game, P0);
        Cast(game, "Sol Ring");
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, bird), In(game, rock)));
    }

    [Fact]
    public void Ugin_Eye_of_the_Storms_heals_adds_mana_and_casts_the_colorless()
    {
        var game = Start(new Do("Sol Ring|Darksteel Myr|Shock|Forest|Ornithopter"));
        var ugin = Put(game, "Ugin, Eye of the Storms");
        Loyal(game, ugin, "+2");
        Assert.Equal((23, 1), (Life(game), Hand(game)));
        Round(game);
        Pool(game, "");
        Loyal(game, ugin, "0");
        Assert.Equal((3, 3), (game.P0().Pool.Total, game.P0().Pool.Colorless));
        Round(game);
        var cards = new[] { "Sol Ring", "Darksteel Myr", "Shock" }.Select(x => Top(game, x)).ToArray();
        Loyal(game, ugin, "-11");
        Assert.Equal(("Exile,Exile,Library", 40), (Zones(game, cards), Library(game)));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cards[1]), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, cards[1]));
        Round(game);
        Assert.False(CanCast(game, cards[0]));
    }

    [Fact]
    public void Sifa_Grent_drains_goads_and_plays_their_cards_free()
    {
        var game = Start(new Do("P1|Foe|Two"));
        var sifa = Arrive(game, "Sifa Grent", "{3}{B}{R}", 4);
        var (foe, two, mine) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Two"), P1), Put(game, Bear, P0));
        Dies(game, mine);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Loyal(game, sifa, "+1");
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal([true, true], new[] { foe, two }.Select(x => game.State.Object(x).Attacking));
        game.Emit(new CombatEnded());
        Dies(game, foe);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));

        Next(game, P0);
        var (third, land, hammer) = (Top(game, "Opt", P1), Top(game, "Island", P1), Top(game, "Volcanic Hammer", P1));
        Loyal(game, sifa, "-6");
        Assert.Equal("Library,Exile,Exile", Zones(game, third, land, hammer));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == hammer), P0);
        Settle(game);
        Assert.Equal((15, Zone.Graveyard, true), (Life(game, P1), In(game, hammer), CanCast(game, land)));
        Round(game);
        Assert.False(CanCast(game, land));
    }

    [Fact]
    public void Ajani_Outland_Chaperone_punishes_the_tapped()
    {
        var game = Start(new Do("Fresh|Foe"));
        var ajani = Arrive(game, "Ajani, Outland Chaperone", "{1}{W}{W}", 3);
        Loyal(game, ajani, "+1");
        Assert.Equal("1 x 1/1 White Green Creature Kithkin", Made(game));
        Round(game);
        Put(game, Creature("Fresh", 2, 9), P1);
        Set(game, ajani, 9);
        Assert.False(CanUse(game, ajani, "-2"));
        var foe = PutTapped(game, Creature("Foe", 2, 9), P1);
        Loyal(game, ajani, "-2");
        Assert.Equal((4, 0), (Damage(game, foe), Damage(game, game.Find("Fresh").Id)));
    }

    [Theory]
    [InlineData("Mind Stone|Llanowar Elves|Shock|Island|Dear|Deep", 2)]
    [InlineData("Llanowar Elves", 1)]
    public void Ajani_Outland_Chaperone_looks_as_deep_as_his_life(string wants, int count)
    {
        var game = Start(new Do(wants, few: true));
        var ajani = Put(game, "Ajani, Outland Chaperone");
        game.Emit(new LifeChanged(P0, -15, "test"));
        var cards = new[] { Top(game, Creature("Deep")) }.Concat(new[] { "Mind Stone", "Llanowar Elves", "Shock", "Island" }.Select(x => Top(game, x))).Append(Top(game, Creature("Dear", cost: "{3}{G}"))).ToArray();
        Loyal(game, ajani, "-8");
        Assert.Equal((count, 46 - count, count == 2 ? Zone.Battlefield : Zone.Library, Zone.Battlefield), (cards.Count(x => In(game, x) == Zone.Battlefield), Library(game), In(game, cards[1]), In(game, cards[2])));
    }

    [Theory]
    [InlineData("One")]
    [InlineData("Two")]
    public void Teferi_Temporal_Archmage_digs_and_untaps(string wanted)
    {
        var game = Start(new Do($"{wanted}|A|B|C|D"));
        var teferi = Arrive(game, "Teferi, Temporal Archmage", "{4}{U}{U}", 5);
        var (two, one) = (Top(game, Creature("Two")), Top(game, Creature("One")));
        Loyal(game, teferi, "+1");
        var (kept, other) = wanted == "One" ? (one, two) : (two, one);
        Assert.Equal((Zone.Hand, other, 1), (In(game, kept), game.P0().Library[^1], Hand(game)));
        Round(game);
        var tapped = new[] { "A", "B", "C", "D", "E" }.Select(x => PutTapped(game, Thing(x, "{1}", x == "A" ? "Land" : "Artifact"), P0)).ToArray();
        Loyal(game, teferi, "-1");
        Assert.Equal("uuuuT", Taps(game, tapped));
    }

    [Fact]
    public void Teferi_Temporal_Archmage_lets_loyalty_be_used_on_any_turn()
    {
        var game = Start();
        var teferi = Put(game, "Teferi, Temporal Archmage");
        var (ajani, theirs) = (Put(game, "Ajani, Wise Counselor"), Put(game, "Liliana Vess", P1));
        Settle(game);
        Next(game, P1);
        Assert.False(CanUse(game, ajani, "+2"));
        Next(game, P0);
        Loyal(game, teferi, "-10", left: 0);
        Loyal(game, ajani, "+2");
        Next(game, P1, Step.Upkeep);
        Loyal(game, ajani, "+2");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((true, false), (CanUse(game, ajani, "+2"), CanUse(game, theirs, "+1", by: P1)));
    }

    [Theory]
    [InlineData("Forest", true)]
    [InlineData("nothing", false)]
    public void Wrenn_and_Realmbreaker_paint_and_wake_a_land(string wants, bool woken)
    {
        var game = Start(new Do(wants, few: true));
        var wrenn = Arrive(game, "Wrenn and Realmbreaker", "{1}{G}{G}", 4);
        var (forest, theirs) = (Put(game, "Forest"), Put(game, "Plains", P1));
        Assert.Equal(("BGRUW", "W"), (string.Concat(TapsFor(game, forest).Distinct().Order()), TapsFor(game, theirs)));
        Loyal(game, wrenn, "+1");
        Next(game, P1);
        Assert.Equal(woken ? "3/3 Colorless Creature Land Elemental Forest" : "Colorless Land Forest", Looks(game, forest));
        foreach (var keyword in new[] { "Vigilance", "Hexproof", "Haste" })
            Assert.Equal(woken, Has(game, forest, keyword));
        Next(game, P0);
        Assert.Equal(("Colorless Land Forest", false), (Looks(game, forest), Has(game, forest, "Hexproof")));
    }

    [Fact]
    public void Wrenn_and_Realmbreaker_mill_for_a_permanent_and_open_the_graveyard()
    {
        var game = Start(new Do("Shock|Mind Stone|P1", few: true));
        var wrenn = Put(game, "Wrenn and Realmbreaker");
        var old = Put(game, "Bonesplitter", P0, Zone.Graveyard);
        var cards = new[] { "Mind Stone", "Shock", "Llanowar Elves" }.Select(x => Top(game, x)).ToArray();
        Loyal(game, wrenn, "-2");
        Assert.Equal("Hand,Graveyard,Graveyard", Zones(game, cards));
        Round(game);
        Assert.False(CanCast(game, old));
        Loyal(game, wrenn, "-7", left: 0);
        var land = Put(game, "Forest", P0, Zone.Graveyard);
        Assert.Equal((true, true, false, true), (CanCast(game, old), CanCast(game, cards[2]), CanCast(game, cards[1]), CanCast(game, land)));
        Pool(game, "{G}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cards[2]), P0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        Assert.Equal((Zone.Battlefield, 0, Zone.Battlefield), (In(game, cards[2]), game.P0().Pool.Total, In(game, land)));
        Next(game, P1);
        Assert.False(CanCast(game, old));
    }

    [Theory]
    [InlineData("Bat", 1)]
    [InlineData("Test Bear", 0)]
    public void Sorin_Imperious_Bloodlord_blesses_a_creature(string target, int counters)
    {
        var game = Start(new Do(target));
        var sorin = Arrive(game, "Sorin, Imperious Bloodlord", "{2}{B}", 4);
        Put(game, Creature("Bat", type: "Vampire"), P1);
        Assert.False(CanUse(game, sorin, "+1", "deathtouch"));
        var ids = new[] { Put(game, Creature("Bat", type: "Vampire"), P0), Put(game, Bear, P0) };
        var id = ids[counters == 1 ? 0 : 1];
        Loyal(game, sorin, "+1", "deathtouch");
        Assert.Equal((true, true, counters), (Has(game, id, "Deathtouch"), Has(game, id, "Lifelink"), Counters(game, id)));
        Next(game, P1);
        Assert.Equal((false, counters), (Has(game, id, "Lifelink"), Counters(game, id)));
    }

    [Theory]
    [InlineData(true, true, 23, 17)]
    [InlineData(false, true, 20, 20)]
    [InlineData(true, false, 20, 20)]
    public void Sorin_Imperious_Bloodlord_drinks_a_Vampire(bool yes, bool vampire, int life, int theirs)
    {
        var game = Start(new Do("Bat|P1", yes: yes, few: !yes));
        var sorin = Put(game, "Sorin, Imperious Bloodlord");
        var (bat, bear) = (Put(game, Creature("Bat", type: "Vampire"), vampire ? P0 : P1), Put(game, Bear, P0));
        Loyal(game, sorin, "+1", "sacrifice");
        Assert.Equal((life, theirs, yes && vampire ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (Life(game), Life(game, P1), In(game, bat), In(game, bear)));
        Round(game);
        var (held, other) = (Put(game, Creature("Fang", type: "Vampire"), P0, Zone.Hand), Put(game, Creature("Pup"), P0, Zone.Hand));
        Loyal(game, sorin, "-3");
        Assert.Equal(yes ? "Battlefield,Hand" : "Hand,Hand", Zones(game, held, other));
    }
}
