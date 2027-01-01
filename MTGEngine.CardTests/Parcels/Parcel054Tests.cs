using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace MTGEngine.CardTests.Parcels;

public sealed class Parcel054Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Trick(string cost = "{1}") => Thing("Trick", cost, "Instant");

    static CardDefinition Charm(string cost = "{1}{W}") => Thing("Charm", cost, "Enchantment");

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Buried(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, of))];

    /// <summary>Answers as <see cref="CardPlay.Do"/>, and keeps what was offered each time ("0-1 Bear|Relic") and what was asked.</summary>
    sealed class Watch(Do by) : IDecisionMaker
    {
        public Do By { get; set; } = by;

        public List<string> Offers { get; } = [];

        public List<string> Questions { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets x)
                Offers.Add($"{x.Min}-{x.Max} {string.Join("|", x.Candidates.Select(c => c.IsPlayer ? "P" + c.Player.Value.Value : state.Object(c.Object.Value).Card.Name).Order(StringComparer.Ordinal))}");
            if (decision is YesNo asked)
                Questions.Add(asked.Prompt);
            return By.Decide(state, decision);
        }
    }

    static readonly ConditionalWeakTable<Game, Watch[]> _watches = [];

    static Game Open(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, Do them = null)
    {
        Watch[] both = [new(new Do(wants, no, number, says, yes, few)), new(them ?? new Do())];
        var game = Start(both[0], both[1]);
        _agents.AddOrUpdate(game, [both[0].By, both[1].By]);
        _watches.Add(game, both);
        return game;
    }

    static Watch Watched(Game game, PlayerId? of = null) => _watches.TryGetValue(game, out var both) ? both[(of ?? P0).Value] : throw new InvalidOperationException("not opened");

    /// <summary>From here on a player answers so.</summary>
    static void Wants(Game game, string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, PlayerId? who = null)
    {
        Watched(game, who).By = new Do(wants, no, number, says, yes, few);
        _agents.AddOrUpdate(game, [Watched(game).By, Watched(game, P1).By]);
    }

    /// <summary>What a player was last offered to choose from, or null.</summary>
    static string Offer(Game game, PlayerId? of = null) => Watched(game, of).Offers.LastOrDefault();

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static string Made(Game game, PlayerId? of = null) => string.Join("|", Tokens(game, of).Select(x => $"{Looks(game, x.Id)} {string.Join(" ", Now(game, x.Id).Keywords.Order())}".Trim()).Order(StringComparer.Ordinal));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static void LivesAre(Game game, int life, PlayerId? of = null) => game.Emit(new LifeChanged(of ?? P0, life - Life(game, of), "test"));

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static int Waiting(Game game)
    {
        game.CheckStateAndTriggers();
        return game.State.Stack.Count;
    }

    /// <summary>Begins a step without resolving anything: how many abilities wait on the stack then.</summary>
    static int Waits(Game game, Step step, PlayerId? whose = null)
    {
        Assert.Empty(game.State.Stack);
        game.Emit(new StepBegan(step, whose ?? P0));
        return Waiting(game);
    }

    /// <summary>The next turn up to where a step begins, without resolving what triggers in it.</summary>
    static int NextWaits(Game game, PlayerId player, Step step)
    {
        Next(game, player, Step.Untap);
        return Waits(game, step, player);
    }

    /// <summary>Declares attackers without resolving what triggers: how many abilities wait on the stack then.</summary>
    static int AttackWaits(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Watched(game, game.State.ActivePlayer).By.Attacking = attackers;
        game.Emit(new StepBegan(Step.DeclareAttackers, game.State.ActivePlayer));
        typeof(Game).GetMethod("DeclareAttackers", Hidden).Invoke(game, null);
        var waiting = Waiting(game);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "did not attack"));
        return waiting;
    }

    /// <summary>A player's next turn with its untap step.</summary>
    static void Turn(Game game, PlayerId player, Step step = Step.Main1)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        Begin(game, step, player);
    }

    /// <summary>The active player's combat up to its attackers.</summary>
    static void Swing(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "did not attack"));
    }

    /// <summary>The rest of it.</summary>
    static void Finish(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, attackers, blocks);
        game.Emit(new CombatEnded());
    }

    static CastSpell Way(Game game, ObjectId card, string how, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && (how is null ? x.Alternative == -1 : Game.AlternativeName(x.Alternative) == how));
    }

    /// <summary>Casts a card some way ("with evoke") for exactly what that costs.</summary>
    static ObjectId As(Game game, ObjectId card, string how, string mana, bool settle = true, PlayerId? by = null)
    {
        foreach (var less in TooLittle(mana))
            Assert.True(Way(game, card, how, less, by) is null, $"castable for {less}");
        var cast = Way(game, card, how, mana, by);
        Assert.True(cast is not null, "not castable");
        game.Take(cast, by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    /// <summary>Casts a card of the corpus from the hand with just this mana.</summary>
    static ObjectId Casts(Game game, string name, string mana, PlayerId? by = null, bool settle = true) => As(game, Held(game, Named(name), by), null, mana, settle, by);

    /// <summary>Blocks that the engine allows: the names of the blockers.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, attackers, blocks);
        return string.Join(" ", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    // ---- "… if …" asked as the ability resolves ----------------------------------------------------------------

    [Theory]
    [InlineData(3, false, 1)]
    [InlineData(3, true, 0)]
    [InlineData(2, false, 0)]
    public void Stormbeacon_Blade_draws_for_three_attackers_as_it_resolves(int attackers, bool oneLeaves, int drawn)
    {
        var game = Open("Mine");
        var mine = Mine(game);
        ObjectId[] all = [mine, .. Enumerable.Range(1, 3).Select(x => Mine(game, "Other" + x))];
        var it = Play(game, "Stormbeacon Blade", "{1}{W}");
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal("5/2", PT(game, mine));
        Assert.Equal(1, AttackWaits(game, all[..attackers]));
        if (oneLeaves) game.MoveToZone(all[1], Zone.Graveyard);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Stormbeacon_Blade_stays_quiet_when_others_attack()
    {
        var game = Open("Mine");
        Mine(game);
        ObjectId[] others = [.. Enumerable.Range(1, 3).Select(x => Mine(game, "Other" + x))];
        Pay(game, Enter(game, "Stormbeacon Blade"), "{2}", "equip");
        Assert.Equal(0, AttackWaits(game, others));
    }

    [Theory]
    [InlineData("Triumph of Cruelty", "{2}{B}", 3, 2, 0, "0:1")]
    [InlineData("Triumph of Cruelty", "{2}{B}", 2, 2, 0, "0:1")]
    [InlineData("Triumph of Cruelty", "{2}{B}", 1, 2, 0, "0:2")]
    [InlineData("Triumph of Cruelty", "{2}{B}", 1, 2, 1, "0:1")]
    [InlineData("Triumph of Cruelty", "{2}{B}", -1, -1, 0, "0:2")]
    [InlineData("Triumph of Ferocity", "{2}{G}", 3, 2, 0, "1:2")]
    [InlineData("Triumph of Ferocity", "{2}{G}", 2, 2, 0, "1:2")]
    [InlineData("Triumph of Ferocity", "{2}{G}", 1, 2, 0, "0:2")]
    [InlineData("Triumph of Ferocity", "{2}{G}", 1, 2, 1, "1:2")]
    [InlineData("Triumph of Ferocity", "{2}{G}", -1, -1, 0, "0:2")]
    public void Triumphs_ask_for_the_greatest_power_as_they_resolve(string name, string cost, int mine, int foe, int pump, string hands)
    {
        var game = Open();
        for (var i = 0; i < 2; i++) Held(game, Creature("Card" + i), P1);
        Play(game, name, cost);
        var own = mine >= 0 ? Mine(game, power: mine) : default;
        if (foe >= 0) Foe(game, power: foe);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(1, NextWaits(game, P0, Step.Upkeep));
        if (pump > 0) game.Emit(new CountersChanged(own, "+1/+1", pump));
        Settle(game);
        Assert.Equal(hands, Hands(game));
    }

    [Fact]
    public void Thickest_in_the_Thicket_doubles_the_power_its_target_has_as_it_resolves()
    {
        var game = Open("Mine");
        var (mine, foe) = (Mine(game, power: 3, toughness: 1), Foe(game));
        Play(game, "Thickest in the Thicket", "{3}{G}{G}", settle: false);
        ResolveTop(game);
        Assert.Equal("1-1 Foe|Mine", Offer(game));
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        ResolveTop(game);
        Assert.Equal((5, "8/6", "2/2"), (Counters(game, mine), PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData(1, 0, 2)]
    [InlineData(4, 0, 2)]
    [InlineData(5, 0, 0)]
    [InlineData(5, 1, 2)]
    public void Thickest_in_the_Thicket_draws_two_for_the_greatest_power(int foe, int pump, int drawn)
    {
        var game = Open("Mine");
        var mine = Mine(game);
        Play(game, "Thickest in the Thicket", "{3}{G}{G}");
        Foe(game, power: foe);
        Assert.Equal(0, Waits(game, Step.End, P1));
        Assert.Equal(1, Waits(game, Step.End));
        if (pump > 0) game.Emit(new CountersChanged(mine, "+1/+1", pump));
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Cleric", 0, false, 2)]
    [InlineData("Druid", 0, false, 2)]
    [InlineData("Shaman", 0, false, 2)]
    [InlineData("Warlock", 0, false, 2)]
    [InlineData("Wizard", 0, true, 2)]
    [InlineData("Wizard", 1, false, 1)]
    [InlineData("Bear", 0, false, 1)]
    public void Mentors_Guidance_is_copied_for_the_learned_as_its_trigger_resolves(string type, int whose, bool late, int drawn)
    {
        var game = Open();
        if (!late) Put(game, Creature("Mentor", type: type), new PlayerId(whose));
        Play(game, "Mentor's Guidance", "{2}{U}", settle: false);
        Assert.Equal(2, Waiting(game));
        if (late) Put(game, Creature("Mentor", type: type), new PlayerId(whose));
        Settle(game);
        Assert.Equal((drawn, drawn), (Hand(game), game.Log.OfType<Scryed>().Count(x => !x.Surveil && x.Player == P0 && x.Top.Count + x.Bottom.Count == 1)));
    }

    [Fact]
    public void Mentors_Guidance_is_copied_once_for_a_planeswalker_and_a_wizard()
    {
        var game = Open();
        Put(game, "Jace Beleren");
        Mine(game, type: "Wizard");
        Play(game, "Mentor's Guidance", "{2}{U}");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Mentors_Guidance_is_copied_for_a_planeswalker_alone()
    {
        var game = Open();
        Put(game, "Jace Beleren");
        Play(game, "Mentor's Guidance", "{2}{U}");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(4, 0, 0, true)]
    [InlineData(3, 0, 0, false)]
    [InlineData(3, 0, 1, true)]
    [InlineData(4, 1, 0, false)]
    public void Scalestorm_Summoner_makes_a_Dinosaur_beside_a_power_of_four(int power, int whose, int pump, bool made)
    {
        var game = Open();
        var it = Play(game, "Scalestorm Summoner", "{2}{R}");
        var other = Put(game, Creature("Other", power), new PlayerId(whose));
        Assert.Equal(1, AttackWaits(game, it));
        if (pump > 0) game.Emit(new CountersChanged(other, "+1/+1", pump));
        Settle(game);
        Assert.Equal(("3/3", made ? "3/1 Red Creature Dinosaur" : ""), (PT(game, it), Made(game)));
    }

    [Theory]
    [InlineData(2, 2, 1)]
    [InlineData(3, 2, 1)]
    [InlineData(2, 3, 0)]
    public void High_Score_draws_for_a_creature_with_the_greatest_power(int mine, int foe, int drawn)
    {
        var game = Open();
        Play(game, "High Score", "{2}{G}");
        Mine(game, power: mine);
        Foe(game, power: foe);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.End);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void High_Score_adds_a_counter_to_those_put_on_your_creatures()
    {
        var game = Open("Mine");
        var (mine, foe) = (Mine(game), Foe(game));
        Enter(game, "High Score");
        Cast(game, "Battlegrowth");
        Wants(game, "Foe");
        Cast(game, "Battlegrowth");
        Assert.Equal((2, 1), (Counters(game, mine), Counters(game, foe)));
        Assert.Equal(2, Counters(game, Cast(game, "Servant of the Scale")));
        Assert.Equal(3, Counters(game, Cast(game, "Ornitharch")));
        Next(game, P1);
        Assert.Equal(1, Counters(game, Cast(game, "Servant of the Scale", P1)));
    }

    [Theory]
    [InlineData("mine", 1)]
    [InlineData("late", 1)]
    [InlineData("theirs", 0)]
    [InlineData("gone", 0)]
    public void Chronicler_of_Heroes_draws_beside_a_creature_with_a_counter(string counter, int drawn)
    {
        var game = Open();
        var (mine, foe) = (Mine(game), Foe(game));
        if (counter is "mine" or "gone") Count(game, mine, "+1/+1", 1);
        if (counter == "theirs") Count(game, foe, "+1/+1", 1);
        Play(game, "Chronicler of Heroes", "{1}{G}{W}", settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        if (counter == "late") game.Emit(new CountersChanged(mine, "+1/+1", 1));
        if (counter == "gone") game.Emit(new CountersChanged(mine, "+1/+1", -1));
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(2, 0, false, 3)]
    [InlineData(1, 0, false, 0)]
    [InlineData(1, 1, false, 3)]
    [InlineData(2, 0, true, 0)]
    public void Inga_Rune_Eyes_dying_draws_three_where_three_creatures_died(int before, int meanwhile, bool lastTurn, int drawn)
    {
        var game = Open();
        ObjectId[] others = [Mine(game), Foe(game)];
        Put(game, Relic, P0);
        var it = Play(game, "Inga Rune-Eyes", "{3}{U}");
        Assert.Equal(3, game.Log.OfType<Scryed>().Where(x => x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count));
        Dies(game, game.Find("Relic").Id);
        foreach (var x in others[..before]) Dies(game, x);
        if (lastTurn) Next(game, P1);
        game.MoveToZone(it, Zone.Graveyard);
        Assert.Equal(1, Waiting(game));
        foreach (var x in others[before..(before + meanwhile)]) game.MoveToZone(x, Zone.Graveyard);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("none", 0)]
    [InlineData("one", 1)]
    [InlineData("one that died", 1)]
    [InlineData("theirs", 0)]
    [InlineData("relic", 0)]
    [InlineData("one, a turn later", 0)]
    public void Park_Heights_Pegasus_draws_where_two_creatures_entered(string other, int drawn)
    {
        var game = Open();
        var it = Play(game, "Park Heights Pegasus", "{G}{W}");
        if (other.StartsWith("one")) Mine(game);
        if (other == "one that died") Dies(game, game.Find("Mine").Id);
        if (other == "theirs") Foe(game);
        if (other == "relic") Put(game, Relic, P0);
        if (other.EndsWith("later")) { Next(game, P1); Next(game, P0); Mine(game, "New"); }
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        Fight(game, [it]);
        Assert.Equal((18, drawn), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("{U}", 0, false, 1)]
    [InlineData("{R}", 0, false, 0)]
    [InlineData("{U}", 1, false, 0)]
    [InlineData("", 0, false, 0)]
    [InlineData("{U}", 0, true, 1)]
    public void Dream_Thief_draws_for_another_blue_spell(string cost, int caster, bool late, int drawn)
    {
        var game = Open();
        if (cost != "" && !late) Cast(game, Trick(cost), new PlayerId(caster));
        var it = Play(game, "Dream Thief", "{2}{U}", settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        if (late)
        {
            Cast(game, Trick(cost), settle: false);
            ResolveTop(game);
        }
        Settle(game);
        Assert.Equal((true, drawn), (Has(game, it, "Flying"), Hand(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Dream_Thief_put_down_counts_any_blue_spell_of_this_turn(bool thisTurn, int drawn)
    {
        var game = Open();
        Cast(game, Trick("{U}"));
        if (!thisTurn) Next(game, P1);
        Enter(game, "Dream Thief");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("mine", true)]
    [InlineData("late", true)]
    [InlineData("theirs", false)]
    [InlineData("none", false)]
    public void Barrowin_returns_a_cheap_creature_after_a_dungeon(string dungeon, bool back)
    {
        var game = Open("Three", says: "Phandelver");
        var it = Play(game, "Barrowin of Clan Undurr", "{2}{W}{B}");
        Assert.Equal(1, game.P0().DungeonRoom);
        var three = Buried(game, Creature("Three", cost: "{2}{G}"));
        Buried(game, Creature("Four", cost: "{3}{G}"));
        Buried(game, Trick());
        Buried(game, Creature("Theirs"), P1);
        if (dungeon is "mine" or "theirs") game.Emit(new DungeonCompleted(dungeon == "mine" ? P0 : P1, "Lost Mine of Phandelver"));
        Assert.Equal(1, AttackWaits(game, it));
        if (dungeon == "late") game.Emit(new DungeonCompleted(P0, "Lost Mine of Phandelver"));
        Settle(game);
        Assert.Equal(back ? Zone.Battlefield : Zone.Graveyard, In(game, three));
        if (back) Assert.Equal("0-1 Three", Offer(game));
    }

    [Fact]
    public void Haliya_gains_for_what_enters_and_draws_for_three()
    {
        var game = Open();
        Play(game, "Haliya, Guided by Light", "{2}{W}");
        Assert.Equal(21, Life(game));
        Put(game, Relic, P0);
        Settle(game);
        Assert.Equal(22, Life(game));
        foreach (var (card, who) in new[] { (Charm(), P0), (Cards.Basic("Forest"), P0), (Bear, P1), (Relic, P1) })
            Put(game, card, who);
        Settle(game);
        Assert.Equal(22, Life(game));
        Begin(game, Step.End);
        Assert.Equal(0, Hand(game));
        Mine(game);
        Settle(game);
        LivesAre(game, 5);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.End);
        Assert.Equal(1, Hand(game));
        Next(game, P1);
        Next(game, P0, Step.End);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Haliya_warps_in_for_a_turn_and_is_cast_later()
    {
        var game = Open();
        var it = As(game, Held(game, Named("Haliya, Guided by Light")), "with warp", "{W}");
        Assert.Equal((Zone.Battlefield, 21), (In(game, it), Life(game)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
        Begin(game, Step.Main1);
        Assert.False(CanCast(game, it));
        Next(game, P1);
        Next(game, P0);
        As(game, it, null, "{2}{W}");
        Assert.Equal((Zone.Battlefield, 22), (In(game, it), Life(game)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Samurai", false, false, true)]
    [InlineData("Bear", false, false, false)]
    [InlineData("Samurai", true, false, true)]
    [InlineData("Samurai", false, true, true)]
    public void Oathkeeper_brings_a_Samurai_card_back(string type, bool theirs, bool frog, bool back)
    {
        var game = Open("Wearer");
        var wearer = Put(game, Creature("Wearer", type: type), theirs ? P1 : P0);
        if (theirs) game.Emit(new ControlChanged(wearer, P0));
        var it = Play(game, "Oathkeeper, Takeno's Daisho", "{3}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal("5/3", PT(game, wearer));
        if (frog) Assert.Equal("4/2 Blue Creature Frog", (Cast(game, "Turn to Frog"), Looks(game, wearer)).Item2);
        Dies(game, wearer);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back || !theirs ? P0 : P1), (In(game, wearer), Whose(game, wearer)));
        if (back) Assert.Equal("2/2", PT(game, wearer));
    }

    [Theory]
    [InlineData(Zone.Graveyard, Zone.Exile)]
    [InlineData(Zone.Hand, Zone.Battlefield)]
    public void Oathkeeper_put_into_a_graveyard_exiles_its_wearer(Zone to, Zone wearerIs)
    {
        var game = Open("Wearer");
        var (wearer, other) = (Mine(game, "Wearer"), Mine(game));
        var it = Enter(game, "Oathkeeper, Takeno's Daisho");
        Pay(game, it, "{2}", "equip");
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal((wearerIs, Zone.Battlefield), (In(game, wearer), In(game, other)));
    }

    [Fact]
    public void Cryptic_Pursuit_manifests_for_a_spell_from_the_hand_and_lets_what_was_a_spell_be_cast()
    {
        var game = Open("P1");
        Play(game, "Cryptic Pursuit", "{2}{U}{R}");
        var shock = Top(game, "Shock");
        Cast(game, Creature("Beast"));
        Cast(game, Trick(), P1);
        Assert.Equal(Zone.Library, In(game, shock));
        Cast(game, Trick());
        Assert.Equal((Zone.Battlefield, true, "2/2 Colorless Creature"), (In(game, shock), game.State.Object(shock).FaceDown, Looks(game, shock)));
        Dies(game, shock);
        Assert.Equal(Zone.Exile, In(game, shock));
        var deck = Library(game);
        Next(game, P1);
        Assert.True(CanCast(game, shock));
        Next(game, P0, Step.End);
        As(game, shock, null, "{R}");
        Assert.Equal((18, deck, Zone.Graveyard), (Life(game, P1), Library(game), In(game, shock)));
    }

    [Theory]
    [InlineData("Divination", Zone.Exile)]
    [InlineData("Wind Drake", Zone.Graveyard)]
    [InlineData("Bonesplitter", Zone.Graveyard)]
    public void Cryptic_Pursuit_exiles_only_what_is_an_instant_or_sorcery_card_until_the_end_of_your_next_turn(string card, Zone to)
    {
        var game = Open();
        Enter(game, "Cryptic Pursuit");
        var top = Top(game, card);
        Cast(game, Thing("Rite", "{1}", "Sorcery"));
        Dies(game, top);
        Assert.Equal((to, to == Zone.Exile), (In(game, top), CanCast(game, top)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(to == Zone.Exile, CanCast(game, top));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Cryptic_Pursuit_leaves_their_face_down_creature_and_a_face_up_one()
    {
        var game = Open("Wind Drake");
        Enter(game, "Cryptic Pursuit", P1);
        var theirs = Top(game, "Shock", P1);
        Cast(game, Trick(), P1);
        Dies(game, game.Find("Cryptic Pursuit").Id);
        Enter(game, "Cryptic Pursuit");
        Assert.True(game.State.Object(theirs).FaceDown);
        Dies(game, theirs);
        Assert.Equal(Zone.Graveyard, In(game, theirs));
    }

    [Theory]
    [InlineData(20, 20, 19)]
    [InlineData(11, 11, 19)]
    [InlineData(10, 10, 20)]
    [InlineData(11, 10, 20)]
    [InlineData(10, 11, 19)]
    public void Vampire_Lacerator_bleeds_you_unless_an_opponent_is_low(int before, int after, int life)
    {
        var game = Open();
        Assert.Equal("2/2", PT(game, Play(game, "Vampire Lacerator", "{B}")));
        LivesAre(game, before, P1);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(1, Waits(game, Step.Upkeep));
        LivesAre(game, after, P1);
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("Pirate", 0, false, 20)]
    [InlineData("Pirate", 0, true, 20)]
    [InlineData("Pirate", 1, false, 18)]
    [InlineData("Bear", 0, false, 18)]
    public void Fathom_Fleet_Boarder_costs_two_life_without_another_Pirate(string type, int whose, bool late, int life)
    {
        var game = Open();
        if (!late) Put(game, Creature("Mate", type: type), new PlayerId(whose));
        Play(game, "Fathom Fleet Boarder", "{2}{B}", settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        if (late) Put(game, Creature("Mate", type: type), new PlayerId(whose));
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("theirs", true)]
    [InlineData("mine", false)]
    [InlineData("none", false)]
    [InlineData("last turn", false)]
    [InlineData("lost life", false)]
    public void War_Elemental_stays_where_an_opponent_was_dealt_damage(string damage, bool stays)
    {
        var game = Open();
        var mine = Mine(game);
        if (damage is "theirs" or "last turn") Hit(game, mine, P1, 1);
        if (damage == "last turn") Next(game, P0);
        if (damage == "mine") Hit(game, mine, P0, 1);
        if (damage == "lost life") LivesAre(game, 15, P1);
        var it = Play(game, "War Elemental", "{R}{R}{R}");
        Assert.Equal(stays ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (!stays) return;
        Assert.Equal("1/1", PT(game, it));
        Hit(game, mine, P1, 3, combat: false);
        Hit(game, mine, P0, 5);
        Assert.Equal("4/4", PT(game, it));
        Fight(game, [it]);
        Assert.Equal((12, "8/8"), (Life(game, P1), PT(game, it)));
    }

    // ---- "At the beginning of …, if …" -------------------------------------------------------------------------

    [Fact]
    public void Nether_Spirit_can_be_cast() => Assert.Equal("2/2 Black Creature Spirit", Cast("Nether Spirit", "{1}{B}{B}"));

    static string Cast(string name, string mana)
    {
        var game = Open();
        return Looks(game, Play(game, name, mana));
    }

    [Theory]
    [InlineData("alone", true, 1, Zone.Battlefield)]
    [InlineData("alone", false, 1, Zone.Graveyard)]
    [InlineData("with a trick", true, 1, Zone.Battlefield)]
    [InlineData("with theirs", true, 1, Zone.Battlefield)]
    [InlineData("with a bear", true, 0, Zone.Graveyard)]
    [InlineData("with its double", true, 0, Zone.Graveyard)]
    [InlineData("with a late bear", true, 1, Zone.Graveyard)]
    public void Nether_Spirit_returns_as_the_only_creature_card(string how, bool yes, int waits, Zone to)
    {
        var game = Open(yes: yes);
        var it = Buried(game, Named("Nether Spirit"));
        if (how == "with a trick") Buried(game, Trick());
        if (how == "with theirs") Buried(game, Bear, P1);
        if (how == "with a bear") Buried(game, Bear);
        if (how == "with its double") Buried(game, Named("Nether Spirit"));
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (how == "with a late bear") Buried(game, Bear);
        Settle(game);
        Assert.Equal(to, In(game, it));
    }

    [Theory]
    [InlineData("both", 1, 2)]
    [InlineData("one that is both", 1, 2)]
    [InlineData("relic", 0, 0)]
    [InlineData("charm", 0, 0)]
    [InlineData("theirs", 0, 0)]
    [InlineData("gone", 1, 1)]
    public void Naomi_brings_Samurai_beside_an_artifact_and_an_enchantment(string with, int waits, int made)
    {
        var game = Open();
        var who = with == "theirs" ? P1 : P0;
        if (with is "both" or "relic" or "theirs" or "gone") Put(game, Relic, who);
        if (with is "both" or "charm" or "theirs" or "gone") Put(game, Charm(), who);
        if (with == "one that is both") Put(game, Thing("Shrine", "{2}", "Artifact", "Enchantment"), P0);
        var it = Play(game, "Naomi, Pillar of Order", "{3}{W}{B}");
        Assert.Equal(waits == 0 ? "" : "2/2 White Creature Samurai Vigilance", Made(game));
        Assert.Equal(waits, AttackWaits(game, it));
        if (with == "gone") game.MoveToZone(game.Find("Relic").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal(made, Tokens(game).Count);
    }

    [Fact]
    public void Eshki_Dragonclaw_grows_where_you_cast_a_creature_and_another_spell()
    {
        var game = Open(them: new Do("Eshki Dragonclaw"));
        var it = Play(game, "Eshki Dragonclaw", "{1}{G}{U}{R}");
        Assert.True(Has(game, it, "Vigilance") && Has(game, it, "Trample"));
        Cast(game, Trick(), P1);
        Begin(game, Step.BeginCombat);
        Assert.Equal((0, "4/4"), (Hand(game), PT(game, it)));
        Cast(game, Trick());
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal((0, "4/4"), (Hand(game), PT(game, it)));
        Begin(game, Step.BeginCombat);
        Assert.Equal((1, "6/6"), (Hand(game), PT(game, it)));
        Next(game, P1);
        Next(game, P0, Step.BeginCombat);
        Assert.Equal((1, "6/6"), (Hand(game), PT(game, it)));
        Cast(game, Trick());
        Cast(game, Trick());
        Begin(game, Step.BeginCombat);
        Assert.Equal((1, "6/6"), (Hand(game), PT(game, it)));
        Casts(game, "Shock", "{R}", P1);
        Assert.Equal(0, game.State.Object(it).Damage);
        var shock = Held(game, Named("Shock"), P1);
        Pool(game, "{R}{1}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal(2, game.State.Object(it).Damage);
    }

    [Fact]
    public void Inventive_Wingsmith_takes_wing_in_a_turn_without_a_spell_from_the_hand()
    {
        var game = Open();
        var it = Play(game, "Inventive Wingsmith", "{2}{W}");
        Assert.Equal(0, Waits(game, Step.End));
        Next(game, P1);
        Assert.Equal(0, Waits(game, Step.End, P1));
        Next(game, P0);
        As(game, Buried(game, Named("Think Twice")), "with flashback", "{2}{U}");
        Cast(game, Trick(), P1);
        Assert.Equal(1, Waits(game, Step.End));
        Settle(game);
        Assert.Equal((1, true), (Counters(game, it, "flying"), Has(game, it, "Flying")));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(0, Waits(game, Step.End));
    }

    [Theory]
    [InlineData("trick")]
    [InlineData("counter")]
    public void Inventive_Wingsmith_asks_again_as_it_resolves(string meanwhile)
    {
        var game = Open();
        var it = Enter(game, "Inventive Wingsmith");
        Assert.Equal(1, Waits(game, Step.End));
        if (meanwhile == "trick") { Cast(game, Trick(), settle: false); ResolveTop(game); }
        else game.Emit(new CountersChanged(it, "flying", 1));
        Settle(game);
        Assert.Equal(meanwhile == "trick" ? 0 : 1, Counters(game, it, "flying"));
    }

    [Fact]
    public void Emergent_Haunting_becomes_a_Spirit_for_good_in_a_turn_without_a_spell_from_the_hand()
    {
        var game = Open();
        var it = Play(game, "Emergent Haunting", "{1}{U}");
        Assert.Equal(0, Waits(game, Step.End));
        Next(game, P1);
        Assert.Equal(0, Waits(game, Step.End, P1));
        Next(game, P0);
        Assert.Equal(1, Waits(game, Step.End));
        Settle(game);
        Assert.Equal(("3/3 Blue Creature Enchantment Spirit", true), (Looks(game, it), Has(game, it, "Flying")));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((0, "3/3"), (Waits(game, Step.End), PT(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Library)]
    public void Emergent_Haunting_surveils(bool away, Zone to)
    {
        var game = Open(wants: away ? "Top" : "none", yes: away, few: true);
        var it = Enter(game, "Emergent Haunting");
        var top = Top(game, Creature("Top"));
        Pay(game, it, "{2}{U}");
        Assert.Equal((1, to), (game.Log.OfType<Scryed>().Count(x => x.Surveil && x.Player == P0), In(game, top)));
    }

    [Theory]
    [InlineData("Elf", 0, 1, 2)]
    [InlineData("Elf", 1, 0, 3)]
    [InlineData("Bear", 0, 0, 3)]
    public void Creakwood_Safewright_sheds_a_counter_for_a_dead_Elf(string type, int whose, int waits, int left)
    {
        var game = Open();
        var it = Play(game, "Creakwood Safewright", "{1}{B}");
        Assert.Equal((3, "2/2"), (Counters(game, it, "-1/-1"), PT(game, it)));
        Mine(game, type: "Elf");
        Buried(game, Creature("Dead", type: type), new PlayerId(whose));
        Assert.Equal(0, Waits(game, Step.End, P1));
        Assert.Equal(waits, Waits(game, Step.End));
        Settle(game);
        Assert.Equal((left, $"{5 - left}/{5 - left}"), (Counters(game, it, "-1/-1"), PT(game, it)));
        Count(game, it, "-1/-1", -left);
        Assert.Equal(0, Waits(game, Step.End));
    }

    [Theory]
    [InlineData(5, true, true)]
    [InlineData(4, true, false)]
    [InlineData(5, false, false)]
    public void Deathbringer_Regent_destroys_all_others_when_cast_among_five(int others, bool cast, bool all)
    {
        var game = Open();
        for (var i = 0; i < others; i++) Put(game, Creature("Other" + i), new PlayerId(i % 2));
        var it = cast ? Play(game, "Deathbringer Regent", "{5}{B}{B}") : Enter(game, "Deathbringer Regent");
        Assert.Equal((Zone.Battlefield, true, all ? 1 : others + 1), (In(game, it), Has(game, it, "Flying"), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Starforged_Sword_with_its_gift_promised_leaps_to_a_creature(bool promised)
    {
        var game = Open("Wind Drake", no: promised ? null : "gift");
        var drake = Put(game, "Wind Drake");
        Foe(game);
        var it = Play(game, "Starforged Sword", "{4}");
        Assert.Equal((promised ? "1/1 Blue Creature Fish" : "", ""), (Made(game, P1), Made(game)));
        if (promised) Assert.True(Tokens(game, P1).Single().Tapped);
        Assert.Equal(promised ? drake : null, game.State.Object(it).AttachedTo);
        Assert.Equal((promised ? "5/5" : "2/2", !promised), (PT(game, drake), Has(game, drake, "Flying")));
        if (!promised) Pay(game, it, "{3}", "equip");
        Assert.Equal(("5/5", false), (PT(game, drake), Has(game, drake, "Flying")));
        Cast(game, "Jump");
        Assert.True(Has(game, drake, "Flying"));
    }

    // ---- Tribute -----------------------------------------------------------------------------------------------

    /// <summary>A creature with tribute is cast; the other player pays or doesn't.</summary>
    static (Game Game, ObjectId It) Tribute(string name, string cost, bool paid, string wants = "", bool yes = true, Action<Game> before = null, string gone = "")
    {
        var game = Open(wants, yes: yes, them: new Do("Least", yes: paid));
        before?.Invoke(game);
        var it = Play(game, name, cost, settle: false);
        ResolveTop(game);
        Assert.Contains("ribute", Assert.Single(Watched(game, P1).Questions));
        Assert.Equal(paid ? 0 : 1, game.State.Stack.Count);
        if (gone != "") game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return (game, it);
    }

    [Theory]
    [InlineData("Ornitharch", "{3}{W}{W}", "5/5", "3/3")]
    [InlineData("Pharagax Giant", "{4}{R}", "5/5", "3/3")]
    [InlineData("Nessian Demolok", "{3}{G}{G}", "6/6", "3/3")]
    [InlineData("Siren of the Fanged Coast", "{3}{U}{U}", "4/4", "1/1")]
    [InlineData("Snake of the Golden Grove", "{4}{G}", "7/7", "4/4")]
    [InlineData("Flame-Wreathed Phoenix", "{2}{R}{R}", "5/5", "3/3")]
    [InlineData("Nessian Wilds Ravager", "{4}{G}{G}", "12/12", "6/6")]
    [InlineData("Oracle of Bones", "{2}{R}{R}", "5/3", "3/1")]
    [InlineData("Thunder Brute", "{4}{R}{R}", "8/8", "5/5")]
    [InlineData("Shrike Harpy", "{3}{B}{B}", "4/4", "2/2")]
    public void Tribute_paid_is_counters_and_nothing_else(string name, string cost, string paid, string not)
    {
        static void Around(Game game)
        {
            Foe(game, "Least");
            Put(game, Relic, P1);
            Held(game, Trick());
        }
        foreach (var pays in new[] { true, false })
        {
            var (game, it) = Tribute(name, cost, pays, yes: false, before: Around);
            Assert.Equal(pays ? paid : not, PT(game, it));
            if (pays)
                Assert.Equal(("20:20", "1:0", 2, "", false), (Lives(game), Hands(game), game.State.Battlefield.Count(x => x.Controller == P1), Made(game), name != "Oracle of Bones" && Has(game, it, "Haste")));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("gone")]
    public void Ornitharch_without_tribute_brings_two_Birds(string gone)
    {
        var (game, it) = Tribute("Ornitharch", "{3}{W}{W}", false, gone: gone);
        Assert.Equal("1/1 White Creature Bird Flying|1/1 White Creature Bird Flying", Made(game));
        if (gone == "") Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("gone")]
    public void Pharagax_Giant_without_tribute_deals_five(string gone) => Assert.Equal("20:15", Lives(Tribute("Pharagax Giant", "{4}{R}", false, gone: gone).Game));

    [Theory]
    [InlineData("")]
    [InlineData("gone")]
    public void Nessian_Demolok_without_tribute_destroys_a_noncreature_permanent(string gone)
    {
        var game = Tribute("Nessian Demolok", "{3}{G}{G}", false, "Relic", gone: gone, before: x =>
        {
            Put(x, Relic, P1);
            Tap(x, Put(x, "Forest"));
            Foe(x);
        }).Game;
        Assert.Equal(("1-1 Forest|Relic", 0, 1, 1), (Offer(game), On(game, "Relic", P1), On(game, "Forest"), On(game, "Foe", P1)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("gone")]
    public void Siren_of_the_Fanged_Coast_without_tribute_takes_a_creature_for_good(string gone)
    {
        var (game, it) = Tribute("Siren of the Fanged Coast", "{3}{U}{U}", false, "Foe", gone: gone, before: x =>
        {
            Foe(x);
            Put(x, Relic, P1);
        });
        Assert.Equal(("1-1 Foe|Siren of the Fanged Coast", 1), (Offer(game), On(game, "Foe")));
        if (gone == "")
        {
            Assert.True(Has(game, it, "Flying"));
            Dies(game, it);
        }
        Next(game, P1);
        Assert.Equal(1, On(game, "Foe"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("gone")]
    public void Snake_of_the_Golden_Grove_without_tribute_gains_four(string gone) => Assert.Equal("24:20", Lives(Tribute("Snake of the Golden Grove", "{4}{G}", false, gone: gone).Game));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Flame_Wreathed_Phoenix_without_tribute_is_hasty_and_returns_to_its_owner(bool paid)
    {
        var (game, it) = Tribute("Flame-Wreathed Phoenix", "{2}{R}{R}", paid);
        Assert.Equal((true, !paid), (Has(game, it, "Flying"), Has(game, it, "Haste")));
        Next(game, P1);
        Assert.Equal(!paid, Has(game, it, "Haste"));
        game.Emit(new ControlChanged(it, P1));
        Dies(game, it);
        Assert.Equal((paid ? Zone.Graveyard : Zone.Hand, paid ? "0:0" : "1:0"), (In(game, it), Hands(game)));
    }

    [Theory]
    [InlineData(true, "", 4, "Battlefield,Battlefield")]
    [InlineData(true, "", 7, "Graveyard,Battlefield")]
    [InlineData(false, "", 4, "Battlefield,Battlefield")]
    [InlineData(true, "gone", 4, "Graveyard,Battlefield")]
    public void Nessian_Wilds_Ravager_without_tribute_may_fight(bool yes, string gone, int power, string zones)
    {
        ObjectId foe = default;
        var (game, it) = Tribute("Nessian Wilds Ravager", "{4}{G}{G}", false, "Foe", yes, gone: gone, before: x =>
        {
            foe = Foe(x, power: power, toughness: 7);
            Mine(x);
        });
        Assert.Equal((zones, yes && gone == "" ? 6 : 0), (Zones(game, it, foe), game.State.Object(foe).Damage));
        Assert.Equal("1-1 Foe|Mine", Offer(game));
        if (zones.StartsWith("Battlefield")) Assert.Equal(yes ? power : 0, game.State.Object(it).Damage);
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "")]
    [InlineData(true, "gone")]
    public void Oracle_of_Bones_without_tribute_casts_a_spell_for_nothing(bool yes, string gone)
    {
        var (game, it) = Tribute("Oracle of Bones", "{2}{R}{R}", false, "Divination", yes, gone: gone, before: x =>
        {
            Held(x, Named("Divination"));
            Held(x, Bear);
        });
        Assert.Equal((yes ? Zone.Graveyard : Zone.Hand, yes ? 3 : 2), (In(game, game.Find("Divination").Id), Hand(game)));
        if (gone == "") Assert.True(Has(game, it, "Haste"));
    }

    [Fact]
    public void Thunder_Brute_without_tribute_hurries_for_a_turn()
    {
        var (game, it) = Tribute("Thunder Brute", "{4}{R}{R}", false);
        Assert.True(Has(game, it, "Trample") && Has(game, it, "Haste"));
        Next(game, P1);
        Assert.Equal((true, false), (Has(game, it, "Trample"), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("gone")]
    public void Shrike_Harpy_without_tribute_makes_an_opponent_sacrifice_a_creature_of_their_choice(string gone)
    {
        var (game, it) = Tribute("Shrike Harpy", "{3}{B}{B}", false, "Best", gone: gone, before: x =>
        {
            Foe(x, "Best", 9, 9);
            Foe(x, "Least", 1, 1);
            Mine(x);
        });
        Assert.Equal((1, 0, 1), (On(game, "Best", P1), On(game, "Least", P1), On(game, "Mine")));
        if (gone == "") Assert.True(Has(game, it, "Flying"));
    }

    // ---- Who has more, who has enough --------------------------------------------------------------------------

    static ObjectId Token(Game game, string type, PlayerId? of = null, Color? color = null, int power = 1, int toughness = 1, string kind = "Creature")
    {
        var before = Tokens(game, of).Select(x => x.Id).ToHashSet();
        game.CreateToken(new TokenSpec(Name: type, Types: [kind], Subtypes: [type], Colors: color is { } c ? [c.ToString()] : [], Power: new Fixed(power), Toughness: new Fixed(toughness)), of ?? P0);
        Settle(game);
        return Tokens(game, of).Single(x => !before.Contains(x.Id)).Id;
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static bool Tapped(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Tapped;

    static int Scried(Game game) => game.Log.OfType<Scryed>().Where(x => !x.Surveil && x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count);

    /// <summary>What the lands and other sources of player 0 can cast with an empty pool.</summary>
    static bool PaidFor(Game game, CardDefinition card) => Castable(game, Held(game, card), "");

    [Theory]
    [InlineData("{5}{B}", true, "", 1, 22)]
    [InlineData("{5}{B}", false, "", 0, 20)]
    [InlineData("{5}", true, "", 0, 20)]
    [InlineData("{5}{B}", true, "it", 1, 22)]
    [InlineData("{5}{B}", true, "target", 0, 20)]
    public void Vitu_Ghazi_Inspector_with_evidence_strengthens_and_gains(string evidence, bool yes, string gone, int counters, int life)
    {
        var game = Open("Mine", yes: yes);
        var (mine, dead) = (Mine(game), Buried(game, Creature("Evidence", cost: evidence)));
        var it = Play(game, "Vitu-Ghazi Inspector", "{1}{G}", settle: false);
        Assert.Equal(counters == 1 || gone != "" ? Zone.Exile : Zone.Graveyard, In(game, dead));
        ResolveTop(game);
        Assert.Equal(counters == 1 || gone != "" ? 1 : 0, game.State.Stack.Count);
        if (gone != "") game.MoveToZone(gone == "it" ? it : mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal((counters, life), (Counters(game, mine), Life(game)));
        if (gone != "it") Assert.Equal(("1/3", true), (PT(game, it), Has(game, it, "Reach")));
    }

    [Theory]
    [InlineData(0, 1, 1, 1)]
    [InlineData(1, 2, 1, 1)]
    [InlineData(1, 1, 0, 0)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(2, 1, 1, 0)]
    public void Thoughtbound_Primoc_goes_to_the_player_with_the_most_Wizards(int mine, int theirs, int waits, int whose)
    {
        var game = Open();
        var it = Play(game, "Thoughtbound Primoc", "{2}{R}");
        Assert.Equal(("2/3", true), (PT(game, it), Has(game, it, "Flying")));
        for (var i = 0; i < mine; i++) Mine(game, type: "Wizard");
        for (var i = 0; i < theirs; i++) Foe(game, type: "Wizard");
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        Settle(game);
        Assert.Equal(whose, Whose(game, it).Value);
    }

    [Fact]
    public void Thoughtbound_Primoc_flies_back_in_its_new_players_upkeep_and_asks_twice()
    {
        var game = Open();
        var it = Enter(game, "Thoughtbound Primoc");
        var foe = Foe(game, type: "Wizard");
        Begin(game, Step.Upkeep);
        Assert.Equal(P1, Whose(game, it));
        Mine(game, type: "Wizard");
        Mine(game, type: "Wizard");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(P0, Whose(game, it));
        for (var i = 0; i < 3; i++) Foe(game, "More" + i, type: "Wizard");
        Assert.Equal(1, NextWaits(game, P0, Step.Upkeep));
        game.MoveToZone(foe, Zone.Graveyard);
        game.MoveToZone(game.Find("More0").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal(P0, Whose(game, it));
    }

    [Theory]
    [InlineData("Greener Pastures", "{2}{G}", 2, 1, "1/1 Green Creature Saproling", "", "20:20")]
    [InlineData("Greener Pastures", "{2}{G}", 1, 2, "", "1/1 Green Creature Saproling", "20:20")]
    [InlineData("Greener Pastures", "{2}{G}", 2, 2, "", "", "20:20")]
    [InlineData("Rivalry", "{2}{R}", 2, 1, "", "", "18:20")]
    [InlineData("Rivalry", "{2}{R}", 1, 2, "", "", "20:18")]
    [InlineData("Rivalry", "{2}{R}", 2, 2, "", "", "20:20")]
    public void Each_upkeep_asks_for_its_players_lands(string name, string cost, int mine, int theirs, string made, string madeThere, string lives)
    {
        var game = Open();
        Play(game, name, cost);
        var (own, other) = (Lands(game, mine), Lands(game, theirs, "Plains", P1));
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((made, madeThere, lives), (Made(game), Made(game, P1), Lives(game)));
        foreach (var (lands, of) in new[] { (own, P0), (other, P1) })
        {
            if (Waits(game, Step.Upkeep, of) == 0) continue;
            game.MoveToZone(lands[0], Zone.Graveyard);
            Settle(game);
        }
        Assert.Equal((made, madeThere, lives), (Made(game), Made(game, P1), Lives(game)));
    }

    [Theory]
    [InlineData(21, 2, 25, 1)]
    [InlineData(20, 2, 20, 1)]
    [InlineData(21, 1, 25, 0)]
    [InlineData(20, 1, 20, 0)]
    public void Linvala_makes_up_for_life_and_creatures(int theirLife, int foes, int life, int angels)
    {
        var game = Open();
        LivesAre(game, theirLife, P1);
        for (var i = 0; i < foes; i++) Foe(game, "Foe" + i);
        var it = Play(game, "Linvala, the Preserver", "{4}{W}{W}");
        Assert.Equal((angels == 1 ? "3/3 White Creature Angel Flying" : "", "5/5", true), (Made(game), PT(game, it), Has(game, it, "Flying")));
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Linvala_asks_again_as_each_resolves()
    {
        var game = Open();
        LivesAre(game, 25, P1);
        ObjectId[] foes = [Foe(game, "One"), Foe(game, "Two")];
        Play(game, "Linvala, the Preserver", "{4}{W}{W}", settle: false);
        ResolveTop(game);
        Assert.Equal(2, game.State.Stack.Count);
        LivesAre(game, 20, P1);
        game.MoveToZone(foes[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal((20, ""), (Life(game), Made(game)));
    }

    [Theory]
    [InlineData("Sunstar Expansionist", "{1}{W}", "Colorless Artifact Lander")]
    [InlineData("Dora Milaje Elite", "{1}{W}", "Colorless Artifact Vibranium Indestructible")]
    public void A_token_makes_up_for_fewer_lands(string name, string cost, string made)
    {
        foreach (var (theirs, late, token) in new[] { (2, false, true), (1, false, false), (2, true, false) })
        {
            var game = Open();
            Tap(game, Lands(game, 1));
            Lands(game, theirs, "Plains", P1);
            var it = Play(game, name, cost, settle: false);
            ResolveTop(game);
            Assert.Equal(theirs - 1, game.State.Stack.Count);
            if (late) Lands(game, 1);
            Settle(game);
            Assert.Equal(token ? made : "", Made(game));
            if (token) Assert.Equal(name.StartsWith("Dora"), Tokens(game).Single().Tapped);
        }
    }

    [Fact]
    public void Sunstar_Expansionist_grows_with_a_land_and_its_Lander_fetches_one()
    {
        var game = Open("Forest");
        Lands(game, 1, "Plains", P1);
        var it = Play(game, "Sunstar Expansionist", "{1}{W}");
        Pay(game, Tokens(game).Single().Id, "{2}{T}");
        Assert.Equal((1, true, 0, "3/3"), (On(game, "Forest"), Tapped(game, "Forest"), Tokens(game).Count, PT(game, it)));
        Lands(game, 1, "Plains", P1);
        Settle(game);
        Assert.Equal("3/3", PT(game, it));
        Next(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Fact]
    public void Dora_Milaje_Elite_has_mana_for_artifacts_and_saves_legends()
    {
        var game = Open();
        Lands(game, 1, "Plains", P1);
        var it = Play(game, "Dora Milaje Elite", "{1}{W}");
        Assert.True(Has(game, it, "First strike") || Has(game, it, "FirstStrike"));
        Assert.Equal("C", TapsFor(game, Tokens(game).Single().Id));
        Assert.Equal((true, false), (PaidFor(game, Relic), PaidFor(game, Trick())));
        static CardDefinition Legend(string name) => Creature(name) with { Supertypes = ["Legendary"] };
        ObjectId[] all = [Put(game, Legend("Queen"), P0), Mine(game), Put(game, Legend("Theirs"), P1), Put(game, Relic with { Name = "Throne", Supertypes = ["Legendary"] }, P0)];
        Pay(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal("True,False,False,True", string.Join(",", all.Select(x => Has(game, x, "Indestructible"))));
        Next(game, P1);
        Assert.False(Has(game, all[0], "Indestructible"));
    }

    [Theory]
    [InlineData(2, false, true, "Sacred Foundry", true)]
    [InlineData(2, false, true, "Forest", false)]
    [InlineData(2, false, false, "Sacred Foundry", false)]
    [InlineData(2, true, true, "Sacred Foundry", false)]
    [InlineData(1, false, true, "Sacred Foundry", false)]
    public void Knight_of_the_White_Orchid_may_fetch_a_Plains(int theirs, bool late, bool yes, string card, bool found)
    {
        var game = Open(card, yes: yes, few: true);
        Lands(game, 1);
        Lands(game, theirs, "Island", P1);
        foreach (var x in game.P0().Library.Take(39)) game.MoveToZone(x, Zone.Exile);
        var land = Put(game, card, P0, Zone.Library);
        var it = Casts(game, "Knight of the White Orchid", "{W}{W}", settle: false);
        ResolveTop(game);
        Assert.Equal(theirs - 1, game.State.Stack.Count);
        if (late) Lands(game, 1);
        Settle(game);
        Assert.Equal(found ? Zone.Battlefield : Zone.Library, In(game, land));
        if (found) Assert.False(Tapped(game, land));
        Assert.Equal("2/2", PT(game, it));
        Assert.Contains("First", string.Join(" ", Now(game, it).Keywords));
    }

    [Theory]
    [InlineData(2, false, true, 3)]
    [InlineData(2, false, false, 0)]
    [InlineData(2, true, true, 0)]
    [InlineData(1, false, true, 0)]
    public void Land_Tax_takes_up_to_three_basic_lands(int theirs, bool late, bool yes, int taken)
    {
        var game = Open("Forest|Sacred Foundry", yes: yes);
        Play(game, "Land Tax", "{W}");
        Lands(game, 1);
        Lands(game, theirs, "Island", P1);
        Put(game, "Sacred Foundry", P0, Zone.Library);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(theirs - 1, Waits(game, Step.Upkeep));
        if (late) Lands(game, 1);
        Settle(game);
        Assert.Equal((taken, 41 - taken), (Hand(game), Library(game)));
        Assert.All(game.P0().Hand, x => Assert.Equal("Forest", game.State.Object(x).Card.Name));
        if (taken > 0) Assert.Equal(3, game.Log.OfType<Revealed>().Where(x => x.To is null).SelectMany(x => x.Objects).Distinct().Count());
    }

    [Theory]
    [InlineData(2, false, Zone.Battlefield)]
    [InlineData(2, true, Zone.Library)]
    [InlineData(1, false, Zone.Library)]
    public void Sand_Scout_fetches_a_Desert(int theirs, bool late, Zone to)
    {
        var game = Open();
        Tap(game, Lands(game, 1));
        Lands(game, theirs, "Island", P1);
        var desert = Put(game, "Desert", P0, Zone.Library);
        Casts(game, "Sand Scout", "{1}{W}", settle: false);
        ResolveTop(game);
        Assert.Equal(theirs - 1, game.State.Stack.Count);
        if (late) Lands(game, 1);
        Settle(game);
        Assert.Equal((to, to == Zone.Battlefield), (In(game, desert), Tapped(game, desert)));
    }

    [Fact]
    public void Sand_Scout_raises_a_warrior_once_a_turn_for_lands_in_your_graveyard()
    {
        var game = Open();
        Enter(game, "Sand Scout");
        Buried(game, Bear);
        Buried(game, Cards.Basic("Forest"), P1);
        Settle(game);
        Assert.Equal("", Made(game));
        game.Discard(P0, Held(game, Cards.Basic("Forest")));
        Settle(game);
        Assert.Equal("1/1 Green Red White Creature Sand Warrior".Split(' ').Order(), Made(game).Split(' ').Order());
        Dies(game, Put(game, "Forest"));
        Assert.Single(Tokens(game));
        Next(game, P1);
        foreach (var x in game.P0().Library.Take(2)) game.MoveToZone(x, Zone.Graveyard);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(2, false, true)]
    [InlineData(2, true, false)]
    [InlineData(1, false, false)]
    public void Aerial_Surveyor_finds_a_Plains_where_the_defender_has_more_lands(int theirs, bool late, bool found)
    {
        var game = Open();
        Tap(game, Lands(game, 1));
        Lands(game, theirs, "Island", P1);
        var plains = Put(game, "Plains", P0, Zone.Library);
        var crew = Mine(game);
        var it = Play(game, "Aerial Surveyor", "{2}{W}");
        Assert.False(Now(game, it).IsCreature);
        Pay(game, it);
        Assert.Equal(("3/4 White Artifact Creature Vehicle", true, true), (Looks(game, it), Has(game, it, "Flying"), Tapped(game, crew)));
        Assert.Equal(theirs - 1, AttackWaits(game, it));
        if (late) Lands(game, 1);
        Settle(game);
        Assert.Equal((found ? Zone.Battlefield : Zone.Library, found), (In(game, plains), Tapped(game, plains)));
    }

    [Fact]
    public void Archaeomancers_Map_finds_two_Plains()
    {
        var game = Open("Plains");
        for (var i = 0; i < 3; i++) Put(game, "Plains", P0, Zone.Library);
        Play(game, "Archaeomancer's Map", "{2}{W}");
        Assert.Equal((2, 2), (Hand(game), game.P0().Hand.Count(x => game.State.Object(x).Card.Name == "Plains")));
    }

    [Theory]
    [InlineData(1, 1, false, true, 1, true)]
    [InlineData(1, 1, false, false, 1, false)]
    [InlineData(1, 1, true, true, 1, false)]
    [InlineData(2, 1, false, true, 0, false)]
    public void Archaeomancers_Map_answers_their_land_where_they_have_more(int mine, int theirs, bool late, bool yes, int waits, bool down)
    {
        var game = Open(yes: yes);
        Enter(game, "Archaeomancer's Map");
        while (Hand(game) > 0) game.MoveToZone(game.P0().Hand[0], Zone.Exile);
        Held(game, Bear);
        var land = Held(game, Cards.Basic("Forest"));
        Lands(game, mine, "Swamp");
        Lands(game, theirs, "Island", P1);
        Settle(game);
        Put(game, "Island", P1);
        Assert.Equal(waits, Waiting(game));
        if (late) Lands(game, 1, "Swamp");
        Settle(game);
        Assert.Equal((down ? Zone.Battlefield : Zone.Hand, false), (In(game, land), Tapped(game, land)));
        Lands(game, 1, "Swamp");
        Assert.Equal(0, Waiting(game));
    }

    [Fact]
    public void Liberator_has_flash_and_gives_it_to_colorless_and_artifact_spells()
    {
        var game = Open();
        var it = Held(game, Named("Liberator, Urza's Battlethopter"));
        ObjectId[] held = [Held(game, Creature("Colorless", cost: "{2}")), Held(game, Thing("Green Relic", "{G}", "Artifact")), Held(game, Creature("Green")), Held(game, Thing("Rite", "{R}", "Sorcery"))];
        string Castables() => string.Join(",", held.Select(x => CanCast(game, x)));
        Next(game, P1);
        Assert.Equal("False,False,False,False", Castables());
        As(game, it, null, "{3}");
        Assert.Equal(("1/2", true, "True,True,False,False"), (PT(game, it), Has(game, it, "Flying"), Castables()));
    }

    [Theory]
    [InlineData("{1}", false, 0)]
    [InlineData("{2}", false, 1)]
    [InlineData("{2}", true, 1)]
    [InlineData("{3}", true, 2)]
    public void Liberator_grows_for_a_spell_that_took_more_mana_than_its_power(string cost, bool grownMeanwhile, int counters)
    {
        var game = Open();
        var it = Enter(game, "Liberator, Urza's Battlethopter");
        As(game, Held(game, Trick(cost), P1), null, cost, by: P1);
        Assert.Equal(0, Counters(game, it));
        As(game, Held(game, Trick(cost)), null, cost, settle: false);
        if (grownMeanwhile) game.Emit(new CountersChanged(it, "+1/+1", 1));
        Settle(game);
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Liberator_counts_the_mana_spent_and_not_the_mana_value()
    {
        var game = Open();
        var it = Enter(game, "Liberator, Urza's Battlethopter");
        As(game, Buried(game, Named("Think Twice")), "with flashback", "{2}{U}");
        Assert.Equal(1, Counters(game, it));
        Cast(game, Thing("Gift", "{0}", "Instant"));
        Assert.Equal(1, Counters(game, it));
    }

    [Theory]
    [InlineData(5, 0, 2)]
    [InlineData(3, 0, 0)]
    [InlineData(3, 1, 1)]
    public void Drizzt_grows_by_the_power_he_lacks(int power, int counters, int grown)
    {
        var game = Open();
        var it = Play(game, "Drizzt Do'Urden", "{3}{G}{W}");
        Assert.Equal(("4/1 Green Creature Cat Trample", "Guenhwyvar", true), (Made(game), Tokens(game).Single().Card.Name, Tokens(game).Single().Card.Supertypes.Contains("Legendary")));
        Assert.Contains("Double", string.Join(" ", Now(game, it).Keywords));
        var foe = Foe(game, power: power);
        if (counters > 0) Count(game, foe, "+1/+1", counters);
        Dies(game, foe);
        Assert.Equal(grown, Counters(game, it));
    }

    [Fact]
    public void Drizzt_asks_his_power_again_as_each_resolves()
    {
        var game = Open();
        var it = Enter(game, "Drizzt Do'Urden");
        ObjectId[] foes = [Foe(game, "One", 5), Foe(game, "Two", 5)];
        foreach (var x in foes) game.MoveToZone(x, Zone.Graveyard);
        Assert.Equal(2, Waiting(game));
        Settle(game);
        Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData(20, 20, 0, false)]
    [InlineData(21, 20, 1, true)]
    [InlineData(21, 21, 1, false)]
    public void Glorious_Enforcer_strikes_twice_while_ahead(int life, int theirsThen, int waits, bool twice)
    {
        foreach (var whose in new[] { P0, P1 })
        {
            var game = Open();
            var it = Play(game, "Glorious Enforcer", "{5}{W}{W}");
            Assert.Equal(("5/5", true, true, false), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Lifelink"), Twice()));
            LivesAre(game, life);
            Assert.Equal(waits, Waits(game, Step.BeginCombat, whose));
            LivesAre(game, theirsThen, P1);
            Settle(game);
            LivesAre(game, 40, P1);
            Assert.Equal(twice, Twice());
            Next(game, P1);
            Assert.False(Twice());

            bool Twice() => Now(game, it).Keywords.Any(x => x.StartsWith("Double"));
        }
    }

    [Theory]
    [InlineData(3, 0, false)]
    [InlineData(4, 0, true)]
    [InlineData(4, -1, false)]
    public void Arachnus_Web_holds_a_creature_until_it_is_strong(int power, int then, bool destroyed)
    {
        foreach (var whose in new[] { P0, P1 })
        {
            var game = Open("Prodigal Sorcerer");
            var foe = Put(game, "Prodigal Sorcerer", P1);
            Count(game, foe, "+1/+1", 2);
            Assert.True(Offered(game, foe, by: P1));
            var it = Play(game, "Arachnus Web", "{2}{G}");
            Assert.False(Offered(game, foe, by: P1));
            var attacker = Mine(game);
            Assert.Equal("", Swinging(game, attacker, foe));
            if (power == 4) Count(game, foe, "+1/+1", 1);
            Assert.Equal(power / 4, NextWaits(game, whose, Step.End));
            if (then < 0) game.Emit(new CountersChanged(foe, "+1/+1", then));
            Settle(game);
            Assert.Equal(destroyed ? Zone.Graveyard : Zone.Battlefield, In(game, it));
            Assert.Equal(destroyed, Offered(game, foe, by: P1));
            Next(game, P1);
            Combat(game, Step.BeginCombat, [foe]);
            Combat(game, Step.DeclareAttackers, [foe]);
            Assert.Equal(destroyed, game.State.Object(foe).Attacking);
        }
    }

    /// <summary>An attack on the other player: who of these blocks it.</summary>
    static string Swinging(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        Swing(game, attacker);
        var blocks = Blocks(game, [attacker], [.. blockers.Select(x => (x, attacker))]);
        game.Emit(new CombatEnded());
        return blocks;
    }

    [Theory]
    [InlineData(3, 0, false)]
    [InlineData(4, 0, true)]
    [InlineData(4, -1, false)]
    public void Domestication_lasts_until_the_creature_is_strong(int power, int then, bool lost)
    {
        var game = Open("Foe");
        var foe = Foe(game, power: power, toughness: 5);
        var it = Play(game, "Domestication", "{2}{U}{U}");
        Assert.Equal(P0, Whose(game, foe));
        Assert.Equal(0, Waits(game, Step.End, P1));
        Assert.Equal(power / 4, Waits(game, Step.End));
        if (then < 0) game.Emit(new CountersChanged(foe, "-1/-1", -then));
        Settle(game);
        Assert.Equal((lost ? Zone.Graveyard : Zone.Battlefield, lost ? P1 : P0), (In(game, it), Whose(game, foe)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void Deathknell_Berserker_dying_strong_leaves_a_Zombie(int counters, int made)
    {
        var game = Open();
        var it = Play(game, "Deathknell Berserker", "{1}{B}");
        if (counters > 0) Count(game, it, "+1/+1", counters);
        Dies(game, it);
        Assert.Equal(made == 0 ? "" : "2/2 Black Creature Berserker Zombie", Made(game));
    }

    [Theory]
    [InlineData("Cleric", "mine", true)]
    [InlineData("Rogue", "mine", true)]
    [InlineData("Warrior", "mine", true)]
    [InlineData("Wizard", "mine", true)]
    [InlineData("Wizard", "gone", true)]
    [InlineData("Bear", "mine", false)]
    [InlineData("Wizard", "theirs", false)]
    [InlineData("Wizard", "last turn", false)]
    [InlineData("", "", false)]
    public void Nimble_Trapfinder_slips_by_after_another_of_a_party_entered(string type, string how, bool slips)
    {
        var game = Open();
        if (how == "last turn") { Mine(game, type: type); Next(game, P1); Next(game, P0); }
        var foe = Foe(game);
        if (how == "theirs") Foe(game, "Second", type: type);
        var it = Play(game, "Nimble Trapfinder", "{1}{U}");
        if (how is "mine" or "gone") Mine(game, type: type);
        if (how == "gone") Dies(game, game.Find("Mine").Id);
        Assert.Equal(slips ? "" : "Foe", Swinging(game, it, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nimble_Trapfinder_with_a_full_party_has_your_creatures_draw(bool full)
    {
        var game = Open();
        var it = Enter(game, "Nimble Trapfinder");
        ObjectId[] party = [it, Mine(game, "Cleric", type: "Cleric"), Mine(game, "Warrior", type: "Warrior"), Mine(game, "Fourth", type: full ? "Wizard" : "Rogue")];
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(full ? 1 : 0, Waits(game, Step.BeginCombat));
        Settle(game);
        if (full) Dies(game, party[2]);
        var late = Mine(game, "Late");
        Hit(game, late, P1, 1);
        Assert.Equal(0, Hand(game));
        Hit(game, party[1], P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Hit(game, party[1], P1, 1);
        Hit(game, it, P1, 1);
        Assert.Equal(full ? 2 : 0, Hand(game));
        Next(game, P1);
        Hit(game, it, P1, 1);
        Assert.Equal(full ? 2 : 0, Hand(game));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Warrior", 1)]
    [InlineData("Cleric Wizard|Cleric", 3)]
    [InlineData("Cleric|Rogue|Wizard|Wizard", 4)]
    public void Squad_Commander_brings_a_Kor_for_each_of_the_party(string others, int made)
    {
        var game = Open();
        foreach (var x in others.Split('|', StringSplitOptions.RemoveEmptyEntries)) Put(game, Creature(x) with { Subtypes = [.. x.Split(' ')] }, P0);
        Foe(game, type: "Rogue");
        Play(game, "Squad Commander", "{3}{W}");
        Assert.Equal(string.Join("|", Enumerable.Repeat("1/1 White Creature Kor Warrior", made)), Made(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Squad_Commander_leads_a_full_party(bool full)
    {
        var game = Open();
        ObjectId[] party = [Mine(game, "Cleric", type: "Cleric"), Mine(game, "Rogue", type: "Rogue"), Mine(game, "Third", type: full ? "Wizard" : "Rogue")];
        var (it, foe) = (Put(game, "Squad Commander"), Foe(game));
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("3/3", PT(game, it));
        Assert.Equal(full ? 1 : 0, Waits(game, Step.BeginCombat));
        Settle(game);
        var late = Mine(game, "Late");
        game.MoveToZone(party[2], Zone.Exile);
        Settle(game);
        Assert.Equal((full ? "4/3" : "3/3", full ? "3/2" : "2/2", "2/2", "2/2"), (PT(game, it), PT(game, party[0]), PT(game, late), PT(game, foe)));
        Assert.Equal((full, full, false, false), (Has(game, it, "Indestructible"), Has(game, party[0], "Indestructible"), Has(game, late, "Indestructible"), Has(game, foe, "Indestructible")));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData("Tropical Island|Plains|Swamp", "Forest|Forest|Forest|Forest|Plains|Island", "17:20")]
    [InlineData("Plains|Swamp|Mountain|Wastes", "Forest|Island|Swamp|Mountain", "20:17")]
    public void Mask_of_Intolerance_hurts_a_player_with_four_basic_land_types(string mine, string theirs, string lives)
    {
        var game = Open();
        Play(game, "Mask of Intolerance", "{2}");
        foreach (var x in mine.Split('|')) Put(game, x);
        foreach (var x in theirs.Split('|')) Put(game, x, P1);
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(30, 30, "4/4", true)]
    [InlineData(29, 30, "2/2", false)]
    [InlineData(30, 29, "2/2", false)]
    public void Doctor_Strange_strengthens_his_side_with_ten_more_life(int before, int then, string size, bool vigilant)
    {
        foreach (var whose in new[] { P0, P1 })
        {
            var game = Open();
            var it = Play(game, "Doctor Strange, Surgeon", "{4}{W}");
            var (mine, foe) = (Mine(game), Foe(game));
            LivesAre(game, before);
            Assert.Equal(before / 30, Waits(game, Step.BeginCombat, whose));
            LivesAre(game, then);
            Settle(game);
            var late = Mine(game, "Late");
            Assert.Equal((size, vigilant, "2/2", "2/2"), (PT(game, mine), Has(game, mine, "Vigilance"), PT(game, late), PT(game, foe)));
            Next(game, P1);
            Assert.Equal(("2/2", "2/5", false), (PT(game, mine), PT(game, it), Has(game, mine, "Vigilance")));
        }
    }

    [Fact]
    public void Doctor_Strange_doubles_the_life_you_gain()
    {
        var game = Open("P1");
        var it = Enter(game, "Doctor Strange, Surgeon");
        Hit(game, it, P1, 2);
        Assert.Equal("24:18", Lives(game));
        game.ChangeLife(P1, 3, "gain");
        Assert.Equal("24:21", Lives(game));
    }

    [Theory]
    [InlineData(40, 40, 1, true)]
    [InlineData(39, 40, 0, false)]
    [InlineData(40, 39, 1, false)]
    public void Felidar_Sovereign_wins_with_forty_life(int before, int then, int waits, bool wins)
    {
        var game = Open();
        var it = Play(game, "Felidar Sovereign", "{4}{W}{W}");
        Assert.Equal(("4/6", true, true), (PT(game, it), Has(game, it, "Vigilance"), Has(game, it, "Lifelink")));
        LivesAre(game, before);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        LivesAre(game, then);
        Settle(game);
        Assert.Equal((wins, wins ? P0 : null), (game.State.Over, game.State.Winner));
    }

    [Theory]
    [InlineData("Elf Warrior", "Elf Wizard", "", 1, 1)]
    [InlineData("Elf", "Bear", "", 0, 0)]
    [InlineData("Elf Warrior", "Elf Wizard", "gone", 1, 0)]
    public void Littjara_Kinseekers_grow_among_three_of_a_type(string one, string two, string gone, int waits, int counters)
    {
        var game = Open();
        ObjectId[] others = [.. new[] { one, two }.Select(x => Put(game, Creature(x) with { Subtypes = [.. x.Split(' ')] }, P0))];
        Foe(game, type: "Bear");
        Foe(game, type: "Elf");
        var it = Play(game, "Littjara Kinseekers", "{3}{U}", settle: false);
        ResolveTop(game);
        Assert.Equal(waits, game.State.Stack.Count);
        if (gone != "") game.MoveToZone(others[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal((counters, $"{2 + counters}/{4 + counters}", counters), (Counters(game, it), PT(game, it), Scried(game)));
        Assert.True(Has(game, it, "Changeling"));
    }

    [Theory]
    [InlineData(7, 0, 1, 1)]
    [InlineData(6, 0, 0, 0)]
    [InlineData(7, -1, 1, 0)]
    public void Owlbear_Shepherd_draws_for_a_total_power_of_eight(int power, int then, int waits, int drawn)
    {
        var game = Open();
        Assert.Equal("1/4", PT(game, Play(game, "Owlbear Shepherd", "{2}{G}")));
        var mine = Mine(game, power: power, toughness: 7);
        Foe(game, power: 9);
        Assert.Equal(0, Waits(game, Step.End, P1));
        Assert.Equal(waits, Waits(game, Step.End));
        if (then < 0) game.Emit(new CountersChanged(mine, "-1/-1", 1));
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(2, 0, 1, "")]
    [InlineData(3, 0, 0, "Foe")]
    [InlineData(2, 1, 1, "Foe")]
    [InlineData(2, -1, 1, "")]
    public void Writ_of_Passage_lets_a_weak_attacker_by(int power, int pump, int waits, string blocker)
    {
        var game = Open("Mine");
        var (mine, foe) = (Mine(game, power: power), Foe(game));
        Play(game, "Writ of Passage", "{U}");
        Assert.Equal(waits, AttackWaits(game, mine));
        if (pump > 0) game.Emit(new CountersChanged(mine, "+1/+1", 1));
        Settle(game);
        if (pump < 0) Count(game, mine, "+1/+1", 3);
        Assert.Equal(blocker, Blocks(game, [mine], (foe, mine)));
    }

    [Fact]
    public void Writ_of_Passage_forecasts_in_your_upkeep()
    {
        var game = Open("Strong|Mine");
        var (mine, strong, foe) = (Mine(game), Mine(game, "Strong", 3), Foe(game));
        var it = Held(game, Named("Writ of Passage"));
        Assert.False(Offered(game, it, "{1}{U}"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{1}{U}"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{1}{U}");
        Assert.Equal((Zone.Hand, "1-1 Foe|Mine", false), (In(game, it), Offer(game), Offered(game, it, "{1}{U}")));
        Assert.Equal("", Swinging(game, mine, foe));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Foe", Swinging(game, mine, foe));
    }

    [Theory]
    [InlineData("White", Color.White)]
    [InlineData("Blue", Color.Blue)]
    [InlineData("Black", Color.Black)]
    [InlineData("Red", Color.Red)]
    [InlineData("Green", Color.Green)]
    public void Cryptolith_Fragment_enters_tapped_and_makes_any_color_for_a_life_each(string says, Color color)
    {
        var game = Open(says: says);
        var it = Play(game, "Cryptolith Fragment // Aurora of Emrakul", "{3}");
        Assert.True(Tapped(game, it));
        Assert.Empty(Abilities(game, it));
        game.Emit(new Untapped(it));
        Pool(game, "");
        game.Take(Abilities(game, it).First(), P0);
        Assert.Empty(game.State.Stack);
        Assert.Equal(("19:19", true, 1, 1), (Lives(game), Tapped(game, it), game.P0().Pool.Total, game.P0().Pool.Of(color)));
    }

    [Theory]
    [InlineData(10, 10, 10, 1, true)]
    [InlineData(11, 10, 10, 0, false)]
    [InlineData(10, 11, 10, 0, false)]
    [InlineData(10, 10, 11, 1, false)]
    public void Cryptolith_Fragment_becomes_Aurora_of_Emrakul_where_all_are_low(int mine, int theirs, int then, int waits, bool turned)
    {
        var game = Open();
        var it = Enter(game, "Cryptolith Fragment // Aurora of Emrakul");
        LivesAre(game, mine);
        LivesAre(game, theirs, P1);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        LivesAre(game, then, P1);
        Settle(game);
        Assert.Equal(turned, Now(game, it).IsCreature);
        if (!turned) return;
        Assert.Equal(("1/4", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Deathtouch")));
        game.Emit(new Untapped(it));
        Swing(game, it);
        Assert.Equal("10:7", Lives(game));
    }

    [Theory]
    [InlineData(10, 10, 1, 11)]
    [InlineData(11, 11, 0, 11)]
    [InlineData(10, 12, 1, 12)]
    public void Convalescence_gains_while_low(int before, int then, int waits, int after)
    {
        var game = Open();
        Play(game, "Convalescence", "{1}{W}");
        LivesAre(game, before);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        LivesAre(game, then);
        Settle(game);
        Assert.Equal(after, Life(game));
    }

    [Theory]
    [InlineData(5, 5, false, 1, 1)]
    [InlineData(6, 6, false, 0, 0)]
    [InlineData(5, 6, false, 1, 0)]
    [InlineData(5, 5, true, 1, 1)]
    public void Second_Chance_is_another_turn_at_five_life(int before, int then, bool gone, int waits, int turns)
    {
        var game = Open();
        var it = Play(game, "Second Chance", "{2}{U}");
        LivesAre(game, before);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        LivesAre(game, then);
        if (gone) game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(Enumerable.Repeat(P0, turns), game.ExtraTurns);
        Assert.Equal(gone ? Zone.Hand : turns == 1 ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(5, 6, "3:6")]
    [InlineData(6, 5, "6:3")]
    public void Razor_Pendulum_cuts_whoever_is_low_in_their_own_end_step(int mine, int theirs, string lives)
    {
        var game = Open();
        Play(game, "Razor Pendulum", "{4}");
        LivesAre(game, mine);
        LivesAre(game, theirs, P1);
        Begin(game, Step.End);
        Begin(game, Step.End, P1);
        Assert.Equal(lives, Lives(game));
    }

    // ---- "… if you control no …" -------------------------------------------------------------------------------

    [Theory]
    [InlineData("none", 1, true)]
    [InlineData("mine", 0, false)]
    [InlineData("theirs", 1, true)]
    [InlineData("late", 1, false)]
    public void Ophiomancer_has_a_Snake_by_each_upkeep(string snake, int waits, bool made)
    {
        foreach (var whose in new[] { P0, P1 })
        {
            var game = Open();
            Play(game, "Ophiomancer", "{2}{B}");
            if (snake == "mine") Mine(game, type: "Snake");
            if (snake == "theirs") Foe(game, type: "Snake");
            Assert.Equal(waits, Waits(game, Step.Upkeep, whose));
            if (snake == "late") Mine(game, type: "Snake");
            Settle(game);
            Assert.Equal(made ? "1/1 Black Creature Snake Deathtouch" : "", Made(game));
        }
    }

    [Theory]
    [InlineData("none", 1, true)]
    [InlineData("mine", 0, false)]
    [InlineData("theirs", 1, true)]
    [InlineData("late", 1, false)]
    public void Glimmervoid_is_lost_without_an_artifact(string relic, int waits, bool lost)
    {
        foreach (var whose in new[] { P0, P1 })
        {
            var game = Open();
            var it = PlayLand(game, "Glimmervoid");
            Assert.Equal((false, "BGRUW"), (Tapped(game, it), TapsFor(game, it)));
            if (relic == "mine") Put(game, Relic, P0);
            if (relic == "theirs") Put(game, Relic, P1);
            Assert.Equal(waits, Waits(game, Step.End, whose));
            if (relic == "late") Put(game, Relic, P0);
            Settle(game);
            Assert.Equal(lost ? Zone.Graveyard : Zone.Battlefield, In(game, it));
        }
    }

    [Theory]
    [InlineData("none", 1, 16)]
    [InlineData("theirs", 0, 20)]
    [InlineData("late", 1, 20)]
    public void Kezzerdrix_bites_you_where_no_foe_stands(string foe, int waits, int life)
    {
        var game = Open();
        var it = Play(game, "Kezzerdrix", "{2}{B}{B}");
        Assert.Equal("4/4", PT(game, it));
        Assert.Contains("First", string.Join(" ", Now(game, it).Keywords));
        Mine(game);
        if (foe == "theirs") Foe(game);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (foe == "late") Foe(game);
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Butterbur_has_a_Food_ready_in_your_end_step()
    {
        var game = Open();
        Play(game, "Butterbur, Bree Innkeeper", "{2}{G}{W}");
        Token(game, "Food", P1, kind: "Artifact");
        Assert.Equal(0, Waits(game, Step.End, P1));
        Assert.Equal(1, Waits(game, Step.End));
        Settle(game);
        Assert.Equal("Colorless Artifact Food", Made(game));
        Assert.Equal(0, Waits(game, Step.End));
        Pay(game, Tokens(game).Single().Id, "{2}{T}");
        Assert.Equal((23, ""), (Life(game), Made(game)));
        Assert.Equal(1, Waits(game, Step.End));
        Token(game, "Food", kind: "Artifact");
        Settle(game);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("Spectral Bears", "{1}{G}", "3/3", "none", 1, true)]
    [InlineData("Spectral Bears", "{1}{G}", "3/3", "black", 0, false)]
    [InlineData("Spectral Bears", "{1}{G}", "3/3", "black token", 1, true)]
    [InlineData("Spectral Bears", "{1}{G}", "3/3", "my black", 1, true)]
    [InlineData("Spectral Bears", "{1}{G}", "3/3", "late black", 1, false)]
    [InlineData("Spectral Force", "{3}{G}{G}", "8/8", "none", 1, true)]
    [InlineData("Spectral Force", "{3}{G}{G}", "8/8", "black", 0, false)]
    [InlineData("Spectral Force", "{3}{G}{G}", "8/8", "black token", 0, false)]
    [InlineData("Spectral Force", "{3}{G}{G}", "8/8", "my black", 1, true)]
    [InlineData("Spectral Force", "{3}{G}{G}", "8/8", "late black", 1, false)]
    public void Spectral_beasts_sleep_after_attacking_a_player_without_black(string name, string cost, string size, string black, int waits, bool sleeps)
    {
        var game = Open();
        var it = Play(game, name, cost);
        Assert.Equal((size, name == "Spectral Force"), (PT(game, it), Has(game, it, "Trample")));
        if (black == "black") Put(game, Charm("{B}"), P1);
        if (black == "my black") Mine(game, cost: "{B}");
        if (black == "black token") Token(game, "Rat", P1, Color.Black);
        Assert.Equal(waits, AttackWaits(game, it));
        if (black == "late black") Foe(game, cost: "{B}");
        Settle(game);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(sleeps, Tapped(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData("none", 1, Zone.Hand)]
    [InlineData("golem", 0, Zone.Battlefield)]
    [InlineData("their golem", 1, Zone.Hand)]
    [InlineData("relic", 1, Zone.Hand)]
    [InlineData("late golem", 1, Zone.Battlefield)]
    public void Dust_Stalker_goes_home_without_another_colorless_creature(string with, int waits, Zone to)
    {
        foreach (var whose in new[] { P0, P1 })
        {
            var game = Open();
            var it = Play(game, "Dust Stalker", "{2}{B}{R}");
            Assert.Equal(("5/3 Colorless Creature Eldrazi", true), (Looks(game, it), Has(game, it, "Haste")));
            Mine(game);
            if (with == "golem") Mine(game, "Golem", cost: "{3}");
            if (with == "their golem") Foe(game, "Golem", cost: "{3}");
            if (with == "relic") Put(game, Relic, P0);
            Assert.Equal(waits, Waits(game, Step.End, whose));
            if (with == "late golem") Mine(game, "Golem", cost: "{3}");
            Settle(game);
            Assert.Equal(to, In(game, it));
        }
    }

    [Theory]
    [InlineData("Nantuko Shaman", "{2}{G}", "untapped", 1, 1)]
    [InlineData("Nantuko Shaman", "{2}{G}", "none", 1, 1)]
    [InlineData("Nantuko Shaman", "{2}{G}", "tapped", 0, 0)]
    [InlineData("Nantuko Shaman", "{2}{G}", "their tapped", 1, 1)]
    [InlineData("Nantuko Shaman", "{2}{G}", "tapped meanwhile", 1, 0)]
    [InlineData("Martyr's Soul", "{2}{W}", "untapped", 1, 1)]
    [InlineData("Martyr's Soul", "{2}{W}", "none", 1, 1)]
    [InlineData("Martyr's Soul", "{2}{W}", "tapped", 0, 0)]
    [InlineData("Martyr's Soul", "{2}{W}", "their tapped", 1, 1)]
    [InlineData("Martyr's Soul", "{2}{W}", "tapped meanwhile", 1, 0)]
    public void Nantuko_Shaman_and_Martyrs_Soul_ask_for_no_tapped_land(string name, string cost, string land, int waits, int good)
    {
        var game = Open();
        var it = Held(game, Named(name));
        ObjectId forest = default;
        Pool(game, cost);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && x.Alternative == -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (land != "none") forest = Put(game, "Forest", land.StartsWith("their") ? P1 : P0);
        if (land is "tapped" or "their tapped") Tap(game, forest);
        ResolveTop(game);
        Assert.Equal(waits, game.State.Stack.Count);
        if (land == "tapped meanwhile") Tap(game, forest);
        Settle(game);
        Assert.Equal(name == "Nantuko Shaman" ? (good, "3/2") : (0, $"{3 + 2 * good}/{2 + 2 * good}"), (Hand(game), PT(game, it)));
    }

    [Fact]
    public void Nantuko_Shaman_is_suspended_for_a_turn()
    {
        var game = Open();
        var it = As(game, Held(game, Named("Nantuko Shaman")), "suspend", "{2}{G}{G}");
        Assert.Equal((Zone.Exile, 1), (In(game, it), Counters(game, it, "time")));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "time"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, true, 1), (In(game, it), Has(game, it, "Haste"), Hand(game)));
    }

    [Fact]
    public void Martyrs_Soul_is_convoked_by_white_and_other_creatures()
    {
        var game = Open();
        ObjectId[] helpers = [Mine(game, "White", cost: "{W}"), Mine(game, "Green")];
        var it = Held(game, Named("Martyr's Soul"));
        Assert.False(Castable(game, it, ""));
        Tap(game, helpers[0]);
        Assert.False(Castable(game, it, "{2}"));
        game.Emit(new Untapped(helpers[0]));
        Assert.True(Castable(game, it, "{1}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((true, true, "5/4"), (Tapped(game, helpers[0]), Tapped(game, helpers[1]), PT(game, it)));
    }

    [Theory]
    [InlineData("Well of Discovery", "{6}", "tapped", 1, true)]
    [InlineData("Well of Discovery", "{6}", "none", 1, true)]
    [InlineData("Well of Discovery", "{6}", "untapped", 0, false)]
    [InlineData("Well of Discovery", "{6}", "their untapped", 1, true)]
    [InlineData("Well of Discovery", "{6}", "untapped meanwhile", 1, false)]
    [InlineData("Well of Life", "{4}", "tapped", 1, true)]
    [InlineData("Well of Life", "{4}", "none", 1, true)]
    [InlineData("Well of Life", "{4}", "untapped", 0, false)]
    [InlineData("Well of Life", "{4}", "their untapped", 1, true)]
    [InlineData("Well of Life", "{4}", "untapped meanwhile", 1, false)]
    [InlineData("Keldon Berserker", "{3}{R}", "tapped", 1, true)]
    [InlineData("Keldon Berserker", "{3}{R}", "none", 1, true)]
    [InlineData("Keldon Berserker", "{3}{R}", "untapped", 0, false)]
    [InlineData("Keldon Berserker", "{3}{R}", "their untapped", 1, true)]
    [InlineData("Keldon Berserker", "{3}{R}", "untapped meanwhile", 1, false)]
    public void Wells_and_the_Keldon_Berserker_ask_for_no_untapped_land(string name, string cost, string land, int waits, bool good)
    {
        var game = Open();
        var it = Play(game, name, cost);
        ObjectId forest = default;
        if (land != "none") forest = Put(game, "Forest", land.StartsWith("their") ? P1 : P0);
        if (land is "tapped" or "untapped meanwhile") Tap(game, forest);
        if (name != "Keldon Berserker") Assert.Equal(0, Waits(game, Step.End, P1));
        Assert.Equal(waits, name == "Keldon Berserker" ? AttackWaits(game, it) : Waits(game, Step.End));
        if (land == "untapped meanwhile") game.Emit(new Untapped(forest));
        Settle(game);
        var now = (Hand(game), Life(game), name == "Keldon Berserker" ? PT(game, it) : "");
        Assert.Equal(name switch { "Well of Discovery" => (good ? 1 : 0, 20, ""), "Well of Life" => (0, good ? 22 : 20, ""), _ => (0, 20, good ? "5/3" : "2/3") }, now);
        if (name != "Keldon Berserker") return;
        Next(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData("none", false, 1, Zone.Hand)]
    [InlineData("mine", false, 0, Zone.Battlefield)]
    [InlineData("theirs", false, 1, Zone.Hand)]
    [InlineData("late", false, 1, Zone.Battlefield)]
    [InlineData("none", true, 1, Zone.Graveyard)]
    public void Glitch_Interpreter_goes_back_and_manifests_dread(string down, bool dies, int waits, Zone to)
    {
        var game = Open("Keep");
        var it = Casts(game, "Glitch Interpreter", "{2}{U}", settle: false);
        if (down is "mine" or "theirs") game.Emit(new TurnedFace(Put(game, Creature("Hidden"), down == "mine" ? P0 : P1), true));
        ObjectId[] top = [Top(game, Creature("Other")), Top(game, Creature("Keep"))];
        ResolveTop(game);
        Assert.Equal(waits, game.State.Stack.Count);
        if (down == "late") game.Emit(new TurnedFace(Mine(game, "Hidden"), true));
        if (dies) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        var dread = to != Zone.Battlefield;
        Assert.Equal((to, dread ? "Graveyard,Battlefield" : "Library,Library"), (In(game, it), Zones(game, top)));
        if (dread) Assert.Equal((true, "2/2 Colorless Creature"), (game.State.Object(top[1]).FaceDown, Looks(game, top[1])));
    }

    [Fact]
    public void Glitch_Interpreter_draws_once_for_colorless_creatures_that_hit()
    {
        var game = Open();
        ObjectId[] golems = [Mine(game, "One", cost: "{2}"), Mine(game, "Two", cost: "{2}")];
        var green = Mine(game);
        game.Emit(new TurnedFace(Mine(game, "Hidden"), true));
        Enter(game, "Glitch Interpreter");
        Fight(game, [green]);
        Assert.Equal((18, 0), (Life(game, P1), Hand(game)));
        game.Emit(new Untapped(green));
        Fight(game, [.. golems, green]);
        Assert.Equal((12, 1), (Life(game, P1), Hand(game)));
        Hit(game, golems[0], P1, 1, combat: false);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("none", 1, 1)]
    [InlineData("token", 0, 0)]
    [InlineData("card", 1, 1)]
    [InlineData("theirs", 1, 1)]
    [InlineData("two", 2, 1)]
    public void Maestros_Diabolist_attacks_with_a_Devil(string devil, int waits, int made)
    {
        var game = Open("P1");
        var it = Play(game, "Maestros Diabolist", "{U}{B}{R}");
        Assert.Equal(("1/4", true, true), (PT(game, it), Has(game, it, "Deathtouch"), Has(game, it, "Haste")));
        ObjectId[] attackers = devil == "two" ? [it, Put(game, "Maestros Diabolist")] : [it];
        var mine = devil == "token" ? Token(game, "Devil") : default;
        if (devil == "card") Mine(game, type: "Devil");
        if (devil == "theirs") Token(game, "Devil", P1);
        Combat(game, Step.BeginCombat, attackers);
        Assert.Equal(waits, AttackWaits(game, attackers));
        Settle(game);
        var devils = Tokens(game).Where(x => x.Id != mine).ToList();
        Assert.Equal(made, devils.Count);
        if (made == 0) return;
        Assert.Equal(("1/1 Red Creature Devil", true, true), (Looks(game, devils[0].Id), devils[0].Tapped, devils[0].Attacking));
        Finish(game, attackers);
        Assert.Equal(20 - attackers.Length - 1, Life(game, P1));
        Dies(game, devils[0].Id);
        Assert.Equal(20 - attackers.Length - 2, Life(game, P1));
    }

    [Theory]
    [InlineData("none", 1, 1)]
    [InlineData("token", 0, 0)]
    [InlineData("card", 1, 1)]
    [InlineData("theirs", 1, 1)]
    public void Pest_Rescuer_has_a_Pest_by_each_upkeep_and_adds_to_life_gained(string pest, int waits, int made)
    {
        foreach (var whose in new[] { P0, P1 })
        {
            var game = Open();
            Play(game, "Pest Rescuer", "{2}{G}");
            var mine = pest == "token" ? Token(game, "Pest") : default;
            if (pest == "card") Mine(game, type: "Pest");
            if (pest == "theirs") Token(game, "Pest", P1);
            Assert.Equal(waits, Waits(game, Step.Upkeep, whose));
            Settle(game);
            var pests = Tokens(game).Where(x => x.Id != mine).ToList();
            Assert.Equal(made, pests.Count);
            if (made == 0) continue;
            Assert.Equal("1/1 Black Green Creature Pest", Looks(game, pests[0].Id));
            Dies(game, pests[0].Id);
            game.ChangeLife(P1, 1, "gain");
            Assert.Equal("22:21", Lives(game));
        }
    }

    [Theory]
    [InlineData("none", 1, 1)]
    [InlineData("mine", 0, 1)]
    [InlineData("theirs", 1, 1)]
    public void Rufus_Shinra_calls_Darkstar(string darkstar, int waits, int now)
    {
        var game = Open();
        var it = Play(game, "Rufus Shinra", "{1}{W}{B}");
        if (darkstar != "none") Put(game, Creature("Darkstar"), darkstar == "mine" ? P0 : P1);
        Assert.Equal(waits, AttackWaits(game, it));
        Settle(game);
        Assert.Equal(("2/4", now), (PT(game, it), On(game, "Darkstar")));
        if (waits == 0) return;
        Assert.Equal(("2/2 Black Creature Dog White", true, false), (string.Join(" ", Made(game).Split(' ').Order()), Tokens(game)[0].Card.Supertypes.Contains("Legendary"), Tokens(game)[0].Attacking));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(0, AttackWaits(game, it));
    }

    [Theory]
    [InlineData("none", 1, Zone.Hand)]
    [InlineData("mine", 0, Zone.Battlefield)]
    [InlineData("theirs", 1, Zone.Hand)]
    [InlineData("late", 1, Zone.Battlefield)]
    public void Thopter_Assembly_comes_apart_without_another_Thopter(string thopter, int waits, Zone to)
    {
        var game = Open();
        var it = Play(game, "Thopter Assembly", "{6}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Flying")));
        if (thopter is "mine" or "theirs") Put(game, "Ornithopter", thopter == "mine" ? P0 : P1);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (thopter == "late") Put(game, "Ornithopter");
        Settle(game);
        Assert.Equal((to, to == Zone.Hand ? string.Join("|", Enumerable.Repeat("1/1 Colorless Artifact Creature Thopter Flying", 5)) : ""), (In(game, it), Made(game)));
    }

    [Theory]
    [InlineData("none", 1, 1)]
    [InlineData("marked", 0, 0)]
    [InlineData("my marked", 1, 1)]
    [InlineData("marked meanwhile", 1, 0)]
    public void Chevill_sets_a_bounty_where_there_is_none(string bounty, int waits, int set)
    {
        var game = Open("Foe");
        var it = Play(game, "Chevill, Bane of Monsters", "{B}{G}");
        Assert.Equal(("1/3", true), (PT(game, it), Has(game, it, "Deathtouch")));
        var (mine, foe, land) = (Mine(game), Foe(game), Put(game, "Plains", P1));
        Put(game, "Jace Beleren", P1);
        if (bounty == "marked") Count(game, land, "bounty", 1);
        if (bounty == "my marked") Count(game, mine, "bounty", 1);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (bounty == "marked meanwhile") game.Emit(new CountersChanged(land, "bounty", 1));
        Settle(game);
        Assert.Equal(set, Counters(game, foe, "bounty"));
        if (waits == 1) Assert.Equal("1-1 Foe|Jace Beleren", Offer(game));
    }

    [Theory]
    [InlineData("Foe", 1, 23, 1)]
    [InlineData("Foe", 2, 23, 1)]
    [InlineData("Foe", 0, 20, 0)]
    [InlineData("Mine", 1, 20, 0)]
    [InlineData("Jace Beleren", 1, 23, 1)]
    [InlineData("Foe with Chevill", 1, 23, 1)]
    public void Chevill_collects_for_a_marked_permanent_of_theirs(string dead, int counters, int life, int drawn)
    {
        var game = Open();
        var it = Enter(game, "Chevill, Bane of Monsters");
        Mine(game);
        Foe(game);
        Put(game, "Jace Beleren", P1);
        var victim = game.Find(dead.Split(" with")[0]).Id;
        if (counters > 0) Count(game, victim, "bounty", counters);
        if (dead.EndsWith("Chevill")) game.MoveToZone(it, Zone.Graveyard);
        Dies(game, victim);
        Assert.Equal((life, drawn), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(2, false, 1, 3)]
    [InlineData(1, false, 0, 0)]
    [InlineData(2, true, 1, 0)]
    public void Agent_of_Treachery_takes_a_permanent_and_draws_with_three(int others, bool oneReturns, int waits, int drawn)
    {
        var game = Open("Vault");
        Foe(game);
        var land = Put(game, Cards.Basic("Plains") with { Name = "Vault" }, P1);
        var stolen = Enumerable.Range(0, others).Select(x => Put(game, Relic, P1)).ToList();
        foreach (var x in stolen) game.Emit(new ControlChanged(x, P0));
        Mine(game);
        var it = Play(game, "Agent of Treachery", "{5}{U}{U}");
        Assert.Equal(("2/3", P0), (PT(game, it), Whose(game, land)));
        Assert.Contains("Foe", Offer(game));
        Assert.Equal(0, Waits(game, Step.End, P1));
        Assert.Equal(waits, Waits(game, Step.End));
        if (oneReturns) game.Emit(new ControlChanged(stolen[0], P1));
        Settle(game);
        Assert.Equal(drawn, Hand(game));
        Dies(game, it);
        Next(game, P1);
        Assert.Equal(P0, Whose(game, land));
    }

    [Theory]
    [InlineData(2, false, 1, 1)]
    [InlineData(1, false, 0, 0)]
    [InlineData(2, true, 1, 0)]
    public void Platoon_Dispenser_draws_beside_two_others(int others, bool oneDies, int waits, int drawn)
    {
        var game = Open();
        Assert.Equal("4/6", PT(game, Play(game, "Platoon Dispenser", "{5}")));
        for (var i = 0; i < others; i++) Mine(game, "Mine" + i);
        Foe(game);
        Assert.Equal(0, Waits(game, Step.End, P1));
        Assert.Equal(waits, Waits(game, Step.End));
        if (oneDies) game.MoveToZone(game.Find("Mine0").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Platoon_Dispenser_builds_Soldiers_and_is_unearthed()
    {
        var game = Open();
        var it = Enter(game, "Platoon Dispenser");
        Pay(game, it, "{3}{W}", "create");
        Assert.Equal("1/1 Colorless Artifact Creature Soldier", Made(game));
        Dies(game, it);
        Pay(game, it, "{2}{W}{W}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(5, "Mountain", "", true, 1, 17)]
    [InlineData(5, "Volcanic Island", "", true, 1, 17)]
    [InlineData(5, "Mountain", "", false, 1, 20)]
    [InlineData(4, "Mountain", "", true, 0, 20)]
    [InlineData(5, "Forest", "", true, 0, 20)]
    [InlineData(5, "Mountain", "new", true, 1, 17)]
    [InlineData(5, "Mountain", "old", true, 1, 20)]
    public void Valakut_erupts_with_five_other_Mountains(int others, string land, string gone, bool yes, int waits, int life)
    {
        var game = Open("P1", yes: yes);
        var it = PlayLand(game, "Valakut, the Molten Pinnacle");
        Assert.Equal((true, "R"), (Tapped(game, it), TapsFor(game, it)));
        var old = Lands(game, others, "Mountain");
        Lands(game, 1, "Mountain", P1);
        Assert.Equal(0, Waiting(game));
        var entering = Put(game, land);
        Assert.Equal(waits, Waiting(game));
        if (gone != "") game.MoveToZone(gone == "new" ? entering : old[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(5, "Forest", "", 1, "5/5")]
    [InlineData(4, "Forest", "", 0, "2/2")]
    [InlineData(5, "Mountain", "", 0, "2/2")]
    [InlineData(5, "Forest", "new", 1, "5/5")]
    [InlineData(5, "Forest", "old", 1, "2/2")]
    public void Roiling_Canopy_strengthens_with_five_other_Forests(int others, string land, string gone, int waits, string size)
    {
        var game = Open("Mine");
        var it = PlayLand(game, "Roiling Canopy");
        Assert.Equal((true, "G"), (Tapped(game, it), TapsFor(game, it)));
        var mine = Mine(game);
        Foe(game);
        var old = Lands(game, others);
        Assert.Equal(0, Waiting(game));
        var entering = Put(game, land);
        Assert.Equal(waits, Waiting(game));
        if (waits == 1) Assert.Equal("1-1 Mine", Offer(game));
        if (gone != "") game.MoveToZone(gone == "new" ? entering : old[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(size, PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(7, false)]
    public void Emeritus_of_Abundance_enters_prepared_and_is_again_with_eight_lands(int lands, bool again)
    {
        const string copy = "a copy of its spell";
        var game = Open("Lost");
        ObjectId[] lost = [Buried(game, Creature("Lost")), Buried(game, Creature("Lost"))];
        var it = Play(game, "Emeritus of Abundance // Regrowth", "{2}{G}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Vigilance")));
        As(game, it, copy, "{1}{G}");
        Assert.Equal((1, Zone.Battlefield), (lost.Count(x => In(game, x) == Zone.Hand), In(game, it)));
        Assert.Null(Way(game, it, copy, "{1}{G}"));
        Tap(game, Lands(game, lands));
        Swing(game, it);
        Combat(game, Step.EndCombat, []);
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Assert.Equal(again, Way(game, it, copy, "{1}{G}") is not null);
        if (!again) return;
        As(game, it, copy, "{1}{G}");
        Assert.Equal("Hand,Hand", Zones(game, lost));
    }

    // ---- "… if you control … or more …" ------------------------------------------------------------------------

    [Theory]
    [InlineData(2, false, 1, Zone.Hand)]
    [InlineData(1, false, 0, Zone.Graveyard)]
    [InlineData(2, true, 1, Zone.Graveyard)]
    public void Dundoolin_Weaver_returns_a_permanent_card_among_three_creatures(int others, bool oneDies, int waits, Zone to)
    {
        var game = Open("Dead");
        for (var i = 0; i < others; i++) Mine(game, "Mine" + i);
        Foe(game);
        Foe(game);
        var dead = Buried(game, Creature("Dead"));
        Buried(game, Cards.Basic("Forest"));
        Buried(game, Relic);
        Buried(game, Trick());
        Buried(game, Creature("Theirs"), P1);
        Play(game, "Dundoolin Weaver", "{1}{G}", settle: false);
        ResolveTop(game);
        Assert.Equal(waits, game.State.Stack.Count);
        if (waits == 1) Assert.Equal("1-1 Dead|Forest|Relic", Offer(game));
        if (oneDies) game.MoveToZone(game.Find("Mine0").Id, Zone.Exile);
        Settle(game);
        Assert.Equal(to, In(game, dead));
    }

    [Theory]
    [InlineData(6, false, 1, Zone.Hand)]
    [InlineData(5, false, 0, Zone.Battlefield)]
    [InlineData(6, true, 1, Zone.Battlefield)]
    public void Complex_Automaton_goes_back_among_seven_permanents(int others, bool oneLeaves, int waits, Zone to)
    {
        var game = Open();
        var it = Play(game, "Complex Automaton", "{4}");
        Assert.Equal("4/4", PT(game, it));
        ObjectId[] all = [Put(game, Relic, P0), Put(game, Charm(), P0), Mine(game), .. Lands(game, others - 3)];
        Lands(game, 3, "Plains", P1);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (oneLeaves) game.MoveToZone(all[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(to, In(game, it));
    }

    /// <summary>A gatekeeper or the plaza enters beside so many gates of mine or theirs, of which one may leave at once.</summary>
    static Game Gates(string name, string cost, int mine, int theirs, bool oneLeaves, string wants = "", bool yes = true)
    {
        var game = Open(wants, yes: yes);
        Mine(game, power: 4, toughness: 4);
        Foe(game, power: 4, toughness: 4);
        Tap(game, game.Find("Foe").Id);
        var gates = Enumerable.Range(0, mine).Select(x => Put(game, x % 2 == 0 ? "Azorius Guildgate" : "Gruul Guildgate")).ToArray();
        for (var i = 0; i < theirs; i++) Put(game, "Simic Guildgate", P1);
        Tap(game, gates);
        Put(game, "Forest", P1);
        if (cost == "")
        {
            var land = Held(game, Named(name));
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
            game.CheckStateAndTriggers();
        }
        else
        {
            Play(game, name, cost, settle: false);
            ResolveTop(game);
        }
        Assert.Equal(mine / 2, game.State.Stack.Count);
        if (oneLeaves) game.MoveToZone(gates[0], Zone.Graveyard);
        Settle(game);
        return game;
    }

    [Theory]
    [InlineData(2, 0, false, true)]
    [InlineData(1, 2, false, false)]
    [InlineData(2, 0, true, false)]
    public void Sunspire_Gatekeepers_bring_a_Knight(int mine, int theirs, bool oneLeaves, bool good)
    {
        var game = Gates("Sunspire Gatekeepers", "{3}{W}", mine, theirs, oneLeaves);
        Assert.Equal((good ? "2/2 White Creature Knight Vigilance" : "", "2/4"), (Made(game), PT(game, game.Find("Sunspire Gatekeepers").Id)));
    }

    [Theory]
    [InlineData(2, 0, false, true, 1)]
    [InlineData(2, 0, false, false, 0)]
    [InlineData(1, 2, false, true, 0)]
    [InlineData(2, 0, true, true, 0)]
    public void Opal_Lake_Gatekeepers_may_draw(int mine, int theirs, bool oneLeaves, bool yes, int drawn) =>
        Assert.Equal(drawn, Hand(Gates("Opal Lake Gatekeepers", "{3}{U}", mine, theirs, oneLeaves, yes: yes)));

    [Theory]
    [InlineData(2, 0, false, "2/2")]
    [InlineData(1, 2, false, "4/4")]
    [InlineData(2, 0, true, "4/4")]
    public void Ubul_Sar_Gatekeepers_weaken_a_foe_for_a_turn(int mine, int theirs, bool oneLeaves, string size)
    {
        var game = Gates("Ubul Sar Gatekeepers", "{3}{B}", mine, theirs, oneLeaves, "Mine|Foe");
        Assert.Equal((size, "4/4"), (PT(game, game.Find("Foe").Id), PT(game, game.Find("Mine").Id)));
        if (mine == 2) Assert.Equal("1-1 Foe", Offer(game));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, game.Find("Foe").Id));
    }

    [Theory]
    [InlineData(2, 0, false, true)]
    [InlineData(1, 2, false, false)]
    [InlineData(2, 0, true, false)]
    public void Smelt_Ward_Gatekeepers_borrow_a_foe(int mine, int theirs, bool oneLeaves, bool good)
    {
        var game = Gates("Smelt-Ward Gatekeepers", "{3}{R}", mine, theirs, oneLeaves, "Mine|Foe");
        var foe = game.Find("Foe").Id;
        Assert.Equal((good ? P0 : P1, !good, good), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        if (mine == 2) Assert.Equal("1-1 Foe", Offer(game));
        Next(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData(2, 0, false, 23, "CGRUW")]
    [InlineData(1, 2, false, 20, "CUW")]
    [InlineData(2, 0, true, 20, "CGR")]
    [InlineData(0, 1, false, 20, "C")]
    public void Plaza_of_Harmony_gains_three_and_makes_what_gates_make(int mine, int theirs, bool oneLeaves, int life, string mana)
    {
        var game = Gates("Plaza of Harmony", "", mine, theirs, oneLeaves);
        Assert.Equal((life, mana), (Life(game), TapsFor(game, game.Find("Plaza of Harmony").Id)));
    }

    [Theory]
    [InlineData(6, false, 1, true)]
    [InlineData(5, false, 0, false)]
    [InlineData(6, true, 1, false)]
    public void Dragonmaster_Outcast_hatches_a_Dragon_with_six_lands(int lands, bool oneLeaves, int waits, bool made)
    {
        var game = Open();
        Assert.Equal("1/1", PT(game, Play(game, "Dragonmaster Outcast", "{R}")));
        var all = Lands(game, lands);
        Lands(game, 7, "Plains", P1);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (oneLeaves) game.MoveToZone(all[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(made ? "5/5 Red Creature Dragon Flying" : "", Made(game));
    }

    [Theory]
    [InlineData(5, false, 1, "5/5")]
    [InlineData(4, false, 0, "1/1")]
    [InlineData(5, true, 1, "1/1")]
    public void Scute_Mob_swells_with_five_lands(int lands, bool oneLeaves, int waits, string size)
    {
        var game = Open();
        var it = Play(game, "Scute Mob", "{G}");
        var all = Lands(game, lands);
        Lands(game, 7, "Plains", P1);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (oneLeaves) game.MoveToZone(all[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal((size, size == "5/5" ? 4 : 0), (PT(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData(3, false, 1, 21)]
    [InlineData(2, false, 0, 20)]
    [InlineData(3, true, 1, 20)]
    public void Inventors_Fair_gains_a_life_with_three_artifacts(int artifacts, bool oneLeaves, int waits, int life)
    {
        var game = Open();
        var it = PlayLand(game, "Inventors' Fair");
        Assert.Equal((false, "C"), (Tapped(game, it), TapsFor(game, it)));
        for (var i = 0; i < artifacts; i++) Put(game, Relic with { Name = "Relic" + i }, P0);
        Put(game, Relic, P1);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (oneLeaves) game.MoveToZone(game.Find("Relic0").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Inventors_Fair_finds_an_artifact_while_three_are_there()
    {
        var game = Open("Forest|Wonder");
        var it = PlayLand(game, "Inventors' Fair");
        ObjectId[] relics = [Put(game, Relic, P0), Put(game, Relic, P0)];
        var wonder = Put(game, Relic with { Name = "Wonder" }, P0, Zone.Library);
        Assert.False(Offered(game, it, "{4}", "search"));
        Put(game, Relic, P0);
        Pay(game, it, "{4}{T}", "search", settle: false);
        Assert.Equal(Zone.Graveyard, In(game, it));
        game.MoveToZone(relics[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, wonder));
    }

    [Fact]
    public void Hellkite_Tyrant_takes_all_their_artifacts()
    {
        var game = Open();
        var it = Play(game, "Hellkite Tyrant", "{4}{R}{R}");
        Assert.Equal(("6/5", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Trample")));
        ObjectId[] theirs = [Put(game, Relic, P1), Put(game, "Ornithopter", P1), Foe(game), Put(game, Charm(), P1)];
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(P1, Whose(game, theirs[0]));
        Fight(game, [it]);
        Assert.Equal((13, "0,0,1,1"), (Life(game, P1), string.Join(",", theirs.Select(x => Whose(game, x).Value))));
        Next(game, P1);
        Assert.Equal(P0, Whose(game, theirs[0]));
    }

    [Theory]
    [InlineData(20, false, 1, true)]
    [InlineData(19, false, 0, false)]
    [InlineData(20, true, 1, false)]
    public void Hellkite_Tyrant_wins_with_twenty_artifacts(int artifacts, bool oneLeaves, int waits, bool wins)
    {
        var game = Open();
        Enter(game, "Hellkite Tyrant");
        for (var i = 0; i < artifacts; i++) Put(game, Relic with { Name = "Relic" + i }, P0);
        Put(game, Relic, P1);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (oneLeaves) game.MoveToZone(game.Find("Relic0").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal((wins, wins ? P0 : null), (game.State.Over, game.State.Winner));
    }

    [Theory]
    [InlineData(3, 0, false, 1, true)]
    [InlineData(2, 2, false, 0, false)]
    [InlineData(3, 0, true, 1, false)]
    public void Nogi_attacks_as_a_Dragon_among_three(int mine, int theirs, bool oneDies, int waits, bool dragon)
    {
        var game = Open();
        var it = Play(game, "Nogi, Draco-Zealot", "{1}{R}{R}");
        for (var i = 0; i < mine; i++) Mine(game, "Dragon" + i, type: "Dragon");
        for (var i = 0; i < theirs; i++) Foe(game, "Dragon" + i, type: "Dragon");
        Count(game, it, "+1/+1", 1);
        Assert.Equal(waits, AttackWaits(game, it));
        if (oneDies) game.MoveToZone(game.Find("Dragon0").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal((dragon ? "6/6 Red Creature Dragon" : "4/4 Red Creature Kobold Shaman", dragon), (Looks(game, it), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal(("4/4 Red Creature Kobold Shaman", false), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Nogi_makes_your_Dragon_spells_cheaper()
    {
        var game = Open();
        Enter(game, "Nogi, Draco-Zealot");
        var (dragon, bear) = (Held(game, Creature("Drake", type: "Dragon", cost: "{2}{R}")), Held(game, Creature("Bear", cost: "{2}{R}")));
        Assert.Equal((true, false, false, true), (Castable(game, dragon, "{1}{R}"), Castable(game, dragon, "{R}"), Castable(game, bear, "{1}{R}"), Castable(game, bear, "{2}{R}")));
    }

    /// <summary>A hedge-mage is cast for its hybrid mana beside two lands; what is asked or aimed at is in its player's wants.</summary>
    static Game Mage(string name, string colors, string lands, string wants = "", bool yes = true, int waits = -1, bool oneLeaves = false)
    {
        var game = Open(wants, yes: yes);
        Put(game, Creature("Tired", 1, 1), P1);
        Foe(game, power: 3, toughness: 3);
        Mine(game);
        Put(game, Relic, P1);
        Put(game, Charm(), P1);
        Buried(game, Creature("Dead"));
        Held(game, Creature("Card"), P1);
        Tap(game, game.Find("Tired").Id);
        foreach (var land in lands.Split('|')) Put(game, land);
        foreach (var land in new[] { "Forest", "Island", "Swamp", "Plains", "Mountain" }) Lands(game, 2, land, P1);
        Tap(game, [.. game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == P0).Select(x => x.Id)]);
        var it = Held(game, Named(name));
        foreach (var color in "WUBRG") Assert.Equal(colors.Contains(color), Castable(game, it, $"{{2}}{{{color}}}"));
        Assert.False(Castable(game, it, $"{{1}}{{{colors[0]}}}"));
        Pool(game, $"{{2}}{{{colors[0]}}}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        ResolveTop(game);
        if (waits >= 0) Assert.Equal(waits, game.State.Stack.Count);
        if (oneLeaves) game.MoveToZone(game.State.Battlefield.First(x => x.Card.IsLand && x.Controller == P0).Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal("2/2", PT(game, it));
        return game;
    }

    [Theory]
    [InlineData("Forest|Forest", true, false, 1, 23, Zone.Battlefield)]
    [InlineData("Island|Island", true, false, 1, 20, Zone.Hand)]
    [InlineData("Tropical Island|Tropical Island", true, false, 2, 23, Zone.Hand)]
    [InlineData("Tropical Island|Tropical Island", false, false, 2, 20, Zone.Battlefield)]
    [InlineData("Tropical Island|Tropical Island", true, true, 2, 20, Zone.Battlefield)]
    [InlineData("Forest|Island", true, false, 0, 20, Zone.Battlefield)]
    public void Selkie_Hedge_Mage_gains_and_returns_the_tapped(string lands, bool yes, bool oneLeaves, int waits, int life, Zone to)
    {
        var game = Mage("Selkie Hedge-Mage", "GU", lands, "Tired", yes, waits, oneLeaves);
        Assert.Equal((life, to), (Life(game), In(game, game.Find("Tired").Id)));
        if (lands.Contains("Island|")) Assert.Equal("1-1 Tired", Offer(game));
        if (to == Zone.Hand) Assert.Equal(2, Hand(game, P1));
    }

    [Theory]
    [InlineData("Swamp|Swamp", true, false, 1, 0, Zone.Graveyard)]
    [InlineData("Forest|Forest", true, false, 1, 1, Zone.Library)]
    [InlineData("Bayou|Bayou", true, false, 2, 0, Zone.Library)]
    [InlineData("Bayou|Bayou", false, false, 2, 1, Zone.Graveyard)]
    [InlineData("Bayou|Bayou", true, true, 2, 1, Zone.Graveyard)]
    [InlineData("Swamp|Forest", true, false, 0, 1, Zone.Graveyard)]
    public void Hag_Hedge_Mage_makes_a_player_discard_and_puts_a_card_back(string lands, bool yes, bool oneLeaves, int waits, int hand, Zone to)
    {
        var game = Mage("Hag Hedge-Mage", "BG", lands, "P1|Dead", yes, waits, oneLeaves);
        var dead = game.Find("Dead").Id;
        Assert.Equal((hand, to), (Hand(game, P1), In(game, dead)));
        if (to == Zone.Library) Assert.Equal(dead, game.P0().Library[0]);
    }

    [Theory]
    [InlineData("Island|Island", true, false, 1, 20, "Foe|Relic")]
    [InlineData("Mountain|Mountain", true, false, 1, 18, "")]
    [InlineData("Volcanic Island|Volcanic Island", true, false, 2, 18, "Foe|Relic")]
    [InlineData("Volcanic Island|Volcanic Island", false, false, 2, 20, "")]
    [InlineData("Volcanic Island|Volcanic Island", true, true, 2, 20, "")]
    [InlineData("Island|Mountain", true, false, 0, 20, "")]
    public void Noggle_Hedge_Mage_taps_two_and_burns(string lands, bool yes, bool oneLeaves, int waits, int life, string tapped)
    {
        var game = Mage("Noggle Hedge-Mage", "UR", lands, "Foe|Relic|P1", yes, waits, oneLeaves);
        Assert.Equal((life, tapped), (Life(game, P1), string.Join("|", new[] { "Foe", "Relic", "Mine", "Charm" }.Where(x => Tapped(game, x)))));
        if (waits > 0 && lands.Contains("Island|")) Assert.Contains(Watched(game).Offers, x => x.StartsWith("2-2 "));
        if (waits > 0 && lands.Contains("Mountain|")) Assert.Equal("1-1 P0|P1", Offer(game));
    }

    [Theory]
    [InlineData("Mountain|Mountain", true, false, 1, 0, 1)]
    [InlineData("Plains|Plains", true, false, 1, 1, 0)]
    [InlineData("Plateau|Plateau", true, false, 2, 0, 0)]
    [InlineData("Plateau|Plateau", false, false, 2, 1, 1)]
    [InlineData("Plateau|Plateau", true, true, 2, 1, 1)]
    [InlineData("Mountain|Plains", true, false, 0, 1, 1)]
    public void Duergar_Hedge_Mage_breaks_an_artifact_and_an_enchantment(string lands, bool yes, bool oneLeaves, int waits, int relics, int charms)
    {
        var game = Mage("Duergar Hedge-Mage", "RW", lands, "", yes, waits, oneLeaves);
        Assert.Equal((relics, charms), (On(game, "Relic", P1), On(game, "Charm", P1)));
        Assert.Equal(waits, Watched(game).Offers.Count(x => x is "1-1 Relic" or "1-1 Charm"));
    }

    [Theory]
    [InlineData("Plains|Plains", true, false, 1, true, 0)]
    [InlineData("Swamp|Swamp", true, false, 1, false, 1)]
    [InlineData("Scrubland|Scrubland", true, false, 2, true, 1)]
    [InlineData("Scrubland|Scrubland", false, false, 2, false, 0)]
    [InlineData("Scrubland|Scrubland", true, true, 2, false, 0)]
    [InlineData("Plains|Swamp", true, false, 0, false, 0)]
    public void Gwyllion_Hedge_Mage_brings_a_Kithkin_and_a_counter(string lands, bool yes, bool oneLeaves, int waits, bool made, int counters)
    {
        var game = Mage("Gwyllion Hedge-Mage", "WB", lands, "Foe", yes, waits, oneLeaves);
        Assert.Equal((made ? "1/1 White Creature Kithkin Soldier" : "", counters), (Made(game), Counters(game, game.Find("Foe").Id, "-1/-1")));
    }

    [Theory]
    [InlineData(7, true, false, 1, Zone.Battlefield)]
    [InlineData(7, false, false, 1, Zone.Graveyard)]
    [InlineData(6, true, false, 0, Zone.Graveyard)]
    [InlineData(7, true, true, 1, Zone.Graveyard)]
    public void Emeria_raises_a_creature_with_seven_Plains(int plains, bool yes, bool oneLeaves, int waits, Zone to)
    {
        var game = Open("Dead", yes: yes);
        var it = PlayLand(game, "Emeria, the Sky Ruin");
        Assert.Equal((true, "W"), (Tapped(game, it), TapsFor(game, it)));
        var all = Lands(game, plains, "Plains");
        Lands(game, 7, "Plains", P1);
        var dead = Buried(game, Creature("Dead"));
        Buried(game, Trick());
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (waits == 1) Assert.Equal("1-1 Dead", Offer(game));
        if (oneLeaves) game.MoveToZone(all[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(to, In(game, dead));
    }

    [Theory]
    [InlineData(8, false, 1, "6/5", "4/4")]
    [InlineData(7, false, 0, "4/3", "2/2")]
    [InlineData(8, true, 1, "4/3", "2/2")]
    public void Kyoshi_Warrior_Exemplars_lead_with_eight_lands(int lands, bool oneLeaves, int waits, string size, string other)
    {
        var game = Open();
        var it = Play(game, "Kyoshi Warrior Exemplars", "{3}{G}");
        var all = Lands(game, lands);
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal(waits, AttackWaits(game, it));
        if (oneLeaves) game.MoveToZone(all[0], Zone.Graveyard);
        Settle(game);
        var late = Mine(game, "Late");
        Assert.Equal((size, other, "2/2", "2/2"), (PT(game, it), PT(game, mine), PT(game, late), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("4/3", "2/2"), (PT(game, it), PT(game, mine)));
    }

    [Fact]
    public void Palanis_Hatcher_hatches_its_eggs_one_a_turn()
    {
        var game = Open();
        var it = Play(game, "Palani's Hatcher", "{3}{R}{G}");
        const string egg = "0/1 Green Creature Dinosaur Egg Haste", hatched = "3/3 Green Creature Dinosaur Haste";
        Assert.Equal(("5/3", false, $"{egg}|{egg}"), (PT(game, it), Has(game, it, "Haste"), Made(game)));
        Assert.Equal(0, Waits(game, Step.BeginCombat, P1));
        Assert.Equal(1, Waits(game, Step.BeginCombat));
        Settle(game);
        Assert.Equal($"{egg}|{hatched}", Made(game));
        Begin(game, Step.BeginCombat);
        Assert.Equal($"{hatched}|{hatched}", Made(game));
        Assert.Equal(0, Waits(game, Step.BeginCombat));
        var (own, bear, theirs) = (Mine(game, type: "Dinosaur"), Mine(game, "Bear"), Foe(game, type: "Dinosaur"));
        Assert.Equal((true, false, false), (Has(game, own, "Haste"), Has(game, bear, "Haste"), Has(game, theirs, "Haste")));
        Mine(game, "Egg", type: "Egg");
        Begin(game, Step.BeginCombat);
        Assert.Equal((0, $"{hatched}|{hatched}|{hatched}"), (On(game, "Egg"), Made(game)));
    }

    [Fact]
    public void Palanis_Hatcher_makes_nothing_where_the_eggs_are_gone()
    {
        var game = Open();
        Enter(game, "Palani's Hatcher");
        Assert.Equal(1, Waits(game, Step.BeginCombat));
        foreach (var x in Tokens(game)) game.MoveToZone(x.Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal("", Made(game));
    }

    [Theory]
    [InlineData(2, false, 1, "2/2", 21)]
    [InlineData(1, false, 0, "1/1", 20)]
    [InlineData(2, true, 1, "1/1", 20)]
    public void Leonin_Vanguard_rallies_among_three_creatures(int others, bool oneDies, int waits, string size, int life)
    {
        var game = Open();
        var it = Play(game, "Leonin Vanguard", "{W}");
        for (var i = 0; i < others; i++) Mine(game, "Mine" + i);
        Foe(game);
        Assert.Equal(0, Waits(game, Step.BeginCombat, P1));
        Assert.Equal(waits, Waits(game, Step.BeginCombat));
        if (oneDies) game.MoveToZone(game.Find("Mine0").Id, Zone.Exile);
        Settle(game);
        Assert.Equal((size, life), (PT(game, it), Life(game)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData(3, 0, false, 1, "4/1", true)]
    [InlineData(2, 1, false, 0, "2/1", false)]
    [InlineData(3, 0, true, 1, "2/1", false)]
    public void Sanctuary_Raptor_dives_beside_three_tokens(int mine, int theirs, bool oneGone, int waits, string size, bool first)
    {
        var game = Open();
        var it = Play(game, "Sanctuary Raptor", "{3}");
        var tokens = Enumerable.Range(0, mine).Select(x => Token(game, x == 0 ? "Food" : "Rat", kind: x == 0 ? "Artifact" : "Creature")).ToList();
        for (var i = 0; i < theirs; i++) Token(game, "Rat", P1);
        Mine(game);
        Assert.Equal(waits, AttackWaits(game, it));
        if (oneGone) game.MoveToZone(tokens[1], Zone.Graveyard);
        Settle(game);
        Assert.Equal((size, first, true), (PT(game, it), First(), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal(("2/1", false), (PT(game, it), First()));

        bool First() => Now(game, it).Keywords.Any(x => x.StartsWith("First"));
    }

    [Fact]
    public void Psemilla_makes_a_Nymph_for_your_first_enchantment_spell_each_turn()
    {
        var game = Open();
        Play(game, "Psemilla, Meletian Poet", "{2}{W}");
        Cast(game, Relic);
        Cast(game, Charm(), P0);
        Assert.Equal("2/2 White Creature Enchantment Nymph", Made(game));
        Cast(game, Charm());
        Assert.Single(Tokens(game));
        Next(game, P1);
        Cast(game, Charm(), P1);
        Assert.Single(Tokens(game));
        Cast(game, Thing("Flicker", "{W}", "Instant", "Enchantment"));
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Psemilla_makes_none_where_an_enchantment_was_cast_before_her()
    {
        var game = Open();
        Cast(game, Charm());
        Play(game, "Psemilla, Meletian Poet", "{2}{W}");
        Cast(game, Charm());
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(5, false, 1, "5/5", true)]
    [InlineData(4, false, 0, "1/1", false)]
    [InlineData(5, true, 1, "1/1", false)]
    public void Psemilla_rises_in_each_combat_among_five_enchantments(int charms, bool oneLeaves, int waits, string size, bool linked)
    {
        foreach (var whose in new[] { P0, P1 })
        {
            var game = Open();
            var it = Enter(game, "Psemilla, Meletian Poet");
            for (var i = 0; i < charms; i++) Put(game, Charm() with { Name = "Charm" + i }, P0);
            Put(game, Charm(), P1);
            Assert.Equal(waits, Waits(game, Step.BeginCombat, whose));
            if (oneLeaves) game.MoveToZone(game.Find("Charm0").Id, Zone.Graveyard);
            Settle(game);
            Assert.Equal((size, linked), (PT(game, it), Has(game, it, "Lifelink")));
            Next(game, P1);
            Assert.Equal(("1/1", false), (PT(game, it), Has(game, it, "Lifelink")));
        }
    }

    [Fact]
    public void Sidequest_raises_a_Bird_that_grows_with_your_lands()
    {
        var game = Open();
        Play(game, "Sidequest: Raise a Chocobo // Black Chocobo", "{1}{G}");
        Assert.Equal("2/2 Green Creature Bird", Made(game));
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal("2/2 Green Creature Bird", Made(game));
        PlayLand(game, "Forest");
        Assert.Equal("3/2 Green Creature Bird", Made(game));
        Next(game, P1);
        Assert.Equal("2/2 Green Creature Bird", Made(game));
    }

    [Theory]
    [InlineData(4, false, 1, true)]
    [InlineData(3, false, 0, false)]
    [InlineData(4, true, 1, false)]
    public void Sidequest_among_four_Birds_becomes_Black_Chocobo(int birds, bool oneDies, int waits, bool turned)
    {
        var game = Open("Marsh");
        var it = Put(game, "Sidequest: Raise a Chocobo // Black Chocobo");
        var marsh = Put(game, Cards.Basic("Swamp") with { Name = "Marsh", Supertypes = [] }, P0, Zone.Library);
        Settle(game);
        for (var i = 1; i < birds; i++) Mine(game, "Bird" + i, type: "Bird");
        var (bear, theirs) = (Mine(game), Foe(game, type: "Bird"));
        Assert.Equal(0, Waits(game, Step.Main1, P1));
        Assert.Equal(waits, Waits(game, Step.Main1));
        if (oneDies) game.MoveToZone(game.Find("Bird1").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal((turned ? Zone.Battlefield : Zone.Library, turned), (In(game, marsh), Now(game, it).IsCreature));
        if (!turned) return;
        // The land it found has made the Birds grow once.
        Assert.True(Tapped(game, marsh));
        Assert.Equal(("3/2 Green Creature Bird", "3/2", "2/2", "2/2"), (Looks(game, it), PT(game, game.Find("Bird1").Id), PT(game, bear), PT(game, theirs)));
        PlayLand(game, "Forest");
        Assert.Equal(("4/2", "4/2"), (PT(game, it), PT(game, game.Find("Bird1").Id)));
        Next(game, P1);
        Assert.Equal(("2/2", "2/2"), (PT(game, it), PT(game, game.Find("Bird1").Id)));
    }

    [Theory]
    [InlineData(3, false, 1, true)]
    [InlineData(2, false, 0, false)]
    [InlineData(3, true, 1, false)]
    public void Hanweir_Militia_Captain_turns_cultist_among_four(int others, bool oneDies, int waits, bool turned)
    {
        var game = Open();
        var it = Play(game, "Hanweir Militia Captain // Westvale Cult Leader", "{1}{W}");
        Assert.Equal("2/2", PT(game, it));
        for (var i = 0; i < others; i++) Mine(game, "Mine" + i);
        Foe(game);
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (oneDies) game.MoveToZone(game.Find("Mine0").Id, Zone.Graveyard);
        Settle(game);
        Begin(game, Step.End, P1);
        Assert.Equal((turned ? "4/4" : "2/2", ""), (PT(game, it), Made(game)));
        Begin(game, Step.End);
        Assert.Equal(turned ? ("5/5", "1/1 Black White Creature Cleric Human") : ("2/2", ""), (PT(game, it), string.Join(" ", Made(game).Replace("White Black", "Black White"))));
        foreach (var x in game.State.Battlefield.Where(x => x.Card.Name.StartsWith("Mine")).ToList()) game.MoveToZone(x.Id, Zone.Graveyard);
        Begin(game, Step.Upkeep);
        if (turned) Assert.Equal("2/2", PT(game, it));
    }

    static CardDefinition Legend(string name, string cost = "{3}{G}") => Creature(name, cost: cost) with { Supertypes = ["Legendary"] };

    [Theory]
    [InlineData(2, false, true, 1, true)]
    [InlineData(2, false, false, 1, false)]
    [InlineData(1, false, true, 0, false)]
    [InlineData(2, true, true, 1, false)]
    public void Serah_Farron_crystallizes_beside_two_legends(int others, bool oneDies, bool yes, int waits, bool turned)
    {
        var game = Open(yes: yes);
        var it = Play(game, "Serah Farron // Crystallized Serah", "{1}{G}{W}");
        for (var i = 0; i < others; i++) Put(game, Legend("Legend" + i), P0);
        var (mine, theirs) = (Mine(game), Put(game, Legend("Theirs"), P1));
        Assert.Equal(0, Waits(game, Step.BeginCombat, P1));
        Assert.Equal(waits, Waits(game, Step.BeginCombat));
        if (oneDies) game.MoveToZone(game.Find("Legend0").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal((!turned, turned), (Now(game, it).IsCreature, Now(game, it).Types.SetEquals(["Artifact"])));
        Assert.Equal((turned ? "4/4" : "2/2", "2/2", "2/2"), (PT(game, game.State.Battlefield.First(x => x.Card.Name.StartsWith("Legend")).Id), PT(game, mine), PT(game, theirs)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Serah_makes_the_first_legendary_creature_spell_of_a_turn_cheaper_on_either_side(bool turned)
    {
        var game = Open();
        var it = Enter(game, "Serah Farron // Crystallized Serah");
        if (turned) game.Emit(new Transformed(it));
        Assert.Equal(!turned, Now(game, it).IsCreature);
        var (one, two, bear, relic) = (Held(game, Legend("One")), Held(game, Legend("Two")), Held(game, Creature("Bear", cost: "{3}{G}")), Held(game, Thing("Crown", "{3}", "Artifact") with { Supertypes = ["Legendary"] }));
        Assert.Equal((true, false, false), (Castable(game, one, "{1}{G}"), Castable(game, bear, "{1}{G}"), Castable(game, relic, "{1}")));
        As(game, one, null, "{1}{G}");
        Assert.Equal((false, true), (Castable(game, two, "{1}{G}"), Castable(game, two, "{3}{G}")));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Castable(game, two, "{1}{G}"));
    }

    /// <summary>An end step of player 0 with so many tapped creatures besides an untapped one, of which one may be untapped at once.</summary>
    static (Game Game, ObjectId It) Rests(string name, string cost, int tapped, bool oneUntaps, int waits, string wants = "")
    {
        var game = Open(wants);
        var it = Play(game, name, cost);
        var mine = Enumerable.Range(0, tapped).Select(x => Mine(game, "Mine" + x)).ToArray();
        ObjectId[] others = [Foe(game, "Foe0"), Foe(game, "Foe1"), Put(game, Relic, P0), Put(game, "Forest")];
        Tap(game, [.. mine, .. others]);
        Assert.Equal(0, Waits(game, Step.End, P1));
        Assert.Equal(waits, Waits(game, Step.End));
        if (oneUntaps) game.Emit(new Untapped(mine[0]));
        Settle(game);
        return (game, it);
    }

    [Theory]
    [InlineData(2, false, 1, true)]
    [InlineData(1, false, 0, false)]
    [InlineData(2, true, 1, false)]
    public void Sami_builds_a_Robot_while_two_rest(int tapped, bool oneUntaps, int waits, bool good)
    {
        var (game, it) = Rests("Sami, Ship's Engineer", "{2}{R}{W}", tapped, oneUntaps, waits);
        Assert.Equal(("2/4", good ? "2/2 Colorless Artifact Creature Robot" : ""), (PT(game, it), Made(game)));
        if (good) Assert.True(Tokens(game).Single().Tapped);
    }

    [Theory]
    [InlineData(2, false, 1, 22)]
    [InlineData(1, false, 0, 20)]
    [InlineData(2, true, 1, 20)]
    public void Flight_Deck_Coordinator_gains_two_while_two_rest(int tapped, bool oneUntaps, int waits, int life)
    {
        var (game, it) = Rests("Flight-Deck Coordinator", "{2}{W}", tapped, oneUntaps, waits);
        Assert.Equal(("3/3", life), (PT(game, it), Life(game)));
    }

    [Theory]
    [InlineData(2, false, 1, 1)]
    [InlineData(1, false, 0, 0)]
    [InlineData(2, true, 1, 0)]
    public void Dawnstrike_Vanguard_strengthens_the_others_while_two_rest(int tapped, bool oneUntaps, int waits, int counters)
    {
        var (game, it) = Rests("Dawnstrike Vanguard", "{5}{W}", tapped, oneUntaps, waits);
        Assert.Equal(("4/5", true), (PT(game, it), Has(game, it, "Lifelink")));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name.StartsWith("Mine")), x => Assert.Equal(counters, Counters(game, x.Id)));
        Assert.Equal(0, Counters(game, game.Find("Foe0").Id));
    }

    [Theory]
    [InlineData(2, false, 1, "3/4")]
    [InlineData(1, false, 0, "2/3")]
    [InlineData(2, true, 1, "2/3")]
    public void Frontline_War_Rager_grows_while_two_rest(int tapped, bool oneUntaps, int waits, string size)
    {
        var (game, it) = Rests("Frontline War-Rager", "{2}{R}", tapped, oneUntaps, waits);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData(2, false, 1, 1)]
    [InlineData(1, false, 0, 0)]
    [InlineData(2, true, 1, 0)]
    public void Sunstar_Chaplain_strengthens_one_while_two_rest(int tapped, bool oneUntaps, int waits, int counters)
    {
        var (game, it) = Rests("Sunstar Chaplain", "{1}{W}", tapped, oneUntaps, waits, "Foe0|Mine0");
        Assert.Equal(("3/2", counters), (PT(game, it), Counters(game, game.Find("Mine0").Id)));
        if (waits == 1) Assert.Equal("1-1 Mine0|Mine1|Sunstar Chaplain", Offer(game));
    }

    [Fact]
    public void Sunstar_Chaplain_spends_a_counter_to_tap_something()
    {
        var game = Open("Relic|Mine");
        var it = Enter(game, "Sunstar Chaplain");
        var (mine, foe, relic) = (Mine(game), Foe(game), Put(game, Relic, P1));
        Put(game, Charm(), P1);
        Count(game, foe, "+1/+1", 1);
        Assert.False(Offered(game, it, "{2}"));
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{2}");
        Assert.Equal((0, 1, true, false), (Counters(game, mine), Counters(game, foe), Tapped(game, relic), Tapped(game, foe)));
        Assert.Contains("1-1 Foe|Mine|Relic|Sunstar Chaplain", Watched(game).Offers);
    }

    [Theory]
    [InlineData(4, 0, false, 1, true)]
    [InlineData(3, 1, false, 0, false)]
    [InlineData(4, 0, true, 1, false)]
    public void Biovisionary_wins_as_one_of_four(int mine, int theirs, bool oneDies, int waits, bool wins)
    {
        foreach (var whose in new[] { P0, P1 })
        {
            var game = Open("Biovisionary");
            var it = Play(game, "Biovisionary", "{1}{G}{U}");
            Assert.Equal("2/3", PT(game, it));
            // One of them is a copy.
            Cast(game, "Cackling Counterpart");
            for (var i = 2; i < mine; i++) Put(game, "Biovisionary");
            for (var i = 0; i < theirs; i++) Put(game, "Biovisionary", P1);
            Assert.Equal(mine, On(game, "Biovisionary"));
            Assert.Equal(waits == 1 ? 4 : 0, Waits(game, Step.End, whose));
            if (oneDies) game.MoveToZone(it, Zone.Graveyard);
            Settle(game);
            Assert.Equal((wins, wins ? P0 : null), (game.State.Over, game.State.Winner));
        }
    }

    [Fact]
    public void Poppet_Stitcher_makes_decayed_Zombies_for_your_instants_and_sorceries()
    {
        var game = Open();
        Play(game, "Poppet Stitcher // Poppet Factory", "{2}{U}");
        Cast(game, Trick(), P1);
        Cast(game, Relic);
        Assert.Empty(Tokens(game));
        Cast(game, Trick());
        Assert.Equal("2/2 Black Creature Zombie", string.Join(" ", Made(game).Split(' ').Take(4)));
        var zombie = Tokens(game).Single().Id;
        var foe = Foe(game);
        Next(game, P1);
        Assert.Equal("", Swinging(game, foe, zombie));
        Turn(game, P0);
        Fight(game, [zombie]);
        Assert.Equal((18, 0), (Life(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData(3, false, true, 1, true)]
    [InlineData(3, false, false, 1, false)]
    [InlineData(2, false, true, 0, false)]
    [InlineData(3, true, true, 1, false)]
    public void Poppet_Stitcher_becomes_a_Factory_among_three_creature_tokens_and_back(int tokens, bool oneDies, bool yes, int waits, bool turned)
    {
        var game = Open(yes: yes);
        var it = Enter(game, "Poppet Stitcher // Poppet Factory");
        for (var i = 1; i < tokens; i++) Token(game, "Rat");
        Cast(game, Trick());
        Token(game, "Food", kind: "Artifact");
        Token(game, "Rat", P1);
        var zombie = Tokens(game).Single(x => x.Card.Name.Contains("Zombie")).Id;
        Assert.Equal(0, Waits(game, Step.Upkeep, P1));
        Assert.Equal(waits, Waits(game, Step.Upkeep));
        if (oneDies) game.MoveToZone(Tokens(game).First(x => x.Card.Name == "Rat").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal((!turned, turned ? "3/3" : "2/2"), (Now(game, it).IsCreature, PT(game, zombie)));
        if (!turned) return;
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal(("2/2", "1/1"), (PT(game, mine), PT(game, Tokens(game, P1).Single().Id)));
        Count(game, zombie, "+1/+1", 1);
        Assert.Equal(("4/4", 0), (PT(game, zombie), Now(game, zombie).Abilities.Count));
        // It has lost what kept it from blocking.
        Next(game, P1);
        Assert.Equal("Zombie", Swinging(game, foe, zombie));
        Wants(game, yes: false);
        Next(game, P0, Step.Upkeep);
        Assert.False(Now(game, it).IsCreature);
        Wants(game);
        Assert.Equal(1, Waits(game, Step.Upkeep));
        Settle(game);
        Assert.Equal((true, "3/3"), (Now(game, it).IsCreature, PT(game, zombie)));
    }

    [Theory]
    [InlineData(2, 0, false, 1, true)]
    [InlineData(1, 2, false, 0, false)]
    [InlineData(2, 0, true, 1, false)]
    public void Scuttling_Butler_strikes_twice_beside_two_multicolored_permanents(int mine, int theirs, bool oneLeaves, int waits, bool twice)
    {
        var game = Open();
        var it = Play(game, "Scuttling Butler", "{3}");
        for (var i = 0; i < mine; i++) Put(game, Thing("Gold" + i, "{G}{W}", i == 0 ? "Enchantment" : "Creature"), P0);
        for (var i = 0; i < theirs; i++) Put(game, Thing("Gold" + i, "{G}{W}", "Enchantment"), P1);
        Mine(game);
        Assert.Equal(0, Waits(game, Step.BeginCombat, P1));
        Assert.Equal(waits, Waits(game, Step.BeginCombat));
        if (oneLeaves) game.MoveToZone(game.Find("Gold0").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("4/1", twice), (PT(game, it), Twice()));
        Next(game, P1);
        Assert.False(Twice());

        bool Twice() => Now(game, it).Keywords.Any(x => x.StartsWith("Double"));
    }

    // ---- Siblings of what was mended ---------------------------------------------------------------------------

    [Theory]
    [InlineData("Renari, Merchant of Marvels", "{2}", "Dragon", "True,True,False,False")]
    [InlineData("Mai and Zuko", "{2}", "Ally", "True,True,False,False")]
    [InlineData("Gandalf the White", "{2}", "Dragon", "True,False,False,False")]
    public void Flash_for_two_kinds_of_spells_is_for_those_alone(string name, string relic, string type, string castable)
    {
        var game = Open();
        ObjectId[] held = [Held(game, Thing("Relic", relic, "Artifact")), Held(game, Creature("Kin", type: type)), Held(game, Bear), Held(game, Thing("Rite", "{R}", "Sorcery"))];
        Next(game, P1);
        Assert.All(held, x => Assert.False(CanCast(game, x)));
        Enter(game, name);
        Assert.Equal(castable, string.Join(",", held.Select(x => CanCast(game, x))));
    }

    [Theory]
    [InlineData("")]
    [InlineData("gone")]
    public void Scrapshooter_with_its_gift_promised_destroys_even_when_gone(string gone)
    {
        var game = Open("Relic");
        Put(game, Relic, P1);
        var it = Casts(game, "Scrapshooter", "{1}{G}{G}", settle: false);
        ResolveTop(game);
        if (gone != "") game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((0, 1), (On(game, "Relic", P1), Hand(game, P1)));
    }

    [Fact]
    public void Cloudstone_Curio_returns_another_than_the_one_that_entered()
    {
        var game = Open(yes: false);
        Put(game, "Cloudstone Curio");
        var mine = Mine(game);
        Foe(game);
        Put(game, Charm(), P0);
        Settle(game);
        Wants(game, "New|Mine");
        var it = Put(game, Creature("New"), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Hand), (In(game, it), In(game, mine)));
    }

    [Theory]
    [InlineData("Tunnel Ignus")]
    [InlineData("Confounding Conundrum")]
    public void A_second_land_of_theirs_in_a_turn_is_punished_and_not_the_first(string name)
    {
        var game = Open();
        Enter(game, name);
        Put(game, "Forest", P0);
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal((20, 1, 0), (Life(game, P1), On(game, "Plains", P1), Hand(game, P1)));
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal(name == "Tunnel Ignus" ? (17, 2, 0) : (20, 1, 1), (Life(game, P1), On(game, "Plains", P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Spectral Bears")]
    [InlineData("Spectral Force")]
    public void Spectral_beasts_taken_by_another_wake_in_that_players_untap_step(string name)
    {
        var game = Open();
        var it = Enter(game, name);
        Assert.Equal(1, AttackWaits(game, it));
        Settle(game);
        game.Emit(new ControlChanged(it, P1));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Serah_Farron_cast_herself_was_the_first_legendary_creature_spell_of_the_turn()
    {
        var game = Open();
        Play(game, "Serah Farron // Crystallized Serah", "{1}{G}{W}");
        Assert.False(Castable(game, Held(game, Legend("One")), "{1}{G}"));
    }

    [Fact]
    public void Dora_Milaje_Elite_has_mana_for_any_ability()
    {
        var game = Open("Mine");
        Lands(game, 1, "Plains", P1);
        Enter(game, "Dora Milaje Elite");
        Mine(game);
        var equipment = Put(game, "Bonesplitter");
        Assert.False(Offered(game, equipment));
        game.Emit(new Untapped(Tokens(game).Single().Id));
        Assert.True(Offered(game, equipment));
    }

    [Fact]
    public void Thopter_Assembly_gone_meanwhile_leaves_five_Thopters_all_the_same()
    {
        var game = Open();
        var it = Enter(game, "Thopter Assembly");
        Assert.Equal(1, Waits(game, Step.Upkeep));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 5), (In(game, it), Tokens(game).Count));
    }
}
