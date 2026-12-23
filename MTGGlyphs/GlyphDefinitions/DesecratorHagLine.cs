namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Desecrator Hag, held whole with what it means.</summary>
/// <exampledoc>Desecrator Hag</exampledoc>
[WholeLine]
public class DesecratorHagLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, return to your hand the creature card in your graveyard with the greatest power. if two or more cards are tied for greatest power, you choose one of them"];

    // One of the cards with the greatest power, so a tie is its controller's choice.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [
                        new Ir.HasExtreme(
                            "Power",
                            "Greatest",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You))))],
                    Zone: new("Graveyard", You))),
            new("Hand", You)));
}
