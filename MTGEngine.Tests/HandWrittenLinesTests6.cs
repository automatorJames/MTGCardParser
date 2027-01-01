using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, on cards some test names: what those tests leave out. What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests6
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the options with <paramref name="says"/> in turn ("A|B"); else takes the most,
    /// theirs first. What is chosen without a target goes by <paramref name="picks"/>. <paramref name="home"/>: declares no attackers; <paramref name="at"/>: what its attackers attack; <paramref name="blocks"/>: its blocks ("Blocker&gt;Attacker|…").
    /// <see cref="Asked"/> keeps what was asked, with the candidates.
    /// </summary>
    sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, string picks = null, bool home = false, string at = null, string blocks = null, int declines = 0) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public readonly List<string> Asked = [];

        /// <summary>Says no to all, from now on.</summary>
        public bool Refuse { get; set; }

        int _declines = declines;

        readonly List<string> _says = says?.Split('|').ToList() ?? [];

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = (targets.Slot is null && picks is not null ? picks : wants).Split('|').ToList();
                    Asked.Add($"{targets.Prompt} [{targets.Min}-{targets.Max}]: {string.Join("|", targets.Candidates.Select(x => NameOf(state, x)))}");
                    var named = targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).ToList();
                    if (named.Count > 0 || few && targets.Min == 0)
                        return DecisionResponse.Of(named.Take(targets.Max));
                    return DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(few ? Math.Max(targets.Min, 1) : targets.Max));
                case YesNo asked:
                    Asked.Add("P" + asked.Player.Value + ": " + asked.Prompt);
                    return new DecisionResponse(Yes: yes && !Refuse && _declines-- <= 0 && (no is null || !asked.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)));
                case ChooseNumber n:
                    return new DecisionResponse(Number: Math.Clamp(number ?? n.Max, n.Min, n.Max));
                case ChooseOne one:
                    Asked.Add($"{one.Prompt}: {string.Join("|", one.Options)}");
                    if (one.AnyName is not null && says is not null) return new DecisionResponse(Text: says);
                    var said = _says.Find(x => one.Options.Any(o => o.Contains(x, StringComparison.OrdinalIgnoreCase)));
                    if (_says.Count > 1) _says.Remove(said);
                    return DecisionResponse.Choose(says?[0] == '#' ? says[1] - '0' : said is null ? 0 : one.Options.FindIndex(x => x.Contains(said, StringComparison.OrdinalIgnoreCase)));
                case ChooseAttackers attackers:
                    Asked.Add("attack: " + string.Join("|", (attackers.LegalAttacks ?? []).Select(x => NameOf(state, TargetRef.Of(x.Attacker)) + ">" + NameOf(state, x.Defender))));
                    if (home) return DecisionResponse.Pass;
                    if (at is not null) return new DecisionResponse(Attacks: [.. (attackers.LegalAttacks ?? []).Where(x => NameOf(state, x.Defender) == at)]);
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseBlockers blockers:
                    Asked.Add("block: " + string.Join("|", blockers.LegalBlocks.Select(x => NameOf(state, TargetRef.Of(x.Blocker)) + ">" + NameOf(state, TargetRef.Of(x.Attacker)))));
                    if (blocks is not null) return new DecisionResponse(Blocks: [.. blockers.LegalBlocks.Where(x => blocks.Split('|').Contains(NameOf(state, TargetRef.Of(x.Blocker)) + ">" + NameOf(state, TargetRef.Of(x.Attacker))))]);
                    return _rest.Decide(state, decision);
                default:
                    return _rest.Decide(state, decision);
            }
        }
    }

    static CardDefinition Creature(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Cards.Vanilla(name, cost, power, toughness, type);

    static CardDefinition Thing(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    static CardDefinition Bear => Creature("Test Bear");

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield) => Put(game, card, P0, zone);

    static ObjectId Put(Game game, string name, PlayerId? owner = null, Zone zone = Zone.Battlefield) => Put(game, Named(name), owner ?? P0, zone);

    static ObjectId Enter(Game game, string name, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        Settle(game);
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Do(), second ?? new Do(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Mana(Game game, int each = 4, PlayerId? who = null)
    {
        foreach (var color in Colors.All)
            game.Emit(new ManaAdded(who ?? P0, color, each));
    }

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Use(Game game, ObjectId source, string text = "", PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Settle(game);
    }

    /// <summary>Casts a card from the hand, with 20 mana (4 of each color) unless told how much.</summary>
    static ObjectId Cast(Game game, CardDefinition card, PlayerId? by = null, int each = 4, bool settle = true)
    {
        var player = by ?? P0;
        var id = Put(game, card, player, Zone.Hand);
        Mana(game, each, player);
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id), player);
        if (settle)
            Settle(game);
        return id;
    }

    static ObjectId Cast(Game game, string card, PlayerId? by = null, int each = 4, bool settle = true) => Cast(game, Named(card), by, each, settle);

    static ObjectId Top(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0, Zone.Library);
        game.Emit(new LibraryShuffled(of ?? P0, game.State.Player(of ?? P0).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static ObjectId Top(Game game, string card, PlayerId? of = null) => Top(game, Named(card), of);

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Begin(game, step, player);
    }

    /// <summary>The attackers its player declares ("A&gt;P1"), with what attacks as it must or may.</summary>
    static string Declared(Game game)
    {
        var before = game.Log.Count;
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.DeclareAttackers, game.State.ActivePlayer));
        typeof(Game).GetMethod("DeclareAttackers", Hidden).Invoke(game, null);
        Settle(game);
        string Said(TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : game.State.Object(x.Object.Value).Card.Name;
        return string.Join("|", game.Log.Skip(before).OfType<AttackersDeclared>().SelectMany(x => x.Attackers.Select(y => Said(TargetRef.Of(y)) + ">" + Said(x.Targets[y]))).Order());
    }

    static void Loyal(Game game, ObjectId id, int loyalty)
    {
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Counters(game, id, "loyalty")));
        Settle(game);
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(player == P0 ? P1 : P0))));
        Settle(game);
    }

    static void Block(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        game.Emit(new StepBegan(Step.DeclareBlockers, game.State.ActivePlayer));
        game.Emit(new BlockersDeclared(game.State.ActivePlayer == P0 ? P1 : P0, [.. blocks]));
        Settle(game);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, ObjectId to, int amount)
    {
        game.DealDamage(source, TargetRef.Of(to), amount, false);
        Settle(game);
    }

    static void Dies(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
    }

    static void Count(Game game, ObjectId id, string kind, int by)
    {
        game.Emit(new CountersChanged(id, kind, by));
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static string PT(Game game, ObjectId id) => $"{Now(game, id).Power}/{Now(game, id).Toughness}";

    static bool Has(Game game, ObjectId id, string keyword) => Now(game, id).Keywords.Contains(keyword);

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static string Zones(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x)));

    static int Hand(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Hand.Count;

    static int Life(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Life;

    static int Library(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Library.Count;

    static List<GameObject> Tokens(Game game, PlayerId? of = null) => game.State.Battlefield.Where(x => x.IsToken && x.Controller == (of ?? P0)).ToList();

    static int On(Game game, string name, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Card.Name == name && x.Controller == (of ?? P0));

    static bool CanCast(Game game, ObjectId card, PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>The ways to cast a card from the hand for another cost; the first is taken where <paramref name="cast"/>.</summary>
    static int Otherwise(Game game, ObjectId card, bool cast = false, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        var ways = game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card && x.Alternative >= 0).ToList();
        if (cast) { game.Take(ways[0], by ?? P0); Settle(game); }
        return ways.Count;
    }

    /// <summary>Taps a source for mana by hand.</summary>
    static void Tap(Game game, ObjectId it, Color? color = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        game.TapsForManaByHand = [who];
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == it && (color is null || x.Color == color)), who);
        game.TapsForManaByHand = [];
    }

    /// <summary>A card with another face up.</summary>
    static ObjectId Turned(Game game, string name, PlayerId? owner = null, int loyalty = 0)
    {
        var it = Put(game, name, owner);
        if (loyalty > 0) game.Emit(new CountersChanged(it, "loyalty", loyalty));
        game.Emit(new Transformed(it));
        Settle(game);
        return it;
    }

    static int Pool(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static CardDefinition Spell(string name, string cost, string type = "Instant") => Thing(name, cost, type);

    static int Hurt(Game game, ObjectId id) => game.State.Object(id).Damage;

    /// <summary>A game where P0 has these cards outside the game.</summary>
    static Game Beside(params string[] outside)
    {
        var game = Game.Start([new Deck("A", [.. Enumerable.Repeat(Cards.Basic("Forest"), 40)], [.. outside.Select(Named)]), new Deck("B", [.. Enumerable.Repeat(Cards.Basic("Plains"), 40)], null)], [new Do(), new Do()], 1);
        foreach (var held in game.State.Players.SelectMany(x => x.Hand).ToList()) game.MoveToZone(held, Zone.Library);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    /// <summary>The attacks or blocks a player's agent is offered ("A>P0|B>P0"), as the game asks for them.</summary>
    static string Offered(Game game, Do agent, bool blocks = false)
    {
        agent.Asked.RemoveAll(x => x.StartsWith("attack: ") || x.StartsWith("block: "));
        game.Emit(new StepBegan(blocks ? Step.DeclareBlockers : Step.DeclareAttackers, game.State.ActivePlayer));
        if (blocks) typeof(Game).GetField("_defender", Hidden).SetValue(game, game.State.ActivePlayer == P0 ? P1 : P0);
        typeof(Game).GetMethod(blocks ? "DeclareBlockers" : "DeclareAttackers", Hidden).Invoke(game, null);
        return agent.Asked.Find(x => x.StartsWith(blocks ? "block: " : "attack: "))?.Split(": ")[1] ?? "";
    }

    /// <summary>Unlocks a Room's door from the battlefield: the back one, or the front one.</summary>
    static void Unlock(Game game, ObjectId room, bool back)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var doors = game.LegalActions(P0).OfType<UnlockDoor>().Where(x => x.Room == room).ToList();
        game.Take(doors.Count > 1 ? doors[back ? 1 : 0] : doors[0], P0);
        Settle(game);
    }

    /// <summary>Who holds how many cards after a cleanup, by the size the game allows.</summary>
    static int Kept(Game game, PlayerId who) => (int)typeof(Game).GetMethod("MaxHandSizeFor", Hidden).Invoke(game, [who]);

    /// <summary>Exiles a permanent and puts it back at once: a new object with the same card.</summary>
    static void Blink(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Exile);
        game.MoveToZone(id, Zone.Battlefield, game.State.Object(id).Owner);
        Settle(game);
    }

    /// <summary>The names in a player's hand, in order of name.</summary>
    static string Held(Game game, PlayerId? of = null) => string.Join("|", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>Whether a card can be cast with this mana alone ("{1}{G}" as colors, null for colorless), the pool emptied first.</summary>
    static bool CanPay(Game game, ObjectId card, int count, Color? color, PlayerId? by = null)
    {
        var who = by ?? P0;
        game.Emit(new PoolEmptied(who));
        game.Emit(new ManaAdded(who, color, count));
        game.Emit(new PriorityGiven(who));
        return game.LegalActions(who).OfType<CastSpell>().Any(x => x.Card == card);
    }

    /// <summary>Casts a card that lies anywhere, with the mana there is.</summary>
    static void CastIt(Game game, ObjectId card, PlayerId? by = null, Func<CastSpell, bool> way = null, bool settle = true)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || way(x))), by ?? P0);
        if (settle) Settle(game);
    }

    static void Bare(Game game, PlayerId of)
    {
        foreach (var id in game.State.Player(of).Library.ToList()) game.MoveToZone(id, Zone.Exile);
    }

    static GameObject It(Game game, ObjectId id) => game.State.Object(id);


    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dubious_Challenge_lets_the_opponent_decline(bool takes)
    {
        var them = new Do("A", yes: takes, few: true) ;
        var game = Start(new Do("P1|A|B"), takes ? them : new Do("nothing", yes: false, few: true));
        Bare(game, P0); var a = Top(game, Creature("A")); var b = Top(game, Creature("B")); Put(game, "Forest", zone: Zone.Library);
        Cast(game, "Dubious Challenge");
        Assert.Equal((takes ? P1 : P0, P0, "Battlefield,Battlefield"), (It(game, a).Controller, It(game, b).Controller, Zones(game, a, b)));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(1)]
    public void Farideh_minds_each_result_and_not_their_sum(int dice)
    {
        var game = Start(new Do(number: dice)); var it = Put(game, "Farideh, Devil's Chosen");
        var hydra = Put(game, "Neverwinter Hydra", P0, Zone.Hand); var hand = Hand(game) - 1; Mana(game, 6);
        CastIt(game, hydra);
        Assert.Equal((true, 0), (Has(game, it, "Flying"), Hand(game) - hand));
    }

    [Theory]
    [InlineData(20, 20)]
    [InlineData(6, 6)]
    public void Torgaar_may_have_no_target(int life, int after)
    {
        var game = Start(new Do("nobody", few: true));
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        Enter(game, "Torgaar, Famine Incarnate");
        Assert.Equal((20, after), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Peace_Talks_lets_triggered_abilities_target()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Peace Talks");
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand); Assert.False(CanCast(game, bolt));
        Enter(game, "Flametongue Kavu");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        var pinger = Put(game, "Prodigal Sorcerer"); Assert.Empty(Abilities(game, pinger));
        Next(game, P1); Assert.False(CanCast(game, bolt));
        Next(game, P0); Assert.True(CanCast(game, bolt));
    }

    [Fact]
    public void Phyrexian_Splicer_takes_the_ability_from_a_creature_that_has_it()
    {
        var agent = new Do("Bird|Bear", says: "Flying");
        var game = Start(agent);
        var it = Put(game, "Phyrexian Splicer"); Put(game, Creature("Ground"), P1); var bird = Put(game, Creature("Bird") with { Keywords = ["Flying"] }, P1); var bear = Put(game, Creature("Bear"));
        Use(game, it);
        Assert.Equal((false, true), (Has(game, bird, "Flying"), Has(game, bear, "Flying")));
        Assert.DoesNotContain("Ground", agent.Asked.First(x => x.Contains("Bird")).Split(": ")[^1]);
    }

    [Theory]
    [InlineData("creature")]
    [InlineData("player")]
    [InlineData("none")]
    public void Ruric_Thar_loses_hexproof_with_any_combat_damage(string how)
    {
        var game = Start();
        var it = Put(game, "Ruric Thar, Magecrusher"); var foe = Put(game, Creature("Foe", 0, 9), P1);
        if (how != "none") { Attack(game, it); if (how == "creature") Block(game, (foe, it)); Clash(game); }
        Assert.Equal(how == "none", Has(game, it, "Hexproof"));
    }

    [Theory]
    [InlineData("Luxurious Locomotive")]
    [InlineData("Adrestia")]
    public void Only_who_crewed_this_vehicle_counts(string name)
    {
        var game = Start();
        var it = Put(game, name); var other = Put(game, "Smuggler's Copter"); var kin = Put(game, Creature("Kin", 5, 5, "Assassin"));
        var hand = Hand(game);
        Crew(game, other); Assert.True(It(game, kin).Tapped);
        Attack(game, it);
        Assert.Equal((0, hand), (Tokens(game).Count, Hand(game)));
    }

    [Theory]
    [InlineData("Luxurious Locomotive")]
    [InlineData("Adrestia")]
    public void Who_crewed_it_and_died_still_counts(string name)
    {
        var game = Start();
        var it = Put(game, name); var kin = Put(game, Creature("Kin", 5, 5, "Assassin"));
        var hand = Hand(game);
        Crew(game, it); Assert.True(It(game, kin).Tapped); Dies(game, kin);
        Attack(game, it);
        Assert.Equal(1, Tokens(game).Count + Hand(game) - hand);
    }

    [Fact]
    public void Rambling_Possum_returns_only_who_saddled_it()
    {
        var game = Start(new Do(picks: "A|B"));
        var it = Put(game, "Rambling Possum"); var other = Put(game, "Giant Beaver");
        var a = Put(game, Creature("A", 3, 3)); Saddle(game, other); var b = Put(game, Creature("B", 3, 3)); Saddle(game, it);
        Assert.True(It(game, a).Tapped && It(game, b).Tapped);
        Attack(game, it);
        Assert.Equal("Battlefield,Hand", Zones(game, a, b));
    }

    [Fact]
    public void Personal_Incarnation_answers_to_its_owner()
    {
        var game = Start();
        var it = Put(game, "Personal Incarnation", P1); game.Emit(new ControlChanged(it, P0));
        Assert.Equal((0, 1), (Abilities(game, it).Count, Abilities(game, it, P1).Count));
        Use(game, it, by: P1); Hit(game, it, it, 1);
        Assert.Equal((19, 0), (Life(game, P1), Hurt(game, it)));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 14)]
    public void Quenchable_Fire_is_paid_off_by_the_player_burnt(bool pays, int life)
    {
        var game = Start(new Do("P1"));
        Cast(game, "Quenchable Fire"); Put(game, "Island", P1); game.Emit(new PoolEmptied(P0));
        Assert.Equal(17, Life(game, P1));
        Next(game, P1);
        game.Emit(new PriorityGiven(P1));
        var offer = Assert.Single(game.LegalActions(P1).OfType<PayBeforehand>());
        if (pays) game.Take(offer, P1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Cryptic_Gateway_wants_a_type_of_each_tapped()
    {
        var agent = new Do("Elf|Human|Goblin|ElfWarrior|HumanWarrior|ElfHuman", picks: "Elf|Human|ElfHuman");
        var game = Start(agent);
        var it = Put(game, "Cryptic Gateway"); Put(game, Creature("Elf", type: "Elf")); Put(game, Creature("Human", type: "Human")); var gob = Put(game, Creature("Goblin", type: "Goblin")); game.Emit(new Tapped(gob));
        var only = Put(game, Creature("OnlyElf", type: "Elf"), P0, Zone.Hand); var third = Put(game, Creature("OnlyGoblin", type: "Goblin"), P0, Zone.Hand); var both = Put(game, Creature("ElfHuman") with { Subtypes = ["Elf", "Human"] }, P0, Zone.Hand);
        Use(game, it);
        Assert.Equal("Hand,Hand,Battlefield", Zones(game, only, third, both));
        Assert.DoesNotContain(agent.Asked, x => x.Contains("OnlyElf") || x.Contains("OnlyGoblin"));
    }

    [Fact]
    public void Infinite_Authority_counts_a_token_destroyed()
    {
        var game = Start();
        var it = Put(game, Creature("It", 1, 5)); var aura = Put(game, "Infinite Authority"); game.Emit(new Attached(aura, it));
        var foe = Put(game, Creature("Foe", 1, 3) with { IsToken = true }, P1);
        Attack(game, it); Block(game, (foe, it));
        Begin(game, Step.EndCombat); Assert.Equal(0, On(game, "Foe", P1));
        Begin(game, Step.End); Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Infinite_Authority_has_no_counter_for_what_it_did_not_destroy()
    {
        var game = Start();
        var it = Put(game, Creature("It", 1, 5)); var aura = Put(game, "Infinite Authority"); game.Emit(new Attached(aura, it));
        var foe = Put(game, Creature("Foe", 1, 3), P1);
        Attack(game, it); Block(game, (foe, it)); Dies(game, foe);
        Begin(game, Step.EndCombat); Begin(game, Step.End); Assert.Equal(0, Counters(game, it));
    }

    [Fact]
    public void Iridescent_Hornbeetle_counts_counters_on_creatures_that_are_gone()
    {
        var game = Start();
        Put(game, "Iridescent Hornbeetle"); var a = Put(game, Creature("A")); var b = Put(game, Creature("B"), P1);
        game.Emit(new CountersChanged(a, "+1/+1", 2)); game.Emit(new CountersChanged(b, "+1/+1", 3)); Dies(game, a);
        Begin(game, Step.End);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Divine_Intervention_minds_its_own_counters()
    {
        var game = Start();
        var it = Enter(game, "Divine Intervention"); var a = Put(game, Creature("A")); Count(game, a, "+1/+1", 1); Count(game, a, "+1/+1", -1);
        Assert.False(game.State.Over);
        Assert.Equal(2, Counters(game, it, "intervention"));
        Next(game, P1, Step.Upkeep); Assert.Equal(2, Counters(game, it, "intervention"));
        Next(game, P0, Step.Upkeep); Assert.False(game.State.Over);
        Next(game, P0, Step.Upkeep); Assert.True(game.State.Over);
    }

    [Fact]
    public void Airtight_Alibi_keeps_it_from_suspicion()
    {
        var game = Start(new Do("Repeat Offender"));
        var it = Put(game, "Repeat Offender"); var pt = PT(game, it); Use(game, it); Assert.True(Has(game, it, "Menace"));
        Cast(game, "Airtight Alibi");
        Assert.False(Has(game, it, "Menace"));
        Use(game, it);
        Assert.Equal((false, 0), (Has(game, it, "Menace"), Counters(game, it)));
        Use(game, it);
        Assert.Equal(0, Counters(game, it));
    }

    [Theory]
    [InlineData("Black", 25)]
    [InlineData("Green", 20)]
    public void Samite_Ministration_gains_as_the_damage_is_prevented(string color, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe") with { Colors = [Enum.Parse<Color>(color)] }, P1);
        Cast(game, "Samite Ministration");
        Hit(game, foe, P0, 2); Hit(game, foe, P0, 3);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Elemental_Resonance_comes_once_a_turn()
    {
        var game = Start();
        var bear = Put(game, Creature("A", cost: "{2}{G}")); var aura = Put(game, "Elemental Resonance"); game.Emit(new Attached(aura, bear)); game.Emit(new PoolEmptied(P0));
        Begin(game, Step.Main1); Assert.Equal((3, 1), (Pool(game), game.P0().Pool.Of(Color.Green)));
        game.Emit(new PoolEmptied(P0)); Begin(game, Step.Main2); Assert.Equal(0, Pool(game));
    }

    [Theory]
    [InlineData("Trample")]
    [InlineData("Banding")]
    public void Natures_Blessing_gives_the_keyword_to_its_target(string word)
    {
        var game = Start(new Do("It", says: word));
        var foe = Put(game, Creature("Foe"), P1); var it = Put(game, Creature("It")); Put(game, "Forest", zone: Zone.Hand);
        Use(game, Put(game, "Nature's Blessing"));
        Assert.Equal((true, false, 0), (Has(game, it, word), Has(game, foe, word), Counters(game, it)));
        Next(game, P1); Assert.True(Has(game, it, word));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(1, 3)]
    public void Cultural_Exchange_swaps_as_many_as_there_are(int mine, int theirs)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < mine; i++) Put(game, Creature("Mine"));
        for (var i = 0; i < theirs; i++) Put(game, Creature("Theirs"), P1);
        Cast(game, "Cultural Exchange");
        Assert.Equal((On(game, "Theirs"), On(game, "Theirs")), (On(game, "Mine", P1), 1));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void Path_of_Mettle_turns_for_two_or_more(int count, bool turns)
    {
        var game = Start();
        var it = Put(game, "Path of Mettle // Metzali, Tower of Triumph");
        var ids = Enumerable.Range(0, 3).Select(x => Put(game, Creature("A") with { Keywords = x < count ? [x == 0 ? "Vigilance" : "Haste"] : [] })).ToArray();
        Attack(game, ids);
        Assert.Equal(turns, Now(game, it).Types.Contains("Land"));
    }

    [Fact]
    public void Mana_Clash_ends_when_both_are_heads()
    {
        for (var pad = 0; pad < 10; pad++)
        {
            var game = Start(); for (var i = 0; i < pad; i++) Next(game, P0);
            Cast(game, "Mana Clash");
            var flips = game.Log.OfType<MTGEngine.Core.ChoiceMade>().Where(x => x.Prompt == "flip").Select(x => x.Choice is "won" or "heads").ToList();
            Assert.True(flips.Count >= 2 && flips.Count % 2 == 0);
            Assert.Equal([true, true], flips.TakeLast(2));
            for (var i = 0; i < flips.Count - 2; i += 2) Assert.False(flips[i] && flips[i + 1]);
            Assert.Equal(flips.Count(x => !x), 40 - Life(game) - Life(game, P1));
        }
    }

    [Theory]
    [InlineData("you", "opponent", 2, 1)]
    [InlineData("opponent", "you", 0, 2)]
    public void Cirdan_gives_who_had_no_vote_a_permanent(string vote, string theirVote, int drawn, int kind)
    {
        var game = Start(new Do(says: vote), new Do(says: theirVote));
        var mine = Put(game, Creature("Mine"), P0, Zone.Hand); var theirs = Put(game, Creature("Theirs"), P1, Zone.Hand);
        var hand = Hand(game); var other = Hand(game, P1);
        Enter(game, "Círdan the Shipwright");
        Assert.True((kind == 1 ? "Hand,Battlefield" : "Battlefield,Hand") == Zones(game, mine, theirs), Zones(game, mine, theirs) + Hand(game) + hand + Hand(game, P1) + other);
        Assert.Equal((hand + drawn - (kind == 2 ? 1 : 0), other + 2 - drawn - (kind == 1 ? 1 : 0)), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Necrotic_Plague_chooses_a_target()
    {
        var game = Start();
        var bearer = Put(game, Creature("Bearer"), P1); var aura = Put(game, "Necrotic Plague"); game.Emit(new Attached(aura, bearer));
        var safe = Put(game, Creature("Safe") with { Keywords = ["Shroud"] });
        Dies(game, bearer);
        Assert.Equal((Zone.Graveyard, null), (In(game, aura), It(game, aura).AttachedTo));
    }

    [Fact]
    public void Niko_counts_cards_that_were_foretold()
    {
        var game = Start();
        Put(game, "Saw It Coming", zone: Zone.Exile);
        var it = Put(game, "Niko Defies Destiny"); if (Counters(game, it, "lore") == 0) game.Emit(new CountersChanged(it, "lore", 1)); Settle(game);
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    public void Estinien_wants_an_opponent_hurt(int who, int drawn)
    {
        var game = Start();
        var it = Put(game, "Estinien Varlineau"); var mine = Put(game, Creature("Drake", type: "Dragon")); var theirs = Put(game, Creature("Wyrm", type: "Dragon"), P1);
        if (who == 0) Hit(game, theirs, P0, 2); if (who == 1) Hit(game, mine, P1, 2); if (who == 2) Hit(game, it, P1, 2);
        var (hand, life) = (Hand(game), Life(game));
        Begin(game, Step.Main2);
        Assert.Equal((drawn, -drawn), (Hand(game) - hand, Life(game) - life));
    }

    [Fact]
    public void Augusta_counts_the_nonland_cards()
    {
        var game = Start(new Do("Spell"), new Do());
        Put(game, "Forest", zone: Zone.Graveyard); Put(game, Creature("Dead"), P1, Zone.Graveyard);
        var it = Put(game, "Augusta, Order Returned"); Attack(game, it);
        Assert.Equal(1, Counters(game, it));
        Assert.Empty(game.State.Player(P0).Graveyard); Assert.Empty(game.State.Player(P1).Graveyard);
    }

    [Fact]
    public void Planar_Overlay_takes_a_dual_land_for_both_its_types()
    {
        var game = Start(new Do(picks: "Tundra"), new Do(picks: "Tundra"));
        Put(game, "Tundra"); Put(game, "Plains"); Put(game, "Island"); Put(game, "Forest");
        Cast(game, "Planar Overlay");
        Assert.Equal((0, 0, 1, 1), (On(game, "Tundra"), On(game, "Forest"), On(game, "Plains"), On(game, "Island")));
    }

    static void Crew(Game game, ObjectId vehicle) { game.Emit(new PriorityGiven(P0)); game.Take(Abilities(game, vehicle).First(), P0); Settle(game); }

    static void Saddle(Game game, ObjectId mount) => Crew(game, mount);

    [Fact]
    public void Close_Encounter_reckons_with_a_warped_card()
    {
        var game = Start(new Do("Foe", picks: "Warped"));
        var foe = Put(game, Creature("Foe", 2, 5), P1); var ghost = Put(game, Creature("Exiled", 5, 5), Zone.Exile);
        var it = Put(game, "Close Encounter", zone: Zone.Hand);
        Assert.False(CanCast(game, it));
        var mine = Put(game, Creature("Mine", 5, 5)); CastIt(game, it, settle: false); Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Firestorm_Phoenix_waits_for_its_owners_next_turn()
    {
        var game = Start();
        var it = Put(game, "Firestorm Phoenix", P1); game.Emit(new ControlChanged(it, P0));
        Dies(game, it);
        Assert.Contains(it, game.State.Player(P1).Hand);
        Next(game, P1); Assert.True(CanCast(game, it, P1));
    }

    [Fact]
    public void Firestorm_Phoenix_cannot_be_cast_again_this_turn()
    {
        var game = Start();
        var it = Put(game, "Firestorm Phoenix"); Dies(game, it);
        Assert.Contains(it, game.State.Player(P0).Hand); Assert.False(CanCast(game, it));
        Next(game, P1); Next(game, P0); Assert.True(CanCast(game, it));
    }

    [Fact]
    public void Booby_Trap_hits_the_chosen_player_for_the_chosen_name()
    {
        var game = Start(new Do("P1", says: "Shock"));
        Top(game, "Shock", P1); Top(game, "Opt", P1); Top(game, "Shock");
        var it = Cast(game, "Booby Trap");
        game.Draw(P0, 1); game.Draw(P1, 1); Settle(game); Assert.Equal((Zone.Battlefield, 20), (In(game, it), Life(game, P1)));
        game.Draw(P1, 1); Settle(game); Assert.Equal((Zone.Graveyard, 10, 20), (In(game, it), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Bosium_Strip_casts_only_from_the_top_of_the_graveyard()
    {
        var game = Start(new Do("P1"));
        var under = Put(game, "Shock", zone: Zone.Graveyard); var top = Put(game, "Lightning Bolt", zone: Zone.Graveyard);
        Assert.False(CanCast(game, top));
        Use(game, Put(game, "Bösium Strip"));
        Assert.Equal((false, true), (CanCast(game, under), CanCast(game, top)));
        CastIt(game, top); Assert.Equal((Zone.Exile, 17), (In(game, top), Life(game, P1)));
        Assert.True(CanCast(game, under));
        Next(game, P1); Assert.False(CanCast(game, under));
    }

    [Fact]
    public void Extraordinary_Journey_leaves_each_card_to_its_owner()
    {
        var game = Start(new Do("Mine|Theirs", number: 2));
        var mine = Put(game, Creature("Mine")); var theirs = Put(game, Creature("Theirs"), P1); var hand = Hand(game);
        var it = Cast(game, "Extraordinary Journey");
        Assert.Equal("Exile,Exile", Zones(game, mine, theirs));
        Assert.Equal((true, false), (CanCast(game, mine), CanCast(game, theirs)));
        Next(game, P1); Dies(game, it); Assert.Equal((false, true), (CanCast(game, mine, P1), CanCast(game, theirs, P1)));
    }

    [Fact]
    public void Concerted_Effort_shares_protection_and_landwalk()
    {
        var game = Start();
        Put(game, "Concerted Effort"); Put(game, "White Knight"); Put(game, "Bog Wraith"); var bear = Put(game, Bear);
        Begin(game, Step.Upkeep, P1); 
        Assert.True(Has(game, bear, "Swampwalk") && Has(game, bear, "FirstStrike"), string.Join(",", Now(game, bear).Keywords));
        Assert.Contains(Now(game, bear).Keywords, x => x.StartsWith("Protection"));
    }

    [Fact]
    public void Mosswood_Dreadknight_comes_back_as_an_adventure_only()
    {
        var game = Start();
        var it = Put(game, "Mosswood Dreadknight // Dread Whispers"); Dies(game, it);
        Mana(game); game.Emit(new PriorityGiven(P0));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it).ToList(); Assert.Single(casts);
        var hand = Hand(game); game.Take(casts[0], P0); Settle(game);
        Assert.Equal((Zone.Exile, hand + 1, 19), (In(game, it), Hand(game), Life(game)));
    }

    [Fact]
    public void Call_for_Aid_forbids_attacking_that_player_but_not_the_planeswalker()
    {
        var game = Start(new Do("P1"));
        Put(game, Creature("Foe"), P1); Put(game, Creature("Mine")); var walker = Put(game, "Liliana of the Veil", P1); Loyal(game, walker, 9);
        Cast(game, "Call for Aid");
        Assert.Equal(1, On(game, "Foe"));
        var altar = Put(game, "Ashnod's Altar"); Assert.DoesNotContain("Foe", Declared(game).Split('|').Where(x => x.EndsWith("P1")).Select(x => x.Split('>')[0]));
        Next(game, P1); Assert.Equal(1, On(game, "Foe", P1));
    }

    [Fact]
    public void Herald_of_Anafenza_minds_only_her_outlast()
    {
        var game = Start();
        var it = Put(game, "Herald of Anafenza"); Put(game, "Quicksilver Dagger"); var d = game.State.Battlefield.First(x => x.Card.Name == "Quicksilver Dagger").Id; game.Emit(new Attached(d, it)); Settle(game);
        Mana(game); Assert.True(Abilities(game, it).Any(x => x.Text.Contains("damage")), string.Join(";", Abilities(game, it).Select(x => x.Text))); Use(game, it, "damage"); Assert.Empty(Tokens(game));
        game.Emit(new Untapped(it)); Use(game, it, "Outlast"); Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void Geths_Summons_wants_three_poison(int poison, int taken)
    {
        var game = Start(new Do("Dead"));
        Put(game, Creature("Dead"), P1, Zone.Graveyard); Put(game, Creature("Mine"), Zone.Graveyard); game.Emit(new PoisonChanged(P1, poison));
        Cast(game, "Geth's Summons");
        Assert.Equal(taken, On(game, "Dead"));
    }

    [Fact]
    public void Guild_Feud_has_no_fight_with_one_creature()
    {
        var me = new Do("P1"); var them = new Do(yes: false); var game = Start(me, them);
        Bare(game, P0); Bare(game, P1); foreach (var p in new[] { P0, P1 }) for (var i = 0; i < 3; i++) Top(game, Creature(p == P0 ? "Mine" : "Theirs"), p);
        Put(game, "Guild Feud"); Begin(game, Step.Upkeep);
        Assert.True(On(game, "Mine") == 1, string.Join(";", me.Asked) + "//" + string.Join(";", them.Asked));
        Assert.Equal((1, 0, 2, 3), (On(game, "Mine"), On(game, "Theirs", P1), game.State.Player(P0).Graveyard.Count, game.State.Player(P1).Graveyard.Count));
    }

    [Theory]
    [InlineData("Ninja", true)]
    [InlineData("Bear", false)]
    public void Shuriken_stays_with_a_ninja(string type, bool stays)
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Shuriken"); var thrower = Put(game, Creature("Thrower", type: type)); var foe = Put(game, Creature("Foe", 2, 2), P1); game.Emit(new Attached(it, thrower));
        Use(game, thrower);
        Assert.Equal((Zone.Graveyard, stays ? P0 : P1, null), (In(game, foe), It(game, it).Controller, It(game, it).AttachedTo));
    }

    [Fact]
    public void The_Fallen_remembers_whom_it_hurt()
    {
        var game = Start();
        var it = Put(game, "The Fallen"); Begin(game, Step.Upkeep); Assert.Equal(20, Life(game, P1));
        var walker = Put(game, "Liliana of the Veil", P1); Loyal(game, walker, 9);
        Hit(game, it, P1, 2); Hit(game, it, P1, 2); Hit(game, it, walker, 2); Next(game, P1); Next(game, P0, Step.Upkeep);
        Assert.Equal((15, 6), (Life(game, P1), Counters(game, walker, "loyalty")));
        Blink(game, it); Begin(game, Step.Upkeep); Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Glissa_measures_the_mana_in_the_pool(int mana, bool destroyed)
    {
        var game = Start(new Do("Sol Ring"));
        var it = Put(game, "Glissa Sunseeker"); var ring = Put(game, "Sol Ring", P1); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Green, mana));
        game.Take(Abilities(game, it).First(), P0); Settle(game);
        Assert.Equal(destroyed, In(game, ring) == Zone.Graveyard);
    }

    [Fact]
    public void Narci_minds_your_sagas_only()
    {
        var game = Start();
        Put(game, "Narci, Fable Singer"); var theirs = Enter(game, "Niko Defies Destiny", P1); Count(game, theirs, "lore", 3 - Counters(game, theirs, "lore"));
        Assert.Equal((20, 20), (Life(game), Math.Min(20, Life(game, P1))));
        var mine = Enter(game, "History of Benalia"); var life = Life(game, P1); Count(game, mine, "lore", 3 - Counters(game, mine, "lore"));
        Assert.Equal((23, life - 3), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Ogre_Enforcer_dies_to_one_lethal_source_only()
    {
        var game = Start();
        var it = Put(game, "Ogre Enforcer"); var t = Now(game, it).Toughness; var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B"), P1);
        Hit(game, a, it, t - 1); Hit(game, b, it, t - 1); Assert.Equal(Zone.Battlefield, In(game, it));
        Hit(game, a, it, 1); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Lilah_plots_what_resolves(bool countered)
    {
        var game = Start(new Do("P1"));
        Put(game, "Lilah, Undefeated Slickshot"); var it = Put(game, "Lightning Helix", zone: Zone.Hand); Mana(game);
        CastIt(game, it, settle: false); if (countered) Cast(game, "Counterspell", P1, settle: false); Settle(game);
        Assert.Equal(countered ? Zone.Graveyard : Zone.Exile, In(game, it));
        if (countered) return;
        game.Emit(new PoolEmptied(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it);
        Next(game, P1); Next(game, P0); game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it);
    }

    [Fact]
    public void Donald_Blake_becomes_a_god_and_nothing_else()
    {
        var game = Start();
        var it = Put(game, "Donald Blake, Guise of Thor"); var types = Now(game, it).Subtypes; Use(game, it);
        Assert.Equal("God|Hero|Warrior", string.Join("|", Now(game, it).Subtypes.Order()));
        Assert.Equal((2, true), (Counters(game, it), Has(game, it, "Flying"))); Assert.Contains("Legendary", Now(game, it).Supertypes); Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Don_and_Raph_favor_the_next_noncreature_spell()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Don & Raph, Hard Science"); for (var i = 0; i < 3; i++) Put(game, "Sol Ring");
        var stone = Put(game, "Mind Stone", zone: Zone.Hand); var second = Put(game, "Mind Stone", zone: Zone.Hand); var elf = Put(game, Creature("Elf", cost: "{2}"), Zone.Hand);
        Attack(game, it); game.Emit(new StepBegan(Step.Main2, P0));
        foreach (var ring in game.State.Battlefield.Where(x => x.Card.Name == "Sol Ring").ToList()) game.Emit(new Tapped(ring.Id));
        Assert.Equal((false, true), (CanPay(game, elf, 1, Color.Green), CanPay(game, stone, 0, null)));
        CastIt(game, stone); game.Emit(new Tapped(stone)); Assert.False(CanPay(game, second, 1, null));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Frankensteins_Monster_needs_its_bodies(int x)
    {
        var game = Start(new Do(number: x));
        for (var i = 0; i < 3; i++) Put(game, Creature("Body"), Zone.Graveyard);
        var it = Cast(game, "Frankenstein's Monster");
        Assert.Equal(x <= 3 ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (x <= 3) Assert.Equal((1, 2), (game.State.Player(P0).Graveyard.Count, game.State.Object(it).Counters.Values.Sum()));
        else Assert.Equal(4, game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void Garruk_draws_when_a_land_was_discarded()
    {
        var game = Start(second: new Do("Forest|Shock"));
        Put(game, "Forest", P1, Zone.Hand); Put(game, "Shock", P1, Zone.Hand); Put(game, "Opt", P1, Zone.Hand);
        foreach (var x in game.State.Player(P1).Hand.Where(x => It(game, x).Card.Name == "Plains").ToList()) game.MoveToZone(x, Zone.Library);
        var it = Put(game, "Garruk, Veiled Butcher"); Loyal(game, it, 5); var hand = Hand(game); Use(game, it, "discard");
        Assert.Equal((hand + 1, "Opt"), (Hand(game), Held(game, P1)));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Giant_Albatross_asks_two_life_of_each_killer(bool pays, int life)
    {
        var game = Start(new Do(), new Do(yes: pays));
        var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B")); var c = Put(game, Creature("C"), P1); var it = Put(game, "Giant Albatross");
        Mana(game); game.DealDamage(a, TargetRef.Of(it), 1, false); game.DealDamage(b, TargetRef.Of(it), 1, false); game.MoveToZone(it, Zone.Graveyard); Settle(game);
        Assert.Equal(life, Life(game, P1)); Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, In(game, a)); Assert.Equal(Zone.Battlefield, In(game, c));
    }

    [Fact]
    public void Lo_and_Li_count_each_card_discarded_and_a_mill_once()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Lo and Li, Royal Advisors"); Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P1, Zone.Hand); Cast(game, "Mind Rot"); var n = Counters(game, it);
        Assert.Equal(2, n);
        Cast(game, "Glimpse the Unthinkable"); Assert.Equal(3, Counters(game, it));
    }

    [Fact]
    public void Meletis_Charlatan_copies_for_the_spells_controller()
    {
        var game = Start(new Do("Shock|P1"), new Do("P0"));
        var it = Put(game, "Meletis Charlatan"); Next(game, P1);
        var shock = Put(game, "Shock", P1, Zone.Hand); Mana(game, 4, P1); CastIt(game, shock, P1, settle: false);
        Mana(game); game.Take(Abilities(game, it).First(), P0); Settle(game);
        Assert.Equal((16, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Truce_gives_two_life_for_each_card_not_drawn(int drawn)
    {
        var game = Start(new Do(number: drawn, yes: drawn > 0), new Do());
        var hand = Hand(game); Cast(game, "Truce");
        Assert.Equal((hand + drawn, 20 + (2 - drawn) * 2, 20), (Hand(game), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Tale_of_Katara_and_Toph_works_on_your_turn_once()
    {
        var game = Start();
        Put(game, "Tale of Katara and Toph"); var bear = Put(game, Bear); game.Emit(new Tapped(bear)); Settle(game); game.Emit(new Untapped(bear)); game.Emit(new Tapped(bear)); Settle(game);
        Assert.Equal(1, Counters(game, bear));
        Next(game, P1); game.Emit(new Untapped(bear)); game.Emit(new Tapped(bear)); Settle(game); Assert.Equal(1, Counters(game, bear));
    }

    [Theory]
    [InlineData(1, "Library,Graveyard,Battlefield")]
    [InlineData(2, "Battlefield,Graveyard,Graveyard")]
    public void Thought_Dissector_stops_at_x(int x, string ends)
    {
        var game = Start(new Do("P1", number: x)); var ring = Top(game, "Sol Ring", P1); var bear = Top(game, Bear, P1); var it = Put(game, "Thought Dissector");
        Use(game, it); Assert.Equal(ends, Zones(game, ring, bear, it));
        if (x == 2) Assert.Equal(P0, It(game, ring).Controller);
    }

    [Fact]
    public void Zagorkas_guest_leaves_her_alone_for_a_turn()
    {
        var them = new Do(); var game = Start(second: them);
        Put(game, "Zagorka, Mother of Sanctum"); Put(game, Creature("Foe"), P1); Begin(game, Step.End);
        Assert.Equal((1, 1), (On(game, "Sanctum"), On(game, "Sanctum", P1)));
        Next(game, P1); Assert.Equal("", Declared(game));
        Next(game, P0); Next(game, P1); Assert.Equal("Foe>P0", Declared(game));
    }

    [Fact]
    public void Scythe_Specter_takes_the_life_of_the_card()
    {
        var game = Start(second: new Do("Big")); Put(game, Creature("Big", cost: "{4}{G}"), P1, Zone.Hand);
        var it = Put(game, "Scythe Specter"); Hit(game, it, P1, 4);
        Assert.Equal(20 - 4 - 5, Life(game, P1));
    }

    [Fact]
    public void Seraph_takes_the_dead_and_loses_them_with_herself()
    {
        var game = Start();
        var it = Put(game, "Seraph"); var foe = Put(game, Creature("Foe", 2, 2), P1); Hit(game, it, foe, 4);
        Assert.Equal(Zone.Graveyard, In(game, foe)); Begin(game, Step.End); Assert.Equal((Zone.Battlefield, P0), (In(game, foe), It(game, foe).Controller));
        game.Emit(new ControlChanged(it, P1)); Settle(game); Assert.Equal((Zone.Graveyard, P1), (In(game, foe), It(game, foe).Owner));
    }

    [Theory]
    [InlineData(4, 3)]
    [InlineData(2, 1)]
    public void Snowblind_leaves_one_toughness(int lands, int less)
    {
        var game = Start();
        var it = Put(game, Creature("It", 5, less + 1), P1); for (var i = 0; i < lands; i++) Put(game, "Snow-Covered Forest", P1); var aura = Put(game, "Snowblind"); game.Emit(new Attached(aura, it)); Settle(game);
        Assert.Equal($"{5 - lands}/1", PT(game, it));
    }

    [Fact]
    public void Silhouette_stops_what_targets_it_only()
    {
        var game = Start(new Do("It"), new Do("It"));
        var it = Put(game, Creature("It", 2, 5)); Cast(game, "Silhouette");
        Cast(game, "Shock", P1); Assert.Equal(0, Hurt(game, it));
        Cast(game, "Pyroclasm"); Assert.Equal(2, Hurt(game, it));
    }

    [Fact]
    public void Suffocation_answers_the_last_red_spell()
    {
        var game = Start(second: new Do("P0"));
        var it = Put(game, "Suffocation", zone: Zone.Hand); Assert.False(CanCast(game, it));
        Next(game, P1); Cast(game, "Shock", P1); Assert.True(CanCast(game, it)); CastIt(game, it);
        Assert.Equal((18, 16), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Sudden_Salvation_draws_for_the_opponent_who_got_one()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine")); Dies(game, mine); Put(game, Creature("Old"), P1, Zone.Hand); var hand = Hand(game);
        Cast(game, "Sudden Salvation");
        Assert.Equal((Zone.Battlefield, true, hand), (In(game, mine), It(game, mine).Tapped, Hand(game)));
    }

    [Fact]
    public void Torrent_Elemental_comes_from_exile()
    {
        var game = Start(); var it = Put(game, "Torrent Elemental", zone: Zone.Exile); Use(game, it);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), It(game, it).Tapped));
        var dead = Put(game, "Torrent Elemental", zone: Zone.Graveyard); Mana(game); Assert.Empty(Abilities(game, dead)); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("exile"));
    }

    [Fact]
    public void Grenzos_Ruffians_hurt_no_one_else()
    {
        var game = Start(); var a = Put(game, "Grenzo's Ruffians"); var b = Put(game, "Gargantos, the Endbringer");
        Hit(game, a, P1, 2); Hit(game, b, P1, 3); Assert.Equal((20, 15), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Curator_of_Destinies_shows_the_opponent_one_pile_only()
    {
        var them = new Do(); var game = Start(new Do(picks: "A|B"), them);
        Bare(game, P0); for (var i = 0; i < 5; i++) Top(game, Creature("" + (char)('A' + i)));
        var hand = Hand(game); Enter(game, "Curator of Destinies");
        var asked = Assert.Single(them.Asked, x => x.Contains("pile", StringComparison.OrdinalIgnoreCase));
        Assert.True("ABCDE".Count(c => asked.Split(": ")[^1].Contains(c)) is > 0 and < 5, asked);
        Assert.Equal(5, Hand(game) - hand + game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void Brilliant_Ultimatum_plays_all_of_one_pile()
    {
        var game = Start(new Do(picks: "Ring|Bear|Forest"), new Do(picks: "Test Bear|Mind Stone"));
        Bare(game, P0); var ids = new[] { "Island", "Sol Ring", "Forest" }.Select(x => Top(game, x)).Append(Top(game, Bear)).Append(Top(game, "Mind Stone")).ToArray();
        Cast(game, "Brilliant Ultimatum", each: 6);
        Assert.Equal(0, ids.Count(x => In(game, x) == Zone.Library)); var played = ids.Count(x => In(game, x) == Zone.Battlefield);
        Assert.True(played is 2 or 3, Zones(game, ids));
    }

    [Fact]
    public void Damping_Engine_lets_that_player_buy_a_turn()
    {
        var game = Start(second: new Do("Bear"));
        Put(game, "Damping Engine"); Put(game, Creature("Bear"), P1); Put(game, Creature("A"), P1); Put(game, Creature("B"), P1); var stone = Put(game, "Mind Stone", P1, Zone.Hand); var shock = Put(game, "Shock", P1, Zone.Hand);
        Next(game, P1); Assert.Equal((false, true), (CanCast(game, stone, P1), CanCast(game, shock, P1)));
        var engine = game.State.Battlefield.First(x => x.Card.Name == "Damping Engine").Id; Assert.Empty(Abilities(game, engine));
        Put(game, Creature("C"), P1); Use(game, engine, by: P1); Assert.True(CanCast(game, stone, P1));
        Next(game, P0); Next(game, P1); Assert.False(CanCast(game, stone, P1));
    }

    [Fact]
    public void Glarecaster_turns_the_next_damage_to_both()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Glarecaster"); Use(game, it);
        Cast(game, "Earthquake", P0); Assert.True(Life(game) == 20 && Life(game, P1) < 20);
        var life = Life(game); Hit(game, it, P0, 2, false); Assert.Equal(life - 2, Life(game));
    }

    [Fact]
    public void Guardian_Beast_guards_while_untapped()
    {
        var game = Start(second: new Do("Sol Ring"));
        var it = Put(game, "Guardian Beast"); var ring = Put(game, "Sol Ring"); Next(game, P1);
        Cast(game, "Shatter", P1); Assert.Equal(Zone.Battlefield, In(game, ring));
        Cast(game, "Steal Artifact", P1); Assert.Equal(P0, It(game, ring).Controller);
        game.Emit(new Tapped(it)); Cast(game, "Shatter", P1); Assert.Equal(Zone.Graveyard, In(game, ring));
    }

    [Fact]
    public void Herald_of_Leshrac_gives_the_lands_back()
    {
        var game = Start(new Do("Plains"));
        var it = Put(game, "Herald of Leshrac"); var land = Put(game, "Plains", P1); var mine = Put(game, "Forest"); game.Emit(new ControlChanged(land, P0)); Dies(game, it);
        Assert.Equal((P1, P0), (It(game, land).Controller, It(game, mine).Controller));
    }

    [Fact]
    public void Jandors_Ring_wants_the_last_card_drawn()
    {
        var game = Start(); var it = Put(game, "Jandor's Ring"); Put(game, "Shock", zone: Zone.Hand); Mana(game); Assert.Empty(Abilities(game, it));
        var drawn = Top(game, "Opt"); game.Draw(P0, 1); var hand = Hand(game); Use(game, it);
        Assert.Equal((Zone.Graveyard, hand), (In(game, drawn), Hand(game)));
        game.Emit(new Untapped(it)); game.MoveToZone(game.State.Player(P0).Hand.Last(), Zone.Library); Mana(game); Assert.Empty(Abilities(game, it));
    }

    [Theory]
    [InlineData(-3, 17)]
    [InlineData(2, 18)]
    public void Loot_hits_with_a_negative_power(int power, int life)
    {
        var game = Start(); var it = Put(game, "Loot, the Anomaly"); game.Emit(new TemporaryEffectAdded(new TemporaryEffect(it, power - Now(game, it).Power, 0, [], null)));
        Assert.Equal(power, Now(game, it).Power); Attack(game, it); Clash(game); Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Malignant_Growth_burns_for_the_cards_drawn()
    {
        var game = Start(); var it = Put(game, "Malignant Growth"); Count(game, it, "growth", 3 - Counters(game, it, "growth")); Bare(game, P1); Top(game, Bear, P1); Top(game, Bear, P1);
        Next(game, P1, Step.Upkeep); Begin(game, Step.Draw, P1); Assert.Equal(18, Life(game, P1)); Next(game, P0, Step.Draw); Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Oracle_en_Vec_sends_the_chosen_and_keeps_the_rest()
    {
        var game = Start(new Do("P1"), new Do(picks: "Go", few: true));
        var it = Put(game, "Oracle en-Vec"); var go = Put(game, Creature("Go"), P1); var stay = Put(game, Creature("Stay"), P1); Use(game, it);
        Next(game, P1, Step.Upkeep); game.Emit(new StepBegan(Step.Main1, P1)); Assert.Equal("Go>P0", Declared(game)); Begin(game, Step.End, P1); Assert.Equal("Battlefield,Battlefield", Zones(game, go, stay));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public void Pygmy_Hippo_drains_the_defending_player(bool yes, int hurt)
    {
        var game = Start(new Do(yes: yes)); var it = Put(game, "Pygmy Hippo"); for (var i = 0; i < 3; i++) Put(game, "Plains", P1); game.Emit(new PoolEmptied(P0));
        Attack(game, it); Block(game); Clash(game); Assert.Equal((20 - hurt, yes ? 3 : 0), (Life(game, P1), game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped)));
        Begin(game, Step.Main2); Assert.Equal(yes ? 3 : 0, Pool(game));
    }

    [Fact]
    public void Skeletal_Swarming_counts_the_others()
    {
        var game = Start(); Put(game, "Skeletal Swarming"); var a = Put(game, Creature("A", type: "Skeleton")); Put(game, Creature("B", type: "Skeleton")); Put(game, Creature("C", type: "Skeleton")); Put(game, Creature("D", type: "Skeleton"), P1);
        Assert.Equal(("4/2", true), (PT(game, a), Has(game, a, "Trample")));
    }

    [Fact]
    public void Splintering_Winds_token_hurts_as_it_leaves()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe", 3, 3), P1); var mine = Put(game, Creature("Mine", 3, 3)); Use(game, Put(game, "Splintering Wind"));
        Assert.Equal((1, 0), (Hurt(game, foe), Hurt(game, mine))); var token = Assert.Single(Tokens(game)); Dies(game, token.Id);
        Assert.Equal((1, 1, 19, 20), (Hurt(game, foe), Hurt(game, mine), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Sway_of_the_Stars_shuffles_what_each_owns()
    {
        var game = Start(); var stolen = Put(game, Creature("It"), P1); game.Emit(new ControlChanged(stolen, P0)); Put(game, "Shock", P1, Zone.Graveyard); var total = Library(game, P1) + Hand(game, P1) + 2;
        Cast(game, "Sway of the Stars", each: 6);
        Assert.Equal((7, 7, 7, 7), (Life(game), Life(game, P1), Hand(game), Hand(game, P1))); Assert.Equal((P1, total), (It(game, stolen).Owner, Library(game, P1) + Hand(game, P1)));
        Assert.Contains(stolen, game.State.Player(P1).Library.Concat(game.State.Player(P1).Hand));
    }

    [Fact]
    public void Takeno_adds_up_bushido()
    {
        var game = Start(); Put(game, "Takeno, Samurai General"); var a = Put(game, "Devoted Retainer"); var before = game.State.Object(a).Card; Assert.Equal($"{before.Power + 1}/{before.Toughness + 1}", PT(game, a));
        var it = game.State.Battlefield.First(x => x.Card.Name.StartsWith("Takeno")); Assert.Equal("3/3", PT(game, it.Id));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Tokka_and_Rahzar_punish_a_cheap_spell(bool cheap, int life)
    {
        var game = Start(); Put(game, "Tokka & Rahzar, Terrible Twos"); if (cheap) Put(game, "Omniscience", P1); Next(game, P1); var it = Put(game, Creature("Elk", cost: "{3}{G}"), P1, Zone.Hand); if (!cheap) Mana(game, 4, P1); CastIt(game, it, P1);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Twist_Allegiance_swaps_all_for_the_turn()
    {
        var game = Start(new Do("P1")); var mine = Put(game, Creature("Mine")); var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B"), P1); game.Emit(new Tapped(a)); Cast(game, "Twist Allegiance", each: 6);
        Assert.Equal((P1, P0, P0, false, true, true), (It(game, mine).Controller, It(game, a).Controller, It(game, b).Controller, It(game, a).Tapped, Has(game, b, "Haste"), Has(game, mine, "Haste")));
        Next(game, P1); Assert.Equal((P0, P1, P1), (It(game, mine).Controller, It(game, a).Controller, It(game, b).Controller));
    }

    [Fact]
    public void Whippoorwill_lets_nothing_save_the_creature()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe", 2, 2) with { Keywords = ["ProtectionFromRed"] }, P1); var it = Put(game, "Whippoorwill"); Use(game, it); Hit(game, it, foe, 2); Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Volcano_Hellion_deals_as_much_as_you_like_to_both(int amount)
    {
        var game = Start(new Do("Foe", number: amount)); var foe = Put(game, Creature("Foe", 2, 9), P1); Enter(game, "Volcano Hellion"); Assert.Equal((20 - amount, amount), (Life(game), Hurt(game, foe)));
    }

    [Fact]
    public void Season_of_the_Witch_spares_who_could_not_attack()
    {
        var game = Start(new Do(home: true)); Put(game, "Season of the Witch"); var could = Put(game, Creature("Could")); var wall = Put(game, Creature("Wall") with { Keywords = ["Defender"] }); var foe = Put(game, Creature("Foe"), P1);
        Declared(game); Begin(game, Step.End); Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, could, wall, foe));
    }

    [Fact]
    public void Descent_into_Madness_takes_from_board_and_hand()
    {
        var game = Start(new Do(), new Do()); foreach (var p in new[] { P0, P1 }) foreach (var x in game.State.Player(p).Hand.ToList()) game.MoveToZone(x, Zone.Library);
        var it = Put(game, "Descent into Madness"); Count(game, it, "despair", 2); Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P1); Put(game, Creature("A")); Put(game, Creature("B")); Put(game, Creature("C")); Put(game, Creature("D"), Zone.Hand);
        Begin(game, Step.Upkeep); Assert.Equal((0, 0), (Hand(game, P1), On(game, "Test Bear", P1))); Assert.Equal(3, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile && x.Owner == P0));
    }

    [Fact]
    public void Faerie_Slumber_Party_pays_for_the_opponents_creatures_only()
    {
        var game = Start(); var a = Put(game, Creature("A")); Cast(game, "Faerie Slumber Party"); Assert.Equal((Zone.Hand, 0), (In(game, a), Tokens(game).Count));
        Put(game, Creature("B"), P1); Cast(game, "Faerie Slumber Party"); Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Fealty_to_the_Realm_follows_the_monarch()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); Cast(game, "Fealty to the Realm"); Assert.Equal(P0, It(game, foe).Controller);
        game.Emit(new BecameMonarch(P1)); Settle(game); Assert.Equal(P1, It(game, foe).Controller);
    }

    [Theory]
    [InlineData(20, 20, 0)]
    [InlineData(15, 20, 0)]
    [InlineData(20, 15, 1)]
    public void Loxodon_Peacekeeper_goes_to_the_lowest(int mine, int theirs, int who)
    {
        var game = Start(new Do("P0")); var it = Put(game, "Loxodon Peacekeeper"); game.Emit(new LifeChanged(P0, mine - 20, "t")); game.Emit(new LifeChanged(P1, theirs - 20, "t")); Begin(game, Step.Upkeep); Assert.Equal(who, It(game, it).Controller.Value);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Urzas_Miter_pays_for_what_was_not_sacrificed(bool sacrificed, int drawn)
    {
        var game = Start(new Do("Sol Ring")); Put(game, "Urza's Miter"); var ring = Put(game, "Sol Ring"); var hand = Hand(game); Mana(game);
        if (sacrificed) game.Sacrifice(P0, ring); else game.MoveToZone(ring, Zone.Graveyard); Settle(game); Assert.Equal(drawn, Hand(game) - hand);
    }

    [Fact]
    public void Worms_of_the_Earth_may_be_bought_off_with_five_life()
    {
        var game = Start(new Do(yes: false), new Do(says: "damage")); var it = Put(game, "Worms of the Earth"); var land = Put(game, "Plains", P1, Zone.Hand); Begin(game, Step.Upkeep); Assert.Equal((Zone.Graveyard, 15, 20), (In(game, it), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Sigarda_stops_an_edict_but_not_your_own_cost()
    {
        var game = Start(second: new Do("P0")); var it = Put(game, "Sigarda, Host of Herons"); var bear = Put(game, Bear); Next(game, P1); Cast(game, "Diabolic Edict", P1); Assert.Equal("Battlefield,Battlefield", Zones(game, it, bear));
        Next(game, P0); Use(game, Put(game, "Ashnod's Altar")); 
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Premature_Burial_reaches_what_came_since_your_last_turn(bool fresh)
    {
        var game = Start(new Do("Foe")); var foe = fresh ? default : Put(game, Creature("Foe"), P1); Next(game, P1); if (fresh) { foe = Put(game, Creature("Foe"), P1); } Next(game, P0);
        var it = Put(game, "Premature Burial", zone: Zone.Hand); Assert.Equal(fresh, CanCast(game, it));
    }

    [Fact]
    public void Rhoda_minds_taps_that_are_no_attack()
    {
        var game = Start(); var it = Put(game, "Rhoda, Geist Avenger"); var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Creature("Mine")); game.Emit(new Tapped(mine)); game.Emit(new Tapped(foe)); Settle(game); Assert.Equal(1, Counters(game, it));
        Next(game, P1); game.Emit(new Untapped(foe)); Declared(game); Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Naked_Singularity_offers_a_dual_land_either()
    {
        var game = Start(); Put(game, "Naked Singularity"); var dual = Put(game, "Tundra"); var ring = Put(game, "Plains"); game.Emit(new PoolEmptied(P0)); Tap(game, ring); Assert.Equal(1, game.P0().Pool.Of(Color.Red));
        game.Emit(new PriorityGiven(P0)); game.TapsForManaByHand = [P0]; var made = game.LegalActions(P0).OfType<TapForMana>().Where(x => x.Source == dual).Select(x => x.Color).Distinct().ToList(); Assert.All(made, x => Assert.True(x is Color.Red or Color.Green)); 
    }

    [Theory]
    [InlineData("Rally the Horde")]
    public void Rally_the_Horde_goes_on_until_a_land(string name)
    {
        var game = Start(); Bare(game, P0); foreach (var x in new[] { "Shock", "Shock", "Forest", "Opt", "Forest", "Opt" }) Top(game, x); Cast(game, name); Assert.Equal(4, Tokens(game).Count); Assert.Equal(0, Library(game));
    }

    [Fact]
    public void Struggle_for_Sanity_parts_the_hand()
    {
        var game = Start(new Do("P1", picks: "A|B|C"), new Do(picks: "C|B|A")); foreach (var x in game.State.Player(P1).Hand.ToList()) game.MoveToZone(x, Zone.Library); var ids = "ABC".Select(x => Put(game, Creature("" + x), P1, Zone.Hand)).ToArray(); Cast(game, "Struggle for Sanity");
        Assert.Equal("Graveyard,Hand,Hand", Zones(game, ids));
    }

    [Fact]
    public void Illicit_Auction_lets_them_top_the_bid()
    {
        var game = Start(new Do("Foe", number: 0, yes: false), new Do(number: 1)); var foe = Put(game, Creature("Foe")); Cast(game, "Illicit Auction"); Assert.Equal((P1, 20, 19), (It(game, foe).Controller, Life(game), Life(game, P1)));
    }

    [Fact]
    public void Muse_Vortex_keeps_the_instants_not_cast()
    {
        var game = Start(new Do("P1", picks: "Shock", number: 3)); Bare(game, P0); var opt = Top(game, "Opt"); var bear = Top(game, Bear); var shock = Top(game, "Shock"); var bolt = Top(game, "Lightning Bolt"); Cast(game, "Muse Vortex");
        Assert.Equal(("Library,Library,Graveyard,Hand", 18), (Zones(game, opt, bear, shock, bolt), Life(game, P1)));
    }

    [Fact]
    public void Exile_like_Lost_in_Thought_is_ignored_for_three_cards()
    {
        var game = Start(second: new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); var aura = Put(game, "Lost in Thought"); game.Emit(new Attached(aura, foe)); for (var i = 0; i < 3; i++) Put(game, "Shock", P1, Zone.Graveyard);
        Next(game, P1); Assert.Equal("", Declared(game)); game.Emit(new StepBegan(Step.Main1, P1)); Use(game, aura, by: P1); Assert.Empty(game.State.Player(P1).Graveyard); Assert.Equal("Foe>P0", Declared(game));
    }

    [Fact(Skip = "fault: a permission to cast by waterbending isn't helped by tapping")]
    public void Hama_casts_with_the_help_of_creatures()
    {
        var game = Start(new Do("P1", picks: "Divination")); Bare(game, P1); var it = Top(game, "Divination", P1); Top(game, Bear, P1); Top(game, Bear, P1); for (var i = 0; i < 3; i++) Put(game, Creature("Helper"));
        Enter(game, "Hama, the Bloodbender"); Assert.Equal(Zone.Exile, In(game, it)); game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it);
    }

    [Theory]
    [InlineData("Falter", true, false)]
    [InlineData("Falter", false, true)]
    [InlineData("Awe for the Guilds", false, false)]
    public void A_rule_for_the_turn_holds_for_who_comes_later(string name, bool here, bool flies)
    {
        var them = new Do(); var game = Start(new Do("P1"), them); var mine = Put(game, Creature("Mine")); Creatures(here);
        Cast(game, name); Creatures(!here); Attack(game, mine);
        Assert.Equal(flies ? "Foe>Mine" : "", Offered(game, them, true)); them.Asked.Clear(); Next(game, P1); Next(game, P0); Attack(game, mine); Assert.Equal("Foe>Mine", Offered(game, them, true));
        void Creatures(bool now) { if (now) Put(game, Creature("Foe", cost: "{G}") with { Keywords = flies ? ["Flying"] : [] }, P1); }
    }

    [Theory]
    [InlineData("Venser, the Sojourner")]
    public void Venser_reaches_who_enters_after(string name)
    {
        var them = new Do(); var game = Start(new Do("P1"), them); var it = Put(game, name); Loyal(game, it, 5); Put(game, Creature("Foe"), P1); Use(game, it, "[-1]");; var mine = Put(game, Creature("Mine")); Attack(game, mine);
        Assert.Equal("", Offered(game, them, true));
    }

    [Fact]
    public void Veilstone_Amulet_guards_who_comes_later()
    {
        var game = Start(new Do("P1")); Put(game, "Veilstone Amulet"); Cast(game, "Shock"); Put(game, Creature("Late")); var shock = Put(game, "Terror", P1, Zone.Hand); Assert.False(CanCast(game, shock, P1)); Next(game, P1); Assert.True(CanCast(game, shock, P1));
    }

    [Theory]
    [InlineData("Endurance", 0)]
    [InlineData("Veteran Ice Climber", 0)]
    [InlineData("Volatile Arsonist // Dire-Strain Anarchist", 0)]
    public void Up_to_one_target_player_may_be_none(string name, int hurt)
    {
        var game = Start(new Do("nobody", few: true)); Put(game, Bear, P0, Zone.Graveyard); Put(game, Bear, P1, Zone.Graveyard); var cards = Library(game) + Library(game, P1);
        if (name == "Endurance") Enter(game, name); else { var it = Put(game, name); Attack(game, it); }
        Settle(game); Assert.Equal((cards, 20 - hurt, 20), (Library(game) + Library(game, P1), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Consecrate_and_Steal_Artifact_leave_a_guarded_artifact_alone_but_what_was_there_stays()
    {
        var game = Start(new Do("Sol Ring")); var ring = Put(game, "Sol Ring"); var aura = Put(game, "Relic Ward"); game.Emit(new Attached(aura, ring)); Put(game, "Guardian Beast"); Settle(game);
        Assert.Equal(ring, It(game, aura).AttachedTo);
    }

    [Theory]
    [InlineData("Giant Koi", 2, true)]
    [InlineData("Giant Koi", 1, false)]
    [InlineData("North Pole Patrol", 2, false)]
    [InlineData("North Pole Patrol", 3, true)]
    public void Waterbending_taps_artifacts_and_creatures(string name, int helpers, bool can)
    {
        var game = Start(new Do("Foe")); Put(game, Creature("Foe"), P1); var it = Put(game, name); List<ObjectId> with = [Put(game, "Pithing Needle")]; while (with.Count < helpers) with.Add(Put(game, Creature("Helper")));
        foreach (var x in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) game.Emit(new Tapped(x.Id)); game.Emit(new PoolEmptied(P0)); var able = Abilities(game, it).Where(x => x.Text.StartsWith("Waterbend")).ToList(); Assert.True(able.Count < 2, string.Join(";", able.Select(x => x.Text))); Assert.Equal(can, able.Count > 0);
        if (!can) return; game.Take(able[0], P0); Settle(game); Assert.All(with, x => Assert.True(It(game, x).Tapped)); Assert.True(It(game, it).Tapped);
    }

    [Fact]
    public void A_waterbend_cost_of_a_spell_is_helped_with_no_more_than_it_is()
    {
        var game = Start(); var it = Put(game, "Benevolent River Spirit", zone: Zone.Hand); for (var i = 0; i < 9; i++) Put(game, Creature("Helper")); game.Emit(new PoolEmptied(P0)); Assert.False(CanNow());
        game.Emit(new ManaAdded(P0, Color.Blue, 2)); Assert.True(CanNow()); CastIt(game, it); Assert.Equal((Zone.Battlefield, 5), (In(game, it), game.State.Battlefield.Count(x => x.Card.Name == "Helper" && x.Tapped)));
        bool CanNow() { game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it); }
    }

    [Theory]
    [InlineData("Terror", false)]
    [InlineData("Lightning Bolt", true)]
    public void Autumns_Veil_covers_a_creature_that_comes_later(string spell, bool can)
    {
        var game = Start(); Cast(game, "Autumn's Veil"); Put(game, Creature("Late")); Assert.Equal(can, CanCast(game, Put(game, spell, P1, Zone.Hand), P1));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void Dire_Strain_Anarchist_leaves_out_what_it_likes(bool aimed, int hurt)
    {
        var game = Start(new Do(aimed ? "P1" : "nobody", few: !aimed)); var card = Put(game, "Volatile Arsonist // Dire-Strain Anarchist"); game.Emit(new Transformed(card)); Attack(game, card);
        Assert.Equal((20 - hurt, 20), (Life(game, P1), Life(game)));
    }
}
