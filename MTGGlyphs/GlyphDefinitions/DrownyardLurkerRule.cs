namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Drownyard Lurker, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Drownyard Lurker</exampledoc>
/// <examplecapture>when you cast or cycle {this}, create a 0/1 colorless eldrazi spawn creature token with "sacrifice this token: add {c}</examplecapture>
[TokenizationOrder(-1)]
public class DrownyardLurkerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast or cycle", Nib.This, ", create a 0/1 colorless eldrazi spawn creature token with \"sacrifice this token: add {c}"];
}
