using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Whenever …, you may gain that much life. Do this only once each turn" (Earth Kingdom General): what is limited is doing it, not
/// triggering, so declining leaves it open for the next time that turn. "This ability triggers only once each turn" is the other limit.
/// ("You may cast …. If that spell would be put into your graveyard, exile it instead. Do this only once each turn", Emet-Selch: the sentence between is no ability of its own.)
/// </summary>
public static class DoneOnce
{
    static readonly Regex _doThis = new(@"\bdo this only once each turn\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_doThis.IsMatch(text))
            return abilities;
        for (var i = 1; i < abilities.Count; i++)
            if (abilities[i] is ActivationLimits { Timings: [{ Kind: nameof(TimingKind.OnceEachTurn) } once] } limits && abilities.Take(i).LastOrDefault(x => x is not ReplacementAbility) is { } limited
                && NodeWalker.Nodes(limited).OfType<TriggeredAbility>().Any() && NodeWalker.Nodes(limited).OfType<Optional>().Any())
                abilities = [.. abilities.Take(i), limits with { Timings = [once with { Kind = nameof(TimingKind.DoneOnceEachTurn) }] }, .. abilities.Skip(i + 1)];
        return abilities;
    }
}
