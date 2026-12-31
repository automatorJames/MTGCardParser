using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Sacrifice him unless you sacrifice three creatures, pay 3 life, and have target opponent draw three cards" (Tresserhorn's Lord,
/// Returned): all three are the price. The first was taken for all of it, and the others for what follows whether or not it's paid.
/// </summary>
public static class WholePrice
{
    static readonly Regex _several = new(@"\bunless you (?<first>[^.,]+), (?<more>[^.]+, )?and (?<last>[^.]+)\.?$", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || _several.Match(text.Trim()) is not { Success: true } price)
            return abilities;
        var more = 1 + price.Groups["more"].Value.Split(", ", StringSplitOptions.RemoveEmptyEntries).Length;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence { Steps: { } steps } && steps.Count == more + 1
            && steps[0] is UnlessPaid { Payment: { Cost: { } first, PerEach: null, Plus: null, More: null } payment } unless
                ? unless with { Payment = payment with { Cost = new CompoundCost([first, .. steps.Skip(1).Select(Price)]) } } : node)).ToList();
    }

    static Cost Price(Effect step) =>
        step switch
        {
            PayCost { Cost: ActionCost { Action: PayCost { Cost: { } inner } } } => inner,
            PayCost { Cost: { } cost } => cost,
            _ => new ActionCost(step),
        };
}
