using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Create two 1/1 red Devil creature tokens. They have 'When this token dies, …'" (Dance with Devils, Make Mischief,
/// Spawning Breath): the quoted ability is the tokens' own, but lowers as a separate grant, to the spell itself or to a
/// reference, after the tokens are made. Where the line says so, a grant that follows the tokens' creation is folded into
/// the token's abilities, its "it" and "they" meaning the token.
/// </summary>
public static class TokenAbilities
{
    static readonly Regex _quoted = new(@"tokens?\b[^""]*?\b(it has|they have|those creatures have|those tokens have)\s*""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_quoted.IsMatch(text))
            return abilities;
        // The line's own spell abilities, one after another: "create …" then "they have …".
        var result = new List<Ability>();
        foreach (var ability in abilities)
        {
            if (ability is SpellAbility { Effect: GrantAbility grant } && Grantee(grant.Objects) && result.Count > 0)
            {
                // After the spell's own step, or a mode's ("• Create a Scion token. It has …", Warping Wail).
                if (result[^1] is SpellAbility { Effect: var made } && Fold(made, grant) is { } folded)
                {
                    result[^1] = new SpellAbility(folded);
                    continue;
                }
                if (result[^1] is Mode { Effect: var moded } mode && Fold(moded, grant) is { } foldedMode)
                {
                    result[^1] = mode with { Effect = foldedMode };
                    continue;
                }
            }
            result.Add(ability);
        }
        // Steps of one effect: "… create a token. It has …" inside a sequence.
        return result.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is not Sequence { Steps.Count: >= 2 } sequence)
                return node;
            var steps = new List<Effect>();
            foreach (var step in sequence.Steps)
            {
                if (step is GrantAbility grant && Grantee(grant.Objects) && steps.Count > 0 && Fold(steps[^1], grant) is { } folded)
                    steps[^1] = folded;
                else
                    steps.Add(step);
            }
            return steps.Count == sequence.Steps.Count ? node : steps.Count == 1 ? steps[0] : new Sequence(steps);
        })).ToList();
    }

    /// <summary>"It", "they", "those creatures", or the spell itself (which, gone once it resolves, can't be meant).</summary>
    static bool Grantee(Selector objects) =>
        objects is Self or Reference { Text: "it" or "they" or "them" or "those creatures" or "those tokens" or "that token" }
            or ObjectSelector { Quantifier: Quantifier.Those };

    /// <summary>The effect with the grant's ability on the token it (last) creates; null if it creates none.</summary>
    static Effect Fold(Effect made, GrantAbility grant)
    {
        var own = (Ability)SelfReferenceRepair.Rewrite(grant.Ability, node =>
            node is Reference { Text: "it" or "they" or "them" or "its" } ? new Self() : node);
        // "This token's power and toughness are each equal to …", "this token gets +1/+1 for each …": what the token is, not
        // something it does once (the quoted text lowers as a spell ability).
        if (own is SpellAbility { Effect: SetStats { Objects: Self } or Pump { Objects: Self, Duration: null } } characteristic)
            own = new StaticAbility(characteristic.Effect);
        switch (made)
        {
            case CreateTokens { Token: TokenSpec spec } create:
                return create with { Token = spec with { Abilities = [.. spec.Abilities ?? [], own] } };
            case Sequence { Steps.Count: > 0 } sequence when Fold(sequence.Steps[^1], grant) is { } last:
                return new Sequence([.. sequence.Steps.Take(sequence.Steps.Count - 1), last]);
            // "If you control an Eldrazi Spawn, create three Spawn tokens. They have …" (Brood Birthing).
            case Conditional { Then: { } then } conditional when Fold(then, grant) is { } inThen:
                return conditional with { Then = inThen };
            // "Create X Pilot tokens, where X is …" (Cloudspire Coordinator).
            case LetVariable { Effect: { } lets } let when Fold(lets, grant) is { } inLet:
                return let with { Effect = inLet };
            default:
                return null;
        }
    }
}
