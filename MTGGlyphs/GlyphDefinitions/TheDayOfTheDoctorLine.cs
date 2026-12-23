namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Day of the Doctor, held whole with what it means.</summary>
/// <exampledoc>The Day of the Doctor</exampledoc>
[WholeLine]
public class TheDayOfTheDoctorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i, ii, iii — exile cards from the top of your library until you exile a legendary card. you may play that card for as long as this saga remains on the battlefield. put the rest of those exiled cards on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1, 2, 3],
        Steps(
            new Ir.RevealUntil(
                You,
                "Exile",
                new("Library"),
                new Ir.PlayerAction(
                    You,
                    "Exile",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Supertype.Legendary])))),
            new Ir.PlayCard(
                You,
                new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                Duration: new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "OnTheBattlefield")))),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, null), new("Library", You, "Bottom"))));
}
