namespace MTGEngine.Core;

/// <summary>
/// "Creatures you control gain hexproof until end of turn if a creature you control has hexproof" (Odric, Lunarch Marshal), "… if a creature
/// card in your graveyard has hexproof" (Bleeding Effect, Kathril): hexproof from black is hexproof too, but what it lends is that variant and
/// not hexproof from everything (their rulings).
/// </summary>
static class KeywordVariants
{
    /// <summary>What <paramref name="conditional"/> does where its condition holds: lent hexproof is the hexproof found.</summary>
    public static Effect Then(Conditional conditional, EffectContext ctx)
    {
        if (conditional.Then is not { } then || !Lends(then))
            return conditional.Then;
        List<string> found = [];
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(conditional.If, x => x is not Ability))
            if (node is ObjectSelector { Filter.With: { } with } asked && with.Any(x => x is HasKeywords { Negated: false, Keywords: [var one] } && CardDefinition.Normalize(one) == "Hexproof"))
                foreach (var id in Resolver.Objects(asked with { Quantifier = Quantifier.All, Count = null }, ctx))
                    if (ctx.State.Object(id) is { } bearer && (conditional.If is not Controls { Player: { } holder } || Resolver.Players(holder, ctx).Contains(bearer.Controller)))
                        found.AddRange(Characteristics.Of(ctx.State, bearer).Keywords.Where(x => x == "Hexproof" || x.StartsWith(KeywordAbilities.HexproofFrom, StringComparison.Ordinal)));
        var from = found.Distinct().Where(x => x != "Hexproof").Order(StringComparer.Ordinal).Select(x => x[KeywordAbilities.HexproofFrom.Length..]).ToList();
        if (from.Count == 0)
            return then;
        var plain = found.Contains("Hexproof");
        return then switch
        {
            Pump pump => pump with { Keywords = [.. plain ? pump.Keywords : [], .. from.Select(x => pump.Keywords[0] with { Parameter = x })] },
            // ("A counter of each variant kind will be put onto a creature", with a +1/+1 counter on Kathril for each.)
            _ => new Sequence([.. plain ? [then] : Array.Empty<Effect>(), .. from.Select(x => (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(then, node =>
                node is CounterSpec { Kind: "hexproof" } counters ? counters with { Kind = Characteristics.HexproofFromCounter + x } : node))]),
        };
    }

    static bool Lends(Effect then) => then switch
    {
        Pump { Remove: false, Keywords: [var gained] } => CardDefinition.Normalize(gained.Keyword) == "Hexproof" && gained.Parameter is null,
        PutCounters { Counters.Kind: "hexproof" } => true,
        Sequence { Steps: [PutCounters { Counters.Kind: "hexproof" }, ..] } => true,
        _ => false,
    };
}
