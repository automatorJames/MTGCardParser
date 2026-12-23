namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Larval Scoutlander, held whole with what it means.</summary>
/// <exampledoc>Larval Scoutlander</exampledoc>
[WholeLine]
public class LarvalScoutlanderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this spacecraft enters, you may sacrifice a land or lander. if you do, search your library for up to two basic land cards, put them onto the battlefield tapped, then shuffle"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Optional(
                new Ir.Sacrifice(
                    You,
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land])),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Permanent], With: [new Ir.Named("Lander")]))],
                        Ir.Connective.Or)),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Supertype.Basic, CardType.Land], Zone: new("Library")),
                            2,
                            true)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        true),
                    Ending: new Ir.Shuffle(You)))));
}
