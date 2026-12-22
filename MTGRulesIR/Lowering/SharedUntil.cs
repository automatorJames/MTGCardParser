using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Until end of turn, target creature gets +2/+2, gains flying, and becomes a horror enchantment creature" (Jump Scare), "until
/// your next turn, target creature an opponent controls gets -3/-0, up to one other target creature gets -2/-0, …" (Blue Dragon):
/// the time said first holds for every item of the list, and an item that names no one is about the one before. The later items
/// had no end, and were about the card itself or no one.
/// </summary>
public static class SharedUntil
{
    static readonly Regex _aside = new(@"\([^()]*\)");
    static readonly Regex _quoted = new("\"[^\"]*\"");
    static readonly Regex _until = new(@"(^|[.:—,•""] ?)until (end of turn|your next turn|the end of your next turn), (?<list>[^.]*)", RegexOptions.IgnoreCase);
    static readonly Regex _itself = new(@"\{this\}|\bthis (creature|permanent|artifact|enchantment|land|vehicle|card)\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || _until.Match(_quoted.Replace(_aside.Replace(text, ""), "")) is not { Success: true } said)
            return abilities;
        var namesItself = _itself.IsMatch(said.Groups["list"].Value);
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Shared(sequence, namesItself) : node)).ToList();
    }

    static Effect Shared(Sequence sequence, bool namesItself)
    {
        var at = sequence.Steps.ToList().FindIndex(x => Until(x) is not null);
        if (at < 0)
            return sequence;
        var first = sequence.Steps[at];
        var until = Until(first);
        var about = About(first) switch { ObjectSelector { Binding: { } bound } => new Reference(bound, "it"), Self self => self, Reference named => named, _ => (Selector)null };
        if (about is null)
            return sequence;
        List<Effect> steps = [.. sequence.Steps.Take(at + 1)];
        foreach (var step in sequence.Steps.Skip(at + 1))
        {
            // "Loses all abilities" comes in two steps, the first saying only that something is lost.
            if (step is Pump { Remove: true, Objects: null, Power: null, Toughness: null, Keywords: null or { Count: 0 }, BaseStats: null })
                continue;
            steps.Add(Held(step, until, about, namesItself));
        }
        return steps.SequenceEqual(sequence.Steps, ReferenceEqualityComparer.Instance) ? sequence : new Sequence(steps);
    }

    static Effect Held(Effect step, Duration until, Selector about, bool namesItself)
    {
        Selector Whose(Selector said) => said is null || said is Self && !namesItself ? about : said;
        return step switch
        {
            Pump { Duration: null } pump => pump with { Objects = Whose(pump.Objects), Duration = until },
            Animate { Duration: null } animate => animate with { Objects = Whose(animate.Objects), Duration = until },
            LoseAllAbilities lose => new Lasting(lose with { Objects = Whose(lose.Objects) }, until),
            GrantAbility grant => new Lasting(grant with { Objects = Whose(grant.Objects) }, until),
            // "Target creature with defender gains haste, can attack as though it didn't have defender, and assigns combat damage equal
            // to its toughness" (Walking Bulwark).
            CanAsThough { Duration: null, During: null } can => can with { Objects = Whose(can.Objects), Duration = until },
            AssignsDamageByToughness { Duration: null } assigns => assigns with { Objects = Whose(assigns.Objects), Duration = until },
            BecomesAspect { Duration: null } becomes => new Lasting(becomes with { Objects = Whose(becomes.Objects) }, until),
            // "Gains trample if it's red, and gains vigilance if it's white" (Aurelia, Exemplar of Justice).
            Conditional { Then: Pump { Duration: null }, Else: null } asked => asked with { Then = Held(asked.Then, until, asked.If is ObjectIs { Object: Reference { Binding: { } named } } ? new Reference(named, "it") : about, namesItself) },
            _ => step,
        };
    }

    static Duration Until(Effect step) => (step switch { Pump x => x.Duration, Animate x => x.Duration, Lasting { Effect: BecomesAspect or GrantAbility or LoseAllAbilities } x => x.Duration, _ => null }) is UntilPhase until ? until : null;

    static Selector About(Effect step) => step switch
    {
        Pump x => x.Objects,
        Animate x => x.Objects,
        Lasting { Effect: BecomesAspect x } => x.Objects,
        Lasting { Effect: GrantAbility x } => x.Objects,
        Lasting { Effect: LoseAllAbilities x } => x.Objects,
        _ => null,
    };
}
