namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The end of a secret vote: ", then those votes are revealed".</summary>
/// <exampledoc>Elrond of the White Council</exampledoc>
/// <examplecapture>, then those votes are revealed</examplecapture>
[Dependent]
public class VotesRevealed : Glyph
{
    public override Nib[] Nibs => [",", "then those votes are revealed"];
}
