namespace MTGRulesIR.Lowering;

/// <summary>What was chosen, crafted with or held: "of the chosen quality", "used to craft it", "in all players' hands".</summary>
public sealed partial class Lowerer
{
    void RegisterChosen()
    {
        Rule<G.OfChosenQuality>((g, ctx) => g.Characteristic.ToString() switch
        {
            "ManaValue" => new OfChosen("OfTheChosenQuality", g.Having is G.HavingOrNot.Without),
            "Power" => new OfChosen("PowerOfTheChosenQuality", g.Having is G.HavingOrNot.Without),
            _ => Opaque(typeof(Predicate), ctx.TextOf(g), nameof(G.OfChosenQuality)),
        });
        Rule<G.CardsUsedToCraft>((g, ctx) => new ObjectSelector(ctx.TextOf(g)?.StartsWith("the ") == true ? Quantifier.All : Quantifier.Any,
            new ObjectFilter(Kinds: [Kind("card")], Qualifiers: g.CardType is { } type ? [new Qualifier(type.ToString())] : null, With: [new Related(Relation.UsedToCraft, new Self())], Zone: new ZoneRef(nameof(Zone.Exile)))));
        Rule<G.AmountBeyondAnother>((g, ctx) => new CompareCount(
            LowerAs<Quantity>(g.Measured, ctx),
            Beyond(g.Comparison, g.OrEqual),
            g.Against.GetResolvedValue() is G.Quantity number ? QuantityOf(number) : LowerAs<Quantity>(g.Against, ctx)));
        Rule<G.HadMoreThan>((g, ctx) =>
            new CompareCount(new CharacteristicOf(LowerAs<Selector>(g.Object, ctx), g.Characteristic.ToString()), Beyond(g.Comparison, false), LowerAs<Quantity>(g.Against, ctx)));
        Rule<G.FewerDoneThisWay>((g, ctx) =>
        {
            var filter = g.Kind.GetResolvedValue() is G.CardsNoun ? new ObjectFilter(Kinds: [Kind("card")]) : FilterOf(ctx, kinds: g.Kind);
            return new CompareCount(
                new CountOf(new ObjectSelector(Quantifier.Those, filter with { Qualifiers = [.. filter.Qualifiers ?? [], Q(g.Action + "ThisWay", "AffectedThisWay")] })),
                Comparison.Less,
                QuantityOf(g.Count));
        });
        Rule<G.SkipsExtraTurns>((g, ctx) => new StaticAbility(new Skip(Player(g.Player) is PlayerSelector { Kind: PlayerKind.AnyOpponent or PlayerKind.EachOpponent } ? new PlayerSelector(PlayerKind.EachOpponent) : new PlayerSelector(PlayerKind.EachPlayer), Event: "ExtraTurn")));
        Rule<G.LifePaidAsEntered>((g, ctx) => new Special("AmountPaidAsEntered"));
        Rule<G.DifferenceBetween>((g, ctx) =>
        {
            var first = LowerAs<Quantity>(g.First, ctx);
            return new Arithmetic(first, "Difference", g.Second.GetResolvedValue() is G.Characteristic other && first is CharacteristicOf { Of: var of }
                ? new CharacteristicOf(of, other.ToString())
                : LowerAs<Quantity>(g.Second, ctx));
        });
        Rule<G.InAllHands>((g, ctx) => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef(nameof(Zone.Hand), new PlayerSelector(PlayerKind.EachPlayer)))));
    }

    static Comparison Beyond(G.Comparison comparison, bool orEqual) => comparison == G.Comparison.Less
        ? orEqual ? Comparison.LessOrEqual : Comparison.Less
        : orEqual ? Comparison.GreaterOrEqual : Comparison.Greater;
}
