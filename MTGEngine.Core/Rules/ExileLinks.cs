namespace MTGEngine.Core;

/// <summary>Which cards are "exiled with" a permanent: what it exiled as the object it is, not in an earlier life (400.7).</summary>
public static class ExileLinks
{
    /// <summary>
    /// The links from <paramref name="source"/> to the cards it exiled. A permanent that left and came back is a new object, with nothing
    /// exiled yet (Veteran Survivor, a Champion of the Weird returned to play); what outlives the move from one zone to the next stays:
    /// what the spell it was exiled as its cost (Fear of Abduction), and, for an ability that triggered as it left, what it had exiled by
    /// then, whatever has become of it since. That ability goes by the object it triggered from, known from the item resolving.
    /// </summary>
    public static IEnumerable<ExileLink> Of(GameState state, ObjectId? source, EffectContext ctx = null)
    {
        if (source is not { } holder || state.ExileLinkList.Count == 0)
            return [];
        var life = ctx?.Game is { ResolvingItem: >= 0 } game && state.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem) is { SourceZoneChanges: >= 0 and var then } item && item.Source == holder
            ? then : state.Object(holder)?.ZoneChangeCount;
        // (Coming back takes two moves at least: to a zone and from it.)
        return state.ExileLinkList.Where(x => x.Source == holder && (life is not { } now || Math.Abs(now - x.SourceZoneChanges) <= 1));
    }
}
