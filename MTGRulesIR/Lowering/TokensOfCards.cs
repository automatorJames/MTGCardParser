using System.Text.RegularExpressions;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Tokens called by the name of a card, and what the card is in parentheses: "create a black lotus token. (it's a {0} artifact with "{t},
/// sacrifice this token: add three mana of any one color.")". What it is belongs to what is created, and its mana cost to the token.
/// </summary>
public static class TokensOfCards
{
    static readonly Regex _said = new(@"\bcreate (?<count>an?|\w+) (?<name>[a-z][a-z' -]*?) tokens?\. \((?:it's an?|they're) (?<cost>(?:\{\w+\})+) (?:(?<size>\d+/\d+) )?(?<kind>[\w ]*?(?:creature|artifact|enchantment)s?)(?: with (?<has>.+?))?\)", RegexOptions.IgnoreCase);

    static readonly (string Symbol, string Color)[] _colors = [("{w}", "white"), ("{u}", "blue"), ("{b}", "black"), ("{r}", "red"), ("{g}", "green")];

    /// <summary><paramref name="text"/> with what the token is where it is created, or null where no token is called by a card's name.</summary>
    public static string Described(string text)
    {
        if (text is null || !_said.IsMatch(text))
            return null;
        return _said.Replace(text, said =>
        {
            var (name, cost) = (said.Groups["name"].Value, said.Groups["cost"].Value.ToLowerInvariant());
            var colors = _colors.Where(x => cost.Contains(x.Symbol)).Select(x => x.Color).ToList();
            var many = said.Groups["count"].Value.ToLowerInvariant() is not ("a" or "an");
            var kind = Regex.Replace(said.Groups["kind"].Value, "s$", "");
            var has = said.Groups["has"].Value.Replace(name, "this token");
            return $"create {(many ? said.Groups["count"].Value : "a")} {(said.Groups["size"].Success ? said.Groups["size"].Value + " " : "")}{(colors.Count == 0 ? "colorless" : string.Join(" and ", colors))} {kind} token{(many ? "s" : "")} named {name}"
                + (has.Length == 0 ? "." : $" with {has}{(has.EndsWith('"') || has.EndsWith('.') ? "" : ".")}");
        });
    }

    /// <summary>The tokens so called, with the mana costs of their cards.</summary>
    public static List<Ability> Costed(List<Ability> abilities, string text)
    {
        if (text is null || abilities is null)
            return abilities;
        var costs = _said.Matches(text).ToDictionary(x => x.Groups["name"].Value.ToLowerInvariant(), x => x.Groups["cost"].Value.ToUpperInvariant());
        return costs.Count == 0 ? abilities : abilities.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node =>
            node is TokenSpec { Name: { } name } token && costs.TryGetValue(name.Trim().ToLowerInvariant(), out var cost) ? token with { ManaCost = cost } : node)).ToList();
    }
}
