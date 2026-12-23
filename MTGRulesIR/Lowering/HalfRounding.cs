using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "… draws cards equal to half the number of cards in their library and loses half their life. Round up each time.":
/// the last sentence says how every half in the line is rounded, and each half that states no rounding of its own is
/// given it.
/// </summary>
public static class HalfRounding
{
    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        var rounding = text.Contains("round up each time", StringComparison.OrdinalIgnoreCase) ? "Up"
            : text.Contains("round down each time", StringComparison.OrdinalIgnoreCase) ? "Down"
            : null;
        if (rounding is null)
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Scaled { Factor: "Half" or "AThird", Rounding: null } half ? half with { Rounding = rounding } : node)).ToList();
    }
}
