namespace MTGRulesIR.Lowering;

/// <summary>What an effect's or a trigger's condition asks: what an object isn't, X against an amount, what was attacked with, and what was put somewhere "this way".</summary>
public sealed partial class Lowerer
{
    void RegisterConditions()
    {
        Rule<G.ItIsNot>((g, ctx) => LowerAs<Selector>(g.It, ctx));
        Rule<G.ObjectIsNot>((g, ctx) => LowerAs<Selector>(g.Object, ctx));
        Rule<G.IsNotOfKind>((g, ctx) =>
        {
            var kind = LowerAs<Selector>(g.Kind, ctx) as ObjectSelector;
            var narrowed = kind?.Filter is { } filter && (filter.Qualifiers is not null || filter.With is not null || filter.Controller is not null);
            return new IsKind(LowerAs<Selector>(g.Object, ctx), kind?.Filter?.Kinds ?? [], true, narrowed ? kind.Filter : null);
        });
        Rule<G.XBoundByAmount>((g, ctx) =>
        {
            var (comparison, amount) = BoundOf(g.Bound, ctx);
            return new CompareCount(new Variable("X"), comparison, amount);
        });
        // The attackers' power added up, not asked of each.
        Rule<G.AttackedWithTotal>((g, ctx) =>
        {
            var (comparison, amount) = BoundOf(g.Bound, ctx);
            return new Happened(
                new PlayerAction(
                    new PlayerSelector(PlayerKind.You),
                    nameof(G.PastPlayerAction.AttackedWith),
                    new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], With: [new CharacteristicBound([g.Characteristic.ToString()], amount, comparison, Total: true)]))),
                g.Turn.ToString());
        });
        Rule<G.YouPutThisWay>((g, ctx) => new WasAffectedThisWay(LowerAs<Selector>(g.What, ctx), g.To.ToString()));
        Rule<G.ThatIsAttached>((g, ctx) => g.OrEquipped
            ? new QualifierChoice([Wearing(g.Attachment), Wearing(G.AttachedBy.Equipped)])
            : Wearing(g.Attachment));
        Rule<G.WithOwnCharacteristicsCompared>((g, ctx) => new CharacteristicCompared(
            g.Characteristic.ToString(),
            g.How switch { G.OwnComparison.Greater => Comparison.Greater, G.OwnComparison.Less => Comparison.Less, _ => Comparison.Equal },
            new Reference(null, "its"),
            (g.Base ? "Base" : "") + g.Other));
    }

    /// <summary>
    /// "That are enchanted": with an aura on them. (<see cref="G.AttachedBy"/> itself says what the card with the ability is attached to, "enchanted
    /// creature", and is no question about any other permanent.)
    /// </summary>
    static Qualifier Wearing(G.AttachedBy attachment) =>
        Q(attachment switch
        {
            G.AttachedBy.Enchanted => (Enum)G.PermanentDesignation.Enchanted,
            G.AttachedBy.Equipped => G.PermanentDesignation.Equipped,
            _ => (Enum)attachment,
        });
}
