using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "If you control an artifact and an enchantment" (Okiba Salvage), "a green permanent and a white permanent" (Necra Sanctuary):
/// one of each, asked separately. As a single group of permanents, either of them alone was enough. (Kinds joined with "or" are a
/// group of the other sort, and stay as they are: "unless you control a mountain or a plains", Clifftop Retreat.)
/// </summary>
public static class OneOfEach
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is not Controls { Negated: false, Objects: Union { Conjunction: Connective.And, Members: { Count: > 1 } each } } controls
                || !each.All(x => x is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count }))
                return node;
            var asked = each.Select(x => (Condition)(controls with { Objects = x })).ToList();
            // "Unless you control a … and a …": each part then says "unless", and lacking either is enough.
            return controls.Connective == "Unless" ? new Or(asked) : new And(asked);
        })).ToList();
}
