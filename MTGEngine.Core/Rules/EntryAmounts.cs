using MTGRulesIR.Lowering;

namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// 614.12: with how many counters a permanent enters is known before it has left where it was. Golgari Grave-Troll returned from its owner's
    /// graveyard is one of the creature cards there, Realm Seekers put down from a hand one of the cards in it: the amounts that count cards of the
    /// zone it comes from are made numbers here. (From the stack nothing counts itself.)
    /// </summary>
    void CountBeforeEntering(GameObject obj, PlayerId controller, List<Effect> onEntry)
    {
        if (obj.Zone is not (Zone.Graveyard or Zone.Hand or Zone.Exile or Zone.Library))
            return;
        var from = obj.Zone.ToString();
        bool Counts(Quantity amount) => amount is not (null or Fixed) && NodeWalker.Nodes(amount).OfType<ObjectFilter>().Any(x => x.Zone?.Zone == from);
        EffectContext Now() => new(this, controller, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        for (var i = 0; i < onEntry.Count; i++)
            switch (onEntry[i])
            {
                case PutCounters { Objects: null or Self, Counters: { Count: { } count } counters } put:
                    if (Counts(count) && Quantities.Evaluate(count, Now()) is { } number)
                        onEntry[i] = put with { Counters = counters with { Count = new Fixed(number) } };
                    break;
                case LetVariable { Definition: { } definition, Effect: Sequence { Steps: var steps } } let when steps.All(x => x is PutCounters):
                    if (Counts(definition) && Quantities.Evaluate(definition, Now()) is { } value)
                        onEntry[i] = let with { Definition = new Fixed(value) };
                    break;
                // What else happens as it enters ("exile x creature cards from your graveyard") may change what is counted after it.
                default:
                    return;
            }
    }
}
