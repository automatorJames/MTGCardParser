using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// Two ways to have one target. "Target spell with a single target" (Willbender), "if target spell has only one target" (Meddle): it targets
/// once. "Target spell that targets only a single creature" (Muck Drubb, Radiate, Ivy): all it targets is one creature, be it with each of
/// several targets (Seeds of Strength three times at the same one).
/// </summary>
public sealed partial class Game
{
    /// <summary>Whether the targets of a spell or ability are as few as a predicate asks; what they are is judged elsewhere.</summary>
    internal static bool AsFewAsAsked(Targeting targeting, IReadOnlyList<TargetRef> targets) => targeting.Count switch
    {
        "OneTarget" => targets.Count == 1,
        "OnlyASingle" => (targeting.Target is null ? targets.Count : targets.Distinct().Count()) == 1,
        _ => true,
    };

    /// <summary>The slot each target of a stack item was chosen for, in order; empty where that can't be told.</summary>
    List<TargetSlot> SlotOfEach(StackItem item)
    {
        var slots = SlotsOf(item);
        if (item.TargetCounts is { } counts && counts.Count == slots.Count && counts.Sum() == item.Targets.Count)
            return [.. slots.SelectMany((slot, i) => Enumerable.Repeat(slot with { Count = 1, UpTo = false }, counts[i]))];
        return slots.Count == item.Targets.Count ? [.. slots.Select(x => x with { Count = 1, UpTo = false })] : [];
    }

    /// <summary>The targets of an item that is aimed at one thing throughout, each changed to <paramref name="to"/> where it could be that.</summary>
    ImmutableList<TargetRef> AllChangedTo(StackItem item, TargetRef to)
    {
        var slots = SlotOfEach(item);
        return slots.Count == 0 ? item.Targets : [.. item.Targets.Select((x, i) => TargetSlots.Candidates(slots[i], this, item.Controller, item.Source, item.X, about: item.Subject, amount: item.Amount ?? 0).Contains(to) ? to : x)];
    }
}
