namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Happily Ever After, held whole with what it means.</summary>
/// <exampledoc>Happily Ever After</exampledoc>
[WholeLine]
public class HappilyEverAfterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if there are five colors among permanents you control, there are six or more card types among permanents you control and/or cards in your graveyard, and your life total is greater than or equal to your starting life total, you win the game"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.GameOutcome(You, "Win"),
        new Ir.And(
            [
                new Ir.CompareCount(
                    new Ir.DistinctCount(
                        "Colors",
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent], Controller: YouControl))),
                    Ir.Comparison.Equal,
                    5),
                new Ir.CompareCount(
                    new Ir.DistinctCount(
                        "CardTypes",
                        new Ir.Union(
                            [
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent], Controller: YouControl)),
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))],
                            Ir.Connective.AndOr)),
                    Ir.Comparison.GreaterOrEqual,
                    6),
                new Ir.CompareCount(new Ir.LifeTotal(You), Ir.Comparison.GreaterOrEqual, new Ir.Special("StartingLifeTotal"))]));
}
