namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Mimeoplasm, held whole with what it means.</summary>
/// <exampledoc>The Mimeoplasm</exampledoc>
[WholeLine]
public class TheMimeoplasmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as ", Nib.This, " enters, you may exile two creature cards from graveyards. if you do, it enters as a copy of one of those cards with a number of additional +1/+1 counters on it equal to the power of the other card"];

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard")))),
                Ir.Comparison.GreaterOrEqual,
                2),
            new Ir.Optional(
                new Ir.BecomeCopy(
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard")),
                        Binding: "#1"),
                    "EntersAs",
                    Exceptions: [
                        new Ir.Exile(new Ir.Reference("#1", "that card")),
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard")),
                                Binding: "#2")),
                        new Ir.PutCounters(
                            ThisCard,
                            new("+1/+1", new Ir.CharacteristicOf(new Ir.Reference("#2", "the other card"), "Power")))]),
                You)));
}
