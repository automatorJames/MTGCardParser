namespace MTGRulesIR.Lowering;

/// <summary>
/// The twenty-third round: the color X must be paid in, an effect a condition adds, two effects each under its own
/// condition, what an effect is done to chosen at random, a card with the chosen name, cards that share a color or a
/// card type, and prevention divided among targets.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundTwentyThree()
    {
        // "Spend only black mana on X": a rule of the cost with X in it (see SelfReferenceRepair, which gives it to
        // the activated ability before it; alone on a line it's the card's own cost).
        Rule<G.SpendOnlyManaOnX>((g, ctx) =>
            g.Color.GetResolvedValue() is G.ManaColor color
                ? new XManaOnly(color.ToString())
                // "Spend only black and/or red mana on x."
                : g.Color.GetResolvedValue() is ManyOf<G.ManaColor> colors ? new XManaOnly(string.Join("/", colors.Items.Select(x => x.ToString())))
                : Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.SpendOnlyManaOnX)));
        // "If this spell was cast from a graveyard, also put a +1/+1 counter on each other creature you control".
        Rule<G.AdditionalEffect>((g, ctx) => WithSubject(ctx, g.Subject, () => LowerAs<Effect>(g.Predicate, ctx)));
        // "Creatures your opponents control get -1/-0 until end of turn if {u} was spent to cast this spell, and
        // creatures you control get +1/+0 until end of turn if {r} was spent to cast this spell".
        // "That permanent becomes saddled if it's a mount and becomes an artifact creature if it's a vehicle": the
        // first's subject is the second's, and "it" in both conditions is the one thing.
        Rule<G.EffectsEachIfCondition>((g, ctx) =>
        {
            var first = LowerAs<Effect>(g.First, ctx);
            var second = g.Second.Subject is null && g.First.Subject is not null
                ? WithSubject(ctx, g.First.Subject, () => LowerAs<Effect>(g.Second, ctx)) as Effect
                : LowerAs<Effect>(g.Second, ctx);
            if (first is Conditional { If: IsKind { Object: Reference it } } && second is Conditional { If: IsKind { Object: Reference } kind } also)
                second = also with { If = kind with { Object = it } };
            return first is not null && second is not null ? Seq(first, second) : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.EffectsEachIfCondition));
        });
        // "Deals 2 damage to any target chosen at random", "it fights target creature an opponent controls chosen at
        // random": a target as any other, picked by chance as the ability is put on the stack.
        Rule<G.ObjectChosenAtRandom>((g, ctx) =>
            LowerAs<Effect>(g.Action, ctx) is { } action
                ? (Effect)SelfReferenceRepair.Rewrite(action, node =>
                    node is ObjectSelector { Quantifier: Quantifier.Target or Quantifier.Any } chosen && chosen.Filter?.Qualifiers?.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) != true
                        ? chosen with { Filter = (chosen.Filter ?? new ObjectFilter()) with { Qualifiers = [.. chosen.Filter?.Qualifiers ?? [], new Qualifier("AtRandom", Vocabulary: "Manner")] } }
                        : node)
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ObjectChosenAtRandom)));
        // "If a card with the chosen name was milled this way".
        Rule<G.CardOfChosenKind>((g, ctx) => new ObjectSelector(Quantifier.Any, FilterOf(ctx, narrowing: [g.Chosen.GetResolvedValue()]) with { Kinds = [Kind("card")] }));
        // "If two cards that share a color were milled this way", "two nonland cards that share a color".
        Rule<G.CardsSharingAspect>((g, ctx) =>
        {
            var filter = FilterOf(ctx, qualifiers: g.Qualifiers);
            return new ObjectSelector(Quantifier.Count, filter with { Kinds = [Kind("card")], With = [.. filter.With ?? [], new ShareAspect(g.Sharing.Aspect.ToString())] }, Count: QuantityOf(g.Count));
        });
        // "Prevent the next 5 damage that would be dealt this turn to any number of targets, divided as you choose".
        Rule<G.DividedProtected>((g, ctx) =>
            new DividedAmong(LowerAs<Selector>(g.Recipients, ctx) as ObjectSelector
                ?? new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Any", nameof(ObjectKind))]), Count: new Special("AnyNumber"))));
    }
}
