using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>Attach the following escape cost to the keyword granted in the graveyard.</summary>
static class GrantedEscape
{
    public static void Restore(List<Ability> abilities, List<bool> reminders)
    {
        for (var i = 1; i < abilities.Count; i++)
        {
            if (reminders[i] || reminders[i - 1] || abilities[i] is not OpaqueAbility
                {
                    Text: "the escape cost is equal to the card's mana cost plus exile three other cards from your graveyard"
                        or "the escape cost is equal to its mana cost plus exile three other cards from your graveyard"
                })
                continue;

            var grant = abilities[i - 1];
            var effect = grant switch
            {
                StaticAbility a => a.Effect,
                ActivatedAbility a => a.Effect,
                TriggeredAbility a => a.Effect,
                _ => null
            };
            if (effect is not Pump { Remove: false, Objects: ObjectSelector { Filter.Zone.Zone: "Graveyard" },
                Keywords: [{ Keyword: "Escape", Cost: null } escape] } pump)
                continue;

            var others = new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [new Term("Card", "ObjectKind")],
                Zone: new ZoneRef("Graveyard", new PlayerSelector(PlayerKind.You))), new Fixed(3), Other: true);
            var cost = new CompoundCost([new PayManaCostOf(new Self()), new ActionCost(new Exile(others))]);
            var granted = pump with { Keywords = [escape with { Cost = cost }] };
            abilities[i - 1] = (Ability)SelfReferenceRepair.Rewrite(grant, n => n == pump ? granted : n);
            abilities.RemoveAt(i);
            reminders.RemoveAt(i--);
        }
    }
}
