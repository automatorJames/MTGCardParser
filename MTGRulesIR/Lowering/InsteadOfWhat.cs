using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// What an "instead" stands in place of, where the reading had it take the place of a part or of nothing.
/// "Draw a card, then discard a card. If you have a full party, instead draw three cards" (The Destined Thief): of all the sentence before
/// it. "Each opponent loses 3 life unless they discard a card. If you're the monarch, instead each opponent loses 6 life unless they discard
/// two cards" (Court of Ambition): the price is part of what is done instead, each opponent's own. "If that creature has flying, it deals
/// twice that much damage to itself instead" (Cut Propulsion): the word was lost, and "itself" is the creature. "Whenever a land you control
/// enters, other creatures you control get +1/+0 …. If that land is a Swamp, those creatures get +2/+0 … instead" (Guul Draz Overseer), "if
/// you had a land enter …, 3 damage to that player or planeswalker and 3 damage to that creature instead" (Searing Blaze): never the land.
/// "Target artifact or creature becomes an artifact creature with base power and toughness 4/3. If evidence was collected, it has base power
/// and toughness 1/1 until end of turn instead" (Behind the Mask): only the numbers, it is an artifact creature still.
/// "Search target player's library for up to three cards, exile them" (Sadistic Sacrament): the cards, not the player.
/// </summary>
public static class InsteadOfWhat
{
    static readonly Regex _after = new(@"\.\s+if [^.]*, instead [^.]*\.?$", RegexOptions.IgnoreCase);
    static readonly Regex _last = new(@"\.\s+if (?<if>[^.,]*), (?<then>[^.]*) instead\.?$", RegexOptions.IgnoreCase);
    static readonly HashSet<string> _others = ["that creature", "those creatures", "that planeswalker", "that permanent"];

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        abilities = Searched(abilities);
        if (!text.Contains("instead", StringComparison.OrdinalIgnoreCase))
            return abilities;

        var said = abilities.SelectMany(NodeWalker.Nodes).ToList();
        var lands = said.OfType<ObjectSelector>().Where(x => x is { Binding: not null, Filter: { Kinds: [{ Value: "Land" }], With: null or { Count: 0 } } }).Select(x => x.Binding).ToHashSet();
        var players = said.OfType<PlayerSelector>().Where(x => x.Binding is not null).Select(x => x.Binding).ToHashSet();
        var whole = _after.IsMatch(text) && Sentences(text) == 2;
        var lost = !said.Any(x => x is Instead or Replacement) && _last.IsMatch(text) && Sentences(text) == 2 && abilities.All(x => x is SpellAbility);
        if (abilities is [.., SpellAbility { Effect: Animate { BaseStats: not null } becomes }, SpellAbility { Effect: Conditional { Else: null, Then: Instead { Effect: Pump { Objects: Reference { Binding: not null } same, BaseStats: { } other, Power: null, Toughness: null } } } smaller } last])
            abilities = [.. abilities.Take(abilities.Count - 1), last with { Effect = smaller with { Then = new Instead(becomes with { Objects = same, BaseStats = other }) } }];
        return abilities.Select((ability, at) => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Reference { Binding: { } land, Text: var named } it when lands.Contains(land) && _others.Contains(named) => new Reference(null, it.Text),
            // "That creature deals that damage to itself instead" (Shield Dancer): itself is that creature.
            Replacement { Instead: DealDamage { Source: Reference { Binding: not null } striker, Portions: [{ To: Self } blow] } struck } turned when text.Contains("to itself instead", StringComparison.OrdinalIgnoreCase) =>
                turned with { Instead = struck with { Portions = [blow with { To = striker with { Text = "itself" } }] } },
            Replacement { Instead: Instead { Effect: DealDamage { Source: Reference { Binding: not null } striker, Portions: [{ To: Self } blow] } struck } instead } turned when text.Contains("to itself instead", StringComparison.OrdinalIgnoreCase) =>
                turned with { Instead = instead with { Effect = struck with { Portions = [blow with { To = striker with { Text = "itself" } }] } } },
            // (After a deal of damage to "that player or that planeswalker": the one hit before.)
            DamagePortion { To: Union { Members: [Reference { Text: "that player" }, Reference { Text: "that planeswalker" }] } } hit => hit with { To = new Reference(null, "that permanent or player") },
            UnlessPaid { Effect: Instead { Effect: { } done } } unless => new Instead(EachTheirOwn(unless with { Effect = done })),
            SpellAbility { Effect: Conditional { Else: null, Then: DealDamage { Source: Reference { Binding: { } source } hitter, Portions: [{ To: Self } hit] } dealt } asked } spell
                when lost && at > 0 && at == abilities.Count - 1 && text.Contains("to itself instead", StringComparison.OrdinalIgnoreCase) =>
                spell with { Effect = asked with { Then = new Instead(dealt with { Portions = [hit with { To = hitter with { Text = "itself" } }] }) } },
            Sequence { Steps: [_, _, .., Conditional { Else: null, Then: Instead }] steps } sequence when whole && steps.Count > 2 && !steps.Take(steps.Count - 1).Any(x => x is Conditional or Optional or Delayed) =>
                sequence with { Steps = [new Sequence(steps.Take(steps.Count - 1).ToList()), steps[^1]] },
            _ => node,
        })).ToList();
    }

    static int Sentences(string text) => text.TrimEnd('.', ' ').Split(". ").Length;

    /// <summary>"Each opponent loses 6 life unless they discard two cards": each of them asked, as the sentence before has it.</summary>
    static Effect EachTheirOwn(UnlessPaid unless) =>
        unless.Effect is LoseLife { Player: PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.EachPlayer } each } lose && unless.Payment.Player is null
            ? new PlayerDoes(each, unless with { Effect = lose with { Player = new PlayerSelector(PlayerKind.You) } }) : unless;

    static List<Ability> Searched(List<Ability> abilities)
    {
        var players = abilities.SelectMany(NodeWalker.Nodes).OfType<PlayerSelector>().Where(x => x.Binding is not null).Select(x => x.Binding).ToHashSet();
        if (players.Count == 0)
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is not Sequence { Steps: { Count: > 1 } steps } sequence)
                return node;
            for (var i = 1; i < steps.Count; i++)
                if ((steps[i - 1] is Instead { Effect: SearchLibrary asked } ? asked : steps[i - 1] as SearchLibrary) is { Placement: null }
                    && steps[i] is Exile { Objects: Reference { Text: "them" or "it", Binding: { } named } } exile && players.Contains(named))
                    return sequence with { Steps = [.. steps.Take(i), exile with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier(nameof(Provenance.Found), Vocabulary: nameof(Provenance))])) }, .. steps.Skip(i + 1)] };
            return node;
        })).ToList();
    }
}
