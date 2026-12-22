namespace MTGRulesIR.Lowering;

/// <summary>
/// The twenty-fourth round: two things a copy differs in, the attacking or blocking creature of a block, what an Aura
/// is attached to as a target, the most creatures with a creature type in common, tokens created with a permanent,
/// whether something was beheld or a stated cost paid, a counter of each kind, and targets that share a type.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundTwentyFour()
    {
        // "Except they're 3/3 dragon creatures in addition to their other types, and they have flying".
        Rule<G.CopyKeywordTail>((g, ctx) =>
        {
            List<IrNode> other = [];
            var keywords = KeywordsOf(g.Keywords, ctx, other);
            return other.Count == 0 && keywords.Count > 0 ? new Pump(new Reference(null, "it"), Keywords: keywords)
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CopyKeywordTail));
        });
        // "Except the token has flying and it isn't legendary", "except they're 2/2 and they aren't legendary".
        Rule<G.CopyNotLegendaryTail>((g, ctx) =>
            new BecomesAspect(new Reference(null, "it"), [new Term(nameof(G.Supertype.Legendary), nameof(G.Supertype))], Negated: true));
        // "Except it's not legendary and it's a 2/2 black zombie in addition to its other colors and types", "except
        // it's 1/1 and it's a nightmare in addition to its other types": both changes (the copy's exceptions take the
        // steps apart).
        Rule<G.CopyChangePair>((g, ctx) =>
            LowerAs<Effect>(g.First, ctx) is { } first and not IOpaque && LowerAs<Effect>(g.Second, ctx) is { } second and not IOpaque
                ? Seq(first, second)
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CopyChangePair)));
        // "Whenever a creature becomes blocked by a creature with lesser power, destroy the blocking creature": which
        // of the two the trigger names it is, is settled where the trigger is in hand (SelfReferenceRepair).
        Rule<G.CombatantInEvent>((g, ctx) =>
            g.Role is G.CombatState.Attacking or G.CombatState.Blocking
                ? new Reference(null, g.Role == G.CombatState.Attacking ? "the attacking creature" : "the blocking creature")
                : Opaque(typeof(Selector), ctx.TextOf(g), nameof(G.CombatantInEvent)));
        // "Destroy all auras attached to target land", "… attached to target permanent you own".
        Rule<G.AttachmentTarget>((g, ctx) => new ObjectSelector(Quantifier.Target, FilterOf(ctx, kinds: g.Kind, controller: g.Controller)));
        // "The greatest number of creatures you control that have a creature type in common".
        Rule<G.LargestSharedTypeCount>((g, ctx) =>
            LowerAs<Selector>(g.Group, ctx) is ObjectSelector group
                ? new MostInCommon(group with { Quantifier = Quantifier.All, Binding = null }, nameof(G.SharedAspect.CreatureType))
                : Opaque(typeof(Quantity), ctx.TextOf(g), nameof(G.LargestSharedTypeCount)));
        // "All tokens created with this enchantment".
        Rule<G.CreatedWithThis>((g, ctx) => new Related(Relation.CreatedWith, new Self()));
        // "If a dragon was beheld": the spell's optional additional cost was paid.
        Rule<G.WasBeheld>((g, ctx) => new WasCastWith(new Self(), "AdditionalCost"));
        // "If the {2}{u} cost was paid", "if that cost wasn't paid": the cost the spell may be cast for instead.
        Rule<G.StatedCostWasPaid>((g, ctx) => new WasCastWith(new Self(), "Alternative", Negated: g.Paid == G.CostPaidState.WasNotPaid));
        // "For each kind of counter on target permanent or player, give that permanent or player another counter of that kind."
        Rule<G.SkyshipPlundererEffect>((g, ctx) =>
            new AddCounterOfEachKind(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Permanent), nameof(ObjectKind)), new Term(nameof(ObjectKind.Player), nameof(ObjectKind))]))));
        // "Target permanent you own" as what an Aura is attached to.
        Rule<G.PlainControlledBy>((g, ctx) => g.Relation switch
        {
            G.ControlRelation.ControlButDontOwn or G.ControlRelation.OwnButDontControl when !g.Negated => new ObjectFilter(
                Controller: new Controlled(LowerAs<Selector>(g.Controller, ctx), g.Relation == G.ControlRelation.ControlButDontOwn ? "Control" : "Own"),
                With: [new OwnedByController(Negated: true)]),
            _ => new Controlled(LowerAs<Selector>(g.Controller, ctx), g.Relation.ToString(), g.Negated),
        });
        // "Two target permanents that share a card type", "two target creatures you control that share a creature type".
        Rule<G.ShareAnAspect>((g, ctx) => new ShareAspect(g.Aspect.ToString()));
    }
}
