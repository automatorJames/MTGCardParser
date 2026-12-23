using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>What copies are copies of, how they enter and how they differ from what they copy.</summary>
public partial class Lowerer
{
    void RegisterCopies()
    {
        // "Create a token that's a copy of target creature card exiled with this artifact."
        Rule<G.TargetCardExiledWithThis>((g, ctx) =>
            new ObjectSelector(Quantifier.Target, FilterOf(ctx, qualifiers: g.Qualifiers, narrowing: [new In(Relation.ExiledWith, g.Source)]) with { Kinds = [Kind("card")], Zone = new ZoneRef(nameof(Zone.Exile)) }, UpTo: g.UpToOne));
        Rule<G.CopyChangesAfterComma>((g, ctx) => AllOf(ctx.TextOf(g), nameof(G.CopyChangesAfterComma), LowerAs<Effect>(g.First, ctx), LowerAs<Effect>(g.Second, ctx)));
        Rule<G.CopyChangeList>((g, ctx) => AllOf(ctx.TextOf(g), nameof(G.CopyChangeList), LowerAs<Effect>(g.First, ctx), Described(ctx.TextOf(g), g.Legendary, g.Stats, g.Colors, g.Subtypes, g.Types, g.Additional is not null, ctx), LowerAs<Effect>(g.Third, ctx)));
        Rule<G.CopySpellExcept>((g, ctx) => Differing(g, ctx));
        // "… and it has 'whenever this creature deals combat damage to a player, you draw a card.'"
        Rule<G.CopyQuotedTail>((g, ctx) =>
        {
            var saved = ctx.Subject;
            ctx.Subject = new Reference(null, "it");
            try { return LowerAs<Effect>(g.Grant, ctx); }
            finally { ctx.Subject = saved; }
        });
    }

    /// <summary>The changes one after another, or nothing read where one of them isn't.</summary>
    static IrNode AllOf(string text, string glyph, params Effect[] changes) =>
        changes.All(x => x is not (null or IOpaque)) ? Seq(changes) : Opaque(typeof(Effect), text, glyph);

    /// <summary>"Has flying and this ability", "have vigilance", "has this ability", of the copy.</summary>
    Effect CopyHas(G.CopyHasKeywords has, LoweringContext ctx)
    {
        var it = new Reference(null, "it");
        List<IrNode> rest = [];
        var only = has.Keywords.GetResolvedValue() is G.ThisAbility;
        var keywords = only ? [] : KeywordsOf(has.Keywords, ctx, rest);
        if (rest.Count > 0)
            return null;
        var grant = only || has.AndThisAbility ? new GrantAbility(it, new SameAbility()) : null;
        return keywords.Count == 0 ? grant : grant is null ? (Effect)new Pump(it, Keywords: keywords) : Seq(new Pump(it, Keywords: keywords), grant);
    }

    /// <summary>"It's a legendary 4/4 zombie": legendary beside the rest, whatever else it stops being.</summary>
    static Effect IsLegendaryToo(bool legendary, Animate described)
    {
        if (!legendary)
            return described;
        var too = new BecomesAspect(new Reference(null, "it"), [new Term("Legendary", nameof(G.Supertype))], InAddition: true);
        return described is { Power: null, Toughness: null, Colors: null, Subtypes: null, Types: null, Keywords: null } ? too : Seq(too, described);
    }

    /// <summary>"And he's a 4/4 spider human hero in addition to his other types".</summary>
    Effect Described(G.CopyKind kind, LoweringContext ctx) => Described(ctx.TextOf(kind), kind.Legendary, kind.Stats, null, kind.Subtypes, kind.Types, kind.Additional is not null, ctx);

    Effect Described(string text, bool legendary, G.PowerToughness size, object color, CompoundOf<G.CreatureType> creatures, CompoundOf<G.CardType> cards, bool inAddition, LoweringContext ctx)
    {
        List<IrNode> other = [];
        var stats = Lower(size, ctx) as StatsMod;
        List<string> types = cards is null ? [] : Terms(cards.Items, ctx, other);
        List<string> subtypes = creatures is null ? [] : Terms(creatures.Items, ctx, other);
        var colors = Terms(color, ctx, other);
        return other.Count > 0 ? (Effect)Opaque(typeof(Effect), text, nameof(G.CopyKind))
            : IsLegendaryToo(legendary, new Animate(new Reference(null, "it"), stats?.Power, stats?.Toughness, OrNull(colors), OrNull(subtypes), OrNull(types), InAddition: inAddition));
    }

    /// <summary>"Copy that spell, except the copy isn't legendary": what is said of the copy is done to it once it is made.</summary>
    Effect Differing(G.CopySpellExcept changed, LoweringContext ctx)
    {
        var copy = new CopySpell(LowerAs<Selector>(changed.Spell, ctx));
        var made = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(ObjectKind.Copy)]));
        return LowerAs<Effect>(changed.Change, ctx) switch
        {
            BecomesAspect aspect => Seq(copy, aspect with { Objects = made }),
            // "Except that the copy is red."
            Animate { Power: null, Toughness: null, Types: null, Subtypes: null, Keywords: null, InAddition: false, Colors: { Count: > 0 } colors } => Seq(copy, new BecomesAspect(made, colors.Select(x => new Term(x, nameof(G.ManaColor))).ToList(), Verb: "Is")),
            Animate animate => Seq(copy, animate with { Objects = made }),
            _ => Opaque(typeof(Effect), ctx.TextOf(changed), nameof(G.CopySpellExcept)) as Effect,
        };
    }
}
