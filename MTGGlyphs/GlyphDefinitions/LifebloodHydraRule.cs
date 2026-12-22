namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Lifeblood Hydra, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Lifeblood Hydra</exampledoc>
/// <examplecapture>when this creature dies, you gain life and draw cards equal to its power</examplecapture>
[TokenizationOrder(-1)]
public class LifebloodHydraRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, you gain life and draw cards equal to its power"];

    public string Reads => "when this creature dies, you gain life equal to its power and draw cards equal to its power";
}
