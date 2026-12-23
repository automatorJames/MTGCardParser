namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Avatar Destiny, held whole with what it means.</summary>
/// <exampledoc>Avatar Destiny</exampledoc>
[WholeLine]
public class AvatarDestinyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when enchanted creature dies, mill cards equal to its power. return this card to its owner's hand and up to one creature card milled this way to the battlefield under your control"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
            ["Dies"]),
        Steps(
            new Ir.Mill(You, new Ir.CharacteristicOf(new Ir.Reference("#1", "its", "creature"), "Power")),
            new Ir.ChangeZone(ThisCard, new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [CardType.Creature, Ir.AffectedThisWay.MilledThisWay]),
                    1,
                    true),
                new("Battlefield"),
                UnderControlOf: You)));
}
