namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Permanents and cards in a zone taken as one group: "creatures you control and creature cards in your graveyard" (after "the greatest power among").</summary>
/// <exampledoc>Ambitious Dragonborn</exampledoc>
/// <examplecapture>creatures you control and creature cards in your graveyard</examplecapture>
[Dependent]
public class PermanentsAndCards : Glyph
{
    public override Nib[] Nibs => [Prop(Permanents), "and", Prop(Cards)];

    public Permanents Permanents { get; set; }
    public CardsInZone Cards { get; set; }
}
