namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Daring Thief, held whole with what it means.</summary>
/// <exampledoc>Daring Thief</exampledoc>
[WholeLine]
public class DaringThiefLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["inspired — whenever this creature becomes untapped, you may exchange control of target nonland permanent you control and target permanent an opponent controls that shares a card type with it"];

    // Exchange control of target nonland permanent you control and target permanent an opponent controls that shares a card type with it.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Inspired",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["BecomesUntapped"]),
            new Ir.Optional(
                new Ir.ExchangeControl(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Permanent], [Not(CardType.Land)], YouControl),
                            Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Permanent],
                                Controller: new(Player(Ir.PlayerKind.AnyOpponent)),
                                With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#1", "it"))]),
                            Binding: "#2")]),
                You)));
}
