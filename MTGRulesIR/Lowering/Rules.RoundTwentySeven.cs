namespace MTGRulesIR.Lowering;

/// <summary>
/// The twenty-seventh round: one thing having greater power or toughness than another, mana for each different
/// power, a copy that enters with counters, another counter of each kind or one fewer, sharing the most common
/// color, and a cost paid rather than the mana cost said before it.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundTwentySeven()
    {
        // "If it has greater power or toughness than this creature".
        Rule<G.HasGreaterStatsThan>((g, ctx) =>
        {
            var it = LowerAs<Selector>(g.Object, ctx);
            Condition Greater(string stat) => new CompareCount(new CharacteristicOf(it, stat), Comparison.Greater, new CharacteristicOf(new Self(), stat));
            return g.Stats switch
            {
                G.PowerAndOrToughness.Power => Greater("Power"),
                G.PowerAndOrToughness.Toughness => Greater("Toughness"),
                G.PowerAndOrToughness.PowerAndToughness => new And([Greater("Power"), Greater("Toughness")]),
                _ => new Or([Greater("Power"), Greater("Toughness")]),
            };
        });
        // "Add one mana of that color for each different power among creatures you control."
        Rule<G.SelvalaEagerTrailblazerRule>((g, ctx) =>
            new AddMana([new ManaChoice(
                new DistinctCount("Power", new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], Controller: new Controlled(new PlayerSelector(PlayerKind.You))))),
                "ThatColor")]));
        // "Except it enters with an additional +1/+1 counter on it": among what a copy differs in, counters put on it.
        Rule<G.CopyEntersWithCounters>((g, ctx) =>
            Lower(g.With, ctx) is PutCounters { Objects: null } counters
                ? counters with { Objects = new Reference(null, "it") }
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CopyEntersWithCounters)));
        // "For each kind of counter on target permanent, put another counter of that kind on it or remove one from it."
        Rule<G.QuarryHaulerEffect>((g, ctx) =>
            new AddCounterOfEachKind(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [Kind("permanent")]), Binding: ctx.Bind(g)), OrRemove: true));
        // "It shares a color with the most common color among all permanents or a color tied for most common."
        Rule<G.SharesMostCommonColor>((g, ctx) => new SharesMostCommonColor(LowerAs<Selector>(g.Object, ctx)));
        // "Rather than pay this spell's mana cost, you may have an opponent gain 3 life": a cost the spell may be cast
        // for instead, the condition said before it given by the sentence it is in.
        Rule<G.AlternativeCostFirst>((g, ctx) =>
            g.Replaced.GetResolvedValue() is G.ReplacedOwnCost && LowerAs<Effect>(g.Cost, ctx) is Optional { Effect: { } paid and not IOpaque }
                ? new AlternativeCostOffer(new AlternativeCost(new ActionCost(paid), "ThisSpellsManaCost"))
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.AlternativeCostFirst)));
    }
}
