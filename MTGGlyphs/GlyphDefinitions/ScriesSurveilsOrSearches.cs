namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"An opponent scries, surveils, or searches their library".</summary>
/// <exampledoc>River Song</exampledoc>
/// <examplecapture>an opponent scries, surveils, or searches their library</examplecapture>
[Dependent]
public class ScriesSurveilsOrSearches : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Alt("scries, surveils, or searches their library", "scry, surveil, or search your library")];

    public WhichPlayer Player { get; set; }
}
