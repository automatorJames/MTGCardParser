using System.Text.RegularExpressions;
using MTGRulesIR.Lowering;

namespace MTGEngine.Core;

/// <summary>
/// What a reflexive trigger ("you may pay {2}. When you do, …", 603.12) knows of the spell or ability that set it off: all that one's own
/// steps knew as the thing was done (the amount, the x, what was sacrificed, exiled, discarded or revealed, whom it was about), what it had
/// moved and damaged by then, and the sentence as printed.
/// </summary>
/// <param name="Known">What the steps before knew. It is nobody's to change: each use makes its own (<see cref="In"/>).</param>
public sealed record WhatWasDone(EffectContext Known, ImmutableList<(ObjectId Object, Zone To, int ZoneChanges)> Moved, ImmutableHashSet<TargetRef> Damaged, string Text)
{
    /// <summary>The ability that set it off, for "becomes a copy of …, except it has this ability" (Aurora Shifter).</summary>
    public Ability Of { get; init; }

    /// <summary>What was known, in <paramref name="game"/> as it is now.</summary>
    public EffectContext In(Game game) =>
        Known with { Game = game, TargetsBySelector = new(Known.TargetsBySelector, ReferenceEqualityComparer.Instance), Bindings = new(Known.Binds) };

    /// <summary>Whether the ability that set this off moved <paramref name="obj"/>, and nothing has since: the same object to this one (400.7).</summary>
    public bool MovedAndThere(GameObject obj) => obj is not null && Moved.Any(x => x.Object == obj.Id && x.ZoneChanges == obj.ZoneChangeCount);
}

/// <summary>
/// "When you do, …" as a triggered ability of its own (603.12): it triggers as the thing is done, goes on the stack the next time a player
/// would get priority, in the order its controller chooses among the other triggers waiting, and its modes, targets and divided amounts are
/// chosen as it goes there.
/// </summary>
public sealed partial class Game
{
    /// <summary>How often the thing just done was done, where that was more than once ("create a token. When you do, …" with Doubling Season).</summary>
    internal int TimesDone { get; set; } = 1;

    /// <summary>Has the "when you do" trigger, with all <paramref name="ctx"/> knows; false where nothing could be its source.</summary>
    internal bool TriggerReflexively(Effect effect, EffectContext ctx)
    {
        if (ctx.Source is not { } id || (State.Object(id) ?? State.LastKnownOf(id)) is not { } source)
            return false;
        var text = Interpreter.TriggerText.TryGetValue(effect, out var printed) ? printed : null;
        var settled = Reflexives.Settled(effect, ctx);
        List<(ObjectId, Zone, int)> moved = [];
        var damaged = ImmutableHashSet.CreateBuilder<TargetRef>();
        for (var i = _resolvingItem < 0 ? -1 : _log.Count - 1; i >= 0 && !(_log[i] is ResolutionBegan began && began.StackId == _resolvingItem); i--)
            if (_log[i] is ZoneMoved move)
                moved.Insert(0, (move.Object, move.To, State.Object(move.Object)?.ZoneChangeCount ?? -1));
            else if (_log[i] is DamageDealt { Amount: > 0 } dealt)
                damaged.Add(dealt.Target);
        var known = ctx with { Game = null, Frozen = null, TargetsBySelector = new(ctx.TargetsBySelector, ReferenceEqualityComparer.Instance), Bindings = new(ctx.Binds), X = ctx.X };
        // (A source that had already left as the first ability resolved stays another object than the one there now.)
        if (ctx.SourceLeftBeforeResolution && State.Stack.FirstOrDefault(x => x.Id == _resolvingItem) is { } resolving)
            source = source with { ZoneChangeCount = resolving.SourceZoneChanges >= 0 ? resolving.SourceZoneChanges : resolving.SourceOncePaid };
        var trigger = new PendingTrigger(source, new TriggeredAbility(new NamedEvent("WhenYouDo"), settled), ctx.TriggerSubject, ctx.Controller, Amount: ctx.LastAmount)
            { X = ctx.X, Done = new WhatWasDone(known, [.. moved], damaged.ToImmutable(), text) { Of = Interpreter.ResolvingAbility(this) } };
        for (var n = Math.Max(1, TimesDone); n > 0; n--)
            _forced.Add(trigger);
        return true;
    }

    /// <summary>What a mana ability does besides its mana, as a payment taps its source: pain and the like at once, and "when you do, mill two cards" (Shaun &amp; Rebecca, Agents) after what is paid for.</summary>
    void WithTheMana(IReadOnlyList<Effect> rider, PlayerId player, ObjectId source)
    {
        foreach (var step in rider)
        {
            var ctx = new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
            if (step is not WhenDone { If: null } done || !TriggerReflexively(done.Effect, ctx))
                Interpreter.Execute(step, ctx);
        }
    }

    /// <summary>A reflexive trigger as it goes on the stack, its modes, targets and shares chosen; null where its "if" doesn't hold or it has no target to choose, so that it goes away.</summary>
    StackItem ReflexiveItem(PendingTrigger trigger)
    {
        var done = trigger.Done;
        var ctx = done.In(this);
        var source = trigger.Source.Id;
        var effect = trigger.Ability.Effect;
        if (InterveningIf(effect) is { } intervening && Conditions.Evaluate(intervening, ctx) == false)
            return null;
        // ("When you pay this cost one or more times, choose up to that many —", Tranquil Frillback: paid three times, no mode asked.)
        var (chosen, named) = ResolveModes(effect, trigger.Controller, source: source, subject: trigger.Subject, x: ctx.X, thatMany: Math.Max(0, ctx.LastAmount));
        var bindings = ctx.Binds.ToImmutableDictionary().SetItems(named ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty);
        // ("Choose a player at random. When you do, … another target creature that player controls" (Strax): the player just chosen.)
        var about = trigger.Subject ?? (ctx.Last is [{ IsPlayer: true } player] ? player : null);
        // ("With power less than or equal to the amassed Army's power" (Grishnákh): as it is now, should the Army be gone as this resolves.)
        var x = chosen is LetVariable { Name: "X", Definition: { } definition } ? Quantities.Evaluate(definition, ctx) ?? ctx.X : ctx.X;
        var targets = ChooseTargetsFor(TargetSlots.Of([chosen]).ToList(), trigger.Controller, source, x, about: about, amount: ctx.LastAmount, xChosen: true, bound: bindings);
        if (targets is null)
            return null;
        var name = trigger.Source.FaceDown ? "Face-down creature" : trigger.Source.Card.Name;
        var text = done.Text is null ? $"When you do: {Interpreter.Describe(chosen)}"
            : ReferenceEquals(chosen, effect) ? done.Text : $"{done.Text.TrimEnd('—', ' ')}: {Interpreter.Describe(chosen)}";
        var item = new StackItem(State.NextStackId, trigger.Controller, source, StackKind.Triggered, [chosen], targets, x, Description: $"{name}: {text}",
            Subject: about, Bindings: bindings, TargetCounts: _lastTargetCounts, Amount: ctx.LastAmount, SubjectZoneChanges: ctx.SubjectAsTriggered?.ZoneChanges ?? -1,
            // (A spell leaves the stack as it has resolved, and is still what deals the damage.)
            SourceZoneChanges: trigger.Source.Zone == Zone.Stack ? -1 : trigger.Source.ZoneChangeCount) { Done = done };
        item = WithShares(item);
        RememberLinked(item, trigger.Source);
        return item;
    }
}

/// <summary>The text and the amounts of "when you do, …".</summary>
public static class Reflexives
{
    /// <summary>
    /// The ability with each "when you do" holding all of it: what is defined around it ("when you do, …, where x is …") and the sentences
    /// after it ("when you do, put a +1/+1 counter on target creature. Goad that creature"), which are the trigger's too.
    /// </summary>
    internal static Ability Whole(Ability ability) =>
        !NodeWalker.Nodes(ability).Any(x => x is WhenDone) ? ability : (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            LetVariable { Effect: WhenDone within } let => within with { Effect = let with { Effect = within.Effect } },
            Sequence { Steps: { Count: > 1 } steps } when Joined(steps) is { } joined => joined,
            _ => node,
        });

    static Effect Joined(IReadOnlyList<Effect> steps)
    {
        var at = steps.TakeWhile(x => x is not WhenDone).Count();
        // ("Draw a card, then each other player may draw a card. Whenever a card is drawn this way, …" (Explosion of Riches) stands after each of the two.)
        if (at >= steps.Count - 1 || steps.Skip(at + 1).SelectMany(NodeWalker.Nodes).Any(x => x is WhenDone))
            return null;
        var done = (WhenDone)steps[at];
        IReadOnlyList<Effect> first = done.Effect is Sequence { Steps: { } several } ? several : [done.Effect];
        return new Sequence([.. steps.Take(at), done with { Effect = new Sequence([.. first, .. steps.Skip(at + 1)]) }]);
    }

    /// <summary>What a line says that no trigger of it does: a reminder, and when it may be activated.</summary>
    static readonly Regex _aside = new(@"\s*\([^)]*\)|\s+activate (?:only|no more)[^.]*\.?$", RegexOptions.IgnoreCase);

    /// <summary>A "when …" sentence with those after it, to the end of the line or of the quotes it stands in.</summary>
    static readonly Regex _whenDone = new("""(?:^|(?<=[.!]\s)|(?<=— )|(?<=")|(?<=^|\s)(?=whenever a card is drawn this way))when(?:ever)? .*?(?=(?<=\S)"(?:\s|$)|$|(?<=[.!])\s+when(?:ever)? )""", RegexOptions.IgnoreCase);

    /// <summary>Notes each "when you do, …" as printed (Interpreter.TriggerText), for who is to respond to it.</summary>
    internal static void NoteTexts(IReadOnlyList<LineRules> lines, IReadOnlyList<Ability> abilities, Func<string, string> cased)
    {
        List<string> said = [];
        foreach (var line in lines)
        {
            var many = line.Abilities.SelectMany(NodeWalker.Nodes).OfType<WhenDone>().Count();
            if (many == 0 || string.IsNullOrWhiteSpace(line.Text))
                continue;
            var text = Regex.Replace(cased(Interpreter.Recased(_aside.Replace(line.Text, ""))), @"(?<![\w{/'’])x(?![\w}'’])", "X");
            var found = _whenDone.Matches(text).Select(x => x.Value.Trim().TrimEnd('.')).Select(x => x.Count(c => c == '"') % 2 == 1 ? x + ".\"" : x).ToList();
            if (found.Where(x => x.StartsWith("When you do,", StringComparison.OrdinalIgnoreCase)).ToList() is { Count: > 0 } plain && plain.Count == many)
                found = plain;
            // (Those after the line's own triggers, which stand first. "Whenever a card is drawn this way", of two draws: the same for both.)
            said.AddRange(found.Count == 1 ? Enumerable.Repeat(found[0], many) : found.Count < many ? Enumerable.Repeat<string>(null, many) : found.Skip(found.Count - many));
        }
        var nodes = abilities.SelectMany(NodeWalker.Nodes).OfType<WhenDone>().Distinct(ReferenceEqualityComparer.Instance).Cast<WhenDone>().ToList();
        if (said.Count != nodes.Count)
            return;
        for (var i = 0; i < nodes.Count; i++)
            if (said[i] is { } text && nodes[i].Effect is { } effect)
                Interpreter.TriggerText.AddOrUpdate(effect, char.ToUpperInvariant(text[0]) + text[1..]);
    }

    /// <summary>The dice and the "that many" of what was just done.</summary>
    static bool OfWhatWasDone(Quantity quantity) => quantity is Special
    {
        Kind: "ThatMany" or "ThatMuch" or "ThatNumber" or "TwiceThatMany" or "ThatManyPlusOne" or "LastDieRoll",
    };

    /// <summary>
    /// The effect with what it says of the thing done settled as that is done: "that much damage", "the number of cards exiled this way", "the
    /// sacrificed creature's power" (which a creature come back in response has no part in), "if the sacrificed creature was a Giant". What is
    /// counted from the game ("the number of Shrines you control", the power of a creature still there) waits for the trigger to resolve.
    /// </summary>
    internal static Effect Settled(Effect effect, EffectContext ctx)
    {
        var own = new HashSet<string>(NodeWalker.Nodes(effect).Select(x => x switch { ObjectSelector o => o.Binding, PlayerSelector p => p.Binding, _ => null }).OfType<string>());
        var later = new HashSet<IrNode>(ReferenceEqualityComparer.Instance);
        foreach (var steps in NodeWalker.Nodes(effect).OfType<Sequence>())
            foreach (var step in steps.Steps.Skip(1))
                later.UnionWith(NodeWalker.Nodes(step));
        var damages = NodeWalker.Nodes(effect).Any(x => x is DealDamage or Fight);

        // Whether the words name something the steps before did or spoke of, and if so what that is.
        bool Names(Selector said, IrNode where) => said switch
        {
            Self => true,
            Reference { Binding: { } binding } => !own.Contains(binding),
            Reference => !later.Contains(where),
            ObjectSelector { Quantifier: Quantifier.Those } those => !later.Contains(where)
                || those.Filter?.Qualifiers?.Any(x => x.Vocabulary is "AffectedThisWay" or "ThisWayAction") == true || those.Filter?.With?.Any(x => x is Related { Relation: Relation.ExiledWith }) == true,
            _ => false,
        };
        // (Still on the battlefield, it is asked as the trigger resolves: Halana, Foray of Orcs.)
        bool Gone(Selector said) => Resolver.Objects(said, ctx).All(x => ctx.State.Object(x) is not { Zone: Zone.Battlefield or Zone.Stack });

        // What bounds a target stands in its definition, which is read without any of this (TargetSlots.Candidates).
        var bounds = new HashSet<IrNode>(TargetSlots.Of([effect]).Select(x => x.XDefined).OfType<IrNode>(), ReferenceEqualityComparer.Instance);

        IrNode Now(IrNode node) => node switch
        {
            CharacteristicOf { Of: ObjectSelector { Quantifier: Quantifier.Those } of } bound when bounds.Contains(node) && !Gone(of) => bound with
            {
                Of = Resolver.Objects(of, ctx) is var these ? new PinnedObjects(these, [.. these.Select(x => ctx.State.Object(x)?.ZoneChangeCount ?? -1)]) : of,
            },
            Special amount when OfWhatWasDone(amount) => Amount(amount),
            AmountThisWay { Kind: "ExcessDamage" } excess when !damages => Amount(excess),
            CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those } of } count when Names(of, node) => Amount(count),
            DistinctCount { Among: ObjectSelector { Quantifier: Quantifier.Those } of } count when Names(of, node) => Amount(count),
            Extreme { Among: ObjectSelector { Quantifier: Quantifier.Those } of } most when Names(of, node) && Gone(of) => Amount(most),
            CharacteristicOf { Of: { } of } characteristic when Names(of, node) && Gone(of) => Amount(characteristic),
            Conditional { If: IsKind { Object: { } of } asked } conditional when of is not Self && Names(of, node) && Gone(of) && Conditions.Evaluate(asked, ctx) is { } holds =>
                (holds ? conditional.Then : conditional.Else) is { } then ? Settled(then, ctx) : new Sequence([]),
            _ => null,
        };
        IrNode Amount(Quantity quantity) => Quantities.Evaluate(quantity, ctx) is { } value ? new Fixed(value) : null;

        if (Now(effect) is Effect whole)
            return whole;
        var settled = new Dictionary<IrNode, IrNode>(ReferenceEqualityComparer.Instance);
        foreach (var _ in NodeWalker.Nodes(effect, child =>
        {
            if (child is Ability)
                return false;
            if (Now(child) is not { } now)
                return true;
            settled[child] = now;
            return false;
        }))
            ;
        if (settled.Count == 0)
            return effect;
        var result = (Effect)SelfReferenceRepair.Rewrite(effect, node => settled.GetValueOrDefault(node) ?? node);
        // What a player is asked goes on being said as printed.
        foreach (var (before, after) in NodeWalker.Nodes(effect).OfType<Optional>().Zip(NodeWalker.Nodes(result).OfType<Optional>()))
            if (!ReferenceEquals(before, after) && Interpreter.LineText.TryGetValue(before, out var line))
                Interpreter.LineText.AddOrUpdate(after, line);
        return result;
    }
}
