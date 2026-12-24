using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Cards of the ten Duskmourn draft decks (decks/dsk) together, as they meet in play: rooms, eerie, face-down creatures, impending, glimmers, survival, delirium, combat, targets gone, layers. What must happen is taken from the cards, their rulings and the rules.</summary>
public sealed class DuskmournTogetherTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the options with <paramref name="says"/> in turn ("A|B"); else takes the most,
    /// theirs first. What is chosen without a target goes by <paramref name="picks"/>. <paramref name="home"/>: declares no attackers; <paramref name="at"/>: what its attackers attack; <paramref name="blocks"/>: its blocks ("Blocker&gt;Attacker|…").
    /// <see cref="Asked"/> keeps what was asked, with the candidates.
    /// </summary>
    sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, string picks = null, bool home = false, string at = null, string blocks = null, int declines = 0, int[] divides = null) : IDecisionMaker
    {
        public readonly List<DivideDamage> Divisions = [];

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
                    Asked.Add(n.Prompt);
                    return new DecisionResponse(Number: Math.Clamp(number ?? n.Suggested ?? n.Max, n.Min, n.Max));
                case DivideDamage divide:
                    // These amounts, whatever they are; or the number for each creature but the last, as far as the damage goes, and the
                    // rest to the last; else no answer.
                    Asked.Add(divide.Prompt);
                    Divisions.Add(divide);
                    var left = divide.Total;
                    return new DecisionResponse(Amounts: divides is not null ? [.. divides] : number is not { } each ? null
                        : [.. divide.Among.Select((_, i) => { var given = i == divide.Among.Count - 1 ? left : Math.Min(each, left); left -= given; return given; })]);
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
    
    /// <summary>Casts a card as its other half.</summary>
    static ObjectId CastBack(Game game, string name, PlayerId? by = null, bool settle = true)
    {
        var id = Put(game, name, by ?? P0, Zone.Hand);
        Mana(game, 4, by);
        CastIt(game, id, by, x => x.Alternative == Game.BackFaceCast, settle);
        return id;
    }

    static string Types(Game game, ObjectId id) => string.Join(" ", Now(game, id).Types.Order()) + "/" + string.Join(" ", Now(game, id).Subtypes.Order());

    static Do Agent(Game game, PlayerId of) => (Do)((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[of.Value];

    static void Gain(Game game, PlayerId who, int life)
    {
        Interpreter.Execute(new MTGRulesIR.Model.GainLife(new MTGRulesIR.Model.PlayerSelector(MTGRulesIR.Model.PlayerKind.You), new MTGRulesIR.Model.Fixed(life)), new EffectContext(game, who, null, new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Settle(game);
    }

    /// <summary>One thing resolves, and what it set off waits on the stack.</summary>
    static void Step1(Game game)
    {
        typeof(Game).GetMethod("ResolveTop", Hidden).Invoke(game, null);
        game.CheckStateAndTriggers();
    }

    /// <summary>Combat damage as the game deals it, first strike and then the rest.</summary>
    static void Fight(Game game)
    {
        game.Emit(new StepBegan(Step.CombatDamage, game.State.ActivePlayer));
        typeof(Game).GetMethod("CombatDamage", Hidden).Invoke(game, [false, false]);
        Settle(game);
    }

    /// <summary>A step begins and what it sets off waits on the stack.</summary>
    static void Starts(Game game, Step step)
    {
        game.Emit(new StepBegan(step, game.State.ActivePlayer));
        game.CheckStateAndTriggers();
    }

    static ObjectId ManifestedBy(Game game, string name, PlayerId player)
    {
        var id = Put(game, name, player, Zone.Library);
        game.Manifest(id, player);
        game.Emit(new SummoningSicknessCleared(player));
        Settle(game);
        return id;
    }

    /// <summary>A Room with both its doors open.</summary>
    static ObjectId Opened(Game game, string room)
    {
        var id = Put(game, room);
        Unlock(game, id, false);
        Unlock(game, id, true);
        return id;
    }

    /// <summary>A Room with only its second door open.</summary>
    static ObjectId BackOpen(Game game, string room)
    {
        var id = Put(game, room);
        Unlock(game, id, true);
        return id;
    }

    /// <summary>Which doors are offered with the mana there is ("front", "back").</summary>
    static string DoorsFor(Game game, ObjectId room)
    {
        game.Emit(new PriorityGiven(P0));
        return string.Join("|", game.LegalActions(P0).OfType<UnlockDoor>().Where(x => x.Room == room).Select(x => x.Back ? "back" : "front"));
    }

    static void Only(Game game, int count, Color? color = null, PlayerId? of = null)
    {
        game.Emit(new PoolEmptied(of ?? P0));
        if (count > 0) game.Emit(new ManaAdded(of ?? P0, color, count));
    }

    /// <summary>These cards on top of the library, the first on top.</summary>
    static List<ObjectId> Tops(Game game, PlayerId of, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, of)).Reverse()];

    static string Said(Game game) => string.Join("\n", Agent(game, P0).Asked.Concat(Agent(game, P1).Asked));

    static ObjectId Dead(Game game, string name, PlayerId? of = null) => Put(game, name, of, Zone.Graveyard);

    /// <summary>Compares what is and what must be, and says on a difference what was asked.</summary>
    static void Is(Game game, string must, string now) => Assert.True(must == now, $"must be {must}, is {now}\n{Said(game)}");

    const string Plain = "Fear of Surveillance";

    [Fact]
    public void Ghostly_Dancers_opens_the_second_door_and_sees_the_room_fully_open()
    {
        var game = Start(new Do(says: "unlock"));
        var room = Cast(game, "Derelict Attic // Widow's Walk");
        Enter(game, "Ghostly Dancers");
        Is(game, "1 False", $"{Tokens(game).Count} {Doors(game).Contains(room)}");
        Assert.Equal("3/1", PT(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void A_room_bounced_and_cast_again_has_only_the_door_it_was_cast_by()
    {
        var game = Start(new Do("Bottomless Pool // Locker Room", says: "return", few: true));
        var foe = Put(game, Bear, P1);
        var room = Cast(game, "Bottomless Pool // Locker Room");
        Is(game, "Battlefield", $"{In(game, foe)}");
        Cast(game, "Get Out");
        Assert.Equal(Zone.Hand, In(game, room));
        Agent(game, P0).Wants = "Test Bear";
        Mana(game); CastIt(game, room, way: x => x.Alternative == Game.BackFaceCast);
        Mana(game);
        Is(game, "front Battlefield", $"{DoorsFor(game, room)} {In(game, foe)}");
        Attack(game, Put(game, Creature("Runner"), P0)); var held = Hand(game); Fight(game);
        Assert.Equal(held + 1, Hand(game));
    }

    [Fact]
    public void A_room_back_from_exile_is_shut_and_opens_door_by_door()
    {
        var game = Start(new Do("Foe"), new Do("Meat Locker // Drowned Diner"));
        var foe = Put(game, Creature("Foe"), P1);
        var room = Cast(game, "Meat Locker // Drowned Diner");
        Assert.Equal(2, Counters(game, foe, "stun"));
        Put(game, "Gremlin Tamer"); Settle(game);
        var screen = Enter(game, "Trapped in the Screen", P1);
        Assert.Equal(Zone.Exile, In(game, room));
        Dies(game, screen);
        Mana(game);
        Is(game, "Battlefield 1 2 front|back 0", $"{In(game, room)} {Tokens(game).Count} {Counters(game, foe, "stun")} {DoorsFor(game, room)} {Now(game, room).Abilities.Count}");
        Unlock(game, room, false);
        Is(game, "4 1", $"{Counters(game, foe, "stun")} {Tokens(game).Count}");
        var held = Hand(game); Unlock(game, room, true);
        Is(game, "2 2", $"{Hand(game) - held} {Tokens(game).Count}");
    }

    [Fact]
    public void A_reflection_of_an_eerie_creature_is_eerie_itself()
    {
        var game = Start(new Do("Erratic Apparition"));
        var it = Put(game, "Erratic Apparition"); Settle(game);
        Cast(game, "Mirror Room // Fractured Realm");
        var copy = Assert.Single(Tokens(game)).Id;
        Is(game, "2/4 Creature/Reflection Spirit", PT(game, it) + " " + Types(game, copy));
        var before = Now(game, copy).Power;
        Enter(game, Plain);
        Is(game, $"3/5 {before + 1}", $"{PT(game, it)} {Now(game, copy).Power}");
    }

    [Fact]
    public void A_reflection_of_a_face_down_creature_is_a_plain_two_two()
    {
        var game = Start(new Do("Bashful Beastie"));
        ManifestedBy(game, "Bashful Beastie", P0);
        Cast(game, "Mirror Room // Fractured Realm");
        var copy = Assert.Single(Tokens(game));
        Is(game, "2/2 Creature/Reflection False 0 0", $"{PT(game, copy.Id)} {Types(game, copy.Id)} {FaceUps(game).Contains(copy.Id)} {Now(game, copy.Id).Colors.Count} {copy.Card.ManaCost?.ManaValue ?? 0}");
        var held = FaceDown(game).Count; Dies(game, copy.Id);
        Assert.Equal(1, FaceDown(game).Count(x => !x.IsToken));
    }

    [Fact]
    public void Fractured_Realm_doubles_eerie()
    {
        var game = Start(new Do(few: true));
        Opened(game, "Mirror Room // Fractured Realm");
        var it = Enter(game, "Erratic Apparition");
        Enter(game, Plain);
        Is(game, "3/5", PT(game, it));
        Enter(game, Plain, P1);
        Is(game, "3/5", PT(game, it));
    }

    [Fact]
    public void Fractured_Realm_doubles_a_door_and_each_has_its_target()
    {
        var game = Start(new Do("Big"));
        Opened(game, "Mirror Room // Fractured Realm");
        var big = Put(game, Creature("Big", 9, 9), P1); Put(game, Creature("Other", 9, 9), P1);
        Cast(game, "Glassworks // Shattered Yard");
        Is(game, "8 2", $"{Hurt(game, big)} {Agent(game, P0).Asked.Count(x => x.Contains("Big") && x.Contains("Other"))}");
    }

    [Fact]
    public void Fractured_Realm_opening_doubles_the_full_unlock_it_makes()
    {
        var game = Start(new Do(few: true));
        var room = Put(game, "Mirror Room // Fractured Realm"); Unlock(game, room, false);
        var it = Enter(game, "Erratic Apparition");
        Unlock(game, room, true);
        Is(game, "3/5", PT(game, it));
    }

    [Fact]
    public void Intruding_Soulrager_eats_a_room_with_one_door_open()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Intruding Soulrager"); Put(game, Creature("Foe", 9, 9), P1);
        var room = Cast(game, "Glassworks // Shattered Yard");
        var held = Hand(game); Use(game, it);
        Is(game, "Graveyard 18 1", $"{In(game, room)} {Life(game, P1)} {Hand(game) - held}");
    }

    [Fact]
    public void Inquisitive_Glimmer_makes_doors_cheaper_but_not_their_colored_part()
    {
        var game = Start();
        var hand = Put(game, "Meat Locker // Drowned Diner", zone: Zone.Hand);
        Assert.False(CanPay(game, hand, 2, Color.Blue));
        Enter(game, "Inquisitive Glimmer");
        Assert.True(CanPay(game, hand, 2, Color.Blue)); Assert.False(CanPay(game, hand, 1, Color.Blue));
        Mana(game); CastIt(game, hand, way: x => x.Alternative == -1);
        Only(game, 3, Color.Blue); Assert.Equal("", DoorsFor(game, hand));
        Only(game, 4, Color.Blue); Assert.Equal("back", DoorsFor(game, hand));
        var tunnel = Put(game, "Underwater Tunnel // Slimy Aquarium", zone: Zone.Hand);
        Assert.False(CanPay(game, tunnel, 0, Color.Blue)); Assert.True(CanPay(game, tunnel, 1, Color.Blue));
    }

    [Fact]
    public void Creeping_Peepers_mana_opens_doors_and_turns_up_but_casts_no_creature()
    {
        var game = Start();
        Put(game, "Creeping Peeper");
        var room = Put(game, "Underwater Tunnel // Slimy Aquarium");
        var hidden = ManifestedBy(game, "Fear of Lost Teeth", P0);
        var blue = Put(game, Creature("Blue", cost: "{U}"), P0, Zone.Library); game.Manifest(blue, P0);
        var plain = Put(game, Creature("Drop", cost: "{U}"), P0, Zone.Hand); var aura = Put(game, "Unable to Scream", zone: Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var all = game.LegalActions(P0);
        Is(game, "front True False False True", $"{DoorsFor(game, room)} {all.OfType<TurnFaceUp>().Any(x => x.Permanent == blue)} {all.OfType<TurnFaceUp>().Any(x => x.Permanent == hidden)} {all.OfType<CastSpell>().Any(x => x.Card == plain)} {all.OfType<CastSpell>().Any(x => x.Card == aura)}");
        game.Take(all.OfType<TurnFaceUp>().First(x => x.Permanent == blue), P0); Settle(game);
        Assert.False(It(game, blue).FaceDown);
        Assert.Equal("", DoorsFor(game, room));
    }

    [Fact]
    public void Glassworks_deals_its_damage_though_the_room_is_gone()
    {
        var game = Start(new Do("Foe"), new Do("Glassworks // Shattered Yard"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        var room = Cast(game, "Glassworks // Shattered Yard", settle: false); Step1(game);
        Cast(game, "Withering Torment", P1); Settle(game);
        Is(game, "Graveyard 4 18", $"{In(game, room)} {Hurt(game, foe)} {Life(game, P1)}");
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 4)]
    public void Roaring_Furnace_counts_the_hand_as_it_resolves(bool drawn, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        for (var i = 0; i < 3; i++) Put(game, "Forest", zone: Zone.Hand);
        Cast(game, "Roaring Furnace // Steaming Sauna", settle: false); Step1(game);
        if (drawn) Put(game, "Forest", zone: Zone.Hand);
        Settle(game);
        Is(game, $"{damage}", $"{Hurt(game, foe)}");
    }

    [Fact]
    public void Cadaver_Lab_beside_Defiled_Crypt_sets_eerie_off_twice_and_the_crypt_once_a_turn()
    {
        var game = Start();
        var room = Cast(game, "Defiled Crypt // Cadaver Lab");
        var it = Enter(game, "Dashing Bloodsucker"); var dead = Put(game, Bear, P0, Zone.Graveyard); var other = Dead(game, "Forest");
        Settle(game);
        Unlock(game, room, true);
        Is(game, "Hand 1 6/5 True", $"{In(game, dead)} {Tokens(game).Count} {PT(game, it)} {Has(game, it, "Lifelink")}");
        Is(game, "Creature Enchantment/Horror 2/2", Types(game, Tokens(game)[0].Id) + " " + PT(game, Tokens(game)[0].Id));
        game.MoveToZone(other, Zone.Exile); Settle(game);
        Assert.Single(Tokens(game));
        Next(game, P1); Is(game, "2/5 False", $"{PT(game, it)} {Has(game, it, "Lifelink")}");
        var third = Dead(game, "Forest"); game.MoveToZone(third, Zone.Exile); Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Defiled_Crypt_sees_an_opponents_survivor_exile_from_its_graveyard()
    {
        var game = Start(null, new Do("Test Bear"));
        Cast(game, "Defiled Crypt // Cadaver Lab"); var dead = Put(game, Bear, P0, Zone.Graveyard);
        var foe = Put(game, "Veteran Survivor", P1);
        Next(game, P1); game.Emit(new Tapped(foe)); Begin(game, Step.Main2, P1);
        Is(game, "Exile 1 0", $"{In(game, dead)} {Tokens(game).Count} {Tokens(game, P1).Count}");
    }

    [Fact]
    public void Painters_Studio_lets_either_half_of_a_room_be_cast_until_the_next_turn_ends()
    {
        var game = Start();
        var room = Tops(game, P0, Named("Surgical Suite // Hospital Room"), Named("Forest"))[0];
        Cast(game, "Painter's Studio // Defaced Gallery");
        Assert.Equal(Zone.Exile, In(game, room));
        Mana(game); game.Emit(new PriorityGiven(P0));
        var ways = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == room).ToList();
        Is(game, "2", $"{ways.Count}");
        Next(game, P1); Next(game, P0); Assert.True(CanCast(game, room));
        CastIt(game, room, way: x => x != ways[0]);
        Mana(game); Is(game, "Battlefield front", $"{In(game, room)} {DoorsFor(game, room)}");
    }

    [Fact]
    public void Painters_Studio_permission_ends_with_my_next_turn()
    {
        var game = Start();
        var room = Tops(game, P0, Named("Surgical Suite // Hospital Room"), Named("Forest"))[0];
        Cast(game, "Painter's Studio // Defaced Gallery");
        Next(game, P1); Next(game, P0); Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, room));
    }

    [Fact]
    public void Painters_Studio_lets_an_Overlord_be_cast_for_impending()
    {
        var game = Start();
        var lord = Tops(game, P0, Named("Overlord of the Mistmoors"), Named("Forest"))[0];
        Cast(game, "Painter's Studio // Defaced Gallery");
        Only(game, 4, Color.White); game.Emit(new PriorityGiven(P0));
        var way = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == lord).ToList();
        Is(game, "1", $"{way.Count}");
        game.Take(way[0], P0); Settle(game);
        Is(game, "4 False 2", $"{Counters(game, lord, "time")} {Now(game, lord).IsCreature} {Tokens(game).Count}");
    }

    [Fact]
    public void Locker_Room_draws_once_for_damage_dealt_together()
    {
        var game = Start();
        BackOpen(game, "Bottomless Pool // Locker Room");
        ObjectId a = Put(game, Bear, P0), b = Put(game, Bear, P0);
        Attack(game, a, b); var held = Hand(game); Fight(game);
        Is(game, "1 16", $"{Hand(game) - held} {Life(game, P1)}");
    }

    [Fact]
    public void Tunnel_of_Hate_strikes_twice()
    {
        var game = Start();
        BackOpen(game, "Ticket Booth // Tunnel of Hate");
        var it = Put(game, Creature("Three", 3, 3), P0);
        Attack(game, it); Fight(game);
        Is(game, "14", $"{Life(game, P1)}");
    }

    [Fact]
    public void A_room_manifested_cant_turn_up_and_is_one_enchantment_card_when_dead()
    {
        var game = Start();
        var it = Enter(game, "Wildfire Wickerfolk"); var room = ManifestedBy(game, "Glassworks // Shattered Yard", P0);
        Put(game, Bear, P0, Zone.Graveyard); Dead(game, "Forest");
        Assert.DoesNotContain(room, FaceUps(game));
        Dies(game, room);
        Is(game, "3/2", PT(game, it));
        Put(game, Spell("Trick", "{1}"), P0, Zone.Graveyard);
        Is(game, "4/3", PT(game, it));
    }

    [Fact]
    public void Get_Out_counters_a_room_and_no_door_opens()
    {
        var game = Start(new Do("Foe"), new Do("Glassworks // Shattered Yard", says: "counter"));
        var foe = Put(game, Creature("Foe", 9, 9), P1); var tamer = Enter(game, "Gremlin Tamer");
        var room = Cast(game, "Glassworks // Shattered Yard", settle: false);
        Cast(game, "Get Out", P1); Settle(game);
        Is(game, "Graveyard 0 0", $"{In(game, room)} {Hurt(game, foe)} {Tokens(game).Count}");
    }

    [Fact]
    public void Bottomless_Pool_returns_the_card_under_a_face_down_creature_and_ends_a_token()
    {
        var game = Start(new Do("Bashful Beastie"));
        var it = ManifestedBy(game, "Bashful Beastie", P1);
        Cast(game, "Bottomless Pool // Locker Room");
        Is(game, "Hand False 1", $"{In(game, it)} {It(game, it).FaceDown} {Hand(game, P1)}");
        Assert.Empty(FaceDown(game, P1));
        game = Start(new Do("Glimmer")); Enter(game, "Tunnel Surveyor", P1);
        Cast(game, "Bottomless Pool // Locker Room");
        Is(game, "0 0", $"{Tokens(game, P1).Count} {Hand(game, P1)}");
    }

    [Fact]
    public void Fear_of_Isolation_returns_a_room_to_be_opened_again()
    {
        var game = Start(new Do("Foe", picks: "Meat Locker // Drowned Diner"));
        var foe = Put(game, Creature("Foe"), P1); Put(game, "Forest");
        var room = Cast(game, "Meat Locker // Drowned Diner");
        var it = Cast(game, "Fear of Isolation");
        Is(game, "Hand Battlefield", $"{In(game, room)} {In(game, it)}");
        Mana(game); CastIt(game, room, way: x => x.Alternative == -1);
        Is(game, "4", $"{Counters(game, foe, "stun")}");
    }

    [Fact]
    public void Glimmerlights_token_is_an_enchantment_that_enters_and_the_equipment_isnt()
    {
        var game = Start();
        Enter(game, "Gremlin Tamer"); Cast(game, "Glimmerlight");
        Is(game, "1 1", $"{On(game, "Gremlin")} {On(game, "Glimmer")}");
    }

    [Fact]
    public void An_impending_Overlord_is_an_enchantment_that_enters()
    {
        var game = Start();
        Enter(game, "Gremlin Tamer"); var lord = CastAs(game, "Overlord of the Floodpits");
        Is(game, "1 1 4", $"{On(game, "Gremlin")} {Hand(game)} {Counters(game, lord, "time")}");
    }

    [Fact]
    public void Stalked_Researcher_attacks_in_the_turn_an_enchantment_came()
    {
        var me = new Do(home: true); var game = Start(me);
        Enter(game, "Stalked Researcher");
        Assert.Equal("", Offered(game, me));
        Begin(game, Step.Main1); Enter(game, Plain);
        Assert.Contains("Stalked Researcher>P1", Offered(game, me));
        Next(game, P1); Next(game, P0);
        Assert.DoesNotContain("Stalked Researcher>P1", Offered(game, me));
    }

    [Fact]
    public void Dashing_Bloodsucker_adds_up_and_ends_with_the_turn()
    {
        var game = Start();
        var it = Enter(game, "Dashing Bloodsucker"); Enter(game, Plain); Enter(game, Plain); Enter(game, Plain, P1);
        Attack(game, it); Fight(game);
        Is(game, "6/5 14 26", $"{PT(game, it)} {Life(game, P1)} {Life(game)}");
        Next(game, P1); Is(game, "2/5 False", $"{PT(game, it)} {Has(game, it, "Lifelink")}");
    }

    [Fact]
    public void Fear_of_Infinity_paid_for_Final_Vengeance_comes_back_with_my_next_enchantment()
    {
        var game = Start(new Do("Foe", picks: "Fear of Infinity"));
        var foe = Put(game, Creature("Foe"), P1); var it = Enter(game, "Fear of Infinity");
        Cast(game, "Final Vengeance");
        Is(game, "Graveyard Exile", $"{In(game, it)} {In(game, foe)}");
        Enter(game, Plain, P1); Assert.Equal(Zone.Graveyard, In(game, it));
        Agent(game, P0).Refuse = true; Enter(game, Plain); Is(game, "Graveyard", $"{In(game, it)}");
        Agent(game, P0).Refuse = false; Enter(game, Plain); Is(game, "Hand", $"{In(game, it)}");
    }

    [Fact]
    public void Shardmages_Rescue_saves_the_Tamer_and_feeds_it()
    {
        var game = Start(new Do("Gremlin Tamer"), new Do("Gremlin Tamer"));
        var it = Enter(game, "Gremlin Tamer");
        var murder = Cast(game, "Murder", P1, settle: false); Cast(game, "Shardmage's Rescue"); Settle(game);
        Is(game, "Battlefield Graveyard 1 3/3 True", $"{In(game, it)} {In(game, murder)} {On(game, "Gremlin")} {PT(game, it)} {Has(game, it, "Hexproof")}");
        Next(game, P1); Is(game, "3/3 False", $"{PT(game, it)} {Has(game, it, "Hexproof")}");
    }

    [Fact]
    public void Toby_lets_tokens_fly_once_there_are_four()
    {
        var game = Start();
        Enter(game, "Gremlin Tamer"); Enter(game, "Toby, Beastie Befriender"); Enter(game, Plain); Enter(game, Plain);
        Is(game, "3 False", $"{Tokens(game).Count} {Tokens(game).Any(x => Has(game, x.Id, "Flying"))}");
        Enter(game, Plain);
        Is(game, "4 True", $"{Tokens(game).Count} {Tokens(game).All(x => Has(game, x.Id, "Flying"))}");
        Dies(game, Tokens(game)[0].Id); Assert.False(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Fact]
    public void A_face_down_creature_dies_without_its_own_trigger()
    {
        var game = Start(null, new Do("Bashful Beastie"));
        var it = ManifestedBy(game, "Bashful Beastie", P0); Cast(game, "Murder", P1);
        Is(game, "Graveyard 0", $"{In(game, it)} {FaceDown(game).Count}");
        it = ManifestedBy(game, "Bashful Beastie", P0); Up(game, it); Cast(game, "Murder", P1);
        Is(game, "Graveyard 1", $"{In(game, it)} {FaceDown(game).Count}");
    }

    [Fact]
    public void A_manifested_Overlord_turns_up_a_creature_for_its_mana_cost_only()
    {
        var game = Start();
        var it = ManifestedBy(game, "Overlord of the Mistmoors", P0);
        Only(game, 6, Color.White); game.Emit(new PriorityGiven(P0));
        Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        Up(game, it);
        Is(game, "6/6 0 ", $"{PT(game, it)} {Tokens(game).Count} {Marks(game, it)}");
        Begin(game, Step.End); Is(game, "True", $"{Now(game, it).IsCreature}");
    }

    [Fact]
    public void A_blocker_turned_up_fights_as_what_it_is()
    {
        var game = Start(); Next(game, P1);
        var foe = Put(game, Creature("Foe", 5, 5), P1); var it = ManifestedBy(game, "Slavering Branchsnapper", P0);
        Attack(game, foe); Block(game, (it, foe)); Up(game, it); Fight(game);
        Is(game, "Graveyard Battlefield 5 20", $"{In(game, foe)} {In(game, it)} {Hurt(game, it)} {Life(game)}");
    }

    [Fact]
    public void Turned_up_smaller_than_its_damage_it_dies_with_its_trigger()
    {
        var game = Start(new Do("P1"));
        var it = ManifestedBy(game, "Fear of Lost Teeth", P0); Hit(game, Put(game, Bear, P1), it, 1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Up(game, it);
        Is(game, "Graveyard 19 21", $"{In(game, it)} {Life(game, P1)} {Life(game)}");
    }

    [Fact]
    public void A_manifested_sorcery_stays_down_and_is_a_sorcery_when_dead()
    {
        var game = Start();
        var folk = Enter(game, "Wildfire Wickerfolk"); var it = ManifestedBy(game, "Manifest Dread", P0);
        Put(game, Bear, P0, Zone.Graveyard); Dead(game, "Forest"); Dead(game, "Glimmerlight");
        Assert.DoesNotContain(it, FaceUps(game)); Is(game, "3/2", PT(game, folk));
        Dies(game, it); Is(game, "4/3", PT(game, folk));
    }

    [Fact]
    public void Unable_to_Scream_keeps_a_creature_face_down()
    {
        var game = Start(new Do("Bashful Beastie"));
        var it = ManifestedBy(game, "Bashful Beastie", P0); var aura = Cast(game, "Unable to Scream");
        Is(game, "0/2 Artifact Creature/Toy False", $"{PT(game, it)} {Types(game, it)} {FaceUps(game).Contains(it)}");
        Dies(game, aura); Is(game, "2/2 True", $"{PT(game, it)} {FaceUps(game).Contains(it)}");
    }

    [Fact]
    public void Growing_Dread_and_the_Inspector_count_a_turning_up()
    {
        var game = Start();
        var spy = Enter(game, "Cryptid Inspector"); Put(game, "Growing Dread", zone: Zone.Battlefield); Settle(game);
        Is(game, "3/4", PT(game, spy));
        var it = ManifestedBy(game, "Bashful Beastie", P0); Is(game, "4/5", PT(game, spy));
        Up(game, it); Is(game, "5/6 6/5", $"{PT(game, spy)} {PT(game, it)}");
        var own = ManifestedBy(game, "Cryptid Inspector", P0); Is(game, "6/7", PT(game, spy));
        Up(game, own); Is(game, "7/8 4/5", $"{PT(game, spy)} {PT(game, own)}");
    }

    [Theory]
    [InlineData("nothing", 0)]
    [InlineData("mine", 1)]
    [InlineData("theirs", 0)]
    [InlineData("before", 0)]
    [InlineData("up", 1)]
    public void Oblivious_Bookworm_keeps_the_card_with_something_hidden(string what, int more)
    {
        var game = Start();
        Enter(game, "Oblivious Bookworm"); Put(game, "Forest", zone: Zone.Hand);
        var old = what is "before" or "up" ? ManifestedBy(game, "Bashful Beastie", P0) : default;
        Next(game, P1); Next(game, P0);
        if (what == "mine") Cast(game, "Manifest Dread");
        if (what == "theirs") ManifestedBy(game, "Bashful Beastie", P1);
        if (what == "up") Up(game, old);
        var held = Hand(game); Begin(game, Step.End);
        Is(game, $"{more}", $"{Hand(game) - held}");
    }

    [Fact]
    public void Threats_Around_Every_Corner_sees_its_own_manifest()
    {
        var game = Start();
        Cast(game, "Threats Around Every Corner");
        Is(game, "1 1 True", $"{FaceDown(game).Count} {On(game, "Forest") - FaceDown(game).Count(x => x.Card.Name == "Forest")} {game.State.Battlefield.Any(x => !x.FaceDown && x.Card.IsLand && x.Tapped)}");
    }

    [Fact]
    public void Cursed_Windbreaker_stays_on_the_creature_turned_up()
    {
        var game = Start(new Do("Bashful Beastie"));
        var it = Top(game, "Bashful Beastie"); var coat = Cast(game, "Cursed Windbreaker");
        Is(game, "True 2/2 True", $"{It(game, it).FaceDown} {PT(game, it)} {Has(game, it, "Flying")}");
        Up(game, it); Is(game, "5/4 True True", $"{PT(game, it)} {Has(game, it, "Flying")} {It(game, coat).AttachedTo == it}");
    }

    [Fact]
    public void A_stolen_face_down_creature_may_be_turned_up_by_the_thief()
    {
        var game = Start(new Do("Bashful Beastie"));
        var it = ManifestedBy(game, "Bashful Beastie", P1); Cast(game, "Vengeful Possession");
        Up(game, it); Is(game, "5/4 P0 True", $"{PT(game, it)} P{It(game, it).Controller.Value} {Has(game, it, "Haste")}");
        Next(game, P1); Is(game, "False P1", $"{It(game, it).FaceDown} P{It(game, it).Controller.Value}");
    }

    [Theory]
    [InlineData("Glimmerlight", "Battlefield 1")]
    [InlineData("Murder", "Exile 0")]
    [InlineData("Manifest Dread", "Exile 0")]
    [InlineData("Tunnel Surveyor", "Battlefield 1")]
    public void A_face_down_card_exiled_until_comes_back_as_itself(string card, string then)
    {
        var game = Start(new Do(card));
        var it = ManifestedBy(game, card, P1); var screen = Enter(game, "Trapped in the Screen");
        Is(game, "Exile False", $"{In(game, it)} {It(game, it).FaceDown}");
        Dies(game, screen); Is(game, then + " False", $"{In(game, it)} {On(game, "Glimmer", P1)} {It(game, it).FaceDown}");
    }

    [Fact]
    public void Unnerving_Grasp_takes_back_my_own_hidden_card_and_hides_another()
    {
        var game = Start(new Do("Bashful Beastie"));
        var it = ManifestedBy(game, "Bashful Beastie", P0); Cast(game, "Unnerving Grasp");
        Is(game, "Hand 1", $"{In(game, it)} {FaceDown(game).Count}");
    }

    [Fact]
    public void Vicious_Clown_cheers_the_Twins_and_what_they_hide()
    {
        var game = Start(); var it = Enter(game, "Vicious Clown"); Enter(game, "Unsettling Twins");
        Is(game, "6/3", PT(game, it));
    }

    [Fact]
    public void Dissection_Tools_go_from_the_one_cut_up_to_another()
    {
        var game = Start(new Do("Other", picks: "Bashful Beastie"));
        var other = Put(game, Creature("Other"), P0); var it = Top(game, "Bashful Beastie"); var tools = Cast(game, "Dissection Tools");
        Is(game, "4/4 True True", $"{PT(game, it)} {Has(game, it, "Deathtouch")} {Has(game, it, "Lifelink")}");
        Use(game, tools); Is(game, "Graveyard 4/4 0", $"{In(game, it)} {PT(game, other)} {FaceDown(game).Count}");
    }

    [Fact]
    public void Weight_Rooms_counters_stay_on_what_turns_up()
    {
        var game = Start(new Do("Bashful Beastie"));
        var it = Top(game, "Bashful Beastie"); CastBack(game, "Moldering Gym // Weight Room");
        Is(game, "5/5", PT(game, it)); Up(game, it); Is(game, "8/7", PT(game, it));
    }

    [Fact]
    public void Turned_up_while_attacking_it_has_missed_its_attack_trigger()
    {
        var game = Start();
        var it = ManifestedBy(game, "Overlord of the Mistmoors", P0); Attack(game, it); Up(game, it); Fight(game);
        Is(game, "0 14", $"{Tokens(game).Count} {Life(game, P1)}");
    }

    [Fact]
    public void Turn_Inside_Out_on_a_face_down_creature_hides_one_for_its_caster()
    {
        var game = Start(new Do("Bashful Beastie"));
        var it = ManifestedBy(game, "Bashful Beastie", P1); Cast(game, "Turn Inside Out"); Is(game, "5/2", PT(game, it));
        Dies(game, it); Is(game, "1 0", $"{FaceDown(game).Count} {FaceDown(game, P1).Count}");
    }

    [Fact]
    public void One_card_left_is_hidden_and_none_left_hides_nothing()
    {
        var game = Start();
        Bare(game, P0); Put(game, "Forest", zone: Zone.Library);
        var spy = Enter(game, "Cryptid Inspector"); Cast(game, "Manifest Dread");
        Is(game, "1 1 3/4", $"{FaceDown(game).Count} {game.State.Player(P0).Graveyard.Count} {PT(game, spy)}");
        Cast(game, "Threats Around Every Corner"); Is(game, "1 3/4", $"{FaceDown(game).Count} {PT(game, spy)}");
    }

    /// <summary>An Overlord cast for its impending cost in its player's turn.</summary>
    static ObjectId Pending(Game game, string name, PlayerId of)
    {
        if (game.State.ActivePlayer != of) Next(game, of);
        return CastAs(game, name, 4, of);
    }

    [Fact]
    public void An_impending_Overlord_is_no_creature_to_Murder_but_an_enchantment_to_Torment()
    {
        var game = Start(); var lord = Pending(game, "Overlord of the Hauntwoods", P0);
        Next(game, P1); var murder = Put(game, "Murder", P1, Zone.Hand); var torment = Put(game, "Withering Torment", P1, Zone.Hand);
        Is(game, "False True", $"{CanCast(game, murder, P1)} {CanCast(game, torment, P1)}");
        CastIt(game, torment, P1); Is(game, "Graveyard 18", $"{In(game, lord)} {Life(game, P1)}");
    }

    [Fact]
    public void An_impending_Overlord_bounced_and_cast_in_full_is_a_creature_at_once()
    {
        var game = Start(new Do("Overlord of the Hauntwoods")); var lord = Pending(game, "Overlord of the Hauntwoods", P0);
        Cast(game, "Unnerving Grasp"); Assert.Equal(Zone.Hand, In(game, lord));
        Mana(game); CastIt(game, lord, way: x => x.Alternative == -1);
        Is(game, "6/5 True  2", $"{PT(game, lord)} {Now(game, lord).IsCreature} {Marks(game, lord)} {On(game, "Everywhere")}");
        Begin(game, Step.End); Assert.True(Now(game, lord).IsCreature);
    }

    [Fact]
    public void An_impending_Overlord_back_from_exile_is_a_creature_and_enters_again()
    {
        var game = Start(new Do("P1"), new Do("Overlord of the Hauntwoods")); var lord = Pending(game, "Overlord of the Hauntwoods", P0);
        var screen = Enter(game, "Trapped in the Screen", P1); Assert.Equal(Zone.Exile, In(game, lord));
        Dies(game, screen);
        Is(game, "True  2", $"{Now(game, lord).IsCreature} {Marks(game, lord)} {On(game, "Everywhere")}");
    }

    [Fact]
    public void An_Overlord_wakes_after_four_of_its_own_end_steps()
    {
        var me = new Do(home: true); var game = Start(me); var lord = Pending(game, "Overlord of the Mistmoors", P0);
        for (var turn = 4; turn > 0; turn--)
        {
            Is(game, $"{turn} False", $"{Counters(game, lord, "time")} {Now(game, lord).IsCreature}");
            Begin(game, Step.End); Next(game, P1); Begin(game, Step.End, P1); Next(game, P0);
        }
        Is(game, "0 True 6/6", $"{Counters(game, lord, "time")} {Now(game, lord).IsCreature} {PT(game, lord)}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Contains("Overlord of the Mistmoors>P1", Offered(game, me));
        Attack(game, lord); Is(game, "4 0", $"{Tokens(game).Count} {Tokens(game).Count(x => x.Attacking)}");
    }

    [Fact]
    public void Vile_Mutilator_takes_an_impending_Overlord_and_no_token()
    {
        var game = Start(new Do(picks: "Snack")); var lord = Pending(game, "Overlord of the Mistmoors", P1);
        Next(game, P0); Put(game, Creature("Snack"), P0); Cast(game, "Vile Mutilator");
        Is(game, "Graveyard 2 1", $"{In(game, lord)} {Tokens(game, P1).Count} {On(game, "Vile Mutilator")}");
    }

    [Fact]
    public void Vile_Mutilator_takes_an_enchantment_creature_and_then_a_creature()
    {
        var game = Start(new Do(picks: "Snack")); var fear = Enter(game, Plain, P1); var bear = Put(game, Bear, P1);
        Put(game, Creature("Snack"), P0); Cast(game, "Vile Mutilator");
        Is(game, "Graveyard,Graveyard", Zones(game, fear, bear));
        game = Start(new Do(picks: "Snack")); fear = Enter(game, Plain, P1); Put(game, Creature("Snack"), P0); Cast(game, "Vile Mutilator");
        Is(game, "Graveyard 1", $"{In(game, fear)} {On(game, "Vile Mutilator")}");
    }

    [Fact]
    public void Enduring_Courage_paid_for_Final_Vengeance_comes_back_an_enchantment()
    {
        var game = Start(new Do("Foe", picks: "Enduring Courage")); var foe = Put(game, Creature("Foe"), P1);
        var it = Enter(game, "Enduring Courage"); Cast(game, "Final Vengeance");
        Is(game, "Exile Battlefield Enchantment/", $"{In(game, foe)} {In(game, it)} {Types(game, it)}");
        var bear = Put(game, Bear, P0); Settle(game); Is(game, "4/2 True", $"{PT(game, bear)} {Has(game, bear, "Haste")}");
    }

    [Fact]
    public void Enduring_Courage_burnt_by_Scorching_Dragonfire_is_exiled()
    {
        var game = Start(null, new Do("Enduring Courage")); var it = Enter(game, "Enduring Courage"); Cast(game, "Scorching Dragonfire", P1);
        Is(game, "Exile", $"{In(game, it)}");
    }

    [Fact]
    public void Enduring_Courage_dies_for_good_as_an_enchantment()
    {
        var game = Start(null, new Do("Enduring Courage")); var it = Enter(game, "Enduring Courage"); Dies(game, it);
        Is(game, "Battlefield Enchantment/", $"{In(game, it)} {Types(game, it)}");
        Cast(game, "Withering Torment", P1); Is(game, "Graveyard 18", $"{In(game, it)} {Life(game, P1)}");
    }

    [Fact]
    public void A_stolen_Enduring_Courage_sacrificed_goes_back_to_its_owner()
    {
        var game = Start(new Do("Enduring Courage", picks: "Enduring Courage")); var it = Enter(game, "Enduring Courage", P1);
        Cast(game, "Vengeful Possession"); Assert.Equal(P0, It(game, it).Controller);
        Agent(game, P0).Wants = "Foe"; var foe = Put(game, Creature("Foe"), P1); Cast(game, "Final Vengeance");
        Is(game, "Battlefield P1 Enchantment/ Exile", $"{In(game, it)} P{It(game, it).Controller.Value} {Types(game, it)} {In(game, foe)}");
    }

    [Fact]
    public void Enduring_Courage_back_from_exile_is_a_creature_that_doesnt_cheer_itself()
    {
        var game = Start(new Do("Enduring Courage")); var it = Enter(game, "Enduring Courage", P1);
        var screen = Enter(game, "Trapped in the Screen"); Assert.Equal(Zone.Exile, In(game, it)); Dies(game, screen);
        Is(game, "3/3 False Creature Enchantment/Dog Glimmer", $"{PT(game, it)} {Has(game, it, "Haste")} {Types(game, it)}");
    }

    [Fact]
    public void A_finality_counter_exiles_without_a_death_and_doesnt_stop_a_bounce()
    {
        var game = Start(new Do("Fear of Lost Teeth"), new Do("Fear of Lost Teeth")); var it = Dead(game, "Fear of Lost Teeth");
        Cast(game, "Rite of the Moth"); Is(game, "Battlefield 1", $"{In(game, it)} {Counters(game, it, "finality")}");
        Cast(game, "Murder", P1); Is(game, "Exile 20 20", $"{In(game, it)} {Life(game)} {Life(game, P1)}");
        it = Dead(game, "Fear of Lost Teeth"); Cast(game, "Rite of the Moth"); Cast(game, "Bottomless Pool // Locker Room");
        Is(game, "Hand", $"{In(game, it)}");
    }

    [Fact]
    public void Rite_of_the_Moth_flashed_back_is_exiled()
    {
        var game = Start(new Do("Test Bear")); var bear = Put(game, Bear, P0, Zone.Graveyard); var rite = Dead(game, "Rite of the Moth");
        Mana(game); CastIt(game, rite); Is(game, "Battlefield 1 Exile", $"{In(game, bear)} {Counters(game, bear, "finality")} {In(game, rite)}");
    }

    [Fact]
    public void Shroudstomper_out_of_the_cocoon_drains()
    {
        var game = Start(); Dead(game, "Shroudstomper"); Cast(game, "Emerge from the Cocoon");
        Is(game, "18 25 1", $"{Life(game, P1)} {Life(game)} {Hand(game)}");
    }

    [Fact]
    public void Acrobatic_Cheerleader_learns_to_fly_once_and_once_more_after_leaving()
    {
        var game = Start(null, new Do("Acrobatic Cheerleader")); var it = Enter(game, "Acrobatic Cheerleader");
        Survive(game, it); Is(game, "1 True", $"{Counters(game, it, "flying")} {Has(game, it, "Flying")}");
        Next(game, P1); Next(game, P0); Survive(game, it); Is(game, "1", $"{Counters(game, it, "flying")}");
        var screen = Enter(game, "Trapped in the Screen", P1); Dies(game, screen); Is(game, "Battlefield 0", $"{In(game, it)} {Counters(game, it, "flying")}");
        Next(game, P1); Next(game, P0); Survive(game, it); Is(game, "1", $"{Counters(game, it, "flying")}");
    }

    [Fact]
    public void A_survivor_tapped_by_the_opponent_survived()
    {
        var game = Start(null, new Do("Cautious Survivor")); var it = Enter(game, "Cautious Survivor");
        Cast(game, "Floodpits Drowner", P1); Is(game, "True 1", $"{It(game, it).Tapped} {Counters(game, it, "stun")}");
        Begin(game, Step.Main2); Is(game, "22", $"{Life(game)}");
        Next(game, P1); Wakes(game, P0); Is(game, "True 0", $"{It(game, it).Tapped} {Counters(game, it, "stun")}");
        Next(game, P1); Wakes(game, P0); Is(game, "False", $"{It(game, it).Tapped}");
    }

    [Fact]
    public void Defiant_Survivor_killed_in_response_was_tapped()
    {
        var game = Start(null, new Do("Defiant Survivor")); var it = Enter(game, "Defiant Survivor"); game.Emit(new Tapped(it));
        Starts(game, Step.Main2); Assert.Single(game.State.Stack);
        Cast(game, "Murder", P1); Is(game, "Graveyard 1", $"{In(game, it)} {FaceDown(game).Count}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rip_digs_as_deep_as_the_bat_makes_him(bool killed)
    {
        var game = Start(new Do("Rip, Spawn Hunter"), new Do("Rip, Spawn Hunter")); var it = Enter(game, "Rip, Spawn Hunter"); Enter(game, "Baseball Bat");
        Agent(game, P0).Wants = "";
        Is(game, "5/5", PT(game, it));
        Tops(game, P0, [.. Enumerable.Range(1, 6).Select(x => Creature("Power " + x, x, 5))]);
        game.Emit(new Tapped(it)); Starts(game, Step.Main2);
        if (killed) Cast(game, "Murder", P1); else Settle(game);
        Is(game, "Power 1|Power 2|Power 3|Power 4|Power 5", Held(game));
    }

    [Fact]
    public void Rootwise_Survivors_land_fights_taps_and_can_be_murdered()
    {
        var game = Start(new Do("Forest"), new Do("Forest")); var it = Enter(game, "Rootwise Survivor"); var land = Put(game, "Forest");
        Survive(game, it); Is(game, "3/3 Creature Land/Elemental Forest True", $"{PT(game, land)} {Types(game, land)} {Has(game, land, "Haste")}");
        Next(game, P1); Assert.True(Has(game, land, "Haste")); Next(game, P0); Assert.False(Has(game, land, "Haste"));
        Tap(game, land); Assert.Equal(1, Pool(game));
        Cast(game, "Murder", P1); Is(game, "Graveyard", $"{In(game, land)}");
    }

    [Fact]
    public void Veteran_Survivor_forgets_what_it_exiled_when_it_comes_back()
    {
        var game = Start(new Do("Dead One|Dead Two|Dead Three")); var it = Enter(game, "Veteran Survivor");
        foreach (var name in new[] { "Dead One", "Dead Two", "Dead Three" }) Put(game, Creature(name), P1, Zone.Graveyard);
        for (var i = 0; i < 3; i++) { Is(game, "2/1 False", $"{PT(game, it)} {Has(game, it, "Hexproof")}"); Survive(game, it); Next(game, P1); Next(game, P0); }
        Is(game, "5/4 True", $"{PT(game, it)} {Has(game, it, "Hexproof")}");
        Blink(game, it); Is(game, "2/1 False", $"{PT(game, it)} {Has(game, it, "Hexproof")}");
    }

    [Fact]
    public void Glimmer_Seeker_makes_its_glimmer_and_then_draws()
    {
        var game = Start(); var it = Enter(game, "Glimmer Seeker"); Survive(game, it, false); Is(game, "0 0", $"{Tokens(game).Count} {Hand(game)}");
        Next(game, P1); Next(game, P0); Survive(game, it); Is(game, "1 0", $"{On(game, "Glimmer")} {Hand(game)}");
        Next(game, P1); Next(game, P0); Survive(game, it); Is(game, "1 1", $"{On(game, "Glimmer")} {Hand(game)}");
    }

    [Fact]
    public void Two_survivors_both_tell_their_tale()
    {
        var game = Start(new Do("Cautious Survivor")); var it = Enter(game, "Cautious Survivor"); var teller = Enter(game, "Shrewd Storyteller");
        game.Emit(new Tapped(teller)); Survive(game, it); Is(game, "5/5 22", $"{PT(game, it)} {Life(game)}");
    }

    [Fact]
    public void Twitching_Doll_counts_every_kind_of_counter()
    {
        var game = Start(new Do("Twitching Doll")); var it = Enter(game, "Twitching Doll"); var teller = Enter(game, "Shrewd Storyteller");
        Tap(game, it, Color.Green); Is(game, "1", $"{Counters(game, it, "nest")}");
        Survive(game, teller); Is(game, "1", $"{Counters(game, it)}");
        Next(game, P1); Wakes(game, P0); Begin(game, Step.Main1);
        Use(game, it, "sacrifice"); Is(game, "2", $"{On(game, "Spider")}");
    }

    [Theory]
    [InlineData(false, "2/2 False")]
    [InlineData(true, "4/2 True")]
    public void Hand_That_Feeds_asks_as_it_attacks_before_any_surveil(bool already, string then)
    {
        var game = Start(); Put(game, Bear, P0, Zone.Graveyard); Dead(game, "Forest"); Dead(game, "Glimmerlight"); if (already) Dead(game, "Manifest Dread");
        var it = Enter(game, "Hand That Feeds"); var fear = Enter(game, Plain); Top(game, "Murder"); Agent(game, P0).Wants = "Murder";
        Attack(game, it, fear); Is(game, $"{(already ? 5 : 4)} {then}", $"{game.State.Player(P0).Graveyard.Count} {PT(game, it)} {Has(game, it, "Menace")}");
    }

    [Fact]
    public void Wickerfolk_Thresher_finds_nothing_when_delirium_is_gone_as_it_resolves()
    {
        var game = Start(new Do("Piggy Bank", says: "return")); var bank = Dead(game, "Piggy Bank"); Dead(game, "Forest"); Dead(game, "Manifest Dread");
        var it = Enter(game, "Wickerfolk Thresher"); var top = Top(game, Bear);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0)); game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1)))); game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Cast(game, "Live or Die"); Is(game, "Battlefield Library", $"{In(game, bank)} {In(game, top)}");
        game = Start(); Delirium(game); it = Enter(game, "Wickerfolk Thresher"); top = Top(game, Bear); Attack(game, it); Is(game, "Hand", $"{In(game, top)}");
    }

    [Fact]
    public void Drag_to_the_Roots_costs_two_less_with_delirium()
    {
        var game = Start(); Put(game, Bear, P1); var it = Put(game, "Drag to the Roots", zone: Zone.Hand);
        bool Two() { Only(game, 1, Color.Black); game.Emit(new ManaAdded(P0, Color.Green, 1)); game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it); }
        Assert.False(Two()); Delirium(game); Assert.True(Two());
    }

    [Fact]
    public void Fear_of_Burning_Alive_passes_on_every_burn_but_combats()
    {
        var game = Start(new Do("Big")); Delirium(game); var big = Put(game, Creature("Big", 9, 9), P1);
        Enter(game, "Fear of Burning Alive"); Is(game, "16 4", $"{Life(game, P1)} {Hurt(game, big)}");
        BackOpen(game, "Glassworks // Shattered Yard"); Begin(game, Step.End); Is(game, "15 5", $"{Life(game, P1)} {Hurt(game, big)}");
        var bear = Put(game, Bear, P0); Attack(game, bear); Fight(game); Is(game, "13 5", $"{Life(game, P1)} {Hurt(game, big)}");
    }

    [Fact]
    public void A_Centipede_that_loses_delirium_dies_of_its_damage()
    {
        var game = Start(new Do("Dead Trick")); Delirium(game, P1); var it = Enter(game, "Spineseeker Centipede", P1); var vet = Enter(game, "Veteran Survivor");
        Is(game, "3/3", PT(game, it)); Hit(game, vet, it, 2); Assert.Equal(Zone.Battlefield, In(game, it));
        Survive(game, vet); Is(game, "Graveyard", $"{In(game, it)}");
    }

    [Fact]
    public void The_Swarmweaver_lifts_insects_and_spiders_while_it_lives()
    {
        var game = Start(null, new Do("The Swarmweaver")); Delirium(game); var spider = Enter(game, "Broodspinner"); var it = Enter(game, "The Swarmweaver");
        var bug = Tokens(game)[0].Id; Is(game, "3/4 2/2 True 2/3", $"{PT(game, spider)} {PT(game, bug)} {Has(game, bug, "Deathtouch")} {PT(game, it)}");
        Cast(game, "Murder", P1); Is(game, "2/3 1/1 False True", $"{PT(game, spider)} {PT(game, bug)} {Has(game, bug, "Deathtouch")} {Has(game, bug, "Flying")}");
    }

    [Fact]
    public void Broodspinner_counts_itself_in_the_graveyard()
    {
        var game = Start(new Do(few: true)); var it = Enter(game, "Broodspinner"); foreach (var id in game.State.Player(P0).Graveyard) game.MoveToZone(id, Zone.Exile);
        Dead(game, "Forest"); Dead(game, "Murder"); Use(game, it); Is(game, "3", $"{On(game, "Insect")}");
    }

    [Theory]
    [InlineData("neither", "18 22 Battlefield 1")]
    [InlineData("both", "20 20 Battlefield 0")]
    public void Osseous_Sticktwister_drains_who_gives_nothing(string how, string then)
    {
        var foe = new Do(yes: how != "neither", says: how == "neither" ? "neither|decline|nothing" : "discard", few: how == "neither"); var game = Start(null, foe);
        Delirium(game); Enter(game, "Osseous Sticktwister"); var bear = Put(game, Bear, P1); Put(game, "Plains", P1, Zone.Hand);
        Begin(game, Step.End); Is(game, then, $"{Life(game, P1)} {Life(game)} {In(game, bear)} {Hand(game, P1)}");
    }

    [Fact]
    public void Patchwork_Beastie_goes_on_attacking_without_delirium()
    {
        var me = new Do(home: true); var game = Start(me); var dead = Delirium(game); var it = Enter(game, "Patchwork Beastie");
        Assert.Contains("Patchwork Beastie>P1", Offered(game, me));
        Attack(game, it); game.MoveToZone(dead[0], Zone.Exile); Settle(game); Fight(game); Is(game, "17", $"{Life(game, P1)}");
        Next(game, P1); Next(game, P0); Assert.Equal("", Offered(game, me));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Wildfire_Wickerfolk_tramples_with_delirium(bool delirium, int life)
    {
        var game = Start(); if (delirium) Delirium(game); var it = Enter(game, "Wildfire Wickerfolk"); var bear = Put(game, Bear, P1);
        Attack(game, it); Block(game, (bear, it)); Fight(game); Is(game, $"{life} Graveyard", $"{Life(game, P1)} {In(game, bear)}");
    }

    [Fact]
    public void An_enchantment_creature_is_two_types_and_a_room_one()
    {
        var game = Start(); var it = Enter(game, "Wildfire Wickerfolk"); Dead(game, Plain); Dead(game, "Glassworks // Shattered Yard"); Dead(game, "Forest");
        Is(game, "3/2", PT(game, it)); Dead(game, "Glimmerlight"); Is(game, "4/3", PT(game, it));
    }

    [Fact]
    public void Horrid_Vigor_makes_one_damage_lethal_for_a_trampler()
    {
        var game = Start(new Do("Slavering Branchsnapper")); var it = Enter(game, "Slavering Branchsnapper"); var wall = Put(game, Creature("Wall", 5, 7), P1);
        Attack(game, it); Block(game, (wall, it)); Cast(game, "Horrid Vigor"); Fight(game);
        Is(game, "14 Graveyard Battlefield", $"{Life(game, P1)} {In(game, wall)} {In(game, it)}");
    }

    [Fact]
    public void First_strike_and_deathtouch_kill_before_the_blow_comes_back()
    {
        var game = Start(new Do("Flesh Burrower|Most Valuable Slayer")); var it = Enter(game, "Flesh Burrower"); Enter(game, "Most Valuable Slayer"); var wall = Put(game, Creature("Wall", 5, 4), P1);
        Attack(game, it); Block(game, (wall, it)); Is(game, "3/2 True", $"{PT(game, it)} {Has(game, it, "FirstStrike")}"); Fight(game);
        Is(game, "Graveyard Battlefield 0", $"{In(game, wall)} {In(game, it)} {Hurt(game, it)}");
    }

    [Fact]
    public void Midnight_Mayhems_gremlins_drain_and_one_blocker_isnt_enough()
    {
        var foe = new Do(); var game = Start(null, foe); Cast(game, "Midnight Mayhem"); Put(game, Creature("Wall"), P1);
        var all = Tokens(game).Select(x => x.Id).ToArray(); Is(game, "3 True", $"{all.Length} {all.All(x => Has(game, x, "Menace") && Has(game, x, "Haste"))}");
        Attack(game, all); Fight(game); Is(game, "17 23", $"{Life(game, P1)} {Life(game)}");
    }

    [Theory]
    [InlineData(false, "Graveyard")]
    [InlineData(true, "Battlefield")]
    public void Sporogenic_Infection_destroys_at_a_scratch_unless_indestructible(bool vigor, string where)
    {
        var game = Start(new Do("Big|P1"), new Do("Big")); var big = Put(game, Creature("Big", 5, 4), P1);
        Cast(game, "Sporogenic Infection"); Is(game, "Battlefield", $"{In(game, big)}");
        if (vigor) Cast(game, "Horrid Vigor", P1);
        Dies(game, Enter(game, "Fear of Lost Teeth")); Is(game, where, $"{In(game, big)}");
    }

    [Theory]
    [InlineData("Arabella", "18 22")]
    [InlineData("Defaced", "19 21")]
    public void Arabella_counts_the_small_as_her_trigger_resolves(string first, string then)
    {
        var game = Start(new Do(says: first)); var it = Enter(game, "Arabella, Abandoned Doll"); var hidden = ManifestedBy(game, "Bashful Beastie", P0); BackOpen(game, "Painter's Studio // Defaced Gallery");
        Attack(game, it, hidden); Is(game, then + " 2/3 3/2", $"{Life(game, P1)} {Life(game)} {PT(game, it)} {PT(game, hidden)}");
    }

    [Fact]
    public void Tobys_Beast_doesnt_go_alone()
    {
        var me = new Do(); var game = Start(me); var toby = Enter(game, "Toby, Beastie Befriender"); game.Emit(new Tapped(toby)); game.Emit(new SummoningSicknessCleared(P0));
        Is(game, "", Declared(game));
        Enter(game, "Gremlin Tamer"); game.Emit(new SummoningSicknessCleared(P0)); Is(game, "Beast>P1|Gremlin Tamer>P1", Declared(game));
    }

    [Fact]
    public void Kaito_comes_for_an_unblocked_attacker_and_keeps_his_loyalty_while_a_creature()
    {
        var game = Start(new Do(picks: "Osseous Sticktwister", wants: "Osseous Sticktwister")); var it = Enter(game, "Osseous Sticktwister"); var kaito = Put(game, "Kaito, Bane of Nightmares", zone: Zone.Hand);
        Attack(game, it); Block(game); Use(game, kaito);
        Is(game, "Hand Battlefield True True 3/4 True", $"{In(game, it)} {In(game, kaito)} {It(game, kaito).Tapped} {It(game, kaito).Attacking} {PT(game, kaito)} {Has(game, kaito, "Hexproof")}");
        Fight(game); Is(game, "17 4", $"{Life(game, P1)} {Counters(game, kaito, "loyalty")}");
        Hit(game, Put(game, Bear, P1), kaito, 2); Is(game, "4 2", $"{Counters(game, kaito, "loyalty")} {Hurt(game, kaito)}");
    }

    [Fact]
    public void Kaito_is_burnt_as_a_planeswalker_in_the_opponents_turn()
    {
        var game = Start(null, new Do("Kaito, Bane of Nightmares")); var kaito = Enter(game, "Kaito, Bane of Nightmares"); Next(game, P1);
        Is(game, "Planeswalker/Kaito 4", $"{Types(game, kaito)} {Counters(game, kaito, "loyalty")}");
        Cast(game, "Scorching Dragonfire", P1); Is(game, "1", $"{Counters(game, kaito, "loyalty")}");
    }

    [Theory]
    [InlineData(Step.CombatDamage)]
    [InlineData(Step.EndCombat)]
    public void Kaito_comes_after_the_damage_too(Step when)
    {
        var game = Start(new Do("Osseous Sticktwister")); var it = Enter(game, "Osseous Sticktwister"); var kaito = Put(game, "Kaito, Bane of Nightmares", zone: Zone.Hand);
        Attack(game, it); Block(game); Fight(game); if (when == Step.EndCombat) Begin(game, when);
        Use(game, kaito);
        Is(game, "18 Hand Battlefield True", $"{Life(game, P1)} {In(game, it)} {In(game, kaito)} {It(game, kaito).Attacking}");
    }

    [Fact]
    public void Screaming_Nemesis_adds_up_two_blockers_and_ends_life_gain()
    {
        var game = Start(new Do("P1")); var it = Enter(game, "Screaming Nemesis"); ObjectId a = Put(game, Bear, P1), b = Put(game, Creature("Three", 3, 3), P1);
        Attack(game, it); Block(game, (a, it), (b, it)); Fight(game);
        Is(game, "Graveyard 15 1", $"{In(game, it)} {Life(game, P1)} {Agent(game, P0).Asked.Count(x => x.Contains("P1"))}");
        Gain(game, P1, 3); Hit(game, Enter(game, "Fear of Infinity", P1), P0, 2); Is(game, "15 18", $"{Life(game, P1)} {Life(game)}");
    }

    [Fact]
    public void Screaming_Nemesis_screams_though_it_is_exiled()
    {
        var game = Start(new Do("P1"), new Do("Screaming Nemesis")); var it = Enter(game, "Screaming Nemesis"); Cast(game, "Scorching Dragonfire", P1);
        Is(game, "Exile 17", $"{In(game, it)} {Life(game, P1)}");
    }

    [Theory]
    [InlineData(false, "3/2 True")]
    [InlineData(true, "2/2 False")]
    public void Widows_Walk_likes_a_lone_attacker(bool pair, string then)
    {
        var game = Start(); BackOpen(game, "Derelict Attic // Widow's Walk"); var it = ManifestedBy(game, "Bashful Beastie", P0); var other = Put(game, Bear, P0);
        if (pair) Attack(game, it, other); else Attack(game, it); Is(game, then, $"{PT(game, it)} {Has(game, it, "Deathtouch")}");
    }

    [Fact]
    public void Baseball_Bat_knocks_the_blocker_out()
    {
        var foe = new Do(); var game = Start(new Do("Runner"), foe); var it = Put(game, Creature("Runner"), P0); var wall = Put(game, Creature("Wall"), P1); Enter(game, "Baseball Bat");
        Agent(game, P0).Wants = "Wall"; Attack(game, it); Is(game, "True 3/3 ", $"{It(game, wall).Tapped} {PT(game, it)} {Offered(game, foe, true)}");
    }

    [Fact]
    public void Fear_of_Falling_grounds_until_its_controllers_next_turn()
    {
        var foe = new Do(); var game = Start(new Do("Kite"), foe); var it = Enter(game, "Fear of Falling"); var kite = Put(game, Creature("Kite", 3, 3) with { Keywords = ["Flying"] }, P1); var drop = Has(game, kite, "Flying");
        Attack(game, it); Is(game, "True 1/3 False ", $"{drop} {PT(game, kite)} {Has(game, kite, "Flying")} {Offered(game, foe, true)}");
        Next(game, P1); Is(game, "1/3 False", $"{PT(game, kite)} {Has(game, kite, "Flying")}");
        Next(game, P0); Is(game, "3/3 True", $"{PT(game, kite)} {Has(game, kite, "Flying")}");
    }

    [Fact]
    public void Rats_of_both_players_hide_cards_of_their_own_the_active_players_last()
    {
        var game = Start(); ObjectId mine = Enter(game, "Innocuous Rat"), theirs = Enter(game, "Innocuous Rat", P1);
        Attack(game, mine); Block(game, (theirs, mine)); game.Emit(new StepBegan(Step.CombatDamage, P0)); typeof(Game).GetMethod("CombatDamage", Hidden).Invoke(game, [false, false]); game.CheckStateAndTriggers();
        Is(game, "2 0", $"{game.State.Stack.Count} {FaceDown(game).Count + FaceDown(game, P1).Count}");
        Step1(game); Is(game, "0 1", $"{FaceDown(game).Count} {FaceDown(game, P1).Count}"); Settle(game);
        Is(game, "1 1 True", $"{FaceDown(game).Count} {FaceDown(game, P1).Count} {FaceDown(game, P1)[0].Owner == P1}");
    }

    [Fact]
    public void The_attacker_chooses_which_of_two_blockers_its_damage_kills()
    {
        var asked = new Do("Second", number: 0); var game = Start(asked); var it = Put(game, Creature("Three", 3, 9), P0); ObjectId a = Put(game, Creature("First", 1, 3), P1), b = Put(game, Creature("Second", 1, 3), P1);
        Attack(game, it); Block(game, (a, it), (b, it)); Fight(game); Is(game, "Battlefield 0 Graveyard", $"{In(game, a)} {Hurt(game, a)} {In(game, b)}");
    }

    [Fact]
    public void Disturbing_Mirth_paid_for_Final_Vengeance_hides_a_card_before_the_exile()
    {
        var game = Start(new Do("Foe", picks: "Disturbing Mirth", no: "sacrifice")); var foe = Put(game, Creature("Foe"), P1); var mirth = Enter(game, "Disturbing Mirth");
        Cast(game, "Final Vengeance", settle: false); game.CheckStateAndTriggers(); Is(game, "2 Graveyard", $"{game.State.Stack.Count} {In(game, mirth)}");
        Step1(game); Is(game, "1 Battlefield", $"{FaceDown(game).Count} {In(game, foe)}"); Settle(game); Is(game, "Exile", $"{In(game, foe)}");
    }

    [Fact]
    public void A_stolen_rat_sacrificed_hides_a_card_of_the_thief()
    {
        var game = Start(new Do("Innocuous Rat", picks: "Innocuous Rat")); var it = Enter(game, "Innocuous Rat", P1); Cast(game, "Vengeful Possession");
        Agent(game, P0).Wants = "Foe"; Put(game, Creature("Foe"), P1); Cast(game, "Betrayer's Bargain", each: 1);
        Is(game, "Graveyard 1 1 0", $"{In(game, it)} {FaceDown(game).Count(x => x.Owner == P0)} {game.State.Player(P1).Graveyard.Count(x => x == it)} {FaceDown(game, P1).Count}");
    }

    [Fact]
    public void Monstrous_Emergence_remembers_the_creature_chosen()
    {
        var game = Start(new Do("Foe", picks: "Big"), new Do("Big")); var big = Put(game, Creature("Big", 5, 5), P0); var foe = Put(game, Creature("Foe", 9, 9), P1);
        Cast(game, "Monstrous Emergence", settle: false); Cast(game, "Murder", P1); Is(game, "Graveyard 5", $"{In(game, big)} {Hurt(game, foe)}");
    }

    [Fact]
    public void The_spell_has_no_deathtouch_but_the_creature_that_strikes_has()
    {
        var game = Start(new Do("Flesh Burrower|Foe", picks: "Flesh Burrower")); Enter(game, "Flesh Burrower"); var foe = Put(game, Creature("Foe", 5, 4), P1); Agent(game, P0).Wants = "Foe|Flesh Burrower";
        Cast(game, "Monstrous Emergence"); Is(game, "Battlefield 2", $"{In(game, foe)} {Hurt(game, foe)}");
        game.Emit(new DamageRemoved(null)); Cast(game, "Beastie Beatdown"); Is(game, "Graveyard", $"{In(game, foe)}");
    }

    [Fact]
    public void Beastie_Beatdown_still_feeds_mine_when_theirs_is_gone()
    {
        var game = Start(new Do("Mine|Foe")); Delirium(game); var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe"), P1); var other = Put(game, Creature("Other", 9, 9), P1);
        Cast(game, "Beastie Beatdown", settle: false); game.MoveToZone(foe, Zone.Hand); Settle(game); Is(game, "2 0", $"{Counters(game, mine)} {Hurt(game, other)}");
        game = Start(new Do("Mine|Foe")); Delirium(game); mine = Put(game, Creature("Mine"), P0); foe = Put(game, Creature("Foe", 9, 9), P1);
        Cast(game, "Beastie Beatdown", settle: false); game.MoveToZone(mine, Zone.Hand); Settle(game); Is(game, "0", $"{Hurt(game, foe)}");
    }

    [Theory]
    [InlineData(false, "Battlefield Exile 20")]
    [InlineData(true, "Graveyard Battlefield 18")]
    public void Trapped_in_the_Screens_ward_saves_it_from_Withering_Torment(bool pay, string then)
    {
        var game = Start(new Do("Trapped in the Screen", yes: pay), new Do("Test Bear")); var bear = Put(game, Bear, P0); var screen = Enter(game, "Trapped in the Screen", P1); Assert.Equal(Zone.Exile, In(game, bear));
        Cast(game, "Withering Torment"); Is(game, then, $"{In(game, screen)} {In(game, bear)} {Life(game)}");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sheltered_by_Ghosts_lets_go_or_never_takes_hold(bool after)
    {
        var game = Start(new Do("Mine|Foe"), new Do("Mine")); var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe"), P1); Count(game, foe, "+1/+1", 1);
        var aura = Cast(game, "Sheltered by Ghosts", settle: false); Step1(game);
        if (after) { Settle(game); Is(game, "Exile 3/2 True", $"{In(game, foe)} {PT(game, mine)} {Has(game, mine, "Lifelink")}"); }
        Cast(game, "Murder", P1); Is(game, $"Graveyard,Graveyard,Battlefield {(after ? 0 : 1)}", $"{Zones(game, mine, aura, foe)} {Counters(game, foe)}");
    }

    [Fact]
    public void Fear_of_Isolation_taking_the_screen_back_frees_what_it_held()
    {
        var game = Start(new Do("Foe", picks: "Trapped in the Screen")); var foe = Put(game, Creature("Foe"), P1); var screen = Enter(game, "Trapped in the Screen"); Assert.Equal(Zone.Exile, In(game, foe));
        Cast(game, "Fear of Isolation", settle: false); Is(game, "Hand,Battlefield", Zones(game, screen, foe));
    }

    [Fact]
    public void Ragged_Playmates_friend_grown_in_response_can_be_blocked()
    {
        var foe = new Do(); var game = Start(new Do("Small"), foe); var it = Enter(game, "Ragged Playmate"); var small = Put(game, Creature("Small"), P0); Put(game, Creature("Wall"), P1);
        Mana(game); game.Take(Abilities(game, it)[0], P0); Cast(game, "Turn Inside Out"); Attack(game, small); Assert.Contains("Wall>Small", Offered(game, foe, true));
    }

    [Fact]
    public void Exiled_instead_of_dying_nothing_is_hidden()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); Cast(game, "Turn Inside Out"); Cast(game, "Scorching Dragonfire");
        Is(game, "Exile 0", $"{In(game, foe)} {FaceDown(game).Count}");
    }

    [Fact]
    public void Chainsaw_revs_once_for_creatures_dying_together_tokens_too()
    {
        var game = Start(new Do("Runner")); var it = Put(game, Creature("Runner"), P0); var wall = Put(game, Creature("Wall"), P1); var saw = Enter(game, "Glimmerlight"); saw = Put(game, "Chainsaw");
        Agent(game, P0).Wants = "none"; Settle(game);
        Attack(game, it); Block(game, (wall, it)); Fight(game); Is(game, "Graveyard,Graveyard 1", $"{Zones(game, it, wall)} {Counters(game, saw, "rev")}");
        Dies(game, Tokens(game)[0].Id); Is(game, "2", $"{Counters(game, saw, "rev")}");
        Agent(game, P0).Wants = "Friend"; var friend = Put(game, Creature("Friend"), P0); Begin(game, Step.Main2); Use(game, saw); Is(game, "4/2", PT(game, friend));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Splitskin_Doll_keeps_its_card_beside_a_face_down_friend(bool friend, int held)
    {
        var game = Start(); if (friend) ManifestedBy(game, "Bashful Beastie", P0); else Put(game, Creature("Big", 3, 3), P0); Enter(game, "Splitskin Doll"); Is(game, $"{held}", $"{Hand(game)}");
    }

    [Fact]
    public void A_countered_Mutilator_was_paid_for()
    {
        var game = Start(new Do(picks: "Snack"), new Do("Vile Mutilator", says: "counter")); var snack = Put(game, Creature("Snack"), P0); var foe = Put(game, Bear, P1);
        var it = Cast(game, "Vile Mutilator", settle: false); Cast(game, "Twist Reality", P1); Settle(game); Is(game, "Graveyard,Graveyard,Battlefield", Zones(game, it, snack, foe));
    }

    [Fact]
    public void Possessed_Goat_can_be_possessed_again_after_it_came_back()
    {
        var game = Start(new Do("Possessed Goat")); var it = Enter(game, "Possessed Goat"); for (var i = 0; i < 3; i++) Put(game, "Forest", zone: Zone.Hand);
        Use(game, it); Is(game, "4/4 Creature/Demon Goat 2 0", $"{PT(game, it)} {Types(game, it)} {Now(game, it).Colors.Count} {Abilities(game, it).Count}");
        Blink(game, it); game.Emit(new SummoningSicknessCleared(P0)); Is(game, "1/1 Creature/Goat", $"{PT(game, it)} {Types(game, it)}"); Mana(game); Is(game, "1", $"{Abilities(game, it).Count}");
    }

    [Theory]
    [InlineData(false, "Battlefield")]
    [InlineData(true, "Graveyard")]
    public void Spectral_Snatchers_ward_wants_a_card(bool card, string then)
    {
        var game = Start(new Do("Spectral Snatcher")); var it = Enter(game, "Spectral Snatcher", P1); if (card) Put(game, "Forest", zone: Zone.Hand); Cast(game, "Murder"); Is(game, $"{then} 0", $"{In(game, it)} {Hand(game)}");
    }

    [Fact]
    public void Unable_to_Scream_sets_the_base_and_later_gifts_stay()
    {
        var game = Start(new Do("Fear of Falling")); var it = Enter(game, "Fear of Falling"); Count(game, it, "+1/+1", 1); Enter(game, "Baseball Bat"); Is(game, "6/6 True", $"{PT(game, it)} {Has(game, it, "Flying")}");
        Cast(game, "Unable to Scream"); Is(game, "2/4 False Artifact Creature Enchantment/Nightmare Toy", $"{PT(game, it)} {Has(game, it, "Flying")} {Types(game, it)}");
        Cast(game, "Jump Scare"); Is(game, "4/6 True Artifact Creature Enchantment/Horror Nightmare Toy", $"{PT(game, it)} {Has(game, it, "Flying")} {Types(game, it)}");
    }

    [Fact]
    public void Unable_to_Scream_and_the_Swarmweaver_go_by_who_came_first()
    {
        var game = Start(new Do("Insect")); Delirium(game); Enter(game, "The Swarmweaver"); var bug = Tokens(game)[0].Id; Cast(game, "Unable to Scream"); bug = Tokens(game).Find(x => game.State.Battlefield.Any(y => y.AttachedTo == x.Id)).Id;
        Is(game, "1/3 False False", $"{PT(game, bug)} {Has(game, bug, "Deathtouch")} {Has(game, bug, "Flying")}");
        game = Start(new Do("Broodspinner", few: true)); Delirium(game); var spider = Enter(game, "Broodspinner"); Cast(game, "Unable to Scream"); Enter(game, "The Swarmweaver");
        Is(game, "1/3 True False", $"{PT(game, spider)} {Has(game, spider, "Deathtouch")} {Has(game, spider, "Reach")}");
    }

    [Fact]
    public void Unable_to_Scream_silences_delirium_and_the_veteran()
    {
        var game = Start(new Do("Wildfire Wickerfolk")); Delirium(game); var it = Enter(game, "Wildfire Wickerfolk"); Is(game, "4/3", PT(game, it)); Cast(game, "Unable to Scream");
        Is(game, "0/2 Artifact Creature/Scarecrow Toy False False", $"{PT(game, it)} {Types(game, it)} {Has(game, it, "Haste")} {Has(game, it, "Trample")}");
        game = Start(new Do("Dead Bear|Dead Rock|Dead Trick"), new Do("Veteran Survivor")); Delirium(game, P1); it = Enter(game, "Veteran Survivor"); for (var i = 0; i < 2; i++) { Survive(game, it); Next(game, P1); Next(game, P0); }
        Survive(game, it); Is(game, "5/4", PT(game, it)); game.Emit(new Attached(Put(game, "Unable to Scream", P1), it)); Settle(game); Is(game, "0/2 False", $"{PT(game, it)} {Has(game, it, "Hexproof")}");
    }

    [Fact]
    public void Stay_Hidden_holds_a_stunned_creature_with_its_counter_and_then_hides_it_for_good()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); Cast(game, "Meat Locker // Drowned Diner"); var aura = Cast(game, "Stay Hidden, Stay Silent");
        Wakes(game, P1); Is(game, "True 2", $"{It(game, foe).Tapped} {Counters(game, foe, "stun")}"); Next(game, P0);
        Use(game, aura); Is(game, "Library,Graveyard 1", $"{Zones(game, foe, aura)} {FaceDown(game).Count}");
    }

    [Theory]
    [InlineData(false, "Library,Library")]
    [InlineData(true, "Battlefield,Hand")]
    public void Floodpits_Drowner_goes_down_with_its_victim_only(bool gone, string then)
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); var it = Enter(game, "Floodpits Drowner"); Is(game, "1", $"{Counters(game, foe, "stun")}"); game.Emit(new SummoningSicknessCleared(P0));
        Mana(game); game.Take(Abilities(game, it)[0], P0); if (gone) game.MoveToZone(foe, Zone.Hand); Settle(game); Is(game, then, Zones(game, it, foe));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Fear_of_Immobility_stuns_only_theirs(bool mine, int stun)
    {
        var game = Start(new Do("It")); var it = Put(game, Creature("It"), mine ? P0 : P1); Enter(game, "Fear of Immobility"); Is(game, $"True {stun}", $"{It(game, it).Tapped} {Counters(game, it, "stun")}");
    }

    [Fact]
    public void A_stolen_stunned_creature_stays_tapped_and_loses_a_counter()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); Enter(game, "Floodpits Drowner"); Cast(game, "Vengeful Possession"); Is(game, "True 0 P0", $"{It(game, foe).Tapped} {Counters(game, foe, "stun")} P{It(game, foe).Controller.Value}");
    }

    [Fact]
    public void A_stolen_creatures_bat_still_answers_to_its_controller()
    {
        var foe = new Do("Runner"); var game = Start(new Do("Runner"), foe); var it = Put(game, Creature("Runner"), P1); Enter(game, "Baseball Bat", P1); Cast(game, "Vengeful Possession");
        foe.Wants = "Mine"; var mine = Put(game, Creature("Mine"), P0); foe.Asked.Clear(); Agent(game, P0).Asked.Clear();
        Attack(game, it); Is(game, "3/3 True 1", $"{PT(game, it)} {It(game, mine).Tapped} {foe.Asked.Count(x => x.Contains("Mine"))}");
    }

    [Fact]
    public void Sheltered_by_Ghosts_falls_off_a_stolen_creature()
    {
        var game = Start(new Do("Host"), new Do("Host|Held")); var host = Put(game, Creature("Host"), P1); var held = Put(game, Creature("Held"), P0); Next(game, P1);
        var aura = Cast(game, "Sheltered by Ghosts", P1); Is(game, "Battlefield Exile", $"{In(game, aura)} {In(game, held)}"); Next(game, P0);
        Cast(game, "Vengeful Possession"); Is(game, "Graveyard Battlefield P0", $"{In(game, aura)} {In(game, held)} P{It(game, host).Controller.Value}");
    }

    [Theory]
    [InlineData("Enduring Courage")]
    [InlineData("Innocuous Rat")]
    public void Unable_to_Scream_it_dies_in_silence(string name)
    {
        var game = Start(new Do(name)); var it = Enter(game, name, P1); Cast(game, "Unable to Scream"); Cast(game, "Murder"); Is(game, "Graveyard 0", $"{In(game, it)} {FaceDown(game, P1).Count}");
    }

    [Fact]
    public void Put_onto_the_battlefield_nothing_is_paid()
    {
        var game = Start(new Do("Vile Mutilator")); var it = Dead(game, "Vile Mutilator"); var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Bear, P1); Cast(game, "Rite of the Moth");
        Is(game, "Battlefield,Battlefield,Graveyard", Zones(game, it, mine, foe));
        game = Start(new Do("Fear of Isolation")); it = Dead(game, "Fear of Isolation"); var land = Put(game, "Forest"); Cast(game, "Emerge from the Cocoon"); Is(game, "Battlefield,Battlefield", Zones(game, it, land));
    }

    [Fact]
    public void A_countered_flashback_is_exiled()
    {
        var game = Start(new Do("Test Bear"), new Do("Rite of the Moth", says: "counter")); var bear = Put(game, Bear, P0, Zone.Graveyard); var rite = Dead(game, "Rite of the Moth");
        Mana(game); CastIt(game, rite, settle: false); Cast(game, "Twist Reality", P1); Settle(game); Is(game, "Exile,Graveyard", Zones(game, rite, bear));
    }

    [Fact]
    public void Under_the_Skin_takes_what_it_has_just_dropped()
    {
        var game = Start(new Do("Dropped", picks: "Hidden")); var two = Tops(game, P0, Creature("Hidden"), Creature("Dropped")); Agent(game, P0).Wants = "Dropped";
        game = Start(new Do(picks: "Hidden|Dropped")); two = Tops(game, P0, Creature("Hidden"), Creature("Dropped")); Cast(game, "Under the Skin"); Is(game, "Battlefield,Hand", Zones(game, two[0], two[1]));
    }

    [Fact]
    public void Two_Threats_find_two_lands()
    {
        var game = Start(); Cast(game, "Threats Around Every Corner"); int Lands() => game.State.Battlefield.Count(x => !x.FaceDown && x.Card.IsLand); Assert.Equal(1, Lands());
        Cast(game, "Threats Around Every Corner"); Is(game, "3", $"{Lands()}"); Cast(game, "Manifest Dread"); Is(game, "5", $"{Lands()}");
    }

    [Fact]
    public void An_enchantment_creature_hidden_and_turned_up_isnt_eerie()
    {
        var game = Start(new Do("Fear of Infinity")); var it = Enter(game, "Dashing Bloodsucker"); var fear = Top(game, "Fear of Infinity"); Cast(game, "Cursed Windbreaker"); Assert.True(It(game, fear).FaceDown); Is(game, "2/5", PT(game, it));
        Up(game, fear); Is(game, "2/5 2/2", $"{PT(game, it)} {PT(game, fear)}");
    }

    [Fact]
    public void Rooms_of_mirrors_double_the_Drowner_and_copy_the_Surveyor()
    {
        var game = Start(new Do("Foe", few: true)); var foe = Put(game, Creature("Foe"), P1); Opened(game, "Mirror Room // Fractured Realm"); Enter(game, "Floodpits Drowner"); Is(game, "2", $"{Counters(game, foe, "stun")}");
        game = Start(new Do("Tunnel Surveyor")); Enter(game, "Tunnel Surveyor"); Cast(game, "Mirror Room // Fractured Realm"); Is(game, "2 2", $"{On(game, "Glimmer")} {On(game, "Tunnel Surveyor")}");
    }

    [Fact]
    public void Kaitos_emblems_add_up_and_he_draws_for_blood()
    {
        var game = Start(); var kaito = Enter(game, "Kaito, Bane of Nightmares"); Use(game, kaito, "emblem"); Next(game, P1); Next(game, P0); Use(game, kaito, "emblem"); Is(game, "5/6 6", $"{PT(game, kaito)} {Counters(game, kaito, "loyalty")}");
        Next(game, P1); Next(game, P0); Hit(game, Put(game, Bear, P0), P1, 2); var held = Hand(game); Use(game, kaito, "surveil"); Is(game, "1 6", $"{Hand(game) - held} {Counters(game, kaito, "loyalty")}");
    }

    [Fact]
    public void Get_Out_takes_home_what_was_stolen()
    {
        var game = Start(new Do("Stolen"), new Do("Stolen|Meat Locker // Drowned Diner", says: "return")); var it = Put(game, Creature("Stolen"), P1); var room = Put(game, "Meat Locker // Drowned Diner", P1); Put(game, Creature("Theirs"), P0);
        Cast(game, "Vengeful Possession"); Is(game, "P0", $"P{It(game, it).Controller.Value}"); Cast(game, "Get Out", P1); Is(game, "Hand,Hand 2", $"{Zones(game, it, room)} {Hand(game, P1)}");
        Assert.DoesNotContain(Agent(game, P1).Asked, x => x.Contains("Theirs"));
    }

    [Theory]
    [InlineData("Bashful Beastie", 20)]
    [InlineData("Slavering Branchsnapper", 13)]
    public void A_blocker_gone_leaves_its_attacker_blocked(string name, int life)
    {
        var game = Start(null, new Do("Wall", says: "return")); var it = Enter(game, name); var wall = Put(game, Named(Plain), P1); Agent(game, P1).Wants = Plain;
        Attack(game, it); Block(game, (wall, it)); Cast(game, "Get Out", P1); Fight(game); Is(game, $"Hand {life}", $"{In(game, wall)} {Life(game, P1)}");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Clockwork_Percussionists_last_song_lasts_through_my_next_turn(bool mine)
    {
        var game = Start(); var it = Enter(game, "Clockwork Percussionist"); var card = Top(game, "Murder"); Put(game, Bear, P1); if (!mine) Next(game, P1); Dies(game, it); Assert.Equal(Zone.Exile, In(game, card));
        if (mine) { Assert.True(CanCast(game, card)); Next(game, P1); } Assert.True(CanCast(game, card)); Next(game, P0); Assert.True(CanCast(game, card)); Next(game, P1); Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Two_lands_painted_are_still_one_a_turn()
    {
        var game = Start(); var two = Tops(game, P0, Named("Mountain"), Named("Swamp")); Cast(game, "Painter's Studio // Defaced Gallery"); game.Emit(new PriorityGiven(P0));
        Assert.Equal(2, game.LegalActions(P0).OfType<PlayLand>().Count()); game.Take(game.LegalActions(P0).OfType<PlayLand>().First(), P0); Settle(game); game.Emit(new PriorityGiven(P0));
        Is(game, "0 1", $"{game.LegalActions(P0).OfType<PlayLand>().Count()} {two.Count(x => In(game, x) == Zone.Battlefield)}"); Next(game, P1); Next(game, P0); game.Emit(new PriorityGiven(P0)); Assert.Single(game.LegalActions(P0).OfType<PlayLand>());
    }

    [Fact]
    public void Cutting_up_the_creature_the_Tools_aim_at_leaves_them_lying()
    {
        var game = Start(new Do("Only")); var it = Put(game, Creature("Only"), P0); var tools = Put(game, "Dissection Tools"); Agent(game, P0).Wants = "Only|Bashful Beastie"; game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0) { game.ResolveStack(); game.CheckStateAndTriggers(); }
        foreach (var x in FaceDown(game)) Dies(game, x.Id); Use(game, tools); Is(game, "Graveyard Battlefield True", $"{In(game, it)} {In(game, tools)} {It(game, tools).AttachedTo is null}");
    }

    [Fact]
    public void No_life_for_who_the_Nemesis_burnt_but_the_card_comes()
    {
        var game = Start(new Do("P1")); var it = Enter(game, "Screaming Nemesis"); Hit(game, Put(game, Bear, P1), it, 1); Is(game, "19", $"{Life(game, P1)}"); Enter(game, "Shroudstomper", P1); Is(game, "18 19 1", $"{Life(game)} {Life(game, P1)} {Hand(game, P1)}");
    }

    [Theory]
    [InlineData("Beast>Foe", 0)]
    [InlineData("Beast>Foe|Pal>Foe", 2)]
    public void Tobys_Beast_doesnt_block_alone(string blocks, int blocking)
    {
        var me = new Do(blocks: blocks); var game = Start(me); Enter(game, "Toby, Beastie Befriender"); Put(game, Creature("Pal"), P0); Next(game, P1); var foe = Put(game, Creature("Foe", 9, 9), P1); Attack(game, foe); Offered(game, me, true);
        Is(game, $"{blocking}", $"{game.State.Battlefield.Count(x => x.Blocking is not null)}");
    }

    [Theory]
    [InlineData("One>Gremlin", 0)]
    [InlineData("One>Gremlin|Two>Gremlin", 2)]
    public void A_menacing_gremlin_wants_two_blockers(string blocks, int blocking)
    {
        var foe = new Do(blocks: blocks); var game = Start(null, foe); Cast(game, "Midnight Mayhem"); Put(game, Creature("One"), P1); Put(game, Creature("Two"), P1); Attack(game, Tokens(game)[0].Id); Offered(game, foe, true);
        Is(game, $"{blocking}", $"{game.State.Battlefield.Count(x => x.Blocking is not null)}");
    }

    [Fact]
    public void Vanish_from_Sight_ends_a_token_and_asks_a_cards_owner()
    {
        var game = Start(new Do("Glimmer")); Enter(game, "Tunnel Surveyor", P1); var top = Top(game, "Murder"); Cast(game, "Vanish from Sight"); Is(game, "0 True", $"{Tokens(game, P1).Count} {Agent(game, P0).Asked.Any(x => x.Contains("urveil") || x.Contains("Murder"))}");
        game = Start(new Do("Stolen"), new Do("Stolen", no: "on top")); var it = Put(game, Creature("Stolen"), P1); Cast(game, "Vengeful Possession"); Agent(game, P1).Asked.Clear(); Cast(game, "Vanish from Sight", P1);
        Is(game, "True True", $"{game.State.Player(P1).Library[^1] == it} {Agent(game, P1).Asked.Any(x => x.Contains("on top"))}");
    }

    [Fact]
    public void Rootwise_Survivor_feeds_the_same_land_twice()
    {
        var game = Start(new Do("Forest")); var it = Enter(game, "Rootwise Survivor"); var land = Put(game, "Forest"); Survive(game, it); Next(game, P1); Next(game, P0); Survive(game, it); Is(game, "6/6", PT(game, land));
    }

    [Fact]
    public void Enduring_Courage_paid_for_Betrayers_Bargain_comes_back()
    {
        var game = Start(new Do("Foe", picks: "Enduring Courage", says: "sacrifice")); var foe = Put(game, Creature("Foe", 5, 5), P1); var it = Enter(game, "Enduring Courage"); Cast(game, "Betrayer's Bargain", each: 1); Is(game, "Exile Battlefield Enchantment/", $"{In(game, foe)} {In(game, it)} {Types(game, it)}");
    }

    [Fact]
    public void The_infections_death_is_an_exile_after_the_bargain()
    {
        var game = Start(new Do("Big|P1", says: "pay")); var big = Put(game, Creature("Big", 9, 9), P1); Cast(game, "Sporogenic Infection"); Cast(game, "Betrayer's Bargain"); Is(game, "Exile", $"{In(game, big)}");
    }

    [Fact]
    public void Fear_of_Burning_Alive_ignores_burnt_creatures()
    {
        var game = Start(new Do("Big")); Delirium(game); var big = Put(game, Creature("Big", 9, 9), P1); Put(game, "Fear of Burning Alive"); Settle(game); Is(game, "4", $"{Hurt(game, big)}"); Cast(game, "Glassworks // Shattered Yard"); Is(game, "8 16", $"{Hurt(game, big)} {Life(game, P1)}");
    }

    [Fact]
    public void Cathartic_Parting_can_cost_me_delirium()
    {
        var game = Start(new Do("Foe Room|Dead Bear|Dead Rock|Swamp|Dead Trick")); Delirium(game); var it = Enter(game, "Wildfire Wickerfolk"); var room = Put(game, "Meat Locker // Drowned Diner", P1); Agent(game, P0).Wants = "Meat Locker // Drowned Diner|Dead Bear|Dead Rock|Swamp|Dead Trick"; Is(game, "4/3", PT(game, it));
        Cast(game, "Cathartic Parting"); Is(game, "Library 3/2 1", $"{In(game, room)} {PT(game, it)} {game.State.Player(P0).Graveyard.Count}");
    }

    [Fact]
    public void A_stolen_hidden_creature_sacrificed_goes_home_without_a_word()
    {
        var game = Start(new Do("Bashful Beastie", picks: "Bashful Beastie")); var it = ManifestedBy(game, "Bashful Beastie", P1); Cast(game, "Vengeful Possession"); Agent(game, P0).Wants = "Foe"; Put(game, Creature("Foe"), P1); Cast(game, "Final Vengeance");
        Is(game, "True 0", $"{game.State.Player(P1).Graveyard.Contains(it)} {FaceDown(game).Count + FaceDown(game, P1).Count}");
    }

    [Fact]
    public void A_silenced_creature_cast_again_has_its_voice()
    {
        var game = Start(new Do("Fear of Falling")); var it = Enter(game, "Fear of Falling"); var aura = Cast(game, "Unable to Scream"); Cast(game, "Unnerving Grasp"); Is(game, "Hand,Graveyard", Zones(game, it, aura)); Mana(game); CastIt(game, it); Is(game, "4/4 True", $"{PT(game, it)} {Has(game, it, "Flying")}");
    }

    [Fact]
    public void Sheltered_by_Ghosts_back_from_exile_shelters_a_creature_anew()
    {
        var game = Start(new Do("Sheltered by Ghosts"), new Do("Host|Held")); var host = Put(game, Creature("Host"), P1); var held = Put(game, Creature("Held"), P0); Next(game, P1);
        var aura = Cast(game, "Sheltered by Ghosts", P1); Assert.Equal(Zone.Exile, In(game, held)); Next(game, P0);
        var screen = Cast(game, "Trapped in the Screen"); Is(game, "Exile,Battlefield 2/2", $"{Zones(game, aura, held)} {PT(game, host)}");
        Agent(game, P1).Wants = "Host|Held"; Dies(game, screen); Is(game, "Battlefield,Exile 3/2 True", $"{Zones(game, aura, held)} {PT(game, host)} {It(game, aura).AttachedTo == host}");
    }

    [Fact]
    public void Twitching_Doll_twitches_when_the_payment_taps_it()
    {
        var game = Start(); var it = Enter(game, "Twitching Doll"); Put(game, "Forest"); var bear = Put(game, Bear, P0, Zone.Hand); Settle(game); CastIt(game, bear); Is(game, "Battlefield True 1", $"{In(game, bear)} {It(game, it).Tapped} {Counters(game, it, "nest")}");
    }

    [Fact]
    public void Inquisitive_Glimmer_cheapens_impending_and_an_additional_cost_spell()
    {
        var game = Start(); var lord = Put(game, "Overlord of the Floodpits", zone: Zone.Hand); var fear = Put(game, "Fear of Isolation", zone: Zone.Hand); Assert.False(CanPay(game, lord, 2, Color.Blue)); Put(game, "Forest"); Assert.False(CanPay(game, fear, 0, Color.Blue));
        Enter(game, "Inquisitive Glimmer"); Is(game, "True False True", $"{CanPay(game, lord, 2, Color.Blue)} {CanPay(game, lord, 1, Color.Blue)} {CanPay(game, fear, 1, Color.Blue)}");
    }

    [Fact]
    public void Seized_from_Slumber_cares_only_as_it_is_cast()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); var it = Put(game, "Seized from Slumber", zone: Zone.Hand); Assert.False(CanPay(game, it, 2, Color.White));
        game.Emit(new Tapped(foe)); Assert.True(CanPay(game, it, 2, Color.White)); CastIt(game, it, settle: false); game.Emit(new Untapped(foe)); Settle(game); Is(game, "Graveyard", $"{In(game, foe)}");
    }

    [Fact]
    public void Unable_to_Scream_dries_up_an_animated_land()
    {
        var game = Start(new Do("Forest")); var it = Enter(game, "Rootwise Survivor"); var land = Put(game, "Forest"); Survive(game, it); game.Emit(new Attached(Put(game, "Unable to Scream", P1), land)); Settle(game);
        Only(game, 0); var spell = Put(game, Creature("Elf", cost: "{G}"), P0, Zone.Hand); game.Emit(new StepBegan(Step.Main2, P0)); game.Emit(new PriorityGiven(P0));
        Is(game, "3/5 False Artifact Creature Land", $"{PT(game, land)} {game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell)} {Types(game, land).Split('/')[0]}");
    }

    [Fact]
    public void Unable_to_Scream_frees_a_creature_from_its_own_ban()
    {
        var me = new Do("Patchwork Beastie", home: true); var game = Start(me); Enter(game, "Patchwork Beastie"); Assert.Equal("", Offered(game, me)); Begin(game, Step.Main1); Cast(game, "Unable to Scream"); Assert.Equal("Patchwork Beastie>P1", Offered(game, me));
        me = new Do("Beast"); game = Start(me); var toby = Enter(game, "Toby, Beastie Befriender"); game.Emit(new Tapped(toby)); Cast(game, "Unable to Scream"); game.Emit(new SummoningSicknessCleared(P0)); Is(game, "Beast>P1", Declared(game));
    }

    [Fact]
    public void A_scare_stays_when_the_card_turns_up()
    {
        var game = Start(new Do("Bashful Beastie")); var it = ManifestedBy(game, "Bashful Beastie", P0); Cast(game, "Jump Scare"); Is(game, "4/4 True Creature Enchantment/Horror", $"{PT(game, it)} {Has(game, it, "Flying")} {Types(game, it)}");
        Up(game, it); Is(game, "7/6 True Creature Enchantment/Beast Horror", $"{PT(game, it)} {Has(game, it, "Flying")} {Types(game, it)}");
    }

    [Fact]
    public void Two_cards_for_a_percussionist_in_the_Fractured_Realm()
    {
        var game = Start(new Do(few: true)); Opened(game, "Mirror Room // Fractured Realm"); var it = Enter(game, "Clockwork Percussionist"); var two = Tops(game, P0, Named("Forest"), Named("Murder")); Put(game, Bear, P1); Dies(game, it);
        Is(game, "Exile,Exile True True", $"{Zones(game, [.. two])} {CanCast(game, two[0])} {CanCast(game, two[1])}");
    }

    [Fact]
    public void Arabella_gone_still_counts_the_others()
    {
        var game = Start(null, new Do("Arabella, Abandoned Doll")); var it = Enter(game, "Arabella, Abandoned Doll"); Put(game, Bear, P0); Put(game, Creature("Big", 3, 3), P0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0)); game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1)))); game.CheckStateAndTriggers(); Assert.Single(game.State.Stack);
        Cast(game, "Murder", P1); Is(game, "Graveyard 19 21", $"{In(game, it)} {Life(game, P1)} {Life(game)}");
    }

    [Fact]
    public void Lifelink_comes_with_the_damage_that_would_kill()
    {
        var game = Start(); Next(game, P1); var it = Enter(game, "Osseous Sticktwister"); ObjectId a = Put(game, Bear, P1), b = Put(game, Bear, P1); game.Emit(new LifeChanged(P0, -18, "test"));
        Attack(game, a, b); Block(game, (it, a)); Fight(game); Is(game, "2 False", $"{Life(game)} {game.State.Over}");
    }

    [Fact]
    public void Damage_and_the_scare_end_together()
    {
        var game = Start(new Do("Host")); var host = Put(game, Creature("Host"), P0); Cast(game, "Jump Scare"); Hit(game, Put(game, Bear, P1), host, 3); Next(game, P1); Is(game, "Battlefield 2/2", $"{In(game, host)} {PT(game, host)}");
    }

    [Fact]
    public void Vile_Mutilator_sets_off_what_it_takes()
    {
        var game = Start(new Do(picks: "Snack"), new Do(no: "sacrifice")); Put(game, Creature("Snack"), P0); var mirth = Enter(game, "Disturbing Mirth", P1); Cast(game, "Vile Mutilator"); Is(game, "Graveyard 1 0", $"{In(game, mirth)} {FaceDown(game, P1).Count} {FaceDown(game).Count}");
        game = Start(new Do(picks: "Snack")); Put(game, Creature("Snack"), P0); var dog = Enter(game, "Enduring Courage", P1); var bear = Put(game, Bear, P1); Cast(game, "Vile Mutilator"); Is(game, "Battlefield,Graveyard Enchantment/", $"{Zones(game, dog, bear)} {Types(game, dog)}");
    }

    [Fact]
    public void Hidden_this_turn_it_attacks_only_if_it_turns_up_hasty()
    {
        var me = new Do("Clockwork Percussionist", home: true); var game = Start(me); var it = Top(game, "Clockwork Percussionist"); Cast(game, "Manifest Dread"); Assert.True(It(game, it).FaceDown); Assert.Equal("", Offered(game, me));
        Begin(game, Step.Main1); Up(game, it); Is(game, "Clockwork Percussionist>P1", Offered(game, me));
    }

    [Fact]
    public void The_opponent_turns_its_own_up_in_my_turn()
    {
        var game = Start(); var it = ManifestedBy(game, "Bashful Beastie", P1); Mana(game, 4, P1); Mana(game); game.Emit(new StepBegan(Step.DeclareBlockers, P0)); Mana(game, 4, P1); game.Emit(new PriorityGiven(P0)); Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        game.Emit(new PriorityGiven(P1)); Assert.Single(game.LegalActions(P1).OfType<TurnFaceUp>());
    }

    [Fact]
    public void Kaito_bitten_by_a_lifelinker_in_its_turn()
    {
        var game = Start(); var kaito = Enter(game, "Kaito, Bane of Nightmares"); Next(game, P1); var it = Enter(game, "Osseous Sticktwister", P1); Charge(game, (it, TargetRef.Of(kaito))); Fight(game); Is(game, "2 22 20", $"{Counters(game, kaito, "loyalty")} {Life(game, P1)} {Life(game)}");
    }

    [Fact]
    public void Osseous_Sticktwister_gone_still_drains()
    {
        var game = Start(null, new Do("Osseous Sticktwister", yes: false, few: true)); Delirium(game); var it = Enter(game, "Osseous Sticktwister"); Starts(game, Step.End); Assert.Single(game.State.Stack); Cast(game, "Murder", P1); Is(game, "Graveyard 18 22", $"{In(game, it)} {Life(game, P1)} {Life(game)}");
    }

    [Theory]
    [InlineData(true, "Battlefield 1")]
    [InlineData(false, "Graveyard 0")]
    public void Dont_Make_a_Sound_lets_its_own_caster_surveil(bool pay, string then)
    {
        var game = Start(new Do(yes: pay)); var it = Cast(game, Bear, settle: false); Cast(game, "Don't Make a Sound", P1); Settle(game); Is(game, then, $"{In(game, it)} {Agent(game, P1).Asked.Count(x => x.Contains("urveil"))}"); Assert.DoesNotContain(Agent(game, P0).Asked, x => x.Contains("urveil"));
    }

    [Theory]
    [InlineData(false, "Library")]
    [InlineData(true, "Exile")]
    public void Impossible_Inferno_isnt_in_the_graveyard_while_it_burns(bool instant, string where)
    {
        var game = Start(new Do("Foe")); Put(game, Creature("Foe", 9, 9), P1); Dead(game, "Forest"); Put(game, Bear, P0, Zone.Graveyard); Dead(game, "Glimmerlight"); if (instant) Dead(game, "Murder"); var top = Top(game, "Swamp"); Cast(game, "Impossible Inferno"); Is(game, where, $"{In(game, top)}");
    }

    [Fact]
    public void Glassworks_doesnt_aim_at_what_I_stole()
    {
        var game = Start(new Do("Stolen")); var it = Put(game, Creature("Stolen", 9, 9), P1); var other = Put(game, Creature("Other", 9, 9), P1); Cast(game, "Vengeful Possession"); Cast(game, "Glassworks // Shattered Yard"); Is(game, "0 4", $"{Hurt(game, it)} {Hurt(game, other)}");
    }

    [Fact]
    public void Ghostly_Dancers_with_nothing_to_do_and_with_a_choice()
    {
        var game = Start(); Enter(game, "Ghostly Dancers"); Is(game, "0 0", $"{Hand(game)} {Tokens(game).Count}");
        game = Start(new Do(says: "return")); var room = Cast(game, "Derelict Attic // Widow's Walk"); var fear = Dead(game, Plain); Enter(game, "Ghostly Dancers"); Mana(game); Is(game, "Hand back", $"{In(game, fear)} {DoorsFor(game, room)}");
    }

    [Fact]
    public void Silenced_a_vigilant_attacker_taps_and_surveils_nothing()
    {
        var game = Start(new Do(Plain)); var it = Enter(game, Plain); Cast(game, "Unable to Scream"); Agent(game, P0).Asked.Clear(); Attack(game, it); Is(game, "True 0", $"{It(game, it).Tapped} {Agent(game, P0).Asked.Count}");
    }

    // Siblings of what was wrong.

    [Theory]
    [InlineData("Returned Phalanx")]
    [InlineData("Mobile Fort")]
    public void A_defender_let_loose_is_let_loose_for_the_turn(string name)
    {
        var me = new Do(home: true); var game = Start(me); var it = Enter(game, name); game.Emit(new SummoningSicknessCleared(P0)); Assert.Equal("", Offered(game, me)); Begin(game, Step.Main1);
        Use(game, it); Is(game, $"{name}>P1", Offered(game, me)); Next(game, P1); Next(game, P0); Is(game, "", Offered(game, me));
    }

    [Fact]
    public void Assault_Formation_lets_a_defender_loose_for_the_turn()
    {
        var me = new Do("Returned Phalanx", home: true); var game = Start(me); Enter(game, "Returned Phalanx"); var it = Enter(game, "Assault Formation"); Use(game, it, "defender");
        Is(game, "Returned Phalanx>P1", Offered(game, me)); Next(game, P1); Next(game, P0); Is(game, "", Offered(game, me));
    }

    [Fact]
    public void Nivix_Cyclops_calms_down()
    {
        var me = new Do(home: true); var game = Start(me); var it = Enter(game, "Nivix Cyclops");
        Put(game, Bear, P1); Cast(game, "Murder"); Is(game, "4/4 Nivix Cyclops>P1", $"{PT(game, it)} {Offered(game, me)}"); Next(game, P1); Next(game, P0); Is(game, "1/4 ", $"{PT(game, it)} {Offered(game, me)}");
    }

    [Fact]
    public void A_ninja_takes_the_place_of_a_first_striker_that_has_struck()
    {
        var game = Start(new Do("Quick")); var it = Put(game, Creature("Quick") with { Keywords = ["FirstStrike"] }, P0); var ninja = Put(game, "Ninja of the Deep Hours", zone: Zone.Hand);
        Attack(game, it); Block(game); game.Emit(new StepBegan(Step.CombatDamage, P0)); typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [true]); Settle(game); Is(game, "18", $"{Life(game, P1)}");
        var held = Hand(game); Use(game, ninja); typeof(Game).GetMethod("CombatDamage", Hidden).Invoke(game, [true, false]); Settle(game); Is(game, "Hand,Battlefield 16 1", $"{Zones(game, it, ninja)} {Life(game, P1)} {Hand(game) - held}");
        Next(game, P1); game.Emit(new PriorityGiven(P0)); Assert.Empty(Abilities(game, Put(game, "Ninja of the Deep Hours", zone: Zone.Hand)));
    }

    [Theory]
    [InlineData("Other", "Battlefield Other")]
    [InlineData("none", "Exile nothing")]
    public void An_aura_back_from_under_a_Banishing_Light_goes_where_its_owner_says(string left, string then)
    {
        var game = Start(new Do("Pacifism"), new Do("Mine|Other")); var mine = Put(game, Creature("Mine"), P0); if (left == "Other") Put(game, Creature("Other"), P0); Next(game, P1); var aura = Cast(game, "Pacifism", P1); Next(game, P0);
        Assert.Equal(mine, It(game, aura).AttachedTo); var light = Cast(game, "Banishing Light"); Assert.Equal(Zone.Exile, In(game, aura)); if (left == "none") game.MoveToZone(mine, Zone.Hand); Agent(game, P1).Wants = "Other"; Dies(game, light);
        Is(game, then, $"{In(game, aura)} {(It(game, aura) is { Zone: Zone.Battlefield, AttachedTo: { } on } ? It(game, on).Card.Name : "nothing")}");
    }

    [Fact]
    public void Banisher_Priest_gives_no_instant_back_that_was_hidden()
    {
        var game = Start(new Do("Murder")); var it = ManifestedBy(game, "Murder", P1); var priest = Enter(game, "Banisher Priest"); Assert.Equal(Zone.Exile, In(game, it)); Dies(game, priest); Is(game, "Exile", $"{In(game, it)}");
    }

    [Theory]
    [InlineData(4, 0, "Battlefield,Graveyard 20 1")]
    [InlineData(4, 3, "Graveyard,Battlefield 20 1")]
    [InlineData(7, 0, "Graveyard,Graveyard 19 0")]
    public void A_trampler_divides_only_what_is_too_little(int power, int first, string then)
    {
        var game = Start(new Do(number: first)); var it = Put(game, Creature("Ram", power, 9) with { Keywords = ["Trample"] }, P0); ObjectId a = Put(game, Creature("One", 1, 3), P1), b = Put(game, Creature("Two", 1, 3), P1);
        Attack(game, it); Block(game, (a, it), (b, it)); Fight(game); var asked = Agent(game, P0).Asked.Count(x => x.StartsWith("Divide Ram's 4 damage")); Is(game, then, $"{Zones(game, a, b)} {Life(game, P1)} {asked}");
    }

    [Theory]
    [InlineData(3, 1, 4, 3, 3, false, "Battlefield,Graveyard")]
    [InlineData(4, 1, 4, 3, 3, false, "Battlefield,Graveyard")]
    [InlineData(4, 2, 4, 1, 3, false, "Graveyard,Battlefield")]
    [InlineData(3, 2, 2, 2, 2, false, "Graveyard,Battlefield")]
    [InlineData(3, 5, 3, 1, 3, true, "Battlefield,Graveyard")]
    [InlineData(2, 1, 4, 3, 3, false, "Battlefield,Battlefield")]
    public void Divided_without_an_opinion_the_damage_kills_what_is_worth_most(int power, int firstPower, int firstToughness, int secondPower, int secondToughness, bool firstLasts, string then)
    {
        var game = Start(); var it = Put(game, Creature("Ram", power, 9), P0);
        var first = Creature("One", firstPower, firstToughness);
        ObjectId a = Put(game, firstLasts ? first with { Keywords = ["Indestructible"] } : first, P1), b = Put(game, Creature("Two", secondPower, secondToughness), P1);
        Attack(game, it); Block(game, (a, it), (b, it)); Fight(game); Is(game, then, Zones(game, a, b));
    }

    [Fact]
    public void A_blocker_of_two_chooses_which_it_kills()
    {
        var game = Start(null, new Do(number: 0)); var avatar = Enter(game, "Avatar of Hope", P1); ObjectId a = Put(game, Creature("One", 1, 4), P0), b = Put(game, Creature("Two", 1, 4), P0);
        Attack(game, a, b); Block(game, (avatar, a), (avatar, b)); Fight(game); Is(game, "Battlefield,Graveyard", Zones(game, a, b));
    }

    // One question for the whole division, and only an answer that is a division of the damage is taken: any other is as suggested
    // (3 to the 3/3, worth most of the three; the rest to the first).
    [Theory]
    [InlineData(new[] { 2, 2, 1 }, "2 2 1")]
    [InlineData(new[] { 0, 0, 5 }, "0 0 5")]
    [InlineData(new[] { 1, 4, 0 }, "1 4 0")]
    [InlineData(new[] { 2, 2, 2 }, "2 0 3")]
    [InlineData(new[] { 1, 1, 1 }, "2 0 3")]
    [InlineData(new[] { 6, 0, -1 }, "2 0 3")]
    [InlineData(new[] { int.MaxValue, int.MaxValue, 7 }, "2 0 3")]
    [InlineData(new[] { 5 }, "2 0 3")]
    [InlineData(null, "2 0 3")]
    public void The_whole_division_is_one_answer(int[] amounts, string then)
    {
        var me = new Do(divides: amounts); var game = Start(me);
        var it = Put(game, Creature("Ram", 5, 9), P0); var all = new[] { (1, 4), (1, 4), (3, 3) }.Select((x, i) => Put(game, Creature("B" + i, x.Item1, x.Item2), P1)).ToArray();
        Attack(game, it); Block(game, [.. all.Select(x => (x, it))]); Fight(game);
        var asked = Assert.Single(me.Divisions); Is(game, $"5 4 4 3 {it}", $"{asked.Total} {string.Join(" ", asked.Among.Select(x => x.Lethal))} {asked.From}");
        Is(game, then, string.Join(" ", all.Select(x => game.Log.OfType<DamageDealt>().Where(d => d.Source == it && d.Target.Object == x).Sum(d => d.Amount))));
    }

    [Fact]
    public void Deathtouch_kills_as_many_as_it_has_damage_for()
    {
        var game = Start(new Do(number: 1)); var it = Enter(game, "Flesh Burrower"); var all = Enumerable.Range(0, 3).Select(x => Put(game, Creature("Wall " + x, 0, 5), P1)).ToArray();
        Attack(game, it); Block(game, [.. all.Select(x => (x, it))]); Fight(game); Is(game, "Graveyard,Graveyard,Battlefield", Zones(game, all));
    }

    /// <summary>A whole turn as the engine takes it.</summary>
    static void Turn(Game game, PlayerId player) => game.PlayTurn(player);

    [Fact]
    public void A_whole_turn_with_a_survivor()
    {
        var game = Start(new Do(few: true)); var it = Enter(game, "Glimmer Seeker"); Turn(game, P1); Turn(game, P0); Is(game, "17 1 True", $"{Life(game, P1)} {On(game, "Glimmer")} {It(game, it).Tapped}");
        Turn(game, P1); var held = Hand(game); Turn(game, P0); Is(game, $"13 1 {held + 2}", $"{Life(game, P1)} {On(game, "Glimmer")} {Hand(game)}");
    }

    [Fact]
    public void An_impending_Overlord_over_whole_turns()
    {
        var game = Start(new Do(few: true)); Bare(game, P0); foreach (var x in Enumerable.Range(0, 30)) Put(game, "Forest", zone: Zone.Library); var lord = Pending(game, "Overlord of the Floodpits", P0); Is(game, "4", $"{Counters(game, lord, "time")}"); Begin(game, Step.End); Is(game, "3", $"{Counters(game, lord, "time")}");
        for (var i = 2; i >= 0; i--) { Turn(game, P1); Turn(game, P0); Is(game, $"{i} {i == 0} 20", $"{Counters(game, lord, "time")} {Now(game, lord).IsCreature} {Life(game, P1)}"); }
        Turn(game, P1); Turn(game, P0); Is(game, "15", $"{Life(game, P1)}");
    }

    [Fact]
    public void Two_whenever_you_attack_abilities_aim_apart()
    {
        var game = Start(new Do("Runner|Most Valuable Slayer")); BackOpen(game, "Surgical Suite // Hospital Room"); var slayer = Enter(game, "Most Valuable Slayer"); var it = Put(game, Creature("Runner"), P0); Attack(game, slayer, it); Is(game, "4/3 True 2/4", $"{PT(game, it)} {Has(game, it, "FirstStrike")} {PT(game, slayer)}");
    }

    [Fact]
    public void An_infection_without_its_host_is_gone()
    {
        var game = Start(new Do("Host|P1")); var host = Put(game, Creature("Host"), P1); var aura = Cast(game, "Sporogenic Infection"); game.MoveToZone(host, Zone.Hand); Settle(game); Is(game, "Graveyard", $"{In(game, aura)}"); Assert.Contains(aura, game.State.Player(P0).Graveyard);
    }

    [Fact]
    public void An_animated_land_is_stolen_goes_back_and_comes_down_plain()
    {
        var game = Start(new Do("Forest"), new Do("Forest")); var land = Put(game, "Forest", P1); Next(game, P1); var it = Enter(game, "Rootwise Survivor", P1); game.Emit(new Tapped(it)); Begin(game, Step.Main2, P1); Is(game, "3/3", PT(game, land)); Next(game, P0);
        Cast(game, "Vengeful Possession"); Tap(game, land); Next(game, P1); Is(game, "3/3 P1 True", $"{PT(game, land)} P{It(game, land).Controller.Value} {Now(game, land).IsCreature}");
        Next(game, P0); Cast(game, "Bottomless Pool // Locker Room"); Is(game, "Hand", $"{In(game, land)}"); game.MoveToZone(land, Zone.Battlefield, P1); Settle(game); Is(game, "False 0", $"{Now(game, land).IsCreature} {Counters(game, land)}");
    }

    [Fact]
    public void Stuns_add_up()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); Enter(game, "Floodpits Drowner"); var kaito = Enter(game, "Kaito, Bane of Nightmares"); Use(game, kaito, "stun"); Is(game, "3", $"{Counters(game, foe, "stun")}");
        for (var i = 2; i >= 0; i--) { Wakes(game, P1); Is(game, $"{i} True", $"{Counters(game, foe, "stun")} {It(game, foe).Tapped}"); Next(game, P0); } Wakes(game, P1); Is(game, "False", $"{It(game, foe).Tapped}");
    }

    [Fact]
    public void The_equipment_of_an_exiled_creature_stays()
    {
        var game = Start(null, new Do("Host")); var host = Put(game, Creature("Host"), P0); var lamp = Enter(game, "Glimmerlight"); game.Emit(new Attached(lamp, host)); Settle(game); Is(game, "3/3", PT(game, host)); Enter(game, "Trapped in the Screen", P1); Is(game, "Exile,Battlefield True", $"{Zones(game, host, lamp)} {It(game, lamp).AttachedTo is null}");
    }

    [Fact]
    public void Stunned_face_down_it_is_stunned_face_up()
    {
        var game = Start(new Do("Bashful Beastie")); var it = ManifestedBy(game, "Bashful Beastie", P0); Cast(game, "Meat Locker // Drowned Diner"); Up(game, it); Is(game, "True 2 5/4", $"{It(game, it).Tapped} {Counters(game, it, "stun")} {PT(game, it)}");
    }

    [Fact]
    public void What_comes_back_face_up_is_no_face_down_permanent_entering()
    {
        var game = Start(null, new Do("Wary Watchdog")); Put(game, "Threats Around Every Corner"); Settle(game); int Lands() => game.State.Battlefield.Count(x => !x.FaceDown && x.Card.IsLand); var it = ManifestedBy(game, "Wary Watchdog", P0); Assert.Equal(2, Lands());
        var screen = Enter(game, "Trapped in the Screen", P1); Dies(game, screen); Is(game, "Battlefield False 2", $"{In(game, it)} {It(game, it).FaceDown} {Lands()}");
    }

    [Fact]
    public void Say_Its_Name_takes_a_land_it_milled()
    {
        var game = Start(new Do("Swamp")); var three = Tops(game, P0, Named("Murder"), Named("Swamp"), Named("Murder")); Cast(game, "Say Its Name"); Is(game, "Graveyard,Hand,Graveyard", Zones(game, [.. three]));
    }

    [Fact]
    public void Delirium_comes_as_the_card_lands()
    {
        var game = Start(new Do("Murder")); Enter(game, "The Swarmweaver"); Put(game, Bear, P0, Zone.Graveyard); Dead(game, "Forest"); Dead(game, "Glimmerlight"); var bug = Tokens(game)[0].Id; Is(game, "1/1", PT(game, bug)); Top(game, "Murder"); Enter(game, "Broodspinner"); Is(game, "2/2 True", $"{PT(game, bug)} {Has(game, bug, "Deathtouch")}");
        var foe = new Do(); game = Start(new Do("Murder"), foe); Enter(game, "The Swarmweaver"); Put(game, Bear, P0, Zone.Graveyard); Dead(game, "Forest"); Dead(game, "Glimmerlight"); Put(game, "Murder", zone: Zone.Library); var loner = Enter(game, "Cynical Loner"); Enter(game, "Tunnel Surveyor", P1);
        Attack(game, loner); Is(game, "Tunnel Surveyor>Cynical Loner", Offered(game, foe, true)); Begin(game, Step.Main2); Is(game, "2/2 1", $"{PT(game, Tokens(game)[0].Id)} {game.State.Player(P0).Graveyard.Count(x => It(game, x).Card.Name == "Murder")}");
    }

    [Fact]
    public void Conductive_Machete_arms_what_it_hides()
    {
        var game = Start(new Do("Bashful Beastie")); var it = Top(game, "Bashful Beastie"); Cast(game, "Conductive Machete"); Is(game, "4/3", PT(game, it)); Dies(game, it); Is(game, "1", $"{On(game, "Conductive Machete")}");
    }

    [Fact]
    public void The_Rescue_foils_a_trigger_on_the_stack()
    {
        var game = Start(new Do("Mine"), new Do("Mine")); var mine = Put(game, Creature("Mine"), P0); Next(game, P1); Put(game, "Fear of Immobility", P1); game.CheckStateAndTriggers(); Assert.Single(game.State.Stack); Cast(game, "Shardmage's Rescue"); Is(game, "False 0 3/3", $"{It(game, mine).Tapped} {Counters(game, mine, "stun")} {PT(game, mine)}");
    }

    [Fact]
    public void Get_Out_leaves_the_Ghosts_nothing_to_exile()
    {
        var game = Start(new Do(Plain, says: "return"), new Do("Host|" + Plain)); Put(game, Creature("Host"), P1); var it = Enter(game, Plain); Next(game, P1); var aura = Cast(game, "Sheltered by Ghosts", P1, settle: false); Step1(game); Assert.Single(game.State.Stack); Cast(game, "Get Out"); Is(game, "Hand,Battlefield", Zones(game, it, aura)); Dies(game, aura); Is(game, "Hand", $"{In(game, it)}");
    }

    [Fact]
    public void A_grounded_creature_can_be_scared_into_the_air()
    {
        var game = Start(new Do("Kite"), new Do("Kite")); var it = Enter(game, "Fear of Falling"); var kite = Put(game, Creature("Kite", 3, 3) with { Keywords = ["Flying"] }, P1); Attack(game, it); Is(game, "False", $"{Has(game, kite, "Flying")}"); Cast(game, "Jump Scare", P1); Is(game, "3/5 True", $"{PT(game, kite)} {Has(game, kite, "Flying")}");
        Next(game, P1); Is(game, "1/3 False", $"{PT(game, kite)} {Has(game, kite, "Flying")}");
    }

    [Fact]
    public void Arabella_leads_the_mayhem()
    {
        var game = Start(); var it = Enter(game, "Arabella, Abandoned Doll"); Cast(game, "Midnight Mayhem"); Attack(game, [it, .. Tokens(game).Select(x => x.Id)]); Is(game, "16 24", $"{Life(game, P1)} {Life(game)}"); Fight(game); Is(game, "12 27", $"{Life(game, P1)} {Life(game)}");
    }

    [Fact]
    public void A_token_trapped_never_returns()
    {
        var game = Start(new Do("Glimmer")); Enter(game, "Tunnel Surveyor", P1); var screen = Enter(game, "Trapped in the Screen"); Is(game, "0", $"{On(game, "Glimmer", P1)}"); Dies(game, screen); Is(game, "0", $"{On(game, "Glimmer", P1)}");
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "Patchwork Beastie>Runner")]
    public void Patchwork_Beastie_blocks_by_its_own_controllers_graveyard(bool theirs, string then)
    {
        var foe = new Do(); var game = Start(null, foe); Delirium(game, theirs ? P1 : P0); Enter(game, "Patchwork Beastie", P1); var it = Put(game, Creature("Runner"), P0); Attack(game, it); Is(game, then, Offered(game, foe, true));
    }

    [Fact]
    public void Insidious_Fungus_answers_Murder_by_freeing_a_friend()
    {
        var game = Start(new Do("Trapped in the Screen", says: "enchantment"), new Do("Mine")); var mine = Put(game, Creature("Mine"), P0); var it = Enter(game, "Insidious Fungus"); var screen = Enter(game, "Trapped in the Screen", P1); Agent(game, P1).Wants = "Insidious Fungus"; Assert.Equal(Zone.Exile, In(game, mine));
        Cast(game, "Murder", P1, settle: false); Use(game, it, "sacrifice"); Is(game, "Graveyard,Graveyard,Battlefield", Zones(game, it, screen, mine));
    }

    [Fact]
    public void A_trade_turned_inside_out()
    {
        var game = Start(new Do("Runner")); var it = Put(game, Creature("Runner"), P0); var wall = Put(game, Creature("Wall", 2, 5), P1); Attack(game, it); Block(game, (wall, it)); Cast(game, "Turn Inside Out"); Fight(game); Is(game, "Graveyard,Graveyard 1", $"{Zones(game, it, wall)} {FaceDown(game).Count}");
    }

    [Fact]
    public void The_last_tooth_wins_the_game()
    {
        var game = Start(new Do("P1")); var it = Enter(game, "Fear of Lost Teeth"); var wall = Put(game, Bear, P1); game.Emit(new LifeChanged(P1, -19, "test")); Attack(game, it); Block(game, (wall, it)); Fight(game); Is(game, "True 21", $"{game.State.Over} {Life(game)}");
    }
}
