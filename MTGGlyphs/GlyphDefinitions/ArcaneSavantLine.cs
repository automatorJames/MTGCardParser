namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Arcane Savant, held whole with what it means.</summary>
/// <exampledoc>Arcane Savant</exampledoc>
[WholeLine]
public class ArcaneSavantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, copy a card you exiled with cards named ", Nib.This, ". you may cast the copy without paying its mana cost"];

    // Nothing was drafted, so nothing was noted or set aside: a number noted is 0, and there is no such card, name or player.
    public Ir.IrNode Means => Nothing;
}
