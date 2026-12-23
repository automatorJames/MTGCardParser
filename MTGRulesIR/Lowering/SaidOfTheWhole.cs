using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Words that hold for more of the sentence than the step they were put with.
/// <para>"You may search your library for a card, reveal it, then shuffle and put it on top" (Silver Deputy): all of it is what you may do. Who didn't search had shuffled all the same.</para>
/// <para>"Target player draws X cards, this deals X damage to any target, and you gain X life, where X is …" (Together as One): X is that in every step that says it, and only the last had known.</para>
/// <para>"Whenever you discard a card, if it has madness" (Anje Falkenrath) asks what the card has, not whether it was given it.</para>
/// </summary>
public static class SaidOfTheWhole
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Sequence sequence => Defined(Searched(sequence)),
            TriggeredAbility { If: Did { Effect: Pump { Objects: Reference it, Keywords: { Count: > 0 } keywords, Power: null, Toughness: null, Duration: null } } } triggered =>
                triggered with { If = new HasKeywordsCondition(it, [.. keywords.Select(x => x.Keyword)]) },
            _ => node,
        })).ToList();

    static Effect Searched(Sequence sequence)
    {
        var steps = sequence.Steps.ToList();
        var at = steps.FindIndex(x => x is Optional { Effect: SearchLibrary { Ending: null } });
        var shuffled = at < 0 ? -1 : steps.FindIndex(at, x => x is Shuffle);
        if (shuffled < 0 || steps.Skip(at + 1).Take(shuffled - at - 1).Any(x => x is not (ChangeZone or Reveal)))
            return sequence;
        // "Then shuffle and put it on top": still that card.
        if (steps.ElementAtOrDefault(shuffled + 1) is ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Those } or Reference })
            shuffled++;
        var may = (Optional)steps[at];
        steps[at] = may with { Effect = new Sequence([may.Effect, .. steps.Skip(at + 1).Take(shuffled - at)]) };
        steps.RemoveRange(at + 1, shuffled - at);
        return steps.Count == 1 ? steps[0] : new Sequence(steps);
    }

    static Effect Defined(Effect effect)
    {
        if (effect is not Sequence sequence)
            return effect;
        var steps = sequence.Steps.ToList();
        var last = steps.Count - 1;
        // ("… then you may put a permanent card with mana value X or less …, where X is …": Venom, Lethal Protector.)
        var chosen = steps.LastOrDefault() as Optional;
        if (last < 1 || (chosen?.Effect ?? steps[last]) is not LetVariable { Effect: { } own } let)
            return sequence;
        var first = steps.FindIndex(x => NodeWalker.Nodes(x).Any(y => y is Variable known && known.Name == let.Name));
        if (first < 0 || first == last || NodeWalker.Nodes(sequence).OfType<LetVariable>().Count() > 1)
            return sequence;
        var whole = let with { Effect = new Sequence([.. steps.Skip(first).Take(last - first), chosen is null ? own : chosen with { Effect = own }]) };
        return first == 0 ? whole : new Sequence([.. steps.Take(first), whole]);
    }
}
