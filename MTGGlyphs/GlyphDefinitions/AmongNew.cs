namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Out of the cards that came to a graveyard some way: "among cards in your graveyard that were milled this turn".</summary>
/// <exampledoc>Raul, Trouble Shooter</exampledoc>
/// <examplecapture>among cards in your graveyard that were milled this turn</examplecapture>
[Dependent]
public class AmongNew : Glyph
{
    public override Nib[] Nibs => ["among", Prop(Cards)];

    public CardsNewInGraveyard Cards { get; set; }
}
