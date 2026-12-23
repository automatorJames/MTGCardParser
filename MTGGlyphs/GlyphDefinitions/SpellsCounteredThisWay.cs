namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The spells an earlier step countered, as something counted: "for each spell countered this way".</summary>
/// <exampledoc>Swift Silence</exampledoc>
/// <examplecapture>spell countered this way</examplecapture>
[Dependent]
public class SpellsCounteredThisWay : Glyph
{
    public override Nib[] Nibs => [Pattern("spells?"), "countered this way"];

}
