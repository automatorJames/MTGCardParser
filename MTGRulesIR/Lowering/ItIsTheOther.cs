using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "When this creature enters, create a 0/0 green and blue Fractal creature token. Put X +1/+1 counters on it" (Manifestation
/// Sage), "look at the top card of your library. If it's a land card, you may put it onto the battlefield" (Skyclave Invader),
/// "return target artifact card … It gains haste. Sacrifice it at the beginning of the next end step" (Kami of Industry): "it"
/// had been read as the card itself. Where nothing after the trigger or the cost names the card or says "this …", what a
/// later step says of "it" is about what an earlier step made, found, moved or aimed at.
/// </summary>
public static class ItIsTheOther
{
    static readonly Regex _aside = new(@"\([^()]*\)|""[^""]*""|“[^”]*”");
    static readonly Regex _own = new(@"\{this\}|~|\bthis (creature|card|spell|permanent|artifact|enchantment|land|vehicle|equipment|aura|token|saga|siege|class|planeswalker|battle|spacecraft|mount|case|room)\b|\b(himself|herself|itself)\b", RegexOptions.IgnoreCase);
    static readonly HashSet<string> _small = ["the", "of", "and", "a", "an", "in", "to", "for", "from", "with", "on", "at", "by"];

    public static List<Ability> Restore(List<Ability> abilities, string text, string name)
    {
        if (string.IsNullOrEmpty(text) || !abilities.Any(HasLaterStep))
            return abilities;
        var said = _aside.Replace(text, "");
        // What comes before the first comma of a trigger, or the colon of a cost, is what sets it off.
        // (And "if this artifact has five or more charge counters on it" after a trigger, Lightning Coils: what it asks first.)
        var opening = Regex.Match(said, @"^[^.]*?\b(when|whenever|at the beginning)\b[^,]*,(\s*if\b[^,.]*,)?|^[^.:]*:", RegexOptions.IgnoreCase);
        var rest = said[opening.Length..];
        if (_own.IsMatch(rest) || NamesCard(rest, name))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Sorted(sequence) : node)).ToList();
    }

    static bool HasLaterStep(Ability ability) =>
        NodeWalker.Nodes(ability).OfType<Sequence>().Any(x => x.Steps.Skip(1).Any(step => NodeWalker.Nodes(step).Any(node => node is Self)));

    static bool NamesCard(string text, string name) =>
        name is not null && Regex.Matches(name, @"[\w']+").Select(x => x.Value).Where(x => x.Length > 2 && !_small.Contains(x.ToLowerInvariant()))
            .Any(word => Regex.IsMatch(text, $@"\b{Regex.Escape(word)}\b", RegexOptions.IgnoreCase));

    static Sequence Sorted(Sequence sequence)
    {
        Selector other = null;
        List<Effect> steps = null;
        for (var i = 0; i < sequence.Steps.Count; i++)
        {
            var step = sequence.Steps[i];
            // A step with an ability in it (a token's, a granted one) keeps it: its "this" is whoever has the ability.
            if (other is not null && !NodeWalker.Nodes(step).OfType<Ability>().Any())
            {
                var about = other;
                var told = (Effect)SelfReferenceRepair.Rewrite(step, node => OfTheOther(node, about));
                if (!ReferenceEquals(told, step))
                    (steps ??= [.. sequence.Steps])[i] = told;
            }
            other = Other(step) ?? other;
        }
        return steps is null ? sequence : new Sequence(steps);
    }

    /// <summary>The other object a step brings in: a token made, a card found or moved, a target; null when it brings in none.</summary>
    static Selector Other(Effect step)
    {
        foreach (var node in NodeWalker.Nodes(step))
            switch (node)
            {
                case CreateTokens:
                    return new ObjectSelector(Quantifier.Those, new ObjectFilter());
                case Reveal { What: ObjectSelector } or LookAt { What: ObjectSelector } or SearchLibrary or RevealUntil:
                    return new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))]));
                case ChooseCards:
                    return new ObjectSelector(Quantifier.Those, new ObjectFilter());
                case Exile { Objects: ObjectSelector exiled }:
                    return Named(exiled);
                case ChangeZone { Objects: ObjectSelector moved }:
                    return Named(moved);
                case PutCounters { Objects: ObjectSelector { Quantifier: Quantifier.Target } counted }:
                    return Named(counted);
                case Pump { Objects: ObjectSelector { Quantifier: Quantifier.Target } pumped }:
                    return Named(pumped);
            }
        return null;
    }

    static Selector Named(ObjectSelector selector) =>
        selector is { Quantifier: Quantifier.Target, Binding: { } binding } ? new Reference(binding, "it") : new ObjectSelector(Quantifier.Those, new ObjectFilter());

    static IrNode OfTheOther(IrNode node, Selector other) =>
        node switch
        {
            ChangeZone { Objects: Self } move => move with { Objects = other },
            Exile { Objects: Self } exile => exile with { Objects = other },
            CopySpell { Spell: Self } copy => copy with { Spell = other },
            PutCounters { Objects: Self } put => put with { Objects = other },
            Sacrifice { Objects: Self } sacrifice => sacrifice with { Objects = other },
            Pump { Objects: Self } pump => pump with { Objects = other },
            BecomesAspect { Objects: Self } becomes => becomes with { Objects = other },
            CanAsThough { Objects: Self } can => can with { Objects = other },
            AssignsDamageByToughness { Objects: Self } assigns => assigns with { Objects = other },
            IsKind { Object: Self } kind => kind with { Object = other },
            ObjectIs { Object: Self } state => state with { Object = other },
            HasKeywordsCondition { Object: Self } has => has with { Object = other },
            CharacteristicOf { Of: Self } of => of with { Of = other },
            PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf, Of: Self } whose => whose with { Of = other },
            _ => node,
        };
}
