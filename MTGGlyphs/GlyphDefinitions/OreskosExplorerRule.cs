namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Oreskos Explorer, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Oreskos Explorer</exampledoc>
/// <examplecapture>when this creature enters, search your library for up to x plains cards, where x is the number of players who control more lands than you</examplecapture>
[TokenizationOrder(-9)]
public class OreskosExplorerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, search your library for up to x plains cards, where x is the number of players who control more lands than you"];
}
