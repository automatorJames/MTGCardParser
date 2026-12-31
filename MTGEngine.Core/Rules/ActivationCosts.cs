using System.Collections.Immutable;
using MTGRulesIR.Model;

namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// "{3}, sacrifice two Treasures" (Olivia, Opulent Outlaw), "{1}, sacrifice another creature" with an Eldrazi Scion: what is to be sacrificed
    /// can't be sacrificed for mana too. Those of the player's permanents that must be kept for it: only where there are too few others.
    /// </summary>
    ImmutableHashSet<ObjectId> HeldForSacrifice(IReadOnlyCollection<Cost> costs, PlayerId player, GameObject source, int x = 0)
    {
        if (!costs.Any(c => c is PayMana))
            return null;
        ImmutableHashSet<ObjectId> held = [];
        foreach (var sacrifice in costs.OfType<ActionCost>().Select(c => c.Action).OfType<Sacrifice>())
        {
            if (sacrifice.Objects is Self && MakesManaOnceSacrificed(source))
                held = held.Add(source.Id);
            if (sacrifice.Objects is not ObjectSelector objects)
                continue;
            var needed = objects.Quantifier == Quantifier.Any ? 1 : objects.Quantifier != Quantifier.Count ? 0 : objects.Count switch
            {
                Fixed { Value: var count } => count,
                Special { Kind: "OneOrMore" } => 1,
                Variable => x,
                _ => 0,
            };
            if (needed > 0)
                held = held.Union(SacrificeCandidates(XUnbound(sacrifice), player, source.Id).Select(o => (o.Id, Spent: MakesManaOnceSacrificed(o))).OrderBy(o => o.Spent).Take(needed).Where(o => o.Spent).Select(o => o.Id));
        }
        return held.IsEmpty ? null : held;
    }

    bool MakesManaOnceSacrificed(GameObject obj) =>
        Characteristics.AbilitiesOf(State, obj).Any(a => a is ActivatedAbility { Costs: var costs, Effect: var effect } && costs.Any(c => c is ActionCost { Action: Sacrifice { Objects: null or Self } }) && IsManaEffect(effect));

    /// <summary>
    /// "Remove all +1/+1 counters: it deals X damage …, where X is the number of counters removed this way" (Catti-brie) used again before it
    /// resolved: how many the resolving one took, where the source remembers those of the last.
    /// </summary>
    void RecallCountersRemoved(StackItem item)
    {
        if (item is { Kind: StackKind.Activated, Amount: { } removed, Source: { } source } && item.Costs?.Any(c => c is ActionCost { Action: RemoveCounters { Objects: null or Self } }) == true
            && State.Object(source)?.Chosen(CountersRemoved) is { } last && last != removed.ToString())
            Emit(new ChoiceRecorded(source, CountersRemoved, removed.ToString()));
    }
}
