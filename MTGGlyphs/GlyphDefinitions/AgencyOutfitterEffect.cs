namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Agency Outfitter, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Agency Outfitter</exampledoc>
/// <examplecapture>you may search your graveyard, hand and/or library for a card named magnifying glass and/or a card named thinking cap and put them onto the battlefield</examplecapture>
[Dependent]
public class AgencyOutfitterEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may search your graveyard, hand and/or library for a card named magnifying glass and/or a card named thinking cap and put them onto the battlefield"];

    public Ir.IrNode Means => new Ir.SearchLibrary(
        You,
        "GraveyardHandAndOrLibrary",
        [
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], With: [new Ir.Named("magnifying glass")])),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], With: [new Ir.Named("thinking cap")]))],
        Placement: new Ir.ChangeZone(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
            new("Battlefield")),
        Optional: true);
}
