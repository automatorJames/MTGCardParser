namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tiamat, held whole with what it means.</summary>
/// <exampledoc>Tiamat</exampledoc>
[WholeLine]
public class TiamatLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " enters, if you cast it, search your library for up to five dragon cards not named ", Nib.This, " that each have different names, reveal them, put them into your hand, then shuffle"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CreatureType.Dragon, Not(Ir.Distinction.NamedThis)],
                        With: [new Ir.Distinct("Name")],
                        Zone: new("Library")),
                    5,
                    true)],
            true,
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Hand")),
            new Ir.Shuffle()),
        new Ir.WasCast(ThisCard, You));
}
