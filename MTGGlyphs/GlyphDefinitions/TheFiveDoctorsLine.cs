namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Five Doctors, held whole with what it means.</summary>
/// <exampledoc>The Five Doctors</exampledoc>
[WholeLine]
public class TheFiveDoctorsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library and/or graveyard for up to five doctor cards, reveal them, and put them into your hand. if you search your library this way, shuffle. if this spell was kicked, put those cards onto the battlefield instead of putting them into your hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SearchLibrary(
                You,
                "LibraryAndOrGraveyard",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(Qualifiers: [CreatureType.Doctor], Zone: new("Library")),
                        5,
                        true)]),
            new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))),
            new Ir.Conditional(
                new Ir.WasCastWith(ThisCard, "Kicked"),
                new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Battlefield")),
                new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Hand", You))),
            new Ir.Conditional(new Ir.Happened(new Ir.PlayerAction(You, "SearchedLibrary"), "ThisWay"), new Ir.Shuffle(You))));
}
