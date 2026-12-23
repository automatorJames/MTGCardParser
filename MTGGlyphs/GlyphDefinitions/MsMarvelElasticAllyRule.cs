namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ms. Marvel, Elastic Ally, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ms. Marvel, Elastic Ally</exampledoc>
/// <examplecapture>marvel enters, target creature gets +2/+0 until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class MsMarvelElasticAllyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["marvel enters, target creature gets +2/+0 until end of turn"];
}
