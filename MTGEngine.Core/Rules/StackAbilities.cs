namespace MTGEngine.Core;

/// <summary>
/// Activated and triggered abilities on the stack as things a spell can act on: targeted, countered, copied, or given new
/// targets. An ability is referred to by its stack item's id (<see cref="TargetRef.OfAbility"/>). Mana abilities don't
/// use the stack here, so none is ever a candidate.
/// </summary>
public sealed partial class Game
{
    /// <summary>A kind that names abilities on the stack ("counter all abilities your opponents control", Kadena's Silencer, says it among the kinds of object).</summary>
    public static bool IsStackAbility(Term kind) => kind.Vocabulary == "StackAbilityKind" || kind is { Vocabulary: nameof(ObjectKind), Value: nameof(ObjectKind.Ability) or "ActivatedOrTriggeredAbility" };

    /// <summary>The abilities on the stack a filter names: by kind (activated, triggered, either), controller, and what they target.</summary>
    public IEnumerable<StackItem> StackAbilities(ObjectFilter filter, EffectContext ctx)
    {
        var kinds = filter?.Kinds?.Where(IsStackAbility).Select(k => k.Value).ToList() ?? [];
        if (kinds.Count == 0)
            yield break;
        foreach (var item in State.Stack.ToList())
        {
            if (item.Kind == StackKind.Spell)
                continue;
            if (!kinds.Any(k => k switch
                {
                    "ActivatedAbility" => item.Kind == StackKind.Activated,
                    "TriggeredAbility" => item.Kind == StackKind.Triggered,
                    // "Counter target loyalty ability of a planeswalker" (Verdant Command).
                    "LoyaltyAbility" => item is { Kind: StackKind.Activated, Source: { } walker, AbilityIndex: >= 0 } && (State.LastKnownOf(walker) is { } gone && State.Object(walker) is not { Zone: Zone.Battlefield } ? gone : State.Object(walker)) is { } holder
                        && Characteristics.AbilitiesOf(State, holder).ElementAtOrDefault(item.AbilityIndex) is LoyaltyAbility,
                    _ => k.Contains("Ability"),
                }))
                continue;
            if (filter.Controller is { } controlled && Resolver.Players(controlled.Player, ctx).Contains(item.Controller) == controlled.Negated)
                continue;
            if (filter.With?.OfType<Targeting>().Any(targeting => !AbilityTargets(item, targeting, ctx)) == true)
                continue;
            // "From an artifact source": the permanent the ability is of, as it is or last was.
            if (filter.With?.OfType<Related>().Any(of => of.Relation == Relation.AbilityOf && of.To is ObjectSelector kind
                    && !(item.Source is { } from && (State.Object(from) ?? State.LastKnownOf(from)) is { } source
                        && Filters.Matches(State, (kind.Filter ?? new ObjectFilter()) with { Zone = null }, source with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx))) == true)
                continue;
            yield return item;
        }
    }

    /// <summary>Whether an ability on the stack targets as a predicate asks: "with a single target", "that targets you or a creature you control".</summary>
    bool AbilityTargets(StackItem item, Targeting targeting, EffectContext ctx)
    {
        if (!AsFewAsAsked(targeting, item.Targets))
            return false;
        if (targeting.Target is null)
            return item.Targets.Count > 0;
        return item.Targets.Any(target => TargetIs(target, targeting.Target, ctx));
    }

    bool TargetIs(TargetRef target, Selector wanted, EffectContext ctx) =>
        wanted switch
        {
            Self => target.Object == ctx.Source,
            ObjectSelector selector => target.IsObject && State.Object(target.Object.Value) is { } targeted && Filters.Matches(State, selector.Filter, targeted, ctx.Controller, ctx.Source, ctx: ctx),
            PlayerSelector { Kind: PlayerKind.You } => target.Player == ctx.Controller,
            PlayerSelector => target.IsPlayer,
            Union union => union.Members.Any(member => TargetIs(target, member, ctx)),
            _ => false,
        };

    /// <summary>Counters an ability on the stack: it leaves without resolving.</summary>
    public void CounterAbility(int stackId)
    {
        if (State.Stack.FirstOrDefault(x => x.Id == stackId) is not { } item)
            return;
        if (CantBeCountered(item))
            Emit(new Note("That ability can't be countered"));
        else
            Emit(new Countered(stackId, Item: item));
    }

    /// <summary>Copies of an ability on the stack: the same effects and targets under <paramref name="controller"/>, with new targets chosen when asked. Returns the copies' stack ids.</summary>
    public ImmutableList<int> CopyAbility(int stackId, PlayerId controller, int times, bool newTargets)
    {
        if (State.Stack.FirstOrDefault(x => x.Id == stackId) is not { } item)
            return [];
        if (item.Effects.Any(e => e is CantBeTargeted { By: ["Copied"] } || e is Sequence s && s.Steps.Any(x => x is CantBeTargeted { By: ["Copied"] })))
            return [];
        List<int> copies = [];
        for (var i = 0; i < times; i++)
        {
            var copy = item with { Id = State.NextStackId, Controller = controller, Description = $"copy of {item.Description}" };
            if (newTargets && RetargetFor(copy, controller) is { } targets)
                copy = copy with { Targets = targets, TargetCounts = _lastTargetCounts };
            Emit(new SpellCopied(copy));
            copies.Add(copy.Id);
        }
        return copies.ToImmutableList();
    }
}
