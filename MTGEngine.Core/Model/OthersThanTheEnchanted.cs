namespace MTGEngine.Core;

/// <summary>
/// "Enchanted creature gets +1/+1 for each other creature you control. Other creatures you control get -1/-1" (Vampirism), "… as long
/// as its controller controls no other creatures" (Predator's Gambit): what an aura says of other creatures is said of those other than
/// the one it's on. "Other" is otherwise other than the source, and an aura is no creature.
/// </summary>
static class OthersThanTheEnchanted
{
    static readonly Related _notTheEnchanted = new(Relation.OtherThan,
        new ObjectSelector(Quantifier.Attached, new ObjectFilter([new Term("Creature", "CardType")], [new Qualifier("Enchanted", false, "AttachedBy")])));

    internal static Ability Read(Ability ability)
    {
        if (ability is not (StaticAbility or TriggeredAbility))
            return ability;
        // (In what it gives the creature, "whenever another creature dies" of Necrosynthesis, the creature itself is the source.)
        var given = MTGRulesIR.Lowering.NodeWalker.Nodes(ability).OfType<GrantAbility>().SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x.Ability)).OfType<ObjectSelector>().ToHashSet();
        return (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(ability, node =>
            node is ObjectSelector { Other: true, Filter: { Kinds: [{ Value: "Creature" }] } filter } others && !given.Contains(others)
                ? others with { Other = false, Filter = filter with { With = [.. filter.With ?? [], _notTheEnchanted] } } : node);
    }
}
