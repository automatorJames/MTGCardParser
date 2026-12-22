using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Permanents you control have "whenever one or more +1/+1 counters are put on this permanent, put an additional +1/+1 counter on it.
/// This ability triggers only once each turn"" (Cursed Wombat), "it becomes … and gains "whenever Kellan deals combat damage to a player,
/// exile the top card of your library. You may play that card this turn"": where the quotes end the line, the sentences in them after
/// the first are the quoted ability's own: its limits, more of what it does, and what it costs less. They had been lines of the card
/// that gives it. (SelfReferenceRepair.GrantedTail takes the plain cases; this is for a limit on a triggered ability, a cost change,
/// and an ability given by a spell, a copy or a condition.)
/// </summary>
public static class QuotedTail
{
    static readonly Regex _aside = new(@"\([^()]*\)");

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || abilities.Count < 2)
            return abilities;
        var said = _aside.Replace(text, "").TrimEnd(' ', '.');
        if (!said.EndsWith('"') || said.Count(x => x == '"') != 2 || !said[said.IndexOf('"')..].Contains(". "))
            return abilities;
        var at = abilities.FindLastIndex(x => Quoted(x) is not null);
        if (at < 0 || at == abilities.Count - 1)
            return abilities;
        var token = NodeWalker.Nodes(abilities[at]).OfType<TokenSpec>().Any(x => x.Abilities is { } list && list.Any(a => NodeWalker.Nodes(a).Any(n => ReferenceEquals(n, Quoted(abilities[at])))));
        var given = Quoted(abilities[at]);
        List<Effect> steps = [];
        List<Ability> beside = [];
        ActivationLimits limits = null;
        foreach (var after in abilities.Skip(at + 1))
            switch (after)
            {
                case ActivationLimits { ForCasting: false } limit when limits is null:
                    limits = limit;
                    break;
                case EffectLine { Effect: { } done }:
                    steps.AddRange(done is Sequence { Steps: var more } ? more : [done]);
                    break;
                case SpellAbility { Effect: { } done }:
                    steps.AddRange(done is Sequence { Steps: var rest } ? rest : [done]);
                    break;
                case KeywordLine { Keywords: [{ Keyword: "Surveil" or "Scry" }] keywords }:
                    steps.Add(new KeywordAction(keywords));
                    break;
                // "Spend this mana only to cast …": beside a token's mana ability. (Beside one a permanent gives, the engine puts it: CardDefinition.FoldManaRestrictions.)
                case StaticAbility { Effect: ManaRestriction, While: null } when token:
                    beside.Add(after);
                    break;
                default:
                    return abilities;
            }
        Effect With(Effect first) => steps.Count == 0 ? first : new Sequence([.. first is Sequence { Steps: var own } ? own : [first], .. steps]);
        Ability whole = given switch
        {
            TriggeredAbility triggered => triggered with { Effect = With(triggered.Effect) },
            ActivatedAbility activated => activated with { Effect = With(activated.Effect) },
            LoyaltyAbility loyalty => loyalty with { Effect = With(loyalty.Effect) },
            _ => given,
        };
        if (steps.Count == 0)
            whole = given;
        var placed = limits is null;
        var host = (Ability)SelfReferenceRepair.Rewrite(abilities[at], node => node switch
        {
            _ when ReferenceEquals(node, given) => whole,
            GrantAbility { Limits: null } grant when limits is not null && ReferenceEquals(grant.Ability, whole) && (placed = true) => grant with { Limits = limits },
            TokenSpec { Abilities: { } list } spec when list.Any(x => NodeWalker.Nodes(x).Any(n => ReferenceEquals(n, whole))) && (beside.Count > 0 || !placed) =>
                spec with { Abilities = [.. list, .. placed ? [] : new Ability[] { limits }, .. beside] } is var full && (placed = true) ? full : spec,
            _ => node,
        });
        return placed ? [.. abilities.Take(at), host] : abilities;
    }

    /// <summary>The last ability given or made with a token in <paramref name="ability"/>, which the quotes hold.</summary>
    static Ability Quoted(Ability ability) =>
        NodeWalker.Nodes(ability).SelectMany(x => x switch
        {
            GrantAbility { Ability: TriggeredAbility or ActivatedAbility or LoyaltyAbility } grant => new[] { grant.Ability },
            TokenSpec { Abilities: { } list } => list.Where(a => a is TriggeredAbility or ActivatedAbility),
            _ => [],
        }).LastOrDefault();
}
