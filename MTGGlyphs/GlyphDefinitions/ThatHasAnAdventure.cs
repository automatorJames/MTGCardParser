namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card with an Adventure half: "target card you own in exile that has an adventure", "each creature you control that has an adventure".</summary>
/// <exampledoc>Edgewall Inn</exampledoc>
/// <examplecapture>that has an adventure</examplecapture>
[Dependent]
public class ThatHasAnAdventure : Glyph
{
    public override Nib[] Nibs => [Alt("that has an adventure", "that have an adventure")];
}
