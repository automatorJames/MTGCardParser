namespace MTGEngine.Core;

/// <summary>"Target creature …. Another target creature …": what the second target is another than.</summary>
static class SecondTarget
{
    /// <summary>
    /// The slots, each said to be another than an earlier target of its kind marked so: "move a +1/+1 counter from target creature onto a second target
    /// creature" (Daghatar the Adamant) is about two creatures, and the one whose ability it is may be either. Where no such target comes before,
    /// "another target creature" is another than that one ("up to one target Equipment …. Up to one other target attacking creature", Amy Rose).
    /// </summary>
    public static IEnumerable<TargetSlot> Marked(IEnumerable<TargetSlot> slots)
    {
        List<TargetSlot> before = [];
        foreach (var slot in slots)
        {
            yield return slot.Selector is ObjectSelector { Other: true } later && before.Any(x => x.Selector is ObjectSelector { Other: false } first && Alike(first.Filter, later.Filter) && ModeOf(x) == ModeOf(slot))
                ? slot with { AfterAnother = true } : slot;
            before.Add(slot);
        }
    }

    static bool Alike(ObjectFilter first, ObjectFilter later)
    {
        static bool Wide(Term kind) => kind.Value is nameof(ObjectKind.Any) or nameof(ObjectKind.Permanent);
        return first?.Zone?.Zone == later?.Zone?.Zone && first?.Kinds is { Count: > 0 } some && later?.Kinds is { Count: > 0 } others
            && (some.Any(Wide) || others.Any(Wide) || some.Any(x => others.Any(y => x.Value == y.Value)) || some.All(IsCreatureType) && others.Any(x => x.Value == "Creature"));
    }

    /// <summary>"Target Dinosaur you control deals damage equal to its power to another target creature" (Itzquinth).</summary>
    static bool IsCreatureType(Term kind) => kind.Vocabulary == "CreatureType" && !TypeChange.OtherSubtypes.Contains(kind.Value);

    /// <summary>The mode a slot belongs to, where several were chosen.</summary>
    static string ModeOf(TargetSlot slot) =>
        slot.Binding is { } bound && bound.StartsWith("#m", StringComparison.Ordinal) && bound.IndexOf('.') is > 2 and var dot ? bound[..dot] : "";
}
