using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of 105 cards drawn at random from all the cards (the second half of the second sample): every line of each, and the corner most likely to be wrong. What must happen is taken from the card and the rules.</summary>
public sealed class RandomSampleTests4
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


    static CardDefinition Snow(CardDefinition card) => card with { Supertypes = ["Snow"] };

    static CardDefinition Art(CardDefinition card) => card with { Types = ["Artifact", "Creature"] };

    /// <summary>Casts a card from the hand in one of its other ways (face down, suspended, cleaved, with buyback …), with what mana there is.</summary>
    static ObjectId CastAs(Game game, string name, int way, PlayerId? by = null, bool settle = true)
    {
        var id = Put(game, name, by, Zone.Hand); Mana(game, 4, by); CastIt(game, id, by, x => x.Alternative == way, settle);
        return id;
    }

    static List<string> Said(Do who, string part) => who.Asked.Where(x => x.Contains(part, StringComparison.OrdinalIgnoreCase)).ToList();

    [Theory]
    [InlineData(2, 3, false)]
    [InlineData(3, 0, true)]
    public void Ice_Fang_Coatl_is_deadly_among_three_other_snow_permanents(int mine, int theirs, bool deadly)
    {
        var game = Start(); game.Emit(new StepBegan(Step.Upkeep, P1)); for (var i = 0; i < mine; i++) Put(game, "Snow-Covered Island"); for (var i = 0; i < theirs; i++) Put(game, "Snow-Covered Island", P1); Put(game, "Island");
        var it = Cast(game, "Ice-Fang Coatl"); Assert.Equal((1, "1/1", true, deadly, true), (Hand(game), PT(game, it), Has(game, it, "Flying"), Has(game, it, "Deathtouch"), It(game, it).Card.Supertypes.Contains("Snow")));
    }

    [Fact]
    public void Thieving_Amalgam_steals_the_top_and_profits_from_its_death()
    {
        var game = Start(); Put(game, "Thieving Amalgam"); var top = Top(game, Creature("Loot", 5, 5, cost: "{G}{G}"), P1); var mine = Top(game, Bear);
        Begin(game, Step.Upkeep, P0); Assert.Equal(Zone.Library, In(game, mine)); Next(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, P0, P1, true, "2/2", Zone.Library), (In(game, top), It(game, top).Controller, It(game, top).Owner, It(game, top).FaceDown, PT(game, top), In(game, mine)));
        Mana(game); game.Emit(new PriorityGiven(P0)); game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == top), P0); Settle(game); Assert.Equal("5/5", PT(game, top));
        Dies(game, top); Assert.Equal((22, 18), (Life(game), Life(game, P1))); Dies(game, Put(game, Bear)); Dies(game, Put(game, Bear, P1)); Assert.Equal((22, 18), (Life(game), Life(game, P1)));
        var land = Top(game, "Forest", P1); Begin(game, Step.Upkeep, P1); Assert.Equal("2/2", PT(game, land)); Mana(game); game.Emit(new PriorityGiven(P0)); Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        Dies(game, land); Assert.Equal((24, 16), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("old", true, Zone.Hand)]
    [InlineData("milled", true, Zone.Hand)]
    [InlineData("old", false, Zone.Graveyard)]
    public void Pothole_Mole_returns_any_land_of_the_graveyard(string which, bool yes, Zone to)
    {
        var game = Start(new Do("Taiga", yes: yes, few: !yes, picks: "Taiga")); var land = which == "old" ? Put(game, "Taiga", P0, Zone.Graveyard) : Top(game, "Taiga"); if (which == "milled") Top(game, "Shock");
        var it = Cast(game, "Pothole Mole"); Assert.Equal(("2/3", to, which == "old" ? 37 : 39), (PT(game, it), In(game, land), Library(game)));
        Assert.Equal(yes ? 1 : 0, Hand(game));
    }

    [Theory]
    [InlineData(1, 2, 3, 1)]
    [InlineData(1, 2, 2, 0)]
    public void Contortionist_Troupe_wants_three_different_powers(int x, int second, int third, int more)
    {
        var game = Start(new Do("Contortionist Troupe", number: x)); var it = Cast(game, "Contortionist Troupe"); Assert.Equal(("1/1", 1), (PT(game, it), Counters(game, it)));
        Put(game, Creature("A", second)); Put(game, Creature("B", third)); Put(game, Creature("C", 9), P1);
        Begin(game, Step.End, P1); Assert.Equal(1, Counters(game, it)); Begin(game, Step.End); Assert.Equal(1 + more, Counters(game, it));
    }

    [Fact]
    public void Ethereal_Forager_gives_back_what_it_delved()
    {
        var me = new Do("Shock|Opt", picks: "Shock|Opt|Test Bear"); var game = Start(me); var shock = Put(game, "Shock", P0, Zone.Graveyard); var opt = Put(game, "Opt", P0, Zone.Graveyard); var bear = Put(game, Bear, P0, Zone.Graveyard);
        var other = Put(game, "Divination", P0, Zone.Exile); var it = Put(game, "Ethereal Forager", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Blue, 3)); CastIt(game, it);
        Assert.Equal((Zone.Battlefield, "Exile,Exile,Exile", "3/3"), (In(game, it), Zones(game, shock, opt, bear), PT(game, it)));
        Attack(game, it); Assert.Equal("Hand,Exile,Exile,Exile", Zones(game, shock, opt, bear, other)); game.Emit(new CombatEnded()); Attack(game, it); Assert.Equal("Hand,Hand,Exile,Exile", Zones(game, shock, opt, bear, other)); game.Emit(new CombatEnded()); Attack(game, it); Assert.Equal("Exile,Exile", Zones(game, bear, other));
    }

    [Fact]
    public void Ethereal_Forager_cant_delve_for_its_blue()
    {
        var game = Start(); Mills(game, 9); var it = Put(game, "Ethereal Forager", P0, Zone.Hand); Assert.False(CanPay(game, it, 1, Color.Blue)); Assert.True(CanPay(game, it, 2, Color.Blue)); CastIt(game, it); Assert.Equal(5, game.P0().Graveyard.Count);
    }

    [Theory]
    [InlineData("Sandbar Merfolk", 2, "1/1")]
    [InlineData("Imposing Vantasaur", 1, "3/6")]
    public void A_creature_is_cycled(string name, int cost, string size)
    {
        var game = Start(); var it = Put(game, name, P0, Zone.Hand); Assert.False(Affords(game, it, cost - 1, null)); Assert.True(Affords(game, it, cost, null));
        game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
        it = Cast(game, name); Assert.Equal((size, name[0] == 'I'), (PT(game, it), Has(game, it, "Vigilance"))); Mana(game); Assert.False(Can(game, it));
    }

    [Fact]
    public void Rally_helps_those_that_block_now()
    {
        var game = Start(); var a = Put(game, Creature("A")); var foe = Put(game, Creature("Foe"), P1); var idle = Put(game, Creature("Idle"), P1); Attack(game, a); Block(game, (foe, a));
        Cast(game, "Rally"); Assert.Equal(("2/2", "3/3", "2/2"), (PT(game, a), PT(game, foe), PT(game, idle))); game.Emit(new CombatEnded()); Assert.Equal("3/3", PT(game, foe)); Next(game, P1); Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Mystic_Compass_turns_a_land_into_a_basic_type()
    {
        var game = Start(new Do("Rishadan Port", says: "Swamp")); var it = Put(game, "Mystic Compass"); var port = Put(game, "Rishadan Port", P1); Assert.Equal("C", Makes(game, port, P1));
        Use(game, it); Assert.Equal(("B", "Land/Swamp", true), (Makes(game, port, P1), Types(game, port), It(game, it).Tapped)); Mana(game, 4, P1); Assert.DoesNotContain(Abilities(game, port, P1), x => x.Text.Contains("Tap target", StringComparison.OrdinalIgnoreCase));
        Next(game, P1); Assert.Equal(("C", "Land/"), (Makes(game, port, P1), Types(game, port)));
    }

    [Fact]
    public void Mystic_Compass_takes_the_old_basic_type_away()
    {
        var game = Start(new Do("Taiga", says: "Island")); var it = Put(game, "Mystic Compass"); var land = Put(game, "Taiga"); Use(game, it); Assert.Equal(("U", "Land/Island"), (Makes(game, land), Types(game, land)));
    }

    [Fact]
    public void Night_Market_Guard_blocks_two()
    {
        var them = new Do(blocks: "Night Market Guard>A|Night Market Guard>B|Night Market Guard>C"); var game = Start(null, them); var it = Put(game, "Night Market Guard", P1); var a = Put(game, Creature("A")); var b = Put(game, Creature("B")); var c = Put(game, Creature("C"));
        Blocks(game, them, a, b, c); Assert.Equal(2, It(game, it).BlockingAll.Count()); Assert.Equal("3/1", PT(game, it));
    }

    [Fact]
    public void Tovolar_draws_for_each_wolf()
    {
        var game = Start(); var it = Put(game, "Tovolar, Dire Overlord // Tovolar, the Midnight Scourge"); var wolf = Put(game, Creature("Wolf", type: "Wolf")); var bear = Put(game, Bear); var foe = Put(game, Creature("Foe", type: "Wolf"), P1); var both = Put(game, Creature("Both") with { Subtypes = ["Wolf", "Werewolf"] });
        Attack(game, it, wolf, bear, both); Clash(game); Assert.Equal((3, 20 - 3 - 6), (Hand(game), Life(game, P1))); Hit(game, wolf, P1, 1, false); Hit(game, foe, P0, 1); Assert.Equal(3, Hand(game));
    }

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(1, true, false)]
    [InlineData(2, false, true)]
    public void Tovolar_brings_the_night_and_turns_the_old_werewolves(int others, bool turn, bool night)
    {
        var game = Start(new Do("Gatstaf Shepherd", picks: turn ? "Gatstaf Shepherd" : "", yes: turn, few: !turn, number: turn ? 9 : 0)); var it = Enter(game, "Tovolar, Dire Overlord // Tovolar, the Midnight Scourge"); Assert.False(It(game, it).Transformed);
        var old = Put(game, "Gatstaf Shepherd // Gatstaf Howler"); for (var i = 1; i < others; i++) Put(game, Creature("Wolf", type: "Wolf")); var theirs = Put(game, "Gatstaf Shepherd // Gatstaf Howler", P1);
        Next(game, P1); Cast(game, "Opt", P1); Next(game, P0, Step.Upkeep); Assert.Equal((night, night && turn, false), (It(game, it).Transformed, It(game, old).Transformed, It(game, theirs).Transformed)); if (night) Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Tovolar_the_Midnight_Scourge_gives_power_and_trample()
    {
        var game = Start(new Do("Foe|Wolf", number: 3)); var it = Turned(game, "Tovolar, Dire Overlord // Tovolar, the Midnight Scourge"); var wolf = Put(game, Creature("Wolf", type: "Wolf")); Put(game, Creature("Foe", type: "Wolf"), P1);
        if (!It(game, it).Transformed) { game.Emit(new Transformed(it)); }
        Use(game, it); Assert.Equal(("5/2", true, "4/4"), (PT(game, wolf), Has(game, wolf, "Trample"), PT(game, it))); Hit(game, it, P1, 4); Assert.Equal(1, Hand(game)); Next(game, P1); Assert.Equal("2/2", PT(game, wolf));
    }

    [Theory]
    [InlineData(4, 5, 20)]
    [InlineData(0, 3, 18)]
    public void Tamiyo_loses_two_loyalty_for_life_paid(int extra, int loyalty, int life)
    {
        var game = Start(); var it = Put(game, "Tamiyo, Compleated Sage", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Green, 1)); game.Emit(new ManaAdded(P0, Color.Blue, 1)); game.Emit(new ManaAdded(P0, null, 2)); if (extra > 0) game.Emit(new ManaAdded(P0, Color.Green, 1));
        CastIt(game, it); Assert.Equal((Zone.Battlefield, loyalty, life), (In(game, it), Counters(game, it, "loyalty"), Life(game)));
    }

    [Fact]
    public void Tamiyo_holds_a_creature_down()
    {
        var game = Start(new Do("Foe")); var it = Put(game, "Tamiyo, Compleated Sage"); Loyal(game, it, 5); var foe = Put(game, Creature("Foe"), P1); Use(game, it, "+1"); Assert.Equal((true, 6), (It(game, foe).Tapped, Counters(game, it, "loyalty")));
        Wakes(game, P1); Assert.True(It(game, foe).Tapped); Wakes(game, P0); Wakes(game, P1); Assert.False(It(game, foe).Tapped);
    }

    [Theory]
    [InlineData("Serra Angel", 5, Zone.Exile)]
    [InlineData("Sol Ring", 1, Zone.Exile)]
    [InlineData("Shock", 1, Zone.Graveyard)]
    [InlineData("Forest", 0, Zone.Graveyard)]
    public void Tamiyo_copies_a_permanent_card_of_that_value(string card, int x, Zone to)
    {
        var game = Start(new Do(card, number: x)); var it = Put(game, "Tamiyo, Compleated Sage"); Loyal(game, it, 6); var dead = Put(game, card, P0, Zone.Graveyard); Mana(game); var way = Abilities(game, it).Where(a => a.Text.Contains("exile target", StringComparison.OrdinalIgnoreCase)).ToList();
        if (to == Zone.Graveyard) { if (way.Count > 0) { try { game.Take(way[0], P0); Settle(game); } catch (Exception) { } } Assert.Equal(Zone.Graveyard, In(game, dead)); Assert.Empty(Tokens(game)); return; }
        game.Take(way.Single(), P0); Settle(game); Assert.Equal((to, card, 6 - x), (In(game, dead), Tokens(game).Single().Card.Name, Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Tamiyos_Notebook_makes_spells_cheaper_and_draws()
    {
        var game = Start(); var it = Put(game, "Tamiyo, Compleated Sage"); Loyal(game, it, 7); Use(game, it, "notebook"); Assert.NotEqual(Zone.Battlefield, In(game, it)); var book = Tokens(game).Single();
        Assert.Equal(("Artifact/Book", "", true, "Tamiyo's Notebook"), (Types(game, book.Id), Hues(game, book.Id), book.Card.Supertypes.Contains("Legendary"), book.Card.Name)); var card = Put(game, "Air Elemental", P0, Zone.Hand); Assert.True(CanPay(game, card, 3, Color.Blue)); Assert.False(CanPay(game, card, 2, Color.Blue));
        Use(game, book.Id); Assert.Equal((2, true), (Hand(game), It(game, book.Id).Tapped)); var theirs = Put(game, "Air Elemental", P1, Zone.Hand); game.Emit(new StepBegan(Step.Main1, P1)); Assert.False(CanPay(game, theirs, 4, Color.Blue, P1));
    }

    [Fact]
    public void Rift_Sower_comes_after_two_upkeeps_with_haste()
    {
        var game = Start(); var it = CastAs(game, "Rift Sower", Game.SuspendCast); Assert.Equal((Zone.Exile, 2, 19), (In(game, it), Counters(game, it, "time"), Pool(game)));
        Begin(game, Step.Upkeep, P1); Assert.Equal(2, Counters(game, it, "time")); Next(game, P0, Step.Upkeep); Assert.Equal((Zone.Exile, 1), (In(game, it), Counters(game, it, "time"))); Next(game, P1); Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, true, "1/3"), (In(game, it), Has(game, it, "Haste"), PT(game, it))); Assert.Equal("BGRUW", Makes(game, it));
        Next(game, P1); var held = Put(game, "Rift Sower", P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == held);
    }

    [Theory]
    [InlineData("none", 19)]
    [InlineData("rock", 19)]
    [InlineData("theirs", 19)]
    [InlineData("golem", 20)]
    public void Reaver_Drone_wants_company(string what, int life)
    {
        var game = Start(); var it = Put(game, "Reaver Drone"); if (what == "rock") Put(game, "Sol Ring"); if (what == "theirs") Put(game, "Ornithopter", P1); if (what == "golem") Put(game, "Ornithopter");
        Assert.Equal("", Hues(game, it)); Begin(game, Step.Upkeep, P1); Assert.Equal(20, Life(game)); Begin(game, Step.Upkeep); Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Flaring_Pain_ends_prevention_for_the_turn()
    {
        var game = Start(new Do("P1")); var bear = Put(game, Bear); var knight = Put(game, "White Knight", P1); var dark = Put(game, Creature("Dark", 1, 1, cost: "{B}")); Cast(game, "Safe Passage", P1); Hit(game, bear, P1, 2, false); Assert.Equal(20, Life(game, P1)); Hit(game, dark, knight, 1); Assert.Equal(0, Hurt(game, knight));
        var it = Cast(game, "Flaring Pain"); Hit(game, bear, P1, 2, false); Assert.Equal(18, Life(game, P1)); Hit(game, dark, knight, 1); Assert.Equal(1, Hurt(game, knight)); Cast(game, "Holy Day", P1); Hit(game, bear, P1, 2); Assert.Equal(16, Life(game, P1));
        Next(game, P1); Cast(game, "Safe Passage", P1); Hit(game, bear, P1, 2, false); Assert.Equal(16, Life(game, P1)); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Red, 1)); CastIt(game, it); Assert.Equal(Zone.Exile, In(game, it)); Hit(game, bear, P1, 2, false); Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData("P1|Foe", 19, 1)]
    [InlineData("P1", 18, 0)]
    public void Arc_Mage_splits_two_damage(string at, int life, int hurt)
    {
        var me = new Do(at, few: at == "P1", picks: "Paid"); var game = Start(me); var it = Put(game, "Arc Mage"); var foe = Put(game, Creature("Foe", 2, 5), P1); Mana(game); Assert.False(Can(game, it)); var paid = Put(game, Creature("Paid"), P0, Zone.Hand);
        Use(game, it); Assert.Equal((life, hurt, Zone.Graveyard, true), (Life(game, P1), Hurt(game, foe), In(game, paid), It(game, it).Tapped)); Assert.Contains(me.Asked, x => x.Contains("[1-2]"));
    }

    [Fact]
    public void Lunar_Hatchling_escapes_for_a_land_and_five_cards()
    {
        var game = Start(); var it = Put(game, "Lunar Hatchling", P0, Zone.Graveyard); Mills(game, 5); Assert.False(CanCast(game, it)); var land = Put(game, "Forest"); Assert.True(CanCast(game, it)); game.MoveToZone(game.P0().Graveyard.Last(), Zone.Exile); Assert.False(CanCast(game, it)); Mills(game, 1);
        Mana(game); CastIt(game, it); Assert.Equal((Zone.Battlefield, Zone.Exile, 0, "6/6", true, true), (In(game, it), In(game, land), game.P0().Graveyard.Count, PT(game, it), Has(game, it, "Flying"), Has(game, it, "Trample")));
    }

    [Fact]
    public void Lunar_Hatchling_fetches_a_basic()
    {
        var game = Start(new Do("Taiga|Plains", picks: "Taiga|Plains")); Top(game, "Taiga"); Top(game, "Plains"); var it = Put(game, "Lunar Hatchling", P0, Zone.Hand); Use(game, it); Assert.Equal((Zone.Graveyard, "Plains"), (In(game, it), Held(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ignis_Scientia_finds_a_land_and_cooks(bool yes)
    {
        var me = new Do("Dead|Shock", yes: yes, few: !yes, picks: yes ? "Taiga" : ""); var game = Start(me); Bare(game, P0); Mills(game, 0); for (var i = 0; i < 3; i++) Top(game, "Shock"); var deep = Put(game, "Taiga", P0, Zone.Library); for (var i = 0; i < 3; i++) Top(game, "Shock"); game.Emit(new LibraryShuffled(P0, game.P0().Library.Remove(deep).Insert(5, deep))); var land = deep;
        var it = Cast(game, "Ignis Scientia"); Assert.Equal((yes ? Zone.Battlefield : Zone.Library, 0), (In(game, land), Hand(game))); if (yes) Assert.True(It(game, land).Tapped); Assert.Equal(yes ? 6 : 7, Library(game));
        var dead = Put(game, Creature("Dead"), P1, Zone.Graveyard); var shock = Put(game, "Shock", P0, Zone.Graveyard); game.Emit(new SummoningSicknessCleared(P0)); Use(game, it); Assert.Equal((Zone.Exile, 1), (In(game, dead), On(game, "Food"))); game.Emit(new Untapped(it)); Use(game, it); Assert.Equal((Zone.Exile, 1), (In(game, shock), On(game, "Food")));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Pegasus_Stampede_comes_back_for_a_land(bool buy, Zone to)
    {
        var game = Start(new Do(yes: buy, picks: "Forest", few: !buy, number: buy ? 1 : 0)); var land = Put(game, "Forest"); game.Emit(new Tapped(land)); var it = Cast(game, "Pegasus Stampede"); Assert.Equal((to, buy ? Zone.Graveyard : Zone.Battlefield), (In(game, it), In(game, land)));
        var token = Tokens(game).Single().Id; Assert.Equal(("1/1", "White", "Creature/Pegasus", true), (PT(game, token), Hues(game, token), Types(game, token), Has(game, token, "Flying")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rhovanion_Rampager_eats_and_leaves_an_army(bool army)
    {
        var game = Start(new Do(picks: "Big")); var it = Put(game, "Rhovanion Rampager"); var mine = army ? Put(game, Creature("Orcs", 1, 1, "Army")) : default; Attack(game, it); if (army) { Assert.Equal((Zone.Graveyard, 1), (In(game, mine), Counters(game, it))); mine = Put(game, Creature("Orcs", 1, 1, "Army")); }
        else { Assert.Equal(0, Counters(game, it)); }
        var big = Put(game, Creature("Big", 4, 4)); Count(game, big, "+1/+1", 1); game.Emit(new CombatEnded()); Attack(game, it); Assert.Equal((Zone.Graveyard, army ? 6 : 5), (In(game, big), Counters(game, it)));
        Dies(game, it); if (army) { Assert.Equal((9, "Creature/Army Goblin", 0), (Counters(game, mine), Types(game, mine), Tokens(game).Count)); return; }
        var token = Tokens(game).Single().Id; Assert.Equal(("8/8", 8, "Creature/Army Goblin", "Black"), (PT(game, token), Counters(game, token), Types(game, token), Hues(game, token)));
    }

    [Theory]
    [InlineData("artifact", "Sol Ring", 0)]
    [InlineData("enchantment", "Glorious Anthem", 0)]
    [InlineData("graveyard", "Shock", 1)]
    [InlineData("graveyard", "", 1)]
    public void Heritage_Reclamation_has_three_modes(string mode, string at, int drawn)
    {
        var me = new Do(at, says: mode, few: at == ""); var game = Start(me); var ring = Put(game, "Sol Ring", P1); var anthem = Put(game, "Glorious Anthem", P1); var shock = at == "" ? default : Put(game, "Shock", P1, Zone.Graveyard);
        Cast(game, "Heritage Reclamation"); Assert.Equal((at == "Sol Ring" ? Zone.Graveyard : Zone.Battlefield, at == "Glorious Anthem" ? Zone.Graveyard : Zone.Battlefield, drawn), (In(game, ring), In(game, anthem), Hand(game))); if (at == "Shock") Assert.Equal(Zone.Exile, In(game, shock));
    }

    [Fact]
    public void Commander_Greven_is_feared_and_eats_one_of_yours()
    {
        var them = new Do(); var game = Start(new Do(picks: "Theirs|Meal"), them); var theirs = Put(game, Creature("Theirs"), P1); var meal = Put(game, Creature("Meal")); var it = Cast(game, "Commander Greven il-Vec"); Assert.Equal((Zone.Battlefield, Zone.Graveyard, "7/5"), (In(game, it), In(game, meal), PT(game, it)));
        Put(game, Creature("Shade", cost: "{B}"), P1); Put(game, "Ornithopter", P1); Assert.Equal("Ornithopter>Commander Greven il-Vec|Shade>Commander Greven il-Vec", string.Join("|", Blocks(game, them, it).Split('|').Order())); Assert.Equal(Zone.Battlefield, In(game, theirs));
        Dies(game, it); game.Emit(new CombatEnded()); game.Emit(new StepBegan(Step.Main1, P0)); Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Commander Greven il-Vec")));
    }

    [Theory]
    [InlineData("Kyoshi Village", "GW", 5)]
    [InlineData("The Surgical Bay", "U", 2)]
    public void A_land_enters_tapped_and_is_sacrificed_for_a_card(string name, string makes, int cost)
    {
        var game = Start(); var (it, tapped) = Land(game, name); Assert.True(tapped); Mana(game); Assert.False(Can(game, it)); game.Emit(new Untapped(it)); Assert.Equal(makes, Makes(game, it)); Assert.True(cost != 2 || !Affords(game, it, 2, Color.Red)); Assert.False(Affords(game, it, cost == 5 ? 3 : 1, Color.Blue));
        Use(game, it, "Draw"); Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Sworn_Companions_come_in_pairs()
    {
        var game = Start(); Cast(game, "Sworn Companions"); var pair = Tokens(game); Assert.Equal(2, pair.Count); Assert.All(pair, x => Assert.Equal(("1/1", "White", "Creature/Soldier", true), (PT(game, x.Id), Hues(game, x.Id), Types(game, x.Id), Has(game, x.Id, "Lifelink")))); Hit(game, pair[0].Id, P1, 1); Assert.Equal(21, Life(game));
    }

    [Fact]
    public void Fierce_Retribution_is_widened_by_cleave()
    {
        var game = Start(new Do("Idle|Foe")); var idle = Put(game, Creature("Idle"), P1); var held = Put(game, "Fierce Retribution", P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0)); Assert.Equal([Game.CleaveCast], game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == held).Select(x => x.Alternative));
        Next(game, P1); var foe = Put(game, Creature("Foe"), P1); Attack(game, foe); Mana(game); CastIt(game, Put(game, "Fierce Retribution", P0, Zone.Hand), way: x => x.Alternative == -1); Assert.Equal("Battlefield,Graveyard", Zones(game, idle, foe)); Mana(game); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.White, 5)); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == held);
        Mana(game); CastIt(game, held, way: x => x.Alternative == Game.CleaveCast); Assert.Equal(Zone.Graveyard, In(game, idle));
    }

    [Theory]
    [InlineData("truth", "consequences", true)]
    [InlineData("truth", "truth", false)]
    public void Grudge_Keeper_punishes_a_different_vote(string mine, string theirs, bool hurt)
    {
        int Of(bool keeper) { var game = Start(new Do(says: mine), new Do(says: theirs)); if (keeper) Put(game, "Grudge Keeper"); Cast(game, "Truth or Consequences"); Assert.Equal(20, Life(game)); return Life(game, P1); }
        Assert.Equal(hurt ? 2 : 0, Of(false) - Of(true));
    }

    [Fact]
    public void Prowler_slips_past_the_small_and_teaches_another()
    {
        var them = new Do(); var game = Start(new Do("Theirs|Prowler, Misguided Mentor|Mate"), them); var it = Put(game, "Prowler, Misguided Mentor"); Put(game, Creature("Two", 2, 9), P1); Put(game, Creature("Three", 3, 1), P1); Assert.Equal("Three>Prowler, Misguided Mentor", Blocks(game, them, it));
        var mate = Put(game, Creature("Mate")); Hit(game, it, P1, 3, false); Assert.Equal(0, Counters(game, mate)); Hit(game, it, P1, 3); Assert.Equal((1, 0), (Counters(game, mate), Counters(game, it)));
    }

    [Fact]
    public void Silkwrap_holds_a_small_creature_until_it_leaves()
    {
        var game = Start(new Do("Four|Mine|Foe")); Put(game, Creature("Four", cost: "{3}{G}"), P1); Put(game, Creature("Mine")); var foe = Put(game, Creature("Foe", cost: "{2}{G}"), P1); Count(game, foe, "+1/+1", 2); var it = Cast(game, "Silkwrap"); Assert.Equal(Zone.Exile, In(game, foe));
        game.MoveToZone(it, Zone.Hand); game.CheckStateAndTriggers(); Assert.Equal((Zone.Battlefield, P1, 0), (In(game, foe), It(game, foe).Controller, Counters(game, foe)));
        it = Cast(game, "Silkwrap", settle: false); game.ResolveStack(1); game.CheckStateAndTriggers(); game.MoveToZone(it, Zone.Graveyard); Settle(game); Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Invulnerability_stops_one_source_once(bool buy, Zone to)
    {
        var me = new Do(picks: "Foe", yes: buy, number: buy ? 1 : 0); var game = Start(me); var foe = Put(game, Creature("Foe", 4, 4), P1); var other = Put(game, Creature("Other", 3, 3), P1); var bear = Put(game, Creature("Mine", 2, 9)); var it = Cast(game, "Invulnerability"); Assert.Equal((to, buy ? 15 : 18), (In(game, it), Pool(game)));
        Hit(game, foe, bear, 1); Assert.Equal(1, Hurt(game, bear)); Hit(game, other, P0, 3); Assert.Equal(17, Life(game)); Hit(game, foe, P0, 4); Assert.Equal(17, Life(game)); Hit(game, foe, P0, 4); Assert.Equal(13, Life(game)); Cast(game, "Invulnerability"); Next(game, P1); Hit(game, foe, P0, 4); Assert.Equal(9, Life(game));
    }

    [Fact]
    public void Horror_of_the_Dim_hides_from_them_only()
    {
        var game = Start(); var it = Put(game, "Horror of the Dim"); bool Shocks(PlayerId who) { var them = new Do(); var s = Put(game, "Unsummon", who, Zone.Hand); var can = CanCast(game, s, who); game.MoveToZone(s, Zone.Exile); return can; }
        Assert.True(Shocks(P1)); Use(game, it); Assert.True(Has(game, it, "Hexproof")); Assert.False(Shocks(P1)); Assert.True(Shocks(P0)); Next(game, P1); Assert.True(Shocks(P1));
    }

    [Theory]
    [InlineData("Wind Drake", Zone.Graveyard)]
    [InlineData("Darksteel Gargoyle", Zone.Battlefield)]
    public void Pistus_Strike_poisons_whatever_becomes_of_the_flier(string name, Zone to)
    {
        var game = Start(new Do("Walker|" + name)); Put(game, Creature("Walker"), P1); var it = Put(game, name, P1); Cast(game, "Pistus Strike"); Assert.Equal((to, 1, 0), (In(game, it), game.P1().Poison, game.P0().Poison)); Dies(game, it); var held = Put(game, "Pistus Strike", P0, Zone.Hand); Assert.Equal(to == Zone.Battlefield && In(game, it) == Zone.Battlefield, CanCast(game, held));
    }

    [Fact]
    public void Ravens_Run_Dragoon_dodges_the_black()
    {
        var them = new Do(); var game = Start(null, them); var it = Put(game, "Raven's Run Dragoon"); Put(game, Creature("Shade", cost: "{B}{G}"), P1); Put(game, Creature("Green"), P1); Assert.Equal(("Green>Raven's Run Dragoon", "3/3"), (Blocks(game, them, it), PT(game, it)));
    }

    [Fact]
    public void Echo_Tracer_bounces_as_it_is_turned_up()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); Cast(game, "Echo Tracer"); Assert.Equal(Zone.Battlefield, In(game, foe)); var it = CastAs(game, "Echo Tracer", -3); Assert.Equal((true, "2/2", 17), (It(game, it).FaceDown, PT(game, it), Pool(game) - 17));
        game.Emit(new PriorityGiven(P0)); game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0); Settle(game); Assert.Equal((false, Zone.Hand, 1), (It(game, it).FaceDown, In(game, foe), Hand(game, P1)));
    }

    [Fact]
    public void Coastal_Piracy_draws_for_each_creature()
    {
        var me = new Do(); var game = Start(me); Put(game, "Coastal Piracy"); var a = Put(game, Creature("A", 5, 5)); var b = Put(game, Creature("B")); var foe = Put(game, Creature("Foe"), P1); Attack(game, a, b); Clash(game); Assert.Equal(2, Hand(game)); Hit(game, a, P1, 1, false); Hit(game, foe, P0, 1); Assert.Equal(2, Hand(game)); me.Refuse = true; Hit(game, a, P1, 1); Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hivis_holds_a_dragon_while_he_stays_tapped(bool stay)
    {
        var me = new Do("Bear|Drake", yes: !stay); var game = Start(me); var it = Put(game, "Hivis of the Scale"); Put(game, Creature("Bear"), P1); Mana(game); Assert.False(Can(game, it)); var dragon = Put(game, Creature("Drake", 5, 5, "Dragon"), P1); Use(game, it); Assert.Equal((P0, true), (It(game, dragon).Controller, It(game, it).Tapped));
        Wakes(game, P1); Assert.Equal(P0, It(game, dragon).Controller); var asks = me.Asked.Count; Wakes(game, P0); Assert.Equal((stay ? P0 : P1), It(game, dragon).Controller); Assert.True(It(game, it).Tapped == stay, string.Join("/", me.Asked.Skip(asks))); if (stay) { game.Emit(new ControlChanged(it, P1)); Settle(game); Assert.Equal(P1, It(game, dragon).Controller); }
    }

    [Fact]
    public void Impact_Resonance_divides_the_greatest_damage()
    {
        var game = Start(new Do("A|B")); var a = Put(game, Creature("A", 2, 9), P1); var b = Put(game, Creature("B", 2, 9), P1); var bear = Put(game, Bear); Hit(game, bear, P1, 3, false); Hit(game, bear, a, 2); Cast(game, "Impact Resonance"); Assert.Equal((5, 17), (Hurt(game, a) + Hurt(game, b), Life(game, P1))); Assert.True(Hurt(game, b) > 0);
        Next(game, P1); Next(game, P0); Cast(game, "Impact Resonance"); Assert.Equal(0, Hurt(game, a) + Hurt(game, b));
    }

    [Theory]
    [InlineData(5, 20)]
    [InlineData(4, 18)]
    public void Seraph_of_New_Capenna_turns_for_black_or_life(int black, int life)
    {
        var game = Start(new Do(picks: "Sol Ring")); var it = Put(game, "Seraph of New Capenna // Seraph of New Phyrexia"); game.Emit(new StepBegan(Step.Upkeep, P0)); Mana(game); Assert.False(Can(game, it)); game.Emit(new StepBegan(Step.Main1, P0)); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, black == 5 ? Color.Black : null, black));
        game.Take(Abilities(game, it).First(), P0); Settle(game); Assert.Equal((true, "3/3", life, true), (It(game, it).Transformed, PT(game, it), Life(game), Has(game, it, "Flying")));
        var ring = Put(game, "Sol Ring"); Attack(game, it); Assert.Equal(("5/4", Zone.Graveyard), (PT(game, it), In(game, ring))); game.Emit(new CombatEnded()); Attack(game, it); Assert.Equal("5/4", PT(game, it)); Next(game, P1); Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Gatekeeper_Gargoyle_counts_gates()
    {
        var game = Start(); Put(game, "Izzet Guildgate"); Put(game, "Azorius Guildgate"); Put(game, "Izzet Guildgate", P1); Put(game, "Forest"); var it = Cast(game, "Gatekeeper Gargoyle"); Assert.Equal(("5/5", 2, true), (PT(game, it), Counters(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(5, 0, 2)]
    [InlineData(4, 1, 0)]
    [InlineData(0, 0, 2)]
    public void Steel_Exemplar_is_smaller_for_two_colors(int green, int red, int counters)
    {
        var game = Start(); var it = Put(game, "Steel Exemplar", P0, Zone.Hand); game.Emit(green == 0 ? new ManaAdded(P0, null, 5) : new ManaAdded(P0, Color.Green, green)); if (red > 0) game.Emit(new ManaAdded(P0, Color.Red, red)); CastIt(game, it); Assert.Equal((counters, true), (Counters(game, it), Has(game, it, "Trample")));
        Assert.Equal(2, Counters(game, Enter(game, "Steel Exemplar")));
    }

    [Fact]
    public void The_Darkness_Crystal_takes_their_dead()
    {
        var game = Start(new Do("Foe")); var it = Put(game, "The Darkness Crystal"); var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Creature("Mine")); var token = Put(game, Creature("Token") with { IsToken = true }, P1); Dies(game, mine); Dies(game, token); Assert.Equal((Zone.Graveyard, 20), (In(game, mine), Life(game)));
        Hit(game, it, foe, 2); Assert.Equal((Zone.Exile, 22), (In(game, foe), Life(game))); Put(game, Creature("Foe"), P1, Zone.Exile); Use(game, it); Assert.Equal((Zone.Battlefield, P0, true, "4/4"), (In(game, foe), It(game, foe).Controller, It(game, foe).Tapped, PT(game, foe)));
        var dark = Put(game, Creature("Dark", cost: "{2}{B}"), P0, Zone.Hand); Assert.True(CanPay(game, dark, 2, Color.Black)); Assert.False(CanPay(game, dark, 1, Color.Black)); var pure = Put(game, Creature("Pure", cost: "{B}{B}"), P0, Zone.Hand); Assert.False(CanPay(game, pure, 1, Color.Black)); var green = Put(game, Creature("Green", cost: "{2}{G}"), P0, Zone.Hand); Assert.False(CanPay(game, green, 2, Color.Green));
    }

    [Fact]
    public void Banishing_Betrayal_bounces_and_surveils()
    {
        var game = Start(new Do("Forest|Foe")); Put(game, "Forest", P1); var foe = Put(game, Creature("Foe"), P1); var top = Top(game, Bear); Cast(game, "Banishing Betrayal"); Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, foe), In(game, top)));
    }

    [Theory]
    [InlineData(3, "5/2")]
    [InlineData(0, "2/2")]
    public void Moodmark_Painter_counts_your_dead(int dead, string size)
    {
        var game = Start(new Do("Mine")); var mine = Put(game, Creature("Mine")); Mills(game, dead); Mills(game, 2, P1); Put(game, "Shock", P0, Zone.Graveyard); Cast(game, "Moodmark Painter"); Assert.Equal((size, true), (PT(game, mine), Has(game, mine, "Menace"))); Mills(game, 1); Assert.Equal(size, PT(game, mine)); Next(game, P1); Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Menace")));
    }

    [Fact]
    public void Chatterstorm_counts_both_players_spells()
    {
        var game = Start(new Do("P1"), new Do("P0")); Cast(game, "Shock"); Cast(game, "Shock", P1); Cast(game, "Chatterstorm"); Assert.Equal(3, On(game, "Squirrel")); Cast(game, "Chatterstorm"); Assert.Equal(3 + 4, On(game, "Squirrel")); Next(game, P1); Next(game, P0); Cast(game, "Chatterstorm"); Assert.Equal(8, On(game, "Squirrel")); var one = Tokens(game)[0].Id; Assert.Equal(("1/1", "Green"), (PT(game, one), Hues(game, one)));
    }

    [Theory]
    [InlineData("deathtouch")]
    [InlineData("lifelink")]
    public void Viper_helps_a_lone_attacker(string which)
    {
        var game = Start(new Do(says: which)); var it = Put(game, "Viper, Cruel Conspirator"); var a = Put(game, Creature("A")); var b = Put(game, Creature("B")); Mana(game); Assert.False(Can(game, it)); Attack(game, a, b); Mana(game); Assert.False(Can(game, it)); game.Emit(new CombatEnded());
        Attack(game, a); Assert.Equal(2, Abilities(game, it).Count); Use(game, it, "gets"); Use(game, it, "choice"); Assert.Equal(("3/3", which == "deathtouch", which == "lifelink", "2/2"), (PT(game, a), Has(game, a, "Deathtouch"), Has(game, a, "Lifelink"), PT(game, b))); Next(game, P1); Assert.Equal(("2/2", false, false), (PT(game, a), Has(game, a, "Deathtouch"), Has(game, a, "Lifelink")));
        game.Emit(new CombatEnded()); var foe = Put(game, Creature("Foe"), P1); Attack(game, foe); Use(game, it, "+1/+1"); Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Errant_copies_what_wasnt_cast()
    {
        var me = new Do("P1"); var game = Start(me); var it = Cast(game, "Errant, Street Artist"); Assert.True(Has(game, it, "Haste") && Has(game, it, "Defender") && Has(game, it, "Flash")); Cast(game, "Shock", settle: false); Mana(game); Assert.False(Can(game, it)); Settle(game); Assert.Equal(18, Life(game, P1));
        Cast(game, "Grapeshot", settle: false); game.CheckStateAndTriggers(); game.ResolveStack(1); Assert.True(game.State.Stack.Count >= 3); Mana(game); game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.Equal(18 - 4, Life(game, P1)); Assert.True(It(game, it).Tapped);
    }

    [Theory]
    [InlineData("Glorious Anthem", true, 1)]
    [InlineData("Mind's Eye", false, 0)]
    [InlineData("Ornithopter", false, 0)]
    [InlineData("Forest", false, 0)]
    public void Thief_of_Existence_steals_as_it_is_cast(string at, bool gone, int drawn)
    {
        var game = Start(new Do(at, few: true)); game.Emit(new ManaAdded(P0, null, 4)); var target = Put(game, at, P1); Put(game, "Sol Ring"); var it = Cast(game, "Thief of Existence", settle: false); Assert.Equal(Zone.Stack, In(game, it)); game.CheckStateAndTriggers(); game.ResolveStack(1); Assert.Equal((gone ? Zone.Exile : Zone.Battlefield, Zone.Stack), (In(game, target), In(game, it)));
        Settle(game); Assert.Equal(("3/4", ""), (PT(game, it), Hues(game, it))); Dies(game, it); Assert.Equal((drawn, 0), (Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Al_abaras_Carpet_stops_the_walkers()
    {
        var game = Start(); var it = Put(game, "Al-abara's Carpet"); var walk = Put(game, Creature("Walk", 3, 3), P1); var fly = Put(game, "Wind Drake", P1); var idle = Put(game, Creature("Idle"), P1); var bear = Put(game, Creature("Mine", 2, 9)); Next(game, P1); Attack(game, walk, fly); Use(game, it); Hit(game, walk, P0, 3); Hit(game, walk, P0, 3, false); Assert.Equal(20, Life(game)); Hit(game, fly, P0, 2); Assert.Equal(18, Life(game)); Hit(game, idle, P0, 2, false); Assert.Equal(16, Life(game)); Hit(game, walk, bear, 3); Assert.Equal(3, Hurt(game, bear));
        Next(game, P0); Next(game, P1); game.Emit(new CombatEnded()); Attack(game, walk); Hit(game, walk, P0, 3); Assert.Equal(13, Life(game));
    }

    [Fact]
    public void Fight_for_the_Throne_grows_then_fights()
    {
        var game = Start(new Do("Mine|Foe")); var mine = Put(game, Creature("Mine")); var foe = Put(game, Creature("Foe", 2, 3), P1); Cast(game, "Fight for the Throne"); Assert.Equal((1, 2, Zone.Graveyard), (Counters(game, mine), Hurt(game, mine), In(game, foe)));
    }

    [Fact]
    public void Honor_of_the_Pure_helps_your_white_creatures()
    {
        var game = Start(); Put(game, "Honor of the Pure"); var a = Put(game, Creature("A", cost: "{W}{G}")); var b = Put(game, Creature("B")); var c = Put(game, Creature("C", cost: "{W}"), P1); Assert.Equal(("3/3", "2/2", "2/2"), (PT(game, a), PT(game, b), PT(game, c)));
    }

    [Fact]
    public void First_Slivers_Chosen_exalts_for_each_sliver()
    {
        var game = Start(); var it = Put(game, "First Sliver's Chosen"); var other = Put(game, Creature("Sliver", type: "Sliver")); Put(game, Creature("Theirs", type: "Sliver"), P1); var bear = Put(game, Bear); Attack(game, bear); Assert.Equal("4/4", PT(game, bear)); game.Emit(new CombatEnded()); Next(game, P0); Attack(game, bear, it); Assert.Equal(("2/2", "3/3", "2/2"), (PT(game, bear), PT(game, it), PT(game, other)));
    }

    [Fact]
    public void Blaster_gives_modular_to_the_others()
    {
        var game = Start(new Do("Friend")); var it = Put(game, "Blaster, Combat DJ // Blaster, Morale Booster"); Assert.Equal("3/3", PT(game, it)); var bot = Put(game, Art(Creature("Bot", 1, 1))); Settle(game); var copter = Cast(game, "Smuggler's Copter"); var friend = Put(game, Art(Creature("Friend", 1, 1)) with { IsToken = true }); var bear = Cast(game, Bear);
        Assert.Equal((1, 1, 0, 0, 0), (Counters(game, bot), Counters(game, copter), Counters(game, friend), Counters(game, bear), Counters(game, it)));
    }

    [Fact]
    public void Blaster_hands_the_counters_of_the_dead_on()
    {
        var game = Start(new Do("Friend")); var it = Put(game, "Blaster, Combat DJ // Blaster, Morale Booster"); var bot = Put(game, Art(Creature("Bot", 1, 1))); var copter = Put(game, "Smuggler's Copter"); var friend = Put(game, Art(Creature("Friend", 1, 1)) with { IsToken = true });
        Count(game, bot, "+1/+1", 2 - Counters(game, bot)); Count(game, copter, "+1/+1", 1 - Counters(game, copter)); Dies(game, bot); Assert.Equal(2, Counters(game, friend)); Dies(game, copter); Assert.Equal((3, false), (Counters(game, friend), It(game, it).Transformed));
        var plain = Put(game, Creature("Plain")); Count(game, plain, "+1/+1", 2); Dies(game, plain); Assert.Equal(3, Counters(game, friend));
    }

    [Fact]
    public void Blaster_converts_as_you_put_counters_on_him()
    {
        var game = Start(new Do("Blaster, Combat DJ")); var it = Put(game, "Blaster, Combat DJ // Blaster, Morale Booster"); Cast(game, "Battlegrowth"); Assert.Equal((true, 1), (It(game, it).Transformed, Counters(game, it)));
        game = Start(null, new Do("Blaster, Combat DJ")); it = Put(game, "Blaster, Combat DJ // Blaster, Morale Booster"); Cast(game, "Battlegrowth", P1); Assert.Equal((false, 1), (It(game, it).Transformed, Counters(game, it)));
    }

    [Theory]
    [InlineData(3, 3, true)]
    [InlineData(1, 1, false)]
    public void Blaster_Morale_Booster_hands_out_his_counters(int x, int moved, bool converts)
    {
        var game = Start(new Do("Sol Ring", number: x)); var it = CastAs(game, "Blaster, Combat DJ // Blaster, Morale Booster", Game.ConvertedCast); Assert.Equal((true, 3, "Artifact/"), (It(game, it).Transformed, Counters(game, it), Types(game, it))); var ring = Put(game, "Sol Ring"); Use(game, it, "move"); Assert.Equal((moved, 3 - moved, !converts, true), (Counters(game, ring), Counters(game, it), It(game, it).Transformed, Has(game, ring, "Haste")));
        if (converts) return; Dies(game, it); Assert.Equal(1, Counters(game, ring)); game.Emit(new StepBegan(Step.Upkeep, P0));
    }

    [Fact]
    public void Blaster_Morale_Booster_leaves_his_counters_to_a_creature()
    {
        var game = Start(new Do("Bot")); var it = CastAs(game, "Blaster, Combat DJ // Blaster, Morale Booster", Game.ConvertedCast); var bot = Put(game, Art(Creature("Bot")), P1); Dies(game, it); Assert.Equal(3, Counters(game, bot));
    }

    [Fact]
    public void Colossus_of_Akros_wakes_once()
    {
        var game = Start(); var it = Put(game, "Colossus of Akros"); Put(game, Bear); Assert.Equal("Test Bear>P1", Declared(game)); Use(game, it); Assert.Equal((10, "20/20", true, true), (Counters(game, it), PT(game, it), Has(game, it, "Trample"), Has(game, it, "Defender"))); Use(game, it); Assert.Equal(10, Counters(game, it)); Next(game, P1); Next(game, P0); Assert.Contains("Colossus of Akros>P1", Declared(game)); game.Destroy(it); Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Military_Discipline_strikes_first_for_a_turn()
    {
        var game = Start(new Do("Mine")); var mine = Put(game, Creature("Mine")); game.Emit(new StepBegan(Step.Upkeep, P1)); Cast(game, "Military Discipline"); Assert.Equal(("3/2", true), (PT(game, mine), Has(game, mine, "FirstStrike"))); Next(game, P1); Assert.Equal(("3/2", false), (PT(game, mine), Has(game, mine, "FirstStrike")));
    }

    [Theory]
    [InlineData("Meal", true)]
    [InlineData("Loathsome Curator", true)]
    [InlineData("", false)]
    public void Loathsome_Curator_kills_for_a_creature(string eaten, bool kills)
    {
        var game = Start(new Do("Four|Mine|Foe", yes: eaten != "", few: eaten == "", picks: eaten)); Put(game, Creature("Four", cost: "{3}{G}"), P1); Put(game, Creature("Mine")); var meal = Put(game, Creature("Meal")); var foe = Put(game, Creature("Foe", cost: "{2}{G}"), P1);
        var it = Cast(game, "Loathsome Curator"); Assert.Equal((kills ? Zone.Graveyard : Zone.Battlefield, eaten == "Meal" ? Zone.Graveyard : Zone.Battlefield, eaten == "Loathsome Curator" ? Zone.Graveyard : Zone.Battlefield), (In(game, foe), In(game, meal), In(game, it))); if (eaten != "Loathsome Curator") Assert.Equal(("5/4", true), (PT(game, it), Has(game, it, "Menace")));
    }

    [Fact]
    public void Abzan_Devotee_makes_one_mana_a_turn_and_returns()
    {
        var game = Start(new Do(says: "{W}|White")); var it = Put(game, "Abzan Devotee"); Mana(game); var made = Abilities(game, it); Assert.Single(made); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, null, 1)); game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.Equal((1, 0), (Pool(game), game.P0().Pool.Of(Color.Red) + game.P0().Pool.Of(Color.Blue)));
        Mana(game); Assert.False(Can(game, it)); Dies(game, it); Use(game, it); Assert.Equal(Zone.Hand, In(game, it)); it = Put(game, "Abzan Devotee"); Assert.False(It(game, it).Tapped); Next(game, P1); Mana(game); Assert.True(Can(game, it));
    }

    [Theory]
    [InlineData(4, "creatures|discard|loses", 1, 2, 17)]
    [InlineData(3, "discard", 0, 2, 20)]
    [InlineData(3, "loses", 0, 0, 17)]
    [InlineData(3, "creatures", 1, 0, 20)]
    public void Lets_Play_a_Game_plays_all_with_delirium(int types, string modes, int shrunk, int discarded, int life)
    {
        var me = new Do(says: modes, number: modes.Split('|').Length); var game = Start(me); foreach (var card in new[] { "Ornithopter", "Shock", "Divination" }.Take(types - 1)) Put(game, card, P0, Zone.Graveyard);
        foreach (var card in new[] { "Glorious Anthem", "Forest" }) Put(game, card, P1, Zone.Graveyard); var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Creature("Mine")); for (var i = 0; i < 3; i++) Put(game, "Forest", P1, Zone.Hand);
        Cast(game, "Let's Play a Game"); Assert.True((shrunk == 1 ? "1/1" : "2/2", 3 - discarded, life, 40 - life, "2/2") == (PT(game, foe), Hand(game, P1), Life(game, P1), Life(game), PT(game, mine)), string.Join("/", me.Asked) + PT(game, foe) + Hand(game, P1) + Life(game, P1));
    }

    [Fact]
    public void Ashling_loots_and_turns_and_makes_dear_mana()
    {
        var me = new Do(picks: "Chaff"); var game = Start(me); var chaff = Put(game, Creature("Chaff"), P0, Zone.Hand); var it = Enter(game, "Ashling, Rekindled // Ashling, Rimebound"); Assert.Equal((Zone.Graveyard, 1, "1/3"), (In(game, chaff), Hand(game), PT(game, it)));
        Next(game, P1); game.Emit(new ManaAdded(P0, Color.Blue, 1)); Begin(game, Step.Main1, P1); Assert.False(It(game, it).Transformed); game.Emit(new TurnBegan(5, P0)); game.Emit(new ManaAdded(P0, Color.Blue, 1)); Begin(game, Step.Main1); Assert.True(It(game, it).Transformed);
        var small = Put(game, Creature("Small", cost: "{2}"), P0, Zone.Hand); var dear = Put(game, Creature("Dear", cost: "{4}"), P0, Zone.Hand); Assert.Equal(2, Assert.Single(game.P0().RestrictedList).Amount); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == small);
        game.Emit(new ManaAdded(P0, null, 2)); game.Emit(new PriorityGiven(P0)); Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == dear);
    }

    [Fact]
    public void Ashling_Rimebound_turns_back_and_loots_again()
    {
        var game = Start(new Do(picks: "Chaff")); var it = Turned(game, "Ashling, Rekindled // Ashling, Rimebound"); var chaff = Put(game, Creature("Chaff"), P0, Zone.Hand); game.Emit(new TurnBegan(3, P0)); game.Emit(new ManaAdded(P0, Color.Red, 1)); game.Emit(new StepBegan(Step.Main1, P0)); game.CheckStateAndTriggers(); Assert.True(game.State.Stack.Count is 1 or 2); Settle(game); Assert.Equal((false, Zone.Graveyard, 1), (It(game, it).Transformed, In(game, chaff), Hand(game)));
    }

    [Fact]
    public void Ashling_refused_draws_nothing_and_stays()
    {
        var game = Start(new Do(yes: false, few: true)); Put(game, Bear, P0, Zone.Hand); var it = Enter(game, "Ashling, Rekindled // Ashling, Rimebound"); Assert.Equal((1, 0), (Hand(game), game.P0().Graveyard.Count)); Mana(game); Begin(game, Step.Main1); Assert.Equal((false, 20), (It(game, it).Transformed, Pool(game)));
    }

    [Fact]
    public void The_Dominion_Bracelet_costs_less_for_the_strong()
    {
        var game = Start(new Do("Wearer")); var it = Put(game, "The Dominion Bracelet"); var wearer = Put(game, Creature("Wearer", 4, 4)); Use(game, it); Assert.Equal((wearer, "5/5"), (It(game, it).AttachedTo.Value, PT(game, wearer))); Assert.False(Affords(game, wearer, 9, null)); Assert.True(Affords(game, wearer, 10, null)); game.Emit(new StepBegan(Step.Upkeep, P0)); Assert.False(Affords(game, wearer, 15, null)); game.Emit(new StepBegan(Step.Main1, P0));
        Assert.True(Affords(game, wearer, 10, null)); game.Take(Abilities(game, wearer).Single(), P0); Settle(game); Assert.Equal((Zone.Exile, Zone.Battlefield, "4/4", 0), (In(game, it), In(game, wearer), PT(game, wearer), Pool(game)));
    }

    [Fact]
    public void The_Dominion_Bracelet_lets_you_decide_for_them()
    {
        var (me, them) = (new Do("Wearer", picks: "Yours|Test Bear"), new Do()); var game = Start(me, them); var it = Put(game, "The Dominion Bracelet"); var wearer = Put(game, Creature("Wearer", 14, 14)); Use(game, it); Use(game, wearer); Put(game, Creature("Yours"), P1, Zone.Hand);
        Next(game, P1); var (mine, asked) = (me.Asked.Count, them.Asked.Count); Cast(game, "Mind Rot", P1); Assert.Equal(asked, them.Asked.Count); Assert.True(me.Asked.Count > mine); Next(game, P0); Next(game, P1); asked = them.Asked.Count; Cast(game, "Shock", P1); Assert.True(them.Asked.Count > asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tazeem_Raptor_may_pick_up_a_land(bool yes)
    {
        var game = Start(new Do(yes: yes, picks: "Forest", few: !yes)); Put(game, "Plains", P1); var land = Put(game, "Forest"); var it = Cast(game, "Tazeem Raptor"); Assert.Equal((yes ? Zone.Hand : Zone.Battlefield, "2/2", true, 0), (In(game, land), PT(game, it), Has(game, it, "Flying"), Hand(game, P1)));
    }

    [Fact]
    public void Nantuko_Mentor_doubles_power_once()
    {
        var game = Start(new Do("Foe")); var it = Put(game, "Nantuko Mentor"); var foe = Put(game, Creature("Foe", 3, 1), P1); Mana(game); game.Take(Abilities(game, it).Single(), P0); Count(game, foe, "+1/+1", 1); Settle(game); Assert.Equal(("8/6", true), (PT(game, foe), It(game, it).Tapped)); Count(game, foe, "+1/+1", 1); Assert.Equal("9/7", PT(game, foe)); Next(game, P1); Assert.Equal("5/3", PT(game, foe));
    }

    [Fact]
    public void Cloud_Djinn_blocks_only_fliers()
    {
        var them = new Do(); var game = Start(null, them); var it = Put(game, "Cloud Djinn", P1); var walk = Put(game, Creature("Walk")); var fly = Put(game, "Wind Drake"); Assert.Equal(("Cloud Djinn>Wind Drake", "5/4", true), (Blocks(game, them, walk, fly), PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void District_Mascot_grows_when_ridden()
    {
        var game = Start(new Do("Sol Ring")); var it = Cast(game, "District Mascot"); Assert.Equal(("1/1", 1), (PT(game, it), Counters(game, it))); game.Emit(new SummoningSicknessCleared(P0)); Attack(game, it); Assert.Equal(1, Counters(game, it)); game.Emit(new CombatEnded()); game.Emit(new StepBegan(Step.Main1, P0));
        var ring = Put(game, "Sol Ring", P1); Mana(game); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("Destroy", StringComparison.OrdinalIgnoreCase)); var rider = Put(game, Bear); Use(game, it, "saddle"); Assert.True(It(game, rider).Tapped); Attack(game, it); Assert.Equal(2, Counters(game, it)); Use(game, it, "destroy"); Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, ring), In(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Summoners_Pact_is_paid_at_your_next_upkeep(bool pays)
    {
        var game = Start(new Do(picks: "Air Elemental|Test Bear")); Top(game, Bear); Top(game, "Air Elemental"); var it = Cast(game, "Summoner's Pact", each: 0); Assert.Equal("Test Bear", Held(game)); Assert.Equal(Zone.Graveyard, In(game, it)); Next(game, P1, Step.Upkeep); Assert.False(game.P0().Lost); game.Emit(new PoolEmptied(P0)); if (pays) game.Emit(new ManaAdded(P0, Color.Green, 4));
        game.Emit(new TurnBegan(4, P0)); if (pays) game.Emit(new ManaAdded(P0, Color.Green, 4)); Begin(game, Step.Upkeep); Assert.Equal((!pays, 0), (game.P0().Lost, pays ? Pool(game) % 4 : 0)); if (!pays) return; game.Emit(new PoolEmptied(P0)); Next(game, P1); Next(game, P0, Step.Upkeep); Assert.False(game.P0().Lost);
    }

    [Theory]
    [InlineData("mine", 1)]
    [InlineData("gone", 1)]
    [InlineData("theirs", 0)]
    [InlineData("entered", 1)]
    [InlineData("minus", 0)]
    [InlineData("earlier", 0)]
    public void Fairgrounds_Trumpeter_hears_of_counters(string what, int more)
    {
        var game = Start(new Do("Host")); var it = Put(game, "Fairgrounds Trumpeter"); var host = Put(game, Creature("Host"), what == "theirs" ? P1 : P0); if (what == "entered") Cast(game, "District Mascot"); else Count(game, host, what == "minus" ? "-1/-1" : "+1/+1", 1); if (what == "gone") Dies(game, host); if (what == "earlier") { Next(game, P1); }
        Begin(game, Step.End, P1); Assert.Equal(more, Counters(game, it)); Begin(game, Step.End, P0); Assert.Equal(more == 1 ? 2 : 0, Counters(game, it));
    }

    [Fact]
    public void Second_Thoughts_exiles_an_attacker_and_draws()
    {
        var game = Start(new Do("Idle|Foe")); Put(game, Creature("Idle"), P1); var held = Put(game, "Second Thoughts", P0, Zone.Hand); Assert.False(CanCast(game, held)); Next(game, P1); var foe = Put(game, Creature("Foe"), P1); Attack(game, foe); game.Emit(new PoolEmptied(P0)); Cast(game, "Second Thoughts"); Assert.Equal((Zone.Exile, 2), (In(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(4, true)]
    public void Blazing_Hope_needs_power_as_your_life(int life, bool can)
    {
        var game = Start(new Do("Foe")); game.ChangeLife(P0, life - 20, "test"); game.ChangeLife(P1, -19, "test"); var foe = Put(game, Creature("Foe", 4, 4), P1); var held = Put(game, "Blazing Hope", P0, Zone.Hand); Assert.Equal(can, CanCast(game, held)); if (!can) return; CastIt(game, held); Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Juvenile_Mist_Dragon_holds_one_of_theirs()
    {
        var me = new Do("Mine|Foe"); var game = Start(me); Put(game, Creature("Mine")); var foe = Put(game, Creature("Foe"), P1); var other = Put(game, Creature("Other"), P1); game.Emit(new Tapped(other)); var it = Cast(game, "Juvenile Mist Dragon"); Assert.Equal((true, "4/3", true), (It(game, foe).Tapped, PT(game, it), Has(game, it, "Flying"))); Assert.Contains(me.Asked, x => x.Contains("[0-1]") && !x.Contains("Mine"));
        Wakes(game, P1); Assert.Equal((true, false), (It(game, foe).Tapped, It(game, other).Tapped)); Wakes(game, P0); Wakes(game, P1); Assert.False(It(game, foe).Tapped);
    }

    [Fact]
    public void Mobilization_keeps_all_soldiers_awake()
    {
        var game = Start(); var it = Put(game, "Mobilization"); var theirs = Put(game, Creature("Foe", type: "Soldier"), P1); var bear = Put(game, Bear); Use(game, it); var token = Tokens(game).Single().Id; Assert.Equal((true, true, false, "1/1", "White", "Creature/Soldier"), (Has(game, theirs, "Vigilance"), Has(game, token, "Vigilance"), Has(game, bear, "Vigilance"), PT(game, token), Hues(game, token), Types(game, token)));
    }

    [Fact]
    public void Pull_Through_the_Weft_returns_two_and_two()
    {
        var game = Start(new Do("Shock|Sol Ring|Test Bear|Forest|Taiga")); var ids = new[] { "Shock", "Sol Ring", "Serra Angel", "Forest", "Taiga", "Island" }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToArray(); var theirs = Put(game, "Sol Ring", P1, Zone.Graveyard); var bear = Put(game, Bear, P0, Zone.Graveyard);
        Cast(game, "Pull Through the Weft"); Assert.Equal("Graveyard,Hand,Graveyard,Battlefield,Battlefield,Graveyard,Graveyard,Hand", Zones(game, [.. ids, theirs, bear])); Assert.Equal((true, P0), (It(game, ids[3]).Tapped, It(game, ids[4]).Controller));
        game = Start(new Do("Forest")); var land = Put(game, "Forest", P0, Zone.Graveyard); Cast(game, "Pull Through the Weft"); Assert.Equal(Zone.Battlefield, In(game, land));
    }

    [Fact]
    public void Searchlight_Geist_grows_deadly()
    {
        var game = Start(); var it = Put(game, "Searchlight Geist"); Assert.Equal((false, true, "2/1"), (Has(game, it, "Deathtouch"), Has(game, it, "Flying"), PT(game, it))); Use(game, it); var big = Put(game, Creature("Big", 1, 9), P1); Hit(game, it, big, 1); Assert.Equal(Zone.Graveyard, In(game, big)); Next(game, P1); Assert.False(Has(game, it, "Deathtouch"));
    }

    [Fact]
    public void Pinnacle_Starcage_holds_the_small_and_gives_them_back()
    {
        var game = Start(); var bear = Put(game, Bear); var ring = Put(game, "Sol Ring", P1); var angel = Put(game, "Serra Angel", P1); var land = Put(game, "Forest"); var anthem = Put(game, Thing("Ward", "{1}", "Enchantment")); var it = Cast(game, "Pinnacle Starcage"); Assert.Equal("Exile,Exile,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, bear, ring, angel, land, anthem, it));
        Dies(game, it); Assert.Equal((Zone.Battlefield, Zone.Battlefield, P0, P1), (In(game, bear), In(game, ring), It(game, bear).Controller, It(game, ring).Controller));
    }

    [Fact]
    public void Pinnacle_Starcage_makes_robots_of_the_held()
    {
        var game = Start(); var bear = Put(game, Bear); var ring = Put(game, "Sol Ring", P1); var token = Put(game, Creature("Token") with { IsToken = true }, P1); var it = Cast(game, "Pinnacle Starcage"); var far = Put(game, Creature("Far"), P1, Zone.Exile); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.White, 8)); game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Exile", Zones(game, bear, ring, it, far)); Assert.Equal((1, 1, 2), (game.P1().Graveyard.Count, game.P0().Graveyard.Count(x => x == bear), Tokens(game).Count)); var robot = Tokens(game)[0].Id; Assert.Equal(("2/2", "", "Artifact Creature/Robot"), (PT(game, robot), Hues(game, robot), Types(game, robot))); Assert.True(token.Value > 0);
    }

    [Theory]
    [InlineData("Vampire", true)]
    [InlineData("Bear", false)]
    public void Wedding_Invitation_lets_a_guest_pass(string type, bool link)
    {
        var them = new Do(); var game = Start(new Do("Guest"), them); var guest = Put(game, Creature("Guest", type: type)); Put(game, Bear, P1); var it = Cast(game, "Wedding Invitation"); Assert.Equal(1, Hand(game)); Use(game, it); Assert.Equal((Zone.Graveyard, link, ""), (In(game, it), Has(game, guest, "Lifelink"), Blocks(game, them, guest))); game.Emit(new CombatEnded()); Next(game, P1); Next(game, P0); Assert.Equal((false, "Test Bear>Guest"), (Has(game, guest, "Lifelink"), Blocks(game, them, guest)));
    }

    [Fact]
    public void Frostpeak_Yeti_needs_snow_mana()
    {
        var them = new Do(); var game = Start(null, them); var it = Put(game, "Frostpeak Yeti"); Put(game, Bear, P1); for (var i = 0; i < 3; i++) Put(game, "Island"); Assert.Equal("3/3", PT(game, it)); game.Emit(new PoolEmptied(P0)); Assert.False(Can(game, it)); Put(game, "Snow-Covered Forest"); Assert.True(Can(game, it)); game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Snow-Covered Forest").Tapped);
        Assert.Equal("", Blocks(game, them, it)); game.Emit(new CombatEnded()); Next(game, P1); Next(game, P0); Assert.Equal("Test Bear>Frostpeak Yeti", Blocks(game, them, it));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(3, 2)]
    [InlineData(9, 1)]
    public void Overwhelming_Remorse_is_cheaper_by_the_dead(int dead, int cost)
    {
        var game = Start(new Do("Garruk, Primal Hunter|Foe")); Mills(game, dead); Mills(game, 3, P1); Put(game, "Shock", P0, Zone.Graveyard); Put(game, Creature("Foe"), P1); var walker = Put(game, "Garruk, Primal Hunter", P1); Loyal(game, walker, 3); var held = Put(game, "Overwhelming Remorse", P0, Zone.Hand); if (cost > 1) Assert.False(CanPay(game, held, cost - 1, Color.Black)); else Assert.False(CanPay(game, held, 1, null)); Assert.True(CanPay(game, held, cost, Color.Black)); CastIt(game, held); Assert.Equal(Zone.Exile, In(game, walker));
    }

    [Fact]
    public void Unconventional_Tactics_rises_with_a_zombie()
    {
        var me = new Do("Mine"); var game = Start(me); var mine = Put(game, Creature("Mine")); var it = Cast(game, "Unconventional Tactics"); Assert.Equal(("5/5", true, Zone.Graveyard), (PT(game, mine), Has(game, mine, "Flying"), In(game, it))); Next(game, P1); Assert.Equal("2/2", PT(game, mine));
        Mana(game); Put(game, Creature("Theirs", type: "Zombie"), P1); Settle(game); Put(game, Bear); Settle(game); Assert.Equal(Zone.Graveyard, In(game, it)); game.Emit(new PoolEmptied(P0)); Put(game, Creature("Z", type: "Zombie")); Settle(game); Assert.Equal(Zone.Graveyard, In(game, it)); game.Emit(new ManaAdded(P0, Color.White, 1)); Put(game, Creature("Z", type: "Zombie")); Settle(game); Assert.Equal((Zone.Hand, 0), (In(game, it), Pool(game)));
    }

    [Fact]
    public void Vorinclex_finds_forests_and_evolves()
    {
        var me = new Do(picks: "Taiga|Forest|Milled 1|Milled 2"); var game = Start(me); Top(game, "Taiga"); Top(game, "Plains"); var it = Enter(game, "Vorinclex // The Grand Evolution"); Assert.Equal(("Forest|Taiga", "6/6", true, true), (Held(game), PT(game, it), Has(game, it, "Reach"), Has(game, it, "Trample"))); Empty(game, P0);
        for (var i = 11; i > 0; i--) Top(game, Creature("Milled " + i)); game.Emit(new StepBegan(Step.Upkeep, P0)); Mana(game); Assert.False(Can(game, it)); game.Emit(new StepBegan(Step.Main1, P0)); Use(game, it); Assert.Equal((true, 1, 8, 1, 1), (It(game, it).Transformed, Counters(game, it, "lore"), game.P0().Graveyard.Count, On(game, "Milled 1"), On(game, "Milled 2"))); Assert.Equal("Enchantment/Saga", Types(game, it));
    }

    [Fact]
    public void The_Grand_Evolution_shares_counters_and_fights_and_comes_home()
    {
        var me = new Do("A|B|Foe", picks: "Taiga|Forest"); var game = Start(me); var it = Turned(game, "Vorinclex // The Grand Evolution"); var a = Put(game, Creature("A")); var b = Put(game, Creature("B")); var foe = Put(game, Creature("Foe", 1, 1), P1); game.Emit(new CountersChanged(it, "lore", 1 - Counters(game, it, "lore"))); Settle(game);
        game.Emit(new CountersChanged(it, "lore", 2 - Counters(game, it, "lore"))); Settle(game); Assert.Equal(7, Counters(game, a) + Counters(game, b)); Assert.True(Counters(game, a) > 0 && Counters(game, b) > 0); Assert.Equal(0, Counters(game, foe)); Empty(game, P0);
        game.Emit(new CountersChanged(it, "lore", 1)); Settle(game); Assert.Equal((Zone.Battlefield, false, "6/6", 2), (In(game, it), It(game, it).Transformed, PT(game, it), Hand(game))); Assert.Equal(0, Counters(game, it, "lore")); Mana(game); Use(game, a); Assert.Equal(Zone.Graveyard, In(game, foe)); Put(game, Creature("Foe"), P1); Next(game, P1); Mana(game); Assert.False(Can(game, a));
    }

    [Fact]
    public void Hunting_Cheetah_finds_a_forest()
    {
        var me = new Do(picks: "Taiga|Forest"); var game = Start(me); Bare(game, P0); Top(game, "Plains"); var it = Put(game, "Hunting Cheetah"); Hit(game, it, P1, 2, false); Assert.Equal(0, Hand(game)); Top(game, "Taiga"); Hit(game, it, P1, 2); Assert.Equal("Taiga", Held(game)); Top(game, "Forest"); Hit(game, it, P0, 1); Assert.Equal(1, Hand(game)); me.Refuse = true; Hit(game, it, P1, 1); Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Mindculling_draws_and_makes_them_choose()
    {
        var game = Start(new Do("P1"), new Do(picks: "Forest|Island")); foreach (var x in new[] { "Shock", "Forest", "Opt", "Island" }) Put(game, x, P1, Zone.Hand); Cast(game, "Mindculling"); Assert.Equal((2, "Opt|Shock"), (Hand(game), Held(game, P1)));
    }

    [Fact]
    public void Samut_rewards_the_new()
    {
        var game = Start(); var it = Put(game, "Samut, Vizier of Naktamun"); var old = Put(game, Creature("Old")); Next(game, P1); Next(game, P0); var fresh = Put(game, Creature("New")); Attack(game, it, old, fresh); Clash(game); Assert.Equal((1, true), (Hand(game), Has(game, it, "FirstStrike") && Has(game, it, "Vigilance") && Has(game, it, "Haste"))); Hit(game, fresh, P1, 1, false); Assert.Equal(1, Hand(game)); Hit(game, old, P1, 1); Assert.Equal(1, Hand(game)); Blink(game, old); Hit(game, old, P1, 1); Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Teferis_Response_counters_and_destroys()
    {
        var game = Start(new Do(), new Do("Forest")); var land = Put(game, "Forest"); var port = Put(game, "Icy Manipulator", P1); var held = Put(game, "Teferi's Response", P0, Zone.Hand); var bolt = Put(game, "Stone Rain", P1, Zone.Hand); Next(game, P1); Assert.False(CanCast(game, held)); Mana(game, 4, P1); game.Take(Abilities(game, port, P1).First(), P1); Assert.True(CanCast(game, held)); CastIt(game, held); Assert.Equal((false, Zone.Graveyard, 2), (It(game, land).Tapped, In(game, port), Hand(game)));
        Mana(game, 4, P1); CastIt(game, bolt, P1, settle: false); Cast(game, "Teferi's Response"); Assert.Equal((Zone.Battlefield, Zone.Graveyard, 4), (In(game, land), In(game, bolt), Hand(game)));
    }

    [Fact]
    public void Remote_Farm_is_spent_after_two()
    {
        var game = Start(); var (it, tapped) = Land(game, "Remote Farm"); Assert.Equal((true, 2), (tapped, Counters(game, it, "depletion"))); game.Emit(new Untapped(it)); game.Take(Abilities(game, it).Single(), P0); Assert.Equal((2, 1, Zone.Battlefield, 0), (game.P0().Pool.Of(Color.White), Counters(game, it, "depletion"), In(game, it), game.State.Stack.Count)); game.Emit(new Untapped(it)); game.Take(Abilities(game, it).Single(), P0); Settle(game); Assert.Equal((4, Zone.Graveyard), (game.P0().Pool.Of(Color.White), In(game, it)));
        game = Start(); it = Put(game, "Remote Farm"); game.Emit(new Untapped(it)); Count(game, it, "depletion", 2 - Counters(game, it, "depletion")); var spell = Put(game, Creature("Pure", cost: "{W}{W}"), P0, Zone.Hand); game.Emit(new PriorityGiven(P0)); CastIt(game, spell); Assert.Equal((Zone.Battlefield, 1, true), (In(game, spell), Counters(game, it, "depletion"), It(game, it).Tapped));
    }

    [Theory]
    [InlineData("damage", 18, 0)]
    [InlineData("draw", 20, 1)]
    public void Missys_opponent_faces_a_choice(string says, int life, int drawn)
    {
        var them = new Do(says: says); var game = Start(null, them); Put(game, "Missy"); Dies(game, Put(game, Bear, P1)); Put(game, "Ornithopter"); Put(game, "Ornithopter", P1); Put(game, "Sol Ring"); Begin(game, Step.End, P1); Assert.Equal(20, Life(game, P1)); Begin(game, Step.End); Assert.True((life, drawn) == (Life(game, P1), Hand(game)), string.Join("/", them.Asked) + Life(game, P1) + Hand(game));
    }

    [Fact]
    public void Missy_turns_up_a_creature_and_not_herself()
    {
        var game = Start(); var it = Put(game, "Missy"); var dead = Put(game, Creature("Dead", 5, 5), P1); Dies(game, dead); Assert.Equal(("2/2", P0, true, true, "Artifact Creature/Cyberman", ""), (PT(game, dead), It(game, dead).Controller, It(game, dead).Tapped, It(game, dead).FaceDown, Types(game, dead), Hues(game, dead))); Dies(game, dead); Assert.Equal(Zone.Graveyard, In(game, dead)); Dies(game, it); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void House_Cartographer_survives_to_find_a_land(bool tapped, int found)
    {
        var game = Start(); Top(game, "Taiga"); Top(game, Bear); Top(game, "Shock"); var it = Put(game, "House Cartographer"); if (tapped) game.Emit(new Tapped(it)); Begin(game, Step.Main1); Assert.Equal(0, Hand(game)); Begin(game, Step.Main2, P1); Assert.Equal(0, Hand(game)); Begin(game, Step.Main2); Assert.Equal((found, tapped ? "Taiga" : "", 43 - found, 0), (Hand(game), Held(game), Library(game), game.P0().Graveyard.Count));
        if (tapped) { Begin(game, Step.Main2); Assert.Equal(2, Hand(game)); }
    }

    [Fact]
    public void Evil_Eye_of_Urborg_kills_what_blocks_it()
    {
        var them = new Do(home: false); var game = Start(null, them); var it = Put(game, "Evil Eye of Urborg"); Put(game, Bear); var a = Put(game, Creature("A", 1, 9), P1); var b = Put(game, Creature("B", 1, 9), P1); Assert.Equal("Evil Eye of Urborg>P1", Declared(game)); game.Emit(new CombatEnded()); Attack(game, it); Block(game, (a, it), (b, it)); Assert.Equal(("Graveyard,Graveyard,Battlefield", "6/3"), (Zones(game, a, b, it), PT(game, it)));
        game.Emit(new CombatEnded()); Put(game, Creature("C"), P1); Next(game, P1); Assert.Equal("C>P0", Declared(game));
    }

    [Fact]
    public void Spatial_Binding_holds_a_permanent_in_place()
    {
        var game = Start(new Do("Foe")); var it = Put(game, "Spatial Binding"); var foe = Put(game, Creature("Foe"), P1); var free = Put(game, Creature("Free"), P1); Use(game, it); Assert.Equal(19, Life(game)); game.PhaseOut(foe); game.PhaseOut(free); Assert.Equal((false, true), (It(game, foe).PhasedOut, It(game, free).PhasedOut)); Next(game, P1); game.PhaseOut(foe); Assert.False(It(game, foe).PhasedOut); Next(game, P0, Step.Upkeep); game.PhaseOut(foe); Assert.True(It(game, foe).PhasedOut);
    }

    [Theory]
    [InlineData(3, false, 0)]
    [InlineData(4, true, 0)]
    [InlineData(7, true, 7)]
    public void Kiyomaro_lives_by_your_hand(int cards, bool awake, int gained)
    {
        var game = Start(); for (var i = 0; i < cards; i++) Put(game, "Forest", P0, Zone.Hand); for (var i = 0; i < 9; i++) Put(game, "Forest", P1, Zone.Hand); var it = Put(game, "Kiyomaro, First to Stand"); Assert.Equal(($"{cards}/{cards}", awake), (PT(game, it), Has(game, it, "Vigilance"))); Hit(game, it, P1, 1, false); Assert.Equal(20 + gained, Life(game)); var foe = Put(game, Creature("Foe"), P1); Hit(game, it, foe, 1); Assert.Equal(20 + 2 * gained, Life(game));
        if (cards < 7) return; game.DealDamage(it, TargetRef.Of(P1), 1, true); game.CheckStateAndTriggers(); Empty(game, P0); Put(game, "Forest", P0, Zone.Hand); Settle(game); Assert.Equal(34, Life(game));
    }

    [Fact]
    public void Eidolon_counts_creatures_and_auras()
    {
        var game = Start(new Do("Host")); var it = Enter(game, "Eidolon of Countless Battles"); Assert.Equal("1/1", PT(game, it)); var host = Put(game, Creature("Host")); Put(game, Bear, P1); Assert.Equal("2/2", PT(game, it)); Dress(game, "Pacifism", host); Assert.Equal(("3/3", "2/2"), (PT(game, it), PT(game, host))); Dress(game, "Pacifism", host, P1); Assert.Equal("3/3", PT(game, it));
        game = Start(new Do("Host")); host = Put(game, Creature("Host")); it = Put(game, "Eidolon of Countless Battles", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.White, 4)); CastIt(game, it, way: x => x.Alternative == -14); Assert.Equal((host, "4/4", "Enchantment/Aura"), (It(game, it).AttachedTo.Value, PT(game, host), Types(game, it))); Dies(game, host); Assert.Equal((Zone.Battlefield, "1/1", true), (In(game, it), PT(game, it), Now(game, it).IsCreature));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Quandrix_Charm_taxes_a_spell(int mana, bool countered)
    {
        var game = Start(new Do(says: "counter")); var it = Put(game, "Quandrix Charm", P0, Zone.Hand); Next(game, P1); var theirs = Cast(game, Bear, P1, settle: false); game.Emit(new PoolEmptied(P1)); game.Emit(new ManaAdded(P1, null, mana)); Mana(game);  CastIt(game, it); Assert.Equal((countered ? Zone.Graveyard : Zone.Battlefield, countered ? 1 : 0), (In(game, theirs), Pool(game, P1)));
    }

    [Fact]
    public void Quandrix_Charm_destroys_or_resizes()
    {
        var game = Start(new Do("Glorious Anthem", says: "destroy")); var anthem = Put(game, "Glorious Anthem", P1); Cast(game, "Quandrix Charm"); Assert.Equal(Zone.Graveyard, In(game, anthem)); game = Start(new Do("Foe", says: "base")); var foe = Put(game, Creature("Foe", 9, 9), P1); Count(game, foe, "+1/+1", 1); Cast(game, "Quandrix Charm"); Assert.Equal("6/6", PT(game, foe)); Next(game, P1); Assert.Equal("10/10", PT(game, foe));
    }

    [Theory]
    [InlineData("Yavimaya Wurm", "6/4", 4, true)]
    [InlineData("Cactuar", "3/3", 1, true)]
    [InlineData("Brightblade Stoat", "2/2", 0, false)]
    public void Keywords_work_in_combat(string name, string size, int through, bool tramples)
    {
        var game = Start(); var it = Put(game, name); Assert.Equal((size, tramples), (PT(game, it), Has(game, it, "Trample"))); var wall = Put(game, Creature("Wall", 2, 2), P1); Attack(game, it); Block(game, (wall, it)); if (!tramples) { game.Emit(new StepBegan(Step.CombatDamage, P0)); typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [true]); Settle(game); Assert.Equal((Zone.Graveyard, Zone.Battlefield, 22), (In(game, wall), In(game, it), Life(game))); return; } Clash(game); Assert.Equal((20 - through, Zone.Graveyard), (Life(game, P1), In(game, wall)));
    }

    [Fact]
    public void Pit_Spawn_exiles_what_it_hurts_and_must_be_fed()
    {
        var game = Start(); var it = Put(game, "Pit Spawn"); var foe = Put(game, Creature("Foe", 9, 9), P1); var small = Put(game, Creature("Small", 1, 1), P1); Assert.True(Has(game, it, "FirstStrike")); Hit(game, it, foe, 6); Assert.Equal(Zone.Exile, In(game, foe)); Hit(game, it, P1, 6); Assert.Equal(14, Life(game, P1)); Hit(game, it, small, 1); Assert.Equal(Zone.Graveyard, In(game, small));
        Begin(game, Step.Upkeep, P1); Assert.Equal(Zone.Battlefield, In(game, it)); game.Emit(new ManaAdded(P0, Color.Black, 2)); Begin(game, Step.Upkeep); Assert.Equal((Zone.Battlefield, 0), (In(game, it), Pool(game))); game.Emit(new ManaAdded(P0, Color.Black, 1)); Begin(game, Step.Upkeep); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Balamb_Garden_takes_off()
    {
        var game = Start(); const string name = "Balamb Garden, SeeD Academy // Balamb Garden, Airborne"; var (it, tapped) = Land(game, name); Assert.True(tapped); game.Emit(new Untapped(it)); Assert.Equal("GU", Makes(game, it)); var other = Put(game, name); game.Emit(new Tapped(other)); Put(game, name, P1);
        bool Pays(int generic) { game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Green, 1)); game.Emit(new ManaAdded(P0, Color.Blue, 1)); game.Emit(new ManaAdded(P0, null, generic)); return Abilities(game, it).Any(x => x.Text.Contains("transform", StringComparison.OrdinalIgnoreCase)); }
        Assert.Equal((false, true), (Pays(3), Pays(4))); game.Take(Abilities(game, it).First(x => x.Text.Contains("transform", StringComparison.OrdinalIgnoreCase)), P0); Settle(game); Assert.Equal((true, "Artifact/Vehicle", true), (It(game, it).Transformed, Types(game, it), It(game, it).Tapped)); game.Emit(new Untapped(it)); var pilot = Put(game, Creature("Pilot", 1, 1)); Use(game, it, "crew"); Assert.Equal(("5/4", true, true, true), (PT(game, it), Now(game, it).IsCreature, Has(game, it, "Flying"), It(game, pilot).Tapped)); Attack(game, it); Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Ferocious_Pup_brings_a_wolf()
    {
        var game = Start(); var it = Cast(game, "Ferocious Pup"); var token = Tokens(game).Single().Id; Assert.Equal(("0/1", "2/2", "Green", "Creature/Wolf"), (PT(game, it), PT(game, token), Hues(game, token), Types(game, token)));
    }

    [Fact]
    public void Eye_Collector_mills_each_player()
    {
        var game = Start(); var it = Put(game, "Eye Collector"); Hit(game, it, P1, 1, false); Assert.Empty(game.P0().Graveyard); Hit(game, it, P1, 1); Assert.Equal((1, 1, 0, true), (game.P0().Graveyard.Count, game.P1().Graveyard.Count, Hand(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Cactuar_runs_home_after_a_turn()
    {
        var game = Start(); var it = Cast(game, "Cactuar"); Begin(game, Step.End); Assert.Equal(Zone.Battlefield, In(game, it)); Next(game, P1); Begin(game, Step.End, P1); Assert.Equal(Zone.Battlefield, In(game, it)); game.Emit(new ControlChanged(it, P1)); game.Emit(new ControlChanged(it, P0)); Next(game, P0); Begin(game, Step.End); Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("Garruk, Primal Hunter")]
    public void Sarkhans_Catharsis_burns_a_player_or_planeswalker(string at)
    {
        var me = new Do(at); var game = Start(me); Put(game, Creature("Foe"), P1); var walker = Put(game, "Garruk, Primal Hunter", P1); Loyal(game, walker, 7); Cast(game, "Sarkhan's Catharsis"); Assert.Equal((at == "P1" ? 15 : 20, at == "P1" ? 7 : 2), (Life(game, P1), Counters(game, walker, "loyalty"))); Assert.DoesNotContain(me.Asked, x => x.Contains("Foe"));
    }

    [Theory]
    [InlineData(true, 4, 1, 2, 1)]
    [InlineData(false, 4, 0, 2, 2)]
    [InlineData(true, 2, 1, 1, 0)]
    public void Verdant_Mastery_shares_when_cheap(bool cheap, int lands, int theirs, int mine, int held)
    {
        var game = Start(new Do(picks: "Swamp")); Bare(game, P0); Top(game, "Taiga"); for (var i = 0; i < lands; i++) Top(game, "Swamp"); var it = Put(game, "Verdant Mastery", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Green, cheap ? 4 : 6)); if (cheap) Otherwise(game, it, true); else CastIt(game, it, way: x => x.Alternative == -1);
        Assert.Equal((theirs, mine, held, 1), (On(game, "Swamp", P1), On(game, "Swamp"), Hand(game), Library(game))); Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Swamp"), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Dream_Spoilers_strike_on_their_turn()
    {
        var game = Start(new Do("Foe")); var it = Put(game, "Dream Spoilers"); var foe = Put(game, Creature("Foe", 5, 5), P1); Cast(game, "Opt"); Assert.Equal("5/5", PT(game, foe)); Next(game, P1); Cast(game, "Opt", P1); Assert.Equal("5/5", PT(game, foe)); Cast(game, "Opt"); Assert.Equal(("4/4", true), (PT(game, foe), Has(game, it, "Flying"))); Next(game, P0); Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Unnatural_Selection_changes_the_type()
    {
        var me = new Do("Foe", says: "Goblin"); var game = Start(me); var it = Put(game, "Unnatural Selection"); var foe = Put(game, Creature("Foe") with { Subtypes = ["Bear", "Wizard"] }, P1); Use(game, it); Assert.Equal("Creature/Goblin", Types(game, foe)); Assert.DoesNotContain(me.Asked, x => x.Contains("|Wall|")); Next(game, P1); Assert.Equal("Creature/Bear Wizard", Types(game, foe));
    }

    [Fact]
    public void Woolly_Mammoths_trample_over_snow()
    {
        var game = Start(); var it = Put(game, "Woolly Mammoths"); Put(game, "Snow-Covered Forest", P1); Put(game, "Forest"); Assert.Equal((false, "3/2"), (Has(game, it, "Trample"), PT(game, it))); var land = Put(game, "Snow-Covered Forest"); Assert.True(Has(game, it, "Trample")); Dies(game, land); Assert.False(Has(game, it, "Trample"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stoic_Angel_lets_one_creature_untap(bool mine)
    {
        var who = mine ? P0 : P1; var them = new Do(picks: "B"); var game = Start(mine ? them : null, mine ? null : them); var it = Put(game, "Stoic Angel"); Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance")); var ids = new[] { Put(game, Creature("A"), who), Put(game, Creature("B"), who), Put(game, "Forest", who), Put(game, "Sol Ring", who) }; foreach (var id in ids) game.Emit(new Tapped(id)); Wakes(game, who); Assert.Equal("True,False,False,False", string.Join(",", ids.Select(x => It(game, x).Tapped))); Wakes(game, who); Assert.False(It(game, ids[0]).Tapped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Holy_Cow_gains_and_scries(bool bottom)
    {
        var me = new Do(yes: bottom, few: !bottom, number: bottom ? 1 : 0); var game = Start(me); game.Emit(new StepBegan(Step.Upkeep, P1)); var top = Top(game, Bear); var it = Cast(game, "Holy Cow"); Assert.True((22, "2/2", bottom ? 40 : 0, 41) == (Life(game), PT(game, it), game.P0().Library.IndexOf(top), Library(game)), string.Join("/", me.Asked) + game.P0().Library.IndexOf(top));
    }

    [Fact]
    public void Myojin_of_Blooming_Dawn_multiplies()
    {
        var game = Start(); var it = Enter(game, "Myojin of Blooming Dawn"); Assert.Equal(0, Counters(game, it, "indestructible")); Mana(game); Assert.False(Can(game, it)); game.MoveToZone(it, Zone.Hand); game.Emit(new ManaAdded(P0, Color.White, 8)); CastIt(game, it); Assert.Equal((1, "4/6", true), (Counters(game, it, "indestructible"), PT(game, it), Has(game, it, "Indestructible"))); Put(game, "Forest"); Put(game, "Sol Ring"); Put(game, Bear, P1); Use(game, it); Assert.Equal((3, 0, false), (Tokens(game).Count, Counters(game, it, "indestructible"), Has(game, it, "Indestructible"))); var token = Tokens(game)[0].Id; Assert.Equal(("1/1", "", "Creature/Spirit"), (PT(game, token), Hues(game, token), Types(game, token)));
    }

    [Fact]
    public void Last_March_of_the_Ents_draws_and_unloads()
    {
        var game = Start(null, new Do()); Put(game, Creature("Tall", 1, 3)); Put(game, Creature("Theirs", 1, 9), P1); var held = Put(game, Creature("Held"), P0, Zone.Hand); Put(game, "Shock", P0, Zone.Hand); var late = Top(game, Creature("Late")); var it = Put(game, "Last March of the Ents", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Green, 8)); CastIt(game, it, settle: false); Cast(game, "Counterspell", P1); Assert.Equal(("Battlefield,Battlefield", "Forest|Forest|Shock"), (Zones(game, held, late), Held(game)));
    }

    [Fact]
    public void Summoners_Pact_is_green()
    {
        Assert.Equal([Color.Green], Cards.Named("Summoner's Pact").Colors);
    }

    [Theory]
    [InlineData("Silumgar Butcher")]
    public void A_creature_that_exploits_itself_has_exploited(string name)
    {
        var game = Start(new Do("Foe", picks: name)); var foe = Put(game, Creature("Foe", 1, 1), P1); Cast(game, name); Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void House_Cartographer_gone_in_response_was_tapped()
    {
        var game = Start(); Top(game, "Taiga"); var it = Put(game, "House Cartographer"); game.Emit(new Tapped(it)); game.Emit(new StepBegan(Step.Main2, P0)); game.CheckStateAndTriggers(); game.MoveToZone(it, Zone.Graveyard); Settle(game); Assert.Equal("Taiga", Held(game));
        game = Start(); Top(game, "Taiga"); it = Put(game, "House Cartographer"); game.Emit(new Tapped(it)); game.Emit(new StepBegan(Step.Main2, P0)); game.CheckStateAndTriggers(); game.Emit(new Untapped(it)); Settle(game); Assert.Equal("", Held(game));
    }

    [Fact]
    public void Hivis_untapped_in_response_takes_nothing()
    {
        var game = Start(new Do("Drake")); var it = Put(game, "Hivis of the Scale"); var dragon = Put(game, Creature("Drake", 5, 5, "Dragon"), P1); game.Take(Abilities(game, it).Single(), P0); game.Emit(new Untapped(it)); Settle(game); Assert.Equal(P1, It(game, dragon).Controller); game.Emit(new Tapped(it)); Settle(game); Assert.Equal(P1, It(game, dragon).Controller);
    }

    [Fact]
    public void Blaster_Morale_Booster_acts_only_as_a_sorcery()
    {
        var game = Start(new Do("Sol Ring", number: 1)); var it = CastAs(game, "Blaster, Combat DJ // Blaster, Morale Booster", Game.ConvertedCast); Put(game, "Sol Ring"); Assert.True(Can(game, it)); game.Emit(new StepBegan(Step.Upkeep, P0)); Mana(game); Assert.False(Can(game, it));
    }

    [Fact]
    public void Unnatural_Selection_never_makes_a_wall()
    {
        var me = new Do("Foe", says: "Wall"); var game = Start(me); var it = Put(game, "Unnatural Selection"); var foe = Put(game, Creature("Foe"), P1); Use(game, it); Assert.DoesNotContain("Wall", Types(game, foe));
    }

    [Fact]
    public void Contortionist_Troupe_counts_again_on_resolution()
    {
        var game = Start(new Do("Contortionist Troupe", number: 1)); var it = Cast(game, "Contortionist Troupe"); Put(game, Creature("A", 2)); var b = Put(game, Creature("B", 3)); game.Emit(new StepBegan(Step.End, P0)); game.CheckStateAndTriggers(); game.MoveToZone(b, Zone.Graveyard); Settle(game); Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Thief_of_Existence_countered_has_still_exiled()
    {
        var game = Start(new Do("Sol Ring")); var ring = Put(game, "Sol Ring", P1); game.Emit(new ManaAdded(P0, null, 4)); var it = Cast(game, "Thief of Existence", settle: false); game.CheckStateAndTriggers(); game.MoveToZone(it, Zone.Graveyard); Settle(game); Assert.Equal((Zone.Exile, 0), (In(game, ring), Hand(game, P1)));
    }

    [Fact]
    public void Murktide_Regent_is_as_large_as_what_it_delved()
    {
        var game = Start(); foreach (var card in new[] { "Shock", "Opt", "Forest", "Divination" }) Put(game, card, P0, Zone.Graveyard); Put(game, "Shock", P0, Zone.Exile); var it = Put(game, "Murktide Regent", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Blue, 3)); CastIt(game, it); Assert.Equal((3, "6/6"), (Counters(game, it), PT(game, it)));
        Blink(game, it); Assert.Equal((0, Zone.Battlefield), (Counters(game, it), In(game, it)));
    }

    [Fact]
    public void Ethereal_Forager_forgets_its_delve_once_it_has_left()
    {
        var game = Start(new Do(picks: "Shock")); var shock = Put(game, "Shock", P0, Zone.Graveyard); var it = Put(game, "Ethereal Forager", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Blue, 5)); CastIt(game, it); Assert.Equal(Zone.Exile, In(game, shock)); Blink(game, it); Attack(game, it); Assert.Equal(Zone.Exile, In(game, shock));
    }

    [Theory]
    [InlineData("counter", 1, false)]
    [InlineData("haste", 0, true)]
    public void Riot_given_by_another_is_chosen_as_a_creature_enters(string says, int counters, bool haste)
    {
        foreach (var name in new[] { "Rhythm of the Wild", "Uncivil Unrest", "Spider-Punk" })
        {
            var game = Start(new Do(says: says), new Do(says: "counter")); Put(game, name); game.Emit(new StepBegan(Step.Main1, P0)); var it = Cast(game, Creature("New", type: "Spider")); Assert.Equal((counters, haste), (Counters(game, it), Has(game, it, "Haste"))); Next(game, P1); Assert.Equal(haste, Has(game, it, "Haste"));
            var theirs = Cast(game, Creature("Theirs", type: "Spider"), P1); Assert.Equal((0, false), (Counters(game, theirs), Has(game, theirs, "Haste"))); if (name != "Spider-Punk") Assert.Equal(0, Counters(game, Put(game, Creature("Token", type: "Spider") with { IsToken = true })));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tesak_unleashes_other_dogs(bool yes)
    {
        var game = Start(new Do(yes: yes)); Put(game, "Tesak, Judith's Hellhound"); var it = Cast(game, Creature("Pup", type: "Dog")); var cat = Cast(game, Creature("Kit", type: "Cat")); Assert.Equal((yes ? 1 : 0, 0, yes, yes), (Counters(game, it), Counters(game, cat), Has(game, it, "Haste"), Now(game, it).Cant("Block")));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Twins_of_Discord_give_bloodthirst(bool hurt, int counters)
    {
        var game = Start(); var it = Put(game, "Twins of Discord"); if (hurt) Hit(game, it, P1, 1, false); Assert.Equal((counters, 0), (Counters(game, Cast(game, "Ornithopter")), Counters(game, Cast(game, Bear))));
    }

    [Fact]
    public void Blaster_gives_nothing_to_what_enters_with_him_or_is_copied()
    {
        var game = Start(); var bot = Put(game, Art(Creature("Bot", 1, 1))); var it = Put(game, "Blaster, Combat DJ // Blaster, Morale Booster"); Assert.Equal(0, Counters(game, bot)); game.Emit(new StepBegan(Step.Main1, P0)); var down = CastAs(game, "Echo Tracer", -3); Assert.Equal((0, 0), (Counters(game, down), Counters(game, it))); var theirs = Put(game, Art(Creature("Theirs", 1, 1)), P1); Assert.Equal(0, Counters(game, theirs)); Assert.Equal(4, Counters(game, Cast(game, "Arcbound Crusher")) + Counters(game, Cast(game, "Arcbound Worker")));
    }

    [Fact]
    public void Colonel_Autumn_has_others_exploit_and_counts_herself()
    {
        var me = new Do(picks: "Colonel Autumn"); var game = Start(me); var bear = Put(game, Bear); var it = Cast(game, "Colonel Autumn"); Assert.Equal((Zone.Graveyard, 1), (In(game, it), Counters(game, bear)));
        me = new Do(picks: "Test Bear"); game = Start(me); Put(game, Bear); me.Refuse = true; it = Cast(game, "Colonel Autumn"); me.Refuse = false; var hero = Cast(game, Legend(Creature("Hero"))); Assert.Equal((1, 1, 0), (Counters(game, it), Counters(game, hero), On(game, "Test Bear")));
    }

    [Theory]
    [InlineData("Skull Skaab", false, 1)]
    [InlineData("Skull Skaab", true, 0)]
    public void Skull_Skaab_exploits_itself(string name, bool token, int zombies)
    {
        var game = Start(new Do(picks: name)); if (token) Put(game, Named(name) with { IsToken = true }); else Cast(game, name); Settle(game); Assert.Equal((zombies, 0), (Tokens(game).Count(x => x.Card.Name != name), On(game, name)));
    }

    [Fact]
    public void An_exploiter_gone_before_its_exploit_resolves_gets_nothing()
    {
        var game = Start(new Do("Foe", picks: "Meal")); Put(game, Creature("Meal")); var foe = Put(game, Creature("Foe", 1, 1), P1); var it = Cast(game, "Silumgar Butcher", settle: false); game.ResolveStack(1); game.CheckStateAndTriggers(); game.MoveToZone(it, Zone.Hand); Settle(game); Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("Cautious Survivor", true, 22)]
    [InlineData("Nim Abomination", false, 17)]
    [InlineData("Nim Abomination", true, 20)]
    public void Tapped_or_not_is_judged_as_it_last_was(string name, bool tapped, int life)
    {
        foreach (var token in new[] { false, true })
        {
            var game = Start(); var it = Put(game, Named(name) with { IsToken = token }); if (tapped) game.Emit(new Tapped(it)); game.Emit(new StepBegan(name[0] == 'C' ? Step.Main2 : Step.End, P0)); game.CheckStateAndTriggers(); game.MoveToZone(it, Zone.Graveyard); Settle(game); Assert.Equal(life, Life(game));
        }
    }

    [Fact]
    public void Pacts_have_their_colors()
    {
        Assert.Equal((Color.Blue, Color.White), (Cards.Named("Pact of Negation").Colors.Single(), Cards.Named("Intervention Pact").Colors.Single()));
    }
}
