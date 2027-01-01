using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// References tied to something that can't be what they say. "Destroy target creature. If you control an artifact, {this} deals 3
/// damage to that creature's controller" (Unlicensed Disintegration) had "that creature" as the artifact: it's the one before it that
/// is a creature. "Target opponent gains control of it" (Sleeper Agent) had "it" as the opponent: a player is never "it", so it's the
/// card the line turned up, or what the ability is about. "You may attach an Equipment you control to it" (Resolute Strike): nothing
/// is attached to itself, so it's the token just made, the creature named before, or the card. "Sacrifice a permanent …. If you do,
/// return the chosen card … to the battlefield and it gains '…'" (Spirit-Sister's Call): what was sacrificed gains nothing. "That
/// player reveals the top card …. If that card is a land card, destroy that creature. Otherwise, it gets +3/+3" (Paroxysm): the
/// creature this is attached to, not the card. "Creatures target player controls get +2/+2 until end of turn. Untap them" (Great Oak
/// Guardian): a player isn't untapped, so it's those creatures.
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
        // "Put all permanent cards exiled with this enchantment onto the battlefield, then sacrifice it" (Journey to the Lost City):
        // all of several is "them" and never "it", which is the card itself.
        var all = objects.Where(x => x.Quantifier == Quantifier.All && x.Filter?.With?.Any(p => p is Related { Relation: Relation.ExiledWith, To: Self }) == true).Select(x => x.Binding).ToHashSet();
        if (all.Count > 0)
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
            {
                Sacrifice { Objects: Reference { Binding: { } several, Text: "it" } } sacrifice when all.Contains(several) => sacrifice with { Objects = new Self() },
                Transform { Objects: Reference { Binding: { } several, Text: "it" } } transform when all.Contains(several) => transform with { Objects = new Self() },
                _ => node,
            })).ToList();
        abilities = abilities.Select(ability => ability is ActivatedAbility activated ? TargetNotCost(activated) : ability).ToList();
        return abilities.Select(ability =>
        {
            // The card itself, or the one the trigger is about.
            Selector about = ability is TriggeredAbility { Trigger: ObjectEvent { Subject: ObjectSelector { Binding: { } binding, Quantifier: not Quantifier.Those } } } ? new Reference(binding, "it") : new Self();
            var made = NodeWalker.Nodes(ability).Any(x => x is CreateTokens);
            var gone = NodeWalker.Nodes(ability).Select(x => x is Sacrifice { Objects: ObjectSelector { Binding: { } sacrificed } } ? sacrificed : null).Where(x => x is not null).ToHashSet();
            if (gone.Count > 0)
                ability = (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Returned(sequence, gone) : node);
            if (ability is TriggeredAbility { Trigger: PhaseEvent { At.Whose: PlayerSelector { Kind: PlayerKind.ControllerOf, Of: ObjectSelector { Quantifier: Quantifier.Attached } host } } })
                ability = (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
                {
                    Destroy { Objects: Reference { Binding: null, Text: "that creature" } } destroy => destroy with { Objects = host },
                    Pump { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: nameof(ObjectKind.Card) }] } } pump => pump with { Objects = host },
                    _ => node,
                });
            // "Whenever a knight you control deals combat damage to a player, put a +1/+1 counter on that creature" (Exsanguinator
            // Cavalry): the knight, as a player is no creature.
            if (ability is TriggeredAbility { Trigger: ObjectEvent { Subject: ObjectSelector { Binding: { } dealer, Quantifier: Quantifier.Any }, Events: [var dealt] }, Effect: { } then } hits && dealt.StartsWith("Deals") && dealt.EndsWith("ToAPlayer"))
                ability = hits with { Effect = (Effect)SelfReferenceRepair.Rewrite(then, node => node is Reference { Binding: null, Text: "that creature" } it ? it with { Binding = dealer } : node) };
            // "You may play those cards for as long as they remain exiled" (Petty Larceny, Shadow of the Enemy): the cards exiled, and neither
            // the player they were taken from nor the land that entered (Valakut Exploration).
            var entered = (ability is LabeledAbility labeled ? labeled.Ability : ability) is TriggeredAbility { Trigger: ObjectEvent { Subject: ObjectSelector { Binding: { } came } } } ? came : null;
            ability = (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Remains { State: "Exiled", Objects: Reference { Binding: { } to, Text: "it" or "they" } } remains
                && (to == entered || ((Reference)remains.Objects).Text == "they" && said.OfType<PlayerSelector>().Any(x => x.Binding == to)) ? remains with { Objects = new Reference(null, ((Reference)remains.Objects).Text) } : node);
            // "… and mana of any type can be spent to cast them": nor is that player cast.
            ability = (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Playable { Verb: "Cast", What: Reference { Binding: { } to, Text: "it" or "them" } } cast && said.OfType<PlayerSelector>().Any(x => x.Binding == to)
                ? cast with { What = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))])) } : node);
            // "As long as there are four or more card types among cards exiled with this creature, it gets +4/+4": this creature.
            if (ability is StaticAbility { While: { } lasting, Effect: { } held } standing && NodeWalker.Nodes(lasting).OfType<Self>().Any()
                && !NodeWalker.Nodes(lasting).OfType<ObjectSelector>().Any(x => x.Quantifier == Quantifier.Attached))
                ability = standing with { Effect = (Effect)SelfReferenceRepair.Rewrite(held, node => node is Reference { Binding: null, Text: "it" } it && (it.Antecedent is null || it.Antecedent.StartsWith("cards", StringComparison.OrdinalIgnoreCase)) ? new Self() : node) };
            // "A permanent of their choice that shares a card type with it": what was named before, and not that permanent itself.
            ability = (Ability)SelfReferenceRepair.Rewrite(ability, node => node is ObjectSelector { Binding: { } own, Filter: { With: { } narrowed } filter } chosen
                && narrowed.Any(x => x is SharesCharacteristic { With: Reference { Binding: { } shared } } && shared == own)
                    ? chosen with { Filter = filter with { With = narrowed.Select(x => x is SharesCharacteristic { With: Reference { Binding: { } shared } it } sharing && shared == own ? sharing with { With = it with { Binding = null, Antecedent = null } } : x).ToList() } } : node);
            return (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Attach { Attachment: ObjectSelector { Binding: { } attached }, To: Reference { Binding: { } host, Text: "it" } } attach && host == attached
                ? attach with { To = made ? new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("Token", nameof(ObjectKind))]))
                    : objects.TakeWhile(x => x.Binding != attached).LastOrDefault(x => Kinds(x)?.Contains("Creature") == true) is { } creature ? new Reference(creature.Binding, "it") : about }
                : node is Untap { Objects: Reference { Binding: { } untapped, Text: "them" } } untap && players.Contains(untapped)
                    && objects.FirstOrDefault(x => x.Filter?.Controller?.Player is PlayerSelector { Binding: { } theirs } && theirs == untapped) is { } controlled
                        ? untap with { Objects = new Reference(controlled.Binding, "them") }
                : node is not Reference { Binding: { } tied, Text: { } text } reference ? node
                : players.Contains(tied) && text is ( "it" or "its" or "it's" or "itself")
                    ? turnedUp ? new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))])) : about
                : Meant(reference, text, objects) is { } meant ? reference with { Binding = meant, Antecedent = null } : node);
        }).ToList();
    }

    /// <summary>
    /// "Sacrifice an artifact …: return target artifact card … to the battlefield. It gains haste" (Scrap Welder): "it" is what the
    /// step before names, not what the cost took.
    /// </summary>
    static ActivatedAbility TargetNotCost(ActivatedAbility activated)
    {
        var paid = (activated.Costs ?? []).SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Select(x => x.Binding).Where(x => x is not null).ToHashSet();
        if (paid.Count == 0 || activated.Effect is not Sequence { Steps: [var first, ..] } sequence
            || first switch { Exile exile => exile.Objects, ChangeZone move => move.Objects, _ => null } is not ObjectSelector { Quantifier: Quantifier.Target, Binding: null } target)
            return activated;
        bool It(IrNode node) => node is Reference { Binding: { } binding, Text: "it" } && paid.Contains(binding);
        if (!sequence.Steps.Skip(1).SelectMany(NodeWalker.Nodes).Any(It))
            return activated;
        var used = NodeWalker.Nodes(activated).OfType<ObjectSelector>().Select(x => x.Binding).ToHashSet();
        var name = Enumerable.Range(1, 99).Select(x => $"#{x}").First(x => !used.Contains(x));
        return activated with { Effect = (Effect)SelfReferenceRepair.Rewrite(sequence, node => ReferenceEquals(node, target) ? target with { Binding = name }
            : It(node) ? new Reference(name, "it") : node) };
    }

    /// <summary>What a card just put onto the battlefield gains, where it had been given to what was sacrificed for it.</summary>
    static Sequence Returned(Sequence sequence, HashSet<string> gone)
    {
        List<Effect> steps = null;
        for (var i = 1; i < sequence.Steps.Count; i++)
            if (sequence.Steps[i - 1] is ChangeZone { Objects: ObjectSelector, To.Zone: "Battlefield" } && sequence.Steps[i] is GrantAbility { Objects: Reference { Binding: { } tied, Text: "it" } } grant && gone.Contains(tied))
                (steps ??= [.. sequence.Steps])[i] = grant with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter()) };
        return steps is null ? sequence : new Sequence(steps);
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
