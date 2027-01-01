namespace MTGEngine.Core;

/// <summary>"Target creature …. Another target creature …": what the second target is another than.</summary>
static class SecondTarget
{
    /// <summary>
    /// The slots, each said to be another than an earlier target of its kind marked so: "move a +1/+1 counter from target creature onto a second target
    /// creature" (Daghatar the Adamant) is about two creatures, and the one whose ability it is may be either. Where no such target comes before,
    /// "another target creature" is another than that one ("up to one target Equipment …. Up to one other target attacking creature", Amy Rose).
    /// </summary>
    public static IEnumerable<TargetSlot> Marked(IEnumerable<TargetSlot> slots, Dictionary<IrNode, Selector> dealers)
    {
        List<TargetSlot> before = [];
        foreach (var listed in slots)
        {
            var slot = dealers.TryGetValue(listed.Selector, out var dealer) ? listed with { OtherThan = dealer } : listed;
            yield return slot.Selector is ObjectSelector { Other: true } later && before.Any(x => x.Selector is ObjectSelector { Other: false } first && Alike(first.Filter, later.Filter) && ModeOf(x) == ModeOf(slot))
                ? slot with { AfterAnother = true } : slot;
            before.Add(slot);
        }
    }

    /// <summary>
    /// "Enchanted creature deals damage equal to its power to any other target" (Pain for All), "its controller may have it deal damage … to another
    /// target creature" (Farrel's Mantle): another than the creature that deals it, which isn't the Aura whose ability it is. By the target's selector.
    /// </summary>
    public static Dictionary<IrNode, Selector> ThanTheDealer(IEnumerable<IrNode> roots)
    {
        var dealers = new Dictionary<IrNode, Selector>(ReferenceEqualityComparer.Instance);
        foreach (var damage in roots.SelectMany(root => MTGRulesIR.Lowering.NodeWalker.Nodes(root, x => x is not Ability)).OfType<DealDamage>())
            if (damage.Source is ObjectSelector { Quantifier: Quantifier.Attached } or Reference { Binding: not null })
                foreach (var portion in damage.Portions ?? [])
                    if (portion.To is ObjectSelector { Quantifier: Quantifier.Target, Other: true })
                        dealers.TryAdd(portion.To, damage.Source);
        return dealers;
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
