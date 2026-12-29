using System.Collections.Concurrent;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>
/// The bots' own shorthand for the rules beside the engine's answer, over positions as they come up (<c>ConsoleUtility shorthand</c> in games between bots,
/// <c>MTGDuel.Server shorthand LOG</c> in saved ones). At the start of each combat: who can attack, who can block whom, what a creature unblocked deals, and who dies where one
/// creature blocks another, each played out on a copy with nothing cast (<see cref="CombatPlans.Foresee"/> against the copy); and in each main phase whether the mana pays for
/// what's in hand. What parts is listed by card, the most frequent first, with one position to look at; "(as it attacks)" where the shorthand is right about the board once the
/// attack's triggers have resolved, "(as it blocks)" the block's.
/// </summary>
public sealed class ShorthandCheck
{
    readonly ConcurrentDictionary<string, (int Count, string Where)> _parted = new();
    readonly ConcurrentDictionary<string, int> _asked = new();

    void Ask(string kind) => _asked.AddOrUpdate(kind, 1, (_, n) => n + 1);
    void Part(string kind, string what, string where) => _parted.AddOrUpdate($"{kind}\t{what}", (1, where), (_, x) => (x.Count + 1, x.Where));

    public IEnumerable<string> Report(int show = 40)
    {
        foreach (var kind in _asked.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            var parted = _parted.Where(x => x.Key.StartsWith(kind.Key + "\t", StringComparison.Ordinal)).OrderByDescending(x => x.Value.Count).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
            yield return $"{kind.Key}: {parted.Sum(x => x.Value.Count)} of {kind.Value} parted";
            foreach (var (what, (count, where)) in parted.Take(show))
                yield return $"  {count,5}  {what[(kind.Key.Length + 1)..]}  [{where}]";
        }
    }

    /// <summary>The player, each of its positions looked at on the way.</summary>
    public IDecisionMaker Watch(IDecisionMaker player, string game) => new Watching(player, this, game);

    /// <summary>Compares the two at the active player's choice of an action, in its first main phase or at the start of combat.</summary>
    public void Look(Game game, ChooseAction choose, string where)
    {
        var state = game.State;
        if (choose.Paying is not null || !state.StackIsEmpty || state.ActivePlayer != choose.Player || !game.CanCopy)
            return;
        if (state.Step == Step.BeginCombat)
            Combat(game, choose.Player, where);
        else if (state.Step == Step.Main1)
            Mana(state, choose, where);
    }

    sealed class Watching(IDecisionMaker inner, ShorthandCheck check, string name) : IGameDecisionMaker
    {
        (int Turn, Step Step) _seen;

        public DecisionResponse Decide(GameState state, Decision decision) => inner.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction choose && _seen != (game.State.Turn, game.State.Step))
            {
                _seen = (game.State.Turn, game.State.Step);
                check.Look(game, choose, $"{name} T{game.State.Turn}");
            }
            return inner is IGameDecisionMaker whole ? whole.Decide(game, decision) : inner.Decide(game.State, decision);
        }
    }

    static string Name(GameState state, GameObject x) => x.FaceDown ? "face-down" : x.Card.Name;

    static string Told(GameState state, GameObject x)
    {
        var traits = Characteristics.Of(state, x);
        return $"{Name(state, x)} {traits.Power}/{traits.Toughness}{(x.Damage > 0 ? $" ({x.Damage} damage)" : "")}{(traits.Keywords.Count > 0 ? $" {string.Join(",", traits.Keywords.Order(StringComparer.Ordinal))}" : "")}";
    }

    void Mana(GameState state, ChooseAction choose, string where)
    {
        var offered = choose.Options.OfType<CastSpell>().Select(x => x.Card).ToHashSet();
        foreach (var card in state.Player(choose.Player).Hand.Select(state.Object).Where(x => x is not null && !x.Card.IsLand))
        {
            Ask("mana");
            var (pays, may) = (CombatPlans.Pays(state, choose.Player, card.Card), offered.Contains(card.Id));
            // (No target, or not the time for it, isn't about mana.)
            if (!pays && may)
                Part("mana", $"{card.Card.Name}: too little mana, offered", where);
        }
    }

    void Combat(Game game, PlayerId me, string where)
    {
        var state = game.State;
        var foreseen = CombatPlans.AbleToAttack(state, me).ToHashSet();
        var offered = Played(game, me, null, null)?.Candidates ?? [];
        foreach (var creature in state.Battlefield.Where(x => x.Controller == me && Characteristics.Of(state, x).IsCreature))
        {
            Ask("attack");
            if (foreseen.Contains(creature.Id) != offered.Contains(creature.Id))
                Part("attack", $"{Told(state, creature)}: {(foreseen.Contains(creature.Id) ? "thought able, isn't" : "able, thought not")}", where);
        }
        var theirs = state.Battlefield.Where(x => x.Controller != me && Characteristics.Of(state, x).IsCreature).DistinctBy(x => Told(state, x) + x.Tapped).Take(6).ToList();
        foreach (var attacker in offered.Select(state.Object).DistinctBy(x => Told(state, x)).Take(6))
        {
            if (Played(game, me, attacker.Id, null) is not { AtBlocks: { } sent } open || sent.Object(attacker.Id) is not { Attacking: true })
                continue;
            Ask("unblocked");
            var thought = CombatPlans.Foresee(state, attacker, null).Through;
            if (thought != open.Dealt)
                Part("unblocked", $"{(Seen(open.AtBlocks, attacker, null)?.Through == open.Dealt ? "(as it attacks) " : "")}{Told(state, attacker)}: thought {thought}, dealt {open.Dealt}", where);
            foreach (var blocker in theirs)
            {
                Ask("block");
                var before = CombatPlans.Foresee(state, attacker, blocker);
                var legal = open.Legal.Contains((blocker.Id, attacker.Id));
                if (before.Blocks != legal)
                    Part("block", $"{(Seen(open.AtBlocks, attacker, blocker)?.Blocks == legal ? "(as it attacks) " : "")}{Told(state, blocker)}{(blocker.Tapped ? " tapped" : "")} for {Told(state, attacker)}: {(legal ? "may, thought not" : "may not, thought it might")}", where);
                if (!legal || Played(game, me, attacker.Id, blocker.Id) is not { Blocked: true } fought)
                    continue;
                Ask("fight");
                bool Gone(GameObject x) => fought.End.Object(x.Id) is not { Zone: Zone.Battlefield } now || now.ZoneChangeCount != x.ZoneChangeCount;
                // (Where it goes wrong: a trigger as it attacks or as it blocks changed the fight, or the shorthand misreads the board as it stands.)
                string When(Func<(bool Blocks, bool AttackerDies, bool BlockerDies, int Through), bool> right) =>
                    Seen(open.AtBlocks, attacker, blocker) is { } attacked && right(attacked) ? "(as it attacks) " : Seen(fought.AtDamage, attacker, blocker) is { } blocked && right(blocked) ? "(as it blocks) " : "";
                if ((before.AttackerDies, before.BlockerDies) != (Gone(attacker), Gone(blocker)))
                    Part("fight", $"{When(x => (x.AttackerDies, x.BlockerDies) == (Gone(attacker), Gone(blocker)))}{Told(state, attacker)} blocked by {Told(state, blocker)}: thought {Fate(before.AttackerDies, before.BlockerDies)}, but {Fate(Gone(attacker), Gone(blocker))}", where);
                Ask("trampled");
                if (before.Through is var through && through != fought.Dealt)
                    Part("trampled", $"{When(x => x.Through == fought.Dealt)}{Told(state, attacker)} blocked by {Told(state, blocker)}: thought {through}, dealt {fought.Dealt}", where);
            }
        }
    }

    static (bool Blocks, bool AttackerDies, bool BlockerDies, int Through)? Seen(GameState then, GameObject attacker, GameObject blocker) =>
        then?.Object(attacker.Id) is not { Zone: Zone.Battlefield } a || blocker is not null && then.Object(blocker.Id) is not { Zone: Zone.Battlefield } ? null
            : CombatPlans.Foresee(then, a, blocker is null ? null : then.Object(blocker.Id));

    static string Fate(bool attacker, bool blocker) => (attacker, blocker) switch { (true, true) => "both die", (true, false) => "the attacker dies", (false, true) => "the blocker dies", _ => "neither dies" };

    sealed record Outcome(IReadOnlyList<ObjectId> Candidates, IReadOnlyList<(ObjectId Blocker, ObjectId Attacker)> Legal, bool Blocked, GameState End, GameState AtBlocks, GameState AtDamage, int Dealt);

    /// <summary>The combat with this attacker and blocker alone and nothing cast, on a copy; null where the copy failed.</summary>
    static Outcome Played(Game game, PlayerId me, ObjectId? attacker, ObjectId? blocker)
    {
        var script = new Script(attacker, blocker);
        var copy = game.Copy(game.State.Players.Select(_ => (IDecisionMaker)script).ToList(), seed: 0);
        try
        {
            copy.Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn);
        }
        catch (Over)
        {
        }
        catch (Exception)
        {
            return null;
        }
        return script.End is null ? null : new(script.Candidates, script.Legal, script.Blocked, script.End, script.AtBlocks, script.AtDamage,
            copy.Log.OfType<DamageDealt>().Where(x => x.Combat && x.Source == attacker && x.Target.IsPlayer).Sum(x => x.Amount));
    }

    sealed class Over : Exception;

    sealed class Script(ObjectId? attacker, ObjectId? blocker) : IGameDecisionMaker
    {
        readonly HeuristicAgent _otherwise = new(0);
        public IReadOnlyList<ObjectId> Candidates { get; private set; } = [];
        public IReadOnlyList<(ObjectId Blocker, ObjectId Attacker)> Legal { get; private set; } = [];
        public bool Blocked { get; private set; }
        public GameState End { get; private set; }
        public GameState AtBlocks { get; private set; }
        public GameState AtDamage { get; private set; }

        public DecisionResponse Decide(Game game, Decision decision) => Decide(game.State, decision);

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers attackers:
                    Candidates = attackers.Candidates;
                    if (attacker is null)
                    {
                        End = state;
                        throw new Over();
                    }
                    return DecisionResponse.Of([attacker.Value]);
                case ChooseBlockers blockers:
                    Legal = blockers.LegalBlocks;
                    AtBlocks = state;
                    Blocked = blocker is { } by && Legal.Contains((by, attacker.Value));
                    return new DecisionResponse(Blocks: Blocked ? [(blocker.Value, attacker.Value)] : []);
                case ChooseAction choose:
                    if (state.Step is Step.EndCombat or Step.Main2 or Step.End && state.StackIsEmpty)
                    {
                        End = state;
                        throw new Over();
                    }
                    if (state.Step == Step.DeclareAttackers && state.StackIsEmpty)
                        AtBlocks = state;
                    if (state.Step == Step.DeclareBlockers && state.StackIsEmpty)
                        AtDamage = state;
                    if (blocker is not null && state.Step == Step.DeclareBlockers && !state.Battlefield.Any(x => x.Blocking is not null))
                        Blocked = false;
                    return DecisionResponse.Choose(Math.Max(0, choose.Options.FindIndex(x => x is PassPriority)));
                default:
                    return _otherwise.Decide(state, decision);
            }
        }
    }
}
