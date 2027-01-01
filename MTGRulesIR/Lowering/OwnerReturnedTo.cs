using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Return target permanent to its owner's hand. Then that player discards a card" (Recoil, Dinrova Horror, Ashiok, Nightmare Muse): the owner is
/// the player named, and not whoever controlled the permanent.
/// </summary>
public static class OwnerReturnedTo
{
    static readonly Regex _named = new(@"\bto its owner's (?:hand|library)(?:, then|\. then|\.) that player\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (text is null || !_named.IsMatch(text)
            || abilities.SelectMany(NodeWalker.Nodes).OfType<ChangeZone>().ToList() is not [{ Objects: ObjectSelector { Quantifier: Quantifier.Target, Binding: { } returned }, To.Owner: PlayerSelector { Kind: PlayerKind.OwnerOf } }])
            return abilities;
        var owner = new PlayerSelector(PlayerKind.OwnerOf, Of: new Reference(returned, "that permanent"));
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Reference { Binding: null, Text: "that player" } ? owner : node)).ToList();
    }
}
