using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Each player puts a vow counter on a creature they control and sacrifices the rest. Each of those creatures can't attack you …" (Promise of
/// Loyalty): each player chooses a creature, which gets the counter, and the rest are what they didn't choose, as in "each player chooses a
/// creature they control, then sacrifices the rest" (Single Combat). Nobody had chosen, so there was no rest; and "those creatures" are the ones
/// with the counter, not the ones sacrificed since.
/// </summary>
public static class KeepsTheOne
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        string kept = null;
        var mended = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is not Sequence { Steps: { Count: > 1 } steps } sequence)
                return node;
            for (var i = 1; i < steps.Count; i++)
                if (steps[i] is Sacrifice { Player: PlayerSelector { Kind: var giving }, Objects: ObjectSelector { Quantifier: Quantifier.Rest } }
                    && steps[i - 1] is PlayerDoes { Player: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent } each, Effect: PutCounters { Objects: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Binding: { } binding } one } put }
                    && each.Kind == giving)
                {
                    kept = binding;
                    return sequence with { Steps = [.. steps.Take(i - 1), new ChooseEffect(each, From: [one]), put with { Objects = new Reference(binding, "it", "creature") }, .. steps.Skip(i)] };
                }
            return node;
        })).ToList();
        return kept is null ? abilities : mended.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is CombatRestriction { Objects: ObjectSelector { Quantifier: Quantifier.Those } } cant ? cant with { Objects = new Reference(kept, "those creatures", "creature") } : node)).ToList();
    }
}
