namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The most of something one player has: "the greatest number of creatures a player controls", "the greatest number of artifacts an opponent controls", "the greatest number of cards an opponent has drawn this turn".</summary>
/// <exampledoc>Investigator's Journal</exampledoc>
/// <examplecapture>the greatest number of creatures a player controls</examplecapture>
[Dependent]
public class GreatestCount : Glyph
{
    public override Nib[] Nibs => ["the greatest number of", Prop(Counted)];

    public OneOf<CardsHandledThisTurn, Permanents> Counted { get; set; }
}
