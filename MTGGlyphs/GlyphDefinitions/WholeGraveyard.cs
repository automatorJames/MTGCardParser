namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A graveyard for all the cards in it: "your graveyard", "graveyards", "all graveyards".</summary>
/// <exampledoc>Elixir of Immortality</exampledoc>
/// <examplecapture>your graveyard</examplecapture>
[Dependent]
public class WholeGraveyard : Glyph
{
    public override Nib[] Nibs => [Prop(Whose), Plural("graveyard")];

    [Optional]
    public Whose? Whose { get; set; }
}
