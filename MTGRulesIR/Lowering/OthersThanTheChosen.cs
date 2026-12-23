using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Each player chooses six lands they control. Destroy all other permanents" (Urza's Sylex), "chooses any number of creatures they control
/// with total power 4 or less, then sacrifices all other creatures they control" (Slaughter the Strong): other than those chosen. "Other"
/// was read as other than the source, so what was chosen went with the rest.
/// </summary>
public static class OthersThanTheChosen
{
    static readonly Qualifier _notChosen = new("Chosen", Negated: true, Vocabulary: "Provenance");

    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        !text.Contains("all other", StringComparison.OrdinalIgnoreCase) || !text.Contains("choose", StringComparison.OrdinalIgnoreCase) ? abilities
        : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Sequence { Steps: [ChooseEffect { From: [ObjectSelector { Quantifier: Quantifier.Count or Quantifier.Any }] } chosen, var then, ..] steps } sequence when Others(then) is { } others =>
                sequence with { Steps = [chosen, others, .. steps.Skip(2)] },
            _ => node,
        })).ToList();

    static Effect Others(Effect then) => then switch
    {
        Destroy { Objects: ObjectSelector { Other: true } all } destroy when NotChosen(all) is { } left => destroy with { Objects = left },
        Sacrifice { Objects: ObjectSelector { Other: true } all } sacrifice when NotChosen(all) is { } left => sacrifice with { Objects = left },
        Exile { Objects: ObjectSelector { Other: true } all } exile when NotChosen(all) is { } left => exile with { Objects = left },
        ChangeZone { Objects: ObjectSelector { Other: true } all } move when NotChosen(all) is { } left => move with { Objects = left },
        _ => null,
    };

    static ObjectSelector NotChosen(ObjectSelector all) =>
        all.Quantifier is not (Quantifier.All or Quantifier.Each) && all.Count is not Special { Kind: "All" } ? null
        : all with { Other = false, Filter = all.Filter with { Qualifiers = [.. all.Filter.Qualifiers ?? [], _notChosen] } };
}
