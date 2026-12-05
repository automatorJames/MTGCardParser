using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "If a card would be put into your graveyard from anywhere, exile it instead" and "… into an opponent's graveyard …"
/// lower like "… into a graveyard …": the grammar's event doesn't keep whose graveyard it is. The line's text says, and
/// the replacement's event is given that owner.
/// </summary>
public static class GraveyardOwners
{
    static readonly Regex _whose = new(@"would be put into (your|an opponent's) graveyard", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || _whose.Match(text) is not { Success: true } match)
            return abilities;
        var owner = new PlayerSelector(match.Groups[1].Value.StartsWith("your", StringComparison.OrdinalIgnoreCase) ? PlayerKind.You : PlayerKind.AnyOpponent);
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Replacement { Would: ObjectEvent { ZoneOwner: null, Subject: ObjectSelector { Quantifier: Quantifier.Any } } would } replacement
            && would.Events.Any(x => x is "IsPutIntoAGraveyard" or "IsPutIntoAGraveyardFromAnywhere")
                ? replacement with { Would = would with { ZoneOwner = owner } }
                : node)).ToList();
    }
}
