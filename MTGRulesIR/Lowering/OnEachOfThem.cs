using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Exile the top card of each player's library and put a fetch counter on each of them" (Pako, Arcane Retriever), "exile that many cards
/// from the top of your library face down. Put an intel counter on each of them" (Flamewar): the counters go on what was exiled just
/// before. "Them" had been tied to the creature whose ability it is.
/// </summary>
public static class OnEachOfThem
{
    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (text is null || !Regex.IsMatch(text, @"\bcounters? on each of them\b", RegexOptions.IgnoreCase))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Sequence { Steps: { } steps } sequence && steps.Where((_, i) => Misplaced(steps, i)).Any()
                ? sequence with { Steps = steps.Select((step, i) => Misplaced(steps, i) ? (PutCounters)step with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter()) } : step).ToList() }
                : node)).ToList();
    }

    static bool Misplaced(IReadOnlyList<Effect> steps, int at) =>
        at > 0 && steps[at] is PutCounters { Objects: Self } && steps[at - 1] is Exile { Objects: ObjectSelector };
}
