using System.Globalization;
using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A sentence that gives an ability in quotes, read in two parts where it isn't read as one: "you get an emblem with 'mountains you
/// control have …'" is the sentence with a short ability standing in for the quoted one, and the quoted one on its own. Both must be read
/// completely, and the quoted one must stand alone: nothing in it may refer to what the sentence around it names.
/// </summary>
public static class Quoted
{
    static readonly Regex _quote = new(@"""([^""]+)""");

    // Where a quote opens inside another: "creatures you control have '{t}: add {g}.'"
    static readonly Regex _inner = new(@"(?<= )'(?=[\[{\w])");

    /// <summary><paramref name="text"/> put together from its parts; null if it has no quoted ability or a part isn't read. <paramref name="read"/> gives a line's abilities if all of it is read.</summary>
    public static List<Ability> Read(string text, Func<string, List<Ability>> read)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        // What stands in parentheses only explains.
        var said = Regex.Replace(text, @" ?\([^()]*\)", "");
        if (said.Count(x => x == '"') % 2 != 0 || _quote.Matches(said) is not { Count: > 0 } quotes)
            return null;
        // "A token named rock with 'equipped creature has "…, sacrifice rock: …"'": the token that gives it, not what is given it.
        if (Regex.Match(said, @"\bnamed ([a-z][a-z' -]*?)(?= with\b| attached\b|,)") is { Success: true } named
            && quotes.Any(x => _inner.Match(x.Groups[1].Value) is { Success: true } opens && Regex.IsMatch(x.Groups[1].Value[opens.Index..], $@"\b{Regex.Escape(named.Groups[1].Value)}\b")))
            return null;
        List<Ability> given = [];
        foreach (Match quote in quotes)
        {
            if (Alone(quote.Groups[1].Value, read) is not { } ability)
                return null;
            given.Add(ability);
        }
        // Which stand-in the sentence is read with: an ability in quotes, or a keyword, which fits where the other doesn't ("becomes a
        // 1/1 creature with '…' until end of turn").
        // What is itself a keyword can only be one of the keywords.
        return (given.Any(x => x is KeywordLine) ? null : WithAbilities(said, given, read)) ?? WithKeywords(said, given, read);
    }

    static List<Ability> WithAbilities(string said, List<Ability> given, Func<string, List<Ability>> read)
    {
        var at = 0;
        var outer = _quote.Replace(said, quote => $"\"{StandIn(at++)}{Closing(quote.Groups[1].Value)}\"");
        if (read(outer) is not { } around)
            return null;
        for (var i = 0; i < given.Count; i++)
        {
            var found = 0;
            var mark = Cost(i);
            around = around.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            {
                if (node is not ActivatedAbility { Costs: [PayMana { Symbols: [var symbol] }, TapSelf] } || symbol?.ToString() != mark)
                    return node;
                found++;
                return given[i];
            })).ToList();
            if (found != 1)
                return null;
        }
        return around;
    }

    static List<Ability> WithKeywords(string said, List<Ability> given, Func<string, List<Ability>> read)
    {
        // Keywords that say nothing of the sentence they stand in, and aren't in it.
        var free = new[] { "horsemanship", "shadow", "phasing", "banding" }.Where(x => !said.Contains(x, StringComparison.OrdinalIgnoreCase)).ToList();
        if (free.Count < given.Count)
            return null;
        var at = 0;
        // (What closes a quoted ability is the sentence's here: "with flying and '…,' where x is …".)
        var outer = _quote.Replace(said, quote => free[at++] + Closing(quote.Groups[1].Value));
        if (read(outer) is not { } around)
            return null;
        Dictionary<string, Ability> standing = free.Take(given.Count).Select((x, i) => (Word: x, Ability: given[i])).ToDictionary(x => x.Word, x => x.Ability, StringComparer.OrdinalIgnoreCase);
        List<Ability> placed = [];
        (List<KeywordInstance> Others, List<Ability> Theirs) Split(IReadOnlyList<KeywordInstance> keywords)
        {
            var theirs = (keywords ?? []).Where(x => standing.ContainsKey(x.Keyword)).Select(x => standing[x.Keyword]).ToList();
            placed.AddRange(theirs);
            return ([.. (keywords ?? []).Where(x => !standing.ContainsKey(x.Keyword)), .. theirs.OfType<KeywordLine>().SelectMany(x => x.Keywords)], theirs);
        }
        around = around.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            switch (node)
            {
                case TokenSpec token when Split(token.Keywords) is { Theirs.Count: > 0 } split:
                    return token with { Keywords = split.Others is { Count: > 0 } left ? left : null, Abilities = [.. token.Abilities ?? [], .. split.Theirs.Where(x => x is not KeywordLine)] };
                case Pump { Remove: false, ChoiceOf: null, Objects: { } whose } pump when Again(whose) is { } again && Split(pump.Keywords) is { Theirs.Count: > 0 } split:
                    var only = pump is { Power: null, Toughness: null, BaseStats: null, PerEach: null };
                    return only ? Steps(null, Granted(whose, split.Theirs.Where(x => x is not KeywordLine).ToList(), split.Others), pump.Duration)
                        : Steps(pump with { Keywords = split.Others is { Count: > 0 } rest ? rest : null }, Granted(again, split.Theirs.Where(x => x is not KeywordLine).ToList(), []), pump.Duration);
                case Animate { Objects: { } what } animate when Again(what) is { } same && Split(animate.Keywords) is { Theirs.Count: > 0 } split:
                    return Steps(animate with { Keywords = split.Others is { Count: > 0 } kept ? kept : null }, split.Theirs.Where(x => x is not KeywordLine).Select(x => (Effect)new GrantAbility(same, x)), animate.Duration);
                default:
                    return node;
            }
        })).ToList();
        // The steps of a step are the sentence's: "it's still a land" is about what it became.
        around = around.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence { Steps: var steps } && steps.Any(x => x is Sequence)
            ? new Sequence(StillBesideWhatItBecame(steps.SelectMany(x => x is Sequence { Steps: var within } ? within : [x]).ToList())) : node)).ToList();
        return placed.Count == given.Count && !around.SelectMany(NodeWalker.Nodes).OfType<KeywordInstance>().Any(x => standing.ContainsKey(x.Keyword)) ? around : null;
    }

    static List<Effect> StillBesideWhatItBecame(List<Effect> steps)
    {
        var still = steps.FindIndex(x => x is StillOfKind);
        var became = still < 0 ? -1 : steps.FindLastIndex(still, x => x is Animate);
        if (became < 0 || became == still - 1)
            return steps;
        var said = steps[still];
        steps.RemoveAt(still);
        steps.Insert(became + 1, said);
        return steps;
    }

    static Effect Steps(Effect first, IEnumerable<Effect> grants, Duration lasts)
    {
        List<Effect> steps = [.. first is null ? [] : new[] { first }, .. grants.Select(x => lasts is null ? x : new Lasting(x, lasts))];
        return steps is [var only] ? only : new Sequence(steps);
    }

    /// <summary>
    /// Abilities given to <paramref name="whose"/>, and keywords beside them. A keyword with nothing to it is said with the first ability; one
    /// with an amount ("annihilator 1") or a cost ("equip {2}") is a step of its own, as the first says only the keyword's name.
    /// </summary>
    public static List<Effect> Granted(Selector whose, IReadOnlyList<Ability> abilities, IReadOnlyList<KeywordInstance> keywords)
    {
        bool Plain(KeywordInstance x) => x is { Amount: null, Cost: null, Parameter: null, Stats: null };
        var plain = keywords.Where(Plain).ToList();
        if (abilities.Count == 0 && keywords.All(x => x.Cost is null))
            return [new Pump(whose, Keywords: keywords)];
        var again = Again(whose) ?? whose;
        List<Effect> steps = [.. abilities.Select((x, i) => (Effect)new GrantAbility(i == 0 ? whose : again, x, i == 0 && plain.Count > 0 ? plain : null))];
        if (keywords.Where(x => !Plain(x) && x.Cost is null).ToList() is { Count: > 0 } counted)
            steps.Add(new Pump(again, Keywords: counted));
        steps.AddRange(keywords.Where(x => x.Cost is not null).Select(x => new GrantAbility(again, new KeywordLine([x]))));
        return steps;
    }

    // The same objects named once more: "it" for a target or another that is picked out, themselves for a group or the card.
    static Selector Again(Selector objects) =>
        objects switch
        {
            Self or Reference => objects,
            ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each or Quantifier.Attached } group => group with { Binding = null },
            ObjectSelector { Binding: { } named } => new Reference(named, "it"),
            _ => null,
        };

    // An ability no card has, a different one for each quote.
    static string Cost(int at) => $"{{{91 + at}}}";
    static string StandIn(int at) => $"{Cost(at)}, {{t}}: draw a card";

    static Ability Alone(string quote, Func<string, List<Ability>> read)
    {
        if (quote.TrimEnd('.', ',') is "bands with other legendary creatures")
            return new KeywordLine([new KeywordInstance("BandsWithOtherLegendaryCreatures")]);
        // The card's own name in a quoted ability is the card that gives it, not what is given it.
        if (quote.Contains("{this}"))
            return null;
        // "Copy the exiled card": exiled by what stands around the quote.
        if (Regex.IsMatch(quote, @"\bthe exiled (?:card|spell|permanent)") && !Regex.IsMatch(quote, @"\bexiles? "))
            return null;
        var said = quote.TrimEnd(',', '.', ' ');
        var inner = _inner.Matches(said);
        if (inner.Count == 1 && said.LastIndexOf('\'') is var last && last > inner[0].Index)
        {
            said = said[..inner[0].Index] + '"' + said[(inner[0].Index + 1)..last].TrimEnd(',', '.') + ".\"" + said[(last + 1)..];
        }
        else if (inner.Count > 0)
            return null;
        said = said.EndsWith('"') ? said : said + ".";
        if ((read(said) ?? Read(said, read)) is not [var ability])
            return null;
        if (NodeWalker.Nodes(ability).OfType<Reference>().Any(x => x.Binding is null && x.Text is not ("it" or "its")))
            return null;
        // What is named in it is told apart from what the sentence names.
        ability = (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Reference { Binding: { } bound } reference => reference with { Binding = Apart(bound) },
            ObjectSelector { Binding: { } named } objects => objects with { Binding = Apart(named) },
            PlayerSelector { Binding: { } named } players => players with { Binding = Apart(named) },
            _ => node,
        });
        return ability is EffectLine { Effect: var always } ? new StaticAbility(always) : ability;
    }

    // The comma or period the quoted ability closes with, which may be the sentence's.
    static string Closing(string quote) => quote.TrimEnd('\'') is { Length: > 0 } said && (said[^1] is ',' or '.') ? said[^1..] : "";

    static string Apart(string binding) =>
        binding is ['#', .. var number] && int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? $"#{n + 50}" : binding;
}
