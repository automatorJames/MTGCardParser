namespace MTGEngine.Core;

public static partial class Triggers
{
    /// <summary>
    /// What a spell that set off "whenever you cast a spell that targets only a single creature" was aimed at, of what the trigger names:
    /// noted as it triggers, since the targets may be changed, and the spell be gone, before it resolves.
    /// </summary>
    static ImmutableList<TargetRef> AimedAt(IEnumerable<ObjectFilter> filters, StackItem cast, GameState state, GameObject source)
    {
        var named = filters.SelectMany(x => x?.With ?? []).OfType<Targeting>().Select(x => x.Target).OfType<ObjectSelector>().ToList();
        return named.Count == 0 ? null : [.. cast.Targets.Distinct().Where(x => x.IsObject && state.Object(x.Object.Value) is { } hit
            && named.Any(n => Filters.Matches(state, n.Filter, hit, source.Controller, source.Id, n.Other ? source.Id : null)))];
    }
}

public static partial class Resolver
{
    /// <summary>What is bound in a trigger about a spell for what that spell was aimed at (Triggers.AimedAt).</summary>
    public const string SpellsTargets = "#spellstargets";

    static readonly string[] _permanentWords = ["creature", "artifact", "permanent", "land", "enchantment", "planeswalker"];

    /// <summary>
    /// "Whenever you cast a spell that targets only a single creature, gain control of that creature": the creature, not the spell the trigger is
    /// about; and "it" once the effect has acted on that creature ("untap that creature and it gains haste").
    /// </summary>
    static ImmutableList<TargetRef> SpellTargetNamed(Reference reference, EffectContext ctx)
    {
        if (!ctx.Binds.TryGetValue(SpellsTargets, out var aimedAt) || reference.Text is not { } text)
            return null;
        if (text is "it" or "its" or "them" or "they")
            return ctx.Last is { Count: > 0 } last && last.All(aimedAt.Contains) ? last : null;
        return (text.StartsWith("that ", StringComparison.Ordinal) || text.StartsWith("those ", StringComparison.Ordinal))
            && _permanentWords.Any(text.Contains) && !text.Contains("spell") && !text.Contains("card") ? aimedAt : null;
    }
}
