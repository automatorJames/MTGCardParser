namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Istvan, Butcher of Eln, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Istvan, Butcher of Eln</exampledoc>
/// <examplecapture>prevent all damage that would be dealt to istvan by creatures</examplecapture>
[TokenizationOrder(-9)]
public class IstvanButcherOfElnRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent all damage that would be dealt to istvan by creatures"];
}
