namespace MTGRulesIR.Lowering;

/// <summary>What a permanent is or becomes, said by its size, its kinds and its abilities, and what it is no longer.</summary>
public sealed partial class Lowerer
{
    void RegisterShapes()
    {
        Rule<G.IsCreatureOfSize>((g, ctx) => OfSize(g.Creature, g.InAddition, DurationOf(Lower(g.Duration, ctx)), ctx, g));

        // "As this creature enters, it becomes your choice of a 3/3 creature, a 2/2 creature with flying, …": what else it is stays as it was.
        Rule<G.BecomesYourChoiceOf>((g, ctx) =>
            new ChoiceOf(g.Options.Items.Select(x => OfSize(x.Creature, true, null, ctx, g)).ToList()));

        Rule<G.WithAbilities>((g, ctx) =>
        {
            List<IrNode> other = [];
            var keywords = KeywordsOf(g.Abilities, ctx, other);
            return other.Count == 0 ? new KeywordLine(keywords) : new OpaqueNode(ctx.TextOf(g), nameof(G.WithAbilities));
        });

        Rule<G.IsntOfKind>((g, ctx) => Lower(g.Kind, ctx) is Term kind
            ? new BecomesAspect(ctx.Subject ?? new Self(), [kind], Negated: true, Duration: DurationOf(Lower(g.Duration, ctx)), Verb: nameof(G.Assertion.Is))
            : (Effect)Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.IsntOfKind)));

        Rule<G.SubtypedPermanent>((g, ctx) =>
        {
            List<IrNode> other = [];
            var subtypes = Terms(g.Subtype, ctx, other);
            var types = Terms(g.Types.Items, ctx, other);
            return other.Count > 0
                ? new OpaqueNode(ctx.TextOf(g), nameof(G.SubtypedPermanent))
                : new TokenSpec(types, subtypes, g.Color is { } color ? [color.ToString()] : null);
        });

        Rule<G.HaveLifeTotalBecome>((g, ctx) => Lower(g.Change, ctx));
        Rule<G.Supertype>((supertype, _) => new Term(supertype.ToString(), nameof(G.Supertype)));
    }

    /// <summary>The subject as a creature of a size, with what it still is, and then what it is no longer.</summary>
    Effect OfSize(G.CreatureOfSize g, bool inAddition, Duration duration, LoweringContext ctx, Glyph source)
    {
        List<IrNode> other = [];
        var subject = ctx.Subject ?? new Self();
        var keywords = AbilitiesWith(g.With?.GetResolvedValue(), ctx, other);
        var types = Terms(g.Types.Items, ctx, other);
        var subtypes = g.Subtypes is null ? null : OrNull(Terms(g.Subtypes.Items, ctx, other));
        var colors = OrNull(Terms(g.Colors, ctx, other));
        if (other.Count > 0 || Lower(g.Stats, ctx) is not StatsMod stats)
            return (Effect)Opaque(typeof(Effect), ctx.TextOf(source), source.GetType().Name);
        var still = (g.Kept?.GetResolvedValue() as G.StillOfType)?.Kept.ToString();
        return NoLongerToo(new Animate(subject, stats.Power, stats.Toughness, colors, subtypes, types, Keywords: OrNull(keywords), Still: still, InAddition: inAddition, Duration: duration),
            g.Kept?.GetResolvedValue(), ctx);
    }

    List<KeywordInstance> AbilitiesWith(object with, LoweringContext ctx, List<IrNode> other) => with switch
    {
        null => [],
        G.WithAbilities abilities => KeywordsOf(abilities.Abilities, ctx, other),
        G.AndAbilities abilities => KeywordsOf(abilities.Abilities, ctx, other),
        var plain when Lower(plain, ctx) is HasKeywords { Negated: false } has => has.Keywords.Select(x => new KeywordInstance(x)).ToList(),
        var plain => Unread(plain, other, ctx),
    };

    static List<KeywordInstance> Unread(object said, List<IrNode> other, LoweringContext ctx)
    {
        other.Add(new OpaqueNode(ctx.TextOf(said), said.GetType().Name));
        return [];
    }

    /// <summary>"… that's no longer an equipment": the animation, and then that.</summary>
    Effect NoLongerToo(Animate animate, object kept, LoweringContext ctx) => kept is G.NoLongerOfKind none
        ? Lower(none.Kind, ctx) is Term kind
            ? Seq(animate, new BecomesAspect(animate.Objects, [kind], Negated: true, Duration: animate.Duration))
            : (Effect)Opaque(typeof(Effect), ctx.TextOf(none), nameof(G.NoLongerOfKind))
        : animate;
}
