namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Verdant Mastery, held whole with what it means.</summary>
/// <exampledoc>Verdant Mastery</exampledoc>
[WholeLine]
public class VerdantMasteryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for up to four basic land cards and reveal them. put one of them onto the battlefield tapped under an opponent's control if the {3}{g} cost was paid. put two of them onto the battlefield tapped under your control and the rest into your hand. then shuffle"];

    // Four basics: two to you tapped, one to an opponent for the cheap cost, the rest in hand.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(Qualifiers: [Supertype.Basic, CardType.Land], Zone: new("Library")),
                        4,
                        true)],
                Ending: new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])))),
            new Ir.Conditional(
                new Ir.WasCastWith(ThisCard, "Alternative"),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Provenance.Found], Zone: new("Hand", You)),
                        1),
                    new("Battlefield"),
                    true,
                    Player(Ir.PlayerKind.AnyOpponent))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Provenance.Found], Zone: new("Hand", You)),
                    2),
                new("Battlefield", You),
                true),
            new Ir.Shuffle(You)));
}
