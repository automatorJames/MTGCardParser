using System.Collections.Immutable;

namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// What a resolving spell or ability gives a permanent, without the keywords that can't be had by it now ("can't have or gain deathtouch"):
    /// that part of it never applies, not even once the rule is gone (113.11). Null where all of it does.
    /// </summary>
    TemporaryEffect WithoutBarred(TemporaryEffect giving)
    {
        if (State.Object(giving.Target) is not { Zone: Zone.Battlefield } permanent)
            return null;
        var barred = State.Temporary.Where(x => x.Target == giving.Target && x.CantHaveKeywords.Count > 0 && x.ActiveIn(State)).SelectMany(x => x.CantHaveKeywords)
            .Concat(Characteristics.ActiveStatics(State)
                .Where(x => x.Effect is CantHaveKeywords cant && (cant.Objects is null or Self ? x.Source.Id == permanent.Id : Characteristics.Covers(State, cant.Objects, x.Source, permanent)))
                .SelectMany(x => ((CantHaveKeywords)x.Effect).Keywords.Select(CardDefinition.Normalize)))
            .ToHashSet();
        return barred.Count > 0 && giving.Keywords.Any(x => barred.Contains(CardDefinition.Normalize(x)))
            ? giving with { Keywords = giving.Keywords.RemoveAll(x => barred.Contains(CardDefinition.Normalize(x))) }
            : null;
    }
}
