using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Sacrifice this enchantment unless any player pays {3}" (Icy Prison), "unless any player pays {2}, search your library for a card"
/// (Rhystic Tutor): whoever wants to may pay. The payment had named no one, and the engine asked only the one it took to be meant.
/// </summary>
public static class AnyPlayerPays
{
    static readonly Regex _any = new(@"\bunless any player pays\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        string.IsNullOrEmpty(text) || !_any.IsMatch(text) ? abilities
            : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is UnlessPaid { Payment: { Player: null } payment } unless
                ? unless with { Payment = payment with { Player = new PlayerSelector(PlayerKind.AnyPlayer) } } : node)).ToList();
}
