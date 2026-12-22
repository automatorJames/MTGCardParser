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
    static readonly Regex _except = new(@"\bcop(?:y|ies) of\b[^."";]*?, except (?:it's|they're)\b[^."";]*? and (?:it |they )?(?:has|have) (?<what>""|[^."";]+)", RegexOptions.IgnoreCase);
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

    static Sequence Folded(Sequence sequence, string what)
    {
        for (var i = 0; i + 1 < sequence.Steps.Count; i++)
        {
            if (sequence.Steps[i] is not CreateTokens { Token: TokenCopy { Exceptions.Count: > 0 } copy } create)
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
            steps[i] = create with { Token = copy with { Exceptions = [.. copy.Exceptions, more] } };
            steps.RemoveAt(i + 1);
            return new Sequence(steps);
        }
        return sequence;
    }
}
