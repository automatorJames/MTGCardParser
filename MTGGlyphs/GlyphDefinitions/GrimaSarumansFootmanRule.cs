namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Gríma, Saruman's Footman, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Gríma, Saruman's Footman</exampledoc>
/// <examplecapture>gríma can't be blocked</examplecapture>
[TokenizationOrder(-1)]
public class GrimaSarumansFootmanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gríma can't be blocked"];
}
