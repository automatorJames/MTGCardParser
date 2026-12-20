namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mikey &amp; Mona, Mutant Sitters, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Mikey &amp; Mona, Mutant Sitters</exampledoc>
/// <examplecapture>when mikey &amp; mona enter, choose one or both</examplecapture>
[TokenizationOrder(-1)]
public class MikeyMonaMutantSittersRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when mikey & mona enter, choose one or both"];
}
