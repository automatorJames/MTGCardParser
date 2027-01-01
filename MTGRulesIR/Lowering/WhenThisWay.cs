using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "It fights target creature an opponent controls. When excess damage is dealt to the creature an opponent controls this way, destroy up to one
/// target noncreature artifact" (Rhino's Rampage): "when … this way" in a spell is about what the spell has just done, and no trigger of the card's
/// own, which would wait for something while the card is in a graveyard.
/// </summary>
public static class WhenThisWay
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Count < 2 || abilities[0] is not SpellAbility ? abilities
        : abilities.Select(ability => ability is TriggeredAbility { If: null, Trigger: ConditionEvent { Condition: CompareCount { Count: AmountThisWay } done }, Effect: { } then }
            ? new SpellAbility(new WhenDone(new PlayerSelector(PlayerKind.You), then, done)) : ability).ToList();
}
