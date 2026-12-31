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
            var quoted = Regex.Matches(Regex.Replace(line.Text, @"\([^)]*\)", " "), "\"([^\"]*)\"").Select(x => x.Groups[1].Value.Trim(' ', ',')).Where(IsActivated).ToList();
            if (given.Count != quoted.Count || given.Zip(quoted).Any(x => !Fits(x.First, x.Second)))
                continue;
            foreach (var (ability, text) in given.Zip(quoted))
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
