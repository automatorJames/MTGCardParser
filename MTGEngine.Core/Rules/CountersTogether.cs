namespace MTGEngine.Core;

/// <summary>
/// "Whenever you put one or more counters on …": counters of several kinds put on one object together ("put a +1/+1 counter and a lifelink
/// counter on target creature") are one event, though each kind has a <see cref="CountersChanged"/> of its own.
/// </summary>
public static class CountersTogether
{
    static bool OfAnyKind(Event trigger) => trigger is EffectEvent { Effect: PutCounters { Counters: null or { Kind: null } } }
        or ObjectEvent { Events: ["CountersPut"], Counters: null or { Kind: null } };

    /// <summary>Makes one trigger of those an ability has for each kind; one it has twice over (an additional time) stays twice.</summary>
    public static void Join(List<PendingTrigger> triggered)
    {
        List<(int At, HashSet<string> Kinds)> firsts = [];
        for (var i = 0; i < triggered.Count; i++)
        {
            if (triggered[i] is not { CounterKind: { } kind } more || !OfAnyKind(more.Ability.Trigger))
                continue;
            if (firsts.FirstOrDefault(x => triggered[x.At] is var first && first.Source.Id == more.Source.Id && first.AbilityIndex == more.AbilityIndex
                && first.Subject == more.Subject && first.Bound == more.Bound && !x.Kinds.Contains(kind)) is not { Kinds: { } kinds } found)
            {
                firsts.Add((i, [kind]));
                continue;
            }
            var one = triggered[found.At];
            triggered[found.At] = one with { Ability = one.Ability with { Effect = Both(one, more) }, Amount = (one.Amount ?? 1) + (more.Amount ?? 1) };
            kinds.Add(kind);
            triggered.RemoveAt(i--);
        }
    }

    /// <summary>"One of each of those kinds", "the same number and kind of counters": what each kind put gives, on the one target there is.</summary>
    static Effect Both(PendingTrigger one, PendingTrigger more) => (one.Ability.Effect, more.Ability.Effect) switch
    {
        (Optional { Effect: var given } may, Optional { Effect: PutCounters also }) => may with { Effect = With(given, one.Amount, also, more.Amount) },
        (var given, PutCounters also) => With(given, one.Amount, also, more.Amount),
        (var same, _) => same,
    };

    static Effect With(Effect given, int? amount, PutCounters also, int? alsoAmount)
    {
        var steps = given is Sequence { Steps: var before } ? before : [given];
        if (steps.OfType<PutCounters>().Any(x => x.Counters?.Kind == also.Counters?.Kind))
            return given;
        var again = also.Objects is ObjectSelector { Quantifier: Quantifier.Target, Binding: { } target } ? also with { Objects = new Reference(target, "that creature") } : also;
        return new Sequence([.. steps.Select(x => x is PutCounters put ? Counted(put, amount) : x), Counted(again, alsoAmount)]);
    }

    static PutCounters Counted(PutCounters put, int? amount) =>
        put.Counters is { Count: Special { Kind: "ThatMany" } } counters && amount is { } number ? put with { Counters = counters with { Count = new Fixed(number) } } : put;
}
