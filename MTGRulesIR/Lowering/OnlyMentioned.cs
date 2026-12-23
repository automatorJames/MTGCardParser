using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// What a sentence only counts, asks about or is itself on is not what the next "it", "them" or "its controller" means:
/// "search your library for up to X basic land cards, where X is the number of lands you control, put them onto the battlefield tapped"
/// (Boundless Realms) puts the cards found; "if … you control another Lizard, gain control of that creature until end of turn, untap it"
/// (Reptilian Recruiter) untaps that creature; "destroy up to three target noncreature permanents. For each …, its controller creates …"
/// (Terastodon) is each one's controller, and "counter target creature spell. … damage … to its controller" (Essence Backlash) the
/// controller of the spell countered.
/// </summary>
public static class OnlyMentioned
{
    static readonly Regex _aside = new(@"\([^()]*\)|""[^""]*""|“[^”]*”");
    static readonly Regex _itsController = new(@"\bits controller\b", RegexOptions.IgnoreCase);
    static readonly Regex _ownController = new(@"(?:\{this\}|~|\bthis \w+)'s controller\b", RegexOptions.IgnoreCase);

    static readonly ObjectSelector _found = new(Quantifier.Those, new ObjectFilter([new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], [new Qualifier("Found", Vocabulary: "Provenance")]));

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence { Steps: [LetVariable { Effect: SearchLibrary, Definition: { } counted }, ..] } sequence ? Found(sequence, counted) : node)).ToList();
        abilities = NotTheOther(abilities);
        var said = _aside.Replace(text, "");
        return _itsController.IsMatch(said) && !_ownController.IsMatch(said) ? ItsController(abilities) : abilities;
    }

    static HashSet<string> Bound(IrNode node) => NodeWalker.Nodes(node).OfType<ObjectSelector>().Select(x => x.Binding).Where(x => x is not null).ToHashSet();

    /// <summary>"Put them onto the battlefield" after the search: the cards found, and not what X counted.</summary>
    static Sequence Found(Sequence sequence, Quantity counted)
    {
        var bound = Bound(counted);
        return bound.Count == 0 ? sequence
            : new Sequence([sequence.Steps[0], .. sequence.Steps.Skip(1).Select(step => (Effect)SelfReferenceRepair.Rewrite(step, node => node is Reference { Binding: { } to } && bound.Contains(to) ? _found : node))]);
    }

    /// <summary>"If you control another Lizard, … untap it": what the line aims at. "It deals X plus 2 damage instead": the spell.</summary>
    static List<Ability> NotTheOther(List<Ability> abilities)
    {
        if (abilities.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).Select(x => x.Binding).Distinct().ToList() is not [var target])
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is not Conditional { Then: { } then } asked)
                return node;
            var controlled = NodeWalker.Nodes(asked.If).OfType<Controls>().Where(x => x.Player is PlayerSelector { Kind: PlayerKind.You }).Select(x => (x.Objects as ObjectSelector)?.Binding).Where(x => x is not null && x != target).ToHashSet();
            bool It(IrNode what) => what is Reference { Binding: { } to, Text: "it" or "its" } && controlled.Contains(to);
            return controlled.Count == 0 || !NodeWalker.Nodes(then).Any(It) ? node
                : asked with { Then = (Effect)SelfReferenceRepair.Rewrite(SelfReferenceRepair.Rewrite(then, x => x is DealDamage { Source: { } source } damage && It(source) ? damage with { Source = new Self() } : x),
                    x => It(x) ? ((Reference)x) with { Binding = target } : x) };
        })).ToList();
    }

    /// <summary>After what was aimed at is destroyed, exiled or countered: its controller, each one's in turn under "for each".</summary>
    static List<Ability> ItsController(List<Ability> abilities)
    {
        var aimed = abilities.SelectMany(NodeWalker.Nodes).Select(x => x switch { Destroy destroy => destroy.Objects, Exile exile => exile.Objects, CounterSpell counter => counter.Objects, _ => null })
            .OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).Select(x => x.Binding).Distinct().ToList();
        if (aimed is not [var target])
            return abilities;
        static bool Own(IrNode node) => node is PlayerSelector { Kind: PlayerKind.ControllerOf, Of: Self };
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(
            SelfReferenceRepair.Rewrite(ability, node => node is ForEachOf { Effect: { } each } loop && NodeWalker.Nodes(each).Any(Own)
                ? loop with { Effect = (Effect)SelfReferenceRepair.Rewrite(each, x => Own(x) ? ((PlayerSelector)x) with { Of = new Reference(null, "its") } : x) } : node),
            node => Own(node) ? ((PlayerSelector)node) with { Of = new Reference(target, "its") } : node)).ToList();
    }
}
