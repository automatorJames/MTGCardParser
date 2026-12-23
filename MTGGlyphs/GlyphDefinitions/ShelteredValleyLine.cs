namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sheltered Valley, held whole with what it means.</summary>
/// <exampledoc>Sheltered Valley</exampledoc>
[WholeLine]
public class ShelteredValleyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if this land would enter, instead sacrifice each other permanent named ", Nib.This, " you control, then put this land onto the battlefield"];

    // If this land would enter, instead sacrifice each other permanent named this you control, then put it onto the battlefield: Overlaid Terrain's shape.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["Enters"]),
            new Ir.Sacrifice(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([CardType.Permanent], [Ir.Distinction.NamedThis, Ir.Distinction.Other], YouControl),
                    new Ir.Special("All"),
                    Binding: "#1"))));
}
