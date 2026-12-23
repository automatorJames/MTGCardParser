namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Orca, Siege Demon, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Orca, Siege Demon</exampledoc>
/// <examplecapture>when orca dies, it deals damage equal to its power divided as you choose among any number of targets</examplecapture>
[TokenizationOrder(-9)]
public class OrcaSiegeDemonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when orca dies, it deals damage equal to its power divided as you choose among any number of targets"];
}
