namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Eldrazi Repurposer, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Eldrazi Repurposer</exampledoc>
/// <examplecapture>when you cast this spell and when this creature dies, create a 0/1 colorless eldrazi spawn creature token with "sacrifice this token: add {c}</examplecapture>
[TokenizationOrder(-1)]
public class EldraziRepurposerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell and when this creature dies, create a 0/1 colorless eldrazi spawn creature token with \"sacrifice this token: add {c}"];
}
