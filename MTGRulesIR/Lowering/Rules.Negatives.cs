namespace MTGRulesIR.Lowering;

/// <summary>What an object isn't, doesn't have or doesn't share, said after its noun.</summary>
public sealed partial class Lowerer
{
    void RegisterNegatives()
    {
        // "That isn't a demon, devil, or imp" is none of them: a quality for each, and every one denied.
        Rule<G.ThatIsNot>((g, ctx) =>
        {
            if (g.What.GetResolvedValue() is G.ChosenAspect chosen)
                return new OfChosen(chosen.ToString(), Negated: true);
            List<IrNode> rest = [];
            var aspects = TermsOf(g.What, ctx, rest);
            return rest.Count == 0 && aspects.Count > 0
                ? new ObjectFilter(Qualifiers: aspects.Select(x => new Qualifier(x.Value, true, x.Vocabulary)).ToList())
                : new OpaqueNode(ctx.TextOf(g), nameof(G.ThatIsNot));
        });
        Rule<G.AspectWithArticle>((g, ctx) => Lower(g.Aspect, ctx));
        Rule<G.ThatDoesNotHave>((g, ctx) =>
        {
            switch (g.What.GetResolvedValue())
            {
                case G.TheSameNameAs same:
                    return new SharesCharacteristic(nameof(G.Characteristic.Name), LowerAs<Selector>(same.Object, ctx), Negated: true);
                case G.CountersOnItself counters when Lower(counters.Counters, ctx) is CounterSpec spec:
                    return new Satisfying(new HasCountersCondition(new Reference(null, "who"), spec, Negated: true));
            }
            List<IrNode> rest = [];
            var keywords = Terms(g.What, ctx, rest);
            return rest.Count == 0 && keywords.Count > 0 ? new HasKeywords(keywords, Negated: true) : new OpaqueNode(ctx.TextOf(g), nameof(G.ThatDoesNotHave));
        });
        Rule<G.ThatDoesNotShare>((g, ctx) => new SharesCharacteristic(g.Aspect.ToString(), LowerAs<Selector>(g.With, ctx), Negated: true));
    }
}
