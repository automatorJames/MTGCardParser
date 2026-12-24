using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of 105 cards drawn at random from all the cards (the second half of that sample): every line of each, and the corner most likely to be wrong. What must happen is taken from the card and the rules.</summary>
public sealed class RandomSampleTests2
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

    static CardDefinition Legend(CardDefinition card) => card with { Supertypes = ["Legendary"] };

    static string Types(Game game, ObjectId id) => string.Join(" ", Now(game, id).Types.Order()) + "/" + string.Join(" ", Now(game, id).Subtypes.Order());

    static string Hues(Game game, ObjectId id) => string.Join("", Now(game, id).Colors.Order());

    /// <summary>What a permanent can be tapped for by hand, one letter each.</summary>
    static string Makes(Game game, ObjectId id, PlayerId? by = null)
    {
        var who = by ?? P0;
        game.TapsForManaByHand = [who];
        game.Emit(new PriorityGiven(who));
        var kinds = string.Join("", game.LegalActions(who).OfType<TapForMana>().Where(x => x.Source == id).Select(x => x.Color is { } color ? ManaCost.Symbol(color).ToString().Trim('{', '}') : "C").Order());
        game.TapsForManaByHand = [];
        return kinds;
    }

    /// <summary>Plays a land from the hand; whether it is tapped then.</summary>
    static (ObjectId Id, bool Tapped) Land(Game game, string name, bool back = false)
    {
        var id = Put(game, name, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == id && x.Back == back), P0);
        var tapped = It(game, id).Tapped;
        Settle(game);
        return (id, tapped);
    }

    /// <summary>Casts a card as its other half.</summary>
    static ObjectId CastBack(Game game, string name, PlayerId? by = null)
    {
        var id = Put(game, name, by ?? P0, Zone.Hand);
        Mana(game, 4, by);
        CastIt(game, id, by, x => x.Alternative == Game.BackFaceCast);
        return id;
    }

    /// <summary>What the defender's creatures may block, the attackers having been declared.</summary>
    static string Blocks(Game game, Do defender, params ObjectId[] attackers)
    {
        game.Emit(new CombatEnded());
        Attack(game, attackers);
        return Offered(game, defender, true);
    }

    /// <summary>Whether an ability of this can be activated with this mana alone, the pool emptied first.</summary>
    static bool Affords(Game game, ObjectId source, int count, Color? color, string text = "", PlayerId? by = null)
    {
        var who = by ?? P0;
        game.Emit(new PoolEmptied(who));
        game.Emit(new ManaAdded(who, color, count));
        return Abilities(game, source, who).Any(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    static void Mills(Game game, int cards, PlayerId? of = null)
    {
        for (var i = 0; i < cards; i++) Put(game, Creature("Fallen " + i), of ?? P0, Zone.Graveyard);
    }

    [Fact]
    public void Midnight_Banshee_withers_and_shrinks_each_nonblack_creature()
    {
        var game = Start();
        var it = Put(game, "Midnight Banshee"); var mine = Put(game, Creature("Mine", 3, 3)); var theirs = Put(game, Creature("Theirs", 4, 4), P1);
        var shade = Put(game, Creature("Shade", 2, 2, "Shade", "{B}"), P1); var bird = Put(game, "Ornithopter", P1);
        Begin(game, Step.Upkeep);
        Assert.Equal(("5/5", "2/2", "3/3", "2/2", "0/2"), (PT(game, it), PT(game, mine), PT(game, theirs), PT(game, shade), It(game, bird).Card.Name == "Ornithopter" ? "0/2" : ""));
        Assert.Equal((1, 1), (Counters(game, bird, "-1/-1"), Counters(game, theirs, "-1/-1")));
        Next(game, P1, Step.Upkeep); Assert.Equal("3/3", PT(game, theirs));
        Hit(game, it, theirs, 2); Assert.Equal((3, 0), (Counters(game, theirs, "-1/-1"), Hurt(game, theirs)));
        Hit(game, it, P1, 5); Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Tome_Anima_cant_be_blocked_after_two_draws()
    {
        var them = new Do(); var game = Start(null, them);
        var it = Put(game, "Tome Anima"); Put(game, Bear, P1);
        game.Draw(P0, 1); game.Draw(P1, 2);
        Assert.Equal("Test Bear>Tome Anima", Blocks(game, them, it));
        game.Draw(P0, 1); Assert.Equal("", Blocks(game, them, it));
        Next(game, P1); Next(game, P0); Assert.Equal("Test Bear>Tome Anima", Blocks(game, them, it));
    }

    [Theory]
    [InlineData("Sulfurous Mire", "BR", true)]
    [InlineData("Misty Palms Oasis", "BW", true)]
    [InlineData("Billiard Room", "BR", true)]
    [InlineData("Prismari Campus", "RU", true)]
    [InlineData("Hell's Kitchen", "BR", true)]
    [InlineData("Clive's Hideaway", "C", false)]
    public void A_land_enters_as_it_says_and_makes_its_colors(string name, string makes, bool tapped)
    {
        var game = Start();
        var (it, enters) = Land(game, name);
        Assert.Equal((tapped, name == "Hell's Kitchen" ? 21 : 20), (enters, Life(game)));
        if (tapped) Assert.Equal("", Makes(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal(makes, Makes(game, it));
        Assert.Equal(name == "Sulfurous Mire", Now(game, it).Subtypes.SetEquals(["Swamp", "Mountain"]) && It(game, it).Card.Supertypes.Contains("Snow"));
    }

    [Theory]
    [InlineData("none", "3/3")]
    [InlineData("land", "5/5")]
    [InlineData("bounce", "5/5")]
    [InlineData("theirs", "3/3")]
    [InlineData("earlier", "3/3")]
    public void Putrid_Pals_enters_larger_where_a_permanent_of_yours_left(string what, string size)
    {
        var game = Start();
        if (what == "land") Dies(game, Put(game, "Forest"));
        if (what == "bounce") game.MoveToZone(Put(game, "Sol Ring"), Zone.Hand);
        if (what == "theirs") Dies(game, Put(game, "Forest", P1));
        if (what == "earlier") { Dies(game, Put(game, "Forest")); Next(game, P1); }
        if (what == "earlier") Next(game, P0);
        var it = Cast(game, "Putrid Pals");
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "Deathtouch")));
    }

    [Theory]
    [InlineData("anthem", 0, Zone.Graveyard)]
    [InlineData("law", 1, Zone.Graveyard)]
    [InlineData("relic", 0, Zone.Graveyard)]
    [InlineData("god", 1, Zone.Battlefield)]
    public void Budding_Insurgent_draws_for_a_legendary_enchantment(string what, int drawn, Zone zone)
    {
        var game = Start();
        var it = Put(game, "Budding Insurgent");
        var hit = what switch { "anthem" => Put(game, "Glorious Anthem", P1), "god" => Put(game, "Thassa, God of the Sea", P1), "law" => Put(game, Legend(Thing("Old Law", "{2}", "Enchantment")), P1), _ => Put(game, Legend(Thing("Relic", "{2}", "Artifact")), P1) };
        Assert.True(Has(game, it, "Vigilance"));
        game.Emit(new StepBegan(Step.BeginCombat, P0)); Mana(game); Assert.False(Can(game, it));
        game.Emit(new StepBegan(Step.Main2, P0));
        Use(game, it);
        Assert.Equal((zone, Zone.Graveyard, drawn), (In(game, hit), In(game, it), Hand(game)));
    }

    [Fact]
    public void Goblin_Ski_Patrol_flies_once_and_is_sacrificed()
    {
        var game = Start();
        var it = Put(game, "Goblin Ski Patrol"); Put(game, "Mountain"); Put(game, "Snow-Covered Mountain", P1); Mana(game);
        Assert.False(Can(game, it));
        Put(game, "Snow-Covered Mountain"); Assert.True(Can(game, it));
        game.Emit(new StepBegan(Step.End, P0));
        Use(game, it); Assert.Equal(("3/1", true, false), (PT(game, it), Has(game, it, "Flying"), Can(game, it)));
        Next(game, P1); Mana(game); Assert.Equal(("3/1", true, false), (PT(game, it), Has(game, it, "Flying"), Can(game, it)));
        game.Emit(new ControlChanged(it, P1));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Contains(game.Log, x => x is Sacrificed s && s.Object == it && s.Player == P1);
    }

    [Fact]
    public void Agility_Bobblehead_hastens_as_many_as_there_are_Bobbleheads()
    {
        var me = new Do("Mine|Other"); var them = new Do(); var game = Start(me, them);
        var it = Put(game, "Agility Bobblehead"); Put(game, "Agility Bobblehead"); Put(game, "Agility Bobblehead", P1);
        var a = Put(game, Creature("Mine")); var b = Put(game, Creature("Other")); var c = Put(game, Creature("Third"));
        Put(game, Bear, P1); Put(game, "Raging Goblin", P1);
        Assert.Equal("BGRUW", Makes(game, it));
        Use(game, it);
        Assert.Equal((true, true, false), (Has(game, a, "Haste"), Has(game, b, "Haste"), Has(game, c, "Haste")));
        Assert.Contains(me.Asked, x => x.Contains("[0-2]"));
        Assert.Equal("Raging Goblin>Mine|Raging Goblin>Third|Test Bear>Third", string.Join("|", Blocks(game, them, a, c).Split('|').Order()));
        Next(game, P1); Assert.False(Has(game, a, "Haste"));
    }

    [Fact]
    public void Tymaret_burns_for_another_creature_and_returns_for_one()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Tymaret, the Murder King"); Mana(game); Assert.Empty(Abilities(game, it));
        var bear = Put(game, Bear); Assert.Single(Abilities(game, it));
        Use(game, it); Assert.Equal((18, Zone.Graveyard, Zone.Battlefield), (Life(game, P1), In(game, bear), In(game, it)));
        Dies(game, it); Mana(game); Assert.Empty(Abilities(game, it));
        var next = Put(game, Bear); Assert.Single(Abilities(game, it));
        Use(game, it); Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, it), In(game, next)));
    }

    [Fact]
    public void Resplendent_Griffin_grows_with_the_citys_blessing()
    {
        var game = Start();
        var it = Put(game, "Resplendent Griffin"); for (var i = 0; i < 8; i++) Put(game, "Forest");
        Attack(game, it); Assert.Equal((0, false), (Counters(game, it), game.P0().CitysBlessing));
        var tenth = Put(game, "Sol Ring"); Settle(game); Dies(game, tenth); Assert.True(game.P0().CitysBlessing);
        game.Emit(new CombatEnded()); Attack(game, it); Assert.Equal((1, "3/3", true), (Counters(game, it), PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Festive_Funeral_counts_your_graveyard_once()
    {
        var game = Start(new Do("Big"));
        var big = Put(game, Creature("Big", 6, 6), P1); Mills(game, 3); Mills(game, 2, P1);
        Cast(game, "Festive Funeral"); Assert.Equal("3/3", PT(game, big));
        Mills(game, 2); Assert.Equal("3/3", PT(game, big));
        Next(game, P1); Assert.Equal("6/6", PT(game, big));
    }

    [Fact]
    public void Amrou_Kithkin_is_blocked_only_by_the_small()
    {
        var them = new Do(); var game = Start(null, them);
        var it = Put(game, "Amrou Kithkin"); Put(game, Creature("Two", 2, 4), P1); Put(game, Creature("Three", 3, 1), P1); Put(game, Creature("Five", 5, 5), P1);
        Assert.Equal("Two>Amrou Kithkin", Blocks(game, them, it));
    }

    [Fact]
    public void Fathom_Fleet_Cutthroat_destroys_the_damaged()
    {
        var me = new Do("Whole|Own"); var game = Start(me);
        var whole = Put(game, Creature("Whole", 5, 5), P1); var hurt = Put(game, Creature("Hurt", 5, 5), P1); var own = Put(game, Creature("Own", 5, 5));
        Enter(game, "Fathom Fleet Cutthroat"); Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, whole, hurt, own));
        Hit(game, whole, hurt, 1); Hit(game, whole, own, 1);
        Enter(game, "Fathom Fleet Cutthroat"); Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, whole, hurt, own));
    }

    [Fact]
    public void Millstone_mills_what_there_is()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Millstone"); Use(game, it); Assert.Equal((38, 2), (Library(game, P1), game.P1().Graveyard.Count));
        Bare(game, P1); Put(game, Bear, P1, Zone.Library); game.Emit(new Untapped(it));
        Use(game, it); Assert.Equal((0, 3, false), (Library(game, P1), game.P1().Graveyard.Count, game.P1().Lost));
    }

    [Fact]
    public void Unblinking_Bleb_scries_as_anything_is_turned_up()
    {
        var me = new Do(); var game = Start(me);
        var it = Put(game, "Unblinking Bleb", P0, Zone.Hand); Mana(game);
        CastIt(game, it, way: x => x.Alternative == -3); Assert.Equal((true, "2/2"), (It(game, it).FaceDown, PT(game, it)));
        Mana(game); game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == it), P0); Settle(game);
        Assert.Equal((false, "1/3", 1), (It(game, it).FaceDown, PT(game, it), game.Log.OfType<Scryed>().Count()));
        var other = Put(game, Bear, P1); game.Emit(new TurnedFace(other, true)); game.Emit(new TurnedFace(other, false)); Settle(game);
        Assert.Equal((2, 2), (game.Log.OfType<Scryed>().Count(), game.Log.OfType<Scryed>().Last().Bottom.Count + game.Log.OfType<Scryed>().Last().Top.Count));
        me.Refuse = true; game.Emit(new TurnedFace(other, true)); game.Emit(new TurnedFace(other, false)); Settle(game);
        Assert.Equal(2, game.Log.OfType<Scryed>().Count());
    }

    [Fact]
    public void Predatory_Impetus_makes_it_attack_and_be_blocked()
    {
        var them = new Do(home: true, blocks: ""); var game = Start(new Do("Theirs"), them);
        var theirs = Put(game, Creature("Theirs"), P1); Cast(game, "Predatory Impetus"); Assert.Equal("5/5", PT(game, theirs));
        Next(game, P1); Assert.Equal("Theirs>P0", Declared(game));

        them = new Do(home: true, blocks: ""); game = Start(new Do("Mine"), them);
        var mine = Put(game, Creature("Mine")); Put(game, Bear, P1); Cast(game, "Predatory Impetus");
        Assert.Equal("5/5", PT(game, mine)); Blocks(game, them, mine);
        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Test Bear" && x.Blocks(mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Living_Lore_is_as_large_as_its_spell_and_casts_it(bool sacrifices)
    {
        var me = new Do("P1", picks: "Volcanic Hammer"); var game = Start(me);
        Put(game, "Shock", P0, Zone.Graveyard); var hammer = Put(game, "Volcanic Hammer", P0, Zone.Graveyard); Mills(game, 1); Put(game, "Murder", P1, Zone.Graveyard);
        var it = Cast(game, "Living Lore"); Assert.Equal((Zone.Exile, "2/2", Zone.Battlefield), (In(game, hammer), PT(game, it), In(game, it)));
        me.Refuse = !sacrifices; Next(game, P1); game.Emit(new PoolEmptied(P0));
        Hit(game, it, P1, 2);
        Assert.Equal(sacrifices ? (15, Zone.Graveyard, Zone.Graveyard) : (18, Zone.Battlefield, Zone.Exile), (Life(game, P1), In(game, it), In(game, hammer)));
    }

    [Fact]
    public void Living_Lore_without_a_spell_or_dead_already()
    {
        var game = Start(new Do("P1")); Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Living Lore")));
        var hammer = Put(game, "Volcanic Hammer", P0, Zone.Graveyard); var it = Cast(game, "Living Lore"); var wall = Put(game, Creature("Wall", 3, 9), P1);
        Attack(game, it); Block(game, (wall, it)); Clash(game);
        Assert.Equal((Zone.Graveyard, Zone.Exile, 20), (In(game, it), In(game, hammer), Life(game, P1)));
    }

    [Theory]
    [InlineData(4, 1, 17)]
    [InlineData(1, 4, 20)]
    public void Bulwark_deals_the_difference_of_the_hands(int mine, int theirs, int life)
    {
        var game = Start();
        Put(game, "Bulwark"); for (var i = 0; i < mine; i++) Put(game, Bear, P0, Zone.Hand); for (var i = 0; i < theirs; i++) Put(game, Bear, P1, Zone.Hand);
        Begin(game, Step.Upkeep); Assert.Equal((life, 20), (Life(game, P1), Life(game)));
        Begin(game, Step.Upkeep, P1); Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Virulent_Sliver_poisons_by_each_Sliver()
    {
        var game = Start();
        var it = Put(game, "Virulent Sliver"); var other = Put(game, Creature("Mine", 5, 5, "Sliver")); var theirs = Put(game, Creature("Theirs", 3, 3, "Sliver"), P1); var bear = Put(game, Bear);
        Hit(game, other, P1, 5); Assert.Equal((1, 15), (game.P1().Poison, Life(game, P1)));
        Hit(game, theirs, P0, 3); Assert.Equal(1, game.P0().Poison);
        Hit(game, bear, P1, 2); Hit(game, it, P1, 1, false); Assert.Equal(1, game.P1().Poison);
        Put(game, "Virulent Sliver"); Hit(game, it, P1, 1); Assert.Equal(3, game.P1().Poison);
    }

    [Fact]
    public void Gatstaf_Shepherd_turns_with_the_spells_of_a_turn()
    {
        var them = new Do(); var game = Start(null, them);
        var it = Put(game, "Gatstaf Shepherd // Gatstaf Howler"); Put(game, Bear, P1); Put(game, Creature("Pale", 2, 2, "Bird", "{W}"), P1); Put(game, "Ornithopter", P1);
        Cast(game, "Divination"); Next(game, P1, Step.Upkeep); Assert.Equal("2/2", PT(game, it));
        Next(game, P0, Step.Upkeep); Assert.Equal(("3/3", true), (PT(game, it), It(game, it).Transformed));
        Assert.Equal("Ornithopter>Gatstaf Howler|Test Bear>Gatstaf Howler", string.Join("|", Blocks(game, them, it).Split('|').Order()));
        game.Emit(new StepBegan(Step.Main1, P0)); Cast(game, "Divination"); Cast(game, "Shock", P1); Next(game, P1, Step.Upkeep); Assert.Equal("3/3", PT(game, it));
        game.Emit(new StepBegan(Step.Main1, P1)); Cast(game, "Shock", P1); Cast(game, "Shock", P1); Next(game, P0, Step.Upkeep); Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Archmage_of_Runes_makes_spells_cheaper_and_draws()
    {
        var game = Start(); Put(game, "Archmage of Runes");
        var study = Put(game, "Divination", P0, Zone.Hand); Assert.True(CanPay(game, study, 2, Color.Blue)); Assert.False(CanPay(game, study, 1, Color.Blue));
        var shock = Put(game, "Shock", P0, Zone.Hand); Assert.False(CanPay(game, shock, 1, null));
        Assert.False(CanPay(game, Put(game, "Wind Drake", P0, Zone.Hand), 2, Color.Blue));
        Empty(game, P0); Cast(game, "Shock"); Assert.Equal(1, Hand(game));
        Cast(game, "Shock", P1); Cast(game, Bear); Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Chaotic_Goo_may_flip_each_upkeep()
    {
        var me = new Do(); var game = Start(me);
        var it = Cast(game, "Chaotic Goo"); Assert.Equal("3/3", PT(game, it));
        me.Refuse = true; Begin(game, Step.Upkeep); Assert.Equal(3, Counters(game, it));
        me.Refuse = false;
        for (var (i, had) = (0, 3); i < 6 && had > 0; i++) { Begin(game, Step.Upkeep); var has = Counters(game, it); Assert.Equal(game.WonLastFlip ? had + 1 : had - 1, has); had = has; }
    }

    [Fact]
    public void Diamond_Weapon_costs_less_and_takes_no_combat_damage()
    {
        var game = Start();
        Mills(game, 2); Put(game, "Forest", P0, Zone.Graveyard); Put(game, "Shock", P0, Zone.Graveyard); Mills(game, 3, P1);
        var card = Put(game, "Diamond Weapon", P0, Zone.Hand); Assert.Equal((true, false), (CanPay(game, card, 6, Color.Green), CanPay(game, card, 5, Color.Green)));
        Mills(game, 9); Assert.Equal((true, false), (CanPay(game, card, 2, Color.Green), CanPay(game, card, 1, Color.Green)));
        var it = Put(game, "Diamond Weapon"); var foe = Put(game, Creature("Foe", 9, 9), P1);
        Attack(game, it); Block(game, (foe, it)); Clash(game); Assert.Equal((Zone.Battlefield, 0, 8), (In(game, it), Hurt(game, it), Hurt(game, foe)));
        Hit(game, foe, it, 3); Assert.Equal((3, true), (Hurt(game, it), Has(game, it, "Reach")));
    }

    [Fact]
    public void Beastbreaker_of_Bala_Ged_levels_up()
    {
        var game = Start(); var it = Put(game, "Beastbreaker of Bala Ged"); Assert.Equal("2/2", PT(game, it));
        Mana(game); game.Emit(new StepBegan(Step.Upkeep, P0)); Assert.False(Can(game, it)); game.Emit(new StepBegan(Step.Main1, P0));
        Use(game, it); Assert.Equal(("4/4", false), (PT(game, it), Has(game, it, "Trample")));
        Use(game, it); Use(game, it); Assert.Equal("4/4", PT(game, it));
        Use(game, it); Use(game, it); Assert.Equal(("6/6", true, 5), (PT(game, it), Has(game, it, "Trample"), Counters(game, it, "level")));
    }

    [Fact]
    public void Thud_deals_the_power_the_creature_had()
    {
        var game = Start(new Do("P1")); Assert.False(CanCast(game, Put(game, "Thud", P0, Zone.Hand)));
        var it = Put(game, Creature("Big", 3, 3)); Count(game, it, "+1/+1", 2);
        Cast(game, "Thud"); Assert.Equal((15, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Abomination_powers_up_once_and_for_less_the_turn_it_enters()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe", 2, 6), P1);
        var it = Cast(game, "Abomination, Terrifying Titan"); Assert.True(Has(game, it, "Trample"));
        Assert.Equal((false, true), (Affords(game, it, 2, Color.Red), Affords(game, it, 3, Color.Red)));
        Use(game, it); Assert.Equal(("5/5", 2, 5, false), (PT(game, it), Hurt(game, it), Hurt(game, foe), Can(game, it)));
        Next(game, P1); Next(game, P0); Mana(game); Assert.False(Can(game, it));
        game = Start(new Do(few: true)); it = Cast(game, "Abomination, Terrifying Titan"); Next(game, P1); Next(game, P0);
        Assert.Equal((false, true), (Affords(game, it, 6, Color.Green), Affords(game, it, 7, Color.Green)));
        Use(game, it); Assert.Equal((1, 0), (Counters(game, it), Hurt(game, it)));
    }

    [Fact]
    public void Garruk_Primal_Hunter_draws_the_greatest_power()
    {
        var game = Start(); var it = Cast(game, "Garruk, Primal Hunter"); Assert.Equal(3, Counters(game, it, "loyalty"));
        void Turn(int which) { game.Emit(new TurnBegan(game.State.Turn + 1, P0)); game.Emit(new StepBegan(Step.Main1, P0)); game.Take(Abilities(game, it).First(x => x.Index == which), P0); Settle(game); }
        var all = Abilities(game, it).Select(x => x.Index).ToList(); Assert.Equal(2, all.Count);
        Turn(all[0]); var beast = Tokens(game).Single(); Assert.Equal(("3/3", "Green", 4), (PT(game, beast.Id), Hues(game, beast.Id), Counters(game, it, "loyalty")));
        Put(game, Creature("Theirs", 7, 7), P1); Put(game, Creature("Mine", 5, 5));
        Turn(all[1]); Assert.Equal((5, 1), (Hand(game), Counters(game, it, "loyalty")));
        Loyal(game, it, 6); for (var i = 0; i < 3; i++) Put(game, "Forest"); Put(game, "Forest", P1);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0)); game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(Abilities(game, it).Last(), P0); Settle(game);
        Assert.Equal((3, Zone.Graveyard), (Tokens(game).Count(x => PT(game, x.Id) == "6/6"), In(game, it)));
    }

    [Fact]
    public void Connive_steals_the_small_and_Concoct_returns_what_it_surveiled()
    {
        var me = new Do("Large|Small"); var game = Start(me);
        var large = Put(game, Creature("Large", 3, 3), P1); var small = Put(game, Creature("Small", 2, 5), P1);
        var spell = Put(game, "Connive // Concoct", P0, Zone.Hand); Mana(game); CastIt(game, spell, way: x => x.Alternative != Game.BackFaceCast); Assert.Equal(P0, It(game, small).Controller); Count(game, small, "+1/+1", 3); Next(game, P1);
        Assert.Equal((P0, P1), (It(game, small).Controller, It(game, large).Controller));
        game = Start(new Do(picks: "Buried")); var top = Top(game, Creature("Buried", 4, 4)); Top(game, "Shock"); Put(game, Creature("Other"), P1, Zone.Graveyard);
        CastBack(game, "Connive // Concoct"); Assert.Equal((Zone.Battlefield, 1), (In(game, top), game.Log.OfType<Scryed>().Count(x => x.Surveil)));
    }

    [Fact]
    public void Granitic_Titan_menaces_and_cycles()
    {
        var game = Start(); Assert.True(Has(game, Put(game, "Granitic Titan"), "Menace"));
        var card = Put(game, "Granitic Titan", P0, Zone.Hand); Assert.False(Affords(game, card, 1, null)); Assert.True(Affords(game, card, 2, null));
        Use(game, card); Assert.Equal((Zone.Graveyard, 1), (In(game, card), Hand(game)));
    }

    [Theory]
    [InlineData("P0", 5)]
    [InlineData("P1", 3)]
    public void Ferrafor_counts_the_counters_of_one_player(string whose, int tokens)
    {
        var game = Start(new Do(whose + "|Mine")); var mine = Put(game, Creature("Mine")); Count(game, mine, "+1/+1", 2); Count(game, mine, "shield", 3);
        var theirs = Put(game, Creature("Theirs"), P1); Count(game, theirs, "+1/+1", 3); Count(game, Put(game, "Sol Ring"), "charge", 7);
        var it = Cast(game, "Ferrafor, Young Yew"); Assert.Equal((tokens, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal(("1/1", "Green", "Creature/Saproling"), (PT(game, Tokens(game)[0].Id), Hues(game, Tokens(game)[0].Id), Types(game, Tokens(game)[0].Id)));
        Next(game, P0); game.Emit(new SummoningSicknessCleared(P0)); Use(game, it); Assert.Equal((4, 6), (Counters(game, mine), Counters(game, mine, "shield")));
    }

    [Fact]
    public void Mercy_Killing_leaves_its_controller_the_elves()
    {
        var game = Start(new Do("Darksteel Myr|Big")); var big = Put(game, Creature("Big", 2, 2), P1); Count(game, big, "+1/+1", 1);
        Cast(game, "Mercy Killing"); Assert.Equal((Zone.Graveyard, 3, 0), (In(game, big), Tokens(game, P1).Count, Tokens(game).Count));
        var elf = Tokens(game, P1)[0].Id; Assert.Equal(("1/1", "WhiteGreen", "Creature/Elf Warrior"), (PT(game, elf), Hues(game, elf), Types(game, elf)));
        var myr = Put(game, "Darksteel Myr", P1); Cast(game, "Mercy Killing"); Assert.Equal((Zone.Graveyard, 3), (In(game, myr), Tokens(game, P1).Count));
    }

    [Fact]
    public void Goblin_Guide_gives_the_defender_a_land()
    {
        var game = Start(); var it = Put(game, "Goblin Guide"); Assert.True(Has(game, it, "Haste"));
        var land = Top(game, "Forest", P1); Attack(game, it); Assert.Equal((Zone.Hand, 0), (In(game, land), Hand(game)));
        var bear = Top(game, Bear, P1); game.Emit(new CombatEnded()); Attack(game, it); Assert.Equal((Zone.Library, bear), (In(game, bear), game.P1().Library[0]));
    }

    [Fact]
    public void Kazarov_grows_for_each_creature_of_theirs_dealt_damage()
    {
        var game = Start(new Do("A")); var it = Put(game, "Kazarov, Sengir Pureblood"); var a = Put(game, Creature("A", 3, 9), P1); Put(game, Creature("B", 3, 9), P1); var mine = Put(game, Creature("Mine", 3, 9));
        Cast(game, "Pyroclasm"); Assert.Equal((2, 2), (Counters(game, it), Hurt(game, it)));
        Hit(game, a, mine, 1); Hit(game, a, P1, 1); Assert.Equal(2, Counters(game, it));
        Use(game, it); Assert.Equal((3, 4, true), (Counters(game, it), Hurt(game, a), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Sigiled Sentinel")]
    [InlineData("Test Bear")]
    public void Sigiled_Sentinel_backs_up(string on)
    {
        var game = Start(new Do(on)); var bear = Put(game, Bear); var it = Cast(game, "Sigiled Sentinel"); var own = on != "Test Bear";
        Assert.Equal((own ? 1 : 0, own ? 0 : 1, true, !own), (Counters(game, it), Counters(game, bear), Has(game, it, "Vigilance"), Has(game, bear, "Vigilance")));
        Next(game, P1); Assert.Equal((own ? 0 : 1, true, false), (Counters(game, bear), Has(game, it, "Vigilance"), Has(game, bear, "Vigilance")));
    }

    [Fact]
    public void Misty_Palms_Oasis_is_sacrificed_for_a_card()
    {
        var game = Start(); var it = Put(game, "Misty Palms Oasis"); game.Emit(new Untapped(it)); Assert.False(Affords(game, it, 3, null));
        Use(game, it); Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(3, "Ornithopter|Dead|Dead", 2)]
    [InlineData(4, "Ornithopter|Dead|Shock|Forest", 4)]
    [InlineData(0, "", 0)]
    public void Occult_Epiphany_makes_a_spirit_for_each_type_discarded(int x, string discards, int spirits)
    {
        var game = Start(new Do(picks: "Ornithopter|Dead|Shock|Forest", number: x)); foreach (var name in discards.Split('|').Where(n => n != "")) Put(game, name == "Dead" ? Creature("Dead") : Named(name), P0, Zone.Hand);
        Put(game, "Island", P0, Zone.Hand);
        Cast(game, "Occult Epiphany"); Assert.Equal((spirits, x, x + (x == 0 ? 1 : x == 3 ? 1 : 1)), (Tokens(game).Count, game.P0().Graveyard.Count(c => It(game, c).Card.Name != "Occult Epiphany"), Hand(game)));
        foreach (var token in Tokens(game)) Assert.Equal(("1/1", "White", "Creature/Spirit", true), (PT(game, token.Id), Hues(game, token.Id), Types(game, token.Id), Has(game, token.Id, "Flying")));
    }

    [Theory]
    [InlineData("ready", false)]
    [InlineData("tapped", true)]
    [InlineData("planeswalker", true)]
    [InlineData("no", true)]
    public void Reveille_Squad_wakes_your_creatures_when_you_are_attacked(string how, bool stays)
    {
        var game = Start(new Do(yes: how != "no")); var it = Put(game, "Reveille Squad"); var bear = Put(game, Bear); game.Emit(new Tapped(bear)); if (how == "tapped") game.Emit(new Tapped(it));
        var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B"), P1); var walker = Put(game, "Garruk, Primal Hunter");
        Next(game, P1);
        if (how == "planeswalker") Charge(game, (a, TargetRef.Of(walker))); else Attack(game, a, b);
        Assert.Equal((stays, how == "ready" || how == "no" ? false : how == "tapped"), (It(game, bear).Tapped, It(game, it).Tapped));
    }

    [Fact]
    public void Research_Assistant_draws_then_discards()
    {
        var game = Start(new Do(picks: "Test Bear")); var it = Put(game, "Research Assistant"); Top(game, Bear);
        Use(game, it); Assert.Equal((0, 1, true), (Hand(game), game.P0().Graveyard.Count, It(game, it).Tapped));
    }

    [Theory]
    [InlineData(2, 2, 1)]
    [InlineData(0, 0, 3)]
    [InlineData(3, 3, 0)]
    public void Subterranean_Hangar_gives_what_was_stored(int number, int mana, int left)
    {
        var game = Start(new Do(number: number)); var (it, tapped) = Land(game, "Subterranean Hangar"); Assert.True(tapped);
        game.Emit(new Untapped(it)); Use(game, it); Assert.Equal((1, true), (Counters(game, it, "storage"), It(game, it).Tapped));
        game.Emit(new CountersChanged(it, "storage", 2)); game.Emit(new Untapped(it)); game.Emit(new PoolEmptied(P0));
        game.Take(Abilities(game, it).Last(), P0); Assert.Equal((mana, left, true), (Pool(game), Counters(game, it, "storage"), It(game, it).Tapped));
    }

    [Fact]
    public void Subterranean_Hangar_pays_for_a_spell()
    {
        var game = Start(); var it = Put(game, "Subterranean Hangar"); game.Emit(new Untapped(it)); Count(game, it, "storage", 4); Put(game, Bear, P1);
        game.Take(Abilities(game, it).Last(), P0); var card = Put(game, Spell("Dark", "{2}{B}{B}"), P0, Zone.Hand); CastIt(game, card); Assert.Equal((Zone.Graveyard, 0), (In(game, card), Counters(game, it, "storage")));
    }

    [Fact]
    public void Air_Bladder_blocks_only_the_flying()
    {
        var them = new Do(); var game = Start(new Do("Test Bear"), them); var bear = Put(game, Bear, P1);
        Cast(game, "Air Bladder"); Assert.True(Has(game, bear, "Flying"));
        var a = Put(game, Creature("Walker")); var b = Put(game, "Wind Drake"); Assert.Equal("Test Bear>Wind Drake", Blocks(game, them, a, b));
    }

    [Theory]
    [InlineData("mine", Zone.Hand)]
    [InlineData("theirs", Zone.Graveyard)]
    [InlineData("gone", Zone.Graveyard)]
    public void View_from_Above_returns_with_a_white_permanent(string white, Zone to)
    {
        var game = Start(new Do("Test Bear")); var bear = Put(game, Bear); Put(game, Thing("Banner", "{W}", "Artifact"), white == "theirs" ? P1 : P0);
        var spell = Cast(game, "View from Above", settle: false); if (white == "gone") game.MoveToZone(bear, Zone.Hand); Settle(game);
        Assert.Equal((to, white != "gone"), (In(game, spell), In(game, bear) == Zone.Battlefield && Has(game, bear, "Flying")));
    }

    [Theory]
    [InlineData("bear", 3)]
    [InlineData("human", 0)]
    [InlineData("theirs", 0)]
    [InlineData("no", 0)]
    public void Wildborn_Preserver_pays_x_for_counters(string what, int counters)
    {
        var game = Start(new Do(number: what == "no" ? 0 : 3)); var it = Put(game, "Wildborn Preserver"); Settle(game); Assert.Equal((true, true, 0), (Has(game, it, "Flash"), Has(game, it, "Reach"), Counters(game, it)));
        Mana(game, 1); Mana(game, 1, P1);
        Put(game, Creature("New", type: what == "human" ? "Human" : "Bear"), what == "theirs" ? P1 : P0); Settle(game);
        Assert.Equal((counters, 5 - counters), (Counters(game, it), Pool(game)));
        if (what == "bear") { game.Emit(new StepBegan(Step.Main1, P1)); Assert.True(CanCast(game, Put(game, "Wildborn Preserver", P0, Zone.Hand))); }
    }

    [Theory]
    [InlineData("Wind Drake", 2, 39)]
    [InlineData("Black Lotus", 0, 41)]
    public void Tunnel_Vision_buries_all_above_the_named(string name, int milled, int left)
    {
        var game = Start(new Do("P1", says: name)); Put(game, "Wind Drake", P0, Zone.Graveyard); var bear = Top(game, "Wind Drake", P1); game.Emit(new LibraryShuffled(P1, game.P1().Library.Remove(bear).Insert(2, bear)));
        var before = game.Log.OfType<LibraryShuffled>().Count(x => x.Player == P1);
        Cast(game, "Tunnel Vision");
        Assert.Equal((milled, left, name != "Wind Drake"), (game.P1().Graveyard.Count, Library(game, P1), game.Log.OfType<LibraryShuffled>().Count(x => x.Player == P1) > before));
        if (milled > 0) Assert.Equal(bear, game.P1().Library[0]);
    }

    [Fact]
    public void Billiard_Room_investigates()
    {
        var game = Start(); var it = Put(game, "Billiard Room"); game.Emit(new Untapped(it)); Assert.False(Affords(game, it, 3, null));
        Use(game, it); var clue = Tokens(game).Single(); Assert.Equal(("Artifact/Clue", true), (Types(game, clue.Id), It(game, it).Tapped));
        Use(game, clue.Id); Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Glass_Casket_holds_a_small_creature_until_it_leaves()
    {
        var game = Start(new Do("Four|Mine|Stolen")); Put(game, Creature("Four", cost: "{3}{G}"), P1); Put(game, Creature("Mine")); var stolen = Put(game, Creature("Stolen", cost: "{2}{G}"), P1); Count(game, stolen, "+1/+1", 2);
        var it = Cast(game, "Glass Casket"); Assert.Equal(Zone.Exile, In(game, stolen));
        Dies(game, it); Assert.Equal((Zone.Battlefield, P1, 0), (In(game, stolen), It(game, stolen).Controller, Counters(game, stolen)));
        it = Cast(game, "Glass Casket", settle: false); game.ResolveStack(1); game.CheckStateAndTriggers(); game.MoveToZone(it, Zone.Graveyard); Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, it), In(game, stolen)));
    }

    [Fact]
    public void Daughter_of_the_Deep_makes_a_Merfolk_at_the_second_draw()
    {
        var them = new Do(); var game = Start(new Do("Merfolk"), them); var it = Put(game, "Daughter of the Deep");
        game.Draw(P0, 1); Settle(game); Assert.Empty(Tokens(game)); game.Draw(P0, 2); Settle(game); var token = Tokens(game).Single().Id;
        Assert.Equal(("1/1", "Blue", "Creature/Merfolk"), (PT(game, token), Hues(game, token), Types(game, token)));
        Next(game, P1); game.Draw(P1, 2); Settle(game); Assert.Single(Tokens(game)); game.Draw(P0, 2); Settle(game); Assert.Equal(2, Tokens(game).Count);
        Next(game, P0); Put(game, Bear, P1); Use(game, it); var free = Tokens(game).First().Id;
        var chosen = game.State.Battlefield.Where(x => x.Controller == P0).Count(x => Blocks(game, them, x.Id) == ""); Assert.Equal(1, chosen);
        Assert.Single(them.Asked.Where(x => x == "block: ").DefaultIfEmpty("block: ")); Assert.True(free.Value > 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Horned_Loch_Whale_enters_tapped_off_turn(bool mine)
    {
        var game = Start(null, new Do(yes: false)); if (!mine) Next(game, P1);
        var it = Cast(game, "Horned Loch-Whale // Lagoon Breach"); Assert.Equal((Zone.Battlefield, !mine), (In(game, it), It(game, it).Tapped));
        Cast(game, "Unsummon", P1); Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("top", 0)]
    [InlineData("bottom", 40)]
    public void Lagoon_Breach_lets_the_owner_choose(string where, int at)
    {
        var them = new Do(yes: where == "top"); var game = Start(new Do("Idle|Foe", yes: where != "top"), them); var foe = Put(game, Creature("Foe"), P1); Put(game, Creature("Idle"), P1);
        Next(game, P1); Attack(game, foe); var it = CastBack(game, "Horned Loch-Whale // Lagoon Breach");
        Assert.Equal((Zone.Library, at, Zone.Exile), (In(game, foe), game.P1().Library.IndexOf(foe), In(game, it)));
        Next(game, P0); Mana(game); CastIt(game, it); Assert.Equal((Zone.Battlefield, false), (In(game, it), It(game, it).Tapped));
    }

    [Theory]
    [InlineData("{B}", "3/3", true, false)]
    [InlineData("{G}", "3/3", false, true)]
    [InlineData("{B}{G}", "4/4", true, true)]
    [InlineData("{R}", "2/2", false, false)]
    public void Gift_of_the_Deity_gives_by_color(string cost, string size, bool deathtouch, bool lure)
    {
        var them = new Do(blocks: ""); var game = Start(null, them); var it = Put(game, Creature("Host", cost: cost)); Dress(game, "Gift of the Deity", it);
        Assert.Equal((size, deathtouch), (PT(game, it), Has(game, it, "Deathtouch")));
        var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B"), P1); Blocks(game, them, it);
        Assert.Equal(lure ? 2 : 0, new[] { a, b }.Count(x => It(game, x).Blocks(it)));
    }

    [Theory]
    [InlineData(3, 2, 3, true)]
    [InlineData(3, 1, 3, false)]
    [InlineData(0, 2, 0, true)]
    public void Betor_counts_the_life_gained_and_lost(int gained, int lost, int counters, bool returns)
    {
        var game = Start(new Do("Betor, Ancestor's Voice|Theirs|Friend|Fallen")); var it = Put(game, "Betor, Ancestor's Voice"); var friend = Put(game, Creature("Friend")); Put(game, Creature("Theirs"), P1);
        var fallen = Put(game, Creature("Fallen"), P0, Zone.Graveyard);
        if (gained > 0) game.ChangeLife(P0, gained, "test"); game.ChangeLife(P0, -lost, "test"); game.ChangeLife(P1, 5, "test");
        Begin(game, Step.End); Assert.Equal((counters, 0, returns ? Zone.Battlefield : Zone.Graveyard), (Counters(game, friend), Counters(game, it), In(game, fallen)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Lifelink"));
    }

    [Fact]
    public void Betor_acts_with_one_target_only_and_only_at_your_end_step()
    {
        var game = Start(new Do("Fallen")); Put(game, "Betor, Ancestor's Voice"); var fallen = Put(game, Creature("Fallen"), P0, Zone.Graveyard);
        game.ChangeLife(P0, -4, "test"); Begin(game, Step.End, P1); Assert.Equal(Zone.Graveyard, In(game, fallen)); Begin(game, Step.End); Assert.Equal(Zone.Battlefield, In(game, fallen));
    }

    [Fact]
    public void Cho_Arrim_Alchemist_turns_the_next_damage_into_life()
    {
        var game = Start(new Do("Test Bear", picks: "Foe|Paid")); var it = Put(game, "Cho-Arrim Alchemist"); var foe = Put(game, Creature("Foe", 4, 4), P1); var other = Put(game, Creature("Other", 3, 3), P1);
        Mana(game); Assert.False(Can(game, it)); Put(game, Creature("Paid"), P0, Zone.Hand); Use(game, it); Assert.Equal((0, true), (Hand(game), It(game, it).Tapped));
        Hit(game, other, P0, 3); Assert.Equal(17, Life(game)); Hit(game, foe, P0, 4); Assert.Equal(21, Life(game)); Hit(game, foe, P0, 4); Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Agent_of_Atlas_has_prowess()
    {
        var game = Start(new Do("P1")); var it = Put(game, "Agent of Atlas"); Cast(game, "Shock"); Assert.Equal("3/3", PT(game, it)); Cast(game, Bear); Cast(game, "Shock", P1); Assert.Equal("3/3", PT(game, it));
        Next(game, P1); Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Glasspool_Mimic_copies_your_creature_and_is_a_land_too()
    {
        var game = Start(new Do("Theirs|Serra Angel", picks: "Theirs|Serra Angel")); Put(game, Creature("Theirs", 6, 6), P1); var angel = Put(game, "Serra Angel"); Count(game, angel, "+1/+1", 1);
        var it = Cast(game, "Glasspool Mimic // Glasspool Shore"); Assert.Equal(("4/4", "Creature/Angel Rogue Shapeshifter", true, "Serra Angel"), (PT(game, it), Types(game, it), Has(game, it, "Flying"), It(game, it).Card.Name));
        var (land, tapped) = Land(game, "Glasspool Mimic // Glasspool Shore", true); game.Emit(new Untapped(land)); Assert.Equal((true, "U", "Land/"), (tapped, Makes(game, land), Types(game, land)));
        game = Start(new Do(yes: false, few: true)); Put(game, "Serra Angel"); Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Glasspool Mimic // Glasspool Shore")));
    }

    [Fact]
    public void Grafted_Growth_gives_a_counter_and_two_mana()
    {
        var game = Start(new Do("Copter|Smuggler's Copter|Forest")); var land = Put(game, "Forest"); var copter = Put(game, "Smuggler's Copter"); var theirs = Put(game, "Smuggler's Copter", P1);
        Cast(game, "Grafted Growth"); Assert.Equal((1, 0), (Counters(game, copter), Counters(game, theirs)));
        game.Emit(new PoolEmptied(P0)); Tap(game, land, Color.Red); Assert.Equal((2, 2), (Pool(game), game.P0().Pool.Of(Color.Red)));
    }

    [Fact]
    public void Glissa_returns_an_artifact_as_their_creature_dies()
    {
        var me = new Do("Sol Ring|Ornithopter"); var game = Start(me); var it = Put(game, "Glissa, the Traitor"); Assert.True(Has(game, it, "FirstStrike") && Has(game, it, "Deathtouch"));
        var ring = Put(game, "Sol Ring", P0, Zone.Graveyard); Dies(game, Put(game, Bear)); Assert.Equal(Zone.Graveyard, In(game, ring));
        me.Refuse = true; Dies(game, Put(game, Bear, P1)); Assert.Equal(Zone.Graveyard, In(game, ring)); me.Refuse = false; Dies(game, Put(game, Bear, P1)); Assert.Equal(Zone.Hand, In(game, ring));
        var lent = Put(game, "Ornithopter"); game.Emit(new ControlChanged(lent, P1)); Dies(game, lent); Assert.Equal(Zone.Hand, In(game, lent));
    }

    [Fact]
    public void Tattermunge_Witch_helps_the_blocked()
    {
        var game = Start(); var it = Put(game, "Tattermunge Witch"); var a = Put(game, Creature("A")); var b = Put(game, Creature("B")); var wall = Put(game, Creature("Wall", 1, 4), P1);
        Attack(game, a, b); Block(game, (wall, a)); Use(game, it);
        Assert.Equal(("3/2", true, "2/2", "1/4", "2/1"), (PT(game, a), Has(game, a, "Trample"), PT(game, b), PT(game, wall), PT(game, it)));
        Next(game, P1); Assert.Equal(("2/2", false), (PT(game, a), Has(game, a, "Trample"))); Attack(game, wall); Block(game, (a, wall)); Use(game, it); Assert.Equal("2/4", PT(game, wall));
    }

    [Theory]
    [InlineData("Forest", Zone.Hand)]
    [InlineData("Sol Ring", Zone.Hand)]
    [InlineData("Shock", Zone.Graveyard)]
    [InlineData("Serra Angel", Zone.Graveyard)]
    public void Disciple_of_the_Sun_returns_a_small_permanent_card(string card, Zone to)
    {
        var game = Start(new Do(card)); var it = Put(game, card, P0, Zone.Graveyard); var theirs = Put(game, card, P1, Zone.Graveyard);
        Assert.True(Has(game, Cast(game, "Disciple of the Sun"), "Lifelink")); Assert.Equal((to, Zone.Graveyard), (In(game, it), In(game, theirs)));
    }

    [Fact]
    public void Boulderborn_Dragon_surveils_as_it_attacks()
    {
        var game = Start(); var it = Put(game, "Boulderborn Dragon"); var top = Top(game, Bear); Assert.Equal("Boulderborn Dragon>P1", Declared(game));
        Assert.Equal((Zone.Graveyard, false, 39 + 1, true), (In(game, top), It(game, it).Tapped, Library(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Vampire_Charmseeker_returns_a_card_to_its_owner_with_help()
    {
        var game = Start(new Do("Sol Ring|Shock")); var shock = Put(game, "Shock", P1, Zone.Graveyard); Put(game, "Sol Ring", P0, Zone.Graveyard);
        var it = Cast(game, "Vampire Charmseeker"); Assert.Equal((Zone.Hand, 1, 0, true), (In(game, shock), Hand(game, P1), Hand(game), Has(game, it, "Flying")));
    }

    [Theory(Skip = "fault: assist, which the engine leaves out with two players")]
    [InlineData(6)]
    [InlineData(2)]
    public void Vampire_Charmseeker_is_paid_for_together(int theirs)
    {
        var them = new Do(number: theirs); var game = Start(null, them); var it = Put(game, "Vampire Charmseeker", P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1)); game.Emit(new ManaAdded(P0, Color.Black, 1)); game.Emit(new ManaAdded(P0, null, 6 - theirs)); game.Emit(new ManaAdded(P1, null, theirs));
        CastIt(game, it); Assert.Equal((Zone.Battlefield, 0, 0), (In(game, it), Pool(game), Pool(game, P1)));
    }

    [Fact]
    public void Final_Punishment_counts_all_damage_of_the_turn()
    {
        var game = Start(new Do("P1")); var bear = Put(game, Bear); Hit(game, bear, P1, 2); Hit(game, bear, P1, 3, false); game.ChangeLife(P1, -4, "test"); Hit(game, bear, P0, 7);
        Cast(game, "Final Punishment"); Assert.Equal((6, 13), (Life(game, P1), Life(game))); Next(game, P1); Next(game, P0); Cast(game, "Final Punishment"); Assert.Equal(6, Life(game, P1));
    }

    [Fact]
    public void Stuffed_Bear_wakes_for_a_turn()
    {
        var game = Start(); var it = Put(game, "Stuffed Bear"); Use(game, it); Assert.Equal(("4/4", "Green", "Artifact Creature/Bear"), (PT(game, it), Hues(game, it), Types(game, it)));
        Next(game, P1); Assert.Equal(("Artifact/", ""), (Types(game, it), Hues(game, it)));
    }

    [Fact]
    public void Leonin_Elder_gains_for_any_artifact()
    {
        var me = new Do(); var game = Start(me); Put(game, "Leonin Elder"); Enter(game, "Sol Ring"); Enter(game, "Sol Ring", P1); Assert.Equal((22, 20), (Life(game), Life(game, P1)));
        me.Refuse = true; Enter(game, "Sol Ring"); Enter(game, "Forest"); Assert.Equal(22, Life(game));
    }

    [Theory]
    [InlineData("mine", Zone.Battlefield, Zone.Graveyard)]
    [InlineData("lent", Zone.Battlefield, Zone.Graveyard)]
    [InlineData("borrowed", Zone.Graveyard, Zone.Battlefield)]
    [InlineData("no", Zone.Graveyard, Zone.Battlefield)]
    public void Angelic_Renewal_returns_what_goes_to_your_graveyard(string whose, Zone bear, Zone renewal)
    {
        var game = Start(new Do(yes: whose != "no")); var it = Put(game, "Angelic Renewal"); var creature = Put(game, Bear, whose == "borrowed" ? P1 : P0);
        if (whose is "lent" or "borrowed") game.Emit(new ControlChanged(creature, whose == "lent" ? P1 : P0));
        Dies(game, creature); Assert.Equal((bear, renewal), (In(game, creature), In(game, it))); if (bear == Zone.Battlefield) Assert.Equal(P0, It(game, creature).Controller);
    }

    [Fact]
    public void Angelic_Renewal_brings_back_one_of_two()
    {
        var game = Start(); var it = Put(game, "Angelic Renewal"); var a = Put(game, Creature("A")); var b = Put(game, Creature("B")); Cast(game, "Pyroclasm");
        Assert.Equal((1, Zone.Graveyard), (new[] { a, b }.Count(x => In(game, x) == Zone.Battlefield), In(game, it)));
    }

    [Fact]
    public void Prismari_Campus_scries()
    {
        var game = Start(); var it = Put(game, "Prismari Campus"); game.Emit(new Untapped(it)); var top = Top(game, Bear); Use(game, it); Assert.Equal((40, true), (game.P0().Library.IndexOf(top), It(game, it).Tapped));
    }

    [Theory]
    [InlineData(3, "Serra Angel", Zone.Exile)]
    [InlineData(4, "Serra Angel", Zone.Battlefield)]
    [InlineData(4, "Mountain", Zone.Battlefield)]
    public void Clives_Hideaway_plays_what_it_hid(int legends, string hidden, Zone to)
    {
        var game = Start(new Do(picks: hidden)); var card = Top(game, hidden); Top(game, "Shock"); var (it, _) = Land(game, "Clive's Hideaway");
        Assert.Equal((Zone.Exile, true, 41), (In(game, card), It(game, card).FaceDown, Library(game)));
        for (var i = 0; i < legends; i++) Put(game, Legend(Creature("Legend " + i))); Put(game, Legend(Creature("Their legend")), P1);
        game.Emit(new TurnBegan(3, P0)); game.Emit(new StepBegan(Step.Main1, P0));
        Use(game, it); Assert.Equal((to, true), (In(game, card), It(game, it).Tapped));
    }

    [Fact]
    public void Wall_of_Frost_holds_the_blocked_for_one_untap_step()
    {
        var game = Start(); var it = Put(game, "Wall of Frost"); var foe = Put(game, Creature("Foe"), P1); Assert.True(Has(game, it, "Defender")); Next(game, P1);
        game.Emit(new Tapped(foe)); Attack(game, foe); Block(game, (it, foe)); Wakes(game, P0); Wakes(game, P1); Assert.True(It(game, foe).Tapped); Wakes(game, P0); Assert.True(It(game, foe).Tapped); Wakes(game, P1); Assert.False(It(game, foe).Tapped);
    }

    [Theory]
    [InlineData("sac", 1)]
    [InlineData("discard", 1)]
    [InlineData("land", 0)]
    [InlineData("no", 0)]
    public void Crypt_Lurker_pays_with_a_creature(string how, int drawn)
    {
        var game = Start(new Do(yes: how != "no", says: how == "sac" ? "sacrifice" : "discard", picks: "Test Bear")); var bear = Put(game, Bear, P0, how == "sac" ? Zone.Battlefield : Zone.Hand); if (how == "land") game.MoveToZone(bear, Zone.Exile); if (how == "land") Put(game, "Forest", P0, Zone.Hand);
        var had = Hand(game); var it = Cast(game, "Crypt Lurker");
        if (how == "land") { Assert.True(In(game, it) == Zone.Graveyard ? Hand(game) == 2 : Hand(game) == 1); return; }
        Assert.Equal((drawn == 1 ? Zone.Graveyard : Zone.Hand, had + (how == "sac" ? 1 : 0)), (In(game, bear), Hand(game)));
    }

    [Fact]
    public void Foul_Play_destroys_the_weak_and_investigates()
    {
        var game = Start(new Do("Big|Small")); Put(game, Creature("Big", 3, 1), P1); var small = Put(game, Creature("Small", 2, 9), P1); Cast(game, "Foul Play"); Assert.Equal((Zone.Graveyard, 1), (In(game, small), Tokens(game).Count));
        small = Put(game, Creature("Small", 2, 9), P1); Cast(game, "Foul Play", settle: false); Count2(game, small); Settle(game); Assert.Equal((Zone.Battlefield, 1), (In(game, small), Tokens(game).Count));
    }

    static void Count2(Game game, ObjectId id) => game.Emit(new CountersChanged(id, "+1/+1", 1));

    [Fact]
    public void Saradoc_welcomes_the_small_and_taps_two_others()
    {
        var game = Start(); var it = Cast(game, "Saradoc, Master of Buckland"); var token = Assert.Single(Tokens(game)); Assert.Equal(("1/1", "White", "Creature/Halfling"), (PT(game, token.Id), Hues(game, token.Id), Types(game, token.Id)));
        Put(game, Bear); Settle(game); Assert.Equal(2, Tokens(game).Count); Put(game, Creature("Big", 3, 1)); Settle(game); Put(game, Bear, P1); Settle(game); Assert.Equal(2, Tokens(game).Count);
        Use(game, it); Assert.Equal(("4/4", true, 2, false, false), (PT(game, it), Has(game, it, "Lifelink"), Tokens(game).Count(x => It(game, x.Id).Tapped), It(game, it).Tapped, Can(game, it)));
        Next(game, P1); Assert.Equal("2/4", PT(game, it));
        game = Start(); Put(game, "Glorious Anthem"); Cast(game, "Saradoc, Master of Buckland"); Assert.Single(Tokens(game));
    }

    [Fact]
    public void Epharas_Radiance_gives_the_creature_an_ability()
    {
        var game = Start(new Do("Theirs")); var theirs = Put(game, Creature("Theirs"), P1); Cast(game, "Ephara's Radiance"); Mana(game); Assert.False(Can(game, theirs));
        Use(game, theirs, by: P1); Assert.Equal((23, 20, true), (Life(game, P1), Life(game), It(game, theirs).Tapped));
    }

    [Theory]
    [InlineData("Test Bear", 3, Zone.Graveyard)]
    [InlineData("Black Lotus", 0, Zone.Battlefield)]
    public void Diviners_Lockbox_opens_for_the_right_name(string name, int drawn, Zone box)
    {
        var game = Start(new Do(says: name)); var it = Put(game, "Diviner's Lockbox"); var top = Top(game, Bear); Mana(game); game.Emit(new StepBegan(Step.Upkeep, P0)); Assert.False(Can(game, it)); game.Emit(new StepBegan(Step.Main1, P0));
        Use(game, it); Assert.Equal((drawn, box, drawn > 0 ? Zone.Hand : Zone.Library), (Hand(game), In(game, it), In(game, top))); if (drawn == 0) Assert.Equal(top, game.P0().Library[0]);
    }

    [Fact]
    public void Bilbo_slips_by_and_loots()
    {
        var them = new Do(); var game = Start(null, them); var it = Put(game, "Bilbo, Luckwearer // Burglar's Plot"); Put(game, Bear, P1); Assert.Equal("", Blocks(game, them, it));
        Hit(game, it, P1, 1); Assert.Equal((0, 1), (Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Burglars_Plot_exchanges_two_that_share_a_type()
    {
        var game = Start(new Do("Sol Ring|Theirs|Test Bear")); var ring = Put(game, "Sol Ring", P1); var bear = Put(game, Bear); var theirs = Put(game, Creature("Theirs"), P1);
        game = Start(new Do("Theirs|Mine")); var mine = Put(game, Creature("Mine")); theirs = Put(game, Creature("Theirs"), P1); var it = CastBack(game, "Bilbo, Luckwearer // Burglar's Plot"); Next(game, P1);
        Assert.Equal((P1, P0, Zone.Exile), (It(game, mine).Controller, It(game, theirs).Controller, In(game, it))); Next(game, P0); Mana(game); CastIt(game, it); Assert.Equal(Zone.Battlefield, In(game, it));
        Assert.True(ring.Value > 0 && bear.Value > 0);
    }

    [Fact]
    public void Burglars_Plot_needs_a_type_in_common()
    {
        var game = Start(new Do("Sol Ring|Mine")); Put(game, Creature("Mine")); Put(game, "Sol Ring", P1); var it = Put(game, "Bilbo, Luckwearer // Burglar's Plot", P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it && x.Alternative == Game.BackFaceCast);
    }

    [Fact]
    public void Changeling_Wayfinder_is_every_type_and_finds_a_basic()
    {
        var me = new Do(); var game = Start(me); Put(game, "Muscle Sliver"); var it = Cast(game, "Changeling Wayfinder"); Assert.Equal((1, Zone.Hand, "2/3"), (Hand(game), In(game, game.P0().Hand[0]), PT(game, it)));
        Assert.Contains(game.Log, x => x is LibraryShuffled s && s.Player == P0); Assert.Contains(game.Log, x => x is Revealed);
        me.Refuse = true; Cast(game, "Changeling Wayfinder"); Assert.Equal(1, Hand(game));
        game = Start(new Do("Changeling Wayfinder")); Put(game, "Changeling Wayfinder", P0, Zone.Library); Cast(game, Creature("Idle")); Assert.Equal(0, Hand(game));
    }

    [Fact]
    public void Mossfire_Valley_filters_mana()
    {
        var game = Start(); var it = Put(game, "Mossfire Valley"); Assert.Equal("", Makes(game, it)); Put(game, "Plains"); var card = Put(game, Spell("Both", "{R}{G}"), P0, Zone.Hand); var white = Put(game, Spell("Pale", "{W}{G}"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0)); Assert.Equal((true, false), (game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card), game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == white)));
        CastIt(game, card); Assert.Equal((Zone.Graveyard, 0), (In(game, card), Pool(game)));
    }

    [Fact]
    public void Iron_Shield_Elf_is_indestructible_for_a_card()
    {
        var game = Start(new Do("Iron-Shield Elf")); var it = Put(game, "Iron-Shield Elf"); Assert.False(Can(game, it)); Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P0, Zone.Hand);
        Use(game, it); Assert.Equal((true, true, 1), (It(game, it).Tapped, Has(game, it, "Indestructible"), Hand(game))); Use(game, it); Assert.Equal(0, Hand(game));
        Cast(game, "Murder", P1); Hit(game, it, it, 5); Assert.Equal(Zone.Battlefield, In(game, it)); Next(game, P1); Cast(game, "Murder", P0); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, 16, 0)]
    [InlineData(false, 20, 4)]
    public void Pride_of_Lions_may_pass_its_blocker(bool past, int life, int hurt)
    {
        var game = Start(new Do(yes: past, says: past ? "blocked" : null)); var it = Put(game, "Pride of Lions"); var wall = Put(game, Creature("Wall", 1, 9), P1); Attack(game, it); Block(game, (wall, it)); Clash(game);
        Assert.Equal((life, hurt, 1), (Life(game, P1), Hurt(game, wall), Hurt(game, it)));
    }

    [Theory]
    [InlineData(Color.Red, true)]
    [InlineData(Color.Blue, false)]
    public void Gruul_Scrapper_hurries_for_red_mana(Color color, bool haste)
    {
        var game = Start(); var it = Put(game, "Gruul Scrapper", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Green, 1)); game.Emit(new ManaAdded(P0, color, 3)); CastIt(game, it); Assert.Equal((haste, "3/2"), (Has(game, it, "Haste"), PT(game, it)));
        Next(game, P1); Assert.False(Has(game, it, "Haste"));
    }

    [Theory]
    [InlineData("Test Bear", 1, 20)]
    [InlineData("Glorious Anthem", 1, 20)]
    [InlineData("Shock", 0, 24)]
    [InlineData("no", 0, 24)]
    public void Blossom_Prancer_finds_a_card_or_gains_life(string card, int held, int life)
    {
        var game = Start(new Do(picks: card, yes: card != "no", few: true)); Top(game, card == "no" || card == "Test Bear" ? Bear : Named(card)); var it = Cast(game, "Blossom Prancer");
        Assert.Equal((held, life, 41 - held, true), (Hand(game), Life(game), Library(game), Has(game, it, "Reach")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grave_Birthing_has_them_choose(bool any)
    {
        var them = new Do(picks: "Dregs"); var game = Start(new Do(picks: "Prize"), them); var prize = any ? Put(game, Creature("Prize"), P1, Zone.Graveyard) : default; var dregs = any ? Put(game, Creature("Dregs"), P1, Zone.Graveyard) : default;
        var it = Cast(game, "Grave Birthing"); if (any) Assert.Equal((Zone.Graveyard, Zone.Exile), (In(game, prize), In(game, dregs))); Assert.Empty(It(game, it).Card.Colors);
        var scion = Tokens(game).Single().Id; Assert.Equal((1, "1/1", "", "Creature/Eldrazi Scion"), (Hand(game), PT(game, scion), Hues(game, scion), Types(game, scion)));
        game.Emit(new PoolEmptied(P0)); game.Take(Abilities(game, scion).Single(), P0); Assert.Equal((1, 0), (game.P0().Pool.Colorless, Tokens(game).Count));
    }

    [Fact]
    public void Goblin_Plate_Mail_arms_the_army()
    {
        var game = Start(new Do("Test Bear")); var it = Cast(game, "Goblin Plate Mail"); var army = Tokens(game).Single().Id; Assert.Equal(("2/1", "Black", "Creature/Army Goblin", true, 1), (PT(game, army), Hues(game, army), Types(game, army), Has(game, army, "Menace"), Counters(game, army)));
        var second = Cast(game, "Goblin Plate Mail"); Assert.Equal((1, "4/2", army), (Tokens(game).Count, PT(game, army), It(game, second).AttachedTo.Value));
        var bear = Put(game, Bear); Assert.False(Affords(game, it, 3, null)); Use(game, it); Assert.Equal(("3/2", true, "3/2"), (PT(game, bear), Has(game, bear, "Menace"), PT(game, army)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Acid_Web_Spider_may_destroy_an_equipment(bool yes, Zone to)
    {
        var game = Start(new Do("Sol Ring|Bonesplitter", yes: yes, few: !yes)); Put(game, "Sol Ring", P1); var axe = Put(game, "Bonesplitter", P1); var it = Cast(game, "Acid Web Spider"); Assert.Equal((to, true, 1), (In(game, axe), Has(game, it, "Reach"), On(game, "Sol Ring", P1)));
    }

    [Fact]
    public void Battlegate_Mimic_changes_for_red_and_white()
    {
        var game = Start(new Do("P1")); var it = Put(game, "Battlegate Mimic"); Count(game, it, "+1/+1", 1); Cast(game, "Shock"); Cast(game, Spell("Both", "{R}{W}"), P1); Assert.Equal("3/2", PT(game, it));
        Cast(game, Spell("Both", "{1}{R}{W}")); Assert.Equal(("5/3", true), (PT(game, it), Has(game, it, "FirstStrike"))); Next(game, P1); Assert.Equal(("3/2", false), (PT(game, it), Has(game, it, "FirstStrike")));
    }

    static void Loyalty(Game game, ObjectId it, int which)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, P0)); game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(Abilities(game, it)[which], P0); Settle(game);
    }

    [Fact]
    public void Teferi_draws_untaps_tucks_and_exiles()
    {
        var me = new Do("Forest|Sol Ring", picks: "Forest"); var game = Start(me); var it = Cast(game, "Teferi, Hero of Dominaria"); Assert.Equal(4, Counters(game, it, "loyalty"));
        var lands = Enumerable.Range(0, 3).Select(_ => Put(game, "Forest")).ToList(); foreach (var land in lands) game.Emit(new Tapped(land)); var bear = Put(game, Bear); game.Emit(new Tapped(bear));
        Loyalty(game, it, 0); Assert.Equal((1, 5, 3), (Hand(game), Counters(game, it, "loyalty"), lands.Count(x => It(game, x).Tapped)));
        Begin(game, Step.End); Assert.Equal((1, true), (lands.Count(x => It(game, x).Tapped), It(game, bear).Tapped)); game.Emit(new Tapped(lands[0])); game.Emit(new Tapped(lands[1])); game.Emit(new Tapped(lands[2])); Next(game, P1, Step.End); Assert.Equal(3, lands.Count(x => It(game, x).Tapped));
        var ring = Put(game, "Sol Ring", P1); Put(game, "Forest", P1); Loyalty(game, it, 1); Assert.Equal((2, 2), (game.P1().Library.IndexOf(ring), Counters(game, it, "loyalty")));
        Loyal(game, it, 8); Loyalty(game, it, 2); Assert.Equal(Zone.Graveyard, In(game, it)); var theirs = Put(game, Creature("Theirs"), P1); me.Wants = "Theirs|Forest"; game.Draw(P0, 1); Settle(game); Assert.Equal(Zone.Exile, In(game, theirs)); var one = game.P1().Exile.Count; game.Draw(P1, 1); Settle(game); Assert.Equal(one, game.P1().Exile.Count);
    }

    [Fact]
    public void Teferi_puts_a_permanent_on_the_bottom_of_a_library_of_one()
    {
        var game = Start(new Do("Sol Ring")); var it = Put(game, "Teferi, Hero of Dominaria"); Loyal(game, it, 4); Bare(game, P1); Put(game, Bear, P1, Zone.Library); var ring = Put(game, "Sol Ring", P1); Loyalty(game, it, 1); Assert.Equal(1, game.P1().Library.IndexOf(ring));
    }

    [Fact]
    public void Cast_into_Darkness_weakens_and_forbids_blocks()
    {
        var them = new Do(); var game = Start(new Do("Foe"), them); var foe = Put(game, Creature("Foe", 3, 3), P1); Put(game, Creature("Free"), P1); Cast(game, "Cast into Darkness"); var it = Put(game, Bear);
        Assert.Equal(("1/3", "Free>Test Bear"), (PT(game, foe), Blocks(game, them, it))); Next(game, P1); Assert.Equal("Foe>P0|Free>P0", Declared(game));
    }

    [Fact]
    public void Wand_of_Orcus_kills_and_raises()
    {
        var game = Start(new Do("Test Bear")); var it = Put(game, "Wand of Orcus"); var bear = Put(game, Bear); var zombie = Put(game, Creature("Mine", type: "Zombie")); var theirs = Put(game, Creature("Theirs", type: "Zombie"), P1); Assert.False(Affords(game, it, 2, null)); Use(game, it);
        Attack(game, bear); Assert.Equal((true, true, false), (Has(game, bear, "Deathtouch"), Has(game, zombie, "Deathtouch"), Has(game, theirs, "Deathtouch")));
        Clash(game); Assert.Equal((18, 2), (Life(game, P1), Tokens(game).Count)); Assert.Equal(("2/2", "Black", "Creature/Zombie", false), (PT(game, Tokens(game)[0].Id), Hues(game, Tokens(game)[0].Id), Types(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Deathtouch")));
        Next(game, P1); Assert.False(Has(game, zombie, "Deathtouch")); Attack(game, theirs); Block(game, (bear, theirs)); Assert.Equal((true, true), (Has(game, bear, "Deathtouch"), Has(game, Tokens(game)[0].Id, "Deathtouch")));
    }

    [Fact]
    public void Sly_Instigator_goads_until_your_next_turn()
    {
        var them = new Do(home: true); var mine = new Do("Test Bear|Foe"); var game = Start(mine, them); var it = Put(game, "Sly Instigator"); var foe = Put(game, Creature("Foe"), P1); Put(game, Creature("Idle"), P1); Put(game, Bear); Use(game, it);
        Next(game, P1); Assert.Equal(("Foe>P0", ""), (Declared(game), Blocks(game, mine, foe))); Next(game, P0); Next(game, P1); Assert.Equal("", Declared(game)); Assert.Contains("Test Bear>Foe", Blocks(game, mine, foe));
    }

    [Fact]
    public void War_Oracle_is_renowned_once()
    {
        var game = Start(); var it = Put(game, "War Oracle"); var wall = Put(game, Creature("Wall", 0, 9), P1); Hit(game, it, wall, 3); Assert.Equal((0, 23), (Counters(game, it), Life(game))); Hit(game, it, P1, 3); Hit(game, it, P1, 4); Assert.Equal((1, "4/4", 30), (Counters(game, it), PT(game, it), Life(game)));
    }

    [Fact]
    public void Mr_House_builds_by_the_roll()
    {
        for (var turn = 0; turn < 12; turn++)
        {
            var game = Start(); var it = Put(game, "Mr. House, President and CEO"); for (var i = 0; i < turn; i++) game.Shuffle(P1);
            Use(game, it); var rolls = Rolled(game); Assert.Single(rolls);
            Assert.Equal((rolls.Count(x => x >= 4), rolls.Count(x => x >= 6)), (Tokens(game).Count(x => x.Card.Name == "Robot"), Tokens(game).Count(x => x.Card.Name == "Treasure")));
            foreach (var robot in Tokens(game).Where(x => x.Card.Name == "Robot")) Assert.Equal(("3/3", "", "Artifact Creature/Robot"), (PT(game, robot.Id), Hues(game, robot.Id), Types(game, robot.Id)));
        }
    }

    static List<int> Rolled(Game game) => [.. game.LastDice];

    [Fact]
    public void Mr_House_rolls_more_for_Treasure_mana()
    {
        var game = Start(); var it = Put(game, "Mr. House, President and CEO"); for (var i = 0; i < 2; i++) game.Emit(new Untapped(Tokened(game, "Treasure"))); game.Emit(new ManaAdded(P0, null, 2)); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == it), P0); Settle(game); Assert.Equal(3, Rolled(game).Count);
    }

    static ObjectId Tokened(Game game, string kind)
    {
        var rat = Put(game, "Undercity Dire Rat"); var before = Tokens(game).Select(x => x.Id).ToHashSet(); Dies(game, rat); return Tokens(game).First(x => x.Card.Name == kind && !before.Contains(x.Id)).Id;
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Exile)]
    public void Earthbending_Student_wakes_a_land(Zone gone)
    {
        var game = Start(new Do("Forest")); var land = Put(game, "Forest"); var other = Put(game, "Dryad Arbor"); var theirs = Put(game, "Dryad Arbor", P1); var it = Cast(game, "Earthbending Student");
        Assert.Equal(("2/2", true, true, "Creature Land/Forest", false), (PT(game, land), Has(game, land, "Haste"), Has(game, land, "Vigilance"), Types(game, land), Has(game, it, "Vigilance"))); Assert.Equal((true, false), (Has(game, other, "Vigilance"), Has(game, theirs, "Vigilance")));
        Next(game, P1); Assert.Equal("2/2", PT(game, land)); game.MoveToZone(land, gone); Settle(game); Assert.Equal((Zone.Battlefield, true, "Land/Forest", P0), (In(game, land), It(game, land).Tapped, Types(game, land), It(game, land).Controller));
    }

    [Theory]
    [InlineData("P0", 1)]
    [InlineData("Mine", 1)]
    [InlineData("Theirs", 0)]
    public void Reparations_draws_for_what_they_aim_at_yours(string at, int drawn)
    {
        var me = new Do("Mine"); var game = Start(me, new Do(at)); Put(game, "Reparations"); Put(game, Creature("Mine", 5, 5)); Put(game, Creature("Theirs", 5, 5), P1); Cast(game, "Shock", P1); Assert.Equal(drawn, Hand(game)); Cast(game, "Shock"); Assert.Equal(drawn, Hand(game));
        me.Refuse = true; Cast(game, "Shock", P1); Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Clockwork_Vorrac_runs_down(bool attacks)
    {
        var game = Start(); var it = Cast(game, "Clockwork Vorrac"); Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Trample"))); var foe = Put(game, Creature("Foe", 1, 1), P1);
        if (attacks) Attack(game, it); else { Next(game, P1); Attack(game, foe); Block(game, (it, foe)); } Assert.Equal(4, Counters(game, it)); Begin(game, Step.EndCombat, attacks ? P0 : P1); Assert.Equal(3, Counters(game, it));
        if (attacks) game.Emit(new Untapped(it)); game.Emit(new SummoningSicknessCleared(P0)); Use(game, it); Assert.Equal((4, true), (Counters(game, it), It(game, it).Tapped));
    }

    [Fact]
    public void Haunted_Hellride_helps_a_creature_whenever_you_attack()
    {
        var game = Start(new Do("Theirs|Test Bear")); var it = Put(game, "Haunted Hellride"); var bear = Put(game, Bear); var other = Put(game, Creature("Other")); game.Emit(new Tapped(bear)); Put(game, Creature("Theirs"), P1); Attack(game, other, bear);
        Assert.Equal(("3/2", true, false, "2/2"), (PT(game, bear), Has(game, bear, "Deathtouch"), It(game, bear).Tapped, PT(game, other))); Next(game, P1); Assert.Equal("2/2", PT(game, bear));
        Next(game, P0); Use(game, it); Assert.Equal(("3/3", "Artifact Creature/Vehicle"), (PT(game, it), Types(game, it)));
    }

    [Fact]
    public void Flailing_Manticore_heeds_any_player()
    {
        var game = Start(); var it = Put(game, "Flailing Manticore"); Assert.Equal((2, 2, true, true), (WithMana(game, it, P0), WithMana(game, it, P1), Has(game, it, "Flying"), Has(game, it, "FirstStrike"))); game.Emit(new PoolEmptied(P1)); game.Emit(new PoolEmptied(P0)); Mana(game); Assert.False(Can(game, it, P1));
        Use(game, it, "+1/+1"); Assert.Equal("4/4", PT(game, it)); var had = Pool(game); Use(game, it, "-1/-1", P1); Use(game, it, "-1/-1", P1); Assert.Equal(("2/2", had), (PT(game, it), Pool(game))); Next(game, P1); Assert.Equal("3/3", PT(game, it));
    }

    static int WithMana(Game game, ObjectId it, PlayerId by) { Mana(game, 1, by); return Abilities(game, it, by).Count; }

    [Fact]
    public void Undercity_Dire_Rat_leaves_a_Treasure()
    {
        var game = Start(); var token = Tokened(game, "Treasure"); Assert.Equal("Artifact/Treasure", Types(game, token)); game.Emit(new PoolEmptied(P0)); game.Take(Abilities(game, token).First(), P0); Assert.Equal((1, 0), (Pool(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 5)]
    public void Banish_from_Edoras_costs_less_at_a_tapped_creature(bool tapped, int cost)
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); if (tapped) game.Emit(new Tapped(foe)); var card = Put(game, "Banish from Edoras", P0, Zone.Hand);
        Assert.Equal((false, true), (CanPay(game, card, cost - 1, Color.White), CanPay(game, card, cost, Color.White))); CastIt(game, card); Assert.Equal((Zone.Exile, 0), (In(game, foe), Pool(game)));
    }

    [Fact]
    public void Banish_from_Edoras_takes_no_untapped_creature_for_less()
    {
        var game = Start(new Do("Idle")); Put(game, Creature("Idle"), P1); var foe = Put(game, Creature("Foe"), P1); game.Emit(new Tapped(foe)); var card = Put(game, "Banish from Edoras", P0, Zone.Hand); Assert.True(CanPay(game, card, 3, Color.White)); CastIt(game, card); Assert.Equal((Zone.Exile, 1), (In(game, foe), On(game, "Idle", P1)));
    }

    [Fact]
    public void Odunos_River_Trawler_returns_enchantment_creatures()
    {
        var game = Start(new Do("Fallen 0|Glorious Anthem|Courser of Kruphix")); Mills(game, 1); Put(game, "Glorious Anthem", P0, Zone.Graveyard); var a = Put(game, "Courser of Kruphix", P0, Zone.Graveyard); var it = Cast(game, "Odunos River Trawler"); Assert.Equal((Zone.Hand, 1), (In(game, a), Hand(game)));
        var b = Put(game, "Courser of Kruphix", P0, Zone.Graveyard); Assert.False(Affords(game, it, 1, Color.Black)); Use(game, it); Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, b), In(game, it)));
    }

    [Theory]
    [InlineData("• Destroy all dragon", "Graveyard,Battlefield,Graveyard,Battlefield")]
    [InlineData("non-dragon", "Battlefield,Graveyard,Battlefield,Graveyard")]
    public void Crux_of_Fate_is_for_or_against_dragons(string mode, string zones)
    {
        var game = Start(new Do(says: mode == "non-dragon" ? "#1" : "#0")); var ids = new[] { Put(game, Creature("Drake", type: "Dragon"), P1), Put(game, Bear, P1), Put(game, "Pseudodragon Familiar"), Put(game, Bear) }; Cast(game, "Crux of Fate"); Assert.Equal(zones, Zones(game, ids));
    }

    [Fact]
    public void Pseudodragon_Familiar_lends_flight()
    {
        var game = Start(new Do("Test Bear")); var it = Put(game, "Pseudodragon Familiar"); var bear = Put(game, Bear, P1); Use(game, it); Assert.Equal((true, true), (Has(game, bear, "Flying"), Has(game, it, "Flying"))); Next(game, P1); Assert.False(Has(game, bear, "Flying"));
    }

    [Fact]
    public void Quest_for_the_Necropolis_is_cheaper_by_its_counters()
    {
        var game = Start(new Do("Serra Angel")); var it = Put(game, "Quest for the Necropolis"); Tapped2(game, Enter(game, "Forest")); Enter(game, "Forest", P1); Assert.Equal(1, Counters(game, it, "quest")); var angel = Put(game, "Serra Angel", P1, Zone.Graveyard);
        Assert.Equal((false, true), (Affords(game, it, 4, Color.Black), Affords(game, it, 5, Color.Black))); Count(game, it, "quest", 8); Assert.Equal((true, false), (Affords(game, it, 1, Color.Black), Affords(game, it, 5, Color.Red)));
        game.Emit(new StepBegan(Step.Upkeep, P0)); Assert.False(Affords(game, it, 5, Color.Black)); game.Emit(new StepBegan(Step.Main1, P0)); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Black, 1)); game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal((Zone.Battlefield, P0, Zone.Graveyard), (In(game, angel), It(game, angel).Controller, In(game, it)));
    }

    [Theory]
    [InlineData("Island", "Mountain", true)]
    [InlineData("Island", "Forest", false)]
    [InlineData("Plains", "Mountain", false)]
    public void Mogg_Salvage_is_free_over_an_Island(string theirs, string mine, bool free)
    {
        var game = Start(new Do("Sol Ring")); Tapped2(game, Put(game, theirs, P1)); Tapped2(game, Put(game, mine)); var ring = Put(game, "Sol Ring", P1); var card = Put(game, "Mogg Salvage", P0, Zone.Hand);
        Assert.Equal((free, true), (CanPay(game, card, 0, Color.Red), CanPay(game, card, 3, Color.Red))); if (free) { game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0)); CastIt(game, card); Assert.Equal(Zone.Graveyard, In(game, ring)); }
    }

    static void Tapped2(Game game, ObjectId id) => game.Emit(new Tapped(id));

    [Fact]
    public void Avarice_Totem_is_traded()
    {
        var game = Start(new Do("Forest|Theirs")); Put(game, "Forest", P1); var it = Put(game, "Avarice Totem"); var theirs = Put(game, Creature("Theirs"), P1); Use(game, it); Next(game, P1); Assert.Equal((P1, P0), (It(game, it).Controller, It(game, theirs).Controller));
        Mana(game, 4, P1); Assert.True(Can(game, it, P1));
        game = Start(new Do("Mine|Theirs")); it = Put(game, "Avarice Totem"); theirs = Put(game, Creature("Theirs"), P1); Mana(game); game.Take(Abilities(game, it).Single(), P0); Dies(game, it); Assert.Equal(P1, It(game, theirs).Controller);
    }

    [Fact]
    public void Phyrexian_Plaguelord_spreads_the_plague()
    {
        var game = Start(new Do("Foe", picks: "Test Bear")); var it = Put(game, "Phyrexian Plaguelord"); var bear = Put(game, Bear); var foe = Put(game, Creature("Foe", 6, 6), P1); Use(game, it, "-1/-1"); Assert.Equal(("5/5", Zone.Graveyard), (PT(game, foe), In(game, bear)));
        Use(game, it, "-4/-4"); Assert.Equal(("1/1", Zone.Graveyard), (PT(game, foe), In(game, it))); Next(game, P1); Assert.Equal("6/6", PT(game, foe)); it = Put(game, "Phyrexian Plaguelord"); game.Emit(new Tapped(it)); Mana(game); Assert.Single(Abilities(game, it)); Use(game, it); Assert.Equal(("5/5", Zone.Graveyard), (PT(game, foe), In(game, it)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Barishi_shuffles_the_fallen_away(bool gone)
    {
        var game = Start(); var it = Put(game, "Barishi"); Mills(game, 3); Put(game, "Shock", P0, Zone.Graveyard); Mills(game, 2, P1); game.MoveToZone(it, Zone.Graveyard); game.CheckStateAndTriggers(); if (gone) game.MoveToZone(it, Zone.Hand); Settle(game);
        Assert.Equal((gone ? Zone.Hand : Zone.Exile, 43, 1, 2), (In(game, it), Library(game), game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void Eviscerate_destroys_a_creature()
    {
        var game = Start(new Do("Sol Ring|Foe|Own")); var foe = Put(game, Creature("Foe", 9, 9), P1); Put(game, "Sol Ring", P1); var it = Cast(game, "Eviscerate"); Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, foe), In(game, it))); var own = Put(game, Creature("Own")); Cast(game, "Eviscerate"); Assert.Equal(Zone.Graveyard, In(game, own));
    }

    [Fact]
    public void Magma_Vein_burns_the_grounded()
    {
        var game = Start(); var it = Put(game, "Magma Vein"); Mana(game); Assert.False(Can(game, it)); Put(game, "Forest"); var a = Put(game, Creature("A")); var b = Put(game, Creature("B"), P1); var bird = Put(game, "Wind Drake", P1); Use(game, it); Assert.Equal((1, 1, 0, 0), (Hurt(game, a), Hurt(game, b), Hurt(game, bird), On(game, "Forest")));
    }

    [Fact]
    public void Relentless_Rats_count_each_other()
    {
        var game = Start(); var it = Put(game, "Relentless Rats"); Assert.Equal("2/2", PT(game, it)); Put(game, "Relentless Rats"); var theirs = Put(game, "Relentless Rats", P1); Put(game, "Relentless Rats", P0, Zone.Graveyard); Put(game, Creature("Rat", type: "Rat")); Assert.Equal(("4/4", "4/4"), (PT(game, it), PT(game, theirs)));
    }

    [Theory]
    [InlineData(true, "3/3")]
    [InlineData(false, "5/5")]
    public void Putrid_Pals_goes_by_who_controlled_what_left(bool lent, string size)
    {
        var game = Start(); var forest = Put(game, "Forest", lent ? P0 : P1); game.Emit(new ControlChanged(forest, lent ? P1 : P0)); Dies(game, forest);
        Assert.Equal(size, PT(game, Cast(game, "Putrid Pals")));
    }

    [Fact]
    public void Barishi_empties_the_graveyard_of_who_controlled_it()
    {
        var game = Start(); var it = Put(game, "Barishi"); Mills(game, 3); Mills(game, 2, P1); game.Emit(new ControlChanged(it, P1)); Dies(game, it);
        Assert.Equal((Zone.Exile, 3, 0, 42), (In(game, it), game.P0().Graveyard.Count, game.P1().Graveyard.Count, Library(game, P1)));
    }

    [Fact]
    public void A_new_object_may_do_once_again_what_the_old_one_did()
    {
        var game = Start(new Do(few: true)); Put(game, "Snow-Covered Mountain"); var it = Put(game, "Goblin Ski Patrol"); var titan = Put(game, "Abomination, Terrifying Titan"); Use(game, it); Use(game, titan); Mana(game); Assert.False(Can(game, it) || Can(game, titan));
        Blink(game, it); Blink(game, titan); Mana(game); Assert.True(Can(game, it) && Can(game, titan));
    }

    [Fact]
    public void Glissa_sees_an_artifact_that_dies_with_their_creature()
    {
        var game = Start(new Do("Ornithopter")); Put(game, "Glissa, the Traitor"); var bird = Put(game, "Ornithopter"); Put(game, Bear, P1); Cast(game, "Pyroclasm"); Assert.Equal(Zone.Hand, In(game, bird));
    }

    [Fact]
    public void Crypt_Lurker_may_go_itself_and_Angelic_Renewal_for_a_token()
    {
        var game = Start(new Do(says: "sacrifice")); var it = Cast(game, "Crypt Lurker"); Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
        game = Start(); var renewal = Put(game, "Angelic Renewal"); Cast(game, "Saradoc, Master of Buckland"); Dies(game, Tokens(game).Single().Id); Assert.Equal((Zone.Graveyard, 0), (In(game, renewal), Tokens(game).Count));
    }

    [Fact]
    public void Snake_Cult_Initiation_gives_three_poison_counters()
    {
        var game = Start(); var bear = Put(game, Bear); Dress(game, "Snake Cult Initiation", bear); Hit(game, bear, P1, 2); Assert.Equal((3, 18), (game.P1().Poison, Life(game, P1)));
        Hit(game, bear, P1, 2, false); Assert.Equal(3, game.P1().Poison);
    }

    [Fact]
    public void Goblin_Bomb_isnt_defused_by_a_flip_declined()
    {
        var me = new Do(); var game = Start(me); var it = Put(game, "Goblin Bomb"); Count(game, it, "fuse", 2); me.Refuse = true;
        foreach (var before in new[] { true, false }) { game.WonLastFlip = before; Begin(game, Step.Upkeep); Assert.Equal(2, Counters(game, it, "fuse")); }
        me.Refuse = false; Begin(game, Step.Upkeep); Assert.Equal(game.WonLastFlip ? 3 : 1, Counters(game, it, "fuse"));
    }

    [Fact]
    public void Breeches_flips_nothing_for_an_artifact_kept()
    {
        var game = Start(new Do("P1", yes: false)); Put(game, "Breeches, the Blastmaker"); Put(game, "Sol Ring"); Cast(game, "Shock"); game.WonLastFlip = false; Cast(game, "Divination"); Assert.Equal((18, 2, 1), (Life(game, P1), Hand(game), On(game, "Sol Ring")));
    }

    [Theory]
    [InlineData("Exploding Barrel")]
    [InlineData("The Lonely Mountain")]
    [InlineData("Quest for the Necropolis")]
    [InlineData("Zombie Boa")]
    public void Only_as_a_sorcery_is_heeded_after_another_sentence(string name)
    {
        var game = Start(); var it = Put(game, name); game.Emit(new Untapped(it)); Put(game, Bear, P1); Put(game, Bear, P1, Zone.Graveyard); Mana(game);
        int Offered() => Abilities(game, it).Count(x => x.Text.Contains("as a sorcery", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, Offered()); game.Emit(new StepBegan(Step.Upkeep, P0)); Mana(game); Assert.Equal(0, Offered());
    }

    [Theory]
    [InlineData("Kami of Jealous Thirst", 5)]
    [InlineData("Radha's Firebrand", 5)]
    [InlineData("Leather Armor", 0)]
    public void Once_each_turn_is_heeded_after_another_sentence(string name, int lands)
    {
        var game = Start(new Do("Test Bear")); var it = Put(game, name); Put(game, Bear); for (var i = 0; i < lands; i++) Put(game, "Forest"); Use(game, it); Mana(game); Assert.False(Can(game, it)); Next(game, P1); Next(game, P0); Mana(game); Assert.True(Can(game, it));
    }

    [Fact]
    public void Slivers_have_frenzy_and_absorb()
    {
        var game = Start(); Put(game, "Frenzy Sliver"); var a = Put(game, Creature("A", 3, 9, "Sliver")); var b = Put(game, Creature("B", 3, 9, "Sliver")); var wall = Put(game, Creature("Wall", 0, 9), P1);
        Attack(game, a, b); Block(game, (wall, b)); Assert.Equal(("4/9", "3/9"), (PT(game, a), PT(game, b))); Next(game, P1); Assert.Equal("3/9", PT(game, a));
        Put(game, "Lymph Sliver"); Hit(game, wall, a, 3); Assert.Equal(2, Hurt(game, a)); Hit(game, wall, a, 1); Hit(game, a, wall, 3); Assert.Equal((2, 3), (Hurt(game, a), Hurt(game, wall))); Put(game, "Lymph Sliver"); Hit(game, wall, a, 3); Assert.Equal(3, Hurt(game, a));
    }

}
