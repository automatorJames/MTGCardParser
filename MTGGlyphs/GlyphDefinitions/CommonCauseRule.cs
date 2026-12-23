namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Common Cause, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Common Cause</exampledoc>
[Fallback]
public class CommonCauseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["nonartifact creatures get +2/+2 as long as they all share a color"];

    // They all share a color: as many of them have one color as there are of them (Quantities.MostInCommon Color).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Not(CardType.Artifact)]), Binding: "#1"),
            2,
            2),
        new Ir.CompareCount(
            new Ir.MostInCommon(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Not(CardType.Artifact)])),
                "Color"),
            Ir.Comparison.GreaterOrEqual,
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Not(CardType.Artifact)])))));
}
