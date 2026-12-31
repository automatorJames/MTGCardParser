namespace MTGRulesIR.Lowering;

/// <summary>
/// "Create a 1/1 red devil creature token with haste and 'when this token dies, …'": the keywords and the abilities in quotation marks
/// are the token's own. The rules lower them as a grant within a static ability, which the passes over the line look for (the limit in a
/// quoted ability, for one); once those are done, each token gets them as its keywords and abilities.
/// </summary>
static class TokensOwn
{
    public static Ability Restore(Ability ability) =>
        (Ability)SelfReferenceRepair.Rewrite(ability, node => node is TokenSpec { Abilities: { } abilities } spec && abilities.Any(x => Granted(x) is not null) ? Own(spec) : node);

    static TokenSpec Own(TokenSpec spec)
    {
        List<KeywordInstance> keywords = [.. spec.Keywords ?? []];
        List<Ability> own = [];
        foreach (var ability in spec.Abilities)
            if (Granted(ability) is { } steps)
                foreach (var step in steps)
                    if (step is GrantAbility grant)
                    {
                        // (On an instant the quoted sentence was taken for the spell's effect; on a token it is a static ability.)
                        own.Add(grant.Ability switch { SpellAbility { Effect: { } always } => new StaticAbility(always), EffectLine { Effect: MustCombat or CombatRestriction } line => new StaticAbility(line.Effect), _ => grant.Ability });
                        if (grant.Limits is { } limits)
                            own.Add(limits);
                        keywords.AddRange(grant.Alongside ?? []);
                    }
                    else
                        keywords.AddRange(((Pump)step).Keywords);
            else
                own.Add(ability);
        // (Gutter Grime's Ooze is as large as the slime on Gutter Grime.)
        return SelfReferenceRepair.SizedByItsMaker(spec with { Keywords = keywords.Count == 0 ? null : keywords, Abilities = own.Count == 0 ? null : own });
    }

    /// <summary>What the token's ability only grants the token itself, step by step; null when it is anything else.</summary>
    static IReadOnlyList<Effect> Granted(Ability ability)
    {
        var effect = ability switch { StaticAbility { While: null } fixedOne => fixedOne.Effect, SpellAbility spell => spell.Effect, EffectLine line => line.Effect, _ => null };
        IReadOnlyList<Effect> steps = effect is Sequence sequence ? sequence.Steps : [effect];
        return steps.All(x => x is GrantAbility { Objects: null } or Pump { Objects: null, Power: null, Toughness: null, BaseStats: null, Duration: null, Keywords: not null }) ? steps : null;
    }
}
