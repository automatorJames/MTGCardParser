namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mazzy, Truesword Paladin, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Mazzy, Truesword Paladin</exampledoc>
/// <examplecapture>whenever an enchanted creature attacks one of your opponents, it gets +2/+0 and gains trample until end of turn</examplecapture>
[TokenizationOrder(-1)]
public class MazzyTrueswordPaladinRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an enchanted creature attacks one of your opponents, it gets +2/+0 and gains trample until end of turn"];
}
