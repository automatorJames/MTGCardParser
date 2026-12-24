using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of the words the card records use (keywords first), each on the card where it is easiest to see: what the engine might pass over without a word. What must happen is taken from the card and the rules.</summary>
public sealed class EngineWordsTests1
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
    static int Poison(Game game, PlayerId? of = null) => game.State.Player(of ?? P1).Poison;

    [Fact]
    public void Toxic_adds_up_over_its_instances()
    {
        var game = Start();
        var it = Put(game, "Annex Sentry");
        Dress(game, "Prosthetic Injector", it);
        Hit(game, it, P1, 1);
        Assert.Equal(2, Poison(game));
    }

    [Fact]
    public void Plague_Nurse_gives_another_toxic_to_what_has_it()
    {
        var game = Start();
        var it = Put(game, "Annex Sentry");
        var nurse = Put(game, "Plague Nurse");
        Use(game, nurse);
        Hit(game, it, P1, 1);
        Assert.Equal(2, Poison(game));
    }

    [Theory]
    [InlineData("Petrified Wood-Kin", 3)]
    [InlineData("Petrified Wood-Kin", 0)]
    [InlineData("Indoraptor, the Perfect Hybrid", 2)]
    [InlineData("Blood Ogre", 3)]
    public void Bloodthirst_x_is_the_damage_dealt_to_the_opponents(string card, int hurt)
    {
        var game = Start();
        if (hurt > 0) Hit(game, Put(game, Bear, P0), P1, hurt, false);
        var it = Cast(game, card, each: 8);
        Assert.Equal(card == "Blood Ogre" ? 1 : hurt, Counters(game, it));
    }

    [Fact]
    public void Bloodlord_of_Vaasgoth_gives_the_spell_bloodthirst()
    {
        var game = Start();
        Put(game, "Bloodlord of Vaasgoth");
        Hit(game, Put(game, Bear, P0), P1, 1, false);
        Assert.Equal(3, Counters(game, Cast(game, Creature("Bat Lady", 1, 1, "Vampire", "{B}"))));
    }

    [Theory]
    [InlineData("Lightning Crafter", "Goblin")]
    [InlineData("Lightning Crafter", "Shaman")]
    [InlineData("Unstoppable Ash", "Warrior")]
    [InlineData("Boggart Mob", "Goblin")]
    public void Champion_takes_either_of_two_kinds(string card, string type)
    {
        var game = Start();
        var other = Put(game, Creature("Sort", 1, 1, type));
        var it = Cast(game, card);
        Assert.Equal("Battlefield,Exile", Zones(game, it, other));
        Dies(game, it);
        Assert.Equal(1, On(game, "Sort"));
    }

    [Fact]
    public void Champion_with_nothing_of_the_kind_is_sacrificed()
    {
        var game = Start();
        Put(game, Bear);
        Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Lightning Crafter")));
    }

    [Fact]
    public void Vanishing_ends_whatever_takes_the_last_counter_off()
    {
        var game = Start();
        var it = Enter(game, "Aven Riftwatcher");
        Assert.Equal(3, Counters(game, it, "time"));
        Count(game, it, "time", -3);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Ulamogs_annihilator_counts_its_counters()
    {
        var game = Start();
        var it = Put(game, "Ulamog, the Defiler");
        Count(game, it, "+1/+1", 2);
        for (var i = 0; i < 4; i++) Put(game, Bear, P1);
        Attack(game, it);
        Assert.Equal(2, On(game, "Test Bear", P1));
    }

    [Fact]
    public void Geyadrone_Dihada_is_protected_from_what_is_corrupted()
    {
        var game = Start();
        var it = Put(game, "Geyadrone Dihada");
        var (foul, clean) = (Put(game, Bear, P1), Put(game, Bear, P1));
        game.Emit(new CountersChanged(foul, "corruption", 1));
        var before = Counters(game, it, "loyalty");
        Hit(game, foul, it, 1);
        Assert.Equal(before, Counters(game, it, "loyalty"));
        Hit(game, clean, it, 1);
        Assert.Equal(before - 1, Counters(game, it, "loyalty"));
    }

    [Fact]
    public void Masako_lets_the_tapped_block()
    {
        var agent = new Do();
        var game = Start(second: agent);
        var tapped = Put(game, Creature("Sleeper"), P1);
        game.Emit(new Tapped(tapped));
        Attack(game, Put(game, Bear));
        Assert.Equal("", Offered(game, agent, true));
        Put(game, "Masako the Humorless", P1);
        Assert.Contains("Sleeper>Test Bear", Offered(game, agent, true));
    }

    [Fact]
    public void Shelkin_Brownie_takes_bands_with_other_away()
    {
        var game = Start(new Do("Wolves of the Hunt"));
        var hunter = Put(game, "Master of the Hunt");
        Use(game, hunter);
        var wolf = Tokens(game)[0].Id;
        Assert.Contains(Now(game, wolf).Keywords, x => x.StartsWith("BandsWithOther"));
        Use(game, Put(game, "Shelkin Brownie"));
        Assert.DoesNotContain(Now(game, wolf).Keywords, x => x.StartsWith("BandsWithOther"));
    }

    [Fact]
    public void Protection_from_a_creature_type_holds_against_a_changeling()
    {
        var game = Start();
        var it = Put(game, "Warren-Scourge Elf");
        Hit(game, Put(game, "Avian Changeling", P1), it, 1);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Hurt(game, it)));
    }

    [Fact]
    public void Defensive_Maneuvers_counts_a_changeling_among_the_type()
    {
        var game = Start(new Do(says: "Goblin"));
        var (it, goblin) = (Put(game, "Avian Changeling"), Put(game, Creature("Gob", 1, 1, "Goblin")));
        Cast(game, "Defensive Maneuvers");
        Assert.Equal(("2/6", "1/5"), (PT(game, it), PT(game, goblin)));
    }

    [Fact]
    public void What_only_the_game_marks_is_no_counter()
    {
        var game = Start();
        var talent = Enter(game, "Innkeeper's Talent");
        game.Emit(new CountersChanged(talent, "class-level", 1));
        Settle(game);
        var troll = Enter(game, "Albino Troll");
        Mana(game);
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, troll));
        Assert.Equal((false, false), (Has(game, talent, "Ward"), Has(game, troll, "Ward")));
    }

    [Fact]
    public void Echo_is_asked_of_who_gained_control()
    {
        var game = Start(second: new Do(yes: false));
        var troll = Enter(game, "Albino Troll");
        Mana(game);
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, troll));
        game.Emit(new ControlChanged(troll, P1));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, troll));
    }

    [Fact]
    public void Echo_is_asked_once()
    {
        var agent = new Do();
        var game = Start(agent);
        var troll = Enter(game, "Albino Troll");
        Mana(game);
        Begin(game, Step.Upkeep);
        Next(game, P1, Step.Upkeep);
        agent.Refuse = true;
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, troll));
    }

    [Fact]
    public void Melee_counts_the_opponent_another_creature_attacks()
    {
        var game = Start();
        var it = Put(game, "Wulfgar of Icewind Dale");
        var walker = Put(game, "Geyadrone Dihada", P1);
        Charge(game, (it, TargetRef.Of(walker)), (Put(game, Bear), TargetRef.Of(P1)));
        var (power, melees) = (Now(game, it).Power, 2);
        Assert.Equal(4 + melees, power);
    }

    [Fact]
    public void Each_instance_of_exalted_counts()
    {
        var game = Start();
        Put(game, "Sublime Archangel");
        Put(game, "Sublime Archangel");
        var bear = Put(game, Bear);
        // The angels: their own and the other's, four; the bear: from each, two.
        Attack(game, bear);
        Assert.Equal("8/8", PT(game, bear));
    }

    [Fact]
    public void Gabriel_Angelfire_takes_rampage()
    {
        var game = Start(new Do(says: "Rampage"));
        var it = Put(game, "Gabriel Angelfire");
        Begin(game, Step.Upkeep);
        Attack(game, it);
        Block(game, (Put(game, Bear, P1), it), (Put(game, Bear, P1), it), (Put(game, Bear, P1), it));
        Assert.Equal("10/10", PT(game, it));
    }

    [Fact]
    public void Gabriel_Angelfire_takes_first_strike()
    {
        var game = Start(new Do(says: "First"));
        var it = Put(game, "Gabriel Angelfire");
        Begin(game, Step.Upkeep);
        Assert.True(Has(game, it, "FirstStrike"));
    }

    [Fact]
    public void Jabaris_Banner_gives_flanking()
    {
        var game = Start();
        var it = Put(game, Bear);
        Use(game, Put(game, "Jabari's Banner"));
        Attack(game, it);
        var wall = Put(game, Creature("Wall", 0, 4, "Wall"), P1);
        Block(game, (wall, it));
        Assert.Equal("-1/3", PT(game, wall));
    }

    [Fact]
    public void Reckless_Pyrosurfer_gains_battle_cry_each_time()
    {
        var game = Start();
        var it = Put(game, "Reckless Pyrosurfer");
        Enter(game, "Forest");
        Enter(game, "Forest");
        var bear = Put(game, Bear);
        Attack(game, it, bear);
        Assert.Equal("4/2", PT(game, bear));
    }

    [Fact]
    public void Afterlife_Insurance_leaves_a_spirit()
    {
        var game = Start();
        var bear = Put(game, Bear);
        Cast(game, "Afterlife Insurance");
        Dies(game, bear);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Fang_of_the_Pack_gives_melee()
    {
        var game = Start();
        Put(game, "Fang of the Pack");
        var bear = Put(game, Bear);
        Begin(game, Step.BeginCombat);
        Attack(game, bear);
        Assert.Equal("3/3", PT(game, bear));
    }

    [Fact]
    public void Fire_Nation_Palace_gives_firebending()
    {
        var game = Start();
        var bear = Put(game, Bear);
        Put(game, "Mountain");
        Use(game, Put(game, "Fire Nation Palace"));
        game.Emit(new PoolEmptied(P0));
        Attack(game, bear);
        Assert.Equal(4, Pool(game));
    }

    // Words no test played.

    [Theory]
    [InlineData(true, "3/2")]
    [InlineData(false, "2/1")]
    public void Unleash_is_a_choice(bool yes, string size)
    {
        var agent = new Do(yes: yes);
        var game = Start(second: agent);
        Next(game, P1);
        var it = Cast(game, "Gore-House Chainwalker", P1);
        Next(game, P0);
        Assert.Equal((size, !yes), (PT(game, it), MayBlock(game, agent, "Gore-House Chainwalker")));
    }

    /// <summary>Whether P1's creature is offered as a blocker of a bear.</summary>
    static bool MayBlock(Game game, Do agent, string name)
    {
        Attack(game, Put(game, Bear));
        return Offered(game, agent, true).Contains(name + ">");
    }

    [Fact]
    public void Bolster_goes_to_the_weakest()
    {
        var game = Start();
        var (small, big) = (Put(game, Creature("Runt", 1, 1)), Put(game, Bear));
        Cast(game, "Cached Defenses");
        Assert.Equal((3, 0), (Counters(game, small), Counters(game, big)));
    }

    [Fact]
    public void Graft_moves_a_counter_once()
    {
        var game = Start();
        var it = Cast(game, "Cytoplast Root-Kin");
        Assert.Equal(4, Counters(game, it));
        var bear = Cast(game, Bear);
        Assert.Equal((3, 1), (Counters(game, it), Counters(game, bear)));
    }

    [Fact]
    public void Detain_stops_attack_block_and_abilities_until_our_next_turn()
    {
        var agent = new Do();
        var game = Start(second: agent);
        var elf = Put(game, "Imagecrafter", P1);
        Cast(game, "Azorius Arrester");
        Assert.False(MayBlock(game, agent, "Imagecrafter"));
        Next(game, P1);
        Assert.False(Can(game, elf, P1));
        Next(game, P0);
        Next(game, P1);
        Assert.True(Can(game, elf, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tribute_is_the_opponents_choice(bool paid)
    {
        var game = Start(second: new Do(yes: paid));
        var it = Cast(game, "Fanatic of Xenagos");
        Assert.Equal((paid ? 1 : 0, "4/4", !paid), (Counters(game, it), PT(game, it), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData(true, 1, 0)]
    [InlineData(false, 0, 1)]
    public void Endure_is_counters_or_a_spirit(bool counters, int put, int tokens)
    {
        var game = Start(new Do(yes: counters, says: counters ? "counter" : "Spirit"));
        var it = Cast(game, "Kin-Tree Nurturer");
        Assert.Equal((put, tokens), (Counters(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Amplify_reveals_what_shares_a_type()
    {
        var game = Start(new Do("Soldier A|Soldier B", picks: "Soldier A|Soldier B"));
        Put(game, Creature("Soldier A", 1, 1, "Soldier"), Zone.Hand);
        Put(game, Creature("Soldier B", 1, 1, "Soldier"), Zone.Hand);
        Put(game, Bear, Zone.Hand);
        Assert.Equal(2, Counters(game, Cast(game, "Daru Stinger")));
    }

    [Fact]
    public void Provoke_untaps_and_makes_it_block()
    {
        var agent = new Do();
        var game = Start(second: agent);
        var sleeper = Put(game, Creature("Sleeper"), P1);
        game.Emit(new Tapped(sleeper));
        Attack(game, Put(game, "Deftblade Elite"));
        Assert.False(It(game, sleeper).Tapped);
        Assert.Contains("Sleeper>Deftblade Elite", Offered(game, agent, true));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Exile)]
    public void Recover_is_paid_or_the_card_exiled(bool pays, Zone zone)
    {
        var game = Start(new Do(yes: pays));
        var it = Put(game, "Controvert", P0, Zone.Graveyard);
        var bear = Put(game, Bear);
        Mana(game);
        Dies(game, bear);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Gravestorm_copies_for_each_permanent_that_died()
    {
        var game = Start(new Do("P1"));
        Dies(game, Put(game, Bear));
        Dies(game, Put(game, Bear, P1));
        var before = Library(game, P1);
        Cast(game, "Bitter Ordeal");
        Assert.Equal(before - 3, Library(game, P1));
    }

    [Fact]
    public void Fateseal_looks_at_the_opponents_library()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var before = Library(game, P1);
        Cast(game, "Spin into Myth");
        Assert.Equal((Zone.Library, before + 1), (In(game, bear), Library(game, P1)));
    }

    [Fact]
    public void Aura_swap_trades_places()
    {
        var game = Start(new Do("Dragon Grip|Test Bear", picks: "Dragon Grip"));
        var bear = Put(game, Bear);
        var wings = Put(game, "Arcanum Wings");
        game.Emit(new Attached(wings, bear));
        var grip = Put(game, "Dragon Grip", P0, Zone.Hand);
        Use(game, wings);
        Assert.Equal(("4/2", "Hand,Battlefield"), (PT(game, bear), Zones(game, wings, grip)));
    }

    [Fact]
    public void Jump_start_is_given_by_Niv_Mizzet()
    {
        var game = Start();
        Put(game, "Niv-Mizzet, Supreme");
        var two = Put(game, "Repulsive Mutation", P0, Zone.Graveyard);
        var one = Put(game, "Gild", P0, Zone.Graveyard);
        Put(game, Bear, Zone.Hand);
        Put(game, Bear);
        Assert.Equal((true, false), (CanCast(game, two), CanCast(game, one)));
        CastIt(game, two);
        Assert.Equal((Zone.Exile, 0), (In(game, two), Hand(game)));
    }

    [Theory]
    [InlineData("Flying")]
    [InlineData("FirstStrike")]
    [InlineData("Trample")]
    [InlineData("ProtectionFromRed")]
    public void Escaped_Shapeshifter_takes_after_theirs(string keyword)
    {
        var game = Start();
        var it = Put(game, "Escaped Shapeshifter");
        Assert.False(Has(game, it, keyword));
        Put(game, Bear with { Name = "Showy", Keywords = [keyword] }, P1);
        Assert.True(Has(game, it, keyword));
    }

    [Fact]
    public void Epochrasite_comes_back_after_three_upkeeps_with_haste()
    {
        var game = Start();
        var it = Cast(game, "Epochrasite");
        Assert.Equal(0, Counters(game, it));
        Dies(game, it);
        Assert.Equal((Zone.Exile, 3), (In(game, it), Counters(game, it, "time")));
        for (var i = 0; i < 3; i++) Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 3, true), (In(game, it), Counters(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Bloodrush_from_the_hand()
    {
        var game = Start();
        var bear = Put(game, Bear);
        var it = Put(game, "Ghor-Clan Rampager", P0, Zone.Hand);
        Attack(game, bear);
        Use(game, it);
        Assert.Equal(("6/6", true, Zone.Graveyard), (PT(game, bear), Has(game, bear, "Trample"), In(game, it)));
    }

    [Fact]
    public void Cohort_taps_an_ally()
    {
        var game = Start(new Do("Friend"));
        var it = Put(game, "Munda's Vanguard");
        Assert.False(Can(game, it));
        var friend = Put(game, Creature("Friend", 1, 1, "Ally"));
        Use(game, it);
        Assert.Equal((true, 1, 1), (It(game, friend).Tapped, Counters(game, friend), Counters(game, it)));
    }

    [Fact]
    public void Repartee_blinks_a_creature_until_the_end_step()
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Conciliator's Duelist");
        var bear = Put(game, Bear, P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(Zone.Exile, In(game, bear));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, bear), It(game, bear).Controller));
    }

    [Fact]
    public void Magebane_Armor_stops_all_but_combat_damage()
    {
        var game = Start();
        var it = Put(game, Bear with { Name = "Owl", Keywords = ["Flying"] });
        Dress(game, "Magebane Armor", it);
        Assert.Equal(("4/6", false), (PT(game, it), Has(game, it, "Flying")));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(0, Hurt(game, it));
        Attack(game, it);
        Block(game, (Put(game, Bear, P1), it));
        Clash(game);
        Assert.Equal(2, Hurt(game, it));
    }

    [Fact]
    public void Trip_Wire_and_Zuo_Ci_know_horsemanship()
    {
        var agent = new Do();
        var game = Start(second: agent);
        var rider = Put(game, Bear with { Name = "Rider", Keywords = ["Horsemanship"] }, P1);
        Put(game, Bear, P1);
        Attack(game, Put(game, "Zuo Ci, the Mocking Sage"));
        Assert.Equal("Test Bear>Zuo Ci, the Mocking Sage", Offered(game, agent, true));
        Next(game, P0);
        Cast(game, "Trip Wire");
        Assert.Equal(Zone.Graveyard, In(game, rider));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 3)]
    public void Fewer_creatures_than_an_opponent(int theirs, int tokens)
    {
        var game = Start();
        Put(game, Bear);
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1);
        Hit(game, Put(game, "Mountain", P1), P0, 3, false);
        Cast(game, "Timely Reinforcements");
        Assert.Equal((tokens, 23), (Tokens(game).Count, Life(game)));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Even_the_Odds_needs_fewer(int theirs, bool castable)
    {
        var game = Start();
        Put(game, Bear);
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1);
        Assert.Equal(castable, CanCast(game, Put(game, "Even the Odds", P0, Zone.Hand)));
    }

    [Fact]
    public void Gild_makes_gold()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        Cast(game, "Gild");
        Assert.Equal((Zone.Exile, 1), (In(game, bear), Tokens(game).Count));
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        game.Emit(new PoolEmptied(P0));
        CastIt(game, bolt);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Imagecrafter_cannot_name_wall()
    {
        var agent = new Do("Test Bear", says: "Wall|Elf");
        var game = Start(agent);
        var bear = Put(game, Bear);
        Put(game, Creature("Hedge", 0, 4, "Wall"), P1);
        Put(game, Creature("Archer", 1, 1, "Elf"), P1);
        Use(game, Put(game, "Imagecrafter"));
        Assert.Contains("Elf", Now(game, bear).Subtypes);
        Assert.DoesNotContain("Bear", Now(game, bear).Subtypes);
    }

    [Theory]
    [InlineData(null, 0, 18)]
    [InlineData("{1}{b}", 0, 20)]
    [InlineData("{2}{u}", 3, 18)]
    public void Ana_Battlemage_is_kicked_either_way_or_both(string no, int left, int life)
    {
        var game = Start(new Do("P1|Test Bear", no: no));
        var bear = Put(game, Bear, P1);
        for (var i = 0; i < 3; i++) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Ana Battlemage", each: 8);
        Assert.Equal((left, life, life == 18), (Hand(game, P1), Life(game, P1), It(game, bear).Tapped));
    }

    [Theory]
    [InlineData("Anavolver", null, "6/6")]
    [InlineData("Anavolver", "{b}", "5/5")]
    [InlineData("Anavolver", "{1}{u}", "4/4")]
    public void Volvers_enter_with_what_was_paid(string card, string no, string size)
    {
        var game = Start(new Do(no: no));
        var it = Cast(game, card, each: 8);
        Assert.Equal((size, no != "{1}{u}", no != "{b}"), (PT(game, it), Has(game, it, "Flying"), Can(game, it)));
    }

    [Theory]
    [InlineData(true, 0, 1)]
    [InlineData(false, 3, 0)]
    public void Kitnap_stuns_where_no_gift_was_promised(bool gift, int stun, int drawn)
    {
        var game = Start(new Do("Test Bear", yes: gift));
        var bear = Put(game, Bear, P1);
        Cast(game, "Kitnap");
        Assert.Equal((P0, true, stun, drawn), (It(game, bear).Controller, It(game, bear).Tapped, Counters(game, bear, "stun"), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Parting_Gust_brings_it_back_where_no_gift_was_promised(bool gift)
    {
        var game = Start(new Do("Test Bear", yes: gift));
        var bear = Put(game, Bear, P1);
        Cast(game, "Parting Gust");
        Assert.Equal((Zone.Exile, gift ? 1 : 0), (In(game, bear), Tokens(game, P1).Count));
        Begin(game, Step.End);
        Assert.Equal((gift ? Zone.Exile : Zone.Battlefield, gift ? 0 : 1), (In(game, bear), Counters(game, bear)));
    }

    [Fact]
    public void Skyclave_Shade_is_cast_from_the_graveyard_after_a_land()
    {
        var game = Start();
        var it = Put(game, "Skyclave Shade", P0, Zone.Graveyard);
        Assert.False(CanCast(game, it));
        Enter(game, "Forest");
        Assert.True(CanCast(game, it));
        CastIt(game, it);
        Assert.Equal("5/3", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Noncombat_damage_calls_Grim_Repriser(bool combat)
    {
        var game = Start();
        var it = Put(game, "Grim Repriser", P0, Zone.Graveyard);
        Hit(game, Put(game, Bear), P1, 2, combat);
        Mana(game);
        Assert.Equal(!combat, Can(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Command_the_Stage_returns_after_noncombat_damage(bool combat)
    {
        var game = Start();
        var it = Put(game, "Command the Stage", P0, Zone.Graveyard);
        Hit(game, Put(game, Bear), P1, 2, combat);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(combat ? Zone.Graveyard : Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("Corpse Cur", "Blight Mamba")]
    [InlineData("Halimar Tidecaller", "Coastal Discovery")]
    [InlineData("Murasa Sproutling", "Skyclave Shade")]
    public void Keywords_are_known_in_the_graveyard(string card, string wanted)
    {
        var game = Start(new Do("Test Bear|" + wanted));
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        var it = Put(game, wanted, P0, Zone.Graveyard);
        Cast(game, card);
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, it), In(game, bear)));
    }

    [Fact]
    public void Otrimi_returns_a_card_with_mutate()
    {
        var game = Start(new Do("Gemrazer|Test Bear"));
        Put(game, Bear, P0, Zone.Graveyard);
        var it = Put(game, "Gemrazer", P0, Zone.Graveyard);
        Hit(game, Put(game, "Otrimi, the Ever-Playful"), P1, 6);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Arcbound_Overseer_grows_the_modular_and_moves_its_counters_once()
    {
        var game = Start(new Do("Arcbound Worker"));
        var it = Cast(game, "Arcbound Overseer", each: 8);
        var (worker, bear) = (Cast(game, "Arcbound Worker"), Put(game, Bear));
        Begin(game, Step.Upkeep);
        Assert.Equal((7, 2, 0), (Counters(game, it), Counters(game, worker), Counters(game, bear)));
        Dies(game, it);
        Assert.Equal(9, Counters(game, worker));
    }

    [Fact]
    public void Aurora_Phoenix_returns_for_a_spell_with_cascade()
    {
        var game = Start();
        var it = Put(game, "Aurora Phoenix", P0, Zone.Graveyard);
        Cast(game, Bear);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Top(game, Bear);
        Cast(game, "Bloodbraid Elf");
        Assert.Equal((Zone.Hand, 2), (In(game, it), On(game, "Test Bear")));
    }

    [Fact]
    public void Corrupted_Crossroads_pays_for_devoid_alone()
    {
        var game = Start();
        Put(game, "Corrupted Crossroads");
        var bear = Put(game, Creature("Cheap", cost: "{G}"), Zone.Hand);
        var it = Put(game, "Sludge Crawler", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var can = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal((false, true), (can.Contains(bear), can.Contains(it)));
        CastIt(game, it);
        Assert.Equal(19, Life(game));
    }

    [Fact]
    public void Frost_Raptor_shrouds_itself()
    {
        var game = Start();
        var it = Put(game, "Frost Raptor");
        for (var i = 0; i < 2; i++) Put(game, "Snow-Covered Island");
        game.Emit(new PoolEmptied(P0));
        game.Take(Abilities(game, it)[0], P0);
        Settle(game);
        Assert.True(Has(game, it, "Shroud"));
        Next(game, P1);
        Assert.False(Has(game, it, "Shroud"));
    }

    [Fact]
    public void Parallax_Inhibitor_and_Venerated_Teacher_find_their_keyword()
    {
        var game = Start();
        var (fading, level, bear) = (Enter(game, "Blastoderm"), Put(game, "Student of Warfare"), Put(game, Bear));
        Use(game, Put(game, "Parallax Inhibitor"));
        Cast(game, "Venerated Teacher");
        Assert.Equal((4, 2, 0, 0), (Counters(game, fading, "fade"), Counters(game, level, "level"), Counters(game, bear, "fade"), Counters(game, bear, "level")));
    }

    [Fact]
    public void Jadar_makes_one_decayed_zombie()
    {
        var game = Start();
        Put(game, "Jadar, Ghoulcaller of Nephalia");
        Begin(game, Step.End);
        Begin(game, Step.End);
        var zombie = Assert.Single(Tokens(game)).Id;
        Next(game, P0);
        Attack(game, zombie);
        Assert.Equal(Zone.Battlefield, In(game, zombie));
        Begin(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Lord Magnus", "Plainswalk", "Plains")]
    [InlineData("Lord Magnus", "Forestwalk", "Forest")]
    [InlineData("Undertow", "Islandwalk", "Island")]
    [InlineData("Quagmire", "Swampwalk", "Swamp")]
    [InlineData("Crevasse", "Mountainwalk", "Mountain")]
    [InlineData("Great Wall", "Plainswalk", "Plains")]
    public void Landwalkers_are_blocked_as_though_they_were_none(string card, string walk, string land)
    {
        var agent = new Do();
        var game = Start(second: agent);
        Put(game, land, P1);
        var it = Put(game, Bear with { Name = "Walker", Keywords = [walk] });
        Put(game, Bear, P1);
        Attack(game, it);
        Assert.Equal("", Offered(game, agent, true));
        Put(game, card, P1);
        Assert.Contains("Test Bear>Walker", Offered(game, agent, true));
    }

    [Fact]
    public void Obscura_Interceptor_connives_and_returns_a_spell()
    {
        var game = Start(new Do("Dud", picks: "Test Bear"));
        Put(game, Bear, P0, Zone.Hand);
        Next(game, P1);
        var spell = Cast(game, Spell("Dud", "{1}"), P1, settle: false);
        var it = Cast(game, "Obscura Interceptor");
        Assert.Equal((Zone.Hand, 1), (In(game, spell), Counters(game, it)));
    }

    [Fact]
    public void Stenn_cannot_choose_creatures_or_lands()
    {
        var agent = new Do(says: "Creature|Land|Artifact");
        var game = Start(agent);
        Cast(game, "Stenn, Paranoid Partisan");
        Assert.True(CanPay(game, Put(game, Thing("Box", "{2}", "Artifact"), Zone.Hand), 1, null));
        Assert.False(CanPay(game, Put(game, Creature("Cheap", cost: "{2}"), Zone.Hand), 1, null));
    }

    [Theory]
    [InlineData("Frenzied Baloth", 1)]
    [InlineData("Questing Beast", 1)]
    [InlineData("Mark of Asylum", 0)]
    public void Combat_damage_cannot_be_prevented(string card, int dealt)
    {
        var game = Start();
        Put(game, card);
        Cast(game, "Holy Day", P1);
        var bear = Put(game, Bear);
        Attack(game, bear);
        Clash(game);
        Assert.Equal(20 - 2 * dealt, Life(game, P1));
    }

    [Theory]
    [InlineData("Red", "4/3")]
    [InlineData("Green", "6/5")]
    public void Halam_Djinn_shrinks_where_red_is_most_common(string color, string size)
    {
        var game = Start();
        var it = Put(game, "Halam Djinn");
        var cost = color == "Red" ? "{R}" : "{G}";
        Put(game, Creature("One", cost: cost), P1);
        Put(game, Creature("Two", cost: cost), P1);
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Gideon_becomes_as_large_as_his_loyalty()
    {
        var game = Start(new Do("P1"));
        var it = Enter(game, "Gideon, Champion of Justice");
        Put(game, Bear, P1);
        Put(game, Bear, P1);
        Use(game, it);
        Assert.Equal(7, Counters(game, it, "loyalty"));
        Next(game, P0);
        game.Take(Abilities(game, it).First(x => x.Text.StartsWith("[0]") || x.Index == 1), P0);
        Settle(game);
        Assert.Equal(("7/7", true, true, true), (PT(game, it), Now(game, it).Types.Contains("Planeswalker"), Now(game, it).Subtypes.Contains("Soldier"), Has(game, it, "Indestructible")));
        Hit(game, Put(game, Bear, P1), it, 3);
        Assert.Equal((7, 0), (Counters(game, it, "loyalty"), Hurt(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Surge_condition_asks_for_the_surge_cost(bool surge)
    {
        var game = Start();
        var bear = Put(game, Bear);
        if (surge) Cast(game, Spell("Dud", "{1}"));
        var it = Put(game, "Reckless Bushwhacker", P0, Zone.Hand);
        Mana(game);
        CastIt(game, it, way: x => surge == (x.Alternative != -1));
        Assert.Equal((surge ? "3/2" : "2/2", surge), (PT(game, bear), Has(game, bear, "Haste")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leonardo_enters_attacking_only_when_he_sneaks(bool sneak)
    {
        var game = Start();
        var bear = Put(game, Bear);
        var it = Put(game, "Leonardo, Leader in Blue", P0, Zone.Hand);
        Mana(game, 8);
        if (sneak)
        {
            Attack(game, bear);
            Begin(game, Step.DeclareBlockers);
            CastIt(game, it, way: x => x.Alternative != -1);
        }
        else CastIt(game, it);
        Assert.Equal((sneak, sneak ? "4/1" : "2/1", sneak ? Zone.Hand : Zone.Battlefield), (It(game, it).Tapped, PT(game, it), In(game, bear)));
    }

    [Fact]
    public void A_Mutavault_token_is_a_land_that_animates()
    {
        var game = Start();
        Cast(game, "Mutable Explorer");
        var token = Assert.Single(Tokens(game));
        Assert.True(token.Tapped && token.Card.IsLand);
        game.Emit(new Untapped(token.Id));
        Use(game, token.Id);
        Assert.Equal("2/2", PT(game, token.Id));
    }


    [Theory]
    [InlineData("grace", "grace", Zone.Battlefield, Zone.Battlefield)]
    [InlineData("grace", "condemnation", Zone.Graveyard, Zone.Graveyard)]
    [InlineData("condemnation", "condemnation", Zone.Graveyard, Zone.Graveyard)]
    public void Magister_of_Worth_heeds_the_votes(string mine, string theirs, Zone dead, Zone living)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var buried = Put(game, Bear, P1, Zone.Graveyard);
        var bear = Put(game, Bear);
        var it = Cast(game, "Magister of Worth");
        Assert.Equal((dead, living, Zone.Battlefield), (In(game, buried), In(game, bear), In(game, it)));
    }

    [Theory]
    [InlineData("carnage", "carnage", 0, Zone.Graveyard)]
    [InlineData("carnage", "homage", 1, Zone.Battlefield)]
    public void Coercive_Portal_draws_on_a_tie(string mine, string theirs, int drawn, Zone zone)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var it = Put(game, "Coercive Portal");
        var bear = Put(game, Bear, P1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal((drawn, zone, zone), (Hand(game), In(game, it), In(game, bear)));
    }

    [Theory]
    [InlineData("sickness", "sickness", 2, Zone.Graveyard)]
    [InlineData("sickness", "psychosis", 0, Zone.Battlefield)]
    public void Bite_of_the_Black_Rose_heeds_the_votes(string mine, string theirs, int held, Zone zone)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var bear = Put(game, Bear, P1);
        Put(game, Bear, P1, Zone.Hand);
        Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Bite of the Black Rose");
        Assert.Equal((held, zone), (Hand(game, P1), In(game, bear)));
    }

    [Theory]
    [InlineData("time", "time", 0)]
    [InlineData("time", "knowledge", 3)]
    public void Plea_for_Power_heeds_the_votes(string mine, string theirs, int drawn)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        Cast(game, "Plea for Power");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("redhorn pass", "mines of moria", 1, 1)]
    [InlineData("redhorn pass", "redhorn pass", 2, 0)]
    public void Travel_Through_Caradhras_does_each_vote(string mine, string theirs, int lands, int cards)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        Put(game, Bear, Zone.Graveyard);
        var it = Cast(game, "Travel Through Caradhras");
        Assert.Equal((lands, cards, Zone.Exile), (On(game, "Forest"), Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("evidence", "bribery", 2, 1)]
    [InlineData("bribery", "bribery", 0, 3)]
    public void Tivit_votes_twice(string mine, string theirs, int clues, int treasures)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        Cast(game, "Tivit, Seller of Secrets");
        Assert.Equal((clues, treasures), (Tokens(game).Count(x => x.Card.Subtypes.Contains("Clue")), Tokens(game).Count(x => x.Card.Subtypes.Contains("Treasure"))));
    }

    [Fact]
    public void Waking_the_Trolls_counts_the_difference()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Put(game, "Forest");
        Put(game, "Plains", P1);
        var saga = Put(game, "Waking the Trolls");
        Count(game, saga, "lore", 2 - Counters(game, saga, "lore"));
        var (mine, theirs) = (game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == P0), game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == P1));
        Count(game, saga, "lore", 1);
        Assert.Equal(mine - theirs, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Cloudspire Captain", 2, true)]
    [InlineData("Test Bear", 2, false)]
    public void A_captain_crews_as_though_stronger(string crew, int power, bool can)
    {
        var game = Start();
        var tank = Put(game, "Consulate Dreadnought");
        var ship = Put(game, "Heart of Kiran");
        if (crew == "Test Bear") Put(game, Bear); else Put(game, crew);
        Assert.Equal((can, false, power), (Can(game, ship), Can(game, tank), 2));
    }

    [Fact]
    public void Country_Roads_makes_a_pilot_that_crews()
    {
        var game = Start();
        Put(game, "Heart of Kiran");
        var ship = game.State.Battlefield.Last(x => x.Card.Name == "Heart of Kiran").Id;
        Use(game, Put(game, "Country Roads"));
        Assert.Single(Tokens(game));
        Assert.True(Can(game, ship));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]
    public void Play_Blitzball_is_won_with_six(int damage, bool won)
    {
        var game = Start();
        var bear = Put(game, Bear);
        var it = Put(game, "Sidequest: Play Blitzball // World Champion, Celestial Weapon");
        Hit(game, bear, P1, damage);
        Begin(game, Step.EndCombat);
        Assert.Equal((won, won), (It(game, it).AttachedTo == bear, It(game, it).Transformed));
    }

    [Fact]
    public void Unlucky_Cabbage_Merchant_leaves_for_the_library()
    {
        var game = Start();
        var it = Cast(game, "Unlucky Cabbage Merchant");
        var food = Assert.Single(Tokens(game)).Id;
        Use(game, food);
        Assert.Equal((1, Zone.Library, 23), (On(game, "Forest"), In(game, it), Life(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Berg_Strider_asks_for_snow(bool snow)
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        for (var i = 0; i < 5; i++) Put(game, snow ? "Snow-Covered Island" : "Island");
        var it = Put(game, "Berg Strider", P0, Zone.Hand);
        CastIt(game, it);
        Assert.True(It(game, bear).Tapped);
        Wakes(game, P1);
        Assert.Equal(snow, It(game, bear).Tapped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sandmans_Quicksand_spares_ours_for_its_mayhem_cost(bool mayhem)
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bear), Put(game, Bear, P1));
        var it = Put(game, "Sandman's Quicksand", P0, Zone.Hand);
        if (mayhem) game.Emit(new Discarded(P0, it));
        if (mayhem) game.MoveToZone(it, Zone.Graveyard);
        Mana(game);
        CastIt(game, it);
        Assert.Equal((mayhem ? Zone.Battlefield : Zone.Graveyard, Zone.Graveyard), (In(game, mine), In(game, theirs)));
    }

    [Fact]
    public void Fumiko_has_bushido_for_each_attacker()
    {
        var game = Start();
        var it = Put(game, "Fumiko the Lowblood");
        var bear = Put(game, Bear);
        Attack(game, it, bear);
        Block(game, (Put(game, Bear, P1), it));
        Assert.Equal("5/4", PT(game, it));
    }

    [Fact]
    public void Infantry_Shield_mobilizes_the_wearers_power()
    {
        var game = Start();
        var bear = Put(game, Bear);
        Dress(game, "Infantry Shield", bear);
        var power = Now(game, bear).Power;
        Attack(game, bear);
        Assert.Equal(power, Tokens(game).Count);
    }

    [Fact]
    public void Earl_of_Squirrel_makes_tokens_squirrels()
    {
        var game = Start();
        Put(game, "Earl of Squirrel");
        Put(game, "Heart of Kiran");
        Use(game, Put(game, "Country Roads"));
        Assert.Equal("2/2", PT(game, Tokens(game)[0].Id));
        Hit(game, Tokens(game)[0].Id, P1, 2);
        Assert.Single(Tokens(game));
        Hit(game, game.State.Battlefield.First(x => x.Card.Name == "Earl of Squirrel").Id, P1, 2);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Mesmeric_Sliver_lets_each_sliver_fateseal()
    {
        var agent = new Do();
        var game = Start(agent);
        var before = agent.Asked.Count;
        Cast(game, "Mesmeric Sliver");
        Assert.True(agent.Asked.Count > before);
    }

    [Fact]
    public void Secret_of_Bloodbending_takes_their_combat()
    {
        var game = Start(new Do(no: "waterbend"));
        Cast(game, "Secret of Bloodbending");
        Assert.Contains(game.Log.OfType<PlayerControlGained>(), x => x.Player == P1 && x.Period == "CombatPhase");
    }

    [Fact]
    public void Secret_of_Bloodbending_takes_their_turn_for_ten_more()
    {
        var game = Start();
        Cast(game, "Secret of Bloodbending", each: 8);
        Assert.Contains(game.Log.OfType<PlayerControlGained>(), x => x.Player == P1 && x.Period == "Turn");
        Assert.DoesNotContain(game.Log.OfType<PlayerControlGained>(), x => x.Period == "CombatPhase");
    }

    [Fact]
    public void Cacophony_Unleashed_wakes_with_an_enchantment()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var it = Cast(game, "Cacophony Unleashed");
        Assert.Equal((Zone.Graveyard, "6/6", true, true), (In(game, bear), PT(game, it), Now(game, it).Types.Contains("Enchantment"), Has(game, it, "Deathtouch")));
        Next(game, P0);
        Assert.False(Now(game, it).IsCreature);
    }

    [Theory]
    [InlineData("Mark of Asylum")]
    [InlineData("The Wanderer")]
    [InlineData("Blessed Sanctuary")]
    [InlineData("Tajic, Legion's Edge")]
    public void Preventing_noncombat_damage_leaves_combat_damage(string card)
    {
        var game = Start();
        Put(game, card);
        var bear = Put(game, Creature("Ox", 0, 8, "Ox"));
        Hit(game, Put(game, "Mountain", P1), bear, 1);
        Assert.Equal(0, Hurt(game, bear) - Hurt(game, bear));
        game.DealDamage(Put(game, Bear, P1), TargetRef.Of(bear), 2, false);
        Assert.Equal(0, Hurt(game, bear));
        game.DealDamage(Put(game, Bear, P1), TargetRef.Of(bear), 2, true);
        Assert.Equal(2, Hurt(game, bear));
    }

    [Fact]
    public void Ellivere_gives_a_virtuous_role()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear);
        Cast(game, "Ellivere of the Wild Court");
        var role = Assert.Single(Tokens(game));
        Assert.Equal((bear, "3/3"), (role.AttachedTo, PT(game, bear)));
    }

    [Fact]
    public void Lost_Legacy_cannot_name_an_artifact_and_draws_for_the_hand()
    {
        var agent = new Do("P1", says: "Test Bear");
        var game = Start(agent);
        Put(game, Bear, P1, Zone.Hand);
        Put(game, Bear, P1, Zone.Graveyard);
        Put(game, Thing("Box", "{2}", "Artifact"), P1, Zone.Hand);
        Cast(game, "Lost Legacy");
        Assert.Equal((2, "Box|Plains"), (game.State.Player(P1).Exile.Count(x => game.State.Object(x).Card.Name == "Test Bear"), Held(game, P1)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Arachne_taxes_the_chosen_type(int mana)
    {
        var game = Start(new Do(says: "Creature|Artifact"));
        Cast(game, "Arachne, Psionic Weaver");
        Assert.Equal(mana == 2, CanPay(game, Put(game, Thing("Box", "{1}", "Artifact"), Zone.Hand), mana, null));
        Assert.True(CanPay(game, Put(game, Creature("Cheap", cost: "{1}"), Zone.Hand), 1, null));
    }

    [Fact]
    public void Thriving_Isle_offers_no_blue()
    {
        var agent = new Do(says: "Blue|Red");
        var game = Start(agent);
        var it = Enter(game, "Thriving Isle");
        Assert.DoesNotContain(agent.Asked, x => x.Contains("Blue") && x.Contains("Red"));
        game.Emit(new Untapped(it));
        Assert.True(CanPay(game, Put(game, Creature("Cheap", cost: "{R}"), Zone.Hand), 0, null));
        Assert.False(CanPay(game, Put(game, Creature("Green", cost: "{G}"), Zone.Hand), 0, null));
    }

    [Fact]
    public void Sinister_Concierge_is_suspended()
    {
        var game = Start(new Do(few: true));
        var it = Put(game, "Sinister Concierge");
        Dies(game, it);
        Assert.True(Game.IsSuspended(game.State, It(game, it)));
    }

    [Fact]
    public void Rory_Williams_is_suspended_as_he_is_cast()
    {
        var game = Start();
        var it = Cast(game, "Rory Williams");
        Assert.Equal((true, 1), (Game.IsSuspended(game.State, It(game, it)), Tokens(game).Count));
    }

    [Theory]
    [InlineData("return", 1, Zone.Exile)]
    [InlineData("embark", 7, Zone.Graveyard)]
    public void Sail_into_the_West_heeds_the_votes(string vote, int held, Zone zone)
    {
        var game = Start(new Do(says: vote), new Do(says: vote));
        Put(game, Bear, Zone.Graveyard);
        var it = Cast(game, "Sail into the West");
        Assert.Equal((held, zone), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("profit", "security", 2, 1)]
    [InlineData("profit", "profit", 4, 0)]
    public void Emissary_Green_counts_the_votes(string mine, string theirs, int treasures, int counters)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var bear = Put(game, Bear);
        Attack(game, Put(game, "Emissary Green"));
        Assert.Equal((treasures, counters), (Tokens(game).Count, Counters(game, bear)));
    }

    [Fact]
    public void Psychic_Pickpocket_returns_one_permanent()
    {
        var game = Start();
        var foes = new[] { Put(game, Bear, P1), Put(game, Bear, P1) };
        Cast(game, "Psychic Pickpocket");
        Assert.Equal(1, foes.Count(x => In(game, x) == Zone.Hand));
    }

    [Fact]
    public void An_army_may_be_a_changeling()
    {
        var game = Start();
        var it = Put(game, "Avian Changeling");
        Cast(game, "Dreadhorde Invasion");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, 0), (Counters(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Prowl_counts_a_changelings_damage()
    {
        var game = Start();
        Hit(game, Put(game, "Avian Changeling"), P1, 2);
        var it = Put(game, "Notorious Throng", P0, Zone.Hand);
        Mana(game, 8);
        CastIt(game, it, way: x => x.Alternative != -1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Vanishing_ends_by_its_own_upkeeps()
    {
        var game = Start();
        var it = Enter(game, "Aven Riftwatcher");
        for (var i = 0; i < 2; i++) Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Counters(game, it, "time")));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 24), (In(game, it), Life(game)));
    }

    [Fact]
    public void Tolaria_takes_banding_away()
    {
        var game = Start(new Do("Benalish Hero"));
        var hero = Put(game, "Benalish Hero");
        Begin(game, Step.Upkeep);
        Use(game, Put(game, "Tolaria"));
        Assert.False(Has(game, hero, "Banding"));
    }

    [Theory]
    [InlineData("Necravolver", "{w}", "4/4")]
    [InlineData("Necravolver", "{1}{g}", "3/3")]
    [InlineData("Degavolver", null, "4/4")]
    [InlineData("Cetavolver", null, "4/4")]
    [InlineData("Rakavolver", null, "5/5")]
    public void The_other_volvers_enter_with_what_was_paid(string card, string no, string size)
    {
        var game = Start(new Do(no: no));
        Assert.Equal(size, PT(game, Cast(game, card, each: 8)));
    }

    [Theory]
    [InlineData(null, 23, Zone.Graveyard)]
    [InlineData("{w}", 20, Zone.Graveyard)]
    [InlineData("{2}{b}", 23, Zone.Battlefield)]
    public void Stormscape_Battlemage_does_what_was_paid(string no, int life, Zone zone)
    {
        var game = Start(new Do(no: no));
        var bear = Put(game, Bear, P1);
        Cast(game, "Stormscape Battlemage", each: 8);
        Assert.Equal((life, zone), (Life(game), In(game, bear)));
    }

    [Theory]
    [InlineData("Blight Mamba", 17)]
    [InlineData("Test Bear", 20)]
    public void Burn_the_Impure_hurts_the_infectors_controller(string foe, int life)
    {
        var game = Start();
        if (foe == "Test Bear") Put(game, Bear, P1); else Put(game, foe, P1);
        Cast(game, "Burn the Impure");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("{W}", 18)]
    [InlineData("{G}", 20)]
    public void Cinder_Cloud_asks_what_died(string cost, int life)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", cost: cost), P1);
        Cast(game, "Cinder Cloud");
        Assert.Equal((Zone.Graveyard, life), (In(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Earwig_Squad_searches_for_its_prowl_cost(bool prowl)
    {
        var game = Start();
        Hit(game, Put(game, Creature("Gob", 1, 1, "Goblin")), P1, 1);
        var it = Put(game, "Earwig Squad", P0, Zone.Hand);
        var before = Library(game, P1);
        Mana(game);
        CastIt(game, it, way: x => prowl == (x.Alternative != -1));
        Assert.Equal((Zone.Battlefield, before - (prowl ? 3 : 0)), (In(game, it), Library(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rafter_Demon_asks_for_its_spectacle_cost(bool spectacle)
    {
        var game = Start();
        Put(game, Bear, P1, Zone.Hand);
        Hit(game, Put(game, Bear), P1, 1);
        var it = Put(game, "Rafter Demon", P0, Zone.Hand);
        Mana(game);
        CastIt(game, it, way: x => spectacle == (x.Alternative != -1));
        Assert.Equal(spectacle ? 0 : 1, Hand(game, P1));
    }

    [Fact]
    public void Fold_into_Aether_gives_them_a_creature()
    {
        var game = Start();
        var bear = Put(game, Bear, P1, Zone.Hand);
        Next(game, P1);
        var spell = Cast(game, Spell("Dud", "{1}"), P1, settle: false);
        Cast(game, "Fold into Aether");
        Assert.Equal("Graveyard,Battlefield", Zones(game, spell, bear));
    }

    [Fact]
    public void Guardian_of_the_Ages_wakes()
    {
        var game = Start();
        var it = Put(game, "Guardian of the Ages", P1);
        Attack(game, Put(game, Bear));
        Assert.Equal((false, true), (Has(game, it, "Defender"), Has(game, it, "Trample")));
        Next(game, P1);
        Assert.False(Has(game, it, "Defender"));
    }

    [Fact]
    public void Momentum_Rumbler_gains_one_then_the_other()
    {
        var game = Start();
        var it = Put(game, "Momentum Rumbler");
        Attack(game, it);
        Assert.Equal((true, false), (Has(game, it, "FirstStrike"), Has(game, it, "DoubleStrike")));
        Next(game, P0);
        Attack(game, it);
        Assert.True(Has(game, it, "DoubleStrike"));
        Assert.Equal(1, Counters(game, it, "first strike"));
    }

    [Theory]
    [InlineData("Country Roads")]
    [InlineData("Hostile Desert")]
    public void Arid_Archway_surveils_for_another_desert(string other)
    {
        var game = Start(new Do(other, picks: other));
        Put(game, other);
        Enter(game, "Arid Archway");
        Assert.Equal(1, Hand(game));
        Assert.Equal(other == "Hostile Desert", game.State.Player(P0).Graveyard.Count == 1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Moonstone_Harbinger_hears_life_gained_or_lost(bool gained)
    {
        var game = Start();
        var it = Put(game, "Moonstone Harbinger");
        for (var i = 0; i < 2; i++)
        {
            game.Emit(new LifeChanged(P0, gained ? 2 : -2, "test"));
            Settle(game);
        }
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData("Annex Sentry", 1)]
    [InlineData("Test Bear", 0)]
    public void Compleat_Devotion_draws_for_toxic(string card, int drawn)
    {
        var game = Start();
        if (card == "Test Bear") Put(game, Bear); else Put(game, card);
        Cast(game, "Compleat Devotion");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Vigilance", 14)]
    [InlineData("Reach", 18)]
    public void Solid_Footing_hits_with_toughness(string keyword, int life)
    {
        var game = Start();
        var it = Put(game, Creature("Ox", 1, 5, "Ox") with { Keywords = [keyword] });
        Dress(game, "Solid Footing", it);
        Attack(game, it);
        Clash(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Darksteel_Angel_lets_no_minus_counters_be_put()
    {
        var game = Start();
        Put(game, "Darksteel Angel");
        var bear = Put(game, Bear);
        game.DealDamage(Put(game, "Blight Mamba", P1), TargetRef.Of(bear), 1, true);
        Settle(game);
        Assert.Equal("2/2", PT(game, bear));
        Hit(game, Put(game, Bear, P1), P0, 30);
        Assert.False(game.State.Player(P0).Lost);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void Monastery_Raid_exiles_x_for_its_freerunning_cost(bool freerunning, int exiled)
    {
        var game = Start(new Do(number: 3));
        Hit(game, Put(game, Creature("Knife", 1, 1, "Assassin")), P1, 1);
        var it = Put(game, "Monastery Raid", P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 4));
        game.Emit(new PriorityGiven(P0));
        CastIt(game, it, way: x => freerunning == (x.Alternative != -1));
        Assert.Equal(exiled, game.State.Player(P0).Exile.Count);
    }

    [Theory]
    [InlineData(3, 1, 2)]
    [InlineData(1, 0, 1)]
    [InlineData(2, 2, 2)]
    public void Spikeshell_Harrier_slows_only_the_faster(int theirs, int ours, int after)
    {
        var game = Start();
        game.Emit(new SpeedChanged(P1, theirs, 0));
        game.Emit(new SpeedChanged(P0, ours, 0));
        var bear = Put(game, Bear, P1);
        Cast(game, "Spikeshell Harrier");
        Assert.Equal((Zone.Hand, after), (In(game, bear), game.State.Player(P1).Speed));
    }

    [Fact]
    public void Unearthed_things_are_exiled_first()
    {
        var game = Start();
        var it = Put(game, "Dregscape Zombie");
        Use(game, Put(game, "Meticulous Excavation"));
        Assert.Equal(Zone.Hand, In(game, it));
        Assert.Contains(game.Log.OfType<ZoneMoved>(), x => x.Object == it && x.To == Zone.Exile);
    }

    [Theory]
    [InlineData("Avian Changeling", "3/3")]
    [InlineData("Test Bear", "2/2")]
    public void A_changeling_is_of_the_chosen_type(string card, string size)
    {
        var game = Start(new Do(says: "Elf"));
        Put(game, Creature("Archer", 1, 1, "Elf"), P1);
        var it = card == "Test Bear" ? Put(game, Bear) : Put(game, card);
        Cast(game, "Adaptive Automaton");
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void A_changeling_is_no_artifact_where_a_card_type_was_chosen()
    {
        var game = Start(new Do(says: "Artifact"));
        var it = Cast(game, "Serra's Emissary", each: 8);
        Hit(game, Put(game, "Avian Changeling", P1), it, 2);
        Assert.Equal(2, Hurt(game, it));
    }

    [Fact]
    public void Protection_from_non_humans_lets_a_changeling_through()
    {
        var game = Start();
        var it = Put(game, Creature("Ox", 0, 8, "Ox"));
        Cast(game, "Spare from Evil");
        Hit(game, Put(game, Bear, P1), it, 2);
        Assert.Equal(0, Hurt(game, it));
        Hit(game, Put(game, "Avian Changeling", P1), it, 2);
        Assert.Equal(2, Hurt(game, it));
    }

    [Theory]
    [InlineData("Raging Ravine")]
    [InlineData("Lavaclaw Reaches")]
    [InlineData("Restless Spire")]
    [InlineData("Den of the Bugbear")]
    [InlineData("Hive of the Eye Tyrant")]
    [InlineData("Wandering Fumarole")]
    [InlineData("Svogthos, the Restless Tomb")]
    [InlineData("Great Hall of the Biblioplex")]
    public void Lands_that_wake_with_an_ability_are_still_lands(string card)
    {
        var game = Start();
        // (Svogthos is as large as the creature cards in the graveyard.)
        Put(game, Bear, Zone.Graveyard);
        var it = Put(game, card);
        game.Emit(new Untapped(it));
        Mana(game, 4);
        game.Take(Abilities(game, it)[^1], P0);
        Settle(game);
        Assert.Equal((true, true), (Now(game, it).IsCreature, Now(game, it).Types.Contains("Land")));
    }

    [Fact]
    public void Flash_of_Insight_does_not_pay_for_itself()
    {
        var game = Start(new Do(number: 1));
        var it = Put(game, "Flash of Insight", P0, Zone.Graveyard);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var most = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it).Select(x => x.MaxX).DefaultIfEmpty(0).Max();
        Assert.Equal(0, most);
        var blue = Put(game, Creature("Drake", 2, 2, "Drake", "{U}"), Zone.Graveyard);
        CastIt(game, it);
        Assert.Equal((Zone.Exile, Zone.Exile, 1), (In(game, it), In(game, blue), Hand(game)));
    }

    [Fact]
    public void Rover_Blades_fall_off_as_they_are_crewed()
    {
        var game = Start(new Do("Test Bear"));
        var it = Put(game, "Rover Blades");
        var bear = Put(game, Bear);
        Put(game, Creature("Driver"));
        game.Emit(new Attached(it, bear));
        Settle(game);
        Assert.True(Has(game, bear, "DoubleStrike"));
        Use(game, it, "crew");
        Assert.Equal((true, false), (Now(game, it).IsCreature, Has(game, bear, "DoubleStrike")));
    }

    [Theory]
    [InlineData("P1", true)]
    [InlineData("Test Bear", false)]
    public void Play_with_Fire_scries_where_a_player_was_hit(string at, bool scries)
    {
        var game = Start(new Do(at));
        Put(game, Bear, P1);
        var before = game.Log.Count;
        Cast(game, "Play with Fire");
        Assert.Equal(scries, game.Log.Skip(before).Any(x => x.GetType().Name.StartsWith("Scr")));
    }

    [Theory]
    [InlineData("Ruham Djinn", "{W}", "3/3")]
    [InlineData("Ruham Djinn", "{G}", "5/5")]
    [InlineData("Sulam Djinn", "{G}", "4/4")]
    [InlineData("Zanam Djinn", "{U}", "3/4")]
    public void The_other_djinns_shrink_too(string card, string cost, string size)
    {
        var game = Start();
        var it = Put(game, card);
        Put(game, Creature("One", cost: cost), P1);
        Put(game, Creature("Two", cost: cost), P1);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData("Pegasus Refuge", "Pegasus")]
    [InlineData("Trading Post", "Goat")]
    [InlineData("Caribou Range", "Caribou")]
    [InlineData("Gargoyle Castle", "Gargoyle")]
    [InlineData("Diamond Kaleidoscope", "Prism")]
    [InlineData("Urza's Factory", "AssemblyWorker")]
    [InlineData("Sacred Mesa", "Pegasus")]
    public void Tokens_have_their_type(string card, string type)
    {
        var game = Start();
        Put(game, Bear, Zone.Hand);
        var land = Put(game, "Plains");
        var it = Put(game, card);
        if (card == "Caribou Range") game.Emit(new Attached(it, land));
        Mana(game, 8);
        var holder = card == "Caribou Range" ? land : it;
        game.Take(Abilities(game, holder).First(x => x.Text.Contains("create", StringComparison.OrdinalIgnoreCase) || card is "Caribou Range"), P0);
        Settle(game);
        Assert.Contains(type, Assert.Single(Tokens(game)).Card.Subtypes);
    }
}
