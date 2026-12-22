using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// References tied to something that can't be what they say. "Destroy target creature. If you control an artifact, {this} deals 3
/// damage to that creature's controller" (Unlicensed Disintegration) had "that creature" as the artifact: it's the one before it that
/// is a creature. "Target opponent gains control of it" (Sleeper Agent) had "it" as the opponent: a player is never "it", so it's the
/// card the line turned up, or what the ability is about. "You may attach an Equipment you control to it" (Resolute Strike): nothing
/// is attached to itself, so it's the token just made, the creature named before, or the card.
/// </summary>
public static class ReferenceKinds
{
    static readonly Regex _named = new(@"^(that|the) (creature|artifact|land|enchantment|planeswalker|spell)\b", RegexOptions.IgnoreCase);
    static readonly HashSet<string> _kinds = ["Creature", "Artifact", "Land", "Enchantment", "Planeswalker", "Spell", "Aura", "Equipment", "Card"];

    public static List<Ability> Restore(List<Ability> abilities)
    {
        var said = abilities.SelectMany(NodeWalker.Nodes).ToList();
        var players = said.OfType<PlayerSelector>().Where(x => x is { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent, Binding: not null }).Select(x => x.Binding).ToHashSet();
        var objects = said.OfType<ObjectSelector>().Where(x => x.Binding is not null).DistinctBy(x => x.Binding).ToList();
        var turnedUp = said.Any(x => x is Exile { Objects: ObjectSelector { Filter.Zone: not null } } or SearchLibrary or RevealUntil or Reveal { What: ObjectSelector });
        return abilities.Select(ability =>
        {
            // The card itself, or the one the trigger is about.
            Selector about = ability is TriggeredAbility { Trigger: ObjectEvent { Subject: ObjectSelector { Binding: { } binding, Quantifier: not Quantifier.Those } } } ? new Reference(binding, "it") : new Self();
            var made = NodeWalker.Nodes(ability).Any(x => x is CreateTokens);
            return (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Attach { Attachment: ObjectSelector { Binding: { } attached }, To: Reference { Binding: { } host, Text: "it" } } attach && host == attached
                ? attach with { To = made ? new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("Token", nameof(ObjectKind))]))
                    : objects.TakeWhile(x => x.Binding != attached).LastOrDefault(x => Kinds(x)?.Contains("Creature") == true) is { } creature ? new Reference(creature.Binding, "it") : about }
                : node is not Reference { Binding: { } tied, Text: { } text } reference ? node
                : players.Contains(tied) && text is ( "it" or "its" or "it's" or "itself")
                    ? turnedUp ? new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))])) : about
                : Meant(reference, text, objects) is { } meant ? reference with { Binding = meant, Antecedent = null } : node);
        }).ToList();
    }

    /// <remarks>The antecedent goes with the wrong binding: the engine takes "the creature" noted as a land for something else (Slab Hammer).</remarks>
    /// <summary>The binding a named kind goes by instead, when what it's tied to is plainly another kind and one selector before it is right.</summary>
    static string Meant(Reference reference, string text, List<ObjectSelector> objects)
    {
        if (_named.Match(text) is not { Success: true } match)
            return null;
        var kind = char.ToUpperInvariant(match.Groups[2].Value[0]) + match.Groups[2].Value[1..].ToLowerInvariant();
        var at = objects.FindIndex(x => x.Binding == reference.Binding);
        if (at < 0 || Kinds(objects[at]) is not { Count: > 0 } tied || Fits(tied, kind) || !tied.Overlaps(_kinds))
            return null;
        return objects.Take(at).LastOrDefault(x => Fits(Kinds(x), kind))?.Binding ?? objects.Skip(at + 1).FirstOrDefault(x => Fits(Kinds(x), kind))?.Binding;
    }

    static bool Fits(HashSet<string> kinds, string kind) => kinds is null || kinds.Contains(kind) || kind == "Enchantment" && kinds.Contains("Aura");

    /// <summary>What a selector says it selects; null where a choice of kinds leaves it open.</summary>
    static HashSet<string> Kinds(ObjectSelector selector) =>
        selector.Filter is not { } filter ? []
        : filter.With?.Any(x => x is QualifierChoice or QualifiedKind) == true ? null
        : [.. (filter.Kinds ?? []).Select(x => x.Value), .. (filter.Qualifiers ?? []).Where(x => !x.Negated).Select(x => x.Quality)];
}

/// <summary>
/// "This effect reduces only the amount of colored mana you pay" (Morophon, the Boundless), "this effect can't reduce the mana in
/// that cost to less than one mana" (Heartstone): the reduction's own limits, which the sentence after it states.
/// </summary>
public static class ReductionLimits
{
    static readonly Regex _colored = new(@"\bthis effect reduces only the amount of colored mana you pay\b", RegexOptions.IgnoreCase);
    static readonly Regex _one = new(@"\bthis effect can't reduce the mana in (that|its|that ability's activation) cost to less than one mana\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !(_colored.IsMatch(text) || _one.IsMatch(text)))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is CostModification { Change: "Less" } less
            ? less with { ColoredOnly = _colored.IsMatch(text) ? true : less.ColoredOnly, AtLeastOne = _one.IsMatch(text) ? true : less.AtLeastOne } : node)).ToList();
    }
}
