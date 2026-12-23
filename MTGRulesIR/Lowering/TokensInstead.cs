using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "The first time you would create one or more tokens each turn, you may instead create that many tokens that are copies of enchanted
/// permanent" (Moonlit Meditation): when tokens are replaced is one thing, and what is created in their place is read as an effect of its own.
/// </summary>
public static class TokensInstead
{
    static readonly Regex _said = new(@"^(?:(?<while>as long as [^,.""]+), )?(?<when>if|the first time) you would create one or more tokens(?<span> each turn| during each of your turns)?, you may (?<early>instead )?(?<what>(?:choose a creature other than [^,."";]+ and )?create that many [^."";]+?)(?<late> instead)?\.?$", RegexOptions.IgnoreCase);
    static readonly Regex _chosen = new(@"^choose a creature other than (?:\{this\}|this creature) and (?<make>create that many tokens that are copies of) that creature$", RegexOptions.IgnoreCase);

    /// <param name="read">A line's abilities, if all of it is read.</param>
    public static List<Ability> Read(string text, Func<string, List<Ability>> read)
    {
        if (string.IsNullOrEmpty(text) || _said.Match(Regex.Replace(text, @" ?\([^()]*\)", "")) is not { Success: true } said
            || said.Groups["early"].Success == said.Groups["late"].Success
            || said.Groups["when"].Value.Equals("if", StringComparison.OrdinalIgnoreCase) == said.Groups["span"].Success)
            return null;
        var what = _chosen.Replace(said.Groups["what"].Value, "${make} another creature");
        if (what.StartsWith("choose", StringComparison.OrdinalIgnoreCase) || read(what + ".") is not [EffectLine { Effect: CreateTokens { Count: Special { Kind: "ThatMany" } } made }])
            return null;
        List<Condition> only = [];
        if (said.Groups["while"].Success)
        {
            if (read($"{said.Groups["while"].Value}, you have hexproof.") is not [StaticAbility { While: { } holds }])
                return null;
            only.Add(holds);
        }
        if (said.Groups["span"].Value.Contains("your", StringComparison.OrdinalIgnoreCase))
            only.Add(new ItsPhase(new PhaseRef("Turn", Whose: You)));
        if (said.Groups["span"].Success)
            only.Add(new Not(new Happened(new NamedEvent("YouCreatedTokens"), nameof(G.TurnSpan.ThisTurn))));
        return [new ReplacementAbility(new Replacement(
            new WouldHappen(You, new CreateTokens(new TokenSpec()), only.Count switch { 0 => null, 1 => only[0], _ => new And(only) }),
            new Instead(new Optional(made, You))))];
    }

    static PlayerSelector You => new(PlayerKind.You);
}
