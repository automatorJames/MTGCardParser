namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rhino, Terrible Trampler, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Rhino, Terrible Trampler</exampledoc>
/// <examplecapture>distribute three +1/+1 counters among up to three other target creatures</examplecapture>
[TokenizationOrder(-1)]
public class RhinoTerribleTramplerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["distribute three +1/+1 counters among up to three other target creatures"];
}
