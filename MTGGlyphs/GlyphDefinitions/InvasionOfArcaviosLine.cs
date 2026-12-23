namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Invasion of Arcavios, held whole with what it means.</summary>
/// <exampledoc>Invasion of Arcavios // Invocation of the Founders</exampledoc>
[WholeLine]
public class InvasionOfArcaviosLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this siege enters, search your library, graveyard, and/or outside the game for an instant or sorcery card you own, reveal it, and put it into your hand. if you search your library this way, shuffle"];

    // Shuffle written unconditionally.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.SearchLibrary(
            You,
            "LibraryGraveyardAndOrOutsideTheGame",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [CardType.Instant, CardType.Sorcery], new(You, "Own")),
                    1)],
            true,
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Hand", You)),
            new Ir.Shuffle(You)));
}
