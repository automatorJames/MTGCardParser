namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Aftermath's reminder text, up to the sentence break: "aftermath (cast this spell only from your graveyard. then exile it.)". The second sentence is a line of its own.</summary>
/// <exampledoc>Dusk // Dawn</exampledoc>
/// <examplecapture>cast this spell only from your graveyard</examplecapture>
public class AftermathRule : Glyph
{
    public override Nib[] Nibs => ["cast this spell only from your graveyard"];
}
