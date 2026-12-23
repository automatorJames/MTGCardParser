namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Niv-Mizzet, Supreme, held whole with what it means.</summary>
/// <exampledoc>Niv-Mizzet, Supreme</exampledoc>
[WholeLine]
public class NivMizzetSupremeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each instant and sorcery card in your graveyard that's exactly two colors has jump-start. (you may cast that card from your graveyard by discarding a card in addition to paying its other costs. then exile it"];

    // Two-colored instants and sorceries in your graveyard have jump-start.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new(
                    [Ir.ObjectKind.Card],
                    [new("ExactlyTwo", Vocabulary: "ColorCount")],
                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                    Zone: new("Graveyard", You))),
            Keywords: [new("Jump-start")]));
}
