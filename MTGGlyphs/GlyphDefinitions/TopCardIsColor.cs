namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"the top card of your library is black".</summary>
/// <exampledoc>Vampire Nocturnus</exampledoc>
/// <examplecapture>the top card of your library is black</examplecapture>
[Dependent]
public class TopCardIsColor : Glyph
{
    public override Nib[] Nibs => [Prop(Card), "is", Prop(Color)];

    public TopCardOfLibrary Card { get; set; }

    public ManaColor Color { get; set; }
}
