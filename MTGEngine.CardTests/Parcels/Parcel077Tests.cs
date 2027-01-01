using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 077: triggers that do one thing and then another: exile and return, choose and then act, "then if …", "otherwise …".</summary>
public sealed class Parcel077Tests : CardPlay
{
    /// <summary>Answers each choice of targets with a list of its own ("A;B|C"), the last one from then on.</summary>
    sealed class Picks(string wants) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants.Split(';'));

        public Do Rest { get; } = new(wants.Split(';')[^1], few: true);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets && _wants.Count > 0 ? new Do(_wants.Dequeue(), few: true).Decide(state, decision) : Rest.Decide(state, decision);
    }

    static Game Start(Picks picks)
    {
        var second = new Do();
        var game = Start((IDecisionMaker)picks, second);
        _agents.AddOrUpdate(game, [picks.Rest, second]);
        return game;
    }

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    /// <summary>A creature of the other player's that I control.</summary>
    static ObjectId Stolen(Game game, int power = 2, int toughness = 2, string name = "Stolen", string type = "Bear")
    {
        var id = Foe(game, power, toughness, name, type);
        Steal(game, id, P0);
        return id;
    }

    static void Steal(Game game, ObjectId id, PlayerId by)
    {
        game.Emit(new ControlChanged(id, by));
        game.Emit(new SummoningSicknessCleared(by));
    }

    static ObjectId Token(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card with { IsToken = true }, of ?? P0);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static CardDefinition Trick(string name = "Trick", string cost = "{1}{R}", string type = "Sorcery") =>
        Thing(name, cost, type) with { Power = null, Toughness = null };

    /// <summary>An artifact that does nothing, and pays for nothing.</summary>
    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone", string cost = "{2}") => Put(game, Thing(name, cost, "Artifact"), owner ?? P0);

    static void Stones(Game game, int count, PlayerId? owner = null)
    {
        for (var i = 0; i < count; i++) Stone(game, owner, "Stone" + i);
    }

    /// <summary>Tapped lands: they count, and pay for nothing.</summary>
    static void Lands(Game game, int count, PlayerId? owner = null)
    {
        for (var i = 0; i < count; i++) game.Emit(new Tapped(Put(game, "Forest", owner)));
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    /// <summary>"2 1/1 Red Creature Human, Flying, tapped": the tokens of a player.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of)
        .GroupBy(x => string.Join(", ", new[] { Looks(game, x.Id) }.Concat(Now(game, x.Id).Keywords.Order()).Append(x.Tapped ? "tapped" : "").Where(k => k != "")))
        .Select(x => $"{x.Count()} {x.Key}").Order());

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static bool Attacking(Game game, ObjectId id) => game.State.Object(id).Attacking;

    static string Scried(Game game, bool surveil = false) => string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == P0).Select(x => x.Top.Count + x.Bottom.Count));

    static int Milled(Game game, PlayerId? of = null) => game.Log.OfType<Milled>().Count(x => x.Player == (of ?? P0));

    static List<ObjectId> Library(Game game, PlayerId of, int count) => [.. game.State.Player(of).Library.Take(count)];

    static void Empty(Game game, int left = 0) { foreach (var id in game.P0().Library.Skip(left).ToList()) game.MoveToZone(id, Zone.Exile); }

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Combat(game, step, []);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved.</summary>
    static void Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
    }

    static void Finish(Game game, ObjectId[] attackers, params (ObjectId, ObjectId)[] blocks)
    {
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat }) Combat(game, step, attackers, blocks);
        game.Emit(new CombatEnded());
    }

    /// <summary>A step begins, and what triggered still waits on the stack.</summary>
    static void Waits(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
    }

    /// <summary>Casts a card for all the mana given, the ordinary way or as <paramref name="how"/> says.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, string how = null, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == card && Game.AlternativeName(x.Alternative) == how), who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle)
            Settle(game);
        game.Emit(new SummoningSicknessCleared(who));
        return card;
    }

    static ObjectId Spend(Game game, CardDefinition card, string mana, string how = null, PlayerId? by = null, bool settle = true) =>
        Spend(game, Put(game, card, by ?? P0, Zone.Hand), mana, how, by, settle);

    static bool CanSpend(Game game, ObjectId card, string mana, string how = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        return game.LegalActions(who).OfType<CastSpell>().Any(x => x.Card == card && Game.AlternativeName(x.Alternative) == how);
    }

    /// <summary>A counter on each: whatever is exiled and returned has lost it.</summary>
    static void Mark(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new CountersChanged(id, "charge", 1));
    }

    /// <summary>"P0,P1": who controls each now, with a star where it left and came back since it was marked.</summary>
    static string Back(Game game, params ObjectId[] ids) =>
        string.Join(",", ids.Select(x => In(game, x) != Zone.Battlefield ? In(game, x).ToString() : $"P{Whose(game, x).Value}{(Counters(game, x, "charge") == 0 ? "*" : "")}"));

    static void Give(Game game, ObjectId id, PlayerId? whose = null)
    {
        Assert.True(game.Sacrifice(whose ?? P0, id));
        Settle(game);
    }

    static void Gain(Game game, int life)
    {
        game.ChangeLife(P0, life, "a play");
        Settle(game);
    }

    static void Lives(Game game, int mine, int? theirs = null)
    {
        game.Emit(new LifeChanged(P0, mine - Life(game), "a play"));
        if (theirs is { } life) game.Emit(new LifeChanged(P1, life - Life(game, P1), "a play"));
    }

    static ObjectId Wear(Game game, ObjectId it, ObjectId on)
    {
        game.Emit(new Attached(it, on));
        Settle(game);
        return it;
    }

    static ObjectId Gear(Game game, ObjectId on, string name = "Gear") =>
        Wear(game, Put(game, Thing(name, "{1}", "Artifact") with { Subtypes = ["Equipment"] }, P0), on);

    // Exile and return

    [Theory]
    [InlineData("Mine", true, "P0*,P0")]
    [InlineData("Stolen", true, "P0,P1*")]
    [InlineData("Mine", false, "P0,P0")]
    public void Felidar_Guardian_returns_another_permanent_to_its_owner(string which, bool yes, string after)
    {
        var game = Start(new Do("Foe|Felidar Guardian|" + which, yes: yes));
        var (mine, stolen, foe) = (Stone(game, name: "Mine"), Stolen(game), Foe(game));
        Mark(game, mine, stolen, foe);
        Play(game, "Felidar Guardian", "{3}{W}");
        Assert.Equal((after, "P1"), (Back(game, mine, stolen), Back(game, foe)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(4, true)]
    public void Thassa_Deep_Dwelling_is_a_creature_by_devotion_and_taps_and_returns_others(int pips, bool creature)
    {
        var game = Start(new Do("Thassa, Deep-Dwelling|Stolen"));
        for (var i = 0; i < pips; i++) Put(game, Thing("Pip" + i, "{U}", "Enchantment"), P0);
        var (stolen, foe) = (Stolen(game), Foe(game));
        Mark(game, stolen, foe);
        var it = Play(game, "Thassa, Deep-Dwelling", "{3}{U}");
        Assert.Equal((creature, true), (Now(game, it).IsCreature, Has(game, it, "Indestructible")));
        Mark(game, it);
        Pay(game, it, "{3}{U}");
        Assert.Equal((true, false), (Tapped(game, stolen), Tapped(game, it)));
        Begin(game, Step.End, P1);
        Assert.Equal("P0", Back(game, stolen));
        Begin(game, Step.End);
        Assert.Equal(("P0*,P1,P0", false), (Back(game, stolen, foe, it), Tapped(game, stolen)));
    }

    [Theory]
    [InlineData(true, "P0*")]
    [InlineData(false, "P0")]
    public void Conjurers_Closet_keeps_what_it_returns(bool yes, string after)
    {
        var game = Start(new Do("Foe|Stone|Stolen", yes: yes));
        var (stolen, foe, stone) = (Stolen(game), Foe(game), Stone(game));
        Mark(game, stolen, foe, stone);
        Play(game, "Conjurer's Closet", "{5}");
        Begin(game, Step.End, P1);
        Assert.Equal("P0", Back(game, stolen));
        Begin(game, Step.End);
        Assert.Equal((after, "P1,P0"), (Back(game, stolen), Back(game, foe, stone)));
    }

    [Theory]
    [InlineData(true, "P0,P0*")]
    [InlineData(false, "P0,P0")]
    public void Restoration_Angel_returns_a_creature_that_is_no_Angel(bool yes, string after)
    {
        var game = Start(new Do("Foe|Angel|Restoration Angel|Stolen", yes: yes));
        var (angel, stolen, foe) = (Mine(game, name: "Angel", type: "Angel"), Stolen(game), Foe(game));
        Mark(game, angel, stolen, foe);
        Turn(game, P1);
        var it = Play(game, "Restoration Angel", "{3}{W}");
        Assert.Equal((after, "P1"), (Back(game, angel, stolen), Back(game, foe)));
        Assert.True(Has(game, it, "Flash") && Has(game, it, "Flying"));
    }

    [Fact]
    public void The_Neutrinos_bring_back_a_creature_you_own_attacking()
    {
        var game = Start(new Do("Stolen|Foe|Lent"));
        var (lent, stolen) = (Mine(game, 2, 2, "Lent"), Stolen(game));
        Steal(game, lent, P1);
        Mark(game, lent, stolen);
        var it = Play(game, "The Neutrinos", "{2}{R}{W}");
        Foe(game); Settle(game);
        Assert.Equal(("2/4", true), (PT(game, it), Has(game, it, "Flying")));
        Declare(game, it);
        Assert.Equal(("P0*,P0", true, true, "3/4"), (Back(game, lent, stolen), Attacking(game, lent), Tapped(game, lent), PT(game, it)));
        Finish(game, [it]);
        Assert.Equal(15, Life(game, P1));
        Turn(game, P1);
        Assert.Equal(("2/4", P0), (PT(game, it), Whose(game, lent)));
    }

    [Theory]
    [InlineData("A|B|C|D", "P0*,P0*,P0*,P0", 3)]
    [InlineData("Stolen|A", "P0*,P0,P0,P0", 1)]
    public void Gandalf_Shadows_Foe_returns_lands_tapped_and_counts_them(string wants, string after, int landfalls)
    {
        var game = Start(new Do("Foe|" + wants, few: true));
        ObjectId Land(string name, PlayerId? of = null) => Put(game, Named("Forest") with { Name = name }, of ?? P0);
        var (a, b, c, d) = (Land("A"), Land("B"), Land("C"), Land("D"));
        var (theirs, stolen) = (Land("Foe", P1), Land("Stolen", P1));
        Steal(game, stolen, P0);
        Mark(game, a, b, c, d, theirs, stolen);
        foreach (var x in game.State.Battlefield.ToList()) game.Emit(new Tapped(x.Id));
        var it = Cast(game, "Gandalf, Shadow's Foe");
        Assert.Equal((after, landfalls, landfalls, true), (Back(game, a, b, c, d), Counters(game, it), Hand(game), Tapped(game, a)));
        Assert.Equal(("P1", wants[0] == 'S' ? "P1*" : "P0", true), (Back(game, theirs), Back(game, stolen), Has(game, it, "Vigilance")));
        Put(game, "Forest", P1); Settle(game);
        PlayLand(game, "Forest");
        Assert.Equal((landfalls + 1, landfalls + 1), (Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Gandalf_costs_seven() => Play(Start(), "Gandalf, Shadow's Foe", "{5}{U}{U}");

    [Fact]
    public void Zask_plays_lands_and_Insects_from_the_graveyard()
    {
        var game = Start();
        var (land, bug, bear, other) = (Grave(game, Named("Forest")), Grave(game, Body("Bug", type: "Insect")), Grave(game, Body("Bear")), Grave(game, Named("Forest")));
        var theirs = Grave(game, Body("Their Bug", type: "Insect"), P1);
        Assert.False(CanCast(game, land) || CanCast(game, bug));
        Play(game, "Zask, Skittering Swarmlord", "{3}{G}{G}");
        Assert.True(CanCast(game, land) && CanCast(game, bug));
        Assert.False(CanCast(game, bear) || CanCast(game, theirs));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        Spend(game, bug, "{1}{G}");
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, false), (In(game, land), In(game, bug), CanCast(game, other)));
    }

    [Theory]
    [InlineData("mine", 2)]
    [InlineData("stolen", 2)]
    [InlineData("bear", 0)]
    [InlineData("theirs", 0)]
    public void Zask_puts_a_dead_Insect_under_its_owners_library_and_mills(string which, int milled)
    {
        var game = Start();
        Play(game, "Zask, Skittering Swarmlord", "{3}{G}{G}");
        var bug = which == "mine" ? Mine(game, type: "Insect") : which == "bear" ? Mine(game) : which == "stolen" ? Stolen(game, type: "Insect") : Foe(game, type: "Insect");
        Dies(game, bug);
        Assert.Equal((milled, 0), (Milled(game), Milled(game, P1)));
        if (milled > 0) Assert.Equal(bug, game.State.Player(which == "mine" ? P0 : P1).Library[^1]);
        else Assert.Equal(Zone.Graveyard, In(game, bug));
    }

    [Theory]
    [InlineData("{1}{G}")]
    [InlineData("{1}{B}")]
    public void Zask_sharpens_an_Insect(string mana)
    {
        var game = Start(new Do("Foe|Bug"));
        Foe(game);
        var (it, bug) = (Put(game, "Zask, Skittering Swarmlord"), Foe(game, name: "Bug", type: "Insect"));
        Pay(game, it, mana);
        Assert.Equal(("3/2", true), (PT(game, bug), Has(game, bug, "Deathtouch")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, bug), Has(game, bug, "Deathtouch")));
    }

    [Fact]
    public void Oji_returns_a_creature_at_your_second_spell()
    {
        var game = Start(new Do("Foe|Stolen", few: true));
        var (stolen, foe) = (Stolen(game), Foe(game));
        Play(game, "Oji, the Exquisite Blade", "{2}{W}{U}");
        Assert.Equal((22, "2"), (Life(game), Scried(game)));
        Mark(game, stolen, foe);
        Cast(game, Trick(type: "Instant"), P1);
        Assert.Equal("P0", Back(game, stolen));
        Cast(game, Trick());
        Assert.Equal("P1*,P1", Back(game, stolen, foe));
        Steal(game, stolen, P0);
        Mark(game, stolen);
        Cast(game, Trick());
        Assert.Equal("P0", Back(game, stolen));
    }

    [Theory]
    [InlineData("Relic|Mine", "P0*,P0*,P0")]
    [InlineData("Relic|Stolen", "P0*,P0,P1*")]
    [InlineData("Stolen", "P0,P0,P1*")]
    public void Don_and_Leo_return_an_artifact_and_a_creature(string wants, string after)
    {
        var game = Start(new Do("Foe|Theirs|" + wants, few: true));
        var (relic, mine, stolen) = (Stone(game, name: "Relic"), Mine(game), Stolen(game));
        var (foe, theirs) = (Foe(game), Stone(game, P1, "Theirs"));
        Mark(game, relic, mine, stolen, foe, theirs);
        var it = Play(game, "Don & Leo, Problem Solvers", "{3}{W}{U}");
        Assert.True(Has(game, it, "Vigilance"));
        Begin(game, Step.End, P1);
        Assert.Equal("P0,P0,P0", Back(game, relic, mine, stolen));
        Begin(game, Step.End);
        Assert.Equal((after, "P1,P1"), (Back(game, relic, mine, stolen), Back(game, foe, theirs)));
    }

    [Fact]
    public void Gossips_Talent_gains_its_levels()
    {
        var game = Start(new Do("Big|Small", few: true));
        var it = Play(game, "Gossip's Talent", "{1}{U}");
        var (small, big, foe) = (Mine(game, 3, 9, "Small"), Mine(game, 4, 9, "Big"), Foe(game, 0, 9));
        Settle(game);
        Assert.Equal("1,1", Scried(game, surveil: true));
        Fight(game, [small, big], (foe, small));
        Assert.Equal(16, Life(game, P1));
        Assert.False(Offered(game, it, "{3}{U}", "level 3"));
        game.Emit(new Untapped(small)); game.Emit(new Untapped(big));
        OnlyAsASorcery(game, it, "{1}{U}", "level 2");
        Pay(game, it, "{1}{U}", "level 2");
        Fight(game, [small, big], (foe, small));
        Assert.Equal(9, Life(game, P1));
        game.Emit(new Untapped(small));
        Mark(game, small);
        game.Emit(new StepBegan(Step.Main2, P0));
        Pay(game, it, "{3}{U}", "level 3");
        Combat(game, Step.Main2, []);
        Fight(game, [small]);
        Assert.Equal((6, "P0*"), (Life(game, P1), Back(game, small)));
    }

    [Theory]
    [InlineData(true, "P1*")]
    [InlineData(false, "P0")]
    public void Gossips_Talent_may_return_what_hit_to_its_owner(bool yes, string after)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Gossip's Talent");
        Pay(game, it, "{1}{U}", "level 2");
        Pay(game, it, "{3}{U}", "level 3");
        var (stolen, foe) = (Stolen(game), Foe(game));
        Mark(game, stolen, foe);
        Fight(game, [stolen]);
        Assert.Equal(after, Back(game, stolen));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((18, "P1"), (Life(game), Back(game, foe)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Journey_to_Eternity_returns_the_creature_and_turns_into_Atzal(bool stolen)
    {
        var game = Start(new Do("Foe|Mine|Stolen"));
        Foe(game);
        var creature = stolen ? Stolen(game) : Mine(game);
        var it = Play(game, "Journey to Eternity // Atzal, Cave of Eternity", "{1}{B}{G}");
        Assert.Equal(creature, game.State.Object(it).AttachedTo);
        Mark(game, creature);
        Dies(game, creature);
        Assert.Equal(("P0*,P0*", true), (Back(game, creature, it), Now(game, it).Types.Contains("Land")));
        Assert.Equal("BGRUW", TapsFor(game, it));
    }

    [Fact]
    public void Atzal_returns_a_creature_card_from_your_graveyard()
    {
        var game = Start(new Do("Theirs|Spent|Dead"));
        var it = Put(game, "Journey to Eternity // Atzal, Cave of Eternity");
        game.Emit(new Attached(it, Mine(game)));
        Dies(game, game.Find("Mine").Id);
        game.Emit(new Tapped(it));
        var (theirs, spent, dead) = (Grave(game, Body("Theirs"), P1), Grave(game, Trick("Spent")), Grave(game, Body("Dead")));
        game.Emit(new Untapped(it));
        Mana(game, 2);
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("graveyard")), P0);
        Assert.Equal((true, 5), (Tapped(game, it), game.P0().Pool.Total));
        Settle(game);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, theirs, spent, dead));
        Assert.Equal(P0, Whose(game, dead));
    }

    [Fact]
    public void Meneldor_brings_home_a_creature_you_own()
    {
        var game = Start(new Do("Stolen|Foe|Lent"));
        var it = Play(game, "Meneldor, Swift Savior", "{3}{U}");
        var (lent, stolen, foe) = (Mine(game, name: "Lent"), Stolen(game), Foe(game));
        Steal(game, lent, P1);
        Mark(game, lent, stolen, foe);
        Hit(game, it, P1, 3, combat: false);
        Assert.Equal("P1", Back(game, lent));
        Fight(game, [it], (foe, it));
        Assert.Equal(("P0*,P0,P1", 14), (Back(game, lent, stolen, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Jecht_may_come_back_as_Braskas_Final_Aeon(bool stolen, bool yes)
    {
        var game = Start(new Do(yes: yes), new Do("Weak|Weaker"));
        ObjectId it;
        if (stolen)
        {
            it = Put(game, "Jecht, Reluctant Guardian // Braska's Final Aeon", P1);
            Steal(game, it, P0);
        }
        else it = Play(game, "Jecht, Reluctant Guardian // Braska's Final Aeon", "{3}{B}");
        Assert.True(Has(game, it, "Menace"));
        for (var i = 0; i < 2; i++) { Held(game, Body("Mine" + i)); Held(game, Body("Theirs" + i), P1); }
        Fight(game, [it]);
        if (!yes)
        {
            Assert.Equal(("4/3", 2, 2), (PT(game, it), Hand(game), Hand(game, P1)));
            return;
        }
        var owner = stolen ? P1 : P0;
        Assert.Equal((owner, "7/7", true, 1), (Whose(game, it), PT(game, it), Has(game, it, "Menace"), Counters(game, it, "lore")));
        Assert.Equal(stolen ? (1, 3) : (3, 1), (Hand(game), Hand(game, P1)));
        if (stolen) return;
        Turn(game, P0, Step.Main1);
        Assert.Equal((2, 4, 0), (Counters(game, it, "lore"), Hand(game), Hand(game, P1)));
        var (weak, weaker, strong, mine) = (Foe(game, name: "Weak"), Foe(game, name: "Weaker"), Foe(game, name: "Strong"), Mine(game));
        Turn(game, P0, Step.Main1);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield,Graveyard", Zones(game, weak, weaker, strong, mine, it));
    }

    [Fact]
    public void Conquerors_Galleon_lands_after_its_attack()
    {
        var game = Start(new Do("Theirs|Buried"));
        var it = Play(game, "Conqueror's Galleon // Conqueror's Foothold", "{4}");
        var small = Mine(game, 3, 3, "Small");
        Assert.False(Offered(game, it, "", "crew"));
        Dies(game, small);
        var crew = Mine(game, 4, 4, "Crew");
        Pay(game, it, "", "crew");
        Assert.Equal((true, "2/10"), (Tapped(game, crew), PT(game, it)));
        Mark(game, it);
        Declare(game, it);
        Combat(game, Step.DeclareBlockers, [it]);
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal((18, "P0"), (Life(game, P1), Back(game, it)));
        Combat(game, Step.EndCombat, []);
        Assert.Equal(("P0*", true), (Back(game, it), Now(game, it).Types.Contains("Land")));
        Pay(game, it, "{4}{T}", "{4}");
        Assert.Equal(1, Hand(game));
        game.Emit(new Untapped(it));
        Assert.Equal("C", TapsFor(game, it));
    }

    [Theory]
    [InlineData("{2}{T}", "then discard", 0, "Graveyard")]
    [InlineData("{6}{T}", "return", 1, "Hand")]
    public void Conquerors_Foothold_has_more_to_offer(string mana, string text, int hand, string buried)
    {
        var game = Start(new Do("Theirs|Buried"));
        var it = Put(game, "Conqueror's Galleon // Conqueror's Foothold");
        game.Emit(new Transformed(it));
        var (mine, theirs) = (Grave(game, Trick("Buried")), Grave(game, Trick("Theirs"), P1));
        Pay(game, it, mana, text);
        Assert.Equal((hand, buried, "Graveyard"), (Hand(game), Zones(game, mine), Zones(game, theirs)));
        Assert.Equal(text == "return" ? 40 : 39, Library(game));
    }

    [Theory]
    [InlineData("alone", 22, 18, Zone.Hand)]
    [InlineData("with another", 20, 20, Zone.Battlefield)]
    [InlineData("dead", 20, 20, Zone.Graveyard)]
    public void Bob_runs_home_when_he_attacks_alone(string how, int mine, int theirs, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Bob, Reluctant HYDRA Agent", "{1}{B}");
        var other = Mine(game);
        if (how != "dead")
        {
            Declare(game, how == "alone" ? [it] : [it, other]);
            Assert.Equal(($"{mine}:{theirs}", zone), (Lives(game), In(game, it)));
            return;
        }
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        Dies(game, it);
        Assert.Equal(($"{mine}:{theirs}", zone), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Nurgles_Rot_comes_back_and_leaves_a_Plaguebearer()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Nurgle's Rot", "{B}");
        Assert.Equal(foe, game.State.Object(it).AttachedTo);
        Dies(game, mine);
        Assert.Equal("", Made(game));
        Dies(game, foe);
        Assert.Equal((Zone.Hand, "1 1/3 Black Creature Demon", "Plaguebearer of Nurgle"), (In(game, it), Made(game), Tokens(game)[0].Card.Name));
    }

    [Theory]
    [InlineData("combat", Zone.Graveyard, true)]
    [InlineData("planeswalker", Zone.Graveyard, true)]
    [InlineData("ping", Zone.Battlefield, false)]
    [InlineData("battlefield", Zone.Battlefield, false)]
    [InlineData("gone", Zone.Hand, false)]
    public void Vengeful_Pharaoh_strikes_from_the_graveyard(string how, Zone foeIn, bool top)
    {
        var game = Start(new Do("Idle|Foe"));
        var it = how == "battlefield" ? Play(game, "Vengeful Pharaoh", "{2}{B}{B}{B}") : Grave(game, Named("Vengeful Pharaoh"));
        var jace = Put(game, "Jace Beleren"); Settle(game);
        var (foe, other, idle) = (Foe(game), Foe(game, name: "Other"), Foe(game, name: "Idle"));
        Turn(game, P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        var at = how == "planeswalker" ? TargetRef.Of(jace) : TargetRef.Of(P0);
        game.Emit(new AttackersDeclared(P1, [foe, other], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foe, at).Add(other, at)));
        if (how == "ping") Hit(game, foe, P0, 1, combat: false);
        else if (how == "gone")
        {
            game.DealDamage(foe, TargetRef.Of(P0), 2, true);
            game.CheckStateAndTriggers();
            game.MoveToZone(foe, Zone.Hand);
            Settle(game);
        }
        else Clash(game);
        Assert.Equal((foeIn, Zone.Battlefield, Zone.Battlefield), (In(game, foe), In(game, other), In(game, idle)));
        Assert.Equal(top, game.P0().Library[0] == it);
        if (!top) Assert.Equal(how == "battlefield" ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (how == "battlefield") Assert.True(Has(game, it, "Deathtouch"));
    }

    // Hands and choices

    [Theory]
    [InlineData("Blue", "Battlefield,Hand,Battlefield")]
    [InlineData("Doomsday Specter", "Hand,Battlefield,Battlefield")]
    public void Doomsday_Specter_returns_a_blue_or_black_creature_as_it_enters(string wants, string zones)
    {
        var game = Start(new Do("Green|Foe|Relic|" + wants));
        var (blue, green) = (Mine(game, name: "Blue", cost: "{1}{U}"), Mine(game, name: "Green"));
        Foe(game, cost: "{U}"); Put(game, Thing("Relic", "{U}", "Artifact"), P0);
        var it = Play(game, "Doomsday Specter", "{2}{U}{B}");
        Assert.Equal(zones, Zones(game, it, blue, green));
    }

    static (ObjectId First, ObjectId Land, ObjectId Pick) TheirHand(Game game) =>
        (Held(game, Body("First"), P1), Held(game, Named("Island"), P1), Held(game, Body("Pick"), P1));

    [Theory]
    [InlineData("Doomsday Specter", "Pick", "Hand,Hand,Graveyard", true)]
    [InlineData("Doomsday Specter", "Island", "Hand,Graveyard,Hand", false)]
    [InlineData("Ghastlord of Fugue", "Pick", "Hand,Hand,Exile", true)]
    [InlineData("Ghastlord of Fugue", "Island", "Hand,Exile,Hand", false)]
    public void A_specter_takes_the_card_you_choose_as_it_hits(string card, string wants, string zones, bool ping)
    {
        var game = Start(new Do(wants + "|Blue"), new Do("First"));
        var (first, land, pick) = TheirHand(game);
        Mine(game, name: "Blue", cost: "{U}");
        var mine = Held(game, Body("Pick"));
        var foe = Foe(game, 0, 9);
        var it = Enter(game, card);
        if (ping)
        {
            Hit(game, it, P1, 1, combat: false);
            Assert.Equal("Hand,Hand,Hand", Zones(game, first, land, pick));
        }
        Fight(game, [it], (foe, it));
        Assert.Equal((zones, Zone.Hand), (Zones(game, first, land, pick), In(game, mine)));
    }

    [Fact]
    public void Ghastlord_of_Fugue_costs_five_of_blue_or_black()
    {
        var game = Start();
        var it = Play(game, "Ghastlord of Fugue", "{U}{U}{B}{B}{U}");
        Fight(game, [it], (Foe(game, 0, 9), it));
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(false, Zone.Battlefield)]
    [InlineData(true, Zone.Graveyard)]
    public void Grief_takes_a_nonland_card_cast_or_evoked(bool evoked, Zone zone)
    {
        var game = Start(new Do("Island|White|Pitch|Pick"), new Do("First"));
        var (first, land, pick) = TheirHand(game);
        var (white, pitch) = (Held(game, Body("White", cost: "{W}")), Held(game, Body("Pitch", cost: "{B}")));
        var it = evoked ? Spend(game, Named("Grief"), "", "with evoke") : Play(game, "Grief", "{2}{B}{B}");
        Assert.Equal(("Hand,Hand,Graveyard", zone), (Zones(game, first, land, pick), In(game, it)));
        Assert.Equal((Zone.Hand, evoked ? Zone.Exile : Zone.Hand, true), (In(game, white), In(game, pitch), Has(game, it, "Menace") || evoked));
    }

    [Theory]
    [InlineData("Mesmeric Fiend", false, "Exile", "Hand")]
    [InlineData("Mesmeric Fiend", true, "Exile", "Exile")]
    [InlineData("Brain Maggot", false, "Exile", "Hand")]
    [InlineData("Brain Maggot", true, "Hand", "Hand")]
    public void A_fiend_holds_a_card_until_it_leaves(string card, bool gone, string held, string after)
    {
        var game = Start(new Do("Island|Pick"), new Do("First"));
        var (first, land, pick) = TheirHand(game);
        if (!gone)
        {
            var it = Play(game, card, "{1}{B}");
            Assert.Equal($"Hand,Hand,{held}", Zones(game, first, land, pick));
            Dies(game, it);
        }
        else
        {
            var it = Cast(game, card, settle: false);
            ResolveTop(game);
            game.MoveToZone(it, Zone.Graveyard);
            Settle(game);
        }
        Assert.Equal($"Hand,Hand,{after}", Zones(game, first, land, pick));
    }

    [Fact]
    public void Wormfang_Crab_has_an_opponent_choose_what_it_swallows()
    {
        var game = Start(new Do("Mine"), new Do("Wormfang Crab|Foe|Stolen"));
        var (mine, stolen, foe) = (Mine(game), Stolen(game), Foe(game, 0, 9));
        var it = Play(game, "Wormfang Crab", "{3}{U}");
        Assert.Equal("Battlefield,Exile,Battlefield,Battlefield", Zones(game, mine, stolen, foe, it));
        Fight(game, [it], (foe, it));
        Assert.Equal(17, Life(game, P1));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, stolen), Whose(game, stolen)));
    }

    [Fact]
    public void Eye_of_Doom_destroys_what_each_player_marked()
    {
        var game = Start(new Do("Forest|Foe"), new Do("Forest|Mine"));
        Put(game, "Forest");
        game.Emit(new Tapped(game.Find("Forest", Zone.Battlefield).Id));
        var (mine, foe, rest) = (Mine(game), Stone(game, P1, "Foe"), Foe(game, name: "Rest"));
        var it = Play(game, "Eye of Doom", "{4}");
        Assert.Equal((1, 1, 0), (Counters(game, mine, "doom"), Counters(game, foe, "doom"), Counters(game, rest, "doom")));
        Pay(game, it, "{2}{T}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Graveyard", Zones(game, mine, foe, rest, it));
    }

    [Fact]
    public void Wei_Assassins_destroy_the_creature_an_opponent_chooses()
    {
        var game = Start(new Do("Strong"), new Do("Mine|Weak"));
        var (mine, strong, weak) = (Mine(game), Foe(game, name: "Strong"), Foe(game, name: "Weak"));
        Play(game, "Wei Assassins", "{3}{B}{B}");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, mine, strong, weak));
    }

    [Theory]
    [InlineData("Theirs", false)]
    [InlineData("Wagon", true)]
    public void Chandra_Spark_Hunter_wakes_a_Vehicle(string wants, bool woken)
    {
        var game = Start(new Do(wants, few: true));
        var it = Play(game, "Chandra, Spark Hunter", "{3}{R}");
        Use(game, it, "vehicle");
        Assert.Equal((4, "1 Colorless Artifact Vehicle, Crew"), (Counters(game, it, "loyalty"), Made(game)));
        var token = Tokens(game)[0].Id;
        Mine(game, 1, 1);
        Assert.True(Offered(game, token, "", "crew"));
        Dies(game, token);
        var vehicle = Thing("Wagon", "{2}", "Artifact") with { Subtypes = ["Vehicle"], Power = 3, Toughness = 2 };
        var (wagon, theirs) = (Put(game, vehicle, P0), Put(game, vehicle with { Name = "Theirs" }, P1));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((woken, woken, false), (Now(game, wagon).IsCreature, Has(game, wagon, "Haste"), Now(game, theirs).IsCreature));
        Next(game, P1);
        Assert.False(Now(game, wagon).IsCreature);
    }

    [Theory]
    [InlineData("Stone", "Graveyard,Hand", 2)]
    [InlineData("Card", "Battlefield,Graveyard", 1)]
    [InlineData("", "Battlefield,Hand", 1)]
    public void Chandra_Spark_Hunter_trades_an_artifact_or_a_card_for_a_card(string gives, string zones, int hand)
    {
        var game = Start(new Do(gives, yes: gives != "", says: gives == "Card" ? "discard" : "sacrifice"));
        var (it, stone, card) = (Enter(game, "Chandra, Spark Hunter"), Stone(game), Held(game, Trick("Card")));
        Use(game, it, "discard a card");
        Assert.Equal((zones, hand, 6), (Zones(game, stone, card), Hand(game), Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Chandra_Spark_Hunters_emblem_burns_for_each_artifact()
    {
        var game = Start(new Do("P1"));
        var it = Enter(game, "Chandra, Spark Hunter");
        Count(game, it, "loyalty", 3);
        Use(game, it, "emblem");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Stone(game, P1); Settle(game);
        Assert.Equal(20, Life(game, P1));
        Stone(game); Settle(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Court_of_Vantress_copies_or_becomes_what_is_chosen(bool monarch, bool yes)
    {
        var game = Start(new Do("Court of Vantress|Foe|Relic", yes: yes));
        var it = Play(game, "Court of Vantress", "{2}{U}{U}");
        Assert.Equal(P0, game.State.Monarch);
        Foe(game);
        var relic = Stone(game, P1, "Relic");
        if (!monarch) game.Emit(new BecameMonarch(P1));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((0, 1), (On(game, "Relic"), On(game, "Court of Vantress")));
        Begin(game, Step.Upkeep);
        Assert.Equal((yes ? 1 : 0, yes && monarch ? 1 : 0, yes && !monarch ? 0 : 1), (On(game, "Relic"), Tokens(game).Count, On(game, "Court of Vantress")));
        Assert.Equal(Zone.Battlefield, In(game, relic));
        if (monarch || !yes) return;
        Assert.Equal("Colorless Artifact", Looks(game, it));
        game.Emit(new BecameMonarch(P0));
        Begin(game, Step.Upkeep);
        Assert.Equal((2, 1), (On(game, "Relic"), Tokens(game).Count));
    }

    [Fact]
    public void Glamer_Gifter_makes_another_creature_a_four_four_of_all_types()
    {
        var game = Start(new Do("Glamer Gifter|Mine"));
        var mine = Mine(game, 1, 7);
        Count(game, mine, "+1/+1", 1);
        Turn(game, P1);
        var it = Play(game, "Glamer Gifter", "{1}{U}");
        Assert.True(Has(game, it, "Flash") && Has(game, it, "Flying"));
        Assert.Equal(("5/5", true, true), (PT(game, mine), Filter(game, mine, "Goblin"), Filter(game, mine, "Bear")));
        Next(game, P0);
        Assert.Equal(("2/8", false), (PT(game, mine), Filter(game, mine, "Goblin")));
    }

    static bool Filter(Game game, ObjectId id, string type) => Now(game, id).Subtypes.Contains(type) || type != "Bear" && Now(game, id).Keywords.Contains("Changeling");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fireglass_Mentor_exiles_two_and_lets_you_play_the_one_you_choose(bool lost)
    {
        var game = Start(new Do("Pick"));
        Play(game, "Fireglass Mentor", "{B}{R}");
        var (third, pick, first) = (Top(game, Body("Third")), Top(game, Body("Pick")), Top(game, Body("First")));
        if (lost) Hit(game, Mine(game), P1, 1);
        else Hit(game, Mine(game), P0, 1);
        Combat(game, Step.Main2, []);
        Assert.Equal(lost ? "Exile,Exile,Library" : "Library,Library,Library", Zones(game, first, pick, third));
        if (!lost) return;
        Assert.Equal((true, false), (CanCast(game, pick), CanCast(game, first)));
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, pick));
    }

    [Theory]
    [InlineData("", "Graveyard,Hand,Hand")]
    [InlineData("Wizard", "Hand,Graveyard,Hand")]
    [InlineData("Wizard;Wizard", "Hand,Graveyard,Hand")]
    [InlineData("Wizard;Warrior", "Hand,Hand,Graveyard")]
    [InlineData("foe", "Graveyard,Hand,Hand")]
    public void Acquisitions_Expert_takes_from_as_many_cards_as_your_party_has(string party, string zones)
    {
        var game = Start(new Do("Gem|Scrap|Junk"), new Do("Junk|Scrap"));
        if (party == "foe") Foe(game, type: "Wizard");
        else foreach (var type in party.Split(';', StringSplitOptions.RemoveEmptyEntries)) Mine(game, type: type);
        var (junk, scrap, gem) = (Held(game, Body("Junk"), P1), Held(game, Named("Forest") with { Name = "Scrap" }, P1), Held(game, Body("Gem"), P1));
        Play(game, "Acquisitions Expert", "{1}{B}");
        Assert.Equal(zones, Zones(game, junk, scrap, gem));
    }

    [Theory]
    [InlineData("", "Hand,Graveyard,Hand")]
    [InlineData("{U/B}", "Hand,Hand,Graveyard")]
    [InlineData("{R}", "Hand,Graveyard,Hand")]
    public void Disciple_of_Phenax_takes_from_as_many_cards_as_you_are_devoted(string pips, string zones)
    {
        var game = Start(new Do("P1|Gem|Scrap|Junk"), new Do("Junk|Scrap"));
        if (pips != "") Put(game, Thing("Pips", pips, "Enchantment"), P0);
        Put(game, Thing("Theirs", "{B}{B}", "Enchantment"), P1);
        var (junk, scrap, gem) = (Held(game, Body("Junk"), P1), Held(game, Body("Scrap"), P1), Held(game, Body("Gem"), P1));
        Play(game, "Disciple of Phenax", "{2}{B}{B}");
        Assert.Equal(zones, Zones(game, junk, scrap, gem));
    }

    [Fact]
    public void Sparkshaper_Visionary_turns_planeswalkers_into_birds()
    {
        var game = Start(new Do("Theirs|One|Two|Three", few: true));
        Play(game, "Sparkshaper Visionary", "{2}{U}");
        var walkers = new[] { "One", "Two", "Theirs" }.Select(x => Put(game, Thing(x, "{2}{R}", "Planeswalker") with { Power = null, Toughness = null }, x == "Theirs" ? P1 : P0)).ToArray();
        foreach (var x in walkers) game.Emit(new CountersChanged(x, "loyalty", 3));
        Settle(game);
        Combat(game, Step.BeginCombat, []);
        Assert.All(walkers[..2], x => Assert.Equal(("3/3 Blue Creature Bird", true, true, 3), (Looks(game, x), Has(game, x, "Flying"), Has(game, x, "Hexproof"), Counters(game, x, "loyalty"))));
        Assert.Equal("Red Planeswalker", Looks(game, walkers[2]));
        foreach (var step in new[] { Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage }) Combat(game, step, walkers[..1]);
        Assert.Equal((17, "1"), (Life(game, P1), Scried(game)));
        Next(game, P1);
        Assert.Equal("Red Planeswalker", Looks(game, walkers[0]));
    }

    [Theory]
    [InlineData("Two|Four|Sigardian Zealot", "5/5 2/3 7/7 6/6")]
    [InlineData("Two|Same|Four", "5/5 2/3 7/7 3/3")]
    [InlineData("Theirs", "2/2 2/3 4/4 3/3")]
    public void Sigardian_Zealot_raises_creatures_of_different_powers(string wants, string after)
    {
        var game = Start(new Do(wants, few: true));
        var (two, same, four, theirs) = (Mine(game, 2, 2, "Two"), Mine(game, 2, 3, "Same"), Mine(game, 4, 4, "Four"), Foe(game, 1, 1, "Theirs"));
        var it = Play(game, "Sigardian Zealot", "{4}{G}");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((after, wants == "Theirs" ? "4/4" : "1/1"), (PTs(game, two, same, four, it), PT(game, theirs)));
        Assert.Equal((wants != "Theirs", false), (Has(game, four, "Vigilance"), Has(game, same, "Vigilance")));
        Next(game, P1);
        Assert.Equal(("4/4", false), (PT(game, four), Has(game, four, "Vigilance")));
    }

    [Theory]
    [InlineData(1, "1,0,0,0,0")]
    [InlineData(2, "1,1,0,0,0")]
    public void Heroic_Feast_feeds_up_to_as_many_creatures_as_life_gained(int life, string counters)
    {
        var game = Start(new Do("Foe|A|B|C|D", few: true));
        var ids = new[] { "A", "B", "C", "D" }.Select(x => Mine(game, name: x)).Append(Foe(game)).ToArray();
        Play(game, "Heroic Feast", "{2}{G}");
        game.ChangeLife(P1, 3, "a play"); Settle(game);
        Assert.Equal("0,0,0,0,0", string.Join(",", ids.Select(x => Counters(game, x))));
        Gain(game, life);
        Assert.Equal(counters, string.Join(",", ids.Select(x => Counters(game, x))));
        var food = Assert.Single(Tokens(game)).Id;
        Pay(game, food, "{2}{T}");
        Assert.Equal((20 + life + 3, 0, life + 3), (Life(game), Tokens(game).Count, ids.Sum(x => Counters(game, x))));
    }

    [Theory]
    [InlineData("none", false)]
    [InlineData("mine", true)]
    [InlineData("theirs", false)]
    public void Celestial_Regulator_taps_and_may_hold_a_creature(string counter, bool held)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        if (counter != "none") Count(game, counter == "mine" ? mine : other, "charge", 1);
        game.Emit(new Tapped(other));
        var it = Play(game, "Celestial Regulator", "{1}{W}{U}");
        Assert.Equal((true, false, true), (Tapped(game, foe), Tapped(game, mine), Has(game, it, "Flying")));
        Turn(game, P1, Step.Untap);
        Assert.Equal((held, false), (Tapped(game, foe), Tapped(game, other)));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Shackle_Slinger_taps_then_stuns()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Shackle Slinger", "{2}{U}");
        Assert.False(Tapped(game, foe));
        Cast(game, Trick(type: "Instant"), P1);
        Assert.False(Tapped(game, foe));
        Cast(game, Trick());
        Assert.Equal((true, 0), (Tapped(game, foe), Counters(game, foe, "stun")));
        Cast(game, Trick());
        Assert.Equal(0, Counters(game, foe, "stun"));
        Turn(game, P1);
        Cast(game, Trick(type: "Instant"));
        Cast(game, Trick(type: "Instant"));
        Assert.Equal((1, false), (Counters(game, foe, "stun"), Tapped(game, mine)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((0, true), (Counters(game, foe, "stun"), Tapped(game, foe)));
    }

    [Theory]
    [InlineData(false, Zone.Battlefield)]
    [InlineData(true, Zone.Exile)]
    public void Turncoat_Kunoichi_exiles_for_good_when_sneaked_in(bool sneak, Zone after)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        ObjectId it;
        if (sneak)
        {
            it = Put(game, "Turncoat Kunoichi", P0, Zone.Hand);
            Assert.False(CanSpend(game, it, "{2}{W}{B}", "with sneak"));
            Declare(game, mine);
            Combat(game, Step.DeclareBlockers, [mine]);
            Spend(game, it, "{2}{W}{B}", "with sneak");
            Assert.Equal((Zone.Hand, true, true), (In(game, mine), Tapped(game, it), Attacking(game, it)));
        }
        else it = Play(game, "Turncoat Kunoichi", "{2}{W}");
        Assert.Equal(Zone.Exile, In(game, foe));
        Dies(game, it);
        Assert.Equal(after, In(game, foe));
    }

    [Fact]
    public void Ashling_the_Extinguisher_has_a_creature_sacrificed()
    {
        var game = Start(new Do("Mine|Strong"), new Do("Weak"));
        var (mine, strong, weak) = (Mine(game), Foe(game, name: "Strong", keywords: "Indestructible"), Foe(game, name: "Weak"));
        var it = Play(game, "Ashling, the Extinguisher", "{2}{B}{B}");
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(Zone.Battlefield, In(game, strong));
        Fight(game, [it]);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, mine, strong, weak));
        Assert.Contains(game.Log, x => x is Sacrificed gone && gone.Object == strong && gone.Player == P1);
    }

    [Fact]
    public void Silas_Renn_lets_an_artifact_be_cast_from_the_graveyard_this_turn()
    {
        var game = Start(new Do("Theirs|Spell|Relic"));
        var it = Play(game, "Silas Renn, Seeker Adept", "{1}{U}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        var (relic, idol, spell) = (Grave(game, Thing("Relic", "{2}", "Artifact")), Grave(game, Thing("Idol", "{2}", "Artifact")), Grave(game, Trick("Spell")));
        Grave(game, Thing("Theirs", "{2}", "Artifact"), P1);
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.False(CanCast(game, relic));
        Fight(game, [it]);
        Combat(game, Step.Main2, []);
        Assert.Equal((true, false, false), (CanCast(game, relic), CanCast(game, idol), CanCast(game, spell)));
        Assert.False(CanSpend(game, relic, "{1}"));
        Spend(game, relic, "{2}");
        Assert.Equal(Zone.Battlefield, In(game, relic));
        Dies(game, relic);
        Assert.False(CanCast(game, relic));
    }

    [Fact]
    public void Silas_Renns_leave_ends_with_the_turn()
    {
        var game = Start(new Do("Relic"));
        var (it, relic) = (Put(game, "Silas Renn, Seeker Adept"), Grave(game, Thing("Relic", "{2}", "Artifact")));
        Fight(game, [it]);
        Turn(game, P1); Turn(game, P0);
        Assert.False(CanCast(game, relic));
    }

    [Theory]
    [InlineData(true, "Hand,Hand,Graveyard")]
    [InlineData(false, "Graveyard,Hand,Hand")]
    public void Thought_Stalker_Warlock_chooses_if_they_lost_life(bool lost, string zones)
    {
        var game = Start(new Do("P0|Island|Pick"), new Do("First"));
        var (first, land, pick) = TheirHand(game);
        Hit(game, Mine(game), lost ? P1 : P0, 1);
        var it = Play(game, "Thought-Stalker Warlock", "{2}{B}");
        Assert.Equal((zones, true), (Zones(game, first, land, pick), Has(game, it, "Menace")));
    }

    [Fact]
    public void Pucas_Eye_takes_a_color_and_draws_with_five()
    {
        var game = Start(new Do(says: "Blue"));
        var it = Play(game, "Puca's Eye", "{2}");
        Assert.Equal((1, "Blue Artifact"), (Hand(game), Looks(game, it)));
        foreach (var (name, cost) in new[] { ("White", "{W}"), ("Black", "{B}"), ("Red", "{R}") }) Mine(game, name: name, cost: cost);
        Foe(game, cost: "{G}");
        Assert.False(Offered(game, it, "{3}"));
        Mine(game, name: "Green", cost: "{G}");
        Pay(game, it, "{3}{T}");
        Assert.Equal(2, Hand(game));
        Next(game, P1);
        Assert.Equal("Blue Artifact", Looks(game, it));
    }

    [Theory]
    [InlineData("Bear", 2)]
    [InlineData("Elf", 1)]
    public void Orcrist_makes_treasure_for_each_creature_of_a_type(string type, int treasures)
    {
        var game = Start(new Do("Foe|Mine", says: type));
        var it = Play(game, "Orcrist, Goblin-cleaver", "{3}");
        var (mine, foe) = (Mine(game), Foe(game));
        Mine(game, name: "Bear"); Mine(game, name: "Elf", type: "Elf");
        Pay(game, it, "{3}", "equip");
        Assert.Equal(("4/4", true), (PT(game, mine), Has(game, mine, "Trample")));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((18, treasures, treasures), (Life(game, P1), Tokens(game).Count, On(game, "Treasure")));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(treasures, Tokens(game).Count);
    }

    [Fact]
    public void Selfless_Safewright_guards_the_others_of_a_type()
    {
        var game = Start(new Do(says: "Elf"));
        var (elf, bear, foe) = (Mine(game, name: "Elf", type: "Elf"), Mine(game), Foe(game, type: "Elf"));
        for (var i = 0; i < 3; i++) Mine(game, name: "Helper" + i);
        Turn(game, P1);
        var held = Put(game, "Selfless Safewright", P0, Zone.Hand);
        Spend(game, held, "");
        Assert.True(Tapped(game, elf) && Tapped(game, bear));
        string Guard(ObjectId id) => $"{Has(game, id, "Hexproof")} {Has(game, id, "Indestructible")}";
        Assert.Equal(("True True", "False False", "False False", "False False"), (Guard(elf), Guard(bear), Guard(foe), Guard(held)));
        Next(game, P0);
        Assert.Equal("False False", Guard(elf));
    }

    [Fact]
    public void Selfless_Safewright_costs_five() => Play(Start(), "Selfless Safewright", "{3}{G}{G}");

    [Theory]
    [InlineData("Elf", "Library,Library,Graveyard,Graveyard,Graveyard")]
    [InlineData("Bear", "Graveyard,Graveyard,Library,Graveyard,Graveyard")]
    public void Elvish_Soultiller_shuffles_a_type_back(string type, string zones)
    {
        var game = Start(new Do(says: type));
        var it = Play(game, "Elvish Soultiller", "{3}{G}{G}");
        var (elf, bear, theirs) = (Grave(game, Body("Elf", type: "Elf")), Grave(game, Body("Bear")), Grave(game, Body("Theirs", type: "Elf Bear"), P1));
        var charm = Grave(game, Trick("Charm") with { Subtypes = ["Elf", "Bear"] });
        Dies(game, it);
        Assert.Equal(zones, Zones(game, it, elf, bear, theirs, charm));
        Assert.Contains(game.Log, x => x is LibraryShuffled { EffectOf: not null } shuffled && shuffled.Player == P0);
    }

    [Theory]
    [InlineData(5, 2, 5)]
    [InlineData(2, 2, 2)]
    [InlineData(1, 3, 3)]
    public void Sandstone_Oracle_draws_the_difference(int theirs, int mine, int after)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Held(game, Trick("Theirs" + i), P1);
        for (var i = 0; i < mine; i++) Held(game, Trick("Mine" + i));
        var it = Play(game, "Sandstone Oracle", "{7}");
        Assert.Equal((after, theirs, true), (Hand(game), Hand(game, P1), Has(game, it, "Flying")));
    }

    [Fact]
    public void Ursine_Monstrosity_grows_by_card_types_and_must_attack()
    {
        var game = Start();
        var it = Play(game, "Ursine Monstrosity", "{2}{G}");
        Grave(game, Thing("Robot", "{2}", "Artifact", "Creature")); Grave(game, Body("Bear")); Grave(game, Trick(), P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((1, "6/6", true, true), (Milled(game), PT(game, it), Has(game, it, "Indestructible"), Has(game, it, "Trample")));
        Combat(game, Step.DeclareAttackers, []);
        Assert.True(Attacking(game, it));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal((1, "3/3", false), (Milled(game), PT(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData("A|B", "Battlefield,Battlefield,Graveyard")]
    [InlineData("C", "Graveyard,Graveyard,Battlefield")]
    [InlineData("", "Graveyard,Graveyard,Graveyard")]
    public void Archfiend_of_Depravity_leaves_an_opponent_two_creatures(string keeps, string zones)
    {
        var game = Start(new Do("B|C"), new Do(keeps, few: true));
        var it = Play(game, "Archfiend of Depravity", "{3}{B}{B}");
        var (a, b, c) = (Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C", keywords: "Indestructible"));
        var (x, y, relic) = (Mine(game, name: "X"), Mine(game, name: "Y"), Stone(game, P1));
        Begin(game, Step.End);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, a, b, c));
        Begin(game, Step.End, P1);
        Assert.Equal((zones, "Battlefield,Battlefield,Battlefield,Battlefield"), (Zones(game, a, b, c), Zones(game, it, x, y, relic)));
        Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(false, "return", "Hand", 0, 0)]
    [InlineData(false, "draw", "Battlefield", 1, 1)]
    [InlineData(true, "draw", "Hand", 1, 1)]
    public void Depth_Defiler_does_one_or_both_as_it_is_cast(bool kicked, string mode, string foeIn, int hand, int buried)
    {
        var game = Start(new Do("Foe|P0", says: mode, yes: kicked));
        var foe = Foe(game);
        var it = Spend(game, Named("Depth Defiler"), kicked ? "{3}{U}{U}{1}" : "{3}{U}{U}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, foeIn, hand, buried), (In(game, it), Zones(game, foe), Hand(game), game.P0().Graveyard.Count));
        Settle(game);
        Assert.Equal("3/5 Colorless Creature Eldrazi", Looks(game, it));
    }

    [Fact]
    public void Depth_Defiler_costs_five_and_its_kicker_colorless_mana()
    {
        var game = Start(new Do("Foe|P0"));
        var foe = Foe(game);
        Play(game, "Depth Defiler", "{3}{U}{U}");
        Assert.True((Zones(game, foe) == "Hand") != (Hand(game) == 1));
    }

    [Theory]
    [InlineData("Bright-Palm, Soul Awakener")]
    [InlineData("Mine")]
    public void Bright_Palm_doubles_counters_and_slips_past_the_weak(string wants)
    {
        var game = Start(new Do("Foe|" + wants));
        var mine = Mine(game, 2, 9);
        var it = Play(game, "Bright-Palm, Soul Awakener", "{1}{R}{G}{W}");
        var attacker = wants == "Mine" ? mine : it;
        Assert.Equal(1, Counters(game, attacker));
        var (weak, strong) = (Foe(game, 2, 9, "Weak"), Foe(game, 3, 9, "Strong"));
        Declare(game, attacker);
        Assert.Equal((2, 0), (Counters(game, attacker), Counters(game, wants == "Mine" ? it : mine)));
        Finish(game, [attacker], (weak, attacker));
        Assert.Equal(wants == "Mine" ? 16 : 14, Life(game, P1));
        Turn(game, P0, Step.Untap);
        Declare(game, attacker);
        Assert.Equal(wants == "Mine" ? 2 : 4, Counters(game, attacker));
        Combat(game, Step.DeclareBlockers, [attacker], (strong, attacker));
        Assert.True(game.State.Object(strong).Blocks(attacker));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Boros_Battleshaper_orders_both_sides_in_each_combat(bool mine)
    {
        var game = Start(new Picks("Must;Cannot;Must;Cannot"));
        Play(game, "Boros Battleshaper", "{5}{R}{W}");
        var (must, cannot) = (Foe(game, 1, 9, "Must"), Foe(game, 1, 9, "Cannot"));
        var attacker = Mine(game, name: "Attacker");
        if (mine)
        {
            Declare(game, attacker);
            Combat(game, Step.DeclareBlockers, [attacker], (cannot, attacker));
            Assert.Equal((true, false), (game.State.Object(must).Blocks(attacker), game.State.Object(cannot).Blocks(attacker)));
            return;
        }
        Turn(game, P1);
        Combat(game, Step.BeginCombat, [cannot]);
        Combat(game, Step.DeclareAttackers, [cannot]);
        Assert.Equal((true, false), (Attacking(game, must), Attacking(game, cannot)));
    }

    [Fact]
    public void Temmet_slips_a_token_past_and_is_embalmed()
    {
        var game = Start(new Do("Theirs|Mine|Token"));
        var it = Play(game, "Temmet, Vizier of Naktamun", "{W}{U}");
        var (token, mine, foe) = (Token(game, Body("Token")), Mine(game), Foe(game, 0, 9));
        Token(game, Body("Theirs"), P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal("3/3 2/2", PTs(game, token, mine));
        Combat(game, Step.DeclareAttackers, [token]);
        Finish(game, [token], (foe, token));
        Assert.Equal(17, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, token));
        Turn(game, P0);
        Dies(game, it);
        OnlyAsASorcery(game, it, "{3}{W}{U}", "embalm");
        Pay(game, it, "{3}{W}{U}", "embalm");
        Assert.Equal(Zone.Exile, In(game, it));
        var made = Assert.Single(Tokens(game), x => x.Card.Name == "Temmet, Vizier of Naktamun");
        Assert.Equal(("2/2 White Creature Cleric Human Zombie", 0), (Looks(game, made.Id), made.ManaValue));
    }

    [Theory]
    [InlineData("Mine|Stolen", 1)]
    [InlineData("", 0)]
    public void Alora_slips_an_attacker_past_and_takes_it_home(string wants, int slips)
    {
        var game = Start(new Do("Idle|Foe|" + wants, few: true));
        Play(game, "Alora, Merry Thief", "{2}{U}");
        var (stolen, idle, foe) = (Stolen(game), Mine(game, name: "Idle"), Foe(game, 0, 9));
        Fight(game, [stolen], (foe, stolen));
        Assert.Equal((20 - 2 * slips, Zone.Battlefield), (Life(game, P1), In(game, stolen)));
        Begin(game, Step.End);
        Assert.Equal((slips, slips == 1 ? Zone.Hand : Zone.Battlefield, Zone.Battlefield), (Hand(game, P1), In(game, stolen), In(game, idle)));
    }

    [Theory]
    [InlineData("artifact", 1)]
    [InlineData("legend", 1)]
    [InlineData("saga", 1)]
    [InlineData("creature", 0)]
    public void Basim_slips_past_after_a_historic_spell(string kind, int drawn)
    {
        var game = Start();
        var it = Play(game, "Basim Ibn Ishaq", "{U}{B}");
        var foe = Foe(game, 0, 9);
        CardDefinition Spell(string name) => kind switch
        {
            "artifact" => Thing(name, "{1}", "Artifact"),
            "legend" => Body(name) with { Supertypes = ["Legendary"] },
            "saga" => Thing(name, "{1}", "Enchantment") with { Subtypes = ["Saga"] },
            _ => Body(name),
        };
        Cast(game, Spell("Theirs") with { Types = ["Artifact"], Keywords = ["Flash"] }, P1);
        Assert.Equal(0, Hand(game));
        Cast(game, Spell("One"));
        Cast(game, Spell("Two"));
        Assert.Equal(drawn, Hand(game));
        Fight(game, [it], (foe, it));
        Assert.Equal((20 - 2 * drawn, drawn), (Life(game, P1), Counters(game, it)));
        Next(game, P0);
        Cast(game, Spell("Three"));
        Assert.Equal(2 * drawn, Hand(game));
    }

    [Theory]
    [InlineData("{U}{R}", "4/4", 16)]
    [InlineData("{U}{U}", "3/2", 20)]
    [InlineData("{R}", "3/2", 20)]
    public void Riverfall_Mimic_changes_with_a_blue_and_red_spell(string cost, string size, int life)
    {
        var game = Start();
        var it = Play(game, "Riverfall Mimic", "{1}{U}");
        Count(game, it, "+1/+1", 1);
        var foe = Foe(game, 0, 9);
        Cast(game, Trick(cost: cost));
        Assert.Equal(size, PT(game, it));
        Fight(game, [it], (foe, it));
        Assert.Equal(life, Life(game, P1));
        Next(game, P1);
        Assert.Equal("3/2", PT(game, it));
    }

    /// <summary>It attacks and a 0/9 would block it: whether it gets past, and its size in the attack.</summary>
    static string Past(Game game, ObjectId it)
    {
        var (foe, life) = (Foe(game, 0, 9, "Wall"), Life(game, P1));
        Fight(game, [it], (foe, it));
        return $"{PT(game, it)} {(Life(game, P1) < life ? "past" : "blocked")}";
    }

    [Theory]
    [InlineData("mine", "3/4 past")]
    [InlineData("theirs", "2/4 blocked")]
    [InlineData("gone", "3/4 past")]
    [InlineData("no library", "3/4 past")]
    public void Merfolk_Cave_Diver_follows_explorers(string how, string after)
    {
        var game = Start();
        var it = Play(game, "Merfolk Cave-Diver", "{2}{U}");
        if (how == "no library") Empty(game);
        if (how == "gone")
        {
            var scout = Cast(game, "Merfolk Branchwalker", settle: false);
            ResolveTop(game);
            game.MoveToZone(scout, Zone.Graveyard);
            Settle(game);
            Assert.Equal(1, Hand(game));
        }
        else
        {
            if (how == "theirs") Turn(game, P1);
            var scout = Cast(game, "Merfolk Branchwalker", how == "theirs" ? P1 : P0);
            Assert.Equal(how == "no library" ? 1 : 0, Counters(game, scout));
            if (how == "theirs") Turn(game, P0);
        }
        Assert.Equal(after, Past(game, it));
        Next(game, P1);
        Assert.Equal("2/4", PT(game, it));
    }

    [Fact]
    public void Glassdust_Hulk_slips_past_after_another_artifact()
    {
        var game = Start();
        var it = Play(game, "Glassdust Hulk", "{3}{W}{U}");
        Assert.Equal("3/4", PT(game, it));
        Stone(game, P1); Settle(game);
        Assert.Equal("3/4", PT(game, it));
        Stone(game); Settle(game);
        Assert.Equal("4/5 past", Past(game, it));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, it));
        var held = Put(game, "Glassdust Hulk", P0, Zone.Hand);
        Assert.False(Offered(game, held, "{1}", "cycling"));
        Pool(game, "{U}"); Assert.Single(Abilities(game, held));
        Pay(game, held, "{W}", "cycling");
        Assert.Equal((Zone.Graveyard, 1), (In(game, held), Hand(game)));
    }

    [Fact]
    public void Devourer_of_Memory_grows_once_for_cards_milled_together()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Devourer of Memory", "{U}{B}");
        Cast(game, "Thought Scour");
        Assert.Equal((2, "3/2"), (Milled(game), PT(game, it)));
        game.MoveToZone(game.P1().Library[0], Zone.Graveyard); Settle(game);
        game.MoveToZone(Held(game, Trick()), Zone.Graveyard); Settle(game);
        Assert.Equal("3/2", PT(game, it));
        Pay(game, it, "{1}{U}{B}");
        Assert.Equal((3, "4/3 past"), (Milled(game), Past(game, it)));
        Next(game, P1);
        Assert.Equal("2/1", PT(game, it));
    }

    [Theory]
    [InlineData("discard", "2/3 past")]
    [InlineData("cycle", "2/3 past")]
    [InlineData("theirs", "1/3 blocked")]
    public void Cunning_Survivor_profits_from_discards(string how, string after)
    {
        var game = Start();
        var it = Play(game, "Cunning Survivor", "{1}{U}");
        if (how == "cycle") Pay(game, Put(game, "Glassdust Hulk", P0, Zone.Hand), "{W}", "cycling");
        else game.Discard(how == "theirs" ? P1 : P0, Held(game, Trick(), how == "theirs" ? P1 : P0));
        Settle(game);
        Assert.Equal(after, Past(game, it));
        Next(game, P1);
        Assert.Equal("1/3", PT(game, it));
    }

    [Theory]
    [InlineData(1, "2/1 blocked")]
    [InlineData(2, "3/3 past")]
    [InlineData(3, "3/3 past")]
    public void Otter_Penguin_grows_at_the_second_card(int cards, string after)
    {
        var game = Start();
        var it = Play(game, "Otter-Penguin", "{1}{U}");
        game.Draw(P1, 2); Settle(game);
        for (var i = 0; i < cards; i++) { game.Draw(P0, 1); Settle(game); }
        Assert.Equal(after, Past(game, it));
        Next(game, P1);
        Assert.Equal("2/1", PT(game, it));
    }

    [Fact]
    public void Nimrodel_Watcher_profits_from_the_first_scry_each_turn()
    {
        var game = Start();
        var it = Play(game, "Nimrodel Watcher", "{1}{U}");
        Cast(game, "Opt", P1);
        Assert.Equal("2/1", PT(game, it));
        Cast(game, "Opt"); Cast(game, "Opt");
        Assert.Equal("3/1 past", Past(game, it));
        Next(game, P1);
        Assert.Equal("2/1", PT(game, it));
        Cast(game, "Opt");
        Assert.Equal("3/1", PT(game, it));
    }

    [Theory]
    [InlineData("instant", "2/3 past")]
    [InlineData("creature", "1/3 blocked")]
    [InlineData("artifact creature", "1/3 blocked")]
    [InlineData("theirs", "1/3 blocked")]
    public void Elusive_Spellfist_slips_past_after_a_noncreature_spell(string how, string after)
    {
        var game = Start();
        var it = Play(game, "Elusive Spellfist", "{1}{U}");
        if (how == "theirs") Cast(game, Trick(type: "Instant"), P1);
        else Cast(game, how == "creature" ? Body("Spell") : how == "instant" ? Trick(type: "Instant") : Thing("Robot", "{2}", "Artifact", "Creature"));
        Assert.Equal(after, Past(game, it));
        Next(game, P1);
        Assert.Equal("1/3", PT(game, it));
    }

    [Fact]
    public void Kappa_Cannoneer_grows_with_each_artifact_and_wards()
    {
        var game = Start();
        for (var i = 0; i < 5; i++) Stone(game, name: "Stone" + i);
        Settle(game);
        var it = Spend(game, Named("Kappa Cannoneer"), "{U}");
        Assert.Equal((1, 5), (Counters(game, it), game.State.Battlefield.Count(x => x.Tapped)));
        Stone(game, P1); Settle(game);
        Assert.Equal(1, Counters(game, it));
        Assert.Equal("5/5 past", Past(game, it));
        Turn(game, P0);
        Assert.Equal("5/5 blocked", Past(game, it));
        Stone(game); Settle(game);
        Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData("{U}", Zone.Graveyard, 0)]
    [InlineData("{U}{3}", Zone.Graveyard, 0)]
    [InlineData("{U}{4}", Zone.Graveyard, 1)]
    public void Kappa_Cannoneer_asks_four_for_a_target(string mana, Zone zone, int hit)
    {
        var game = Start(null, new Do("Kappa Cannoneer"));
        var it = Play(game, "Kappa Cannoneer", "{5}{U}");
        var shock = Put(game, "Unsummon", P1, Zone.Hand);
        Pool(game, mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal((zone, hit == 1 ? Zone.Hand : Zone.Battlefield), (In(game, shock), In(game, it)));
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 20)]
    public void Aragorn_keeps_blockers_back(bool monarch, int life)
    {
        var game = Start(new Do("Foe", few: true));
        var it = Play(game, "Aragorn, King of Gondor", "{1}{U}{R}{W}");
        Assert.Equal((P0, true, true), (game.State.Monarch, Has(game, it, "Vigilance"), Has(game, it, "Lifelink")));
        if (!monarch) game.Emit(new BecameMonarch(P1));
        var (foe, other) = (Foe(game, 0, 9), Foe(game, 0, 9, "Other"));
        Declare(game, it);
        Combat(game, Step.DeclareBlockers, [it], (foe, it), (other, it));
        Assert.Equal((false, !monarch), (game.State.Object(foe).Blocks(it), game.State.Object(other).Blocks(it)));
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Puppet_Master_goads_a_creature_that_cannot_block()
    {
        var game = Start(new Do("Mine|Foe"), new Do());
        Play(game, "Puppet Master, String Puller", "{2}{R}");
        var (mine, foe, other) = (Mine(game), Foe(game, 1, 9), Foe(game, 1, 9, "Other"));
        Declare(game, mine);
        Combat(game, Step.DeclareBlockers, [mine], (foe, mine));
        Assert.False(game.State.Object(foe).Blocks(mine));
        Combat(game, Step.EndCombat, []);
        Turn(game, P1, Step.BeginCombat, Step.DeclareAttackers);
        Assert.Equal((true, false), (Attacking(game, foe), Attacking(game, other)));
        Clash(game);
        Assert.Equal((19, ""), (Life(game), Made(game)));
        Turn(game, P0); Turn(game, P1, Step.BeginCombat, Step.DeclareAttackers);
        Assert.False(Attacking(game, foe));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Puppet_Master_is_paid_when_goaded_creatures_hit_an_opponent(bool goaded, int treasures)
    {
        var game = Start(new Do("Foe;Other"));
        Put(game, "Puppet Master, String Puller");
        var (mine, foe) = (Mine(game), Foe(game));
        if (goaded) Fight(game, [mine]);
        Assert.Equal(0, On(game, "Treasure"));
        Steal(game, foe, P0);
        Foe(game, name: "Other");
        game.Emit(new Untapped(mine));
        Fight(game, [foe, mine]);
        Assert.Equal(treasures, On(game, "Treasure"));
    }

    [Fact]
    public void Saint_Traft_and_Rem_Karolus_make_a_token_for_each_tap()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Saint Traft and Rem Karolus", "{U}{R}{W}");
        void Tap() { game.Emit(new Untapped(it)); game.Tap(it); Settle(game); }
        Tap();
        Assert.Equal("1 1/1 Red Creature Human", Made(game));
        Tap();
        Assert.Equal("1 1/1 Blue Creature Spirit, Flying; 1 1/1 Red Creature Human", Made(game));
        Tap();
        Assert.Equal("1 1/1 Blue Creature Spirit, Flying; 1 1/1 Red Creature Human; 1 4/4 White Creature Angel, Flying", Made(game));
        Tap();
        Assert.Equal(3, Tokens(game).Count);
        Cast(game, Trick());
        Assert.True(Tapped(game, it));
        Cast(game, "Stoke the Flames");
        Assert.False(Tapped(game, it));
        Turn(game, P1);
        Tap();
        Assert.Equal((4, 2), (Tokens(game).Count, Tokens(game).Count(x => x.Card.Subtypes.Contains("Human"))));
    }

    [Fact]
    public void Vito_is_paid_differently_for_each_sacrifice()
    {
        var game = Start();
        var it = Play(game, "Vito, Fanatic of Aclazotz", "{2}{W}{B}");
        Assert.True(Has(game, it, "Flying"));
        game.Sacrifice(P1, Foe(game)); Settle(game);
        Assert.Equal("20:20", Lives(game));
        Give(game, Stone(game));
        Assert.Equal("22:20", Lives(game));
        Give(game, Mine(game));
        Assert.Equal(("22:18", ""), (Lives(game), Made(game)));
        Give(game, Mine(game));
        Assert.Equal(("22:18", "1 4/3 White Black Creature Demon Vampire, Flying"), (Lives(game), Made(game)));
        Give(game, Mine(game));
        Assert.Equal(("22:18", 1), (Lives(game), Tokens(game).Count));
        Next(game, P1);
        Give(game, it);
        Assert.Equal("22:18", Lives(game));
    }

    [Fact]
    public void Belladonna_Took_is_paid_differently_for_each_token()
    {
        var game = Start();
        var it = Play(game, "Belladonna Took", "{1}{W}");
        Cast(game, "Raise the Alarm", P1);
        Mine(game); Settle(game);
        Assert.Equal((20, 0), (Life(game), Hand(game)));
        Cast(game, "Raise the Alarm");
        Assert.Equal((21, 1, 0), (Life(game), Hand(game), Counters(game, it)));
        Cast(game, "Raise the Alarm");
        Assert.Equal((21, 1, 1), (Life(game), Hand(game), Counters(game, it)));
        Assert.All(Tokens(game), x => Assert.Equal(1, Counters(game, x.Id)));
        Assert.All(Tokens(game, P1), x => Assert.Equal(0, Counters(game, x.Id)));
    }

    [Theory]
    [InlineData("", 20, 0, "")]
    [InlineData("lands", 20, 0, "1 Colorless Artifact Treasure")]
    [InlineData("life", 24, 0, "")]
    [InlineData("creatures", 20, 0, "2 1/1 Blue Creature Fish")]
    [InlineData("cards", 20, 1, "")]
    public void Beza_makes_up_for_what_you_lack(string more, int life, int hand, string made)
    {
        var game = Start();
        Lands(game, 1); Lands(game, more == "lands" ? 2 : 1, P1);
        if (more == "life") Lives(game, 20, 21);
        Foe(game); if (more == "creatures") Foe(game);
        if (more == "cards") Held(game, Trick(), P1);
        var it = Play(game, "Beza, the Bounding Spring", "{2}{W}{W}");
        Assert.Equal((life, hand, made), (Life(game), Hand(game), string.Join("; ", Made(game).Split("; ").Select(x => x.Split(", ")[0]))));
    }

    [Theory]
    [InlineData(3, true, 1, 0)]
    [InlineData(2, true, 0, 2)]
    [InlineData(3, false, 0, 0)]
    public void Tribute_to_the_World_Tree_welcomes_a_creature(int power, bool mine, int drawn, int counters)
    {
        var game = Start();
        Play(game, "Tribute to the World Tree", "{G}{G}{G}");
        var creature = mine ? Mine(game, power, 2) : Foe(game, power, 2);
        Settle(game);
        Assert.Equal((drawn, counters), (Hand(game), Counters(game, creature)));
    }

    [Theory]
    [InlineData(2, 0, "2/3 2/2 2/2")]
    [InlineData(3, 1, "2/3 2/2 2/2")]
    [InlineData(6, 1, "4/5 4/4 2/2")]
    public void Shuri_counts_artifacts_as_she_attacks(int artifacts, int drawn, string after)
    {
        var game = Start();
        var it = Play(game, "Shuri, the Black Panther", "{G}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Stones(game, artifacts); Stones(game, 6, P1);
        Declare(game, it);
        Assert.Equal((drawn, after, true), (Hand(game), PTs(game, it, mine, foe), Has(game, it, "Lifelink")));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(4, "4/2 2/2", 20, false)]
    [InlineData(8, "9/3 3/3", 20, false)]
    [InlineData(9, "10/3 3/3", 30, false)]
    [InlineData(19, "20/3 3/3", 30, true)]
    public void Mayaels_Aria_asks_for_more_and_more_power(int power, string after, int life, bool won)
    {
        var game = Start();
        Play(game, "Mayael's Aria", "{R}{G}{W}");
        var (big, small, foe) = (Mine(game, power, 2, "Big"), Mine(game, 2, 2, "Small"), Foe(game, 30, 30));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(0, Counters(game, big));
        Begin(game, Step.Upkeep);
        Assert.Equal((after, "30/30", life, won), (PTs(game, big, small), PT(game, foe), Life(game), game.State.Over));
        if (won) Assert.Equal(P0, game.State.Winner);
    }

    [Theory]
    [InlineData("Flying")]
    [InlineData("FirstStrike")]
    [InlineData("DoubleStrike")]
    [InlineData("Deathtouch")]
    [InlineData("Haste")]
    [InlineData("Hexproof")]
    [InlineData("Indestructible")]
    [InlineData("Lifelink")]
    [InlineData("Menace")]
    [InlineData("Reach")]
    [InlineData("Trample")]
    [InlineData("Vigilance")]
    public void Majestic_Myriarch_shares_what_the_others_can_do(string keyword)
    {
        var game = Start();
        var it = Play(game, "Majestic Myriarch", "{4}{G}");
        Assert.Equal("2/2", PT(game, it));
        Foe(game, keywords: keyword == "Flying" ? "Reach" : "Flying");
        Combat(game, Step.BeginCombat, []);
        Assert.Empty(Now(game, it).Keywords);
        var other = Mine(game, keywords: keyword);
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P1, Step.BeginCombat);
        Dies(game, other);
        Assert.Equal(("2/2", keyword), (PT(game, it), string.Join(",", Now(game, it).Keywords)));
        Turn(game, P0);
        Assert.Empty(Now(game, it).Keywords);
    }

    [Theory]
    [InlineData(true, 1, 19)]
    [InlineData(false, 0, 20)]
    public void Auntie_Ool_wards_with_a_blight(bool creature, int hit, int life)
    {
        var game = Start(null, new Do("Auntie Ool, Cursewretch|Foe"));
        var it = Play(game, "Auntie Ool, Cursewretch", "{1}{B}{R}{G}");
        var foe = creature ? Foe(game, 3, 3) : default;
        Cast(game, "Unsummon", P1);
        Assert.Equal(hit == 1 ? Zone.Hand : Zone.Battlefield, In(game, it));
        Assert.Equal(life, Life(game, P1));
        if (creature) Assert.Equal(2, Counters(game, foe, "-1/-1"));
    }

    [Fact]
    public void Auntie_Ool_draws_for_her_own_and_bleeds_the_others()
    {
        var game = Start();
        Put(game, "Auntie Ool, Cursewretch");
        var (mine, foe) = (Mine(game, 9, 9), Foe(game, 9, 9));
        Count(game, mine, "-1/-1", 2);
        Assert.Equal((1, "20:20"), (Hand(game), Lives(game)));
        Count(game, foe, "-1/-1", 2);
        Assert.Equal((1, "20:19"), (Hand(game), Lives(game)));
        Count(game, foe, "+1/+1", 1);
        Count(game, Stone(game), "-1/-1", 1);
        Assert.Equal((1, "20:19"), (Hand(game), Lives(game)));
    }

    // "If …", "otherwise …"

    [Theory]
    [InlineData(2, "1 2/1 Black Creature Villain, Menace, tapped", 0)]
    [InlineData(1, "", 2)]
    public void HYDRA_Troopers_find_a_Villain_or_mill(int buried, string made, int milled)
    {
        var game = Start();
        for (var i = 0; i < buried; i++) Grave(game, Body("Dead" + i));
        Grave(game, Trick()); Grave(game, Body("Theirs"), P1);
        Play(game, "HYDRA Troopers", "{2}{B}");
        Assert.Equal((made, milled), (Made(game), Milled(game)));
    }

    [Theory]
    [InlineData("", 0, 0, 20)]
    [InlineData("cards", 1, 0, 20)]
    [InlineData("lands", 0, 1, 20)]
    [InlineData("life", 0, 0, 23)]
    public void Battle_Angels_of_Tyr_take_from_the_player_who_has_most(string more, int drawn, int treasures, int life)
    {
        var game = Start();
        var it = Play(game, "Battle Angels of Tyr", "{2}{W}{W}");
        Lands(game, 1); Lands(game, more == "lands" ? 2 : 1, P1);
        Held(game, Trick()); for (var i = 0; i < (more == "cards" ? 2 : 1); i++) Held(game, Trick(), P1);
        Lives(game, 20, more == "life" ? 25 : 24);
        var foe = Foe(game, 0, 9);
        Fight(game, [it], (foe, it));
        Assert.Equal((more == "life" ? 21 : 20, drawn + 1, treasures, life), (Life(game, P1), Hand(game), On(game, "Treasure"), Life(game)));
        Assert.Equal((1, true), (On(game, "Battle Angels of Tyr"), Has(game, it, "Myriad")));
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(2, 1, false)]
    [InlineData(1, 2, true)]
    public void Sokenzan_Renegade_serves_the_fuller_hand(int mine, int theirs, bool leaves)
    {
        var game = Start();
        var it = Play(game, "Sokenzan Renegade", "{2}{R}");
        for (var i = 0; i < mine; i++) Held(game, Trick());
        for (var i = 0; i < theirs; i++) Held(game, Trick(), P1);
        Begin(game, Step.Upkeep);
        Assert.Equal(leaves ? P1 : P0, Whose(game, it));
    }

    [Fact]
    public void Hakbal_sends_each_Merfolk_exploring_and_each_counts()
    {
        var game = Start();
        var diver = Put(game, "Merfolk Cave-Diver");
        var it = Play(game, "Hakbal of the Surging Soul", "{2}{G}{U}");
        var (fish, bear) = (Mine(game, type: "Merfolk"), Mine(game));
        Empty(game);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal("6/5 4/4 3/3 2/2", PTs(game, diver, it, fish, bear));
    }

    [Fact]
    public void Path_of_Discovery_is_followed_by_a_creature_that_is_gone()
    {
        var game = Start();
        Play(game, "Path of Discovery", "{3}{G}");
        var diver = Put(game, "Merfolk Cave-Diver");
        Settle(game);
        var (power, hand) = (Now(game, diver).Power, Hand(game));
        var gone = Cast(game, Body("Gone"), settle: false);
        ResolveTop(game);
        game.MoveToZone(gone, Zone.Graveyard);
        Settle(game);
        Assert.Equal((power + 1, hand + 1, 0), (Now(game, diver).Power, Hand(game), Counters(game, gone)));
    }

    [Fact]
    public void Flubs_draws_with_an_empty_hand_and_discards_otherwise()
    {
        var game = Start(new Do("Junk"));
        Play(game, "Flubs, the Fool", "{G}{U}{R}");
        PlayLand(game, "Forest");
        Assert.Equal(1, Hand(game));
        var (junk, keep) = (Held(game, Trick("Junk")), Held(game, Trick("Keep")));
        Cast(game, Trick());
        Assert.Equal((Zone.Graveyard, Zone.Hand, 2), (In(game, junk), In(game, keep), Hand(game)));
        PlayLand(game, "Forest");
        Assert.Equal(1, Hand(game));
        Assert.False(CanCast(game, Held(game, Named("Forest"))));
        var hand = Hand(game);
        Cast(game, Trick(type: "Instant"), P1);
        Assert.Equal(hand, Hand(game));
    }

    [Theory]
    [InlineData(true, 1, "Battlefield,Battlefield")]
    [InlineData(false, 0, "Graveyard,Graveyard")]
    public void Gravelighter_draws_after_a_death_or_wants_one(bool died, int drawn, string zones)
    {
        var game = Start(new Do("Mine"));
        if (died) Dies(game, Foe(game, name: "Dead"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Gravelighter", "{2}{B}");
        Assert.Equal((drawn, zones), (Hand(game), Zones(game, mine, foe)));
        Assert.True(In(game, it) == Zone.Battlefield && Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData("Flying", true, 1, 0)]
    [InlineData("", true, 0, 1)]
    [InlineData("", false, 0, 0)]
    public void Tails_lifts_a_vehicle_or_draws(string keywords, bool mine, int drawn, int counters)
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, """Miles "Tails" Prower""", "{1}{W}{U}");
        Assert.True(Has(game, it, "Flash") && Has(game, it, "Flying"));
        Stone(game); Settle(game);
        var vehicle = Put(game, Thing("Wagon", "{2}", "Artifact") with { Subtypes = ["Vehicle"], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] }, mine ? P0 : P1);
        Settle(game);
        Assert.Equal((drawn, counters, mine), (Hand(game), Counters(game, vehicle, "flying"), Has(game, vehicle, "Flying")));
    }

    static ObjectId FaceDown(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        game.Emit(new TurnedFace(id, true));
        return id;
    }

    [Fact]
    public void Yarus_hastens_others_and_draws_for_face_down_damage()
    {
        var game = Start();
        var it = Play(game, "Yarus, Roar of the Old Gods", "{2}{R}{G}");
        var (one, two, open) = (FaceDown(game, Body("One")), FaceDown(game, Body("Two")), Mine(game));
        Assert.Equal((false, true, true, false), (Has(game, it, "Haste"), Has(game, one, "Haste"), Has(game, open, "Haste"), Has(game, Foe(game), "Haste")));
        Fight(game, [open]);
        Assert.Equal(0, Hand(game));
        game.Emit(new StepBegan(Step.Main2, P0));
        Fight(game, [one, two]);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("creature", "Battlefield")]
    [InlineData("artifact", "Battlefield")]
    [InlineData("sorcery", "Graveyard")]
    [InlineData("face up", "Graveyard")]
    [InlineData("stolen", "Battlefield")]
    [InlineData("theirs", "Graveyard")]
    public void Yarus_returns_a_face_down_creature_that_dies_and_turns_it_up(string what, string zone)
    {
        var game = Start();
        Put(game, "Yarus, Roar of the Old Gods");
        var card = what == "artifact" ? Thing("Hidden", "{2}", "Artifact") : what == "sorcery" ? Trick("Hidden") : Body("Hidden", 5, 5);
        var id = what == "face up" ? Put(game, card, P0) : FaceDown(game, card, what is "stolen" or "theirs" ? P1 : P0);
        if (what == "stolen") Steal(game, id, P0);
        Dies(game, id);
        Assert.Equal((zone, false), (Zones(game, id), game.State.Object(id).FaceDown));
        if (zone != "Battlefield") return;
        Assert.Equal(what == "stolen" ? P1 : P0, Whose(game, id));
        Assert.Equal(what == "artifact" ? "Colorless Artifact" : "5/5 Green Creature Bear", Looks(game, id));
        Assert.Contains(game.Log, x => x is TurnedFace { FaceDown: false } up && up.Object == id);
    }

    [Theory]
    [InlineData(false, false, "23:20")]
    [InlineData(true, false, "20:17")]
    [InlineData(true, true, "20:17")]
    [InlineData(false, true, "23:20")]
    public void Sphinx_Sovereign_looks_at_itself_at_the_end(bool tapped, bool gone, string lives)
    {
        var game = Start();
        var it = Play(game, "Sphinx Sovereign", "{4}{W}{U}{U}{B}");
        Assert.True(Has(game, it, "Flying"));
        Begin(game, Step.End, P1);
        Assert.Equal("20:20", Lives(game));
        if (tapped) game.Emit(new Tapped(it));
        Waits(game, Step.End);
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Ms_Bumbleflower_gives_and_takes()
    {
        var game = Start(new Do("P0|P1|Mine"));
        var it = Play(game, "Ms. Bumbleflower", "{1}{G}{W}{U}");
        Assert.True(Has(game, it, "Vigilance"));
        var mine = Mine(game);
        Cast(game, Trick(type: "Instant"), P1);
        Assert.Equal(0, Hand(game, P1));
        Cast(game, Trick());
        Assert.Equal((1, "3/3", true, 0), (Hand(game, P1), PT(game, mine), Has(game, mine, "Flying"), Hand(game)));
        Cast(game, Trick());
        Assert.Equal((2, "4/4", 2), (Hand(game, P1), PT(game, mine), Hand(game)));
        Cast(game, Trick());
        Assert.Equal((3, 2), (Hand(game, P1), Hand(game)));
        Next(game, P1);
        Assert.Equal(("5/5", false), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Fact]
    public void South_Pole_Voyager_draws_for_the_second_Ally()
    {
        var game = Start();
        Play(game, "South Pole Voyager", "{1}{W}");
        Assert.Equal((21, 0), (Life(game), Hand(game)));
        Mine(game); Foe(game, type: "Ally"); Settle(game);
        Assert.Equal((21, 0), (Life(game), Hand(game)));
        Mine(game, type: "Ally"); Settle(game);
        Assert.Equal((22, 1), (Life(game), Hand(game)));
        Mine(game, type: "Ally"); Settle(game);
        Assert.Equal((23, 1), (Life(game), Hand(game)));
        Next(game, P1);
        Mine(game, type: "Ally"); Settle(game);
        Assert.Equal((24, 1), (Life(game), Hand(game)));
    }

    [Fact]
    public void Elrond_is_tempted_at_the_second_creature()
    {
        var game = Start(new Do("Mine"));
        Play(game, "Elrond, Lord of Rivendell", "{2}{U}");
        int Tempted() => game.P0().RingTempted;
        Assert.Equal(("1", 0), (Scried(game), Tempted()));
        Foe(game); Settle(game);
        Assert.Equal(("1", 0), (Scried(game), Tempted()));
        var mine = Mine(game); Settle(game);
        Assert.Equal(("1,1", 1, mine), (Scried(game), Tempted(), game.P0().RingBearer));
        Mine(game); Settle(game);
        Assert.Equal(("1,1,1", 1), (Scried(game), Tempted()));
    }

    [Fact]
    public void Teething_Wurmlet_grows_at_the_first_artifact_each_turn()
    {
        var game = Start();
        var it = Play(game, "Teething Wurmlet", "{G}");
        Stone(game, P1); Settle(game);
        Assert.Equal("20 1/1", $"{Life(game)} {PT(game, it)}");
        Stone(game); Settle(game);
        Assert.Equal("21 2/2", $"{Life(game)} {PT(game, it)}");
        Stone(game); Settle(game);
        Assert.Equal(("22 2/2", false), ($"{Life(game)} {PT(game, it)}", Has(game, it, "Deathtouch")));
        Next(game, P1);
        var third = Stone(game); Settle(game);
        Assert.Equal(("23 3/3", true), ($"{Life(game)} {PT(game, it)}", Has(game, it, "Deathtouch")));
        Dies(game, third);
        Assert.False(Has(game, it, "Deathtouch"));
    }

    [Theory]
    [InlineData("P1", 1, true)]
    [InlineData("P1", 0, false)]
    [InlineData("P0", 3, true)]
    [InlineData("P0", 2, false)]
    public void Emeritus_of_Truce_is_prepared_when_outnumbered(string who, int foes, bool prepared)
    {
        var game = Start(new Do(who + "|Foe"));
        for (var i = 0; i < foes; i++) Foe(game, 4, 4);
        var it = Play(game, "Emeritus of Truce // Swords to Plowshares", "{1}{W}{W}");
        Assert.Equal("1 1/1 White Black Creature Inkling, Flying", Made(game, who == "P0" ? P0 : P1));
        Assert.Equal(prepared, CanSpend(game, it, "{W}", "a copy of its spell"));
        if (!prepared) return;
        Spend(game, it, "{W}", "a copy of its spell");
        Assert.Equal((foes - 1, 24, Zone.Battlefield), (On(game, "Foe", P1), Life(game, P1), In(game, it)));
        if (On(game, "Foe", P1) == 0) Foe(game);
        Assert.False(CanSpend(game, it, "{W}", "a copy of its spell"));
    }

    [Theory]
    [InlineData(17, "Nonland", 18, true)]
    [InlineData(18, "Forest", 18, true)]
    [InlineData(18, "Nonland", 19, false)]
    [InlineData(0, "Nonland", 1, false)]
    public void Amalia_explores_and_at_exactly_twenty_destroys_the_rest(int counters, string top, int after, bool destroyed)
    {
        var game = Start(new Do(no: "graveyard"));
        var it = Play(game, "Amalia Benavides Aguirre", "{W}{B}");
        if (counters > 0) Count(game, it, "+1/+1", counters);
        var (mine, foe) = (Mine(game), Foe(game));
        var card = Top(game, top == "Forest" ? Named("Forest") : Body("Nonland"));
        game.ChangeLife(P1, 1, "a play"); Settle(game);
        Assert.Equal(counters, Counters(game, it));
        Gain(game, 1);
        Assert.Equal((after, top == "Forest" ? Zone.Hand : Zone.Library, Zone.Battlefield), (Counters(game, it), In(game, card), In(game, it)));
        Assert.Equal(destroyed ? "Graveyard,Graveyard" : "Battlefield,Battlefield", Zones(game, mine, foe));
    }

    [Theory]
    [InlineData(18, Zone.Graveyard)]
    [InlineData(17, Zone.Battlefield)]
    public void Amalia_explores_even_when_she_is_gone(int counters, Zone others)
    {
        var game = Start();
        var it = Put(game, "Amalia Benavides Aguirre");
        Count(game, it, "+1/+1", counters);
        var (foe, card) = (Foe(game), Top(game, Body("Nonland")));
        game.ChangeLife(P0, 1, "a play"); game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Graveyard, others), (In(game, card), In(game, foe)));
    }

    [Theory]
    [InlineData(true, 17, Zone.Hand)]
    [InlineData(false, 20, Zone.Battlefield)]
    public void Amalia_asks_three_life_for_a_target(bool pays, int life, Zone zone)
    {
        var game = Start(null, new Do("Amalia Benavides Aguirre", yes: pays));
        var it = Put(game, "Amalia Benavides Aguirre");
        Cast(game, "Unsummon", P1);
        Assert.Equal((life, zone), (Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(10, 20)]
    [InlineData(11, 13)]
    [InlineData(12, 20)]
    public void Stensia_Uprising_bursts_at_thirteen_permanents(int others, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Stensia Uprising", "{2}{R}{R}");
        Lands(game, others); Foe(game);
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.End);
        Assert.Equal(("1 1/1 Red Creature Human", life, life == 13 ? Zone.Graveyard : Zone.Battlefield), (Made(game), Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(4, 1, Zone.Battlefield)]
    [InlineData(3, 5, Zone.Exile)]
    [InlineData(1, 5, Zone.Exile)]
    public void Stillness_in_Motion_refills_an_empty_library(int library, int after, Zone zone)
    {
        var game = Start(new Do("A|B|C|D"));
        var it = Play(game, "Stillness in Motion", "{1}{U}");
        var ids = new[] { "A", "B", "C", "D" }.Select(x => Grave(game, Trick(x))).ToArray();
        Empty(game, library);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(library, Library(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((after, zone), (Library(game), In(game, it)));
        Assert.Equal(after == 5, ids.All(x => In(game, x) == Zone.Library));
    }

    [Fact]
    public void Jerren_bleeds_for_each_nontoken_Human()
    {
        var game = Start(new Do("Bear|Foe"));
        var it = Play(game, "Jerren, Corrupted Bishop // Ormendahl, the Corrupter", "{2}{B}");
        Assert.Equal(("1 1/1 White Creature Human", 19), (Made(game), Life(game)));
        Dies(game, Tokens(game)[0].Id);
        Dies(game, Mine(game));
        Dies(game, Foe(game, type: "Human"));
        Assert.Equal(("", 19), (Made(game), Life(game)));
        Dies(game, Mine(game, type: "Human"));
        Assert.Equal(("1 1/1 White Creature Human", 18), (Made(game), Life(game)));
        Mine(game, name: "Bear"); Foe(game, type: "Human");
        Dies(game, Tokens(game)[0].Id);
        Pay(game, it, "{2}");
        Assert.True(Has(game, it, "Lifelink"));
        Next(game, P1);
        Assert.False(Has(game, it, "Lifelink"));
        Dies(game, it);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(13, true, true)]
    [InlineData(13, false, false)]
    [InlineData(12, true, false)]
    [InlineData(14, true, false)]
    public void Jerren_becomes_Ormendahl_at_thirteen_life(int life, bool pays, bool after)
    {
        var game = Start(new Do(yes: pays));
        var it = Put(game, "Jerren, Corrupted Bishop // Ormendahl, the Corrupter"); Settle(game);
        Lives(game, life);
        game.Emit(new StepBegan(Step.End, P0));
        Pool(game, "{4}{B}{B}");
        Settle(game);
        Assert.Equal((after, after ? 0 : 6), (game.State.Object(it).Transformed, game.P0().Pool.Total));
        if (!after) return;
        Assert.Equal(("6/6", "Flying,Lifelink,Trample"), (PT(game, it), string.Join(",", Now(game, it).Keywords.Order())));
        Pay(game, it);
        Assert.Equal((1, "", Zone.Battlefield), (Hand(game), Made(game), In(game, it)));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(5, "{G}", 1)]
    [InlineData(6, "{G}", 2)]
    [InlineData(9, "{W}", 0)]
    public void Yorvo_grows_with_other_green_creatures(int power, string cost, int grows)
    {
        var game = Start();
        var it = Play(game, "Yorvo, Lord of Garenbrig", "{G}{G}{G}");
        Assert.Equal((4, "4/4"), (Counters(game, it), PT(game, it)));
        Foe(game, 9, 9); Settle(game);
        Mine(game, power, 9, cost: cost); Settle(game);
        Assert.Equal(4 + grows, Counters(game, it));
    }

    [Fact]
    public void Yorvo_remembers_the_power_of_one_that_died()
    {
        var game = Start();
        var it = Enter(game, "Yorvo, Lord of Garenbrig");
        var mine = Mine(game, 4, 2);
        game.CheckStateAndTriggers();
        game.Emit(new CountersChanged(mine, "+1/+1", 2));
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(6, Counters(game, it));
    }

    [Theory]
    [InlineData("{4}", true, "1 2/2 White Creature Spirit, Flying")]
    [InlineData("{3}", true, "1 1/1 White Creature Spirit, Flying")]
    [InlineData("{4}", false, "")]
    public void Summoners_Sending_sends_a_dead_creature_on(string cost, bool yes, string made)
    {
        var game = Start(new Do("Spell|Dead", yes: yes));
        Play(game, "Summoner's Sending", "{1}{W}");
        var (dead, spell) = (Grave(game, Body("Dead", cost: cost), P1), Grave(game, Trick("Spell")));
        Begin(game, Step.End, P1);
        Assert.Equal("", Made(game));
        Begin(game, Step.End);
        Assert.Equal((made, yes ? Zone.Exile : Zone.Graveyard, Zone.Graveyard), (Made(game), In(game, dead), In(game, spell)));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]
    public void Yavimaya_Bloomsage_learns_to_channel(int power, bool prepared)
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Yavimaya Bloomsage // Channel", "{2}{G}");
        var mine = Mine(game, power, 7); Foe(game);
        Assert.False(CanSpend(game, it, "{G}{G}", "a copy of its spell"));
        Begin(game, Step.End);
        Assert.Equal(1, Counters(game, mine));
        Assert.False(CanSpend(game, it, "{G}{G}", "a copy of its spell"));
        Turn(game, P1); Turn(game, P0);
        Assert.Equal((prepared, false), (CanSpend(game, it, "{G}{G}", "a copy of its spell"), CanSpend(game, it, "{G}{1}", "a copy of its spell")));
        if (!prepared) return;
        Spend(game, it, "{G}{G}", "a copy of its spell");
        bool Channels() { game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Text.Contains("life")); }
        for (var i = 0; i < 2; i++)
        {
            Assert.True(Channels());
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Text.Contains("life")), P0);
        }
        Assert.Equal((18, 2, 2), (Life(game), game.P0().Pool.Total, game.P0().Pool.Colorless));
        Assert.False(CanSpend(game, it, "{G}{G}", "a copy of its spell"));
        Next(game, P1);
        Assert.False(Channels());
    }

    [Theory]
    [InlineData(3, 1, 0, 20)]
    [InlineData(4, 1, 1, 20)]
    [InlineData(6, 1, 1, 17)]
    [InlineData(0, 0, 0, 20)]
    public void Eshki_looks_at_the_power_of_your_creature_spells(int power, int counters, int drawn, int life)
    {
        var game = Start();
        var it = Play(game, "Eshki, Temur's Roar", "{G}{U}{R}");
        Assert.Equal(0, Counters(game, it));
        Cast(game, Body("Theirs", 6, 6) with { Keywords = ["Flash"] }, P1);
        Cast(game, power == 0 ? Trick() : Body("Spell", power, 1));
        Assert.Equal((counters, drawn, life, 20), (Counters(game, it), Hand(game), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(0, "2/2", 0)]
    [InlineData(1, "3/3", 0)]
    [InlineData(2, "4/4", 1)]
    public void Jor_Kadeen_counts_the_equipped(int equipped, string size, int drawn)
    {
        var game = Start();
        var it = Play(game, "Jor Kadeen, First Goldwarden", "{R}{W}");
        for (var i = 0; i < equipped; i++) Gear(game, Mine(game), "Gear" + i);
        if (equipped > 0) Gear(game, game.Find("Mine").Id, "Second");
        Gear(game, Foe(game), "Theirs");
        Declare(game, it);
        Assert.Equal((size, drawn, true), (PT(game, it), Hand(game), Has(game, it, "Trample")));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Dormant_Grove_wakes_when_a_creature_is_tough(int toughness, bool woken)
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Dormant Grove // Gnarled Grovestrider", "{3}{G}");
        var (mine, foe) = (Mine(game, 1, toughness), Foe(game, 9, 9));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(0, Counters(game, mine));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((1, woken), (Counters(game, mine), game.State.Object(it).Transformed));
        Assert.Equal((woken, false), (Has(game, mine, "Vigilance"), Has(game, foe, "Vigilance")));
        if (woken) Assert.Equal(("3/6 Green Creature Treefolk", true), (Looks(game, it), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData(6, true, true)]
    [InlineData(6, false, true)]
    [InlineData(5, true, false)]
    public void Atemsis_wins_with_six_mana_values_in_hand(int values, bool combat, bool wins)
    {
        var game = Start();
        var it = Play(game, "Atemsis, All-Seeing", "{3}{U}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        Held(game, Named("Forest"));
        for (var i = 1; i < values; i++) Held(game, Trick("Card" + i, $"{{{i}}}"));
        Held(game, Trick("Again", "{1}"));
        Hit(game, it, P0, 1);
        Assert.False(game.State.Over);
        Hit(game, it, P1, 1, combat);
        Assert.Equal((wins, wins ? P0 : null), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Atemsis_draws_two_and_discards_one()
    {
        var game = Start(new Do("Junk"));
        var (it, junk) = (Put(game, "Atemsis, All-Seeing"), Held(game, Trick("Junk")));
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, junk)));
    }

    [Theory]
    [InlineData(5, true, 18, 1)]
    [InlineData(5, false, 20, 0)]
    [InlineData(4, true, 20, 0)]
    public void Sanguine_Spy_pays_for_a_card_with_five_mana_values_buried(int values, bool yes, int life, int hand)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Sanguine Spy", "{2}{B}");
        Assert.True(Has(game, it, "Menace") && Has(game, it, "Lifelink"));
        Grave(game, Named("Forest"));
        for (var i = 1; i < values; i++) Grave(game, Trick("Card" + i, $"{{{i}}}"));
        Grave(game, Trick("Again", "{1}")); Grave(game, Trick("Theirs", "{9}"), P1);
        Begin(game, Step.End, P1);
        Assert.Equal(20, Life(game));
        Begin(game, Step.End);
        Assert.Equal((life, hand), (Life(game), Hand(game)));
    }

    [Fact]
    public void Sanguine_Spy_sacrifices_another_creature_to_surveil()
    {
        var game = Start(new Do("Foe|Sanguine Spy|Mine"));
        var it = Put(game, "Sanguine Spy"); Foe(game);
        Assert.False(Offered(game, it, "{1}"));
        var (mine, top) = (Mine(game), game.P0().Library[0]);
        Pay(game, it, "{1}");
        Assert.Equal(("Graveyard,Graveyard", "1"), (Zones(game, mine, top), Scried(game, surveil: true)));
    }

    [Theory]
    [InlineData(6, 0, true)]
    [InlineData(5, 0, false)]
    [InlineData(0, 8, true)]
    public void Mechanized_Production_wins_with_eight_of_a_name(int alike, int others, bool wins)
    {
        var game = Start(new Do("Theirs|Cog"));
        var cog = Stone(game, name: "Cog");
        Stone(game, P1, "Theirs");
        var it = Play(game, "Mechanized Production", "{2}{U}{U}");
        Assert.Equal(cog, game.State.Object(it).AttachedTo);
        for (var i = 0; i < alike; i++) Stone(game, name: "Cog");
        for (var i = 0; i < others; i++) Stone(game, name: "Other");
        Stone(game, P1, "Cog"); Put(game, Thing("Cog", "{2}", "Enchantment"), P0);
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(("1 Colorless Artifact", "Cog", wins), (Made(game), Tokens(game)[0].Card.Name, game.State.Over));
        if (wins) Assert.Equal(P0, game.State.Winner);
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 0)]
    public void Finneas_raises_Rabbits_and_tokens(int power, int drawn)
    {
        var game = Start();
        var it = Play(game, "Finneas, Ace Archer", "{G}{W}");
        var (rabbit, token, bear, foe) = (Mine(game, 1, 1, type: "Rabbit"), Token(game, Body("Token", 2, 2)), Mine(game, power, 2), Foe(game, 9, 9, type: "Rabbit"));
        Declare(game, it);
        Assert.Equal(("2/2 2/2 3/3 " + power + "/2 9/9", drawn), (PTs(game, it, rabbit, token, bear, foe), Hand(game)));
        Assert.True(Has(game, it, "Reach") && Has(game, it, "Vigilance"));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Cantankerous_Captain_asks_for_power_eight(int power, bool menace)
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Cantankerous Captain", "{2}{R}");
        var mine = Mine(game, power, 1); Foe(game, 9, 9);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(($"{power + 1}/1", menace, "2/3", false), (PT(game, mine), Has(game, mine, "Menace"), PT(game, it), Has(game, it, "Menace")));
        Next(game, P1);
        Assert.Equal(($"{power}/1", false), (PT(game, mine), Has(game, mine, "Menace")));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    public void Eagle_of_Deliverance_guards_another_creature(int power, int drawn)
    {
        var game = Start(new Do("Foe|Eagle of Deliverance|Mine"));
        var mine = Mine(game, power, 2); Foe(game);
        var it = Play(game, "Eagle of Deliverance", "{4}{W}{W}");
        Assert.Equal((1, true, drawn, true), (Counters(game, mine, "indestructible"), Has(game, mine, "Indestructible"), Hand(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(2, 0, false, "Exile", 1)]
    [InlineData(3, 0, false, "Exile", 0)]
    [InlineData(2, 1, false, "Exile", 0)]
    [InlineData(2, 0, true, "Battlefield", 0)]
    public void Driftgloom_Coyote_exiles_and_grows_over_the_weak(int power, int counter, bool gone, string zone, int counters)
    {
        var game = Start(new Do("Mine|Foe"));
        Mine(game);
        var foe = Foe(game, power, 2);
        if (counter > 0) Count(game, foe, "+1/+1", counter);
        var it = gone ? Cast(game, "Driftgloom Coyote", settle: false) : Play(game, "Driftgloom Coyote", "{3}{W}{W}");
        if (gone)
        {
            ResolveTop(game);
            game.MoveToZone(it, Zone.Graveyard);
            Settle(game);
        }
        Assert.Equal((zone, counters), (Zones(game, foe), Counters(game, it)));
        if (gone) return;
        Dies(game, it);
        Assert.Equal("Battlefield", Zones(game, foe));
    }

    [Theory]
    [InlineData(11, 1)]
    [InlineData(12, 0)]
    public void Spawn_of_Mayhem_burns_both_and_grows_at_ten(int life, int counters)
    {
        var game = Start();
        var it = Play(game, "Spawn of Mayhem", "{2}{B}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        Lives(game, life, 5);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal($"{life}:5", Lives(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(($"{life - 1}:4", counters), (Lives(game), Counters(game, it)));
    }

    [Fact]
    public void Spawn_of_Mayhem_is_cheaper_as_a_spectacle()
    {
        var game = Start();
        var it = Put(game, "Spawn of Mayhem", P0, Zone.Hand);
        game.ChangeLife(P0, -1, "a play");
        Assert.False(CanSpend(game, it, "{1}{B}{B}", "with spectacle"));
        game.ChangeLife(P1, -1, "a play");
        Spend(game, it, "{1}{B}{B}", "with spectacle");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Lone_Revenant_looks_at_four_cards_when_alone(bool company)
    {
        var game = Start(new Do("Pick"));
        var it = Play(game, "Lone Revenant", "{3}{U}{U}");
        Assert.True(Has(game, it, "Hexproof"));
        Foe(game); if (company) Mine(game);
        var fifth = Top(game, Trick("Fifth"));
        var rest = new[] { "X", "Y", "Z" }.Select(x => Top(game, Trick(x))).ToList();
        rest.Insert(1, Top(game, Trick("Pick")));
        Fight(game, [it]);
        Assert.Equal((16, company ? Zone.Library : Zone.Hand), (Life(game, P1), In(game, rest[1])));
        Assert.Equal(!company, game.P0().Library[0] == fifth);
        if (!company) Assert.Equal(rest.Where((_, i) => i != 1).OrderBy(x => x.Value), game.P0().Library.TakeLast(3).OrderBy(x => x.Value));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Errand_Rider_of_Gondor_serves_a_legend(bool legend, int hand)
    {
        var game = Start(new Do("Junk"));
        var junk = Held(game, Trick("Junk"));
        Put(game, Body("Theirs") with { Supertypes = ["Legendary"] }, P1);
        Put(game, Thing("Relic", "{2}", "Artifact") with { Supertypes = ["Legendary"] }, P0);
        if (legend) Put(game, Body("Legend") with { Supertypes = ["Legendary"] }, P0);
        Play(game, "Errand-Rider of Gondor", "{2}{W}");
        Assert.Equal((hand, legend ? Zone.Hand : Zone.Library), (Hand(game), In(game, junk)));
        if (!legend) Assert.Equal(junk, game.P0().Library[^1]);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void Tatyova_wakes_a_land_for_good_with_seven(int lands, bool woken)
    {
        var game = Start(new Do("Theirs|Mark"));
        var it = Play(game, "Tatyova, Steward of Tides", "{G}{G}{U}");
        Lands(game, lands - 1);
        var mark = Put(game, Named("Forest") with { Name = "Mark" }, P0);
        Put(game, Named("Forest") with { Name = "Theirs" }, P1);
        game.Emit(new Tapped(mark));
        PlayLand(game, "Forest");
        Assert.Equal(woken ? "3/3 Colorless Creature Land Elemental Forest" : "Colorless Land Forest", Looks(game, mark));
        Assert.Equal((woken, woken, false), (Has(game, mark, "Haste"), Has(game, mark, "Flying"), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal(woken, Now(game, mark).IsCreature);
    }

    [Theory]
    [InlineData(8, true, 8)]
    [InlineData(7, true, 0)]
    [InlineData(9, false, 9)]
    public void Nine_Fingers_Keene_looks_for_Gates(int gates, bool takes, int hand)
    {
        var gate = Named("Forest") with { Name = "Gate", Supertypes = [], Subtypes = ["Gate"] };
        var game = Start(new Do("Gate", yes: takes, few: true));
        var it = Play(game, "Nine-Fingers Keene", "{1}{B}{G}{U}");
        Assert.True(Has(game, it, "Menace"));
        for (var i = 0; i < gates; i++) Put(game, gate, P0);
        for (var i = 0; i < 9; i++) Put(game, gate, P1);
        var top = Library(game, P0, 7).Append(Top(game, gate)).Append(Top(game, Trick("Spell"))).ToList();
        Fight(game, [it]);
        Assert.Equal((hand, gates + (takes ? 1 : 0)), (Hand(game), On(game, "Gate")));
        Assert.Equal(takes ? Zone.Battlefield : Zone.Hand, In(game, top[7]));
        if (hand == 0) Assert.Equal(top.Where((_, i) => i != 7).OrderBy(x => x.Value), game.P0().Library.TakeLast(8).OrderBy(x => x.Value));
    }

    [Fact]
    public void Nine_Fingers_Keene_asks_nine_life_for_a_target()
    {
        var game = Start(null, new Do("Nine-Fingers Keene"));
        var it = Put(game, "Nine-Fingers Keene");
        Cast(game, "Unsummon", P1);
        Assert.Equal((11, Zone.Hand), (Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(3, Zone.Graveyard, 20)]
    [InlineData(4, Zone.Hand, 20)]
    [InlineData(8, Zone.Hand, 16)]
    public void Golbez_returns_a_creature_card_and_drains(int artifacts, Zone zone, int life)
    {
        var game = Start(new Do("Theirs|Spell|Dead"));
        Play(game, "Golbez, Crystal Collector", "{U}{B}");
        Stone(game); Settle(game);
        Assert.Equal("1", Scried(game, surveil: true));
        Stone(game, P1); Settle(game);
        Assert.Equal("1", Scried(game, surveil: true));
        Stones(game, artifacts - 1); Stones(game, 8, P1); Settle(game);
        var (dead, spell) = (Grave(game, Body("Dead", 4, 1)), Grave(game, Trick("Spell")));
        Grave(game, Body("Theirs", 9, 9), P1);
        Begin(game, Step.End);
        Assert.Equal((zone, Zone.Graveyard, life, 20), (In(game, dead), In(game, spell), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("now", 2, true, 1)]
    [InlineData("now", 1, true, 0)]
    [InlineData("before", 5, false, 0)]
    [InlineData("theirs", 5, false, 0)]
    public void Eowyn_calls_knights_when_a_Human_has_come(string when, int others, bool knights, int drawn)
    {
        var game = Start();
        for (var i = 0; i < others; i++) Mine(game, type: "Human");
        if (when == "before") Mine(game, type: "Human");
        Turn(game, P1); Turn(game, P0);
        var it = Play(game, "Éowyn, Shieldmaiden", "{2}{U}{R}{W}");
        Mine(game);
        if (when == "now") Mine(game, type: "Human");
        if (when == "theirs") Foe(game, type: "Human");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((knights ? "2 2/2 Red Creature Human Knight, Haste, Trample" : "", drawn, true), (Made(game), Hand(game), Has(game, it, "FirstStrike")));
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(11, false)]
    public void Gallifrey_Stands_with_thirteen_Doctors(int doctors, bool wins)
    {
        var game = Start(new Do("Companion|Held"));
        var (buried, other, theirs) = (Grave(game, Body("Buried", type: "Doctor")), Grave(game, Body("Other")), Grave(game, Body("Theirs", type: "Doctor"), P1));
        Play(game, "Gallifrey Stands", "{4}{W}{U}");
        Assert.Equal("Hand,Graveyard,Graveyard", Zones(game, buried, other, theirs));
        var (held, companion) = (Held(game, Body("Held", type: "Doctor")), Held(game, Body("Companion", type: "Human")));
        for (var i = 0; i < doctors; i++) Mine(game, type: "Doctor");
        Foe(game, type: "Doctor");
        Begin(game, Step.Upkeep, P1);
        Assert.False(game.State.Over);
        Begin(game, Step.Upkeep);
        Assert.Equal(("Hand,Battlefield,Hand", wins), (Zones(game, buried, held, companion), game.State.Over));
        if (wins) Assert.Equal(P0, game.State.Winner);
    }

    [Theory]
    [InlineData(2, "3/2", false)]
    [InlineData(3, "4/3", true)]
    public void Slimy_Piper_grows_more_in_company(int others, string size, bool indestructible)
    {
        var game = Start();
        var it = Play(game, "Slimy Piper", "{1}{G}");
        for (var i = 0; i < others; i++) Mine(game);
        for (var i = 0; i < 4; i++) Foe(game);
        Declare(game, it);
        Assert.Equal((size, indestructible), (PT(game, it), Has(game, it, "Indestructible")));
        Next(game, P1);
        Assert.Equal(("2/1", false), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData(3, 9)]
    [InlineData(2, 19)]
    public void Dark_Leo_and_Shredder_halve_a_life_with_five_Ninjas(int others, int life)
    {
        var game = Start();
        var it = Play(game, "Dark Leo & Shredder", "{W}{B}");
        for (var i = 0; i < others; i++) Mine(game, type: "Ninja");
        for (var i = 0; i < 3; i++) Foe(game, type: "Ninja");
        var bear = Mine(game, name: "Bear");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((true, false, false), (Has(game, it, "Deathtouch"), Has(game, game.Find("Mine").Id, "Deathtouch"), Has(game, bear, "Deathtouch")));
        Finish(game, [it]);
        Assert.Equal(("1 1/1 Black Creature Ninja", life, 20), (Made(game), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Dark_Leo_and_Shredder_sneak_in()
    {
        var game = Start();
        var (mine, it) = (Mine(game), Put(game, "Dark Leo & Shredder", P0, Zone.Hand));
        Declare(game, mine);
        Combat(game, Step.DeclareBlockers, [mine]);
        Spend(game, it, "{W}{B}", "with sneak");
        Assert.Equal((Zone.Hand, true), (In(game, mine), Attacking(game, it)));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal((19, 1), (Life(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData(6, true, Zone.Battlefield)]
    [InlineData(5, true, Zone.Exile)]
    [InlineData(6, false, Zone.Exile)]
    public void Rabble_Rousing_plays_its_hidden_card_with_ten_creatures(int others, bool yes, Zone zone)
    {
        var game = Start(new Do("Hidden", yes: yes));
        var rest = Enumerable.Range(0, 2).Select(x => Top(game, Trick("Other" + x))).ToList();
        var hidden = Top(game, Body("Hidden", cost: "{9}"));
        rest.AddRange(Enumerable.Range(2, 2).Select(x => Top(game, Trick("Other" + x))));
        Play(game, "Rabble Rousing", "{4}{W}");
        Assert.Equal((Zone.Exile, true), (In(game, hidden), game.State.Object(hidden).FaceDown));
        Assert.Equal(rest.OrderBy(x => x.Value), game.P0().Library.TakeLast(4).OrderBy(x => x.Value));
        var attackers = new[] { Mine(game), Mine(game) };
        for (var i = 0; i < others; i++) Mine(game);
        Foe(game);
        Pool(game, "");
        Declare(game, attackers);
        Assert.Equal(("2 1/1 White Green Creature Citizen", zone), (Made(game), In(game, hidden)));
    }

    [Theory]
    [InlineData(0, "1/1", false)]
    [InlineData(1, "3/2", false)]
    [InlineData(3, "3/2", true)]
    public void Toolcraft_Exemplar_likes_artifacts(int artifacts, string size, bool first)
    {
        var game = Start();
        var it = Play(game, "Toolcraft Exemplar", "{W}");
        Stones(game, artifacts); Stones(game, 3, P1);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("1/1", PT(game, it));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((size, first), (PT(game, it), Has(game, it, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("1/1", false), (PT(game, it), Has(game, it, "FirstStrike")));
    }

    [Theory]
    [InlineData(0, "4 1/1 Black Creature Rat", "1/1")]
    [InlineData(1, "4 3/1 Black Creature Rat", "3/1")]
    public void Ogre_Chitterlord_leads_five_Rats(int rats, string made, string size)
    {
        var game = Start();
        for (var i = 0; i < rats; i++) Mine(game, 1, 1, "Rat", "Rat");
        var (bear, foe) = (Mine(game), Foe(game, type: "Rat"));
        var it = Play(game, "Ogre Chitterlord", "{4}{R}{R}");
        Assert.Equal((true, 2, "1/1"), (Has(game, it, "Menace"), Tokens(game).Count, PT(game, Tokens(game)[0].Id)));
        Declare(game, it);
        Assert.StartsWith(made, Made(game));
        Assert.Equal("2/2 2/2", PTs(game, bear, foe));
        if (rats > 0) Assert.Equal(size, PT(game, game.Find("Rat", Zone.Battlefield).Id));
        Turn(game, P1);
        var token = Tokens(game)[0].Id;
        Assert.Equal("1/1", PT(game, token));
        Declare(game, foe);
        Combat(game, Step.DeclareBlockers, [foe], (token, foe));
        Assert.False(game.State.Object(token).Blocks(foe));
    }

    [Theory]
    [InlineData("theirs", 2, true)]
    [InlineData("theirs", 1, false)]
    [InlineData("mine", 2, false)]
    public void Hunt_the_Mark_pays_for_a_death_and_finds_Yiazmat(string whose, int treasures, bool found)
    {
        var game = Start(new Do(whose == "theirs" ? "Foe" : "Mine"));
        var (mine, foe) = (Mine(game), Foe(game, 9, 9));
        for (var i = 0; i < treasures; i++) Put(game, Thing("Treasure", "", "Artifact") with { Subtypes = ["Treasure"] }, P0);
        var it = Play(game, "Sidequest: Hunt the Mark // Yiazmat, Ultimate Mark", "{3}{B}{B}");
        Assert.Equal(whose == "theirs" ? "Battlefield,Graveyard" : "Graveyard,Battlefield", Zones(game, mine, foe));
        Begin(game, Step.End);
        Assert.Equal((whose == "theirs" ? 1 : 0, found), (Tokens(game).Count, game.State.Object(it).Transformed));
        if (!found) return;
        Assert.Equal("5/6 Black Creature Dragon", Looks(game, it));
        Pool(game, "{1}{B}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, true, true), (In(game, mine), Has(game, it, "Indestructible"), Tapped(game, it)));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Kuja_gathers_wizards_and_doubles_what_they_deal(int wizards, bool trance)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Kuja, Genome Sorcerer // Trance Kuja, Fate Defied", "{2}{B}{R}");
        for (var i = 0; i < wizards; i++) Mine(game, 1, 1, "Mage", "Wizard");
        for (var i = 0; i < 3; i++) Foe(game, type: "Wizard");
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.End);
        Assert.Equal(("0/1 Black Creature Wizard", true, trance), (Looks(game, Assert.Single(Tokens(game)).Id), Tokens(game)[0].Tapped, game.State.Object(it).Transformed));
        game.Emit(new StepBegan(Step.Main2, P0));
        Cast(game, Body("Spell")); Cast(game, Trick(type: "Instant"), P1);
        Assert.Equal("20:20", Lives(game));
        Cast(game, Trick(type: "Instant"));
        Assert.Equal(trance ? 18 : 19, Life(game, P1));
        var life = Life(game, P1);
        Hit(game, game.Find("Mage").Id, P1, 1); Hit(game, it, P1, 2); Hit(game, Mine(game), P1, 1);
        Assert.Equal(life - (trance ? 7 : 4), Life(game, P1));
        var foe = game.State.Battlefield.First(x => x.Controller == P1).Id;
        Hit(game, it, foe, 1); Hit(game, foe, P0, 2);
        Assert.Equal((trance ? Zone.Graveyard : Zone.Battlefield, 18), (In(game, foe), Life(game)));
    }

    [Fact]
    public void Docent_of_Perfection_becomes_the_Final_Iteration()
    {
        var game = Start();
        var it = Play(game, "Docent of Perfection // Final Iteration", "{3}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Body("Spell")); Cast(game, Trick(type: "Instant"), P1);
        Assert.Equal("", Made(game));
        Cast(game, Trick()); Cast(game, Trick(type: "Instant"));
        Assert.Equal(("2 1/1 Blue Creature Human Wizard", false), (Made(game), game.State.Object(it).Transformed));
        var foe = Foe(game, type: "Wizard");
        Cast(game, Trick());
        Assert.Equal(("3 3/2 Blue Creature Human Wizard, Flying", true, "2/2"), (Made(game), game.State.Object(it).Transformed, PT(game, foe)));
        Assert.Equal(("6/5", true), (PT(game, it), Has(game, it, "Flying")));
        Cast(game, Trick());
        Assert.Equal((4, true), (Tokens(game).Count, game.State.Object(it).Transformed));
    }

    [Fact]
    public void Dowsing_Device_points_at_a_creature_and_finds_a_grotto()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Dowsing Device // Geode Grotto", "{1}{R}");
        Assert.Equal(("3/2", true), (PT(game, mine), Has(game, mine, "Haste")));
        Stone(game, P1); Settle(game);
        Assert.Equal("3/2", PT(game, mine));
        Stone(game); Settle(game); Stone(game); Settle(game);
        Assert.Equal(("5/2", false), (PT(game, mine), game.State.Object(it).Transformed));
        Stone(game); Settle(game);
        Assert.Equal(("6/2", true, "2/2"), (PT(game, mine), game.State.Object(it).Transformed, PT(game, foe)));
        Next(game, P1); Next(game, P0);
        Assert.Equal(("2/2", false, "R"), (PT(game, mine), Has(game, mine, "Haste"), TapsFor(game, it)));
        Turn(game, P0);
        OnlyAsASorcery(game, it, "{2}{R}{T}");
    }

    [Fact]
    public void Geode_Grotto_lends_power_for_each_artifact()
    {
        var game = Start(new Do("Foe"));
        var (it, foe) = (Put(game, "Dowsing Device // Geode Grotto"), Foe(game));
        game.Emit(new Transformed(it));
        Stones(game, 3); Stones(game, 2, P1);
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal(("5/2", true), (PT(game, foe), Has(game, foe, "Haste")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData(2, true, 2, Zone.Graveyard)]
    [InlineData(2, false, 1, Zone.Hand)]
    [InlineData(1, true, 1, Zone.Hand)]
    public void Vaultguard_Trooper_trades_a_hand_for_two_cards(int tapped, bool yes, int hand, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Vaultguard Trooper", "{4}{R}");
        for (var i = 0; i < 3; i++) { var id = Mine(game); if (i < tapped) game.Emit(new Tapped(id)); game.Emit(new Tapped(Foe(game))); }
        Lands(game, 1);
        var card = Held(game, Trick("Card"));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Hand, In(game, card));
        Begin(game, Step.End);
        Assert.Equal((hand, zone), (Hand(game), In(game, card)));
    }

    [Theory]
    [InlineData("Hero", 22)]
    [InlineData("Human", 20)]
    [InlineData("foe", 20)]
    public void Hero_in_Training_looks_up_to_another_Hero(string other, int life)
    {
        var game = Start();
        if (other == "foe") Foe(game, type: "Hero"); else Mine(game, type: other);
        Play(game, "Hero in Training", "{2}{W}");
        Assert.Equal((1, life), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Zombie", true, 1, Zone.Graveyard)]
    [InlineData("Zombie", false, 1, Zone.Hand)]
    [InlineData("Horror", true, 1, Zone.Hand)]
    public void Lamplighter_of_Selhoff_sorts_cards_beside_another_Zombie(string other, bool yes, int hand, Zone zone)
    {
        var game = Start(new Do("Junk", yes: yes));
        var junk = Held(game, Trick("Junk"));
        Mine(game, type: other); Foe(game, type: "Zombie");
        Play(game, "Lamplighter of Selhoff", "{4}{U}");
        Assert.Equal((hand, zone), (Hand(game), In(game, junk)));
        Assert.Equal(zone == Zone.Graveyard ? 39 : 40, Library(game));
    }

    [Theory]
    [InlineData("Knight", 1)]
    [InlineData("Human", 0)]
    [InlineData("foe", 0)]
    public void Protocol_Knight_stuns_beside_another_Knight(string other, int stun)
    {
        var game = Start(new Do("Mine|Foe"));
        if (other == "foe") Foe(game, name: "Other", type: "Knight"); else Mine(game, type: other);
        var foe = Foe(game);
        Play(game, "Protocol Knight", "{3}{U}");
        Assert.Equal((true, stun), (Tapped(game, foe), Counters(game, foe, "stun")));
        Turn(game, P1, Step.Untap);
        Assert.Equal(stun == 1, Tapped(game, foe));
    }
}
