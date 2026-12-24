using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of 69 cards of Duskmourn that are in none of the curated decks: every line of each, with the rooms, manifests, delirium and enchantments of the set where they touch it. What must happen is taken from the card and the rules.</summary>
public sealed class DuskmournSetTests2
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
                    if (named.Count > 0 || (few || Wants == "none") && targets.Min == 0)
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
        game.Take(game.LegalActions(player).OfType<CastSpell>().Where(x => x.Card == id).OrderBy(x => x.Alternative == -1 ? 0 : 1).First(), player);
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

    static bool Has(Game game, ObjectId id, string keyword) => Now(game, id).Keywords.Any(x => x.Replace(" ", "").Equals(keyword.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));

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

    /// <summary>Four card types in a player's graveyard: creature, artifact, land and instant.</summary>
    static List<ObjectId> Delirium(Game game, PlayerId? whose = null) =>
        [.. new[] { Creature("Dead Bear"), Thing("Dead Rock", "{1}", "Artifact"), Named("Swamp"), Thing("Dead Trick", "{1}", "Instant") }.Select(x => Put(game, x, whose ?? P0, Zone.Graveyard))];

    /// <summary>The second main phase, with this creature tapped or not.</summary>
    static void Survive(Game game, ObjectId id, bool tapped = true)
    {
        if (tapped) game.Emit(new Tapped(id));
        Begin(game, Step.Main2);
    }

    /// <summary>Casts a card's back half, or by another of its costs, from the hand.</summary>
    static ObjectId CastAs(Game game, string name, int each = 4, PlayerId? by = null)
    {
        var id = Put(game, name, by ?? P0, Zone.Hand);
        Mana(game, each, by);
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == id && x.Alternative != -1), by ?? P0);
        Settle(game);
        return id;
    }

    /// <summary>The rooms this player is offered a door of.</summary>
    static List<ObjectId> Doors(Game game)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<UnlockDoor>().Select(x => x.Room).ToList();
    }

    static List<ObjectId> FaceUps(Game game, int each = 4)
    {
        Mana(game, each);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Select(x => x.Permanent).ToList();
    }

    static void Up(Game game, ObjectId id)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == id), P0);
        Settle(game);
    }

    static ObjectId Manifested(Game game, string name)
    {
        var id = Put(game, name, zone: Zone.Library);
        game.Manifest(id, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Settle(game);
        return id;
    }

    static List<GameObject> FaceDown(Game game, PlayerId? of = null) => game.State.Battlefield.Where(x => x.FaceDown && x.Controller == (of ?? P0)).ToList();

    static string Marks(Game game, ObjectId id) => string.Join(",", (game.State.Object(id).Counters ?? []).Where(x => x.Value > 0).OrderBy(x => x.Key).Select(x => x.Value + " " + x.Key));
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


    static Do Agent(Game game, PlayerId of) => (Do)((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[of.Value];

    static void Gain(Game game, PlayerId who, int life)
    {
        Interpreter.Execute(new MTGRulesIR.Model.GainLife(new MTGRulesIR.Model.PlayerSelector(MTGRulesIR.Model.PlayerKind.You), new MTGRulesIR.Model.Fixed(life)), new EffectContext(game, who, null, new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Settle(game);
    }

    static void Mills(Game game, int cards, PlayerId? of = null)
    {
        for (var i = 0; i < cards; i++) Put(game, Creature("Fallen " + i), of ?? P0, Zone.Graveyard);
    }

    /// <summary>Mana in the pool that is for something only.</summary>
    static int Bound(Game game) => game.State.Player(P0).RestrictedList.Sum(x => x.Amount);

    /// <summary>One thing resolves, and what it set off waits on the stack.</summary>
    static void Step1(Game game)
    {
        typeof(Game).GetMethod("ResolveTop", Hidden).Invoke(game, null);
        game.CheckStateAndTriggers();
    }

    [Theory]
    [InlineData(1, 0, true, true)]
    [InlineData(0, 2, true, true)]
    [InlineData(0, 1, true, false)]
    [InlineData(1, 2, false, false)]
    public void Anthropede_destroys_a_room_for_a_card_or_two_mana(int cards, int mana, bool yes, bool dies)
    {
        var me = new Do(yes: yes); var game = Start(me);
        var room = Enter(game, "Smoky Lounge // Misty Salon", P1);
        for (var i = 0; i < cards; i++) Put(game, Creature("Held"), zone: Zone.Hand);
        if (mana > 0) game.Emit(new ManaAdded(P0, null, mana));
        var it = Enter(game, "Anthropede");
        Assert.True(Has(game, it, "reach"));
        Assert.Equal(dies ? Zone.Graveyard : Zone.Battlefield, In(game, room));
        Assert.Equal((yes || mana == 0 ? 0 : 1, dies || cards == 0 && mana != 1 ? 0 : mana), (Hand(game), Pool(game)));
    }

    [Theory]
    [InlineData("pay", 1, 0)]
    [InlineData("discard", 0, 2)]
    public void Anthropede_asks_which_of_the_two_to_pay(string says, int hand, int pool)
    {
        var me = new Do(says: says == "pay" ? "{2}" : says); var game = Start(me);
        var room = Enter(game, "Smoky Lounge // Misty Salon"); var lands = Enter(game, "Forest");
        Put(game, Creature("Held"), zone: Zone.Hand); game.Emit(new ManaAdded(P0, null, 2));
        Enter(game, "Anthropede");
        Assert.Equal((Zone.Graveyard, hand, pool), (In(game, room), Hand(game), Pool(game)));
        Assert.Equal(Zone.Battlefield, In(game, lands));
    }

    [Fact]
    public void Bear_Trap_is_set_on_their_turn_and_bites_a_creature_only()
    {
        var me = new Do(); var game = Start(me); Next(game, P1);
        var card = Put(game, "Bear Trap", zone: Zone.Hand); Assert.True(CanCast(game, card));
        CastIt(game, card);
        var bear = Put(game, Creature("Big", 4, 4), P1);
        Use(game, card);
        Assert.Equal((Zone.Graveyard, 3), (In(game, card), Hurt(game, bear)));
        Assert.DoesNotContain(me.Asked, x => x.Contains("P1|") || x.EndsWith("|P1"));
    }

    [Theory]
    [InlineData("Bleeding Woods", 14, 14, true, "GR")]
    [InlineData("Murky Sewer", 13, 20, false, "BU")]
    [InlineData("Peculiar Lighthouse", 20, 13, false, "RU")]
    public void A_land_waits_for_thirteen_life(string name, int mine, int theirs, bool tapped, string makes)
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, mine - 20, "test")); game.Emit(new LifeChanged(P1, theirs - 20, "test"));
        var (it, was) = Land(game, name);
        Assert.Equal(tapped, was);
        game.Emit(new Untapped(it));
        Assert.Equal(makes, Makes(game, it));
    }

    [Theory]
    [InlineData("none", "3/3")]
    [InlineData("theirs", "4/4")]
    [InlineData("token", "4/4")]
    [InlineData("artifact", "3/3")]
    [InlineData("last turn", "3/3")]
    public void Cackling_Slasher_is_bigger_after_a_death(string what, string size)
    {
        var game = Start();
        if (what is "theirs" or "last turn") Dies(game, Put(game, Bear, P1));
        if (what is "token") { Cast(game, "Raise the Alarm"); Dies(game, Tokens(game)[0].Id); }
        if (what is "artifact") Dies(game, Put(game, "Bear Trap", P1));
        if (what is "last turn") Next(game, P0);
        var it = Cast(game, "Cackling Slasher");
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "deathtouch")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Cracked_Skull_takes_a_nonland_and_breaks_when_hurt(bool yes, int left)
    {
        var me = new Do("P1", yes: yes); var game = Start(me);
        var bear = Put(game, Creature("Tough", 2, 9), P1);
        Put(game, "Swamp", P1, Zone.Hand); Put(game, Creature("Prize"), P1, Zone.Hand);
        me.Wants = "Tough|P1|Prize";
        Cast(game, "Cracked Skull");
        Assert.Equal(left, Hand(game, P1));
        Assert.DoesNotContain(me.Asked, x => x.Contains("Swamp"));
        Hit(game, Put(game, Bear), bear, 1);
        Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void Enter_the_Enigma_draws_only_if_its_target_is_there()
    {
        var game = Start(new Do("Test Bear")); var bear = Put(game, Bear); var wall = Put(game, Creature("Wall", 0, 4), P1);
        Cast(game, "Enter the Enigma");
        Assert.Equal(1, Hand(game));
        Assert.Equal("", Blocks(game, Agent(game, P1), bear));
        Next(game, P0);
        Assert.NotEqual("", Blocks(game, Agent(game, P1), bear));
        game.Emit(new CombatEnded()); Begin(game, Step.Main1);
        Holds(game, "Enter the Enigma"); game.MoveToZone(bear, Zone.Graveyard); Settle(game);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Found_Footage_is_a_clue_that_surveils_first()
    {
        var game = Start(new Do("One|Two"));
        Top(game, Creature("Three")); Top(game, Creature("Two")); Top(game, Creature("One"));
        var it = Enter(game, "Found Footage"); Assert.Contains("Clue", Now(game, it).Subtypes);
        Use(game, it);
        Assert.Equal("Three", Held(game));
        Assert.Equal(3, game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void Friendly_Ghost_helps_a_friend_this_turn()
    {
        var game = Start(new Do("Test Bear")); var bear = Put(game, Bear);
        var it = Cast(game, "Friendly Ghost");
        Assert.Equal(("4/6", "2/4", true), (PT(game, bear), PT(game, it), Has(game, it, "flying")));
        Next(game, P1); Assert.Equal("2/2", PT(game, bear));
    }

    [Fact]
    public void Give_In_to_Violence_gives_lifelink_this_turn()
    {
        var game = Start(new Do("Test Bear")); var bear = Put(game, Bear);
        Cast(game, "Give In to Violence"); Assert.Equal("4/4", PT(game, bear));
        Hit(game, bear, P1, 4); Assert.Equal((24, 16), (Life(game), Life(game, P1)));
        Next(game, P1); Assert.False(Has(game, bear, "lifelink")); Assert.Equal("2/2", PT(game, bear));
    }

    [Fact]
    public void Grand_Entryway_makes_a_glimmer_and_Elegant_Rotunda_strengthens_two()
    {
        var me = new Do("Test Bear|Glimmer"); var game = Start(me);
        var bear = Put(game, Bear); var seer = Put(game, "Infernal Phantom");
        var room = Cast(game, "Grand Entryway // Elegant Rotunda");
        var glimmer = Assert.Single(Tokens(game));
        Assert.Equal(("Creature Enchantment/Glimmer", "White", "6/3"), (Types(game, glimmer.Id), Hues(game, glimmer.Id), PT(game, seer))); // the room and the glimmer
        Unlock(game, room, true);
        Assert.Equal((1, 1, "8/3"), (Counters(game, bear), Counters(game, glimmer.Id), PT(game, seer)));
        Assert.Single(Tokens(game));
        Assert.Contains(me.Asked, x => x.Contains("[0-2]"));
    }

    [Fact]
    public void Elegant_Rotunda_first_and_with_no_creature()
    {
        var game = Start(); var room = CastBack(game, "Grand Entryway // Elegant Rotunda");
        Assert.Equal((Zone.Battlefield, "Elegant Rotunda"), (In(game, room), string.Join("+", Filters.NamesOf(It(game, room)))));
        Unlock(game, room, false); Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Living_Phone_calls_a_small_creature(bool yes, int hand)
    {
        var me = new Do("Strong|Weak", yes: yes); var game = Start(me);
        foreach (var x in new[] { Creature("Below", 1, 1), Creature("A", 5, 5), Creature("B", 5, 5), Thing("Rock", "{1}", "Artifact"), Creature("Weak", 2, 5), Creature("Strong", 3, 1) }) Top(game, x);
        var count = Library(game);
        Dies(game, Enter(game, "Living Phone"));
        Assert.Equal((yes ? "Weak" : "", count - hand), (Held(game), Library(game)));
        Assert.Equal("Below", It(game, game.State.Player(P0).Library[0]).Card.Name);
        Assert.DoesNotContain(me.Asked, x => x.Contains("Strong|"));
    }

    [Fact]
    public void Rampaging_Soulrager_counts_open_doors_of_yours()
    {
        var game = Start(new Do("none", few: true)); var it = Put(game, "Rampaging Soulrager");
        Enter(game, "Smoky Lounge // Misty Salon"); Assert.Equal("1/4", PT(game, it)); // both doors shut
        var room = Cast(game, "Grand Entryway // Elegant Rotunda"); Assert.Equal("1/4", PT(game, it));
        Unlock(game, room, true); Assert.Equal("4/4", PT(game, it));
        var other = Cast(game, "Bottomless Pool // Locker Room"); Assert.Equal("4/4", PT(game, it));
        Dies(game, room); Assert.Equal("1/4", PT(game, it));
        Cast(game, "Dazzling Theater // Prop Room"); Assert.Equal("4/4", PT(game, it)); // two rooms, a door each
        Dies(game, other); game.UnlockFree(Enter(game, "Grand Entryway // Elegant Rotunda", P1), P1); Settle(game); Assert.Equal("1/4", PT(game, it));
    }

    [Fact]
    public void Ripchain_Razorkin_draws_for_a_land()
    {
        var game = Start(); var it = Put(game, "Ripchain Razorkin");
        Mana(game); Assert.Empty(Abilities(game, it));
        var land = Put(game, "Valgavoth's Lair"); Use(game, it);
        Assert.Equal((Zone.Graveyard, 1, true), (In(game, land), Hand(game), Has(game, it, "reach")));
    }

    [Theory]
    [InlineData(true, "6/4", Zone.Graveyard)]
    [InlineData(false, "2/4", Zone.Battlefield)]
    public void Attack_in_the_Box_springs_if_you_like(bool yes, string size, Zone zone)
    {
        var game = Start(new Do(yes: yes)); var it = Put(game, "Attack-in-the-Box");
        Attack(game, it); Assert.Equal(size, PT(game, it));
        Begin(game, Step.End); Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Coordinated_Clobbering_taps_two_and_each_hits()
    {
        var me = new Do("Three|Two|Target"); var game = Start(me);
        var three = Put(game, Creature("Three", 3, 3)); var two = Put(game, Creature("Two")); var idle = Put(game, Creature("Tapped")); game.Emit(new Tapped(idle));
        var it = Put(game, Creature("Target", 1, 9), P1);
        Cast(game, "Coordinated Clobbering");
        Assert.Equal((5, true, true), (Hurt(game, it), It(game, three).Tapped, It(game, two).Tapped));
        Assert.Contains(me.Asked, x => x.Contains("[1-2]") && !x.Contains("Tapped") && !x.Contains("Target"));
    }

    [Theory]
    [InlineData("tapped", 2, 0)]
    [InlineData("gone", 2, 0)]
    [InlineData("victim gone", 0, 0)]
    public void Coordinated_Clobbering_leaves_out_an_illegal_one(string how, int hurt, int none)
    {
        var game = Start(new Do("Three|Two|Target"));
        var three = Put(game, Creature("Three", 3, 3)); var two = Put(game, Creature("Two")); var it = Put(game, Creature("Target", 1, 9), P1);
        Holds(game, "Coordinated Clobbering");
        if (how == "tapped") game.Emit(new Tapped(three)); else game.MoveToZone(how == "gone" ? three : it, Zone.Hand);
        Settle(game);
        if (hurt > 0) Assert.Equal(hurt, Hurt(game, it));
        Assert.True(It(game, two).Tapped); Assert.Equal(none, Hurt(game, two));
    }

    [Fact]
    public void Duskmourns_Domination_takes_a_creature_without_its_abilities()
    {
        var game = Start(new Do("Serra Angel")); var angel = Put(game, "Serra Angel", P1); Put(game, "Optimistic Scavenger");
        var it = Cast(game, "Duskmourn's Domination");
        Assert.Equal((P0, "2/5", false, 1), (It(game, angel).Controller, PT(game, angel), Has(game, angel, "flying"), Counters(game, angel)));
        Agent(game, P0).Wants = "Serra Angel"; Cast(game, "Friendly Ghost");
        Dies(game, it); Assert.Equal((P1, true), (It(game, angel).Controller, Has(game, angel, "flying")));
    }

    [Fact]
    public void Exorcise_names_small_artifacts_and_rooms_but_no_small_creature()
    {
        var me = new Do("Rock"); var game = Start(me);
        Put(game, Thing("Rock", "{1}", "Artifact"), P1); Put(game, "Smoky Lounge // Misty Salon", P1); Put(game, "Living Phone", P1); Put(game, "Fear of Missing Out", P1);
        Put(game, Creature("Big", 4, 4), P1); Put(game, Creature("Small", 3, 3), P1);
        Cast(game, "Exorcise");
        var asked = me.Asked[0];
        Assert.Equal((0, true, true, true, true, false), (On(game, "Rock", P1), asked.Contains("Smoky"), asked.Contains("Phone"), asked.Contains("Missing"), asked.Contains("Big"), asked.Contains("Small")));
    }

    [Fact]
    public void Fear_of_Being_Hunted_must_be_blocked_by_one()
    {
        var game = Start(null, new Do(blocks: "")); var it = Cast(game, "Fear of Being Hunted");
        var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B"), P1);
        Assert.True(Has(game, it, "haste"));
        Attack(game, it);
        Offered(game, Agent(game, P1), true);
        Assert.Single(new[] { a, b }, x => It(game, x).Blocking is not null);
    }

    [Fact]
    public void Fear_of_Failed_Tests_draws_for_each_damage()
    {
        var game = Start(new Do("Fear of Failed Tests")); var it = Put(game, "Fear of Failed Tests");
        Cast(game, "Giant Growth"); Attack(game, it); Clash(game);
        Assert.Equal(5, Hand(game));
        Hit(game, it, P1, 2, false); Assert.Equal(5, Hand(game));
    }

    [Fact]
    public void Ghostly_Keybearer_opens_a_door_and_what_it_sets_off()
    {
        var me = new Do("Grand Entryway"); var game = Start(me); var it = Put(game, "Ghostly Keybearer"); var seer = Put(game, "Infernal Phantom");
        var room = Cast(game, "Grand Entryway // Elegant Rotunda"); var size = PT(game, seer); me.Wants = "Grand Entryway|Infernal Phantom";
        Hit(game, it, P1, 3);
        Assert.Equal((2, 1, "6/3", "9/4"), (Game.UnlockedDoorsOf(It(game, room)), Counters(game, seer), size, PT(game, seer)));
        Hit(game, it, P1, 3); Assert.Equal(1, Counters(game, seer));
        Assert.True(Has(game, it, "flying"));
    }


    [Theory]
    [InlineData("Misty Salon", 1)]
    [InlineData("Smoky Lounge", 0)]
    public void Ghostly_Keybearer_asks_which_door_of_a_shut_room(string door, int spirits)
    {
        var me = new Do(says: door); var game = Start(me); var it = Put(game, "Ghostly Keybearer"); Enter(game, "Smoky Lounge // Misty Salon");
        Hit(game, it, P1, 3);
        Assert.Equal(spirits, Tokens(game).Count);
        Assert.Contains(me.Asked, x => x.Contains("[0-1]"));
    }

    [Fact]
    public void Haunted_Screen_comes_alive_once()
    {
        var game = Start(); var it = Put(game, "Haunted Screen");
        Assert.Equal("BGRUW", Makes(game, it));
        Tap(game, it, Color.Green); Assert.Equal(19, Life(game)); game.Emit(new Untapped(it));
        Tap(game, it, Color.White); Assert.Equal(19, Life(game));
        Use(game, it, "seven");
        Assert.Equal(("7/7", "Artifact Creature/Spirit"), (PT(game, it), Types(game, it)));
        Mana(game); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("seven"));
        Next(game, P1); Next(game, P0); Assert.Equal("7/7", PT(game, it));
        Mana(game); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("seven"));
        Blink(game, it); Mana(game); Assert.Contains(Abilities(game, it), x => x.Text.Contains("seven"));
    }

    [Fact]
    public void Infernal_Phantom_burns_with_what_eerie_gave()
    {
        var game = Start(new Do("P1")); var it = Put(game, "Infernal Phantom");
        var room = Cast(game, "Smoky Lounge // Misty Salon"); Assert.Equal("4/3", PT(game, it));
        Unlock(game, room, true); Assert.Equal("6/3", PT(game, it));
        Enter(game, "Smoky Lounge // Misty Salon", P1); Assert.Equal("6/3", PT(game, it));
        Dies(game, it); Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Killers_Mask_goes_on_the_manifest()
    {
        var game = Start(new Do("Hill Giant", picks: "Hill Giant")); Put(game, Bear);
        Top(game, "Forest"); Top(game, "Hill Giant");
        var it = Cast(game, "Killer's Mask");
        var face = Assert.Single(FaceDown(game));
        Assert.Equal((face.Id, "2/2", true), (It(game, it).AttachedTo, PT(game, face.Id), Has(game, face.Id, "menace")));
        Up(game, face.Id);
        Assert.Equal((face.Id, "3/3", true), (It(game, it).AttachedTo, PT(game, face.Id), Has(game, face.Id, "menace")));
    }

    [Fact]
    public void Killers_Mask_gone_still_manifests()
    {
        var game = Start(); var it = Cast(game, "Killer's Mask", settle: false);
        Step1(game); Assert.Single(game.State.Stack); game.MoveToZone(it, Zone.Graveyard); Settle(game);
        Assert.Single(FaceDown(game)); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(2, Zone.Graveyard)]
    [InlineData(1, Zone.Battlefield)]
    public void Lionheart_Glimmer_wards_and_leads(int extra, Zone zone)
    {
        var game = Start(null, new Do("Lionheart Glimmer")); var it = Put(game, "Lionheart Glimmer"); var a = Put(game, Bear); var b = Put(game, Bear); var theirs = Put(game, Bear, P1);
        Attack(game, a, b);
        Assert.Equal(("3/3", "3/3", "3/6", "2/2"), (PT(game, a), PT(game, b), PT(game, it), PT(game, theirs)));
        var spell = Put(game, "Murder", P1, Zone.Hand); game.Emit(new ManaAdded(P1, Color.Black, 3 + extra));
        CastIt(game, spell, P1); Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData("Norin, Swift Survivalist")]
    [InlineData("Runner")]
    public void Norin_lets_a_blocked_creature_run_and_come_again(string who)
    {
        var me = new Do(); var game = Start(me);
        var norin = Put(game, "Norin, Swift Survivalist"); var runner = Put(game, Creature("Runner")); var wall = Put(game, Creature("Wall", 3, 3), P1);
        var it = who == "Runner" ? runner : norin; game.Emit(new TurnBegan(3, P0));
        Attack(game, norin, runner); Block(game, (wall, it));
        Assert.Equal(Zone.Exile, In(game, it));
        Assert.Equal(1, me.Asked.Count(x => x.StartsWith("P0:")));
        Clash(game); Assert.Equal(0, Hurt(game, wall));
        game.Emit(new CombatEnded()); Begin(game, Step.Main2);
        Assert.True(CanCast(game, it));
        Next(game, P1); Next(game, P0); Assert.False(CanCast(game, it));
    }

    [Fact]
    public void Norin_doesnt_block()
    {
        var game = Start(null, new Do()); Put(game, "Norin, Swift Survivalist", P1); var bear = Put(game, Bear);
        Assert.Equal("", Blocks(game, Agent(game, P1), bear));
    }

    [Fact]
    public void Optimistic_Scavenger_sees_an_enchantment_land_and_a_last_door()
    {
        var me = new Do("Test Bear"); var game = Start(me); var bear = Put(game, Bear, P1); Put(game, "Optimistic Scavenger");
        Enter(game, "Valgavoth's Lair"); Assert.Equal(1, Counters(game, bear));
        var room = Cast(game, "Smoky Lounge // Misty Salon"); Assert.Equal(2, Counters(game, bear));
        Unlock(game, room, true); Assert.Equal(3, Counters(game, bear));
    }

    [Fact]
    public void Overgrown_Zealot_turns_a_card_up_but_casts_nothing_with_two()
    {
        var game = Start(); var it = Put(game, "Overgrown Zealot"); var giant = Manifested(game, "Hill Giant"); // {3}{R}
        Tap(game, it, Color.Red);
        Assert.InRange(Pool(game), 1, 2);
        game.Emit(new PoolEmptied(P0)); game.Emit(new Untapped(it));
        var small = Manifested(game, "Grizzly Bears"); // {1}{G}
        var card = Put(game, "Grizzly Bears", zone: Zone.Hand);
        Zone cast; { game.Emit(new PriorityGiven(P0)); cast = game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card) ? Zone.Stack : Zone.Hand; }
        Assert.Equal(Zone.Hand, cast);
        var ups = game.LegalActions(P0).OfType<TurnFaceUp>().Select(x => x.Permanent).ToList();
        Assert.Contains(small, ups); Assert.DoesNotContain(giant, ups);
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == small), P0); Settle(game);
        Assert.Equal((false, true), (It(game, small).FaceDown, It(game, it).Tapped));
    }

    [Fact]
    public void Overgrown_Zealot_unlocks_no_door_with_two()
    {
        var game = Start(); Put(game, "Overgrown Zealot"); Enter(game, "Grand Entryway // Elegant Rotunda");
        game.Emit(new PriorityGiven(P0)); Assert.Empty(game.LegalActions(P0).OfType<UnlockDoor>()); // {1}{W}: its two are for something else
        Put(game, "Plains"); game.Emit(new PriorityGiven(P0)); Assert.NotEmpty(game.LegalActions(P0).OfType<UnlockDoor>());
    }

    [Theory]
    [InlineData("hand", "2/1")]
    [InlineData("reanimated", "4/3")]
    [InlineData("norin", "4/3")]
    public void Patched_Plaything_is_worn_from_the_hand_only(string how, string size)
    {
        var game = Start(new Do("Patched Plaything")); ObjectId it;
        if (how == "hand") it = Cast(game, "Patched Plaything");
        else if (how == "reanimated") { it = Put(game, "Patched Plaything", zone: Zone.Graveyard); Cast(game, "Reanimate"); }
        else
        {
            it = Put(game, "Patched Plaything"); Put(game, "Norin, Swift Survivalist"); var wall = Put(game, Bear, P1);
            Attack(game, it); Block(game, (wall, it)); game.Emit(new CombatEnded()); Begin(game, Step.Main2); Mana(game); CastIt(game, it);
        }
        Assert.Equal((Zone.Battlefield, size, true), (In(game, it), PT(game, it), Has(game, it, "double strike")));
    }

    [Fact]
    public void Pyroclasm_burns_every_creature_and_no_player()
    {
        var game = Start(); var a = Put(game, Bear); var b = Put(game, Creature("Big", 4, 4), P1);
        var over = Enter(game, "Haunted Screen");
        Cast(game, "Pyroclasm");
        Assert.Equal((Zone.Graveyard, 2, 0, 20, 20), (In(game, a), Hurt(game, b), Hurt(game, over), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    public void Saw_trades_something_else_for_a_card(bool yes, bool land, int cards)
    {
        var me = new Do(yes: yes); var game = Start(me); var bear = Put(game, Bear); if (land) Put(game, "Forest");
        Dress(game, "Saw", bear); Assert.Equal("4/2", PT(game, bear));
        Attack(game, bear);
        Assert.Equal((cards, Zone.Battlefield, 1, land && !yes ? 1 : 0), (Hand(game), In(game, bear), On(game, "Saw"), On(game, "Forest")));
        if (!land) Assert.DoesNotContain(me.Asked, x => x.StartsWith("P0:"));
    }

    [Fact]
    public void Scrabbling_Skullcrab_mills_the_player_you_choose()
    {
        var me = new Do("P0"); var game = Start(me); Put(game, "Scrabbling Skullcrab");
        var room = Cast(game, "Smoky Lounge // Misty Salon"); Assert.Equal(2, game.State.Player(P0).Graveyard.Count);
        me.Wants = "P1"; Unlock(game, room, true); Assert.Equal(2, game.State.Player(P1).Graveyard.Count);
    }
    [Fact]
    public void Smoky_Lounge_pays_for_rooms_and_doors_only_in_the_first_main_phase()
    {
        var game = Start(); var room = Cast(game, "Smoky Lounge // Misty Salon"); Next(game, P1); Next(game, P0, Step.Upkeep);
        Assert.Equal(0, Bound(game));
        Begin(game, Step.Main1); Assert.Equal(2, Bound(game));
        var shock = Put(game, "Shock", zone: Zone.Hand); var other = Put(game, "Bottomless Pool // Locker Room", zone: Zone.Hand); var ticket = Put(game, "Smoky Lounge // Misty Salon", zone: Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Empty(game.LegalActions(P0).OfType<CastSpell>());
        game.Emit(new ManaAdded(P0, Color.Red, 1)); game.Emit(new PriorityGiven(P0));
        Assert.Equal([shock, ticket], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).Distinct().OrderBy(x => x.Value));
        Assert.Empty(game.LegalActions(P0).OfType<UnlockDoor>());
        game.Emit(new ManaAdded(P0, Color.Blue, 1)); game.Emit(new PriorityGiven(P0)); // {3}{U}: red red red blue
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room), P0); Settle(game);
        Assert.Equal((0, "2/2", "Creature/Spirit", "Blue"), (Pool(game) + Bound(game), PT(game, Tokens(game)[0].Id), Types(game, Tokens(game)[0].Id), Hues(game, Tokens(game)[0].Id)));
        Assert.True(Has(game, Tokens(game)[0].Id, "flying"));
        Begin(game, Step.Main2); Assert.Equal(0, Bound(game));
    }

    [Theory]
    [InlineData("destroy", "Rock")]
    [InlineData("block", "A|B")]
    public void Untimely_Malfunction_breaks_or_confuses(string mode, string wants)
    {
        var me = new Do(wants, says: mode); var game = Start(me, new Do());
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1); var (a, b, c) = (Put(game, Creature("A"), P1), Put(game, Creature("B"), P1), Put(game, Creature("C"), P1)); var mine = Put(game, Bear);
        Cast(game, "Untimely Malfunction");
        Assert.Equal(mode == "destroy" ? Zone.Graveyard : Zone.Battlefield, In(game, rock));
        Assert.Equal(mode == "destroy" ? "A>Test Bear|B>Test Bear|C>Test Bear" : "C>Test Bear", Blocks(game, Agent(game, P1), mine));
        if (mode == "block") Assert.Contains(me.Asked, x => x.Contains("[1-2]"));
    }

    [Theory]
    [InlineData("Shock", "P1", 18)]
    [InlineData("Shock", "", 18)]
    public void Untimely_Malfunction_turns_a_spell_round(string spell, string to, int theirs)
    {
        var me = new Do("Shock|" + to, says: "target of"); var game = Start(me, new Do("P0"));
        Next(game, P1);
        Holds(game, spell, P1);
        Cast(game, "Untimely Malfunction");
        Assert.Equal((20, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Untimely_Malfunction_turns_a_trigger_but_not_a_spell_of_two_targets()
    {
        var me = new Do("ability|P1", says: "target of"); var game = Start(me, new Do("Mine|Yours"));
        var mine = Put(game, Creature("Mine")); var yours = Put(game, Creature("Yours"), P1);
        Next(game, P1);
        Holds(game, "Elegant", P1, back: "Grand Entryway // Elegant Rotunda");
        Step1(game); // the trigger, with two targets
        Assert.Single(game.State.Stack);
        var card = Put(game, "Untimely Malfunction", zone: Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0));
        var before = me.Asked.Count;
        CastIt(game, card);
        Assert.DoesNotContain(me.Asked.Skip(before), x => x.Contains("ability"));
    }

    static void Holds(Game game, string _, PlayerId by, string back)
    {
        var id = Put(game, back, by, Zone.Hand); Mana(game, 4, by);
        CastIt(game, id, by, x => x.Alternative == Game.BackFaceCast, settle: false);
    }

    [Theory]
    [InlineData(0, "none")]
    [InlineData(2, "4/4")]
    public void Unwilling_Vessel_lets_its_counters_out(int enchantments, string size)
    {
        var game = Start(); var it = Put(game, "Unwilling Vessel");
        if (enchantments > 0) { var room = Cast(game, "Smoky Lounge // Misty Salon"); Unlock(game, room, true); foreach (var x in Tokens(game)) game.MoveToZone(x.Id, Zone.Exile); Assert.Equal("2 possession", Marks(game, it)); Count(game, it, "+1/+1", 1); Count(game, it, "stun", 1); }
        Assert.True(Has(game, it, "vigilance"));
        Dies(game, it);
        Assert.Equal(size, Tokens(game).Select(x => PT(game, x.Id) + (Has(game, x.Id, "flying") ? "" : "?")).FirstOrDefault() ?? "none");
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Violent_Urge_strikes_twice_with_delirium(int types, bool twice)
    {
        var game = Start(new Do("Test Bear")); var bear = Put(game, Bear);
        foreach (var x in new[] { Creature("Dead"), Thing("Rock", "{1}", "Artifact"), Named("Swamp"), Named("Smoky Lounge // Misty Salon") }.Take(types)) Put(game, x, zone: Zone.Graveyard);
        Cast(game, "Violent Urge");
        Assert.Equal(("3/2", true, twice), (PT(game, bear), Has(game, bear, "first strike"), Has(game, bear, "double strike")));
        Next(game, P1); Assert.False(Has(game, bear, "first strike") || Has(game, bear, "double strike"));
    }

    [Theory]
    [InlineData("Blazemire Verge", "", "B")]
    [InlineData("Blazemire Verge", "Mountain", "BR")]
    [InlineData("Blazemire Verge", "Swamp", "BR")]
    [InlineData("Blazemire Verge", "Badlands", "BR")]
    [InlineData("Blazemire Verge", "Forest", "B")]
    [InlineData("Hushwood Verge", "Mountain", "G")]
    [InlineData("Hushwood Verge", "Plains", "GW")]
    [InlineData("Hushwood Verge", "Forest", "GW")]
    public void A_verge_looks_at_your_lands(string name, string beside, string makes)
    {
        var game = Start(); var (it, tapped) = Land(game, name); Put(game, "Swamp", P1); Put(game, "Plains", P1);
        if (beside != "") Put(game, beside);
        Assert.Equal((false, makes), (tapped, Makes(game, it)));
    }

    [Theory]
    [InlineData("plain", Zone.Battlefield, 1)]
    [InlineData("mine", Zone.Battlefield, 1)]
    [InlineData("exiled", Zone.Exile, 0)]
    [InlineData("indestructible", Zone.Battlefield, 0)]
    [InlineData("token", Zone.Graveyard, 0)]
    public void Come_Back_Wrong_brings_the_dead_to_your_side(string how, Zone zone, int ghosts)
    {
        var game = Start(new Do("Friendly Ghost"));
        var card = Named("Friendly Ghost"); if (how == "indestructible") card = card with { Abilities = [], Keywords = ["Indestructible"] }; if (how == "token") card = card with { IsToken = true };
        var it = Put(game, card, how == "mine" ? P0 : P1); if (how == "exiled") Put(game, "Leyline of the Void");
        Cast(game, "Come Back Wrong");
        if (how != "token") Assert.Equal(zone, In(game, it));
        Assert.Equal(ghosts, On(game, "Friendly Ghost"));
        if (ghosts == 1) Assert.Equal("4/8", PT(game, it)); // it entered: its trigger
        Begin(game, Step.End);
        if (ghosts == 1) Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Come_Back_Wrong_waits_for_your_end_step_and_brings_a_glimmer_for_good()
    {
        var game = Start(new Do("Enduring Innocence")); var it = Put(game, "Enduring Innocence", P1); 
        Begin(game, Step.End); Cast(game, "Raise the Alarm");
        Begin(game, Step.Main2); Cast(game, "Come Back Wrong"); Assert.Equal((P0, true), (It(game, it).Controller, Now(game, it).IsCreature));
        Next(game, P1); Begin(game, Step.End, P1); Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P0); Begin(game, Step.End); // sacrificed as a creature: it goes back to its owner, an enchantment
        Assert.Equal((Zone.Battlefield, P1, false), (In(game, it), It(game, it).Controller, Now(game, it).IsCreature));
    }

    [Fact]
    public void Dazzling_Theater_lets_creatures_pay_for_creatures_only()
    {
        var game = Start(); var room = Cast(game, "Dazzling Theater // Prop Room"); game.Emit(new PoolEmptied(P0));
        var a = Put(game, Bear); var b = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(b, Creature("Fresh"), P0, P0, Zone.Hand))); game.MoveToZone(b, Zone.Battlefield, P0); Settle(game);
        var bear = Put(game, "Grizzly Bears", zone: Zone.Hand); var spell = Put(game, "Divination", zone: Zone.Hand); var trick = Put(game, "Giant Growth", zone: Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([bear], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).Distinct());
        CastIt(game, bear);
        Assert.Equal((Zone.Battlefield, true, true), (In(game, bear), It(game, a).Tapped, It(game, b).Tapped));
        Dies(game, room);
    }

    [Fact]
    public void Prop_Room_wakes_your_creatures_on_their_turn()
    {
        var game = Start(); CastBack(game, "Dazzling Theater // Prop Room"); 
        var a = Put(game, Bear); var land = Put(game, "Forest"); var foe = Put(game, Creature("Foe"), P1);
        foreach (var x in new[] { a, land, foe }) game.Emit(new Tapped(x));
        Wakes(game, P1); Assert.Equal((false, true, false), (It(game, a).Tapped, It(game, land).Tapped, It(game, foe).Tapped));
        game.Emit(new Tapped(foe)); Wakes(game, P0); Assert.True(It(game, foe).Tapped);
    }

    [Fact]
    public void Doomsday_Excruciator_leaves_the_bottom_six_and_a_small_library_alone()
    {
        var game = Start();
        foreach (var id in game.State.Player(P1).Library.Skip(5).ToList()) game.MoveToZone(id, Zone.Graveyard);
        var bottom = game.State.Player(P0).Library.TakeLast(6).ToList();
        var it = Cast(game, "Doomsday Excruciator", each: 10);
        Assert.Equal(bottom, game.State.Player(P0).Library); Assert.Equal((5, 0), (Library(game, P1), game.State.Player(P1).Exile.Count));
        Assert.All(game.State.Player(P0).Exile, x => Assert.True(It(game, x).FaceDown));
        Next(game, P1, Step.Upkeep); Assert.Equal(0, Hand(game));
        Next(game, P0, Step.Upkeep); Assert.Equal((1, true), (Hand(game), Has(game, it, "flying")));
    }

    [Fact]
    public void Enduring_Innocence_draws_once_a_turn_and_comes_back_a_plain_enchantment()
    {
        var game = Start(); var it = Put(game, "Enduring Innocence"); Settle(game);
        Assert.Equal((0, true), (Hand(game), Has(game, it, "lifelink")));
        Enter(game, "Hill Giant"); Assert.Equal(0, Hand(game));
        Cast(game, "Raise the Alarm"); Assert.Equal(1, Hand(game)); Enter(game, "Grizzly Bears"); Assert.Equal(1, Hand(game));
        Enter(game, "Grizzly Bears", P1); Next(game, P1); Enter(game, "Grizzly Bears"); Assert.Equal(2, Hand(game));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "Enchantment/"), (In(game, it), Types(game, it)));
        Next(game, P0); Cast(game, "Raise the Alarm"); Assert.Equal(3, Hand(game));
        Dies(game, it); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Enduring_Innocence_measures_who_enters_with_counters()
    {
        var game = Start(); Put(game, "Enduring Innocence"); Dies(game, Put(game, Bear, P1));
        Cast(game, "Patched Plaything"); // 4/3 with two -1/-1 counters
        Assert.Equal(1, Hand(game));
        Next(game, P0); Dies(game, Put(game, Creature("Zero", 2, 2), P1)); Cast(game, "Undead Sprinter"); Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Enduring_Vitality_makes_every_creature_a_tree()
    {
        var game = Start(); var it = Put(game, "Enduring Vitality"); var bear = Put(game, Bear); var foe = Put(game, Creature("Foe"), P1); var screen = Put(game, Thing("Rock", "{1}", "Artifact"));
        Assert.Equal(("BGRUW", "BGRUW", "", "", true), (Makes(game, it), Makes(game, bear), Makes(game, foe, P1), Makes(game, screen), Has(game, it, "vigilance")));
        Dies(game, it); Assert.Equal(("BGRUW", "", "Enchantment/"), (Makes(game, bear), Makes(game, it), Types(game, it)));
        var fresh = Cast(game, "Raise the Alarm"); Assert.Equal("", Makes(game, Tokens(game)[0].Id));
        Dies(game, it); Assert.Equal((Zone.Graveyard, ""), (In(game, it), Makes(game, bear)));
    }

    [Theory]
    [InlineData(true, false, 6)]
    [InlineData(false, true, 2)]
    public void Fear_of_Missing_Out_attacks_twice_with_delirium(bool delirious, bool tapped, int damage)
    {
        var game = Start(new Do("Fear of Missing Out")); var it = Put(game, "Fear of Missing Out"); if (delirious) Delirium(game);
        game.PlayTurn(P0);
        // 2, untapped by its trigger, then 2 again (its second attack sets nothing off).
        Assert.Equal((20 - (delirious ? 4 : 2), true, true), (Life(game, P1), It(game, it).Tapped, damage > 0 && tapped == !delirious));
    }

    [Fact]
    public void Fear_of_Missing_Out_discards_first()
    {
        var game = Start(new Do("Held")); var held = Put(game, Creature("Held"), zone: Zone.Hand);
        Cast(game, "Fear of Missing Out"); Assert.Equal((Zone.Graveyard, "Forest"), (In(game, held), Held(game)));
        Empty(game, P0); Enter(game, "Fear of Missing Out"); Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Fear_of_Missing_Out_without_its_target_gives_no_second_combat()
    {
        var game = Start(new Do("Test Bear")); var it = Enter(game, "Fear of Missing Out"); var bear = Put(game, Bear); Delirium(game);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0)); game.Emit(new AttackersDeclared(P0, [it], new[] { it }.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        game.CheckStateAndTriggers(); Assert.Single(game.State.Stack);
        game.MoveToZone(bear, Zone.Hand); Settle(game);
        Assert.DoesNotContain(game.Log, x => x.GetType().Name.Contains("Phase"));
    }

    [Fact]
    public void Ghost_Vacuum_lets_out_the_creatures_it_took()
    {
        var game = Start(); var it = Put(game, "Ghost Vacuum"); var other = Put(game, "Ghost Vacuum");
        var theirs = Put(game, "Hill Giant", P1, Zone.Graveyard); var angel = Put(game, "Serra Angel", P0, Zone.Graveyard); var rock = Put(game, "Shock", P1, Zone.Graveyard); var left = Put(game, "Grizzly Bears", P1, Zone.Graveyard);
        foreach (var (x, by) in new[] { ("Hill Giant", it), ("Serra Angel", it), ("Shock", it), ("Grizzly Bears", other) })
        {
            Agent(game, P0).Wants = x; game.Emit(new Untapped(by)); Use(game, by, "exile target");
        }
        Assert.Equal("Exile,Exile,Exile,Exile", Zones(game, theirs, angel, rock, left));
        game.Emit(new Untapped(it)); Next(game, P1); Mana(game); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("each creature")); Next(game, P0);
        Use(game, it, "each creature");
        Assert.Equal("Battlefield,Battlefield,Exile,Exile", Zones(game, theirs, angel, rock, left));
        Assert.Equal((P0, "1/1", "1 flying", "Creature/Giant Spirit", true, "Red"), (It(game, theirs).Controller, PT(game, theirs), Marks(game, theirs), Types(game, theirs), Has(game, theirs, "flying"), Hues(game, theirs)));
        Assert.Equal(("1/1", true), (PT(game, angel), Has(game, angel, "vigilance")));
        Next(game, P1); Assert.Equal("1/1", PT(game, theirs));
    }

    [Fact]
    public void Grievous_Wound_halves_after_each_blow()
    {
        var game = Start(new Do("P1")); Cast(game, "Grievous Wound");
        var (a, b) = (Put(game, Bear), Put(game, Bear));
        Attack(game, a, b); Clash(game); Assert.Equal(8, Life(game, P1)); // 16, then half
        Hit(game, a, P1, 1, false); Assert.Equal(3, Life(game, P1)); // 7, less 4
        Gain(game, P1, 5); Assert.Equal(3, Life(game, P1));
        Gain(game, P0, 5); Assert.Equal(25, Life(game));
        Hit(game, a, P0, 1, false); Assert.Equal(24, Life(game));
    }

    [Fact]
    public void Leyline_of_Hope_adds_one_and_lifts_at_seven_more()
    {
        var game = Start(); Put(game, "Leyline of Hope"); var bear = Put(game, Bear); var foe = Put(game, Bear, P1);
        Gain(game, P0, 5); Assert.Equal((26, "2/2"), (Life(game), PT(game, bear)));
        Gain(game, P1, 5); Assert.Equal(25, Life(game, P1));
        Put(game, "Leyline of Hope"); Gain(game, P0, 1);
        Assert.Equal((29, "6/6", "2/2"), (Life(game), PT(game, bear), PT(game, foe)));
    }

    [Theory]
    [InlineData("Leyline of Hope")]
    [InlineData("Leyline of Resonance")]
    [InlineData("Leyline of the Void")]
    public void A_leyline_begins_on_the_battlefield_if_you_like(string name)
    {
        foreach (var yes in new[] { true, false })
        {
            var game = Game.Start([new Deck("A", [.. Enumerable.Repeat(Named(name), 40)], null), new Deck("B", [.. Enumerable.Repeat(Cards.Basic("Plains"), 40)], null)], [new Do(yes: yes), new Do()], 1);
            game.PlayTurn(P0);
            Assert.Equal(yes ? 7 : 0, On(game, name));
        }
    }

    [Theory]
    [InlineData("Giant Growth", "Test Bear", 1)]
    [InlineData("Giant Growth", "Foe", 0)]
    [InlineData("Shock", "P0", 0)]
    [InlineData("Enter the Enigma", "Test Bear", 1)]
    public void Leyline_of_Resonance_repeats_what_you_do_to_one_of_yours(string spell, string on, int copies)
    {
        var game = Start(new Do(on)); Put(game, "Leyline of Resonance"); var bear = Put(game, Bear); Put(game, Creature("Foe"), P1);
        Cast(game, spell);
        if (spell == "Giant Growth" && copies == 1) Assert.Equal("8/8", PT(game, bear));
        Assert.Equal(copies, game.Log.Count(x => x.GetType().Name.Contains("Cop")) > 0 ? 1 : 0);
        if (spell == "Enter the Enigma") Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Leyline_of_Resonance_leaves_auras_pairs_and_their_spells_alone()
    {
        var game = Start(new Do("Test Bear|Other"), new Do("Test Bear")); Put(game, "Leyline of Resonance"); var bear = Put(game, Bear); Put(game, Creature("Other")); Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Coordinated Clobbering"); Cast(game, "Pacifism");
        Next(game, P1); Cast(game, "Giant Growth", P1); Assert.Equal("5/5", PT(game, bear));
        Assert.DoesNotContain(game.Log, x => x.GetType().Name.Contains("Copied"));
    }

    [Fact]
    public void Leyline_of_the_Void_empties_their_graveyard_to_be()
    {
        var game = Start(); Put(game, "Leyline of the Void"); var foe = Put(game, Bear, P1); var mine = Put(game, Bear); var top = game.State.Player(P1).Library[0]; var held = Put(game, Bear, P1, Zone.Hand);
        Dies(game, foe); Dies(game, mine); Agent(game, P0).Wants = "P1"; Cast(game, "Tome Scour"); game.MoveToZone(held, Zone.Graveyard); Settle(game);
        Assert.Equal("Exile,Graveyard,Exile,Exile", Zones(game, foe, mine, top, held));
        var rat = Put(game, "Innocuous Rat", P1); Dies(game, rat); Assert.Equal((Zone.Exile, 0), (In(game, rat), FaceDown(game, P1).Count));
    }

    [Fact]
    public void Marina_Vendrells_Grimoire_trades_life_for_cards()
    {
        var game = Start(); var it = Cast(game, "Marina Vendrell's Grimoire"); Assert.Equal((5, int.MaxValue), (Hand(game), Kept(game, P0) > 1000 ? int.MaxValue : Kept(game, P0)));
        Gain(game, P0, 3); Assert.Equal(8, Hand(game));
        Hit(game, Put(game, Bear, P1), P0, 2, false); Assert.Equal(6, Hand(game));
        game.Emit(new LifeChanged(P0, -30, "test")); Settle(game); // it discards all it has, and loses for that
        Assert.True(game.State.Over); Assert.Equal(0, Hand(game));
    }

    [Fact]
    public void Marina_Vendrells_Grimoire_keeps_you_at_no_life_with_cards_in_hand()
    {
        var game = Start(); Enter(game, "Marina Vendrell's Grimoire"); Assert.Equal(0, Hand(game)); // not cast
        for (var i = 0; i < 25; i++) Put(game, Bear, zone: Zone.Hand);
        game.Emit(new LifeChanged(P0, -19, "test")); Settle(game); Hit(game, Put(game, Bear, P1), P0, 2, false);
        Assert.Equal((-1, 4, false), (Life(game), Hand(game), game.State.Over));
        Next(game, P1); Assert.Equal(4, Hand(game));
        Dies(game, game.State.Battlefield.First(x => x.Card.Name.StartsWith("Marina")).Id); Assert.True(game.State.Over);
    }

    [Theory]
    [InlineData(true, "Legend|Seer", 0)]
    [InlineData(false, "", 1)]
    public void Nashi_takes_legends_and_enchantments_or_grows(bool yes, string held, int counters)
    {
        var me = new Do(yes: yes); var game = Start(me); var it = Put(game, "Nashi, Searcher in the Dark"); Put(game, Thing("Older", "{1}", "Enchantment"), zone: Zone.Graveyard);
        Count(game, it, "+1/+1", 1);
        foreach (var x in new[] { Creature("Bear"), Thing("Seer", "{1}", "Enchantment"), Legend(Creature("Legend")) }) Top(game, x);
        Attack(game, it); Clash(game);
        Assert.Equal((held, counters + 1, true), (Held(game), Counters(game, it), Has(game, it, "menace")));
        Assert.DoesNotContain(me.Asked, x => x.Contains("Older|") || x.Contains("Bear|"));
    }

    [Fact]
    public void Nashi_grows_when_there_is_nothing_to_take()
    {
        var me = new Do(); var game = Start(me); var it = Put(game, "Nashi, Searcher in the Dark");
        Attack(game, it); Clash(game);
        Assert.Equal((1, 2, 0), (Counters(game, it), game.State.Player(P0).Graveyard.Count, Hand(game)));
    }

    [Fact]
    public void Peer_Past_the_Veil_counts_what_you_discarded()
    {
        var game = Start(); foreach (var x in new[] { Creature("A"), Named("Smoky Lounge // Misty Salon"), Named("Living Phone") }) Put(game, x, zone: Zone.Hand);
        Cast(game, "Peer Past the Veil"); Assert.Equal(3, Hand(game)); // creature, enchantment, artifact; it isn't there yet
        Empty(game, P0); Cast(game, "Peer Past the Veil"); Assert.Equal(4, Hand(game)); // the first is an instant
    }
    [Theory]
    [InlineData("flying", "1 flying")]
    [InlineData("lifelink", "1 lifelink")]
    [InlineData("+1/+1", "1 +1/+1")]
    public void Reluctant_Role_Model_chooses_its_lesson(string says, string marks)
    {
        var me = new Do(says: says); var game = Start(me); var it = Put(game, "Reluctant Role Model");
        Begin(game, Step.Main2); Assert.Equal("", Marks(game, it));
        Begin(game, Step.Main1); Survive(game, it);
        Assert.Equal((marks, says != "+1/+1", true), (Marks(game, it), says != "+1/+1" && Has(game, it, says), me.Asked.Count > 0));
    }

    [Fact]
    public void Reluctant_Role_Model_hands_every_counter_on()
    {
        var game = Start(new Do("Heir|Big")); var it = Put(game, "Reluctant Role Model"); var heir = Put(game, Creature("Heir", 4, 4)); var a = Put(game, Bear); var foe = Put(game, Creature("Foe"), P1);
        Count(game, a, "+1/+1", 2); Count(game, a, "flying", 1); Count(game, foe, "+1/+1", 1);
        Dies(game, a); Assert.Equal("2 +1/+1,1 flying", Marks(game, heir));
        Dies(game, foe); Assert.Equal("2 +1/+1,1 flying", Marks(game, heir));
        Count(game, it, "lifelink", 1); Dies(game, it); Assert.Equal("2 +1/+1,1 flying,1 lifelink", Marks(game, heir));
    }

    [Fact]
    public void Reluctant_Role_Model_and_a_friend_die_together()
    {
        var game = Start(new Do("Heir")); var it = Put(game, "Reluctant Role Model"); var a = Put(game, Bear); var heir = Put(game, Creature("Heir", 4, 9));
        Count(game, a, "lifelink", 1); Count(game, it, "+1/+1", 1);
        Cast(game, "Pyroclasm"); Assert.Equal("1 lifelink", Marks(game, heir)); // it is 3/3 and lives
        Cast(game, "Pyroclasm"); Assert.Equal("1 +1/+1,1 lifelink", Marks(game, heir));
    }

    [Fact]
    public void Silent_Hallcreeper_chooses_each_once()
    {
        var me = new Do("Hill Giant", says: "counters|draw|copy"); var game = Start(me, new Do()); var it = Put(game, "Silent Hallcreeper"); Put(game, "Hill Giant"); Put(game, Creature("Foe"), P1);
        Assert.Equal("", Blocks(game, Agent(game, P1), it));
        Hit(game, it, P1, 1); Assert.Equal("3/3", PT(game, it));
        Hit(game, it, P1, 1); Assert.Equal(1, Hand(game));
        Hit(game, it, P1, 1); Assert.Equal((2, "5/5", "Hill Giant"), (On(game, "Hill Giant"), PT(game, it), string.Join("+", Filters.NamesOf(It(game, it)))));
        Hit(game, it, P1, 1); Assert.Equal((1, 2), (Hand(game), Counters(game, it)));
        game.Emit(new CombatEnded()); Assert.Equal("Foe>Hill Giant", Blocks(game, Agent(game, P1), it));
        Assert.DoesNotContain(me.Asked, x => x.Contains("Hallcreeper|") || x.Contains("Foe|"));
    }

    [Fact]
    public void Silent_Hallcreeper_alone_has_two_choices_and_then_none()
    {
        var me = new Do(says: "copy|draw|counters"); var game = Start(me); var it = Put(game, "Silent Hallcreeper");
        for (var i = 0; i < 4; i++) Hit(game, it, P1, 1);
        Assert.Equal((1, 2), (Hand(game), Counters(game, it)));
        Blink(game, it); Hit(game, it, P1, 1); Assert.Equal(3, Hand(game) + Counters(game, it) / 2 + 1);
    }

    [Fact]
    public void The_Jolly_Balloon_Man_blows_up_a_copy_for_a_turn()
    {
        var me = new Do("Serra Angel"); var game = Start(me); var it = Cast(game, "The Jolly Balloon Man"); Assert.True(Has(game, it, "haste"));
        var angel = Put(game, "Serra Angel"); Use(game, it);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1", "Creature/Angel Balloon", "WhiteRed", true, true, true), (PT(game, token), Types(game, token), Hues(game, token), Has(game, token, "haste"), Has(game, token, "flying"), Has(game, token, "vigilance")));
        Assert.DoesNotContain(me.Asked, x => x.Contains("Balloon Man|") || x.EndsWith("Balloon Man"));
        Begin(game, Step.End); Assert.Empty(Tokens(game)); Assert.Equal(Zone.Battlefield, In(game, angel));
        game.Emit(new Untapped(it)); Mana(game); Assert.Empty(Abilities(game, it)); // not in the end step
    }

    [Fact]
    public void The_Jolly_Balloon_Mans_copy_of_a_glimmer_or_an_overlord()
    {
        var game = Start(new Do("Enduring Vitality|P1")); var it = Put(game, "The Jolly Balloon Man"); Put(game, "Enduring Vitality"); var seer = Put(game, "Infernal Phantom");
        Use(game, it, "create"); Assert.Equal(("Creature Enchantment/Balloon Elk Glimmer", "4/3"), (Types(game, Tokens(game)[0].Id), PT(game, seer)));
        Begin(game, Step.End); Assert.Empty(Tokens(game)); // a token doesn't come back
        Next(game, P0); game.Emit(new Untapped(it)); var lord = Put(game, "Overlord of the Boilerbilges"); Settle(game); var life = Life(game, P1);
        Agent(game, P0).Wants = "P1|Overlord of the Boilerbilges"; Use(game, it, "create"); Assert.Equal((life - 4, "1/1", ""), (Life(game, P1), PT(game, Tokens(game)[0].Id), Marks(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void The_Tale_of_Tamiyo_goes_on_while_the_types_agree()
    {
        var game = Start();
        foreach (var x in new[] { "Artifact", "Instant", "Sorcery", "Instant Artifact", "Artifact Creature", "Creature", "Creature" }) Top(game, Thing("Card", "{1}", x.Split(' ')));
        // creature+creature: draw (artifact creature); instant artifact+sorcery: stop.
        Enter(game, "The Tale of Tamiyo");
        Assert.Equal((1, 4), (Hand(game), game.State.Player(P0).Graveyard.Count));
    }

    [Fact]
    public void The_Tale_of_Tamiyo_casts_what_you_can_pay_and_is_sacrificed()
    {
        var game = Start(new Do("Shock|Tamiyo, Field Researcher|P1")); var it = Put(game, "The Tale of Tamiyo"); Settle(game); foreach (var x in game.State.Player(P0).Graveyard.ToList()) game.MoveToZone(x, Zone.Exile);
        var (shock, tamiyo, jace) = (Put(game, "Shock", zone: Zone.Graveyard), Put(game, "Tamiyo, Field Researcher", zone: Zone.Graveyard), Put(game, "Jace Beleren", zone: Zone.Graveyard)); var theirs = Put(game, "Shock", P1, Zone.Graveyard);
        Mana(game); game.Emit(new CountersChanged(it, "lore", 4 - Counters(game, it, "lore"))); Settle(game);
        Assert.Equal("Exile,Exile,Graveyard,Graveyard,Graveyard", Zones(game, shock, tamiyo, jace, theirs, it));
        Assert.Equal((18, 1), (Life(game, P1), On(game, "Tamiyo, Field Researcher")));
        Assert.Equal(20 - 1 - 4, Pool(game));
    }

    [Theory]
    [InlineData("none", false)]
    [InlineData("zombie", false)]
    [InlineData("bear", true)]
    [InlineData("theirs", true)]
    public void Undead_Sprinter_rises_after_a_death(string died, bool can)
    {
        var game = Start(); var it = Put(game, "Undead Sprinter", zone: Zone.Graveyard);
        if (died != "none") Dies(game, Put(game, died == "zombie" ? Creature("Z", type: "Zombie") : Bear, died == "theirs" ? P1 : P0));
        Assert.Equal(can, CanCast(game, it));
        if (!can) return;
        CastIt(game, it); Assert.Equal(("3/3", true, true), (PT(game, it), Has(game, it, "haste"), Has(game, it, "trample")));
        Dies(game, it); Assert.True(CanCast(game, it));
        Next(game, P1); Next(game, P0); Assert.False(CanCast(game, it));
        Dies(game, Put(game, Bear)); Assert.Equal("2/2", PT(game, Cast(game, "Undead Sprinter")));
        Assert.False(CanPay(game, it, 2, Color.Red));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Unidentified_Hovership_takes_one_and_leaves_a_stranger(bool takes, int left)
    {
        var me = new Do(takes ? "Victim" : "", few: true); var game = Start(me, new Do());
        var victim = Put(game, Creature("Victim", 3, 5), P1); Put(game, Creature("Wall", 0, 6), P1);
        var it = Cast(game, "Unidentified Hovership"); Assert.Equal(takes ? Zone.Exile : Zone.Battlefield, In(game, victim));
        Assert.DoesNotContain(me.Asked, x => x.Contains("Wall"));
        Dies(game, it); Assert.Equal((left, 0), (FaceDown(game, P1).Count, FaceDown(game).Count));
        Assert.Equal(takes ? Zone.Exile : Zone.Battlefield, In(game, victim));
        Assert.Equal(left, game.State.Player(P1).Graveyard.Count);
    }

    [Fact]
    public void Unidentified_Hovership_took_a_token_or_flies_with_a_crew_of_one()
    {
        var game = Start(new Do("Soldier")); Cast(game, "Raise the Alarm"); var it = Cast(game, "Unidentified Hovership");
        Assert.Single(Tokens(game));
        Use(game, it, "crew"); Assert.Equal((true, "2/2", true), (Now(game, it).IsCreature, PT(game, it), Has(game, it, "flying")));
        Dies(game, it); Assert.Empty(FaceDown(game)); // a token is no card
    }

    [Theory]
    [InlineData("Red", "R")]
    [InlineData("Blue", "U")]
    public void Valgavoths_Lair_is_a_tapped_land_and_an_enchantment(string says, string makes)
    {
        var game = Start(new Do(says: says)); var seer = Put(game, "Infernal Phantom");
        var (it, tapped) = Land(game, "Valgavoth's Lair"); game.Emit(new Untapped(it));
        Assert.Equal((true, makes, true, "4/3"), (tapped, Makes(game, it), Has(game, it, "hexproof"), PT(game, seer)));
    }

    [Theory]
    [InlineData("Theirs")]
    [InlineData("Mine")]
    public void Victor_counts_to_three_in_a_turn(string wants)
    {
        var me = new Do("none", picks: wants); var game = Start(me); Put(game, "Victor, Valgavoth's Seneschal");
        var mine = Put(game, Creature("Mine"), zone: Zone.Graveyard); var theirs = Put(game, Creature("Theirs"), P1, Zone.Graveyard); Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P1, Zone.Hand);
        var library = Library(game);
        void Play() => Enter(game, "Trapped in the Screen");
        Play(); Assert.Equal((1, 2), (me.Asked.Count(x => x.StartsWith("Surveil")), Hand(game, P1)));
        Play(); Assert.Equal((1, 1), (me.Asked.Count(x => x.StartsWith("Surveil")), Hand(game, P1)));
        Play(); Assert.Equal((P0, 1), (It(game, wants == "Mine" ? mine : theirs).Controller, Hand(game, P1)));
        Assert.Equal(wants == "Mine" ? "Battlefield,Graveyard" : "Graveyard,Battlefield", Zones(game, mine, theirs));
        Play(); Assert.Equal((1, 1), (me.Asked.Count(x => x.StartsWith("Surveil")), Hand(game, P1)));
        Assert.Contains("Graveyard", Zones(game, mine, theirs));
        Next(game, P1); Play(); Assert.Equal((2, 1), (me.Asked.Count(x => x.StartsWith("Surveil")), Hand(game, P1)));
    }

    [Fact]
    public void Winter_draws_for_both_and_wards()
    {
        var game = Start(null, new Do("Winter, Misanthropic Guide")); var it = Put(game, "Winter, Misanthropic Guide"); Delirium(game);
        Next(game, P1, Step.Upkeep); Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Next(game, P0, Step.Upkeep); Assert.Equal((2, 2), (Hand(game), Hand(game, P1)));
        Assert.Equal((3, 7), (Kept(game, P1), Kept(game, P0)));
        Put(game, "Shock", zone: Zone.Graveyard); Put(game, "Divination", zone: Zone.Graveyard); Assert.Equal(2, Kept(game, P1));
        var spell = Put(game, "Murder", P1, Zone.Hand); game.Emit(new ManaAdded(P1, Color.Black, 3)); CastIt(game, spell, P1); Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(7, true)]
    public void Abhorrent_Oculus_eats_six_cards(int cards, bool can)
    {
        var game = Start(null, new Do()); Mills(game, cards); Mills(game, 6, P1);
        var it = Put(game, "Abhorrent Oculus", zone: Zone.Hand); Assert.Equal(can, CanCast(game, it));
        if (!can) return;
        CastIt(game, it); Assert.Equal((1, 6, "5/5", true), (game.State.Player(P0).Graveyard.Count, game.State.Player(P0).Exile.Count, PT(game, it), Has(game, it, "flying")));
        Next(game, P1, Step.Upkeep); Assert.Equal((1, 0), (FaceDown(game).Count, FaceDown(game, P1).Count));
        Next(game, P0, Step.Upkeep); Assert.Single(FaceDown(game));
    }

    [Theory]
    [InlineData("player", 1)]
    [InlineData("toys", 0)]
    [InlineData("walker", 0)]
    [InlineData("both", 1)]
    public void Dollmakers_Shop_makes_a_toy_for_an_attack_on_a_player(string how, int toys)
    {
        var game = Start(); Cast(game, "Dollmaker's Shop // Porcelain Gallery"); var (a, b) = (Put(game, Bear), Put(game, Bear)); var phone = Put(game, "Living Phone"); var jace = Put(game, "Jace Beleren", P1); Loyal(game, jace, 5);
        var (at, walker) = (TargetRef.Of(P1), TargetRef.Of(jace));
        if (how == "player") Charge(game, (a, at), (b, at)); if (how == "toys") Charge(game, (phone, at)); if (how == "walker") Charge(game, (a, walker)); if (how == "both") Charge(game, (a, at), (b, walker), (phone, at));
        Assert.Equal(toys, Tokens(game).Count);
        if (toys > 0) Assert.Equal(("1/1", "Artifact Creature/Toy", "White"), (PT(game, Tokens(game)[0].Id), Types(game, Tokens(game)[0].Id), Hues(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Porcelain_Gallery_measures_by_the_crowd()
    {
        var game = Start(new Do("Big")); CastBack(game, "Dollmaker's Shop // Porcelain Gallery"); var big = Put(game, Creature("Big", 6, 6)); var foe = Put(game, Bear, P1); Assert.Equal("1/1", PT(game, big));
        Count(game, big, "+1/+1", 1); var bear = Put(game, Bear); Assert.Equal(("3/3", "2/2", "2/2"), (PT(game, big), PT(game, bear), PT(game, foe)));
        Cast(game, "Give In to Violence"); Assert.Equal("5/5", PT(game, big));
        Manifested(game, "Hill Giant"); Assert.Equal("3/3", PT(game, FaceDown(game)[0].Id)); Dies(game, bear); Assert.Equal("5/5", PT(game, big));
    }

    [Theory]
    [InlineData("Hill Giant", P0Side, true, false)]
    [InlineData("Shock", P0Side, true, true)]
    [InlineData("Hill Giant", 1, true, false)]
    [InlineData("Hill Giant", P0Side, false, true)]
    public void Hauntwoods_Shrieker_turns_a_creature_card_up(string card, int side, bool yes, bool down)
    {
        var game = Start(new Do(yes: yes)); var it = Put(game, "Hauntwoods Shrieker"); var who = new PlayerId(side);
        var id = Put(game, card, who, Zone.Library); game.Manifest(id, who); Settle(game);
        Use(game, it, "reveal"); Assert.Equal((down, Zone.Battlefield), (It(game, id).FaceDown, In(game, id)));
        Assert.True(It(game, id).IsKnownTo(P1) || !down);
    }

    const int P0Side = 0;

    [Fact]
    public void Hauntwoods_Shrieker_manifests_as_it_attacks()
    {
        var game = Start(); var it = Put(game, "Hauntwoods Shrieker"); Attack(game, it); Assert.Single(FaceDown(game));
        var rock = Manifested(game, "Living Phone"); Agent(game, P0).Wants = "Living Phone"; Use(game, it, "reveal"); Assert.False(It(game, rock).FaceDown);
    }

    [Fact]
    public void Nikos_shards_are_enchantments_that_scry_first()
    {
        var game = Start(new Do("none")); var seer = Put(game, "Infernal Phantom"); var it = Enter(game, "Niko, Light of Hope");
        Assert.Equal((2, "6/3"), (Tokens(game).Count, PT(game, seer)));
        var shard = Tokens(game)[0].Id; Assert.Equal("Enchantment/Shard", Types(game, shard));
        Use(game, shard); Assert.Equal((1, 1), (Tokens(game).Count, Hand(game)));
    }

    [Fact]
    public void Niko_gives_a_stolen_creature_back_to_its_owner_and_not_a_legend()
    {
        var me = new Do("Serra Angel|Norin, Swift Survivalist"); var game = Start(me); var it = Enter(game, "Niko, Light of Hope"); Put(game, "Norin, Swift Survivalist");
        var angel = Put(game, "Serra Angel", P1); game.Emit(new ControlChanged(angel, P0)); game.Emit(new SummoningSicknessCleared(P0));
        Next(game, P1); Use(game, it, "exile"); Assert.Equal((2, Zone.Exile), (On(game, "Serra Angel"), In(game, angel)));
        Assert.DoesNotContain(me.Asked, x => x.Contains("Norin"));
        Begin(game, Step.End, P1); Assert.Equal((0, 1), (On(game, "Serra Angel"), On(game, "Serra Angel", P1)));
        Assert.All(Tokens(game), x => Assert.Equal("Enchantment/Shard", Types(game, x.Id)));
    }

    [Fact]
    public void Overlord_of_the_Boilerbilges_burns_as_it_enters_and_attacks()
    {
        var game = Start(new Do("P1")); var it = CastAs(game, "Overlord of the Boilerbilges");
        Assert.Equal(("4 time", false, 16), (Marks(game, it), Now(game, it).IsCreature, Life(game, P1)));
        for (var i = 0; i < 4; i++) { Begin(game, Step.End, P1); Begin(game, Step.End); }
        Assert.Equal(("", "5/5"), (Marks(game, it), PT(game, it)));
        Attack(game, it); Assert.Equal(12, Life(game, P1));
        Begin(game, Step.Main2); var whole = Cast(game, "Overlord of the Boilerbilges"); Assert.Equal((8, true, ""), (Life(game, P1), Now(game, whole).IsCreature, Marks(game, whole)));
    }

    [Fact]
    public void The_Wandering_Rescuer_hides_the_tapped()
    {
        var game = Start(null, new Do("none")); Next(game, P1); var (a, b) = (Put(game, Creature("A")), Put(game, Creature("B", type: "Soldier", cost: "{W}") with { }));
        var it = Put(game, "The Wandering Rescuer", zone: Zone.Hand); game.Emit(new ManaAdded(P0, Color.White, 3)); game.Emit(new PriorityGiven(P0));
        CastIt(game, it); Assert.Equal((true, true, 0), (It(game, a).Tapped, It(game, b).Tapped, Pool(game)));
        Assert.Equal((true, true, true, false), (Has(game, a, "hexproof"), Has(game, b, "hexproof"), Has(game, it, "double strike"), Has(game, it, "hexproof")));
        game.Emit(new Tapped(it)); Assert.False(Has(game, it, "hexproof")); game.Emit(new Untapped(a)); Assert.False(Has(game, a, "hexproof"));
        var foe = Put(game, Bear, P1); game.Emit(new Tapped(foe)); Assert.False(Has(game, foe, "hexproof"));
        Cast(game, "Murder", P1); Assert.DoesNotContain(Agent(game, P1).Asked, x => x.Contains("B|") || x.EndsWith("|B"));
    }

    [Theory]
    [InlineData(3, Zone.Exile)]
    [InlineData(2, Zone.Battlefield)]
    public void Valgavoth_costs_three_permanents_to_touch(int spare, Zone zone)
    {
        var game = Start(null, new Do("Valgavoth, Terror Eater")); var it = Put(game, "Valgavoth, Terror Eater"); for (var i = 0; i < spare; i++) Put(game, Creature("Fodder"), P1); Put(game, "Swamp", P1);
        Cast(game, "Murder", P1); Assert.Equal(zone == Zone.Exile ? Zone.Graveyard : Zone.Battlefield, In(game, it));
        Assert.Equal(spare == 3 ? 0 : 2, On(game, "Fodder", P1)); Assert.Equal(1, On(game, "Swamp", P1));
    }

    [Fact]
    public void Valgavoth_plays_what_it_took_for_life_on_your_turn()
    {
        var game = Start(new Do("P1")); var it = Put(game, "Valgavoth, Terror Eater"); Assert.True(Has(game, it, "flying") && Has(game, it, "lifelink"));
        var (giant, land, shock) = (Put(game, "Hill Giant", P1), Put(game, "Swamp", P1), Put(game, "Shock", P1, Zone.Hand)); foreach (var x in new[] { giant, land, shock }) Dies(game, x);
        Assert.Equal("Exile,Exile,Exile", Zones(game, giant, land, shock));
        bool Offers(ObjectId x) { game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).Any(y => y is CastSpell c && c.Card == x || y is PlayLand l && l.Card == x); }
        Assert.True(Offers(giant) && Offers(land) && Offers(shock));
        CastIt(game, giant); Assert.Equal((P0, 16), (It(game, giant).Controller, Life(game)));
        Dies(game, giant); Assert.Equal(Zone.Graveyard, In(game, giant)); // it was yours
        Next(game, P1); Assert.False(Offers(shock)); Next(game, P0); Assert.True(Offers(shock));
        CastIt(game, shock); Assert.Equal((15, 18), (Life(game), Life(game, P1)));
        Mana(game); Assert.Equal(1, 1);
    }

    [Fact]
    public void Found_Footage_shows_you_their_faces()
    {
        var game = Start(); var id = Put(game, "Hill Giant", P1, Zone.Library); game.Manifest(id, P1); Settle(game); Assert.False(It(game, id).IsKnownTo(P0));
        Enter(game, "Found Footage"); Assert.True(It(game, id).IsKnownTo(P0));
        var later = Put(game, "Shock", P1, Zone.Library); game.Manifest(later, P1); Settle(game); Assert.True(It(game, later).IsKnownTo(P0));
        var mine = Manifested(game, "Shock"); Assert.False(It(game, mine).IsKnownTo(P1));
    }
    // The set's own things together.

    [Theory]
    [InlineData("Hill Giant", Zone.Battlefield)]
    [InlineData("Shock", Zone.Graveyard)]
    public void Come_Back_Wrong_on_a_manifest_looks_at_the_card(string card, Zone zone)
    {
        var game = Start(new Do("none")); var id = Put(game, card, P1, Zone.Library); game.Manifest(id, P1); Settle(game);
        Cast(game, "Come Back Wrong"); Assert.Equal((zone, false), (In(game, id), It(game, id).FaceDown));
    }

    [Fact]
    public void Duskmourns_Domination_holds_a_manifest_that_can_still_turn_up()
    {
        var game = Start(new Do("none")); var id = Put(game, "Serra Angel", P1, Zone.Library); game.Manifest(id, P1); Settle(game);
        Cast(game, "Duskmourn's Domination"); Assert.Equal((P0, "-1/2"), (It(game, id).Controller, PT(game, id)));
        Assert.Contains(id, FaceUps(game)); Up(game, id); Assert.Equal(("1/4", false), (PT(game, id), Has(game, id, "flying")));
    }

    [Fact]
    public void Duskmourns_Domination_leaves_what_is_given_later()
    {
        var game = Start(new Do("Serra Angel")); var angel = Put(game, "Serra Angel", P1); Cast(game, "Duskmourn's Domination");
        Cast(game, "Give In to Violence"); Assert.Equal(("3/6", true, false), (PT(game, angel), Has(game, angel, "lifelink"), Has(game, angel, "vigilance")));
    }

    [Fact]
    public void Valgavoth_casts_either_half_of_a_room_for_its_own_value()
    {
        var game = Start(new Do("none")); Put(game, "Valgavoth, Terror Eater"); var room = Put(game, "Dollmaker's Shop // Porcelain Gallery", P1); Settle(game); Dies(game, room); Assert.Equal(Zone.Exile, In(game, room));
        game.Emit(new PriorityGiven(P0)); var ways = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == room).ToList(); Assert.Equal(2, ways.Count);
        CastIt(game, room, way: x => x.Alternative == ways[1].Alternative);
        Assert.Contains((string.Join("+", Filters.NamesOf(It(game, room))), Life(game)), new[] { ("Porcelain Gallery", 14), ("Dollmaker's Shop", 18) });
        Dies(game, room); Assert.Equal(Zone.Graveyard, In(game, room));
        var other = Put(game, "Dollmaker's Shop // Porcelain Gallery", P1); Settle(game); Dies(game, other); var life = Life(game);
        game.Emit(new PriorityGiven(P0)); CastIt(game, other, way: x => x.Alternative == ways[0].Alternative);
        Assert.Equal(20 - 8, 20 - (20 - life) - (life - Life(game)));
    }

    [Fact]
    public void Dazzling_Theater_helps_an_overlord_impend()
    {
        var game = Start(new Do("P1")); Cast(game, "Dazzling Theater // Prop Room"); game.Emit(new PoolEmptied(P0));
        for (var i = 0; i < 2; i++) Put(game, Bear); for (var i = 0; i < 2; i++) Put(game, Creature("Imp", cost: "{R}", type: "Imp"));
        var it = Put(game, "Overlord of the Boilerbilges", zone: Zone.Hand); game.Emit(new PriorityGiven(P0));
        CastIt(game, it); Assert.Equal(("4 time", 16), (Marks(game, it), Life(game, P1)));
    }

    [Fact]
    public void Haunted_Screen_alive_and_new_cant_tap()
    {
        var game = Start(); var it = Cast(game, "Haunted Screen"); Assert.NotEqual("", Makes(game, it));
        Use(game, it, "seven"); Assert.Equal("", Makes(game, it));
    }

    [Fact]
    public void Leyline_of_the_Void_lets_tokens_die()
    {
        var game = Start(); Put(game, "Leyline of the Void"); Cast(game, "Raise the Alarm"); var it = Tokens(game)[0].Id; game.Emit(new ControlChanged(it, P1));
        Dies(game, it); Assert.Equal("4/4", PT(game, Cast(game, "Cackling Slasher")));
    }

    [Fact]
    public void Leyline_of_Hope_counts_each_lifelinker()
    {
        var game = Start(); Put(game, "Leyline of Hope"); var (a, b) = (Put(game, Quick("A", "Lifelink")), Put(game, Quick("B", "Lifelink")));
        Attack(game, a, b); Clash(game); Assert.Equal(26, Life(game));
    }

    static CardDefinition Quick(string name, string keyword, int power = 2, int toughness = 2) => Creature(name, power, toughness) with { Keywords = [keyword] };

    [Fact]
    public void Unidentified_Hovership_pays_the_cards_owner()
    {
        var game = Start(new Do("Victim"), new Do()); var victim = Put(game, Creature("Victim")); game.Emit(new ControlChanged(victim, P1));
        var it = Cast(game, "Unidentified Hovership"); Dies(game, it); Assert.Equal((1, 0), (FaceDown(game).Count, FaceDown(game, P1).Count));
    }

    [Fact]
    public void Unidentified_Hovership_gone_first_exiles_and_pays_nothing()
    {
        var game = Start(new Do("Victim"), new Do()); var victim = Put(game, Creature("Victim"), P1); var it = Cast(game, "Unidentified Hovership", settle: false); Step1(game);
        game.MoveToZone(it, Zone.Graveyard); Settle(game); Assert.Equal((Zone.Exile, 0), (In(game, victim), FaceDown(game, P1).Count));
    }

    [Fact]
    public void Norin_lends_a_stolen_runner_and_loses_a_token()
    {
        var game = Start(); Put(game, "Norin, Swift Survivalist"); var stolen = Put(game, "Hill Giant", P1); game.Emit(new ControlChanged(stolen, P0)); Cast(game, "Raise the Alarm"); var token = Tokens(game)[0].Id;
        var (x, y) = (Put(game, Bear, P1), Put(game, Bear, P1)); var foe = Put(game, Creature("Foe"), P1); 
        Attack(game, stolen, token); Block(game, (x, stolen), (y, token));
        Assert.Single(Tokens(game)); game.Emit(new CombatEnded()); Begin(game, Step.Main2); Mana(game); CastIt(game, stolen); Assert.Equal((P0, Zone.Battlefield, Zone.Battlefield), (It(game, stolen).Controller, In(game, stolen), In(game, foe)));
    }

    [Fact]
    public void Norin_leaves_their_blocked_creatures_alone()
    {
        var me = new Do(); var game = Start(me); Put(game, "Norin, Swift Survivalist"); var foe = Put(game, Bear, P1); var wall = Put(game, Bear); Next(game, P1); me.Asked.Clear();
        Attack(game, foe); Block(game, (wall, foe)); Assert.Empty(me.Asked); Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Grievous_Wound_and_the_Grimoire_empty_a_hand()
    {
        var game = Start(new Do("P0")); Enter(game, "Marina Vendrell's Grimoire"); for (var i = 0; i < 20; i++) Put(game, Bear, zone: Zone.Hand);
        Cast(game, "Grievous Wound"); Hit(game, Put(game, Bear, P1), P0, 2, false); Assert.Equal((9, 9), (Life(game), Hand(game)));
    }

    [Fact]
    public void Victor_finds_nothing_the_third_time_and_a_room_opened_counts()
    {
        var me = new Do("none"); var game = Start(me); Put(game, "Victor, Valgavoth's Seneschal"); Put(game, Bear, P1, Zone.Hand);
        var room = Cast(game, "Smoky Lounge // Misty Salon"); Unlock(game, room, true); Assert.Equal(0, Hand(game, P1));
        foreach (var x in game.State.Player(P0).Graveyard.Concat(game.State.Player(P1).Graveyard).ToList()) game.MoveToZone(x, Zone.Exile);
        var count = game.State.Battlefield.Count(); Enter(game, "Valgavoth's Lair"); Assert.Equal(count + 1, game.State.Battlefield.Count());
    }

    [Fact]
    public void Enduring_glimmers_fall_together_and_come_back_to_draw_nothing()
    {
        var game = Start(); var (a, b) = (Put(game, "Enduring Innocence"), Put(game, "Enduring Vitality")); Put(game, "Enduring Courage"); Settle(game);
        var hand = Hand(game); Dies(game, b); Assert.Equal(hand, Hand(game)); // it comes back no creature
        Dies(game, a); Assert.Equal((Zone.Battlefield, false), (In(game, a), Now(game, a).IsCreature));
    }

    [Fact]
    public void Ghost_Vacuum_takes_a_glimmer_that_then_comes_back_for_good()
    {
        var game = Start(new Do("Enduring Vitality")); var it = Put(game, "Ghost Vacuum"); var elk = Put(game, "Enduring Vitality", P1, Zone.Graveyard);
        Use(game, it, "exile target"); game.Emit(new Untapped(it)); Use(game, it, "each creature");
        Assert.Equal((P0, "1/1", "Creature Enchantment/Elk Glimmer Spirit"), (It(game, elk).Controller, PT(game, elk), Types(game, elk)));
        Dies(game, elk); Assert.Equal((Zone.Battlefield, P1, "Enchantment/", ""), (In(game, elk), It(game, elk).Controller, Types(game, elk), Marks(game, elk)));
    }

    // Siblings of what was mended.

    [Theory]
    [InlineData("Broken Wings")]
    [InlineData("Airship Crash")]
    [InlineData("Shoot Down")]
    [InlineData("Atraxa's Fall")]
    [InlineData("Make Your Move", "Big")]
    public void Only_the_creature_must_fly_or_be_strong(string card, string creature = "Serra Angel")
    {
        var me = new Do("Rock"); var game = Start(me);
        Put(game, Thing("Rock", "{1}", "Artifact"), P1); Put(game, Thing("Charm", "{1}", "Enchantment"), P1); Put(game, Creature("Small"), P1); Put(game, Thing("Walker", "{3}", "Planeswalker"), P1);
        Put(game, "Serra Angel", P1); Put(game, Creature("Big", 5, 5), P1);
        Cast(game, card); var asked = me.Asked[0].Split(": ")[1].Split('|');
        Assert.True(asked.Contains("Rock") && asked.Contains("Charm") && asked.Contains(creature)); Assert.False(asked.Contains("Small") || asked.Contains("Walker"));
        Assert.Equal(card == "Make Your Move", asked.Contains("Big")); Assert.Equal(0, On(game, "Rock", P1));
    }

    [Theory]
    [InlineData("Keeper of the Lens", false)]
    [InlineData("Lens of Clarity", true)]
    public void A_lens_shows_faces_and_perhaps_the_top_card(string card, bool top)
    {
        var game = Start(); var id = Put(game, "Hill Giant", P1, Zone.Library); game.Manifest(id, P1); var first = Top(game, "Shock"); var below = game.State.Player(P0).Library[1];
        var theirs = Top(game, "Shock", P1); Settle(game); Enter(game, card);
        Assert.Equal((true, top, false, false), (It(game, id).IsKnownTo(P0), It(game, first).IsKnownTo(P0), It(game, below).IsKnownTo(P0), It(game, theirs).IsKnownTo(P0)));
        Assert.False(It(game, first).IsKnownTo(P1));
        game.Draw(P0, 1); Settle(game); Assert.Equal((top, false), (It(game, below).IsKnownTo(P0), It(game, below).IsKnownTo(P1)));
    }

    [Fact]
    public void Lumbering_Laundry_shows_faces_for_the_turn()
    {
        var me = new Do(); var game = Start(me); var it = Put(game, "Lumbering Laundry"); var id = Put(game, "Hill Giant", P1, Zone.Library); game.Manifest(id, P1); Settle(game);
        Assert.False(It(game, id).IsKnownTo(P0)); Use(game, it); Assert.True(It(game, id).IsKnownTo(P0)); Assert.Empty(me.Asked);
        var later = Put(game, "Shock", P1, Zone.Library); game.Manifest(later, P1); Settle(game); Assert.True(It(game, later).IsKnownTo(P0));
        Next(game, P1); var after = Put(game, "Shock", P1, Zone.Library); game.Manifest(after, P1); Settle(game); Assert.False(It(game, after).IsKnownTo(P0));
    }

    [Fact]
    public void Glowcap_Lantern_shows_the_top_to_whose_creature_wears_it()
    {
        var game = Start(); var mine = Top(game, "Shock"); var theirs = Top(game, "Shock", P1); var foe = Put(game, Bear, P1); var it = Enter(game, "Glowcap Lantern");
        Assert.False(It(game, mine).IsKnownTo(P0)); game.Emit(new Attached(it, foe)); Settle(game);
        Assert.Equal((false, true, false), (It(game, mine).IsKnownTo(P0), It(game, theirs).IsKnownTo(P1), It(game, theirs).IsKnownTo(P0)));
    }

    [Fact]
    public void A_case_shows_the_top_only_once_solved()
    {
        var game = Start(new Do("none")); var top = Top(game, "Shock"); var it = Enter(game, "Case of the Locked Hothouse"); Assert.False(It(game, top).IsKnownTo(P0));
        game.Emit(new ChoiceRecorded(it, "Solved", "true")); Settle(game); Assert.True(It(game, top).IsKnownTo(P0));
    }

    [Fact]
    public void Gwenom_and_Xanathar_show_a_top_card_for_the_turn_unasked()
    {
        var me = new Do(); var game = Start(me); var top = Top(game, "Shock"); var theirs = Top(game, "Shock", P1); var it = Enter(game, "Gwenom, Remorseless");
        Assert.False(It(game, top).IsKnownTo(P0)); Attack(game, it); Assert.True(It(game, top).IsKnownTo(P0)); Assert.DoesNotContain(me.Asked, x => x.Contains("ook"));
        Enter(game, "Xanathar, Guild Kingpin"); Assert.False(It(game, theirs).IsKnownTo(P0)); Begin(game, Step.Upkeep); Assert.True(It(game, theirs).IsKnownTo(P0));
    }

    /// <summary>The ways offered to play a card from where it is: "front", "back", "land", "back land".</summary>
    static string Ways(Game game, ObjectId id)
    {
        Mana(game); game.Emit(new PriorityGiven(P0));
        return string.Join("|", game.LegalActions(P0).Select(x => x switch
        {
            CastSpell cast when cast.Card == id => cast.Alternative switch { -1 => "front", Game.BackFaceCast => "back", Game.FusedCast => "both", _ => "other" },
            PlayLand land when land.Card == id => land.Back ? "back land" : "land",
            _ => null,
        }).Where(x => x is not null).Order());
    }

    [Theory]
    [InlineData("Future Sight", "Bonecrusher Giant // Stomp", "back|front")]
    [InlineData("Realmwalker", "Bonecrusher Giant // Stomp", "front")]
    [InlineData("Melek, Izzet Paragon", "Bonecrusher Giant // Stomp", "back")]
    [InlineData("Courser of Kruphix", "Bonecrusher Giant // Stomp", "")]
    [InlineData("Future Sight", "Kazandu Mammoth // Kazandu Valley", "back land|front")]
    [InlineData("Courser of Kruphix", "Kazandu Mammoth // Kazandu Valley", "back land")]
    [InlineData("Vizier of the Menagerie", "Kazandu Mammoth // Kazandu Valley", "front")]
    [InlineData("Future Sight", "Fire // Ice", "back|front")]
    [InlineData("Future Sight", "Smoky Lounge // Misty Salon", "back|front")]
    [InlineData("Bolas's Citadel", "Smoky Lounge // Misty Salon", "back|front")]
    [InlineData("Realmwalker", "Smoky Lounge // Misty Salon", "")]
    public void The_other_face_may_be_played_from_the_top_where_it_fits(string by, string card, string ways)
    {
        var game = Start(new Do("P1", says: "Giant|Elephant"));
        game.Emit(new ChoiceRecorded(Put(game, by), "CreatureType", card.StartsWith("Kaz") ? "Elephant" : "Giant"));
        Bolt(game); var id = Top(game, card); Settle(game); Assert.Equal(ways, Ways(game, id));
    }

    static void Bolt(Game game) => Put(game, Creature("Victim", 1, 1), P1);

    [Fact]
    public void Citadel_takes_life_for_the_half_cast()
    {
        var game = Start(new Do("none")); Put(game, "Bolas's Citadel"); var id = Top(game, "Smoky Lounge // Misty Salon"); Settle(game);
        Mana(game); CastIt(game, id, way: x => x.Alternative == Game.BackFaceCast);
        Assert.Equal(("Misty Salon", 16), (string.Join("+", Filters.NamesOf(It(game, id))), Life(game)));
    }

    [Theory]
    [InlineData("Bonecrusher Giant // Stomp", "back|front")]
    [InlineData("Kazandu Mammoth // Kazandu Valley", "back land|front")]
    [InlineData("Forest", "land")]
    public void What_a_stage_lit_up_is_played_as_either_face(string card, string ways)
    {
        var game = Start(new Do("P1")); Bolt(game); Top(game, "Shock"); var id = Top(game, card); Cast(game, "Light Up the Stage"); Assert.Equal((Zone.Exile, ways), (In(game, id), Ways(game, id)));
        if (ways != "back|front") return;
        CastIt(game, id, way: x => x.Alternative == Game.BackFaceCast); Assert.Equal((Zone.Exile, 18), (In(game, id), Life(game, P1)));
        Assert.Equal("front", Ways(game, id)); CastIt(game, id); Assert.Equal((Zone.Battlefield, "4/3"), (In(game, id), PT(game, id)));
    }

    [Fact]
    public void Ragavan_casts_the_giants_adventure_but_plays_no_valley()
    {
        var game = Start(new Do("P1")); var it = Put(game, "Ragavan, Nimble Pilferer"); var giant = Top(game, "Bonecrusher Giant // Stomp", P1);
        Hit(game, it, P1, 2); Assert.Equal((Zone.Exile, "back|front"), (In(game, giant), Ways(game, giant)));
        var mammoth = Top(game, "Kazandu Mammoth // Kazandu Valley", P1); Hit(game, it, P1, 2); Assert.Equal((Zone.Exile, "front"), (In(game, mammoth), Ways(game, mammoth)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Enduring_Courage_returned_by_another_stays_a_creature(bool early, bool creature)
    {
        var game = Start(); var it = Put(game, "Enduring Courage"); Settle(game); game.MoveToZone(it, Zone.Graveyard); game.CheckStateAndTriggers();
        if (!early) { game.MoveToZone(it, Zone.Battlefield, P0); }
        Settle(game); Assert.Equal((Zone.Battlefield, creature), (In(game, it), Now(game, it).IsCreature));
    }

    [Fact]
    public void Muldrotha_casts_one_half_of_a_room_as_the_turns_enchantment()
    {
        var game = Start(new Do("none")); Put(game, "Muldrotha, the Gravetide"); var (a, b) = (Put(game, "Smoky Lounge // Misty Salon", zone: Zone.Graveyard), Put(game, "Dollmaker's Shop // Porcelain Gallery", zone: Zone.Graveyard));
        var giant = Put(game, "Bonecrusher Giant // Stomp", zone: Zone.Graveyard); Assert.Equal(("back|front", "back|front", "front"), (Ways(game, a), Ways(game, b), Ways(game, giant)));
        CastIt(game, a, way: x => x.Alternative == Game.BackFaceCast); Assert.Equal((Zone.Battlefield, "Misty Salon"), (In(game, a), string.Join("+", Filters.NamesOf(It(game, a)))));
        Assert.Equal(("", "front"), (Ways(game, b), Ways(game, giant)));
    }

    [Fact]
    public void Hostage_Taker_and_Dire_Fleet_Daredevil_cast_what_they_took()
    {
        var game = Start(new Do("Bonecrusher Giant // Stomp|P1")); var giant = Put(game, "Bonecrusher Giant // Stomp", P1); Enter(game, "Hostage Taker");
        Assert.Equal((Zone.Exile, "back|front"), (In(game, giant), Ways(game, giant)));
        var ice = Put(game, "Fire // Ice", P1, Zone.Graveyard); Agent(game, P0).Wants = "Fire // Ice"; Enter(game, "Dire Fleet Daredevil"); Assert.Equal((Zone.Exile, "back|front"), (In(game, ice), Ways(game, ice)));
        CastIt(game, ice, way: x => x.Alternative == Game.BackFaceCast); Assert.Equal(Zone.Exile, In(game, ice));
    }
}
