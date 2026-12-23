namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Heaped Harvest, held whole with what it means.</summary>
/// <exampledoc>Heaped Harvest</exampledoc>
[WholeLine]
public class HeapedHarvestLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this artifact enters and when you sacrifice it, you may search your library for a basic land card, put it onto the battlefield tapped, then shuffle"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent(
            [new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]), new Ir.EffectEvent(new Ir.Sacrifice(You, ThisCard))]),
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Supertype.Basic, CardType.Land], Zone: new("Library")),
                    1)],
            Placement: new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Battlefield"),
                true),
            Ending: new Ir.Shuffle(You),
            Optional: true));
}
