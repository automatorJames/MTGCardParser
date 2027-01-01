using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "{x}{g}: until end of turn, this land becomes an x/x …. X can't be 0" (Lair of the Hydra): a limit of the ability the line
/// states, beside any other it has, or of casting the spell (Mind Grind), kicking it (Thieving Skydiver) or casting it for its flashback cost (Light Up the Night). A suspend cost with x is never paid for 0.
/// </summary>
public static class XNotZero
{
    const string Kind = "XCantBeZero";
    static readonly Regex _said = new(@"\bx can(?:'|’)t be 0\b", RegexOptions.IgnoreCase);

    /// <summary>"{X}, remove X +1/+1 counters: choose one — • Put X +1/+1 counters on target creature. X can't be 0. • …" (Marath): said of every mode, so of the ability.</summary>
    public static List<LineRules> SaidOfEachMode(List<LineRules> lines)
    {
        for (var i = 0; i < lines.Count; i++)
            if (lines[i].Abilities.Any(x => x is ActivatedAbility { Effect: ChooseModes })
                && lines.Skip(i + 1).TakeWhile(x => x.Abilities is [Mode]).ToList() is { Count: > 0 } modes && modes.All(x => _said.IsMatch(x.Text)))
                lines[i] = lines[i] with { Abilities = Restore([.. lines[i].Abilities], "X can't be 0") };
        return lines;
    }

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
        else if (result.OfType<KeywordLine>().SelectMany(x => x.Keywords).FirstOrDefault(k => k.Keyword is "Kicker" or "Flashback") is { } paid)
            result.Add(new ActivationLimits([new Timing(Kind, Keyword: paid.Keyword)], ForCasting: true));
        return result;
    }
}
