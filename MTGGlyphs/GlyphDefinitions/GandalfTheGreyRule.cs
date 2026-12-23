namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Gandalf the Grey, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Gandalf the Grey</exampledoc>
/// <examplecapture>• put gandalf on top of its owner's library</examplecapture>
[TokenizationOrder(-9)]
public class GandalfTheGreyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• put gandalf on top of its owner's library"];
}
