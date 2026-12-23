namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The deck-construction exemption: "a deck can have any number of cards named {this}", "a deck can have up to nine cards named {this}".</summary>
/// <exampledoc>Relentless Rats</exampledoc>
/// <examplecapture>a deck can have any number of cards named {this}</examplecapture>
public class AnyNumberInDeck : Glyph
{
    public override Nib[] Nibs => [Pattern("a deck can have (?:any number of|up to [a-z]+) cards named"), Nib.This];
}
