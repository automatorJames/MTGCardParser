namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards that came into a graveyard, counted by whose it is and where they came from: "cards put into their graveyard from anywhere this turn", "cards that were put into target player's graveyard from their library this turn".</summary>
/// <exampledoc>Cruel Calculations</exampledoc>
/// <examplecapture>cards that were put into target player's graveyard from their library this turn</examplecapture>
[Dependent]
public class CardsPutIntoGraveyard : Glyph
{
    public override Nib[] Nibs => [Plural("card"), Opt("that were"), "put into", Prop(Graveyard), "from", Prop(Origin), "this turn"];

    public PlayersZone Graveyard { get; set; }
    public CardOrigin Origin { get; set; }
}
