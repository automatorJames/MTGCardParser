namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Brightcap Badger // Fungus Frolic, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Brightcap Badger // Fungus Frolic</exampledoc>
/// <examplecapture>each fungus and saproling you control has "{t}: add {g}</examplecapture>
[TokenizationOrder(-1)]
public class BrightcapBadgerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each fungus and saproling you control has \"{t}: add {g}"];
}
