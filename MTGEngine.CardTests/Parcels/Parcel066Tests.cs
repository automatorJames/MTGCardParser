using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 066: triggers whose X is a power, a toughness, or a count of what is controlled, attacking, buried or has happened.</summary>
public sealed class Parcel066Tests : CardPlay
{
    const int Prototype = -23;

    /// <summary>Answers each choice of targets with a list of its own ("A;B|C"), the last one from then on, and shares out what is divided.</summary>
    sealed class Picks(string wants, params int[] shares) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants.Split(';'));
        readonly Queue<int> _shares = new(shares);

        public Do Rest { get; } = new(wants.Split(';')[^1], few: true);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets when _wants.Count > 0 => new Do(_wants.Dequeue(), few: true).Decide(state, decision),
            ChooseNumber divided when divided.Prompt.StartsWith("Divide") && _shares.Count > 0 => new(Number: _shares.Dequeue()),
            _ => Rest.Decide(state, decision),
        };
    }

    /// <summary>Says no to the first question, and yes from then on.</summary>
    sealed class NoAtFirst : IDecisionMaker
    {
        readonly Do _rest = new();
        bool _asked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not YesNo || _asked) return _rest.Decide(state, decision);
            _asked = true;
            return new DecisionResponse(Yes: false);
        }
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

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type) with { Supertypes = ["Legendary"] };

    static CardDefinition Robot(string name, int power = 1, int toughness = 1) => Body(name, power, toughness, "Robot", "{2}") with { Types = ["Artifact", "Creature"], Colors = [] };

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    /// <summary>Tapped lands: they count, and pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? owner = null)
    {
        ObjectId[] lands = [.. Enumerable.Range(0, count).Select(_ => Put(game, name, owner))];
        foreach (var land in lands) game.Emit(new Tapped(land));
        return lands;
    }

    /// <summary>An artifact that does nothing, and pays for nothing.</summary>
    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone", string cost = "{2}") => Put(game, Thing(name, cost, "Artifact"), owner ?? P0);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Scried(Game game, bool surveil = false) => string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == P0).Select(x => x.Top.Count + x.Bottom.Count));

    static int Milled(Game game, PlayerId of) => game.Log.OfType<Milled>().Count(x => x.Player == of);

    /// <summary>Taps each as an effect does.</summary>
    static void Taps(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Tap(id);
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
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved.</summary>
    static void Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking));
    }

    static void Finish(Game game, ObjectId[] attackers, params (ObjectId, ObjectId)[] blocks)
    {
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat }) Combat(game, step, attackers, blocks);
        game.Emit(new CombatEnded());
    }

    /// <summary>These attack (or, with none, a combat begins), and what triggered still waits on the stack.</summary>
    static void Waits(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(attackers.Length > 0 ? Step.DeclareAttackers : Step.BeginCombat, P0));
        foreach (var attacker in attackers) game.Emit(new Tapped(attacker));
        if (attackers.Length > 0) game.Emit(new AttackersDeclared(P0, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
    }

    /// <summary>With a trigger on the stack, its source grows by a counter and then dies; the trigger resolves.</summary>
    static void GrowsAndDies(Game game, ObjectId id)
    {
        game.Emit(new CountersChanged(id, "+1/+1", 1));
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
    }

    static bool For(Game game, ObjectId card, string mana, int? way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || x.Alternative == way));
    }

    /// <summary>Casts the card from where it is for this mana.</summary>
    static ObjectId As(Game game, ObjectId card, string mana, int? way = null, PlayerId? by = null, bool settle = true)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || x.Alternative == way)), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static void Go(Game game, Step step) => Combat(game, step, []);

    [Fact]
    public void Storm_shares_her_power_and_strikes_fliers_that_attack_her_controller()
    {
        var game = Start(new Do("Idle|Mine"));
        var (mine, idle) = (Mine(game), Mine(game, name: "Idle"));
        var (flier, walker) = (Foe(game, 1, 9, keywords: "Flying"), Foe(game, 1, 9, "Walker"));
        var storm = Play(game, "Storm, Queen of Wakanda", "{3}{G}{W}");
        Assert.True(Has(game, storm, "Flying"));
        Declare(game, storm, mine);
        Assert.Equal(("6/2 2/2 4/5", true, false, 0), (PTs(game, mine, idle, storm), Has(game, mine, "Flying"), Has(game, idle, "Flying"), Damage(game, storm)));
        Count(game, storm, "+1/+1", 1);
        Assert.Equal("6/2", PT(game, mine));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Flying")));
        Declare(game, flier, walker);
        Assert.Equal((5, 0), (Damage(game, flier), Damage(game, walker)));
    }

    [Theory]
    [InlineData(true, false, "4/4")]
    [InlineData(true, true, "5/5")]
    [InlineData(false, false, "2/2")]
    public void Resilient_Khenra_may_lend_its_power(bool yes, bool gone, string pt)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game);
        var khenra = Play(game, "Resilient Khenra", "{1}{G}", settle: false);
        ResolveTop(game);
        if (gone) GrowsAndDies(game, khenra);
        Settle(game);
        Assert.Equal(pt, PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Resilient_Khenra_comes_back_eternal_and_lends_four()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var khenra = Put(game, "Resilient Khenra", zone: Zone.Graveyard);
        OnlyAsASorcery(game, khenra, "{4}{G}{G}");
        Pay(game, khenra, "{4}{G}{G}");
        Assert.Equal(("4/4 Black Creature Jackal Wizard Zombie", "6/6", Zone.Exile), (Made(game), PT(game, mine), In(game, khenra)));
    }

    [Theory]
    [InlineData("counter", "3/3", "", "5/5")]
    [InlineData("Servo", "1/1", "1/1 Colorless Artifact Creature Servo, 1/1 Colorless Artifact Creature Servo", "3/3")]
    public void Cultivator_of_Blades_leads_the_other_attackers(string says, string pt, string made, string led)
    {
        var game = Start(new Do(says: says));
        var (mine, idle) = (Mine(game), Mine(game));
        var it = Play(game, "Cultivator of Blades", "{3}{G}{G}");
        Assert.Equal((pt, made), (PT(game, it), Made(game)));
        Declare(game, it, mine);
        Assert.Equal($"{led} 2/2 {pt}", PTs(game, mine, idle, it));
    }

    [Theory]
    [InlineData("Junk", "2/2", "3/3")]
    [InlineData("Forest", "1/1", "4/4")]
    public void Raffines_Silencer_connives_and_shrinks_a_foe_as_it_dies(string discards, string pt, string left)
    {
        var game = Start(new Do($"{discards}|Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 5, 5));
        Held(game, Creature("Junk"));
        var it = Play(game, "Raffine's Silencer", "{2}{B}");
        Assert.Equal((pt, 1), (PT(game, it), Hand(game)));
        Dies(game, it);
        Assert.Equal($"{left} 2/2", PTs(game, foe, mine));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("{6}{B}", 23, 0, "2/2")]
    [InlineData("{6}", 21, 1, "2/1")]
    public void Herbology_Instructor_heals_and_turns_into_a_Malady_Invoker(string mana, int life, int counters, string foe)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, theirs) = (Mine(game), Foe(game, 2, 5));
        var it = Play(game, "Herbology Instructor // Malady Invoker", "{1}{G}");
        Assert.Equal((23, "1/3"), (Life(game), PT(game, it)));
        Assert.False(Offered(game, it, "{5}"));
        OnlyAsASorcery(game, it, mana);
        Count(game, it, "+1/+1", counters);
        Pool(game, mana);
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(($"{3 + counters}/{3 + counters} Green Creature Phyrexian Treefolk", life, foe, "2/2", 0), (Looks(game, it).Replace("Black Green", "Green"), Life(game), PT(game, theirs), PT(game, mine), game.P0().Pool.Total));
        Turn(game, P1);
        Assert.Equal("2/5", PT(game, theirs));
    }

    [Theory]
    [InlineData(false, "3/3")]
    [InlineData(true, "4/4")]
    public void Wild_Beastmaster_lends_her_power_to_every_other_creature(bool gone, string pt)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Wild Beastmaster", "{2}{G}");
        Waits(game, it);
        Assert.Equal("2/2", PT(game, mine));
        if (gone) GrowsAndDies(game, it);
        else
        {
            Settle(game);
            Assert.Equal("1/1", PT(game, it));
        }
        Assert.Equal($"{pt} 2/2", PTs(game, mine, foe));
        if (!gone) return;
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("counter", "3/3", false, "5/2")]
    [InlineData("haste", "2/2", true, "4/2")]
    public void Gruul_Beastmaster_riots_and_lends_its_power(string says, string pt, bool haste, string lent)
    {
        var game = Start(new Do("Foe|Gruul Beastmaster|Mine", says: says));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Gruul Beastmaster", "{3}{G}");
        Assert.Equal((pt, haste), (PT(game, it), Has(game, it, "Haste")));
        Declare(game, it);
        Assert.Equal($"{lent} 2/2 {pt}", PTs(game, mine, foe, it));
    }

    [Fact]
    public void Hemosymbic_Mite_lends_its_power_as_it_becomes_tapped()
    {
        var game = Start(new Do("Foe|Hemosymbic Mite|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Hemosymbic Mite", "{G}");
        Taps(game, mine);
        Assert.Equal("2/2 1/1", PTs(game, mine, it));
        Taps(game, it);
        Taps(game, it);
        Assert.Equal("3/3 1/1 2/2", PTs(game, mine, it, foe));
        game.Untap(it);
        Count(game, it, "+1/+1", 2);
        Declare(game, it);
        Assert.Equal("6/6 3/3", PTs(game, mine, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("{2}{R}")]
    [InlineData("{2}{W}")]
    public void War_Machine_arms_another_creature_in_your_combat(string mana)
    {
        var game = Start(new Do("Foe|War Machine, Legacy of Iron|Mine"));
        var foe = Foe(game);
        var it = Play(game, "War Machine, Legacy of Iron", mana);
        Assert.True(Has(game, it, "Flying"));
        Go(game, Step.BeginCombat);
        Assert.Equal("1/3 2/2", PTs(game, it, foe));
        var mine = Mine(game);
        Count(game, it, "+1/+1", 1);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2", PT(game, mine));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("4/2 2/4 2/2", PTs(game, mine, it, foe));
    }

    [Theory]
    [InlineData("Brambleguard Captain", false, "4/3 2/2")]
    [InlineData("Mine", false, "2/3 4/2")]
    [InlineData("Mine", true, "-1/3 2/2")]
    public void Brambleguard_Captain_may_double_itself_and_never_takes_power(string who, bool dizzy, string pts)
    {
        var game = Start(new Do($"Foe|{who}"), new Do("Brambleguard Captain"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Brambleguard Captain", "{3}{R}");
        if (dizzy) Cast(game, "Dizzy Spell", P1);
        Go(game, Step.BeginCombat);
        Assert.Equal($"{pts} 2/2", PTs(game, it, mine, foe));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/3 2/2", PTs(game, it, mine));
    }

    [Fact]
    public void Golden_Tail_Trainer_makes_Auras_and_Equipment_cheaper()
    {
        var game = Start();
        var it = Play(game, "Golden-Tail Trainer", "{1}{G}{W}");
        CardDefinition blade = Thing("Blade", "{4}{W}", "Artifact") with { Subtypes = ["Equipment"] };
        var (sword, veil, rock, theirs) = (Held(game, blade), Held(game, Named("Pacifism")), Held(game, Thing("Rock", "{4}", "Artifact")), Held(game, blade with { Name = "Theirs" }, P1));
        Assert.Equal((false, true, false, true, false), (For(game, sword, "{2}{W}"), For(game, sword, "{3}{W}"), For(game, veil, "{1}"), For(game, veil, "{W}"), For(game, rock, "{3}")));
        Count(game, it, "+1/+1", 2);
        Assert.Equal((false, true, false), (For(game, sword, "{W}"), For(game, sword, "{1}{W}"), For(game, veil, "")));
        Turn(game, P1);
        Assert.False(For(game, theirs, "{3}{W}", by: P1));
    }

    [Fact]
    public void Golden_Tail_Trainer_leads_the_other_modified_creatures()
    {
        var game = Start();
        ObjectId counted = Mine(game), armed = Mine(game), veiled = Mine(game), cursed = Mine(game), plain = Mine(game), foe = Foe(game);
        var it = Play(game, "Golden-Tail Trainer", "{1}{G}{W}");
        Count(game, counted, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        Wear(game, "Bonesplitter", armed);
        Wear(game, "Pacifism", veiled);
        Wear(game, "Pacifism", cursed, P1);
        Count(game, it, "+1/+1", 1);
        Declare(game, it);
        Assert.Equal("5/5 6/4 4/4 2/2 2/2 3/3 2/4", PTs(game, counted, armed, veiled, cursed, plain, foe, it));
    }

    [Fact]
    public void Jyoti_grows_your_land_creatures_each_combat()
    {
        var game = Start();
        var it = Play(game, "Jyoti, Moag Ancient", "{2}{G}{U}");
        ObjectId arbor = Put(game, "Dryad Arbor"), theirs = Put(game, "Dryad Arbor", P1), mine = Mine(game);
        Assert.Empty(Tokens(game));
        Go(game, Step.BeginCombat);
        Assert.Equal("3/3 1/1 2/2 2/4", PTs(game, arbor, theirs, mine, it));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, arbor));
        Go(game, Step.BeginCombat);
        Assert.Equal("3/3 1/1", PTs(game, arbor, theirs));
    }

    [Fact]
    public void Firebird_leads_the_other_attackers()
    {
        var game = Start();
        var (mine, idle) = (Mine(game), Mine(game));
        var it = Play(game, "Firebird, Blazing Ranger", "{2}{R}");
        Assert.True(Has(game, it, "Flying"));
        Count(game, it, "+1/+1", 1);
        Declare(game, it, mine);
        Assert.Equal("4/2 2/2 2/4", PTs(game, mine, idle, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(false, "4/4")]
    [InlineData(true, "5/5")]
    public void Syr_Faren_lends_his_power_to_another_attacker(bool gone, string pt)
    {
        var game = Start(new Do("Idle|Syr Faren, the Hengehammer|Mine"));
        var (mine, idle) = (Mine(game), Mine(game, name: "Idle"));
        var it = Play(game, "Syr Faren, the Hengehammer", "{G}{G}");
        Waits(game, it, mine);
        if (gone) GrowsAndDies(game, it);
        else
        {
            Settle(game);
            Assert.Equal("2/2", PT(game, it));
        }
        Assert.Equal($"{pt} 2/2", PTs(game, mine, idle));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("{7}", -1, "4/6 Colorless", "8/6 2/2")]
    [InlineData("{2}{G}{G}", Prototype, "2/5 Green", "4/5 2/2")]
    public void Iron_Craw_Crusher_doubles_itself_in_either_size(string mana, int way, string looks, string pts)
    {
        var game = Start(new Do("Idle|Iron-Craw Crusher"));
        var idle = Mine(game, name: "Idle");
        var card = Held(game, Named("Iron-Craw Crusher"));
        Assert.False(For(game, card, "{6}"));
        Assert.False(For(game, card, "{3}{G}"));
        var it = As(game, card, mana, way);
        Assert.Equal($"{looks} Artifact Creature Wurm", Looks(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal(pts, PTs(game, it, idle));
    }

    [Fact]
    public void Iron_Craw_Crusher_may_help_another_attacker()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Enter(game, "Iron-Craw Crusher");
        Declare(game, it, mine);
        Assert.Equal("4/6 6/2", PTs(game, it, mine));
    }

    [Fact]
    public void Ouroboroid_grows_everything_by_its_power()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Ouroboroid", "{2}{G}{G}");
        Go(game, Step.BeginCombat);
        Assert.Equal("2/4 3/3 2/2", PTs(game, it, mine, foe));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/4 3/3 2/2", PTs(game, it, mine, foe));
        Turn(game, P0);
        Waits(game);
        GrowsAndDies(game, it);
        Assert.Equal("6/6", PT(game, mine));
    }

    [Theory]
    [InlineData(3, 0, 3)]
    [InlineData(3, 3, 6)]
    [InlineData(0, 0, 0)]
    public void Lifeblood_Hydra_leaves_life_and_cards_for_its_power(int x, int pumped, int gained)
    {
        var game = Start();
        var it = As(game, Held(game, Named("Lifeblood Hydra")), $"{{{x}}}{{G}}{{G}}{{G}}");
        if (x > 0)
        {
            Assert.Equal((x, true), (Counters(game, it), Has(game, it, "Trample")));
            if (pumped > 0) Cast(game, "Giant Growth");
            Dies(game, it);
        }
        Assert.Equal((Zone.Graveyard, 20 + gained, gained), (In(game, it), Life(game), Hand(game)));
    }

    [Fact]
    public void Faerie_Bladecrafter_grows_with_Faeries_and_drains_as_it_dies()
    {
        var game = Start();
        var (fae, bear, foe) = (Mine(game, type: "Faerie"), Mine(game), Foe(game, type: "Faerie"));
        var it = Play(game, "Faerie Bladecrafter", "{2}{B}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it, fae]);
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P0);
        Fight(game, [bear]);
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(("3/3", "18:14"), (PT(game, it), Lives(game)));
        Dies(game, it);
        Assert.Equal("21:11", Lives(game));
    }

    [Fact]
    public void Ashroot_Animist_lends_trample_and_power()
    {
        var game = Start(new Do("Foe|Ashroot Animist|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Ashroot Animist", "{2}{R}{G}");
        Declare(game, it);
        Assert.Equal(("6/6 4/4 2/2", true, true, false), (PTs(game, mine, it, foe), Has(game, mine, "Trample"), Has(game, it, "Trample"), Has(game, foe, "Trample")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Theory]
    [InlineData("{U}{2}", true, 1, 2)]
    [InlineData("{U}{3}", true, 0, 0)]
    [InlineData("{U}{3}", false, 1, 3)]
    public void Esper_Sentinel_taxes_the_first_noncreature_spell_for_its_power(string pool, bool pays, int drawn, int left)
    {
        var game = Start(second: new Do(yes: pays));
        var it = Play(game, "Esper Sentinel", "{W}");
        Assert.Equal("1/1 White Artifact Creature Human Soldier", Looks(game, it));
        Count(game, it, "+1/+1", 2);
        Cast(game, "Opt");
        var mine = Hand(game);
        var opt = Held(game, Named("Opt"), P1);
        Pool(game, pool, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == opt), P1);
        Settle(game);
        Assert.Equal((drawn, left), (Hand(game) - mine, game.P1().Pool.Total));
    }

    [Fact]
    public void Esper_Sentinel_heeds_the_first_noncreature_spell_of_each_turn_alone()
    {
        var game = Start(second: new Do(yes: false));
        Enter(game, "Esper Sentinel");
        Turn(game, P1);
        Cast(game, Bear, P1);
        Assert.Equal(0, Hand(game));
        Cast(game, "Opt", P1);
        Cast(game, "Opt", P1);
        Assert.Equal(1, Hand(game));
        Turn(game, P0);
        Cast(game, "Opt", P1);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Pantlaza_discovers_for_its_toughness_once_a_turn()
    {
        var game = Start();
        ObjectId small = Top(game, Creature("Small", cost: "{4}")), big = Top(game, Creature("Big", cost: "{5}"));
        Play(game, "Pantlaza, Sun-Favored", "{2}{R}{G}{W}");
        Assert.Equal((Zone.Battlefield, Zone.Library, 1), (In(game, small), In(game, big), Library(game) - game.State.Player(P0).Library.IndexOf(big)));
        var next = Top(game, Creature("Next", cost: "{2}"));
        Cast(game, Creature("Raptor", 2, 9, "Dinosaur"));
        Assert.Equal(Zone.Library, In(game, next));
        Turn(game, P0);
        Cast(game, Creature("Ape", 2, 9, "Ape"));
        Foe(game, 9, 9, type: "Dinosaur");
        Settle(game);
        Assert.Equal(Zone.Library, In(game, next));
        var third = Top(game, Creature("Third", cost: "{3}"));
        Cast(game, Creature("Raptor", 5, 2, "Dinosaur"));
        Assert.Equal((Zone.Battlefield, Zone.Library), (In(game, next), In(game, third)));
    }

    [Fact]
    public void Pantlaza_declined_may_still_discover_that_turn()
    {
        var game = Start(new NoAtFirst());
        var small = Top(game, Creature("Small", cost: "{2}"));
        Enter(game, "Pantlaza, Sun-Favored");
        Assert.Equal(Zone.Library, In(game, small));
        Cast(game, Creature("Raptor", 2, 9, "Dinosaur"));
        Assert.Equal(Zone.Battlefield, In(game, small));
    }

    [Theory]
    [InlineData(0, "{3}", Zone.Battlefield)]
    [InlineData(0, "{4}", Zone.Library)]
    [InlineData(1, "{4}", Zone.Battlefield)]
    public void Dinosaur_Egg_hatches_for_its_toughness(int evolved, string cost, Zone found)
    {
        var game = Start();
        var it = Play(game, "Dinosaur Egg", "{1}{G}");
        if (evolved > 0) Cast(game, Creature("Large", 1, 1));
        Cast(game, Creature("Tiny", 0, 1));
        Assert.Equal(evolved > 0 ? "1/4" : "0/3", PT(game, it));
        var card = Top(game, Creature("Found", cost: cost));
        Dies(game, it);
        Assert.Equal(found, In(game, card));
    }

    [Fact]
    public void Captain_America_leads_the_other_Heroes_with_his_toughness()
    {
        var game = Start();
        var (hero, idle, bear, foe) = (Mine(game, type: "Hero"), Mine(game, type: "Hero"), Mine(game), Foe(game, type: "Hero"));
        var it = Play(game, "Captain America, Wings of Freedom", "{2}{W}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "FirstStrike")));
        Count(game, it, "+1/+1", 1);
        Declare(game, it, bear);
        Assert.Equal("4/4 4/4 2/2 2/2 4/2", PTs(game, hero, idle, bear, foe, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, hero));
    }

    [Theory]
    [InlineData("{R}", Zone.Battlefield)]
    [InlineData("{R}{1}", Zone.Graveyard)]
    public void Captain_America_is_warded(string pool, Zone ends)
    {
        var game = Start(second: new Do("Captain America, Wings of Freedom"));
        var it = Enter(game, "Captain America, Wings of Freedom");
        var shock = Held(game, Named("Shock"), P1);
        Pool(game, pool, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal((ends, Zone.Graveyard), (In(game, it), In(game, shock)));
    }

    [Fact]
    public void Terra_Ravager_counts_the_defenders_lands()
    {
        var game = Start();
        Lands(game, 5);
        Lands(game, 3, "Plains", P1);
        var it = Play(game, "Terra Ravager", "{2}{R}{R}");
        Fight(game, [it]);
        Assert.Equal(("3/4", 17), (PT(game, it), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal("0/4", PT(game, it));
    }

    [Fact]
    public void Sanctum_of_Fruitful_Harvest_makes_mana_for_each_Shrine()
    {
        var game = Start(new Do(says: "red"));
        Play(game, "Sanctum of Fruitful Harvest", "{2}{G}");
        Put(game, "Honden of Seeing Winds");
        Put(game, "Honden of Seeing Winds", P1);
        Begin(game, Step.Main1, P1);
        Assert.Equal(0, game.P0().Pool.Total + game.P1().Pool.Total);
        Begin(game, Step.Main1);
        Assert.Equal((2, 2), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
        Pool(game, "");
        Begin(game, Step.Main2);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Scourge_of_Fleets_washes_away_what_its_Islands_reach()
    {
        var game = Start();
        Lands(game, 3, "Island");
        Lands(game, 2);
        Lands(game, 2, "Island", P1);
        var (mine, low, high, lent) = (Mine(game), Foe(game, 5, 3), Foe(game, 1, 4), Mine(game, name: "Lent"));
        game.Emit(new ControlChanged(lent, P1));
        Play(game, "Scourge of Fleets", "{5}{U}{U}");
        Assert.Equal((Zone.Battlefield, Zone.Hand, Zone.Battlefield, Zone.Hand, 1, 1), (In(game, mine), In(game, low), In(game, high), In(game, lent), Hand(game), Hand(game, P1)));
    }

    /// <summary>A game in which <paramref name="holder"/> has just the card for an opening hand, before the first turn.</summary>
    static Game Open(string card, PlayerId holder, bool yes = true)
    {
        IDecisionMaker[] agents = [new Do(yes: yes), new Do(yes: yes)];
        var mine = holder == P0;
        var game = Game.Start([Cards.DeckOf("A", (Named(mine ? card : "Forest"), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Named(mine ? "Plains" : card), 1), (Cards.Basic("Plains"), 40))], agents, seed: 1, handSize: 1, shuffle: false);
        _agents.Add(game, agents);
        return game;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Chancellor_of_the_Forge_revealed_brings_a_Goblin_at_the_first_upkeep(int holder)
    {
        var who = new PlayerId(holder);
        var game = Open("Chancellor of the Forge", who);
        Settle(game);
        Assert.Empty(Tokens(game, who));
        game.Emit(new TurnBegan(1, P0));
        Go(game, Step.Upkeep);
        Assert.Equal(("1/1 Red Creature Goblin Phyrexian", true, 1), (Made(game, who), Has(game, Tokens(game, who)[0].Id, "Haste"), Hand(game, who)));
        Turn(game, P1, Step.Upkeep);
        Assert.Single(Tokens(game, who));
    }

    [Fact]
    public void Chancellor_of_the_Forge_brings_a_Goblin_for_each_creature()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Play(game, "Chancellor of the Forge", "{4}{R}{R}{R}");
        Assert.Equal(("1/1 Red Creature Goblin Phyrexian, 1/1 Red Creature Goblin Phyrexian", true), (Made(game), Has(game, Tokens(game)[0].Id, "Haste")));
    }

    [Theory]
    [InlineData("Foe", "4:0:4:20", 4)]
    [InlineData("Foe|Oko, Thief of Crowns", "3:0:3:20", 3, 1)]
    [InlineData("One|Two|Three|Four|Five|Oko, Thief of Crowns", "0:4:4:20")]
    public void Ureni_divides_damage_among_foes_for_your_lands(string wants, string hurt, params int[] shares)
    {
        var game = Start(new Picks("P1|Mine|" + wants, shares));
        Lands(game, 4);
        Lands(game, 2, "Plains", P1);
        var (mine, foe, oko) = (Mine(game, 1, 9), Foe(game, 1, 9), Enter(game, "Oko, Thief of Crowns", P1));
        ObjectId[] many = [.. new[] { "One", "Two", "Three", "Four", "Five" }.Select(x => Foe(game, 1, 9, x))];
        var it = Play(game, "Ureni, the Song Unending", "{5}{G}{U}{R}");
        Assert.Equal((hurt, 0, true), ($"{Damage(game, foe)}:{many.Sum(x => Damage(game, x))}:{Counters(game, oko, "loyalty")}:{Life(game, P1)}", Damage(game, mine), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Murder", false)]
    [InlineData("Swords to Plowshares", false)]
    [InlineData("Unsummon", true)]
    public void Ureni_is_protected_from_white_and_black(string spell, bool may)
    {
        var game = Start();
        Enter(game, "Ureni, the Song Unending");
        Assert.Equal(may, CanCast(game, Held(game, Named(spell), P1), P1));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Firefist_Adept_burns_for_your_Wizards(bool another, int damage)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, 1, 9), Foe(game, 1, 9, type: "Wizard"));
        if (another) Mine(game, name: "Mage", type: "Human Wizard");
        Play(game, "Firefist Adept", "{4}{R}");
        Assert.Equal((damage, 0), (Damage(game, foe), Damage(game, mine)));
    }

    [Fact]
    public void Dragon_Tempest_hastens_fliers_and_has_Dragons_burn()
    {
        var game = Start(new Do("P1"));
        Play(game, "Dragon Tempest", "{1}{R}");
        var bird = Cast(game, Body("Bird", keywords: "Flying"));
        Assert.Equal((true, 20), (Has(game, bird, "Haste"), Life(game, P1)));
        var wyrm = Cast(game, Body("Wyrm", type: "Dragon"));
        Assert.Equal((false, 19), (Has(game, wyrm, "Haste"), Life(game, P1)));
        var drake = Cast(game, Body("Drake", type: "Dragon", keywords: "Flying"));
        Assert.Equal((true, 17, drake), (Has(game, drake, "Haste"), Life(game, P1), game.Log.OfType<DamageDealt>().Last().Source.Value));
        Turn(game, P1);
        Assert.False(Has(game, drake, "Haste"));
        var foe = Cast(game, Body("Theirs", type: "Dragon", keywords: "Flying"), P1);
        Assert.Equal((false, "20:17"), (Has(game, foe, "Haste"), Lives(game)));
    }

    [Fact]
    public void Themberchaud_burns_all_but_fliers_for_your_Mountains()
    {
        var game = Start();
        Lands(game, 2, "Mountain");
        Lands(game, 3, "Mountain", P1);
        ObjectId mine = Mine(game, 1, 9), foe = Foe(game, 1, 9), flier = Foe(game, 1, 9, keywords: "Flying");
        var it = Play(game, "Themberchaud", "{4}{R}{R}{R}");
        Assert.Equal(("2 2 0 0", "18:18", true), ($"{Damage(game, mine)} {Damage(game, foe)} {Damage(game, flier)} {Damage(game, it)}", Lives(game), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Themberchaud_exerted_flies_and_stays_tapped(bool exerted)
    {
        var game = Start(new Do(yes: exerted));
        var (it, foe) = (Enter(game, "Themberchaud"), Foe(game));
        Fight(game, [it], (foe, it));
        Assert.Equal((exerted ? 15 : 17, exerted), (Life(game, P1), Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.False(Has(game, it, "Flying"));
        Turn(game, P0, Step.Untap);
        Assert.Equal(exerted, Tapped(game, it));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData(4, Zone.Graveyard)]
    [InlineData(5, Zone.Battlefield)]
    public void Invasion_of_Lorwyn_destroys_what_your_lands_reach_but_no_Elf(int power, Zone ends)
    {
        var game = Start(new Do("Mine|Elf|Foe"));
        Lands(game, 4);
        Lands(game, 3, "Plains", P1);
        ObjectId mine = Mine(game), elf = Foe(game, 1, 1, "Elf", "Elf"), foe = Foe(game, power, 9);
        var siege = Play(game, "Invasion of Lorwyn // Winnowing Forces", "{4}{B}{G}");
        Assert.Equal((ends, "Battlefield,Battlefield", 5), (In(game, foe), Zones(game, mine, elf), Counters(game, siege, "defense")));
        Count(game, siege, "defense", -5);
        Assert.Equal("4/4 Black Green Creature Elf Warrior", Looks(game, siege));
        Lands(game, 1);
        Assert.Equal("5/5", PT(game, siege));
    }

    [Fact]
    public void Repurposed_Enforcer_empowers_a_Jace_for_your_creatures()
    {
        var game = Start();
        var beleren = Enter(game, "Jace Beleren");
        Mine(game);
        Foe(game);
        var it = Play(game, "Repurposed Enforcer", "{1}{W}");
        Declare(game, it);
        var jace = Tokens(game).Single().Id;
        Assert.Equal(("Blue Planeswalker Jace", 2, 3), (Looks(game, jace), Counters(game, jace, "loyalty"), Counters(game, beleren, "loyalty")));
        Mine(game);
        Turn(game, P0, Step.Untap);
        Declare(game, it);
        Assert.Equal((1, 5), (Tokens(game).Count, Counters(game, jace, "loyalty")));
        Turn(game, P0);
        Use(game, jace, "surveil");
        Assert.Equal(("1", 4, 0), (Scried(game, true), Counters(game, jace, "loyalty"), Hand(game)));
        Turn(game, P0);
        Use(game, jace, "draw");
        Assert.Equal((1, 1), (Hand(game), Counters(game, jace, "loyalty")));
    }

    [Fact]
    public void Oath_of_Jace_loots_and_scries_for_your_planeswalkers()
    {
        var game = Start();
        Play(game, "Oath of Jace", "{2}{U}");
        Assert.Equal((1, 37), (Hand(game), Library(game)));
        Begin(game, Step.Upkeep);
        Assert.Equal("", Scried(game));
        Enter(game, "Jace Beleren");
        Enter(game, "Oko, Thief of Crowns");
        Enter(game, "Oko, Thief of Crowns", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", Scried(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("2", Scried(game));
    }

    [Theory]
    [InlineData("", "4/2 2/3")]
    [InlineData("Foe", "4/2")]
    [InlineData("Mine", "2/3")]
    public void Monoist_Circuit_Feeder_shifts_power_for_your_artifacts(string gone, string pts)
    {
        var game = Start(new Do("Mine|Foe"));
        Stone(game);
        Stone(game, P1);
        var (mine, foe) = (Mine(game), Foe(game, 2, 5));
        var it = Play(game, "Monoist Circuit-Feeder", "{4}{B}{B}", settle: false);
        ResolveTop(game);
        if (gone != "") game.MoveToZone(gone == "Foe" ? foe : mine, Zone.Exile);
        Settle(game);
        Assert.Equal((pts, true), (PTs(game, [.. new[] { mine, foe }.Where(x => In(game, x) == Zone.Battlefield)]), Has(game, it, "Flying")));
        if (gone != "") return;
        Turn(game, P1);
        Assert.Equal("2/2 2/5", PTs(game, mine, foe));
    }

    [Fact]
    public void Monoist_Circuit_Feeder_does_nothing_without_a_foe()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Monoist Circuit-Feeder", "{4}{B}{B}");
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("P1", 0, 3)]
    [InlineData("P0", 3, 0)]
    public void Halimar_Excavator_mills_for_your_Allies(string who, int own, int theirs)
    {
        var game = Start(new Do(who));
        Play(game, "Halimar Excavator", "{1}{U}");
        Assert.Equal(1, Milled(game, P0) + Milled(game, P1));
        Foe(game, type: "Ally");
        Settle(game);
        Cast(game, Bear);
        Cast(game, Body("Friend", type: "Ally"));
        Assert.Equal((own, theirs), (Milled(game, P0), Milled(game, P1)));
    }

    [Fact]
    public void Escaped_Experiment_weakens_a_foe_for_your_artifacts()
    {
        var game = Start(new Do("Mine|Foe"));
        Stone(game);
        Stone(game, P1);
        var (mine, foe) = (Mine(game), Foe(game, 5, 5));
        var it = Play(game, "Escaped Experiment", "{1}{U}");
        Declare(game, it);
        Assert.Equal("3/5 2/2 2/1", PTs(game, foe, mine, it));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Heidegger_leads_one_creature_for_your_Soldiers()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game, type: "Soldier"), Foe(game, type: "Soldier"));
        var it = Play(game, "Heidegger, Shinra Executive", "{3}{W}");
        Go(game, Step.BeginCombat);
        Assert.Equal("4/2 2/2 3/3", PTs(game, mine, foe, it));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(4, 1)]
    public void Heidegger_brings_a_Soldier_where_the_opponent_has_more_creatures(int foes, int soldiers)
    {
        var game = Start();
        Enter(game, "Heidegger, Shinra Executive");
        for (var i = 0; i < foes; i++) Foe(game);
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.End);
        Assert.Equal(soldiers == 0 ? "" : "1/1 White Creature Soldier", Made(game));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Bast_fights_only_with_three_creatures(int others, bool may)
    {
        var game = Start();
        for (var i = 0; i < others; i++) Mine(game);
        for (var i = 0; i < 3; i++) Foe(game);
        var it = Play(game, "Bast, Panther Goddess", "{2}{G}{W}");
        Assert.Equal((true, true, true), (Has(game, it, "Reach"), Has(game, it, "Trample"), Has(game, it, "Indestructible")));
        Fight(game, [it]);
        Assert.Equal((may ? 13 : 20, may ? "7/7" : "4/4"), (Life(game, P1), PT(game, it)));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        var foe = Foe(game);
        Fight(game, [foe], (it, foe));
        Assert.Equal((may ? 20 : 18, may ? Zone.Graveyard : Zone.Battlefield), (Life(game), In(game, foe)));
    }

    [Fact]
    public void Bast_blesses_any_one_attacker()
    {
        var game = Start(new Do("Idle|Mine"));
        var (mine, idle, second) = (Mine(game), Mine(game, name: "Idle"), Mine(game, name: "Second"));
        Enter(game, "Bast, Panther Goddess");
        Declare(game, mine, second);
        Assert.Equal("6/6 2/2 2/2", PTs(game, mine, idle, second));
    }

    [Theory]
    [InlineData(true, "3/6", 23)]
    [InlineData(false, "1/4", 21)]
    public void Congregation_Gryff_saddled_grows_with_your_Mounts(bool saddled, string pt, int life)
    {
        var game = Start();
        ObjectId rider = Mine(game, 3, 3), small = Mine(game, 2, 2, "Small", "Mount");
        Foe(game, type: "Mount");
        var it = Play(game, "Congregation Gryff", "{1}{G}{W}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        if (saddled)
        {
            game.Emit(new Tapped(rider));
            Assert.False(Offered(game, it));
            game.Emit(new Untapped(rider));
            game.Emit(new Tapped(small));
            Pay(game, it);
            Assert.True(Tapped(game, rider));
        }
        Fight(game, [it]);
        Assert.Equal((pt, life), (PT(game, it), Life(game)));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal((life + 1, "1/4"), (Life(game), PT(game, it)));
    }

    [Fact]
    public void Southern_Air_Temple_builds_with_its_Shrines()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Put(game, "Honden of Seeing Winds");
        Put(game, "Honden of Seeing Winds", P1);
        Play(game, "Southern Air Temple", "{3}{W}");
        Assert.Equal((2, 0), (Counters(game, mine), Counters(game, foe)));
        Enter(game, "Honden of Cleansing Fire", P1);
        Assert.Equal(2, Counters(game, mine));
        Cast(game, "Honden of Cleansing Fire");
        Assert.Equal((3, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Champion_of_Dusk_pays_life_for_your_Vampires(bool another, int x)
    {
        var game = Start();
        if (another) Mine(game, type: "Vampire Rogue");
        Foe(game, type: "Vampire");
        Play(game, "Champion of Dusk", "{3}{B}{B}");
        Assert.Equal((x, $"{20 - x}:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Graveborn_Muse_pays_life_for_your_Zombies_each_upkeep()
    {
        var game = Start();
        Play(game, "Graveborn Muse", "{2}{B}{B}");
        Foe(game, type: "Zombie");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
        Mine(game, type: "Zombie");
        Begin(game, Step.Upkeep);
        Assert.Equal((2, "18:20", 0), (Hand(game), Lives(game), Hand(game, P1)));
    }

    [Fact]
    public void Northern_Air_Temple_drains_for_its_Shrines()
    {
        var game = Start();
        Put(game, "Honden of Seeing Winds");
        Put(game, "Honden of Seeing Winds", P1);
        Play(game, "Northern Air Temple", "{B}");
        Assert.Equal("22:18", Lives(game));
        Enter(game, "Honden of Cleansing Fire", P1);
        Assert.Equal("22:18", Lives(game));
        Cast(game, "Honden of Cleansing Fire");
        Assert.Equal("23:17", Lives(game));
    }

    [Fact]
    public void Sanctum_of_Stone_Fangs_drains_in_your_first_main_phase()
    {
        var game = Start();
        Play(game, "Sanctum of Stone Fangs", "{1}{B}");
        Put(game, "Honden of Seeing Winds");
        Put(game, "Honden of Seeing Winds", P1);
        Begin(game, Step.Main2);
        Begin(game, Step.Main1, P1);
        Assert.Equal("20:20", Lives(game));
        Begin(game, Step.Main1);
        Assert.Equal("22:18", Lives(game));
    }

    [Fact]
    public void The_Scarab_God_raises_the_dead_as_Zombies_and_counts_them()
    {
        var game = Start(new Do("Dead|Fallen"));
        var it = Play(game, "The Scarab God", "{3}{U}{B}");
        Begin(game, Step.Upkeep);
        Assert.Equal(("", "20:20"), (Scried(game), Lives(game)));
        Assert.False(Offered(game, it, "{2}{U}{B}"));
        var (dead, fallen) = (Grave(game, Body("Dead", 1, 1, "Bird", "{W}", "Flying"), P1), Grave(game, Legend("Fallen")));
        Pay(game, it, "{2}{U}{B}");
        Pay(game, it, "{2}{U}{B}");
        Assert.Equal(("4/4 Black Creature Zombie, 4/4 Black Creature Zombie", "Exile,Exile"), (Made(game), Zones(game, dead, fallen)));
        Assert.True(Has(game, Tokens(game).Single(x => x.Card.Name == "Dead").Id, "Flying"));
        Foe(game, type: "Zombie");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("20:20", Lives(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(("2", "20:18"), (Scried(game), Lives(game)));
    }

    [Fact]
    public void The_Scarab_God_returns_to_its_owners_hand_at_the_next_end_step()
    {
        var game = Start();
        var it = Enter(game, "The Scarab God");
        game.Emit(new ControlChanged(it, P1));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Go(game, Step.End);
        Assert.Equal((Zone.Hand, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Craterclaw_Colossus_charges_for_your_artifacts()
    {
        var game = Start();
        Stone(game);
        Stone(game, P1);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Craterclaw Colossus", "{4}{R}{R}{R}");
        Assert.Equal(("7/5 4/2 2/2", true, true, true, false), (PTs(game, it, mine, foe), Has(game, it, "Haste"), Has(game, it, "Trample"), Has(game, mine, "Trample"), Has(game, foe, "Trample")));
        Turn(game, P1);
        Assert.Equal(("5/5 2/2", false), (PTs(game, it, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Eldrazi_Linebreaker_hastens_a_creature_for_your_Eldrazi()
    {
        var game = Start(new Do("Foe|Mine"));
        Mine(game, type: "Eldrazi", name: "Drone");
        var foe = Foe(game, type: "Eldrazi");
        var card = Held(game, Named("Eldrazi Linebreaker"));
        Assert.Equal((false, false, false), (For(game, card, "{G}{G}{R}"), For(game, card, "{C}{R}"), For(game, card, "{2}{G}")));
        var it = As(game, card, "{G}{C}{R}");
        Assert.Equal(("3/3 Colorless Creature Eldrazi", true), (Looks(game, it), Has(game, it, "Trample")));
        var mine = Mine(game);
        Go(game, Step.BeginCombat);
        Assert.Equal(("4/2 2/2 3/3", true, false), (PTs(game, mine, foe, it), Has(game, mine, "Haste"), Has(game, it, "Haste")));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Haste")));
    }

    [Fact]
    public void Sally_Pride_brings_a_Mutant_for_each_nontoken_creature()
    {
        var game = Start();
        var mine = Mine(game);
        Foe(game);
        Cast(game, "Servo Exhibition");
        var it = Play(game, "Sally Pride, Lioness Leader", "{3}{W}{W}");
        var mutants = Tokens(game).Where(x => x.Card.Subtypes.Contains("Mutant")).ToList();
        Assert.Equal((2, "2/2 Red Creature Mutant"), (mutants.Count, Looks(game, mutants[0].Id)));
        Declare(game, it);
        Assert.Equal((1, 1, 1), (Counters(game, mine), Counters(game, it), Counters(game, mutants[0].Id)));
    }

    [Theory]
    [InlineData("{2}", true, Zone.Battlefield)]
    [InlineData("{3}", true, Zone.Graveyard)]
    [InlineData("{0}", false, Zone.Battlefield)]
    [InlineData("{1}", false, Zone.Graveyard)]
    public void Unforgiving_One_raises_what_your_modified_creatures_allow(string cost, bool modified, Zone ends)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var dead = Grave(game, Creature("Dead", cost: cost));
        var theirs = Grave(game, Creature("Theirs", cost: "{0}"), P1);
        var it = Play(game, "Unforgiving One", "{2}{B}");
        if (modified)
        {
            Count(game, it, "+1/+1", 1);
            Wear(game, "Bonesplitter", mine);
            Count(game, foe, "+1/+1", 1);
        }
        Fight(game, [it], (foe, it));
        Assert.Equal((ends, Zone.Graveyard, modified ? 17 : 18, P0), (In(game, dead), In(game, theirs), Life(game, P1), Whose(game, dead)));
    }

    [Fact]
    public void Aang_and_Katara_bring_an_Ally_for_each_tapped_artifact_or_creature()
    {
        var game = Start();
        Lands(game, 2);
        ObjectId stone = Stone(game), bear = Mine(game), robot = Put(game, Robot("Robot"), P0);
        Mine(game);
        Taps(game, stone, bear, robot, Foe(game));
        var it = Play(game, "Aang and Katara", "{3}{G}{W}{U}");
        Assert.Equal("1/1 White Creature Ally, 1/1 White Creature Ally, 1/1 White Creature Ally", Made(game));
        foreach (var id in new[] { bear, robot }) game.Untap(id);
        Declare(game, it);
        Assert.Equal(5, Tokens(game).Count);
    }

    [Theory]
    [InlineData(2, 2, 0)]
    [InlineData(0, 0, 0)]
    public void Dragonscale_General_bolsters_for_your_tapped_creatures(int tapped, int runt, int general)
    {
        var game = Start();
        var it = Play(game, "Dragonscale General", "{3}{W}");
        ObjectId small = Mine(game, 1, 1), large = Mine(game, 4, 4), foe = Foe(game, 1, 1);
        Taps(game, [foe, .. new[] { it, large }.Take(tapped)]);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Counters(game, small));
        Begin(game, Step.End);
        Assert.Equal((runt, general, 0, 0), (Counters(game, small), Counters(game, it), Counters(game, large), Counters(game, foe)));
    }

    [Theory]
    [InlineData("{2}", true, 14)]
    [InlineData("{3}", true, 16)]
    [InlineData("{2}", false, 16)]
    public void Kinscaer_Sentry_brings_a_small_creature_into_the_attack(string cost, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        var mine = Mine(game);
        var held = Held(game, Creature("Held", cost: cost));
        var it = Play(game, "Kinscaer Sentry", "{1}{W}");
        Assert.Equal((true, true), (Has(game, it, "FirstStrike"), Has(game, it, "Lifelink")));
        Combat(game, Step.BeginCombat, [it, mine]);
        Combat(game, Step.DeclareAttackers, [it, mine]);
        var came = life == 14;
        Assert.Equal((came, came, came ? Zone.Battlefield : Zone.Hand), (game.State.Object(held).Attacking, Tapped(game, held), In(game, held)));
        Finish(game, [it, mine]);
        Assert.Equal((life, 22), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Alibou_burns_and_scries_for_your_tapped_artifacts()
    {
        var game = Start(new Do("P1"));
        ObjectId stone = Stone(game), idle = Stone(game), theirs = Stone(game, P1), bear = Mine(game);
        Taps(game, stone, theirs);
        var it = Play(game, "Alibou, Ancient Witness", "{3}{R}{W}");
        var robot = Put(game, Robot("Robot", 0), P0);
        Assert.Equal((true, false, false), (Has(game, robot, "Haste"), Has(game, it, "Haste"), Has(game, bear, "Haste")));
        Declare(game, bear);
        Assert.Equal((20, ""), (Life(game, P1), Scried(game)));
        game.Emit(new CombatEnded());
        Declare(game, it, robot);
        Assert.Equal((17, "3", false), (Life(game, P1), Scried(game), Tapped(game, idle)));
    }

    [Theory]
    [InlineData("Squirrel Bat Lizard Rat", "Bear", 4)]
    [InlineData("", "Squirrel", 0)]
    public void Valley_Rotcaller_drains_for_its_neighbours(string mine, string theirs, int x)
    {
        var game = Start();
        foreach (var type in mine.Split(' ', StringSplitOptions.RemoveEmptyEntries)) Mine(game, type: type);
        Mine(game);
        var foe = Foe(game, type: theirs);
        var it = Play(game, "Valley Rotcaller", "{1}{B}");
        Fight(game, [it], (foe, it));
        Assert.Equal($"{20 + x}:{19 - x}", Lives(game));
    }

    [Fact]
    public void The_Boulder_earthbends_for_your_strong_creatures()
    {
        var game = Start();
        ObjectId land = Lands(game, 1)[0], theirs = Lands(game, 1, "Plains", P1)[0];
        Mine(game, 5, 1);
        Mine(game, 3, 9);
        Foe(game, 5, 5);
        var it = Play(game, "The Boulder, Ready to Rumble", "{3}{G}");
        Declare(game, it);
        Assert.Equal(("2/2 Colorless Creature Land Forest", true, 2, false), (Looks(game, land), Has(game, land, "Haste"), Counters(game, land), Now(game, theirs).Types.Contains("Creature")));
        game.Emit(new Untapped(land));
        game.MoveToZone(land, Zone.Exile);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true, "Colorless Land Forest"), (In(game, land), Tapped(game, land), Looks(game, land)));
    }

    [Theory]
    [InlineData("Forest;Swamp", "1/1 1/1", 2)]
    [InlineData("Forest;Forest", "2/2", 1)]
    public void Dai_Li_Agents_earthbend_twice_and_drain_for_what_has_counters(string lands, string pts, int x)
    {
        var game = Start(new Picks(lands));
        ObjectId forest = Lands(game, 1)[0], swamp = Lands(game, 1, "Swamp")[0];
        Mine(game);
        Count(game, Foe(game), "+1/+1", 1);
        var it = Play(game, "Dai Li Agents", "{3}{B}{G}");
        Assert.Equal(pts, PTs(game, [.. new[] { forest, swamp }.Where(l => Now(game, l).Types.Contains("Creature"))]));
        Declare(game, it);
        Assert.Equal($"{20 + x}:{20 - x}", Lives(game));
        Dies(game, forest);
        Assert.Equal((Zone.Battlefield, true), (In(game, forest), Tapped(game, forest)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Urabrasks_Anointer_burns_for_your_oiled_permanents(bool oiled, int damage)
    {
        var game = Start(new Do("P1"));
        ObjectId mine = Mine(game), stone = Stone(game), foe = Foe(game);
        Mine(game);
        Count(game, foe, "oil", 1);
        if (oiled)
        {
            Count(game, mine, "oil", 3);
            Count(game, stone, "oil", 1);
        }
        Play(game, "Urabrask's Anointer", "{3}{R}");
        Assert.Equal(20 - damage, Life(game, P1));
    }

    [Fact]
    public void Kuldotha_Cackler_grows_with_your_oiled_permanents()
    {
        var game = Start();
        ObjectId stone = Stone(game), foe = Foe(game);
        var it = Play(game, "Kuldotha Cackler", "{2}{R}");
        Count(game, foe, "oil", 1);
        Count(game, stone, "oil", 3);
        Count(game, it, "oil", 1);
        Declare(game, it);
        Assert.Equal(("4/3", true), (PT(game, it), Has(game, it, "Trample")));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Fact]
    public void Toph_gathers_experience_from_lands_and_earthbends_with_it()
    {
        var game = Start();
        var bear = Mine(game);
        Play(game, "Toph, Earthbending Master", "{3}{G}");
        var land = PlayLand(game, "Forest");
        Enter(game, "Plains", P1);
        Cast(game, "Mind Stone");
        Enter(game, "Forest");
        Assert.Equal((2, 0), (game.P0().CountersOf("experience"), game.P1().CountersOf("experience")));
        Declare(game, bear);
        Assert.Equal(("2/2 Colorless Creature Land Forest", true, 2), (Looks(game, land), Has(game, land, "Haste"), game.P0().CountersOf("experience")));
    }

    [Fact]
    public void Ezuri_gathers_experience_from_small_creatures_and_spends_it_on_another()
    {
        var game = Start(new Do("Foe|Ezuri, Claw of Progress|Mine"));
        var foe = Foe(game);
        var it = Play(game, "Ezuri, Claw of Progress", "{2}{G}{U}");
        Assert.Equal(0, game.P0().CountersOf("experience"));
        var mine = Cast(game, Creature("Mine", 2, 9));
        Cast(game, Creature("Large", 3, 1));
        Cast(game, "Raise the Alarm");
        Cast(game, Named("Raise the Alarm"), P1);
        Assert.Equal((3, 0), (game.P0().CountersOf("experience"), game.P1().CountersOf("experience")));
        Go(game, Step.BeginCombat);
        Assert.Equal((3, 0, 0, 3), (Counters(game, mine), Counters(game, it), Counters(game, foe), game.P0().CountersOf("experience")));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(3, Counters(game, mine));
    }

    [Fact]
    public void Dockside_Extortionist_makes_a_Treasure_for_each_of_their_artifacts_and_enchantments()
    {
        var game = Start();
        Stone(game);
        Stone(game, P1);
        Put(game, Thing("Idol", "{2}", "Artifact", "Enchantment"), P1);
        Put(game, "Glorious Anthem", P1);
        Foe(game);
        Play(game, "Dockside Extortionist", "{1}{R}");
        Assert.Equal(3, On(game, "Treasure"));
        Pool(game, "");
        Cast(game, Creature("Paid", cost: "{W}{U}{B}"), each: 0);
        Assert.Equal((0, 1), (On(game, "Treasure"), On(game, "Paid")));
    }

    [Fact]
    public void Sardian_Avenger_hates_the_opponents_artifacts()
    {
        var game = Start();
        ObjectId mine = Stone(game), theirs = Stone(game, P1);
        Put(game, Robot("Robot"), P1);
        var it = Play(game, "Sardian Avenger", "{1}{R}");
        Assert.Equal((true, true), (Has(game, it, "FirstStrike"), Has(game, it, "Trample")));
        Declare(game, it);
        Assert.Equal("3/1", PT(game, it));
        Dies(game, mine);
        Dies(game, Foe(game));
        Assert.Equal("20:20", Lives(game));
        Dies(game, theirs);
        Assert.Equal("20:19", Lives(game));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Citadel_of_Pain_burns_each_player_for_their_own_untapped_lands()
    {
        var game = Start();
        Play(game, "Citadel of Pain", "{2}{R}");
        Lands(game, 4);
        Lands(game, 1, "Plains", P1);
        for (var i = 0; i < 2; i++) Put(game, "Forest");
        for (var i = 0; i < 3; i++) Put(game, "Plains", P1);
        Begin(game, Step.End);
        Assert.Equal("18:20", Lives(game));
        Begin(game, Step.End, P1);
        Assert.Equal("18:17", Lives(game));
    }

    [Fact]
    public void Vile_Deacon_counts_everyones_Clerics()
    {
        var game = Start();
        Mine(game, type: "Human Cleric");
        Mine(game);
        Foe(game, type: "Cleric");
        Grave(game, Body("Dead", type: "Cleric"));
        var it = Play(game, "Vile Deacon", "{2}{B}{B}");
        Declare(game, it);
        Assert.Equal("5/5", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Ghost_Spider_strikes_for_each_attacker()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Mine(game);
        var it = Play(game, "Ghost-Spider, Gwen Stacy", "{3}{R}{R}");
        Fight(game, [it, mine], (foe, it));
        Assert.Equal("20:12", Lives(game));
    }

    [Fact]
    public void Ghost_Spider_counts_the_attackers_still_there()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Enter(game, "Ghost-Spider, Gwen Stacy");
        Waits(game, it, mine);
        game.MoveToZone(mine, Zone.Exile);
        Settle(game);
        Assert.Equal("20:19", Lives(game));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Raffine_has_an_attacker_connive_for_each(int spells, int counters)
    {
        var game = Start(new Do("Junk|Idle|Mine"));
        var (mine, second, idle) = (Mine(game), Mine(game, name: "Second"), Mine(game, name: "Idle"));
        var it = Play(game, "Raffine, Scheming Seer", "{W}{U}{B}");
        Assert.True(Has(game, it, "Flying"));
        for (var i = 0; i < spells; i++) Held(game, Creature("Junk"));
        Declare(game, mine, second);
        Assert.Equal((counters, 0, 0, spells, 2, 38), (Counters(game, mine), Counters(game, second), Counters(game, idle), Hand(game), game.P0().Graveyard.Count, Library(game)));
    }

    [Theory]
    [InlineData("Raffine, Scheming Seer", "{R}", Zone.Battlefield)]
    [InlineData("Raffine, Scheming Seer", "{R}{1}", Zone.Graveyard)]
    [InlineData("Pummeler for Hire", "{R}{1}", Zone.Battlefield)]
    [InlineData("Pummeler for Hire", "{R}{2}", Zone.Graveyard)]
    public void Raffine_and_Pummeler_for_Hire_are_warded(string card, string pool, Zone ends)
    {
        var game = Start(second: new Do(card));
        var it = Enter(game, card);
        Hit(game, it, it, Now(game, it).Toughness - 2);
        As(game, Held(game, Named("Shock"), P1), "{R}", by: P1, settle: false);
        Pool(game, pool.Replace("{R}", ""), P1);
        Settle(game);
        Assert.Equal(ends, In(game, it));
    }

    [Theory]
    [InlineData("Idle", "4/4 2/2 2/2")]
    [InlineData("Foe", "2/2 2/2 4/4")]
    public void Marshal_of_the_Lost_strengthens_any_creature_for_your_attackers(string wants, string pts)
    {
        var game = Start(new Do(wants));
        ObjectId idle = Mine(game, name: "Idle"), one = Mine(game), two = Mine(game), foe = Foe(game);
        var it = Play(game, "Marshal of the Lost", "{2}{W}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Declare(game, one, two);
        Assert.Equal(pts, PTs(game, idle, one, foe));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/2", PTs(game, idle, one, foe));
    }

    [Theory]
    [InlineData(0, 0, 15)]
    [InlineData(2, 2, 18)]
    [InlineData(3, 2, 15)]
    public void Cybermat_unblocked_grows_with_the_attacking_artifact_creatures(int blocker, int toughness, int life)
    {
        var game = Start();
        ObjectId robot = Put(game, Robot("Robot"), P0), bear = Mine(game, 0, 9);
        Put(game, Robot("Idle"), P0);
        var it = Play(game, "Cybermat", "{2}");
        var foe = blocker == 0 ? it : Foe(game, blocker, toughness);
        Fight(game, [it, robot, bear], blocker == 0 ? [] : [(foe, it)]);
        Assert.Equal(life == 15 ? "4/1" : "", In(game, it) == Zone.Battlefield ? PT(game, it) : "");
        Assert.Equal(life == 15 ? 15 : 19, Life(game, P1));
    }

    [Fact]
    public void Monsoon_taps_Islands_and_burns_for_those_it_tapped()
    {
        var game = Start();
        Play(game, "Monsoon", "{2}{R}{G}");
        Lands(game, 2, "Island", P1);
        ObjectId[] islands = [Put(game, "Island", P1), Put(game, "Tropical Island", P1), Put(game, "Island", P1)];
        ObjectId plains = Put(game, "Plains", P1), mine = Put(game, "Island");
        Begin(game, Step.End, P1);
        Assert.Equal(("20:17", true, false, false), (Lives(game), islands.All(x => Tapped(game, x)), Tapped(game, plains), Tapped(game, mine)));
        Begin(game, Step.End);
        Assert.Equal(("19:17", true), (Lives(game), Tapped(game, mine)));
        Begin(game, Step.End);
        Assert.Equal("19:17", Lives(game));
    }

    [Fact]
    public void Siani_scries_for_the_attacking_fliers()
    {
        var game = Start();
        ObjectId flier = Mine(game, keywords: "Flying"), bear = Mine(game);
        Mine(game, keywords: "Flying");
        var it = Play(game, "Siani, Eye of the Storm", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        Declare(game, flier, bear);
        Assert.Equal("", Scried(game));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        Declare(game, it, flier, bear);
        Assert.Equal("2", Scried(game));
    }

    [Fact]
    public void Mister_Gutsy_leaves_Junk_for_its_counters()
    {
        var game = Start();
        var it = Play(game, "Mister Gutsy", "{2}");
        Cast(game, "Bonesplitter");
        Cast(game, "Pacifism");
        Cast(game, "Mind Stone");
        Assert.Equal("3/3", PT(game, it));
        Dies(game, it);
        Assert.Equal("Colorless Artifact Junk, Colorless Artifact Junk", Made(game));
        ObjectId junk = Tokens(game)[0].Id, land = Top(game, "Mountain");
        OnlyAsASorcery(game, junk, "");
        Pay(game, junk);
        Assert.Equal((1, Zone.Exile, true), (Tokens(game).Count, In(game, land), CanCast(game, land)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, land));
    }

    [Fact]
    public void Magmatic_Core_divides_damage_for_its_age_while_it_is_paid_for()
    {
        var game = Start(new Picks("One|Two", 1, 1));
        ObjectId one = Foe(game, 1, 9, "One"), two = Foe(game, 1, 9, "Two");
        var it = Play(game, "Magmatic Core", "{2}{R}{R}");
        Begin(game, Step.End);
        Assert.Equal(0, Damage(game, one) + Damage(game, two));
        foreach (var mana in new[] { "{1}", "{2}" })
        {
            Pool(game, mana);
            Begin(game, Step.Upkeep);
        }
        Assert.Equal((Zone.Battlefield, 2, 0), (In(game, it), Counters(game, it, "age"), game.P0().Pool.Total));
        Begin(game, Step.End, P1);
        Assert.Equal(0, Damage(game, one) + Damage(game, two));
        Begin(game, Step.End);
        Assert.Equal((1, 1), (Damage(game, one), Damage(game, two)));
        Pool(game, "{2}");
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Incendiary_blows_up_with_its_creature(bool yes, int life)
    {
        var game = Start(new Do("Foe|P1", yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Incendiary", "{R}");
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep);
        Assert.Equal(yes ? 2 : 0, Counters(game, it, "fuse"));
        Dies(game, foe);
        Assert.Equal((life, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(true, 2, "20:18")]
    [InlineData(false, 0, "20:20")]
    public void Festering_Wound_infects_the_creatures_controller(bool yes, int counters, string lives)
    {
        var game = Start(new Do("Foe", yes: yes));
        Foe(game);
        var it = Play(game, "Festering Wound", "{1}{B}");
        Count(game, it, "infection", yes ? 1 : 0);
        Begin(game, Step.Upkeep);
        Assert.Equal((counters, "20:20"), (Counters(game, it, "infection"), Lives(game)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((counters, lives), (Counters(game, it, "infection"), Lives(game)));
    }

    [Theory]
    [InlineData("One|Two", 1, 2)]
    [InlineData("Two", 0, 3)]
    public void Quirion_Beastcaller_shares_its_counters_out(string wants, int one, int two)
    {
        var game = Start(new Picks("Foe|" + wants, wants == "Two" ? [3] : [1, 2]));
        ObjectId first = Mine(game, name: "One"), second = Mine(game, name: "Two"), foe = Foe(game);
        var it = Play(game, "Quirion Beastcaller", "{1}{G}");
        Cast(game, "Mind Stone");
        for (var i = 0; i < 3; i++) Cast(game, Bear);
        Assert.Equal("5/5", PT(game, it));
        Dies(game, it);
        Assert.Equal((one, two, 0), (Counters(game, first), Counters(game, second), Counters(game, foe)));
    }

    [Theory]
    [InlineData(null, 2, 2)]
    [InlineData("draw", 2, 0)]
    [InlineData("charge", 0, 0)]
    public void Surrakar_Spellblade_charges_and_may_draw(string no, int charges, int drawn)
    {
        var game = Start(new Do("P1", no: no), new Do("P0"));
        var it = Play(game, "Surrakar Spellblade", "{1}{U}{U}");
        Cast(game, "Shock");
        Cast(game, "Raise the Alarm");
        Cast(game, Bear);
        Cast(game, Named("Shock"), P1);
        Assert.Equal((charges, 0), (Counters(game, it, "charge"), Hand(game)));
        Fight(game, [it]);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Bess_leads_the_common_folk()
    {
        var game = Start();
        ObjectId bear = Mine(game), theirs = Foe(game, 1, 1);
        Enter(game, "Glorious Anthem");
        var it = Play(game, "Bess, Soul Nourisher", "{1}{G}{W}");
        Cast(game, "Raise the Alarm");
        Assert.Equal(1, Counters(game, it));
        Cast(game, Creature("Small", 1, 1));
        Cast(game, Creature("Tall", 1, 2));
        Foe(game, 1, 1);
        Settle(game);
        Assert.Equal((2, "4/4"), (Counters(game, it), PT(game, it)));
        Declare(game, it);
        Assert.Equal("4/4 3/3 1/1 4/4", PTs(game, Tokens(game)[0].Id, bear, theirs, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Aerith_grows_with_life_and_leaves_it_to_the_legends()
    {
        var game = Start();
        ObjectId legend = Put(game, Legend("Hero"), P0), bear = Mine(game), theirs = Put(game, Legend("Villain"), P1);
        var it = Play(game, "Aerith Gainsborough", "{2}{W}");
        Assert.True(Has(game, it, "Lifelink"));
        Fight(game, [it]);
        Cast(game, "Angel's Mercy");
        Assert.Equal((2, "29:18"), (Counters(game, it), Lives(game)));
        Dies(game, it);
        Assert.Equal((2, 0, 0), (Counters(game, legend), Counters(game, bear), Counters(game, theirs)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Bone_Devourer_feeds_on_the_turns_dead(int dead)
    {
        var game = Start();
        Dies(game, Foe(game));
        Turn(game, P1);
        if (dead > 0)
        {
            Cast(game, Named("Raise the Alarm"), P1);
            foreach (var id in Tokens(game, P1).Select(x => x.Id).Append(Mine(game))) Dies(game, id);
            Dies(game, Stone(game));
        }
        var it = Play(game, "Bone Devourer", "{3}{B}");
        Assert.Equal((dead, true), (Counters(game, it), Has(game, it, "Flying")));
        Dies(game, it);
        Assert.Equal((dead, $"{20 - dead}:20"), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData(2, 2, "")]
    [InlineData(2, 3, "1/1 White Creature Spirit")]
    [InlineData(0, 5, "1/1 White Creature Spirit")]
    public void Priest_of_the_Blessed_Graf_brings_a_Spirit_to_the_poorer(int mine, int theirs, string made)
    {
        var game = Start();
        Lands(game, mine);
        Lands(game, theirs, "Plains", P1);
        Play(game, "Priest of the Blessed Graf", "{2}{W}");
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.End);
        Assert.Equal((made, made != ""), (Made(game), Tokens(game).Any(x => Has(game, x.Id, "Flying"))));
    }

    [Theory]
    [InlineData(3, "")]
    [InlineData(4, "2/2 Green Creature Wolf")]
    [InlineData(6, "2/2 Green Creature Wolf")]
    public void Wolfcallers_Howl_heeds_a_full_hand_of_the_opponents(int cards, string made)
    {
        var game = Start();
        for (var i = 0; i < cards; i++) Held(game, Bear, P1);
        for (var i = 0; i < 5; i++) Held(game, Bear);
        Play(game, "Wolfcaller's Howl", "{3}{G}");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(made, Made(game));
    }

    [Fact]
    public void Seed_Guardian_leaves_an_Elemental_as_large_as_the_dead_are_many()
    {
        var game = Start();
        Grave(game, Bear);
        Grave(game, Named("Shock"));
        Grave(game, Bear, P1);
        var it = Play(game, "Seed Guardian", "{2}{G}{G}");
        Assert.True(Has(game, it, "Reach"));
        Dies(game, it);
        Assert.Equal("2/2 Green Creature Elemental", Made(game));
        Grave(game, Bear);
        Assert.Equal("2/2 Green Creature Elemental", Made(game));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public void Hallowed_Spiritkeeper_leaves_a_Spirit_for_each_creature_card(bool exiled, int spirits)
    {
        var game = Start();
        Grave(game, Bear);
        Grave(game, Bear);
        Grave(game, Named("Shock"));
        Grave(game, Bear, P1);
        var it = Play(game, "Hallowed Spiritkeeper", "{1}{W}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (exiled) game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal((spirits, "1/1 White Creature Spirit", true), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Fact]
    public void Cyclops_Electromancer_burns_for_spent_spells()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, 1, 9), Foe(game, 1, 9));
        foreach (var card in new[] { Named("Shock"), Named("Divination"), Bear, Named("Mind Stone") }) Grave(game, card);
        Grave(game, Named("Shock"), P1);
        Play(game, "Cyclops Electromancer", "{4}{R}");
        Assert.Equal((2, 0), (Damage(game, foe), Damage(game, mine)));
    }

    [Fact]
    public void Cavalier_of_Flame_rummages_and_dies_burning()
    {
        var game = Start(new Do("Forest"));
        var beleren = Enter(game, "Jace Beleren", P1);
        var oko = Enter(game, "Oko, Thief of Crowns");
        var foe = Foe(game, 1, 9);
        for (var i = 0; i < 3; i++) Held(game, Named("Forest"));
        var kept = Held(game, Named("Shock"));
        Grave(game, Named("Plains"), P1);
        var mine = Mine(game);
        var it = Play(game, "Cavalier of Flame", "{2}{R}{R}{R}");
        Assert.Equal((4, 3, Zone.Hand, 37), (Hand(game), game.P0().Graveyard.Count, In(game, kept), Library(game)));
        Pay(game, it, "{1}{R}");
        Assert.Equal(("7/5 3/2 1/9", true), (PTs(game, it, mine, foe), Has(game, mine, "Haste")));
        Turn(game, P1);
        Assert.Equal(("6/5", false), (PT(game, it), Has(game, mine, "Haste")));
        Dies(game, it);
        Assert.Equal(("20:17", Zone.Graveyard, 4, 0), (Lives(game), In(game, beleren), Counters(game, oko, "loyalty"), Damage(game, foe)));
    }

    [Theory]
    [InlineData("P1", 0, 2)]
    [InlineData("P0", 2, 0)]
    public void Master_Pakku_mills_for_your_Lessons_as_he_becomes_tapped(string who, int own, int theirs)
    {
        var game = Start(new Do(who));
        Grave(game, Named("Accumulate Wisdom"));
        Grave(game, Named("Boomerang Basics"));
        Grave(game, Named("Opt"));
        Grave(game, Named("Boomerang Basics"), P1);
        var it = Play(game, "Master Pakku", "{1}{U}");
        Cast(game, Bear);
        Assert.Equal("1/3", PT(game, it));
        Cast(game, "Mind Stone");
        Assert.Equal("2/4", PT(game, it));
        Declare(game, it);
        Assert.Equal((own, theirs), (Milled(game, P0), Milled(game, P1)));
    }

    [Theory]
    [InlineData("Foe", "2/2 5/5")]
    [InlineData("Mine", "5/5 2/2")]
    public void Gnarlroot_Pallbearer_strengthens_any_creature_for_your_dead(string who, string pts)
    {
        var game = Start(new Do(who));
        var (mine, foe) = (Mine(game), Foe(game));
        foreach (var card in new[] { Bear, Bear, Robot("Robot"), Named("Shock") }) Grave(game, card);
        Grave(game, Bear, P1);
        var it = Play(game, "Gnarlroot Pallbearer", "{4}{G}{G}");
        Assert.Equal((pts, true), (PTs(game, mine, foe), Has(game, it, "Trample")));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, mine, foe));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Cleric,Cleric,Wizard,Bear", 2)]
    [InlineData("Cleric Rogue,Cleric,Warrior", 4)]
    [InlineData("Cleric Rogue Warrior", 2)]
    public void Thundering_Sparkmage_burns_for_the_party(string party, int damage)
    {
        var game = Start(new Do("Foe"));
        foreach (var type in party.Split(',', StringSplitOptions.RemoveEmptyEntries)) Mine(game, type: type);
        var foe = Foe(game, 1, 9, type: "Rogue");
        Play(game, "Thundering Sparkmage", "{3}{R}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Fact]
    public void Thundering_Sparkmage_may_burn_a_planeswalker()
    {
        var game = Start(new Do("Jace Beleren"));
        var jace = Enter(game, "Jace Beleren", P1);
        Play(game, "Thundering Sparkmage", "{3}{R}");
        Assert.Equal(2, Counters(game, jace, "loyalty"));
    }

    [Theory]
    [InlineData("Bear", "4/8")]
    [InlineData("Wizard", "3/7")]
    [InlineData("Rogue", "4/8")]
    public void Dranas_Silencer_shrinks_a_foe_for_the_party(string other, string pt)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, type: other), Foe(game, 5, 9, type: "Cleric"));
        Play(game, "Drana's Silencer", "{5}{B}");
        Assert.Equal($"{pt} 2/2", PTs(game, foe, mine));
        Turn(game, P1);
        Assert.Equal("5/9", PT(game, foe));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Cleric,Cleric", 2)]
    [InlineData("Cleric,Rogue,Warrior,Wizard,Wizard", 4)]
    public void Burakos_fills_one_place_in_the_party_he_pays(string party, int x)
    {
        var game = Start();
        foreach (var type in party.Split(',', StringSplitOptions.RemoveEmptyEntries)) Mine(game, type: type);
        var it = Play(game, "Burakos, Party Leader", "{3}{B}");
        Assert.Equal("2/4 Black Creature Cleric Orc Rogue Warrior Wizard", Looks(game, it));
        Declare(game, it);
        Assert.Equal(($"20:{20 - x}", x), (Lives(game), On(game, "Treasure")));
    }

    [Fact]
    public void Malakir_Blood_Priest_drains_for_the_party()
    {
        var game = Start();
        Mine(game, type: "Human Wizard");
        Mine(game, type: "Cleric");
        Foe(game, type: "Rogue");
        Play(game, "Malakir Blood-Priest", "{1}{B}");
        Assert.Equal("22:18", Lives(game));
    }

    [Theory]
    [InlineData("counter", "4/4", "")]
    [InlineData("Spirit", "2/2", "2/2 White Creature Spirit")]
    public void Warden_of_the_Grove_has_newcomers_endure_its_counters(string says, string pt, string made)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Warden of the Grove", "{2}{G}");
        Begin(game, Step.End, P1);
        Assert.Equal(0, Counters(game, it));
        Begin(game, Step.End);
        Count(game, it, "oil", 1);
        Turn(game, P0);
        Cast(game, "Servo Exhibition");
        Foe(game);
        Settle(game);
        Assert.Equal((1, 2), (Counters(game, it), Tokens(game).Count));
        foreach (var token in Tokens(game)) Dies(game, token.Id);
        var mine = Cast(game, Creature("Mine"));
        Assert.Equal((pt, made), (PT(game, mine), Made(game)));
    }

    [Theory]
    [InlineData(false, "4/4", "")]
    [InlineData(true, "2/2", "3/3 White Creature Spirit")]
    public void Warden_of_the_Grove_still_grants_when_one_of_the_two_is_gone(bool newcomer, string pt, string made)
    {
        var game = Start(new Do(says: "counter"));
        var it = Enter(game, "Warden of the Grove");
        Count(game, it, "+1/+1", 2);
        var mine = Cast(game, Creature("Mine"), settle: false);
        ResolveTop(game);
        if (newcomer)
        {
            game.Emit(new CountersChanged(it, "+1/+1", 1));
            game.MoveToZone(mine, Zone.Exile);
        }
        else game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal((newcomer ? "" : pt, made), (newcomer ? "" : PT(game, mine), Made(game)));
    }

    [Fact]
    public void Qala_leads_the_attack_with_the_counters_of_life_gained()
    {
        var game = Start();
        ObjectId mine = Mine(game), idle = Mine(game);
        var it = Play(game, "Qala, Ajani's Pridemate", "{3}{W}");
        Pay(game, it, "{3}{W}");
        Cast(game, "Angel's Mercy");
        Assert.Equal((2, 28), (Counters(game, it), Life(game)));
        Count(game, it, "oil", 1);
        Declare(game, it, mine);
        Assert.Equal("5/2 2/2 5/5", PTs(game, mine, idle, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void Lilianas_Standard_Bearer_draws_for_those_who_died_under_your_control(bool falls, int drawn)
    {
        var game = Start();
        Dies(game, Mine(game));
        Turn(game, P1);
        Cast(game, Named("Raise the Alarm"), P0);
        Dies(game, Tokens(game)[0].Id);
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        var stolen = Foe(game);
        game.Emit(new ControlChanged(stolen, P0));
        Dies(game, stolen);
        var it = Play(game, "Liliana's Standard Bearer", "{2}{B}", settle: false);
        ResolveTop(game);
        if (falls) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Priest_of_the_Crossing_grows_your_creatures_for_your_dead_each_turn()
    {
        var game = Start();
        var it = Play(game, "Priest of the Crossing", "{3}{W}");
        ObjectId mine = Mine(game), foe = Foe(game);
        Assert.True(Has(game, it, "Flying"));
        Dies(game, Foe(game));
        Begin(game, Step.End);
        Assert.Equal((0, 0), (Counters(game, mine), Counters(game, it)));
        Turn(game, P1);
        Dies(game, Mine(game));
        Dies(game, Mine(game));
        Begin(game, Step.End, P1);
        Assert.Equal((2, 2, 0), (Counters(game, mine), Counters(game, it), Counters(game, foe)));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal(2, Counters(game, mine));
    }

    [Theory]
    [InlineData("Opt", "", "Resolved")]
    [InlineData("Ponder", "{1}", "Countered")]
    [InlineData("Ponder", "{2}", "Resolved")]
    public void Cephalid_Shrine_taxes_a_spell_for_its_namesakes(string spell, string left, string ends)
    {
        foreach (var by in new[] { P0, P1 })
        {
            var game = Start();
            Play(game, "Cephalid Shrine", "{1}{U}{U}");
            Grave(game, Named("Ponder"));
            Grave(game, Named("Ponder"), P1);
            Turn(game, by);
            Lands(game, 1, "Forest", by);
            var card = As(game, Held(game, Named(spell), by), "{U}", by: by, settle: false);
            Pool(game, left, by);
            Settle(game);
            Assert.Equal((ends == "Resolved" ? 1 : 0, Zone.Graveyard, ends == "Resolved" ? 0 : 1), (Hand(game, by), In(game, card), game.State.Player(by).Pool.Total));
        }
    }

    [Fact]
    public void Dreamborn_Muse_mills_each_player_for_their_own_hand()
    {
        var game = Start();
        Play(game, "Dreamborn Muse", "{2}{U}{U}");
        for (var i = 0; i < 3; i++) Held(game, Bear);
        Held(game, Bear, P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((3, 0), (Milled(game, P0), Milled(game, P1)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((3, 1), (Milled(game, P0), Milled(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rot_Hulk_returns_one_Zombie(bool any)
    {
        var game = Start(new Do("Theirs|Bear|First|Second", few: !any));
        ObjectId first = Grave(game, Body("First", type: "Zombie")), second = Grave(game, Body("Second", type: "Zombie")), bear = Grave(game, Body("Bear")), theirs = Grave(game, Body("Theirs", type: "Zombie"), P1);
        if (!any) foreach (var id in new[] { first, second }) game.MoveToZone(id, Zone.Exile);
        var it = Play(game, "Rot Hulk", "{5}{B}{B}");
        Assert.True(Has(game, it, "Menace"));
        Assert.Equal(any ? "Battlefield,Graveyard,Graveyard,Graveyard" : "Exile,Exile,Graveyard,Graveyard", Zones(game, first, second, bear, theirs));
    }

    [Fact]
    public void Darksteel_Splicer_builds_a_Golem_for_each_nontoken_Phyrexian()
    {
        var game = Start();
        var it = Play(game, "Darksteel Splicer", "{6}{W}");
        Assert.Equal(("3/3 Colorless Artifact Creature Golem Phyrexian", true, false), (Made(game), Has(game, Tokens(game)[0].Id, "Indestructible"), Has(game, it, "Indestructible")));
        Foe(game, type: "Phyrexian");
        Settle(game);
        Cast(game, Bear);
        Assert.Single(Tokens(game));
        Cast(game, Body("Friend", type: "Phyrexian"));
        Assert.Equal(2, Tokens(game).Count);
        var theirs = Foe(game, type: "Golem");
        Assert.False(Has(game, theirs, "Indestructible"));
        Dies(game, it);
        Assert.False(Has(game, Tokens(game)[0].Id, "Indestructible"));
    }

    [Fact]
    public void Ethereal_Investigator_investigates_and_hears_the_second_card()
    {
        var game = Start();
        var it = Play(game, "Ethereal Investigator", "{3}{U}");
        Assert.Equal((1, true), (On(game, "Clue"), Has(game, it, "Flying")));
        Cast(game, "Opt");
        Assert.Single(Tokens(game));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal(("1/1 White Creature Spirit", true, 2), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), Hand(game)));
        Cast(game, "Opt");
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Defiling_Daemogoth_gains_with_each_hit_and_drains_as_much()
    {
        var game = Start();
        ObjectId one = Mine(game), foe = Foe(game);
        var it = Play(game, "Defiling Daemogoth", "{3}{B}{B}");
        Assert.True(Has(game, it, "Menace"));
        Begin(game, Step.End);
        Assert.Equal("20:20", Lives(game));
        Fight(game, [it, one]);
        Assert.Equal("22:13", Lives(game));
        Cast(game, Named("Shock"), P1);
        Begin(game, Step.End);
        Assert.Equal(11, Life(game, P1));
        Turn(game, P1);
        Fight(game, [foe]);
        Cast(game, "Revitalize");
        Begin(game, Step.End, P1);
        Assert.Equal(11, Life(game, P1));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void Gumdrop_Poisoner_tempts_with_a_treat_and_poisons_for_the_life_gained()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9);
        var card = Held(game, Named("Gumdrop Poisoner // Tempt with Treats"));
        As(game, card, "{B}");
        Assert.Equal((Zone.Exile, 1), (In(game, card), On(game, "Food")));
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Hit(game, foe, P0, 5);
        As(game, card, "{2}{B}");
        Assert.Equal(("3/2 Black Creature Human Warlock", true, "6/6", 18), (Looks(game, card), Has(game, card, "Lifelink"), PT(game, foe), Life(game)));
        Turn(game, P1);
        Assert.Equal("9/9", PT(game, foe));
    }

    [Fact]
    public void Gumdrop_Poisoner_may_spare_everyone()
    {
        var game = Start(new Do(few: true, number: 0));
        ObjectId mine = Mine(game), foe = Foe(game);
        Cast(game, "Angel's Mercy");
        var card = Held(game, Named("Gumdrop Poisoner // Tempt with Treats"));
        As(game, card, "{2}{B}", -1);
        Assert.Equal("2/2 2/2 3/2", PTs(game, mine, foe, card));
    }

    [Theory]
    [InlineData("{W}", "7/7")]
    [InlineData("{B}{B}{G}", "5/5")]
    [InlineData("{B/G}", "6/6")]
    public void Blight_Breath_Catoblepas_shrinks_for_your_devotion(string cost, string pt)
    {
        var game = Start(new Do("Mine|Foe"));
        var foe = Foe(game, 9, 9, cost: "{B}{B}");
        var mine = Mine(game, cost: cost);
        Play(game, "Blight-Breath Catoblepas", "{4}{B}{B}");
        Assert.Equal($"{pt} 2/2", PTs(game, foe, mine));
        Turn(game, P1);
        Assert.Equal("9/9", PT(game, foe));
    }

    [Fact]
    public void Nyleas_Huntmaster_strengthens_for_your_devotion()
    {
        var game = Start(new Do("Foe|Mine"));
        ObjectId mine = Mine(game, cost: "{G}{G/W}{R}"), foe = Foe(game);
        var it = Play(game, "Nylea's Huntmaster", "{3}{G}");
        Assert.Equal("5/2 2/2 4/3", PTs(game, mine, foe, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Thunderous_Might_grows_with_its_controllers_devotion()
    {
        var game = Start(new Do("Foe"));
        ObjectId foe = Foe(game, cost: "{R}{R}"), other = Foe(game);
        Mine(game, cost: "{R}{R}{R}");
        Play(game, "Thunderous Might", "{1}{R}");
        Turn(game, P1);
        Declare(game, foe, other);
        Assert.Equal("6/2 2/2", PTs(game, foe, other));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Sandsteppe_War_Riders_bolster_for_differently_named_artifact_tokens()
    {
        var game = Start();
        var small = Mine(game, 1, 1);
        Stone(game);
        Cast(game, "Raise the Alarm");
        foreach (var token in Tokens(game)) Dies(game, token.Id);
        var it = Play(game, "Sandsteppe War Riders", "{3}{G}");
        Assert.True(Has(game, it, "Trample"));
        Enter(game, "Thraben Inspector");
        Enter(game, "Thraben Inspector");
        Cast(game, "Raise the Alarm");
        foreach (var x in game.State.Battlefield.Where(x => x.Card.Name == "Thraben Inspector" || x.Card.Name == "Soldier").ToList()) Dies(game, x.Id);
        Cast(game, "Servo Exhibition");
        foreach (var x in Tokens(game).Where(x => x.Card.Name == "Servo")) Count(game, x.Id, "+1/+1", 2);
        Go(game, Step.BeginCombat);
        Assert.Equal((2, 0), (Counters(game, small), Counters(game, it)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(2, Counters(game, small));
    }

    [Theory]
    [InlineData("{G}{G}", 1)]
    [InlineData("{G}{U}{R}", 3)]
    [InlineData("{W}{U}{B}{R}", 4)]
    public void Wildgrowth_Archaic_converges(string mana, int counters)
    {
        var game = Start();
        var card = Held(game, Named("Wildgrowth Archaic"));
        Assert.Equal((false, false), (For(game, card, "{G}{U}"), For(game, card, "{W}{U}{B}")));
        As(game, card, mana);
        Assert.Equal((counters, true, true), (Counters(game, card), Has(game, card, "Reach"), Has(game, card, "Trample")));
    }

    [Theory]
    [InlineData("{2}{W}", "{W}{U}{B}", 3)]
    [InlineData("{2}{W}", "{W}{2}", 1)]
    [InlineData("{3}", "{3}", 0)]
    public void Wildgrowth_Archaic_grows_the_creature_spells_you_cast(string cost, string mana, int counters)
    {
        var game = Start();
        var it = As(game, Held(game, Named("Wildgrowth Archaic")), "{G}{G}");
        var made = As(game, Held(game, Creature("New", cost: cost)), mana);
        Assert.Equal((counters, 1), (Counters(game, made), Counters(game, it)));
        Turn(game, P1);
        var theirs = As(game, Held(game, Creature("Theirs", cost: cost), P1), mana, by: P1);
        Assert.Equal(0, Counters(game, theirs));
    }

    [Fact]
    public void Altar_of_the_Goyf_counts_card_types_for_a_lone_attacker()
    {
        var game = Start();
        ObjectId mine = Mine(game), second = Mine(game), goyf = Mine(game, type: "Lhurgoyf"), foe = Foe(game);
        Play(game, "Altar of the Goyf", "{5}");
        Assert.Equal((true, false), (Has(game, goyf, "Trample"), Has(game, mine, "Trample")));
        foreach (var name in new[] { "Bitterblossom", "Shock", "Forest" }) Grave(game, Named(name));
        Grave(game, Named("Shock"), P1);
        Grave(game, Robot("Robot"), P1);
        Declare(game, mine);
        Assert.Equal("8/8", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Declare(game, foe);
        Assert.Equal("2/2", PT(game, foe));
        Turn(game, P0, Step.Untap);
        Declare(game, mine, second);
        Assert.Equal("2/2 2/2", PTs(game, mine, second));
    }

    [Fact]
    public void All_Seeing_Arbiter_loots_and_weakens_until_your_next_turn()
    {
        var game = Start(new Do("Junk|Mine|Foe"));
        var foe = Foe(game, 9, 9);
        Held(game, Creature("Junk", cost: "{2}"));
        foreach (var name in new[] { "Shock", "Lightning Bolt", "Forest" }) Grave(game, Named(name));
        var it = Play(game, "All-Seeing Arbiter", "{4}{U}{U}");
        Assert.Equal((2, true, "6/9"), (Hand(game), Has(game, it, "Flying"), PT(game, foe)));
        Declare(game, it);
        Assert.Equal((3, "3/9"), (Hand(game), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("3/9", PT(game, foe));
        Turn(game, P0);
        Assert.Equal("9/9", PT(game, foe));
    }

    [Fact]
    public void Pyreswipe_Hawk_strikes_with_your_costliest_artifact()
    {
        var game = Start();
        Stone(game, cost: "{3}");
        Stone(game, cost: "{1}");
        Stone(game, P1, cost: "{8}");
        Mine(game, cost: "{9}");
        var it = Play(game, "Pyreswipe Hawk", "{3}{R}{R}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Haste")));
        Declare(game, it);
        Assert.Equal("7/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Pyreswipe_Hawk_steals_an_artifact_with_the_sixth_mana()
    {
        var game = Start();
        ObjectId theirs = Stone(game, P1), second = Stone(game, P1, "Second");
        var it = Play(game, "Pyreswipe Hawk", "{3}{R}{R}");
        Assert.Equal(P1, Whose(game, theirs));
        Cast(game, Creature("Paid", cost: "{2}"));
        Assert.Equal((P0, P1), (Whose(game, theirs), Whose(game, second)));
        Cast(game, Creature("Paid", cost: "{6}"));
        Turn(game, P1);
        Assert.Equal((P0, P1), (Whose(game, theirs), Whose(game, second)));
        game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Assert.Equal(P1, Whose(game, theirs));
    }

    [Theory]
    [InlineData(0, "2/2")]
    [InlineData(5, "7/7")]
    public void Tuya_Bearclaw_matches_the_strongest_other_creature(int power, string pt)
    {
        var game = Start();
        Foe(game, 9, 9);
        if (power > 0) foreach (var each in new[] { power, 1 }) Mine(game, each, 9);
        var it = Play(game, "Tuya Bearclaw", "{1}{R}{G}");
        Declare(game, it);
        Assert.Equal(pt, PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData(2, 24)]
    [InlineData(7, 27)]
    public void Pummeler_for_Hire_heals_for_your_strongest_Giant(int other, int life)
    {
        var game = Start();
        Mine(game, other, 9, type: "Giant");
        Mine(game, 9, 9);
        Foe(game, 9, 9, type: "Giant");
        var it = Play(game, "Pummeler for Hire", "{4}{G}");
        Assert.Equal((life, true, true), (Life(game), Has(game, it, "Reach"), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData(4, "4/5")]
    [InlineData(0, "0/5")]
    public void Orcish_Siegemaster_borrows_the_greatest_power(int power, string pt)
    {
        var game = Start();
        ObjectId orc = Mine(game, 0, 9, type: "Orc"), goblin = Mine(game, 0, 9, type: "Goblin"), bear = Mine(game, power, 9), foe = Foe(game, 9, 9, type: "Orc");
        var it = Play(game, "Orcish Siegemaster", "{2}{R}");
        Assert.Equal((true, true, true, false, false), (Has(game, it, "Trample"), Has(game, orc, "Trample"), Has(game, goblin, "Trample"), Has(game, bear, "Trample"), Has(game, foe, "Trample")));
        Declare(game, it);
        Assert.Equal(pt, PT(game, it));
        Turn(game, P1);
        Assert.Equal("0/5", PT(game, it));
    }

    [Fact]
    public void Pathbreaker_Ibex_tramples_everything()
    {
        var game = Start();
        ObjectId mine = Mine(game, 5, 1), foe = Foe(game, 9, 9);
        var it = Play(game, "Pathbreaker Ibex", "{4}{G}{G}");
        Declare(game, it);
        Assert.Equal(("8/8 10/6 9/9", true, true, false), (PTs(game, it, mine, foe), Has(game, it, "Trample"), Has(game, mine, "Trample"), Has(game, foe, "Trample")));
        Turn(game, P1);
        Assert.Equal(("5/1", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Impetuous_Protege_fetches_its_mentor_and_faces_the_tapped()
    {
        var game = Start(new Do("P0"));
        var mentor = Put(game, "Proud Mentor", zone: Zone.Library);
        Mine(game, 9, 9);
        ObjectId tapped = Foe(game, 3, 3), awake = Foe(game, 6, 6);
        var it = Play(game, "Impetuous Protege", "{2}{R}");
        Assert.Equal(Zone.Hand, In(game, mentor));
        Taps(game, tapped, Mine(game, 8, 8));
        Declare(game, it);
        Assert.Equal(("3/4", false), (PT(game, it), Tapped(game, awake)));
        Turn(game, P1);
        Assert.Equal("0/4", PT(game, it));
    }

    [Fact]
    public void Velican_Dragon_gains_a_random_power_attacking_and_blocking()
    {
        List<int> gained = [];
        for (var seed = 0; seed < 40; seed++)
        {
            var game = Start();
            for (var i = 0; i < seed; i++) game.Rng.Next();
            var it = seed == 0 ? Play(game, "Velican Dragon", "{5}{R}{R}") : Enter(game, "Velican Dragon");
            Assert.True(Has(game, it, "Flying"));
            if (seed % 2 == 0) Declare(game, it);
            else
            {
                Turn(game, P1);
                var foe = Foe(game, 0, 9);
                foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [foe], (it, foe));
            }
            Assert.Equal(5, Now(game, it).Toughness);
            gained.Add(Now(game, it).Power - 5);
        }
        Assert.Equal([0, 1, 2, 3, 4, 5], gained.Distinct().Order());
        Assert.Contains(gained.Where((_, i) => i % 2 == 1), x => x > 0);
    }

    [Theory]
    [InlineData(5, "Bear", "Creature", "3/9")]
    [InlineData(5, "Dragon", "Creature", "5/9")]
    [InlineData(5, "Bear", "Artifact Creature", "5/9")]
    public void Catacomb_Dragon_halves_its_blocker(int power, string type, string types, string pt)
    {
        var game = Start();
        ObjectId foe = Put(game, Body("Foe", power, 9, type, keywords: "Flying") with { Types = [.. types.Split(' ')] }, P1), idle = Foe(game, 5, 9);
        var it = Play(game, "Catacomb Dragon", "{4}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [it], (foe, it));
        Assert.Equal((it, $"{pt} 5/9 4/4"), (game.State.Object(foe).Blocking, PTs(game, foe, idle, it)));
        Turn(game, P1);
        Assert.Equal("5/9", PT(game, foe));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 4)]
    public void Sky_Cycle_burns_for_your_Vehicles_and_is_crewed(bool another, int damage)
    {
        var game = Start(new Do("Foe"));
        if (another) Put(game, "Smuggler's Copter");
        Put(game, "Smuggler's Copter", P1);
        ObjectId mine = Mine(game), foe = Foe(game, 1, 9);
        var it = Play(game, "Sky Cycle", "{4}{R}");
        Assert.Equal((damage, true, "Red Artifact Vehicle"), (Damage(game, foe), Has(game, it, "Flying"), Looks(game, it)));
        Pay(game, it);
        Assert.Equal(("4/3 Red Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, mine)));
    }

    [Fact]
    public void Sky_Cycle_may_spare_everyone()
    {
        var game = Start(new Do(few: true));
        var foe = Foe(game, 1, 9);
        Play(game, "Sky Cycle", "{4}{R}");
        Assert.Equal(0, Damage(game, foe));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(5, 2)]
    public void Endless_Ranks_of_the_Dead_adds_half_of_your_Zombies(int zombies, int made)
    {
        var game = Start();
        for (var i = 0; i < zombies; i++) Mine(game, type: "Zombie");
        for (var i = 0; i < 4; i++) Foe(game, type: "Zombie");
        Play(game, "Endless Ranks of the Dead", "{2}{B}{B}");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(made, Tokens(game).Count(x => Looks(game, x.Id) == "2/2 Black Creature Zombie"));
    }

    [Fact]
    public void Imskir_is_cheaper_with_artifacts_draws_for_half_and_hurls_them()
    {
        var game = Start(new Do("P1|Big"));
        for (var i = 0; i < 4; i++) Stone(game);
        ObjectId big = Stone(game, name: "Big", cost: "{4}"), theirs = Stone(game, P1);
        var card = Held(game, Named("Imskir Iron-Eater"));
        Assert.Equal((false, false), (For(game, card, "{B}{R}"), For(game, card, "{1}{R}{R}")));
        As(game, card, "{1}{B}{R}");
        Assert.Equal((2, "18:20"), (Hand(game), Lives(game)));
        Pay(game, card, "{3}{R}");
        Assert.Equal(("18:16", Zone.Graveyard, Zone.Battlefield), (Lives(game), In(game, big), In(game, theirs)));
        foreach (var x in game.State.Battlefield.Where(x => x.Card.Name == "Stone" && x.Controller == P0).ToList()) Dies(game, x.Id);
        Assert.False(Offered(game, card, "{3}{R}"));
    }

    [Theory]
    [InlineData("Divination", false, 23)]
    [InlineData("Demolish", false, 20)]
    [InlineData("Demolish", true, 20)]
    [InlineData("Angel's Mercy", true, 27)]
    public void Gandalf_casts_a_spell_free_for_twice_your_legendary_Wizards(string spell, bool another, int life)
    {
        var game = Start();
        if (another) Put(game, Legend("Mage", type: "Wizard"), P0);
        Put(game, Legend("Theirs", type: "Wizard"), P1);
        Mine(game, type: "Wizard");
        var stone = Stone(game, P1);
        Play(game, "Gandalf, Party Guest", "{1}{U}{R}{W}");
        var card = Held(game, Named(spell));
        Pool(game, "");
        Go(game, Step.BeginCombat);
        var cast = another;
        Assert.Equal((cast ? Zone.Graveyard : Zone.Hand, spell == "Angel's Mercy" ? life : 20), (In(game, card), Life(game)));
        Assert.Equal(cast && spell == "Demolish" ? Zone.Graveyard : Zone.Battlefield, In(game, stone));
    }

    [Fact]
    public void Gandalf_casts_no_creature_and_only_one_spell_in_your_own_combat()
    {
        var game = Start();
        Enter(game, "Gandalf, Party Guest");
        ObjectId bear = Held(game, Bear), one = Held(game, Named("Revitalize")), two = Held(game, Named("Revitalize"));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((23, Zone.Hand, 1), (Life(game), In(game, bear), new[] { one, two }.Count(x => In(game, x) == Zone.Hand)));
    }

    [Fact]
    public void Dwarven_Shrine_burns_each_caster_for_the_spells_namesakes()
    {
        var game = Start();
        Play(game, "Dwarven Shrine", "{1}{R}{R}");
        Cast(game, "Opt");
        Assert.Equal("20:20", Lives(game));
        Cast(game, "Opt", P1);
        Assert.Equal("20:18", Lives(game));
        Cast(game, "Opt");
        Assert.Equal("16:18", Lives(game));
    }

    [Theory]
    [InlineData("{2}{W}{W}", 0)]
    [InlineData("{3}{W}{W}{W}", 1)]
    [InlineData("{4}{W}{W}{W}{W}", 2)]
    public void Marshals_Anthem_returns_a_creature_for_each_kick(string mana, int back)
    {
        var game = Start();
        ObjectId[] dead = [Grave(game, Bear), Grave(game, Bear), Grave(game, Bear)];
        ObjectId spell = Grave(game, Named("Shock")), theirs = Grave(game, Bear, P1), mine = Mine(game), foe = Foe(game);
        var card = Held(game, Named("Marshal's Anthem"));
        Assert.False(For(game, card, "{3}{W}"));
        As(game, card, mana);
        Assert.Equal((back, "Graveyard,Graveyard", "3/3 2/2"), (dead.Count(x => In(game, x) == Zone.Battlefield), Zones(game, spell, theirs), PTs(game, mine, foe)));
    }

    [Theory]
    [InlineData("Forest;Swamp", "3/3 3/3")]
    [InlineData("Swamp;Swamp", "6/6")]
    public void Cracked_Earth_Technique_earthbends_twice(string lands, string pts)
    {
        var game = Start(new Picks(lands));
        ObjectId[] mine = [Lands(game, 1)[0], Lands(game, 1, "Swamp")[0]];
        Play(game, "Cracked Earth Technique", "{4}{G}");
        Assert.Equal((pts, 23), (PTs(game, [.. mine.Where(l => Now(game, l).Types.Contains("Creature"))]), Life(game)));
    }

    [Fact]
    public void Dai_Li_Agents_still_earthbend_the_second_land_where_the_first_is_gone()
    {
        var game = Start(new Picks("Forest;Swamp"));
        ObjectId forest = Lands(game, 1)[0], swamp = Lands(game, 1, "Swamp")[0];
        Play(game, "Dai Li Agents", "{3}{B}{G}", settle: false);
        ResolveTop(game);
        game.MoveToZone(forest, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("1/1", Zone.Graveyard), (PT(game, swamp), In(game, forest)));
    }

    [Fact]
    public void Magmablood_Archaic_counts_the_colors_of_the_spell_cast()
    {
        var game = Start();
        var it = As(game, Held(game, Named("Magmablood Archaic")), "{R}{R}{R}");
        var mine = Mine(game);
        As(game, Held(game, Thing("Trick", "{3}", "Sorcery")), "{W}{U}{B}");
        Assert.Equal((1, "5/2"), (Counters(game, it), PT(game, mine)));
        As(game, Held(game, Thing("Trick", "{3}", "Sorcery")), "{3}");
        Assert.Equal("5/2", PT(game, mine));
    }

    [Fact]
    public void Syr_Faren_with_negative_power_takes_nothing()
    {
        var game = Start(new Do("Mine"), new Do("Syr Faren, the Hengehammer"));
        var mine = Mine(game);
        var it = Enter(game, "Syr Faren, the Hengehammer");
        Cast(game, "Dizzy Spell", P1);
        Declare(game, it, mine);
        Assert.Equal("-1/2 2/2", PTs(game, it, mine));
    }
}
