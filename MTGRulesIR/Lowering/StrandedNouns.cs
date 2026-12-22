using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A list around one verb, "auras, equipment, and modified creatures you control gain hexproof", "exile target card, all other cards with
/// that name, and all permanents with that name", which the grammar reads as one sentence after another: only the item beside the verb had
/// the verb, and the others were nouns on their own. Such a noun is remembered as it was read (<see cref="Keep"/>) and put back in the list.
/// </summary>
public static class StrandedNouns
{
    static readonly ConditionalWeakTable<OpaqueEffect, IrNode> _kept = new();
    static readonly Term _you = new("You", nameof(PlayerKind));

    /// <summary>Remembers what stood where an effect was expected.</summary>
    public static IrNode Keep(IrNode opaque, IrNode read)
    {
        if (opaque is OpaqueEffect effect && read is Selector or Qualifier or Term or Ability)
            _kept.AddOrUpdate(effect, read);
        return opaque;
    }

    static IrNode Held(IrNode node) => node is OpaqueEffect opaque && _kept.TryGetValue(opaque, out var read) ? read : null;

    public static List<Ability> Restore(List<Ability> abilities, string text, string cardName)
    {
        // "Target opponent reveals their hand. You draw a card for each mountain and red card in it": either will do, in that hand.
        if (text is not null && text.Contains("reveals their hand", StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(text, @"for each \w+ and \w+ card in it\b"))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
                node is ObjectFilter { Qualifiers: { Count: 2 } either, With: [OpaquePredicate { Text: "it" }], Zone: null } filter
                    ? filter with { Qualifiers = null, With = [new QualifierChoice(either)], Zone = new ZoneRef("Hand", new PlayerSelector(PlayerKind.ThatPlayer)) } : node)).ToList();
        if (!abilities.SelectMany(NodeWalker.Nodes).Any(x => x is OpaqueEffect))
            return abilities;
        return abilities.Select(ability => ProtectionList(ability) ?? Standing((Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Sequence sequence when sequence.Steps.Any(x => x is OpaqueEffect) => Joined(Flat(sequence), cardName) is { } steps ? steps is [var one] ? one : new Sequence(steps) : sequence,
            // "Prowler connives": the verb was taken for a name.
            OpaqueEffect { Text: { } said } opaque when Regex.Match(said, @"^(?:[\w'\-]+ )(connive|investigate)s$") is { Success: true } does && Held(opaque) is Self =>
                new KeywordAction([new KeywordInstance(char.ToUpperInvariant(does.Groups[1].Value[0]) + does.Groups[1].Value[1..])]),
            _ => node,
        }))).ToList();
    }

    static Ability Standing(Ability ability) => ability is EffectLine { Effect: Animate { Duration: null } set } ? new StaticAbility(set) : ability;

    /// <summary>"Protection from blue, from black, and from red".</summary>
    static Ability ProtectionList(Ability ability)
    {
        if (ability is not EffectLine { Effect: Sequence { Steps: { Count: > 1 } steps } } || steps[0] is not KeywordAction { Objects: null, Actions: [{ Keyword: "Protection" } first] }
            || !steps.Skip(1).All(x => x is OpaqueEffect { Text: { } said } && Regex.IsMatch(said, @"^from \w+$")))
            return null;
        return new KeywordLine([first, .. steps.Skip(1).Select(x => first with { Parameter = ((OpaqueEffect)x).Text["from ".Length..] })]);
    }

    static List<Effect> Flat(Sequence sequence) =>
        sequence.Steps.SelectMany(x => x is Sequence { Steps: var inner } nested && inner.Any(y => y is OpaqueEffect) ? Flat(nested) : [x]).ToList();

    /// <summary>The steps with each stranded noun back in the list it belongs to; null where one belongs to none.</summary>
    static List<Effect> Joined(List<Effect> steps, string cardName)
    {
        List<Effect> done = [];
        List<IrNode> before = [];
        var found = false;
        foreach (var step in steps)
        {
            if (step is OpaqueEffect opaque)
            {
                // "Exile liliana, heretical healer, then …": the rest of the card's own name.
                if (Held(opaque) is Self && cardName?.Split(" // ").Any(x => x.EndsWith(", " + opaque.Text, StringComparison.OrdinalIgnoreCase)) == true)
                {
                    found = true;
                    continue;
                }
                // "Is an enchantment and loses all other card types": it is that and nothing else.
                if (opaque.Text == "loses all other card types" && done is [.., BecomesAspect { Negated: false, InAddition: false } only] && only.Aspects.All(x => x.Vocabulary == "CardType"))
                {
                    done[^1] = new Animate(only.Objects, Types: only.Aspects.Select(x => x.Value).ToList(), Duration: only.Duration);
                    found = true;
                    continue;
                }
                // "Its owner shuffles it into their library, then investigates": the owner does.
                if (done is [.., PlayerDoes actor] && Regex.Match(opaque.Text, "^(connive|investigate)s$") is { Success: true } does && Held(opaque) is Self)
                {
                    done[^1] = actor with { Effect = new Sequence([actor.Effect, new KeywordAction([new KeywordInstance(char.ToUpperInvariant(does.Value[0]) + does.Groups[1].Value[1..])])]) };
                    found = true;
                    continue;
                }
                var noun = Noun(opaque);
                if (noun is null)
                {
                    // "… is a dragon with …, flying, and "{r}: …"": the ability it's given too.
                    if (Held(opaque) is Ability given and not OpaqueAbility && done is [.., var made] && opaque.Text.StartsWith('"')
                        && (made switch { Animate { Duration: null } x => x.Objects, Pump { Duration: null } x => x.Objects, _ => null }) is { } granted)
                    {
                        done.Add(new GrantAbility(granted, given));
                        found = true;
                        continue;
                    }
                    if (before.Count > 0)
                        return null;
                    done.Add(step);
                    continue;
                }
                // After the verb where the verb's list is already open, and else before it.
                if (before.Count == 0 && done is [.., var last] && After(last, noun) is { } longer)
                {
                    done[^1] = longer;
                    found = true;
                }
                else
                    before.Add(noun);
                continue;
            }
            if (before.Count == 0)
            {
                done.Add(step);
                continue;
            }
            if (Before(step, before) is not { } listed)
                return null;
            done.Add(listed);
            before.Clear();
            found = true;
        }
        return found && before.Count == 0 && done.Count > 0 ? done : null;
    }

    static IrNode Noun(OpaqueEffect opaque) => Held(opaque) switch
    {
        ObjectSelector selector => selector,
        Qualifier { Negated: false } qualifier => qualifier,
        Term term => term,
        null when opaque.Text == "you" => _you,
        _ => null,
    };

    /// <summary>"Exile X" and then "all Y"; "is a mountain" and then "forest".</summary>
    static Effect After(Effect verb, IrNode noun) => (verb, noun) switch
    {
        (Exile exile, ObjectSelector more) when Listable(more) => exile with { Objects = And(exile.Objects, more) },
        (Sacrifice sacrifice, ObjectSelector more) when Listable(more) => sacrifice with { Objects = And(sacrifice.Objects, more) },
        (Destroy destroy, ObjectSelector more) when Listable(more) => destroy with { Objects = And(destroy.Objects, more) },
        (PlayerDoes { Effect: Exile } does, ObjectSelector more) when Listable(more) => does with { Effect = After(does.Effect, noun) },
        (BecomesAspect { Negated: false } becomes, Qualifier more) when becomes.Aspects.All(x => x.Vocabulary == "LandType" && Enum.IsDefined(typeof(MTGGlyphs.GlyphDefinitions.LandType), more.Quality)) =>
            becomes with { Aspects = [.. becomes.Aspects, new Term(more.Quality, becomes.Aspects[0].Vocabulary)] },
        (BecomesAspect { Negated: false } becomes, Term more) when becomes.Aspects.All(x => x.Vocabulary == more.Vocabulary) => becomes with { Aspects = [.. becomes.Aspects, more] },
        _ => null,
    };

    static bool Listable(ObjectSelector selector) => selector.Quantifier is Quantifier.All or Quantifier.Each or Quantifier.Any or Quantifier.Count or Quantifier.Target;

    static Union And(Selector list, Selector more) => list is Union { Conjunction: Connective.And } union ? union with { Members = [.. union.Members, more] } : new Union([list, more], Connective.And);

    /// <summary>"Auras, equipment, and modified creatures you control gain hexproof": each of them does, and "you control" is said of all.</summary>
    static Effect Before(Effect step, List<IrNode> nouns)
    {
        // "Artificer, and monk you control": the list began further out.
        if (nouns[0] is not (ObjectSelector or Term))
            return null;
        if (NodeWalker.Nodes(step).OfType<Pump>().FirstOrDefault()?.Objects is not ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Filter: { } filter } last)
            return null;
        Selector whole;
        // "Each advisor, artificer, and monk you control": one kind of thing, any of the three.
        if (nouns.Skip(1).All(x => x is Qualifier or Term) && filter is { Kinds: [_], Qualifiers: null or { Count: 0 }, With: null or { Count: 0 } } && !last.Other
            && nouns[0] is ObjectSelector { Filter: { Kinds: [var kind], Qualifiers: null or { Count: 0 }, Controller: null, With: null or { Count: 0 }, Zone: null } } && kind.Vocabulary == filter.Kinds[0].Vocabulary)
            whole = last with { Quantifier = Quantifier.Each, Filter = filter with { Kinds = [kind, .. nouns.Skip(1).Select(KindOf), filter.Kinds[0]] } };
        else
        {
            var members = nouns.Select(x => x switch
            {
                Term term when term == _you => new PlayerSelector(PlayerKind.You),
                ObjectSelector { Filter: { } theirs } selector => selector with { Quantifier = Quantifier.All, Filter = theirs with { Controller = theirs.Controller ?? filter.Controller } },
                _ => (Selector)new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [KindOf(x)], Controller: filter.Controller)),
            }).ToList();
            // "You, planeswalkers you control, and other creatures you control have hexproof": a player is given it on their own.
            if (members.Any(x => x is PlayerSelector))
                return step is Pump only ? new Sequence([.. members.Append(last).Select(x => (Effect)(only with { Objects = x }))]) : null;
            whole = new Union([.. members, last], Connective.And);
        }
        return (Effect)SelfReferenceRepair.Rewrite(step, node => node is Pump { Objects: ObjectSelector its } pump && its.Quantifier == last.Quantifier && its.Binding == last.Binding ? pump with { Objects = whole } : node);
    }

    static Term KindOf(IrNode noun) => noun switch { Term term => term, Qualifier qualifier => new Term(qualifier.Quality, qualifier.Vocabulary), _ => throw new InvalidOperationException() };
}
