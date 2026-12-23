namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The cards all players hold: "the total number of cards in all players' hands".</summary>
/// <exampledoc>Multani, Maro-Sorcerer</exampledoc>
/// <examplecapture>cards in all players' hands</examplecapture>
[Dependent]
public class InAllHands : Glyph
{
    public override Nib[] Nibs => ["cards in all players' hands"];

}
