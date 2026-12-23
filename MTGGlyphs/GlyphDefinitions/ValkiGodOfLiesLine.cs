namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Valki, God of Lies, held whole with what it means.</summary>
/// <exampledoc>Valki, God of Lies // Tibalt, Cosmic Impostor</exampledoc>
[WholeLine]
public class ValkiGodOfLiesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when valki enters, each opponent reveals their hand. for each opponent, exile a creature card they revealed this way until valki leaves the battlefield"];

    // Their hand revealed; a creature card from it exiled until Valki leaves.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Reveal(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Hand", Player(Ir.PlayerKind.YourOpponents))),
                        Binding: "#2")]),
            new Ir.Exile(new Ir.Reference("#2", "that card"), new Ir.UntilThisLeaves())));
}
