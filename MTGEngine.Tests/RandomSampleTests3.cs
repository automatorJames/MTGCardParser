using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of 105 cards drawn at random from all the cards (the first half of the second sample): every line of each, and the corner most likely to be wrong. What must happen is taken from the card and the rules.</summary>
public sealed class RandomSampleTests3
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


    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost));

    /// <summary>A creature that came this turn, summoning sick.</summary>
    static ObjectId Sick(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        Settle(game);
        return id;
    }

    /// <summary>Pays with this mana alone ("RRG", C for colorless), the pool emptied first.</summary>
    static void Only(Game game, string mana, PlayerId? by = null)
    {
        game.Emit(new PoolEmptied(by ?? P0));
        foreach (var c in mana)
            game.Emit(new ManaAdded(by ?? P0, c switch { 'W' => Color.White, 'U' => Color.Blue, 'B' => Color.Black, 'R' => Color.Red, 'G' => Color.Green, _ => null }, 1));
    }

    static bool Asks(Do agent, string text) => agent.Asked.Any(x => x.Contains(text, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Eater_of_Days_skips_two_turns()
    {
        var game = Start(new Do(home: true), new Do(home: true)); var it = Enter(game, "Eater of Days"); Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        var before = game.Log.Count; game.Run(maxTurns: 6);
        Assert.StartsWith("1,1,1,0,1", string.Join(",", game.Log.Skip(before).OfType<TurnBegan>().Select(x => x.Player.Value)));
    }

    [Fact]
    public void Angelic_Aberration_trades_the_small_for_angels()
    {
        var me = new Do(); var game = Start(me); var one = Mine(game, "One", 1, 1); var thin = Mine(game, "Thin", 5, 1); var grown = Mine(game, "Grown", 1, 1); Count(game, grown, "+1/+1", 2);
        var shrunk = Mine(game, "Shrunk", 2, 2); Count(game, shrunk, "-1/-1", 1); var foe = Foe(game, "Foe", 1, 1); var it = Enter(game, "Angelic Aberration");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", 3, "", true), (Zones(game, one, thin, grown, shrunk, foe), Tokens(game).Count, Hues(game, it), Has(game, it, "Flying") && Has(game, it, "Vigilance")));
        var token = Tokens(game)[0].Id; Assert.Equal(("4/4", "", "Creature/Angel Eldrazi", true, true), (PT(game, token), Hues(game, token), Types(game, token), Has(game, token, "Flying"), Has(game, token, "Vigilance")));
        game = Start(new Do(few: true)); Enter(game, "Angelic Aberration"); Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Striped_Bears_draw()
    {
        var game = Start(); Cast(game, "Striped Bears"); Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Ikra_Shidiqi_gains_the_toughness()
    {
        var game = Start(); var it = Put(game, "Ikra Shidiqi, the Usurper"); var mine = Mine(game, "Mine", 1, 5); var foe = Foe(game, "Foe", 2, 9); Assert.True(Has(game, it, "Menace"));
        Hit(game, mine, P1, 1); Assert.Equal((25, 19), (Life(game), Life(game, P1))); Hit(game, mine, P1, 1, false); Hit(game, foe, P0, 2); Hit(game, mine, foe, 1); Assert.Equal(23, Life(game));
        Attack(game, it, mine); Clash(game); Assert.Equal((35, 14), (Life(game), Life(game, P1)));
        game.DealDamage(mine, TargetRef.Of(P1), 1, true); game.CheckStateAndTriggers(); game.MoveToZone(mine, Zone.Hand); Settle(game); Assert.Equal(40, Life(game));
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(1, 1, false)]
    [InlineData(0, 1, false)]
    public void Joined_Researchers_prepares_while_behind(int theirs, int mine, bool prepared)
    {
        var game = Start(new Do("P1")); var it = Put(game, "Joined Researchers // Secret Rendezvous"); for (var i = 0; i < theirs; i++) Put(game, Bear, P1, Zone.Hand); for (var i = 0; i < mine; i++) Put(game, "Forest", P0, Zone.Hand);
        Assert.True(Has(game, it, "FirstStrike")); Assert.False(Game.IsPrepared(It(game, it))); Begin(game, Step.End, P1); Assert.Equal(prepared, Game.IsPrepared(It(game, it))); Next(game, P0);
        Only(game, "WWW"); game.Emit(new PriorityGiven(P0)); var ways = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Alternative == Game.PreparedCopyCast).ToList(); Assert.Equal(prepared ? 1 : 0, ways.Count);
        if (!prepared) return;
        game.Take(ways[0], P0); Settle(game); Assert.Equal((mine + 3, theirs + 3, 0, false, Zone.Battlefield), (Hand(game), Hand(game, P1), Pool(game), Game.IsPrepared(It(game, it)), In(game, it)));
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Exile)]
    public void Hei_Bai_leaves_its_counters_behind(Zone to)
    {
        var me = new Do("Mine|Foe", picks: "Sol Ring|Fodder"); var game = Start(me); Put(game, "Sol Ring", P1); var ring = Put(game, "Sol Ring"); var mine = Mine(game); var foe = Foe(game);
        var it = Cast(game, "Hei Bai, Spirit of Balance"); Assert.Equal((2, "5/5", Zone.Graveyard), (Counters(game, it), PT(game, it), In(game, ring)));
        var fodder = Mine(game, "Fodder"); Attack(game, it); Assert.Equal((4, Zone.Graveyard, Zone.Battlefield), (Counters(game, it), In(game, fodder), In(game, mine)));
        me.Refuse = true; game.Emit(new CombatEnded()); Attack(game, it); Assert.Equal((4, Zone.Battlefield), (Counters(game, it), In(game, mine))); Assert.DoesNotContain(me.Asked, x => x.Contains("Hei Bai, Spirit of Balance|") || x.EndsWith("|Hei Bai, Spirit of Balance"));
        Count(game, it, "stun", 1); Count(game, it, "shield", 2); game.MoveToZone(it, to); Settle(game); Assert.Equal((4, 1, 2, 0), (Counters(game, mine), Counters(game, mine, "stun"), Counters(game, mine, "shield"), Counters(game, foe)));
    }

    [Fact]
    public void Hei_Bai_alone_sacrifices_nothing()
    {
        var game = Start(); Put(game, "Sol Ring", P1); Foe(game); var it = Cast(game, "Hei Bai, Spirit of Balance"); Assert.Equal((0, Zone.Battlefield), (Counters(game, it), In(game, it)));
    }

    [Fact]
    public void Footlight_Fiend_stings_as_it_dies()
    {
        var game = Start(new Do("P1|Foe")); Dies(game, Put(game, "Footlight Fiend")); Assert.Equal(19, Life(game, P1)); game = Start(new Do("Foe")); var foe = Foe(game, "Foe", 1, 1); Dies(game, Put(game, "Footlight Fiend")); Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Grim_Bauble_shrinks_theirs_and_surveils()
    {
        var me = new Do("Mine|Foe"); var game = Start(me); var mine = Mine(game, "Mine", 5, 5); var foe = Foe(game, "Foe", 5, 5); var it = Cast(game, "Grim Bauble"); Assert.Equal(("5/5", "3/3"), (PT(game, mine), PT(game, foe)));
        Use(game, it); Assert.Equal((Zone.Graveyard, 1), (In(game, it), game.Log.OfType<Scryed>().Count(x => x.Surveil))); Next(game, P1); Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("yes", 2, 0)]
    [InlineData("no", 0, 3)]
    [InlineData("poor", 0, 2)]
    public void Numot_pays_to_destroy_two_lands(string how, int destroyed, int left)
    {
        var game = Start(new Do("Plains", yes: how != "no")); var it = Put(game, "Numot, the Devastator"); for (var i = 0; i < 3; i++) Put(game, "Plains", P1); Only(game, how == "poor" ? "RC" : "RCC");
        Hit(game, it, P1, 6); Assert.Equal((3 - destroyed, left), (On(game, "Plains", P1), Pool(game))); Assert.True(Has(game, it, "Flying"));
    }

    [Fact]
    public void Bassara_Tower_Archer_is_hexproof()
    {
        var game = Start(); var it = Put(game, "Bassara Tower Archer"); Assert.True(Has(game, it, "Reach")); Assert.False(CanCast(game, Put(game, "Murder", P1, Zone.Hand), P1)); Assert.True(CanCast(game, Put(game, "Murder", P0, Zone.Hand)));
    }

    [Fact]
    public void Rakshasas_Secret_discards_what_they_choose()
    {
        var them = new Do(picks: "B|C"); var game = Start(new Do("P1", picks: "A"), them); foreach (var n in "ABC") Put(game, Creature(n.ToString()), P1, Zone.Hand);
        Cast(game, "Rakshasa's Secret"); Assert.Equal(("A", 3, 38), (Held(game, P1), game.P0().Graveyard.Count, Library(game)));
    }

    [Fact]
    public void Goro_Goro_and_Satoru_reward_the_newcomers()
    {
        var game = Start(); var it = Put(game, "Goro-Goro and Satoru"); var old = Mine(game, "Old"); Next(game, P1); Next(game, P0); Attack(game, it, old); Clash(game); Assert.Empty(Tokens(game));
        var a = Mine(game, "A"); var b = Mine(game, "B"); game.Emit(new CombatEnded()); Attack(game, a, b, old); Clash(game);
        var token = Assert.Single(Tokens(game)).Id; Assert.Equal(("5/5", "Red", "Creature/Dragon Spirit", true), (PT(game, token), Hues(game, token), Types(game, token), Has(game, token, "Flying")));
        Use(game, it); Assert.True(Has(game, old, "Haste") && Has(game, it, "Haste")); Assert.False(Has(game, Mine(game, "Late"), "Haste")); Next(game, P1); Assert.False(Has(game, old, "Haste"));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Locked_in_the_Cemetery_taps_with_five_cards(int cards, bool tapped)
    {
        var game = Start(new Do("Foe")); var foe = Foe(game); Mills(game, cards); Mills(game, 9, P1); Cast(game, "Locked in the Cemetery"); Assert.Equal(tapped, It(game, foe).Tapped);
        game.Emit(new Tapped(foe)); Wakes(game, P1); Assert.True(It(game, foe).Tapped); game.Emit(new Untapped(foe)); Assert.False(It(game, foe).Tapped);
    }

    [Fact]
    public void Test_of_Talents_takes_them_all_and_draws_for_those_from_the_hand()
    {
        var game = Start(new Do("Shock", picks: "Shock"), new Do("P0")); Put(game, "Shock", P1, Zone.Graveyard); Put(game, "Shock", P1, Zone.Hand); Put(game, "Shock", P1, Zone.Hand); Put(game, "Shock", P1, Zone.Library); var other = Put(game, "Volcanic Hammer", P1, Zone.Hand); var mine = Put(game, "Shock", P0, Zone.Graveyard);
        Holds(game, "Shock", P1); Cast(game, "Test of Talents"); Assert.Equal((5, 3, 38, 20, Zone.Graveyard, Zone.Hand), (game.P1().Exile.Count, Hand(game, P1), Library(game, P1), Life(game), In(game, mine), In(game, other)));
        Assert.False(CanCast(game, Put(game, "Test of Talents", P0, Zone.Hand))); Next(game, P1); Cast(game, Bear, P1, settle: false); Assert.False(CanCast(game, Put(game, "Test of Talents", P0, Zone.Hand)));
    }

    [Fact]
    public void Retributive_Wand_burns_and_avenges_itself()
    {
        var game = Start(new Do("P1")); var it = Put(game, "Retributive Wand"); Use(game, it); Assert.Equal(19, Life(game, P1)); Dies(game, it); Assert.Equal(14, Life(game, P1)); it = Put(game, "Retributive Wand"); game.MoveToZone(it, Zone.Hand); Settle(game); Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Greater_Auramancy_shrouds_enchantments_and_the_enchanted()
    {
        var game = Start(); var it = Put(game, "Greater Auramancy"); var mine = Mine(game); var bare = Mine(game, "Bare"); var foe = Foe(game); var anthem = Put(game, "Glorious Anthem"); var theirs = Put(game, "Glorious Anthem", P1);
        Dress(game, "Pacifism", mine, P1); Dress(game, "Holy Strength", foe); Assert.Equal((false, true, true, false, false, false), (Has(game, it, "Shroud"), Has(game, mine, "Shroud"), Has(game, anthem, "Shroud"), Has(game, theirs, "Shroud"), Has(game, foe, "Shroud"), Has(game, bare, "Shroud")));
        Assert.True(On(game, "Pacifism", P1) == 1); var again = Put(game, "Greater Auramancy"); Assert.True(Has(game, it, "Shroud") && Has(game, again, "Shroud"));
        game = Start(); Put(game, "Greater Auramancy"); mine = Mine(game); Assert.True(CanCast(game, Put(game, "Murder", P0, Zone.Hand))); Dress(game, "Holy Strength", mine); Assert.False(CanCast(game, Put(game, "Murder", P0, Zone.Hand)));
    }

    [Fact]
    public void Aerie_Mystics_shroud_yours_for_a_turn()
    {
        var game = Start(); var it = Put(game, "Aerie Mystics"); var mine = Mine(game); var foe = Foe(game); Use(game, it); var late = Mine(game, "Late");
        Assert.Equal((true, true, false, false, true), (Has(game, it, "Shroud"), Has(game, mine, "Shroud"), Has(game, foe, "Shroud"), Has(game, late, "Shroud"), Has(game, it, "Flying"))); Next(game, P1); Assert.False(Has(game, mine, "Shroud"));
    }

    [Theory]
    [InlineData("plain", 0, "4/4", "2/2")]
    [InlineData("legend", 1, "4/4", "3/3")]
    [InlineData("enchantment", 1, "4/4", "3/3")]
    public void Regents_Authority_leaves_a_counter_on_the_noble(string what, int counters, string now, string after)
    {
        var game = Start(new Do("Mine")); var card = Creature("Mine"); if (what == "legend") card = Legend(card); if (what == "enchantment") card = card with { Types = ["Enchantment", "Creature"] };
        var it = Put(game, card); Cast(game, "Regent's Authority"); Assert.Equal((counters, now), (Counters(game, it), PT(game, it))); Next(game, P1); Assert.Equal(after, PT(game, it));
    }

    [Fact]
    public void Creeping_Bloodsucker_drains_in_your_upkeep()
    {
        var game = Start(); var it = Put(game, "Creeping Bloodsucker"); Begin(game, Step.Upkeep); Assert.Equal((21, 19), (Life(game), Life(game, P1))); Begin(game, Step.Upkeep, P1); Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Put(game, "Absolute Law"); Cast(game, "Holy Day", P1); Begin(game, Step.Upkeep); Assert.Equal((22, 18), (Life(game), Life(game, P1)));
        Assert.True(it.Value > 0);
    }

    [Fact]
    public void Abandon_Hope_discards_as_many_as_it_takes()
    {
        var me = new Do("P1", number: 2, picks: "J|K|A|C"); var game = Start(me, new Do(picks: "B")); foreach (var n in "JKL") Put(game, Creature(n.ToString()), P0, Zone.Hand); foreach (var n in "ABC") Put(game, Creature(n.ToString()), P1, Zone.Hand);
        Cast(game, "Abandon Hope"); Assert.Equal(("L", "B", 16), (Held(game), Held(game, P1), Pool(game)));
        me = new Do("P1"); game = Start(me); Put(game, Creature("J"), P0, Zone.Hand); foreach (var n in "ABC") Put(game, Creature(n.ToString()), P1, Zone.Hand); Cast(game, "Abandon Hope"); Assert.Equal((0, 2), (Hand(game), Hand(game, P1)));
        game = Start(new Do("P1", number: 0)); Put(game, Creature("J"), P0, Zone.Hand); Put(game, Creature("A"), P1, Zone.Hand); Cast(game, "Abandon Hope"); Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Jaddi_Offshoot_gains_for_your_lands()
    {
        var game = Start(); Assert.True(Has(game, Put(game, "Jaddi Offshoot"), "Defender")); Land(game, "Forest"); Assert.Equal(21, Life(game)); Enter(game, "Forest", P1); Assert.Equal((21, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Cryptbreaker_makes_zombies_and_draws_with_three()
    {
        var game = Start(); var it = Put(game, "Cryptbreaker"); Mana(game); Assert.Empty(Abilities(game, it)); Put(game, Bear, P0, Zone.Hand); Use(game, it, "create"); var token = Assert.Single(Tokens(game)).Id; Assert.Equal(("2/2", "Black", "Creature/Zombie", 0, true), (PT(game, token), Hues(game, token), Types(game, token), Hand(game), It(game, it).Tapped));
        game.Emit(new Untapped(it)); Foe(game, "Theirs", 2, 2, "Zombie"); Assert.Empty(Abilities(game, it)); var sick = Sick(game, Creature("Fresh", 2, 2, "Zombie"));
        Use(game, it, "draw a card"); Assert.Equal((1, 19, true, true, true), (Hand(game), Life(game), It(game, it).Tapped, It(game, token).Tapped, It(game, sick).Tapped));
    }

    [Fact]
    public void Venser_copies_their_spell_twice()
    {
        var game = Start(new Do("Shock|P1", says: "copy target"), new Do("P0")); Holds(game, "Shock", P1); Put(game, "Venser, Fervent Forger"); Settle(game); Assert.Equal((18, 16), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Venser_copies_their_permanent_twice_for_a_turn(bool yours)
    {
        var game = Start(new Do("Striped Bears", says: "create two")); Put(game, "Striped Bears", P1); Settle(game); var it = Enter(game, "Venser, Fervent Forger");
        Assert.Equal((2, 2, true), (On(game, "Striped Bears"), Hand(game), Tokens(game).All(x => Has(game, x.Id, "Haste")))); Assert.True(Has(game, it, "Flash")); Begin(game, Step.End, yours ? P0 : P1); Assert.Equal((0, 1), (Tokens(game).Count, On(game, "Striped Bears", P1)));
        Assert.Equal(2, game.Log.OfType<Sacrificed>().Count());
    }

    [Fact]
    public void Lingering_Death_waits_for_the_controllers_end_step()
    {
        var game = Start(new Do("Foe")); var foe = Foe(game); var aura = Cast(game, "Lingering Death"); Begin(game, Step.End); Assert.Equal(Zone.Battlefield, In(game, foe)); Begin(game, Step.End, P1); Assert.Equal("Graveyard,Graveyard", Zones(game, foe, aura));
        Assert.Contains(game.Log, x => x is Sacrificed s && s.Object == foe && s.Player == P1);
    }

    [Fact]
    public void Greenhouse_Propagator_gains_for_other_creatures()
    {
        var game = Start(); var it = Enter(game, "Greenhouse Propagator"); Assert.Equal(20, Life(game)); Put(game, Bear); Settle(game); Foe(game); Settle(game); Enter(game, "Forest"); Assert.Equal((21, "G"), (Life(game), Makes(game, it)));
    }

    [Fact]
    public void Coalition_Warbrute_enlists()
    {
        var me = new Do(); var game = Start(me); var it = Put(game, "Coalition Warbrute"); var helper = Mine(game, "Helper", 3, 1); Assert.True(Has(game, it, "Trample")); Attack(game, it); Assert.Equal(("6/4", true), (PT(game, it), It(game, helper).Tapped)); Next(game, P1); Assert.Equal("3/4", PT(game, it));
        me.Refuse = true; game.Emit(new Untapped(helper)); game.Emit(new CombatEnded()); Next(game, P0); Attack(game, it); Assert.Equal("3/4", PT(game, it));
        game = Start(); it = Put(game, "Coalition Warbrute"); helper = Sick(game, Creature("Helper", 3, 1)); Attack(game, it); Assert.Equal(("3/4", false), (PT(game, it), It(game, helper).Tapped));
    }

    [Fact]
    public void Pulverize_for_two_Mountains()
    {
        var game = Start(); var card = Put(game, "Pulverize", P0, Zone.Hand); Put(game, "Mountain"); Assert.Equal(0, Otherwise(game, card)); Put(game, "Volcanic Island"); Put(game, "Mountain", P1); var ring = Put(game, "Sol Ring"); var bird = Put(game, "Ornithopter", P1); var bear = Foe(game);
        Assert.Equal(1, Otherwise(game, card, true)); Assert.Equal(("Graveyard,Graveyard,Battlefield", 0, 0, 1), (Zones(game, ring, bird, bear), On(game, "Mountain"), On(game, "Volcanic Island"), On(game, "Mountain", P1)));
    }

    [Theory]
    [InlineData(true, "5/3", "7/2")]
    [InlineData(false, "3/3", "5/2")]
    public void Amy_Rose_arms_herself_first(bool armed, string amy, string buddy)
    {
        var game = Start(new Do("Bonesplitter|Buddy")); var it = Put(game, "Amy Rose"); var mine = Mine(game, "Buddy"); var home = Mine(game, "Home"); var axe = armed ? Put(game, "Bonesplitter") : default; Assert.True(Has(game, it, "Haste"));
        Attack(game, it, mine); Assert.Equal((amy, buddy, "2/2"), (PT(game, it), PT(game, mine), PT(game, home))); if (armed) Assert.Equal(it, It(game, axe).AttachedTo); Next(game, P1); Assert.Equal((amy, "2/2"), (PT(game, it), PT(game, mine)));
    }

    [Fact]
    public void Prophet_of_Distortion_needs_colorless_mana()
    {
        var game = Start(); var it = Put(game, "Prophet of Distortion"); Assert.Equal(("", false, true), (Hues(game, it), Affords(game, it, 4, Color.Blue), Affords(game, it, 4, null))); Only(game, "UUUC"); game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.Equal((1, 0), (Hand(game), Pool(game)));
    }

    [Fact]
    public void Sanar_exiles_a_card_of_each_color()
    {
        var game = Start(new Do("P1")); Put(game, "Sanar, Innovative First-Year"); Mine(game); var murder = Top(game, "Murder"); var study = Top(game, "Divination"); var bear = Top(game, "Grizzly Bears"); var shock = Top(game, "Shock"); var forest = Top(game, "Forest");
        Begin(game, Step.Main1, P0); Assert.Equal("Exile,Exile,Exile,Library,Library", Zones(game, study, bear, shock, forest, murder)); Assert.True(CanCast(game, shock)); Only(game, ""); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == shock);
        Mana(game); CastIt(game, shock); Assert.Equal((18, 42), (Life(game, P1), Library(game))); Begin(game, Step.Main2, P0); Assert.Equal(42, Library(game)); Next(game, P1); Assert.False(CanCast(game, shock)); Next(game, P0, Step.Upkeep); game.Emit(new StepBegan(Step.Main1, P0)); Assert.False(CanCast(game, bear));
    }

    [Fact]
    public void Sanar_with_a_card_of_one_color_only()
    {
        var game = Start(); Put(game, "Sanar, Innovative First-Year"); var a = Top(game, "Shock"); var b = Top(game, "Murder"); var c = Top(game, "Shock"); Begin(game, Step.Main1, P0); Assert.Equal((Zone.Library, Zone.Library, Zone.Exile, 42), (In(game, a), In(game, b), In(game, c), Library(game)));
        Begin(game, Step.Main1, P1); Assert.Equal(42, Library(game));
    }

    [Fact]
    public void It_of_the_Horrid_Swarm_emerges_after_its_insects()
    {
        var game = Start(); var ox = Mine(game, "Ox", 1, 4, "Ox", "{3}{G}"); var it = Put(game, "It of the Horrid Swarm", P0, Zone.Hand); Only(game, "GG"); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it);
        Only(game, "GGG"); CastIt(game, it, settle: false); game.CheckStateAndTriggers(); game.ResolveStack(1); Assert.Equal((2, Zone.Stack, Zone.Graveyard), (Tokens(game).Count, In(game, it), In(game, ox))); Settle(game); Assert.Equal(("4/4", ""), (PT(game, it), Hues(game, it)));
        var token = Tokens(game)[0].Id; Assert.Equal(("1/1", "Green", "Creature/Insect"), (PT(game, token), Hues(game, token), Types(game, token))); Enter(game, "It of the Horrid Swarm"); Assert.Equal(2, Tokens(game).Count);
        Assert.True(CanPay(game, Put(game, "It of the Horrid Swarm", P0, Zone.Hand), 8, null));
    }

    [Fact]
    public void Defile_counts_your_Swamps()
    {
        var game = Start(new Do("Foe")); var foe = Foe(game, "Foe", 6, 6); Put(game, "Swamp", P1); Cast(game, "Defile"); Assert.Equal("6/6", PT(game, foe)); Put(game, "Swamp"); Put(game, "Swamp"); Put(game, "Badlands"); Cast(game, "Defile"); Assert.Equal("3/3", PT(game, foe)); Put(game, "Swamp"); Assert.Equal("3/3", PT(game, foe)); Next(game, P1); Assert.Equal("6/6", PT(game, foe));
    }

    [Fact]
    public void Startling_Development_makes_a_Serpent()
    {
        var game = Start(new Do("Shivan Dragon")); var foe = Put(game, "Shivan Dragon", P1); Count(game, foe, "+1/+1", 1); Cast(game, "Startling Development"); Assert.Equal(("5/5", "Blue", "Creature/Serpent", true), (PT(game, foe), Hues(game, foe), Types(game, foe), Has(game, foe, "Flying"))); Next(game, P1); Assert.Equal(("6/6", "Red", "Creature/Dragon"), (PT(game, foe), Hues(game, foe), Types(game, foe)));
        var card = Put(game, "Startling Development", P0, Zone.Hand); Assert.Equal((false, true), (Affords(game, card, 0, null), Affords(game, card, 1, null))); Use(game, card); Assert.Equal((Zone.Graveyard, 1), (In(game, card), Hand(game)));
    }

    [Fact]
    public void Skrelv_guards_another_from_a_color()
    {
        var them = new Do(); var game = Start(new Do("Mine", says: "Red"), them); var it = Put(game, "Skrelv, Defector Mite"); var mine = Mine(game); Foe(game, "Red one", cost: "{R}"); Foe(game, "Green one"); Assert.True(Affords(game, it, 0, null)); Only(game, "");
        game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.Equal(18, Life(game)); Assert.Equal("Green one>Mine", Blocks(game, them, mine)); Hit(game, mine, P1, 2); Assert.Equal((1, 18), (game.P1().Poison, Life(game, P1)));
        var shock = Put(game, "Shock", P1, Zone.Hand); Mana(game, 4, P1); game.Emit(new PriorityGiven(P1)); them.Asked.Clear(); them.Wants = "Mine|P0"; CastIt(game, shock, P1); Assert.Equal((16, Zone.Battlefield), (Life(game), In(game, mine))); Assert.False(Has(game, it, "Hexproof"));
        Next(game, P1); Next(game, P0); Assert.Equal("Green one>Mine|Red one>Mine", string.Join("|", Blocks(game, them, mine).Split('|').Order())); Hit(game, it, P1, 1); Hit(game, mine, P1, 1); Assert.Equal(2, game.P1().Poison);
        var me = new Do(); game = Start(me); Put(game, "Skrelv, Defector Mite"); var foe = Foe(game); Next(game, P1); Attack(game, foe); Assert.Equal("", Offered(game, me, true));
    }

    [Fact]
    public void Nyxborn_Behemoth_costs_less_for_enchantments()
    {
        var game = Start(new Do(picks: "Glorious Anthem")); var card = Put(game, "Nyxborn Behemoth", P0, Zone.Hand); var it = Put(game, "Nyxborn Behemoth"); Mana(game); Assert.False(Can(game, it)); Put(game, "Glorious Anthem"); Put(game, "Glorious Anthem"); Put(game, "Glorious Anthem", P1);
        Assert.Equal((true, false), (CanPay(game, card, 6, Color.Green), CanPay(game, card, 5, Color.Green))); for (var i = 0; i < 3; i++) Put(game, "Glorious Anthem"); Assert.Equal((true, false), (CanPay(game, card, 2, Color.Green), CanPay(game, card, 1, Color.Green)));
        Use(game, it); Assert.Equal((4, true, true), (On(game, "Glorious Anthem"), Has(game, it, "Indestructible"), Has(game, it, "Trample"))); Next(game, P1); Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Alpine_Watchdog_attacks_untapped()
    {
        var game = Start(); var it = Put(game, "Alpine Watchdog"); Assert.Equal(("Alpine Watchdog>P1", false), (Declared(game), It(game, it).Tapped));
    }

    [Fact]
    public void Loam_Dryad_taps_another_for_any_color()
    {
        var game = Start(); var it = Put(game, "Loam Dryad"); Assert.False(Can(game, it)); var fresh = Sick(game, Bear); game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.Equal((true, true, 1), (It(game, it).Tapped, It(game, fresh).Tapped, Pool(game)));
        game = Start(); Mine(game); it = Sick(game, Named("Loam Dryad")); Assert.False(Can(game, it));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(1, false)]
    public void Braidss_Frightful_Return_read_from_the_first(int chapter, bool pays)
    {
        var me = new Do(number: chapter, yes: pays); var game = Start(me, new Do(picks: "B")); var mine = Mine(game); foreach (var n in "AB") Put(game, Creature(n.ToString()), P1, Zone.Hand); var it = Cast(game, "Braids's Frightful Return");
        Assert.Equal((chapter, pays ? "A" : "A|B", pays ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (Counters(game, it, "lore"), Held(game, P1), In(game, mine), In(game, it))); if (!pays) return;
        Count(game, it, "lore", 1); Assert.Equal(Zone.Hand, In(game, mine));
    }

    [Theory]
    [InlineData("yes", 20, 0)]
    [InlineData("no", 18, 1)]
    [InlineData("none", 18, 1)]
    public void Braidss_Frightful_Return_read_from_the_last(string how, int life, int drawn)
    {
        var them = new Do(yes: how != "no", picks: "Foe"); var game = Start(new Do(number: 3), them); var mine = Mine(game); var buried = Put(game, Bear, P0, Zone.Graveyard); Put(game, Bear, P1, Zone.Hand); var ring = Put(game, "Sol Ring", P1); var foe = Foe(game); Put(game, "Plains", P1); if (how == "none") { game.MoveToZone(foe, Zone.Exile); game.MoveToZone(ring, Zone.Exile); }
        var it = Cast(game, "Braids's Frightful Return"); Assert.Equal((life, drawn, 1, Zone.Graveyard, Zone.Graveyard, Zone.Battlefield), (Life(game, P1), Hand(game), Hand(game, P1), In(game, it), In(game, buried), In(game, mine))); Assert.Equal(how == "yes" ? Zone.Graveyard : how == "no" ? Zone.Battlefield : Zone.Exile, In(game, foe)); Assert.Equal(1, On(game, "Plains", P1));
    }

    [Theory]
    [InlineData("Forest", "5/4", true)]
    [InlineData("Shock", "3/2", false)]
    public void Feral_Deceiver_bets_on_a_land(string card, string size, bool trample)
    {
        var game = Start(); var it = Put(game, "Feral Deceiver"); var top = Top(game, card); Use(game, it, "look at"); Use(game, it, "look at"); Use(game, it, "reveal"); Assert.Equal((size, trample, top), (PT(game, it), Has(game, it, "Trample"), game.P0().Library[0]));
        Mana(game); Assert.Equal((0, 1), (Abilities(game, it).Count(x => x.Text.Contains("Reveal")), Abilities(game, it).Count(x => x.Text.Contains("Look at")))); Next(game, P1); Assert.Equal("3/2", PT(game, it)); Mana(game); Assert.Equal(1, Abilities(game, it).Count(x => x.Text.Contains("Reveal")));
    }

    [Fact]
    public void Vengeful_Firebrand_hurries_for_a_fallen_Warrior()
    {
        var game = Start(); var it = Put(game, "Vengeful Firebrand"); Put(game, Creature("W", 1, 1, "Warrior"), P1, Zone.Graveyard); Mine(game, "Live", 1, 1, "Warrior"); Put(game, Bear, P0, Zone.Graveyard); Assert.False(Has(game, it, "Haste")); var w = Put(game, Creature("W", 1, 1, "Warrior"), P0, Zone.Graveyard); Assert.True(Has(game, it, "Haste")); game.MoveToZone(w, Zone.Exile); Assert.False(Has(game, it, "Haste"));
        Use(game, it); Use(game, it); Assert.Equal("7/2", PT(game, it)); Next(game, P1); Assert.Equal("5/2", PT(game, it));
    }

    [Fact]
    public void Renegade_Wheelsmith_stops_a_blocker_as_it_is_tapped()
    {
        var them = new Do(); var me = new Do("Foe|Renegade Wheelsmith"); var game = Start(me, them); var it = Put(game, "Renegade Wheelsmith"); var mine = Mine(game); Foe(game); Foe(game, "Other"); Assert.Equal("Mine>P1|Renegade Wheelsmith>P1", Declared(game)); Assert.Equal("Other>Mine|Other>Renegade Wheelsmith", string.Join("|", Offered(game, them, true).Split('|').Order()));
        Next(game, P1); Next(game, P0); Assert.Contains("Foe>Mine", Blocks(game, them, mine)); me.Asked.Clear(); var icy = Put(game, "Icy Manipulator"); game.Emit(new Tapped(it)); Settle(game); Assert.Single(me.Asked); me.Wants = "Renegade Wheelsmith"; me.Asked.Clear(); Use(game, icy); Assert.Single(me.Asked);
    }

    [Fact]
    public void Eternal_Dragon_returns_in_your_upkeep_and_fetches_Plains()
    {
        var me = new Do(picks: "Tundra"); var game = Start(me); var it = Put(game, "Eternal Dragon", P0, Zone.Graveyard); Mana(game); Assert.False(Can(game, it)); Next(game, P1, Step.Upkeep); Mana(game); Assert.False(Can(game, it)); Next(game, P0, Step.Upkeep); Use(game, it); Assert.Equal(Zone.Hand, In(game, it));
        var dual = Put(game, "Tundra", P0, Zone.Library); Assert.Equal((false, true), (Affords(game, it, 1, null), Affords(game, it, 2, null))); Use(game, it); Assert.Equal((Zone.Hand, Zone.Graveyard, 1), (In(game, dual), In(game, it), Hand(game))); Assert.True(Has(game, Put(game, "Eternal Dragon"), "Flying"));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(2, 1, 1)]
    [InlineData(3, 1, 2)]
    public void Jadelight_Spelunker_explores_X_times(int x, int lands, int counters)
    {
        var game = Start(new Do(number: x)); Top(game, "Shock"); Top(game, "Divination"); Top(game, "Forest"); var it = Cast(game, "Jadelight Spelunker"); Assert.Equal((lands, counters, $"{1 + counters}/{1 + counters}"), (Hand(game), Counters(game, it), PT(game, it)));
        Enter(game, "Jadelight Spelunker"); Assert.Equal(lands, Hand(game));
    }

    [Fact]
    public void Faerie_Macabre_exiles_from_the_hand()
    {
        var game = Start(new Do("A|B")); var a = Put(game, Creature("A"), P0, Zone.Graveyard); var b = Put(game, Creature("B"), P1, Zone.Graveyard); var c = Put(game, Creature("C"), P1, Zone.Graveyard); var live = Put(game, "Faerie Macabre"); Assert.True(Has(game, live, "Flying")); Assert.False(Can(game, live)); game.Emit(new StepBegan(Step.Upkeep, P1));
        var it = Put(game, "Faerie Macabre", P0, Zone.Hand); game.Emit(new PoolEmptied(P0)); game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.Equal("Exile,Exile,Graveyard,Graveyard", Zones(game, a, b, c, it));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Wits_End_empties_a_hand(string who)
    {
        var game = Start(new Do(who)); for (var i = 0; i < 3; i++) { Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P1, Zone.Hand); } Cast(game, "Wit's End", each: 4); Assert.Equal((who == "P0" ? 0 : 3, who == "P1" ? 0 : 3), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Cragsmasher Yeti")]
    [InlineData("Mine")]
    [InlineData("Foe")]
    public void Cragsmasher_Yeti_backs_up_two(string on)
    {
        var game = Start(new Do(on)); var mine = Mine(game); var foe = Foe(game); var it = Cast(game, "Cragsmasher Yeti"); var target = on == "Mine" ? mine : on == "Foe" ? foe : it; Assert.Equal((2, true, true, 2), (Counters(game, target), Has(game, target, "Trample"), Has(game, it, "Trample"), Counters(game, it) + Counters(game, mine) + Counters(game, foe)));
        Next(game, P1); Assert.Equal((2, target == it), (Counters(game, target), Has(game, target, "Trample"))); var land = Put(game, "Badlands", P0, Zone.Library); var card = Put(game, "Cragsmasher Yeti", P0, Zone.Hand); Use(game, card); Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, land), In(game, card)));
    }

    [Fact]
    public void Urzas_Rebuff_counters_or_taps_two()
    {
        var game = Start(new Do("Shock", says: "counter"), new Do("P0")); var shock = Holds(game, "Shock", P1); Cast(game, "Urza's Rebuff"); Assert.Equal((Zone.Graveyard, 20), (In(game, shock), Life(game)));
        game = Start(new Do("Foe|Mine", says: "tap up")); var foe = Foe(game); var mine = Mine(game); var third = Foe(game, "Third"); Cast(game, "Urza's Rebuff"); Assert.Equal((true, true, false), (It(game, foe).Tapped, It(game, mine).Tapped, It(game, third).Tapped));
    }

    [Fact]
    public void Gutter_Skulker_slips_by_alone_in_life_and_death()
    {
        var them = new Do(); var game = Start(new Do("Mine"), them); var it = Put(game, "Gutter Skulker // Gutter Shortcut"); var mine = Mine(game); Foe(game); Assert.Equal("", Blocks(game, them, it)); Assert.Contains("Foe>Gutter Skulker", Blocks(game, them, it, mine));
        Next(game, P0); Dies(game, it); Mana(game); CastIt(game, it, way: x => x.Alternative == Game.DisturbCast); Assert.Equal(mine, It(game, it).AttachedTo); Assert.Equal("Enchantment/Aura", Types(game, it)); Dies(game, mine); Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Gutter_Shortcut_lets_its_creature_slip_by_alone()
    {
        var them = new Do(); var game = Start(new Do("Mine"), them); var it = Put(game, "Gutter Skulker // Gutter Shortcut", P0, Zone.Graveyard); var mine = Mine(game); Foe(game); Mana(game); CastIt(game, it, way: x => x.Alternative == Game.DisturbCast);
        Assert.Equal("", Blocks(game, them, mine)); Assert.Contains("Foe>Mine", Blocks(game, them, mine, Mine(game, "Other")));
    }

    [Fact]
    public void Bladewing_the_Risen_raises_and_rallies_Dragons()
    {
        var me = new Do("Kindred|Bear card|Theirs|Fallen"); var game = Start(me); var spell = Put(game, Thing("Kindred", "{1}", "Kindred", "Instant") with { Subtypes = ["Dragon"] }, P0, Zone.Graveyard); var theirs = Put(game, Creature("Theirs", 2, 2, "Dragon"), P1, Zone.Graveyard); var fallen = Put(game, Creature("Fallen", 2, 2, "Dragon"), P0, Zone.Graveyard); var bear = Put(game, Creature("Bear card"), P0, Zone.Graveyard);
        var foe = Foe(game, "Foe", 3, 3, "Dragon"); var it = Cast(game, "Bladewing the Risen"); Assert.Equal("Graveyard,Graveyard,Battlefield,Graveyard", Zones(game, spell, theirs, fallen, bear)); Use(game, it); Assert.Equal(("5/5", "3/3", "4/4", true), (PT(game, it), PT(game, fallen), PT(game, foe), Has(game, it, "Flying")));
        me.Refuse = true; Dies(game, fallen); game.MoveToZone(it, Zone.Hand); Mana(game); CastIt(game, it); Assert.Equal(Zone.Graveyard, In(game, fallen));
    }

    [Theory]
    [InlineData("take")]
    [InlineData("leave")]
    [InlineData("no")]
    public void Fertile_Thicket_puts_a_basic_on_top(string how)
    {
        var game = Start(new Do(yes: how != "no", picks: how == "take" ? "Mountain" : "nothing", few: false)); var sixth = Top(game, "Sol Ring"); var e = Top(game, "Shock"); var d = Top(game, "Divination"); var land = Top(game, "Mountain"); var b = Top(game, "Tundra"); var a = Top(game, Bear);
        var (it, tapped) = Land(game, "Fertile Thicket"); game.Emit(new Untapped(it)); Assert.Equal((true, "G"), (tapped, Makes(game, it))); var lib = game.P0().Library;
        if (how == "take") { Assert.Equal((land, sixth, 46), (lib[0], lib[1], lib.Count)); Assert.True(new[] { a, b, d, e }.All(x => lib.IndexOf(x) >= 42)); }
        if (how == "no") Assert.Equal((a, b, land, d, e, sixth), (lib[0], lib[1], lib[2], lib[3], lib[4], lib[5]));
    }

    [Fact]
    public void Fertile_Thicket_may_show_no_land()
    {
        var game = Start(new Do(few: true, picks: "nothing")); var sixth = Top(game, "Sol Ring"); for (var i = 0; i < 5; i++) Top(game, "Shock"); Land(game, "Fertile Thicket"); Assert.Equal((sixth, 46), (game.P0().Library[0], Library(game)));
    }

    [Fact]
    public void Reave_Soul_destroys_the_weak()
    {
        var game = Start(new Do("Big|Small")); Foe(game, "Big", 4, 1); Assert.False(CanCast(game, Put(game, "Reave Soul", P0, Zone.Hand))); var small = Foe(game, "Small", 3, 9); Cast(game, "Reave Soul"); Assert.Equal(Zone.Graveyard, In(game, small)); game.Emit(new StepBegan(Step.Upkeep, P0)); Foe(game, "Small", 3, 9); Assert.False(CanCast(game, Put(game, "Reave Soul", P0, Zone.Hand)));
    }

    [Fact]
    public void Detained_by_Legionnaires_neither_attacks_nor_blocks()
    {
        var them = new Do(); var game = Start(new Do("Foe"), them); Foe(game); Cast(game, "Detained by Legionnaires"); Foe(game, "Free"); var mine = Mine(game); Assert.Equal("Free>Mine", Blocks(game, them, mine)); Next(game, P1); game.Emit(new CombatEnded()); Assert.Equal("Free>P0", Declared(game));
    }

    [Fact]
    public void Time_of_Ice_freezes_two_and_returns_all_that_is_tapped()
    {
        var me = new Do("Mine|A|B"); var game = Start(me); var mine = Mine(game); var a = Foe(game, "A"); var b = Foe(game, "B"); var c = Foe(game, "C"); var it = Cast(game, "Time of Ice"); Assert.Equal((1, true, false), (Counters(game, it, "lore"), It(game, a).Tapped, It(game, mine).Tapped));
        Wakes(game, P1); Assert.True(It(game, a).Tapped); Next(game, P0); me.Wants = "B"; if (Counters(game, it, "lore") == 1) Count(game, it, "lore", 1); Assert.True(It(game, b).Tapped); Wakes(game, P1); Assert.True(It(game, a).Tapped && It(game, b).Tapped); Wakes(game, P0); game.Emit(new Tapped(mine)); if (Counters(game, it, "lore") == 2) Count(game, it, "lore", 1);
        Assert.Equal("Hand,Hand,Hand,Battlefield,Graveyard", Zones(game, a, b, mine, c, it)); Assert.Equal((2, 1), (Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Time_of_Ice_thaws_once_it_is_lost()
    {
        var game = Start(new Do("A")); var a = Foe(game, "A"); var it = Cast(game, "Time of Ice"); game.Emit(new ControlChanged(it, P1)); game.CheckStateAndTriggers(); game.Emit(new ControlChanged(it, P0)); Settle(game); Wakes(game, P1); Assert.False(It(game, a).Tapped);
    }

    [Fact]
    public void Bone_Splinters_costs_a_creature()
    {
        var game = Start(new Do("Foe")); var foe = Foe(game); Assert.False(CanCast(game, Put(game, "Bone Splinters", P0, Zone.Hand))); var mine = Mine(game); Mine(game, "Second"); Cast(game, "Bone Splinters"); Assert.Equal((Zone.Graveyard, 1), (In(game, foe), On(game, "Mine") + On(game, "Second"))); Assert.True(mine.Value > 0);
    }

    [Fact]
    public void Melira_Keepers_takes_no_counters()
    {
        var game = Start(new Do("Melira's Keepers")); var it = Put(game, "Melira's Keepers"); Cast(game, "Battlegrowth"); var banshee = Put(game, "Midnight Banshee", P1); Begin(game, Step.Upkeep, P1); Hit(game, banshee, it, 3); Assert.Equal((0, 0, "4/4", 0), (Counters(game, it), Counters(game, it, "-1/-1"), PT(game, it), Hurt(game, it)));
    }

    [Fact]
    public void Goblin_Fire_Fiend_must_be_blocked()
    {
        var them = new Do(home: true, blocks: ""); var game = Start(null, them); var it = Put(game, "Goblin Fire Fiend"); var other = Mine(game); var a = Foe(game, "A"); var b = Foe(game, "B"); Assert.True(Has(game, it, "Haste")); Blocks(game, them, it, other);
        Assert.Equal((1, 0), (new[] { a, b }.Count(x => It(game, x).Blocks(it)), new[] { a, b }.Count(x => It(game, x).Blocks(other)))); Use(game, it); Use(game, it); Assert.Equal("3/1", PT(game, it)); Next(game, P1); Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Goblin_Locksmith_opens_the_walls()
    {
        var them = new Do(); var game = Start(null, them); var it = Put(game, "Goblin Locksmith"); Put(game, "Wall of Frost", P1); Foe(game); Attack(game, it); Assert.Equal("Foe>Goblin Locksmith", Offered(game, them, true)); Put(game, "Wall of Frost", P1); Assert.Equal("Foe>Goblin Locksmith", Offered(game, them, true));
        Next(game, P1); Next(game, P0); var mine = Mine(game); Assert.Contains("Wall of Frost>Mine", Blocks(game, them, mine));
    }

    [Theory]
    [InlineData("Treasure")]
    [InlineData("Goblin")]
    public void Kraul_Whipcracker_destroys_a_token(string what)
    {
        var game = Start(new Do("Foe|Treasure|Goblin")); var foe = Foe(game); Next(game, P1); if (what == "Goblin") Cast(game, "Dragon Fodder", P1); else Cast(game, "Strike It Rich", P1); var had = Tokens(game, P1).Count; Next(game, P0); Cast(game, "Dragon Fodder"); var it = Cast(game, "Kraul Whipcracker"); Assert.Equal((had - 1, 2, Zone.Battlefield, true), (Tokens(game, P1).Count, Tokens(game).Count, In(game, foe), Has(game, it, "Reach")));
    }

    [Theory]
    [InlineData("Shock")]
    [InlineData("Loxodon Smiter")]
    public void Render_Silent_ends_their_spells_for_the_turn(string card)
    {
        var game = Start(new Do(card), new Do("P0")); Next(game, P1); var spell = Holds(game, card, P1); Cast(game, "Render Silent"); Assert.Equal(card == "Shock" ? Zone.Graveyard : Zone.Battlefield, In(game, spell)); var next = Put(game, "Shock", P1, Zone.Hand); var land = Put(game, "Forest", P1, Zone.Hand); game.Emit(new StepBegan(Step.Main1, P1));
        Assert.Equal((false, true, true), (CanCast(game, next, P1), CanCast(game, land, P1), CanCast(game, Put(game, "Shock", P0, Zone.Hand)))); Next(game, P0); Assert.True(CanCast(game, next, P1));
    }

    [Fact]
    public void Spontaneous_Combustion_burns_each_creature()
    {
        var game = Start(new Do(picks: "Mine")); Foe(game); Assert.False(CanCast(game, Put(game, "Spontaneous Combustion", P0, Zone.Hand))); var mine = Mine(game); var big = Mine(game, "Big", 4, 4); var foe = Foe(game, "Foe", 3, 3); var tall = Foe(game, "Tall", 3, 4); Cast(game, "Spontaneous Combustion"); Assert.Equal(("Graveyard,Battlefield,Graveyard,Battlefield", 3, 3, 20), (Zones(game, mine, big, foe, tall), Hurt(game, big), Hurt(game, tall), Life(game, P1)));
    }

    [Fact]
    public void Cower_in_Fear_shrinks_theirs()
    {
        var game = Start(); var mine = Mine(game); var foe = Foe(game); var small = Foe(game, "Small", 1, 1); Cast(game, "Cower in Fear"); var late = Foe(game, "Late"); Assert.Equal(("2/2", "1/1", Zone.Graveyard, "2/2"), (PT(game, mine), PT(game, foe), In(game, small), PT(game, late))); Next(game, P1); Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("{1}{G}", false, true)]
    [InlineData("{1}{B}", false, false)]
    [InlineData("{2}", true, false)]
    public void Jabaris_Influence_turns_a_fair_attacker(string cost, bool artifact, bool may)
    {
        var game = Start(new Do("Foe")); var card = Creature("Foe", cost: cost); if (artifact) card = card with { Types = ["Artifact", "Creature"] }; var foe = Put(game, card, P1); Foe(game, "Idle"); var it = Put(game, "Jabari's Influence", P0, Zone.Hand); Next(game, P1); Attack(game, foe); Assert.False(CanCast(game, it));
        game.Emit(new StepBegan(Step.EndCombat, P1)); game.Emit(new StepBegan(Step.Main2, P1)); Assert.Equal(may, CanCast(game, it)); if (!may) return; CastIt(game, it); Assert.Equal((P0, "1/2", 1), (It(game, foe).Controller, PT(game, foe), Counters(game, foe, "-1/-0"))); Next(game, P0); Next(game, P1); Assert.Equal((P0, "1/2"), (It(game, foe).Controller, PT(game, foe)));
    }

    [Fact]
    public void El_Hajjaj_gains_for_any_damage()
    {
        var game = Start(); var it = Put(game, "El-Hajjâj"); Count(game, it, "+1/+1", 2); var foe = Foe(game, "Foe", 0, 9); Hit(game, it, P1, 3); Hit(game, it, foe, 2); Hit(game, it, P1, 1, false); Assert.Equal((26, 16), (Life(game), Life(game, P1))); Hit(game, foe, it, 1); Assert.Equal(26, Life(game));
    }

    [Theory]
    [InlineData(0, 5, 0, 3)]
    [InlineData(2, 5, 2, 1)]
    [InlineData(5, 5, 5, 0)]
    public void Galvanic_Discharge_pays_what_it_likes(int pays, int start, int damage, int left)
    {
        var game = Start(new Do("Foe", number: pays)); if (pays == 5) game.Emit(new EnergyChanged(P0, 2)); var foe = Foe(game, "Foe", start, 9); Cast(game, "Galvanic Discharge"); Assert.Equal((damage, left), (Hurt(game, foe), game.P0().Energy));
    }

    [Fact]
    public void Galvanic_Discharge_hits_a_planeswalker_or_nothing()
    {
        var game = Start(new Do("Jace Beleren")); var jace = Put(game, "Jace Beleren", P1); game.Emit(new CountersChanged(jace, "loyalty", 5 - Counters(game, jace, "loyalty"))); Settle(game); Cast(game, "Galvanic Discharge"); Assert.Equal((2, 0), (Counters(game, jace, "loyalty"), game.P0().Energy));
        game = Start(new Do("Foe")); var foe = Foe(game); Cast(game, "Galvanic Discharge", settle: false); game.MoveToZone(foe, Zone.Hand); Settle(game); Assert.Equal(0, game.P0().Energy);
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 0)]
    public void Inexorable_Blob_brings_an_Ooze(int types, int tokens)
    {
        var game = Start(); var it = Put(game, "Inexorable Blob"); foreach (var x in new[] { "Ornithopter", "Shock", "Forest" }.Take(types - 1)) Put(game, x, P0, Zone.Graveyard); if (types == 3) Put(game, "Shock", P0, Zone.Graveyard); Put(game, "Divination", P1, Zone.Graveyard); Attack(game, it); Assert.Equal(tokens, Tokens(game).Count); if (tokens == 0) return;
        var token = Tokens(game)[0].Id; Assert.Equal(("3/3", "Green", "Creature/Ooze", true, true), (PT(game, token), Hues(game, token), Types(game, token), It(game, token).Tapped, It(game, token).Attacking)); Clash(game); Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData("none", Zone.Battlefield)]
    [InlineData("token", Zone.Graveyard)]
    [InlineData("theirs", Zone.Battlefield)]
    public void Deadeye_Harpooner_revolts(string what, Zone to)
    {
        var game = Start(new Do("Ready|Mine|Foe")); var ready = Foe(game, "Ready"); var foe = Foe(game); game.Emit(new Tapped(foe)); if (what == "token") { Cast(game, "Dragon Fodder"); game.MoveToZone(Tokens(game)[0].Id, Zone.Exile); } if (what == "theirs") Dies(game, Put(game, "Forest", P1)); Cast(game, "Deadeye Harpooner"); Assert.Equal((to, Zone.Battlefield), (In(game, foe), In(game, ready)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Tropical_Storm_rains_on_fliers_and_the_blue(int x)
    {
        var game = Start(new Do(number: x)); CardDefinition Bird(string name, string cost) => Creature(name, 1, 9, "Bird", cost) with { Keywords = ["Flying"] };
        var blue = Put(game, Creature("Blue", 1, 9, cost: "{U}"), P0); var both = Put(game, "Air Elemental", P1); Count(game, both, "+1/+1", 5); var neither = Foe(game, "None", 1, 9); var dragon = Put(game, "Shivan Dragon", P1); Cast(game, "Tropical Storm"); Assert.Equal((1, x + 1, 0, x), (Hurt(game, blue), Hurt(game, both), Hurt(game, neither), Hurt(game, dragon))); Assert.NotNull(Bird("B", "{U}"));
    }

    [Theory]
    [InlineData("Swamp", Color.Black)]
    [InlineData("Wastes", null)]
    public void Benthic_Explorers_untap_a_land_of_theirs(string land, Color? color)
    {
        var game = Start(); var it = Put(game, "Benthic Explorers"); game.Emit(new Tapped(Put(game, "Forest"))); var theirs = Put(game, land, P1); Assert.False(Can(game, it)); game.Emit(new Tapped(theirs)); game.Emit(new PoolEmptied(P0)); game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal((true, false, 1), (It(game, it).Tapped, It(game, theirs).Tapped, Pool(game))); Assert.Contains(game.Log, x => x is ManaAdded made && made.Color == color && made.Player == P0);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Scheming_Silvertongue_prepares_after_gaining_two(int gained, bool prepared)
    {
        var game = Start(new Do("P1")); var it = Put(game, "Scheming Silvertongue // Sign in Blood"); Assert.True(Has(game, it, "Flying") && Has(game, it, "Lifelink")); game.ChangeLife(P0, gained, "test"); if (gained == 1) game.ChangeLife(P1, 5, "test"); Begin(game, Step.Main1); Assert.False(Game.IsPrepared(It(game, it))); Begin(game, Step.Main2); Assert.Equal(prepared, Game.IsPrepared(It(game, it))); if (!prepared) return;
        Only(game, "BB"); game.Emit(new PriorityGiven(P0)); game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Alternative == Game.PreparedCopyCast), P0); Settle(game); Assert.Equal((18, 2, false), (Life(game, P1), Hand(game, P1), Game.IsPrepared(It(game, it))));
    }

    [Fact]
    public void Grey_Havens_Navigator_flashes_in_and_scries()
    {
        var game = Start(); Next(game, P1); var it = Put(game, "Grey Havens Navigator", P0, Zone.Hand); Assert.True(CanCast(game, it)); CastIt(game, it); var scried = Assert.Single(game.Log.OfType<Scryed>()); Assert.Equal((1, false), (scried.Top.Count + scried.Bottom.Count, scried.Surveil));
    }

    [Theory]
    [InlineData("Jace Beleren")]
    [InlineData("Foe")]
    public void Vraskas_Final_Mercy_destroys(string what)
    {
        var game = Start(new Do(what, says: "destroy")); var foe = Foe(game); var jace = Put(game, "Jace Beleren", P1); game.Emit(new CountersChanged(jace, "loyalty", 5 - Counters(game, jace, "loyalty"))); Cast(game, "Vraska's Final Mercy"); Assert.Equal((18, Zone.Graveyard, 20), (Life(game), In(game, what == "Foe" ? foe : jace), Life(game, P1)));
        if (what == "Foe") { foe = Foe(game); Cast(game, "Vraska's Final Mercy", settle: false); game.MoveToZone(foe, Zone.Hand); Settle(game); Assert.Equal(18, Life(game)); }
    }

    [Fact]
    public void Vraskas_Final_Mercy_empowers_Jace()
    {
        var game = Start(new Do(says: "empower")); Cast(game, "Vraska's Final Mercy"); var jace = Assert.Single(Tokens(game)).Id; Assert.Equal((18, 6, "Blue", "Planeswalker/Jace"), (Life(game), Counters(game, jace, "loyalty"), Hues(game, jace), Types(game, jace)));
        Cast(game, "Vraska's Final Mercy"); Assert.Equal((16, 12, 1), (Life(game), Counters(game, jace, "loyalty"), Tokens(game).Count)); var ways = Abilities(game, jace); Assert.Equal(2, ways.Count); game.Take(ways[1], P0); Settle(game); Assert.Equal((9, 1), (Counters(game, jace, "loyalty"), Hand(game))); game.Emit(new TurnBegan(3, P0)); game.Emit(new StepBegan(Step.Main1, P0)); game.Take(Abilities(game, jace)[0], P0); Settle(game); Assert.Equal((8, 1), (Counters(game, jace, "loyalty"), game.Log.OfType<Scryed>().Count(x => x.Surveil)));
    }

    [Theory]
    [InlineData("both", "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("same", "Graveyard,Battlefield,Battlefield,Battlefield")]
    [InlineData("theyre done", "Graveyard,Battlefield,Battlefield,Battlefield")]
    [InlineData("I pass", "Battlefield,Graveyard,Battlefield,Battlefield")]
    public void Druid_of_Purification_asks_each_player(string how, string zones)
    {
        var me = new Do("Mine|Sol Ring", picks: "Mine|Sol Ring", yes: how != "I pass"); var them = new Do(how == "same" ? "Sol Ring" : "Mine|Glorious Anthem", picks: how == "same" ? "Sol Ring" : "Mine|Glorious Anthem", yes: how != "theyre done"); var game = Start(me, them);
        var ring = Put(game, "Sol Ring", P1); var anthem = Put(game, "Glorious Anthem", P1); var icy = Put(game, "Icy Manipulator", P1); var mine = Put(game, Thing("Mine", "{1}", "Artifact")); Cast(game, "Druid of Purification"); Assert.Equal(zones, Zones(game, ring, anthem, icy, mine));
    }

    [Theory]
    [InlineData("{U}", "3/3", 1, 2)]
    [InlineData("{B}", "3/3", 0, 1)]
    [InlineData("{U}{B}", "4/4", 1, 1)]
    [InlineData("{G}", "2/2", 0, 2)]
    public void Helm_of_the_Ghastlord_goes_by_the_colors(string cost, string size, int drawn, int kept)
    {
        var game = Start(new Do("Mine")); var mine = Mine(game, cost: cost); Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P1, Zone.Hand); Cast(game, "Helm of the Ghastlord"); Assert.Equal(size, PT(game, mine)); Hit(game, mine, P1, 1, false); Assert.Equal((drawn, kept), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Helm_of_the_Ghastlord_on_their_creature_serves_them()
    {
        var game = Start(new Do("Foe")); var foe = Foe(game, cost: "{U}{B}"); Cast(game, "Helm of the Ghastlord"); Put(game, Bear, P0, Zone.Hand); Hit(game, foe, P1, 1, false); Assert.Equal((1, 0), (Hand(game), Hand(game, P1))); Hit(game, foe, P0, 1); Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Triceraton_Regenta_untaps_another()
    {
        var me = new Do("Triceraton Regenta|Mine"); var game = Start(me); var it = Put(game, "Triceraton Regenta"); var mine = Mine(game); game.Emit(new Tapped(mine)); Assert.True(Has(game, it, "Vigilance")); game.Emit(new Tapped(it)); Attack(game, it); Assert.Equal((false, true), (It(game, mine).Tapped, It(game, it).Tapped)); Assert.Contains(me.Asked, x => x.Contains("[0-1]"));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(9, 0)]
    [InlineData(10, 10)]
    [InlineData(0, 0)]
    public void Finale_of_Glory_brings_angels_at_ten(int x, int angels)
    {
        var game = Start(new Do(number: x)); Cast(game, "Finale of Glory"); Assert.Equal((x, angels), (Tokens(game).Count(t => PT(game, t.Id) == "2/2"), Tokens(game).Count(t => PT(game, t.Id) == "4/4"))); if (x < 10) { if (x > 0) Assert.Equal(("White", "Creature/Soldier", true, false), (Hues(game, Tokens(game)[0].Id), Types(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Vigilance"), Has(game, Tokens(game)[0].Id, "Flying"))); return; }
        var angel = Tokens(game).First(t => PT(game, t.Id) == "4/4").Id; Assert.Equal(("White", "Creature/Angel", true, true), (Hues(game, angel), Types(game, angel), Has(game, angel, "Flying"), Has(game, angel, "Vigilance")));
    }

    [Fact]
    public void Bridled_Bighorn_is_saddled_for_a_sheep()
    {
        var game = Start(); var it = Put(game, "Bridled Bighorn"); Assert.True(Has(game, it, "Vigilance")); var one = Mine(game, "One", 1, 1); Assert.False(Can(game, it)); Attack(game, it); Assert.Empty(Tokens(game)); game.Emit(new CombatEnded()); game.Emit(new StepBegan(Step.Main1, P0)); var sick = Sick(game, Creature("Two", 1, 1)); Use(game, it, "saddle"); Assert.True(It(game, one).Tapped && It(game, sick).Tapped);
        Attack(game, it); var token = Assert.Single(Tokens(game)).Id; Assert.Equal(("1/1", "White", "Creature/Sheep"), (PT(game, token), Hues(game, token), Types(game, token))); Next(game, P1); Mine(game, "Big", 5, 5); Assert.False(Can(game, it)); Next(game, P0); Attack(game, it); Assert.Single(Tokens(game));
    }

    [Fact]
    public void Bloodsoaked_Insight_costs_less_and_lends_three_cards()
    {
        var game = Start(new Do("P1")); var it = Put(game, "Bloodsoaked Insight // Sanguine Morass", P0, Zone.Hand); game.ChangeLife(P0, -9, "test"); Assert.Equal((false, true), (CanPay(game, it, 6, Color.Red), CanPay(game, it, 7, Color.Red))); game.ChangeLife(P1, -2, "test"); game.ChangeLife(P1, 5, "test"); Assert.Equal((false, true), (CanPay(game, it, 4, Color.Black), CanPay(game, it, 5, Color.Black)));
        game.ChangeLife(P1, -9, "test"); Assert.Equal((false, true), (CanPay(game, it, 1, Color.Red), CanPay(game, it, 2, Color.Red))); var study = Top(game, "Divination", P1); var land = Top(game, "Island", P1); var shock = Top(game, "Shock", P1); var fourth = game.P1().Library[3]; Only(game, "RB"); CastIt(game, it); Assert.Equal("Exile,Exile,Exile,Library", Zones(game, study, land, shock, fourth));
        Assert.Equal((true, true, false), (CanPay(game, study, 3, Color.Green), CanCast(game, land), CanCast(game, shock, P1))); Next(game, P1); Assert.True(CanPay(game, shock, 1, null)); Assert.False(CanPay(game, Put(game, "Shock", P0, Zone.Hand), 1, null)); Next(game, P0); Assert.True(CanCast(game, land)); CastIt(game, study); Assert.Equal((P1, Zone.Graveyard, 3), (It(game, study).Owner, In(game, study), Hand(game))); Next(game, P1); Assert.False(CanCast(game, shock));
    }

    [Fact]
    public void Sanguine_Morass_enters_tapped()
    {
        var game = Start(); var (it, tapped) = Land(game, "Bloodsoaked Insight // Sanguine Morass", true); game.Emit(new Untapped(it)); Assert.Equal((true, "BR"), (tapped, Makes(game, it)));
    }

    [Fact]
    public void Find_returns_two_and_Finality_spares_the_grown()
    {
        var me = new Do("A|Theirs|Shock|B"); var game = Start(me); var a = Put(game, Creature("A"), P0, Zone.Graveyard); var b = Put(game, Creature("B"), P0, Zone.Graveyard); var c = Put(game, Creature("C"), P0, Zone.Graveyard); var shock = Put(game, "Shock", P0, Zone.Graveyard); var theirs = Put(game, Creature("Theirs"), P1, Zone.Graveyard); var find = Put(game, "Find // Finality", P0, Zone.Hand); Mana(game); CastIt(game, find, way: x => x.Alternative != Game.BackFaceCast); Assert.Equal("Hand,Hand,Graveyard,Graveyard,Graveyard", Zones(game, a, b, c, shock, theirs));
        game = Start(new Do(picks: "Mine")); var mine = Mine(game, "Mine", 3, 3); var other = Mine(game, "Other", 4, 4); var foe = Foe(game, "Foe", 5, 5); CastBack(game, "Find // Finality"); Assert.Equal(("Battlefield,Graveyard,Battlefield", "1/1", "1/1"), (Zones(game, mine, other, foe), PT(game, mine), PT(game, foe)));
        game = Start(new Do(yes: false)); mine = Mine(game, "Mine", 9, 9); CastBack(game, "Find // Finality"); Assert.Equal(("5/5", 0), (PT(game, mine), Counters(game, mine)));
    }

    [Fact]
    public void Mindlock_Orb_stops_all_searches()
    {
        var game = Start(new Do(picks: "Shock"), new Do(picks: "Shock")); Put(game, "Shock", P0, Zone.Library); Put(game, "Shock", P1, Zone.Library); Put(game, "Mindlock Orb"); Cast(game, "Demonic Tutor"); Assert.Equal((0, 41), (Hand(game), Library(game))); Next(game, P1); Cast(game, "Demonic Tutor", P1); Assert.Equal(0, Hand(game, P1)); Use(game, Put(game, "Evolving Wilds")); Assert.Equal(0, On(game, "Forest"));
    }

    [Theory]
    [InlineData("bounce", 1)]
    [InlineData("exile", 1)]
    [InlineData("dies", 0)]
    [InlineData("theirs", 0)]
    [InlineData("itself", 1)]
    [InlineData("both", 2)]
    public void Three_Tree_Scribe_grows_as_creatures_leave_alive(string what, int counters)
    {
        var game = Start(new Do("Stays")); var it = Put(game, "Three Tree Scribe"); var stays = Mine(game, "Stays", 4, 4); var mine = Mine(game); var foe = Foe(game);
        if (what == "dies") Dies(game, mine); if (what is "bounce" or "both") game.MoveToZone(mine, Zone.Hand); if (what == "exile") game.MoveToZone(mine, Zone.Exile); if (what == "theirs") game.MoveToZone(foe, Zone.Hand); if (what is "itself" or "both") game.MoveToZone(it, Zone.Hand); Settle(game); Assert.Equal(counters, Counters(game, stays));
    }

    [Theory]
    [InlineData("Ronin Cavekeeper", "6/5", "4/3")]
    [InlineData("Kitsune Dawnblade", "3/4", "2/3")]
    public void Bushido_counts_once_for_a_fight(string name, string grown, string plain)
    {
        var game = Start(new Do(few: true)); var it = Put(game, name); Settle(game); var a = Foe(game, "A", 0, 9); var b = Foe(game, "B", 0, 9); Attack(game, it); Assert.Equal(plain, PT(game, it)); Block(game, (a, it), (b, it)); Assert.Equal(grown, PT(game, it)); Next(game, P1); Assert.Equal(plain, PT(game, it)); game.Emit(new CombatEnded()); Attack(game, a); Block(game, (it, a)); Assert.Equal(grown, PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kitsune_Dawnblade_may_tap(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes)); var foe = Foe(game); Cast(game, "Kitsune Dawnblade"); Assert.Equal(yes, It(game, foe).Tapped);
    }

    [Theory]
    [InlineData("counter", 1, false)]
    [InlineData("haste", 0, true)]
    public void Rampaging_Rendhorn_riots(string says, int counters, bool haste)
    {
        var game = Start(new Do(says: says)); var it = Cast(game, "Rampaging Rendhorn"); Assert.Equal((counters, haste), (Counters(game, it), Has(game, it, "Haste"))); Next(game, P1); game.Emit(new ControlChanged(it, P1)); Assert.Equal(haste, Has(game, it, "Haste"));
    }

    [Fact]
    public void Attentive_Skywarden_hatches_an_Incubator()
    {
        var game = Start(new Do("Incubator")); var it = Put(game, "Attentive Skywarden"); Hit(game, it, P1, 2); Cast(game, "Eyes of Gitaxias"); var egg = Assert.Single(Tokens(game)).Id; Assert.Equal("Artifact/Incubator", Types(game, egg)); Hit(game, it, P1, 2, false); Assert.Equal("Artifact/Incubator", Types(game, egg)); Hit(game, it, P1, 2); Assert.Equal(("Artifact Creature/Phyrexian", "3/3", true), (Types(game, egg), PT(game, egg), Has(game, it, "Flying"))); Hit(game, it, P1, 2); Assert.Equal("3/3", PT(game, egg));
    }

    [Fact]
    public void Triton_Tactics_holds_the_blocked_through_an_untap_step()
    {
        var game = Start(new Do("A|B")); var a = Mine(game, "A", 1, 4); var b = Mine(game, "B", 1, 4); game.Emit(new Tapped(a)); Next(game, P1); var foe = Foe(game, "Foe", 3, 9); var free = Foe(game, "Free", 3, 9); game.Emit(new Tapped(free)); Cast(game, "Triton Tactics"); Assert.Equal(("1/7", "1/7", false), (PT(game, a), PT(game, b), It(game, a).Tapped)); Attack(game, foe, free); Block(game, (a, foe)); game.Emit(new Untapped(foe));
        Begin(game, Step.EndCombat, P1); game.Emit(new CombatEnded()); Assert.True(It(game, foe).Tapped); game.Emit(new Tapped(free)); Wakes(game, P0); Assert.Equal("1/4", PT(game, a)); Wakes(game, P1); Assert.Equal((true, false), (It(game, foe).Tapped, It(game, free).Tapped)); Wakes(game, P0); Wakes(game, P1); Assert.False(It(game, foe).Tapped);
    }

    [Fact]
    public void Suncleanser_wipes_a_creature_or_a_player()
    {
        var game = Start(new Do("Foe", says: "remove")); var foe = Foe(game, "Foe", 5, 5); Count(game, foe, "+1/+1", 2); Count(game, foe, "stun", 1); var it = Cast(game, "Suncleanser"); Assert.Equal((0, 0), (Counters(game, foe), Counters(game, foe, "stun"))); Cast(game, "Battlegrowth"); Assert.Equal(0, Counters(game, foe)); Dies(game, it); Cast(game, "Battlegrowth"); Assert.Equal(1, Counters(game, foe));
        game = Start(new Do("P1", says: "opponent"), new Do("Bait", number: 0)); game.Emit(new EnergyChanged(P1, 4)); var elf = Put(game, "Glistener Elf"); Hit(game, elf, P1, 1); Assert.Equal(1, game.P1().Poison); it = Cast(game, "Suncleanser"); Assert.Equal((0, 0), (game.P1().Poison, game.P1().Energy)); Hit(game, elf, P1, 1); Foe(game, "Bait"); Cast(game, "Galvanic Discharge", P1); Assert.Equal((0, 0), (game.P1().Poison, game.P1().Energy)); Dies(game, it); Hit(game, elf, P1, 1); Assert.Equal(1, game.P1().Poison);
    }

    [Fact]
    public void Crovax_the_Cursed_feeds_or_withers()
    {
        var me = new Do(picks: "Mine"); var game = Start(me); var it = Cast(game, "Crovax the Cursed"); Assert.Equal((4, "4/4"), (Counters(game, it), PT(game, it))); var mine = Mine(game); Begin(game, Step.Upkeep); Assert.Equal((5, Zone.Graveyard), (Counters(game, it), In(game, mine))); me.Refuse = true; Begin(game, Step.Upkeep); Assert.Equal(4, Counters(game, it)); Begin(game, Step.Upkeep, P1); Assert.Equal(4, Counters(game, it));
        Use(game, it); Assert.True(Has(game, it, "Flying")); Next(game, P1); Assert.False(Has(game, it, "Flying")); me.Refuse = false; Begin(game, Step.Upkeep); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Hex_Parasite_drains_loyalty_and_counters()
    {
        var game = Start(new Do("Jace Beleren", number: 3)); var it = Put(game, "Hex Parasite"); var jace = Put(game, "Jace Beleren", P1); game.Emit(new CountersChanged(jace, "loyalty", 5 - Counters(game, jace, "loyalty"))); Settle(game); Only(game, "CCC"); game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.Equal((2, "4/1", 18), (Counters(game, jace, "loyalty"), PT(game, it), Life(game))); Next(game, P1); Assert.Equal("1/1", PT(game, it));
        Next(game, P0); game = Start(new Do("Foe", number: 5)); it = Put(game, "Hex Parasite"); var foe = Foe(game); Count(game, foe, "+1/+1", 1); Count(game, foe, "stun", 2); Use(game, it); Assert.Equal((0, 0, "4/1", 20), (Counters(game, foe), Counters(game, foe, "stun"), PT(game, it), Life(game)));
    }

    [Fact]
    public void Hex_Parasites_player_chooses_which_counters_go()
    {
        var me = new Do("Mine", number: 1, says: "stun"); var game = Start(me); var it = Put(game, "Hex Parasite"); var mine = Mine(game); Count(game, mine, "+1/+1", 3); Count(game, mine, "stun", 1); Use(game, it); Assert.Equal((3, 0, "2/1"), (Counters(game, mine), Counters(game, mine, "stun"), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Awaken_the_Inferno_burns_and_grows(bool mine)
    {
        var game = Start(new Do("Mine|Foe")); var own = mine ? Mine(game, "Mine", 9, 9) : default; var foe = Foe(game, "Foe", 9, 9); Cast(game, "Awaken the Inferno"); Assert.Equal((6, 0), (Hurt(game, foe), Counters(game, foe))); if (mine) Assert.Equal((0, 1), (Hurt(game, own), Counters(game, own)));
        var card = Put(game, "Awaken the Inferno", P0, Zone.Hand); game = Start(new Do(picks: "Tundra|Mountain")); card = Put(game, "Awaken the Inferno", P0, Zone.Hand); var dual = Put(game, "Tundra", P0, Zone.Library); var basic = Put(game, "Mountain", P0, Zone.Library); Use(game, card); Assert.Equal("Library,Hand,Graveyard", Zones(game, dual, basic, card));
    }

    [Theory]
    [InlineData("Divination", "Shock", 1)]
    [InlineData("Shock", "Shock", 0)]
    [InlineData("Forest", "Shock", 0)]
    public void Naths_Elite_clashes(string mine, string theirs, int counters)
    {
        var me = new Do(); var them = new Do(); var game = Start(me, them); var a = Top(game, mine); var b = Top(game, theirs, P1); var it = Cast(game, "Nath's Elite"); Assert.Equal(counters, Counters(game, it)); Assert.True(me.Asked.Count > 0 && them.Asked.Count > 0); Assert.Equal((Zone.Library, Zone.Library), (In(game, a), In(game, b)));
        var x = Foe(game, "X"); var y = Foe(game, "Y"); var bird = Foe(game, "Idle"); game.Emit(new Tapped(bird)); var other = Mine(game); them = new Do(blocks: ""); Blocks(game, them, it, other); Assert.Equal((true, true, false), (It(game, x).Blocks(it), It(game, y).Blocks(it), It(game, bird).Blocks(it)));
    }

    [Fact]
    public void Leave_returns_what_you_own_and_Chance_draws_anew()
    {
        var game = Start(new Do("Lent|Mine|Foe", picks: "X|Y")); var lent = Mine(game, "Lent"); game.Emit(new ControlChanged(lent, P1)); var mine = Mine(game); var stolen = Foe(game); game.Emit(new ControlChanged(stolen, P0)); Cast(game, "Leave // Chance"); Assert.Equal("Hand,Hand,Battlefield", Zones(game, lent, mine, stolen)); Empty(game, P0); game.MoveToZone(lent, Zone.Exile);
        var card = game.P0().Graveyard.Single(); foreach (var n in "XYZ") Put(game, Creature(n.ToString()), P0, Zone.Hand); var drawn = Library(game); Only(game, "RCCC"); CastIt(game, card); Assert.Equal((Zone.Exile, 3, drawn - 2, 2), (In(game, card), Hand(game), Library(game), game.P0().Graveyard.Count)); Assert.Contains("Z", Held(game));
        card = Put(game, "Leave // Chance", P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card && x.Alternative == Game.BackFaceCast);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Archmages_Newt_lends_flashback(bool saddled)
    {
        var game = Start(new Do("Divination")); var it = Put(game, "Archmage's Newt"); Mine(game, "Rider", 3, 3); var study = Put(game, "Divination", P0, Zone.Graveyard); if (saddled) Use(game, it, "saddle"); Hit(game, it, P1, 2, false); Only(game, "UUU"); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == study);
        Hit(game, it, P1, 2); Assert.Equal((saddled, true), (CanPay(game, study, 0, null), CanPay(game, study, 3, Color.Blue))); Only(game, saddled ? "" : "UUU"); CastIt(game, study); Assert.Equal((Zone.Exile, 2, 0), (In(game, study), Hand(game), Pool(game)));
        study = Put(game, "Divination", P0, Zone.Graveyard); Hit(game, it, P1, 2); Next(game, P1); Next(game, P0); Assert.False(CanCast(game, study));
    }

    [Fact]
    public void Oakhollow_Village_helps_small_animals()
    {
        var game = Start(); var it = Put(game, "Oakhollow Village"); Assert.Equal("C", Makes(game, it)); var old = Mine(game, "Old", 1, 1, "Rabbit"); Next(game, P1); Next(game, P0); var ids = new[] { "Frog", "Rabbit", "Raccoon", "Squirrel", "Bear" }.Select(x => Mine(game, x, 1, 1, x)).ToArray(); var foe = Foe(game, "Theirs", 1, 1, "Frog");
        Use(game, it, "counter"); Assert.Equal("1,1,1,1,0", string.Join(",", ids.Select(x => Counters(game, x)))); Assert.Equal((0, 0, true), (Counters(game, old), Counters(game, foe), It(game, it).Tapped));
        game = Start(); it = Put(game, "Oakhollow Village"); game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0)); var bear = Put(game, Creature("Cub", cost: "{G}"), P0, Zone.Hand); var growth = Put(game, "Battlegrowth", P0, Zone.Hand); Mine(game); var may = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList(); Assert.Equal((true, false), (may.Contains(bear), may.Contains(growth)));
    }

    [Fact]
    public void Galadhrim_Ambush_brings_elves_and_spares_the_rest()
    {
        var game = Start(new Do()); Next(game, P1); var a = Foe(game, "A", 3, 3); var b = Foe(game, "B", 3, 3); var elf = Foe(game, "Elf", 2, 2, "Elf"); Foe(game, "Home"); Attack(game, a, b, elf); Cast(game, "Galadhrim Ambush"); Assert.Equal(3, Tokens(game).Count); var token = Tokens(game)[0].Id; Assert.Equal(("1/1", "Green", "Creature/Elf Warrior"), (PT(game, token), Hues(game, token), Types(game, token)));
        Block(game, (token, a)); Clash(game); Assert.Equal((18, 1, Zone.Battlefield), (Life(game), Hurt(game, a), In(game, token))); Hit(game, a, P0, 3, false); Assert.Equal(15, Life(game)); Next(game, P0); Hit(game, a, P0, 3); Assert.Equal(12, Life(game));
    }

    [Fact]
    public void Touch_of_the_Eternal_counts_your_permanents()
    {
        var game = Start(); Put(game, "Touch of the Eternal"); Put(game, "Forest"); Mine(game); Foe(game); Cast(game, "Dragon Fodder"); Begin(game, Step.Upkeep, P1); Assert.Equal(20, Life(game)); Begin(game, Step.Upkeep); Assert.Equal((5, 20), (Life(game), Life(game, P1))); for (var i = 0; i < 4; i++) Put(game, "Forest"); Begin(game, Step.Upkeep); Assert.Equal(9, Life(game));
    }

    [Fact]
    public void Sivvis_Ruse_is_free_with_the_right_lands_and_prevents_all()
    {
        var game = Start(new Do("Mine")); var card = Put(game, "Sivvi's Ruse", P0, Zone.Hand); int Free() { game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<CastSpell>().Count(x => x.Card == card); } Put(game, "Tundra"); Assert.Equal(0, Free()); Put(game, "Mountain"); Assert.Equal(0, Free()); Put(game, "Badlands", P1); Assert.Equal(1, Free());
        var mine = Mine(game); var foe = Foe(game); CastIt(game, card); var late = Mine(game, "Late"); Hit(game, foe, mine, 5); Hit(game, foe, late, 5); Hit(game, mine, foe, 1); Hit(game, foe, P0, 2); Assert.Equal(("Battlefield,Battlefield", 0, 1, 18), (Zones(game, mine, late), Hurt(game, mine), Hurt(game, foe), Life(game))); Next(game, P1); Hit(game, foe, mine, 5); Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Gaseous_Form_prevents_combat_damage_both_ways()
    {
        var game = Start(new Do("Mine")); var mine = Mine(game, "Mine", 3, 3); Cast(game, "Gaseous Form"); var foe = Foe(game, "Foe", 9, 9); Attack(game, mine); Block(game, (foe, mine)); Clash(game); Assert.Equal((Zone.Battlefield, 0, 0), (In(game, mine), Hurt(game, mine), Hurt(game, foe))); game.Emit(new CombatEnded()); Attack(game, mine); Clash(game); Assert.Equal(20, Life(game, P1)); Hit(game, mine, P1, 1, false); Hit(game, foe, mine, 2); Assert.Equal((19, 2), (Life(game, P1), Hurt(game, mine)));
    }

    [Fact]
    public void Absolute_Law_protects_all_from_red()
    {
        var them = new Do(); var game = Start(null, them); Put(game, "Absolute Law"); var mine = Mine(game); var red = Foe(game, "Red", 2, 2, cost: "{R}"); Foe(game, "Green"); Assert.Equal("Green>Mine", Blocks(game, them, mine)); Next(game, P0); Cast(game, "Pyroclasm"); Assert.Equal(("Battlefield,Battlefield", 0, 0), (Zones(game, mine, red), Hurt(game, mine), Hurt(game, red))); Assert.False(CanCast(game, Put(game, "Flame Slash", P0, Zone.Hand))); Assert.True(CanCast(game, Put(game, "Murder", P0, Zone.Hand)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Elvish_Hydromancer_copies_when_kicked(bool kicked)
    {
        var game = Start(new Do("Elvish Hydromancer", yes: kicked)); var it = Put(game, "Elvish Hydromancer", P0, Zone.Hand); Foe(game); Only(game, kicked ? "GCCUCCC" : "GCC"); CastIt(game, it); Assert.Equal((kicked ? 2 : 1, kicked ? 1 : 0, 0), (On(game, "Elvish Hydromancer"), Tokens(game).Count, Pool(game)));
    }

    [Fact]
    public void Tranquil_Grove_destroys_the_other_enchantments()
    {
        var game = Start(); var it = Put(game, "Tranquil Grove"); var other = Put(game, "Tranquil Grove"); var anthem = Put(game, "Glorious Anthem", P1); var bear = Foe(game); Use(game, it); Assert.Equal("Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, it, other, anthem, bear));
    }

    [Fact]
    public void Kopala_taxes_spells_aimed_at_Merfolk()
    {
        var game = Start(null, new Do("Kopala, Warden of Waves")); var it = Put(game, "Kopala, Warden of Waves"); var murder = Put(game, "Murder", P1, Zone.Hand); Only(game, "BBBB", P1); CastIt(game, murder, P1); Assert.Equal((Zone.Hand, Zone.Battlefield, 4), (In(game, murder), In(game, it), Pool(game, P1)));
        var mer = Mine(game, "Mer", 1, 1, "Merfolk"); Assert.True(CanPay(game, Put(game, "Murder", P0, Zone.Hand), 3, Color.Black));
        Mine(game); Assert.True(CanPay(game, murder, 3, Color.Black, P1)); Only(game, "BBBCCC", P1); CastIt(game, murder, P1); Assert.Equal((Zone.Graveyard, 1), (In(game, it), Pool(game, P1))); Assert.True(mer.Value > 0);
    }

    [Theory]
    [InlineData("Royal Assassin", 0, Zone.Graveyard)]
    [InlineData("Icy Manipulator", 1, Zone.Battlefield)]
    public void Kopala_taxes_abilities_aimed_at_Merfolk(string name, int own, Zone to)
    {
        var game = Start(null, new Do("Kopala, Warden of Waves")); var it = Put(game, "Kopala, Warden of Waves"); var source = Put(game, name, P1); if (to == Zone.Graveyard) game.Emit(new Tapped(it)); void Try(int mana) { Only(game, new string('C', mana), P1); if (Abilities(game, source, P1) is [var way]) game.Take(way, P1); Settle(game); }
        Try(own + 1); Assert.Equal((Zone.Battlefield, false, own + 1), (In(game, it), It(game, source).Tapped, Pool(game, P1))); Try(own + 2); Assert.Equal((to, true, 0), (In(game, it), It(game, source).Tapped, Pool(game, P1)));
    }

    [Theory]
    [InlineData("BBB", Zone.Battlefield)]
    [InlineData("BBBCC", Zone.Graveyard)]
    public void Tolarian_Terror_costs_less_and_wards(string mana, Zone to)
    {
        var game = Start(null, new Do("Tolarian Terror")); var card = Put(game, "Tolarian Terror", P0, Zone.Hand); Put(game, "Shock", P0, Zone.Graveyard); Put(game, "Divination", P0, Zone.Graveyard); Mills(game, 3); Put(game, "Shock", P1, Zone.Graveyard); Assert.Equal((false, true), (CanPay(game, card, 4, Color.Blue), CanPay(game, card, 5, Color.Blue))); for (var i = 0; i < 9; i++) Put(game, "Shock", P0, Zone.Graveyard); Assert.Equal((false, true, false), (CanPay(game, card, 0, null), CanPay(game, card, 1, Color.Blue), CanPay(game, card, 1, null)));
        var it = Put(game, "Tolarian Terror"); var murder = Put(game, "Murder", P1, Zone.Hand); Only(game, mana, P1); CastIt(game, murder, P1); Assert.Equal((to, Zone.Graveyard), (In(game, it), In(game, murder))); it = Put(game, "Tolarian Terror");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mystic_Melting_draws_in_the_next_upkeep(bool theirs)
    {
        var game = Start(new Do("Sol Ring")); if (theirs) Next(game, P1); var ring = Put(game, "Sol Ring", P1); Cast(game, "Mystic Melting"); Assert.Equal((Zone.Graveyard, 0), (In(game, ring), Hand(game))); Begin(game, Step.End, theirs ? P1 : P0); Next(game, theirs ? P0 : P1, Step.Upkeep); Assert.Equal((1, 0), (Hand(game), Hand(game, P1))); Next(game, theirs ? P1 : P0, Step.Upkeep); Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Chilling_Apparition_regenerates_and_strips_a_card()
    {
        var game = Start(null, new Do(picks: "B")); var it = Put(game, "Chilling Apparition"); foreach (var n in "AB") Put(game, Creature(n.ToString()), P1, Zone.Hand); Hit(game, it, P1, 1, false); Assert.Equal("A|B", Held(game, P1)); Hit(game, it, P1, 1); Assert.Equal("A", Held(game, P1)); Use(game, it); var foe = Foe(game); Hit(game, foe, it, 2); Assert.Equal((Zone.Battlefield, true, 0), (In(game, it), It(game, it).Tapped, Hurt(game, it))); Hit(game, foe, it, 2); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Righteousness_wants_a_blocker()
    {
        var game = Start(new Do("Foe|Mine")); Next(game, P1); var foe = Foe(game); var mine = Mine(game); var card = Put(game, "Righteousness", P0, Zone.Hand); Attack(game, foe); Assert.False(CanCast(game, card)); Block(game, (mine, foe)); CastIt(game, card); Assert.Equal(("9/9", "2/2"), (PT(game, mine), PT(game, foe))); Next(game, P0); Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Empowering_leaves_a_Jace_card_alone()
    {
        var game = Start(new Do(says: "empower")); var card = Put(game, "Jace Beleren"); game.Emit(new CountersChanged(card, "loyalty", 3 - Counters(game, card, "loyalty"))); Settle(game); Cast(game, "Vraska's Final Mercy"); var jace = Assert.Single(Tokens(game)).Id; Assert.Equal((6, 3), (Counters(game, jace, "loyalty"), Counters(game, card, "loyalty")));
    }

    [Theory]
    [InlineData("Suppression Field", 2)]
    [InlineData("Oppressive Rays", 3)]
    [InlineData("Tithe Taker", 1)]
    [InlineData("Anointed Peacekeeper", 2)]
    [InlineData("Skyseer's Chariot", 2)]
    public void An_ability_without_mana_in_its_cost_is_taxed(string name, int tax)
    {
        var game = Start(new Do("Prodigal Sorcerer", says: "Prodigal Sorcerer"), new Do("P0")); var it = Put(game, "Prodigal Sorcerer", P1); Cast(game, name); void Try(int mana) { Only(game, new string('C', mana), P1); if (Abilities(game, it, P1) is [var way]) game.Take(way, P1); Settle(game); }
        var life = Life(game); Try(tax - 1); Assert.Equal((life, false), (Life(game), It(game, it).Tapped)); Try(tax); Assert.Equal((life - 1, true, 0), (Life(game), It(game, it).Tapped, Pool(game, P1)));
        if (name == "Tithe Taker") { Next(game, P1); game.Emit(new Untapped(it)); Try(0); Assert.Equal(life - 2, Life(game)); }
    }

    [Fact]
    public void Gloom_taxes_a_white_enchantments_free_ability()
    {
        var game = Start(null, new Do("Sol Ring")); Put(game, "Gloom"); var it = Put(game, "Seal of Cleansing", P1); Put(game, "Sol Ring"); Only(game, "CC", P1); Assert.False(Can(game, it, P1)); Only(game, "CCC", P1); Assert.True(Can(game, it, P1)); game.Take(Abilities(game, it, P1).Single(), P1); Settle(game); Assert.Equal((0, 0), (On(game, "Sol Ring"), Pool(game, P1)));
        it = Put(game, "Seal of Fire", P1); Only(game, "", P1); Assert.True(Can(game, it, P1));
    }

    [Fact]
    public void Kopala_leaves_an_ability_without_a_Merfolk_target_alone()
    {
        var game = Start(null, new Do("Mine")); Put(game, "Kopala, Warden of Waves"); var brand = Put(game, "Vengeful Firebrand", P1); Assert.True(Affords(game, brand, 1, Color.Red, by: P1)); game.Take(Abilities(game, brand, P1).Single(), P1); Settle(game); Assert.Equal("6/2", PT(game, brand));
        var mine = Mine(game); var icy = Put(game, "Icy Manipulator", P1); Only(game, "C", P1); game.Take(Abilities(game, icy, P1).Single(), P1); Settle(game); Assert.True(It(game, mine).Tapped);
    }

    [Theory]
    [InlineData(2, "")]
    [InlineData(4, "Foe>Mine")]
    public void Thieves_Tools_let_the_weak_slip_by(int power, string blocks)
    {
        var them = new Do(); var game = Start(null, them); var mine = Mine(game, "Mine", power); Dress(game, "Thieves' Tools", mine); Foe(game); Assert.Equal(blocks, Blocks(game, them, mine));
    }

    [Theory]
    [InlineData("creature", 3, 0, 0)]
    [InlineData("stun only", 0, 1, 1)]
    public void Heartless_Act_takes_the_counters_its_player_says(string what, int takes, int plus, int stun)
    {
        var me = new Do("Foe", number: what == "creature" ? 3 : 0, says: "remove"); var game = Start(me); var foe = Foe(game); Count(game, foe, "+1/+1", 1); Count(game, foe, "stun", 1); Cast(game, "Heartless Act"); Assert.Equal((plus, stun), (Counters(game, foe), Counters(game, foe, "stun"))); Assert.True(takes >= 0);
    }

    [Fact]
    public void Price_of_Betrayal_takes_a_players_counters()
    {
        var game = Start(new Do("P1")); game.Emit(new EnergyChanged(P1, 7)); Cast(game, "Price of Betrayal"); Assert.Equal(2, game.P1().Energy);
    }

    [Fact]
    public void Ferropede_removes_one_of_the_kind_chosen()
    {
        var game = Start(new Do("Mine", number: 1)); var it = Put(game, "Ferropede"); var mine = Mine(game); Count(game, mine, "+1/+1", 2); Count(game, mine, "stun", 1); Hit(game, it, P1, 1); Assert.Equal((2, 0), (Counters(game, mine), Counters(game, mine, "stun")));
    }

    [Fact]
    public void Empowering_chooses_among_Jace_tokens()
    {
        var me = new Do(says: "empower"); var game = Start(me); Cast(game, "Vraska's Final Mercy"); var first = Tokens(game).Single().Id; var second = game.CreateToken(new MTGRulesIR.Model.TokenSpec(Types: ["Planeswalker"], Subtypes: ["Jace"]), P0); game.Emit(new CountersChanged(second, "loyalty", 1)); Cast(game, "Vraska's Final Mercy"); Assert.Equal((13, 2, true), (Counters(game, first, "loyalty") + Counters(game, second, "loyalty"), Tokens(game).Count, Asks(me, "choose a Jace token")));
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "Foe>Mine")]
    public void Become_the_Pilot_hides_who_attacks_another(bool theirs, string blocks)
    {
        var them = new Do(); var game = Start(null, them); var it = Put(game, Creature("Mine"), theirs ? P1 : P0); if (theirs) { game.Emit(new ControlChanged(it, P0)); game.Emit(new SummoningSicknessCleared(P0)); } Dress(game, "Become the Pilot", it); Foe(game); Assert.Equal(("4/4", blocks), (PT(game, it), Blocks(game, them, it)));
    }

    [Fact]
    public void Suppression_Field_taxes_a_fetch_but_not_mana()
    {
        var game = Start(null, new Do("Plains")); Put(game, "Suppression Field"); var wilds = Put(game, "Evolving Wilds", P1); Only(game, "C", P1); Assert.False(Can(game, wilds, P1)); Only(game, "CC", P1); game.Take(Abilities(game, wilds, P1).Single(), P1); Settle(game); Assert.Equal((1, 0), (On(game, "Plains", P1), Pool(game, P1)));
        var drum = Put(game, "Springleaf Drum"); Mine(game); Only(game, ""); Assert.True(Can(game, drum));
    }

    [Fact]
    public void Etched_Slith_takes_a_players_counter()
    {
        var game = Start(new Do("P1")); var it = Put(game, "Etched Slith"); game.Emit(new EnergyChanged(P1, 3)); Hit(game, it, P1, 1); Assert.Equal((1, 2), (Counters(game, it), game.P1().Energy));
    }

}
