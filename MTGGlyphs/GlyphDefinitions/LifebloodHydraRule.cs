namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Lifeblood Hydra, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Lifeblood Hydra</exampledoc>
/// <examplecapture>when this creature dies, you gain life and draw cards equal to its power</examplecapture>
[TokenizationOrder(-1)]
public class LifebloodHydraRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, you gain life and draw cards equal to its power"];
}
