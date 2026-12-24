using System.Text.RegularExpressions;

namespace MTGEngine.Core;

/// <summary>
/// The words of a choice's options where the choice has no better: the names the printed line gives them ("choose friend or foe",
/// "faces a villainous choice — they lose 5 life, or …"), else what each does, said from its nodes. A player was shown
/// "Skip|Skip|Skip" (Fatespinner) and "CreateTokens|CreateTokens" (Tireless Provisioner).
/// </summary>
static class ChoiceWords
{
    /// <summary>The labels as they are when each says something of its own, else the options said anew.</summary>
    public static ImmutableList<string> Clear(ImmutableList<string> labels, IReadOnlyList<Effect> options, string line, bool whole)
    {
        if (whole && Villainous(line, options.Count) is { } faced)
            return faced;
        if (labels.Distinct().Count() == labels.Count && !labels.Where((x, i) => i < options.Count && x == options[i].GetType().Name && options[i] is not (Tap or Untap)).Any())
            return labels;
        if (whole && Named(line, options.Count) is { } names)
            return names;
        var said = options.Select((x, i) => Say(x) is { } words ? Upper(words) : labels[i]).ToImmutableList();
        return said.Distinct().Count() >= labels.Distinct().Count() ? said : labels;
    }

    /// <summary>"That player faces a villainous choice — that player sacrifices a creature, or you create a 3/3 black dalek …": its two parts.</summary>
    static ImmutableList<string> Villainous(string line, int count)
    {
        const string Faces = "villainous choice — ";
        if (line is null || line.IndexOf(Faces, StringComparison.OrdinalIgnoreCase) is not (>= 0 and var at))
            return null;
        var parts = line[(at + Faces.Length)..].Split(". ")[0].TrimEnd('.').Split(", or ");
        return parts.Length == count ? [.. parts.Select(Upper)] : null;
    }

    /// <summary>"Choose friend or foe", "chooses money, friends, or secrets", "chooses draw step, main phase, or combat phase": the names, of a word or two each.</summary>
    static ImmutableList<string> Named(string line, int count)
    {
        if (line is null || count < 2)
            return null;
        const string Name = "\"?([a-z]+(?: [a-z]+)?)\"?";
        var between = count == 2 ? " or " : ",? or ";
        var pattern = @"\bchooses? " + string.Join(", ", Enumerable.Repeat(Name, count - 1)) + between + "\"?([a-z]+(?: (?:step|phase))?)\\b";
        return Regex.Match(line, pattern, RegexOptions.IgnoreCase) is { Success: true } match && !match.Groups.Values.Skip(1).Any(x => Regex.IsMatch(x.Value, @"^(a|an|the|target|up|one|any)\b"))
            ? [.. match.Groups.Values.Skip(1).Select(x => Upper(x.Value))] : null;
    }

    /// <summary>
    /// "Whenever a creature an opponent controls dies, they may pay 3 life. If they don't, return that card under your control", said to
    /// that opponent: "you may pay 3 life. If you don't, return that card under your opponent's control". What isn't of that shape stays as it is.
    /// </summary>
    public static string ToTheOther(string sentence)
    {
        const string They = "they|that player|the player|its controller|that creature's controller|that spell's controller|that permanent's controller|defending player|target opponent";
        if (sentence is null || Regex.Match(sentence.TrimStart(), $@"^(?:[^.]*,\s*)?(?:{They}) (may\b.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline) is not { Success: true } offered)
            return sentence;
        var said = offered.Groups[1].Value;
        // The other player first (whose ability it is), then the one asked.
        said = Regex.Replace(said, @"\byou don't\b", "your opponent doesn't", RegexOptions.IgnoreCase);
        said = Regex.Replace(said, @"\byou (may|can|can't|control)\b", x => "your opponent " + (x.Groups[1].Value == "control" ? "controls" : x.Groups[1].Value), RegexOptions.IgnoreCase);
        said = Regex.Replace(said, @"\byou ([a-z]+)\b", x => "your opponent " + x.Groups[1].Value + (Regex.IsMatch(x.Groups[1].Value, "(s|sh|ch|x)$") ? "es" : "s"), RegexOptions.IgnoreCase);
        said = Regex.Replace(said, @"\byour(?! opponent)\b", "your opponent's", RegexOptions.IgnoreCase);
        said = Regex.Replace(said, @"\byou\b", "your opponent", RegexOptions.IgnoreCase);
        const string One = "they|that player|the player";
        said = Regex.Replace(said, $@"\b(?:{One}) (?:does|do)\b", "you do", RegexOptions.IgnoreCase);
        said = Regex.Replace(said, $@"\b(?:{One}) (?:doesn't|don't)\b", "you don't", RegexOptions.IgnoreCase);
        said = Regex.Replace(said, @"\b(?:that|the) player ([a-z]+?)s\b", "you $1", RegexOptions.IgnoreCase);
        said = Regex.Replace(said, $@"\b(?:{One})\b", "you", RegexOptions.IgnoreCase);
        said = Regex.Replace(said, @"\btheir\b", "your", RegexOptions.IgnoreCase);
        return "you " + said;
    }

    static string Upper(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    static string Say(Effect effect) => effect switch
    {
        Sequence { Steps: { Count: > 0 } steps } => string.Join(", then ", steps.Select(Say).Where(x => x is not null).Take(2)) is { Length: > 0 } both ? both : null,
        Optional { Effect: var may } => Say(may) is { } offered ? "may " + offered : null,
        Conditional { Then: var then } => Say(then),
        LetVariable { Effect: var let } => Say(let),
        // "Choose a player. They put two +1/+1 counters …" (Gluntch): whose turn it is to do it is all the options differ in.
        PlayerDoes { Player: PlayerSelector { Kind: var who }, Effect: var does } when Say(does) is { } done => who is PlayerKind.You ? $"you {done}" : who is PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents ? $"opponent: {done}" : done,
        PlayerDoes { Effect: var does } => Say(does),
        CreateTokens { Token: TokenCopy } => "create a token that's a copy",
        CreateTokens { Token: TokenSpec token, Count: var count } => $"create {Many(count)} {Token(token)} token{(One(count) ? "" : "s")}{(token.Predefined is null ? With(token.Keywords) : "")}",
        Animate become => $"become {Body(become.BaseStats?.Power ?? become.Power, become.BaseStats?.Toughness ?? become.Toughness, become.Colors, become.Subtypes, become.Types, become.Keywords)}",
        Pump { BaseStats: { } stats } => $"base power and toughness {Number(stats.Power)}/{Number(stats.Toughness)}",
        BecomesAspect { Aspects: { Count: > 0 } aspects } => $"become {string.Join(" ", aspects.Select(x => Words(x.Value)))}",
        PutCounters { Counters: { } put } => put.Kind == "OfTheChosenKind" ? "put another of those counters" : $"put {Many(put.Count)} {Words(put.Kind)} counter{(One(put.Count) ? "" : "s")}",
        RemoveCounters { Counters: { } off } => off.Kind == "OfTheChosenKind" ? "remove that counter" : $"remove {Many(off.Count)} {Words(off.Kind)} counter{(One(off.Count) ? "" : "s")}",
        Destroy destroy => $"destroy {Things(destroy.Objects)}",
        Sacrifice sacrifice => $"sacrifice {Things(sacrifice.Objects)}",
        Skip { Phase.Phase: { } phase } => $"skip the {Words(phase)}",
        LoseLife { Amount: var lost } => One(lost) || lost is Fixed ? $"lose {Number(lost)} life" : "lose life",
        GainLife { Amount: Fixed gained } => $"gain {Number(gained)} life",
        Draw { Count: var drawn } => One(drawn) ? "draw a card" : $"draw {Many(drawn)} cards",
        Discard { Count: var thrown } => thrown is Special { Kind: "All" } ? "discard the hand" : One(thrown) ? "discard a card" : $"discard {Many(thrown)} cards",
        DealDamage { Portions: [{ Amount: var amount, To: var to }] } => (amount is Fixed ? $"deal {Number(amount)} damage" : "deal damage") + (to is ObjectSelector ? $" to {Things(to)}" : ""),
        SearchLibrary { Wanted: [var wanted, ..] } => $"search the library for {Things(wanted)}",
        ShuffleInto shuffled => $"shuffle {Things(shuffled.Cards)} into the library",
        UnlockDoors => "unlock a door",
        ChangeZone { To.Zone: { } zone } moved => $"put {Things(moved.Objects)}{From(moved.Objects)} {(zone is "Battlefield" ? "onto the battlefield" : $"into {Words(zone)}")}",
        ChooseCards chosen => $"choose {(chosen.From is ObjectSelector { Filter: { } among } ? Kind(among, false) : "a card")}{From(chosen.From)}",
        _ => null,
    };

    static string From(Selector objects) => (objects as ObjectSelector)?.Filter?.Zone?.Zone switch
    {
        null or "Battlefield" => "",
        "OutsideTheGame" => " from outside the game",
        var zone => $" from {Words(zone)}",
    };

    static string Things(Selector objects) => objects is ObjectSelector { Filter: { } filter } selector
        ? selector.Quantifier switch
        {
            Quantifier.All => $"all {Kind(filter, true)}",
            Quantifier.Each => $"each {Kind(filter, false)}",
            Quantifier.Target => $"target {Kind(filter, false)}",
            Quantifier.Those => "it",
            _ => One(selector.Count ?? new Fixed(1)) ? Article(Kind(filter, false)) : $"{Many(selector.Count)} {Kind(filter, true)}",
        }
        : "it";

    static string Kind(ObjectFilter filter, bool several)
    {
        var kinds = filter.Kinds is { Count: > 0 } named ? string.Join(" or ", named.Select(x => Words(x.Value) + (several ? "s" : ""))) : several ? "cards" : "card";
        return string.Join(" ", [.. filter.Qualifiers?.Select(x => (x.Negated ? "non" : "") + Words(x.Quality)) ?? [], kinds]);
    }

    static string Token(TokenSpec token) => token.Predefined is { } made ? made
        : Body(token.Power, token.Toughness, token.Colors, token.Subtypes, token.Types, null, article: false);

    static string Body(Quantity power, Quantity toughness, IReadOnlyList<string> colors, IReadOnlyList<string> subtypes, IReadOnlyList<string> types, IReadOnlyList<KeywordInstance> keywords, bool article = true)
    {
        var stats = power is null && toughness is null ? null : $"{Number(power)}/{Number(toughness)}";
        var words = string.Join(" ", new[] { stats, Joined(colors, " and "), Joined(subtypes, " "), Joined(types, " ") }.Where(x => x is not null))
            + With(keywords);
        return article ? stats is null ? Article(words) : "a " + words : words;
    }

    static string With(IReadOnlyList<KeywordInstance> keywords) => keywords is { Count: > 0 } ? " with " + string.Join(" and ", keywords.Select(x => Words(x.Keyword))) : "";

    static string Joined(IReadOnlyList<string> words, string by) => words is { Count: > 0 } ? string.Join(by, words.Select(Words)) : null;

    static string Article(string words) => words.Length > 0 && "aeiou".Contains(words[0]) ? "an " + words : "a " + words;

    static bool One(Quantity count) => count is null or Fixed { Value: 1 };

    static string Many(Quantity count) => count switch
    {
        null or Fixed { Value: 1 } => "a",
        Fixed { Value: var value } => value.ToString(),
        Special { Kind: "All" } => "all",
        _ => "that many",
    };

    static string Number(Quantity amount) => amount switch { null => "0", Fixed { Value: var value } => value.ToString(), _ => "X" };

    /// <summary>"DrawStep" as "draw step".</summary>
    static string Words(string word) => Regex.Replace(word ?? "", "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
}
