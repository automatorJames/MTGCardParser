namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Gríma, Saruman's Footman, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Gríma, Saruman's Footman</exampledoc>
/// <examplecapture>gríma can't be blocked</examplecapture>
[TokenizationOrder(-9)]
public class GrimaSarumansFootmanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gríma can't be blocked"];

    public string Reads => "{this} can't be blocked";
}
