using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Words that belong to a different part of the sentence than the one they were given to.
/// "Whenever you attack a player with one or more equipped creatures" (Akiri, Fearless Voyager) tells whom they attack: not attacks on a
/// planeswalker. "Exile target creature card from a graveyard with a memory counter on it" (The Animus) puts the counter there: no card in
/// a graveyard has one. "Target artifact or non-aura enchantment card" (Abuelo's Awakening) is either, not an enchantment that is an artifact.
/// "If you control six or more lands, destroy target permanent an opponent controls. They create a Treasure token" (Vraska, the Cutting Glare), "look at the top five
/// cards …. A Human creature card from among them" (Sigarda, Champion of Light), "attacks while you don't control another Dinosaur, put a
/// stun counter on it" (Pugnacious Hammerskull): never what the condition counted. "If you're not the monarch, you may have this enchantment
/// become a copy of it" (Court of Vantress): of the target, not of itself. "Return up to one target artifact card, up to one target land
/// card, and … to the battlefield. They are 5/5 Elemental creatures" (Relive the Past): all of them, not the last. "Exile the top card of
/// your library. If it's a creature card, … the exiled creature card's power" (Bioplasm): that card, not every one it has exiled. "For
/// each creature destroyed this way, its controller creates a … token" (The Curse of Fenric): the controller of each in turn. "Return up to
/// one target … card … to the battlefield …. It's a 1/1 Spirit creature" (Excava, the Risen Past): the card returned, not the one attacking.
/// "For each non-Human creature you control, you may have that creature assign its combat damage as though it weren't blocked" (Zilortha,
/// Apex of Ikoria): each of them. "Target creature gets +3/+3, up to one other target creature gets +2/+2, and up to one other target creature
/// gets +1/+1. Those creatures gain vigilance" (Arm the Cathars): all of them. "You may discard your hand, then draw cards equal to …" (Clive, Ifrit's Dominant): the cards are for the hand.
/// </summary>
public static class SaidInTheSameBreath
{
    static readonly Regex _attackWith = new(@"\bwhenever you attack (?:a player|(an opponent)|(a player or planeswalker)) with\b", RegexOptions.IgnoreCase);
    static readonly Regex _nonAura = new(@"\b(?:artifact|creature|land),? (?:and/or|or|and) non-aura enchantment\b|\bartifact, non-aura enchantment, or\b", RegexOptions.IgnoreCase);

    static readonly Regex _exiledCard = new(@"\bexile the top card of [^.]*\. [^""]*\bthe exiled (?:\w+ )?card's\b", RegexOptions.IgnoreCase);

    static readonly Regex _handForCards = new(@"\bmay discard (?:your|their) hand, then draws? cards\b", RegexOptions.IgnoreCase);

    static readonly Regex _eachGets = new(@"\btarget creature gets [^.]* target creature gets [^.]*\. those creatures gain\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        text ??= "";
        var handForCards = _handForCards.IsMatch(text);
        var attack = _attackWith.Match(text);
        var nonAura = _nonAura.IsMatch(text);
        // Several targets named one after another, by the name any later word gives to one of them.
        var together = abilities.SelectMany(NodeWalker.Nodes).OfType<Union>().Where(x => x.Conjunction == Connective.And && x.Members.Count > 1 && x.Members.All(m => m is ObjectSelector { Quantifier: Quantifier.Target, Binding: not null }))
            .Select(x => x.Members.Select(m => ((ObjectSelector)m).Binding).Distinct().ToList()).Where(x => x.Count > 1).ToList();
        if (_eachGets.IsMatch(text))
            together.Add(abilities.SelectMany(NodeWalker.Nodes).OfType<Pump>().Select(x => x.Objects).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).Select(x => x.Binding).Distinct().ToList());
        var exiled = _exiledCard.IsMatch(text);
        return abilities.Select(ability =>
        {
            var names = NodeWalker.Nodes(ability).Select(x => x switch { ObjectSelector selector => selector.Binding, PlayerSelector player => player.Binding, _ => null }).Where(x => x is not null).ToHashSet();
            var counted = Counted(ability);
            var targets = NodeWalker.Nodes(ability).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).Select(x => x.Binding).Distinct().ToList();
            var said = (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
            {
                PlayerAction { Action: "AttackedWith", Player: PlayerSelector { Kind: PlayerKind.You }, What: ObjectSelector { Filter: var filter } what } attacked
                    when attack.Success && filter?.With?.Any(x => x is InCombatWith) != true => attacked with { What = what with { Filter = (filter ?? new ObjectFilter()) with { With = [.. filter?.With ?? [], new InCombatWith(Attacked(attack), "Attacking")] } } },
                Exile { WithCounters: null, Objects: ObjectSelector { Filter: { Zone.Zone: "Graveyard" or "Hand", With: { } held } filter } cards } exile when held.OfType<WithCounters>().ToList() is [{ Other: null, Counters: { } counters } put] =>
                    exile with { Objects = cards with { Filter = filter with { With = held.Count == 1 ? null : held.Where(x => !ReferenceEquals(x, put)).ToList() } }, WithCounters = counters },
                ObjectFilter filter when nonAura => EitherOne(filter),
                CreateTokens { Player: Reference { Binding: { } binding, Text: "they" } } create when targets is [{ } only] && counted.Contains(binding) =>
                    create with { Player = new PlayerSelector(PlayerKind.ControllerOf, new Reference(only, "they")) },
                Related { Relation: Relation.Among, To: Reference { Binding: { } binding, Text: "them" } them } among when counted.Contains(binding) => among with { To = them with { Binding = null } },
                Reference { Binding: { } binding, Text: "they" or "them" or "those creatures" } them when together.FirstOrDefault(x => x.Contains(binding)) is { } all => new Union(all.Select(x => (Selector)new Reference(x, them.Text)).ToList(), Connective.And),
                BecomeCopy { Objects: Self, Of: Self } copy when targets is [{ } only] => copy with { Of = new Reference(only, "it") },
                BecomesAspect { Objects: Reference { Binding: { } binding, Text: "it" } it } becomes when targets is [{ } only] && !names.Contains(binding) => becomes with { Objects = it with { Binding = only } },
                CharacteristicOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter: { With: [Related { Relation: Relation.ExiledWith, To: Self }] } filter } those } measure when exiled => measure with { Of = those with { Filter = filter with { With = null } } },
                ForEachOf { Count: CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter.Qualifiers: { } how } }, Effect: { } done } each when how.Any(x => x.Quality?.EndsWith("ThisWay", StringComparison.Ordinal) == true) =>
                    each with { Effect = (Effect)SelfReferenceRepair.Rewrite(done, inner => inner is PlayerSelector { Kind: PlayerKind.ControllerOf, Of: Reference { Binding: not null, Text: "its" } its } whose ? whose with { Of = its with { Binding = null } } : inner) },
                DealDamage { Source: Reference { Binding: { } source, Text: "that creature" }, Portions: { } portions } dealt when portions.Any(x => x.Amount is CharacteristicOf { Of: Reference { Text: "its", Binding: { } other } } && other != source && !targets.Contains(other)) =>
                    dealt with { Portions = portions.Select(x => x.Amount is CharacteristicOf { Of: Reference { Text: "its" } its } amount ? x with { Amount = amount with { Of = its with { Binding = source } } } : x).ToList() },
                // Each of them may: the one permission is over all of them.
                ForEachOf { Count: CountOf { Of: ObjectSelector { Quantifier: Quantifier.All } all }, Effect: Optional { Effect: AssignsDamageAsThoughUnblocked { Objects: Reference { Text: "that creature" } } assigned } may } when ability is EffectLine =>
                    may with { Effect = assigned with { Objects = all } },
                Sequence { Steps: [Optional { Effect: Discard } may, Draw draw] } when handForCards => may with { Effect = new Sequence([may.Effect, draw]) },
                Sequence { Steps: { Count: > 1 } steps } when ability is TriggeredAbility && OfTheReturned(steps) is { } returned => new Sequence(returned),
                PutCounters { Objects: Reference { Binding: { } binding, Text: "it" } } placed when counted.Contains(binding) => placed with { Objects = new Self() },
                _ => node,
            });
            return said;
        }).ToList();
    }

    static List<Effect> OfTheReturned(IReadOnlyList<Effect> steps)
    {
        List<Effect> result = null;
        for (var i = 1; i < steps.Count; i++)
            if (steps[i] is Animate { Objects: Reference { Binding: null, Text: "it" } } animate && steps[i - 1] is ChangeZone { To.Zone: "Battlefield", Objects: ObjectSelector { Quantifier: Quantifier.Target } })
                (result ??= [.. steps])[i] = animate with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter()) };
        return result;
    }

    static Selector Attacked(Match attack) =>
        attack.Groups[1].Success ? new PlayerSelector(PlayerKind.AnyOpponent)
        : attack.Groups[2].Success ? new Union([new PlayerSelector(PlayerKind.AnyPlayer), new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Planeswalker", "CardType")]))], Connective.Or)
        : new PlayerSelector(PlayerKind.AnyPlayer);

    /// <summary>What a condition only counts ("six or more lands", "three or more creatures") or says there is none of: no later word is about it.</summary>
    static HashSet<string> Counted(Ability ability) =>
        NodeWalker.Nodes(ability).OfType<Controls>().Where(x => x.Negated || x.Objects is ObjectSelector { Count: Bound { Comparison: Comparison.GreaterOrEqual } })
            .Select(x => (x.Objects as ObjectSelector)?.Binding).Where(x => x is not null).ToHashSet();

    static ObjectFilter EitherOne(ObjectFilter filter)
    {
        static bool Aura(Qualifier x) => x is { Negated: true, Quality: "Aura" };
        if (filter.Qualifiers is { } said && said.FirstOrDefault(x => x is { Negated: false, Quality: "Enchantment" }) is { } enchantment
            && filter.With is { } also && also.OfType<QualifierChoice>().FirstOrDefault(x => x.Options.Any(Aura)) is { } choice)
            return filter with
            {
                Qualifiers = said.Select(x => ReferenceEquals(x, enchantment) ? choice.Options.First(Aura) : x).ToList(),
                With = also.Select(x => ReferenceEquals(x, choice) ? new QualifierChoice(choice.Options.Select(o => Aura(o) ? enchantment : o).ToList()) : x).ToList(),
            };
        // "Up to one target artifact, non-aura enchantment, or land" (Absorbing Man).
        if (filter.Kinds is { Count: > 1 } kinds && kinds.FirstOrDefault(x => x.Value == "Enchantment") is { } kind && filter.Qualifiers is { } named && named.Any(Aura)
            && named.FirstOrDefault(x => x is { Negated: false, Quality: "Artifact" }) is { } artifact)
            return filter with { Kinds = [new Term("Artifact", kind.Vocabulary), .. kinds], Qualifiers = named.Where(x => !ReferenceEquals(x, artifact)).ToList() };
        return filter;
    }
}
