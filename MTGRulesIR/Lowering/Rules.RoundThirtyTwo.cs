namespace MTGRulesIR.Lowering;

/// <summary>
/// The thirty-second round: what an attachment is on ("attached to a creature"), a creature's combat this turn with one
/// of a kind ("blocked or was blocked by a blue creature"), half a life total rounded by a later sentence, a phyrexian
/// symbol in a mana cost, and "you or a permanent you control" as what damage is dealt to.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundThirtyTwo()
    {
        // "Attached to a creature", "attached to a creature you control": any one of that kind.
        Rule<G.AttachmentHostKind>((g, ctx) => new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: g.Kind, controller: g.Controller)));
        // "A zombie", "a blue creature": any one of that kind.
        Rule<G.AnyOneOfKind>((g, ctx) => new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: g.Kind, qualifiers: g.Quality)));
        // "This creature attacked this turn", "this creature blocked or was blocked by a blue creature this turn".
        Rule<G.CombatedThisTurn>((g, ctx) =>
            new Happened(
                new ObjectEvent(LowerAs<Selector>(g.Permanent, ctx), [g.Action.ToString()], Other: g.Partner is { } partner ? LowerAs<Selector>(partner.Partner, ctx) : null),
                nameof(G.TurnSpan.ThisTurn)));
        // "Half their life", the rounding said by a later sentence ("round up each time": HalfRounding).
        Rule<G.HalfLifeTotalExact>((g, ctx) => new Scaled(new LifeTotal(PlayerOf(g.Whose)), g.Factor.ToString()));
        // "With {h} in its mana cost": a phyrexian mana symbol.
        Rule<G.SymbolInManaCost>((g, ctx) => g.Symbol.Items.Select(SymbolText).ToList() is ["{x}"] ? new ManaCostHas("{x}", Without(ctx.TextOf(g)))
            : ctx.TextOf(g)?.Contains("{h}", StringComparison.Ordinal) == true ? new ManaCostHas("{h}", Without(ctx.TextOf(g)))
            : Opaque(typeof(Predicate), ctx.TextOf(g), nameof(G.SymbolInManaCost)));
        static bool Without(string text) => text?.TrimStart().StartsWith("without", StringComparison.Ordinal) == true;
        // "Where X is less than or equal to the amount of life you gained": the most or the least X may be.
        Rule<G.BoundByAmount>((g, ctx) => new Bound(LowerAs<Quantity>(g.Amount, ctx), g.Comparison == G.Comparison.Less ? Comparison.LessOrEqual : Comparison.GreaterOrEqual));
        // "Deals damage to you or a permanent you control".
        Rule<G.YouOrAPermanentYouControl>((g, ctx) =>
            new Union(
                [
                    new PlayerSelector(PlayerKind.You),
                    new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(ObjectKind.Permanent)], Controller: new Controlled(new PlayerSelector(PlayerKind.You), "Control"))),
                ],
                Connective.Or));
    }
}
