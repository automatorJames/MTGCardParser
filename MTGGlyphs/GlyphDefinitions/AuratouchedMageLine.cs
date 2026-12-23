namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Auratouched Mage, held whole with what it means.</summary>
/// <exampledoc>Auratouched Mage</exampledoc>
[WholeLine]
public class AuratouchedMageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, search your library for an aura card that could enchant it. if this creature is still on the battlefield, put that aura card onto the battlefield attached to it. otherwise, reveal the aura card and put it into your hand. then shuffle"];

    // The aura found goes onto it if it's still there, else to hand revealed; then shuffle.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CreatureType.Aura],
                            With: [new Ir.Related(Ir.Relation.CouldEnchant, ThisCard)],
                            Zone: new("Library", You)),
                        1)],
                Placement: new Ir.Conditional(
                    new Ir.IsInZone(ThisCard, new("Battlefield")),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        UnderControlOf: You,
                        With: [
                            new Ir.Attach(
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                                ThisCard)]),
                    Steps(
                        new Ir.Reveal(
                            You,
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found]))),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                            new("Hand", You))))),
            new Ir.Shuffle(You)));
}
