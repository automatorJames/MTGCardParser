namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Beseech the Mirror, held whole with what it means.</summary>
/// <exampledoc>Beseech the Mirror</exampledoc>
[WholeLine]
public class BeseechTheMirrorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for a card, exile it face down, then shuffle. if this spell was bargained, you may cast the exiled card without paying its mana cost if that spell's mana value is 4 or less. put the exiled card into your hand if it wasn't cast this way"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SearchLibrary(
                You,
                "Library",
                [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Zone: new("Library")), 1)],
                Placement: new Ir.Exile(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    Manner: "FaceDown"),
                Ending: new Ir.Shuffle()),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.WasCastWith(ThisCard, "Bargained"),
                        new Ir.CompareCount(
                            new Ir.CharacteristicOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay])),
                                "ManaValue"),
                            Ir.Comparison.LessOrEqual,
                            4)]),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay])),
                        Free: true),
                    You)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "DidNot"),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay])),
                    new("Hand", You)))));
}
