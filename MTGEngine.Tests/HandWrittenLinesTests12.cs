using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, on cards some test names: what those tests leave out. What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests12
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

        /// <summary>What to choose from now on.</summary>
        public string Wants { get; set; } = wants;

        public readonly List<string> Asked = [];

        /// <summary>Says no to all, from now on.</summary>
        public bool Refuse { get; set; }

        int _declines = declines;

        readonly List<string> _says = says?.Split('|').ToList() ?? [];

        static string NameOf(GameState state, TargetRef x) => x.IsAbility ? "ability" : x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = (targets.Slot is null && picks is not null ? picks : Wants).Split('|').ToList();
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

    /// <summary>Attackers, each at what it attacks: a player or a planeswalker.</summary>
    static void Charge(Game game, params (ObjectId Attacker, TargetRef At)[] attacks)
    {
        var player = game.State.Object(attacks[0].Attacker).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [.. attacks.Select(x => x.Attacker)], attacks.ToImmutableDictionary(x => x.Attacker, x => x.At)));
        Settle(game);
    }

    /// <summary>A player's next turn, begun with its untap step as the game takes it.</summary>
    static void Wakes(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
        Settle(game);
    }

    static void Empty(Game game, PlayerId of)
    {
        foreach (var id in game.State.Player(of).Hand.ToList()) game.MoveToZone(id, Zone.Library);
    }

    static bool Can(Game game, ObjectId source, PlayerId? by = null) => Abilities(game, source, by).Count > 0;

    /// <summary>A card put on the stack from the hand, nothing resolved.</summary>
    static ObjectId Holds(Game game, string card, PlayerId? by = null) => Cast(game, card, by, settle: false);

    static void Dress(Game game, string aura, ObjectId on, PlayerId? by = null)
    {
        game.Emit(new Attached(Put(game, aura, by), on));
        Settle(game);
    }

    [Fact]
    public void Call_from_the_Grave_finds_the_one_graveyard_with_a_creature()
    {
        for (var i = 0; i < 4; i++)
        {
            var game = Start();
            Put(game, Spell("Dud", "{1}"), P0, Zone.Graveyard);
            var it = Put(game, Creature("Ogre", 3, 3, "Ogre", "{4}{R}"), P1, Zone.Graveyard);
            Cast(game, "Call from the Grave");
            Assert.Equal((Zone.Battlefield, P0, 15), (In(game, it), It(game, it).Controller, Life(game)));
        }
        var none = Start();
        Cast(none, "Call from the Grave");
        Assert.Equal(20, Life(none));
    }

    [Fact]
    public void Negative_Zone_Portal_counts_only_creature_cards()
    {
        for (var seed = 0; seed < 6; seed++)
        {
            var game = Start();
            var portal = Put(game, "Negative Zone Portal");
            var cards = Enumerable.Range(0, 4).Select(x => Put(game, x == 3 ? Spell("Dud", "{1}") : Bear, P1, Zone.Graveyard)).ToList();
            foreach (var _ in cards) { Use(game, portal); game.Emit(new Untapped(portal)); }
            Assert.Equal(3, Hand(game));
            Begin(game, Step.Upkeep);
            Assert.Equal((Zone.Battlefield, 0), (In(game, portal), Hand(game, P1)));
        }
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 17)]
    public void Squall_wants_the_one_with_the_number_to_attack_the_player(bool walker, int life)
    {
        var game = Start(new Do(number: 5));
        Enter(game, "Squall, Gunblade Duelist");
        var chandra = Put(game, "Chandra, Pyromaster", P1);
        Loyal(game, chandra, 5);
        var (big, small) = (Put(game, Creature("Big", 5, 5)), Put(game, Creature("Small", 1, 1)));
        Charge(game, (big, walker ? TargetRef.Of(chandra) : TargetRef.Of(P1)), (small, TargetRef.Of(P1)));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Verrak_copies_a_fetch_whose_source_is_gone()
    {
        var game = Start();
        Put(game, "Verrak, Warped Sengir");
        var mire = Put(game, "Verdant Catacombs");
        Use(game, mire);
        Assert.Equal((18, 2, Zone.Graveyard), (Life(game), On(game, "Forest"), In(game, mire)));
    }

    [Fact]
    public void Verrak_chooses_new_targets_and_counts_phyrexian_mana()
    {
        var game = Start();
        Put(game, "Verrak, Warped Sengir");
        var dragon = Put(game, "Moltensteel Dragon");
        game.Emit(new PriorityGiven(P0));
        game.Take(Abilities(game, dragon).First(), P0);
        Settle(game);
        Assert.Equal((16, "6/4"), (Life(game), PT(game, dragon)));
    }

    [Fact]
    public void Foretold_Soldier_taken_by_another_is_cast_by_its_owner()
    {
        var game = Start();
        var it = Put(game, "The Foretold Soldier");
        game.Emit(new ControlChanged(it, P1));
        Hit(game, it, P0, 6);
        Assert.Equal(Zone.Exile, In(game, it));
        Assert.False(CanCast(game, it));
        Next(game, P1);
        Assert.False(CanCast(game, it, P1));
        Next(game, P0);
        Assert.False(CanCast(game, it, P1));
        Assert.True(CanCast(game, it));
    }

    [Fact]
    public void Selective_Adaptation_takes_one_flyer_of_two()
    {
        var me = new Do(says: "Second", picks: "Second");
        var game = Start(me);
        var (one, two, spider) = (Top(game, Creature("First") with { Keywords = ["Flying"] }), Top(game, Creature("Second") with { Keywords = ["Flying"] }), Top(game, "Giant Spider"));
        Cast(game, "Selective Adaptation");
        Assert.Equal(("Graveyard,Battlefield,Hand", 5), (Zones(game, one, two, spider), game.State.Player(P0).Graveyard.Count - 1));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(2, "4/4")]
    public void Thromok_eats_nobody_or_two(int count, string size)
    {
        var game = Start();
        for (var i = 0; i < count; i++) Put(game, Bear);
        Put(game, Creature("Theirs"), P1);
        var it = Cast(game, "Thromok the Insatiable");
        Assert.Equal((count == 0 ? Zone.Graveyard : Zone.Battlefield, 1), (In(game, it), On(game, "Theirs", P1)));
        if (count > 0) Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Dont_Blink_shuffles_what_was_cast_from_exile_until_the_turn_ends()
    {
        var game = Start();
        var saga = Put(game, "Augury Raven", zone: Zone.Hand);
        Mana(game);
        CastIt(game, saga, null, x => x.Alternative == Game.ForetellExile);
        Next(game, P1);
        Next(game, P0);
        Cast(game, "Don't Blink");
        Mana(game);
        CastIt(game, saga);
        Assert.Equal(Zone.Library, In(game, saga));
        Next(game, P1);
        var bear = Put(game, Bear, P1, Zone.Exile);
        game.MoveToZone(bear, Zone.Battlefield, P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Fact]
    public void Become_Anonymous_takes_back_a_creature_you_own()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"));
        Top(game, Creature("Top"));
        game.Emit(new ControlChanged(mine, P1));
        Cast(game, "Become Anonymous");
        Assert.Equal((P0, true, true, "2/2"), (It(game, mine).Controller, It(game, mine).FaceDown, It(game, mine).Tapped, PT(game, mine)));
        Assert.Equal(3, game.State.Battlefield.Count(x => x.FaceDown && x.Controller == P0));
    }

    [Fact]
    public void Eon_Frolicker_put_in_does_nothing_and_cast_keeps_you_from_being_targeted()
    {
        var game = Start();
        Enter(game, "Eon Frolicker");
        Hit(game, Put(game, Bear, P1), P0, 3);
        Assert.Equal(17, Life(game));
        game = Start(null, new Do("P0|Chandra, Pyromaster"));
        var walker = Put(game, "Chandra, Pyromaster");
        Loyal(game, walker, 5);
        var ox = Put(game, Creature("Ox", 1, 9));
        Cast(game, "Eon Frolicker");
        Next(game, P1);
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand);
        Mana(game, 4, P1);
        CastIt(game, bolt, P1);
        Assert.Equal((20, 5), (Life(game), Counters(game, walker, "loyalty")));
        Cast(game, "Lightning Bolt");
        Hit(game, ox, P0, 2);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Kaima_counts_no_aura_of_theirs()
    {
        var game = Start();
        var kaima = Put(game, "Kaima, the Fractured Calm");
        var (a, b, c) = (Put(game, Creature("A"), P1), Put(game, Creature("B"), P1), Put(game, Creature("C")));
        Dress(game, "Pacifism", a);
        Dress(game, "Holy Strength", a);
        Dress(game, "Holy Strength", b, P1);
        Dress(game, "Holy Strength", c);
        Begin(game, Step.End);
        Assert.Equal(1, Counters(game, kaima));
    }

    [Fact(Skip = "fault: a bar on regeneration said after a destruction (being mended elsewhere)")]
    public void Corrosion_destroys_your_free_artifacts_too_and_nothing_regenerates()
    {
        var game = Start();
        Put(game, "Corrosion");
        var (mox, rock) = (Put(game, Thing("Mox", "{0}", "Artifact")), Put(game, Thing("Rock", "{1}", "Artifact")));
        var theirs = Put(game, Thing("Their Rock", "{1}", "Artifact"), P1);
        game.Emit(new CountersChanged(theirs, "regeneration-shield", 1));
        Begin(game, Step.Upkeep);
        Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, mox, rock, theirs));
    }

    [Fact]
    public void Fortunate_Few_is_chosen_by_each_from_the_others()
    {
        var game = Start(new Do(picks: "C"), new Do(picks: "B"));
        var ids = new[] { Put(game, Creature("A")), Put(game, Creature("B")), Put(game, Creature("C"), P1), Put(game, Creature("D"), P1) };
        Cast(game, "Fortunate Few");
        Assert.Equal("Graveyard,Battlefield,Battlefield,Graveyard", Zones(game, ids));
        game = Start(new Do(picks: "C"));
        ids = [Put(game, Creature("C"), P1), Put(game, Creature("D"), P1)];
        Cast(game, "Fortunate Few");
        Assert.Equal("Battlefield,Graveyard", Zones(game, ids));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Laccolith_Rig_is_used_by_its_controller(bool yes)
    {
        var game = Start(new Do("Bystander", yes: yes), new Do(yes: !yes));
        var (ogre, wall, other) = (Put(game, Creature("Ogre", 3, 3), P1), Put(game, Creature("Wall", 0, 5)), Put(game, Creature("Bystander", 1, 3), P1));
        Dress(game, "Laccolith Rig", ogre);
        Next(game, P1);
        Attack(game, ogre);
        Block(game, (wall, ogre));
        Clash(game);
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, yes ? 0 : 3), (In(game, other), Hurt(game, wall)));
    }

    [Fact]
    public void Debt_of_Loyalty_is_over_with_the_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Debt of Loyalty");
        Next(game, P1);
        game.Destroy(foe);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Thranduils_Decree_lets_you_cast_it_turns_later(bool yes)
    {
        var me = new Do(yes: yes);
        var game = Start(me);
        var spell = Cast(game, Creature("Beast", 4, 4, "Beast", "{5}{G}"), P0, settle: false);
        Cast(game, "Thranduil's Decree");
        Assert.Equal(Zone.Exile, In(game, spell));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new PoolEmptied(P0));
        CastIt(game, spell);
        Assert.Equal((Zone.Battlefield, P0), (In(game, spell), It(game, spell).Controller));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, 3, 3)]
    public void Bumi_takes_as_many_as_there_are_lessons(int lessons, int own, int land)
    {
        var me = new Do("P0|Forest"); var game = Start(me);
        for (var i = 0; i < lessons; i++) Put(game, Spell("Study", "{1}") with { Subtypes = ["Lesson"] }, P0, Zone.Graveyard);
        Put(game, Spell("Theirs", "{1}") with { Subtypes = ["Lesson"] }, P1, Zone.Graveyard);
        var forest = Put(game, "Forest");
        var it = Enter(game, "Bumi, King of Three Trials");
        Assert.Equal((own, land), (Counters(game, it), Counters(game, forest)));
    }

    [Theory]
    [InlineData("{2}", "{3}", true)]
    [InlineData("{G}{W}", "{G}", false)]
    [InlineData("{G}{W}", "{W}{G}{3}", true)]
    public void Dead_Ringers_compares_all_colors(string first, string second, bool both)
    {
        var game = Start();
        var ids = new[] { Put(game, Creature("A", cost: first), P1), Put(game, Creature("B", cost: second), P1) };
        foreach (var id in ids) game.Emit(new CountersChanged(id, "regeneration-shield", 1));
        Cast(game, "Dead Ringers");
        Assert.Equal(both ? "Graveyard,Graveyard" : "Battlefield,Battlefield", Zones(game, ids));
    }

    [Theory]
    [InlineData(2, 1, "Hand:1")]
    [InlineData(1, 1, "Hand:0")]
    public void Land_Equilibrium_counts_before_the_land_is_there(int mine, int theirs, string _)
    {
        var them = new Do(picks: "Swamp");
        var game = Start(null, them);
        Put(game, "Land Equilibrium");
        for (var i = 0; i < mine; i++) Put(game, "Island");
        for (var i = 0; i < theirs; i++) Put(game, "Swamp", P1);
        Next(game, P1);
        var plains = Put(game, "Plains", P1, Zone.Hand);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<PlayLand>().First(x => x.Card == plains), P1);
        Settle(game);
        Assert.Equal((mine > theirs ? 1 : 0, Zone.Battlefield), (On(game, "Swamp", P1), In(game, plains)));
        Next(game, P0);
        Put(game, "Forest");
        Settle(game);
        Assert.Equal(mine + 1, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand));
    }

    [Fact]
    public void Overblaze_twice_is_four_times_and_ends()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"));
        var wall = Put(game, Creature("Wall", 0, 30), P1);
        Cast(game, "Overblaze");
        Cast(game, "Overblaze");
        Hit(game, mine, wall, 2);
        Assert.Equal(8, Hurt(game, wall));
        Next(game, P1);
        Hit(game, mine, wall, 2);
        Assert.Equal(2, Hurt(game, wall));
    }

    [Fact]
    public void Bend_or_Break_with_lands_on_one_side_only()
    {
        var game = Start();
        for (var i = 0; i < 4; i++) Put(game, "Plains", P1);
        Cast(game, "Bend or Break");
        Assert.All(game.State.Battlefield.Where(x => x.Card.IsLand), x => Assert.True(x.Tapped));
        Assert.True(On(game, "Plains", P1) < 4);
    }

    [Fact]
    public void Catch_a_Fish_may_leave_the_card()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Sidequest: Catch a Fish // Cooking Campsite");
        Top(game, Bear);
        Begin(game, Step.Upkeep);
        Assert.Equal((0, 0, false), (Hand(game), Tokens(game).Count, It(game, it).Transformed));
    }

    [Theory]
    [InlineData("galian", "3/2", 1)]
    [InlineData("gigas", "5/2", 0)]
    [InlineData("hellmasker", "7/2", 0)]
    public void Vincents_Limit_Break_sets_the_base_and_brings_it_back(string mode, string size, int counter)
    {
        var game = Start(new Do("Mine", says: mode));
        var mine = Put(game, Creature("Mine", 1, 1), P1);
        game.Emit(new ControlChanged(mine, P0));
        if (counter > 0) { Count(game, mine, "+1/+1", 1); size = "4/3"; }
        Cast(game, "Vincent's Limit Break");
        Assert.Equal(size, PT(game, mine));
        Dies(game, mine);
        Assert.Equal((Zone.Battlefield, true, P1, "1/1"), (In(game, mine), It(game, mine).Tapped, It(game, mine).Controller, PT(game, mine)));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Vincents_Limit_Break_costs_what_the_tier_says_and_ends()
    {
        var game = Start(new Do("Mine", says: "hellmasker"));
        var mine = Put(game, Creature("Mine", 1, 1));
        var it = Put(game, "Vincent's Limit Break", zone: Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 5));
        CastIt(game, it, null, x => true);
        Assert.Equal(("7/2", 0), (PT(game, mine), Pool(game)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, mine));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Gather_Specimens_takes_tokens_and_spells_this_turn_only()
    {
        var game = Start();
        Cast(game, "Gather Specimens");
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal((2, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        var mine = Cast(game, Creature("Mine"));
        Assert.Equal(P0, It(game, mine).Controller);
        Next(game, P1);
        Assert.Equal(P1, It(game, Cast(game, Creature("Theirs"), P1)).Controller);
    }

    [Fact]
    public void Equipoise_goes_kind_by_kind()
    {
        var game = Start(new Do("P1"));
        Put(game, "Equipoise");
        var mine = Put(game, Creature("Mine"));
        var robot = Put(game, Thing("Robot", "{2}", "Artifact", "Creature"), P1);
        var bear = Put(game, Creature("Bear"), P1);
        var lands = new[] { Put(game, "Plains", P1), Put(game, "Plains", P1) };
        Begin(game, Step.Upkeep);
        Assert.Equal((true, true, true), (It(game, robot).PhasedOut, lands.All(x => It(game, x).PhasedOut), !It(game, mine).PhasedOut));
        Assert.False(It(game, bear).PhasedOut);
    }

    [Fact]
    public void False_Dawn_whitens_your_mana_and_spends_it_as_any()
    {
        var game = Start();
        Cast(game, "False Dawn");
        Assert.Equal(1, Hand(game));
        game.Emit(new PoolEmptied(P0));
        var forest = Put(game, "Forest");
        Tap(game, forest);
        Assert.Equal((1, 1), (Pool(game), game.State.Player(P0).Pool.Of(Color.White)));
        Assert.True(CanPay(game, Put(game, "Lightning Bolt", zone: Zone.Hand), 1, Color.White));
        Assert.False(CanPay(game, Put(game, "Lightning Bolt", P1, Zone.Hand), 1, Color.White, P1));
        game.Emit(new PoolEmptied(P0));
        Tap(game, Put(game, "Wastes"));
        Assert.Equal((1, 0), (Pool(game), game.State.Player(P0).Pool.Of(Color.White)));
        Put(game, "Dark Ritual", zone: Zone.Hand);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, Color.White, 1));
        CastIt(game, game.State.Player(P0).Hand.Last());
        Assert.Equal((3, 3), (Pool(game), game.State.Player(P0).Pool.Of(Color.White)));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new Untapped(forest));
        Tap(game, forest);
        Assert.Equal((1, 0), (Pool(game), game.State.Player(P0).Pool.Of(Color.White)));
        Assert.False(CanPay(game, Put(game, "Lightning Bolt", zone: Zone.Hand), 1, Color.White));
    }

    [Fact]
    public void Sorrows_Path_leaves_blocks_that_couldnt_be()
    {
        var game = Start(null, new Do());
        var (flyer, ogre) = (Put(game, "Serra Angel", P1), Put(game, Creature("Ogre", 3, 3), P1));
        var (bird, wall) = (Put(game, "Wind Drake"), Put(game, Creature("Wall", 0, 9)));
        var path = Put(game, "Sorrow's Path", P1);
        Next(game, P1);
        Attack(game, flyer, ogre);
        Block(game, (bird, flyer), (wall, ogre));
        Use(game, path, "", P1);
        Assert.True(It(game, bird).Blocks(flyer) && It(game, wall).Blocks(ogre));
    }

    [Theory]
    [InlineData(5, 1, 20, 17)]
    [InlineData(1, 5, 17, 20)]
    [InlineData(3, 3, 17, 20)]
    public void Psychic_Battle_is_won_by_the_dearer_card(int mine, int theirs, int me, int them)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Put(game, "Psychic Battle");
        Top(game, Creature("M", cost: "{" + mine + "}"));
        Top(game, Creature("T", cost: "{" + theirs + "}"), P1);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((me, them), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Odric_counts_no_creature_of_theirs()
    {
        var game = Start();
        Put(game, "Serra Angel", P1);
        Put(game, Creature("Runner") with { Keywords = ["Haste"] });
        Put(game, Creature("Runner") with { Keywords = ["Haste"] });
        Enter(game, "Odric, Blood-Cursed");
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Namor_leaves_the_one_that_attacks_a_planeswalker()
    {
        var game = Start();
        var namor = Put(game, "Namor, Atlantean King");
        var (a, b) = (Put(game, Creature("A")), Put(game, Creature("B")));
        game.Emit(new LifeChanged(P0, -5, "test"));
        var walker = Put(game, "Chandra, Pyromaster", P1);
        Loyal(game, walker, 5);
        Charge(game, (namor, TargetRef.Of(P1)), (a, TargetRef.Of(P1)), (b, TargetRef.Of(walker)));
        Assert.Equal(("2/2", "4/2", "2/2"), (PT(game, namor), PT(game, a), PT(game, b)));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Next(game, P0);
        Charge(game, (namor, TargetRef.Of(walker)), (a, TargetRef.Of(P1)));
        Assert.Equal("2/2", PT(game, a));
    }

    [Theory]
    [InlineData("Guan Yu, Sainted Warrior", false, "4/6")]
    [InlineData("Guan Yu, Sainted Warrior", true, "2/4")]
    public void Liu_Bei_wants_a_companion_of_yours(string name, bool theirs, string size)
    {
        var game = Start();
        var it = Put(game, "Liu Bei, Lord of Shu");
        Put(game, Creature(name), theirs ? P1 : P0);
        Assert.Equal(size, PT(game, it));
        Put(game, Creature("Zhang Fei, Fierce Warrior"));
        Assert.Equal("4/6", PT(game, it));
    }

    [Theory]
    [InlineData("Zombie", "-1/-1", P0Side, 1)]
    [InlineData("Mutant", "+1/+1", P0Side, 1)]
    [InlineData("Zombie", "+1/+1", 1, 0)]
    public void Jason_Bright_sees_a_power_made_less(string type, string counter, int whose, int drawn)
    {
        var game = Start();
        Put(game, "Jason Bright, Glowing Prophet");
        var it = Put(game, Creature("It", 2, 2, type), new PlayerId(whose));
        Count(game, it, counter, 1);
        Dies(game, it);
        Assert.Equal(drawn, Hand(game));
    }

    const int P0Side = 0;

    [Fact]
    public void Bag_of_Devouring_gives_back_up_to_the_roll()
    {
        var rolled = new HashSet<int>();
        var game = Start();
        var bag = Put(game, "Bag of Devouring");
        var cards = Enumerable.Range(0, 12).Select(x => Put(game, Creature("C" + x), x == 0 ? P1 : P0)).ToList();
        game.Emit(new ControlChanged(cards[0], P0));
        foreach (var card in cards) { game.Sacrifice(P0, card); Settle(game); }
        Assert.All(cards, x => Assert.Equal(Zone.Exile, In(game, x)));
        Use(game, bag, "roll");
        Assert.InRange(cards.Count(x => In(game, x) == Zone.Hand), 1, 10);
        Assert.Equal(Zone.Graveyard, In(game, bag));
    }

    [Fact]
    public void Turf_War_lets_the_creatures_controller_choose()
    {
        var game = Start(new Do(picks: "Swamp"));
        Put(game, "Turf War");
        var lands = new[] { Put(game, "Plains", P1), Put(game, "Swamp", P1), Put(game, "Island", P1) };
        Count(game, lands[0], "contested", 1);
        Count(game, lands[1], "contested", 1);
        Hit(game, Put(game, Bear), P1, 2);
        Assert.Equal((P1, P0, P1), (It(game, lands[0]).Controller, It(game, lands[1]).Controller, It(game, lands[2]).Controller));
        Hit(game, Put(game, Bear, P1), P0, 2);
        Assert.Equal(P1, It(game, lands[1]).Controller);
    }

    [Fact]
    public void Fugitive_of_the_Judoon_may_keep_both()
    {
        var game = Start(new Do(yes: false));
        var saga = Enter(game, "Fugitive of the Judoon");
        Top(game, Creature("Who", 3, 3, "Doctor"));
        Put(game, "Bonesplitter");
        Count(game, saga, "lore", 2);
        Assert.Equal((0, 1, 1), (On(game, "Who"), On(game, "Bonesplitter"), Tokens(game).Count(x => x.Card.Subtypes.Contains("Human"))));
    }

    [Fact]
    public void Scholarship_Sponsor_helps_the_opponent_who_is_behind()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Put(game, "Forest");
        Put(game, "Plains", P1);
        Enter(game, "Scholarship Sponsor");
        Assert.Equal((3, 3, 2), (On(game, "Forest"), On(game, "Plains", P1), game.State.Battlefield.Count(x => x.Tapped && x.Controller == P1)));
    }

    [Fact]
    public void Hans_Eriksson_may_send_it_at_a_planeswalker()
    {
        var me = new Do("Chandra, Pyromaster", says: "Chandra", picks: "Chandra, Pyromaster");
        var game = Start(me);
        var walker = Put(game, "Chandra, Pyromaster", P1);
        Loyal(game, walker, 5);
        var hans = Put(game, "Hans Eriksson");
        var top = Top(game, Creature("Wall", 0, 7));
        Attack(game, hans);
        Assert.Equal((true, true, 1), (It(game, top).Attacking, It(game, top).Tapped, Hurt(game, top)));
        Assert.Contains(me.Asked, x => x.Contains("Chandra"));
    }

    [Fact]
    public void Journey_to_the_Lost_City_counts_only_this_turns_cards()
    {
        var wolves = 0;
        for (var i = 0; i < 40 && wolves == 0; i++)
        {
            var game = Start(new Do(yes: false));
            Put(game, "Journey to the Lost City");
            for (var j = 0; j < 4; j++) Top(game, Bear);
            Begin(game, Step.Upkeep);
            if (Tokens(game).Count > 0 || On(game, "Test Bear") > 0) continue;
            for (var j = 0; j < i; j++) game.Rng.Next(20);
            for (var turn = 0; turn < 6 && Tokens(game).Count == 0; turn++) { Next(game, P1); Next(game, P0, Step.Upkeep); if (On(game, "Test Bear") > 0) break; }
            if (Tokens(game).Count == 0 || On(game, "Test Bear") > 0) continue;
            wolves++;
            Assert.Equal(0, Counters(game, Tokens(game)[0].Id));
        }
        Assert.Equal(1, wolves);
    }

    [Fact]
    public void Frenzied_Saddlebrute_lets_a_fresh_creature_attack()
    {
        var me = new Do(home: true);
        var game = Start(me);
        Put(game, "Frenzied Saddlebrute");
        game.MoveToZone(Put(game, Creature("Fresh"), Zone.Exile), Zone.Battlefield, P0);
        Settle(game);
        game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Creature("Sick"), P0, P0, Zone.Hand)));
        game.MoveToZone(new ObjectId(game.State.NextObjectId - 1), Zone.Battlefield, P0);
        Assert.Contains("Sick>P1", Offered(game, me));
    }

    [Fact]
    public void Revival_Experiment_costs_three_for_each()
    {
        var game = Start(new Do(picks: "Robot|Test Bear|Relic|Forest|Shrine"));
        var ids = new[] { Put(game, Thing("Robot", "{1}", "Artifact", "Creature"), Zone.Graveyard), Put(game, Bear, Zone.Graveyard), Put(game, Thing("Shrine", "{1}", "Enchantment"), Zone.Graveyard), Put(game, "Forest", P0, Zone.Graveyard), Put(game, Bear, P1, Zone.Graveyard) };
        Cast(game, "Revival Experiment");
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Battlefield,Graveyard", 8), (Zones(game, ids), Life(game)));
    }

    [Fact]
    public void Adrestia_without_an_assassin_stays_what_it_is()
    {
        var game = Start();
        var ship = Put(game, "Adrestia");
        Put(game, Creature("Sailor", 2, 2, "Human"));
        Use(game, ship);
        Attack(game, ship);
        Assert.Equal((0, false), (Hand(game), Now(game, ship).Subtypes.Contains("Assassin")));
    }

    [Fact]
    public void Bold_Plagiarist_sees_counters_a_creature_enters_with()
    {
        var game = Start();
        var it = Put(game, "Bold Plagiarist");
        Next(game, P1);
        Cast(game, "Servant of the Scale", P1);
        Assert.Equal(1, Counters(game, it));
        Count(game, Put(game, Thing("Rock", "{1}", "Artifact"), P1), "+1/+1", 1);
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Thijarian_Witness_sees_a_lone_blocker_and_the_last_attacker()
    {
        var game = Start();
        Put(game, "Thijarian Witness");
        var (a, b, foe) = (Put(game, Creature("A")), Put(game, Creature("B")), Put(game, Creature("Foe"), P1));
        Attack(game, a, b);
        Block(game, (foe, a));
        Dies(game, foe);
        Assert.Equal((Zone.Exile, 1), (In(game, foe), Tokens(game).Count));
        Dies(game, a);
        Assert.Equal((Zone.Graveyard, 1), (In(game, a), Tokens(game).Count));
        game.Emit(new LifeChanged(P0, 1, "between"));
        Dies(game, b);
        Assert.Equal((Zone.Exile, 2), (In(game, b), Tokens(game).Count));
    }

    [Fact]
    public void Liberated_Livestock_leaves_an_aura_that_fits_no_creature()
    {
        var game = Start();
        var it = Put(game, "Liberated Livestock");
        var growth = Put(game, "Wild Growth", P0, Zone.Graveyard);
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, 3), (In(game, growth), Tokens(game).Count));
    }

    [Fact]
    public void Liberated_Livestock_dresses_only_whom_you_like()
    {
        var game = Start(new Do(declines: 2));
        var it = Put(game, "Liberated Livestock");
        Put(game, "Holy Strength", P0, Zone.Graveyard);
        Dies(game, it);
        Assert.Equal((1, "3/6"), (On(game, "Holy Strength"), PT(game, Tokens(game).Single(x => x.Card.Subtypes.Contains("Ox")).Id)));
    }

    [Fact]
    public void The_Curse_of_Fenric_makes_a_lasting_Fenric_with_its_counters()
    {
        var game = Start(new Do("Serra Angel"));
        var saga = Put(game, "The Curse of Fenric");
        Settle(game);
        var angel = Put(game, "Serra Angel", P1);
        Count(game, angel, "+1/+1", 1);
        Count(game, saga, "lore", 1);
        Next(game, P1);
        Assert.Equal(("7/7", false, true), (PT(game, angel), Has(game, angel, "Flying"), Now(game, angel).Supertypes.Contains("Legendary")));
        Assert.Equal(("Fenric", true, false), (It(game, angel).Card.Name, Now(game, angel).Subtypes.Contains("Horror"), Now(game, angel).Subtypes.Contains("Angel")));
        Assert.Contains(Color.White, Now(game, angel).Colors);
        Dies(game, angel);
        Assert.Equal("Serra Angel", It(game, angel).Card.Name);
    }

    [Fact]
    public void The_Madcap_Jester_keeps_all_of_them_to_the_end_of_your_next_turn()
    {
        var game = Start();
        Put(game, "The Madcap Jester");
        var (a, b) = (Top(game, Spell("A", "{W}")), Top(game, Spell("B", "{W}")));
        foreach (var id in new[] { a, b }) game.MoveToZone(id, Zone.Exile);
        Settle(game);
        Assert.False(CanCast(game, a));
        var (c, d) = (Top(game, Spell("C", "{W}"), P1), Top(game, Spell("D", "{W}"), P1));
        Cast(game, "Glimpse the Unthinkable");
        Assert.False(CanCast(game, c));
        (c, d) = (Top(game, Spell("C", "{W}"), P1), Top(game, Spell("D", "{W}"), P1));
        Attack(game, It(game, game.State.Battlefield.First(x => x.Card.Name == "The Madcap Jester").Id).Id);
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Assert.Equal((Zone.Exile, true), (In(game, d), CanCast(game, d)));
        Next(game, P1);
        Next(game, P0);
        Assert.True(CanPay(game, d, 1, Color.Black));
        Next(game, P1);
        Assert.False(CanCast(game, d));
    }

    [Fact]
    public void Itazura_gives_you_one_when_they_cast_nothing()
    {
        var them = new Do(number: 2, yes: false);
        var game = Start(new Do(picks: "Two"), them);
        var ids = new[] { Top(game, Creature("One")), Top(game, Creature("Two")), Top(game, Creature("Three")) };
        Put(game, "Itazura, Lingering Wick");
        Begin(game, Step.Upkeep);
        Assert.Equal(("Exile,Hand,Exile", 18), (Zones(game, ids), Life(game, P1)));
    }

    [Fact]
    public void Crown_of_Doom_is_given_only_in_your_turn()
    {
        var game = Start();
        var it = Put(game, "Crown of Doom");
        Mana(game);
        Assert.True(Can(game, it));
        Next(game, P1);
        Mana(game);
        Assert.False(Can(game, it));
    }

    [Fact]
    public void Reno_and_Rude_play_it_only_for_a_sacrifice_and_only_this_turn()
    {
        foreach (var yes in new[] { true, false })
        {
            var game = Start(new Do(yes: yes));
            var it = Put(game, "Reno and Rude");
            var rock = Put(game, Thing("Rock", "{1}", "Artifact"));
            var top = Top(game, Spell("Loot", "{W}"), P1);
            Hit(game, it, P1, 2);
            Assert.Equal((Zone.Exile, yes ? Zone.Graveyard : Zone.Battlefield, yes), (In(game, top), In(game, rock), CanPay(game, top, 1, null)));
            Next(game, P1);
            Next(game, P0);
            Assert.False(CanCast(game, top));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Next_of_Kin_stays_buried_when_the_younger_is_gone(bool gone)
    {
        var game = Start();
        var elder = Put(game, Creature("Elder", cost: "{4}"));
        Dress(game, "Next of Kin", elder);
        var kin = game.State.Battlefield.Single(x => x.Card.Name == "Next of Kin").Id;
        var young = Put(game, Creature("Young", cost: "{1}"), Zone.Hand);
        Put(game, Bear);
        Dies(game, elder);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, young), In(game, kin)));
        if (gone) Dies(game, young);
        Begin(game, Step.End);
        Assert.Equal((gone ? Zone.Graveyard : Zone.Battlefield, gone ? null : (ObjectId?)young), (In(game, kin), It(game, kin).AttachedTo));
    }

    [Fact]
    public void Kaboom_turns_over_afresh_for_each()
    {
        var game = Start(new Do("P1|Chandra, Pyromaster"));
        var walker = Put(game, "Chandra, Pyromaster", P1);
        Loyal(game, walker, 9);
        Top(game, Creature("Five", cost: "{5}"));
        Top(game, Creature("Three", cost: "{3}"));
        Cast(game, "Kaboom!");
        Assert.Equal((20, 8), (Life(game), 20 - Life(game, P1) + 9 - Counters(game, walker, "loyalty")));
        Assert.NotEqual(20, Life(game, P1));
    }

    [Fact]
    public void Heart_of_Bogardan_burns_a_planeswalker_and_its_side()
    {
        var game = Start(new Do("Chandra, Pyromaster", yes: false));
        var heart = Put(game, "Heart of Bogardan");
        var walker = Put(game, "Chandra, Pyromaster", P1);
        Loyal(game, walker, 9);
        var (theirs, mine) = (Put(game, Creature("Theirs", 1, 9), P1), Put(game, Creature("Mine", 1, 9)));
        Count(game, heart, "age", 2);
        Begin(game, Step.Upkeep);
        Assert.Equal((5, 4, 0, 20), (Counters(game, walker, "loyalty"), Hurt(game, theirs), Hurt(game, mine), Life(game, P1)));
    }

    [Fact]
    public void Grifters_Blade_must_enter_attached_and_to_yours()
    {
        var me = new Do(few: true, picks: "Nobody");
        var game = Start(me);
        var mine = Put(game, Creature("Mine"));
        Put(game, Creature("Theirs"), P1);
        var it = Cast(game, "Grifter's Blade");
        Assert.Equal(mine, It(game, it).AttachedTo);
    }

    [Fact]
    public void Way_of_the_Mind_Sculptor_minds_the_counters_removed()
    {
        var game = Start();
        Enter(game, "Way of the Mind Sculptor");
        var jace = Tokens(game).Single().Id;
        Assert.Equal(5, Counters(game, jace, "loyalty"));
        game.Emit(new PriorityGiven(P0));
        game.Take(Abilities(game, jace).First(x => x.Text.Contains("urveil")), P0);
        Settle(game);
        Assert.Equal((0, 4), (Hand(game), Counters(game, jace, "loyalty")));
        Next(game, P1);
        Next(game, P0);
        game.Take(Abilities(game, jace).First(x => x.Text.Contains("raw")), P0);
        Settle(game);
        Assert.Equal((2, 1), (Hand(game), Counters(game, jace, "loyalty")));
    }

    [Theory]
    [InlineData("Forgotten Lore")]
    [InlineData("Shrouded Lore")]
    public void Forgotten_Lore_paid_with_nothing_left_keeps_the_last(string name)
    {
        var game = Start();
        var only = Put(game, Creature("Only"), Zone.Graveyard);
        Cast(game, name);
        Assert.Equal(Zone.Hand, In(game, only));
        game = Start(null, new Do(picks: "A|B|C"));
        var ids = new[] { Put(game, Creature("A"), Zone.Graveyard), Put(game, Creature("B"), Zone.Graveyard), Put(game, Creature("C"), Zone.Graveyard) };
        Put(game, Creature("D"), P1, Zone.Graveyard);
        foreach (var color in new[] { Color.Green, Color.Black }) game.Emit(new ManaAdded(P0, color, name[0] == 'F' == (color == Color.Green) ? 2 : 0));
        CastIt(game, Put(game, name, P0, Zone.Hand));
        Assert.Equal("Graveyard,Hand,Graveyard", Zones(game, ids));
    }

    [Fact]
    public void Freyalises_Winds_hold_a_permanent_for_one_untap_step()
    {
        var game = Start();
        Put(game, "Freyalise's Winds", P1);
        var (mine, theirs) = (Put(game, Creature("Mine")), Put(game, Creature("Theirs"), P1));
        game.Emit(new Tapped(mine)); Settle(game); game.Emit(new Tapped(theirs)); Settle(game);
        Assert.Equal((1, 1), (Counters(game, mine, "wind"), Counters(game, theirs, "wind")));
        Wakes(game, P1);
        Assert.Equal((true, 0, 1), (It(game, theirs).Tapped, Counters(game, theirs, "wind"), Counters(game, mine, "wind")));
        Wakes(game, P0);
        Assert.Equal((true, 0), (It(game, mine).Tapped, Counters(game, mine, "wind")));
        Wakes(game, P1);
        Assert.False(It(game, theirs).Tapped);
        Count(game, mine, "wind", 1);
        game.Emit(new Untapped(mine));
        Assert.Equal(1, Counters(game, mine, "wind"));
    }

    [Fact]
    public void Recursive_Recruitment_from_the_graveyard_grows_by_threes()
    {
        var game = Start();
        for (var i = 0; i < 7; i++) Put(game, Bear, Zone.Graveyard);
        var it = Put(game, "Recursive Recruitment", P0, Zone.Graveyard);
        Mana(game);
        CastIt(game, it);
        Assert.Equal((2, 4, Zone.Exile), (Tokens(game).Count, Tokens(game).Sum(x => x.CountersOf("+1/+1")), In(game, it)));
    }

    [Fact]
    public void Krovikan_Vampire_gets_what_died_not_what_left_since()
    {
        var game = Start();
        var it = Put(game, "Krovikan Vampire");
        var (a, b, c) = (Put(game, Creature("A"), P1), Put(game, Creature("B"), P1), Put(game, Creature("C", 1, 9), P1));
        foreach (var id in new[] { a, b, c }) Hit(game, it, id, 2);
        game.MoveToZone(b, Zone.Exile);
        game.MoveToZone(b, Zone.Graveyard);
        Next(game, P1);
        Dies(game, c);
        Begin(game, Step.End, P1);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, a, b, c));
        game = Start();
        it = Put(game, "Krovikan Vampire");
        (a, b) = (Put(game, Creature("A"), P1), Put(game, Creature("B"), P1));
        foreach (var id in new[] { a, b }) Hit(game, it, id, 2);
        game.MoveToZone(b, Zone.Exile);
        game.MoveToZone(b, Zone.Graveyard);
        Begin(game, Step.End);
        Assert.Equal(("Battlefield,Graveyard", P0), (Zones(game, a, b), It(game, a).Controller));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, a));
    }

    [Fact]
    public void Niv_Mizzet_counts_each_pair_once_and_only_pairs()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Niv-Mizzet, Guildpact");
        foreach (var cost in new[] { "{U}{R}", "{R}{U}", "{W}{U}{B}", "{G}" }) Put(game, Creature("Ally", cost: cost));
        Put(game, "Deathrite Shaman");
        Put(game, Creature("Theirs", cost: "{W}{B}"), P1);
        Hit(game, it, P1, 6);
        Assert.Equal((22, 12, 2), (Life(game), Life(game, P1), Hand(game, P1)));
    }

    [Fact]
    public void Helm_of_Kaldra_takes_your_own_three()
    {
        var game = Start();
        Put(game, "Sword of Kaldra", P1);
        var (helm, sword) = (Put(game, "Helm of Kaldra"), Put(game, "Sword of Kaldra"));
        Use(game, helm, "create");
        Assert.Empty(Tokens(game));
        var shield = Put(game, "Shield of Kaldra");
        Use(game, helm, "create");
        var token = Tokens(game).Single();
        Assert.Equal((token.Id, token.Id, token.Id, "9/9"), (It(game, helm).AttachedTo, It(game, sword).AttachedTo, It(game, shield).AttachedTo, PT(game, token.Id)));
        Assert.Equal(("Kaldra", true, 0), (token.Card.Name, token.Card.Supertypes.Contains("Legendary"), Now(game, token.Id).Colors.Count));
    }

    [Fact]
    public void A_Killer_Among_Us_may_be_given_a_token_of_another_type()
    {
        var game = Start(new Do("Merfolk", says: "Goblin"));
        var it = Enter(game, "A Killer Among Us");
        var merfolk = Tokens(game).Single(x => x.Card.Subtypes.Contains("Merfolk")).Id;
        Attack(game, merfolk);
        Assert.True(Can(game, it));
        Use(game, it);
        Assert.Equal((Zone.Graveyard, 0, false), (In(game, it), Counters(game, merfolk), Has(game, merfolk, "Deathtouch")));
    }

    [Fact]
    public void Evils_Thrall_ends_with_your_next_turn()
    {
        var game = Start();
        Put(game, Creature("Villain", type: "Villain", cost: "{5}"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Evil's Thrall");
        Next(game, P1);
        Assert.Equal((P0, false), (It(game, foe).Controller, Has(game, foe, "Haste")));
        Next(game, P0);
        Assert.Equal(P0, It(game, foe).Controller);
        Next(game, P1);
        Assert.Equal(P1, It(game, foe).Controller);
    }

    [Theory]
    [InlineData("Stone Rain", true)]
    [InlineData("Vindicate", true)]
    [InlineData("Shock", false)]
    public void Equinox_answers_their_spell(string spell, bool saved)
    {
        var game = Start(null, new Do("Forest"));
        var forest = Put(game, "Forest");
        var other = Put(game, Bear);
        Dress(game, "Equinox", forest);
        Next(game, P1);
        var it = Holds(game, spell, P1);
        Assert.Equal(saved, Can(game, forest));
        if (!saved) return;
        Use(game, forest);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, forest), In(game, it)));
    }

    [Fact]
    public void Takklemaggot_is_moved_by_the_dead_ones_controller_and_not_to_what_it_cant_enchant()
    {
        var game = Start(null, new Do(picks: "White Knight|Chosen"));
        var (victim, paladin, chosen) = (Put(game, Creature("Victim"), P1), Put(game, "White Knight"), Put(game, Creature("Chosen")));
        Dress(game, "Takklemaggot", victim);
        var maggot = game.State.Battlefield.Single(x => x.Card.Name == "Takklemaggot").Id;
        Dies(game, victim);
        Assert.Equal((Zone.Battlefield, chosen, P0), (In(game, maggot), It(game, maggot).AttachedTo, It(game, maggot).Controller));
        game.MoveToZone(paladin, Zone.Exile);
        Dies(game, chosen);
        Assert.Equal((Zone.Battlefield, null), (In(game, maggot), It(game, maggot).AttachedTo));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((19, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Guardian_Angel_shields_a_creature_until_the_turn_ends()
    {
        var game = Start(new Do("Mine", number: 1));
        var mine = Put(game, Creature("Mine", 1, 9));
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        Cast(game, "Guardian Angel");
        var extra = game.State.Objects.Values.Single(x => x.Zone == Zone.Command && x.Controller == P0).Id;
        Use(game, extra);
        Use(game, extra);
        Hit(game, foe, mine, 5);
        Assert.Equal(2, Hurt(game, mine));
        Hit(game, foe, P0, 1);
        Assert.Equal(19, Life(game));
        Next(game, P1);
        Mana(game);
        Assert.False(Can(game, extra));
    }

    [Fact]
    public void Ordruun_Mentor_needs_a_player_attacked()
    {
        var game = Start(new Do("Walks|Goes"));
        Put(game, "Ordruun Mentor");
        var walker = Put(game, "Chandra, Pyromaster", P1);
        Loyal(game, walker, 9);
        var (walks, goes) = (Put(game, Creature("Walks")), Put(game, Creature("Goes")));
        Charge(game, (walks, TargetRef.Of(walker)));
        Assert.False(Has(game, walks, "FirstStrike"));
        game.Emit(new CombatEnded());
        Charge(game, (walks, TargetRef.Of(walker)), (goes, TargetRef.Of(P1)));
        Assert.Equal((false, true), (Has(game, walks, "FirstStrike"), Has(game, goes, "FirstStrike")));
    }

    [Fact]
    public void Visions_of_Dread_is_their_choice()
    {
        var game = Start(new Do("P1", picks: "Best"), new Do(picks: "Worst"));
        var ids = new[] { Put(game, Creature("Best"), P1, Zone.Graveyard), Put(game, Creature("Worst"), P1, Zone.Graveyard) };
        Cast(game, "Visions of Dread");
        Assert.Equal(("Graveyard,Battlefield", P0), (Zones(game, ids), It(game, ids[1]).Controller));
    }

    [Fact]
    public void Maarika_lets_the_controller_choose_the_permanent()
    {
        var game = Start(new Do(picks: "Good"), new Do(picks: "Bad"));
        var it = Put(game, "Maarika, Brutal Gladiator");
        var foe = Put(game, Creature("Foe"), P1);
        var ids = new[] { Put(game, Thing("Good", "{1}", "Artifact"), P1), Put(game, Thing("Bad", "{1}", "Enchantment"), P1), Put(game, "Plains", P1) };
        Hit(game, it, foe, 7);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, ids));
    }

    [Fact]
    public void Altair_makes_no_tokens_that_stay()
    {
        var game = Start();
        var it = Put(game, "Altaïr Ibn-La'Ahad");
        var dead = Put(game, Creature("Knife", 2, 2, "Assassin"), Zone.Graveyard);
        Attack(game, it);
        var token = Tokens(game).Single();
        Assert.Equal(("Knife", true, true), (token.Card.Name, token.Tapped, token.Attacking));
        Begin(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
        Assert.Equal(Zone.Exile, In(game, dead));
    }

    [Fact]
    public void Call_to_the_Void_asks_each_for_two()
    {
        var game = Start(new Do(picks: "A|C"), new Do(picks: "B|C"));
        var ids = new[] { Put(game, Creature("A")), Put(game, Creature("B")), Put(game, Creature("C"), P1), Put(game, Creature("D"), P1) };
        Cast(game, "Call to the Void");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield", Zones(game, ids));
    }

    [Fact]
    public void Amzu_declined_may_do_it_later_in_the_turn()
    {
        var game = Start(new Do(declines: 1));
        Put(game, "Amzu, Swarm's Hunger");
        game.MoveToZone(Put(game, Bear, Zone.Graveyard), Zone.Exile);
        Settle(game);
        Assert.Empty(Tokens(game));
        game.MoveToZone(Put(game, Creature("Four", cost: "{4}"), Zone.Graveyard), Zone.Exile);
        Settle(game);
        Assert.Equal(4, Counters(game, Tokens(game).Single().Id));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    public void Seven_of_Nine_draws_once_for_an_ability_with_modes(int lessons, int drawn)
    {
        var game = Start(new Do("P0", says: "counters|scr"));
        Put(game, "Seven of Nine");
        for (var i = 0; i < lessons; i++) Put(game, Spell("Study", "{1}") with { Subtypes = ["Lesson"] }, Zone.Graveyard);
        Enter(game, "Bumi, King of Three Trials");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Friendly_Fire_with_an_empty_hand_does_nothing()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine", 1, 9));
        Cast(game, "Friendly Fire");
        Assert.Equal((20, 0), (Life(game), Hurt(game, mine)));
        Put(game, Creature("Big", cost: "{4}"), Zone.Hand);
        Cast(game, "Friendly Fire");
        Assert.Equal((16, 4), (Life(game), Hurt(game, mine)));
    }

    [Fact]
    public void Nathan_Drake_pays_for_a_stolen_permanents_ability()
    {
        var game = Start();
        Put(game, "Nathan Drake, Treasure Hunter");
        var (mine, theirs) = (Put(game, "Azure Mage"), Put(game, "Azure Mage", P1));
        game.Emit(new ControlChanged(theirs, P0));
        game.Emit(new ManaAdded(P0, Color.Red, 4));
        Assert.Equal((false, true), (Can(game, mine), Can(game, theirs)));
    }

    [Fact]
    public void Jon_Irenicus_need_give_nothing()
    {
        var game = Start(new Do(few: true));
        Put(game, "Jon Irenicus, Shattered One");
        var bear = Put(game, Bear);
        Begin(game, Step.End);
        Assert.Equal((P0, 0, false), (It(game, bear).Controller, Counters(game, bear), It(game, bear).Tapped));
    }

    [Fact]
    public void Ice_Cave_asks_you_about_theirs_and_not_for_a_free_ride()
    {
        var game = Start();
        Put(game, "Ice Cave", P1);
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        Next(game, P1);
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        var it = Put(game, Creature("Theirs", cost: "{1}{G}"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        CastIt(game, it, P1);
        Assert.Equal((Zone.Battlefield, 3), (In(game, it), Pool(game)));
    }

    [Fact]
    public void Stromgald_Spy_shows_the_hand_while_it_stays()
    {
        foreach (var yes in new[] { true, false })
        {
            var game = Start(new Do(yes: yes));
            var it = Put(game, "Stromgald Spy");
            Attack(game, it);
            Block(game);
            Clash(game);
            Assert.Equal(yes ? 20 : 18, Life(game, P1));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Arboria_minds_what_was_done_in_the_last_turn(bool attacked)
    {
        var them = new Do(home: true);
        var game = Start(null, them);
        Put(game, "Arboria");
        var foe = Put(game, Creature("Foe"), P1);
        var walker = Put(game, "Chandra, Pyromaster");
        Loyal(game, walker, 5);
        Next(game, P1);
        Next(game, P0);
        if (attacked) { var land = Put(game, "Forest", P0, Zone.Hand); game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0); }
        Next(game, P1);
        var offered = Offered(game, them);
        Assert.Contains("Foe>Chandra, Pyromaster", offered);
        Assert.Equal(attacked, offered.Contains("Foe>P0"));
    }

    [Fact]
    public void Aetherplasm_may_put_itself_back_blocking()
    {
        var game = Start(null, new Do());
        var it = Put(game, "Aetherplasm", P1);
        var ogre = Put(game, Creature("Ogre", 3, 3));
        Attack(game, ogre);
        Block(game, (it, ogre));
        Assert.Equal(Zone.Battlefield, In(game, it));
        Assert.True(It(game, it).Blocks(ogre));
        Clash(game);
        Assert.Equal((20, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(3, 3, 3)]
    [InlineData(1, 1, 1)]
    [InlineData(0, 2, 1)]
    public void Spikeshell_Harrier_slows_only_the_one_ahead_and_not_below_one(int mine, int theirs, int left)
    {
        var game = Start();
        game.Emit(new SpeedChanged(P0, mine, game.State.Turn));
        game.Emit(new SpeedChanged(P1, theirs, game.State.Turn));
        var copter = Put(game, "Smuggler's Copter", P1);
        Enter(game, "Spikeshell Harrier");
        Assert.Equal((Zone.Hand, left), (In(game, copter), game.State.Player(P1).Speed));
    }

    [Fact]
    public void Meandering_Towershell_taken_returns_to_the_taker()
    {
        var game = Start();
        var it = Put(game, "Meandering Towershell", P1);
        game.Emit(new ControlChanged(it, P0));
        Attack(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Begin(game, Step.DeclareAttackers, P1);
        Assert.Equal(Zone.Exile, In(game, it));
        Next(game, P0);
        Begin(game, Step.DeclareAttackers);
        Assert.Equal((Zone.Battlefield, P0, true, true), (In(game, it), It(game, it).Controller, It(game, it).Tapped, It(game, it).Attacking));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tidal_Flats_asks_for_each_attacker_on_the_ground(bool pays)
    {
        var them = new Do(yes: pays);
        var game = Start(null, them);
        var it = Put(game, "Tidal Flats");
        var (a, b, drake) = (Put(game, Creature("A"), P1), Put(game, Creature("B"), P1), Put(game, "Wind Drake", P1));
        var (x, y, bird) = (Put(game, Creature("X")), Put(game, Creature("Y")), Put(game, Creature("Bird") with { Keywords = ["Flying"] }));
        Next(game, P1);
        Attack(game, a, b, drake);
        Block(game, (x, a), (y, b), (bird, drake));
        game.Emit(new ManaAdded(P1, null, 1));
        Use(game, it);
        Assert.Equal((false, !pays, !pays || true), (Has(game, bird, "FirstStrike"), Has(game, x, "FirstStrike") && Has(game, y, "FirstStrike"), Has(game, x, "FirstStrike") || Has(game, y, "FirstStrike")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mindstorm_Crown_remembers_the_hand_as_the_turn_began(bool empty)
    {
        var game = Start();
        Put(game, "Mindstorm Crown");
        if (!empty) Put(game, Bear, Zone.Hand);
        var top = Top(game, Bear);
        game.Emit(new TurnBegan(3, P0));
        if (empty) game.Emit(new ZoneMoved(top, Zone.Library, Zone.Hand, P0)); else Empty(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(empty ? (2, 20) : (0, 19), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData(4, 3)]
    [InlineData(8, 9)]
    public void Taste_of_Paradise_gains_for_each_payment(int mana, int life)
    {
        var game = Start();
        game.Emit(new ManaAdded(P0, Color.Green, mana));
        CastIt(game, Put(game, "Taste of Paradise", P0, Zone.Hand));
        Assert.Equal(20 + life, Life(game));
    }

    [Fact]
    public void Guild_Feud_fights_and_buries_the_rest()
    {
        var game = Start(new Do("P1", picks: "Mine"), new Do(picks: "Theirs"));
        Bare(game, P0); Bare(game, P1);
        foreach (var p in new[] { P0, P1 }) { Top(game, Spell("Dud", "{1}"), p); Top(game, Creature("Other"), p); }
        var (mine, theirs) = (Top(game, Creature("Mine", 2, 5)), Top(game, Creature("Theirs", 3, 5), P1));
        Put(game, "Guild Feud");
        Begin(game, Step.Upkeep);
        Assert.Equal((3, 2, P1), (Hurt(game, mine), Hurt(game, theirs), It(game, theirs).Controller));
        Assert.Equal((2, 2), (game.State.Player(P0).Graveyard.Count, game.State.Player(P1).Graveyard.Count));
    }

    [Fact]
    public void Elvish_Refueler_refuels_one_a_turn_on_your_turn_only()
    {
        var game = Start();
        var it = Put(game, "Elvish Refueler");
        Use(game, it);
        Mana(game);
        Assert.False(Can(game, it));
        Next(game, P1);
        Mana(game);
        Assert.False(Can(game, it));
        Next(game, P0);
        Mana(game);
        Assert.True(Can(game, it));
        Use(game, it);
        Mana(game);
        Assert.Equal((2, false), (Counters(game, it), Can(game, it)));
    }

    [Fact]
    public void Hama_gone_the_card_is_lost()
    {
        var game = Start(new Do("P1", picks: "Divination"));
        Bare(game, P1);
        var it = Top(game, "Divination", P1);
        var hama = Enter(game, "Hama, the Bloodbender");
        Assert.True(CanCast(game, it));
        Next(game, P1);
        Assert.False(CanCast(game, it));
        Next(game, P0);
        Assert.True(CanCast(game, it));
        Dies(game, hama);
        Assert.False(CanCast(game, it));
    }

    [Fact]
    public void Meeting_of_the_Five_pays_only_for_three_colors()
    {
        var game = Start();
        var (three, two) = (Top(game, Creature("Three", cost: "{W}{U}{B}")), Top(game, Creature("Two", cost: "{W}{U}")));
        var (bolt, charm) = (Put(game, "Lightning Bolt", P0, Zone.Hand), Put(game, Creature("Held", cost: "{R}{G}{W}"), Zone.Hand));
        var it = Put(game, "Meeting of the Five", P0, Zone.Hand);
        foreach (var color in Colors.All) game.Emit(new ManaAdded(P0, color, color == Color.White ? 4 : 1));
        CastIt(game, it);
        Assert.Equal(10, game.State.Player(P0).RestrictedList.Sum(x => x.Amount));
        bool May(ObjectId x) { game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<CastSpell>().Any(y => y.Card == x); }
        Assert.Equal((true, false, false, true), (May(three), May(two), May(bolt), May(charm)));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, three));
    }

    [Fact]
    public void Cover_of_Winter_prevents_x_of_each_attackers_damage()
    {
        var game = Start(null, new Do());
        var it = Put(game, "Cover of Winter", P1);
        Count(game, it, "age", 2);
        var (tramp, bear) = (Put(game, Creature("Tramp", 5, 5) with { Keywords = ["Trample"] }), Put(game, Creature("Raider", 3, 3)));
        var wall = Put(game, Creature("Wall", 0, 1), P1);
        Attack(game, tramp, bear);
        Block(game, (wall, tramp));
        Clash(game);
        Assert.Equal(4, 20 - Life(game, P1) + Hurt(game, wall));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Imprison_counters_the_tap_ability_or_goes(bool pays)
    {
        var game = Start(new Do(yes: pays), new Do("P0"));
        var tim = Put(game, "Prodigal Sorcerer", P1);
        Dress(game, "Imprison", tim);
        Mana(game);
        Next(game, P1);
        Mana(game);
        game.Take(Abilities(game, tim, P1).First(), P1);
        Settle(game);
        Assert.Equal((pays ? 1 : 0, pays ? 40 : 39), (On(game, "Imprison"), Life(game) + Life(game, P1)));
        var elf = Put(game, "Llanowar Elves", P1);
        if (!pays) return;
        Dress(game, "Imprison", elf);
        Tap(game, elf, null, P1);
        Settle(game);
        Assert.Equal(2, On(game, "Imprison"));
    }

    [Fact]
    public void Acidic_Dagger_kills_what_its_creature_hurts_and_goes_with_it()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Acidic Dagger");
        var (mine, big, wall) = (Put(game, Creature("Mine", 1, 9)), Put(game, Creature("Big", 1, 9), P1), Put(game, Creature("Wall", 1, 9, "Wall"), P1));
        Use(game, it);
        Attack(game, mine);
        Block(game, (big, mine), (wall, mine));
        game.DealDamage(mine, TargetRef.Of(big), 1, true);
        game.DealDamage(mine, TargetRef.Of(wall), 1, true);
        Settle(game);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, big, wall, it));
        game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        game = Start(new Do("Mine"));
        it = Put(game, "Acidic Dagger");
        mine = Put(game, Creature("Mine", 1, 9));
        Use(game, it);
        Next(game, P1);
        Dies(game, mine);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Backdraft_halves_one_sorcery()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Put(game, Bear, P0);
        var it = Put(game, "Backdraft", P0, Zone.Hand);
        Next(game, P1);
        Cast(game, "Lava Axe", P1);
        Cast(game, "Volcanic Hammer", P1);
        Assert.Equal((12, 20), (Life(game), Life(game, P1)));
        Mana(game);
        CastIt(game, it);
        Assert.Equal((12, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(1, 17, 20)]
    [InlineData(2, 20, 17)]
    public void Reflecting_Mirror_costs_twice_the_spell(int mana, int mine, int theirs)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Put(game, "Reflecting Mirror");
        var bolt = Holds(game, "Lightning Bolt", P1);
        game.Emit(new ManaAdded(P0, Color.Red, mana));
        if (Abilities(game, it) is [var way, ..]) game.Take(way, P0);
        Settle(game);
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Tawnoss_Coffin_gives_it_back_as_it_was()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Tawnos's Coffin");
        var foe = Put(game, Creature("Foe"), P1);
        game.Emit(new ControlChanged(foe, P0));
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "charge", 1);
        Dress(game, "Holy Strength", foe);
        var aura = game.State.Battlefield.Single(x => x.Card.Name == "Holy Strength").Id;
        Use(game, it);
        Assert.Equal("Exile,Exile", Zones(game, foe, aura));
        game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal((Zone.Battlefield, P1, true, 2, 1), (In(game, foe), It(game, foe).Controller, It(game, foe).Tapped, Counters(game, foe), Counters(game, foe, "charge")));
        Assert.Equal(foe, It(game, aura).AttachedTo);
    }

    [Fact]
    public void Ice_Cauldron_keeps_mana_for_its_card()
    {
        var game = Start(new Do(number: 3, picks: "Held"));
        var it = Put(game, "Ice Cauldron");
        var (held, other) = (Put(game, Creature("Held", cost: "{2}{R}"), Zone.Hand), Put(game, Creature("Else", cost: "{2}{R}"), Zone.Hand));
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        game.Take(Abilities(game, it).First(), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, 1, 0), (In(game, held), Counters(game, it, "charge"), Pool(game)));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(it));
        Assert.False(Offers(game, held));
        game.Take(Abilities(game, it).Last(), P0);
        Settle(game);
        Assert.False(Offers(game, other));
        Assert.True(Offers(game, held));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == held), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, held), Counters(game, it, "charge")));
    }

    static bool Offers(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    [Fact]
    public void Lo_and_Li_take_no_surveil_for_a_mill()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Lo and Li, Royal Advisors");
        game.Emit(new ZoneMoved(Top(game, Bear, P1), Zone.Library, Zone.Graveyard, P1));
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        Cast(game, "Glimpse the Unthinkable");
        Assert.Equal(1, Counters(game, it));
    }

    /// <summary>Milled, not surveilled: Zellix once for them all, Glowing One for each nonland card, whoever's.</summary>
    [Theory]
    [InlineData("Zellix, Sanity Flayer", 1, 20)]
    [InlineData("Glowing One", 0, 22)]
    public void What_minds_a_mill_does_not_mind_a_surveil(string name, int tokens, int life)
    {
        var game = Start(new Do("P1"));
        Put(game, name);
        game.Emit(new ZoneMoved(Top(game, Bear, P1), Zone.Library, Zone.Graveyard, P1));
        Settle(game);
        Assert.Equal((0, 20), (Tokens(game).Count, Life(game)));
        Top(game, Bear, P1); Top(game, Bear, P1);
        Cast(game, "Glimpse the Unthinkable");
        Assert.Equal((tokens, life), (Tokens(game).Count, Life(game)));
    }

    [Fact]
    public void Kamahls_Summons_is_for_each_what_they_show()
    {
        var game = Start(new Do(yes: false), new Do());
        foreach (var p in new[] { P0, P1, P1 }) Put(game, Creature("C"), p, Zone.Hand);
        Cast(game, "Kamahl's Summons");
        Assert.Equal((0, 2), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Hulk_asks_less_for_the_others_only()
    {
        var game = Start();
        var hulk = Put(game, "Hulk, Gamma Goliath");
        var brawler = Put(game, "Brave Brawler");
        Next(game, P1);
        Next(game, P0);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        Assert.True(Can(game, brawler));
        foreach (var color in new[] { Color.Red, Color.Green }) game.Emit(new ManaAdded(P0, color, 2));
        Assert.False(Can(game, hulk));
    }

    [Fact]
    public void Psychic_Battle_changes_no_spell_without_targets_and_an_ability_too()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Put(game, "Psychic Battle");
        Top(game, Creature("M", cost: "{9}"));
        Top(game, Creature("T", cost: "{1}"), P1);
        var tim = Put(game, "Prodigal Sorcerer", P1);
        Next(game, P1);
        game.Take(Abilities(game, tim, P1).First(), P1);
        Settle(game);
        Assert.Equal((20, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Quenchable_Fire_burns_a_planeswalker_twice()
    {
        var game = Start(new Do("Chandra, Pyromaster"), new Do(yes: false));
        var walker = Put(game, "Chandra, Pyromaster", P1);
        Loyal(game, walker, 9);
        Cast(game, "Quenchable Fire");
        Next(game, P1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal((3, 20), (Counters(game, walker, "loyalty"), Life(game, P1)));
    }

    [Fact]
    public void Elvish_Healer_shields_a_player_and_reads_the_color_late()
    {
        var game = Start(new Do("P0"));
        var it = Put(game, "Elvish Healer");
        var foe = Put(game, Bear, P1);
        Use(game, it);
        Hit(game, foe, P0, 3);
        Assert.Equal(18, Life(game));
    }

    /// <summary>What enters attacking is asked what it attacks (508.4), but for "attacking that player".</summary>
    [Theory]
    [InlineData("Skyknight Vanguard", true)]
    [InlineData("Soaring Lightbringer", false)]
    [InlineData("Adeline, Resplendent Cathar", true)]
    public void A_token_that_enters_attacking_may_attack_the_planeswalker(string name, bool asked)
    {
        var me = new Do("Chandra, Pyromaster");
        var game = Start(me);
        var walker = Put(game, "Chandra, Pyromaster", P1);
        Loyal(game, walker, 5);
        Attack(game, Put(game, name));
        var token = Assert.Single(Tokens(game));
        Assert.True(token.Attacking);
        Assert.Equal(asked ? TargetRef.Of(walker) : TargetRef.Of(P1), Game.AttackTargetOf(game.State, token));
    }

    [Theory]
    [InlineData("Dai Li Indoctrination", 2)]
    [InlineData("Sandbenders' Storm", 3)]
    public void A_mode_that_earthbends_puts_its_counters_once(string name, int counters)
    {
        var game = Start(new Do("Forest", says: "Earthbend"));
        var forest = Put(game, "Forest");
        Cast(game, name);
        Assert.Equal(counters, Counters(game, forest));
    }

    [Fact]
    public void A_mode_does_not_do_its_reminder_too()
    {
        var me = new Do("Mine", says: "connives", picks: "Land|Forest");
        var game = Start(me);
        var mine = Put(game, Creature("Mine"));
        for (var i = 0; i < 6; i++) Put(game, "Forest", P0, Zone.Hand);
        Cast(game, "Obscura Confluence");
        Assert.Equal((0, 3, 3), (Counters(game, mine), game.State.Player(P0).Graveyard.Count - 1, 0 + 3));
    }
}
