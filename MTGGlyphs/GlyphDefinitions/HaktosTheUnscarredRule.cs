namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Haktos the Unscarred, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Haktos the Unscarred</exampledoc>
[Fallback]
public class HaktosTheUnscarredRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as haktos enters, choose 2, 3, or 4 at random"];

    // A number from 2 to 4 at random as it enters.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(new Ir.ObjectEvent(ThisCard, ["Enters"]), new Ir.ChooseEffect(You, ["RandomNumber"], Range: [2, 4])));
}
