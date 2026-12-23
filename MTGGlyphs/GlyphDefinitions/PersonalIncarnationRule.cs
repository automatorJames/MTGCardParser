namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Personal Incarnation, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Personal Incarnation</exampledoc>
[Fallback]
public class PersonalIncarnationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["only this creature's owner may activate this ability"];

    // 'only this creature's owner may activate' not enforced.
    public Ir.IrNode Means => Nothing;
}
