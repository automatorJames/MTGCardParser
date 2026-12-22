using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "At the beginning of the upkeep of enchanted creature's controller, that player may discard a card at random. If the player does,
/// untap that creature" (Apathy), "… that player sacrifices it unless they pay" (Soul Tithe): that creature, or it, is the one
/// enchanted. It had been tied to the player whose upkeep it is, or to nothing, which came to mean whatever the step before was about.
/// </summary>
public static class EnchantedOnes
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability =>
        {
            if (ability is not TriggeredAbility { Trigger: PhaseEvent { At.Whose: PlayerSelector { Kind: PlayerKind.ControllerOf, Of: ObjectSelector { Quantifier: Quantifier.Attached } host } whose } } triggered)
                return ability;
            var enchanted = host with { Binding = null };
            return triggered with
            {
                Effect = (Effect)SelfReferenceRepair.Rewrite(triggered.Effect, node => node switch
                {
                    Reference { Text: "that creature" or "that land" or "that artifact" or "that enchantment" or "that permanent" or "the creature" } named when named.Binding is null || named.Binding == whose.Binding => enchanted,
                    Reference { Text: "it" or "its" or "it's" or "itself", Binding: { } bound } when bound == whose.Binding => enchanted,
                    // "If that card is a land card, destroy that creature. Otherwise, it gets +3/+3" (Paroxysm): a card revealed gets nothing.
                    Pump { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: nameof(ObjectKind.Card) }] } } pump => pump with { Objects = enchanted },
                    _ => node,
                }),
            };
        }).ToList();
}
