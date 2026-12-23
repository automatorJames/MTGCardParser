namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Graveyards with so many cards in them: "graveyard with seven or more cards in it".</summary>
/// <exampledoc>Master's Councillors</exampledoc>
/// <examplecapture>graveyard with seven or more cards in it</examplecapture>
[Dependent]
public class FullGraveyards : Glyph
{
    public override Nib[] Nibs => [Plural("graveyard"), "with", Prop(Count), "cards in it"];

    public AtLeastCount Count { get; set; }
}
