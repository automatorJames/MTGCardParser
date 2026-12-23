namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"it's a card of the chosen type".</summary>
/// <exampledoc>Gathering Stone</exampledoc>
/// <examplecapture>it's a card of the chosen type</examplecapture>
[Dependent]
public class ItIsOfChosenType : Glyph
{
    public override Nib[] Nibs => [Prop(Card), "a card", Prop(Chosen)];

    public ItIs Card { get; set; }

    public ChosenAspect Chosen { get; set; }
}
