namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards in a graveyard by how they came to be there: "cards in your graveyard that were milled this turn", "cards in your graveyard that were put there from your library this turn".</summary>
/// <exampledoc>Raul, Trouble Shooter</exampledoc>
/// <examplecapture>cards in your graveyard that were milled this turn</examplecapture>
[Dependent]
public class CardsNewInGraveyard : Glyph
{
    public override Nib[] Nibs => [Pattern("cards? in your graveyard"), Prop(Arrived)];

    public OneOf<MilledRecently, PutThereRecently> Arrived { get; set; }
}
