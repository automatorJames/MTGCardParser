namespace MTGRulesIR.Lowering;

/// <summary>
/// "You may pay {x}. If you do, draw x cards. X can't be greater than the amount of life you gained this turn." (Shanna, Purifying Blade):
/// a sentence of its own that bounds what is paid, which belongs to the payment. (On a spell it stays the spell's, and bounds x as it is cast.)
/// And "you may choose both instead": how many modes may be chosen (one, or both), not a choice of its own.
/// </summary>
static class BoundedPayment
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        for (var at = 1; at < abilities.Count; at++)
            if (abilities[at] is StaticAbility { Effect: LetVariable { Effect: Sequence { Steps.Count: 0 }, Definition: Bound bound } said }
                && NodeWalker.Nodes(abilities[at - 1]).Any(PaysX))
            {
                abilities[at - 1] = (Ability)SelfReferenceRepair.Rewrite(abilities[at - 1], x => PaysX(x) ? new LetVariable((Effect)x, said.Name, bound) : x);
                abilities.RemoveAt(at--);
            }
        for (var at = 0; at < abilities.Count; at++)
            if (NodeWalker.Nodes(abilities[at]).Any(x => x is Optional { Effect: Instead { Effect: ChooseModes } }))
                abilities[at] = (Ability)SelfReferenceRepair.Rewrite(abilities[at], x => x is Optional { Effect: Instead { Effect: ChooseModes modes } instead }
                    ? modes.Count is "Both" or "Two" ? instead with { Effect = modes with { Count = "OneOrBoth" } } : instead : x);
        return abilities;
    }

    static bool PaysX(IrNode node) => node is Optional { Effect: PayCost { Cost: PayMana { Symbols: ["{x}"] } } };
}
