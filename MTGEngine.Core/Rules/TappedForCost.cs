using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// "As an additional cost to cast this spell, tap two untapped creatures and/or lands you control" (Fear of Exposure): a land is
/// tapped for that or for mana, not for both, so what is tapped for it is settled before the mana is paid and makes none of it.
/// </summary>
public sealed partial class Game
{
    /// <summary>"Tap enchanted creature:", "sacrifice enchanted creature:": the one the source is attached to, not another that fits the filter.</summary>
    bool HeldBy(ObjectId? source, ObjectSelector selector, GameObject candidate) =>
        selector.Quantifier != Quantifier.Attached || source is { } id && State.Object(id)?.AttachedTo == candidate.Id;
    /// <summary>The permanents and the number of them a cost taps besides the spell itself, or null when it's a cost of another kind (an X or any number of them among those).</summary>
    (ImmutableList<ObjectId> From, int Count)? TappedBy(Effect action, GameObject spell, PlayerId player, int x)
    {
        if (action is not Tap { Objects: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, UpTo: false, Count: null or Fixed } tapping } || tapping.Filter?.With?.OfType<ShareAspect>().Any() == true)
            return null;
        var ctx = new EffectContext(this, player, spell.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x);
        // Those that make no mana first, then those that make the least.
        var makers = ManaPayment.Sources(State, player, spending: true).GroupBy(s => s.Id).ToDictionary(s => s.Key, s => s.Max(m => m.Options.Length));
        return (Resolver.Candidates(tapping.Filter, ctx)
            .Where(o => o.Zone == Zone.Battlefield && !o.Tapped && Filters.Matches(State, tapping.Filter, o, player, spell.Id, tapping.Other ? spell.Id : null, ctx: ctx))
            .OrderBy(o => makers.GetValueOrDefault(o.Id)).Select(o => o.Id).ToImmutableList(), (tapping.Count as Fixed)?.Value ?? 1);
    }

    /// <summary>Whether <paramref name="payable"/> is so with <paramref name="held"/> making no mana.</summary>
    bool Holding(ImmutableHashSet<ObjectId> held, Func<bool> payable)
    {
        var before = _heldForCost;
        _heldForCost = before is null ? held : before.Union(held);
        try
        {
            return payable();
        }
        finally
        {
            _heldForCost = before;
        }
    }

    /// <summary><paramref name="chosen"/> filled up to <paramref name="count"/> from <paramref name="from"/> with the mana still payable from the rest; null when it can't be.</summary>
    ImmutableList<ObjectId> FilledUp(ImmutableList<ObjectId> chosen, ImmutableList<ObjectId> from, int count, Func<bool> payable)
    {
        foreach (var id in from)
        {
            if (chosen.Count >= count)
                break;
            if (!chosen.Contains(id) && Holding([.. chosen, id], payable))
                chosen = chosen.Add(id);
        }
        return chosen.Count >= count && Holding([.. chosen], payable) ? chosen : null;
    }

    /// <summary>Whether <paramref name="payable"/> is so beside what the spell's own additional cost taps.</summary>
    bool HoldingTapped(GameObject spell, PlayerId player, Func<bool> payable)
    {
        foreach (var cost in AdditionalCostsOf(spell.Card))
            if (KeywordAbilities.CostOf(cost) is ActionCost { Action: var action } && TappedBy(action, spell, player, 0) is { } tapped)
                return payable() && FilledUp([], tapped.From, tapped.Count, payable) is not null;
        return payable();
    }

    /// <summary>
    /// Has the player choose what the costs in <paramref name="actions"/> tap, and names it there; false when what's left can't pay
    /// for the spell. Those chosen are held back from paying (<see cref="_heldForCost"/>) until the spell is cast.
    /// </summary>
    bool ChooseTapped(List<Effect> actions, GameObject spell, PlayerId player, int x, Func<bool> payable)
    {
        for (var i = 0; i < actions.Count; i++)
        {
            // (A binding names what was tapped for the spell's text: BindingOf reads it from the selector, so it is left as it was.)
            if (TappedBy(actions[i], spell, player, x) is not { } tapped || actions[i] is Tap { Objects: ObjectSelector { Binding: not null } })
                continue;
            if (FilledUp([], tapped.From, tapped.Count, payable) is not { } least)
                return false;
            var chosen = least;
            if (tapped.From.Count > tapped.Count)
            {
                // Only those the mana can do without are offered.
                var candidates = tapped.From.Where(id => FilledUp([id], tapped.From, tapped.Count, payable) is not null).Select(TargetRef.Of).ToImmutableList();
                if (candidates.Count > tapped.Count)
                {
                    var picked = (Decide(new ChooseTargets(player, "Tap", candidates, tapped.Count, tapped.Count, spell.Id)).Targets ?? []).Where(candidates.Contains).Distinct().Take(tapped.Count).Select(t => t.Object.Value).ToImmutableList();
                    // (Two of them the mana can't do without together: as many as it can, in the order named.)
                    chosen = FilledUp([], [.. picked, .. tapped.From.Except(picked)], tapped.Count, payable) ?? least;
                }
            }
            _heldForCost = (_heldForCost ?? []).Union(chosen);
            actions[i] = new Tap(new PinnedTargets([.. chosen.Select(TargetRef.Of)]));
        }
        return true;
    }
}
