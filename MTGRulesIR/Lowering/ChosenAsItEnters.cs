using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "As this creature enters, choose an opponent. This creature enters with a -1/-1 counter on it for each creature that player controls"
/// (Canker Abomination): that player is the one chosen, where nobody else has been named as it enters. "As this creature enters, you may
/// return a nonland permanent you control to its owner's hand" (Rescuer Sphinx): another one, this one not being there yet (614.12a).
/// </summary>
public static class ChosenAsItEnters
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        var chosen = false;
        return abilities.Select(ability =>
        {
            if (ability is ReplacementAbility { Effect: AsEventHappens { When: ObjectEvent { Subject: Self }, Effect: ChooseEffect { Kinds: ["Opponent" or "Player"] } } })
                chosen = true;
            if (ability is ReplacementAbility { Effect: AsEventHappens { When: ObjectEvent { Subject: Self, Events: ["Enters" or "EntersTheBattlefield"] }, Effect: Optional { Effect: ChangeZone { Objects: ObjectSelector { Filter.Zone: null, Other: false } } } } })
                return (Ability)SelfReferenceRepair.Rewrite(ability, node => node is ChangeZone { Objects: ObjectSelector { Filter.Zone: null } moved } move ? move with { Objects = moved with { Other = true } } : node);
            return chosen && ability is ReplacementAbility { Effect: EntersBattlefield { Objects: Self } } ? (Ability)SelfReferenceRepair.Rewrite(ability,
                node => node is Reference { Binding: null, Text: "that player" or "that opponent" } ? new PlayerSelector(PlayerKind.Chosen) : node) : ability;
        }).ToList();
    }
}
