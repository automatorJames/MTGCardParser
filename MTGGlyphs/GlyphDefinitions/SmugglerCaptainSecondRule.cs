namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Smuggler Captain, held whole with what it means.</summary>
/// <exampledoc>Smuggler Captain</exampledoc>
[Fallback]
public class SmugglerCaptainSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, you may search your library for a card with a name you noted for cards named ", Nib.This, ", reveal it, put it into your hand, then shuffle"];

    // Nothing was drafted, so nothing was noted or set aside: a number noted is 0, and there is no such card, name or player.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.SearchLibrary(
            You,
            "Library",
            [new Ir.ObjectSelector(Ir.Quantifier.Count, new(With: [new Ir.Named("")], Zone: new("Library")), 1)],
            true,
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Those,
                    new([Ir.ObjectKind.Card], [new("Found", Vocabulary: "AffectedThisWay")])),
                new("Hand")),
            new Ir.Shuffle(),
            true));
}
