namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"(then) those votes are revealed", after a secret vote: the votes are known once cast, so there's nothing more to do.</summary>
/// <exampledoc>Trap the Trespassers</exampledoc>
public class VotesAreRevealed : Glyph
{
    public override Nib[] Nibs => ["those votes are revealed"];
}
