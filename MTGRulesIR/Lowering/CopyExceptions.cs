using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Create a token that's a copy of that creature, except it's 1/1 and has toxic 1" (Kinzu of the Bleak Coven), "… and it has '{2},
/// {t}, sacrifice this token: you gain 3 life'" (Brenard, Ginger Sculptor): what is said after "except" belongs to the copy. The second
/// half had been read as a step of its own, which gave the keyword to nothing, or the ability to the creature that was copied.
/// And "a card of an opponent's choice" (Tasigur, Mausoleum Turnkey), where the opponent had been read as a kind of card.
/// </summary>
public static class CopyExceptions
{
    static readonly Regex _except = new(@"\bcop(?:y|ies) of\b[^."";]*?, except (?:(?:it|he|she)'s|they're|(?:its|his|her) name is)\b[^."";]*? and (?:it |they |he |she )?(?:has|have) (?<what>""|[^."";]+)", RegexOptions.IgnoreCase);
    static readonly Regex _choice = new(@"\bof an opponent's choice\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        var has = _except.Match(text);
        var choice = _choice.IsMatch(text);
        if (!has.Success && !choice)
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Sequence sequence when has.Success => Folded(sequence, has.Groups["what"].Value),
            ObjectSelector { Filter: { Qualifiers: { } asked } filter } selector when choice && asked.FirstOrDefault(x => x.Quality == "AnOpponent") is { } opponent =>
                selector with
                {
                    Quantifier = Quantifier.Any,
                    Filter = filter with
                    {
                        Qualifiers = asked.Count == 1 ? null : asked.Where(x => !ReferenceEquals(x, opponent)).ToList(),
                        With = [.. filter.With ?? [], new ChosenBy(new PlayerSelector(PlayerKind.AnyOpponent))],
                    },
                },
            _ => node,
        })).ToList();
    }

    static Effect Folded(Sequence sequence, string what)
    {
        for (var i = 0; i + 1 < sequence.Steps.Count; i++)
        {
            if (!Copies(sequence.Steps[i]))
                continue;
            var it = new Reference(null, "it");
            Effect more = sequence.Steps[i + 1] switch
            {
                Pump { Duration: null, Remove: false, Power: null, Toughness: null, Keywords: { Count: > 0 } keywords } pump
                    when what != "\"" && keywords.All(x => what.Contains(x.Keyword.ToString(), StringComparison.OrdinalIgnoreCase)) => pump with { Objects = it },
                GrantAbility { Objects: null or Reference } grant when what == "\"" => grant with { Objects = it },
                _ => null,
            };
            if (more is null)
                continue;
            var steps = sequence.Steps.ToList();
            steps.RemoveAt(i + 1);
            // "… and he has flying and this ability".
            if (i + 1 < steps.Count && steps[i + 1] is OpaqueEffect { Glyph: "SelfAbility" })
            {
                more = new Sequence([more, new GrantAbility(it, new SameAbility())]);
                steps.RemoveAt(i + 1);
            }
            steps[i] = Also(steps[i], more is Sequence both ? both.Steps : [more]);
            // (Alone again, it is the effect itself.)
            return steps.Count == 1 ? steps[0] : new Sequence(steps);
        }
        return sequence;
    }

    /// <summary>Whether a step makes a copy with exceptions: a token, or something becoming one, which its controller may have it do.</summary>
    static bool Copies(Effect step) => step switch
    {
        CreateTokens { Token: TokenCopy { Exceptions.Count: > 0 } } or BecomeCopy { Exceptions.Count: > 0 } => true,
        Optional { Effect: BecomeCopy { Exceptions.Count: > 0 } } => true,
        _ => false,
    };

    static Effect Also(Effect step, IReadOnlyList<Effect> more) => step switch
    {
        CreateTokens { Token: TokenCopy copy } create => create with { Token = copy with { Exceptions = [.. copy.Exceptions, .. more] } },
        BecomeCopy copy => copy with { Exceptions = [.. copy.Exceptions, .. more] },
        Optional { Effect: { } inner } optional => optional with { Effect = Also(inner, more) },
        _ => step,
    };
}
