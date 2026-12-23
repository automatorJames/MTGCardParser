namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fallaji Wayfarer, held whole with what it means.</summary>
/// <exampledoc>Fallaji Wayfarer</exampledoc>
[WholeLine]
public class FallajiWayfarerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " is all colors. this ability doesn't affect its color identity. (it can be in any deck whose commander's color identity includes green"];

    // Color identity is for building decks.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.BecomesAspect(ThisCard, [SetColor.AllColors], Verb: "Is"));
}
