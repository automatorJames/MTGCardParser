namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Contaminant Grafter, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Contaminant Grafter</exampledoc>
/// <examplecapture>whenever one or more creatures you control deal combat damage to one or more players, proliferate</examplecapture>
[TokenizationOrder(-9)]
public class ContaminantGrafterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures you control deal combat damage to one or more players, proliferate"];
}
