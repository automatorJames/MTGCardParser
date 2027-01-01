using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests;

/// <summary>
/// What the plays of single cards share: a game with empty hands, player 0 in the main phase of the first turn, and short words for putting
/// cards somewhere, casting them, using them and reading what came of it. A test class of plays derives from it.
/// </summary>
public abstract class CardPlay
{
    protected static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the option with <paramref name="says"/>; else takes the most, theirs first.
    /// </summary>
    protected sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        /// <summary>What attacks and what blocks in a <see cref="Fight"/>; the engine refuses what isn't legal.</summary>
        public ObjectId[] Attacking;
        public (ObjectId Blocker, ObjectId Attacker)[] Blocking;

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = wants.Split('|').ToList();
                    var named = targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).ToList();
                    if (named.Count > 0 || few && targets.Min == 0)
                        return DecisionResponse.Of(named.Take(targets.Max));
                    // (The members of a band: as proposed, or none.)
                    if (targets.Suggested is { } proposed)
                        return DecisionResponse.Of(yes && (no is null || !targets.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)) ? proposed : []);
                    return DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(few ? Math.Max(targets.Min, 1) : targets.Max));
                case YesNo asked:
                    return new DecisionResponse(Yes: yes && (no is null || !asked.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)));
                case ChooseNumber n:
                    return new DecisionResponse(Number: Math.Clamp(number ?? n.Max, n.Min, n.Max));
                case ChooseOne one:
                    return DecisionResponse.Choose(Math.Max(0, says is null ? 0 : one.Options.FindIndex(x => x.Contains(says, StringComparison.OrdinalIgnoreCase))));
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(Attacking is null ? attackers.Candidates : attackers.Candidates.Where(Attacking.Contains));
                case ChooseBlockers blockers when Blocking is not null:
                    return new DecisionResponse(Blocks: [.. blockers.LegalBlocks.Where(Blocking.Contains)]);
                default:
                    return _rest.Decide(state, decision);
            }
        }
    }

    protected static CardDefinition Creature(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Cards.Vanilla(name, cost, power, toughness, type);

    protected static CardDefinition Thing(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    protected static CardDefinition Bear => Creature("Test Bear");

    protected static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    protected static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    protected static ObjectId Put(Game game, string name, PlayerId? owner = null, Zone zone = Zone.Battlefield) => Put(game, Named(name), owner ?? P0, zone);

    protected static ObjectId Enter(Game game, string name, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        Settle(game);
        return id;
    }

    protected static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        IDecisionMaker[] agents = [first ?? new Do(), second ?? new Do()];
        var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], InternalNames.File is null ? agents : [.. agents.Select(x => new InternalNames(x))], seed: 1, handSize: 0, shuffle: false);
        _agents.Add(game, agents);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    protected static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>Resolves the top of the stack alone; what triggers waits on the stack.</summary>
    protected static void ResolveTop(Game game)
    {
        typeof(Game).GetMethod("ResolveTop", Hidden).Invoke(game, null);
        game.CheckStateAndTriggers();
    }

    protected static void Mana(Game game, int each = 4, PlayerId? who = null)
    {
        foreach (var color in Colors.All)
            game.Emit(new ManaAdded(who ?? P0, color, each));
    }

    protected static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        var offered = game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
        InternalNames.Note(game.State, source, "ability", offered.Select(x => x.Text));
        return offered;
    }

    protected static void Use(Game game, ObjectId source, string text = "", PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Settle(game);
    }

    /// <summary>Casts a card from the hand, with 20 mana (4 of each color) unless told how much.</summary>
    protected static ObjectId Cast(Game game, CardDefinition card, PlayerId? by = null, int each = 4, bool settle = true)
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

    protected static ObjectId Cast(Game game, string card, PlayerId? by = null, int each = 4, bool settle = true) => Cast(game, Named(card), by, each, settle);

    protected static ObjectId Top(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0, Zone.Library);
        game.Emit(new LibraryShuffled(of ?? P0, game.State.Player(of ?? P0).Library.Remove(id).Insert(0, id)));
        return id;
    }

    protected static ObjectId Top(Game game, string card, PlayerId? of = null) => Top(game, Named(card), of);

    protected static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    protected const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    protected static void Next(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Begin(game, step, player);
    }

    protected static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(player == P0 ? P1 : P0))));
        Settle(game);
    }

    protected static void Block(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        game.Emit(new StepBegan(Step.DeclareBlockers, game.State.ActivePlayer));
        game.Emit(new BlockersDeclared(game.State.ActivePlayer == P0 ? P1 : P0, [.. blocks]));
        Settle(game);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    protected static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    protected static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    protected static void Hit(Game game, ObjectId source, ObjectId to, int amount)
    {
        game.DealDamage(source, TargetRef.Of(to), amount, false);
        Settle(game);
    }

    protected static void Dies(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
    }

    protected static void Count(Game game, ObjectId id, string kind, int by)
    {
        game.Emit(new CountersChanged(id, kind, by));
        Settle(game);
    }

    protected static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    protected static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    protected static string PT(Game game, ObjectId id) => $"{Now(game, id).Power}/{Now(game, id).Toughness}";

    protected static bool Has(Game game, ObjectId id, string keyword) => Now(game, id).Keywords.Contains(keyword);

    protected static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    protected static string Zones(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x)));

    protected static int Hand(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Hand.Count;

    protected static int Life(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Life;

    protected static int Library(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Library.Count;

    protected static List<GameObject> Tokens(Game game, PlayerId? of = null) => game.State.Battlefield.Where(x => x.IsToken && x.Controller == (of ?? P0)).ToList();

    protected static int On(Game game, string name, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Card.Name == name && x.Controller == (of ?? P0));

    protected static bool CanCast(Game game, ObjectId card, PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>
    /// A combat of <see cref="GameState.ActivePlayer"/> run by the engine itself, from its beginning to its end: who may attack and block, evasion, first
    /// strike, damage and its triggers. Only what is legal happens, so assert who attacked or blocked where that is the question.
    /// </summary>
    protected static void Fight(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, attackers, blocks);
        // The turn does this as the next step begins: afterwards nothing is attacking any more.
        game.Emit(new CombatEnded());
    }

    /// <summary>One step of such a combat, for a play that does something between the steps.</summary>
    protected static void Combat(Game game, Step step, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var agent in _agents.GetValue(game, _ => []).OfType<Do>())
            (agent.Attacking, agent.Blocking) = (attackers, blocks);
        try
        {
            typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [step]);
        }
        catch (System.Reflection.TargetInvocationException e) when (e.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
        }
        Settle(game);
    }

    protected static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, IDecisionMaker[]> _agents = [];

    /// <summary>Empties the pool and puts just this mana in it.</summary>
    protected static void Pool(Game game, string mana, PlayerId? of = null)
    {
        var who = of ?? P0;
        game.Emit(new PoolEmptied(who));
        foreach (var symbol in Symbols(mana).Where(x => x != "T"))
            if (int.TryParse(symbol, out var generic))
                game.Emit(new ManaAdded(who, null, generic));
            else
                game.Emit(new ManaAdded(who, Colors.OfSymbol(symbol), 1));
    }

    protected static List<string> Symbols(string mana) => [.. mana.Split('{', '}').Where(x => x != "")];

    /// <summary>The cost with one mana less of each symbol, and with a colorless mana for each colored one.</summary>
    protected static IEnumerable<string> TooLittle(string mana)
    {
        var symbols = Symbols(mana).Where(x => x != "T").ToList();
        for (var i = 0; i < symbols.Count; i++)
        {
            var number = int.TryParse(symbols[i], out var generic);
            foreach (var instead in number ? [$"{{{generic - 1}}}"] : new[] { "", "{1}" })
                yield return string.Concat(symbols.Select((x, at) => at == i ? instead : $"{{{x}}}"));
        }
    }

    protected static bool Offered(Game game, ObjectId source, string mana = "", string text = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        return Abilities(game, source, by).Any(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Activates an ability with exactly the mana it costs, after seeing that less (or, for {T}, its source tapped) isn't enough.</summary>
    protected static void Pay(Game game, ObjectId source, string mana = "", string text = "", PlayerId? by = null, bool settle = true, bool x = false, int left = 0)
    {
        var who = by ?? P0;
        foreach (var less in x ? [] : TooLittle(mana))
            Assert.False(Offered(game, source, less, text, by), $"offered for {less}");
        if (mana.Contains("{T}"))
        {
            game.Emit(new Tapped(source));
            Assert.False(Offered(game, source, mana, text, by), "offered while tapped");
            game.Emit(new Untapped(source));
        }
        Assert.True(Offered(game, source, mana, text, by), "not offered");
        game.Take(Abilities(game, source, by).First(a => a.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), who);
        Assert.Equal(left, game.State.Player(who).Pool.Total);
        if (mana.Contains("{T}") && In(game, source) == Zone.Battlefield)
            Assert.True(game.State.Object(source).Tapped);
        if (settle)
            Settle(game);
    }

    protected static bool Castable(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell { Alternative: -1 } cast && cast.Card == card);
    }

    /// <summary>Casts a card from the hand for exactly its mana cost, or plays it as a land; a creature may then attack and use {T}.</summary>
    protected static ObjectId Play(Game game, string name, string mana, bool settle = true)
    {
        var card = Put(game, name, P0, Zone.Hand);
        foreach (var less in TooLittle(mana))
            Assert.False(Castable(game, card, less), $"castable for {less}");
        Assert.True(Castable(game, card, mana), "not castable");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    protected static ObjectId PlayLand(Game game, string name)
    {
        var card = Put(game, name, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == card), P0);
        Settle(game);
        return card;
    }

    protected static bool Tapped(Game game, ObjectId id) => game.State.Object(id).Tapped;

    /// <summary>"1/1 Blue Creature Illusion": what a permanent is.</summary>
    protected static string Looks(Game game, ObjectId id)
    {
        var now = Now(game, id);
        var colors = now.Colors.IsEmpty ? "Colorless" : string.Join(" ", now.Colors.OrderBy(x => x));
        return string.Join(" ", new[] { now.Types.Contains("Creature") ? PT(game, id) : "", colors, string.Join(" ", now.Types.OrderBy(x => x)), string.Join(" ", now.Subtypes.OrderBy(x => x)) }.Where(x => x != ""));
    }

    /// <summary>The colors of mana a permanent taps for, as symbols.</summary>
    protected static string TapsFor(Game game, ObjectId id)
    {
        var who = game.State.Object(id).Controller;
        game.TapsForManaByHand = [who];
        game.Emit(new Untapped(id));
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        var made = game.LegalActions(who).OfType<TapForMana>().Where(x => x.Source == id).Select(x => x.Color is { } color ? ManaCost.Symbol(color) : "C").Order();
        game.TapsForManaByHand = [];
        return string.Concat(made);
    }

    /// <summary>Not at instant speed: neither in an upkeep nor in the other player's turn, but in the main phase.</summary>
    protected static void OnlyAsASorcery(Game game, ObjectId source, string mana, string text = "")
    {
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, source, mana, text));
        Begin(game, Step.Main1);
        Assert.True(Offered(game, source, mana, text));
    }

    /// <summary>
    /// With CARD_PROMPTS set to a file, every question, option and ability offered in the plays that shows a player an internal name ("You may:
    /// ChangeZone", "FirstStrike") is written there once, with the card it is about; with CARD_PROMPTS_LIKE set too, whatever matches that pattern. Off without it.
    /// </summary>
    sealed class InternalNames(IDecisionMaker by) : IDecisionMaker
    {
        public static readonly string File = Environment.GetEnvironmentVariable("CARD_PROMPTS") is { Length: > 0 } path ? path : null;

        static readonly string _like = Environment.GetEnvironmentVariable("CARD_PROMPTS_LIKE") is { Length: > 0 } pattern ? pattern : @"[a-z][A-Z]|You may: \w+(?: \d+)?\W*$|: [A-Z][a-z]+$";

        static readonly HashSet<string> _noted = [];

        public static void Note(GameState state, ObjectId? about, string kind, IEnumerable<string> shown)
        {
            if (File is null)
                return;
            about ??= state.Stack.LastOrDefault()?.Source;
            foreach (var text in shown.Where(x => x is not null && System.Text.RegularExpressions.Regex.IsMatch(x, _like)))
                lock (_noted)
                    if ($"{(about is { } id ? state.Object(id)?.Card.Name : null)}\t{kind}\t{text}" is var line && _noted.Add(line))
                        System.IO.File.AppendAllText(File, line + "\n");
        }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            var about = decision switch { YesNo x => x.Source, ChooseTargets x => x.Source, ChooseNumber x => x.Source, ChooseOne x => x.ModeSource ?? x.Subject ?? x.NamingFor, _ => null };
            Note(state, about, decision.GetType().Name, [decision.Prompt]);
            Note(state, about, "option", (decision as ChooseOne)?.Options ?? []);
            Note(state, null, "action", (decision as ChooseAction)?.Options.OfType<ActivateAbility>().Select(x => x.Text) ?? []);
            return by.Decide(state, decision);
        }
    }

    /// <summary>Answers as another does, and keeps what was asked.</summary>
    protected sealed class Asked(IDecisionMaker by) : IDecisionMaker
    {
        public List<string> Prompts { get; } = [];

        /// <summary>The questions in the words the screen has for them, where those differ.</summary>
        public List<string> Shown { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Prompts.Add(decision.Prompt);
            Shown.Add((decision as YesNo)?.Shown ?? decision.Prompt);
            return by.Decide(state, decision);
        }
    }
}
