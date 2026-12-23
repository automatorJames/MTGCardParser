namespace MTGRulesIR.Lowering;

/// <summary>
/// "Each creature spell you cast has emerge. The emerge cost is equal to its mana cost." (Herigast), "… reduced by {4}" (Aminatou): what the
/// granted keyword costs, said in a sentence of its own, belongs to the keyword. (Flashback, harmonize and plot keep the sentence,
/// which the engine reads as it is, unless the cost is reduced.)
/// </summary>
static class KeywordCosts
{
    public static List<Ability> Restore(List<Ability> abilities, List<bool> reminders)
    {
        for (var at = 1; at < abilities.Count; at++)
            if (abilities[at] is StaticAbility { Effect: KeywordCostIsManaCost said } && (said.Less is not null || said.Keyword is not ("Flashback" or "Harmonize" or "Plot"))
                && NodeWalker.Nodes(abilities[at - 1]).Any(x => x is KeywordInstance { Cost: null } keyword && keyword.Keyword == said.Keyword))
            {
                abilities[at - 1] = (Ability)SelfReferenceRepair.Rewrite(abilities[at - 1], x => x is KeywordInstance { Cost: null } keyword && keyword.Keyword == said.Keyword ? keyword with { Cost = new PayManaCostOf(said.Of, said.Less) } : x);
                reminders.RemoveAt(at);
                abilities.RemoveAt(at--);
            }
        return abilities;
    }
}
