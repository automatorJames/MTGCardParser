namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card not yet played or cast, so still where it was put: "you haven't cast it", "the player hasn't played the card".</summary>
/// <exampledoc>Grinning Totem</exampledoc>
/// <examplecapture>you haven't played it</examplecapture>
[Dependent]
public class HasntPlayedIt : Glyph
{
    public override Nib[] Nibs => [Alt("you haven't", "the player hasn't"), Alt("cast", "played"), Prop(Card)];

    public OneOf<It, TheCard> Card { get; set; }
}
