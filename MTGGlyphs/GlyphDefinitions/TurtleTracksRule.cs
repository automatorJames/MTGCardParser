namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Turtle Tracks, held whole with what it means.</summary>
/// <exampledoc>Turtle Tracks</exampledoc>
[Fallback]
public class TurtleTracksRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["any number of target players may each search their library for a basic land card, put it onto the battlefield under their control, then shuffle"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.SearchLibrary(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Player]), new Ir.Special("AnyNumber"), Binding: "#1"),
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(Qualifiers: [Supertype.Basic, CardType.Land], Zone: new("Library")),
                    1)],
            Placement: new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Battlefield")),
            Ending: new Ir.Shuffle(),
            Optional: true));
}
