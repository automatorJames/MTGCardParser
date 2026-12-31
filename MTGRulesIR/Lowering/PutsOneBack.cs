using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Target player looks at the top three cards of their library, puts one of them back on top of their library, then exiles the
/// rest" (Ashnod's Cylix): who looks is who puts one back, and so who chooses it. Left to the effect's controller, that was you.
/// </summary>
public static class PutsOneBack
{
    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        !text.Contains(" looks at the top", StringComparison.OrdinalIgnoreCase) || !text.Contains(", puts ", StringComparison.OrdinalIgnoreCase) ? abilities
        : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence { Steps: { } steps } ? new Sequence(ChosenByThem(steps)) : node)).ToList();

    static List<Effect> ChosenByThem(IReadOnlyList<Effect> steps)
    {
        List<Effect> made = [];
        foreach (var step in steps)
            if (made.LastOrDefault() is LookAt { Player: PlayerSelector { Kind: not PlayerKind.You } }
                && step is ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Count, Filter.With: { } with } picked } put && with.Any(x => x is Related { Relation: Relation.Among }))
                made.AddRange([new ChooseEffect(new PlayerSelector(PlayerKind.ThatPlayer), From: [picked]), put with { Objects = new Reference(null, "them") }]);
            else
                made.Add(step);
        return made;
    }
}
