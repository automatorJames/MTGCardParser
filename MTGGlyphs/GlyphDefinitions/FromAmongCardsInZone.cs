namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"from among cards in exile with page counters on them": of the cards of a kind in a zone.</summary>
/// <exampledoc>Tasha, the Witch Queen</exampledoc>
/// <examplecapture>from among cards in exile with page counters on them</examplecapture>
[Dependent]
public class FromAmongCardsInZone : Glyph
{
    public override Nib[] Nibs => ["from among", Prop(Cards)];

    public CardsInZone Cards { get; set; }
}
