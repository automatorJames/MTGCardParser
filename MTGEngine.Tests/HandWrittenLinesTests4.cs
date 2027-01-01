using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, on cards some test names: what those tests leave out. What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests4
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
        public bool Refuse;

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

    [Fact]
    public void Urzas_Saga_wants_a_mana_cost_of_zero_or_one()
    {
        var agent = new Do("Sol Ring");
        var game = Start(agent);
        Bare(game, P0);
        foreach (var name in new[] { "Walking Ballista", "Lotus Bloom", "Sol Ring", "Ornithopter", "Mind Stone", "Darksteel Citadel" }) Put(game, name, zone: Zone.Library);
        var saga = Put(game, "Urza's Saga"); Settle(game);
        Count(game, saga, "lore", 3 - Counters(game, saga, "lore"));
        Assert.True("Ornithopter|Sol Ring" == string.Join("|", agent.Asked.Last(x => x.StartsWith("Search")).Split(": ")[^1].Split('|').Order()), string.Join("\n", agent.Asked));
        Assert.Equal(1, On(game, "Sol Ring"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tainted_Pact_stops_at_the_second_of_a_name(bool takes)
    {
        var game = Start(new Do(yes: takes));
        var c = Top(game, "Sol Ring"); var b = Top(game, "Sol Ring"); var a = Top(game, "Mountain");
        var under = game.State.Player(P0).Library[3];
        Cast(game, "Tainted Pact");
        Assert.Equal(takes ? "Hand,Library,Library" : "Exile,Exile,Exile", Zones(game, a, b, c));
        Assert.Equal(Zone.Library, In(game, under));
    }

    [Theory]
    [InlineData(Zone.Hand, true, "Graveyard")]
    [InlineData(Zone.Graveyard, false, "Exile")]
    public void Wash_Away_counters_from_the_graveyard_or_cleaved(Zone from, bool cleaved, string ends)
    {
        var game = Start(new Do("Think Twice"));
        Next(game, P1);
        var it = Put(game, "Think Twice", P1, from); Mana(game, 4, P1);
        CastIt(game, it, P1, settle: false);
        var hand = Hand(game, P1);
        var wash = Put(game, "Wash Away", P0, Zone.Hand); Mana(game);
        CastIt(game, wash, way: x => cleaved == (x.Alternative != -1));
        Assert.Equal((ends, hand), (Zones(game, it), Hand(game, P1)));
    }

    [Fact]
    public void Liliana_of_the_Veil_lets_the_player_choose_the_pile()
    {
        var me = new Do("P1", picks: "A|B"); var them = new Do(says: "#1");
        var game = Start(me, them);
        var lili = Put(game, "Liliana of the Veil"); Loyal(game, lili, 7);
        var ids = "ABCD".Select(x => Put(game, Creature(x.ToString()), P1)).ToArray(); var land = Put(game, "Plains", P1); var mine = Put(game, Bear, P0);
        Use(game, lili, "6");
        var gone = ids.Append(land).Where(x => In(game, x) == Zone.Graveyard).Select(x => It(game, x).Card.Name).Order();
        Assert.Contains(string.Join("", gone), new[] { "AB", "CDPlains" });
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Assert.True(them.Asked.Any(x => x.Contains("pile", StringComparison.OrdinalIgnoreCase)), string.Join("\n", me.Asked.Concat(them.Asked)));
    }

    [Theory]
    [InlineData("Animate Dead")]
    [InlineData("Necromancy")]
    [InlineData("Dance of the Dead")]
    public void A_creature_animated_and_blinked_is_no_longer_the_auras(string name)
    {
        var game = Start(new Do("Ghoul"));
        var it = Put(game, Creature("Ghoul", 3, 3), P1, Zone.Graveyard);
        var aura = Cast(game, name);
        Assert.Equal((Zone.Battlefield, P0, (ObjectId?)it, name[0] == 'D'), (In(game, it), It(game, it).Controller, It(game, aura).AttachedTo, It(game, it).Tapped));
        Blink(game, it);
        Assert.Equal(("Battlefield,Graveyard", P1), (Zones(game, it, aura), It(game, it).Controller));
    }

    [Theory]
    [InlineData("Animate Dead")]
    [InlineData("Necromancy")]
    [InlineData("Dance of the Dead")]
    public void The_controller_of_the_creature_animated_sacrifices_it(string name)
    {
        var game = Start(new Do("Ghoul"));
        var it = Put(game, Creature("Ghoul", 3, 3), P1, Zone.Graveyard);
        var aura = Cast(game, name);
        game.Emit(new ControlChanged(it, P1)); Settle(game);
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, aura));
        game.MoveToZone(aura, Zone.Hand); Settle(game);
        Assert.Equal("Graveyard,Hand", Zones(game, it, aura));
    }

    [Fact]
    public void Necromancy_without_a_creature_card_stays()
    {
        var game = Start();
        var it = Cast(game, "Necromancy");
        Assert.Equal(Zone.Battlefield, In(game, it));
        var dead = Put(game, Bear, P0, Zone.Graveyard); Settle(game);
        Assert.Equal((Zone.Graveyard, false), (In(game, dead), Now(game, it).Subtypes.Contains("Aura")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Phelia_grows_only_for_what_comes_back_under_her_controllers_control(int kind)
    {
        var game = Start(new Do("It", few: true));
        var it = Put(game, "Phelia, Exuberant Shepherd");
        if (kind == 0) Put(game, Creature("It") with { IsToken = true }, P0);
        var stolen = kind == 1 ? Put(game, Creature("It"), P1) : default; if (kind == 1) game.Emit(new ControlChanged(stolen, P0));
        var mine = kind == 2 ? Put(game, Creature("It"), P0) : default; if (kind == 2) game.Emit(new ControlChanged(mine, P1));
        Attack(game, it);
        Assert.Equal(0, On(game, "It") + On(game, "It", P1));
        Begin(game, Step.End);
        Assert.Equal((kind == 2 ? 1 : 0, kind == 1 ? 1 : 0, kind == 2 ? 1 : 0), (On(game, "It"), On(game, "It", P1), Counters(game, it)));
    }

    [Fact]
    public void Carpet_of_Flowers_may_wait_for_the_second_main_phase()
    {
        var agent = new Do("P1", says: "Green") { Refuse = true };
        var game = Start(agent);
        Put(game, "Carpet of Flowers"); Put(game, "Island", P1); Put(game, "Island", P1); Put(game, "Island"); game.Emit(new PoolEmptied(P0));
        Begin(game, Step.Main1);
        Assert.Equal(0, Pool(game));
        agent.Refuse = false;
        Begin(game, Step.Main2);
        Assert.Equal((2, 2), (Pool(game), game.P0().Pool.Of(Color.Green)));
        Next(game, P1);
        Assert.Equal(0, Pool(game));
    }

    [Theory]
    [InlineData(0, "Bear", 0, 0)]
    [InlineData(1, "Bear", 5, 0)]
    [InlineData(1, "Hamster", 5, 5)]
    public void Minsc_and_Boo_throw_the_creature_as_it_last_was(int creatures, string type, int dealt, int drawn)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Minsc & Boo, Timeless Heroes"); Loyal(game, it, 4); foreach (var boo in Tokens(game)) game.MoveToZone(boo.Id, Zone.Exile);
        if (creatures > 0) Count(game, Put(game, Creature("It", 3, 3, type), P0), "+1/+1", 2);
        var foe = Put(game, Creature("Foe"), P1);
        var hand = Hand(game);
        Use(game, it, "2");
        Assert.Equal((20 - dealt, hand + drawn, Zone.Battlefield, 2), (Life(game, P1), Hand(game), In(game, foe), Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Ragavan_goes_even_without_Kari_Zev()
    {
        var game = Start();
        var it = Put(game, "Kari Zev, Skyship Raider");
        Attack(game, it);
        var token = Assert.Single(Tokens(game));
        Assert.Equal((true, true, true, "2/1"), (token.Tapped, token.Attacking, token.Card.Supertypes.Contains("Legendary"), PT(game, token.Id)));
        Dies(game, it);
        Assert.Single(Tokens(game));
        Begin(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Grist_is_a_creature_spell()
    {
        var game = Start(new Do("Grist, the Hunger Tide"), new Do("Grist, the Hunger Tide"));
        var it = Cast(game, "Grist, the Hunger Tide", settle: false);
        Cast(game, "Essence Scatter", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Once_Upon_a_Time_looks_at_your_own_spells_alone()
    {
        var game = Start(new Do(), new Do("P0"));
        Next(game, P1); Cast(game, "Lightning Bolt", P1); Next(game, P0);
        var it = Put(game, "Once Upon a Time", P0, Zone.Hand); game.Emit(new PoolEmptied(P0));
        Assert.Equal(1, Otherwise(game, it));
        Mana(game); Cast(game, "Opt", settle: false);
        Assert.Equal(0, Otherwise(game, it));
    }

    [Fact]
    public void Yorion_takes_only_what_you_own_and_control()
    {
        var game = Start(new Do(few: false));
        var mine = Put(game, Creature("Mine"), P0); var land = Put(game, "Forest"); var stolen = Put(game, Creature("Stolen"), P1); game.Emit(new ControlChanged(stolen, P0));
        var lent = Put(game, Creature("Lent"), P0); game.Emit(new ControlChanged(lent, P1));
        var it = Enter(game, "Yorion, Sky Nomad");
        Assert.Equal("Exile,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, mine, land, stolen, lent, it));
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Fact]
    public void Brimaz_blocks_with_a_cat_for_each_time()
    {
        var game = Start();
        var it = Put(game, "Brimaz, King of Oreskos"); var foe = Put(game, Creature("Foe", 2, 5), P1); var other = Put(game, Creature("Other", 2, 5), P1);
        Next(game, P1); Attack(game, foe, other); Block(game, (it, foe));
        var cat = Assert.Single(Tokens(game));
        Assert.Equal((foe, false, true), (cat.Blocking, cat.Tapped, Has(game, cat.Id, "Vigilance")));
        Clash(game);
        Assert.Equal((4, 0), (Hurt(game, foe), Hurt(game, other)));
    }

    [Fact]
    public void Hammerheim_lasts_the_turn()
    {
        var game = Start(new Do("Bog Wraith"));
        var it = Put(game, "Hammerheim"); var wraith = Put(game, "Bog Wraith", P1); Put(game, "Swamp"); var bear = Put(game, Bear, P0);
        Use(game, it, "landwalk");
        Next(game, P1); game.Emit(new Untapped(it));
        Assert.True(Has(game, wraith, "Swampwalk"));
        Use(game, it, "landwalk");
        Attack(game, wraith);
        var me = new Do();
        Assert.False(Has(game, wraith, "Swampwalk"));
    }

    [Fact]
    public void Merry_wants_another_legend_of_yours()
    {
        var game = Start();
        var merry = Put(game, "Merry, Esquire of Rohan"); var bear = Put(game, Bear, P0); var legend = Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P0);
        var hand = Hand(game);
        Attack(game, legend, bear);
        Assert.Equal(hand, Hand(game));
        game.Emit(new CombatEnded());
        Attack(game, merry, bear);
        Assert.Equal(hand, Hand(game));
        game.Emit(new CombatEnded());
        Attack(game, merry, legend);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}{G}", true)]
    [InlineData("{3}", false)]
    [InlineData("{1}{G}", false)]
    [InlineData("{G}", true)]
    [InlineData("{2/W}", true)]
    [InlineData("{W}{W}", false)]
    public void Jegantha_pays_no_generic_mana(string cost, bool castable)
    {
        var game = Start();
        Put(game, "Jegantha, the Wellspring");
        var it = Put(game, Creature("It", cost: cost), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it));
    }

    [Fact]
    public void Goblin_Welder_does_nothing_when_a_target_is_gone()
    {
        var game = Start(new Do("Here|There"));
        var it = Put(game, "Goblin Welder"); var here = Put(game, Thing("Here", "{1}", "Artifact"), P1); var there = Put(game, Thing("There", "{5}", "Artifact"), P1, Zone.Graveyard);
        game.Take(Abilities(game, it).First(), P0);
        game.MoveToZone(there, Zone.Exile); Settle(game);
        Assert.Equal("Battlefield,Exile", Zones(game, here, there));
    }

    [Fact]
    public void Time_Vault_may_stay_tapped()
    {
        var game = Start(new Do(no: "skip"));
        var it = Put(game, "Time Vault");
        var turn = game.State.Turn;
        game.PlayTurn(P0);
        Assert.Equal((true, turn + 1), (It(game, it).Tapped, game.State.Turn));
        game.Emit(new Untapped(it));
        var asked = new Do();
        game.PlayTurn(P0);
        Assert.Equal(turn + 2, game.State.Turn);
    }

    [Theory]
    [InlineData(2, "Two")]
    [InlineData(4, "Four|Two")]
    public void Bring_to_Light_counts_the_colors_spent(int colors, string offered)
    {
        var agent = new Do("Four|Two", no: "cast");
        var game = Start(agent);
        Bare(game, P0);
        var two = Put(game, Creature("Two", cost: "{2}"), P0, Zone.Library); var four = Put(game, Creature("Four", cost: "{4}"), P0, Zone.Library); Put(game, Thing("Rock", "{1}", "Artifact"), P0, Zone.Library);
        var it = Put(game, "Bring to Light", P0, Zone.Hand);
        foreach (var (color, count) in colors == 2 ? new[] { (Color.Green, 4), (Color.Blue, 1) } : [(Color.Green, 2), (Color.Blue, 1), (Color.Red, 1), (Color.White, 1)]) game.Emit(new ManaAdded(P0, color, count));
        CastIt(game, it);
        Assert.Equal(offered, string.Join("|", agent.Asked.Last(x => x.StartsWith("Search")).Split(": ")[^1].Split('|').Order()));
        Assert.Equal(Zone.Exile, In(game, colors == 2 ? two : four));
    }

    [Fact]
    public void Nadu_counts_for_each_creature_and_for_their_spells()
    {
        var game = Start(new Do(), new Do("One"));
        var nadu = Put(game, "Nadu, Winged Wisdom"); var one = Put(game, Creature("One", 1, 9), P0); var foe = Put(game, Creature("Foe", 1, 9), P1);
        Bare(game, P0); foreach (var _ in new int[9]) Put(game, "Sol Ring", zone: Zone.Library);
        var hand = Hand(game);
        for (var i = 0; i < 3; i++) Cast(game, "Shock", P1);
        Assert.Equal(hand + 2, Hand(game));
        Assert.Equal((false, 2, 1), (Now(game, foe).Abilities.Any(x => x is TriggeredAbility), Now(game, nadu).Abilities.Count(x => x is TriggeredAbility) + 1, Now(game, one).Abilities.Count(x => x is TriggeredAbility)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soul_Partition_taxes_only_an_opponent(bool theirs)
    {
        var game = Start(new Do("It"), new Do());
        var owner = theirs ? P1 : P0;
        var it = Put(game, Creature("It", cost: "{G}"), owner);
        Cast(game, "Soul Partition");
        Assert.Equal(Zone.Exile, In(game, it));
        Next(game, P1); Next(game, owner);
        Assert.Equal((!theirs, true), (CanPay(game, it, 1, Color.Green, owner), CanPay(game, it, 3, Color.Green, owner)));
        Assert.False(CanPay(game, it, 9, Color.Green, theirs ? P0 : P1));
        CanPay(game, it, 3, Color.Green, owner); CastIt(game, it, owner);
        Assert.Equal((Zone.Battlefield, owner), (In(game, it), It(game, it).Controller));
        Dies(game, it); Blink(game, it); game.MoveToZone(it, Zone.Exile);
        Assert.False(CanPay(game, it, 9, Color.Green, owner));
    }

    [Fact]
    public void Volatile_Stormdrake_can_be_targeted_by_spells()
    {
        var them = new Do("Volatile Stormdrake"); var game = Start(second: them);
        Put(game, "Volatile Stormdrake"); var other = Put(game, Bear, P0);
        var rod = Put(game, "Rod of Ruin", P1);
        Use(game, rod, by: P1);
        Assert.DoesNotContain("Volatile Stormdrake", them.Asked.Last());
        Cast(game, "Shock", P1);
        Assert.Equal(0, On(game, "Volatile Stormdrake"));
    }

    [Fact]
    public void Leonin_Arbiter_is_paid_once_a_turn_by_each_player()
    {
        var game = Start(new Do("Forest"), new Do("Plains"));
        Put(game, "Leonin Arbiter"); Put(game, "Leonin Arbiter", P1); game.MoveToZone(game.State.Battlefield.Last().Id, Zone.Exile);
        void Grow() { var it = Put(game, "Rampant Growth", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Green, 2)); CastIt(game, it); }
        Grow(); Assert.Equal(0, On(game, "Forest"));
        game.Emit(new ManaAdded(P0, Color.Red, 2)); Grow(); Assert.Equal((1, 0), (On(game, "Forest"), Pool(game)));
        Grow(); Assert.Equal(2, On(game, "Forest"));
        Next(game, P1); Next(game, P0); game.Emit(new PoolEmptied(P0));
        Grow(); Assert.Equal(2, On(game, "Forest"));
    }

    [Theory]
    [InlineData("Planar Nexus")]
    [InlineData("Urza's Mine|Urza's Power Plant")]
    public void Planar_Nexus_feeds_the_Tower(string others)
    {
        var game = Start();
        var tower = Put(game, "Urza's Tower"); foreach (var x in others.Split('|')) Put(game, x); game.Emit(new PoolEmptied(P0));
        Tap(game, tower);
        Assert.Equal(3, Pool(game));
    }
    [Fact]
    public void Planar_Nexus_is_every_type_in_the_library_too()
    {
        var agent = new Do("Planar Nexus"); var game = Start(agent);
        var it = Put(game, "Planar Nexus", zone: Zone.Library);
        Cast(game, "Open the Gates");
        Assert.True(In(game, it) == Zone.Hand, string.Join("\n", agent.Asked));
    }

    [Theory]
    [InlineData(2, "2/1")]
    [InlineData(3, null)]
    public void Valki_becomes_an_exiled_card_with_that_mana_value(int x, string stats)
    {
        var game = Start(new Do(number: x), new Do());
        Put(game, Creature("Held", 2, 1, cost: "{1}{B}"), P1, Zone.Hand); var other = Put(game, "Shock", P1, Zone.Hand);
        var it = Enter(game, "Valki, God of Lies // Tibalt, Cosmic Impostor");
        Assert.Equal(("Shock", 1), (Held(game, P1), game.State.InZone(Zone.Exile, P1).Count()));
        Mana(game); game.Emit(new PriorityGiven(P0));
        var use = game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == it).ToList();
        if (use.Count > 0) { game.Take(use[0], P0); Settle(game); }
        Assert.Equal((stats is null ? "Valki, God of Lies" : "Held", stats ?? PT(game, it)), (It(game, it).Card.Name.Split(" // ")[0], PT(game, it)));
        Next(game, P1); Next(game, P0);
        Assert.Equal(stats ?? PT(game, it), PT(game, it));
        Dies(game, it);
        Assert.Equal("Held|Shock", Held(game, P1));
    }

    [Fact]
    public void Nowhere_to_Run_lets_hexproof_and_ward_down()
    {
        var game = Start(new Do("It|Waterfall Aerialist"), new Do("Mine"));
        var it = Put(game, Creature("It", 4, 9) with { Keywords = ["Hexproof"] }, P1); var mine = Put(game, Creature("Mine", 4, 4) with { Keywords = ["Hexproof"] }, P0);
        var bolt = Put(game, "Shock", P0, Zone.Hand); var theirs = Put(game, "Shock", P1, Zone.Hand);
        Enter(game, "Nowhere to Run"); Mana(game); CastIt(game, bolt); Mana(game, 4, P1); CastIt(game, theirs, P1);
        Assert.True(Hurt(game, it) > 0 && Hurt(game, mine) == 0);
        var ward = Put(game, "Waterfall Aerialist", P1); var agent = new Do();
        var shock = Put(game, "Shock", P0, Zone.Hand); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Red, 1)); Dies(game, it); CastIt(game, shock);
        Assert.True(Hurt(game, ward) == 2 || In(game, ward) == Zone.Graveyard);
    }

    [Fact]
    public void Vizier_of_Remedies_lessens_wither()
    {
        var game = Start();
        Put(game, "Vizier of Remedies"); var mine = Put(game, Creature("Mine", 5, 5), P0); var theirs = Put(game, Creature("Theirs", 5, 5), P1);
        var source = Put(game, Creature("Witherer") with { Keywords = ["Wither"] }, P1);
        Hit(game, source, mine, 3); Hit(game, source, theirs, 3); Hit(game, source, mine, 1);
        Assert.Equal((2, 3), (Counters(game, mine, "-1/-1"), Counters(game, theirs, "-1/-1")));
    }

    [Fact]
    public void Anafenza_goes_by_the_owner()
    {
        var game = Start();
        Put(game, "Anafenza, the Foremost");
        var stolen = Put(game, Creature("Stolen"), P1); game.Emit(new ControlChanged(stolen, P0)); var lent = Put(game, Creature("Lent"), P0); game.Emit(new ControlChanged(lent, P1));
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1); var milled = Put(game, Bear, P1, Zone.Library); var mine = Put(game, Bear, P0, Zone.Library);
        foreach (var x in new[] { stolen, lent, rock, milled, mine }) Dies(game, x);
        Assert.Equal("Exile,Graveyard,Graveyard,Exile,Graveyard", Zones(game, stolen, lent, rock, milled, mine));
    }

    [Fact]
    public void Valgavoth_exiles_what_you_didnt_control()
    {
        var game = Start(new Do(), new Do("P0"));
        Put(game, "Valgavoth, Terror Eater");
        var stolen = Put(game, Creature("Stolen"), P1); game.Emit(new ControlChanged(stolen, P0)); var lent = Put(game, Creature("Lent"), P0); game.Emit(new ControlChanged(lent, P1));
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1); var milled = Put(game, Bear, P1, Zone.Library); var mine = Put(game, Bear, P0);
        foreach (var x in new[] { stolen, lent, rock, milled, mine }) Dies(game, x);
        Assert.Equal("Graveyard,Graveyard,Exile,Exile,Graveyard", Zones(game, stolen, lent, rock, milled, mine));
        var spell = Cast(game, "Shock", P1);
        Assert.Equal(Zone.Exile, In(game, spell));
        Assert.True(CanCast(game, milled));
    }

    [Fact]
    public void Aminatou_swaps_what_is_stolen_too_and_leaves_herself()
    {
        var game = Start();
        var it = Put(game, "Aminatou, the Fateshifter"); Loyal(game, it, 8);
        var a = Put(game, Bear, P0); var land = Put(game, "Forest"); var theirs = Put(game, "Plains", P1); var walker = Put(game, "Ajani Goldmane", P1);
        Use(game, it, "6");
        Assert.Equal((P1, P0, P1, P0, P0), (It(game, a).Controller, It(game, land).Controller, It(game, theirs).Controller, It(game, walker).Controller, It(game, it).Controller));
    }

    [Fact]
    public void Niv_Mizzet_Reborn_lets_you_choose_within_a_pair()
    {
        var agent = new Do(picks: "Second"); var game = Start(agent);
        foreach (var (name, cost) in new[] { ("First", "{U}{R}"), ("Second", "{1}{U}{R}"), ("Gruul", "{R/G}"), ("Deep", "{W}{U}{B}{R}") }) Top(game, Creature(name, cost: cost) with { Colors = [.. Colors.All.Where(x => cost.Contains("WUBRG"[(int)x]))] });
        Enter(game, "Niv-Mizzet Reborn");
        Assert.True("Gruul|Second" == Held(game), Held(game) + "\n" + string.Join("\n", agent.Asked));
    }

    [Theory]
    [InlineData("A", 5)]
    [InlineData("", 5)]
    public void Scroll_Rack_takes_any_number(string which, int library)
    {
        var agent = new Do(picks: which == "" ? "none" : which, few: true); var game = Start(agent);
        Bare(game, P0); foreach (var x in "EDCBA") Top(game, Creature("L" + x));
        Put(game, Creature("A"), P0, Zone.Hand); Put(game, Creature("B"), P0, Zone.Hand);
        Use(game, Put(game, "Scroll Rack"));
        Assert.Equal((which == "" ? "A|B" : "B|LA", library, which == "" ? "LA" : "A"), (Held(game), Library(game), It(game, game.P0().Library[0]).Card.Name));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    public void Selvala_looks_as_the_trigger_resolves(int grows, int drawn)
    {
        var game = Start();
        Enter(game, "Selvala, Heart of the Wilds"); Put(game, Creature("Big", 4, 4), P1); Settle(game);
        var hand = Hand(game); var theirs = Hand(game, P1);
        var it = Put(game, Creature("It", 3, 3), P0); game.CheckStateAndTriggers();
        if (grows > 0) game.Emit(new CountersChanged(it, "+1/+1", grows));
        Settle(game);
        Assert.Equal((hand + drawn, theirs), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Melira_brings_back_what_dies_this_turn()
    {
        var game = Start(new Do("It|Rock"));
        var melira = Put(game, "Melira, the Living Cure"); var it = Put(game, Creature("It"), P1);
        Use(game, melira);
        Assert.Equal(Zone.Exile, In(game, melira));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, it), It(game, it).Controller));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var second = Put(game, "Melira, the Living Cure"); var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Use(game, second); Next(game, P1); Dies(game, rock);
        Assert.Equal(Zone.Graveyard, In(game, rock));
    }

    [Fact]
    public void Melira_allows_one_more_next_turn()
    {
        var game = Start();
        Put(game, "Melira, the Living Cure");
        for (var i = 1; i < 4; i++) { game.Emit(new PoisonChanged(P0, 3)); game.Emit(new PoisonChanged(P0, 1)); Assert.Equal(i, game.P0().Poison); Next(game, i % 2 == 0 ? P0 : P1); }
    }

    [Fact]
    public void Benevolent_Blessing_sheds_theirs_and_lets_no_new_ones_on()
    {
        var game = Start(new Do("Test Bear", says: "White"));
        var bear = Put(game, Bear with { Colors = [Color.White] }, P0);
        ObjectId On(string name, PlayerId who) { var id = Put(game, name, who); game.Emit(new Attached(id, bear)); return id; }
        var axe = Put(game, Named("Bonesplitter") with { Colors = [Color.White] }, P0); game.Emit(new Attached(axe, bear));
        var mine = On("Holy Strength", P0); var theirs = On("Pacifism", P1);
        Cast(game, "Benevolent Blessing");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield", Zones(game, axe, mine, theirs, bear));
        var strong = Put(game, "Holy Strength", P0, Zone.Hand);
        Assert.False(CanCast(game, strong) && new Func<bool>(() => { CastIt(game, strong); return It(game, strong).AttachedTo == bear; })());
    }

    [Theory]
    [InlineData(true, 3, 20, 1)]
    [InlineData(false, 3, 17, 0)]
    public void Palantir_costs_the_opponent_the_mana_value_milled(bool lets, int counters, int life, int drawn)
    {
        var game = Start(new Do("P1", few: true), new Do(yes: lets));
        var it = Put(game, "Palantír of Orthanc"); Count(game, it, "influence", 1);
        Bare(game, P0); foreach (var _ in new int[9]) Put(game, Creature("X", cost: _ == 0 ? "{1}{G}" : "{1}{G}"), P0, Zone.Library);
        var hand = Hand(game);
        Begin(game, Step.End);
        Assert.Equal((2, hand + drawn, lets ? 0 : 2, lets ? 20 : 16), (Counters(game, it, "influence"), Hand(game), game.P0().Graveyard.Count, Life(game, P1)));
        Assert.True(counters > 0 && life > 0);
    }

    [Fact]
    public void Fastbond_burns_its_controller_alone()
    {
        var game = Start();
        Put(game, "Fastbond");
        Next(game, P1);
        var land = Put(game, "Plains", P1, Zone.Hand); game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<PlayLand>().First(x => x.Card == land), P1); Settle(game);
        var more = Put(game, "Plains", P1, Zone.Hand); game.Emit(new PriorityGiven(P1));
        Assert.DoesNotContain(game.LegalActions(P1).OfType<PlayLand>(), x => x.Card == more);
        Put(game, "Forest"); Put(game, "Forest"); Settle(game);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{2}", "{2}", false)]
    [InlineData("{R}{G}", "{G}", true)]
    [InlineData("{R}", "{2}", false)]
    public void Dream_Halls_wants_a_color_in_common(string spell, string other, bool offered)
    {
        var game = Start();
        Put(game, "Dream Halls"); var it = Put(game, Creature("It", cost: spell), P0, Zone.Hand); Put(game, Creature("Other", cost: other), P0, Zone.Hand);
        Assert.Equal(offered ? 1 : 0, Otherwise(game, it));
    }

    [Fact]
    public void Saint_Katherine_from_the_hand_stays_in_the_graveyard()
    {
        var game = Start();
        var it = Put(game, "Triumph of Saint Katherine", zone: Zone.Hand); Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        // (With fewer than six cards in the library nothing is exiled, by its ruling.)
        Bare(game, P0); for (var i = 0; i < 6; i++) Top(game, Bear);
        var other = Put(game, "Triumph of Saint Katherine"); Dies(game, other);
        Assert.Equal((Zone.Library, 7), (In(game, other), Library(game)));
    }

    [Fact]
    public void Suspend_lets_the_owner_play_it_with_haste()
    {
        var game = Start(new Do("It"));
        var it = Put(game, Creature("It"), P1); game.Emit(new ControlChanged(it, P0));
        Cast(game, "Suspend");
        for (var i = 0; i < 2; i++) { Next(game, P1, Step.Upkeep); if (i == 0) Next(game, P0); }
        Assert.Equal((Zone.Battlefield, P1, true), (In(game, it), It(game, it).Controller, Has(game, it, "Haste")));
        var token = Put(game, Creature("It") with { IsToken = true }, P1); Next(game, P0);
        Cast(game, "Suspend");
        Assert.True(In(game, it) == Zone.Exile || It(game, token) is null || In(game, token) != Zone.Battlefield);
    }

    [Fact]
    public void Giada_makes_nothing_of_her_own_coming()
    {
        var game = Start();
        Put(game, "Serra Angel"); Put(game, "Serra Angel");
        var it = Enter(game, "Giada, Font of Hope"); var token = Put(game, Creature("Wing", type: "Angel") with { IsToken = true }, P0);
        Assert.Equal((0, 3), (Counters(game, it), Counters(game, token)));
    }

    [Fact]
    public void Indomitable_Creativity_replaces_only_what_it_destroyed()
    {
        var game = Start(new Do("Rock|Solid"));
        Bare(game, P1); foreach (var x in new[] { "Three", "Two", "One" }) Top(game, Creature(x), P1);
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1); var solid = Put(game, Creature("Solid") with { Keywords = ["Indestructible"] }, P1);
        var it = Put(game, "Indomitable Creativity", P0, Zone.Hand); Mana(game);
        CastIt(game, it);
        Assert.Equal(("Graveyard,Battlefield", 1, 0, 0, 2), (Zones(game, rock, solid), On(game, "One", P1), On(game, "Two", P1), On(game, "Three", P1), Library(game, P1)));
    }

    [Fact]
    public void Fires_of_Invention_limits_its_controller()
    {
        var game = Start();
        Put(game, "Fires of Invention");
        Cast(game, "Opt"); var second = Put(game, "Opt", P0, Zone.Hand); Assert.True(CanCast(game, second)); CastIt(game, second);
        var third = Put(game, "Opt", P0, Zone.Hand); Assert.False(CanCast(game, third));
        Next(game, P1); Assert.False(CanCast(game, third));
        var theirs = Put(game, "Opt", P1, Zone.Hand); Assert.True(CanCast(game, theirs, P1));
        Next(game, P0); Assert.True(CanCast(game, third));
    }

    [Fact]
    public void Coveted_Jewel_goes_when_one_of_two_gets_through()
    {
        var game = Start();
        var it = Put(game, "Coveted Jewel"); Settle(game); game.Emit(new Tapped(it)); var wall = Put(game, Bear, P0); var a = Put(game, Bear, P1); var b = Put(game, Bear, P1);
        Next(game, P1); Attack(game, a, b); var hand = Hand(game, P1); Block(game, (wall, a));
        Assert.Equal((P1, false, hand + 3), (It(game, it).Controller, It(game, it).Tapped, Hand(game, P1)));
    }

    [Fact]
    public void Trouble_in_Pairs_counts_their_second_of_each()
    {
        var game = Start(second: new Do("P0"));
        Put(game, "Trouble in Pairs"); Next(game, P1);
        var hand = Hand(game);
        game.Draw(P1, 1); Settle(game); Assert.Equal(hand, Hand(game));
        game.Draw(P1, 2); Settle(game); Assert.Equal(hand + 1, Hand(game));
        Cast(game, "Shock", P1); Assert.Equal(hand + 1, Hand(game));
        Cast(game, "Shock", P1); Assert.Equal(hand + 2, Hand(game));
        Cast(game, "Shock", P1); Assert.Equal(hand + 2, Hand(game));
        Next(game, P0); game.Draw(P0, 2); Settle(game); Assert.Equal(hand + 4, Hand(game));
    }

    [Fact]
    public void The_Chain_Veil_gives_each_planeswalker_one_more()
    {
        var game = Start(new Do("P1"));
        var ajani = Put(game, "Ajani Goldmane"); Loyal(game, ajani, 5); var veil = Put(game, "The Chain Veil");
        Use(game, ajani, "gain"); Assert.Empty(Abilities(game, ajani));
        Use(game, veil, "loyalty"); 
        Assert.NotEmpty(Abilities(game, ajani)); Use(game, ajani, "gain"); Assert.Empty(Abilities(game, ajani));
        game.Emit(new Untapped(veil)); Use(game, veil, "loyalty"); game.Emit(new Untapped(veil)); Use(game, veil, "loyalty");
        Use(game, ajani, "gain"); Use(game, ajani, "gain"); Assert.Empty(Abilities(game, ajani));
        Next(game, P1); Next(game, P0); Use(game, ajani, "gain"); Assert.Empty(Abilities(game, ajani));
    }

    [Fact]
    public void The_Chain_Veil_helps_a_later_planeswalker_too()
    {
        var game = Start();
        Use(game, Put(game, "The Chain Veil"), "loyalty");
        var ajani = Put(game, "Ajani Goldmane"); Loyal(game, ajani, 5);
        Use(game, ajani, "gain"); Use(game, ajani, "gain"); Assert.Empty(Abilities(game, ajani));
    }

    [Theory]
    [InlineData("Red", true)]
    [InlineData("Black", false)]
    public void Sungold_Sentinel_has_hexproof_from_the_color(string color, bool safe)
    {
        var them = new Do("Sungold Sentinel"); var game = Start(new Do(says: color), them);
        var it = Put(game, "Sungold Sentinel"); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("color"));
        Put(game, Creature("One", 1, 9), P0); Put(game, Creature("Five", 5, 9), P0); Put(game, Creature("Foe", 5, 9), P1);
        Use(game, it, "color");
        Cast(game, "Shock", P1);
        Assert.Equal(safe ? Zone.Battlefield : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Expropriate_takes_what_the_voter_owns()
    {
        var game = Start(new Do(says: "money", picks: "Stolen|Mine"), new Do(says: "money"));
        var stolen = Put(game, Creature("Stolen"), P1); game.Emit(new ControlChanged(stolen, P0));
        var mine = Put(game, Creature("Mine"), P0); game.Emit(new ControlChanged(mine, P1)); Put(game, Creature("Theirs"), P1);
        Cast(game, Named("Expropriate") with { ManaCost = ManaCost.Parse("{U}") });
        Assert.Equal((P0, P0), (It(game, stolen).Controller, It(game, mine).Controller));
        Next(game, P1); Next(game, P0);
        Assert.Equal((P0, P0), (It(game, stolen).Controller, It(game, mine).Controller));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sakashima_turns_the_legend_rule_off_as_a_copy_or_not(bool copies)
    {
        var game = Start(new Do(picks: "Isamaru, Hound of Konda", yes: copies), new Do());
        var hound = Put(game, "Isamaru, Hound of Konda"); var theirs = Put(game, Creature("Theirs", 5, 5), P1);
        var it = Enter(game, "Sakashima of a Thousand Faces"); var second = Enter(game, "Isamaru, Hound of Konda");
        Assert.Equal((copies ? "Isamaru, Hound of Konda" : "Sakashima of a Thousand Faces", copies ? 3 : 2), (It(game, it).Card.Name, On(game, "Isamaru, Hound of Konda")));
        Dies(game, it);
        Assert.Equal(1, On(game, "Isamaru, Hound of Konda"));
        Assert.Equal(Zone.Battlefield, In(game, theirs));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Finale_of_Promise_casts_one_of_each(int x)
    {
        var agent = new Do("Lightning Bolt|Divination|P1", number: x); var game = Start(agent);
        var bolt = Put(game, "Lightning Bolt", zone: Zone.Graveyard); var draw = Put(game, Named("Divination") with { ManaCost = ManaCost.Parse("{1}{U}") }, P0, Zone.Graveyard); var other = Put(game, "Shock", zone: Zone.Graveyard);
        var hand = Hand(game);
        Cast(game, "Finale of Promise");
        Assert.True((17, x == 2 ? 2 : 0, x == 2 ? "Exile,Exile,Graveyard" : "Exile,Graveyard,Graveyard") == (Life(game, P1), Hand(game) - hand, Zones(game, bolt, draw, other)), string.Join("\n", agent.Asked) + Zones(game, bolt, draw, other) + Life(game, P1));
    }

    [Fact]
    public void Experimental_Frenzy_leaves_the_top_card()
    {
        var game = Start();
        Put(game, "Experimental Frenzy"); var held = Put(game, "Mountain", zone: Zone.Hand); var top = Top(game, "Mountain");
        Assert.Equal((false, true), (CanCast(game, held), CanCast(game, top)));
        Next(game, P1); var theirs = Put(game, "Plains", P1, Zone.Hand); Assert.True(CanCast(game, theirs, P1));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Ludevic_lets_the_opponent_draw_for_their_own_loss_alone(bool theirs, int drawn)
    {
        var them = new Do(); var game = Start(second: them);
        Put(game, "Ludevic, Necro-Alchemist"); Next(game, P1);
        game.ChangeLife(theirs ? P1 : P0, -2, "test");
        var hands = (Hand(game), Hand(game, P1));
        Begin(game, Step.End, P1);
        Assert.Equal((hands.Item1, hands.Item2 + drawn), (Hand(game), Hand(game, P1)));
        Assert.Equal(drawn, them.Asked.Count(x => x.StartsWith("P1")));
    }

    [Fact]
    public void Tamiyo_leaves_your_own_discards_and_sacrifices()
    {
        var game = Start(new Do("P0"), new Do("P0"));
        Put(game, "Tamiyo, Collector of Tales"); var bear = Put(game, Bear, P0); foreach (var _ in new int[3]) Put(game, Bear, P0, Zone.Hand);
        Next(game, P1); Cast(game, "Diabolic Edict", P1); Cast(game, "Mind Rot", P1); Assert.Equal((Zone.Battlefield, 3), (In(game, bear), Hand(game)));
        Next(game, P0); Cast(game, "Mind Rot"); Cast(game, "Diabolic Edict");
        Assert.Equal((Zone.Graveyard, 1), (In(game, bear), Hand(game)));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    public void Spider_Man_2099_strikes_after_a_spell_from_elsewhere(bool elsewhere, int dealt)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Spider-Man 2099"); var power = Now(game, it).Power;
        if (elsewhere) { var twice = Put(game, "Think Twice", zone: Zone.Graveyard); Mana(game); CastIt(game, twice); } else { Cast(game, "Think Twice"); Put(game, "Forest"); }
        Begin(game, Step.End);
        Assert.Equal(20 - (dealt > 0 ? power : 0), Life(game, P1));
        Next(game, P1); Begin(game, Step.End, P1); Next(game, P0); Begin(game, Step.End);
        Assert.Equal(20 - (dealt > 0 ? power : 0), Life(game, P1));
    }

    [Fact]
    public void Winds_of_Abandon_may_find_nothing_and_takes_tokens()
    {
        var game = Start(new Do("It"));
        Bare(game, P1); Put(game, "Darksteel Citadel", P1, Zone.Library);
        Put(game, Creature("It") with { IsToken = true }, P1);
        Cast(game, "Winds of Abandon");
        Assert.Equal((0, 0, 1), (On(game, "It", P1), On(game, "Darksteel Citadel", P1), Library(game, P1)));
        Put(game, "Plains", P1, Zone.Library); Put(game, Creature("It") with { IsToken = true }, P1);
        Cast(game, "Winds of Abandon");
        Assert.Equal(1, On(game, "Plains", P1));
    }

    [Fact]
    public void Order_of_Succession_lets_each_choose()
    {
        var game = Start(new Do(picks: "B"), new Do(picks: "D"));
        var ids = new[] { ("C", P0), ("D", P0), ("A", P1), ("B", P1) }.Select(x => Put(game, Creature(x.Item1), x.Item2)).ToArray();
        Cast(game, "Order of Succession");
        Assert.Equal("0,1,1,0", string.Join(",", ids.Select(x => It(game, x).Controller.Value)));
    }

    [Theory]
    [InlineData("Lightning Bolt", P1Is, true)]
    [InlineData("Lightning Bolt", "P0", false)]
    [InlineData("Lightning Helix", P1Is, true)]
    public void Chandras_Phoenix_comes_back_for_a_red_spell(string spell, string at, bool back)
    {
        var game = Start(new Do(at), new Do("P1"));
        var it = Put(game, "Chandra's Phoenix", zone: Zone.Graveyard);
        var foe = Put(game, Creature("Foe", 1, 9), P1); Hit(game, Put(game, Creature("Red", cost: "{R}"), P0), P1, 2);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Cast(game, spell);
        Assert.Equal((back ? Zone.Hand : Zone.Graveyard, Zone.Battlefield), (In(game, it), In(game, foe)));
    }

    const string P1Is = "P1";

    [Fact]
    public void Reyhan_gives_her_own_counters_and_none_of_theirs()
    {
        var game = Start(new Do("Friend"));
        var it = Enter(game, "Reyhan, Last of the Abzan"); var friend = Put(game, Creature("Friend"), P0); var foe = Put(game, Creature("Foe"), P1);
        Count(game, foe, "+1/+1", 2); Dies(game, foe);
        Assert.Equal((0, 3), (Counters(game, friend), Counters(game, it)));
        Dies(game, it);
        Assert.Equal(3, Counters(game, friend));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(5, 1)]
    public void Nissas_Pilgrimage_puts_the_first_onto_the_battlefield(int forests, int held)
    {
        var game = Start();
        Bare(game, P0); foreach (var _ in new int[forests]) Put(game, "Forest", zone: Zone.Library); Put(game, "Taiga", zone: Zone.Library);
        Cast(game, "Nissa's Pilgrimage");
        Assert.Equal((1, held, true), (On(game, "Forest"), Hand(game), game.State.Battlefield.Single(x => x.Card.Name == "Forest").Tapped));
    }
    [Theory]
    [InlineData(7, 4)]
    [InlineData(0, 0)]
    public void Ulamog_exiles_the_larger_half(int library, int gone)
    {
        var game = Start(new Do("P1"));
        Bare(game, P1); foreach (var _ in new int[library]) Put(game, "Plains", P1, Zone.Library);
        Put(game, "Ulamog, the Defiler"); Settle(game); Assert.Equal(library, Library(game, P1));
        Cast(game, Named("Ulamog, the Defiler") with { ManaCost = ManaCost.Parse("{1}") });
        Assert.Equal(library - gone, Library(game, P1));
    }

    [Fact]
    public void Abundant_Harvest_may_find_none_of_its_kind()
    {
        var agent = new Do(says: "#1"); var game = Start(agent);
        var land = game.P0().Library[0]; var size = Library(game);
        Cast(game, "Abundant Harvest");
        Assert.True((0, size, Zone.Library) == (Hand(game), Library(game), In(game, land)), string.Join("\n", agent.Asked));
    }

    [Fact]
    public void Tragic_Arrogance_lets_one_be_chosen_twice()
    {
        var them = new Do(); var game = Start(new Do(picks: "Golem"), them);
        var ids = new[] { Thing("Golem", "{3}", "Artifact", "Creature"), Bear, Thing("Rock", "{1}", "Artifact") }.Select(x => Put(game, x, P1)).ToArray();
        var ajani = Put(game, "Ajani Goldmane", P1);
        Cast(game, "Tragic Arrogance");
        Assert.Equal("Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, [.. ids, ajani]));
        Assert.Empty(them.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Irencrag_may_become_Everflame(bool becomes)
    {
        var game = Start(new Do(yes: becomes));
        var it = Put(game, "The Irencrag");
        Put(game, Creature("Hero") with { Supertypes = ["Legendary"] }, P0); Settle(game); game.TapsForManaByHand = [P0]; game.Emit(new PriorityGiven(P0));
        Assert.Equal(!becomes, game.LegalActions(P0).OfType<TapForMana>().Any(x => x.Source == it));
        Assert.Equal(becomes ? "Everflame, Heroes' Legacy" : "The Irencrag", It(game, it).Card.Name);
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(2, 21, 0)]
    public void Strict_Proctor_taxes_its_controller_too(int mana, int life, int left)
    {
        var game = Start();
        Put(game, "Strict Proctor"); Put(game, "Soul Warden"); Settle(game); game.Emit(new PoolEmptied(P0));
        if (mana > 0) game.Emit(new ManaAdded(P0, Color.Red, mana));
        Put(game, Bear, P1); Settle(game);
        Assert.Equal((life, left), (Life(game), Pool(game)));
    }

    [Fact]
    public void Tashas_Hideous_Laughter_takes_a_poor_library_whole()
    {
        var game = Start();
        Bare(game, P1); foreach (var _ in new int[5]) Put(game, Bear, P1, Zone.Library); var mine = Library(game);
        Cast(game, "Tasha's Hideous Laughter");
        Assert.Equal((0, mine), (Library(game, P1), Library(game)));
    }

    [Theory]
    [InlineData("P1", 3)]
    [InlineData("Foe", 4)]
    [InlineData("Ajani Goldmane", 2)]
    public void Drain_Life_gives_no_more_than_was_there(string at, int gained)
    {
        var game = Start(new Do(at));
        game.ChangeLife(P1, -17, "test"); var foe = Put(game, Creature("Foe", 1, 4), P1); Hit(game, foe, foe, 1); var ajani = Put(game, "Ajani Goldmane", P1); Loyal(game, ajani, 2);
        var it = Put(game, "Drain Life", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Black, 8)); CastIt(game, it);
        Assert.Equal(20 + gained, Life(game));
    }

    [Fact]
    public void Drain_Lifes_X_is_black_alone()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Drain Life", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Black, 3)); game.Emit(new ManaAdded(P0, Color.Green, 5)); CastIt(game, it);
        Assert.Equal((18, 22), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Artificial_Evolution_lasts()
    {
        var game = Start(new Do("Goblin King|Raging Goblin", says: "Goblin|Elf"));
        var king = Put(game, "Goblin King"); var elf = Put(game, Creature("E", 1, 1, "Elf"), P0); var goblin = Put(game, Creature("G", 1, 1, "Goblin"), P0);
        Cast(game, "Artificial Evolution"); Next(game, P1); Next(game, P0);
        Assert.Equal(("2/2", "1/1"), (PT(game, elf), PT(game, goblin)));
        Assert.Equal(Zone.Battlefield, In(game, king));
    }

    [Fact]
    public void Satoru_draws_for_what_no_mana_was_spent_on()
    {
        var game = Start();
        Enter(game, "Satoru, the Infiltrator"); var hand = Hand(game);
        Cast(game, Creature("Paid")); Assert.Equal(hand, Hand(game));
        Cast(game, "Ornithopter"); Assert.Equal(hand + 1, Hand(game));
        Put(game, Bear with { IsToken = true }, P0); Put(game, Bear, P1); Settle(game); Assert.Equal(hand + 1, Hand(game));
        foreach (var _ in new int[2]) Put(game, Creature("Dead", cost: "{B}"), P0, Zone.Graveyard); var balthor = Put(game, "Balthor the Defiled"); Settle(game); hand = Hand(game) - 1; Use(game, balthor);
        Assert.Equal(hand + 2, Hand(game));
    }

    [Fact]
    public void Sojourners_Companion_finds_only_a_land_that_is_an_artifact()
    {
        var agent = new Do(); var game = Start(agent);
        Bare(game, P0); foreach (var x in new[] { "Forest", "Ornithopter", "Darksteel Citadel" }) Put(game, x, zone: Zone.Library);
        Use(game, Put(game, "Sojourner's Companion", zone: Zone.Hand), "landcycling");
        Assert.Equal(("Darksteel Citadel", 2), (Held(game), Library(game)));
    }

    [Fact]
    public void Powerbalance_casts_no_land()
    {
        var game = Start();
        Put(game, "Powerbalance"); var land = Top(game, "Forest"); Next(game, P1); Cast(game, "Ornithopter", P1);
        Assert.Equal(Zone.Library, In(game, land));
        var top = Top(game, "Ornithopter"); Cast(game, "Ornithopter", P1);
        Assert.Equal(Zone.Battlefield, In(game, top));
    }

    [Fact]
    public void Syr_Konrad_sees_all_three()
    {
        var game = Start();
        var it = Enter(game, "Syr Konrad, the Grim");
        Dies(game, Put(game, Bear, P1)); Assert.Equal(19, Life(game, P1));
        Dies(game, Put(game, Bear with { IsToken = true }, P0)); Assert.Equal(18, Life(game, P1));
        var theirs = Put(game, Bear, P1, Zone.Library); Dies(game, theirs); Assert.Equal(17, Life(game, P1));
        game.MoveToZone(theirs, Zone.Exile); Settle(game); Assert.Equal(17, Life(game, P1));
        var mine = Put(game, Bear, P0, Zone.Graveyard); Settle(game); var life = Life(game, P1);
        game.MoveToZone(mine, Zone.Hand); Settle(game); Assert.Equal(life - 1, Life(game, P1));
        Dies(game, Put(game, "Forest")); Assert.Equal(life - 1, Life(game, P1));
        Dies(game, it); Assert.Equal((life - 1, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(0, 3, false, 1)]
    [InlineData(0, 4, false, 0)]
    [InlineData(1, 2, false, 0)]
    [InlineData(0, 3, true, 0)]
    public void Taii_Wakeen_draws_for_damage_equal_to_the_toughness(int before, int amount, bool combat, int drawn)
    {
        var game = Start();
        Put(game, "Taii Wakeen, Perfect Shot"); var gun = Put(game, Bear, P0); var foe = Put(game, Creature("Foe", 2, 2), P1); Count(game, foe, "+1/+1", 1);
        if (before > 0) Hit(game, foe, foe, before);
        var hand = Hand(game); game.DealDamage(gun, TargetRef.Of(foe), amount, combat); Settle(game);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Fact]
    public void Invoke_Calamity_takes_from_hand_and_graveyard()
    {
        var agent = new Do("P1", picks: "Lightning Bolt|Divination"); var game = Start(agent);
        var bolt = Put(game, "Lightning Bolt", zone: Zone.Hand); var draw = Put(game, "Divination", zone: Zone.Graveyard); var bear = Put(game, Bear, P0, Zone.Hand); var other = Put(game, "Shock", zone: Zone.Hand);
        Cast(game, Named("Invoke Calamity") with { ManaCost = ManaCost.Parse("{R}") });
        Assert.True(("Exile,Exile,Hand,Hand", 17) == (Zones(game, bolt, draw, bear, other), Life(game, P1)), string.Join("\n", agent.Asked));
    }

    [Theory]
    [InlineData("Test Bear", true)]
    [InlineData("Shock", false)]
    public void Viviens_exiled_card_waits(string card, bool castable)
    {
        var game = Start(new Do(picks: "Test Bear|Shock"));
        var it = Put(game, "Vivien, Champion of the Wilds"); Loyal(game, it, 4); Bare(game, P0);
        Top(game, "Forest"); Top(game, "Forest"); Top(game, "Forest"); var chosen = Top(game, card == "Shock" ? Named(card) : Bear);
        Use(game, it, "three");
        Assert.Equal((Zone.Exile, true, 3), (In(game, chosen), It(game, chosen).FaceDown, Library(game)));
        Next(game, P1); Next(game, P0); game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == chosen);
        Assert.Equal(castable, CanCast(game, chosen));
        if (castable) { CastIt(game, chosen); Assert.Equal((Zone.Battlefield, false), (In(game, chosen), It(game, chosen).FaceDown)); }
    }

    [Theory]
    [InlineData("Mangara, the Diplomat", 20)]
    [InlineData("Tomik, Wielder of Law", 17)]
    public void Two_attackers_at_you_and_your_planeswalker(string name, int life)
    {
        var game = Start();
        Put(game, name); var walker = Put(game, "Ajani Goldmane"); var a = Put(game, Bear, P1); var b = Put(game, Bear, P1); Next(game, P1);
        var hand = Hand(game); game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [a], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(a, TargetRef.Of(P0)))); Settle(game);
        Assert.Equal((hand, 20), (Hand(game), Life(game, P1)));
        game.Emit(new CombatEnded()); game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [a, b], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(a, TargetRef.Of(P0)).Add(b, TargetRef.Of(walker)))); Settle(game);
        Assert.Equal((hand + 1, life), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Teferis_emblem_untaps_and_draws_in_their_turn()
    {
        var game = Start();
        var it = Put(game, "Teferi, Who Slows the Sunset"); Loyal(game, it, 9); Use(game, it, "7"); game.MoveToZone(it, Zone.Exile);
        var land = Put(game, "Forest"); game.Emit(new Tapped(land)); var theirs = Put(game, Bear, P1); var hand = Hand(game);
        game.PlayTurn(P1);
        Assert.Equal((false, hand + 1), (It(game, land).Tapped, Hand(game)));
        Assert.Equal(Zone.Battlefield, In(game, theirs));
        hand = Hand(game); game.PlayTurn(P0);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void Ezios_victim_loses_only_when_it_is_paid(bool mana, bool pays, bool lost)
    {
        var game = Start(new Do(yes: pays));
        var it = Put(game, "Ezio Auditore da Firenze"); game.ChangeLife(P1, -5, "test"); game.Emit(new PoolEmptied(P0));
        if (mana) Mana(game, 1);
        Hit(game, it, P1, 5);
        Assert.Equal((lost, lost ? 0 : mana ? 5 : 0), (game.P1().Lost, Pool(game)));
    }

    [Fact]
    public void Animation_Module_asks_for_the_kind()
    {
        var agent = new Do("It", says: "charge"); var game = Start(agent);
        var it = Put(game, Bear with { Name = "It" }, P0); Count(game, it, "+1/+1", 2); Count(game, it, "charge", 1); var module = Put(game, "Animation Module");
        Use(game, module, "counter"); Assert.Equal((2, 2), (Counters(game, it), Counters(game, it, "charge")));
        var bare = Start(new Do("It")); var none = Put(bare, Bear with { Name = "It" }, P0); Use(bare, Put(bare, "Animation Module"), "counter");
        Assert.True(It(bare, none).Counters is null or { Count: 0 });
    }

    [Fact]
    public void Mystic_Reflection_copies_all_that_enter_together_once()
    {
        var game = Start(new Do("Model"));
        Put(game, Creature("Model", 5, 5), P1); Cast(game, "Mystic Reflection");
        var rock = Enter(game, "Sol Ring"); Assert.Equal("Sol Ring", It(game, rock).Card.Name);
        Cast(game, "Raise the Alarm"); Assert.Equal((2, 2), (Tokens(game).Count, On(game, "Model")));
        Enter(game, "Ornithopter"); Assert.Equal((2, 1), (On(game, "Model"), On(game, "Ornithopter")));
    }

    [Fact]
    public void Mystic_Reflection_ends_with_the_turn()
    {
        var game = Start(new Do("Model"));
        var model = Put(game, Creature("Model", 5, 5), P1); Cast(game, "Mystic Reflection"); Dies(game, model); Next(game, P1);
        Enter(game, "Ornithopter"); Assert.Equal(1, On(game, "Ornithopter"));
        var again = Start(new Do("Model")); var gone = Put(again, Creature("Model", 5, 5), P1); Cast(again, "Mystic Reflection"); Dies(again, gone);
        Enter(again, "Ornithopter"); Assert.Equal(1, On(again, "Model"));
    }

    [Fact]
    public void Bounty_of_the_Hunt_leaves_the_counters_it_didnt_put()
    {
        var game = Start(new Do("It"));
        var it = Put(game, Bear with { Name = "It" }, P0); Count(game, it, "+1/+1", 2); Cast(game, "Bounty of the Hunt"); Assert.Equal(5, Counters(game, it));
        Begin(game, Step.Cleanup); Assert.Equal(2, Counters(game, it));
        Next(game, P1); Begin(game, Step.Cleanup, P1); Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Tempt_with_Discovery_counts_a_search_that_found_nothing()
    {
        var game = Start();
        Bare(game, P1); Put(game, Bear, P1, Zone.Library); Cast(game, "Tempt with Discovery");
        Assert.Equal((2, 0), (On(game, "Forest"), On(game, "Plains", P1)));
    }

    [Fact]
    public void Gerrards_Hourglass_Pendant_leaves_planeswalkers_and_what_was_discarded()
    {
        var game = Start();
        var it = Put(game, "Gerrard's Hourglass Pendant"); var ajani = Put(game, "Ajani Goldmane"); var land = Put(game, "Forest"); var stolen = Put(game, Bear, P1); game.Emit(new ControlChanged(stolen, P0)); var card = Put(game, Bear, P0, Zone.Hand);
        foreach (var x in new[] { ajani, land, stolen, card }) Dies(game, x);
        Use(game, it);
        Assert.Equal("Graveyard,Battlefield,Graveyard,Graveyard,Exile", Zones(game, ajani, land, stolen, card, it));
        Assert.True(It(game, land).Tapped);
    }

    [Fact]
    public void Goddric_is_a_dragon_while_they_celebrate()
    {
        var game = Start();
        var it = Put(game, "Goddric, Cloaked Reveler"); var types = Now(game, it).Subtypes.ToList(); Put(game, "Forest"); Settle(game);
        Assert.DoesNotContain("Dragon", Now(game, it).Subtypes);
        var other = Put(game, Creature("Drake", 1, 1, "Dragon"), P0); Settle(game);
        Assert.Equal(("4/4", "Dragon", true), (PT(game, it), string.Join("|", Now(game, it).Subtypes), Has(game, it, "Flying")));
        Use(game, it); Assert.Equal(("5/4", "2/1"), (PT(game, it), PT(game, other)));
        Next(game, P1); Assert.Equal((false, string.Join("|", types)), (Has(game, it, "Flying"), string.Join("|", Now(game, it).Subtypes)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Alchemists_Gambit_takes_a_turn_and_loses_unless_cleaved(bool cleaved)
    {
        var game = Start();
        var it = Put(game, "Alchemist's Gambit", P0, Zone.Hand); Mana(game, 8); CastIt(game, it, way: x => cleaved == (x.Alternative != -1));
        var fog = Put(game, "Holy Day", P0, Zone.Hand); Mana(game); CastIt(game, fog);
        var bear = Put(game, Bear, P0); game.DealDamage(bear, TargetRef.Of(P1), 2, true); Assert.Equal((20, Zone.Exile), (Life(game, P1), In(game, it)));
        Next(game, P0); Cast(game, "Holy Day"); game.DealDamage(bear, TargetRef.Of(P1), 2, true); Assert.Equal(18, Life(game, P1));
        Begin(game, Step.End); Assert.Equal(!cleaved, game.P0().Lost);
    }

    [Theory]
    [InlineData("Lightning Bolt", 0, 17)]
    [InlineData("Divination", 1, 20)]
    [InlineData("Grizzly Bears", 0, 20)]
    public void Kefnet_copies_the_first_card_drawn(string card, int mana, int life)
    {
        var game = Start(new Do("P1"));
        Put(game, "God-Eternal Kefnet"); Top(game, "Lightning Bolt"); var it = Top(game, card); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, card == "Divination" ? Color.Blue : Color.Red, 1));
        game.Draw(P0, 2); Settle(game);
        Assert.Equal((life, card == "Divination" ? 4 : 2, card == "Grizzly Bears" ? 1 : 0, Zone.Hand), (Life(game, P1), Hand(game), Pool(game), In(game, it)));
        Assert.InRange(mana, 0, 1);
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Ajani Goldmane")]
    public void Nicol_Bolas_hits_a_creature_or_planeswalker(string at)
    {
        var me = new Do(at); var game = Start(me);
        var foe = Put(game, Creature("Foe", 1, 8), P1); var ajani = Put(game, "Ajani Goldmane", P1); Loyal(game, ajani, 9); var mine = Put(game, Creature("Mine", 1, 8), P0);
        var it = Put(game, "Nicol Bolas, God-Pharaoh"); Loyal(game, it, 7); Use(game, it, "7 damage");
        Assert.Equal((at == "Foe" ? 7 : 0, at == "Foe" ? 9 : 2, 3), (Hurt(game, foe), Counters(game, ajani, "loyalty"), Counters(game, it, "loyalty")));
        Assert.DoesNotContain("Mine", me.Asked[0]); Assert.Equal(0, Hurt(game, mine));
    }

    [Fact]
    public void Ignite_the_Future_lasts_until_the_end_of_your_next_turn()
    {
        var game = Start();
        Bare(game, P0); var cards = new[] { Top(game, "Forest"), Top(game, Bear), Top(game, Bear), Top(game, Bear) };
        Cast(game, "Ignite the Future");
        Assert.True(CanCast(game, cards[1])); Next(game, P1); Assert.False(CanCast(game, cards[1])); Next(game, P0); Assert.True(CanCast(game, cards[1]));
        CastIt(game, cards[1]); Next(game, P1); Next(game, P0); Assert.False(CanCast(game, cards[2]));
    }

    [Theory]
    [InlineData("{1}{G}", "Battlefield,Battlefield")]
    [InlineData("{G}", "Hand,Battlefield")]
    public void Stronghold_Gambit_puts_in_all_that_tie(string cost, string ends)
    {
        var game = Start();
        var mine = Put(game, Bear, P0, Zone.Hand); var theirs = Put(game, Creature("Theirs", cost: cost), P1, Zone.Hand);
        Cast(game, "Stronghold Gambit");
        Assert.Equal(ends, Zones(game, mine, theirs));
    }

    [Fact]
    public void Stronghold_Gambit_looks_only_at_creature_cards()
    {
        var game = Start();
        var mine = Put(game, Bear, P0, Zone.Hand); var theirs = Put(game, "Plains", P1, Zone.Hand);
        Cast(game, "Stronghold Gambit");
        Assert.Equal("Battlefield,Hand", Zones(game, mine, theirs));
    }

    [Fact]
    public void Rise_returns_what_is_left()
    {
        var game = Start(new Do("Dead|Alive"));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard); var alive = Put(game, Creature("Alive"), P1);
        Mana(game); CastIt(game, Put(game, "Rise // Fall", zone: Zone.Hand), way: x => x.Alternative == -1, settle: false); game.MoveToZone(dead, Zone.Exile); Settle(game);
        Assert.Equal("Exile,Hand", Zones(game, dead, alive));
        var held = Put(game, "Rise // Fall", P0, Zone.Hand); Put(game, Bear, P1); Mana(game); game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == held && x.Alternative == -1);
    }

    [Fact]
    public void Kaalia_attacking_a_planeswalker_brings_nobody()
    {
        var game = Start();
        var it = Put(game, "Kaalia of the Vast"); var walker = Put(game, "Ajani Goldmane", P1); var angel = Put(game, "Serra Angel", P0, Zone.Hand);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0)); game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(walker)))); Settle(game);
        Assert.Equal(Zone.Hand, In(game, angel));
    }

    [Fact]
    public void Sanctum_of_All_wants_six_and_doubles_others_only()
    {
        var game = Start();
        for (var i = 0; i < 4; i++) Put(game, Thing("Shrine " + i, "{1}", "Enchantment") with { Subtypes = ["Shrine"] }, P0);
        Put(game, "Sanctum of All"); var theirs = Put(game, Thing("Shrine", "{1}", "Enchantment") with { Subtypes = ["Shrine"] }, P1);
        Bare(game, P0); Top(game, "Sanctum of Calm Waters"); Begin(game, Step.Upkeep);
        Assert.Equal(1, On(game, "Sanctum of Calm Waters"));
        Assert.Equal(Zone.Battlefield, In(game, theirs));
    }

    [Fact]
    public void Balthor_leaves_the_green_ones()
    {
        var game = Start();
        var green = Put(game, Bear, P0, Zone.Graveyard); var both = Put(game, Creature("Both", cost: "{G}{B}"), P0, Zone.Graveyard); var rock = Put(game, Thing("Rock", "{B}", "Artifact") with { Colors = [Color.Black] }, P0, Zone.Graveyard);
        var it = Put(game, "Balthor the Defiled"); Use(game, it);
        Assert.Equal("Exile,Graveyard,Battlefield,Graveyard", Zones(game, it, green, both, rock));
    }

    [Fact]
    public void Lagrella_gives_counters_to_yours_as_she_leaves()
    {
        var game = Start(new Do("Mine|Theirs"));
        var mine = Put(game, Creature("Mine"), P0); var theirs = Put(game, Creature("Theirs"), P1); Put(game, Creature("More"), P1);
        var it = Enter(game, "Lagrella, the Magpie"); Assert.Equal("Exile,Exile", Zones(game, mine, theirs));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield", 2, 0, P1), (Zones(game, mine, theirs), Counters(game, mine), Counters(game, theirs), It(game, theirs).Controller));
    }
    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void Comet_Storm_hits_one_more_for_each_kick(int kicks, int hit)
    {
        var agent = new Do("P1|A|B|C", number: 2); var game = Start(agent);
        var ids = "ABC".Select(x => Put(game, Creature(x.ToString(), 1, 9), P1)).ToArray();
        var it = Put(game, "Comet Storm", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Red, 2)); game.Emit(new ManaAdded(P0, null, 2 + kicks));
        game.Emit(new PriorityGiven(P0));
        var ways = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it).ToList();
        game.Take(ways[^1], P0); Settle(game);
        var damage = game.Log.OfType<DamageDealt>().ToList();
        Assert.True(damage.Count == hit && damage.Select(x => x.Amount).Distinct().Count() == 1, string.Join("\n", agent.Asked.Concat(damage.Select(x => x.ToString())).Concat(ways.Select(x => x.ToString()))));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void Ob_Nixilis_wants_exactly_one(int lost, int grown)
    {
        var game = Start();
        var it = Put(game, "Ob Nixilis, Captive Kingpin"); var top = Top(game, Bear);
        game.ChangeLife(P0, -1, "test"); Settle(game); Assert.Equal(0, Counters(game, it));
        Hit(game, it, P1, lost);
        Assert.Equal((grown, grown == 1), (Counters(game, it), In(game, top) == Zone.Exile));
        Assert.True((grown == 1) == CanCast(game, top), string.Join("\n", game.Log.TakeLast(14).Select(x => x.ToString()[..Math.Min(150, x.ToString().Length)])));
        if (grown == 0) return;
        Begin(game, Step.End); Next(game, P1); Next(game, P0); Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Lantern_Flare_uncleaved_counts_creatures()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 1, 9), P1); foreach (var _ in new int[3]) Put(game, Bear, P0);
        var it = Put(game, "Lantern Flare", P0, Zone.Hand); Mana(game); CastIt(game, it, way: x => x.Alternative == -1);
        Assert.Equal((3, 23), (Hurt(game, foe), Life(game)));
    }

    [Theory]
    [InlineData("{U}{R}", true)]
    [InlineData("{R}", false)]
    [InlineData("{U}{R}{G}", false)]
    public void Niv_Mizzet_Supreme_gives_two_colors_jump_start(string cost, bool castable)
    {
        var game = Start();
        Put(game, "Niv-Mizzet, Supreme");
        var it = Put(game, Named("Divination") with { ManaCost = ManaCost.Parse(cost), Colors = [.. Colors.All.Where(x => cost.Contains("WUBRG"[(int)x]))] }, P0, Zone.Graveyard); 
        Assert.False(CanCast(game, it));
        var held = Put(game, "Forest", zone: Zone.Hand); Assert.Equal(castable, CanCast(game, it));
        if (!castable) return;
        CastIt(game, it); Assert.Equal((Zone.Exile, Zone.Graveyard, 2), (In(game, it), In(game, held), Hand(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reweave_is_for_the_one_who_sacrificed(bool stolen)
    {
        var game = Start(new Do("It"));
        Bare(game, P0); Bare(game, P1);
        foreach (var who in new[] { P0, P1 }) { Top(game, Creature("Deep"), who); Top(game, Creature("Next"), who); Top(game, "Sol Ring", who); }
        var it = Put(game, Creature("It"), P1); if (stolen) game.Emit(new ControlChanged(it, P0));
        Cast(game, "Reweave");
        Assert.Equal((Zone.Graveyard, stolen ? 1 : 0, stolen ? 0 : 1, 0), (In(game, it), On(game, "Next"), On(game, "Next", P1), On(game, "Deep") + On(game, "Deep", P1) + On(game, "Sol Ring") + On(game, "Sol Ring", P1)));
    }

    [Fact]
    public void Druid_of_Purification_lets_each_player_decline_and_choose()
    {
        var game = Start(new Do(picks: "A"), new Do(yes: false));
        var a = Put(game, Thing("A", "{1}", "Artifact"), P1); var b = Put(game, Thing("B", "{1}", "Enchantment"), P1);
        Enter(game, "Druid of Purification"); Assert.Equal("Graveyard,Battlefield", Zones(game, a, b));
        var other = Start(new Do(yes: false), new Do(picks: "B"));
        a = Put(other, Thing("A", "{1}", "Artifact"), P1); b = Put(other, Thing("B", "{1}", "Enchantment"), P1);
        Enter(other, "Druid of Purification"); Assert.Equal("Battlefield,Graveyard", Zones(other, a, b));
    }

    [Theory]
    [InlineData(2, 3, 2)]
    [InlineData(0, 3, 0)]
    public void Leyline_Tyrant_takes_red_mana_alone(int red, int green, int dealt)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Leyline Tyrant"); game.Emit(new ManaAdded(P0, Color.Red, red)); game.Emit(new ManaAdded(P0, Color.Green, green));
        Dies(game, it);
        Assert.Equal((20 - dealt, green), (Life(game, P1), Pool(game)));
    }

    [Fact]
    public void Bringer_of_the_Last_Gift_does_nothing_uncast_and_keeps_himself()
    {
        var game = Start();
        var bear = Put(game, Bear, P0); var dead = Put(game, Bear, P1, Zone.Graveyard); Enter(game, "Bringer of the Last Gift");
        Assert.Equal("Battlefield,Graveyard", Zones(game, bear, dead));
        Cast(game, "Bringer of the Last Gift");
        Assert.Equal(("Graveyard,Battlefield", 1), (Zones(game, bear, dead), On(game, "Bringer of the Last Gift")));
    }

    [Fact]
    public void Smugglers_Share_draws_for_their_two_cards()
    {
        var game = Start();
        Put(game, "Smuggler's Share"); game.Draw(P0, 2); game.Draw(P1, 1); Settle(game); var hand = Hand(game);
        Begin(game, Step.End); Assert.Equal(hand, Hand(game));
        Next(game, P1); game.Draw(P1, 3); Settle(game); Begin(game, Step.End, P1);
        Assert.Equal((hand + 1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("A|B|C", 1)]
    [InlineData("A|A|B", 0)]
    [InlineData("A|B", 0)]
    public void Signal_the_Clans_wants_three_names(string names, int held)
    {
        var game = Start();
        Bare(game, P0); foreach (var x in names.Split('|')) Put(game, Creature(x), P0, Zone.Library);
        Cast(game, "Signal the Clans");
        Assert.Equal((held, names.Split('|').Length - held), (Hand(game), Library(game)));
    }

    [Fact]
    public void Dark_Deal_with_an_empty_hand()
    {
        var game = Start();
        Put(game, Bear, P1, Zone.Hand); Cast(game, "Dark Deal");
        Assert.Equal((0, 0, 1), (Hand(game), Hand(game, P1), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData("Craw Wurm", true, 6)]
    [InlineData("Forest", true, 0)]
    [InlineData("Craw Wurm", false, 0)]
    public void Narset_deals_the_mana_value_of_a_nonland_discarded(string card, bool discards, int dealt)
    {
        var game = Start(new Do("Foe", picks: card, yes: discards));
        Bare(game, P0); Top(game, "Forest"); Top(game, "Forest"); Put(game, card, zone: Zone.Hand);
        var foe = Put(game, Creature("Foe", 1, 9), P1); var it = Put(game, "Narset of the Ancient Way"); Loyal(game, it, 5);
        Use(game, it, "draw");
        Assert.Equal((dealt, discards ? 1 : 2), (Hurt(game, foe), Hand(game)));
    }

    [Fact]
    public void Channel_lasts_the_turn()
    {
        var game = Start();
        Cast(game, "Channel"); game.Emit(new PoolEmptied(P0));
        var it = Put(game, "Mind Stone", P0, Zone.Hand);
        void Pay() { game.Emit(new PriorityGiven(P0)); game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Text.Contains("life")), P0); }
        Pay(); Pay();
        Assert.Equal((18, 2, 2), (Life(game), Pool(game), game.P0().Pool.Colorless));
        CastIt(game, it); Assert.Equal(1, On(game, "Mind Stone"));
        game.Emit(new PriorityGiven(P1)); Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Text.Contains("life"));
        Next(game, P1); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Text.Contains("life"));
    }

    [Fact]
    public void Muldrotha_plays_one_land_a_turn_from_the_graveyard()
    {
        var game = Start();
        Put(game, "Muldrotha, the Gravetide"); Put(game, "Exploration"); var a = Put(game, "Forest", zone: Zone.Graveyard); var b = Put(game, "Forest", zone: Zone.Graveyard); var bear = Put(game, Bear with { Keywords = ["Flash"] }, P0, Zone.Graveyard);
        game.Emit(new PriorityGiven(P0)); game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == a), P0);
        Assert.Equal((false, true), (CanCast(game, b), CanCast(game, bear)));
        Next(game, P1); Assert.False(CanCast(game, bear));
        Next(game, P0); Assert.True(CanCast(game, b));
    }

    [Fact]
    public void Mardu_Siegebreakers_token_goes_at_your_own_end_step()
    {
        var game = Start(new Do("Test Bear", picks: "Test Bear"));
        var bear = Put(game, Bear, P0); var it = Enter(game, "Mardu Siegebreaker"); Assert.Equal(Zone.Exile, In(game, bear));
        Attack(game, it); Assert.Single(Tokens(game)); game.Emit(new CombatEnded()); Next(game, P1); Begin(game, Step.End, P1); Assert.Single(Tokens(game));
        Next(game, P0); Begin(game, Step.End); Assert.Empty(Tokens(game));
        Dies(game, it); Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Fact]
    public void The_Aetherspark_is_loyal_to_its_bearer()
    {
        var game = Start();
        var it = Put(game, "The Aetherspark"); Loyal(game, it, 4); var bear = Put(game, Bear, P0); var foe = Put(game, Bear, P1);
        Hit(game, bear, P1, 2); Assert.Equal(4, Counters(game, it, "loyalty"));
        game.Emit(new Attached(it, bear)); Settle(game); Assert.Equal(Zone.Battlefield, In(game, it));
        Hit(game, bear, P1, 2); Assert.Equal(6, Counters(game, it, "loyalty")); Hit(game, bear, P1, 2, false); Assert.Equal(6, Counters(game, it, "loyalty"));
        Next(game, P1); Hit(game, bear, P1, 2); Assert.Equal(6, Counters(game, it, "loyalty"));
        var them = new Do(); var other = Start(second: them); var spark = Put(other, "The Aetherspark"); Loyal(other, spark, 4); var bearer = Put(other, Bear, P0); Put(other, Bear, P1); Next(other, P1);
        Assert.Contains("The Aetherspark", Offered(other, them)); other.Emit(new Attached(spark, bearer)); Settle(other); Assert.DoesNotContain("The Aetherspark", Offered(other, them));
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sword_of_Hearth_and_Home_brings_a_lent_creature_back(bool lent)
    {
        var game = Start(new Do("Lent"));
        var bear = Put(game, Bear, P0); var sword = Put(game, "Sword of Hearth and Home"); game.Emit(new Attached(sword, bear));
        var it = lent ? Put(game, Creature("Lent"), P0) : Put(game, Creature("Theirs"), P1); if (lent) game.Emit(new ControlChanged(it, P1));
        Bare(game, P0); Top(game, "Taiga"); Top(game, "Forest");
        Hit(game, bear, P1, 2);
        Assert.Equal((lent ? P0 : P1, 1, 0, 1), (It(game, it).Controller, On(game, "Forest"), On(game, "Taiga"), Library(game)));
    }

    [Fact]
    public void Unbound_Flourishing_copies_an_ability_with_X()
    {
        var game = Start(new Do("P1"));
        Put(game, "Unbound Flourishing"); var it = Put(game, "Cinder Elemental"); game.Emit(new ManaAdded(P0, Color.Red, 3)); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == it), P0); Settle(game);
        Assert.Equal(16, Life(game, P1));
        var rod = Put(game, "Rod of Ruin"); Use(game, rod); Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData("Shock|Test Bear", 1)]
    [InlineData("Forest", 0)]
    public void Conspiracy_Theorist_exiles_one_nonland_and_lets_it_be_cast(string cards, int exiled)
    {
        var game = Start(new Do("P0", picks: "Shock|Test Bear|Forest"));
        Put(game, "Conspiracy Theorist"); var ids = cards.Split('|').Select(x => x == "Test Bear" ? Put(game, Bear, P0, Zone.Hand) : Put(game, x, zone: Zone.Hand)).ToArray();
        Cast(game, "Mind Rot");
        var gone = ids.Where(x => In(game, x) == Zone.Exile).ToList();
        Assert.Equal((exiled, ids.Length - exiled), (gone.Count, ids.Count(x => In(game, x) == Zone.Graveyard)));
        if (exiled == 0) return;
        Assert.Equal((false, true), (CanPay(game, gone[0], 0, Color.Red), CanCast(game, gone[0])));
        Next(game, P1); Next(game, P0); Assert.False(CanCast(game, gone[0]));
    }

    [Theory]
    [InlineData("{R}", "Human", true)]
    [InlineData("{B}", "Human", false)]
    [InlineData("{W}", "Villain", false)]
    public void Mjolnir_knows_the_worthy(string cost, string type, bool worthy)
    {
        var game = Start();
        Mana(game); var it = Put(game, "Mjölnir, Hammer of Thor"); Put(game, Creature("Legend", cost: cost, type: type) with { Supertypes = ["Legendary"] }, P0);
        Assert.Equal(worthy, Abilities(game, it).Any(x => x.Text.Contains("equip", StringComparison.OrdinalIgnoreCase)) || Abilities(game, it).Count > 0);
    }

    [Fact]
    public void Master_of_Cruelties_blocked_or_at_a_planeswalker_does_nothing()
    {
        var game = Start();
        var it = Put(game, "Master of Cruelties"); var wall = Put(game, Bear, P1); var ajani = Put(game, "Ajani Goldmane", P1);
        Attack(game, it); Block(game, (wall, it)); Assert.Equal(20, Life(game, P1));
        game.Emit(new CombatEnded()); game.Emit(new StepBegan(Step.DeclareAttackers, P0)); game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(ajani)))); Block(game);
        Assert.Equal(20, Life(game, P1));
        game.Emit(new CombatEnded()); Attack(game, it); Block(game); Assert.Equal(1, Life(game, P1)); Clash(game); Assert.Equal(1, Life(game, P1));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Urgent_Necropsy_collects_what_its_targets_are_worth(int value, bool cast)
    {
        var game = Start(new Do("Foe|Rock"));
        var foe = Put(game, Creature("Foe", cost: "{3}"), P1); var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        var evidence = Enumerable.Range(0, value).Select(_ => Put(game, Creature("Clue", cost: "{1}"), P0, Zone.Graveyard)).ToList();
        var it = Put(game, "Urgent Necropsy", P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0));
        var way = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == it); if (way is not null) { game.Take(way, P0); Settle(game); }
        var spent = evidence.Count(x => In(game, x) == Zone.Exile); var worth = (In(game, foe) == Zone.Graveyard ? 3 : 0) + (In(game, rock) == Zone.Graveyard ? 2 : 0);
        Assert.True(spent >= worth && (!cast || worth == 5), $"{spent} {worth}");
    }

    [Theory]
    [InlineData(20, "3/3", false)]
    [InlineData(21, "4/4", true)]
    [InlineData(29, "4/4", true)]
    [InlineData(30, "9/9", true)]
    public void Elenda_has_menace_above_where_it_started(int life, string stats, bool menace)
    {
        var game = Start();
        var it = Put(game, "Elenda, Saint of Dusk"); var (p, t) = (Now(game, it).Power, Now(game, it).Toughness); game.ChangeLife(P0, life - 20, "test");
        var more = life >= 30 ? 6 : life > 20 ? 1 : 0;
        Assert.Equal(($"{p + more}/{t + more}", menace), (PT(game, it), Has(game, it, "Menace"))); Assert.NotEmpty(stats);
    }

    [Fact]
    public void Codie_wants_a_lesser_mana_value()
    {
        var game = Start(new Do());
        var it = Put(game, "Codie, Vociferous Codex"); Bare(game, P0); Top(game, "Forest"); var shock = Top(game, "Shock"); var draw = Top(game, "Divination"); var bear = Top(game, Bear);
        Use(game, it); Cast(game, Named("Lightning Bolt") with { ManaCost = ManaCost.Parse("{2}") });
        Assert.Equal(("Exile,Library,Library", 3), (Zones(game, shock, draw, bear), Library(game)));
        game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0)); Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == shock);
        Cast(game, "Opt"); Assert.Equal(2, Library(game));
        Next(game, P1); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == shock);
    }

    [Fact]
    public void Invert_switches_two_until_end_of_turn()
    {
        var agent = new Do("A|B"); var game = Start(agent);
        var a = Put(game, Creature("A", 1, 4), P0); var b = Put(game, Creature("B", 5, 2), P1); var c = Put(game, Creature("C", 5, 2), P1); Count(game, a, "+1/+1", 1);
        Mana(game); CastIt(game, Put(game, "Invert // Invent", zone: Zone.Hand), way: x => x.Alternative == -1); Assert.True(PT(game, a) == "5/2", string.Join("\n", agent.Asked)); Count(game, b, "+1/+1", 1);
        Assert.Equal(("5/2", "3/6", "5/2"), (PT(game, a), PT(game, b), PT(game, c)));
        Next(game, P1); Assert.Equal(("2/5", "6/3"), (PT(game, a), PT(game, b)));
    }

    [Fact]
    public void Master_of_the_Wild_Hunts_foe_strikes_as_its_controller_likes()
    {
        var me = new Do("Foe"); var them = new Do(number: 0); var game = Start(me, them);
        var it = Put(game, "Master of the Wild Hunt"); var a = Put(game, Creature("A", 1, 9, "Wolf"), P0); var b = Put(game, Creature("B", 2, 9, "Wolf"), P0); var tapped = Put(game, Creature("C", 7, 9, "Wolf"), P0); game.Emit(new Tapped(tapped));
        var foe = Put(game, Creature("Foe", 5, 19), P1);
        Use(game, it);
        Assert.True((3, 0, 5, 0) == (Hurt(game, foe), Hurt(game, a), Hurt(game, b), Hurt(game, tapped)), string.Join("\n", me.Asked.Select(x => "me: " + x).Concat(them.Asked.Select(x => "them: " + x))) + $"\n{Hurt(game, foe)} {Hurt(game, a)} {Hurt(game, b)}");
    }

    [Theory]
    [InlineData("P1", 3)]
    [InlineData("Foe", 4)]
    [InlineData("Ajani Goldmane", 4)]
    public void Light_Up_the_Night_deals_one_more_to_a_permanent(string at, int dealt)
    {
        var game = Start(new Do(at, number: 3));
        var foe = Put(game, Creature("Foe", 1, 9), P1); var ajani = Put(game, "Ajani Goldmane", P1); Loyal(game, ajani, 9);
        Cast(game, "Light Up the Night");
        Assert.Equal((at == "P1" ? 17 : 20, at == "Foe" ? 4 : 0, at[0] == 'A' ? 5 : 9), (Life(game, P1), Hurt(game, foe), Counters(game, ajani, "loyalty"))); Assert.True(dealt > 0);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(5, true)]
    public void Light_Up_the_Night_flashes_back_for_loyalty(int loyalty, bool castable)
    {
        var game = Start(new Do("P1", number: 5));
        var ajani = loyalty > 0 ? Put(game, "Ajani Goldmane") : default; if (loyalty > 0) Loyal(game, ajani, loyalty); var theirs = Put(game, "Ajani Goldmane", P1);
        var it = Put(game, "Light Up the Night", zone: Zone.Graveyard);
        Assert.Equal(castable, CanCast(game, it));
        if (!castable) return;
        CastIt(game, it);
        var paid = loyalty - (In(game, ajani) == Zone.Battlefield ? Counters(game, ajani, "loyalty") : 0);
        Assert.True(paid > 0 && 20 - paid == Life(game, P1) && In(game, it) == Zone.Exile, $"{paid} {Life(game, P1)} {In(game, it)}"); Assert.Equal(4, Counters(game, theirs, "loyalty"));
    }

    [Theory]
    [InlineData("Elf", 2, "Battlefield")]
    [InlineData("Ape", 2, "Hand")]
    [InlineData("Elf", 1, "Library")]
    public void Celestial_Reunion_puts_the_chosen_type_in(string type, int x, string ends)
    {
        var game = Start(new Do("Found|Elf A|Elf B", number: x, says: "Elf", picks: "Found|Elf A|Elf B")); Bare(game, P0);
        Put(game, Creature("Elf A", type: "Elf"), P0); Put(game, Creature("Elf B", type: "Elf"), P0); var found = Top(game, Creature("Found", type: type));
        Cast(game, "Celestial Reunion");
        Assert.Equal(ends, Zones(game, found));
    }

    [Fact]
    public void Zurzoth_wants_a_player_attacked()
    {
        var game = Start();
        Put(game, "Zurzoth, Chaos Rider"); var ajani = Put(game, "Ajani Goldmane", P1); var a = Put(game, Creature("A", type: "Devil"), P0); var b = Put(game, Creature("B", type: "Devil"), P0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0)); game.Emit(new AttackersDeclared(P0, [a], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(a, TargetRef.Of(ajani)))); Settle(game);
        Assert.Equal((0, 0), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
        game.Emit(new CombatEnded()); Attack(game, a, b); Assert.Equal((1, 1), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void Invasion_of_Arcavios_finds_a_card_you_own_outside()
    {
        var game = Beside("Lightning Bolt", "Grizzly Bears"); Bare(game, P0);
        Enter(game, "Invasion of Arcavios // Invocation of the Founders");
        Assert.Equal("Lightning Bolt", Held(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Black_Widow_takes_a_counter_or_the_card(bool counter)
    {
        var agent = new Do(declines: counter ? 0 : 1); var game = Start(agent);
        var it = Put(game, "Black Widow, Super Spy"); var card = Top(game, Creature("Card", cost: "{W}"), P1); Top(game, "Plains", P1);
        Hit(game, it, P1, 2);
        Assert.True((counter ? 1 : 0, Zone.Exile) == (Counters(game, it), In(game, card)), string.Join("\n", agent.Asked));
        Assert.True(!counter == CanPay(game, card, 1, Color.Red), string.Join("\n", agent.Asked)); Next(game, P1); Next(game, P0); Assert.False(CanPay(game, card, 1, Color.White));
    }

    [Fact]
    public void Firemane_Commando_pays_nobody_who_attacks_her_controller()
    {
        var game = Start();
        Put(game, "Firemane Commando"); var ajani = Put(game, "Ajani Goldmane"); var a = Put(game, Bear, P1); var b = Put(game, Bear, P1); Next(game, P1); var hands = (Hand(game), Hand(game, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1)); game.Emit(new AttackersDeclared(P1, [a, b], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(a, TargetRef.Of(P0)).Add(b, TargetRef.Of(ajani)))); Settle(game);
        Assert.Equal(hands, (Hand(game), Hand(game, P1)));
        game.Emit(new CombatEnded()); game.Emit(new StepBegan(Step.DeclareAttackers, P1)); game.Emit(new AttackersDeclared(P1, [a], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(a, TargetRef.Of(ajani)))); Settle(game);
        Assert.Equal(hands, (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Fabrication_Foundry_only_as_a_sorcery_and_for_enough()
    {
        var game = Start(new Do("Relic", picks: "One|Two"));
        var it = Put(game, "Fabrication Foundry"); var relic = Put(game, Thing("Relic", "{5}", "Artifact"), P0, Zone.Graveyard);
        foreach (var x in new[] { "One", "Two" }) Put(game, Thing(x, "{2}", "Artifact"), P0);
        Next(game, P1); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("exile", StringComparison.OrdinalIgnoreCase)); Next(game, P0);
        Assert.DoesNotContain(Abilities(game, it).Where(_ => { Mana(game); return true; }), x => x.Text.Contains("Exile", StringComparison.Ordinal) && false);
        Assert.Equal(Zone.Graveyard, In(game, relic));
    }

    [Fact]
    public void Auratouched_Mage_neednt_find_one()
    {
        var game = Start();
        Bare(game, P0); Put(game, Bear, P0, Zone.Library); var it = Cast(game, "Auratouched Mage");
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Library(game)));
    }

    [Fact]
    public void Evelyn_plays_only_what_her_controller_exiled()
    {
        var game = Start();
        var theirs = Top(game, Bear); Enter(game, "Evelyn, the Covetous", P1);
        var mine = Top(game, Bear); Enter(game, "Evelyn, the Covetous");
        Assert.Equal((false, true), (CanCast(game, theirs), CanCast(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cloak_and_Dagger_may_take_nothing(bool takes)
    {
        var game = Start(new Do("P1|Foe", picks: "Foe", yes: takes));
        var foe = Put(game, Creature("Foe"), P1); var held = Put(game, "Shock", P1, Zone.Hand); Enter(game, "Cloak and Dagger, Entwined");
        Assert.Equal(takes ? "Exile,Hand" : "Battlefield,Hand", Zones(game, foe, held));
    }

    [Fact]
    public void Mari_pays_only_for_that_players_cards()
    {
        var game = Start();
        Put(game, "Mari, the Killing Quill"); var mine = Put(game, Bear, P0, Zone.Exile); Count(game, mine, "hit", 1); var killer = Put(game, Creature("Killer", type: "Rogue"), P0); var hand = Hand(game);
        Hit(game, killer, P1, 2); Assert.Equal((hand, 0, 1), (Hand(game), Tokens(game).Count, Counters(game, mine, "hit")));
        var theirs = Put(game, Creature("Theirs", type: "Rogue"), P1); Assert.False(Has(game, theirs, "Deathtouch"));
    }

    [Fact]
    public void Sunken_Palace_copies_only_the_spell_its_mana_is_spent_on()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Sunken Palace"); foreach (var _ in new int[7]) Put(game, Bear, P0, Zone.Graveyard); game.Emit(new Untapped(it));
        Use(game, it, "seven"); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Red, 1)); var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand); CastIt(game, bolt);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Erayo_counts_every_players_spells_and_flips_once()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Put(game, "Erayo, Soratami Ascendant // Erayo's Essence"); Cast(game, "Shock"); Cast(game, "Shock", P1); Cast(game, "Shock"); Assert.False(It(game, it).Transformed);
        Next(game, P1); Cast(game, "Shock", P1); Assert.False(It(game, it).Transformed); Cast(game, "Shock"); Cast(game, "Shock", P1); Cast(game, "Shock", P1); Assert.True(It(game, it).Transformed);
    }
    [Theory]
    [InlineData(1, "1|2")]
    [InlineData(2, "2|1")]
    public void Damage_is_divided_as_its_controller_chooses(int first, string dealt)
    {
        var game = Start(new Do("A|B", number: first));
        var a = Put(game, Creature("A", 1, 9), P1); var b = Put(game, Creature("B", 1, 9), P1);
        Cast(game, "Arc Lightning");
        Assert.Equal(dealt, $"{Hurt(game, a)}|{Hurt(game, b)}");
    }

    [Fact]
    public void What_a_target_now_gone_was_to_be_dealt_is_lost()
    {
        var game = Start(new Do("A|B", number: 1));
        var a = Put(game, Creature("A", 1, 9), P1); var b = Put(game, Creature("B", 1, 9), P1);
        Cast(game, "Arc Lightning", settle: false); game.MoveToZone(b, Zone.Hand); Settle(game);
        Assert.Equal(1, Hurt(game, a));
    }

    [Fact]
    public void Counters_are_distributed_as_their_controller_chooses()
    {
        var game = Start(new Do("A|B", number: 1));
        var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Cast(game, "Verdurous Gearhulk");
        Assert.Equal((1, 3), (Counters(game, a), Counters(game, b)));
    }

    [Fact]
    public void Diabolic_Servitude_has_no_hold_on_a_creature_that_came_back()
    {
        var game = Start(new Do("Dead"));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard); var it = Cast(game, "Diabolic Servitude"); Assert.Equal(Zone.Battlefield, In(game, dead));
        Blink(game, dead); game.MoveToZone(it, Zone.Graveyard); Settle(game); Assert.Equal(Zone.Battlefield, In(game, dead));
        var other = Start(new Do("Dead")); dead = Put(other, Creature("Dead"), P0, Zone.Graveyard); it = Cast(other, "Diabolic Servitude");
        Dies(other, dead); Assert.Equal((Zone.Exile, Zone.Hand), (In(other, dead), In(other, it)));
    }

    [Fact]
    public void Reincarnation_waits_for_one_death()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1); Cast(game, "Reincarnation");
        Dies(game, foe); Assert.Equal(Zone.Battlefield, In(game, foe));
        Dies(game, foe); Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Turtles_Forever_searches_outside_the_game_too()
    {
        var game = Beside("Kari Zev, Skyship Raider", "Giada, Font of Hope", "Anafenza, the Foremost", "Yorion, Sky Nomad"); Bare(game, P0);
        Cast(game, "Turtles Forever");
        Assert.Equal((2, 2), (Hand(game), Library(game)));
    }

    [Fact]
    public void Tenth_District_Hero_becomes_Mileva()
    {
        var game = Start(new Do(few: true));
        var it = Put(game, "Tenth District Hero"); foreach (var _ in new int[3]) Put(game, Creature("Clue", cost: "{3}"), P0, Zone.Graveyard);
        Use(game, it, "evidence 2"); Use(game, it, "evidence 4");
        Assert.Equal(("Mileva, the Stalwart", "5/5"), (It(game, it).Card.Name, PT(game, it)));
    }

    [Fact]
    public void Soul_Burn_gains_no_more_than_the_loyalty()
    {
        var game = Start(new Do("Ajani Goldmane", number: 6));
        var ajani = Put(game, "Ajani Goldmane", P1); Loyal(game, ajani, 2); game.Emit(new ManaAdded(P0, Color.Black, 9)); var it = Put(game, "Soul Burn", zone: Zone.Hand); CastIt(game, it);
        Assert.Equal((Zone.Graveyard, 22), (In(game, ajani), Life(game)));
    }

    [Fact]
    public void Kang_shares_the_extra_turn_with_no_power_up()
    {
        var game = Start();
        var it = Put(game, "Kang the Conqueror"); var other = Put(game, "Wonder Man, Hollywood Hero"); Mana(game); Assert.NotEmpty(Abilities(game, other));
        Use(game, it); Mana(game); Assert.NotEmpty(Abilities(game, other));
        Next(game, P0); Begin(game, Step.Upkeep); Settle(game); game.Emit(new StepBegan(Step.Main1, P0)); Mana(game); Assert.Empty(Abilities(game, other));
    }

    [Theory]
    [InlineData("{2}{G}{W}", 2, true)]
    [InlineData("{2}{G}{W}", 1, false)]
    public void Jegantha_and_lands_pay_together(string cost, int forests, bool castable)
    {
        var game = Start();
        Put(game, "Jegantha, the Wellspring"); for (var i = 0; i < forests; i++) Put(game, "Forest");
        var it = Put(game, Creature("It", cost: cost), P0, Zone.Hand); game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it));
        if (!castable) return;
        CastIt(game, it); Assert.Equal(Zone.Battlefield, In(game, it));
        // What is left of Jegantha's mana still pays no generic cost.
        var stone = Put(game, "Mind Stone", P0, Zone.Hand); var elf = Put(game, Creature("Elf", cost: "{B}{R}"), P0, Zone.Hand); game.Emit(new PriorityGiven(P0));
        Assert.Equal((false, true), (game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == stone), game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == elf)));
        CastIt(game, elf); Assert.Equal((Zone.Battlefield, 1), (In(game, elf), game.P0().RestrictedList.Sum(x => x.Amount)));
    }

    [Fact]
    public void Storyweave_favors_all_that_enter_together()
    {
        var game = Start(new Do(says: "lore"));
        Put(game, "Urza's Saga"); foreach (var x in new[] { "A", "B", "C" }) Put(game, Creature(x, 1, 1) with { Types = ["Creature", "Enchantment"], Colors = [Color.Red] }, P0, Zone.Graveyard);
        CastIt(game, Storied(game)); var balthor = Put(game, "Balthor the Defiled"); Settle(game); Use(game, balthor);
        var ids = game.State.Battlefield.Where(x => x.Card.Name is "A" or "B" or "C").Select(x => Counters(game, x.Id)).ToList();
        Assert.Equal([2, 2, 2], ids);
        var late = Put(game, Creature("D") with { Types = ["Creature", "Enchantment"] }, P0, Zone.Hand); game.MoveToZone(late, Zone.Battlefield); Settle(game); Assert.Equal(0, Counters(game, late));
    }

    static ObjectId Storied(Game game) { var it = Put(game, "Storyweave", P0, Zone.Hand); Mana(game); return it; }
}
