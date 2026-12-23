namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wan Shi Tong, Librarian, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wan Shi Tong, Librarian</exampledoc>
[Fallback]
public class WanShiTongLibrarianRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when wan shi tong enters, put x +1/+1 counters on him"];
}
