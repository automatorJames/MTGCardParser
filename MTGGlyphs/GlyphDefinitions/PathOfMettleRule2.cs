namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Path of Mettle // Metzali, Tower of Triumph, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Path of Mettle // Metzali, Tower of Triumph</exampledoc>
[Fallback]
public class PathOfMettleRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack with at least two creatures that have first strike, double strike, vigilance, and/or haste, transform path of mettle"];

    // At least two of them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            You,
            "AttackedWith",
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([CardType.Creature], With: [new Ir.HasKeywords(["FirstStrike", "DoubleStrike", "Vigilance", "Haste"])]),
                new Ir.Bound(2, Ir.Comparison.GreaterOrEqual))),
        new Ir.Transform(ThisCard));
}
