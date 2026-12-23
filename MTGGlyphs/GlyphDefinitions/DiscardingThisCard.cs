namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card's owner discarding it, as a trigger's event: "you discard this card".</summary>
/// <exampledoc>Edgar's Awakening</exampledoc>
/// <examplecapture>you discard this card</examplecapture>
[Dependent]
public class DiscardingThisCard : Glyph
{
    public override Nib[] Nibs => ["you discard this card"];
}
