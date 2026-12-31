using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Each Spider and legendary creature you control" (Ultimate Spider-Man): each creature that is the one or the other. It had been read as
/// one describing word after another, each creature that is both. (Two card types, "each instant and sorcery card", are known to be either.)
/// </summary>
public static class EachOfEither
{
    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        string.IsNullOrEmpty(text) || !text.Contains(" and ", StringComparison.OrdinalIgnoreCase) ? abilities
            : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
                node is ObjectSelector { Quantifier: Quantifier.Each or Quantifier.All, Filter: { Kinds: [{ } kind], Qualifiers: { Count: > 1 } said } filter } each
                    && Pair(said, kind, text) is { } pair
                    ? each with
                    {
                        Filter = filter with
                        {
                            Qualifiers = said.Count == 2 ? null : said.Where(x => !pair.Contains(x)).ToList(),
                            With = [.. filter.With ?? [], new QualifierChoice(pair, Connective.Or)],
                        },
                    }
                    : node)).ToList();

    static List<Qualifier> Pair(IReadOnlyList<Qualifier> said, Term kind, string text)
    {
        for (var i = 0; i + 1 < said.Count; i++)
            if (!said[i].Negated && !said[i + 1].Negated && said[i].Vocabulary != said[i + 1].Vocabulary
                && Regex.IsMatch(text, $@"\b(?:each|all) {Regex.Escape(said[i].Quality)} and {Regex.Escape(said[i + 1].Quality)} {Regex.Escape(kind.Value)}s?\b", RegexOptions.IgnoreCase))
                return [said[i], said[i + 1]];
        return null;
    }
}
