using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "As long as a creature card with flying is in a graveyard, this creature has flying. The same is true for fear, first strike, …" (Cairn
/// Wanderer): it has each of them that such a card has (<see cref="SharesKeywords"/>), and so for "a card exiled with this creature". "Creatures you control gain flying until end of turn if a
/// creature you control has flying. The same is true for …" (Odric, Lunarch Marshal): the same step again for each of them.
/// </summary>
public static class SameForKeywords
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        for (var i = 1; i < abilities.Count; i++)
        {
            if (abilities[i] is not StaticAbility { Effect: SameIsTrueFor { Keywords: { Count: > 0 } more, Objects: null }, While: null } || Joined(abilities[i - 1], more) is not { } joined)
                continue;
            abilities = [.. abilities[..(i - 1)], joined, .. abilities[(i + 1)..]];
        }
        return abilities;
    }

    static Ability Joined(Ability first, IReadOnlyList<KeywordInstance> more) => first switch
    {
        StaticAbility { Effect: Pump { Objects: { } who, Power: null, Toughness: null, Duration: null, Remove: false, Keywords: [{ Parameter: null } had] }, While: { } asked }
            when (who is Self || asked is HasKeywordsCondition) && Asked(asked, had.Keyword) is { } among => new StaticAbility(new SharesKeywords(who, among, [had.Keyword, .. more.Select(x => x.Keyword)])),
        TriggeredAbility { Effect: Conditional { Else: null, Then: Pump { Keywords: [{ Parameter: null } given] } pump } step } trigger when Asked(step.If, given.Keyword) is not null =>
            trigger with { Effect = new Sequence([step, .. more.Select(x => step with { If = For(step.If, x.Keyword), Then = pump with { Keywords = [x] } })]) },
        _ => null,
    };

    /// <summary>What a condition asks to have the keyword, without the asking; null when it asks something else.</summary>
    static ObjectSelector Asked(Condition condition, string keyword) => condition switch
    {
        ThereAre { Objects: ObjectSelector any } => Without(any, keyword),
        Controls { Player: PlayerSelector { Kind: PlayerKind.You } you, Negated: false, Objects: ObjectSelector any } => Without(any, keyword) is { } mine
            ? mine with { Filter = mine.Filter with { Controller = new Controlled(you, "Control") } } : null,
        // "As long as a card exiled with this creature has flying" (Death-Mask Duplicant): each landwalk and protection of its own comes along.
        HasKeywordsCondition { Negated: false, Object: ObjectSelector { Quantifier: Quantifier.Any } any, Keywords: [var one] } when one == keyword => any with { Quantifier = Quantifier.All, Binding = null },
        _ => null,
    };

    static ObjectSelector Without(ObjectSelector any, string keyword) =>
        any.Filter?.With is { } with && with.Count(x => x is HasKeywords { Keywords: [var one], Negated: false } && one == keyword) == 1
            ? new ObjectSelector(Quantifier.All, any.Filter with { With = with.Where(x => x is not HasKeywords).ToList() is { Count: > 0 } rest ? rest : null })
            : null;

    static Condition For(Condition condition, string keyword) =>
        (Condition)SelfReferenceRepair.Rewrite(condition, node => node is HasKeywords { Negated: false } has ? has with { Keywords = [keyword] } : node);
}
