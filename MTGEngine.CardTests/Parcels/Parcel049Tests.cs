using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 049: abilities given to others in quotation marks, mana for certain spells only, and keywords and sizes had "as long as" something holds.</summary>
public sealed class Parcel049Tests : CardPlay
{
    const int FlashbackWay = -2, BestowWay = -14, RetraceWay = -17, BlitzWay = -22, MiracleWay = -24, DisturbWay = -25;

    /// <summary>Answers as its <see cref="Do"/> does; while <see cref="Seen"/> is a list, it notes there what it may target, and wants nothing.</summary>
    sealed class Seer(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public List<ObjectId> Seen;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (Seen is null) return rest.Decide(state, decision);
            if (decision is YesNo) return new DecisionResponse(Yes: false);
            if (decision is not ChooseTargets targets) return rest.Decide(state, decision);
            Seen.AddRange(targets.Candidates.Where(x => x.IsObject).Select(x => x.Object.Value));
            return DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min)));
        }
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Seer[]> _seers = [];

    static Game Start(Do first = null, Do second = null)
    {
        Seer[] seers = [new(first ?? new Do()), new(second ?? new Do())];
        var game = CardPlay.Start(seers[0], seers[1]);
        _agents.AddOrUpdate(game, [seers[0].Rest, seers[1].Rest]);
        _seers.Add(game, seers);
        return game;
    }

    /// <summary>The names of what this player may target with a Twiddle ("artifact, creature, or land") of this color, in the order they came; it does nothing.</summary>
    static string Aims(Game game, PlayerId by, Color color = Color.Blue, string spell = "Twiddle")
    {
        var card = Put(game, Named(spell) with { Colors = [color] }, by, Zone.Hand);
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by));
        if (game.LegalActions(by).OfType<CastSpell>().FirstOrDefault(x => x.Card == card) is not { } cast) return "";
        var seer = _seers.GetValue(game, _ => null)[by.Value];
        seer.Seen = [];
        game.Take(cast, by);
        seer.Seen.AddRange(game.State.Stack.SelectMany(x => x.Targets).Where(x => x.IsObject).Select(x => x.Object.Value));
        Settle(game);
        var seen = seer.Seen.Distinct().OrderBy(x => x.Value).Select(x => game.State.Object(x).Card.Name);
        seer.Seen = null;
        game.Emit(new PoolEmptied(by));
        return string.Join(",", seen);
    }

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Robot(string name, int power = 2, int toughness = 2, string type = "Robot") => Body(name, power, toughness, type, "{2}") with { Types = ["Artifact", "Creature"] };

    static CardDefinition Legend(string name, int power = 2, int toughness = 2) => Body(name, power, toughness) with { Supertypes = ["Legendary"] };

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone") => Put(game, Thing(name, "{2}", "Artifact"), owner ?? P0);

    static ObjectId Charm(Game game, PlayerId? owner = null, string name = "Charm", string cost = "{1}{W}") => Put(game, Thing(name, cost, "Enchantment"), owner ?? P0);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Grave(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    /// <summary>Untapped lands; <see cref="Rest"/> taps them.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? owner = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, owner))];

    static void Rest(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Tap(id);
        Settle(game);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static int Red(Game game) => game.P0().Pool.Of(Color.Red);

    static int Green(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Of(Color.Green);

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static void Gain(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Go(game, step);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    static void Strike(Game game)
    {
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
    }

    /// <summary>In a combat of its own, whether this blocks that: the attackers are left as they were.</summary>
    static bool Stops(Game game, ObjectId blocker, ObjectId attacker)
    {
        Assert.NotEqual("", Declare(game, attacker));
        var stopped = Blocks(game, (blocker, attacker)) != "";
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return stopped;
    }

    static bool For(Game game, ObjectId card, string mana, int? way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || x.Alternative == way));
    }

    /// <summary>Casts the card from where it is for this mana, of which <paramref name="left"/> stays.</summary>
    static ObjectId As(Game game, ObjectId card, string mana, int? way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || x.Alternative == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, int? way = null, PlayerId? by = null, bool settle = true, int left = 0) => As(game, Held(game, card, by), mana, way, by, settle, left);

    /// <summary>Player 1 casts this from the hand with exactly this mana; what it doesn't cost is there for a ward.</summary>
    static ObjectId Theirs(Game game, string spell, string mana)
    {
        var card = Held(game, spell, P1);
        Assert.True(For(game, card, mana, by: P1), "not offered");
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == card), P1);
        Settle(game);
        return card;
    }

    static bool Playable(Game game, ObjectId card)
    {
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    [Fact]
    public void Power_Fist_tramples_and_grows_by_what_came_through()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game, 5, 5), Mine(game, name: "Other"), Foe(game));
        var fist = Play(game, "Power Fist", "{1}{G}");
        Assert.False(Has(game, mine, "Trample"));
        Pay(game, fist, "{2}");
        Assert.True(Has(game, mine, "Trample"));
        Fight(game, [mine, other], (foe, mine));
        Assert.Equal(("20:15", "8/8 2/2"), (Lives(game), PTs(game, mine, other)));
        game.Emit(new Attached(fist, other));
        Assert.Equal((false, "8/8"), (Has(game, mine, "Trample"), PT(game, mine)));
    }

    [Fact]
    public void Light_of_Promise_grows_as_the_enchanted_creatures_controller_gains_life()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Light of Promise", "{2}{W}");
        Gain(game, 3);
        Assert.Equal("2/2", PT(game, foe));
        Gain(game, 3, P1);
        Assert.Equal("5/5 2/2", PTs(game, foe, mine));
        Gain(game, -2, P1);
        Gain(game, 1, P1);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Fact]
    public void Inevitable_End_makes_the_controller_of_the_enchanted_creature_sacrifice_one_each_upkeep()
    {
        var game = Start(new Do("Foe"), new Do("Spare|Foe"));
        var (mine, foe, spare) = (Mine(game), Foe(game), Foe(game, name: "Spare"));
        var end = Play(game, "Inevitable End", "{2}{B}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, foe, spare, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield", Zones(game, foe, mine));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, foe, end, mine));
    }

    [Theory]
    [InlineData(true, 3, 0)]
    [InlineData(false, 0, 3)]
    public void Mark_of_Sakiko_makes_green_mana_that_stays_until_the_turn_ends(bool mine, int made, int theirs)
    {
        var game = Start(new Do("Bearer"));
        var bearer = Put(game, Body("Bearer", 3, 3), mine ? P0 : P1);
        Play(game, "Mark of Sakiko", "{1}{G}");
        if (!mine) Turn(game, P1);
        Pool(game, "");
        Declare(game, bearer);
        Blocks(game);
        Go(game, Step.CombatDamage);
        Assert.Equal((made, theirs), (Green(game), Green(game, P1)));
        game.Emit(new ManaAdded(mine ? P0 : P1, Color.Red, 2));
        Go(game, Step.EndCombat);
        Go(game, Step.Main2);
        Assert.Equal((made, theirs, 3), (Green(game), Green(game, P1), game.P0().Pool.Total + game.P1().Pool.Total));
        Turn(game, mine ? P1 : P0, Step.Upkeep);
        Assert.Equal(0, game.P0().Pool.Total + game.P1().Pool.Total);
    }

    [Fact]
    public void Nettlevine_Blight_eats_its_way_through_the_permanents_of_whose_it_is()
    {
        var game = Start(new Do("Foe"), new Do("Plains|Spare"));
        var (foe, plains, stone, mine) = (Foe(game), Put(game, "Plains", P1), Stone(game, P1), Mine(game));
        var blight = Play(game, "Nettlevine Blight", "{4}{B}{B}");
        Assert.Equal(foe, On(game, blight));
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P1, Step.End);
        Assert.Equal(("Graveyard,Battlefield", plains, P0), (Zones(game, foe, blight), On(game, blight), Whose(game, blight)));
        Turn(game, P0, Step.End);
        Turn(game, P1, Step.End);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, plains, blight, stone, mine));
    }

    [Theory]
    [InlineData(5, "5/5")]
    [InlineData(1, "2/2")]
    public void Conformer_Shuriken_taps_a_defender_and_catches_up_with_it(int power, string pt)
    {
        var game = Start(new Do("Mine|Idle|Foe"));
        var (mine, idle, foe) = (Mine(game), Mine(game, 9, 9, "Idle"), Foe(game, power, 9));
        var shuriken = Play(game, "Conformer Shuriken", "{2}");
        Pay(game, shuriken, "{2}");
        Declare(game, mine);
        Assert.Equal((true, pt, false), (Tapped(game, foe), PT(game, mine), Tapped(game, idle)));
    }

    [Theory]
    [InlineData(true, 18, 2)]
    [InlineData(false, 20, 0)]
    public void Hive_Mind_Coprocessor_lets_each_artifact_creature_draw_for_a_life(bool yes, int life, int cards)
    {
        var game = Start(new Do(yes: yes));
        var (robot, mine) = (Put(game, Robot("Robot"), P0), Mine(game));
        var it = Play(game, "Hive Mind Coprocessor", "{4}{B}");
        Fight(game, [it, robot, mine]);
        Assert.Equal((life, 12, cards), (Life(game), Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(2, true, 21)]
    [InlineData(1, true, 20)]
    [InlineData(2, false, 20)]
    public void Farmstead_sells_a_life_each_upkeep(int plains, bool yes, int life)
    {
        var game = Start(new Do("Forest", yes: yes));
        Put(game, "Forest");
        Play(game, "Farmstead", "{W}{W}{W}");
        var lands = Lands(game, plains, "Plains");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, life > 20 ? 2 : 0), (Life(game), lands.Count(x => Tapped(game, x))));
    }

    [Fact]
    public void Invocation_of_Saint_Traft_calls_an_Angel_for_one_combat()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Invocation of Saint Traft", "{1}{W}{U}");
        Declare(game, mine);
        var angel = Assert.Single(Tokens(game));
        Assert.Equal(("4/4 White Creature Angel", true, true, true), (Looks(game, angel.Id), Has(game, angel.Id, "Flying"), angel.Tapped, angel.Attacking));
        Blocks(game);
        Go(game, Step.CombatDamage);
        Assert.Equal((14, 1), (Life(game, P1), Tokens(game).Count));
        Go(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
        Assert.Contains(game.Log.OfType<ZoneMoved>(), x => x.Object == angel.Id && x.To == Zone.Exile);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dorothea_is_sacrificed_after_the_combat_she_fought_in(bool attacks)
    {
        var game = Start();
        var foe = Foe(game, 3, 9);
        var it = Play(game, "Dorothea, Vengeful Victim // Dorothea's Retribution", "{W}{U}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
        if (attacks) Declare(game, it);
        else
        {
            Fight(game, []);
            Turn(game, P1);
            Declare(game, foe);
        }
        Blocks(game, (it, foe));
        Go(game, Step.CombatDamage);
        Assert.Equal((Zone.Battlefield, attacks ? 16 : 20, attacks ? 0 : 4), (In(game, it), Life(game, P1), Damage(game, foe)));
        Go(game, Step.EndCombat);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Contains(game.Log.OfType<Sacrificed>(), x => x.Object == it);
    }

    [Fact]
    public void Dorotheas_Retribution_calls_a_Spirit_for_one_combat_and_is_exiled_in_the_end()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var card = Grave(game, "Dorothea, Vengeful Victim // Dorothea's Retribution");
        foreach (var less in TooLittle("{1}{W}{U}")) Assert.False(For(game, card, less));
        As(game, card, "{1}{W}{U}", DisturbWay);
        Assert.Equal(mine, On(game, card));
        Declare(game, mine);
        var spirit = Assert.Single(Tokens(game));
        Assert.Equal(("4/4 White Creature Spirit", true, true, true), (Looks(game, spirit.Id), Has(game, spirit.Id, "Flying"), spirit.Tapped, spirit.Attacking));
        Blocks(game);
        Go(game, Step.CombatDamage);
        Assert.Equal(14, Life(game, P1));
        Go(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
        Assert.Contains(game.Log.OfType<Sacrificed>(), x => x.Object == spirit.Id);
        Dies(game, mine);
        Assert.Equal(Zone.Exile, In(game, card));
    }

    [Theory]
    [InlineData("", "Graveyard")]
    [InlineData("Indestructible", "Battlefield")]
    public void Shifting_Shadow_trades_the_creature_for_the_next_in_the_library(string keywords, string zone)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, keywords: keywords);
        var next = Top(game, Creature("Next"));
        Top(game, "Shock");
        var above = Top(game, "Island");
        var shadow = Play(game, "Shifting Shadow", "{2}{R}");
        Assert.True(Has(game, mine, "Haste"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, Zone.Battlefield, next, true, false), (In(game, mine).ToString(), In(game, next), On(game, shadow), Has(game, next, "Haste"), Has(game, mine, "Haste")));
        Assert.Equal((42, true), (Library(game), game.State.Player(P0).Library.TakeLast(2).Contains(above)));
    }

    [Fact]
    public void Shifting_Shadow_on_a_foe_digs_in_its_controllers_library()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var next = Top(game, Creature("Next"), P1);
        var shadow = Play(game, "Shifting Shadow", "{2}{R}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield", P1, next, P0), (Zones(game, foe, next), Whose(game, next), On(game, shadow), Whose(game, shadow)));
    }

    [Theory]
    [InlineData("{U}", 20)]
    [InlineData("", 18)]
    public void Unctus_makes_a_blue_artifact_of_a_creature_which_loots_as_it_taps(string mana, int life)
    {
        var game = Start(new Do("Mine|Forest"));
        var mine = Mine(game);
        var it = Play(game, "Unctus, Grand Metatect", "{1}{U}{U}");
        Rest(game, mine);
        Assert.Equal((40, "2/2"), (Library(game), PT(game, mine)));
        game.Emit(new Untapped(mine));
        OnlyAsASorcery(game, it, mana);
        Pool(game, mana);
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((life, "3/3 Blue Green Artifact Creature Bear", "2/4"), (Life(game), Looks(game, mine), PT(game, it)));
        Rest(game, mine);
        Assert.Equal((39, 0, 1), (Library(game), Hand(game), Buried(game)));
        Rest(game, it);
        Assert.Equal(39, Library(game));
        Turn(game, P1);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, mine));
    }

    [Fact]
    public void Capricious_Sliver_lets_Slivers_exile_a_card_to_play_this_turn()
    {
        var game = Start();
        var (sliver, mine) = (Mine(game, type: "Sliver"), Mine(game));
        var second = Top(game, "Mountain");
        var first = Top(game, "Divination");
        var it = Play(game, "Capricious Sliver", "{3}{R}");
        Fight(game, [it, sliver, mine]);
        Assert.Equal((13, "Exile,Exile", 40), (Life(game, P1), Zones(game, first, second), Library(game)));
        Combat(game, Step.Main2, []);
        Assert.False(Castable(game, first, "{1}{U}"));
        As(game, first, "{2}{U}");
        Assert.Equal(2, Hand(game));
        Assert.True(CanCast(game, second));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, second));
    }

    [Fact]
    public void Distracting_Geist_taps_a_defender_and_comes_back_as_a_Clever_Distraction()
    {
        var game = Start(new Do("Mine|Idle|Foe"));
        var (mine, idle, foe, other) = (Mine(game), Mine(game, name: "Idle"), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Distracting Geist // Clever Distraction", "{2}{W}");
        Declare(game, it);
        Assert.Equal((true, false, false), (Tapped(game, foe), Tapped(game, other), Tapped(game, idle)));
        Finish(game);
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P1);
        Turn(game, P0);
        game.Emit(new Untapped(foe));
        foreach (var less in TooLittle("{4}{W}")) Assert.False(For(game, it, less));
        As(game, it, "{4}{W}", DisturbWay);
        Assert.Equal((mine, false), (On(game, it), Tapped(game, foe)));
        Declare(game, mine);
        Assert.Equal((true, false, false), (Tapped(game, foe), Tapped(game, other), Tapped(game, idle)));
        Finish(game);
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    static void Finish(Game game)
    {
        Blocks(game);
        Strike(game);
    }

    [Theory]
    [InlineData(2, true, 0)]
    [InlineData(1, true, 1)]
    [InlineData(2, false, 2)]
    public void The_Tabernacle_at_Pendrell_Vale_destroys_whom_nobody_pays_for(int lands, bool yes, int lost)
    {
        var game = Start(new Do(yes: yes));
        ObjectId[] mine = [Mine(game), Mine(game)];
        var (foe, sturdy) = (Foe(game), Foe(game, keywords: "Indestructible"));
        PlayLand(game, "The Tabernacle at Pendrell Vale");
        Lands(game, lands);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lost, "Battlefield,Battlefield"), (mine.Count(x => In(game, x) == Zone.Graveyard), Zones(game, foe, sturdy)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((lost, "Graveyard,Battlefield"), (mine.Count(x => In(game, x) == Zone.Graveyard), Zones(game, foe, sturdy)));
    }

    [Theory]
    [InlineData(1, true, 0)]
    [InlineData(1, false, 1)]
    [InlineData(0, true, 1)]
    public void Custody_Battle_passes_a_creature_back_and_forth(int lands, bool yes, int holder)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game);
        Play(game, "Custody Battle", "{1}{R}");
        var land = Lands(game, lands);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(P0, Whose(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((new PlayerId(holder), holder == 0 ? 0 : lands), (Whose(game, mine), land.Count(x => In(game, x) == Zone.Battlefield)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(P0, Whose(game, mine));
    }

    [Theory]
    [InlineData(1, true, "Battlefield")]
    [InlineData(1, false, "Graveyard")]
    [InlineData(0, true, "Graveyard")]
    public void Coral_Net_catches_green_and_white_and_costs_a_card_each_upkeep(int cards, bool yes, string zone)
    {
        var game = Start(new Do("Red|Foe"), new Do(yes: yes));
        var red = Foe(game, name: "Red", cost: "{1}{R}");
        var net = Held(game, "Coral Net");
        Assert.False(For(game, net, "{U}"));
        var foe = Foe(game, cost: "{W}");
        As(game, net, "{U}");
        Assert.Equal(foe, On(game, net));
        for (var i = 0; i < cards; i++) Held(game, "Shock", P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, cards), (In(game, foe), Hand(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((zone, zone == "Battlefield" ? 0 : cards, Zone.Battlefield), (In(game, foe).ToString(), Hand(game, P1), In(game, red)));
    }

    [Theory]
    [InlineData(true, 18, "Battlefield,Battlefield")]
    [InlineData(false, 20, "Graveyard,Graveyard")]
    public void Vile_Consumption_costs_each_creatures_controller_a_life_or_the_creature(bool yes, int life, string zones)
    {
        var game = Start(new Do(yes: yes), new Do(yes: !yes));
        var (one, two, foe) = (Mine(game), Mine(game, keywords: "Indestructible"), Foe(game));
        Play(game, "Vile Consumption", "{1}{U}{B}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zones, life, 20, Zone.Battlefield), (Zones(game, one, two), Life(game), Life(game, P1), In(game, foe)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(yes ? (20, Zone.Graveyard) : (19, Zone.Battlefield), (Life(game, P1), In(game, foe)));
    }

    [Theory]
    [InlineData("Aura Flux", 2, true, 1)]
    [InlineData("Aura Flux", 3, false, 2)]
    [InlineData("Energy Flux", 2, true, 1)]
    [InlineData("Energy Flux", 4, true, 0)]
    public void Aura_Flux_and_Energy_Flux_cost_two_for_each_enchantment_or_artifact(string flux, int lands, bool yes, int lost)
    {
        var game = Start(new Do(yes: yes), new Do(yes: false));
        var aura = flux == "Aura Flux";
        var (stones, charms) = (new[] { Stone(game), Stone(game) }, new[] { Charm(game), Charm(game) });
        var theirs = aura ? Charm(game, P1) : Stone(game, P1);
        var it = Play(game, flux, "{2}{U}");
        Lands(game, lands);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lost, 0), ((aura ? charms : stones).Count(x => In(game, x) == Zone.Graveyard), (aura ? stones : charms).Count(x => In(game, x) == Zone.Graveyard)));
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, theirs));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, theirs));
    }

    [Fact]
    public void Sages_Nouliths_come_with_a_Hero_whose_attack_untaps_an_attacker()
    {
        var game = Start(new Do("Mine|Idle"));
        var (mine, idle) = (Mine(game), Mine(game, name: "Idle"));
        Rest(game, idle);
        var staff = Play(game, "Sage's Nouliths", "{1}{U}");
        var hero = Assert.Single(Tokens(game)).Id;
        Assert.Equal((hero, "2/1 Colorless Creature Cleric Hero"), (On(game, staff), Looks(game, hero)));
        Declare(game, hero, mine);
        Assert.Equal((true, false, true), (Tapped(game, hero), Tapped(game, mine), Tapped(game, idle)));
        Finish(game);
        Go(game, Step.Main2);
        Pay(game, staff, "{3}");
        Assert.Equal(("1/1 Colorless Creature Hero", "3/2 Green Creature Bear Cleric"), (Looks(game, hero), Looks(game, mine)));
    }

    [Fact]
    public void Brotherhood_Headquarters_pays_for_Assassins_and_freerunning()
    {
        var game = Start(new Do("Mine"));
        Mine(game);
        var hq = PlayLand(game, "Brotherhood Headquarters");
        var stone = Held(game, Thing("Stone", "{1}", "Artifact"));
        var bear = Held(game, Creature("Bear", cost: "{G}"));
        var slayer = Held(game, Creature("Slayer", type: "Assassin", cost: "{G}"));
        Assert.Equal((true, false, true), (Playable(game, stone), Playable(game, bear), Playable(game, slayer)));
        var raid = Held(game, "Eagle Vision");
        Assert.Equal((true, false), (For(game, raid, "{4}"), For(game, Held(game, "Tidings"), "{4}")));
        var psychopath = Put(game, "Unliving Psychopath");
        var idol = Put(game, "Moonglove Changeling");
        var aven = Put(game, "Arctic Aven");
        Assert.Equal((true, true, false), (Offered(game, psychopath), Offered(game, idol), Offered(game, aven)));
        As(game, slayer, "");
        Assert.True(Tapped(game, hq));
    }

    [Fact]
    public void Volshe_Tideturner_pays_for_instants_sorceries_and_kicked_spells()
    {
        var game = Start();
        var it = Play(game, "Volshe Tideturner", "{1}{U}");
        var (opt, visions, bear) = (Held(game, "Opt"), Held(game, "Serum Visions"), Held(game, Creature("Bear", cost: "{U}")));
        Assert.Equal((true, true, false), (Playable(game, opt), Playable(game, visions), Playable(game, bear)));
        As(game, opt, "");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        var drake = Held(game, "Academy Drake");
        Lands(game, 2, "Island");
        Assert.False(Playable(game, drake));
        Lands(game, 4, "Island");
        As(game, drake, "");
        Assert.Equal((2, true), (Counters(game, drake), Tapped(game, it)));
    }

    [Fact]
    public void Base_Camp_pays_for_the_party()
    {
        var game = Start(new Do("Mine"));
        Mine(game);
        var camp = PlayLand(game, "Base Camp");
        Assert.True(Tapped(game, camp));
        game.Emit(new Untapped(camp));
        foreach (var type in new[] { "Cleric", "Rogue", "Warrior", "Wizard", "Bear" })
            Assert.Equal(type != "Bear", Playable(game, Held(game, Creature(type, type: type, cost: "{G}"))));
        Assert.True(Playable(game, Held(game, Thing("Stone", "{1}", "Artifact"))));
        var (acolyte, psychopath) = (Put(game, "Crimson Acolyte"), Put(game, "Unliving Psychopath"));
        Assert.Equal((true, false), (Offered(game, acolyte), Offered(game, psychopath)));
        Assert.False(Offered(game, Held(game, "Windcaller Aven")));
    }

    [Fact]
    public void Altar_of_the_Lost_pays_for_flashback_from_a_graveyard()
    {
        var game = Start();
        var altar = Play(game, "Altar of the Lost", "{3}");
        Assert.True(Tapped(game, altar));
        game.Emit(new Untapped(altar));
        var (held, buried) = (Held(game, "Faithless Looting"), Grave(game, "Faithless Looting"));
        Assert.Equal((false, false), (Playable(game, held), Playable(game, buried)));
        Lands(game, 1);
        Assert.Equal((false, true), (Playable(game, held), Playable(game, buried)));
        var before = Library(game);
        As(game, buried, "");
        Assert.Equal((Zone.Exile, true, before - 2), (In(game, buried), Tapped(game, altar), Library(game)));
    }

    [Fact]
    public void Vhal_pays_for_anything_but_spells_from_the_hand()
    {
        var game = Start(new Do("Vhal, Candlekeep Researcher"));
        var it = Play(game, "Vhal, Candlekeep Researcher", "{3}{U}");
        Assert.True(Has(game, it, "Vigilance"));
        var (stone, twice) = (Held(game, Thing("Stone", "{1}", "Artifact")), Grave(game, "Think Twice"));
        Assert.False(Playable(game, twice));
        var island = Put(game, "Island");
        Rest(game, island);
        Assert.False(Playable(game, stone));
        game.Emit(new Untapped(island));
        Assert.True(Playable(game, twice));
        var sword = Put(game, "Sword of the Paruns");
        Rest(game, island);
        Assert.True(Offered(game, sword, "", "tap or untap"));
        Count(game, it, "-1/-1", 1);
        Assert.False(Offered(game, sword, "", "tap or untap"));
        game.Emit(new Untapped(island));
        As(game, twice, "");
        Assert.Equal((true, true, 2), (Tapped(game, it), Tapped(game, island), Hand(game)));
    }

    [Fact]
    public void Interdimensional_Web_Watch_exiles_two_cards_and_pays_for_them()
    {
        var game = Start();
        var second = Top(game, Creature("Second", cost: "{W}{B}"));
        var first = Top(game, Creature("First", cost: "{G}{G}"));
        var it = Play(game, "Interdimensional Web Watch", "{4}");
        Assert.Equal(("Exile,Exile", 40), (Zones(game, first, second), Library(game)));
        var held = Held(game, Creature("Held", cost: "{G}{G}"));
        Assert.Equal((true, true, false), (Playable(game, first), Playable(game, second), Playable(game, held)));
        As(game, second, "");
        Assert.Equal((Zone.Battlefield, true), (In(game, second), Tapped(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, first, "{G}{G}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, first, "{G}{G}"));
    }

    [Fact]
    public void Troyan_pays_for_great_spells_and_those_with_X()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Troyan, Gutsy Explorer", "{1}{G}{U}");
        var (small, x) = (Held(game, Creature("Small", cost: "{G}{U}")), Held(game, "Hurricane"));
        Assert.Equal((false, true), (Playable(game, small), Playable(game, x)));
        Lands(game, 3, "Mountain");
        var (four, five) = (Held(game, Creature("Four", cost: "{2}{G}{U}")), Held(game, Creature("Five", cost: "{3}{G}{U}")));
        Assert.Equal((false, true), (Playable(game, four), Playable(game, five)));
        As(game, five, "");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        var junk = Held(game, "Shock");
        var held = Hand(game);
        Pay(game, it, "{U}{T}");
        Assert.Equal((held, 1, 39), (Hand(game), Buried(game), Library(game)));
        Assert.Equal(Zone.Hand, In(game, junk));
    }

    [Fact]
    public void Thieving_Varmint_pays_for_what_isnt_its_controllers()
    {
        var game = Start();
        var it = Play(game, "Thieving Varmint", "{1}{B}");
        Assert.Equal("Deathtouch,Lifelink", All(game, it, "Deathtouch", "Lifelink"));
        var specter = Put(game, "Nightveil Specter");
        var stolen = Top(game, Creature("Stolen", cost: "{G}{G}"), P1);
        var own = Held(game, Creature("Own", cost: "{G}{G}"));
        Fight(game, [specter]);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Exile, true, false), (In(game, stolen), Playable(game, stolen), Playable(game, own)));
        As(game, stolen, "");
        Assert.Equal((Zone.Battlefield, P0, true, "19:18"), (In(game, stolen), Whose(game, stolen), Tapped(game, it), Lives(game)));
    }

    [Fact]
    public void Mmmenon_casts_artifacts_from_the_library_with_the_mana_of_artifacts()
    {
        var game = Start();
        var (one, two, held) = (Stone(game), Stone(game, name: "Other"), Held(game, Thing("Held", "{2}", "Artifact")));
        var it = Play(game, "Mm'menon, the Right Hand", "{3}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        var bear = Top(game, Creature("Below", cost: "{U}"));
        Settle(game);
        Assert.Equal("P0", Seen(game, bear));
        Assert.False(Playable(game, bear));
        var gem = Top(game, Thing("Gem", "{U}{U}", "Artifact"));
        Assert.Equal((true, false), (Playable(game, gem), Playable(game, held)));
        As(game, gem, "");
        Assert.Equal((Zone.Battlefield, true, true), (In(game, gem), Tapped(game, one), Tapped(game, two)));
    }

    [Fact]
    public void Vision_casts_one_spell_free_in_each_of_your_turns()
    {
        var game = Start();
        var it = Play(game, "Vision, Spectral Synthezoid", "{6}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        var (bear, robot, divination, tidings) = (Held(game, Bear), Held(game, Creature("Robot", type: "Robot")), Held(game, "Divination"), Held(game, "Tidings"));
        Assert.Equal((false, true, true, true), (Playable(game, bear), Playable(game, robot), Playable(game, divination), Playable(game, tidings)));
        Assert.False(Playable(game, Grave(game, "Divination")));
        As(game, tidings, "");
        Assert.Equal((false, false), (Playable(game, robot), Playable(game, divination)));
        var opt = Held(game, "Opt");
        Turn(game, P1);
        Assert.False(Playable(game, opt));
        Turn(game, P0);
        As(game, robot, "");
        Assert.Equal((Zone.Battlefield, false), (In(game, robot), Playable(game, divination)));
    }

    [Fact]
    public void Exploration_Broodship_grants_a_land_at_three_and_a_reborn_permanent_at_eight()
    {
        var game = Start(new Do("Crew|Forest"));
        Mine(game, 3, 3, "Crew");
        var it = Play(game, "Exploration Broodship", "{G}");
        PlayLand(game, "Forest");
        Assert.False(CanCast(game, Held(game, "Island")));
        Pay(game, it, text: "station");
        Assert.Equal((3, false), (Counters(game, it, "charge"), Now(game, it).IsCreature));
        PlayLand(game, "Forest");
        Assert.False(CanCast(game, Held(game, "Island")));
        var (bear, stone, sorcery) = (Grave(game, Bear), Grave(game, Thing("Stone", "{1}", "Artifact")), Grave(game, "Divination"));
        Assert.False(CanCast(game, bear));
        Rest(game, [.. game.State.Battlefield.Where(x => x.Card.IsLand).Select(x => x.Id)]);
        Count(game, it, "charge", 5);
        Assert.Equal(("4/4 Green Artifact Creature Spacecraft", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.False(CanCast(game, sorcery));
        Assert.False(For(game, bear, ""));
        As(game, bear, "{1}{G}");
        Assert.Equal((Zone.Battlefield, 1), (In(game, bear), On(game, "Forest")));
        Assert.False(CanCast(game, stone));
        Turn(game, P1);
        Assert.False(CanCast(game, stone));
        Turn(game, P0);
        As(game, stone, "{1}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, stone), On(game, "Forest")));
    }

    [Fact]
    public void Talruum_Piper_must_be_blocked_by_all_that_fly()
    {
        var game = Start();
        var (mine, bird, other, walker) = (Mine(game), Foe(game, name: "Bird", keywords: "Flying"), Foe(game, name: "Tired", keywords: "Flying"), Foe(game));
        var it = Play(game, "Talruum Piper", "{4}{R}");
        Rest(game, other);
        Declare(game, it, mine);
        Assert.Equal("Bird", Blocks(game));
        Assert.Equal((it, false), (game.State.Object(bird).Blocking, game.State.Object(walker).Blocking is not null));
    }

    [Theory]
    [InlineData(false, "Noble Quarry", "1/1 2/2")]
    [InlineData(true, "Mine", "2/2 3/3")]
    public void Noble_Quarry_or_whom_it_enchants_must_be_blocked_by_all(bool bestowed, string quarry, string pts)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var (foe, second) = (Foe(game), Foe(game));
        var it = bestowed ? As(game, "Noble Quarry", "{5}{G}", BestowWay) : Play(game, "Noble Quarry", "{2}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((bestowed ? "" : "1/1 Green Creature Enchantment Unicorn", pts[4..]), (bestowed ? "" : Looks(game, it), PT(game, mine)));
        var chased = quarry == "Mine" ? mine : it;
        Declare(game, chased, other);
        Assert.Equal("Foe,Foe", Blocks(game));
        Assert.Equal((chased, chased), (game.State.Object(foe).Blocking, game.State.Object(second).Blocking));
    }

    [Fact]
    public void Fortune_Tellers_Talent_plays_from_the_library_after_a_spell_and_for_less_in_the_end()
    {
        var game = Start();
        var it = Play(game, "Fortune Teller's Talent", "{U}");
        Turn(game, P1);
        Turn(game, P0);
        var card = Top(game, Creature("Card", cost: "{3}{G}"));
        Settle(game);
        Assert.Equal("P0", Seen(game, card));
        As(game, "Shock", "{R}");
        Assert.False(CanCast(game, card));
        Assert.False(Offered(game, it, "{2}{U}"));
        Pay(game, it, "{3}{U}");
        Assert.True(CanCast(game, card));
        Assert.False(For(game, card, "{2}{G}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, card));
        As(game, "Shock", "{R}");
        Pay(game, it, "{2}{U}");
        var held = Held(game, Creature("Held", cost: "{3}{G}"));
        Assert.Equal((true, false, false), (For(game, card, "{1}{G}"), For(game, card, "{G}"), For(game, held, "{2}{G}")));
        As(game, card, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, card));
        Assert.True(CanCast(game, game.State.Player(P0).Library[0]));
    }

    [Theory]
    [InlineData("{U}{B}{R}{G}", null, 20)]
    [InlineData("{U}{B}{R}", null, 15)]
    [InlineData("{U}{B}{R}", "{G}", 15)]
    public void Spirit_of_Resistance_shields_who_has_every_color(string mine, string theirs, int life)
    {
        var game = Start();
        Mine(game, cost: mine);
        var foe = Foe(game, 3, 3, cost: theirs ?? "{1}{W}");
        Play(game, "Spirit of Resistance", "{2}{W}");
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 2, combat: false);
        Hit(game, foe, P1, 1);
        Assert.Equal($"{life}:19", Lives(game));
    }

    [Theory]
    [InlineData(1, "Graveyard", "Hand", 0)]
    [InlineData(0, "Graveyard", "Battlefield", 0)]
    public void Maha_leaves_foes_a_toughness_of_one(int cards, string spell, string zone, int left)
    {
        var game = Start(second: new Do("Maha, Its Feathers Night"));
        var (mine, foe, big) = (Mine(game), Foe(game, 3, 5), Foe(game, 5, 5));
        Count(game, big, "+1/+1", 1);
        var it = Play(game, "Maha, Its Feathers Night", "{3}{B}{B}");
        Assert.Equal(("6/5", "Flying,Trample", "2/2 3/1 6/2"), (PT(game, it), All(game, it, "Flying", "Trample"), PTs(game, mine, foe, big)));
        for (var i = 0; i < cards; i++) Held(game, "Forest", P1);
        var unsummon = Theirs(game, "Unsummon", "{U}");
        Assert.Equal((spell, zone, left), (In(game, unsummon).ToString(), In(game, it).ToString(), Hand(game, P1)));
        if (cards > 0) Assert.Equal("3/5", PT(game, foe));
    }

    [Fact]
    public void Godhead_of_Awe_humbles_every_other_creature()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game, 5, 5, keywords: "Trample"), Foe(game, 0, 7));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Godhead of Awe", "{W/U}{W/U}{W/U}{W/U}{W/U}".Replace("W/U", "U"));
        Assert.Equal(("4/4", true, "2/2 1/1", true), (PT(game, it), Has(game, it, "Flying"), PTs(game, mine, foe), Has(game, mine, "Trample")));
        As(game, "Giant Growth", "{G}");
        Assert.Equal("4/4", PT(game, foe));
        Dies(game, it);
        Assert.Equal("6/6 3/10", PTs(game, mine, foe));
    }

    [Fact]
    public void Harmonious_Archon_makes_every_other_three_three()
    {
        var game = Start();
        var (mine, foe, kin) = (Mine(game, 1, 1), Foe(game, 6, 6), Foe(game, 6, 6, type: "Archon"));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Harmonious Archon", "{4}{W}{W}");
        Assert.Equal(("4/5", true, "4/4 3/3 6/6"), (PT(game, it), Has(game, it, "Flying"), PTs(game, mine, foe, kin)));
        Assert.Equal("3/3 White Creature Human, 3/3 White Creature Human", Made(game));
        Dies(game, it);
        Assert.Equal("1/1 White Creature Human, 1/1 White Creature Human", Made(game));
    }

    [Fact]
    public void Doc_Ock_grows_over_a_full_graveyard_and_hides_behind_another_Villain()
    {
        var game = Start();
        var foe = Foe(game, type: "Villain");
        var it = Play(game, "Doc Ock, Sinister Scientist", "{4}{U}");
        for (var i = 0; i < 7; i++) Grave(game, "Forest");
        Assert.Equal(("4/5", "Foe,Doc Ock, Sinister Scientist"), (PT(game, it), Aims(game, P1)));
        var eighth = Grave(game, "Forest");
        Count(game, it, "+1/+1", 1);
        Assert.Equal("9/9", PT(game, it));
        game.MoveToZone(eighth, Zone.Exile);
        Assert.Equal("5/6", PT(game, it));
        var other = Mine(game, type: "Villain");
        Assert.Equal(("Foe,Mine", "Foe,Doc Ock, Sinister Scientist,Mine"), (Aims(game, P1), Aims(game, P0)));
        Dies(game, other);
        Assert.False(Has(game, it, "Hexproof"));
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("counter", "4/4", "3/3", "")]
    [InlineData("Servo", "3/3", "2/2", "1/1 Colorless Artifact Creature Servo, 1/1 Colorless Artifact Creature Servo")]
    public void Cayth_fabricates_with_every_creature_that_enters(string says, string itself, string bear, string made)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Cayth, Famed Mechanist", "{1}{U}{R}{W}");
        var mine = Cast(game, Bear);
        Assert.Equal((itself, bear, made), (PT(game, it), PT(game, mine), Made(game)));
        var foe = Foe(game);
        Settle(game);
        Assert.Equal(("2/2", 0), (PT(game, foe), Tokens(game, P1).Count));
        var tokens = Tokens(game).Count;
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal(tokens + 2, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal("1/1", PT(game, x.Id)));
    }

    [Fact]
    public void Cayth_gives_a_second_fabricate_to_one_who_has_it()
    {
        var game = Start(new Do(says: "counter"));
        Enter(game, "Cayth, Famed Mechanist");
        var thopterist = Cast(game, "Weaponcraft Enthusiast");
        Assert.Equal(3, Counters(game, thopterist));
    }

    [Theory]
    [InlineData("populate", 3, 1)]
    [InlineData("proliferate", 2, 2)]
    public void Cayth_populates_or_proliferates(string says, int tokens, int counters)
    {
        var game = Start(new Do("Soldier|Mine", says: says));
        var it = Put(game, "Cayth, Famed Mechanist");
        var mine = Mine(game);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        As(game, "Raise the Alarm", "{1}{W}");
        var before = Tokens(game).Count - 2;
        var had = Counters(game, mine);
        Pay(game, it, "{2}{T}");
        Assert.Equal((tokens + before, counters - 1 + had), (Tokens(game).Count, Counters(game, mine)));
    }

    [Theory]
    [InlineData(2, false, true, 16)]
    [InlineData(1, false, true, 18)]
    [InlineData(2, true, true, 16)]
    [InlineData(2, false, false, 18)]
    public void Anhelo_paints_a_copy_of_the_first_spell_for_a_sacrifice(int power, bool second, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Anhelo, the Painter", "{U}{B}{R}");
        Assert.True(Has(game, it, "Deathtouch"));
        if (second) As(game, "Shock", "{R}");
        var mine = Mine(game, power);
        As(game, "Shock", "{R}");
        Assert.Equal((life, power == 2 && !second && yes ? Zone.Graveyard : Zone.Battlefield), (Life(game, P1), In(game, mine)));
        if (!second) return;
        Turn(game, P1);
        As(game, "Shock", "{R}");
        Assert.Equal((12, Zone.Graveyard), (Life(game, P1), In(game, mine)));
    }

    [Theory]
    [InlineData(true, 2, "3/2")]
    [InlineData(false, 0, "1/2")]
    public void Fire_Nation_Cadets_bend_fire_after_a_lesson(bool lesson, int fire, string pt)
    {
        var game = Start();
        Grave(game, Thing("Lesson", "{1}", "Sorcery") with { Subtypes = [lesson ? "Lesson" : "Arcane"] });
        var it = Play(game, "Fire Nation Cadets", "{R}");
        Pool(game, "");
        Declare(game, it);
        Assert.Equal(fire, Red(game));
        Blocks(game);
        Assert.Equal(fire, Red(game));
        Assert.False(Offered(game, it, "{1}"));
        for (var i = 0; i < fire; i++) Pay(game, it, "{2}");
        Assert.Equal(pt, PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    [Fact]
    public void Fire_Nation_Cadets_lose_the_fire_after_combat()
    {
        var game = Start();
        Grave(game, Thing("Lesson", "{1}", "Sorcery") with { Subtypes = ["Lesson"] });
        var it = Put(game, "Fire Nation Cadets");
        Pool(game, "");
        Declare(game, it);
        Blocks(game);
        Go(game, Step.CombatDamage);
        Assert.Equal(2, Red(game));
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        Assert.Equal(0, Red(game));
    }

    [Fact]
    public void Thorin_Oakenshield_wards_artifacts_and_creatures_once_there_is_a_story()
    {
        var game = Start(second: new Do("Stone|Mine|Charm"));
        var (stone, mine, charm) = (Stone(game), Mine(game), Charm(game));
        var it = Play(game, "Thorin Oakenshield", "{R}{W}");
        Assert.True(Has(game, it, "Trample"));
        Assert.False(Has(game, mine, "Ward"));
        var third = Stone(game, name: "Other");
        Settle(game);
        Dies(game, third);
        Assert.Equal((true, true, true, false), (Has(game, mine, "Ward"), Has(game, stone, "Ward"), Has(game, it, "Ward"), Has(game, charm, "Ward")));
        Theirs(game, "Disenchant", "{1}{W}");
        Assert.Equal(Zone.Battlefield, In(game, stone));
        Theirs(game, "Disenchant", "{2}{W}");
        Assert.Equal(Zone.Graveyard, In(game, stone));
        Theirs(game, "Unsummon", "{U}");
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Theirs(game, "Disenchant", "{1}{W}");
        Assert.Equal(Zone.Graveyard, In(game, charm));
    }

    [Theory]
    [InlineData("{U}", "Battlefield")]
    [InlineData("{1}{U}", "Hand")]
    public void Chaplain_of_Alms_is_warded(string mana, string zone)
    {
        var game = Start(second: new Do("Chaplain of Alms"));
        var it = Play(game, "Chaplain of Alms // Chapel Shieldgeist", "{W}");
        Assert.True(Has(game, it, "FirstStrike"));
        Theirs(game, "Unsummon", mana);
        Assert.Equal(zone, In(game, it).ToString());
    }

    [Theory]
    [InlineData("{U}", "Battlefield")]
    [InlineData("{1}{U}", "Hand")]
    public void Chapel_Shieldgeist_wards_each_creature_of_its_controller(string mana, string zone)
    {
        var game = Start(second: new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Grave(game, "Chaplain of Alms // Chapel Shieldgeist");
        foreach (var less in TooLittle("{3}{W}")) Assert.False(For(game, it, less));
        As(game, it, "{3}{W}", DisturbWay);
        Assert.Equal(("2/1 White Creature Cleric Spirit", "Flying,FirstStrike,Ward", false), (Looks(game, it), All(game, it, "Flying", "FirstStrike", "Ward"), Has(game, foe, "Ward")));
        Theirs(game, "Unsummon", mana);
        Assert.Equal(zone, In(game, mine).ToString());
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Enduring_Sliver_teaches_Slivers_to_outlast()
    {
        var game = Start();
        var (sliver, mine, foe) = (Mine(game, type: "Sliver"), Mine(game), Foe(game, type: "Sliver"));
        var it = Play(game, "Enduring Sliver", "{1}{W}");
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}{T}");
        Assert.Equal((false, false, 1), (Offered(game, mine, "{2}"), Offered(game, foe, "{2}", by: P1), Abilities(game, sliver).Count));
        Pay(game, sliver, "{2}{T}");
        Assert.Equal((1, 1), (Counters(game, it), Counters(game, sliver)));
        Dies(game, it);
        game.Emit(new Untapped(sliver));
        Assert.False(Offered(game, sliver, "{2}"));
    }

    [Theory]
    [InlineData("{1}{U}", "Battlefield")]
    [InlineData("{2}{U}", "Hand")]
    public void Gold_Forged_Thopteryx_wards_legendary_permanents(string mana, string zone)
    {
        var game = Start(second: new Do("Hero"));
        var (hero, mine, foe) = (Put(game, Legend("Hero"), P0), Mine(game), Put(game, Legend("Foe"), P1));
        var relic = Put(game, Thing("Relic", "{2}", "Artifact") with { Supertypes = ["Legendary"] }, P0);
        var it = Play(game, "Gold-Forged Thopteryx", "{W}{U}");
        Assert.Equal("Flying,Lifelink", All(game, it, "Flying", "Lifelink", "Ward"));
        Assert.Equal((true, true, false, false), (Has(game, hero, "Ward"), Has(game, relic, "Ward"), Has(game, mine, "Ward"), Has(game, foe, "Ward")));
        Theirs(game, "Unsummon", mana);
        Assert.Equal(zone, In(game, hero).ToString());
    }

    [Fact]
    public void Molecule_Man_works_a_miracle_with_the_first_card_drawn()
    {
        var game = Start();
        Play(game, "Molecule Man", "{6}");
        Pool(game, "");
        var second = Top(game, "Serra Angel");
        var first = Top(game, "Tidings");
        Turn(game, P1, Step.Upkeep);
        var before = Library(game);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Hand, before - 5), (In(game, first), In(game, second), Library(game)));
        Turn(game, P0);
        Top(game, "Serra Angel");
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(1, On(game, "Serra Angel"));
        Turn(game, P1);
        var land = Top(game, "Mountain");
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, land));
    }

    [Fact]
    public void Henzie_blitzes_with_creatures_of_four_and_more()
    {
        var game = Start();
        Play(game, """Henzie "Toolbox" Torre""", "{B}{R}{G}");
        var (three, four) = (Held(game, Creature("Three", cost: "{2}{G}")), Held(game, Creature("Four", cost: "{3}{G}")));
        Assert.False(For(game, three, "{2}{G}", BlitzWay));
        foreach (var less in TooLittle("{3}{G}")) Assert.False(For(game, four, less, BlitzWay));
        As(game, four, "{3}{G}", BlitzWay);
        Assert.True(Has(game, four, "Haste"));
        Go(game, Step.End);
        Assert.Equal((Zone.Graveyard, 39), (In(game, four), Library(game)));
        Turn(game, P1);
        Turn(game, P0);
        var plain = As(game, Held(game, Creature("Plain", cost: "{3}{G}")), "{3}{G}", -1);
        Assert.False(Has(game, plain, "Haste"));
        Go(game, Step.End);
        Assert.Equal((Zone.Battlefield, 39), (In(game, plain), Library(game)));
    }

    [Fact]
    public void Akromas_Memorial_arms_your_creatures()
    {
        var game = Start();
        var foe = Foe(game);
        Stone(game);
        Play(game, "Akroma's Memorial", "{7}");
        var mine = Cast(game, Creature("Mine", 2, 2));
        const string all = "Flying,FirstStrike,Vigilance,Trample,Haste";
        Assert.Equal((all, ""), (All(game, mine, all.Split(',')), All(game, foe, all.Split(','))));
        Assert.Equal(("Mine", false), (Declare(game, mine), Tapped(game, mine)));
        Finish(game);
        foreach (var color in new[] { Color.Black, Color.Red })
            Assert.Equal(("Foe,Stone,Akroma's Memorial", "Foe,Stone,Akroma's Memorial"), (Aims(game, P1, color), Aims(game, P0, color)));
        Assert.Equal("Foe,Stone,Akroma's Memorial,Mine", Aims(game, P1, Color.White));
    }

    [Fact]
    public void Sheltering_Prayers_shroud_the_basic_lands_of_who_has_three_or_fewer()
    {
        var game = Start();
        foreach (var land in new[] { "Forest", "Island", "Desert" }) Put(game, land);
        var plains = Lands(game, 4, "Plains", P1);
        Play(game, "Sheltering Prayers", "{W}");
        Assert.Equal(("Desert,Plains,Plains,Plains,Plains", "Desert,Plains,Plains,Plains,Plains"), (Aims(game, P1), Aims(game, P0)));
        Dies(game, plains[0]);
        Put(game, "Mountain");
        Assert.Equal("Forest,Island,Desert,Mountain", Aims(game, P1));
    }

    [Fact]
    public void Dawnglade_Regent_crowns_you_and_hides_your_permanents_while_you_reign()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Rest(game, Put(game, "Forest"));
        var it = Play(game, "Dawnglade Regent", "{5}{G}{G}");
        Assert.Equal((P0, "8/8", "Foe", "Mine,Foe,Forest,Dawnglade Regent"), (game.State.Monarch, PT(game, it), Aims(game, P1), Aims(game, P0)));
        game.Emit(new BecameMonarch(P1));
        Assert.Equal("Mine,Foe,Forest,Dawnglade Regent", Aims(game, P1));
    }

    [Fact]
    public void Gate_Hound_enchanted_keeps_your_creatures_vigilant()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Gate Hound", "{2}{W}");
        Wear(game, "Bonesplitter", it);
        Assert.False(Has(game, mine, "Vigilance"));
        var aura = Wear(game, "Holy Strength", it, P1);
        Assert.Equal((true, true, false), (Has(game, mine, "Vigilance"), Has(game, it, "Vigilance"), Has(game, foe, "Vigilance")));
        Assert.Equal(("Mine", false), (Declare(game, mine), Tapped(game, mine)));
        Finish(game);
        Dies(game, aura);
        Assert.False(Has(game, mine, "Vigilance"));
    }

    [Fact]
    public void Ekthi_gives_each_of_your_Equipment_a_living_weapon()
    {
        var game = Start();
        var (kin, bear, foe) = (Mine(game, type: "Phyrexian"), Mine(game), Foe(game, type: "Phyrexian"));
        var it = Play(game, "Ekthi, Contaminator Priest", "{3}{W}");
        Assert.Equal("3/3 3/3 2/2 2/2", PTs(game, it, kin, bear, foe));
        var axe = Play(game, "Bonesplitter", "{1}");
        Assert.Equal(("3/1 Black Creature Germ Phyrexian", Tokens(game).Single().Id), (Made(game), On(game, axe)));
        Enter(game, "Bonesplitter", P1);
        Assert.Empty(Tokens(game, P1));
        Stone(game);
        Settle(game);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Eirdu_lends_convoke_and_turns_into_Isilu_for_black()
    {
        var game = Start();
        var (mine, red) = (Mine(game), Mine(game, name: "Red", cost: "{R}"));
        var it = Play(game, "Eirdu, Carrier of Dawn // Isilu, Carrier of Twilight", "{3}{W}{W}");
        Assert.Equal("Flying,Lifelink", All(game, it, "Flying", "Lifelink"));
        var charm = Held(game, Thing("Charm", "{1}{G}", "Enchantment"));
        var spell = Held(game, Creature("Spell", cost: "{2}{G}"));
        Assert.Equal((false, true), (Playable(game, charm), Playable(game, spell)));
        As(game, spell, "");
        Assert.Equal((true, true, true, Zone.Battlefield), (Tapped(game, mine), Tapped(game, red), Tapped(game, it), In(game, spell)));
        Turn(game, P1, Step.Main1);
        Turn(game, P0, Step.Main1);
        Assert.Equal("5/5 White Creature Elemental God", Looks(game, it));
        Put(game, "Swamp");
        Turn(game, P1, Step.Main1);
        Assert.Equal("5/5 White Creature Elemental God", Looks(game, it));
        Turn(game, P0, Step.Main1);
        Assert.Equal("5/5 Black Creature Elemental God", Looks(game, it));
    }

    [Fact]
    public void Isilu_lets_your_other_nontoken_creatures_persist_and_turns_back_for_white()
    {
        var game = Start();
        var (mine, foe, plain) = (Mine(game), Foe(game), Mine(game));
        var token = game.CreateCopyToken(Creature("Token"), P0);
        var it = Put(game, "Eirdu, Carrier of Dawn // Isilu, Carrier of Twilight");
        Dies(game, plain);
        Assert.Equal(Zone.Graveyard, In(game, plain));
        game.Emit(new Transformed(it));
        Assert.Equal("Flying,Lifelink", All(game, it, "Flying", "Lifelink", "Persist"));
        Dies(game, mine);
        Dies(game, foe);
        Dies(game, token);
        Assert.Equal((Zone.Battlefield, "1/1", Zone.Graveyard, 0), (In(game, mine), PT(game, mine), In(game, foe), Tokens(game).Count));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Put(game, "Plains");
        Go(game, Step.Main2);
        Assert.Equal("5/5 Black Creature Elemental God", Looks(game, it));
        Turn(game, P1);
        Turn(game, P0, Step.Main1);
        Assert.Equal("5/5 White Creature Elemental God", Looks(game, it));
    }

    [Fact]
    public void Kwende_doubles_first_strike()
    {
        var game = Start();
        var (quick, plain, foe) = (Mine(game, keywords: "FirstStrike"), Mine(game), Foe(game, keywords: "FirstStrike"));
        var it = Play(game, "Kwende, Pride of Femeref", "{3}{W}");
        Assert.Equal((true, true, false, false), (Has(game, it, "DoubleStrike"), Has(game, quick, "DoubleStrike"), Has(game, plain, "DoubleStrike"), Has(game, foe, "DoubleStrike")));
        Fight(game, [quick, plain]);
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Cavalry_Master_gives_a_second_flanking()
    {
        var game = Start();
        var (rider, plain) = (Put(game, "Benalish Cavalry"), Mine(game));
        ObjectId[] foes = [Foe(game, 5, 5), Foe(game, 5, 5), Foe(game, 5, 5)];
        var it = Play(game, "Cavalry Master", "{2}{W}{W}");
        Declare(game, rider, plain, it);
        Blocks(game, (foes[0], rider), (foes[1], plain), (foes[2], it));
        Assert.Equal("3/3 5/5 4/4", PTs(game, foes));
        Turn(game, P1);
        Assert.Equal("5/5 5/5 5/5", PTs(game, foes));
    }

    [Fact]
    public void Gravity_Sphere_grounds_all_that_fly_before_it_says_otherwise_and_ends_another_world()
    {
        var game = Start(new Do("Later"));
        var (drake, foe, arboria) = (Put(game, "Wind Drake"), Foe(game, keywords: "Flying"), Put(game, "Arboria"));
        Assert.True(Has(game, drake, "Flying"));
        var it = Play(game, "Gravity Sphere", "{2}{R}");
        var later = Mine(game, name: "Later", keywords: "Flying");
        Assert.Equal((false, false, false), (Has(game, drake, "Flying"), Has(game, foe, "Flying"), Has(game, later, "Flying")));
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, arboria));
        As(game, "Jump", "{U}");
        Assert.True(Has(game, later, "Flying"));
    }

    [Fact]
    public void Elgaud_Shieldmate_hides_the_pair()
    {
        var game = Start(new Do("Mine"));
        var (mine, _, _) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Elgaud Shieldmate", "{3}{U}");
        Assert.Equal(("Other,Foe", "Mine,Other,Foe,Elgaud Shieldmate"), (Aims(game, P1), Aims(game, P0)));
        Dies(game, mine);
        Assert.Equal("Other,Foe,Elgaud Shieldmate", Aims(game, P1));
        Assert.False(Has(game, it, "Hexproof"));
    }

    [Fact]
    public void Spectral_Guardian_untapped_shrouds_noncreature_artifacts()
    {
        var game = Start();
        Stone(game);
        Stone(game, P1, "Theirs");
        Put(game, Robot("Robot"), P0);
        var it = Play(game, "Spectral Guardian", "{2}{W}{W}");
        Assert.Equal(("Robot,Spectral Guardian", "Robot,Spectral Guardian"), (Aims(game, P0), Aims(game, P1)));
        Rest(game, it);
        Assert.Equal("Stone,Theirs,Robot,Spectral Guardian", Aims(game, P1));
    }

    [Theory]
    [InlineData("Forest", false)]
    [InlineData("Island", true)]
    public void Eladamri_leads_all_other_Elves_through_the_forest(string land, bool stopped)
    {
        var game = Start();
        var (elf, foe, bear) = (Mine(game, name: "Elf", type: "Elf"), Foe(game, type: "Elf"), Mine(game));
        var fair = Put(game, "Prowess of the Fair");
        Put(game, land, P1);
        var it = Play(game, "Eladamri, Lord of Leaves", "{G}{G}");
        Assert.Equal(("Shroud", "Forestwalk,Shroud", "", ""), (All(game, fair, "Shroud", "Flying"), All(game, foe, "Forestwalk", "Shroud"), All(game, it, "Forestwalk", "Shroud"), All(game, bear, "Forestwalk", "Shroud")));
        Assert.Equal((land + ",Eladamri, Lord of Leaves").Insert(0, "Mine,"), Aims(game, P0));
        Assert.Equal((stopped, true, true), (Stops(game, foe, elf), Stops(game, foe, it), Stops(game, foe, bear)));
    }

    [Theory]
    [InlineData("Snow-Covered Forest", "Battlefield")]
    [InlineData("Forest", "Graveyard")]
    public void Snow_Devil_strikes_first_as_it_blocks_beside_snow(string land, string zone)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Rest(game, Put(game, land));
        Play(game, "Snow Devil", "{1}{U}");
        Assert.Equal("Flying", All(game, mine, "Flying", "FirstStrike"));
        Declare(game, mine);
        Assert.False(Has(game, mine, "FirstStrike"));
        Finish(game);
        Turn(game, P1);
        game.Emit(new Untapped(mine));
        Declare(game, foe);
        Assert.Equal("Mine", Blocks(game, (mine, foe)));
        Assert.Equal(zone == "Battlefield", Has(game, mine, "FirstStrike"));
        Strike(game);
        Assert.Equal((zone, Zone.Graveyard), (In(game, mine).ToString(), In(game, foe)));
    }

    [Theory]
    [InlineData("{W}", true, "3/4", true)]
    [InlineData("{W}", false, "3/4", false)]
    [InlineData("{G}", true, "2/2", true)]
    public void Favorable_Destiny_favors_white_and_company(string cost, bool company, string pt, bool shroud)
    {
        var game = Start(new Do("Foe"));
        Mine(game);
        var foe = Foe(game, cost: cost);
        if (company) Foe(game, name: "Other");
        Play(game, "Favorable Destiny", "{1}{W}");
        Assert.Equal((pt, shroud), (PT(game, foe), Has(game, foe, "Shroud")));
        Assert.Equal(!shroud, Aims(game, P1).Contains("Foe"));
    }

    [Theory]
    [InlineData("{B}", true)]
    [InlineData("{G}", true)]
    [InlineData("{R}", false)]
    public void Abzan_Runemark_is_vigilant_beside_black_or_green(string cost, bool vigilant)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, cost: "{R}");
        Foe(game);
        Play(game, "Abzan Runemark", "{2}{W}");
        Assert.Equal(("4/4", false), (PT(game, mine), Has(game, mine, "Vigilance")));
        Charm(game, cost: cost);
        Assert.Equal(vigilant, Has(game, mine, "Vigilance"));
        Declare(game, mine);
        Assert.Equal(!vigilant, Tapped(game, mine));
    }

    [Fact]
    public void Predators_Gambit_intimidates_when_alone()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var (green, white, robot) = (Foe(game), Foe(game, cost: "{W}"), Put(game, Robot("Robot"), P1));
        Play(game, "Predator's Gambit", "{B}");
        Assert.Equal(("4/3", true), (PT(game, mine), Has(game, mine, "Intimidate")));
        Assert.Equal((true, false, true), (Stops(game, green, mine), Stops(game, white, mine), Stops(game, robot, mine)));
        Mine(game, name: "Other");
        Assert.Equal((false, true), (Has(game, mine, "Intimidate"), Stops(game, white, mine)));
    }

    [Fact]
    public void Brass_Knuckles_come_as_a_pair_and_strike_twice_together()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Brass Knuckles", "{4}");
        var copy = Assert.Single(Tokens(game));
        Assert.Equal((2, "Brass Knuckles"), (On(game, "Brass Knuckles"), copy.Card.Name));
        Pay(game, it, "{1}");
        Assert.False(Has(game, mine, "DoubleStrike"));
        Pay(game, copy.Id, "{1}");
        Assert.True(Has(game, mine, "DoubleStrike"));
        Fight(game, [mine]);
        Assert.Equal(16, Life(game, P1));
        Dies(game, it);
        Assert.False(Has(game, mine, "DoubleStrike"));
        Wear(game, "Bonesplitter", mine);
        Assert.True(Has(game, mine, "DoubleStrike"));
    }

    [Fact]
    public void Eater_of_Virtue_keeps_the_virtues_of_the_dead()
    {
        var game = Start(new Do("Serra Angel|Rhino|Mine"));
        var angel = Put(game, "Serra Angel");
        var it = Play(game, "Eater of Virtue", "{1}");
        Pay(game, it, "{1}");
        Assert.Equal("6/4", PT(game, angel));
        Dies(game, angel);
        Assert.Equal(Zone.Exile, In(game, angel));
        var rhino = Mine(game, name: "Rhino", keywords: "Trample Lifelink Menace Indestructible Prowess");
        Pay(game, it, "{1}");
        Dies(game, rhino);
        var mine = Mine(game);
        Assert.Equal((Zone.Exile, ""), (In(game, rhino), All(game, mine, "Flying")));
        Pay(game, it, "{1}");
        string[] all = ["Flying", "FirstStrike", "DoubleStrike", "Deathtouch", "Haste", "Hexproof", "Indestructible", "Lifelink", "Menace", "Reach", "Trample", "Vigilance", "Prowess"];
        Assert.Equal(("4/2", "Flying,Indestructible,Lifelink,Menace,Trample,Vigilance"), (PT(game, mine), All(game, mine, all)));
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 20)]
    public void Armament_of_Nyx_doubles_an_enchantment_and_disarms_the_rest(bool enchantment, int life)
    {
        var game = Start(new Do("Mine"));
        var body = Body("Mine", 2, 5);
        var mine = Put(game, enchantment ? body with { Types = ["Enchantment", "Creature"] } : body, P0);
        var foe = Foe(game, 1, 5);
        Play(game, "Armament of Nyx", "{2}{W}");
        Assert.Equal(enchantment, Has(game, mine, "DoubleStrike"));
        Fight(game, [mine]);
        Hit(game, mine, foe, 1);
        Hit(game, foe, mine, 1);
        Assert.Equal((life, enchantment ? 1 : 0, 1), (Life(game, P1), Damage(game, foe), Damage(game, mine)));
    }

    [Fact]
    public void Spectral_Cloak_shrouds_while_untapped()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Spectral Cloak", "{U}{U}");
        Assert.Equal(("Foe", "Foe", Zone.Battlefield), (Aims(game, P0), Aims(game, P1), In(game, it)));
        Rest(game, mine);
        Assert.Equal("Mine,Foe", Aims(game, P1));
    }

    [Fact]
    public void Quandrix_cascades_and_so_do_your_instants_and_sorceries_from_the_hand()
    {
        var game = Start(new Do("P1"));
        Top(game, "Shock");
        var it = Play(game, "Quandrix, the Proof", "{4}{G}{U}");
        Assert.Equal((18, "Flying,Trample"), (Life(game, P1), All(game, it, "Flying", "Trample")));
        Top(game, "Shock");
        As(game, "Divination", "{2}{U}");
        Assert.Equal((16, 2), (Life(game, P1), Hand(game)));
        var shock = Top(game, "Shock");
        As(game, Held(game, Creature("Bear", cost: "{3}{G}")), "{3}{G}");
        As(game, Grave(game, "Think Twice"), "{2}{U}", FlashbackWay);
        Assert.Equal((16, Zone.Hand), (Life(game, P1), In(game, shock)));
    }

    [Fact]
    public void Imoti_cascades_and_so_do_your_spells_of_six_and_more()
    {
        var game = Start(new Do("P1"));
        Top(game, "Shock");
        Play(game, "Imoti, Celebrant of Bounty", "{3}{G}{U}");
        Assert.Equal(18, Life(game, P1));
        Top(game, "Shock");
        As(game, Held(game, Creature("Five", cost: "{4}{G}")), "{4}{G}");
        Assert.Equal(18, Life(game, P1));
        As(game, Held(game, Creature("Six", cost: "{5}{G}")), "{5}{G}");
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 23, 20)]
    [InlineData(false, 23, 17)]
    public void Alms_Beast_feeds_whoever_fights_it(bool attacks, int life, int mine)
    {
        var game = Start();
        var (other, foe, second) = (Mine(game, 0, 9), Foe(game, 3, 9), Foe(game, 3, 9));
        var it = Play(game, "Alms Beast", "{2}{W}{B}");
        if (attacks) Fight(game, [it, other], (foe, it), (second, other));
        else
        {
            Turn(game, P1);
            Fight(game, [foe, second], (it, foe));
        }
        Assert.Equal((mine, life), (Life(game), Life(game, P1)));
        Assert.False(Has(game, foe, "Lifelink"));
    }

    [Fact]
    public void Cover_of_Darkness_frightens_for_the_chosen_type()
    {
        var game = Start(new Do(says: "Bear"));
        var (mine, elf, kin) = (Mine(game), Mine(game, type: "Elf"), Foe(game));
        var (white, black, robot) = (Foe(game, type: "Elf", cost: "{W}"), Foe(game, type: "Elf", cost: "{B}"), Put(game, Robot("Robot"), P1));
        Play(game, "Cover of Darkness", "{1}{B}");
        Assert.Equal((true, true, false), (Has(game, mine, "Fear"), Has(game, kin, "Fear"), Has(game, elf, "Fear")));
        Assert.Equal((false, true, true, true), (Stops(game, white, mine), Stops(game, black, mine), Stops(game, robot, mine), Stops(game, white, elf)));
    }

    [Theory]
    [InlineData("Merfolk", true)]
    [InlineData("Druid", true)]
    [InlineData("Bear", false)]
    public void Deeproot_Historian_retraces_Merfolk_and_Druids(string type, bool retraced)
    {
        var game = Start();
        Play(game, "Deeproot Historian", "{3}{G}");
        var card = Grave(game, Creature("Card", type: type));
        Held(game, "Shock");
        Assert.False(For(game, card, "{1}{G}"));
        var land = Held(game, "Island");
        Assert.Equal(retraced, For(game, card, "{1}{G}"));
        if (!retraced) return;
        As(game, card, "{1}{G}", RetraceWay);
        Assert.Equal(("Battlefield,Graveyard", 1), (Zones(game, card, land), Hand(game)));
    }

    [Fact]
    public void Radiant_Destiny_strengthens_a_type_and_keeps_it_vigilant_with_the_blessing()
    {
        var game = Start(new Do(says: "Bear"));
        var (mine, elf, foe) = (Mine(game), Mine(game, type: "Elf"), Foe(game));
        Play(game, "Radiant Destiny", "{2}{W}");
        var lands = Lands(game, 6);
        Settle(game);
        Assert.Equal(("3/3 2/2 2/2", false), (PTs(game, mine, elf, foe), Has(game, mine, "Vigilance")));
        var tenth = Put(game, "Forest");
        Settle(game);
        Assert.Equal((true, false, false), (Has(game, mine, "Vigilance"), Has(game, elf, "Vigilance"), Has(game, foe, "Vigilance")));
        foreach (var land in lands.Append(tenth)) Dies(game, land);
        Assert.True(Has(game, mine, "Vigilance"));
    }

    [Fact]
    public void Twinblade_Paladin_grows_with_life_and_strikes_twice_at_twenty_five()
    {
        var game = Start();
        var it = Play(game, "Twinblade Paladin", "{3}{W}");
        Gain(game, 4);
        Assert.Equal(("4/4", false), (PT(game, it), Has(game, it, "DoubleStrike")));
        Gain(game, 1);
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "DoubleStrike")));
        Fight(game, [it]);
        Assert.Equal(10, Life(game, P1));
        Gain(game, -1);
        Assert.False(Has(game, it, "DoubleStrike"));
    }

    [Fact]
    public void Invasion_of_Theros_finds_an_Aura_and_turns_into_Ephara()
    {
        var game = Start(new Do("Stone|Holy Strength"));
        Top(game, Thing("Stone", "{2}", "Artifact"));
        var aura = Top(game, "Holy Strength");
        Top(game, Creature("Top"));
        var it = Play(game, "Invasion of Theros // Ephara, Ever-Sheltering", "{2}{W}");
        Assert.Equal((Zone.Hand, 1), (In(game, aura), Hand(game)));
        if (Counters(game, it, "defense") == 0) Count(game, it, "defense", 1);
        Count(game, it, "defense", -Counters(game, it, "defense"));
        Assert.Equal("4/4 White Blue Creature Enchantment God", Looks(game, it));
        Charm(game, P1);
        Charm(game);
        Charm(game);
        Settle(game);
        Assert.Equal((3, ""), (Hand(game), All(game, it, "Lifelink", "Indestructible")));
        var third = Charm(game);
        Settle(game);
        Assert.Equal((4, "Lifelink,Indestructible"), (Hand(game), All(game, it, "Lifelink", "Indestructible")));
        Dies(game, third);
        Assert.Equal("", All(game, it, "Lifelink", "Indestructible"));
    }

    [Theory]
    [InlineData("{W}", false)]
    [InlineData("{U}", false)]
    [InlineData("{B}", true)]
    public void Kavu_Runner_hastens_where_no_white_or_blue_creature_is_against_it(string cost, bool hastens)
    {
        var game = Start();
        Mine(game, cost: "{W}{U}");
        Foe(game, cost: cost);
        Charm(game, P1);
        var it = Cast(game, "Kavu Runner");
        Assert.Equal((hastens, hastens ? "Kavu Runner" : ""), (Has(game, it, "Haste"), Declare(game, it)));
    }

    [Theory]
    [InlineData("{W}", 23)]
    [InlineData("{B}", 23)]
    [InlineData("{R}", 20)]
    public void Abzan_Kin_Guard_links_life_beside_white_or_black(string cost, int life)
    {
        var game = Start();
        Foe(game, cost: "{W}{B}");
        Charm(game, cost: cost);
        var it = Play(game, "Abzan Kin-Guard", "{3}{G}");
        Assert.Equal(life > 20, Has(game, it, "Lifelink"));
        Fight(game, [it]);
        Assert.Equal($"{life}:17", Lives(game));
    }

    [Fact]
    public void Fen_Stalker_frightens_once_all_your_lands_are_tapped()
    {
        var game = Start();
        var foe = Foe(game);
        Put(game, "Forest", P1);
        var it = Play(game, "Fen Stalker", "{3}{B}");
        Assert.True(Has(game, it, "Fear"));
        var lands = Lands(game, 2);
        Rest(game, lands[0]);
        Assert.Equal((false, true), (Has(game, it, "Fear"), Stops(game, foe, it)));
        Rest(game, lands[1]);
        Assert.Equal((true, false), (Has(game, it, "Fear"), Stops(game, foe, it)));
    }

    [Fact]
    public void Gatebreaker_Ram_counts_gates()
    {
        var game = Start();
        Put(game, "Azorius Guildgate", P1);
        Put(game, "Azorius Guildgate");
        var it = Play(game, "Gatebreaker Ram", "{2}{G}");
        Assert.Equal(("3/3", ""), (PT(game, it), All(game, it, "Vigilance", "Trample")));
        Put(game, "Selesnya Guildgate");
        Assert.Equal(("4/4", "Vigilance,Trample"), (PT(game, it), All(game, it, "Vigilance", "Trample")));
    }

    [Fact]
    public void Doctor_Doom_hides_behind_Doombots_and_plans()
    {
        var game = Start();
        var it = Play(game, "Doctor Doom", "{4}{B}{B}");
        Assert.Equal(("3/3 Colorless Artifact Creature Robot Villain, 3/3 Colorless Artifact Creature Robot Villain", 2, true), (Made(game), On(game, "Doombot"), Has(game, it, "Indestructible")));
        Go(game, Step.End);
        Assert.Equal((1, "19:20"), (Hand(game), Lives(game)));
        foreach (var bot in Tokens(game)) Dies(game, bot.Id);
        Stone(game);
        Mine(game);
        Assert.False(Has(game, it, "Indestructible"));
        Put(game, Thing("Scheme", "{1}{B}", "Enchantment") with { Subtypes = ["Plan"] }, P0);
        Assert.True(Has(game, it, "Indestructible"));
        Turn(game, P1, Step.End);
        Assert.Equal((1, "19:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Spelleater_Wolverine_strikes_twice_over_three_spells()
    {
        var game = Start();
        var it = Play(game, "Spelleater Wolverine", "{2}{R}");
        Grave(game, "Shock");
        Grave(game, "Divination");
        Grave(game, Bear);
        Grave(game, "Shock", P1);
        Assert.False(Has(game, it, "DoubleStrike"));
        Grave(game, "Shock");
        Fight(game, [it]);
        Assert.Equal((true, 14), (Has(game, it, "DoubleStrike"), Life(game, P1)));
    }

    [Fact]
    public void Swordsworn_Cavalier_strikes_first_after_another_Knight_entered()
    {
        var game = Start();
        Mine(game, type: "Knight");
        Turn(game, P1);
        Turn(game, P0);
        var it = Play(game, "Swordsworn Cavalier", "{1}{W}");
        Mine(game);
        Foe(game, type: "Knight");
        Assert.False(Has(game, it, "FirstStrike"));
        var knight = Mine(game, type: "Knight");
        Assert.True(Has(game, it, "FirstStrike"));
        Dies(game, knight);
        Assert.True(Has(game, it, "FirstStrike"));
        Turn(game, P1);
        Assert.False(Has(game, it, "FirstStrike"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bellowing_Elk_is_roused_by_another_creatures_arrival(bool before)
    {
        var game = Start();
        if (before) Dies(game, Mine(game));
        var it = Play(game, "Bellowing Elk", "{3}{G}");
        Foe(game);
        Stone(game);
        Assert.Equal(before ? "Trample,Indestructible" : "", All(game, it, "Trample", "Indestructible"));
        Turn(game, P1);
        Assert.Equal("", All(game, it, "Trample", "Indestructible"));
        Turn(game, P0);
        Mine(game);
        Assert.Equal("Trample,Indestructible", All(game, it, "Trample", "Indestructible"));
    }

    [Fact]
    public void Lyse_Hext_makes_spells_cheaper_and_strikes_twice_after_two()
    {
        var game = Start(new Do("P1"));
        As(game, "Shock", "{R}");
        var it = Play(game, "Lyse Hext", "{1}{W}{U}");
        Assert.False(Has(game, it, "DoubleStrike"));
        Assert.False(For(game, Held(game, Creature("Bear", cost: "{2}{U}")), "{1}{U}"));
        As(game, "Divination", "{1}{U}");
        Assert.Equal((true, "3/3"), (Has(game, it, "DoubleStrike"), PT(game, it)));
        Turn(game, P1);
        Assert.Equal((false, "2/2"), (Has(game, it, "DoubleStrike"), PT(game, it)));
    }

    [Theory]
    [InlineData("Shock", "{R}", true)]
    [InlineData("Divination", "{2}{U}", true)]
    [InlineData("Bonesplitter", "{1}", false)]
    public void Leapfrog_leaps_after_an_instant_or_sorcery(string spell, string mana, bool flies)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Leapfrog", "{2}{U}");
        Assert.False(Has(game, it, "Flying"));
        As(game, spell, mana);
        Assert.Equal(flies, Has(game, it, "Flying"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Flying"));
    }

    [Fact]
    public void Gloom_Stalker_strikes_twice_after_a_dungeon()
    {
        var game = Start();
        var it = Play(game, "Gloom Stalker", "{2}{W}");
        game.Emit(new DungeonCompleted(P1));
        Fight(game, [it]);
        Assert.Equal((false, 18), (Has(game, it, "DoubleStrike"), Life(game, P1)));
        game.Emit(new DungeonCompleted(P0));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal((true, 14), (Has(game, it, "DoubleStrike"), Life(game, P1)));
    }

    [Fact]
    public void Stoic_Sphinx_hides_until_its_controller_casts_a_spell()
    {
        var game = Start(new Do("P1"));
        Foe(game);
        Turn(game, P1);
        var it = Play(game, "Stoic Sphinx", "{2}{U}{U}");
        Assert.Equal((true, "Foe,Stoic Sphinx"), (Has(game, it, "Flying"), Aims(game, P1)));
        Turn(game, P0);
        Assert.Equal(("Foe", true), (Aims(game, P1), Has(game, it, "Hexproof")));
        As(game, "Shock", "{R}");
        Assert.Equal("Foe,Stoic Sphinx", Aims(game, P1));
    }

    [Fact]
    public void Foggy_Swamp_Hunters_feast_after_two_draws()
    {
        var game = Start();
        var it = Play(game, "Foggy Swamp Hunters", "{3}{B}");
        game.Draw(P0, 1);
        game.Draw(P1, 2);
        Assert.Equal("", All(game, it, "Lifelink", "Menace"));
        game.Draw(P0, 1);
        Assert.Equal("Lifelink,Menace", All(game, it, "Lifelink", "Menace"));
        Turn(game, P1);
        Assert.Equal("", All(game, it, "Lifelink", "Menace"));
    }

    [Fact]
    public void Whiplash_Wordsmith_stings_and_takes_wing()
    {
        var game = Start(new Do("P1"));
        var mine = Mine(game);
        var it = Play(game, "Whiplash Wordsmith // Vicious Verse", "{3}{R}");
        Hit(game, mine, P1, 1);
        Hit(game, mine, P0, 1, combat: false);
        Assert.Equal("", All(game, it, "Flying", "Haste"));
        As(game, it, "{R}", Game.PreparedCopyCast);
        Assert.Equal(("19:18", "Flying,Haste", false), (Lives(game), All(game, it, "Flying", "Haste"), For(game, it, "{R}", Game.PreparedCopyCast)));
        Turn(game, P1);
        Assert.Equal("", All(game, it, "Flying", "Haste"));
    }

    [Fact]
    public void Ainok_Artillerist_reaches_with_a_counter()
    {
        var game = Start();
        var foe = Foe(game, keywords: "Flying");
        var it = Play(game, "Ainok Artillerist", "{2}{G}");
        Count(game, it, "charge", 1);
        Turn(game, P1);
        Assert.Equal((false, false), (Has(game, it, "Reach"), Stops(game, it, foe)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal((true, true), (Has(game, it, "Reach"), Stops(game, it, foe)));
    }

    [Fact]
    public void Tenacious_Hunter_scents_a_weakened_creature()
    {
        var game = Start();
        var (foe, stone) = (Foe(game), Stone(game));
        var it = Play(game, "Tenacious Hunter", "{2}{G}{G}");
        Count(game, stone, "-1/-1", 1);
        Count(game, foe, "+1/+1", 1);
        Assert.Equal("", All(game, it, "Vigilance", "Deathtouch"));
        Count(game, foe, "-1/-1", 2);
        Assert.Equal("Vigilance,Deathtouch", All(game, it, "Vigilance", "Deathtouch"));
        Dies(game, foe);
        Assert.Equal("", All(game, it, "Vigilance", "Deathtouch"));
    }

    [Fact]
    public void Thunderblust_persists_and_tramples()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Cast(game, "Thunderblust");
        Assert.Equal(("7/2", "Haste"), (PT(game, it), All(game, it, "Haste", "Trample")));
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Battlefield, 1, "6/1", "Haste,Trample", 20), (In(game, it), Counters(game, it, "-1/-1"), PT(game, it), All(game, it, "Haste", "Trample"), Life(game, P1)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Rhox_Pummeler_tramples_until_its_shield_breaks()
    {
        var game = Start();
        var (foe, other) = (Foe(game), Foe(game));
        var it = Play(game, "Rhox Pummeler", "{5}{G}");
        Assert.Equal(1, Counters(game, it, "shield"));
        Fight(game, [it], (foe, it));
        Assert.Equal((16, 0, 0, false), (Life(game, P1), Damage(game, it), Counters(game, it, "shield"), Has(game, it, "Trample")));
        game.Emit(new Untapped(it));
        Fight(game, [it], (other, it));
        Assert.Equal((16, 2), (Life(game, P1), Damage(game, it)));
    }

    [Theory]
    [InlineData(4, "Graveyard")]
    [InlineData(3, "Battlefield")]
    public void Manor_Gargoyle_stands_fast_or_flies(int damage, string zone)
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Manor Gargoyle", "{5}");
        Assert.Equal("Defender,Indestructible", All(game, it, "Defender", "Indestructible", "Flying"));
        Hit(game, foe, it, damage);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Pay(game, it, "{1}");
        Assert.Equal(zone, In(game, it).ToString());
        if (zone == "Graveyard") return;
        Assert.Equal(("Flying", "Manor Gargoyle"), (All(game, it, "Defender", "Indestructible", "Flying"), Declare(game, it)));
        Turn(game, P1);
        Assert.Equal("Defender,Indestructible", All(game, it, "Defender", "Indestructible", "Flying"));
    }

    [Fact]
    public void Mistform_Wall_defends_only_as_a_Wall()
    {
        var game = Start(new Do(says: "Bear"));
        Foe(game);
        var it = Play(game, "Mistform Wall", "{2}{U}");
        Assert.Equal((true, ""), (Has(game, it, "Defender"), Declare(game, it)));
        Pay(game, it, "{1}");
        Assert.Equal(("1/4 Blue Creature Bear", false, "Mistform Wall"), (Looks(game, it), Has(game, it, "Defender"), Declare(game, it)));
        Turn(game, P1);
        Assert.Equal(("1/4 Blue Creature Illusion Wall", true), (Looks(game, it), Has(game, it, "Defender")));
    }

    [Fact]
    public void Karakyk_Guardian_hides_until_it_deals_damage()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Karakyk Guardian", "{3}{G}{U}{R}");
        Assert.Equal("Flying,Vigilance,Trample,Hexproof", All(game, it, "Flying", "Vigilance", "Trample", "Hexproof"));
        Hit(game, foe, it, 1);
        Assert.Equal("Foe", Aims(game, P1));
        Fight(game, [it]);
        Assert.Equal("Foe,Karakyk Guardian", Aims(game, P1));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Has(game, it, "Hexproof"));
        Goes(game, it, Zone.Hand);
        Goes(game, it, Zone.Battlefield);
        Assert.True(Has(game, it, "Hexproof"));
    }

    static string Seen(Game game, ObjectId id) => string.Join(',', new[] { P0, P1 }.Where(game.State.Object(id).IsKnownTo));

    static void Goes(Game game, ObjectId id, Zone zone)
    {
        game.MoveToZone(id, zone, P0);
        Settle(game);
    }

    [Theory]
    [InlineData(0, Zone.Battlefield, 23)]
    [InlineData(0, Zone.Graveyard, 23)]
    [InlineData(0, Zone.Hand, 20)]
    [InlineData(1, Zone.Battlefield, 20)]
    [InlineData(1, Zone.Graveyard, 20)]
    public void Solitary_Camel_links_life_with_a_Desert(int whose, Zone zone, int life)
    {
        var game = Start();
        var desert = Put(game, "Desert", new PlayerId(whose), zone);
        if (zone == Zone.Battlefield) Rest(game, desert);
        var it = Play(game, "Solitary Camel", "{2}{W}");
        Fight(game, [it]);
        Assert.Equal(($"{life}:17", life > 20), (Lives(game), Has(game, it, "Lifelink")));
    }

    [Fact]
    public void Caterwauling_Boggart_menaces_with_Goblins_and_Elementals()
    {
        var game = Start();
        var (goblin, elemental, bear) = (Mine(game, type: "Goblin"), Mine(game, type: "Elemental"), Mine(game));
        var (foe, second) = (Foe(game, type: "Goblin"), Foe(game));
        var it = Play(game, "Caterwauling Boggart", "{3}{R}");
        Assert.Equal((true, true, true, false, false), (Has(game, it, "Menace"), Has(game, goblin, "Menace"), Has(game, elemental, "Menace"), Has(game, bear, "Menace"), Has(game, foe, "Menace")));
        Assert.Equal((false, true), (Stops(game, foe, elemental), Stops(game, foe, bear)));
        Declare(game, elemental);
        Assert.Equal("Foe,Foe", Blocks(game, (foe, elemental), (second, elemental)));
    }

    [Fact]
    public void Diregraf_Escort_guards_the_pair_from_Zombies()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var (zombie, foe) = (Foe(game, 1, 1, type: "Zombie"), Foe(game, 1, 1));
        var it = Play(game, "Diregraf Escort", "{G}");
        Assert.Equal((false, false, true, true), (Stops(game, zombie, mine), Stops(game, zombie, it), Stops(game, zombie, other), Stops(game, foe, mine)));
        Hit(game, zombie, mine, 1);
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Dies(game, mine);
        Assert.True(Stops(game, zombie, it));
    }

    [Fact]
    public void Sami_gives_your_spells_affinity_for_artifacts()
    {
        var game = Start();
        Stone(game);
        Stone(game);
        Stone(game, P1);
        var spell = Held(game, Creature("Spell", cost: "{3}{G}"));
        var it = Play(game, "Sami, Wildcat Captain", "{4}{R}{W}");
        Assert.Equal("DoubleStrike,Vigilance", All(game, it, "DoubleStrike", "Vigilance"));
        Assert.Equal((true, false), (For(game, spell, "{1}{G}"), For(game, spell, "{G}")));
        Assert.False(For(game, Held(game, Creature("Theirs", cost: "{3}{G}")), "{1}{1}"));
        As(game, spell, "{1}{G}");
        Turn(game, P1);
        Assert.False(For(game, Held(game, Creature("Theirs", cost: "{3}{G}"), P1), "{2}{G}", by: P1));
    }

    [Fact]
    public void Weapons_Trainer_drills_the_others_beside_an_Equipment()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Weapons Trainer", "{R}{W}");
        Put(game, "Bonesplitter", P1);
        Assert.Equal("3/2 2/2 2/2", PTs(game, it, mine, foe));
        Put(game, "Bonesplitter");
        Put(game, "Bonesplitter");
        Assert.Equal("3/2 3/2 2/2", PTs(game, it, mine, foe));
    }

    [Fact]
    public void Patriot_equipped_leads_the_others()
    {
        var game = Start(new Do("P1"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Patriot, Young Avenger", "{2}{R}");
        Wear(game, "Bonesplitter", mine);
        Wear(game, "Holy Strength", it);
        Assert.Equal("4/4 4/2 2/2", PTs(game, it, mine, foe));
        Wear(game, "Leonin Scimitar", it);
        Assert.Equal("5/5 5/2 2/2", PTs(game, it, mine, foe));
        As(game, "Shock", "{R}");
        Assert.Equal("6/6 5/2", PTs(game, it, mine));
    }

    [Fact]
    public void Thorin_King_of_Durins_Folk_hoards_treasure_for_his_Dwarves()
    {
        var game = Start();
        var (dwarf, foe) = (Mine(game, type: "Dwarf"), Foe(game, type: "Dwarf"));
        Stone(game);
        Settle(game);
        var it = Play(game, "Thorin, King of Durin's Folk", "{3}{R}{W}");
        Assert.Equal(("Colorless Artifact Treasure", "4/4 3/2 2/2"), (Made(game), PTs(game, it, dwarf, foe)));
        var second = Cast(game, Creature("Second", type: "Dwarf"));
        Cast(game, Bear);
        Put(game, Creature("Theirs", type: "Dwarf"), P1);
        Settle(game);
        Assert.Equal((2, "4/4 4/2 4/2"), (Tokens(game).Count, PTs(game, it, dwarf, second)));
    }

    [Fact]
    public void Kyler_grows_with_each_Human_and_shares_all_counters()
    {
        var game = Start();
        var (human, bear, foe) = (Mine(game, type: "Human"), Mine(game), Foe(game, type: "Human"));
        var it = Play(game, "Kyler, Sigardian Emissary", "{3}{G}{W}");
        Assert.Equal("2/2 2/2", PTs(game, it, human));
        Cast(game, Creature("New", type: "Human"));
        Cast(game, Bear);
        Foe(game, type: "Human");
        Settle(game);
        Assert.Equal("3/3 3/3 2/2 2/2", PTs(game, it, human, bear, foe));
        Count(game, it, "charge", 2);
        Assert.Equal("3/3 5/5", PTs(game, it, human));
    }

    [Theory]
    [InlineData("{G}", false)]
    [InlineData("{G}{W}", true)]
    public void Angelic_Voices_sing_for_white_and_artifacts_alone(string cost, bool sings)
    {
        var game = Start();
        var (white, robot, foe) = (Mine(game, cost: "{W}"), Put(game, Robot("Robot"), P0), Foe(game));
        Charm(game, cost: "{B}");
        Play(game, "Angelic Voices", "{2}{W}{W}");
        Assert.Equal("3/3 3/3 2/2", PTs(game, white, robot, foe));
        var mine = Mine(game, cost: cost);
        Assert.Equal(sings ? "3/3 3/3 3/3" : "2/2 2/2 2/2", PTs(game, white, robot, mine));
    }

    [Fact]
    public void Soaring_Thought_Thief_mills_two_and_leads_Rogues_over_a_full_graveyard()
    {
        var game = Start();
        var (rogue, bear, foe) = (Mine(game, type: "Rogue"), Mine(game), Foe(game, type: "Rogue"));
        Turn(game, P1);
        var it = Play(game, "Soaring Thought-Thief", "{U}{B}");
        Turn(game, P0);
        for (var i = 0; i < 8; i++) Grave(game, "Forest");
        for (var i = 0; i < 5; i++) Grave(game, "Forest", P1);
        Declare(game, bear);
        Finish(game);
        Assert.Equal((5, true), (Buried(game, P1), Has(game, it, "Flying")));
        Declare(game, it, rogue);
        Assert.Equal((7, 8, "1/3 2/2"), (Buried(game, P1), Buried(game), PTs(game, it, rogue)));
        Grave(game, "Forest", P1);
        Assert.Equal("2/3 3/2 2/2 2/2", PTs(game, it, rogue, bear, foe));
    }

    [Fact]
    public void Neheb_the_Worthy_leads_Minotaurs_with_an_empty_hand()
    {
        var game = Start();
        var (minotaur, bear, foe) = (Mine(game, type: "Minotaur"), Mine(game), Foe(game, type: "Minotaur"));
        var it = Play(game, "Neheb, the Worthy", "{1}{B}{R}");
        Assert.Equal((true, true, false, "4/2 4/2 2/2 2/2"), (Has(game, it, "FirstStrike"), Has(game, minotaur, "FirstStrike"), Has(game, foe, "FirstStrike"), PTs(game, it, minotaur, bear, foe)));
        foreach (var who in new[] { P0, P0, P1, P1 }) Held(game, "Forest", who);
        Assert.Equal("2/2 2/2", PTs(game, it, minotaur));
        Fight(game, [it]);
        Assert.Equal((18, 1, 1, "4/2 4/2"), (Life(game, P1), Hand(game), Hand(game, P1), PTs(game, it, minotaur)));
    }

    [Theory]
    [InlineData(3, "3/2 3/2")]
    [InlineData(2, "2/2 2/2")]
    public void Deepway_Navigator_untaps_a_school_that_attacks_the_stronger(int attackers, string pts)
    {
        var game = Start();
        ObjectId[] fish = [.. Enumerable.Range(0, 3).Select(_ => Mine(game, type: "Merfolk"))];
        var bear = Mine(game);
        Rest(game, [.. fish, bear]);
        Turn(game, P1);
        var it = Play(game, "Deepway Navigator", "{W}{U}");
        Assert.Equal((0, true), (fish.Count(x => Tapped(game, x)), Tapped(game, bear)));
        Turn(game, P0);
        game.Emit(new Untapped(bear));
        Declare(game, [.. fish.Take(attackers), bear]);
        Assert.Equal((pts, "2/2"), (PTs(game, fish[0], it), PT(game, bear)));
        Finish(game);
        Assert.Equal(pts, PTs(game, fish[0], it));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, fish[0], it));
    }

    [Fact]
    public void Comforting_Counsel_grows_into_strength()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Comforting Counsel", "{1}{G}");
        Gain(game, 3);
        Gain(game, 3, P1);
        Assert.Equal(1, Counters(game, it, "growth"));
        Count(game, it, "growth", 3);
        Assert.Equal("2/2", PT(game, mine));
        Gain(game, 1);
        Assert.Equal((5, "5/5 2/2"), (Counters(game, it, "growth"), PTs(game, mine, foe)));
    }

    [Fact]
    public void Fili_the_Pathfinder_brings_Dwarves_and_a_story()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Fíli the Pathfinder", "{3}{W}");
        Assert.Equal(("2/2 Red Creature Dwarf", "2/2"), (Made(game), PT(game, it)));
        Cast(game, Creature("Second", type: "Dwarf"));
        Cast(game, Bear);
        Assert.Equal("2/2 Red Creature Dwarf, 2/2 Red Creature Dwarf", Made(game));
        var stones = new[] { Stone(game), Stone(game) };
        Settle(game);
        foreach (var stone in stones) Dies(game, stone);
        Assert.Equal(("3/3 Red Creature Dwarf, 3/3 Red Creature Dwarf", "3/3 2/2"), (Made(game), PTs(game, it, foe)));
    }

    [Fact]
    public void Illustrious_Wanderglyph_makes_Gnomes_and_leads_them_with_the_blessing()
    {
        var game = Start();
        var robot = Put(game, Robot("Robot"), P0);
        var it = Play(game, "Illustrious Wanderglyph", "{4}{W}");
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("1/1 Colorless Artifact Creature Gnome, 1/1 Colorless Artifact Creature Gnome", Made(game));
        var bear = Mine(game);
        Lands(game, 4);
        Settle(game);
        Assert.Equal("2/2 2/2", PTs(game, it, robot));
        Lands(game, 1);
        Settle(game);
        Assert.Equal(("2/2 4/4 2/2", "3/3 Colorless Artifact Creature Gnome, 3/3 Colorless Artifact Creature Gnome"), (PTs(game, it, robot, bear), Made(game)));
    }

    [Theory]
    [InlineData("{G}", 0, "1/1 2/2")]
    [InlineData("{2}{G}{G}{G}", 2, "3/3 4/4")]
    public void Joraga_Warcaller_calls_louder_for_each_kick(string mana, int counters, string pts)
    {
        var game = Start();
        var (elf, bear, foe) = (Mine(game, type: "Elf"), Mine(game), Foe(game, type: "Elf"));
        var it = As(game, "Joraga Warcaller", mana);
        Assert.Equal((counters, pts, "2/2 2/2"), (Counters(game, it), PTs(game, it, elf), PTs(game, bear, foe)));
        Count(game, it, "+1/+1", 1);
        Count(game, it, "charge", 1);
        Assert.Equal($"{3 + counters}/{3 + counters}", PT(game, elf));
    }

    [Fact]
    public void Armament_Master_arms_Kor_for_each_Equipment()
    {
        var game = Start();
        var (kor, bear, foe) = (Mine(game, type: "Kor"), Mine(game), Foe(game, type: "Kor"));
        var it = Play(game, "Armament Master", "{W}{W}");
        Wear(game, "Bonesplitter", bear);
        Wear(game, "Holy Strength", it);
        Assert.Equal("2/2", PT(game, kor));
        Wear(game, "Bonesplitter", it);
        Wear(game, "Leonin Scimitar", it);
        Assert.Equal("6/5 6/6 4/2 2/2", PTs(game, it, kor, bear, foe));
    }

    [Fact]
    public void Sword_of_the_Paruns_sides_with_its_bearer()
    {
        var game = Start(new Do("Mine", says: "tap"));
        var (mine, idle, tired, foe) = (Mine(game), Mine(game), Mine(game), Foe(game));
        var it = Play(game, "Sword of the Paruns", "{4}");
        Rest(game, tired);
        Assert.Equal("2/2", PT(game, mine));
        Pay(game, it, "{3}", "equip {3}");
        Assert.Equal("2/4 2/4 2/2 2/2", PTs(game, mine, idle, tired, foe));
        Pay(game, it, "{3}", "tap or untap");
        Assert.Equal((true, "4/2 2/2 4/2 2/2"), (Tapped(game, mine), PTs(game, mine, idle, tired, foe)));
        game.Emit(new Untapped(mine));
        Assert.Equal("2/4", PT(game, mine));
    }

    [Fact]
    public void Juniper_Order_Advocate_strengthens_green_while_untapped()
    {
        var game = Start();
        var (green, white, foe) = (Mine(game), Mine(game, cost: "{W}"), Foe(game));
        var it = Play(game, "Juniper Order Advocate", "{2}{W}");
        Assert.Equal("3/3 2/2 2/2 1/2", PTs(game, green, white, foe, it));
        Rest(game, it);
        Assert.Equal("2/2", PT(game, green));
    }

    [Fact]
    public void Crescendo_of_War_swells_for_attackers_and_your_blockers()
    {
        var game = Start();
        var (mine, idle, foe) = (Mine(game, 2, 9), Mine(game), Foe(game, 2, 9));
        var it = Play(game, "Crescendo of War", "{3}{W}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "strife"));
        Declare(game, foe);
        Blocks(game, (mine, foe));
        Assert.Equal("3/9 3/9 2/2", PTs(game, mine, foe, idle));
        Strike(game);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "strife"));
        game.Emit(new Untapped(foe));
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Assert.Equal("4/9 2/9 2/2", PTs(game, mine, foe, idle));
    }

    [Fact]
    public void Cid_counts_Artificers_here_and_buried()
    {
        var game = Start();
        var (robot, hero, bear, foe) = (Put(game, Robot("Robot"), P0), Mine(game, type: "Hero"), Mine(game), Put(game, Robot("Theirs"), P1));
        var it = Play(game, "Cid, Timeless Artificer", "{2}{W}{U}");
        Assert.Equal("4/4 3/3 3/3 2/2 2/2", PTs(game, it, robot, hero, bear, foe));
        Grave(game, Creature("Dead", type: "Artificer"));
        Grave(game, Creature("Theirs", type: "Artificer"), P1);
        Mine(game, type: "Artificer");
        Assert.Equal("5/5 5/5 2/2", PTs(game, robot, hero, bear));
        var second = Held(game, "Cid, Timeless Artificer");
        Pay(game, second, "{W}{U}");
        Assert.Equal((Zone.Graveyard, 1, "6/6"), (In(game, second), Hand(game), PT(game, robot)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Arcades_Sabboth_shelters_untapped_creatures_that_do_not_attack(bool kept)
    {
        var game = Start();
        var (mine, tired, guard, foe) = (Mine(game), Mine(game), Mine(game, keywords: "Vigilance"), Foe(game));
        Rest(game, tired);
        var it = Play(game, "Arcades Sabboth", "{2}{G}{G}{W}{W}{U}{U}");
        Assert.Equal(("7/9 2/4 2/2 2/4 2/2", true), (PTs(game, it, mine, tired, guard, foe), Has(game, it, "Flying")));
        Pay(game, it, "{W}");
        Assert.Equal("7/10", PT(game, it));
        Declare(game, guard);
        Assert.Equal((false, "2/2"), (Tapped(game, guard), PT(game, guard)));
        Finish(game);
        Turn(game, P1, Step.Upkeep);
        foreach (var land in kept ? new[] { "Forest", "Plains", "Island" } : ["Forest", "Plains", "Swamp"]) Put(game, land);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(kept ? (Zone.Battlefield, "2/4") : (Zone.Graveyard, "2/2"), (In(game, it), PT(game, mine)));
    }

    [Fact]
    public void Stalwart_Shield_Bearers_shield_the_other_defenders()
    {
        var game = Start();
        var (wall, bear, foe) = (Mine(game, 0, 3, keywords: "Defender"), Mine(game), Foe(game, 0, 3, keywords: "Defender"));
        var it = Play(game, "Stalwart Shield-Bearers", "{1}{W}");
        Assert.Equal(("0/3 0/5 2/2 0/3", true), (PTs(game, it, wall, bear, foe), Has(game, it, "Defender")));
    }

    [Fact]
    public void Crown_of_Convergence_strengthens_those_that_share_a_color_with_the_top_card()
    {
        var game = Start();
        var (green, gold, red, foe) = (Mine(game), Mine(game, cost: "{G}{R}"), Mine(game, cost: "{R}"), Foe(game));
        Top(game, "Divination");
        var robot = Top(game, Robot("Robot"));
        var grey = Put(game, Robot("Grey"), P0);
        var top = Top(game, Creature("Top"));
        Assert.Equal("", Seen(game, top));
        var it = Play(game, "Crown of Convergence", "{2}");
        Assert.Equal(("P0,P1", ""), (Seen(game, top), Seen(game, robot)));
        Assert.Equal("3/3 3/3 2/2 2/2 2/2", PTs(game, green, gold, red, grey, foe));
        Pay(game, it, "{G}{W}");
        Assert.Equal((top, robot, "2/2 2/2"), (game.State.Player(P0).Library[^1], game.State.Player(P0).Library[0], PTs(game, green, grey)));
        Pay(game, it, "{G}{W}");
        Assert.Equal("2/2 2/2", PTs(game, green, grey));
    }

    [Fact]
    public void Time_of_Heroes_favors_the_leveled()
    {
        var game = Start();
        var (escort, mine, foe) = (Put(game, "Caravan Escort"), Mine(game), Foe(game));
        Play(game, "Time of Heroes", "{1}{W}");
        Assert.Equal("1/1", PT(game, escort));
        Pay(game, escort, "{2}");
        Count(game, mine, "charge", 1);
        Count(game, foe, "level", 1);
        Assert.Equal("4/4 2/2 2/2", PTs(game, escort, mine, foe));
        Count(game, mine, "level", 3);
        Assert.Equal("4/4", PT(game, mine));
    }

    [Fact]
    public void One_Eyed_Scarecrow_scares_the_fliers_of_the_opponent()
    {
        var game = Start();
        var (mine, foe, walker) = (Mine(game, keywords: "Flying"), Foe(game, keywords: "Flying"), Foe(game));
        var it = Play(game, "One-Eyed Scarecrow", "{3}");
        Assert.Equal(("2/3 2/2 1/2 2/2", true), (PTs(game, it, mine, foe, walker), Has(game, it, "Defender")));
    }

    [Fact]
    public void Plague_Engineer_sickens_a_type_of_the_opponent()
    {
        var game = Start(new Do(says: "Bear"));
        var (mine, foe, small, elf) = (Mine(game), Foe(game), Foe(game, 1, 1), Foe(game, type: "Elf"));
        var it = Play(game, "Plague Engineer", "{2}{B}");
        Assert.Equal((true, "2/2 1/1 2/2", Zone.Graveyard), (Has(game, it, "Deathtouch"), PTs(game, mine, foe, elf), In(game, small)));
    }

    [Fact]
    public void Kaervek_the_Spiteful_withers_every_other_creature()
    {
        var game = Start();
        var (mine, foe, small) = (Mine(game), Foe(game, 3, 3), Foe(game, 1, 1));
        var it = Play(game, "Kaervek, the Spiteful", "{2}{B}{B}");
        Assert.Equal(("3/2 1/1 2/2", Zone.Graveyard), (PTs(game, it, mine, foe), In(game, small)));
    }

    [Fact]
    public void Earth_Surge_lifts_lands_that_are_creatures()
    {
        var game = Start();
        var (mine, foe, bear, forest) = (Put(game, "Dryad Arbor"), Put(game, "Dryad Arbor", P1), Mine(game), Put(game, "Forest"));
        Rest(game, mine, forest);
        Play(game, "Earth Surge", "{3}{G}");
        Assert.Equal(("3/3 3/3 2/2", false), (PTs(game, mine, foe, bear), Now(game, forest).IsCreature));
    }

    [Theory]
    [InlineData("Hearthhull, the Worldseed", 7, 8)]
    [InlineData("Inspirit, Flagship Vessel", 7, 8)]
    [InlineData("The Seriema", 6, 7)]
    public void A_Spacecrafts_box_holds_all_that_is_written_in_it(string name, int less, int enough)
    {
        var game = Start();
        var it = Put(game, name);
        Settle(game);
        var (hero, stone, land) = (Put(game, Legend("Hero"), P0), Stone(game), Put(game, "Forest"));
        Rest(game, hero);
        Count(game, it, "charge", less);
        for (var i = 0; i < 2; i++)
        {
            var holds = name switch
            {
                "The Seriema" => Has(game, hero, "Indestructible"),
                "Inspirit, Flagship Vessel" => Has(game, stone, "Indestructible"),
                _ => Loses(),
            };
            Assert.Equal((i == 1, i == 1), (holds, Has(game, it, "Flying")));
            Count(game, it, "charge", enough - less);
        }

        bool Loses()
        {
            var before = Life(game, P1);
            game.Sacrifice(P0, land);
            Settle(game);
            land = Put(game, "Forest");
            return Life(game, P1) == before - 2;
        }
    }

    [Fact]
    public void Elfhame_Druid_pays_more_for_a_spell_that_is_kicked()
    {
        var game = Start();
        var druid = Put(game, "Elfhame Druid");
        var pummeler = Held(game, Body("Bear", cost: "{G}{G}"));
        Assert.False(Playable(game, pummeler));
        var primarch = Held(game, "Kavu Primarch");
        Lands(game, 6, "Island");
        Rest(game, druid);
        Assert.False(Playable(game, primarch));
        game.Emit(new Untapped(druid));
        As(game, primarch, "");
        Assert.Equal((4, true), (Counters(game, primarch), Tapped(game, druid)));
    }

    [Theory]
    [InlineData("Ancient Ziggurat", 6, 2)]
    [InlineData("Ancient Ziggurat", 5, 0)]
    public void Mana_for_creature_spells_pays_for_their_kicker(string land, int islands, int counters)
    {
        var game = Start();
        Put(game, land);
        Lands(game, islands, "Island");
        var drake = As(game, "Academy Drake", "");
        Assert.Equal(counters, Counters(game, drake));
    }

    [Fact]
    public void Kavu_Primarch_is_kicked_by_convoke()
    {
        var game = Start();
        for (var i = 0; i < 8; i++) Mine(game);
        var it = As(game, "Kavu Primarch", "");
        Assert.Equal((4, 8), (Counters(game, it), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData("Skittish Kavu", "{G}", "2/2")]
    [InlineData("Skittish Kavu", "{U}", "1/1")]
    [InlineData("Vexing Beetle", "{G}", "3/3")]
    [InlineData("Vexing Beetle", null, "6/6")]
    public void No_opponent_controls_what_holds_them_back(string name, string cost, string pt)
    {
        var game = Start();
        Mine(game, cost: "{W}{U}");
        if (cost is not null) Foe(game, cost: cost);
        Assert.Equal(pt, PT(game, Put(game, name)));
    }

    [Theory]
    [InlineData("Palladia-Mors, the Ruiner")]
    [InlineData("Ratonhnhaké꞉ton")]
    public void Those_that_have_dealt_damage_stay_exposed(string name)
    {
        var game = Start();
        var it = Put(game, name);
        Settle(game);
        Assert.True(Has(game, it, "Hexproof"));
        Hit(game, it, P1, 1);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Has(game, it, "Hexproof"));
    }

    [Fact]
    public void Depala_strengthens_a_Vehicle_as_it_becomes_a_creature()
    {
        var game = Start();
        var (copter, idle) = (Put(game, "Smuggler's Copter"), Put(game, "Smuggler's Copter"));
        Put(game, "Depala, Pilot Exemplar");
        var crew = Mine(game, type: "Dwarf");
        Pay(game, copter, "");
        Assert.Equal(("4/4", "3/3", "3/3"), (PT(game, copter), PT(game, crew), PT(game, idle)));
    }

    [Theory]
    [InlineData("Forest", false)]
    [InlineData("Shock", false)]
    [InlineData("Bonesplitter", true)]
    public void Six_lets_permanent_cards_be_cast_with_retrace_in_your_turn(string name, bool retraced)
    {
        var game = Start();
        Put(game, "Six");
        var card = Grave(game, name);
        Held(game, "Island");
        Assert.Equal(retraced, For(game, card, "{R}", RetraceWay));
        if (!retraced) return;
        As(game, card, "{1}", RetraceWay);
        Assert.Equal((Zone.Battlefield, 0), (In(game, card), Hand(game)));
    }
}
