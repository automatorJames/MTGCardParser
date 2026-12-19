namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Encore's reminder text, its effect: a token copy of the exiled card for each opponent, attacking that opponent this turn. The keyword (with its cost) and the haste, sacrifice and sorcery-speed sentences parse through the general glyphs; the engine expands the keyword itself.</summary>
/// <exampledoc>Amphin Mutineer</exampledoc>
/// <examplecapture>for each opponent, create a token copy that attacks that opponent this turn if able</examplecapture>
[TokenizationOrder(0)]
public class EncoreTokenCopies : Glyph
{
    public override Nib[] Nibs => ["for each opponent, create a token copy that attacks that opponent this turn if able"];
}
