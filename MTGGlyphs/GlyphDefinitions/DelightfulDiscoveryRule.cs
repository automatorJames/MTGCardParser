namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Delightful Discovery, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Delightful Discovery</exampledoc>
/// <examplecapture>this spell costs {1} less to cast for each spell your opponents have cast this turn</examplecapture>
[TokenizationOrder(-9)]
public class DelightfulDiscoveryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this spell costs {1} less to cast for each spell your opponents have cast this turn"];
}
