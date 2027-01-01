using System.Text.RegularExpressions;

namespace MTGEngine.Core;

/// <summary>
/// The words of the activated and loyalty abilities a line has in quotation marks ("equipped creature has '{t}, unattach {this}: tap
/// target creature.'"), so that whatever is given one is offered it as the card says it, and not as "{T}, attach: Tap".
/// </summary>
static class GrantedNames
{
    public static void Note(IReadOnlyList<LineRules> lines, IReadOnlyList<Ability> abilities, Func<string, string> named)
    {
        List<(string Cost, Type Effect, string Text)> said = [];
        foreach (var line in lines.Where(x => x.Text?.Contains('"') == true))
        {
            var given = Given(line.Abilities).ToList();
            // (Not what a reminder quotes, but where nothing else does: Second City's token is told of in parentheses. "When you cast or cycle
            // {this}, create a token with …" has read its one quote twice: Warped Tusker.)
            if (new[] { Regex.Replace(line.Text, @"\([^)]*\)", " "), line.Text }.Select(Quoted).FirstOrDefault(x => x.Count > 0 && given.Count % x.Count == 0
                && given.Select((a, i) => Fits(a, x[i % x.Count])).All(fits => fits)) is not { } quoted)
                continue;
            foreach (var (ability, text) in given.Select((a, i) => (a, quoted[i % quoted.Count])))
            {
                Name(ability, named(Interpreter.Recased(text)));
                said.Add((CostOf(ability), EffectOf(ability).GetType(), named(Interpreter.Recased(text))));
            }
        }
        // One rewritten since its line was read ("… activate only as a sorcery" folded into it), known by its cost.
        if (said.Count > 0)
            foreach (var ability in Given(abilities).Where(x => Interpreter.Printed(EffectOf(x)) is null))
                if (said.Where(x => x.Cost == CostOf(ability) && x.Effect == EffectOf(ability).GetType()).Select(x => x.Text).Distinct().ToList() is [var text])
                    Name(ability, text);
    }

    /// <summary>
    /// "Then you may have it become a 0/0 elemental creature" (Crawling Barrens): a choice rewritten since its line was read asks in the line's words
    /// still, known by what it does, or as the only one of each.
    /// </summary>
    public static void NoteOffers(IReadOnlyList<LineRules> lines, IReadOnlyList<Ability> abilities)
    {
        static List<Optional> In(IEnumerable<Ability> within) => within.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Optional>().Distinct<Optional>(ReferenceEqualityComparer.Instance).ToList();
        var offered = In(abilities);
        var unnamed = offered.Where(x => !Interpreter.LineText.TryGetValue(x, out _) && !Interpreter.MayText.TryGetValue(x, out _)).ToList();
        if (unnamed.Count == 0)
            return;
        var gone = In(lines.SelectMany(x => x.Abilities)).Where(x => Interpreter.LineText.TryGetValue(x, out _) && !offered.Contains(x, ReferenceEqualityComparer.Instance)).ToList();
        foreach (var offer in unnamed)
            if (gone.Where(x => x.Effect.GetType() == offer.Effect.GetType()).ToList() is { Count: > 0 } alike
                && (alike.Count == 1 || alike.Select(x => Interpreter.Said(x, x)).Distinct().Count() == 1) || (alike = gone) is [_] && unnamed.Count == 1)
                Interpreter.SaidAs(alike[0], offer);
    }

    /// <summary>The activated and loyalty abilities within these, not themselves.</summary>
    static IEnumerable<Ability> Given(IReadOnlyList<Ability> abilities) =>
        abilities.SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x).Where(n => !ReferenceEquals(n, x) && !ReferenceEquals(n, Inner(x)))).OfType<Ability>()
            .Where(x => EffectOf(x) is not null).Distinct(ReferenceEqualityComparer.Instance).Cast<Ability>();

    static Ability Inner(Ability ability) => ability switch
    {
        LabeledAbility { Ability: var inner } => Inner(inner),
        ZoneAbility { Ability: var inner } => inner,
        _ => ability,
    };

    static Effect EffectOf(Ability ability) => ability switch { ActivatedAbility x => x.Effect, LoyaltyAbility x => x.Effect, _ => null };

    static string CostOf(Ability ability) => ability switch
    {
        ActivatedAbility x => string.Join(", ", x.Costs.Select(Game.CostText)),
        LoyaltyAbility x => "[" + (x.Change as Fixed)?.Value + "]",
        _ => null,
    };

    /// <summary>The abilities quoted in a line, those quoted within a quote too ("enchanted Forest has '{T}: add {G}{G}'", Old-Growth Troll).</summary>
    static List<string> Quoted(string text) =>
        [.. Regex.Matches(text, "\"([^\"]*)\"").Select(x => x.Groups[1].Value)
            .SelectMany(x => Regex.Matches(x, @"(?<!\w)'([^']*:[^']*)'") is { Count: > 0 } inner ? inner.Select(i => i.Groups[1].Value) : [x])
            .Select(x => x.Trim(' ', ',')).Where(IsActivated)];

    /// <summary>"[+1]: …", or a cost before a colon that no sentence and no "when" comes before.</summary>
    static bool IsActivated(string text) => Regex.IsMatch(text, @"^(?:\[[^\]]*\]|(?!when|at the)[^.:]*):", RegexOptions.IgnoreCase);

    /// <summary>Whether the words can be the ability's: a loyalty cost or none, and {T} in both or neither.</summary>
    static bool Fits(Ability ability, string text) => text.StartsWith('[') == ability is LoyaltyAbility
        && (ability is not ActivatedAbility activated || activated.Costs.Any(x => x is TapSelf) == text.Split(':')[0].Contains("{t}", StringComparison.OrdinalIgnoreCase));

    static void Name(Ability ability, string text)
    {
        if (Interpreter.Printed(EffectOf(ability)) is null)
            Interpreter.AbilityText.AddOrUpdate(EffectOf(ability), text);
    }
}
