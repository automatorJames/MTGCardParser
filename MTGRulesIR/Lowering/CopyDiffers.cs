using System.Globalization;
using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "… enter as a copy of a permanent you control, except it's legendary and snow in addition to its other types and, if it's a creature, it
/// enters with two additional +1/+1 counters on it and has changeling" (Moritte of the Frost): the copy is read without what it differs in, and
/// each way it differs is read as the only one, so that any of them go together in any number.
/// </summary>
public static class CopyDiffers
{
    static readonly Regex _except = new(@"\bcop(?:y|ies) of [^."";]*?(?<at>,? except )(?=\S)", RegexOptions.IgnoreCase);
    // Where one more way begins.
    static readonly Regex _next = new(@"(?<!(?:^|, | and,? )if it's an? \w+)(?:, and |, | and,? )(?=(?:if it's an? \w+, )?(?:(?:it|they|he|she)(?:'s|'re| )|the (?:copy|tokens?) |(?:its|their|his|her) (?:name|power|toughness|starting)|(?:has|have|is|are|isn't|aren't|loses?|enters?)\b))", RegexOptions.IgnoreCase);
    static readonly Regex _kind = new(@"\bif it's an? (?<kind>creature|planeswalker|artifact|enchantment|land)\b", RegexOptions.IgnoreCase);
    static readonly Regex _name = new(@"^(?:its|their|his|her) name is (?<name>[^,.""]+)$", RegexOptions.IgnoreCase);
    static readonly Regex _named = new(@"^(?<what>.+?) named (?<name>[^,.""]+)$", RegexOptions.IgnoreCase);
    static readonly Regex _supertypes = new(@"^(?:it|he|she|they)(?:'s|'re) (?<one>legendary|snow|basic) and (?<other>legendary|snow|basic) in addition to (?:its|his|her|their) other types$", RegexOptions.IgnoreCase);
    static readonly Regex _color = new(@"^(?:it|he|she) doesn't copy that \w+'s color$", RegexOptions.IgnoreCase);
    static readonly Regex _loses = new(@"^(?:it|he|she) loses all other card types$", RegexOptions.IgnoreCase);

    static readonly Regex _frame = new(@"^create (?:two tokens that are copies|a token that's a copy) of target creature, except ", RegexOptions.IgnoreCase);

    /// <param name="read">A line's abilities, if all of it is read.</param>
    /// <param name="own">What the card is called, short.</param>
    public static List<Ability> Read(string text, string own, Func<string, List<Ability>> read)
    {
        // (A frame it reads a difference in isn't taken apart again.)
        if (string.IsNullOrEmpty(text) || _frame.IsMatch(text))
            return null;
        var said = Regex.Replace(text, @" ?\([^()]*\)", "");
        if (_except.Matches(said).Where(x => !InQuotes(said, x.Index)).ToList() is not [var except])
            return null;
        var from = except.Index + except.Length;
        var to = End(said, from);
        if (Differences(said[from..to].TrimEnd('.', ' '), own, read) is not { Count: > 0 } differences
            || read(said[..except.Groups["at"].Index] + "." + said[to..].TrimStart('.')) is not { } abilities)
            return null;
        var copies = 0;
        var whole = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            switch (node)
            {
                case BecomeCopy copy:
                    copies++;
                    return copy with { Exceptions = differences };
                case TokenCopy copy:
                    copies++;
                    return copy with { Exceptions = differences };
                default:
                    return node;
            }
        })).ToList();
        return copies == 1 ? whole : null;
    }

    /// <summary>Whether a copy is said to differ in more ways than were read of it.</summary>
    public static bool Misses(string text, IReadOnlyList<Ability> abilities)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains("except", StringComparison.OrdinalIgnoreCase))
            return false;
        var said = Regex.Replace(text, @" ?\([^()]*\)", "");
        if (_except.Matches(said).Where(x => !InQuotes(said, x.Index)).ToList() is not [var except])
            return false;
        var from = except.Index + except.Length;
        var ways = 1 + _next.Matches(said[from..End(said, from)]).Count(x => !InQuotes(said, from + x.Index));
        var read = abilities.SelectMany(NodeWalker.Nodes).Select(x => x switch { BecomeCopy copy => copy.Exceptions ?? [], TokenCopy copy => copy.Exceptions ?? [], _ => null }).Where(x => x is not null).ToList();
        return read is [var exceptions] && exceptions.Sum(Count) < ways;

        static int Count(Effect effect) => effect switch { Sequence steps => steps.Steps.Sum(Count), Conditional { Then: { } then } => Count(then), _ => 1 };
    }

    static bool InQuotes(string said, int at) => said[..at].Count(x => x == '"') % 2 != 0;

    /// <summary>Where the sentence ends, whose quoted abilities may have sentences of their own.</summary>
    static int End(string said, int from)
    {
        var quoted = false;
        for (var i = from; i < said.Length; i++)
        {
            if (said[i] == '"')
            {
                if (quoted && said[i - 1] == '.' && (i + 1 == said.Length || said[i + 1] == ' ') && !Regex.IsMatch(said[(i + 1)..], @"^ and\b"))
                    return i + 1;
                quoted = !quoted;
            }
            else if (said[i] == '.' && !quoted)
                return i;
        }
        return said.Length;
    }

    static List<Effect> Differences(string said, string own, Func<string, List<Ability>> read)
    {
        List<Effect> all = [];
        List<Effect> under = null;
        Condition only = null;
        var start = 0;
        var parts = new List<string>();
        foreach (Match next in _next.Matches(said))
            if (!InQuotes(said, next.Index))
            {
                parts.Add(said[start..next.Index]);
                start = next.Index + next.Length;
            }
        parts.Add(said[start..]);
        foreach (var part in parts)
        {
            var one = part.Trim(' ', ',');
            // "If it's a creature, it enters with … and has changeling": all of what follows.
            if (_kind.Match(one) is { Success: true, Index: 0 } first && one.Length > first.Length && one[first.Length] == ',')
            {
                (only, under) = (new IsKind(It, [Kind(first)]), []);
                one = one[(first.Length + 1)..].Trim();
            }
            // "It enters with an additional loyalty counter on it if it's a planeswalker".
            Condition alone = null;
            if (_kind.Match(one) is { Success: true, Index: > 0 } last && last.Index + last.Length == one.Length)
                (alone, one) = (new IsKind(It, [Kind(last)]), one[..last.Index].Trim());
            if (Regex.IsMatch(one, @"^(?:has|have|is|are|isn't|aren't|loses?|enters?)\b", RegexOptions.IgnoreCase))
                one = (Regex.IsMatch(one, @"^(?:have|are|aren't|lose|enter)\b", RegexOptions.IgnoreCase) ? "they " : "it ") + one;
            if (_loses.IsMatch(one))
            {
                // It has no other: what it is takes their place already.
                if (!all.SelectMany(NodeWalker.Nodes).Any(x => x is Animate { Types.Count: > 0, InAddition: false }))
                    return null;
                continue;
            }
            if (Difference(one, own, read) is not { } effects)
                return null;
            if (alone is not null)
                effects = [new Conditional(alone, Together(effects))];
            (under ?? all).AddRange(effects);
        }
        if (under is { Count: > 0 })
            all.Add(new Conditional(only, Together(under)));
        return all;
    }

    static List<Effect> Difference(string said, string own, Func<string, List<Ability>> read)
    {
        if (_name.Match(said) is { Success: true } name)
            return [Called(name.Groups["name"].Value, own)];
        if (_color.IsMatch(said))
            return [new KeepsColor()];
        if (_supertypes.Match(said) is { Success: true } two)
            return [new BecomesAspect(It, [Supertype(two.Groups["one"].Value), Supertype(two.Groups["other"].Value)], InAddition: true)];
        if (_named.Match(said) is { Success: true } named)
            return Difference(named.Groups["what"].Value, own, read) is { } what ? [.. what, Called(named.Groups["name"].Value, own)] : null;
        var many = Regex.IsMatch(said, @"^(?:they|the tokens)\b", RegexOptions.IgnoreCase);
        // "It is a mutant", "it isn't legendary".
        said = Regex.Replace(said, @"^(it|he|she) is (?=an? )", "$1's ", RegexOptions.IgnoreCase);
        said = Regex.Replace(said, @"^(?:he|she)\b", "it", RegexOptions.IgnoreCase);
        // What is said of several tokens is said of each.
        if (many && Difference(Regex.Replace(Regex.Replace(said, @"^(?:they|the tokens)(?='| )", "it", RegexOptions.IgnoreCase), @"^it(?:'re| (?<verb>have|are|aren't|lose|enter))\b",
                x => x.Groups["verb"].Value.ToLowerInvariant() switch { "have" => "it has", "aren't" => "it isn't", "lose" => "it loses", "enter" => "it enters", _ => "it's" }), own, read) is { } ofEach)
            return ofEach;
        var frame = $"create {(many ? "two tokens that are copies" : "a token that's a copy")} of target creature, except {said}{(said.EndsWith('"') ? "" : ".")}";
        return read(frame) is { } abilities && abilities.SelectMany(NodeWalker.Nodes).OfType<TokenCopy>().ToList() is [{ Exceptions: { Count: > 0 } exceptions }]
            // (A step of its own after it would be something read apart from the copy.)
            && abilities is [EffectLine { Effect: CreateTokens } or SpellAbility { Effect: CreateTokens }] ? exceptions.SelectMany(x => x is Sequence steps ? steps.Steps : [x]).ToList() : null;
    }

    static Reference It => new(null, "it");

    static Term Kind(Match match) => new(Title(match.Groups["kind"].Value), nameof(G.CardType));

    static Term Supertype(string said) => new(Title(said), nameof(G.Supertype));

    // (Of a name that has the card's own in it: "mishra's warform".)
    static KeepsName Called(string name, string own) => name == "{this}" ? new KeepsName() : new KeepsName(Title(name.Replace("{this}", own)));

    static string Title(string said) => string.Join(" ", said.Split(' ').Select(x => x.Length == 0 || x is "of" or "the" or "and" or "a" ? x : char.ToUpper(x[0], CultureInfo.InvariantCulture) + x[1..]));

    static Effect Together(List<Effect> effects) => effects is [var alone] ? alone : new Sequence(effects);
}
