using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Enchanted creature … can't become untapped" (Frozen in Ice, Blossombind), "that creature can't become untapped for as long as you
/// control {this}" (Spider-Woman, Secret Agent): nothing untaps it, where one that "doesn't untap during its controller's untap step" is
/// still untapped by an effect.
/// </summary>
public static class NeverUntaps
{
    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        text?.Contains("can't become untapped", StringComparison.OrdinalIgnoreCase) != true ? abilities
            : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is DoesntUntap { Never: false } held ? held with { Never = true } : node)).ToList();
}
