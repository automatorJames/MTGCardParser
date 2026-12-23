namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Journey to the Lost City, held whole with what it means.</summary>
/// <exampledoc>Journey to the Lost City</exampledoc>
[Fallback]
public class JourneyToTheLostCityRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["10—19 | create a 2/2 green wolf creature token, then put a +1/+1 counter on it for each creature card among those cards"];

    public Ir.IrNode Means => new Ir.DieResultRow(
        10,
        19,
        Steps(
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Wolf"], ["Green"], 2, 2), 1),
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                new(
                    "+1/+1",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], [CardType.Creature, Ir.AffectedThisWay.ExiledThisWay])))))));
}
