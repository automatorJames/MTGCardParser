using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "{x}{g}: until end of turn, this land becomes an x/x …. X can't be 0" (Lair of the Hydra): a limit of the ability the line
/// states, beside any other it has, or of casting the spell (Mind Grind) or kicking it (Thieving Skydiver). A suspend cost and a flashback cost with x are never paid for 0.
/// </summary>
public static class XNotZero
{
    const string Kind = "XCantBeZero";
    static readonly Regex _said = new(@"\bx can(?:'|’)t be 0\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_said.IsMatch(text) || abilities.OfType<ActivationLimits>().Any(x => x.Timings.Any(t => t.Kind == Kind)))
            return abilities;
        var result = abilities.ToList();
        var activated = result.FindIndex(x => x is ActivatedAbility);
        if (activated >= 0)
        {
            // The engine reads the limits that stand right after the ability, all in one.
            if (result.ElementAtOrDefault(activated + 1) is ActivationLimits { ForCasting: false } limits)
                result[activated + 1] = limits with { Timings = [.. limits.Timings, new Timing(Kind)] };
            else
                result.Insert(activated + 1, new ActivationLimits([new Timing(Kind)]));
        }
        // (On a line of its own, Ertai's Meddling, as well.)
        else if ((result.Count == 0 || result.Any(x => x is SpellAbility)) && !result.Any(x => x is KeywordLine))
            result.Add(new ActivationLimits([new Timing(Kind)], ForCasting: true));
        else if (result.OfType<KeywordLine>().Any(x => x.Keywords.Any(k => k.Keyword == "Kicker")))
            result.Add(new ActivationLimits([new Timing(Kind, Keyword: "Kicker")], ForCasting: true));
        return result;
    }
}
