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

    /// <summary>The token just made, as a sentence about its size names it (<see cref="WithItsSize"/>).</summary>
    public const string TheToken = "the token's";

    /// <summary>"Create a black zombie creature token. Its power is equal to that card's power and its toughness is equal to that card's toughness": the size the token is made with.</summary>
    static List<Ability> WithItsSize(List<Ability> abilities)
    {
        static (Quantity Power, Quantity Toughness)? Size(Effect effect) =>
            effect is Sequence { Steps: [SetStats { Objects: Reference { Text: TheToken }, Which: "Power", Amount: var power }, SetStats { Objects: Reference { Text: TheToken }, Which: "Toughness", Amount: var toughness }] } ? (power, toughness) : null;
        static Effect Sized(Effect made, (Quantity Power, Quantity Toughness) size) => made switch
        {
            CreateTokens { Token: TokenSpec { Power: null, Toughness: null } spec } create => create with { Token = spec with { Power = size.Power, Toughness = size.Toughness } },
            Conditional { Then: { } then } conditional when Sized(then, size) is { } inThen => conditional with { Then = inThen },
            Sequence { Steps: { Count: > 0 } steps } sequence when Sized(steps[^1], size) is { } inLast => sequence with { Steps = [.. steps.Take(steps.Count - 1), inLast] },
            _ => null,
        };
        var result = new List<Ability>();
        foreach (var ability in abilities)
            if (ability is SpellAbility { Effect: var said } && Size(said) is { } size && result.Count > 0 && result[^1] is SpellAbility { Effect: var made } spell && Sized(made, size) is { } sized)
                result[^1] = spell with { Effect = sized };
            else
                result.Add(ability);
        return result.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is not Sequence { Steps: { Count: >= 2 } } sequence)
                return node;
            var steps = new List<Effect>();
            // (The two of them may stand among the steps, or as a step of their own.)
            for (var i = 0; i < sequence.Steps.Count; i++)
            {
                var pair = Size(sequence.Steps[i]) is not null ? 1 : i + 1 < sequence.Steps.Count && Size(new Sequence([sequence.Steps[i], sequence.Steps[i + 1]])) is not null ? 2 : 0;
                if (pair > 0 && steps.Count > 0 && Sized(steps[^1], Size(pair == 1 ? sequence.Steps[i] : new Sequence([sequence.Steps[i], sequence.Steps[i + 1]])).Value) is { } sized)
                {
                    steps[^1] = sized;
                    i += pair - 1;
                }
                else
                    steps.Add(sequence.Steps[i]);
            }
            return steps.Count == sequence.Steps.Count ? node : steps.Count == 1 ? steps[0] : new Sequence(steps);
        })).ToList();
    }

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        abilities = WithItsSize(abilities);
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

    static readonly Regex _quotedTail = new(@"\btokens?\b[^""]*\b(with|and|has|have)\s*""(?<quote>[^""]+)""\.?\)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// "Create a 6/6 Demon token with '… sacrifice another creature. If you can't, this token deals 6 damage to you.'" (Rite of
    /// Belzenlok, Rekindling Phoenix): the quoted ability's later sentences lower as steps after the token's creation. Where the
    /// line ends with the quote and as many steps follow the creation as the quote has sentences after its first, they go on
    /// the end of the token's own ability, a leading "it" meaning what that ability last acted on, not the token.
    /// </summary>
    public static List<Ability> RestoreTail(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || _quotedTail.Match(text.Trim()) is not { Success: true } match)
            return abilities;
        var sentences = Regex.Split(match.Groups["quote"].Value.Trim(), @"(?<=\.)\s+(?=\S)").Where(x => x.Length > 0).ToList();
        if (sentences.Count < 2)
            return abilities;
        var tail = sentences.Skip(1).ToList();
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is not Sequence { Steps: var steps } || steps.Count != tail.Count + 1 || steps[0] is not CreateTokens { Token: TokenSpec { Abilities: [var own] } spec } create)
                return node;
            var moved = steps.Skip(1).Select((step, at) => tail[at].StartsWith("it ", StringComparison.OrdinalIgnoreCase) && step is Pump { Objects: Self } pump
                ? pump with { Objects = new Reference(null, "it") } : step).ToList();
            return Append(own, moved) is { } extended ? create with { Token = spec with { Abilities = [extended] } } : node;
        })).ToList();
    }

    /// <summary>The ability with <paramref name="steps"/> after its effect: a triggered or activated ability's, or one a static grants.</summary>
    static Ability Append(Ability ability, List<Effect> steps)
    {
        static Effect Then(Effect effect, List<Effect> more) => new Sequence([.. effect is Sequence { Steps: var own } ? own : [effect], .. more]);
        switch (ability)
        {
            case TriggeredAbility triggered:
                return triggered with { Effect = Then(triggered.Effect, steps) };
            case ActivatedAbility activated:
                return activated with { Effect = Then(activated.Effect, steps) };
            case StaticAbility { Effect: GrantAbility grant } granting when Append(grant.Ability, steps) is { } inner:
                return granting with { Effect = grant with { Ability = inner } };
            // "With flying, trample, and '…'": the keywords' pump beside the grant.
            case StaticAbility { Effect: Sequence { Steps: var parts } } several when parts.Count(x => x is GrantAbility) == 1:
            {
                var at = parts.ToList().FindIndex(x => x is GrantAbility);
                var grant = (GrantAbility)parts[at];
                if (Append(grant.Ability, steps) is not { } inner)
                    return null;
                var list = parts.ToList();
                list[at] = grant with { Ability = inner };
                return several with { Effect = new Sequence(list) };
            }
            default:
                return null;
        }
    }
}
