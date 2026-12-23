namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Trove Warden, held whole with what it means.</summary>
/// <exampledoc>Trove Warden</exampledoc>
[Fallback]
public class TroveWardenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, put each permanent card exiled with it onto the battlefield under the control of that card's owner"];

    // Under the control of that card's owner: each card under its own owner's control.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new([Ir.ObjectKind.Card], [CardType.Permanent], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                Binding: "#2"),
            new("Battlefield"),
            UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))));
}
