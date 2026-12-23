namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Where a spell is cast from: "from among cards you own in exile with dream counters on them".</summary>
/// <exampledoc>Goliath Daydreamer</exampledoc>
/// <examplecapture>from among cards you own in exile with dream counters on them</examplecapture>
[Dependent]
public class FromAmongOwned : Glyph
{
    public override Nib[] Nibs => ["from among", Prop(Cards)];

    public OwnedCardsInZones Cards { get; set; }
}
