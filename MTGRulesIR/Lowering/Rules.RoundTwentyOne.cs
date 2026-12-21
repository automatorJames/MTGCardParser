namespace MTGRulesIR.Lowering;

/// <summary>
/// The twenty-first round: mana from a kind of permanent spent to cast a spell, attackers that become blocked, abilities
/// from a kind of source, damage a source would deal prevented, and a card of one of several kinds from among others.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundTwentyOne()
    {
        // "If mana from a Treasure was spent to cast it": a way the spell was cast.
        Rule<G.ManaFromSourceSpent>((g, ctx) => Lower(g.Source, ctx) is Term source
            ? new WasCastWith(LowerAs<Selector>(g.Spell, ctx) ?? new Self(), "ManaFrom" + source.Value)
            : Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.ManaFromSourceSpent)));
        // "Target unblocked attacking creature becomes blocked", "attacking creatures become blocked".
        Rule<G.BecomeBlocked>((g, ctx) => new BecomeBlocked(ctx.Subject ?? new Self()));
        // "Target activated ability from an artifact source": the ability of a permanent of that type.
        // "From an artifact source"; "from a noncreature source" (Emerald Dragon's Dissonant Wave): any source without the type.
        Rule<G.FromSourceOfType>((g, ctx) =>
            g.Kind.GetResolvedValue() is G.CardType type
                ? new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term(type.ToString(), nameof(G.CardType))]))
                : new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Any), nameof(ObjectKind))], Qualifiers: [LowerAs<Qualifier>(g.Kind, ctx)])));
        // "When you lose control of this enchantment, …" is an ability of the permanent; "when you lose control of the
        // creature, tap it" after an effect that took control of one is a trigger that effect sets up, and "unattach
        // it" there is said of what was lost.
        Rule<G.LoseControlTrigger>((g, ctx) =>
        {
            if (LowerAs<Selector>(g.Permanent, ctx) is not { } lost || LowerAs<Effect>(g.Effect, ctx) is not { } effect)
                return Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.LoseControlTrigger));
            var when = new ObjectEvent(lost, [nameof(ObjectEventKind.ControlLost)]);
            if (lost is Self)
                return new TriggeredAbility(when, effect);
            return new Delayed(when, effect is Attach { Attachment: Self, To: null } unattach ? unattach with { Attachment = lost } : effect);
        });
        // "Prevent all damage that this creature would deal to red creatures", "prevent all damage that sources of the
        // color of your choice would deal this turn".
        Rule<G.PreventDamageDealtBy>((g, ctx) =>
            LowerAs<Selector>(g.Dealer, ctx) is { } dealer
                ? new PreventDamage(
                    g.Amount.All ? new Special("All") : LowerAs<Quantity>(g.Amount.Next, ctx),
                    g.Kind?.ToString(),
                    g.Protected is null ? null : LowerAs<Selector>(g.Protected.Who, ctx),
                    dealer,
                    g.ThisTurn || g.ThisTurnFirst ? new ThisTurn() : null)
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.PreventDamageDealtBy)));
        // "A mount creature card or a plains card from among them" is one card of either kind; "an angel card, a demon
        // card, and/or a dragon card from among them" is up to one of each.
        Rule<G.CardKindsFromAmong>((g, ctx) =>
        {
            var among = new Related(Relation.Among, LowerAs<Selector>(g.Among, ctx));
            var (kinds, connective) = g.Kinds.GetResolvedValue() switch
            {
                G.CardKindsAndOr andOr => ([.. andOr.Others.Items, andOr.Last], Connective.AndOr),
                ManyOf<G.IndefiniteCardKind> many when ctx.TextOf(g)?.Contains(" or ") == true => (many.Items, Connective.Or),
                _ => ((List<G.IndefiniteCardKind>)null, Connective.Or),
            };
            Selector One(G.IndefiniteCardKind kind)
            {
                var filter = FilterOf(ctx, qualifiers: kind.Kind.GetResolvedValue() is G.ArticledCardKind articled ? articled.Qualifiers : kind.Kind, narrowing: [kind.With]);
                return new ObjectSelector(Quantifier.Count, filter with { Kinds = [Kind("card")], With = [.. filter.With ?? [], among] }, Count: new Fixed(1), UpTo: true);
            }
            return kinds is null || kinds.Count < 2
                ? Opaque(typeof(Selector), ctx.TextOf(g), nameof(G.CardKindsFromAmong))
                : new Union(kinds.Select(One).ToList(), connective);
        });
    }
}
