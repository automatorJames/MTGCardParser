using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// "Whenever a creature dealt damage this way dies this turn, …" (Ghired's Belligerence, Skeletonize, Reckless Blaze): the trigger a spell sets up
/// after its damage is about the creatures it damaged, fixed then. Before, any creature that died set it off.
/// </summary>
static class DamagedThisWay
{
    const string Quality = "DealtDamageThisWay";

    public static bool Named(Event when) => NodeWalker.Nodes(when).OfType<Qualifier>().Any(x => x is { Quality: Quality, Negated: false });

    /// <summary>The event with those creatures in place of the words; the event itself where it doesn't say them.</summary>
    public static Event Fixed(Event when, EffectContext ctx)
    {
        if (!Named(when))
            return when;
        var damaged = new PinnedObjects([.. ctx.State.ThisTurnEventList.OfType<DamageDealt>().Where(x => x.Source == ctx.Source && x.Target.IsObject && x.Amount > 0).Select(x => x.Target.Object.Value).Distinct()]);
        return (Event)SelfReferenceRepair.Rewrite(when, x => x is ObjectFilter { Qualifiers: { } qualifiers } filter && qualifiers.Any(q => q is { Quality: Quality, Negated: false })
            ? filter with { Qualifiers = [.. qualifiers.Where(q => q.Quality != Quality)], With = [.. filter.With ?? [], new Related(Relation.Among, damaged)] } : x);
    }
}
